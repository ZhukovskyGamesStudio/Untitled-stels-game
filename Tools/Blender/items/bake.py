"""The handled things' own maps: each thing's model (Art/Models/Items/item_<id>_model.fbx) is unwrapped once more over all its parts, and the worn materials
of items/looks.py are baked onto it: Art/Textures/Items/<id>_base, _normal, _mask.png (mask: R metal, G occlusion, A smoothness).

Run:  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/items/bake.py -- <art folder> [ids] [look=<folder>] [size=512] [quick] [bare] [draw]
      <art folder>: Assets/_Game/Art, or a folder of your own with Models/Items in it; ids: a,b,c (none: every thing of looks.py);
      look=: a picture of each as the game wears it, its materials as they are (_0) and baked (_1, _2 from near), nothing written into the art folder; bare: only the first;
      quick: few samples; draw: the prints (Logs/items/prints) drawn anew first.

The parts, their names, shape and place stay as the model has them (the baked grips and ItemCatalog's sizes hold). The new map coordinates are the first
set of the file, the model's own the second: run it again after any script rewrote the model (items_more.py, poi.py, camp.py, apartments.py, rooms2_special.py)."""
import math
import os
import subprocess
import sys
import time

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

import shapes                                                     # noqa: E402
from guards import bake as kit_bake                               # noqa: E402

START = time.time()


class Piece:
    """What guards/bake.py asks of a part: its share of the sheet."""
    def __init__(self, texel):
        self.texel, self.reach = texel, 0.0


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    parts = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in parts:                                               # (the maps' relief is right only over the triangles they were baked on)
        m = o.modifiers.new("t", "TRIANGULATE")
        m.keep_custom_normals = True
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier="t")
        layers = o.data.uv_layers
        if len(layers) > 1:                                       # (baked before: its first set was this tool's)
            layers.remove(layers[0])
        layers[0].name = "UVMap"
    return sorted(parts, key=lambda o: o.name)


def joined(parts, materials):
    """All the parts as one mesh: a slot a part, its normals and its own map coordinates kept."""
    vs, fs, slot, part_of, normals, uv = [], [], [], [], [], []
    for i, o in enumerate(parts):
        k, me = len(vs), o.data
        vs += [tuple(v.co) for v in me.vertices]
        fs += [tuple(a + k for a in p.vertices) for p in me.polygons]
        slot += [i] * len(me.polygons)
        part_of += [i] * len(me.vertices)
        normals += [tuple(n.vector) for n in me.corner_normals]
        uv += [tuple(d.uv) for d in me.uv_layers["UVMap"].data]
    me = bpy.data.meshes.new("whole")
    me.from_pydata(vs, [], fs)
    me.polygons.foreach_set("use_smooth", [True] * len(fs))
    me.polygons.foreach_set("material_index", slot)
    me.normals_split_custom_set(normals)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(uv, np.float32).ravel())
    o = bpy.data.objects.new("whole", me)
    bpy.context.scene.collection.objects.link(o)
    return o, materials, part_of, slot


def bake(o, size, quick, far=0.05):
    """The worn materials onto the thing's own sheet; `far`: how wide its corners are dark."""
    s = bpy.context.scene
    kit_bake.device()
    s.world = bpy.data.worlds.new("w")
    s.world.light_settings.distance = far
    bk = s.render.bake
    bk.use_selected_to_active, bk.use_cage, bk.margin, bk.use_clear, bk.normal_space = False, False, 0, False, "TANGENT"
    mats = {m.material for m in o.material_slots}
    nodes = {}
    for m in mats:
        nodes[m] = m.node_tree.nodes.new("ShaderNodeTexImage")
        m.node_tree.nodes.active = nodes[m]
    got = {}
    for kind, samples in (("normal", 4 if quick else 16), ("colour", 4 if quick else 20), ("metal", 4 if quick else 16), ("ao", 16 if quick else 128)):
        img = kit_bake._image(f"{o.name}_{kind}", size, (0, 0, 0, 0))
        for n in nodes.values():
            n.image = img
        s.cycles.samples = samples
        back = kit_bake._emitting(mats, kit_bake._colour if kind == "colour" else kit_bake._metal_rough) if kind in ("colour", "metal") else None
        kit_bake._alone(o)
        bpy.ops.object.bake(type={"normal": "NORMAL", "ao": "AO"}.get(kind, "EMIT"))
        print(f"  {kind}: {time.time() - START:.0f} s", flush=True)
        if back:
            back()
        got[kind, "near"] = got[kind, "far"] = kit_bake._pixels(img)
        bpy.data.images.remove(img)
    for m, n in nodes.items():
        m.node_tree.nodes.remove(n)
    return got


