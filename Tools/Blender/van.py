"""The team's minibus (CarSettings.Van, beside the pickup): a plain GAZelle-like van, muted green, in its real size and
proportions — the shredder under its bonnet, a workbench and a shelf inside, no upgrades yet.

What a GAZelle minibus is: a short sloping bonnet ahead of a tall box body on a 2.9 m wheelbase; a steep windscreen,
two hinged cab doors with the front wheel arch cut into their bottom corner, a sliding door on the kerb side behind the
passenger's door, a row of saloon windows, two hinged rear doors, a bonnet hinged at the windscreen's foot. Under the bonnet the shredder (a hopper box with the
pickup's toothed drum) where the engine would be. Inside: the driver's seat, the engine cover, a double passenger seat
in the cab; a shelf across behind the cab; in the saloon two forward-facing rows (doubles along the driver's side, a
single on the door side past the sliding door); behind them a raised cargo deck over the rear wheel arches — the
workbench along the door side's wall, Linus's cushion in the driver's side's back corner, the rest free floor (the bed).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/van.py -- Assets/_Game/Art/Models
      (writes <root>/Car/van.fbx)

Built left-hand drive (unlike the pickup: Car.LeftHandModel): the script lays it out with the driver at -x (as car.py
does) and mirrors the whole van across x at the end (to_left_hand), so the driver ends at Blender +x = Unity -x. The
coordinates below are the script's own, before that mirror: Unity x = this x, Unity z = -y.

Contract (metres, Blender: front -Y = Unity +Z, z up, origin on the ground in the middle of the wheelbase), as the
pickup's (car.py) so the same game code drives it:
  length 5.5 (y -2.75 .. +2.75), width 2.06, roof z 2.2, floor top z 0.65 (the GAZ-322132: 5500 x 2075 x 2200, base 2900)
  wheels r 0.36, width 0.22, centres x = +-0.84, y = -1.65 (front) / +1.25 (rear), z 0.36
  the driver at x -0.45, the sliding door on the passenger's side (+x); a right-hand car is this mirrored back
  (CarLook.Mirror)
  seats (SEATS, the game's order): the driver, the cab's window seat, its middle seat, then the saloon row by row from
  the front, each row from the driver's side; cushion tops z 1.05
  steering wheel hub (-0.45, -1.45, 1.42) facing the driver: the pickup's place from the seat (0.5 ahead, 0.37 up),
  the same rim and column tilt (CarLook.RimRadius, SteeringAxis)
  the cargo deck: top z 0.85, y 1.00..2.705, wall to wall (over the rear wheel housings): the bed's grid lies on it
  along the driver's wall (VanBuilder), the workbench (car_bench.fbx turned along the wall) against the door side
  the shelf: board top z 1.25, y -0.53..-0.25, wall to wall; Linus's cushion centre (-0.58, 2.30), top z 0.93
  the bonnet (DoorBonnet) hinged at (0, -1.965, 1.128) about x; the shredder's mouth (0, -2.40, 0.93), the drum
  AccentHopperGrinder at (0, -2.40, 0.775) spinning about x
Parts: Body (the paint), Accent, Dark, Glass, Seat, EyeHead, EyeTail, EyeDome, DarkDome, CabDash, CabFloor,
CabLiner, the pivots AccentWheelFL/FR/RL/RR and AccentSteering, and the doors (SewerBuilder.BuildVan, CarOpening):
DoorFront0 (the driver's) and DoorFront1 hinged at their front edge, DoorSlide, DoorRearL / DoorRearR hinged
at the body's rear corners, DoorBonnet hinged at its back edge; each door's origin on its hinge, what rides on it (its glass, its handle) a part of its own
named <Role><Door> (GlassDoorSlide, AccentDoorFront0) that the builder hangs under the door.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import car  # noqa: E402  (its helpers: prism, arc, orient, set_pivot, the wheels, the steering wheel)
import meshfix  # noqa: E402
import shapes as s  # noqa: E402

NOSE_Y, TAIL_Y = -2.75, 2.75
HALF_W = 1.03
SKIN = 0.04                 # the body's sheet with its frame
WHEEL_R, WHEEL_W, WHEEL_X = 0.36, 0.22, 0.84
FRONT_Y, REAR_Y = -1.65, 1.25
ARCH_R = 0.44
SILL_Z = 0.40
FLOOR_Z = 0.65
BELT_Z = 1.25
WIN_TOP = 1.92
ROOF_Z = 2.20
SCREEN_BASE = (-1.95, 1.15)
SCREEN_TOP = (-1.42, WIN_TOP)
FRONT_DOOR = (-1.90, -0.79)   # the cab doors' span along the body
B_PILLAR = (-0.78, -0.70)
SLIDE = (-0.69, 0.52)         # the sliding door's opening (+x)
REAR_POST = 0.90              # the rear doors meet the corner posts here
CAB_Y = -0.95                 # the cab's seats
DRIVER_X = -0.45
CUSHION_Z = 1.05
# (x, y, width): the driver, the cab's double seat (window, middle), the saloon's rows (doubles on the driver's side,
# a single on the door side once past the sliding door's opening), the back bench of three
ROWS_Y = (0.02, 0.76)
SEATS = ([(DRIVER_X, CAB_Y, 0.48), (0.78, CAB_Y, 0.39), (0.39, CAB_Y, 0.39)]
         + [(-0.74, ROWS_Y[0], 0.42), (-0.31, ROWS_Y[0], 0.42)]
         + [(-0.74, ROWS_Y[1], 0.42), (-0.31, ROWS_Y[1], 0.42), (0.74, ROWS_Y[1], 0.42)])
DECK_Y, DECK_Z = 1.00, 0.85          # the cargo deck over the rear wheel housings
SHELF_Y, SHELF_Z = (-0.53, -0.25), 1.25
CUSHION = Vector((-0.58, 2.30, DECK_Z))
LID_FRONT = (-2.755, 0.95)           # the bonnet's underside runs from here to the hinge
BONNET_HINGE = (-1.965, 1.128)
MOUTH = Vector((0, -2.40, 0.93))
BAY = ((-2.69, -2.10), 0.56)         # the engine bay under the bonnet: along y, its floor
STEER_HUB = Vector((DRIVER_X, CAB_Y - 0.50, CUSHION_Z + 0.37))
DOORS = ("DoorFront0", "DoorFront1", "DoorSlide", "DoorRearL", "DoorRearR", "DoorBonnet")
PIVOTS = ("AccentWheel", "AccentSteering", "AccentHopperGrinder")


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


# --------------------------------------------------------------------------- the body

def nose_wedge():
    """The bonnet and the front wings in one: a wedge from the bumper up to the windscreen's foot, the front wheel's
    arch cut out of its sides."""
    t0 = arch_angle(FRONT_Y, SCREEN_BASE[0], 0.36 + math.sqrt(ARCH_R ** 2 - (SCREEN_BASE[0] - FRONT_Y) ** 2))
    t1 = arch_angle(FRONT_Y, FRONT_Y - math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)
    profile = [(NOSE_Y, SILL_Z), (NOSE_Y, 0.98), (-2.58, 1.07), (SCREEN_BASE[0], SCREEN_BASE[1])]
    profile += arch(FRONT_Y, t0, t1)
    return car.prism(profile, "X", -HALF_W, HALF_W, r=0.035, seg=2)


def lid_slab():
    """Everything over the bonnet's underside: the plane from LID_FRONT to just under the windscreen's foot."""
    (y0, z0), (y1, z1) = LID_FRONT, (SCREEN_BASE[0], SCREEN_BASE[1] - 0.03)
    th = math.atan2(z1 - z0, y1 - y0)
    n = Vector((0, -math.sin(th), math.cos(th)))
    centre = Vector((0, (y0 + y1) / 2, (z0 + z1) / 2)) + n * 0.3
    return s.rbox((2 * HALF_W + 0.3, 1.6, 0.6), tuple(centre), r=0.0, seg=1, rot=(th, 0, 0))


def nose():
    """The front wings and the grille's panel with the engine bay open under the bonnet (the bonnet is a door of its
    own: bonnet())."""
    shell = s.boolean(nose_wedge(), lid_slab())
    (y0, y1), floor = BAY
    bay = s.rbox((2 * HALF_W - 0.09, y1 - y0, 0.9), (0, (y0 + y1) / 2, floor + 0.45), r=0.0, seg=1)
    return [s.boolean(shell, bay)]


def bonnet():
    """The bonnet: the wedge's top over its underside (the front's lip folded down with it), hinged at its back edge
    by the windscreen's foot; it lifts its front up."""
    lid = s.boolean(nose_wedge(), lid_slab(), op="INTERSECT")
    bmesh.ops.translate(lid, vec=Vector((0, 0, 0.002)), verts=lid.verts)  # (a hairline over the wings)
    door = s.part("DoorBonnet", [lid])
    car.set_pivot(door, (0, *BONNET_HINGE))
    return [door]


