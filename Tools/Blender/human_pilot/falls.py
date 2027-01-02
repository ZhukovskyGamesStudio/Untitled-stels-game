"""Hair that hangs: from a parting down over the skull to its widest and from there straight down, on to the collar and the shoulders.

Every style is a row of FALLS: where it is parted, where it ends before, beside and behind him, how much of it ends higher up (layers),
its waves, how its ends turn, how far it stands off the skull, how far its curtains hang before the cheeks. The guides fall so (fallen),
the cards go with them (grown.py)."""
import numpy as np

import collars
import hair
from grown import Mane, clipped, coat, edge, evened, felt, laid as cards, names_of, patches, tangent, under
from hair import WHORL, hairline
from maths import step, unit

JAW = 1.572
WIDEST = 1.712                          # the height hair hangs free from

# parted: the parting's x (None: from the whorl to all sides, "back": off the forehead); ends: the heights it is cut at before, beside and
# behind him; uneven: ± that; layers: which share of the locks ends up to how much higher; wave: how far, how long (metres); flick: how far the
# ends turn out (< 0: in); high: how much farther off the skull; front: how far forward its curtains hang (y), how near the face's middle (x);
# crown: how high it stands on the skull; eye: how near the middle it hangs on his right, over the eye
# fringe: one over the brows ("curl": of curls); kind: its drawings; long: where it is long at all, the rest is clipped; many: how many cards;
# cut: how blunt its ends are (which share of the drawing's thin end is off); gather: how far its locks hold together; tendrils: how many thin
# locks are left out at the temples
FALLS = {
    "bob": dict(parted=0.010, ends=(JAW, JAW, JAW), uneven=0.004, flick=-0.012, fringe=True, cut=(0.10, 0.30), gather=0.6, many=0.90),
    "long": dict(parted=0.004, ends=(1.478, 1.470, 1.450), uneven=0.014, layers=(0.30, 0.12), wave=(0.0035, 0.130), front=(-0.062, 0.060)),
    "veil": dict(parted=-0.014, ends=(1.530, 1.524, 1.518), uneven=0.005, flick=-0.006, front=(-0.050, 0.068), high=0.004, cut=(0.05, 0.25), gather=0.9),
    "curtains": dict(parted=0.026, ends=(1.552, 1.542, 1.540), uneven=0.012, layers=(0.35, 0.09), front=(-0.082, 0.054), eye=0.030, high=0.005, crown=0.006, wave=(0.0045, 0.130)),
    "sidepart": dict(parted=0.036, ends=(1.622, 1.596, 1.580), uneven=0.010, layers=(0.45, 0.06), front=(-0.070, 0.058), high=0.005, wave=(0.003, 0.090)),
    "layered": dict(parted=0.016, ends=(1.560, 1.532, 1.522), uneven=0.012, layers=(0.65, 0.13), front=(-0.066, 0.058), flick=0.010, high=0.003),
    "loose": dict(parted=-0.022, ends=(1.500, 1.494, 1.496), uneven=0.014, layers=(0.35, 0.09), wave=(0.0150, 0.145), front=(-0.064, 0.059), high=0.004),
    "wavy": dict(parted=0.002, ends=(1.548, 1.538, 1.530), uneven=0.012, layers=(0.40, 0.08), wave=(0.0140, 0.100), front=(-0.066, 0.060), high=0.007),
    "flipped": dict(parted=0.022, ends=(1.566, 1.556, 1.550), uneven=0.007, flick=0.048, front=(-0.060, 0.060), high=0.003, gather=0.9),
    "shag": dict(parted=0.0, ends=(1.590, 1.556, 1.540), uneven=0.014, layers=(0.75, 0.15), wave=(0.0045, 0.070), fringe=True, flick=0.010, high=0.005, many=0.82),
    "feathered": dict(parted=0.0, ends=(1.600, 1.566, 1.552), uneven=0.010, layers=(0.55, 0.11), flick=0.018, front=(-0.056, 0.064), high=0.006, crown=0.004),
    "ringlets": dict(parted=0.010, ends=(1.546, 1.536, 1.530), uneven=0.014, layers=(0.45, 0.10), front=(-0.064, 0.061), high=0.010, kind="ringlet", many=0.85),
    "antennae": dict(parted=0.0, ends=(1.606, 1.584, 1.570), uneven=0.014, layers=(0.55, 0.08), front=(-0.070, 0.054), high=0.010, crown=0.006, kind="curl", fringe="curl", many=0.72),
    "ringed": dict(parted=0.004, ends=(1.628, 1.596, 1.556), uneven=0.020, layers=(0.60, 0.08), front=(-0.092, 0.034), high=0.010, crown=0.008, kind="ring", many=0.90),
    "coils": dict(parted=0.050, ends=(1.664, 1.622, 1.640), uneven=0.010, layers=(0.50, 0.05), front=(-0.130, 0.0), high=0.013, crown=0.014, kind="ring", long="right", many=0.75),
    "rolls": dict(parted=-0.010, ends=(1.592, 1.566, 1.552), uneven=0.012, layers=(0.55, 0.09), wave=(0.0130, 0.120), front=(-0.082, 0.046), high=0.010, crown=0.010, gather=1.2, flick=-0.014),
    "sweep": dict(parted=0.046, ends=(1.676, 1.650, 1.660), uneven=0.008, layers=(0.40, 0.03), front=(-0.130, 0.0), high=0.006, crown=0.010, long="top", many=0.85),
    "bouffant": dict(parted="back", ends=(1.560, 1.548, 1.536), uneven=0.010, layers=(0.30, 0.10), front=(-0.040, 0.066), high=0.003, crown=0.022, flick=0.012, tendrils=26),
}
LONG = {"top": lambda q: step(q[:, 2], 1.728, 1.740), "right": lambda q: step(-q[:, 0], -0.050, -0.040) * step(q[:, 2], 1.690, 1.705)}
HANGING = dict(
    full=dict(count=190, ground=(0.003, 0.010), wide=(0.019, 0.025), gather=0.30, share=(0.82, 1.0), points=8, own=0.015, out=-0.003, low=0.0018, ease=1.5),
    half=dict(count=350, ground=(0.001, 0.007), wide=(0.013, 0.018), gather=0.55, bulge=0.0020, share=(0.80, 1.0), points=9, own=0.020, low=0.0022, ease=1.5),
    thin=dict(count=310, ground=(0.000, 0.005), wide=(0.0085, 0.0125), gather=0.65, out=0.0015, bulge=0.0025, share=(0.75, 1.0), points=8, own=0.030, roll=0.2, low=0.0026, ease=1.5),
    few=dict(count=110, ground=(0.000, 0.006), wide=(0.0060, 0.0090), gather=0.30, out=0.0020, bulge=0.0020, share=(0.70, 1.0), points=8, own=0.055, roll=0.4, free=0.4, low=0.0026, ease=1.5))
