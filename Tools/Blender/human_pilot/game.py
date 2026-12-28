"""From a dense garment to a game mesh: its open ends turned in, the triangles thinned, seams cut where a tailor would, the
islands packed, and everything the maps are painted from written out for paint.py — for each corner of a game triangle its place,
its tangent frame and where in the cloth it was cut; for each point of the dense mesh its place in the cloth, its normal, how
shaded it is and whether it stands on a fold's crest. A texel then finds its own point of the dense cloth by where it was cut,
not by a ray: folds that touch cannot be mistaken for one another."""
import math
import os
import zlib

import bmesh
import bpy
import numpy as np

from mathutils.bvhtree import BVHTree

import human_beside as beside
import sew
from humanlib import build


def alone(o):
    bpy.ops.object.select_all(action="DESELECT")
    o.hide_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


def number(o, name):
    a = np.empty(len(o.data.vertices), np.float32)
    o.data.attributes[name].data.foreach_get("value", a)
    return a


def normals(o):
    a = np.empty(len(o.data.vertices) * 3, np.float32)
    o.data.vertices.foreach_get("normal", a)
    return a.reshape(-1, 3).astype(float)


def copy(o, name):
    c = o.copy()
    c.data = o.data.copy()
    c.name = c.data.name = name
    bpy.context.scene.collection.objects.link(c)
    return c


def apply(o, kind, **how):
    m = o.modifiers.new("m", kind)
    for k, v in how.items():
        setattr(m, k, v)
    alone(o)
    bpy.ops.object.modifier_apply(modifier=m.name)


def crest(o, rounds=30):
    """How far each point stands out of the evened cloth, metres (a fold's crest +, its valley −)."""
    c = copy(o, "_even")
    sew.smooth(c, rounds)
    d = ((sew.points(o) - sew.points(c)) * normals(o)).sum(1)
    bpy.data.objects.remove(c)
    return d


def turn_in(o, deep=0.018, thick=0.0022, steps=3):
    """Every open edge turned in: the cloth's own thickness, then a strip of its inside. "inner" is 1 on what is inside."""
    me = o.data
    if "inner" not in me.attributes:
        sew.keep(o, "inner", np.zeros(len(me.vertices)))
    bm = bmesh.new()
    bm.from_mesh(me)
    cut, inner, flap = bm.verts.layers.float_vector["cut"], bm.verts.layers.float["inner"], bm.verts.layers.float.get("flap")
    bm.normal_update()
    normal = {v: v.normal.copy() for v in bm.verts}
    cloth = BVHTree.FromBMesh(bm)
    rim = [e for e in bm.edges if e.is_boundary]
    way = {}
    for e in rim:                                                        # (into the garment, along the cloth, away from its edge)
        f = e.link_faces[0]
        mid = (e.verts[0].co + e.verts[1].co) / 2
        d = f.calc_center_median() - mid
        t = (e.verts[1].co - e.verts[0].co).normalized()
        d = (d - t * d.dot(t)).normalized()
        for v in e.verts:
            way.setdefault(v, []).append(d)
    way = {v: (sum(ds[1:], ds[0].copy())).normalized() for v, ds in way.items()}
    into = {v: (np.array([v[cut][k] for k in range(3)])) for v in way}
    for _ in range(4):                                                   # (evened along the edge)
        way = {v: (way[v] + sum((way[e.other_vert(v)] for e in v.link_edges if e.is_boundary), way[v] * 0)).normalized() for v in way}
    front = {v: v for v in way}
    runs = [(l.vert, l.link_loop_next.vert) for e in rim for l in e.link_loops]                 # (as the cloth's own faces go round)
    for k in range(steps + 1):
        new = {}
        for v, last in front.items():
            p = v.co - normal[v] * thick
            if k:                                                        # (on from the last ring, along the cloth and under it: it bends, the strip must not come through)
                _, n, _, _ = cloth.find_nearest(last.co)
                p = last.co + (way[v] - n * way[v].dot(n)).normalized() * (deep / steps)
                for _ in range(6):
                    at, n, _, _ = cloth.find_nearest(p)
                    high = (p - at).dot(n) + 1.6 * thick + max(deep - 0.020, 0) * 0.30 * k / steps         # (a broad one's end lies deeper: a skirt that bends goes through it)
                    if high <= 1e-5:
                        break
                    p -= n * high
            c = bm.verts.new(p)
            c[cut] = tuple(into[v])
            c[inner] = 1.0
            if flap:
                c[flap] = v[flap]
            new[v] = c
        for a, b in runs:
            bm.faces.new((front[b], front[a], new[a], new[b]))
        front = new
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))


