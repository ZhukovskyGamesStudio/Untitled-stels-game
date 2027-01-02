"""The team's minibus (CarSettings.Van, beside the pickup): a van like a route-taxi GAZelle, muted green, that the team
rebuilt for itself — a wider, longer and higher body one walks upright in. Here are its measures, the bend of its body
(form()) and everything of the car that is none of its outside, its cab's fittings or the saloon's things: the linings, the floor,
the pedals, the dials, the underbody, the engine bay.
  its outside — the sheet, the glass, the lamps, every fitting, the wheels — is the package minibus/, baked onto its own
  maps: Models/Car/van_outside.fbx;
  the cab's seats, dash, steering wheel, levers and belts and the doors' cards are minibus/cab.py, baked likewise
  (minibus/inside.py): Models/Car/van_cab.fbx;
  the couch and the luggage over it are minibus/saloon.py, baked likewise: Models/Car/van_saloon.fbx;
  what else stands in the saloon (the AI's terminal, the workbench, the cabinet, the loot's shelves, the screens, the lamps) is
  van_interior.py: Models/Car/van_interior.fbx.
VanBuilder puts the five together.

What it is: a short sloping bonnet ahead of a tall box body on a 3.7 m wheelbase; a steep windscreen, two hinged cab
doors with the front wheel arch cut into their bottom corner, a sliding door on the kerb side behind the passenger's door,
two hinged rear doors, both as high as a standing person; saloon windows only behind the couch, blind sheet elsewhere.
Under it a ladder frame, the fuel tank, the spare wheel slung under the tail.
What makes the cab read: the dark dash under the pale headliner, the ribbed rubber floor.

Here the engine's place under the bonnet is the shredder's (van_shredder.py: a twin-shaft shredder with its gearbox and
motor; a radiator in front of it, the battery and the washer bottle beside it): in the cab the driver's seat with the gear
console, its lever and the handbrake on its right, the passenger's seat by the other door and the way to the saloon
between them (no wall); a moulded dash with a gauge cowl (the pickup's printed dials) on a plinth over the column, a
centre stack with the radio's DIN pocket, a glovebox. The rear wheels' housings rise out of the floor by the walls.

Everything is laid out square and then given the body's roundness by one function (form(), form_all()): the outside
bends together — the sheet, its glass, seals, trims and doors —, the linings inside follow the walls' lean only. After a
change of a measure or of form() the outside is baked anew (minibus/build.py, minibus/export.py).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/van.py -- Assets/_Game/Art/Models
      (writes <root>/Car/van.fbx)
Look: Tools/Blender/car_check.py <out> <root>/Car/van.fbx --extra <root>/Car/van_outside.fbx (views and close-ups coloured
      by part, part-against-part and occupants' intersections)

Built left-hand drive (unlike the pickup: Car.LeftHandModel): the script lays it out with the driver at -x (as car.py
does) and mirrors the whole van across x at the end (to_left_hand), so the driver ends at Blender +x = Unity -x. What is
laid out for the driver's own hands and feet (the printed dials, the pedals, the ignition: …_Driver, CarLook.DriverPart)
is moved over, not reflected, so the dials read and the accelerator stays at the right foot. The coordinates below are
the script's own, before that mirror: Unity x = this x, Unity z = -y.

Contract (metres, Blender: front -Y = Unity +Z, z up, origin on the ground, the front axle at -1.65):
  length 6.4 (y -2.75 .. +3.65, the bumpers past it), width 2.36, roof z 2.68, floor top z 0.55, the headliner's
  underside z 2.56: 2.01 m to stand in; the walls' lining at x +-1.105, the rear doors' at y 3.585
  wheels r 0.36, width 0.22, centres x = +-1.02, y = -1.65 (front) / +2.05 (rear), z 0.36
  the driver at x -0.62, the sliding door on the passenger's side (+x), y -0.69 .. 0.36; it and the rear doors open to
  z 2.44; a right-hand car is this mirrored back (CarLook.Mirror)
  seats (SEATS): the driver, the passenger; cushion tops z 0.98
  steering wheel hub STEER_HUB facing the driver, the pickup's rim and column tilt (CarLook.RimRadius, SteeringAxis);
  the gauge cowl's dials POD
  the floor: its top FLOOR_Z; the rear housings x +-(0.86 .. 1.12), y 1.575 .. 2.525, top z 0.85
  the radio's DIN pocket: the pickup's (car.cab_dash) moved by RADIO_SHIFT; the dash top over the glovebox PANIC
  the bonnet (DoorBonnet) hinged at (0, -1.965, 1.128) about x; the shredder's mouth (0, -2.40, 0.93), the drums
  AccentHopperGrinder (the back one) and AccentHopperGrinder2 at (0, -2.40 +- 0.0825, 0.775) spinning about x
Parts and their materials (SewerBuilder.PaintCar: by name prefix; Cab<X>… wears Car<X>): Dark, EyeTell, PrintGauges_Driver,
CabWall, CabMirror, CabCarpet, CabFloor, CabChrome, CabLiner; the pivots: the drums (CabSteelBayCutters, CabChromeBayEdges turn
with them), the needles EyeNeedle…_Driver and the pedals CabSteel/CabFloor Gas, Brake, Clutch _Driver on their hinges. What
rides on a door of the outside (DOORS, each with its origin on its hinge: VanBuilder, CarOpening) is a part of its own named
<Role><Door> (DarkDoorRearR) that the builder hangs under it.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import car  # noqa: E402  (its helpers: prism, arc, orient, torus, set_pivot, pillow, the steering wheel, the dials)
import meshfix  # noqa: E402
import shapes as s  # noqa: E402
import van_shredder  # noqa: E402  (what stands under the bonnet)

NOSE_Y, TAIL_Y = -2.75, 3.65
HALF_W = 1.18
SKIN = 0.04                 # the body's sheet with its frame
IN_X = HALF_W - SKIN        # the sheet's inner face
WHEEL_R, WHEEL_W, WHEEL_X = 0.36, 0.22, 1.02
FRONT_Y, REAR_Y = -1.65, 2.05
ARCH_R = 0.44
SILL_Z = 0.40
FLOOR_Z = 0.55
BELT_Z = 1.25
WIN_TOP = 2.02
ROOF_Z = 2.68
CEIL_Z = 2.56              # the headliner's underside
ROOF_IN = 1.08              # the roof's hollow inside: half its width
SCREEN_BASE = (-1.95, 1.15)
SCREEN_TOP = (-1.351, WIN_TOP)
FRONT_DOOR = (-1.90, -0.79)   # the cab doors' span along the body
COWL_Y = -1.906               # the wings and the cowl run back to the doors' front edges
B_PILLAR = (-0.78, -0.70)
SLIDE = (-0.69, 0.36)         # the sliding door's opening (+x)
DOOR_TOP = 2.44               # the sliding and the rear doors reach this high: one steps in upright (1.89 over the floor)
REAR_POST = 1.05              # the rear doors meet the corner posts here
CAB_Y = -0.95                 # the cab's seats
DRIVER_X = -0.62
CUSHION_Z = 0.98            # (0.43 over the floor: the eyes at 1.76, 0.16 under the windscreen's top; a body seated as the game seats it: the thighs a little into the cushion, the soles on the floor)
# (x, y, width): the driver, the passenger by the window; between them the way to the front. The other four sit on the
# couch along the driver's side (minibus/saloon.py)
SEATS = [(DRIVER_X, CAB_Y, 0.48), (0.72, CAB_Y, 0.50)]
REAR_HINGES = (0.70, 1.62, 2.26)
WELL_Z = 0.43                # the step's top inside the sliding door
HOUSING_X, HOUSING_TOP = 0.86, 0.85       # the wheels' housings inside: their inner face, their top
HOUSING_OUT = IN_X - 0.02                  # their outer face, into the walls' lining
ARCH_IN = 0.45                             # the housings' arch inside (round the wheel's axle)
BONNET_HINGE = (-1.965, 1.128)
MOUTH = Vector((0, -2.40, 0.93))
BAY = ((-2.69, -2.10), 0.56)         # the engine bay under the bonnet: along y, its floor
STEER_HUB = Vector((DRIVER_X, CAB_Y - 0.48, 1.32))     # (as far before the seat as the pickup's: nearer, the rim was at the driver's chin)
# the gauge cowl's dials: over the column on a plinth grown from the dash top, under the windscreen (the pickup's car.POD
# frame and printed face)
POD = Vector((DRIVER_X, -1.550, 1.475))      # (so high that the driver reads them over the rim: CarDriverPictures)
# the centre stack and its radio pocket are the pickup's (car.cab_dash) moved by this (car_upgrades.py RADIO goes with it)
RADIO_SHIFT = Vector((0, -1.10, 0.05))
# the panic button's place on the dash top over the glovebox (car_upgrades.py PANIC: the pickup's (0.42, -0.62, 1.16))
PANIC = Vector((0.66, -1.75, 1.226))
TOE_Y = -1.66                        # the toe board's foot: the seated feet reach y -1.63
FRONT_TUB = (0.895, 1.125)           # the front wheels' tubs in the cab, across (the tyre's inner face at 0.76)
CONSOLE = ((-0.355, -0.195), (-1.70, -1.24), 0.82)   # the gear console between the driver and the double seat: x, y, its top
GEAR_X = (CONSOLE[0][0] + CONSOLE[0][1]) / 2
GEAR_ROOT = Vector((GEAR_X, -1.42, CONSOLE[2]))      # the gear lever's boot on it
GEAR_KNOB = Vector((GEAR_X, -1.30, 1.13))
BRAKE_ROOT = Vector((GEAR_X - 0.045, -1.33, CONSOLE[2]))     # the handbrake behind it
DOORS = ("DoorFront0", "DoorFront1", "DoorSlide", "DoorRearL", "DoorRearR", "DoorBonnet")
PIVOTS = ("AccentHopperGrinder", "CabSteelBayCutters", "CabChromeBayEdges")
DRIVER = car.DRIVER
# the saloon's windows are behind the couch; the workshop's side and all behind the couch is blind sheet
PANES = {-1: [(B_PILLAR[1], 0.30), (0.38, 1.10), (1.18, 1.86)], 1: []}
POSTS = {-1: [(0.30, 0.38), (1.10, 1.18), (1.86, TAIL_Y - 0.12)], 1: [(SLIDE[1] + 0.008, TAIL_Y - 0.12)]}
WALL_JOINTS = {-1: (0.34, 1.14, 1.93, 2.76), 1: (1.51, 2.62)}      # where the walls' plywood sheets meet


def screen_y(z):
    """The windscreen's (and the A-pillar's) line: y at this height."""
    (y0, z0), (y1, z1) = SCREEN_BASE, SCREEN_TOP
    return y0 + (z - z0) * (y1 - y0) / (z1 - z0)


def arch(cy, t0, t1, n=9):
    return car.arc(cy, 0.36, ARCH_R, t0, t1, n)


def arch_angle(cy, y, z):
    return math.atan2(z - 0.36, y - cy)


def side_x(sign):
    """The body side's sheet across x: outer face at the full width."""
    return (sign * (HALF_W - SKIN), sign * HALF_W) if sign > 0 else (-HALF_W, -HALF_W + SKIN)


