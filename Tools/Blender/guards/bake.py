"""The guards' game meshes: the shapes of one group (guards/kit.py) joined into a mesh, unwrapped, and the dense shapes'
materials baked onto it: <name>_base (colour), _normal (tangent space, OpenGL), _mask (R metal, G occlusion, A smoothness —
URP's metallic-gloss and occlusion maps in one)."""
import itertools
import math
import os
import time

import bmesh
import bpy
import numpy as np
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree

from .kit import PARTS, principled

HIDDEN = .38                    # the texture share of a face nobody sees (the inside of a plate)


def join(name):
    """The group's game mesh as one object; per vertex its part, per face its texture weight."""
    vs, fs, part_of, uvs = [], [], [], []
    parts = [p for p in PARTS if p.group == name and p.lo]
    for i, p in enumerate(parts):
        k = len(vs)
        vs += [tuple(v) for v in p.lo[0]]
        fs += [tuple(a + k for a in f) for f in p.lo[1]]
        part_of += [i] * len(p.lo[0])
        uvs += p.uv if p.uv else [None] * len(p.lo[1])
    me = bpy.data.meshes.new(name)
    me.from_pydata(vs, [], fs)
    me.polygons.foreach_set("use_smooth", [True] * len(fs))
    me.set_sharp_from_angle(angle=math.radians(48))
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o, parts, np.array(part_of), uvs


def _alone(o):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


def seen(o, others, rays=26):
    """The share of the outside each face sees (0: hidden inside), the other meshes standing round it."""
    bms = bmesh.new()
    for x in [o, *others]:
        bms.from_mesh(x.data)
    tree = BVHTree.FromBMesh(bms)
    bms.free()
    g = math.pi * (3 - math.sqrt(5))
    dirs = [V((math.cos(g * i) * math.sqrt(1 - z * z), math.sin(g * i) * math.sqrt(1 - z * z), z)) for i in range(rays) for z in [1 - 2 * (i + .5) / rays]]
    out = np.zeros(len(o.data.polygons))
    for p in o.data.polygons:
        spots = [p.center] + [p.center.lerp(o.data.vertices[v].co, .7) for v in p.vertices]
        n = 0
        for d in dirs:
            if d.dot(p.normal) > .08:
                n += any(tree.ray_cast(s + p.normal * .0012, d, 1.2)[0] is None for s in spots)
        out[p.index] = n / (rays / 2)
    return out


def unwrap(o, parts, part_of, uvs, size, others, shape="CONCAVE", share=None):
    """An even unwrap: tubes unrolled as they are, the rest by smart projection; then every island scaled by its part's
    texture weight (and by `share`, a number a face: its area's mean), the hidden ones shrunk, and all packed."""
    me = o.data
    layer = me.uv_layers.new(name="UV")
    me.uv_layers.active, layer.active_render = layer, True      # (the mesh may bring map coordinates of its own)
    _alone(o)
    me.polygons.foreach_set("select", [u is None for u in uvs])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="FACE")
    bpy.ops.uv.smart_project(angle_limit=math.radians(58), island_margin=0, area_weight=.4, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    layer = me.uv_layers["UV"]
    uv = np.empty(len(me.loops) * 2)
    layer.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 3, 2)
    for f, u in enumerate(uvs):
        if u is not None:
            uv[f] = u
    # islands: faces that share an edge at the same place of the map
    parent = list(range(len(uv)))

    def root(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    edges = {}
    for p in me.polygons:
        for k in range(3):
            a, b = p.vertices[k], p.vertices[(k + 1) % 3]
            ua, ub = uv[p.index][k], uv[p.index][(k + 1) % 3]
            key = (min(a, b), max(a, b))
            here = (tuple(np.round(ua if a < b else ub, 5)), tuple(np.round(ub if a < b else ua, 5)))
            for g, there in edges.setdefault(key, []):
                if there == here:
                    parent[root(p.index)] = root(g)
            edges[key].append((p.index, here))
    isle = np.array([root(f) for f in range(len(uv))])
    print("UV projected", flush=True)
    look = seen(o, others)
    print("UV seen", flush=True)
    area = np.empty(len(uv))
    me.polygons.foreach_get("area", area)
    weight = np.array([parts[part_of[p.vertices[0]]].texel for p in me.polygons])
    for i in np.unique(isle):
        f = np.nonzero(isle == i)[0]
        u = uv[f]
        flat = np.abs((u[:, 1, 0] - u[:, 0, 0]) * (u[:, 2, 1] - u[:, 0, 1]) - (u[:, 2, 0] - u[:, 0, 0]) * (u[:, 1, 1] - u[:, 0, 1])).sum() / 2
        k = math.sqrt(area[f].sum() / max(flat, 1e-12)) * weight[f[0]]
        if (look[f] * area[f]).sum() / max(area[f].sum(), 1e-12) < .02:
            k *= HIDDEN
        elif share is not None:
            k *= (share[f] * area[f]).sum() / max(area[f].sum(), 1e-12)
        uv[f] = (u - u.reshape(-1, 2).mean(0)) * k
    layer.data.foreach_set("uv", uv.ravel())
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="ANY", scale=True, margin_method="FRACTION", margin=5 / size, shape_method=shape)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers["UV"].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 3, 2)
    fill = np.abs((uv[:, 1, 0] - uv[:, 0, 0]) * (uv[:, 2, 1] - uv[:, 0, 1]) - (uv[:, 2, 0] - uv[:, 0, 0]) * (uv[:, 1, 1] - uv[:, 0, 1])).sum() / 2
    print(f"UNWRAP {o.name}: {len(np.unique(isle))} islands, {fill:.0%} filled, {math.sqrt(fill / area.sum()) * size / 1000:.2f} px/mm, hidden faces {(look < .02).mean():.0%}", flush=True)


