"""The eye clinic's imaging and diagnostics room modelled as the things it is made of (skill designed-model): the OCT
scanner on its motorised instrument table (oct_table), the retinal (fundus) camera on the same kind of table
(fundus_table) and the visual field analyzer, a perimeter bowl on its own table (visual_field_analyzer).
Brief: Logs/designed/specialty/brief.md (section 4).

How an ophthalmic instrument table is made: a pale grey steel foot plate under the operator's half, one telescoping
column (two stages, the lift motor inside) so the patient's knees go under the front, a frame under a white laminate top
with a softened edge, a small up/down hand switch under the top's edge. The patient sits at the front (-Y), the operator
at the back (+Y).

How the instruments on it are made: each stands on a pale grey sliding base with a joystick at the operator's side and a
chin rest frame (two brushed steel bars, a rubber chin cup and forehead rest) at the patient's side.
- The OCT is a tall rounded white moulded shell with cover seams, a satin-black face panel with the measuring lens toward
  the patient; its monitor rides on a post and arm clamped to the table's back edge, facing the operator.
- The fundus camera is darker: a dark grey housing with a flash hump on top, a big satin-black lens barrel (a grey focus
  ring, a rubber grip, the front lens) pointing at the chin rest, a camera body with its own little screen on the back,
  and a small tilted screen on a stand over the housing.
- The perimeter is a big white hemispherical bowl (0.6 m opening, a rolled rim, the fixation light at its back) seated
  in a white plinth with the projector housing behind it, a two-cup chin rest and a forehead pad at the bowl's mouth, a
  patient response button on its cord lying on the table, and the operator's screen on a post at its side.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_eye_diagnostics.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=oct_table,fundus_table,visual_field_analyzer bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material: off-white
moulded plastic), Accent…/Trim… (another real material: pale grey plastic, satin-black housings, steel, rubber, glass,
the white table top). Nothing in these models opens.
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
from rooms2_work import revolve, rod  # noqa: E402

DEG = math.pi / 180
TOP = 0.75                                                 # the instrument tables' top surface


def turned(bms, rot, loc):
    """Rotate shapes built about the origin (Euler XYZ) and move them to loc."""
    for b in bms:
        s.place(b, rot=rot)
        s.place(b, loc)
    return bms


# --------------------------------------------------------------------------- shared pieces

def instrument_table(P, extra, w=1.0, d=0.5, col_y=0.1):
    """The motorised instrument table, its top surface at TOP: foot plate, two-stage column toward the operator (+Y),
    a frame under the white top, the up/down hand switch under the top's +X back corner."""
    add(P, "AccentBase", s.rbox((0.6, 0.4, 0.035), (0.0, col_y, 0.0175), r=0.012, seg=2, taper=(0.97, 0.95)))
    low = s.rbox((0.18, 0.14, 0.37), (0.0, col_y, 0.215), r=0.02, seg=2, vertical_only=True)
    up = s.rbox((0.15, 0.11, 0.37), (0.0, col_y, 0.54), r=0.018, seg=2, vertical_only=True)
    add(P, "Body", low, up)
    add(P, "Body", s.rbox((w * 0.56, d * 0.6, 0.03), (0.0, col_y * 0.4, TOP - 0.028), r=0.008, seg=1))
    add(P, "TrimTop", s.rbox((w, d, 0.03), (0.0, 0.0, TOP - 0.015), r=0.012, seg=2))
    hx, hy = w * 0.34, d / 2 - 0.04
    add(P, "AccentJoint", s.rbox((0.07, 0.035, 0.025), (hx, hy, TOP - 0.042), r=0.008, seg=1))
    extra += shapebake.rivets([(hx - 0.01 + 0.02 * k, hy, TOP - 0.0547) for k in range(2)], "-Z", r=0.006, h=0.0008)
    # baked: the column's stage seam screws and a vent on the lower stage's back
    extra.append(shapebake.plate((0.1, 0.12), (0.0, col_y + 0.07, 0.2), "Y", r=0.004, proud=0.0005))