def two_sided(o, thick):
    """A cloth seen from both sides: its inside as a layer of its own, joined round the rim."""
    n = len(o.data.vertices)
    sew.keep(o, "inner", np.zeros(n))
    apply(o, "SOLIDIFY", thickness=thick, offset=-1, use_even_offset=False, use_quality_normals=True)
    inner = np.zeros(len(o.data.vertices))
    inner[n:2 * n] = 1
    sew.keep(o, "inner", inner)


def thin(o, name, tris, weight=None, cloth=False):
    """The game's mesh: `tris` triangles, more of them where `weight` (0–1 per vertex) is high. `cloth`: one soft surface (unfold)."""
    c = copy(o, name)
    how = {}
    if weight is not None:
        g = c.vertex_groups.new(name="keep")
        for i, w in enumerate(np.asarray(weight)):
            g.add([i], float(min(w, 0.92)), "REPLACE")                   # (a point at 1 would never be taken away)
        how = dict(vertex_group="keep", vertex_group_factor=1.0, invert_vertex_group=True)
    c.data.calc_loop_triangles()
    apply(c, "DECIMATE", ratio=min(1.0, tris / len(c.data.loop_triangles)), use_collapse_triangulate=True, **how)
    c.vertex_groups.clear()
    bm = bmesh.new()
    bm.from_mesh(c.data)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-5)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    true = BVHTree.FromPolygons([tuple(v) for v in sew.points(o)], [tuple(p.vertices) for p in o.data.polygons])
    for v in bm.verts:                                                   # (a collapse may throw a point centimetres out: a spike)
        at, _, _, far = true.find_nearest(v.co)
        if far > 0.003:
            v.co = at
    face(bm, true)
    if cloth:
        unfold(bm, true)
        bm.normal_update()                                               # (what it spread out may look the wrong way: a hole in the game)
        near = {f: true.find_nearest_range(f.calc_center_median(), 0.005) for f in bm.faces}
        bmesh.ops.reverse_faces(bm, faces=[f for f, at in near.items() if at and max(n.dot(f.normal) for _, n, _, _ in at) < -0.5])
    bm.to_mesh(c.data)
    bm.free()
    c.data.polygons.foreach_set("use_smooth", [True] * len(c.data.polygons))
    return c


def face(bm, true):
    """Every face looking the way the dense mesh (`true`) does there."""
    build.orient(bm)
    bm.normal_update()
    back = []
    for f in bm.faces:
        near = true.find_nearest_range(f.calc_center_median(), 0.002)
        if near and max(n.dot(f.normal) for _, n, _, _ in near) < -0.5:
            back.append(f)
    if len(back) < 0.02 * len(bm.faces):
        bmesh.ops.reverse_faces(bm, faces=back)
    bm.normal_update()


def mend(o):
    """What a collapse leaves that a game mesh must not have: a face laid on another's back, edges of three faces, neighbours looking
    opposite ways, points of no face. (After the unwrapping: a mesh cut open there does not lie flat.)"""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    for _ in range(4):
        same, twice = {}, []
        for f in bm.faces:
            other = same.setdefault(frozenset(v.index for v in f.verts), f)
            if other is not f:
                twice += [f, other]
        bmesh.ops.delete(bm, geom=list(set(twice)), context="FACES_ONLY")
        for e in [e for e in bm.edges if len(e.link_faces) > 2]:                 # (the two nearest to flat go on together, the others get an edge of their own)
            if e.is_valid and len(e.link_faces) > 2:
                fs = list(e.link_faces)
                a, b = min(((p, q) for i, p in enumerate(fs) for q in fs[:i]), key=lambda c: opening(e, *c))
                for f in fs:
                    if f is not a and f is not b:
                        bmesh.ops.split(bm, geom=[f])
        bmesh.ops.split_edges(bm, edges=[e for e in bm.edges if e.is_manifold and not e.is_contiguous])
        bmesh.ops.delete(bm, geom=[e for e in bm.edges if not e.link_faces], context="EDGES")
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
        bm.verts.index_update()
        if not twice and all(len(e.link_faces) < 3 for e in bm.edges):
            break
    bm.normal_update()
    bm.to_mesh(o.data)
    bm.free()


