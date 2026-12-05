#!/usr/bin/env python3
"""Build Cham's data set from upstream sources.

Outputs (all committed to the repository, so builds never need the network):

  data/countries.json      country names (zh-Hans / en / native), pinyin,
                           IANA time zones + Windows zone ids, official
                           languages and the default pair for each country
  data/windows-zones.json  IANA -> Windows time zone id mapping (CLDR)
  data/languages.json      display names for every language we expose
  flags/circle/<cc>.png    round flags for lists (96 px)
  flags/rect/<cc>.png      rectangular flags for detail cards (192x144)

Sources: IANA tzdata, CLDR 47 (cldr-core + cldr-localenames-full),
HatScripts/circle-flags and lipis/flag-icons.

Usage:
  python tools/build_data.py            # build everything (uses tools/.cache)
  python tools/build_data.py --offline  # never download, cache must be warm
"""
from __future__ import annotations

import argparse
import csv
import io
import json
import os
import re
import shutil
import sys
import tarfile
import zipfile
from pathlib import Path

import requests

ROOT = Path(__file__).resolve().parent.parent
CACHE = ROOT / "tools" / ".cache"
DATA = ROOT / "data"
FLAGS = ROOT / "flags"

CLDR_CORE_VERSION = "47.0.0"
CLDR_NAMES_VERSION = "47.0.0"
CLDR_LEGACY_VERSION = "34.0.0"  # last CLDR that predates Windows 10 1809 zone ids

SOURCES = {
    "tzdata": "https://data.iana.org/time-zones/tzdata-latest.tar.gz",
    "cldr-core": f"https://registry.npmmirror.com/cldr-core/-/cldr-core-{CLDR_CORE_VERSION}.tgz",
    "cldr-core-legacy": "https://registry.npmmirror.com/cldr-core/-/cldr-core-34.0.0.tgz",
    "cldr-names": f"https://registry.npmmirror.com/cldr-localenames-full/-/cldr-localenames-full-{CLDR_NAMES_VERSION}.tgz",
    "circle-flags": "https://ghfast.top/https://github.com/HatScripts/circle-flags/archive/refs/heads/gh-pages.zip",
    "flag-icons": "https://registry.npmmirror.com/flag-icons/-/flag-icons-7.2.3.tgz",
    "iso3166": "https://ghfast.top/https://raw.githubusercontent.com/lukes/ISO-3166-Countries-with-Regional-Codes/master/all/all.csv",
}

# Windows zone ids that exist on Windows 11 but not on Windows 10 1809.
# CLDR's own mapping is used first; these provide a working fallback there.
LEGACY_OVERRIDES = {
    "America/Whitehorse": "Pacific Standard Time",
    "America/Creston": "US Mountain Standard Time",
    "America/Ciudad_Juarez": "Mountain Standard Time",
    "America/Coyhaique": "Pacific SA Standard Time",
    "Asia/Qostanay": "Central Asia Standard Time",
}


def log(msg: str) -> None:
    print(f"[build_data] {msg}", flush=True)


def download(name: str, offline: bool) -> Path:
    CACHE.mkdir(parents=True, exist_ok=True)
    ext = Path(SOURCES[name].split("?")[0]).suffix or ".bin"
    target = CACHE / f"{name}{ext}"
    if target.exists() and target.stat().st_size > 0:
        return target
    if offline:
        raise SystemExit(f"missing cached source {target.name}; run without --offline")
    log(f"downloading {name} ...")
    r = requests.get(SOURCES[name], timeout=180)
    r.raise_for_status()
    target.write_bytes(r.content)
    log(f"  {len(r.content) / 1024:.0f} KiB")
    return target


def load_json(tf: tarfile.TarFile, member: str) -> dict:
    f = tf.extractfile(member)
    if f is None:
        raise KeyError(member)
    return json.loads(f.read().decode("utf-8"))


def parse_tz_tab(text: str) -> dict[str, list[str]]:
    """Returns ISO2 -> ordered list of IANA zones (primary first)."""
    result: dict[str, list[str]] = {}
    for line in text.splitlines():
        if not line or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) < 3:
            continue
        countries, _coords, zone = cols[0], cols[1], cols[2]
        for cc in countries.split(","):
            cc = cc.strip()
            result.setdefault(cc, []).append(zone)
    return result


def parse_tz_aliases(text: str) -> dict[str, str]:
    """alias -> target, from tzdata's `backward` file."""
    aliases: dict[str, str] = {}
    for line in text.splitlines():
        if not line.startswith("Link"):
            continue
        cols = line.split()
        if len(cols) >= 3:
            aliases[cols[2]] = cols[1]
    return aliases


