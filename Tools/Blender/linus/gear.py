"""How Linus's things are made: bags cut from panels, filled and left to sag (Blender's cloth), webbing, buckles, patches, his kerchief and the
blanket with its girths (`harness`). A strap under tension takes the shortest way round, so its line is the convex outline of what it goes
round (`hoop`); where it lies the fur is pressed flat."""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

from body import unit

FLAT = 0.78                                                            # how flat hair lies beside what he wears and in under its edge (press(p); 1 is right under it: only the wool grows, fur.grown)


def panels(name, at, half, step=0.0065, round_=0.02, bow=0.0):
    """A sewn box: every face a grid of cloth, its corners a little round."""
    bm = bmesh.new()
    n = [max(int(round(2 * h / step)), 4) for h in half]
    seen = {}
    def vert(p):
        k = tuple(np.round(p, 5))
        if k not in seen:
            q = np.array(p, float)
            core = np.clip(q, -np.array(half) + round_, np.array(half) - round_)
            d = q - core
            ln = np.linalg.norm(d)
            q = core + d / ln * round_ if ln > 1e-9 and (np.abs(d) > 1e-9).sum() > 1 else q
            seen[k] = bm.verts.new(Vector(q + np.array(at)))
        return seen[k]
    for axis in range(3):
        u, v = (axis + 1) % 3, (axis + 2) % 3
        for sign in (-1, 1):
            for i in range(n[u]):
                for j in range(n[v]):
                    q = []
                    for a, b in ((0, 0), (1, 0), (1, 1), (0, 1)):
                        p = [0.0] * 3
                        p[axis], p[u], p[v] = sign * half[axis], -half[u] + 2 * half[u] * (i + a) / n[u], -half[v] + 2 * half[v] * (j + b) / n[v]
                        q.append(vert(p))
                    try:
                        bm.faces.new(q if sign > 0 else q[::-1])
                    except ValueError:
                        pass
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def hung(o, frames=34, pressure=3.0, shrink=-0.05, pin=None, stiff=18.0, bend=0.6, mass=0.3, weight=0.08):
    """The cloth simulated and its shape kept. `shrink` below 0: more cloth than the box needs, so it creases; `pin(p)`: what is sewn fast."""
    if pin is not None:
        g = o.vertex_groups.new(name="pin")
        for v in o.data.vertices:
            w = float(pin(o.matrix_world @ v.co))
            if w > 0:
                g.add([v.index], w, "REPLACE")
    m = o.modifiers.new("cloth", "CLOTH")
    s = m.settings
    s.quality, s.mass, s.air_damping = 8, mass, 3.0
    s.tension_stiffness = s.compression_stiffness = stiff
    s.shear_stiffness, s.bending_stiffness = 6.0, bend
    s.use_pressure, s.uniform_pressure_force = pressure != 0, pressure
    s.shrink_min = shrink
    s.effector_weights.gravity = weight                                  # (Blender weighs every point of the cloth: at its full weight a fine net falls flat)
    if pin is not None:
        s.vertex_group_mass = "pin"
    m.collision_settings.use_collision = True
    m.collision_settings.distance_min = 0.003
    m.collision_settings.use_self_collision = False
    sc = bpy.context.scene
    m.point_cache.frame_start, m.point_cache.frame_end = 1, frames
    for f in range(1, frames + 1):
        sc.frame_set(f)
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    o.modifiers.clear()
    o.data = me
    sc.frame_set(1)
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    return o


def solid(o, thick=0.006):
    m = o.modifiers.new("hit", "COLLISION")
    o.collision.thickness_outer = thick
    o.collision.cloth_friction = 20
    return m


def tree_of(objs):
    V, F, k = [], [], 0
    for o in objs:
        V += [o.matrix_world @ v.co for v in o.data.vertices]
        F += [[i + k for i in p.vertices] for p in o.data.polygons]
        k = len(V)
    return np.array(V), F


