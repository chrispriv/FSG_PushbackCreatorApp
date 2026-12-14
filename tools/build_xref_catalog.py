"""Build the embedded XREF catalog from Aerofly FS 4 .tmi libraries.

Drop 512x512 PNG thumbnails, one flat folder, file name = object name:

    catalog/xref-thumbs/{name}.png

This script writes Resources/Raw/xref/catalog.json and, when Pillow is
installed and thumbnails are present, 128px JPEG previews under
Resources/Raw/xref/thumbs/. The 512px sources stay out of the app package.
"""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_XREF = Path(
    r"D:\SteamLibrary\steamapps\common\Aerofly FS 4 Flight Simulator\scenery\xref"
)
THUMB_SRC = ROOT / "catalog" / "xref-thumbs"
JSON_OUT = ROOT / "Resources" / "Raw" / "xref" / "catalog.json"
THUMB_OUT = ROOT / "Resources" / "Raw" / "xref" / "thumbs"

LIBRARIES = [
    "xref_aircraft",
    "xref_airport",
    "xref_buildings",
    "xref_generic",
    "xref_misc",
    "xref_tap",
    "xref_vehicles",
]

NAME = re.compile(r"\[name\]\[([^\]]+)\]")
BB_MIN = re.compile(r"\[bb_min\]\[([^\]]+)\]")
BB_MAX = re.compile(r"\[bb_max\]\[([^\]]+)\]")
CENTER = re.compile(r"\[bs_center\]\[([^\]]+)\]")


def vec(text: str) -> tuple[float, float, float]:
    parts = text.split()
    return float(parts[0]), float(parts[1]), float(parts[2])


def load_library(folder: Path) -> list[dict]:
    tmi = folder / f"{folder.name}.tmi"
    text = tmi.read_text(encoding="utf-8", errors="replace")
    names = NAME.findall(text)
    mins = BB_MIN.findall(text)
    maxs = BB_MAX.findall(text)
    centers = CENTER.findall(text)
    if not (len(names) == len(mins) == len(maxs) == len(centers)):
        raise SystemExit(f"{tmi} field counts do not match")

    seen: set[str] = set()
    rows: list[dict] = []
    for name, bb_min, bb_max, center in zip(names, mins, maxs, centers):
        if name in seen:
            continue
        seen.add(name)
        mn, mx, ce = vec(bb_min), vec(bb_max), vec(center)
        rows.append(
            {
                "library": folder.name,
                "name": name,
                "sizeX": round(mx[0] - mn[0], 4),
                "sizeY": round(mx[1] - mn[1], 4),
                "sizeZ": round(mx[2] - mn[2], 4),
                "centerX": round(ce[0], 4),
                "centerY": round(ce[1], 4),
            }
        )
    rows.sort(key=lambda row: row["name"].lower())
    return rows


def write_thumbs(names: set[str]) -> int:
    pngs = list(THUMB_SRC.glob("*.png"))
    if not pngs:
        return 0
    try:
        from PIL import Image
    except ImportError:
        print("Pillow is not installed; catalog JSON was written, thumbnails were skipped.")
        return 0

    THUMB_OUT.mkdir(parents=True, exist_ok=True)
    written = 0
    for png in pngs:
        if png.stem not in names:
            print(f"skip thumbnail with no catalog name: {png.name}")
            continue
        dest = THUMB_OUT / f"{png.stem}.jpg"
        if dest.exists() and dest.stat().st_mtime >= png.stat().st_mtime:
            written += 1
            continue
        with Image.open(png) as image:
            image = image.convert("RGB")
            image.thumbnail((128, 128))
            image.save(dest, "JPEG", quality=80, optimize=True)
        written += 1
    return written


def main() -> None:
    xref_root = Path(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT_XREF
    objects: list[dict] = []
    for library in LIBRARIES:
        folder = xref_root / library
        rows = load_library(folder)
        print(f"{library}: {len(rows)}")
        objects.extend(rows)

    JSON_OUT.parent.mkdir(parents=True, exist_ok=True)
    JSON_OUT.write_text(
        json.dumps({"objects": objects}, ensure_ascii=True, separators=(",", ":")),
        encoding="utf-8",
    )
    names = {row["name"] for row in objects}
    thumbs = write_thumbs(names)
    print(f"objects {len(objects)}")
    print(f"json {JSON_OUT}")
    print(f"thumbs {thumbs}")


if __name__ == "__main__":
    main()