def ring_x(x, y0, y1, z0, z1, w, t, r=0.004):
    """A rectangular frame in the plane x = const (a window's rubber seal): bars w wide, t thick."""
    return [s.rbox((t, y1 - y0 + w, w), (x, (y0 + y1) / 2, z0), r=r, seg=1),
            s.rbox((t, y1 - y0 + w, w), (x, (y0 + y1) / 2, z1), r=r, seg=1),
            s.rbox((t, w, z1 - z0), (x, y0, (z0 + z1) / 2), r=r, seg=1),
            s.rbox((t, w, z1 - z0), (x, y1, (z0 + z1) / 2), r=r, seg=1)]


def ring_z(z, x0, x1, y0, y1, w, t, r=0.006):
    """The same lying flat at height z (the roof hatch's frame)."""
    return [s.rbox((x1 - x0 + w, w, t), ((x0 + x1) / 2, y0, z), r=r, seg=1),
            s.rbox((x1 - x0 + w, w, t), ((x0 + x1) / 2, y1, z), r=r, seg=1),
            s.rbox((w, y1 - y0, t), (x0, (y0 + y1) / 2, z), r=r, seg=1),
            s.rbox((w, y1 - y0, t), (x1, (y0 + y1) / 2, z), r=r, seg=1)]


def rounded(points, radius, seg=6):
    """A polygon (2D, in order) with its corners rounded."""
    out, n = [], len(points)
    for k in range(n):
        a, b, c = (Vector(points[(k + d) % n]) for d in (-1, 0, 1))
        u, w = (a - b), (c - b)
        half = u.angle(w) / 2
        run = min(radius / math.tan(half), 0.49 * u.length, 0.49 * w.length)
        p0, p1 = b + u.normalized() * run, b + w.normalized() * run
        for j in range(seg + 1):
            f = j / seg
            out.append(tuple(p0.lerp(b, f).lerp(b.lerp(p1, f), f)))
    return out


