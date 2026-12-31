"""Pixel-art item icons for the item popup, matching the game's pixel rooms.

Each icon is drawn on a 64x64 grid and scaled x4 with nearest-neighbour to
256x256, so it stays crisp (its .meta uses Point filtering).

* paper.png        Room01: the folded note from under the desk edge, with
                   the numbers 2 9 5 4 the item text quotes. No arrow: the
                   arrow is found later by holding the margin to the lamp.
* pocket_watch.png Room04: A. Wells' old brass pocket watch, lid open,
                   hands just short of three (02:59) and the red second
                   hand that still moves.

Run:  python tools/art/item_icons.py
"""
import math
import os

from PIL import Image

from paths import ASSETS

GRID = 64
SCALE = 4
OUT = os.path.join(ASSETS, "Art", "Items")


def canvas():
    return Image.new("RGBA", (GRID, GRID), (0, 0, 0, 0))


def put(img, x, y, c):
    if 0 <= x < GRID and 0 <= y < GRID:
        img.putpixel((int(x), int(y)), c)


def save(img, name):
    path = os.path.join(OUT, name)
    img.resize((GRID * SCALE, GRID * SCALE), Image.NEAREST).save(path)
    print("saved", path)


# ------------------------------------------------------------------ paper

DIGITS = {  # 3x5
    "2": ["111", "001", "111", "100", "111"],
    "9": ["111", "101", "111", "001", "111"],
    "5": ["111", "100", "111", "001", "111"],
    "4": ["101", "101", "111", "001", "001"],
}


def paper():
    img = canvas()
    outline = (66, 46, 32, 255)
    fill = (236, 224, 194, 255)
    shade = (214, 198, 160, 255)
    crease = (200, 182, 142, 255)
    ink = (58, 46, 66, 255)
    faint = (150, 128, 104, 255)
    left, top, right, bottom = 12, 7, 51, 57
    ear = 9                                     # folded top-right corner

    for y in range(top, bottom + 1):
        for x in range(left, right + 1):
            if x - (right - ear) > y - top:       # cut corner
                continue
            edge = x in (left, right) or y in (top, bottom) or x - (right - ear) == y - top
            if edge:
                put(img, x, y, outline)
            elif x >= right - 2 or y >= bottom - 2:
                put(img, x, y, shade)
            else:
                put(img, x, y, fill)
    # the folded flap, darker, lying on the page
    for i in range(1, ear):
        for j in range(1, i + 1):
            put(img, right - ear + j, top + i, crease if j < i else outline)
    for i in range(ear + 1):
        put(img, right - ear, top + i, outline)
        put(img, right - ear + i, top + ear, outline)
    # the fold across the middle
    for x in range(left + 1, right):
        put(img, x, 33, crease)
        put(img, x, 34, (246, 238, 214, 255))
    # handwriting above and below
    seed = 7
    for row in (13, 17, 21, 26, 45, 49, 53):
        x = left + 4
        stop = right - (11 if row < top + ear + 2 else 4)
        while x < stop:
            seed = (seed * 37 + 11) % 97
            word = 2 + seed % 5
            for k in range(word):
                if x + k < stop:
                    put(img, x + k, row + (1 if (seed + k) % 4 == 0 else 0), faint)
            x += word + 2
    # 2 . 9 . 5 . 4
    x = left + 6
    for i, ch in enumerate("2954"):
        for r, bits in enumerate(DIGITS[ch]):
            for c, b in enumerate(bits):
                if b == "1":
                    put(img, x + c, 38 + r, ink)
        if i < 3:
            put(img, x + 5, 40, ink)
        x += 8
    # a worn, faded corner (the mark on the edge)
    for (dx, dy) in [(1, 0), (2, 0), (1, 1), (2, 1), (3, 1), (2, 2), (3, 2), (1, 2)]:
        put(img, left + dx, bottom - 3 - dy, shade)
    # a few age spots
    for (sx, sy) in [(20, 29), (41, 24), (36, 51), (17, 50)]:
        put(img, sx, sy, (206, 184, 140, 255))
    save(img, "paper.png")


# ------------------------------------------------------------ pocket watch

def ring(img, cx, cy, r_out, r_in, color_at):
    for y in range(GRID):
        for x in range(GRID):
            d = math.hypot(x + 0.5 - cx, y + 0.5 - cy)
            if r_in <= d < r_out:
                c = color_at(x + 0.5 - cx, y + 0.5 - cy, d)
                if c:
                    put(img, x, y, c)


