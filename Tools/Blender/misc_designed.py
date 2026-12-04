"""Three pieces modelled as the things they are, not as boxes on boxes: the clinic's lab bench (pale laminate units on a
dark plinth under a black epoxy worktop with a marine edge, a service spine with reagent shelves), the sit-stand desk
(an oak top on a black two-column frame with telescoping stages, a monitor on an arm) and the bean bag (a slumped vinyl
sack with a seat pressed into it, gores, creases and a carry strap).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/misc_designed.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=clinic_bench,standing_desk,bean_bag bakes their own maps
      with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Object names are material roles: Body…, Accent…, Trim…, Eye (a screen's
glass: ScreenFaces fits the picture on it), Keys (keyboard.py); a part of another real material has a name of its own
(AssetBuilder.Surfaces.PartSurfaces). The lab bench's drawers and doors open (Items.Storage); the other two have no moving parts.
"""
import math
import os
import random
import sys
from collections import defaultdict

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import keyboard  # noqa: E402
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


def export(filename, parts, sharp=None):
    """The parts (name → shapes) as objects (sharp: name → sharp angle for soft parts), meshfix (furniture stands on
    the floor), then the FBX into <root>/Props/."""
    import bpy
    sharp = sharp or {}
    for name, bms in parts.items():
        s.part(name, bms, sharp_angle=sharp.get(name, 35.0))
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def bow(x, z, y_face, length=0.16, vertical=False, r=0.0055, stand=0.026):
    """A steel bow pull on two posts: the bar `stand` in front of the face at y_face (front = -Y), the posts 3 mm into it."""
    y_bar = y_face - stand
    size = (2 * r, 2 * r, length) if vertical else (length, 2 * r, 2 * r)
    out = [s.rbox(size, (x, y_bar, z), r=r * 0.7, seg=1)]
    if vertical:
        ends = [(x, z + d * (length / 2 - 0.014)) for d in (-1, 1)]
    else:
        ends = [(x + d * (length / 2 - 0.014), z) for d in (-1, 1)]
    out += [s.rcyl(r * 0.85, stand + 0.003, (ex, y_face - stand / 2 + 0.0015, ez), axis="Y", seg=6, r=0.0, bevel_seg=1)
            for ex, ez in ends]
    return out


def turned(bms, loc, angle):
    """Shapes built round the origin, turned about z by angle and moved to loc."""
    for b in bms:
        s.place(b, loc, (0, 0, angle))
    return bms


# --------------------------------------------------------------------------- clinic bench

def bottle(x, y, z, rad, h, seg=8):
    """A reagent bottle (the Duran kind): a straight body, a rounded shoulder, a short neck; its screw cap separately."""
    body = s.lathe([(0, 0), (rad, 0), (rad, h * 0.68), (rad * 0.8, h * 0.8), (rad * 0.42, h * 0.88), (rad * 0.4, h * 0.93),
                    (0, h * 0.93)], seg=seg, loc=(x, y, z))
    cap = s.rcyl(rad * 0.48, h * 0.11, (x, y, z + h * 0.95), seg=seg, r=0.003, bevel_seg=1)
    return body, cap