def hull2(P):
    P = P[np.lexsort((P[:, 1], P[:, 0]))]
    def half(Q):
        h = []
        for q in Q:
            while len(h) > 1 and (h[-1][0] - h[-2][0]) * (q[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (q[0] - h[-2][0]) <= 0:
                h.pop()
            h.append(q)
        return h
    return np.array(half(P)[:-1] + half(P[::-1])[:-1])


def hoop(V, at, normal, up, near=0.012, off=0.004, step=0.006, where=None):
    """A closed strap in the plane through `at`: (points, normals), round the points V within `near` of it."""
    n = unit(np.asarray(normal, float))
    x = unit(np.cross(np.asarray(up, float), n))
    y = np.cross(n, x)
    d = V - np.asarray(at, float)
    ok = np.abs(d @ n) < near
    if where is not None:
        ok &= where(V)
    P = hull2(np.stack([d[ok] @ x, d[ok] @ y], 1))
    Q = np.concatenate([P, P[:1]])
    s = np.concatenate([[0], np.linalg.norm(np.diff(Q, axis=0), axis=1).cumsum()])
    m = int(s[-1] / step)
    t = np.linspace(0, s[-1], m, endpoint=False)
    C = np.stack([np.interp(t, s, Q[:, k]) for k in (0, 1)], 1)
    for _ in range(6):
        C = 0.5 * C + 0.25 * (np.roll(C, 1, 0) + np.roll(C, -1, 0))
    T = unit(np.roll(C, -1, 0) - np.roll(C, 1, 0))
    N = np.stack([T[:, 1], -T[:, 0]], 1)
    N *= np.sign((N * (C - C.mean(0))).sum(1).mean())
    C = C + N * off
    return np.asarray(at) + C[:, :1] * x + C[:, 1:] * y, N[:, :1] * x + N[:, 1:] * y


def band(name, C, N, wide=0.025, thick=0.0022, closed=True):
    """Webbing along a line: a flat strap with rounded edges, its picture running along it (u across, v metres along)."""
    n = len(C)
    T = unit(np.roll(C, -1, 0) - np.roll(C, 1, 0)) if closed else unit(np.gradient(C, axis=0))
    S = unit(np.cross(N, T))
    ring = [(-.5, 0), (-.5, .7), (-.46, 1), (.46, 1), (.5, .7), (.5, 0)]
    V = np.concatenate([C + S * wide * a + N * thick * b for a, b in ring])
    s = np.concatenate([[0], np.linalg.norm(np.diff(C, axis=0), axis=1).cumsum()])
    F, U = [], []
    m = len(ring)
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        s1 = s[j] if j else s[-1] + np.linalg.norm(C[0] - C[-1])
        for a in range(m):
            b = (a + 1) % m
            F.append((a * n + i, b * n + i, b * n + j, a * n + j))
            U += [(ring[a][0] + .5, s[i]), (ring[b][0] + .5, s[i]), (ring[b][0] + .5, s1), (ring[a][0] + .5, s1)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(V.tolist(), [], F)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(U).ravel())
    me.polygons.foreach_set("use_smooth", [True] * len(F))
    if np.array(me.polygons[2].normal) @ N[0] < 0:                      # (its broad side looks out)
        me.flip_normals()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def buckle(name, at, along, out, wide=0.025):
    """A roller buckle: a bent wire frame, its bar, the prong, on the strap at `at`."""
    a, n = unit(np.asarray(along, float)), unit(np.asarray(out, float))
    n = unit(n - a * (a @ n))
    s = np.cross(n, a)
    w, h, r = wide / 2 + 0.0035, 0.0125, 0.0019
    parts = []
    def rod(pts, r, cyc=False):
        c = bpy.data.curves.new(name, "CURVE")
        c.dimensions, c.bevel_depth, c.bevel_resolution = "3D", r, 3
        sp = c.splines.new("POLY")
        sp.points.add(len(pts) - 1)
        for q, p in zip(sp.points, pts):
            q.co = (*p, 1)
        sp.use_cyclic_u = cyc
        o = bpy.data.objects.new(name, c)
        bpy.context.collection.objects.link(o)
        parts.append(o)
    base = np.asarray(at, float) + n * 0.0045
    corner = [(math.cos(t), math.sin(t)) for t in np.linspace(0, math.pi / 2, 5)]
    ring = []
    for sx, sy, turn in ((1, 1, False), (-1, 1, True), (-1, -1, False), (1, -1, True)):
        q = [(sx * (w - .004 + .004 * c), sy * (h - .004 + .004 * d)) for c, d in corner]
        ring += q[::-1] if turn else q
    rod([base + s * x + a * y for x, y in ring], r, True)
    rod([base - s * w, base + s * w], r * 0.9)
    rod([base + n * 0.0012, base + a * h + n * 0.0026], r * 0.62)
    return parts


def stuffed(at, half, seed, lumps=0.006, round_=0.045):
    """What is in it: a bundle of things pushing the canvas out here and there (only what the cloth lies on, never seen)."""
    rng = np.random.default_rng(seed)
    o = panels("fill", at, half, step=0.012, round_=min(round_, min(half) * 0.95))
    P = np.array([v.co[:] for v in o.data.vertices])
    d = P - at
    out = unit(d / np.array(half))
    k = rng.normal(0, 1, (9, 3)) * 22
    ph = rng.uniform(0, 6.3, 9)
    P = P + out * (np.sin(P @ k.T + ph).mean(1) * lumps * 2.2)[:, None]
    for v, p in zip(o.data.vertices, P):
        v.co = p
    solid(o, 0.003)
    return o


def sheet(name, at, half, step=0.0075):
    nx, ny = (int(round(2 * h / step)) for h in half)
    X, Y = np.meshgrid(np.linspace(-half[0], half[0], nx + 1), np.linspace(-half[1], half[1], ny + 1), indexing="ij")
    r = 0.03                                                           # (its corners cut round)
    cx, cy = np.clip(np.abs(X) - half[0] + r, 0, r), np.clip(np.abs(Y) - half[1] + r, 0, r)
    f = np.where((cx > 0) & (cy > 0), np.maximum(cx, cy) / np.maximum(np.hypot(cx, cy), 1e-9), 1)
    X, Y = np.sign(X) * (np.minimum(np.abs(X), half[0] - r) + cx * f), np.sign(Y) * (np.minimum(np.abs(Y), half[1] - r) + cy * f)
    V = np.stack([X, Y, 0 * X], -1).reshape(-1, 3) + at
    i = (np.arange(nx)[:, None] * (ny + 1) + np.arange(ny)[None]).ravel()
    me = bpy.data.meshes.new(name)
    me.from_pydata(V.tolist(), [], np.stack([i, i + ny + 1, i + ny + 2, i + 1], 1).tolist())
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def mesh_of(name, V, F, smooth=True):
    me = bpy.data.meshes.new(name)
    me.from_pydata(np.asarray(V).reshape(-1, 3).tolist(), [], np.asarray(F).tolist())
    me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons))
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def grid(nu, nv, wrap=False):
    i = (np.arange(nu if wrap else nu - 1)[:, None] * nv + np.arange(nv - 1)[None]).ravel()
    return np.stack([i, (i + nv) % (nu * nv), (i + nv + 1) % (nu * nv), i + 1], 1)


