"""The hospital's ward and corridor pieces modelled as the things they are (skill designed-model): the patient
stretcher (PropKind.Gurney), the ward's nurse station counter (NurseStationDesk), the waiting room's beam seating
(WaitingSeats) and the drip stand (IvStand). They match the ward bed (hospital_ward_bed.hospital_bed): white powder-coated
frames, dark moulded plastic under them, a blue wipe-clean mattress and pale cloth on it, bright steel tube.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_ward.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=gurney,nurse_station,waiting_seats,iv_stand bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material),
Accent… / Trim… (a part of another real material has a name of its own for AssetBuilder.Surfaces.PartSurfaces),
Eye (screen glass). Only the nurse station's pedestal moves: its drawers open on the nurses' side, the model's back
(BodyDrawer0..2, AccentPullDrawer{n} rides on drawer n; the prefab needs Storage.OpensBack); its keyboards are spots
(LooseGamekeyboard{n}: Items.PropSpots), not geometry it keeps. These models used to be made by hospital.py (gurney,
nurse station, waiting seats) and rooms2_body.py (drip stand).
"""
import math
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import keyboard  # noqa: E402
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from home_beds import bend_y, cuts, drape, pillow  # noqa: E402
from office_tables import monitor  # noqa: E402
from rooms2_work import orient, prism, rod  # noqa: E402
from office_seating import fillet  # noqa: E402
from upholstery import Soft  # noqa: E402

DEG = math.pi / 180
CLOTH = ("AccentSheet", "AccentMattress", "Body")   # soft parts: smooth shading all over (Body only on the seats)


def bent(corners, radius, r, n=4):
    """A bent steel tube through corners, each elbow rounded with the given bend radius (straight runs, no Bezier
    overshoot), tube radius r."""
    return s.tube([tuple(q) for q in fillet(corners, radius, n=n)], r, res=1, smooth=False)


def leg(p0, p1, r0, r1, seg=10):
    """A straight bar tapering from r0 at p0 to r1 at p1, its ends softly rounded (a cast stand's leg)."""
    import bmesh
    length = (Vector(p1) - Vector(p0)).length
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r0, radius2=r1, depth=length)
    s.bevel_edges(bm, 0.003, 1, angle=50)
    bmesh.ops.translate(bm, vec=Vector((0, 0, length / 2)), verts=bm.verts)
    return orient(bm, p0, p1)


def export(filename, parts, soft=()):
    """The parts (name → shapes) as objects (with whatever is already in the scene: keyboards), meshfix (furniture
    stands on the floor), the bounding box in Unity terms, then the FBX into <root>/Props/."""
    import bpy
    for name, bms in parts.items():
        if bms:
            s.part(name, bms, sharp_angle=89.0 if name in soft else 35.0)
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    lo, hi, tris = Vector((1e9,) * 3), Vector((-1e9,) * 3), 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo, hi = Vector(map(min, lo, w)), Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: blender x {lo.x:.3f}..{hi.x:.3f} y {lo.y:.3f}..{hi.y:.3f} z {lo.z:.3f}..{hi.z:.3f}"
          f"  unity z {-hi.y:.3f}..{-lo.y:.3f}  tris~{tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- the stretcher

def stretcher_castor(out, hub, x, y, r=0.1, w=0.05, z_top=0.245):
    """A 200 mm transport castor: a grey rubber tyre on a hub, a dark moulded hood over its top on two fork cheeks, the
    swivel stem up into the base. The wheel trails 3 cm toward the middle of the stretcher, as a castor does."""
    wy = y - math.copysign(0.03, y)
    out.append(s.rcyl(r, w, (x, wy, r), axis="X", seg=16, r=0.014, bevel_seg=1))
    hub.append(s.rcyl(r * 0.42, w + 0.012, (x, wy, r), axis="X", seg=8, r=0.003, bevel_seg=1))
    for sx in (-1, 1):                                                  # the fork's cheeks, past the hub
        out.append(s.rbox((0.01, r * 0.9, r * 1.2), (x + sx * (w / 2 + 0.011), wy + math.copysign(0.012, y), r * 1.45),
                          r=0.004, seg=1))
    out.append(s.rbox((w + 0.034, r * 1.25, 0.05), (x, (wy + y) / 2, 2 * r + 0.012), r=0.018, seg=1))   # the hood
    out.append(s.rcyl(0.022, z_top - 2 * r - 0.02, (x, y, (z_top + 2 * r + 0.02) / 2 + 0.003), seg=10, r=0.004,
                      bevel_seg=1))                                    # the swivel stem


