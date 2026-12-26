"""What else is worn on the head: a knitted beanie, a cap, a beret, a head torch, round glasses. Each is made as the real one
is — a cuff folded up, six panels round a stiff peak, a disc of felt gathered into a band, elastic with a lamp and its battery,
wire bent round lenses — over the pilot's skull, and lets the pressed hair (cuts.py) out under its lower edge.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/hats.py -- <trial folder> <item> …
Reads <trial>/head.blend; writes <trial>/<item>.npz (for paint.py) and items/<item>.blend. The fields are plain numpy: paint.py
and cuts.py read the same lines."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
from humanlib import sdf  # noqa: E402
from maths import bump, step, unit  # noqa: E402

smin, smax = sdf.smin, sdf.smax
INSIDE = 0.0026                         # how far from the skin a hat's inside lies: the hair pressed flat under it
RIBS, FOLD = 52, 0.038                  # a beanie's ribs round the head, how high its cuff is folded
EAR = np.array((0.012, 1.648))          # an ear's middle (y, z)


# --------------------------------------------------------------------------- their lines: numbers only

def _edge(front, back):
    """A hat's lower edge: its height over the forehead and at the nape, straight between them past the ears. Metres under it."""
    return lambda p: front + (back - front) * np.clip((p[..., 1] + 0.111) / 0.214, 0, 1) - p[..., 2]


def _tilted(p):
    """A beret's own frame: its band's plane, leaning back and to the right."""
    return (p - np.array((0.0, 0.0067, 1.7420))) @ sdf.rot_x(-0.10) @ sdf.rot_y(-0.05)


BELOW = dict(beanie=_edge(1.7178, 1.6750), cap=_edge(1.7285, 1.6921), beret=lambda p: -(_tilted(p)[..., 2] + 0.0278))
TORCH = _edge(1.7263, 1.6900)           # (the middle of a head torch's band)
PEAK = np.array((0.0, -0.1005, 1.7345)) # where a cap's peak leaves the forehead (its y is found on the head)


def round_(p, y=0.004):
    """The angle round the head: 0 in front."""
    return np.arctan2(p[..., 0], -(p[..., 1] - y))


def waves(p, size, seed):
    """Smooth unevenness, about −1 … 1, over `size` metres."""
    rng = np.random.default_rng(seed)
    out = 0
    for _ in range(9):
        k = rng.normal(size=3)
        out = out + np.sin(p @ (k * 2 * np.pi / size / np.linalg.norm(k) * rng.uniform(0.6, 1.5)) + rng.uniform(0, 2 * np.pi)) * rng.normal()
    return out / 3


def peak(p):
    """A cap's peak: (across, out from the forehead, over its curved sheet, how far outside its outline)."""
    v = (p - PEAK) @ sdf.rot_x(0.24)
    out = -v[..., 1]
    return v[..., 0], out, v[..., 2] + 0.0008 + 3.1 * v[..., 0] ** 2, (np.hypot(v[..., 0] / 0.090, np.maximum(out + 0.012, 0) / 0.079) - 1) * 0.074


# --------------------------------------------------------------------------- the head under them

