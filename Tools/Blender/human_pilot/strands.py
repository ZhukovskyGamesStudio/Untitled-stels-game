"""The strands' atlas of the pilot's hair: grey hairs on nothing, tinted by the game — locks that run together into points,
loose hairs, lashes, a patch of stubble, a brow's bundle, the nape's fringe, the close hair of the cap (its neighbours 16 pixels off: it has no holes);
above them waves, ringlets, dreadlocks, a braid, puffs of frizz and close-cropped hair. Drawn hair by hair, each over the last.
Red: how light the hair is; green: a number of the hair's own (its tint and its shine: no two alike); blue: which way it runs there across
the picture (0.5 straight up, 0 to the left, 1 to the right); alpha. Every colour is stored as sRGB, as the game reads the file.

Run:  python Tools/Blender/human_pilot/strands.py <maps folder>      → strands.png, 2048 × 2048 (root at the bottom)
AREAS: name → (u0, v0, u1, v1) of each drawing, read by hair.py."""
import os
import sys

import numpy as np

W, H = 2048, 2048
_c = 0.105
AREAS = {f"lock{i}": (i * _c, 0.0, (i + 1) * _c, 1.0) for i in range(6)}
AREAS.update({f"loose{i}": (6 * _c + i * 0.06, 0.0, 6 * _c + (i + 1) * 0.06, 1.0) for i in range(2)})
_x = 6 * _c + 0.12
AREAS.update(patch=(_x + 0.002, 0.002, _x + 0.127, 0.248), patch2=(_x + 0.127, 0.002, 0.998, 0.248), brow=(_x + 0.002, 0.252, _x + 0.085, 0.498),
             brow2=(_x + 0.087, 0.252, _x + 0.170, 0.498), upper=(_x, 0.50, 0.998, 0.74), lower=(_x, 0.75, 0.998, 0.90), cap=(_x + 0.010, 0.916, 0.998, 0.998),
             fade=(_x + 0.182, 0.262, 0.998, 0.490))
AREAS = {k: (a[0], a[1] / 2, a[2], a[3] / 2) for k, a in AREAS.items()}                       # (the lower half; above it, by their widths:)
_x = 0.0
for _name, _wide in (("wave0", 0.10), ("wave1", 0.10), ("curl0", 0.09), ("curl1", 0.09), ("curl2", 0.09), ("rope0", 0.065), ("rope1", 0.065), ("braid", 0.08)):
    AREAS[_name] = (_x + 0.002, 0.502, _x + _wide - 0.002, 0.998)
    _x += _wide
AREAS.update(frizz0=(_x + 0.002, 0.502, _x + 0.158, 0.748), frizz1=(_x + 0.002, 0.752, _x + 0.158, 0.998), short0=(_x + 0.162, 0.502, 0.998, 0.748), short1=(_x + 0.162, 0.752, 0.998, 0.998))


HALF = H // 2


LIFT = 2.75                                    # the strands come out as bright as the game's hair colours expect of them (their mean 0.55, linear)


def linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((np.maximum(c, 0) + 0.055) / 1.055) ** 2.4)


def srgb(c):
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055)


