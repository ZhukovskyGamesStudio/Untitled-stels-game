"""Builds a machine without a skeleton, or tries its motions:
blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/rigid_build.py -- <package>.<module> <root> model|check [--quick] [--nobake] [--size 2048]

    model   its atlas <root>/Textures/<Name>/<name>_{base,normal,mask}.png, <root>/Models/Robots/<Name>/<name>.fbx — a mesh for every part
            the module binds, all about the model's own origin — and <root>/<name>.blend, the same with its maps, for rigid_shots.py
    check   moves that game mesh as the game does (the module's check) and prints what cuts into what

The module has NAME ("Listener"), build(), baked_with(part) — a key, the same for the parts that are baked together —, check(cuts: Cuts), and
if it needs it LOOSE: the parts that are not baked but wear a material of the game, as the lens Eye does (glass).
--quick: fewer samples. --nobake: the maps stay (only if no shape and no material changed).
meshfix is not run: it moves pieces, and the maps are baked for where they are."""
import importlib
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix as M, Vector as V
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rigid                                                        # noqa: E402
from guards import bake                                             # noqa: E402
from guards.kit import PARTS                                        # noqa: E402


class Cuts:
    """The game mesh of <root>/<name>.blend, and what goes into what as its parts move."""

    def __init__(self):
        self.shape = {o.name: ([v.co.copy() for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons]) for o in bpy.data.objects if o.type == "MESH"}
        self.middle = {n: [sum((vs[i] for i in f), V()) / len(f) for f in fs] for n, (vs, fs) in self.shape.items()}
        self.still = {n: self.tree(n) for n in self.shape}
        self.found = {}

    def tree(self, part, X=None):
        vs, fs = self.shape[part]
        return BVHTree.FromPolygons([X @ v for v in vs] if X else vs, fs)

    @staticmethod
    def about(point, degrees, axis):
        """A turn about an axis through a point."""
        return M.Translation(point) @ M.Rotation(math.radians(degrees), 4, axis) @ M.Translation(-V(point))

    def cut(self, what, part, X, others, held=lambda q: False):
        """`part` moved by X against `others`: names, or {name: its own X}. held(q): there it goes into its neighbour for good (a joint);
        q is a place on the neighbour as it stands at rest."""
        t = self.tree(part, X)
        for b in others:
            for _, j in t.overlap(self.tree(b, others[b]) if isinstance(others, dict) and others[b] else self.still[b]):
                if not held(self.middle[b][j]):
                    self.found.setdefault((what, part, b), []).append(self.middle[b][j])

    def report(self):
        for key, at in sorted(self.found.items()):
            lo, hi = (tuple(round(f(p[i] for p in at), 3) for i in range(3)) for f in (min, max))
            print("CUTS", *key, len(at), "faces at", lo, hi)
        print("CUTS IN ALL", len(self.found))


def model(machine, root, size, quick, nobake):
    name = machine.NAME.lower()
    machine.SPREAD = False                                          # (a stance for pictures only: the listener's)
    lens = rigid.shapes(machine.build, machine.baked_with)
    lens.hi.hide_render = True
    bare = [p for p in PARTS if str(p.bind) in getattr(machine, "LOOSE", ())]
    for p in bare:
        PARTS.remove(p)
        p.hi.hide_render = True
    whole, parts, part_of, uvs = bake.join(machine.NAME)
    bake.unwrap(whole, parts, part_of, uvs, size, [])
    maps = os.path.join(root, "Textures", machine.NAME)
    if not nobake:
        rigid.bake_all(whole, parts, part_of, machine.NAME, size, maps, quick, name, machine.baked_with)
    roles = np.array([str(p.bind) for p in parts])[part_of]
    out = [rigid.object_of(whole.data, roles == r, r)[0] for r in sorted(set(roles))]
    worn = [rigid.mesh_of(lens, "Eye")]
    for role in sorted({str(p.bind) for p in bare}):
        own = [rigid.mesh_of(p, role) for p in bare if str(p.bind) == role and p.lo]
        glass = own[0].data.materials
        glass.append(next(p for p in bare if str(p.bind) == role).hi.data.materials[0])
        for o in own:
            bpy.context.scene.collection.objects.link(o)
        for o in own[1:]:
            rigid.one(own[0], o)
        worn.append(own[0])
    for o in list(bpy.data.objects):
        if o not in out and o not in worn:
            bpy.data.objects.remove(o)
    baked = rigid.baked_material(maps, name)
    for o in out:
        o.data.materials.clear()
        o.data.materials.append(baked)
    bpy.context.scene.collection.objects.link(worn[0])
    worn[0].data.materials.append(rigid.lens_material())
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, name + ".blend"), compress=True)
    path = os.path.join(root, "Models", "Robots", machine.NAME, name + ".fbx")
    rigid.export(path, [*out, *worn])
    for o in [*out, *worn]:
        lo, hi = ([round(f(v.co[i] for v in o.data.vertices), 3) for i in range(3)] for f in (min, max))
        print("PART", o.name, sum(len(p.vertices) - 2 for p in o.data.polygons), "triangles", lo, hi)
    print("WROTE", path, sum(len(p.vertices) - 2 for o in [*out, *worn] for p in o.data.polygons), "triangles")


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    machine, root, what, t = importlib.import_module(args[0]), os.path.abspath(args[1]), args[2], time.time()
    os.makedirs(root, exist_ok=True)
    if what == "check":
        bpy.ops.wm.open_mainfile(filepath=os.path.join(root, machine.NAME.lower() + ".blend"))
        cuts = Cuts()
        machine.check(cuts)
        cuts.report()
    elif what == "model":
        bpy.ops.wm.read_factory_settings(use_empty=True)
        model(machine, root, int(args[args.index("--size") + 1]) if "--size" in args else 2048, "--quick" in args, "--nobake" in args)
    else:
        sys.exit(f"no such build: {what}")
    print(f"DONE {what} in {time.time() - t:.0f} s", flush=True)


main()
