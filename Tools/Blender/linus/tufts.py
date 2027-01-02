"""The sheet Linus's coat is laid out of: wisps of fur drawn hair by hair at their true size. A raccoon's coat is a dark woolly undercoat with long
guard hairs lying loosely over it, each on its own: dark at the root, pale further out, some black at the tip, some dark all along. They lean
together a little and cross one another; between them one sees down into the dark. What it is not: pencils of hair run together to a point —
those are scales. A wisp has no edge at its roots either: its hairs start here and there.

Channels: red how light a hair is where the coat has one plain colour (his white, his black), blue how light where it is grizzled (root, band and
tip), green the hair's own number, alpha. The point's alpha mixes red and blue (fur.py); all but alpha are stored as sRGB, as the game reads the file.

`save(folder)` → raccoon_fur.png, 1024 × 1024 (roots at the bottom).
AREAS: name → (u0, v0, u1, v1); SIZE: name → (width, length) in metres."""
import os

import numpy as np

PIXELS = 1024
THICK = 0.105                                                          # millimetres a pixel
# the kind, how many side by side, width and length in mm; every second of a kind is a loose one (half the hairs)
ROWS = (("body", 9, 11.6, 42.0), ("mid", 13, 7.9, 25.5), ("wool", 7, 15.0, 19.5), ("face", 20, 5.1, 13.4))


def _placed():
    areas, size, y, count = {}, {}, 0, {}
    for kind, many, wide, long_ in ROWS:
        w, h = int(wide / THICK), int(long_ / THICK)
        for i in range(many):
            n = count.get(kind, 0)
            count[kind] = n + 1
            name, x = f"{kind}{'_loose' if n % 2 and kind != 'wool' else ''}{n}", i * (w + 3)
            areas[name] = ((x + 2) / PIXELS, (y + 1) / PIXELS, (x + w - 2) / PIXELS, (y + h - 2) / PIXELS)
            size[name] = ((w - 4) * THICK * 0.001, (h - 3) * THICK * 0.001)
        y += h + 3
    if y > PIXELS - 24:
        raise SystemExit(f"{y} pixels of rows do not fit")
    areas["line"] = (0.01, (y + 4) / PIXELS, 0.99, (PIXELS - 4) / PIXELS)    # (a whisker: soft across v, whole along u)
    return areas, size


AREAS, SIZE = _placed()


def names(kind, loose=False):
    return [n for n in SIZE if n.startswith(kind) and ("_loose" in n) == (loose and kind != "wool")]


class Sheet:
    """Drawn twice as large, then halved: (plain, grizzled, the hair's number, alpha)."""
    def __init__(self, k=2):
        self.k, n = k, PIXELS * k
        self.of = [np.full((n, n), v, np.float32) for v in (0.8, 0.4, 0.5)]
        self.alpha = np.zeros((n, n), np.float32)
        self.drawn = 0

    def hair(self, x, y, wide, plain, grizzled, clip):
        """One hair through points (pixels of the finished picture, y up), its width and both its shades along it; over those drawn before it."""
        self.drawn += 1
        k, own = self.k, self.drawn * 0.618034 % 1
        n = int(np.abs(np.diff(y)).sum() * k * 1.3) + 2
        t, s = np.linspace(0, 1, n), np.linspace(0, 1, len(x))
        px, py, w, a, b = (np.interp(t, s, v) for v in (x * k, y * k, wide * k / 2, plain, grizzled))
        x0, y0, x1, y1 = (int(c * PIXELS * k) for c in clip)
        for d in range(-int(np.ceil(w.max() + 1)), int(np.ceil(w.max() + 1)) + 1):
            ix, iy = np.floor(px).astype(int) + d, np.floor(py).astype(int)
            off = np.abs(ix + 0.5 - px)
            cover = np.clip(w + 0.5 - off, 0, 1) * np.clip(2 * w, 0, 1)
            ok = (ix >= x0) & (ix < x1) & (iy >= y0) & (iy < y1) & (cover > 0.02)
            i, j, cv = PIXELS * k - 1 - iy[ok], ix[ok], cover[ok]
            for plane, v in zip(self.of, (a[ok], b[ok], own)):
                plane[i, j] = plane[i, j] * (1 - cv) + v * cv
            self.alpha[i, j] = np.maximum(self.alpha[i, j], cv)

    def finished(self):
        """(rows from the top, columns, 4); where nothing is drawn, the nearest hairs' colour: the smaller pictures of it mix nothing foreign in."""
        k, n = self.k, PIXELS
        mean = lambda m: m.reshape(n, k, n, k).mean((1, 3))
        a = mean(self.alpha)
        of = [mean(m * self.alpha) for m in self.of]
        reach, sums = a.copy(), [m.copy() for m in of]
        for r in (1, 2, 4, 8):
            for axis in (0, 1):
                reach, *sums = (m + 0.5 * (np.roll(m, r, axis) + np.roll(m, -r, axis)) for m in (reach, *sums))
        out = [np.where(a > 0.02, m / np.maximum(a, 1e-4), s / np.maximum(reach, 1e-6)) for m, s in zip(of, sums)]
        srgb = [np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055) for c in np.clip(out, 0, 1)]
        return np.stack([srgb[0], srgb[2], srgb[1], a], -1)


T = np.linspace(0, 1, 22)


