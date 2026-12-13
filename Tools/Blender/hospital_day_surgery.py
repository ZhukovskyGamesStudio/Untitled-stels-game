"""The dental and eye clinics' day-surgery pieces modelled as the things they are made of (skill designed-model): the
floor-standing ophthalmic surgical microscope (ophthalmic_microscope), the cataract phacoemulsification machine
(phaco_machine) and the day-surgery recovery recliner (recovery_recliner). Brief: Logs/designed/specialty/brief.md.

How an ophthalmic surgical microscope is made: a heavy, low base on four locking castors (a dark plinth under a white
moulded cover) carrying a white column ~1.6 m with the control unit and its small screen at chest height and a push
handle at its back; on the column top a brake housing and the carrier arm — two box-section links with grey joint hubs,
the second a spring-balanced arm sloping a little up — reaching out ~1.1 m; from its end knuckle a short stem drops to
the XY coupling, under it a tilt joint and the optics carrier: a white body with the round objective looking down, the
satin-black binocular tube with its two eyepieces and rubber eye cups angled up toward the surgeon, a small assistant's
tube on the other side, two grey hand grips either side and the light-guide cable looping back up into the arm. A foot
pedal on the floor in front of the base. Everything solid under the arm is the base.

How a phaco machine is made: a white tower on a pale grey castored plinth, its covers split by seams; on its front the
fluidics panel — a satin-black recess with the grey cassette pushed into its slot and the irrigation/aspiration
connectors; on top a swivel neck with the touchscreen tilted back toward the surgeon; at the back a steel push handle and
the IV pole rising to ~1.9 m with a hanger bar, the BSS bottle hanging upside down with its drip chamber and the line
down into the cassette. Beside it on the floor the wide foot pedal with its treadle, two side switches and a carry hoop.

How a day-surgery recovery recliner is made: three thick teal-green vinyl pads — the raised leg rest, the seat and a
half-reclined back with a pillow at the top — each on a white moulded shell; padded armrests on white side panels; a
white seat carriage on a lift column cover over a low white base with four big castors; a steel push handle behind the
back; a swing-away tray parked over the right-hand armrest on a steel post.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_day_surgery.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=ophthalmic_microscope,phaco_machine,recovery_recliner bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material: off-white
moulded plastic), Accent… (another real material: vinyl, steel, satin-black optics, glass, rubber). Nothing opens.
"""
import math
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_dental_chair import frame, pad  # noqa: E402
from hospital_icu_carts import add, castor, centre_footprint, parts  # noqa: E402
from hospital_theatre import beam  # noqa: E402
from hospital_ward import bent, export  # noqa: E402
from rooms2_work import rod  # noqa: E402

DEG = math.pi / 180


def turned(bms, rot, loc):
    """Rotate shapes built about the origin (Euler XYZ) and move them to loc."""
    for b in bms:
        s.place(b, rot=rot)
        s.place(b, loc)
    return bms


def foot_pedal(P, body, top, hoop, x, y, w=0.3, d=0.26):
    """A surgical foot pedal on the floor at (x, y): a wide low housing, a treadle sloping up to the back, two round side
    switches and a carry hoop arching over its back. Returns the cable's start (the back middle, low)."""
    add(P, body, s.rbox((w, d, 0.045), (x, y, 0.0225), r=0.014, seg=1, taper=(0.96, 0.94)))
    add(P, top, s.rbox((w * 0.62, d * 0.7, 0.022), (x, y - 0.01, 0.052), r=0.008, seg=1, rot=(9 * DEG, 0, 0)))
    for sx in (-1, 1):
        add(P, top, s.rcyl(0.02, 0.02, (x + sx * w * 0.4, y - d * 0.22, 0.05), seg=8, r=0.005, bevel_seg=1))
    add(P, hoop, bent([Vector((x - w * 0.42, y + d * 0.3, 0.03)), Vector((x - w * 0.42, y + d * 0.36, 0.13)),
                       Vector((x + w * 0.42, y + d * 0.36, 0.13)), Vector((x + w * 0.42, y + d * 0.3, 0.03))],
                      0.04, 0.009, n=3))
    return Vector((x, y + d / 2 - 0.01, 0.015))