def model_clinic_bench():
    """Clinical lab bench 1.8 x 0.75, the worktop at 0.9 (the footprint and top as before: Furnisher lays loot on the top's
    clear middle at 0.91). How a lab bench is made: laminate carcasses (a stack of four drawers on the left, a
    two-door cupboard on the right, a knee space with a modesty panel between them) standing on dark plinths set 5 cm
    back, full-overlay fronts with 4 mm shadow gaps and steel bow pulls, under a 28 mm black epoxy-resin worktop with a
    raised marine edge round it (the lip that keeps spills on the top) and an upstand at the wall; along the back a
    grey service duct with sockets and two gas cocks, and three anthracite uprights carrying two folded-steel reagent
    shelves (amber Duran bottles with blue caps, white wash bottles, boxes of gloves). On the top a cream microscope
    turned to show its profile (left), a benchtop centrifuge (right), a blue rack of sample tubes at the back.
    What reads at 3–5 m: the black slab with its bright lip over the pale units, the dark gaps between the fronts and the
    bright pulls, the shadow band of the plinth and the knee space, the dark uprights and shelf lips with the amber
    bottles, the two instruments' silhouettes. The drawers and the doors open (2026-12-04 play: it looked like storage and
    did not): hollow carcasses, a box behind each drawer front (BodyDrawer0 top .. 3 bottom), the cupboard's two doors
    from the middle (BodyDoor4/5) over an empty cupboard; each pull rides on its front (TrimPullDrawer{n}, TrimPullDoor{n})."""
    p = defaultdict(list)
    top, t = 0.9, 0.028
    car_front = -0.33                       # the carcasses' front; the fronts' faces 18 mm in front of it
    face = car_front - 0.018
    z_lo, z_hi = 0.104, 0.868               # the fronts' bottom and top
    # the worktop: the slab, the marine edge (front lip and the side lips 1 mm lower: no top faces in one plane where
    # they cross), the upstand at the wall
    p["AccentTop"] += [s.rbox((1.8, 0.75, t), (0, 0, top - t / 2), r=0.006, seg=2),
                       s.rbox((1.796, 0.018, 0.012), (0, -0.365, top + 0.003), r=0.005, seg=1)]
    p["AccentTop"] += [s.rbox((0.018, 0.72, 0.011), (sx * 0.89, -0.002, top + 0.0025), r=0.005, seg=1) for sx in (-1, 1)]
    p["AccentTop"].append(s.rbox((1.796, 0.02, 0.1), (0, 0.363, top + 0.046), r=0.006, seg=2))
    # the units: carcasses 2 mm into the top's underside, plinths 4 mm into the carcasses
    # (hollow, open at the front: the drawers' boxes and the empty cupboard behind the fronts)
    for sx in (-1, 1):
        xc = sx * 0.61
        p["Body"] += s.cupboard(xc - 0.28, xc + 0.28, car_front, car_front + 0.68, 0.1, 0.874, t=0.018,
                                shelves=())  # no shelf: loot stands on end behind the doors (LootPose)
        p["AccentKick"].append(s.rbox((0.52, 0.6, 0.104), (xc, car_front + 0.05 + 0.3, 0.052), r=0.004, seg=1))
    # the modesty panel at the back of the knee space (5 mm into each carcass and up to the top)
    p["Body"].append(s.rbox((0.67, 0.018, 0.424), (0, 0.33, 0.662), r=0.004, seg=1))
    # the drawer stack on the left, a pull near each front's top; a label holder on each (baked); a box behind each
    labels = []
    z = z_hi
    for k, h in enumerate((0.13, 0.17, 0.2, 0.252)):
        zc = z - h / 2
        p[f"BodyDrawer{k}"].append(s.rbox((0.552, 0.02, h), (-0.61, car_front - 0.008, zc), r=0.003, seg=1))
        p[f"BodyDrawer{k}"] += s.tray(-0.89 + 0.024, -0.33 - 0.024, car_front + 0.002, car_front + 0.6, z - h + 0.016,
                                       min(h - 0.04, 0.2), t=0.012, r=0.0)
        p[f"TrimPullDrawer{k}"] += bow(-0.61, z - 0.042, face, length=0.2, r=0.007)
        labels.append(shapebake.plate((0.07, 0.028), (-0.61, face - 0.0005, z - 0.085 if h > 0.14 else z - 0.09), r=0.003))
        z -= h + 0.004
    # the cupboard on the right: two doors from the middle, their pulls upright at the meeting edges
    dw = (0.552 - 0.004) / 2
    for i, sd in enumerate((-1, 1)):
        xd = 0.61 + sd * (dw + 0.004) / 2
        p[f"BodyDoor{4 + i}"].append(s.rbox((dw, 0.02, z_hi - z_lo), (xd, car_front - 0.008, (z_lo + z_hi) / 2), r=0.003, seg=1))
        p[f"TrimPullDoor{4 + i}"] += bow(0.61 + sd * 0.032, 0.7, face, length=0.2, r=0.007, vertical=True)
    # the service duct along the back (into the upstand), the sockets on its face, two gas cocks
    duct_face = 0.3
    p["AccentDuct"].append(s.rbox((1.72, 0.064, 0.18), (0, duct_face + 0.032, top + 0.086), r=0.008, seg=2))
    # the back panel between the uprights, from the duct up to the top shelf, and a rail over the uprights: the rack is one mass
    p["AccentFrame"] += [s.rbox((1.72, 0.012, 1.522 - (top + 0.17)), (0, 0.356, (1.522 + top + 0.17) / 2), r=0.003, seg=1),
                         s.rbox((1.76, 0.044, 0.03), (0, 0.335, 1.735), r=0.006, seg=1)]
    for x in (-0.5, -0.38, 0.3, 0.42):
        p["AccentDevice"].append(s.rbox((0.072, 0.012, 0.072), (x, duct_face - 0.004, top + 0.1), r=0.006, seg=1))
    for x in (-0.12, 0.12):
        p["Trim"] += [s.rcyl(0.014, 0.05, (x, duct_face - 0.022, top + 0.06), axis="Y", seg=8, r=0.003, bevel_seg=1),
                      s.rcyl(0.007, 0.05, (x, duct_face - 0.065, top + 0.06), axis="Y", seg=8, r=0.002, bevel_seg=1, radius2=0.005),
                      s.rbox((0.012, 0.016, 0.055), (x, duct_face - 0.028, top + 0.093), r=0.004, seg=1)]
    # the uprights (5 mm into the top) and the two shelves: folded sheet with a lip down the front, on brackets
    ys = 0.335
    for x in (-0.86, 0.0, 0.86):
        p["AccentFrame"].append(s.rbox((0.04, 0.04, 0.84), (x, ys, top - 0.005 + 0.42), r=0.006, seg=1))
    shelves = (1.27, 1.51)
    screws = []
    for zs in shelves:
        p["AccentFrame"] += [s.rbox((1.76, 0.25, 0.022), (0, 0.23, zs), r=0.004, seg=1),
                             s.rbox((1.756, 0.014, 0.05), (0, 0.111, zs - 0.012), r=0.005, seg=2)]
        for x in (-0.86, 0.0, 0.86):
            p["AccentFrame"].append(s.rbox((0.012, 0.2, 0.06), (x, 0.24, zs - 0.038), r=0.004, seg=1))
            screws += [(x + d * 0.012, ys - 0.0205, zs - z) for d in (-1, 1) for z in (0.03, 0.06)]   # (on the upright's face)
    # what stands on the shelves: amber bottles (blue caps), white plastic bottles, boxes of gloves with a blue band
    s1, s2 = shelves[0] + 0.011, shelves[1] + 0.011

    def amber(x, zb, rad, h, y=0.24):
        b, c = bottle(x, y, zb, rad, h)
        p["AccentBottle"].append(b)
        p["AccentCap"].append(c)

    def white(x, zb, rad, h, y=0.24):
        b, c = bottle(x, y, zb, rad, h)
        p["AccentDevice"].append(b)
        p["AccentCap"].append(c)

    def gloves(x, zb, w=0.24, h=0.085, d=0.125, y=0.25):
        p["AccentDevice"].append(s.rbox((w, d, h), (x, y, zb + h / 2 - 0.002), r=0.004, seg=1))
        p["AccentCap"].append(s.rbox((w * 0.7, 0.004, h * 0.35), (x, y - d / 2 - 0.0005, zb + h * 0.55), r=0.0015, seg=1))

    amber(-0.74, s1, 0.05, 0.19); amber(-0.6, s1, 0.04, 0.15); gloves(-0.36, s1); white(-0.13, s1, 0.035, 0.14)
    amber(0.14, s1, 0.045, 0.17); gloves(0.4, s1, w=0.22, h=0.1); amber(0.66, s1, 0.05, 0.19)
    gloves(-0.66, s2, w=0.26, h=0.09); amber(-0.38, s2, 0.045, 0.17); white(-0.24, s2, 0.04, 0.15)
    amber(0.24, s2, 0.05, 0.19); gloves(0.55, s2, w=0.26, h=0.11)
    # the rack of sample tubes at the back of the top (the front middle stays clear for loot)
    rx, ry = 0.04, 0.2
    # (two plates between two end plates standing 2 mm into the top)
    p["AccentCap"] += [s.rbox((0.3, 0.09, 0.008), (rx, ry, top + 0.054), r=0.003, seg=1),
                       s.rbox((0.3, 0.09, 0.008), (rx, ry, top + 0.012), r=0.003, seg=1)]
    p["AccentCap"] += [s.rbox((0.008, 0.08, 0.06), (rx + sx * 0.146, ry, top + 0.028), r=0.002, seg=1) for sx in (-1, 1)]
    for i in range(5):
        x = rx - 0.1 + i * 0.05
        p["AccentDevice"].append(s.rcyl(0.008, 0.1, (x, ry, top + 0.064), seg=6, r=0.004, bevel_seg=1))
        p["AccentBottle" if i % 2 else "AccentOptic"].append(s.rcyl(0.0095, 0.016, (x, ry, top + 0.12), seg=6, r=0.003, bevel_seg=1))
    # the microscope (built facing -y, then turned): a heavy foot, the C-arm, the black stage with the lamp under it,
    # the nosepiece with three objectives, the binocular head leaning to the user, focus knobs each side
    mic = defaultdict(list)
    mic["AccentDevice"] += [s.rbox((0.19, 0.25, 0.045), (0, 0, 0.022), r=0.016, seg=2),
                            s.loft([(0.0, 0.05, 0.055, 3, 0, 0.075), (0.12, 0.045, 0.045, 3, 0, 0.09), (0.24, 0.05, 0.05, 3, 0, 0.08),
                                    (0.3, 0.05, 0.065, 3, 0, 0.035), (0.33, 0.05, 0.07, 3, 0, 0.012)], seg=8, round_caps=0.012, loc=(0, 0, 0.04)),
                            s.rbox((0.12, 0.11, 0.07), (0, 0.0, 0.37), r=0.022, seg=2, rot=(math.radians(-18), 0, 0))]
    mic["AccentOptic"] += [s.rbox((0.15, 0.15, 0.014), (0, -0.025, 0.17), r=0.004, seg=1),
                           s.rcyl(0.03, 0.028, (0, -0.025, 0.055), seg=8, r=0.004, bevel_seg=1)]
    mic["Trim"].append(s.rcyl(0.034, 0.03, (0, -0.02, 0.3), seg=8, r=0.004, bevel_seg=1))
    for a in (-1, 0, 1):
        mic["Trim"].append(s.rcyl(0.011, 0.055 - abs(a) * 0.01, (a * 0.022, -0.02 - (1 - abs(a)) * 0.012, 0.258 + abs(a) * 0.005),
                                  seg=8, r=0.002, bevel_seg=1))
    lean = math.radians(38)                      # (the eyepieces lean to the user, out of the head)
    for sx in (-1, 1):
        mic["AccentOptic"] += [s.rcyl(0.016, 0.1, (sx * 0.03, -0.045, 0.43), seg=8, r=0.003, bevel_seg=1, rot=(lean, 0, 0)),
                               s.rcyl(0.028, 0.03, (sx * 0.06, 0.075, 0.12), axis="X", seg=8, r=0.006, bevel_seg=1)]
    for role, bms in mic.items():
        p[role] += turned(bms, (-0.6, 0.06, top - 0.002), math.radians(-40))
    # the centrifuge: a rounded drum, a dark domed lid (the seam between them is its line), a sloped fascia with the display
    cx, cy = 0.62, 0.08
    p["AccentDevice"].append(s.loft([(0.0, 0.155, 0.175, 4.5), (0.1, 0.16, 0.18, 4.5), (0.15, 0.155, 0.175, 4.5)], seg=18,
                                    round_caps=0.02, loc=(cx, cy, top - 0.002)))
    p["AccentOptic"].append(s.loft([(0.0, 0.15, 0.17, 4.0), (0.025, 0.148, 0.168, 4.0), (0.045, 0.11, 0.125, 3.0), (0.052, 0.0, 0.0)],
                                   seg=18, loc=(cx, cy + 0.005, top + 0.14)))
    # (the fascia leans back by 28°: its face looks forward and up; the display and knobs sit on that face)
    tilt = math.radians(-28)
    fc = Vector((cx, cy - 0.17, top + 0.065))
    n = Vector((0, -math.cos(tilt), -math.sin(tilt)))          # the face's normal
    u = Vector((0, -math.sin(tilt), math.cos(tilt)))           # up along the face
    p["AccentOptic"].append(s.rbox((0.3, 0.06, 0.1), fc, r=0.012, seg=2, rot=(tilt, 0, 0)))
    p["Eye"].append(s.rbox((0.12, 0.006, 0.042), fc + n * 0.031 + u * 0.01 + Vector((-0.06, 0, 0)), r=0.002, seg=1, rot=(tilt, 0, 0)))
    p["AccentDevice"] += [s.rcyl(0.014, 0.012, fc + n * 0.034 + u * 0.005 + Vector((0.07 + k * 0.04, 0, 0)), axis="Y", seg=8, r=0.003,
                                 bevel_seg=1, rot=(tilt, 0, 0)) for k in (0, 1)]
    # baked only: the label holders, the bracket screws, the duct's cover seam screws
    extra = labels + shapebake.rivets(screws, "-Y", r=0.005, h=0.0015)
    extra += shapebake.rivets([(x, duct_face - 0.0005, top + 0.155) for x in (-0.7, -0.25, 0.2, 0.65)], "-Y", r=0.004, h=0.0012)
    shapebake.detail("clinic_bench", extra, waves=0.0002, wavy=("AccentDuct", "AccentFrame"))
    return export("clinic_bench", dict(p))