SPUN = dict(                                                            # (the same of curls: the drawing winds, the card hangs; `blunt`: each from another turn on, or they make a herringbone)
    full=dict(kind="curl", count=190, ground=(0.004, 0.012), wide=(0.022, 0.027), gather=0.20, share=(0.75, 0.95), points=8, own=0.03, out=-0.005, roll=0.3),
    half=dict(count=400, ground=(0.002, 0.009), wide=(0.016, 0.021), gather=0.40, bulge=0.004, share=(0.80, 1.0), points=8, own=0.08, roll=0.7, blunt=(0.0, 0.14)),
    thin=dict(count=380, ground=(0.001, 0.007), wide=(0.013, 0.017), gather=0.45, out=0.003, bulge=0.004, share=(0.70, 1.0), points=8, own=0.13, roll=0.9, blunt=(0.0, 0.14)),
    few=dict(kind="curl", count=130, ground=(0.001, 0.008), wide=(0.009, 0.012), gather=0.15, out=0.006, bulge=0.003, share=(0.65, 1.0), points=8, own=0.10, roll=0.9, free=0.4))


def outward(head, lines):
    """Which way the cards look at every point of their lines: off the skull, and under the jaw from his middle (there the nearest skin is his
    neck's, his jaw's or his shoulder's by turns, and a card turned over itself between two points)."""
    x = lines.reshape(-1, 3)
    free = step(1.690 - x[:, 2], 0, 0.050)[:, None]
    return unit(head.near(x)[1] * (1 - free) + unit(x * (1, 1, 0) - (0, 0.012, 0)) * free).reshape(lines.shape)


