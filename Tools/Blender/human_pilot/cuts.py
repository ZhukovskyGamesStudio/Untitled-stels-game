"""The hairstyles that grow from the scalp — those that hang by falls.py, messy by hair.py, the rest here —, each under the hats; the beard.

  crop   a textured crop: a finger long on top, combed forward, down to the skin at the sides
  buzz   clippers all over
  bun, neatbun, highbun, topknot, frontbun   everything drawn into a knot, each at its own height, wisps at the temples and the nape
  loops, pineapple, mohawk                   two knots; curls standing in a bunch on the crown; a crest over clipped sides
  beard  a full one, trimmed with scissors, two fingers long at the chin

A hat does not cut hair away, it presses it: under the lining it lies flat, out from under the edge it comes as the style goes
on, the fuller the farther down. What no one can see under the hat is left out.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/cuts.py -- <trial folder> <style[@hat|@beret|@beanie|@cap]> …
Reads <trial>/head.blend; writes <trial>/items/<style>.blend."""
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import falls  # noqa: E402
import game  # noqa: E402
import hair  # noqa: E402
from hair import cap, close, edge, grow, hairline, nape, strips  # noqa: E402
from maths import step, unit  # noqa: E402
from under import Hat, pressed  # noqa: E402

LOCKS = [f"lock{i}" for i in range(6)]
HATS = ("beret", "beanie", "cap")


def crop(head):
    inside = lambda soft: (lambda p: step(hairline(p) - 0.006, 0.0, soft))                 # noqa: E731
    rng = np.random.default_rng(3)
    top = lambda p: step(p[:, 2], 1.690, 1.738)                          # noqa: E731
    long = lambda p: 0.013 + 0.026 * top(p)                              # noqa: E731
    def comb(p, n):
        way = hair.comb(p, n) + np.array((0.45, -0.75, 0.0)) * (top(p) * step(-p[:, 1], -0.05, 0.05))[:, None]
        return unit(way - n * (way * n).sum(1, keepdims=True))
    parts = []
    p, n = head.scatter(330, inside(0.006), 11)
    parts.append((grow(head, p, n, long(p) * 0.8, 0.1, np.full(len(p), 0.0022), 21, steps=3, own=0.25, comb=comb), np.full(len(p), 0.015), 0.85, LOCKS, np.full(len(p), 0.45), 0.05, head, 31))
    p, n = head.scatter(620, lambda q: inside(0.010)(q) * (0.45 + 0.55 * top(q)), 12)
    parts.append((grow(head, p, n, long(p) * rng.uniform(0.75, 1.2, len(p)), 0.75, rng.uniform(0.003, 0.004, len(p)) + 0.007 * top(p) * rng.uniform(0.4, 1.2, len(p)), 22, steps=4, locks=110, own=0.45, comb=comb),
                  rng.uniform(0.007, 0.011, len(p)), 0.75, LOCKS, rng.uniform(0.62, 0.98, len(p)), 0.25, head, 32))
    p, n = head.scatter(110, inside(0.015), 14)
    parts.append((grow(head, p, n, long(p) * rng.uniform(0.8, 1.3, len(p)), 1.2, 0.004 + 0.010 * top(p), 24, steps=4, own=0.8, curl=0.3, droop=0.1, comb=comb), rng.uniform(0.008, 0.013, len(p)), 1.0, ["loose0", "loose1"],
                  np.ones(len(p)), 0.5, head, 34))
    low = lambda q: step(hairline(q), 0.001, 0.003) * (1 - top(q))      # noqa: E731
    p, n = head.scatter(330, low, 15)
    return parts, [*edge(head, 7), *close(head, p, n, 5), *nape(head), cap(head, lambda q: hairline(q) - 0.009 - 0.020 * (1 - top(q)), 0.42)]


def buzz(head):
    p, n = head.scatter(640, lambda q: step(hairline(q), 0.002, 0.010), 11)
    q, m = head.scatter(420, lambda q: step(hairline(q), 0.020, 0.050), 12)
    return [], [*edge(head, 7), *close(head, p, n, 5), *close(head, q, m, 6, off=0.0026, shade=(0.75, 1.0)), cap(head, lambda q: hairline(q) - 0.070 - 0.020 * step(1.70 - q[:, 2], 0.0, 0.06), 0.80)]


