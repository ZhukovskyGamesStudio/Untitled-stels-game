"""Hair that hangs: from a parting down over the skull to its widest and from there straight down, on to the collar and the shoulders.

Every style is a row of FALLS: where it is parted, where it ends before, beside and behind him, how much of it ends higher up (layers),
its waves, how its ends turn, how far it stands off the skull, how far its curtains hang before the cheeks. (The bob was the first; the
sculpts these styles had before were wigs: one thick shell from the crown to the ends, half over the face.)"""
import numpy as np

import collars
from hair import WHORL, cap, close, edge, grow, hairline, nape
from hair import laid as flat
from maths import step, unit

LOCKS = [f"lock{i}" for i in range(6)]
WAVES = ["wave0", "wave1", "lock1", "lock4"]
CURLS = ["curl0", "curl1", "curl2"]
JAW = 1.572
WIDEST = 1.712                          # the height hair hangs free from

# parted: the parting's x; ends: the heights it is cut at before, beside and behind him; uneven: ± that; layers: which share of the locks ends
# up to how much higher; wave: how far, how long (metres); flick: how far the ends turn out (< 0: in); high: how much farther off the skull;
# front: how far forward its curtains hang (y), how near the face's middle (x); fringe: one over the brows; areas: its strands' drawings;
# parted None: from the whorl to all sides, "back": off the forehead; crown: how high it stands on the skull; eye: how near the middle
# it hangs on his right, over the eye; long: where it is long at all, the rest is cropped; ropes: so many thick ones instead of locks; keep: points along each
FALLS = {
    "bob": dict(parted=0.010, ends=(JAW, JAW, JAW), uneven=0.006, flick=-0.010, fringe=True),
    "long": dict(parted=0.004, ends=(1.478, 1.470, 1.450), uneven=0.014, layers=(0.30, 0.12), wave=(0.003, 0.110), front=(-0.062, 0.060), many=0.92),
    "veil": dict(parted=-0.014, ends=(1.530, 1.524, 1.518), uneven=0.006, flick=-0.006, front=(-0.060, 0.060)),
    "curtains": dict(parted=0.026, ends=(1.552, 1.542, 1.540), uneven=0.012, layers=(0.35, 0.09), front=(-0.082, 0.054), eye=0.030, high=0.005, crown=0.006, wave=(0.004, 0.120)),
    "sidepart": dict(parted=0.036, ends=(1.622, 1.596, 1.580), uneven=0.010, layers=(0.45, 0.07), front=(-0.070, 0.058), high=0.006, wave=(0.003, 0.080)),
    "layered": dict(parted=0.016, ends=(1.560, 1.532, 1.522), uneven=0.012, layers=(0.65, 0.13), front=(-0.066, 0.058), flick=0.006, high=0.003),
    "loose": dict(parted=-0.022, ends=(1.500, 1.494, 1.496), uneven=0.014, layers=(0.35, 0.09), wave=(0.0085, 0.165), front=(-0.064, 0.059), high=0.004, areas=WAVES, many=0.86),
    "wavy": dict(parted=0.002, ends=(1.548, 1.538, 1.530), uneven=0.012, layers=(0.40, 0.08), wave=(0.0120, 0.115), front=(-0.066, 0.060), high=0.007, areas=WAVES, many=0.86),
    "flipped": dict(parted=0.022, ends=(1.566, 1.556, 1.550), uneven=0.007, flick=0.052, front=(-0.060, 0.060), high=0.003),
    "shag": dict(parted=0.0, ends=(1.590, 1.556, 1.540), uneven=0.014, layers=(0.75, 0.15), wave=(0.004, 0.070), fringe=True, flick=0.010, high=0.005),
    "feathered": dict(parted=0.0, ends=(1.600, 1.566, 1.552), uneven=0.010, layers=(0.55, 0.11), flick=0.018, front=(-0.056, 0.064), high=0.006),
    "ringlets": dict(parted=0.010, ends=(1.546, 1.536, 1.530), uneven=0.014, layers=(0.45, 0.10), wave=(0.0100, 0.042), front=(-0.064, 0.061), high=0.011, areas=CURLS),
    "curls": dict(parted=0.0, ends=(1.622, 1.590, 1.574), uneven=0.014, layers=(0.55, 0.09), wave=(0.0115, 0.040), front=(-0.076, 0.050), high=0.012, crown=0.010, areas=CURLS, fringe="curl"),
    "antennae": dict(parted=0.0, ends=(1.606, 1.584, 1.570), uneven=0.014, layers=(0.55, 0.08), wave=(0.0105, 0.044), front=(-0.070, 0.054), high=0.010, crown=0.006, areas=CURLS, fringe="curl"),
    "ringed": dict(parted=0.004, ends=(1.628, 1.596, 1.556), uneven=0.020, layers=(0.60, 0.08), wave=(0.0135, 0.052), front=(-0.092, 0.034), high=0.010, crown=0.008, areas=CURLS, many=0.72),
    "coils": dict(parted=0.050, ends=(1.664, 1.622, 1.640), uneven=0.010, layers=(0.50, 0.05), wave=(0.0100, 0.030), front=(-0.130, 0.0), high=0.013, crown=0.014, areas=CURLS, long="right", many=0.68, keep=12),
    "rolls": dict(parted=-0.010, ends=(1.592, 1.566, 1.552), uneven=0.012, layers=(0.55, 0.09), wave=(0.0090, 0.150), front=(-0.082, 0.046), high=0.014, crown=0.018, many=0.92),
    "sweep": dict(parted=0.046, ends=(1.676, 1.650, 1.660), uneven=0.008, layers=(0.40, 0.03), front=(-0.130, 0.0), high=0.006, crown=0.010, long="top"),
    "bouffant": dict(parted="back", ends=(1.560, 1.548, 1.536), uneven=0.012, layers=(0.30, 0.10), front=(-0.040, 0.066), high=0.003, crown=0.030, flick=0.010, tendrils=26, many=0.92, keep=14),
    "dreads": dict(parted=None, ends=(1.698, 1.610, 1.560), uneven=0.014, front=(-0.140, 0.0), high=0.006, crown=0.010, long="top", ropes=104, keep=14),
}
LONG = {"top": lambda q: step(q[:, 2], 1.728, 1.740), "right": lambda q: step(-q[:, 0], -0.050, -0.040) * step(q[:, 2], 1.690, 1.705)}


