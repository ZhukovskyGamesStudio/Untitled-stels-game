"""What all hair on the head stands on — where it grows (hairline), which way it lies (comb), how high it may stand (worn), the skin it takes its
weights from (Head), its game mesh (mesh) — and the hair that is no hairstyle: the four brows with their lashes, the stubble.
(The hairstyles and the beard: cuts.py, falls.py, tied.py, beards.py, laid of their hairs by grown.py.)

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/hair.py -- <trial folder>
Reads <trial>/head.blend; writes <trial>/items/stubble.blend and brows.blend (Brows0 … 3, the lashes with each)."""
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import game  # noqa: E402
import sew  # noqa: E402
from maths import step, unit  # noqa: E402
from morphs import add_shapes  # noqa: E402
from strands import AREAS  # noqa: E402

WHORL = np.array((0.014, 0.052, 1.772))
SKULL = np.array((0.0, 0.004, 1.690))
ROUND = 0.30                              # a card's roundness to the light: more, and each caught a highlight of its own (the lock is round by its normals)


def in_the_ear(p):
    """Which points of the skin are his ear's bowl or its front: the bowl is no farther out than the skull behind the ear is, and clipped
    hair, told only to keep off what stands out, grew in it. (No skull is as wide as 73 mm, half of it.)"""
    side, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
    bowl = (side > 0.050) & (np.hypot((y + 0.004) / 0.013, (z - 1.648) / 0.027) < 1)
    return bowl | ((side > 0.0735) & (y < 0.004) & (np.abs(z - 1.648) < 0.034))


def hairline(p):
    """How far a point of the head is inside the hair (metres, > 0 inside)."""
    side = np.abs(p[:, 0])
    line = np.interp(p[:, 1], [-0.12, -0.085, -0.062, -0.040, -0.012, 0.018, 0.040, 0.085], [1.722, 1.720, 1.700, 1.660, 1.650, 1.600, 1.572, 1.562])
    line = line + 0.010 * np.exp(-((side - 0.043) / 0.014) ** 2) * step(-p[:, 1], 0.05, 0.08)       # (the temples a little back)
    a = p[:, 0] * 9 + p[:, 1] * 7
    line = line + 0.0011 * np.sin(a * 31 + 1) + 0.0009 * np.sin(a * 67 + 2) + 0.0006 * np.sin(a * 143)                    # (nobody's is a ruled line)
    ear = np.hypot((p[:, 1] - 0.012) / 0.026, (p[:, 2] - 1.648) / np.where(p[:, 2] > 1.648, 0.029, 0.040))
    return np.where(in_the_ear(p), -0.02, np.minimum(p[:, 2] - line, np.where(side > 0.070, (ear - 1) * 0.03, 1.0)))