def inset(points, by):
    """A convex polygon (2D, in order) drawn in by `by`."""
    n, out = len(points), []
    mid = sum((Vector(p) for p in points), Vector((0, 0))) / n
    lines = []
    for k in range(n):
        a, b = Vector(points[k]), Vector(points[(k + 1) % n])
        d = (b - a).normalized()
        no = Vector((-d.y, d.x))
        if no.dot(mid - a) < 0:
            no = -no
        lines.append((a + no * by, d))
    for k in range(n):
        (a, d), (b, e) = lines[k - 1], lines[k]
        f = (b - a).cross(e) / d.cross(e)
        out.append(tuple(a + d * f))
    return out


# --------------------------------------------------------------------------- the body

def shredder():
    """Under the bonnet where the engine would be: the twin-shaft shredder (van_shredder.py: its two drums their own
    parts, AccentHopperGrinder and AccentHopperGrinder2, with the cutters and the edges that turn with them); the bay's
    dark floor, the radiator behind the grille, the battery, the washer bottle, the bonnet's catch and folded stay."""
    (y0, y1), floor = BAY
    bay = [s.rbox((2 * HALF_W - 0.1, y1 - y0 - 0.01, 0.04), (0, (y0 + y1) / 2, floor + 0.02), r=0.005, seg=1)]
    core = s.rbox((1.10, 0.03, 0.27), (0, -2.672, 0.735), r=0.004, seg=1)
    for z in [0.62 + 0.02 * k for k in range(12)]:
        s.groove(core, "Z", z, 0.006, 0.003)
    bay += [core, s.rbox((1.16, 0.04, 0.025), (0, -2.672, 0.88), r=0.006, seg=1)]
    steel = [s.rbox((0.05, 0.03, 0.05), (0, -2.665, 0.92), r=0.006, seg=1),
             s.tube([Vector((-0.85, -2.62, 0.615)), Vector((-0.85, -2.15, 0.615))], 0.007, res=1, smooth=False)]
    steel += [s.rcyl(0.012, 0.03, (0.62, -2.50 + dy, floor + 0.24), seg=10, r=0.003, bevel_seg=1) for dy in (-0.05, 0.05)]
    battery = [s.rbox((0.24, 0.17, 0.17), (0.70, -2.50, floor + 0.125), r=0.012, seg=2),
               s.rbox((0.25, 0.18, 0.02), (0.70, -2.50, floor + 0.215), r=0.006, seg=1)]
    bottle = [s.rbox((0.14, 0.12, 0.17), (-0.72, -2.22, floor + 0.125), r=0.025, seg=2)]
    bay.append(s.rcyl(0.025, 0.025, (-0.72, -2.22, floor + 0.22), seg=12, r=0.006, bevel_seg=1))
    for pts, r in (([(-0.72, -2.22, floor + 0.23), (-0.73, -2.15, floor + 0.27), (-0.55, -2.125, floor + 0.24), (-0.20, -2.115, floor + 0.20)], 0.007),
                   ([(-0.86, -2.125, floor + 0.17), (-0.30, -2.12, floor + 0.12), (0.30, -2.12, floor + 0.13), (0.80, -2.14, floor + 0.16), (0.90, -2.21, floor + 0.17), (0.90, -2.40, floor + 0.21), (0.76, -2.52, floor + 0.255), (0.62, -2.55, floor + 0.250)], 0.010),
                   ([(0.62, -2.45, floor + 0.235), (0.50, -2.30, floor + 0.20), (0.45, -2.16, floor + 0.14), (0.40, -2.115, floor + 0.13)], 0.009),
                   ([(-0.50, -2.655, 0.84), (-0.66, -2.60, 0.86), (-0.76, -2.40, 0.76), (-0.62, -2.18, 0.70), (-0.50, -2.115, 0.72)], 0.019)):
        bay.append(s.tube([Vector(p) for p in pts], r, res=2, smooth=True, segments_per=6))                  # hoses and the loom along the scuttle
    objs, more = van_shredder.build(MOUTH, floor)
    return objs + [s.part("CabSteelBay", steel), s.part("CabDashBay", battery), s.part("CabPanelBay", bottle)], bay + more


# --------------------------------------------------------------------------- the doors' insides

