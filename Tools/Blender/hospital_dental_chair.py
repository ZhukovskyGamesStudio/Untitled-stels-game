"""The dental clinic's surgery pieces modelled as the things they are made of (skill designed-model): the dental
treatment unit (dental_chair), the dentist's operator stool (operator_stool) and the intra-oral X-ray unit on the wall
(xray_arm). Brief: Logs/designed/dental/brief.md.

How a modern treatment unit is made: a patient chair whose seat, leg rest and backrest are one long upholstered pad in
a sweeping reclined curve, on a white moulded shell; under it a lift column in a white cover on a round steel floor
plate; on the chair's side the cuspidor unit (a white column with a ceramic bowl, the cup filler and the assistant's
arm with the suction holders); over the lap the dentist's delivery head on a balanced arm (a steel tray on top, the
handpieces hanging in their holders on its front, their hoses looping under it); and the operating light — an oval head
with a frosted face in a fork, on a tall arm curving over the headrest. White plastic, mint vinyl, brushed steel,
grey hoses: that is what reads from across the room, with the reclined chair and the light over its head.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_dental_chair.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=dental_chair,operator_stool,xray_arm bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material: white
moulded plastic), Accent… (another real material: vinyl upholstery, steel, ceramic, glass, rubber). Nothing in these
models opens.
"""
import math
import os
import sys

import bmesh
from mathutils import Euler, Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_theatre import beam  # noqa: E402
from hospital_ward import export  # noqa: E402
from office_seating import fillet, rrect, sweep  # noqa: E402
from rooms2_work import revolve, rod  # noqa: E402

DEG = math.pi / 180


# --------------------------------------------------------------------------- helpers

def frame(path, i):
    """The tangent and the 'up' normal of a path lying in the Y-Z plane at its point i."""
    p = path
    if i == 0:
        t = p[1] - p[0]
    elif i == len(p) - 1:
        t = p[-1] - p[-2]
    else:
        t = (p[i + 1] - p[i]).normalized() + (p[i] - p[i - 1]).normalized()
    t.normalize()
    n = Vector((0.0, -t.z, t.y))
    if n.z < 0:
        n = -n
    return t, n


def pad(path, section, seg=24, cap=0.03, lift=0.0):
    """A long pad swept along a path in the Y-Z plane (an upholstered chair pad, its shell): at every point a
    superellipse across X (half width a) and along the path's up normal (half thickness b); section(point) -> (a, b, n).
    Its two ends are rounded over `cap`. lift moves the whole section along the normal (a shell under a pad)."""
    path = [Vector(q) for q in path]
    rings = []
    for i, q in enumerate(path):
        t, nrm = frame(path, i)
        a, b, n = section(q)
        rings.append((q + nrm * lift, t, nrm, a, b, n))
    # rounded ends: rings stepping out along the tangent and shrinking
    for end in (0, -1):
        c, t, nrm, a, b, n = rings[end]
        sign = -1 if end == 0 else 1
        extra = []
        for k in range(1, 3):
            th = k / 2 * math.pi / 2
            shrink = cap * (1 - math.cos(th))
            extra.append((c + t * sign * cap * math.sin(th) * 0.8, t, nrm, max(0.004, a - shrink), max(0.003, b - shrink), n))
        rings = (list(reversed(extra)) + rings) if end == 0 else (rings + extra)
    bm = bmesh.new()
    loops = []
    X = Vector((1, 0, 0))
    for c, t, nrm, a, b, n in rings:
        loops.append([bm.verts.new(c + X * p.x + nrm * p.y) for p in s._ring(a, b, n, seg)])
    for lo, up in zip(loops, loops[1:]):
        for j in range(seg):
            bm.faces.new((lo[j], lo[(j + 1) % seg], up[(j + 1) % seg], up[j]))
    bm.faces.new(list(reversed(loops[0])))
    bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def lerp_by(y, table):
    """Piecewise-linear value at y from [(y, value), …] sorted by y."""
    if y <= table[0][0]:
        return table[0][1]
    for (y0, v0), (y1, v1) in zip(table, table[1:]):
        if y <= y1:
            f = (y - y0) / (y1 - y0)
            return v0 + (v1 - v0) * f
    return table[-1][1]


def turned(bms, rot, loc):
    """Rotate shapes built about the origin (Euler XYZ) and move them to loc."""
    for b in bms:
        s.place(b, rot=rot)
        s.place(b, loc)
    return bms


