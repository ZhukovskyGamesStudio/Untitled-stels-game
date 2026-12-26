"""Hair that is held by something: drawn into knots, braided to the head, matted into ropes, stiffened, or standing by its own frizz.

  bun, neatbun, highbun, topknot, frontbun   everything drawn into one knot, each at its own height, wisps at the temples and the nape
  ponytail   everything combed back to a tie low behind him, from there it hangs
  loops      small knots all over, the hair parted between them        pineapple  curls standing in a bunch on the crown
  mohawk     a crest stiffened into spikes over clipped sides          dreads     ropes from the top over clipped sides
  cornrows   rows braided to the head from the forehead to the nape    afro, short_afro   coils finer than one can see, one round cloud

(How hair is laid of its hairs: grown.py; they are made by cuts.py, as every hairstyle.)"""
import numpy as np
from mathutils import Vector

import collars
import falls
import hair
from grown import HAIRS, Mane, at_share, clipped, coat, coiled, eased, edge, evened, felt, frames, inside, laid, names_of, patches, plaits, tangent, tube, under
from hair import SKULL, hairline
from maths import step, unit

TIGHT = dict(                                                           # (drawn flat to the head)
    full=dict(count=200, ground=(0.003, 0.010), wide=(0.018, 0.023), gather=0.10, share=(0.90, 1.0), points=9, own=0.008, out=-0.0012, low=0.0019, roll=0.05),
    half=dict(count=290, ground=(0.001, 0.012), wide=(0.011, 0.015), gather=0.25, bulge=0.0010, share=(0.90, 1.0), points=10, own=0.010, low=0.0023, roll=0.08),
    thin=dict(count=270, ground=(0.000, 0.010), wide=(0.0075, 0.0105), gather=0.30, out=0.0006, bulge=0.0012, share=(0.80, 1.0), points=9, own=0.014, low=0.0027, roll=0.12),
    few=dict(count=70, ground=(0.000, 0.006), wide=(0.0055, 0.0080), gather=0.20, out=0.0018, bulge=0.0010, share=(0.70, 1.0), points=9, own=0.040, low=0.0032, roll=0.4, free=0.5))


def knot_at(head, up, x=0.0, off=0.001):
    """Where a knot sits and which way it stands: seen from the middle of the skull `up` degrees up behind him (90: on the crown, more: before
    it), `x` to a side."""
    way = np.array((0.0, np.cos(np.radians(up)), np.sin(np.radians(up))))
    at, n = (np.array(q) for q in head.tree.ray_cast(Vector(SKULL + way * 0.3 + (x, 0, 0)), Vector(-way))[:2])
    return at + n * off, unit(n + (0, 0.05, 0.12))


