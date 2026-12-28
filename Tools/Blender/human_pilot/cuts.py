"""The hairstyles cut short enough to lie or stand on the head, and what makes any hairstyle's file. (What hangs: falls.py; what is tied,
braided or frizzy: tied.py; the beard: beards.py; how a hairdo is laid of its hairs: grown.py.)

  messy     months without a barber, pushed to one side         tousled  the same a year on, waves down to the jaw
  curls     a mop of curls down to the jaw
  crop      a finger long on top, combed forward; clipped sides  chopped  a choppy fringe, longer before the ears and at the nape
  close     a clipper's longest comb all over                    buzz     its shortest one
  fade      curls on top, the sides clipped down to the skin
  undercut  the long top combed back over clipped sides, two locks fallen out of it
  quiff     the front rolled up and back                         flames   locks that stand up and lick over
  halves    short on top, down to the collar behind              forelock the long top swept over one eye

A hat does not cut hair away, it presses it: under the lining it lies flat, out from under the edge it comes as the style goes
on, the fuller the farther down. What no one can see under the hat is left out.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/cuts.py -- <trial folder> <style[@hat|@beret|@beanie|@cap]> …
Reads <trial>/head.blend and maps/locks.png; writes <trial>/items/<style>.blend."""
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import beards  # noqa: E402
import falls  # noqa: E402
import game  # noqa: E402
import grown  # noqa: E402
import hair  # noqa: E402
import tied  # noqa: E402
from grown import Mane, clipped, coat, edge, felt, inside, tangent, under  # noqa: E402
from hair import WHORL, hairline  # noqa: E402
from maths import step, unit  # noqa: E402
from under import Hat  # noqa: E402

HATS = ("beret", "beanie", "cap")


def top(lo, hi):
    return lambda q: step(q[:, 2], lo, hi)


def behind(q):
    return step(q[:, 1], 0.010, 0.050)


def before(q):
    return step(-q[:, 1], 0.020, 0.070)


def napes(q):
    """1 where hair grows out short on the neck."""
    return behind(q) * (1 - step(hairline(q), 0.006, 0.050)) * (1 - step(q[:, 2], 1.68, 1.745))


def pushed(*way):
    """hair.comb, and the hair of the top pushed that way besides."""
    def flow(p, n):
        return hair.comb(p, n) + np.array(way) * (step(p[:, 2], 1.690, 1.738) * step(-p[:, 1], -0.05, 0.05))[:, None]
    return flow


def out_of(centre, down=0.45):
    """From one place on the crown to every side, and down."""
    return lambda p, n: tangent(unit(tangent(p - np.array(centre), n)) + np.array((0, 0, -down)), n)


def about_the_whorl(q, stray):
    """Curly hair lies every way where it begins to part: combed to all sides alike it left a crater there, the hair round it standing up in a tuft."""
    return stray + 1.6 * (1 - step(np.linalg.norm(q - WHORL + (0, 0.012, 0), axis=1), 0.045, 0.095))


def messy(head):
    up = top(1.68, 1.745)
    long_ = lambda q: 0.042 + 0.030 * up(q) - 0.026 * napes(q)           # noqa: E731
    high = lambda q: 0.0072 + 0.0085 * up(q) - 0.0058 * napes(q)         # noqa: E731
    m = Mane.combed(head, 150, inside(-0.001, 0.004), hair.comb, long_, high, 11, stray=lambda q: 0.32 - 0.20 * napes(q), worn=hair.worn)
    return [felt(head, lambda q: hairline(q) - 0.011), under(head, hair.comb), *coat(m), *edge(head, hair.comb, lambda q: 0.55 * long_(q), lambda q: 0.30 * high(q))]