def hose(points, r=0.0075):
    """A spiral-free instrument hose: a smooth tube, cheap in triangles."""
    return s.tube(points, r, res=1, segments_per=2)


# --------------------------------------------------------------------------- the dental chair

def operating_light(P, head, tilt):
    """The operating light's head at `head`: an oval white housing 0.46 x 0.2 domed at the back, a frosted lens face
    sunk in its bezel, a grey handle at either end, tilted by `tilt` about its long (X) axis, hung in a white fork whose
    pivots sit on that axis; the fork's stem goes up into a grey joint. Returns the stem's top."""
    local = {"Body": [], "AccentGlass": [], "AccentJoint": []}
    local["Body"].append(s.loft([(-0.012, 0.215, 0.092, 2.6), (0.012, 0.232, 0.104, 2.6), (0.05, 0.226, 0.1, 2.6),
                                 (0.085, 0.19, 0.078, 2.4), (0.105, 0.12, 0.048, 2.2), (0.112, 0.0, 0.0)], seg=20))
    local["AccentGlass"].append(s.loft([(-0.018, 0.2, 0.082, 2.6), (-0.006, 0.212, 0.09, 2.6), (0.0, 0.212, 0.09, 2.6)],
                                       seg=20))
    for sx in (-1, 1):
        local["AccentJoint"].append(s.rcyl(0.028, 0.05, (sx * 0.248, 0, 0.02), axis="X", seg=8, r=0.008, bevel_seg=1))
        # the sterile grips at the ends of the face, pointing down-out
        local["AccentJoint"].append(s.rbox((0.07, 0.034, 0.03), (sx * 0.17, 0, -0.026), r=0.012, seg=1))
    for role, bms in local.items():
        for b in bms:
            s.place(b, rot=(tilt, 0, 0))
            s.place(b, head)
            P[role].append(b)
    hx, hy, hz = head
    # the fork: a flat white bar from one pivot up over the head to the other
    fork = fillet([Vector((hx - 0.27, hy, hz + 0.02)), Vector((hx - 0.27, hy, hz + 0.17)), Vector((hx + 0.27, hy, hz + 0.17)),
                   Vector((hx + 0.27, hy, hz + 0.02))], 0.07, n=3)
    add(P, "Body", sweep(fork, (0, 1, 0), rrect(0.03, 0.022, 0.008, n=1)))
    top = Vector((hx, hy, hz + 0.26))
    add(P, "AccentJoint", s.rcyl(0.03, 0.05, (hx, hy, hz + 0.19), seg=8, r=0.008, bevel_seg=1))
    add(P, "AccentSteel", rod((hx, hy, hz + 0.175), tuple(top), 0.014, seg=8))
    return top


