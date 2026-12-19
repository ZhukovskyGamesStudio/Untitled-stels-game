"""From dense sculpts to game meshes: budgets, UVs, baked maps, the audit of the result.

Every piece of the figure is sculpted dense (humanlib.sdf), painted on its vertices, cut to a triangle budget and laid
out in a texture atlas; the dense sculpt is then baked onto the cut mesh — a tangent-space normal map (folds, lids,
knuckles the triangles no longer hold), the painted colour, ambient occlusion and smoothness. The game lights the
figure with real per-pixel normals instead of the old per-vertex ones.
"""
import math
import os

import bmesh
import bpy
import numpy as np

from . import sdf


class Piece:
    """One sculpted piece: its dense mesh, its game mesh, the part it belongs to (the renderer in the game) and the
    atlas it is baked into."""
    def __init__(self, name, part, atlas, hi, tris, bones, keep=None, texel=1.0, sides=None, ray=None, fine=None, angle=66.0):
        self.name, self.part, self.atlas, self.hi, self.tris, self.bones = name, part, atlas, hi, tris, bones
        self.keep, self.texel, self.lo, self.sides = keep, texel, None, sides
        self.ray = ray                  # how far the bake looks for the sculpt from the game mesh (fingers: less than the gap between them)
        self.slot = None                # the wardrobe slot of an item's piece (None: the body); the game part is "<part>.<slot>"
        self.own_uv = False             # its UVs are its own (hair cards on the strand texture): not unwrapped, packed or baked
        self.angle = angle              # the unwrap's angle between faces of one island (a curled finger folds onto itself at 66°)
        self.placed = False             # it stands on the figure already (his skin, his eyes: humanlib/skin.py), not on the mannequin
        self.ao_alone = False           # its occlusion from itself only (an eyeball: the socket and lids round it darkened the white)
        self.fine = fine                # nearer passes over the first (one reach or several, far to near): where one finds the sculpt it wins


# --------------------------------------------------------------------------- painting

def paint(obj, rgb, smooth):
    """Vertex colours of a dense mesh: `Col` (albedo, linear) and `Gloss` (smoothness in every channel)."""
    me = obj.data
    n = len(me.vertices)
    rgb = np.clip(np.broadcast_to(np.asarray(rgb, float), (n, 3)), 0, 1)
    smooth = np.clip(np.broadcast_to(np.asarray(smooth, float), (n,)), 0, 1)
    for name, data in (("Col", np.concatenate([rgb, np.ones((n, 1))], 1)), ("Gloss", np.concatenate([np.repeat(smooth[:, None], 3, 1), np.ones((n, 1))], 1))):
        attr = me.color_attributes.get(name) or me.color_attributes.new(name, "FLOAT_COLOR", "POINT")
        attr.data.foreach_set("color", data.astype(np.float32).ravel())


def paint_attribute(obj, name, rgb):
    """A colour attribute of its own on a dense mesh (masks baked by bake(extra=…)), RGB per vertex."""
    me = obj.data
    n = len(me.vertices)
    rgb = np.clip(np.broadcast_to(np.asarray(rgb, float), (n, 3)), 0, 1)
    attr = me.color_attributes.get(name) or me.color_attributes.new(name, "FLOAT_COLOR", "POINT")
    attr.data.foreach_set("color", np.concatenate([rgb, np.ones((n, 1))], 1).astype(np.float32).ravel())


def normals_of(obj):
    n = np.empty(len(obj.data.vertices) * 3)
    obj.data.vertices.foreach_get("normal", n)
    return n.reshape(-1, 3)


def noise(p, scale, seed=0):
    """Cheap smooth value noise in 0..1 (sums of sines: enough for mottling)."""
    q = np.asarray(p, float) * scale
    s = seed * 1.7
    v = np.sin(q[:, 0] * 1.0 + 1.3 * np.sin(q[:, 1] * 1.3 + s) + s) + np.sin(q[:, 1] * 1.1 + 1.2 * np.sin(q[:, 2] * 0.9 + 2 * s))
    v += np.sin(q[:, 2] * 1.2 + 1.4 * np.sin(q[:, 0] * 0.8 + 3 * s) + 0.5)
    return np.clip(v / 6 + 0.5, 0, 1)


