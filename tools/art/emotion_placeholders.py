"""Placeholder emotion faces: Assets/Art/Portraits/Emotions/<NpcId>_<emotionId>.png (512x512).

Each face is a head crop of the NPC's portrait (or Stelle's own blank face) with a
drawn mood mark. They are stand-ins for the team's art: overwrite a PNG with the
same name and keep its .meta, nothing else changes.

This script only creates files that are missing (and their .meta), so it never
replaces art someone drew. Pass --force to regenerate the placeholders.
"""
import hashlib
import io
import math
import os
import sys

from PIL import Image, ImageDraw, ImageEnhance

from paths import ASSETS

SIZE = 512
EMOTIONS = ["neutral", "happy", "sad", "angry", "surprised", "thinking", "nervous", "embarrassed"]
PORTRAITS = os.path.join(ASSETS, "Art", "Portraits")
OUT = os.path.join(PORTRAITS, "Emotions")
SOURCES = {
    # npc: (source image, crop box in source pixels)
    # The whole head with a little room above it: on a transparent
    # background a crop through the hair shows as a hard flat edge.
    "Alice": ("Alice.png", (205, 75, 715, 585)),
    "Rina": ("Rina_Portrait.png", (170, 140, 690, 660)),
    "Sena": ("Sena_Portrait.png", (160, 140, 680, 660)),
    "Stelle": ("Emotions/Stelle_blank.png", None),
}
# Stelle's drawn faces cover these ids already (see aliases in Stelle.asset).
SKIP = {("Stelle", "neutral"), ("Stelle", "sad"), ("Stelle", "surprised"), ("Stelle", "embarrassed")}
META_TEMPLATE = os.path.join(OUT, "Stelle_shock.png.meta")


def guid_for(name):
    return hashlib.md5(("emotion-placeholder/" + name).encode("utf-8")).hexdigest()


def base(npc):
    src, box = SOURCES[npc]
    im = Image.open(os.path.join(PORTRAITS, src)).convert("RGBA")
    if box:
        im = im.crop(box)
    # Keep the portrait's own transparency: the emotion box sits over the
    # dialogue panel, so a white square would show around the head.
    return im.resize((SIZE, SIZE), Image.LANCZOS)


def tint(im, color, amount):
    """Colours the character only; the transparent background stays clear."""
    overlay = Image.new("RGBA", im.size, color + (int(255 * amount),))
    out = Image.alpha_composite(im, overlay)
    out.putalpha(im.getchannel("A"))
    return out


def desaturate(im, factor):
    out = ImageEnhance.Color(im).enhance(factor)
    out.putalpha(im.getchannel("A"))
    return out


def mark(im, emotion):
    d = ImageDraw.Draw(im)
    # Marks sit on the dark dialogue panel now that the background is clear:
    # light ink; the thought bubble keeps dark dots on its white fill.
    ink = (240, 236, 228, 255)
    dark = (30, 30, 40, 255)
    if emotion == "happy":
        im = tint(im, (255, 214, 140), 0.12)
        d = ImageDraw.Draw(im)
        for cx, cy, r in ((440, 70, 26), (480, 140, 16), (395, 120, 12)):
            d.polygon([(cx, cy - r), (cx + r * 0.3, cy - r * 0.3), (cx + r, cy), (cx + r * 0.3, cy + r * 0.3),
                       (cx, cy + r), (cx - r * 0.3, cy + r * 0.3), (cx - r, cy), (cx - r * 0.3, cy - r * 0.3)],
                      fill=(255, 196, 60, 255), outline=ink)
    elif emotion == "sad":
        im = desaturate(tint(im, (90, 120, 190), 0.18), 0.7)
        d = ImageDraw.Draw(im)
        for x in range(40, 200, 30):
            d.line((x, 10, x, 90), fill=(150, 175, 230, 220), width=4)
        d.ellipse((430, 300, 470, 360), fill=(150, 200, 255, 255), outline=ink, width=3)
        d.polygon([(450, 260), (433, 315), (467, 315)], fill=(150, 200, 255, 255))
    elif emotion == "angry":
        im = tint(im, (220, 60, 50), 0.12)
        d = ImageDraw.Draw(im)
        cx, cy = 440, 80
        for a in (45, 135, 225, 315):
            r = math.radians(a)
            d.arc((cx + math.cos(r) * 26 - 24, cy + math.sin(r) * 26 - 24, cx + math.cos(r) * 26 + 24,
                   cy + math.sin(r) * 26 + 24), a + 90, a + 270, fill=(210, 30, 30, 255), width=9)
    elif emotion == "surprised":
        for i, x in enumerate((40, 80)):
            d.polygon([(x, 30), (x + 26, 30), (x + 18, 120), (x + 8, 120)], fill=ink)
            d.ellipse((x + 4, 132, x + 22, 150), fill=ink)
        for a in (-40, -10, 20):
            r = math.radians(a)
            d.line((150, 100, 150 + math.cos(r) * 50, 100 + math.sin(r) * 50), fill=ink, width=6)
    elif emotion == "thinking":
        d.ellipse((330, 20, 500, 140), fill=(255, 255, 255, 235), outline=dark, width=5)
        d.ellipse((330, 150, 360, 180), fill=(255, 255, 255, 235), outline=dark, width=4)
        for x in (370, 415, 460):
            d.ellipse((x - 12, 70, x + 12, 94), fill=dark)
    elif emotion == "nervous":
        im = tint(im, (160, 190, 220), 0.08)
        d = ImageDraw.Draw(im)
        d.ellipse((420, 120, 470, 190), fill=(170, 220, 255, 255), outline=ink, width=4)
        d.polygon([(445, 70), (422, 140), (468, 140)], fill=(170, 220, 255, 255))
        d.line((445, 74, 424, 138), fill=ink, width=4)
        d.line((445, 74, 466, 138), fill=ink, width=4)
        for y in (40, 70):
            d.line([(30 + i * 12, y + (8 if i % 2 else -8)) for i in range(10)], fill=ink, width=4)
    elif emotion == "embarrassed":
        im = tint(im, (255, 150, 170), 0.12)
        d = ImageDraw.Draw(im)
        for x0 in (150, 330):
            for k in range(3):
                d.line((x0 + k * 18, 330, x0 + k * 18 + 18, 300), fill=(230, 70, 110, 255), width=6)
    return im


def write_meta(path, guid):
    if os.path.exists(path + ".meta"):
        return
    text = io.open(META_TEMPLATE, encoding="utf-8").read()
    lines = text.splitlines(True)
    lines = ["guid: %s\n" % guid if l.startswith("guid:") else l for l in lines]
    io.open(path + ".meta", "w", encoding="utf-8", newline="").write("".join(lines))


def main(force):
    made = 0
    for npc in SOURCES:
        face = None
        for emotion in EMOTIONS:
            if (npc, emotion) in SKIP:
                continue
            name = "%s_%s.png" % (npc, emotion)
            path = os.path.join(OUT, name)
            if os.path.exists(path) and not force:
                continue
            face = face or base(npc)
            mark(face.copy(), emotion).convert("RGBA").save(path)
            write_meta(path, guid_for(name))
            made += 1
    print("placeholders written:", made)


if __name__ == "__main__":
    main("--force" in sys.argv)
