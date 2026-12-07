#!/usr/bin/env python3
"""Inspection only: print the lower half of the vanilla Saloon big sign as ASCII annotations."""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
REF = ROOT / "reference-assets"
CHARS = "#@&*+=-~^oxsOXSabcdefghijklmnpqrtuvwyzABCDEFGHIJKLMNPQRTUVWYZ0123456789"


def emit(title, body):
    body = body.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")
    print(f"::notice title={title}::{body}")


def dump(title, img):
    img = img.convert("RGBA")
    w, h = img.size
    opaque = Image.new("RGB", img.size, (255, 0, 255))
    opaque.paste(img.convert("RGB"), mask=img.split()[3])
    q = opaque.quantize(colors=len(CHARS) - 1, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    pal = q.getpalette()
    used = sorted({q.getpixel((x, y)) for y in range(h) for x in range(w)})
    mapping = {i: CHARS[n] for n, i in enumerate(used)}
    legend = " ".join(f"{mapping[i]}=#{pal[i*3]:02x}{pal[i*3+1]:02x}{pal[i*3+2]:02x}" for i in used)
    emit(f"{title}_LEGEND", f"{title} size={w}x{h} ncolors={len(used)}\nLEGEND {legend}")
    rows = ["".join(mapping[q.getpixel((x, y))] for x in range(w)) for y in range(h)]
    emit(f"{title}_ROWS", "\n".join(rows))


town = Image.open(REF / ".._.._.._.._.._.._.._.._Maps_spring_town.png")
dump("SIGNLOW", town.crop((270, 269, 330, 295)))