def bedroll(at, r=0.044, half=0.146, turns=4.6):
    """A blanket rolled up: one sheet wound round itself, its end lying loose on top."""
    a = np.linspace(0, turns * 2 * math.pi, 150)
    x = np.linspace(-half, half, 40)
    R = 0.008 + (r - 0.008) * a / a[-1]
    wob = lambda k: 0.0016 * np.sin(x[None] * 55 + a[:, None] * 0.9 + k)
    Y, Z = (R[:, None] + wob(0)) * np.cos(a)[:, None], (R[:, None] + wob(2)) * np.sin(a)[:, None] * 0.94
    X = x[None] + 0.004 * np.sin(a * 0.7)[:, None] * np.sign(x)[None]
    o = mesh_of("Roll", np.stack([X + at[0], Y + at[1], Z + at[2]], -1), grid(len(a), len(x)))
    m = o.modifiers.new("thick", "SOLIDIFY")
    m.thickness, m.offset = 0.0075, 0
    return o


def turned(name, profile, at, axis=(0, 0, 1), up=(0, 1, 0), seg=48):
    """A thing turned on a wheel: (radius, height) pairs round `axis`."""
    w = unit(np.asarray(axis, float))
    u = unit(np.cross(np.asarray(up, float), w))
    v = np.cross(w, u)
    t = np.linspace(0, 2 * math.pi, seg, endpoint=False)
    P = np.array([[np.asarray(at) + r * (u * math.cos(a) + v * math.sin(a)) + h * w for r, h in profile] for a in t])
    return mesh_of(name, P, grid(seg, len(profile), True))




