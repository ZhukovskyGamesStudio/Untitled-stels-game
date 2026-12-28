"""What tailor.py sews with: meshes joined and numbered, the skin's weights the game's own rules give (human.part_weights), cloth
let down, slimmed, pushed out of the body, pockets raised, cords, straps and small stiff things."""
import os
import sys
from types import SimpleNamespace

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import game  # noqa: E402
import human  # noqa: E402
import posed  # noqa: E402
import sew  # noqa: E402
from humanlib import anim, figure  # noqa: E402
from maths import step  # noqa: E402


def faces(o):
    return np.array([list(p.vertices) for p in o.data.polygons])


def middles(o, name="cut"):
    return sew.points(o, name)[faces(o)].mean(1)


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    objs[0].name = objs[0].data.name = name
    return objs[0]


def piece(o, k):
    sew.keep(o, "piece", np.full(len(o.data.vertices), float(k)))
    if "inner" not in o.data.attributes:
        sew.keep(o, "inner", np.zeros(len(o.data.vertices)))
    return o


# --------------------------------------------------------------------------- weights

_seg = None
CHEST = ["hips", "spine", "chest", "neck"]
SLEEVED = CHEST + [f"{n}.{s}" for n in ("shoulder", "upper_arm", "forearm") for s in "LR"]


def weights(name, at, bones=SLEEVED):
    """{bone: weight per point} by the game's own rules (human.part_weights), so cloth goes with the skin and with what lies under it.
    `name`: which rule — "top", "shirt" and "vest" (a layer), "trousers", "belt"; `at`: where the points hang on the figure."""
    global _seg
    if _seg is None:
        human.FIGURE = human.BUILDS["base"]
        anim.use_figure(True)
        _seg = {n: (np.array(a), np.array(b)) for n, (a, b) in anim.bone_segments().items()}
    return human.part_weights(SimpleNamespace(name=name, part="BodyClothes", bones=bones, placed=True), np.asarray(at, float), _seg)


def borrowed(w, over, at, where):
    """The weights `w` with those `where` taken from the nearest place of the mesh `over` ((it, its weights)): what lies against a cloth goes with it."""
    o, theirs = over
    x, tree, some = sew.points(o), tree_of(o), np.nonzero(where)[0]
    found = [tree.find_nearest(Vector(p)) for p in at[some]]
    v = np.array([(list(o.data.polygons[f].vertices) * 2)[:3] for _, _, f, _ in found])
    near = 1 / (np.linalg.norm(x[v] - np.array([q[:] for q, *_ in found])[:, None], axis=2) + 1e-4)
    near /= near.sum(1, keepdims=True)
    w = {b: w.get(b, np.zeros(len(at))).copy() for b in {*w, *theirs}}
    for b in w:
        w[b][some] = (theirs[b][v] * near).sum(1) if b in theirs else 0.0
    return w


def together(parts):
    """Weights of pieces that become one mesh: [{bone: values}] → {bone: values}, in the order given."""
    names = sorted({n for w in parts for n in w})
    size = [len(next(iter(w.values()))) for w in parts]
    return {n: np.concatenate([np.broadcast_to(np.asarray(w.get(n, 0.0), float), (k,)) for w, k in zip(parts, size)]) for n in names}


# --------------------------------------------------------------------------- shaping

def around_of(o, where):
    """A cord's faces by their angle round it (−π … π): its islands are slit where that jumps."""
    a = sew.points(o, "cut")[faces(o)][:, :, 1]
    return np.where(where, np.where(np.ptp(a, axis=1) > np.pi, np.pi * 0.98, a.mean(1) - np.pi), 0.0)


def tree_of(o):
    return BVHTree.FromPolygons([tuple(v) for v in sew.points(o)], [tuple(p.vertices) for p in o.data.polygons])


