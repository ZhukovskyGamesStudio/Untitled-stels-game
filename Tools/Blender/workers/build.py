"""Builds the worker: blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/workers/build.py -- <root> <what> [--quick] [--nobake] [--size 2048]

    cab, works    an atlas each, <root>/Textures/Worker/worker_<what>_{base,normal,mask}.png, and <root>/<what>.blend, its game mesh:
                  the cab with all that is on it; the rest (what is in it and under it, the bed, the wheels, the arm). May run side by side.
    model         <root>/Models/Robots/Worker/worker.fbx out of the two, no skeleton: Body and BodyWorks (what rides on the springs),
                  AccentWheel0..3, Axles (they stay with the wheels), Eye (the lens), and the arm straight up over its shoulder, as
                  WorkerBuilder hangs it: ArmUpper, ArmFore, ArmHand, ArmFingerL, ArmFingerR.
                  And <root>/worker.blend, the same with its maps and the arm at rest, for workers/shots.py
    check         moves that game mesh as the game does and prints what cuts into what: the arm through every motion of CargoMotion,
                  the front wheels turned, the body down on its springs (TRAVEL, STEER: TruckRide's limits)
    draft         no baking: the dense shapes as they are, <root>/draft.blend, for a first look

--quick: fewer samples. --nobake: the maps stay as they are (only if no shape and no material changed).
meshfix is not run: it moves pieces, and the maps are baked for where they are."""
import math
import os
import shutil
import sys
import tempfile
import time

import bpy
import numpy as np
from mathutils import Matrix as M, Vector as V
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from guards import bake, kit                                        # noqa: E402
from guards.kit import PARTS                                        # noqa: E402
from nurses import stuff                                            # noqa: E402
from workers import truck                                           # noqa: E402

ARM = ("ArmUpper", "ArmFore", "ArmHand", "ArmFingerL", "ArmFingerR")
STEER = 12                                                          # degrees the front wheels turn (TruckRide.MaxSteer)
TRAVEL = [(.014, p, 0) for p in (2, -2)] + [(.014, 0, r) for r in (2, -2)] + [(.0045, p, r) for p in (2, -2) for r in (2, -2)]     # metres down, degrees of pitch and roll (TruckRide)
ALWAYS = {("ArmUpper", "Body"), ("ArmFore", "ArmUpper"), ("ArmHand", "ArmFore"), ("ArmFingerL", "ArmHand"), ("ArmFingerR", "ArmHand")}     # joints


def baked_with(p):
    """What moves over something is not baked with it, or it leaves its shadow there; what is far apart may go together."""
    return "still" if p.bind in ("Body", "Axles") else "fore" if p.bind == "ArmFore" else "moving"


def object_of(me, take, name):
    """The faces of the joined mesh whose vertices are in `take`, as an object of their own; with them the vertices' numbers."""
    ids = np.nonzero(take)[0]
    new = np.full(len(take), -1)
    new[ids] = np.arange(len(ids))
    fs = [p for p in me.polygons if take[p.vertices[0]]]
    out = bpy.data.meshes.new(name)
    out.from_pydata([me.vertices[int(i)].co[:] for i in ids], [], [[int(new[v]) for v in f.vertices] for f in fs])
    old = me.uv_layers["UV"].data
    out.uv_layers.new(name="UV").data.foreach_set("uv", [c for f in fs for k in f.loop_indices for c in old[k].uv])
    out.polygons.foreach_set("use_smooth", [True] * len(fs))
    out.set_sharp_from_angle(angle=np.radians(48))
    ob = bpy.data.objects.new(name, out)
    bpy.context.scene.collection.objects.link(ob)
    return ob, ids


def pixels(path):
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    a = bake._pixels(img)
    bpy.data.images.remove(img)
    return a


WRITE = bake.write


