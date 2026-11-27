"""Item icon for Room04's pocket watch, in the style of winding_key.png (160x160)."""
import math
import os

from PIL import Image, ImageDraw, ImageFilter

from paths import ASSETS

S = 4                       # draw large, then scale down for clean edges
W = 160 * S
gold, dark, face = (205, 150, 62, 255), (96, 64, 28, 255), (246, 238, 214, 255)

glow = Image.new("RGBA", (W, W), (0, 0, 0, 0))
ImageDraw.Draw(glow).ellipse((10 * S, 10 * S, 150 * S, 150 * S), fill=(255, 226, 170, 90))
img = glow.filter(ImageFilter.GaussianBlur(18 * S))
d = ImageDraw.Draw(img)

cx, cy, r = 80 * S, 90 * S, 46 * S
d.ellipse((cx - 9 * S, 24 * S, cx + 9 * S, 42 * S), outline=dark, width=5 * S)          # bow
d.rectangle((cx - 6 * S, 38 * S, cx + 6 * S, 48 * S), fill=gold, outline=dark, width=2 * S)  # crown
d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=gold, outline=dark, width=4 * S)        # case
fr = r - 9 * S
d.ellipse((cx - fr, cy - fr, cx + fr, cy + fr), fill=face, outline=dark, width=2 * S)    # face
for k in range(12):
    a = math.radians(k * 30)
    x0, y0 = cx + math.sin(a) * (fr - 4 * S), cy - math.cos(a) * (fr - 4 * S)
    x1, y1 = cx + math.sin(a) * (fr - 9 * S), cy - math.cos(a) * (fr - 9 * S)
    d.line((x0, y0, x1, y1), fill=dark, width=2 * S)
d.line((cx, cy, cx + 20 * S, cy), fill=dark, width=4 * S)          # hour hand on the 3
d.line((cx, cy, cx, cy - 28 * S), fill=dark, width=3 * S)          # minute hand on the 12
a = math.radians(40)                                               # the second hand that still moves
d.line((cx, cy, cx + math.sin(a) * 30 * S, cy - math.cos(a) * 30 * S), fill=(176, 40, 40, 255), width=2 * S)
d.ellipse((cx - 4 * S, cy - 4 * S, cx + 4 * S, cy + 4 * S), fill=dark)

out = os.path.join(ASSETS, "Art", "Items", "pocket_watch.png")
img.resize((160, 160), Image.LANCZOS).save(out)
print("saved", out)
