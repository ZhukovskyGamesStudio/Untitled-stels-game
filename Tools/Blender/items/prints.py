"""What is printed or stuck on the handled things: labels, legends, dials, a circuit's traces. Drawn as PNGs (alpha: where there is ink or paper) for
items/looks.py to lay on them. Words: made-up brands in Latin letters and figures only, so that no language is missing (every other meaning is a picture).

Run (items/bake.py does it itself):  python Tools/Blender/items/prints.py <folder>"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

from keys import KEYBOARDS, PX, ROWS, U

FONTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "Assets", "_Game", "Art", "Fonts")
INK, WHITE, CREAM = (26, 25, 24, 255), (236, 234, 226, 255), (232, 222, 196, 255)
RED, YELLOW = (178, 40, 30, 255), (232, 186, 36, 255)


def font(size, kind="PTSans-Bold"):
    return ImageFont.truetype(os.path.join(FONTS, kind + ".ttf"), int(size))


def sheet(w, h, c=(0, 0, 0, 0)):
    im = Image.new("RGBA", (w, h), c)
    return im, ImageDraw.Draw(im)


def text(d, at, words, size, c=INK, kind="PTSans-Bold", anchor="mm", spread=0):
    if not spread:
        d.text(at, words, font=font(size, kind), fill=c, anchor=anchor)
        return
    f = font(size, kind)
    wide = sum(d.textlength(x, font=f) + spread for x in words) - spread
    x = at[0] - wide / 2
    for ch in words:
        d.text((x, at[1]), ch, font=f, fill=c, anchor="lm")
        x += d.textlength(ch, font=f) + spread


def bars(d, x, y, w, h, seed, c=INK):
    """A barcode."""
    rng = random.Random(seed)
    while w > 0:
        k = rng.choice((2, 3, 3, 5, 7))
        d.rectangle((x, y, x + k - 1, y + h), fill=c)
        g = rng.choice((2, 3, 4, 6))
        x, w = x + k + g, w - k - g


def cross(d, x, y, r, c=RED, k=0.34):
    d.rectangle((x - r, y - r * k, x + r, y + r * k), fill=c)
    d.rectangle((x - r * k, y - r, x + r * k, y + r), fill=c)


def flame(d, x, y, r, c=INK):
    pts = [(0, -1), (0.28, -0.55), (0.62, -0.1), (0.66, 0.38), (0.36, 0.78), (0, 0.9), (-0.36, 0.78), (-0.64, 0.4), (-0.56, 0.0), (-0.34, -0.22), (-0.24, 0.05), (-0.12, -0.45)]
    d.polygon([(x + a * r, y + b * r) for a, b in pts], fill=c)


def bolt(d, x, y, r, c=INK):
    d.polygon([(x + a * r, y + b * r) for a, b in ((0.1, -1), (-0.5, 0.12), (-0.06, 0.12), (-0.24, 1), (0.48, -0.22), (0.05, -0.22), (0.32, -1))], fill=c)


def trefoil(d, x, y, r, c=INK):
    for a in (90, 210, 330):
        d.pieslice((x - r, y - r, x + r, y + r), a - 30, a + 30, fill=c)
    d.ellipse((x - r * 0.30, y - r * 0.30, x + r * 0.30, y + r * 0.30), fill=YELLOW)
    d.ellipse((x - r * 0.18, y - r * 0.18, x + r * 0.18, y + r * 0.18), fill=c)


def warning(size, sign, border=INK, ground=YELLOW):
    im, d = sheet(size, size)
    k = size / 2
    d.polygon([(k, size * 0.05), (size * 0.97, size * 0.90), (size * 0.03, size * 0.90)], fill=border)
    d.polygon([(k, size * 0.15), (size * 0.885, size * 0.855), (size * 0.115, size * 0.855)], fill=ground)
    sign(d, k, size * 0.60, size * 0.23)
    return im


# --------------------------------------------------------------------------- one thing each

def battery():
    """Round a cell: u round it, v along it, so it is drawn lying and turned."""
    im, d = sheet(1024, 560, (28, 34, 40, 255))
    d.rectangle((0, 0, 210, 560), fill=(196, 112, 52, 255))
    d.rectangle((210, 0, 222, 560), fill=WHITE)
    for y in (140, 420):
        text(d, (560, y - 18), "VOLTRA", 120, WHITE, spread=6)
        text(d, (560, y + 62), "AA   1.5 V   LR6", 46, (196, 112, 52, 255))
        text(d, (105, y), "+", 170, WHITE)
        text(d, (955, y), "–", 130, WHITE)
    return im.rotate(90, expand=True)


def can_fruit():
    im, d = sheet(1400, 620, (202, 92, 38, 255))
    d.rectangle((0, 0, 1400, 66), fill=CREAM)
    d.rectangle((0, 554, 1400, 620), fill=CREAM)
    for x in (350, 1050):
        d.ellipse((x - 200, 110, x + 200, 510), fill=(238, 190, 84, 255))
        text(d, (x, 185), "SOLEA", 104, (112, 34, 20, 255), spread=4)
        for dx, c in ((-62, (226, 128, 42, 255)), (66, (232, 146, 52, 255))):
            d.ellipse((x + dx - 88, 262, x + dx + 88, 438), fill=c, outline=(150, 66, 24, 255), width=5)
            d.ellipse((x + dx - 30, 322, x + dx + 30, 384), fill=(150, 66, 24, 255))
        text(d, (x, 474), "425 ml", 40, (112, 34, 20, 255))
    bars(d, 640, 380, 120, 110, 4)
    return im


def can_fish():
    im, d = sheet(1400, 620, (38, 84, 112, 255))
    d.rectangle((0, 470, 1400, 620), fill=(222, 214, 190, 255))
    for x in (350, 1050):
        text(d, (x, 120), "MARENA", 110, (222, 214, 190, 255), spread=6)
        d.ellipse((x - 190, 232, x + 120, 392), fill=(206, 210, 206, 255), outline=(20, 46, 62, 255), width=6)
        d.polygon([(x + 96, 312), (x + 206, 232), (x + 206, 392)], fill=(206, 210, 206, 255), outline=(20, 46, 62, 255))
        d.ellipse((x - 142, 282, x - 116, 308), fill=(20, 46, 62, 255))
        d.arc((x - 110, 246, x - 30, 380), -70, 70, fill=(20, 46, 62, 255), width=6)
        text(d, (x, 545), "240 g", 56, (38, 84, 112, 255))
    bars(d, 640, 490, 120, 100, 9)
    return im


def toothpaste():
    im, d = sheet(1200, 300)
    d.polygon([(0, 40), (1200, 110), (1200, 170), (0, 260)], fill=(30, 92, 158, 255))
    d.polygon([(0, 262), (1200, 176), (1200, 214), (0, 300)], fill=(188, 42, 38, 255))
    text(d, (470, 146), "DENTARA", 118, WHITE, spread=6)
    x, y = 1010, 140                                             # a tooth
    d.ellipse((x - 62, y - 74, x + 62, y + 26), fill=WHITE)
    d.polygon([(x - 58, y - 20), (x - 34, y + 74), (x - 6, y + 20), (x + 6, y + 20), (x + 34, y + 74), (x + 58, y - 20)], fill=WHITE)
    return im


def sleeve():
    """The cup's card sleeve: two beans in a ring, each side."""
    im, d = sheet(1200, 420)
    for x in (300, 900):
        d.ellipse((x - 120, 90, x + 120, 330), outline=(62, 36, 20, 255), width=12)
        for dx, a in ((-38, 28), (40, -24)):
            b, e = sheet(110, 160)
            e.ellipse((6, 6, 104, 154), fill=(62, 36, 20, 255))
            e.line([(58, 10), (44, 58), (66, 104), (52, 150)], fill=(160, 120, 78, 255), width=9)
            b = b.rotate(a, expand=True, resample=Image.BICUBIC)
            im.alpha_composite(b, (int(x + dx - b.width / 2), int(210 - b.height / 2)))
    return im


