"""Builds the drone: blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/drones/build.py -- <root> <what> [--quick] [--nobake] [--size 2048]

    model         its atlas, <root>/Textures/Drone/drone_{base,normal,mask}.png, and <root>/Models/Robots/Drone/drone.fbx, no skeleton:
                  Body, Rotor0..3, EyeBall and Eye (the camera turns in its socket), Launcher and Net (they swing under the belly;
                  the net is gone once thrown). And <root>/drone.blend, the same with its maps, for rigid_shots.py
    check         moves that game mesh as the game does and prints what cuts into what (GAZE, SWING: DroneFlight's limits)
    draft         no baking: the dense shapes as they are, <root>/draft.blend, for a first look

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
from guards import bake                                             # noqa: E402
from guards.kit import PARTS                                        # noqa: E402
from drones import drone                                            # noqa: E402

GAZE = 5                                                            # degrees the camera turns in its socket (DroneFlight.MaxGaze)
SWING = 9                                                           # degrees the net's tube swings (DroneFlight.MaxSwing)


def baked_with(p):
    return {"Body": "still", "Launcher": "launcher", "Net": "net"}.get(p.bind, "moving")


def model(root, size, quick, nobake):
    lens = rigid.shapes(drone.build, baked_with)
    lens.hi.hide_render = True
    whole, parts, part_of, uvs = bake.join("Drone")
    bake.unwrap(whole, parts, part_of, uvs, size, [])
    maps = os.path.join(root, "Textures", "Drone")
    if not nobake:
        rigid.bake_all(whole, parts, part_of, "Drone", size, maps, quick, "drone", baked_with)
    roles = np.array([p.bind for p in parts])[part_of]
    out = [rigid.object_of(whole.data, roles == r, r)[0] for r in sorted(set(roles))]
    eye = rigid.mesh_of(lens, "Eye")
    for o in list(bpy.data.objects):
        if o not in out and o is not eye:
            bpy.data.objects.remove(o)
    bpy.context.scene.collection.objects.link(eye)
    baked, lit = rigid.baked_material(maps, "drone"), rigid.lens_material()
    for o in [*out, eye]:
        o.data.materials.clear()
        o.data.materials.append(lit if o is eye else baked)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "drone.blend"), compress=True)
    path = os.path.join(root, "Models", "Robots", "Drone", "drone.fbx")
    rigid.export(path, [*out, eye])
    print("WROTE", path, sum(len(o.data.polygons) for o in [*out, eye]), "triangles")


def checked(root):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(root, "drone.blend"))
    shape = {o.name: ([v.co.copy() for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons]) for o in bpy.data.objects if o.type == "MESH"}
    tree = lambda n, X: BVHTree.FromPolygons([X @ v for v in shape[n][0]], shape[n][1])
    turned = lambda p, x, y: M.Translation(p) @ M.Rotation(math.radians(x), 4, "X") @ M.Rotation(math.radians(y), 4, "Y") @ M.Translation(-V(p))
    body, cuts = tree("Body", M()), {}
    middle = [sum((shape["Body"][0][i] for i in f), V()) / len(f) for f in shape["Body"][1]]
    # (where a part is held it goes into the body for good: a shaft in its motor, the eyeball in its cup, the tube's plate on the belly's)
    held = {"spins": lambda q: min(math.hypot(q.x - h.x, q.y - h.y) for h in drone.HUBS) < .016,
            "looks": lambda q: (q - drone.EYE_AT).length < .066,
            "swings": lambda q: q.z > drone.NET_AT.z - .026}

    def cut(what, a, ta, b, tb):
        for i, j in ta.overlap(tb):
            if not held[what](middle[j]):
                cuts.setdefault((what, a, b), []).append(middle[j])
    for k, hub in enumerate(drone.HUBS):
        for a in range(0, 180, 6):
            n = f"Rotor{k}"
            cut("spins", n, tree(n, M.Translation(hub) @ M.Rotation(math.radians(a), 4, "Z") @ M.Translation(-hub)), "Body", body)
    for x in (-1, 0, 1):
        for y in (-1, 0, 1):
            for n in ("Launcher", "Net"):
                cut("swings", n, tree(n, turned(drone.NET_AT, SWING * x, SWING * y)), "Body", body)
            z = M.Translation(drone.EYE_AT) @ M.Rotation(math.radians(GAZE * x), 4, "X") @ M.Rotation(math.radians(GAZE * y), 4, "Z") @ M.Translation(-drone.EYE_AT)
            cut("looks", "EyeBall", tree("EyeBall", z), "Body", body)
    for key, at in sorted(cuts.items()):
        lo, hi = (tuple(round(f(p[i] for p in at), 3) for i in range(3)) for f in (min, max))
        print("CUTS", *key, len(at), "faces at", lo, hi)
    print("CUTS IN ALL", len(cuts))


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root, what, t = os.path.abspath(args[0]), args[1], time.time()
    size = int(args[args.index("--size") + 1]) if "--size" in args else 2048
    os.makedirs(root, exist_ok=True)
    if what == "check":
        checked(root)
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if what == "model":
        model(root, size, "--quick" in args, "--nobake" in args)
    elif what == "draft":
        rigid.shapes(drone.build, baked_with)
        for p in PARTS:
            p.hi.name = p.bind
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "draft.blend"), compress=True)
    else:
        sys.exit(f"no such build: {what}")
    print(f"DONE {what} in {time.time() - t:.0f} s", flush=True)


main()
