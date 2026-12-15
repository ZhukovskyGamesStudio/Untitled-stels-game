"""(Afterwards: python Tools/Art/shape_story.py - this writes RGB and the masks' alpha, the sheen pattern, is lost.)
Re-bakes only the edge channel (G) of the models' shape masks (<name>_m.png, shapebake.py) from the FBX as it is: the
FBX, its Shape UV set and the other channels stay. For a change of how edges are found (shapebake._material "edge")
without a full re-bake — which runs every model script again and rewrites every FBX.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/edgebake.py -- Assets/_Game/Art [name,name]
      (no names: every mask in Textures/Shapes that has its model in Models)

The edge pass bakes from the game mesh alone (the full bake leaves the designed detail out of it too; the sheet waves
of a detailed copy are a fraction of a millimetre and do not bend a 6 mm bevel), so the result is the full bake's.
"""
import glob
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import shapebake  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ART = os.path.abspath(argv[0] if argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art"))
ONLY = set(argv[1].split(",")) if len(argv) > 1 and argv[1] else None


def model_of(name):
    found = glob.glob(os.path.join(ART, "Models", "**", name + ".fbx"), recursive=True)
    return found[0] if found else None


def rebake(name, png, fbx):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx)
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH" and shapebake.LAYER in o.data.uv_layers]
    if not objs:
        print(f"EDGEBAKE {name}: no {shapebake.LAYER} UV set — skipped")
        return
    old = bpy.data.images.load(png)
    size = old.size[0]
    mask = np.empty(size * size * 4, np.float32)
    old.pixels.foreach_get(mask)
    mask = mask.reshape(size, size, 4)

    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = 4
    s.render.bake.margin = shapebake.MARGIN
    s.render.bake.margin_type = "EXTEND"
    s.render.bake.use_selected_to_active = False
    s.render.bake.use_clear = False                    # (what no face covers stays white: no edge)
    img = bpy.data.images.new(name + "_edge", size, size, alpha=False, float_buffer=True)
    img.generated_color = (1, 1, 1, 1)
    img.colorspace_settings.name = "Non-Color"
    mat = shapebake._material("edge")
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    mat.node_tree.nodes.active = node
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(mat)
        o.data.uv_layers.active = o.data.uv_layers[shapebake.LAYER]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.bake(type="EMIT")

    edge = np.empty(size * size * 4, np.float32)
    img.pixels.foreach_get(edge)
    edge = np.clip(edge.reshape(size, size, 4)[..., 0], 0, 1)
    cavity = mask[..., 2]
    was = mask[..., 1].copy()
    mask[..., 1] = 1.0 - (1.0 - edge) * np.clip((cavity - 0.55) / 0.35, 0, 1)
    mask[..., 3] = 1
    out = bpy.data.images.new(name + "_m_out", size, size, alpha=False)
    out.colorspace_settings.name = "Non-Color"
    out.pixels.foreach_set(mask.ravel())
    out.filepath_raw = png
    out.file_format = "PNG"
    out.save()
    print(f"EDGEBAKE {name}: {size} px, edge pixels {np.mean(was < 0.41) * 100:.1f}% -> {np.mean(mask[..., 1] < 0.41) * 100:.1f}%")


for png in sorted(glob.glob(os.path.join(ART, "Textures", "Shapes", "*_m.png"))):
    name = os.path.basename(png)[:-len("_m.png")]
    if ONLY is not None and name not in ONLY:
        continue
    fbx = model_of(name)
    if fbx is None:
        print(f"EDGEBAKE {name}: no model — skipped")
        continue
    try:
        rebake(name, png, fbx)
    except Exception as e:  # (one model's trouble does not stop the rest)
        print(f"EDGEBAKE FAILED {name}: {e}")
