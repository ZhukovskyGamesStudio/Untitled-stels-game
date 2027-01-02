"""Dense shapes and the game mesh of each, for the bake (guards/kit.py's `Part`): webbing, sheets of cloth, rods, things turned on a wheel."""
import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import gear
from body import unit
from guards import kit


def part(hi, material, mats, lo=None, bind="root", texel=1.0, reach=0.006, uv=None):
    """`hi`: the dense object, `lo`: (points, triangles) or None, what is too small for the game and is only baked."""
    if hi.type == "MESH":
        hi.data.materials.clear()
        faced(hi.data)
    hi.data.materials.append(mats[material])
    p = kit.Part(hi)
    p.bind, p.texel, p.reach = bind, texel, reach
    p.group = kit.STATE.group
    if lo is not None:
        V, F = np.asarray(lo[0], float), [tuple(int(i) for i in f) for f in lo[1]]
        if uv is not None:
            uv = [t for f, u in zip(F, uv) for t in ([u] if len(f) == 3 else [(u[0], u[1], u[2]), (u[0], u[2], u[3])])]
        F = [t for f in F for t in ([f] if len(f) == 3 else [(f[0], f[1], f[2]), (f[0], f[2], f[3])])]
        out = outwards(V, F)
        if uv is not None and out is not F:
            uv = [t[::-1] for t in uv]
        p.lo = (V, out)
        p.uv = [tuple(tuple(float(x) for x in q) for q in t) for t in uv] if uv is not None else None
    kit.PARTS.append(p)
    return p


def faced(me):
    """A closed dense shape turned with its faces out: the bake reads what a face looks away from as unlit."""
    V, F = arrays(me)
    _, same = np.unique(np.round(V, 6), axis=0, return_inverse=True)
    F = same.reshape(-1)[F]
    F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 2] != F[:, 0])]
    q = np.zeros((same.max() + 1, 3))
    q[same.reshape(-1)] = V
    if len(F) and outwards(q, [tuple(f) for f in F])[0] != tuple(F[0]):
        me.flip_normals()


def outwards(V, F):
    """A closed body's faces turned out (its volume positive); an open sheet as it is."""
    edges = {(min(a, b), max(a, b)): 0 for f in F for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0]))}
    for f in F:
        for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
            edges[(min(a, b), max(a, b))] += 1
    if sum(n == 1 for n in edges.values()) > 0.04 * len(edges):
        return F
    f = np.array(F)
    q = V - V.mean(0)
    vol = (q[f[:, 0]] * np.cross(q[f[:, 1]], q[f[:, 2]])).sum()
    return F if vol > 0 else [t[::-1] for t in F]


def shaped(o):
    """The object's mesh as it looks with its modifiers."""
    return bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))


def arrays(me):
    me.calc_loop_triangles()
    V = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", V)
    F = np.empty(len(me.loop_triangles) * 3, int)
    me.loop_triangles.foreach_get("vertices", F)
    return V.reshape(-1, 3), F.reshape(-1, 3)


def fewer(me, tris):
    """(points, triangles) of a mesh collapsed to about `tris`."""
    me = me.copy()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)             # (the pole of a turned thing is a ring of points at one place)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("few", me)
    bpy.context.scene.collection.objects.link(o)
    now = sum(len(p.vertices) - 2 for p in me.polygons)
    if tris < now:
        d = o.modifiers.new("d", "DECIMATE")
        d.ratio = tris / now
    got = shaped(o)
    bpy.data.objects.remove(o)
    bm = bmesh.new()
    bm.from_mesh(got)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(got)
    bm.free()
    V, F = arrays(got)
    return back(V, me), F


def back(V, me, far=0.003):
    """A collapsed mesh's points, those thrown off the surface `me` it was made from put back on it (the collapse now and then throws one far out: a needle)."""
    V = V.copy()
    tree = BVHTree.FromPolygons(*(x.tolist() for x in arrays(me)))
    for i, p in enumerate(V):
        q = tree.find_nearest(Vector(p))
        if q[3] > far:
            V[i] = q[0]
    return V