# --------------------------------------------------------------------------- standing desk

def foot_bar(x, half, z0, h_mid, h_end, w=0.07):
    """A desk frame's foot: a steel bar along Y, tallest under the column and sloping down to its rounded ends."""
    rings = []
    for k in range(7):
        u = -1 + 2 * k / 6
        y = u * half
        hh = h_end + (h_mid - h_end) * (1 - abs(u) ** 1.6)
        rings.append((y, w / 2, hh / 2, 4.0, 0.0, 0.0))
    bm = s.loft([(y, a, b, n) for y, a, b, n, _, _ in rings], seg=10, round_caps=0.02)
    # the loft runs along Z with its sections centred: turn it to Y, then lift each section to stand on z0
    s.place(bm, rot=(-math.pi / 2, 0, 0))
    for v in bm.verts:
        u = max(-1.0, min(1.0, v.co.y / half))
        hh = h_end + (h_mid - h_end) * (1 - abs(u) ** 1.6)
        v.co.z += z0 + hh / 2
    return s.place(bm, (x, 0, 0))


def monitor_on_arm(y_face, zc, w, h, depth=0.03, chin=0.022):
    """A flat monitor facing -Y with its face at y_face, centred at zc: a thin housing, a narrow bezel and a deeper chin,
    a rounded hump on its back and the VESA plate the arm holds. Returns (housing parts, glass)."""
    yc = y_face + depth / 2
    housing = [s.rbox((w, depth, h), (0, yc, zc), r=0.006, seg=2),
               s.rbox((w * 0.6, 0.05, h * 0.62), (0, y_face + depth + 0.012, zc - 0.01), r=0.02, seg=2),
               s.rbox((0.11, 0.02, 0.11), (0, y_face + depth + 0.044, zc - 0.01), r=0.006, seg=1)]
    gw, gh = w - 0.022, h - 0.011 - chin
    glass = s.rbox((gw, 0.004, gh), (0, y_face + 0.001, zc + (chin - 0.011) / 2), r=0.0008, seg=1)
    return housing, glass


