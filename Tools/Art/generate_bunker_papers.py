"""What the team has pinned up and trodden into the bunker, without a word on it (nothing to translate):
  Covers/bunker_papers.png (4 x 4 cells) — plans with a way in marked, photographs, drawings, a map, tally marks, sketches;
  Covers/bunker_marks.png (3 x 2 cells, see-through) — trodden dirt, a trail of boot prints, a spill, chalk on a wall, worn
    floor paint, scrapes of things dragged.

    python Tools/Art/generate_bunker_papers.py

Deterministic. Which cell lies where: Tools/Blender/bunker_traces.py.
"""
import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter

C, SS = 256, 3
N = C * SS
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Art", "Textures", "Covers")
INK, RED, PENCIL = (38, 42, 60), (168, 40, 32), (84, 80, 76)


def noise(size, grain, seed):
    rnd = random.Random(seed)
    s = Image.new("L", (grain, grain))
    s.putdata([rnd.randint(0, 255) for _ in range(grain * grain)])
    return s.resize((size, size), Image.BICUBIC)


class Page:
    def __init__(self, base, seed):
        self.rnd = random.Random(seed)
        self.seed = seed
        self.img = Image.new("RGB", (N, N), base)
        self.d = ImageDraw.Draw(self.img)

    def p(self, x, y, wob=0.0):
        return (x * N + self.rnd.uniform(-wob, wob) * N, y * N + self.rnd.uniform(-wob, wob) * N)

    def line(self, pts, col=INK, w=2.0, wob=0.004):
        """A line by hand: cut in short pieces that wander."""
        out = []
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            n = max(2, int(math.hypot(x1 - x0, y1 - y0) / 0.06))
            out += [self.p(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n, wob) for i in range(n)]
        out.append(self.p(*pts[-1], wob))
        self.d.line(out, fill=col, width=int(w * SS), joint="curve")

    def rect(self, x0, y0, x1, y1, col=INK, w=2.0, fill=None):
        if fill is not None:
            self.d.rectangle([x0 * N, y0 * N, x1 * N, y1 * N], fill=fill)
        if col is not None:
            self.line([(x0, y0), (x1, y0), (x1, y1), (x0, y1), (x0, y0)], col, w)

    def ring(self, x, y, r, col=INK, w=2.0, fill=None):
        if fill is not None:
            self.d.ellipse([(x - r) * N, (y - r) * N, (x + r) * N, (y + r) * N], fill=fill)
        if col is not None:
            self.line([(x + r * math.cos(a / 8 * math.pi), y + r * math.sin(a / 8 * math.pi)) for a in range(17)], col, w)

    def scrawl(self, x0, x1, y, col=PENCIL, w=1.4):
        """A line of writing nobody can read."""
        pts, x = [], x0
        while x < x1:
            pts.append((x, y + self.rnd.uniform(-0.011, 0.011)))
            x += self.rnd.uniform(0.006, 0.014)
            if self.rnd.random() < 0.1 and len(pts) > 2:
                self.line(pts, col, w, 0.0)
                pts, x = [], x + 0.02
        if len(pts) > 1:
            self.line(pts, col, w, 0.0)

    def aged(self, fold=True, dirt=0.35):
        img = self.img
        n = ImageChops.multiply(noise(N, 7, self.seed + 1), noise(N, 40, self.seed + 2)).point(lambda v: int(255 - dirt * v))
        img = ImageChops.multiply(img, Image.merge("RGB", (n, n.point(lambda v: int(v * 0.985)), n.point(lambda v: int(v * 0.95)))))
        d = ImageDraw.Draw(img, "RGBA")
        if fold:
            for t in (0.5,):
                d.line([(t * N, 0), (t * N, N)], fill=(60, 50, 40, 60), width=SS)
                d.line([(0, t * N), (N, t * N)], fill=(255, 250, 240, 70), width=SS)
        d.rectangle([0, 0, N - 1, N - 1], outline=(90, 78, 60, 150), width=2 * SS)
        return img.resize((C, C), Image.LANCZOS)