def shell(o, tris, thick, out=0.5):
    """The game mesh of a thin sheet: its front collapsed to `tris`, its back the same triangles behind it — two layers of one net never cross."""
    V, F = fewer(o.data, tris)
    n = np.zeros_like(V)
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    for k in range(3):
        np.add.at(n, F[:, k], fn)
    n = unit(n)
    edges = {}
    for f in F:
        for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
            edges[(a, b)] = edges.get((a, b), 0) + 1
    rim = [(a, b) for a, b in edges if (b, a) not in edges]
    k = len(V)
    F2 = [tuple(f) for f in F] + [(f[0] + k, f[2] + k, f[1] + k) for f in F] + [(b, a, a + k, b + k) for a, b in rim]
    # on the map: the sheet laid flat, its back beside it, its edge a thin strip along them
    U = np.array(flattened(V, F, np.zeros(len(F), int), np.ones(len(F)), np.zeros(len(F), bool)))
    a3 = np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=1).sum()
    a2 = np.abs((U[:, 1, 0] - U[:, 0, 0]) * (U[:, 2, 1] - U[:, 0, 1]) - (U[:, 2, 0] - U[:, 0, 0]) * (U[:, 1, 1] - U[:, 0, 1])).sum()
    U = U * np.sqrt(a3 / max(a2, 1e-12))
    back = (U[:, [0, 2, 1]] * (-1, 1)) + (-1.0, 0)
    strip, run, left = {}, 2.0, dict(rim)
    while left:
        a = next(iter(left))
        while a in left:
            b = left.pop(a)
            L = np.linalg.norm(V[b] - V[a])
            strip[(a, b)], run = (run, run + L), run + L
            a = b
        run += 0.01
    uv = [tuple(u) for u in U] + [tuple(u) for u in back] + [((s[1], 0), (s[0], 0), (s[0], thick), (s[1], thick)) for s in (strip[e] for e in rim)]
    return np.concatenate([V + n * thick * out, V - n * thick * (1 - out)]), F2, uv


def line_kept(C, N, tol, closed):
    """The points of a line that hold its shape within `tol` metres."""
    idx = kit._simplify(np.concatenate([C, C[:1]]) if closed else C, tol)
    idx = [i for i in idx if i < len(C)]
    return C[idx], N[idx]


def strap(g, mats, bind, thick=0.0022, tol=0.0012, texel=1.0, material="web"):
    """Webbing: three faces of it in the game (its underside lies on him)."""
    hi = gear.band("Web", g.C, g.N, g.wide, thick, g.closed)
    for p in hi.data.polygons:
        p.use_smooth = True
    C, N = line_kept(g.C, g.N, tol, g.closed)
    n = len(C)
    T = unit(np.roll(C, -1, 0) - np.roll(C, 1, 0)) if g.closed else unit(np.gradient(C, axis=0))
    S = unit(np.cross(N, T))
    ring = ((-.5, -.35), (-.47, 1), (.47, 1), (.5, -.35))
    V = np.concatenate([C + S * g.wide * a + N * thick * b for a, b in ring])
    F, U, x = [], [], np.array((0, thick * 1.3, thick * 1.3 + g.wide, thick * 2.6 + g.wide))
    s = np.concatenate([[0], np.linalg.norm(np.diff(np.concatenate([C, C[:1]]), axis=0), axis=1).cumsum()])
    for i in range(n if g.closed else n - 1):
        j = (i + 1) % n
        for a in range(3):
            F.append((a * n + i, a * n + j, (a + 1) * n + j, (a + 1) * n + i))
            U.append(((s[i], x[a]), (s[i + 1], x[a]), (s[i + 1], x[a + 1]), (s[i], x[a + 1])))
    a, b, c = (V[F[1][k]] for k in range(3))
    if np.cross(b - a, c - a) @ N[0] < 0:
        F, U = [f[::-1] for f in F], [u[::-1] for u in U]
    return part(hi, material, mats, (V, F), bind, texel, 0.004, U)


