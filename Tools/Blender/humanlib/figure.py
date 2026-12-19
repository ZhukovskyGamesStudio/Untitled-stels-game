"""The figure every player is: a sculpted man, retopologised for the game, in our rest pose (human_body/figure.blend: the mesh
"Body" with its skin weights and the armature "Rig" whose rest it stands in), and how what is made on the tailor's mannequin
(body.py, face.py — the parametric fields) is put on him.

  * the skeleton — the mannequin's bones by name and parent, on this man's own joints (`bones`): the takes are made on it;
  * `carry` — a smooth map of space from the mannequin's to the figure's (human_fit.py measures it: fit.npz). Every garment,
    hairstyle and hat is cut, hung, baked and weighed on the mannequin and then carried over as a whole: layers keep their order
    because the map is of the space they lie in, not of each of them — and each keeps its distance from the skin (`level`);
  * `distance` — how far a point is from his skin (negative: inside).

The editor's sliders are warps of the same space: humanlib/shape.py.
"""
import functools
import os

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "human_body")
SOURCE = os.path.join(DIR, "figure.blend")

# the parts of "Body" (its vertex attribute "part"): the skin of the trunk, the arms and the head with the shorts; the hair
# (not used: ours is cards); the legs; the mouth's inside; the shorts' fly; the tongue; the eyes; the nipples
SKIN, HAIR, LEGS, MOUTH, FLY, TONGUE, EYES = (0,), (1,), (2, 3), (4,), (5,), (6,), (7, 8)

# the face's landmarks, metres (the left side of a pair; measured on the mesh)
FACE = {k: np.array(v) for k, v in dict(
    eye=(0.0304, -0.0800, 1.6676), ear=(0.0785, 0.0110, 1.6480), brow=(0.0290, -0.1005, 1.6790), mouth_corner=(0.0262, -0.0985, 1.5990),
    nose=(0.0, -0.1297, 1.6300), mouth=(0.0, -0.1125, 1.5990), chin=(0.0, -0.1079, 1.5720), under_chin=(0.0, -0.0719, 1.5544),
    crown=(0.0, 0.0050, 1.7830), occiput=(0.0, 0.0866, 1.6950), forehead=(0.0, -0.1044, 1.7130)).items()}
EYE_R = 0.0138                          # an eyeball's radius


@functools.lru_cache(None)
def source():
    """The figure's arrays: points, polygons (vertex tuples), part per vertex, weights (n, bones), bone names, bones' (head, tail, parent)."""
    with bpy.data.libraries.load(SOURCE) as (_, to):
        to.objects = ["Body", "Rig"]
    mesh, rig = to.objects
    m = mesh.data
    n = len(m.vertices)
    x = np.empty(n * 3, np.float32)
    m.vertices.foreach_get("co", x)
    part = np.empty(n, np.int32)
    m.attributes["part"].data.foreach_get("value", part)
    names = [b.name for b in rig.data.bones]
    at = {g.index: names.index(g.name) for g in mesh.vertex_groups if g.name in names}
    w = np.zeros((n, len(names)))
    for v in m.vertices:
        for g in v.groups:
            if g.group in at:
                w[v.index, at[g.group]] = g.weight
    joints = {b.name: (np.array(b.head_local), np.array(b.tail_local), b.parent.name if b.parent else None) for b in rig.data.bones}
    faces = [tuple(p.vertices) for p in m.polygons]
    bpy.data.objects.remove(mesh)
    bpy.data.objects.remove(rig)
    return dict(x=x.reshape(-1, 3).astype(float), faces=faces, part=part, w=w, names=names, bones=joints)


def bones():
    """The skeleton's table as anim.BONES has it: (name, head, tail, parent), the mannequin's order."""
    from . import anim
    b = source()["bones"]
    return [(n, b[n][0], b[n][1], p) for n, _, _, p in anim.MANNEQUIN]


def joints():
    """Where the bones start (and where the chains end) on the figure, by name."""
    return _joints(bones())


def mannequin_joints():
    from . import anim
    return _joints(anim.MANNEQUIN)


def _joints(table):
    out = {}
    for n, h, t, _ in table:
        if n.startswith(("forearm_twist", "upper_arm_half", "head")) or n[:-2].endswith((".2", ".3")):
            continue                                                       # (helpers; the fingers' outer joints: nothing is worn there)
        out[n] = np.array(h, float)
        if n.startswith("toe."):
            out[n + "|end"] = np.array(t, float)
    return out


@functools.lru_cache(None)
def tree():
    """(BVH of the skin that bounds him — the trunk, the arms, the head, the legs, no hair —, the faces' normals)."""
    s = source()
    keep = [f for f in s["faces"] if s["part"][f[0]] in SKIN + LEGS + EYES]
    x = s["x"]
    tris = [t for f in keep for t in ([f] if len(f) == 3 else [(f[0], f[1], f[2]), (f[0], f[2], f[3])])]
    a = np.array(tris)
    n = np.cross(x[a[:, 1]] - x[a[:, 0]], x[a[:, 2]] - x[a[:, 0]])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    return BVHTree.FromPolygons([tuple(p) for p in x], tris), n


