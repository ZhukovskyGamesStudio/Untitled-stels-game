"""Puts the baked outside of the minibus into the game: export.py -- <folder of build.py> <Art root>

  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/minibus/export.py -- <folder> Assets/_Game/Art

Writes Models/Car/van_outside.fbx: Body, the doors (van.DOORS, each with its origin on its hinge), what rides on them (Trim<Door>, Glass<Door>), Trim,
Glass, EyeHead, EyeTail, the wheels AccentWheelFL/FR/RL/RR on their axles; mirrored, as van.py's own model is (the driver at Unity's -x). And the maps
Textures/Car/van: the body's sheet albedo.jpg, normal.png, mask.png (its UVs in metres, shell.SHEET a tile: the enamel's own fine grain is laid over it
in the game), and trim_*.png, lamp_*.png, glass.png."""
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import bpy
import numpy as np

import shapes as s
import van
from minibus import shell

REAR = van.REAR_POST - 0.005
HINGES = {"DoorFront0": (-van.HALF_W, van.FRONT_DOOR[0], 0.9), "DoorFront1": (van.HALF_W, van.FRONT_DOOR[0], 0.9),
          "DoorSlide": (van.HALF_W, sum(van.SLIDE) / 2, 1.1), "DoorRearL": (-REAR, van.TAIL_Y, 1.1), "DoorRearR": (REAR, van.TAIL_Y, 1.1),
          "DoorBonnet": (0, *van.BONNET_HINGE), "AccentSteering": tuple(van.STEER_HUB)}
MAPS = {"van_trim_base.png": "trim_base.png", "van_trim_normal.png": "trim_normal.png", "van_trim_mask.png": "trim_mask.png",
        "van_lamp_base.png": "lamp_base.png", "van_lamp_lit.png": "lamp_lit.png", "van_glass.png": "glass.png",
        "van_paint_normal.png": "normal.png", "van_paint_mask.png": "mask.png"}


def mirrored(o):
    """A plain mesh of the object across x, its faces turned back outwards, one map and the shading it was baked with (its modifiers applied) kept;
    its origin on its hinge."""
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    at, hinge = np.array(o.location), np.array(HINGES.get(o.name, o.location), float)
    co, no = np.empty(len(me.vertices) * 3), np.empty(len(me.loops) * 3)
    me.vertices.foreach_get("co", co)
    me.corner_normals.foreach_get("vector", no)
    co, no = co.reshape(-1, 3) + at - hinge, no.reshape(-1, 3)
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    me.calc_loop_triangles()
    tri, corner = np.empty(len(me.loop_triangles) * 3, int), np.empty(len(me.loop_triangles) * 3, int)
    me.loop_triangles.foreach_get("vertices", tri)
    me.loop_triangles.foreach_get("loops", corner)
    tri, corner = tri.reshape(-1, 3)[:, ::-1], corner.reshape(-1, 3)[:, ::-1]
    flip = np.array((-1.0, 1.0, 1.0))
    new = bpy.data.meshes.new(o.name)
    new.from_pydata((co * flip).tolist(), [], tri.tolist())
    new.polygons.foreach_set("use_smooth", np.ones(len(new.polygons), bool))
    sheet = shell.SHEET if o.name == "Body" or o.name in van.DOORS else 1.0
    new.uv_layers.new(name="UVMap").data.foreach_set("uv", (uv[corner.ravel()] * sheet).ravel())
    new.normals_split_custom_set((no[corner.ravel()] * flip).tolist())
    new.validate()
    name = o.name
    bpy.data.objects.remove(o)
    c = bpy.data.objects.new(name, new)
    c.location = hinge * flip
    bpy.context.scene.collection.objects.link(c)
    return c


def main():
    folder, art = sys.argv[sys.argv.index("--") + 1:][:2]
    bpy.ops.wm.open_mainfile(filepath=os.path.join(folder, "minibus.blend"))
    objs = [mirrored(o) for o in list(bpy.data.objects) if o.type == "MESH" and o.name != "Dark"]
    missing = set(van.DOORS) - {o.name for o in objs}
    assert not missing, missing
    print("TRIANGLES", sum(len(o.data.polygons) for o in objs), {o.name: len(o.data.polygons) for o in objs})
    s.export_fbx(os.path.join(art, "Models", "Car", "van_outside.fbx"), objs)
    to = os.path.join(art, "Textures", "Car", "van")
    os.makedirs(to, exist_ok=True)
    for a, b in MAPS.items():
        shutil.copyfile(os.path.join(folder, a), os.path.join(to, b))
    img = bpy.data.images.load(os.path.join(folder, "van_paint_base.png"))
    sc = bpy.context.scene
    sc.view_settings.view_transform, sc.render.image_settings.file_format, sc.render.image_settings.quality = "Standard", "JPEG", 95
    img.save_render(os.path.join(to, "albedo.jpg"), scene=sc)
    print("DONE")


if __name__ == "__main__":
    main()