def drawn(head, knots, on=None, many=1.0, first=None, **more):
    """Everything drawn tight to the nearest knot. `on`: but what is left out of it; `first`: with one knot, a place what grows before the ears is combed to
    first (straight to a low knot the hair of the forehead would lie down over the face); `more`: as coat's."""
    knots = np.asarray(knots)
    own = lambda p: np.argmin(((p[:, None] - knots[None]) ** 2).sum(-1), 1)                               # noqa: E731
    reach = lambda p: np.linalg.norm(knots[own(p)] - p, axis=1)          # noqa: E731
    flow = lambda p, n: tangent(knots[own(p)] - p, n)                    # noqa: E731
    ground = lambda q: step(reach(q), 0.010, 0.022) * (on(q) if on else 1)                               # noqa: E731
    long_ = lambda q: np.maximum(1.02 * reach(q) - 0.006, 0.012)         # noqa: E731
    if first is not None:
        before = lambda p: step(-p[:, 1], -0.045, 0.015)[:, None]        # noqa: E731
        flow = lambda p, n: tangent(unit(knots[own(p)] - p) * (1 - before(p)) + unit(first - p) * before(p), n)                       # noqa: E731
        long_ = lambda q: np.maximum(1.07 * 0.21 * np.arcsin(np.clip(reach(q) / 0.21, 0, 1)) - 0.006, 0.012)                         # (round the skull, not through it)      # noqa: E731
    # (a parting between the knots; and few guides to each: a card beside a far one went on straight where the skull turns away, a sprig over the ear)
    several = dict(group=lambda q: own(q).astype(float), worn=lambda q: 0.0080 + 0 * q[:, 0]) if len(knots) > 1 else {}
    m = Mane.combed(head, 150, lambda q: inside(0.000, 0.005)(q) * ground(q), flow, long_, lambda q: 0.0030 + 0 * q[:, 0], 11, stray=0.035, sink=0.0, soon=0.35, **several)
    short = lambda q: np.minimum(0.034, long_(q))                        # noqa: E731
    roots = Mane.combed(head, 120, lambda q: inside(0.002, 0.008)(q) * ground(q), flow, lambda q: np.minimum(0.052, long_(q)), lambda q: 0.0044 + 0 * q[:, 0], 17, stray=0.08, sink=0.3, worn=hair.worn)
    # (over the big locks' roots, or those stand in a row like a comb's teeth; the hairline itself goes back with the rest, a few hairs of it do not)
    fine = lambda q: step(hairline(q), 0.002, 0.007) * (1 - step(hairline(q), 0.022, 0.032)) * ground(q)                    # noqa: E731
    over_ear = lambda q: 0.008 * step(np.abs(q[:, 0]), 0.062, 0.068) * step(q[:, 1], 0.010, 0.018) * step(q[:, 2], 1.655, 1.665)                    # (drawn back, it lies bare there)      # noqa: E731
    return [felt(head, lambda q: hairline(q) - 0.011 + over_ear(q)), under(head, flow, 200, behind=0.004), *coat(m, ground, many, layers=TIGHT, **more),
            roots.cards(150, fine, "hair", "thin", (0.0070, 0.0095), 18, gather=0.3, share=(0.45, 1.0), points=5, own=0.02, low=0.0026),
            *edge(head, flow, short, lambda q: 0.0020 + 0 * q[:, 0], stray=0.12, many=0.75, where=on), *edge(head, flow, lambda q: 0.020 + 0 * q[:, 0], lambda q: 0.0050 + 0 * q[:, 0], stray=0.7, many=0.10, seed=13, where=on)]