def model_dental_chair():
    """Dental treatment unit about 1.0 x 2.0, the light's arm to ~2.0 m; headrest at +Y (the back), foot end at -Y.

    The real thing: the patient chair — seat, leg rest and backrest one long mint vinyl pad (0.55 wide at the hips,
    0.44 at the feet, 8 cm thick) in a reclined curve: the leg rest rising 12 degrees to the foot end (legs up), the seat
    dipping at the hips (top 0.55), the back reclined to ~32 degrees above level up to the shoulders at 0.92, on a white
    moulded shell 2 cm under it; a separate headrest cushion on a steel slide over the back's top; a padded armrest on
    the dentist's side (-X) on a bent white bar. Under the seat a white carriage on the lift column (a tapering moulded
    cover with a seam) standing on a round brushed-steel floor plate. On the +X side the cuspidor unit: a white column
    from the floor plate to 0.8, a head unit with the ceramic bowl (a drain at its bottom) overhanging toward the chair,
    the cup filler spout and a cup on its stand, the assistant's arm reaching toward the headrest with three suction
    holders and their grey hoses. Over the lap the delivery head on a balanced arm from the cuspidor column: a white body
    with a brushed steel instrument tray on top and four handpieces standing in holders along its front, their hoses
    hanging in loops under it. From the cuspidor's top the light post goes up and curves over to the operating light
    (an oval head with a frosted face, tilted to the mouth) above the headrest. A small foot control on the floor.

    What reads at 3-5 m: the long mint curve of the reclined chair on its white column, the oval light hanging over the
    headrest on its arched arm, the white cuspidor tower at its side with the round bowl, the tray over the lap.

    Loot: the delivery head's instrument tray (top at ~0.97), a clear patch in its middle."""
    P = parts("Body", "AccentUpholstery", "AccentBase", "AccentSteel", "AccentJoint", "AccentCeramic", "AccentGlass",
              "AccentHose", "AccentHolder", "AccentRubber")
    extra = []
    # ---- the pad's path (its middle line), foot end to shoulders, corners rounded
    corners = [Vector((0, -0.9, 0.62)), Vector((0, -0.42, 0.56)), Vector((0, -0.08, 0.53)), Vector((0, 0.1, 0.55)),
               Vector((0, 0.7, 0.9))]
    path = fillet(corners, 0.2, n=3)

    def width(q):
        return lerp_by(q.y, [(-0.9, 0.22), (-0.45, 0.235), (-0.1, 0.275), (0.2, 0.275), (0.55, 0.26), (0.7, 0.245)])

    add(P, "AccentUpholstery", pad(path, lambda q: (width(q), 0.062, 3.0), seg=16, cap=0.045))
    # the white shell under it: a little narrower, its middle 5 cm below the pad's
    add(P, "Body", pad(path[1:], lambda q: (width(q) - 0.018, 0.024, 3.6), seg=8, cap=0.015, lift=-0.075))
    # ---- the headrest: a steel slide out of the back's shell, a cushion on it, tilted a little further
    t_end, n_end = frame(path, len(path) - 1)
    back_top = path[-1]
    ang = math.atan2(t_end.z, t_end.y)                     # the back's slope above level
    slide0 = back_top - n_end * 0.05 - t_end * 0.12
    slide1 = back_top + t_end * 0.1 - n_end * 0.045
    add(P, "AccentSteel", beam(slide0, slide1, 0.07, 0.016, r=0.005, seg=1))
    hc = back_top + t_end * 0.145 + n_end * 0.005
    head_tilt = ang - 12 * DEG
    head = s.rbox((0.27, 0.2, 0.07), (0, 0, 0), r=0.03, seg=2)
    for v in head.verts:                                   # a soft dip where the head lies
        if v.co.z > 0:
            v.co.z -= 0.012 * max(0.0, 1 - (v.co.x / 0.12) ** 2) * max(0.0, 1 - (v.co.y / 0.09) ** 2)
    add(P, "AccentUpholstery", *turned([head], (head_tilt, 0, 0), tuple(hc)))
    hb = s.rbox((0.22, 0.16, 0.02), (0, 0, -0.04), r=0.008, seg=1)
    add(P, "Body", *turned([hb], (head_tilt, 0, 0), tuple(hc)))
    head_top = hc + Vector((0, -math.sin(head_tilt), math.cos(head_tilt))) * 0.035

    # ---- the carriage under the seat and the lift column on the floor plate
    add(P, "Body", s.rbox((0.34, 0.5, 0.07), (0, -0.02, 0.43), r=0.025, seg=2, taper=(1.05, 1.04)))
    col = s.loft([(0.03, 0.17, 0.21, 2.8, 0, 0.06), (0.1, 0.15, 0.19, 2.8, 0, 0.05), (0.3, 0.125, 0.16, 2.8, 0, 0.0),
                  (0.41, 0.12, 0.15, 2.8, 0, -0.01)], seg=14)
    s.groove(col, "Z", 0.16, 0.008, 0.004)
    add(P, "Body", col)
    # the floor plate: one brushed-steel disc under the chair and the cuspidor column, its edge rolled
    base = s.loft([(0.0, 0.395, 0.47, 2.4, 0.12, 0.12), (0.016, 0.41, 0.485, 2.4, 0.12, 0.12),
                   (0.03, 0.395, 0.47, 2.4, 0.12, 0.12), (0.034, 0.37, 0.445, 2.4, 0.12, 0.12)], seg=24)
    add(P, "AccentBase", base)
    add(P, "AccentRubber", s.loft([(0.002, 0.18, 0.22, 2.8, 0, 0.06), (0.04, 0.18, 0.22, 2.8, 0, 0.06)], seg=24))
    # ---- the armrest on the dentist's side (-X): a bent white bar from the shell, a padded rest
    arm = fillet([Vector((-0.18, -0.06, 0.45)), Vector((-0.33, -0.06, 0.45)), Vector((-0.33, -0.06, 0.69))], 0.07, n=3)
    add(P, "Body", sweep(arm, (0, 1, 0), rrect(0.07, 0.038, 0.012, n=1)))
    add(P, "Body", s.rbox((0.06, 0.3, 0.02), (-0.33, -0.08, 0.69), r=0.007, seg=1))
    add(P, "AccentUpholstery", s.rbox((0.075, 0.36, 0.045), (-0.33, -0.08, 0.718), r=0.02, seg=2))

    # ---- the cuspidor unit on the +X side
    cx, cy = 0.46, 0.2
    cuspidor = s.loft([(0.03, 0.085, 0.11, 3.0), (0.6, 0.07, 0.1, 3.0), (0.8, 0.075, 0.105, 3.0)], seg=12, loc=(cx, cy, 0))
    s.groove(cuspidor, "Z", 0.62, 0.008, 0.004)
    add(P, "Body", cuspidor)
    add(P, "Body", s.rbox((0.22, 0.32, 0.11), (cx - 0.02, cy + 0.02, 0.85), r=0.035, seg=2))
    # the ceramic bowl overhanging toward the chair, a drain at its bottom (a revolved cup wall)
    bx, by, bz = cx - 0.13, cy + 0.05, 0.86
    bowl = revolve([(0.014, 0.0), (0.055, 0.02), (0.12, 0.08), (0.13, 0.088), (0.126, 0.097), (0.112, 0.091),
                    (0.05, 0.035), (0.014, 0.02)], seg=16, loc=(bx, by, bz))
    add(P, "AccentCeramic", bowl)
    add(P, "AccentSteel", s.rcyl(0.016, 0.03, (bx, by, bz + 0.012), seg=10, r=0.004, bevel_seg=1))
    # the cup filler and the bowl rinse: two steel spouts arching over the bowl, a cup on its stand under the filler
    for dy, top in ((-0.05, 0.99),):
        add(P, "AccentSteel", s.tube([(cx - 0.06, cy + dy, 0.9), (cx - 0.065, cy + dy, top), (cx - 0.12, cy + dy, top + 0.01),
                                      (cx - 0.16, cy + dy, top - 0.04)], 0.007, res=1, segments_per=2))
    add(P, "AccentJoint", s.rbox((0.07, 0.07, 0.012), (cx - 0.1, cy - 0.11, 0.905), r=0.004, seg=1))
    add(P, "AccentHolder", s.lathe([(0.0, 0.91), (0.024, 0.91), (0.03, 0.99), (0.0, 0.99)], seg=12,
                                   loc=(cx - 0.1, cy - 0.11, 0)))
    add(P, "AccentJoint", s.rbox((0.012, 0.06, 0.08), (cx - 0.045, cy - 0.11, 0.93), r=0.004, seg=1))
    # the assistant's arm toward the headrest: a white beam, a holder block with three suction instruments and hoses
    a0, a1 = Vector((cx - 0.02, cy + 0.16, 0.76)), Vector((cx - 0.08, cy + 0.48, 0.8))
    add(P, "AccentJoint", s.rcyl(0.04, 0.05, tuple(a0), seg=8, r=0.008, bevel_seg=1))
    add(P, "Body", beam(a0, a1, 0.05, 0.035, r=0.012, seg=1))
    add(P, "Body", s.rbox((0.15, 0.08, 0.055), tuple(a1 + Vector((0, 0.03, 0.01))), r=0.018, seg=1))
    for k, dx in enumerate((-0.045, 0.0, 0.045)):
        hp = a1 + Vector((dx, 0.05, 0.035))
        add(P, "AccentHolder", s.rcyl(0.011, 0.05, tuple(hp), seg=6, r=0.003, bevel_seg=1, rot=(-20 * DEG, 0, 0)))
        tip = hp + Vector((0, 0.04, 0.13 - 0.02 * k))
        add(P, "AccentSteel" if k == 1 else "AccentHolder", rod(tuple(hp), tuple(tip), 0.0075 + 0.002 * (k != 1), seg=8))
        add(P, "AccentHose", hose([(hp.x, hp.y + 0.01, hp.z - 0.02), (hp.x, hp.y + 0.04, hp.z - 0.17 - 0.03 * k),
                                   (hp.x - 0.02, hp.y - 0.1, hp.z - 0.24 - 0.02 * k), (cx - 0.06 + 0.012 * k, cy + 0.12, 0.55),
                                   (cx - 0.035 + 0.02 * k, cy + 0.08, 0.5 + 0.03 * k)], 0.0065))

    # ---- the delivery head over the lap on a balanced arm from the cuspidor column
    d0 = Vector((cx - 0.05, cy - 0.06, 0.8))
    knee = Vector((0.16, -0.28, 0.84))
    dc = Vector((0.0, -0.42, 0.92))                         # the head's middle
    add(P, "AccentJoint", s.rcyl(0.042, 0.06, tuple(d0), seg=8, r=0.008, bevel_seg=1))
    add(P, "Body", beam(d0, knee, 0.06, 0.045, r=0.015, seg=1, seams=(0.12,)))
    add(P, "AccentJoint", s.rcyl(0.038, 0.07, tuple(knee + Vector((0, 0, 0.02))), seg=8, r=0.008, bevel_seg=1))
    add(P, "Body", beam(knee + Vector((0, 0, 0.03)), dc + Vector((0.16, 0.04, -0.01)), 0.05, 0.04, r=0.014, seg=1))
    add(P, "Body", s.rbox((0.44, 0.22, 0.065), tuple(dc), r=0.025, seg=2, taper=(0.98, 0.96)))
    # the instrument tray on top: a brushed steel tray with a turned-up rim, on a short post
    tz = dc.z + 0.04
    add(P, "AccentSteel", s.rbox((0.38, 0.2, 0.006), (dc.x - 0.01, dc.y + 0.01, tz), r=0.002, seg=1))
    for sy in (-1, 1):
        add(P, "AccentSteel", s.rbox((0.38, 0.006, 0.016), (dc.x - 0.01, dc.y + 0.01 + sy * 0.097, tz + 0.006), r=0.0))
    for sx in (-1, 1):
        add(P, "AccentSteel", s.rbox((0.006, 0.2, 0.016), (dc.x - 0.01 + sx * 0.187, dc.y + 0.01, tz + 0.006), r=0.0))
    add(P, "Body", s.rbox((0.3, 0.14, 0.012), (dc.x - 0.01, dc.y + 0.01, tz - 0.008), r=0.004, seg=1))
    # four handpieces standing in holders along the front, leaning out; their hoses loop down and back up under the head
    yf = dc.y - 0.11
    add(P, "AccentHolder", s.rbox((0.36, 0.03, 0.03), (dc.x - 0.01, yf - 0.006, dc.z - 0.005), r=0.01, seg=1))
    for k in range(4):
        x = dc.x - 0.14 + 0.087 * k
        base_ = Vector((x, yf - 0.02, dc.z - 0.01))
        top = base_ + Vector((0, -0.035, 0.15))
        add(P, "AccentHolder", s.rbox((0.03, 0.03, 0.04), tuple(base_ + Vector((0, 0.004, 0.0))), r=0.0))
        add(P, "AccentSteel", rod(tuple(base_ - Vector((0, -0.006, 0.02))), tuple(top), 0.0085, seg=6),
            rod(tuple(top), tuple(top + Vector((0, -0.012, 0.03))), 0.0055, seg=6))
        sag = 0.18 + 0.03 * (k % 2)
        add(P, "AccentHose", hose([tuple(base_ - Vector((0, 0, 0.03))), (x, yf - 0.05, dc.z - sag),
                                   (x + 0.01, yf + 0.05, dc.z - sag - 0.02), (x + 0.01, dc.y, dc.z - 0.03)]))
    extra += shapebake.rivets([(dc.x + 0.12 + 0.025 * k, yf + 0.0005, dc.z + 0.012) for k in range(3)], "-Y",
                              r=0.006, h=0.001)

    # ---- the light: post from the cuspidor head, an arm arching up and over to the head above the headrest
    post0 = (cx + 0.02, cy + 0.12, 0.88)
    light = Vector((0.0, 0.56, 1.66))
    stem = operating_light(P, tuple(light), 26 * DEG)
    add(P, "Body", rod(post0, (cx + 0.02, cy + 0.12, 1.6), 0.034, seg=14))
    arc = [Vector((cx + 0.02, cy + 0.12, 1.57)), Vector((cx + 0.02, cy + 0.13, 1.82)), Vector((cx - 0.06, cy + 0.2, 1.97)),
           Vector((0.18, 0.5, 2.01)), Vector((stem.x, stem.y, 2.0)), Vector((stem.x, stem.y, stem.z - 0.01))]
    add(P, "Body", s.tube([tuple(q) for q in arc], 0.03, res=1, segments_per=3))

    # ---- the foot control on the floor at the dentist's side, its cable to the floor plate
    fx, fy = -0.38, -0.42
    add(P, "AccentHolder", s.lathe([(0.0, 0.0), (0.12, 0.0), (0.125, 0.012), (0.11, 0.035), (0.0, 0.04)], seg=14,
                                   loc=(fx, fy, 0)))
    add(P, "AccentJoint", s.rbox((0.09, 0.05, 0.02), (fx + 0.01, fy, 0.045), r=0.008, seg=1))
    add(P, "AccentHose", s.tube([(fx + 0.1, fy + 0.06, 0.008), (-0.12, -0.25, 0.008),
                                 (-0.05, -0.2, 0.025)], 0.006, res=0, segments_per=3))

    # baked: screws round the floor plate, the column's cover screws, buttons on the cuspidor head
    extra += shapebake.rivets([(0.12 + 0.33 * math.cos(a), 0.12 + 0.4 * math.sin(a), 0.0315)
                               for a in (0.4, 1.4, 2.6, 3.6, 4.7, 5.6)], "Z", r=0.008, h=0.0012)
    extra += shapebake.rivets([(cx + 0.03 + 0.03 * k, cy - 0.139, 0.86) for k in range(3)], "-Y", r=0.008, h=0.001)
    centre_footprint(P, extra)
    shapebake.detail("dental_chair", extra, waves=0.0, wavy=())
    return export("dental_chair", P, soft=("AccentUpholstery",))