class Head:
    def __init__(self, o):
        me = o.data
        me.calc_loop_triangles()
        self.x = sew.points(o)
        t = np.empty(len(me.loop_triangles) * 3, np.int32)
        me.loop_triangles.foreach_get("vertices", t)
        self.t = t.reshape(-1, 3)
        self.t = self.t[self.x[self.t][:, :, 2].min(1) > 1.45]
        self.tree = BVHTree.FromPolygons([tuple(v) for v in self.x], [tuple(int(i) for i in f) for f in self.t])
        a, b, c = (self.x[self.t[:, i]] for i in range(3))
        n = np.cross(b - a, c - a)
        self.area, self.n = np.linalg.norm(n, axis=1) / 2, unit(n)
        soft = np.zeros_like(self.x)
        for i in range(3):
            np.add.at(soft, self.t[:, i], n)
        self.soft = unit(soft)                                         # (the normals at the points)
        self.bones = [g.name for g in o.vertex_groups]
        self.w = np.zeros((len(self.x), len(self.bones)))
        for v in me.vertices:
            for g in v.groups:
                self.w[v.index, g.group] = g.weight

    def scatter(self, count, where, seed):
        """Even points on the skin where `where(points)` > 0 (their chance): (points, normals)."""
        rng = np.random.default_rng(seed)
        some = where(self.x[self.t].reshape(-1, 3)).reshape(-1, 3).max(1) + where(self.x[self.t].mean(1)) > 0                # (only skin it can be on)
        share = self.area * some
        i = rng.choice(len(self.t), count * 40, p=share / share.sum())
        r1, r2 = np.sqrt(rng.random(len(i))), rng.random(len(i))
        p = np.einsum("ij,ijk->ik", np.stack([1 - r1, r1 * (1 - r2), r1 * r2], 1), self.x[self.t[i]])
        k = rng.random(len(p)) < where(p)
        p, n = p[k], self.n[i][k]
        area = share.sum() * k.mean()
        gap = 0.72 * np.sqrt(area / count)
        cell = {}
        keep = []
        for j, q in enumerate(p):                                     # (no two nearer than `gap`)
            c = tuple(np.floor(q / gap).astype(int))
            if all(np.linalg.norm(q - o) > gap for d in np.ndindex(3, 3, 3) for o in cell.get((c[0] + d[0] - 1, c[1] + d[1] - 1, c[2] + d[2] - 1), ())):
                cell.setdefault(c, []).append(q)
                keep.append(j)
                if len(keep) == count:
                    break
        return p[keep], n[keep]

    def near(self, p):
        """(the skin's nearest point, its outward normal, how far over it) for points."""
        q, n = np.empty_like(p), np.empty_like(p)
        for i, v in enumerate(p):
            a, b, _, _ = self.tree.find_nearest(Vector(v))
            q[i], n[i] = a, b
        d = ((p - q) * n).sum(1)
        return q, n, d


    def weigh(self, p):
        return self.bones, self.weights(p)

    def weights(self, p):
        """The bones of the skin under points: what lies on the nape goes with the neck, not with the head."""
        w = np.empty((len(p), len(self.bones)))
        for i, v in enumerate(p):
            q, _, k, _ = self.tree.find_nearest(Vector(v))
            a, b, c = self.x[self.t[k]]
            s, _, _, _ = np.linalg.lstsq(np.stack([b - a, c - a], 1), np.array(q) - a, rcond=None)
            w[i] = np.clip((1 - s.sum(), *s), 0, 1) @ self.w[self.t[k]]
        np.put_along_axis(w, np.argsort(w, 1, kind="stable")[:, :-4], 0, 1)        # (four bones a point)
        return w / w.sum(1, keepdims=True)


def worn(p):
    """How high hair may stand at points: as far as the headphones' band, under their pads next to nothing."""
    side, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    band = np.where((np.abs(y - 0.006) < 0.021) & (z > 1.695), 0.0125, 1.0)
    pad = np.where((side > 0.055) & (np.hypot((y - 0.010) / 0.042, (z - 1.648) / 0.052) < 1), 0.0025, 1.0)
    return np.minimum(band, pad)


def comb(p, n):
    """Which way hair lies at points of the head: from the whorl, forward and to one side over the forehead, down the sides."""
    way = p - WHORL
    way = way - n * (way * n).sum(1, keepdims=True)
    way = unit(way)
    front = step(-p[:, 1], -0.03, 0.06)[:, None] * step(p[:, 2], 1.69, 1.73)[:, None]
    way = way + front * np.array((-0.85, -0.55, 0.05))                                 # (pushed to his right)
    side = step(np.abs(p[:, 0]), 0.045, 0.07)[:, None]
    way = way + side * np.array((0, 0.22, -0.7))
    back = step(p[:, 1], 0.03, 0.07)[:, None]
    way = way + back * np.array((0, 0, -0.6))
    return unit(way - n * (way * n).sum(1, keepdims=True))


def outwards(x, skin):
    """Which way is out of the hair at points: as the skin under them looks and away from the skull. At the nape and behind the jaw the skull's
    middle is above, "away from it" is down along the neck: there cards were turned to the light with their inner side — pale chips."""
    out = unit(x - SKULL)
    return unit(skin + out * np.clip((skin * out).sum(-1, keepdims=True), 0, 1))