def soap():
    im, d = sheet(900, 400)
    d.rectangle((0, 0, 900, 400), fill=(58, 104, 134, 255))
    d.rectangle((0, 26, 900, 40), fill=CREAM)
    d.rectangle((0, 360, 900, 374), fill=CREAM)
    for x in (225, 675):
        d.ellipse((x - 190, 130, x - 70, 250), fill=CREAM)
        d.ellipse((x - 158, 112, x - 46, 224), fill=(58, 104, 134, 255))
        text(d, (x + 68, 196), "LUNE", 104, CREAM, spread=4)
    return im


def ssd():
    im, d = sheet(660, 510, (206, 202, 192, 255))
    d.rectangle((0, 0, 660, 130), fill=(160, 40, 32, 255))
    text(d, (30, 66), "FLINT", 96, WHITE, anchor="lm")
    text(d, (630, 70), "2 TB", 72, WHITE, anchor="rm")
    text(d, (30, 190), "SATA III   6 Gb/s", 42, anchor="lm", kind="PTSans-Regular")
    text(d, (30, 246), "S/N 0419-77A-3120", 36, anchor="lm", kind="PTMono-Regular")
    bars(d, 30, 290, 420, 120, 21)
    text(d, (30, 452), "5 V  1.2 A", 38, anchor="lm", kind="PTSans-Regular")
    d.rectangle((520, 300, 620, 400), outline=INK, width=6)
    for x in range(5):
        for y in range(5):
            if (x * 7 + y * 5 + x * y) % 3:
                d.rectangle((530 + x * 16, 310 + y * 16, 544 + x * 16, 324 + y * 16), fill=INK)
    return im


