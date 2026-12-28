"""How a hairdo is made by hand, in numbers: strand by strand, laid into cards. (The hairstyles themselves: cuts.py, falls.py, tied.py, beards.py.)

  guides    a hundred or so hairs that lead: each goes the way the style is combed and stands off the skull as high as the style is thick
  hairs     every card is a small clump of hairs that grows where it grows, goes with the guides round it and gathers to its own one on the way:
            the locks come out of this, round — a card lies on the lock's outside and looks from its middle outwards
  layers    `full` cards close to the head (no skin shows), `half` ones for the mass, `thin` ones over them, most of all, `few`: single hairs off
            the outline. Each layer has its own drawings (locks.py) and every card the drawing for its length
  hairline  hairs lying on the skin, thinning out, and short sparse cards out of them; the felt under it all (the only thing without holes)
            begins a centimetre further in, mostly two or three under clipped hair
  counted   how many hairs lie between each point and the light, whichever way it comes: counted once through the finished hair, stored in four
            numbers a point (Hair.shader: the shade inside the hair, its colour in depth, what glows with a lamp behind it)

A part of a hairstyle is (points, faces, uv, card uv, normals, how many hairs deep each point's drawing is, each point's root[, "hangs": a
hat does not press it])"""
import numpy as np

import hair
import locks
from hair import hairline
from locks import AREAS, SIZE
from maths import step, unit
from under import pressed

HAIRS = dict(full=1.7, half=1.4, thin=1.1, few=1.0)                    # how many hairs deep a drawing is where it is not empty


def inside(lo, hi):
    """Where hair grows: from `lo` to `hi` metres inside the hairline more and more of it."""
    return lambda q: step(hairline(q), lo, hi)


def tangent(way, n):
    return unit(way - n * (way * n).sum(-1, keepdims=True))


def walk(head, p, n, flow, long_, leaves=None):
    """Over the skin from p, as `flow(points, normals, share of the way)` combs it: the skin's points and normals, (N, steps + 1, 3) each.
    `leaves(points, normals)`: where it lets go of the skin and hangs on from there (over the ear, off the jaw)."""
    steps, keep = 12, 0.62                                             # (`keep`: how much of its last step's way a hair keeps)
    at, m = p.copy(), n.copy()
    way, off = tangent(flow(at, m, 0.0), m), np.zeros(len(p), bool)
    X, M = [at], [m]
    for i in range(1, steps + 1):
        way = tangent(keep * way + (1 - keep) * tangent(flow(at, m, i / steps), m), m)
        way[off] = unit(0.7 * (X[-1] - X[max(i - 2, 0)])[off] / np.maximum(long_ / steps, 1e-6)[off, None] + np.array((0, 0, -0.35)))
        go = at + way * (long_ / steps)[:, None]
        on, skin, _ = head.near(go)
        at, m = np.where(off[:, None], go, on), np.where(off[:, None], m, skin)
        if leaves is not None and i > 1:
            off = off | leaves(at, m)
        X.append(at)
        M.append(m)
    X, M = np.stack(X, 1), np.stack(M, 1)
    for _ in range(2):                                                 # (over the brow's edge, an ear, the jaw: a hair does not follow every dent)
        X[:, 1:-1] = X[:, 1:-1] * 0.5 + (X[:, :-2] + X[:, 2:]) * 0.25
        M[:, 1:-1] = M[:, 1:-1] * 0.5 + (M[:, :-2] + M[:, 2:]) * 0.25
    return X, unit(M)


def risen(t, soon=0.55, sink=0.20):
    """How far up a hair stands along its way: off the skin at once, over, and a little down again."""
    return (1 - (1 - np.clip(t / soon, 0, 1)) ** 2) * (1 - sink * np.clip((t - soon) / (1 - soon), 0, 1) ** 1.5)


def eased(x, times=2):
    """Lines without corners, their ends where they were: a strip bent at one point is a wire."""
    for _ in range(times):
        x = np.concatenate([x[:, :1], x[:, 1:-1] * 0.5 + (x[:, :-2] + x[:, 2:]) * 0.25, x[:, -1:]], 1)
    return x


def before_the_ears(x, high):
    """Cards that end where an ear begins (what stands well off it goes on over it): (what share of each every point is at now, which are worth having)."""
    K, fine = x.shape[1], 4
    s = np.tile(np.linspace(0, 1, (K - 1) * fine + 1), (len(x), 1))
    y, h = at_share(x, s), at_share(high[..., None], s)[..., 0]
    ear = (np.abs(y[..., 0]) > 0.069) & (np.hypot((y[..., 1] - 0.013) / 0.024, (y[..., 2] - 1.645) / 0.034) < 1) & (h < 0.008)
    end = np.where(ear.any(1), np.maximum(ear.argmax(1) - 1, 0) / (s.shape[1] - 1), 1.0)
    long_ = np.linalg.norm(np.diff(x, axis=1), axis=-1).sum(1)
    return np.linspace(0, 1, K)[None] * end[:, None], (end >= 1) | (long_ * end > 0.005)