def slope(o):
    """The shoulders let down: hung on arms held out, a sleeve's cap stands like a pad once they hang."""
    x = sew.points(o)
    side = np.abs(x[:, 0])
    k = step(side, 0.095, 0.185) * (1 - step(side, 0.24, 0.36)) * step(x[:, 2], 1.33, 1.43)
    x -= np.stack([np.sign(x[:, 0]) * 0.010 * k, 0 * k, 0.017 * k], 1)
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()


def evened(o, x, wide):
    """`x`, a vector per point of a cloth, without what is narrower than about 2.5 × `wide` metres; what is broader keeps its size."""
    e = np.empty(len(o.data.edges) * 2, int)
    o.data.edges.foreach_get("vertices", e)
    e = e.reshape(-1, 2)
    e = np.concatenate([e, e[:, ::-1]])
    at = sew.points(o)
    long = np.median(np.linalg.norm(at[e[:, 0]] - at[e[:, 1]], axis=1))
    many = np.maximum(np.bincount(e[:, 0], minlength=len(x)), 1)[:, None]

    def once(v):
        for _ in range(int(4 * (wide / long) ** 2) + 1):
            v = v + 0.5 * (np.stack([np.bincount(e[:, 0], v[e[:, 1], k], len(v)) for k in range(3)], 1) / many - v)
        return v
    s = once(x)
    return 2 * s - once(s)


def shouldered(o, w):
    """The line from the neck down the arm made one curve with the arms hanging (posed.py): carried down as it was hung, the cloth stood in a
    point at the shoulder with a dent under it. `w`: its weights."""
    x = sew.points(o)
    m = posed.carried(w)
    p = posed.there(m, x)
    fold = p - evened(o, p, 0.009)
    side, up = np.abs(x[:, 0]), game.normals(o)[:, 2]
    where = step(side, 0.115, 0.165) * (1 - step(side, 0.33, 0.41)) * step(x[:, 2], 1.20, 1.30) * step(up, -0.45, 0.10)
    q = p + (evened(o, p, 0.038) + fold - p) * where[:, None]
    print(f"SHOULDER {o.name}: {1000 * np.linalg.norm(q - p, axis=1).max():.0f} mm the most", flush=True)
    o.data.vertices.foreach_set("co", posed.back(m, q).astype(np.float32).ravel())
    o.data.update()


def slim(o, c, fig, much=0.45):
    """Sleeves a little closer to the arm: the air under them, hung on arms held out, is a balloon on arms that hang."""
    x = sew.points(o)
    tree = tree_of(fig)
    seg = {n: (np.array(h), np.array(t)) for n, h, t, _ in figure.bones()}
    k = much * c.sleeve * step(c.along, 0.02, 0.16) * (1 - step(c.cuff, -0.07, -0.01))
    slack = 0.8 * c.sleeve * step(-c.cuff, -0.10, 0.17) * step(c.cuff, -0.17, -0.10)                         # (nor a bag hanging over the cuff)
    for sd, s in (("L", 1), ("R", -1)):
        best, way = np.full(len(x), 9.0), np.zeros_like(x)
        for b in ("upper_arm." + sd, "forearm." + sd):
            a, e = seg[b]
            t = np.clip((x - a) @ (e - a) / ((e - a) @ (e - a)), 0, 1)[:, None]
            v = x - (a + (e - a) * t)
            d = np.linalg.norm(v, axis=1)
            way = np.where((d < best)[:, None], v, way)
            best = np.minimum(best, d)
        way /= np.maximum(best, 1e-6)[:, None]
        for i in np.nonzero((np.maximum(k, slack) > 0) & (x[:, 0] * s > 0))[0]:
            air = tree.ray_cast(Vector(x[i]), Vector(-way[i]), best[i])[3]
            x[i] -= way[i] * max(k[i], slack[i]) * max((air or 0) - 0.006, 0)
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()