def cassette():
    im, d = sheet(1100, 500)
    d.ellipse((26, 26, 110, 110), fill=INK)
    text(d, (68, 66), "A", 64, CREAM)
    text(d, (560, 62), "90", 62, (150, 52, 30, 255))
    for y in (118, 400, 452):
        d.line([(30, y), (1070, y)], fill=(70, 66, 60, 255), width=3)
    f = ImageFont.truetype(os.path.join(FONTS, "Caveat.ttf"), 86)
    d.text((140, 66), "no 7", font=f, fill=(34, 44, 96, 255), anchor="lm")
    d.text((120, 424), "~ ~  3:40   4:12   2:58", font=ImageFont.truetype(os.path.join(FONTS, "Caveat.ttf"), 58), fill=(34, 44, 96, 255), anchor="lm")
    return im


def hazard():
    """The fuel's diamond, standing on its corner as its plate does."""
    im, d = sheet(720, 720)
    at = lambda r: [(360, 360 - r), (360 + r, 360), (360, 360 + r), (360 - r, 360)]  # noqa: E731
    d.polygon(at(360), fill=(206, 88, 26, 255))
    d.polygon(at(338), fill=INK)
    d.polygon(at(322), fill=(206, 88, 26, 255))
    flame(d, 360, 320, 130)
    d.rectangle((266, 448, 454, 468), fill=INK)
    text(d, (360, 548), "3", 120)
    return im


def aid():
    im, d = sheet(1000, 260, WHITE)
    d.rectangle((8, 8, 991, 251), outline=RED, width=8)
    cross(d, 130, 130, 82)
    d.line([(270, 130), (400, 130), (436, 54), (486, 212), (524, 96), (548, 130), (690, 130)], fill=RED, width=13, joint="curve")
    bars(d, 740, 62, 210, 100, 3)
    text(d, (845, 202), "KIT 24", 50)
    return im


def brand(words, c=WHITE, size=(700, 130), spread=14):
    im, d = sheet(*size)
    text(d, (size[0] / 2, size[1] / 2), words, size[1] * 0.86, c, spread=spread)
    return im


def lcd(lines, ground=(146, 160, 118, 255), size=(480, 440)):
    """A liquid crystal display at rest: dark figures on grey green."""
    im, d = sheet(*size, ground)
    d.rectangle((0, 0, size[0] - 1, size[1] - 1), outline=(60, 66, 50, 255), width=10)
    step = size[1] / (len(lines) + 0.4)
    for k, (words, big) in enumerate(lines):
        text(d, (size[0] / 2, step * (k + 0.72)), words, step * big, (38, 44, 34, 255), "PTMono-Regular")
    return im


