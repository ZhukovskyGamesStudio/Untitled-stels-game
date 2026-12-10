"""What stands at an ICU bed's side, modelled as the things it is made of (skill designed-model): the over-bed table
(overbed_table), the continuous renal replacement (dialysis) machine (crrt_machine) and the nurse's computer on wheels
(charting_cart). They replace the generic office desks and the red-cross wall cabinet of the ICU rooms and stand
beside icu_bed (hospital_icu.py): the same white moulded plastic with blue accents, dark castors with blue caps.

The references (picked by the user, Logs/designed/icu): a single ICU room — a white powered bed, a ventilator and a
pump stack on wheeled stands, a white casework run; an open ward of bed bays behind glass. The three pieces are drawn
from how such things are made, not from any one product: no brand names, no logos, no text.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_icu_bedside.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=overbed_table,crrt_machine,charting_cart bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material),
Accent… / Trim… (a part of another real material has a name of its own for AssetBuilder.Surfaces.PartSurfaces), Eye (a
screen's glass). Nothing opens. Loose<Item>{n}: something that looks like an item (keyboard, mouse) — a spot where a real
one may lie (Items.PropSpots).
"""
import math
import os
import sys

from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import keyboard  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_icu import recentre, screen_unit, star_base  # noqa: E402
from hospital_ward import export  # noqa: E402

DEG = math.pi / 180


def parts(*names):
    return {k: [] for k in names}


def add(P, name, *bms):
    P.setdefault(name, []).extend(bms)


def tray_top(size, loc, rim, depth, r=0.012):
    """A moulded top `size` (its top face at loc.z + size.z / 2) with a raised rim `rim` wide round a pocket `depth`
    deep (the over-bed table's tray, the cart's worksurface): one shell, its edges eased."""
    w, d, h = size
    x, y, z = loc
    top = s.rbox(size, loc, r=r, seg=2)
    pocket = s.rbox((w - 2 * rim, d - 2 * rim, depth * 2), (x, y, z + h / 2), r=min(0.02, rim), seg=2,
                    vertical_only=True)
    top = s.boolean(top, pocket, "DIFFERENCE")
    s.bevel_edges(top, 0.003, 1, angle=50)
    return top


def band(size, loc, wall, r=0.006):
    """A closed band `wall` thick round a rectangle (a bumper strip round a top's edge)."""
    w, d, h = size
    outer = s.rbox(size, loc, r=r, seg=2, vertical_only=True)
    inner = s.rbox((w - 2 * wall, d - 2 * wall, h * 2), loc, r=max(0.001, r - wall), seg=2, vertical_only=True)
    return s.boolean(outer, inner, "DIFFERENCE")


# --------------------------------------------------------------------------- the over-bed table

