"""The second atlas of strands: what the hairstyles grown strand by strand (grown.py) are laid out of. Every drawing is a real lock seen from
outside: hairs in millimetres, gathered into clumps of one to three millimetres with gaps between them, some gone their own way, the ends
of every length over the last third — no lock runs to a point, and none has a straight side. (strands.py's locks were 130 hairs drawn
together to one point: a strip of them was a spike.)

Each kind comes in four densities, by the layer it is for: `full` (what covers the scalp), `half` (the mass), `thin` (over it: the hair one
sees), `few` (single hairs off the outline), and at the length it is worn at: a drawing for 6 cm stretched over 2 is a brush.

  long   20 cm, straight with a little swing     mid    7 cm     short  3 cm
  curl   11 cm of curls: clumps of five to forty hairs wound at 2 cm a turn, several to a card, out of step
  beard  3 cm: thicker hairs, each with a bend of its own, hardly clumped
  felt   what lies under it all: the same with no holes
  skin   a patch of hairs a centimetre long lying on the skin, thinning out to its edges: a hairline, what a gap shows
  stub   the same of a beard: single thick hairs, fewer and fewer from the middle outwards, no rim to be seen where one lies on the skin
  dots   what a clipper set to nothing leaves: hairs a millimetre or two long, fewer and fewer towards the tip
  ringlet  20 cm of one long curl, 26 mm a turn        ring   7 cm of small ones, 12 mm a turn        frizz  3 cm of coils hardly wider than a hair is thick
  braid  7 cm of three strands plaited: it goes on into itself, one drawing after the other        rope   7 cm of a dreadlock's felt, no edge to it (it goes round one)

Channels and brightness as strands.py's (Hair.shader reads both alike): red how light, green the hair's own number, blue its way, alpha.

Run:  python Tools/Blender/human_pilot/locks.py <maps folder>      → locks.png, 2048 × 2048 (roots at the bottom)
AREAS: name → (u0, v0, u1, v1); SIZE: name → (width, length) in metres."""
import os
import sys

import numpy as np

import strands
from strands import H, W

THICK = 0.105                                                    # a millimetre's share a texel is across the hairs: the drawings' scale


LATER = ((0, "ringlet", "half", 1, 20.0), (1, "ring", "half", 2, 14.0), (1, "ring", "thin", 1, 11.0), (1, "braid", "", 1, 13.0), (1, "rope", "", 1, 14.0), (2, "frizz", "half", 1, 18.5), (2, "frizz", "thin", 1, 18.5), (3, "dots", "", 1, 7.6))


def _placed():
    """The sheet, in pixels: rows of drawings from the bottom up, 4 pixels between them."""
    areas, size, ends, y = {}, {}, [], 0
    rows = (
        (1024, 200.0, [("long", "full", 1, 21), ("long", "half", 2, 14), ("long", "thin", 2, 10), ("long", "few", 2, 6.4)],
         112.0, [("curl", "full", 1, 25), ("curl", "half", 2, 21), ("curl", "thin", 2, 17), ("curl", "few", 1, 11)]),
        (512, 72.0, [("mid", "full", 2, 21), ("mid", "half", 3, 14), ("mid", "thin", 4, 10), ("mid", "few", 3, 6.4)], 0, []),
        (256, 32.0, [("short", "full", 1, 18), ("short", "half", 3, 12), ("short", "thin", 3, 9), ("short", "few", 3, 6)], 26.0, [("skin", "", 2, 26), ("felt", "", 1, 26)]),
        (256, 32.0, [("beard", "full", 2, 17), ("beard", "half", 3, 12.5), ("beard", "thin", 4, 9.5), ("beard", "few", 3, 6.5)], 26.0, [("stub", "", 3, 26)]),
    )
    for high, long_a, first, long_b, second in rows:
        x = 0
        for long_, group in ((long_a, first), (long_b, second)):
            for kind, dense, many, wide in group:                        # (what came later stands behind them in its row: a drawing's number is its seed)
                for i in range(many):
                    name = f"{kind}_{dense}{i}" if dense else f"{kind}{i}"
                    w = int(round(wide / THICK)) if kind not in ("skin", "felt", "stub") else 248
                    areas[name] = ((x + 2) / W, (y + 2) / H, (x + w - 2) / W, (y + high - 2) / H)
                    size[name] = (wide * (w - 4) / w * 0.001, long_ * 0.001)
                    x += w
        ends.append((x, y, high, long_a))
        y += high
    for row, kind, dense, many, wide in LATER:
        for i in range(many):
            x, y, high, long_ = ends[row]
            name, w = f"{kind}_{dense}{i}" if dense else f"{kind}{i}", int(round(wide / THICK))
            areas[name] = ((x + 2) / W, (y + 2) / H, (x + w - 2) / W, (y + high - 2) / H)
            size[name] = (wide * (w - 4) / w * 0.001, long_ * 0.001)
            ends[row] = (x + w, y, high, long_)
    if max(x for x, *_ in ends) > W:
        raise SystemExit(f"rows of {[x for x, *_ in ends]} pixels do not fit")
    return areas, size