# --------------------------------------------------------------------------- the surgical microscope

def model_ophthalmic_microscope():
    """Floor-standing ophthalmic surgical microscope, about 0.7 wide x 1.5 deep x 2.0 high: the base at the back (+Y),
    the head hanging ~1.6 m over the front.

    What reads at 3-5 m: the heavy dark-skirted base, the tall white column, the long white arm at ~1.85 m with its grey
    joint hubs, and the head hanging off its end — the dark objective under a white body, the black binocular with two
    eyepieces angled up, the grey grips either side."""
    P = parts("Body", "AccentBase", "AccentJoint", "AccentOptics", "AccentLens", "AccentRubber", "AccentCastor",
              "AccentScreen", "AccentSteel", "AccentCable")
    extra = []
    bx, by = 0.0, 0.4                                    # the base's middle
    cy = 0.45                                            # the column's axis (y)
    # ---- the base: four castors, a dark plinth skirt, the white moulded cover, a grey collar round the column's foot
    for sx in (-1, 1):
        for sy in (-1, 1):
            castor(P, "AccentCastor", bx + sx * 0.26, by + sy * 0.26, r=0.04, z_top=0.1)
    add(P, "AccentBase", s.rbox((0.6, 0.6, 0.05), (bx, by, 0.095), r=0.02, seg=1))
    cover = s.loft([(0.1, 0.33, 0.33, 4.0, bx, by), (0.17, 0.322, 0.322, 4.0, bx, by), (0.215, 0.28, 0.28, 4.0, bx, by),
                    (0.23, 0.25, 0.25, 4.0, bx, by)], seg=20)
    add(P, "Body", cover)
    add(P, "AccentJoint", s.rcyl(0.115, 0.05, (0, cy, 0.24), seg=14, r=0.01, bevel_seg=1))
    extra += shapebake.rivets([(bx + sx * 0.2, by + sy * 0.2, 0.2205) for sx in (-1, 1) for sy in (-1, 1)], "Z",
                              r=0.009, h=0.0012)
    # ---- the column, a cover seam, the control unit with its screen, the push handle at its back
    col = s.loft([(0.23, 0.088, 0.078, 3.0, 0, cy), (1.0, 0.08, 0.072, 3.0, 0, cy), (1.67, 0.07, 0.064, 3.0, 0, cy)], seg=14)
    s.groove(col, "Z", 0.62, 0.008, 0.004)
    add(P, "Body", col)
    fy = cy - 0.074                                       # the column's front face at chest height
    add(P, "Body", s.rbox((0.21, 0.08, 0.26), (0, fy - 0.03, 1.22), r=0.022, seg=2, taper=(1.0, 0.85)))
    add(P, "AccentScreen", s.rbox((0.15, 0.008, 0.1), (0, fy - 0.069, 1.255), r=0.004, seg=1, rot=(-7 * DEG, 0, 0)))
    extra += shapebake.rivets([(-0.05 + 0.033 * k, fy - 0.0705, 1.165) for k in range(4)], "-Y", r=0.008, h=0.001)
    add(P, "AccentSteel", bent([Vector((-0.1, cy + 0.04, 1.02)), Vector((-0.1, cy + 0.15, 1.02)),
                                Vector((0.1, cy + 0.15, 1.02)), Vector((0.1, cy + 0.04, 1.02))], 0.04, 0.013, n=3))
    for sx in (-1, 1):
        add(P, "AccentJoint", s.rcyl(0.022, 0.05, (sx * 0.1, cy + 0.075, 1.02), axis="Y", seg=8, r=0.005, bevel_seg=1))
    # ---- the column top: the brake joint and the white housing the arm leaves from
    add(P, "AccentJoint", s.rcyl(0.074, 0.08, (0, cy, 1.7), seg=14, r=0.012, bevel_seg=1))
    housing = s.rbox((0.21, 0.24, 0.13), (0, cy - 0.02, 1.8), r=0.045, seg=2)
    s.groove(housing, "Z", 1.8, 0.006, 0.003)
    add(P, "Body", housing)
    # ---- the carrier arm: link 1 out to the elbow, link 2 (the spring arm) sloping up to the end knuckle
    e1 = Vector((0.16, -0.06, 1.82))
    e2 = Vector((0.0, -0.62, 1.92))
    add(P, "Body", beam(Vector((0, cy - 0.04, 1.81)), e1, 0.11, 0.12, r=0.03, seg=2, seams=(0.14,)))
    add(P, "AccentJoint", s.rcyl(0.062, 0.16, tuple(e1 + Vector((0, 0, 0.01))), seg=14, r=0.014, bevel_seg=1))
    add(P, "Body", beam(e1 + Vector((0, 0, 0.02)), e2, 0.09, 0.13, r=0.03, seg=2, seams=(0.12, 0.46)))
    add(P, "AccentJoint", s.rcyl(0.054, 0.15, tuple(e2), seg=12, r=0.014, bevel_seg=1))
    extra += [shapebake.plate((0.22, 0.05), ((e1.x + e2.x) / 2 + 0.046, (e1.y + e2.y) / 2, (e1.z + e2.z) / 2 + 0.01),
                              "X", r=0.008, proud=0.0006)]
    # ---- under the knuckle: the stem, the XY coupling, the tilt joint
    hx, hy = e2.x, e2.y
    add(P, "Body", rod((hx, hy, 1.87), (hx, hy, 1.75), 0.032, seg=14))
    coupling = s.rbox((0.19, 0.19, 0.085), (hx, hy, 1.73), r=0.03, seg=2)
    s.groove(coupling, "Z", 1.715, 0.005, 0.0025)
    add(P, "Body", coupling)
    # ---- the head, built at its working size about the coupling's bottom and scaled 1.3 (the optics are its heaviest mass)
    H = parts("Body", "AccentJoint", "AccentOptics", "AccentLens", "AccentRubber")
    add(H, "AccentJoint", s.rcyl(0.04, 0.17, (hx, hy, 1.68), axis="X", seg=12, r=0.01, bevel_seg=1))
    # the optics carrier: the white body, the round objective housing under it with its dark glass
    add(H, "Body", s.rbox((0.18, 0.25, 0.15), (hx, hy, 1.6), r=0.04, seg=2))
    add(H, "AccentOptics", s.lathe([(0.0, 1.45), (0.07, 1.45), (0.079, 1.46), (0.081, 1.5), (0.074, 1.534), (0.0, 1.534)],
                                   seg=16, loc=(hx, hy, 0)))
    add(H, "AccentLens", s.rcyl(0.058, 0.008, (hx, hy, 1.4505), seg=16, r=0.002, bevel_seg=1))
    # the binocular tube toward the surgeon (+X), angled up 30 degrees, two eyepieces with rubber cups
    bino = {"AccentOptics": [s.rbox((0.14, 0.15, 0.085), (0.0, 0, 0), r=0.028, seg=2)], "AccentRubber": []}
    for sy in (-1, 1):
        bino["AccentOptics"].append(s.rcyl(0.021, 0.11, (0.11, sy * 0.035, 0.014), axis="X", seg=12, r=0.004, bevel_seg=1))
        bino["AccentRubber"].append(s.rcyl(0.025, 0.03, (0.175, sy * 0.035, 0.014), axis="X", seg=12, r=0.006,
                                           bevel_seg=1))
    for role, bms in bino.items():
        add(H, role, *turned(bms, (0, -30 * DEG, 0), (hx + 0.115, hy, 1.655)))
    # the assistant's small tube on the other side (-X), its eyepiece looking up
    add(H, "AccentOptics", s.rcyl(0.026, 0.1, (hx - 0.125, hy + 0.04, 1.59), axis="X", seg=12, r=0.006, bevel_seg=1),
        s.rcyl(0.017, 0.07, (hx - 0.165, hy + 0.04, 1.63), seg=12, r=0.004, bevel_seg=1))
    add(H, "AccentRubber", s.rcyl(0.021, 0.025, (hx - 0.165, hy + 0.04, 1.672), seg=12, r=0.006, bevel_seg=1))
    # the hand grips: short bars straight out of either side (+-Y), ball ends
    for sy in (-1, 1):
        g0 = Vector((hx + 0.02, hy + sy * 0.11, 1.58))
        g1 = Vector((hx + 0.03, hy + sy * 0.19, 1.565))
        add(H, "AccentJoint", rod(tuple(g0), tuple(g1), 0.014, seg=8), s.ball(0.02, tuple(g1), seg=8))
    pivot = Vector((hx, hy, 1.72))
    for role, bms in H.items():
        for b_ in bms:
            for v in b_.verts:
                v.co = pivot + (v.co - pivot) * 1.3
        add(P, role, *bms)
    # the light-guide cable from the body's back up into the spring arm's underside
    add(P, "AccentCable", s.tube([(hx + 0.03, hy + 0.15, 1.6), (hx + 0.06, hy + 0.24, 1.66), (hx + 0.05, hy + 0.27, 1.76),
                                  (hx + 0.03, hy + 0.25, 1.86)], 0.008, res=1, segments_per=3))
    extra += shapebake.rivets([(hx + 0.117, hy + sy * 0.09, 1.59) for sy in (-1, 1)], "X", r=0.009, h=0.001)
    # ---- the foot pedal in front of the base, its cable into the plinth
    c0 = foot_pedal(P, "AccentRubber", "AccentJoint", "AccentSteel", -0.2, -0.2)
    add(P, "AccentCable", s.tube([tuple(c0), (c0.x + 0.02, c0.y + 0.08, 0.012), (c0.x + 0.04, 0.1, 0.014),
                                  (c0.x + 0.06, 0.14, 0.09)], 0.006, res=1, segments_per=3))
    centre_footprint(P, extra)
    shapebake.detail("ophthalmic_microscope", extra, waves=0.0, wavy=())
    return export("ophthalmic_microscope", P)