class Sheet:
    def __init__(self):
        self.k = 2                                             # (drawn twice as large, then halved)
        self.shade, self.alpha = np.full((H * self.k, W * self.k), 0.62, np.float32), np.zeros((H * self.k, W * self.k), np.float32)
        self.own, self.lean = np.full_like(self.shade, 0.5), np.full_like(self.shade, 0.5)
        self.drawn = 0

    def hair(self, x, y, width, shade, clip, own=None):
        """One hair through points (pixels of the finished picture, y up from the bottom), `width` along it; `own`: the number of a hair
        drawn in several runs (none: the next)."""
        self.drawn += 1
        own = (self.drawn if own is None else own) * 0.618034 % 1
        gx, gy = np.gradient(x), np.gradient(y)
        way = 0.5 + 0.5 * gx * np.where(gy < 0, -1, 1) / np.maximum(np.hypot(gx, gy), 1e-6)            # (a line, not an arrow: up, however it was drawn)
        k = self.k
        n = int(max(np.abs(np.diff(x)).sum(), np.abs(np.diff(y)).sum()) * k * 1.3) + 2
        t, s = np.linspace(0, 1, n), np.linspace(0, 1, len(x))
        px, py, w, c, way = (np.interp(t, s, a) for a in (x * k, y * k, np.broadcast_to(width, len(x)) * k / 2, np.broadcast_to(shade, len(x)), way))
        x0, y0, x1, y1 = (int(v) for v in (clip[0] * W * k, clip[1] * H * k, clip[2] * W * k, clip[3] * H * k))
        r = int(np.ceil(w.max() + 1))
        steep = np.abs(np.diff(y)).sum() > np.abs(np.diff(x)).sum()
        for d in range(-r, r + 1):
            ix, iy = (np.floor(px).astype(int) + d, np.floor(py).astype(int)) if steep else (np.floor(px).astype(int), np.floor(py).astype(int) + d)
            off = np.abs(ix + 0.5 - px) if steep else np.abs(iy + 0.5 - py)
            cover = np.clip(w + 0.5 - off, 0, 1) * np.clip(2 * w, 0, 1)
            ok = (ix >= x0) & (ix < x1) & (iy >= y0) & (iy < y1) & (cover > 0.02)
            i, j, cv, sh = H * k - 1 - iy[ok], ix[ok], cover[ok], c[ok] * (1 - 0.30 * (off[ok] / np.maximum(w[ok] + 0.5, 0.5)) ** 2)
            self.shade[i, j] = self.shade[i, j] * (1 - cv) + sh * cv
            self.alpha[i, j] = np.maximum(self.alpha[i, j], cv)
            for sheet, v in ((self.own, own), (self.lean, way[ok])):
                sheet[i, j] = sheet[i, j] * (1 - cv) + v * cv

    def finished(self):
        k = self.k
        a = self.alpha.reshape(H, k, W, k).mean((1, 3))
        c, own, lean = (np.where(a > 0.01, (m * self.alpha).reshape(H, k, W, k).mean((1, 3)) / np.maximum(a, 1e-4), bare) for m, bare in ((self.shade, 0.62), (self.own, 0.5), (self.lean, 0.5)))
        return np.clip(np.stack([srgb(np.tanh(LIFT * linear(c))), srgb(own), srgb(lean), a], -1), 0, 1)