def shredder():
    """Under the bonnet where the engine would be: a steel hopper box with the pickup's toothed drum across its throat
    (the drum its own part, AccentHopperGrinder); the bay's dark floor and a battery beside it."""
    (y0, y1), floor = BAY
    box = s.rbox((0.70, 0.48, MOUTH.z - 0.60), (0, MOUTH.y, (MOUTH.z + 0.60) / 2), r=0.012, seg=2)
    box = s.boolean(box, s.rbox((0.64, 0.42, 0.6), (0, MOUTH.y, 0.64 + 0.3), r=0.0, seg=1))
    flange = s.boolean(s.rbox((0.80, 0.58, 0.025), (0, MOUTH.y, MOUTH.z - 0.0125), r=0.01, seg=1),
                       s.rbox((0.64, 0.42, 0.1), (0, MOUTH.y, MOUTH.z), r=0.0, seg=1))   # (the rim the things drop over)
    hopper = s.part("AccentHopper", [box, flange])
    car.GRINDER = Vector((0, MOUTH.y, 0.775))
    bay = [s.rbox((2 * HALF_W - 0.1, y1 - y0 - 0.01, 0.04), (0, (y0 + y1) / 2, floor + 0.02), r=0.005, seg=1),
           s.rbox((0.22, 0.17, 0.18), (0.66, MOUTH.y + 0.05, floor + 0.13), r=0.015, seg=2),
           s.rcyl(0.11, 0.30, (-0.62, MOUTH.y, floor + 0.15), axis="Y", seg=16, r=0.01)]
    return [hopper, car.grinder()], bay


