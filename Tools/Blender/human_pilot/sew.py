"""Garments cut round the figure and hung on him by a cloth simulation (native/cloth.cpp), fine enough for their own folds.

A garment is a surface (a field's zero, its ends cut open) and a *pattern*: the same cloth laid out as long and as wide as it
is sewn (`rest`), where a sleeve is longer than the arm and a cuff's rib narrower than the wrist. The simulation takes its
lengths from the pattern, so the extra cloth gathers where a wearer's does — over the cuff, in the crook of the elbow, above a
hem's band, on the shoe. Every vertex keeps where it was cut ("cut", a place on the body in the rest pose): pockets, seams, wear and
dirt are described there, wherever the cloth has gone."""
import ctypes
import os
import sys
import time

import bmesh
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from humanlib import sdf  # noqa: E402


def points(o, name=None):
    me = o.data
    a = np.empty(len(me.vertices) * 3, np.float32)
    if name is None:
        me.vertices.foreach_get("co", a)
    else:
        me.attributes[name].data.foreach_get("vector", a)
    return a.reshape(-1, 3).astype(float)


def keep(o, name, values):
    """Values on the vertices under a name (vectors or numbers)."""
    values = np.asarray(values, np.float32)
    kind, field = ("FLOAT_VECTOR", "vector") if values.ndim == 2 else ("FLOAT", "value")
    a = o.data.attributes.get(name) or o.data.attributes.new(name, kind, "POINT")
    a.data.foreach_set(field, values.ravel())


def cut_open(bm, hole):
    """Cuts a field's inside (< 0) out of the cloth along its zero line."""
    bm.verts.ensure_lookup_table()
    verts = list(bm.verts)
    h = dict(zip(verts, hole(np.array([v.co[:] for v in verts]))))
    new = set()
    for e in list(bm.edges):
        a, b = e.verts
        if (h[a] < 0) != (h[b] < 0):
            t = float(np.clip(h[a] / (h[a] - h[b]), 0.06, 0.94))
            new.add(bmesh.utils.edge_split(e, a, t)[1])
    for face in list(bm.faces):
        on = [v for v in face.verts if v in new]
        if len(on) == 2:
            try:
                bmesh.utils.face_split(face, on[0], on[1])
            except ValueError:
                pass
    bmesh.ops.delete(bm, geom=[v for v in verts if h[v] < 0], context="VERTS")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")


def cloth(name, field, lo, hi, cell, holes=(), mirror=True):
    """The cut cloth: the field's surface with its ends open."""
    o = sdf.mesh(name, field, lo, hi, cell, mirror=mirror)
    sdf.keep_biggest(o)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    for h in holes:
        cut_open(bm, h)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=cell * 0.25)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(o.data)
    bm.free()
    keep(o, "cut", sdf.points_of(o))
    return o


def wander(p, amount, size, seed):
    """Smooth random moves (points), about `amount` metres over `size` metres: no two sides of a garment are cut and worn alike."""
    rng = np.random.default_rng(seed)
    out = np.zeros_like(p)
    for _ in range(14):
        k = rng.normal(size=3)
        k *= 2 * np.pi / size / np.linalg.norm(k) * rng.uniform(0.6, 1.5)
        out += np.sin(p @ k + rng.uniform(0, 2 * np.pi))[:, None] * rng.normal(size=3)
    return out * amount / np.sqrt(7)


