"""What the machines without a skeleton share (workers/, drones/): their shapes made ready, baked by what moves together into
one atlas, cut into the game's parts, exported. Each has its own build.py, which says what its parts and motions are."""
import os
import shutil
import tempfile

import bpy
import numpy as np
from mathutils import Vector as V

from guards import bake, kit
from guards.kit import PARTS
from nurses import stuff


def shapes(build, baked_with):
    """Makes the shapes; gives back the lens, which is not baked."""
    kit._sides, kit.prof = stuff.sides, stuff.prof
    build()
    stuff.outward()
    lens = next(p for p in PARTS if p.bind == "Eye")
    PARTS.remove(lens)
    stuff.clearance(baked_with)
    count = {}
    for p in PARTS + [lens]:
        p.hi_name = p.hi.data.materials[0].name
        count[p.bind] = count.get(p.bind, 0) + (len(p.lo[1]) if p.lo else 0)
    print("GAME MESH", sum(count.values()), count, flush=True)
    return lens


def object_of(me, take, name):
    """The faces of the joined mesh whose vertices are in `take`, as an object of their own; with them the vertices' numbers."""
    ids = np.nonzero(take)[0]
    new = np.full(len(take), -1)
    new[ids] = np.arange(len(ids))
    fs = [p for p in me.polygons if take[p.vertices[0]]]
    out = bpy.data.meshes.new(name)
    out.from_pydata([me.vertices[int(i)].co[:] for i in ids], [], [[int(new[v]) for v in f.vertices] for f in fs])
    old = me.uv_layers["UV"].data
    out.uv_layers.new(name="UV").data.foreach_set("uv", [c for f in fs for k in f.loop_indices for c in old[k].uv])
    out.polygons.foreach_set("use_smooth", [True] * len(fs))
    out.set_sharp_from_angle(angle=np.radians(48))
    ob = bpy.data.objects.new(name, out)
    bpy.context.scene.collection.objects.link(ob)
    return ob, ids


def pixels(path):
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    a = bake._pixels(img)
    bpy.data.images.remove(img)
    return a


WRITE = bake.write


def print_missed(parts, part_of):
    """The next bake also says which parts the rays found no shape for."""
    def write(got, deep, o, size, path, name):
        face = bake._drawn(o, size)
        far = (face >= 0) & deep[face]
        lost = (face >= 0) & (np.where(far, got["colour", "far"][..., 3], got["colour", "near"][..., 3]) <= .5)
        part = np.array([part_of[p.vertices[0]] for p in o.data.polygons])
        n = np.bincount(part[face[lost]], minlength=len(parts))
        whole = np.bincount(part[face[face >= 0]], minlength=len(parts))
        for i in np.argsort(-n)[:12]:
            c = np.mean(parts[i].lo[0], 0)
            print("MISSED", name, parts[i].bind, parts[i].hi_name, tuple(c.round(2)), f"{n[i]} of {whole[i]} texels, {n[i] / max(1, (face >= 0).sum()):.2%} of all")
        return WRITE(got, deep, o, size, path, name)
    bake.write = write


def bake_all(whole, parts, part_of, group, size, path, quick, name, baked_with):
    """Every group's bake put into one atlas, <path>/<name>_{base,normal,mask}.png: each texel from the bake of the face it
    lies on. baked_with(part): a key, the same for the parts that are baked together."""
    of = [baked_with(p) for p in parts]
    kinds, groups = sorted(set(of)), sorted({(p.group, baked_with(p)) for p in PARTS})
    alone = tempfile.mkdtemp(prefix="rigid_")
    dense = {}
    for g, k in groups:
        for p in PARTS:
            if p.group == g and baked_with(p) == k:
                p.group = f"{g}_{k}"
        dense[g, k] = bake.dense(f"{g}_{k}")
    whole.hide_render = True
    for k in kinds:
        for j, d in dense.items():
            d.hide_render = j[1] != k                               # (the other atlas's shapes darken it too)
        sub, ids = object_of(whole.data, np.array([o == k for o in of])[part_of], k + "_lo")
        print_missed(parts, part_of[ids])
        bake.bake(sub, parts, part_of[ids], dense[group, k], size, alone, k, quick)
        bpy.data.objects.remove(sub)
    face = bake._drawn(whole, size)
    label = np.array([kinds.index(of[part_of[p.vertices[0]]]) for p in whole.data.polygons] + [-1])[face]
    for _ in range(12):                                             # the margins go with the island they surround
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            label = np.where(label < 0, np.roll(label, (dy, dx), (0, 1)), label)
    os.makedirs(path, exist_ok=True)
    for suffix, empty in (("base", (.05, .05, .05, 1)), ("normal", (.5, .5, 1, 1)), ("mask", (0, 1, 0, .4))):
        out = np.zeros((size, size, 4), np.float32)
        out[...] = empty
        for i, k in enumerate(kinds):
            out[label == i] = pixels(os.path.join(alone, f"{k}_{suffix}.png"))[label == i]
        img = bpy.data.images.new(suffix + "_all", size, size, alpha=suffix == "mask")
        img.colorspace_settings.name = "Non-Color"
        img.alpha_mode = "CHANNEL_PACKED"
        img.pixels.foreach_set(out.ravel())
        img.filepath_raw = os.path.join(path, f"{name}_{suffix}.png")
        img.file_format = "PNG"
        img.save()
    shutil.rmtree(alone)
    for d in dense.values():
        bpy.data.objects.remove(d)


def one(a, b):
    bpy.ops.object.select_all(action="DESELECT")
    a.select_set(True)
    b.select_set(True)
    bpy.context.view_layer.objects.active = a
    bpy.ops.object.join()
    return a


def baked_material(path, name):
    """The material of an atlas's maps, as the game reads them."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t, b = m.node_tree, kit.principled(m)
    tex = {}
    for k in ("base", "normal", "mask"):
        tex[k] = t.nodes.new("ShaderNodeTexImage")
        tex[k].image = bpy.data.images.load(os.path.join(path, f"{name}_{k}.png"))
        tex[k].image.colorspace_settings.name = "sRGB" if k == "base" else "Non-Color"
    tex["mask"].image.alpha_mode = "CHANNEL_PACKED"
    sep, inv, nm = (t.nodes.new("ShaderNode" + n) for n in ("SeparateColor", "Invert", "NormalMap"))
    link = t.links.new
    link(tex["base"].outputs[0], b.inputs["Base Color"])
    link(tex["mask"].outputs[0], sep.inputs[0])
    link(sep.outputs[0], b.inputs["Metallic"])
    link(tex["mask"].outputs[1], inv.inputs[1])
    link(inv.outputs[0], b.inputs["Roughness"])
    link(tex["normal"].outputs[0], nm.inputs[1])
    link(nm.outputs[0], b.inputs["Normal"])
    return m


LENS = (.10, .62, .80, 1)


def lens_material():
    lit = kit.flat("lit", (.02, .03, .03), .1)
    kit.principled(lit).inputs["Emission Color"].default_value = LENS
    kit.principled(lit).inputs["Emission Strength"].default_value = 2.2
    return lit


def mesh_of(part, name):
    """A part that is not baked (the lens: it wears a material of the game)."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in part.lo[0]], [], [tuple(f) for f in part.lo[1]])
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    return bpy.data.objects.new(name, me)


def export(path, objects):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.hide_render = False
        o.data.materials.clear()
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             object_types={"MESH"}, use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=False, add_leaf_bones=False, bake_anim=False)
