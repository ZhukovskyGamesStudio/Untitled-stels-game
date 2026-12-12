"""The eye clinic's examination room pieces modelled as the things they are made of (skill designed-model): the ophthalmic
refraction unit (eye_exam_unit) and the motorised instrument table with an auto-refractor (eye_instrument_table).
Brief: Logs/designed/eye/brief.md.

How a refraction unit is made: a patient chair and an instrument stand on one floor plate. The chair is an upholstered
seat, a slightly reclined back and a separate headrest cushion on a slide (deep navy vinyl), padded armrests on bent
white supports, a fold-down footrest plate with a rubber tread, all on a pale moulded shell over a chromed hydraulic
column in a domed pump base. Beside it the stand: a pale grey column ~1.6 m on a plinth housing, its covers split by
seams; near the top a swing arm (two links and black joint hubs) reaching over the patient's head with a short hanger
down to the phoropter — a satin-black "mask" of two round lens-wheel housings either side of a bridge, grey dial rings
on the operator's face, two small eye windows on the patient's face, a levelling bar on top and the near-point rod
sticking forward; lower, a second arm carrying a small white table with the slit lamp (a dark base with a joystick, the
binocular microscope with its eyepieces toward the operator, the illumination tower with its lamp housing, the chin rest
frame of two steel bars with a chin cup and forehead strap on the patient's side) swung out to the side; a small
reading lamp on a goose-neck on the column top and a tilted control panel with a screen on the column's front.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_eye_exam.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=eye_exam_unit,eye_instrument_table bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material: pale moulded
plastic), Accent…/Trim… (another real material: navy vinyl, steel, satin-black instrument housings, glass, rubber, the
white table top). Nothing in these models opens.
"""
import math
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_theatre import beam  # noqa: E402
from hospital_ward import export  # noqa: E402
from office_seating import fillet, rrect, slab, sweep  # noqa: E402
from rooms2_work import rod  # noqa: E402

DEG = math.pi / 180


def turned(bms, rot, loc):
    """Rotate shapes built about the origin (Euler XYZ) and move them to loc."""
    for b in bms:
        s.place(b, rot=rot)
        s.place(b, loc)
    return bms


def crowned(dip=0.0, crown=0.0, half=(0.25, 0.25)):
    """A cushion's shape for slab(): the top crowned in the middle, minus a soft dip where the body sits."""
    def shape(v):
        if v.z > 0:
            fx = max(0.0, 1 - (v.x / half[0]) ** 2)
            fy = max(0.0, 1 - (v.y / half[1]) ** 2)
            v.z += crown * fx * fy - dip * fx ** 2 * fy ** 2
        return v
    return shape


# --------------------------------------------------------------------------- the refraction unit