def strips(head, lines, wide, taper, names, roll, seed):
    """Cards along lines (n, k, 3) on the skin, `wide` (n,), `taper` of it at their ends: vertices, faces, uv, card uv, normals."""
    rng = np.random.default_rng(seed)
    N, K, _ = lines.shape
    along = unit(np.gradient(lines, axis=1))
    n = head.near(lines.reshape(-1, 3))[1].reshape(N, K, 3)
    out = outwards(lines, n)
    n = unit(n - along * (n * along).sum(-1, keepdims=True))
    side = np.cross(along, n)
    a = rng.normal(0, roll, N)[:, None, None] * np.linspace(0.3, 1, K)[None, :, None]
    side = side * np.cos(a) + n * np.sin(a)
    t = np.linspace(0, 1, K)
    w = (wide[:, None] * np.interp(t, (0, 0.25, 1), (0.75, 1.0, taper)))[..., None] / 2
    area = np.array([AREAS[names[i]] for i in rng.integers(0, len(names), N)])
    flip = rng.random(N) < 0.5
    nn = unit(0.60 * out + 0.40 * np.cross(side, along) * np.sign((np.cross(side, along) * out).sum(-1, keepdims=True)))
    u0, u1 = np.where(flip, area[:, 2], area[:, 0]), np.where(flip, area[:, 0], area[:, 2])
    v = area[:, 1:2] + (area[:, 3:] - area[:, 1:2]) * t[None]
    i = (np.arange(N)[:, None] * K + np.arange(K - 1)[None]).ravel() * 2
    return (np.stack([lines - side * w, lines + side * w], 2).reshape(-1, 3), np.stack([i, i + 1, i + 3, i + 2], 1),
            np.stack([np.stack([np.repeat(u0[:, None], K, 1), v], -1), np.stack([np.repeat(u1[:, None], K, 1), v], -1)], 2).reshape(-1, 2),
            across(np.tile(np.interp(t, (0, 0.45, 1), (0.42, 0.9, 1.0)), (N, 1)), flip), np.repeat(nn[:, :, None], 2, 2).reshape(-1, 3))


def across(shade, flip):
    """The card's own uv, both edges of N cards at K places: how round it is to the light — the way its picture runs, as the game's
    tangent does (Hair.shader) — and its shade."""
    x = np.broadcast_to(np.where(flip, ROUND, -ROUND)[:, None], shade.shape)
    return np.stack([np.stack([x, shade], -1), np.stack([-x, shade], -1)], 2).reshape(-1, 2)


def laid(head, p, n, way, long_, wide, names, off, card, along=4, across=4):
    """Patches of short hair lying on the skin all over, `off` above it, p in the middle of each, along `way`; none of it in an ear."""
    way = unit(way - n * (way * n).sum(1, keepdims=True))
    side = np.cross(way, n)
    V, F, U = [], [], []
    for i in range(len(p)):
        a = AREAS[names[i % len(names)]]
        grid = [(r, c) for r in np.linspace(0, 1, along) for c in np.linspace(0, 1, across)]
        V += [p[i] + way[i] * long_[i] * (r - 0.5) + side[i] * wide[i] * (c - 0.5) for r, c in grid]
        U += [(a[0] + (a[2] - a[0]) * c, a[1] + (a[3] - a[1]) * r) for r, c in grid]
        F += [tuple(len(grid) * i + r * across + c + k for k in (0, 1, across + 1, across)) for r in range(along - 1) for c in range(across - 1)]
    on, m, _ = head.near(np.array(V))
    F = np.array(F)
    F = F[~in_the_ear(on[F]).any(1)]                                     # (those faces alone: without the whole patch the skin round the ear was bare)
    return on + m * off, F, np.array(U), np.tile(np.array(card, float), (len(on), 1)), m


