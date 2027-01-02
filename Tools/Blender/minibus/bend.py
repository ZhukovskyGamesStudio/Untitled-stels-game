"""van.form() for many points at once: the van laid out square given its real body's roundness."""
import bpy
import numpy as np

from van import HALF_W, ROOF_Z, SCREEN_BASE, SCREEN_TOP, WIN_TOP


def ease(a, b, v):
    t = np.clip((v - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def form(p, outside=True):
    """The points (N, 3) bent as van.form(p, outside) bends one (tested against it in build.py, inside.py)."""
    x, y, z = p[:, 0], p[:, 1], p[:, 2]
    a, sign = np.minimum(np.abs(x) / HALF_W, 1.06), np.where(x > 0, 1.0, -1.0)
    wall = ease(0.72, 0.93, a)
    lean = 0.078 * np.maximum((z - 1.08) / 1.12, 0.0) ** 1.7 + 0.030 * np.maximum((0.82 - z) / 0.42, 0.0) ** 2
    back = np.where(y < -0.8, 0.50 * np.maximum(z - WIN_TOP, 0.0) * (1 - ease(0.10, 0.55, y - SCREEN_TOP[0])), 0.0)
    ox, oy, oz = x - sign * lean * wall, y + back, z.copy()
    if not outside:
        return np.stack([ox, oy, oz], 1)
    u = np.clip((-1.93 - y) / 0.85, 0.0, 1.1)
    ox *= 1 - 0.085 * u ** 1.7
    oy += 0.15 * a ** 2.8 * u ** 2
    oz -= np.where((z > 0.60) & (u > 0), 0.075 * a ** 3.5 * ease(0.0, 0.45, u) * ease(0.60, 0.98, z), 0.0)
    (y0, z0), (y1, z1) = SCREEN_BASE, SCREEN_TOP
    q = y - (y0 + (z - z0) * (y1 - y0) / (z1 - z0))
    bow = np.where(q > 0, 1 - ease(0.0, 0.38, q), 1 - ease(0.0, 0.40, -q))
    oy -= np.where(y < -1.0, 0.075 * np.maximum(1 - (a / 0.97) ** 2, 0.0) * bow * ease(0.85, 1.12, z), 0.0)
    k = ease(WIN_TOP, ROOF_Z, z)
    oz += np.where(z > WIN_TOP, k * (0.035 * (1 - np.minimum(a, 1.0) ** 2) - 0.065 * np.maximum((-0.75 - y) / 0.67, 0.0) ** 2 - 0.03 * np.maximum((y - 2.9) / 0.75, 0.0) ** 2), 0.0)
    oy += 0.035 * (1 - np.minimum(a, 1.0) ** 2.5) * ease(3.50, 3.61, y)
    return np.stack([ox, oy, oz], 1)


def carried(p, middle, outside=True):
    """A stiff thing's points: moved as its middle goes, not bent."""
    c = np.array([middle[:]], float)
    return p + form(c, outside) - c


def meshes(objects, stiff=None, outside=True):
    """Every object as a mesh with its modifiers applied, bent (curves become meshes); `stiff`: object → its middle, for what is only carried along.
    Returns them in the same order."""
    dg, out = bpy.context.evaluated_depsgraph_get(), []
    new = [bpy.data.meshes.new_from_object(o.evaluated_get(dg)) for o in objects]
    for o, me in zip(objects, new):
        co = np.empty(len(me.vertices) * 3)
        me.vertices.foreach_get("co", co)
        co, middle = co.reshape(-1, 3), (stiff or {}).get(o)
        me.vertices.foreach_set("co", (form(co, outside) if middle is None else carried(co, middle, outside)).ravel())
        me.update()
        if o.type == "MESH":
            o.modifiers.clear()
            o.data = me
        else:
            made = bpy.data.objects.new(o.name, me)
            bpy.context.scene.collection.objects.link(made)
            bpy.data.objects.remove(o)
            o = made
        out.append(o)
    return out


def parts(ps, straight=(), outside=True):
    """The kit's parts: their dense shapes and their game meshes; the groups in `straight` are not bent, a part with a `stiff` middle
    is carried along."""
    ps = [p for p in ps if p.group not in straight]
    middles = [getattr(p, "stiff", None) for p in ps]
    for p, o, middle in zip(ps, meshes([p.hi for p in ps], {p.hi: c for p, c in zip(ps, middles) if c is not None}, outside), middles):
        p.hi = o
        if p.lo:
            low = np.array(p.lo[0], float)
            p.lo = (form(low, outside) if middle is None else carried(low, middle, outside), p.lo[1])
