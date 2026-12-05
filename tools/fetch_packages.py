#!/usr/bin/env python3
"""Download a NuGet package graph into a local folder feed.

The build machine used for development sits behind a sandbox whose Windows
Schannel stack cannot create TLS credentials, so `dotnet restore` cannot talk to
nuget.org directly.  This script resolves the same graph over python's OpenSSL
stack and writes .nupkg files into `packages/feed`, which NuGet.config uses as a
local source.  It is a *development environment* workaround only; CI uses
nuget.org normally.

Usage:
    python tools/fetch_packages.py --tfm net8.0-windows [--tfm net8.0] ...

Package specs live in `tools/packages.json` as {"id": "version"} plus optional
framework reference packs.
"""
from __future__ import annotations

import argparse
import io
import json
import os
import re
import sys
import zipfile
from pathlib import Path
from xml.etree import ElementTree as ET

import requests

ROOT = Path(__file__).resolve().parent.parent
FEED = ROOT / "packages" / "feed"
FLAT = "https://api.nuget.org/v3-flatcontainer/{id}/{version}/{id}.{version}.{ext}"
SESSION = requests.Session()
NS = {"n": "http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd",
      "n2": "http://schemas.microsoft.com/packaging/2010/07/nuspec.xsd"}


def norm(pkg_id: str) -> str:
    return pkg_id.strip().lower()


def tfm_rank(tfm: str) -> tuple:
    """Rough ordering so the best matching dependency group wins."""
    t = tfm.lower().lstrip(".")
    m = re.match(r"net(\d+)\.(\d+)(?:-windows(\d+)\.(\d+))?", t)
    if m:
        major, minor = int(m.group(1)), int(m.group(2))
        win = int(m.group(3) or 0)
        return (3, major, minor, win)
    if t.startswith("netstandard"):
        m = re.match(r"netstandard(\d+)\.(\d+)", t)
        return (2, int(m.group(1)), int(m.group(2)), 0)
    if t.startswith("netcoreapp"):
        m = re.match(r"netcoreapp(\d+)\.(\d+)", t)
        return (1, int(m.group(1)), int(m.group(2)), 0)
    return (0, 0, 0, 0)


def parse_nuspec(data: bytes) -> tuple[str, list[tuple[str, list[str]]]]:
    root = ET.fromstring(data)
    # nuspec elements are usually in the default package namespace; strip it so
    # the traversal below stays readable.
    for node in root.iter():
        if "}" in node.tag:
            node.tag = node.tag.split("}", 1)[1]
    meta = root.find("metadata")
    if meta is None:
        raise ValueError("nuspec has no metadata element")
    pkg_id = meta.findtext("id")
    deps_node = meta.find("dependencies")
    groups: list[tuple[str, list[str]]] = []
    if deps_node is not None:
        grouped = deps_node.findall("group")
        if grouped:
            for g in grouped:
                tfm = g.get("targetFramework") or ""
                items = [f'{d.get("id")} {d.get("version")}' for d in g.findall("dependency")]
                groups.append((tfm, items))
        else:
            items = [f'{d.get("id")} {d.get("version")}' for d in deps_node.findall("dependency")]
            groups.append(("", items))
    return pkg_id, groups


def pick_group(groups, tfms: list[str]) -> list[str]:
    """Choose dependency groups that apply to any of the target frameworks."""
    if not groups:
        return []
    wanted = []
    for tfm in tfms:
        best = None
        best_rank = (-1,)
        for gt, items in groups:
            if not gt:
                rank = (0,)
            elif gt.lower() in ("any", "native"):
                rank = (0,)
            else:
                rank = tfm_rank(gt)
                # only accept a group at or below our tfm
                if rank[0] > 3 or (rank[0] == 3 and rank[1:3] > tfm_rank(tfm)[1:3]):
                    continue
            if rank > best_rank:
                best_rank, best = rank, items
        if best:
            wanted.extend(best)
    return wanted


def download(pkg_id: str, version: str) -> Path:
    FEED.mkdir(parents=True, exist_ok=True)
    dest = FEED / f"{norm(pkg_id)}.{version.lower()}.nupkg"
    if dest.exists() and dest.stat().st_size > 0:
        return dest
    url = FLAT.format(id=norm(pkg_id), version=version.lower(), ext="nupkg")
    r = SESSION.get(url, timeout=90)
    r.raise_for_status()
    dest.write_bytes(r.content)
    return dest


def resolve(specs: list[str], tfms: list[str]) -> None:
    seen: set[tuple[str, str]] = set()
    queue: list[tuple[str, str]] = []
    for spec in specs:
        parts = spec.split()
        queue.append((parts[0], parts[-1].strip("[]()")))

    while queue:
        pkg_id, version = queue.pop(0)
        key = (norm(pkg_id), version.lower())
        if key in seen:
            continue
        seen.add(key)
        path = download(pkg_id, version)
        try:
            with zipfile.ZipFile(io.BytesIO(path.read_bytes())) as z:
                nuspec = next(n for n in z.namelist() if n.lower().endswith(".nuspec"))
                _, groups = parse_nuspec(z.read(nuspec))
        except Exception as exc:  # noqa: BLE001
            print(f"  ! {pkg_id} {version}: {exc}")
            continue
        deps = pick_group(groups, tfms)
        for dep in deps:
            d_id, d_ver = dep.split(" ", 1)
            d_ver = d_ver.strip("[]() ").split(",")[0].strip()
            if not re.match(r"^\d", d_ver):
                continue  # unresolved range like "(, )"; skip
            queue.append((d_id, d_ver))
    print(f"feed now has {len(list(FEED.glob('*.nupkg')))} packages -> {FEED}")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--tfm", action="append", required=True)
    ap.add_argument("--file", default=str(ROOT / "tools" / "packages.json"))
    args = ap.parse_args()
    config = json.loads(Path(args.file).read_text(encoding="utf-8"))
    specs: list[str] = []
    for pkg_id, version in config.get("packages", {}).items():
        specs.append(f"{pkg_id} {version}")
    for extra in config.get("framework_packs", []):
        specs.append(extra)
    for extra in config.get("publish_packs", []):
        specs.append(extra)
    resolve(specs, args.tfm)
    return 0


if __name__ == "__main__":
    sys.exit(main())