def rear_lip():
    """DarkDoorRearR: the rubber lip over the rear leaves' meeting edge, on the right one (the doors themselves and their cards: minibus/)."""
    return [s.rbox((0.034, 0.008, DOOR_TOP - SILL_Z - 0.06), (0.004, TAIL_Y - SKIN - 0.002, (SILL_Z + DOOR_TOP) / 2), r=0.003, seg=1)]


# --------------------------------------------------------------------------- under the body

STEP_Z = 0.265                      # the step's top under the sliding door


def dark():
    """Black: the underbody (the floor's pan, the ladder frame, the fuel tank, the springs), the rubber behind every door's
    seam, the wheels' housings."""
    parts = [s.rbox((1.40, TAIL_Y - SCREEN_BASE[0] - 0.1, 0.15), (0, (TAIL_Y + SCREEN_BASE[0]) / 2, FLOOR_Z - 0.125), r=0.02, seg=1),
             s.rbox((0.44, 0.80, 0.20), (-0.71, 0.20, 0.33), r=0.03, seg=2)]                                 # the fuel tank
    for sign in (-1, 1):
        parts.append(s.rbox((0.08, 6.05, 0.12), (sign * 0.48, 0.50, 0.36), r=0.01, seg=1))                 # the frame's rails
        parts.append(s.rbox((0.06, 1.0, 0.04), (sign * 0.55, REAR_Y, 0.28), r=0.012, seg=2))              # the springs
    # the rubber the doors shut against, behind every seam: no daylight through it — before the cab doors the whole
    # bulkhead under the cowl, the B-pillar's, the sliding door's all round, the rear doors' on the corner posts and over them
    parts.append(s.rbox((2 * IN_X - 0.006, 0.024, 0.42), (0, COWL_Y + 0.010, 0.925), r=0.0, seg=1))
    tall, mid = DOOR_TOP - SILL_Z - 0.04, (DOOR_TOP + SILL_Z) / 2
    parts.append(s.rbox((0.010, 0.06, WIN_TOP - SILL_Z - 0.06), (-(IN_X - 0.006), -0.785, (WIN_TOP + SILL_Z) / 2), r=0.003, seg=1))
    parts.append(s.rbox((0.010, 0.145, tall), (IN_X - 0.006, -0.741, mid), r=0.003, seg=1))
    parts.append(s.rbox((0.010, 0.036, tall), (IN_X - 0.006, SLIDE[1] + 0.016, mid), r=0.003, seg=1))
    parts.append(s.rbox((0.010, SLIDE[1] - SLIDE[0] + 0.05, 0.036), (IN_X - 0.006, sum(SLIDE) / 2, DOOR_TOP + 0.010), r=0.003, seg=1))
    for sign in (-1, 1):
        parts.append(s.rbox((0.032, 0.010, tall), (sign * (REAR_POST - 0.004), TAIL_Y - SKIN - 0.006, mid), r=0.003, seg=1))
    parts.append(s.rbox((2 * REAR_POST - 0.01, 0.010, 0.036), (0, TAIL_Y - SKIN - 0.006, DOOR_TOP + 0.002), r=0.003, seg=1))
    return parts + wheel_housings()


def wheel_housings():
    """Over each wheel under the body: a black arch liner from sill to sill with its inner side closed (nothing of the
    underside or the daylight past it seen through the arch); the axles and the rear axle's differential."""
    parts = []
    for sign in (-1, 1):
        for y in (FRONT_Y, REAR_Y):
            x0 = FRONT_TUB[0] + 0.009 if y == FRONT_Y else HOUSING_X + 0.014     # (outside the tub's, the housing's closed side)
            x1 = 1.15
            liner = s.boolean(s.rcyl(ARCH_R - 0.002, x1 - x0, (sign * (x0 + x1) / 2, y, WHEEL_R), axis="X", seg=48, r=0.0),
                              s.rcyl(ARCH_R - 0.014, 0.4, (sign * (x0 + 0.005 + 0.2), y, WHEEL_R), axis="X", seg=48, r=0.0))
            parts.append(s.boolean(liner, s.rbox((0.5, 1.2, 0.9), (sign * 0.985, y, SILL_Z + 0.012 - 0.45), r=0.0, seg=1)))
    for y in (FRONT_Y, REAR_Y):
        parts.append(s.rcyl(0.04, 2 * WHEEL_X - 0.02, (0, y, WHEEL_R), axis="X", seg=10, r=0.005))
    parts.append(s.rcyl(0.075, 0.36, (0, REAR_Y, WHEEL_R), axis="X", seg=16, r=0.01))
    return parts


def spare():
    """The spare wheel slung under the tail, lying flat (black)."""
    tyre, rim = car.wheel_parts(scale=0.33 / car.WHEEL_R, width=WHEEL_W / car.WHEEL_W, lugs=False, seg=24)
    for bm in [tyre, *rim]:
        car.orient(bm, (0, 0, -1), (0, 3.12, 0.21))
    return [tyre, *rim]


# --------------------------------------------------------------------------- the cab

DASH_X = IN_X - 0.004
FACE_Y = -1.66
PEDALS = {"Clutch": (0.15, 0.085), "Brake": (-0.01, 0.11)}     # x from the driver's middle, pad width
GAS_DX, GAS_Y, GAS_TILT = -0.17, TOE_Y + 0.04, math.radians(30)


def pod(dx=0.0, dn=0.0, du=0.0):
    return POD + Vector((dx, 0, 0)) + car.POD_N * dn + car.POD_U * du