class Skull:
    """The head as a distance field on a grid, smooth between its points: with its ears, or without (`plain`)."""

    LO, HI, CELL = np.array((-0.135, -0.165, 1.590)), np.array((0.135, 0.150, 1.840)), 0.003

    def __init__(self, head, plain):
        from mathutils import Vector
        from mathutils.bvhtree import BVHTree
        x = head.x.copy()
        if plain:
            ear = (np.hypot((x[:, 1] - EAR[0]) / 0.036, (x[:, 2] - EAR[1]) / 0.048) < 1) & (np.abs(x[:, 0]) > 0.045)
            most = np.interp(x[:, 2], [1.600, 1.630, 1.645, 1.660, 1.670, 1.680, 1.700], [0.0560, 0.0600, 0.0640, 0.0668, 0.0682, 0.0692, 0.0715])
            x[ear, 0] = np.sign(x[ear, 0]) * np.minimum(np.abs(x[ear, 0]), most[ear])
        tree = BVHTree.FromPolygons([tuple(v) for v in x], [tuple(int(i) for i in f) for f in head.t])
        self.n = np.ceil((self.HI - self.LO) / self.CELL).astype(int) + 1
        self.d = np.empty(self.n)
        for i in np.ndindex(*self.n):
            v = Vector(self.LO + np.array(i) * self.CELL)
            q, n, _, r = tree.find_nearest(v)
            self.d[i] = r if (v - q).dot(n) > 0 else -r

    def __call__(self, p):
        q = (np.asarray(p, float) - self.LO) / self.CELL
        i = np.clip(np.floor(q + 0.5).astype(int), 1, self.n - 2)
        f = q - i
        w = np.stack([0.5 * (0.5 - f) ** 2, 0.75 - f ** 2, 0.5 * (0.5 + f) ** 2])
        out = 0
        for a, b, c in np.ndindex(3, 3, 3):
            out = out + w[a, ..., 0] * w[b, ..., 1] * w[c, ..., 2] * self.d[i[..., 0] + a - 1, i[..., 1] + b - 1, i[..., 2] + c - 1]
        return out

    def way(self, p, e=0.0015):
        """Straight away from the head."""
        return unit(np.stack([self(p + o) - self(p - o) for o in np.eye(3) * e], -1))

    def meet(self, at, way):
        """The first point of the head from `at` along `way`."""
        t = np.linspace(0, 0.3, 1200)
        x = np.asarray(at, float) + t[:, None] * np.asarray(way, float)
        return x[np.nonzero(self(x) < 0)[0][0]]


# --------------------------------------------------------------------------- the things: {part: (field, box, cell, triangles)}

def beanie(skull):
    below = BELOW["beanie"]
    def rib(p, k):
        return np.cos(round_(p) * RIBS) * k * (1 - step(p[..., 2], 1.772, 1.800))
    def knit(p):
        d, up = skull(p), -below(p)
        loose = 0.0030 * step(up, 0.028, 0.060) + 0.0022 * waves(p, 0.075, 3) * step(up, 0.030, 0.060)
        # (its spare length lies in two soft folds at the back of the crown)
        fold = 0.0045 * bump(p[..., 2] - 1.768 - 0.10 * p[..., 0] + 0.35 * (p[..., 1] - 0.08), 0.008) + 0.0035 * bump(p[..., 2] - 1.745 + 0.14 * p[..., 0] + 0.30 * (p[..., 1] - 0.09), 0.007)
        out = d - 0.0058 - rib(p, 0.0007) - loose - fold * step(p[..., 1], 0.02, 0.06)
        slack = sdf.ell(p, (0.004, 0.034, 1.777), (0.066, 0.068, 0.040)) - 0.0015 * waves(p, 0.05, 4)
        out = smin(out, slack, 0.020)
        return smax(smax(out, 0.004 - up, 0.002), INSIDE - d, 0.002)
    def cuff(p):
        d, up = skull(p), -below(p) + 0.0012 * waves(p, 0.09, 5)
        roll = 0.0010 * step(up, 0.010, 0.0) + 0.0012 * step(up, FOLD - 0.012, FOLD)            # (the fold is thick, the free edge stands off)
        out = d - 0.0100 - rib(p, 0.0009) - roll - 0.0008 * waves(p, 0.06, 6)
        return smax(smax(smax(out, -up, 0.004), up - FOLD, 0.0025), INSIDE - d, 0.002)
    box = (-0.115, -0.150, 1.655), (0.115, 0.145, 1.838)
    return dict(knit=(knit, *box, 0.0013, 1050), cuff=(cuff, *box, 0.0013, 900))


def cap(skull):
    below = BELOW["cap"]
    PEAK[1] = skull.meet((0, -0.3, PEAK[2]), (0, 1, 0))[1]
    def crown(p):
        d, up = skull(p), -below(p)
        a = round_(p) / (np.pi / 3)
        seam = np.abs(a - np.round(a)) * (np.pi / 3) * np.hypot(p[..., 0], p[..., 1] - 0.004)
        own = sdf.ell(p, (0, 0.006, 1.7230), (0.0810, 0.1010, 0.0850)) - 0.0016 * waves(p, 0.07, 13) * step(up, 0.012, 0.040)       # (it keeps a shape of its own, dented with wear)
        out = smin(d - 0.0046, own, 0.010)
        return smax(smax(out + 0.0008 * bump(seam, 0.0011), -up, 0.0015), -0.0024 - out, 0.001)
    def bill(p):
        x, out, over, rim = peak(p)
        return smax(smax(rim, np.abs(over) - 0.0022, 0.0016), -(out + 0.010), 0.002)
    def button(p):
        top = np.array((0.0, 0.006, 1.8085))
        q = p - top
        return smax(np.hypot(q[..., 0], q[..., 1]) - 0.0066, np.abs(q[..., 2]) - 0.0028, 0.0025)
    return dict(crown=(crown, (-0.110, -0.135, 1.670), (0.110, 0.140, 1.838), 0.0011, 1250), bill=(bill, (-0.105, -0.215, 1.660), (0.105, -0.040, 1.765), 0.0011, 520),
                button=(button, (-0.010, -0.005, 1.800), (0.010, 0.017, 1.816), 0.0008, 60))


