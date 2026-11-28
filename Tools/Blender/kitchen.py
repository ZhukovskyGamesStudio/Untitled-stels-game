"""Kitchen appliances modelled as the things they are, not as stacked boxes: a fridge-freezer (pressed-steel doors with
rolled edges and a slight crown, the dark rubber gasket in the gap between door and cabinet, flat bar handles on
standoffs, hinge covers, a recessed kick grille and feet). A flat-sided pale box gives the light nothing to do; what
reads as a fridge is the rolled door edge that catches the lamp, the dark lines of the gaskets, the bright bar of the
handle, the shadow under the doors.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/kitchen.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=fridge bakes its own maps with it — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint. Object names are material roles and moving parts: Body (the enamel), BodyDoor{n} (a door: Items.Storage swings
it, hinged at Blender +X — Unity mirrors X — so the handles are at -X), Accent…Door{n} (a part of another material that
rides on door n: Storage puts it under the door), AccentKick (dark plastic at the floor).
"""
import math
import os
import re
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapes as s  # noqa: E402


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor; a door and what rides on it are
    not pulled to the cabinet), then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms) for name, bms in parts.items()]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)   # (doors, drawers and what rides on them)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def door_panel(width, y_front, y_back, z0, z1, r=0.018, crown=0.005, cuts=5, x=0.0):
    """A pressed door: a slab with rolled edges whose face is not flat — it bulges out by `crown` in the middle (sheet
    steel pressed over foam: a flat face mirrors one thing or nothing, a crowned one slides the lamp's reflection across
    it). The face's highest point is at y_front."""
    depth, height = y_back - y_front, z1 - z0
    bm = s.rbox((width, depth, height), (0, 0, 0), r=r, seg=3)
    # a grid across the face, then the face's points pushed out along a paraboloid
    for axis, half in ((0, width / 2), (2, height / 2)):
        no = Vector((0, 0, 0))
        no[axis] = 1.0
        for k in range(1, cuts + 1):
            co = Vector((0, 0, 0))
            co[axis] = -half + 2 * half * k / (cuts + 1)
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
    # (the face and the whole of its rolled edge: the edge moves back by the full crown with the face's rim, so the roll
    # keeps its shape — pushing the flat alone would crease it where the roll begins)
    for v in bm.verts:
        if v.co.y < -depth / 2 + r + 1e-5:
            u, w = v.co.x / (width / 2 - r), v.co.z / (height / 2 - r)
            v.co.y += crown * (1.0 - (1.0 - min(1.0, u * u)) * (1.0 - min(1.0, w * w)))
    return s.place(bm, (x, (y_front + y_back) / 2, (z0 + z1) / 2))


def bar_handle(x, y_face, z0, z1, width=0.03, thick=0.016, stand=0.034):
    """A handle on a door's front (the face at y_face, looking -Y): a flat bar from z0 to z1 — wide enough to read
    across a room — held off the door by two round standoffs that go a few millimetres into it."""
    y = y_face - stand
    bar = s.rbox((width, thick, z1 - z0), (x, y, (z0 + z1) / 2), r=0.006, seg=2)
    posts = [s.rcyl(0.011, stand + 0.01, (x, y_face - stand / 2 + 0.005, z), axis="Y", seg=12, r=0.002, bevel_seg=1)
             for z in (z0 + 0.05, z1 - 0.05)]
    return [bar] + posts


def gasket(width, y0, y1, z0, z1, bar=0.03, inset=0.004):
    """The magnetic rubber seal on the back of a door: a frame just inside the door's edges that fills the gap between
    the door and the cabinet's front (y0…y1) — the dark line round every fridge door."""
    w = width - 2 * inset
    y, depth = (y0 + y1) / 2, abs(y1 - y0)
    zc, h = (z0 + z1) / 2, (z1 - z0) - 2 * inset
    # (the cross bars a little thinner, shorter in height and 3 mm into the uprights: no two of the frame's faces in one plane)
    return ([s.rbox((bar, depth, h), (sx * (w - bar) / 2, y, zc), r=0.003, seg=1) for sx in (-1, 1)]
            + [s.rbox((w - 2 * bar + 0.006, depth - 0.003, bar - 0.004), (0, y, zc + sz * (h - bar) / 2), r=0.003, seg=1) for sz in (-1, 1)])