PAPER, KRAFT = (222, 214, 194), (190, 164, 124)


def house_plan(seed, crosses):
    g = Page(PAPER, seed)
    g.rect(0.1, 0.14, 0.9, 0.84, w=3.2)
    for x in (0.36, 0.64):
        g.line([(x, 0.14), (x, 0.4)])
        g.line([(x, 0.56), (x, 0.84)])
    g.line([(0.1, 0.4), (0.9, 0.4)])
    g.line([(0.1, 0.56), (0.9, 0.56)])
    for x, y in ((0.2, 0.4), (0.5, 0.4), (0.76, 0.56), (0.28, 0.56)):
        g.d.rectangle([(x - 0.03) * N, (y - 0.012) * N, (x + 0.03) * N, (y + 0.012) * N], fill=PAPER)
    if crosses:
        for x, y in ((0.22, 0.26), (0.75, 0.7), (0.5, 0.48)):
            g.line([(x - 0.04, y - 0.04), (x + 0.04, y + 0.04)], RED, 3)
            g.line([(x + 0.04, y - 0.04), (x - 0.04, y + 0.04)], RED, 3)
        g.ring(0.5, 0.26, 0.07, RED, 2.6)
    else:
        g.line([(0.28, 0.98), (0.28, 0.48), (0.5, 0.48), (0.5, 0.28)], RED, 3.4, 0.006)
        g.line([(0.46, 0.33), (0.5, 0.26), (0.54, 0.33)], RED, 3.4)
    g.scrawl(0.12, 0.5, 0.07)
    g.scrawl(0.55, 0.88, 0.92)
    return g.aged()


def tally():
    g = Page(KRAFT, 3)
    for r in range(5):
        for c in range(4 if r < 4 else 2):
            x, y = 0.1 + c * 0.21, 0.12 + r * 0.17
            for i in range(4):
                g.line([(x + i * 0.03, y), (x + i * 0.03 + 0.004, y + 0.1)], INK, 2.6)
            g.line([(x - 0.02, y + 0.08), (x + 0.11, y + 0.02)], INK, 2.6)
    return g.aged(False)


def child():
    g = Page((228, 222, 208), 4)
    g.d.rectangle([0, 0.78 * N, N, N], fill=(142, 164, 106))
    g.rect(0.12, 0.42, 0.5, 0.8, (120, 60, 40), 4, fill=(206, 150, 110))
    g.d.polygon([(0.08 * N, 0.42 * N), (0.31 * N, 0.2 * N), (0.54 * N, 0.42 * N)], fill=(170, 62, 50))
    g.rect(0.26, 0.58, 0.36, 0.8, (90, 60, 40), 3, fill=(120, 80, 60))
    g.ring(0.84, 0.16, 0.08, (220, 160, 40), 4, fill=(232, 190, 70))
    for a in range(8):
        t = a * math.pi / 4
        g.line([(0.84 + 0.1 * math.cos(t), 0.16 + 0.1 * math.sin(t)), (0.84 + 0.15 * math.cos(t), 0.16 + 0.15 * math.sin(t))], (220, 160, 40), 4)
    for x, h, col in ((0.62, 0.3, (60, 80, 150)), (0.75, 0.26, (160, 60, 80)), (0.87, 0.17, (70, 130, 90))):
        y = 0.84
        g.ring(x, y - h, 0.035, INK, 2.6, fill=(228, 200, 170))
        g.line([(x, y - h + 0.035), (x, y - h * 0.4)], col, 5)
        g.line([(x - 0.05, y - h * 0.62), (x + 0.05, y - h * 0.62)], col, 3.4)
        g.line([(x - 0.03, y), (x, y - h * 0.4), (x + 0.03, y)], col, 3.4)
    return g.aged(True, 0.25)