def outward(head, lines):
    """Which way the cards look at every point of their lines: off the skull, and under the jaw from his middle (there the nearest skin is his
    neck's, his jaw's or his shoulder's by turns, and a card turned over itself between two points)."""
    x = lines.reshape(-1, 3)
    free = step(1.690 - x[:, 2], 0, 0.050)[:, None]
    return unit(head.near(x)[1] * (1 - free) + unit(x * (1, 1, 0) - (0, 0.012, 0)) * free)


def fallen(head, p, n, off, seed, parted, ends, uneven=0.006, layers=(0, 0), wave=(0, 1), flick=0.0, front=(-0.044, 0.056), crown=0.0, eye=None, locks=0, own=0.10, tight=(0.08, 0.36), keep=9, stride=0.0095):
    """Hair from roots p, `off` over the skull: (lines (n, keep, 3), which roots have one)."""
    rng = np.random.default_rng(seed)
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
            flow = np.stack([at[:, 0] * 5, 0 * free + 1, -0.25 - 0.5 * free], 1) + stray
        else:
            side = np.where(at[:, 0] > parted, 1.0, -1.0) * step(np.abs(at[:, 0] - parted), -0.004, 0.004)
            back = step(at[:, 1], 0.010, 0.060)
            flow = np.stack([side * (1 - 0.75 * back), 0.16 + 0.9 * back, -0.55 - 0 * back], 1) + stray
        flow = unit(flow - cn * (flow * cn).sum(1, keepdims=True))
        in_ = unit(at * (1, 1, 0) - (0, 0.012, 0)) * step(1.690 - at[:, 2], 0, 0.05)[:, None]
        fall = np.array((0, 0, -1.0)) + 0.30 * stray * (1, 1, 0) - 0.14 * in_                 # (under the skull it leans to the neck)
        at = at + unit(flow * (1 - free[:, None]) + fall * free[:, None]) * stride
        c, cn, d = head.near(at)
        want = (off + crown * step(hairline(c), 0.0, 0.050) * step(c[:, 2], 1.680, 1.750)) * np.sin(np.clip(i / 7, 0, 1) * np.pi / 2)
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
    lead = np.arange(N)
    if locks:
        pick = rng.choice(N, min(locks, N), replace=False)
        lead = pick[np.argmin(((q[:, None, 12] - q[pick, 12][None]) ** 2).sum(-1), 1)]
        t = np.minimum(np.arange(steps + 1) * stride / 0.24, 1)[None, :, None] ** 1.5
        q = q + (q[lead] - q) * t * rng.uniform(*tight, (N, 1, 1)) * (np.linalg.norm(q[lead, 12] - q[:, 12], axis=1) < 0.030)[:, None, None]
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
    if wave[0]:                                                          # (hairs of a lock wave together)
        a = 2 * np.pi * s / wave[1] + (rng.uniform(0, 6.28, N)[lead] + rng.normal(0, 0.35, N))[:, None]
        x = x + (along * np.sin(a)[..., None] + round_ * (0.7 * np.cos(a) + 0.3)[..., None]) * (wave[0] * k)[..., None]
    tip = step(s - s[:, -1:], -0.065, 0.0) ** 1.5
    x = (x + round_ * (flick * tip)[..., None] + (0, 0, 1.0) * (0.35 * max(flick, 0) * tip)[..., None])[ok]
    p = x[:, 1:].reshape(-1, 3)                                          # (turned in, not into the neck; the skin ends in a rim there: what hangs past it is not inside)
    c, cn, d = head.near(p)
    x[:, 1:] += (cn * (np.maximum(0.0015 - d, 0) * (np.linalg.norm(p - c, axis=1) < 0.010))[:, None]).reshape(x[:, 1:].shape)
    return x, ok