def model_fridge():
    """Fridge-freezer 0.7 x 0.745 x 1.8 (the footprint as before: Furnisher knows it), the freezer on top: a hollow
    cabinet with a divider and shelves, on four feet with a recessed kick grille; the fridge door below (BodyDoor0) and
    the freezer door above (BodyDoor1), each a crowned panel with rolled edges, its gasket and its bar handle; hinge
    covers on the hinge side; door bins inside the fridge door."""
    door_face, door_back, front = -0.35, -0.294, -0.282       # the doors' faces and backs, the cabinet's front edge
    base, split, top = 0.10, 1.23, 1.795                       # the doors' bottom, the gap between them, their top
    gap = 0.012
    doors = {0: (base, split - gap / 2), 1: (split + gap / 2, top)}
    shell = s.rbox((0.70, 0.632, 1.74), (0, front + 0.316, 0.93), r=0.008, seg=2)
    # hollow, open to the front: 38 mm walls, a 4 cm back and top
    shell = s.boolean(shell, s.rbox((0.624, 0.64, 1.66), (0, front + 0.272, 0.93), r=0.0, seg=1), "DIFFERENCE")
    s.bevel_edges(shell, 0.003, seg=1)
    body = [shell,
            s.rbox((0.634, 0.564, 0.04), (0, 0.032, split), r=0.004, seg=1),                    # fridge / freezer divider (4 mm into the back)
            s.rbox((0.634, 0.034, 0.05), (0, front + 0.02, split), r=0.004, seg=1)]             # …and its mullion at the front edge: the gaskets seat on it
    # shelves (4 mm into the back): none low in the fridge and none in the freezer — what is stored stands on the
    # compartment's floor (Items.StorageMath.LootPose), up to 0.6 m and 0.5 m tall
    body += [s.rbox((0.634, 0.534, 0.015), (0, 0.047, z), r=0.003, seg=1) for z in (0.74, 1.0)]
    # hinge covers on the hinge side (+X), on the cabinet: over the freezer door, between the doors, under the fridge door
    body += [s.rbox((0.075, 0.05, 0.012), (0.305, front - 0.02, 1.802), r=0.004, seg=1),
             s.rbox((0.045, 0.04, gap - 0.004), (0.32, front - 0.017, split), r=0.002, seg=1),   # (3 mm into the cabinet's front)
             s.rbox((0.075, 0.05, 0.012), (0.305, front - 0.02, base - 0.008), r=0.004, seg=1)]
    parts = {"Body": body}
    for n, (z0, z1) in doors.items():
        parts[f"BodyDoor{n}"] = [door_panel(0.696, door_face, door_back, z0, z1)]
        # (2 mm into the door's back and 2 mm into the cabinet's front: no two faces in one plane)
        parts[f"AccentGasketDoor{n}"] = gasket(0.696, door_back - 0.002, front + 0.002, z0, z1)
    parts["BodyDoor0"] += [s.rbox((0.54, 0.05, 0.08), (0, door_back + 0.023, z), r=0.006, seg=1) for z in (0.34, 0.66)]   # door bins
    parts["AccentHandleDoor0"] = bar_handle(-0.275, door_face, 0.78, 1.17)
    parts["AccentHandleDoor1"] = bar_handle(-0.275, door_face, 1.29, 1.57)
    parts["AccentHandleDoor1"].append(s.rbox((0.075, 0.006, 0.02), (0.22, door_face + 0.003, 1.72), r=0.002, seg=1))   # the maker's badge
    # at the floor: four feet and the kick grille under the fridge door, well behind the door's face — a band of shadow
    kick = [s.rcyl(0.022, 0.066, (sx * 0.305, y, 0.033), axis="Z", seg=16, r=0.004, bevel_seg=1) for sx in (-1, 1) for y in (front + 0.05, 0.31)]
    kick.append(s.rbox((0.66, 0.026, 0.088), (0, front - 0.011, 0.05), r=0.003, seg=1))       # (2 mm into the cabinet's front)
    kick += s.grille((0, front - 0.024, 0.05), 0.6, 0.07, n=4, bar=0.007, proud=0.01, axis="-Y", frame=0.01)
    parts["AccentKick"] = kick
    return export("fridge", parts)


def louvres(x, y_face, z_top, n, width=0.3, pitch=0.032):
    """Pressed vent louvres in a steel door: n slats standing 4 mm proud of the face (at y_face, looking -Y), tilted
    down, from z_top downwards — each catches the lamp along its top lip."""
    return [s.rbox((width, 0.012, 0.014), (x, y_face - 0.002, z_top - k * pitch), r=0.004, seg=1, rot=(math.radians(-25), 0, 0))
            for k in range(n)]


