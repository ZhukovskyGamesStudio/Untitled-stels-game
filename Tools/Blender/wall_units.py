"""Cupboards on and against the wall, modelled as the things they are: the kitchen wall unit (the pilot kitchen
counter's slab doors and bar pulls one storey up), the medical cabinet (powder-coated sheet steel, glazed top, solid
doors below) and the washbasin vanity (a ceramic vanity basin on a laminate cabinet, a framed mirror on the wall).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/wall_units.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=wall_cabinet,medicine_cabinet,mirror_sink bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), the back on the wall at Blender +Y, z up,
origin on the floor in the middle of the footprint (Furnisher.Foot). Object names are material roles and moving parts:
BodyDoor{n} (a door: Items.Storage swings it; a pair opens from the middle, each hinged at its outer side, so the pulls
are at the meeting edges), Accent…Door{n} (a part of another material riding on door n), AccentKick (dark plinth).
These models replace model_wall_cabinet / model_mirror_sink in rooms_wet.py and model_medicine_cabinet in rooms_fit.py.
"""
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import kitchen as k  # noqa: E402  (door_panel, bar_handle: the pilot kitchen's door language)
import meshfix  # noqa: E402
import rooms_wet as wet  # noqa: E402  (frame, tile_grooves)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (doors and what rides on them stay put), the bounding box and
    triangles printed, then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms) for name, bms in parts.items()]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    lo, hi, tris = Vector((1e9,) * 3), Vector((-1e9,) * 3), 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo, hi = Vector(map(min, lo, w)), Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: x {lo.x:.3f}..{hi.x:.3f}  y {lo.y:.3f}..{hi.y:.3f}  z {lo.z:.3f}..{hi.z:.3f}  tris {tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- kitchen wall unit

def model_wall_cabinet():
    """Kitchen wall unit 1.2 x 0.35, hung at 1.445..2.15 with its back on the wall — the upper half of the pilot
    kitchen counter, so the two read as one kitchen. An 18 mm laminate carcass open to the front (no shelf: what is
    stored stands on its floor, Items.StorageMath.LootPose), two full-overlay slab doors with an 8 mm dark gap between
    them that open from the middle (BodyDoor0/1), the counter's flat steel bar pull on each — at the meeting edge and
    low, where a hand reaches up to it. Seen from below (the player's eye is level with its bottom): the carcass's bottom
    board 1 cm under the doors and an aluminium light rail along its front edge. Inside: the concealed hinges — cups in
    the doors' backs, arms on the carcass sides — and rows of shelf pins (baked). What reads from across the kitchen:
    the dark gap lines, the two bright pulls, the bottom's shadow line."""
    z0, z1 = 1.43, 2.15                                          # the sides' bottom and the carcass's top
    zb = 1.447                                                   # the bottom board's underside: 17 mm up between the sides
    front, back = -0.141, 0.175
    door_face, door_back = -0.161, front + 0.001
    d0, d1 = 1.457, 2.146                                        # the doors' bottom and top
    body = s.cupboard(-0.6, 0.6, front, back, z0, z1, t=0.018, back_t=0.008, bottom=False, r=0.0025)
    body.append(s.rbox((1.172, back - front - 0.011, 0.018), (0, (front + 0.003 + back - 0.008) / 2, zb + 0.009), r=0.0025, seg=1))
    body.append(s.rbox((1.2, 0.335, 0.016), (0, 0.0025, 2.156), r=0.004, seg=2))   # the top cap, 4 mm over the doors (2 mm into the top)
    parts = {"Body": body}
    fittings = [s.rbox((1.12, 0.026, 0.01), (0, front + 0.035, zb - 0.003), r=0.003, seg=1)]   # the light rail (2 mm into the bottom)
    for i, x in enumerate((-0.3, 0.3)):
        # (an 8 mm gap and 7 mm round edges, 2026-12-14: at 6 mm and 4 mm the pair read as one blank slab from across the
        # room — the critic; the rounded edges catching the light are what tell a door from the carcass)
        parts[f"BodyDoor{i}"] = [k.door_panel(0.592, door_face, door_back, d0, d1, r=0.007, crown=0.0, cuts=1, x=x)]
        hx = x + (0.25 if i == 0 else -0.25)                    # at the meeting edge
        ride = k.bar_handle(hx, door_face, 1.48, 1.72, width=0.024, thick=0.013, stand=0.018)   # (a 24 cm bar: 18 cm vanished at 3 m)
        out = -1 if i == 0 else 1                                # the hinge side: the door's outer edge
        cx = x + out * 0.25
        ride += [s.rcyl(0.018, 0.006, (cx, door_back + 0.002, z), axis="Y", seg=12, r=0.0015, bevel_seg=1) for z in (1.53, 2.07)]
        parts[f"AccentHandleDoor{i}"] = ride
        # the hinge's arm and plate on the side's inner face (1–2 mm into it), reaching for the cup
        fittings += [s.rbox((0.036, 0.08, 0.016), (out * 0.566, front + 0.05, z), r=0.003, seg=1) for z in (1.53, 2.07)]
    parts["AccentFitting"] = fittings
    pins = []
    for sx, axis in ((-1, "X"), (1, "-X")):
        for y in (front + 0.04, back - 0.05):
            pins += shapebake.rivets([(sx * 0.582, y, 1.6 + 0.032 * n) for n in range(13)], axis, r=0.0035, h=0.0012)
        pins += shapebake.rivets([(sx * 0.582, front + 0.03 + dy, z) for z in (1.53, 2.07) for dy in (0.0, 0.04)], axis, r=0.003, h=0.001)
    shapebake.detail("wall_cabinet", pins, waves=0.0)
    return export("wall_cabinet", parts)


# --------------------------------------------------------------------------- medical cabinet

def bottle(x, y, z, r, h):
    """A medicine bottle standing at z (sunk 4 mm into its shelf): body, shoulder, neck, cap."""
    pts = [(0.0, z - 0.004), (r, z - 0.004), (r, z + h * 0.72), (r * 0.52, z + h * 0.86), (r * 0.52, z + h), (0.0, z + h)]
    return s.lathe(pts, seg=8, loc=(x, y, 0))


def model_medicine_cabinet():
    """Medical cabinet 0.9 x 0.4 x 1.83 against the wall: powder-coated sheet steel. A carcass on a dark plinth set 7 cm
    back; below, two solid steel doors with folded edges and a slight crown that open from the middle (BodyDoor0/1:
    Items.Storage), a bar pull at each meeting edge, a label holder, a lock in the right one; above, a pair of glazed
    doors (steel frames 50 mm, the glass 1 cm behind their face) that open too — BodyDoorR2 at -X and BodyDoorL3 at +X,
    each hinged at its outer edge (Storage's L/R: its transform.right is Unity +X = Blender -X), the glass riding on
    them (EyeDoor2/3), a short pull on each meeting stile and the lock in the +X one (AccentHandleDoor2/3) — over two
    shelves of bottles and boxes, the lower one 0.6 m over the compartment's floor (the loot stands on the floor);
    a mullion between the two tiers, steel hinge knuckles at the outer edges, a top cap and the red-cross plate on it.
    What reads from 4 m: the white steel box with its dark plinth, the dark glass with the stock behind it, the gaps
    between the four doors, the pulls and the red cross."""
    W2 = 0.44
    front, back = -0.165, 0.2
    door_face, door_back = -0.185, front + 0.001
    body = s.cupboard(-W2, W2, front, back, 0.1, 1.63, t=0.02, back_t=0.01, shelves=(1.13, 1.38), r=0.003)
    body.append(s.rbox((0.868, 0.19 - front - 0.003, 0.02), (0, (front + 0.003 + 0.19) / 2, 0.52), r=0.003, seg=1))   # the mullion (2 mm into the back panel)
    body.append(s.rbox((0.9, 0.39, 0.03), (0, 0.005, 1.643), r=0.01, seg=2))                  # the top cap (2 mm into the carcass)
    body.append(s.rbox((0.3, 0.025, 0.17), (0, -0.05, 1.753), r=0.01, seg=2))                 # the red-cross plate over it
    body += [s.rbox((0.03, 0.018, 0.024), (sx * 0.1, -0.05, 1.665), r=0.003, seg=1) for sx in (-1, 1)]   # …on two brackets
    parts = {"Body": body}
    for i, x in enumerate((-0.2195, 0.2195)):
        parts[f"BodyDoor{i}"] = [k.door_panel(0.435, door_face, door_back, 0.117, 0.505, r=0.008, crown=0.002, cuts=2, x=x)]
        hx = x + (0.17 if i == 0 else -0.17)
        ride = k.bar_handle(hx, door_face, 0.33, 0.49, width=0.02, thick=0.012, stand=0.016)
        ride.append(s.rbox((0.1, 0.005, 0.04), (x - 0.04 * (1 if i == 0 else -1), door_face + 0.0015, 0.44), r=0.002, seg=1))   # label holder
        if i == 1:
            ride.append(s.rcyl(0.011, 0.012, (hx, door_face - 0.004, 0.27), axis="Y", seg=12, r=0.002, bevel_seg=1))       # the lock
        parts[f"AccentHandleDoor{i}"] = ride
    # the glazed doors: steel frames (the door parts), the glass behind their face, a short pull on each meeting stile
    # (on the frame, clear of the glass), the lock in the +X one's
    for n, x in ((2, -0.2195), (3, 0.2195)):
        name = f"BodyDoor{'R' if x < 0 else 'L'}{n}"
        parts[name] = [wet.frame((0.435, 0.021, 1.07), (x, (door_face + door_back) / 2, 1.07), 0.05, r=0.008, seg=2)]
        parts[f"EyeDoor{n}"] = [s.rbox((0.347, 0.005, 0.982), (x, -0.172, 1.07), r=0.002, seg=1)]   # 6 mm into the frame each side
        sx = 1 if x < 0 else -1                                                                  # towards the meeting edge
        ride = k.bar_handle(x + sx * 0.1905, door_face, 0.76, 0.94, width=0.02, thick=0.012, stand=0.016)
        if x > 0:
            ride.append(s.rcyl(0.01, 0.012, (0.035, door_face - 0.004, 1.07), axis="Y", seg=12, r=0.002, bevel_seg=1))
        parts[f"AccentHandleDoor{n}"] = ride
    # hinge knuckles at the outer edges, 2 mm into the carcass's front
    steel = [s.rbox((0.012, 0.014, 0.06), (sx * 0.438, -0.17, z), r=0.0045, seg=1)
             for sx in (-1, 1) for z in (0.17, 0.45, 1.07)]
    parts["AccentHandle"] = steel
    parts["AccentKick"] = [s.rbox((0.84, 0.3, 0.104), (0, 0.04, 0.052), r=0.004, seg=1)]
    stuff = []
    # (the stock on the two shelves only: the compartment's floor is where the loot stands)
    for z, row in ((1.14, ((-0.3, "x", 0.13, 0.1), (-0.15, "b", 0.03, 0.13), (0.08, "b", 0.045, 0.21), (0.26, "x", 0.14, 0.14))),
                   (1.39, ((-0.28, "b", 0.04, 0.18), (-0.18, "b", 0.034, 0.15), (-0.03, "x", 0.16, 0.09),
                           (0.29, "x", 0.1, 0.16)))):
        for x, kind, w, h in row:
            stuff.append(bottle(x, 0.04, z, w, h) if kind == "b" else
                         s.rbox((w, 0.12, h + 0.004), (x, 0.05, z - 0.004 + h / 2), r=0.006, seg=1))
    stuff += [s.rbox((0.16, 0.01, 0.05), (0, -0.065, 1.753), r=0.004, seg=1),                   # the cross, 2.5 mm into its plate
              s.rbox((0.05, 0.01, 0.16), (0, -0.0655, 1.753), r=0.004, seg=1)]
    parts["Trim"] = stuff
    # baked: the door faces' pressed panel and screws, spot welds down the carcass sides, the sheet a little uneven
    extra = []
    for x in (-0.2195, 0.2195):
        # (half in the crowned face, so it is proud of it by ~1 mm even where the crown falls away; 5.5 mm out it floated
        # in front of the door, and the bake read it as a lid — the whole front came out shut in, grimed grey)
        extra.append(shapebake.plate((0.34, 0.29), (x, door_face + 0.0004, 0.3), axis="-Y", r=0.012, proud=0.0012))
    for sx, axis in ((-1, "-X"), (1, "X")):
        extra += shapebake.rivets([(sx * W2, -0.12 + 0.1 * n, z) for n in range(3) for z in (0.2, 1.55)], axis, r=0.003, h=0.0008)
    extra += shapebake.rivets([(sx * 0.12, -0.0625, 1.753 + sz * 0.06) for sx in (-1, 1) for sz in (-1, 1)], "-Y", r=0.004, h=0.0012)
    shapebake.detail("medicine_cabinet", extra, waves=0.0004, wavy=("Body",))
    return export("medicine_cabinet", parts)


# --------------------------------------------------------------------------- washbasin vanity

def model_mirror_sink():
    """Washbasin vanity 0.7 x 0.5 with a mirror over it. A ceramic vanity basin (one casting: a 55 mm top with a fully
    rounded front edge 1.5 cm over the doors, the bowl hanging under it into the cabinet, a drain, a tap hole) on a
    laminate cabinet (BodyCarcass: open to the front, rails under the basin) on a dark plinth set 6 cm back; two slab
    doors that open from the middle (BodyDoor0/1: Items.Storage) with the counter's flat bar pull at each meeting edge;
    a chrome monobloc mixer behind the bowl and a bottle trap inside; a tiled ceramic splashback; a mirror 0.6 x 0.8 in
    a thin aluminium frame on the wall at 1.1..1.9, its glass 5 mm behind the frame's face. What reads from 4 m: the
    bright mirror and its frame line, the thick white rounded edge of the basin over the shadow of its overhang, the
    chrome highlight of the tap, the dark gaps and plinth."""
    front, back = -0.219, 0.235
    door_face, door_back = -0.24, front + 0.001
    carcass = s.cupboard(-0.34, 0.34, front, back, 0.1, 0.798, t=0.018, back_t=0.01, top=False)
    carcass += [s.rbox((0.652, 0.06, 0.018), (0, front + 0.033, 0.789), r=0.003, seg=1),       # rails under the basin (in the sides)
                s.rbox((0.652, 0.06, 0.018), (0, back - 0.045, 0.789), r=0.003, seg=1)]
    parts = {"BodyCarcass": carcass}
    # the basin: top slab, the bowl's shell under it, the bowl hollowed out of both
    top = s.rbox((0.7, 0.5, 0.055), (0, -0.005, 0.8275), r=0.02, seg=3)
    shell = s.boolean(s.ball(1.0, (0, -0.035, 0.81), seg=20, scale=(0.24, 0.17, 0.125)),
                      s.rbox((0.6, 0.45, 0.2), (0, -0.035, 0.74), r=0), "INTERSECT")   # (its lower half: nothing over the deck)
    top = s.boolean(top, shell, "UNION")
    top = s.boolean(top, s.ball(1.0, (0, -0.035, 0.84), seg=24, scale=(0.212, 0.142, 0.135)), "DIFFERENCE")
    s.bevel_edges(top, 0.005, 2, angle=40)
    # the splashback: two rows of tiles up to the mirror (5 mm into the top; the mirror's frame stands on it)
    splash = s.rbox((0.7, 0.012, 0.265), (0, 0.238, 0.9825), r=0.003, seg=1)
    wet.tile_grooves(splash, "X", (-0.175, 0.0, 0.175), width=0.004, depth=0.002)
    wet.tile_grooves(splash, "Z", (0.985,), width=0.004, depth=0.002)
    parts["Body"] = [top, splash]
    for i, x in enumerate((-0.171, 0.171)):
        parts[f"BodyDoor{i}"] = [k.door_panel(0.338, door_face, door_back, 0.108, 0.79, r=0.005, crown=0.0, cuts=1, x=x)]
        hx = x + (0.14 if i == 0 else -0.14)
        parts[f"AccentHandleDoor{i}"] = k.bar_handle(hx, door_face, 0.6, 0.76, width=0.02, thick=0.012, stand=0.016)
    parts["AccentKick"] = [s.rbox((0.62, 0.4, 0.104), (0, 0.02, 0.052), r=0.004, seg=1)]
    chrome = [s.rcyl(0.022, 0.006, (0, -0.035, 0.707), seg=20, r=0.002, bevel_seg=1)]             # the drain
    tx, ty = 0.0, 0.165
    chrome.append(s.rcyl(0.026, 0.012, (tx, ty, 0.86), seg=20, r=0.003, bevel_seg=1))              # (1 mm into the top)
    chrome.append(s.lathe([(0.0, 0.862), (0.021, 0.862), (0.019, 0.93), (0.02, 0.965), (0.0, 0.968)], seg=16, loc=(tx, ty, 0)))
    chrome.append(s.tube([(tx, ty - 0.005, 0.948), (tx, ty - 0.06, 0.952), (tx, ty - 0.1, 0.94), (tx, ty - 0.115, 0.915)],
                         0.0095, segments_per=6))
    chrome.append(s.rbox((0.016, 0.075, 0.012), (tx, ty - 0.01, 0.975), r=0.005, seg=1, rot=(-0.2, 0, 0)))   # the lever
    # the bottle trap under the bowl, its waste back to the wall
    chrome.append(s.tube([(0, -0.035, 0.7), (0, -0.035, 0.63)], 0.016, res=1, segments_per=2))
    chrome.append(s.rcyl(0.032, 0.11, (0, -0.035, 0.575), seg=12, r=0.008, bevel_seg=2))
    chrome.append(s.tube([(0, -0.035, 0.6), (0, 0.08, 0.6), (0, back - 0.008, 0.6)], 0.016, res=1, segments_per=3))
    chrome.append(wet.frame((0.6, 0.03, 0.79), (0, 0.235, 1.507), 0.026, r=0.006, seg=2))          # the mirror's frame: 3 cm off the wall, 3 mm onto the splashback
    parts["Accent"] = chrome
    parts["Eye"] = [s.rbox((0.562, 0.006, 0.752), (0, 0.232, 1.507), r=0.002, seg=1)]             # the mirror (7 mm into its frame, 1 cm behind its face)
    extra = [s.rbox((0.04, 0.004, 0.012), (0, -0.174, 0.81), r=0.002, seg=1)]                     # the overflow slot, in the bowl's front wall
    shapebake.detail("mirror_sink", extra, waves=0.0)
    return export("mirror_sink", parts)


MODELS = {
    "wall_cabinet": model_wall_cabinet,
    "medicine_cabinet": model_medicine_cabinet,
    "mirror_sink": model_mirror_sink,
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