def photo(seed, draw, tone):
    """A small print: its white border, the picture in faded tones."""
    g = Page((226, 220, 206), seed)
    pic = Image.new("L", (N, N), 150)
    draw(ImageDraw.Draw(pic), random.Random(seed))
    pic = pic.filter(ImageFilter.GaussianBlur(2.2 * SS))
    grain = noise(N, 128, seed + 5)
    pic = Image.blend(pic, grain, 0.08)
    lo, hi = tone
    col = Image.merge("RGB", [pic.point(lambda v, a=a, b=b: int(a + (b - a) * v / 255)) for a, b in zip(lo, hi)])
    m = int(0.07 * N)
    g.img.paste(col.crop((m, m, N - m, N - 2 * m)), (m, m))
    return g.aged(False, 0.25)


def person(d, x, y, s, shade):
    e = lambda cx, cy, rx, ry, v: d.ellipse([(cx - rx) * N, (cy - ry) * N, (cx + rx) * N, (cy + ry) * N], fill=v)
    d.polygon([(px * N, py * N) for px, py in ((x - 1.05 * s, y + 3.6 * s), (x - 0.95 * s, y + 1.5 * s), (x - 0.4 * s, y + 1.05 * s),
                                             (x + 0.4 * s, y + 1.05 * s), (x + 0.95 * s, y + 1.5 * s), (x + 1.05 * s, y + 3.6 * s))], fill=shade)
    e(x, y + 0.85 * s, 0.22 * s, 0.4 * s, 165)
    e(x, y, 0.5 * s, 0.66 * s, 196)
    e(x, y - 0.34 * s, 0.54 * s, 0.42 * s, max(20, shade - 25))
    for q in (-0.18, 0.18):
        e(x + q * s, y + 0.06 * s, 0.07 * s, 0.045 * s, 90)
    e(x, y + 0.36 * s, 0.16 * s, 0.035 * s, 120)


def crew(d, rnd):
    d.rectangle([0, 0, N, N], fill=128)
    d.rectangle([0, 0.7 * N, N, N], fill=84)
    d.rectangle([0.1 * N, 0.12 * N, 0.9 * N, 0.62 * N], fill=106)
    for i, (x, y, v) in enumerate(((0.24, 0.36, 60), (0.42, 0.3, 90), (0.6, 0.33, 44), (0.78, 0.38, 74))):
        person(d, x, y, 0.11, v)
    for x, y, v in ((0.33, 0.56, 40), (0.68, 0.57, 100)):
        person(d, x, y, 0.11, v)


def portrait(d, rnd):
    d.rectangle([0, 0, N, N], fill=170)
    person(d, 0.5, 0.4, 0.24, 66)


def sea(d, rnd):
    for y in range(N):
        d.line([(0, y), (N, y)], fill=int(228 - 60 * y / N) if y < 0.5 * N else int(96 + 40 * (y / N - 0.5)))
    d.polygon([(0, 0.5 * N), (0.22 * N, 0.36 * N), (0.45 * N, 0.5 * N)], fill=110)
    d.polygon([(0.62 * N, 0.52 * N), (0.68 * N, 0.52 * N), (0.65 * N, 0.36 * N)], fill=240)
    d.rectangle([0, 0.76 * N, N, N], fill=190)


def robot():
    g = Page(PAPER, 6)
    g.ring(0.42, 0.3, 0.16, INK, 3)
    g.ring(0.42, 0.3, 0.06, INK, 3, fill=(120, 130, 150))
    g.rect(0.28, 0.5, 0.56, 0.78, INK, 3)
    for x in (0.34, 0.5):
        g.line([(x, 0.78), (x - 0.03, 0.87), (x, 0.96)], INK, 4)
    g.line([(0.28, 0.54), (0.16, 0.66), (0.2, 0.8)], INK, 4)
    g.line([(0.56, 0.54), (0.68, 0.66), (0.66, 0.8)], INK, 4)
    g.ring(0.42, 0.3, 0.1, RED, 3)
    g.line([(0.52, 0.24), (0.74, 0.14)], RED, 2.6)
    g.line([(0.56, 0.62), (0.76, 0.5)], RED, 2.6)
    for x, y in ((0.75, 0.14), (0.77, 0.5)):
        g.scrawl(x, 0.96, y)
        g.scrawl(x, 0.93, y + 0.05)
    return g.aged()