def knot_at(head, up, off=0.011, x=0.0):
    """Where a knot sits: seen from the middle of the skull `up` degrees up behind him (90: on the crown, more: before it), `x` to a side."""
    way = np.array((0.0, np.cos(np.radians(up)), np.sin(np.radians(up))))
    at, n = head.tree.ray_cast(Vector(hair.SKULL + way * 0.3 + (x, 0, 0)), Vector(-way))[:2]
    return np.array(at) + np.array(n) * off


def drawn(head, knots):
    """Everything drawn tight to the nearest knot: (cards to be, what lies on the skin)."""
    rng, knots = np.random.default_rng(4), np.asarray(knots)
    own = lambda p: knots[np.argmin(((p[:, None] - knots[None]) ** 2).sum(-1), 1)]                      # noqa: E731
    inside = lambda soft: (lambda p: step(hairline(p), 0.0015, soft))    # noqa: E731
    def comb(p, n):                                                      # (straight to the knot)
        way = own(p) - p
        return unit(way - n * (way * n).sum(1, keepdims=True))
    reach = lambda p: np.linalg.norm(own(p) - p, axis=1)                   # noqa: E731
    parts = []
    # (flat on the head from the very hairline on, and the locks over it; combed as these are they shine as these do: an x of 0 is for what lies
    # under the hair, Hair.shader)
    FLAT = (0.02, 0.62)
    p, n = head.scatter(360, lambda q: step(hairline(q), 0.004, 0.012) * step(reach(q), 0.030, 0.045), 11)
    under = [hair.laid(head, p, n, comb(p, n) + rng.normal(0, 0.05, p.shape), np.clip(reach(p) - 0.010, 0.02, rng.uniform(0.042, 0.060, len(p))), rng.uniform(0.016, 0.021, len(p)), LOCKS, 0.0019, FLAT, along=5, across=3, start=0.0)]
    line = lambda q: step(hairline(q), -0.004, 0.0) * (1 - step(hairline(q), 0.006, 0.012)) * (1 - step(q[:, 1], 0.03, 0.05))               # noqa: E731
    for count, off, seed in ((150, 0.0010, 16), (150, 0.0024, 17)):      # (single hairs where it begins, no blunt roots)
        q, m = head.scatter(count, line, seed)
        under.append(hair.laid(head, q, m, comb(q, m) + rng.normal(0, 0.12, q.shape), rng.uniform(0.026, 0.042, len(q)), rng.uniform(0.012, 0.017, len(q)), ["loose0", "loose1"], off, FLAT, along=4, across=2, start=0.0))
    p, n = head.scatter(430, lambda q: inside(0.004)(q) * step(reach(q), 0.030, 0.045), 12)
    L = np.clip(reach(p) * 1.10 - 0.012, 0.03, 0.17)
    parts.append((grow(head, p, n, L, 0.12, rng.uniform(0.0032, 0.0062, len(p)), 22, steps=7, own=0.05, curl=0.03, droop=0.0, comb=comb), 0.015 * rng.uniform(0.8, 1.1, len(p)), 0.60, LOCKS, rng.uniform(0.66, 1.0, len(p)), 0.06, head, 32))
    p, n = head.scatter(46, inside(0.02), 14)                            # (hairs that came loose)
    parts.append((grow(head, p, n, reach(p) * rng.uniform(0.5, 0.9, len(p)), 0.4, rng.uniform(0.005, 0.008, len(p)), 24, own=0.15, curl=0.08, droop=0.0, comb=comb), rng.uniform(0.010, 0.016, len(p)), 1.0, ["loose0", "loose1"],
                  np.ones(len(p)), 0.4, head, 34))
    wisp = lambda q: step(hairline(q), 0.0, 0.003) * (1 - step(hairline(q), 0.006, 0.012)) * np.where(q[:, 1] < 0.03, step(np.abs(q[:, 0]), 0.045, 0.058) * (q[:, 2] > 1.655), 0.6)      # noqa: E731
    p, n = head.scatter(30, wisp, 15)
    parts.append((grow(head, p, n, rng.uniform(0.025, 0.055, len(p)), 0.5, rng.uniform(0.003, 0.006, len(p)), 25, steps=9, own=0.15, curl=0.08, droop=0.8), rng.uniform(0.006, 0.009, len(p)), 1.0, ["loose0", "loose1"],
                  np.full(len(p), 0.95), 0.3, head, 35))
    return parts, [*under, *nape(head), cap(head, lambda p: hairline(p) - 0.005, 0.34)]


