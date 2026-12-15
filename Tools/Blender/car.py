"""The team's pickup: a rugged junkyard truck the crew drives through the sewer between houses. The loading screen
shows it in side profile, driving; the engine "eats anything" — loot goes into the hopper on the hood as fuel.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/car.py -- Assets/_Game/Art/Models
      (writes <root>/Car/pickup.fbx)
Then: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png Assets/_Game/Art/Models/Car/pickup.fbx

Contract (metres, Blender: front -Y = Unity +Z, z up, origin on the ground in the middle of the wheelbase):
  length 4.9 (y -2.45 .. +2.45), width 2.0 with the wheels, cab roof z 1.85
  wheels r 0.42, width 0.3, centres x = +-0.82, y = -1.5 (front) / +1.5 (rear), z 0.42
  seats: driver (-0.42, 0.05), passenger (0.42, 0.05), cushion top z 0.75, backrest to z 1.3
  steering wheel hub (-0.42, -0.45, 1.12) facing the driver
  cargo bed: floor top z 0.85, inside x -0.85..0.85, y 0.35..2.35, walls and tailgate to z 1.3 — empty and flat
  hopper mouth centre (0, -1.55, 1.56), radius 0.33, a toothed grinder drum inside spinning about x
Parts: Body, Accent, Dark, Glass, Seat, EyeHead, EyeTail, EyeSpot, EyeDome (the cab's dome light), DarkDome (merged by role) and the animated pivots
AccentWheelFL/FR/RL/RR (origin at the wheel centre; L = -x), AccentSteering (hub), AccentHopperGrinder (spin axis).
The cab inside (interior(), the section "cab interior"): CabDash, CabPanel, CabCarpet, CabFloor, CabSteel, CabChrome, CabLiner,
PrintGauges_Driver (mapped whole onto Covers/car_dials.png, Tools/Art/generate_car_dials.py), EyeTell, and the driver's own
CabSteel_Driver / CabFloor_Driver / CabChrome_Driver (pedals, ignition; origin on the driver's centre line: the mirrored
left-hand car moves them without reflecting, CarLook.Mirror) — each its own material (SewerBuilder.CarCab: part
Cab<X>[_Driver] wears Car<X>). car_upgrades.py stands the radio in the centre stack's pocket and the panic
button on the dash top over the glovebox: move them with the dash.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import meshfix  # noqa: E402
import shapes as s  # noqa: E402

WHEEL_R = 0.42
WHEEL_W = 0.30
WHEEL_X = 0.82
AXLE_Y = 1.5
ARCH_R = 0.49
SILL_Z = 0.56              # bottom of the body panels
HOOD_END_Y = -0.74         # windshield base
CAB_BACK_Y = 0.27
BED_FRONT_Y = 0.28
BED_FLOOR_Z = 0.85
BED_TOP_Z = 1.30
BED_IN_X = 0.85
BED_OUT_X = 0.93
BED_REAR_Y = 2.42
STEER_HUB = Vector((-0.42, -0.45, 1.12))
STEER_AXIS = Vector((0, math.cos(math.radians(25)), math.sin(math.radians(25))))  # wheel face -> driver
HOPPER = Vector((0, -1.55, 0))
GRINDER = Vector((0, -1.55, 1.425))
RIM_Z = 1.56
MOTOR = Vector((0, -1.23, 1.30))   # grinder motor drum behind the funnel, axis x
SPARE_Z = 1.905 + 0.15 * 0.75   # centre of the spare lying on the roof rack
PIVOTS = ("AccentWheel", "AccentSteering", "AccentHopperGrinder")


# --------------------------------------------------------------------------- helpers

def prism(profile, axis, a0, a1, r=0.03, seg=2):
    """A side-profile polygon extruded across `axis` from a0 to a1 (profile in the other two axes, in order
    y,z for X; x,z for Y), its outline bevelled — fenders with arches, wedge hoods, bed walls."""
    bm = bmesh.new()

    def p(u, v, a):
        return {"X": (a, u, v), "Y": (u, a, v), "Z": (u, v, a)}[axis]

    lo = [bm.verts.new(p(u, v, a0)) for u, v in profile]
    hi = [bm.verts.new(p(u, v, a1)) for u, v in profile]
    n = len(profile)
    for k in range(n):
        bm.faces.new((lo[k], lo[(k + 1) % n], hi[(k + 1) % n], hi[k]))
    bm.faces.new(lo)
    bm.faces.new(list(reversed(hi)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if r:
        s.bevel_edges(bm, r, seg, angle=30)
    return bm


def arc(cy, cz, radius, t0, t1, n):
    return [(cy + radius * math.cos(t0 + (t1 - t0) * k / (n - 1)), cz + radius * math.sin(t0 + (t1 - t0) * k / (n - 1)))
            for k in range(n)]


def arch_points(cy, n=15, radius=ARCH_R, reverse=False):
    """The wheel arch above SILL_Z: from the rear end over the top to the front end (reverse: front to rear)."""
    t0 = math.asin((SILL_Z - WHEEL_R) / radius)
    pts = arc(cy, WHEEL_R, radius, t0, math.pi - t0, n)
    return list(reversed(pts)) if reverse else pts


def revolve(profile, seg=32, radial=None):
    """Closed (r, z) profile revolved about +Z: a ring-shaped solid with no caps (tyre, torus, funnel wall).
    radial(i, k, r) -> r changes the radius per angle step i and profile point k (tyre tread)."""
    bm = bmesh.new()
    rings = []
    for i in range(seg):
        t = 2 * math.pi * i / seg
        c, sn = math.cos(t), math.sin(t)
        ring = []
        for k, (r, z) in enumerate(profile):
            rr = radial(i, k, r) if radial else r
            ring.append(bm.verts.new((rr * c, rr * sn, z)))
        rings.append(ring)
    n = len(profile)
    for i in range(seg):
        a, b = rings[i], rings[(i + 1) % seg]
        for k in range(n):
            k2 = (k + 1) % n
            bm.faces.new((a[k], b[k], b[k2], a[k2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def torus(big, small, seg=32, small_seg=8):
    prof = [(big + small * math.cos(2 * math.pi * k / small_seg), small * math.sin(2 * math.pi * k / small_seg))
            for k in range(small_seg)]
    return revolve(prof, seg)


def orient(bm, direction, loc=(0, 0, 0)):
    """Turn a shape built along +Z so +Z points along `direction`, then move it to loc."""
    q = Vector((0, 0, 1)).rotation_difference(Vector(direction).normalized())
    bmesh.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=q.to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(loc), verts=bm.verts)
    return bm


def spike(base, tip, radius, seg=5):
    """A pointed tooth from base to tip."""
    d = Vector(tip) - Vector(base)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=radius, radius2=0.0, depth=d.length)
    bmesh.ops.translate(bm, vec=Vector((0, 0, d.length / 2)), verts=bm.verts)
    return orient(bm, d, base)


def studs(points, radius, depth, axis):
    """Plain hex bolt heads (cheap: 20 triangles each)."""
    return [s.rcyl(radius, depth, p, axis=axis, seg=6, r=0.0) for p in points]


def lean(bm, x_in, x_out, dx, z0, z1):
    """Tumblehome of a side panel (+x side, mirrored later): the outer face x_out leans in by dx from z0 to z1, the
    inner face x_in stays, the thickness between blends (no folds while dx < the thickness)."""
    for v in bm.verts:
        w = max(0.0, min(1.0, (v.co.x - x_in) / (x_out - x_in)))
        v.co.x -= w * dx * max(0.0, min(1.0, (v.co.z - z0) / (z1 - z0)))
    return bm


def set_pivot(obj, point):
    """Origin to `point` (world) without moving the geometry: the game spins / steers the part about it."""
    obj.data.transform(Matrix.Translation(-Vector(point)))
    obj.location = Vector(point)
    return obj


# --------------------------------------------------------------------------- body (painted metal)

def front_body():
    """Hood and front fenders in one wedge: blunt nose, hood rising to the windshield, a big arch over the wheel."""
    prof = [(-2.32, SILL_Z), (-2.32, 1.07), (-2.27, 1.15), (HOOD_END_Y, 1.235), (HOOD_END_Y, SILL_Z)]
    prof += arch_points(-AXLE_Y)
    bm = prism(prof, "X", -0.93, 0.93, r=0.0)
    for v in bm.verts:  # tumblehome: the hood top is a little narrower than the fenders' feet
        if v.co.z > 0.95:
            v.co.x *= 1 - 0.045 * (v.co.z - 0.95) / 0.3
    s.bevel_edges(bm, 0.065, 2, angle=30)
    for x in (-0.6, 0.6):
        s.groove(bm, "X", x, 0.012, 0.006)          # hood / fender seams
    # raised centre of the hood that carries the hopper (follows the hood's rise to the windshield)
    bulge = s.rbox((1.1, 1.36, 0.08), (0, -1.48, 1.205), r=0.03, seg=2, taper=(0.88, 0.96),
                   rot=(math.atan2(0.085, 1.53), 0, 0))
    return [bm, bulge]


def cab():
    parts = []
    door = s.rbox((0.07, 1.03, 0.69), (0.90, -0.245, 0.905), r=0.03, seg=2)
    s.groove(door, "Y", 0.17, 0.012, 0.006)          # door rear seam
    lean(door, 0.865, 0.935, 0.02, SILL_Z, 1.25)
    parts += s.mirror_x(door)
    parts.append(s.rbox((1.80, 0.065, 0.68), (0, 0.2325, 0.90), r=0.02, seg=1))             # rear wall below the window
    parts += s.mirror_x(s.rbox((0.08, 0.12, 0.60), (0.895, 0.205, 1.51), r=0.025, seg=1))  # rear posts
    tilt = -math.atan2(0.44, 0.55)
    parts += s.mirror_x(s.rbox((0.075, 0.08, 0.76), (0.895, -0.52, 1.515), r=0.025, seg=1, rot=(tilt, 0, 0)))  # A-pillars
    parts.append(s.rbox((1.86, 0.64, 0.085), (0, -0.04, 1.8075), r=0.035, seg=2, taper=(0.98, 0.97)))         # roof
    return parts


def bed():
    parts = []
    prof = [(BED_FRONT_Y + 0.02, SILL_Z), (BED_FRONT_Y + 0.02, BED_TOP_Z), (BED_REAR_Y, BED_TOP_Z), (BED_REAR_Y, SILL_Z)]
    prof += arch_points(AXLE_Y, n=13)
    wall = prism(prof, "X", BED_IN_X, BED_OUT_X, r=0.022, seg=2)
    lean(wall, BED_IN_X, BED_OUT_X, 0.025, SILL_Z, BED_TOP_Z)
    s.groove(wall, "Z", 1.04, 0.014, 0.007)          # pressed body line
    parts += s.mirror_x(wall)
    parts.append(s.rbox((1.86, 0.07, 0.74), (0, 0.315, 0.93), r=0.022, seg=2))               # front wall
    parts += s.mirror_x(s.rbox((0.105, 2.15, 0.05), (0.8975, 1.345, 1.305), r=0.018, seg=1))  # rail caps
    # floor: flat on top; thick in the middle, a thin sheet over the wheels (the tyre top is at z 0.84)
    floor = [(-0.88, BED_FLOOR_Z), (0.88, BED_FLOOR_Z), (0.88, 0.832), (0.62, 0.832), (0.60, 0.72), (-0.60, 0.72),
             (-0.62, 0.832), (-0.88, 0.832)]
    parts.append(prism(floor, "Y", 0.30, 2.40, r=0.004, seg=1))
    gate = s.rbox((1.69, 0.07, 0.74), (0, 2.395, 0.92), r=0.02, seg=2)
    s.inset_faces(gate, s.facing((0, 1, 0), 0.3), 0.07, -0.012)                             # pressed panel
    parts.append(gate)
    return parts


def hopper_shell():
    """The funnel wall: a revolved closed profile, open at the top."""
    prof = [(0.19, 1.22), (0.235, 1.36), (0.295, 1.47), (0.372, RIM_Z - 0.005), (0.345, RIM_Z + 0.005),
            (0.272, 1.47), (0.212, 1.37), (0.165, 1.25)]
    return [s.place(revolve(prof, 24), HOPPER)]


def body():
    return front_body() + cab() + bed() + hopper_shell()


# --------------------------------------------------------------------------- accent (bars, bumpers, trim)

def accent():
    parts = []
    parts.append(s.rbox((1.96, 0.18, 0.26), (0, -2.38, 0.47), r=0.04, seg=2))               # front bumper
    parts.append(s.rbox((1.90, 0.16, 0.17), (0, 2.38, 0.50), r=0.035, seg=2))               # rear step bumper
    parts += s.mirror_x(s.rbox((0.06, 0.08, 0.1), (0.42, -2.45, 0.44), r=0.015, seg=1))     # tow hooks
    # bull bar: a hoop round the grille, uprights and a cross bar
    hoop = [(-0.56, -2.40, 0.56), (-0.56, -2.43, 1.0), (-0.44, -2.45, 1.15), (0.44, -2.45, 1.15),
            (0.56, -2.43, 1.0), (0.56, -2.40, 0.56)]
    parts.append(s.tube(hoop, 0.034, res=1, segments_per=4))
    parts.append(s.tube([(-0.56, -2.43, 0.86), (0.56, -2.43, 0.86)], 0.026, res=1, smooth=False))
    parts.append(s.rbox((1.24, 0.07, 0.1), (0, -2.43, 0.6), r=0.02, seg=1))                 # push-bar plate
    # grille slats and headlight bezels on the nose
    parts += s.grille((0, -2.345, 0.86), 0.9, 0.32, n=4, bar=0.03, proud=0.03, frame=0.03)
    parts += s.mirror_x(s.rcyl(0.125, 0.04, (0.70, -2.335, 0.92), axis="Y", seg=16, r=0.01, bevel_seg=1))
    # side steps
    parts += s.mirror_x(s.rbox((0.14, 1.86, 0.07), (0.92, 0.0, 0.545), r=0.02, seg=1))
    # mirrors
    for sx in (-1, 1):
        parts.append(s.tube([(sx * 0.92, -0.64, 1.18), (sx * 1.0, -0.64, 1.24), (sx * 1.04, -0.64, 1.30)], 0.015,
                            res=1, segments_per=4))
        parts.append(s.rbox((0.07, 0.1, 0.18), (sx * 1.045, -0.64, 1.36), r=0.02, seg=1))
    # door handles
    parts += s.mirror_x(s.rbox((0.03, 0.13, 0.03), (0.925, 0.04, 1.12), r=0.012, seg=1))
    # roll bar on the bed rails with two braces, spot lamp housings on top
    parts.append(s.tube([(-0.89, 0.34, 1.29), (-0.89, 0.34, 1.86), (-0.78, 0.34, 1.98), (0.78, 0.34, 1.98),
                         (0.89, 0.34, 1.86), (0.89, 0.34, 1.29)], 0.036, res=1, segments_per=4))
    parts += s.mirror_x(s.tube([(0.89, 0.36, 1.78), (0.89, 1.0, 1.31)], 0.026, res=1, smooth=False))
    for x in (-0.6, 0.6):
        parts.append(s.rcyl(0.085, 0.14, (x, 0.335, 2.075), axis="Y", seg=14, r=0.015, bevel_seg=1))
        parts.append(s.rbox((0.05, 0.06, 0.07), (x, 0.34, 2.0), r=0.012, seg=1))
    # roof rack: two cross bars the spare lies on, a strap over it
    for y in (-0.24, 0.16):
        parts.append(s.rbox((1.46, 0.045, 0.04), (0, y, 1.885), r=0.015, seg=1))
    top = SPARE_Z + 0.15 * 0.75
    parts.append(s.rbox((0.72, 0.05, 0.014), (0, -0.04, top + 0.004), r=0.005, seg=1))
    parts += s.mirror_x(s.rbox((0.47, 0.05, 0.014), (0.53, -0.04, (top + 1.86) / 2), r=0.005, seg=1,
                               rot=(0, math.atan2(top - 1.86, 0.36), 0)))
    parts += spare(rim_only=True)
    # tailgate handle
    parts.append(s.rbox((0.3, 0.03, 0.05), (0, 2.435, 1.18), r=0.012, seg=1))
    # hopper: motor drum caps behind the funnel, an exhaust stack, rim and teeth round the mouth
    for sx in (-1, 1):
        parts.append(s.rcyl(0.15, 0.05, (sx * 0.36, MOTOR.y, MOTOR.z), axis="X", seg=14, r=0.014, bevel_seg=1))
        parts += studs([(sx * 0.387, MOTOR.y + 0.095 * math.cos(t), MOTOR.z + 0.095 * math.sin(t))
                        for t in (0.4, 1.97, 3.54, 5.11)], 0.014, 0.012, "X" if sx > 0 else "-X")
    parts.append(s.tube([(0.26, -1.17, 1.38), (0.26, -1.17, 1.72)], 0.045, res=1, smooth=False))
    parts.append(s.place(torus(0.358, 0.034, 20, 6), (HOPPER.x, HOPPER.y, RIM_Z)))
    for k in range(10):
        t = 2 * math.pi * (k + 0.5) / 10
        c, sn = math.cos(t), math.sin(t)
        base = HOPPER + Vector((0.335 * c, 0.335 * sn, RIM_Z - 0.01))
        tip = HOPPER + Vector((0.25 * c, 0.25 * sn, RIM_Z - 0.09))
        parts.append(spike(base, tip, 0.032, seg=4))
    return parts


# --------------------------------------------------------------------------- dark (chassis, interior, rubber)

def dark():
    parts = []
    parts += s.mirror_x(s.rbox((0.12, 4.5, 0.17), (0.5, 0.05, 0.49), r=0.02, seg=1))       # frame rails
    for y in (-AXLE_Y, AXLE_Y):
        parts.append(s.rcyl(0.055, 1.52, (0, y, WHEEL_R), axis="X", seg=8, r=0.01, bevel_seg=1))         # axles into the hubs
    parts.append(s.rbox((1.24, 1.08, 0.66), (0, -AXLE_Y, 0.64), r=0.03, seg=1))             # engine / inner wheel houses
    parts.append(s.rbox((1.2, 2.04, 0.22), (0, 1.33, 0.63), r=0.02, seg=1))                 # bed sub-frame
    parts.append(s.rbox((1.0, 0.03, 0.36), (0, -2.325, 0.86), r=0.008, seg=1))              # grille backing
    parts.append(s.rbox((0.2, 0.1, 0.08), (0, 2.42, 0.48), r=0.01, seg=1))                  # hitch receiver
    # cab: the firewall, the steering column (the rest of the cab is cab(): its own materials)
    parts.append(s.rbox((1.72, 0.06, 0.5), (0, -0.73, 0.75), r=0.01, seg=1))                # firewall
    col = s.rcyl(0.026, 0.28, (0, 0, 0), axis="Z", seg=10, r=0.006, bevel_seg=1)
    parts.append(orient(col, STEER_AXIS, STEER_HUB - STEER_AXIS * 0.15))                     # steering column
    parts += cab_dark()
    # wheel arch flares (rubber), mud flaps
    for cy in (-AXLE_Y, AXLE_Y):
        pts = arch_points(cy, n=13, radius=ARCH_R + 0.02)
        parts += s.mirror_x(s.tube([(0.94, y, z) for y, z in pts], 0.06, res=1, smooth=False))
    for y in (-AXLE_Y + 0.52, AXLE_Y + 0.52):
        parts += s.mirror_x(s.rbox((0.3, 0.04, 0.46), (0.82, y, 0.37), r=0.012, seg=1, rot=(math.radians(-6), 0, 0)))
    # hopper: grinder housing on the hood, the floor of the funnel
    parts.append(s.rbox((0.6, 0.48, 0.07), (HOPPER.x, HOPPER.y, 1.235), r=0.025, seg=2))
    parts.append(s.rcyl(0.13, 0.68, MOTOR, axis="X", seg=16, r=0.014, bevel_seg=1))             # motor drum
    parts.append(s.rcyl(0.058, 0.05, (0.26, -1.17, 1.735), seg=12, r=0.01, bevel_seg=1))         # stack cap
    parts.append(s.rcyl(0.2, 0.05, (HOPPER.x, HOPPER.y, 1.255), seg=20, r=0.005, bevel_seg=1))  # funnel floor
    parts += spare(rim_only=False)
    return parts


# --------------------------------------------------------------------------- wheels

TYRE = [  # (r, w, tread row) along the axle, w = +0.15 is the outer side
    (0.245, -0.125, 0), (0.35, -0.15, 0), (0.398, -0.137, 0), (0.42, -0.085, 1), (0.42, -0.018, 1),
    (0.42, 0.018, 2), (0.42, 0.085, 2), (0.398, 0.137, 0), (0.35, 0.15, 0), (0.245, 0.125, 0),
]
RIM = [(0.0, -0.11), (0.25, -0.11), (0.258, -0.095), (0.258, 0.095), (0.24, 0.112), (0.205, 0.078), (0.12, 0.072),
       (0.09, 0.098), (0.055, 0.112), (0.0, 0.112)]


def tread(i, k, r):
    row = TYRE[k][2]
    if not row:
        return r
    lug = (i // 2) % 2 == 0
    if row == 2:
        lug = not lug
    return r if lug else r - 0.024


def wheel_parts(scale=1.0, width=1.0, lugs=True, seg=32):
    """Tyre and steel rim around +Z (outer side +Z), centred on the origin."""
    prof = [(r * scale, w * width) for r, w, _ in TYRE]
    tyre = revolve(prof, seg, radial=(lambda i, k, r: tread(i, k, r)) if lugs else None)
    rim = [s.lathe([(r * scale, w * width) for r, w in RIM], seg=12)]
    for k in range(5):
        t = 2 * math.pi * k / 5
        rim.append(s.rcyl(0.016 * scale, 0.03, (0.15 * scale * math.cos(t), 0.15 * scale * math.sin(t), 0.082 * width),
                          seg=6, r=0.0))
    return tyre, rim


def wheel(name, x_sign, y):
    tyre, rim = wheel_parts()
    centre = Vector((x_sign * WHEEL_X, y, WHEEL_R))
    for bm in [tyre, *rim]:
        orient(bm, (x_sign, 0, 0), centre)
    obj = s.part(name, [tyre, *rim])
    return set_pivot(obj, centre)


def spare(rim_only):
    """The spare lies flat on the roof rack: its tyre is Dark, its rim Accent."""
    tyre, rim = wheel_parts(scale=0.76, width=0.75, lugs=False, seg=16)
    loc = (0, -0.04, SPARE_Z)
    if rim_only:
        tyre.free()
        return [s.place(b, loc) for b in rim]
    for b in rim:
        b.free()
    return [s.place(tyre, loc)]


# --------------------------------------------------------------------------- animated small parts

def steering():
    """The wheel: a rim of an oval section (deeper than wide, as a hand closes round it) whose centre line is CarLook's
    RimRadius, a domed horn pad, three spokes tapering from the pad into the rim."""
    oval = [(CAB_RIM + CAB_RIM_HALF[0] * math.cos(2 * math.pi * k / 12), CAB_RIM_HALF[1] * math.sin(2 * math.pi * k / 12)) for k in range(12)]
    ring = revolve(oval, 48)
    hub = s.lathe([(0.0, -0.035), (0.058, -0.035), (0.07, -0.02), (0.07, 0.0), (0.06, 0.018), (0.035, 0.03), (0.0, 0.034)], seg=28)
    spokes = []
    for t in (math.pi / 2, math.radians(20), math.radians(160)):      # (+y is down the wheel: nothing over the dials)
        d = Vector((math.cos(t), math.sin(t), 0))
        sp = s.loft([(0.0, 0.03, 0.011, 3), (0.06, 0.021, 0.009, 3), (0.125, 0.017, 0.01, 3)], seg=12)
        spokes.append(orient(sp, d, d * 0.045 + Vector((0, 0, -0.006))))
    parts = [ring, hub, *spokes]
    for bm in parts:
        orient(bm, STEER_AXIS, STEER_HUB)
    return set_pivot(s.part("AccentSteering", parts), STEER_HUB)


def grinder():
    """A toothed drum across the funnel throat, its shaft in the funnel walls."""
    parts = [s.rcyl(0.085, 0.26, (0, 0, 0), axis="X", seg=14, r=0.012),
             s.rcyl(0.026, 0.50, (0, 0, 0), axis="X", seg=8, r=0.006, bevel_seg=1)]
    for row, x in enumerate((-0.09, -0.03, 0.03, 0.09)):
        for k in range(7):
            t = 2 * math.pi * (k + 0.5 * (row % 2)) / 7
            d = Vector((0, math.cos(t), math.sin(t)))
            parts.append(spike(Vector((x, 0, 0)) + d * 0.075, Vector((x, 0, 0)) + d * 0.135, 0.026, seg=4))
    for bm in parts:
        bmesh.ops.translate(bm, vec=GRINDER, verts=bm.verts)
    return set_pivot(s.part("AccentHopperGrinder", parts), GRINDER)


# --------------------------------------------------------------------------- cab interior

# An old work truck's cab, as one is made: a moulded dash with a soft top pad falling from the windscreen to a lip, a gauge
# pod over the column, a centre stack with two vents, a DIN pocket (car_upgrades.py RADIO sits in it) and the heater's
# knobs, a glovebox lid in a rubber seal (car_upgrades.py PANIC stands on the dash top over it), round vents at the ends;
# a column shroud with two stalks and the ignition; hanging clutch and brake pedals and a floor-hinged accelerator; a felt
# floor pan with the transmission tunnel and a sloping toe board, ribbed rubber mats; the gear lever in a rubber boot and
# the handbrake on the tunnel; door cards with a vinyl insert, an armrest, a map pocket, the inside handle (where
# CarDoor's point is), the window crank and the lock knob; a felt headliner with sun visors and the mirror.
# What makes it read from the seat: the dark dash against the beige door cards and the pale headliner, the pod's brow
# shading the backlit dials, chrome rings and knobs catching the dome light, the ribbed mats and the pedals' rubber.
# Materials by part (SewerBuilder.CarCab): CabDash dark moulded plastic, CabPanel beige plastic, CabCarpet felt,
# CabFloor rubber, CabSteel bare steel, CabChrome bright steel, CabLiner pale felt, Seat vinyl, PrintGauges the printed
# dials (Tools/Art/generate_car_dials.py), EyeTell the high-beam tell-tale (lit: the beams are always on high).

CAB_RIM = 0.18             # the steering wheel's rim radius (CarLook.RimRadius)
CAB_RIM_HALF = (0.015, 0.018)   # half its section, across and along the column (CarLook.RimHalf: the fingers close on it)
SEAT_X = (-0.42, 0.42)     # the driver (-x), the passenger
DASH_X = 0.868             # the dash runs into the door cards
# the dash's side profile (y, z) round from the firewall: the top pad falls from the cowl to a soft lip over the face
DASH_PROFILE = [(-0.77, 0.895), (-0.77, 1.205), (-0.70, 1.19), (-0.62, 1.155), (-0.565, 1.125), (-0.535, 1.105),
                (-0.528, 1.085), (-0.548, 1.07), (-0.548, 0.96), (-0.585, 0.915), (-0.70, 0.895)]
DASH_FACE_Y = -0.548
TOE = [(-0.47, 0.60), (-0.76, 0.60), (-0.76, 0.86), (-0.72, 0.86)]   # the toe board's profile (y, z): 46 degrees
TOE_SLOPE = math.atan2(0.26, 0.25)
# the gauge pod: the face's middle, turned up 20 degrees towards the driver's eyes; its frame (along, out, up)
POD = Vector((-0.42, -0.60, 1.20))
POD_TILT = math.radians(20)
POD_N = Vector((0, math.cos(POD_TILT), math.sin(POD_TILT)))
POD_U = Vector((0, -math.sin(POD_TILT), math.cos(POD_TILT)))
GAUGE_W, GAUGE_H = 0.42, 0.105
# the dials on the face (Blender x off the middle: +x is the driver's left), radius: fuel, tach, speed, temperature
# (generate_car_dials.py DIALS: the same centres as shares of the sheet, u to the driver's right)
DIALS = ((0.16, 0.03), (0.06, 0.0475), (-0.06, 0.0475), (-0.16, 0.03))
TELL = -0.038              # the high-beam lens: under the face's middle (up the face, metres)
PEDALS = ((-0.28, 0.085), (-0.44, 0.11))          # clutch, brake: x, pad width
GAS_X = -0.60
DRIVER = "_Driver"         # a part laid out for the driver's hands and feet (CarLook.DriverPart): moved, never reflected


def pod(dx=0.0, dn=0.0, du=0.0):
    """A point in the gauge pod's frame: dx along the car's x, dn out of the face, du up it."""
    return POD + Vector((dx, 0, 0)) + POD_N * dn + POD_U * du


def toe_z(y):
    """The floor's top at y: the pan, rising up the toe board to the firewall."""
    return max(0.65, 0.60 + (-0.47 - y) * 0.26 / 0.25)