def dense(name):
    """A group's dense shapes as one object (the renderer bakes one source a pass: hundreds of small ones took minutes)."""
    his = [p.hi for p in PARTS if p.group == name]
    bpy.ops.object.select_all(action="DESELECT")
    for h in his:
        h.select_set(True)
    first = next(h for h in his if h.type == "MESH")
    bpy.context.view_layer.objects.active = first
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.join()
    first.name = name + "_dense"
    return first


EVEN = False                    # the rays start at the reach off every face, its corners too (boxes, plates); else off every vertex: less at a corner


def _cage(o, parts, part_of):
    """The mesh the baking rays start from: every vertex moved out by its part's reach."""
    c = o.copy()
    c.data = o.data.copy()
    c.name = o.name + "_cage"
    bpy.context.scene.collection.objects.link(c)
    n = np.empty(len(c.data.vertices) * 3)
    c.data.vertices.foreach_get("normal", n)
    co = np.empty_like(n)
    c.data.vertices.foreach_get("co", co)
    reach = np.array([parts[i].reach for i in part_of])
    if EVEN:
        way, least = n.reshape(-1, 3), np.ones(len(reach))
        for p in c.data.polygons:
            for v in p.vertices:
                least[v] = min(least[v], way[v] @ np.array(p.normal))
        reach = reach / np.maximum(least, .4)
    c.data.vertices.foreach_set("co", (co.reshape(-1, 3) + n.reshape(-1, 3) * reach[:, None]).ravel())
    c.data.update()
    c.hide_render = True
    return c


