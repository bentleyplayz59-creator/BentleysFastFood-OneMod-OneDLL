#!/usr/bin/env python3
"""Preview only: render the cafe exterior, save PNGs, print ASCII annotations."""
import sys
from pathlib import Path
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_cafe_exterior as b

OUT = Path(sys.argv[1] if len(sys.argv) > 1 else "preview")
OUT.mkdir(parents=True, exist_ok=True)
CHARS = "#@&*+=-~^oxsOXSabcdefghijklmnpqrtuvwyzABCDEFGHIJKLMNPQRTUVWYZ0123456789"

img = b.build()
img.save(OUT / "CafeExterior_1x.png")
bg = Image.new("RGBA", (img.width + 16, img.height + 16), (122, 158, 74, 255))
bg.alpha_composite(img, (8, 8))
bg.resize((bg.width * 5, bg.height * 5), Image.NEAREST).save(OUT / "CafeExterior_preview_x5.png")


def emit(t, s):
    print("::notice title=%s::%s" % (t, s.replace("%", "%25").replace("\n", "%0A")))


op = Image.new("RGB", img.size, (255, 0, 255))
op.paste(img.convert("RGB"), mask=img.split()[3])
q = op.quantize(colors=len(CHARS) - 1, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
pal = q.getpalette()
used = sorted({q.getpixel((x, y)) for y in range(img.height) for x in range(img.width)})
m = {i: CHARS[n] for n, i in enumerate(used)}
emit("CAFE_LEGEND", "size=%dx%d ncolors=%d\n" % (img.width, img.height, len(used)) +
     " ".join("%s=#%02x%02x%02x" % (m[i], pal[i * 3], pal[i * 3 + 1], pal[i * 3 + 2]) for i in used))
rows = []
for y in range(img.height):
    rows.append("".join("." if img.getpixel((x, y))[3] < 128 else m[q.getpixel((x, y))]
                        for x in range(img.width)))
for s in range(0, img.height, 32):
    emit("CAFE_ROWS_%03d" % s, "\n".join(rows[s:s + 32]))
