"""Pixel-art pieces of Room01's two-hand box (Assets/Resources/Props/).

The box is built at runtime by CompanionStationInteraction from separate
pieces so the lid can lift as the two of you pull and open at the end:

* TwoHandBox_Body.png  the wooden chest, 28x18 px
* TwoHandBox_Lid.png   its lid, 30x8 px
* TwoHandBox_Grip.png  one brass handle, 4x10 px (tinted blue for the
                       companion's side and gold for the player's while held)
* TwoHandBox_Note.png  the note inside, 12x8 px

All are imported at 36 pixels per unit with Point filtering, so the body is
0.78 units wide. Run:  python tools/art/two_hand_box.py
"""
import os

from PIL import Image

from paths import ASSETS

OUT = os.path.join(ASSETS, "Resources", "Props")

OUTLINE = (40, 24, 14, 255)
WOOD = (122, 78, 42, 255)
WOOD_LIGHT = (152, 102, 56, 255)
WOOD_DARK = (92, 56, 30, 255)
PLANK = (78, 46, 24, 255)
BRASS = (222, 172, 74, 255)
BRASS_LIGHT = (250, 214, 128, 255)
BRASS_DARK = (150, 106, 40, 255)
INSIDE = (34, 20, 12, 255)


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name)
    img.save(path)
    print("saved", path)


def body():
    w, h = 28, 18
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = img.load()
    for y in range(h):
        for x in range(w):
            if x in (0, w - 1) or y in (0, h - 1):
                px[x, y] = OUTLINE
            elif y <= 2:
                px[x, y] = INSIDE                    # the open top shows dark
            elif y in (8, 13):
                px[x, y] = PLANK                     # plank seams
            elif y == 3 or x == 1:
                px[x, y] = WOOD_LIGHT
            elif y >= h - 3 or x == w - 2:
                px[x, y] = WOOD_DARK
            else:
                px[x, y] = WOOD
    # wood grain
    for (x, y) in [(5, 5), (6, 5), (17, 6), (18, 6), (9, 11), (10, 11), (21, 10), (4, 15), (23, 15), (24, 15)]:
        px[x, y] = WOOD_DARK
    # brass corners
    for (x0, y0) in [(1, 3), (w - 4, 3), (1, h - 4), (w - 4, h - 4)]:
        for dy in range(3):
            for dx in range(3):
                px[x0 + dx, y0 + dy] = BRASS if (dx + dy) % 3 else BRASS_LIGHT
    # clasp in the middle
    for y in range(3, 11):
        for x in range(12, 16):
            px[x, y] = OUTLINE if x in (12, 15) or y == 10 else (BRASS_LIGHT if x == 13 else BRASS)
    px[13, 7] = px[14, 7] = OUTLINE                  # keyhole-like slot
    save(img, "TwoHandBox_Body.png")


def lid():
    w, h = 30, 8
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = img.load()
    for y in range(h):
        for x in range(w):
            rounded = (y == 0 and (x < 2 or x > w - 3)) or (y == 1 and (x < 1 or x > w - 2))
            if rounded:
                continue
            edge = y == h - 1 or x in (0, w - 1) or (y == 0) or (y == 1 and (x in (1, w - 2)))
            if edge:
                px[x, y] = OUTLINE
            elif y == 2 or (y == 1):
                px[x, y] = WOOD_LIGHT
            elif y == h - 2:
                px[x, y] = WOOD_DARK
            else:
                px[x, y] = WOOD
    for x in range(1, w - 1):                          # brass band
        if 0 < x < w - 1:
            px[x, 4] = BRASS if x % 4 else BRASS_LIGHT
    for y in range(2, h - 1):
        for x in (13, 14, 15, 16):
            px[x, y] = BRASS if x in (14, 15) else BRASS_DARK
    save(img, "TwoHandBox_Lid.png")


def grip():
    w, h = 4, 10
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = img.load()
    for y in range(h):
        for x in range(w):
            if y in (0, h - 1) or x == 0 or x == w - 1:
                px[x, y] = OUTLINE
            else:
                px[x, y] = BRASS_LIGHT if x == 1 else BRASS
    for y in range(3, 7):
        px[2, y] = BRASS_DARK                          # where the hand goes
    save(img, "TwoHandBox_Grip.png")


def note():
    w, h = 12, 8
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = img.load()
    for y in range(h):
        for x in range(w):
            px[x, y] = OUTLINE if x in (0, w - 1) or y in (0, h - 1) else (244, 234, 204, 255)
    for (y, x0, x1) in [(2, 2, 9), (4, 2, 7), (5, 8, 9)]:
        for x in range(x0, x1 + 1):
            px[x, y] = (120, 98, 80, 255)
    save(img, "TwoHandBox_Note.png")


if __name__ == "__main__":
    body()
    lid()
    grip()
    note()