def step_of(p, long_):
    """Where in its wave a lock begins that grows at p: by how far down the skull that is and by the side it is on, so that all of them that hang
    beside each other swing together."""
    down = 0.09 * np.arccos(np.clip((p[:, 2] - 1.690) / 0.090, -1, 1))
    return 2 * np.pi * down + long_ * 3 * np.arctan2(p[:, 0], 0.03 - p[:, 1])


def fallen(head, p, n, off, seed, parted, ends, uneven=0.006, layers=(0, 0), wave=(0, 1), flick=0.0, front=(-0.044, 0.056), crown=0.004, eye=None, own=0.10, keep=9):
    """Hair from roots p, `off` over the skull: lines (n, keep, 3), none from a root it is cut above of."""
    rng = np.random.default_rng(seed)
    stride = 0.0095
    N, steps = len(p), int((WHORL[2] - min(ends) + 0.30) / stride)
    off = np.broadcast_to(np.asarray(off, float), N)
    at = p - n * 0.001
    lines, stray = [at], rng.normal(0, own, (N, 3))
    inner, spread = front[1], rng.uniform(0, 0.050, N)
    end = rng.uniform(-uneven, uneven, N) + (rng.random(N) < layers[0]) * rng.uniform(0.15, 1, N) * layers[1]
    for i in range(1, steps + 1):
        c, cn, d = head.near(at)
        free = step(WIDEST - at[:, 2], -0.020, 0.012)
        if parted is None:
            flow = unit((at - WHORL) * (1, 1, 0)) + (0, 0, -0.55) + stray
        elif parted == "back":
            flow = np.stack([at[:, 0] * 3, 0 * free + 1, -0.25 - 0.5 * free], 1) + stray
        else:
            side = np.where(at[:, 0] > parted, 1.0, -1.0) * step(np.abs(at[:, 0] - parted), -0.004, 0.004)
            back = step(at[:, 1], 0.010, 0.060)
            flow = np.stack([side * (1 - 0.75 * back), 0.16 + 0.9 * back, -0.55 - 0 * back], 1) + stray
        flow = unit(flow - cn * (flow * cn).sum(1, keepdims=True))
        in_ = unit(at * (1, 1, 0) - (0, 0.012, 0)) * step(1.690 - at[:, 2], 0, 0.05)[:, None]
        fall = np.array((0, 0, -1.0)) + 0.30 * stray * (1, 1, 0) - 0.14 * in_                 # (under the skull it leans to the neck)
        at = at + unit(flow * (1 - free[:, None]) + fall * free[:, None]) * stride
        c, cn, d = head.near(at)
        want = off * np.sin(np.clip(i / 4, 0, 1) * np.pi / 2) + crown * step(hairline(c), 0.0, 0.050) * step(c[:, 2], 1.680, 1.750) * np.sin(np.clip(i / 12, 0, 1) * np.pi / 2)
        at = at + cn * (np.maximum(want - d, 0) + np.minimum(want - d, 0) * 0.6 * (1 - free))[:, None]
        # (its curtains end where the style lets them, and leave the face open)
        low = step(1.725 - at[:, 2], 0, 0.02)
        at[:, 1] += np.maximum(front[0] - 0.012 * step(at[:, 2], 1.66, 1.70) - at[:, 1], 0) * low
        right = at[:, 0] <= (parted * 0.5 if isinstance(parted, float) else 0.0)
        reach, before = np.where(right & (eye is not None), eye or 0, inner), low * step(-at[:, 1], 0.030, 0.050) * step(at[:, 2], 1.545, 1.575)
        aside = np.maximum(reach - np.abs(at[:, 0]), 0) * before
        aside -= np.maximum(np.abs(at[:, 0]) - reach - spread, 0) * 0.22 * before * (reach < 0.054)                          # (by itself it hangs beside the eyes, no nearer)
        at[:, 0] += np.where(right, -aside, aside)
        lines.append(at)
    q, r = np.stack(lines, 1), np.arange(N)[:, None]
    # where each is cut, its points closer together where it goes round the skull
    stop = np.interp(q[:, :, 1], (-0.060, 0.010, 0.075), ends) + end[:, None]
    under = q[:, :, 2] < stop
    ok = under.any(1) & (p[:, 2] > stop[:, 0] + 0.020)
    last = np.where(ok, under.argmax(1), 1)
    t = np.linspace(0, 1, keep)[None] ** 1.2 * last[:, None]
    i = np.minimum(t.astype(int), steps - 1)
    f = (t - i)[..., None]
    x, s = q[r, i] * (1 - f) + q[r, i + 1] * f, t * stride
    round_ = unit(x * (1, 1, 0) - (0, 0.012, 0))
    along, k = np.cross(round_, (0, 0, 1.0)), step(s, 0.05, 0.11)
    if wave[0]:                                                          # (locks beside each other wave in step, or between two there is no wave)
        a = (2 * np.pi * s + step_of(p, wave[1])[:, None]) / wave[1] + rng.normal(0, 0.45, (N, 1))
        x = x + (along * np.sin(a)[..., None] + round_ * (0.7 * np.cos(a) + 0.3)[..., None]) * (wave[0] * k)[..., None]
    tip = step(s - s[:, -1:], -0.065, 0.0) ** 1.5
    x = (x + round_ * (flick * tip)[..., None] + (0, 0, 1.0) * (0.35 * max(flick, 0) * tip)[..., None])[ok]
    p = x[:, 1:].reshape(-1, 3)                                          # (turned in, not into the neck; the skin ends in a rim there: what hangs past it is not inside)
    c, cn, d = head.near(p)
    x[:, 1:] += (cn * (np.maximum(0.0015 - d, 0) * (np.linalg.norm(p - c, axis=1) < 0.010))[:, None]).reshape(x[:, 1:].shape)
    return x


