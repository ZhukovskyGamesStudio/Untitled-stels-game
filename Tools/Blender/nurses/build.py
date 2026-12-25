"""Builds the nurses: blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/nurses/build.py -- <root> <what> [--draft] [--size 2048] [--quick] [--nobake] [--still]

One machine wears three dresses (LOOKS), so <what> is built in turn:
    machine                  <root>/Textures/Nurse/nurse_machine_{base,normal,mask}.png, the maps of every Accent… part, and
                             <root>/machine.blend, its game mesh for the dresses' models. First.
    uniform, corset, micro   the maps of the look's Body… parts, nurse_<look>_…, and its model <root>/Models/Robots/<file>.fbx
                             (rigged as <root>/<look>_rig.blend too, without the takes). May run side by side.

A model: the skeleton "Rig" with every take (rig.py, acts.py, draws.py, blows.py); on it the skins "Accent" (the machine), "Body" (the
dress) and "SerumToolFore"; and what the game hangs on the bones itself, each with its origin where it turns: "Eye" (it looks
along its z), "AccentWheel0", "AccentHammerBelt", "AccentHammerHand", "SerumVials" (RIGID says on which).

--draft: no baking — the look's dense shapes as they are, <root>/<look>.blend, for a first look.
--quick: fewer samples, for looking.
--nobake: the maps stay as they are (they belong to the shapes: after a change of those, bake).
--still: no takes in the model.

The machine is baked undressed: what a dress lays on it in the shade is left to the game's own light.
meshfix is not run: it moves pieces, and the maps are baked for where they are. `review.py` on the FBX finds loose ones."""
import hashlib
import os
import shutil
import sys
import tempfile
import time

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from guards import bake, kit                                        # noqa: E402
from guards.kit import M, PARTS                                     # noqa: E402
from nurses import acts, blows, brace, dress, draws, machine, rig, short, stuff, uniform  # noqa: E402

LOOKS = {"uniform": (uniform, "robot_nurse"), "corset": (brace, "robot_nurse_corset"), "micro": (short, "robot_nurse_micro")}
TAKES = {**acts.TAKES, **draws.TAKES, **blows.TAKES}
MOST_BONES = 4                                                      # that the game lets a vertex follow
RIGID = {"Eye": "head", "AccentWheel0": "wheel", "AccentHammerBelt": "hammer_belt", "AccentHammerHand": "hammer", "SerumVials": "pelvis"}


def mover(role):
    """What moves by itself is baked by itself: it must leave no shadow on what it moves over."""
    return "wheel" if "Wheel" in role else "hammer" if "Hammer" in role else "arms" if "Arm" in role or "Tool" in role else "still"


def kind(p):
    """What a part is baked with: its mover's parts, or alone, if a dress may leave it out — it must leave no trace on what is under it."""
    return tag(p) or mover(p.bind)


def tag(p):
    return getattr(p, "tag", "")


def subset(o, parts, part_of, wanted, name):
    """The faces of o whose part is wanted, as an object of their own; with them its part_of."""
    me = o.data
    take = np.array([wanted(p) for p in parts])[part_of]
    ids = np.nonzero(take)[0]
    new = np.full(len(take), -1)
    new[ids] = np.arange(len(ids))
    fs = [p for p in me.polygons if take[p.vertices[0]]]
    out = bpy.data.meshes.new(name)
    out.from_pydata([me.vertices[int(i)].co[:] for i in ids], [], [[int(new[v]) for v in f.vertices] for f in fs])
    layer = out.uv_layers.new(name="UV")
    old = me.uv_layers["UV"].data
    layer.data.foreach_set("uv", [c for f in fs for k in f.loop_indices for c in old[k].uv])
    out.polygons.foreach_set("use_smooth", [True] * len(fs))
    out.set_sharp_from_angle(angle=np.radians(48))
    ob = bpy.data.objects.new(name, out)
    bpy.context.scene.collection.objects.link(ob)
    weigh(ob, parts, part_of[ids])
    return ob, part_of[ids]


def weigh(o, parts, part_of):
    """The mesh's weights, every vertex by its part's bones (stuff.to)."""
    co = np.empty(len(o.data.vertices) * 3)
    o.data.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    for i in sorted(set(part_of.tolist())):
        ids, bone = np.nonzero(part_of == i)[0], getattr(parts[i].bind, "bone", None)
        if bone is None:
            sys.exit(f"a shape of {parts[i].bind} at {co[ids].mean(0).round(2)} has no bone")
        shares = {bone: np.ones(len(ids))} if isinstance(bone, str) else bone(co[ids])
        k = np.array(list(shares.values()))
        if len(k) > MOST_BONES:                                     # the least of too many fade out evenly: no seam where they stop
            k = np.maximum(0, k - np.sort(k, 0)[-MOST_BONES - 1])
        k = np.where(k < .004, 0, k)
        for name, share in zip(shares, k / k.sum(0)):
            g = o.vertex_groups.get(name) or o.vertex_groups.new(name=name)
            for v, w in zip(ids, share):
                if w:
                    g.add([int(v)], float(w), "REPLACE")