def frames(x, n):
    """Along, aside and out at every point of lines."""
    a = unit(np.gradient(x, axis=1))
    n = tangent(n, a)
    return a, np.cross(a, n), n


def at_share(x, s):
    """Lines read at shares s (N, K) of their length."""
    k = x.shape[1] - 1
    i = np.clip((s * k).astype(int), 0, k - 1)
    f = (s * k - i)[..., None]
    r = np.arange(len(x))[:, None]
    return x[r, i] * (1 - f) + x[r, i + 1] * f


def evened(x, points):
    """Lines (N, K, 3) with that many points, evenly along each."""
    s = np.concatenate([np.zeros((len(x), 1)), np.linalg.norm(np.diff(x, axis=1), axis=-1).cumsum(1)], 1)
    t = np.linspace(0, 1, points)
    return np.stack([np.stack([np.interp(t * a[-1], a, q[:, c]) for c in range(3)], 1) for a, q in zip(s, x)]) if len(x) else np.zeros((0, points, 3))


class Mane:
    """The guides of one hairstyle and the cards that go with them."""

    def __init__(self, head, x, out, seed=11, worn=None, group=None):
        """`x`: the guides, (N, K, 3), evenly spaced; `out`: which way is out of the hair along them; `worn`: how high hair may stand at points
        (hair.worn: under the headphones' band and pads); `group`: a number for places on the skin — cards go with guides of their own (a parting)."""
        self.head, self.worn, self.group = head, worn, group
        self.x, self.p, self.t = x, x[:, 0], np.linspace(0, 1, x.shape[1])
        self.long = np.linalg.norm(np.diff(x, axis=1), axis=-1).sum(1)
        self.f = frames(x, out)
        self.way = unit(x[:, -1] - x[:, 0])
        self.tone = np.random.default_rng(seed + 900).uniform(0.70, 1.0, len(x))                         # (each lock a little lighter or darker than the next)

    @classmethod
    def combed(cls, head, count, where, flow, long_, high, seed, stray=0.30, sink=0.20, soon=0.55, leaves=None, worn=None, group=None):
        """Guides that walk over the skull as `flow` combs them. `long_`, `high`: functions of the roots, metres; `stray`: how far each leaves the
        way it is combed (radians, about)."""
        rng = np.random.default_rng(seed)
        p, n = head.scatter(count, where, seed)
        N = len(p)
        off = (rng.normal(0, 1, N) * (stray(p) if callable(stray) else stray))[:, None]
        def own(p, n, t):                                              # (each lock its own way, and that changing as it goes)
            w = tangent(flow(p, n), n)
            return w * np.cos(off * (1 + 0.5 * t)) + np.cross(n, w) * np.sin(off * (1 + 0.5 * t))
        L, H = long_(p) * rng.uniform(0.85, 1.12, N), high(p) * rng.uniform(0.75, 1.25, N)
        x, m = walk(head, p, n, own, L, leaves=leaves)
        x = x + m * (risen(np.linspace(0, 1, x.shape[1]), soon, sink)[None] * H[:, None])[..., None]
        return cls(head, x, m, seed, worn, group)

    def cards(self, count, where, kind, dense, wide, seed, gather=0.62, out=0.0, bulge=0.0, share=(0.72, 1.0), points=7, own=0.10, roll=0.15, low=0.0008, free=0.0, over=False, blunt=None, ease=1.0, root=-0.0012, soft=2):
        """A layer: `count` cards of the drawings `kind_dense`.
        `gather`: how near a card comes to its guide at the end; `out`: metres over the guides' own height, `bulge`: more in the lock's middle;
        `share`: how much of the guide's length; `own`: each card's own wander, a share of its length; `free`: how far it leaves the lock;
        `over`: it goes on over the ears (else it ends before them); `blunt`: how much of the drawing's thin end is cut off (from, to); `ease`: more
        than 1, its points lie closer together near the root (long hair: where it goes round the skull a straight piece would go through it); `root`: how far over the skin it begins (a parting shows where hair comes out);
        `soft`: how often its corners are rounded (it takes from a wave too)."""
        head = self.head
        rng = np.random.default_rng(seed)
        p, n = head.scatter(count, where, seed)
        N = len(p)
        d = np.linalg.norm(p[:, None] - self.p[None], axis=-1)
        if self.group is not None:
            d = d + (self.group(p)[:, None] != self.group(self.p)[None])
        near = np.argsort(d, 1)[:, :4]
        dn = np.take_along_axis(d, near, 1)
        w = 1 / (dn + 0.004) ** 2
        w = w / w.sum(1, keepdims=True)
        r = np.arange(N)
        pick = (rng.random(N)[:, None] > np.cumsum(w ** 1.5 / (w ** 1.5).sum(1, keepdims=True), 1)).sum(1).clip(0, 3)
        lead = near[r, pick]
        # (between guides that part — at the whorl — half of each way is no way: hair stood up there in a tuft)
        agree = step((self.way[near] * self.way[lead][:, None]).sum(-1), 0.25, 0.80)
        agree[r, pick] = 1
        w = w * agree
        w = w / w.sum(1, keepdims=True)
        s = np.linspace(0, 1, points)[None] ** ease * rng.uniform(*share, N)[:, None]
        with_all = p[:, None] + sum(w[:, k, None, None] * (at_share(self.x[near[:, k]], s) - self.x[near[:, k], :1]) for k in range(4))
        G, (a, b, c) = at_share(self.x[lead], s), (unit(at_share(q[lead], s)) for q in self.f)
        o = p - self.x[lead, 0]
        a0, b0 = (q[lead, 0] for q in self.f[:2])
        oa, ob = (o * a0).sum(1), (o * b0).sum(1)
        t = s[..., None]
        shut = 1 - gather * rng.uniform(0.6, 1.25, N)[:, None, None].clip(0, 1) * t ** 1.25
        with_one = G + a * oa[:, None, None] * shut + b * ob[:, None, None] * shut
        k = step(t, 0.05, 0.75) * (1 - free)
        x = with_all * (1 - k) + with_one * k
        # over the lock's middle the cards stand higher and look up, at its sides they look aside: it is round
        half = np.median(dn[:, 0]) * 2.0 + 0.002
        u = np.clip(ob / half, -1, 1)[:, None, None]
        x = x + c * ((out + bulge * (1 - u ** 2)) * step(t, 0.0, 0.45))
        x = x + (np.stack([locks.smooth(rng, s[0] / max(s[0, -1], 1e-6), 1, N) for _ in range(3)], -1)) * own * self.long[lead][:, None, None]
        q, m, h = head.near(x.reshape(-1, 3))
        least = low + 0.0006 * np.tile(np.linspace(0, 1, points), N)
        x = (x.reshape(-1, 3) + m * (np.maximum(least - h, 0) * (np.linalg.norm(x.reshape(-1, 3) - q, axis=1) < 0.012))[:, None]).reshape(x.shape)
        x[:, 0] = p + n * root
        x = eased(x, soft)
        if self.worn is not None:
            q, m, h = head.near(x.reshape(-1, 3))
            may = self.worn(x.reshape(-1, 3))
            x = eased((x.reshape(-1, 3) - m * (np.maximum(h - may, 0) * (may < 1))[:, None]).reshape(x.shape), 1)
        look = c + b * u * 0.9
        tone = self.tone[lead] + rng.normal(0, 0.03, N)
        if not over:
            s, ok = before_the_ears(x, head.near(x.reshape(-1, 3))[2].reshape(x.shape[:2]))
            x, look, c, tone = at_share(x, s)[ok], at_share(look, s)[ok], at_share(c, s)[ok], tone[ok]
        # (which way is out: on the skull as the skin looks; hanging free of it the nearest skin is now the jaw's and now the shoulder's: as the guide does)
        skull = unit(c) if over else head.near(x.reshape(-1, 3))[1].reshape(x.shape)
        v, f, *rest = laid(rng, x, unit(look), skull, rng.uniform(*wide, len(x)), names_of(rng, kind, dense, x), roll, HAIRS[dense], blunt=blunt, tone=tone)
        # (nor may a card's sides go into the skin: at the temple half of a curtain did; and a piece is straight where the skull is round)
        piece = np.linalg.norm(np.diff(x, axis=1), axis=-1).mean(1)
        over_skin = np.repeat(0.0011 + piece ** 2 / (8 * 0.045), 2 * points)
        q, m, h = head.near(v)
        in_ = np.maximum(over_skin - h, 0) * (np.linalg.norm(v - q, axis=1) < 0.012) * (np.arange(len(v)) % (2 * points) > 1)
        v = v + m * in_[:, None]
        if not over and len(f):                                          # (nor into the ear's bowl, from behind it)
            f = f[(hair.in_the_ear(v) & (h < 0.008))[f].sum(1) < 2]
        return v, f, *rest