def speckle(p, scale, density, seed=0):
    """0..1 dots (freckles, stubble): a hash of the cell a point is in."""
    q = np.floor(np.asarray(p, float) * scale).astype(np.int64)
    h = (q[:, 0] * 73856093) ^ (q[:, 1] * 19349663) ^ (q[:, 2] * 83492791) ^ (seed * 2654435761)
    return ((h % 1000) / 1000.0 < density).astype(float)


# --------------------------------------------------------------------------- the game mesh

def _apply(obj, name):
    bpy.context.view_layer.objects.active = obj
    for o in bpy.context.scene.objects:
        o.select_set(o == obj)
    bpy.ops.object.modifier_apply(modifier=name)


def lowpoly(piece):
    """The game mesh of a dense sculpt: collapsed to its triangle budget (`keep(points) -> 0..1` holds triangles where
    they matter: a face rather than a scalp), triangulated, smooth."""
    hi = piece.hi
    lo = hi.copy()
    lo.data = hi.data.copy()
    lo.name = piece.name + "_lo"
    bpy.context.collection.objects.link(lo)
    for a in list(lo.data.color_attributes):
        lo.data.color_attributes.remove(a)
    n = sdf.tri_count(lo)
    if n > piece.tris:
        dec = lo.modifiers.new("dec", "DECIMATE")
        dec.ratio = piece.tris / n
        dec.use_collapse_triangulate = True
        if piece.keep is not None:
            group = lo.vertex_groups.new(name="keep")
            w = np.clip(piece.keep(sdf.points_of(lo)), 0, 0.95)
            for i, x in enumerate(w):
                if x > 0.01:
                    group.add([i], float(x), "REPLACE")
            dec.vertex_group = "keep"
            dec.invert_vertex_group = True
            dec.vertex_group_factor = 1.0
        _apply(lo, "dec")
        if "keep" in lo.vertex_groups:
            lo.vertex_groups.remove(lo.vertex_groups["keep"])
    bm = bmesh.new()
    bm.from_mesh(lo.data)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges)
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(lo.data)
    bm.free()
    lo.data.polygons.foreach_set("use_smooth", [True] * len(lo.data.polygons))
    piece.lo = lo
    return lo


def unwrap(piece, angle=None):
    """UVs of a game mesh: islands by the angle between faces, sized by their area on the body times the piece's texel
    weight — one density across the pieces of an atlas. (Each piece's own unwrap fills its own unit square: packed as
    they came, two eyeballs took most of the skin atlas and the face got 120 pixels of it.)"""
    lo = piece.lo
    bpy.ops.object.select_all(action="DESELECT")
    lo.select_set(True)
    bpy.context.view_layer.objects.active = lo
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle or piece.angle), island_margin=0.003, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    me = lo.data
    uv = me.uv_layers.active.data
    co = np.empty(len(uv) * 2)
    uv.foreach_get("uv", co)
    co = co.reshape(-1, 2)
    v = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", v)
    v = v.reshape(-1, 3)
    world, flat = 0.0, 0.0
    for poly in me.polygons:
        loops = list(poly.loop_indices)
        a = [v[me.loops[i].vertex_index] for i in loops]
        u = [co[i] for i in loops]
        for k in range(1, len(loops) - 1):
            world += 0.5 * np.linalg.norm(np.cross(a[k] - a[0], a[k + 1] - a[0]))
            e1, e2 = u[k] - u[0], u[k + 1] - u[0]
            flat += 0.5 * abs(e1[0] * e2[1] - e1[1] * e2[0])
    scale = piece.texel * math.sqrt(world / max(flat, 1e-12))         # UV units per metre: the same for every piece (times its weight)
    uv.foreach_set("uv", (co * scale).ravel())