def phoropter(P, c, extra):
    """The phoropter centred at c, its patient face at +Y: two round lens-wheel housings (satin black) either side of a
    bridge, grey dial rings and knobs on the operator's face (-Y), two small eye windows with grey rims on the patient's
    face, a steel levelling bar on top with the hanger's socket, a rubber forehead rest, and the near-point rod forward
    with its reading card. Returns the top of its socket."""
    cx, cy, cz = c
    for sx in (-1, 1):
        x = cx + sx * 0.08
        add(P, "AccentInstrument", s.rcyl(0.096, 0.074, (x, cy, cz), axis="Y", seg=20, r=0.012, bevel_seg=1))
        add(P, "AccentDial", rod((x, cy - 0.034, cz), (x, cy - 0.046, cz), 0.084, seg=20),
            rod((x, cy - 0.039, cz), (x, cy - 0.061, cz), 0.03, seg=10),
            rod((cx + sx * 0.162, cy, cz + 0.02), (cx + sx * 0.192, cy, cz + 0.02), 0.019, seg=8))
        # the eye windows on both faces, nearer the middle (a 64 mm pupil distance)
        ex = cx + sx * 0.032
        add(P, "AccentDial", rod((ex, cy + 0.033, cz - 0.01), (ex, cy + 0.047, cz - 0.01), 0.03, seg=12))
        add(P, "AccentLens", rod((ex, cy + 0.043, cz - 0.01), (ex, cy + 0.051, cz - 0.01), 0.02, seg=12),
            rod((ex, cy - 0.045, cz - 0.01), (ex, cy - 0.053, cz - 0.01), 0.016, seg=10))
        # baked: the knurl dots round each dial ring
        extra += shapebake.rivets([(x + 0.074 * math.cos(a * DEG), cy - 0.0461, cz + 0.074 * math.sin(a * DEG))
                                   for a in range(0, 360, 30)], "-Y", r=0.004, h=0.0008)
    add(P, "AccentInstrument", s.rbox((0.1, 0.064, 0.15), (cx, cy, cz + 0.015), r=0.02, seg=1))
    add(P, "AccentSteel", s.rbox((0.27, 0.04, 0.024), (cx, cy, cz + 0.098), r=0.008, seg=1))
    add(P, "AccentRubber", s.rbox((0.1, 0.03, 0.028), (cx, cy + 0.045, cz + 0.07), r=0.012, seg=1))
    # the near-point rod forward over the top bar, a small white card on it
    add(P, "AccentSteel", rod((cx, cy + 0.01, cz + 0.105), (cx, cy - 0.36, cz + 0.105), 0.0045, seg=8))
    add(P, "Body", s.rbox((0.1, 0.006, 0.075), (cx, cy - 0.34, cz + 0.1), r=0.003, seg=1))
    sock = Vector((cx, cy, cz + 0.13))
    add(P, "AccentJoint", rod((cx, cy, cz + 0.098), (cx, cy, cz + 0.138), 0.02, seg=10))
    return sock


def slit_lamp(P, o):
    """A slit lamp standing on a table top whose surface is at o (z): its patient side at +Y. A dark base with a
    joystick, the microscope stand and body (a grey magnification drum, the objective toward the patient), two
    eyepieces rising toward the operator (-Y) with rubber cups, the illumination tower beside it with its lamp housing
    on top and the mirror head low, the chin rest frame of two steel bars with a chin cup and a forehead strap."""
    ox, oy, oz = o
    add(P, "AccentInstrument", s.rbox((0.3, 0.26, 0.05), (ox, oy - 0.02, oz + 0.022), r=0.012, seg=1))
    add(P, "AccentInstrument", rod((ox + 0.08, oy - 0.12, oz + 0.04), (ox + 0.08, oy - 0.12, oz + 0.13), 0.008, seg=8))
    add(P, "AccentRubber", s.ball(0.016, (ox + 0.08, oy - 0.12, oz + 0.14), seg=8))
    add(P, "AccentInstrument", s.rbox((0.08, 0.1, 0.13), (ox, oy - 0.01, oz + 0.11), r=0.015, seg=1))
    add(P, "AccentInstrument", s.rbox((0.1, 0.17, 0.075), (ox, oy - 0.02, oz + 0.215), r=0.026, seg=1))
    add(P, "AccentDial", rod((ox - 0.0625, oy - 0.01, oz + 0.215), (ox + 0.0625, oy - 0.01, oz + 0.215), 0.037, seg=12),
        rod((ox, oy + 0.055, oz + 0.215), (ox, oy + 0.095, oz + 0.215), 0.03, seg=12))
    add(P, "AccentLens", rod((ox, oy + 0.09, oz + 0.215), (ox, oy + 0.099, oz + 0.215), 0.022, seg=12))
    for sx in (-1, 1):
        e0 = Vector((ox + sx * 0.032, oy - 0.08, oz + 0.232))
        e1 = Vector((ox + sx * 0.035, oy - 0.155, oz + 0.275))
        add(P, "AccentInstrument", rod(tuple(e0), tuple(e1), 0.0145, seg=10))
        d = (e1 - e0).normalized()
        add(P, "AccentRubber", rod(tuple(e1 - d * 0.005), tuple(e1 + d * 0.022), 0.018, seg=10))
    # the illumination tower: an upright arm off the stand, the lamp housing on top, the mirror head low
    tx = ox - 0.075
    add(P, "AccentInstrument", s.rbox((0.04, 0.05, 0.33), (tx, oy + 0.015, oz + 0.25), r=0.012, seg=1),
        s.rbox((0.06, 0.04, 0.03), (tx + 0.025, oy + 0.0, oz + 0.105), r=0.008, seg=1),
        s.rcyl(0.036, 0.1, (tx, oy + 0.015, oz + 0.45), seg=12, r=0.01, bevel_seg=1))
    add(P, "AccentDial", rod((tx, oy + 0.015, oz + 0.494), (tx, oy + 0.015, oz + 0.514), 0.04, seg=12),
        s.rbox((0.045, 0.055, 0.04), (tx, oy + 0.045, oz + 0.16), r=0.008, seg=1, rot=(45 * DEG, 0, 0)))
    # the chin rest frame on the patient's side: two bars, a top rail with the forehead strap, the chin cup
    by = oy + 0.155
    for sx in (-1, 1):
        add(P, "AccentSteel", rod((ox + sx * 0.12, by, oz - 0.012), (ox + sx * 0.12, by, oz + 0.37), 0.008, seg=8))
    add(P, "AccentSteel", rod((ox - 0.128, by, oz + 0.362), (ox + 0.128, by, oz + 0.362), 0.008, seg=8),
        rod((ox - 0.128, by, oz + 0.105), (ox + 0.128, by, oz + 0.105), 0.007, seg=8))
    add(P, "AccentRubber", s.rbox((0.2, 0.02, 0.03), (ox, by - 0.004, oz + 0.335), r=0.008, seg=1),
        s.rbox((0.085, 0.055, 0.024), (ox, by - 0.008, oz + 0.12), r=0.011, seg=1))