WOUND = ("curl", "ring", "frizz")


def names_of(rng, kind, dense, x):
    """A drawing for every card, made for about its length."""
    if kind != "hair":
        some = locks.names(kind, dense)
        return [some[i] for i in rng.integers(0, len(some), len(x))]
    L = np.linalg.norm(np.diff(x, axis=1), axis=-1).sum(1)
    by = {k: locks.names(k, dense) for k in ("short", "mid", "long")}
    return [(lambda q: q[rng.integers(len(q))])(by["short" if v < 0.040 else "mid" if v < 0.115 else "long"]) for v in L]


def laid(rng, x, look, skull, wide, names, roll, deep, taper=0.92, blunt=None, tone=1.0):
    """Cards along the lines x, looking the way `look`; `skull`: which way is out of the hair there; `tone`: how light each is."""
    N, K, _ = x.shape
    if not N:
        return np.zeros((0, 3)), np.zeros((0, 4), int), np.zeros((0, 2)), np.zeros((0, 2)), np.zeros((0, 3)), np.zeros(0), np.zeros((0, 3))
    t = np.concatenate([np.zeros((N, 1)), np.linalg.norm(np.diff(x, axis=1), axis=-1).cumsum(1)], 1)
    long_ = np.maximum(t[:, -1], 1e-6)
    t = t / long_[:, None]
    wide = np.minimum(wide, 0.55 * long_)                                # (wider than long, with all of its drawing on it: a chip, not hair)
    along = unit(np.gradient(x, axis=1))
    look = tangent(look, along)
    side = np.cross(along, look)
    for k in range(1, K):                                                # (each cross-section goes on from the one before: where a card stands off the skin,
        s = side[:, k] * np.where((side[:, k] * side[:, k - 1]).sum(1) < 0, -1, 1)[:, None]      # "outwards" says nothing of its sides, and it twisted right round)
        side[:, k] = tangent(s + 0.8 * side[:, k - 1], along[:, k])
    look = np.cross(side, along)
    a = rng.normal(0, roll, N)[:, None, None] + rng.normal(0, roll * 0.7, N)[:, None, None] * t[..., None]
    side, look = side * np.cos(a) + look * np.sin(a), look * np.cos(a) - side * np.sin(a)
    w = (wide[:, None] * np.interp(t, (0, 0.3, 1), (0.85, 1.0, taper)))[..., None] / 2
    area = np.array([AREAS[q] for q in names])
    flip = rng.random(N) < 0.5
    u0, u1 = np.where(flip, area[:, 2], area[:, 0]), np.where(flip, area[:, 0], area[:, 2])
    # (a curl's drawing is not squeezed on a shorter card, its turns would tighten, and no other to less than half: the card has the end of it)
    has = np.array([SIZE[q][1] * (1.0 if q.startswith(WOUND) else 0.5) for q in names])
    use = np.clip(long_ / has, 0.3, 1)[:, None]
    top = area[:, 3:] - (area[:, 3:] - area[:, 1:2]) * (rng.uniform(*blunt, N)[:, None] if blunt else 0)
    v = top - (top - area[:, 1:2]) * use * (1 - t)
    out = hair.outwards(x, skull)
    m = unit(out + look * np.sign((look * out).sum(-1, keepdims=True) + 1e-9))
    V = np.stack([x - side * w, x + side * w], 2).reshape(-1, 3)
    U = np.stack([np.stack([np.repeat(u0[:, None], K, 1), v], -1), np.stack([np.repeat(u1[:, None], K, 1), v], -1)], 2).reshape(-1, 2)
    C = hair.across(np.clip(np.broadcast_to(np.reshape(tone, (-1, 1)), (N, K)), 0, 1), flip)
    i = (np.arange(N)[:, None] * K + np.arange(K - 1)[None]).ravel() * 2
    return V, np.stack([i, i + 1, i + 3, i + 2], 1), U, C, np.repeat(m[:, :, None], 2, 2).reshape(-1, 3), np.full(len(V), deep), np.repeat(x[:, 0], 2 * K, 0)


