"""Builds the sensors: blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/sensors/build.py -- <root> <camera|laser> <what> [--quick] [--nobake] [--size 1024]

    model   its atlas, <root>/Textures/Sensors/<sensor>_{base,normal,mask}.png, and <root>/Models/Sensors/{works_camera,laser_stand}.fbx:
            Body, Fork, Head, Eye of the camera, Body, Lamp, Eye of the stand. And <root>/<sensor>.blend, the same with its maps,
            posed as in the game, for rigid_shots.py
    check   moves that game mesh as the game does and prints what cuts into what
    draft   no baking: the dense shapes as they are, <root>/<sensor>_draft.blend, posed as in the game, for a first look

--quick: fewer samples. --nobake: the maps stay as they are (only if no shape and no material changed).
meshfix is not run: it moves pieces, and the maps are baked for where they are."""
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix as M, Vector as V
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import rigid                                                        # noqa: E402
from guards import bake, kit                                              # noqa: E402
from guards.kit import PARTS                                        # noqa: E402
from sensors import camera, common, laser                           # noqa: E402

SENSORS = {"camera": camera, "laser": laser}
FILES = {"camera": "works_camera", "laser": "laser_stand"}
TILTS = (28, 49)                                                    # degrees: at work and hacked (CameraProfile.Tilt, SecurityCamera.HackedDroop)


def draft(root, name):
    lens = rigid.shapes(SENSORS[name].build, lambda p: str(p.bind))
    parts = [*PARTS, lens]
    kids = {}
    for p in parts:
        kids.setdefault(str(p.bind), []).append(p.hi)
    posed(name, kids)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, f"{name}_draft.blend"), compress=True)


def posed(name, kids):
    """As it stands in the game: kids, its objects by the part they are of."""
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


def model(root, name, size, quick, nobake):
    alone = lambda p: str(p.bind)                                   # (what moves over something is not baked with it)
    lens = rigid.shapes(SENSORS[name].build, alone)
    lens.hi.hide_render = True
    whole, parts, part_of, uvs = bake.join("Sensor")
    bake.unwrap(whole, parts, part_of, uvs, size, [])
    maps = os.path.join(root, "Textures", "Sensors")
    if not nobake:
        rigid.bake_all(whole, parts, part_of, "Sensor", size, maps, quick, name, alone)
    roles = np.array([str(p.bind) for p in parts])[part_of]
    out = [rigid.object_of(whole.data, roles == r, r)[0] for r in sorted(set(roles))]
    eye = rigid.mesh_of(lens, "Eye")
    for o in list(bpy.data.objects):
        if o not in out and o is not eye:
            bpy.data.objects.remove(o)
    bpy.context.scene.collection.objects.link(eye)
    path = os.path.join(root, "Models", "Sensors", FILES[name] + ".fbx")
    rigid.export(path, [*out, eye])
    baked = rigid.baked_material(maps, name)
    for o in [*out, eye]:
        o.data.materials.append(kit.MT["lit" if name == "camera" else "red"] if o is eye else baked)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, f"{name}_rest.blend"), compress=True)
    posed(name, {o.name: [o] for o in [*out, eye]})
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, f"{name}.blend"), compress=True)
    print("WROTE", path)


def checked(root, name):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(root, f"{name}_rest.blend"))
    shape = {o.name: ([v.co.copy() for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons]) for o in bpy.data.objects if o.type == "MESH"}
    print("TRIANGLES", {n: len(f) for n, (_, f) in shape.items()})
    tree = lambda n, X=M(): BVHTree.FromPolygons([X @ v for v in shape[n][0]], shape[n][1])
    cuts = {}

    def cut(what, a, X, b, held=lambda q: False):
        vs, fs = shape[b]
        for _, j in tree(a, X).overlap(tree(b)):
            q = sum((vs[i] for i in fs[j]), V()) / len(fs[j])
            if not held(q):
                cuts.setdefault((what, a, b), []).append(q)
    if name == "camera":
        T = camera.TILT_AT
        hub = lambda q: abs(q.x) > camera.A - .002 and (q - T).yz.length < .045     # (it hangs by its hubs)
        for a in (*range(0, TILTS[1], 2), TILTS[1], TILTS[1] + 3):       # (3 degrees to spare)
            X = M.Translation(T) @ M.Rotation(math.radians(a), 4, "X") @ M.Translation(-T)
            for n in ("Head", "Eye"):
                cut(f"tilted {a}", n, X, "Fork", hub)
                cut(f"tilted {a}", n, X, "Body")
        for a in range(-80, 81, 10):
            cut("turned", "Fork", M.Rotation(math.radians(a), 4, "Z"), "Body", lambda q: q.xy.length < .045)
        reach = max((v - T).yz.length for v in shape["Head"][0])
        print("REACH", round(reach, 3), "m round the tilt's axis; the lowest", round(T.z - reach, 3))
    else:
        for z in np.linspace(*laser.RIDES, 28):
            for n in ("Lamp", "Eye"):
                cut("rides", n, M.Translation((0, 0, z)), "Body", lambda q: (q.xy - V((.002, laser.POLE_Y))).length < .020)     # (the pole it rides on)
        lo, hi = (f(v.z for v in shape["Lamp"][0]) for f in (min, max))
        print("LAMP", round(lo, 3), round(hi, 3), "lens at", round(min(v.y for v in shape["Eye"][0]), 4))
        print("LAMPS NEXT TO EACH OTHER", "clear" if hi - lo < .6 else "TOUCH")
    for key, at in sorted(cuts.items()):
        lo, hi = (tuple(round(f(p[i] for p in at), 3) for i in range(3)) for f in (min, max))
        print("CUTS", *key, len(at), "faces at", lo, hi)
    print("CUTS IN ALL", len(cuts))


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root, name, what, t = os.path.abspath(args[0]), args[1], args[2], time.time()
    os.makedirs(root, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    common.materials()
    size = int(args[args.index("--size") + 1]) if "--size" in args else 1024
    if what == "model":
        model(root, name, size, "--quick" in args, "--nobake" in args)
    elif what == "check":
        checked(root, name)
        return
    elif what == "draft":
        draft(root, name)
    else:
        sys.exit(f"no such build: {what}")
    print(f"DONE {name} {what} in {time.time() - t:.0f} s", flush=True)


main()