def tail(head, at, axis, long_, seed=7, thick=0.0210, locks_=9):
    """Tied hair that hangs from its tie: out of it, over and down, off the neck and on to whatever is worn there. It is made of `locks_` thinner locks,
    `thick` is half its width where it is widest."""
    rng, K = np.random.default_rng(seed), 40
    fat = lambda s: np.interp(s, (0, 0.05, 0.25, 0.65, 1.0), (0.50, 0.62, 1.0, 1.0, 0.72)) * thick       # noqa: E731
    line, d = [at - axis * 0.002], axis
    for i in range(1, K):                                                # (its middle)
        x = line[-1] + d * long_ / (K - 1)
        _, n, h = (a[0] for a in head.near(x[None]))
        x = x + n * max(0.85 * fat(i / (K - 1)) - h, 0) * step(np.array([i]), 3, 9)[0]
        x = collars.over(x[None], gap=0.55 * fat(i / (K - 1)), soft=0.004)[0]
        line.append(x)
        d = unit(unit(x - line[-2]) + np.array((0, 0, -0.45)))
    mid = eased(np.array(line)[None], 8)
    _, side, out = frames(mid, np.broadcast_to((0, 1.0, 0.25), mid.shape))
    a = np.linspace(0, 2 * np.pi, locks_, endpoint=False) + rng.normal(0, 0.25, locks_)
    where = np.stack([np.cos(a), np.sin(a)], 1) * rng.uniform(0.45, 0.72, locks_)[:, None]                # (where each lock is in it)
    ends, sway, tone = rng.uniform(0.66, 1.0, locks_), rng.uniform(0, 2 * np.pi, (locks_, 2)), rng.uniform(0.66, 1.0, locks_)
    parts = []
    for dense, count, wide, (r0, r1), share, gather, points in (("full", 46, (0.013, 0.017), (0.10, 0.60), (0.70, 0.92), 0.35, 10), ("half", 120, (0.0105, 0.0145), (0.55, 0.92), (0.66, 1.0), 0.72, 12),
                                                               ("thin", 140, (0.0070, 0.0100), (0.80, 1.05), (0.60, 1.05), 0.80, 12), ("few", 44, (0.0050, 0.0075), (0.95, 1.25), (0.50, 1.08), 0.35, 12)):
        a, r = rng.uniform(0, 2 * np.pi, count), np.sqrt(rng.uniform(r0 ** 2, r1 ** 2, count))
        own = np.stack([np.cos(a), np.sin(a)], 1) * r[:, None]
        k = np.argmin(((own[:, None] - where[None]) ** 2).sum(-1), 1)
        s = np.linspace(0, 1, points)[None] ** 1.25 * (rng.uniform(*share, count) * ends[k])[:, None]
        shut = (gather * rng.uniform(0.7, 1.2, count))[:, None, None] * step(s, 0.15, 0.95)[..., None]
        q = own[:, None] * (1 - shut) + (where[k][:, None] * (1 + 0.15 * s[..., None])) * shut
        q = q + 0.32 * step(s, 0.10, 0.6)[..., None] * np.sin(2 * np.pi * s[..., None] * long_ / 0.125 + sway[k][:, None])                # (each lock swings a little its own way)
        q = q + rng.normal(0, 0.10 if dense != "few" else 0.35, (count, 1, 2)) * s[..., None] ** 1.5
        read = lambda b: at_share(np.repeat(b, count, 0), np.clip(s, 0, 1))                               # noqa: E731
        w = fat(s)[..., None]
        x = read(mid) + (read(side) * q[..., :1] + read(out) * q[..., 1:]) * w + np.array((0, 0, -1.0)) * (np.maximum(s - 1, 0) * long_)[..., None]
        look = unit(read(side) * q[..., :1] + read(out) * q[..., 1:] + read(out) * 0.15)
        v = x.reshape(-1, 3)
        c, n, h = head.near(v)
        x = (v + n * (np.maximum(0.0030 - h, 0) * (np.linalg.norm(v - c, axis=1) < 0.012))[:, None]).reshape(x.shape)
        x[:, 0] = (at - axis * 0.004 + (side[0, 0] * own[:, :1] + out[0, 0] * own[:, 1:]) * fat(0.0) * 0.9)
        parts.append(laid(rng, x, look, look, rng.uniform(*wide, count), names_of(rng, "hair", dense, x), 0.18, HAIRS[dense], tone=tone[k] + rng.normal(0, 0.03, count)))
    e, g = side[0, 0], np.cross(axis, side[0, 0])
    t = np.linspace(0, 2 * np.pi, 15)[:, None]
    tie = [tube((at + axis * o + (np.cos(t) * e + np.sin(t) * g) * fat(0.0) * 1.12)[None], np.full((1, 15), 0.0030), "felt0") for o in (0.0040, 0.0085, 0.0130)]              # (a band, three times round)
    return [(*p, "hangs") for p in (*falls.over_collars(head, parts), *tie)]


def ponytail(head):
    at, axis = knot_at(head, -28, off=0.002)
    axis = unit(axis * (0, 1, 1))
    return [*drawn(head, [at], first=knot_at(head, 8)[0]), *tail(head, at, axis, 0.215), *falls.tendrils(head, 7, 1.600)]


def bun(head, up=34, size=1.0, brow=False):
    """`up`: where the knot is (knot_at), `size`: how much hair is in it, `brow`: a fringe left out of it."""
    at, axis = knot_at(head, up)
    return [*drawn(head, [at], *(((lambda q: 1 - falls.over_the_brows(q)), 0.82) if brow else ())), *coiled(at, axis, size), *(falls.fringe(head) if brow else falls.tendrils(head, 7, 1.600))]


def loops(head):
    at = [knot_at(head, up, x) for up, x in ((128, -0.036), (128, 0.036), (88, -0.050), (88, 0.050), (92, 0.0), (48, -0.048), (48, 0.048), (50, 0.0), (12, -0.036), (12, 0.036))]
    return [*drawn(head, [a for a, _ in at], None, 1.5, points=6), *(q for i, (a, axis) in enumerate(at) for q in coiled(a, axis, 0.62, 50 + i, many=0.52, points=5)), *falls.tendrils(head, 10)]