def pack(pieces, size, gap=16.0):
    """Packs the islands of several game meshes into one square of size texels, `gap` texels apart (the bake's margins,
    6 texels, must not reach a neighbour): the meshes are joined for the packing and split again. Many small islands
    with a wide gap shrink to nothing (a hand's fingers in a 512 atlas baked no texel at all): mind the fill."""
    margin = gap / size
    los = [p.lo for p in pieces]
    counts = [len(o.data.loops) for o in los]
    # (pack_islands works on the edit mesh of all selected objects at once)
    bpy.ops.object.select_all(action="DESELECT")
    for o in los:
        o.select_set(True)
    bpy.context.view_layer.objects.active = los[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=margin, scale=True)   # (a fraction of the square, not of the islands)
    bpy.ops.object.mode_set(mode="OBJECT")
    # (a lone mesh's islands came out of the square: whatever the packer did, everything is fitted into it, margins kept)
    uvs = []
    for o in los:
        co = np.empty(len(o.data.uv_layers.active.data) * 2)
        o.data.uv_layers.active.data.foreach_get("uv", co)
        uvs.append(co.reshape(-1, 2))
    allc = np.concatenate(uvs)
    lo_, hi_ = allc.min(0), allc.max(0)
    if lo_.min() < margin * 0.5 - 1e-6 or hi_.max() > 1 - margin * 0.5 + 1e-6:
        k = (1 - 2 * margin) / max((hi_ - lo_).max(), 1e-9)
        for o, co in zip(los, uvs):
            o.data.uv_layers.active.data.foreach_set("uv", ((co - lo_) * k + margin).ravel())
    return counts


# --------------------------------------------------------------------------- baking

def _image(name, size, data=False, colour=(0, 0, 0, 1)):
    img = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False)
    img.generated_color = colour
    if data:
        img.colorspace_settings.name = "Non-Color"
    return img


def _bake_material(img):
    mat = bpy.data.materials.new("_bake_target")
    mat.use_nodes = True
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    mat.node_tree.nodes.active = node
    return mat, node


def _emit_material(attribute):
    mat = bpy.data.materials.new("_emit_" + attribute)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    col = nt.nodes.new("ShaderNodeVertexColor")
    col.layer_name = attribute
    em = nt.nodes.new("ShaderNodeEmission")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(col.outputs["Color"], em.inputs["Color"])
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return mat


