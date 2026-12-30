"""The marks a house has gathered (Core HouseTraces places them): one sheet of colour + coverage, one of normals, one of
gloss, and the table of where each mark lies on it.

Every mark has a cause, and is drawn as that cause leaves it: a trolley's rubber bumper wipes black streaks along a wall, a
door slams and the plaster cracks from the opening's corner, water comes through a ceiling in rings (each time it dries it
leaves a darker rim) and runs down the wall under it. All on one sheet, so that a house's marks are one material.

  python Tools/Art/generate_traces.py [out folder]   ->  Art/Textures/Traces/traces.png, traces_n.png (half its size), traces_m.png (a quarter)
                                                        Scripts/Core/Level/Architecture/TraceAtlas.cs (written, not edited by hand)
  python Tools/Art/generate_traces.py [out] --preview sheet.png     the marks over a painted wall, lit from the side

Deterministic (fixed seeds).
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as ndi

WIDE, HIGH = 4096, 8192                                       # (the thin marks have twice the pixels a metre of the stains: 1100-1300)


# ---------------------------------------------------------------- helpers

def rnd(seed):
    return np.random.default_rng(seed)


def noise(seed, h, w, scale, octaves=4, gain=0.55, stretch=(1.0, 1.0)):
    """Fractal noise, mean 0, about -1..1; scale = pixels of the biggest lumps; stretch = longer along y, x."""
    r = rnd(seed)
    out = np.zeros((h, w), np.float32)
    fy, fx = np.fft.fftfreq(h)[:, None], np.fft.fftfreq(w)[None, :]
    amp = 1.0
    for o in range(octaves):
        s = max(1.0, scale / 2 ** o)
        spec = np.fft.fft2(r.standard_normal((h, w))) * np.exp(-((fx * s * stretch[1]) ** 2 + (fy * s * stretch[0]) ** 2) * 4.0)
        layer = np.real(np.fft.ifft2(spec))
        out += (layer / (layer.std() + 1e-9)).astype(np.float32) * amp
        amp *= gain
    return out / (out.std() + 1e-9) / 2.0


def sm(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def grid(h, w):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    return y, x


def fade(h, w, px):
    """1 inside, to 0 over px at every edge: no mark ends in a straight cut."""
    y, x = grid(h, w)
    d = np.minimum(np.minimum(x, w - 1 - x), np.minimum(y, h - 1 - y))
    return sm(0, px, d)


def lines(h, w, paths, blur=0.0):
    """Polylines [(points, width_px, strength)] drawn at 3x and brought down: a 0..1 coverage."""
    k = 3
    im = Image.new("L", (w * k, h * k), 0)
    acc = np.zeros((h, w), np.float32)
    for pts, width, strength in paths:
        im.paste(0, (0, 0, w * k, h * k))
        d = ImageDraw.Draw(im)
        pts = [(float(x) * k, float(y) * k) for x, y in pts]
        for i in range(len(pts) - 1):
            t = i / max(1, len(pts) - 2)
            wd = width(t) if callable(width) else width
            ww = max(1, wd * k)
            d.line([pts[i], pts[i + 1]], fill=255, width=int(round(ww)))
            if ww > 3:
                x, y = pts[i + 1]
                d.ellipse([x - ww / 2, y - ww / 2, x + ww / 2, y + ww / 2], fill=255)
        a = np.asarray(im.resize((w, h), Image.BOX), np.float32) / 255 * strength
        acc = np.maximum(acc, a)
    return ndi.gaussian_filter(acc, blur) if blur else acc


def rub(s, d, length, width, seed, press=0.0, hollow=0.0):
    """Rubber dragged over paint or a floor, 0..1: s = pixels along the stroke, d = across it. Fine threads that run the
    stroke's way, let go and catch again, on the tops of the surface's grain only; its sides are sharp. press = how hard
    (0 dry .. 1 solid), hollow = darker at its two sides (a castor's tread)."""
    h, w = d.shape
    long = max(8, int(length) + 1)
    u = d / width
    near = (np.abs(u) < 1.6) & (s > -2) & (s < length + 2)
    out = np.zeros((h, w), np.float32)
    if not near.any():
        return out
    across = max(8, int(width * 2))
    at = np.stack([np.clip((u[near] + 1) / 2, 0, 1) * (across - 1), np.clip(s[near], 0, long - 1)])
    read = lambda a: ndi.map_coordinates(a, at, order=1, mode="nearest")
    threads = read(noise(seed, across, long, 5, 2, stretch=(0.5, 26)))
    holds = read(noise(seed + 1, 1, long, 150, 4).repeat(across, 0))
    grain = noise(seed + 2, h, w, 5, 3)[near]
    a = np.abs(u[near]) + 0.12 * read(noise(seed + 3, across, long, 26, 3))
    t = s[near] / length
    ragged = s[near] + 9 * threads                             # (it bites thread by thread)
    ends = sm(2, 7, ragged) * (1 - sm(0.55, 1.0, t) * 0.75) * (1 - sm(length - 9, length - 3, ragged))
    p = press + holds * 0.7 + threads * 0.55 + hollow * (np.clip(a, 0, 1) ** 3 - 0.35)
    dark = sm(-0.25, 0.3, p + grain * 0.75) * (1 - sm(0.88, 1.0, a))
    dust = sm(-0.5, 0.9, p + grain) * (1 - sm(0.7, 1.55, np.abs(u[near]))) * 0.28
    out[near] = np.maximum(dark, dust) * ends
    return out


class Mark:
    """What a mark is made of: colour, coverage, height (pixels, up is out of the wall) and gloss."""

    def __init__(self, h, w):
        self.h, self.w = h, w
        self.rgb = np.zeros((h, w, 3), np.float32)
        self.a = np.zeros((h, w), np.float32)
        self.z = np.zeros((h, w), np.float32)
        self.g = np.full((h, w), 0.35, np.float32)

    def over(self, rgb, a, gloss=None):
        rgb = np.asarray(rgb, np.float32)
        if rgb.ndim == 1:
            rgb = np.broadcast_to(rgb, (self.h, self.w, 3))
        a = np.clip(a, 0, 1)
        out = a + self.a * (1 - a)
        k = np.where(out > 1e-5, a / np.maximum(out, 1e-5), 0)
        self.rgb = self.rgb * (1 - k[..., None]) + rgb * k[..., None]
        if gloss is not None:
            self.g = self.g * (1 - k) + np.asarray(gloss, np.float32) * k
        self.a = out
        return self


def c(hexa):
    return np.array([int(hexa[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)


# ---------------------------------------------------------------- walls

def scuff(seed, h, w):
    """What trolleys and bed bumpers leave along a wall: level rubber streaks, each of fine threads, broken where the wall
    dips; a few pale lines where paint went with the rubber."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    cov = np.zeros((h, w), np.float32)
    for i in range(int(r.integers(2, 5))):
        y0, slope = r.uniform(0.2, 0.8) * h, r.normal(0, 0.018)
        u0, length = r.uniform(0.02, 0.45) * w, r.uniform(0.3, 0.9) * w
        length = min(length, w * 0.97 - u0)
        bow, band = r.normal(0, 0.03) * h, r.uniform(0.02, 0.075) * h
        mid = y0 + slope * (x - u0) + bow * np.sin(np.clip((x - u0) / length, 0, 1) * 3.0)
        for k in range(int(3 + band / 6)):
            off, wide = r.uniform(-1, 1) * band, r.uniform(0.009, 0.026) * h
            a, b = sorted(r.uniform(0, 1, 2))
            b = max(b, a + 0.35)
            cov = np.maximum(cov, rub(x - u0 - a * 0.5 * length, y - mid - off, length * min(1.0, b - a * 0.5), wide, seed * 31 + i * 7 + k, r.uniform(0.0, 0.6)) * r.uniform(0.75, 1.0))
    m.over(c("26262a"), cov * 0.86, 0.45)
    lost = []
    for _ in range(int(r.integers(1, 4))):
        y0, u0, n = r.uniform(0.25, 0.75) * h, r.uniform(0.1, 0.6) * w, r.uniform(0.06, 0.25) * w
        pts = [(u0 + n * t, y0 + r.normal(0, 0.8) + 6 * t) for t in np.linspace(0, 1, 14)]
        lost.append((pts, lambda t, q=r.uniform(2.4, 6.0): q * (1 - 0.7 * t), 1.0))
    gouge = lines(h, w, lost) * sm(-0.6, 0.2, noise(seed + 9, h, w, 9, 3))
    m.over(c("d9d5cb"), gouge * 0.9, 0.15)
    m.z -= ndi.gaussian_filter(gouge, 1.2) * 4.0
    m.a *= fade(h, w, 10)
    return m


def heel(seed, h, w):
    """Shoes and mop heads at a wall's foot: short curved black ticks."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    cov = np.zeros((h, w), np.float32)
    for i in range(int(r.integers(12, 19))):
        x0, y0 = r.uniform(0.06, 0.88) * w, r.uniform(0.2, 0.85) * h
        a, n, bend = r.normal(0, 0.5), r.uniform(45, 130), r.normal(0, 0.5)
        dx, dy = x - x0, y - y0
        s, d = dx * np.cos(a) + dy * np.sin(a), -dx * np.sin(a) + dy * np.cos(a)
        cov = np.maximum(cov, rub(s, d - bend * s * s / (2 * n), n, r.uniform(3.0, 7.5), seed * 31 + i, r.uniform(0.3, 0.9)) * r.uniform(0.65, 1.0))
    m.over(c("2b2826"), cov * 0.86, 0.45)
    m.a *= fade(h, w, 8)
    return m


def grime(seed, h, w):
    """Years of hands round a switch: a soft greasy halo, finger dabs in it, none where the plate is wiped with the wall."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    dx, dy = (x / w - 0.5) / 0.30, (y / h - 0.55) / 0.33
    d = np.hypot(dx, dy) + noise(seed, h, w, 70, 4) * 0.22
    cov = np.exp(-d ** 2 * 1.3) * 0.36
    for _ in range(int(r.integers(10, 18))):
        a, q = r.uniform(0, 6.28), abs(r.normal(0, 0.55))
        cx, cy = w * (0.5 + 0.3 * q * np.cos(a)), h * (0.52 + 0.33 * q * np.sin(a))
        rx, ry, t = r.uniform(7, 12), r.uniform(11, 20), r.normal(0, 0.6)
        u, v = (x - cx) * np.cos(t) + (y - cy) * np.sin(t), -(x - cx) * np.sin(t) + (y - cy) * np.cos(t)
        cov = np.maximum(cov, cov + np.exp(-((u / rx) ** 2 + (v / ry) ** 2) ** 2) * r.uniform(0.03, 0.13))
    cov *= 0.85 + 0.3 * noise(seed + 3, h, w, 10, 3)
    m.over(c("5b4c3a"), cov, 0.6)
    m.a *= fade(h, w, 30)
    return m


def hand(seed, h, w):
    """A dirty hand dragged down a wall: palm, four fingers and a thumb, then the drag."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    s = h / 460.0
    cx, cy = w * 0.5, h * 0.34
    f = np.full((h, w), 1e9, np.float32)

    def cap(ax, ay, bx, by, rad):
        ax, ay, bx, by, rad = cx + ax * s, cy + ay * s, cx + bx * s, cy + by * s, rad * s
        px, py, dx, dy = x - ax, y - ay, bx - ax, by - ay
        t = np.clip((px * dx + py * dy) / (dx * dx + dy * dy + 1e-6), 0, 1)
        return np.hypot(px - t * dx, py - t * dy) - rad

    ends = []
    for i, (fx, fy, tx, ty) in enumerate([(-34, 0, -58, -92), (-12, -8, -20, -116), (12, -6, 18, -110), (34, 4, 52, -80)]):
        k = r.normal(0, 4)
        f = np.minimum(f, cap(fx + (tx - fx) * 0.3, fy + (ty - fy) * 0.3, tx + k, ty, 10.5))
        ends.append((cx + (tx + k) * s, cy + ty * s))
    f = np.minimum(f, cap(-48, 44, -88, 4, 12))
    palm = cap(-22, 38, 24, 34, 30)
    f = np.minimum(f, palm)
    print_ = sm(3 * s, -4 * s, f) * sm(-1.0, 0.3, noise(seed + 1, h, w, 12, 4) + 0.35) * (1 - 0.6 * np.exp(-(((x - cx) / (20 * s)) ** 2 + ((y - cy - 40 * s) / (13 * s)) ** 2)))
    drag = np.zeros_like(print_)
    n = int(170 * s)
    acc = print_.copy()
    for k in range(1, n):
        sh = np.roll(print_, (k, int(k * 0.12)), (0, 1))
        sh[:k] = 0
        acc = np.maximum(acc, sh * (1 - k / n) ** 1.3 * 0.55)
    streak = 0.55 + 0.5 * noise(seed + 2, h, w, 9, 3, stretch=(12, 1))
    drag = np.clip(acc * np.clip(streak, 0.1, 1), 0, 1)
    m.over(c("3a2c22"), np.maximum(print_ * 0.8, drag * 0.62), 0.4)
    m.a *= fade(h, w, 12)
    return m


def tide(field, level, rim):
    """A dried pool in a field of heights: the rim is dark and sharp outside, soft inside."""
    d = field - level
    return sm(0, rim * 0.18, d) * np.exp(-np.clip(d, 0, None) / rim)


def leak(seed, h, w):
    """Water down a wall from the ceiling: a wet top edge, runs of different length, each with a brown edge, dried drips."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    tops = noise(seed, 1, w, 60, 4)[0]
    stain = np.zeros((h, w), np.float32)
    rims = np.zeros((h, w), np.float32)
    env = np.exp(-(((x / w) - 0.5) / 0.27) ** 4)
    head = sm(0.0, 0.05, 0.11 + 0.05 * tops[None, :] - y / h) * env
    stain = np.maximum(stain, head * 0.45)
    for _ in range(int(r.integers(9, 15))):
        x0, n, ww = w * np.clip(r.normal(0.5, 0.15), 0.12, 0.88), h * r.uniform(0.18, 0.95) ** 1.2, r.uniform(3, 17)
        wander = np.cumsum(rnd(int(r.integers(1 << 30))).normal(0, 0.12, h))
        wander = ndi.gaussian_filter1d(wander, 14) * 1.4
        d = np.abs(x - (x0 + wander[:, None])) / (ww * (1.15 - 0.4 * np.clip(y / n, 0, 1)))
        along = sm(n * 1.0, n * 0.72, y)
        body = (1 - sm(0.75, 1.05, d)) * along
        k = r.uniform(0.35, 1.0)
        stain = np.maximum(stain, body * 0.36 * k)
        rims = np.maximum(rims, np.exp(-((d - 0.95) / 0.16) ** 2) * along * 0.7 * k)
        tip = np.hypot((x - (x0 + wander[int(min(h - 1, n * 0.9))])) / (ww * 0.7), (y - n * 0.9) / (ww * 2.4))
        rims = np.maximum(rims, np.exp(-tip ** 2 * 1.6) * 0.4 * k)      # (what it carried settles where the run dried)
    mott = np.clip(0.8 + 0.5 * noise(seed + 4, h, w, 30, 4, stretch=(3, 1)), 0.15, 1.3)
    m.over(c("8a6f47"), stain * mott, 0.3)
    m.over(c("56401f"), rims * mott * 0.75, 0.3)
    # what the water brought: a rusty bloom under the ceiling
    bloom = sm(0.12, 1.0, noise(seed + 6, h, w, 40, 5) * 0.8 + 0.4) * np.exp(-y / h * 9) * env
    m.over(c("4b3a22"), bloom * 0.5, 0.2)
    m.a *= np.minimum(1, sm(0, 26, x) * sm(0, 26, w - 1 - x)) * sm(0, 26, h - 1 - y)
    return m


def crack_paths(r, x0, y0, angle, length, width, kink=0.42, branch=0.045, step=7.0, depth=0):
    """A crack's walk: short straight runs that turn sharply, thinning to nothing, with branches off its bends."""
    out, pts, a = [], [(x0, y0)], angle
    n = max(3, int(length / step))
    x, y = x0, y0
    for i in range(n):
        if r.random() < 0.38:
            a = angle + r.normal(0, kink)
        x, y = x + np.cos(a) * step, y + np.sin(a) * step
        pts.append((x, y))
        if depth < 2 and r.random() < branch and i > 2:
            out += crack_paths(r, x, y, a + r.choice([-1, 1]) * r.uniform(0.5, 1.2), length * (1 - i / n) * r.uniform(0.15, 0.4), width * (1 - i / n) * 0.65, kink, branch, step, depth + 1)
    out.append((pts, lambda t, q=width: q * (1 - 0.85 * t) + 0.35, 1.0))
    return out


def crack_mark(seed, h, w, paths, chips=3):
    """The crack itself: a dark slit, one lip a hair proud, hairlines pale at the edge, flakes gone at its bends."""
    m = Mark(h, w)
    r = rnd(seed + 77)
    slit = lines(h, w, paths, 0.35)
    slit *= sm(-1.5, -0.4, noise(seed + 2, h, w, 40, 2))
    halo = np.clip(ndi.gaussian_filter(slit, 3.2) * 1.3, 0, 1)
    m.over(c("6d6254"), halo * 0.22, 0.25)
    main = max(paths, key=lambda p: len(p[0]))[0]
    flake = np.zeros((h, w), np.float32)
    n = noise(seed + 5, h, w, 26, 4)
    y, x = grid(h, w)
    for _ in range(chips):
        px, py = main[int(r.integers(2, max(3, int(len(main) * 0.7))))]
        rad = r.uniform(7, 24)
        flake = np.maximum(flake, sm(0.06, -0.06, np.hypot((x - px) / rad, (y - py) / (rad * r.uniform(0.6, 1.3))) - 0.7 + n * 0.6))
    plaster(m, flake, seed)
    m.over(c("1d1916"), np.clip(slit * 1.15, 0, 1), 0.05)
    m.z -= slit * 2.6
    m.z += np.roll(halo, (-2, 2), (0, 1)) * 0.8
    m.a *= fade(h, w, 1)
    return m


def plaster(m, mask, seed):
    """Paint gone down to the plaster: pale chalk with sand in it, a curled lip of paint round it that throws a shade."""
    h, w = m.h, m.w
    grain = noise(seed + 11, h, w, 4, 2)
    cloud = noise(seed + 12, h, w, 60, 4)
    inner = np.clip(mask, 0, 1)
    shade = np.clip(ndi.gaussian_filter(np.roll(inner, (3, 0), (0, 1)), 1.6) - inner, 0, 1)
    under = np.clip(inner - np.roll(inner, (3, 1), (0, 1)), 0, 1)                       # (the lip's shade falls into the hole from above)
    tone = c("b9ae9c")[None, None, :] * (1 + 0.05 * grain + 0.09 * cloud)[..., None]
    m.over(np.clip(tone, 0, 1), inner, 0.12)
    m.over(c("4a4238"), ndi.gaussian_filter(under, 0.8) * 0.75 * (inner > 0.05), 0.1)
    rim = np.clip(ndi.gaussian_filter(inner, 1.4) * (1 - inner) * 4, 0, 1)
    m.over(c("efece4"), rim * 0.55, 0.3)
    m.z += -ndi.gaussian_filter(inner, 0.7) * 2.6 + ndi.gaussian_filter(rim, 1.0) * 1.2 + grain * inner * 0.25
    return shade


def crack_corner(seed, h, w):
    """From an opening's corner (the picture's lower left) up and out: where a wall over a door always goes."""
    r = rnd(seed)
    paths = crack_paths(r, 2, h - 3, -np.pi / 4 + r.normal(0, 0.18), np.hypot(h, w) * r.uniform(0.62, 0.86), r.uniform(2.6, 4.2))
    if r.random() < 0.35:
        paths += crack_paths(r, 2, h - 3, -np.pi / 4 + r.choice([-1, 1]) * r.uniform(0.35, 0.6), h * r.uniform(0.3, 0.5), 2.0)
    return crack_mark(seed, h, w, paths, int(r.integers(2, 5)))


def crack_run(seed, h, w):
    """A settling crack down a wall."""
    r = rnd(seed)
    paths = crack_paths(r, w * r.uniform(0.4, 0.6), 2, np.pi / 2, h * r.uniform(0.75, 0.95), r.uniform(2.4, 3.8), 0.36, 0.035)
    return crack_mark(seed, h, w, paths, int(r.integers(2, 5)))


def chip(seed, h, w):
    """Paint knocked off by a corner of something: one jagged island, crumbs of it round, a dark graze."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    n = noise(seed, h, w, 46, 5, 0.62)
    f = np.full((h, w), 9.0, np.float32)
    for i in range(int(r.integers(1, 4))):
        cx, cy = w * (0.5 + r.normal(0, 0.10)), h * (0.5 + r.normal(0, 0.10))
        rx, ry = w * r.uniform(0.09, 0.24), h * r.uniform(0.09, 0.26)
        f = np.minimum(f, np.hypot((x - cx) / rx, (y - cy) / ry) - 1)
    mask = sm(0.03, -0.03, f + n * 0.55)
    crumbs = sm(0.03, -0.03, 0.62 - noise(seed + 4, h, w, 16, 3) * 0.62 + np.clip(f, 0, 9) * 0.55)
    mask = np.maximum(mask, crumbs) * (fade(h, w, 20) > 0.5)
    plaster(m, mask, seed)
    p = []
    for _ in range(3):
        x0, y0 = r.uniform(0.1, 0.5) * w, h * r.uniform(0.3, 0.7)
        p.append(([(x0 + t * w * 0.35, y0 + t * r.normal(0, 14)) for t in np.linspace(0, 1, 8)], lambda t: 2.4 * (1 - t) + 0.4, 0.8))
    m.over(c("35312d"), lines(h, w, p, 0.5) * 0.6, 0.35)
    m.a *= fade(h, w, 12)
    return m


def damp(seed, h, w):
    """Damp climbing from the floor (the picture's foot): blistered paint, salt, a tide line on top, a few flakes gone."""
    m = Mark(h, w)
    y, x = grid(h, w)
    n = noise(seed, h, w, 130, 5, 0.6)
    line = 0.52 + 0.13 * noise(seed + 1, 1, w, 150, 4)[0][None, :]
    env = np.exp(-(((x / w) - 0.5) / 0.38) ** 6)
    up = 1 - y / h
    d = line * env - up                                         # > 0: inside the damp
    m.over(c("7c725c"), sm(0, 0.10, d) * np.clip(0.30 + 0.22 * n, 0, 1), 0.2)
    m.over(c("5d4b2e"), tide(d, 0.0, 0.03) * 0.6, 0.2)
    m.over(c("5d4b2e"), tide(d + n * 0.03, 0.13, 0.02) * 0.28, 0.2)
    salt = sm(0.25, 0.9, noise(seed + 3, h, w, 22, 4)) * sm(0, 0.05, d) * sm(0.32, 0.08, d)
    m.over(c("e4e0d4"), salt * 0.55, 0.08)
    blister = sm(0.0, 0.8, noise(seed + 5, h, w, 26, 3)) * sm(0.03, 0.12, d)
    m.z += blister * 3.0
    flakes = sm(0.62, 0.68, noise(seed + 6, h, w, 44, 5, 0.6) * 0.8 + sm(0.05, 0.35, d) * 0.45) * sm(0.02, 0.06, d)
    plaster(m, flakes, seed)
    m.a *= sm(0, 40, x) * sm(0, 40, w - 1 - x)
    return m


def ghost(seed, h, w):
    """Where a notice hung for years: a cleaner rectangle, a dirty line round it, tape left at its corners."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    mx, my = w * 0.13, h * 0.12
    d = np.minimum(np.minimum(x - mx, w - mx - x), np.minimum(y - my, h - my - y)) + noise(seed, h, w, 60, 2) * 0.8
    m.over(c("f1efe8"), sm(-1.5, 1.5, d) * (0.30 + 0.05 * noise(seed + 1, h, w, 80, 3)), 0.4)
    m.over(c("6a5f4d"), np.exp(-(np.clip(-d, 0, None) / 9)) * (d < 0) * 0.30, 0.3)
    for i, (sx, sy) in enumerate([(0, 0), (1, 0), (0, 1), (1, 1)]):
        if r.random() < 0.28:
            continue
        cx, cy, a = mx if sx == 0 else w - mx, my if sy == 0 else h - my, (0.78 if sx == sy else -0.78) + r.normal(0, 0.12)
        u, v = (x - cx) * np.cos(a) - (y - cy) * np.sin(a), (x - cx) * np.sin(a) + (y - cy) * np.cos(a)
        long, wide = r.uniform(15, 26), 9.5
        torn = noise(seed + 20 + i, h, w, 5, 2) * 1.6
        t = sm(1, -1, np.maximum(np.abs(u) - wide, np.abs(v) - long + torn))
        m.over(c("c7b27c") * r.uniform(0.85, 1.05), t * 0.72, 0.65)
        m.z += ndi.gaussian_filter(t, 0.8) * 0.9
    return m


def tally(seed, h, w):
    """Somebody counted the days: strokes scratched into the paint in fives."""
    m = Mark(h, w)
    r = rnd(seed)
    p = []
    for row in range(3):
        x0, y0 = w * 0.07 + r.normal(0, 5), h * (0.08 + row * 0.31)
        for g in range(6 if row < 2 else 3):
            gx = x0 + g * w * 0.148 + r.normal(0, 3)
            for i in range(4 if not (row == 2 and g == 2) else 2):
                sx = gx + i * w * 0.024 + r.normal(0, 1.2)
                p.append(([(sx + r.normal(0, 1.5) + t * r.normal(0, 3), y0 + t * h * 0.21 + r.normal(0, 1)) for t in np.linspace(0, 1, 7)], lambda t, q=r.uniform(1.8, 2.8): q * (1 - 0.4 * t), r.uniform(0.75, 1)))
            if not (row == 2 and g == 2):
                p.append(([(gx - w * 0.014 + t * w * 0.105, y0 + h * 0.17 - t * h * 0.13 + r.normal(0, 1)) for t in np.linspace(0, 1, 9)], lambda t: 2.3, 0.95))
    cut = lines(h, w, p, 0.4)
    m.over(c("6f675b"), np.clip(ndi.gaussian_filter(cut, 1.6) * 0.5, 0, 1), 0.2)
    m.over(c("cfc8ba"), cut * 0.92, 0.12)
    m.z -= cut * 2.0
    return m


def drawing(seed, h, w):
    """A child's crayon picture on a sheet taped to the wall: a house, a sun, people holding hands, grass."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    mx, my = 16, 16
    d = np.minimum(np.minimum(x - mx, w - mx - x), np.minimum(y - my, h - my - y))
    sheet = sm(-0.8, 0.8, d)
    m.over(c("241f1a"), np.clip(np.roll(ndi.gaussian_filter(sheet, 3), (3, 0), (0, 1)) - sheet, 0, 1) * 0.45, 0.2)
    m.over(c("e6e1d2") * 0.96, sheet, 0.2)
    wax = noise(seed + 1, h, w, 3, 2)
    W, H = w - 2 * mx, h - 2 * my

    def P(u, v):
        return mx + u * W, my + v * H

    def draw(col, strokes, width=4.0):
        p = [([P(u + r.normal(0, 0.003), v + r.normal(0, 0.004)) for u, v in s], width, 1.0) for s in strokes]
        m.over(c(col), lines(h, w, p, 0.4) * sm(-0.95, 0.15, wax) * 0.9 * sheet, 0.35)

    def scribble(col, u0, u1, v0, v1, n=16, width=4.5):
        s = []
        for i in range(n):
            t = i / (n - 1)
            s.append((u0 + (u1 - u0) * t + r.normal(0, 0.006), v0 if i % 2 else v1))
        draw(col, [s], width)

    scribble("4f8a3a", 0.03, 0.97, 0.86, 0.95, 60)
    if seed % 2:
        u = 0.58
        draw("a8432f", [[(u, 0.86), (u, 0.5), (u + 0.26, 0.5), (u + 0.26, 0.86), (u, 0.86)]], 5)
        draw("7a4a2a", [[(u - 0.03, 0.5), (u + 0.13, 0.28), (u + 0.29, 0.5), (u - 0.03, 0.5)]], 5)
        scribble("b4614a", u + 0.01, u + 0.25, 0.52, 0.84, 18)
        draw("2f5f9a", [[(u + 0.05, 0.58), (u + 0.11, 0.58), (u + 0.11, 0.68), (u + 0.05, 0.68), (u + 0.05, 0.58)]], 4)
        people = [(0.12, 0.30, "3a5fa0"), (0.25, 0.26, "b03a5a"), (0.37, 0.17, "d08a2a")]
    else:
        people = [(0.2, 0.30, "2f7f7a"), (0.36, 0.17, "b03a5a"), (0.5, 0.17, "d08a2a"), (0.64, 0.28, "4a4a9a")]
        for i in range(5):
            u = 0.76 + i * 0.045
            draw("4f8a3a", [[(u, 0.88), (u, 0.74 + 0.03 * (i % 2))]], 3)
            draw(["c0392b", "8e44ad", "d4a017"][i % 3], [[(u + 0.016 * np.cos(q), 0.72 + 0.03 * (i % 2) + 0.024 * np.sin(q)) for q in np.linspace(0, 6.5, 12)]], 4)
    for u, tall, col in people:
        top, foot = 0.87 - tall * 1.7, 0.87
        head = 0.045
        draw("3a332c", [[(u + 0.03 * np.cos(q), top + head * np.sin(q)) for q in np.linspace(0, 6.4, 14)]], 3)
        hip = top + (foot - top) * 0.62
        draw(col, [[(u, top + head), (u, hip)], [(u, hip), (u - 0.028, foot)], [(u, hip), (u + 0.028, foot)]], 4.5)
        arm = top + (foot - top) * 0.36
        draw(col, [[(u - 0.065, arm + 0.05), (u, arm), (u + 0.065, arm + 0.05)]], 4)
    sx = 0.12 if seed % 2 else 0.86
    draw("e0a81e", [[(sx + 0.045 * np.cos(q), 0.14 + 0.065 * np.sin(q)) for q in np.linspace(0, 6.4, 16)]], 5)
    draw("e0a81e", [[(sx + 0.06 * np.cos(q), 0.14 + 0.085 * np.sin(q)), (sx + 0.09 * np.cos(q), 0.14 + 0.13 * np.sin(q))] for q in np.linspace(0, 5.6, 8)], 4)
    fold = np.exp(-(((x - w * 0.5) + noise(seed + 8, h, w, 80, 2) * 1.5) / 1.6) ** 2)
    m.over(c("8d8674"), fold * 0.25 * sheet, 0.2)
    m.z += sheet * 1.0 - fold * sheet * 0.8 + noise(seed + 7, h, w, 90, 3) * 1.2 * sheet
    for i, (cx, cy) in enumerate([(mx + 8, my + 3), (w - mx - 8, my + 3)]):
        t = sm(1, -1, np.maximum(np.abs(x - cx) - 20, np.abs((y - cy) + (x - cx) * (0.18 - 0.36 * i)) - 8))
        m.over(c("d3c48e"), t * 0.6, 0.7)
    return m


# ---------------------------------------------------------------- ceiling

def ring(seed, h, w):
    """A leak from above seen on a ceiling: brown rings one in another, the last the darkest."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    n = noise(seed, h, w, 120, 5, 0.5)
    f = 1.0 - np.hypot((x / w - 0.5) / 0.37, (y / h - 0.5) / 0.36) + n * 0.2
    m.over(c("a98d5c"), sm(0, 0.12, f) * np.clip(0.30 + 0.12 * n, 0, 1), 0.2)
    lv = 0.0
    for i in range(int(r.integers(3, 6))):
        g = f + noise(seed + 10 + i, h, w, 60, 4) * 0.05
        m.over(c("6b4d22"), tide(g, lv, 0.045) * (0.75 if i == 0 else r.uniform(0.2, 0.55)), 0.2)
        lv += r.uniform(0.10, 0.24)
    m.over(c("5d4526"), sm(0.45, 1.0, f) * 0.22, 0.2)
    m.z += sm(0.3, 1.0, f) * 1.5
    m.a *= fade(h, w, 10)
    return m


# ---------------------------------------------------------------- floors

def wheels(seed, h, w):
    """A trolley's castors: two pairs of rubber lines side by side, darker at the tread's two sides and where it stopped or turned."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    cov = np.zeros((h, w), np.float32)
    for i, side in enumerate((0.2, 0.8)):
        for k in (-1, 1):
            y0 = h * side + k * h * 0.034 + r.normal(0, 5)
            wob = np.interp(np.arange(w), np.linspace(0, w - 1, 60), ndi.gaussian_filter1d(np.cumsum(r.normal(0, 1.8, 60)), 6))
            u0, u1 = r.uniform(0.02, 0.25) * w, r.uniform(0.6, 0.98) * w
            cov = np.maximum(cov, rub(x - u0, y - y0 - wob[None, :], u1 - u0, r.uniform(7.0, 12.0), seed * 31 + i * 2 + (k > 0), r.uniform(0.0, 0.5), 0.8) * r.uniform(0.75, 1.0))
    m.over(c("2a2725"), cov * 0.8, 0.45)
    m.a *= fade(h, w, 20)
    return m


def turn(seed, h, w):
    """The same where a bed is swung through a doorway: arcs."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    cov = np.zeros((h, w), np.float32)
    for i in range(int(r.integers(6, 10))):
        rad, a0, span = h * r.uniform(0.45, 0.93), r.uniform(0.05, 0.5), r.uniform(0.5, 1.0)
        ox, oy = w * 0.02 + r.normal(0, 28), h * 0.98 + r.normal(0, 28)
        s = (np.arctan2(oy - y, x - ox) - a0) * rad
        cov = np.maximum(cov, rub(s, np.hypot(x - ox, y - oy) - rad, span * rad, r.uniform(5.5, 13.0), seed * 31 + i, r.uniform(-0.05, 0.5), 0.6) * r.uniform(0.7, 1.0))
    m.over(c("292624"), cov * 0.82, 0.45)
    m.a *= fade(h, w, 24)
    return m


def puddle(seed, h, w):
    """What a puddle leaves when it dries: a thin film, a line of dirt at every shore it had."""
    m = Mark(h, w)
    y, x = grid(h, w)
    n = noise(seed, h, w, 150, 5, 0.5)
    f = 1.0 - np.hypot((x / w - 0.5) / 0.36, (y / h - 0.5) / 0.34) + n * 0.34
    m.over(c("7d7058"), sm(0, 0.10, f) * np.clip(0.22 + 0.12 * noise(seed + 1, h, w, 40, 4), 0, 1), 0.3)
    m.over(c("43382a"), tide(f, 0.0, 0.05) * 0.62, 0.3)
    m.over(c("43382a"), tide(f + noise(seed + 2, h, w, 50, 3) * 0.04, 0.22, 0.035) * 0.35, 0.3)
    m.over(c("4a4030"), tide(f + noise(seed + 3, h, w, 50, 3) * 0.05, 0.45, 0.03) * 0.25, 0.3)
    m.a *= fade(h, w, 12)
    return m


def drips(seed, h, w):
    """Something carried and spilled: a line of dried drops, each with its rim."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    brown = seed % 2 == 0
    for i in range(int(r.integers(14, 24))):
        cx, cy = w * r.uniform(0.04, 0.96), h * np.clip(r.normal(0.5, 0.16), 0.12, 0.88)
        rad = r.choice([r.uniform(2, 5), r.uniform(5, 13)])
        d = np.hypot((x - cx) / (rad * r.uniform(1.0, 1.5)), (y - cy) / rad) + noise(seed + i, h, w, 9, 2) * 0.08
        k = r.uniform(0.5, 1)
        m.over(c("6b3f22" if brown else "5a4a36"), (1 - sm(0.85, 1.05, d)) * 0.42 * k, 0.5)
        m.over(c("3a2013" if brown else "33291c"), np.exp(-((d - 0.92) / 0.13) ** 2) * 0.6 * k, 0.5)
    return m


def dust(seed, h, w):
    """Dust drifted against a wall (the picture's top): grey felt, fibres, grit."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    n = noise(seed, h, w, 50, 5)
    d = np.exp(-(y / h) * 4.2 + n * 0.55)
    m.over(c("8b857a"), np.clip(d, 0, 1) * 0.42, 0.08)
    p = []
    for _ in range(60):
        x0, y0, a = r.uniform(0, w), h * r.exponential(0.16), r.uniform(0, 3.14)
        n_, b = r.uniform(8, 34), r.normal(0, 1.2)
        p.append(([(x0 + np.cos(a + b * t) * n_ * t, y0 + np.sin(a + b * t) * n_ * t) for t in np.linspace(0, 1, 7)], 0.9, r.uniform(0.3, 0.8)))
    m.over(c("b6b0a3"), lines(h, w, p) * 0.6, 0.1)
    grit = sm(0.93, 1.0, ndi.gaussian_filter(rnd(seed + 3).random((h, w)), 0.9) * 0 + rnd(seed + 4).random((h, w)) + d * 0.004)
    m.over(c("4a443b"), ndi.gaussian_filter((rnd(seed + 5).random((h, w)) > 0.9965).astype(np.float32), 0.8) * 3.0 * np.clip(d * 1.5, 0, 1), 0.1)
    m.a *= sm(0, 60, x) * sm(0, 60, w - 1 - x) * sm(0, 20, h - 1 - y)
    return m


def footprints(seed, h, w):
    """Somebody walked out of the puddle: soles that fade step by step, to the right."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    px = w / 1.6                                               # (pixels a metre)
    for i in range(4):
        cx, cy = px * (0.18 + i * 0.36), h * (0.36 if i % 2 else 0.64) + r.normal(0, 4)
        a = (0.12 if i % 2 else -0.12) * -1 + r.normal(0, 0.05)
        u, v = ((x - cx) * np.cos(a) + (y - cy) * np.sin(a)) / px, (-(x - cx) * np.sin(a) + (y - cy) * np.cos(a)) / px
        fore = np.hypot((u - 0.055) / 0.085, v / 0.048) - 1
        heel_ = np.hypot((u + 0.095) / 0.045, v / 0.034) - 1
        waist = np.maximum(np.abs(u + 0.03) / 0.06 - 1, np.abs(v) / 0.022 - 1)
        s = sm(0.02, -0.03, np.minimum(np.minimum(fore, heel_), waist) + 0.05 * noise(seed + 20 + i, h, w, 20, 4))
        tread = 0.3 + 0.7 * sm(-0.12, 0.12, np.sin((u + 0.25 * np.abs(v)) * 2 * np.pi / 0.017) + 0.25 * noise(seed + 30 + i, h, w, 10, 3))
        rough = sm(-0.95, 0.05, noise(seed + i, h, w, 60, 5) + 0.7 * noise(seed + 40 + i, h, w, 5, 3))    # (dirt sits on the floor's grain)
        m.over(c("3d3327"), s * tread * rough * (0.86 * 0.76 ** i), 0.35)
    return m


def paper(seed, h, w):
    """A printed form on the floor, some trodden on: grey rules and blocks (no words to read), a crease, a corner turned up."""
    m = Mark(h, w)
    r = rnd(seed)
    y, x = grid(h, w)
    b = 14
    a = r.normal(0, 0.012)
    d = np.minimum(np.minimum(x - b + y * a, w - b - x - y * a), np.minimum(y - b, h - b - y))
    sheet = sm(-0.7, 0.7, d)
    m.over(c("15130f"), np.clip(ndi.gaussian_filter(sheet, 4.5) * 1.1 - sheet, 0, 1) * 0.55, 0.2)
    m.over(c("e9e6dc") * r.uniform(0.86, 1.0), sheet, 0.22)
    ink = np.zeros((h, w), np.float32)
    x0, x1, yy = b + 20, w - b - 20, b + 24
    ink[int(yy):int(yy + 9), x0:int(x0 + (x1 - x0) * r.uniform(0.35, 0.7))] = 0.9
    yy += 24
    while yy < h - b - 26:
        if seed % 3 == 0 and r.random() < 0.22 and yy < h * 0.7:
            hh = int(r.integers(34, 64))
            for q in range(5):
                xx = int(x0 + (x1 - x0) * q / 4)
                ink[int(yy):int(yy + hh), max(x0, xx - 1):xx + 1] = 0.55
            for q in range(0, hh + 1, 12):
                ink[int(yy + q):int(yy + q + 1), x0:x1] = 0.55
            yy += hh + 12
            continue
        xx = x0
        end = x1 if r.random() < 0.8 else x0 + (x1 - x0) * r.uniform(0.3, 0.8)
        while xx < end:
            n = r.integers(5, 22)
            ink[int(yy):int(yy + 4), int(xx):int(min(end, xx + n))] = r.uniform(0.4, 0.7)
            xx += n + 4
        yy += 9.5 if r.random() < 0.86 else 19
    sig = lines(h, w, [([(x1 - 74 + t * 62, h - b - 30 + 8 * np.sin(t * 17 + seed) * (1 - t * 0.5)) for t in np.linspace(0, 1, 40)], 1.6, 1.0)])
    m.over(c("34343a"), ndi.gaussian_filter(ink, 0.45) * 0.72 * sheet, 0.25)
    m.over(c("24377e"), sig * 0.85, 0.3)
    fold = (x - w * r.uniform(0.3, 0.7)) * np.cos(0.1) + (y - h * 0.5) * r.normal(0, 0.35)
    m.over(c("6b665a"), np.exp(-(fold / 1.5) ** 2) * 0.3 * sheet, 0.2)
    m.z += (noise(seed + 2, h, w, 80, 3) * 2.2 - np.exp(-(fold / 2) ** 2) * 1.2) * sheet + sheet * 1.2
    if seed % 2:
        s = footprints(seed + 40, h, w * 4).a[:, int(w * 0.2):int(w * 0.2) + w]
        m.over(c("5a5040"), s * 0.9 * sheet, 0.2)
    m.over(c("8a7a5c"), sm(0.4, 1.2, noise(seed + 3, h, w, 90, 4)) * 0.3 * sheet, 0.2)
    return m


# ---------------------------------------------------------------- the sheet

# name, how many, pixels (w, h), metres (w, h), what draws it
SHEET = [
    ("Scuff", 4, (2048, 512), (1.6, 0.4), scuff),
    ("Heel", 2, (1024, 256), (0.8, 0.2), heel),
    ("Grime", 3, (256, 320), (0.36, 0.45), grime),
    ("Hand", 2, (384, 448), (0.34, 0.4), hand),
    ("Leak", 3, (512, 1024), (0.95, 1.9), leak),
    ("CrackCorner", 4, (640, 640), (0.9, 0.9), crack_corner),
    ("CrackRun", 2, (256, 1024), (0.45, 1.8), crack_run),
    ("Chip", 4, (384, 256), (0.36, 0.24), chip),
    ("Damp", 2, (768, 576), (1.2, 0.9), damp),
    ("Ghost", 3, (320, 416), (0.32, 0.42), ghost),
    ("Tally", 1, (512, 256), (0.62, 0.31), tally),
    ("Drawing", 2, (448, 320), (0.32, 0.23), drawing),
    ("Ring", 3, (640, 640), (1.1, 1.1), ring),
    ("Wheels", 3, (2560, 768), (2.2, 0.66), wheels),
    ("Turn", 2, (1280, 1280), (1.2, 1.2), turn),
    ("Puddle", 3, (640, 640), (1.2, 1.2), puddle),
    ("Drips", 2, (768, 192), (1.2, 0.3), drips),
    ("Dust", 2, (960, 192), (1.6, 0.32), dust),
    ("Footprints", 2, (1792, 512), (1.6, 0.46), footprints),
    ("Paper", 4, (320, 448), (0.227, 0.318), paper),
]


# Soft marks get a little more body round them, to be seen from two metres: pixels wide, how strong, how much at most. Not the
# rubber's and the soles' (rub): blurred, they looked low in resolution (the user's play, 2026-12-30).
SMEAR = {"Grime": (8.0, 1.0, 0.45), "Drips": (2.0, 0.8, 0.4), "Dust": (4.0, 0.9, 0.5)}


GAP = 16


def smeared(m, wide, strong, most):
    soft = ndi.gaussian_filter(m.a, wide)
    # (its colour runs out with it; nothing at the cell's border: the mark would be cut there)
    rgb = np.stack([ndi.gaussian_filter(m.rgb[..., k] * m.a, wide) for k in range(3)], -1) / np.maximum(soft, 1e-4)[..., None]
    y, x = np.mgrid[0:m.h, 0:m.w]
    edge = np.clip(np.minimum(np.minimum(x, m.w - 1 - x), np.minimum(y, m.h - 1 - y)) / 10.0, 0, 1)
    under = np.clip(soft * strong, 0, most) * edge
    out = m.a + under * (1 - m.a)
    k = np.where(out > 1e-5, m.a / np.maximum(out, 1e-5), 0)[..., None]
    m.rgb = (m.rgb * k + rgb * (1 - k)).astype(np.float32)
    m.a = out.astype(np.float32)
    return m


def pack():
    """Where each cell lies: shelves, the tallest first; GAP pixels between them (at a small size of the sheet neighbours mix)."""
    cells = [(name, i, wh, m, f) for name, n, wh, m, f in SHEET for i in range(n)]
    order = sorted(range(len(cells)), key=lambda k: (-cells[k][2][1], -cells[k][2][0]))
    x = y = shelf = 0
    at = {}
    gaps = []                                                  # (x, y, w, h left on shelves above shorter cells)
    for k in order:
        w, h = (min(v + GAP, WIDE) for v in cells[k][2])
        for gi, (gx, gy, gw, gh) in enumerate(gaps):
            if w <= gw and h <= gh:
                at[k] = (gx, gy)
                gaps[gi] = (gx + w, gy, gw - w, gh)
                if gh - h >= 128:
                    gaps.append((gx, gy + h, w, gh - h))
                break
        else:
            if x + w > WIDE:
                gaps.append((x, y, WIDE - x, shelf))
                x, y, shelf = 0, y + shelf, 0
            if shelf == 0:
                shelf = h
            at[k] = (x, y)
            if shelf - h >= 128:
                gaps.append((x, y + h, w, shelf - h))
            x += w
    used = max(at[k][1] + cells[k][2][1] for k in at)
    print("sheet used to", used, "of", HIGH)
    assert used <= HIGH
    return [(cells[k], at[k]) for k in range(len(cells))]


def normal(z):
    gy, gx = np.gradient(ndi.gaussian_filter(z, 0.6))
    n = np.stack([-gx, gy, np.ones_like(z)], -1)              # (y up in the picture is +green, as Unity reads it)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


CS = """// Written by Tools/Art/generate_traces.py: do not edit by hand.
using UnityEngine;

namespace Stealth.Level
{{
    /// <summary>A mark on the sheet of a house's traces (<see cref="HouseTraces"/>).</summary>
    public enum TraceMark {{ {names} }}

    /// <summary>Where each mark lies on the sheet (Art/Textures/Traces/traces.png) and how big it is in the house.</summary>
    public static class TraceAtlas
    {{
        public const int Wide = {wide}, High = {high};

        /// <summary>The first cell of each mark; the last entry is how many cells there are.</summary>
        static readonly int[] s_First = {{ {first} }};

        /// <summary>Pixels from the picture's left and top, width and height.</summary>
        static readonly int[,] s_Cells =
        {{
{cells}
        }};

        static readonly Vector2[] s_Metres =
        {{
{metres}
        }};

        public static int Marks => s_Metres.Length;
        public static int Cells => s_Cells.GetLength(0);
        public static int Variants(TraceMark m) => s_First[(int)m + 1] - s_First[(int)m];
        public static int CellOf(TraceMark m, int roll) => s_First[(int)m] + (int)((uint)roll % (uint)Variants(m));

        /// <summary>A mark's size on the wall, metres.</summary>
        public static Vector2 Size(TraceMark m) => s_Metres[(int)m];

        /// <summary>A cell as a texture's scale and offset; mirrored, the picture runs from its right to its left.</summary>
        public static Vector4 Tiling(int cell, bool mirrored)
        {{
            const float edge = 1f; // (a pixel in from the neighbours)
            float x = s_Cells[cell, 0] + edge, w = s_Cells[cell, 2] - 2f * edge, h = s_Cells[cell, 3] - 2f * edge, y = High - s_Cells[cell, 1] - edge - h;
            return mirrored ? new Vector4(-w / Wide, h / High, (x + w) / Wide, y / High) : new Vector4(w / Wide, h / High, x / Wide, y / High);
        }}
    }}
}}
"""


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    preview = sys.argv[sys.argv.index("--preview") + 1] if "--preview" in sys.argv else None
    if preview:
        args = [a for a in args if a != preview]
    root = os.path.abspath(args[0] if args else "Assets/_Game")
    art, code = os.path.join(root, "Art/Textures/Traces"), os.path.join(root, "Scripts/Core/Level/Architecture")
    os.makedirs(art, exist_ok=True)
    os.makedirs(code, exist_ok=True)
    rgba = np.zeros((HIGH, WIDE, 4), np.float32)
    nrm = np.zeros((HIGH, WIDE, 3), np.float32)
    nrm[...] = (0, 0, 1)
    gloss = np.full((HIGH, WIDE), 0.3, np.float32)
    table = pack()
    for k, ((name, i, (w, h), _, f), (x, y)) in enumerate(table):
        m = f(100 * (SHEET_INDEX[name] + 1) + i, h, w)
        if name in SMEAR:
            m = smeared(m, *SMEAR[name])
        # (a pixel with nothing on it takes the colour of the mark beside it: the smaller copies of the sheet mix them in)
        ok = m.a > 0.02
        rgb = m.rgb
        if ok.any() and not ok.all():
            idx = ndi.distance_transform_edt(~ok, return_distances=False, return_indices=True)
            rgb = rgb[idx[0], idx[1]]
        a = m.a.copy()
        a[:3], a[-3:], a[:, :3], a[:, -3:] = 0, 0, 0, 0
        s = np.s_[y:y + h, x:x + w]
        far = np.s_[y:min(y + h + GAP, HIGH), x:min(x + w + GAP, WIDE)]
        rgba[far][..., :3] = np.pad(rgb, ((0, GAP), (0, GAP), (0, 0)), mode="edge")[:rgba[far].shape[0], :rgba[far].shape[1]]
        rgba[s] = np.dstack([rgb, a])
        nrm[s] = normal(m.z)
        gloss[s] = m.g
    im = Image.fromarray((np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
    im.save(os.path.join(art, "traces.png"))
    Image.fromarray(((nrm * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8), "RGB").resize((WIDE // 2, HIGH // 2), Image.BOX).save(os.path.join(art, "traces_n.png"))
    g8 = (np.clip(gloss, 0, 1) * 255 + 0.5).astype(np.uint8)
    Image.fromarray(np.dstack([np.zeros_like(g8), np.full_like(g8, 255), np.zeros_like(g8), g8]), "RGBA").resize((WIDE // 4, HIGH // 4), Image.BOX).save(os.path.join(art, "traces_m.png"))
    first, cells, metres, n = [], [], [], 0
    for name, count, _, _, _ in SHEET:
        first.append(n)
        n += count
    first.append(n)
    for (name, i, (w, h), _, _), (x, y) in table:
        cells.append(f"            {{ {x}, {y}, {w}, {h} }}, // {name} {i}")
    for name, _, _, (mw, mh), _ in SHEET:
        metres.append(f"            new({mw}f, {mh}f), // {name}")
    with open(os.path.join(code, "TraceAtlas.cs"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write(CS.format(names=", ".join(s[0] for s in SHEET), wide=WIDE, high=HIGH, first=", ".join(map(str, first)), cells="\n".join(cells), metres="\n".join(metres)))
    if preview:
        l = np.array([0.35, 0.55, 0.76])
        wall = np.broadcast_to(c("cfcabd"), (HIGH, WIDE, 3))
        lit = np.clip((nrm @ l) / l[2], 0, 2)
        out = (wall ** 2.2 * (1 - rgba[..., 3:]) + rgba[..., :3] ** 2.2 * rgba[..., 3:] * lit[..., None]) ** (1 / 2.2)
        Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save(preview, quality=92)


SHEET_INDEX = {s[0]: i for i, s in enumerate(SHEET)}

if __name__ == "__main__":
    main()