def patches(head, count, where, comb, seed, wide=0.024, off=(0.0006, 0.0016), names=("skin0", "skin1"), across=3, along=4, long_=None):
    """Hairs on the skin itself, lying as they are combed. (A piece much wider than 2 cm between two points goes through the skull's curve.) `long_`:
    a piece's length, if it is not as long as it is wide."""
    rng = np.random.default_rng(seed)
    p, n = head.scatter(count, where, seed)
    side = wide * rng.uniform(0.85, 1.15, len(p))
    with_these = {**hair.AREAS}
    hair.AREAS.update({k: AREAS[k] for k in names})
    way = comb(p, n) + rng.normal(0, 0.16, p.shape)
    v, f, u, c, m = hair.laid(head, p, n, way, side * ((long_ or wide) / wide), side, list(names), 0.0, (0.02, 1.0), along=along, across=across)
    hair.AREAS.clear()
    hair.AREAS.update(with_these)
    v = v + m * np.repeat(rng.uniform(*off, len(p)), along * across)[:, None]
    # (in a hollow — the nape, behind the jaw — a sheet laid on the skin folds: such a piece stands across the others and shines)
    q = np.asarray(f)
    face = np.cross(v[q[:, 2]] - v[q[:, 0]], v[q[:, 3]] - v[q[:, 1]]) / 2
    size, flat = np.linalg.norm(face, axis=1), np.abs((unit(face) * unit(m[q].sum(1))).sum(1))
    cell = (side ** 2 * ((long_ or wide) / wide) / ((along - 1) * (across - 1)))[q[:, 0] // (along * across)]
    keep = (flat > 0.75) & (size > 0.45 * cell) & ((m[q] * m[q[:, :1]]).sum(-1).min(1) > 0.4)
    return v, q[keep], u, c, m, np.full(len(v), HAIRS["thin"]), v


def felt(head, over, high=None):
    """What lies under it all, deep inside the hair: no holes in it. `high`: how far over the skin (points → metres), where the hair stands off it."""
    v, f, u, c, m = hair.cap(head, over, AREAS["felt0"])
    if high is not None:
        v = v + unit(v - hair.SKULL + (0, 0, 0.03)) * high(v)[:, None]
    return v, f, u, c, m, np.full(len(v), 0.0), v


def under(head, flow, count=210, seed=21, behind=0.007):
    """The hairline: hairs on the skin, thinning out, over the felt's edge; round the ears, where the skin bends sharply, in pieces half as big."""
    back = lambda q: step(q[:, 1], 0.010, 0.050)                         # noqa: E731
    ears = lambda q: step(np.abs(q[:, 0]), 0.058, 0.064) * step(0.052 - np.hypot(q[:, 1] - 0.012, q[:, 2] - 1.650), 0.0, 0.006) * step(q[:, 2], 1.612, 1.622) * step(hairline(q), -0.003, 0.001)              # noqa: E731
    a = patches(head, count, lambda q: step(hairline(q), -0.002 - behind * back(q), 0.004) * (1 - step(hairline(q), 0.020, 0.032)), flow, seed)
    b = patches(head, 170, ears, flow, seed + 1, 0.0115, (0.0005, 0.0014), across=2, along=3)
    return np.concatenate([a[0], b[0]]), np.concatenate([np.asarray(a[1]), np.asarray(b[1]) + len(a[0])]), *(np.concatenate([p, q]) for p, q in zip(a[2:], b[2:]))


def edge(head, flow, long_, high, kind="hair", wide=1.0, stray=0.35, worn=hair.worn, seed=12, many=1.0, gather=0.3, where=None):
    """Out of the hairline: short, sparse cards, close to the skin."""
    on = where or (lambda q: np.ones(len(q)))
    band = lambda q: step(hairline(q), -0.003, 0.001) * (1 - step(hairline(q), 0.006, 0.012)) * on(q)            # noqa: E731
    first = lambda q: step(hairline(q), -0.0055, -0.001) * (1 - step(hairline(q), 0.002, 0.006)) * on(q)         # noqa: E731
    e = Mane.combed(head, 90, band, flow, long_, high, seed, stray=stray, worn=worn)
    return [e.cards(int(240 * many), band, kind, "thin", (0.0060 * wide, 0.0085 * wide), 35, gather=gather, points=4, own=0.05, share=(0.35, 1.0), low=0.0005),
            e.cards(int(200 * many), first, kind, "few", (0.0045 * wide, 0.0070 * wide), 36, gather=gather * 0.6, points=4, own=0.06, share=(0.25, 0.8), low=0.0004)]


def clipped(head, where, flow, long_=0.006, seed=51, count=700):
    """Hair a clipper left: three times over the skin, a little of it standing off."""
    m = Mane.combed(head, 160, where, flow, lambda q: long_ * 1.6 + 0 * q[:, 0], lambda q: 0.35 * long_ + 0 * q[:, 0], seed, stray=0.25, worn=hair.worn)
    return [patches(head, count, where, flow, seed + 1, 0.0175, (0.0008, 0.0014), ("skin0",), 2, 3), patches(head, count, where, flow, seed + 2, 0.0175, (0.0012, 0.0021), across=2, along=3),
            m.cards(int(count * 0.8), where, "beard", "thin", (0.0070, 0.0100), seed + 3, gather=0.0, points=3, own=0.05, share=(0.6, 1.0), low=0.0005)]


LAYERS = dict(                                                          # (the usual coat of a hand's length of hair)
    full=dict(count=230, ground=(0.003, 0.010), wide=(0.018, 0.023), gather=0.35, share=(0.50, 0.75), points=4, own=0.03, out=-0.003),
    half=dict(count=470, ground=(0.001, 0.007), wide=(0.011, 0.015), gather=0.60, bulge=0.0025, points=6, own=0.05),
    thin=dict(count=560, ground=(0.000, 0.005), wide=(0.0075, 0.0105), gather=0.70, out=0.0015, bulge=0.0030, share=(0.70, 1.0), points=7, own=0.07, roll=0.25),
    few=dict(count=240, ground=(-0.001, 0.006), wide=(0.0055, 0.0080), gather=0.35, out=0.003, bulge=0.003, share=(0.75, 1.0), points=6, own=0.14, roll=0.5, free=0.5))


def coat(m, on=None, many=1.0, kind="hair", seed=31, layers=LAYERS, **more):
    """The four layers over a mane's guides. `on`: where on the head (else wherever hair grows); `more`: what is otherwise — in one layer
    (half=dict(points=9)) or in all of them (over=True)."""
    parts, each = [], {k: v for k, v in more.items() if k not in LAYERS}
    for i, (dense, how) in enumerate(layers.items()):
        how = {**how, **each, **more.get(dense, {})}
        lo, hi = how.pop("ground")
        where = lambda q, lo=lo, hi=hi: step(hairline(q), lo, hi) * (on(q) if on else 1)                 # noqa: E731
        parts.append(m.cards(int(how.pop("count") * many), where, how.pop("kind", kind), dense, how.pop("wide"), seed + i, **how))
    return parts


def levelled(head, parts, where, high):
    """An outline without a tuft and without the dent beside it (hair that lies every way piles up here and parts there): round each point of the head
    the hair is as high as `high` (points → metres) says, as measured at its highest ones; it is stretched or pressed, no strand cut."""
    near = 0.022
    at, _ = head.scatter(260, where, 71)
    met = [head.near(v) for v, *_ in parts]
    Q, H = np.concatenate([q for q, _, _ in met]), np.concatenate([h for _, _, h in met])
    is_ = np.array([np.quantile(H[np.linalg.norm(Q - a, axis=1) < near], 0.93) for a in at])
    by = np.clip(high(at) / np.maximum(is_, 1e-3), 0.45, 1.9)
    done = []
    for (v, *rest), (q, m, h) in zip(parts, met):
        w = np.exp(-((q[:, None] - at[None]) ** 2).sum(-1) / (2 * (0.5 * near) ** 2)) + 1e-9
        k = 1 + (w @ by / w.sum(1) - 1) * where(q)
        done.append((v + m * (np.maximum(h, 0) * (k - 1))[:, None], *rest))
    return done


def tube(x, thick, name, sides=6, deep=6.0, out=None, flat=1.0, ways=None):
    """Ropes along lines x (N, K, 3), evenly spaced, `thick` (N, K) their radius: the drawing goes round each and on along it, there and back.
    `sides`: even, or one of them has no width in the picture; `out`: which way its middle looks (N, K, 3); `flat`: how thick that way, a share; `ways`: where in the drawing's length each point is, 0 … 1
    (N, K), else by the length."""
    N, K, _ = x.shape
    a = unit(np.gradient(x, axis=1))
    c = tangent(np.broadcast_to((0.31, 0.17, 0.93), x.shape) if out is None else out, a)
    b = np.cross(a, c)
    turn = np.linspace(0, 2 * np.pi, sides + 1)
    m = b[:, :, None] * np.cos(turn)[:, None] + c[:, :, None] * np.sin(turn)[:, None] * flat
    v = x[:, :, None] + m * thick[..., None, None]
    m = unit(b[:, :, None] * np.cos(turn)[:, None] * flat + c[:, :, None] * np.sin(turn)[:, None])
    fold = lambda q: 1 - np.abs(q % 2 - 1)                               # noqa: E731
    if ways is None:
        s = np.concatenate([np.zeros((N, 1)), np.linalg.norm(np.diff(x, axis=1), axis=-1).cumsum(1)], 1) / SIZE[name][1]
        ways = fold(s + np.random.default_rng(N).uniform(0, 2, N)[:, None])
    A = AREAS[name]
    u = np.stack([A[0] + (A[2] - A[0]) * (0.03 + 0.94 * np.broadcast_to(fold(turn / np.pi), (N, K, sides + 1))),
                  np.broadcast_to((A[1] + (A[3] - A[1]) * (0.004 + 0.992 * ways))[..., None], (N, K, sides + 1))], -1)
    i, k, j = np.meshgrid(np.arange(N), np.arange(K - 1), np.arange(sides), indexing="ij")
    at = ((i * K + k) * (sides + 1) + j).ravel()
    n = N * K * (sides + 1)
    return v.reshape(-1, 3), np.stack([at, at + 1, at + sides + 2, at + sides + 1], 1), u.reshape(-1, 2), np.tile((0.02, 1.0), (n, 1)), m.reshape(-1, 3), np.full(n, deep), np.repeat(x[:, 0], K * (sides + 1), 0)


def plaits(x, out, thick, flat, name, points=6):
    """A braid along one line x (K, 3): `thick` half its width there, `flat` its other half, a share. The drawing begins again where it ends (its
    end is its beginning), each time a piece of its own."""
    s = np.concatenate([[0], np.linalg.norm(np.diff(x, axis=0), axis=1).cumsum()])
    one = SIZE[name][1] * 2 * np.median(thick) / SIZE[name][0]
    many = max(int(round(s[-1] / one)), 1)
    at = (np.arange(many)[:, None] + np.linspace(0, 1, points)[None]) * s[-1] / many
    read = lambda q: np.stack([np.interp(at, s, q[:, c]) for c in range(3)], -1)                         # noqa: E731
    v, *rest = tube(read(x), np.interp(at, s, thick), name, out=unit(read(out)), flat=flat, ways=np.tile(np.linspace(0, 1, points), (many, 1)))
    ring = v.reshape(many, points, -1, 3)                         # (two pieces meet in one ring)
    ring[:-1, -1] = ring[1:, 0] = (ring[:-1, -1] + ring[1:, 0]) / 2
    return ring.reshape(-1, 3), *rest


def coiled(at, axis, size=1.0, seed=5, many=1.0, points=6):
    """Hair wound into a knot on itself, once and three quarters round: what holds it is inside. `many`: how many cards, a share."""
    rng = np.random.default_rng(seed)
    e = unit(np.cross(axis, (1.0, 0, 0.2)))
    g = np.cross(axis, e)
    def path(s):                                                         # (from its foot on the head inwards and up)
        a = 2 * np.pi * 1.75 * s
        ring = np.cos(a)[..., None] * e + np.sin(a)[..., None] * g
        return at + ring * (size * (0.0200 - 0.0150 * s ** 1.3))[..., None] + axis * (size * (0.0060 + 0.0165 * s))[..., None], ring
    fat = lambda s: size * (0.0125 - 0.0020 * s)                         # noqa: E731
    s = np.linspace(0, 1, 26)
    x, _ = path(s)
    parts = [tube(x[None], fat(s)[None] * 0.86, "felt0", deep=5.0)]
    for dense, count, wide, off, long_ in (("full", 70, (0.012, 0.016), 0.0, (0.030, 0.045)), ("half", 95, (0.009, 0.013), 0.0008, (0.040, 0.060)), ("thin", 95, (0.007, 0.010), 0.0016, (0.045, 0.070)), ("few", 34, (0.006, 0.008), 0.0030, (0.035, 0.060))):
        N, K = int(count * many * size ** 1.3), points
        t = np.linspace(0, 1, K)[None]
        s = np.clip(rng.uniform(-0.12, 0.97, N)[:, None] + t * rng.uniform(*long_, N)[:, None] / 0.150, 0, 1.03)
        x, ring = path(s)
        side = rng.uniform(-0.9, 2.6, N)[:, None] + t * rng.uniform(-0.5, 1.1, N)[:, None]
        m = ring * np.cos(side)[..., None] + axis * np.sin(side)[..., None]
        x = x + m * (fat(s) + off * size * (1 + (t * 2.5 if dense == "few" else 0)))[..., None]
        parts.append(laid(rng, x, m, m, rng.uniform(*wide, N) * size ** 0.5, names_of(rng, "hair", dense, x), 0.15, HAIRS[dense]))
    return parts


# --------------------------------------------------------------------------- how much hair lies before every point

CELL, LEAST = 0.0025, np.array((-0.145, -0.175, 1.38))
SHAPE = np.array((116, 148, 200))


def _dots(count):
    i = np.arange(count) + 0.5
    a, z = np.pi * (1 + 5 ** 0.5) * i, 1 - 2 * i / count
    r = np.sqrt(1 - z * z)
    return np.stack([r * np.cos(a), r * np.sin(a), z], 1)


def _put(grid, x, mass):
    i = np.floor((x - LEAST) / CELL).astype(int)
    ok = ((i >= 0) & (i < SHAPE)).all(1)
    np.add.at(grid, tuple(i[ok].T), mass[ok] if np.ndim(mass) else mass)


def _strewn(tri, each):
    """Points strewn evenly over triangles (T, 3, …), about one per `each` square metres: (values, whose, the area each stands for)."""
    size = np.linalg.norm(np.cross(tri[:, 1, :3] - tri[:, 0, :3], tri[:, 2, :3] - tri[:, 0, :3]), axis=1) / 2
    many = np.maximum(np.ceil(size / each).astype(int), 1)
    who = np.repeat(np.arange(len(tri)), many)
    rng = np.random.default_rng(1)
    r1, r2 = np.sqrt(rng.random(len(who))), rng.random(len(who))
    b = np.stack([1 - r1, r1 * (1 - r2), r1 * r2], 1)
    return np.einsum("ij,ijk->ik", b, tri[who]), who, (size / many)[who]


def counted(head, v, f, u, deep, alpha):
    """Four numbers for every point: the hairs crossed on the way out of the hair towards l are about max(0, a + b · l) — a, and b in the point's
    own axes (`stored`: across the card, along it, its normal: so it turns with the head and goes with every slider). `alpha`: the atlas' own."""
    t = np.array([(q[0], q[i], q[i + 1]) for q in f for i in range(1, len(q) - 1)])
    grid = np.zeros(SHAPE, np.float32)
    hold = np.concatenate([v, u, deep[:, None]], 1)
    x, _, area = _strewn(hold[t], 0.8e-6)
    h, w = alpha.shape
    a = alpha[np.clip(((1 - x[:, 4]) * h).astype(int), 0, h - 1), np.clip((x[:, 3] * w).astype(int), 0, w - 1)]
    _put(grid, x[:, :3], a * x[:, 5] * area / CELL ** 2)
    # the head: nothing comes through it (a shell a little under its skin, or it stood in its own hair's light)
    s = head.x[head.t] - head.soft[head.t] * 0.0065
    y, _, area = _strewn(s, 1.5e-6)
    _put(grid, y, 12.0 * area / CELL ** 2)
    for axis in range(3):
        grid = (np.roll(grid, 1, axis) + 2 * grid + np.roll(grid, -1, axis)) / 4
    dirs = _dots(64)
    C = np.zeros((len(v), len(dirs)), np.float32)
    for j, l in enumerate(dirs):
        for k in range(1, 60):
            i = np.floor((v + l * CELL * (k + 0.4) - LEAST) / CELL).astype(int)
            ok = ((i >= 0) & (i < SHAPE)).all(1)
            if not ok.any():
                break
            C[ok, j] += grid[tuple(i[ok].T)]
    # the fit counts what is nearly free most: whether five hairs or nine, it is dark
    W = np.exp(-0.30 * C) + 0.03
    A = np.concatenate([np.ones((len(dirs), 1)), dirs], 1)
    M = np.einsum("nj,ja,jb->nab", W, A, A) + np.eye(4) * 1e-3
    q = np.linalg.solve(M, np.einsum("nj,ja,nj->na", W, A, np.minimum(C, 14.0))[..., None])[..., 0]
    return q


def axes(v, f, u, n):
    """Every point's own axes as the game has them: across its card (the way u goes), along it, its normal. Which hand they are of the import
    takes off the picture alone: mirrored on the face or not (so the faces must look where the normals do: hair.facing)."""
    T, hand = np.zeros_like(v), np.zeros(len(v))
    for q in f:
        i, j, k = q[0], q[1], q[2] if len(q) == 3 else q[3]
        e1, e2, d1, d2 = v[j] - v[i], v[k] - v[i], u[j] - u[i], u[k] - u[i]
        det = d1[0] * d2[1] - d2[0] * d1[1]
        if abs(det) < 1e-14:
            continue
        for p in q:
            T[p] += (e1 * d2[1] - e2 * d1[1]) / det
            hand[p] += np.sign(det)
    T = tangent(T, n)
    return T, np.cross(n, T) * np.where(hand < 0, -1.0, 1.0)[:, None], n


def stored(head, arrays, deep, alpha):
    """The arrays with their count: (vertices, faces, uv, card uv, normals, count (V, 2), way (V, 2))."""
    v, f, u, c, n = arrays
    f = hair.facing(v, f, n)
    q = counted(head, v, f, u, deep, alpha)
    q[deep == 0] = np.stack([np.clip(q[deep == 0, 0], 0.9, 1.5)] + [0 * q[deep == 0, 0]] * 3, 1)           # (the felt: dark from every side)
    T, B, N = axes(v, f, u, unit(n))
    b = np.stack([(q[:, 1:] * e).sum(1) for e in (T, B, N)], 1)
    q = np.concatenate([q[:, :1], b], 1).astype(np.float32)
    return v, f, u, c, n, q[:, :2], q[:, 2:]


def atlas(folder):
    """The atlas' alpha (rows from the top), as the bake reads it."""
    import os

    import bpy
    im = bpy.data.images.load(os.path.join(folder, "maps", "locks.png"))
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32)
    im.pixels.foreach_get(a)
    return a.reshape(im.size[1], im.size[0], 4)[::-1, :, 3].copy()