def sliding_base(P, extra, dx, colour="AccentDevice"):
    """The instrument's sliding base on the table (0.36 x 0.48, top at TOP + 0.06) with the joystick at its back."""
    add(P, colour, s.rbox((0.36, 0.48, 0.062), (dx, 0.0, TOP + 0.028), r=0.014, seg=2))
    add(P, "AccentInstrument", rod((dx + 0.1, 0.215, TOP + 0.055), (dx + 0.1, 0.215, TOP + 0.13), 0.008, seg=8),
        s.rcyl(0.02, 0.012, (dx + 0.1, 0.215, TOP + 0.062), seg=12, r=0.003, bevel_seg=1))
    add(P, "AccentRubber", s.ball(0.017, (dx + 0.1, 0.215, TOP + 0.141), seg=10))
    # baked: the operator's push buttons beside the joystick
    extra += shapebake.rivets([(dx - 0.02 - 0.03 * k, 0.215, TOP + 0.0593) for k in range(3)], "Z", r=0.008, h=0.0009)


def chin_rest(P, dx, by, z0, z1, chin, clamp=False):
    """The chin rest frame on the patient's side at y = by: two steel bars from z0 to z1, a top rail and a cross bar,
    the rubber forehead rest under the rail and the chin cup at height chin; clamp: the bars stand in a pale grey clamp
    on the table top's front edge (by just inside it), clear of the instrument."""
    if clamp:
        add(P, "AccentDevice", s.rbox((0.27, 0.045, 0.05), (dx, by - 0.004, TOP - 0.012), r=0.01, seg=1))
    for sx in (-1, 1):
        add(P, "AccentSteel", rod((dx + sx * 0.11, by, z0), (dx + sx * 0.11, by, z1), 0.008, seg=8))
    add(P, "AccentSteel", rod((dx - 0.118, by, z1 - 0.008), (dx + 0.118, by, z1 - 0.008), 0.008, seg=8),
        rod((dx - 0.118, by, chin - 0.07), (dx + 0.118, by, chin - 0.07), 0.007, seg=8))
    add(P, "AccentRubber", s.rbox((0.23, 0.026, 0.032), (dx, by - 0.006, z1 - 0.05), r=0.01, seg=1),
        s.rbox((0.085, 0.06, 0.026), (dx, by - 0.012, chin), r=0.011, seg=2))
    add(P, "AccentDevice", s.rbox((0.05, 0.03, 0.08), (dx, by - 0.004, chin - 0.045), r=0.008, seg=1))


# --------------------------------------------------------------------------- the OCT