def cab_carpet():
    """CabCarpet (felt): the toe board between the front housings, the gear console between the seats, the front wheels'
    housings in the cab and the rear ones in the saloon (the seats' legs stand on these)."""
    toe = car.prism([(TOE_Y, FLOOR_Z - 0.01), (-1.95, FLOOR_Z - 0.01), (-1.95, 0.86), (-1.88, 0.86)], "X", -FRONT_TUB[0] + 0.002,
                    FRONT_TUB[0] - 0.002, r=0.01, seg=1)
    (x0, x1), (y0, y1), top = CONSOLE
    parts = [toe, s.rbox((x1 - x0, y1 - y0, top - FLOOR_Z + 0.02), ((x0 + x1) / 2, (y0 + y1) / 2, (FLOOR_Z + top) / 2 - 0.01), r=0.035, seg=4)]
    for sign in (-1, 1):
        # the front wheel's tub: round over the wheel (the feet beside it, the shins over its back), its inner side closed
        (x0, x1), r = FRONT_TUB, ARCH_IN + 0.03
        tub = s.boolean(s.rcyl(r, x1 - x0, (sign * (x0 + x1) / 2, FRONT_Y, WHEEL_R), axis="X", seg=48, r=0.02),
                        s.rcyl(ARCH_IN, 0.3, (sign * (x0 + 0.008 + 0.15), FRONT_Y, WHEEL_R), axis="X", seg=48, r=0.0))
        parts.append(s.boolean(tub, s.rbox((0.6, 1.2, 1.0), (sign * (x0 + x1) / 2, FRONT_Y, FLOOR_Z - 0.01 - 0.5), r=0.0, seg=1)))
        y0, y1 = REAR_Y - 0.475, REAR_Y + 0.475
        box = s.rbox((HOUSING_OUT - HOUSING_X, y1 - y0, HOUSING_TOP - FLOOR_Z + 0.02),
                     (sign * (HOUSING_X + HOUSING_OUT) / 2, (y0 + y1) / 2, (FLOOR_Z + HOUSING_TOP) / 2 - 0.01), r=0.03, seg=2)
        parts.append(s.boolean(box, s.rcyl(ARCH_IN, 0.4, (sign * (HOUSING_X + 0.012 + 0.2), REAR_Y, WHEEL_R), axis="X", seg=40, r=0.0)))   # (its inner side closed)
    return parts


def cab_floor():
    """CabFloor (rubber): the ribbed floor from the toe board to the rear doors, stepping down into a well at the sliding
    door, the ribbed mats in the footwells."""
    y0, y1 = TOE_Y - 0.01, TAIL_Y - SKIN - 0.004
    floor = s.rbox((2 * IN_X + 0.008, y1 - y0, 0.05), (0, (y0 + y1) / 2, FLOOR_Z - 0.025), r=0.005, seg=1)
    floor = s.boolean(floor, s.rbox((0.30, SLIDE[1] - SLIDE[0] - 0.06, 0.2), (IN_X - 0.13, sum(SLIDE) / 2, FLOOR_Z), r=0.0, seg=1))
    for sign in (-1, 1):
        floor = s.boolean(floor, s.rbox((0.30, 0.70, 0.2), (sign * (FRONT_TUB[0] + 0.16), FRONT_Y, FLOOR_Z), r=0.0, seg=1))
        floor = s.boolean(floor, s.rbox((0.30, 0.90, 0.2), (sign * (HOUSING_X + 0.16), REAR_Y, FLOOR_Z), r=0.0, seg=1))
        floor = s.boolean(floor, s.rbox((0.10, 0.60, 0.2), (sign * (IN_X + 0.016), FRONT_DOOR[1] - 0.30, FLOOR_Z), r=0.0, seg=1))   # (the cab doors' cards)
        floor = s.boolean(floor, s.rbox((0.2, 0.2, 0.2), (sign * (REAR_POST + 0.094), TAIL_Y - 0.045, FLOOR_Z), r=0.0, seg=1))   # (the corner posts)
    for y in [-1.61 + 0.06 * k for k in range(86)]:
        s.groove(floor, "Y", y, 0.012, 0.002)
    well = SLIDE[1] - SLIDE[0] - 0.04
    parts = [floor, s.rbox((0.275, well, 0.04), (0.9975, sum(SLIDE) / 2, WELL_Z - 0.024), r=0.005, seg=1),
             s.rbox((0.02, well, FLOOR_Z - WELL_Z + 0.03), (0.86, sum(SLIDE) / 2, (FLOOR_Z + WELL_Z) / 2 - 0.015), r=0.004, seg=1)]
    for y in (SLIDE[0] + 0.024, SLIDE[1] - 0.024):                        # (the well's ends)
        parts.append(s.rbox((0.27, 0.012, FLOOR_Z - WELL_Z + 0.03), (0.9975, y, (FLOOR_Z + WELL_Z) / 2 - 0.020), r=0.003, seg=1))
    for x, w, y in ((DRIVER_X, 0.44, -1.23), (0.72, 0.48, -1.40)):        # (the passengers' feet reach further)
        parts.append(s.rbox((w, 0.38, 0.012), (x, y, FLOOR_Z + 0.006), r=0.004, seg=1))
        for k in range(5):
            parts.append(s.rbox((w - 0.08, 0.014, 0.008), (x, y - 0.14 + k * 0.07, FLOOR_Z + 0.0135), r=0.003, seg=1))
    return parts


def cab_chrome():
    """CabChrome: the sliding door's step plate and the floor's nosing, the rear threshold."""
    parts = []
    well = SLIDE[1] - SLIDE[0] - 0.04
    parts.append(s.rbox((0.27, well, 0.008), (0.9975, sum(SLIDE) / 2, WELL_Z - 0.002), r=0.003, seg=1))
    parts.append(s.rbox((0.03, well, 0.03), (0.85, sum(SLIDE) / 2, FLOOR_Z - 0.012), r=0.004, seg=1))
    parts.append(s.rbox((2 * REAR_POST - 0.01, 0.03, 0.012), (0, TAIL_Y - SKIN - 0.02, FLOOR_Z + 0.004), r=0.003, seg=1))
    return parts


def cab_mirror():
    """CabMirror: the inside mirror's glass."""
    return [s.rbox((0.23, 0.006, 0.05), Vector((0, SCREEN_TOP[0] + 0.119, WIN_TOP - 0.125)), r=0.008, seg=1)]