def one(item, look, art, out, size=None, quick=False, pictures=None, bare=False):
    from items import looks, stuff
    path = os.path.join(art, "Models", "Items", f"item_{item}_model.fbx")
    parts = load(path)
    keep = [o for o in parts if o.name.startswith(tuple(look.get("keep", ("Eye",))))]
    worn = [o for o in parts if o not in keep]
    size = size or look.get("size", 512)
    recipes = look["parts"]
    stuff.MOVED[:] = look.get("moved", (0.0, 0.0))
    materials, texel = [], []
    for o in worn:
        role = next((k for k in sorted(recipes, key=len, reverse=True) if o.name.startswith(k)), None)
        if role is None:
            raise SystemExit(f"{item}: no look for the part {o.name}")
        materials.append(recipes[role](f"{item}_{o.name}"))
        texel.append(look.get("texel", {}).get(role, 1.0))
    if pictures:
        for o, m in zip(worn, materials):
            o.data.materials.clear()
            o.data.materials.append(m)
        picture(parts, keep, looks.GLOW, os.path.join(pictures, f"{item}_0.png"))
        if bare:
            return
    whole, materials, part_of, slot = joined(worn, materials)
    for m in materials:
        whole.data.materials.append(m)
    for o in keep:                                                # (they stand there and shade it)
        o.data.materials.clear()
    kit_bake.unwrap(whole, [Piece(t) for t in texel], part_of, [None] * len(slot), size, keep, "CONVEX")          # (concave packing took minutes for some)
    for o in worn:
        o.hide_render = True
    got = bake(whole, size, quick)
    kit_bake.write(got, np.zeros(len(slot), bool), whole, size, out, item)
    uv = np.empty(len(whole.data.loops) * 2, np.float32)
    whole.data.uv_layers["UV"].data.foreach_get("uv", uv)
    k = 0
    for o in parts:                                               # the new set first, the model's own second
        me = o.data
        n = len(me.loops) * 2
        own = np.empty(n, np.float32)
        me.uv_layers["UVMap"].data.foreach_get("uv", own)
        normals = [tuple(x.vector) for x in me.corner_normals]
        me.uv_layers.remove(me.uv_layers["UVMap"])
        mine = own if o in keep else uv[k:k + n]
        k += 0 if o in keep else n
        me.uv_layers.new(name="Skin").data.foreach_set("uv", mine)
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", own)
        me.normals_split_custom_set(normals)
        o.hide_render = False
    bpy.data.objects.remove(whole)
    for o in parts:
        o.data.materials.clear()
    if pictures:
        skin = worn_skin(out, item)
        for o in worn:
            o.data.materials.append(skin)
        picture(parts, keep, looks.GLOW, os.path.join(pictures, f"{item}_1.png"))
        picture(parts, keep, looks.GLOW, os.path.join(pictures, f"{item}_2.png"), close=True)
        for o in parts:
            o.data.materials.clear()
    else:
        shapes.export_fbx(path, parts)
    print(f"THING {item}: {len(slot)} triangles, {size} px, {time.time() - START:.0f} s", flush=True)


# --------------------------------------------------------------------------- pictures