def model_oct_table():
    """OCT scanner on its motorised instrument table: top 1.0 x 0.5 at 0.75, the scanner at the -X end, the monitor on
    an arm behind the top's back edge facing the operator (+Y).

    The real thing: a pale grey sliding base 0.36 x 0.48 with the joystick at the back; a dark neck; the scanner — a
    pale grey skirt under a rounded off-white moulded head 0.31 x 0.35 x 0.38 high, its front shoulder swept back, a
    cover seam round it, a satin-black face panel with the short objective barrel (dark glass in a rubber ring) toward
    the patient at eye height ~1.09; the chin rest frame clamped to the top's front edge, clear of it; a 20" monitor in a black housing on a steel post and arm clamped to
    the table's back edge.

    What reads at 5 m: the white slab of the table on one column, the pale rounded scanner head with its black face at
    one end, the black monitor standing up behind.

    Loot: the free +X end of the top (top at 0.75), a clear 0.3 x 0.3 patch."""
    P = parts("Body", "TrimTop", "AccentBase", "AccentDevice", "AccentInstrument", "AccentJoint", "AccentLens",
              "AccentScreen", "AccentSteel", "AccentRubber")
    extra = []
    instrument_table(P, extra)
    dx = -0.27
    sliding_base(P, extra, dx)
    add(P, "AccentJoint", s.rbox((0.18, 0.22, 0.05), (dx, 0.0, TOP + 0.08), r=0.012, seg=1))
    oy = 0.02                                              # the head sits back on its base, the face clear of the chin rest
    add(P, "AccentDevice", s.loft([(0.0, 0.158, 0.178, 4.5), (0.075, 0.162, 0.182, 4.5)], seg=28,
                                  loc=(dx, oy, TOP + 0.09), round_caps=0.012))
    shell = s.loft([(0.0, 0.155, 0.174, 4.5), (0.24, 0.155, 0.174, 4.5), (0.3, 0.148, 0.15, 4.0, 0, 0.026),
                    (0.355, 0.13, 0.112, 3.6, 0, 0.062), (0.38, 0.105, 0.085, 3.2, 0, 0.08)],
                   seg=28, loc=(dx, oy, TOP + 0.15), round_caps=0.02)
    s.groove(shell, "Z", TOP + 0.4, 0.006, 0.003)
    add(P, "Body", shell)
    # the face toward the patient: a satin-black panel, the objective barrel with its rubber ring and lens, the
    # fixation window
    add(P, "AccentInstrument", s.rbox((0.2, 0.03, 0.17), (dx, -0.148, 1.08), r=0.014, seg=2),
        s.rcyl(0.05, 0.05, (dx, -0.185, 1.09), axis="Y", seg=20, r=0.006, bevel_seg=1))
    add(P, "AccentRubber", s.rcyl(0.054, 0.012, (dx, -0.206, 1.09), axis="Y", seg=20, r=0.003, bevel_seg=1))
    add(P, "AccentLens", s.rcyl(0.036, 0.01, (dx, -0.212, 1.09), axis="Y", seg=20, r=0.002, bevel_seg=1),
        s.rcyl(0.01, 0.006, (dx + 0.072, -0.164, 1.13), axis="Y", seg=10, r=0.001, bevel_seg=1))
    # baked: a vent on the shell's side, screws of the cover seams
    extra.append(shapebake.plate((0.12, 0.08), (dx + 0.155, oy, TOP + 0.28), "X", r=0.004, proud=0.0005))
    extra += shapebake.rivets([(dx - 0.07, oy + 0.168, TOP + z) for z in (0.2, 0.36)], "Y", r=0.005, h=0.0008)
    chin_rest(P, dx, -0.245, TOP - 0.02, 1.25, 0.98, clamp=True)
    # the monitor: a clamp on the table's back edge, a steel post, a hub, an arm, the housing facing the operator
    mx = -0.03
    add(P, "AccentJoint", s.rbox((0.07, 0.06, 0.07), (mx, 0.255, TOP - 0.02), r=0.01, seg=1))
    add(P, "AccentSteel", s.rcyl(0.015, 0.34, (mx, 0.265, TOP + 0.165), seg=12, r=0.003, bevel_seg=1))
    add(P, "AccentJoint", s.rcyl(0.024, 0.05, (mx, 0.265, 1.08), seg=12, r=0.005, bevel_seg=1))
    add(P, "Body", beam(Vector((mx, 0.265, 1.08)), Vector((mx + 0.06, 0.40, 1.08)), 0.04, 0.03, r=0.01, seg=1))
    add(P, "AccentJoint", s.rbox((0.08, 0.06, 0.08), (mx + 0.06, 0.41, 1.12), r=0.01, seg=1))
    housing = [s.rbox((0.42, 0.035, 0.27), (0, 0, 0), r=0.012, seg=2)]
    screen = [s.rbox((0.39, 0.006, 0.235), (0, 0.0175, 0.008), r=0.003, seg=1)]
    mon = (mx + 0.06, 0.445, 1.15)
    add(P, "AccentInstrument", *turned(housing, (10 * DEG, 0, 0), mon))
    add(P, "AccentScreen", *turned(screen, (10 * DEG, 0, 0), mon))

    centre_footprint(P, extra)
    shapebake.detail("oct_table", extra, waves=0.0, wavy=())
    return export("oct_table", P)