def beret(skull):
    below = BELOW["beret"]
    def felt(p):
        q, d, up = _tilted(p), skull(p), -below(p)
        a = np.arctan2(q[..., 0], q[..., 1])
        # a flat bag wider than the head, drawn into the band: tight over the skull on the left, pulled over to the right, where it hangs
        lean = (q - np.array((-0.030, 0.010, 0.027))) @ sdf.rot_y(-0.22)
        lean = lean + np.stack([0 * q[..., 0], 0 * q[..., 0], np.where(lean[..., 0] < 0, 4.6, 5.2) * np.maximum(np.abs(lean[..., 0]) - 0.015, 0) ** 2 + 2.2 * np.maximum(np.abs(lean[..., 1]) - 0.03, 0) ** 2], -1)
        r = np.hypot(lean[..., 0] / np.where(lean[..., 0] > 0, 0.090, 0.106), lean[..., 1] / 0.110)             # (its left edge within the band: past it, it stood out as a knob)
        pucker = np.sin(a * 13 + 2.0 * np.sin(a * 3)) * 0.0011 * bump(up - 0.016, 0.012)
        disc = (np.sqrt(r ** 2 + (lean[..., 2] / 0.0200) ** 2) - 1) * 0.0200
        disc = disc - 0.0016 * waves(p, 0.085, 23)
        neck = smax(d - 0.0052, 0.004 - up, 0.002)
        return smax(smax(smin(neck, disc, 0.030) - pucker, 0.002 - up, 0.002), INSIDE - d, 0.002)
    def band(p):
        d, up = skull(p), -below(p)
        return smax(smax(d - 0.0064, np.abs(up - 0.0055) - 0.0055, 0.002), INSIDE - d, 0.001)
    top = np.array((-0.012, 0.022))
    high = 1.90
    while felt(np.array((*top, high))) > 0:                              # (where the felt's middle is)
        high -= 0.0005
    def stalk(p):
        return sdf.cone(p, (*top, high - 0.003), (top[0] - 0.001, top[1] + 0.001, high + 0.008), 0.0026, 0.0017)
    box = (-0.165, -0.145, 1.650), (0.130, 0.165, 1.850)
    return dict(felt=(felt, *box, 0.0014, 1900), band=(band, (-0.100, -0.130, 1.675), (0.100, 0.125, 1.765), 0.0011, 420), stalk=(stalk, (top[0] - 0.007, top[1] - 0.006, high - 0.008), (top[0] + 0.006, top[1] + 0.008, high + 0.012), 0.0007, 30))


def torch_spots(skull):
    """Where a head torch's lamp and battery sit: on the band, before the forehead and at the back."""
    spots = []
    for way in (1, -1):
        y = -0.1 * way
        for _ in range(3):
            q = skull.meet((0, -0.25 * way, TORCH(np.array((0, y, 0)))), (0, way, 0))
            y = q[1]
        spots.append(q)
    return spots