def drawn_up(o, c, much):
    """A stiff wide cuff slid down over the hand drawn back up the forearm, all the cloth from the elbow a little: the thumb stood through it."""
    x = sew.points(o)
    seg = {n: (np.array(h), np.array(t)) for n, h, t, _ in figure.bones()}
    for sd, s in (("L", 1), ("R", -1)):
        elbow, wrist = seg["forearm." + sd]
        way, on = (wrist - elbow) / np.linalg.norm(wrist - elbow), c.sleeve & (x[:, 0] * s > 0)
        x[on] -= way * (much * step((x[on] - elbow) @ way, 0.02, np.linalg.norm(wrist - elbow)))[:, None]
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()


def taken_in(o, c, fig, hem, much=0.45):
    """A tucked shirt's fold over the belt laid closer to the body: on a broad build it stood off as a brim, for the sliders widen the air under it too."""
    x = sew.points(o)
    tree, out = tree_of(fig), x * (1, 1, 0) - (0, float(np.median(x[~c.sleeve, 1])), 0)
    way = out / np.maximum(np.linalg.norm(out, axis=1), 1e-6)[:, None]
    k = much * ~c.sleeve * (1 - step(x[:, 2], hem + 0.06, hem + 0.17))
    for i in np.nonzero(k > 0)[0]:
        air = tree.ray_cast(Vector(x[i]), Vector(-way[i]), 0.2)[3]
        x[i] -= way[i] * k[i] * max((air or 0) - 0.020, 0)                                                  # (2 cm: the trousers and their belt)
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()


def within(o, other, where, behind, gap=0.005):
    """A cloth kept inside the outline of `other`, as much as `where` (0–1 per point) says, and `behind` where that faces back (between the
    thighs it tore the cloth): every top hung over the jeans, and what is cut fuller than they are came out through its back."""
    x, tree = sew.points(o), tree_of(other)
    in_ = np.zeros_like(x)
    for i in np.nonzero(np.maximum(where, behind) > 0.01)[0]:
        q, n, _, d = tree.find_nearest(Vector(x[i]))
        out = float((Vector(x[i]) - q).dot(n)) + gap
        if out > 0 and d < 0.08:
            in_[i] = np.array(n) * out * max(where[i], behind[i] * step(n.y, 0.25, 0.60))
    print(f"WITHIN {o.name}: {1000 * np.linalg.norm(in_, axis=1).max():.1f} mm the most", flush=True)
    x -= evened(o, in_, 0.010)
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()
    sew.smooth(o, 3, where=where)


def body():
    """The figure the clothes hang on, its shoulders let down as theirs are."""
    s = figure.source()
    me = bpy.data.meshes.new("figure")
    me.from_pydata(s["x"].tolist(), [], [f for f in s["faces"] if s["part"][f[0]] in figure.SKIN + figure.LEGS])
    fig = bpy.data.objects.new("figure", me)
    bpy.context.scene.collection.objects.link(fig)
    slope(fig)
    return fig


