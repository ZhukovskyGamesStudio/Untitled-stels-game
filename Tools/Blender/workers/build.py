"""Builds the worker: blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/workers/build.py -- <root> <what> [--quick] [--nobake] [--size 2048]

    cab, works    an atlas each, <root>/Textures/Worker/worker_<what>_{base,normal,mask}.png, and <root>/<what>.blend, its game mesh:
                  the cab with all that is on it; the rest (what is in it and under it, the bed, the wheels, the arm). May run side by side.
    model         <root>/Models/Robots/Worker/worker.fbx out of the two, no skeleton: Body and BodyWorks (what rides on the springs),
                  AccentWheel0..3, Axles (they stay with the wheels), Eye (the lens), and the arm straight up over its shoulder, as
                  WorkerBuilder hangs it: ArmUpper, ArmFore, ArmHand, ArmFingerL, ArmFingerR.
                  And <root>/worker.blend, the same with its maps and the arm at rest, for rigid_shots.py
    check         moves that game mesh as the game does and prints what cuts into what: the arm through every motion of CargoMotion,
                  the front wheels turned, the body down on its springs (TRAVEL, STEER: TruckRide's limits)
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
from workers import truck                                           # noqa: E402

ARM = ("ArmUpper", "ArmFore", "ArmHand", "ArmFingerL", "ArmFingerR")
STEER = 12                                                          # degrees the front wheels turn (TruckRide.MaxSteer)
TRAVEL = [(.014, p, 0) for p in (2, -2)] + [(.014, 0, r) for r in (2, -2)] + [(.0045, p, r) for p in (2, -2) for r in (2, -2)]     # metres down, degrees of pitch and roll (TruckRide)
ALWAYS = {("ArmUpper", "Body"), ("ArmFore", "ArmUpper"), ("ArmHand", "ArmFore"), ("ArmFingerL", "ArmHand"), ("ArmFingerR", "ArmHand")}     # joints


def baked_with(p):
    """What moves over something is not baked with it, or it leaves its shadow there; what is far apart may go together."""
    return "still" if p.bind in ("Body", "Axles") else "fore" if p.bind == "ArmFore" else "moving"


def standing(hand):
    """For each part of the arm: from its place with the wrist at `hand` to the arm straight up over its shoulder."""
    el, up = truck.elbow(hand), V((0, 0, truck.UPPER))
    top = truck.SHOULDER + up
    level = M.Translation(top + V((0, 0, truck.FORE)) - hand)
    return {"ArmUpper": M.Translation(truck.SHOULDER) @ truck.along(truck.SHOULDER, el).inverted(),
            "ArmFore": M.Translation(top) @ truck.along(el, hand).inverted(), "ArmHand": level, "ArmFingerL": level, "ArmFingerR": level}


# --------------------------------------------------------------------------- does it move freely

def ways():
    """The wrist's places through the motions of CargoMotion (its Bezier arcs): (what, wrist)."""
    ease = lambda u: u * u * (3 - 2 * u)

    def arc(a, b, u):
        c = (a + b) / 2
        c.z = max(a.z, b.z) + 1.6
        return a * (1 - u) ** 2 + c * 2 * u * (1 - u) + b * u * u
    rest, bed = truck.REST, V((0, .30, .38 + truck.GRIP))
    ends = {"floor": V((0, -.90, .02 + truck.GRIP)), "table": V((0, -.90, .77 + truck.GRIP)), "high": V((0, -.90, 1.32 + truck.GRIP))}
    for n, e in ends.items():
        for k in range(25):
            for start in (rest, bed):
                yield n, arc(start, e, ease(k / 24))
    front = V((0, -1.15 + .42, .49 + truck.GRIP + .05))
    for k in range(25):
        yield "shelf", arc(rest, front, ease(k / 24))
        yield "shelf", front.lerp(V((0, -1.15, .49 + truck.GRIP)), k / 24)
        yield "bed", rest.lerp(bed, k / 24)
        yield "raised", rest + V((0, -.12, .30)) * (k / 24)         # ArmHabits


def reachable(p):
    d = p - truck.SHOULDER
    most = truck.UPPER + truck.FORE - .01
    return truck.SHOULDER + d * min(1, max(most, 1e-6) / d.length)