def cab_liner():
    """CabLiner: the headliner from the windscreen's header to the rear doors with seams across it, the roof hatch's
    opening framed in it, the brow's lining over the windscreen."""
    y0, y1 = SCREEN_TOP[0] + 0.13, TAIL_Y - 0.06
    liner = s.rbox((2 * ROOF_IN - 0.004, y1 - y0, 0.02), (0, (y0 + y1) / 2, CEIL_Z + 0.01), r=0.006, seg=1)
    liner = s.boolean(liner, s.rbox((0.56, 0.42, 0.1), (0, 0.87, CEIL_Z), r=0.0, seg=1))
    for gy in (-0.85, -0.2, 0.45, 1.35, 2.05):
        s.groove(liner, "Y", gy, 0.01, 0.004)
    brow = car.prism([(-1.300, 2.030), (-1.045, CEIL_Z), (-1.025, CEIL_Z), (-1.280, 2.030)], "X", -1.09, 1.09, r=0.004, seg=1)   # (behind the control panel over the windscreen)
    parts = [liner, brow]
    return parts + ring_z(CEIL_Z - 0.006, -0.29, 0.29, 0.65, 1.09, 0.035, 0.016)


def cab_wall():
    """CabWall: painted plywood, sheet by sheet with open joints: the walls' linings below the windows (the cab's behind the doors, the
    saloon's) with the window sills over them, the posts' trims between the windows, the cant rails' trims over them."""
    parts = []
    end = TAIL_Y - 0.145                   # (the rear corner posts)
    spans = {-1: [(B_PILLAR[0], end)], 1: [(B_PILLAR[0], SLIDE[0] - 0.005), (SLIDE[1] + 0.02, end)]}
    for sign, sp in spans.items():
        for y0, y1 in sp:
            wall = s.rbox((0.022, y1 - y0, BELT_Z - FLOOR_Z - 0.01), (sign * (IN_X - 0.011), (y0 + y1) / 2, (FLOOR_Z + BELT_Z) / 2), r=0.006, seg=1)
            if y0 < REAR_Y < y1:             # (the wheel's arch: the lining is not seen through it from outside)
                wall = s.boolean(wall, s.rcyl(ARCH_R + 0.006, 0.2, (sign * (IN_X - 0.011), REAR_Y, WHEEL_R), axis="X", seg=48, r=0.0))
            for y in WALL_JOINTS[sign]:
                if y0 + 0.1 < y < y1 - 0.1:
                    s.groove(wall, "Y", y, 0.007, 0.004)
            parts.append(wall)
            parts.append(s.rbox((0.05, y1 - y0, 0.022), (sign * (IN_X - 0.025), (y0 + y1) / 2, BELT_Z + 0.002), r=0.008, seg=2))
        y0, y1 = SCREEN_TOP[0] + 0.11, TAIL_Y - 0.06
        cant = s.rbox((0.016, y1 - y0, CEIL_Z - WIN_TOP - 0.01), (sign * (ROOF_IN - 0.008), (y0 + y1) / 2, (WIN_TOP + 0.005 + CEIL_Z) / 2),
                            r=0.005, seg=1)
        if sign > 0:
            cant = s.boolean(cant, s.rbox((0.2, SLIDE[1] - SLIDE[0], 0.8), (ROOF_IN, sum(SLIDE) / 2, DOOR_TOP - 0.4), r=0.0, seg=1))
        for y in WALL_JOINTS[sign]:
            s.groove(cant, "Y", y, 0.007, 0.004)
        parts.append(cant)
    for sign, sp in POSTS.items():
        for y0, y1 in sp + ([B_PILLAR] if sign < 0 else []):
            post = s.rbox((0.022, y1 - y0 + 0.02, WIN_TOP - BELT_Z), (sign * (IN_X - 0.011), (y0 + y1) / 2, (BELT_Z + WIN_TOP) / 2), r=0.006, seg=1)
            for y in WALL_JOINTS[sign]:
                if y1 - y0 > 0.2 and y0 < y < y1:
                    s.groove(post, "Y", y, 0.007, 0.004)
            parts.append(post)
    return parts


def wall_screws():
    """The sheets' screws either side of every joint and along their edges (CabChrome: they lean in with the walls)."""
    out = []
    for sign, joints in WALL_JOINTS.items():
        for y in joints:
            for dy in (-0.028, 0.028):
                for x, zs in ((ROOF_IN - 0.016, (2.09, 2.28, 2.47)), (IN_X - 0.022, (0.90, 1.14, 1.42, 1.66, 1.90))):
                    out += [s.rcyl(0.0055, 0.004, (sign * x, y + dy, z), axis="X", seg=8, r=0.001, bevel_seg=1) for z in zs]
    return out


def cab_dark():
    """The cab's and the saloon's dark bits (DarkCab): what is behind the dash (minibus/cab.py), down to the pedals' brackets; the needles' caps, the
    windows' inner seals."""
    car.POD = POD
    parts = [car.prism([(-1.90, 0.855), (-1.90, 1.165), (-1.72, 1.165), (-1.72, 0.900), (-1.80, 0.855)], "X", -DASH_X, DASH_X, r=0.004, seg=1)]
    parts += car.needle_caps()
    for sign, spans in PANES.items():
        for y0, y1 in spans:
            parts += ring_x(sign * (IN_X - 0.004), y0 + 0.012, y1 - 0.012, BELT_Z + 0.03, WIN_TOP - 0.008, 0.016, 0.012)
    return parts


def gauges():
    car.POD = POD
    return car.gauges()


def tell_tale():
    car.POD = POD
    return car.tell_tale()


def needles():
    car.POD = POD
    return car.needles()