def blueprint():
    g = Page((44, 74, 112), 7)
    w = (196, 212, 224)
    for i in range(1, 12):
        g.line([(i / 12, 0), (i / 12, 1)], (62, 92, 130), 1, 0)
        g.line([(0, i / 12), (1, i / 12)], (62, 92, 130), 1, 0)
    for x in (0.24, 0.5, 0.76):
        g.rect(x - 0.09, 0.34, x + 0.09, 0.7, w, 2.4)
        g.ring(x, 0.52, 0.05, w, 2)
        g.line([(x, 0.34), (x, 0.2)], w, 2.4)
    g.line([(0.12, 0.2), (0.88, 0.2)], w, 2.8)
    g.rect(0.1, 0.72, 0.9, 0.8, w, 2.8)
    g.line([(0.1, 0.88), (0.9, 0.88)], w, 1.6)
    g.scrawl(0.6, 0.9, 0.93, w)
    return g.aged(True, 0.25)


def city():
    g = Page((206, 198, 172), 8)
    rnd = g.rnd
    for i in range(7):
        for j in range(7):
            if rnd.random() < 0.85:
                x, y = 0.04 + i * 0.135, 0.04 + j * 0.135
                g.rect(x, y, x + rnd.uniform(0.07, 0.11), y + rnd.uniform(0.07, 0.11), None, fill=rnd.choice(((176, 166, 140), (188, 176, 150), (162, 156, 136))))
    g.line([(0.0, 0.7), (0.3, 0.62), (0.6, 0.72), (1.0, 0.56)], (110, 140, 158), 13, 0.004)
    g.line([(0.06, 0.94), (0.31, 0.7), (0.44, 0.44), (0.72, 0.3)], RED, 3, 0.003)
    for x, y in ((0.31, 0.7), (0.44, 0.44), (0.72, 0.3), (0.84, 0.82)):
        g.ring(x, y, 0.032, RED, 3)
    return g.aged()


def calendar():
    g = Page((224, 218, 204), 9)
    g.d.rectangle([0.06 * N, 0.05 * N, 0.94 * N, 0.2 * N], fill=(150, 58, 46))
    k = 0
    for r in range(5):
        for c in range(7):
            x, y = 0.06 + c * 0.126, 0.24 + r * 0.142
            g.rect(x, y, x + 0.115, y + 0.13, (150, 140, 124), 1.2)
            if k < 23:
                g.line([(x + 0.02, y + 0.02), (x + 0.095, y + 0.11)], RED, 2.6)
                g.line([(x + 0.095, y + 0.02), (x + 0.02, y + 0.11)], RED, 2.6)
            k += 1
    return g.aged(False)


def checklist():
    g = Page((214, 204, 152), 11)
    for i in range(8):
        y = 0.12 + i * 0.105
        g.rect(0.1, y - 0.025, 0.16, y + 0.03, INK, 2)
        g.scrawl(0.22, g.rnd.uniform(0.6, 0.9), y, INK, 2)
        if i < 5:
            g.line([(0.1, y), (0.13, y + 0.03), (0.2, y - 0.05)], RED, 3)
    return g.aged(False)


def band():
    g = Page((36, 32, 34), 12)
    g.ring(0.5, 0.44, 0.33, None, fill=(178, 62, 38))
    for i in range(7):
        y = 0.46 + i * 0.045
        g.d.rectangle([0.1 * N, y * N, 0.9 * N, (y + 0.007 + i * 0.003) * N], fill=(36, 32, 34))
    g.d.polygon([(0.34 * N, 0.98 * N), (0.42 * N, 0.5 * N), (0.58 * N, 0.5 * N), (0.66 * N, 0.98 * N)], fill=(224, 206, 164))
    g.ring(0.5, 0.45, 0.075, None, fill=(224, 206, 164))
    return g.aged(True, 0.5)


