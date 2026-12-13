"""The dental clinic's imaging room modelled as the things it is made of (skill designed-model): the panoramic X-ray
(OPG) unit standing at the wall (panoramic_xray) and the seated cone-beam CT scanner (cbct_scanner).
Brief: Logs/designed/specialty/brief.md.

How a panoramic unit is made: a tall white column stands on a small grey foot with its back to the wall; on it rides a
carriage (a white moulded housing with a mirror and a small control panel facing the patient); from the carriage's
top a long horizontal arm reaches out over the patient, and under its far end, on a grey hub, hangs the rotating
C-arm — a white beam across with the X-ray tube head (satin black, a grey collimator boss facing in) down one end and
the sensor head (satin black, a pale sensor window facing in) down the other, 0.7 m apart, the patient's head between
them; from the carriage's foot a slim patient support reaches under the hub with the chin rest, the bite stick and a
steel handle at either side. What reads across the room: the tall column with the long arm out at head height and the
two black heads hanging from it.

How a seated CBCT is made: a broad pale grey plinth on the floor; at its back a thick white column flaring at its top
into a big round head housing (1.1 m across) over the patient's seat; under the housing the grey rotor disc with the
tube head and the flat detector hanging from it either side of the patient's head; on the plinth, under the rotor, a
teal upholstered patient chair on a white pedestal (seat, backrest, a headrest with the temple holder, armrests, a
footrest); a control panel on a bracket off the column's side. What reads: the big white disc on its column over the
teal chair, the two black heads hanging beside the headrest.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_dental_imaging.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=panoramic_xray,cbct_scanner bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity); both stand with their back (+Y) flat at the wall line. Object names
are material roles: Body (white moulded plastic), Accent… (another real material: pale grey plastic, satin black heads,
steel, vinyl, glass, rubber). Nothing in these models opens.
"""
import math
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_dental_chair import lerp_by, pad, turned  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_theatre import beam  # noqa: E402
from hospital_ward import export  # noqa: E402
from office_seating import fillet, rrect, sweep  # noqa: E402
from rooms2_work import prism, rod  # noqa: E402

DEG = math.pi / 180


def plan_slab(w, d, r, y_mid, z0, z1, x_mid=0.0, bevel=0.012):
    """A slab whose plan is a rounded rectangle w x d (corner radius r), from z0 to z1, its top and bottom edges
    rounded: an arm seen from above with a round end, a plinth."""
    pts = [(x_mid + u, y_mid + v) for u, v in rrect(w, d, r, n=4)]
    return prism(pts, "Z", z0, z1, bevel=bevel, seg=2)


def tilted_panel(P, centre, size, tilt, screen_role="AccentScreen"):
    """A small control panel: a white bezel box size (w, d, h) at centre tilted back by `tilt` (its face toward -Y and
    up), a dark screen set into the upper part of its face."""
    w, d, h = size
    box = s.rbox((w, d, h), (0, 0, 0), r=0.01, seg=2)
    scr = s.rbox((w * 0.62, 0.006, h * 0.5), (-w * 0.1, -d / 2 - 0.001, h * 0.12), r=0.003, seg=1)
    add(P, "Body", *turned([box], (tilt, 0, 0), centre))
    add(P, screen_role, *turned([scr], (tilt, 0, 0), centre))


# --------------------------------------------------------------------------- the panoramic X-ray