def pineapple(head):
    """Drawn up to the top of the head and tied there; above the tie all the curls burst out, up and down over the forehead."""
    at, axis = knot_at(head, 104)
    e = unit(np.cross(axis, (1.0, 0, 0.2)))
    round_ = lambda a: np.cos(a)[..., None] * e + np.sin(a)[..., None] * np.cross(axis, e)                # noqa: E731
    rng, parts = np.random.default_rng(6), [tube((at + axis * 0.010 + round_(np.linspace(0, 2 * np.pi, 13)) * 0.0125)[None], np.full((1, 13), 0.0042), "rope0")]
    for dense, many, wide, long_ in (("full", 110, 0.026, (0.050, 0.085)), ("half", 280, 0.021, (0.060, 0.115)), ("thin", 230, 0.016, (0.065, 0.125)), ("few", 60, 0.011, (0.070, 0.130))):
        a, lean = rng.uniform(0, 2 * np.pi, many), rng.random(many) ** 0.6
        way = unit(axis * (1.10 - 0.70 * lean)[:, None] + round_(a) * lean[:, None] + (0, -0.30, 0))
        t = np.linspace(0, 1, 7)[None, :, None]
        x = at + axis * 0.004 + round_(a)[:, None] * 0.0085 * (1 - 0.3 * np.sin(np.pi * np.clip(t * 4, 0, 1))) + axis * (0.012 * np.sin(np.clip(t * 3, 0, 1) * np.pi / 2))
        x = x + (way[:, None] * t - (0, 0, 0.85) * t ** 2.4) * rng.uniform(*long_, many)[:, None, None] + rng.normal(0, 0.006, (many, 1, 3)) * t
        q, n, d = head.near(x.reshape(-1, 3))
        x = (x.reshape(-1, 3) + n * np.maximum(0.007 - d, 0)[:, None]).reshape(x.shape)
        out = unit(x - at + np.array((0, 0, 0.020)))
        parts.append(laid(rng, x, unit(out + rng.normal(0, 0.45, (many, 1, 3))), out, rng.uniform(0.85, 1.15, many) * wide, names_of(rng, "curl", dense, x), 0.5, HAIRS[dense], tone=rng.uniform(0.72, 1.0, many)))
    return [*drawn(head, [at], None, 0.90), *parts, *falls.tendrils(head, 10, 1.600)]


def mohawk(head):
    crest = lambda q: (1 - step(np.abs(q[:, 0]), 0.016, 0.024)) * step(q[:, 2], 1.620, 1.640)            # noqa: E731
    rng = np.random.default_rng(9)
    p, n = head.scatter(110, lambda q: inside(0.004, 0.010)(q) * crest(q), 11)
    back, t = step(p[:, 1], 0.02, 0.10)[:, None], np.linspace(0, 1, 9)[None, :, None]
    way = unit(n + np.array((0, 0.10, 0.45)) * (1 - back) + rng.normal(0, 0.09, p.shape) * (0.7, 1, 1))
    x = p[:, None] + way[:, None] * t * ((0.092 - 0.032 * back) * rng.uniform(0.72, 1.05, (len(p), 1)))[:, None] + np.array((0, 0.020, -0.006)) * t ** 2.2
    out = np.repeat(np.stack([np.where(rng.random(len(p)) < 0.5, 1.0, -1.0), rng.normal(0, 0.5, len(p)), 0 * p[:, 0]], 1)[:, None], 9, 1)
    m = Mane(head, x, unit(out), 11)
    stiff = coat(m, crest, over=True, points=6, own=0.012, roll=0.6, full=dict(count=70, gather=0.5, share=(0.35, 0.60)), half=dict(count=210, gather=0.70, share=(0.60, 0.95), wide=(0.010, 0.013)), thin=dict(count=360, gather=0.80, share=(0.70, 1.04), wide=(0.0065, 0.0090)), few=dict(count=130, gather=0.5, free=0.2))
    sides = lambda q: inside(0.001, 0.005)(q) * (1 - 0.85 * crest(q))    # noqa: E731
    return [felt(head, lambda q: np.maximum(hairline(q) - 0.030, np.minimum(hairline(q) - 0.012, 0.018 - np.abs(q[:, 0])))), under(head, hair.comb), *clipped(head, sides, hair.comb, 0.006),
            *edge(head, hair.comb, lambda q: 0.009 + 0 * q[:, 0], lambda q: 0.0015 + 0 * q[:, 0]), *stiff]