def link(p0, p1, w, h):
    """A flat arm segment (w wide across, h tall) between two points in plan at one height, rounded ends."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    length = d.length + w
    ang = math.atan2(d.y, d.x)
    return s.rbox((length, w, h), ((p0 + p1) / 2), r=min(w, h) * 0.45, seg=2, rot=(0, 0, ang))


def loose_mouse(name, x, y, z):
    """A loose mouse's spot (PropSpots: the game takes it off the model and now and then puts a real thing there): the
    body of keyboard.py's mouse, its middle at x, y on the desk top z, as a part of its own."""
    body = s.loft([(0.0, 0.029, 0.054, 2.6), (0.012, 0.031, 0.056, 2.5), (0.026, 0.027, 0.047, 2.3, 0, 0.004),
                   (0.034, 0.016, 0.03, 2.2, 0, 0.008), (0.0365, 0.0, 0.0, 2, 0, 0.01)], seg=24)
    s.groove(body, "X", 0.0, 0.0012, 0.0014)
    s.place(body, (x, y, z))
    return s.part(name, [body])


def model_standing_desk():
    """Sit-stand desk 1.4 x 0.7 at standing height, its top at 1.1 (the footprint and the loot's height as before).
    How one is made: a 30 mm oak-veneer top on a black powder-coated steel frame — two T-feet on rubber glides, two
    rectangular columns of three telescoping stages (each stage narrower, a dark guide collar at each joint: the stepped
    column is what says 'this desk goes up'), a motor housing at each column's head, side brackets screwed under the top
    and a crossbar between them, a wire tray hanging under the back for the cables; the up/down handset under the front
    edge. On it a 27" monitor floating on a clamp-mounted aluminium arm (a pole at the back edge, two links), keyboard
    and mouse at the front, loose things of the game (LooseGamekeyboard0, LooseMouse0; the middle of the top stays
    clear: Furnisher's loot at 1.105).
    What reads at 3–5 m: the warm slab high on two slim dark columns with their steps, the flat T-feet, the shadow of
    the tray under the back, the dark monitor held off the top by the bright arm."""
    p = defaultdict(list)
    top, t = 1.1, 0.03
    p["Body"].append(s.rbox((1.4, 0.7, t), (0, 0, top - t / 2), r=0.007, seg=3))
    under = top - t
    for sx in (-1, 1):
        x = sx * 0.6
        p["Accent"].append(foot_bar(x, 0.325, 0.006, 0.058, 0.03, w=0.078))
        p["AccentGlide"] += [s.rcyl(0.018, 0.014, (x, y, 0.007), seg=8, r=0.003, bevel_seg=1) for y in (-0.29, 0.29)]
        # the column: three stages, the widest at the floor, each 4 cm into the one below; a guide collar at each joint
        stages = [((0.078, 0.098), 0.05, 0.6), ((0.065, 0.085), 0.56, 0.84), ((0.052, 0.072), 0.80, 1.02)]
        for (wx, wy), z0, z1 in stages:
            p["Accent"].append(s.rbox((wx, wy, z1 - z0), (x, 0.0, (z0 + z1) / 2), r=0.006, seg=1))
        for (wx, wy), z0, z1 in stages[:2]:
            p["AccentGlide"].append(s.rbox((wx + 0.006, wy + 0.006, 0.016), (x, 0.0, z1 - 0.006), r=0.004, seg=1))
        # the motor housing at the column's head, the side bracket under the top (3 mm into it)
        p["Accent"] += [s.rbox((0.09, 0.11, 0.05), (x, 0.0, under - 0.03 - 0.016), r=0.01, seg=1),
                        s.rbox((0.06, 0.62, 0.03), (x, 0.0, under - 0.015 + 0.003), r=0.006, seg=1)]
    # the crossbar between the brackets, the cable tray under the back (a folded U of sheet, hung on two straps)
    p["Accent"].append(s.rbox((1.16, 0.05, 0.04), (0, 0.06, under - 0.02 + 0.002), r=0.006, seg=1))   # (1 cm into each bracket)
    # (the tray: a floor and two walls of sheet, the walls 3 mm into the floor's edges)
    zt = under - 0.1
    p["Accent"] += [s.rbox((0.86, 0.1, 0.01), (0, 0.285, zt + 0.005), r=0.003, seg=1)]
    p["Accent"] += [s.rbox((0.858, 0.01, 0.06), (0, 0.285 + sy * 0.044, zt + 0.027), r=0.003, seg=1) for sy in (-1, 1)]
    # (the straps: flat under the top, 1 mm into it, and down the front wall into its top edge)
    p["Accent"] += [s.rbox((0.03, 0.11, 0.008), (sx * 0.38, 0.285, under - 0.003), r=0.002, seg=1) for sx in (-1, 1)]
    p["Accent"] += [s.rbox((0.022, 0.008, 0.05), (sx * 0.38, 0.241, under - 0.03), r=0.002, seg=1) for sx in (-1, 1)]
    p["AccentPaddle"].append(s.rbox((0.3, 0.05, 0.035), (0, 0.285, under - 0.075), r=0.008, seg=1))       # the power strip in the tray
    # the handset under the front edge, its face sloping to the user (buttons and display baked)
    hx = 0.45
    p["AccentPaddle"] += [s.rbox((0.14, 0.06, 0.026), (hx, -0.31, under - 0.012), r=0.008, seg=2),
                          s.rbox((0.13, 0.016, 0.03), (hx, -0.338, under - 0.018), r=0.006, seg=2, rot=(math.radians(-30), 0, 0))]
    # the monitor arm: a clamp on the back edge, the pole, two links, the head into the monitor's VESA plate
    ax, ay = 0.0, 0.33
    arm = [s.rbox((0.07, 0.07, 0.03), (ax, ay - 0.005, top + 0.013), r=0.008, seg=2),
           s.rbox((0.07, 0.02, 0.09), (ax, ay + 0.027, top - 0.03), r=0.006, seg=2),
           s.rbox((0.06, 0.06, 0.016), (ax, ay - 0.01, under - 0.05), r=0.005, seg=1),
           s.rcyl(0.008, 0.06, (ax, ay - 0.01, under - 0.025), seg=8, r=0.002, bevel_seg=1),
           s.rcyl(0.018, 0.29, (ax, ay, top + 0.02 + 0.145), seg=10, r=0.004, bevel_seg=1)]
    zj = top + 0.27
    elbow = (-0.17, 0.25)
    arm += [s.rcyl(0.024, 0.05, (ax, ay, zj), seg=10, r=0.004, bevel_seg=1),
            link((ax, ay, zj), (elbow[0], elbow[1], zj), 0.034, 0.04),
            s.rcyl(0.022, 0.06, (elbow[0], elbow[1], zj + 0.02), seg=10, r=0.004, bevel_seg=1)]
    y_face, zc = 0.09, top + 0.32
    head_y = y_face + 0.03 + 0.06
    arm += [link((elbow[0], elbow[1], zj + 0.03), (0.0, head_y + 0.02, zj + 0.03), 0.032, 0.036),
            s.rcyl(0.02, 0.06, (0.0, head_y + 0.02, zj + 0.03), seg=10, r=0.004, bevel_seg=1),
            s.rbox((0.04, 0.05, 0.06), (0.0, head_y - 0.005, zc - 0.01), r=0.008, seg=2)]
    arm.append(s.rbox((0.03, 0.03, zc - 0.01 - (zj + 0.03)), (0.0, head_y + 0.005, (zc - 0.01 + zj + 0.03) / 2), r=0.006, seg=1))
    p["AccentArm"] = arm
    housing, glass = monitor_on_arm(y_face, zc, 0.62, 0.37)
    p["AccentMonitor"] = housing
    p["Eye"] = [glass]
    # the monitor's cable: out of the hump, down the pole, into the tray
    # (along the pole's side, over the clamp, behind the top's back edge, into the tray)
    p["AccentCable"].append(s.tube([(0.05, head_y - 0.02, zc - 0.08), (0.024, ay - 0.005, top + 0.22), (0.021, ay, top + 0.06),
                                    (0.05, 0.356, top + 0.012), (0.06, 0.354, top - 0.04), (0.12, 0.3, under - 0.06)],
                                   0.0035, res=1, segments_per=5))
    for name, bms in p.items():
        s.part(name, bms)
    # the keyboard and the mouse are loose things of the game (PropSpots takes them off and now and then puts a real
    # keyboard there): parts of their own, and the top is baked as if they were not there
    keyboard.add("LooseGamekeyboard0", (-0.04, -0.17, top), light=False, mouse=0.0)
    loose_mouse("LooseMouse0", -0.04 + 0.31, -0.17 - 0.012, top)
    shapebake.SWAPPED["standing_desk"] = ("Loose",)
    # baked only: the bracket screws under the top, the handset's buttons and its display window
    # (the screws' heads on the brackets' undersides; the handset's face leans by -30°, the plates lie on it)
    extra = shapebake.rivets([(sx * 0.6, y, under + 0.003 - 0.03 - 0.0005) for sx in (-1, 1) for y in (-0.25, 0.25)], "-Z", r=0.006, h=0.0015)
    tilt = math.radians(-30)
    fc, n = Vector((hx, -0.338, under - 0.018)), Vector((0, -math.cos(tilt), -math.sin(tilt)))
    for dx, size in ((-0.04, (0.018, 0.012)), (-0.015, (0.018, 0.012)), (0.03, (0.04, 0.014))):
        b = shapebake.plate(size, (0, 0, 0), r=0.003, proud=0.0015)
        extra.append(s.place(b, fc + n * 0.008 + Vector((dx, 0, 0)), (tilt, 0, 0)))
    shapebake.detail("standing_desk", extra, waves=0.0002, wavy=("Body",))
    return export("standing_desk", {})