def model_gurney():
    """Patient transport stretcher 0.76 x 2.0 (the footprint as before; the head at +Y). How it is made: a long dark
    moulded base shroud — its top a recessed tray, a grey rubber bumper strip round its foot — on four 200 mm castors
    with hoods, brake-and-steer pedal bars across both ends; two lift columns in rubber bellows; a white moulded litter
    (a shallow tray with a rounded rim and a parting line round its sides, rubber bumper rollers at its corners) whose
    backrest is raised 30° on a gas strut; a 9 cm blue vinyl mattress with a piped seam, bending with the backrest, a
    pale sheet over its legs and a pillow; two collapsible side rails (a bright steel loop with a mid bar on pivot
    blocks), a U push handle with a dark grip at the head, a telescopic drip pole in the head corner's bumper with a
    bag on its ram's-horn hook and a line over the rail.

    What reads at 3–5 m: the dark heavy base and the light litter floating over it on the bellows, the blue mattress
    rising at the head with the pale sheet and pillow, the bright rail loops, the pole and bag over the head, the
    castor hoods and the pedals at the ends."""
    P = {k: [] for k in ("Body", "AccentBase", "AccentBumper", "AccentCastor", "AccentPedal", "AccentBellows",
                         "AccentMattress", "AccentSheet", "AccentGrip", "TrimRail", "TrimBag")}
    th = 30 * DEG
    # ---- the base: castors, the shroud with its recessed top, a bumper strip round its foot, pedal bars
    for sx in (-1, 1):
        for sy in (-1, 1):
            stretcher_castor(P["AccentCastor"], P["TrimRail"], sx * 0.21, sy * 0.76)
    shroud = s.rbox((0.6, 1.84, 0.15), (0, 0, 0.295), r=0.05, seg=3, taper=(0.9, 0.95))
    s.inset_faces(shroud, s.facing((0, 0, 1), min_area=0.3, tol=0.95), thickness=0.045, depth=-0.014)
    P["AccentBase"].append(shroud)
    P["AccentBumper"].append(s.rbox((0.62, 1.86, 0.035), (0, 0, 0.243), r=0.017, seg=1))
    for sy in (-1, 1):
        y = sy * 0.945
        for sx in (-1, 1):                                              # brackets down from the shroud's ends
            P["AccentBase"].append(s.rbox((0.03, 0.07, 0.09), (sx * 0.22, sy * 0.905, 0.205), r=0.008, seg=1))
        P["TrimRail"].append(s.rcyl(0.012, 0.47, (0, y, 0.175), axis="X", seg=10, r=0.003, bevel_seg=1))
        for sx in (-1, 1):
            P["AccentPedal"].append(s.rbox((0.11, 0.085, 0.024), (sx * 0.15, sy * 0.968, 0.172), r=0.009, seg=1,
                                           rot=(sy * 10 * DEG, 0, 0)))
    # ---- the lift columns in their bellows, a plate under the litter on each
    for y in (-0.45, 0.45):
        prof = [(0.0, 0.345), (0.082, 0.345)]
        for k in range(12):
            prof.append((0.088 if k % 2 == 0 else 0.075, 0.362 + k * 0.018))
        prof += [(0.078, 0.565), (0.0, 0.565)]
        P["AccentBellows"].append(s.lathe(prof, seg=14, loc=(0, y, 0)))
        P["Body"].append(s.rbox((0.22, 0.17, 0.02), (0, y, 0.57), r=0.006, seg=1))
    # ---- the litter: a moulded tray with a rim, a parting line round its sides, bumper rollers at the corners
    litter = s.rbox((0.70, 1.96, 0.08), (0, 0, 0.615), r=0.026, seg=2)
    s.groove(litter, "Z", 0.6, 0.007, 0.004)
    s.inset_faces(litter, s.facing((0, 0, 1), min_area=0.5, tol=0.95), thickness=0.034, depth=-0.03)
    P["Body"].append(litter)
    for sx in (-1, 1):
        for sy in (-1, 1):
            P["AccentBumper"].append(s.rcyl(0.034, 0.07, (sx * 0.33, sy * 0.955, 0.612), seg=14, r=0.008, bevel_seg=1))
    # the backrest panel raised on its hinge, a gas strut under it
    hinge_y, deck_z = 0.2, 0.625
    back = s.rbox((0.6, 0.7, 0.014), (0, hinge_y + 0.36, deck_z - 0.007), r=0.005, seg=1)
    P["Body"].append(bend_y(back, hinge_y, deck_z - 0.014, th, blend=0.001))
    top = Vector((0, hinge_y + 0.42 * math.cos(th), deck_z - 0.014 + 0.42 * math.sin(th)))
    P["TrimRail"].append(rod((0, 0.5, deck_z - 0.02), tuple(top), 0.011, seg=10))
    # ---- the mattress: 9 cm in blue vinyl with a piped seam round its middle, bending with the backrest
    mat_h = 0.09
    mat_top = deck_z + mat_h
    mattress = s.rbox((0.62, 1.86, mat_h), (0, 0, deck_z + mat_h / 2 - 0.003), r=0.04, seg=3)
    s.groove(mattress, "Z", deck_z + mat_h / 2, 0.006, 0.003)
    cuts(mattress, "Y", [hinge_y + 0.01 + 0.03 * k for k in range(5)] + [-0.6, -0.2, 0.55])
    P["AccentMattress"].append(bend_y(mattress, hinge_y, deck_z, th))
    # ---- the sheet over the legs, a pillow on the backrest
    r_m = 0.04
    A, zc = 0.31 - r_m, mat_top - r_m
    P["AccentSheet"].append(drape(A, zc, r_m + 0.004 + 0.008, -0.93 + r_m, 0.16, hang=0.015, hang_foot=0.0,
                                  thick=0.006, puff=0.006, flat=(5, 5), bend=2, fall=1, flare=0.08, pleat=0.005,
                                  wrinkle=0.004, seed=0.7))
    pil = pillow((0.5, 0.34, 0.04), (0, hinge_y + 0.47, mat_top + 0.022), (0, 0, 0), puff=0.035, dent=0.012)
    P["AccentSheet"].append(bend_y(pil, hinge_y, deck_z, th, blend=0.001))
    # ---- the side rails: a steel loop on two pivot blocks, a mid bar, each side
    for sx in (-1, 1):
        x = sx * 0.372
        P["TrimRail"].append(bent([(x, -0.52, 0.62), (x, -0.52, 0.97), (x, 0.52, 0.97), (x, 0.52, 0.62)], 0.09,
                                  0.0125))
        P["TrimRail"].append(rod((x, -0.505, 0.8), (x, 0.505, 0.8), 0.009, seg=8))
        for y in (-0.52, 0.52):
            P["Body"].append(s.rbox((0.04, 0.07, 0.055), (sx * 0.356, y, 0.622), r=0.01, seg=1))
    # ---- the push handle at the head with its grip
    P["TrimRail"].append(bent([(-0.25, 0.952, 0.6), (-0.25, 0.985, 0.78), (-0.25, 1.0, 0.965), (0.25, 1.0, 0.965),
                               (0.25, 0.985, 0.78), (0.25, 0.952, 0.6)], 0.07, 0.014))
    P["AccentGrip"].append(s.rcyl(0.021, 0.27, (0, 1.0, 0.965), axis="X", seg=14, r=0.006, bevel_seg=1))
    # ---- the drip pole in the head corner's bumper: lower tube, a collar, upper tube, two ram's-horn hooks, a bag
    px, py = -0.33, 0.955
    P["TrimRail"].append(s.rcyl(0.0125, 0.82, (px, py, 0.6 + 0.41), seg=12, r=0.003, bevel_seg=1))
    # its socket on the litter's corner: a steel sleeve standing on the rim with a lip, a black thumbscrew in its side
    P["TrimRail"].append(s.rcyl(0.021, 0.11, (px, py, 0.65 + 0.055), seg=14, r=0.003, bevel_seg=1))
    P["TrimRail"].append(s.rcyl(0.026, 0.012, (px, py, 0.756), seg=14, r=0.003, bevel_seg=1))
    P["AccentGrip"].append(s.rcyl(0.004, 0.03, (px - 0.03, py, 0.72), axis="X", seg=8, r=0.001, bevel_seg=1))
    P["AccentGrip"].append(s.rcyl(0.012, 0.012, (px - 0.047, py, 0.72), axis="X", seg=10, r=0.003, bevel_seg=1))
    P["AccentGrip"].append(s.rcyl(0.02, 0.045, (px, py, 1.42), seg=14, r=0.005, bevel_seg=1))
    P["TrimRail"].append(s.rcyl(0.009, 0.52, (px, py, 1.42 + 0.26), seg=10, r=0.002, bevel_seg=1))
    P["TrimRail"].append(s.ball(0.013, (px, py, 1.94), seg=12))
    for sx in (-1, 1):
        P["TrimRail"].append(s.tube([(px, py, 1.935), (px + sx * 0.04, py, 1.925), (px + sx * 0.07, py, 1.93),
                                     (px + sx * 0.08, py, 1.96)], 0.0055, res=1, segments_per=4))
    bx = px + 0.07
    P["TrimBag"].append(s.rbox((0.03, 0.006, 0.05), (bx, py, 1.905), r=0.003, seg=1))   # the hanging tab on the hook
    P["TrimBag"].append(s.loft([(1.6, 0.03, 0.008, 2.5, bx, py), (1.63, 0.058, 0.018, 3.0, bx, py),
                                (1.8, 0.062, 0.02, 3.5, bx, py), (1.88, 0.046, 0.01, 3.0, bx, py)], seg=16,
                               round_caps=0.006))
    P["TrimBag"].append(s.rcyl(0.011, 0.07, (bx, py, 1.57), seg=12, r=0.003, bevel_seg=1))   # the drip chamber
    P["TrimBag"].append(s.tube([(bx, py, 1.54), (bx - 0.02, py - 0.06, 1.3), (-0.33, 0.6, 1.06), (-0.372, 0.35, 0.98),
                                (-0.385, 0.2, 0.86)], 0.0035, res=1, segments_per=4))
    # baked only: the pivot blocks' screws, the pedals' tread
    extra = []
    for sx in (-1, 1):
        extra += shapebake.rivets([(sx * 0.3762, y, 0.622) for y in (-0.535, -0.505, 0.505, 0.535)], "X" if sx > 0 else "-X",
                                  r=0.004, h=0.0008)
    shapebake.detail("gurney", extra, waves=0.001, wavy=("AccentSheet",))
    return export("gurney", P, soft=("AccentSheet", "AccentMattress"))