def sides():
    """The sides below the windows: behind the cab doors on the driver's side, behind the sliding door on the other,
    the rear wheel's arch cut out; the B-pillars; the rear corner posts the rear doors close against."""
    parts = []
    t0 = arch_angle(REAR_Y, REAR_Y - math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)
    t1 = arch_angle(REAR_Y, REAR_Y + math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)
    for sign, start in ((-1, B_PILLAR[1] - 0.004), (1, SLIDE[1] + 0.008)):
        profile = [(start, SILL_Z), (REAR_Y - math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)]
        profile += arch(REAR_Y, t0, t1)
        profile += [(TAIL_Y - 0.13, SILL_Z), (TAIL_Y - 0.13, BELT_Z), (start, BELT_Z)]
        parts.append(side_sheet(sign, profile))
    for sign in (-1, 1):
        parts.append(post(sign, B_PILLAR[0], B_PILLAR[1], SILL_Z - 0.01, WIN_TOP + 0.01))
        # the rear corner post: round on the outside, the rear doors close against it
        parts.append(s.rbox((HALF_W + 0.004 - REAR_POST, 0.14, WIN_TOP - SILL_Z + 0.02),
                            (sign * (HALF_W + 0.004 + REAR_POST) / 2, TAIL_Y - 0.07, (SILL_Z + WIN_TOP) / 2), r=0.03, seg=2,
                            vertical_only=True))
    return parts


