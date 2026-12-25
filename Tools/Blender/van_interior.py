"""What stands in the minibus (van.py) behind and over its front seats: a car a team has made its home (Docs/CarRefactoring.md).

  the couch            found somewhere and bolted along the driver's wall: four places looking across at the wide screen, faded
                       corduroy, one back cushion of another couch, a split arm taped over, a throw, a lap belt a place; its rear end
                       is sawn out round the wheel's housing and boarded with plywood; a luggage net over it
  the AI's terminal    a pre-war console on a frame of rusty sheet by the sliding door: a tube screen, keys, a microphone, a printer,
                       a loudspeaker, scrap computers under it, its eye by the ceiling (turned by the game: AiEye); over it the wide
                       screen the couch looks at
  the workbench        a worktop at standing height with a vice, drawers and doors under it, a perforated board with each tool on its hook
  the cabinet          floor to ceiling in the rear corner: Linus's bed at the bottom, pressed to him, over it an angle-steel rack of four
                       bays for the team's crates (van_upgrades.py crate(): one there from the start, the trunk's levels fill the rest)
  the loot's place     behind the couch, inside the rear doors: a floor of chequer plate with a yellow lip, two shelves over it
  the control header   over the windscreen, for those behind: a big fuel dial (its needles turned by the game), switches, blank covers
                       where the radio's loudspeakers and the teleport's button go (van_upgrades.py)
  the front row's screen on the dash, three strip lamps, the grab rails

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/van_interior.py -- Assets/_Game/Art/Models
      (writes <root>/Car/van_interior.fbx)
Look: Tools/Blender/car_check.py <out> <root>/Car/van.fbx --extra <root>/Car/van_interior.fbx,… [--open --hits]

The van's frame (van.py): laid out with the driver at -x and mirrored at the end like the van (van.to_left_hand), so it drops in
under the van's model at its origin. A part is all there is of one material (SewerBuilder.PaintCar: Cab<X> wears Car<X>, Eye… glow).
The places the game needs (seats, screens, floor, bed, lights) are VanBuilder's constants, named here where they come from.
"""
import math
import os
import random
import sys
from collections import defaultdict

import bmesh
import bpy
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import meshfix  # noqa: E402
import shapes as s  # noqa: E402
import van  # noqa: E402

FLOOR, CEIL, TAIL = van.FLOOR_Z, van.CEIL_Z, 3.585
WALL = 1.105                          # the walls' lining at the floor (over the windows' sills it leans in: van.form)

COUCH_Y = (-0.42, 1.90)               # the couch's length; its four places (VanBuilder.SeatPlan) 0.53 m each between the arms
COUCH_FRONT, COUCH_ARM = -0.395, 0.10
COUCH_SEAT = FLOOR + 0.43             # the cushions' tops (the front seats' height too: van.CUSHION_Z)
NET_Y, NET_Z = (-0.30, 1.80), FLOOR + 1.60
TERMINAL_Y, TERMINAL_DEEP, TERMINAL_TOP = (0.42, 1.20), 0.45, FLOOR + 0.92
WIDE_Y, WIDE_Z = (0.41, 1.49), (FLOOR + 1.255, FLOOR + 1.890)   # the wide screen's slab over it
BENCH_Y, BENCH_DEEP, BENCH_TOP, BOARD_Y = (1.26, 2.58), 0.50, FLOOR + 0.90, 1.53
RACK_Y, RACK_DEEP, RACK_Z = 2.66, 0.45, FLOOR + 0.65            # the cabinet's front end; the crates' lower row stands at RACK_Z
BAY_W, BAY_H = 0.415, 0.385                                     # a crate's bay, along the car and up
LOOT_X, LOOT_Y = (-1.09, -0.42), (1.98, 3.54)
SHELF_Y, SHELF_DEEP, SHELVES = (2.02, 3.50), 0.45, (FLOOR + 0.72, FLOOR + 1.14)
LINUS = Vector((0.800, 3.08, FLOOR + 0.115))                    # the middle of him asleep and his lowest point (Car.Den)
LINUS_TURN = -100.0                   # how far he is turned from facing the rear doors, degrees about Unity's up
STRIPS_Y = (0.05, 1.45, 2.85)         # the ceiling's lamps
DASH_SCREEN, DASH_SIZE, DASH_LEAN = Vector((0.05, -1.612, 1.378)), (0.54, 0.317), math.radians(-7)
EYE_AT = Vector((0.86, 0.30, CEIL - 0.085))                     # the AI's eye turns about this point

# --------------------------------------------------------------------------- the parts, gathered by material

PARTS = defaultdict(list)


def add(m, *bms):
    PARTS[m] += bms


def box(m, x0, x1, y0, y1, z0, z1, r=0.006, seg=2, rot=(0, 0, 0)):
    x0, x1 = sorted((x0, x1))
    add(m, s.rbox((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2),
                  r=min(r, (x1 - x0) / 3, (y1 - y0) / 3, (z1 - z0) / 3), seg=seg, rot=rot))


def rod(m, points, r, res=2, smooth=False):
    add(m, s.tube([Vector(p) for p in points], r, res=res, smooth=smooth, segments_per=5))


def hexes(m, points, axis, r=0.008, h=0.005):
    add(m, *[s.rcyl(r, h, p, axis=axis, seg=6, r=0.001, bevel_seg=1) for p in points])


def strip(m, points, wide, thick, axis):
    """A band laid through the points (a belt's webbing, a paper slip), `wide` along `axis`."""
    across = Vector(axis)
    for a, b in zip(points, points[1:]):
        a, b = Vector(a), Vector(b)
        d = b - a
        up = across.cross(d.normalized())
        bm = s.rbox((d.length + 0.004, wide, thick), r=min(0.001, thick / 3), seg=1)
        bm.transform(Matrix.Translation((a + b) / 2) @ Matrix((d.normalized(), across, d.normalized().cross(across))).transposed().to_4x4())
        add(m, bm)


def collect(suffix=""):
    """The gathered parts as objects, each named by its material and `suffix`; none is gathered any more."""
    objs = [s.part(name + suffix, bms) for name, bms in PARTS.items()]
    PARTS.clear()
    return objs


def housing(x, y):
    """Whether the point stands on a rear wheel's housing."""
    return abs(x) > van.HOUSING_X - 0.01 and abs(y - van.REAR_Y) < 0.475


def soft(m, size, loc, r, crown=0.0, dents=(), seed=0, rot=(0, 0, 0), cuts=14, piping=None):
    """A cushion: a rounded box that swells (`crown`) and is sat down where `dents` say (x, y, radius, depth), its cloth uneven;
    a cord sewn round its top edge (`piping`: the cord's material)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=list(bm.edges), cuts=cuts, use_grid_fill=True)
    h = Vector(size) / 2
    r = min(r, *h)

    def cloth(p, n):
        """A point of the plain rounded box as the cushion has it."""
        k = max(0.0, 1 - (p.x / h.x) ** 2) * max(0.0, 1 - (p.y / h.y) ** 2)
        p = p + n * (0.007 * noise.noise(p * 7 + Vector((seed, 0, 0))) + 0.003 * noise.noise(p * 23 + Vector((0, seed, 0))))
        if p.z > 0:
            p.z += crown * k ** 0.6
            for x, y, rad, depth in dents:
                p.z -= depth * math.exp(-((p.x - x) ** 2 + (p.y - y) ** 2) / rad ** 2)
        return p

    for v in bm.verts:
        # the cube's grid drawn to the edges, where the cushion turns: its middle needs few
        u = Vector([math.copysign(1 - (1 - min(abs(2 * v.co[k]), 1.0)) ** 1.35, v.co[k]) for k in range(3)])
        p = Vector([u[k] * h[k] for k in range(3)])
        q = Vector([max(-(h[k] - r), min(h[k] - r, p[k])) for k in range(3)])
        d = p - q
        n = d.normalized() if d.length > 1e-6 else Vector((0, 0, 1))
        v.co = cloth(q + n * r, n)
    if piping:
        corners = []
        for cx, cy, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
            for k in range(4):
                a = math.radians(a0 + 30 * k)
                corners.append((Vector((cx * (h.x - r), cy * (h.y - r), h.z - r)), Vector((math.cos(a), math.sin(a), 0))))
        path = []
        for (q0, n0), (q1, n1) in zip(corners, corners[1:] + corners[:1]):      # round the box at 45° up its edge, on the cloth
            steps = max(1, round((q1 - q0).length / 0.06))
            for k in range(steps):
                n = (n0.lerp(n1, k / steps).normalized() + Vector((0, 0, 1))).normalized()
                path.append(cloth(q0.lerp(q1, k / steps) + n * r, n) + n * 0.0015)
        add(piping, s.place(s.tube(path + path[:1], 0.0055, res=1, smooth=False), loc, rot))
    s.place(bm, rot=rot)
    add(m, s.place(bm, loc))


# --------------------------------------------------------------------------- the couch and the net over it

def couch():
    (y0, y1), front, arm, seat = COUCH_Y, COUCH_FRONT, COUCH_ARM, COUCH_SEAT
    back = -WALL + 0.005
    mid, long = (y0 + y1) / 2, y1 - y0
    inner = long - 2 * arm
    # the frame: a plinth on short legs and the back's box, both sawn out round the wheel's housing, the cut boarded with plywood
    saw, hx, hz = van.REAR_Y - 0.495, -van.HOUSING_X + 0.02, van.HOUSING_TOP + 0.015
    soft("CabCouch", (front - back - 0.03, saw - y0 - 0.01, 0.17), ((back + front) / 2 - 0.01, (y0 + saw) / 2, FLOOR + 0.185), 0.035, seed=1, cuts=10)
    soft("CabCouch", (front - hx - 0.02, y1 - saw + 0.05, 0.17), ((hx + front) / 2 - 0.015, (saw + y1) / 2 - 0.03, FLOOR + 0.185), 0.035, seed=3, cuts=10)
    soft("CabCouch", (0.10, long - 0.03, FLOOR + 0.81 - hz), (back + 0.052, mid, (FLOOR + 0.81 + hz) / 2), 0.045, seed=2, cuts=12)
    soft("CabCouch", (0.10, saw - y0 - 0.015, 0.40), (back + 0.052, (y0 + saw) / 2, FLOOR + 0.39), 0.045, seed=4, cuts=10)
    box("CabPly", back, hx, saw - 0.016, saw, FLOOR + 0.10, hz + 0.02, r=0.002, seg=1)
    box("CabPly", back, hx + 0.012, saw - 0.016, y1 - 0.004, hz, hz + 0.014, r=0.002, seg=1)
    for y in (y0 + 0.10, mid, y1 - 0.10):
        add("CabWood", s.rcyl(0.026, 0.104, (front - 0.07, y, FLOOR + 0.050), seg=16, r=0.004, bevel_seg=1, radius2=0.020))
    # held to the floor by steel angles
    for y in (y0 + 0.17, y1 - 0.17):
        box("CabSteel", front - 0.11, front - 0.02, y - 0.02, y + 0.02, FLOOR - 0.001, FLOOR + 0.006, r=0.001, seg=1)
        box("CabSteel", front - 0.030, front - 0.024, y - 0.02, y + 0.02, FLOOR, FLOOR + 0.16, r=0.001, seg=1)
        hexes("CabChrome", [(front - 0.08, y, FLOOR + 0.010)], "Z", 0.010, 0.010)
        hexes("CabChrome", [(front - 0.022, y, FLOOR + 0.13)], "X", 0.008, 0.008)
    # two long seat cushions, two sat down on each
    w = inner / 2
    for k in range(2):
        c = y0 + arm + w * (k + 0.5)
        soft("CabCouch", (0.56, w - 0.008, 0.17), (front - 0.285, c, seat - 0.080), 0.055, crown=0.030, seed=5 + k, cuts=18, piping="CabCouchTrim",
             dents=[(0.02, dy * w / 4, 0.16, (0.046, 0.034, 0.040, 0.056)[2 * k + i]) for i, dy in enumerate((-1, 1))]
             + [(0.25, dy * w / 4, 0.10, (0.012, 0.004, 0.006, 0.018)[2 * k + i]) for i, dy in enumerate((-1, 1))])
    sat = [BVHTree.FromBMesh(bm) for bm in PARTS["CabCouch"][-2:]]

    def cloth(x, y):
        """How high the seat cushions' cloth is at (x, y)."""
        return max(hit[0].z for hit in (tree.ray_cast(Vector((x, y, seat + 0.3)), Vector((0, 0, -1))) for tree in sat) if hit[0])

    # four back cushions, the third not this couch's own
    for k in range(4):
        c = y0 + arm + inner * (k + 0.5) / 4
        lean = math.radians(-8 + (3, -2, 5, 0)[k])
        soft("CabPatch" if k == 2 else "CabCouch", (0.115, inner / 4 - 0.018, 0.37), (back + 0.150 + (0.004, 0, 0.012, 0)[k], c, seat + (0.207, 0.215, 0.196, 0.211)[k]), 0.052,
             crown=(-0.010, 0, -0.014, -0.006)[k], seed=11 + k, cuts=11, rot=(math.radians((3.0, -1.5, -4.5, 2.5)[k]), lean, 0))
    # the arms
    for k, y in enumerate((y0 + arm / 2, y1 - arm / 2)):
        soft("CabCouch", (front - back - 0.05, arm, 0.48 if k == 0 else FLOOR + 0.585 - hz),
             ((back + front) / 2 - 0.015, y, FLOOR + 0.345 if k == 0 else (FLOOR + 0.585 + hz) / 2), 0.045, seed=21 + k, cuts=10)
    soft("CabCouch", (front - hx - 0.045, arm, 0.36), ((hx + front) / 2 - 0.010, y1 - arm / 2, FLOOR + 0.285), 0.045, seed=23, cuts=8)
    # the rear one split along its top: foam, tape over it, its ends down the arm's sides
    ax, ay, az = front - 0.21, y1 - arm / 2, FLOOR + 0.585
    soft("CabFoam", (0.20, 0.040, 0.020), (ax, ay, az - 0.004), 0.009, seed=30, cuts=6)
    for dx, a in ((-0.075, 8), (0.0, -6), (0.07, 11)):
        turn = math.radians(a)
        add("CabTape", s.rbox((0.046, 0.086, 0.003), (ax + dx, ay, az + 0.009), r=0.001, seg=1, rot=(0, 0, turn)))
        for sgn in (-1, 1):
            x = ax + dx - sgn * 0.043 * math.sin(turn)
            add("CabTape", s.rbox((0.046, 0.003, 0.052), (x, ay + sgn * 0.0505, az - 0.040), r=0.001, seg=1),
                s.rbox((0.046, 0.026, 0.003), (x, ay + sgn * 0.044, az - 0.004), r=0.001, seg=1, rot=(-sgn * math.radians(55), 0, 0)))
    for y, z, a in ((mid - 0.62, FLOOR + 0.21, 4), (mid - 0.55, FLOOR + 0.18, -7)):    # and on the plinth's front
        add("CabTape", s.rbox((0.004, 0.17, 0.046), (front - 0.024, y, z), r=0.001, seg=1, rot=(math.radians(a), 0, 0)))
    # the lap belts, screwed to the frame behind the cushions
    for k in range(4):
        c = y0 + arm + inner * (k + 0.5) / 4
        for sgn in (-1, 1):
            yb, x0 = c + sgn * 0.20, back + 0.225
            long_one = (k + (sgn > 0)) % 3 == 0                # (thrown over the front edge by who sat there last)
            reach = front - x0 - 0.035 if long_one else 0.18 + 0.02 * k
            pts = [(x0 - 0.03 + (reach + 0.03) * q, yb - sgn * 0.045 * q * q) for q in [j / 8 for j in range(9)]]
            pts = [(x, y, max(cloth(x, y + w) for w in (-0.016, 0, 0.016)) + 0.0025) for x, y in pts]
            strip("Accent", pts, 0.040, 0.003, (0, 1, 0))
            (xa, _, za), (x, y, z) = pts[-2:]
            tip = -math.atan2(z - za, x - xa)
            along, up = Vector((math.cos(tip), 0, -math.sin(tip))), Vector((math.sin(tip), 0, math.cos(tip)))
            end = Vector((x, y, z))
            add("CabChrome", s.rbox((0.055, 0.048, 0.013), tuple(end + along * 0.018 + up * 0.006), r=0.003, seg=1, rot=(0, tip, 0)))
            if sgn > 0:
                add("CabRed", s.rbox((0.018, 0.024, 0.006), tuple(end + along * 0.030 + up * 0.0125), r=0.002, seg=1, rot=(0, tip, 0)))
    throw(back, seat, y0 + arm + inner * 0.30, 0.24)