# --------------------------------------------------------------------------- the nurse station

def model_nurse_station():
    """Ward nurse station counter 3.0 x 1.0 (the footprint as before; the corridor at -Y, the nurses at +Y: their two
    chairs stand 0.95 behind it and a thing lies on the work top at y 0.1, 0.78 — Furnisher.StationCounter). How it is
    made: a transaction counter of laminate boards — a pale wood-look front in three fields with dark reveals under a
    teal band, a dark plinth set 3 cm back, 40 mm end panels standing 1 cm proud — with a pale solid-surface ledge at
    1.07..1.10 overhanging the front 7 cm; at +X a lowered accessible section (ledge at 0.85, behind a recessed divider);
    behind it a pale grey work top at 0.76 on the end panels, a mid gable and a three-drawer pedestal, a white riser
    up to the ledge; two monitors and keyboards facing the nurses, a desk phone, a row of binders against the riser.
    The pedestal is a hollow carcass and its three drawers open towards the nurses — the model's back, Blender +Y
    (BodyDrawer0 bottom .. 2 top, a box behind each front; AccentPullDrawer{n} rides on drawer n: the prefab needs
    Storage.OpensBack). The keyboards are spots (LooseGamekeyboard0/1: Items.PropSpots), not geometry it keeps.

    What reads at 3–5 m: the long counter with its bright ledge and the deep shadow under it, the step down to the
    low section, the teal band over the warm front and the reveals splitting it, the dark plinth; from behind, the
    monitors and the work top."""
    P = {k: [] for k in ("Body", "AccentBand", "AccentKick", "TrimLedge", "AccentTop", "AccentPull", "AccentMonitor",
                         "AccentPhone", "AccentBinder", "Eye")}
    xe = 1.46                       # the end panels' inner faces
    xd0, xd1 = 0.60, 0.64           # the divider between the high and the low section
    yf, yb = -0.46, -0.43           # the front boards
    yr0, yr1 = -0.20, -0.18         # the riser
    H, HL = 1.07, 0.85              # the ledges' undersides: high, low
    top_z = 0.76
    # ---- end panels: an L in side view (tall at the front, the work top's height behind), 1.5 cm over the top
    for sx, h in ((-1, H), (1, HL)):
        pts = [(-0.47, 0.03), (0.48, 0.03), (0.48, top_z + 0.015), (-0.17, top_z + 0.015), (-0.17, h + 0.002),
               (-0.47, h + 0.002)]
        end = prism(pts, "X", sx * xe - (0.0 if sx > 0 else 0.04), sx * xe + (0.04 if sx > 0 else 0.0), bevel=0.008, seg=2)
        s.groove(end, "Y", -0.2, 0.009, 0.006)     # a reveal where the counter's front block meets the desk end
        P["Body"].append(end)
        # a lay-on field on its outer face for the tall front part and the desk part (the shadow line round each);
        # on the open desk's side the inner face too
        xo = sx * (xe + 0.04 + 0.002) if sx > 0 else -(xe + 0.04 + 0.002)
        for y0, y1, z1 in ((-0.43, -0.24, h - 0.05), (-0.15, 0.43, top_z - 0.04)):
            P["Body"].append(s.rbox((0.008, y1 - y0, z1 - 0.08), (xo, (y0 + y1) / 2, (z1 + 0.08) / 2), r=0.003, seg=1))
        if sx > 0:
            P["Body"].append(s.rbox((0.008, 0.58, top_z - 0.12), (xe - 0.002, 0.14, (top_z - 0.04 + 0.08) / 2), r=0.003, seg=1))
        # a dark levelling plinth under each end, set 1 cm in
        P["AccentKick"].append(s.rbox((0.026, 0.93, 0.033), (sx * (xe + 0.02), 0.005, 0.0165), r=0.003, seg=1))
    # ---- the front: lower boards (three fields in the high section, one in the low), the teal band over the high
    # one with a dark reveal under it, the plinth set back
    band_z = 0.95
    lower = s.rbox((xd0 + xe + 0.004, yb - yf, band_z - 0.006 - 0.1), (-(xe - xd0) / 2, (yf + yb) / 2, 0.1 + (band_z - 0.106) / 2),
                   r=0.003, seg=1)
    for gx in (-xe + (xe + xd0) / 3, -xe + 2 * (xe + xd0) / 3):
        s.groove(lower, "X", gx, 0.009, 0.006)
    # each field a recessed panel in a 4 cm frame, with a dark reveal across it a third of the way up
    s.inset_faces(lower, s.facing((0, -1, 0), min_area=0.2), thickness=0.04, depth=-0.004)
    s.groove(lower, "Z", 0.38, 0.006, 0.004)
    P["Body"].append(lower)
    P["AccentBand"].append(s.rbox((xd0 + xe + 0.004, yb - yf, H - band_z + 0.002), (-(xe - xd0) / 2, (yf + yb) / 2, (band_z + H) / 2),
                                  r=0.003, seg=1))
    P["AccentKick"].append(s.rbox((xd0 + xe, 0.02, 0.03), (-(xe - xd0) / 2, yb + 0.004, band_z - 0.0035),
                                  r=0.002, seg=1))                # the dark reveal's back, behind the gap
    low = s.rbox((xe - xd1 + 0.004, yb - yf, HL - 0.1 + 0.002), ((xe + xd1) / 2, (yf + yb) / 2, (0.1 + HL) / 2), r=0.003, seg=1)
    s.inset_faces(low, s.facing((0, -1, 0), min_area=0.2), thickness=0.04, depth=-0.004)
    s.groove(low, "Z", 0.38, 0.006, 0.004)
    P["Body"].append(low)
    P["AccentKick"].append(s.rbox((2 * xe, 0.02, 0.106), (0, yb - 0.004 + 0.06, 0.053), r=0.002, seg=1))   # 6 cm back: a toe recess
    P["AccentKick"].append(s.rbox((2 * xe, 0.075, 0.012), (0, yb + 0.032, 0.1), r=0.002, seg=1))   # the boards' underside rail
    # the divider (recessed 1 cm: a dark line where the counter steps down) and the mid gable under the work top
    P["Body"].append(s.rbox((xd1 - xd0, yr1 - yf - 0.01, H - 0.1 + 0.002), ((xd0 + xd1) / 2, (yf + 0.01 + yr1) / 2, (0.1 + H) / 2),
                            r=0.004, seg=1))
    P["Body"].append(s.rbox((xd1 - xd0, 0.47 - yr0, top_z - 0.03 + 0.002), ((xd0 + xd1) / 2, (yr0 + 0.47) / 2, (top_z - 0.03) / 2),
                            r=0.004, seg=1))
    for x in (xd0 - 0.002, xd1 + 0.002):          # the mid gable's lay-on fields, both faces
        P["Body"].append(s.rbox((0.008, 0.55, top_z - 0.2), (x, 0.135, (top_z - 0.03 + 0.08) / 2 - 0.02), r=0.003, seg=1))
    # ---- the ledges: solid surface, rounded front edge, 7 cm over the front
    P["TrimLedge"].append(s.rbox((xd1 + 0.02 + 1.52, 0.36, 0.03), ((xd1 + 0.02 - 1.52) / 2, -0.35, H + 0.015), r=0.012, seg=3))
    P["TrimLedge"].append(s.rbox((1.52 - xd1 + 0.005, 0.33, 0.03), ((1.52 + xd1 - 0.005) / 2, -0.365, HL + 0.015), r=0.012, seg=3))
    # a dropped nosing under each ledge's front edge: the edge reads 5 cm thick and throws a deeper shadow
    for x0, x1, z in ((-1.52, xd1 + 0.02, H), (xd1 - 0.005, 1.52, HL)):
        P["TrimLedge"].append(s.rbox((x1 - x0 - 0.004, 0.03, 0.026), ((x0 + x1) / 2, -0.513, z - 0.008), r=0.008, seg=2))
    # ---- the staff side: the riser, the work top, the pedestal
    P["AccentTop"].append(s.rbox((xd0 + xe + 0.002, yr1 - yr0, H - top_z + 0.004), (-(xe - xd0) / 2 - 0.001, (yr0 + yr1) / 2, (top_z + H) / 2),
                                 r=0.003, seg=1))
    P["AccentTop"].append(s.rbox((xe - xd1, yr1 - yr0, HL - top_z + 0.004), ((xe + xd1) / 2, (yr0 + yr1) / 2, (top_z + HL) / 2),
                                 r=0.003, seg=1))
    P["AccentTop"].append(s.rbox((2 * xe + 0.004, 0.47 - yb + 0.002, 0.03), (0, (yb - 0.002 + 0.47) / 2, top_z - 0.015), r=0.005, seg=2))
    pxc, pw = -1.24, 0.42
    import bmesh
    from mathutils import Matrix

    def turned(bms):
        """Shapes built facing -Y about x = pxc, turned half round to face the nurses (+Y)."""
        for b in bms:
            bmesh.ops.rotate(b, cent=Vector((pxc, 0, 0)), matrix=Matrix.Rotation(math.pi, 3, "Z"), verts=b.verts)
        return bms
    # the hollow carcass (built facing -Y with its front at -0.45, then turned: open at y 0.45, its back at -0.11)
    P["AccentTop"] += turned(s.cupboard(pxc - pw / 2, pxc + pw / 2, -0.45, 0.11, 0.06, top_z - 0.03 + 0.003, t=0.018, r=0.003))
    P["AccentKick"].append(s.rbox((pw - 0.04, 0.52, 0.065), (pxc, 0.15, 0.0325), r=0.003, seg=1))
    fronts = [(0.065, 0.36), (0.366, 0.55), (0.556, top_z - 0.034)]
    for k, (z0, z1) in enumerate(fronts):
        box = turned(s.tray(pxc - pw / 2 + 0.024, pxc + pw / 2 - 0.024, -0.45, 0.06, z0 + 0.016, min(z1 - z0 - 0.04, 0.25), t=0.012, r=0.0))
        P[f"BodyDrawer{k}"] = [s.rbox((pw - 0.006, 0.02, z1 - z0), (pxc, 0.45 + 0.009, (z0 + z1) / 2), r=0.003, seg=2)] + box
        P[f"AccentPullDrawer{k}"] = [s.rbox((0.16, 0.012, 0.022), (pxc, 0.47 + 0.014, z1 - 0.03), r=0.004, seg=1)]  # a bar on two posts
        P[f"AccentPullDrawer{k}"] += [s.rcyl(0.007, 0.022, (pxc + dx, 0.47 + 0.004, z1 - 0.03), axis="Y", seg=8, r=0.0015, bevel_seg=1)
                                      for dx in (-0.06, 0.06)]
    # ---- the monitors facing the nurses, the phone, the binders
    for x in (-0.7, 0.7):
        housing, glass = monitor(x, 0.0, top_z, 0.52, 0.31, lift=0.16, facing=1)
        P["AccentMonitor"] += housing
        P["Eye"].append(glass)
    P["AccentPhone"] += [s.rbox((0.2, 0.19, 0.05), (1.15, 0.2, top_z + 0.022), r=0.012, seg=2, taper=(1.0, 0.7)),
                         s.rbox((0.055, 0.2, 0.035), (1.09, 0.195, top_z + 0.058), r=0.016, seg=2)]
    for k, h in enumerate((0.31, 0.31, 0.29, 0.31, 0.29, 0.31, 0.31)):
        P["AccentBinder"].append(s.rbox((0.052, 0.27, h), (-1.42 + 0.056 * k + 0.03, -0.035, top_z + h / 2 - 0.002), r=0.006, seg=1))
    # the keyboards face the nurses: made in their own frame, turned as an object, the turn applied (reception_desk);
    # spots (only their bounds matter: the game takes them off)
    import bpy
    for k, x in enumerate((-0.7, 0.7)):
        keys = keyboard.add(f"LooseGamekeyboard{k}", (0, 0, 0), light=True, mouse=0.0)
        keys.rotation_euler = (0, 0, math.pi)
        keys.location = (x, 0.3, top_z)
        bpy.ops.object.select_all(action="DESELECT")
        keys.select_set(True)
        bpy.context.view_layer.objects.active = keys
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=False)
    extra = shapebake.rivets([(x, yr1 + 0.0002, 0.95) for x in (-1.3, -0.9, -0.1, 0.3)], "Y", r=0.005, h=0.001)
    shapebake.detail("nurse_station", extra, waves=0.0)
    return export("nurse_station", P)