def fringe(head, uneven=0.0):
    """A straight fringe down to the brows; `uneven`: how raggedly it is cut."""
    rng = np.random.default_rng(8)
    front = lambda q: step(-q[:, 1], 0.030, 0.045) * step(q[:, 2], 1.722, 1.734) * (1 - step(np.abs(q[:, 0]), 0.046, 0.056)) * (1 - step(q[:, 2], 1.772, 1.786))      # noqa: E731
    def comb(p, n):
        way = np.array((0.0, -0.6, -1.0)) + np.stack([p[:, 0] * 2.0, p[:, 0] * 0, p[:, 0] * 0], 1)
        way = way - n * (way * n).sum(1, keepdims=True)
        return unit(way + (0, 0, -0.35))
    parts = []
    for count, off, wide, shade, seed in ((70, (0.004, 0.006), 0.017, (0.45, 0.60), 41), (120, (0.007, 0.012), 0.013, (0.70, 1.0), 42), (26, (0.010, 0.016), 0.012, (1.0, 1.0), 43)):
        p, n = head.scatter(count, front, seed)
        L = np.clip((p[:, 2] - rng.uniform(1.684, 1.694 + uneven, len(p))) * 1.28, 0.03, 0.12)
        parts.append((grow(head, p, n, L, 0.5, rng.uniform(*off, len(p)), seed, steps=7, own=0.06 + 6 * uneven, curl=0.05, droop=0.5, comb=comb, worn=lambda q: np.ones(len(q))), np.full(len(p), wide), 0.85,
                      ["loose0"] if seed == 43 else LOCKS, rng.uniform(*shade, len(p)), 0.10, head, seed + 1))
    return parts


