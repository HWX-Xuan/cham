"""Render the brand SVGs to PNG and build the multi-resolution Windows .ico."""
from __future__ import annotations

import io
import sys
from pathlib import Path

from PIL import Image
from resvg_py import svg_to_bytes

ROOT = Path(__file__).resolve().parent.parent
BRAND = ROOT / "docs" / "brand"
ASSETS = ROOT / "src" / "Cham.App" / "Assets"


def render(svg: Path, size: int) -> Image.Image:
    data = svg.read_text(encoding="utf-8")
    png = svg_to_bytes(svg_string=data, width=size, height=size)
    return Image.open(io.BytesIO(bytes(png))).convert("RGBA")


def main() -> int:
    ASSETS.mkdir(parents=True, exist_ok=True)
    main_svg = BRAND / "cham-icon.svg"
    small_svg = BRAND / "cham-icon-small.svg"
    mono_svg = BRAND / "cham-icon-mono.svg"

    for svg, name in ((main_svg, "cham-icon"), (small_svg, "cham-icon-small"), (mono_svg, "cham-icon-mono")):
        render(svg, 512).save(BRAND / f"{name}-512.png")
        print(f"rendered {name}-512.png")

    # Windows picks the closest size; 16-32 uses the simplified head-only art.
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    images = [render(small_svg if size <= 32 else main_svg, size) for size in sizes]
    ico_path = ASSETS / "cham.ico"
    images[-1].save(ico_path, format="ICO", sizes=[(s, s) for s in sizes], append_images=images[:-1])
    print(f"wrote {ico_path} ({ico_path.stat().st_size} bytes)")

    render(main_svg, 256).save(ASSETS / "cham-256.png")
    render(main_svg, 32).save(ASSETS / "cham-tray.png")
    print("wrote 256 px and tray raster")

    # Sanity check: every size must be readable again.
    with Image.open(ico_path) as ico:
        print("ico sizes:", sorted(ico.info.get("sizes", [])))
    return 0


if __name__ == "__main__":
    sys.exit(main())
