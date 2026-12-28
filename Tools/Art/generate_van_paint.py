"""The minibus's paint: one picture laid over its whole body, worn as a working van is.

Run:  python Tools/Art/generate_van_paint.py  → Assets/_Game/Art/Textures/Car/van/{albedo.jpg, normal.png, mask.png}

The sheet is 9 x 9 m, 4096 px (455 a metre); Tools/Blender/van.py livery() lays the body over it in metres, before the body
is bent, so a stripe keeps to its height: the driver's side at the bottom, the door side over it (both: along the van +
2.85, height), the roof and the bonnet from above over those (along + 2.85, across), the front and the rear to the right of
the sides (across). The body's own measures are read out of van.py (seams, arches, windows), so the rust sits where they are.

What it shows: muted green enamel faded by the sun on top, a dark stone guard below the rubbing strip, two cream lines, the
sliding door a donor's (another green, no lines); road dust and mud thrown up behind the wheels, runs under the windows
and the roof's rail, rust along the arches, the sills and the seams' feet, chips on the nose and at the doors' edges, long
scratches; the seam where the high roof was put on, riveted and rusting; pressed into the sheet (the normal map): beads, the
blanks where a passenger van has its windows, the sills' spot welds, the roof's stamped ribs, its slight waves.
The mask is the project's own packing: metal R, occlusion G, smoothness A. Deterministic.
"""
import math
import os
import re

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, gaussian_filter1d
from scipy.signal import lfilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Textures", "Car", "van")
SHEET = 9.0                                 # metres
PX = 4096 / SHEET                           # pixels a metre
NOSE, LONG, ACROSS, ROW = 2.85, 6.55, 1.215, 2.75        # (van.py PAINT: the nose's place along, a side's length, half across, a row)

GREEN, FADED, DONOR = (0.345, 0.455, 0.305), (0.455, 0.535, 0.395), (0.290, 0.430, 0.318)
GUARD, CREAM, PRIMER = (0.185, 0.215, 0.180), (0.79, 0.76, 0.63), (0.47, 0.44, 0.40)
DUST, MUD, SOOT = (0.46, 0.41, 0.33), (0.27, 0.225, 0.17), (0.10, 0.10, 0.09)
RUST, RUST_DARK = (0.42, 0.235, 0.12), (0.215, 0.115, 0.07)


def measures():
    """The numbers van.py lays the body out with (its plain constants at the top)."""
    text = open(os.path.join(ROOT, "Tools", "Blender", "van.py"), encoding="utf-8").read()
    found = {}
    for names in ("NOSE_Y, TAIL_Y", "HALF_W", "SKIN", "FRONT_Y, REAR_Y", "ARCH_R", "SILL_Z", "BELT_Z", "WIN_TOP", "ROOF_Z", "REAR_POST", "DOOR_TOP",
                  "FRONT_DOOR", "B_PILLAR", "SLIDE", "PANES", "WHEEL_R, WHEEL_W, WHEEL_X"):
        line = re.search(rf"^{re.escape(names)} = (.+?)(?:\s+#.*)?$", text, re.M).group(1)
        value = eval(line, {"__builtins__": {}}, dict(found))
        for k, name in enumerate(names.split(", ")):
            found[name] = value[k] if "," in names else value
    return found


M = measures()
# the blind sheet's pressed blanks, along the van: behind the couch's windows, behind the sliding door
BLANKS = {-1: [(1.98, 2.68), (2.77, 3.42)], 1: [(0.50, 1.44), (1.54, 2.48), (2.58, 3.42)]}


