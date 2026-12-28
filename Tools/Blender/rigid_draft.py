"""The first look at a machine without a skeleton: its dense shapes as they are, nothing baked.
blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/rigid_draft.py -- <package>.<module> <root>

The module has build() (the shapes, through guards.kit), baked_with(part) (what is baked together) and SIZE (how many times bigger it
is written than it is modelled). Writes <root>/draft.blend for rigid_shots.py and prints the size and the triangles of every part."""
import importlib
import os
import sys

import bpy
from mathutils import Matrix as M, Vector as V

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rigid                                                        # noqa: E402
from guards import kit                                              # noqa: E402


def main():
    name, root = sys.argv[sys.argv.index("--") + 1:][:2]
    root = os.path.abspath(root)
    os.makedirs(root, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    machine = importlib.import_module(name)
    rigid.shapes(machine.build, machine.baked_with)
    size = {}
    for p in kit.PARTS:
        lo, hi = size.setdefault(str(p.bind), ([9.0] * 3, [-9.0] * 3))
        for v in p.hi.bound_box:
            w = p.hi.matrix_world @ V(v) * machine.SIZE
            for i in range(3):
                lo[i], hi[i] = min(lo[i], w[i]), max(hi[i], w[i])
    for r, (lo, hi) in sorted(size.items()):
        print(f"PART {r:<20}" + "  ".join(f"{a} {lo[i]:.2f}..{hi[i]:.2f}" for i, a in enumerate("xyz")))
    for o in bpy.data.objects:
        o.matrix_world = M.Scale(machine.SIZE, 4) @ o.matrix_world
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "draft.blend"), compress=True)


main()