def model_eye_exam_unit():
    """Ophthalmic refraction unit about 1.5 x 1.25, the lamp to ~1.8 m: the patient chair facing -Y, the instrument
    stand at its +X side, one floor plate under both.

    The real thing: the chair — a navy vinyl seat cushion (0.52 x 0.48, top at 0.58) with a welt seam on a pale moulded
    shell, a back reclined 12 degrees (a contoured loft, lumbar forward) with a pale shell behind, a headrest cushion on a
    steel slide (its middle at ~1.24), armrests at 0.72 (navy pads on bent pale supports), a footrest plate folding down
    from the seat's front to a rubber tread at 0.19; under the seat a carriage on a chromed lift column in a domed pump
    base. The stand — a plinth housing on the floor plate, a pale column 0.14 x 0.18 to ~1.65 with cover seams and a cap;
    at 1.5 the phoropter arm (two pale links, black hubs) over the patient's head to the phoropter in front of the
    face (eye windows at ~1.19); at 0.74 the slit-lamp arm to a white table 0.66 x 0.4 (top at 0.80) out at the front
    side; a tilted control panel with a screen on the column's front at ~1.05; a goose-neck reading lamp on the cap.

    What reads at 5 m: the navy chair with the black phoropter mask hanging in front of the headrest from its arm, the
    tall pale column beside it, the slit lamp's dark block on its little white table.

    Loot: the slit-lamp table's free end (top at 0.80), a clear 0.3 x 0.3 patch at its outer (+X) end."""
    P = parts("Body", "AccentUpholstery", "AccentBase", "AccentSteel", "AccentJoint", "AccentInstrument", "AccentDial",
              "AccentLens", "AccentScreen", "AccentRubber", "TrimTop")
    extra = []
    cx = -0.38                                             # the chair's middle line
    # ---- the floor plate under the chair's base and the stand's plinth
    add(P, "AccentBase", s.rbox((1.32, 0.72, 0.022), (0.0, 0.13, 0.011), r=0.008, seg=1, taper=(0.985, 0.97)))
    # ---- the chair: domed pump base, chromed lift column, carriage, shell
    add(P, "Body", s.lathe([(0.0, 0.015), (0.24, 0.015), (0.25, 0.035), (0.225, 0.09), (0.15, 0.13), (0.07, 0.145),
                            (0.0, 0.147)], seg=20, loc=(cx, 0.05, 0)))
    add(P, "AccentRubber", s.lathe([(0.0, 0.135), (0.075, 0.135), (0.075, 0.17), (0.0, 0.17)], seg=16, loc=(cx, 0.05, 0)))
    add(P, "AccentSteel", s.rcyl(0.058, 0.26, (cx, 0.05, 0.29), seg=16, r=0.004, bevel_seg=1))
    add(P, "Body", s.rbox((0.38, 0.4, 0.08), (cx, 0.02, 0.43), r=0.025, seg=1, taper=(1.06, 1.04)))
    add(P, "Body", s.rbox((0.54, 0.5, 0.045), (cx, 0.0, 0.48), r=0.016, seg=1))
    seat = slab((0.52, 0.48, 0.095), (2, 2, 0), crowned(dip=0.012, crown=0.008, half=(0.26, 0.24)), r=0.035, seg=1,
                seam=("Z", 0.006, 0.003))
    add(P, "AccentUpholstery", s.place(seat, (cx, -0.01, 0.53)))
    # ---- the back: reclined 12 degrees about its foot, a contoured cushion and its shell; the headrest on a slide
    recline = (-12 * DEG, 0, 0)
    pivot = (cx, 0.23, 0.55)
    back = s.loft([(0.0, 0.235, 0.045, 3.4), (0.14, 0.25, 0.052, 3.4, 0, -0.012), (0.34, 0.248, 0.048, 3.4, 0, -0.004),
                   (0.5, 0.235, 0.044, 3.4), (0.56, 0.21, 0.035, 3.2)], seg=16, round_caps=0.03)
    s.groove(back, "Z", 0.25, 0.006, 0.003)
    shell = s.rbox((0.46, 0.03, 0.54), (0, 0.05, 0.285), r=0.012, seg=1)
    slide = s.rbox((0.07, 0.022, 0.24), (0, 0.072, 0.6), r=0.006, seg=1)
    head = slab((0.3, 0.085, 0.17), (0, 0, 1), lambda v: v, r=0.034, seg=1)
    for v in head.verts:                                   # a soft hollow where the head lies
        if v.co.y < 0:
            v.co.y += 0.012 * max(0.0, 1 - (v.co.x / 0.13) ** 2) * max(0.0, 1 - (v.co.z / 0.07) ** 2)
    s.place(head, (0, 0.03, 0.69))
    headback = s.rbox((0.24, 0.02, 0.13), (0, 0.078, 0.69), r=0.007, seg=1)
    add(P, "AccentUpholstery", *turned([back, head], recline, pivot))
    add(P, "Body", *turned([shell, headback], recline, pivot))
    add(P, "AccentSteel", *turned([slide], recline, pivot))
    # ---- the armrests: bent pale supports from the shell's sides, navy pads
    for sx in (-1, 1):
        sup = fillet([Vector((cx + sx * 0.24, -0.04, 0.47)), Vector((cx + sx * 0.31, -0.04, 0.47)),
                      Vector((cx + sx * 0.31, -0.04, 0.69))], 0.06, n=3)
        add(P, "Body", sweep(sup, (0, 1, 0), rrect(0.06, 0.034, 0.011, n=1)))
        add(P, "Body", s.rbox((0.055, 0.28, 0.018), (cx + sx * 0.31, -0.06, 0.69), r=0.006, seg=1))
        add(P, "AccentUpholstery", s.rbox((0.075, 0.36, 0.048), (cx + sx * 0.31, -0.06, 0.72), r=0.02, seg=1))
    # ---- the footrest: a pale plate folding down from the seat's front, a rubber tread on its foot
    foot = fillet([Vector((cx, -0.12, 0.44)), Vector((cx, -0.3, 0.42)), Vector((cx, -0.48, 0.17)),
                   Vector((cx, -0.64, 0.17))], 0.08, n=2)
    add(P, "Body", sweep(foot, (1, 0, 0), rrect(0.36, 0.034, 0.012, n=1)))
    add(P, "AccentRubber", s.rbox((0.32, 0.13, 0.012), (cx, -0.565, 0.19), r=0.004, seg=1))

    # ---- the stand: plinth housing, column with cover seams, cap
    px, py = 0.42, 0.28
    add(P, "Body", s.rbox((0.34, 0.34, 0.16), (px, py, 0.09), r=0.03, seg=1, taper=(0.9, 0.9)))
    col = s.rbox((0.14, 0.18, 1.5), (px, py, 0.9), r=0.035, seg=2, vertical_only=True)
    s.groove(col, "Z", 0.62, 0.006, 0.003)
    s.groove(col, "Z", 1.22, 0.006, 0.003)
    add(P, "Body", col)
    add(P, "Body", s.rbox((0.18, 0.22, 0.05), (px, py, 1.655), r=0.018, seg=1))
    extra += shapebake.rivets([(px + dx, py - 0.09, z) for dx in (-0.045, 0.045) for z in (0.3, 0.58, 0.66, 1.18, 1.26)],
                              "-Y", r=0.005, h=0.0008)
    # the control panel on the column's front, tilted up
    panel = [s.rbox((0.2, 0.06, 0.13), (0, 0, 0), r=0.015, seg=1)]
    screen = [s.rbox((0.13, 0.006, 0.07), (0, -0.031, 0.012), r=0.003, seg=1)]
    keys = [s.rbox((0.15, 0.005, 0.012), (0, -0.0305, -0.042), r=0.002, seg=1)]
    pz, pyc = 1.05, py - 0.09 - 0.022
    add(P, "AccentJoint", *turned(panel, (-20 * DEG, 0, 0), (px, pyc, pz)))
    add(P, "AccentScreen", *turned(screen, (-20 * DEG, 0, 0), (px, pyc, pz)))
    add(P, "AccentDial", *turned(keys, (-20 * DEG, 0, 0), (px, pyc, pz)))
    # ---- the phoropter arm at 1.5: a hub on the column, two links with an elbow, the hanger down to the phoropter
    ph = Vector((cx, 0.09, 1.19))
    az = 1.5
    hub0 = Vector((px - 0.1, py - 0.02, az))
    elbow = Vector((-0.02, 0.2, az))
    end = Vector((cx, ph.y, az))
    add(P, "AccentJoint", s.rcyl(0.042, 0.09, tuple(hub0), seg=10, r=0.008, bevel_seg=1),
        s.rcyl(0.038, 0.08, tuple(elbow), seg=10, r=0.008, bevel_seg=1),
        s.rcyl(0.034, 0.075, tuple(end), seg=10, r=0.008, bevel_seg=1))
    add(P, "Body", beam(hub0 + Vector((0.07, 0.0, 0)), elbow, 0.06, 0.05, r=0.014, seg=1, seams=(0.1,)),
        beam(elbow, end, 0.055, 0.045, r=0.013, seg=1))
    sock = phoropter(P, tuple(ph), extra)
    add(P, "AccentSteel", rod((end.x, end.y, az - 0.03), (sock.x, sock.y, sock.z - 0.01), 0.013, seg=10))
    # ---- the slit-lamp arm at 0.74 and its table out at the front side
    tc = Vector((0.44, -0.4, 0.80))                         # the table top's middle, its surface
    hub1 = Vector((px, py - 0.08, 0.74))
    add(P, "AccentJoint", s.rcyl(0.04, 0.08, tuple(hub1), seg=10, r=0.008, bevel_seg=1))
    add(P, "Body", beam(hub1, Vector((tc.x - 0.06, tc.y + 0.05, 0.74)), 0.06, 0.045, r=0.013, seg=1))
    add(P, "AccentJoint", s.rcyl(0.034, 0.06, (tc.x - 0.06, tc.y + 0.05, 0.75), seg=12, r=0.006, bevel_seg=1))
    add(P, "Body", s.rbox((0.5, 0.28, 0.035), (tc.x, tc.y, 0.77), r=0.01, seg=1))
    add(P, "TrimTop", s.rbox((0.66, 0.4, 0.03), (tc.x, tc.y, tc.z - 0.015), r=0.01, seg=2))
    slit_lamp(P, (tc.x - 0.12, tc.y - 0.02, tc.z))
    # ---- the reading lamp: a goose-neck from the cap curving over toward the chair, a small shade at its end
    neck = [(px, py, 1.66), (px, py, 1.73), (px - 0.03, py - 0.04, 1.78), (px - 0.12, py - 0.1, 1.79),
            (px - 0.2, py - 0.14, 1.765)]
    add(P, "AccentRubber", s.tube(neck, 0.009, res=1, segments_per=3))
    shade = [s.rcyl(0.026, 0.07, (0, 0, 0), seg=12, r=0.004, bevel_seg=1, radius2=0.04)]
    add(P, "AccentInstrument", *turned(shade, (0, 0, 0), (px - 0.215, py - 0.15, 1.73)))

    centre_footprint(P, extra)
    shapebake.detail("eye_exam_unit", extra, waves=0.0, wavy=())
    return export("eye_exam_unit", P, soft=("AccentUpholstery",))