# --------------------------------------------------------------------------- the operator stool

def model_operator_stool():
    """The dentist's operator stool 0.56 across, the seat's top at 0.55, the back ring to 0.72.

    The real thing: a round seat 0.42 across, a moulded foam cushion 7 cm thick in mint vinyl with a welt seam round
    its side, crowned a little, on a dark plastic pan; behind it a small curved backrest (a padded crescent) on a bent
    steel bar that leaves the mechanism under the seat; a grey mechanism box with a ring lever; a chrome gas-lift column
    in a black telescoping shroud; a polished aluminium five-star base 0.56 across on dark twin-wheel castors.

    What reads at 3-5 m: the mint disc on the thin column, the bright star and dark castors, the crescent behind."""
    P = parts("AccentUpholstery", "Body", "AccentBase", "AccentCastor", "AccentSteel", "AccentShroud")
    r_tip = 0.25
    base = [s.rcyl(0.05, 0.06, (0, 0, 0.095), seg=16, r=0.01, bevel_seg=1, radius2=0.04)]
    for k in range(5):
        a = math.pi / 2 + k * 2 * math.pi / 5             # one arm backward (+Y), symmetric about x = 0
        d = Vector((math.cos(a), math.sin(a), 0))
        path = [d * 0.02 + Vector((0, 0, 0.098)), d * 0.13 + Vector((0, 0, 0.094)), d * (r_tip - 0.004) + Vector((0, 0, 0.077))]
        base.append(sweep(path, Vector((0, 0, 1)).cross(d), rrect(0.044, 0.032, 0.012, n=2),
                          scales=[(1, 1), (0.86, 0.86), (0.68, 0.74)]))
        base.append(s.rcyl(0.018, 0.04, (d.x * r_tip, d.y * r_tip, 0.074), seg=12, r=0.006, bevel_seg=1))
        P["AccentCastor"] += stool_castor(a, r_tip)
    P["AccentBase"] = base
    add(P, "AccentShroud", s.lathe([(0.031, 0.118), (0.031, 0.21), (0.0285, 0.214), (0.0285, 0.28), (0.026, 0.284),
                                    (0.026, 0.33), (0.018, 0.334)], seg=14))
    add(P, "AccentSteel", s.rcyl(0.0145, 0.16, (0, 0, 0.4), seg=16, r=0.002, bevel_seg=1))
    # the mechanism and its ring lever under the seat
    add(P, "Body", s.rbox((0.17, 0.17, 0.045), (0, 0.0, 0.475), r=0.012, seg=2))
    lever = revolve([(0.2, 0.0), (0.21, -0.004), (0.21, 0.004)], seg=20, a0=-130 * DEG, a1=-50 * DEG, loc=(0, 0, 0.462))
    add(P, "AccentSteel", lever)
    add(P, "AccentSteel", rod((0, -0.08, 0.462), (0, -0.2, 0.462), 0.005, seg=6))
    # the seat: a crowned cushion with a welt seam, on its pan
    seat = s.loft([(0.0, 0.2, 0.2, 2.0), (0.006, 0.21, 0.21, 2.0), (0.06, 0.212, 0.212, 2.0), (0.074, 0.19, 0.19, 2.0),
                   (0.082, 0.1, 0.1, 2.0), (0.084, 0.0, 0.0)], seg=32, loc=(0, 0, 0.47))
    s.groove(seat, "Z", 0.47 + 0.058, 0.006, 0.003)
    add(P, "AccentUpholstery", seat)
    add(P, "Body", s.lathe([(0.0, 0.49), (0.195, 0.49), (0.2, 0.5), (0.19, 0.51), (0.0, 0.51)], seg=36))
    # the back: a bent bar from the mechanism round behind the seat and up, a padded crescent on it
    bar = fillet([Vector((0, 0.05, 0.47)), Vector((0, 0.25, 0.47)), Vector((0, 0.25, 0.64))], 0.07, n=4)
    add(P, "AccentSteel", sweep(bar, (1, 0, 0), rrect(0.05, 0.022, 0.008, n=1)))
    crescent = revolve(rrect_rz(0.235, 0.285, -0.055, 0.055, 0.025, n=2), seg=12, a0=55 * DEG, a1=125 * DEG,
                       loc=(0, 0.0, 0.66))
    add(P, "AccentUpholstery", crescent)
    add(P, "Body", revolve(rrect_rz(0.278, 0.294, -0.045, 0.045, 0.006, n=1), seg=10, a0=60 * DEG, a1=120 * DEG,
                           loc=(0, 0.0, 0.66)))
    shapebake.detail("operator_stool", [], waves=0.0, wavy=())
    return export("operator_stool", P, soft=("AccentUpholstery",))