def model_overbed_table():
    """Over-bed table 0.80 x 0.44, its tray at 0.90; the column at the +X end (it stands beside the bed, the tray
    reaches over it, the base runs under it).

    The real thing: a U-shaped base of flat oval steel tube — a cross bar under the column and two runners reaching
    along the tray — on four 50 mm castors; a white plastic shroud round the column's foot; a single telescopic column
    (a powder-coated outer sleeve, a bright inner stage); a steel cantilever bracket under the tray; a moulded white
    tray with a raised rim round a shallow pocket, a blue rubber bumper strip round its edge; a small vanity lid set
    into the pocket over the column end, a finger notch in it; the gas-spring release paddle under the tray's front
    edge by the column.

    What reads at 3-5 m: the flat white tray floating on one thin column, the blue line round its edge, the low dark
    U of the base with its castors; the open side under the tray where the bed goes.

    Loot: the pocket floor at z 0.895, clear for x -0.36..0.11, y -0.17..0.17 (the vanity lid covers x 0.13..0.35)."""
    P = parts("Body", "AccentBumper", "AccentLid", "AccentColumn", "TrimColumn", "AccentBase", "AccentShroud",
              "AccentCastor", "AccentLever")
    cx = 0.33                                                   # the column's x
    z_tray = 0.91                                               # the rim's top; the pocket floor 15 mm lower
    # ---- the base: a cross bar under the column, two runners along the tray, castors under the four ends
    zr = 0.078
    for sy in (-1, 1):
        add(P, "AccentBase", s.rbox((0.74, 0.064, 0.032), (cx - 0.35, sy * 0.185, zr), r=0.01, seg=2))
    add(P, "AccentBase", s.rbox((0.07, 0.434, 0.034), (cx, 0.0, zr + 0.001), r=0.01, seg=2))
    for x in (cx, cx - 0.7):
        for sy in (-1, 1):
            wz, zt = 0.031, zr - 0.008                     # a 50 mm castor: stem, fork, wheel
            add(P, "AccentCastor", s.rcyl(0.009, zt - wz + 0.01, (x, sy * 0.185, (zt + wz) / 2 + 0.005), seg=8, r=0.002,
                                          bevel_seg=1),
                s.rbox((0.04, 0.04, 0.034), (x, sy * 0.185, wz + 0.016), r=0.006, seg=1),
                s.rcyl(wz, 0.026, (x, sy * 0.185, wz * math.cos(math.pi / 12)), axis="X", seg=12, r=0.005, bevel_seg=1))
    # ---- the column: a shroud at its foot, the outer sleeve, the inner stage, the head block under the tray
    add(P, "AccentShroud", s.rbox((0.13, 0.11, 0.07), (cx, 0.0, zr + 0.045), r=0.025, seg=2, taper=(0.75, 0.75)))
    add(P, "AccentColumn", s.rbox((0.075, 0.056, 0.52), (cx, 0.0, zr + 0.06 + 0.26), r=0.012, seg=2))
    add(P, "TrimColumn", s.rbox((0.06, 0.044, 0.29), (cx, 0.0, 0.6 + 0.145), r=0.008, seg=2))
    add(P, "AccentColumn", s.rbox((0.1, 0.08, 0.05), (cx, 0.0, 0.855), r=0.012, seg=2))
    # the cantilever bracket under the tray, and the release paddle at the front edge by the column
    add(P, "AccentColumn", s.rbox((0.6, 0.11, 0.03), (cx - 0.28, 0.0, 0.85), r=0.01, seg=1, taper=(1.0, 1.0)))
    add(P, "AccentColumn", s.rbox((0.05, 0.32, 0.026), (cx - 0.48, 0.0, 0.852), r=0.008, seg=1))
    add(P, "AccentLever", s.rbox((0.1, 0.14, 0.012), (cx - 0.08, -0.11, 0.845), r=0.005, seg=1),
        s.rbox((0.1, 0.025, 0.02), (cx - 0.08, -0.175, 0.845), r=0.006, seg=1))
    # ---- the tray: one moulded shell, the bumper band round its edge, the vanity lid in the pocket's column end
    add(P, "Body", tray_top((0.8, 0.4, 0.06), (0.0, 0.0, z_tray - 0.03), 0.032, 0.016, r=0.02))
    add(P, "AccentBumper", band((0.812, 0.412, 0.026), (0.0, 0.0, z_tray - 0.03), 0.01, r=0.022))
    lid = s.rbox((0.21, 0.31, 0.016), (cx - 0.09, 0.0, z_tray - 0.0115), r=0.005, seg=2)
    lid = s.boolean(lid, s.rbox((0.05, 0.03, 0.03), (cx - 0.2, 0.0, z_tray - 0.005), r=0.01, seg=1), "DIFFERENCE")
    s.bevel_edges(lid, 0.002, 1, angle=50)
    add(P, "AccentLid", lid)
    extra = []
    extra.append(shapebake.plate((0.2, 0.006), (cx - 0.09, 0.14, z_tray - 0.0035), "Z", r=0.001, proud=0.0006))
    extra += shapebake.rivets([(cx - 0.0375, 0.0, z) for z in (0.3, 0.55)], "X", r=0.005, h=0.001)
    shapebake.detail("overbed_table", extra, waves=0.0, wavy=())
    return export("overbed_table", P)