def wire(name, pts, r, cyclic=False):
    c = bpy.data.curves.new(name, "CURVE")
    c.dimensions, c.bevel_depth, c.bevel_resolution = "3D", r, 3
    sp = c.splines.new("POLY")
    sp.points.add(len(pts) - 1)
    for q, p in zip(sp.points, pts):
        q.co = (*p, 1)
    sp.use_cyclic_u = cyclic
    o = bpy.data.objects.new(name, c)
    bpy.context.collection.objects.link(o)
    return o


def onto(things, at, out, turn=0.0, far=0.08):
    """lay(a, b, off): the place `a` metres across and `b` up from `at`, seen against `out`, on the surface of `things`, `off` metres over it."""
    t = BVHTree.FromPolygons(*[x if i else [tuple(v) for v in x] for i, x in enumerate(tree_of(things))])
    n = unit(np.asarray(out, float))
    x = unit(np.cross((0, 0, 1.0) if abs(n[2]) < 0.9 else (0, 1.0, 0), n))
    y = np.cross(n, x)
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    last = [0.0]
    def lay(a, b, off):
        p = np.asarray(at) + x * (a * c - b * s) + y * (a * s + b * c)
        h = t.ray_cast(Vector(p + n * far), Vector(-n), far * 2)
        if h[0] is None:                                                 # (beside the thing: as deep as it was a step before)
            return p + n * (last[0] + off)
        q, m = np.array(h[0]), np.array(h[1])
        last[0] = (q - p) @ n
        return q + m * np.sign(m @ n) * off
    return lay


def patch(bag, at, out, size, turn=0.0, name="Patch"):
    """A piece of other cloth sewn over a hole, by hand: its edge a little wavy, the stitches uneven: (the piece, the stitches)."""
    n = unit(np.asarray(out, float))
    lay = onto([bag], at, out, turn)
    k = 22
    u = np.linspace(-1, 1, k)
    w = lambda v, f: 1 + 0.045 * math.sin(v * f + 1)
    P = [lay(a * size[0] / 2 * w(b, 4.1), b * size[1] / 2 * w(a, 3.3), 0.0016) for a in u for b in u]
    o = mesh_of(name, P, grid(k, k))
    m = o.modifiers.new("thick", "SOLIDIFY")
    m.thickness, m.offset = 0.0012, 1
    rng, pieces = np.random.default_rng(4), []
    for sd in range(4):
        for v in np.linspace(-0.88, 0.88, 9):
            v += rng.normal(0, 0.025)
            j = rng.normal(0, 0.15)
            a0, a1 = [(r, v + j * (r - 0.95)) if sd < 2 else (v + j * (r - 0.95), r) for r in (0.84, 1.10)]
            f = -1 if sd % 2 else 1
            a0, a1 = [(q[0] * f, q[1]) if sd < 2 else (q[0], q[1] * f) for q in (a0, a1)]
            A, B = (lay(q[0] * size[0] / 2, q[1] * size[1] / 2, 0.0022) for q in (a0, a1))
            pieces.append(wire("Stitch", [A, (A + B) / 2 + n * 0.0012, B], 0.0007))
    return o, pieces