def torch(skull):
    F, B = torch_spots(skull)
    L, P = F + (0, -0.0225, 0.0010), B + (0, 0.0160, 0.0)
    line = lambda p: -TORCH(p)                                           # noqa: E731  (over the band's middle)
    layer = lambda p, at, half: np.abs(skull(p) - at) - half             # noqa: E731
    def band(p):
        return smax(layer(p, 0.0046, 0.0012), np.abs(line(p)) - 0.0125 - 0.0004 * waves(p, 0.03, 31), 0.0008)
    def strap(p):
        return smax(smax(layer(p, 0.0050, 0.0011), np.abs(p[..., 0] - 0.0012 * waves(p, 0.08, 32)) - 0.0095, 0.0008), 0.006 - line(p), 0.001)
    def plate(p):
        return smax(layer(p, 0.0078, 0.0024), sdf.box(p, F, np.array((0.0270, 0.030, 0.0140)), 0.004), 0.001)
    def case(p):
        q = p - L
        body = sdf.box(p, L, np.array((0.0235, 0.0115, 0.0150)), 0.0050)
        fins = np.abs((q[..., 0] / 0.0048 + 0.5) % 1 - 0.5) * 0.0048 - 0.0009
        body = smax(body, -smax(smax(fins, 0.0128 - q[..., 2], 0.0004), np.abs(q[..., 0]) - 0.0155, 0.0004), 0.0006)        # (cooling fins along the top)
        ring = smax(np.hypot(q[..., 0], q[..., 2]) - 0.0133, np.abs(q[..., 1] + 0.0120) - 0.0040, 0.0010)
        dish = smax(np.hypot(q[..., 0], q[..., 2]) - 0.0110, q[..., 1] + 0.0118, 0.0006)
        arms = smax(smax(np.abs(np.abs(q[..., 0]) - 0.0255) - 0.0016, np.hypot(q[..., 1] - 0.0040, q[..., 2]) - 0.0068, 0.0008), -0.03 - q[..., 1], 0.001)
        knob = smax(np.hypot(q[..., 0] - 0.013, q[..., 1] - 0.001) - 0.0042, np.abs(q[..., 2] - 0.0160) - 0.0016, 0.0008)
        return smin(smin(smax(smin(body, ring, 0.0015), -dish, 0.0008), arms, 0.0008), knob, 0.0004)
    def lens(p):
        q = p - L
        return smax(np.hypot(q[..., 0], q[..., 2]) - 0.0114, np.abs(q[..., 1] + 0.0142 - 5.0 * (q[..., 0] ** 2 + q[..., 2] ** 2)) - 0.0010, 0.0004)
    def pack(p):
        box = sdf.box(p, P, np.array((0.0290, 0.0105, 0.0175)), 0.0050)
        return box + 0.0007 * bump(p[..., 1] - P[1] - 0.003, 0.0007)
    t = np.linspace(np.pi * 0.86, 0.30, 26)
    way = np.stack([np.sin(t), -np.cos(t), 0 * t], 1)
    lead = []
    for w, k in zip(way, np.sin((t - t[-1]) / (t[0] - t[-1]) * np.pi)):
        at = np.array((0, 0.004, 0)) + w * np.linspace(0.05, 0.13, 400)[:, None]
        at[:, 2] = -(TORCH(at) * -1) - 0.0040 - 0.0055 * k               # (just under the band's middle, sagging between its ends)
        lead.append(at[np.argmin(np.abs(skull(at) - 0.0078))])
    def cable(p):
        return sdf.chain(p, [(*q, 0.0016) for q in lead])
    def slides(p):
        return smax(layer(p, 0.0058, 0.0024), sdf.box(p * np.array((0, 1, 0)) + np.array((0, 0, 1)) * line(p)[..., None], np.array((0, 0.040, 0)), np.array((1, 0.0052, 0.0150)), 0.002), 0.0008)
    around_ = (-0.095, -0.125, 1.665), (0.095, 0.125, 1.755)
    return dict(band=(band, *around_, 0.0009, 420), strap=(strap, (-0.016, -0.120, 1.695), (0.016, 0.120, 1.812), 0.0008, 170), plate=(plate, F - (0.034, 0.022, 0.022), F + (0.034, 0.030, 0.022), 0.0008, 90),
                case=(case, L - (0.032, 0.022, 0.022), L + (0.032, 0.020, 0.024), 0.0006, 620), lens=(lens, L - (0.014, 0.019, 0.014), L + (0.014, -0.006, 0.014), 0.0006, 60),
                pack=(pack, P - (0.034, 0.016, 0.023), P + (0.034, 0.016, 0.023), 0.0008, 150), cable=(cable, *around_, 0.0008, 150), slides=(slides, (-0.095, 0.028, 1.670), (0.095, 0.052, 1.745), 0.0008, 110))


THINGS = dict(beanie=beanie, cap=cap, beret=beret, torch=torch)
CLOTH = dict(knit=4, crown=6, felt=0, cuff=2, band=2, strap=1)           # (sheets: how many gores their outside is laid out in)


# --------------------------------------------------------------------------- glasses: wire bent round two lenses

