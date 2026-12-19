"""Sculpted hairstyles (human_hair/<style>.npz: closed locks of hair with their own maps, all made on one stand head,
_stand.npz) put on the game's human as wardrobe items of the hair slot, beside the hairstyles of cards (human.py item_hair).

  blender -b --factory-startup --python Tools/Blender/human_hairpack.py -- <out: Art/Models/Humans> [style,…|all] [stats=<file>]

Each style gives two files: human_base__<style>.fbx and human_base__<style>@hat.fbx — the same hair pressed flat where any of
the hats (HATS) is and left out where every one of them hides it (HumanWardrobe.WearHair: one cut for all of them, for their
lower edges run within a centimetre and a half of each other). The maps are human_hairpack_maps.py's.

How a style gets from the stand to the figure:
  * the two heads differ — the figure's ears lie lower, its hairline over the forehead higher —, so the skull is matched by the
    hairline (LINE: its height round the head on both), not by a scale; `Carry` spreads that match over the space round it;
  * `fitted` then gives every lock its height over the scalp back (what hangs far off, FADE, is left where the map put it);
  * `clear` puts the hair out over any scalp that came through, on every body of human.clear_bodies; over an ear as well where
    the style covered the stand's ear;
  * a fringe that hid the eyes is lifted over them (`fringe`: the stand has no eyes, the sculpts cover where they would be);
  * what hangs to the shoulders is shortened (LOW), lies over a shirt and inside a hood (`on_shoulders`) and follows the neck
    and the chest there (HANGS): on the head's bone alone every nod drove it through the back.
The editor's sliders are read at its vertices like at all that is worn (human.add_shapes' rule: humanlib/shape.py).
"""
import json
import os
import sys
import time

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
SOURCE = os.path.join(HERE, "human_hair")
sys.argv = [sys.argv[0], "--", OUT, "base"]                  # (human.py reads its own arguments on import)
import human  # noqa: E402
from humanlib import anim, build, figure, sdf, shape, skin  # noqa: E402

HATS = ("beanie", "beret", "cap")
CENTRE = np.array((0.0, 0.005, 1.675))      # the middle of the figure's skull (the stand's is its origin)
# the hairline round the head: azimuth (0 the face, 180 the nape), its elevation from the skull's middle on the stand and on
# the figure, degrees (measured on the short styles and on the game's buzz cut; at 60 … 120 by the ears' tops)
LINE = np.array([(0, 13, 23), (15, 13, 22), (30, 14, 16), (45, 4, -4), (60, -6, -20), (75, -13, -29), (90, -6, -23), (105, -17, -36),
                 (120, -20, -42), (135, -43, -55), (150, -57, -64), (165, -62, -68), (180, -62, -68)], float)
NEAR, WIDEN = 0.016, 0.8                    # how wide the map averages the skull's moves: at the scalp, and how much wider per metre off it
FADE = (0.025, 0.050)                       # heights over the scalp kept exactly up to the first, not at all from the second, metres
LOW, SOFT = 1.475, 1.56                     # no hair ends lower; what hangs under SOFT is drawn up towards it, metres
OVER_SHOULDERS, UNDER_HOOD = 0.017, 0.026   # … and behind him it lies this far off his skin: over a shirt's collar, inside a hood, metres
INSIDE = -0.008                             # what closed the hair under the stand's jaw lands this deep in the figure's neck: left out, metres
CRUMB = 40                                  # … and the pieces of fewer faces than this that were cut off by it
SLIT = (0.016, 0.020)                       # a slit in the hair: so narrow (half of it), the hair beside it so close over the scalp, metres
EDGE = (1.715, 0.035)                       # … and over this height, where the hats' edges run, so close, metres
EYES_FREE, MOST_LIFT = 0.15, 30             # how much of an eye a fringe may hide; the farthest one is lifted for it, degrees
ONE_EYE = {"forelock", "curtains"}                      # … the styles whose lock over one eye is their point
HANGS = ((1.600, 1.545), (1.545, 1.490))    # where hanging hair passes from the head's bone to the neck's, and on to the chest's, metres
LEAST = 0.0006                              # the lowest a hair's surface lies over the scalp, metres
UNDER = 0.0022                              # the room for hair under a hat's lining, metres
HIDDEN = 0.007                              # how far in from every hat's edge the hair is left out, metres


