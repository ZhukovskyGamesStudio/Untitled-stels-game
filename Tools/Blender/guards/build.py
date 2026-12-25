"""Builds the guards' game model: Models/Robots/Guard/guard.fbx (the skeleton "Rig" with its takes, the common Body and one
kit a look on it, the lens "Eye" and the battery's bar "EyeBatteryFill") and its maps Textures/Guard/<mesh>_*.png.

  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/guards/build.py -- <Art root> [only=Body,KitC] [nobake]

Each mesh bakes on its own (about a minute): `only=` bakes just the named ones, `nobake` leaves the maps as they are; the
model file is always whole — but the maps belong to its unwrap, so after a change of a mesh's shapes bake that mesh."""
import os
import sys
import time

import bmesh
import bpy

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from guards import bake, blows, body, kit, looks, rig  # noqa: E402

SIZE = 2048
MESHES = ["Body", *looks.LOOKS]


def lens(at, rings):
    """The lens: its own object, its origin at the eye, its local +z looking out (the game lights it)."""
    bm = bmesh.new()
    before, n = None, 16
    from math import cos, pi, sin
    for r, z in rings:
        ring = [bm.verts.new((r * cos(2 * pi * i / n), r * sin(2 * pi * i / n), z)) for i in range(n)] if r else [bm.verts.new((0, 0, z))]
        for i in range(n):
            if before:
                j = (i + 1) % n
                bm.faces.new((before[i], before[j], ring[j], ring[i]) if r else (before[i], before[j], ring[0]))
        before = ring
    return _object("Eye", bm, at)


def bar(at, half, tall):
    """The battery's bar: its origin in the middle of its lower edge — the game shrinks it upwards along its z."""
    bm = bmesh.new()
    v = [bm.verts.new((x, 0, z)) for x, z in ((half, 0), (-half, 0), (-half, 2 * tall), (half, 2 * tall))]
    bm.faces.new(v)
    from mathutils import Matrix
    return _object("EyeBatteryFill", bm, at @ Matrix.Translation((0, 0, -tall)))


def _object(name, bm, at):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.uv_layers.new(name="UV")
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    o.matrix_world = at
    return o


def meshes(size, path, only):
    """The four skinned meshes; those named in `only` are baked."""
    made = {}
    for name in MESHES:
        o, parts, part_of, uvs = bake.join(name)
        made[name] = (o, parts, part_of, uvs)
    dense = {n: bake.dense(n) for n in MESHES}
    for name, (o, parts, part_of, uvs) in made.items():
        bake.unwrap(o, parts, part_of, uvs, size, [] if name == "Body" else [made["Body"][0]])
        bake.weigh(o, parts, part_of)
    for name in only:
        o, parts, part_of, _ = made[name]
        for n in MESHES:                    # the body darkens a kit; a kit never the body (it is common to all three)
            dense[n].hide_render = n not in (name, "Body")
            made[n][0].hide_render = n != name
        bake.bake(o, parts, part_of, dense[name], size, path, "guard_" + name.lower(), False)
    for d in dense.values():
        bpy.data.objects.remove(d)
    return [m[0] for m in made.values()]


def export(path, r, objects):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in [r, *objects]:
        o.hide_render = False
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=False, object_types={"ARMATURE", "MESH"},
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=False, add_leaf_bones=False,
                             use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_actions=True,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    print("exported", path)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root, t = args[0], time.time()
    only = next((a[5:].split(",") for a in args if a.startswith("only=")), MESHES)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit.materials()
    body.build()
    for look in looks.LOOKS.values():
        look()
    skins = meshes(SIZE, os.path.join(root, "Textures", "Guard"), [] if "nobake" in args else only)
    r = rig.skeleton()
    for o in skins:
        o.parent = r
        m = o.modifiers.new("Rig", "ARMATURE")
        m.object = r
        print("MESH", o.name, len(o.data.polygons), "triangles", len(o.data.vertices), "vertices")
    rig.TAKES.update(blows.TAKES)
    rig.animate(r)
    export(os.path.join(root, "Models", "Robots", "Guard", "guard.fbx"), r, [*skins, lens(*body.lens()), bar(*body.battery_bar())])
    blend = next((a[6:] for a in args if a.startswith("blend=")), None)
    if blend:
        bpy.ops.wm.save_as_mainfile(filepath=blend)
    print(f"done in {time.time() - t:.0f} s")


main()