RIM, LENS_Z, LENS_X = 0.0222, 1.6655, 0.0330


def wires(skull):
    """[(what, points, radius, closed)] of a pair of round glasses standing on the nose and the ears."""
    clear = lambda x, r: x + skull.way(x) * np.maximum(r - skull(x), 0)[:, None]         # noqa: E731
    out, a, tip = [], np.linspace(0, 2 * np.pi, 97)[:-1], np.radians(8)
    ring = lambda s, y: np.stack([s * (LENS_X + RIM * np.cos(a)), y - RIM * np.sin(a) * np.sin(tip), LENS_Z + RIM * np.sin(a) * np.cos(tip)], 1)        # noqa: E731
    y = max(v for v in np.arange(-0.130, -0.095, 0.0004) if min(skull(ring(s, v)).min() for s in (1, -1)) > 0.0022)
    curve = lambda x, r, m: _curve(clear(np.array(x, float), r), m)                        # noqa: E731
    for s in (1, -1):
        out.append(("rim", ring(s, y), 0.00105, True))
        side = np.array((s * (LENS_X + RIM), y, LENS_Z + 0.006))
        out.append(("hinge", _curve(np.array((side + (-s * 0.0008, 0, 0), side + (s * 0.0040, 0.0004, 0.0008), side + (s * 0.0058, 0.0050, 0.0010))), 7), 0.0016, False))
        start = side + (s * 0.0058, 0.0045, 0.0010)
        # along the temple, over the ear between its rim and the skull, down behind it
        top = skull.meet((s * 0.0735, 0.004, 1.72), (0, 0, -1)) + (0, 0, 0.0012)
        run = [start + (top - start) * t + (s * 0.0045 * np.sin(np.pi * t), 0, 0) for t in np.linspace(0, 1, 6)]
        back = [(s * 0.0728, 0.0180, top[2] - 0.0085), (s * 0.0695, 0.0265, top[2] - 0.0220), (s * 0.0660, 0.0290, top[2] - 0.0340)]
        line = np.array([*run, *back], float)
        line[1:] = clear(line[1:], 0.0012)
        out += [("temple", _curve(line[:6], 40), 0.00095, False), ("tip", _curve(line, 90)[50:], 0.0016, False)]
        pad = skull.meet((s * 0.030, -0.1010, LENS_Z - 0.0075), (-s, 0, 0)) + (s * 0.0014, 0, 0)
        out.append(("arm", _curve(np.array((ring(s, y)[52], pad + (s * 0.0038, -0.0035, 0.0010), pad + (s * 0.0010, 0, 0))), 10), 0.0006, False))
        out.append(("pad", pad + np.outer(np.linspace(-1, 1, 9), (s * 0.0004, 0.0012, 0.0052)), 0.0020, False))
    high = 0.0065
    ends = [ring(s, y)[int(round((np.pi - np.arcsin(high / RIM)) / (2 * np.pi) * 96))] for s in (1, -1)]
    crest = skull.meet((0, -0.2, LENS_Z + high + 0.0030), (0, 1, 0)) - (0, 0.0022, 0)
    crest[1] = min(crest[1], y - 0.0008)
    out.append(("bridge", _curve(np.array((ends[0], ends[0] * 0.55 + crest * 0.45 + (0, 0, 0.0008), crest, ends[1] * 0.55 + crest * 0.45 + (0, 0, 0.0008), ends[1])), 33), 0.00115, False))
    return out


def _curve(x, m):
    """A smooth line through points, m of them, evenly spaced."""
    x = np.asarray(x, float)
    y = np.vstack([2 * x[0] - x[1], x, 2 * x[-1] - x[-2]])
    t = np.linspace(0, len(x) - 1 - 1e-6, 400)
    i = t.astype(int)
    f = (t - i)[:, None]
    a, b, c, d = y[i], y[i + 1], y[i + 2], y[i + 3]
    q = 0.5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f ** 2 + (3 * b - a - 3 * c + d) * f ** 3)
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
    return np.stack([np.interp(np.linspace(0, s[-1], m), s, q[:, k]) for k in range(3)], 1)


