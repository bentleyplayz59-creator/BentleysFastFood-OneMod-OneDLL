#!/usr/bin/env python3
"""Pillow redesign of the cafe exterior (112x128, 7x3 footprint, HumanDoor (3,2)).

Built at build time from the vanilla Big Shed sprite plus the real Stardrop Saloon big
sign cut from the spring town tilesheet (both read from reference-assets/, never committed
in edited form).  Teal roof + chimney, cream clapboard walls, striped awnings, flower
boxes, string lights, and the Saloon sign repainted as a CAFE sign.
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
REF = ROOT / "reference-assets"
SHED = "Buildings_Big Shed.png"
TOWN = ".._.._.._.._.._.._.._.._Maps_spring_town.png"
W, H = 112, 128
DOOR_X0, DOOR_X1 = 47, 65          # door art, tile x=3 is px 48-63
SIGN_CROP = (270, 245, 330, 295)   # Saloon big sign inside the town sheet
PANEL = (16, 12, 48, 44)           # hanging panel inside that crop (32x32)


def hx(s):
    return tuple(int(s[i:i + 2], 16) for i in (1, 3, 5)) + (255,)


def lum(c):
    return (0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]) / 255


def ramp(c, lo, hi, lmin, lmax):
    t = max(0.0, min(1.0, (lum(c) - lmin) / (lmax - lmin)))
    lo, hi = hx(lo), hx(hi)
    return tuple(round(lo[i] + (hi[i] - lo[i]) * t) for i in range(3)) + (255,)


ROOF_REDS = {hx(c) for c in ("#7d090b", "#9e1f11", "#cc421c", "#ff6d32", "#590919")}
BRICKS = {hx(c) for c in ("#eab066", "#a9815e", "#b0835d", "#dab392", "#7c5333",
                          "#84552f", "#532e11", "#3a2019", "#502402", "#5e300d")}
WALLS = {hx(c) for c in ("#a44629", "#842d15", "#c85c22", "#e36f34", "#e58d34",
                         "#f9a448", "#ffc969", "#60171c")}
OUTLINE = hx("#3b0015")
NAVY = hx("#12313a")
CREAM = {"hi": hx("#f7eed6"), "base": hx("#ebdcb4"), "shade": hx("#cbb88c")}
TEAL, TEAL_D, STRIPE = hx("#1f8f8f"), hx("#136c70"), hx("#f6edd2")
SHADOW_C = hx("#17070a")


def recolor(img):
    px = img.load()
    for y in range(H):
        for x in range(W):
            c = px[x, y]
            if c[3] < 128:
                continue
            in_door = DOOR_X0 <= x <= DOOR_X1 and y >= 86
            if c in ROOF_REDS:
                if in_door:
                    px[x, y] = ramp(c, "#3b2314", "#8a5a35", 0.06, 0.5)
                else:
                    px[x, y] = ramp(c, "#0b3f47", "#6fd8cf", 0.06, 0.5)
            elif c in BRICKS and 76 <= x <= 97 and y <= 46:
                px[x, y] = ramp(c, "#26434a", "#b9d3d0", 0.04, 0.72)
            elif c == OUTLINE:
                px[x, y] = hx("#2a160c") if in_door else NAVY
            elif c in WALLS:
                k = y % 4
                px[x, y] = CREAM["hi"] if k == 0 else CREAM["shade"] if k == 3 else CREAM["base"]
    return img


def clapboard(y):
    k = y % 4
    return CREAM["hi"] if k == 0 else CREAM["shade"] if k == 3 else CREAM["base"]


def clean(img):
    """Strip vanilla leftovers that the cream recolor leaves as dotted outlines:
    the carved gable plaques and the two log posts/window frames flanking the door."""
    px = img.load()
    # gable: drop stray navy specks between the roof edge outline and the sign area
    for y in range(58, 80):
        for step, x_from, x_to in ((-1, 39, 0), (1, 73, W - 1)):
            xb = None
            for x in range(x_from, x_to, step):
                c = px[x, y]
                if c[3] == 255 and c[1] >= c[0] + 10 and c != NAVY:   # teal roof pixel
                    xb = x
                    break
            if xb is None:
                continue
            lo, hi = sorted((xb + 3 * -step, x_from))
            for x in range(lo, hi + 1):
                if px[x, y] == NAVY:
                    px[x, y] = clapboard(y)
    # posts + window frames: clear every non-cream pixel in the two window columns
    for x0, x1 in ((18, 40), (72, 92)):
        for y in range(72, 126):
            for x in range(x0, x1 + 1):
                c = px[x, y]
                if c[3] == 255 and c not in CREAM.values():
                    px[x, y] = clapboard(y)


def window(d, cx, y0=88, y1=100):
    """Lit cafe window centred on cx: brown frame, warm glass, cross mullion, sill."""
    frame, frame_d = hx("#7a4a2a"), hx("#4f311c")
    x0, x1 = cx - 8, cx + 8
    d.rectangle((x0, y0, x1, y1 - 1), fill=frame, outline=NAVY)
    gx0, gx1, gy0, gy1 = x0 + 2, x1 - 2, y0 + 2, y1 - 3
    for y in range(gy0, gy1 + 1):
        t = (y - gy0) / max(1, gy1 - gy0)
        col = (round(255 - 25 * t), round(226 - 48 * t), round(140 - 40 * t), 255)
        d.line((gx0, y, gx1, y), fill=col)
    d.line((cx, gy0, cx, gy1), fill=frame)
    d.line((gx0, (gy0 + gy1) // 2, gx1, (gy0 + gy1) // 2), fill=frame)
    d.line((gx0, gy0, gx1, gy0), fill=hx("#ffe9a6"))
    d.line((x0 - 1, y1, x1 + 1, y1), fill=frame_d)      # sill
    d.line((x0 - 1, y1 + 1, x1 + 1, y1 + 1), fill=NAVY)


def awning(d, x0, x1, y0, y1, stripe=3):
    """Striped teal/cream awning with a scalloped lower edge."""
    for x in range(x0, x1 + 1):
        col = TEAL if ((x - x0) // stripe) % 2 == 0 else STRIPE
        edge = y1 + (1 if ((x - x0) // stripe) % 2 == 0 else 0)
        for y in range(y0, edge + 1):
            d.point((x, y), fill=col)
    d.line((x0, y0, x1, y0), fill=TEAL_D)
    d.line((x0 - 1, y0 + 1, x0 - 1, y1), fill=NAVY)
    d.line((x1 + 1, y0 + 1, x1 + 1, y1), fill=NAVY)
    for x in range(x0, x1 + 1):
        edge = y1 + (1 if ((x - x0) // stripe) % 2 == 0 else 0)
        d.point((x, edge + 1), fill=NAVY)


def flower_box(d, x0, x1, y):
    d.rectangle((x0, y, x1, y + 4), fill=hx("#6b4226"))
    d.line((x0, y, x1, y), fill=hx("#8a5a35"))
    d.line((x0, y + 4, x1, y + 4), fill=hx("#3b2314"))
    d.line((x0 - 1, y, x0 - 1, y + 4), fill=NAVY)
    d.line((x1 + 1, y, x1 + 1, y + 4), fill=NAVY)
    d.line((x0 - 1, y + 5, x1 + 1, y + 5), fill=NAVY)
    blooms = [hx("#ff8fb1"), hx("#ffd84a"), hx("#e8434d"), hx("#ffffff")]
    leaf, leaf_d = hx("#4fae5a"), hx("#2f7d3a")
    for i, x in enumerate(range(x0 + 1, x1, 2)):
        h = 2 + (i * 5) % 3
        d.line((x, y - 1, x, y - h), fill=leaf if i % 2 else leaf_d)
        d.point((x, y - h - 1), fill=blooms[i % 4])
        if i % 3 == 0:
            d.point((x + 1, y - h), fill=blooms[(i + 1) % 4])


def lights(d, y_base=73, x0=4, x1=107):
    cols = [hx("#ffe27a"), hx("#ff9ec0"), hx("#9ff0e6"), hx("#ffcf5a")]
    seg = [x0, 30, 56, 82, x1]
    n = 0
    for a, b in zip(seg, seg[1:]):
        for x in range(a, b + 1):
            t = (x - a) / (b - a)
            y = y_base + round(2 * 4 * t * (1 - t))
            d.point((x, y), fill=hx("#2a2a2a"))
        for x in range(a + 3, b, 6):
            t = (x - a) / (b - a)
            y = y_base + round(2 * 4 * t * (1 - t))
            c = cols[n % 4]
            n += 1
            d.point((x, y + 1), fill=c)
            d.point((x, y + 2), fill=c)
            d.point((x - 1, y + 1), fill=tuple(int(v * 0.55 + 90) for v in c[:3]) + (255,))
            d.point((x + 1, y + 1), fill=tuple(int(v * 0.55 + 90) for v in c[:3]) + (255,))


GLYPHS = {
    "C": [".XXX.", "X...X", "X....", "X....", "X....", "X...X", ".XXX."],
    "A": [".XXX.", "X...X", "X...X", "XXXXX", "X...X", "X...X", "X...X"],
    "F": ["XXXXX", "X....", "X....", "XXXX.", "X....", "X....", "X...."],
    "E": ["XXXXX", "X....", "X....", "XXXX.", "X....", "X....", "XXXXX"],
}


def cafe_sign(town):
    """Take the real Saloon sign panel and repaint its face as a CAFE sign."""
    sign = town.convert("RGBA").crop(SIGN_CROP)
    panel = sign.crop(PANEL).convert("RGBA")
    pw, ph = panel.size
    px = panel.load()
    # 1) frame (3px band) keeps the real sign art, recolored maroon -> teal by lightness
    for y in range(ph):
        for x in range(pw):
            if 3 <= x < pw - 3 and 3 <= y < ph - 3:
                continue
            px[x, y] = ramp(px[x, y], "#0d3b44", "#7fe0d6", 0.10, 0.80)
    # 2) face is repainted with Pillow
    d = ImageDraw.Draw(panel)
    face = (3, 3, pw - 4, ph - 4)
    d.rectangle(face, fill=hx("#17676d"))
    d.rectangle((4, 4, pw - 5, ph - 5), outline=hx("#1f8f8f"))
    cream, brown = hx("#f6edd2"), hx("#7a4a2a")
    fx = face[0] + 1
    # cup icon (13x10) centred
    cx = fx + (face[2] - face[0] - 12) // 2
    cy = 7
    for sx in (3, 7):
        d.point((cx + sx, cy), fill=hx("#cfe8e4"))
        d.point((cx + sx + 1, cy + 1), fill=hx("#cfe8e4"))
        d.point((cx + sx, cy + 2), fill=hx("#cfe8e4"))
    d.rectangle((cx + 1, cy + 4, cx + 9, cy + 8), fill=cream)
    d.rectangle((cx + 2, cy + 5, cx + 8, cy + 5), fill=brown)
    d.point((cx + 10, cy + 5), fill=cream); d.point((cx + 11, cy + 5), fill=cream)
    d.point((cx + 11, cy + 6), fill=cream); d.point((cx + 10, cy + 7), fill=cream)
    d.line((cx, cy + 9, cx + 10, cy + 9), fill=hx("#cbb88c"))
    # CAFE lettering (4 glyphs of 5x7 with 1px gap = 23px)
    tx = fx + ((face[2] - face[0]) - 23) // 2 + 1
    ty = 19
    for i, ch in enumerate("CAFE"):
        for r, row in enumerate(GLYPHS[ch]):
            for c, v in enumerate(row):
                if v == "X":
                    d.point((tx + i * 6 + c, ty + r + 1), fill=hx("#0b3338"))
                    d.point((tx + i * 6 + c, ty + r), fill=cream)
    return panel


def build(ref=REF):
    img = Image.open(ref / SHED).convert("RGBA")
    assert img.size == (W, H), img.size
    recolor(img)
    clean(img)
    d = ImageDraw.Draw(img)
    window(d, 27)
    window(d, 84)
    awning(d, 17, 37, 80, 85)
    awning(d, 74, 94, 80, 85)
    awning(d, 44, 67, 79, 84, stripe=4)
    flower_box(d, 19, 35, 102)
    flower_box(d, 76, 92, 102)
    d.rectangle((60, 112, 61, 113), fill=hx("#ffd84a"))       # brass knob, door tile x=3
    town = Image.open(ref / TOWN)
    panel = cafe_sign(town)
    img.alpha_composite(panel, (56 - panel.size[0] // 2, 40))
    lights(ImageDraw.Draw(img))
    assert img.size == (W, H)
    return img


def main(out):
    img = build()
    Path(out).parent.mkdir(parents=True, exist_ok=True)
    img.save(out)
    print(f"wrote {out} {img.size}")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else str(ROOT / "assets" / "CafeExterior.png"))