def waved(m, far, long_, seed=3):
    """A mane whose locks wave: `far` metres to a side, `long_` metres a wave."""
    rng = np.random.default_rng(seed)
    (a, b, c), s = m.f, m.t[None] * m.long[:, None]
    w = (2 * np.pi * s + step_of(m.p, long_)[:, None]) / long_ + rng.normal(0, 0.8, (len(s), 1))
    k = far * step(s, 0.010, 0.050)
    return Mane(m.head, m.x + (b * np.sin(w)[..., None] + c * (0.6 * np.cos(w) + 0.4)[..., None]) * k[..., None], c, seed, m.worn, m.group)


def parting(parted):
    """How the hair of the hairline lies that is combed off a parting at x (None, "back": off the forehead)."""
    def flow(p, n):
        side = np.where(p[:, 0] > (parted if isinstance(parted, float) else 0.0), 1.0, -1.0)
        if parted == "back":
            way = np.stack([p[:, 0] * 3, 0 * side + 1, 0 * side + 0.8], 1)
        else:
            way = np.stack([side, 0.45 + 0 * side, -0.35 - 1.2 * step(1.715 - p[:, 2], 0, 0.03)], 1)
        nape = step(p[:, 1], 0.020, 0.060)[:, None] * step(1.700 - p[:, 2], 0.0, 0.05)[:, None]
        return tangent(way * (1 - nape) + np.array((0, 0, -1.0)) * nape, n)
    return flow


def over_the_brows(q):
    """Where a fringe grows."""
    return step(-q[:, 1], 0.030, 0.045) * step(q[:, 2], 1.722, 1.734) * (1 - step(np.abs(q[:, 0]), 0.048, 0.060)) * (1 - step(q[:, 2], 1.772, 1.786))


def fringe(head, kind="hair", ragged=False):
    """One down to the brows."""
    on = over_the_brows
    flow = lambda p, n: np.stack([p[:, 0] * 2.0, 0 * p[:, 0] - 0.6, 0 * p[:, 0] - 1.0], 1)              # noqa: E731
    curly = kind != "hair"
    m = Mane.combed(head, 42, on, flow, lambda q: np.clip((q[:, 2] - 1.690) * (1.15 if curly else 1.22), 0.03, 0.115), lambda q: 0.0080 + 0.010 * curly + 0 * q[:, 0], 8,
                    stray=0.5 if curly else 0.16 if ragged else 0.07, sink=0.35, soon=0.35, leaves=lambda q, n: q[:, 2] < 1.722)
    if curly:
        return coat(m, on, 0.36, kind, 41, SPUN, over=True)
    return coat(m, on, 0.36, seed=41, over=True, share=(0.90, 1.04), blunt=(0.0, 0.4) if ragged else (0.15, 0.35), points=7, few=dict(own=0.05))