def straight(s):
    rng = np.random.default_rng(4)
    t = np.linspace(0, 1, 24)
    for i in range(6):
        x0, _, x1, _ = AREAS[f"lock{i}"]
        x0, x1 = x0 * W + 6, x1 * W - 6
        mid, half = (x0 + x1) / 2, (x1 - x0) / 2
        points = [(0.0, 1.0), (-0.42, 0.93), (0.40, 0.88)][:1 + i % 3]
        for n in range(130):
            u = rng.uniform(-1, 1)
            p = min(points, key=lambda q: abs(q[0] - u * 0.8) + rng.uniform(0, 0.35))
            end = p[1] * rng.uniform(0.62, 1.0) * (1 - 0.14 * abs(u))
            close = t ** rng.uniform(1.3, 2.3)
            x = mid + half * ((u * 0.97) * (1 - close) + (p[0] + rng.normal(0, 0.085)) * close)
            x += half * 0.05 * np.sin(t * rng.uniform(3, 7) + rng.uniform(0, 6.3)) * t
            if rng.random() < 0.09:                                    # (one that went its own way)
                x += half * rng.uniform(-0.5, 0.5) * t ** 2
            depth = n / 130
            c = (0.26 + 0.44 * depth + rng.normal(0, 0.17)) * (0.70 + 0.34 * np.clip(t * 2.5, 0, 1)) * (1 + 0.12 * np.sin(t * rng.uniform(3, 9) + rng.uniform(0, 6)))
            s.hair(x, t * end * (HALF - 6) + 2, rng.uniform(1.7, 3.0) * (1 - 0.72 * t ** 2.5), np.clip(c, 0.10, 1.0), AREAS[f"lock{i}"])
    for i in range(2):
        x0, _, x1, _ = AREAS[f"loose{i}"]
        x0, x1 = x0 * W + 5, x1 * W - 5
        for n in range(16):
            a, b = rng.uniform(x0, x1, 2)
            x = a + (a * 0.5 + b * 0.5 - a) * t ** 1.5 + (x1 - x0) * 0.10 * np.sin(t * rng.uniform(4, 9) + rng.uniform(0, 6.3))
            s.hair(np.clip(x, x0, x1), t * rng.uniform(0.6, 1.0) * (HALF - 6) + 2, 2.2 * (1 - 0.6 * t ** 2), rng.uniform(0.55, 0.95), AREAS[f"loose{i}"])
    a = AREAS["cap"]                                                   # (the hair next to the skin: no holes in it; half as light as the locks — darker, a parting was a black star)
    rows, cols = slice(int((1 - a[3]) * H * s.k), int((1 - a[1]) * H * s.k)), slice(int(a[0] * W * s.k), int(a[2] * W * s.k))
    s.alpha[rows, cols], s.shade[rows, cols] = 1.0, 0.36
    for _ in range(420):
        x = a[0] * W + rng.uniform(0, 1) * (a[2] - a[0]) * W
        s.hair(x + rng.normal(0, 10) * t, (a[1] + (a[3] - a[1]) * t) * H, 2.2, rng.uniform(0.28, 0.66), a)
    a = AREAS["fade"]                                                  # (the nape: close at the roots, every hair of its own length)
    w, h = (a[2] - a[0]) * W, (a[3] - a[1]) * H
    for i in range(150):                                               # (every third a tuft, or the tips melt into one edge far off)
        x, L = a[0] * W + (0.03 + 0.94 * rng.random()) * w, h * (rng.uniform(0.45, 1.0) if i % 3 == 0 else rng.uniform(0.2, 0.6))
        s.hair(x + rng.normal(0, 9) * t + rng.normal(0, 4) * t ** 2, a[1] * H + L * t, (7.0 if i % 3 == 0 else 2.6) * (1 - 0.88 * t), rng.uniform(0.18, 0.62), a)
    t = np.linspace(0, 1, 8)
    for name, n in (("patch", 210), ("patch2", 170)):                    # (19 mm across: hairs of a millimetre or so, all about one way, thinning out to its edges)
        a = AREAS[name]
        w, h = (a[2] - a[0]) * W, (a[3] - a[1]) * H
        for i in range(n):                                              # (spread like a sunflower's seeds: no clumps)
            L = rng.uniform(0.040, 0.085) * h
            r, q = 0.50 * ((i + rng.uniform(0, 1)) / n) ** 0.68, i * 2.39996 + rng.normal(0, 0.25)
            x, y, lean = a[0] * W + (0.5 + r * np.cos(q)) * w, a[1] * H + (0.5 + r * np.sin(q)) * h - L / 2, rng.normal(0, 0.28)
            s.hair(x + L * lean * (t - 0.5) + L * rng.normal(0, 0.07) * t ** 2, y + L * t, 1.45 * (1 - 0.45 * t), rng.uniform(0.10, 0.36), a)
    for name in ("brow", "brow2"):
        a = AREAS[name]
        w, h = (a[2] - a[0]) * W, (a[3] - a[1]) * H
        for _ in range(19):
            L = rng.uniform(0.55, 0.95) * h
            x, y, lean = a[0] * W + rng.uniform(0.12, 0.88) * w, a[1] * H + rng.uniform(0.0, 0.25) * h, rng.normal(0, 0.10)
            s.hair(x + L * lean * t + L * rng.normal(0, 0.10) * t ** 2, y + np.minimum(L, 0.98 * h + a[1] * H - y) * t, 2.5 * (1 - 0.7 * t ** 1.5), rng.uniform(0.50, 1.0), a)
    for name, n in (("upper", 46), ("lower", 30)):
        a = AREAS[name]
        w, h = (a[2] - a[0]) * W, (a[3] - a[1]) * H
        for i in range(n):
            u = (i + rng.uniform(0.1, 0.9)) / n
            L = h * rng.uniform(0.62, 0.97)
            tuft = 0.035 * np.sin(u * 60)                              # (lashes stand in little tufts)
            s.hair(a[0] * W + w * (u + (tuft + rng.normal(0, 0.012)) * t ** 1.5), a[1] * H + L * t, 4.4 * (1 - 0.8 * t), 0.55, a)


def pieces(s, name, lines, lit=True):
    """Hairs that pass behind one another: [(x, y, depth, width, shade)] in the area's own share of its width and height, drawn
    from the back to the front in short runs."""
    a = AREAS[name]
    runs = []
    for n, (x, y, z, w, c) in enumerate(lines):
        for i in range(0, len(x) - 1, 4):
            j = slice(i, i + 5)
            runs.append((z[j].mean(), n, x[j], y[j], np.broadcast_to(w, len(x))[j], np.broadcast_to(c, len(x))[j] * (0.62 + 0.38 * np.clip(z[j] * 0.5 + 0.5, 0, 1) if lit else 1.0)))
    for _, n, x, y, w, c in sorted(runs, key=lambda q: q[0]):
        s.hair((a[0] + (a[2] - a[0]) * x) * W, (a[1] + (a[3] - a[1]) * y) * H, w, np.clip(c, 0.08, 1), a, n)