def hanging(head, style):
    """(cards to be, what lies on the skin): as every cut of cuts.py."""
    how = dict(FALLS[style])
    high, many, areas, with_fringe = how.pop("high", 0.0), how.pop("many", 1.0), how.pop("areas", LOCKS), how.pop("fringe", False)
    long, ropes, wisps = LONG.get(how.pop("long", None)), how.pop("ropes", 0), how.pop("tendrils", 0)
    keep = how.pop("keep", None)
    rng = np.random.default_rng(12)
    long_ = min(how["ends"]) < 1.56
    over = (lambda q: q[:, 2] > 1.742) if with_fringe else (lambda q: q[:, 2] > 1.700)                                   # (over the forehead: the fringe)
    all_over = lambda q: step(hairline(q), 0.001, 0.008) * np.maximum(step(q[:, 1], -0.052, -0.040), over(q))           # noqa: E731
    grown = (lambda q: all_over(q) * long(q)) if long else all_over
    fat, loose = 1.25 if areas is not LOCKS else 1.0, ["loose0", "loose1"] if areas is not CURLS else ["curl2", "loose1"]
    parts = []
    if ropes:
        parts += roped(head, grown, ropes, how, high, keep)
    for count, off, wide, shade, seed, more in () if ropes else ((180, (0.004, 0.007), (0.018, 0.023), (0.54, 0.68), 61, {}), (430, (0.008, 0.014), (0.011, 0.017), (0.72, 0.95), 62, dict(locks=90)),
                                                (170, (0.013, 0.018), (0.008, 0.012), (0.88, 1.08), 63, dict(locks=60, own=0.16)), (60, (0.011, 0.018), (0.011, 0.016), (1.0, 1.0), 64, dict(own=0.28 if how.get("crown", 0) < 0.02 else 0.13))):
        p, n = head.scatter(int(count * many), grown, seed)
        o = rng.uniform(*off, len(p))
        lines, ok = fallen(head, p, n, o * (1 + high / 0.014), seed, **{**how, **more, **({"uneven": how["uneven"] + 0.008} if seed == 64 else {})}, keep=keep or ((13 if areas is WAVES else 10) if long_ else 9))
        m = len(lines)
        parts.append((lines, rng.uniform(*wide, m) * fat, 0.85 if seed < 64 else 1.0, areas if seed < 64 else loose, rng.uniform(*shade, m), 0.10 if seed < 64 else 0.4, head, seed + 20,
                      outward(head, lines)))                              # (told which way they look, they lie over the ears too)
    if with_fringe == "curl":                                            # (a roll of curls over the forehead)
        p, n = head.scatter(150, lambda q: step(-q[:, 1], 0.020, 0.035) * step(q[:, 2], 1.724, 1.736) * (1 - step(np.abs(q[:, 0]), 0.050, 0.062)), 71)
        lines, _ = fallen(head, p, n, rng.uniform(0.012, 0.026, len(p)), 72, **{**how, "parted": None, "ends": (1.700, 1.690, 1.690), "front": (-0.140, 0.0), "layers": (0, 0), "locks": 30}, keep=8)
        m = len(lines)
        parts.append((lines, rng.uniform(0.012, 0.019, m), 0.85, areas, rng.uniform(0.66, 1.0, m), 0.2, head, 73, outward(head, lines)))
    elif with_fringe:
        parts = fringe(head, 0.012 * (style == "shag")) + parts
    if wisps:
        parts += tendrils(head, wisps)
    if style == "antennae":
        parts += [antenna(head, x) for x in (-0.020, 0.022)]
    if long:                                                             # (cropped below it)
        p, n = head.scatter(560, lambda q: step(hairline(q), 0.001, 0.003) * (1 - 0.8 * long(q)), 15)
        return parts, [*edge(head, 7), *close(head, p, n, 5), *nape(head), cap(head, lambda q: np.minimum(hairline(q) - 0.009, 0.02 * long(q) - 0.004), 0.42)]
    return parts, [*nape(head), *begun(head, how["parted"], bool(with_fringe)), cap(head, lambda q: hairline(q) - 0.006, 0.40)]


def roped(head, grown, count, how, high, points):
    """Dreadlocks: each a rope of hair, two bands crosswise."""
    rng = np.random.default_rng(14)
    p, n = head.scatter(count * 6, grown, 65)
    keep = []
    for i in range(len(p)):                                              # (evenly over the head: a rope takes all the hair round it)
        if len(keep) < count and all(((p[i] - p[j]) ** 2).sum() > 0.0095 ** 2 for j in keep):
            keep.append(i)
    p, n = p[keep], n[keep]
    lines, _ = fallen(head, p, n, rng.uniform(0.006, 0.020, len(p)) + high, 66, **how, own=0.16, keep=points)
    m, a = len(lines), unit(np.gradient(lines, axis=1)).reshape(-1, 3)
    out = outward(head, lines)
    out = unit(out - a * (out * a).sum(1, keepdims=True))
    wide, shade = rng.uniform(0.0140, 0.0185, m), rng.uniform(0.60, 1.0, m)
    return [(lines, wide, 0.80, ["rope0", "rope1"], shade, 0.0, head, 67, out), (lines, wide, 0.80, ["rope0", "rope1"], shade * 0.8, 0.0, head, 68, np.cross(a, out))]