def band(rng, t):
    """A guard hair's light down its length, `t` from its root: one in three is dark all along, one in three ends black, the rest stay pale to the tip."""
    sort, at = rng.random(), rng.uniform(0.34, 0.56)
    if sort < 0.30:
        return np.full(len(t), rng.uniform(0.15, 0.27))
    k = np.clip((t - at + 0.16) / 0.30, 0, 1)
    light = 0.20 + (rng.uniform(0.60, 0.84) - 0.20) * k * k * (3 - 2 * k)
    if sort < 0.58:
        e = np.clip((t - rng.uniform(0.74, 0.86)) / 0.10, 0, 1)
        light = light * (1 - e) + 0.10 * e
    return light


def wisp(sheet, rng, name):
    a, (wide, long_) = AREAS[name], (s * 1000 for s in SIZE[name])
    loose, kind, half = "_loose" in name, name.split("_")[0].rstrip("0123456789"), wide / 2
    todo = []                                                          # (depth, x in mm off the middle, share of the height, mm wide, plain, grizzled)

    def grow(depth, root, lean, bow, end, thick, late=0.14):
        """A hair from its root (mm off the middle) to the height `end` (a share), leaning so many mm by its tip and bowed on the way."""
        t0 = min(late * rng.random() + 0.10 * (root / half) ** 2, 0.5 * end)
        s = t0 + (end - t0) * T
        x = root + lean * (s / end) ** 1.5 + bow * np.sin(s / end * rng.uniform(2.2, 4.4) + rng.uniform(0, 6.3)) * T
        wool = kind == "wool"
        light = np.full(len(T), rng.uniform(0.15, 0.34)) * (0.55 + 0.45 * T) if wool else band(rng, s / end)
        plain = np.clip((0.66 + 0.34 * np.clip(s * 2.4, 0, 1)) * (0.84 + rng.normal(0, 0.15)), 0.25, 1)
        todo.append((depth, x, s, thick * (1 - 0.72 * T ** 1.8) * (0.5 + 0.5 * np.clip(T * 7, 0, 1)), plain, light))
    if kind == "wool":
        for _ in range(int(wide * 7)):
            grow(rng.random(), rng.uniform(-0.95, 0.95) * half, rng.normal(0, 1.1), rng.normal(0, 0.5), rng.uniform(0.35, 1.0), rng.uniform(0.14, 0.22), 0.3)
    else:
        size, each, thick = dict(body=(3.3, 7, 0.215), mid=(2.5, 6, 0.190), face=(1.5, 5, 0.155))[kind]
        few = 0.55 if loose else 1.0
        # the short ones between, then the long ones: they lean together in threes and sevens, and a third of them go their own way
        for _ in range(int(wide * 2.6 * few)):
            grow(rng.uniform(-2, -0.6), rng.uniform(-0.94, 0.94) * half, rng.normal(0, 0.03) * long_, rng.normal(0, 0.008) * long_, rng.uniform(0.25, 0.62), thick * 0.8)
        for c in range(max(int(round(wide / size * few)), 2)):
            mid, high, depth = rng.uniform(-0.80, 0.80) * half, rng.uniform(0.72, 1.0), rng.uniform(-1, 1)
            lean, bow = rng.normal(0, 0.022) * long_ - 0.06 * mid, rng.normal(0, 0.008) * long_
            for _ in range(rng.integers(each - 2, each + 3)):
                own = rng.normal(0, 0.55) * size * 0.5
                grow(depth + rng.normal(0, 0.5), mid + own, lean - own * rng.uniform(0.0, 0.40), bow + rng.normal(0, 0.005) * long_, high * rng.uniform(0.74, 1.0), thick * rng.uniform(0.75, 1.15))
        for _ in range(int(wide * 1.0 * few) + 1):
            root = rng.uniform(-0.85, 0.85) * half
            grow(rng.uniform(-0.5, 1.6), root, rng.normal(0, 0.032) * long_ - 0.06 * root, rng.normal(0, 0.010) * long_, rng.uniform(0.6, 1.0), thick * rng.uniform(0.7, 1.0))
    todo.sort(key=lambda h: h[0])
    w, h = (a[2] - a[0]) * PIXELS, (a[3] - a[1]) * PIXELS
    for i, (_, x, s, thick, plain, light) in enumerate(todo):
        u = np.clip(x / half, -1.3, 1.3)
        u = np.where(np.abs(u) < 0.75, u, np.sign(u) * (0.75 + 0.22 * np.tanh((np.abs(u) - 0.75) / 0.22)))
        under = 0.62 + 0.38 * (i / len(todo)) ** 0.8                    # (what lies under others is in their shade)
        sheet.hair(a[0] * PIXELS + (u * 0.5 + 0.5) * w, a[1] * PIXELS + s * (h - 1), thick / THICK, plain * under, light * under, a)


def draw():
    sheet = Sheet()
    for k, name in enumerate(SIZE):
        wisp(sheet, np.random.default_rng(40 + k), name)
    im = sheet.finished()
    a = AREAS["line"]
    rows = np.arange(int((1 - a[3]) * PIXELS), int((1 - a[1]) * PIXELS))
    im[rows, :, :3], im[rows, :, 3] = (0.95, 0.735, 0.735), np.clip(1.25 * (1 - np.abs((rows + 0.5 - rows.mean()) / (len(rows) / 2)) ** 2), 0, 1)[:, None]
    return im


def save(path):
    """Draws the sheet and writes it (Blender's Python has no PIL: its own images do)."""
    im = draw()
    os.makedirs(path, exist_ok=True)
    import bpy
    img = bpy.data.images.new("raccoon_fur", PIXELS, PIXELS, alpha=True)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    img.pixels.foreach_set(im[::-1].astype(np.float32).ravel())
    img.filepath_raw, img.file_format = os.path.join(path, "raccoon_fur.png"), "PNG"
    img.save()