def on_toe(size, x, y, lift):
    """A slab lying on the toe board, `lift` off its face."""
    n = Vector((0, math.sin(TOE_SLOPE), math.cos(TOE_SLOPE)))
    return s.rbox(size, Vector((x, y, toe_z(y))) + n * lift, r=0.004, seg=1, rot=(-TOE_SLOPE, 0, 0))


def cab_dash():
    """CabDash: the dash with its padded roll, the gauge cowl, the centre stack and its knobs, the glovebox lid, the vents'
    rims, the column shroud and its stalks, the door cards' window sills and speaker grilles, the gear knob and the boot's
    bezel, the handbrake housing, the mirror's body on its ball."""
    tilt = (POD_TILT, 0, 0)
    dash = prism(DASH_PROFILE, "X", -DASH_X, DASH_X, r=0.015, seg=2)
    s.groove(dash, "Z", 0.985, 0.006, 0.004)                                                  # the lower panel's shut line
    parts = [dash, s.tube([(-DASH_X + 0.01, -0.548, 1.09), (DASH_X - 0.01, -0.548, 1.09)], 0.03, res=3, smooth=False)]
    # the gauge pod: one cowl grown out of the dash top, its hood shading the dials, hollowed round the face
    cowl = s.rbox((0.50, 0.21, 0.19), pod(0, -0.045, 0.005), r=0.03, seg=3, rot=tilt, taper=(0.96, 0.9))
    hollow = s.rbox((0.45, 0.2, 0.128), pod(0, 0.1, -0.002), r=0.018, seg=2, rot=tilt)
    cowl = s.boolean(cowl, hollow)
    s.bevel_edges(cowl, 0.006, 2, angle=60)
    parts.append(cowl)
    # the centre stack: one moulding from the dash's lip to the tunnel, the radio's DIN pocket cut into it
    stack = s.rbox((0.35, 0.09, 0.31), (0, -0.58, 1.012), r=0.016, seg=2, taper=(1.0, 0.85))
    stack = s.boolean(stack, s.rbox((0.306, 0.1, 0.102), (0, -0.525, 1.046), r=0.006, seg=1))
    s.bevel_edges(stack, 0.003, 1, angle=60)
    parts.append(stack)
    for x in (-0.09, 0.0, 0.09):                                                             # the heater's knobs
        knob = s.lathe([(0.0, 0.0), (0.019, 0.0), (0.019, 0.004), (0.016, 0.008), (0.016, 0.02), (0.012, 0.024), (0.0, 0.024)], seg=18)
        parts.append(orient(knob, (0, 1, 0), (x, -0.537, 0.955)))
    for z in (1.12, 1.135, 1.15):                                                            # the vents' louvres
        parts += s.mirror_x(s.rbox((0.116, 0.012, 0.005), (0.075, -0.532, z), r=0.002, seg=1))
    # the glovebox lid (its seal is dark: cab_dark)
    parts.append(s.rbox((0.38, 0.014, 0.12), (0.47, DASH_FACE_Y + 0.003, 1.005), r=0.008, seg=2))
    # round vents at the dash's ends: a rim and two louvres
    for x in (-0.745, 0.745):
        rim = torus(0.036, 0.008, 20, 6)
        parts.append(orient(rim, (0, 1, 0), (x, DASH_FACE_Y + 0.006, 1.02)))
        for dz in (-0.01, 0.01):
            parts.append(s.rbox((0.064, 0.006, 0.007), (x, DASH_FACE_Y + 0.008, 1.02 + dz), r=0.002, seg=1))
    # the column shroud from the dash to behind the hub, the stalks either side, the window sills of the door cards
    shroud = s.loft([(-0.30, 0.06, 0.066, 3), (-0.16, 0.055, 0.058, 3), (-0.07, 0.045, 0.046, 3)], seg=16, round_caps=0.012)
    parts.append(orient(shroud, STEER_AXIS, STEER_HUB))
    at = STEER_HUB - STEER_AXIS * 0.1
    for sx in (-1, 1):
        parts.append(s.tube([at + Vector((sx * 0.03, 0, 0)), at + Vector((sx * 0.1, 0.0, -0.012)),
                             at + Vector((sx * 0.15, 0.01, -0.03))], 0.006, res=1, segments_per=4))
        parts.append(s.rcyl(0.011, 0.04, at + Vector((sx * 0.155, 0.011, -0.032)), axis="X", seg=10, r=0.004, bevel_seg=1))
    parts += s.mirror_x(s.rbox((0.06, 0.94, 0.035), (0.845, -0.25, 1.235), r=0.01, seg=2))
    grille = [orient(torus(0.058, 0.007, 24, 6), (-1, 0, 0), (0.836, -0.63, 0.80))]            # the doors' speaker grilles
    grille += [s.rbox((0.006, 0.105 * math.sqrt(1 - (dz / 0.058) ** 2), 0.005), (0.831, -0.63, 0.80 + dz), r=0.0015, seg=1)
               for dz in (-0.036, -0.018, 0.0, 0.018, 0.036)]
    for bm in grille:
        parts += s.mirror_x(bm)
    # the gear knob, the handbrake's housing on the tunnel, the mirror and its stalk
    parts.append(s.ball(0.027, (0, -0.352, 1.10), seg=20, scale=(1, 1, 0.9)))
    parts.append(s.rbox((0.19, 0.21, 0.03), (0, -0.40, 0.82), r=0.012, seg=2, rot=(math.radians(-6), 0, 0)))  # the boot's bezel
    parts.append(s.rbox((0.06, 0.16, 0.05), (0, -0.02, 0.79), r=0.015, seg=2))
    parts.append(s.tube([(0, -0.29, 1.752), (0, -0.305, 1.70), (0, -0.318, 1.672)], 0.008, res=1, segments_per=4))
    parts.append(s.rbox((0.23, 0.035, 0.065), (0, -0.322, 1.655), r=0.014, seg=2, taper=(0.96, 0.8)))
    parts.append(s.ball(0.012, (0, -0.32, 1.676), seg=12))
    return parts