def resolve_alias(name: str, aliases: dict[str, str]) -> str:
    seen = set()
    while name in aliases and name not in seen:
        seen.add(name)
        name = aliases[name]
    return name


def parse_windows_zones(payload: dict) -> tuple[dict[tuple[str, str], str], dict[str, str]]:
    """Returns ((territory, iana) -> windows id, iana -> default windows id)."""
    by_territory: dict[tuple[str, str], str] = {}
    by_iana: dict[str, str] = {}
    for entry in payload["supplemental"]["windowsZones"]["mapTimezones"]:
        zone = entry["mapZone"]
        win = zone["_other"]
        territory = zone["_territory"]
        for iana in zone["_type"].split():
            by_territory[(territory, iana)] = win
            if territory == "001":
                by_iana[iana] = win
    return by_territory, by_iana


def official_rank(status: str | None) -> int:
    return {
        "official": 3,
        "de_facto_official": 2,
        "official_regional": 1,
    }.get(status or "", 0)


def pick_default_language(territory: dict) -> tuple[str, list[dict]]:
    langs = []
    for tag, info in territory.get("languagePopulation", {}).items():
        langs.append(
            {
                "tag": tag.replace("_", "-"),
                "populationPercent": float(info.get("_populationPercent", 0) or 0),
                "official": info.get("_officialStatus") or None,
            }
        )
    if not langs:
        return "en", []
    langs.sort(key=lambda x: (-official_rank(x["official"]), -x["populationPercent"], x["tag"]))
    return langs[0]["tag"], langs


def pinyin_of(name: str) -> tuple[str, str]:
    from pypinyin import lazy_pinyin

    if not name:
        return "", ""
    if not re.search(r"[\u3400-\u9fff]", name):
        cleaned = re.sub(r"[^0-9A-Za-z]", "", name).lower()
        return cleaned, cleaned[:1]
    parts = [re.sub(r"[^a-z0-9]", "", p.lower()) for p in lazy_pinyin(name)]
    parts = [p for p in parts if p]
    return "".join(parts), "".join(p[0] for p in parts)


def render_svg(svg: str, width: int, height: int) -> bytes:
    try:
        import resvg_py

        return bytes(resvg_py.svg_to_bytes(svg_string=svg, width=width, height=height))
    except ImportError:
        pass
    import cairosvg  # type: ignore

    return cairosvg.svg2png(bytestring=svg.encode("utf-8"), output_width=width, output_height=height)