def curls(head):
    up, side = top(1.70, 1.76), lambda q: step(np.abs(q[:, 0]), 0.045, 0.070)
    flow = out_of(WHORL - (0, 0.020, 0))
    front = lambda q: step(-q[:, 1], 0.040, 0.075)                       # noqa: E731
    long_ = lambda q: np.minimum(0.082 + 0.010 * up(q) - 0.029 * front(q) * step(-np.abs(q[:, 0]), -0.050, -0.030), np.maximum(q[:, 2] - 1.538, 0.030))      # (over the collars)      # noqa: E731
    high = lambda q: 0.020 + 0.010 * up(q) - 0.004 * front(q) + 0.006 * side(q)                          # noqa: E731
    m = Mane.combed(head, 170, inside(0.000, 0.004), flow, long_, high, 11, stray=lambda q: about_the_whorl(q, 0.50), sink=0.25, soon=0.30, leaves=lambda q, n: (q[:, 2] < 1.690) & (q[:, 1] > -0.070))
    return [felt(head, lambda q: hairline(q) - 0.010), under(head, flow, 170), *falls.over_collars(head, grown.levelled(head, coat(m, kind="curl", layers=CURLY), up, lambda q: 0.004 + 1.15 * high(q))),
            *edge(head, flow, lambda q: 0.026 + 0 * q[:, 0], lambda q: 0.004 + 0 * q[:, 0], "beard", 1.05, stray=0.6, worn=None, gather=0.1)]


CURLY = dict(
    full=dict(count=210, ground=(0.004, 0.012), wide=(0.022, 0.027), gather=0.20, share=(0.50, 0.80), points=6, own=0.08, out=-0.008, roll=0.35),
    half=dict(count=400, ground=(0.002, 0.009), wide=(0.018, 0.023), gather=0.35, bulge=0.004, points=7, own=0.12, roll=0.45),
    thin=dict(count=430, ground=(0.001, 0.007), wide=(0.014, 0.018), gather=0.40, out=0.004, bulge=0.004, share=(0.65, 1.0), points=7, own=0.16, roll=0.6),
    few=dict(count=170, ground=(0.001, 0.008), wide=(0.009, 0.012), gather=0.15, out=0.006, bulge=0.003, share=(0.6, 1.0), points=7, own=0.22, roll=0.8, free=0.5))


def crop(head):
    up, flow = top(1.690, 1.738), pushed(0.35, -0.75, 0.0)
    long_ = lambda q: 0.010 + 0.027 * up(q)                              # noqa: E731
    high = lambda q: 0.0022 + 0.0080 * up(q)                             # noqa: E731
    m = Mane.combed(head, 230, inside(0.000, 0.004), flow, long_, high, 11, stray=0.42, sink=0.05, soon=0.8, worn=hair.worn)
    return [felt(head, lambda q: hairline(q) - 0.009 - 0.020 * (1 - up(q))), under(head, flow), *clipped(head, lambda q: inside(0.001, 0.004)(q) * (1 - 0.9 * up(q)), flow, 0.008),
            *coat(m, lambda q: 0.12 + 0.88 * up(q), full=dict(count=190, out=-0.002), half=dict(points=5, gather=0.7, blunt=(0.0, 0.25)), thin=dict(points=5, gather=0.8), few=dict(points=5)),
            *edge(head, flow, lambda q: 0.7 * long_(q) + 0.004, lambda q: 0.35 * high(q))]


def close(head):
    up, flow = top(1.680, 1.740), pushed(0.15, -0.60, 0.0)
    long_ = lambda q: 0.010 + 0.010 * up(q)                              # noqa: E731
    high = lambda q: 0.0018 + 0.0030 * up(q)                             # noqa: E731
    m = Mane.combed(head, 260, inside(0.000, 0.004), flow, long_, high, 11, stray=0.20, sink=0.0, soon=0.9, worn=hair.worn)
    return [felt(head, lambda q: hairline(q) - 0.010 - 0.010 * (1 - up(q))), under(head, flow, 260), *clipped(head, lambda q: inside(0.001, 0.004)(q) * (1 - 0.7 * up(q)), flow, 0.009),
            *coat(m, lambda q: 0.30 + 0.70 * up(q), full=dict(count=260, out=-0.001, wide=(0.012, 0.016), points=3), half=dict(points=3, gather=0.3, wide=(0.009, 0.012)), thin=dict(count=620, points=4, gather=0.35, out=0.0006, bulge=0.0006), few=dict(count=200, points=4, out=0.0010, bulge=0.0)),
            *edge(head, flow, long_, lambda q: 0.35 * high(q))]


def buzz(head):
    on = inside(0.000, 0.006)
    return [felt(head, lambda q: hairline(q) - 0.030), under(head, hair.comb, 300, behind=0.004), *clipped(head, on, hair.comb, 0.005, 51, 1000),
            *edge(head, hair.comb, lambda q: 0.007 + 0 * q[:, 0], lambda q: 0.0010 + 0 * q[:, 0], "beard", 0.9, stray=0.25)]