def cab_panel():
    """CabPanel: the door cards (an armrest moulded into the card, a map pocket open at the top) and the kick panels
    under the dash's ends."""
    card = [s.rbox((0.03, 0.92, 0.58), (0.855, -0.25, 0.94), r=0.012, seg=2),
            prism([(0.845, 0.86), (0.79, 0.905), (0.79, 0.935), (0.80, 0.948), (0.845, 0.955)], "Y", -0.32, 0.08,
                  r=0.012, seg=2),                                                                   # armrest
            s.rbox((0.012, 0.38, 0.09), (0.806, -0.34, 0.735), r=0.005, seg=2),                      # pocket: its lip
            s.rbox((0.045, 0.38, 0.014), (0.826, -0.34, 0.692), r=0.004, seg=1),                     # its bottom
            s.rbox((0.045, 0.012, 0.09), (0.826, -0.524, 0.735), r=0.004, seg=1),                    # its ends
            s.rbox((0.045, 0.012, 0.09), (0.826, -0.156, 0.735), r=0.004, seg=1),
            s.rbox((0.03, 0.17, 0.24), (0.85, -0.64, 0.80), r=0.01, seg=1)]                          # kick panel
    parts = []
    for bm in card:
        parts += s.mirror_x(bm)
    return parts


def cab_carpet():
    """CabCarpet: the floor pan, the toe board, the transmission tunnel."""
    tunnel = s.loft([(-0.76, 0.17, 0.14, 2.6, 0, -0.72), (-0.50, 0.155, 0.12, 2.6, 0, -0.705),
                     (-0.15, 0.135, 0.10, 2.6, 0, -0.685), (0.22, 0.12, 0.08, 2.6, 0, -0.67)], seg=32, axis="Y")
    return [s.rbox((1.74, 0.98, 0.1), (0, -0.25, 0.60), r=0.01, seg=1),
            prism(TOE, "X", -0.85, 0.85, r=0.01, seg=1), tunnel]