# --------------------------------------------------------------------------- the phaco machine

def model_phaco_machine():
    """Cataract (phacoemulsification) machine: a castored white tower 0.5 x 0.55, its top at ~0.95, the touchscreen to
    ~1.3, the IV pole with the bottle to ~1.9; the foot pedal on the floor at its +X side.

    What reads at 3-5 m: the white tower with the dark fluidics panel and the grey cassette, the screen tilted on top,
    the thin pole with the bottle hanging upside down, the wide pedal on the floor."""
    P = parts("Body", "AccentBase", "AccentPanel", "AccentCassette", "AccentScreen", "AccentJoint", "AccentSteel",
              "AccentBottle", "AccentLine", "AccentCastor", "AccentRubber", "AccentCable")
    extra = []
    W, D = 0.5, 0.55
    for sx in (-1, 1):
        for sy in (-1, 1):
            castor(P, "AccentCastor", sx * 0.19, sy * 0.21, r=0.04, z_top=0.1)
    add(P, "AccentBase", s.rbox((W, D, 0.08), (0, 0, 0.13), r=0.025, seg=2))
    tower = s.loft([(0.16, 0.236, 0.26, 4.0), (0.6, 0.232, 0.256, 4.0), (0.93, 0.222, 0.246, 4.0)], seg=24)
    s.groove(tower, "Z", 0.47, 0.008, 0.004)
    s.groove(tower, "Z", 0.86, 0.008, 0.004)
    add(P, "Body", tower)
    add(P, "AccentBase", s.rbox((0.46, 0.5, 0.045), (0, 0, 0.945), r=0.02, seg=2))
    # ---- the fluidics panel on the front: a dark recess, the cassette in its slot, the connectors
    fy = -0.254                                          # the tower's front face around z 0.7
    add(P, "AccentPanel", s.rbox((0.36, 0.016, 0.25), (0, fy + 0.003, 0.7), r=0.012, seg=1))
    add(P, "AccentCassette", s.rbox((0.2, 0.026, 0.16), (-0.04, fy - 0.006, 0.7), r=0.008, seg=1))
    add(P, "AccentCassette", s.rbox((0.18, 0.012, 0.022), (-0.04, fy - 0.022, 0.645), r=0.004, seg=1))
    for k, z in enumerate((0.75, 0.68)):
        add(P, "AccentJoint", s.rcyl(0.014, 0.03, (0.125, fy - 0.01, z), axis="Y", seg=10, r=0.004, bevel_seg=1))
    add(P, "AccentPanel", s.rbox((0.2, 0.01, 0.012), (0, fy - 0.002, 0.54), r=0.003, seg=1))
    extra += [shapebake.plate((0.36, 0.26), (0, -0.2595, 0.31), "-Y", r=0.015, proud=0.0006)]
    extra += shapebake.rivets([(0.08 + 0.022 * k, fy - 0.0055, 0.6) for k in range(3)], "-Y", r=0.006, h=0.001)
    extra += shapebake.rivets([(sx * 0.2, -0.2595, z) for sx in (-1, 1) for z in (0.2, 0.42)], "-Y", r=0.005, h=0.001)
    # ---- the swivel neck and the touchscreen tilted back toward the user
    add(P, "AccentJoint", s.rcyl(0.045, 0.06, (0, 0.03, 0.99), seg=16, r=0.01, bevel_seg=1))
    tilt = -18 * DEG
    screen = {"Body": [s.rbox((0.44, 0.05, 0.33), (0, 0, 0), r=0.02, seg=2)],
              "AccentScreen": [s.rbox((0.38, 0.006, 0.26), (0, -0.026, 0.006), r=0.004, seg=1)],
              "AccentJoint": [s.rbox((0.16, 0.04, 0.1), (0, 0.035, -0.11), r=0.012, seg=1)]}
    for role, bms in screen.items():
        add(P, role, *turned(bms, (tilt, 0, 0), (0, 0.0, 1.15)))
    # ---- the push handle at the back
    add(P, "AccentSteel", bent([Vector((-0.17, 0.235, 0.86)), Vector((-0.17, 0.33, 0.86)), Vector((0.17, 0.33, 0.86)),
                                Vector((0.17, 0.235, 0.86))], 0.05, 0.013, n=3))
    # ---- the IV pole at the back left, the hanger bar, the bottle upside down, the drip chamber, the line
    px, py = -0.17, 0.2
    add(P, "AccentJoint", s.rcyl(0.026, 0.07, (px, py, 0.99), seg=12, r=0.006, bevel_seg=1))
    add(P, "AccentSteel", rod((px, py, 0.95), (px, py, 1.9), 0.014, seg=10))
    add(P, "AccentJoint", s.rcyl(0.018, 0.035, (px, py, 1.9), seg=12, r=0.005, bevel_seg=1))
    add(P, "AccentSteel", rod((px - 0.002, py, 1.905), (px + 0.14, py, 1.905), 0.007, seg=8))
    hx = px + 0.12                                         # the bottle hangs from the bar's end
    add(P, "AccentSteel", s.tube([(hx, py, 1.905), (hx, py - 0.008, 1.885), (hx, py, 1.868)], 0.004, res=0,
                                 segments_per=3))
    add(P, "AccentBottle", s.lathe([(0.0, 1.87), (0.014, 1.87), (0.045, 1.856), (0.05, 1.835), (0.05, 1.69),
                                    (0.043, 1.67), (0.018, 1.65), (0.013, 1.63), (0.0, 1.63)], seg=14, loc=(hx, py, 0)))
    add(P, "AccentJoint", s.rcyl(0.015, 0.02, (hx, py, 1.625), seg=10, r=0.003, bevel_seg=1))
    add(P, "AccentLine", s.lathe([(0.0, 1.53), (0.009, 1.53), (0.013, 1.54), (0.013, 1.6), (0.007, 1.618), (0.0, 1.618)],
                                 seg=10, loc=(hx, py, 0)))
    add(P, "AccentLine", s.tube([(hx, py, 1.535), (px + 0.035, py - 0.02, 1.42), (px + 0.025, py - 0.025, 1.1), (-0.24, 0.12, 0.98),
                                 (-0.242, -0.2, 0.975), (-0.22, -0.285, 0.85), (-0.13, fy - 0.03, 0.74), (-0.1, fy - 0.017, 0.72)], 0.0035,
                                res=1, segments_per=4))
    # ---- the foot pedal on the floor at the +X side, its cable up into the tower's side
    c0 = foot_pedal(P, "AccentRubber", "AccentJoint", "AccentSteel", 0.42, -0.11, w=0.32, d=0.28)
    add(P, "AccentCable", s.tube([tuple(c0), (c0.x, c0.y + 0.12, 0.012), (0.3, 0.12, 0.03), (0.23, 0.12, 0.2)], 0.006,
                                 res=1, segments_per=3))
    centre_footprint(P, extra)
    shapebake.detail("phaco_machine", extra, waves=0.0, wavy=())
    return export("phaco_machine", P)


