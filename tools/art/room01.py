"""Room01 "ห้องทำงานเก่า": an ordinary study, dark and quietly wrong.
Built from Assets Source 1 (Inside_C / Inside_E / A4 / A5)."""
import os
import random

import numpy as np
from PIL import Image, ImageDraw

from compose_lib import Room, sprite, region, up, trim, cobweb, pixel_canvas, PX, FLOOR
from paths import SP


def split_lower(s):
    """C105 holds two desks stacked; keep the lower one (with drawers)."""
    a = np.asarray(s)[..., 3] > 10
    rows = np.where(~a.any(axis=1))[0]
    mid = [r for r in rows if 20 < r < s.height - 20]
    cut = mid[0] if mid else s.height // 2
    return trim(s.crop((0, cut, s.width, s.height)))


def painting():
    """The puzzle painting: a small moonlit castle in a gilt frame, drawn as
    pixel art at 1x so it scales like the pack."""
    frame = sprite("C", 94)            # empty dark frame 42x35
    im, d = pixel_canvas(frame.width, frame.height)
    iw0, ih0, iw1, ih1 = 4, 4, frame.width - 5, frame.height - 5
    for y in range(ih0, ih1):
        t = (y - ih0) / (ih1 - ih0)
        c = (int(18 + 22 * t), int(24 + 18 * t), int(48 + 10 * t), 255)
        d.line((iw0, y, iw1, y), fill=c)
    d.ellipse((iw1 - 11, ih0 + 2, iw1 - 6, ih0 + 7), fill=(214, 220, 196, 255))       # moon
    d.polygon((iw0, ih1, iw0 + 10, ih1 - 9, iw0 + 20, ih1 - 4, iw1, ih1 - 11, iw1, ih1), fill=(20, 26, 30, 255))  # hills
    cx = iw0 + 13
    d.rectangle((cx - 4, ih1 - 16, cx + 4, ih1 - 7), fill=(28, 30, 40, 255))            # castle
    d.rectangle((cx - 6, ih1 - 19, cx - 3, ih1 - 7), fill=(28, 30, 40, 255))
    d.rectangle((cx + 3, ih1 - 21, cx + 6, ih1 - 7), fill=(28, 30, 40, 255))
    d.point((cx, ih1 - 12), fill=(230, 190, 90, 255))                                    # one lit window
    d.line((iw0, ih1 - 1, iw1, ih1 - 1), fill=(40, 60, 70, 255))                         # lake
    im.alpha_composite(frame)
    # a little gilt so it reads as a painting, not an empty frame
    g = ImageDraw.Draw(im)
    g.rectangle((0, 0, im.width - 1, im.height - 1), outline=(150, 112, 56, 255))
    return im


def padlock_on(s):
    """Hang a small brass padlock on the drawer chest."""
    s = s.copy()
    d = ImageDraw.Draw(s)
    cx, cy = s.width // 2, s.height // 2 + 4
    d.arc((cx - 3, cy - 6, cx + 3, cy), 180, 360, fill=(150, 150, 160, 255))
    d.rectangle((cx - 3, cy - 2, cx + 3, cy + 3), fill=(190, 150, 60, 255))
    d.point((cx, cy), fill=(40, 30, 20, 255))
    return s


