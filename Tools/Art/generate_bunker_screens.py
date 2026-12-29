"""What the bunker's AI shows on its screens: eight grey pictures on one sheet (the material's amber tints them), without a
word on them (nothing to translate): the bunker's plan, its log, the listening trace, a tunnel camera, the power bars,
the net of its posts, its own ring, and a row of bars for the narrow strips.

    python Tools/Art/generate_bunker_screens.py

Writes Assets/_Game/Art/Textures/Screens/screen_bunker.png (4 x 2 cells of 256 x 160, deterministic); which cell a
screen's glass shows is laid by Tools/Blender/bunker_parts.py screen_uvs (SCREEN_COLS, SCREEN_ROWS).
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

W, H, SS = 256, 160, 4
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Art", "Textures", "Screens")


def cell():
    img = Image.new("L", (W * SS, H * SS), 22)
    return img, ImageDraw.Draw(img)


def rect(d, x0, y0, x1, y1, **k):
    if "width" in k:
        k["width"] = int(k["width"] * SS)
    d.rectangle([x0 * SS, y0 * SS, x1 * SS, y1 * SS], **k)


def line(d, pts, fill, width=1.5):
    d.line([c * SS for p in pts for c in p], fill=fill, width=int(width * SS), joint="curve")


def disc(d, x, y, r, **k):
    if "width" in k:
        k["width"] = int(k["width"] * SS)
    d.ellipse([(x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS], **k)


def plan(d, rnd):
    x0, y0, a = 62, 14, 44
    for i in range(3):
        for j in range(3):
            lit = (i, j) in ((0, 0), (1, 1), (2, 0))
            rect(d, x0 + i * a, y0 + j * a, x0 + (i + 1) * a, y0 + (j + 1) * a, fill=70 if lit else 30, outline=190, width=1.5)
    for i, j, across in ((0, 0, 1), (1, 0, 1), (0, 1, 1), (1, 1, 1), (0, 0, 0), (1, 1, 0), (2, 1, 0), (2, 0, 0)):
        x, y = x0 + i * a, y0 + j * a
        if across:
            rect(d, x + a - 2, y + 17, x + a + 2, y + 27, fill=34)
        else:
            rect(d, x + 17, y + a - 2, x + 27, y + a + 2, fill=34)
    disc(d, x0 + 66, y0 + 62, 4.5, fill=255)
    for k in range(5):
        rect(d, 14, 20 + k * 24, 18 + (30, 18, 34, 12, 26)[k], 27 + k * 24, fill=(210, 120, 160, 90, 150)[k])


def log(d, rnd):
    y = 14
    while y < 140:
        x = 14 + rnd.choice((0, 0, 0, 12))
        end = rnd.randint(110, 235)
        while x < end:
            w = rnd.randint(8, 30)
            rect(d, x, y, min(x + w, 240), y + 5, fill=rnd.choice((110, 140, 175, 210)))
            x += w + 6
        y += 11
    rect(d, 14, 144, 24, 151, fill=255)


def trace(d, rnd):
    for k in range(1, 6):
        line(d, [(12, k * 26), (244, k * 26)], 50, 0.7)
    for k in range(1, 9):
        line(d, [(k * 28, 12), (k * 28, 148)], 50, 0.7)
    pts, y = [], 0.0
    for x in range(12, 245):
        near = math.exp(-((x - 150) / 26.0) ** 2)
        y = 0.55 * y + rnd.uniform(-1, 1) * (3 + 46 * near)
        pts.append((x, 80 + y))
    line(d, pts, 235, 1.6)
    rect(d, 124, 14, 178, 146, outline=130, width=1.2)


def camera(d, rnd):
    vx, vy = 140, 74
    for r, v in ((90, 36), (62, 52), (42, 74), (26, 100), (13, 40)):
        disc(d, vx, vy, r, fill=v, outline=v + 40, width=1)
    for a in (0.7, 0.35, -0.35, -0.7):
        line(d, [(vx + 13 * math.sin(a), vy + 12), (vx + 150 * math.sin(a), 160)], 120, 1.4)
    for r in (80, 56, 37, 23):
        disc(d, vx - r * 0.55, vy - r * 0.62, r * 0.06 + 1, fill=250)
    disc(d, 20, 20, 5, fill=240)
    rect(d, 180, 142, 240, 149, fill=170)
    for x0, y0, sx, sy in ((10, 10, 1, 1), (246, 10, -1, 1), (10, 150, 1, -1), (246, 150, -1, -1)):
        line(d, [(x0 + 22 * sx, y0), (x0, y0), (x0, y0 + 16 * sy)], 200, 1.6)


def power(d, rnd):
    for k, share in enumerate((0.86, 0.62, 0.9, 0.34, 0.7, 0.18)):
        x = 20 + k * 38
        rect(d, x, 20, x + 24, 128, outline=120, width=1.2)
        n = int(share * 12)
        for j in range(n):
            rect(d, x + 3, 121 - j * 8.6, x + 21, 126 - j * 8.6, fill=235 if share > 0.3 else 150)
        rect(d, x + 4, 136, x + 20, 142, fill=150)


def net(d, rnd):
    at = [(128, 80), (56, 40), (200, 34), (214, 112), (130, 138), (46, 116), (92, 24), (164, 66)]
    for a, b in ((0, 1), (0, 7), (7, 2), (0, 3), (0, 4), (0, 5), (1, 6), (5, 1), (3, 4)):
        line(d, [at[a], at[b]], 110, 1.3)
    for k, (x, y) in enumerate(at):
        disc(d, x, y, 12 if k == 0 else 7, fill=240 if k in (0, 3, 6) else 60, outline=220, width=1.8)
    disc(d, 128, 80, 20, outline=140, width=1.2)


def ring(d, rnd):
    disc(d, 128, 80, 58, outline=120, width=1.5)
    disc(d, 128, 80, 44, outline=235, width=5)
    disc(d, 128, 80, 13, fill=255)
    for k in range(48):
        a = k * math.pi / 24
        r = 64 if k % 4 else 70
        line(d, [(128 + 61 * math.cos(a), 80 + 61 * math.sin(a)), (128 + r * math.cos(a), 80 + r * math.sin(a))], 160, 1.4)


def bars(d, rnd):
    for k in range(16):
        x = 12 + k * 14.8
        rect(d, x, 30, x + 9, 130, fill=(240, 240, 120, 200, 60, 180, 240, 90)[k % 8])


def main():
    sheet = Image.new("L", (W * 4, H * 2), 8)
    for i, draw in enumerate((plan, log, trace, camera, power, net, ring, bars)):
        img, d = cell()
        draw(d, random.Random(40 + i))
        img = img.resize((W, H), Image.LANCZOS)
        glow = img.filter(ImageFilter.GaussianBlur(4))
        img = Image.blend(img, Image.eval(glow, lambda v: min(255, v * 2)), 0.25)
        px = img.load()
        for y in range(H):                                   # scan lines, a tube darker toward its corners, its dark rim
            for x in range(W):
                far = ((x - W / 2) / (W / 2)) ** 2 * 0.5 + ((y - H / 2) / (H / 2)) ** 2 * 0.5
                v = px[x, y] * (0.8 if y % 3 == 0 else 1.0) * (1 - 0.45 * far * far)
                px[x, y] = 6 if min(x, y, W - 1 - x, H - 1 - y) < 5 else int(v)
        sheet.paste(img, (i % 4 * W, i // 4 * H))
    os.makedirs(OUT, exist_ok=True)
    sheet.convert("RGB").save(os.path.join(OUT, "screen_bunker.png"))
    print("wrote screen_bunker")


if __name__ == "__main__":
    main()
