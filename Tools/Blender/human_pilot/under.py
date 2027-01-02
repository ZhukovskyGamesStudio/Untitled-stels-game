"""Hair under a hat: pressed flat beneath the lining, let out from its edge down, left out where no one can see it. And hair under a head
torch's straps, which lie over the whole hairstyle and draw it in."""
import numpy as np

import hats
from maths import step

LINING, HIDDEN = 0.0021, 0.008          # the room under a hat for hair, how far in from its edge nothing is seen, metres


class Hat:
    """One hat, or several one mesh of hair must go under (most styles have one file for all of them)."""

    def __init__(self, names, head):
        self.lines, self.head = [hats.BELOW[n] for n in names], head

    def __call__(self, x):
        """Points pressed under the lining: by the hat that comes down farthest there."""
        flat = x.reshape(-1, 3)
        _, n, h = self.head.near(flat)
        below = np.min([f(flat) for f in self.lines], axis=0)
        room = LINING + 0.9 * np.maximum(below - 0.002, 0)
        low = np.maximum(room * (1 - np.exp(-np.maximum(h, 0) / room)), 0.0005)     # (squeezed, not cut off: the layers keep their order)
        return (flat - n * np.maximum(h - low, 0)[:, None]).reshape(x.shape)

    def shows(self, x):
        """Which points come out from under it, or near enough: under any of the hats."""
        return np.max([f(x) for f in self.lines], axis=0) > -HIDDEN


STRAP = "under_torch"                   # the shape key's name: the game sets it while the thing so named is on the head (HumanLookRules.ShapeWeight)
SNUG = (0.0028, 0.0037)                 # the room under the band and under the strap over the crown
EASE, RISE = 0.0035, 0.80               # how far past their edges they hold (a card bends only at its points), how fast the hair swells out from there


def deep(q, h, cell=0.015):
    """How deep the hair is about each point: what most of it round the same place of the skin (`q`) stays under."""
    at = np.unique(np.round(q / cell).astype(int), axis=0) * cell
    near = [np.linalg.norm(q - c, axis=1) for c in at]
    high = np.array([np.percentile(h[d < 1.2 * cell], 85) if (d < 1.2 * cell).any() else 0 for d in near])
    share = np.array([np.exp(-(d / cell) ** 2) for d in near]) + 1e-12
    return (share * high[:, None]).sum(0) / share.sum(0)


STANDS = ("bun", "neatbun", "highbun", "topknot", "frontbun", "pineapple", "mohawk", "loops", "antennae")     # (something stands on the crown: the strap goes into it)
BEHIND = ("bun", "neatbun")                                              # (and into what is tied up at the back of the head: the band)
HIGHER = {"neatbun": (0.0, -0.014, 0.042)}                              # (tied where the battery sits: with the torch on it is tied over the band)