def rod(points, r, material, mats, bind, sides=4, closed=False, tol=0.0008, texel=1.0, lo=True):
    """A bent wire, in the game with a few sides."""
    hi = gear.wire("Rod", points, r, closed)
    if not lo:
        return part(hi, material, mats, None, bind)
    P = np.asarray(points, float)
    idx = [i for i in kit._simplify(np.concatenate([P, P[:1]]) if closed else P, tol) if i < len(P)]
    P, n = P[idx], len(idx)
    T = unit(np.roll(P, -1, 0) - np.roll(P, 1, 0)) if closed else unit(np.gradient(P, axis=0))
    u = unit(np.cross(T, (0.31, 0.27, 0.91)))
    for i in range(1, n):                                               # (the ring of sides carried along without a twist)
        u[i] = unit(u[i - 1] - T[i] * (u[i - 1] @ T[i]))
    w = np.cross(T, u)
    if closed:                                                          # (and its twist at the end shared out over the length)
        last = unit(u[-1] - T[0] * (u[-1] @ T[0]))
        off = np.arctan2(last @ w[0], last @ u[0])
        a = -off * np.arange(n)[:, None] / n
        u, w = u * np.cos(a) + w * np.sin(a), w * np.cos(a) - u * np.sin(a)
    t = np.linspace(0, 2 * np.pi, sides, endpoint=False) + np.pi / sides
    k = r / np.cos(np.pi / sides) ** 0.5
    V = np.concatenate([P + (u * np.cos(a) + w * np.sin(a)) * k for a in t])
    s = np.concatenate([[0], np.linalg.norm(np.diff(np.concatenate([P, P[:1]]), axis=0), axis=1).cumsum()])
    g = 2 * np.pi * r / sides
    F, U = [], []
    for i in range(n if closed else n - 1):
        for a in range(sides):
            F.append((a * n + (i + 1) % n, ((a + 1) % sides) * n + (i + 1) % n, ((a + 1) % sides) * n + i, a * n + i))
            U.append(((s[i + 1], g * a), (s[i + 1], g * (a + 1)), (s[i], g * (a + 1)), (s[i], g * a)))
    if not closed:
        for at, way in ((0, 1), (n - 1, -1)):
            for a in range(1, sides - 1):
                f = [at, a * n + at, (a + 1) * n + at][::way]
                F.append(tuple(f))
                U.append(tuple((-3 * r + r * np.cos(t[q // n]), at * r * 4 + r * np.sin(t[q // n])) for q in f))
    return part(hi, material, mats, (V, F), bind, texel, max(0.0025, r * 1.2), U)


def buckle(at, along, out, wide, mats, bind):
    """A roller buckle: a bent wire frame with its bar; the prong is only baked."""
    a, n = unit(np.asarray(along, float)), unit(np.asarray(out, float))
    n = unit(n - a * (a @ n))
    s = np.cross(n, a)
    w, h, r = wide / 2 + 0.0035, 0.0125, 0.0021
    base = np.asarray(at, float) + n * 0.0045
    c = [(np.cos(t), np.sin(t)) for t in np.linspace(0, np.pi / 2, 5)]
    ring = []
    for sx, sy, turn in ((1, 1, False), (-1, 1, True), (-1, -1, False), (1, -1, True)):
        q = [(sx * (w - .004 + .004 * x), sy * (h - .004 + .004 * y)) for x, y in c]
        ring += q[::-1] if turn else q
    rod([base + s * x + a * y for x, y in ring], r, "steel", mats, bind, 4, True, 0.0016)
    rod([base - s * w, base + s * w], r * 0.9, "steel", mats, bind, 4)
    rod([base + n * 0.0012, base + a * h + n * 0.0026], r * 0.62, "steel", mats, bind, lo=False)


def turned(profile, at, axis, up, material, mats, bind, sides=14, tol=0.0007, texel=1.0, hi=None):
    """A thing turned on a wheel: (radius, height) pairs round an axis."""
    hi = hi or gear.turned("Turned", profile, at, axis, up)
    w = unit(np.asarray(axis, float))
    u = unit(np.cross(np.asarray(up, float), w))
    v = np.cross(w, u)
    pr = [profile[i] for i in kit._simplify(np.array([(r, h, 0.0) for r, h in profile]), tol)]
    V, rows = [], []
    for r, h in pr:
        rows.append(len(V))
        V += [np.asarray(at) + h * w] if r < 1e-6 else [np.asarray(at) + r * (u * np.cos(a) + v * np.sin(a)) + h * w for a in np.linspace(0, 2 * np.pi, sides, endpoint=False)]
    F = []
    for i in range(len(pr) - 1):
        a, b, pa, pb = rows[i], rows[i + 1], pr[i][0] < 1e-6, pr[i + 1][0] < 1e-6
        for k in range(sides):
            j = (k + 1) % sides
            if pa and pb:
                continue
            F.append((a, b + j, b + k) if pa else (a + k, a + j, b) if pb else (a + k, a + j, b + j, b + k))
    return part(hi, material, mats, (np.array(V), F), bind, texel, 0.003)


def flattened(V, F, label, cut, small):
    """The skin's own unwrap: a sheet for each `label` of its triangles, opened along the edges where `cut` changes sign between two of them; the
    triangles of `small` are projected by their angles. Per triangle three places."""
    me = bpy.data.meshes.new("flat")
    me.from_pydata(V.tolist(), [], F.tolist())
    o = bpy.data.objects.new("flat", me)
    bpy.context.scene.collection.objects.link(o)
    me.uv_layers.new(name="UV")
    sides = {}
    for i, f in enumerate(F):
        for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
            sides.setdefault((min(a, b), max(a, b)), []).append(i)
    for e in me.edges:
        s = sides[(min(e.vertices), max(e.vertices))]
        e.use_seam = bool(len(s) != 2 or label[s[0]] != label[s[1]] or cut[s[0]] * cut[s[1]] < 0)
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    for mine, how in ((~small, lambda: bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.0)), (small, lambda: bpy.ops.uv.smart_project(angle_limit=np.radians(70), island_margin=0))):
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_mode(type="FACE")
        bpy.ops.mesh.select_all(action="DESELECT")
        bpy.ops.object.mode_set(mode="OBJECT")
        me.polygons.foreach_set("select", mine)
        bpy.ops.object.mode_set(mode="EDIT")
        how()
        bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers["UV"].data.foreach_get("uv", uv)
    bpy.data.objects.remove(o)
    return [tuple(tuple(q) for q in t) for t in uv.reshape(-1, 3, 2)]


def wound(P, along, round_, material, mats, bind, hi, texel=1.0, reach=0.008, closed=True):
    """The game mesh of a roll given as a net of points P (along it, round it): `along` and `round_` of its rows kept, unrolled on the map."""
    n, m = P.shape[:2]
    i, j = np.linspace(0, n, along + 1).astype(int)[:-1] if closed else np.linspace(0, n - 1, along).astype(int), np.linspace(0, m, round_ + 1).astype(int)[:-1]
    Q = P[np.ix_(i, j)]
    V, F, U = Q.reshape(-1, 3), [], []
    long_ = np.concatenate([[0], np.linalg.norm(np.diff(np.concatenate([Q, Q[:1]]), axis=0), axis=2).mean(1).cumsum()])
    girth = np.linalg.norm(np.diff(np.concatenate([Q, Q[:, :1]], 1), axis=1), axis=2).mean() * np.arange(round_ + 1)
    for a in range(len(i) if closed else len(i) - 1):
        b = (a + 1) % len(i)
        for c in range(round_):
            d = (c + 1) % round_
            F.append((a * round_ + c, a * round_ + d, b * round_ + d, b * round_ + c))
            U.append(((long_[a], girth[c]), (long_[a], girth[c + 1]), (long_[a + 1], girth[c + 1]), (long_[a + 1], girth[c])))
    return part(hi, material, mats, (V, F), bind, texel, reach, U)