def even_edge(o, field, where, rounds=60):
    """An open edge evened along itself, kept on the cloth's surface."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    rim = [v for v in bm.verts if v.is_boundary and where(np.array(v.co))]
    mates = [[e.other_vert(v) for e in v.link_edges if e.is_boundary] for v in rim]
    for _ in range(rounds):
        at = np.array([0.5 * np.array(v.co) + 0.5 * np.mean([m.co[:] for m in ms], 0) for v, ms in zip(rim, mates)])
        at = sdf.snap(field, at, 0.004)
        for v, c in zip(rim, at):
            v.co = c
    inner = [v for v in bm.verts if not v.is_boundary and any(m.is_boundary and where(np.array(m.co)) for e in v.link_edges for m in e.verts)]
    bmesh.ops.smooth_vert(bm, verts=inner, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(o.data)
    bm.free()
    keep(o, "cut", sdf.points_of(o))


DLL = os.path.join(os.path.dirname(os.path.abspath(__file__)), "native", "cloth.dll")


def drape(o, body, pattern=None, seconds=2.0, held=None, weight=0.35, stretch=900.0, shear=120.0, bend=4e-5, stiffer=None, gap=0.003, thick=0.004, grip=0.6,
          drag=2.0, grow=0.8, against=None, rate=1500, log=print):
    """Lets the cloth `o` fall on the wearer (`body`: a field.Volume). In real units: `weight` kg/m² (a T-shirt 0.15, denim 0.45),
    `bend` N·m (soft worn cloth: a hoodie 6e-6, its double hood 1e-5, jeans 1.2e-5), `stretch` and `shear` N/m. `pattern`: the cloth as it is sewn, `held` 0/1 per vertex,
    `stiffer`: how many times more a vertex' neighbourhood resists bending, `against`: points of other
    cloths, already hung, that this one lies on."""
    t = time.time()
    me = o.data
    n = len(me.vertices)
    x = points(o)
    rest = x if pattern is None else np.asarray(pattern, float)
    e = np.empty(len(me.edges) * 2, np.int32)
    me.edges.foreach_get("vertices", e)
    e = e.reshape(-1, 2)
    quads = np.array([list(f.vertices) for f in me.polygons if len(f.vertices) == 4], np.int32).reshape(-1, 4)
    cross_ = np.concatenate([quads[:, (0, 2)], quads[:, (1, 3)]])
    pairs = [e, cross_]
    soft = [np.full(len(e), 1 / stretch), np.full(len(cross_), 1 / shear)]
    laid = [np.linalg.norm(x[p[:, 0]] - x[p[:, 1]], axis=1) for p in pairs]
    sewn = [np.linalg.norm(rest[p[:, 0]] - rest[p[:, 1]], axis=1) for p in pairs]
    me.calc_loop_triangles()
    tri = np.empty(len(me.loop_triangles) * 3, np.int32)
    me.loop_triangles.foreach_get("vertices", tri)
    tri = tri.reshape(-1, 3)
    area = np.linalg.norm(np.cross(rest[tri[:, 1]] - rest[tri[:, 0]], rest[tri[:, 2]] - rest[tri[:, 0]]), axis=1) / 2
    mass = np.zeros(n)
    for k in range(3):
        np.add.at(mass, tri[:, k], area * weight / 3)
    mass = np.maximum(mass, 1e-7)
    if held is not None:
        mass[np.asarray(held) > 0.5] = 0
    side = {}
    for i, f in enumerate(tri):
        for k in range(3):
            a, b = int(f[k]), int(f[(k + 1) % 3])
            side.setdefault((min(a, b), max(a, b)), []).append((int(f[(k + 2) % 3]), i))
    h = [(a, b, s[0][0], s[1][0], s[0][1], s[1][1]) for (a, b), s in side.items() if len(s) == 2]
    h = np.array(h, np.int64)
    span = np.linalg.norm(rest[h[:, 0]] - rest[h[:, 1]], axis=1)
    k = 3 * bend * span ** 2 / np.maximum(area[h[:, 4]] + area[h[:, 5]], 1e-10)
    if stiffer is not None:
        k *= (stiffer[h[:, 0]] + stiffer[h[:, 1]]) / 2
    hinge = h[:, :4].astype(np.int32).copy()
    lib = ctypes.CDLL(DLL)
    f32, i32 = lambda a: np.ascontiguousarray(a, np.float32), lambda a: np.ascontiguousarray(a, np.int32)
    ptr = lambda a: a.ctypes.data_as(ctypes.POINTER(ctypes.c_float if a.dtype == np.float32 else ctypes.c_int32))
    pos, pr, la, se, so, ms, hg, st, grid = f32(x if against is None else np.concatenate([x, against])), i32(np.concatenate(pairs)), f32(np.concatenate(laid)), f32(np.concatenate(sewn)), f32(np.concatenate(soft)), f32(mass if against is None else np.concatenate([mass, np.zeros(len(against))])), i32(hinge), f32(k), f32(body.a)
    size, origin, moved = i32(body.a.shape), f32(body.lo), f32(np.zeros(1))
    c = ctypes.c_float
    near = lib.drape(len(pos), ptr(pos), ptr(ms), len(pr), ptr(pr), ptr(la), ptr(se), ptr(so), len(hg), ptr(hg), ptr(st), ptr(grid), ptr(size), ptr(origin), c(body.step),
                     c(gap), c(thick), c(grip), c(drag), c(seconds), c(grow), rate, ptr(moved))
    pos = pos[:n].copy()
    if not np.isfinite(pos).all():
        raise SystemExit(f"{o.name}: the cloth blew up")
    got = np.linalg.norm(pos[pr[:, 0]] - pos[pr[:, 1]], axis=1)[:len(e)]
    log(f"DRAPE {o.name}: {n} vertices, {seconds} s of cloth in {time.time() - t:.0f} s, still moving {moved[0] * 1000:.0f} mm/s, {near} near pairs, stretched {np.percentile(got / np.maximum(se[:len(e)], 1e-6), (5, 50, 95)).round(3)}", flush=True)
    me.vertices.foreach_set("co", pos.ravel())
    me.update()
    return o


def smooth(o, rounds, amount=0.5, where=None):
    """Evens the cloth along itself (Laplacian), its open edges along themselves."""
    me = o.data
    n = len(me.vertices)
    e = np.empty(len(me.edges) * 2, np.int64)
    me.edges.foreach_get("vertices", e)
    e = e.reshape(-1, 2)
    use = np.zeros(len(e), int)
    index = np.empty(len(me.loops), np.int64)
    me.loops.foreach_get("edge_index", index)
    np.add.at(use, index, 1)
    rim = use == 1
    edge = np.zeros(n, bool)
    edge[e[rim].ravel()] = True
    both = np.concatenate([e, e[:, ::-1]])
    rims = np.concatenate([rim, rim])
    ok = ~edge[both[:, 0]] | rims                                       # (an edge's vertex takes only its edge's neighbours)
    both = both[ok]
    count = np.bincount(both[:, 0], minlength=n)
    x = points(o)
    for _ in range(rounds):
        mean = np.stack([np.bincount(both[:, 0], x[both[:, 1], k], n) for k in range(3)], 1) / np.maximum(count, 1)[:, None]
        d = (mean - x) * amount * (count > 0)[:, None]
        x = x + (d if where is None else d * where[:, None])
    me.vertices.foreach_set("co", x.astype(np.float32).ravel())
    me.update()