def pillars():
    """The window band's posts (between the saloon windows) and the A-pillars along the windscreen."""
    parts = []
    posts = {-1: [(0.30, 0.38), (1.40, 1.48)], 1: [(SLIDE[1] + 0.008, 0.60), (1.48, 1.56)]}
    for sign, spans in posts.items():
        for y0, y1 in spans:
            parts.append(post(sign, y0, y1, BELT_Z - 0.01, WIN_TOP + 0.01))
        a_base = Vector((sign * (HALF_W - 0.03), SCREEN_BASE[0] + 0.02, SCREEN_BASE[1] + 0.01))
        a_top = Vector((sign * (HALF_W - 0.045), SCREEN_TOP[0] + 0.03, WIN_TOP + 0.02))
        parts.append(s.tube([a_base, a_top], 0.038, res=1, smooth=False))
    return parts


def roof():
    """One rounded lid from the windscreen's top to the rear, the header over the windscreen; gutters along it."""
    parts = [s.rbox((2 * HALF_W, TAIL_Y - SCREEN_TOP[0] + 0.02, ROOF_Z - WIN_TOP + 0.02),
                    (0, (TAIL_Y + SCREEN_TOP[0]) / 2 - 0.01, (ROOF_Z + WIN_TOP) / 2 - 0.01), r=0.11, seg=3)]
    return parts


# --------------------------------------------------------------------------- the doors

def front_door(sign):
    """A cab door: the lower sheet with the front wheel arch cut into its front corner, the window frame along the
    windscreen's pillar; its glass and its handle ride on it. Origin on its hinge (the front edge)."""
    n = "DoorFront0" if sign < 0 else "DoorFront1"
    y0, y1 = FRONT_DOOR
    t0 = arch_angle(FRONT_Y, FRONT_Y + math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)
    z_front = 0.36 + math.sqrt(ARCH_R ** 2 - (y0 - FRONT_Y) ** 2)
    t1 = arch_angle(FRONT_Y, y0, z_front)
    profile = [(y1, SILL_Z), (FRONT_Y + math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)]
    profile += arch(FRONT_Y, t0, t1)
    profile += [(y0, BELT_Z), (y1, BELT_Z)]
    a0, a1 = side_x(sign)
    lower = car.prism(profile, "X", a0, a1, r=0.006, seg=1)
    x = (a0 + a1) / 2
    frame = [s.rbox((SKIN, y1 - screen_y(WIN_TOP) - 0.02, 0.04), (x, (y1 + screen_y(WIN_TOP) + 0.02) / 2, WIN_TOP - 0.03), r=0.006, seg=1),
             s.rbox((SKIN, 0.05, WIN_TOP - BELT_Z), (x, y1 - 0.025, (BELT_Z + WIN_TOP) / 2), r=0.006, seg=1)]
    lo = Vector((x, screen_y(BELT_Z) + 0.035, BELT_Z))
    hi = Vector((x, screen_y(WIN_TOP - 0.03) + 0.035, WIN_TOP - 0.03))
    frame.append(s.tube([lo, hi], 0.022, res=1, smooth=False))
    door = s.part(n, [lower] + frame)
    glass = s.part("Glass" + n, [car.prism([(screen_y(BELT_Z) + 0.03, BELT_Z - 0.01), (screen_y(WIN_TOP - 0.05) + 0.03, WIN_TOP - 0.05),
                                           (y1 - 0.045, WIN_TOP - 0.05), (y1 - 0.045, BELT_Z - 0.01)], "X",
                                          x - 0.006, x + 0.006, r=0.002, seg=1)])
    handle = s.part("Accent" + n, [s.rbox((0.03, 0.16, 0.035), (sign * (HALF_W + 0.012), y1 - 0.16, 1.13), r=0.012, seg=2)])
    car.set_pivot(door, (sign * HALF_W, y0, 0.9))
    return [door, glass, handle]