def bake(pieces, size, path, name, ray=0.012, ao_samples=24, margin=6, extra=()):
    """Bakes every piece's dense sculpt onto its game mesh into one atlas and writes <path>/<name>_base.png (the painted
    colour with a share of the occlusion in it), _normal.png (tangent space, OpenGL) and _mask.png (G occlusion,
    A smoothness: URP's metallic-gloss and occlusion maps in one). `extra`: more colour attributes of the sculpts, each
    baked as it is into <name>_<attribute in lower case>.png (the skin's paint masks; a piece without it bakes black)."""
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.use_denoising = False
    bk = s.render.bake
    bk.use_selected_to_active = True
    bk.use_cage = False
    bk.cage_extrusion = ray
    bk.max_ray_distance = ray * 2
    # the margin a piece's bake spills over its islands' edges: less than half the gap the packing leaves (16 texels, see
    # pack), or a piece baked later paints over its neighbour (an eye's margin coloured a cheek grey beside the nose)
    bk.margin = margin
    bk.margin_type = "EXTEND"
    bk.use_clear = False
    bk.normal_space = "TANGENT"
    imgs = {"normal": _image(name + "_normal", size, True, (0.5, 0.5, 1, 1)), "col": _image(name + "_col", size, False, (0.5, 0.5, 0.5, 1)),
            "ao": _image(name + "_ao", size, True, (1, 1, 1, 1)), "gloss": _image(name + "_gloss", size, True, (0.3, 0.3, 0.3, 1))}
    for a in extra:
        imgs[a] = _image(name + "_" + a.lower(), size, True, (0, 0, 0, 1))
    target, node = _bake_material(imgs["normal"])
    emit_col, emit_gloss = _emit_material("Col"), _emit_material("Gloss")
    emit_extra = {a: _emit_material(a) for a in extra}
    los = [p.lo for p in pieces]
    for o in los:
        o.data.materials.clear()
        o.data.materials.append(target)
        # the game mesh only says where the pixels are: it must not shade the sculpt — where it lies a fraction of a
        # millimetre outside it, the occlusion rays from the sculpt hit it at once (dark triangles by the nose)
        o.visible_diffuse = o.visible_glossy = o.visible_shadow = o.visible_transmission = o.visible_volume_scatter = False
    plain = bpy.data.materials.new("_plain")
    his = [h for p in pieces for h in (p.hi if isinstance(p.hi, (list, tuple)) else [p.hi])]
    # each piece's own passes one after another (the next piece then lays its margin over this one's, as before): the far
    # pass, then the near one over it — where the near one finds the sculpt it wins
    fines = lambda p: list(p.fine) if isinstance(p.fine, (list, tuple)) else ([p.fine] if p.fine else [])
    passes = [(p, r) for p in pieces for r in [p.ray or ray] + fines(p)]
    # everything else in the scene (hair cards, the brows of hairs) is no sculpt: its occlusion baked into the skin
    # was a hair-shaped shadow painted on the forehead under every style
    others = [o for o in s.objects if o.type == "MESH" and o not in los and o not in his and not o.hide_render]
    for o in others:
        o.hide_render = True
    for p, reach in passes:
        srcs = p.hi if isinstance(p.hi, (list, tuple)) else [p.hi]
        bk.cage_extrusion = reach
        bk.max_ray_distance = reach * 2
        for o in los:
            o.hide_render = o is not p.lo                      # the other game meshes neither catch nor block rays
        for kind, mat, samples in [("normal", plain, 1), ("col", emit_col, 1), ("gloss", emit_gloss, 1), ("ao", plain, ao_samples)] + [(a, m, 1) for a, m in emit_extra.items()]:
            node.image = imgs[kind]
            s.cycles.samples = samples
            for h in his:
                h.data.materials.clear()
                h.data.materials.append(mat)
                h.hide_render = (h not in srcs) if (kind != "ao" or p.ao_alone) else False   # occlusion sees every sculpt; the rest only its own
            bpy.ops.object.select_all(action="DESELECT")
            for h in srcs:
                h.hide_render = False
                h.select_set(True)
            p.lo.select_set(True)
            bpy.context.view_layer.objects.active = p.lo
            bpy.ops.object.bake(type={"normal": "NORMAL", "ao": "AO"}.get(kind, "EMIT"))
    for o in los:
        o.hide_render = False
        o.data.materials.clear()
    for o in others:
        o.hide_render = False

    def px(img):
        a = np.empty(size * size * 4, np.float32)
        img.pixels.foreach_get(a)
        return a.reshape(size, size, 4)
    col, ao, gloss, nrm = px(imgs["col"]), px(imgs["ao"]), px(imgs["gloss"]), px(imgs["normal"])
    occ = np.clip(ao[..., 0:1], 0, 1)
    base = col.copy()
    base[..., :3] = np.clip(col[..., :3] * (0.55 + 0.45 * occ ** 0.8), 0, 1)        # crevices stay dark under any light and any style's filter
    base[..., 3] = 1
    mask = np.zeros_like(col)
    mask[..., 1] = occ[..., 0]
    mask[..., 3] = gloss[..., 0]
    os.makedirs(path, exist_ok=True)
    out = {}
    for suffix, data, is_data, alpha in (("base", base, False, False), ("normal", nrm, True, False), ("mask", mask, True, True)):
        img = bpy.data.images.new(f"{name}_{suffix}_out", size, size, alpha=alpha)
        if is_data:
            img.colorspace_settings.name = "Non-Color"
        if not alpha:
            data = data.copy()
            data[..., 3] = 1
        img.pixels.foreach_set(data.ravel())
        img.filepath_raw = os.path.join(path, f"{name}_{suffix}.png")
        img.file_format = "PNG"
        img.save()
        out[suffix] = img
    for a in extra:
        data = px(imgs[a]).copy()
        data[..., 3] = 1
        img = bpy.data.images.new(f"{name}_{a.lower()}_out", size, size, alpha=False)
        img.colorspace_settings.name = "Non-Color"
        img.pixels.foreach_set(data.ravel())
        img.filepath_raw = os.path.join(path, f"{name}_{a.lower()}.png")
        img.file_format = "PNG"
        img.save()
        out[a.lower()] = img
    for img in imgs.values():
        bpy.data.images.remove(img)
    for m in (target, emit_col, emit_gloss, plain, *emit_extra.values()):
        bpy.data.materials.remove(m)
    return out