# --------------------------------------------------------------------------- the fundus camera

def model_fundus_table():
    """Retinal (fundus) camera on its motorised instrument table: top 1.0 x 0.5 at 0.75, the camera at the -X end.

    The real thing: the same table and pale grey sliding base with the joystick; a broad dark pillar; the optical
    housing (dark grey, 0.28 x 0.28 x 0.25) with a flash hump on top and a seam round it; the big stepped lens barrel
    pointing at the chin rest — a satin-black collar, the barrel (Ø 14 cm), a pale grey focus ring, a narrower nose,
    a rubber grip, the front lens; at the back the camera body (satin black, a grip, a viewfinder bump) with its small
    screen facing the operator; the chin rest clamped to the top's front edge.

    What reads at 5 m: the white table with a dark block on it and a fat black tube aimed at the chin rest — darker and
    lower than the OCT, a lens barrel instead of a white shell.

    Loot: the free +X end of the top (top at 0.75), a clear 0.3 x 0.3 patch."""
    P = parts("Body", "TrimTop", "AccentBase", "AccentDevice", "AccentHousing", "AccentInstrument", "AccentCamera",
              "AccentDial", "AccentJoint", "AccentLens", "AccentScreen", "AccentSteel", "AccentRubber")
    extra = []
    instrument_table(P, extra)
    dx = -0.27
    sliding_base(P, extra, dx)
    add(P, "AccentJoint", s.rbox((0.2, 0.22, 0.17), (dx, 0.07, TOP + 0.135), r=0.04, seg=2, vertical_only=True))
    body = s.rbox((0.28, 0.28, 0.25), (dx, 0.07, 1.075), r=0.04, seg=3)
    s.groove(body, "Y", 0.02, 0.006, 0.003)
    add(P, "AccentHousing", body)
    add(P, "AccentHousing", s.rbox((0.17, 0.2, 0.08), (dx, 0.08, 1.2), r=0.03, seg=2, taper=(0.85, 0.9)))
    # the lens barrel toward the patient (-Y): collar, barrel, focus ring, rubber grip, front lens
    add(P, "AccentInstrument", s.rcyl(0.08, 0.05, (dx, -0.085, 1.1), axis="Y", seg=24, r=0.008, bevel_seg=1),
        s.rcyl(0.068, 0.07, (dx, -0.14, 1.1), axis="Y", seg=24, r=0.006, bevel_seg=1),
        s.rcyl(0.058, 0.04, (dx, -0.19, 1.1), axis="Y", seg=24, r=0.005, bevel_seg=1))
    add(P, "AccentDial", s.rcyl(0.073, 0.014, (dx, -0.125, 1.1), axis="Y", seg=24, r=0.003, bevel_seg=1))
    add(P, "AccentRubber", s.rcyl(0.062, 0.02, (dx, -0.205, 1.1), axis="Y", seg=24, r=0.006, bevel_seg=1))
    add(P, "AccentLens", s.rcyl(0.042, 0.01, (dx, -0.218, 1.1), axis="Y", seg=20, r=0.002, bevel_seg=1))
    extra += shapebake.rivets([(dx + 0.074 * math.cos(a * DEG), -0.1103, 1.1 + 0.074 * math.sin(a * DEG))
                               for a in range(15, 360, 30)], "-Y", r=0.003, h=0.0006)
    # the camera body at the back, its screen toward the operator
    add(P, "AccentCamera", s.rbox((0.16, 0.08, 0.12), (dx, 0.245, 1.08), r=0.014, seg=2),
        s.rbox((0.036, 0.075, 0.11), (dx + 0.09, 0.248, 1.075), r=0.014, seg=2),
        s.rbox((0.055, 0.055, 0.035), (dx, 0.24, 1.15), r=0.01, seg=1))
    add(P, "AccentScreen", s.rbox((0.1, 0.006, 0.07), (dx - 0.015, 0.2865, 1.075), r=0.003, seg=1))
    extra += shapebake.rivets([(dx + 0.052, 0.2853, 1.05 + 0.025 * k) for k in range(2)], "Y", r=0.006, h=0.0008)
    # baked: vents on the housing's sides
    for sx in (-1, 1):
        extra.append(shapebake.plate((0.14, 0.08), (dx + sx * 0.14, 0.08, 1.06), "X" if sx > 0 else "-X", r=0.004,
                                     proud=0.0005))
    chin_rest(P, dx, -0.245, TOP - 0.02, 1.27, 1.0, clamp=True)

    centre_footprint(P, extra)
    shapebake.detail("fundus_table", extra, waves=0.0, wavy=())
    return export("fundus_table", P)