# --------------------------------------------------------------------------- the waiting seats

def model_waiting_seats():
    """Beam seating for four, 2.44 x 0.6 (the footprint as before; the seats look -Y, rows stand back to back). How it
    is made: a graphite powder-coated steel beam 80 x 60 on two T-legs (a post and a long foot on rubber glides); under
    each seat a cast aluminium bracket from the beam; each seat a dark moulded plastic shell — a seat pan with a
    rolled front lip curving up into a back raked 10° — with a padded seat and back in blue wipe-clean vinyl; five
    cast arms with black polyurethane pads, between the seats and at the ends; end caps on the beam.

    What reads at 3–5 m: the rhythm of four blue pads on dark shells with the black arms between them, the thin beam
    and the two T-legs with the light under the seats, the shells' raked backs."""
    P = {k: [] for k in ("Body", "AccentShell", "AccentArm", "AccentGlide", "AccentBeam", "TrimCast")}
    # ---- the beam, its end caps, the legs
    P["AccentBeam"].append(s.rbox((2.4, 0.06, 0.08), (0, 0.06, 0.3), r=0.008, seg=2))
    for sx in (-1, 1):
        P["AccentArm"].append(s.rbox((0.012, 0.064, 0.084), (sx * 1.203, 0.06, 0.3), r=0.004, seg=1))
    for x in (-0.9, 0.9):
        P["AccentBeam"].append(s.rbox((0.06, 0.05, 0.25), (x, 0.06, 0.028 + 0.125), r=0.008, seg=2))
        foot = s.rbox((0.065, 0.56, 0.032), (x, 0.02, 0.012 + 0.016), r=0.012, seg=2)
        P["AccentBeam"].append(foot)
        P["AccentGlide"] += [s.rcyl(0.022, 0.014, (x, y, 0.008), seg=10, r=0.003, bevel_seg=1) for y in (-0.23, 0.27)]
    # ---- the seats: shell, bracket, pads
    centre = [(-0.272, 0.375), (-0.258, 0.398), (-0.215, 0.408), (0.0, 0.404), (0.12, 0.40), (0.185, 0.418),
              (0.218, 0.47), (0.236, 0.6), (0.255, 0.74), (0.27, 0.835)]
    from hospital import shell_profile
    prof = shell_profile(centre, 0.016)
    back_a = math.atan2(0.27 - 0.236, 0.835 - 0.6)
    for x in (-0.9, -0.3, 0.3, 0.9):
        P["AccentShell"].append(prism(prof, "X", x - 0.26, x + 0.26, bevel=0.006, seg=1))
        # the moulding's rolled top edge and a stiffening rib across the back (what a row shows from behind)
        P["AccentShell"].append(s.rcyl(0.012, 0.5, (x, 0.268, 0.828), axis="X", seg=10, r=0.004, bevel_seg=1))
        P["AccentShell"].append(s.rbox((0.42, 0.016, 0.035), (x, 0.236 + (0.62 - 0.6) * math.tan(back_a) + 0.008, 0.62),
                                       r=0.006, seg=1, rot=(-back_a, 0, 0)))
        P["TrimCast"].append(s.rbox((0.07, 0.3, 0.022), (x, 0.0, 0.392), r=0.006, seg=1))
        P["TrimCast"].append(s.rbox((0.08, 0.09, 0.07), (x, 0.06, 0.365), r=0.012, seg=2))
        seat = Soft((0.49, 0.4, 0.05), (x, -0.04, 0.434), r=0.02, puff={"+z": 0.01, "-y": 0.004}, cuts=(2, 2, 0), seg=2)
        P["Body"].append(seat.bm)
        y_b = 0.236 + (0.66 - 0.6) * math.tan(back_a) - 0.008 - 0.022
        back = Soft((0.47, 0.044, 0.31), (x, y_b, 0.665), r=0.018, puff={"-y": 0.01}, cuts=(2, 0, 2), seg=2,
                    rot=(-back_a, 0, 0))
        P["Body"].append(back.bm)
    # ---- the arms: a cast post from the beam curving forward to a black pad
    for x in (-1.2, -0.6, 0.0, 0.6, 1.2):
        P["TrimCast"].append(bent([(x, 0.07, 0.31), (x, 0.07, 0.5), (x, -0.03, 0.62)], 0.08, 0.015, n=3))
        P["AccentArm"].append(s.rbox((0.048, 0.36, 0.034), (x, -0.06, 0.626), r=0.014, seg=2))
    extra = shapebake.rivets([(x + dx, 0.0298, 0.3) for x in (-1.2, -0.6, 0.0, 0.6, 1.2) for dx in (-0.02, 0.02)], "-Y",
                             r=0.005, h=0.001)
    shapebake.detail("waiting_seats", extra, waves=0.0)
    return export("waiting_seats", P, soft=("Body",))