def dreads(head):
    top = lambda q: step(q[:, 2], 1.712, 1.722)                          # noqa: E731
    rng = np.random.default_rng(14)
    p, n = head.scatter(92, lambda q: inside(0.004, 0.009)(q) * top(q), 65)
    x = falls.fallen(head, p, n, rng.uniform(0.007, 0.017, len(p)), 66, None, (1.698, 1.610, 1.560), 0.014, front=(-0.140, 0.0), crown=0.010, own=0.16, keep=24)
    x = evened(eased(x, 6), 13)
    t = np.linspace(0, 1, 13)[None]
    fat = rng.uniform(0.0042, 0.0056, len(x))[:, None] * (1 + 0.10 * np.sin(t * rng.uniform(9, 16, (len(x), 1)) + rng.uniform(0, 6, (len(x), 1)))) * (1 - 0.55 * step(t, 0.90, 1.0))
    sides = lambda q: inside(0.001, 0.005)(q) * (1 - 0.7 * top(q))       # noqa: E731
    m = Mane(head, x, falls.outward(head, x), 11)
    fuzz = [m.cards(220, top, "beard", "few", (0.0060, 0.0090), 71, gather=0.9, out=0.0050, points=6, own=0.03, roll=0.9, over=True, share=(0.5, 1.0))]
    return [felt(head, lambda q: hairline(q) - 0.012 - 0.018 * (1 - top(q))), under(head, hair.comb), *clipped(head, sides, hair.comb, 0.007, count=480), *edge(head, hair.comb, lambda q: 0.009 + 0 * q[:, 0], lambda q: 0.0015 + 0 * q[:, 0]),
            tube(x, fat, "rope0", out=falls.outward(head, x)), *fuzz]