def tally(img, x, y, marks, color=(210, 205, 190, 120)):
    """Nights counted into the wallpaper: groups of five (four strokes and a
    strike), then single strokes for the rest. The story needs an exact
    count the player can read (docs/STORY_BIBLE_TH.md)."""
    d = ImageDraw.Draw(img)
    groups, rest = divmod(marks, 5)
    for g in range(groups + (1 if rest else 0)):
        gx = x + (g % 6) * 34
        gy = y + (g // 6) * 30
        strokes = 4 if g < groups else rest
        for k in range(strokes):
            d.line((gx + k * 6, gy, gx + k * 6 + 1, gy + 20), fill=color, width=2)
        if g < groups:
            d.line((gx - 3, gy + 16, gx + 22, gy + 4), fill=color, width=2)


def door_chain(img, left, right, y):
    """A chain across the door's latch side with a small three-dial lock and
    a brass plaque under it (Room01 line B: the code 703)."""
    d = ImageDraw.Draw(img)
    metal, dark = (196, 196, 206, 255), (90, 90, 98, 255)
    span = right - left
    lock_x = left + span // 2
    for i in range(0, span + 1, 7):                       # links, sagging to the lock
        x = left + i
        t = abs(x - lock_x) / max(1, span / 2)
        yy = int(y + 14 * (1 - t * t))
        if i % 14 == 0:
            d.ellipse((x - 4, yy - 3, x + 4, yy + 3), outline=metal, width=2)
        else:
            d.line((x - 3, yy, x + 3, yy), fill=metal, width=2)
    for sx in (left, right):                              # staples on door and frame
        d.rectangle((sx - 3, y - 6, sx + 3, y + 4), fill=dark)
    ly = y + 16
    d.arc((lock_x - 7, ly - 10, lock_x + 7, ly + 2), 180, 360, fill=metal, width=3)
    d.rectangle((lock_x - 10, ly - 3, lock_x + 10, ly + 14), fill=(176, 138, 58, 255))
    for k in (-6, 0, 6):                                   # three dials
        d.rectangle((lock_x + k - 2, ly + 1, lock_x + k + 2, ly + 10), fill=(60, 48, 30, 255))
    d.rectangle((lock_x - 9, ly + 18, lock_x + 9, ly + 26), fill=(196, 160, 80, 255))   # plaque
    d.line((lock_x - 6, ly + 22, lock_x + 6, ly + 22), fill=(90, 70, 40, 255))


def clock_face(hands):
    """The pack's wall clock with its hands redrawn. "three" stops at 03:00
    (Room01); "two_fifty_nine" is the same night one minute earlier (Room04)."""
    s = sprite("C", 22).copy()
    px = s.load()
    face, hand = px[10, 12], px[15, 14]
    for yy in range(8, 20):                 # wipe the pack's hands, keep ticks and rim
        for xx in range(13, 20):
            px[xx, yy] = face
    for yy in (14, 15):                     # pivot
        px[15, yy] = hand
    for xx in range(16, 21):                # hour hand on the 3
        px[xx, 14] = hand
    minute = [(15, yy) for yy in range(6, 14)]
    if hands == "two_fifty_nine":           # minute hand a breath short of 12
        minute = [(15, yy) for yy in range(9, 14)] + [(14, yy) for yy in range(6, 9)]
    for xx, yy in minute:
        px[xx, yy] = hand
    return s


def build():
    r = Room(seed=11)
    # ---- structure
    wall = region("A4", (192, 383 + 32, 288, 479))       # green stripes + wainscot band
    r.wall(wall)
    wood = [region("A5", (0, 240, 48, 288)), region("A5", (48, 240, 96, 288))]
    r.floor(wood, darken=0.68)
    r.frame()

    # ---- back wall, left to right
    r.place(sprite("C", 112), 215, 336, name="bookshelf_a")
    r.place(sprite("C", 109), 345, 336, name="bookshelf_b")
    win = r.place(sprite("C", 2), 568, 272, name="window", shadow=False)
    curtain = trim(region("D", (48, 548, 96, 646)))       # red curtain
    r.place(curtain, win[0] - 6, win[3] + 12, k=2, shadow=False)
    r.place(curtain, win[2] + 6, win[3] + 12, k=2, shadow=False, flip=True)
    three_am = os.environ.get("ROOM01_THREE_AM") == "1"
    r.place(clock_face("two_fifty_nine" if three_am else "three"), 770, 214, name="wall_clock", shadow=False)
    paint = r.place(painting(), 960, 250, rotate=0.0 if three_am else -4.0, name="painting", shadow=False)
    board = sprite("C", 95)                                  # pinned notes
    r.place(board, 1150, 200, k=3, name="notes", shadow=False)
    r.place(sprite("C", 14), 1300, 336, name="sideboard")
    door = r.place(sprite("E", 19), 1580, 304, k=3, name="door", shadow=False)
    tally(r.img, 1426, 70, 8 if three_am else 7)
    if not three_am:                                     # in Room04 the chain is already open
        door_chain(r.img, 1588, 1648, 150)

    # ---- floor
    rug = sprite("E", 0)
    r.place(rug, 1010, 860, k=3, name="rug", shadow=False)
    r.place(sprite("C", 106), 500, 520, name="desk_chair", shadow=False)
    desk = split_lower(sprite("C", 105))
    r.place(desk, 470, 610, name="desk")
    book = sprite("C", 24)
    r.place(book, 430, 520, k=3, shadow=False)
    drawer = padlock_on(sprite("C", 101))
    r.place(drawer, 708, 600, name="drawer")
    # seen from behind, facing the side table and the back wall
    r.place(sprite("C", 27), 1470, 860, name="sofa")
    r.place(sprite("C", 113), 1470, 700, k=3, name="side_table")
    r.place(sprite("C", 21), 1712, 430, name="plant")
    r.place(sprite("C", 64), 214, 940, k=3, name="plant_pot")
    r.place(sprite("C", 88), 330, 936, k=3, name="book_pile")
    # a chair knocked onto its back, and papers drifting away from the desk
    pd = ImageDraw.Draw(r.img)
    for (px, py, a) in ((600, 660, 12), (660, 700, -20), (730, 760, 35), (560, 720, -8), (900, 700, 18)):
        paper = Image.new("RGBA", (26, 32), (206, 198, 176, 255))
        ImageDraw.Draw(paper).line((4, 8, 20, 8), fill=(120, 110, 100, 255))
        ImageDraw.Draw(paper).line((4, 14, 18, 14), fill=(120, 110, 100, 255))
        paper = paper.rotate(a, expand=True)
        r.img.alpha_composite(paper, (px, py))
    for c in ((150, 300, 0), (1770, 300, 90)):
        cobweb(r.img, *c, size=90, alpha=45)

    # ---- light: a desk lamp left on, candles on the sideboard, the moon
    r.glow(470, 470, 300, (1.0, 0.7, 0.36), 0.9)
    r.glow(470, 470, 40, (1.0, 0.85, 0.6), 0.6)
    sb = r.layout["sideboard"]
    for fx in (sb[0] + 18, sb[0] + 34):
        r.glow(fx, sb[1] + 20, 90, (1.0, 0.7, 0.35), 0.35)
    r.glow(1580, 150, 120, (0.4, 0.55, 0.8), 0.12)     # cold draught at the door
    # Room04 is this room at 02:59: never write it over the Room01 image
    out = os.path.join(SP, "Room04_Study_ThreeAM.png" if three_am else "Room01_Study_Dark.png")
    r.finish(out, ambient=0.52 if three_am else 0.46, grade=(0.8, 0.86, 1.0), desat=0.28,
             moon_strength=0.9 if three_am else 0.55,
             moon=(win[0] + 40, win[1] + 30, win[2] - 40, 640, 300))
    print("saved", out)


if __name__ == "__main__":
    build()