def stool_castor(angle, r_tip):
    """A cheap twin-wheel castor under an arm's tip: a stem into the socket, a hood, one drum grooved into two wheels,
    trailing outward."""
    pair = s.rcyl(0.024, 0.046, (0, 0, 0), axis="X", seg=8, r=0.004, bevel_seg=1)
    s.groove(pair, "X", 0.0, 0.006, 0.008)
    out = [s.rbox((0.05, 0.04, 0.016), (0, 0.008, 0.05), r=0.005, seg=1),
           s.rcyl(0.0065, 0.03, (0, 0, 0.065), seg=6, r=0.0, bevel_seg=1),
           s.place(pair, (0, 0.012, 0.024 * math.cos(math.pi / 10)))]
    rot = Euler((0, 0, angle - math.pi / 2), "XYZ")
    for bm in out:
        bmesh.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=rot.to_matrix(), verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector((r_tip * math.cos(angle), r_tip * math.sin(angle), 0)), verts=bm.verts)
    return out


def rrect_rz(r0, r1, z0, z1, rad, n=2):
    """A closed (r, z) rounded rectangle for revolve()."""
    from rooms2_work import rounded_rect
    return rounded_rect(r0, r1, z0, z1, rad, n=n)


# --------------------------------------------------------------------------- the X-ray arm