def bottle_cap(at, out, up):
    """A crown cap: a shallow dome, its skirt pressed into 21 teeth."""
    w = unit(np.asarray(out, float))
    u = unit(np.cross(np.asarray(up, float), w))
    v = np.cross(w, u)
    t = np.linspace(0, 2 * math.pi, 126, endpoint=False)
    teeth = np.cos(21 * t)
    P = np.array([[at + (r + k * teeth[i]) * (u * math.cos(a) + v * math.sin(a)) + h * w for r, h, k in
                   ((0, 0.0052, 0), (0.006, 0.0051, 0), (0.0108, 0.0046, 0), (0.0128, 0.0036, 0), (0.0138, 0.0020, 0.0004), (0.0152, -0.0004, 0.0009), (0.0146, -0.0005, 0.0009), (0.0128, 0.0022, 0), (0, 0.0040, 0))] for i, a in enumerate(t)])
    return mesh_of("Treasure", P, grid(126, 9, True))


def knot(C, N, S, mid, ahead, grad, f):
    """Where the kerchief is tied, slid round to his right: a lump of folds and two ends hanging from it."""
    side = unit(np.array((-1.0, 0, 0)) + 0.42 * ahead)
    i = int(np.argmax(unit(C - mid) @ side))
    at, n = C[i] + N[i] * 0.006, N[i]
    t, h = np.linspace(0, 2 * math.pi, 44, endpoint=False), np.linspace(0, math.pi, 22)
    T = unit(np.cross(S[i], n))
    r = 1 + 0.16 * np.sin(3 * t[:, None] + 3 * h[None]) + 0.07 * np.sin(5 * t[:, None] - 4 * h[None])
    lump = [at + r[..., None] * (n * 0.0105 * (np.cos(t)[:, None] * np.sin(h))[..., None] + T * 0.0125 * (np.sin(t)[:, None] * np.sin(h))[..., None] + S[i] * 0.0155 * np.cos(h)[None, :, None])]
    def printed(o, uv):
        L = np.array([l.vertex_index for l in o.data.loops])
        o.data.uv_layers.new(name="UVMap").data.foreach_set("uv", np.asarray(uv, float).reshape(-1, 2)[L].ravel())
        return o
    out = [printed(mesh_of("Kerchief_knot", lump[0], grid(44, 22, True)), np.stack(np.broadcast_arrays(t[:, None] * 0.012, h[None] * 0.0145), -1))]
    for k, (lean, long_) in enumerate(((0.35, 0.062), (-0.45, 0.050))):
        u, v = np.linspace(-1, 1, 15), np.linspace(0, 1, 26)
        p, rows = at + n * 0.004 + T * 0.004 * np.sign(lean), []
        d = unit(T * lean + np.array((0, 0, -0.5)) + n * 0.5)
        for b in v:
            g = grad(p[None])[0]
            d = unit(d * 0.86 + 0.14 * unit(np.array((0, 0, -1.0)) + 0.35 * lean * T))
            p = p + d * long_ / 25
            p = p + g * max(0.016 + 0.003 * k - f(p[None])[0], -0.0012)
            x = unit(np.cross(d, g))
            wide = (0.006 + 0.016 * math.sin(min(b * 1.5, 1) * math.pi / 2)) * (1 if b < 0.72 else 1)
            rows.append(p + x * (u * wide)[:, None] + g * (0.0035 * np.cos(u * 4.2 + k * 2 + b * 2))[:, None] + d * (0.016 * (u * (1 - 2 * k)) * max(b - 0.5, 0))[:, None])
        o = printed(mesh_of(f"Kerchief_end{k}", np.stack(rows, 1), grid(len(u), len(v))), np.stack(np.broadcast_arrays(u[:, None] * 0.022, v[None] * long_ + 0.005), -1))
        m = o.modifiers.new("thick", "SOLIDIFY")
        m.thickness, m.offset = 0.0016, 0
        out.append(o)
    return out