def dial(figures=6, size=512):
    """A needle dial's face: an arc of strokes, its end red."""
    im, d = sheet(size, size, (224, 216, 192, 255))
    c = size / 2
    d.arc((c * 0.24, c * 0.24, c * 1.76, c * 1.76), 150, 390, fill=INK, width=6)
    d.arc((c * 0.34, c * 0.34, c * 1.66, c * 1.66), 330, 390, fill=RED, width=26)
    for k in range(25):
        a = math.radians(150 + k * 10)
        r0, r1 = (0.56, 0.76) if k % 4 == 0 else (0.66, 0.76)
        d.line([(c + math.cos(a) * c * r0, c + math.sin(a) * c * r0), (c + math.cos(a) * c * r1, c + math.sin(a) * c * r1)], fill=INK, width=9 if k % 4 == 0 else 4)
    text(d, (c, size * 0.80), "dB", size * 0.10)
    return im


def traces():
    """A board's copper under its varnish: tracks at right angles and 45°, vias, part outlines, a name."""
    w, h = 2048, 1024
    im, d = sheet(w, h, (20, 74, 42, 255))
    rng = random.Random(77)
    lit = (38, 112, 62, 255)
    for _ in range(150):
        x, y = rng.randrange(0, w, 24), rng.randrange(0, h, 24)
        pts = [(x, y)]
        way = rng.choice(((1, 0), (0, 1), (-1, 0), (0, -1)))
        for _ in range(rng.randrange(2, 6)):
            n = rng.randrange(2, 12) * 24
            x, y = x + way[0] * n, y + way[1] * n
            pts.append((x, y))
            turn = rng.choice((1, -1))
            way = (way[1] * turn, way[0] * turn) if rng.random() < 0.5 else (way[0] or turn, way[1] or turn)
        d.line(pts, fill=lit, width=rng.choice((7, 7, 9, 14)), joint="curve")
        for p in (pts[0], pts[-1]):
            d.ellipse((p[0] - 13, p[1] - 13, p[0] + 13, p[1] + 13), fill=(178, 142, 74, 255))
            d.ellipse((p[0] - 5, p[1] - 5, p[0] + 5, p[1] + 5), fill=INK)
    for _ in range(26):
        x, y, a, b = rng.randrange(60, w - 200), rng.randrange(60, h - 120), rng.choice((54, 80, 110)), rng.choice((34, 50))
        d.rectangle((x, y, x + a, y + b), outline=(214, 216, 206, 255), width=4)
        text(d, (x + a / 2, y - 16), rng.choice("RCUQDL") + str(rng.randrange(1, 60)), 28, (214, 216, 206, 255), "PTSans-Regular")
    text(d, (w - 330, h - 60), "KV-77  REV 3", 62, (214, 216, 206, 255))
    return im


def chip():
    im, d = sheet(512, 512)
    for y, words, k in ((130, "KORVA", 92), (238, "KV-7700", 78), (326, "0419  A2", 60)):
        text(d, (256, y), words, k, (60, 60, 62, 255))
    d.ellipse((40, 420, 84, 464), outline=(60, 60, 62, 255), width=8)
    return im


def map_():
    """A hiking map's cover seen through its years: height lines, a river, a compass rose."""
    w, h = 1500, 1100
    im, d = sheet(w, h)
    brown, blue = (136, 92, 52, 150), (62, 104, 132, 190)
    rng = random.Random(5)
    for cx, cy, n in ((380, 360, 11), (1120, 760, 13), (1020, 250, 7)):
        ph = [rng.random() * 6.28 for _ in range(5)]
        for k in range(1, n + 1):
            pts = []
            for a in range(0, 361, 4):
                t = math.radians(a)
                r = k * 34 * (1 + sum(0.13 / (i + 1) * math.sin((i + 2) * t + ph[i]) for i in range(5)))
                pts.append((cx + r * 1.25 * math.cos(t), cy + r * math.sin(t)))
            d.line(pts, fill=brown, width=6 if k % 5 == 0 else 3)
    river = [(x, 560 + 120 * math.sin(x / 210) + 40 * math.sin(x / 77)) for x in range(-20, w + 20, 12)]
    d.line(river, fill=blue, width=17, joint="curve")
    d.line([(x, 980 - x * 0.45 + 30 * math.sin(x / 120)) for x in range(0, w, 14)], fill=(120, 44, 32, 170), width=8)
    x, y = 190, 900
    for a in range(8):
        t, r = math.radians(a * 45 - 90), 120 if a % 2 == 0 else 62
        d.polygon([(x + r * math.cos(t), y + r * math.sin(t)), (x + 20 * math.cos(t + 0.8), y + 20 * math.sin(t + 0.8)), (x + 20 * math.cos(t - 0.8), y + 20 * math.sin(t - 0.8))], fill=(70, 52, 36, 220))
    text(d, (x, y - 150), "N", 54, (70, 52, 36, 230))
    return im