def hand(img, cx, cy, angle_deg, length, color, width=1):
    a = math.radians(angle_deg)
    steps = int(length * 3)
    for s in range(steps + 1):
        t = s / 3.0
        x = cx + math.sin(a) * t
        y = cy - math.cos(a) * t
        put(img, math.floor(x), math.floor(y), color)
        if width > 1:
            put(img, math.floor(x + math.cos(a) * 0.9), math.floor(y + math.sin(a) * 0.9), color)


def pocket_watch():
    img = canvas()
    outline = (58, 38, 16, 255)
    brass = (200, 150, 62, 255)
    light = (242, 204, 116, 255)
    dark = (146, 102, 38, 255)
    face = (242, 232, 204, 255)
    face_shade = (220, 206, 170, 255)
    ink = (52, 40, 30, 255)
    red = (178, 42, 42, 255)
    cx, cy = 37.0, 37.0

    # chain, falling away to the lower right
    # hangs from the bow's right side, links alternating light and dark
    for i in range(46):
        t = i / 45.0
        x = 41 + 20 * t
        y = 13 + 3 * t + 22 * t * t
        put(img, round(x), round(y), outline)
        put(img, round(x), round(y) - 1, brass if (i // 3) % 2 else light)

    # open lid on the left, seen at an angle: an ellipse, inside engraved
    lcx, lcy, rx, ry = 10.5, 37.0, 8.5, 16.5
    for y in range(GRID):
        for x in range(GRID):
            nx, ny = (x + 0.5 - lcx) / rx, (y + 0.5 - lcy) / ry
            d = nx * nx + ny * ny
            if d < 1.0:
                put(img, x, y, outline if d > 0.78 else (dark if nx > 0.3 or ny > 0.5 else brass))
    # engraving inside the lid: "A W" and a scroll line
    for (x, y) in [(7, 30), (8, 29), (9, 30), (7, 31), (9, 31), (8, 31),       # A
                   (11, 29), (11, 30), (12, 31), (13, 30), (14, 31), (15, 30), (15, 29)]:  # W
        put(img, x, y, light)
    for x in range(6, 15):
        put(img, x, 35 + (1 if x % 3 == 0 else 0), light)
    for x in range(7, 14):
        put(img, x, 41 + (1 if x % 3 == 1 else 0), light)
    # hinge
    for y in range(33, 42):
        put(img, 19, y, outline)

    # bow and crown on top
    ring(img, cx, 12.5, 4.6, 2.6, lambda dx, dy, d: outline if d > 3.9 or d < 3.1 else brass)
    for y in range(16, 21):
        for x in range(int(cx) - 2, int(cx) + 2):
            put(img, x, y, outline if x in (int(cx) - 2, int(cx) + 1) or y == 16 else brass)

    # case: outline, brass with light top-left and shadow bottom-right
    def case(dx, dy, d):
        if d > 17.2:
            return outline
        lit = -dx - dy
        if d > 15.6:
            return light if lit > 8 else dark if lit < -10 else brass
        return dark if lit < -6 else brass
    ring(img, cx, cy, 18.0, 13.6, case)
    # face
    ring(img, cx, cy, 13.6, 0, lambda dx, dy, d: outline if d > 12.8 else face_shade if dx + dy > 9 else face)
    # hour marks
    for k in range(12):
        a = math.radians(k * 30)
        rr = 10.5
        x, y = cx + math.sin(a) * rr, cy - math.cos(a) * rr
        put(img, math.floor(x), math.floor(y), ink)
        if k % 3 == 0:
            x2, y2 = cx + math.sin(a) * (rr - 1), cy - math.cos(a) * (rr - 1)
            put(img, math.floor(x2), math.floor(y2), ink)

    # 02:59 — the hour hand nearly on the three, the minute hand a tick short of twelve
    hand(img, cx, cy, 89.5, 6.5, ink, width=2)
    hand(img, cx, cy, -6.0, 9.5, ink)
    hand(img, cx, cy, 140.0, 10.5, red)           # the second hand that never stopped
    put(img, math.floor(cx), math.floor(cy), outline)
    put(img, math.floor(cx) - 1, math.floor(cy), outline)
    # glint on the glass
    for (x, y) in [(29, 28), (30, 27), (31, 27), (29, 29)]:
        put(img, x, y, (255, 255, 250, 255))
    save(img, "pocket_watch.png")


if __name__ == "__main__":
    paper()
    pocket_watch()