def opening(e, f, g):
    """How far two faces are from lying flat across their edge: 0 flat, 2 folded shut."""
    mid = (e.verts[0].co + e.verts[1].co) / 2
    along = (e.verts[1].co - e.verts[0].co).normalized()
    a, b = ((h.calc_center_median() - mid) for h in (f, g))
    a, b = (v - along * v.dot(along) for v in (a, b))
    return 1 + a.normalized().dot(b.normalized())


def unfold(bm, true, rounds=12):
    """What thinning leaves broken put right: needles of triangles turned to lie the other way, a triangle that looks another way
    than the cloth there does (`true`: the dense one) evened out. Either is a black splinter in the light."""
    for _ in range(rounds):
        bm.normal_update()
        turn, busy = [], set()
        for f in bm.faces:
            e = max(f.edges, key=lambda e: e.calc_length())
            long_ = max(e.calc_length(), 1e-9)
            if f.calc_area() * 2 / long_ < max(0.0009, 0.05 * long_) and len(e.link_faces) == 2 and not busy & set(e.link_faces):
                a, b = (next(v for v in g.verts if v not in e.verts) for g in e.link_faces)
                if a is not b and bm.edges.get((a, b)) is None:
                    turn.append(e)
                    busy |= set(e.link_faces)
        if turn:
            bmesh.ops.rotate_edges(bm, edges=turn)
            bm.normal_update()
        bent = set()
        for f in bm.faces:
            near = true.find_nearest_range(f.calc_center_median(), 0.003)   # (all layers: in a tight fold the nearest is often the other)
            if near and max(n.dot(f.normal) for _, n, _, _ in near) < 0.3:
                bent |= set(f.verts)
        new = {v: v.co * 0.4 + sum((e.other_vert(v).co for e in v.link_edges), v.co * 0) / len(v.link_edges) * 0.6 for v in bent if not v.is_boundary}
        for v, co in new.items():
            v.co = co
        if not turn and not new:
            break


def uneven(o, seen):
    """How much of what is seen lies on the map at less than half of its island's scale, or turned over (an island that would not unwrap)."""
    isle, uv = islands(o), corner_uv(o)
    v = np.array([list(p.vertices) for p in o.data.polygons])
    x = sew.points(o)[v]
    real = np.linalg.norm(np.cross(x[:, 1] - x[:, 0], x[:, 2] - x[:, 0]), axis=1)
    flat = _cross2(uv)
    side = {i: np.sign(flat[isle == i].sum()) for i in np.unique(isle)}
    each = np.sqrt(np.maximum(flat * np.array([side[i] for i in isle]), 0) / np.maximum(real, 1e-12))
    most = {i: np.percentile(each[isle == i], 90) for i in np.unique(isle)}
    low = each < 0.45 * np.array([most[i] for i in isle])
    return real[low & seen].sum() / real[seen].sum()