def polar(p):
    r = np.linalg.norm(p, axis=1)
    return np.degrees(np.arctan2(np.abs(p[:, 0]), -p[:, 1])), np.degrees(np.arcsin(np.clip(p[:, 2] / np.maximum(r, 1e-9), -1, 1))), r


def way(az, el, side):
    a, e = np.radians(az), np.radians(el)
    return np.stack([side * np.sin(a) * np.cos(e), -np.cos(a) * np.cos(e), np.sin(e)], 1)


def tree_of(v, t):
    return BVHTree.FromPolygons(np.asarray(v, float).tolist(), np.asarray(t).tolist())


def outermost(bvh, d, far=0.3):
    """How far out from the origin a surface reaches along ways `d` (nan: nothing there)."""
    out = np.full(len(d), np.nan)
    for i, w in enumerate(d):
        hit = bvh.ray_cast((w * far).tolist(), (-w).tolist(), far)
        if hit[0] is not None:
            out[i] = far - hit[3]
    return out


class Skull:
    """A head's radius by direction without its ears, smooth: a grid of ways out and a mean over their neighbours."""

    def __init__(self, v, t, ear_x, ear_z):
        i = np.arange(6000) + 0.5
        z = 1 - 2 * i / len(i)
        a = np.pi * (1 + 5 ** 0.5) * i
        self.d = np.stack([np.cos(a) * np.sqrt(1 - z * z), np.sin(a) * np.sqrt(1 - z * z), z], 1)
        r = outermost(tree_of(v, t), self.d)
        p = self.d * np.nan_to_num(r)[:, None]
        ear = (np.abs(p[:, 0]) > ear_x) & (p[:, 2] < ear_z[1]) & (p[:, 2] > ear_z[0]) & (np.abs(p[:, 1]) < 0.055)
        keep = np.isfinite(r) & ~ear
        self.d, self.r = self.d[keep], r[keep]

    def __call__(self, p):
        w = p / np.maximum(np.linalg.norm(p, axis=1, keepdims=True), 1e-9)
        out = np.empty(len(w))
        for k in range(0, len(w), 4000):
            c = w[k:k + 4000] @ self.d.T
            near = np.argpartition(-c, 10, axis=1)[:, :10]                 # (over an ear the nearest are the skull round it)
            c = np.take_along_axis(c, near, 1)
            s = np.maximum(1 - c, 1e-7)
            k_ = np.exp(-s / (s.min(1, keepdims=True) + 4e-4))
            out[k:k + 4000] = (self.r[near] * k_).sum(1) / k_.sum(1)
        return out


class Carry:
    """The map of space from the stand's head to the figure's: an affine one and, over it, the skull's own moves averaged over
    a patch that widens with the distance (as humanlib/figure.py carry)."""

    def __init__(self, stand, game):
        i = np.arange(5000) + 0.5
        z = 1 - 2 * i / len(i)
        a = np.pi * (1 + 5 ** 0.5) * i
        d = np.stack([np.cos(a) * np.sqrt(1 - z * z), np.sin(a) * np.sqrt(1 - z * z), z], 1)
        az, el, _ = polar(d)
        mine, its = (np.interp(az, LINE[:, 0], LINE[:, k]) for k in (1, 2))
        up = its + (el - mine) * (90 - its) / (90 - mine)
        down = its + (el - mine) * (90 + its) / (90 + mine)
        to = way(az, np.where(el > mine, up, down), np.sign(d[:, 0]) + (d[:, 0] == 0))
        keep = el > np.minimum(mine, -15) - 12                            # (where hair grows, and a little round it)
        self.s = (d * stand(d)[:, None])[keep]
        new = (to * game(to)[:, None])[keep]
        one = np.concatenate([self.s, np.ones((len(self.s), 1))], 1)
        self.A = np.linalg.lstsq(one, new, rcond=None)[0]
        self.move = new - one @ self.A

    def __call__(self, p):
        out = np.empty_like(p)
        for k in range(0, len(p), 1000):
            q = p[k:k + 1000]
            d = np.linalg.norm(q[:, None] - self.s[None], axis=2)
            near = d.min(1, keepdims=True)
            w = np.exp(-((d - near) / (0.75 * (NEAR + WIDEN * near))) ** 2)
            w /= w.sum(1, keepdims=True)
            out[k:k + 1000] = np.concatenate([q, np.ones((len(q), 1))], 1) @ self.A + w @ self.move
        return out


