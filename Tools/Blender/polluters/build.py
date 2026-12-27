"""Builds the polluter: blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/polluters/build.py -- <root> <what> [--quick] [--nobake] [--size 2048]

    model         its atlas, <root>/Textures/Polluter/polluter_{base,normal,mask}.png, and <root>/Models/Robots/Polluter/polluter.fbx, no
                  skeleton: Body, Lid, Door, Drum, Pulley, RollerA, RollerB, Crank, Knob, EyeBall and Eye (they ride on the springs),
                  AccentWheel0..3 and Axles (they stay on the floor), and the bare surfaces the goo runs over when it pours, which
                  are not baked: GooFilm, GooStream, GooPool (washer.liquid). And <root>/polluter.blend, the same with its maps but
                  without the goo's, for rigid_shots.py
    check         moves that game mesh as the game does and prints what cuts into what (SHAKE, DOOR, LID, LOOK: WasherSpin's limits)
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
from polluters import washer                                        # noqa: E402

SHAKE = (.004, 1.0)                                                 # metres each way, degrees of tilt (WasherSpin.MaxShift, MaxTip)
DOOR, LID, LOOK = 12, 7, 9                                          # degrees they swing each way (WasherSpin.MaxDoor, MaxLid, MaxGaze)
TURNS = {"Drum": 13, "Pulley": 14, "RollerA": 15, "RollerB": 16, "Crank": 17, "Knob": 18}


def baked_with(p):
    """What moves over something is not baked with it; what is far apart may go together."""
    return {"Body": "still", "Axles": "still", "Drum": "drum", "Door": "lids", "Lid": "lids", "RollerB": "upper"}.get(p.bind, "moving")


def model(root, size, quick, nobake):
    lens = rigid.shapes(washer.build, baked_with)
    lens.hi.hide_render = True
    whole, parts, part_of, uvs = bake.join("Washer")
    bake.unwrap(whole, parts, part_of, uvs, size, [])
    maps = os.path.join(root, "Textures", "Polluter")
    if not nobake:
        rigid.bake_all(whole, parts, part_of, "Washer", size, maps, quick, "polluter", baked_with)
    roles = np.array([p.bind for p in parts])[part_of]
    out = [rigid.object_of(whole.data, roles == r, r)[0] for r in sorted(set(roles))]
    eye = rigid.mesh_of(lens, "Eye")
    for o in list(bpy.data.objects):
        if o not in out and o is not eye:
            bpy.data.objects.remove(o)
    bpy.context.scene.collection.objects.link(eye)
    baked, lit = rigid.baked_material(maps, "polluter"), rigid.lens_material()
    for o in [*out, eye]:
        o.data.materials.clear()
        o.data.materials.append(lit if o is eye else baked)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "polluter.blend"), compress=True)
    goo = washer.liquid()
    for o in goo:
        bpy.context.scene.collection.objects.link(o)
        print("LIQUID", o.name, 2 * len(o.data.polygons), "triangles")
    path = os.path.join(root, "Models", "Robots", "Polluter", "polluter.fbx")
    rigid.export(path, [*out, eye, *goo])
    print("WROTE", path, sum(len(o.data.polygons) for o in [*out, eye]), "triangles without the goo")


def checked(root):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(root, "polluter.blend"))
    shape = {o.name: ([v.co.copy() for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons]) for o in bpy.data.objects if o.type == "MESH"}
    tree = lambda n, X=M(): BVHTree.FromPolygons([X @ v for v in shape[n][0]], shape[n][1])
    about = lambda p, R_: M.Translation(p) @ R_.to_4x4() @ M.Translation(-V(p))
    fixed = {n: tree(n) for n in shape}
    middle = {n: [sum((vs[i] for i in f), V()) / len(f) for f in fs] for n, (vs, fs) in shape.items()}
    cuts = {}
    w = washer
    across = (w.WRINGER.to_3x3() @ V((1, 0, 0))).normalized()
    nip = lambda k: lambda q: abs((w.WRINGER.inverted() @ q).x) > .128 or (w.WRINGER.to_3x3().inverted() @ (q - w.ROLLERS[k])).yz.length < .046       # (the rag is squeezed between them)
    # what turns: about what point, about what axis, and where it is held (there it goes into its neighbour for good)
    spin = {"Drum": (w.MOUTH, V((0, 1, 0)), lambda q: q.y > -.03), "Pulley": (w.PULLEY, V((1, 0, 0)), lambda q: q.x < -.232 or math.hypot(q.y - w.PULLEY.y, q.z - w.PULLEY.z) < .02),
            "Knob": (w.KNOB, V((0, 1, 0)), lambda q: q.y > w.KNOB.y - .006), "Crank": (w.CRANK_AT, across, lambda q: (q - w.CRANK_AT).length < .03),
            "RollerA": (w.ROLLERS[0], across, nip(0)),
            "RollerB": (w.ROLLERS[1], across, nip(1))}

    def cut(what, a, ta, b, held=lambda q: False):
        for i, j in ta.overlap(fixed[b]):
            if not held(middle[b][j]):
                cuts.setdefault((what, a, b), []).append(middle[b][j])
    for n, (p, axis, held) in spin.items():
        for a in range(0, 360, TURNS[n]):
            t = tree(n, about(p, M.Rotation(math.radians(a), 3, axis)))
            for b in ("Body", "Lid", "EyeBall"):
                cut("turns", n, t, b, held)
    for k, hub in enumerate(w.WHEELS):
        n = f"AccentWheel{k}"
        for a in range(0, 360, 20):
            t = tree(n, about(hub, M.Rotation(math.radians(a), 3, "X")))
            cut("rolls", n, t, "Axles", lambda q: abs(q.y - hub.y) < .03 and abs(q.z - hub.z) < .03)
            cut("rolls", n, t, "Body")
            cut("rolls", n, t, "Door")
    for s in (-1, 0, 1):
        t = tree("Door", about(w.DOOR_AT, M.Rotation(math.radians(DOOR * s), 3, "Z")))
        cut("flaps", "Door", t, "Body", lambda q: math.hypot(q.x - w.DOOR_AT.x, q.y - w.DOOR_AT.y) < .045)
        t = tree("Lid", about(w.LID_AT, M.Rotation(math.radians(LID * s), 3, "X")))
        cut("flaps", "Lid", t, "Body", lambda q: abs(q.y - w.LID_AT.y) < .035 and abs(q.z - w.LID_AT.z) < .035)
        for u in (-1, 0, 1):
            t = tree("EyeBall", about(w.EYE_AT, (M.Rotation(math.radians(LOOK * s), 3, "X") @ M.Rotation(math.radians(LOOK * u), 3, "Z"))))
            cut("looks", "EyeBall", t, "Body", lambda q: q.y > w.EYE_AT.y + .006)
    d, tip = SHAKE
    for x in (-1, 0, 1):
        for z in (-1, 0, 1):
            for r in (-1, 0, 1):
                X = M.Translation((x * d, 0, z * d)) @ about((0, 0, w.WHEEL_R), M.Rotation(math.radians(tip * r), 3, "Y"))
                for n in ("Body", "Door", "Crank"):
                    t = tree(n, X)
                    for k in range(4):
                        cut("shakes", n, t, f"AccentWheel{k}")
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
        rigid.shapes(washer.build, baked_with)
        for p in PARTS:
            p.hi.name = p.bind
        for o in washer.liquid():
            bpy.context.scene.collection.objects.link(o)
            o.hide_render = True
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "draft.blend"), compress=True)
    else:
        sys.exit(f"no such build: {what}")
    print(f"DONE {what} in {time.time() - t:.0f} s", flush=True)


main()