def unwrap(o, panel, size, slit=None, weight=None, hard=None):
    """UVs: `panel` names the island of every face (an array), `slit(a, b)` cuts between two faces of one panel too (indices →
    bool); `weight` per face: an island's share of texels; `hard` per face: where it changes the edge is a sharp one."""
    me = o.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    pairs = [(e, e.link_faces[0].index, e.link_faces[1].index) for e in bm.edges if len(e.link_faces) == 2]
    a, b = np.array([p[1] for p in pairs]), np.array([p[2] for p in pairs])
    panel = tidy(np.asarray(panel).copy(), a, b)
    cut = panel[a] != panel[b]
    if slit is not None:
        cut |= slit(a, b)
    for (e, _, _), c in zip(pairs, cut):
        e.seam = bool(c)
    if hard is not None:
        for (e, _, _), h in zip(pairs, hard[a] != hard[b]):
            e.smooth = not h
    bm.to_mesh(me)
    bm.free()
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    alone(o)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    seen = np.ones(len(me.polygons), bool) if weight is None else np.asarray(weight) > 0.55                       # (the rest is hardly looked at)
    for how in (dict(method="MINIMUM_STRETCH", iterations=60, no_flip=True), dict(method="CONFORMAL"), dict(method="ANGLE_BASED")):
        bpy.ops.uv.unwrap(fill_holes=False, margin=0.0, **how)
        bpy.ops.uv.average_islands_scale()
        bpy.ops.object.mode_set(mode="OBJECT")
        bad = uneven(o, seen)
        if bad < 0.02:
            break
        print(f"UNWRAP {o.name}: {how['method']} leaves {bad:.1%} squeezed", flush=True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
    else:
        raise SystemExit(f"{o.name}: an island will not unwrap — cut it")
    mended = mend_scraps(o)
    if weight is not None:
        scale_islands(o, weight)
    bpy.ops.object.mode_set(mode="EDIT")
    pack(size)
    bpy.ops.object.mode_set(mode="OBJECT")
    mend(o)
    uv = corner_uv(o)
    o["layout"] = f"{zlib.crc32(np.round(uv * size).astype(np.int32).tobytes()):08x}"                # (the unwrapping is not the same twice: maps know their mesh)
    flat = np.abs(_cross2(uv)).sum() / 2
    area = np.empty(len(me.polygons))
    me.polygons.foreach_get("area", area)
    print(f"UNWRAP {o.name}: {len(me.polygons)} triangles, {len(np.unique(islands(o)))} islands ({mended} mended), {flat:.0%} filled, {math.sqrt(flat / area.sum()) * size / 1000:.2f} px/mm", flush=True)


def tidy(panel, a, b, few=5):
    """A stray face or two of a panel amid another's joins it: every scrap of a map needs its own margin."""
    n = len(panel)
    for _ in range(4):
        parent = np.arange(n)

        def root(i):
            while parent[i] != i:
                parent[i] = parent[parent[i]]
                i = parent[i]
            return i
        for i, j in zip(a, b):
            if panel[i] == panel[j]:
                parent[root(i)] = root(j)
        isle = np.array([root(i) for i in range(n)])
        size = np.bincount(isle, minlength=n)[isle]
        votes = {}
        for i, j in zip(a, b):
            for p, q in ((i, j), (j, i)):
                if size[p] < few and panel[p] != panel[q] and size[q] > size[p]:
                    votes.setdefault(isle[p], []).append(panel[q])
        if not votes:
            break
        for i, v in votes.items():
            panel[isle == i] = max(set(v), key=v.count)
    return panel


def mend_scraps(o):
    """Scraps the unwrapping left without a size, or far too large (a sliver of a triangle has none to go by), laid flat again
    at everybody's scale."""
    isle, uv = islands(o), corner_uv(o)
    v = np.array([list(p.vertices) for p in o.data.polygons])
    x = sew.points(o)[v]
    way = np.cross(x[:, 1] - x[:, 0], x[:, 2] - x[:, 0])
    real, flat = np.linalg.norm(way, axis=1) / 2, np.abs(_cross2(uv)) / 2
    ids, i = np.unique(isle, return_inverse=True)
    a3, a2 = np.bincount(i, real), np.bincount(i, flat)
    each = np.sqrt(a2 / np.maximum(a3, 1e-12))
    usual = np.sqrt(a2[a3 > np.median(a3)].sum() / a3[a3 > np.median(a3)].sum())
    longest = np.array([np.ptp(uv[i == k].reshape(-1, 2), axis=0).max() / max(np.ptp(x[i == k].reshape(-1, 3), axis=0).max(), 1e-9) for k in range(len(ids))])
    bad = np.nonzero((each > 1.7 * usual) | (each < 0.5 * usual) | ((longest > 2.5 * usual) & (np.bincount(i) < 8)))[0]                # (a ring laid out as a strip is long too)
    for k in bad:
        f = i == k
        n = way[f].sum(0)
        n = n / max(np.linalg.norm(n), 1e-12) if np.linalg.norm(n) > 1e-12 else np.array((0, 0, 1.0))
        s = np.cross(n, (0.31, 0.95, 0.05))
        s /= np.linalg.norm(s)
        p = x[f].reshape(-1, 3)
        p = p - p.mean(0)
        uv[f] = (np.stack([p @ s, p @ np.cross(n, s)], 1) * usual).reshape(-1, 3, 2)
    o.data.uv_layers["UVMap"].data.foreach_set("uv", uv.ravel())
    return len(bad)


def pack(size):
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="ANY", scale=True, margin_method="FRACTION", margin=6 / size, shape_method="CONCAVE")


