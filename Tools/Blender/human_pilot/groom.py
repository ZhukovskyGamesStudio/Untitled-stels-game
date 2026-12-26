"""A sculpted hairstyle turned into hair: strands on cards laid over the sculpt's own shape, the way its locks run.

The editor's styles were clay — closed locks with grooves (human_hairpack.py). What hung over the head grows from it now (falls.py,
cuts.py); the shapes of the twelve short ones stay: here a style's fitted form is read for the way the hair runs on it (the grooves of its map and the bend of its
surface: hair is smooth along itself and rough across), and hair is laid along that, as a groomer lays cards over a block-out:

  form     the sculpt itself, drawn in a little and dark: what a gap between the locks shows
  under    wide locks on the form
  main     the mass, a little over and under it, drawn together into locks
  loose    thin ones off the outline
  close    cropped hair on the scalp, where the style is shaved, the form is a cap or leaves it bare inside the hairline

Kinds of hair (STYLES): straight, wave, braid (rows), frizz (afros), each with its own strands.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/groom.py -- <trial folder> <style[@hat]> …
Reads <trial>/head.blend and human_hair/: fitted/<style[@hat]>.npz — the sculpts as human_hairpack.py fitted them to the head before this
one, _head.npz (that head: v, t) —, <style>.png, their light and dark, _collars.npz (collars.py); writes <trial>/items/<style>.blend."""
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
SCULPTS = os.path.join(os.path.dirname(HERE), "human_hair")
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import collars  # noqa: E402
import game  # noqa: E402
import hair  # noqa: E402
import sew  # noqa: E402
from maths import step, unit  # noqa: E402
from hats import BELOW  # noqa: E402
from refit import Refit  # noqa: E402
from strands import AREAS  # noqa: E402
from under import Hat, pressed  # noqa: E402

LOCKS = [f"lock{i}" for i in range(6)]
# a kind of hair: the drawings of its locks, how long and how wide a card is (metres), how many there are per square metre of form in the
# under and the main layer, how far locks are drawn together, how the loose ones look and how many
KINDS = {
    "straight": dict(areas=LOCKS, long=(0.080, 0.130), wide=(0.014, 0.021), under=1100, main=2500, together=0.45, loose=["loose0", "loose1"], some=420, off=(-0.001, 0.0040)),
    "wave": dict(areas=["wave0", "wave1", "lock1", "lock4"], long=(0.085, 0.135), wide=(0.018, 0.026), under=1100, main=2400, together=0.30, loose=["loose0", "wave1"], some=420, off=(-0.001, 0.005)),
    "braid": dict(areas=["braid"], long=(0.070, 0.110), wide=(0.012, 0.014), under=0, main=3600, together=0.0, loose=["loose1"], some=150, off=(0.0005, 0.002)),
    "frizz": dict(areas=["frizz0", "frizz1"], long=(0.030, 0.042), wide=(0.030, 0.042), under=1300, main=5200, together=0.0, loose=["frizz1", "curl2"], some=900, off=(-0.002, 0.007)),
}
STYLES = dict(
    chopped="straight", undercut="straight", tousled="straight", quiff="straight", flames="straight", halves="straight", forelock="straight", close="straight", fade="wave",
    afro="frizz", short_afro="frizz", cornrows="braid")
# what shows the scalp: cropped hair lies on it there instead of the form (heights over the skin under which the form is only a cap, metres)
CROPPED = {"close": 0.010, "fade": 0.009, "undercut": 0.009, "chopped": 0.007, "short_afro": 0.004, "halves": 0.007, "flames": 0.008, "forelock": 0.004}
CUT = {"close": 0.45, "fade": 0.60}                             # (how much shine: cuts.SHEEN)
UP = {"flames", "quiff"}        # (drawn up off the neck: the roots are at the hairline)
ONE_EYE = {"forelock"}          # (the lock over one eye is its point: human_hairpack.py)
STEP = 0.0170                   # between a card's points, metres
FORM_FACES = 1300               # what is left of its faces
FORM_IN = 0.0025                # how far the form itself is drawn in, metres


