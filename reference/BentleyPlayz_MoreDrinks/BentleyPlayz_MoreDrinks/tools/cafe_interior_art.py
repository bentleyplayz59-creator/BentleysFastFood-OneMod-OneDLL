#!/usr/bin/env python3
"""Hand-drawn (Pillow) cafe walls and floor, styled after vanilla interiors.

One 272x256 canvas: each 16px cell is the map tile at (x=1..17, y=1..16).
Wall band is the top 48px; the floor is everything below it.
"""
import random
from PIL import Image, ImageDraw

def rgb(h):
    return tuple(bytes.fromhex(h)) + (255,)

INK, WALNUT_D, WALNUT, WALNUT_L, BRASS = map(rgb, ("2b120f", "4a2117", "6e331f", "98502a", "e8a84a"))
CREAM, CREAM_D, CREAM_L = map(rgb, ("f1d9a7", "dcbb86", "fbebc4"))
TILE, TILE_L, GROUT = map(rgb, ("e9e2cc", "fbf6e6", "a89a82"))
SLATE, SLATE_L, CHALK = map(rgb, ("23302c", "314039", "e6ecdc"))
RED, RED_D, AWN = map(rgb, ("b8422f", "852a22", "f6e8c8"))

def box(d, x0, y0, x1, y1, fill):
    d.rectangle((x0, y0, x1 - 1, y1 - 1), fill=fill)

def speckle(d, rng, x0, y0, x1, y1, color, count):
    for _ in range(count):
        d.point((rng.randrange(x0, x1), rng.randrange(y0, y1)), fill=color)