def facing(v, f, n):
    """The faces turned to the side their points' normals look to. A card is seen from both sides, but the game reads which way its hairs run
    off the picture and the face's side together: on a card turned from its normal they ran, and its hairs were counted (grown.py), mirrored."""
    out, f = [], [tuple(int(i) for i in q) for q in f]
    for q in f:
        halves = [np.cross(v[q[i]] - v[q[0]], v[q[i + 1]] - v[q[0]]) for i in range(1, len(q) - 1)]
        a = sum(halves)
        if len(q) > 3 and a @ a < 0.04 * sum(np.linalg.norm(h) for h in halves) ** 2:      # (folded over itself: it has no side, Blender gives its corners no normal)
            out += facing(v, [(q[0], q[i], q[i + 1]) for i in range(1, len(q) - 1)], n)
        else:
            out.append(q[::-1] if a @ n[list(q)].sum(0) < 0 else q)
    return out


def mesh(name, parts, head, weights=None):
    v, f, uv, card, n, *counted = parts
    v, n = np.asarray(v, float), np.asarray(n, float)
    n = np.where(np.linalg.norm(n, axis=1, keepdims=True) > 1e-3, n, unit(v - SKULL))              # (a tip rolled up on itself has none)
    f = facing(v, f, n)
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in v], [], f)
    loop = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", loop)
    for layer, a in (("UVMap", uv), ("Card", card), *zip(("Count", "Way"), counted)):
        me.uv_layers.new(name=layer).data.foreach_set("uv", a[loop].astype(np.float32).ravel())
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    me.normals_split_custom_set_from_vertices([tuple(q) for q in n])
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    bones, w = (weights or head.weigh)(v)
    for k in np.nonzero(w.max(0) > 0.001)[0]:
        group = o.vertex_groups.new(name=bones[k])
        for i in np.nonzero(w[:, k] > 0.001)[0]:
            group.add([int(i)], float(w[i, k]), "REPLACE")
    print("HAIR", name, sum(len(q) - 2 for q in f), "triangles")
    return o


def joined(parts):
    """One mesh's arrays of several: (vertices, faces, uv, card uv, normals); no points that no face has."""
    V, F, U, C, N = [], [], [], [], []
    at = 0
    for v, f, u, c, n in map(tuple, parts):
        on = np.zeros(len(v), bool)
        on[[int(i) for q in f for i in q]] = True
        to = np.cumsum(on) - 1 + at
        F += [tuple(int(to[i]) for i in q) for q in f]
        at += on.sum()
        for a, b in zip((V, U, C, N), (v, u, c, n)):
            a.append(np.asarray(b)[on])
    return np.concatenate(V), F, np.concatenate(U), np.concatenate(C), np.concatenate(N)


def crown(x, a):
    """Where the cap's drawing (its place in the atlas: a) lies at points of the head: its hairs run out from the whorl, one drawing beside the other all round and one below
    the other, each turned over so that they join. (Every triangle at a spot of its own was a mosaic wherever a parting showed it.)"""
    up = unit(WHORL - SKULL)
    side = unit(np.cross(up, (1.0, 0, 0)))
    d = unit(x - SKULL)
    round_, down = np.arctan2(d @ np.cross(up, side), d @ side) / (2 * np.pi) * 10, np.arccos(np.clip(d @ up, -1, 1)) * 0.095 / 0.075       # (ten round the head: 5 cm each at its widest; 7.5 cm long)
    # (a triangle across the seam behind goes on past it)
    round_ = round_ + 10 * ((round_[..., :1] - round_) > 5) - 10 * ((round_ - round_[..., :1]) > 5)
    fold = lambda q: 0.03 + 0.94 * np.abs((q + 1) % 2 - 1)               # noqa: E731
    return np.stack([a[0] + (a[2] - a[0]) * fold(round_), a[1] + (a[3] - a[1]) * fold(down)], -1)