def clear_of_collars(head, x, **how):
    """Long hair over what is worn at the neck; what lies on the neck's own skin stays there."""
    off = np.linalg.norm(x - head.near(x)[0], axis=1)
    k = np.maximum(1 - step(x[:, 2], 1.545, 1.575), step(off, 0.006, 0.020)) * (1 - step(x[:, 2], 1.60, 1.63))
    return x + (collars.over(x, **how) - x) * k[:, None]


def places(p):
    tree = KDTree(len(p))
    for i, q in enumerate(p):
        tree.insert(q, i)
    tree.balance()
    return tree


def through_the_ear(x, wide=1.0):
    """Which points run through his ear, not over it: a sculpt's lock did, and came out of its bowl."""
    return (np.abs(np.abs(x[..., 0]) - 0.067) < 0.016) & (np.hypot((x[..., 1] + 0.001) / 0.016, (x[..., 2] - 1.649) / 0.026) < wide)


class Form:
    """A style's sculpt: its surface, the way the hair runs on it, how deep in the hair each place is."""

    def __init__(self, name, head, narrow=None):
        """`narrow`: how much of its height over the skull hair keeps, and of its width where it hangs."""
        d = np.load(os.path.join(SCULPTS, "fitted", name + ".npz"))
        self.x, self.t, self.uv = d["x"] / 1e5, d["t"].astype(np.int32), d["uv"].reshape(-1, 3, 2) / 65535.0            # (points in hundredths of a millimetre)
        self.bones, self.w = d["bones"].tolist(), d["w"].astype(float)
        self.w /= np.maximum(self.w.sum(1, keepdims=True), 1e-9)
        self.head = head
        self.x = Refit(SCULPTS, head)(self.x)
        if narrow:
            _, n, d = head.near(self.x)
            hangs = (1 - step(self.x[:, 2], 1.560, 1.640))[:, None]
            near = self.x - n * (np.clip(d, 0, 0.06) * (1 - narrow[0]))[:, None]
            self.x = near * (1 - hangs) + hangs * ((0, 0.012, 0) + (self.x - (0, 0.012, 0)) * (narrow[1], narrow[1], 1))
        self.x = clear_of_collars(head, self.x)
        if name.split("@")[0] not in ONE_EYE:
            self._lift()
        self._out(0.0006)
        self._cut_at_the_ears()
        self._tree()
        self._weld()
        self._flow(os.path.join(SCULPTS, name.split("@")[0] + ".png"))
        self._depth()

    def _lift(self):
        """A heavy fringe ends over the eyes, not before them."""
        x, z = np.abs(self.x[:, 0]), self.x[:, 2]
        w = (1 - step(x, 0.050, 0.074)) * step(-self.x[:, 1], 0.050, 0.072)
        self.x[:, 2] = z + w * np.maximum(1.684 + 0.36 * (z - 1.620) - z, 0) * (z > 1.55)

    def _out(self, least):
        """It stands clear of the skin."""
        q, n, d = self.head.near(self.x)
        self.high = d
        self.x = self.x + n * np.clip(least - d, 0, 0.012)[:, None] * (d > -0.02)[:, None]

    def _cut_at_the_ears(self):
        """A lock that runs through an ear ends there, and what hung on nothing but it goes too: a piece the cut parted from its upper end."""
        _, same = np.unique(np.round(self.x, 5), axis=0, return_inverse=True)
        f = same.ravel()[self.t]
        def tops(f, t):
            """How high the piece of the surface that each triangle is of reaches."""
            piece = np.arange(same.max() + 1)
            while True:
                last = piece.copy()
                np.minimum.at(piece, f.ravel(), np.repeat(last[f].min(1), 3))
                if (piece == last).all():
                    break
            top = np.full(len(piece), -np.inf)
            np.maximum.at(top, piece[f[:, 0]], self.x[t][:, :, 2].max(1))
            return top[piece[f[:, 0]]]
        stay = ~through_the_ear(self.x[self.t], 1.35).any(1)
        was = tops(f, self.t)[stay]
        self.t, self.uv = self.t[stay], self.uv[stay]
        now = tops(f[stay], self.t)
        stay = (now > 1.680) | (now > was - 0.004)
        self.t, self.uv = self.t[stay], self.uv[stay]

    def _tree(self):
        self.tree = BVHTree.FromPolygons([tuple(p) for p in self.x], [tuple(int(i) for i in f) for f in self.t])
        a, b, c = (self.x[self.t[:, i]] for i in range(3))
        n = np.cross(b - a, c - a)
        self.area, self.n = np.linalg.norm(n, axis=1) / 2, unit(n)
        self.mid = (a + b + c) / 3

    def _weld(self):
        """Neighbours by place: the file splits the surface along its seams."""
        _, self.same = np.unique(np.round(self.x, 5), axis=0, return_inverse=True)
        self.same = self.same.ravel()
        soft = np.zeros((self.same.max() + 1, 3))
        a, b, c = (self.x[self.t[:, i]] for i in range(3))
        n = np.cross(b - a, c - a)
        for i in range(3):
            np.add.at(soft, self.same[self.t[:, i]], n)
        self.soft = unit(soft)[self.same]

    def _flow(self, picture):
        im = bpy.data.images.load(picture)
        L = np.empty(len(im.pixels), np.float32)
        im.pixels.foreach_get(L)
        L = L.reshape(im.size[1], im.size[0], 4)[::-1, :, 0].astype(float)
        gy, gx = np.gradient(L)
        size = L.shape[0]
        a, b, c = (self.x[self.t[:, i]] for i in range(3))
        ua, ub, uc = (self.uv[:, i] for i in range(3))
        e1, e2, d1, d2 = b - a, c - a, ub - ua, uc - ua
        det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]
        ok = np.abs(det) > 1e-9
        det = np.where(ok, det, 1)
        # the gradients of u and v on the surface: a slope of the picture there becomes a slope in space
        nn = np.cross(e1, e2)
        over = np.maximum((nn ** 2).sum(1), 1e-18)[:, None]
        g1, g2 = np.cross(e2, nn) / over, np.cross(nn, e1) / over       # (gradients of the triangle's own coordinates)
        gu, gv = g1 * d1[:, :1] + g2 * d2[:, :1], g1 * d1[:, 1:] + g2 * d2[:, 1:]
        G = np.zeros((len(self.t), 3, 3))
        r = np.random.default_rng(1).dirichlet((1, 1, 1), 24)
        for w in r:
            p = ua * w[0] + ub * w[1] + uc * w[2]
            i, j = np.clip(((1 - p[:, 1]) * size).astype(int), 0, size - 1), np.clip((p[:, 0] * size).astype(int), 0, size - 1)
            s = (gu * gx[i, j, None] - gv * gy[i, j, None]) * size * ok[:, None]
            G += np.einsum("ij,ik->ijk", s, s)
        G /= len(r)
        C = np.zeros_like(G)                                             # (and the surface's own bend: a lock is round across, straight along)
        na, nb, nc = (self.soft[self.t[:, i]] for i in range(3))
        for k in range(3):
            s = g1 * (nb - na)[:, k:k + 1] + g2 * (nc - na)[:, k:k + 1]
            C += np.einsum("ij,ik->ijk", s, s)
        scale = lambda M: M / np.maximum(np.percentile(np.trace(M, axis1=1, axis2=2), 70), 1e-12)        # noqa: E731
        M = scale(G) + 1.3 * scale(C)
        M /= np.maximum(np.trace(M, axis1=1, axis2=2), 0.15)[:, None, None]
        near = places(self.mid)
        found = [near.find_n(q, 14) for q in self.mid]
        d, k = np.array([[f[2] for f in q] for q in found]), np.array([[f[1] for f in q] for q in found])
        w = np.exp(-(d / 0.009) ** 2) * np.clip((self.n[k] * self.n[:, None]).sum(-1), 0, 1) ** 2 * self.area[k]
        for _ in range(2):
            M = np.einsum("ij,ijkl->ikl", w, M[k]) / w.sum(1)[:, None, None]
        M += np.einsum("ij,ik->ijk", self.n, self.n) * 50
        self.way = np.linalg.eigh(M)[1][:, :, 0]
        self.flat_k, self.flat_w = k, w
        self.wide = self.n                                               # (a lock's own roundness, no facets)
        for _ in range(3):
            self.wide = unit((self.wide[k] * self.area[k][..., None] * np.exp(-(d / 0.012) ** 2)[..., None] * (np.einsum("ijk,ik->ij", self.n[k], self.n) > 0)[..., None]).sum(1))

    def aim(self, up):
        """Roots to tips: away from the whorl and down, or — hair drawn up — from the hairline to the knot; neighbours agree."""
        out = self.mid - hair.WHORL
        want = unit(out - self.n * (out * self.n).sum(1, keepdims=True)) * 0.7 + np.array((0, 0, -1.0))
        if up:
            top = self.mid[self.mid[:, 2] > np.percentile(self.mid[:, 2], 97)].mean(0)
            want = unit(top - self.mid)
        s = (self.way * want).sum(1)
        for _ in range(12):
            way = self.way * np.sign(s + 1e-9)[:, None]
            s = 0.4 * (way * want).sum(1) + ((way[self.flat_k] * way[:, None]).sum(-1) * self.flat_w).sum(1) / self.flat_w.sum(1)
            self.way = way * np.where(s < 0, -1.0, 1.0)[:, None]
            s = np.ones(len(way))

    def _depth(self):
        """How much of the sky a place of the form sees: 0 under other locks … 1 on the outline."""
        rng = np.random.default_rng(5)
        rays = unit(rng.normal(size=(28, 3)))
        self.open = np.zeros(len(self.t))
        for i, (p, n) in enumerate(zip(self.mid, self.n)):
            r = rays * np.sign(rays @ n)[:, None]
            at = p + n * 0.0012
            free = [self.tree.ray_cast(Vector(at), Vector(q), 0.09)[0] is None and self.head.tree.ray_cast(Vector(at), Vector(q), 0.25)[0] is None for q in r]
            self.open[i] = np.average(free, weights=np.abs(r @ n))

    def scatter(self, dense, where, seed):
        """Places on the form, `dense` a square metre where `where` (per triangle, 0–1) is 1: (points, triangles)."""
        rng = np.random.default_rng(seed)
        share = self.area * where
        n = int(share.sum() * dense)
        if not share.sum():
            return np.zeros((0, 3)), np.zeros(0, int)
        i = rng.choice(len(self.t), n * 8, p=share / share.sum())
        r1, r2 = np.sqrt(rng.random(len(i))), rng.random(len(i))
        p = np.einsum("ij,ijk->ik", np.stack([1 - r1, r1 * (1 - r2), r1 * r2], 1), self.x[self.t[i]])
        gap, keep, gone = 0.74 / np.sqrt(dense), [], np.zeros(len(p), bool)
        near = places(p)
        for j in range(len(p)):
            if not gone[j]:
                keep.append(j)
                gone[[f[1] for f in near.find_range(p[j], gap)]] = True
                if len(keep) == n:
                    break
        return p[keep], i[keep]

    def lines(self, p, tri, long_, seed, back=0.5, own=0.10, droop=0.0):
        """Hairs' ways through points p along the flow: (lines (n, k, 3), normals, triangles). They leave the form at a lock's tip and go on
        a little by themselves."""
        rng = np.random.default_rng(seed)
        N = len(p)
        steps = max(3, int(np.ceil(long_.max(initial=0) / STEP)))
        def go(sign, reach):
            at, k = p.copy(), tri.copy()
            way = self.way[k] * sign
            out, norm, on, free = [at.copy()], [self.n[k].copy()], [k.copy()], np.zeros(N, bool)
            for s in range(steps):
                h = (reach / steps)[:, None]
                bend = rng.normal(0, own, N)[:, None]
                n = norm[-1]
                way = unit(way + np.cross(n, way) * bend + np.array((0, 0, -droop)) * (sign > 0))
                want = at + way * h
                new, nn, kk = want.copy(), n.copy(), k.copy()
                for i in np.nonzero(~free)[0]:
                    q, m, j, far = self.tree.find_nearest(Vector(want[i]), 0.05)
                    if q is None or far > 0.55 * h[i, 0] + 0.001 or np.dot(m, n[i]) < -0.1:
                        free[i] = True                                    # (off the lock's tip)
                        continue
                    new[i], nn[i], kk[i] = q, m, j
                    d = self.way[j] * np.sign(self.way[j] @ way[i])
                    way[i] = 0.45 * way[i] + 0.55 * d
                if sign > 0:
                    way[free] += np.array((0, 0, -0.10))
                    new[free] = at[free] + way[free] * h[free] * 0.8
                else:
                    new[free] = at[free] + unit(way[free] - 0.8 * n[free]) * h[free] * 0.25       # (the root goes in)
                at, k = new, kk
                way = unit(way)
                out.append(at.copy())
                norm.append(nn)
                on.append(k.copy())
            return out, norm, on
        a, an, ak = go(-1, long_ * back)
        b, bn, bk = go(1, long_ * (1 - back))
        x = np.stack(a[::-1] + b[1:], 1)
        n = np.stack(an[::-1] + bn[1:], 1)
        k = np.stack(ak[::-1] + bk[1:], 1)
        pick = np.linspace(0, x.shape[1] - 1, steps + 1).round().astype(int)
        return x[:, pick], n[:, pick], k[:, pick]

    def weigh(self, p):
        """The sculpt's own weights: hair over the ears goes with the head, what hangs lower with the neck and the chest."""
        w = np.empty((len(p), len(self.bones)))
        for i, v in enumerate(p):
            _, _, k, _ = self.tree.find_nearest(Vector(v))
            w[i] = self.w[self.t[k]].mean(0)
        return self.bones, w