def hung(head, style):
    """Every style of the table."""
    how = dict(FALLS[style])
    high, many, kind, with_fringe = how.pop("high", 0.0), how.pop("many", 1.0), how.pop("kind", "hair"), how.pop("fringe", False)
    long, wisps, cut, gather = LONG.get(how.pop("long", None)), how.pop("tendrils", 0), how.pop("cut", None), how.pop("gather", 1.0)
    parted, straight = how["parted"], kind == "hair"
    over = (lambda q: q[:, 2] > 1.742) if with_fringe else (lambda q: q[:, 2] > 1.700)                   # (over the forehead: the fringe)
    ends = how["ends"]                                                   # (hair that grows lower than it is cut hangs with nothing: it lay across the neck)
    ground = lambda q: np.maximum(step(q[:, 1], -0.052, -0.040), over(q)) * (long(q) if long else 1) * step(q[:, 2] - np.interp(q[:, 1], (-0.060, 0.010, 0.075), ends), 0.014, 0.022)     # noqa: E731
    p, n = head.scatter(int((130 if straight else 170) * (0.6 if long else 1)), lambda q: step(hairline(q), 0.001, 0.008) * ground(q), 61)
    off = np.random.default_rng(12).uniform(0.008, 0.013, len(p)) * (1 + high / 0.012)
    points = 26 if how.get("wave", (0,))[0] > 0.006 or how.get("crown", 0) > 0.020 else 13
    lines = fallen(head, p, n, off, 61, keep=points, **how)
    lines = evened(lines, points)
    group = (lambda q: (q[:, 0] > parted).astype(float)) if isinstance(parted, float) else None
    m = Mane(head, lines, outward(head, lines), 11, None, group)
    each = dict(over=True)
    if kind == "ringlet":                                                # (between them thinner curls)
        each["thin"] = dict(kind="curl")
    if cut:
        each.update(blunt=cut, share=(0.93, 1.02))
    layers = {k: {**v, "gather": v["gather"] * gather} for k, v in (HANGING if straight else SPUN).items()}
    if points == 26:
        layers = {k: {**v, "points": v["points"] + 6, "ease": 1.15, "soft": 1, "count": int(0.70 * v["count"])} for k, v in layers.items()}
    flow = parting(parted)
    parts = over_collars(head, coat(m, ground, many, kind, 31, layers, **each))
    if with_fringe:
        parts += fringe(head, "curl" if with_fringe == "curl" else "hair", style == "shag")
    if wisps:
        parts += tendrils(head, wisps)
    if style == "antennae":
        parts += [q for x in (-0.020, 0.022) for q in antenna(head, x)]
    if long:                                                             # (clipped below it)
        low = lambda q: step(hairline(q), 0.001, 0.004) * (1 - 0.85 * long(q))                           # noqa: E731
        return [felt(head, lambda q: hairline(q) - 0.012 - 0.018 * (1 - long(q))), under(head, hair.comb), *clipped(head, low, hair.comb, 0.007),
                *edge(head, hair.comb, lambda q: 0.010 + 0 * q[:, 0], lambda q: 0.0015 + 0 * q[:, 0]), *parts]
    if isinstance(parted, float):                                        # (over a parting lies no hair from farther up: it has more of its own)
        seam = lambda q: step(-np.abs(q[:, 0] - parted), -0.018, -0.008) * np.where(q[:, 1] < 0, step(hairline(q), 0.002, 0.007), step(q[:, 2], 1.735, 1.750)) * ground(q)              # noqa: E731   (from the hairline over the crown)
        parts += [patches(head, 72, seam, flow, 24, across=2, along=3), m.cards(180, seam, "hair", "half", (0.0090, 0.0120), 37, gather=0.2, out=-0.003, share=(0.16, 0.26), points=6, own=0.008, low=0.0020, root=0.0012, ease=1.3, over=True),
                  m.cards(156, seam, "hair", "thin", (0.0070, 0.0095), 38, gather=0.3, out=-0.001, share=(0.18, 0.32), points=6, own=0.012, low=0.0024, root=0.0015, ease=1.3, over=True)]
    short = float(ends[2] > 1.560)                                       # (hardly down to the neck: what grows there is no longer)
    begins = lambda q: 1 - (step(q[:, 2], 1.695, 1.705) * step(-q[:, 1], 0.03, 0.05) if with_fringe else 0)       # noqa: E731
    return [felt(head, lambda q: hairline(q) - 0.009), under(head, flow, 150), *edge(head, flow, lambda q: 0.034 - 0.020 * short * step(q[:, 1], 0.010, 0.040), lambda q: 0.0035 + 0 * q[:, 0], stray=0.2, many=0.7, where=begins), *parts]