def slide_door():
    """The sliding door on the passenger's side: a sheet with its window, a long handle; it rolls back along the body."""
    y0, y1 = SLIDE
    a0, a1 = side_x(1)
    x = (a0 + a1) / 2
    parts = [s.rbox((SKIN, y1 - y0, BELT_Z - SILL_Z), (x, (y0 + y1) / 2, (SILL_Z + BELT_Z) / 2), r=0.006, seg=1),
             s.rbox((SKIN, y1 - y0, 0.04), (x, (y0 + y1) / 2, WIN_TOP - 0.02), r=0.006, seg=1)]
    for y in (y0 + 0.025, y1 - 0.025):
        parts.append(s.rbox((SKIN, 0.05, WIN_TOP - BELT_Z), (x, y, (BELT_Z + WIN_TOP) / 2), r=0.006, seg=1))
    door = s.part("DoorSlide", parts)
    glass = s.part("GlassDoorSlide", [s.rbox((0.012, y1 - y0 - 0.09, WIN_TOP - BELT_Z - 0.01), (x, (y0 + y1) / 2, (BELT_Z + WIN_TOP) / 2 - 0.015),
                                             r=0.002, seg=1)])
    handle = s.part("AccentDoorSlide", [s.rbox((0.03, 0.22, 0.04), (HALF_W + 0.012, y0 + 0.2, 1.05), r=0.014, seg=2)])
    car.set_pivot(door, (HALF_W, (y0 + y1) / 2, 1.1))
    return [door, glass, handle]


def rear_door(sign):
    """A rear door: hinged at the corner post, the two meeting in the middle; a window over a sheet."""
    n = "DoorRearL" if sign < 0 else "DoorRearR"
    y = TAIL_Y - SKIN / 2
    w = REAR_POST - 0.005
    xc = sign * (0.003 + w / 2)
    parts = [s.rbox((w, SKIN, 1.30 - SILL_Z - 0.02), (xc, y, (SILL_Z + 0.02 + 1.30) / 2), r=0.006, seg=1),
             s.rbox((w, SKIN, 0.07), (xc, y, WIN_TOP - 0.035), r=0.006, seg=1)]
    for x in (sign * 0.03, sign * (w - 0.03)):
        parts.append(s.rbox((0.06, SKIN, WIN_TOP - 1.30), (x, y, (1.30 + WIN_TOP) / 2), r=0.006, seg=1))
    door = s.part(n, parts)
    glass = s.part("Glass" + n, [s.rbox((w - 0.11, 0.012, WIN_TOP - 1.30 - 0.02), (xc, y, (1.30 + WIN_TOP) / 2 - 0.015), r=0.002, seg=1)])
    extra = [s.rbox((0.04, 0.03, 0.14), (sign * 0.08, TAIL_Y + 0.012, 1.15), r=0.012, seg=2)] if sign > 0 else []
    out = [door, glass]
    if extra:
        out.append(s.part("Accent" + n, extra))
    car.set_pivot(door, (sign * (REAR_POST - 0.005), TAIL_Y, 1.1))
    return out


# --------------------------------------------------------------------------- outside bits

def accent():
    """Dark grey plastic: the bumpers, the mirrors on their arms, the step under the sliding door."""
    parts = [s.rbox((2.02, 0.18, 0.24), (0, NOSE_Y - 0.06, 0.52), r=0.05, seg=2)] + shelf() + [
             s.rbox((2.0, 0.16, 0.20), (0, TAIL_Y + 0.05, 0.30), r=0.05, seg=2),
             s.rbox((0.9, 0.34, 0.05), (HALF_W - 0.12, sum(SLIDE) / 2, SILL_Z - 0.02), r=0.015, seg=1)]
    for sign in (-1, 1):
        parts.append(s.rbox((0.16, 0.03, 0.03), (sign * (HALF_W + 0.06), SCREEN_BASE[0] + 0.06, 1.32), r=0.01, seg=1))
        parts.append(s.rbox((0.05, 0.12, 0.24), (sign * (HALF_W + 0.15), SCREEN_BASE[0] + 0.07, 1.38), r=0.02, seg=2))
    return parts