def print_missed(parts, part_of):
    """The next bake also says which parts the rays found no shape for."""
    def write(got, deep, o, size, path, name):
        face = bake._drawn(o, size)
        far = (face >= 0) & deep[face]
        lost = (face >= 0) & (np.where(far, got["colour", "far"][..., 3], got["colour", "near"][..., 3]) <= .5)
        part = np.array([part_of[p.vertices[0]] for p in o.data.polygons])
        n = np.bincount(part[face[lost]], minlength=len(parts))
        whole = np.bincount(part[face[face >= 0]], minlength=len(parts))
        for i in np.argsort(-n)[:12]:
            c = np.mean(parts[i].lo[0], 0)
            print("MISSED", name, parts[i].bind, parts[i].hi_name, tuple(c.round(2)), f"{n[i]} of {whole[i]} texels, {n[i] / max(1, (face >= 0).sum()):.2%} of all")
        return WRITE(got, deep, o, size, path, name)
    bake.write = write


def bake_all(whole, parts, part_of, group, size, path, quick):
    """Every group's bake put into one atlas: each texel from the bake of the face it lies on."""
    of = [baked_with(p) for p in parts]
    kinds, groups = sorted(set(of)), sorted({(p.group, baked_with(p)) for p in PARTS})
    alone = tempfile.mkdtemp(prefix="worker_")
    dense = {}
    for g, k in groups:
        for p in PARTS:
            if p.group == g and baked_with(p) == k:
                p.group = f"{g}_{k}"
        dense[g, k] = bake.dense(f"{g}_{k}")
    whole.hide_render = True
    for k in kinds:
        for j, d in dense.items():
            d.hide_render = j[1] != k                               # (the other atlas's shapes darken it too)
        sub, ids = object_of(whole.data, np.array([o == k for o in of])[part_of], k + "_lo")
        print_missed(parts, part_of[ids])
        bake.bake(sub, parts, part_of[ids], dense[group, k], size, alone, k, quick)
        bpy.data.objects.remove(sub)
    face = bake._drawn(whole, size)
    label = np.array([kinds.index(of[part_of[p.vertices[0]]]) for p in whole.data.polygons] + [-1])[face]
    for _ in range(12):                                             # the margins go with the island they surround
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            label = np.where(label < 0, np.roll(label, (dy, dx), (0, 1)), label)
    os.makedirs(path, exist_ok=True)
    for suffix, empty in (("base", (.05, .05, .05, 1)), ("normal", (.5, .5, 1, 1)), ("mask", (0, 1, 0, .4))):
        out = np.zeros((size, size, 4), np.float32)
        out[...] = empty
        for i, k in enumerate(kinds):
            out[label == i] = pixels(os.path.join(alone, f"{k}_{suffix}.png"))[label == i]
        img = bpy.data.images.new(suffix + "_all", size, size, alpha=suffix == "mask")
        img.colorspace_settings.name = "Non-Color"
        img.alpha_mode = "CHANNEL_PACKED"
        img.pixels.foreach_set(out.ravel())
        img.filepath_raw = os.path.join(path, f"worker_{group.lower()}_{suffix}.png")
        img.file_format = "PNG"
        img.save()
    shutil.rmtree(alone)
    for d in dense.values():
        bpy.data.objects.remove(d)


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


def one(a, b):
    bpy.ops.object.select_all(action="DESELECT")
    a.select_set(True)
    b.select_set(True)
    bpy.context.view_layer.objects.active = a
    bpy.ops.object.join()
    return a


def checked(root):
    """What the built model does when it moves, from worker.blend."""
    bpy.ops.wm.open_mainfile(filepath=os.path.join(root, "worker.blend"))
    objects = {o.name: o for o in bpy.data.objects if o.type == "MESH"}
    objects["Body"] = one(objects["Body"], objects.pop("BodyWorks"))
    for n, X in standing(truck.REST).items():
        objects[n].data.transform(X)
    moves_freely(objects)


# --------------------------------------------------------------------------- the files