def cornrows(head):
    C, up, ahead = np.array((0, 0.002, 1.655)), unit(np.array((0, 0.25, 1.0))), unit(np.array((0, -1.0, -0.35)))
    rows, way = [], np.radians(np.linspace(3, 177, 90))[:, None]
    for k in np.linspace(-57, 57, 12):                                   # (from before the forehead over the head to the nape, side by side all the way)
        u = np.array((np.sin(np.radians(k)), 0, 0)) + np.cos(np.radians(k)) * up
        a = unit(np.array((0.040 * k / 57, 0.072, 1.520)) - C)
        dirs = unit(ahead * (0.5 + 0.5 * np.cos(way)) ** 2 + u * np.sin(way) + a * (0.5 - 0.5 * np.cos(way)) ** 2)
        hit = [head.tree.ray_cast(Vector(C + d * 0.3), Vector(-d))[:2] for d in dirs]
        q, n = (np.array([h[i] for h in hit]) for i in (0, 1))
        on = np.nonzero(hairline(q) > 0.002)[0]
        i = np.arange(on[0], on[-1] + 1)                                 # (behind an ear it goes on as if there were none)
        q, n = (np.stack([np.interp(i, on, a[on, c]) for c in range(3)], 1) for a in (q, n))
        for _ in range(6):                                               # (straight over the ear's back and the neck's hollow)
            q[1:-1], n[1:-1] = q[1:-1] * 0.5 + (q[:-2] + q[2:]) * 0.25, n[1:-1] * 0.5 + (n[:-2] + n[2:]) * 0.25
        n = unit(n)
        rows.append((q, n))
    line = np.concatenate([q for q, _ in rows])
    along = np.concatenate([unit(np.gradient(q, axis=0)) for q, _ in rows])
    def near(p):                                                         # (the braid's middle nearest to a place on the scalp, how it runs there)
        i = np.concatenate([np.argmin(((c[:, None] - line[None]) ** 2).sum(-1), 1) for c in np.array_split(p, len(p) // 2000 + 1)])
        return line[i] - p, along[i]
    def flow(p, n):                                                      # (what grows between two braids is drawn into the nearer one, and on along it)
        to, on = near(p)
        return tangent(to / 0.006 + 0.9 * on, n)
    rng, parts = np.random.default_rng(3), []
    for q, n in rows:                                                    # (at the neck they let go of it and hang)
        s = np.linspace(0, 1, 7)[1:, None]
        out = unit(q[-1] * (1, 1, 0) - (0, 0.012, 0))
        hang = q[-1] + unit(q[-1] - q[-4]) * 0.008 * s + out * 0.004 * np.sin(s * 1.6) + np.array((0, 0, -1.0)) * rng.uniform(0.018, 0.034) * s
        x = np.concatenate([q + n * 0.0020, collars.over(hang, gap=0.007, soft=0.003)])
        thick = np.concatenate([np.interp(np.arange(len(q)), (0, 5), (0.50, 1.0)), 1 - 0.45 * s[:, 0]])
        parts.append(plaits(x, np.concatenate([n, np.repeat(out[None], 6, 0)]), 0.0078 * thick, 0.66, "braid0"))
        end = x[-1] + np.array((0, 0, -1.0)) * np.linspace(-0.004, 0.018, 4)[None, :, None] + rng.normal(0, 0.0018, (6, 1, 3)) * np.linspace(0.3, 1.6, 4)[None, :, None]
        parts.append(laid(rng, end, np.repeat(rng.normal(size=(6, 1, 3)), 4, 1), np.repeat(np.broadcast_to(out, (6, 1, 3)), 4, 1), np.full(6, 0.0070), names_of(rng, "beard", "thin", end), 0.4, HAIRS["thin"]))
    beside = lambda q: np.abs(np.degrees(np.arctan2(q[:, 0], (q - C) @ up)))                              # noqa: E731
    low = lambda q: step(beside(q), 62, 68)                              # (under the last row it is clipped)      # noqa: E731
    apart = lambda q: 1 - step(np.linalg.norm(near(q)[0], axis=1), 0.0075, 0.0105)                        # (a line of skin where it is parted)      # noqa: E731
    return [patches(head, 900, lambda q: inside(0.000, 0.004)(q) * apart(q) * (1 - low(q)), flow, 57, 0.0110, (0.0005, 0.0011), ("skin0", "skin1"), 2, 2),
            *clipped(head, lambda q: inside(0.000, 0.006)(q) * low(q), hair.comb, 0.004, count=260), felt(head, lambda q: np.minimum(hairline(q) - 0.014, beside(q) / 1000 - 0.070)),
            *edge(head, flow, lambda q: 0.012 + 0 * q[:, 0], lambda q: 0.0008 + 0 * q[:, 0], stray=0.15, many=0.8), *parts]


def cloud(head, size, many=1.0, puff=0.024, ears=False):
    """Frizz: a round cloud, `size` (its half width, depth to the front, to the back, height over the middle of the skull) in metres. `ears`: it
    comes down over them."""
    C = np.array((0.0, 0.010, 1.685))
    wide, ahead, back, up = size
    by_ear = lambda p: step(np.abs(p[:, 0]), 0.060, 0.066) * step(p[:, 1], -0.012, -0.004) * (1 - step(p[:, 1], 0.045, 0.055)) * step(p[:, 2], 1.632, 1.644) * (1 - step(hairline(p), 0.000, 0.004))   # noqa: E731
    def high(p):
        d = p - C
        far = np.linalg.norm(d, axis=1)
        d = d / far[:, None]
        R = 1 / np.sqrt((d[:, 0] / wide) ** 2 + (d[:, 1] / np.where(d[:, 1] < 0, ahead, back)) ** 2 + (d[:, 2] / up) ** 2)
        lumps = 0.0022 * (np.sin(p[:, 0] * 110 + 1) + np.sin(p[:, 1] * 95 + 2) + np.sin(p[:, 2] * 120))
        rise = 0.12 + 0.88 * step(hairline(p), -0.002, 0.034)
        return np.maximum(R - far, 0.010) * (np.maximum(rise, by_ear(p)) if ears else rise) + lumps * step(hairline(p), 0.0, 0.034), d
    on = lambda q: np.maximum(inside(0.000, 0.006)(q), by_ear(q) if ears else 0)                          # noqa: E731
    def even(x, count):                                                  # (even in the cloud, not on the skin: always the point farthest from those there are)
        far, took = np.full(len(x), np.inf), [0]
        for _ in range(count - 1):
            far = np.minimum(far, ((x - x[took[-1]]) ** 2).sum(1))
            took.append(int(far.argmax()))
        return np.array(took)
    rng, parts = np.random.default_rng(5), []
    p, _ = head.scatter(5000, on, 60)
    h, d = high(p)
    over_ear = by_ear(p) > 0.5
    for depth, count, dense in ((0.62, 300, "half"), (0.80, 480, "half"), (0.95, 620, "thin")):           # (lying in it, coat over coat)
        N = int(count * many)
        q = p + d * (h * (np.where(over_ear, np.maximum(depth, 0.80), depth) if ears else depth))[:, None]
        k = even(q, N)
        q, e = q[k] + d[k] * rng.normal(0, 0.0022, (N, 1)), d[k]
        side = puff * rng.uniform(0.85, 1.25, N)
        look = unit(e + rng.normal(0, 0.42, (N, 3)))                     # (each leans its own way: seen edge on nowhere all at once)
        go = tangent(rng.normal(size=(N, 3)), look)
        t = np.linspace(-0.5, 0.5, 3)[None, :, None]
        x = q[:, None] + go[:, None] * t * (side * 1.6)[:, None, None] - e[:, None] * t ** 2 * (side ** 2 * 1.6 ** 2 / 0.24)[:, None, None]
        parts.append(laid(rng, x, np.repeat(look[:, None], 3, 1), np.repeat(e[:, None], 3, 1), side, names_of(rng, "frizz", dense, x), 0.0, HAIRS[dense], taper=1.0))
    N = int(640 * many)                                                  # (standing out of it: its outline)
    k = even(p + d * h[:, None], N)
    h, e = h[k], unit(d[k] + rng.normal(0, 0.16, (N, 3)))
    t = np.linspace(0, 1, 3)[None, :, None]
    long_ = np.clip(h * 0.7, 0.014, 0.030) * rng.uniform(0.9, 1.2, N)
    x = p[k][:, None] + e[:, None] * ((h * rng.uniform(1.00, 1.12, N) + 0.002 - long_)[:, None, None] + t * long_[:, None, None]) + rng.normal(0, 0.003, (N, 1, 3)) * t ** 2
    parts.append(laid(rng, x, np.repeat(rng.normal(size=(N, 1, 3)), 3, 1), np.repeat(e[:, None], 3, 1), 0.85 * puff * rng.uniform(0.85, 1.15, N), names_of(rng, "frizz", "thin", x), 0.0, HAIRS["thin"], taper=1.0))
    flow = lambda p, n: tangent(np.stack([np.sin(p[:, 1] * 900), np.sin(p[:, 0] * 800), np.sin(p[:, 2] * 1000)], 1), n)            # noqa: E731
    return [felt(head, lambda q: hairline(q) - 0.011, lambda v: 0.55 * high(v)[0] * step(hairline(v), 0.011, 0.036)), under(head, flow, 230, behind=0.004),
            *edge(head, flow, lambda q: 0.014 + 0 * q[:, 0], lambda q: 0.0050 + 0 * q[:, 0], "beard", stray=0.9, gather=0.0), *parts]


STYLES = {"bun": bun, "neatbun": lambda head: bun(head, 8, 1.05), "highbun": lambda head: bun(head, 74, 1.25), "topknot": lambda head: bun(head, 86, 1.1, True),
          "frontbun": lambda head: bun(head, 116, 1.05), "ponytail": ponytail, "loops": loops, "pineapple": pineapple, "mohawk": mohawk, "dreads": dreads, "cornrows": cornrows,
          "afro": lambda head: cloud(head, (0.138, 0.140, 0.152, 0.156), ears=True), "short_afro": lambda head: cloud(head, (0.104, 0.122, 0.128, 0.128), 0.85, 0.018)}
SHEEN = {"afro": 0.8, "short_afro": 0.8, "dreads": 0.8, "cornrows": 1.2}
HANGS = {"ponytail", "dreads", "cornrows", "afro", "short_afro", "mohawk"}   # (and what stands far off the head: the skin nearest to it is now the neck's, now the head's)