def earless(head, p):
    """Head.near over the skull alone: a strap runs over the ears' tops, not on them."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    if not hasattr(head, "skull"):
        x = head.x
        ear = (np.hypot((x[:, 1] - hats.EAR[0]) / 0.036, (x[:, 2] - hats.EAR[1]) / 0.048) < 1) & (np.abs(x[:, 0]) > 0.045)
        head.skull = BVHTree.FromPolygons([tuple(v) for v in x], [tuple(int(i) for i in f) for f in head.t if not ear[f].any()])
    q, n = (np.array(a) for a in zip(*(head.skull.find_nearest(Vector(v))[:2] for v in p)))
    return q, n, ((p - q) * n).sum(1)


def cards(count, t):
    """Which card each of `count` points is on, by the triangles."""
    at = np.arange(count)
    while True:
        was = at.copy()
        low = at[t].min(1)
        for i in range(3):
            np.minimum.at(at, t[:, i], low)
        at = at[at]
        if (at == was).all():
            return np.unique(at, return_inverse=True)[1]


def strapped(head, o, style=""):
    """Where a hairstyle's points are with a head torch over it (hats.torch: a band round the head, a strap over the crown): held flat under them,
    swelling out on both sides, as they were from some 9 cm away. A bun (STANDS) or a great afro on the crown is not split: the strap goes into it."""
    flat = np.array([v.co[:] for v in o.data.vertices])
    if style in HIGHER:
        _, _, h = head.near(flat)
        knot = flat[(h > 0.025) & (flat[:, 1] > 0.030)]
        far = np.linalg.norm(flat - knot.mean(0), axis=1) - np.percentile(np.linalg.norm(knot - knot.mean(0), axis=1), 95)
        o.data.calc_loop_triangles()
        card, of = cards(len(flat), np.array([t.vertices[:] for t in o.data.loop_triangles])), (far < 0.009) & (h > 0.009)
        flat = flat + np.array(HIGHER[style]) * (np.bincount(card, of) / np.bincount(card) > 0.5)[card][:, None]     # (the knot's cards, whole: the scalp under it keeps its hair)
    q, n, h = head.near(flat)
    over = -hats.TORCH(flat)                                             # (height over the band's middle)
    by = np.nonzero((np.abs(over) < 0.027) & (np.abs(flat[:, 0]) > 0.045))[0]
    if len(by):                                                          # (beside the band the skull is what it lies on; further down the ear)
        share = np.clip((0.027 - np.abs(over[by])) / 0.010, 0, 1)[:, None]
        _, n1, h1 = earless(head, flat[by])
        way = -n[by] * np.maximum(h[by], 0)[:, None] * (1 - share) - n1 * np.maximum(h1, 0)[:, None] * share
        h[by] = np.linalg.norm(way, axis=1)
        n[by] = -way / np.maximum(h[by], 1e-9)[:, None]
    out = np.zeros_like(flat)
    crown, band = np.zeros(len(flat)), 1.0
    if style in BEHIND:
        band = 1 - np.clip((h - 0.015) / 0.020, 0, 1) * np.clip((flat[:, 1] - 0.030) / 0.020, 0, 1)
    some = (np.abs(flat[:, 0]) < 0.10) & (over > -0.09)
    if style in STANDS:
        crown = 1 - np.clip((h - 0.015) / 0.020, 0, 1)
    elif some.any():
        crown[some] = 1 - np.clip((deep(q[some], h[some]) - 0.050) / 0.015, 0, 1)
    for off, hold, snug in ((np.abs(over) - 0.0125, band, SNUG[0]), (np.maximum(np.abs(flat[:, 0]) - 0.0095, 0.006 - over), crown, SNUG[1])):
        room = snug + RISE * np.maximum(off - EASE, 0)
        low = np.maximum(h, 0) / np.sqrt(1 + (np.maximum(h, 0) / room) ** 2)     # (squeezed, not cut off: the layers keep their order)
        far = 1 - np.clip((off - 0.050) / 0.040, 0, 1)
        move = -n * (np.maximum(h - low, 0) * hold * far * far * (3 - 2 * far))[:, None]
        more = np.linalg.norm(move, axis=1) > np.linalg.norm(out, axis=1)
        out[more] = move[more]
    return flat + out


def pressed(hat, arrays, hangs=False):
    """(points, faces, uvs, cards, normals) under a hat. `hangs`: a tail, that comes out from under the edge as it hangs without a hat."""
    v, f, u, c, n = arrays
    v, f = np.asarray(v, float) if hangs else hat(np.asarray(v, float)), [tuple(int(i) for i in q) for q in f]
    show = hat.shows(v)
    was = np.asarray(arrays[0], float)
    torn = lambda q: any(np.linalg.norm(v[a] - v[b]) > max(2 * np.linalg.norm(was[a] - was[b]), 0.020) for a, b in zip(q, q[1:] + q[:1]))      # (half of it held, half let out: a puff of frizz was drawn out to 7 cm)      # noqa: E731
    f = [q for q in f if any(show[i] for i in q) and not torn(q)]
    used = np.unique(np.concatenate([np.array(q) for q in f])) if f else np.zeros(0, int)
    at = np.full(len(v), -1)
    at[used] = np.arange(len(used))
    return v[used], [tuple(int(at[i]) for i in q) for q in f], np.asarray(u)[used], np.asarray(c)[used], np.asarray(n)[used]