def cards():
    g = Page((226, 222, 210), 13)
    g.d.polygon([(0.5 * N, 0.2 * N), (0.68 * N, 0.5 * N), (0.5 * N, 0.8 * N), (0.32 * N, 0.5 * N)], fill=RED)
    for x, y in ((0.12, 0.13), (0.88, 0.87)):
        g.d.polygon([(x * N, (y - 0.06) * N), ((x + 0.04) * N, y * N), (x * N, (y + 0.06) * N), ((x - 0.04) * N, y * N)], fill=RED)
    return g.aged(False, 0.2)


def darts():
    g = Page((30, 28, 26), 14)
    for r0, ring in ((0.46, True), (0.3, True), (0.27, False)):
        for i in range(20):
            a0 = (i - 0.5) * 18
            thin = r0 != 0.27 and r0 != 0.46
            col = ((40, 92, 60), (160, 44, 34))[i % 2] if ring else ((36, 32, 30), (206, 190, 154))[i % 2]
            g.d.pieslice([(0.5 - r0) * N, (0.5 - r0) * N, (0.5 + r0) * N, (0.5 + r0) * N], a0, a0 + 18, fill=col)
        if r0 == 0.46:
            for i in range(20):
                g.d.pieslice([0.07 * N, 0.07 * N, 0.93 * N, 0.93 * N], (i - 0.5) * 18, (i + 0.5) * 18, fill=((36, 32, 30), (206, 190, 154))[i % 2])
    g.ring(0.5, 0.5, 0.05, None, fill=(40, 92, 60))
    g.ring(0.5, 0.5, 0.022, None, fill=(160, 44, 34))
    return g.aged(False, 0.3)


def notes():
    g = Page(PAPER, 15)
    for i in range(11):
        g.line([(0.05, 0.1 + i * 0.08), (0.95, 0.1 + i * 0.08)], (176, 186, 198), 1, 0)
        if i not in (3, 4, 5):
            g.scrawl(0.1, g.rnd.uniform(0.45, 0.9), 0.09 + i * 0.08, INK, 1.8)
    g.ring(0.3, 0.43, 0.09, INK, 2)
    g.line([(0.39, 0.43), (0.6, 0.38), (0.78, 0.46)], INK, 2)
    g.ring(0.72, 0.78, 0.13, (150, 110, 70), 3.4)
    return g.aged(False)


SEPIA, FADED = ((52, 38, 28), (222, 200, 164)), ((44, 52, 62), (214, 212, 196))