def cab_floor():
    """CabFloor (rubber): the ribbed mats on the pan and up the toe board, the gear lever's boot, the handbrake's grip."""
    parts = []
    for x in SEAT_X:
        parts.append(s.rbox((0.44, 0.49, 0.012), (x, -0.285, 0.655), r=0.004, seg=1))
        for sx in (-1, 1):                                                                    # the mat's raised lip
            parts.append(s.rbox((0.018, 0.47, 0.016), (x + sx * 0.212, -0.29, 0.662), r=0.006, seg=2))
        parts.append(s.rbox((0.44, 0.018, 0.016), (x, -0.04, 0.662), r=0.006, seg=2))
        parts.append(on_toe((0.44, 0.17, 0.012), x, -0.60, 0.004))
        for k in range(6):
            parts.append(s.rbox((0.36, 0.014, 0.008), (x, -0.48 + k * 0.07, 0.6635), r=0.003, seg=1))
        for k in range(2):
            parts.append(on_toe((0.36, 0.014, 0.008), x, -0.57 - k * 0.06, 0.011))
    # the gear lever's boot: a soft bellows narrowing up the lever, its folds deeper low down
    boot = [(0.072, 0.0)]
    for k in range(1, 15):
        t = k / 14
        fold = (0.006 - 0.003 * t) * math.cos(k * math.pi)
        boot.append((0.068 - 0.05 * t ** 0.8 + fold, 0.105 * t))
    boot.append((0.0, 0.107))
    parts.append(s.lathe(boot, seg=24, loc=(0, -0.40, 0.832)))
    parts.append(s.tube([(0, 0.07, 0.852), (0, 0.15, 0.868)], 0.016, res=1, smooth=False))
    return parts