AREAS, SIZE = _placed()
HAIRS = dict(full=150, half=78, thin=30, few=7)                       # of a straight lock; the others by their own share


def names(kind, dense):
    return [n for n in AREAS if n.startswith(f"{kind}_{dense}")]


def smooth(rng, t, rough, n=1):
    """A slow wander along t, (n, len(t)), about 1 at most, none at the root."""
    k = max(int(round(rough)) + 2, 3)
    knots = rng.normal(0, 0.6, (n, k))
    knots[:, 0] = 0
    at = np.linspace(0, 1, k)
    fine = np.linspace(0, 1, 64)
    a = np.stack([np.interp(fine, at, q) for q in knots])
    kernel = np.hanning(64 // k * 2 + 3)
    a = np.apply_along_axis(lambda q: np.convolve(np.pad(q, len(kernel) // 2, mode="edge"), kernel / kernel.sum(), "valid"), 1, a)
    a -= a[:, :1]
    return np.stack([np.interp(t, fine, q) for q in a])


class Lock:
    """Hairs of one drawing, millimetres: x across it (0 its middle), y up from the roots, z towards the viewer."""

    def __init__(self, name, wide, long_):
        self.name, self.wide, self.long, self.runs = name, wide, long_, []

    def add(self, x, y, z, width, shade, every=None):
        """One hair; `every`: drawn in runs of so many points, each behind or before what it passes (a curl), else whole."""
        n = self.runs[-1][1] + 1 if self.runs else 0
        u = x / (0.5 * self.wide)                                      # (none runs along the drawing's edge: it turns back before it)
        x = 0.5 * self.wide * np.where(np.abs(u) < 0.70, u, np.sign(u) * (0.70 + 0.27 * np.tanh((np.abs(u) - 0.70) / 0.27)))
        step = every or len(x)
        for i in range(0, len(x) - 1, step):
            j = slice(i, i + step + 1)
            self.runs.append((z[j].mean(), n, x[j], y[j], np.broadcast_to(width, len(x))[j], np.broadcast_to(shade, len(x))[j]))

    def draw(self, sheet, first):
        a = AREAS[self.name]
        w, h = (a[2] - a[0]) * W, (a[3] - a[1]) * H
        z = np.array([r[0] for r in self.runs])
        deep = np.empty(len(z))
        deep[np.argsort(z)] = np.linspace(0, 1, len(z))                  # (how much lies before it: what is behind the others is in their shade)
        for k in np.argsort(z, kind="stable"):
            _, n, x, y, width, shade = self.runs[k]
            sheet.hair(a[0] * W + (x / self.wide + 0.5) * w, a[1] * H + np.clip(y / self.long, 0, 1) * (h - 1), width,
                       np.clip(shade * (0.40 + 0.60 * deep[k] ** 0.8), 0.06, 1), a, first + n)
        return max(r[1] for r in self.runs) + 1


def straight(rng, name, dense, wide, long_, points=44, swing=1.0):
    """A lock of hair with little wave: clumps one over another, side by side where they grow, each gathering to an end of its own — some short of the
    others, their middle hairs the longest — and hairs that left theirs for the next one."""
    lock, n = Lock(name, wide, long_), int(HAIRS[dense] * wide / dict(full=21, half=14, thin=10, few=6.4)[dense])
    t = np.linspace(0, 1, points)
    clumps = dict(full=11, half=7, thin=5, few=4)[dense]
    middle = (np.arange(clumps) + rng.uniform(0.2, 0.8, clumps)) / clumps * 2 - 1
    order = rng.permutation(clumps)                                      # (which lies over which has nothing to do with where they are)
    size, high = rng.uniform(0.5, 1.5, clumps), rng.uniform(0.62, 1.0, clumps)
    high[rng.integers(clumps)] = 1.0
    depth, tone = (order / max(clumps - 1, 1) * 2 - 1) * 1.2, rng.normal(0, 0.03, clumps)
    lean = (smooth(rng, t, 2, clumps) * 0.12 + smooth(rng, t, 4, clumps) * 0.035) * wide * swing
    ends = middle * rng.uniform(0.35, 1.0, clumps) + rng.normal(0, 0.16, clumps)
    reach = 0.5 * wide - 0.9
    for i in range(n):
        c = rng.choice(clumps, p=size / size.sum()) if dense != "few" else i % clumps
        own = np.clip(rng.normal(0, 0.55), -1.3, 1.3)
        r = 0.5 * wide / clumps * dict(full=2.6, half=2.0, thin=1.8, few=1.6)[dense] * size[c] ** 0.5
        close = 1 - 0.80 * np.clip(t / 0.85, 0, 1) ** 1.25                # (its hairs come together towards its end)
        x = (middle[c] + (ends[c] - middle[c]) * t ** 1.5) * reach + lean[c] + own * r * close + smooth(rng, t, 5)[0] * 0.45 * np.clip(t * 3, 0, 1)
        if rng.random() < (0.16 if dense != "few" else 0.30):              # (one that left it)
            x = x + rng.uniform(-0.32, 0.32) * wide * t ** 1.6
        end = high[c] * (1 - 0.13 * abs(own)) * (1 - (0.42 if dense != "full" else 0.32) * rng.random() ** 2.0)
        x = np.interp(t * end, t, x)
        z = depth[c] + rng.normal(0, 0.35)
        width = rng.uniform(1.8, 2.7) * (1 - 0.45 * np.clip((t - 0.70) / 0.30, 0, 1) ** 1.3)
        lock.add(x, t * end * long_, np.full(points, z), width, 0.74 + tone[c] + rng.normal(0, 0.075))
    return lock


def curled(rng, name, dense, wide, long_, points=150, clumps=None, turn=(18.0, 23.0), round_=(2.9, 4.4), many=None, strays=None):
    """Curls: clumps of hair wound round nothing, each its own thickness and turn (`turn`: millimetres to one, `round_`: its radius), and frizz
    between them."""
    lock, t = Lock(name, wide, long_), np.linspace(0, 1, points)
    clumps = clumps or dict(full=8, half=4, thin=2, few=1)[dense]
    middle = ((np.arange(clumps) + rng.uniform(0.3, 0.7, clumps)) / clumps * 2 - 1) if clumps > 1 else np.zeros(1)
    turn, hairs = rng.uniform(*turn), many or dict(full=(16, 30), half=(16, 34), thin=(9, 18), few=(3, 5))[dense]
    for c in range(clumps):
        many = int(rng.uniform(*hairs))
        big = min(rng.uniform(*round_), 0.5 * wide - 2.0)
        own = turn * rng.uniform(0.86, 1.16)
        end_c, phase, depth, tone = rng.uniform(0.80, 1.0), rng.uniform(0, 6.283), rng.uniform(-3, 3), rng.normal(0, 0.03)
        if c == 0:
            end_c = 1.0
        lead = smooth(rng, t, 3)[0] * 1.6 + middle[c] * max(0.5 * wide - big - 1.2, 0)
        open_ = np.clip(0.30 + t * 3.5, 0, 1) * (1 + 0.18 * smooth(rng, t, 4)[0])
        for i in range(many):
            q, r = rng.normal(0, 0.26), rng.normal(0, 0.55)
            end = end_c * (1 - 0.28 * rng.random() ** 2)
            y = t * end * long_
            a = 2 * np.pi * y / own + phase + q + 0.5 * smooth(rng, t, 3)[0]
            rad = big * open_ + r * (0.5 + 0.5 * open_) * min(big / 2.9, 1)
            x = np.interp(t * end, t, lead) + rad * np.sin(a) + smooth(rng, t, 5)[0] * 0.35
            if rng.random() < 0.10:
                x += rng.uniform(-3.0, 3.0) * t ** 1.8
            z = depth + rad * np.cos(a)
            width = rng.uniform(1.8, 2.7) * (1 - 0.45 * np.clip((t - 0.75) / 0.25, 0, 1))
            lock.add(x, np.clip(y + 1.5 * np.cos(a), 0.2, long_), z, width, (0.70 + tone + rng.normal(0, 0.06)) * (0.80 + 0.20 * np.clip(np.cos(a) * 0.7 + 0.5, 0, 1)), every=5)
    for i in range(strays or dict(full=22, half=12, thin=7, few=3)[dense]):          # (hairs of no clump, each with a wave of its own)
        x0, end = rng.uniform(-0.42, 0.42) * wide, rng.uniform(0.4, 1.0)
        a = 2 * np.pi * t * end * long_ / (rng.uniform(0.6, 1.3) * turn) + rng.uniform(0, 6.283)
        x = x0 + rng.uniform(0.8, 2.4) * np.sin(a) * np.clip(t * 4, 0, 1) + smooth(rng, t, 3)[0] * 1.5
        lock.add(x, t * end * long_, rng.uniform(-3, 4) + np.cos(a), rng.uniform(1.6, 2.2), 0.70 + rng.normal(0, 0.06), every=5)
    return lock


def bearded(rng, name, dense, wide, long_, points=30):
    """A beard's hair: coarse, bent every way, together only loosely."""
    lock, t = Lock(name, wide, long_), np.linspace(0, 1, points)
    n = int(dict(full=92, half=50, thin=26, few=8)[dense])
    clumps = dict(full=8, half=6, thin=4, few=4)[dense]
    middle, lean = np.linspace(-0.82, 0.82, clumps) + rng.normal(0, 0.06, clumps), rng.normal(0, 0.10, clumps)
    for i in range(n):
        c = i % clumps
        root = rng.uniform(-0.46, 0.46) * wide
        to = middle[c] * 0.42 * wide
        end = 1 - 0.55 * rng.random() ** 1.3
        x = root + (to - root) * 0.55 * t ** 1.4 + (lean[c] + rng.normal(0, 0.09)) * t * long_ * 0.45
        bend = rng.uniform(0.35, 0.95) * np.sin(2 * np.pi * t * end * long_ / rng.uniform(9, 17) + rng.uniform(0, 6.283))
        x = x + (bend - bend[0]) * np.clip(t * 2.5, 0, 1)
        width = rng.uniform(2.3, 3.4) * (1 - 0.45 * np.clip((t - 0.72) / 0.28, 0, 1))
        lock.add(x, t * end * long_, np.full(points, rng.uniform(-1, 1)), width, 0.72 + rng.normal(0, 0.10))
    return lock


def on_skin(rng, name, wide, long_, points=8):
    """A patch of hairs lying about one way, thick in its middle and none at its edges."""
    lock, t = Lock(name, wide, long_), np.linspace(0, 1, points)
    n = (330, 210)[int(name[-1])]
    for i in range(n):                                                 # (spread like a sunflower's seeds: no clumps, no bare spots)
        r, a = 0.42 * ((i + rng.random()) / n) ** 0.62, i * 2.39996 + rng.normal(0, 0.3)
        L = rng.uniform(4.5, 9.0)
        x0, y0, lean = r * np.cos(a) * wide, (0.5 + r * np.sin(a)) * long_ - L / 2, rng.normal(0, 0.20)
        x = x0 + lean * L * (t - 0.5) + rng.normal(0, 0.10) * L * t ** 2
        lock.add(np.clip(x, -0.49 * wide, 0.49 * wide), np.clip(y0 + L * t, 0.1, long_ - 0.1), np.full(points, rng.uniform(-1, 1)), rng.uniform(1.7, 2.3) * (1 - 0.35 * t), 0.66 + rng.normal(0, 0.08))
    return lock


def stubs(rng, name, wide, long_, points=7):
    """Beard hairs lying on the skin, each by itself."""
    lock, t = Lock(name, wide, long_), np.linspace(0, 1, points)
    n = (170, 130, 60)[int(name[-1])]
    for i in range(n):
        r, a = 0.42 * ((i + rng.random()) / n) ** 0.85, i * 2.39996 + rng.normal(0, 0.4)
        L = rng.uniform(4.0, 8.5)
        lean, bend = rng.normal(0, 0.24), rng.normal(0, 0.16)
        x = r * np.cos(a) * wide + lean * L * (t - 0.5) + bend * L * t ** 2
        lock.add(np.clip(x, -0.49 * wide, 0.49 * wide), np.clip((0.5 + r * np.sin(a)) * long_ + L * (t - 0.5), 0.1, long_ - 0.1), np.full(points, rng.uniform(-1, 1)), rng.uniform(2.3, 3.2) * (1 - 0.45 * t), 0.72 + rng.normal(0, 0.10))
    return lock


def dotted(rng, name, wide, long_):
    """Hairs cut off just over the skin."""
    lock, t = Lock(name, wide, long_), np.linspace(0, 1, 4)
    for _ in range(330):
        x, y = rng.uniform(-0.47, 0.47), 0.47 - 0.95 * np.sqrt(rng.random())
        L, lean = rng.uniform(0.7, 2.0), rng.normal(0, 0.35)
        lock.add(x * wide + lean * L * t, (0.5 + y) * long_ + L * (t - 0.5), np.full(4, rng.uniform(-1, 1)), rng.uniform(2.2, 3.2), 0.70 + rng.normal(0, 0.10))
    return lock


def plaited(name, wide, long_, lobes=10, points=16):
    """A braid of three: strands from the left and the right in turn, each over the one before; its end is its beginning."""
    lock, q = Lock(name, wide, long_), np.linspace(0, 1, points)
    for k in range(-2, lobes + 2):
        own = np.random.default_rng(700 + k % lobes)                    # (the lobe that leaves over the top comes in again from below)
        sd = 1 if k % 2 else -1
        for _ in range(64):
            u = own.uniform(-1, 1)
            x = sd * (0.44 * np.cos(q * 1.80) + 0.030 * (1 - abs(u)) * (1 - q)) * wide
            y = (k + 0.10 + 1.45 * q ** 1.25 + 0.98 * u * (1 - 0.35 * q)) / lobes * long_
            shade, ok = 0.80 * (1 - 0.50 * abs(u) ** 2.5) * (0.62 + 0.42 * np.sin(np.pi * (0.12 + 0.80 * q))) + own.normal(0, 0.06), (y > 0) & (y < long_)
            if ok.sum() > 3:
                lock.add(x[ok], y[ok], np.full(ok.sum(), k + 0.3 * own.random()), own.uniform(1.9, 2.8), shade[ok])
    return lock


def frizzed(rng, name, dense, wide, long_, points=70):
    """A puff of coils hardly wider than a hair is thick, each wandering its own way: close in the middle, loose towards every side, so that no
    edge of the card shows."""
    lock, t = Lock(name, wide, long_), np.linspace(0, 1, points)
    for _ in range(dict(half=150, thin=70)[dense]):
        a, r = rng.uniform(0, 6.283), rng.random() ** 0.62 * 0.40
        way, L, turn, big = rng.uniform(0, 6.283), rng.uniform(6.0, 13.0), rng.uniform(3.4, 5.6), rng.uniform(0.6, 1.25)
        way = way + (t - 0.5) * rng.normal(0, 1.6)
        x, y = (np.cumsum(f(way)) / points * L for f in (np.cos, np.sin))
        x, y = x - x.mean() + np.cos(a) * r * wide, y - y.mean() + (0.5 + np.sin(a) * r) * long_
        phase, depth, tone = rng.uniform(0, 6.283), rng.uniform(-3, 3), 0.70 + rng.normal(0, 0.05)
        for _ in range(int(rng.integers(2, 5))):                         # (a few hairs share each coil)
            s = 2 * np.pi * t * L / turn + phase + rng.normal(0, 0.25)
            rad = big * rng.uniform(0.85, 1.15)
            u, v = x - np.sin(way) * rad * np.sin(s), y + np.cos(way) * rad * np.sin(s) + 0.5 * np.cos(s)
            if np.abs(u).max() < 0.49 * wide and v.min() > 0.2 and v.max() < long_ - 0.2:
                lock.add(u, v, depth + rad * np.cos(s), rng.uniform(1.7, 2.4), tone * (0.80 + 0.20 * np.clip(np.cos(s) * 0.7 + 0.5, 0, 1)), every=5)
    return lock


def matted(rng, name, wide, long_, points=9):
    """A dreadlock's felt: hairs over one another, mostly along it, wound a little about it."""
    lock, q = Lock(name, wide, long_), np.linspace(0, 1, points)
    for _ in range(1500):
        lean, L = rng.uniform(-0.2, 1.0) * 0.5, rng.uniform(4.0, 9.0)
        x = rng.uniform(-0.55, 0.55) * wide + lean * L * (q - 0.5) + 0.35 * np.sin(q * rng.uniform(2, 7) + rng.uniform(0, 6.283))
        lock.add(np.clip(x, -0.5 * wide, 0.5 * wide), np.clip(rng.uniform(-3, long_) + L * q, 0.05, long_ - 0.05), np.full(points, rng.uniform(-1, 1)), rng.uniform(1.8, 3.0), 0.70 + rng.normal(0, 0.10))
    return lock


def solid(sheet, name, shade):
    """No holes in it."""
    a = AREAS[name]
    rows, cols = slice(int((1 - a[3]) * H * sheet.k), int((1 - a[1]) * H * sheet.k)), slice(int(a[0] * W * sheet.k), int(a[2] * W * sheet.k))
    sheet.alpha[rows, cols], sheet.shade[rows, cols] = 1.0, shade


def draw():
    sheet, first = strands.Sheet(), 0
    for k, (name, (wide, long_)) in enumerate(SIZE.items()):
        rng = np.random.default_rng(100 + k)
        kind, _, dense = name.rstrip("0123456789").partition("_")
        wide, long_ = wide * 1000, long_ * 1000
        if kind == "curl":
            lock = curled(rng, name, dense, wide, long_)
        elif kind == "ringlet":
            lock = curled(rng, name, dense, wide, long_, 220, 3, (25.0, 27.0), (3.8, 5.4), (24, 38), 16)
        elif kind == "ring":
            lock = curled(rng, name, dense, wide, long_, 170, dict(half=4, thin=2)[dense], (11.0, 13.0), (1.7, 2.5), (12, 22), 10)
        elif kind == "frizz":
            lock = frizzed(rng, name, dense, wide, long_)
        elif kind == "braid":
            lock = plaited(name, wide, long_)
        elif kind == "rope":
            solid(sheet, name, 0.34)
            lock = matted(rng, name, wide, long_)
        elif kind == "beard":
            lock = bearded(rng, name, dense, wide, long_)
        elif kind == "skin":
            lock = on_skin(rng, name, wide, long_)
        elif kind == "dots":
            lock = dotted(rng, name, wide, long_)
        elif kind == "stub":
            lock = stubs(rng, name, wide, long_)
        elif kind == "felt":
            solid(sheet, name, 0.42)
            lock, t = Lock(name, wide, long_), np.linspace(0, 1, 16)
            for _ in range(330):
                lock.add(rng.uniform(-0.5, 0.5) * wide + smooth(rng, t, 3)[0] * 0.9, t * long_, np.full(16, rng.uniform(-1, 1)), rng.uniform(1.8, 2.6), 0.66 + rng.normal(0, 0.08))
        else:
            lock = straight(rng, name, dense, wide, long_, swing=dict(long=1.0, mid=0.85, short=0.60)[kind])
        first += lock.draw(sheet, first)
    return sheet.finished()


if __name__ == "__main__":
    from PIL import Image
    im = draw()
    os.makedirs(sys.argv[1], exist_ok=True)
    Image.fromarray((im * 255 + 0.5).astype(np.uint8)).save(os.path.join(sys.argv[1], "locks.png"))
    cover = {n: round(float((im[int((1 - a[3]) * H):int((1 - a[1]) * H), int(a[0] * W):int(a[2] * W), 3] > 0.45).mean()), 2) for n, a in AREAS.items()}
    print("LOCKS", cover)