def tendrils(head, count, ends=1.560):
    """Thin locks left out at the temples and before the ears."""
    rng = np.random.default_rng(31)
    p, n = head.scatter(count, lambda q: step(hairline(q), 0.001, 0.003) * (1 - step(hairline(q), 0.008, 0.014)) * step(np.abs(q[:, 0]), 0.050, 0.060) * step(-q[:, 1], 0.020, 0.035) * (q[:, 2] > 1.675), 32)
    lines, _ = fallen(head, p, n, rng.uniform(0.004, 0.009, len(p)), 33, None, (ends, ends, ends), 0.020, wave=(0.007, 0.070), front=(-0.100, 0.058), locks=4, own=0.05, tight=(0.5, 0.8), keep=10)
    return [(lines, rng.uniform(0.006, 0.009, len(lines)), 0.7, ["loose0", "loose1"], rng.uniform(0.8, 1.0, len(lines)), 0.2, head, 34)]


def antenna(head, x):
    """A lock that will not lie down: up off the crown, over forward, its end curled."""
    rng, N, K = np.random.default_rng(int(1000 + x * 1000)), 26, 9
    at = np.array(head.near(np.array(((x, -0.012, 1.84),)))[0][0])
    a = np.linspace(0, 1, K)[None] * rng.uniform(0.85, 1.05, N)[:, None]
    up = 0.085 * np.sin(a * 2.2)
    line = at + np.stack([np.sign(x) * 0.034 * a ** 1.5, -0.052 * a ** 2, up - 0.003], -1)
    turn = a * 0.115 * 2 * np.pi / 0.040 + rng.normal(0, 0.5, (N, 1))
    line = line + rng.normal(0, 0.0030, (N, 1, 3)) + np.stack([np.sin(turn), np.cos(turn), 0 * turn], -1) * 0.0045 * step(a, 0.1, 0.5)[..., None]
    return line, rng.uniform(0.009, 0.013, N), 0.7, ["curl0", "curl1", "loose1"], rng.uniform(0.7, 1.0, N), 0.4, head, 91, np.repeat(unit(rng.normal(size=(N, 1, 3))), K, 1)


def begun(head, parted, with_fringe):
    """Where it begins over the forehead and the temples: single hairs on the skin, combed away from the parting — no edge, no corner."""
    rng, rows = np.random.default_rng(19), []
    line = lambda q: step(hairline(q), -0.004, 0.0) * (1 - step(hairline(q), 0.006, 0.012)) * (1 - step(q[:, 1], 0.00, 0.02)) * (not with_fringe or q[:, 2] < 1.70)               # noqa: E731
    for count, off, seed in ((190, 0.0010, 16), (190, 0.0024, 17)):
        q, m = head.scatter(count, line, seed)
        if parted == "back":
            way = np.stack([q[:, 0] * 5, 0 * q[:, 0] + 1, 0 * q[:, 0] + 0.8], 1)
        else:
            side = np.where(q[:, 0] + rng.normal(0, 0.005, len(q)) > (parted or 0.0), 1.0, -1.0)
            way = np.stack([side, 0.45 + 0 * side, -0.35 - 1.2 * step(1.715 - q[:, 2], 0, 0.03)], 1)
        way = way + rng.normal(0, 0.14, q.shape)
        rows.append(flat(head, q, m, way, rng.uniform(0.026, 0.042, len(q)), rng.uniform(0.014, 0.019, len(q)), ["loose0", "loose1", "lock5"], off, (0, 0.50), along=3, across=2, start=0.0))
    return rows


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