def fade(head):
    up, flow = top(1.716, 1.732), out_of(WHORL - (0, 0.030, 0), 0.0)
    crown = lambda q: inside(0.002, 0.007)(q) * up(q)                    # noqa: E731
    long_ = lambda q: 0.046 + 0 * q[:, 0]                                # noqa: E731
    high = lambda q: 0.018 + 0.012 * before(q)                           # noqa: E731
    m = Mane.combed(head, 90, crown, flow, long_, high, 11, stray=0.9, sink=0.35, soon=0.5)
    sides = lambda q: inside(0.001, 0.006)(q) * step(q[:, 2] + 0.10 * np.abs(q[:, 1]), 1.615, 1.685)      # noqa: E731
    above = lambda q: q[:, 2] + 0.10 * np.abs(q[:, 1])                   # noqa: E731
    return [felt(head, lambda q: np.minimum(hairline(q) - 0.012, q[:, 2] - 1.684)),
            grown.patches(head, 620, lambda q: inside(-0.002, 0.006)(q) * step(above(q), 1.568, 1.594) * (1 - step(above(q), 1.655, 1.680)), hair.comb, 57, 0.0085, (0.0005, 0.0010), ("dots0",), 2, 3, long_=0.026),
            grown.patches(head, 420, lambda q: inside(0.000, 0.005)(q) * step(above(q), 1.596, 1.625) * (1 - step(above(q), 1.665, 1.690)), hair.comb, 59, 0.0085, (0.0006, 0.0011), ("dots0",), 2, 3, long_=0.026),
            grown.patches(head, 500, sides, hair.comb, 58, 0.0175, (0.0008, 0.0015), ("skin0",), 2, 3),
            *clipped(head, lambda q: sides(q) * (1 - 0.6 * up(q)), hair.comb, 0.007, count=520),
            *coat(m, up, kind="ring", layers=CURLY, full=dict(kind="curl", count=110), half=dict(count=280, wide=(0.013, 0.017)), thin=dict(count=300, wide=(0.010, 0.013)), few=dict(kind="curl", count=70)),
            *edge(head, hair.comb, lambda q: 0.008 + 0.010 * up(q), lambda q: 0.0015 + 0 * q[:, 0], "beard", stray=0.3, where=lambda q: step(q[:, 2], 1.655, 1.675))]


def chopped(head):
    up = top(1.690, 1.740)
    def flow(p, n):                                                      # (from the crown forward to the brows, the sides down before the ears)
        way = tangent(p - WHORL, n) * 6 + np.array((-0.10, -0.95, 0.0)) * (up(p) * step(-p[:, 1], -0.05, 0.02))[:, None] + np.array((0, -0.15, -0.8)) * (1 - up(p))[:, None]
        return tangent(way, n)
    ahead = lambda q: before(q) * step(-np.abs(q[:, 0]), -0.062, -0.045)                                  # noqa: E731
    temple = lambda q: step(np.abs(q[:, 0]), 0.052, 0.064) * step(-q[:, 1], 0.008, 0.030)                # noqa: E731
    long_ = lambda q: 0.050 + 0.018 * up(q) - 0.030 * napes(q) - 0.014 * ahead(q) + 0.030 * temple(q)     # noqa: E731
    high = lambda q: 0.0060 + 0.0075 * up(q) - 0.0045 * napes(q)         # noqa: E731
    m = Mane.combed(head, 190, inside(-0.001, 0.004), flow, long_, high, 11, stray=lambda q: 0.26 - 0.12 * napes(q), sink=0.10, worn=hair.worn,
                    leaves=lambda q, n: ((q[:, 1] < -0.060) & (q[:, 2] < 1.728)) | ((q[:, 1] < -0.010) & (q[:, 2] < 1.680)))
    return [felt(head, lambda q: hairline(q) - 0.011), under(head, flow), *coat(m, half=dict(blunt=(0.0, 0.12), gather=0.75), thin=dict(gather=0.8), few=dict(count=200)),
            *edge(head, flow, lambda q: 0.45 * long_(q), lambda q: 0.35 * high(q))]