# --------------------------------------------------------------------------- the recovery recliner

def model_recovery_recliner():
    """Day-surgery recovery recliner about 0.85 wide x 1.65 deep x 1.15 high: the leg rest raised at the front (-Y), the
    back half reclined toward +Y with the push handle behind it.

    What reads at 3-5 m: the long teal Z of the leg rest, seat and back with the pillow on top, the white shells under
    the pads, the padded arms on their white panels, the big castors on the low white base, the tray over the arm.

    Loot: the swing-away tray over the +X armrest (blender +X), its inside floor at 0.842."""
    P = parts("Body", "AccentUpholstery", "AccentSteel", "AccentJoint", "AccentCastor", "AccentTray")
    extra = []
    # ---- the three pads, each on its shell (path in the Y-Z plane, section half width, half thickness)
    seat = [Vector((0, -0.3, 0.535)), Vector((0, 0.17, 0.52))]
    back = [Vector((0, 0.15, 0.56)), Vector((0, 0.39, 0.8)), Vector((0, 0.64, 1.055))]
    legs = [Vector((0, -0.29, 0.53)), Vector((0, -0.56, 0.52)), Vector((0, -0.78, 0.5))]
    add(P, "AccentUpholstery", pad(seat, lambda q: (0.27, 0.065, 3.2), seg=16, cap=0.04),
        pad(back, lambda q: (0.268, 0.075, 3.2), seg=16, cap=0.045),
        pad(legs, lambda q: (0.255, 0.062, 3.2), seg=16, cap=0.04))
    add(P, "Body", pad(seat, lambda q: (0.25, 0.02, 3.6), seg=8, cap=0.012, lift=-0.075),
        pad(back, lambda q: (0.25, 0.022, 3.6), seg=8, cap=0.012, lift=-0.085),
        pad(legs, lambda q: (0.235, 0.018, 3.6), seg=8, cap=0.012, lift=-0.07))
    # the pillow on the back's top, laid on its slope
    t, n = frame(back, len(back) - 1)
    ang = math.atan2(t.z, t.y)
    pillow = s.rbox((0.32, 0.17, 0.075), (0, 0, 0), r=0.032, seg=2)
    for v in pillow.verts:                                 # a soft dip where the head lies
        if v.co.z > 0:
            v.co.z -= 0.012 * max(0.0, 1 - (v.co.x / 0.14) ** 2) * max(0.0, 1 - (v.co.y / 0.07) ** 2)
    add(P, "AccentUpholstery", *turned([pillow], (ang, 0, 0), tuple(back[-1] - t * 0.07 + n * 0.095)))
    # the foot end: a white foot plate turned down from the leg rest
    add(P, "Body", s.rbox((0.42, 0.03, 0.13), (0, -0.8, 0.43), r=0.012, seg=2))
    # ---- the base, the castors, the lift column cover, the seat carriage, the leg rest's link
    for sx in (-1, 1):
        for sy, yy in ((-1, -0.34), (1, 0.36)):
            castor(P, "AccentCastor", sx * 0.21, yy, r=0.055, z_top=0.12, trail=0.0)
    base = s.rbox((0.5, 0.84, 0.09), (0, 0.01, 0.15), r=0.035, seg=2, taper=(0.96, 0.98))
    s.groove(base, "Z", 0.15, 0.006, 0.003)
    add(P, "Body", base)
    shroud = s.rbox((0.4, 0.6, 0.27), (0, -0.02, 0.31), r=0.035, seg=2, taper=(0.92, 0.94))
    s.groove(shroud, "Z", 0.3, 0.007, 0.0035)
    s.groove(shroud, "Z", 0.37, 0.007, 0.0035)
    add(P, "Body", shroud)
    add(P, "AccentJoint", s.rbox((0.42, 0.62, 0.035), (0, -0.02, 0.2), r=0.012, seg=1))
    add(P, "Body", s.rbox((0.6, 0.5, 0.06), (0, -0.04, 0.45), r=0.02, seg=2))
    add(P, "Body", beam(Vector((0, -0.24, 0.45)), Vector((0, -0.6, 0.445)), 0.14, 0.04, r=0.012, seg=1))
    # ---- the arms: white side panels, padded armrests on top
    for sx in (-1, 1):
        panel = s.rbox((0.07, 0.5, 0.3), (sx * 0.305, -0.04, 0.58), r=0.025, seg=2)
        add(P, "Body", panel)
        add(P, "AccentUpholstery", s.rbox((0.1, 0.56, 0.065), (sx * 0.31, -0.06, 0.755), r=0.026, seg=2))
        extra += [shapebake.plate((0.36, 0.16), (sx * 0.3405, -0.04, 0.57), "X" if sx > 0 else "-X", r=0.02,
                                  proud=0.0006)]
    # ---- the push handle behind the back: two standoffs out of the back shell and the bar across
    bt = Vector((0, 0.62, 0.915))                           # on the back shell's middle line near its top
    add(P, "AccentSteel", bent([Vector((-0.2, bt.y, bt.z)), Vector((-0.2, bt.y + 0.14, bt.z + 0.07)),
                                Vector((0.2, bt.y + 0.14, bt.z + 0.07)), Vector((0.2, bt.y, bt.z))], 0.05, 0.014, n=3))
    for sx in (-1, 1):
        add(P, "AccentJoint", s.rbox((0.05, 0.05, 0.05), (sx * 0.2, bt.y + 0.012, bt.z), r=0.012, seg=1))
    # ---- the swing-away tray parked over the +X armrest: a clamp on the panel, a steel post, a moulded tray with a lip
    tx, ty, tz = 0.43, -0.06, 0.835                        # the tray's middle, its plate's middle height
    add(P, "AccentJoint", s.rbox((0.05, 0.08, 0.1), (0.36, -0.26, 0.66), r=0.012, seg=1))
    add(P, "AccentSteel", rod((0.375, -0.26, 0.63), (0.375, -0.26, tz + 0.002), 0.013, seg=10))
    tw, tl, lip = 0.34, 0.46, 0.011
    add(P, "AccentTray", s.rbox((tw, tl, 0.014), (tx, ty, tz), r=0.005, seg=1))
    for sy in (-1, 1):
        add(P, "AccentTray", s.rbox((tw, lip, 0.03), (tx, ty + sy * (tl / 2 - lip / 2), tz + 0.008), r=0.004, seg=1))
    for sx in (-1, 1):
        add(P, "AccentTray", s.rbox((lip, tl - 2 * lip + 0.004, 0.03), (tx + sx * (tw / 2 - lip / 2), ty, tz + 0.008),
                                    r=0.004, seg=1))
    centre_footprint(P, extra)
    shapebake.detail("recovery_recliner", extra, waves=0.0, wavy=())
    return export("recovery_recliner", P, soft=("AccentUpholstery",))


MODELS = {
    "ophthalmic_microscope": model_ophthalmic_microscope,
    "phaco_machine": model_phaco_machine,
    "recovery_recliner": model_recovery_recliner,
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