def clear(o, fig, where, gap=0.005, rounds=3, open_=False):
    """Cloth that a shift pushed into the body comes out of it again, and lies `gap` off the skin (by point, or one for all); `where`: how much of it, by point.
    It goes straight out along its own even turn, by the body's height there: along the body's normals, which differ over every
    crease, the weave fans and pinches. `open_`: cloth whose folds face either way (a hood, a sleeve bagging over its cuff)."""
    tree = tree_of(fig)
    e = np.empty(len(o.data.edges) * 2, int)
    o.data.edges.foreach_get("vertices", e)
    e = np.concatenate([e.reshape(-1, 2), e.reshape(-1, 2)[:, ::-1]])
    x = sew.points(o)
    count = np.maximum(np.bincount(e[:, 0], minlength=len(x)), 1)
    about = lambda v: np.bincount(e[:, 0], v[e[:, 1]], len(x)) / count
    out, where = game.normals(o), np.asarray(where, float)
    for _ in range(40):
        out = out + np.stack([about(out[:, k]) for k in range(3)], 1)
        out /= np.maximum(np.linalg.norm(out, axis=1), 1e-9)[:, None]
    some = np.nonzero(where > 0)[0]
    if open_:
        for i in some:
            n = tree.find_nearest(Vector(x[i]))[1]
            along = n.dot(Vector(out[i]))
            out[i] = n[:] if abs(along) < 0.4 else out[i] * np.sign(along)
    far, gap = 0.04, np.broadcast_to(gap, len(x))
    for r in range(rounds):
        push = np.zeros(len(x))
        for i in some:
            d = 0.0
            while d < far + gap[i]:                                         # (first out of what it may have started in: a sleeve by the ribs)
                at, n, _, more = tree.ray_cast(Vector(x[i] + out[i] * (far - d)), Vector(-out[i]), far + gap[i] - d)
                if at is None:
                    break
                d += more
                if n.dot(Vector(out[i])) > 0:
                    push[i] = (gap[i] + far - d) * where[i]
                    break
                d += 1e-4
        left = (push > 1e-4).sum()
        if r < rounds - 1:                                               # (its neighbours come along: cloth spans, it does not dent)
            wide = push
            for _ in range(5):
                near = np.zeros(len(x))
                np.maximum.at(near, e[:, 0], wide[e[:, 1]])
                wide = np.maximum(wide, near * 0.9)
            for _ in range(8):
                wide = (wide + about(wide)) / 2
            push = np.maximum(push, wide)
        x += out * push[:, None]
    print(f"CLEAR {o.name}: {left} points still pushed in the last round")
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()


def raised(o, high):
    """Cloth sewn on top: every point `high` metres out along its even turn (a bellows pocket, a flap)."""
    n = game.normals(o)
    o.data.vertices.foreach_set("co", (sew.points(o) + n * np.asarray(high)[:, None]).astype(np.float32).ravel())
    o.data.update()


# --------------------------------------------------------------------------- cords, straps, stiff things

def seam_behind(o):
    """A closed band's seam taken from the middle of the throat, where it was begun, to the nape; a band open in front is left alone."""
    x = sew.points(o, "cut")
    e = np.array([k.vertices[:] for k in o.data.edges])
    if np.abs(x[e[:, 0], 0] - x[e[:, 1], 0]).max() < 0.5 * np.ptp(x[:, 0]):
        return
    length = np.ptp(x[:, 0]) + np.median(np.diff(np.unique(np.round(x[:, 0], 5))))
    x[:, 0] += np.where(x[:, 0] < 0, 0.5, -0.5) * length
    sew.keep(o, "cut", x)
    game.ring(o, 0, length)


def cord(paths, radius, name, sides=8):
    """Round cords along paths; "cut": (metres to its end, the angle, which one)."""
    vs, fs, cut = [], [], []
    for n, p in enumerate(paths):
        p = np.asarray(p)
        t = np.gradient(p, axis=0)
        t /= np.linalg.norm(t, axis=1, keepdims=True)
        side = np.cross(t, (0, 1, 0.2))
        side /= np.linalg.norm(side, axis=1, keepdims=True)
        up = np.cross(side, t)
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
        r = radius * np.ones(len(p))
        r[0] = r[-1] = radius * 0.35
        base = len(vs)
        for i in range(len(p)):
            for k in range(sides):
                a = 2 * np.pi * k / sides
                vs.append(p[i] + r[i] * (side[i] * np.cos(a) + up[i] * np.sin(a)))
                cut.append((run[-1] - run[i], a, n))
        for i in range(len(p) - 1):
            for k in range(sides):
                fs.append((base + i * sides + k, base + i * sides + (k + 1) % sides, base + (i + 1) * sides + (k + 1) % sides, base + (i + 1) * sides + k))
        fs.append(tuple(base + k for k in range(sides))[::-1])
        fs.append(tuple(base + (len(p) - 1) * sides + k for k in range(sides)))
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in vs], [], fs)
    me.polygons.foreach_set("use_smooth", [True] * len(fs))
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    sew.keep(o, "cut", np.array(cut))
    return o