def tendrils(head, count, ends=1.560, front=False):
    """Thin locks left out at the temples and before the ears; `front`: over the forehead's corners."""
    if front:
        on = lambda q: step(hairline(q), 0.010, 0.014) * (1 - step(hairline(q), 0.022, 0.028)) * step(np.abs(q[:, 0]), 0.026, 0.032) * (1 - step(np.abs(q[:, 0]), 0.044, 0.050)) * step(-q[:, 1], 0.040, 0.050)          # noqa: E731
    else:
        on = lambda q: step(hairline(q), 0.001, 0.003) * (1 - step(hairline(q), 0.008, 0.014)) * step(np.abs(q[:, 0]), 0.050, 0.060) * step(-q[:, 1], 0.020, 0.035) * (q[:, 2] > 1.675)                                  # noqa: E731
    p, n = head.scatter(6, on, 32)
    lines = fallen(head, p, n, np.random.default_rng(31).uniform(0.004, 0.009, len(p)), 33, None, (ends, ends, ends), 0.020, wave=(0.007, 0.070), front=(-0.110 if front else -0.100, 0.050 if front else 0.058), own=0.05, keep=14)
    lines = evened(lines, 14)
    m = Mane(head, lines, outward(head, lines), 34)
    return [m.cards(count, on, "hair", "thin", (0.0055, 0.0080), 35, gather=0.8, points=11, own=0.03, roll=0.6, over=True),
            m.cards(count, on, "hair", "few", (0.0050, 0.0075), 36, gather=0.6, points=11, own=0.05, roll=0.8, over=True)]


def antenna(head, x):
    """A lock that will not lie down: up off the crown, over forward, its end curled."""
    rng, K = np.random.default_rng(int(1000 + x * 1000)), 10
    at = np.array(head.near(np.array(((x, -0.012, 1.84),)))[0][0])
    parts = []
    for dense, many, wide in (("half", 9, 0.013), ("thin", 14, 0.011), ("few", 7, 0.009)):
        a = np.linspace(0, 1, K)[None] * rng.uniform(0.80, 1.05, many)[:, None]
        line = at + np.stack([np.sign(x) * 0.034 * a ** 1.5, -0.052 * a ** 2, 0.085 * np.sin(a * 2.2) - 0.003], -1) + rng.normal(0, 0.0030, (many, 1, 3))
        look = np.repeat(unit(rng.normal(size=(many, 1, 3))), K, 1)
        parts.append(cards(rng, line, look, look, np.full(many, wide), names_of(rng, "curl", dense, line), 0.6, 1.3))
    return parts


def over_collars(head, parts):
    """Cards on what is worn round the neck and on the shoulders."""
    return [(laid(head, p[0]), *p[1:]) for p in parts]


def laid(head, x):
    """Its points (cards', edge by edge) on what is worn round the neck and on the shoulders; what runs close to the neck slips inside. The two
    edges of a card go together: each by itself, a lock lying out over a shoulder was drawn three times as wide."""
    off = np.linalg.norm(x - head.near(x)[0], axis=1)
    k = step(off, 0.012, 0.055) * (1 - step(x[:, 2], 1.60, 1.63))
    move = (collars.over(x, gap=0.0010, soft=0.003) - x) * k[:, None]
    return x + np.repeat((move[::2] + move[1::2]) / 2, 2, 0)


def weigher(head):
    """Its weights: on the skin the skin's, off it the head's down to the jaw, then the neck's, on the shoulders the chest's."""
    def weigh(p):
        bones, w = head.weigh(p)
        k = step(np.linalg.norm(p - head.near(p)[0], axis=1), 0.005, 0.016)[:, None]
        free, z = np.zeros_like(w), p[:, 2]
        top, low = step(z, 1.525, 1.620), 1 - step(z, 1.455, 1.545)
        for name, share in (("head", top), ("neck", (1 - top) * (1 - low)), ("chest", low)):
            free[:, bones.index(name)] = share
        return bones, w * (1 - k) + free * k
    return weigh


STYLES = {k: (lambda head, style=k: hung(head, style)) for k in FALLS}