def soft(h, lo, hi):
    t = np.clip((h - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def covered_ears(hair, stand_v, stand_t, side):
    """The share of the stand's ear (`side`: ±1) that a style hides from outside."""
    m = stand_v[stand_t].mean(1)
    some = m[(m[:, 0] * side > 0.076) & (np.abs(m[:, 1]) < 0.04) & (m[:, 2] < 0.04) & (m[:, 2] > -0.05)]
    hid = [hair.ray_cast((p + (side * 2e-4, 0, 0)).tolist(), (side, 0, 0), 0.2)[0] is not None for p in some]
    return float(np.mean(hid)) if hid else 0.0


def hidden_eyes(x, t):
    """The share of each eye's opening that the hair hides from the front, on the worst of his own head, a woman's and the departments'."""
    eyes = figure.FACE["eye"] * np.array([(1, 1, 1), (-1, 1, 1)])
    worst = [0.0, 0.0]
    for body in human.clear_bodies()[:6]:
        hair = tree_of(human.shaped(x, body), t)
        for i, eye in enumerate(human.shaped(eyes, body)):
            rays = [hair.ray_cast((eye + (a, -0.016, b)).tolist(), (0, -1, 0), 0.3)[0] is not None
                    for a in np.linspace(-0.013, 0.013, 9) for b in (-0.004, 0.0, 0.004, 0.008)]
            worst[i] = max(worst[i], float(np.mean(rays)))
    return worst


def fringe(name, p, t, game):
    """The hair over the forehead turned up about the skull's middle until the eyes are free, the crown and the temples kept."""
    az, el, r = polar(p)
    over = r - game(p)
    share = (1 - soft(az, 35, 80)) * (1 - soft(el, 8, 78))
    for lift in range(0, MOST_LIFT + 1, 2):
        d = way(az, el + lift * share, np.where(p[:, 0] < 0, -1, 1))
        q = d * (game(d) + over)[:, None] if lift else p
        hid = sorted(hidden_eyes(q + CENTRE, t))
        if hid[0 if name in ONE_EYE else 1] <= EYES_FREE:
            break
    return q, lift


def on_shoulders(x):
    """What hangs low: off his skin by a shirt, and behind him no farther than a hood stands (a lock went in by its top and
    came out through its back)."""
    for _ in range(4):
        some = np.where(x[:, 2] < 1.585)[0]
        if not len(some):
            break
        d, g = figure.distance(x[some])
        low = soft(-x[some, 2], -1.585, -1.545)
        room = UNDER_HOOD - OVER_SHOULDERS
        lies = OVER_SHOULDERS + room * (1 - np.exp(-np.maximum(d - OVER_SHOULDERS, 0) / room))
        behind = soft(x[some, 1], -0.01, 0.03)
        want = np.where(d < OVER_SHOULDERS, OVER_SHOULDERS, d + (lies - d) * behind)
        x[some] += g * ((want - d) * low)[:, None]
    return x


def crumbs(p, t, keep):
    """Small pieces that the cut in the neck left hanging by themselves."""
    _, same = np.unique(np.round(p, 6), axis=0, return_inverse=True)
    w = same.reshape(-1)[t]
    label = np.arange(w.max() + 1)
    while True:
        low = label[w[keep]].min(1)
        new = label.copy()
        for k in range(3):
            np.minimum.at(new, w[keep][:, k], low)
        if (new == label).all():
            break
        label = new
    cut = np.zeros(len(label), bool)
    cut[w[~keep]] = True
    out = np.zeros(len(t), bool)
    of = label[w[:, 0]]
    for one in np.unique(of[keep]):
        mine = keep & (of == one)
        if mine.sum() < CRUMB and cut[w[mine]].any():
            out |= mine
    return out


_scalp = []


def scalp():
    """The figure's scalp: its faces, their corners, normals, the points looked from (with the face of each)."""
    if not _scalp:
        d = skin._data()
        s, tri = d["x"].astype(float), d["tri"][d["piece"] == 0]
        m = s[tri].mean(1)
        tri = tri[(m[:, 2] > 1.600) & ~((np.abs(m[:, 0]) > 0.060) & (m[:, 2] < 1.72) & (np.abs(m[:, 1] - 0.012) < 0.030))]
        c = s[tri]
        n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
        at = np.concatenate([c.mean(1)] + [c[:, k] * 0.7 + (c[:, (k + 1) % 3] + c[:, (k + 2) % 3]) * 0.15 for k in range(3)])
        az, el, _ = polar(at - CENTRE)
        _scalp.append((s, tri, c, n, at, np.tile(np.arange(len(tri)), 4), np.tile(n, (4, 1)), el > np.interp(az, LINE[:, 0], LINE[:, 2]) + 2))
    return _scalp[0]


def covers(bvh, at, n, far):
    return np.array([bvh.ray_cast((a + b * 1e-5).tolist(), b.tolist(), far)[0] is not None for a, b in zip(at, n)])


def patched(x, t, uv, whole=None):
    """The slits between locks through which the scalp shows, closed from beneath: the scalp's own faces there, a hair over
    it, coloured as the nearest lock. A slit has hair close over the scalp on every side of it: a shaved side has not.
    Under a hat (`whole`: the style's points and faces without one) — where the hair was that the hat pressed and cut away."""
    s, tri, c, n, at, of, nn, grows = scalp()
    over = covers(tree_of(x, t), at, nn, SLIT[1])
    bare = set()
    if whole:
        hatted = np.all([covers(tree_of(hv + CENTRE, ht), at, nn, 0.005) for hv, ht in hats()], axis=0)
        style, high = tree_of(*whole), at[:, 2] > EDGE[0]                  # (by a hat's edge the locks stood off farther)
        had = np.where(high, covers(style, at, nn, EDGE[1]), covers(style, at, nn, SLIT[1]))
        bare = set(of[grows & ~over & ~hatted & had])
    else:
        for i in np.where(~over & (at[:, 2] > 1.690) & grows)[0]:
            by = at[over] - at[i]
            by = by[np.linalg.norm(by, axis=1) < SLIT[0]]
            u = np.cross(nn[i], (1.0, 0, 0) if abs(nn[i][0]) < 0.9 else (0, 1.0, 0))
            if len(np.unique(np.floor(np.arctan2(by @ np.cross(nn[i], u), by @ u) / (np.pi / 4)))) == 8:
                bare.add(of[i])
    if not bare:
        return x, t, uv, 0
    ring = np.isin(tri, np.unique(tri[sorted(bare)])).any(1)               # (and the faces round them that lie under the locks whole:
    out = np.isin(np.arange(len(tri)), of[~over]) & ~np.isin(np.arange(len(tri)), sorted(bare))    # past the hairline they stood as teeth)
    ring &= ~out
    used, new = np.unique(tri[ring], return_inverse=True)
    new = new.reshape(-1, 3)
    lift = np.zeros((len(used), 3))
    for k in range(3):
        np.add.at(lift, new[:, k], n[ring])
    lift /= np.maximum(np.linalg.norm(lift, axis=1, keepdims=True), 1e-9)
    hair = tree_of(x, t)
    near = [hair.find_nearest(q.tolist())[2] for q in c[ring].mean(1)]
    return np.concatenate([x, s[used] + lift * LEAST]), np.concatenate([t, new + len(x)]), np.concatenate([uv, uv[near]]), int(ring.sum())


def fitted(name, stand, game, carry, stand_v, stand_t):
    z = np.load(os.path.join(SOURCE, name + ".npz"))
    v, t, uv = z["v"].astype(float), z["t"].astype(int), z["uv"].astype(float)
    ears = [covered_ears(tree_of(v, t), stand_v, stand_t, s) for s in (1, -1)]
    h = np.linalg.norm(v, axis=1) - stand(v)
    p = carry(v)
    r = np.linalg.norm(p, axis=1)
    share = (1 - soft(h, *FADE)) * soft(p[:, 2], -0.13, -0.07)             # (under the jaw's line there is no scalp to lie on)
    want = game(p) + np.maximum(h, LEAST)
    p = p * ((r + (want - r) * share) / r)[:, None]
    low = p[:, 2].min() + CENTRE[2]
    if low < LOW:                                                         # (even at SOFT, the more the lower)
        z, full, k = p[:, 2] + CENTRE[2], SOFT - low, SOFT - LOW
        u = np.clip((SOFT - z) / full, 0, 1)
        p[:, 2] = np.where(z < SOFT, SOFT - full * u / (1 + (full / k - 1) * u), z) - CENTRE[2]
    deep = figure.distance(p + CENTRE)[0]
    at = p[t].mean(1)
    throat = (at[:, 1] < 0.025) & (deep[t].min(1) < 0.002)                 # (before the neck nothing hangs that touches it)
    keep = ~((at[:, 2] < -0.07) & ((deep[t].max(1) < INSIDE) | throat))
    keep &= ~crumbs(p, t, keep)
    used, new = np.unique(t[keep], return_inverse=True)
    p, t, uv = p[used], new.reshape(-1, 3), uv[keep]
    p, lift = fringe(name, p, t, game)
    x = p + CENTRE
    x = on_shoulders(x)
    print(f"  fringe lifted {lift} deg, eyes hidden {hidden_eyes(x, t)}, {int((~keep).sum())} faces inside the neck")
    return x, t, uv, ears


def clear(x, t, ears):
    """The hair out over the scalp that came through (and an ear the style covered), on every body."""
    d = skin._data()
    s, tri = d["x"].astype(float), d["tri"][d["piece"] == 0]
    m = s[tri].mean(1)
    ear = (np.abs(m[:, 0]) > 0.060) & (m[:, 2] < 1.72)
    keep = (m[:, 2] > 1.64) & ~ear
    for side, share in zip((1, -1), ears):
        if share > 0.75:
            keep |= ear & (m[:, 0] * side > 0.068) & (m[:, 2] > 1.62)
    tri = tri[keep]
    bodies = []
    for body in human.clear_bodies()[:6]:                                 # (his own, a woman's, the departments': the rest move no scalp)
        c = human.shaped(s, body)[tri]
        n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
        at = np.concatenate([c.mean(1)] + [c[:, k] * 0.6 + (c[:, (k + 1) % 3] + c[:, (k + 2) % 3]) * 0.2 for k in range(3)])
        bodies.append((body, at, np.tile(n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12), (4, 1))))
    # (one side at a time is enough here: `cleared` pushes both alike, and a style is not symmetrical — its push is small)
    return human.cleared(x, t.tolist(), bodies, 0.012, 0.0012, 0.012)


_hats = []


def hats():
    """The hats as the game has them, (points, triangles) from the skull's middle."""
    if not _hats:
        for name in HATS:
            before = set(bpy.data.objects)
            bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, f"human_base__{name}.fbx"), use_anim=False)
            new = set(bpy.data.objects) - before
            o = next(o for o in new if o.type == "MESH")
            m = np.array(o.matrix_world)
            o.data.calc_loop_triangles()
            _hats.append((sdf.points_of(o) @ m[:3, :3].T + m[:3, 3] - CENTRE, np.array([f.vertices[:] for f in o.data.loop_triangles])))
            for o in new:
                bpy.data.objects.remove(o, do_unlink=True)
    return _hats