def string_paths(top, hood, n):
    """Two cords out of the hood's front corners, hanging on the chest: one a hand lower than the other."""
    trees = [BVHTree.FromPolygons(sew.points(x).tolist(), [list(p.vertices) for p in x.data.polygons]) for x in (top, hood)]
    hc, hx = sew.points(hood, "cut"), sew.points(hood)
    out = []
    for s, drop in ((1, 0.205), (-1, 0.245)):
        i = np.argmin(np.abs(hc[:, 0] * s - 0.955) * 2 + np.abs(hc[:, 1] - 0.10))
        a = hx[i]
        t = np.linspace(0, 1, n)
        x = a[0] + s * 0.012 * t + 0.004 * np.sin(5 * t + s)
        z = a[2] - drop * t
        p = []
        for xx, zz in zip(x, z):
            hits = [h[1] for h in (tree.ray_cast((float(xx), -0.6, float(zz)), (0, 1, 0))[0] for tree in trees) if h]
            p.append((xx, min(hits) - 0.0045 if hits else a[1], zz))
        p = np.array(p)
        y = p[:, 1].copy()
        for _ in range(int(n * 1.2)):                                    # (a taut cord spans the cloth's hollows)
            y[1:-1] = np.minimum(y[1:-1], 0.5 * (y[2:] + y[:-2]))
        p[:, 1] = y
        p[0] = a + (0, 0.003, 0)                                          # (out of its eyelet)
        out.append(p)
    return out


TEE = 0.4704                             # metres round the T-shirt's neck: as many whole ribs (cloths.tshirt: 2.4 mm)


