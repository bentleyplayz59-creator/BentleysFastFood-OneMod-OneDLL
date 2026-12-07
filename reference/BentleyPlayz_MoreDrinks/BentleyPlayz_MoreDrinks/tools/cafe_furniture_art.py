#!/usr/bin/env python3
"""Cafe dining sets composed from the exact vanilla Stardrop Saloon art.

Each set is one vanilla round wooden table with one vanilla red stool centered above it and
one centered below it.  Every pixel is copied unchanged (colors, alpha, drop shadows) from
reference-assets/Maps_townInterior.png; nothing is redrawn or recolored.  The vanilla table is
2 tiles wide and the stool is 1 tile wide, so a stool cannot be centered on the table using the
vanilla tile grid.  The pieces are therefore composed onto a 3x4-tile strip that is appended
below the cafe floor/wall canvas in the cafe tilesheet.

Vanilla source rectangles (x0, y0, x1, y1) in Maps_townInterior.png (512x1088):
  table  (368, 419, 400, 448)  32x29   round wooden table, directly below the music machine
  stool  (353, 432, 367, 448)  14x16   red stool next to that table
"""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "reference-assets" / "Maps_townInterior.png"
TABLE_BOX = (368, 419, 400, 448)
STOOL_BOX = (353, 432, 367, 448)
TILES_W, TILES_H = 3, 4          # strip size in 16px tiles (48x64)
TABLE_POS = (8, 16)              # table centered horizontally, on tile rows 1-2
STOOL_X = 8 + (32 - 14) // 2     # 17: stool centered on the 32px table
STOOL_TOP_Y, STOOL_BOTTOM_Y = 0, 45   # stools sit directly above / below the table


def crops(src=SRC):
    with Image.open(src) as sheet:
        sheet = sheet.convert("RGBA")
        assert sheet.size == (512, 1088), sheet.size
        return sheet.crop(TABLE_BOX), sheet.crop(STOOL_BOX)


def compose(src=SRC):
    """48x64 RGBA strip: stool (top), table, stool (bottom). Transparent elsewhere."""
    table, stool = crops(src)
    strip = Image.new("RGBA", (TILES_W * 16, TILES_H * 16), (0, 0, 0, 0))
    strip.alpha_composite(stool, (STOOL_X, STOOL_TOP_Y))
    strip.alpha_composite(table, TABLE_POS)
    strip.alpha_composite(stool, (STOOL_X, STOOL_BOTTOM_Y))
    return strip


def occupied(strip):
    """{(col, row)} of strip tiles that contain any visible pixel (empty tiles stay walkable)."""
    out = set()
    for r in range(TILES_H):
        for c in range(TILES_W):
            if strip.crop((c * 16, r * 16, c * 16 + 16, r * 16 + 16)).getchannel("A").getbbox():
                out.add((c, r))
    return out


if __name__ == "__main__":
    s = compose()
    print("strip", s.size, "occupied tiles", sorted(occupied(s)))