def under_hat(x, t, uv, game):
    """The hair pressed under whichever hat, and left out where every hat hides it."""
    p = x - CENTRE
    r = np.linalg.norm(p, axis=1)
    i = np.arange(9000) + 0.5
    z = 1 - 2 * i / len(i)
    a = np.pi * (1 + 5 ** 0.5) * i
    d = np.stack([np.cos(a) * np.sqrt(1 - z * z), np.sin(a) * np.sqrt(1 - z * z), z], 1)
    base = game(d)
    inner = []                                                             # (per hat: how far over the scalp its lining is, inf: not there)
    for hv, ht in hats():
        bvh = tree_of(hv, ht)
        hit = [bvh.ray_cast((w * (b - 0.003)).tolist(), w.tolist(), 0.2) for w, b in zip(d, base)]
        inner.append(np.array([np.inf if q[0] is None else q[3] - 0.003 for q in hit]))
    inner = np.array(inner)
    snug = inner < 0.009                                                  # (hugging the head: not a crown or a visor that stands out over it)
    skull = d * base[:, None]

    def far(points, some):
        s = skull[some]
        return np.concatenate([np.linalg.norm(points[k:k + 1000, None] - s[None], axis=2).min(1) for k in range(0, len(points), 1000)])
    on = p / r[:, None] * game(p)[:, None]                                 # each point's place on the scalp
    nearest = np.concatenate([np.argmax(on[k:k + 1000] @ d.T, axis=1) for k in range(0, len(on), 1000)])
    room = UNDER + 0.9 * np.maximum(far(on, snug.any(0)) - 0.004, 0)
    room = np.minimum(room, np.maximum(inner.min(0)[nearest] - 0.0012, 0.0012))
    h = np.maximum(r - game(p), 0)
    squeezed = h / (1 + (h / np.maximum(room, 1e-5)) ** 4) ** 0.25          # (as it was while there is room)
    squeezed = h + (squeezed - h) * soft(p[:, 2], -0.10, -0.04)
    q = p / r[:, None] * (game(p) + np.maximum(np.minimum(squeezed, h), np.minimum(h, 0.0004)))[:, None]
    hidden = far(on, ~snug.all(0)) > HIDDEN
    keep = ~hidden[t].all(1)
    used, new = np.unique(t[keep], return_inverse=True)
    return q[used] + CENTRE, new.reshape(-1, 3), uv[keep]