def baked_material(path, atlas):
    m = bpy.data.materials.new("worker_" + atlas)
    m.use_nodes = True
    t, b = m.node_tree, kit.principled(m)
    tex = {}
    for k in ("base", "normal", "mask"):
        tex[k] = t.nodes.new("ShaderNodeTexImage")
        tex[k].image = bpy.data.images.load(os.path.join(path, f"worker_{atlas}_{k}.png"))
        tex[k].image.colorspace_settings.name = "sRGB" if k == "base" else "Non-Color"
    tex["mask"].image.alpha_mode = "CHANNEL_PACKED"
    sep, inv, nm = (t.nodes.new("ShaderNode" + n) for n in ("SeparateColor", "Invert", "NormalMap"))
    link = t.links.new
    link(tex["base"].outputs[0], b.inputs["Base Color"])
    link(tex["mask"].outputs[0], sep.inputs[0])
    link(sep.outputs[0], b.inputs["Metallic"])
    link(tex["mask"].outputs[1], inv.inputs[1])
    link(inv.outputs[0], b.inputs["Roughness"])
    link(tex["normal"].outputs[0], nm.inputs[1])
    link(nm.outputs[0], b.inputs["Normal"])
    return m


def export(path, objects):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.hide_render = False
        o.data.materials.clear()
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             object_types={"MESH"}, use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=False, add_leaf_bones=False, bake_anim=False)


def shapes():
    kit._sides, kit.prof = stuff.sides, stuff.prof
    truck.build()
    stuff.outward()
    lens = next(p for p in PARTS if p.bind == "Eye")
    PARTS.remove(lens)
    stuff.clearance(baked_with)
    count = {}
    for p in PARTS + [lens]:
        p.hi_name = p.hi.data.materials[0].name
        count[p.bind] = count.get(p.bind, 0) + (len(p.lo[1]) if p.lo else 0)
    print("GAME MESH", sum(count.values()), count, flush=True)
    return lens


def atlas(root, group, size, quick, nobake):
    lens = shapes()
    lens.hi.hide_render = True
    whole, parts, part_of, uvs = bake.join(group)
    others = [bake.join(g)[0] for g in sorted({p.group for p in PARTS} - {group})]
    bake.unwrap(whole, parts, part_of, uvs, size, others)
    for o in others:
        bpy.data.objects.remove(o)
    if not nobake:
        bake_all(whole, parts, part_of, group, size, os.path.join(root, "Textures", "Worker"), quick)
    roles = np.array([p.bind for p in parts])[part_of]
    name = lambda r: "BodyWorks" if group == "Works" and r == "Body" else r
    out = {object_of(whole.data, roles == r, name(r))[0] for r in sorted(set(roles))}
    if group == "Cab":
        eye = bpy.data.meshes.new("Eye")
        eye.from_pydata([tuple(v) for v in lens.lo[0]], [], [tuple(f) for f in lens.lo[1]])
        eye.polygons.foreach_set("use_smooth", [True] * len(eye.polygons))
        out.add(bpy.data.objects.new("Eye", eye))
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
    lit = kit.flat("lit", (.02, .03, .03), .1)
    kit.principled(lit).inputs["Emission Color"].default_value = (.10, .62, .80, 1)
    kit.principled(lit).inputs["Emission Strength"].default_value = 2.2
    looks = {"": lit, **{a: baked_material(path, a) for a in ("cab", "works")}}
    for o in objects.values():
        o.data.materials.clear()
        o.data.materials.append(looks[o["atlas"]])
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "worker.blend"), compress=True)
    for n, X in standing(truck.REST).items():
        objects[n].data.transform(X)
    out = os.path.join(root, "Models", "Robots", "Worker", "worker.fbx")
    export(out, objects.values())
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
        shapes()
        for p in PARTS:
            p.hi.name = p.bind
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "draft.blend"), compress=True)
    else:
        sys.exit(f"no such build: {what}")
    print(f"DONE {what} in {time.time() - t:.0f} s", flush=True)


main()