# --------------------------------------------------------------------------- the CRRT (dialysis) machine

def pump_head(P, x, z, yf):
    """A roller pump on the front panel (its face at yf): a dark round race proud of the panel, a bright rotor with
    two rollers and a hub."""
    add(P, "AccentPump", s.rcyl(0.07, 0.026, (x, yf - 0.009, z), axis="Y", seg=16, r=0.006, bevel_seg=1))
    yr = yf - 0.026
    add(P, "TrimRotor", s.rcyl(0.02, 0.022, (x, yr, z), axis="Y", seg=8, r=0.0),
        s.rbox((0.1, 0.012, 0.018), (x, yr + 0.004, z), r=0.004, seg=1, rot=(0, 30 * DEG, 0)))
    for k in (-1, 1):
        a = 30 * DEG
        add(P, "TrimRotor", s.rcyl(0.013, 0.018, (x + k * 0.044 * math.cos(a), yr + 0.002, z - k * 0.044 * math.sin(a)),
                                   axis="Y", seg=8, r=0.0))


def loop_round(x, z, y, r, a0, a1, n=4):
    """Points on a circle round a pump (the tube's segment in the race) from angle a0 to a1 (degrees, 0 = +X)."""
    return [(x + r * math.cos((a0 + (a1 - a0) * k / n) * DEG), y, z + r * math.sin((a0 + (a1 - a0) * k / n) * DEG))
            for k in range(n + 1)]


def side_bag(P, name, sx, y, z0, z1, w=0.15, t=0.024):
    """A big fluid bag hanging flat against the machine's side (sx: -1 / +1) from a scale hook at z1: the hanger tab,
    the bag, its port at the bottom."""
    xb = sx * (0.22 + t)
    add(P, name, s.rbox((0.012, 0.04, 0.05), (xb, y, z1 + 0.012), r=0.004, seg=1))
    add(P, name, s.loft([(z0, t * 0.3, w * 0.4, 2.5, xb, y), (z0 + 0.04, t * 0.9, w * 0.95, 3.0, xb, y),
                         (z1 - 0.06, t, w, 3.5, xb, y), (z1 - 0.01, t * 0.4, w * 0.7, 3.0, xb, y)], seg=12))
    add(P, name, s.rcyl(0.011, 0.05, (xb, y, z0 - 0.02), seg=10, r=0.003, bevel_seg=1))
    return xb


def low_castor(P, x, y, r=0.034):
    """A 70 mm castor tucked under a low base: a fork block up into the base, one wheel trailing behind it, a blue
    ring cap where the fork meets the base (the bed's blue castor caps)."""
    add(P, "AccentCastor", s.rbox((0.032, 0.05, 0.045), (x, y + 0.008, 0.05), r=0.008, seg=1),
        s.rcyl(r, 0.026, (x, y + 0.012, r * math.cos(math.pi / 8)), axis="X", seg=8, r=0.005, bevel_seg=1))
    add(P, "AccentCap", s.rcyl(0.03, 0.012, (x, y + 0.004, 0.068), seg=10, r=0.0))