def ribbon(form, x, n, k, wide, taper, areas, shade, seed, roll=0.12, root=0.75, flat=False, kept=1.0):
    """Cards along lines on a form: vertices, faces, uv, card uv, normals. Deep in the hair they are dark; no wider than the lock is round."""
    rng = np.random.default_rng(seed)
    N, K, _ = x.shape
    along = unit(np.gradient(x, axis=1))
    n = unit(n - along * (n * along).sum(-1, keepdims=True))
    side = np.cross(along, n)
    a = rng.normal(0, roll, N)[:, None, None]
    side = side * np.cos(a) + n * np.sin(a)
    t = np.linspace(0, 1, K)
    w = (wide[:, None] * np.interp(t, (0, 0.2, 1), (root, 1.0, taper)))[..., None] / 2
    names = np.array([AREAS[areas[i]] for i in rng.integers(0, len(areas), N)])
    flip = rng.random(N) < 0.5
    u0, u1 = np.where(flip, names[:, 2], names[:, 0]), np.where(flip, names[:, 0], names[:, 2])
    v = names[:, 1:2] + (names[:, 3:] - names[:, 1:2]) * t[None] * np.broadcast_to(kept, N)[:, None]
    out = unit(x - hair.SKULL)
    card = np.cross(side, along)
    card *= np.sign((card * n).sum(-1, keepdims=True))
    nn = unit(0.18 * card + 0.50 * form.wide[k] + 0.32 * out)
    if flat:                                                             # (frizz throws light a little every way; much of it, and each puff is a pale or a dark leaf)
        nn = unit(nn + rng.normal(0, 0.16, (N, 1, 3)))
    s = shade[:, None] * (1 if flat else np.interp(t, (0, 0.35, 1), (0.60, 0.95, 1.0))[None]) * (0.42 + 0.58 * step(form.open[k], 0.04, 0.50))
    V = np.stack([x - side * w, x + side * w], 2).reshape(-1, 3)
    U = np.stack([np.stack([np.repeat(u0[:, None], K, 1), v], -1), np.stack([np.repeat(u1[:, None], K, 1), v], -1)], 2).reshape(-1, 2)
    C = hair.across(np.broadcast_to(s, (N, K)), flip)
    i = (np.arange(N)[:, None] * K + np.arange(K - 1)[None]).ravel() * 2
    return V, [tuple(q) for q in np.stack([i, i + 1, i + 3, i + 2], 1).tolist()], U, C, np.repeat(nn[:, :, None], 2, 2).reshape(-1, 3)