def pedal_steel(name):
    """CabSteel<pedal>_Driver: the clutch's or the brake's arm hanging from its bracket under the dash; the accelerator's
    hinge at the toe board's foot (x from the driver's middle)."""
    dz = FLOOR_Z - 0.65
    if name == "Gas":
        return [s.rcyl(0.009, 0.07, (DRIVER_X + GAS_DX, GAS_Y, FLOOR_Z + 0.009), axis="X", seg=10, r=0.003, bevel_seg=1)]
    dx, w = PEDALS[name]
    x, rot = DRIVER_X + dx, (math.radians(30), 0, 0)
    return [s.rbox((0.03, 0.05, 0.04), (x, -1.70, 1.0 + dz), r=0.006, seg=1),
            s.tube([(x, -1.70, 0.995 + dz), (x, -1.685, 0.93 + dz), (x, -1.635, 0.89 + dz), (x, -1.592, 0.88 + dz)], 0.009, res=1, segments_per=4),
            s.rbox((w + 0.008, 0.008, 0.08), (x, -1.585, 0.885 + dz), r=0.003, seg=1, rot=rot)]


def pedal_rubber(name):
    """CabFloor<pedal>_Driver: the pedal's ribbed pad; the accelerator's plate rising from its hinge."""
    if name == "Gas":
        gas_n = Vector((0, math.cos(GAS_TILT), math.sin(GAS_TILT)))
        gas_up = Vector((0, -math.sin(GAS_TILT), math.cos(GAS_TILT)))
        gas = Vector((DRIVER_X + GAS_DX, GAS_Y, FLOOR_Z + 0.009)) + gas_up * 0.10
        return [s.rbox((0.06, 0.01, 0.19), gas, r=0.004, seg=1, rot=(GAS_TILT, 0, 0))] + [
            s.rbox((0.048, 0.004, 0.004), gas + gas_n * 0.005 + gas_up * (k * 0.024), r=0.0015, seg=1, rot=(GAS_TILT, 0, 0))
            for k in range(-3, 4)]
    dx, w = PEDALS[name]
    n = Vector((0, math.cos(math.radians(30)), math.sin(math.radians(30))))
    up = Vector((0, -math.sin(math.radians(30)), math.cos(math.radians(30))))
    pad = Vector((DRIVER_X + dx, -1.578, 0.889 + FLOOR_Z - 0.65))
    return [s.rbox((w, 0.014, 0.074), pad, r=0.006, seg=2, rot=(math.radians(30), 0, 0))] + [
        s.rbox((w - 0.016, 0.005, 0.006), pad + n * 0.007 + up * (k * 0.016), r=0.002, seg=1, rot=(math.radians(30), 0, 0))
        for k in (-1.5, -0.5, 0.5, 1.5)]


def ignition():
    """CabChrome_Driver: the ignition lock on the shroud, on the driver's right of the column."""
    return [s.rcyl(0.015, 0.03, STEER_HUB - car.STEER_AXIS * 0.2 + Vector((-0.06, 0, 0)), axis="X", seg=12, r=0.004, bevel_seg=1)]


def driver_parts():
    """The parts laid out for the driver's own hands and feet, their origin on the driver's middle (to_left_hand moves
    them over without reflecting them, as CarLook.Mirror does for a mirrored car). Each pedal's two parts turn about its
    hinge, across the car; the dials' needles about their dials' middles (VanBuilder, CarDash)."""
    objs = [gauges(), s.part("CabChrome" + DRIVER, ignition())]
    for obj in objs:
        car.set_pivot(obj, (DRIVER_X, 0, 0))
    for name in (*PEDALS, "Gas"):
        hinge = (DRIVER_X, GAS_Y, FLOOR_Z + 0.009) if name == "Gas" else (DRIVER_X, -1.70, 1.0 + FLOOR_Z - 0.65)
        for role, parts in (("CabSteel", pedal_steel(name)), ("CabFloor", pedal_rubber(name))):
            objs.append(car.set_pivot(s.part(role + name + DRIVER, parts), hinge))
    return objs + needles()


# --------------------------------------------------------------------------- the seats

LEAN = math.radians(10)
BACK_FOOT = CUSHION_Z - 0.02          # the backrest's foot, sunk into the cushion's back edge (no gap under it)


def back_top(x, y):
    """The top middle of a seat's backrest (leaning back LEAN about its foot)."""
    return Vector((x, y + 0.27 + 0.58 * math.sin(LEAN), BACK_FOOT + 0.58 * math.cos(LEAN)))


# --------------------------------------------------------------------------- build and export

def build():
    s.clear_scene()
    shred, bay = shredder()
    # (the bay's floor narrows with the nose: form() bends Dark, not what stands on it)
    objs = [s.part("Dark", dark() + bay[:1]), s.part("DarkBay", bay[1:]), s.part("DarkCab", cab_dark()),
            s.part("CabCarpet", cab_carpet()), s.part("CabFloor", cab_floor()), s.part("CabChrome", cab_chrome() + wall_screws()), s.part("CabLiner", cab_liner()),
            s.part("CabWall", cab_wall()), s.part("CabMirror", cab_mirror()), s.part("EyeTell", tell_tale()), s.part("DarkSpare", spare()),
            s.part("DarkDoorRearR", rear_lip())]
    objs += shred + driver_parts()
    form_all(objs)
    return objs


# --------------------------------------------------------------------------- the body's form

# what form() bends as the outside (and what rides on the doors), and by the walls' lean only: what lines them inside
OUTSIDE = ("Dark",)
LINING = ("CabWall", "CabLiner", "DarkCab", "CabChrome", "CabFloor")
STRAIGHT = ("AccentHopper", "DarkSpare", "DarkBay", "CabPanelBay", "CabChromeBay")


def ease(a, b, v):
    t = min(max((v - a) / (b - a), 0.0), 1.0)
    return t * t * (3 - 2 * t)