def model_panoramic_xray():
    """Panoramic dental X-ray (OPG) unit ~0.9 x 1.15, 2.2 high, its back (+Y) at the wall.

    The real thing: a white column 0.25 x 0.2 from a grey floor foot to 2.2 m with a grey cap, a dark carriage track
    down its front; the carriage (0.34 x 0.34 x 0.65, its middle at ~1.5) with a mirror and a tilted control panel
    facing the patient; out of its top a horizontal arm 0.24 wide reaching ~0.9 m forward, its end rounded; under the
    end a grey hub carrying the C-arm: a white beam across bent down at both ends, the tube head (a satin black
    housing with a grey collimator boss facing in) on one end and the sensor head (a slimmer satin black case with a
    pale sensor window facing in) on the other, 0.76 apart; the patient support — a slim white shelf out of the
    carriage's foot at 1.16 under the hub, a chin rest cup and a bite stick on it, a steel handle out to either side.

    What reads at 3-5 m: the tall white column with the long arm at head height, the two black heads hanging from its
    end, the handles below them. No loot."""
    P = parts("Body", "AccentBase", "AccentJoint", "AccentHead", "AccentSensor", "AccentScreen", "AccentMirror",
              "AccentSteel", "AccentRubber")
    extra = []
    # ---- the column (back on the wall at y = 0), its foot and cap, the carriage track down its front
    col = s.rbox((0.25, 0.2, 2.15), (0, -0.1, 0.035 + 2.15 / 2), r=0.03, seg=2)
    s.groove(col, "Z", 0.16, 0.006, 0.003)
    add(P, "Body", col)
    add(P, "AccentBase", s.rbox((0.34, 0.28, 0.045), (0, -0.14, 0.0225), r=0.012, seg=2))
    add(P, "AccentJoint", s.rbox((0.262, 0.212, 0.05), (0, -0.106, 2.175), r=0.014, seg=2))
    for z0, z1 in ((0.25, 1.17), (1.8, 2.12)):
        add(P, "AccentRubber", s.rbox((0.05, 0.01, z1 - z0), (0, -0.2, (z0 + z1) / 2), r=0.003, seg=1))
    # ---- the carriage: a moulded housing round the column, a seam round it, the mirror facing the patient
    car = s.rbox((0.34, 0.34, 0.77), (0, -0.19, 1.545), r=0.045, seg=3, taper=(0.97, 0.95))
    s.groove(car, "Z", 1.7, 0.006, 0.003)
    add(P, "Body", car)
    add(P, "AccentMirror", s.rbox((0.17, 0.008, 0.13), (0, -0.362, 1.56), r=0.004, seg=1))
    add(P, "AccentJoint", s.rbox((0.19, 0.01, 0.15), (0, -0.358, 1.56), r=0.006, seg=1))
    tilted_panel(P, (0.0, -0.37, 1.32), (0.2, 0.05, 0.11), -22 * DEG)
    # ---- the top arm out of the carriage's top, round at its far end; a pressed panel on top (baked)
    hub_y = -0.9
    arm = plan_slab(0.24, 1.07, 0.115, -0.585, 1.78, 1.95, bevel=0.03)
    add(P, "Body", arm)
    extra.append(shapebake.plate((0.14, 0.7), (0, -0.6, 1.95), "Z", r=0.01, proud=0.0006))
    # ---- the hub and the C-arm under the arm's end
    add(P, "AccentJoint", s.rcyl(0.085, 0.13, (0, hub_y, 1.735), seg=20, r=0.01, bevel_seg=1))
    hx = 0.38
    rotor = plan_slab(0.95, 0.24, 0.11, hub_y, 1.6, 1.69, bevel=0.025)
    s.groove(rotor, "Z", 1.625, 0.005, 0.0025)
    add(P, "Body", rotor)
    # the tube head on -X: a satin black housing, domed under, a grey collimator boss and a dark slit facing in
    tube_head = s.loft([(1.2, 0.0, 0.0), (1.205, 0.06, 0.085, 3.0), (1.235, 0.088, 0.12, 3.0), (1.55, 0.092, 0.125, 3.0),
                        (1.615, 0.085, 0.115, 3.0)], seg=20, loc=(-hx - 0.012, hub_y, 0))
    s.groove(tube_head, "Z", 1.52, 0.005, 0.0025)
    add(P, "AccentHead", tube_head)
    add(P, "AccentJoint", s.rcyl(0.05, 0.03, (-hx + 0.08, hub_y, 1.36), axis="X", seg=16, r=0.006, bevel_seg=1))
    add(P, "AccentScreen", s.rbox((0.006, 0.012, 0.05), (-hx + 0.096, hub_y, 1.36), r=0.002, seg=1))
    extra += [shapebake.plate((0.18, 0.012), (-hx - 0.012 - 0.0915, hub_y, 1.3 + 0.03 * k), "-X", r=0.004, proud=0.0006)
              for k in range(4)]
    # the sensor head on +X: a slimmer, taller satin black case, the pale sensor window down its inner face
    sensor = s.rbox((0.06, 0.2, 0.44), (hx + 0.01, hub_y, 1.39), r=0.018, seg=2)
    add(P, "AccentHead", sensor)
    add(P, "AccentSensor", s.rbox((0.01, 0.06, 0.28), (hx + 0.01 - 0.03, hub_y, 1.36), r=0.003, seg=1))
    # ---- the patient support out of the carriage's foot: a slim shelf to under the hub
    add(P, "Body", plan_slab(0.18, 0.78, 0.07, -0.58, 1.13, 1.19, bevel=0.015))
    add(P, "AccentJoint", s.rbox((0.22, 0.12, 0.05), (0, -0.33, 1.16), r=0.015, seg=2))
    # the chin rest (a shallow grey cup on a post) and the bite stick behind it
    cy = hub_y - 0.03
    add(P, "AccentJoint", rod((0, cy, 1.18), (0, cy, 1.3), 0.012, seg=10),
        s.lathe([(0.0, 1.295), (0.03, 1.3), (0.045, 1.325), (0.043, 1.335), (0.028, 1.322), (0.0, 1.318)], seg=16,
                loc=(0, cy, 0)))
    add(P, "AccentJoint", rod((0, hub_y + 0.05, 1.18), (0, hub_y + 0.05, 1.41), 0.006, seg=8),
        s.rbox((0.022, 0.03, 0.012), (0, hub_y + 0.035, 1.415), r=0.004, seg=1))
    add(P, "AccentJoint", s.rbox((0.12, 0.05, 0.03), (0, hub_y + 0.05, 1.19), r=0.01, seg=1))
    # the handles: a steel bar out of either side of the shelf and forward, a grey grip on its end
    for sx in (-1, 1):
        pts = [(sx * 0.07, -0.52, 1.16), (sx * 0.24, -0.55, 1.16), (sx * 0.27, -0.72, 1.135), (sx * 0.26, -0.95, 1.13)]
        add(P, "AccentSteel", s.tube(pts, 0.016, res=1, segments_per=3))
        add(P, "AccentJoint", rod((sx * 0.26, -0.86, 1.13), (sx * 0.26, -0.97, 1.13), 0.022, seg=10, bevel=0.006))
    # baked: screws on the foot, the carriage's cover screws
    extra += shapebake.rivets([(sx * 0.14, -0.14 + sy * 0.1, 0.045) for sx in (-1, 1) for sy in (-1, 1)], "Z",
                              r=0.007, h=0.001)
    extra += shapebake.rivets([(sx * 0.13, -0.3615, 1.22) for sx in (-1, 1)], "-Y", r=0.005, h=0.001)
    centre_footprint(P, extra)
    shapebake.detail("panoramic_xray", extra, waves=0.0, wavy=())
    return export("panoramic_xray", P)