def model_xray_arm():
    """Intra-oral (dental) X-ray unit on the wall, 1.1-1.9 m up, 0.55 from the wall folded; its back (+Y) on the wall.

    The real thing: a white wall plate with the generator box on it (a rounded white case with a grey vent strip); a
    folding scissor arm — two flat white arms, each a pair of parallel links (the pantograph that keeps the head level)
    between grey joint hubs, folded back in a Z; on the last joint a fork holding the tube head: a cream cylindrical
    housing (an ovoid wider than deep) on pivot bosses, the long round collimator cone (a pale cylinder with a dark rim)
    pointing out and down; beside the plate, lower, the small exposure timer box with a dark display window and a
    button, its cable in a flat wall duct up and across into the generator box.

    What reads at 3-5 m: the white box on its plate, the zig-zag of the folded arm, the head with its long cone."""
    P = parts("Body", "AccentJoint", "AccentCone", "AccentHead", "AccentScreen", "AccentRubber")
    wall = 0.0                                             # the wall plane (y), the model stands in front of it (-Y)
    extra = []
    # the wall plate (wider than the box, so it shows round it) and the generator box
    add(P, "Body", s.rbox((0.32, 0.02, 0.46), (0, wall - 0.01, 1.64), r=0.008, seg=1))
    gen = s.rbox((0.2, 0.11, 0.28), (0, wall - 0.072, 1.67), r=0.03, seg=2)
    s.groove(gen, "Y", wall - 0.06, 0.006, 0.003)
    add(P, "Body", gen)
    extra += [shapebake.plate((0.11, 0.04), (0, wall - 0.127, 1.6), "-Y", r=0.006, proud=0.0006)]
    extra += shapebake.rivets([(sx * 0.135, wall - 0.0203, z) for sx in (-1, 1) for z in (1.44, 1.84)], "-Y", r=0.006, h=0.001)
    # the arm's first hub under the box, on a bracket off the plate
    z = 1.53
    j0 = Vector((0.0, wall - 0.12, z))
    add(P, "Body", s.rbox((0.07, 0.11, 0.05), (0, wall - 0.065, z), r=0.012, seg=1))
    add(P, "AccentJoint", s.rcyl(0.034, 0.09, tuple(j0), seg=14, r=0.01, bevel_seg=1))
    # two folded arms, each a flat box-section pair of links (the pantograph) between rounded hubs
    j1 = Vector((0.36, wall - 0.25, z))
    j2 = Vector((-0.04, wall - 0.36, z))
    for a_, b_ in ((j0, j1), (j1, j2)):
        for dz in (-0.024, 0.024):
            add(P, "Body", beam(a_ + Vector((0, 0, dz)), b_ + Vector((0, 0, dz)), 0.042, 0.022, r=0.008, seg=1))
    add(P, "AccentJoint", s.rcyl(0.034, 0.095, tuple(j1), seg=14, r=0.01, bevel_seg=1))
    add(P, "AccentJoint", s.rcyl(0.034, 0.095, tuple(j2), seg=14, r=0.01, bevel_seg=1))
    # the fork down from the last hub round the head's ends
    hc = Vector((j2.x, j2.y - 0.01, z - 0.19))               # the head's middle
    fork = fillet([Vector((hc.x - 0.12, hc.y, hc.z)), Vector((hc.x - 0.12, hc.y, z - 0.07)),
                   Vector((hc.x + 0.12, hc.y, z - 0.07)), Vector((hc.x + 0.12, hc.y, hc.z))], 0.045, n=3)
    add(P, "Body", sweep(fork, (0, 1, 0), rrect(0.034, 0.02, 0.008, n=1)))
    add(P, "Body", rod((j2.x, j2.y, z - 0.04), (j2.x, j2.y - 0.01, z - 0.072), 0.016, seg=10))
    # the tube head: an ovoid housing wider than deep, a pivot boss at either end, tilted forward-down; the round
    # collimator cone out of its front, a dark rim at its mouth
    tilt = 50 * DEG
    head = [s.loft([(-0.1, 0.0, 0.0), (-0.095, 0.045, 0.04), (-0.075, 0.075, 0.07, 2.4), (0.0, 0.085, 0.08, 2.6),
                    (0.075, 0.075, 0.07, 2.4), (0.095, 0.045, 0.04), (0.1, 0.0, 0.0)], seg=18, axis="X")]
    caps = [s.rcyl(0.03, 0.24, (0, 0, 0), axis="X", seg=12, r=0.01, bevel_seg=1)]
    cone = [s.rcyl(0.034, 0.2, (0, -0.17, 0), axis="Y", seg=16, r=0.004, bevel_seg=1),
            s.rcyl(0.052, 0.05, (0, -0.075, 0), axis="Y", seg=16, r=0.008, bevel_seg=1, radius2=0.036)]
    rim = [s.rcyl(0.037, 0.014, (0, -0.268, 0), axis="Y", seg=16, r=0.003, bevel_seg=1)]
    for role, bms in (("AccentHead", head), ("AccentJoint", caps), ("AccentCone", cone), ("AccentRubber", rim)):
        add(P, role, *turned(bms, (tilt, 0, 0), tuple(hc)))
    # the exposure timer box on the wall beside the plate, its flat cable duct up and across into the generator box
    tx, tz = 0.29, 1.36
    add(P, "Body", s.rbox((0.11, 0.045, 0.16), (tx, wall - 0.0225, tz), r=0.01, seg=1))
    add(P, "AccentScreen", s.rbox((0.07, 0.006, 0.03), (tx, wall - 0.045, tz + 0.04), r=0.002, seg=1))
    add(P, "AccentJoint", s.rcyl(0.016, 0.014, (tx, wall - 0.05, tz - 0.03), axis="Y", seg=12, r=0.003, bevel_seg=1))
    add(P, "Body", s.rbox((0.04, 0.02, 0.33), (tx, wall - 0.01, tz + 0.06 + 0.165), r=0.004, seg=1),
        s.rbox((0.14, 0.017, 0.04), (0.08 + 0.07 + 0.02, wall - 0.0085, 1.75), r=0.004, seg=1))
    centre_footprint(P, extra)
    shapebake.detail("xray_arm", extra, waves=0.0, wavy=())
    return export("xray_arm", P)


MODELS = {
    "dental_chair": model_dental_chair,
    "operator_stool": model_operator_stool,
    "xray_arm": model_xray_arm,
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