def pedals_steel():
    """CabSteel_Driver: the clutch's and the brake's arms and backing plates with their brackets under the dash, the
    accelerator's hinge."""
    parts = []
    rot = (math.radians(30), 0, 0)
    for x, w in PEDALS:
        parts.append(s.rbox((0.03, 0.05, 0.04), (x, -0.68, 0.905), r=0.006, seg=1))                       # bracket
        parts.append(s.tube([(x, -0.68, 0.90), (x, -0.665, 0.845), (x, -0.615, 0.805), (x, -0.572, 0.795)], 0.009,
                            res=1, segments_per=4))
        parts.append(s.rbox((w + 0.008, 0.008, 0.08), (x, -0.565, 0.80), r=0.003, seg=1, rot=rot))
    parts.append(s.rcyl(0.009, 0.07, (GAS_X, -0.50, 0.655), axis="X", seg=10, r=0.003, bevel_seg=1))
    return parts


def pedals_rubber():
    """CabFloor_Driver: the pedals' ribbed rubber pads, the accelerator's plate."""
    parts = []
    n = Vector((0, math.cos(math.radians(30)), math.sin(math.radians(30))))
    up = Vector((0, -math.sin(math.radians(30)), math.cos(math.radians(30))))
    for x, w in PEDALS:
        pad = Vector((x, -0.558, 0.804))
        parts.append(s.rbox((w, 0.014, 0.074), pad, r=0.006, seg=2, rot=(math.radians(30), 0, 0)))
        for k in (-1.5, -0.5, 0.5, 1.5):
            parts.append(s.rbox((w - 0.016, 0.005, 0.006), pad + n * 0.007 + up * (k * 0.016), r=0.002, seg=1,
                                rot=(math.radians(30), 0, 0)))
    gas_n = Vector((0, math.cos(math.radians(35)), math.sin(math.radians(35))))
    gas_up = Vector((0, -math.sin(math.radians(35)), math.cos(math.radians(35))))
    gas = Vector((GAS_X, -0.50, 0.655)) + gas_up * 0.105
    parts.append(s.rbox((0.06, 0.01, 0.19), gas, r=0.004, seg=1, rot=(math.radians(35), 0, 0)))
    for k in range(-3, 4):
        parts.append(s.rbox((0.048, 0.004, 0.004), gas + gas_n * 0.005 + gas_up * (k * 0.024), r=0.0015, seg=1,
                            rot=(math.radians(35), 0, 0)))
    return parts