def dark():
    """Black: the grille, the underbody between the wheels, the wiper arms, the mirror glass backs."""
    parts = [s.rbox((1.0, 0.03, 0.24), (0, NOSE_Y - 0.005, 0.80), r=0.01, seg=1),
             s.rbox((1.40, TAIL_Y - SCREEN_BASE[0] - 0.1, 0.24), (0, (TAIL_Y + SCREEN_BASE[0]) / 2, SILL_Z + 0.105),
                    r=0.02, seg=1)]
    for x in (-0.35, 0.35):
        base = Vector((x - 0.25, -1.99, 1.155))
        tip = Vector((x + 0.2, screen_y(1.55) - 0.025, 1.55))
        parts.append(s.tube([base, tip], 0.008, res=1, smooth=False))
    return parts + wheel_housings()


def wheel_housings():
    """Over each wheel inside: a black arch liner — a lid over the tyre and a wall towards the cab (the wheels rise
    above the floor)."""
    parts = []
    for sign in (-1, 1):
        for y in (FRONT_Y, REAR_Y):
            parts.append(s.rbox((0.30, 0.95, 0.06), (sign * 0.814, y, 0.79), r=0.02, seg=1))
            parts.append(s.rbox((0.04, 0.95, 0.24), (sign * 0.684, y, 0.70), r=0.01, seg=1))
    for y in (FRONT_Y, REAR_Y):   # the axles the wheels turn on
        parts.append(s.rcyl(0.04, 2 * WHEEL_X - 0.02, (0, y, WHEEL_R), axis="X", seg=10, r=0.005))
    return parts


def glass():
    """The windscreen, the saloon windows (the band's panes between the posts)."""
    rise = Vector((0, SCREEN_TOP[0] - SCREEN_BASE[0], SCREEN_TOP[1] - SCREEN_BASE[1]))
    tilt = -math.asin(rise.y / rise.length)
    mid = (Vector((0, *SCREEN_BASE)) + Vector((0, *SCREEN_TOP))) / 2
    parts = [s.rbox((2 * HALF_W - 0.1, 0.012, rise.length + 0.02), (0, mid.y + 0.012, mid.z), r=0.004, seg=1, rot=(tilt, 0, 0))]
    panes = {-1: [(B_PILLAR[1], 0.30), (0.38, 1.40), (1.48, TAIL_Y - 0.14)], 1: [(0.60, 1.48), (1.56, TAIL_Y - 0.14)]}
    for sign, spans in panes.items():
        a0, a1 = side_x(sign)
        for y0, y1 in spans:
            parts.append(s.rbox((0.012, y1 - y0 + 0.01, WIN_TOP - BELT_Z + 0.01), ((a0 + a1) / 2, (y0 + y1) / 2, (BELT_Z + WIN_TOP) / 2),
                                r=0.002, seg=1))
    return parts


def head_lights():
    return s.mirror_x(s.rbox((0.30, 0.04, 0.16), (0.66, NOSE_Y - 0.002, 0.82), r=0.02, seg=2))


def tail_lights():
    return s.mirror_x(s.rbox((0.07, 0.03, 0.36), (HALF_W - 0.05, TAIL_Y + 0.006, 0.80), r=0.012, seg=1))


def wheel(name, x_sign, y):
    tyre, rim = car.wheel_parts(scale=WHEEL_R / car.WHEEL_R, width=WHEEL_W / car.WHEEL_W)
    centre = Vector((x_sign * WHEEL_X, y, WHEEL_R))
    for bm in [tyre, *rim]:
        car.orient(bm, (x_sign, 0, 0), centre)
    return car.set_pivot(s.part(name, [tyre, *rim]), centre)


def steering():
    """The pickup's wheel (the same rim, CarLook.RimRadius) at the van's hub."""
    car.STEER_HUB = STEER_HUB
    return car.steering()


# --------------------------------------------------------------------------- inside