# --------------------------------------------------------------------------- weights

def weights(points, bones, allowed, radius, power=5.0, gate=0.02):
    """Skin weights of points by the distance to the allowed bones' segments, each measured in the bone's own radius
    (a thigh reaches further than a finger); a bone of one side has no say on the other side of the body. Returns
    {bone: (N,) weights} of the four strongest bones per point, normalised."""
    names = list(allowed)
    w = np.zeros((len(points), len(names)))
    for i, name in enumerate(names):
        a, b = bones[name]
        d, _ = sdf.seg_dist(points, a, b)
        v = 1.0 / np.maximum(d / radius.get(name.split(".")[0], 0.08), 0.05) ** power
        if name.endswith(".L"):
            v *= np.clip(points[:, 0] / gate * 0.5 + 0.5, 0, 1)
        elif name.endswith(".R"):
            v *= np.clip(-points[:, 0] / gate * 0.5 + 0.5, 0, 1)
        w[:, i] = v
    if len(names) > 4:
        cut = np.sort(w, axis=1)[:, -4][:, None]
        w = np.where(w >= cut, w, 0.0)
    w /= np.maximum(w.sum(1, keepdims=True), 1e-12)
    w[w < 0.02] = 0.0
    w /= np.maximum(w.sum(1, keepdims=True), 1e-12)
    return {n: w[:, i] for i, n in enumerate(names)}


def assign(obj, wts):
    for name, w in wts.items():
        g = obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)
        for i in np.nonzero(w > 0)[0]:
            g.add([int(i)], float(w[i]), "REPLACE")


# --------------------------------------------------------------------------- the audit