def cap(head, over, area):
    """Hair on the scalp itself, where over(points) > 0: a gap between locks shows hair, not skin (grown.felt)."""
    x, n = head.x[head.t], head.soft[head.t]
    u = crown(x, area)
    x = np.concatenate([x, x + n * 0.0005, n, u], -1)                  # (a corner's place on the skin, over it, normal, uv: cut together)
    where = lambda x: over(x[:, :, :3].reshape(-1, 3)).reshape(-1, 3)      # noqa: E731
    on = where(x)
    x, edge = x[(on > 0).all(1)], x[(on > 0).any(1) & (on <= 0).any(1)]                                      # (cut finer where the hair ends: no saw)
    for _ in range(2):
        a, b, c = edge[:, 0], edge[:, 1], edge[:, 2]
        ab, bc, ca = (a + b) / 2, (b + c) / 2, (c + a) / 2
        edge = np.concatenate([np.stack(q, 1) for q in ((a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca))])
        on = where(edge)
        x, edge = np.concatenate([x, edge[(on > 0).all(1)]]), edge[(on > 0).any(1) & (on <= 0).any(1)]
    x = x.reshape(-1, 11)
    return x[:, 3:6], np.arange(len(x)).reshape(-1, 3), x[:, 9:], np.tile((0.0, 1.0), (len(x), 1)), unit(x[:, 6:9])


# the editor's four brows (HumanLookRules.BrowStyles: each department's own): its ends (x), its arc (z at 0, 0.35, 0.65, 1 along it), how far
# hairs spread over and under it, their length along it, a bundle's width, bundles in three rows, how much its tail thins out; how much longer and
# further up than a man's the lashes that go with it are. (A woman's begins hardly lower than its middle: dipping to the nose it frowns.)
BROWS = (
    dict(ends=(0.0125, 0.0530), arc=(1.6768, 1.6802, 1.6812, 1.6768), spread=(-0.0030, 0.0026), long=(0.0075, 0.0100, 0.0080), wide=(0.0050, 0.0072), rows=(20, 19, 13), thin=0.45),
    dict(ends=(0.0148, 0.0505), arc=(1.6791, 1.6816, 1.6834, 1.6788), spread=(-0.0017, 0.0015), long=(0.0062, 0.0078, 0.0062), wide=(0.0038, 0.0052), rows=(19, 17, 9), thin=0.10, lash=(1.45, 0.0016)),
    dict(ends=(0.0105, 0.0545), arc=(1.6762, 1.6796, 1.6806, 1.6760), spread=(-0.0040, 0.0038), long=(0.0085, 0.0118, 0.0100), wide=(0.0056, 0.0080), rows=(24, 22, 18), thin=0.30),
    dict(ends=(0.0142, 0.0525), arc=(1.6788, 1.6822, 1.6843, 1.6780), spread=(-0.0024, 0.0022), long=(0.0070, 0.0090, 0.0070), wide=(0.0046, 0.0064), rows=(21, 19, 12), thin=0.15, lash=(1.45, 0.0016)),
)