# --------------------------------------------------------------------------- bean bag

GORES = 6               # side panels of the sack (its seams run from the floor to the top)
AROUND = GORES * 10     # vertices round the sack: a seam on every tenth column
RINGS = 30              # from the floor's pole to the top's


def bag_point(theta, phi, rnd_phase):
    """The sack's surface: theta round it (0 at the front, -Y), phi from the bottom pole (0) to the top (pi).
    An ellipsoid fattened low and flattened on the floor, higher at the back, with the seat pressed into its front top,
    slump creases round its lower belly and the vinyl gathered into small folds round the seat's rim."""
    A, B = 0.444, 0.432                          # half-width, half-depth at the widest
    hx, hy = math.sin(theta), -math.cos(theta)  # direction in plan
    r_plan = (1 + 0.035 * math.sin(theta + 0.6)) / math.sqrt((hx / A) ** 2 + (hy / B) ** 2)   # (one side slumped)
    H = 0.6 + 0.16 * (1 - math.cos(theta)) / 2 + 0.03 * math.sin(theta)  # 0.6 at the front, 0.76 at the back, one shoulder higher
    sp = math.sin(phi)
    rho = r_plan * (sp ** 0.5 if phi < math.pi / 2 else sp ** 0.85)
    z = H * ((1 - math.cos(phi)) / 2) ** 1.55
    # slump creases round the belly: sharp-bottomed valleys, strongest a third of the way up
    belly = math.exp(-((phi / math.pi - 0.36) / 0.13) ** 2)
    crease = 0.0
    for k, ph, amp in rnd_phase:
        crease += amp * (abs(math.sin(k * theta / 2 + ph)) ** 0.6 - 0.6)
    # …and the roll where the sack bulges out over the floor, its height wandering round the bag
    roll_at = 0.16 + 0.03 * math.sin(2 * theta + rnd_phase[0][1])
    rho *= 1 + belly * crease + 0.05 * math.exp(-((phi / math.pi - roll_at) / 0.06) ** 2)
    x, y = hx * rho, hy * rho
    # the seat: a hollow pressed into the front top, the bag's top drawn down into it
    up = max(0.0, min(1.0, (phi / math.pi - 0.35) / 0.4))
    up = up * up * (3 - 2 * up)
    sx, sy = 0.27, 0.21
    dist2 = (x / sx) ** 2 + ((y + 0.12) / (sy if y < -0.12 else 0.13)) ** 2   # (steep behind: no trough up the backrest)
    z -= 0.26 * math.exp(-dist2) * up
    # the rim of the seat: gathered vinyl, small radial folds
    rim = math.exp(-((math.sqrt(dist2) - 1.15) / 0.35) ** 2) * up
    ang = math.atan2(y + 0.12, x)
    z += 0.007 * rim * math.sin(9 * ang + 0.7) + 0.004 * rim * math.sin(15 * ang + 2.1)
    return Vector((x, y, z))


