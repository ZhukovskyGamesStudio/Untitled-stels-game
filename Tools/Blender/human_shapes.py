"""A look at the character editor's shapes of a rigged human (humanlib/morph.py): the FBX imported back — so this also
checks that the shapes survive the export — and drawn at every slider's end, every part in its own colour.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_shapes.py -- <out.png> <human_x.fbx> [face]

Rows: the person as made, then each shape at full weight; columns: front, three quarters, side (`face`: the head close).
"""
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
argv = sys.argv[sys.argv.index("--") + 1:]
OUT, FBX = os.path.abspath(argv[0]), os.path.abspath(argv[1])
FACE = "face" in argv
sys.argv = sys.argv[:1]
from humanlib import view  # noqa: E402

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
for a in bpy.data.actions:
    bpy.data.actions.remove(a)
for o in bpy.data.objects:
    if o.type == "ARMATURE":
        o.data.pose_position = "REST"                  # (imported posed: the first frame of a take)
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
bpy.context.view_layer.update()
import mathutils  # noqa: E402
corners = [o.matrix_world @ mathutils.Vector(c) for o in meshes for c in o.bound_box]
lo = [min(v[i] for v in corners) for i in range(3)]
hi = [max(v[i] for v in corners) for i in range(3)]
print("BOUNDS", [round(x, 3) for x in lo], [round(x, 3) for x in hi])
COLOURS = {"AccentHead": (0.86, 0.70, 0.60), "BodyClothes": (0.30, 0.45, 0.80), "AccentBand": (0.95, 0.55, 0.15), "EyeDetails": (0.15, 0.15, 0.17),
           "Sclera": (0.95, 0.95, 0.95), "Outfit": (0.45, 0.65, 0.35), "Hair": (0.35, 0.22, 0.12)}
for o in meshes:
    o.color = (*next((v for k, v in COLOURS.items() if o.name.startswith(k)), (0.7, 0.4, 0.8)), 1)
names = sorted({k.name for o in meshes if o.data.shape_keys for k in o.data.shape_keys.key_blocks if k.name != "Basis"})
print("SHAPES", names, "on", sum(1 for o in meshes if o.data.shape_keys), "of", len(meshes), "meshes")
hgt = hi[2] - lo[2]
mid = ((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2)
top = (mid[0], mid[1], hi[2] - 0.075 * hgt)
C, R = (top, 0.16 * hgt) if FACE else (mid, 1.06 * hgt)          # (the span the camera takes in)
shots = [("front", (0, -1, 0), C, R), ("3/4", (0.65, -0.75, 0.05), C, R), ("side", (1, 0, 0), C, R)]
base, ext = os.path.splitext(OUT)
rows = []
for shape in [None] + names:
    for o in meshes:
        if o.data.shape_keys:
            for k in o.data.shape_keys.key_blocks:
                k.value = 1.0 if k.name == shape else 0.0
    tmp = f"{base}_{shape or 'base'}{ext}"
    view.sheet(tmp, meshes, shots=shots, width=300, height=300 if FACE else 520)
    rows.append(tmp)
    print("ROW", shape or "base")
# one sheet, a row per shape
import numpy as np  # noqa: E402
imgs = [bpy.data.images.load(t) for t in rows]
px = [np.array(im.pixels[:], np.float32).reshape(im.size[1], im.size[0], 4) for im in imgs]
sheet = np.concatenate(px[::-1], 0)
img = bpy.data.images.new("_shapes", sheet.shape[1], sheet.shape[0], alpha=False)
img.pixels.foreach_set(sheet.ravel())
img.filepath_raw = OUT
img.file_format = "PNG"
img.save()
for t in rows:
    os.remove(t)
print("DONE", ["base"] + names)