def ignition():
    """CabChrome_Driver: the ignition lock on the shroud, on the driver's right of the column."""
    return [s.rcyl(0.015, 0.03, STEER_HUB - STEER_AXIS * 0.2 + Vector((-0.06, 0, 0)), axis="X", seg=12, r=0.004,
                   bevel_seg=1)]


def cab_steel():
    """CabSteel: the gear lever, the handbrake lever, the sun visors' rods."""
    parts = []
    parts.append(s.tube([(0, -0.40, 0.90), (0, -0.392, 0.97), (0, -0.37, 1.02), (0, -0.358, 1.08)], 0.0095, res=1, segments_per=4))
    parts.append(s.tube([(0, -0.08, 0.80), (0, 0.04, 0.84), (0, 0.10, 0.858)], 0.011, res=1, segments_per=4))
    for sx in (-1, 1):
        parts.append(s.tube([(sx * 0.205, -0.326, 1.741), (sx * 0.585, -0.326, 1.741)], 0.006, res=1, smooth=False))
        parts.append(s.rbox((0.022, 0.022, 0.02), (sx * 0.2, -0.32, 1.752), r=0.005, seg=1))
    return parts


def cab_chrome():
    """CabChrome: the dials' bezels, the knobs' pointers, the lighter, the glovebox latch, the door handles, window cranks
    and lock knobs, the headrests' posts, the mirror's glass."""
    parts = []
    for dx, r in DIALS:
        parts.append(orient(torus(r + 0.003, 0.0045, 28, 6), POD_N, pod(dx, 0.003, 0)))
    for x in (-0.09, 0.0, 0.09):                                                             # the knobs' pointers
        parts.append(s.rbox((0.003, 0.004, 0.012), (x, -0.5115, 0.963), r=0.001, seg=1))
    parts.append(s.rcyl(0.014, 0.012, (0, -0.531, 0.895), axis="Y", seg=14, r=0.003, bevel_seg=1))
    parts.append(s.rbox((0.06, 0.012, 0.016), (0.47, -0.534, 1.045), r=0.005, seg=1))
    door = [s.rbox((0.016, 0.10, 0.018), (0.828, 0.04, 1.15), r=0.006, seg=1),                     # inside handle
            s.rcyl(0.02, 0.012, (0.828, -0.16, 1.06), axis="X", seg=14, r=0.003, bevel_seg=1),        # crank boss
            s.rbox((0.01, 0.014, 0.085), (0.818, -0.16, 1.02), r=0.004, seg=1),                     # crank arm
            s.rcyl(0.011, 0.035, (0.80, -0.16, 0.985), axis="X", seg=12, r=0.004, bevel_seg=1),       # crank knob
            s.rcyl(0.007, 0.04, (0.845, 0.13, 1.255), seg=10, r=0.003, bevel_seg=1)]                  # lock knob
    for bm in door:
        parts += s.mirror_x(bm)
    for x in SEAT_X:
        for dx in (-0.07, 0.07):
            parts.append(s.rcyl(0.006, 0.09, (x + dx, 0.205, 1.30), seg=8, r=0.002, bevel_seg=1))
    parts.append(s.rbox((0.205, 0.006, 0.046), (0, -0.3045, 1.654), r=0.008, seg=1))                    # the mirror's glass
    return parts