def read_zip_member(zf: zipfile.ZipFile, predicate) -> dict[str, bytes]:
    out = {}
    for name in zf.namelist():
        key = predicate(name)
        if key:
            out[key] = zf.read(name)
    return out


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--offline", action="store_true")
    ap.add_argument("--skip-flags", action="store_true")
    args = ap.parse_args()

    tz_path = download("tzdata", args.offline)
    log("reading tzdata")
    with tarfile.open(tz_path, "r:gz") as tf:
        tab = tf.extractfile("zone1970.tab")
        assert tab is not None
        zone1970 = tab.read().decode("utf-8")
        tab2 = tf.extractfile("zone.tab")
        assert tab2 is not None
        zonetab = tab2.read().decode("utf-8")
        back = tf.extractfile("backward")
        assert back is not None
        aliases = parse_tz_aliases(back.read().decode("utf-8"))
    zones_by_country = parse_tz_tab(zone1970)
    for cc, zones in parse_tz_tab(zonetab).items():
        existing = zones_by_country.setdefault(cc, [])
        for z in zones:
            if z not in existing:
                existing.append(z)

    core = tarfile.open(download("cldr-core", args.offline))
    win_payload = load_json(core, "package/supplemental/windowsZones.json")
    territory_info = load_json(core, "package/supplemental/territoryInfo.json")["supplemental"][
        "territoryInfo"
    ]
    by_territory, by_iana = parse_windows_zones(win_payload)

    # CLDR still uses pre-rename IANA ids (Asia/Calcutta, Europe/Kiev, ...),
    # while tzdata's zone tables use the modern names. Index both spellings so
    # a country's zones always resolve to a Windows id.
    for key, value in list(by_territory.items()):
        terr, iana = key
        canon = resolve_alias(iana, aliases)
        by_territory.setdefault((terr, canon), value)
    for iana, value in list(by_iana.items()):
        by_iana.setdefault(resolve_alias(iana, aliases), value)
    by_iana_canonical = {resolve_alias(k, aliases): v for k, v in by_iana.items()}

    legacy_by_iana: dict[str, str] = {}
    try:
        legacy = tarfile.open(download("cldr-core-legacy", args.offline))
        legacy_payload = load_json(legacy, "package/supplemental/windowsZones.json")
        _, legacy_by_iana = parse_windows_zones(legacy_payload)
        legacy_by_iana = {resolve_alias(k, aliases): v for k, v in legacy_by_iana.items()}
    except Exception as exc:  # noqa: BLE001
        log(f"warning: legacy CLDR mapping unavailable ({exc})")

    names_tar = tarfile.open(download("cldr-names", args.offline))

    def territory_names(locale: str) -> dict[str, str]:
        member = f"package/main/{locale}/territories.json"
        try:
            data = load_json(names_tar, member)
        except KeyError:
            return {}
        return data["main"][locale]["localeDisplayNames"]["territories"]

    en_names = territory_names("en")
    zh_names = territory_names("zh-Hans")

    iso_rows: dict[str, tuple[str, str]] = {}
    try:
        iso_path = download("iso3166", args.offline)
        lines = iso_path.read_text(encoding="utf-8-sig").splitlines()
        header = next(csv.reader([lines[0]]))
        idx2, idx3, idxn = (
            header.index("alpha-2"),
            header.index("alpha-3"),
            header.index("country-code"),
        )
        for line in lines[1:]:
            row = next(csv.reader([line]))
            if len(row) > max(idx2, idx3, idxn):
                iso_rows[row[idx2]] = (row[idx3], row[idxn])
    except Exception as exc:  # noqa: BLE001
        log(f"warning: ISO 3166 codes unavailable ({exc})")

    # CLDR spells out "中国香港特别行政区"; the picker needs something short.
    SHORT_NAMES = {
        "HK": {"zh-Hans": "香港", "en": "Hong Kong"},
        "MO": {"zh-Hans": "澳门", "en": "Macao"},
    }

    def language_names(locale: str) -> dict[str, str]:
        data = load_json(names_tar, f"package/main/{locale}/languages.json")
        return data["main"][locale]["localeDisplayNames"]["languages"]

    en_langs = language_names("en")
    zh_langs = language_names("zh-Hans")

    with tarfile.open(download("flag-icons", args.offline)) as fi:
        rect_svg: dict[str, bytes] = {}
        members = {m.name: m for m in fi.getmembers()}
        for member in fi.getnames():
            m = re.fullmatch(r"package/flags/4x3/([a-z]{2})\.svg", member)
            if not m:
                continue
            info = members[member]
            if info.issym():
                f = fi.extractfile(info.linkname)
            else:
                f = fi.extractfile(info)
            if f:
                rect_svg[m.group(1).upper()] = f.read()

    circle_svg: dict[str, bytes] = {}
    with zipfile.ZipFile(download("circle-flags", args.offline)) as cf:
        names = cf.namelist()
        for member in names:
            m = re.search(r"/flags/([a-z]{2})\.svg$", member)
            if not m:
                continue
            payload = cf.read(member)
            if not payload.lstrip().startswith(b"<"):
                # the repository stores aliases (e.g. ac -> sh-ac) as symlinks,
                # which a plain zip download materialises as a text file
                alias = payload.decode("utf-8", "ignore").strip()
                base = member.rsplit("/", 1)[0]
                payload = cf.read(f"{base}/{alias}")
            circle_svg[m.group(1).upper()] = payload

    # ---- assemble ---
    if not args.skip_flags:
        for sub in ("circle", "rect"):
            (FLAGS / sub).mkdir(parents=True, exist_ok=True)

    countries = []
    used_languages: dict[str, dict] = {}
    sorted_codes = sorted(zones_by_country)
    for cc in sorted_codes:
        if cc not in en_names or cc not in zh_names:
            continue
        if cc not in circle_svg or cc not in rect_svg:
            continue
        iana_zones = zones_by_country[cc]
        tz_entries = []
        for iana in iana_zones:
            canon = resolve_alias(iana, aliases)
            win = by_territory.get((cc, iana)) or by_territory.get((cc, canon)) or by_iana.get(canon)
            if not win:
                continue
            legacy_id = LEGACY_OVERRIDES.get(canon) or LEGACY_OVERRIDES.get(iana)
            if legacy_id is None:
                legacy = legacy_by_iana.get(canon)
                if legacy and legacy != win:
                    legacy_id = legacy
            tz_entries.append(
                {
                    "id": iana,
                    "windowsId": win,
                    "legacyWindowsId": legacy_id,
                    "isDefault": not tz_entries,
                }
            )
        if not tz_entries:
            continue
        default_tz = tz_entries[0]
        default_windows = default_tz["windowsId"]

        terr = territory_info.get(cc, {})
        default_lang, langs = pick_default_language(terr)
        native = territory_names(default_lang).get(cc) or en_names[cc]
        lang_entries = []
        for i, item in enumerate(langs[:8]):
            tag = item["tag"]
            lang_entries.append(
                {
                    "tag": tag,
                    "name": {
                        "en": en_langs.get(tag, tag),
                        "zh-Hans": zh_langs.get(tag, en_langs.get(tag, tag)),
                    },
                    "isDefault": tag == default_lang,
                    "isOfficial": bool(item["official"]),
                    "populationPercent": item["populationPercent"],
                }
            )
            used_languages[tag] = lang_entries[-1]["name"]

        pinyin_full, pinyin_initials = pinyin_of(zh_names[cc])
        countries.append(
            {
                "code": cc,
                "alpha3": iso_rows.get(cc, ("", ""))[0],
                "numeric": iso_rows.get(cc, ("", ""))[1],
                "name": {
                    "zh-Hans": SHORT_NAMES.get(cc, {}).get("zh-Hans", zh_names[cc]),
                    "en": SHORT_NAMES.get(cc, {}).get("en", en_names[cc]),
                    "native": native,
                    "nativeLanguage": default_lang,
                },
                "pinyin": {"full": pinyin_full, "initials": pinyin_initials},
                "defaultTimeZone": default_tz["id"],
                "defaultWindowsTimeZone": default_windows,
                "defaultLanguage": default_lang,
                "timeZones": tz_entries,
                "languages": lang_entries,
                "flag": {"circle": f"flags/circle/{cc.lower()}.png", "rect": f"flags/rect/{cc.lower()}.png"},
            }
        )

        if not args.skip_flags:
            circle_png = render_svg(circle_svg[cc].decode("utf-8"), 96, 96)
            (FLAGS / "circle" / f"{cc.lower()}.png").write_bytes(circle_png)
            rect_png = render_svg(rect_svg[cc].decode("utf-8"), 192, 144)
            (FLAGS / "rect" / f"{cc.lower()}.png").write_bytes(rect_png)

    DATA.mkdir(parents=True, exist_ok=True)
    countries_doc = {
        "version": 1,
        "cldrVersion": CLDR_NAMES_VERSION,
        "countryCount": len(countries),
        "countries": countries,
    }
    (DATA / "countries.json").write_text(
        json.dumps(countries_doc, ensure_ascii=False, separators=(",", ":")), encoding="utf-8"
    )

    windows_primary: dict[str, dict] = {}
    for (terr, iana), win in by_territory.items():
        if terr != "001" or win in windows_primary:
            continue
        windows_primary[win] = {
            "windowsId": win,
            "iana": resolve_alias(iana, aliases),
            "legacyWindowsId": LEGACY_OVERRIDES.get(iana)
            or (legacy_by_iana.get(resolve_alias(iana, aliases)) if legacy_by_iana.get(resolve_alias(iana, aliases)) != win else None),
        }

    alias_doc = {
        alias: canon
        for alias, canon in sorted(aliases.items())
        if resolve_alias(alias, aliases) in by_iana_canonical
    }
    zones_doc = {
        "version": 1,
        "cldrVersion": CLDR_CORE_VERSION,
        "zones": [
            {
                "iana": iana,
                "windowsId": win,
                "legacyWindowsId": LEGACY_OVERRIDES.get(iana)
                or (legacy_by_iana.get(iana) if legacy_by_iana.get(iana) != win else None),
            }
            for iana, win in sorted(by_iana_canonical.items())
        ],
        "aliases": alias_doc,
        "windowsZones": sorted(windows_primary.values(), key=lambda z: z["windowsId"]),
    }
    (DATA / "windows-zones.json").write_text(
        json.dumps(zones_doc, ensure_ascii=False, separators=(",", ":")), encoding="utf-8"
    )

    langs_doc = {
        "version": 1,
        "languages": [
            {"tag": tag, "name": name} for tag, name in sorted(used_languages.items())
        ],
    }
    (DATA / "languages.json").write_text(
        json.dumps(langs_doc, ensure_ascii=False, separators=(",", ":")), encoding="utf-8"
    )
    log(f"countries={len(countries)} languages={len(used_languages)} zones={len(by_iana)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