def filter_():
    im, d = sheet(1400, 260)
    d.rectangle((0, 0, 1400, 60), fill=(150, 62, 38, 255))
    for x in (350, 1050):
        text(d, (x, 158), "A2 B2  P3", 104, CREAM, spread=4)
    return im


def tool_plate(words="KORVA", low="12 V   4 Nm", ground=(30, 30, 31, 255)):
    im, d = sheet(900, 300, ground)
    d.rectangle((8, 8, 891, 291), outline=(200, 198, 190, 255), width=6)
    text(d, (450, 116), words, 150, (226, 224, 214, 255), spread=10)
    text(d, (450, 236), low, 56, (200, 198, 190, 255), "PTSans-Regular")
    return im


def mask():
    """A round sticker someone put on: a raccoon's mask."""
    im, d = sheet(256, 256)
    d.ellipse((4, 4, 252, 252), fill=(214, 206, 184, 255), outline=INK, width=8)
    for x in (-1, 1):
        d.polygon([(128 + x * 88, 46), (128 + x * 38, 62), (128 + x * 84, 108)], fill=(96, 92, 88, 255))
        d.ellipse((128 + x * 46 - 44, 92, 128 + x * 46 + 44, 164), fill=INK)
        d.ellipse((128 + x * 42 - 15, 110, 128 + x * 42 + 15, 140), fill=WHITE)
    d.polygon([(108, 176), (148, 176), (128, 200)], fill=INK)
    return im


def grip():
    """Black soft inlays in a handle's flutes: one round of the handle, its length upwards."""
    im, d = sheet(1200, 600)
    for k in range(6):
        x = (k + 0.5) * 200
        d.rounded_rectangle((x - 46, 30, x + 46, 570), 46, fill=(38, 38, 39, 255))
        for y in range(70, 560, 42):
            d.line([(x - 34, y), (x + 34, y)], fill=(22, 22, 23, 255), width=8)
    return im


def paint():
    """Drops and smears of wall paint."""
    im, d = sheet(900, 420)
    rng = random.Random(12)
    for _ in range(26):
        x, y, r = rng.randrange(20, 880), rng.randrange(20, 400), rng.choice((2, 3, 3, 4, 5, 8))
        d.ellipse((x - r * 1.3, y - r, x + r * 1.3, y + r), fill=(206, 208, 202, 255))
    d.line([(610, 80), (690, 112), (760, 104)], fill=(206, 208, 202, 255), width=13, joint="curve")
    return im


def burnt():
    """Steel blued and blackened towards its tip."""
    im, _ = sheet(8, 256)
    for y in range(256):
        for x in range(8):
            im.putpixel((x, y), (46, 46, 50, int(235 * min(1.0, max(0.0, (200 - y) / 120)))))
    return im


def asset_tag(number):
    """An office's own sticker: a strip of foil with a barcode and a number."""
    im, d = sheet(700, 260, (196, 198, 196, 255))
    bars(d, 50, 36, 600, 110, number)
    text(d, (350, 200), f"INV {number:06d}", 74, kind="PTMono-Regular")
    return im


# --------------------------------------------------------------------------- the keyboards' legends

def arrow(d, x, y, r, way, c):
    a = {"←": math.pi, "→": 0, "↑": -math.pi / 2, "↓": math.pi / 2}[way]
    p = lambda u, v: (x + r * (u * math.cos(a) - v * math.sin(a)), y + r * (u * math.sin(a) + v * math.cos(a)))  # noqa: E731
    d.line([p(-1, 0), p(0.6, 0)], fill=c, width=max(3, int(r * 0.26)))
    d.polygon([p(1, 0), p(0.1, 0.62), p(0.1, -0.62)], fill=c)