# --------------------------------------------------------------------------- the drip stand

def model_iv_stand():
    """Drip stand 1.95 m (the footprint as before): a dark weighted hub on five chromed steel legs flattened and
    tapering to the tips, a twin-wheel 50 mm castor under each; a 25 mm chromed lower tube, a dark height collar with
    its thumbscrew, a 19 mm upper tube, a dark crown with four ram's-horn hooks with ball tips; a bag on one hook with
    its drip chamber, the line down into an infusion pump clamped to the pole (a pale housing with a dark face, its
    small display and a carry handle) and out of it, hanging in a loop.

    What reads at 3–5 m: the thin bright pole and the five-star base, the hooks against the light, the pale bag and
    the box of the pump at hand height — the pump says hospital from across the room."""
    P = {k: [] for k in ("Body", "AccentHub", "AccentCastor", "AccentCollar", "AccentPump", "AccentPumpFace",
                         "AccentLine", "TrimBag", "Eye")}
    P["AccentHub"].append(s.lathe([(0.0, 0.07), (0.058, 0.07), (0.066, 0.085), (0.06, 0.12), (0.035, 0.145),
                                   (0.02, 0.15), (0.0, 0.15)], seg=20))
    for k in range(5):
        a = math.pi / 2 + k * 2 * math.pi / 5
        d = Vector((math.cos(a), math.sin(a), 0))
        tip = d * 0.212
        P["Body"].append(leg(d * 0.03 + Vector((0, 0, 0.1)), tip + Vector((0, 0, 0.075)), 0.017, 0.0105))
        P["AccentCastor"].append(s.rbox((0.022, 0.04, 0.052), (tip.x, tip.y - 0.006, 0.05), r=0.006, seg=1))  # swivel housing
        for dx in (-0.016, 0.016):
            P["AccentCastor"].append(s.rcyl(0.025, 0.014, (tip.x + dx, tip.y - 0.01, 0.025), axis="X", seg=8,
                                            r=0.004, bevel_seg=1))
    # the pole: lower tube, the collar, upper tube, the crown and its hooks
    P["Body"].append(s.rcyl(0.0125, 1.18, (0, 0, 0.14 + 0.59), seg=12, r=0.003, bevel_seg=1))
    P["AccentCollar"].append(s.lathe([(0.0, 1.29), (0.02, 1.29), (0.022, 1.3), (0.022, 1.34), (0.016, 1.35), (0.0, 1.35)],
                                     seg=16))
    P["AccentCollar"].append(s.rcyl(0.006, 0.03, (0.034, 0, 1.32), axis="X", seg=8, r=0.0015, bevel_seg=1))
    P["AccentCollar"].append(s.rcyl(0.014, 0.014, (0.052, 0, 1.32), axis="X", seg=12, r=0.004, bevel_seg=1))
    P["Body"].append(s.rcyl(0.0095, 0.56, (0, 0, 1.34 + 0.27), seg=10, r=0.002, bevel_seg=1))
    P["AccentCollar"].append(s.rcyl(0.019, 0.04, (0, 0, 1.885), seg=14, r=0.006, bevel_seg=1))
    for k in range(4):
        a = k * math.pi / 2
        c, sn = math.cos(a), math.sin(a)
        P["Body"].append(s.tube([(0.01 * c, 0.01 * sn, 1.885), (0.06 * c, 0.06 * sn, 1.885), (0.105 * c, 0.105 * sn, 1.9),
                                 (0.12 * c, 0.12 * sn, 1.935)], 0.0055, res=1, segments_per=3))
        P["Body"].append(s.ball(0.0085, (0.12 * c, 0.12 * sn, 1.938), seg=6))
    # the bag on the +X hook, its drip chamber
    bx = 0.1
    P["TrimBag"].append(s.rbox((0.03, 0.006, 0.05), (bx, 0, 1.875), r=0.003, seg=1))
    P["TrimBag"].append(s.loft([(1.57, 0.03, 0.008, 2.5, bx, 0), (1.6, 0.06, 0.018, 3.0, bx, 0),
                                (1.78, 0.064, 0.021, 3.5, bx, 0), (1.855, 0.046, 0.01, 3.0, bx, 0)], seg=16,
                               round_caps=0.006))
    P["TrimBag"].append(s.rcyl(0.011, 0.07, (bx, 0, 1.54), seg=12, r=0.003, bevel_seg=1))
    # the pump on its clamp, on the pole's front
    pz = 1.07
    P["AccentCollar"].append(s.rbox((0.05, 0.05, 0.07), (0, -0.008, pz), r=0.008, seg=1))
    P["AccentCollar"].append(s.rcyl(0.012, 0.03, (0.0, 0.03, pz), axis="Y", seg=12, r=0.003, bevel_seg=1))   # its screw knob
    P["AccentPump"].append(s.rbox((0.16, 0.11, 0.21), (0, -0.085, pz), r=0.016, seg=2))
    P["AccentPump"].append(s.tube([(-0.05, -0.085, pz + 0.1), (-0.045, -0.085, pz + 0.135), (0.045, -0.085, pz + 0.135),
                                   (0.05, -0.085, pz + 0.1)], 0.008, res=1, segments_per=4))
    P["AccentPumpFace"].append(s.rbox((0.13, 0.008, 0.12), (0, -0.14, pz + 0.03), r=0.006, seg=1))
    P["Eye"].append(s.rbox((0.085, 0.004, 0.042), (0, -0.1445, pz + 0.058), r=0.002, seg=1))
    # the line: from the chamber down into the pump's top, out of its bottom in a hanging loop
    P["AccentLine"].append(s.tube([(bx, 0, 1.51), (0.13, -0.05, 1.36), (0.07, -0.09, 1.22), (0.04, -0.085, pz + 0.095)],
                                  0.0035, res=1, segments_per=5))
    P["AccentLine"].append(s.tube([(0.04, -0.085, pz - 0.095), (0.06, -0.1, 0.9), (0.12, -0.07, 0.74), (0.15, -0.02, 0.6)],
                                  0.0035, res=1, segments_per=5))
    extra = shapebake.rivets([(x, -0.1442, pz + z) for x in (-0.04, 0.0, 0.04) for z in (-0.005, -0.018)], "-Y",
                             r=0.006, h=0.001)
    shapebake.detail("iv_stand", extra, waves=0.0)
    return export("iv_stand", P)


MODELS = {
    "gurney": model_gurney,
    "nurse_station": model_nurse_station,
    "waiting_seats": model_waiting_seats,
    "iv_stand": model_iv_stand,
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