def papers():
    cells = [house_plan(1, False), house_plan(2, True), tally(), child(),
             photo(21, crew, SEPIA), photo(22, portrait, FADED), robot(), blueprint(),
             city(), calendar(), photo(23, sea, FADED), checklist(),
             band(), cards(), darts(), notes()]
    sheet = Image.new("RGB", (C * 4, C * 4))
    for i, c in enumerate(cells):
        sheet.paste(c, (i % 4 * C, i // 4 * C))
    sheet.save(os.path.join(OUT, "bunker_papers.png"))
    print("wrote bunker_papers")


def marks():
    M = 512
    rnd = random.Random(50)
    out = Image.new("RGBA", (M * 3, M * 2), (46, 36, 27, 0))

    def soft(seed, top):
        """Coverage dying off toward the cell's edge, broken by noise."""
        a = ImageChops.multiply(noise(M, 6, seed), noise(M, 24, seed + 1)).filter(ImageFilter.GaussianBlur(2))
        a = ImageChops.multiply(a, noise(M, 120, seed + 2).point(lambda v: 150 + v * 105 // 255))
        px = a.load()
        for y in range(M):
            for x in range(M):
                r = math.hypot((x - M / 2) / (M / 2), (y - M / 2) / (M / 2))
                px[x, y] = int(min(1.0, px[x, y] / 90.0) * top * max(0.0, 1.0 - r ** 2.2))
        return a

    def put(cell, col, alpha):
        t = Image.new("RGBA", (M, M), col + (0,))
        t.putalpha(alpha)
        out.paste(t, (cell % 3 * M, cell // 3 * M))
    a = Image.blend(noise(M, 5, 60), noise(M, 40, 61), 0.35)  # dirt trodden in: a haze of it, no edges
    a = Image.blend(a, noise(M, 200, 62), 0.2)
    px = a.load()
    for y in range(M):
        for x in range(M):
            q = min(1.0, math.hypot(x - M / 2, y - M / 2) / (M / 2))
            px[x, y] = int((40 + 0.45 * px[x, y]) * (1 - q * q) ** 1.5)
    put(0, (50, 40, 30), a)
    a = Image.new("L", (M, M), 0)                             # boot prints going up the cell, left and right, paler as they go
    d = ImageDraw.Draw(a)
    for i in range(6):
        x, y = M * (0.36 if i % 2 else 0.6) + rnd.uniform(-8, 8), M * (0.92 - i * 0.165)
        v = 175 - i * 22
        d.rounded_rectangle([x - 17, y - 58, x + 17, y - 8], radius=16, fill=v)
        d.rounded_rectangle([x - 14, y - 2, x + 14, y + 22], radius=9, fill=v)
        for k in range(5):
            d.line([(x - 18, y - 50 + k * 10), (x + 18, y - 46 + k * 10)], fill=0, width=3)
    a = ImageChops.multiply(a.filter(ImageFilter.GaussianBlur(1.4)), noise(M, 70, 70).point(lambda v: 110 + v * 145 // 255))
    put(1, (52, 42, 32), a)
    put(2, (40, 27, 17), Image.eval(soft(80, 210), lambda v: 0 if v < 60 else min(200, int((v - 60) * 2.4))))   # a spill, its edge dried
    a = Image.new("L", (M, M), 0)                             # chalk: days counted on a wall
    d = ImageDraw.Draw(a)
    for r in range(4):
        for c in range(5 if r < 3 else 2):
            x, y = 40 + c * 92, 50 + r * 112
            for i in range(4):
                d.line([(x + i * 15 + rnd.uniform(-2, 2), y + rnd.uniform(-5, 5)), (x + i * 15 + rnd.uniform(-3, 3), y + 66 + rnd.uniform(-6, 6))], fill=225, width=5)
            d.line([(x - 10, y + 54), (x + 58, y + 12)], fill=225, width=5)
    a = ImageChops.multiply(a.filter(ImageFilter.GaussianBlur(1.0)), noise(M, 170, 90).point(lambda v: 60 + v * 195 // 255))
    put(3, (214, 210, 198), a)
    a = Image.new("L", (M, M), 215)                           # paint on a floor, walked through: stretched along the line
    chips = noise(M, 90, 100).resize((M * 4, M), Image.BICUBIC).crop((0, 0, M, M))
    worn = noise(M, 9, 101).resize((M * 5, M), Image.BICUBIC).crop((M, 0, 2 * M, M))
    a = ImageChops.multiply(a, Image.blend(chips, worn, 0.55).point(lambda v: max(0, min(255, (v - 88) * 7))))
    put(4, (150, 112, 38), a)
    a = Image.new("L", (M, M), 0)                             # scrapes: something heavy dragged, two feet of it
    d = ImageDraw.Draw(a)
    for k in range(9):
        x0, bend = M * (0.3 if k % 2 else 0.66) + rnd.uniform(-24, 24), rnd.uniform(20, 60)
        n0, n1 = rnd.uniform(0.04, 0.3), rnd.uniform(0.6, 0.96)
        d.line([(x0 + bend * (i / 24) ** 2, M * (n0 + (n1 - n0) * i / 24)) for i in range(25)], fill=rnd.randint(70, 170), width=rnd.choice((2, 2, 3, 5)))
    a = ImageChops.multiply(a.filter(ImageFilter.GaussianBlur(0.8)), noise(M, 90, 110).point(lambda v: 60 + v * 195 // 255))
    put(5, (150, 146, 138), a)
    out.save(os.path.join(OUT, "bunker_marks.png"))
    print("wrote bunker_marks")


if __name__ == "__main__":
    papers()
    marks()