def model_crrt_machine():
    """Continuous renal replacement (dialysis) machine 0.55 x 0.60, 1.55 tall, on a wheeled base.

    The real thing: a dark moulded base on four twin-wheel castors with blue caps; a tall white-grey cabinet with
    rounded corners and a seam at its waist; a grey front panel from knee to chest height carrying four roller pumps
    (dark round races, bright two-roller rotors); the filter cartridge — a white tube with a red and a blue end cap —
    upright in a clip under the pumps; the blood lines: red (out of the patient) hanging from the left, round the
    blood pump and down into the filter's top, blue (back) from the filter's foot round a pump and away to the right;
    clear fluid lines from the side bags round the other pumps; two big fluid bags hanging low on scale hooks at the
    sides (the clear dialysate left, the pale yellow effluent right); the touchscreen tilted on top in a white housing
    with a grip; a steel push handle across the back. Nothing opens.

    What reads at 3-5 m: the tall pale box with the dark round pumps on its grey face, the red and blue lines across
    it, the tilted screen on top, the bags low at the sides, the dark base and castors."""
    P = parts("Body", "AccentBase", "AccentCastor", "AccentCap", "AccentPanel", "AccentPump", "TrimRotor",
              "AccentFilter", "AccentLineRed", "AccentLineBlue", "AccentLine", "TrimBag", "TrimEffluent",
              "AccentScale", "AccentBezel", "Eye", "TrimHandle")
    # ---- the base and castors
    add(P, "AccentBase", s.rbox((0.46, 0.44, 0.08), (0.0, -0.03, 0.11), r=0.03, seg=2))
    for sx in (-1, 1):
        for y in (-0.2, 0.13):
            low_castor(P, sx * 0.19, y, r=0.04)
    # ---- the cabinet: one rounded shell, a seam at its waist
    body = s.rbox((0.44, 0.4, 1.09), (0.0, -0.03, 0.155 + 0.545), r=0.035, seg=2, taper=(0.97, 0.96))
    s.groove(body, "Z", 0.36, 0.008, 0.004)
    add(P, "Body", body)
    # ---- the front panel and its pumps
    yf = -0.243
    add(P, "AccentPanel", s.rbox((0.38, 0.03, 0.8), (0.0, -0.229, 0.79), r=0.014, seg=2))
    pumps = [(-0.095, 1.08), (0.095, 1.08), (-0.095, 0.86), (0.095, 0.86)]
    for x, z in pumps:
        pump_head(P, x, z, yf)
    # ---- the filter in its clip under the pumps
    yfl = -0.285
    add(P, "AccentPanel", s.rbox((0.05, 0.05, 0.05), (0.0, -0.262, 0.54), r=0.01, seg=1))
    add(P, "AccentFilter", s.rcyl(0.024, 0.22, (0.0, yfl, 0.54), seg=16, r=0.004, bevel_seg=1))
    add(P, "AccentLineRed", s.rcyl(0.029, 0.03, (0.0, yfl, 0.665), seg=16, r=0.006, bevel_seg=1))
    add(P, "AccentLineBlue", s.rcyl(0.029, 0.03, (0.0, yfl, 0.415), seg=16, r=0.006, bevel_seg=1))
    # ---- the lines (the pump segment of each runs round the lower half of its race)
    yl, rl, ra = -0.274, 0.0075, 0.08
    tube = lambda pts, r: s.tube(pts, r, res=1, smooth=False)
    red = ([(-0.258, -0.29, 0.5), (-0.255, -0.287, 0.72), (-0.24, -0.28, 0.9), (-0.2, yl, 1.03)]
           + loop_round(-0.095, 1.08, yl, ra, 190, 360) + [(-0.012, yl - 0.006, 1.02), (-0.006, -0.28, 0.9),
                                                           (-0.003, -0.284, 0.76), (0.0, yfl, 0.69)])
    add(P, "AccentLineRed", tube(red, rl))
    blue = ([(0.0, yfl, 0.39), (0.03, -0.29, 0.37), (0.045, -0.285, 0.5), (0.03, -0.28, 0.66), (0.01, yl, 0.83)]
            + loop_round(0.095, 0.86, yl, ra, 180, 350) + [(0.2, yl - 0.004, 0.92), (0.24, -0.284, 0.84),
                                                           (0.256, -0.29, 0.7), (0.258, -0.29, 0.55)])
    add(P, "AccentLineBlue", tube(blue, rl))
    clear_l = ([(-0.244, -0.08, 0.15), (-0.244, -0.2, 0.2), (-0.232, -0.262, 0.4), (-0.205, yl, 0.75)]
               + loop_round(-0.095, 0.86, yl, ra, 190, 360) + [(-0.03, yl - 0.004, 0.76), (-0.024, yfl, 0.6)])
    add(P, "AccentLine", s.tube(clear_l, 0.006, res=1, smooth=False))
    clear_r = ([(0.024, yfl, 0.48), (0.04, yl - 0.004, 0.6), (0.025, yl, 0.9), (0.012, yl, 1.0)]
               + loop_round(0.095, 1.08, yl, ra, 180, 350) + [(0.2, yl, 1.12), (0.235, -0.22, 1.1),
                                                             (0.244, -0.14, 0.95), (0.244, -0.1, 0.72)])
    add(P, "AccentLine", s.tube(clear_r, 0.006, res=1, smooth=False))
    # ---- the scale hooks on the sides, the bags hanging from them
    for sx, name in ((-1, "TrimBag"), (1, "TrimEffluent")):
        add(P, "AccentScale", s.rbox((0.055, 0.06, 0.035), (sx * 0.236, -0.06, 0.7), r=0.008, seg=1))
        side_bag(P, name, sx, -0.06, 0.19, 0.66)
    # ---- the screen tilted on top: a neck, the housing, bezel and glass
    add(P, "Body", s.rbox((0.3, 0.2, 0.09), (0.0, -0.06, 1.26), r=0.025, seg=1, taper=(0.9, 0.7)))
    screen_unit(P, "Body", (0.0, -0.07, 1.37), 0.4, 0.29, 0.05, tilt=-28 * DEG)
    # ---- the push handle across the back
    add(P, "TrimHandle", s.tube([(-0.17, 0.14, 1.17), (-0.17, 0.21, 1.21), (0.17, 0.21, 1.21), (0.17, 0.14, 1.17)], 0.012,
                                res=1, smooth=False))
    for sx in (-1, 1):
        add(P, "AccentPanel", s.rbox((0.04, 0.05, 0.05), (sx * 0.17, 0.155, 1.17), r=0.01, seg=1))
    extra = []
    for sx in (-1, 1):                                   # the vent slots high on the sides
        for k in range(7):
            extra.append(shapebake.plate((0.18, 0.008), (sx * 0.2142, -0.08, 1.0 + 0.022 * k), "X" if sx > 0 else "-X",
                                         r=0.003, proud=0.0008))
    extra += shapebake.rivets([(x, yf - 0.0005, z) for x in (-0.17, 0.17) for z in (0.42, 1.16)], "-Y", r=0.006, h=0.001)
    extra.append(shapebake.plate((0.12, 0.05), (0.11, yf - 0.0005, 0.5), "-Y", r=0.006, proud=0.0006))   # a keypad
    shapebake.detail("crrt_machine", extra, waves=0.0)
    recentre(P)
    return export("crrt_machine", P)