def seat(x, y, w):
    """A plain seat: a cushion (its top at CUSHION_Z, where a sitter's seat point is), a backrest leaning back, a
    headrest; a double seat is two of them side by side, each its own cushion."""
    lean = (math.radians(-10), 0, 0)
    w -= 0.012  # (a seam between neighbours)
    return [s.rbox((w, 0.46, 0.13), (x, y, CUSHION_Z - 0.065), r=0.04, seg=3),
            s.place(s.rbox((w, 0.12, 0.60), r=0.045, seg=3), (x, y + 0.26, CUSHION_Z + 0.30), lean),
            s.rbox((min(0.28, w - 0.1), 0.09, 0.15), (x, y + 0.35, CUSHION_Z + 0.68), r=0.04, seg=3)]


def seats():
    return [b for x, y, w in SEATS for b in seat(x, y, w)]


def seat_frames():
    """The seats' frames (Dark): two legs on the floor under each cushion's front and back, a rail between them —
    open underneath, where bags go (the Bed's grid runs under the back rows)."""
    parts = []
    top = CUSHION_Z - 0.13
    for x, y, w in SEATS:
        for dx in (-1, 1):
            leg_x = x + dx * (w / 2 - 0.06)
            for dy in (-0.15, 0.15):
                parts.append(s.rbox((0.03, 0.03, top - FLOOR_Z + 0.01), (leg_x, y + dy, (FLOOR_Z + top) / 2), r=0.004, seg=1))
            parts.append(s.rbox((0.03, 0.34, 0.03), (leg_x, y, top - 0.02), r=0.004, seg=1))
    return parts


def shelf():
    """The shelf across behind the cab (CarShelf: the things lie on its board): a board wall to wall with a lip on the
    saloon's edge, on two posts from the floor by the walls."""
    (y0, y1), z = SHELF_Y, SHELF_Z
    w = 2 * HALF_W - 2 * SKIN - 0.01
    parts = [s.rbox((w, y1 - y0, 0.025), (0, (y0 + y1) / 2, z - 0.0125), r=0.004, seg=1),
             s.rbox((w, 0.018, 0.045), (0, y1 - 0.009, z + 0.01), r=0.004, seg=1)]
    for sign in (-1, 1):
        parts.append(s.rbox((0.035, 0.035, z - 0.025 - FLOOR_Z + 0.005), (sign * (w / 2 - 0.03), (y0 + y1) / 2, (FLOOR_Z + z - 0.025) / 2),
                            r=0.004, seg=1))
    return parts


def deck():
    """The cargo deck: a raised floor from behind the second row to the rear doors, over the rear wheel housings."""
    w = 2 * HALF_W - 2 * SKIN - 0.006
    y1 = TAIL_Y - SKIN - 0.004
    return [s.rbox((w, y1 - DECK_Y, DECK_Z - FLOOR_Z + 0.004), (0, (DECK_Y + y1) / 2, (FLOOR_Z + DECK_Z) / 2 - 0.002), r=0.008, seg=1)]


def cushion():
    """Linus's cushion in the deck's back corner on the driver's side: a soft, plump pad."""
    return [s.rbox((0.62, 0.64, 0.08), (CUSHION.x, CUSHION.y, CUSHION.z + 0.04), r=0.035, seg=3),
            s.rbox((0.56, 0.58, 0.012), (CUSHION.x, CUSHION.y, CUSHION.z + 0.081), r=0.006, seg=1)]


def dash():
    """The dashboard across the cab under the windscreen, the instrument hood over the column, the engine cover
    between the front seats (a GAZelle's engine sits half in the cab)."""
    profile = [(SCREEN_BASE[0] - 0.01, FLOOR_Z), (SCREEN_BASE[0] - 0.01, SCREEN_BASE[1] + 0.02), (-1.82, 1.31), (-1.68, 1.30),
               (-1.62, 1.25), (-1.62, 1.02), (-1.74, FLOOR_Z)]
    parts = [car.prism(profile, "X", -HALF_W + SKIN - 0.004, HALF_W - SKIN + 0.004, r=0.03, seg=2),
             s.rbox((0.44, 0.16, 0.12), (DRIVER_X, -1.72, 1.33), r=0.04, seg=2),
             s.rbox((0.34, 0.62, 0.32), (-0.02, -1.40, FLOOR_Z + 0.15), r=0.08, seg=3)]
    return parts


