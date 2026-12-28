"""The first remade nurse (2026-12-25), kept for later: one look, no skeleton, no takes. The game shows the three looks of `nurses/build.py` instead.
`model/` holds the built model and its maps; this builds them again (never into Assets: the game's nurses have the same file names):

    blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/nurses/first/build.py -- <root> [--draft] [--size 2048] [--quick]

    <root>/Models/Robots/robot_nurse.fbx                 the game's model: its parts by the names the game's builder read then
    <root>/Textures/Nurse/<atlas>_{base,normal,mask}.png the baked maps: nurse_machine (every Accent… part), nurse_dress (Body…)

--draft: no baking — the dense shapes as they are, <root>/draft.blend, for a first look.
--quick: fewer samples, for looking.

meshfix is not run: it moves pieces, and the maps are baked for where they are. `review.py` on the FBX finds loose ones."""
import os
import shutil
import sys
import tempfile
import time

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
from guards import bake, kit                                        # noqa: E402
from guards.kit import M, PARTS                                     # noqa: E402
from nurses.first import dress, machine, stuff                      # noqa: E402

ATLAS = {"Machine": "nurse_machine", "Dress": "nurse_dress"}


def mover(role):
    """What moves by itself is baked by itself: it must leave no shadow on what it moves over."""
    return "wheel" if "Wheel" in role else "hammer" if "Hammer" in role else "arms" if "Arm" in role or "Tool" in role else "still"


def subset(o, parts, part_of, wanted, name):
    """The faces of o whose part is wanted, as an object of their own; with them its part_of."""
    me = o.data
    take = np.array([wanted(p.bind) for p in parts])[part_of]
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
    return ob, part_of[ids]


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
    kind_of = np.array([kinds.index(mover(parts[part_of[p.vertices[0]]].bind)) for p in whole.data.polygons] + [-1])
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


def baked(root, size, quick):
    path, alone = os.path.join(root, "Textures", "Nurse"), tempfile.mkdtemp(prefix="nurse_")
    os.makedirs(path, exist_ok=True)
    joined = {g: bake.join(g) for g in ATLAS}
    roles = {}
    for g, (o, parts, part_of, uvs) in joined.items():
        bake.unwrap(o, parts, part_of, uvs, size, [x[0] for h, x in joined.items() if h != g])
    for x in joined.values():
        x[0].hide_render = True
    # the dense shapes of each mover of each atlas as one object
    dense = {}
    for g in ATLAS:
        for p in PARTS:
            if p.group == g:
                p.group = (g, mover(p.bind))
    for g in ATLAS:
        for k in sorted({p.group[1] for p in PARTS if p.group[0] == g}):
            for p in PARTS:
                if p.group == (g, k):
                    p.group = f"{g}_{k}"
            dense[g, k] = bake.dense(f"{g}_{k}")
    for g, (o, parts, part_of, uvs) in joined.items():
        name = ATLAS[g]
        kinds = [k for h, k in dense if h == g]
        for k in kinds:
            for (h, j), d in dense.items():
                d.hide_render = j != k                              # the other atlas's shapes of the same mover darken it
            sub, sub_of = subset(o, parts, part_of, lambda r: mover(r) == k, f"{g}_{k}_lo")
            bake.bake(sub, parts, sub_of, dense[g, k], size, alone, f"{name}_{k}", quick)
            bpy.data.objects.remove(sub)
        compose(o, parts, part_of, kinds, size, path, alone, name)
    shutil.rmtree(alone)
    for o, parts, part_of, uvs in joined.values():                  # (not before: they would darken the other atlas)
        for role in sorted({p.bind for p in parts}):
            roles[role] = subset(o, parts, part_of, lambda r: r == role, role)[0]
        bpy.data.objects.remove(o)
    for d in dense.values():
        bpy.data.objects.remove(d)
    return roles


def drawn_hammer(belt):
    """The mallet in the hand, from where it hangs."""
    return M.Translation(machine.GRIP[1]) @ M.Rotation(np.pi / 2 - machine.HAMMER_UP, 4, "X") @ belt.inverted()


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root = os.path.abspath(args[0])
    size = int(args[args.index("--size") + 1]) if "--size" in args else 2048
    bpy.ops.wm.read_factory_settings(use_empty=True)
    t = time.time()
    stuff.materials()
    kit._sides = stuff.sides
    belt = dress.build()
    machine.build(belt)
    stuff.outward()
    stuff.clearance(lambda p: (p.group, mover(p.bind)))
    count = {}
    for p in PARTS:
        if p.lo:
            count[p.bind] = count.get(p.bind, 0) + len(p.lo[1])
    print("GAME MESH", sum(count.values()), count)
    print(f"SHAPES {len(PARTS)} in {time.time() - t:.0f} s", flush=True)
    os.makedirs(root, exist_ok=True)
    if "--draft" in args:
        solids()
        for p in PARTS:
            p.hi.name = p.bind
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "draft.blend"), compress=True)
        return
    roles = baked(root, size, "--quick" in args)
    roles.update(solids())
    hand = roles["AccentHammerBelt"].copy()
    hand.data = hand.data.copy()
    hand.data.transform(drawn_hammer(belt))
    hand.name = "AccentHammerHand"
    bpy.context.scene.collection.objects.link(hand)
    roles["AccentHammerHand"] = hand
    bpy.ops.object.select_all(action="DESELECT")
    for r, o in roles.items():
        o.name = o.data.name = r
        o.data.materials.clear()
        o.select_set(True)
    out = os.path.join(root, "Models", "Robots", "robot_nurse.fbx")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, apply_scale_options="FBX_SCALE_ALL", object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False)
    print("WROTE", out, sum(len(o.data.polygons) for o in roles.values()), "triangles,", {r: len(o.data.polygons) for r, o in roles.items()})


main()