def tousled(head):
    flow = lambda p, n: hair.comb(p, n) + 0.55 * out_of(WHORL)(p, n)     # noqa: E731
    up, ahead = top(1.69, 1.75), lambda q: before(q) * step(-np.abs(q[:, 0]), -0.060, -0.040)
    long_ = lambda q: np.minimum(0.098 + 0.012 * up(q) - 0.030 * ahead(q), np.maximum(q[:, 2] - 1.545, 0.030))              # noqa: E731
    high = lambda q: 0.0130 + 0.0110 * up(q)                             # noqa: E731
    m = Mane.combed(head, 130, inside(0.000, 0.004), flow, long_, high, 11, stray=0.46, sink=0.35, leaves=lambda q, n: (q[:, 2] < 1.692) & (q[:, 1] > -0.075))
    m = falls.waved(m, 0.0060, 0.062)
    return [felt(head, lambda q: hairline(q) - 0.011), under(head, flow),
            *falls.over_collars(head, coat(m, None, 0.86, half=dict(points=9), thin=dict(points=9, own=0.09), few=dict(points=8, own=0.18), full=dict(points=6))),
            *edge(head, flow, lambda q: 0.032 + 0 * q[:, 0], lambda q: 0.0030 + 0 * q[:, 0])]


def undercut(head):
    up = top(1.722, 1.734)
    flow = lambda p, n: tangent(np.array((0.22, 1.0, 0.0)) + p * (1.5, 0, 0) + np.array((0, 0, -0.5)) * behind(p)[:, None], n)              # noqa: E731
    long_ = lambda q: 0.085 + 0.045 * before(q)                          # noqa: E731
    high = lambda q: 0.0090 + 0.0130 * before(q)                         # noqa: E731
    on = lambda q: inside(0.001, 0.005)(q) * up(q)                       # noqa: E731
    m = Mane.combed(head, 90, on, flow, long_, high, 11, stray=0.13, sink=0.45, soon=0.30, leaves=lambda q, n: (q[:, 1] > 0.02) & (q[:, 2] < 1.728))
    sides = lambda q: inside(0.001, 0.005)(q) * (1 - 0.85 * up(q))       # noqa: E731
    return [felt(head, lambda q: hairline(q) - 0.012 - 0.018 * (1 - up(q))), under(head, hair.comb), *clipped(head, sides, hair.comb, 0.007, count=560),
            *coat(m, up, 0.60, full=dict(points=7), half=dict(points=9), thin=dict(points=9), few=dict(count=150, points=8)),
            *edge(head, flow, lambda q: 0.010 + 0.022 * up(q), lambda q: 0.0015 + 0.0030 * up(q)), *falls.tendrils(head, 16, 1.600, front=True)]


def quiff(head):
    up = top(1.700, 1.738)
    def flow(p, n):                                                      # (the front back and to his left, the sides back, the nape down)
        way = np.array((0.42, 1.0, 0.10)) * up(p)[:, None] + np.array((0, 0.75, -0.55)) * (1 - up(p))[:, None] + np.array((0, 0, -1.2)) * (behind(p) * (1 - step(p[:, 2], 1.70, 1.76)))[:, None]
        return tangent(way, n)
    long_ = lambda q: 0.034 + 0.040 * up(q) + 0.030 * up(q) * before(q) - 0.018 * napes(q)               # noqa: E731
    high = lambda q: 0.0055 + 0.0070 * up(q) + 0.0230 * up(q) * step(-q[:, 1], 0.040, 0.075) - 0.0040 * napes(q)             # noqa: E731
    m = Mane.combed(head, 150, inside(-0.001, 0.004), flow, long_, high, 11, stray=0.16, sink=0.55, soon=0.30, worn=hair.worn)
    return [felt(head, lambda q: hairline(q) - 0.011), under(head, flow), *coat(m, full=dict(points=6), half=dict(points=8, gather=0.55), thin=dict(points=8, gather=0.65), few=dict(count=170)),
            *edge(head, flow, lambda q: 0.55 * long_(q), lambda q: 0.35 * high(q))]


def flames(head):
    up, flow = top(1.700, 1.738), pushed(0.30, -0.35, 0.0)
    long_ = lambda q: 0.024 + 0.038 * up(q) - 0.008 * napes(q)           # noqa: E731
    high = lambda q: 0.0040 + 0.0290 * up(q) - 0.0020 * napes(q)         # noqa: E731
    m = Mane.combed(head, 120, inside(-0.001, 0.004), flow, long_, high, 11, stray=lambda q: 0.22 + 0.75 * up(q), sink=0.75, soon=0.55)
    return [felt(head, lambda q: hairline(q) - 0.011), under(head, flow), *coat(m, full=dict(points=6, share=(0.35, 0.6)), half=dict(points=7, gather=0.85), thin=dict(points=8, gather=0.92, own=0.04), few=dict(count=150, gather=0.6)),
            *edge(head, flow, lambda q: 0.55 * long_(q), lambda q: 0.0025 + 0 * q[:, 0])]