# --------------------------------------------------------------------------- the instrument table

def model_eye_instrument_table():
    """Motorised ophthalmic instrument table 1.0 x 0.5 (top at 0.75), an auto-refractor on it, a patient stool tucked
    under its front; the operator stands or sits at +Y, the patient at -Y.

    The real thing: a pale grey steel foot plate, one telescoping column (two stages, the motor inside) under the top's
    back half, a frame under a white laminate top with a softened edge, a small up/down hand switch under the top's
    edge; on the top at one end the auto-refractor/keratometer — a pale grey sliding base 0.3 x 0.46, a dark neck, the
    measuring head (rounded, 0.26 x 0.36 x 0.33) with a black face panel and the measuring window toward the patient, the
    chin rest frame (two steel bars, a rubber chin cup and forehead rest), a tilted screen and the joystick at the
    operator's side; a round pedestal stool (navy cushion, chromed gas lift, a domed steel base) in front of it.

    What reads at 5 m: the white slab of the table on its single column, the pale box of the device with its chin rest
    at one end, the navy stool disc tucked in front.

    Loot: the free end of the top (+X in Blender), top at 0.75, a clear 0.3 x 0.3 patch."""
    P = parts("Body", "TrimTop", "AccentBase", "AccentDevice", "AccentInstrument", "AccentJoint", "AccentLens",
              "AccentScreen", "AccentSteel", "AccentRubber", "AccentUpholstery")
    extra = []
    # ---- the table: foot plate, two-stage column, frame, top, hand switch
    add(P, "AccentBase", s.rbox((0.6, 0.4, 0.035), (0.0, 0.1, 0.0175), r=0.012, seg=2, taper=(0.97, 0.95)))
    low = s.rbox((0.18, 0.14, 0.37), (0.0, 0.1, 0.215), r=0.02, seg=2, vertical_only=True)
    up = s.rbox((0.15, 0.11, 0.37), (0.0, 0.1, 0.54), r=0.018, seg=2, vertical_only=True)
    add(P, "Body", low, up)
    add(P, "Body", s.rbox((0.56, 0.3, 0.03), (0.0, 0.04, 0.722), r=0.008, seg=1))
    add(P, "TrimTop", s.rbox((1.0, 0.5, 0.03), (0.0, 0.0, 0.735), r=0.012, seg=2))
    add(P, "AccentJoint", s.rbox((0.07, 0.035, 0.025), (0.34, 0.21, 0.708), r=0.008, seg=1))
    extra += shapebake.rivets([(0.33 + 0.02 * k, 0.21, 0.6953) for k in range(2)], "-Z", r=0.006, h=0.0008)
    # ---- the auto-refractor at the -X end
    dx = -0.24
    add(P, "AccentDevice", s.rbox((0.3, 0.46, 0.062), (dx, 0.0, 0.779), r=0.014, seg=2))
    add(P, "AccentJoint", s.rbox((0.16, 0.2, 0.06), (dx, 0.03, 0.83), r=0.012, seg=1))
    headb = s.rbox((0.26, 0.36, 0.33), (dx, 0.03, 1.02), r=0.04, seg=3)
    s.groove(headb, "Y", 0.1, 0.006, 0.003)
    add(P, "AccentDevice", headb)
    add(P, "AccentInstrument", s.rbox((0.17, 0.012, 0.13), (dx, -0.148, 1.05), r=0.01, seg=1))
    add(P, "AccentLens", s.rcyl(0.026, 0.012, (dx, -0.155, 1.06), axis="Y", seg=16, r=0.002, bevel_seg=1))
    extra.append(shapebake.plate((0.08, 0.05), (dx + 0.06, -0.15, 0.9), "-Y", r=0.004, proud=0.0005))
    # the chin rest frame on the patient's side
    by = -0.212
    for sx in (-1, 1):
        add(P, "AccentSteel", rod((dx + sx * 0.11, by, 0.79), (dx + sx * 0.11, by, 1.205), 0.008, seg=8))
    add(P, "AccentSteel", rod((dx - 0.118, by, 1.197), (dx + 0.118, by, 1.197), 0.008, seg=8),
        rod((dx - 0.118, by, 0.92), (dx + 0.118, by, 0.92), 0.007, seg=8))
    add(P, "AccentRubber", s.rbox((0.15, 0.024, 0.03), (dx, by + 0.004, 1.155), r=0.01, seg=1),
        s.rbox((0.085, 0.055, 0.024), (dx, by + 0.004, 0.935), r=0.011, seg=2))
    # the operator's side: a tilted screen, the joystick on the base
    housing = [s.rbox((0.19, 0.03, 0.13), (0, 0, 0), r=0.01, seg=2)]
    screen = [s.rbox((0.15, 0.006, 0.095), (0, 0.016, 0.0), r=0.003, seg=1)]
    add(P, "AccentInstrument", *turned(housing, (15 * DEG, 0, 0), (dx, 0.222, 1.08)))
    add(P, "AccentScreen", *turned(screen, (15 * DEG, 0, 0), (dx, 0.222, 1.08)))
    add(P, "AccentInstrument", rod((dx + 0.09, 0.175, 0.8), (dx + 0.09, 0.175, 0.875), 0.008, seg=8))
    add(P, "AccentRubber", s.ball(0.016, (dx + 0.09, 0.175, 0.886), seg=10))
    extra += shapebake.rivets([(dx + 0.06 + 0.025 * k, 0.21 + 0.0003, 0.94) for k in range(3)], "Y", r=0.006, h=0.0008)
    # ---- the patient stool tucked under the front
    sx_, sy_ = dx, -0.31
    add(P, "AccentBase", s.lathe([(0.0, 0.0), (0.18, 0.0), (0.182, 0.012), (0.15, 0.035), (0.05, 0.055), (0.0, 0.057)],
                                 seg=28, loc=(sx_, sy_, 0)))
    add(P, "AccentRubber", s.lathe([(0.0, 0.05), (0.03, 0.05), (0.03, 0.22), (0.026, 0.225), (0.0, 0.225)], seg=14,
                                   loc=(sx_, sy_, 0)))
    add(P, "AccentSteel", s.rcyl(0.017, 0.22, (sx_, sy_, 0.32), seg=14, r=0.002, bevel_seg=1))
    add(P, "Body", s.lathe([(0.0, 0.42), (0.16, 0.42), (0.165, 0.432), (0.15, 0.44), (0.0, 0.44)], seg=28,
                           loc=(sx_, sy_, 0)))
    stool = s.loft([(0.0, 0.165, 0.165, 2.0), (0.006, 0.172, 0.172, 2.0), (0.05, 0.174, 0.174, 2.0),
                    (0.062, 0.155, 0.155, 2.0), (0.068, 0.08, 0.08, 2.0), (0.07, 0.0, 0.0)], seg=28, loc=(sx_, sy_, 0.435))
    s.groove(stool, "Z", 0.435 + 0.044, 0.005, 0.0025)
    add(P, "AccentUpholstery", stool)

    centre_footprint(P, extra)
    shapebake.detail("eye_instrument_table", extra, waves=0.0, wavy=())
    return export("eye_instrument_table", P, soft=("AccentUpholstery",))


MODELS = {
    "eye_exam_unit": model_eye_exam_unit,
    "eye_instrument_table": model_eye_instrument_table,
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