def model_bean_bag():
    """Bean bag chair ~0.89 across, ~0.75 high at the back (the footprint as before): how one is made — six gores of
    tan faux-leather vinyl sewn into a sack with piped seams (the seams pinch the sides: lines from the floor up to the
    seat's rim; none runs over the front, where it would score the backrest), filled two-thirds with beads, so it slumps: flat and fat where it meets the floor, creased round its belly,
    the seat pressed into its front top with the vinyl gathered into folds round the hollow, the back standing up as the
    backrest. A webbing carry strap is sewn on at the back top. What reads at 3–5 m: the soft pear silhouette with the
    hollow seat and its shadow, the backrest hump, the creases catching the lamp, the seams as lines."""
    rnd = random.Random(11)
    phases = [(k, rnd.uniform(0, math.pi), amp) for k, amp in ((5, 0.016), (9, 0.01), (14, 0.006))]
    bm = bmesh.new()
    bottom = bm.verts.new((0, 0, 0))
    rings = []
    for i in range(1, RINGS):
        phi = math.pi * i / RINGS
        ring = []
        for j in range(AROUND):
            theta = 2 * math.pi * j / AROUND
            co = bag_point(theta, phi, phases)
            if j % 10 == 5 and 2 < i < RINGS * 0.55:           # the seam: the vinyl pulled in along the piping
                d = Vector((co.x, co.y, 0))
                if d.length > 1e-6:
                    co -= d.normalized() * 0.006
            ring.append(bm.verts.new(co))
        rings.append(ring)
    top = bm.verts.new(sum((v.co for v in rings[-1]), Vector()) / AROUND)     # (the last ring's middle: H differs round it)
    for j in range(AROUND):
        k = (j + 1) % AROUND
        bm.faces.new((bottom, rings[0][k], rings[0][j]))
        bm.faces.new((rings[-1][j], rings[-1][k], top))
        for a, b in zip(rings, rings[1:]):
            bm.faces.new((a[j], a[k], b[k], b[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # the piping along the seams (baked only: a cord standing ~6 mm proud of the pulled-in seam)
    piping = []
    for gidx in range(GORES):
        theta = 2 * math.pi * (gidx + 0.5) / GORES       # (on the seam columns: j % 10 == 5)
        pts = []
        for i in range(3, int(RINGS * 0.55) + 1):
            co = bag_point(theta, math.pi * i / RINGS, phases)
            d = Vector((co.x, co.y, 0))
            pts.append(co - d.normalized() * 0.004 if d.length > 1e-6 else co)
        piping.append(s.tube(pts, 0.0045, res=1, segments_per=2))
    # the carry strap: a loop of webbing sewn into the back top, its ends sunk 1.6 cm into the vinyl
    theta_s = math.pi
    a = bag_point(theta_s - 0.22, math.pi * 0.72, phases)
    b = bag_point(theta_s + 0.22, math.pi * 0.72, phases)
    mid = bag_point(theta_s, math.pi * 0.72, phases)
    out = Vector((mid.x, mid.y, 0)).normalized()
    pts = [a - out * 0.016, a + out * 0.006 + Vector((0, 0, 0.006)), mid + out * 0.018 + Vector((0, 0, 0.012)),
           b + out * 0.006 + Vector((0, 0, 0.006)), b - out * 0.016]
    strap = s.tube(pts, 0.012, res=2, segments_per=6)
    shapebake.detail("bean_bag", piping, waves=0.0, wavy=())
    return export("bean_bag", {"Body": [bm], "AccentHandle": [strap]}, sharp={"Body": 80.0})


MODELS = {
    "clinic_bench": model_clinic_bench,
    "standing_desk": model_standing_desk,
    "bean_bag": model_bean_bag,
}


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = None
    if "--only" in args:
        only = set(args[args.index("--only") + 1].split(",")) if args.index("--only") + 1 < len(args) else set()
        if only - set(MODELS):
            sys.exit(f"unknown model(s): {', '.join(sorted(only - set(MODELS)))}; known: {', '.join(MODELS)}")
    s.clear_scene()
    for name, fn in MODELS.items():
        if only is None or name in only:
            fn()
    print("DONE")