def solids():
    out = {}
    for role, me in {**machine.loose(), **dress.loose()}.items():
        out[role] = bpy.data.objects.new(role, me)
        bpy.context.scene.collection.objects.link(out[role])
    return out


def pixels(path):
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    a = bake._pixels(img)
    bpy.data.images.remove(img)
    return a


def compose(whole, parts, part_of, kinds, size, path, alone, name):
    """The movers' maps, each baked alone, put into one: every texel from the bake of the face it lies on."""
    face = bake._drawn(whole, size)
    kind_of = np.array([kinds.index(kind(parts[part_of[p.vertices[0]]])) for p in whole.data.polygons] + [-1])
    label = kind_of[face]
    for _ in range(12):                                             # the margins go with the island they surround
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            near = np.roll(label, (dy, dx), (0, 1))
            label = np.where(label < 0, near, label)
    for suffix in ("base", "normal", "mask"):
        out = np.zeros((size, size, 4), np.float32)
        out[...] = {"base": (.05, .05, .05, 1), "normal": (.5, .5, 1, 1), "mask": (0, 1, 0, .4)}[suffix]
        for i, k in enumerate(kinds):
            f = os.path.join(alone, f"{name}_{k}_{suffix}.png")
            out[label == i] = pixels(f)[label == i]
        img = bpy.data.images.new(f"{name}_{suffix}_all", size, size, alpha=suffix == "mask")
        img.colorspace_settings.name = "Non-Color"
        img.alpha_mode = "CHANNEL_PACKED"
        img.pixels.foreach_set(out.ravel())
        img.filepath_raw = os.path.join(path, f"{name}_{suffix}.png")
        img.file_format = "PNG"
        img.save()


def baked(root, group, name, size, quick, nobake):
    """Bakes one group's atlas; the other one darkens it, if it is in the scene. Returns its whole game mesh, with its parts.
    The dense shapes are gone after it."""
    o, parts, part_of, uvs = bake.join(group)
    others = [bake.join(g)[0] for g in sorted({p.group for p in PARTS} - {group})]
    bake.unwrap(o, parts, part_of, uvs, size, others)
    for x in others:
        bpy.data.objects.remove(x)
    if nobake:
        for p in PARTS:
            bpy.data.objects.remove(p.hi)
        return o, parts, part_of
    path, alone = os.path.join(root, "Textures", "Nurse"), tempfile.mkdtemp(prefix="nurse_")
    os.makedirs(path, exist_ok=True)
    o.hide_render = True
    dense = {}                                                      # the dense shapes of each mover of each group as one object
    moves = {(p.group, kind(p)): (mover(p.bind), tag(p)) for p in PARTS}
    for g, k in sorted(moves):
        his = [p for p in PARTS if p.group == g and kind(p) == k]
        for p in his:
            p.group = f"{g}_{k}"
        dense[g, k] = bake.dense(f"{g}_{k}")
    kinds = [k for g, k in dense if g == group]
    for k in kinds:
        for (g, j), d in dense.items():
            # what moves with it darkens it, the other group's shapes too — but not what a dress may leave out
            d.hide_render = moves[g, j][0] != moves[group, k][0] or g == group and j != k and moves[g, j][1] != ""
        sub, sub_of = subset(o, parts, part_of, lambda p: kind(p) == k, f"{group}_{k}_lo")
        bake.bake(sub, parts, sub_of, dense[group, k], size, alone, f"{name}_{k}", quick)
        bpy.data.objects.remove(sub)
    compose(o, parts, part_of, kinds, size, path, alone, name)
    shutil.rmtree(alone)
    for d in dense.values():
        bpy.data.objects.remove(d)
    return o, parts, part_of


def split(o, parts, part_of, key):
    """The mesh taken apart: one object for each key(part)."""
    out = {k: subset(o, parts, part_of, lambda p: key(p) == k, k)[0] for k in sorted({key(p) for p in parts})}
    bpy.data.objects.remove(o)
    return out


def shapes(look):
    """All the shapes of a look; the machine's hidden ones too. Returns where the mallet hangs."""
    kit.PARTS.clear()
    stuff.materials(look.SEED)
    kit._sides, kit.prof = stuff.sides, stuff.prof
    belt = dress.build(look)
    machine.build(belt)
    stuff.outward()
    stuff.clearance(lambda p: (p.group, kind(p)))
    return belt


def made_by(belt):
    """What the machine's mesh and maps come from, as a short word: a look joined to an older machine would wear wrong maps."""
    word = hashlib.sha1(repr([[round(x, 6) for x in row] for row in belt]).encode())
    for f in (machine.__file__, stuff.__file__, kit.__file__, bake.__file__):
        with open(f, "rb") as text:
            word.update(text.read())
    return word.hexdigest()[:12]