# --------------------------------------------------------------------------- the charting cart (computer on wheels)

def model_charting_cart():
    """Nurse's charting cart (computer on wheels) 0.66 x 0.66, the worksurface at 1.00, the monitor's top at ~1.50.

    The real thing: a dark five-star base on twin-wheel castors; a single gas-spring column (a dark lower shroud, a
    bright upper stage) with the battery box clamped low on its back; a mount head under a white moulded worksurface
    with a raised rim at its sides and back; a steel push handle along the back; a keyboard tray on rails under the
    worksurface's front, a dark wrist rest along its edge and a mouse wing at its right; a small locking medication
    bin under the worksurface (a blue front, a key lock; it does not open); a monitor post up from the back of the
    worksurface, a short VESA arm, a slim dark monitor; a scanner standing in a holster on the right side.

    What reads at 3-5 m: the white tray on a thin dark column over the star base, the dark monitor on its post, the
    blue drawer front under the tray, the keyboard tray sticking out in front.

    Loot: the worksurface at z 1.00, clear for x -0.25..0.25, y -0.18..0.12 (after recentring; the post is behind)."""
    P = parts("Body", "AccentBase", "AccentCastor", "AccentColumn", "TrimColumn", "AccentBattery", "AccentTray",
              "AccentWrist", "AccentBin", "AccentBinFront", "TrimLock", "TrimHandle", "TrimPole", "AccentMonitor",
              "AccentBezel", "Eye", "AccentScanner", "AccentHolster")
    star_base(P, "AccentBase", "AccentCastor", "AccentBase", 0.32, z_leg=0.1, wheel=0.035, hub_r=0.075, thick=1.4)
    yc = 0.0                                                    # the column over the hub
    # ---- the column, the battery box on its back
    add(P, "AccentColumn", s.rbox((0.1, 0.08, 0.58), (0.0, yc, 0.15 + 0.29), r=0.02, seg=2))
    add(P, "TrimColumn", s.rbox((0.084, 0.066, 0.26), (0.0, yc, 0.72 + 0.13), r=0.014, seg=2))
    add(P, "AccentBattery", s.rbox((0.24, 0.12, 0.22), (0.0, yc + 0.095, 0.32), r=0.02, seg=2))
    add(P, "AccentColumn", s.rbox((0.12, 0.03, 0.05), (0.0, yc + 0.045, 0.41), r=0.008, seg=1))       # its clamp
    # ---- the mount head, the worksurface (pocket floor at 1.00, the rim 12 mm over it), the push handle at the back
    add(P, "AccentColumn", s.rbox((0.26, 0.22, 0.05), (0.0, yc + 0.01, 0.94), r=0.012, seg=2))
    ys = 0.02                                                   # the worksurface's middle
    add(P, "Body", tray_top((0.6, 0.45, 0.052), (0.0, ys, 1.012 - 0.026), 0.03, 0.012, r=0.018))
    yb = ys + 0.225
    add(P, "TrimHandle", s.tube([(-0.24, yb - 0.03, 0.995), (-0.24, yb + 0.035, 1.0), (0.24, yb + 0.035, 1.0),
                                 (0.24, yb - 0.03, 0.995)], 0.011, res=1, smooth=False))
    # ---- the keyboard tray on its rails, the wrist rest, the mouse wing; the keyboard and mouse on it (spots)
    zt = 0.925
    for sx in (-1, 1):
        add(P, "AccentColumn", s.rbox((0.02, 0.34, 0.03), (sx * 0.27, -0.12, 0.952), r=0.005, seg=1))
    add(P, "AccentTray", s.rbox((0.62, 0.24, 0.014), (0.0, -0.21, zt), r=0.006, seg=2))
    add(P, "AccentTray", s.rbox((0.62, 0.012, 0.03), (0.0, -0.093, zt + 0.008), r=0.004, seg=1))       # its back lip
    add(P, "AccentWrist", s.rbox((0.62, 0.05, 0.022), (0.0, -0.33, zt + 0.006), r=0.01, seg=2))
    top_t = zt + 0.007
    keyboard.add("LooseGamekeyboard0", (-0.08, -0.21, top_t), yaw=0.0, light=False, mouse=0.0)
    add(P, "LooseMouse0", s.loft([(0.0, 0.029, 0.054, 2.6), (0.012, 0.031, 0.056, 2.5), (0.026, 0.027, 0.047, 2.3, 0, 0.004),
                                  (0.034, 0.016, 0.03, 2.2, 0, 0.008), (0.0365, 0.0, 0.0, 2, 0, 0.01)], seg=20,
                                 loc=(0.23, -0.22, top_t - 0.001)))
    # ---- the medication bin under the worksurface, between the tray and the column
    add(P, "AccentBin", s.rbox((0.4, 0.17, 0.2), (0.0, -0.025, 0.962 - 0.1), r=0.014, seg=2))
    add(P, "AccentBinFront", s.rbox((0.38, 0.016, 0.18), (0.0, -0.11, 0.86), r=0.01, seg=2))
    add(P, "TrimLock", s.rbox((0.06, 0.012, 0.08), (0.14, -0.12, 0.88), r=0.006, seg=1),
        s.rcyl(0.011, 0.014, (0.14, -0.126, 0.9), axis="Y", seg=12, r=0.003, bevel_seg=1))
    add(P, "AccentBin", s.rbox((0.16, 0.014, 0.02), (0.0, -0.121, 0.79), r=0.006, seg=1))            # the pull lip
    # ---- the monitor post, the VESA arm, the monitor
    add(P, "TrimPole", s.rbox((0.05, 0.05, 0.04), (0.0, yb - 0.05, 1.02), r=0.01, seg=1),
        s.rcyl(0.019, 0.24, (0.0, yb - 0.05, 1.0 + 0.12), seg=14, r=0.004, bevel_seg=1))
    add(P, "AccentColumn", s.rcyl(0.026, 0.04, (0.0, yb - 0.05, 1.235), seg=14, r=0.006, bevel_seg=1))
    add(P, "AccentColumn", s.rbox((0.04, 0.12, 0.03), (0.0, yb - 0.1, 1.25), r=0.01, seg=1))
    tilt = -8 * DEG
    my, mz = yb - 0.155, 1.31
    for bm, name in ((s.rbox((0.52, 0.03, 0.32), (0, 0, 0), r=0.008, seg=2), "AccentMonitor"),
                     (s.rbox((0.2, 0.03, 0.16), (0, 0.022, -0.02), r=0.015, seg=2), "AccentMonitor"),
                     (s.rbox((0.1, 0.04, 0.1), (0, 0.045, -0.02), r=0.008, seg=1), "AccentColumn"),
                     (s.rbox((0.49, 0.004, 0.28), (0, -0.0155, 0.008), r=0.002, seg=1), "Eye"),
                     (s.rbox((0.5, 0.006, 0.02), (0, -0.0145, -0.148), r=0.002, seg=1), "AccentBezel")):
        s.place(bm, rot=(tilt, 0, 0))
        s.place(bm, (0.0, my, mz))
        add(P, name, bm)
    # ---- the scanner holster on the right side, the scanner standing in it head up
    hx = 0.3
    add(P, "AccentHolster", s.rbox((0.03, 0.05, 0.04), (hx - 0.005, -0.05, 0.97), r=0.006, seg=1),
        s.lathe([(0.0, 0.9), (0.03, 0.9), (0.036, 0.93), (0.038, 0.98), (0.0, 0.98)], seg=12, loc=(hx + 0.035, -0.05, 0)))
    grip = s.rbox((0.032, 0.042, 0.13), (0, 0, 0.065), r=0.013, seg=2)
    head = s.rbox((0.05, 0.11, 0.055), (0, -0.035, 0.145), r=0.018, seg=2, taper=(1.0, 0.85))
    for bm in (grip, head):
        s.place(bm, rot=(-14 * DEG, 0, 0))
        s.place(bm, (hx + 0.035, -0.045, 0.92))
    add(P, "AccentScanner", grip, head)
    extra = []
    extra.append(shapebake.plate((0.06, 0.02), (0.06, yc + 0.155 - 0.0005, 0.34), "Y", r=0.004, proud=0.0005))
    shapebake.detail("charting_cart", extra, waves=0.0)
    import bpy
    kb = bpy.data.objects["LooseGamekeyboard0"]
    d = recentre(P, x=True)
    kb.data.transform(Matrix.Translation(d))
    return export("charting_cart", P)


MODELS = {
    "overbed_table": model_overbed_table,
    "crrt_machine": model_crrt_machine,
    "charting_cart": model_charting_cart,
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