def worn_skin(folder, name):
    """The baked set as the game's material reads it."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    b = kit_bake.principled(m)

    def img(k, data):
        n = t.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(folder, f"{name}_{k}.png"), check_existing=False)
        n.image.colorspace_settings.name = "Non-Color" if data else "sRGB"
        n.image.alpha_mode = "CHANNEL_PACKED"
        u = t.nodes.new("ShaderNodeUVMap")
        u.uv_map = "Skin"
        t.links.new(u.outputs[0], n.inputs[0])
        return n
    base, normal, mask = img("base", False), img("normal", True), img("mask", True)
    t.links.new(base.outputs[0], b.inputs["Base Color"])
    nm = t.nodes.new("ShaderNodeNormalMap")
    nm.uv_map = "Skin"
    t.links.new(normal.outputs[0], nm.inputs["Color"])
    t.links.new(nm.outputs[0], b.inputs["Normal"])
    sp = t.nodes.new("ShaderNodeSeparateColor")
    t.links.new(mask.outputs[0], sp.inputs[0])
    t.links.new(sp.outputs[0], b.inputs["Metallic"])
    iv = t.nodes.new("ShaderNodeMath")
    iv.operation = "SUBTRACT"
    iv.inputs[0].default_value = 1
    t.links.new(mask.outputs[1], iv.inputs[1])
    t.links.new(iv.outputs[0], b.inputs["Roughness"])
    return m


def glowing(o, colours):
    m = bpy.data.materials.new("glow")
    m.use_nodes = True
    b = kit_bake.principled(m)
    b.inputs["Base Color"].default_value = (0.02, 0.03, 0.03, 1)
    b.inputs["Emission Color"].default_value = (*colours.get(o.name, (0.3, 0.9, 0.6)), 1)
    b.inputs["Emission Strength"].default_value = 0.8
    return m


def picture(parts, keep, glow, path, close=False, way=(-0.30, -0.95, 0.95), frame=(420, 320), fill=0.36):
    """The thing three quarters from above (`way`: from where) under a lamp, a little light from all round."""
    s = bpy.context.scene
    kit_bake.device()
    for o in keep:
        o.data.materials.clear()
        o.data.materials.append(glowing(o, glow))
    mine = []
    pts = [o.matrix_world @ v.co for o in parts for v in o.data.vertices]
    lo, hi = (Vector(f(p[k] for p in pts) for k in range(3)) for f in (min, max))
    mid, r = (lo + hi) / 2, (hi - lo).length / 2
    if close:
        mid, r = mid + Vector(((hi.x - lo.x) * 0.22, 0, 0)), r * 0.42
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens, cam.data.clip_start = 60, 0.01
    way = Vector(way).normalized()
    cam.location = mid + way * r / math.tan(cam.data.angle * fill) * 1.02
    cam.rotation_euler = (-way).to_track_quat("-Z", "Y").to_euler()
    mine.append(cam)
    for at, e, size, c in (((-0.9, -0.5, 1.5), 9, 0.25, (1, 0.90, 0.76)), ((1.3, 0.9, 0.7), 5, 0.5, (0.75, 0.85, 1)), ((0.2, -1.5, 0.35), 1.6, 0.8, (1, 1, 1))):
        l = bpy.data.lights.new("l", "AREA")
        l.energy, l.size, l.color = e * r * r * 16, size * r * 3, c
        o = bpy.data.objects.new("l", l)
        o.location = mid + Vector(at).normalized() * r * 4
        o.rotation_euler = (mid - o.location).to_track_quat("-Z", "Y").to_euler()
        mine.append(o)
    for o in mine:
        s.collection.objects.link(o)
    s.camera = cam
    s.world = bpy.data.worlds.new("look")
    s.world.use_nodes = True
    bg = next(n for n in s.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value, bg.inputs[1].default_value = (0.24, 0.26, 0.29, 1), 0.7
    s.cycles.samples, s.cycles.use_denoising = 32, True
    s.render.resolution_x, s.render.resolution_y = frame
    s.view_settings.view_transform = "AgX"
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    s.cycles.use_denoising = False
    for o in mine:
        bpy.data.objects.remove(o)


def prints(anew=False):
    """Where the labels, dials and stickers are, drawn the first time (or `anew`)."""
    folder = os.path.abspath(os.path.join("Logs", "items", "prints"))
    if anew or not os.path.isdir(folder):
        subprocess.run(["python", os.path.join(HERE, "prints.py"), folder], check=True)
    return folder


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    opt = dict(a.split("=", 1) for a in args[1:] if "=" in a)
    ids = next((a.split(",") for a in args[1:] if "=" not in a and a not in ("quick", "bare", "draw")), None)
    from items import looks
    looks.PRINTS = prints("draw" in args)
    art = os.path.abspath(args[0])
    pictures = opt.get("look")
    out = os.path.join(os.path.abspath(pictures), "maps") if pictures else os.path.join(art, "Textures", "Items")
    if pictures:
        os.makedirs(pictures, exist_ok=True)
    table = looks.things()
    for item in ids or table:
        one(item, table[item], art, out, int(opt["size"]) if "size" in opt else None, "quick" in args, os.path.abspath(pictures) if pictures else None, "bare" in args)
    print(f"[{time.time() - START:.0f} s] DONE")


if __name__ == "__main__":
    main()