def halves(head):
    flow, up = pushed(0.10, -0.55, 0.0), top(1.700, 1.745)
    back = lambda q: step(q[:, 1], 0.004, 0.045) * step(1.775 - q[:, 2], 0.0, 0.035)                      # noqa: E731
    long_ = lambda q: np.minimum(0.026 + 0.012 * up(q) + 0.078 * back(q), np.maximum(q[:, 2] - 1.505, 0.026))              # noqa: E731
    high = lambda q: 0.0050 + 0.0070 * up(q) + 0.0050 * back(q)          # noqa: E731
    m = Mane.combed(head, 170, inside(-0.001, 0.004), flow, long_, high, 11, stray=0.30, worn=hair.worn, leaves=lambda q, n: (q[:, 1] > 0.020) & (q[:, 2] < 1.640))
    return [felt(head, lambda q: hairline(q) - 0.011), under(head, flow), *falls.over_collars(head, coat(m, half=dict(points=7), thin=dict(points=8))),
            *edge(head, flow, lambda q: 0.6 * np.minimum(long_(q), 0.045), lambda q: 0.35 * high(q))]


def forelock(head):
    up = top(1.712, 1.735)
    def flow(p, n):                                                      # (the top forward and over to his right)
        way = hair.comb(p, n) * (1 - up(p))[:, None] + np.array((-0.75, -0.85, 0.0)) * up(p)[:, None]
        return tangent(way, n)
    ahead = lambda q: up(q) * step(-q[:, 1], -0.050, 0.030)              # noqa: E731
    long_ = lambda q: 0.034 + 0.030 * up(q) + 0.075 * ahead(q) - 0.020 * napes(q)                         # noqa: E731
    high = lambda q: 0.0060 + 0.0100 * up(q) - 0.0045 * napes(q)         # noqa: E731
    m = Mane.combed(head, 150, inside(-0.001, 0.004), flow, long_, high, 11, stray=0.17, sink=0.05, leaves=lambda q, n: (q[:, 2] < 1.722) & (q[:, 1] < -0.020) & (q[:, 0] < -0.015))
    return [felt(head, lambda q: hairline(q) - 0.011), under(head, flow), *coat(m, full=dict(points=6, count=190), half=dict(points=8, gather=0.65, count=390), thin=dict(points=8, gather=0.75, count=430), few=dict(count=140, points=7)),
            *edge(head, flow, lambda q: 0.016 + 0 * q[:, 0], lambda q: 0.35 * high(q))]


CUTS = {f.__name__: f for f in (messy, tousled, curls, crop, chopped, close, buzz, fade, undercut, quiff, flames, halves, forelock)}
STYLES = {**CUTS, **falls.STYLES, **tied.STYLES, "beard": beards.beard}
SHEEN = {"buzz": 0.60, "close": 1.1, "crop": 1.4, "curls": 1.6, "fade": 1.5, "beard": 1.2, **tied.SHEEN}             # (clipped or frizzy hairs stand every way and have little shine together)
HANGS = {"curls", "tousled", "halves", *falls.STYLES, *tied.HANGS}       # (by the head down to the jaw, by the neck and the chest below it)


def main():
    folder = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    for name in sys.argv[sys.argv.index("--") + 2:]:
        style, _, on = name.partition("@")
        bpy.ops.wm.read_factory_settings(use_empty=True)
        with bpy.data.libraries.load(os.path.join(folder, "head.blend")) as (there, here):
            here.objects = ["skin"]
        head = hair.Head(here.objects[0])
        o = grown.made(head, STYLES[style](head), Hat(HATS if on == "hat" else [on], head) if on else None, folder,
                       SHEEN.get(style, 1.7), falls.weigher(head) if style in HANGS else None, style == "beard")
        game.store(folder, name, {"Hair": o})
        print("GROWN", name, sum(len(q.vertices) - 2 for q in o.data.polygons), "triangles", flush=True)


if __name__ == "__main__":
    main()