def undressed(kept, belt, hides):
    """The machine's game mesh without the parts a dress leaves out."""
    if not os.path.exists(kept):
        sys.exit("no machine yet: build `machine` first")
    with bpy.data.libraries.load(kept) as (src, dst):
        dst.objects = [n for n in src.objects if n.split("#")[1] not in hides]
    if any(o.get("made_by") != made_by(belt) for o in dst.objects):
        sys.exit("the machine's scripts have changed since it was baked: build `machine` first, then every look")
    return dst.objects


def drop(hidden):
    for p in [p for p in PARTS if hidden(p)]:
        PARTS.remove(p)
        bpy.data.objects.remove(p.hi)


def joined(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1:
        bpy.ops.object.join()
    objects[0].name = objects[0].data.name = name
    return objects[0]


def rigged(pieces, belt):
    """A look's model out of its pieces (role, object): the skeleton, the skins on it, the rigid parts. Returns (rig, skins, rigid)."""
    skins, rigid = {}, {}
    for role, o in pieces:
        into, key = (rigid, role) if role in RIGID else (skins, "Accent" if role.startswith("Accent") else "Body" if role.startswith("Body") else role)
        into.setdefault(key, []).append(o)
    skins, rigid = ({k: joined(v, k) for k, v in d.items()} for d in (skins, rigid))
    hand = rigid["AccentHammerBelt"].copy()
    hand.data = hand.data.copy()
    hand.data.transform(rig.IN_FIST @ belt.inverted())               # (the same mallet: at the grab the game shows this one for that)
    bpy.context.scene.collection.objects.link(hand)
    hand.name = hand.data.name = "AccentHammerHand"
    rigid["AccentHammerHand"] = hand
    turns = {"Eye": machine.CAMERA.normalized()}
    for role, o in rigid.items():
        X = turns.get(role) or M.Translation(rig.BONES[RIGID[role]][1])
        o.data.transform(X.inverted())
        o.matrix_world = X
        o.vertex_groups.clear()
    r = rig.skeleton()
    serum = skins["SerumToolFore"]
    inner = machine.SYRINGE.inverted()
    for v in serum.data.vertices:                                   # the dose is pressed out from below
        bone = "syringe" if (inner @ v.co).z > .1 else "plunger"
        (serum.vertex_groups.get(bone) or serum.vertex_groups.new(name=bone)).add([v.index], 1.0, "REPLACE")
    for o in skins.values():
        o.parent = r
        o.modifiers.new("Rig", "ARMATURE").object = r
    for o in (*skins.values(), *rigid.values()):
        o.data.materials.clear()
    return r, skins, rigid


def export(path, r, objects, takes):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in [r, *objects]:
        o.hide_render = False
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=False, add_leaf_bones=False, use_armature_deform_only=False,
                             bake_anim=takes, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root, what = os.path.abspath(args[0]), args[1]
    size, quick = int(args[args.index("--size") + 1]) if "--size" in args else 2048, "--quick" in args
    if what != "machine" and what not in LOOKS or what == "machine" and "--draft" in args:
        sys.exit(f"no such build: {' '.join(args[1:])} (machine, or one of {', '.join(LOOKS)} with or without --draft)")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(root, exist_ok=True)
    t = time.time()
    look, file = LOOKS["uniform" if what == "machine" else what]
    belt = shapes(look)
    drop((lambda p: p.group != "Machine") if what == "machine" else lambda p: tag(p) in look.HIDES)
    count = {}
    for p in PARTS:
        if p.lo:
            count[p.bind] = count.get(p.bind, 0) + len(p.lo[1])
    print("GAME MESH", sum(count.values()), count)
    print(f"SHAPES {len(PARTS)} in {time.time() - t:.0f} s", flush=True)
    kept = os.path.join(root, "machine.blend")
    if what == "machine":
        out = split(*baked(root, "Machine", "nurse_machine", size, quick, "--nobake" in args), lambda p: f"{p.bind}#{tag(p)}")
        for o in out.values():
            o["made_by"] = made_by(belt)
        bpy.data.libraries.write(kept, set(out.values()), compress=True)
        return
    if "--draft" in args:
        solids()
        for p in PARTS:
            p.hi.name = p.bind
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, what + ".blend"), compress=True)
        return
    pieces = [(o.name.split("#")[0], o) for o in undressed(kept, belt, look.HIDES)]
    for _, o in pieces:
        bpy.context.scene.collection.objects.link(o)
    pieces += split(*baked(root, "Dress", "nurse_" + what, size, quick, "--nobake" in args), lambda p: p.bind).items()
    pieces += solids().items()
    PARTS.clear()
    r, skins, rigid = rigged(pieces, belt)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, what + "_rig.blend"), compress=True)
    objects = [*skins.values(), *rigid.values()]
    out = os.path.join(root, "Models", "Robots", file + ".fbx")
    if "--still" not in args:
        rig.animate(r, TAKES)
    export(out, r, objects, "--still" not in args)
    print("WROTE", out, sum(len(o.data.polygons) for o in objects), "triangles,", {o.name: len(o.data.polygons) for o in objects}, f"in {time.time() - t:.0f} s")

main()