# --------------------------------------------------------------------------- the CBCT scanner

def model_cbct_scanner():
    """Seated dental cone-beam CT ~1.4 x 1.5, 2.0 high, its back (+Y) at the wall.

    The real thing: a pale grey plinth 1.3 x 1.45 x 0.1 with a rounded front on a dark recessed skirt; at its back a
    thick white column 0.54 x 0.38 rising to 1.85 and flaring into the head housing — a white disc 1.1 across and
    0.26 deep at 1.72-2.0 with a seam round it; under it the grey rotor disc (0.92 across) with the satin black tube
    head (a grey collimator boss facing in) on one side and the flat detector (a pale sensor face) on the other, 0.7
    apart, hanging to ~1.1; under the rotor the patient chair: a white pedestal on the plinth, a teal vinyl seat and
    backrest in one pad (seat top ~0.55), a headrest on a steel slide under the rotor's middle with a grey temple
    holder, padded armrests on bent white bars, a grey footrest with a rubber top on the plinth's front; a control
    panel on a grey bracket off the column's +X side.

    What reads at 3-5 m: the big white disc on its column over the teal chair, the black heads beside the headrest.
    No loot."""
    P = parts("Body", "AccentBase", "AccentJoint", "AccentHead", "AccentSensor", "AccentScreen", "AccentUpholstery",
              "AccentSteel", "AccentRubber")
    extra = []
    gy = -0.72                                              # the rotor's axis (y): the patient's head
    # ---- the plinth, its skirt; the footrest on its front
    add(P, "AccentRubber", plan_slab(1.26, 1.41, 0.13, -0.725, 0.0, 0.035, bevel=0.0))
    add(P, "AccentBase", plan_slab(1.3, 1.45, 0.15, -0.725, 0.03, 0.11, bevel=0.02))
    foot = s.rbox((0.42, 0.26, 0.05), (0, 0, 0), r=0.012, seg=2)
    top = s.rbox((0.38, 0.22, 0.012), (0, 0, 0.027), r=0.004, seg=1)
    add(P, "AccentJoint", *turned([foot], (14 * DEG, 0, 0), (0, -1.24, 0.135)))
    add(P, "AccentRubber", *turned([top], (14 * DEG, 0, 0), (0, -1.24, 0.135)))
    add(P, "Body", beam((0, -0.82, 0.14), (0, -1.16, 0.14), 0.12, 0.05, r=0.015, seg=1))   # the footrest's link
    # ---- the column at the back, flaring into the head housing
    col = s.loft([(0.1, 0.27, 0.19, 5.0, 0, -0.21), (1.35, 0.25, 0.18, 5.0, 0, -0.2), (1.62, 0.3, 0.2, 5.0, 0, -0.205),
                  (1.86, 0.34, 0.225, 5.0, 0, -0.23)], seg=20)
    s.groove(col, "Z", 0.3, 0.006, 0.003)
    add(P, "Body", col)
    housing = s.lathe([(0.0, 1.72), (0.49, 1.72), (0.55, 1.77), (0.555, 1.9), (0.525, 1.96), (0.4, 1.99),
                       (0.0, 2.0)], seg=32, loc=(0, gy, 0))
    s.groove(housing, "Z", 1.83, 0.006, 0.003)
    add(P, "Body", housing)
    extra.append(shapebake.plate((0.5, 0.3), (0, gy - 0.05, 2.0), "Z", r=0.03, proud=0.0006))
    # ---- the rotor disc and the two heads hanging from it
    add(P, "AccentJoint", s.lathe([(0.0, 1.6), (0.44, 1.6), (0.47, 1.625), (0.47, 1.7), (0.45, 1.73), (0.0, 1.73)],
                                  seg=24, loc=(0, gy, 0)))
    hx = 0.37
    tube_head = s.loft([(1.12, 0.0, 0.0), (1.125, 0.055, 0.1, 3.0), (1.15, 0.078, 0.14, 3.0), (1.6, 0.08, 0.145, 3.0),
                        (1.645, 0.075, 0.135, 3.0)], seg=16, loc=(-hx - 0.02, gy, 0))
    s.groove(tube_head, "Z", 1.56, 0.005, 0.0025)
    add(P, "AccentHead", tube_head)
    add(P, "AccentJoint", s.rcyl(0.055, 0.03, (-hx + 0.062, gy, 1.28), axis="X", seg=16, r=0.006, bevel_seg=1))
    add(P, "AccentScreen", s.rbox((0.006, 0.014, 0.05), (-hx + 0.078, gy, 1.28), r=0.002, seg=1))
    extra += [shapebake.plate((0.2, 0.012), (-hx - 0.02 - 0.0795, gy, 1.3 + 0.03 * k), "-X", r=0.004, proud=0.0006)
              for k in range(5)]
    add(P, "AccentHead", s.rbox((0.075, 0.32, 0.54), (hx + 0.02, gy, 1.38), r=0.024, seg=2))
    add(P, "AccentSensor", s.rbox((0.01, 0.24, 0.3), (hx + 0.02 - 0.0375, gy, 1.3), r=0.004, seg=1))
    # ---- the chair: a pedestal and a carriage, one teal pad (seat + backrest) on a white shell
    add(P, "Body", s.loft([(0.09, 0.17, 0.21, 3.0, 0, -0.84), (0.2, 0.15, 0.18, 3.0, 0, -0.84),
                           (0.42, 0.11, 0.14, 3.0, 0, -0.84)], seg=12))
    add(P, "Body", s.rbox((0.4, 0.42, 0.06), (0, -0.85, 0.42), r=0.02, seg=2))
    corners = [Vector((0, -1.07, 0.52)), Vector((0, -0.66, 0.49)), Vector((0, -0.6, 1.02))]
    path = fillet(corners, 0.13, n=4)

    def width(q):
        return lerp_by(q.z, [(0.5, 0.25), (0.75, 0.245), (1.02, 0.225)])

    add(P, "AccentUpholstery", pad(path, lambda q: (width(q), 0.055, 3.0), seg=16, cap=0.04))
    add(P, "Body", pad(path[1:], lambda q: (width(q) - 0.016, 0.022, 3.6), seg=8, cap=0.012, lift=-0.07))
    # the headrest on its steel slide, the temple holder round it
    add(P, "AccentSteel", s.rbox((0.06, 0.024, 0.36), (0, -0.56, 1.06), r=0.006, seg=1))
    head = s.rbox((0.25, 0.075, 0.19), (0, -0.6, 1.2), r=0.03, seg=2)
    add(P, "AccentUpholstery", head)
    add(P, "Body", s.rbox((0.2, 0.02, 0.15), (0, -0.565, 1.2), r=0.006, seg=1))
    for sx in (-1, 1):
        add(P, "AccentJoint", s.tube([(sx * 0.115, -0.6, 1.24), (sx * 0.14, -0.66, 1.24), (sx * 0.13, -0.74, 1.24),
                                      (sx * 0.105, -0.76, 1.24)], 0.008, res=1, segments_per=3))
        add(P, "AccentUpholstery", s.rbox((0.022, 0.05, 0.065), (sx * 0.1, -0.765, 1.23), r=0.009, seg=1))
    # the armrests on bent white bars
    for sx in (-1, 1):
        bar = fillet([Vector((sx * 0.18, -0.82, 0.43)), Vector((sx * 0.3, -0.82, 0.43)), Vector((sx * 0.3, -0.82, 0.66))],
                     0.05, n=3)
        add(P, "Body", sweep(bar, (0, 1, 0), rrect(0.07, 0.045, 0.012, n=1)))
        add(P, "AccentUpholstery", s.rbox((0.075, 0.36, 0.045), (sx * 0.3, -0.86, 0.68), r=0.02, seg=1))
    # ---- the control panel on a bracket off the column's +X side
    add(P, "AccentJoint", beam((0.2, -0.26, 1.14), (0.58, -0.465, 1.15), 0.075, 0.06, r=0.018, seg=1))
    tilted_panel(P, (0.58, -0.47, 1.19), (0.24, 0.05, 0.16), -25 * DEG)
    # baked: screws round the plinth's top
    extra += shapebake.rivets([(sx * 0.58, -0.725 + sy * 0.62, 0.11) for sx in (-1, 1) for sy in (-1, 1)], "Z",
                              r=0.008, h=0.001)
    centre_footprint(P, extra)
    shapebake.detail("cbct_scanner", extra, waves=0.0, wavy=())
    return export("cbct_scanner", P, soft=("AccentUpholstery",))


MODELS = {
    "panoramic_xray": model_panoramic_xray,
    "cbct_scanner": model_cbct_scanner,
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
