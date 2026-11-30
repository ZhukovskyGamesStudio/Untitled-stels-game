"""Storage furniture modelled as the things they are, round 2 (the language of office_storage.py's cabinet): the office
sideboard (PropKind.Credenza) and the chest-high cube shelf (PropKind.LowShelf).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/office_storage2.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=credenza,low_shelf bakes their maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot, X mirrored). Object names are material roles and moving parts: BodyDoor{n} (a door:
Items.Storage swings it about its own front edge, pairs opening from their meeting edges), Accent…Door{n} (another
material riding on door n — the number at the very end of the name). One model for every style (the credenza opens).
The credenza used to be made by rooms2_work.py, the low shelf by low_shelf.py (which still makes what stands in its
cubes: cube_box_0/1, cube_towels, cube_vase, cube_basket — AssetBuilder.Variants.CubeThings).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import kitchen  # noqa: E402  (door_panel, bar_handle)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor; a door and what rides on it are
    not pulled to the carcass), then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms) for name, bms in parts.items()]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- the office sideboard

def model_credenza():
    """Office sideboard 1.6 x 0.48, its top at 0.75 (the footprint, height and four doors as before: Furnisher puts a
    thing on the top at 0.755, Items.Storage swings the doors). Melamine-faced chipboard: a carcass (two sides, a
    bottom, a back, a divider in the middle; no shelf — what is hidden stands on the compartment's floor, StorageMath
    .LootPose) on four square powder-coated steel legs set 11 cm in from the ends, each on a mounting plate under the
    bottom; a 32 mm oak-laminate top with a softly rounded edge, proud of the doors and the ends; four slab
    doors with 2 mm rounded edge banding and 4 mm dark gaps, framed by the carcass's side and bottom edges, opening in two pairs from their meeting edges (BodyDoor0..3,
    left to right in Blender), a satin-steel bar pull on standoffs at each meeting edge and a cylinder lock under the pull of
    door 2 (AccentHandleDoor{k}). The concealed cup hinges only in the baked maps.

    What reads at 3–5 m: the warm oak slab and its shadow line over the pale doors, the three dark gaps between the
    doors, the two pairs of bright vertical pulls meeting in the middle of each pair, the dark legs and the band of
    floor under the carcass."""
    front, back = -0.204, 0.226            # the carcass's front edge and back (the footprint's back is 0.23)
    face = front - 0.019                   # the doors' faces (19 mm board, 1 mm into the carcass's edge)
    bottom, top_z = 0.125, 0.718           # the carcass's bottom, the oak top's underside
    t = 0.019
    cx = 0.77                              # the carcass's ends: the top overhangs them by 3 cm
    body = s.cupboard(-cx, cx, front, back, bottom, top_z + 0.004, t=t, dividers=(0.0,), r=0.0025)
    parts = {"Body": body}
    # the top: 32 mm, 1.6 m (the footprint's width), 1.5 cm over the doors' faces, its back flush with the carcass's
    y0 = face - 0.015
    parts["TrimTop"] = [s.rbox((1.6, back + 0.004 - y0, 0.032), (0, (back + 0.004 + y0) / 2, top_z + 0.016), r=0.006, seg=3)]
    # the doors lie in front of the carcass but inside its outline: its sides' and bottom's edges frame them
    dx = cx - t - 0.002
    pitch, gap = 2 * dx / 4, 0.004
    for k in range(4):
        x = -1.5 * pitch + k * pitch
        parts[f"BodyDoor{k}"] = [kitchen.door_panel(pitch - gap, face, front + 0.001, bottom + t + 0.003, top_z - 0.006, r=0.0025,
                                                    crown=0.0, cuts=0, x=x)]
        hx = x + (pitch / 2 - 0.045) * (1 if k % 2 == 0 else -1)          # at the meeting edge of its pair
        pull = kitchen.bar_handle(hx, face, 0.43, 0.65, width=0.018, thick=0.01, stand=0.015)
        if k == 2:                                                         # the lock: a cylinder in a round escutcheon under the pull
            pull.append(s.rcyl(0.014, 0.008, (hx, face - 0.002, 0.385), axis="Y", seg=16, r=0.0025, bevel_seg=1))
            pull.append(s.rcyl(0.009, 0.01, (hx, face - 0.008, 0.385), axis="Y", seg=14, r=0.002, bevel_seg=1))
        parts[f"AccentHandleDoor{k}"] = pull
    # four square steel legs, 32 mm at the top, 28 mm at the floor, 11 cm in from the ends, each on a plate under the bottom
    legs = []
    lx = 0.66
    for sx in (-1, 1):
        for y in (front + 0.06, back - 0.06):
            x = sx * lx
            legs.append(s.rbox((0.028, 0.028, bottom - 0.006 + 0.004), (x, y, (bottom - 0.006 + 0.004) / 2), r=0.004, seg=2,
                               taper=(1.15, 1.15)))
            legs.append(s.rbox((0.075, 0.075, 0.008), (x, y, bottom - 0.002), r=0.003, seg=1))
    parts["AccentLeg"] = legs
    # only in the baked maps: the cups of the concealed hinges on the doors' backs (at the outer edges), the screws of
    # the leg plates
    extra = []
    for k in range(4):
        x = -1.5 * pitch + k * pitch
        hx = x - (pitch / 2 - 0.045) * (1 if k % 2 == 0 else -1)
        extra += shapebake.rivets([(hx, front + 0.001, z) for z in (bottom + 0.1, top_z - 0.1)], "Y", r=0.0175, h=0.0015)
    for sx in (-1, 1):
        for y in (front + 0.06, back - 0.06):
            extra += shapebake.rivets([(sx * lx + dx, y + dy, bottom - 0.0062) for dx in (-0.026, 0.026) for dy in (-0.026, 0.026)],
                                      "-Z", r=0.0035, h=0.0008)
    shapebake.detail("credenza", extra, waves=0.0002, wavy=("Body",))
    return export("credenza", parts)


# --------------------------------------------------------------------------- the cube shelf

# the low shelf's dimensions: AssetBuilder.Variants.CubeThings puts what stands in its cubes by these (plinth, board,
# side, width, height, top) — change them together
W, D, H = 0.90, 0.46, 1.36
PLINTH, SIDE, TOP, BOARD = 0.07, 0.034, 0.042, 0.026


def model_low_shelf():
    """A chest-high cube shelf 0.9 x 0.46, 1.36 m (the footprint and height as before: its whole flat top carries a player,
    and AssetBuilder.Variants.CubeThings stands boxes, books, a basket, towels or a vase on the floors of its six cubes).
    Oak-veneered board, the way such shelves are made: a thick outer frame (sides 34 mm from the floor up, a 42 mm top
    flush with them) with a softly rounded edge, and inside it a grid of thinner boards — two shelves and an upright
    through the middle, 18 mm — set 12 mm back from the frame's face, so every cube reads as a box inside a frame; the bottom of
    the cubes on a dark plinth set 4.5 cm back between the sides; a pale hardboard back (AccentBack) let into the frame
    8 mm from its back edge — the light back of each cube against which what stands in it reads.

    What reads at 3–5 m: the 2 x 3 dark-and-light grid of cubes, the thick frame round it with its shadow step to the
    inner boards, the pale backs, the dark notch of the plinth."""
    rim = 0.004                                         # the frame's rounded edge (the inner grid's is crisp)
    inner0, inner1 = PLINTH, H - TOP
    step = (inner1 - inner0) / 3
    xs = W / 2 - SIDE                                   # the sides' inner faces
    yb = D / 2 - 0.008                                  # the back panel's back face (8 mm in the frame)
    ib = 0.018                                          # the inner boards (the frame is 34-42 mm)
    body = [s.rbox((W, D, TOP), (0, 0, H - TOP / 2), r=rim, seg=2)]
    for sx in (-1, 1):                                  # the sides, 4 mm into the top, 1 mm inside its faces (no shared plane)
        body.append(s.rbox((SIDE, D - 0.002, H - TOP + 0.004), (sx * (W / 2 - SIDE / 2 - 0.001), 0, (H - TOP + 0.004) / 2), r=rim, seg=2))
    # the inner grid, 12 mm behind the frame's face, running 4 mm into the sides and the back panel; the shelves' tops
    # where CubeThings stands things (the bottom board full BOARD thick on the plinth, the two shelves thinner below)
    gy0 = -D / 2 + 0.012
    gy1 = yb - 0.012 + 0.004
    gw = 2 * xs + 0.008
    body.append(s.rbox((gw, gy1 - gy0, BOARD), (0, (gy0 + gy1) / 2, inner0 + BOARD / 2), r=0.0015, seg=1))
    for k in (1, 2):
        ztop = inner0 + k * step + BOARD / 2
        body.append(s.rbox((gw, gy1 - gy0, ib), (0, (gy0 + gy1) / 2, ztop - ib / 2), r=0.0015, seg=1))
    # the upright: 4 mm into the bottom board and the top, from the bottom board's top to the top's underside
    body.append(s.rbox((ib, gy1 - gy0 - 0.004, inner1 - inner0 - BOARD + 0.008),
                       (0, (gy0 + gy1) / 2 + 0.002, (inner0 + BOARD + inner1) / 2), r=0.0015, seg=1))
    parts = {"Body": body}
    # the hardboard back: 12 mm, into a rebate of the frame (4 mm into the sides and the top), down to the bottom board
    parts["AccentBack"] = [s.rbox((2 * xs + 0.008, 0.012, inner1 - inner0 + 0.004), (0, yb - 0.006, (inner0 + inner1) / 2 + 0.002),
                                  r=0.0015, seg=1)]
    # the plinth: between the sides, 4.5 cm back from the face, 4 mm into the bottom board
    py0 = -D / 2 + 0.045
    parts["AccentKick"] = [s.rbox((2 * xs + 0.008, yb - 0.012 - py0, PLINTH + 0.004), (0, (yb - 0.012 + py0) / 2, (PLINTH + 0.004) / 2),
                                  r=0.002, seg=1)]
    shapebake.detail("low_shelf", [], waves=0.0002, wavy=("Body",))
    return export("low_shelf", parts)


MODELS = {
    "credenza": model_credenza,
    "low_shelf": model_low_shelf,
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