def curly(s):
    rng = np.random.default_rng(14)
    t = np.linspace(0, 1, 90)
    for i in range(2):                                                 # a wave: the whole lock swings, its hairs a little out of step
        lines = []
        for n in range(125):
            u, end = rng.uniform(-1, 1), rng.uniform(0.66, 0.99)
            f = (3.1, 4.4)[i] * end
            swing = (0.15, 0.12)[i] * (0.35 + 0.65 * t) * np.sin(2 * np.pi * f * t + rng.normal(0, 0.45) + 0.5 * u)
            x = 0.5 + 0.32 * u * (1 - 0.62 * t ** 1.7) + swing + rng.normal(0, 0.03) * t
            if rng.random() < 0.10:
                x += rng.uniform(-0.16, 0.16) * t ** 2
            lines.append((np.clip(x, 0.02, 0.98), t * end, np.full(len(t), -1 + 2 * n / 125), rng.uniform(1.7, 2.9) * (1 - 0.7 * t ** 2.5),
                          (0.34 + 0.40 * n / 125 + rng.normal(0, 0.14)) * (0.72 + 0.32 * np.clip(t * 2.5, 0, 1)) * (1 + 0.16 * np.cos(2 * np.pi * f * t))))
        pieces(s, f"wave{i}", lines)
    for i in range(3):                                                 # a ringlet: a ribbon of hair wound round nothing
        lines = []
        turns = (5.0, 6.5, 8.5)[i]
        for n in range(105):
            end, on = rng.uniform(0.70, 0.99), rng.normal(0, 0.55)
            wound = 2 * np.pi * turns * t * end + on
            big = (0.31 + rng.normal(0, 0.035)) * np.clip(0.25 + t * 5, 0, 1) * (1 - 0.35 * t ** 3)
            fly = rng.uniform(-0.14, 0.14) * t ** 2 if rng.random() < 0.14 else 0
            lines.append((np.clip(0.5 + big * np.sin(wound) + fly, 0.02, 0.98), np.clip(t * end + 0.016 * np.cos(wound), 0.001, 0.999), np.cos(wound), rng.uniform(1.6, 2.7) * (1 - 0.6 * t ** 3), 0.58 + rng.normal(0, 0.15)))
        pieces(s, f"curl{i}", lines)
    for i in range(2):                                                 # a dreadlock: felted, thicker here and there, hairs standing off it
        a = AREAS[f"rope{i}"]
        lines = []
        thick = lambda y: 0.30 + 0.030 * np.sin(y * (31, 26)[i] + i) + 0.022 * np.sin(y * 71 + 2) - 0.12 * np.clip((y - 0.88) / 0.12, 0, 1) ** 2      # noqa: E731
        for y in np.linspace(0.003, 0.955, 190):                       # (felt under them: no hole through it)
            lines.append((0.5 + np.linspace(-0.93, 0.93, 9) * thick(y), np.full(9, y), np.full(9, -3.0), 4.2, 0.34 * np.sqrt(np.clip(1 - np.linspace(-0.93, 0.93, 9) ** 2, 0.1, 1))))
        for n in range(1500):
            y0, u, lean = rng.uniform(-0.05, 0.965), rng.uniform(-1, 1), rng.uniform(0.25, 1.0) * rng.choice((-1, 1, 1))
            q = np.linspace(0, 1, 9)
            across = np.clip(u + lean * (q - 0.5) * 1.5, -1, 1)
            y = np.clip(y0 + q * rng.uniform(0.030, 0.075), 0.001, 0.972)
            lines.append((0.5 + across * thick(y), y, np.sqrt(np.clip(1 - across ** 2, 0, 1)) + rng.normal(0, 0.2), rng.uniform(2.0, 3.6), 0.50 * (0.45 + 0.65 * np.sqrt(np.clip(1 - across ** 2, 0, 1))) + rng.normal(0, 0.10)))
        for n in range(170):
            y0, sd = rng.uniform(0.0, 0.94), rng.choice((-1, 1))
            q = np.linspace(0, 1, 9)
            lines.append((np.clip(0.5 + sd * (thick(y0) - 0.03 + 0.15 * q * rng.uniform(0.3, 1)), 0.02, 0.98), np.clip(y0 + 0.030 * q * rng.uniform(-0.4, 1) + 0.006 * np.sin(q * 5), 0.001, 0.999), np.full(9, 1.5), 1.6 * (1 - 0.6 * q), 0.55))
        pieces(s, f"rope{i}", lines)
    lines = []                                                         # a braid of three: the lobes lean in from the left and the right in turn
    lobes = 15
    for k in range(-1, lobes + 1):
        sd = 1 if k % 2 else -1
        for n in range(60):                                            # (each from its own edge down over the middle, over the one before)
            u = rng.uniform(-1, 1)
            q = np.linspace(0, 1, 14)
            x = 0.5 + sd * (0.40 * np.cos(q * 1.72) + 0.030 * (1 - np.abs(u)) * (1 - q))
            y = (k + 0.10 + 1.45 * q ** 1.25 + 0.98 * u * (1 - 0.35 * q)) / lobes
            ok = (y > 0) & (y < 1)
            if ok.sum() > 4:
                lines.append((x[ok], y[ok], np.full(ok.sum(), k * 1.0), rng.uniform(1.9, 3.0), 0.66 * (1 - 0.55 * np.abs(u) ** 2.5) * (0.58 + 0.46 * np.sin(np.pi * (0.12 + 0.80 * q[ok]))) + rng.normal(0, 0.09)))
    pieces(s, "braid", lines, lit=False)
    for i in range(2):                                                 # frizz: small coils lying every way, thinning out to the edge
        lines = []
        for n in range((620, 430)[i]):
            r, q, go = 0.47 * rng.random() ** 0.62, rng.uniform(0, 6.283), rng.uniform(0, 6.283)
            z = np.linspace(0, 1, 60)
            L, big, f = rng.uniform(0.10, 0.24), rng.uniform(0.012, 0.024) * (1, 1.4)[i], rng.uniform(1.6, 3.4)
            along, side = L * (z - 0.5), big * np.sin(2 * np.pi * f * z + q)
            x, y = 0.5 + r * np.cos(q) + along * np.cos(go) - side * np.sin(go), 0.5 + r * np.sin(q) + along * np.sin(go) + side * np.cos(go)
            lines.append((np.clip(x, 0.01, 0.99), np.clip(y, 0.01, 0.99), np.cos(2 * np.pi * f * z + q) * 0.6 + rng.uniform(-1, 1), rng.uniform(1.6, 2.6), np.clip(0.56 + rng.normal(0, 0.13), 0.25, 0.85)))
        pieces(s, f"frizz{i}", lines)
    q = np.linspace(0, 1, 6)
    for i, (n, long_) in enumerate(((1000, 0.15), (700, 0.22))):       # cropped close: short hairs one way, a head's skin just seen between them
        a = AREAS[f"short{i}"]
        w, h = (a[2] - a[0]) * W, (a[3] - a[1]) * H
        spots = np.stack([(np.arange(n) * 0.754877) % 1, (np.arange(n) * 0.569840) % 1], 1) + rng.normal(0, 0.012, (n, 2))      # (spread evenly)
        for u, v in spots:
            edge = min(u, 1 - u, v, 1 - v)
            if rng.random() > 0.35 + edge * 9:                          # (a patch thins out: laid over the next one it leaves no edge)
                continue
            L = long_ * rng.uniform(0.7, 1.15) * h
            x, lean = a[0] * W + u * w, rng.normal(0, 0.16)
            s.hair(x + L * lean * q, a[1] * H + (v * (1 - long_)) * h + L * q, 3.4 * (1 - 0.65 * q), rng.uniform(0.32, 0.78), a)


def draw():
    s = Sheet()
    straight(s)
    curly(s)
    return s.finished()


if __name__ == "__main__":
    from PIL import Image
    im = draw()
    os.makedirs(sys.argv[1], exist_ok=True)
    Image.fromarray((im * 255 + 0.5).astype(np.uint8)).save(os.path.join(sys.argv[1], "strands.png"))
    print("STRANDS", {k: tuple(round(x, 3) for x in v) for k, v in AREAS.items()})