def cab_dark():
    """The steering column, the instruments' faces, the gear lever and its knob."""
    axis = car.STEER_AXIS
    parts = [s.tube([STEER_HUB - axis * 0.025, STEER_HUB - axis * 0.30], 0.035, res=1, smooth=False)]
    for dx in (-0.09, 0.09):
        parts.append(s.rcyl(0.055, 0.01, (DRIVER_X + dx, -1.637, 1.335), axis="Y", seg=20, r=0.002, bevel_seg=1))
    lever0 = Vector((-0.02, -1.30, FLOOR_Z + 0.30))
    parts += [s.tube([lever0, lever0 + Vector((0, 0.06, 0.28))], 0.011, res=1, smooth=False),
              s.ball(0.03, lever0 + Vector((0, 0.065, 0.30)), seg=12)]
    return parts


def cab_floor():
    """The rubber floor from the dash to the rear doors, cut round the wheels' housings."""
    floor = s.rbox((2 * HALF_W - 2 * SKIN + 0.008, TAIL_Y - SCREEN_BASE[0] - 0.02, 0.05),
                   (0, (TAIL_Y + SCREEN_BASE[0]) / 2, FLOOR_Z - 0.025), r=0.005, seg=1)
    for sign in (-1, 1):
        for y in (FRONT_Y, REAR_Y):
            floor = s.boolean(floor, s.rbox((0.32, 0.94, 0.2), (sign * 0.84, y, FLOOR_Z), r=0.0, seg=1))
    return [floor] + deck()


def cab_liner():
    """The headliner under the roof."""
    return [s.rbox((2 * HALF_W - 2 * SKIN + 0.008, TAIL_Y - SCREEN_TOP[0] - 0.03, 0.03),
                   (0, (TAIL_Y + SCREEN_TOP[0]) / 2, WIN_TOP - 0.01), r=0.01, seg=1)]


def dome_light():
    return [s.rbox((0.18, 0.10, 0.02), (0, -0.40, WIN_TOP - 0.035), r=0.01, seg=2)]


def dome_bezel():
    return [s.rbox((0.24, 0.14, 0.014), (0, -0.40, WIN_TOP - 0.026), r=0.012, seg=2)]


# --------------------------------------------------------------------------- build and export

def build():
    s.clear_scene()
    shred, bay = shredder()
    objs = [s.part("Body", nose() + sides() + pillars() + roof()), s.part("Accent", accent()),
            s.part("Dark", dark() + seat_frames() + cab_dark() + bay), s.part("Glass", glass()), s.part("Seat", seats() + cushion()),
            s.part("EyeHead", head_lights()), s.part("EyeTail", tail_lights()), s.part("EyeDome", dome_light()),
            s.part("DarkDome", dome_bezel()), s.part("CabDash", dash()), s.part("CabFloor", cab_floor()),
            s.part("CabLiner", cab_liner())]
    objs += [wheel("AccentWheelFL", -1, FRONT_Y), wheel("AccentWheelFR", 1, FRONT_Y),
             wheel("AccentWheelRL", -1, REAR_Y), wheel("AccentWheelRR", 1, REAR_Y), steering()]
    objs += front_door(-1) + front_door(1) + slide_door() + rear_door(-1) + rear_door(1) + bonnet() + shred
    return objs


def to_left_hand(objs):
    """The whole van mirrored across x (the driver to +x, Unity's left): each object's place and mesh reflected, the
    faces turned back outwards; the pivots stay on their axes."""
    bpy.context.view_layer.update()  # (the pivots just set: matrix_world follows location only after an update)
    flip = Matrix.Scale(-1, 4, (1, 0, 0))
    done = set()
    for obj in objs:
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
                        pinned=lambda n: n.startswith(PIVOTS) or any(n.endswith(d) for d in DOORS))
    s.export_fbx(os.path.join(root, "Car", "van.fbx"), objs)
