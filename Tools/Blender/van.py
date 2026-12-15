"""The team's minibus (CarSettings.Van, beside the pickup): a GAZelle-like route-taxi van, muted green, in its real size
and proportions, detailed as the pickup's cab (car.py interior()) — outside, in the cab and in the saloon.

What a GAZelle minibus is: a short sloping bonnet ahead of a tall box body on a 2.9 m wheelbase; a steep windscreen,
two hinged cab doors with the front wheel arch cut into their bottom corner and big mirrors on arms, a sliding door on
the kerb side behind the passenger's door, a row of saloon windows in rubber seals, two hinged rear doors on exposed
hinges; black plastic bumpers wrapping the corners, a slatted grille between wide headlights, rain gutters, a ribbed
roof with a hatch; under it a ladder frame, the fuel tank, the exhaust, the spare wheel slung under the tail.
What makes it read: the black bumpers, flares and seals against the green; the headlights' twin round lamps in chrome
rings; the window band's posts; the sliding door's track and step; inside the dark dash under the pale headliner, the
ribbed rubber floor, the pleated vinyl seats, the chrome grab pole catching the dome lamps.

Here the engine's place under the bonnet is the shredder's (van_shredder.py: a twin-shaft shredder with its gearbox and
motor; a radiator in front of it, the battery and the washer bottle beside it): in the cab the driver's seat, the gear console with its
lever and the handbrake, and a double passenger seat by the door; a moulded dash with a gauge cowl (the pickup's printed
dials) on a plinth over the column, a centre stack with the radio's DIN pocket, a glovebox; a shelf across behind the cab
ending at a grab pole by the sliding door; behind it the floor is free (the bed), then two forward-facing rows
(doubles along the driver's side, a single on the door side past the sliding door) up to Linus's cushion in the driver's
side's back corner; the rear wheels' housings rise out of the floor by the walls, the workbench stands along the door
side's wall over its housing.

Everything is laid out square and then given the body's roundness by one function (form(), form_all()): the outside
bends together — the sheet, its glass, seals, trims and doors —, the linings inside follow the walls' lean only. The
paint is one picture over the whole body (livery(): its UVs in metres; Tools/Art/generate_van_paint.py draws it and reads
the body's measures from here: run it again when a seam, a window or an arch moves).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/van.py -- Assets/_Game/Art/Models
      (writes <root>/Car/van.fbx)
Look: Tools/Blender/car_check.py (views and close-ups coloured by part, part-against-part and occupants' intersections)

Built left-hand drive (unlike the pickup: Car.LeftHandModel): the script lays it out with the driver at -x (as car.py
does) and mirrors the whole van across x at the end (to_left_hand), so the driver ends at Blender +x = Unity -x. What is
laid out for the driver's own hands and feet (the printed dials, the pedals, the ignition: …_Driver, CarLook.DriverPart)
is moved over, not reflected, so the dials read and the accelerator stays at the right foot. The coordinates below are
the script's own, before that mirror: Unity x = this x, Unity z = -y.

Contract (metres, Blender: front -Y = Unity +Z, z up, origin on the ground in the middle of the wheelbase), as the
pickup's (car.py) so the same game code drives it:
  length 5.5 (y -2.75 .. +2.75, the bumpers past it), width 2.06, roof z 2.2, floor top z 0.55, the headliner's
  underside z 2.085 (the GAZ-322132: 5500 x 2075 x 2200, base 2900)
  wheels r 0.36, width 0.22, centres x = +-0.87, y = -1.65 (front) / +1.25 (rear), z 0.36
  the driver at x -0.49, the sliding door on the passenger's side (+x); a right-hand car is this mirrored back
  (CarLook.Mirror)
  seats (SEATS, the game's order, VanBuilder.SeatPlan): the driver, the cab's window seat, its middle seat, then the
  saloon row by row from the front, each row from the driver's side; cushion tops z 0.98
  steering wheel hub STEER_HUB facing the driver, the pickup's rim and column tilt (CarLook.RimRadius, SteeringAxis);
  the gauge cowl's dials POD
  the bed: the floor, its grid x -0.715 .. 0.605, y -0.82 .. 0.06 and on down the aisle x -0.055 .. 0.605 to y 0.72
  (VanBuilder); the rear housings x +-(0.71 .. 0.97), y 0.775 .. 1.725, top z 0.85
  the workbench: worktop z 1.20, x 0.668 .. 0.965, y 1.25 .. 2.60; Linus's cushion x -0.94 .. -0.02, y 1.92 .. 2.64,
  pressed to his underside, his lowest point at LINUS_Z (Car.Den over its middle)
  the shelf: board top z 1.215, x -0.95 .. 0.63, y -0.44 .. -0.16, its end on the grab pole (x 0.655, y -0.30)
  the radio's DIN pocket: the pickup's (car.cab_dash) moved by RADIO_SHIFT; the dash top over the glovebox PANIC
  the bonnet (DoorBonnet) hinged at (0, -1.965, 1.128) about x; the shredder's mouth (0, -2.40, 0.93), the drums
  AccentHopperGrinder (the back one) and AccentHopperGrinder2 at (0, -2.40 +- 0.0825, 0.775) spinning about x
Parts and their materials (SewerBuilder.PaintCar: by name prefix; Cab<X>… wears Car<X>): Body (the paint), Accent
(black plastic), Dark, Glass, Seat (vinyl), EyeHead, EyeTail, EyeDome, DarkDome, EyeTell, PrintGauges_Driver, CabDash,
CabPanel, CabCarpet, CabFloor, CabSteel, CabChrome, CabLiner, CabWood, CabPaint, CabCushion, CabAmber (lamp lenses,
unlit), CabPlate; the pivots AccentWheelFL/FR/RL/RR (their rims
CabRimWheel…, DarkRimWheel… on the same axis), AccentSteering, the drums (CabSteelBayCutters, CabChromeBayEdges turn with
them), the needles EyeNeedle…_Driver and the pedals CabSteel/CabFloor Gas, Brake, Clutch _Driver on their hinges; the doors (VanBuilder,
CarOpening): DoorFront0 (the driver's) and DoorFront1 hinged at their front edge, DoorSlide, DoorRearL / DoorRearR
hinged at the body's rear corners, DoorBonnet hinged at its back edge; each door's origin on its hinge, what rides on it
a part of its own named <Role><Door> (GlassDoorSlide, CabPanelDoorFront0, DarkDoorBonnet) that the builder hangs under it.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import car  # noqa: E402  (its helpers: prism, arc, orient, torus, set_pivot, pillow, the wheels, the steering wheel, the dials)
import meshfix  # noqa: E402
import shapes as s  # noqa: E402
import van_shredder  # noqa: E402  (what stands under the bonnet)

NOSE_Y, TAIL_Y = -2.75, 2.75
HALF_W = 1.03
SKIN = 0.04                 # the body's sheet with its frame
IN_X = HALF_W - SKIN        # the sheet's inner face
WHEEL_R, WHEEL_W, WHEEL_X = 0.36, 0.22, 0.87
FRONT_Y, REAR_Y = -1.65, 1.25
ARCH_R = 0.44
SILL_Z = 0.40
FLOOR_Z = 0.55
BELT_Z = 1.25
WIN_TOP = 1.92
ROOF_Z = 2.20
CEIL_Z = 2.085              # the headliner's underside
ROOF_IN = 0.93              # the roof's hollow inside: half its width
SCREEN_BASE = (-1.95, 1.15)
SCREEN_TOP = (-1.42, WIN_TOP)
FRONT_DOOR = (-1.90, -0.79)   # the cab doors' span along the body
COWL_Y = -1.906               # the wings and the cowl run back to the doors' front edges
B_PILLAR = (-0.78, -0.70)
SLIDE = (-0.69, 0.52)         # the sliding door's opening (+x)
REAR_POST = 0.90              # the rear doors meet the corner posts here
CAB_Y = -0.95                 # the cab's seats
DRIVER_X = -0.49
CUSHION_Z = 0.98            # (0.43 over the floor: the eyes at 1.76, 0.16 under the windscreen's top; a body seated as the game seats it: the thighs a little into the cushion, the soles on the floor)
# (x, y, width): the driver, the cab's double seat (window, middle), the saloon's rows (doubles on the driver's side,
# a single on the door side once past the sliding door's opening)
ROWS_Y = (0.81, 1.55)        # the second row's backs end by Linus's cushion; before the first the loot's floor
# (two seated bodies need 0.5 m between their middles, shoulders and elbows clear; a passenger's feet are 0.09 m either
# side, HumanMath.KneesIn: the cab's window seat as near its door as the wheel's tub lets its feet, the gear console
# between the driver and the double seat; the second row's window seat stands inboard, its feet off the rear housing)
SEATS = ([(DRIVER_X, CAB_Y, 0.48), (0.60, CAB_Y, 0.46), (0.115, CAB_Y, 0.46)]
         + [(-0.70, ROWS_Y[0], 0.46), (-0.21, ROWS_Y[0], 0.44)]
         + [(-0.54, ROWS_Y[1], 0.46), (-0.04, ROWS_Y[1], 0.46), (0.75, ROWS_Y[0], 0.42)])
WELL_Z = 0.43                # the step's top inside the sliding door
HOUSING_X, HOUSING_TOP = 0.71, 0.85       # the wheels' housings inside: their inner face, their top
HOUSING_OUT = IN_X - 0.02                  # their outer face, into the walls' lining
ARCH_IN = 0.45                             # the housings' arch inside (round the wheel's axle)
SHELF_Y, SHELF_Z, SHELF_X = (-0.44, -0.16), 1.215, (-0.950, 0.63)   # (its board under the window's sill, on the wall's lining)
POLE = Vector((0.655, -0.30, 0))           # the grab pole by the sliding door, the shelf's end on it (clear of the floor's grid)
BENCH_Y, BENCH_X, BENCH_Z = (1.25, 2.60), (0.668, 0.965), 1.20
CUSHION_X, CUSHION_Y = (-0.94, -0.02), (1.92, 2.64)
LID_FRONT = (-2.755, 0.95)           # the bonnet's underside runs from here to the hinge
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
PANIC = Vector((0.55, -1.75, 1.226))
TOE_Y = -1.66                        # the toe board's foot: the seated feet reach y -1.63
FRONT_TUB = (0.745, 0.975)           # the front wheels' tubs in the cab, across (the tyre's inner face at 0.76)
CONSOLE = ((-0.250, -0.065), (-1.70, -1.02), 0.82)   # the gear console between the driver and the double seat: x, y, its top
GEAR_X = (CONSOLE[0][0] + CONSOLE[0][1]) / 2
GEAR_ROOT = Vector((GEAR_X, -1.42, CONSOLE[2]))      # the gear lever's boot on it
GEAR_KNOB = Vector((GEAR_X, -1.30, 1.13))
BRAKE_ROOT = Vector((GEAR_X - 0.045, -1.28, CONSOLE[2]))     # the handbrake behind it
DOORS = ("DoorFront0", "DoorFront1", "DoorSlide", "DoorRearL", "DoorRearR", "DoorBonnet")
PIVOTS = ("AccentWheel", "CabRim", "DarkRim", "AccentSteering", "AccentHopperGrinder", "CabSteelBayCutters", "CabChromeBayEdges")
DRIVER = car.DRIVER
PANES = {-1: [(B_PILLAR[1], 0.30), (0.38, 1.40), (1.48, TAIL_Y - 0.14)], 1: [(0.60, 1.48), (1.56, TAIL_Y - 0.14)]}
POSTS = {-1: [(0.30, 0.38), (1.40, 1.48)], 1: [(SLIDE[1] + 0.008, 0.60), (1.48, 1.56)]}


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


def side_sheet(sign, profile):
    a0, a1 = side_x(sign)
    return car.prism(profile, "X", a0, a1, r=0.006, seg=1)


def post(sign, y0, y1, z0, z1, r=0.006, proud=0.003):
    """A post standing a little proud of the sheet on both faces (no face lies on the sheet's own)."""
    a0, a1 = side_x(sign)
    return s.rbox((SKIN + 2 * proud, y1 - y0, z1 - z0), ((a0 + a1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), r=r, seg=1)


def ring_x(x, y0, y1, z0, z1, w, t, r=0.004):
    """A rectangular frame in the plane x = const (a window's rubber seal): bars w wide, t thick."""
    return [s.rbox((t, y1 - y0 + w, w), (x, (y0 + y1) / 2, z0), r=r, seg=1),
            s.rbox((t, y1 - y0 + w, w), (x, (y0 + y1) / 2, z1), r=r, seg=1),
            s.rbox((t, w, z1 - z0), (x, y0, (z0 + z1) / 2), r=r, seg=1),
            s.rbox((t, w, z1 - z0), (x, y1, (z0 + z1) / 2), r=r, seg=1)]


def ring_y(y, x0, x1, z0, z1, w, t, r=0.004):
    """The same in the plane y = const (a lamp's or a plate's frame)."""
    return [s.rbox((x1 - x0 + w, t, w), ((x0 + x1) / 2, y, z0), r=r, seg=1),
            s.rbox((x1 - x0 + w, t, w), ((x0 + x1) / 2, y, z1), r=r, seg=1),
            s.rbox((w, t, z1 - z0), (x0, y, (z0 + z1) / 2), r=r, seg=1),
            s.rbox((w, t, z1 - z0), (x1, y, (z0 + z1) / 2), r=r, seg=1)]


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


def seal(axis, at, points, w, t, radius):
    """A window's rubber (a lamp's bezel) in the plane axis = at: a flat ring w wide and t thick inside the outline, its
    opening's corners rounded — the square hole in the sheet behind it reads as a pressed, round-cornered one."""
    ring = car.prism(points, axis, at - t / 2, at + t / 2, r=0.0)
    ring = s.boolean(ring, car.prism(rounded(inset(points, w), radius), axis, at - t, at + t, r=0.0))
    return s.bevel_edges(ring, min(0.003, t / 3), 1, angle=50)


def housing_under(x, y):
    """Whether a floor point is over a rear wheel's housing."""
    return abs(x) > HOUSING_X - 0.01 and abs(y - REAR_Y) < 0.475


# --------------------------------------------------------------------------- the body

def nose_wedge():
    """The bonnet and the front wings in one: a wedge from the bumper up to the windscreen's foot, the front wheel's
    arch cut out of its sides."""
    t0 = arch_angle(FRONT_Y, COWL_Y, 0.36 + math.sqrt(ARCH_R ** 2 - (COWL_Y - FRONT_Y) ** 2))
    t1 = arch_angle(FRONT_Y, FRONT_Y - math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)
    # the front's edge rolls over into the bonnet, the bonnet rises in one long curve to the cowl under the windscreen
    profile = [(NOSE_Y, SILL_Z), (NOSE_Y, 0.90), (-2.742, 0.940), (-2.715, 0.975), (-2.67, 1.002), (-2.60, 1.028),
               (-2.45, 1.067), (-2.25, 1.107), (-2.08, 1.134), (SCREEN_BASE[0], SCREEN_BASE[1]), (COWL_Y, SCREEN_BASE[1] + 0.01)]
    profile += arch(FRONT_Y, t0, t1, 14)
    bm = car.prism(profile, "X", -HALF_W, HALF_W, r=0.0)
    # its shoulders and front corners round; its back edges crisp against the doors, the arches' under the flares
    chain = [e for e in bm.edges if all(abs(abs(v.co.x) - HALF_W) < 1e-4 for v in e.verts) and abs(e.verts[0].co.x - e.verts[1].co.x) < 1e-4
             and (max(v.co.z for v in e.verts) > 1.0 or all(v.co.y < NOSE_Y + 0.06 for v in e.verts))
             and not all(v.co.y > COWL_Y - 1e-4 for v in e.verts) and not all(v.co.z < SILL_Z + 1e-3 for v in e.verts)]
    bmesh.ops.bevel(bm, geom=chain, offset=0.065, offset_type="OFFSET", segments=6, profile=0.5, affect="EDGES", clamp_overlap=True)
    return bm


def lid_slope():
    (y0, z0), (y1, z1) = LID_FRONT, (SCREEN_BASE[0], SCREEN_BASE[1] - 0.03)
    return (z1 - z0) / (y1 - y0)


def lid_under(y):
    """The bonnet's underside at y."""
    return LID_FRONT[1] + (y - LID_FRONT[0]) * lid_slope()


def lid_slab():
    """Everything over the bonnet's underside: the plane from LID_FRONT to just under the windscreen's foot."""
    (y0, z0), (y1, z1) = LID_FRONT, (SCREEN_BASE[0], SCREEN_BASE[1] - 0.03)
    th = math.atan2(z1 - z0, y1 - y0)
    n = Vector((0, -math.sin(th), math.cos(th)))
    centre = Vector((0, (y0 + y1) / 2, (z0 + z1) / 2)) + n * 0.3
    slab = s.rbox((2 * HALF_W + 0.3, 1.6, 0.6), tuple(centre), r=0.0, seg=1, rot=(th, 0, 0))
    # (the bonnet ends before the cowl under the windscreen: that stays with the wings)
    return s.boolean(slab, s.rbox((3, 1, 2), (0, SCREEN_BASE[0] - 0.006 + 0.5, 1.2), r=0.0, seg=1))


def nose():
    """The front wings and the grille's panel with the engine bay open under the bonnet (the bonnet is a door of its
    own: bonnet())."""
    shell = s.boolean(nose_wedge(), lid_slab())
    (y0, y1), floor = BAY
    bay = s.rbox((2 * HALF_W - 0.09, y1 - y0, 0.9), (0, (y0 + y1) / 2, floor + 0.45), r=0.0, seg=1)
    return [s.boolean(shell, bay)]


def bonnet():
    """The bonnet: the wedge's top over its underside (the front's lip folded down with it), hinged at its back edge by
    the windscreen's foot; it lifts its front up. Under it its stiffening frame along the sides and across the front
    (clear of the hopper's rim) and the latch's striker; on it the washers' jets."""
    lid = s.boolean(nose_wedge(), lid_slab(), op="INTERSECT")
    bmesh.ops.translate(lid, vec=Vector((0, 0, 0.002)), verts=lid.verts)  # (a hairline over the wings)
    th = math.atan(lid_slope())
    under = []
    for x in (-0.86, -0.56, 0.56, 0.86):              # the frame's ribs along the lid, outboard of the hopper's rim
        y0, y1 = -2.70, -2.02
        mid = (y0 + y1) / 2
        under.append(s.rbox((0.04, y1 - y0, 0.03), (x, mid, lid_under(mid) - 0.013), r=0.006, seg=1, rot=(th, 0, 0)))
    under.append(s.rbox((1.86, 0.05, 0.026), (0, -2.715, lid_under(-2.715) - 0.011), r=0.006, seg=1, rot=(th, 0, 0)))
    under.append(s.rbox((0.05, 0.035, 0.05), (0, -2.735, lid_under(-2.735) - 0.03), r=0.006, seg=1))  # the striker
    door = s.part("DoorBonnet", [lid] + under)
    jets = [s.rbox((0.03, 0.04, 0.014), (x, -2.20, lid_under(-2.20) + 0.047), r=0.006, seg=2, rot=(th, 0, 0))
            for x in (-0.35, 0.35)]
    dark = s.part("DarkDoorBonnet", jets)
    car.set_pivot(door, (0, *BONNET_HINGE))
    return [door, dark]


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
    objs, more = van_shredder.build(MOUTH, floor)
    return objs + [s.part("CabSteelBay", steel), s.part("CabDashBay", battery), s.part("CabPanelBay", bottle)], bay + more


def sides():
    """The sides below the windows: behind the cab doors on the driver's side, behind the sliding door on the other,
    the rear wheel's arch cut out, a swage line along them; the B-pillars; the rear corner posts the rear doors close
    against; the fuel filler's flap on the driver's side."""
    parts = []
    t0 = arch_angle(REAR_Y, REAR_Y - math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)
    t1 = arch_angle(REAR_Y, REAR_Y + math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)
    for sign, start in ((-1, B_PILLAR[1] - 0.004), (1, SLIDE[1] + 0.008)):
        profile = [(start, SILL_Z), (REAR_Y - math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)]
        profile += arch(REAR_Y, t0, t1, 18)
        profile += [(TAIL_Y - 0.13, SILL_Z), (TAIL_Y - 0.13, BELT_Z), (start, BELT_Z)]
        sheet = side_sheet(sign, profile)
        s.groove(sheet, "Z", 1.12, 0.012, 0.004)
        parts.append(sheet)
    for sign in (-1, 1):
        parts.append(post(sign, B_PILLAR[0], B_PILLAR[1], SILL_Z - 0.01, WIN_TOP + 0.01))
        parts.append(s.rbox((HALF_W + 0.004 - REAR_POST, 0.14, WIN_TOP - SILL_Z + 0.02),
                            (sign * (HALF_W + 0.004 + REAR_POST) / 2, TAIL_Y - 0.07, (SILL_Z + WIN_TOP) / 2), r=0.05, seg=4,
                            vertical_only=True))
    parts.append(s.rbox((0.012, 0.16, 0.13), (-HALF_W - 0.004, 0.55, 0.95), r=0.02, seg=2))       # the filler's flap
    return parts


def pillars():
    """The window band's posts (between the saloon windows) and the A-pillars along the windscreen."""
    parts = []
    for sign, spans in POSTS.items():
        for y0, y1 in spans:
            parts.append(post(sign, y0, y1, BELT_Z - 0.01, WIN_TOP + 0.01))
    for sign in (-1, 1):
        a_base = Vector((sign * (HALF_W - 0.044), SCREEN_BASE[0] + 0.025, SCREEN_BASE[1] + 0.01))
        a_top = Vector((sign * (HALF_W - 0.052), SCREEN_TOP[0] + 0.045, WIN_TOP + 0.02))
        run = (a_top - a_base).normalized()             # (both ends buried: in the cowl, in the roof's corner)
        parts.append(s.tube([a_base - run * 0.07, a_base + run * 0.02, a_top, a_top + run * 0.05], 0.040, res=3, smooth=False))
    return parts


def roof():
    """The roof grown out of the walls: no step over the windows, its long and front edges one broad curve (the rest of
    the roundness — the crown, the brow over the windscreen, the walls leaning in — is form()'s), hollow inside down to
    the headliner (the cant rails over the windows, the header over the windscreen and over the rear doors left of it),
    the hatch's opening cut through; a thin drip rail along each side."""
    y0, y1 = SCREEN_TOP[0], TAIL_Y
    lid, rings, turn, corner = bmesh.new(), [], 0.17, 7
    for z, back in [(WIN_TOP - 0.004, 0.0)] + [(ROOF_Z - turn + turn * math.sin(a), turn * (1 - math.cos(a)))
                                               for a in (math.radians(90 * k / 8) for k in range(9))]:
        rc = 0.055 + 0.9 * back              # (the corners square enough below for the windscreen's pillars to run up into)
        hx, ya, yb = HALF_W - back, y0 + back, y1 - back
        ring = []
        for cx, cy, a0 in ((hx - rc, yb - rc, 0), (-hx + rc, yb - rc, 90), (-hx + rc, ya + rc, 180), (hx - rc, ya + rc, 270)):
            for k in range(corner + 1):
                a = math.radians(a0 + 90 * k / corner)
                ring.append(lid.verts.new((cx + rc * math.cos(a), cy + rc * math.sin(a), z)))
        rings.append(ring)
    n = len(rings[0])
    for lo, hi in zip(rings, rings[1:]):
        for k in range(n):
            lid.faces.new((lo[k], lo[(k + 1) % n], hi[(k + 1) % n], hi[k]))
    lid.faces.new(rings[-1])
    lid.faces.new(list(reversed(rings[0])))
    bmesh.ops.recalc_face_normals(lid, faces=lid.faces)
    y0, y1 = SCREEN_TOP[0] + 0.10, TAIL_Y - 0.05
    hollow = s.rbox((2 * ROOF_IN, y1 - y0, CEIL_Z + 0.03 - (WIN_TOP - 0.1)), (0, (y0 + y1) / 2, (CEIL_Z + 0.03 + WIN_TOP - 0.1) / 2),
                    r=0.0, seg=1)
    shell = s.boolean(lid, hollow)
    shell = s.boolean(shell, s.rbox((0.56, 0.42, 0.2), (0, 0.87, ROOF_Z - 0.04), r=0.0, seg=1))
    parts = [shell]
    for sign in (-1, 1):
        parts.append(s.tube([Vector((sign * (HALF_W + 0.002), SCREEN_TOP[0] + 0.12, WIN_TOP + 0.022)),
                             Vector((sign * (HALF_W + 0.002), TAIL_Y - 0.06, WIN_TOP + 0.022))], 0.007, res=1, smooth=False))
    return parts


# --------------------------------------------------------------------------- the doors

def mirror(sign):
    """A cab door's mirror: two arms from the door's frame to a tall housing (Accent) and its glass facing back."""
    arms = [s.tube([Vector((sign * (HALF_W - 0.005), -1.79, 1.29)), Vector((sign * (HALF_W + 0.12), -1.80, 1.31)),
                    Vector((sign * (HALF_W + 0.15), -1.80, 1.35))], 0.012, res=1),
            s.tube([Vector((sign * (HALF_W - 0.005), -1.64, 1.52)), Vector((sign * (HALF_W + 0.13), -1.75, 1.52)),
                    Vector((sign * (HALF_W + 0.15), -1.79, 1.50))], 0.010, res=1),
            s.rbox((0.06, 0.10, 0.26), (sign * (HALF_W + 0.175), -1.80, 1.43), r=0.025, seg=2)]
    glass = s.rbox((0.05, 0.012, 0.22), (sign * (HALF_W + 0.175), -1.744, 1.43), r=0.004, seg=1)
    return arms, glass


def front_door(sign):
    """A cab door: the lower sheet with the front wheel arch cut into its front corner, the window frame along the
    windscreen's pillar, a swage line; outside a pull handle in its dish, the lock and the mirror; inside its card
    (CabPanel: an armrest on the driver's, a map pocket), the window's sill, the inner handle, the crank and the lock
    knob (CabChrome). Origin on its hinge (the front edge)."""
    n = "DoorFront0" if sign < 0 else "DoorFront1"
    y0, y1 = FRONT_DOOR
    t0 = arch_angle(FRONT_Y, FRONT_Y + math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)
    z_front = 0.36 + math.sqrt(ARCH_R ** 2 - (y0 - FRONT_Y) ** 2)
    t1 = arch_angle(FRONT_Y, y0, z_front)
    profile = [(y1, SILL_Z), (FRONT_Y + math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)]
    profile += arch(FRONT_Y, t0, t1, 14)
    profile += [(y0, BELT_Z), (y1, BELT_Z)]
    a0, a1 = side_x(sign)
    lower = car.prism(profile, "X", a0, a1, r=0.006, seg=1)
    s.groove(lower, "Z", 1.12, 0.012, 0.004)
    x = (a0 + a1) / 2
    frame = [s.rbox((SKIN, y1 - screen_y(WIN_TOP) - 0.06, 0.04), (x, (y1 + screen_y(WIN_TOP) + 0.06) / 2, WIN_TOP - 0.03), r=0.006, seg=1),
             s.rbox((SKIN, 0.05, WIN_TOP - BELT_Z), (x, y1 - 0.025, (BELT_Z + WIN_TOP) / 2), r=0.006, seg=1)]
    lo = Vector((x, screen_y(BELT_Z) + 0.085, BELT_Z))
    hi = Vector((x, screen_y(WIN_TOP - 0.03) + 0.085, WIN_TOP - 0.03))
    frame.append(s.tube([lo, hi], 0.018, res=1, smooth=False))
    door = s.part(n, [lower] + frame)
    arms, mirror_glass = mirror(sign)
    pane = car.prism([(screen_y(BELT_Z) + 0.08, BELT_Z - 0.01), (screen_y(WIN_TOP - 0.05) + 0.08, WIN_TOP - 0.05),
                      (y1 - 0.045, WIN_TOP - 0.05), (y1 - 0.045, BELT_Z - 0.01)], "X", x - 0.006, x + 0.006, r=0.002, seg=1)
    glass = s.part("Glass" + n, [pane, mirror_glass])
    out = sign * (HALF_W + 0.012)
    handle = s.part("Accent" + n, [s.rbox((0.022, 0.17, 0.034), (out + sign * 0.004, y1 - 0.17, 1.13), r=0.012, seg=2)] + arms)
    dish = [s.rbox((0.012, 0.20, 0.07), (sign * (HALF_W + 0.002), y1 - 0.17, 1.13), r=0.02, seg=2)]
    # the card inside, clear of the dash (it ends at y -1.648) and of the seat beside it
    hole = [(screen_y(BELT_Z) + 0.085, BELT_Z - 0.004), (y1 - 0.046, BELT_Z - 0.004), (y1 - 0.046, WIN_TOP - 0.046),
            (screen_y(WIN_TOP - 0.046) + 0.085, WIN_TOP - 0.046)]
    dish.append(seal("X", sign * (HALF_W + 0.001), hole, 0.022, 0.010, 0.05))
    quarter = screen_y(WIN_TOP - 0.046) + 0.10          # the bar between the quarter light and the window that winds down
    dish.append(s.rbox((0.020, 0.024, WIN_TOP - BELT_Z - 0.05), (x, quarter, (BELT_Z + WIN_TOP - 0.05) / 2), r=0.005, seg=2))
    ix = sign * (IN_X - 0.015)
    card = [s.rbox((0.03, y1 - 0.05 + 1.60, BELT_Z - 0.02 - 0.90), (ix, (y1 - 0.05 - 1.60) / 2, (0.90 + BELT_Z - 0.02) / 2), r=0.01, seg=2),
            s.rbox((0.03, y1 - 0.05 + 1.17, 0.91 - 0.46), (ix, (y1 - 0.05 - 1.17) / 2, (0.46 + 0.91) / 2), r=0.01, seg=2)]
    s.groove(card[0], "Z", 1.12, 0.008, 0.003)
    if sign < 0:   # the driver's armrest
        card.append(s.rbox((0.07, 0.34, 0.045), (ix - sign * 0.045, -1.18, 1.06), r=0.018, seg=2))
    card += [s.rbox((0.014, 0.30, 0.09), (ix - sign * 0.034, -1.0, 0.62), r=0.005, seg=2),         # the pocket's lip
             s.rbox((0.04, 0.30, 0.014), (ix - sign * 0.02, -1.0, 0.577), r=0.004, seg=1)]          # its bottom
    panel = s.part("CabPanel" + n, card)
    sill = s.part("CabDash" + n, [s.rbox((0.05, y1 - 0.06 + 1.60, 0.028), (sign * (IN_X - 0.02), (y1 - 0.06 - 1.60) / 2, BELT_Z - 0.006),
                                         r=0.008, seg=2)])
    chrome = [s.rbox((0.016, 0.10, 0.02), (ix - sign * 0.022, -1.45, 1.13), r=0.006, seg=1),          # the inside handle
              s.rcyl(0.02, 0.012, (ix - sign * 0.021, -1.22, 0.93), axis="X", seg=14, r=0.003, bevel_seg=1),  # the crank's boss
              s.rbox((0.01, 0.014, 0.085), (ix - sign * 0.03, -1.22, 0.89), r=0.004, seg=1),          # its arm
              s.rcyl(0.011, 0.035, (ix - sign * 0.045, -1.22, 0.855), axis="X", seg=12, r=0.004, bevel_seg=1),  # its knob
              s.rcyl(0.007, 0.04, (sign * (IN_X - 0.02), -0.92, BELT_Z + 0.02), seg=10, r=0.003, bevel_seg=1),  # the lock knob
              s.rcyl(0.014, 0.012, (sign * (HALF_W + 0.004), y1 - 0.30, 1.13), axis="X", seg=14, r=0.003, bevel_seg=1)]  # the lock
    car.set_pivot(door, (sign * HALF_W, y0, 0.9))
    return [door, glass, handle, s.part("Dark" + n, dish), panel, sill, s.part("CabChrome" + n, chrome)]


def slide_door():
    """The sliding door on the passenger's side: a sheet with its window and a swage line, a long handle in its dish,
    the lock; inside a thin card (CabPanel) and a flat pull, so the door clears the body's side as it steps out and rolls
    back (CarOpening's StepOut); the rollers' arms at its rear edge."""
    y0, y1 = SLIDE
    a0, a1 = side_x(1)
    x = (a0 + a1) / 2
    lower = s.rbox((SKIN, y1 - y0, BELT_Z - SILL_Z), (x, (y0 + y1) / 2, (SILL_Z + BELT_Z) / 2), r=0.006, seg=1)
    s.groove(lower, "Z", 1.12, 0.012, 0.004)
    parts = [lower, s.rbox((SKIN, y1 - y0, 0.04), (x, (y0 + y1) / 2, WIN_TOP - 0.02), r=0.006, seg=1)]
    for y in (y0 + 0.025, y1 - 0.025):
        parts.append(s.rbox((SKIN, 0.05, WIN_TOP - BELT_Z), (x, y, (BELT_Z + WIN_TOP) / 2), r=0.006, seg=1))
    door = s.part("DoorSlide", parts)
    glass = s.part("GlassDoorSlide", [s.rbox((0.012, y1 - y0 - 0.09, WIN_TOP - BELT_Z - 0.01), (x, (y0 + y1) / 2, (BELT_Z + WIN_TOP) / 2 - 0.015),
                                             r=0.002, seg=1)])
    handle = s.part("AccentDoorSlide", [s.rbox((0.026, 0.22, 0.036), (HALF_W + 0.016, y0 + 0.2, 1.05), r=0.014, seg=2),
                                        s.rbox((0.03, 0.05, 0.03), (IN_X, y1 - 0.03, 0.47), r=0.008, seg=1),
                                        s.rbox((0.03, 0.05, 0.03), (IN_X, y1 - 0.03, BELT_Z + 0.01), r=0.008, seg=1)])
    dark = [s.rbox((0.012, 0.26, 0.07), (HALF_W + 0.002, y0 + 0.2, 1.05), r=0.02, seg=2),
            s.rbox((0.018, 0.026, WIN_TOP - BELT_Z - 0.04), (x, (y0 + y1) / 2, (BELT_Z + WIN_TOP) / 2 - 0.015), r=0.005, seg=2),
            seal("X", HALF_W + 0.001, [(y0 + 0.046, BELT_Z - 0.004), (y1 - 0.046, BELT_Z - 0.004), (y1 - 0.046, WIN_TOP - 0.036),
                                       (y0 + 0.046, WIN_TOP - 0.036)], 0.022, 0.010, 0.06)]
    card = [s.rbox((0.02, y1 - y0 - 0.12, 1.15 - 0.56), (IN_X - 0.01, (y0 + y1) / 2, (0.56 + 1.15) / 2), r=0.008, seg=2)]
    s.groove(card[0], "Z", 0.86, 0.008, 0.003)
    chrome = [s.rbox((0.008, 0.03, 0.18), (IN_X - 0.02 - 0.004, y0 + 0.16, 0.98), r=0.003, seg=1),
              s.rcyl(0.014, 0.012, (HALF_W + 0.008, y0 + 0.36, 1.05), axis="X", seg=14, r=0.003, bevel_seg=1)]
    car.set_pivot(door, (HALF_W, (y0 + y1) / 2, 1.1))
    return [door, glass, handle, s.part("DarkDoorSlide", dark), s.part("CabPanelDoorSlide", card), s.part("CabChromeDoorSlide", chrome)]


def rear_door(sign):
    """A rear door: hinged at the corner post on two exposed hinges, the two meeting in the middle; a window over a
    sheet; outside the hinges' straps, the handle and the lock on the right leaf, inside a card and a pull bar."""
    n = "DoorRearL" if sign < 0 else "DoorRearR"
    y = TAIL_Y - SKIN / 2
    w = REAR_POST - 0.005
    xc = sign * (0.001 + w / 2)
    lower = s.rbox((w, SKIN, 1.30 - SILL_Z - 0.02), (xc, y, (SILL_Z + 0.02 + 1.30) / 2), r=0.006, seg=1)
    s.groove(lower, "Z", 1.12, 0.012, 0.004)
    parts = [lower, s.rbox((w, SKIN, 0.07), (xc, y, WIN_TOP - 0.035), r=0.006, seg=1)]
    for x in (sign * 0.03, sign * (w - 0.03)):
        parts.append(s.rbox((0.06, SKIN, WIN_TOP - 1.30), (x, y, (1.30 + WIN_TOP) / 2), r=0.006, seg=1))
    door = s.part(n, parts)
    glass = s.part("Glass" + n, [s.rbox((w - 0.11, 0.012, WIN_TOP - 1.30 - 0.02), (xc, y, (1.30 + WIN_TOP) / 2 - 0.015), r=0.002, seg=1)])
    out = [door, glass]
    straps = [s.rbox((0.22, 0.012, 0.045), (sign * (w - 0.11), TAIL_Y + 0.006, z), r=0.006, seg=1) for z in (0.70, 1.62)]
    xa, xb = sorted((sign * 0.056, sign * (w - 0.056)))
    straps.append(seal("Y", TAIL_Y + 0.001, [(xa, 1.296), (xb, 1.296), (xb, WIN_TOP - 0.066), (xa, WIN_TOP - 0.066)], 0.022, 0.010, 0.05))
    out.append(s.part("Dark" + n, straps))
    card = [s.rbox((w - 0.10, 0.025, 1.25 - 0.58), (xc, TAIL_Y - SKIN - 0.0125, (0.58 + 1.25) / 2), r=0.01, seg=2)]
    s.groove(card[0], "Z", 0.96, 0.008, 0.003)
    out.append(s.part("CabPanel" + n, card))
    py = TAIL_Y - SKIN - 0.025
    chrome = [s.tube([Vector((sign * 0.20, py, 1.02)), Vector((sign * 0.20, py - 0.035, 1.05)),
                      Vector((sign * 0.20, py - 0.035, 1.19)), Vector((sign * 0.20, py, 1.22))], 0.011, res=1)]
    if sign > 0:
        out.append(s.part("Accent" + n, [s.rbox((0.17, 0.03, 0.036), (0.15, TAIL_Y + 0.018, 1.16), r=0.012, seg=2)]))
        chrome.append(s.rcyl(0.014, 0.012, (0.30, TAIL_Y + 0.008, 1.16), axis="Y", seg=14, r=0.003, bevel_seg=1))
    out.append(s.part("CabChrome" + n, chrome))
    car.set_pivot(door, (sign * (REAR_POST - 0.005), TAIL_Y, 1.1))
    return out


def door_flares():
    """The front arches' flares' share on the cab doors and the rubbing strips on the doors (each rides on its door)."""
    out = []
    for sign, n in ((-1, "DoorFront0"), (1, "DoorFront1")):
        pts = [Vector((sign * (HALF_W + 0.01), y, z)) for y, z in car.arc(FRONT_Y, 0.36, ARCH_R + 0.02, math.radians(121), math.radians(7), 14)]
        strip = s.rbox((0.016, FRONT_DOOR[1] - 0.02 - (FRONT_Y + ARCH_R + 0.05), 0.05),
                       (sign * (HALF_W + 0.006), (FRONT_DOOR[1] - 0.02 + FRONT_Y + ARCH_R + 0.05) / 2, 0.86), r=0.006, seg=1)
        out.append(s.part("AccentFlare" + n, [s.tube(pts, 0.018, res=1), strip]))
    strip = s.rbox((0.016, SLIDE[1] - SLIDE[0] - 0.06, 0.05), (HALF_W + 0.006, sum(SLIDE) / 2, 0.86), r=0.006, seg=1)
    out.append(s.part("AccentFlareDoorSlide", [strip]))
    return out


# --------------------------------------------------------------------------- outside bits

STEP_Z = 0.265                      # the step's top under the sliding door


def step_board():
    """The step under the sliding door: a ribbed board hung low on the sill."""
    y0, y1 = SLIDE[0] + 0.06, SLIDE[1] - 0.06
    board = s.rbox((0.20, y1 - y0, 0.035), (HALF_W - 0.01, (y0 + y1) / 2, STEP_Z - 0.0175), r=0.012, seg=3)
    for k in range(5):
        s.groove(board, "X", HALF_W - 0.07 + 0.03 * k, 0.012, 0.004)
    return board


def steps_steel():
    """CabSteel outside: the sliding door's step's brackets, the bent tube of the step under the rear bumper."""
    parts = [s.rbox((0.12, 0.03, 0.16), (HALF_W - 0.09, y, STEP_Z + 0.05), r=0.006, seg=1) for y in (SLIDE[0] + 0.20, SLIDE[1] - 0.20)]
    y, z = TAIL_Y + 0.14, 0.15
    bar = [Vector((-0.50, TAIL_Y - 0.12, 0.30)), Vector((-0.46, y - 0.05, z + 0.03)), Vector((-0.42, y, z)), Vector((0.0, y, z)),
           Vector((0.22, y, z)), Vector((0.26, y - 0.05, z + 0.03)), Vector((0.30, TAIL_Y - 0.12, 0.30))]
    return parts + [s.tube(bar, 0.019, res=3)]


def accent():
    """Black plastic: the bumpers wrapping the corners, the front arches' flares on the wings, the rear arches' flares, the rubbing strips, the step
    under the sliding door and its rear track."""
    def bumper(y, back, depth, z, h, r):
        """One moulding wrapping the corners: a thick U in plan (its arms along the sides), all its edges round."""
        sign = -1 if back < y else 1
        u = s.rbox((2 * HALF_W + 0.07, abs(back - y), h), (0, (y + back) / 2, z), r=r, seg=5)
        u = s.boolean(u, s.rbox((2 * HALF_W - 0.06, 2.0, h + 0.1), (0, y + sign * (depth + 1.0), z), r=0.0, seg=1))
        s.groove(u, "Z", z + h * 0.18, 0.012, 0.006)         # (a pressed line round the whole of it)
        return u

    parts = [bumper(NOSE_Y - 0.15, NOSE_Y + 0.33, 0.18, 0.53, 0.26, 0.085),
             bumper(TAIL_Y + 0.13, TAIL_Y - 0.16, 0.16, 0.31, 0.20, 0.07),
             step_board(),
             s.rbox((0.026, 1.10, 0.032), (HALF_W + 0.012, SLIDE[1] + 0.58, BELT_Z - 0.04), r=0.01, seg=1)]
    for sign in (-1, 1):
        pts = [Vector((sign * (HALF_W + 0.01), y, z)) for y, z in car.arc(FRONT_Y, 0.36, ARCH_R + 0.02, math.radians(173), math.radians(125), 9)]
        parts.append(s.tube(pts, 0.018, res=2))
        # (the door side's flatter: the sliding door rolls back 7 cm out over it)
        pts = [Vector((sign * (HALF_W + (-0.008 if sign > 0 else 0.01)), y, z)) for y, z in car.arc(REAR_Y, 0.36, ARCH_R + 0.012, math.radians(174), math.radians(6), 22)]
        parts.append(s.tube(pts, 0.018, res=2))
    for ya, yb in ((B_PILLAR[1] + 0.01, REAR_Y - ARCH_R - 0.04), (REAR_Y + ARCH_R + 0.04, TAIL_Y - 0.15)):
        parts.append(s.rbox((0.016, yb - ya, 0.05), (-(HALF_W + 0.006), (ya + yb) / 2, 0.86), r=0.006, seg=1))
    return parts


def dark():
    """Black: the grille's field, the headlights' housings and the bumper's intake, the underbody (the floor's pan, the
    ladder frame, the fuel tank, the springs), the wiper arms and blades, the windows' rubber seals, the
    rear doors' hinges, the antenna, the roof hatch's frame, the plates' frames, the plate lamp's hood."""
    parts = [car.prism(rounded([(a * 0.44, 0.84 + b * 0.09) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], 0.04), "Y", NOSE_Y - 0.019, NOSE_Y + 0.011, r=0.0),
             s.rbox((1.0, 0.02, 0.07), (0, NOSE_Y - 0.151, 0.445), r=0.01, seg=1),
             s.rbox((1.40, TAIL_Y - SCREEN_BASE[0] - 0.1, 0.15), (0, (TAIL_Y + SCREEN_BASE[0]) / 2, FLOOR_Z - 0.125), r=0.02, seg=1),
             s.rbox((0.44, 0.80, 0.20), (-0.71, 0.20, 0.33), r=0.03, seg=2)]                                 # the fuel tank
    for sign in (-1, 1):
        parts.append(s.rbox((0.08, 5.15, 0.12), (sign * 0.48, 0.05, 0.36), r=0.01, seg=1))                 # the frame's rails
        parts.append(car.prism(rounded([(sign * 0.68 + a * 0.215, 0.84 + b * 0.095) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], 0.05), "Y", NOSE_Y - 0.014, NOSE_Y + 0.02, r=0.0))      # the lamps' housings
        parts.append(s.rbox((0.06, 1.0, 0.04), (sign * 0.55, REAR_Y, 0.28), r=0.012, seg=2))              # the springs
    for x in (-0.35, 0.35):
        base = Vector((x - 0.25, -1.99, 1.155))
        tip = Vector((x + 0.2, screen_y(1.55) - 0.025, 1.55))
        parts.append(s.tube([base, tip], 0.008, res=1, smooth=False))
        parts.append(s.tube([base + Vector((0.01, -0.014, 0.02)), tip + Vector((0.01, -0.014, 0.02))], 0.006, res=1, smooth=False))
    for sign, spans in PANES.items():
        for y0, y1 in spans:
            parts.append(seal("X", sign * (HALF_W + 0.002), [(y0 - 0.004, BELT_Z - 0.004), (y1 + 0.004, BELT_Z - 0.004),
                                                             (y1 + 0.004, WIN_TOP + 0.002), (y0 - 0.004, WIN_TOP + 0.002)], 0.026, 0.012, 0.06))
    # the rubber the doors shut against, behind every seam: no daylight through it — before the cab doors the whole
    # bulkhead under the cowl, the B-pillar's and the sliding door's back jamb's, the corner posts' at the rear
    parts.append(s.rbox((2 * IN_X - 0.006, 0.024, 0.42), (0, COWL_Y + 0.010, 0.925), r=0.0, seg=1))
    for sign in (-1, 1):
        parts.append(s.rbox((0.010, 0.145 if sign > 0 else 0.06, WIN_TOP - SILL_Z - 0.06), (sign * (IN_X - 0.006), -0.741 if sign > 0 else -0.785, (WIN_TOP + SILL_Z) / 2),
                            r=0.003, seg=1))
        parts.append(s.rbox((0.032, 0.010, WIN_TOP - SILL_Z - 0.06), (sign * (REAR_POST - 0.004), TAIL_Y - SKIN - 0.006, (WIN_TOP + SILL_Z) / 2),
                            r=0.003, seg=1))
    parts.append(s.rbox((0.010, 0.036, WIN_TOP - SILL_Z - 0.06), (IN_X - 0.006, SLIDE[1] + 0.016, (WIN_TOP + SILL_Z) / 2), r=0.003, seg=1))
    # the windscreen's rubber: along the cowl, up the pillars, under the roof's brow
    lo, hi = Vector((HALF_W - 0.075, SCREEN_BASE[0] + 0.006, SCREEN_BASE[1] + 0.018)), Vector((HALF_W - 0.085, SCREEN_TOP[0] + 0.004, WIN_TOP - 0.012))
    rubber = [Vector((0, lo.y, lo.z)), lo, hi, Vector((0, hi.y, hi.z))]
    rubber = rubber + [Vector((-p.x, p.y, p.z)) for p in (hi, lo)]
    for a, b in zip(rubber, rubber[1:] + rubber[:1]):
        parts.append(s.tube([a + (b - a) * (k / 8) for k in range(9)], 0.013, res=2, smooth=False))
    parts += [s.rcyl(0.016, 0.09, (sign * (REAR_POST - 0.005), TAIL_Y + 0.006, z), seg=12, r=0.004, bevel_seg=1)
              for sign in (-1, 1) for z in (0.70, 1.62)]
    # the saloon windows are sliders: the bar where their two panes overlap, its latch
    for sign, spans in PANES.items():
        for y0, y1 in spans:
            mid = (y0 + y1) / 2
            parts.append(s.rbox((0.018, 0.026, WIN_TOP - BELT_Z - 0.01), (sign * (HALF_W - 0.012), mid, (BELT_Z + WIN_TOP) / 2), r=0.005, seg=2))
            parts.append(s.rbox((0.020, 0.022, 0.05), (sign * (HALF_W - 0.026), mid + 0.024, 1.52), r=0.005, seg=2))
    # the cab doors' hinges on the wings
    for sign in (-1, 1):
        for z in (0.80, 1.06):
            parts.append(s.rcyl(0.011, 0.075, (sign * (HALF_W + 0.006), FRONT_DOOR[0] - 0.004, z), seg=14, r=0.003, bevel_seg=2))
            parts.append(s.rbox((0.010, 0.05, 0.055), (sign * (HALF_W + 0.001), FRONT_DOOR[0] - 0.026, z), r=0.004, seg=2))
    parts.append(s.tube([Vector((0.45, SCREEN_TOP[0] + 0.12, ROOF_Z - 0.01)), Vector((0.45, SCREEN_TOP[0] + 0.25, ROOF_Z + 0.42))], 0.004, res=1, smooth=False))
    parts.append(s.rcyl(0.018, 0.03, (0.45, SCREEN_TOP[0] + 0.12, ROOF_Z), seg=10, r=0.004, bevel_seg=1))
    parts += ring_z(ROOF_Z + 0.005, -0.30, 0.30, 0.64, 1.10, 0.04, 0.03)
    parts += ring_y(NOSE_Y - 0.155, -0.28, 0.28, 0.49, 0.61, 0.015, 0.012) + ring_y(TAIL_Y + 0.135, -0.28, 0.28, 0.27, 0.39, 0.015, 0.012)
    parts.append(s.rbox((0.12, 0.03, 0.03), (0, TAIL_Y + 0.15, 0.395), r=0.008, seg=1))
    parts += [s.rbox((0.085, 0.012, 0.43), (sign * (HALF_W - 0.06), TAIL_Y + 0.005, 0.795), r=0.01, seg=1) for sign in (-1, 1)]
    return parts + wheel_housings()


def wheel_housings():
    """Over each wheel under the body: a black arch liner from sill to sill with its inner side closed (nothing of the
    underside or the daylight past it seen through the arch); the axles and the rear axle's differential."""
    parts = []
    for sign in (-1, 1):
        for y in (FRONT_Y, REAR_Y):
            x0 = FRONT_TUB[0] + 0.009 if y == FRONT_Y else HOUSING_X + 0.014     # (outside the tub's, the housing's closed side)
            x1 = 1.0
            liner = s.boolean(s.rcyl(ARCH_R - 0.002, x1 - x0, (sign * (x0 + x1) / 2, y, WHEEL_R), axis="X", seg=48, r=0.0),
                              s.rcyl(ARCH_R - 0.014, 0.4, (sign * (x0 + 0.005 + 0.2), y, WHEEL_R), axis="X", seg=48, r=0.0))
            parts.append(s.boolean(liner, s.rbox((0.5, 1.2, 0.9), (sign * 0.835, y, SILL_Z + 0.012 - 0.45), r=0.0, seg=1)))
    for y in (FRONT_Y, REAR_Y):
        parts.append(s.rcyl(0.04, 2 * WHEEL_X - 0.02, (0, y, WHEEL_R), axis="X", seg=10, r=0.005))
    parts.append(s.rcyl(0.075, 0.36, (0, REAR_Y, WHEEL_R), axis="X", seg=16, r=0.01))
    return parts


def exhaust():
    """The exhaust (CabSteel): a pipe under the door side to a silencer and out under the rear bumper."""
    pipe = s.tube([Vector((0.30, -2.0, 0.30)), Vector((0.30, -0.6, 0.26)), Vector((0.42, -0.4, 0.26)), Vector((0.64, -0.1, 0.26)),
                   Vector((0.64, 2.0, 0.26)), Vector((0.64, 2.55, 0.19)), Vector((0.64, 2.82, 0.17))], 0.025, res=1, smooth=False)
    return [pipe, s.rcyl(0.10, 0.55, (0.64, 0.45, 0.26), axis="Y", seg=16, r=0.02)]


def spare():
    """The spare wheel slung under the tail, lying flat (black)."""
    tyre, rim = car.wheel_parts(scale=0.33 / car.WHEEL_R, width=WHEEL_W / car.WHEEL_W, lugs=False, seg=24)
    for bm in [tyre, *rim]:
        car.orient(bm, (0, 0, -1), (0, 2.25, 0.21))
    return [tyre, *rim]


def glass():
    """The windscreen, the saloon windows, the roof hatch's lid, the fog lamps' and the reversing lamps' lenses."""
    rise = Vector((0, SCREEN_TOP[0] - SCREEN_BASE[0], SCREEN_TOP[1] - SCREEN_BASE[1]))
    tilt = -math.asin(rise.y / rise.length)
    mid = (Vector((0, *SCREEN_BASE)) + Vector((0, *SCREEN_TOP))) / 2
    parts = [s.rbox((2 * HALF_W - 0.1, 0.012, rise.length + 0.02), (0, mid.y + 0.012, mid.z), r=0.004, seg=1, rot=(tilt, 0, 0))]
    for sign, spans in PANES.items():
        a0, a1 = side_x(sign)
        for y0, y1 in spans:
            parts.append(s.rbox((0.012, y1 - y0 + 0.01, WIN_TOP - BELT_Z + 0.01), ((a0 + a1) / 2, (y0 + y1) / 2, (BELT_Z + WIN_TOP) / 2),
                                r=0.002, seg=1))
    parts.append(s.rbox((0.60, 0.46, 0.04), (0, 0.87, ROOF_Z + 0.02), r=0.015, seg=2))
    for sign in (-1, 1):
        parts.append(s.rcyl(0.04, 0.012, (sign * 0.74, NOSE_Y - 0.152, 0.455), axis="Y", seg=16, r=0.004, bevel_seg=1))
        parts.append(s.rbox((0.07, 0.012, 0.055), (sign * (HALF_W - 0.06), TAIL_Y + 0.012, 0.725), r=0.006, seg=1))
    return parts


def head_lights():
    """EyeHead: two round lamps in each wide headlight (always on high: the game's beams)."""
    return [s.rcyl(0.062, 0.02, (sign * x, NOSE_Y - 0.012, 0.84), axis="Y", seg=20, r=0.006, bevel_seg=1)
            for sign in (-1, 1) for x in (0.57, 0.74)]


def head_chrome():
    """CabChrome outside: the headlights' reflector rings and frames, the grille's bars and its blank badge's ring, the
    fog lamps' rings, the plates' bolts."""
    parts = []
    for sign in (-1, 1):
        for x in (0.57, 0.74):
            parts.append(car.orient(car.torus(0.068, 0.008, 24, 6), (0, -1, 0), (sign * x, NOSE_Y - 0.014, 0.84)))
        parts.append(car.orient(car.torus(0.046, 0.007, 20, 6), (0, -1, 0), (sign * 0.74, NOSE_Y - 0.152, 0.455)))
        outline = rounded([(sign * 0.68 + a * 0.222, 0.84 + b * 0.102) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], 0.055)
        rim = car.prism(outline, "Y", NOSE_Y - 0.022, NOSE_Y + 0.01, r=0.0)
        rim = s.boolean(rim, car.prism(rounded([(sign * 0.68 + a * 0.208, 0.84 + b * 0.088) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], 0.045), "Y",
                                       NOSE_Y - 0.1, NOSE_Y + 0.1, r=0.0))
        parts.append(s.bevel_edges(rim, 0.004, 2, angle=50))
    for z in (0.79, 0.84, 0.89):
        parts.append(s.rbox((0.84, 0.014, 0.018), (0, NOSE_Y - 0.022, z), r=0.006, seg=1))
    parts.append(car.orient(s.place(car.torus(0.055, 0.008, 28, 6), scale=(1.0, 0.62, 1.0)), (0, -1, 0), (0, NOSE_Y - 0.034, 0.84)))
    for x in (-0.24, 0.24):
        parts.append(s.rcyl(0.008, 0.008, (x, NOSE_Y - 0.164, 0.55), axis="Y", seg=8, r=0.002, bevel_seg=1))
        parts.append(s.rcyl(0.008, 0.008, (x, TAIL_Y + 0.144, 0.33), axis="Y", seg=8, r=0.002, bevel_seg=1))
    return parts


def plates():
    """CabPlate: the number plates, front and rear, blank."""
    return [s.rbox((0.52, 0.008, 0.112), (0, NOSE_Y - 0.158, 0.55), r=0.004, seg=1),
            s.rbox((0.52, 0.008, 0.112), (0, TAIL_Y + 0.138, 0.33), r=0.004, seg=1)]


def amber():
    """CabAmber: the indicators (unlit) at the headlights' outer ends, the side repeaters on the wings, the rear
    clusters' middle, the clearance lamps over the windscreen."""
    parts = []
    for sign in (-1, 1):
        parts.append(s.rbox((0.058, 0.014, 0.13), (sign * 0.855, NOSE_Y - 0.014, 0.84), r=0.006, seg=2))
        parts.append(s.rbox((0.012, 0.07, 0.03), (sign * (HALF_W + 0.002), -2.25, 0.86), r=0.006, seg=1))
        parts.append(lens((0.07, 0.022, 0.09), (sign * (HALF_W - 0.06), TAIL_Y + 0.014, 0.81)))
    for x in (-0.30, 0.0, 0.30):                            # the clearance lamps on the roof's brow
        parts.append(s.rbox((0.085, 0.045, 0.030), (x, SCREEN_TOP[0] + 0.17, ROOF_Z + 0.008), r=0.012, seg=3))
    return parts


def lens(size, at):
    """A rear lamp's lens: rounded, its face ribbed."""
    bm = s.rbox(size, at, r=0.008, seg=2)
    for k in range(int(size[2] / 0.012) - 1):
        s.groove(bm, "Z", at[2] - size[2] / 2 + 0.012 * (k + 1), 0.005, 0.002)
    return bm


def tail_lights():
    """EyeTail: the rear clusters' red top and bottom, the high brake lamp over the doors."""
    parts = []
    for sign in (-1, 1):
        x = sign * (HALF_W - 0.06)
        parts.append(lens((0.07, 0.022, 0.12), (x, TAIL_Y + 0.014, 0.93)))
        parts.append(lens((0.07, 0.022, 0.05), (x, TAIL_Y + 0.014, 0.655)))
    parts.append(s.rbox((0.30, 0.012, 0.035), (0, TAIL_Y + 0.008, WIN_TOP + 0.06), r=0.008, seg=1))
    return parts


RIM_R, RIM_AT = 0.205, 0.052           # the disc's radius to the tyre's bead, the dish's face from the wheel's middle


def rim_parts():
    """A steel wheel's outer face around +Z: the flange rolled over the tyre's bead, the well, the dished disc with its ring
    of slots, the hub's cup with its cap, five nuts on their cones, the valve."""
    f = RIM_AT
    disc = s.lathe([(0.0, f + 0.004), (0.050, f + 0.004), (0.058, f - 0.002), (0.066, f - 0.010), (0.112, f - 0.012), (0.128, f - 0.002),
                    (0.142, f + 0.006), (0.156, f + 0.002), (0.168, f - 0.014), (0.176, f - 0.030), (0.184, f - 0.026), (0.190, f + 0.010),
                    (0.196, f + 0.030), (RIM_R, f + 0.036), (RIM_R + 0.008, f + 0.034), (RIM_R + 0.012, f + 0.026), (RIM_R + 0.010, f + 0.016),
                    (RIM_R, f + 0.010), (0.198, f - 0.03), (0.196, f - 0.034), (0.0, f - 0.034)], seg=48)
    for k in range(10):
        t = 2 * math.pi * k / 10
        slot = s.rbox((0.018, 0.036, 0.2), (0, 0, 0), r=0.0085, seg=3, vertical_only=True)
        disc = s.boolean(disc, s.place(slot, (0.147 * math.cos(t), 0.147 * math.sin(t), f), rot=(0, 0, t)))
    parts = [disc, s.lathe([(0.0, f + 0.040), (0.018, f + 0.039), (0.027, f + 0.034), (0.031, f + 0.024), (0.032, f), (0.0, f)], seg=28)]
    for k in range(5):
        t = 2 * math.pi * (k + 0.5) / 5
        x, y = 0.088 * math.cos(t), 0.088 * math.sin(t)
        parts += [s.rcyl(0.013, 0.006, (x, y, f - 0.009), seg=14, r=0.002, bevel_seg=1), s.rcyl(0.0105, 0.018, (x, y, f - 0.001), seg=6, r=0.002, bevel_seg=1),
                  s.rcyl(0.005, 0.010, (x, y, f + 0.012), seg=8, r=0.001, bevel_seg=1)]
    parts.append(s.rcyl(0.004, 0.03, (0.183, 0.0, f + 0.002), seg=8, r=0.001, bevel_seg=1))
    return parts


# the road tyre's section (radius, along the axle; the outer side +): the bead, the sidewall with its two raised rings, the
# shoulder, the tread's five ribs with the grooves between them (row 1: cut across by its sipes)
TYRE = ([(0.205, -0.085, 0), (0.235, -0.104, 0), (0.285, -0.110, 0), (0.325, -0.104, 0), (0.345, -0.094, 0), (0.354, -0.084, 1)]
        + [(radius, w + dw, row) for w in (-0.054, -0.018, 0.018, 0.054) for radius, dw, row in
           ((0.3595, -0.006, 1), (0.350, -0.004, 0), (0.350, 0.004, 0), (0.3595, 0.006, 1))]
        + [(0.354, 0.084, 1), (0.345, 0.094, 0), (0.325, 0.104, 0), (0.318, 0.1085, 0), (0.310, 0.1085, 0), (0.306, 0.107, 0), (0.285, 0.110, 0),
           (0.245, 0.107, 0), (0.240, 0.110, 0), (0.230, 0.109, 0), (0.224, 0.102, 0), (0.205, 0.085, 0)])


def wheel(name, x_sign, y):
    """A wheel: its tyre (the part that turns and steers) and, turning with it, the painted steel rim and the dark behind
    its slots (CabRim<name>, DarkRim<name>)."""
    tyre = car.revolve([(radius, w) for radius, w, _ in TYRE], 120, radial=lambda i, k, radius: radius - (0.006 if TYRE[k][2] and i % 3 == 0 else 0.0))
    centre = Vector((x_sign * WHEEL_X, y, WHEEL_R))
    back = [s.rcyl(0.19, 0.06, (0, 0, RIM_AT - 0.062), seg=24, r=0.0)]
    out = []
    for role, bms in (("Accent", [tyre]), ("CabRim", rim_parts()), ("DarkRim", back)):
        for bm in bms:
            car.orient(bm, (x_sign, 0, 0), centre)
        out.append(car.set_pivot(s.part(role + name, bms), centre))
    return out


def steering():
    """The pickup's wheel (the same rim, CarLook.RimRadius) at the van's hub."""
    car.STEER_HUB = STEER_HUB
    return car.steering()


# --------------------------------------------------------------------------- the cab

# the dash's side profile (y, z) round from the firewall: under the windscreen, the top pad falls to a soft lip, the face
# goes down to the knee roll
DASH_PROFILE = [(-1.90, 0.855), (-1.90, 1.175), (-1.84, 1.205), (-1.77, 1.222), (-1.70, 1.232), (-1.668, 1.226),
                (-1.648, 1.206), (-1.655, 1.182), (-1.662, 0.93), (-1.70, 0.878), (-1.80, 0.855)]
DASH_X = IN_X - 0.004
FACE_Y = -1.66
PEDALS = {"Clutch": (0.15, 0.085), "Brake": (-0.01, 0.11)}     # x from the driver's middle, pad width
GAS_DX, GAS_Y, GAS_TILT = -0.17, TOE_Y + 0.04, math.radians(30)


def pod(dx=0.0, dn=0.0, du=0.0):
    return POD + Vector((dx, 0, 0)) + car.POD_N * dn + car.POD_U * du


def cab_dash():
    """CabDash: the dash with its padded roll and a shut line, the gauge cowl on its plinth, the centre stack (the
    pickup's, its radio pocket, heater knobs and vents) moved into place, the glovebox lid, the round vents' rims, the
    column shroud and its stalks, the gear lever's knob and its boot's bezel on the console, the handbrake's
    housing, the mirror."""
    tilt = (car.POD_TILT, 0, 0)
    dash = car.prism(DASH_PROFILE, "X", -DASH_X, DASH_X, r=0.015, seg=2)
    s.groove(dash, "Z", 1.02, 0.006, 0.004)
    parts = [dash, s.tube([(-DASH_X + 0.01, -1.662, 0.95), (DASH_X - 0.01, -1.662, 0.95)], 0.028, res=3, smooth=False)]
    cowl = s.rbox((0.50, 0.17, 0.17), pod(0, -0.03, 0.005), r=0.03, seg=3, rot=tilt, taper=(0.96, 0.9))
    cowl = s.boolean(cowl, s.rbox((0.45, 0.2, 0.125), pod(0, 0.1, -0.002), r=0.018, seg=2, rot=tilt))
    s.bevel_edges(cowl, 0.006, 2, angle=60)
    parts += [cowl, s.rbox((0.34, 0.15, 0.22), (DRIVER_X, -1.645, 1.31), r=0.03, seg=3, taper=(0.85, 0.75))]
    d = RADIO_SHIFT
    stack = s.rbox((0.35, 0.09, 0.31), Vector((0, -0.58, 1.012)) + d, r=0.016, seg=2, taper=(1.0, 0.85))
    stack = s.boolean(stack, s.rbox((0.306, 0.1, 0.102), Vector((0, -0.525, 1.046)) + d, r=0.006, seg=1))
    s.bevel_edges(stack, 0.003, 1, angle=60)
    parts.append(stack)
    for x in (-0.09, 0.0, 0.09):
        knob = s.lathe([(0.0, 0.0), (0.019, 0.0), (0.019, 0.004), (0.016, 0.008), (0.016, 0.02), (0.012, 0.024), (0.0, 0.024)], seg=18)
        parts.append(car.orient(knob, (0, 1, 0), Vector((x, -0.537, 0.955)) + d))
    for z in (1.12, 1.135, 1.15):
        parts += s.mirror_x(s.rbox((0.116, 0.012, 0.005), Vector((0.075, -0.532, z)) + d, r=0.002, seg=1))
    parts.append(s.rbox((0.40, 0.014, 0.13), (0.55, FACE_Y + 0.003, 1.04), r=0.008, seg=2))
    for x in (-0.86, 0.86):
        parts.append(car.orient(car.torus(0.04, 0.008, 20, 6), (0, 1, 0), (x, FACE_Y + 0.006, 1.10)))
        for dz in (-0.012, 0.012):
            parts.append(s.rbox((0.07, 0.006, 0.007), (x, FACE_Y + 0.008, 1.10 + dz), r=0.002, seg=1))
    axis = car.STEER_AXIS
    shroud = s.loft([(-0.30, 0.06, 0.066, 3), (-0.16, 0.055, 0.058, 3), (-0.07, 0.045, 0.046, 3)], seg=16, round_caps=0.012)
    parts.append(car.orient(shroud, axis, STEER_HUB))
    at = STEER_HUB - axis * 0.1
    for sx in (-1, 1):
        parts.append(s.tube([at + Vector((sx * 0.03, 0, 0)), at + Vector((sx * 0.1, 0.0, -0.012)),
                             at + Vector((sx * 0.15, 0.01, -0.03))], 0.006, res=1, segments_per=4))
        parts.append(s.rcyl(0.011, 0.04, at + Vector((sx * 0.155, 0.011, -0.032)), axis="X", seg=10, r=0.004, bevel_seg=1))
    parts.append(s.ball(0.03, GEAR_KNOB, seg=20, scale=(1, 1, 0.9)))
    parts.append(s.rbox((0.13, 0.15, 0.02), GEAR_ROOT + Vector((0, 0, 0.006)), r=0.009, seg=2))       # the boot's bezel
    parts.append(s.rbox((0.05, 0.16, 0.03), BRAKE_ROOT + Vector((0, 0.04, 0.005)), r=0.012, seg=2))   # the handbrake's housing
    at = Vector((0, SCREEN_TOP[0] + 0.07, WIN_TOP - 0.06))
    parts.append(s.tube([at + Vector((0, -0.01, 0.06)), at + Vector((0, 0.005, 0)), at + Vector((0, 0.02, -0.03))], 0.008, res=1, segments_per=4))
    parts.append(s.rbox((0.25, 0.035, 0.07), at + Vector((0, 0.03, -0.065)), r=0.014, seg=2, taper=(0.96, 0.8)))
    return parts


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
    door, the ribbed mats in the footwells, the gear lever's bellows boot, the handbrake's grip, the shelf's mat, the
    rear bumper's step."""
    y0, y1 = TOE_Y - 0.01, TAIL_Y - SKIN - 0.004
    floor = s.rbox((2 * IN_X + 0.008, y1 - y0, 0.05), (0, (y0 + y1) / 2, FLOOR_Z - 0.025), r=0.005, seg=1)
    floor = s.boolean(floor, s.rbox((0.30, SLIDE[1] - SLIDE[0] - 0.02, 0.2), (IN_X - 0.13, sum(SLIDE) / 2, FLOOR_Z), r=0.0, seg=1))
    for sign in (-1, 1):
        floor = s.boolean(floor, s.rbox((0.30, 0.70, 0.2), (sign * (FRONT_TUB[0] + 0.16), FRONT_Y, FLOOR_Z), r=0.0, seg=1))
        floor = s.boolean(floor, s.rbox((0.30, 0.90, 0.2), (sign * (HOUSING_X + 0.16), REAR_Y, FLOOR_Z), r=0.0, seg=1))
        floor = s.boolean(floor, s.rbox((0.10, 0.60, 0.2), (sign * (IN_X + 0.016), FRONT_DOOR[1] - 0.30, FLOOR_Z), r=0.0, seg=1))   # (the cab doors' cards)
        floor = s.boolean(floor, s.rbox((0.2, 0.3, 0.2), (sign * 1.0, TAIL_Y - 0.07, FLOOR_Z), r=0.0, seg=1))
    for y in [-1.61 + 0.06 * k for k in range(71)]:
        s.groove(floor, "Y", y, 0.012, 0.002)
    well = SLIDE[1] - SLIDE[0] - 0.04
    parts = [floor, s.rbox((0.275, well, 0.04), (0.8475, sum(SLIDE) / 2, WELL_Z - 0.024), r=0.005, seg=1),
             s.rbox((0.02, well, FLOOR_Z - WELL_Z + 0.03), (0.71, sum(SLIDE) / 2, (FLOOR_Z + WELL_Z) / 2 - 0.015), r=0.004, seg=1)]
    for x, w, y in ((DRIVER_X, 0.44, -1.23), (0.36, 0.74, -1.40)):        # (the passengers' feet reach further)
        parts.append(s.rbox((w, 0.38, 0.012), (x, y, FLOOR_Z + 0.006), r=0.004, seg=1))
        for k in range(5):
            parts.append(s.rbox((w - 0.08, 0.014, 0.008), (x, y - 0.14 + k * 0.07, FLOOR_Z + 0.0135), r=0.003, seg=1))
    boot = [(0.05, 0.0)]                          # the gear lever's boot out of its bezel on the console, along the lever
    for k in range(1, 13):
        u = k / 12
        fold = (0.005 - 0.0025 * u) * math.cos(k * math.pi)
        boot.append((0.046 - 0.032 * u ** 0.8 + fold, 0.08 * u))
    boot.append((0.0, 0.082))
    lever = (GEAR_KNOB - GEAR_ROOT).normalized()
    parts.append(car.orient(s.lathe(boot, seg=20), lever, GEAR_ROOT + lever * 0.012))
    parts.append(s.tube([BRAKE_ROOT + Vector((0, 0.09, 0.036)), BRAKE_ROOT + Vector((0, 0.20, 0.072))], 0.015, res=1, smooth=False))   # the handbrake's grip
    step = s.rbox((0.80, 0.10, 0.012), (0, TAIL_Y + 0.08, 0.416), r=0.004, seg=1)
    for x in [-0.36 + 0.06 * k for k in range(13)]:
        s.groove(step, "X", x, 0.012, 0.003)
    parts.append(step)
    return parts


def cab_steel():
    """CabSteel: the gear lever, the handbrake's lever, the saloon seats' frames, the shelf's frame."""
    lever = (GEAR_KNOB - GEAR_ROOT).normalized()
    parts = [s.tube([GEAR_ROOT, GEAR_ROOT + lever * 0.16 + Vector((0, -0.012, 0)), GEAR_KNOB - lever * 0.02], 0.0095, res=2, segments_per=5),
             s.tube([BRAKE_ROOT + Vector((0, -0.01, 0.012)), BRAKE_ROOT + Vector((0, 0.10, 0.04))], 0.010, res=1, smooth=False)]
    return parts + seat_frames() + shelf_frame()


def cab_chrome():
    """CabChrome: the dials' bezels, the knobs' pointers, the lighter, the glovebox latch, the headrests' posts, the
    mirror's glass, the grab pole, the sliding door's step plate and the floor's nosing, the visors' rods, the
    rear threshold."""
    parts = []
    for sx in (-1, 1):
        parts.append(s.tube([(sx * 0.205, SCREEN_TOP[0] + 0.115, CEIL_Z - 0.026), (sx * 0.64, SCREEN_TOP[0] + 0.115, CEIL_Z - 0.026)],
                            0.006, res=1, smooth=False))
    for dx, r in car.DIALS:
        parts.append(car.orient(car.torus(r + 0.003, 0.0045, 28, 6), car.POD_N, pod(dx, 0.003, 0)))
    d = RADIO_SHIFT
    for x in (-0.09, 0.0, 0.09):
        parts.append(s.rbox((0.003, 0.004, 0.012), Vector((x, -0.5115, 0.963)) + d, r=0.001, seg=1))
    parts.append(s.rcyl(0.014, 0.012, Vector((0, -0.531, 0.895)) + d, axis="Y", seg=14, r=0.003, bevel_seg=1))
    parts.append(s.rbox((0.06, 0.012, 0.016), (0.55, FACE_Y + 0.013, 1.08), r=0.005, seg=1))
    for x, y, w in SEATS:
        top = back_top(x, y)
        for dx in (-0.07, 0.07):
            parts.append(s.rcyl(0.006, 0.10, (x + dx, top.y - 0.005, top.z + 0.045), seg=8, r=0.002, bevel_seg=1,
                                rot=(math.radians(-10), 0, 0)))
    at = Vector((0, SCREEN_TOP[0] + 0.07, WIN_TOP - 0.06))
    parts.append(s.rbox((0.23, 0.006, 0.05), at + Vector((0, 0.049, -0.065)), r=0.008, seg=1))
    parts.append(s.rcyl(0.018, CEIL_Z - FLOOR_Z, (POLE.x, POLE.y, (FLOOR_Z + CEIL_Z) / 2), seg=14, r=0.003, bevel_seg=1))
    for z in (FLOOR_Z + 0.01, CEIL_Z - 0.01):
        parts.append(s.rcyl(0.032, 0.02, (POLE.x, POLE.y, z), seg=14, r=0.005, bevel_seg=1))
    well = SLIDE[1] - SLIDE[0] - 0.04
    parts.append(s.rbox((0.27, well, 0.008), (0.8475, sum(SLIDE) / 2, WELL_Z - 0.002), r=0.003, seg=1))
    parts.append(s.rbox((0.03, well, 0.03), (0.70, sum(SLIDE) / 2, FLOOR_Z - 0.012), r=0.004, seg=1))
    parts.append(s.rbox((2 * REAR_POST - 0.01, 0.03, 0.012), (0, TAIL_Y - SKIN - 0.02, FLOOR_Z + 0.004), r=0.003, seg=1))
    return parts


def cab_liner():
    """CabLiner: the headliner from the windscreen's header to the rear doors with seams across it, the roof hatch's
    opening framed in it, the sun visors folded up against it."""
    y0, y1 = SCREEN_TOP[0] + 0.13, TAIL_Y - 0.06
    liner = s.rbox((2 * ROOF_IN - 0.004, y1 - y0, 0.02), (0, (y0 + y1) / 2, CEIL_Z + 0.01), r=0.006, seg=1)
    liner = s.boolean(liner, s.rbox((0.56, 0.42, 0.1), (0, 0.87, CEIL_Z), r=0.0, seg=1))
    for gy in (-0.85, -0.2, 0.45, 1.35, 2.05):
        s.groove(liner, "Y", gy, 0.01, 0.004)
    parts = [liner] + s.mirror_x(s.rbox((0.38, 0.17, 0.024), (0.42, SCREEN_TOP[0] + 0.19, CEIL_Z - 0.026), r=0.01, seg=2))
    return parts + ring_z(CEIL_Z - 0.006, -0.29, 0.29, 0.65, 1.09, 0.035, 0.016)


def cab_panel():
    """CabPanel: the walls' linings below the windows (the cab's behind the doors, the saloon's) with the window sills
    over them, the posts' trims between the windows, the cant rails' trims over them, the shelf's lip."""
    parts = []
    end = TAIL_Y - 0.145                   # (the rear corner posts)
    spans = {-1: [(B_PILLAR[0], end)], 1: [(B_PILLAR[0], SLIDE[0] - 0.005), (SLIDE[1] + 0.02, end)]}
    for sign, sp in spans.items():
        for y0, y1 in sp:
            wall = s.rbox((0.022, y1 - y0, BELT_Z - FLOOR_Z - 0.01), (sign * (IN_X - 0.011), (y0 + y1) / 2, (FLOOR_Z + BELT_Z) / 2), r=0.006, seg=1)
            if y0 < REAR_Y < y1:             # (the wheel's arch: the lining is not seen through it from outside)
                wall = s.boolean(wall, s.rcyl(ARCH_R + 0.006, 0.2, (sign * (IN_X - 0.011), REAR_Y, WHEEL_R), axis="X", seg=48, r=0.0))
            s.groove(wall, "Z", 0.95, 0.008, 0.003)
            parts.append(wall)
            parts.append(s.rbox((0.05, y1 - y0, 0.022), (sign * (IN_X - 0.025), (y0 + y1) / 2, BELT_Z + 0.002), r=0.008, seg=2))
        y0, y1 = SCREEN_TOP[0] + 0.11, TAIL_Y - 0.06
        parts.append(s.rbox((0.016, y1 - y0, CEIL_Z - WIN_TOP - 0.01), (sign * (ROOF_IN - 0.008), (y0 + y1) / 2, (WIN_TOP + 0.005 + CEIL_Z) / 2),
                            r=0.005, seg=1))
    for sign, sp in POSTS.items():
        for y0, y1 in sp + ([B_PILLAR] if sign < 0 else []):
            parts.append(s.rbox((0.022, y1 - y0 + 0.02, WIN_TOP - BELT_Z), (sign * (IN_X - 0.011), (y0 + y1) / 2, (BELT_Z + WIN_TOP) / 2), r=0.006, seg=1))
    return parts


def cab_dark():
    """The cab's and the saloon's dark bits (in Dark): the defroster's slot, the radio pocket's back, the glovebox's
    seal, the vents' throats, the switches, the cab seats' pedestals, the steering column, the windows' inner seals."""
    d = RADIO_SHIFT
    axis = car.STEER_AXIS
    parts = [s.rbox((1.4, 0.035, 0.012), (0, -1.81, 1.214), r=0.004, seg=1, rot=(math.radians(-16), 0, 0)),
             s.rbox((0.31, 0.012, 0.105), Vector((0, -0.585, 1.046)) + d, r=0.003, seg=1),
             s.rbox((0.412, 0.006, 0.142), (0.55, FACE_Y + 0.001, 1.04), r=0.004, seg=1),
             s.tube([STEER_HUB - axis * 0.025, STEER_HUB - axis * 0.32], 0.035, res=1, smooth=False)]
    parts += s.mirror_x(s.rbox((0.12, 0.012, 0.045), Vector((0.075, -0.538, 1.135)) + d, r=0.003, seg=1))
    car.POD = POD
    parts += car.needle_caps()
    for x in (-0.86, 0.86):
        parts.append(s.rcyl(0.04, 0.012, (x, FACE_Y, 1.10), axis="Y", seg=20, r=0.002, bevel_seg=1))
    for x in (-0.11, -0.07, 0.07, 0.11):
        parts.append(s.rbox((0.03, 0.012, 0.018), Vector((x, -0.533, 0.895)) + d, r=0.003, seg=1))
    for x, y, w in SEATS[:3]:
        parts.append(s.rbox((w - 0.14, 0.32, CUSHION_Z - 0.13 - FLOOR_Z), (x, y - 0.03, (FLOOR_Z + CUSHION_Z - 0.13) / 2), r=0.01, seg=1))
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


def seat(x, y, w, bolsters):
    """A vinyl seat as the pickup's buckets: a crowned, pleated cushion (its top at CUSHION_Z where a sitter's seat point
    is) with a rolled front edge, a thick crowned backrest leaning back, a headrest on two posts (CabChrome); the driver's
    has side bolsters."""
    lean = (-LEAN, 0, 0)
    w -= 0.012  # (a seam between neighbours)
    cushion = car.pillow((w, 0.44, 0.11), 0.016, "top", (-0.11, -0.03, 0.05, 0.13), "Y")
    parts = [s.place(cushion, (x, y + 0.01, CUSHION_Z - 0.055)),
             s.rcyl(0.045, w, (x, y - 0.205, CUSHION_Z - 0.04), axis="X", seg=16, r=0.02, bevel_seg=2)]
    back = car.pillow((w, 0.14, 0.58), 0.02, "front", (-0.17, -0.07, 0.03, 0.13), "Z")
    parts.append(s.place(s.place(back, (0, 0, 0.29)), (x, y + 0.27, BACK_FOOT), lean))
    if bolsters:
        for sx in (-1, 1):
            parts.append(s.rbox((0.08, 0.44, 0.10), (x + sx * (w / 2 - 0.035), y + 0.01, CUSHION_Z - 0.035), r=0.04, seg=3))
            parts.append(s.place(s.place(s.rbox((0.08, 0.16, 0.50), r=0.04, seg=3), (0, 0, 0.27)), (x + sx * (w / 2 - 0.035), y + 0.265, BACK_FOOT), lean))
    head = back_top(x, y) + Vector((0, 0.015, 0.12))
    parts.append(s.place(s.rbox((min(0.26, w - 0.1), 0.085, 0.14), r=0.04, seg=3), head, lean))
    return parts


def seats():
    return [b for k, (x, y, w) in enumerate(SEATS) for b in seat(x, y, w, k == 0)]


def seat_frames():
    """The saloon seats' steel frames: legs to the floor (or to a wheel housing's top under them) on foot plates, rails
    along under each cushion, a bar across."""
    parts = []
    top = CUSHION_Z - 0.115
    for x, y, w in SEATS[3:]:
        for dx in (-1, 1):
            leg_x = x + dx * (w / 2 - 0.11)
            for dy in (-0.16, -0.03):             # (the rear legs forward: the next row's feet go under the seat)
                foot = HOUSING_TOP if housing_under(leg_x, y + dy) else FLOOR_Z
                parts.append(s.rbox((0.03, 0.03, top - foot + 0.01), (leg_x, y + dy, (foot + top) / 2), r=0.004, seg=1))
                parts.append(s.rbox((0.06, 0.06, 0.008), (leg_x, y + dy, foot + 0.004), r=0.003, seg=1))
            parts.append(s.rbox((0.03, 0.34, 0.03), (leg_x, y, top - 0.02), r=0.004, seg=1))
        parts.append(s.rbox((w - 0.2, 0.03, 0.03), (x, y - 0.15, top - 0.02), r=0.004, seg=1))
    return parts


# --------------------------------------------------------------------------- the saloon's fittings

def shelf_frame():
    """The shelf's steel frame (in CabSteel): rails along the board's edges, two brackets on the driver's wall's lining
    under the window's sill, its door-side end clamped to the grab pole."""
    (y0, y1), (x0, x1) = SHELF_Y, SHELF_X
    z = SHELF_Z - 0.022
    parts = [s.rbox((x1 - x0, 0.025, 0.03), ((x0 + x1) / 2, y0 + 0.0125, z - 0.015), r=0.004, seg=1),
             s.rbox((x1 - x0, 0.025, 0.03), ((x0 + x1) / 2, y1 - 0.0125, z - 0.015), r=0.004, seg=1)]
    for y in (y0 + 0.04, y1 - 0.04):
        parts.append(s.rbox((0.012, 0.04, 0.24), (x0 + 0.002, y, z - 0.12), r=0.003, seg=1))
        parts.append(s.tube([Vector((x0 + 0.004, y, z - 0.22)), Vector((x0 + 0.24, y, z - 0.022))], 0.009, res=1, smooth=False))
    parts.append(s.rbox((0.03, y1 - y0, 0.04), (x1 - 0.012, (y0 + y1) / 2, z - 0.012), r=0.006, seg=1))
    parts.append(s.rcyl(0.026, 0.07, (POLE.x, POLE.y, z - 0.01), seg=14, r=0.005, bevel_seg=1))
    return parts


def shelf_board():
    """CabWood: the shelf's plywood board and its lip on the saloon's edge; CabFloor: a rubber mat on it (its top the
    shelf's top, SHELF_Z: the grid lies there)."""
    (y0, y1), (x0, x1) = SHELF_Y, SHELF_X
    wood = [s.rbox((x1 - x0, y1 - y0, 0.018), ((x0 + x1) / 2, (y0 + y1) / 2, SHELF_Z - 0.013), r=0.003, seg=1),
            s.rbox((x1 - x0, 0.018, 0.05), ((x0 + x1) / 2, y1 - 0.009, SHELF_Z + 0.012), r=0.004, seg=1)]
    mat = s.rbox((x1 - x0 - 0.02, y1 - y0 - 0.04, 0.006), ((x0 + x1) / 2, (y0 + y1) / 2 - 0.006, SHELF_Z - 0.003), r=0.002, seg=1)
    return wood, [mat]


def bench():
    """The workbench along the door side's wall over its wheel housing: a steel cabinet (CabPaint) sitting on the
    housing at the front and on the floor behind it, a drawer column at its rear end and two doors, an oak worktop
    (CabWood) with a steel nosing, a vice at its rear end, a small-parts tray at its front; the pulls (CabChrome)."""
    (y0, y1), (x0, x1), top = BENCH_Y, BENCH_X, BENCH_Z
    face = x0 + 0.02                       # the cabinet's face, under the worktop's overhang
    cx = (face + x1) / 2
    split = REAR_Y + 0.475                 # the housing's end
    paint = [s.rbox((x1 - face, split - y0 + 0.01, top - 0.035 - HOUSING_TOP), (cx, (y0 + split) / 2, (HOUSING_TOP + top - 0.035) / 2), r=0.006, seg=1),
             s.rbox((x1 - face, y1 - split, top - 0.035 - FLOOR_Z), (cx, (split + y1) / 2, (FLOOR_Z + top - 0.035) / 2), r=0.006, seg=1)]
    pulls = []
    fx = face - 0.005
    for za, zb in ((0.95, 1.15), (0.76, 0.94), (0.57, 0.75)):
        paint.append(s.rbox((0.012, 0.44, zb - za - 0.008), (fx, y1 - 0.25, (za + zb) / 2), r=0.004, seg=1))
        pulls.append(s.rbox((0.014, 0.14, 0.014), (fx - 0.012, y1 - 0.25, zb - 0.03), r=0.004, seg=1))
    for ya, yb, za in ((y0 + 0.03, split - 0.02, HOUSING_TOP + 0.02), (split + 0.02, y1 - 0.48, FLOOR_Z + 0.02)):
        door = s.rbox((0.012, yb - ya, top - 0.05 - za), (fx, (ya + yb) / 2, (za + top - 0.05) / 2), r=0.004, seg=1)
        paint.append(door)
        pulls.append(s.rbox((0.014, 0.014, 0.12), (fx - 0.012, yb - 0.04, top - 0.12), r=0.004, seg=1))
    vice_y = y1 - 0.20
    paint += [s.rbox((0.16, 0.12, 0.07), (x0 + 0.09, vice_y, top + 0.035), r=0.01, seg=2),
              s.rbox((0.05, 0.12, 0.08), (x0 + 0.01, vice_y, top + 0.09), r=0.008, seg=2)]
    steel = [s.rbox((0.012, 0.12, 0.05), (x0 + 0.042, vice_y, top + 0.11), r=0.003, seg=1),
             s.rbox((0.012, 0.12, 0.05), (x0 - 0.022, vice_y, top + 0.11), r=0.003, seg=1),
             s.tube([Vector((x0 - 0.015, vice_y, top + 0.07)), Vector((x0 - 0.10, vice_y, top + 0.07))], 0.009, res=1, smooth=False),
             s.tube([Vector((x0 - 0.10, vice_y - 0.07, top + 0.07)), Vector((x0 - 0.10, vice_y + 0.07, top + 0.07))], 0.006, res=1, smooth=False),
             s.rbox((0.014, y1 - y0, 0.04), (x0 - 0.002, (y0 + y1) / 2, top - 0.02), r=0.004, seg=1)]
    tray = s.rbox((0.22, 0.30, 0.07), ((x0 + x1) / 2, y0 + 0.20, top + 0.035), r=0.008, seg=2)
    tray = s.boolean(tray, s.rbox((0.19, 0.27, 0.07), ((x0 + x1) / 2, y0 + 0.20, top + 0.075), r=0.0, seg=1))
    trays = [tray, s.rbox((0.006, 0.27, 0.05), ((x0 + x1) / 2, y0 + 0.20, top + 0.03), r=0.002, seg=1)]
    wood = [s.rbox((x1 - x0, y1 - y0, 0.035), ((x0 + x1) / 2, (y0 + y1) / 2, top - 0.0175), r=0.004, seg=1)]
    return wood, paint, steel, pulls, trays


# Linus's underside as he sleeps (his Curl take: he lies on his hip, the tail's side of him off the floor): metres over his
# lowest point on an 8 cm grid round his middle, x across by y back (from Logs/occupants/van.obj, Stealth/Car Occupants)
LINUS_UNDER = (
    (0.25, 0.25, 0.16, 0.13, 0.15, 0.19, 0.25, 0.25, 0.25),
    (0.25, 0.15, 0.14, 0.13, 0.16, 0.16, 0.25, 0.25, 0.25),
    (0.11, 0.09, 0.09, 0.09, 0.09, 0.15, 0.25, 0.25, 0.25),
    (0.09, 0.11, 0.25, 0.09, 0.11, 0.17, 0.17, 0.16, 0.25),
    (0.10, 0.09, 0.06, 0.00, 0.00, 0.13, 0.16, 0.16, 0.25),
    (0.12, 0.12, 0.09, 0.00, 0.00, 0.09, 0.16, 0.16, 0.18),
    (0.14, 0.09, 0.05, 0.06, 0.06, 0.09, 0.16, 0.16, 0.18),
    (0.25, 0.11, 0.01, 0.00, 0.05, 0.11, 0.17, 0.17, 0.22),
    (0.25, 0.25, 0.01, 0.00, 0.07, 0.19, 0.21, 0.21, 0.25),
)
LINUS_Z = 0.59                 # his lowest point: pressed to just over the floor


def linus_under(x, y):
    """LINUS_UNDER between its points (x, y from the cushion's middle)."""
    u, v = min(max(x / 0.08 + 4, 0.0), 7.999), min(max(y / 0.08 + 4, 0.0), 7.999)
    i, j = int(u), int(v)
    u, v = u - i, v - j
    g = LINUS_UNDER
    return (g[j][i] * (1 - u) + g[j][i + 1] * u) * (1 - v) + (g[j + 1][i] * (1 - u) + g[j + 1][i + 1] * u) * v


def cushion():
    """CabCushion: Linus's bed in the back corner on the driver's side — a plump round-cornered bolster and the soft bed
    inside it pressed to his shape (LINUS_UNDER), so he lies in it, not on a point of it (Car.Den over its middle)."""
    (x0, x1), (y0, y1) = CUSHION_X, CUSHION_Y
    cx, cy, w, d = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2
    fat, n, m = 0.10, 48, 14

    def edge(k, shrink):
        a = 2 * math.pi * k / n
        c, q = math.cos(a), math.sin(a)
        e = (abs(c) ** 3.2 + abs(q) ** 3.2) ** (-1 / 3.2)
        return Vector((cx + (w - shrink) * e * c, cy + (d - shrink) * e * q, 0))

    rim = bmesh.new()
    rings = []
    for k in range(n):
        ring = []
        pleat = 0.004 * math.cos(2 * math.pi * k / n * 12)
        for j in range(m):
            b = 2 * math.pi * j / m
            p = edge(k, fat - (fat + pleat) * math.cos(b))
            z = FLOOR_Z + 0.105 + (0.105 + pleat) * math.sin(b)
            z = min(z, max(LINUS_Z + linus_under(p.x - cx, p.y - cy) - 0.004, FLOOR_Z + 0.03))    # (sagging under him)
            ring.append(rim.verts.new((p.x, p.y, z)))
        rings.append(ring)
    for k in range(n):
        for j in range(m):
            rim.faces.new((rings[k][j], rings[(k + 1) % n][j], rings[(k + 1) % n][(j + 1) % m], rings[k][(j + 1) % m]))
    bed = bmesh.new()
    top, steps = [], 9

    def height(x, y):
        near = [linus_under(x - cx + ax, y - cy + ay) for ax in (-0.04, 0, 0.04) for ay in (-0.04, 0, 0.04)]
        soft = (sum(near) / 9 + linus_under(x - cx, y - cy)) / 2
        return LINUS_Z - 0.008 + min(max(soft, 0.0), 0.15) + (0.012 if soft > 0.012 else 0.0)

    for i in range(1, steps + 1):
        f = i / steps
        top.append([])
        for k in range(n):
            p = edge(k, fat)
            x, y = cx + (p.x - cx) * f, cy + (p.y - cy) * f
            top[-1].append(bed.verts.new((x, y, height(x, y))))
    mid = bed.verts.new((cx, cy, height(cx, cy)))
    low = [bed.verts.new((v.co.x, v.co.y, FLOOR_Z + 0.01)) for v in top[-1]]
    for k in range(n):
        q = (k + 1) % n
        bed.faces.new((mid, top[0][k], top[0][q]))
        for i in range(steps - 1):
            bed.faces.new((top[i][k], top[i + 1][k], top[i + 1][q], top[i][q]))
        bed.faces.new((top[-1][k], low[k], low[q], top[-1][q]))
    bed.faces.new(list(reversed(low)))
    for bm in (rim, bed):
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return [rim, bed]


def dome_light():
    """EyeDome: the cab's lens (the car's DomeLight under it) and the saloon's strip lamp."""
    return [s.rbox((0.18, 0.10, 0.02), (0, -0.40, CEIL_Z - 0.006), r=0.01, seg=2),
            s.rbox((0.12, 0.42, 0.018), (0, 1.75, CEIL_Z - 0.006), r=0.008, seg=2)]


def dome_bezel():
    return [s.rbox((0.24, 0.14, 0.014), (0, -0.40, CEIL_Z + 0.002), r=0.012, seg=2),
            s.rbox((0.16, 0.46, 0.014), (0, 1.75, CEIL_Z + 0.002), r=0.01, seg=2)]


# --------------------------------------------------------------------------- build and export

def build():
    s.clear_scene()
    shred, bay = shredder()
    board_wood, board_mat = shelf_board()
    bench_wood, bench_paint, bench_steel, bench_pulls, bench_trays = bench()
    objs = [s.part("Body", nose() + sides() + pillars() + roof()), s.part("Accent", accent()),
            # (the bay's floor narrows with the nose: form() bends Dark, not what stands on it)
            s.part("Dark", dark() + bay[:1]), s.part("DarkBay", bay[1:]), s.part("DarkCab", cab_dark()), s.part("Glass", glass()), s.part("Seat", seats()),
            s.part("EyeHead", head_lights()), s.part("EyeTail", tail_lights()), s.part("EyeDome", dome_light()),
            s.part("DarkDome", dome_bezel()), s.part("CabDash", cab_dash()), s.part("CabCarpet", cab_carpet()),
            s.part("CabFloor", cab_floor() + board_mat), s.part("CabSteel", cab_steel() + exhaust() + steps_steel() + bench_steel),
            s.part("CabChrome", cab_chrome() + bench_pulls), s.part("CabChromeFront", head_chrome()), s.part("CabLiner", cab_liner()),
            s.part("CabPanel", cab_panel() + bench_trays), s.part("CabWood", board_wood + bench_wood),
            s.part("CabPaint", bench_paint), s.part("CabCushion", cushion()), s.part("CabAmber", amber()),
            s.part("CabPlate", plates()), s.part("EyeTell", tell_tale()), s.part("DarkSpare", spare())]
    for name, side, y in (("WheelFL", -1, FRONT_Y), ("WheelFR", 1, FRONT_Y), ("WheelRL", -1, REAR_Y), ("WheelRR", 1, REAR_Y)):
        objs += wheel(name, side, y)
    objs.append(steering())
    objs += front_door(-1) + front_door(1) + slide_door() + rear_door(-1) + rear_door(1) + bonnet() + shred
    objs += door_flares() + driver_parts()
    form_all(objs)
    return objs


# --------------------------------------------------------------------------- the body's form

# what form() bends: the whole outside (and what rides on the doors), and by the walls' lean only what lines them inside
OUTSIDE = ("Body", "AccentDoor", "AccentFlare", "Dark", "Glass", "EyeHead", "EyeTail", "CabChromeFront", "CabAmber", "CabPlate", "Door")
LINING = ("CabPanel", "CabLiner", "CabDash", "DarkCab", "CabChrome", "CabFloor")
STRAIGHT = ("AccentHopper", "DarkSpare", "DarkRim", "DarkDome", "DarkBay", "CabPanelBay", "CabChromeBay")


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
        out.z += k * (0.035 * (1 - min(a, 1.0) ** 2) - 0.065 * max((-0.75 - y) / 0.67, 0.0) ** 2 - 0.03 * max((y - 2.0) / 0.75, 0.0) ** 2)
    # the rear doors bowed back in the middle, the corners round
    out.y += 0.035 * (1 - min(a, 1.0) ** 2.5) * ease(2.60, 2.71, y)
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


PAINT = 2.95, 1.05, 2.4, 8.0     # the paint's sheet, metres (Tools/Art/generate_van_paint.py): half along, half across, a row, its size


def livery(bm):
    """The body's paint laid over it as it stands square: each face on its side's field of the sheet, in metres — the
    driver's side, the door side, from above, the front and the rear beside them."""
    along, across, row, _ = PAINT
    uv = bm.loops.layers.uv.verify()
    bm.normal_update()
    for f in bm.faces:
        n, c = f.normal, f.calc_center_median()
        if n.z > 0.72 and c.z > 0.9:
            place = lambda p: (p.y + along, 2 * row + row / 2 + p.x)
        elif abs(n.y) > abs(n.x):
            place = lambda p: (2 * along + across + p.x, p.z + (row if c.y > 0 else 0.0))
        else:
            place = lambda p: (p.y + along, p.z + (row if c.x > 0 else 0.0))
        for loop in f.loops:
            loop[uv].uv = place(loop.vert.co)


def form_all(objs):
    """The body's paint laid on (livery), then form() over every part it bends: the big faces sliced first, the shading
    made anew."""
    for obj in objs:
        n = obj.name
        if n.startswith(STRAIGHT) or n.endswith(DRIVER):
            continue
        outside = n == "Accent" or (n.startswith(OUTSIDE) and n != "DarkCab") or any(n.endswith(d) for d in DOORS)
        if not outside and not n.startswith(LINING):
            continue
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.translate(bm, vec=obj.location, verts=bm.verts)
        if n == "Body" or n in DOORS:
            livery(bm)
        slice_big(bm, 2, cuts(0.42, 0.82, 0.10) + cuts(1.12, 2.12, 0.10), 0.12)
        if outside:
            slice_big(bm, 1, cuts(-2.70, -0.80, 0.11) + [2.2, 2.4, 2.6, 2.66, 2.70], 0.12)
            front = [f for f in bm.faces if min(w.co.y for w in f.verts) < -0.7 or max(w.co.y for w in f.verts) > 2.5 or max(w.co.z for w in f.verts) > 2.0]
            if front:
                slice_big(bm, 0, cuts(-0.96, 0.96, 0.12), 0.14)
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