def model_lockers():
    """Staff lockers 1.0 x 0.5 x 2.05 (the footprint and doors as before: Furnisher and Items.Storage know them): a
    steel carcass on a recessed dark plinth with two compartments 0.47 m wide (a hat shelf in each), two doors that
    open from the middle, each hinged at its outer side (BodyDoor0/1: folded edges, pressed louvres top and bottom),
    a lever handle and a number plate on each (at the meeting edges), hinge knuckles on the outer sides."""
    W, H, C = 1.0, 2.05, 0.49              # width, height, compartment pitch
    front, door_face = -0.235, -0.255      # the carcass's front edge, the doors' faces
    base = 0.1                              # the doors' bottom, the plinth's top
    body = s.cupboard(-W / 2, W / 2, front, 0.25, base - 0.02, H, t=0.02, dividers=(0.0,), shelves=(H - 0.38,), r=0.004)
    # hinge knuckles at the outer sides, half in front of the carcass's edge (the door's edge turns about them)
    body += [s.rcyl(0.008, 0.07, (sx * (W / 2 - 0.004), front - 0.008, z), axis="Z", seg=12, r=0.002, bevel_seg=1)
             for sx in (-1, 1) for z in (0.35, 1.05, 1.8)]
    parts = {"Body": body}
    for i, x in enumerate((-C / 2, C / 2)):
        door = [door_panel(C - 0.02, door_face, front + 0.001, base, H - 0.02, r=0.006, crown=0.0015, cuts=3, x=x)]
        door += louvres(x, door_face, H - 0.16, 6) + louvres(x, door_face, 0.34, 4)
        parts[f"BodyDoor{i}"] = door
        hx = x + (C / 2 - 0.05) * (1 if x < 0 else -1)           # at the meeting edge
        handle = [s.rbox((0.034, 0.008, 0.16), (hx, door_face + 0.002, 1.05), r=0.004, seg=1),          # the escutcheon
                  s.rbox((0.022, 0.03, 0.09), (hx, door_face - 0.014, 1.03), r=0.006, seg=2),           # the lever
                  s.rbox((0.08, 0.005, 0.045), (x, door_face + 0.001, 1.62), r=0.002, seg=1)]           # the number plate
        parts[f"AccentHandleDoor{i}"] = handle
    parts["AccentKick"] = [s.rbox((W - 0.04, 0.44, base - 0.02 + 0.004), (0, 0.025, (base - 0.016) / 2), r=0.004, seg=1)]
    return export("lockers", parts)


def model_kitchen_counter():
    """Kitchen base cupboards 2.4 x 0.65 under a worktop at 0.93 (the footprint, doors and worktop as before): an open
    carcass (a divider in the middle, a shelf) on a dark plinth set 5 cm back, four slab doors with 2 mm gaps that open
    in two pairs from their meeting edges (BodyDoor0..3: Items.Storage), a bar pull on each at its meeting edge, and a
    worktop with a rounded front edge. The worktop is bare: what stands on it is a piece of its own."""
    front, door_face = -0.305, -0.325
    base, top = 0.1, 0.878                  # the doors' bottom, the carcass's top (2 mm under the worktop)
    body = s.cupboard(-1.2, 1.2, front, 0.32, base - 0.02, top, t=0.018, dividers=(0.0,), shelves=(0.46,), r=0.003)
    parts = {"Body": body}
    for i, x in enumerate((-0.9, -0.3, 0.3, 0.9)):
        parts[f"BodyDoor{i}"] = [door_panel(0.592, door_face, front + 0.001, base + 0.004, 0.872, r=0.004, crown=0.0, cuts=1, x=x)]
        hx = x + (0.25 if i % 2 == 0 else -0.25)                 # at the meeting edge
        parts[f"AccentHandleDoor{i}"] = bar_handle(hx, door_face, 0.66, 0.84, width=0.02, thick=0.012, stand=0.018)
    parts["Accent"] = [s.rbox((2.44, 0.7, 0.05), (0, 0, 0.905), r=0.012, seg=3)]
    parts["AccentKick"] = [s.rbox((2.36, 0.52, base - 0.02 + 0.004), (0, front + 0.05 + 0.26, (base - 0.016) / 2), r=0.004, seg=1)]
    return export("kitchen_counter", parts)


MODELS = {
    "fridge": model_fridge,
    "lockers": model_lockers,
    "kitchen_counter": model_kitchen_counter,
}


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = None
    if "--only" in args:
        only = set(args[args.index("--only") + 1].split(","))
    s.clear_scene()
    for name, fn in MODELS.items():
        if only is None or name in only:
            fn()
    print("DONE")