# --------------------------------------------------------------------------- the visual field analyzer

def bowl_shell(ro=0.322, ri=0.30, lip=0.342, back=8.0, seg=32):
    """A hemispherical bowl with a rolled rim, its mouth at z = 0 opening toward +Z, its back toward -Z; a small hole
    at the back (for the fixation light housing). A closed (r, z) loop revolved about Z."""
    loop = []
    for k in range(8):                                     # the outer sphere, from the back to the rim
        t = (back + (84.0 - back) * k / 7) * DEG
        loop.append((ro * math.sin(t), -ro * math.cos(t)))
    loop += [(lip - 0.004, -0.034), (lip, -0.028), (lip, -0.006), (lip - 0.006, 0.0), (ri + 0.006, 0.0),
             (ri, -0.006)]
    for k in range(8):                                     # the inner sphere, from the rim back
        t = (86.0 - (86.0 - back) * k / 7) * DEG
        loop.append((ri * math.sin(t), -ri * math.cos(t)))
    return revolve(loop, seg=seg)


def model_visual_field_analyzer():
    """Visual field analyzer (a projection perimeter) on its own motorised table: top 0.9 x 0.66 at 0.75, height ~1.48.

    The real thing: a white plinth on the table holding a big white hemispherical bowl (Ø 0.6 m opening, a rolled rim)
    facing the patient, a cradle cover round its lower back joining it to the plinth and the projector
    housing behind it with a vent; at the bowl's back the
    fixation light; at its mouth a two-cup chin rest on a post from the plinth's front and a forehead pad on a strap
    from the rim's top; the patient response button on its cord lying on the table at the -X front; the operator's
    screen (satin black housing) on a post at the plinth's +X side, turned toward the operator behind and to the side.

    What reads at 5 m: the huge white dish standing on its edge on a table, its dark hollow eye in the middle.

    Loot: none planned (the brief asks for none); the free table top is 0.75."""
    P = parts("Body", "TrimTop", "AccentBase", "AccentDevice", "AccentInstrument", "AccentJoint", "AccentLens",
              "AccentScreen", "AccentSteel", "AccentRubber")
    extra = []
    instrument_table(P, extra, w=0.9, d=0.66, col_y=0.12)
    # the plinth, the saddle, the projector housing
    add(P, "Body", s.rbox((0.62, 0.52, 0.075), (0.0, 0.02, TOP + 0.035), r=0.025, seg=2))
    my, cz = -0.22, 1.13                                   # the bowl's mouth plane and centre height
    proj = s.rbox((0.4, 0.2, 0.36), (0.0, 0.19, 1.0), r=0.04, seg=2, taper=(0.9, 0.92))
    s.groove(proj, "Y", 0.2, 0.006, 0.003)
    add(P, "Body", proj)
    extra.append(shapebake.plate((0.24, 0.12), (0.0, 0.27, 1.02), "Y", r=0.004, proud=0.0005))
    # the bowl, its fixation light housing through the back
    bowl = bowl_shell()
    s.place(bowl, rot=(90 * DEG, 0, 0))
    s.place(bowl, (0.0, my, cz))
    add(P, "Body", bowl)
    # the cradle: a thick cover round the bowl's lower back, down into the plinth and back into the housing
    loop = [(0.352 * math.sin(a * DEG), -0.352 * math.cos(a * DEG)) for a in (12, 26, 40, 54, 66)]
    loop += [(0.318 * math.sin(a * DEG), -0.318 * math.cos(a * DEG)) for a in (66, 54, 40, 26, 12)]
    cradle = revolve(loop, seg=16, a0=190 * DEG, a1=350 * DEG)
    s.place(cradle, rot=(90 * DEG, 0, 0))
    s.place(cradle, (0.0, my, cz))
    add(P, "Body", cradle)
    add(P, "AccentDevice", s.rcyl(0.055, 0.06, (0.0, my + 0.315, cz), axis="Y", seg=16, r=0.006, bevel_seg=1))
    add(P, "AccentLens", s.rcyl(0.009, 0.01, (0.0, my + 0.287, cz), axis="Y", seg=10, r=0.001, bevel_seg=1))
    # the chin rest: a post from the plinth's front, a plate, two chin cups; the forehead pad on a strap from the rim
    add(P, "AccentDevice", s.rbox((0.05, 0.04, 0.215), (0.0, -0.255, 0.9075), r=0.01, seg=1),
        s.rbox((0.17, 0.075, 0.022), (0.0, -0.265, 1.015), r=0.008, seg=1),
        s.rbox((0.04, 0.016, 0.2), (0.0, my - 0.002, 1.38), r=0.006, seg=1))
    add(P, "AccentRubber", s.rbox((0.058, 0.05, 0.02), (-0.04, -0.267, 1.031), r=0.008, seg=1),
        s.rbox((0.058, 0.05, 0.02), (0.04, -0.267, 1.031), r=0.008, seg=1),
        s.rbox((0.11, 0.032, 0.036), (0.0, my - 0.016, 1.285), r=0.012, seg=1))
    # the response button on its cord, lying on the table at the -X front
    add(P, "AccentInstrument", s.rcyl(0.018, 0.1, (-0.335, -0.26, TOP + 0.016), axis="X", seg=12, r=0.006,
                                      bevel_seg=1))
    add(P, "AccentDevice", s.rcyl(0.009, 0.01, (-0.36, -0.26, TOP + 0.034), seg=10, r=0.002, bevel_seg=1))
    add(P, "AccentRubber", s.tube([(-0.29, -0.26, TOP + 0.016), (-0.26, -0.21, TOP + 0.02), (-0.29, -0.13, TOP + 0.03),
                                   (-0.302, -0.08, TOP + 0.05)], 0.0045, res=1, segments_per=3))
    # the operator's screen on a post at the plinth's +X side
    add(P, "AccentJoint", s.rbox((0.06, 0.05, 0.05), (0.325, 0.13, TOP + 0.07), r=0.01, seg=1))
    add(P, "AccentSteel", s.rcyl(0.012, 0.3, (0.34, 0.13, TOP + 0.22), seg=10, r=0.003, bevel_seg=1))
    add(P, "AccentJoint", s.rcyl(0.02, 0.05, (0.34, 0.13, 1.12), seg=10, r=0.004, bevel_seg=1))
    housing = [s.rbox((0.32, 0.03, 0.23), (0, 0, 0), r=0.01, seg=2)]
    screen = [s.rbox((0.295, 0.006, 0.205), (0, 0.0155, 0.0), r=0.003, seg=1)]
    add(P, "AccentInstrument", *turned(housing, (12 * DEG, 0, -50 * DEG), (0.34, 0.17, 1.2)))
    add(P, "AccentScreen", *turned(screen, (12 * DEG, 0, -50 * DEG), (0.34, 0.17, 1.2)))

    centre_footprint(P, extra)
    shapebake.detail("visual_field_analyzer", extra, waves=0.0, wavy=())
    return export("visual_field_analyzer", P)


MODELS = {
    "oct_table": model_oct_table,
    "fundus_table": model_fundus_table,
    "visual_field_analyzer": model_visual_field_analyzer,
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