def legends(name, ink, worn=("W", "A", "S", "D", "E", "Ctrl", "Enter")):
    """A keyboard's legends from above, those most used half rubbed away."""
    wide, _, blocks = KEYBOARDS[name]
    w, h = int(wide * U * PX), int((ROWS[1] - ROWS[0]) * U * PX)
    im, _ = sheet(w, h)
    rng = random.Random(3)
    u = (U - 0.0034) * PX
    for start, rows in blocks:
        for row, keys in rows.items():
            x = start * U * PX
            for words, span in keys:
                left, x = x, x + span * U * PX
                if not words:
                    continue
                mid = (ROWS[1] - row) * U * PX                   # (the key's middle, from the picture's head)
                x0, y0 = left + 0.0017 * PX + u * 0.24, mid - u * 0.26
                layer, e = sheet(w, h)
                if words in "←→↑↓":
                    arrow(e, left + 0.5 * U * PX, mid - u * 0.02, u * 0.19, words, ink)
                elif len(words) == 3 and words[1] == "|":
                    text(e, (x0, y0), words[0], u * 0.32, ink, anchor="lt")
                    text(e, (x0, y0 + u * 0.32), words[2], u * 0.32, ink, anchor="lt")
                elif words == "❖":
                    for i in range(2):
                        for j in range(2):
                            e.rectangle((x0 + i * u * 0.17, y0 + j * u * 0.17, x0 + i * u * 0.17 + u * 0.14, y0 + j * u * 0.17 + u * 0.14), fill=ink)
                elif words == "≡":
                    for j in range(3):
                        e.rectangle((x0, y0 + j * u * 0.14, x0 + u * 0.36, y0 + j * u * 0.14 + u * 0.06), fill=ink)
                elif len(words) == 1:
                    text(e, (x0, y0), words, u * 0.50, ink, anchor="lt")
                else:
                    text(e, (x0 - u * 0.05, y0 + u * 0.06), words, u * 0.27, ink, "PTSans-Regular", "lt")
                if words in worn:                                # (rubbed by years of fingers)
                    k = Image.effect_noise((w // 8, h // 8), 80).resize((w, h)).filter(ImageFilter.GaussianBlur(3))
                    level = rng.randrange(122, 140)
                    layer.putalpha(Image.composite(layer.getchannel("A"), Image.new("L", (w, h), 0), k.point(lambda v: 255 if v > level else 70)))
                im.alpha_composite(layer)
    return im


def main(out):
    os.makedirs(out, exist_ok=True)
    made = dict(
        battery=battery(), can_fruit=can_fruit(), can_fish=can_fish(), toothpaste=toothpaste(), sleeve=sleeve(), soap=soap(), ssd=ssd(), cassette=cassette(), hazard=hazard(), aid=aid(),
        korva=brand("KORVA"), terro=brand("TERRO", (180, 178, 170, 255)), corva_dark=brand("KORVA", INK), lcd_radio=lcd((("07", 0.95), ("446.05", 0.62))),
        lcd_finder=lcd((("08.4", 0.9), ("12 m", 0.55))), dial=dial(), traces=traces(), chip=chip(), map=map_(), filter=filter_(), plate=tool_plate(), mask=mask(), grip=grip(), paint=paint(), burnt=burnt(),
        tag0=asset_tag(4197), tag1=asset_tag(20518), tag2=asset_tag(731), shock=warning(512, bolt), rays=warning(512, trefoil), hot=warning(512, flame))
    for name, im in made.items():
        im.save(os.path.join(out, name + ".png"))
    for name, ink in (("keyboard", (24, 23, 22, 255)), ("gamekeyboard", (206, 206, 202, 255)), ("prokeyboard", (214, 212, 204, 255))):
        legends(name, ink).save(os.path.join(out, f"keys_{name}.png"))
    legends("keyboard", (196, 196, 190, 255)).save(os.path.join(out, "keys_odd.png"))
    legends("gamekeyboard", (40, 40, 42, 255)).save(os.path.join(out, "keys_gamekeyboard_pale.png"))


if __name__ == "__main__":
    main(sys.argv[1])