def off_the_eyes(form, x):
    """Which cards leave the eyes free, or lie where the style itself covers them."""
    eye = (np.abs(np.abs(x[..., 0]) - 0.034) < 0.022) & (np.abs(x[..., 2] - 1.656) < 0.017) & (x[..., 1] < -0.05)
    return ~eye.any(1)


def together(x, count, how, seed):
    """Locks: the ends of hairs that begin near one another are drawn to one of them."""
    if how <= 0 or len(x) < 8:
        return x
    rng = np.random.default_rng(seed)
    pick = rng.choice(len(x), max(4, len(x) // count), replace=False)
    lead = pick[np.argmin(((x[:, None, len(x[0]) // 2] - x[pick][None, :, len(x[0]) // 2]) ** 2).sum(-1), 1)]
    t = np.linspace(0, 1, x.shape[1])[None, :, None] ** 1.3
    near = np.linalg.norm(x[lead][:, -1] - x[:, -1], axis=1) < 0.030
    return x + (x[lead] - x) * t * (rng.uniform(0.4, 1.4, len(x)) * how * near)[:, None, None]


def inner(form, keep):
    """The form itself, drawn in, dark and with fewer faces, combed with the cap's hairs along its flow."""
    if not len(keep):                                                    # (under a hat a fade is its clipped sides alone)
        return np.zeros((0, 3)), [], np.zeros((0, 2)), np.zeros((0, 2)), np.zeros((0, 3))
    me = bpy.data.meshes.new("inner")
    own = np.unique(form.same[form.t[keep]], return_inverse=True)
    x = np.zeros((form.same.max() + 1, 3))
    x[form.same] = form.x - form.soft * FORM_IN
    me.from_pydata([tuple(p) for p in x[own[0]]], [], [tuple(int(i) for i in f) for f in own[1].reshape(-1, 3) if len(set(f)) == 3])
    o = bpy.data.objects.new("inner", me)
    bpy.context.scene.collection.objects.link(o)
    game.apply(o, "DECIMATE", ratio=min(1.0, FORM_FACES / len(me.polygons)))
    me.calc_loop_triangles() if o.data is me else o.data.calc_loop_triangles()
    x = sew.points(o)
    t = np.empty(len(o.data.loop_triangles) * 3, np.int32)
    o.data.loop_triangles.foreach_get("vertices", t)
    t = t.reshape(-1, 3)
    bpy.data.objects.remove(o)
    _, m, d = form.head.near(x)
    x = x + m * np.clip(0.0008 - d, 0, 0.01)[:, None] * (d > -0.02)[:, None]
    p = x[t]
    mid = p.mean(1)
    k = np.array([form.tree.find_nearest(Vector(q))[2] for q in mid])
    way, n = form.way[k], form.n[k]
    side = np.cross(way, n)
    a = AREAS["cap"]
    u, v = ((p - mid[:, None]) * side[:, None]).sum(-1), ((p - mid[:, None]) * way[:, None]).sum(-1)
    rng = np.random.default_rng(3)
    u = a[0] + (a[2] - a[0]) * (0.5 + np.clip(u / 0.13 + rng.uniform(-0.36, 0.36, len(t))[:, None], -0.48, 0.48))
    v = a[1] + (a[3] - a[1]) * (0.5 + np.clip(v / 0.055, -0.48, 0.48))
    s = np.repeat((0.16 + 0.24 * step(form.open[k], 0.1, 0.7))[:, None], 3, 1)
    return p.reshape(-1, 3), [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(t))], np.stack([u, v], -1).reshape(-1, 2), np.stack([s * 0, s], -1).reshape(-1, 2), np.repeat(form.wide[k][:, None], 3, 1).reshape(-1, 3)


def cropped(form, inside, lower, seed):
    """Close hair on the scalp where the form is only a cap on it, and where the form leaves it bare (a gap between its locks, a nape
    under hair put up: skin there is a hole in a wig)."""
    head = form.head
    drawn = BVHTree.FromPolygons([tuple(q) for q in inside[0]], [tuple(int(i) for i in f) for f in inside[1]])      # (thinned, it cuts under the skin here and there)
    lean = np.concatenate([np.zeros((1, 3)), np.random.default_rng(4).normal(0, 0.45, (6, 3))])
    def low(p):
        return np.array([form.tree.find_nearest(Vector(q))[3] for q in p]) < lower + 0.010
    def bare(p):
        m = head.near(p)[1]
        return np.array([any(drawn.ray_cast(Vector(a + b * 0.0004), Vector(b + c), 0.12)[0] is None for c in lean) for a, b in zip(p, m)])
    def where(p):
        return step(hair.hairline(p), 0.002, 0.004) * (low(p) | bare(p))
    p, n = head.scatter(900, where, seed)
    if len(p) < 4:
        return []
    def over(p):
        line = hair.hairline(p)
        return np.where(low(p), line - 0.016 - 0.030 * step(1.70 - p[:, 2], 0.0, 0.05), np.where(bare(p), line - 0.004, -0.01))      # (shorter down the sides)
    return [hair.cap(head, over, 0.62)] + hair.close(head, p, n, seed)


def trimmed(x, n, k, at):
    """Hairs cut at heights `at`: those that begin over it, shortened to it; which those are; how much of a lock's drawing each
    keeps (a cut one ends blunt, without its point)."""
    ok = x[:, 0, 2] > at + 0.02
    x, n, k, at = x[ok].copy(), n[ok].copy(), k[ok].copy(), at[ok]
    s, kept = np.arange(x.shape[1], dtype=float), np.ones(len(x))
    for i in np.nonzero((x[..., 2] < at[:, None]).any(1))[0]:
        j = np.nonzero(x[i, :, 2] < at[i])[0][0]
        end = j - 1 + (x[i, j - 1, 2] - at[i]) / max(x[i, j - 1, 2] - x[i, j, 2], 1e-6)
        q = s / s[-1] * end
        kept[i] = 0.72
        x[i], n[i] = (np.stack([np.interp(q, s, a[i, :, c]) for c in range(3)], 1) for a in (x, n))
        k[i] = k[i][np.round(q).astype(int)]
    return x, n, k, ok, kept


def groomed(form, style, cut=None):
    """The style's hair laid over its form: parts for made(). `cut`: a height it is cut at."""
    kind = KINDS[STYLES[style]]
    form.aim(style in UP)
    rng = np.random.default_rng(sum(map(ord, style)))
    seed = int(rng.integers(1 << 30))
    seen = step(form.open, 0.03, 0.16)
    if style in CROPPED:                                                 # (where the form hugs the scalp it is skin and short hair, not a cap)
        high = form.high[form.t].mean(1)
        seen = seen * (high > CROPPED[style])
    parts = []
    keep = np.nonzero((form.open > 0.004) & ((form.high[form.t].mean(1) > CROPPED[style]) if style in CROPPED else True))[0]
    if cut:
        keep = keep[form.mid[keep, 2] > cut + 0.012]
    parts.append(inner(form, keep))
    parts += cropped(form, parts[0], CROPPED.get(style, -1.0), seed + 9)
    puff = STYLES[style] == "frizz"
    lo, hi = kind["off"]
    for layer, dense, off, shade, wide in (("under", kind["under"], (lo - 0.0005, lo + 0.0005), (0.55, 0.72), 1.25), ("main", kind["main"], (lo, hi), (0.78, 1.12), 1.0)):
        kept = 1.0
        if not dense:
            continue
        p, k = form.scatter(dense, seen, seed + len(parts))
        if not len(p):                                                   # (all of it under the hat)
            continue
        L = rng.uniform(*kind["long"], len(p))
        if puff:
            x, n, k = stubs(form, p, k, L, seed + 3 + len(parts), 0.55 if layer == "main" else 0.15)
        else:
            x, n, k = form.lines(p, k, L, seed + 3 + len(parts), own=0.05 if STYLES[style] == "braid" else 0.09)
            x = together(x, 5, kind["together"], seed + 5)
        if cut:
            x, n, k, ok, kept = trimmed(x, n, k, cut + rng.uniform(-0.004, 0.007, len(p)))
            p = p[ok]
        ok = ~through_the_ear(x).any(1) & (style in ONE_EYE or off_the_eyes(form, x))
        x, n, k, p, kept = x[ok], n[ok], k[ok], p[ok], np.broadcast_to(kept, len(ok))[ok]
        x = x + n * rng.uniform(*off, len(p))[:, None, None] * np.sin(np.linspace(0.25, 1, x.shape[1]) * np.pi / 2)[None, :, None]
        parts.append(ribbon(form, x, n, k, rng.uniform(*kind["wide"], len(p)) * wide, 1.0 if puff else 0.8, kind["areas"], rng.uniform(*shade, len(p)), seed + 7, flat=puff, root=1.0 if puff else 0.75, kept=kept))
    kept = 1.0
    p, k = form.scatter(kind["some"], seen * step(form.open, 0.3, 0.6), seed + 21)
    if not len(p):
        return parts
    L = rng.uniform(*kind["long"], len(p)) * rng.uniform(0.5, 1.1, len(p))
    x, n, k = stubs(form, p, k, L, seed + 22, 0.9) if puff else form.lines(p, k, L, seed + 22, own=0.30, back=0.4)
    if cut:
        x, n, k, ok, kept = trimmed(x, n, k, cut + rng.uniform(-0.003, 0.012, len(p)))
        p = p[ok]
    t = np.linspace(0, 1, x.shape[1])[None, :, None]
    x = x + n * (rng.uniform(0.003, 0.011, len(p))[:, None, None] * t)
    ok = ~through_the_ear(x).any(1) & (style in ONE_EYE or off_the_eyes(form, x))
    x, n, k, p, kept = x[ok], n[ok], k[ok], p[ok], np.broadcast_to(kept, len(ok))[ok]
    parts.append(ribbon(form, x, n, k, rng.uniform(0.7, 1.0, len(p)) * kind["wide"][1], 1.0, kind["loose"], np.full(len(p), 1.12), seed + 23, roll=0.5, kept=kept))
    return parts


def stubs(form, p, k, long_, seed, stand):
    """Puffs of frizz: short cards any way round on the form, half of each standing off it."""
    rng = np.random.default_rng(seed)
    n = form.n[k]
    a = rng.normal(size=p.shape)
    a = unit(a - n * (a * n).sum(1, keepdims=True))
    tilt = rng.uniform(-stand, stand, len(p))[:, None]
    a, m = a * np.cos(tilt) + n * np.sin(tilt), n * np.cos(tilt) - a * np.sin(tilt)
    t = np.linspace(-0.5, 0.5, 3)[None, :, None]
    x = p[:, None] + a[:, None] * t * long_[:, None, None] - n[:, None] * (np.abs(t) * 2) ** 2 * 0.0035
    return x, np.repeat(m[:, None], 3, 1), np.repeat(k[:, None], 3, 1)


def made(form, parts, name="hair"):
    """One mesh of the parts, with the sculpt's own weights, clear of the skin."""
    v, f, u, c, n = hair.joined(parts)
    _, m, d = form.head.near(v)
    v = clear_of_collars(form.head, v + m * np.clip(0.0007 - d, 0, 0.006)[:, None], gap=0.0010, soft=0.003)
    # (no lock is lit as if it faced the head, or the cut a hat makes through the sculpt: a pale scrap among dark ones)
    out = unit(v - np.stack([0 * d, 0 * d + 0.012, np.clip(v[:, 2], 1.60, 1.69)], 1))
    n = unit(n + out * 1.6 * np.maximum(0.55 - (n * out).sum(1), 0)[:, None])
    def weigh(p):
        """What lies on the skin goes with the skin under it (a sculpt's nape went with the head alone: it left the neck or sank into it
        at every nod), what stands off it with the sculpt."""
        skin, sculpt = form.head.bones, form.weigh(p)[1]
        bones = sorted({*skin, *form.bones})
        k = step(np.linalg.norm(p - form.head.near(p)[0], axis=1), 0.005, 0.020)[:, None]
        near, w = k[:, 0] < 1, np.zeros((len(p), len(bones)))
        w[:, [bones.index(b) for b in form.bones]] = sculpt * k
        w[np.ix_(near, [bones.index(b) for b in skin])] += form.head.weights(p[near]) * (1 - k[near])
        np.put_along_axis(w, np.argsort(w, 1, kind="stable")[:, :-4], 0, 1)
        return bones, w / w.sum(1, keepdims=True)
    return hair.mesh(name, (v, f, u, c, n), form.head, weights=weigh)


def main():
    folder = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    for name in sys.argv[sys.argv.index("--") + 2:]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        with bpy.data.libraries.load(os.path.join(folder, "head.blend")) as (there, here):
            here.objects = ["skin"]
        head = hair.Head(here.objects[0])
        form = Form(name, head)
        parts = groomed(form, name.split("@")[0])
        if "@" in name:                                                  # (one file for every hat)
            parts = [a for a in (pressed(Hat(list(BELOW), head), a) for a in parts) if len(a[1])]
        o = made(form, parts)
        o["sheen"] = 0.3 if STYLES[name.split("@")[0]] == "frizz" else CUT.get(name.split("@")[0], 1.0)                                    # (hairs that run every way have none together)
        game.store(folder, name, {"Hair": o})
        print("GROOM", name, sum(len(q.vertices) - 2 for q in o.data.polygons), "triangles", flush=True)


if __name__ == "__main__":
    main()
