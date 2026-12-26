"""The head and the hands everybody shares, as meshes: the figure's skin and eyes (humanlib/skin.py: their unwrapping, their
weights by human.py's rules), its two halves a little unlike each other, its hard creases softened, and what he never had: lashes.
Every slider of the character editor is a shape key on them (humanlib/shape.py).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/head.py -- <trial folder>
Writes <trial folder>/head.blend: `skin`, `eyes`, `lashes`."""
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import human  # noqa: E402
import patterns  # noqa: E402
import sew  # noqa: E402
from humanlib import anim, build, sdf, skin as figure_skin  # noqa: E402
from maths import around, step  # noqa: E402
from morphs import add_shapes  # noqa: E402
from strands import AREAS  # noqa: E402


def person(p):
    """What makes the sculpt somebody: how far each point of the head moves (metres)."""
    d = np.zeros_like(p)
    x, y, z = p.T
    front = step(-y, 0.0, 0.06)
    # the two halves of a real face differ: an eye lower, the nose a hair to one side, a mouth's corner
    d[:, 2] -= 0.0011 * around(p, (0.031, -0.085, 1.672), (0.020, 0.04, 0.018))
    d[:, 0] += 0.0013 * around(p, (0.0, -0.115, 1.640), (0.020, 0.04, 0.022)) * front
    d[:, 2] += 0.0004 * around(p, (-0.026, -0.09, 1.599), (0.014, 0.03, 0.012))
    d[:, 0] -= 0.0004 * around(p, (0.0, -0.09, 1.560), (0.05, 0.05, 0.03)) * front
    # tired flesh: a little weight under the eyes and by the mouth, a hollow in the cheek
    side = np.abs(x)
    s = np.sign(x)
    q = np.stack([side, y, z], 1)
    d[:, 1] -= 0.0011 * around(q, (0.029, -0.095, 1.6500), (0.014, 0.03, 0.0055))
    d[:, 1] += 0.0012 * around(q, (0.034, -0.095, 1.6430), (0.016, 0.03, 0.0050))
    d[:, 0] -= s * 0.0022 * around(q, (0.052, -0.060, 1.615), (0.03, 0.03, 0.016))
    # a mouth at rest instead of a sulk: its corners up, the lower lip in; the brows' inner ends down
    d[:, 2] += 0.0026 * around(q, (0.024, -0.085, 1.5985), (0.009, 0.03, 0.008))
    d[:, 1] += 0.0016 * around(q, (0.0, -0.105, 1.5920), (0.018, 0.03, 0.006))
    d[:, 2] -= 0.0022 * around(q, (0.014, -0.095, 1.6830), (0.012, 0.03, 0.007))
    d[:, 1] += 0.0010 * around(q, (0.045, -0.080, 1.615), (0.014, 0.03, 0.014))
    # heavy lids
    d[:, 2] -= 0.0016 * around(q, (0.0305, -0.090, 1.6728), (0.016, 0.03, 0.0038))
    return d


def soften(skin):
    """The line between jaw and throat, and a fold's hard end by the mouth, evened into soft turns of the flesh; the Adam's apple rounded."""
    x = sew.points(skin)
    q = np.stack([np.abs(x[:, 0]), x[:, 1], x[:, 2]], 1)
    where = np.clip(patterns.under_jaw(x) + 0.8 * around(q, (0.0365, -0.086, 1.6020), (0.009, 0.02, 0.011)) + 0.25 * around(q, (0, -0.055, 1.528), (0.018, 0.02, 0.013)), 0, 1) * (x[:, 2] > 1.50)
    e = np.empty(len(skin.data.edges) * 2, np.int64)
    skin.data.edges.foreach_get("vertices", e)
    e = np.concatenate([e.reshape(-1, 2), e.reshape(-1, 2)[:, ::-1]])
    seams = np.unique(x.round(6), axis=0, return_inverse=True)[1]           # (split at the atlas' seams: moved as one)
    e = seams[e.ravel()].reshape(-1, 2)
    n = seams.max() + 1
    count = np.maximum(np.bincount(e[:, 0], minlength=n), 1)[:, None]
    y = np.zeros((n, 3))
    y[seams] = x
    w = np.zeros(n)
    w[seams] = where
    for _ in range(24):
        mean = np.stack([np.bincount(e[:, 0], y[e[:, 1], k], n) for k in range(3)], 1) / count
        y += (mean - y) * 0.5 * w[:, None]
    skin.data.vertices.foreach_set("co", y[seams].astype(np.float32).ravel())
    skin.data.update()