def knot(head, KNOT, size=1.0, N=150, seed=5):
    """Hair wound into a ring, once round the thumb and tucked in."""
    rng, parts = np.random.default_rng(seed), []
    _, axis, _ = head.near(KNOT[None])
    axis = unit(axis[0] + (0, 0.1, 0.25))
    u = unit(np.cross(axis, (1.0, 0, 0)))
    v = np.cross(axis, u)
    K = 7
    a = rng.uniform(0, 2 * np.pi, N)[:, None] + np.linspace(0, 1, K)[None] * rng.uniform(1.3, 2.2, N)[:, None]
    b = rng.uniform(-0.45, np.pi + 0.45, N)[:, None] + np.linspace(-0.5, 0.5, K)[None] * rng.uniform(0.5, 1.3, N)[:, None]
    big, fat = size * (0.0175 + 0.0022 * np.sin(3 * a + 1)), size * (0.0150 + rng.uniform(-0.0015, 0.0022, N))[:, None]
    ring = np.cos(a)[..., None] * u + np.sin(a)[..., None] * v
    faces = ring * np.cos(b)[..., None] + axis * np.sin(b)[..., None]
    x = KNOT + axis * 0.006 + ring * big[..., None] + faces * fat[..., None]
    parts.append((x, rng.uniform(0.010, 0.015, N), 0.8, LOCKS, rng.uniform(0.55, 1.0, N), 0.15, head, 36, faces))
    M = max(N // 6, 4)
    a = rng.uniform(0, 2 * np.pi, M)[:, None] + np.linspace(0, 1, 5)[None] * rng.uniform(0.7, 1.4, M)[:, None]              # (ends that slipped out of it: they go round with it)
    b = rng.uniform(0.1, np.pi - 0.6, M)[:, None]
    ring, out = np.cos(a)[..., None] * u + np.sin(a)[..., None] * v, np.linspace(0, 1, 5)[None, :, None] ** 1.6 * rng.uniform(0.006, 0.020, M)[:, None, None]
    faces = ring * np.cos(b)[..., None] + axis * np.sin(b)[..., None]
    parts.append((KNOT + axis * 0.006 + size * (ring * 0.0175 + faces * (0.0155 + out)), np.full(M, 0.010), 1.0, ["loose0", "loose1"], np.ones(M), 0.3, head, 37, faces))
    return parts


def bun(head, up=None, size=1.0, brow=False):
    """`up`: where the knot is (knot_at), `size`: how much hair is in it, `brow`: a fringe left out of it."""
    at = np.array((0.0, 0.096, 1.752)) if up is None else knot_at(head, up, 0.011 * size)
    parts, under = drawn(head, [at])
    return parts + knot(head, at, size) + (falls.fringe(head, 0.008) if brow else []), under


def knots(head):
    """Small knots all over the head, the hair parted between them; two thin locks left out in front."""
    at = [knot_at(head, up, 0.004, x) for up, x in ((128, -0.036), (128, 0.036), (88, -0.050), (88, 0.050), (92, 0.0), (48, -0.048), (48, 0.048), (50, 0.0), (12, -0.036), (12, 0.036))]
    parts, under = drawn(head, at)
    return parts + [q for i, k in enumerate(at) for q in knot(head, k, 0.62, 46, 50 + i)] + falls.tendrils(head, 12), under


def pineapple(head):
    """Drawn up to the top of the head, and all the curls out of it there, down over the forehead."""
    at = knot_at(head, 104, 0.006)
    parts, under = drawn(head, [at])
    rng, N, K = np.random.default_rng(6), 330, 9
    way = rng.normal(size=(N, 3)) * (1, 1, 0.55) + (0, -0.35, 0.75)
    way = unit(way)
    t, L = np.linspace(0, 1, K)[None, :, None], rng.uniform(0.050, 0.098, N)[:, None, None]
    x = at + (way[:, None] * t - (0, 0, 0.55) * t ** 2.2) * L
    a, b = unit(np.cross(way, (0.1, 0.2, 1.0))), None
    b, turn = np.cross(way, a), t * L * 2 * np.pi / 0.036 + rng.uniform(0, 6.28, N)[:, None, None]
    x = x + (a[:, None] * np.sin(turn) + b[:, None] * np.cos(turn)) * 0.0085 * step(t, 0.05, 0.35)
    c, n, d = head.near(x.reshape(-1, 3))
    x = (x.reshape(-1, 3) + n * np.maximum(0.006 - d, 0)[:, None]).reshape(x.shape)
    parts.append((x, rng.uniform(0.013, 0.021, N), 0.85, falls.CURLS, rng.uniform(0.55, 1.0, N), 0.5, head, 41, np.repeat(unit(way + rng.normal(0, 0.5, way.shape))[:, None], K, 1)))
    return parts + falls.tendrils(head, 10, 1.60), under


def mohawk(head):
    """A crest from the forehead to the nape, stiffened into spikes; clippers beside it."""
    rng, K = np.random.default_rng(9), 7
    crest = lambda q: step(hairline(q), 0.004, 0.010) * (1 - step(np.abs(q[:, 0]), 0.017, 0.024)) * step(q[:, 2], 1.620, 1.640)                   # noqa: E731
    p, n = head.scatter(520, crest, 11)
    N = len(p)
    back = step(p[:, 1], 0.02, 0.10)[:, None]
    way = unit(n * (1.0, 1.0, 1.0) + np.array((0, 0.10, 0.45)) * (1 - back) + rng.normal(0, 0.10, (N, 3)) * (0.8, 1, 1))
    L = (0.088 - 0.030 * back[:, 0]) * rng.uniform(0.72, 1.0, N)
    t = np.linspace(0, 1, K)[None, :, None]
    x = p[:, None] - n[:, None] * 0.001 + way[:, None] * t * L[:, None, None] + np.array((0, 0.020, -0.006)) * t ** 2.2
    lead = rng.choice(N, 34, replace=False)                              # (hair stiff with whatever it was holds together in spikes)
    near = lead[np.argmin(((p[:, None] - p[lead][None]) ** 2).sum(-1), 1)]
    x = x + (x[near] - x) * t ** 1.2 * rng.uniform(0.70, 0.96, (N, 1, 1))
    face = unit(np.stack([np.sign(p[:, 0] + rng.normal(0, 0.008, N)), rng.normal(0, 0.5, N), rng.normal(0, 0.2, N)], 1))
    parts = [(x, rng.uniform(0.012, 0.018, N), 0.35, LOCKS, rng.uniform(0.55, 1.0, N), 0.2, head, 31, np.repeat(face[:, None], K, 1))]
    q, m = head.scatter(640, lambda q: step(hairline(q), 0.002, 0.010), 12)
    return parts, [*edge(head, 7), *close(head, q, m, 5), cap(head, lambda q: np.minimum(hairline(q) - 0.008, 0.022 - np.abs(q[:, 0])), 0.42)]



def beard(head):
    """A full beard a few months old, trimmed with scissors: short on the cheeks, two fingers long at the chin, a moustache combed
    aside over the lip. Coarse, springy hair: every lock its own way."""
    rng = np.random.default_rng(9)
    chin = lambda p: step(-p[:, 1], 0.045, 0.095) * step(1.600 - p[:, 2], 0.0, 0.025)                    # noqa: E731
    lip = lambda p: step(p[:, 2], 1.6055, 1.6085) * step(0.038 - np.abs(p[:, 0]), 0, 0.010) * step(1.6240 - 0.10 * np.abs(p[:, 0]) - p[:, 2], 0, 0.004) * (p[:, 1] < -0.07)              # noqa: E731
    all_ = lambda p: np.maximum(step(hair.bearded(p), 0.10, 0.75), lip(p))                                # noqa: E731
    def comb(p, n):
        side = np.sign(p[:, 0] + 1e-6)
        way = np.stack([side * (0.10 - 0.55 * chin(p) * step(np.abs(p[:, 0]), 0.0, 0.03)), -0.45 + 0 * side, -1.0 + 0 * side], 1)
        way = way + lip(p)[:, None] * np.stack([side * 1.5, 0.35 + 0 * side, 0.15 + 0 * side], 1)
        return unit(way - n * (way * n).sum(1, keepdims=True))
    free = lambda q: np.ones(len(q))                                     # noqa: E731
    grown = lambda lo, hi: (lambda q: step(all_(q), lo, hi))             # noqa: E731
    long = lambda p: 0.014 + 0.018 * chin(p)                             # noqa: E731
    parts = []
    p, n = head.scatter(300, grown(0.25, 0.6), 11)
    parts.append((grow(head, p, n, long(p) * 0.75, 0.3, np.full(len(p), 0.0022), 21, steps=3, own=0.35, comb=comb, worn=free), np.full(len(p), 0.012), 0.9, LOCKS, np.full(len(p), 0.45), 0.1, head, 31))
    p, n = head.scatter(700, grown(0.35, 0.8), 12)
    parts.append((grow(head, p, n, long(p) * rng.uniform(0.7, 1.2, len(p)), 0.35 + 0.3 * chin(p), 0.0028 + (0.0014 + 0.008 * chin(p)) * rng.uniform(0.2, 1.2, len(p)), 22, steps=4, locks=150, own=0.30, curl=0.25, comb=comb, worn=free),
                  rng.uniform(0.0040, 0.0060, len(p)) + 0.0025 * chin(p), 0.8, [*LOCKS, "wave0", "wave1"], rng.uniform(0.60, 1.0, len(p)), 0.35, head, 32))
    p, n = head.scatter(150, grown(0.3, 0.7), 14)
    parts.append((grow(head, p, n, long(p) * rng.uniform(0.9, 1.35, len(p)), 1.0, 0.005 + 0.008 * chin(p), 24, steps=4, own=0.9, curl=0.5, comb=comb, worn=free), rng.uniform(0.007, 0.011, len(p)), 1.0, ["loose0", "loose1"],
                  np.ones(len(p)), 0.6, head, 34))
    # the moustache: from under the nose down over the lip's edge, parted in its middle, longer to the corners
    def aside(p, n):
        way = np.stack([np.tanh(p[:, 0] / 0.006) * 0.75, 0 * p[:, 0] - 0.10, 0 * p[:, 0] - 1.0], 1)
        return unit(way - n * (way * n).sum(1, keepdims=True))
    p, n = head.scatter(210, lip, 16)
    far = step(np.abs(p[:, 0]), 0.004, 0.026)
    parts.append((grow(head, p, n, np.clip((p[:, 2] - 1.6035) * 1.25, 0.006, 0.020) + 0.006 * far, 0.35, rng.uniform(0.0020, 0.0052, len(p)), 26, steps=4, locks=34, own=0.16, curl=0.10, comb=aside, worn=free),
                  rng.uniform(0.0042, 0.0062, len(p)), 0.75, LOCKS, rng.uniform(0.60, 1.0, len(p)), 0.25, head, 36))
    q, m = head.scatter(230, hair.bearded, 51)
    down = np.array((0, 0, -1.0)) + rng.normal(0, 0.25, q.shape)
    half = rng.uniform(0.0088, 0.0100, len(q))
    off_lips = lambda q: grown(0.60, 0.95)(q) * step(np.hypot(q[:, 0] / 0.040, (q[:, 2] - 1.5990) / 0.021), 0.95, 1.1)        # noqa: E731
    p, n = head.scatter(150, off_lips, 15)
    return parts, [*close(head, p, n, 5, comb=comb), hair.laid(head, q, m, down, 2 * half, 2 * half, ["patch", "patch2"], 0.0006, (0, 0.6))]


CUTS = {"messy": hair.messy, "beard": beard, "crop": crop, "buzz": buzz, "bun": bun, "neatbun": lambda head: bun(head, 8, 1.05), "highbun": lambda head: bun(head, 74, 1.25),
        "topknot": lambda head: bun(head, 86, 1.1, True), "frontbun": lambda head: bun(head, 116, 1.05), "loops": knots, "pineapple": pineapple, "mohawk": mohawk}
SHEEN = {"buzz": 0.30, "beard": 0.45, "crop": 0.65}             # (clipped hairs stand every way and have little shine together: with all of it a cropped head was a plastic cap)


def main():
    folder = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    for name in sys.argv[sys.argv.index("--") + 2:]:
        style, _, under = name.partition("@")
        bpy.ops.wm.read_factory_settings(use_empty=True)
        with bpy.data.libraries.load(os.path.join(folder, "head.blend")) as (there, here):
            here.objects = ["skin"]
        head = hair.Head(here.objects[0])
        hat = Hat(HATS if under == "hat" else [under], head) if under else None
        cards, laid = falls.hanging(head, style) if style in falls.FALLS else CUTS[style](head)
        arrays = ([tuple(strips(cards))] if cards else []) + laid
        if hat:
            arrays = [a for a in (pressed(hat, tuple(a)) for a in arrays) if len(a[1])]
        v, *rest = hair.joined(arrays)
        if style in falls.FALLS:                                         # (what hangs; what lies on the neck's skin stays there, under a collar)
            hangs = len(arrays[0][0])
            v = np.concatenate([falls.laid(head, v[:hangs]), v[hangs:]])
        o = hair.mesh("hair", (v, *rest), head, weights=falls.weigher(head) if style in falls.FALLS else None)
        o["sheen"] = SHEEN.get(style, 1.0)
        game.store(folder, name, {"Hair": o})
        print("GROOM", name, sum(len(q.vertices) - 2 for q in o.data.polygons), "triangles", flush=True)


if __name__ == "__main__":
    main()