def cab_liner():
    """CabLiner: the headliner under the roof with two seams across it, the sun visors folded up against it."""
    liner = s.rbox((1.70, 0.53, 0.022), (0, -0.045, 1.756), r=0.008, seg=1)
    for gy in (-0.17, 0.08):
        s.groove(liner, "Y", gy, 0.008, 0.003)
    return [liner] + s.mirror_x(s.rbox((0.36, 0.16, 0.024), (0.40, -0.245, 1.736), r=0.01, seg=2))


def cab_dark():
    """The cab's dark bits (in Dark): the defroster's slot, the vents' throats, the radio pocket's back, the glovebox's
    seal, the switches, the door handles' cups, the speakers, the seats' pedestals."""
    parts = [s.rbox((1.3, 0.035, 0.012), (0, -0.725, 1.1954), r=0.004, seg=1, rot=(math.radians(-12), 0, 0)),
             s.rbox((0.31, 0.012, 0.105), (0, -0.585, 1.046), r=0.003, seg=1),
             s.rbox((0.392, 0.006, 0.132), (0.47, DASH_FACE_Y + 0.001, 1.005), r=0.004, seg=1)]
    parts += s.mirror_x(s.rbox((0.12, 0.012, 0.045), (0.075, -0.538, 1.135), r=0.003, seg=1))
    parts += needle_caps()
    for x in (-0.745, 0.745):
        parts.append(s.rcyl(0.036, 0.012, (x, DASH_FACE_Y, 1.02), axis="Y", seg=20, r=0.002, bevel_seg=1))
    for x in (-0.11, -0.07, 0.07, 0.11):
        parts.append(s.rbox((0.03, 0.012, 0.018), (x, -0.533, 0.895), r=0.003, seg=1))
    for bm in (s.rbox((0.012, 0.14, 0.05), (0.838, 0.04, 1.15), r=0.004, seg=1),
               s.rcyl(0.058, 0.006, (0.835, -0.63, 0.80), axis="X", seg=20, r=0.002, bevel_seg=1)):
        parts += s.mirror_x(bm)
    for x in SEAT_X:
        parts.append(s.rbox((0.40, 0.36, 0.06), (x, -0.01, 0.625), r=0.01, seg=1))
    return parts


def gauges():
    """PrintGauges_Driver: the dials' printed face in the pod, mapped whole onto car_dials.png (u to the driver's right)."""
    obj = s.part("PrintGauges" + DRIVER, [s.rbox((GAUGE_W, 0.004, GAUGE_H), pod(), r=0.001, seg=1, rot=(POD_TILT, 0, 0))])
    me = obj.data
    uv = me.uv_layers.active.data
    for poly in me.polygons:
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co - POD
            uv[li].uv = (0.5 - p.x / GAUGE_W, 0.5 + p.dot(POD_U) / GAUGE_H)
    return obj