def moves_freely(objects):
    """Prints the pairs of parts that cut into each other in some pose, with how many poses and where."""
    shape = {n: ([v.co.copy() for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons]) for n, o in objects.items()}
    tree = lambda n, X: BVHTree.FromPolygons([X @ v for v in shape[n][0]], shape[n][1])
    fixed = {n: tree(n, M()) for n in shape}
    hits = {}

    def cut(what, a, ta, b, tb):
        pairs = ta.overlap(tb)
        if pairs:
            h = hits.setdefault((what, a, b), [0, V((1, 1, 1)) * 9, V((1, 1, 1)) * -9])
            h[0] += 1
            for _, f in pairs:
                c = shape[b][0][shape[b][1][f][0]]
                h[1], h[2] = V(map(min, h[1], c)), V(map(max, h[2], c))
    for what, hand in ways():
        hand = reachable(hand)
        back = {n: X.inverted() for n, X in standing(hand).items()}
        t = {n: tree(n, back[n]) for n in ARM}
        for a in ARM:
            cut(what, a, t[a], "Body", fixed["Body"]) if (a, "Body") not in ALWAYS else None
        for a, b in (("ArmHand", "ArmUpper"), ("ArmFingerL", "ArmUpper"), ("ArmFingerR", "ArmUpper"), ("ArmFingerL", "ArmFore"), ("ArmFingerR", "ArmFore")):
            cut(what, a, t[a], b, t[b])
    pivot = lambda p, R_: M.Translation(p) @ R_ @ M.Translation(-V(p))
    for k in range(4):
        n = f"AccentWheel{k}"
        hub = V((0, truck.AXLES[k // 2], truck.WHEEL_R)) + V((truck.TRACK * (1 if k % 2 else -1), 0, 0))
        for turn in ((0, -STEER, STEER) if k < 2 else (0,)):
            for spin in (0, 8):
                w = tree(n, pivot(hub, M.Rotation(math.radians(turn), 4, "Z") @ M.Rotation(math.radians(spin), 4, "X")))
                cut(f"wheel turned {turn}", n, w, "Body", fixed["Body"])
                for down, pitch, roll in TRAVEL:
                    b = M.Translation((0, 0, -down)) @ M.Rotation(math.radians(pitch), 4, "X") @ M.Rotation(math.radians(roll), 4, "Y")
                    cut(f"springs {down} {pitch} {roll}", n, w, "Body", tree("Body", b))
    for (what, a, b), (n, lo, hi) in sorted(hits.items()):
        print("CUTS", what, a, "x", b, f"{n} poses, at", tuple(round(x, 2) for x in lo), tuple(round(x, 2) for x in hi))
    print("CUTS IN ALL", len(hits))


def checked(root):
    """What the built model does when it moves, from worker.blend."""
    bpy.ops.wm.open_mainfile(filepath=os.path.join(root, "worker.blend"))
    objects = {o.name: o for o in bpy.data.objects if o.type == "MESH"}
    objects["Body"] = rigid.one(objects["Body"], objects.pop("BodyWorks"))
    for n, X in standing(truck.REST).items():
        objects[n].data.transform(X)
    moves_freely(objects)


# --------------------------------------------------------------------------- the files

def atlas(root, group, size, quick, nobake):
    lens = rigid.shapes(truck.build, baked_with)
    lens.hi.hide_render = True
    whole, parts, part_of, uvs = bake.join(group)
    others = [bake.join(g)[0] for g in sorted({p.group for p in PARTS} - {group})]
    bake.unwrap(whole, parts, part_of, uvs, size, others)
    for o in others:
        bpy.data.objects.remove(o)
    if not nobake:
        rigid.bake_all(whole, parts, part_of, group, size, os.path.join(root, "Textures", "Worker"), quick, "worker_" + group.lower(), baked_with)
    roles = np.array([p.bind for p in parts])[part_of]
    name = lambda r: "BodyWorks" if group == "Works" and r == "Body" else r
    out = {rigid.object_of(whole.data, roles == r, name(r))[0] for r in sorted(set(roles))}
    if group == "Cab":
        out.add(rigid.mesh_of(lens, "Eye"))
    for o in out:
        o["atlas"] = "" if o.name == "Eye" else group.lower()
    bpy.data.libraries.write(os.path.join(root, group.lower() + ".blend"), out, compress=True)


def model(root):
    objects = {}
    for g in ("cab", "works"):
        with bpy.data.libraries.load(os.path.join(root, g + ".blend")) as (src, dst):
            dst.objects = src.objects
        for o in dst.objects:
            bpy.context.scene.collection.objects.link(o)
            objects[o.name] = o
    path = os.path.join(root, "Textures", "Worker")
    looks = {"": rigid.lens_material(), **{a: rigid.baked_material(path, "worker_" + a) for a in ("cab", "works")}}
    for o in objects.values():
        o.data.materials.clear()
        o.data.materials.append(looks[o["atlas"]])
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "worker.blend"), compress=True)
    for n, X in standing(truck.REST).items():
        objects[n].data.transform(X)
    out = os.path.join(root, "Models", "Robots", "Worker", "worker.fbx")
    rigid.export(out, objects.values())
    print("WROTE", out, sum(len(o.data.polygons) for o in objects.values()), "triangles")


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root, what, t = os.path.abspath(args[0]), args[1], time.time()
    size = int(args[args.index("--size") + 1]) if "--size" in args else 2048
    os.makedirs(root, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if what in ("cab", "works"):
        atlas(root, what.capitalize(), size, "--quick" in args, "--nobake" in args)
    elif what == "model":
        model(root)
    elif what == "check":
        checked(root)
    elif what == "draft":
        rigid.shapes(truck.build, baked_with)
        for p in PARTS:
            p.hi.name = p.bind
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "draft.blend"), compress=True)
    else:
        sys.exit(f"no such build: {what}")
    print(f"DONE {what} in {time.time() - t:.0f} s", flush=True)


main()