def _image(name, size, colour):
    img = bpy.data.images.new(name, size, size, alpha=True, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(np.tile(np.array(colour, np.float32), size * size))
    return img


def _pixels(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)


def _emitting(materials, wire_up):
    """Every material's output turned to an emission wired by `wire_up`; returns how to undo it."""
    undo = []
    for m in materials:
        t = m.node_tree
        out = next(n for n in t.nodes if n.type == "OUTPUT_MATERIAL")
        before = out.inputs["Surface"].links[0].from_socket
        e = t.nodes.new("ShaderNodeEmission")
        made = [e] + wire_up(t, principled(m), e.inputs["Color"])
        t.links.new(e.outputs[0], out.inputs["Surface"])
        undo.append((t, out, before, made))

    def back():
        for t, out, before, made in undo:
            for n in made:
                t.nodes.remove(n)
            t.links.new(before, out.inputs["Surface"])
    return back


def _wire(t, source, into):
    if source.links:
        t.links.new(source.links[0].from_socket, into)
    else:
        v = source.default_value
        into.default_value = v if hasattr(into.default_value, "__len__") == hasattr(v, "__len__") else (v, v, v, 1)


def _colour(t, b, into):
    _wire(t, b.inputs["Base Color"], into)
    return []


def _metal_rough(t, b, into):
    c = t.nodes.new("ShaderNodeCombineColor")
    _wire(t, b.inputs["Metallic"], c.inputs[0])
    _wire(t, b.inputs["Roughness"], c.inputs[1])
    t.links.new(c.outputs[0], into)
    return [c]


def device():
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    pr = bpy.context.preferences.addons["cycles"].preferences
    try:
        pr.compute_device_type = "OPTIX"
        pr.get_devices()
        for d in pr.devices:
            d.use = d.type == "OPTIX"
        s.cycles.device = "GPU" if any(d.use for d in pr.devices) else "CPU"
    except TypeError:
        s.cycles.device = "CPU"
    s.cycles.use_denoising = False


def bake(o, parts, part_of, source, size, path, name, quick):
    """Bakes `source`, the group's dense object, onto the game mesh o; whatever else stands in the scene darkens it."""
    s = bpy.context.scene
    device()
    if not s.world:
        s.world = bpy.data.worlds.new("w")
    s.world.light_settings.distance = .22
    target = bpy.data.materials.new("_target")
    target.use_nodes = True
    node = target.node_tree.nodes.new("ShaderNodeTexImage")
    target.node_tree.nodes.active = node
    o.data.materials.clear()
    o.data.materials.append(target)
    cage = _cage(o, parts, part_of)
    bk = s.render.bake
    bk.use_selected_to_active, bk.use_cage, bk.cage_object = True, True, cage
    bk.margin, bk.margin_type, bk.use_clear, bk.normal_space = 0, "EXTEND", False, "TANGENT"
    mats = {m.material for m in source.material_slots}
    # how deep a ray looks: a short way (through a tear in a cloth it would find the dark inside), and a long one for the
    # few parts with a deep relief
    depths = {"near": .015, "far": .05}
    got = {}
    for (kind, samples), depth in itertools.product((("normal", 4 if quick else 12), ("colour", 4 if quick else 16), ("metal", 4 if quick else 12), ("ao", 16 if quick else 96)), depths):
        t = time.time()
        bk.max_ray_distance = depths[depth]
        img = _image(f"{name}_{kind}", size, (0, 0, 0, 0))
        node.image = img
        s.cycles.samples = samples
        back = _emitting(mats, _colour if kind == "colour" else _metal_rough) if kind in ("colour", "metal") else None
        _alone(o)
        source.select_set(True)
        bpy.ops.object.bake(type={"normal": "NORMAL", "ao": "AO"}.get(kind, "EMIT"))
        if back:
            back()
        got[kind, depth] = _pixels(img)
        bpy.data.images.remove(img)
        print(f"BAKE {name} {kind} {depth} {time.time() - t:.0f} s", flush=True)
    bpy.data.objects.remove(cage)
    o.data.materials.clear()
    deep = np.array([parts[part_of[p.vertices[0]]].reach > .0075 for p in o.data.polygons])
    return write(got, deep, o, size, path, name)


def _drawn(o, size):
    """The face each texel lies on, -1 beside them all."""
    uv = np.empty(len(o.data.loops) * 2)
    o.data.uv_layers["UV"].data.foreach_get("uv", uv)
    face = np.full((size, size), -1)
    for f, t in enumerate(uv.reshape(-1, 3, 2) * size - .5):
        x0, y0 = np.maximum(np.floor(t.min(0)).astype(int), 0)
        x1, y1 = np.minimum(np.ceil(t.max(0)).astype(int), size - 1)
        if x1 < x0 or y1 < y0:
            continue
        y, x = np.mgrid[y0:y1 + 1, x0:x1 + 1]
        d = (t[1, 0] - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[2, 0] - t[0, 0]) * (t[1, 1] - t[0, 1])
        if abs(d) < 1e-9:
            continue
        a = ((t[1, 0] - x) * (t[2, 1] - y) - (t[2, 0] - x) * (t[1, 1] - y)) / d
        b = ((t[2, 0] - x) * (t[0, 1] - y) - (t[0, 0] - x) * (t[2, 1] - y)) / d
        face[y0:y1 + 1, x0:x1 + 1][(a >= -.01) & (b >= -.01) & (a + b <= 1.01)] = f
    return face


SPREAD = 12                     # texels: how wide a miss is filled from round it, and the margin round every sheet


def _spread(a, good, turns):
    """The texels without a value filled from their neighbours: first the misses on the faces, then a margin round them."""
    a, good = a.copy(), good.copy()
    for _ in range(turns):
        if good.all():
            break
        total, count = np.zeros_like(a), np.zeros(good.shape)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            g = np.roll(good, (dy, dx), (0, 1))
            total += np.roll(a, (dy, dx), (0, 1)) * g[..., None]
            count += g
        new = ~good & (count > 0)
        a[new] = total[new] / count[new][:, None]
        good |= new
    return a


def write(got, deep, o, size, path, name, plain=None):
    """The maps of what was baked. `plain`: what lies where nothing is drawn (colour, metal, rough, ao, normal)."""
    face = _drawn(o, size)
    drawn = face >= 0
    far = (drawn & deep[face])[..., None]
    got = {k: np.where(far, got[k, "far"], got[k, "near"]) for k in ("normal", "colour", "metal", "ao")}
    hit = got["colour"][..., 3] > .5
    print(f"BAKE {name}: {(drawn & ~hit).sum() / drawn.sum():.1%} of the texels found no shape")
    data = np.concatenate([got["colour"][..., :3], got["metal"][..., :2], got["ao"][..., :1], got["normal"][..., :3]], -1)
    data = _spread(data, hit & (got["normal"][..., 3] > .5), SPREAD)
    if plain:
        data[np.abs(data).sum(-1) < 1e-6] = plain
    colour, metal, rough, ao, normal = data[..., :3], data[..., 3], data[..., 4], np.clip(data[..., 5], 0, 1), data[..., 6:9]
    n = normal * 2 - 1
    n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6)
    n[np.abs(data[..., 6:9]).sum(-1) < 1e-6] = (0, 0, 1)
    colour = np.clip(colour * (.6 + .4 * ao[..., None] ** .8), 0, 1)        # crevices stay dark under any lamp
    srgb = np.where(colour <= .0031308, colour * 12.92, 1.055 * np.maximum(colour, 1e-6) ** (1 / 2.4) - .055)
    one = np.ones((size, size, 1))
    maps = {"base": np.concatenate([srgb, one], -1), "normal": np.concatenate([n * .5 + .5, one], -1),
            "mask": np.stack([np.clip(metal, 0, 1), ao, np.zeros_like(ao), np.clip(1 - rough, 0, 1)], -1)}
    os.makedirs(path, exist_ok=True)
    out = {}
    for suffix, a in maps.items():
        img = bpy.data.images.new(f"{name}_{suffix}_out", size, size, alpha=suffix == "mask")
        img.colorspace_settings.name = "Non-Color"
        img.alpha_mode = "CHANNEL_PACKED"
        img.pixels.foreach_set(a.astype(np.float32).ravel())
        img.filepath_raw = os.path.join(path, f"{name}_{suffix}.png")
        img.file_format = "PNG"
        img.save()
        if suffix == "base":
            img.colorspace_settings.name = "sRGB"
        out[suffix] = img
    return out


def weigh(o, parts, part_of):
    """The mesh's weights: every vertex by its part's binding."""
    co = np.empty(len(o.data.vertices) * 3)
    o.data.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    groups = {}
    for i, p in enumerate(parts):
        ids = np.nonzero(part_of == i)[0]
        w = {p.bind: np.ones(len(ids))} if isinstance(p.bind, str) else p.bind(co[ids])
        for bone, share in w.items():
            g = groups.get(bone) or groups.setdefault(bone, o.vertex_groups.new(name=bone))
            for v, k in zip(ids, share):
                if k > .004:
                    g.add([int(v)], float(k), "REPLACE")