def joined(parts):
    """hair.joined, with how many hairs deep every point's drawing is, and its root."""
    whole = hair.joined([p[:5] for p in parts])
    deep, root = [], []
    for v, f, *_, d, r in parts:
        on = np.zeros(len(v), bool)
        on[[int(i) for q in f for i in q]] = True
        deep.append(d[on])
        root.append(r[on])
    return whole, np.concatenate(deep), np.concatenate(root)


def made(head, parts, hat, folder, sheen=1.7, weigh=None, by_root=False):
    """The finished hair of a hairstyle's parts, under a hat or none: the game's mesh. `weigh`: what it goes with (falls.weigher: what hangs);
    `by_root`: with the skin it grows on, all of its length."""
    parts = [p for p in parts if len(p[1])]
    if hat:
        parts = [(*q, np.full(len(q[0]), p[5][0]), q[0]) for p, q in ((p, pressed(hat, p[:5], len(p) > 7)) for p in parts) if len(q[1])]      # (all of a part is as deep)
    whole, deep, root = joined([p[:7] for p in parts])
    o = hair.mesh("hair", stored(head, whole, deep, atlas(folder)), head, lambda v: (weigh or head.weigh)(root if by_root else v))
    o["sheen"], o["strands"] = sheen, "locks"                            # (its shine is gone deep in the hair: what lies outside may have all of it)
    return o