def lashes(eyes, skin):
    """The upper and lower lashes as strips of the hair's atlas, rooted along the lids' edge: where, seen from the front, the
    skin begins to stand before the eyeball."""
    out_v, out_f, out_uv = [], [], []
    e = sew.points(eyes)
    lid = BVHTree.FromPolygons([tuple(v) for v in sew.points(skin)], [tuple(p.vertices) for p in skin.data.polygons])
    ball_ = BVHTree.FromPolygons([tuple(v) for v in e], [tuple(p.vertices) for p in eyes.data.polygons])
    for sd in (1, -1):
        ball = e[e[:, 0] * sd > 0]
        c = (ball.max(0) + ball.min(0)) / 2

        def edge(a):
            for r in np.arange(0.0010, 0.020, 0.00025):
                at = Vector((c[0] + sd * r * np.cos(a), -0.2, c[2] - 0.0008 + r * np.sin(a)))
                h, o = lid.ray_cast(at, Vector((0, 1, 0))), ball_.ray_cast(at, Vector((0, 1, 0)))
                if h[0] is not None and (o[0] is None or h[0].y < o[0].y - 0.0002):
                    return np.array(h[0])
        for upper, a0, a1, length, up in ((True, 0.12, 2.75, 0.0085, 0.75), (False, -0.25, -2.45, 0.0042, -0.45)):
            pts = np.array([q for q in (edge(a) for a in np.linspace(a0, a1, 13)) if q is not None])
            pts[1:-1] = (pts[:-2] + 2 * pts[1:-1] + pts[2:]) / 4
            n = len(pts)
            t = np.linspace(0, 1, n)
            ahead = np.array((0, -1.0, 0))
            for i, p in enumerate(pts):
                fan = np.array(((t[i] - 0.45) * -0.9 * sd, 0, 0))
                way = ahead * 0.8 + np.array((0, 0, up * 0.35)) + fan
                way /= np.linalg.norm(way)
                own = length * (0.55 + 0.45 * np.sin(np.pi * np.clip(1 - t[i], 0.12, 0.88)))
                base = p + np.array((0, -0.0004, 0))
                mid = base + way * own * 0.55
                end = mid + (way * 0.55 + np.array((0, 0, up))) * own * 0.42
                j = len(out_v)
                out_v += [base, mid, end]
                u0, v0, u1, v1 = AREAS["upper" if upper else "lower"]
                out_uv += [(u0 + (u1 - u0) * t[i], v0 + (v1 - v0) * k) for k in (0.0, 0.55, 1.0)]
                if i:
                    for q in (0, 1):
                        out_f.append((j - 3 + q, j + q, j + q + 1, j - 2 + q))
    me = bpy.data.meshes.new("lashes")
    me.from_pydata([tuple(v) for v in out_v], [], out_f)
    uv = me.uv_layers.new(name="UVMap")
    for l in me.loops:
        uv.data[l.index].uv = out_uv[l.vertex_index]
    o = bpy.data.objects.new("lashes", me)
    bpy.context.scene.collection.objects.link(o)
    o.vertex_groups.new(name="head").add(list(range(len(out_v))), 1.0, "REPLACE")
    return o


def bones():
    """{bone: (head, tail)} of the figure's skeleton."""
    anim.use_figure(True)
    return {n: (np.array(a), np.array(b)) for n, (a, b) in anim.bone_segments().items()}


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    objs[0].name = objs[0].data.name = name
    objs[0].data.uv_layers.active.name = "UVMap"
    return objs[0]


def main():
    folder = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    human.FIGURE = human.BUILDS["base"]
    seg = bones()
    pieces = figure_skin.pieces()
    for p in pieces:
        for b in seg:
            p.lo.vertex_groups.new(name=b)
        build.assign(p.lo, human.part_weights(p, sew.points(p.lo), seg))
    human.sink_skin(pieces)
    centre = {p.lo.name: p.centre for p in pieces if hasattr(p, "centre")}
    for p in pieces:
        x = sew.points(p.lo)
        if p.lo.name in centre:                                            # (a ball stays round: moved whole, as the lids over it)
            move = person(centre[p.lo.name][None]) * (0, 0, 0.8)
            centre[p.lo.name] = centre[p.lo.name] + move[0]
            sdf.set_points(p.lo, x + move)
        else:
            sdf.set_points(p.lo, x + person(x) * (x[:, 2] > 1.45)[:, None])
    skin = join([p.lo for p in pieces if p.part == "AccentHead"], "skin")
    soften(skin)
    balls = [p.lo for p in pieces if p.part == "Sclera"]
    for o in balls:
        add_shapes(o, about=np.tile(centre[o.name], (len(o.data.vertices), 1)))
    eyes = join(balls, "eyes")
    lash = lashes(eyes, skin)
    add_shapes(lash, about=np.repeat(sew.points(lash)[::3], 3, axis=0))                # (a lash goes with its root)
    add_shapes(skin)
    for o in (skin, eyes, lash):
        o.data.calc_loop_triangles()
        print("HEAD", o.name, len(o.data.loop_triangles), "triangles,", len(o.data.shape_keys.key_blocks) - 1, "shapes", sew.points(o).min(0).round(3), sew.points(o).max(0).round(3))
    for o in list(bpy.data.objects):
        if o not in (skin, eyes, lash):
            bpy.data.objects.remove(o)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(folder, "head.blend"))


main()
