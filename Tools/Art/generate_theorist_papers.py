"""The conspiracy theorist's papers on his walls (Scripts/Core/Level/TheoristFlat.cs PaperSize, the same order and sizes):
a newspaper clipping, a page of scribbles, a photograph circled in red, a house plan with a red cross, a street map with
pins, a typed list struck through, an eye in a triangle, a page with blacked-out lines; and the cover of a manila folder.

Run:  python Tools/Art/generate_theorist_papers.py  → Assets/_Game/Art/Textures/Theorist/paper_<n>.png, folder.png
No words: the scribbles are unreadable on purpose (texts for the player are keys; the folder's stamp is a world text).
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Art", "Textures", "Theorist")
PX = 1400  # pixels per metre

# width, height in metres — TheoristFlat.PaperSize
PAPERS = [(0.16, 0.22), (0.15, 0.20), (0.15, 0.11), (0.30, 0.21), (0.30, 0.24), (0.21, 0.30), (0.20, 0.20), (0.21, 0.30)]

PAPER = (236, 230, 212)
NEWS = (214, 208, 190)
INK = (40, 42, 48)
BLUE = (38, 58, 120)
RED = (178, 34, 30)


def sheet(i, color):
    w, h = PAPERS[i]
    im = Image.new("RGB", (int(w * PX), int(h * PX)), color)
    # stains and wear
    d = ImageDraw.Draw(im, "RGBA")
    for _ in range(6):
        x, y, r = random.uniform(0, im.width), random.uniform(0, im.height), random.uniform(10, 60)
        d.ellipse((x - r, y - r, x + r, y + r), fill=(120, 90, 40, random.randint(6, 18)))
    return im, d


def scribble(d, x, y, length, color, size=1.0, width=2):
    """A line of handwriting nobody can read: loops along a wavy base."""
    pts, t = [], 0.0
    while t < length:
        k = random.uniform(5, 9) * size
        hgt = random.uniform(4, 11) * size
        pts.append((x + t, y - hgt * (0.4 + 0.6 * abs(math.sin(t * 0.7)))))
        pts.append((x + t + k * 0.5, y + random.uniform(-1, 2) * size))
        t += k
        if random.random() < 0.12:
            d.line(pts, fill=color, width=width, joint="curve")
            pts, t = [], t + 9 * size
    if len(pts) > 1:
        d.line(pts, fill=color, width=width, joint="curve")


def typed(d, x, y, length, color=INK, size=1.0):
    """A typed line: short grey blocks for words."""
    t = 0.0
    while t < length:
        wl = random.uniform(12, 40) * size
        wl = min(wl, length - t)
        d.rectangle((x + t, y - 3 * size, x + t + wl, y + 3 * size), fill=color + (200,) if len(color) == 3 else color)
        t += wl + 7 * size


def circle(d, cx, cy, rx, ry, color=RED, width=5):
    pts = []
    for k in range(0, 66):
        a = -0.5 + k / 60 * (2 * math.pi + 0.5)
        r = 1 + 0.06 * math.sin(a * 3)
        pts.append((cx + rx * r * math.cos(a), cy + ry * r * math.sin(a)))
    d.line(pts, fill=color, width=width, joint="curve")


def clipping():
    im, d = sheet(0, NEWS)
    W, H = im.size
    d.rectangle((14, 14, W - 14, 40), fill=INK + (230,))                       # the headline
    d.rectangle((14, 52, W * 0.55, 140), fill=(110, 108, 100, 255))            # a grainy photo
    for k in range(10):
        typed(d, W * 0.58, 60 + k * 9, W * 0.36, (90, 90, 90), 0.5)
    for col in range(2):
        for k in range(16):
            typed(d, 14 + col * (W - 28) / 2, 156 + k * 9, (W - 40) / 2, (90, 90, 90), 0.5)
    circle(d, W * 0.32, 95, W * 0.27, 52)
    d.line((W * 0.6, 40, W * 0.9, 10), fill=RED, width=4)
    return im


def notes():
    im, d = sheet(1, PAPER)
    W, H = im.size
    for k in range(1, 18):
        d.line((0, k * 16, W, k * 16), fill=(150, 170, 200, 120), width=1)
    d.line((30, 0, 30, H), fill=(200, 90, 90, 140), width=1)
    for k in range(1, 17):
        if random.random() < 0.85:
            scribble(d, 38, k * 16 - 2, random.uniform(W * 0.4, W - 50), BLUE, 0.9)
    for _ in range(3):
        y = random.randint(2, 15) * 16
        d.line((36, y + 3, W - 16, y + 3), fill=RED, width=3)
    for k in range(3):
        d.line((W - 30 + k * 7, 20, W - 32 + k * 7, 48), fill=RED, width=4)
        d.ellipse((W - 34 + k * 7, 54, W - 28 + k * 7, 60), fill=RED)
    return im


def photo():
    im, d = sheet(2, (245, 245, 240))
    W, H = im.size
    d.rectangle((10, 10, W - 10, H - 30), fill=(70, 76, 80))
    # a robot's dark shape in the grain: a body, a head, legs
    d.rectangle((W * 0.42, H * 0.25, W * 0.6, H * 0.55), fill=(30, 32, 34))
    d.ellipse((W * 0.45, H * 0.12, W * 0.57, H * 0.27), fill=(30, 32, 34))
    d.ellipse((W * 0.5, H * 0.17, W * 0.53, H * 0.2), fill=(220, 60, 40))
    for sx in (-1, 1):
        d.line((W * 0.51 + sx * 8, H * 0.55, W * 0.51 + sx * 30, H * 0.68), fill=(30, 32, 34), width=6)
    im2 = im.filter(ImageFilter.GaussianBlur(1.2))
    d = ImageDraw.Draw(im2, "RGBA")
    circle(d, W * 0.51, H * 0.38, W * 0.17, H * 0.3, width=4)
    for k in range(3):
        scribble(d, 20 + k * 40, H - 12, 26, RED, 0.7, 2)
    return im2


def plan():
    im, d = sheet(3, (205, 218, 232))
    W, H = im.size
    pen = (40, 70, 140)
    d.rectangle((20, 20, W - 20, H - 20), outline=pen, width=4)
    for x in (W * 0.35, W * 0.62):
        d.line((x, 20, x, H - 20), fill=pen, width=3)
    d.line((20, H * 0.5, W * 0.35, H * 0.5), fill=pen, width=3)
    d.line((W * 0.62, H * 0.42, W - 20, H * 0.42), fill=pen, width=3)
    for (x, y) in ((W * 0.2, H * 0.5), (W * 0.35, H * 0.3), (W * 0.62, H * 0.7)):
        d.rectangle((x - 10, y - 3, x + 10, y + 3), fill=(205, 218, 232))
    cx, cy = W * 0.78, H * 0.7
    d.line((cx - 30, cy - 30, cx + 30, cy + 30), fill=RED, width=7)
    d.line((cx - 30, cy + 30, cx + 30, cy - 30), fill=RED, width=7)
    d.line((W * 0.2, H * 0.75, cx - 34, cy + 4), fill=RED, width=3)
    scribble(d, 30, H - 30, W * 0.4, RED, 0.8, 3)
    return im


def street_map():
    im, d = sheet(4, (226, 222, 200))
    W, H = im.size
    for _ in range(9):
        if random.random() < 0.5:
            y = random.uniform(0, H)
            d.line((0, y, W, y + random.uniform(-40, 40)), fill=(250, 248, 238), width=random.choice((6, 9, 12)))
        else:
            x = random.uniform(0, W)
            d.line((x, 0, x + random.uniform(-40, 40), H), fill=(250, 248, 238), width=random.choice((6, 9, 12)))
    d.polygon([(W * 0.1, H * 0.7), (W * 0.3, H * 0.62), (W * 0.36, H * 0.9), (W * 0.12, H * 0.95)], fill=(170, 200, 150))
    pins = [(random.uniform(30, W - 30), random.uniform(30, H - 30)) for _ in range(6)]
    d.line(pins, fill=RED, width=2)
    for x, y in pins:
        d.ellipse((x - 7, y - 7, x + 7, y + 7), fill=RED)
    circle(d, pins[2][0], pins[2][1], 34, 30, width=4)
    return im


def struck_list():
    im, d = sheet(5, PAPER)
    W, H = im.size
    typed(d, 24, 30, W * 0.5, INK, 1.2)
    for k in range(22):
        y = 70 + k * 16
        typed(d, 30, y, random.uniform(W * 0.4, W - 60), (70, 70, 70), 0.6)
        if random.random() < 0.45:
            d.line((24, y, W - 24, y + random.uniform(-3, 3)), fill=RED, width=3)
    scribble(d, W * 0.4, H - 26, W * 0.5, BLUE, 1.0, 3)
    return im


def symbol():
    im, d = sheet(6, PAPER)
    W, H = im.size
    tri = [(W * 0.5, H * 0.12), (W * 0.9, H * 0.84), (W * 0.1, H * 0.84)]
    d.line(tri + [tri[0]], fill=INK, width=6, joint="curve")
    d.ellipse((W * 0.34, H * 0.46, W * 0.66, H * 0.66), outline=INK, width=5)
    d.ellipse((W * 0.45, H * 0.51, W * 0.55, H * 0.61), fill=INK)
    for k in range(9):
        a = math.pi * (0.1 + 0.8 * k / 8)
        d.line((W * 0.5 - math.cos(a) * W * 0.2, H * 0.56 - math.sin(a) * H * 0.16,
                W * 0.5 - math.cos(a) * W * 0.27, H * 0.56 - math.sin(a) * H * 0.23), fill=INK, width=3)
    circle(d, W * 0.5, H * 0.56, W * 0.24, H * 0.18, width=5)
    for k in range(4):
        d.line((W * 0.08 + k * 16, H * 0.93, W * 0.12 + k * 16, H * 0.97), fill=RED, width=4)
    return im


def redacted():
    im, d = sheet(7, PAPER)
    W, H = im.size
    d.rectangle((24, 20, 90, 50), outline=RED, width=4)
    for k in range(24):
        y = 70 + k * 15
        x = 26
        while x < W - 40:
            wl = random.uniform(20, 70)
            if random.random() < 0.3:
                d.rectangle((x, y - 6, min(x + wl * 1.6, W - 26), y + 6), fill=(18, 18, 20))
                x += wl * 1.6 + 8
            else:
                typed(d, x, y, min(wl, W - 30 - x), (80, 80, 80), 0.55)
                x += wl + 8
    return im


def folder():
    """A manila folder's cover, its tab on top (the stamp is a world text over it)."""
    im = Image.new("RGB", (480, 360), (205, 170, 112))
    d = ImageDraw.Draw(im, "RGBA")
    for _ in range(40):
        x, y = random.uniform(0, 480), random.uniform(0, 360)
        d.line((x, y, x + random.uniform(-60, 60), y + random.uniform(-2, 2)), fill=(150, 110, 60, 30), width=2)
    d.rectangle((0, 0, 479, 359), outline=(160, 125, 75), width=6)
    d.rectangle((40, 250, 300, 262), fill=(60, 60, 60, 90))   # a typed line on the label strip
    d.rectangle((40, 280, 220, 292), fill=(60, 60, 60, 90))
    return im


def main():
    os.makedirs(OUT, exist_ok=True)
    for i, make in enumerate((clipping, notes, photo, plan, street_map, struck_list, symbol, redacted)):
        random.seed(1000 + i)
        make().save(os.path.join(OUT, f"paper_{i}.png"))
    random.seed(77)
    folder().save(os.path.join(OUT, "folder.png"))
    print("ok", OUT)


main()