def window(d, x):
    """40px arched window with a striped cafe awning."""
    box(d, x + 3, 8, x + 37, 31, INK)
    box(d, x + 4, 9, x + 36, 30, WALNUT_L)
    for i, c in enumerate(("6fb6d8", "86c6df", "a5d6e2", "c6e4df", "ffe2a0")):
        box(d, x + 6, 11 + i * 4, x + 34, min(15 + i * 4, 28), rgb(c))
    for gx in (x + 10, x + 25):                      # glass glints
        d.line((gx, 24, gx + 5, 19), fill=TILE_L)
    box(d, x + 19, 10, x + 21, 29, WALNUT)
    box(d, x + 5, 21, x + 35, 22, WALNUT)
    box(d, x + 1, 29, x + 39, 32, INK)               # sill
    box(d, x + 2, 29, x + 38, 31, BRASS)
    box(d, x, 5, x + 40, 13, INK)                    # awning
    for i in range(0, 38, 1):
        red = (i // 5) % 2 == 0
        box(d, x + 1 + i, 6, x + 2 + i, 12, RED if red else AWN)
        d.point((x + 1 + i, 11), fill=RED_D if red else CREAM_D)
    for i in range(8):                               # scalloped hem
        sx, c = x + i * 5, RED if i % 2 == 0 else AWN
        box(d, sx + 1, 13, sx + 5, 14, c)
        box(d, sx + 2, 14, sx + 4, 15, c)
        d.line((sx + 2, 15, sx + 3, 15), fill=INK)

def chalkboard(d, x):
    """Painted-on menu board: part of the wall surface, 52px wide."""
    box(d, x, 6, x + 52, 33, INK)
    box(d, x + 1, 7, x + 51, 32, BRASS)
    box(d, x + 2, 8, x + 50, 31, WALNUT_D)
    box(d, x + 3, 9, x + 49, 30, SLATE)
    speckle(d, random.Random(7), x + 3, 9, x + 49, 30, SLATE_L, 70)
    # coffee cup, saucer and steam
    box(d, x + 7, 18, x + 17, 25, CHALK)
    box(d, x + 8, 25, x + 16, 26, CHALK)
    box(d, x + 8, 19, x + 16, 20, SLATE)
    d.line([(x + 17, 19), (x + 19, 20), (x + 19, 22), (x + 17, 23)], fill=CHALK)
    d.line((x + 5, 27, x + 19, 27), fill=CHALK)
    for sx in (x + 9, x + 13):
        d.line([(sx + 1, 16), (sx, 14), (sx + 1, 12), (sx, 11)], fill=CHALK)
    # CAFE in 4x6 chalk letters
    glyphs = {"C": ("1111", "1000", "1000", "1000", "1000", "1111"),
              "A": ("0110", "1001", "1001", "1111", "1001", "1001"),
              "F": ("1111", "1000", "1110", "1000", "1000", "1000"),
              "E": ("1111", "1000", "1110", "1000", "1000", "1111")}
    for n, ch in enumerate("CAFE"):
        for gy, row in enumerate(glyphs[ch]):
            for gx, bit in enumerate(row):
                if bit == "1":
                    d.point((x + 24 + n * 6 + gx, 12 + gy), fill=CHALK)
    d.line((x + 24, 20, x + 45, 20), fill=BRASS)
    for row, width in ((23, 15), (26, 12)):
        d.line((x + 24, row, x + 24 + width, row), fill=rgb("9fb0a4"))
        d.line((x + 42, row, x + 45, row), fill=BRASS)

def wall(d):
    rng = random.Random(3)
    box(d, 0, 0, 272, 48, CREAM)
    speckle(d, rng, 0, 4, 272, 32, CREAM_D, 330)
    speckle(d, rng, 0, 4, 272, 32, CREAM_L, 200)
    # white subway-tile service wall behind the future counter
    box(d, 80, 4, 192, 44, GROUT)
    for r, y in enumerate(range(4, 44, 5)):
        for x in range(80 - (r % 2) * 5, 192, 10):
            x0, x1 = max(x, 80), min(x + 9, 192)
            if x1 > x0:
                box(d, x0, y, x1, min(y + 4, 44), TILE)
                d.line((x0, y, x1 - 1, y), fill=TILE_L)
    # walnut beadboard wainscot on the plaster sections
    for x0, x1 in ((0, 64), (208, 272)):
        box(d, x0, 31, x1, 44, WALNUT)
        for x in range(x0, x1, 8):
            d.line((x, 34, x, 43), fill=WALNUT_D)
            d.line((x + 1, 34, x + 1, 43), fill=WALNUT_L)
        box(d, x0, 31, x1, 32, INK)
        box(d, x0, 32, x1, 33, BRASS)
        box(d, x0, 33, x1, 34, WALNUT_D)
    window(d, 12)
    window(d, 220)
    chalkboard(d, 110)
    # timber posts framing the service wall
    for x in (66, 194):
        box(d, x, 0, x + 12, 44, INK)
        box(d, x + 1, 0, x + 11, 44, WALNUT)
        box(d, x + 2, 0, x + 4, 44, WALNUT_L)
        box(d, x + 8, 0, x + 11, 44, WALNUT_D)
        for y in (5, 39):
            box(d, x - 1, y, x + 13, y + 3, INK)
            box(d, x, y + 1, x + 12, y + 2, BRASS)
    box(d, 0, 0, 272, 3, WALNUT_D)                   # crown beam
    box(d, 0, 3, 272, 4, WALNUT_L)
    box(d, 0, 44, 272, 48, WALNUT_D)                 # baseboard
    box(d, 0, 44, 272, 45, INK)
    box(d, 0, 45, 272, 46, WALNUT_L)
    box(d, 0, 47, 272, 48, INK)

def floor(d):
    rng = random.Random(11)
    woods = [rgb(c) for c in ("b66a32", "ab602d", "c07338", "a65a2b")]
    for row, y in enumerate(range(48, 256, 8)):
        x = -((row * 19) % 40)
        while x < 272:
            length = rng.choice((32, 40, 48))
            x0, x1 = max(x, 0), min(x + length, 272)
            if x1 > x0 + 2:
                base = rng.choice(woods)
                box(d, x0, y, x1, y + 8, base)
                d.line((x0, y, x1 - 1, y), fill=rgb("d08847"))
                d.line((x0, y + 7, x1 - 1, y + 7), fill=rgb("733619"))
                d.line((x0, y, x0, y + 7), fill=rgb("733619"))
                for _ in range((x1 - x0) // 9):      # grain
                    gx, gy = rng.randrange(x0 + 1, x1 - 1), y + rng.randrange(2, 6)
                    d.line((gx, gy, min(gx + rng.randrange(2, 6), x1 - 2), gy), fill=rgb("93491f"))
            x += length
    # checkered tile bay in front of the service wall (tiles x4..14, y4..7)
    bx0, by0, bx1, by1 = 48, 48, 224, 112
    box(d, bx0, by0, bx1 , by1 + 4, INK)
    box(d, bx0 + 1, by0, bx1 - 1, by1 + 3, BRASS)
    box(d, bx0 + 2, by0, bx1 - 2, by1 + 2, WALNUT_D)
    for j, y in enumerate(range(by0, by1, 8)):
        for i, x in enumerate(range(bx0 + 4, bx1 - 4, 8)):
            light = (i + j) % 2 == 0
            box(d, x, y, x + 8, y + 8, rgb("ead9b4") if light else rgb("7a3b2a"))
            d.line((x, y, x + 7, y), fill=rgb("fff0cd") if light else rgb("93503a"))
            d.line((x, y + 7, x + 7, y + 7), fill=rgb("c9b38c") if light else rgb("5c2a1f"))
    # dark walnut perimeter trim
    for x0, y0, x1, y1 in ((0, 48, 4, 240), (268, 48, 272, 240), (0, 236, 128, 240), (144, 236, 272, 240)):
        box(d, x0, y0, x1, y1, WALNUT_D)
    # soft shadow where the floor meets the wall
    for y, a in ((48, 90), (49, 60), (50, 35)):
        shade = Image.new("RGBA", (272, 1), (35, 12, 8, a))
        d._image.alpha_composite(shade, (0, y))

def build():
    canvas = Image.new("RGBA", (272, 256), (0, 0, 0, 255))
    d = ImageDraw.Draw(canvas)
    d._image = canvas
    floor(d)
    wall(d)
    return canvas