def form(p, outside):
    """The van laid out square (everything above) given its real body's roundness: a point moved by where it is.
    The walls lean in over the belt and tuck under at the sill; outside also: the roof crowned and dropping to a brow over
    the windscreen and a little at the tail, the windscreen, the cowl and the rear doors bowed, the bonnet crowned and
    the nose narrowing forward with its corners swept back. One function for the sheet, its glass, seals and trims, so
    they stay together."""
    x, y, z = p
    a = min(abs(x) / HALF_W, 1.06)
    sign = 1 if x > 0 else -1
    wall = ease(0.72, 0.93, a)
    lean = 0.078 * max((z - 1.08) / 1.12, 0.0) ** 1.7 + 0.030 * max((0.82 - z) / 0.42, 0.0) ** 2
    # the roof's front leans on in the windscreen's line before it rounds over (its lining with it)
    back = 0.50 * max(z - WIN_TOP, 0.0) * (1 - ease(0.10, 0.55, y - SCREEN_TOP[0])) if y < -0.8 else 0.0
    out = Vector((x - sign * lean * wall, y + back, z))
    if not outside:
        return out
    # the nose: narrowing, its corners swept back, its shoulders falling off the bonnet's crown
    u = min(max((-1.93 - y) / 0.85, 0.0), 1.1)
    out.x *= 1 - 0.085 * u ** 1.7
    out.y += 0.15 * a ** 2.8 * u ** 2
    if z > 0.60 and u > 0:
        out.z -= 0.075 * a ** 3.5 * ease(0.0, 0.45, u) * ease(0.60, 0.98, z)
    # the windscreen, the cowl before it and the roof's front edge bowed forward in the middle
    q = y - screen_y(z)
    bow = (1 - ease(0.0, 0.38, q)) if q > 0 else (1 - ease(0.0, 0.40, -q))
    if y < -1.0:
        out.y -= 0.075 * max(1 - (a / 0.97) ** 2, 0.0) * bow * ease(0.85, 1.12, z)
    # the roof: crowned across, a brow at the front, a slight fall at the tail
    if z > WIN_TOP:
        k = ease(WIN_TOP, ROOF_Z, z)
        out.z += k * (0.035 * (1 - min(a, 1.0) ** 2) - 0.065 * max((-0.75 - y) / 0.67, 0.0) ** 2 - 0.03 * max((y - 2.9) / 0.75, 0.0) ** 2)
    # the rear doors bowed back in the middle, the corners round
    out.y += 0.035 * (1 - min(a, 1.0) ** 2.5) * ease(3.50, 3.61, y)
    return out


def cuts(lo, hi, step):
    n = max(1, int(round((hi - lo) / step)))
    return [lo + (hi - lo) * k / n for k in range(n + 1)]


def slice_big(bm, axis, at, longer):
    """Cut the faces longer than `longer` along `axis` by the planes `at`, so the sheet can bend there."""
    no = Vector([1 if k == axis else 0 for k in range(3)])
    for c in at:
        faces = []
        for f in bm.faces:
            v = [w.co[axis] for w in f.verts]
            if min(v) < c - 0.004 and max(v) > c + 0.004 and max(v) - min(v) > longer:
                faces.append(f)
        if faces:
            geom = list({e for f in faces for e in f.edges}) + list({w for f in faces for w in f.verts}) + faces
            bmesh.ops.bisect_plane(bm, geom=geom, plane_co=no * c, plane_no=no, dist=0.0005)


def form_all(objs):
    """form() over every part it bends: the big faces sliced first, the shading made anew."""
    for obj in objs:
        n = obj.name
        if n.startswith(STRAIGHT) or n.endswith(DRIVER):
            continue
        outside = (n.startswith(OUTSIDE) and n != "DarkCab") or any(n.endswith(d) for d in DOORS)
        if not outside and not n.startswith(LINING):
            continue
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.translate(bm, vec=obj.location, verts=bm.verts)
        slice_big(bm, 2, cuts(0.42, 0.82, 0.10) + cuts(1.12, 2.62, 0.10), 0.12)
        if outside:
            slice_big(bm, 1, cuts(-2.70, -0.80, 0.11) + [3.1, 3.3, 3.5, 3.56, 3.60], 0.12)
            front = [f for f in bm.faces if min(w.co.y for w in f.verts) < -0.7 or max(w.co.y for w in f.verts) > 3.4 or max(w.co.z for w in f.verts) > 2.0]
            if front:
                slice_big(bm, 0, cuts(-1.08, 1.08, 0.12), 0.14)
        for v in bm.verts:
            v.co = form(v.co, outside)
        bmesh.ops.translate(bm, vec=-obj.location, verts=bm.verts)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bm.normal_update()
        bm.to_mesh(obj.data)
        bm.free()
        s.finish(obj)


def to_left_hand(objs):
    """The whole van mirrored across x (the driver to +x, Unity's left): each object's place and mesh reflected, the
    faces turned back outwards; the pivots stay on their axes. The driver's own parts (…_Driver) are only moved over."""
    bpy.context.view_layer.update()  # (the pivots just set: matrix_world follows location only after an update)
    flip = Matrix.Scale(-1, 4, (1, 0, 0))
    done = set()
    for obj in objs:
        if obj.name.endswith(DRIVER):
            obj.location.x -= 2 * DRIVER_X           # (moved over as it stands: a needle keeps its side of the dials)
            continue
        obj.matrix_world = flip @ obj.matrix_world @ flip
        if obj.data in done:
            continue
        done.add(obj.data)
        obj.data.transform(flip)
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()


if __name__ == "__main__":
    root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.getcwd(), "Assets", "_Game",
                                                                                   "Art", "Models")
    objs = build()
    to_left_hand(objs)
    bpy.context.view_layer.update()  # pivots moved: meshfix reads matrix_world
    meshfix.fix_objects(objs, floor=False, name="van",
                        pinned=lambda n: n.startswith(PIVOTS) or n.endswith(DRIVER) or any(n.endswith(d) for d in DOORS))
    s.export_fbx(os.path.join(root, "Car", "van.fbx"), objs)
