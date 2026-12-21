"""The narrow facade window (1.2 m, LevelMetrics.NarrowWindowWidth), cut from the wide one so the two read as one make.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/window_narrow.py

Reads Art/Models/Level/window.fbx and every family's version of it (Styles/<Family>/Level/window__<family>.fbx) and writes
window_narrow beside each: the ends slide in by half the difference with the frame's section kept, the mullion goes (one
light). Run it again after the wide window changes.
"""
import glob
import os

import bmesh
import bpy

MODELS = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Models"))
WIDE, NARROW = 2.4, 1.2
SLIDE = (WIDE - NARROW) / 2
MIDDLE = 0.1   # a piece wholly this near the middle is the mullion


def islands(bm):
    left = set(bm.verts)
    while left:
        stack, found = [left.pop()], []
        while stack:
            v = stack.pop()
            found.append(v)
            for e in v.link_edges:
                o = e.other_vert(v)
                if o in left:
                    left.remove(o)
                    stack.append(o)
        yield found


def narrow(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    to_world = obj.matrix_world
    back = to_world.inverted()
    for piece in list(islands(bm)):
        xs = [(to_world @ v.co).x for v in piece]
        if max(abs(x) for x in xs) < MIDDLE:
            bmesh.ops.delete(bm, geom=piece, context="VERTS")
            continue
        for v in piece:
            w = to_world @ v.co
            if abs(w.x) < SLIDE + MIDDLE:
                raise SystemExit(f"{obj.name}: a vertex at x = {w.x:.2f}, between the mullion and the ends")
            w.x -= SLIDE if w.x > 0 else -SLIDE
            v.co = back @ w
    bm.to_mesh(obj.data)
    bm.free()


def build(source):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    bpy.ops.import_scene.fbx(filepath=source)
    for obj in [o for o in bpy.data.objects if o.type == "MESH"]:
        smooth = [p.use_smooth for p in obj.data.polygons]
        obj.select_set(True)
        narrow(obj)
        if not any(smooth):
            for p in obj.data.polygons:
                p.use_smooth = False
    path = os.path.join(os.path.dirname(source), os.path.basename(source).replace("window", "window_narrow"))
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z",
                             axis_up="Y", bake_space_transform=True, object_types={"MESH"}, use_mesh_modifiers=True,
                             mesh_smooth_type="FACE", add_leaf_bones=False)
    print("exported", path)


for fbx in [os.path.join(MODELS, "Level", "window.fbx")] + sorted(glob.glob(os.path.join(MODELS, "Styles", "*", "Level", "window__*.fbx"))):
    build(fbx)