def distance(points, far=0.25):
    """(how far each point is from the skin — negative inside —, the way out of it there)."""
    bvh, normal = tree()
    d, g = np.zeros(len(points)), np.zeros((len(points), 3))
    for i, p in enumerate(np.asarray(points, float)):
        hit, _, f, r = bvh.find_nearest(p, far)
        if hit is None:
            d[i] = far
            continue
        v = p - np.array(hit)
        inside = v @ normal[f] < 0
        d[i] = -r if inside else r
        g[i] = normal[f] if r < 1e-4 else v / r * (-1 if inside else 1)
    return d, g


@functools.lru_cache(None)
def _fit():
    d = np.load(os.path.join(DIR, "fit.npz"))
    old, new = d["old"].astype(float), d["new"].astype(float)
    kd = KDTree(len(old))
    for i, p in enumerate(old):
        kd.insert(p, i)
    kd.balance()
    return old, new, kd


NEAR, WIDEN = 0.012, 0.8              # how wide the map averages the skin's moves: on the skin, and how much wider per metre off it


def carry(points, normals=None):
    """Points of the mannequin's space in the figure's: each goes as the skin round it went, averaged over a patch that
    widens with the distance from it (so the map stays smooth out where cloth hangs). With `normals`: (points, the
    directions turned as the map turns there)."""
    old, new, kd = _fit()
    move = new - old
    out = np.array(points, float)
    ways = None if normals is None else np.array(normals, float)
    for i, p in enumerate(np.asarray(points, float)):
        _, _, r = kd.find(p)
        s = NEAR + WIDEN * r
        hits = kd.find_range(p, r + 1.6 * s)
        j = np.fromiter((h[1] for h in hits), int, len(hits))
        d = np.fromiter((h[2] for h in hits), float, len(hits))
        w = np.exp(-((d - r) / (0.75 * s)) ** 2) * np.clip(1 - (d - r) / (1.6 * s), 0, 1)
        w /= w.sum()
        mean = w @ move[j]
        out[i] = p + mean
        if ways is not None:
            # the map's slope there (a plane fitted to the moves), and a normal goes by its inverse's transpose
            x = old[j] - w @ old[j]
            A = (x * w[:, None]).T @ x
            G = np.linalg.solve(A + np.eye(3) * (np.trace(A) * 0.05 + 1e-12), (x * w[:, None]).T @ (move[j] - mean)).T
            v = np.linalg.solve((np.eye(3) + G).T, ways[i])
            ways[i] = v / max(np.linalg.norm(v), 1e-9)
    return out if ways is None else (out, ways)


@functools.lru_cache(None)
def _back():
    old, new, _ = _fit()
    kd = KDTree(len(new))
    for i, p in enumerate(new):
        kd.insert(p, i)
    kd.balance()
    return kd


UNCARRY = 14                    # rounds of the map's inverse


def uncarry(points):
    """Points on the figure's skin, where they are on the mannequin's (`carry` the other way; for the rules that weigh and
    paint by the mannequin's measures)."""
    old, new, _ = _fit()
    kd = _back()
    move = old - new
    out = np.array(points, float)
    for i, p in enumerate(np.asarray(points, float)):
        hits = kd.find_n(p, 24)
        j = np.fromiter((h[1] for h in hits), int, len(hits))
        d = np.fromiter((h[2] for h in hits), float, len(hits))
        w = np.exp(-((d - d[0]) / max(0.5 * (d[-1] - d[0]), 1e-4)) ** 2)
        out[i] = p + (w[:, None] * move[j]).sum(0) / w.sum()
    # (a first guess by the nearest pairs; brought home by the map itself — the skin of the nape read its weights 23 mm off
    # where the collar over it read its own, and slid out of it)
    x = np.asarray(points, float)
    best, left = out.copy(), np.full(len(x), np.inf)
    for _ in range(UNCARRY):
        off = carry(out) - x
        far = np.linalg.norm(off, axis=1)
        good = far < left
        best[good], left[good] = out[good], far[good]
        out = best - 0.7 * (carry(best) - x) if not good.all() else out - 0.8 * off
    return best


def mannequin_distance(points):
    """How far points are from the mannequin's skin (negative: inside), by the fit's points and their normals."""
    old, _, kd = _fit()
    n = np.load(os.path.join(DIR, "fit.npz"))["normal"].astype(float)
    out = np.zeros(len(points))
    for i, p in enumerate(np.asarray(points, float)):
        hits = kd.find_n(p, 6)
        j = np.fromiter((h[1] for h in hits), int, len(hits))
        r = np.fromiter((h[2] for h in hits), float, len(hits))
        if r[0] < 0.03:
            w = 1 / (r + 1e-3) ** 2
            out[i] = (((p - old[j]) * n[j]).sum(1) * w).sum() / w.sum()
        else:
            out[i] = r[0] * (1 if (p - old[j[0]]) @ n[j[0]] > 0 else -1)
    return out


def level(points, gap, rounds=3, fade=(0.025, 0.045), most=0.012):
    """Carried points moved along the way out of the figure's skin until each is as far from it as it was from the
    mannequin's (`gap`: mannequin_distance before the carrying); what hangs far off is left where the map put it."""
    q = np.array(points, float)
    t = np.clip((np.abs(gap) - fade[0]) / (fade[1] - fade[0]), 0, 1)
    share = 1 - t * t * (3 - 2 * t)
    near = share > 0
    for _ in range(rounds):
        d, g = distance(q[near])
        q[near] += g * np.clip((gap[near] - d) * share[near], -most, most)[:, None]
    return q