def kerchief(s, f):
    """A neckerchief: a square of cotton folded to a triangle, rolled round the neck, its corner hanging on the breast. Made on him as he stands or
    sits: (the roll, the cloth, the knot; his treasure on its ring; press(p))."""
    from humanlib import sdf
    form = sdf.mesh("breast", f, s.lo, s.hi, 0.010)
    Vs, _ = tree_of([form])
    a, b = s.from_trunk((0, -0.165, 0.312)), s.from_head((0, 0.030, -0.030))
    axis = unit(b - a)
    mid = a + (b - a) * 0.34
    ahead = unit(s.way((0, -1, 0)) * 0.3 + s.from_trunk((0, -1, 0)) - s.from_trunk((0, 0, 0)))
    near = np.linalg.norm(Vs - mid, axis=1) < 0.16
    C, N = hoop(Vs[near], mid, axis, ahead, near=0.010, off=0.009, step=0.0035)
    # the roll: cloth wound on itself, its folds running round it at a slant, thicker in front
    n = len(C)
    t = np.linspace(0, 2 * math.pi, 40, endpoint=False)
    T = unit(np.roll(C, -1, 0) - np.roll(C, 1, 0))
    S = np.cross(N, T)
    run = np.arange(n) * 2 * math.pi / n
    front = 0.5 + 0.5 * unit(C - C.mean(0)) @ ahead
    w = t[None] - 3 * run[:, None]
    lob = 1 + 0.17 * np.cos(2 * w + 0.7 * np.sin(run * 4)[:, None]) + 0.10 * np.cos(5 * w + run[:, None] * 2 + 1) + 0.05 * np.cos(9 * w - run[:, None] * 5)
    big = (0.72 + 0.45 * front)[:, None] * lob
    P = C[:, None] + N[:, None] * (0.0075 * np.cos(t)[None] * big)[..., None] + S[:, None] * (0.0135 * np.sin(t)[None] * big)[..., None]
    i = (np.arange(n)[:, None] * 40 + np.arange(40)[None]).ravel()
    i2, k2 = (np.arange(n)[:, None] * 40 + (np.arange(40)[None] + 1) % 40).ravel(), 40 * n
    roll = mesh_of("Kerchief_roll", P, np.stack([i, (i + 40) % k2, (i2 + 40) % k2, i2], 1))
    uv = roll.data.uv_layers.new(name="UVMap")
    L = np.array([l.vertex_index for l in roll.data.loops])
    uv.data.foreach_set("uv", np.stack([(L // 40) * 0.0035, (L % 40) * 0.0021], 1).ravel())
    ahead = unit(ahead - axis * (ahead @ axis))
    # the corner: cut flat with more cloth than the breast needs, hung from under the roll and left to fall
    ang = np.arctan2((C - mid) @ np.cross(axis, ahead), (C - mid) @ ahead)
    o = np.argsort(ang)
    U, V = np.linspace(-1, 1, 75), np.linspace(0, 1, 38)
    top = np.stack([np.interp(U * 1.45, ang[o], C[o, k]) for k in range(3)], 1)
    e = 0.0015
    grad = lambda q: unit(np.stack([f(q + d) - f(q - d) for d in np.eye(3) * e], -1))
    long_ = 0.126 * (1 - np.abs(U) ** 1.25) + 0.014
    rows, p = [top], top.copy()
    for k in range(1, len(V)):
        m = grad(p)
        d = np.repeat(np.array((0, 0, -1.0))[None], len(p), 0) - 0.45 * np.stack([top[:, 0], 0 * U, 0 * U], 1) / 0.06 * (1 - V[k]) ** 0.5
        d = unit(d - m * (d * m).sum(1, keepdims=True))
        p = p + d * (long_ / (len(V) - 1))[:, None]
        p = p + grad(p) * ((0.019 + 0.004 * np.sin(U * 11 + 0.6) * V[k]) - f(p))[:, None] * 0.6
        rows.append(p)
    W = np.stack(rows, 1)
    cloth = mesh_of("Kerchief", W, grid(len(U), len(V)))
    uv = cloth.data.uv_layers.new(name="UVMap")
    L = np.array([l.vertex_index for l in cloth.data.loops])
    flat = np.stack([(U[:, None] * 0.16 * (1 - 0.0 * V[None])), V[None] * long_[:, None]], -1).reshape(-1, 2)
    uv.data.foreach_set("uv", flat[L].ravel())
    hem = cloth.data.attributes.new("hem", "FLOAT", "POINT")
    hem.data.foreach_set("value", ((1 - V)[None] * long_[:, None] * 0.75).ravel())
    solid(form, 0.0085)
    fixed = {tuple(np.round(q, 5)) for q in W[:, :2].reshape(-1, 3)}
    hung(cloth, frames=46, pressure=0.0, shrink=-0.055, pin=lambda q: 1.0 if tuple(np.round(q[:], 5)) in fixed else 0.0, stiff=14, bend=0.12, weight=0.55)
    bpy.data.objects.remove(form)
    W = np.array([v.co[:] for v in cloth.data.vertices]).reshape(len(U), len(V), 3)
    m = cloth.modifiers.new("even", "SMOOTH")
    m.factor, m.iterations = 0.5, 2
    m = cloth.modifiers.new("thick", "SOLIDIFY")
    m.thickness, m.offset = 0.0016, 0
    Q = np.concatenate([C, W[::2, ::2].reshape(-1, 3)])

    near = KDTree(len(Q))
    for i, q in enumerate(Q):
        near.insert(q, i)
    near.balance()

    def press(p):
        far = np.array([near.find(q)[2] for q in p])
        return np.where(far < 0.0115, 1, np.minimum(np.clip(1 - (far - 0.019) / 0.010, 0, 1), FLAT))
    # his treasure: a bottle cap he found, on a ring through the roll's lower edge
    i = len(U) // 2
    m = unit(W[i, 6] - W[i, 2])
    out = grad(W[i:i + 1, 4])[0]
    at = W[i, 2] + out * 0.011 + m * 0.014
    t = np.linspace(0, 2 * math.pi, 26, endpoint=False)
    ring = wire("Tag_ring", at - m * 0.001 + np.cos(t)[:, None] * m * 0.0062 + np.sin(t)[:, None] * out * 0.0062, 0.0009, True)
    cap = bottle_cap(at + m * 0.0195 - out * 0.0040, unit(out - 0.10 * m), (1, 0, 0.1))
    return [roll, cloth, *knot(C, N, S, mid, ahead, grad, f)], [cap, ring], press


def settled(pack, skin):
    """The load sits down into the back: a bag's bottom goes where the back is, the canvas above it follows less and less."""
    t = BVHTree.FromPolygons(*[x if i else [tuple(v) for v in x] for i, x in enumerate(tree_of([skin]))])
    def back(x, y):
        hit = t.ray_cast(Vector((x, y, 0.60)), Vector((0, 0, -1)))[0]
        return hit.z if hit is not None else 0.0
    for o in pack:
        for v in o.data.vertices:
            w = np.clip((0.555 - v.co.z) / 0.10, 0, 1)
            if w > 0:
                v.co.z -= w * w * (3 - 2 * w) * min(max(0.453 - back(v.co.x * 0.80, v.co.y) - 0.004, 0), 0.060)


def blanket(skin):
    """A folded blanket under it all: what keeps the straps and the load off his spine."""
    form = skin.copy()
    form.data = skin.data.copy()
    bpy.context.collection.objects.link(form)
    d = form.modifiers.new("few", "DECIMATE")
    d.ratio = min(1.0, 15000 / max(len(form.data.polygons), 1))
    solid(form, 0.008)
    pad = sheet("Blanket", (0, 0.022, 0.475), (0.176, 0.158), step=0.009)
    hung(pad, frames=46, pressure=0.0, shrink=0.0, bend=1.2, weight=0.6)
    bpy.data.objects.remove(form)
    for _ in range(4):
        smoothed(pad)
    return pad


def smoothed(o):
    """One pass of evening out, the edge kept."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    new = [sum((e.other_vert(v).co for e in v.link_edges), Vector()) / len(v.link_edges) if not v.is_boundary else v.co.copy() for v in bm.verts]
    for v, q in zip(bm.verts, new):
        v.co = v.co.lerp(q, 0.5)
    bm.to_mesh(o.data)
    bm.free()


class Strap:
    """Webbing along a line: its points and the way out of it, how wide it is, whether it closes."""
    def __init__(self, name, C, N, wide, closed=True):
        self.name, self.C, self.N, self.wide, self.closed = name, C, N, wide, closed

    def buckled(self, at):
        """(a place on it, along it, out of it) nearest to `at`."""
        i = np.argmin(np.linalg.norm(self.C - np.array(at), axis=1))
        return self.C[i], self.C[(i + 1) % len(self.C)] - self.C[i - 1], self.N[i], self.wide


def harness(skin):
    """What he wears under any load: (the blanket, the straps, where their buckles are, press(p), under(p)). Two girths over the blanket, the
    breast band low round the neck's root, a strap from it along the belly to the girth."""
    pad = blanket(skin)
    P = np.array([v.co[:] for v in pad.data.vertices])
    Vs, _ = tree_of([skin])
    trunk = lambda V: (V[:, 2] > 0.135) & (np.abs(V[:, 0]) < 0.142)
    straps, buckles = [], []
    both = np.concatenate([Vs, P + (0, 0, 0.007)])
    for k, y in enumerate((-0.045, 0.085)):
        g = Strap(f"girth{k}", *hoop(both, (0, y, 0.30), (0, 1, 0.0), (0, 0, 1), off=0.005, where=lambda V: trunk(V) | (V[:, 2] > 0.36)), 0.028)
        straps.append(g)
        buckles += [g.buckled((sg * 0.115, y, 0.36)) for sg in (1, -1)]
    straps.append(Strap("breast", *hoop(Vs, (0, -0.150, 0.30), (0, 1.0, -0.50), (0, 0, 1), where=lambda V: trunk(V) & (V[:, 1] > -0.30)), 0.028))
    t = BVHTree.FromPolygons(*[x if i else [tuple(v) for v in x] for i, x in enumerate(tree_of([skin]))])
    line = []
    for y in np.linspace(-0.205, -0.02, 34):
        hit = t.ray_cast(Vector((0, y, 0.05)), Vector((0, 0, 1)))
        if hit[0] is not None:
            line.append((*hit[0], *hit[1]))
    line = np.array(line)
    N = unit(np.where(line[:, 5:6] > 0, -1, 1) * line[:, 3:])
    straps.append(Strap("belly", line[:, :3] + N * 0.004, N, 0.025, False))

    top = BVHTree.FromPolygons([tuple(v) for v in P], [list(f.vertices) for f in pad.data.polygons])
    bm = bmesh.new()
    bm.from_mesh(pad.data)
    rim = np.array([v.co[:] for v in bm.verts if v.is_boundary])
    bm.free()

    def laid(p):
        """(how far in under the blanket from its rim, below 0: how far out beside it; how far over the skin beside it hair runs in under it: ahead of it, by the coat's length)"""
        out, ease = np.full(len(p), -1.0), np.full(len(p), 0.012)
        for i, (x, y, z) in enumerate(p):
            q = top.find_nearest(Vector((x, y, z)), 0.060)[0] if z > 0.22 else None
            if q is None:
                continue
            d, o = np.array((q.x - x, q.y - y, q.z - z)), np.array((x, 0, z - 0.27))
            gap, edge = np.linalg.norm(d), np.min(np.linalg.norm(rim - q, axis=1))
            if edge < 0.006:                                           # (the rim is the nearest of it: beside it)
                out[i], ease[i] = -math.sqrt(max(gap * gap - 0.010 ** 2, 0)), 0.012 + 0.030 * max(d[1] / max(gap, 1e-6), 0)
            elif gap < 0.030 and (d @ o) > 0.80 * gap * np.linalg.norm(o):
                out[i] = edge
        return out, ease

    def press(p):
        out = np.zeros(len(p))
        for g in straps:
            d = np.concatenate([np.min(np.linalg.norm(q[:, None] - g.C[None], axis=-1), 1) for q in np.array_split(p, len(p) // 4000 + 1)])
            out = np.maximum(out, np.where(d < g.wide * 0.5 + 0.001, 1, np.minimum(np.clip(1 - (d - g.wide * 0.55) / 0.022, 0, 1), FLAT)))
        in_, ease = laid(p)
        return np.maximum(out, FLAT * np.clip(1 + in_ / ease, 0, 1))

    def under(p):                                                      # (what no take slides the blanket off grows no fur: the most is 44 mm in from its rim, as he leaps into a grate)
        return laid(p)[0] > 0.048
    return pad, straps, buckles, press, under