def corner_uv(o):
    uv = np.empty(len(o.data.loops) * 2)
    o.data.uv_layers["UVMap"].data.foreach_get("uv", uv)
    return uv.reshape(-1, 3, 2)


def _cross2(t):
    return (t[:, 1, 0] - t[:, 0, 0]) * (t[:, 2, 1] - t[:, 0, 1]) - (t[:, 2, 0] - t[:, 0, 0]) * (t[:, 1, 1] - t[:, 0, 1])


def islands(o):
    """The island every face lies in, by shared corners of the map."""
    uv = np.round(corner_uv(o), 5)
    v = np.array([list(p.vertices) for p in o.data.polygons])
    parent = np.arange(len(v))

    def root(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    seen = {}
    for f in range(len(v)):
        for k in range(3):
            i, j = k, (k + 1) % 3
            if v[f, i] > v[f, j]:
                i, j = j, i
            key = (v[f, i], v[f, j], *uv[f, i], *uv[f, j])
            if key in seen:
                parent[root(f)] = root(seen[key])
            else:
                seen[key] = f
    return np.array([root(f) for f in range(len(v))])


def scale_islands(o, weight):
    isle = islands(o)
    uv = corner_uv(o)
    for i in np.unique(isle):
        f = isle == i
        c = uv[f].reshape(-1, 2).mean(0)
        uv[f] = c + (uv[f] - c) * weight[f].mean()
    o.data.uv_layers["UVMap"].data.foreach_set("uv", uv.ravel())


def shade(objs, others, distance=0.18, samples=64):
    """The occlusion of dense meshes at their own points ("ao"), with the others standing round them."""
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device, s.cycles.samples, s.cycles.use_denoising = beside.device(), samples, False
    if not s.world:
        s.world = bpy.data.worlds.new("w")
    s.world.light_settings.distance = distance
    s.render.bake.target = "VERTEX_COLORS"
    s.render.bake.use_selected_to_active = False
    show = set(objs) | set(others)
    for x in s.objects:
        if x.type == "MESH":
            x.hide_render = x not in show
    for o in objs:
        me = o.data
        if "ao" in me.attributes:
            me.attributes.remove(me.attributes["ao"])
        a = me.color_attributes.new("aoc", "FLOAT_COLOR", "POINT")
        me.color_attributes.active_color = a
        if not me.materials:
            m = bpy.data.materials.get("_plain") or bpy.data.materials.new("_plain")
            m.use_nodes = True
            me.materials.append(m)
        alone(o)
        bpy.ops.object.bake(type="AO")
        a = me.color_attributes["aoc"]
        c = np.empty(len(me.vertices) * 4, np.float32)
        a.data.foreach_get("color", c)
        me.color_attributes.remove(a)
        sew.keep(o, "ao", c.reshape(-1, 4)[:, 0])


def ring(o, axis, length):
    """The mesh is a closed ring: where it was cut runs round it along `axis`, `length` in all, and begins again at its seam."""
    o["ring"] = [float(axis), float(length)]


def unrolled(cut, piece, rings):
    """Corners' cuts (faces, 3, 3) with every face across a ring's seam all on one side of it: past the end, not halfway back."""
    cut = cut.copy()
    for k, (axis, length) in rings.items():
        x = cut[..., int(axis)]
        x += length * ((piece == k)[:, None] & (x < x.max(1, keepdims=True) - length / 2))
    return cut


def write(path, lo, hi, key):
    """What paint.py needs. `hi`: dense meshes, `key`: how a texel finds its point: "cut" (cloth) or "co" (rigid things)."""
    me = lo.data
    me.calc_tangents(uvmap="UVMap")
    n = len(me.loops)
    get = lambda name, k: (lambda a: (me.loops.foreach_get(name, a), a.reshape(-1, 3, k) if k > 1 else a.reshape(-1, 3))[1])(np.empty(n * k, np.float32))
    index = np.empty(n, np.int32)
    me.loops.foreach_get("vertex_index", index)
    co = sew.points(lo)
    out = dict(co=co[index].reshape(-1, 3, 3), normal=get("normal", 3), tangent=get("tangent", 3), sign=get("bitangent_sign", 1)[:, 0], uv=corner_uv(lo))
    for name in ("cut", "inner", "piece"):
        if name in me.attributes:
            v = sew.points(lo, name) if name == "cut" else number(lo, name)
            out[name] = v[index].reshape(-1, 3, 3) if name == "cut" else v[index].reshape(-1, 3)
    rings = {int(number(o, "piece")[0]): tuple(o["ring"]) for o in hi if "ring" in o}
    if rings:
        out["rings"] = np.array([(k, length) for k, (_, length) in rings.items()])      # (what is painted in whole turns asks: Sheet.round)
        out["cut"] = unrolled(out["cut"], np.round(out["piece"].mean(1)).astype(int), rings)
    dense = {k: [] for k in ("co", "normal", "cut", "inner", "piece", "ao", "crest")}
    for o in hi:
        m = len(o.data.vertices)
        dense["co"].append(sew.points(o))
        dense["normal"].append(normals(o))
        dense["cut"].append(sew.points(o, "cut"))
        for k in ("inner", "piece", "ao", "crest"):
            dense[k].append(number(o, k) if k in o.data.attributes else np.zeros(m))
        if "ring" in o:                                                  # (its beginning once more, past its end)
            axis, length = int(o["ring"][0]), o["ring"][1]
            x = dense["cut"][-1][:, axis]
            again = x < x.min() + 0.08 * length
            for v in dense.values():
                v[-1] = np.concatenate([v[-1], v[-1][again]])
            dense["cut"][-1][m:, axis] += length
    for k, v in dense.items():
        out["hi_" + k] = np.concatenate(v).astype(np.float32)
    me.free_tangents()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    np.savez(path, key=key, layout=str(lo["layout"]), **{k: np.asarray(v, np.float32) for k, v in out.items()})
    print("WROTE", os.path.basename(path), f"{len(me.polygons)} triangles from {len(out['hi_co'])} dense points", flush=True)


def weigh(o, weights):
    """{bone: value per vertex}: the four strongest a vertex, summing to one."""
    names = list(weights)
    w = np.stack([weights[n] for n in names], 1)
    np.put_along_axis(w, np.argsort(w, 1, kind="stable")[:, :-4], 0, 1)
    w /= np.maximum(w.sum(1, keepdims=True), 1e-9)
    o.vertex_groups.clear()
    for k, n in enumerate(names):
        ids = np.nonzero(w[:, k] > 0.003)[0]
        if len(ids):
            g = o.vertex_groups.new(name=n)
            for i in ids:
                g.add([int(i)], float(w[i, k]), "REPLACE")


def split_off(o, name, value):
    """The part of a mesh whose vertices carry `value` under `name`, as an object of its own (same map, same weights)."""
    c = copy(o, "_part")
    for x, keep_it in ((c, True), (o, False)):
        mine = np.abs(number(x, name) - value) < 0.5
        bm = bmesh.new()
        bm.from_mesh(x.data)
        bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if mine[v.index] != keep_it], context="VERTS")
        bm.to_mesh(x.data)
        bm.free()
    return c


def store(folder, item, objs):
    """An item's game meshes as <folder>/items/<item>.blend, named after the game's parts ({part: object})."""
    os.makedirs(os.path.join(folder, "items"), exist_ok=True)
    for name, o in objs.items():
        o.name = o.data.name = name
        assert o.name == name, f"{name} is taken"
    bpy.data.libraries.write(os.path.join(folder, "items", item + ".blend"), set(objs.values()), fake_user=True)
    for o in objs.values():
        o.name = o.data.name = "_stored"