class Sheet:
    """One side of the body: `a` along (or across), `z` up, in metres; what is painted on it."""

    def __init__(self, wide, high, a0, z0, seed):
        self.w, self.h = int(round(wide * PX)), int(round(high * PX))
        self.rng = np.random.default_rng(seed)
        self.a0, self.z0 = a0, z0
        self.a = (a0 + (np.arange(self.w, dtype=np.float32) + 0.5) / PX)[None, :]
        self.z = (z0 + (np.arange(self.h, dtype=np.float32) + 0.5) / PX)[:, None]     # (row 0 at the bottom, as v)
        self.rgb = np.empty((self.h, self.w, 3), np.float32)
        self.smooth = np.zeros((self.h, self.w), np.float32)
        self.shade = np.ones((self.h, self.w), np.float32)
        self.relief = np.zeros((self.h, self.w), np.float32)                          # metres

    def noise(self, size, octaves=3, stretch=(1.0, 1.0)):
        """Soft noise, 0..1 about 0.5, its blots about `size` metres (stretch: along a, along z)."""
        total, weight = np.zeros((self.h, self.w), np.float32), 0.0
        for o in range(octaves):
            s = size * PX / 2 ** o / 2.5
            step = max(1, int(s / 3))
            small = self.rng.standard_normal((self.h // step + 3, self.w // step + 3)).astype(np.float32)
            small = gaussian_filter(small, (s * stretch[1] / step, s * stretch[0] / step), mode="wrap")
            small /= small.std() + 1e-9
            big = np.asarray(Image.fromarray(small).resize((self.w, self.h), Image.BICUBIC))
            k = 0.55 ** o
            total += big * k
            weight += k * k
        return np.clip(0.5 + total / math.sqrt(weight) * 0.2, 0, 1)

    def paint(self, color, mask, smooth=None):
        mask = np.clip(np.broadcast_to(mask, (self.h, self.w)), 0, 1)
        self.rgb += (np.asarray(color, np.float32) - self.rgb) * mask[..., None]
        if smooth is not None:
            self.smooth += (smooth - self.smooth) * mask

    def lines(self, strokes, width):
        """Strokes [(a, z), …] as a mask, 0..1."""
        picture = Image.new("L", (self.w * 2, self.h * 2), 0)
        draw = ImageDraw.Draw(picture)
        for points, strength in strokes:
            draw.line([((a - self.a0) * PX * 2, (z - self.z0) * PX * 2) for a, z in points], fill=int(255 * strength), width=max(1, int(width * PX * 2)))
        return np.asarray(picture.resize((self.w, self.h), Image.BOX), np.float32) / 255

    def runs(self, source, length):
        """What a source lets run down the sheet, fading over `length` metres."""
        k = math.exp(-1 / (length * PX))
        return lfilter([1 - k], [1, -k], source[::-1], axis=0)[::-1].astype(np.float32) * (length * PX) ** 0.5


def ease(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def band(v, lo, hi, soft=0.002):
    return ease(lo - soft, lo + soft, v) * (1 - ease(hi - soft, hi + soft, v))


def bead(v, at, wide):
    """A pressed bead's section, 0..1."""
    return np.clip(1 - ((v - at) / (wide / 2)) ** 2, 0, None) ** 0.75


def enamel(s, faded):
    """The green enamel: uneven with age, faded where `faded` says."""
    s.rgb[:] = GREEN
    s.smooth[:] = 0.60
    s.paint(FADED, faded * (0.55 + 0.9 * (s.noise(0.9) - 0.5)), 0.42)
    s.rgb *= (1 + 0.10 * (s.noise(0.5) - 0.5) + 0.05 * (s.noise(0.03, 2) - 0.5))[..., None]


def livery(s, where=1.0):
    """The stone guard below the rubbing strip and the two cream lines over it, worn through in places."""
    worn = ease(0.70, 0.80, s.noise(0.06, 5))
    s.paint(CREAM, band(s.z, 0.928, 0.982) * where * (1 - worn), 0.5)
    s.paint(CREAM, band(s.z, 1.003, 1.015) * where * (1 - worn), 0.5)
    guard = 1 - ease(0.846, 0.852, s.z)
    s.paint(GUARD, guard, 0.30)
    grain = s.noise(0.006, 2) - 0.5
    s.relief += guard * grain * 0.0012
    s.rgb *= (1 + guard * grain * 0.35)[..., None]


def grime(s, seams, sills):
    """Dust: from the ground up, in the seams; `seams` a mask of their lines, `sills` where water stands over them and runs."""
    low = 1 - ease(0.36, 1.10, s.z + 0.35 * (s.noise(0.35) - 0.5))
    near = gaussian_filter(seams, 0.008 * PX)
    near /= near.max() + 1e-6
    wash = s.noise(0.05, 3, (0.35, 5.0))                         # (streaks the rain washed down through it)
    s.paint(DUST, low * (0.20 + 0.65 * wash), 0.16)
    s.paint(SOOT, near * (0.35 + 0.5 * s.noise(0.06)), 0.2)
    s.shade *= 1 - 0.35 * near
    drops = ease(0.60, 0.80, s.noise(0.035, 2, (1.0, 0.4))) * sills
    run = np.clip(s.runs(drops, 0.22) * 0.55, 0, 1) * (0.55 + 0.45 * wash)
    s.paint(SOOT, run * 0.50, 0.28)


def spatter(s, wheels):
    """The mud each wheel throws behind it: a fan from the arch's back edge, its drops finer the farther."""
    for at in wheels:
        away = s.a - (at + M["ARCH_R"])
        fan = np.exp(-(np.clip(away, 0, None) / 0.34) ** 2) * ease(-0.30, 0.02, away) * (1 - ease(0.40, 1.02 - 0.1, s.z - 0.10 * np.clip(away, 0, 1)))
        s.paint(DUST, fan * (0.35 + 0.5 * s.noise(0.10)), 0.12)
        s.paint(MUD, fan * ease(0.52, 0.64, s.noise(0.05, 4) + 0.10 * fan), 0.12)
    low = 1 - ease(0.45, 1.0, s.z)
    s.paint(MUD, ease(0.71, 0.76, s.noise(0.012, 2)) * low * 0.8, 0.12)


def rust(s, where, upright=True):
    """Rust where `where` (0..1) says it may be: bubbled paint round it, bare primer at its edge, runs under it (upright)."""
    n = s.noise(0.07, 5) + 0.10 * (s.noise(0.5) - 0.5)
    k = n - (1.10 - where * 0.36)
    s.paint(PRIMER, ease(-0.045, -0.030, k), 0.25)
    body = ease(-0.025, 0.0, k)
    s.paint(RUST, body, 0.12)
    s.paint(RUST_DARK, body * ease(0.40, 0.62, s.noise(0.02, 3)), 0.10)
    s.relief += ease(-0.06, -0.02, k) * 0.0005 - body * 0.0007 + body * (s.noise(0.008, 2) - 0.5) * 0.0012
    if upright:
        s.paint(RUST, np.clip(s.runs(body, 0.10) * 0.16, 0, 0.55) * (1 - body))


def chips(s, where, seed_size=0.008):
    """Stone chips: small bare spots, primer at the rim, a dark heart."""
    n = s.noise(seed_size, 2) - (1.06 - 0.20 * where)
    s.paint(PRIMER, ease(0.0, 0.02, n) * (where > 0.01), 0.25)
    s.paint(RUST_DARK, ease(0.03, 0.05, n) * (where > 0.01), 0.15)
    s.relief -= ease(0.0, 0.02, n) * (where > 0.01) * 0.0003


def scratches(s, strokes, width=0.0022):
    mask = s.lines(strokes, width) * ease(0.35, 0.55, s.noise(0.05, 3, (3.0, 1.0)))
    s.paint(PRIMER, mask, 0.3)
    s.relief -= mask * 0.0003


def side(sign, seed):
    """The driver's side (−1: shut sheet, three windows) or the door side (1: the sliding door, a donor's)."""
    s = Sheet(LONG, ROW, -NOSE, 0.0, seed)
    y, z = s.a, s.z
    tail, gutter = M["TAIL_Y"], M["WIN_TOP"] + 0.02
    enamel(s, ease(2.10, 2.55, z))
    door = np.zeros((s.h, s.w), np.float32)
    if sign > 0:
        door = band(y, *M["SLIDE"], soft=0.001) * band(z, 0.2, M["DOOR_TOP"] + 0.004)
        s.paint(DONOR, door, 0.66)
    livery(s, 1 - door)
    # the sheet's pressing: a bead under the windows, two along the guard, welds along the sill's flange, slow waves
    solid = 1 - band(y, M["FRONT_Y"] - 0.62, M["FRONT_Y"] + 0.55, 0.02)
    s.relief += 0.0035 * bead(z, 1.195, 0.028) * ease(-1.80, -1.74, y) * (1 - ease(tail - 0.25, tail - 0.19, y))
    between = solid * (1 - band(y, M["REAR_Y"] - 0.55, M["REAR_Y"] + 0.55, 0.02))
    for at in (0.60, 0.72):
        s.relief += 0.0040 * bead(z, at, 0.034) * between
    weld = np.clip(1 - np.hypot((y + 0.0225) % 0.045 - 0.0225, z - 0.424) / 0.0045, 0, 1)
    s.relief -= 0.0009 * weld
    s.shade *= 1 - 0.3 * weld
    s.relief += 0.0011 * (s.noise(0.55, 2) - 0.5)
    # the blanks pressed where a passenger van has its windows, a round-cornered field each
    for y0, y1 in BLANKS[sign]:
        out = np.hypot(np.clip(np.abs(y - (y0 + y1) / 2) - (y1 - y0) / 2 + 0.07, 0, None), np.clip(np.abs(z - 1.63) - 0.33 + 0.07, 0, None)) - 0.07
        s.relief -= 0.0060 * (1 - ease(-0.018, 0.0, out))
        s.shade *= 1 - 0.18 * np.exp(-((out + 0.004) / 0.010) ** 2)
    # the high roof's seam along the gutter: its rivets
    rivet = np.clip(1 - np.hypot((y + 0.05) % 0.10 - 0.05, z - gutter - 0.030) / 0.0075, 0, 1) * (1 - door)
    s.relief += 0.0022 * np.sqrt(rivet)
    # where its seams are
    strokes = [([(at, 0.38), (at, gutter)], 1.0) for at in (M["FRONT_DOOR"][0], M["FRONT_DOOR"][1] + 0.005)]
    if sign > 0:
        strokes += [([(at, 0.38), (at, M["DOOR_TOP"])], 1.0) for at in M["SLIDE"]]
    strokes += [([(tail - 0.14, 0.38), (tail - 0.14, gutter)], 0.35), ([(-2.6, 1.12), (tail - 0.15, 1.12)], 0.45), ([(-0.7, 0.834), (tail - 0.15, 0.834)], 0.6)]
    strokes += [([(a, gutter + 0.012), (b, gutter + 0.012)], 0.8) for a, b in (((-1.2, tail - 0.06),) if sign < 0 else ((-1.2, M["SLIDE"][0]), (M["SLIDE"][1], tail - 0.06)))]
    sills = np.zeros((s.h, s.w), np.float32)
    panes = list(M["PANES"][sign]) + [(-1.65, -0.84)] + ([(M["SLIDE"][0] + 0.05, M["SLIDE"][1] - 0.05)] if sign > 0 else [])
    for y0, y1 in panes:
        sills += band(y, y0 - 0.01, y1 + 0.01) * band(z, 1.222, 1.234)
        for corner in (y0, y1):
            sills += 1.5 * band(y, corner - 0.012, corner + 0.012) * band(z, 1.222, 1.234)
    sills += 0.7 * band(z, gutter - 0.012, gutter) * band(y, -1.2, tail - 0.06)
    for y0, y1 in BLANKS[sign]:                                   # (dust and water stand on the blanks' lower lips)
        sills += 0.6 * band(y, y0 + 0.06, y1 - 0.06) * band(z, 1.298, 1.308)
    seams = s.lines(strokes, 0.008)
    grime(s, seams, sills)
    spatter(s, (M["FRONT_Y"], M["REAR_Y"]))
    where = np.zeros((s.h, s.w), np.float32)
    for at in (M["FRONT_Y"], M["REAR_Y"]):
        r = np.hypot(y - at, z - M["WHEEL_R"]) - M["ARCH_R"]
        where = np.maximum(where, 0.95 * np.exp(-(np.clip(r - 0.02, 0, None) / 0.035) ** 2) * (0.55 + 0.45 * ease(-0.2, 0.3, y - at)))
    where = np.maximum(where, 0.92 * np.exp(-((z - 0.41) / 0.045) ** 2))
    where = np.maximum(where, 0.80 * np.clip(gaussian_filter(seams, 0.012 * PX) * 3, 0, 1) * (1 - ease(0.45, 0.80, z)))
    where = np.maximum(where, 0.72 * np.clip(gaussian_filter(np.clip(sills, 0, 1), 0.008 * PX) * 3, 0, 1) * (z < 1.4))
    where = np.maximum(where, 0.74 * np.exp(-((z - gutter - 0.02) / 0.030) ** 2) * (1 - door) * ease(-1.25, -1.15, y))      # (the high roof's seam)
    rust(s, where * (1 - 0.35 * door))
    edge = np.clip(gaussian_filter(seams, 0.006 * PX) * 4, 0, 1)
    chips(s, np.clip(0.75 * edge + 0.55 * (1 - ease(-2.75, -2.2, y)) + 0.45 * (1 - ease(0.5, 0.9, z)), 0, 1))
    r = s.rng
    strokes = []
    for _ in range(9):
        a, h, long = r.uniform(-2.3, 2.7), r.uniform(0.88, 1.16), r.uniform(0.15, 0.9)
        tilt = r.uniform(-0.05, 0.05)
        strokes.append(([(a + long * t, h + tilt * long * t + 0.004 * math.sin(9 * t + a)) for t in np.linspace(0, 1, 12)], r.uniform(0.5, 1.0)))
    for at, h in ((M["FRONT_DOOR"][1] - 0.17, 1.13), (M["SLIDE"][0] + 0.2, 1.05))[:2 if sign > 0 else 1]:      # fingernails and keys round the handles
        for _ in range(14):
            a = at + r.normal(0, 0.05)
            strokes.append(([(a, h + r.normal(-0.015, 0.02)), (a + r.normal(0, 0.03), h + r.normal(-0.03, 0.025))], r.uniform(0.3, 0.8)))
    scratches(s, strokes, 0.0016)
    return s


def top(seed):
    """From above: the roof with its stamped ribs, the bonnet."""
    s = Sheet(LONG, ROW, -NOSE, -ROW / 2, seed)
    y, x = s.a, s.z
    roof = ease(-1.75, -1.65, y)
    enamel(s, 0.55 + 0.45 * roof)
    flat = band(x, -0.88, 0.88, 0.04)
    hatch = band(y, 0.56, 1.18, 0.01) * band(x, -0.42, 0.42, 0.01)
    for at in np.arange(-0.95, M["TAIL_Y"] - 0.25, 0.29):
        s.relief += 0.0050 * bead(y, at, 0.075) * flat * (1 - hatch)
    for at in (-0.44, 0.44):                                      # the bonnet's two creases
        s.relief += 0.0045 * bead(x, at * (1 + 0.16 * (y + 1.95)), 0.05) * band(y, -2.62, -2.02, 0.05)
    s.relief += 0.0012 * (s.noise(0.5, 2) - 0.5)
    pools = np.clip(gaussian_filter1d((s.relief < 0.0005).astype(np.float32), 0.02 * PX, axis=1), 0, 1) * roof
    s.paint(DUST, (0.18 + 0.30 * pools) * ease(0.36, 0.70, s.noise(0.16, 4)), 0.2)
    s.paint(SOOT, 0.30 * ease(0.50, 0.95, s.noise(0.25, 4)) * roof, 0.25)
    rim = np.clip(gaussian_filter(hatch, 0.02 * PX) * (1 - hatch) * 2.4, 0, 1)
    s.paint(SOOT, rim * 0.5, 0.2)
    nose = 1 - ease(-2.72, -2.35, y)
    rust(s, np.maximum(0.82 * rim, np.maximum(0.80 * nose * (0.5 + 0.5 * s.noise(0.2)), 0.30 * roof)), upright=False)
    chips(s, np.clip(1.0 * nose + 0.35 * (1 - roof) + 0.1, 0, 1))
    return s


def end(rear, seed):
    """The front (the wings' and the grille's panel) or the rear doors."""
    s = Sheet(2 * ACROSS, ROW, -ACROSS, 0.0, seed)
    x, z = s.a, s.z
    enamel(s, ease(2.10, 2.55, z))
    seams = np.zeros((s.h, s.w), np.float32)
    sills = np.zeros((s.h, s.w), np.float32)
    if rear:
        livery(s)
        strokes = [([(at, 0.40), (at, M["DOOR_TOP"])], 1.0) for at in (-M["REAR_POST"], 0.0, M["REAR_POST"])]
        strokes += [([(-1.1, 1.12), (1.1, 1.12)], 0.45), ([(-M["REAR_POST"], M["DOOR_TOP"]), (M["REAR_POST"], M["DOOR_TOP"])], 0.8)]
        seams = s.lines(strokes, 0.008)
        for sign in (-1, 1):
            sills += band(x * sign, 0.05, M["REAR_POST"] - 0.06) * band(z, 1.272, 1.284)
            # each leaf's pressed field below its window
            field = band(x * sign, 0.10, 0.95, 0.012) * band(z, 0.53, 0.80, 0.012)
            s.relief -= 0.0045 * field
            for at in (0.60, 0.665, 0.73):
                s.relief += 0.0040 * bead(z, at, 0.030) * band(x * sign, 0.15, 0.90, 0.01)
    else:
        s.paint(GUARD, 1 - ease(0.64, 0.66, z), 0.3)
    s.relief += 0.0009 * (s.noise(0.5, 2) - 0.5)
    grime(s, seams, sills)
    if rear:                                                      # (the tail drags its own dust up behind it)
        s.paint(DUST, (0.55 - 0.35 * ease(0.5, 1.9, z)) * s.noise(0.12, 4, (1.0, 1.8)), 0.16)
        soot = np.exp(-(((x - 0.64) / 0.22) ** 2 + ((z - 0.42) / 0.20) ** 2))
        s.paint(SOOT, 0.8 * soot * (0.6 + 0.6 * s.noise(0.08)), 0.12)
    where = 0.90 * np.exp(-((z - 0.43) / 0.05) ** 2)
    where = np.maximum(where, 0.75 * np.clip(gaussian_filter(seams, 0.010 * PX) * 3, 0, 1) * (1 - ease(0.45, 0.85, z)))
    where = np.maximum(where, 0.70 * np.clip(gaussian_filter(np.clip(sills, 0, 1), 0.008 * PX) * 3, 0, 1))
    rust(s, where)
    chips(s, np.clip((0.85 if not rear else 0.30) * (1 - 0.6 * ease(0.9, 1.2, z)) + 0.5 * np.clip(gaussian_filter(seams, 0.006 * PX) * 4, 0, 1), 0, 1))
    return s


def main():
    size = int(round(SHEET * PX))
    rgb = np.empty((size, size, 3), np.float32)
    rgb[:] = GREEN
    smooth, shade, relief = np.full((size, size), 0.6, np.float32), np.ones((size, size), np.float32), np.zeros((size, size), np.float32)

    def lay(s, u, v):
        c, r = int(round(u * PX)), int(round(v * PX))
        w, h = min(s.w, size - c), min(s.h, size - r)
        rgb[r:r + h, c:c + w] = s.rgb[:h, :w]
        smooth[r:r + h, c:c + w] = s.smooth[:h, :w]
        shade[r:r + h, c:c + w] = s.shade[:h, :w]
        relief[r:r + h, c:c + w] = s.relief[:h, :w]

    lay(side(-1, 11), 0, 0)
    lay(side(1, 12), 0, ROW)
    lay(top(13), 0, 2 * ROW)
    lay(end(False, 14), LONG, 0)
    lay(end(True, 15), LONG, ROW)
    os.makedirs(OUT, exist_ok=True)

    def save(array, name, **how):
        Image.fromarray((np.clip(array[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name), **how)

    save(rgb, "albedo.jpg", quality=93)
    du, dv = np.gradient(relief, 1 / PX, axis=1), np.gradient(relief, 1 / PX, axis=0)
    n = np.stack([-du, -dv, np.ones_like(du)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    half = lambda a: (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4
    save(n * 0.5 + 0.5, "normal.png", optimize=True)
    save(half(np.stack([np.zeros_like(shade), shade, np.zeros_like(shade), smooth], -1)), "mask.png", optimize=True)
    print("van paint:", {f: os.path.getsize(os.path.join(OUT, f)) // 1024 for f in os.listdir(OUT) if not f.endswith(".meta")}, "KB")


if __name__ == "__main__":
    main()