def throw(back, seat, c, half):
    """The knitted throw over the couch's back between its first two places: bands of two yarns, hanging in folds."""
    prof = [(back + 0.235, seat + 0.06), (back + 0.222, seat + 0.20), (back + 0.215, seat + 0.34), (back + 0.19, seat + 0.408), (back + 0.135, seat + 0.418),
            (back + 0.092, seat + 0.404), (back + 0.066, seat + 0.384)]
    fine = [(xa + (xb - xa) * t / 4, za + (zb - za) * t / 4) for (xa, za), (xb, zb) in zip(prof, prof[1:]) for t in range(4)] + [prof[-1]]
    for band in range(8):
        bm = bmesh.new()
        rows = []
        ya, yb = c - half + band * half / 4, c - half + (band + 1) * half / 4 + 0.001
        for i, (x, z) in enumerate(fine):
            row = []
            for j in range(5):
                y = ya + (yb - ya) * j / 4
                wave = 0.007 * math.sin(26 * y + 0.4 * i) + 0.004 * noise.noise(Vector((x * 9, y * 9, z * 9)))
                row.append(bm.verts.new((x + wave + 0.006, y + 0.02 * math.sin(i * 0.31), z + (0.012 * math.sin(17 * y) if i == 0 else 0) + 0.006)))
            rows.append(row)
        for a, b in zip(rows, rows[1:]):
            for j in range(4):
                bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=0.007)
        add("CabKnit" if band % 2 else "CabKnitPale", bm)
    for k in range(24):                                        # its fringe
        y = c - half + 0.01 + (2 * half - 0.02) * k / 23
        x, z = prof[0]
        rod("CabKnitPale" if k // 3 % 2 else "CabKnit", [(x + 0.006 + 0.007 * math.sin(26 * y), y, z + 0.014 + 0.012 * math.sin(17 * y)), (x + 0.012, y + 0.004 * (-1) ** k, z - 0.028)], 0.0028, res=1)


def luggage_net():
    """The net along the ceiling's edge over the couch, over the heads of who sits: bedrolls strapped up."""
    (y0, y1), z, inner, outer = NET_Y, NET_Z, -0.74, -1.065
    lift = 0.03
    rod("CabSteel", [(inner, y0, z + lift), (inner, y1, z + lift)], 0.010)
    rod("CabSteel", [(outer, y0, z), (outer, y1, z)], 0.010)
    rod("CabSteel", [(inner, y0, z + 0.11), (inner, y1, z + 0.11)], 0.008)
    n = 5
    for k in range(n):
        y = y0 + (y1 - y0) * k / (n - 1)
        rod("CabSteel", [(outer - 0.03, y, z - 0.002), (inner, y, z + lift), (inner, y, z + 0.11)], 0.008)
        rod("CabSteel", [(inner, y, z + 0.10), (inner - 0.10, y, CEIL + 0.005)], 0.006, res=1)       # hung from the ceiling
        box("CabGalv", inner - 0.13, inner - 0.07, y - 0.022, y + 0.022, CEIL - 0.005, CEIL + 0.004, r=0.001, seg=1)
        hexes("CabSteel", [(inner - 0.118, y + 0.010, CEIL - 0.006), (inner - 0.082, y - 0.010, CEIL - 0.006)], "Z", 0.006, 0.004)
    for k in range(int((y1 - y0) / 0.05)):
        rod("CabCanvas", [(inner, y0 + 0.05 * k, z + lift), (outer, y0 + 0.05 * k, z)], 0.0025, res=1)
    for k in range(1, 6):
        x = inner + (outer - inner) * k / 6
        rod("CabCanvas", [(x, y0, z + lift - 0.005 * k), (x, y1, z + lift - 0.005 * k)], 0.0025, res=1)
    rnd = random.Random(7)
    y, k = y0 + 0.08, 0
    while y + 0.50 < y1:
        m, rad = ("CabCanvas", "CabBlue", "CabBlanket")[k % 3], 0.085 + 0.015 * rnd.random()
        w = 0.40 + 0.12 * rnd.random()
        at = Vector((-0.905, y, z + rad + 0.022))
        # a rolled mat: its turns seen at the ends
        prof = [(0.0, 0.0)] + [(rad * q / 6, 0.012 * (q % 2)) for q in range(1, 6)] + [(rad, 0.02), (rad * 1.02, w * 0.25), (rad * 0.97, w * 0.27), (rad * 1.03, w * 0.5), (rad * 0.97, w * 0.75), (rad * 1.02, w * 0.77), (rad, w - 0.02)]
        prof += [(rad * q / 6, w - 0.012 * (q % 2)) for q in range(5, 0, -1)] + [(0.0, w)]
        add(m, van.car.orient(s.lathe(prof, seg=24), (0, 1, 0), at))
        for q in (0.26, 0.76):
            add("CabStrap" if k % 2 else "Accent", van.car.orient(van.car.torus(rad * 0.985 + 0.002, 0.007, 24, 6), (0, 1, 0), at + Vector((0, w * q, 0))))
        y += w + 0.10 + 0.2 * rnd.random()
        k += 1


# --------------------------------------------------------------------------- the AI's terminal and the wide screen

def terminal():
    """The AI's place in the car, the bunker's own kind (Docs/CarRefactoring.md; CarTerminal at its keys)."""
    (y0, y1), top = TERMINAL_Y, TERMINAL_TOP
    back, front = WALL, WALL - TERMINAL_DEEP
    mid = (y0 + y1) / 2
    # the frame: two cheeks of rusty sheet, bolted, a plywood top and a shelf
    for y in (y0, y1 - 0.025):
        box("CabRust", front + 0.02, back, y, y + 0.025, FLOOR - 0.002, top - 0.028, r=0.003, seg=1)
        hexes("CabSteel", [(x, q, z) for z in (FLOOR + 0.12, FLOOR + 0.45, top - 0.10) for x in (front + 0.05, back - 0.05) for q in (y - 0.002, y + 0.027)], "Y")
    box("CabPly", front, back, y0 - 0.01, y1 + 0.01, top - 0.030, top, r=0.004)
    box("CabPly", front + 0.03, back, y0 + 0.022, y1 - 0.022, FLOOR + 0.16, FLOOR + 0.18, r=0.002, seg=1)
    scrap_computers(front, back, y0, y1)
    console(front, mid)
    tube_screen(front + 0.215, mid - 0.06, top + 0.002, 0.36)
    printer(front, back, mid + 0.20, y1 - 0.01, top)
    board_cage(back - 0.185, back - 0.030, mid + 0.195, y1 - 0.005, top + 0.135, top + 0.318)
    # the loudspeaker: a wooden case, its cloth gone, two cones
    box("CabSpeaker", back - 0.17, back - 0.02, y0, y0 + 0.13, top - 0.002, top + 0.21, r=0.006)
    for z, r in ((top + 0.085, 0.050), (top + 0.170, 0.020)):
        add("CabGraphite", s.lathe([(r * 1.12, 0.0), (r * 1.12, 0.006), (r, 0.006), (r * 0.90, 0.001), (r * 0.40, -0.004), (0.0, -0.002)], seg=24, axis="X", loc=(0, 0, 0)))
        s.place(PARTS["CabGraphite"][-1], (back - 0.169, y0 + 0.065, z), (0, 0, math.pi))
        add("CabTin", s.ball(r * 0.34, (back - 0.170, y0 + 0.065, z), seg=12, scale=(0.5, 1, 1)))
    hexes("CabChrome", [(back - 0.171, y0 + 0.015 + 0.10 * a, top + 0.018 + 0.172 * b) for a in (0, 1) for b in (0, 1)], "X", 0.005, 0.004)
    wide_screen()
    # its cables up the wall and forward along the ceiling to the control header and the eye
    for k in range(4):
        x = back - 0.012 * (1 + k % 2)
        rod("Dark" if k else "CabStrap", [(x, y0 - 0.015 + 0.012 * k, top - 0.25), (x, y0 - 0.02 + 0.012 * k, FLOOR + 1.60), (1.015, y0 - 0.03 + 0.012 * k, CEIL - 0.03 - 0.006 * k),
                                          (1.005, -0.90, CEIL - 0.025 - 0.006 * k)], 0.006)
    for z in (top + 0.02, top + 0.30, FLOOR + 1.50):
        box("CabTape", back - 0.034, back - 0.002, y0 - 0.034, y0 + 0.028, z, z + 0.012, r=0.002, seg=1)


def scrap_computers(front, back, y0, y1):
    """What it thinks with: three machines pulled from offices, standing on the shelf, their looms between them."""
    z = FLOOR + 0.178
    for k, (a, w, h, m) in enumerate(((y0 + 0.05, 0.20, 0.44, "CabComposite"), (y0 + 0.27, 0.17, 0.38, "CabGraphite"), (y0 + 0.46, 0.25, 0.30, "CabTin"))):
        x = front + 0.07 + 0.02 * k
        box(m, x, back - 0.02, a, a + w, z, z + h, r=0.005)
        trim = "CabGraphite" if m != "CabGraphite" else "CabTin"
        for q in range(3):                                     # the drives' faces, one of them out: a dark slot
            zq = z + h - 0.035 - 0.055 * q
            box("CabHole" if (q + k) % 3 == 1 else trim, x - 0.003, x + 0.004, a + 0.02, a + w - 0.02, zq - 0.030, zq + 0.012, r=0.002, seg=1)
            box("CabHole", x - 0.004, x + 0.002, a + 0.035, a + w - 0.05, zq - 0.012, zq - 0.008, r=0.0, seg=1)
        for q in range(int((w - 0.06) / 0.014)):               # louvres low on the face
            box("CabHole", x - 0.001, x + 0.002, a + 0.03 + 0.014 * q, a + 0.036 + 0.014 * q, z + 0.03, z + 0.03 + h * 0.22, r=0.0, seg=1)
        for q in range(2 + k):
            add("EyeAmber" if (q + k) % 2 == 0 else "EyeGreen", s.ball(0.005, (x - 0.002, a + 0.03 + 0.025 * q, z + h * 0.42), seg=8))
    rnd = random.Random(9)
    for k in range(6):
        a, b = y0 + 0.08 + 0.11 * k, y0 + 0.10 + rnd.random() * (y1 - y0 - 0.2)
        rod("Dark" if k % 3 else "CabStrap", [(front + 0.075, a, z + 0.24 - 0.03 * (k % 3)), (front + 0.035, (a + b) / 2, FLOOR + 0.26 + 0.03 * k),
                                              (front + 0.06, b, FLOOR + 0.62), (front + 0.12, b, TERMINAL_TOP - 0.028)], 0.006, smooth=True)


KEYS_TILT = math.radians(-13)


def console(front, mid):
    """The sloped keyboard with its amber call key, the microphone on its gooseneck."""
    top = TERMINAL_TOP
    k0, k1 = mid - 0.30, mid + 0.18
    c = Vector((front + 0.095, (k0 + k1) / 2, top + 0.034))
    n, u = Vector((-math.sin(-KEYS_TILT), 0, math.cos(KEYS_TILT))), Vector((math.cos(KEYS_TILT), 0, math.sin(-KEYS_TILT)))
    rot = (0, KEYS_TILT, 0)
    add("CabComposite", s.rbox((0.19, k1 - k0, 0.05), tuple(c), r=0.012, seg=2, rot=rot))
    add("CabHole", s.rbox((0.128, 0.420, 0.004), tuple(c - u * 0.010 + n * 0.0245), r=0.001, seg=1, rot=rot))
    keys = []
    for i in range(4):
        for j in range(12):
            at = c + u * (-0.055 + 0.030 * i) + n * 0.030 + Vector((0, (j - 5.5) * 0.034 + 0.008 * (i % 2), 0))
            keys.append(s.rbox((0.024, 0.028, 0.013), tuple(at), r=0.003, seg=1, rot=rot, taper=(0.82, 0.82)))
    add("CabGraphite", *keys)
    add("CabAmber", s.rbox((0.022, 0.060, 0.013), tuple(c + u * 0.070 + n * 0.029 + Vector((0, 0.19, 0))), r=0.003, seg=1, rot=rot))
    base = c + u * 0.070 + Vector((0, -0.205, 0.022))
    add("CabGraphite", s.rcyl(0.016, 0.014, tuple(base), seg=16, r=0.003, bevel_seg=1))
    rod("CabGraphite", [base, base + Vector((-0.010, -0.010, 0.11)), base + Vector((-0.080, 0.010, 0.175))], 0.0045, smooth=True)
    add("CabGraphite", s.rcyl(0.014, 0.045, tuple(base + Vector((-0.095, 0.012, 0.180))), axis="X", seg=14, r=0.005))
    add("CabTin", s.rcyl(0.0156, 0.010, tuple(base + Vector((-0.106, 0.012, 0.180))), axis="X", seg=14, r=0.002, bevel_seg=1))


def tube_screen(x, y, z, w):
    """A tube out of its case facing the walkway: swelling glass (CabScreen; the picture the game lays before it: VanBuilder) in its steel band,
    bolted by its ears to a cradle of bent sheet, its cone, coil and neck bare behind, a strip of the old case kept for its knobs."""
    h = w * 0.82
    mid = z + h * 0.56
    a, b = w * 0.43, h * 0.37                                  # the band's half width and height
    for sgn in (-1, 1):                                        # the cradle: a base, two cheeks, a bar over it
        box("CabGalv", x + 0.004, x + 0.20, y + sgn * (a + 0.012), y + sgn * (a + 0.015), z, mid + b + 0.02, r=0.001, seg=1)
        for q in range(3):
            box("CabHole", x + 0.06, x + 0.15, y + sgn * (a + 0.0112), y + sgn * (a + 0.0158), z + 0.05 + 0.06 * q, z + 0.075 + 0.06 * q, r=0.0, seg=1)
        for up in (-1, 1):                                     # the band's ears
            c = Vector((x + 0.012, y + sgn * (a - 0.002), mid + up * (b - 0.006)))
            add("CabTin", s.rbox((0.003, 0.040, 0.026), tuple(c), r=0.001, seg=1, rot=(sgn * up * math.radians(38), 0, 0)))
            hexes("CabChrome", [c - Vector((0.003, 0, 0))], "X", 0.008, 0.006)
    box("CabGalv", x + 0.002, x + 0.21, y - a - 0.017, y + a + 0.017, z - 0.001, z + 0.003, r=0.001, seg=1)
    box("CabGalv", x + 0.05, x + 0.075, y - a - 0.017, y + a + 0.017, mid + b + 0.0185, mid + b + 0.0215, r=0.001, seg=1)
    band = s.rbox((0.022, 2 * a, 2 * b), (x + 0.011, y, mid), r=0.014, seg=3)
    add("CabTin", s.boolean(band, s.rbox((0.06, w * 0.782, h * 0.652), (x - 0.010, y, mid), r=0.0, seg=1)))
    add("CabScreen", s.loft([(0.0, 0.0, 0.0, 4, 0, 0), (0.0006, h * 0.12, w * 0.15, 4, 0, 0), (0.0020, h * 0.24, w * 0.30, 6, 0, 0), (0.0040, h * 0.325, w * 0.390, 10, 0, 0), (0.0120, h * 0.325, w * 0.390, 10, 0, 0)],
                            seg=32, axis="X", loc=(x - 0.0055, y, mid)))
    # its cone, the deflection coil, the neck
    add("CabGraphite", s.loft([(0.0, b * 0.95, a * 0.95, 6, 0, 0), (0.05, b * 0.80, a * 0.76, 4, 0, 0), (0.095, 0.042, 0.046, 2, 0, 0), (0.115, 0.034, 0.034, 2, 0, 0)], seg=28, axis="X", loc=(x + 0.014, y, mid)))
    add("CabCopper", s.lathe([(0.0, 0.0), (0.052, 0.0), (0.060, 0.012), (0.048, 0.034), (0.036, 0.040), (0.0, 0.040)], seg=20, axis="X", loc=(x + 0.108, y, mid)))
    add("CabTin", s.rcyl(0.015, 0.050, (x + 0.168, y, mid), axis="X", seg=14, r=0.002, bevel_seg=1))
    # the strip of its case with the knobs, a lamp, a taped note
    box("CabComposite", x - 0.004, x + 0.024, y - a - 0.004, y + a - 0.03, z + 0.002, z + h * 0.165, r=0.006)
    for k in range(3):
        add("CabGraphite", s.rcyl(0.008, 0.012, (x - 0.008, y + w * (0.30 - 0.09 * k), z + h * 0.085), axis="X", seg=12, r=0.002, bevel_seg=1))
    add("EyeAmber", s.ball(0.005, (x - 0.004, y - w * 0.38, z + h * 0.085), seg=8))
    add("CabPaper", s.rbox((0.0015, 0.075, 0.034), (x - 0.0044, y - w * 0.20, z + h * 0.080), r=0.0, seg=1, rot=(math.radians(-4), 0, 0)))
    rod("CabStrap", [(x + 0.16, y + 0.02, mid - 0.004), (x + 0.15, y + 0.12, mid + 0.06), (x + 0.13, y + a + 0.02, mid + b + 0.03), (WALL - 0.12, y + a + 0.10, mid + 0.06)], 0.004, smooth=True)     # to the cage


def board_cage(x0, x1, y0, y1, z0, z1):
    """Its boards: an open cage on the wall over the printer, a steel floor and lid on four posts, five boards standing in it, one slot empty."""
    for z in (z0, z1 - 0.003):
        box("CabGalv", x0, x1, y0, y1, z, z + 0.003, r=0.001, seg=1)
    for x in (x0 + 0.006, x1 - 0.006):
        for y in (y0 + 0.006, y1 - 0.006):
            box("CabGalv", x - 0.005, x + 0.005, y - 0.005, y + 0.005, z0 + 0.001, z1 - 0.001, r=0.001, seg=1)
    for y in (y0 + 0.02, y1 - 0.02):                           # its brackets to the wall
        box("CabRust", x0 + 0.03, WALL + 0.002, y - 0.012, y + 0.012, z0 - 0.004, z0 + 0.0005, r=0.001, seg=1)
        rod("CabRust", [(x0 + 0.05, y, z0 - 0.002), (WALL - 0.002, y, z0 - 0.07)], 0.005, res=1)
    rnd = random.Random(21)
    n = 6
    for k in range(n):
        y = y0 + 0.024 + (y1 - y0 - 0.048) * k / (n - 1)
        if k == 3:
            continue
        out = 0.012 if k == 4 else 0.0                         # (one not pushed home)
        box("CabCircuit", x0 + 0.006 - out, x1 - 0.012 - out, y - 0.001, y + 0.001, z0 + 0.004, z1 - 0.014, r=0.0, seg=1)
        box("CabTin", x0 + 0.002 - out, x0 + 0.007 - out, y - 0.005, y + 0.005, z0 + 0.008, z1 - 0.020, r=0.001, seg=1)
        for j in range(4):
            z, x = z0 + 0.022 + (z1 - z0 - 0.06) * j / 3, x0 + 0.03 + 0.06 * rnd.random()
            box("CabGraphite", x, x + 0.022 + 0.02 * rnd.random(), y + 0.0005, y + 0.006, z, z + 0.014, r=0.0, seg=1)
        add("EyeGreen" if k % 2 else "EyeAmber", s.ball(0.0035, (x0 + 0.001 - out, y, z1 - 0.034), seg=8))
    for k in range(3):                                         # its looms: down to the machines
        y = y0 + 0.03 + 0.035 * k
        rod(("CabStrap", "Dark", "CabBlue")[k], [(x1 - 0.02, y, z0 + 0.02), (x1 - 0.004, y - 0.01, z0 - 0.05), (WALL - 0.022, y - 0.02 - 0.02 * k, TERMINAL_TOP + 0.06), (WALL - 0.016, y - 0.02 - 0.02 * k, TERMINAL_TOP - 0.02)], 0.005, smooth=True)


def printer(front, back, p0, p1, top):
    """The printer beside it, its last slip hanging over the edge."""
    box("CabComposite", front + 0.05, back - 0.06, p0, p1, top - 0.002, top + 0.10, r=0.010)
    box("CabGraphite", front + 0.09, front + 0.13, p0 + 0.02, p1 - 0.02, top + 0.095, top + 0.108, r=0.003, seg=1)
    box("CabHole", front + 0.047, front + 0.052, p0 + 0.025, p1 - 0.025, top + 0.025, top + 0.055, r=0.002, seg=1)
    pm = (p0 + p1) / 2
    slip = [(front + 0.11, pm, top + 0.10), (front + 0.085, pm, top + 0.128), (front + 0.05, pm, top + 0.130), (front + 0.015, pm, top + 0.095), (front - 0.006, pm, top + 0.030), (front - 0.010, pm, top - 0.09)]
    strip("CabPaper", slip, p1 - p0 - 0.06, 0.0015, (0, 1, 0))
    for q in range(5):
        box("CabHole", front - 0.0116, front - 0.0100, p0 + 0.045, p1 - 0.055 - 0.022 * (q % 3), top - 0.002 - 0.018 * q, top + 0.003 - 0.018 * q, r=0.0, seg=1)


def wide_screen():
    """The screen the couch looks at: a panel from a pre-war facility's wall held in angle iron over the terminal, tipped to the couch
    (the wall over the windows leans in with it); its picture is the game's (VanBuilder)."""
    (w0, w1), (z0, z1) = WIDE_Y, WIDE_Z
    xl, xh = WALL - 0.115, WALL - 0.180                        # its middle at the lower and the upper edge
    lean = math.atan2(xl - xh, z1 - z0)
    c, rot = Vector(((xl + xh) / 2, (w0 + w1) / 2, (z0 + z1) / 2)), (0, -lean, 0)
    face, up = Vector((-math.cos(lean), 0, -math.sin(lean))), Vector((-math.sin(lean), 0, math.cos(lean)))
    add("CabGraphite", s.rbox((0.034, w1 - w0, z1 - z0), tuple(c), r=0.008, seg=2, rot=rot))
    add("CabScreen", s.rbox((0.004, w1 - w0 - 0.030, z1 - z0 - 0.030), tuple(c + face * 0.0165), r=0.001, seg=1, rot=rot))
    # the housing behind it, vented at its top and ends
    deep, tall, long = 0.064, (z1 - z0) * 0.80, (w1 - w0) * 0.90
    inner = c - face * (0.015 + deep / 2) - up * 0.01
    add("CabGrey", s.rbox((deep, long, tall), tuple(inner), r=0.010, seg=2, rot=rot))
    for k in range(9):
        add("CabHole", s.rbox((deep * 0.6, long * 0.06, 0.003), tuple(inner + up * tall / 2 + Vector((0, long * (0.095 * k - 0.38), 0))), r=0.0, seg=1, rot=rot))
        for sgn in (-1, 1):
            add("CabHole", s.rbox((deep * 0.6, 0.003, 0.010), tuple(inner + up * tall * (0.09 * k - 0.36) + Vector((0, sgn * long / 2, 0))), r=0.0, seg=1, rot=rot))
    # the angle iron round it: a leg along its edge, a lip over its face; the rear end's a newer piece
    for y, sgn in ((w0, -1), (w1, 1)):
        add("CabRust" if sgn < 0 else "CabGalv", s.rbox((0.050, 0.005, z1 - z0 + 0.05), tuple(c + Vector((0, y + sgn * 0.0025 - c.y, 0))), r=0.001, seg=1, rot=rot),
            s.rbox((0.005, 0.030, z1 - z0 + 0.05), tuple(c + face * 0.0215 + Vector((0, y - sgn * 0.0095 - c.y, 0))), r=0.001, seg=1, rot=rot))
    for q, sgn in ((-1, -1), (1, 1)):
        edge = c + up * sgn * ((z1 - z0) / 2)
        add("CabRust", s.rbox((0.050, w1 - w0 + 0.01, 0.005), tuple(edge + up * sgn * 0.0025), r=0.001, seg=1, rot=rot),
            s.rbox((0.005, w1 - w0 + 0.012, 0.028), tuple(edge - up * sgn * 0.0095 + face * 0.0235), r=0.001, seg=1, rot=rot))
        for k, a in enumerate((0.0, 0.17, 0.41, 0.60, 0.79, 1.0) if sgn < 0 else (0.0, 0.23, 0.38, 0.66, 1.0)):
            p = edge - up * sgn * 0.0095 + face * 0.027 + Vector((0, (w1 - w0 - 0.06) * (a - 0.5), 0))
            add("CabSteel", s.rcyl(0.006, 0.005, tuple(p), axis="X", seg=6, r=0.001, bevel_seg=1))
    # the crew's own box round it: plywood boards that keep the lamps off the glass, screwed at the corners, the lower one a shelf's
    for sgn, m, proud in ((1, "CabPly", 0.052), (-1, "CabWood", 0.040)):
        edge = c + up * sgn * ((z1 - z0) / 2 + 0.013)
        add(m, s.rbox((0.105, w1 - w0 + 0.044, 0.015), tuple(edge + face * (proud - 0.0525)), r=0.002, seg=1, rot=rot))
        for y in (w0 + 0.05, c.y + 0.07, w1 - 0.06):
            add("CabSteel", s.rcyl(0.005, 0.004, tuple(edge + up * sgn * 0.008 + face * (proud - 0.05) + Vector((0, y - c.y, 0))), axis="Z", seg=6, r=0.001, bevel_seg=1))
    for y, sgn, proud in ((w0, -1, 0.050), (w1, 1, 0.046)):
        side = c + Vector((0, y + sgn * 0.0125 - c.y, 0)) + face * (proud - 0.0525)
        add("CabPly", s.rbox((0.103, 0.014, z1 - z0 + 0.010), tuple(side), r=0.002, seg=1, rot=rot))
    # its corner held with tape, a slip of paper stuck to the frame, a mended lead stapled along the lower board
    corner = c + up * (z1 - z0) / 2 + Vector((0, w1 - c.y, 0)) + face * 0.053
    add("CabTape", s.rbox((0.0016, 0.120, 0.046), tuple(corner + Vector((0, -0.030, 0)) + up * 0.006), r=0.0, seg=1, rot=(math.radians(-14), -lean, 0)),
        s.rbox((0.0016, 0.044, 0.130), tuple(corner + Vector((0, 0.004, 0)) - up * 0.036 + face * 0.0012), r=0.0, seg=1, rot=(math.radians(5), -lean, 0)))
    note = c - up * ((z1 - z0) / 2 + 0.034) + face * 0.044 + Vector((0, -0.30, 0))
    add("CabPaper", s.rbox((0.0012, 0.085, 0.060), tuple(note), r=0.0, seg=1, rot=(math.radians(4), -lean, 0)))
    add("CabTape", s.rbox((0.0014, 0.030, 0.022), tuple(note + up * 0.030 + face * 0.0008), r=0.0, seg=1, rot=(math.radians(-6), -lean, 0)))
    add("CabBlue", *[s.rbox((0.0012, (0.060, 0.046, 0.055)[k], 0.003), tuple(note + up * (0.008 - 0.014 * k) + face * 0.0008), r=0.0, seg=1, rot=(math.radians(4), -lean, 0)) for k in range(3)])
    for y in (w0 + 0.16, w1 - 0.16):                           # its brackets to the wall
        rod("CabSteel", [c + up * 0.27 + Vector((0.010, y - c.y, 0)), Vector((WALL - 0.075, y, z1 - 0.02))], 0.010)
        p = c + up * ((z1 - z0) / 2) + Vector((0, y - c.y, 0))                        # hung from the ceiling on threaded rod
        rod("CabSteel", [p - up * 0.03, (p.x, y, CEIL + 0.004)], 0.006)
        box("CabGalv", p.x - 0.022, p.x + 0.022, y - 0.03, y + 0.03, CEIL - 0.004, CEIL + 0.004, r=0.001, seg=1)
        hexes("CabSteel", [(p.x, y, p.z + 0.012), (p.x, y, CEIL - 0.010)], "Z", 0.011, 0.009)
        rod("CabSteel", [c - up * 0.27 + Vector((0.010, y - c.y, 0)), Vector((WALL + 0.004, y, z0 + 0.03))], 0.010)
    for k, y in enumerate((c.y - 0.05, c.y + 0.02)):           # its leads down to the machines
        rod("Dark", [c - up * 0.29 + Vector((0.012, y - c.y, 0)), (WALL - 0.055, y - 0.02, z0 - 0.06), (WALL - 0.016, y - 0.08, z0 - 0.16), (WALL - 0.014, y - 0.10, TERMINAL_TOP + 0.05)], 0.006, smooth=True)


def ai_eye():
    """The AI's eye by the ceiling (the parts …AiEye turn together about EYE_AT: the game looks round with it); its bracket stays."""
    x, y, z = EYE_AT
    rod("CabSteel", [(x, y, CEIL + 0.004), (x, y, z - 0.004)], 0.009)
    add("CabSteel", s.rcyl(0.030, 0.006, (x, y, CEIL - 0.002), seg=20, r=0.002, bevel_seg=1))
    kept = {k: list(v) for k, v in PARTS.items()}
    PARTS.clear()
    # laid out looking across the car (-x) and level: VanBuilder tips it
    add("CabGraphite", s.rbox((0.16, 0.075, 0.070), (x - 0.02, y, z - 0.030), r=0.012, seg=2), s.rbox((0.07, 0.085, 0.006), (x - 0.075, y, z + 0.007), r=0.002, seg=1))
    add("CabSteel", s.ball(0.014, (x, y, z), seg=14))
    add("CabTin", s.lathe([(0.026, -0.006), (0.029, 0.0), (0.029, 0.018), (0.024, 0.020), (0.022, 0.010), (0.0, 0.010)], seg=22))
    s.place(PARTS["CabTin"][-1], (x - 0.098, y + 0.012, z - 0.030), (0, -math.pi / 2, 0))
    add("CabScreen", s.ball(0.021, (x - 0.104, y + 0.012, z - 0.030), seg=16, scale=(0.4, 1, 1)))
    add("EyeAmber", s.ball(0.007, (x - 0.100, y - 0.024, z - 0.014), seg=10))
    objs = [van.car.set_pivot(o, tuple(EYE_AT)) for o in collect("AiEye")]
    for k, v in kept.items():
        PARTS[k] = v
    return objs


# --------------------------------------------------------------------------- the workbench

def workbench():
    """The repair wall (CarWorkbench at its worktop): over it, from BOARD_Y on, the perforated board with each tool on its hook."""
    (y0, y1), top, back, front = BENCH_Y, BENCH_TOP, WALL, WALL - BENCH_DEEP
    mid = (y0 + y1) / 2
    box("CabWood", front, back, y0, y1, top - 0.045, top, r=0.006)
    box("CabSteel", front - 0.004, front + 0.012, y0, y1, top - 0.055, top + 0.004, r=0.003)
    face, foot = front + 0.05, FLOOR + 0.06
    # (both cut round the wheel's housing: seen up its arch from outside)
    tub = s.rbox((0.5, 0.972, van.HOUSING_TOP - FLOOR + 0.31), (van.HOUSING_X - 0.004 + 0.25, van.REAR_Y, (van.HOUSING_TOP + FLOOR - 0.30) / 2 + 0.003), r=0.0, seg=1)
    for m, x, inset, z0, z1 in (("CabPaint", face, 0.02, foot, top - 0.043), ("Dark", face + 0.04, 0.04, FLOOR - 0.002, foot + 0.01)):
        body = s.rbox((back - x, y1 - y0 - 2 * inset, z1 - z0), ((x + back) / 2, mid, (z0 + z1) / 2), r=0.004, seg=1)
        add(m, s.boolean(body, s.copy(tub)))
    # drawers in the rear half, two doors in the front one: each stands a dark gap off its neighbour
    split = mid + 0.02
    box("CabHole", face - 0.002, face + 0.004, y0 + 0.035, y1 - 0.035, foot + 0.018, top - 0.065, r=0.001, seg=1)

    def pull(points):
        rod("CabChrome", points, 0.006)

    for k in range(4):
        za, a, b = foot + 0.03 + k * 0.185, split + 0.02, y1 - 0.05
        box("CabPly" if k == 2 else "CabPaint", face - 0.014, face - 0.001, a, b, za, za + 0.177, r=0.004)     # (one lost its front: plywood)
        pull([(face - 0.012, split + 0.16, za + 0.13), (face - 0.035, split + 0.18, za + 0.13), (face - 0.035, y1 - 0.21, za + 0.13), (face - 0.012, y1 - 0.19, za + 0.13)])
        box("CabPaper", face - 0.0152, face - 0.0135, split + 0.06, split + 0.13, za + 0.11, za + 0.145, r=0.0, seg=1)     # what is in it, on a label
    w = (split - y0 - 0.05) / 2
    for k in range(2):
        a = y0 + 0.05 + k * w
        box("CabPaint", face - 0.014, face - 0.001, a, a + w - 0.008, foot + 0.03, top - 0.073, r=0.004)
        y = a + (w - 0.05 if k == 0 else 0.04)
        pull([(face - 0.012, y, top - 0.34), (face - 0.034, y, top - 0.32), (face - 0.034, y, top - 0.18), (face - 0.012, y, top - 0.16)])
    vice(front + 0.15, y0 + 0.16, top)
    tool_board(back - 0.085, y1, top)
    # the small-parts bins along the worktop's back
    for k in range(int((y1 - y0 - 0.62) / 0.13)):
        a, x = y0 + 0.50 + k * 0.13, back - 0.13
        tray = s.rbox((0.15, 0.115, 0.085), (x, a + 0.06, top + 0.042), r=0.008, seg=2)
        tray = s.boolean(tray, s.rbox((0.132, 0.099, 0.085), (x, a + 0.06, top + 0.054), r=0.0, seg=1))
        tray = s.boolean(tray, s.rbox((0.06, 0.080, 0.050), (x - 0.075, a + 0.06, top + 0.085), r=0.0, seg=1, rot=(0, math.radians(35), 0)))
        add(("CabBinRed", "CabBinBlue", "CabBinOchre")[k % 3], tray)
        rnd = random.Random(k)
        add("CabTin", *[s.rcyl(0.007 + 0.003 * rnd.random(), 0.006, (x - 0.045 + 0.09 * rnd.random(), a + 0.02 + 0.08 * rnd.random(), top + 0.016 + 0.004 * q), axis="XYZ"[q % 3], seg=6, r=0.001, bevel_seg=1)
                        for q in range(7)])
    # the clamp lamp over the worktop
    base = Vector((back - 0.085, y1 - 0.05, top + 0.545))
    knee, head = base + Vector((-0.15, -0.10, 0.17)), base + Vector((-0.24, -0.30, 0.05))
    rod("Accent", [base, knee, head], 0.009)
    bx = base.x + 0.006                                        # its clamp on the board's upper edge
    box("CabGraphite", bx - 0.030, bx + 0.034, base.y - 0.024, base.y + 0.024, base.z + 0.012, base.z + 0.028, r=0.003)
    box("CabGraphite", bx - 0.030, bx - 0.018, base.y - 0.024, base.y + 0.024, base.z - 0.055, base.z + 0.026, r=0.003)
    box("CabGraphite", bx + 0.022, bx + 0.034, base.y - 0.024, base.y + 0.024, base.z - 0.040, base.z + 0.026, r=0.003)
    rod("CabSteel", [(bx - 0.052, base.y, base.z - 0.036), (bx - 0.004, base.y, base.z - 0.036)], 0.005)
    rod("CabSteel", [(bx - 0.050, base.y - 0.018, base.z - 0.036), (bx - 0.050, base.y + 0.018, base.z - 0.036)], 0.004)
    rod("CabGraphite", [base + Vector((0, 0, -0.004)), base + Vector((0, 0, 0.040))], 0.013)
    rod("Dark", [knee, knee + Vector((0.05, 0.06, -0.03)), base + Vector((0.02, 0.045, 0.02)), (WALL - 0.045, base.y + 0.055, base.z - 0.10)], 0.004, smooth=True)     # its lead
    add("Accent", s.ball(0.014, tuple(knee), seg=12))
    add("CabHandle", s.lathe([(0.018, 0.09), (0.030, 0.085), (0.075, 0.0), (0.071, 0.0), (0.026, 0.078), (0.0, 0.080)], seg=24, loc=(head.x, head.y, head.z - 0.06)))
    add("EyeDome", s.ball(0.030, (head.x, head.y, head.z - 0.032), seg=12))


def vice(x, y, top):
    """An engineer's vice at the bench's front end, its screw along the worktop: nothing of it stands out into the walkway."""
    add("CabVice", s.rcyl(0.062, 0.022, (x, y, top + 0.010), seg=24, r=0.004), s.rcyl(0.042, 0.035, (x, y, top + 0.036), seg=20, r=0.006),
        s.rbox((0.085, 0.17, 0.052), (x, y + 0.01, top + 0.078), r=0.014, seg=3, taper=(0.9, 0.96)),
        s.rbox((0.128, 0.040, 0.078), (x, y - 0.030, top + 0.128), r=0.009, seg=3, taper=(0.94, 0.8)), s.rbox((0.128, 0.036, 0.078), (x, y + 0.062, top + 0.128), r=0.009, seg=3, taper=(0.94, 0.8)),
        s.rcyl(0.026, 0.050, (x, y - 0.075, top + 0.110), axis="Y", seg=18, r=0.008))
    add("CabSteel", s.rbox((0.118, 0.007, 0.030), (x, y - 0.008, top + 0.152), r=0.001, seg=1), s.rbox((0.118, 0.007, 0.030), (x, y + 0.042, top + 0.152), r=0.001, seg=1))
    hexes("CabChrome", [(x + dx, y + dy, top + 0.022) for dx, dy in ((-0.048, 0), (0.048, 0), (0, -0.048), (0, 0.048))], "Z", 0.008, 0.008)
    rod("CabSteel", [(x, y + 0.07, top + 0.100), (x, y + 0.150, top + 0.100)], 0.011)
    rod("CabSteel", [(x - 0.075, y + 0.142, top + 0.075), (x + 0.075, y + 0.142, top + 0.125)], 0.0055)
    for p in ((x - 0.075, y + 0.142, top + 0.075), (x + 0.075, y + 0.142, top + 0.125)):
        add("CabSteel", s.ball(0.009, p, seg=10))


def tool_board(x, y1, top):
    """The perforated board on the wall, the tools on their hooks by size, a coil of cable, a pinned blueprint."""
    b0, z0, z1 = BOARD_Y, top + 0.10, top + 0.56
    box("CabBoard", x, x + 0.012, b0 + 0.02, y1 - 0.02, z0, z1, r=0.004)
    for y in (b0 + 0.05, y1 - 0.05):                           # stood off the wall on battens
        box("CabWood", x + 0.010, WALL - 0.002, y - 0.018, y + 0.018, z0 + 0.01, z1 - 0.01, r=0.003, seg=1)
    step = 0.05
    add("CabHole", *[s.rcyl(0.0035, 0.003, (x - 0.0002, b0 + 0.07 + i * step, z0 + 0.05 + j * step), axis="X", seg=6, r=0.0, bevel_seg=1)
                     for i in range(int((y1 - b0 - 0.10) / step)) for j in range(int((z1 - z0 - 0.06) / step))])
    h = x - 0.022

    def hook(y, z):
        rod("CabSteel", [(x + 0.004, y, z), (h - 0.006, y, z), (h - 0.010, y, z + 0.014)], 0.0025, res=1)

    for k, length in enumerate((0.30, 0.26, 0.22, 0.19)):      # spanners by size
        y = b0 + 0.075 + k * 0.058
        hook(y, z1 - 0.045)
        add("CabChrome", s.rbox((0.007, 0.016 - 0.001 * k, length), (h, y, z1 - 0.05 - length / 2), r=0.002, seg=1))
        ring = s.rcyl(0.018, 0.010, (h, y, z1 - 0.05), axis="X", seg=12, r=0.002, bevel_seg=1)
        add("CabChrome", s.boolean(ring, s.rcyl(0.009, 0.03, (h, y, z1 - 0.05), axis="X", seg=6, r=0.0)))
        jaw = s.rcyl(0.020, 0.009, (h, y, z1 - 0.05 - length), axis="X", seg=12, r=0.002, bevel_seg=1)
        add("CabChrome", s.boolean(jaw, s.rbox((0.03, 0.017, 0.030), (h, y, z1 - 0.066 - length), r=0.0, seg=1)))
    y = b0 + 0.36                                              # the hammer
    hook(y - 0.03, z1 - 0.075)
    hook(y + 0.03, z1 - 0.075)
    rod("CabHandle", [(h, y, z1 - 0.06), (h, y, z1 - 0.34)], 0.013)
    box("CabSteel", h - 0.016, h + 0.016, y - 0.065, y + 0.055, z1 - 0.07, z1 - 0.03)
    for k in range(4):                                         # screwdrivers
        y = b0 + 0.47 + k * 0.045
        hook(y, z1 - 0.126)
        add("CabRed" if k % 2 else "CabHandle", s.lathe([(0.0, 0.0), (0.009, 0.002), (0.013, 0.02), (0.012, 0.05), (0.013, 0.07), (0.007, 0.088), (0.0, 0.090)], seg=10, loc=(h, y, z1 - 0.13)))
        rod("CabChrome", [(h, y, z1 - 0.112), (h, y, z1 - 0.24 - 0.02 * k)], 0.004)
    y = y1 - 0.125                                             # the saw hung by its wooden grip, the blade down
    hook(y, z1 - 0.055)
    blade = s.rbox((0.003, 0.105, 0.32), (h, y - 0.004, z1 - 0.285), r=0.0, seg=1)
    add("CabTin", s.boolean(blade, s.rbox((0.02, 0.10, 0.50), (h, y - 0.092, z1 - 0.300), r=0.0, seg=1, rot=(math.radians(9), 0, 0))))
    grip = s.rbox((0.022, 0.125, 0.105), (h, y, z1 - 0.080), r=0.010, seg=2)
    add("CabHandle", s.boolean(grip, s.rbox((0.05, 0.072, 0.045), (h, y, z1 - 0.075), r=0.015, seg=2)))
    c = Vector((h - 0.006, b0 + 0.535, z0 + 0.085))            # a coil of cable under the screwdrivers
    hook(c.y, c.z + 0.068)
    for k in range(4):
        add("CabStrap", van.car.orient(van.car.torus(0.068 - 0.003 * k, 0.0065, 24, 6), (1, 0.06 * k, 0), c + Vector((-0.004 * k, 0.003 * k, -0.002 * k))))
    # the pinned blueprint of what is being made
    y = b0 + 0.76
    add("CabPaper", s.rbox((0.002, 0.18, 0.24), (x - 0.0012, y, z0 + 0.23), r=0.0, seg=1, rot=(math.radians(2), 0, 0)))
    for k in range(7):
        box("CabBlue", x - 0.0032, x - 0.002, y - 0.07, y - 0.07 + (0.13, 0.10, 0.12, 0.06, 0.09, 0.13, 0.05)[k], z0 + 0.318 - 0.030 * k, z0 + 0.321 - 0.030 * k, r=0.0, seg=1)
    add("CabRed", s.ball(0.005, (x - 0.004, y, z0 + 0.338), seg=8))


# --------------------------------------------------------------------------- the cabinet: the crates' rack, Linus's bed

def rack():
    """The crates' rack: angle steel from the floor up, a pair of runners a bay (the crates and the nets are van_upgrades.py's)."""
    y0, z0, back, front = RACK_Y, RACK_Z, WALL, WALL - RACK_DEEP
    y1, z1 = y0 + 2 * BAY_W + 0.03, z0 + 2 * BAY_H + 0.03
    edge = back - 0.090                                        # (the wall leans in over the upper row)
    for k in range(3):
        y, foot = y0 + 0.015 + k * BAY_W, FLOOR - 0.002 if k in (0, 2) else z0      # (nothing stands in the bed under it)
        for x, sx in ((front, 1), (edge, -1)):
            sy = 1 if k == 0 else -1
            corner = y - sy * 0.013
            box("CabGalv", x if sx > 0 else x + 0.026, (x if sx > 0 else x + 0.026) + 0.004, min(corner, corner + sy * 0.030), max(corner, corner + sy * 0.030), foot, z1, r=0.001, seg=1)
            box("CabGalv", x + 0.0006, x + 0.0294, min(corner + sy * 0.0006, corner + sy * 0.004), max(corner + sy * 0.0006, corner + sy * 0.004), foot + 0.0006, z1 - 0.0006, r=0.001, seg=1)
            if x == front:                                     # its slots
                add("CabHole", *[s.rbox((0.0024, 0.007, 0.022), (x + 0.0002, corner + sy * 0.016, foot + 0.05 + 0.05 * q), r=0.0, seg=1) for q in range(int((z1 - foot - 0.08) / 0.05))
                                 if all(abs(foot + 0.05 + 0.05 * q - z0 - BAY_H * j - 0.014) > 0.028 for j in range(3))])
            hexes("CabSteel", [(x + 0.015, corner - sy * 0.002, z) for z in (z0 + 0.02, z0 + BAY_H + 0.02, z1 - 0.012)], "Y", 0.006, 0.004)
    for j in range(3):
        z = z0 + j * BAY_H
        for x in (front, edge):
            box("CabGalv", x + 0.0022, x + 0.0278, y0 + 0.0048, y1 - 0.0048, z + 0.0006, z + 0.004, r=0.001, seg=1)
            box("CabGalv", x + (0.001 if x == front else 0.025), x + (0.005 if x == front else 0.029), y0 + 0.003, y1 - 0.003, z, z + 0.028, r=0.001, seg=1)
        for k in range(3):
            y = y0 + k * BAY_W
            box("CabGalv", front + 0.0068, edge + 0.0232, y + 0.0032, y + 0.0268, z + 0.003, z + 0.008, r=0.001, seg=1)
            box("CabGalv", front + 0.0074, edge + 0.0226, y + 0.013, y + 0.017, z + 0.0036, z + 0.026, r=0.001, seg=1)
    box("CabPly", front + 0.01, back - 0.075, y0 + 0.01, y1 - 0.01, z1 - 0.004, z1 + 0.010, r=0.002, seg=1)          # its top: his pack lies on it


# Linus's underside as he sleeps (his Curl take: he lies on his hip, the tail's side of him off the floor): metres over his
# lowest point on an 8 cm grid round his middle, facing the rear doors, x across by y back (from Logs/occupants/van.obj,
# Stealth/Car Occupants: measure it anew when his take or his model changes)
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


def linus_under(x, y):
    """How far over his lowest point he is at (x, y) from the bed's middle, as he lies in it (turned by LINUS_TURN)."""
    t = math.radians(LINUS_TURN)                               # (Unity's turn about y; z there is -y here)
    x, y = x * math.cos(t) + y * math.sin(t), -x * math.sin(t) + y * math.cos(t)
    u, v = min(max(x / 0.08 + 4, 0.0), 7.999), min(max(y / 0.08 + 4, 0.0), 7.999)
    i, j = int(u), int(v)
    u, v = u - i, v - j
    g = LINUS_UNDER
    return (g[j][i] * (1 - u) + g[j][i + 1] * u) * (1 - v) + (g[j + 1][i] * (1 - u) + g[j + 1][i + 1] * u) * v


def linus_bed():
    """His bed at the cabinet's bottom: a crate's bottom with its front cut low, blankets in it pressed to his shape, a small lamp over him."""
    y0, y1 = RACK_Y + 0.035, RACK_Y + 2 * BAY_W - 0.005
    x0, x1 = WALL - 0.60, WALL - 0.03
    box("CabPly", x0 + 0.012, x1, y0 + 0.012, y1 - 0.012, FLOOR - 0.004, FLOOR + 0.030, r=0.002, seg=1)
    front = s.rbox((0.018, y1 - y0, 0.194), (x0 + 0.009, (y0 + y1) / 2, FLOOR + 0.093), r=0.003, seg=1)
    front = s.boolean(front, s.rbox((0.06, y1 - y0 - 0.22, 0.12), (x0 + 0.009, (y0 + y1) / 2, FLOOR + 0.215), r=0.03, seg=3))     # (cut low where he gets in)
    rnd = random.Random(4)
    for k in range(9):                                         # (the lip gnawed)
        y = (y0 + y1) / 2 - 0.20 + 0.05 * k + 0.02 * rnd.random()
        front = s.boolean(front, s.rcyl(0.009 + 0.007 * rnd.random(), 0.06, (x0 + 0.009, y, FLOOR + 0.158 + 0.004 * rnd.random()), axis="X", seg=9, r=0.0))
    add("CabPly", front)
    box("CabPly", x1 - 0.018, x1, y0, y1, FLOOR + 0.02, FLOOR + 0.30, r=0.003, seg=1)
    for y in (y0, y1 - 0.018):
        box("CabPly", x0 + 0.004, x1 - 0.004, y, y + 0.018, FLOOR + 0.02, FLOOR + 0.20, r=0.003, seg=1)
    for y in (y0 - 0.003, y1 - 0.021):
        box("CabSteel", x0 - 0.003, x0 + 0.03, y, y + 0.024, FLOOR + 0.004, FLOOR + 0.18, r=0.002, seg=1)
    add("CabPaper", s.rbox((0.0015, 0.15, 0.045), (x0 - 0.0006, y0 + 0.36, FLOOR + 0.075), r=0.0, seg=1, rot=(math.radians(3), 0, 0)))    # his name goes on it (the game's text)
    # the blanket: a sheet over the bottom, up the sides, pressed down under him, folds round him
    bm = bmesh.new()
    nx, ny = 26, 36
    a, b, c, d = x0 + 0.020, x1 - 0.020, y0 + 0.020, y1 - 0.020
    rows = []
    for i in range(nx + 1):
        row = []
        for j in range(ny + 1):
            x, y = a + (b - a) * i / nx, c + (d - c) * j / ny
            dx, dy = x - LINUS.x, y - LINUS.y
            near = [linus_under(dx + p, dy + q) for p in (-0.04, 0, 0.04) for q in (-0.04, 0, 0.04)]
            under = (sum(near) / 9 + linus_under(dx, dy)) / 2
            edge = min((x - a) * 1.7, b - x, y - c, d - y) / 0.10     # (the rim of the folded blanket round him, lower where he gets in)
            rim = math.sin(math.pi * min(edge, 1.0)) if edge < 0.5 else 1 - max(0.0, edge - 0.5) / 0.5 if edge < 1 else 0.0
            z = LINUS.z - 0.008 + min(under, 0.10) * 0.75 + (0.018 if x - a < 0.10 else 0.052) * rim * (1 + 0.25 * noise.noise(Vector((x * 6, y * 6, 8))))
            z += (0.008 * noise.noise(Vector((x * 16, y * 9, 3))) + 0.004 * math.sin(42 * x + 9 * noise.noise(Vector((x * 5, y * 5, 0))))) * min(1.0, under / 0.05)
            row.append(bm.verts.new((x, y, max(z, FLOOR + 0.040))))
        rows.append(row)
    for p, q in zip(rows, rows[1:]):
        for j in range(ny):
            bm.faces.new((p[j], q[j], q[j + 1], p[j + 1]))
    skirt = [r[0] for r in rows] + rows[-1][1:] + [r[-1] for r in rows[-2::-1]] + rows[0][-2:0:-1]     # its edge tucked down to the bottom
    low = [bm.verts.new((v.co.x, v.co.y, FLOOR + 0.028)) for v in skirt]
    for k in range(len(skirt)):
        q = (k + 1) % len(skirt)
        bm.faces.new((skirt[k], skirt[q], low[q], low[k]))
    bm.faces.new(low)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    add("CabBlanket", bm)
    # his lamp: a bulb in a cage under the rack
    x, y, z = WALL - 0.10, RACK_Y + 0.10, RACK_Z
    rod("Dark", [(x, y, z - 0.045), (x, y, z + 0.004)], 0.007)
    add("EyeDome", s.ball(0.018, (x, y, z - 0.060), seg=12))
    for k in range(4):
        t = math.pi / 4 + math.pi / 2 * k
        p = Vector((math.cos(t), math.sin(t), 0)) * 0.026
        rod("CabSteel", [(x + p.x * 0.4, y + p.y * 0.4, z - 0.036), (x + p.x, y + p.y, z - 0.058), (x, y, z - 0.088)], 0.0018, res=1)


# --------------------------------------------------------------------------- the loot's floor and shelves

def loot_shelves():
    """Two shelves over the loot's floor of the cabinet's angle steel and plywood, a bar and a net along the front: nothing slides off."""
    (y0, y1), back, front = SHELF_Y, -(WALL - 0.005), -(WALL - SHELF_DEEP)
    top = FLOOR + 1.42
    for y in (y0, (y0 + y1) / 2, y1):
        for x, sx in ((front, -1), (back + 0.040, 1)):
            foot = van.HOUSING_TOP - 0.002 if x != front and housing(x, y) else FLOOR - 0.002
            sy = -1 if y == y1 else 1
            box("CabGrey", x + (0 if sx > 0 else -0.004), x + (0.004 if sx > 0 else 0), y - 0.015, y + 0.015, foot, top, r=0.001, seg=1)
            box("CabGrey", min(x, x - sx * 0.030), max(x, x - sx * 0.030), y - sy * 0.015, y - sy * 0.011, foot, top, r=0.001, seg=1) if x == front else \
                box("CabGrey", x - 0.030, x, min(y - sy * 0.015, y - sy * 0.011), max(y - sy * 0.015, y - sy * 0.011), foot, top, r=0.001, seg=1)
    for y in (y0, (y0 + y1) / 2, y1):                          # tied to the wall at their heads
        q = y + (0.018 if y != y1 else -0.018)
        box("CabGalv", back - 0.012, front + 0.004, q - 0.012, q + 0.012, top - 0.050, top - 0.046, r=0.001, seg=1)
        box("CabGalv", back + 0.050, back + 0.054, q - 0.012, q + 0.012, top - 0.110, top - 0.046, r=0.001, seg=1)
        hexes("CabSteel", [(back + 0.056, q, top - 0.094)], "X", 0.007, 0.005)
    for y in (y0, (y0 + y1) / 2, y1):                          # feet bolted to the floor
        box("CabSteel", front - 0.050, front + 0.018, y - 0.028, y + 0.028, FLOOR + 0.008, FLOOR + 0.0135, r=0.001, seg=1)
        hexes("CabChrome", [(front - 0.040, y - 0.016, FLOOR + 0.015), (front + 0.010, y + 0.018, FLOOR + 0.015)], "Z", 0.007, 0.006)
    for z in SHELVES:
        x, seed = front - 0.004, 0 if z == SHELVES[0] else 3   # three boards of odd widths, each sagging between the uprights
        for k, wide in enumerate(((0.175, 0.120, 0.128), (0.115, 0.190, 0.118))[seed // 3]):
            e0, e1 = (0.010, 0.022, 0.004, 0.016, 0.006, 0.020)[k + seed], (0.018, 0.006, 0.020, 0.004, 0.022, 0.012)[k + seed]
            plank = s.rbox((wide - 0.004, y1 - y0 + e0 + e1, 0.016), (x - wide / 2, (y0 - e0 + y1 + e1) / 2, z - 0.008), r=0.002, seg=1)
            bmesh.ops.bisect_plane(plank, geom=plank.verts[:] + plank.edges[:] + plank.faces[:], plane_co=(0, (y0 + y1) / 2, 0), plane_no=(0, 1, 0))
            for q in (0.14, 0.25, 0.36, 0.64, 0.75, 0.86):
                bmesh.ops.bisect_plane(plank, geom=plank.verts[:] + plank.edges[:] + plank.faces[:], plane_co=(0, y0 + (y1 - y0) * q, 0), plane_no=(0, 1, 0))
            for v in plank.verts:
                q = min(max((v.co.y - y0) / (y1 - y0), 0.0), 1.0)
                v.co.z -= (0.005 + 0.002 * ((k + seed) % 3)) * math.sin(2 * math.pi * q) ** 2
            add("CabPly" if (k + seed) % 4 else "CabWood", plank)
            hexes("CabSteel", [(x - wide / 2, y, z + 0.0005) for y in (y0 + 0.012, (y0 + y1) / 2, y1 - 0.012)], "Z", 0.006, 0.004)
            x -= wide
        for x in (front, back + 0.040):
            box("CabGrey", x - 0.004, x, y0 - 0.014, y1 + 0.014, z - 0.046, z - 0.014, r=0.001, seg=1)
        for y in (y0, y1):                                     # gussets under the boards, in the uprights' corners
            sy = 1 if y == y0 else -1
            add("CabGrey", van.car.prism([(y + sy * 0.004, z - 0.046), (y + sy * 0.105, z - 0.046), (y + sy * 0.004, z - 0.146)], "X", front - 0.0065, front - 0.0030, r=0.0, seg=1))
            hexes("CabSteel", [(front + 0.0005, y + sy * 0.008, z - 0.120), (front + 0.0005, y + sy * 0.080, z - 0.036)], "X", 0.006, 0.006)
        wave = [(front + 0.006 + 0.004 * math.sin(3 * q), y0 - 0.004 + (y1 - y0 + 0.008) * q / 12, z + 0.118 - 0.012 * abs(math.sin(math.pi * q / 6))) for q in range(13)]
        strip("CabStrap", wave, 0.026, 0.003, (0, 0, 1))       # a ratchet strap along the net's top
        box("CabTin", front + 0.002, front + 0.024, y0 + 0.36, y0 + 0.45, z + 0.088, z + 0.126, r=0.004)
        rod("CabSteel", [(front + 0.026, y0 + 0.372, z + 0.092), (front + 0.026, y0 + 0.372, z + 0.122)], 0.006, res=1)
        n = 26
        for k in range(n):                                     # the net between the shelf's edge and the bar
            a, b = y0 + (y1 - y0) * k / n, y0 + (y1 - y0) * (k + 1) / n
            for p, q in ((a, b), (b, a)):
                rod("CabCanvas", [(front + 0.002, p, z - 0.004), (front + 0.004, q, z + 0.112 - 0.010 * abs(math.sin(2 * math.pi * k / n)))], 0.0022, res=1)


def loot_floor():
    """The loot's floor inside the rear doors: chequer plate, a yellow lip, lashing rings: what is put there stays there."""
    (x0, x1), (y0, y1) = LOOT_X, LOOT_Y
    plate = s.rbox((x1 - x0, y1 - y0, 0.012), ((x0 + x1) / 2, (y0 + y1) / 2, FLOOR + 0.004), r=0.002, seg=1)
    hx = -van.HOUSING_X + 0.004                                # (cut round the wheel's housing)
    add("CabChequer", s.boolean(plate, s.rbox((0.5, 0.96, 0.1), (hx - 0.25, van.REAR_Y, FLOOR), r=0.0, seg=1)))
    add("CabHazard", s.tube([Vector((x0 + 0.24, y0, FLOOR + 0.024)), Vector((x1, y0, FLOOR + 0.024)), Vector((x1, y1, FLOOR + 0.024))], 0.018, res=2, smooth=False))
    for y in (y0 + 0.14, (y0 + y1) / 2, y1 - 0.12):
        add("CabChrome", van.car.orient(van.car.torus(0.024, 0.005, 18, 6), (0.35, 0, 1), Vector((x1 - 0.06, y, FLOOR + 0.020))))
        box("CabSteel", x1 - 0.050, x1 - 0.022, y - 0.016, y + 0.016, FLOOR + 0.008, FLOOR + 0.024, r=0.002, seg=1)
        hexes("CabChrome", [(x1 - 0.095, y + q, FLOOR + 0.012) for q in (-0.03, 0.03)], "Z", 0.006, 0.006)


# --------------------------------------------------------------------------- the control header over the windscreen

class HeaderFace:
    """The header's sloping face: a point on it by across, up it and out of it; plates and discs that lie on it."""
    LOW, HIGH = Vector((0, -0.92, 2.105)), Vector((0, -0.86, 2.380))
    UP = (HIGH - LOW).normalized()
    OUT = Vector((0, UP.z, -UP.y))                             # to the rear and a little down (CarDash's axis for its needles)
    TILT = math.atan2(-UP.y, UP.z)

    @classmethod
    def at(cls, x, u, out=0.0):
        return Vector((x, 0, 0)) + (cls.LOW + cls.HIGH) / 2 + cls.UP * u + cls.OUT * out

    @classmethod
    def plate(cls, m, w, h, x, u, d=0.012, out=0.0, r=0.004):
        add(m, s.rbox((w, d, h), tuple(cls.at(x, u, out)), r=min(r, d / 3), seg=1, rot=(cls.TILT, 0, 0)))

    @classmethod
    def disc(cls, m, r, d, x, u, out=0.0, seg=32):
        add(m, van.car.orient(s.rcyl(r, d, (0, 0, 0), seg=seg, r=min(0.003, d / 3), bevel_seg=1), cls.OUT, cls.at(x, u, out)))

    @classmethod
    def wire(cls, m, points, r, res=1):
        add(m, s.tube([cls.at(*p) for p in points], r, res=res, smooth=False))

    @classmethod
    def screws(cls, points, out=0.002):
        for x, u in points:
            cls.disc("CabChrome", 0.007, 0.006, x, u, out, seg=12)


SPEAKERS_X, BUTTON_X, DIAL_U = (-0.66, -0.43), 0.42, 0.01
SPEAKERS_OUT, BUTTON_OUT = -0.036, 0.014      # how far each unit's face stands off the header's


def header():
    """The control header: three units off three machines on two rails under the ceiling — a loudspeaker box, a tank dial in a deep cast
    bezel, a switch box — with conduit between them."""
    f = HeaderFace

    def unit(m, x, w, h, u, face, deep, r):
        """A case whose front stands `face` off the header's face."""
        add(m, s.rbox((w, deep, h), tuple(f.at(x, u, face - deep / 2)), r=r, seg=2, rot=(f.TILT, 0, 0)))

    hx, back = 0.985, -0.115
    for u in (-0.092, 0.100):                                  # the rails, hung from the ceiling on angles
        f.plate("CabGalv", 2 * hx, 0.034, 0, u, 0.004, back, 0.001)
        f.plate("CabGalv", 2 * hx, 0.004, 0, u + 0.015, 0.032, back - 0.016, 0.001)
        f.screws([(x, u) for x in (-0.95, -0.86, -0.235, 0.225, 0.90, 0.955)], back + 0.004)
    for x in (-0.905, -0.255, 0.245, 0.925):
        p, top = f.at(x, -0.108, back - 0.006), CEIL + 0.004
        q = f.at(x, 0.118, back - 0.006)
        rod("CabSteel", [p, q, (x, q.y, top)], 0.008, res=1)
        box("CabGalv", x - 0.025, x + 0.025, q.y - 0.025, q.y + 0.025, CEIL - 0.004, CEIL + 0.004, r=0.001, seg=1)
    # the loudspeaker box: grey steel, blank covers over its holes until the radio is bought (van_upgrades.py)
    out = SPEAKERS_OUT
    unit("CabGrey", sum(SPEAKERS_X) / 2, 0.50, 0.236, 0.0, out, 0.120, 0.014)
    for x in SPEAKERS_X:
        f.disc("CabPly", 0.092, 0.010, x, 0.0, out + 0.003)
        f.screws([(x + 0.080 * math.cos(a), 0.080 * math.sin(a)) for a in (math.radians(45 + 90 * k) for k in range(4))], out + 0.008)
    f.screws([(sum(SPEAKERS_X) / 2 + a * 0.235, b * 0.102) for a in (-1, 1) for b in (-1, 1)], out)
    # the switch box: cast, its cover's screws, the blank where the button goes
    out, mid = BUTTON_OUT, 0.575
    unit("CabVice", mid, 0.53, 0.246, 0.0, out, 0.135, 0.020)
    f.plate("CabVice", 0.49, 0.206, mid, 0.0, 0.010, out + 0.002, 0.003)
    f.screws([(mid + a * 0.232, b * 0.090) for a in (-1, 0.05, 1) for b in (-1, 1)], out + 0.007)
    f.plate("CabTin", 0.186, 0.170, BUTTON_X, 0.0, 0.004, out + 0.008, 0.001)
    f.screws([(BUTTON_X + 0.080 * a, 0.072 * b) for a in (-1, 1) for b in (-1, 1)], out + 0.0117)
    f.plate("CabEnamel", 0.150, 0.018, 0.700, -0.045, 0.004, out + 0.008, 0.001)
    for k in range(4):                                         # switches, one gone
        x = 0.635 + 0.045 * k
        f.plate("CabHole", 0.026, 0.050, x, 0.03, 0.010, out + 0.004)
        if k != 2:
            f.wire("CabChrome", [(x, 0.03, out + 0.006), (x, 0.045 if k % 2 else 0.015, out + 0.035)], 0.005)
    # the fuel dial: its cast bezel, its face, the ticks, the red end
    add("CabGraphite", van.car.orient(s.lathe([(0.0, -0.150), (0.090, -0.150), (0.112, -0.105), (0.118, 0.010), (0.140, 0.014), (0.142, 0.030), (0.134, 0.036), (0.121, 0.030), (0.119, 0.022), (0.0, 0.022)], seg=48), f.OUT, f.at(0, DIAL_U, 0.0)))
    f.disc("CabDial", 0.1185, 0.006, 0, DIAL_U, 0.022, seg=48)
    add("CabChrome", van.car.orient(van.car.torus(0.1215, 0.0035, 48, 8), f.OUT, f.at(0, DIAL_U, 0.031)))
    f.screws([(0.131 * math.cos(a), DIAL_U + 0.131 * math.sin(a)) for a in (math.radians(30 + 60 * k) for k in range(6))], 0.034)
    for k in range(11):
        t = math.radians(90 + 50 - 10 * k)                     # (the dash's small dials' sweep: CarGauges.Small, ±50° over the top)
        p, q = 0.104, 0.080 if k % 5 == 0 else 0.092
        f.wire("CabRed" if k < 3 else "CabEnamel", [(p * math.cos(t), DIAL_U - 0.045 + p * math.sin(t), 0.026), (q * math.cos(t), DIAL_U - 0.045 + q * math.sin(t), 0.026)], 0.0026)
    f.disc("CabTin", 0.014, 0.018, 0, DIAL_U - 0.045, 0.034, seg=20)
    u = DIAL_U - 0.086                                         # a petrol pump under the hub: what the dial counts
    f.plate("CabEnamel", 0.017, 0.028, -0.002, u, 0.002, 0.0262, 0.0)
    f.plate("CabDial", 0.010, 0.008, -0.002, u + 0.007, 0.002, 0.0268, 0.0)
    f.plate("CabEnamel", 0.023, 0.003, -0.002, u - 0.0145, 0.002, 0.0262, 0.0)
    f.wire("CabEnamel", [(0.006, u + 0.001, 0.0262), (0.0115, u - 0.003, 0.0262), (0.0125, u + 0.007, 0.0262), (0.0085, u + 0.013, 0.0262)], 0.0013)
    # the conduit from unit to unit, and to the cables along the ceiling
    for pts in ([(-0.30, 0.03, -0.075), (-0.24, 0.045, -0.055), (-0.17, 0.05, -0.070), (-0.105, 0.03, -0.085)], [(0.105, -0.02, -0.080), (0.17, -0.05, -0.050), (0.24, -0.055, -0.050), (0.315, -0.03, -0.065)],
                [(0.83, 0.05, -0.06), (0.89, 0.06, -0.045), (0.95, 0.075, -0.06), (1.09, 0.080, -0.09)]):
        path = [f.at(*p) for p in pts]
        rod("Dark", path, 0.011, res=2, smooth=True)
        for p, q in ((path[0], path[1]), (path[-1], path[-2])):
            add("CabTin", van.car.orient(s.rcyl(0.015, 0.020, (0, 0, 0), seg=10, r=0.002, bevel_seg=1), (q - p).normalized(), p + (q - p).normalized() * 0.006))
    box("Accent", -0.055, 0.055, -1.075, -1.005, 2.036, 2.066, r=0.006)     # the map lamp on the windscreen's head
    box("EyeDome", -0.040, 0.040, -1.062, -1.018, 2.029, 2.040, r=0.003)
    for x in (-0.55, 0.0, 0.55):                               # little lamps that light it from the ceiling
        add("Accent", s.rcyl(0.022, 0.05, (x, -0.63, CEIL - 0.022), seg=16, r=0.004, bevel_seg=1))
        add("EyeDome", s.rcyl(0.016, 0.006, (x, -0.63, CEIL - 0.047), seg=14, r=0.002, bevel_seg=1))


def header_needles():
    """The big dial's two needles (EyeNeedleTank: the fuel in the tank; CabAmberNeed: what the way on takes), each straight up the dial with its
    origin on the hub: CarDash turns them about HeaderFace.OUT."""
    f, out = HeaderFace, []
    hub = f.at(0, DIAL_U - 0.045, 0.0)
    for name, w, length, lift in (("CabAmberNeed", 0.0060, 0.098, 0.0300), ("EyeNeedleTank", 0.0042, 0.094, 0.0345)):
        blade = [(-w, -0.018), (w, -0.018), (w * 0.8, 0.6 * length), (0.0006, length), (-0.0006, length), (-w * 0.8, 0.6 * length)]
        if name == "CabAmberNeed":                             # (a broad marker at the scale, a thin arm to the hub)
            blade = [(-0.0014, 0.0), (0.0014, 0.0), (0.0014, 0.066), (w, 0.072), (0.0006, length), (-0.0006, length), (-w, 0.072), (-0.0014, 0.066)]
        bm = bmesh.new()
        low, top = ([bm.verts.new(f.at(x, DIAL_U - 0.045 + u, lift + n)) for x, u in blade] for n in (0.0, 0.0022))
        bm.faces.new(top)
        bm.faces.new(list(reversed(low)))
        for k in range(len(blade)):
            q = (k + 1) % len(blade)
            bm.faces.new((low[k], low[q], top[q], top[k]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        out.append(van.car.set_pivot(s.part(name, [bm]), tuple(hub)))
    return out


# --------------------------------------------------------------------------- the ceiling's lamps and rails, the dash's screen

def lamps():
    for y in (-0.36, 0.54, 1.91, 2.36, 3.27):                  # the headliner held up by battens
        box("CabWood", -0.92, 0.92, y - 0.016, y + 0.016, CEIL - 0.009, CEIL + 0.004, r=0.003, seg=1)
        hexes("CabSteel", [(-0.86 + 0.215 * k, y, CEIL - 0.0095) for k in range(9)], "Z", 0.006, 0.004)
    for y in STRIPS_Y:
        box("Accent", -0.09, 0.09, y - 0.30, y + 0.30, CEIL - 0.020, CEIL + 0.004, r=0.006)
        box("EyeDome", -0.055, 0.055, y - 0.26, y + 0.26, CEIL - 0.036, CEIL - 0.018, r=0.008)
        for k in range(5):                                     # its cage
            q = y - 0.24 + 0.12 * k
            rod("CabSteel", [(-0.072, q, CEIL - 0.016), (-0.062, q, CEIL - 0.044), (0.062, q, CEIL - 0.044), (0.072, q, CEIL - 0.016)], 0.0025, res=1)
        for x in (-0.03, 0.03):
            rod("CabSteel", [(x, y - 0.27, CEIL - 0.0465), (x, y + 0.27, CEIL - 0.0465)], 0.0025, res=1)
    for x in (-0.50, 0.50):
        rod("CabSteel", [(x, -0.50, CEIL - 0.075), (x, TAIL - 0.35, CEIL - 0.075)], 0.014)
        for y in (-0.46, 0.45, 1.35, 2.25, TAIL - 0.39):
            rod("CabSteel", [(x, y, CEIL - 0.075), (x, y, CEIL + 0.004)], 0.009)
            add("CabSteel", s.rcyl(0.024, 0.006, (x, y, CEIL - 0.002), seg=16, r=0.002, bevel_seg=1))


def lived_in():
    """What years of use left: a plate screwed over a hole in the floor, tape over a split, a sack for a mat at the step, notes taped to
    the dash, a carved fish on a string under the mirror."""
    plate = s.rbox((0.30, 0.38, 0.004), r=0.001, seg=1)
    plate.transform(Matrix.Translation((0.12, 1.02, FLOOR + 0.003)) @ Matrix.Rotation(math.radians(5), 4, "Z"))
    add("CabChequer", plate)
    for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1), (-1, 0), (1, 0)):
        p = Matrix.Rotation(math.radians(5), 3, "Z") @ Vector((0.132 * a, 0.172 * b, 0)) + Vector((0.12, 1.02, FLOOR + 0.006))
        add("CabSteel", s.rcyl(0.008, 0.004, tuple(p), seg=6, r=0.001, bevel_seg=1))
    for y, turn, long in ((2.02, 9, 0.42), (2.055, 4, 0.36), (-0.62, -80, 0.30)):
        tape = s.rbox((long, 0.048, 0.0016), r=0.0, seg=1)
        tape.transform(Matrix.Translation((0.06 if y > 0 else -0.20, y, FLOOR + 0.0040 + 0.0006 * (y > 2.03))) @ Matrix.Rotation(math.radians(turn), 4, "Z"))
        add("CabTape", tape)
    # the sack: a folded edge, ripples
    bm = bmesh.new()
    nx, ny, at, turn = 14, 20, Vector((0.62, -0.16, FLOOR)), Matrix.Rotation(math.radians(-4), 3, "Z")
    grid = []
    for i in range(nx + 1):
        row = []
        for j in range(ny + 1):
            u, v = i / nx - 0.5, j / ny - 0.5
            fray = 0.010 * noise.noise(Vector((u * 9, v * 9, 1)))
            p = at + turn @ Vector((u * (0.38 + fray), v * (0.62 + fray), 0))
            p.z += 0.007 + 0.004 * noise.noise(Vector((u * 7, v * 5, 4))) + (0.006 if abs(v) > 0.44 else 0.0)
            row.append(bm.verts.new(p))
        grid.append(row)
    for p, q in zip(grid, grid[1:]):
        for j in range(ny):
            bm.faces.new((p[j], q[j], q[j + 1], p[j + 1]))
    skirt = [r[0] for r in grid] + grid[-1][1:] + [r[-1] for r in grid[-2::-1]] + grid[0][-2:0:-1]
    low = [bm.verts.new((v.co.x, v.co.y, FLOOR - 0.001)) for v in skirt]
    for k in range(len(skirt)):
        q = (k + 1) % len(skirt)
        bm.faces.new((skirt[k], skirt[q], low[q], low[k]))
    bm.faces.new(low)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    add("CabCanvas", bm)
    # the notes on the dash's face, each under a strip of tape
    for x, z, w, h, turn in ((0.345, 1.070, 0.080, 0.110, 5), (-0.27, 1.060, 0.075, 0.095, -4)):
        rot = (0, math.radians(turn), 0)
        p = Vector((x, van.FACE_Y + 0.0050, z))                 # (closer, the dash showed through them from the seats)
        add("CabPaper", s.rbox((w, 0.0016, h), tuple(p), r=0.0, seg=1, rot=rot))
        add("CabTape", s.rbox((w * 0.6, 0.0018, 0.020), tuple(p + Vector((0, 0.0010, h / 2 - 0.004))), r=0.0, seg=1, rot=(0, math.radians(turn * 0.3 + 3), 0)))
        for k in range(int(h / 0.018) - 1):
            add("CabBlue" if x < 0.4 else "CabHole", s.rbox((w * (0.74, 0.55, 0.68, 0.40, 0.62)[k % 5], 0.0012, 0.0024), tuple(p + Vector((-0.004, 0.0012, h / 2 - 0.030 - 0.016 * k))), r=0.0, seg=1, rot=rot))
    # the fish: whittled, two strokes of paint
    x, y, z = 0.035, van.SCREEN_TOP[0] + 0.105, van.WIN_TOP - 0.165
    rod("CabCanvas", [(x, y, z + 0.004), (x + 0.002, y + 0.001, z - 0.090)], 0.0012, res=1)
    fish = s.lathe([(0.0, 0.0), (0.004, 0.004), (0.011, 0.020), (0.012, 0.032), (0.007, 0.052), (0.003, 0.060), (0.0, 0.061)], seg=10)
    bmesh.ops.scale(fish, vec=(1.0, 0.55, 1.0), verts=fish.verts)
    s.place(fish, (x + 0.002, y + 0.001, z - 0.148))
    tail = s.rbox((0.022, 0.004, 0.016), (x + 0.002, y + 0.001, z - 0.150), r=0.001, seg=1, taper=(0.4, 1.0))
    add("CabHandle", fish, tail)


def dash_screen():
    """The front row's screen: the couch's smaller brother in the same angle iron over the dash's middle, under the line both look along
    to the road; its picture is the game's (VanBuilder)."""
    (w, tall), c = DASH_SIZE, DASH_SCREEN
    turn, tip = Matrix.Rotation(-DASH_LEAN, 4, "X"), (-DASH_LEAN, 0, 0)

    def at(x, out, up):
        return c + turn @ Vector((x, out, up))

    def slab(m, size, p, r):
        add(m, s.rbox(size, tuple(at(*p)), r=r, seg=1 if r < 0.003 else 2, rot=tip))

    slab("CabGraphite", (w, 0.030, tall), (0, 0, 0), 0.007)
    slab("CabGraphite", (w * 0.6, 0.030, tall * 0.55), (0, -0.024, -0.03), 0.010)
    slab("CabScreen", (w - 0.024, 0.004, tall - 0.024), (0, 0.0145, 0), 0.001)
    for q in (-1, 1):
        slab("CabRust", (0.004, 0.042, tall + 0.030), (q * (w / 2 + 0.001), 0, 0), 0.001)
        slab("CabRust", (0.0214, 0.0036, tall + 0.0284), (q * (w / 2 - 0.008), 0.019, 0), 0.001)
        slab("CabRust", (w + 0.0076, 0.0432, 0.004), (0, 0, q * (tall / 2 + 0.0136)), 0.001)
        slab("CabRust", (w + 0.0062, 0.004, 0.024), (0, 0.0208, q * (tall / 2 + 0.003)), 0.001)
        for k in range(4):
            add("CabSteel", s.rcyl(0.005, 0.005, tuple(at(-w / 2 + 0.05 + (w - 0.10) * k / 3, 0.0235, q * (tall / 2 + 0.003))), axis="Y", seg=6, r=0.001, bevel_seg=1))
        rod("CabSteel", [at(q * 0.16, -0.018, -tall / 2 + 0.02), (c.x + q * 0.16, -1.655, 1.205)], 0.009)
        box("CabSteel", c.x + q * 0.16 - 0.03, c.x + q * 0.16 + 0.03, -1.685, -1.625, 1.198, 1.212, r=0.002, seg=1)
    rod("Dark", [at(0.20, -0.02, -0.10), (c.x + 0.235, -1.70, 1.262), (c.x + 0.33, -1.76, 1.236), (0.62, -1.80, 1.224)], 0.006, smooth=True)


# --------------------------------------------------------------------------- run

def build():
    s.clear_scene()
    PARTS.clear()
    couch()
    luggage_net()
    terminal()
    eye = ai_eye()
    workbench()
    rack()
    linus_bed()
    loot_shelves()
    loot_floor()
    header()
    lamps()
    dash_screen()
    lived_in()
    return collect() + eye + header_needles()


def finish(objs, name):
    """Mirrored like the van; its parts hold on to the van's walls and floor, not to each other: none is moved to another."""
    van.to_left_hand(objs)
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=False, snap=0, name=name, pinned=lambda n: n.endswith("AiEye") or n in ("EyeNeedleTank", "CabAmberNeed"))
    return objs


if __name__ == "__main__":
    root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models")
    built = finish(build(), "van_interior")
    tris = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in built}
    print("TRIS", sum(tris.values()), sorted(tris.items(), key=lambda t: -t[1])[:14])
    s.export_fbx(os.path.join(root, "Car", "van_interior.fbx"), built)