def needles():
    """EyeNeedle<dial>_Driver: the dials' needles, each a part of its own standing straight up its dial, its origin on the
    dial's hub (CarDash turns it, CarGauges says how far); the small dials' hubs sit low, as the sheet has them
    (generate_car_dials.py arc_dial)."""
    out = []
    for (dx, r), name in zip(DIALS, ("Fuel", "Revs", "Speed", "Heat")):
        big = name in ("Revs", "Speed")
        hub, length = pod(dx, 0.0045, 0 if big else -0.25 * r), (0.84 if big else 0.72) * r
        w = 0.0017
        blade = [(-w, -0.2 * length), (w, -0.2 * length), (w * 0.9, 0.5 * length), (0.0005, length), (-0.0005, length), (-w * 0.9, 0.5 * length)]
        bm = bmesh.new()
        low, top = ([bm.verts.new(hub + Vector((x, 0, 0)) + POD_U * u + POD_N * n) for x, u in blade] for n in (0.0, 0.0012))
        bm.faces.new(top)
        bm.faces.new(list(reversed(low)))
        for k in range(len(blade)):
            q = (k + 1) % len(blade)
            bm.faces.new((low[k], low[q], top[q], top[k]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        out.append(set_pivot(s.part("EyeNeedle" + name + DRIVER, [bm]), hub))
    return out


def needle_caps():
    """The needles' hubs' caps (Dark: the dials lie evenly either side of the pod's middle, so a mirrored car's fit too)."""
    return [orient(s.rcyl(0.0055 if r > 0.04 else 0.0045, 0.004, (0, 0, 0), seg=14, r=0.0012, bevel_seg=1), POD_N,
                   pod(dx, 0.0062, 0 if r > 0.04 else -0.25 * r)) for dx, r in DIALS]


def tell_tale():
    """EyeTell: the high-beam lens low between the big dials."""
    lens = s.rcyl(0.006, 0.006, (0, 0, 0), seg=12, r=0.002, bevel_seg=1)
    return [orient(lens, POD_N, pod(0, 0.003, TELL))]


def interior():
    """The cab's parts, each its own material (SewerBuilder.PaintCar). What is laid out for the driver's own hands and
    feet (the printed dials, the pedals, the ignition) is its own part named …_Driver with its origin on the driver's
    centre line: the left-hand car, the model mirrored, carries these over to its driver's side without reflecting them
    (CarLook.Mirror) — the figures read, the accelerator stays under the right foot."""
    driver = [gauges(), s.part("CabSteel" + DRIVER, pedals_steel()), s.part("CabFloor" + DRIVER, pedals_rubber()),
              s.part("CabChrome" + DRIVER, ignition())]
    for obj in driver:
        set_pivot(obj, (SEAT_X[0], 0, 0))
    return [s.part("CabDash", cab_dash()), s.part("CabPanel", cab_panel()), s.part("CabCarpet", cab_carpet()),
            s.part("CabFloor", cab_floor()), s.part("CabSteel", cab_steel()), s.part("CabChrome", cab_chrome()),
            s.part("CabLiner", cab_liner()), s.part("EyeTell", tell_tale())] + driver + needles()


# --------------------------------------------------------------------------- glass, seats, lights

def glass():
    tilt = -math.atan2(0.44, 0.55)
    parts = [s.rbox((1.74, 0.014, 0.74), (0, -0.52, 1.515), r=0.005, seg=1, rot=(tilt, 0, 0)),   # windshield
             s.rbox((1.72, 0.012, 0.56), (0, 0.235, 1.505), r=0.004, seg=1)]                       # rear window
    side = prism([(-0.71, 1.235), (0.17, 1.235), (0.17, 1.785), (-0.27, 1.785)], "X", 0.885, 0.9, r=0.003, seg=1)
    parts += s.mirror_x(side)
    parts += s.mirror_x(s.rbox((0.05, 0.012, 0.13), (1.045, -0.586, 1.36), r=0.004, seg=1))       # mirror glass
    return parts


def pillow(size, crown, face, seams, seam_axis):
    """A padded cushion at the origin: a rounded box whose big `face` ("top": +z, "front": -y) is gridded and bulges by
    `crown` in its middle, the pleats' seams pulled in across it (at `seams` along `seam_axis`)."""
    bm = s.rbox(size, r=0.04, seg=3)
    hx, hy, hz = (v / 2 for v in size)
    if face == "top":
        big = [f for f in bm.faces if f.normal.z > 0.99]
    else:
        big = [f for f in bm.faces if f.normal.y < -0.99]
    edges = list({e for f in big for e in f.edges})
    bmesh.ops.subdivide_edges(bm, edges=edges, cuts=5, use_grid_fill=True)
    for v in bm.verts:
        if face == "top" and v.co.z > hz - 1e-4:
            v.co.z += crown * max(0.0, 1 - (v.co.x / hx) ** 2) * max(0.0, 1 - (v.co.y / hy) ** 2)
        elif face == "front" and v.co.y < -hy + 1e-4:
            v.co.y -= crown * max(0.0, 1 - (v.co.x / hx) ** 2) * max(0.0, 1 - (v.co.z / hz) ** 2)
    for g in seams:
        s.groove(bm, seam_axis, g, 0.01, 0.005)
    return bm


def seats():
    """Two vinyl buckets: a crowned, pleated cushion (its top at z 0.75, where a sitter's seat point is) with a rolled
    front edge and side bolsters, a thick crowned backrest leaning back 9 degrees with its own bolsters, a headrest on two
    posts (CabChrome: cab_chrome), the pedestal under it dark (cab_dark); the door cards' pleated vinyl inserts."""
    parts = []
    lean_back = (math.radians(-9), 0, 0)
    for x in SEAT_X:
        parts.append(s.place(pillow((0.40, 0.44, 0.11), 0.016, "top", (-0.11, -0.03, 0.05, 0.13), "Y"), (x, -0.01, 0.687)))
        parts.append(s.rcyl(0.045, 0.40, (x, -0.212, 0.702), axis="X", seg=16, r=0.02, bevel_seg=2))  # rolled front
        back = pillow((0.40, 0.15, 0.56), 0.02, "front", (-0.17, -0.07, 0.03, 0.13), "Z")
        parts.append(s.place(back, (x, 0.145, 1.01), lean_back))
        for sx in (-1, 1):
            parts.append(s.rbox((0.08, 0.44, 0.11), (x + sx * 0.21, -0.005, 0.71), r=0.045, seg=3))     # cushion bolsters
            parts.append(s.place(s.rbox((0.08, 0.17, 0.52), r=0.045, seg=3), (x + sx * 0.21, 0.125, 1.0), lean_back))
        parts.append(s.rbox((0.26, 0.085, 0.14), (x, 0.205, 1.40), r=0.04, seg=3))                  # headrest
    insert = s.rbox((0.012, 0.56, 0.20), (0.838, -0.32, 1.06), r=0.004, seg=1)                     # the door cards' vinyl
    for gy in (-0.48, -0.40, -0.32, -0.24, -0.16):
        s.groove(insert, "Y", gy, 0.008, 0.003)
    return parts + s.mirror_x(insert)


def head_lights():
    return s.mirror_x(s.rcyl(0.095, 0.04, (0.70, -2.345, 0.92), axis="Y", seg=14, r=0.012, bevel_seg=1))


def tail_lights():
    parts = s.mirror_x(s.rbox((0.07, 0.04, 0.26), (0.89, 2.43, 1.08), r=0.012, seg=1))
    return parts


def spot_lights():
    return [s.rcyl(0.07, 0.02, (x, 0.262, 2.075), axis="Y", seg=14, r=0.006, bevel_seg=1) for x in (-0.6, 0.6)]


def dome_light():
    """The cab's dome light under the roof, over the seats' middle: a warm lens (EyeDome)."""
    return [s.rbox((0.13, 0.08, 0.02), (0, -0.12, 1.736), r=0.009, seg=2)]


def dome_bezel():
    """Its dark plastic frame against the headliner and its rocker switch (DarkDome)."""
    return [s.rbox((0.19, 0.115, 0.014), (0, -0.12, 1.741), r=0.012, seg=2),
            s.rbox((0.022, 0.014, 0.012), (0.08, -0.12, 1.731), r=0.004, seg=1)]


# --------------------------------------------------------------------------- build and export

def build():
    s.clear_scene()
    objs = [s.part("Body", body()), s.part("Accent", accent()), s.part("Dark", dark()), s.part("Glass", glass()),
            s.part("Seat", seats()), s.part("EyeHead", head_lights()), s.part("EyeTail", tail_lights()),
            s.part("EyeSpot", spot_lights()), s.part("EyeDome", dome_light()), s.part("DarkDome", dome_bezel())]
    objs += [wheel("AccentWheelFL", -1, -AXLE_Y), wheel("AccentWheelFR", 1, -AXLE_Y),
             wheel("AccentWheelRL", -1, AXLE_Y), wheel("AccentWheelRR", 1, AXLE_Y)]
    objs += [steering(), grinder()]
    objs += interior()
    return objs


if __name__ == "__main__":
    root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.getcwd(), "Assets", "_Game",
                                                                                   "Art", "Models")
    objs = build()
    bpy.context.view_layer.update()  # pivots moved: meshfix reads matrix_world
    meshfix.fix_objects(objs, floor=False, name="pickup", pinned=lambda n: n.startswith(PIVOTS) or n.endswith(DRIVER))
    s.export_fbx(os.path.join(root, "Car", "pickup.fbx"), objs)