def audit_report(obj, open_ok=False):
    """Topology and weights of a game mesh in three kinds (TZ 12.2): `hard` — what breaks a closed game mesh (edges
    shared by three faces, holes where none are allowed, faces with no area, closed shells turned inside out, loose vertices, vertices without weights
    or with more than four, faces whose winding disagrees with their neighbour's); `warn` — what looks bad but may be
    meant (slivers, poles, folded edges, UVs outside the atlas, sharp jumps of the normal, a triangle far bigger or
    smaller than its neighbours); `metrics` — counts to compare builds by. `open_ok`: open edges are allowed (hair
    cards, strips)."""
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.normal_update()
    tris = sum(len(f.verts) - 2 for f in bm.faces)
    nonman = sum(1 for e in bm.edges if not e.is_manifold and not e.is_boundary)
    rim = sum(1 for e in bm.edges if e.is_boundary)
    zero = sum(1 for f in bm.faces if f.calc_area() < 1e-10)
    loose = sum(1 for v in bm.verts if not v.link_faces)
    winding = sum(1 for e in bm.edges if e.is_manifold and not e.is_contiguous)
    slivers = 0
    for f in bm.faces:
        ls = sorted(e.calc_length() for e in f.edges)
        if ls[0] > 0 and f.calc_area() / (ls[-1] ** 2) < 0.02:
            slivers += 1
    poles = sum(1 for v in bm.verts if len(v.link_edges) > 9)
    flipped = sum(1 for e in bm.edges if e.is_manifold and e.calc_face_angle(0.0) > math.radians(170))
    sharp = sum(1 for e in bm.edges if e.is_manifold and math.radians(90) < e.calc_face_angle(0.0) <= math.radians(170))
    density = 0
    for e in bm.edges:
        if e.is_manifold:
            a, b = (f.calc_area() for f in e.link_faces)
            if min(a, b) > 0 and max(a, b) / min(a, b) > 12:
                density += 1
    components = inside_out = 0
    seen = set()
    for v in bm.verts:
        if v.index in seen:
            continue
        components += 1
        stack = [v]
        shell, shut = set(), True
        seen.add(v.index)
        while stack:
            x = stack.pop()
            shell.update(x.link_faces)
            for e in x.link_edges:
                shut &= e.is_manifold
                o = e.other_vert(x)
                if o.index not in seen:
                    seen.add(o.index)
                    stack.append(o)
        if shut and sum((f.calc_center_median() - v.co).dot(f.normal) * f.calc_area() for f in shell) < -1e-9:
            inside_out += 1                              # (Blender shows both sides of a face, the game only its front)
    area = sum(f.calc_area() for f in bm.faces)
    nverts = len(bm.verts)
    bm.free()
    unweighted = heavy = 0
    infl = [0] * 6
    if obj.vertex_groups:
        for v in me.vertices:
            n = sum(1 for g in v.groups if g.weight > 1e-4)
            unweighted += n == 0
            heavy += n > 4
            infl[min(n, 5)] += 1
    uv_out = 0
    if me.uv_layers.active:
        co = np.empty(len(me.uv_layers.active.data) * 2)
        me.uv_layers.active.data.foreach_get("uv", co)
        uv_out = int(((co < -1e-4) | (co > 1 + 1e-4)).sum())
    hard = dict(non_manifold=nonman, open_edges=0 if open_ok else rim, zero_area=zero, loose=loose, unweighted=unweighted,
                over_four=heavy, winding=winding, inside_out=inside_out)
    warn = dict(slivers=slivers, poles=poles, folded=flipped, uv_outside=uv_out, sharp_normals=sharp, density_jumps=density)
    metrics = dict(verts=nverts, tris=tris, sliver_share=round(100.0 * slivers / max(1, tris), 2), poles=poles, boundary_edges=rim,
                   components=components, area=round(area, 5), influences={str(k): infl[k] for k in range(6)})
    return dict(hard=hard, warn=warn, metrics=metrics, errors=sum(hard.values()))


def audit(obj, label=None, open_ok=False):
    """Topology of a game mesh, printed as one TOPO line (audit_report); returns the number of hard errors. Every line
    is also kept in AUDITS for the build's report (human.py writes it next to the model)."""
    r = audit_report(obj, open_ok)
    h, w, m = r["hard"], r["warn"], r["metrics"]
    AUDITS[label or obj.name] = r
    print(f"TOPO {label or obj.name}: {m['tris']} tris, {m['verts']} verts | non-manifold {h['non_manifold']}, open edges {m['boundary_edges']}, "
          f"zero-area {h['zero_area']}, loose {h['loose']}, winding {h['winding']}, inside out {h['inside_out']} | slivers {w['slivers']} ({m['sliver_share']:.1f}%), "
          f"poles>9 {w['poles']}, folded {w['folded']}, sharp {w['sharp_normals']}, density {w['density_jumps']} | "
          f"unweighted {h['unweighted']}, >4 bones {h['over_four']}, uv outside {w['uv_outside']}" + ("  <-- ERRORS" if r["errors"] else ""))
    return r["errors"]