def brows(head, k, lashes):
    """A brow is a couple of hundred short hairs: inner ones stand up, the outer ones lie along it. The lashes (head.py) ride with it."""
    b = BROWS[k]
    rng = np.random.default_rng(6 + k)
    lines, wide = [], []
    for sd in (1, -1):
        for t in np.concatenate([np.linspace(lo, hi, n) for (lo, hi), n in zip(((0, 1), (0.03, 0.95), (0.08, 0.75)), b["rows"])]):
            x = np.interp(t, (0, 1), b["ends"]) + rng.normal(0, 0.0006)
            z = np.interp(t, (0, 0.35, 0.65, 1), b["arc"]) + rng.uniform(*b["spread"]) * (1 - 0.45 * t) + (0.0009 if sd < 0 else 0)
            hit, n, _, _ = head.tree.ray_cast(Vector((x * sd, -0.2, z)), Vector((0, 1, 0)))
            if hit is None:
                continue
            if rng.random() < b["thin"] * step(t, 0.70, 0.95):                 # (a brow that nobody plucks thins out raggedly)
                continue
            up = np.interp(t, (0, 0.2, 0.55, 1), (1.30, 0.70, 0.12, -0.25)) + rng.normal(0, 0.20)
            way = np.array((sd * np.cos(up), 0, np.sin(up)))
            n = np.array(n)
            way = unit(way - n * (way @ n))
            L = np.interp(t, (0, 0.5, 1), b["long"]) * rng.uniform(0.85, 1.1)
            s = np.linspace(0, 1, 4)[:, None]
            pts = np.array(hit) + way * L * s + n * (0.0002 + 0.0011 * np.sin(s * 2.4))
            _, nn, d = head.near(pts)
            lines.append(pts + nn * np.maximum(0.0003 - d, 0)[:, None])
            wide.append(rng.uniform(*b["wide"]))
    lines = np.array(lines)
    v, f, uv, card, n = strips(head, lines, np.array(wide), 0.8, ["brow", "brow2"], 0.10, 41)
    lv, lf, luv = lashes
    longer, up = b.get("lash", (1.0, 0.0))
    root = np.repeat(lv[::3], 3, axis=0)                                       # (a lash: its root, its middle, its tip)
    lv = root + (lv - root) * longer + np.array((0, 0, 1.0)) * (up * np.sign(lv[:, 2] - root[:, 2]) * np.tile((0, 0.35, 1.0), len(lv) // 3))[:, None]
    m = len(v)
    o = mesh(f"Brows{k}", (np.concatenate([v, lv]), [tuple(int(i) for i in q) for q in f] + [tuple(int(i) + m for i in q) for q in lf], np.concatenate([uv, luv]),
                           np.concatenate([card, np.tile((0.0, 0.7), (len(lv), 1))]), np.concatenate([n, np.tile(unit(np.array((0, -1.0, 0.3))), (len(lv), 1))])), head)
    # (a hair and a lash go whole with their root)
    add_shapes(o, about=np.concatenate([np.repeat(lines[:, 0], 2 * lines.shape[1], axis=0), np.repeat(lv[::3], 3, axis=0)]))
    return o


def lash_arrays(o):
    uv = np.empty(len(o.data.loops) * 2, np.float32)
    o.data.uv_layers["UVMap"].data.foreach_get("uv", uv)
    at = np.empty(len(o.data.loops), np.int32)
    o.data.loops.foreach_get("vertex_index", at)
    out = np.zeros((len(o.data.vertices), 2))
    out[at] = uv.reshape(-1, 2)
    return sew.points(o), [tuple(p.vertices) for p in o.data.polygons], out


def bearded(p):
    """Where a beard grows (0 … 1): up to a line across the cheeks, round the mouth, thinner on the cheeks and under the lip."""
    y, z = p[:, 1], p[:, 2]
    top = np.interp(y, [-0.12, -0.095, -0.06, -0.03, 0.01], [1.618, 1.623, 1.627, 1.640, 1.650])
    mouth = np.hypot(p[:, 0] / 0.030, (z - 1.5990) / 0.0125)
    d = step(top - z, -0.002, 0.012) * step(z, 1.532, 1.572) * step(0.014 - y, 0, 0.012) * step(mouth, 0.98, 1.10)
    return d * (1 - 0.65 * np.exp(-((np.abs(p[:, 0]) - 0.050) / 0.020) ** 2 - ((z - 1.612) / 0.012) ** 2)) * (1 - 0.6 * np.exp(-(p[:, 0] / 0.030) ** 2 - ((z - 1.582) / 0.004) ** 2))


def stubble(head):
    """Four days of beard: patches of short hairs lying on the skin."""
    p, n = head.scatter(230, bearded, 51)
    rng = np.random.default_rng(7)
    down = np.array((0, 0, -1.0)) + rng.normal(0, 0.25, p.shape) + np.stack([np.sign(p[:, 0]) * 0.1, 0.25 * step(-p[:, 1], -0.02, 0.08) * -1, p[:, 0] * 0], 1)
    half = rng.uniform(0.0088, 0.0100, len(p))
    return mesh("stubble", joined([laid(head, p, n, down, 2 * half, 2 * half, ["patch", "patch2"], 0.0006, (0, 1))]), head)


def main():
    folder = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(os.path.join(folder, "head.blend")) as (there, here):
        here.objects = ["skin", "lashes"]
    skin, lashes = here.objects
    head = Head(skin)
    game.store(folder, "stubble", {"Hair": stubble(head)})
    made = [brows(head, k, lash_arrays(lashes)) for k in range(len(BROWS))]
    bpy.data.libraries.write(os.path.join(folder, "brows.blend"), set(made), fake_user=True)


if __name__ == "__main__":
    main()