def tee(fig, over, turns, rows, name):
    """What shows of a T-shirt at the hoodie's neck: a ribbed crew neck round the root of his neck and a hand's breadth of cotton
    below it, in front as far down as what is worn `over` it is open and an inch more, its end laid against the inside of that: looking down his own collar he saw
    past a loose end and out through the back of the cloth. "cut": metres round it, metres down from its edge."""
    tree = BVHTree.FromPolygons([tuple(v) for v in sew.points(fig)], [tuple(p.vertices) for p in fig.data.polygons])
    o = Vector((0.0, 0.012, 1.440))
    cloth = tree_of(over)
    open_ = [z for z in np.arange(1.18, 1.52, 0.002) if any(cloth.ray_cast(Vector((s, -0.6, z)), Vector((0, 1, 0)), 0.6)[0] is None for s in (-0.006, 0.0, 0.006))]
    low = min(open_, default=1.48) - 0.026
    v, cut, inner, deep = [], [], [], 0.0
    for a in np.linspace(0, 2 * np.pi, turns, endpoint=False):
        line = []
        ways = [(o, Vector((np.sin(a) * np.cos(up), -np.cos(a) * np.cos(up), np.sin(up)))) for up in np.radians(np.linspace(80, -8, 180))]
        ways += [(Vector((o.x, o.y, z)), Vector((np.sin(a), -np.cos(a), 0))) for z in np.arange(1.428, low - 0.03, -0.0015)]      # (then level: from below they began inside him)
        for mid, d in ways:
            at, n, _, _ = tree.ray_cast(mid + d * 0.45, -d)
            if at is not None and (not line or at.z < line[-1][2] or d.z > 0):
                line.append((*at, *n))
        line = np.array(line)
        edge = 1.4960 + 0.030 * (0.5 - 0.5 * np.cos(a)) ** 0.8
        first = np.nonzero(line[:, 2] < edge)[0][0]
        if first and line[first - 1, 2] < edge + 0.006:                  # (or what is before it is the jaw over his throat)
            first -= 1
        line = line[first:]
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line[:, :3], axis=0), axis=1))])
        if a == 0:                                   # (the first column is the middle of his chest)
            deep = max(np.interp(low, line[::-1, 2], run[::-1]) - max(rows), 0.0)
        for r in rows:
            r = r + deep * max(np.cos(a), 0.0) ** 3 * max(r / max(rows), 0) ** 2
            q = np.array([np.interp(max(r, 0), run, line[:, k]) for k in range(6)])
            n = q[3:] / np.linalg.norm(q[3:])
            thick = 0.0006 if r < 0 else 0.0040 - 0.0016 * step(r, 0.0165, 0.0180) + 0.0024 * step(r, 0.020, 0.040)        # (off a collar bone)
            v.append(q[:3] + n * thick)
            cut.append(((a if a <= np.pi else a - 2 * np.pi) * TEE / (2 * np.pi), max(r, 0), 0))                 # (its seam at the nape)
            inner.append(float(r < 0))
        v.append(v[-1])                                                  # (its end: laid against the cloth below)
        cut.append((cut[-1][0], cut[-1][1] + 0.03, 0))
        inner.append(0.0)
    m = len(rows) + 1
    f = [(i * m + k, i * m + k + 1, ((i + 1) % turns) * m + k + 1, ((i + 1) % turns) * m + k) for i in range(turns) for k in range(m - 1)]
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in v], [], f)
    me.polygons.foreach_set("use_smooth", [True] * len(f))
    t = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(t)
    if game.normals(t)[len(rows) // 2][1] > 0:                           # (the first column is his throat's: it looks ahead)
        me.flip_normals()
    sew.keep(t, "cut", cut)
    sew.keep(t, "inner", inner)
    sew.keep(t, "crest", np.zeros(len(v)))
    game.ring(t, 0, TEE)
    sew.keep(t, "laid", np.tile(np.arange(m) == m - 1, turns).astype(float))
    piece(t, 3)
    x0 = sew.points(t).reshape(turns, m, 3)
    sew.smooth(t, 3)
    x = sew.points(t).reshape(turns, m, 3)
    even = step(np.array([*rows, max(rows)]), 0.03, 0.06)[:, None]       # (a loose edge smoothed creeps up)
    x += (x0 - x) * even
    a = np.linspace(0, 2 * np.pi, turns, endpoint=False)
    for i in range(turns):                                               # (where that lies close on him it lies closer)
        d = np.array((np.sin(a[i]), -np.cos(a[i]), 0.0))
        for k in range(1, m - 1):
            hit = cloth.ray_cast(Vector(x[i, k] - d * 0.03), Vector(d), 0.032)
            if hit[0] is not None:
                x[i, k] += d * (hit[3] - 0.032)
    far = np.full(turns, np.nan)
    for i in range(turns):
        hit = cloth.ray_cast(Vector(x[i, -2]), Vector((np.sin(a[i]), -np.cos(a[i]), 0)), 0.16)
        far[i] = np.nan if hit[0] is None else max(hit[3] - 0.001, 0)
    there = np.nonzero(np.isfinite(far))[0]
    if len(there) < turns // 2:
        raise SystemExit(f"{name}: its end finds no cloth round it ({len(there)} of {turns})")
    far = np.interp(np.arange(turns), there, far[there], period=turns)
    x[:, -1] = x[:, -2] + np.stack([np.sin(a) * far, -np.cos(a) * far, -np.full(turns, 0.004)], 1)
    print(f"TEE {name}: open down to {low + 0.026:.3f}, his chest covered to {x[0, -1, 2]:.3f}; its end {1000 * far.min():.0f}–{1000 * far.max():.0f} mm to the cloth, {turns - len(there)} of {turns} beside an opening", flush=True)
    t.data.vertices.foreach_set("co", x.reshape(-1, 3).astype(np.float32).ravel())
    t.data.update()
    return t


def solid(name, parts):
    """Boxes, rings and plates as one mesh: [(points, faces)]; "cut" is each part's own coordinates (points as given, third: its number)."""
    v, f, cut = [], [], []
    for k, (p, q, c) in enumerate(parts):
        f += [tuple(i + len(v) for i in t) for t in q]
        v += [tuple(x) for x in p]
        cut += [(a[0], a[1], k) for a in c]
    me = bpy.data.meshes.new(name)
    me.from_pydata(v, [], f)
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    sew.keep(o, "cut", np.array(cut, float))
    sew.keep(o, "crest", np.zeros(len(v)))
    return o


def frame(at, right, up, out, wide, tall, deep, hollow=0.0, r=0.003, n=3, back=False):
    """A rounded plate (or, `hollow` metres wide in its rim, a buckle's frame) lying on `at`: (points, faces, its own x and y). `back`: what
    hangs free has one (looking down his own chest he saw through the card)."""
    def ring(w, h, rr):
        a = [np.array((sx * (w - rr) + rr * np.cos(t), sy * (h - rr) + rr * np.sin(t))) for sx, sy, t0 in ((1, 1, 0), (-1, 1, np.pi / 2), (-1, -1, np.pi), (1, -1, 1.5 * np.pi))
             for t in np.linspace(t0, t0 + np.pi / 2, n)]
        return np.array(a)
    big, m = ring(wide / 2, tall / 2, r), 4 * n
    rows = [(big, 0.0), (big, deep * 0.75), (ring(wide / 2 - deep * 0.25, tall / 2 - deep * 0.25, max(r - deep * 0.25, 0.0004)), deep)]
    if hollow:
        small = ring(wide / 2 - hollow, tall / 2 - hollow, max(r - hollow, 0.0008))
        rows += [(small, deep), (small, 0.0)]
    p, c = [], []
    for q, d in rows:
        p += [at + right * x + up * y + out * d for x, y in q]
        c += [(x, y) for x, y in q]
    f = [(k * m + i, k * m + (i + 1) % m, (k + 1) * m + (i + 1) % m, (k + 1) * m + i) for k in range(len(rows) - 1) for i in range(m)]
    if not hollow:
        f += [tuple(range((len(rows) - 1) * m, len(rows) * m))]
        if back:
            f += [tuple(reversed(range(m)))]
    return p, f, c


def strap(name, paths, wide, thick):
    """Flat straps along paths, face up out of the cloth: "cut": (metres along, −1 … 1 across, which one); "inner": 1 on their backs."""
    v, f, cut = [], [], []
    for k, (p, out_) in enumerate(paths):
        p, out_ = np.asarray(p, float), np.asarray(out_, float)
        t = np.gradient(p, axis=0)
        t /= np.linalg.norm(t, axis=1, keepdims=True)
        side = np.cross(t, out_)
        side /= np.linalg.norm(side, axis=1, keepdims=True)
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
        base = len(v)
        for i in range(len(p)):
            for a, b in ((-1, 0), (-0.9, 1), (0.9, 1), (1, 0), (1, 0), (-1, 0)):                                       # (the last two: its back)
                v.append(p[i] + side[i] * a * wide / 2 + out_[i] * b * thick)
                cut.append((run[i], a, k))
        f += [(base + 6 * i + j, base + 6 * i + j + 1, base + 6 * i + j + 7, base + 6 * i + j + 6) for i in range(len(p) - 1) for j in (0, 1, 2, 4)]
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(x) for x in v], [], f)
    me.polygons.foreach_set("use_smooth", [True] * len(f))
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    n = np.array([q.normal[:] for q in me.polygons])[1::4]                # (its middles)
    outs = np.concatenate([np.asarray(o_)[:-1] for _, o_ in paths])
    if (n * outs).sum(1).mean() < 0:
        me.flip_normals()
    sew.keep(o, "inner", np.tile([0.0, 0, 0, 0, 1, 1], len(v) // 6))
    sew.keep(o, "cut", np.array(cut, float))
    sew.keep(o, "crest", np.zeros(len(v)))
    return o