AUDITS = {}             # every audited part's report this run: {name: audit_report}
CLEANS = {}             # every clean()'s before/after: {name: {...}}


def clean(obj):
    """Repairs what a collapse can leave — faces without area, edges shared by three faces, holes, loose vertices —
    until the mesh is closed and manifold: the faces round a bad edge go (a ring wider every few attempts) and the
    simple hole left is closed again."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    before = _mesh_stats(bm)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-7, edges=bm.edges)
    for attempt in range(14):
        wire = [e for e in bm.edges if not e.link_faces]
        if wire:
            bmesh.ops.delete(bm, geom=wire, context="EDGES")
        bad = [e for e in bm.edges if not e.is_manifold]            # (shared by three faces, or by one: a hole's rim)
        if not bad:
            break
        if attempt or any(not e.is_boundary for e in bad):
            verts = {v for e in bad for v in e.verts}
            for _ring in range(attempt // 3):
                verts |= {e.other_vert(v) for v in verts for e in v.link_edges}
            bmesh.ops.delete(bm, geom=list({f for v in verts for f in v.link_faces}), context="FACES")
            loose = [v for v in bm.verts if not v.link_faces]
            if loose:
                bmesh.ops.delete(bm, geom=loose, context="VERTS")
        rim = [e for e in bm.edges if e.is_boundary]
        if rim:
            bmesh.ops.holes_fill(bm, edges=rim, sides=0)
            rim = [e for e in bm.edges if e.is_boundary]
            if rim:
                bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=rim)
        big = [f for f in bm.faces if len(f.verts) > 3]
        if big:
            bmesh.ops.triangulate(bm, faces=big)
        bmesh.ops.dissolve_degenerate(bm, dist=1e-7, edges=bm.edges)
    bm.normal_update()
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    sdf.keep_biggest(obj, share=0.01)                              # (a repair can cut a crumb loose)
    # what the repair took (TZ 12.3): a repair that closes the mesh by deleting a stretch of its surface has failed
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    after = _mesh_stats(bm)
    bm.free()
    lost = 1.0 - after["area"] / max(before["area"], 1e-12)
    CLEANS[obj.name] = dict(before=before, after=after, area_lost=round(100 * lost, 3))
    print(f"CLEAN {obj.name}: faces {before['faces']} -> {after['faces']}, area {before['area']:.4f} -> {after['area']:.4f} m2 "
          f"({100 * lost:+.2f}% lost), parts {before['components']} -> {after['components']}, open edges {before['open']} -> {after['open']}"
          + ("  <-- SURFACE LOST" if lost > CLEAN_LOSS else ""))


def orient(bm):
    """Every face wound like its neighbours: the faces are grouped into patches that agree across every edge, and in each
    piece of the mesh the patches smaller than its biggest are turned over (a doubled shell's rim came out with a few
    faces facing in: their normals flipped the shading and the bake's rays). Returns how many faces were turned."""
    bm.faces.ensure_lookup_table()
    patch = {}
    sizes = []
    for f in bm.faces:
        if f in patch:
            continue
        k, todo = len(sizes), [f]
        patch[f] = k
        n = 0
        while todo:
            g = todo.pop()
            n += 1
            for e in g.edges:
                if not (e.is_manifold and e.is_contiguous):
                    continue
                for h in e.link_faces:
                    if h not in patch:
                        patch[h] = k
                        todo.append(h)
        sizes.append(n)
    if len(sizes) < 2:
        return 0
    # the pieces: patches joined across any manifold edge (a disagreeing edge too)
    root = list(range(len(sizes)))

    def find(i):
        while root[i] != i:
            root[i] = root[root[i]]
            i = root[i]
        return i
    for e in bm.edges:
        if e.is_manifold and not e.is_contiguous:
            a, b = (find(patch[f]) for f in e.link_faces)
            root[a] = b
    biggest = {}
    for k, n in enumerate(sizes):
        r = find(k)
        if n > sizes[biggest.get(r, k)]:
            biggest[r] = k
        biggest.setdefault(r, k)
    turn = [f for f in bm.faces if biggest[find(patch[f])] != patch[f]]
    if turn:
        bmesh.ops.reverse_faces(bm, faces=turn)
    return len(turn)


CLEAN_LOSS = 0.01       # a repair that takes more than this share of the surface away has failed (a hole was cut, not mended)


def _mesh_stats(bm):
    bm.verts.index_update()
    seen, parts = set(), 0
    for v in bm.verts:
        if v.index in seen or not v.link_faces:
            continue
        parts += 1
        stack = [v]
        seen.add(v.index)
        while stack:
            x = stack.pop()
            for e in x.link_edges:
                o = e.other_vert(x)
                if o.index not in seen:
                    seen.add(o.index)
                    stack.append(o)
    return dict(faces=len(bm.faces), area=float(sum(f.calc_area() for f in bm.faces)), components=parts,
                open=sum(1 for e in bm.edges if e.is_boundary))


def orient_like(lo, hi):
    """Turns every face of a game mesh the way the dense sculpt faces there (a repaired hole's faces come out either way,
    and recalc_face_normals has turned whole meshes inside out: the bake then reads the sculpt from within)."""
    from mathutils.bvhtree import BVHTree
    src = hi.data
    bvh = BVHTree.FromPolygons([v.co for v in src.vertices], [tuple(p.vertices) for p in src.polygons])
    normals = [p.normal.copy() for p in src.polygons]
    bm = bmesh.new()
    bm.from_mesh(lo.data)
    bm.normal_update()
    wrong = []
    for f in bm.faces:
        hit, n, index, _ = bvh.find_nearest(f.calc_center_median())
        if index is not None and f.normal.dot(normals[index]) < 0:
            wrong.append(f)
    if wrong:
        bmesh.ops.reverse_faces(bm, faces=wrong)
    # then the odd face out (in a crease the nearest sculpt face may look the other way): a face wound against two of
    # its three neighbours is turned, until none is left
    turned = len(wrong)
    for _ in range(12):
        odd = []
        for f in bm.faces:
            against = 0
            for l in f.loops:
                other = [x for x in l.edge.link_loops if x is not l]
                if len(other) == 1 and other[0].vert is l.vert:        # (two faces of a manifold edge run it in opposite directions)
                    against += 1
            if against >= 2:
                odd.append(f)
        if not odd:
            break
        bmesh.ops.reverse_faces(bm, faces=odd)
        turned += len(odd)
    # and a strip of them (each against one neighbour only: a thin doubled shell, where the nearest sculpt face of the
    # inner layer was the outer one's): every patch wound against its piece's biggest one is turned
    turned += orient(bm)
    bm.normal_update()
    bm.to_mesh(lo.data)
    bm.free()
    # and a whole closed piece inside out (a strap thinner than the distance to its own other side): its volume is negative
    comps = sdf.islands(lo)
    pts = sdf.points_of(lo)
    part = np.zeros(len(pts), np.int64)
    for k, c in enumerate(comps):
        part[c] = k
    volume = np.zeros(len(comps))
    for poly in lo.data.polygons:
        vs = [pts[i] for i in poly.vertices]
        for b_, c in zip(vs[1:], vs[2:]):               # (a fan: the cleaning leaves a quad now and then)
            volume[part[poly.vertices[0]]] += vs[0] @ np.cross(b_, c) / 6.0
    inside_out = {k for k in range(len(comps)) if volume[k] < 0}
    if inside_out:
        bm = bmesh.new()
        bm.from_mesh(lo.data)
        flip = [f for f in bm.faces if part[f.verts[0].index] in inside_out]
        bmesh.ops.reverse_faces(bm, faces=flip)
        bm.normal_update()
        bm.to_mesh(lo.data)
        bm.free()
        turned += len(flip)
    return turned
