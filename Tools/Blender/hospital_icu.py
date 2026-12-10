"""The hospital's intensive care unit modelled as the things it is made of (skill designed-model): the powered ICU bed
(icu_bed), the ceiling pendant with its monitors over the bed head (icu_boom), the ventilator on its wheeled stand
(ventilator), the infusion pole with its stack of pumps (infusion_pole) and the patient recliner beside the bed
(patient_recliner).

The references (picked by the user, Logs/designed/icu): a modern single ICU room — a white ceiling boom over the bed
head carrying monitors, a headwall of devices, a ventilator; an ICU bed with a ventilator on a wheeled stand beside it;
a single room with a powered bed (white moulded head and foot boards, split side rails, blue roller bumpers at the
corners) and a grey vinyl patient recliner in white plastic side shells; an open bay of ICU beds on white scissor
lifts with side rails and blue mattresses.

What an ICU reads as from 3-5 m: the big white moulded bed with four split rails standing up round a white sheet, the
dark gap of the lift under it; screens everywhere — over the bed head on the boom, on the ventilator's tilted panel,
the small displays of the pump stack; the corrugated hoses looping from the ventilator; the bags high on the pole.
All five are original: no brand names, no logos.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_icu.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=icu_bed,icu_boom,ventilator,infusion_pole,patient_recliner
      bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). The boom hangs from the 2.75 m ceiling: its origin is on the floor
under its ceiling mount, the mount's top plate at z 2.75, nothing lower than 1.55. Object names are material roles: Body
(the main material), Accent… / Trim… (a part of another real material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces), Eye (screens' glass, as the other hospital pieces). Nothing moves.
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from home_beds import bend_y, cuts, drape, pillow  # noqa: E402
from hospital_ward import export, leg  # noqa: E402
from office_seating import fillet, rrect, sweep  # noqa: E402
from rooms2_work import orient, prism, rod  # noqa: E402
from upholstery import Soft  # noqa: E402

DEG = math.pi / 180
CEILING = 2.75


def parts(*names):
    return {k: [] for k in names}


def add(P, name, *bms):
    P.setdefault(name, []).extend(bms)


def recentre(P, x=False, y=True):
    """Move every shape so the footprint is centred on the origin (y and/or x); returns the shift."""
    vs = [v.co for bms in P.values() for b in bms for v in b.verts]
    d = Vector((-(min(v.x for v in vs) + max(v.x for v in vs)) / 2 if x else 0.0,
                -(min(v.y for v in vs) + max(v.y for v in vs)) / 2 if y else 0.0, 0.0))
    for bms in P.values():
        for b in bms:
            bmesh.ops.translate(b, vec=d, verts=b.verts)
    return d


def bar(p0, p1, w, h, r=0.006):
    """A flat bar (w across x, h across, rounded edges) from p0 to p1 (a scissor arm, a strut)."""
    length = (Vector(p1) - Vector(p0)).length
    return orient(s.rbox((w, h, length), (0, 0, length / 2), r=r, seg=1), p0, p1)


def catmull(points, step):
    """Points every `step` metres along a Catmull-Rom curve through the points (a hose's way)."""
    P = [Vector(p) for p in points]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    dense = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(24):
            t = k / 24
            dense.append(0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                                + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    dense.append(P[-2])
    out, acc, last = [dense[0]], 0.0, dense[0]
    for q in dense[1:]:
        acc += (q - last).length
        last = q
        if acc >= step:
            out.append(q)
            acc = 0.0
    if (out[-1] - dense[-1]).length > step * 0.3:
        out.append(dense[-1])
    else:
        out[-1] = dense[-1]
    return [tuple(p) for p in out]


def hose(points, r, pitch=0.03, dip=0.78):
    """A corrugated breathing hose along a smooth curve through the points: rings every pitch, the valleys `dip` of the
    radius (the ribs catch the light along the loop), plain cuffs at both ends."""
    pts = catmull(points, pitch / 2)
    radii = [1.0 if k % 2 == 0 or k < 2 or k > len(pts) - 3 else dip for k in range(len(pts))]
    return s.tube(pts, r, res=1, smooth=False, radii=radii)


def castor_twin(P, out, cap, x, y, r=0.0625, z_top=0.13, trail=(0.0, 0.03), seg=12):
    """A twin-wheel castor: two wheels either side of a moulded housing on a swivel stem up to z_top, a coloured cap
    over the housing's top (the blue dots at a bed's feet)."""
    cx, cy = x + trail[0], y + trail[1]
    w = max(0.018, r * 0.45)
    pair = s.rcyl(r, w * 2.6, (0, 0, 0), axis="X", seg=seg, r=min(0.008, r * 0.2), bevel_seg=1)
    s.groove(pair, "X", 0.0, w * 0.8, r * 0.45)              # the gap between the twin wheels (one drum, half the triangles)
    add(P, out, s.place(pair, (cx, cy, r * math.cos(math.pi / seg))))
    add(P, out, s.rbox((w * 0.85, r * 1.5, r * 1.3), (cx, cy - 0.01 * math.copysign(1, trail[1] or 1), r * 1.3), r=r * 0.18, seg=1))
    add(P, cap, s.rcyl(w * 1.15, 0.016, (x, y, r * 2 + 0.006), seg=10, r=0.005, bevel_seg=1))
    if z_top > r * 2 + 0.012:
        add(P, out, s.rcyl(r * 0.28, z_top - r * 2 + 0.006, (x, y, (z_top + r * 2) / 2 + 0.004), seg=8, r=0.002, bevel_seg=1))


def star_base(P, legs, castor, hub, r_tip, z_leg=0.1, wheel=0.025, hub_r=0.06, thick=1.0):
    """A five-star stand: a dark hub, five tapering legs to r_tip, a twin-wheel castor under each tip."""
    add(P, hub, s.lathe([(0.0, z_leg - 0.03), (hub_r * 0.95, z_leg - 0.03), (hub_r, z_leg - 0.015), (hub_r * 0.9, z_leg + 0.04),
                         (hub_r * 0.55, z_leg + 0.065), (0.0, z_leg + 0.07)], seg=15))
    for k in range(5):
        a = math.pi / 2 + k * 2 * math.pi / 5
        d = Vector((math.cos(a), math.sin(a), 0))
        tip = d * r_tip
        add(P, legs, leg(d * hub_r * 0.5 + Vector((0, 0, z_leg + 0.01)), tip + Vector((0, 0, 2 * wheel + 0.03)), 0.019 * thick, 0.012 * thick, seg=8))
        add(P, castor, s.rbox((0.024, 0.042, 0.03), (tip.x, tip.y, 2 * wheel + 0.02), r=0.007, seg=1,
                              rot=(0, 0, a - math.pi / 2)))
        pair = s.rcyl(wheel, 0.046, (0, 0, 0), axis="X", seg=8, r=0.004, bevel_seg=1)
        s.groove(pair, "X", 0.0, 0.012, wheel * 0.45)
        add(P, castor, s.place(pair, (tip.x, tip.y, wheel * math.cos(math.pi / 8)), rot=(0, 0, a - math.pi / 2)))


# --------------------------------------------------------------------------- the ICU bed

def model_icu_bed():
    """Powered ICU bed 1.0 x 2.25, the mattress top at 0.62; its head at +Y (the wall). How such a bed is made: a white
    powder-coated base frame on four 125 mm twin-wheel castors with blue caps, a grey moulded shroud over its middle; a
    scissor lift (two crossed white arms each side, an actuator between them) carrying the white deck frame; the deck's
    backrest raised about 30 degrees; thick white moulded head and foot boards with a hand-grip slot, blue roller
    bumpers at all four corners, a thin blue line along the foot board and the foot rails; four split side rails
    (moulded white frames round a long window), the head pair carrying a small control panel with a display; a blue
    mattress under a white fitted sheet bending with the backrest, a pillow, a folded blanket at the foot.

    What reads at 3-5 m: the four white rails standing up round the white bed, the raised backrest, the big moulded
    boards at the ends with the blue line and bumpers, the dark gap of the scissors over the base.

    Loot: the sheet at z 0.63, x -0.3..0.3, y -0.55..0.05 (the blanket lies further to the foot, the pillow on the
    backrest)."""
    P = parts("Body", "AccentBase", "AccentLift", "AccentCastor", "AccentCap", "AccentBoard", "AccentRail",
              "AccentStripe", "AccentBumper", "AccentPanel", "Eye", "AccentMattress", "AccentSheet", "AccentBlanket")
    th = 30 * DEG
    hinge_y, deck_top = 0.22, 0.47
    # ---- the base: side tubes, cross members over the castors, the moulded shroud between them
    for sx in (-1, 1):
        add(P, "Body", s.rbox((0.07, 1.84, 0.06), (sx * 0.3, 0.0, 0.17), r=0.012, seg=1))
    for sy in (-1, 1):
        add(P, "Body", s.rbox((0.84, 0.09, 0.06), (0.0, sy * 0.95, 0.17), r=0.014, seg=1))
    add(P, "AccentBase", s.rbox((0.5, 1.2, 0.08), (0.0, -0.05, 0.19), r=0.03, seg=2))
    add(P, "AccentBase", s.rbox((0.66, 0.16, 0.1), (0.0, -0.95, 0.2), r=0.035, seg=2))       # the foot end's cover
    add(P, "AccentBase", s.rbox((0.66, 0.16, 0.1), (0.0, 0.95, 0.2), r=0.035, seg=2))
    for sx in (-1, 1):                                                                     # brake pedals at the foot
        add(P, "AccentCap", s.rbox((0.08, 0.06, 0.02), (sx * 0.2, -1.04, 0.16), r=0.008, seg=2, rot=(-12 * DEG, 0, 0)))
        add(P, "AccentBase", s.rbox((0.03, 0.08, 0.04), (sx * 0.2, -1.0, 0.17), r=0.008, seg=1))
    for sx in (-1, 1):
        for sy in (-1, 1):
            castor_twin(P, "AccentCastor", "AccentCap", sx * 0.38, sy * 0.95, z_top=0.15, trail=(0.0, -sy * 0.03), seg=10)
    # ---- the scissor lift: two crossed arms each side, a pin at the cross, a guide rail on the base, an actuator
    zb, zt = 0.21, 0.405
    for sx in (-1, 1):
        x = sx * 0.27
        add(P, "Body", bar((x - sx * 0.02, -0.62, zb), (x - sx * 0.02, 0.5, zt), 0.03, 0.05))
        add(P, "Body", bar((x + sx * 0.02, 0.5, zb), (x + sx * 0.02, -0.62, zt), 0.03, 0.05))
        add(P, "AccentLift", s.rcyl(0.022, 0.1, (x, -0.06, (zb + zt) / 2), axis="X", seg=10, r=0.004, bevel_seg=1))
    for y, z in ((-0.62, zb), (-0.62, zt)):                  # the pins at the arms' ends (the +Y ends on the rails)
        add(P, "AccentLift", s.rcyl(0.018, 0.63, (0, y, z), axis="X", seg=8, r=0.003, bevel_seg=1))
    add(P, "AccentLift", rod((0, -0.5, 0.235), (0, 0.42, 0.37), 0.035, seg=12, bevel=0.006),          # the actuator
        rod((0, 0.18, 0.31), (0, 0.6, 0.395), 0.02, seg=10, bevel=0.004))
    add(P, "AccentLift", s.rbox((0.58, 0.05, 0.04), (0, 0.5, zt), r=0.01, seg=1),
        s.rbox((0.58, 0.05, 0.04), (0, 0.5, zb), r=0.01, seg=1))
    # ---- the deck frame and the deck: the seat and leg pan flat, the backrest raised
    for sx in (-1, 1):
        add(P, "Body", s.rbox((0.05, 1.95, 0.06), (sx * 0.425, 0.0, 0.43), r=0.012, seg=1))
    for sy in (-1, 1):
        add(P, "Body", s.rbox((0.9, 0.05, 0.06), (0.0, sy * 0.975, 0.43), r=0.012, seg=1))
    add(P, "Body", s.rbox((0.86, 0.06, 0.05), (0, -0.62, 0.43), r=0.01, seg=1))
    add(P, "AccentBase", s.rbox((0.84, 1.17, 0.02), (0.0, hinge_y - 0.585 - 0.005, deck_top - 0.01), r=0.006, seg=1))
    back = s.rbox((0.84, 0.74, 0.02), (0.0, hinge_y + 0.375, deck_top - 0.01), r=0.006, seg=1)
    add(P, "AccentBase", bend_y(back, hinge_y, deck_top - 0.02, th, blend=0.001))
    for sx in (-1, 1):                                       # IV-pole sockets at the head corners
        add(P, "Body", s.rcyl(0.02, 0.12, (sx * 0.44, 1.0, 0.47), seg=12, r=0.004, bevel_seg=1))
    # ---- the boards: thick moulded panels, a rounded top, a hand grip slot near the top, in sockets on the frame
    for y, z1, foot in ((1.05, 1.0, False), (-1.05, 0.9, True)):
        z0 = 0.37
        board = s.rbox((0.94, 0.05, z1 - z0), (0.0, y, (z0 + z1) / 2), r=0.024, seg=2)
        cuts(board, "X", [-0.3, -0.1, 0.1, 0.3])
        for v in board.verts:
            if v.co.z > z1 - 0.05:
                v.co.z += 0.035 * (1 - (v.co.x / 0.47) ** 2) - 0.035
        board = s.boolean(board, s.rbox((0.4, 0.1, 0.06), (0.0, y, z1 - 0.1), r=0.028, seg=2), "DIFFERENCE")
        s.bevel_edges(board, 0.004, seg=1, angle=50)
        add(P, "AccentBoard", board)
        face = -1 if foot else 1
        if foot:          # the blue line across the foot board's outer face, a dark chart panel over it
            add(P, "AccentStripe", s.rbox((0.84, 0.006, 0.022), (0.0, y - 0.0245, 0.5), r=0.003, seg=1))
            add(P, "AccentPanel", s.rbox((0.3, 0.008, 0.1), (0.0, y - 0.0235, 0.64), r=0.01, seg=1))
        for sx in (-1, 1):    # the corner bumpers: blue rollers on a post past the board's corners
            add(P, "AccentBumper", s.rcyl(0.036, 0.1, (sx * 0.43, y + face * 0.04, 0.34), seg=12, r=0.008, bevel_seg=1))
            add(P, "Body", s.rbox((0.05, 0.08, 0.03), (sx * 0.43, y + face * 0.0, 0.345), r=0.008, seg=1))
    # ---- the split side rails: moulded frames round a long window, on two arms each from the deck frame
    rail_top, rail_low = 0.96, 0.62
    for sx in (-1, 1):
        x = sx * 0.4725
        for y0, y1, head in ((0.24, 0.96, True), (-0.95, -0.21, False)):
            yc, ln = (y0 + y1) / 2, y1 - y0
            panel = s.rbox((0.035, ln, rail_top - rail_low), (x, yc, (rail_top + rail_low) / 2), r=0.016, seg=1)
            win_y = (y0 + 0.07, y1 - (0.24 if head else 0.07))
            panel = s.boolean(panel, s.rbox((0.1, win_y[1] - win_y[0], 0.13), (x, sum(win_y) / 2, rail_top - 0.115),
                                            r=0.035, seg=1), "DIFFERENCE")
            s.bevel_edges(panel, 0.003, seg=1, angle=50)
            add(P, "AccentRail", panel)
            for y in (y0 + 0.1, y1 - 0.1):                          # the arms down into the deck frame
                add(P, "Body", s.rbox((0.022, 0.045, 0.24), (x - sx * 0.01, y, 0.53), r=0.008, seg=1))
            xo = x + sx * 0.0175                                    # the rail's outer face
            if head:          # the control panel at the rail's foot end: a dark inset, a small display, keys
                add(P, "AccentPanel", s.rbox((0.008, 0.17, 0.2), (xo, y1 - 0.12, rail_top - 0.12), r=0.01, seg=1))
                add(P, "Eye", s.rbox((0.006, 0.08, 0.045), (xo + sx * 0.003, y1 - 0.12, rail_top - 0.07), r=0.003, seg=1))
                add(P, "AccentStripe", s.rbox((0.006, 0.13, 0.012), (xo + sx * 0.002, y1 - 0.12, rail_top - 0.2),
                                              r=0.003, seg=1))
            else:             # the blue line along the foot rail
                add(P, "AccentStripe", s.rbox((0.006, ln - 0.1, 0.016), (xo, yc, rail_low + 0.05), r=0.003, seg=1))
    # ---- the mattress: 15 cm of foam in a blue cover, bending with the backrest
    mat_top = deck_top + 0.15
    mattress = s.rbox((0.86, 1.98, 0.15), (0.0, -0.0, deck_top + 0.075), r=0.045, seg=3)
    cuts(mattress, "Y", [hinge_y + 0.01 + 0.03 * k for k in range(5)] + [-0.6, -0.2, 0.5])
    add(P, "AccentMattress", bend_y(mattress, hinge_y, deck_top, th))
    # ---- the fitted white sheet over its top and sides, the pillow, a folded blanket at the foot
    A, r_m = 0.43 - 0.045, 0.045
    sheet = drape(A, mat_top - r_m, r_m + 0.005, -0.99 + r_m, 0.97 - r_m, hang=0.06, hang_foot=0.06, thick=0.006,
                  puff=0.004, flat=(5, 16), bend=2, fall=1, flare=0.0, pleat=0.003, wrinkle=0.002, seed=0.7)
    add(P, "AccentSheet", bend_y(sheet, hinge_y, deck_top, th))
    pil = pillow((0.6, 0.4, 0.05), (0.0, hinge_y + 0.45, mat_top + 0.035), (0, 0, 0), puff=0.045, dent=0.015)
    add(P, "AccentSheet", bend_y(pil, hinge_y, deck_top, th, blend=0.001))
    add(P, "AccentBlanket", Soft((0.62, 0.3, 0.07), (0.02, -0.76, mat_top + 0.039), r=0.03,
                                 puff={"+z": 0.01, "-z": 0.0, "+y": 0.006, "-y": 0.006}, cuts=(3, 2, 1), seg=2,
                                 rot=(0, 0, 4 * DEG)).bm)
    # baked only: the control panel's keys, the foot board's chart clip screws
    extra = []
    for sx in (-1, 1):
        xo = sx * (0.4725 + 0.0175 + 0.004)
        extra += shapebake.rivets([(xo, 0.96 - 0.12 + dy, 0.96 - 0.13 + dz) for dy in (-0.05, 0.0, 0.05) for dz in (0.0, -0.035)],
                                  "X" if sx > 0 else "-X", r=0.009, h=0.0015)
    extra += shapebake.rivets([(x, -1.05 - 0.0275, 0.68) for x in (-0.13, 0.13)], "-Y", r=0.005, h=0.001)
    shapebake.detail("icu_bed", extra, waves=0.0008, wavy=("AccentSheet", "AccentBlanket"))
    return export("icu_bed", P, soft=("AccentSheet", "AccentMattress", "AccentBlanket"))


# --------------------------------------------------------------------------- the ceiling boom

def screen_unit(P, housing, c, w, h, depth, tilt=0.0, yaw=0.0, handle=True):
    """A medical monitor at centre c looking -Y (turned by yaw about z, tilted by tilt about x): a white housing with a
    rounded back hump, the dark bezel and the glass (Eye) a little proud of it, a grip along its top."""
    bms = [s.rbox((w, depth, h), (0, 0, 0), r=0.014, seg=2),
           s.rbox((w * 0.6, depth * 0.6, h * 0.6), (0, depth * 0.55, -h * 0.05), r=0.02, seg=2)]
    if handle:
        bms.append(s.rbox((w * 0.7, depth * 0.55, 0.022), (0, 0.004, h / 2 + 0.008), r=0.009, seg=1))
    bezel = s.rbox((w - 0.03, 0.006, h - 0.05), (0, -depth / 2 - 0.001, 0.01), r=0.004, seg=1)
    glass = s.rbox((w - 0.05, 0.004, h - 0.075), (0, -depth / 2 - 0.003, 0.015), r=0.002, seg=1)
    out = []
    for bm, name in [(b, housing) for b in bms] + [(bezel, "AccentBezel"), (glass, "Eye")]:
        s.place(bm, rot=(tilt, 0, 0))
        s.place(bm, rot=(0, 0, yaw))
        s.place(bm, c)
        add(P, name, bm)
        out.append(bm)
    return out


def model_icu_boom():
    """ICU ceiling pendant (a supply boom) hanging from the 2.75 m ceiling at the bed head: a round ceiling canopy and a
    short column, a horizontal arm 0.9 m long with a rounded knuckle at both ends (a brake ring on each), the drop — a
    white service head with gas outlets (coloured collars) and sockets down its sides, grip handles — and on its front
    a cross bar with two monitors side by side, turned in a little, under them a small shelf for a device.

    The origin is on the floor under the ceiling mount; the arm reaches forward (-Y) over the bed's side, the monitors
    look -Y (to the foot of the bed). No collider in game: nothing near the floor; the lowest point is the drop's foot.

    Loot: the shelf at z 1.665, x -0.17..0.17, y -1.08..-0.88 (if wanted; out of reach of nothing)."""
    P = parts("Body", "AccentJoint", "AccentMonitor", "AccentBezel", "Eye", "AccentOutlet", "AccentSocket",
              "TrimHandle", "AccentShelf", "AccentCable")
    top = CEILING
    # ---- the ceiling mount and the column
    add(P, "Body", s.lathe([(0.0, top - 0.05), (0.2, top - 0.05), (0.215, top - 0.035), (0.22, top - 0.012),
                            (0.215, top), (0.0, top)], seg=16))
    add(P, "AccentJoint", s.rcyl(0.11, 0.03, (0, 0, top - 0.064), seg=16, r=0.006, bevel_seg=1))
    add(P, "Body", s.rcyl(0.085, 0.3, (0, 0, top - 0.22), seg=16, r=0.01, bevel_seg=1))
    # ---- the knuckle under the column and the arm
    zk = top - 0.39
    add(P, "AccentJoint", s.rcyl(0.1, 0.05, (0, 0, zk + 0.035), seg=16, r=0.008, bevel_seg=1))
    add(P, "Body", s.rcyl(0.095, 0.12, (0, 0, zk - 0.04), seg=16, r=0.015, bevel_seg=1))
    arm_l = 0.9
    arm = s.rbox((0.15, arm_l, 0.11), (0, -arm_l / 2, zk - 0.04), r=0.035, seg=2)
    add(P, "Body", arm)
    add(P, "AccentJoint", s.rbox((0.12, arm_l - 0.25, 0.012), (0, -arm_l / 2, zk - 0.0995), r=0.005, seg=1))  # the light strip's cover
    # ---- the far knuckle and the drop (service head)
    yd = -arm_l
    add(P, "Body", s.rcyl(0.095, 0.12, (0, yd, zk - 0.04), seg=16, r=0.015, bevel_seg=1))
    add(P, "AccentJoint", s.rcyl(0.1, 0.04, (0, yd, zk - 0.115), seg=16, r=0.008, bevel_seg=1))
    z_top, z_bot = zk - 0.13, 1.575
    head = s.rbox((0.24, 0.2, z_top - z_bot), (0, yd, (z_top + z_bot) / 2), r=0.04, seg=2)
    s.groove(head, "Z", z_bot + 0.16, 0.008, 0.004)
    s.groove(head, "Z", z_top - 0.12, 0.008, 0.004)
    add(P, "Body", head)
    add(P, "AccentJoint", s.rbox((0.2, 0.16, 0.025), (0, yd, z_bot + 0.008), r=0.01, seg=1))    # the foot cap
    # gas outlets and sockets down both sides of the head
    colours = ("AccentOutlet", "AccentSocket", "AccentOutlet")
    for sx in (-1, 1):
        xs = sx * 0.12
        for k, z in enumerate((2.06, 1.97, 1.88)):
            add(P, colours[k], s.rcyl(0.026, 0.016, (xs + sx * 0.004, yd, z), axis="X", seg=10, r=0.004, bevel_seg=1))
            add(P, "TrimHandle", s.rcyl(0.011, 0.02, (xs + sx * 0.012, yd, z), axis="X", seg=8, r=0.003, bevel_seg=1))
        for z in (1.79, 1.71):
            add(P, "AccentSocket", s.rbox((0.012, 0.075, 0.06), (xs + sx * 0.002, yd, z), r=0.006, seg=1))
        # a grip handle up the back corner
        add(P, "TrimHandle", s.tube([(sx * 0.08, yd + 0.09, 1.66), (sx * 0.08, yd + 0.14, 1.68), (sx * 0.08, yd + 0.14, 1.9),
                                     (sx * 0.08, yd + 0.09, 1.92)], 0.011, res=1, smooth=False))
    # ---- the monitors on a cross bar on the head's front, turned in, the shelf under them
    zm = 1.97
    add(P, "AccentJoint", s.rbox((0.08, 0.08, 0.1), (0, yd - 0.12, zm), r=0.015, seg=2))
    add(P, "AccentJoint", s.rbox((0.62, 0.04, 0.045), (0, yd - 0.17, zm), r=0.012, seg=2))
    for sx in (-1, 1):
        add(P, "AccentJoint", s.rbox((0.06, 0.05, 0.08), (sx * 0.2, yd - 0.195, zm), r=0.012, seg=1))
        screen_unit(P, "AccentMonitor", (sx * 0.215, yd - 0.245, zm + 0.005), 0.4, 0.29, 0.05, tilt=-6 * DEG,
                    yaw=-sx * 10 * DEG)
    add(P, "AccentShelf", s.rbox((0.38, 0.22, 0.025), (0, yd - 0.2, 1.665), r=0.008, seg=2))
    add(P, "AccentShelf", s.rbox((0.38, 0.012, 0.03), (0, yd - 0.305, 1.685), r=0.004, seg=1))      # its front lip
    for sx in (-1, 1):
        add(P, "AccentJoint", bar((sx * 0.13, yd - 0.09, 1.69), (sx * 0.13, yd - 0.2, 1.665), 0.02, 0.02, r=0.004))
    # cables from the monitors' backs into the head
    for sx in (-1, 1):
        add(P, "AccentCable", s.tube([(sx * 0.2, yd - 0.215, zm - 0.1), (sx * 0.17, yd - 0.17, zm - 0.22),
                                      (sx * 0.1, yd - 0.11, zm - 0.2)], 0.005, res=1, segments_per=5))
    extra = []
    for sx in (-1, 1):                        # the screws of the head's side panels
        extra += shapebake.rivets([(sx * 0.1205, yd + dy, z) for dy in (-0.075, 0.075) for z in (1.6, 2.1)],
                                  "X" if sx > 0 else "-X", r=0.004, h=0.0008)
    shapebake.detail("icu_boom", extra, waves=0.0)
    return export("icu_boom", P)


# --------------------------------------------------------------------------- the ventilator

def model_ventilator():
    """ICU ventilator on its wheeled stand, 0.55 x 0.55, 1.55 tall. How it is made: a dark five-star base on castors, a
    steel post with a small compressor box clamped low on it; on top of the post the ventilator unit — a white moulded
    body with a grey front, the round expiratory and inspiratory ports at the front's foot, a knob; a carry handle across
    the top; an arm up from the back to the tilted touch screen (a white frame round a large glass, a grip on top); a
    hinged hose support arm out of the side; two corrugated hoses from the ports looping down and up over the support
    arm to a Y-piece, a humidifier chamber on the side.

    What reads at 3-5 m: the box on a pole on a star, the big tilted screen on top, the pale loops of the hoses."""
    P = parts("Body", "AccentFront", "AccentBase", "AccentCastor", "TrimPost", "AccentPort", "AccentKnob", "AccentBezel",
              "Eye", "AccentHose", "TrimHandle", "AccentHumidifier")
    star_base(P, "AccentBase", "AccentCastor", "AccentBase", 0.235, z_leg=0.11, wheel=0.03, hub_r=0.075, thick=1.4)
    add(P, "TrimPost", s.rcyl(0.024, 0.63, (0, 0.03, 0.17 + 0.315), seg=16, r=0.004, bevel_seg=1))
    # the compressor box low on the post
    add(P, "AccentBase", s.rbox((0.07, 0.06, 0.08), (0, 0.03, 0.42), r=0.01, seg=1))
    add(P, "Body", s.rbox((0.3, 0.2, 0.16), (0, 0.11, 0.42), r=0.025, seg=2))
    add(P, "AccentFront", s.rbox((0.24, 0.01, 0.1), (0, 0.007, 0.42), r=0.008, seg=1))
    # ---- the unit: a mount plate on the post, the white body, the grey front
    add(P, "AccentBase", s.rbox((0.16, 0.14, 0.04), (0, 0.03, 0.78), r=0.01, seg=1))
    zb, zt = 0.79, 1.13
    body = s.rbox((0.44, 0.34, zt - zb), (0, 0.04, (zb + zt) / 2), r=0.035, seg=3, taper=(0.97, 0.94))
    s.groove(body, "Y", 0.1, 0.008, 0.004)
    add(P, "Body", body)
    yf = 0.04 - 0.17
    front = s.rbox((0.38, 0.03, 0.27), (0, yf + 0.008, (zb + zt) / 2 + 0.01), r=0.012, seg=2)
    add(P, "AccentFront", front)
    yff = yf - 0.007
    for x in (-0.12, -0.04):                                     # the ports
        add(P, "AccentPort", s.rcyl(0.028, 0.03, (x, yff - 0.01, 0.86), axis="Y", seg=16, r=0.006, bevel_seg=1))
        add(P, "AccentHose", s.rcyl(0.017, 0.04, (x, yff - 0.035, 0.86), axis="Y", seg=12, r=0.004, bevel_seg=1))
    add(P, "AccentKnob", s.rcyl(0.03, 0.025, (0.12, yff - 0.01, 0.88), axis="Y", seg=16, r=0.006, bevel_seg=1))
    add(P, "Eye", s.rbox((0.16, 0.004, 0.035), (0.04, yff - 0.001, 1.05), r=0.002, seg=1))     # the status strip
    # the carry handle across the top, front
    add(P, "TrimHandle", s.tube([(-0.17, yf + 0.06, zt - 0.01), (-0.17, yf + 0.02, zt + 0.05), (0.17, yf + 0.02, zt + 0.05),
                                 (0.17, yf + 0.06, zt - 0.01)], 0.011, res=1, smooth=False))
    # ---- the screen on its arm up from the back
    add(P, "Body", s.rbox((0.08, 0.06, 0.2), (0, 0.15, zt + 0.09), r=0.015, seg=2))
    add(P, "AccentBase", s.rcyl(0.03, 0.08, (0, 0.13, zt + 0.19), axis="X", seg=14, r=0.006, bevel_seg=1))
    tilt = -18 * DEG
    sc = Vector((0, 0.07, 1.385))
    screen_unit(P, "Body", tuple(sc), 0.4, 0.3, 0.05, tilt=tilt)
    # ---- the humidifier clamped on the post's front under the unit, the hose support arm out of the +X side
    add(P, "AccentBase", s.rbox((0.06, 0.07, 0.05), (0, -0.015, 0.68), r=0.01, seg=1))
    add(P, "AccentHumidifier", s.lathe([(0.0, 0.6), (0.052, 0.6), (0.058, 0.615), (0.058, 0.7), (0.05, 0.72), (0.0, 0.72)],
                                       seg=16, loc=(0.0, -0.085, 0)))
    add(P, "AccentKnob", s.rcyl(0.04, 0.02, (0.0, -0.085, 0.73), seg=16, r=0.005, bevel_seg=1))
    add(P, "TrimPost", rod((0.19, 0.0, 1.0), (0.235, -0.09, 1.0), 0.01, seg=8),
        rod((0.235, -0.09, 1.0), (0.235, -0.2, 1.08), 0.009, seg=8))
    add(P, "AccentKnob", s.rcyl(0.018, 0.04, (0.235, -0.09, 1.0), seg=12, r=0.004, bevel_seg=1))
    add(P, "AccentKnob", s.rbox((0.05, 0.035, 0.04), (0.235, -0.205, 1.09), r=0.01, seg=1))     # the hose clip
    # ---- the hoses: the inspiratory one from its port down into the humidifier; from the humidifier and from the
    # expiratory port two loops hanging low and up over the clip to the Y-piece and the patient end
    r = 0.0135
    add(P, "AccentHose", hose([(-0.12, yff - 0.05, 0.86), (-0.15, -0.2, 0.8), (-0.09, -0.15, 0.74), (-0.025, -0.1, 0.735)], r))
    add(P, "AccentHose", hose([(0.035, -0.1, 0.735), (0.07, -0.17, 0.66), (0.08, -0.23, 0.5), (0.16, -0.24, 0.52),
                               (0.215, -0.22, 0.8), (0.22, -0.21, 1.075)], r))
    add(P, "AccentHose", hose([(-0.04, yff - 0.05, 0.86), (-0.03, -0.22, 0.77), (-0.02, -0.245, 0.45), (0.12, -0.25, 0.4),
                               (0.25, -0.235, 0.7), (0.25, -0.215, 1.075)], r))
    add(P, "AccentKnob", s.rbox((0.065, 0.035, 0.05), (0.235, -0.205, 1.13), r=0.01, seg=1))      # the Y-piece
    add(P, "AccentHose", hose([(0.235, -0.205, 1.15), (0.225, -0.21, 1.2), (0.18, -0.23, 1.22)], r * 0.8))
    extra = []
    extra += shapebake.rivets([(x, yff - 0.001, z) for x in (0.06, 0.1, 0.14) for z in (0.96, 0.99)], "-Y", r=0.008,
                              h=0.0012)
    extra.append(shapebake.plate((0.1, 0.04), (0.11, yff, 0.93), "-Y", r=0.004, proud=0.0006))
    for sx in (-1, 1):                        # the grilles on the body's sides
        for k in range(6):
            extra.append(shapebake.plate((0.008, 0.18), (sx * (0.21 - 0.004), 0.12 - 0.025 * k, 0.95), "X" if sx > 0 else "-X",
                                         r=0.003, proud=0.0008))
    shapebake.detail("ventilator", extra, waves=0.0)
    return export("ventilator", P)


# --------------------------------------------------------------------------- the infusion pole

def pump(P, z, kind, yb=-0.04):
    """An infusion pump module clamped to the rack (its back at yb), z its middle: a pale housing, a grey face, a small
    display (Eye) at its left, a blue keypad at its right; a syringe driver carries a syringe across its top instead."""
    w, d, h = 0.22, 0.15, 0.115
    yc = yb - d / 2
    add(P, "AccentPump", s.rbox((w, d, h), (0, yc, z), r=0.014, seg=2))
    yf = yb - d
    add(P, "AccentPumpFace", s.rbox((w - 0.024, 0.01, h - 0.026), (0, yf + 0.002, z), r=0.006, seg=1))
    add(P, "Eye", s.rbox((0.075, 0.004, 0.038), (-0.05, yf - 0.004, z + 0.012), r=0.002, seg=1))
    add(P, "AccentKeys", s.rbox((0.07, 0.006, 0.058), (0.055, yf - 0.003, z), r=0.004, seg=1))
    if kind == "syringe":
        add(P, "TrimSyringe", s.rcyl(0.014, 0.14, (-0.01, yc - 0.01, z + h / 2 + 0.012), axis="X", seg=12, r=0.003,
                                     bevel_seg=1))
        add(P, "AccentPumpFace", s.rbox((0.03, 0.03, 0.03), (0.075, yc - 0.01, z + h / 2 + 0.01), r=0.006, seg=1))


def model_infusion_pole():
    """ICU infusion pole 0.6 x 0.6, 2.1 tall. How it is made: a dark weighted hub on five chromed tapering legs with
    twin-wheel castors, a 25 mm chromed pole with a height collar, a crown of four hooks at the top with three bags
    (one big, two small) hanging; on the pole's front a dark vertical rack clamped by two clamps, five infusion pumps
    stacked on it (pale housings, grey faces, a small display and a blue keypad each; the top one a syringe driver);
    a line from each bag down into a pump, the pumps' lines gathered and hanging out of their bottoms; the rack's power
    cord down to a plug box on the hub.

    What reads at 3-5 m: the tall thin pole on its star, the bags against the light, the stack of pale boxes with the
    little screens at chest height."""
    P = parts("Body", "AccentHub", "AccentCastor", "AccentCollar", "AccentRack", "AccentPump", "AccentPumpFace",
              "AccentKeys", "Eye", "TrimSyringe", "AccentLine", "TrimBag", "AccentCable")
    star_base(P, "Body", "AccentCastor", "AccentHub", 0.255, z_leg=0.1, wheel=0.025, hub_r=0.07)
    add(P, "Body", s.rcyl(0.0125, 1.3, (0, 0, 0.15 + 0.65), seg=14, r=0.003, bevel_seg=1))
    add(P, "AccentCollar", s.lathe([(0.0, 1.43), (0.021, 1.43), (0.023, 1.44), (0.023, 1.48), (0.017, 1.49), (0.0, 1.49)],
                                   seg=16))
    add(P, "AccentCollar", s.rcyl(0.012, 0.03, (0.035, 0, 1.46), axis="X", seg=10, r=0.003, bevel_seg=1))
    add(P, "Body", s.rcyl(0.0095, 0.6, (0, 0, 1.48 + 0.3), seg=12, r=0.002, bevel_seg=1))
    zc = 2.06
    add(P, "AccentCollar", s.rcyl(0.02, 0.045, (0, 0, zc), seg=14, r=0.006, bevel_seg=1))
    hooks = []
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        c, sn = math.cos(a), math.sin(a)
        add(P, "Body", s.tube([(0.01 * c, 0.01 * sn, zc), (0.065 * c, 0.065 * sn, zc), (0.11 * c, 0.11 * sn, zc + 0.015),
                               (0.125 * c, 0.125 * sn, zc + 0.05)], 0.0055, res=1, segments_per=3))
        add(P, "Body", s.ball(0.0085, (0.125 * c, 0.125 * sn, zc + 0.053), seg=6))
        hooks.append(Vector((0.1 * c, 0.1 * sn, zc + 0.005)))
    # ---- the bags: one big, two small, on three hooks; their drip chambers
    ends = []
    for h, (w, ln) in zip((hooks[0], hooks[1], hooks[3]), ((0.07, 0.26), (0.055, 0.18), (0.05, 0.16))):
        bx, by, top = h.x, h.y, h.z - 0.015
        add(P, "TrimBag", s.rbox((0.026, 0.006, 0.045), (bx, by, top - 0.01), r=0.003, seg=1))
        z1 = top - 0.03
        add(P, "TrimBag", s.loft([(z1 - ln, w * 0.4, 0.008, 2.5, bx, by), (z1 - ln + 0.03, w * 0.95, 0.018, 3.0, bx, by),
                                  (z1 - 0.05, w, 0.02, 3.5, bx, by), (z1, w * 0.72, 0.009, 3.0, bx, by)], seg=10))
        add(P, "TrimBag", s.rcyl(0.01, 0.065, (bx, by, z1 - ln - 0.03), seg=10, r=0.003, bevel_seg=1))
        ends.append(Vector((bx, by, z1 - ln - 0.062)))
    # ---- the rack and its clamps, the pumps
    yb = -0.035
    add(P, "AccentRack", s.rbox((0.06, 0.025, 0.74), (0, -0.024, 1.2), r=0.008, seg=1))
    for z in (0.92, 1.48):
        add(P, "AccentRack", s.rbox((0.055, 0.05, 0.06), (0, 0.0, z), r=0.01, seg=1))
        add(P, "AccentRack", s.rcyl(0.012, 0.03, (0.0, 0.035, z), axis="Y", seg=10, r=0.003, bevel_seg=1))
    zs = [0.92 + 0.125 * k for k in range(5)]
    for k, z in enumerate(zs):
        pump(P, z + 0.01, "syringe" if k == 4 else "volumetric", yb=yb)
    # the lines: each bag's line into a pump's top; out of the pumps' bottoms, gathered and hanging
    for k, (e, z) in enumerate(zip(ends, (zs[3], zs[2], zs[1]))):
        x0 = 0.11 + 0.012 * k
        add(P, "AccentLine", s.tube([tuple(e), (e.x * 0.8 + 0.05, e.y - 0.06, e.z - 0.15), (x0 + 0.02, -0.1, z + 0.12),
                                     (x0, -0.1, z + 0.05)], 0.0028, res=0, segments_per=4))
    for k, z in enumerate(zs[1:4]):
        add(P, "AccentLine", s.tube([(-0.11, -0.1, z - 0.02), (-0.13, -0.12, z - 0.1), (-0.12, -0.16, 0.7 - 0.03 * k),
                                     (-0.04, -0.2, 0.55 - 0.04 * k)], 0.0028, res=0, segments_per=4))
    # the power cord from the rack's foot down to the plug box on the hub
    add(P, "AccentCable", s.tube([(0.0, -0.03, 0.83), (0.04, -0.05, 0.6), (0.05, -0.06, 0.32), (0.05, -0.06, 0.19)],
                                 0.004, res=1, segments_per=6))
    add(P, "AccentHub", s.rbox((0.07, 0.05, 0.05), (0.05, -0.06, 0.18), r=0.01, seg=1))
    extra = []
    for z in zs:                                     # the keys of each keypad
        extra += shapebake.rivets([(0.055 + dx, yb - 0.15 - 0.0065, z + 0.01 + dz) for dx in (-0.02, 0.0, 0.02)
                                   for dz in (-0.018, 0.0, 0.018)], "-Y", r=0.0065, h=0.001)
    shapebake.detail("infusion_pole", extra, waves=0.0)
    return export("infusion_pole", P)


# --------------------------------------------------------------------------- the patient recliner

def model_patient_recliner():
    """Patient recliner 0.8 x 0.95, 1.22 tall, facing -Y (the chair a patient sits up in beside an ICU bed). How it is
    made: two thick white moulded side shells — low at the front, a rounded top rising to the back — on four small
    castors, a blue cap on each shell's foot; dark padded armrests along the shells' tops, curling down at the front;
    between them a grey vinyl seat cushion over a dark frame, the folded leg rest as a padded front panel; a high
    padded back raked back, with a head cushion on its top, in a white back shell with a dark push handle at the top.

    What reads at 3-5 m: the white side shells against the grey padding, the dark armrests' line, the high back.

    Loot: the seat at z 0.57, x -0.18..0.18, y -0.32..0.02."""
    P = parts("Body", "AccentShell", "AccentArm", "AccentFrame", "AccentCastor", "AccentCap")
    # ---- the side shells: a profile (y, z) extruded across x, rounded
    prof = [(-0.36, 0.07), (0.34, 0.07), (0.36, 0.12), (0.35, 0.56), (0.3, 0.62), (0.05, 0.62), (-0.28, 0.6),
            (-0.36, 0.55), (-0.4, 0.47), (-0.4, 0.12)]
    for sx in (-1, 1):
        lo, hi = sorted((sx * 0.4, sx * 0.27))
        shell = prism(prof, "X", lo, hi, bevel=0.03, seg=2)
        add(P, "AccentShell", shell)
        add(P, "AccentCap", s.rcyl(0.035, 0.012, (sx * 0.4, -0.27, 0.17), axis="X", seg=12, r=0.004, bevel_seg=1))
        # the armrest: a padded bar along the shell's top, curling down at the front
        path = fillet([(sx * 0.335, 0.32, 0.64), (sx * 0.335, -0.3, 0.64), (sx * 0.335, -0.43, 0.5)], 0.08, n=4)
        add(P, "AccentArm", sweep([tuple(p) for p in path], (1, 0, 0), rrect(0.1, 0.055, 0.022, n=2)))
        for y in (-0.3, 0.27):
            castor_twin(P, "AccentCastor", "AccentCap", sx * 0.335, y, r=0.035, z_top=0.09, trail=(0.0, 0.0), seg=8)
    # ---- the seat: the dark frame between the shells, the cushion, the folded leg rest at the front
    add(P, "AccentFrame", s.rbox((0.56, 0.64, 0.3), (0, 0.0, 0.3), r=0.02, seg=1))
    add(P, "Body", Soft((0.56, 0.52, 0.13), (0, -0.1, 0.505), r=0.04, puff={"+z": 0.018, "-y": 0.01}, sag=None,
                        cuts=(3, 3, 1), seg=2).bm)
    add(P, "Body", Soft((0.55, 0.09, 0.34), (0, -0.35, 0.29), r=0.035, puff={"-y": 0.015}, cuts=(3, 1, 2), seg=2,
                        rot=(6 * DEG, 0, 0)).bm)
    # ---- the back: a back shell, the padded back raked back about the seat's rear, the head cushion
    rake = -12 * DEG
    pivot = Vector((0, 0.14, 0.5))

    def raked(bm):
        s.place(bm, (-pivot.x, -pivot.y, -pivot.z))
        s.place(bm, rot=(rake, 0, 0))
        return s.place(bm, tuple(pivot))

    add(P, "AccentShell", raked(s.rbox((0.6, 0.07, 0.66), (0, 0.26, 0.85), r=0.03, seg=2)))
    add(P, "Body", raked(Soft((0.54, 0.14, 0.6), (0, 0.17, 0.84), r=0.045, puff={"-y": 0.025, "+z": 0.01},
                              cuts=(3, 1, 3), seg=2).bm))
    add(P, "Body", raked(Soft((0.5, 0.12, 0.2), (0, 0.16, 1.18), r=0.05, puff={"-y": 0.02, "+z": 0.012},
                              cuts=(3, 1, 2), seg=2).bm))
    add(P, "AccentArm", raked(s.tube([(-0.2, 0.28, 1.12), (-0.2, 0.33, 1.15), (0.2, 0.33, 1.15), (0.2, 0.28, 1.12)],
                                     0.014, res=1, smooth=False)))
    recentre(P)
    shapebake.detail("patient_recliner", [], waves=0.0)
    return export("patient_recliner", P, soft=("Body",))


MODELS = {
    "icu_bed": model_icu_bed,
    "icu_boom": model_icu_boom,
    "ventilator": model_ventilator,
    "infusion_pole": model_infusion_pole,
    "patient_recliner": model_patient_recliner,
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