def inside_hats(x, cleared):
    """The way from `x` to `cleared`, no longer than there is room to the nearest hat: else the locks came out through it."""
    room = np.min([[tree.find_nearest(q.tolist())[3] for q in x - CENTRE] for tree in (tree_of(*hat) for hat in hats())], axis=0)
    off = cleared - x
    long = np.linalg.norm(off, axis=1)
    return x + off * (np.minimum(long, np.maximum(room - 0.0012, 0)) / np.maximum(long, 1e-9))[:, None]


def export(item, x, t, uv):
    """The item's file as human.py makes them: the skeleton, the mesh on the head's bone with the sliders, the sidecar."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = anim.FPS
    anim.use_figure(True)
    rig = anim.skeleton()
    o = skin._object("hair", x, t.tolist(), uv)
    p = build.Piece("hair", "Outfit", "outfit", o, 0, ["head", "neck", "chest"])
    p.lo, p.own_uv, p.slot = o, True, "hair"
    for name in anim.bone_segments():
        o.vertex_groups.new(name=name)
    neck, chest = (soft(-x[:, 2], -hi, -lo) for hi, lo in HANGS)
    for bone, w in (("head", 1 - neck), ("neck", neck * (1 - chest)), ("chest", neck * chest)):
        for i in np.where(w > 1e-3)[0]:
            o.vertex_groups[bone].add([int(i)], float(w[i]), "REPLACE")
    human.add_shapes([p])
    o.name = o.data.name = "Outfit.hair"
    o.parent = rig
    o.modifiers.new("Rig", "ARMATURE").object = rig
    human.ITEMS[item.split("@")[0]] = ("hair", None)
    human.export_item(rig, [o], "base", item)


def main():
    styles = sorted(f[:-4] for f in os.listdir(SOURCE) if f.endswith(".npz") and f[0] != "_")
    wanted = ARGS[1].split(",") if len(ARGS) > 1 and "=" not in ARGS[1] and ARGS[1] != "all" else styles
    stats = next((a[6:] for a in ARGS if a.startswith("stats=")), None)
    z = np.load(os.path.join(SOURCE, "_stand.npz"))
    stand_v, stand_t = z["v"].astype(float), z["t"].astype(int)
    stand = Skull(stand_v, stand_t, 0.0745, (-0.055, 0.045))
    d = skin._data()
    head = d["tri"][d["piece"] == 0]
    s = d["x"].astype(float) - CENTRE
    game = Skull(s, head[s[head].mean(1)[:, 2] > -0.14], 0.0700, (-0.070, 0.020))
    carry = Carry(stand, game)
    said = {}
    for name in wanted:
        t0 = time.time()
        x, t, uv, ears = fitted(name, stand, game, carry, stand_v, stand_t)
        moved = clear(x, t, ears)
        a, at, auv = under_hat(moved, t, uv, game)
        moved, t, uv, slits = patched(moved, t, uv)
        a, at, auv, _ = patched(a, at, auv, (moved, t))
        moved, a = clear(moved, t, ears), inside_hats(a, clear(a, at, ears))    # (once more: what was pressed or added lies low)
        export(name, moved, t, uv)
        export(name + "@hat", a, at, auv)
        said[name] = dict(ears=ears, low=float(moved[:, 2].min()), cleared=float(np.linalg.norm(moved[:len(x)] - x, axis=1).max()), slits=slits, tris=len(t), under_hat=len(at))
        print(f"HAIR {name}: {len(t)} tris, {len(at)} under a hat, {slits} faces in slits, ears covered {ears[0]:.2f} {ears[1]:.2f}, lowest {moved[:, 2].min():.3f}, {time.time() - t0:.1f} s", flush=True)
    if stats:
        with open(stats, "w", encoding="utf-8") as f:
            json.dump(said, f, indent=1)


if __name__ == "__main__":
    main()