def swept(what, x, r, closed, rings, sides):
    """A round wire along points: (points, faces, which panel each face lies on)."""
    at = np.linspace(0, len(x), rings, endpoint=False) if closed else np.linspace(0, len(x) - 1, rings)
    y = np.vstack([x, x[:1]]) if closed else x
    x = np.stack([np.interp(at, np.arange(len(y)), y[:, k]) for k in range(3)], 1)
    way = unit(np.roll(x, -1, 0) - np.roll(x, 1, 0)) if closed else unit(np.gradient(x, axis=0))
    up = np.cross(way, (0, 1.0, 0)) if what in ("rim", "bridge") else np.cross(way, (1.0, 0.05, 0))
    u = unit(up)
    v = np.cross(way, u)
    a = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    fat = np.full(rings, r)
    flat = (1.0, 1.0)
    if what == "pad":
        fat, flat = r * np.sqrt(np.maximum(1 - np.linspace(-0.98, 0.98, rings) ** 2, 0.02)), (1.35, 0.55)
    if what in ("tip", "temple", "arm", "hinge"):
        fat = fat * (1 - 0.5 * (np.arange(rings) == rings - 1))
    p = x[:, None] + fat[:, None, None] * (np.cos(a)[None, :, None] * u[:, None] * flat[0] + np.sin(a)[None, :, None] * v[:, None] * flat[1])
    faces, panel = [], []
    for i in range(rings if closed else rings - 1):
        for j in range(sides):
            k, m = (i + 1) % rings, (j + 1) % sides
            faces.append((i * sides + j, i * sides + m, k * sides + m, k * sides + j))
            panel.append(int(j * 2 >= sides) + (2 * (i * 4 // rings) if closed else 0))
    if not closed:
        faces += [tuple(range(sides))[::-1], tuple(range((rings - 1) * sides, rings * sides))]
        panel += [0, 0]
    return p.reshape(-1, 3), faces, panel


COARSE = dict(rim=(30, 6), hinge=(4, 6), temple=(6, 5), tip=(10, 6), arm=(4, 4), pad=(5, 6), bridge=(9, 6))
KINDS = list(COARSE)


def wired(parts, name, fine):
    import bmesh
    import bpy

    import sew
    v, f, kind, panel, count = [], [], [], [], 0
    for i, (what, x, r, closed) in enumerate(parts):
        rings, sides = (n * fine for n in COARSE[what])
        p, q, on = swept(what, x, r, closed, rings, sides)
        f += [tuple(k + count for k in a) for a in q]
        v.append(p)
        kind += [KINDS.index(what)] * len(p)
        panel += [i * 10 + k for k in on]
        count += len(p)
    me = bpy.data.meshes.new(name)
    me.from_pydata(np.concatenate(v).tolist(), [], f)
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    sew.keep(o, "piece", np.array(kind, float))
    a = me.attributes.new("panel", "FLOAT", "FACE")
    a.data.foreach_set("value", np.array(panel, np.float32))
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    sew.keep(o, "inner", np.zeros(count))
    sew.keep(o, "cut", sew.points(o))
    return o


# --------------------------------------------------------------------------- made

def sheet(o, skull, below):
    """The side of a hat's sheet that lies to the head ("inner"), and the light mesh's faces of it that no one can see."""
    import game
    import sew
    x = sew.points(o)
    sew.keep(o, "inner", ((game.normals(o) * skull.way(x)).sum(1) < -0.35).astype(float))


def unseen(lo, skull, below, deep=0.012):
    """Off with the inside of a hat farther in than one can look."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(lo.data)
    bm.normal_update()
    c = np.array([f.calc_center_median()[:] for f in bm.faces])
    n = np.array([f.normal[:] for f in bm.faces])
    off = ((n * skull.way(c)).sum(1) < -0.35) & (below(c) < -deep) & (skull(c) < 0.006)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.nonzero(off)[0]], context="FACES")
    bm.to_mesh(lo.data)
    bm.free()


def made(item, skull, face):
    """(the game's mesh, unwrapped; the dense ones)."""
    import bpy

    import game
    import sew
    if item == "glasses":
        parts = wires(face)
        lo, hi = wired(parts, "gear", 1), wired(parts, "dense", 4)
        sew.keep(hi, "crest", np.zeros(len(hi.data.vertices)))
        panel = np.empty(len(lo.data.polygons), np.float32)
        lo.data.attributes["panel"].data.foreach_get("value", panel)
        game.unwrap(lo, panel.round().astype(int), 512)
        return lo, [hi]
    dense, light = [], []
    below = BELOW.get(item, TORCH)
    for k, (name, (f, lo, hi, cell, tris)) in enumerate(THINGS[item](skull).items()):
        o = sdf.mesh(name, f, lo, hi, cell)
        sew.keep(o, "piece", np.full(len(o.data.vertices), float(k)))
        sew.keep(o, "cut", sew.points(o))
        sew.keep(o, "crest", game.crest(o, 12))
        sheet(o, skull, below)
        dense.append(o)
        c = game.thin(o, name + "_lo", tris)
        if name in CLOTH and item != "torch":
            unseen(c, skull, below)
        light.append(c)
        print("HATS", item, name, len(o.data.vertices), "→", len(c.data.polygons), flush=True)
    names = list(THINGS[item](skull))
    bpy.ops.object.select_all(action="DESELECT")
    for o in light:
        o.select_set(True)
    bpy.context.view_layer.objects.active = light[0]
    bpy.ops.object.join()
    lo = light[0]
    lo.name = lo.data.name = "gear"
    f = np.array([list(p.vertices) for p in lo.data.polygons])
    x = sew.points(lo)[f].mean(1)
    n = np.empty(len(f) * 3)
    lo.data.polygons.foreach_get("normal", n)
    n = n.reshape(-1, 3)
    kind = game.number(lo, "piece")[f].mean(1).round().astype(int)
    facing = (n * skull.way(x)).sum(1)
    a = round_(x)
    panel, weight = np.zeros(len(f), int), np.ones(len(f))
    for k, name in enumerate(names):
        on = kind == k
        boxed = np.argmax(np.abs(n), 1) * 2 + (n[np.arange(len(n)), np.argmax(np.abs(n), 1)] > 0)
        if name == "felt":
            up = n @ sdf.rot_y(-0.35)                                    # (its bag's upper side; what lies next to the hair; its underside, in four)
            side = np.where(skull(x) < INSIDE + 0.0012, 0, np.where(up[:, 2] > 0.55, 1, 2 + (a > 0) + 2 * (np.abs(a) > np.pi / 2)))
        elif name in ("bill",):
            side = np.where(n[:, 2] > 0, 1, 2)
        elif name in CLOTH:
            gore = np.floor((a / (2 * np.pi) + 0.5) * CLOTH[name] - 1e-6)
            side = np.where(facing < -0.35, 0, np.where(facing > 0.35, 1 + gore, 0)).astype(int)
        elif name == "cable":
            side = (n[:, 2] > 0).astype(int)
        elif name == "slides":
            side = boxed + 10 * (x[:, 0] > 0)
        else:
            side = boxed
        panel = np.where(on, k * 100 + side, panel)
        weight = np.where(on & (facing < -0.35), 0.35, weight)
    slit = lambda i, j: (np.abs(a[i] - a[j]) > np.pi) & (kind[i] == kind[j])                                    # noqa: E731
    if item in ("beanie", "cap", "beret"):                                # (a band's inside is a ring: cut at the back, and at the sides)
        ring = facing < 0.35
        slit = lambda i, j: ((np.abs(a[i] - a[j]) > np.pi) | (ring[i] & ring[j] & (np.floor(a[i] / (np.pi / 2)) != np.floor(a[j] / (np.pi / 2))))) & (kind[i] == kind[j])        # noqa: E731
    game.unwrap(lo, panel, 1024, slit=slit, weight=weight)
    return lo, dense


def main():
    import bpy

    import game
    import hair
    folder, *items = sys.argv[sys.argv.index("--") + 1:]
    folder = os.path.abspath(folder)
    for item in items:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        with bpy.data.libraries.load(os.path.join(folder, "head.blend")) as (_, here):
            here.objects = ["skin"]
        head = hair.Head(here.objects[0])
        plain = Skull(head, True) if item != "glasses" else None
        lo, dense = made(item, plain, Skull(head, False) if item == "glasses" else None)
        game.shade(dense, [])
        game.write(os.path.join(folder, item + ".npz"), lo, dense, "co")
        for o in dense:
            bpy.data.objects.remove(o)
        game.weigh(lo, {"head": np.ones(len(lo.data.vertices))})
        lo.data.calc_loop_triangles()
        print("HATS", item, len(lo.data.loop_triangles), "triangles", flush=True)
        game.store(folder, item, {"Outfit": lo})


if __name__ == "__main__":
    main()
