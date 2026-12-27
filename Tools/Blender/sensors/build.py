"""Builds the sensors: blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/sensors/build.py -- <root> <camera|laser> <what>

    draft   no baking: the dense shapes as they are, <root>/<sensor>_draft.blend, posed as in the game, for a first look
"""
import os
import sys
import time

import bpy
from mathutils import Matrix as M

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import rigid                                                        # noqa: E402
from guards import kit                                              # noqa: E402
from guards.kit import PARTS                                        # noqa: E402
from sensors import camera, common, laser                           # noqa: E402

SENSORS = {"camera": camera, "laser": laser}


def draft(root, name):
    lens = rigid.shapes(SENSORS[name].build, lambda p: str(p.bind))
    parts = [*PARTS, lens]
    kids = {}
    for p in parts:
        kids.setdefault(str(p.bind), []).append(p.hi)
    bpy.context.view_layer.update()
    link = bpy.context.scene.collection.objects.link

    def copies(role, X):
        for o in kids[role]:
            c = o.copy()
            link(c)
            c.matrix_world = X @ o.matrix_world
    if name == "camera":                                            # 28 degrees down, as it looks in the game
        T = M.Translation(camera.TILT_AT) @ M.Rotation(.4887, 4, "X") @ M.Translation(-camera.TILT_AT)
        for role in ("Head", "Eye"):
            for o in kids[role]:
                o.matrix_world = T @ o.matrix_world
    else:                                                           # a doorway's two stands with three beams
        sides = [M.Translation((s * .8, 0, 0)) @ M.Rotation(-s * 1.5708, 4, "Z") for s in (-1, 1)]
        heights = (.35, .95, 1.55)
        for X in sides:
            copies("Body", X)
            for z in heights:
                for role in ("Lamp", "Eye"):
                    copies(role, X @ M.Translation((0, 0, z)))
        for o in [o for k in kids.values() for o in k]:
            bpy.data.objects.remove(o)
        wall = kit.flat("wall", (.16, .17, .16), .85)
        for size, place in (((.5, .3, 2.75), (-1.05, 0, 1.375)), ((.5, .3, 2.75), (1.05, 0, 1.375)), ((1.6, .3, .45), (0, 0, 2.525))):
            bpy.ops.mesh.primitive_cube_add(size=1, location=place)
            bpy.context.object.scale = size
            bpy.context.object.data.materials.append(wall)
        for z in heights:
            bpy.ops.mesh.primitive_cylinder_add(radius=.0045, depth=1.28, location=(0, 0, z), rotation=(0, 1.5708, 0))
            bpy.context.object.data.materials.append(kit.MT["beam"])
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, f"{name}_draft.blend"), compress=True)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root, name, what, t = os.path.abspath(args[0]), args[1], args[2], time.time()
    os.makedirs(root, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    common.materials()
    if what != "draft" or name not in SENSORS:
        sys.exit(f"no such build: {name} {what}")
    draft(root, name)
    print(f"DONE {name} {what} in {time.time() - t:.0f} s", flush=True)


main()
