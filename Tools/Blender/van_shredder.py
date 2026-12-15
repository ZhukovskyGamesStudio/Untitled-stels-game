"""The minibus's shredder under the bonnet (van.py's shredder()): a twin-shaft industrial shredder where the engine would be.

A welded steel hopper with a folded rim bolted over a cutting chamber; across the chamber two hexagonal shafts side by
side (along x), each with a row of hooked cutter discs and spacers between them. The discs of one shaft run in the gaps
of the other (half a pitch apart along x, so they never touch whatever the phase), cleaner fingers on the chamber's
walls reach into the gaps from outside. Flange bearings carry the shafts on the driver's side, on the door side they
go into a bolted timing-gear cover, a ribbed gearbox and an electric motor with cooling fins behind the battery; a
control box with the emergency stop stands on the driver's side; the radiator cools the gearbox's oil.

build(mouth, floor) -> (objs, bay_extra): the finished parts and loose meshes (hoses, the conduit) for the van's DarkBay.
The frame is van.py's before its mirroring (the driver at -x, the nose at -y). The shafts turn towards each other at the
top: the back one (AccentHopperGrinder, with CabSteelBayCutters and CabChromeBayEdges on its axis) by a positive angle
about x in the game, the front one (…2) by the same negative one.

Not run by itself: van.py builds it, van_upgrades.py hangs the engine's levels on it.
"""
import math

import bmesh
from mathutils import Vector

import car
import shapes as s

# the chamber (round the mouth's middle) and its drums
BOX = Vector((0.35, 0.24))             # its outer half sizes; the opening 3 cm inside them
WALL = 0.03
RIM = Vector((0.385, 0.279))           # the folded rim's outer half sizes
AXIS_Y, AXIS_DROP = 0.0825, 0.155      # the shafts: so far from the middle, so far under the mouth
PITCH, DISC_T, DISCS = 0.066, 0.027, 9
TIP_R, ROOT_R, SPACER_R = 0.112, 0.075, 0.044
HOOKS = 5
BOX_FOOT = 0.04                        # the box's underside over the bay's floor plate's underside
BEARING_X = 0.040                      # how far the bearings stand out of the box's side (van_upgrades' belt guard is past it)
COVER_X = 0.042                        # and the timing-gear cover
EDGE = 0.0015                          # the hard facing's thickness on a hook


def axes(mouth):
    """The shafts' axes (a point in the middle of each): the back one, the front one."""
    return [Vector((mouth.x, mouth.y + side * AXIS_Y, mouth.z - AXIS_DROP)) for side in (1, -1)]


def disc_xs(side):
    """Where along x a shaft's discs stand: the two rows half a pitch apart."""
    return [(k - (DISCS - 1) / 2) * PITCH + side * PITCH / 4 for k in range(DISCS)]


# --------------------------------------------------------------------------- small parts

def slab(outline, x0, x1, r=0.0):
    """A (y, z) outline as a plate across x, its rims chamfered by r (concave outlines too)."""
    bm = bmesh.new()
    n = len(outline)
    lo = [bm.verts.new((x0, y, z)) for y, z in outline]
    hi = [bm.verts.new((x1, y, z)) for y, z in outline]
    for k in range(n):
        bm.faces.new((lo[k], lo[(k + 1) % n], hi[(k + 1) % n], hi[k]))
    caps = [bm.faces.new(list(reversed(lo))), bm.faces.new(hi)]
    if r > 0:
        edges = list({e for f in caps for e in f.edges})
        bmesh.ops.bevel(bm, geom=edges, offset=r, offset_type="OFFSET", segments=1, affect="EDGES", clamp_overlap=True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def hexes(points, axis, r=0.008, h=0.006, washer=True):
    """Hex bolt heads on washers, standing out along axis."""
    out = []
    d = Vector({"X": (1, 0, 0), "Y": (0, 1, 0), "Z": (0, 0, 1)}[axis[-1]]) * (-1 if axis[0] == "-" else 1)
    for p in points:
        p = Vector(p)
        if washer:
            out.append(s.rcyl(r * 1.45, 0.003, tuple(p + d * 0.001), axis=axis[-1], seg=10, r=0.0))
        out.append(s.rcyl(r, h, tuple(p + d * (0.002 + h / 2)), axis=axis[-1], seg=6, r=0.0))
    return out


def weld(a, b, r=0.0045, step=0.016):
    """A weld bead along a seam: a half-sunk ridge rippled like laid coins."""
    a, b = Vector(a), Vector(b)
    length = (b - a).length
    n = max(2, int(length / step))
    rings = [(0.0, 0.0, 0.0)]
    for k in range(n):
        z = length * (k + 0.5) / n
        rings += [(z - 0.3 * length / n, r * 0.78, r * 0.78), (z + 0.2 * length / n, r * 1.08, r * 1.08)]
    rings.append((length, 0.0, 0.0))
    return car.orient(s.loft(rings, seg=5), b - a, a)


def stripes(x0, x1, y0, y1, top, n):
    """A yellow plate lying on the rim and its black slants: (plate, slants)."""
    plate = s.rbox((x1 - x0, y1 - y0, 0.002), ((x0 + x1) / 2, (y0 + y1) / 2, top - 0.001), r=0.0006, seg=1)
    slants = []
    step, w, lean = (x1 - x0) / n, (x1 - x0) / n * 0.5, (y1 - y0) * 0.6
    for k in range(n):
        a = x0 + step * k
        pts = [(a, y0), (a + w, y0), (a + w + lean, y1), (a + lean, y1)]
        bm = bmesh.new()
        ring = [(min(x, x1 - 0.001), y) for x, y in pts]
        lo = [bm.verts.new((x, y, top - 0.0005)) for x, y in ring]
        hi = [bm.verts.new((x, y, top + 0.0005)) for x, y in ring]
        bm.faces.new(hi)
        bm.faces.new(list(reversed(lo)))
        for j in range(4):
            bm.faces.new((lo[j], lo[(j + 1) % 4], hi[(j + 1) % 4], hi[j]))
        slants.append(bm)
    return plate, slants


def clamp(at, direction, r):
    """A worm-drive hose clip round a hose."""
    d = Vector(direction).normalized()
    at = Vector(at)
    ring = car.orient(s.rcyl(r + 0.002, 0.011, seg=16, r=0.001, bevel_seg=1), d, at)
    side = d.cross(Vector((0, 0, 1)))
    side = side.normalized() if side.length > 0.1 else Vector((1, 0, 0))
    return [ring, car.orient(s.rcyl(0.004, 0.016, seg=6, r=0.001, bevel_seg=1), side, at + d.cross(side).normalized() * -(r + 0.003))]


# --------------------------------------------------------------------------- the drums

def hook_outline(phase, way):
    """A cutter's (y, z) outline round its axis: HOOKS hooks, each rising from its root to a broad land and a tip that
    leans over the gullet in front of it. way: +1 the tips lead from +y to +z, -1 the other way round."""
    back = [(6, 0.0), (11, 0.12), (17, 0.40), (24, 0.68), (32, 0.86), (41, 0.95), (51, 0.98), (62, 0.995), (72, 1.0), (69, 0.42), (71, 0.08)]
    pts = []
    for k in range(HOOKS):
        for deg, up in back:
            t = way * math.radians(phase + (360 / HOOKS) * k + deg)
            r = ROOT_R + (TIP_R - EDGE - ROOT_R) * up
            pts.append((r * math.cos(t), r * math.sin(t)))
    return pts if way > 0 else pts[::-1]


def edge_outline(phase, way, hook):
    """The hard facing on one hook, worn bright: over its land's end and down its front face."""
    def at(deg, r):
        t = way * math.radians(phase + (360 / HOOKS) * hook + deg)
        return r * math.cos(t), r * math.sin(t)
    pts = [at(48, TIP_R - 0.0055), at(48, TIP_R - 0.0008), at(60, TIP_R - 0.0002), at(72.8, TIP_R), at(70.6, ROOT_R + 0.45 * (TIP_R - ROOT_R)),
           at(67.0, ROOT_R + 0.45 * (TIP_R - ROOT_R)), at(67.5, TIP_R - 0.0075)]
    return pts if way > 0 else pts[::-1]


def drum(centre, side, n):
    """One shaft with its discs, about its own axis: the dark hexagonal shaft, spacers and collars (AccentHopperGrinder),
    the steel cutters and their bright edges; three parts with one pivot, for the game to turn together."""
    way = side                                           # both tops run to the middle: the back shaft's from +y to +z
    dark, steel, chrome = [], [], []
    reach = BOX.x - WALL
    shaft = s.rcyl(0.034, 2 * reach + 0.02, tuple(centre), axis="X", seg=6, r=0.002, bevel_seg=1)
    dark.append(shaft)
    xs = disc_xs(side)
    edges = [-reach] + [v for x in xs for v in (x - DISC_T / 2, x + DISC_T / 2)] + [reach]
    for a, b in zip(edges[::2], edges[1::2]):            # the spacers between the discs and out to the walls
        length = b - a + 0.004
        dark.append(s.rcyl(SPACER_R, length, ((a + b) / 2, centre.y, centre.z), axis="X", seg=18, r=0.0))
    for k, x in enumerate(xs):
        phase = k * (360 / HOOKS) / 4.5 + (0 if side > 0 else 11)
        def put(outline):
            return [(centre.y + u, centre.z + v) for u, v in outline]
        steel.append(slab(put(hook_outline(phase, way)), x - DISC_T / 2, x + DISC_T / 2, r=0.0012))
        # the clamping ring pressed round the hexagon on both faces
        steel.append(s.rcyl(0.058, DISC_T + 0.003, (x, centre.y, centre.z), axis="X", seg=18, r=0.0))
        for h in range(HOOKS):
            chrome.append(slab(put(edge_outline(phase, way, h)), x - DISC_T / 2 - 0.0006, x + DISC_T / 2 + 0.0006))
    name = "" if n == 1 else str(n)
    parts = [s.part("AccentHopperGrinder" + name, dark), s.part("CabSteelBayCutters" + name, steel, sharp_angle=28), s.part("CabChromeBayEdges" + name, chrome)]
    return [car.set_pivot(p, centre) for p in parts]


def fingers(mouth):
    """The cleaner fingers: on each long wall a bar and from it a finger into every gap between that shaft's discs (where
    the other shaft's discs run in from the middle), hugging the spacer; the bars' bolts."""
    steel, bolts = [], []
    wall = BOX.y - WALL
    for side, c in zip((1, -1), axes(mouth)):
        top = mouth.z - 0.044
        bar = s.rbox((2 * (BOX.x - WALL) + 0.004, 0.036, 0.026), (0, mouth.y + side * (wall - 0.016), top), r=0.003, seg=1)
        steel.append(bar)
        bolts += hexes([(x * 0.132, mouth.y + side * (wall - 0.016), top + 0.012) for x in (-2, -1, 0, 1, 2)], "Z", 0.007, 0.005)
        r = SPACER_R + 0.004
        hug = [(AXIS_Y + r * math.cos(math.radians(a)), c.z + r * math.sin(math.radians(a))) for a in (82, 60, 38, 16, -6, -28)]
        outline = [(wall + 0.003, top - 0.002), (wall - 0.030, top - 0.002)] + hug + [(wall + 0.003, c.z - 0.055)]
        for x in disc_xs(-side):
            steel.append(slab([(mouth.y + side * u, v) for u, v in (outline if side > 0 else outline[::-1])], x - 0.0125, x + 0.0125, r=0.002))
    return steel, bolts


# --------------------------------------------------------------------------- the machine round them

def hopper(mouth, floor):
    """The chamber's box, its rim of folded plate over it with welded mitres, the gussets under the rim, the frame it
    stands on: (painted, dark, steel)."""
    paint, dark, steel = [], [], []
    z0 = floor + BOX_FOOT
    box = s.rbox((2 * BOX.x, 2 * BOX.y, mouth.z - 0.004 - z0), (0, mouth.y, (mouth.z - 0.004 + z0) / 2), r=0.010, seg=2)
    box = s.boolean(box, s.rbox((2 * (BOX.x - WALL), 2 * (BOX.y - WALL), 0.6), (0, mouth.y, z0 + 0.04 + 0.3), r=0.018, seg=3, vertical_only=True))
    paint.append(box)
    # the rim: a plate folded down at its outer edge, the opening's lip rounded
    h = 0.030                                            # (its fold stays over the radiator's tank)
    rim = s.rbox((2 * RIM.x, 2 * RIM.y, h), (0, mouth.y, mouth.z - 0.003 - h / 2), r=0.009, seg=3)
    rim = s.boolean(rim, s.rbox((2 * RIM.x - 0.012, 2 * RIM.y - 0.012, h), (0, mouth.y, mouth.z - 0.003 - h / 2 - 0.007), r=0.006, seg=2))
    rim = s.boolean(rim, s.rbox((2 * (BOX.x - WALL) + 0.001, 2 * (BOX.y - WALL) + 0.001, 0.2), (0, mouth.y, mouth.z), r=0.018, seg=3, vertical_only=True))
    paint.append(rim)
    top = mouth.z - 0.003
    for sx in (-1, 1):
        for sy in (-1, 1):                               # the rim's mitres welded, ground off at the fold
            inner = (sx * (BOX.x - WALL + 0.002), mouth.y + sy * (BOX.y - WALL + 0.002), top - 0.0015)
            outer = (sx * (RIM.x - 0.008), mouth.y + sy * (RIM.y - 0.008), top - 0.0015)
            steel.append(weld(inner, outer, 0.0055))
            steel.append(weld((inner[0] - sx * 0.0065, inner[1] - sy * 0.0065, top - 0.008), (inner[0] - sx * 0.0065, inner[1] - sy * 0.0065, top - 0.120), 0.006))
    for sx in (-1, 1):                                   # gussets under the rim's ends (between the bearings and past them)
        for dy in (-0.205, 0.205):
            g = slab([(mouth.z - 0.012, BOX.x - 0.002), (mouth.z - 0.012, RIM.x - 0.004), (mouth.z - 0.075, BOX.x - 0.002)], -0.004, 0.004)
            for v in g.verts:                            # (laid out as z, x across y)
                v.co = Vector((sx * v.co.z, mouth.y + dy + v.co.x, v.co.y))
            paint.append(g)
    dark.append(s.rbox((2 * (BOX.x - WALL) - 0.004, 2 * (BOX.y - WALL) - 0.004, 0.006), (0, mouth.y, z0 + 0.043), r=0.0, seg=1))  # the chamber's bottom: dark, deep
    for x in (-0.27, 0.27):                              # the frame: two channels across under the box on rubber feet
        dark.append(s.rbox((0.07, 0.50, 0.024), (x, mouth.y, floor + 0.04 + 0.010), r=0.004, seg=1))
    bolts = [(x, mouth.y + BOX.y + 0.008, top) for x in (-0.30, -0.15, 0.0, 0.15, 0.30)]
    bolts += [(sx * (BOX.x + 0.004), mouth.y + dy, top) for sx in (-1, 1) for dy in (-0.14, 0.0, 0.14)]
    bolts += [(x, mouth.y - BOX.y - 0.008, top) for x in (-0.30, 0.30)]
    steel += hexes(bolts, "Z", 0.0085, 0.0045)
    return paint, dark, steel


def bearings(mouth):
    """Square flange bearings on the driver's side of the box: the cast housing, its seal, the keyed shaft's end, four bolts
    and a grease nipple each: (cast, dark, steel, chrome)."""
    cast, dark, steel, chrome = [], [], [], []
    x = -BOX.x
    for c in axes(mouth):
        cast.append(s.rbox((0.014, 0.118, 0.118), (x - 0.006, c.y, c.z), r=0.012, seg=2))
        cast.append(s.rcyl(0.044, 0.024, (x - 0.022, c.y, c.z), axis="X", seg=24, r=0.006, bevel_seg=2))
        dark.append(s.rcyl(0.031, 0.006, (x - 0.0335, c.y, c.z), axis="X", seg=24, r=0.001, bevel_seg=1))
        end = s.rcyl(0.019, 0.020, (x - 0.030, c.y, c.z), axis="X", seg=20, r=0.002, bevel_seg=1)
        steel.append(s.boolean(end, s.rbox((0.03, 0.006, 0.008), (x - 0.035, c.y, c.z + 0.018), r=0.0, seg=1)))
        steel += hexes([(x - 0.013, c.y + a * 0.045, c.z + b * 0.045) for a in (-1, 1) for b in (-1, 1)], "-X", 0.008, 0.006)
        at = Vector((x - 0.022, c.y, c.z + 0.042))
        chrome += [s.rcyl(0.0035, 0.012, tuple(at + Vector((0, 0, 0.005))), seg=8, r=0.0008, bevel_seg=1), s.ball(0.0038, tuple(at + Vector((0, 0, 0.013))), seg=8)]
    return cast, dark, steel, chrome


GEAR_Y, GEAR_Z = 0.112, -0.205         # the gearbox's middle from the mouth's (behind the engine's third level's flywheel)
MOTOR_X = (0.540, 0.850)               # the motor on the gearbox's end, behind the battery


def drive(mouth, floor):
    """The door side: the timing-gear cover over both shafts' ends, the ribbed gearbox, the motor with its fins, terminal
    box and fan cowl: (cast, gearbox, motor, dark, steel, chrome)."""
    cast, gearbox, dark, steel, chrome = [], [], [], [], []
    back, front = axes(mouth)
    x0 = BOX.x
    # the timing gears' cover: a pan with a round end over each shaft, a flange with bolts round it
    def pan(r, a, b, bevel):
        o = [(back.y + r * math.cos(math.radians(t)), back.z + r * math.sin(math.radians(t))) for t in range(-90, 91, 15)]
        o += [(front.y + r * math.cos(math.radians(t)), front.z + r * math.sin(math.radians(t))) for t in range(90, 271, 15)]
        return slab(o, a, b, r=bevel)
    cast += [pan(0.079, x0 - 0.002, x0 + 0.010, 0.002), pan(0.064, x0, x0 + COVER_X, 0.006)]
    for c in (back, front):
        cast.append(s.rcyl(0.034, 0.010, (x0 + COVER_X + 0.002, c.y, c.z), axis="X", seg=20, r=0.003, bevel_seg=1))
    ring = [(c.y + 0.0715 * math.cos(math.radians(t)), c.z + 0.0715 * math.sin(math.radians(t)))
            for c, ts in ((back, (-75, -38, 0, 38, 75)), (front, (105, 142, 180, 218, 255))) for t in ts]
    steel += hexes([(x0 + 0.009, y, z) for y, z in ring], "X", 0.0055, 0.004, washer=False)
    # the gearbox: a cast body with ribs, an inspection cover, an eye bolt, a breather, a drain
    gy, gz = mouth.y + GEAR_Y, mouth.z + GEAR_Z
    gx0, gx1 = x0 + COVER_X - 0.006, MOTOR_X[0]
    gx = (gx0 + gx1) / 2
    gearbox.append(s.rbox((gx1 - gx0, 0.160, 0.190), (gx, gy, gz), r=0.018, seg=3))
    for k in range(4):
        x = gx0 + 0.030 + 0.031 * k
        gearbox.append(s.rbox((0.006, 0.176, 0.150), (x, gy, gz - 0.012), r=0.003, seg=1))
    gearbox.append(s.rbox((gx1 - gx0 - 0.016, 0.186, 0.020), (gx, gy, floor + 0.048), r=0.004, seg=1))      # its feet
    steel += hexes([(x, gy + dy, floor + 0.057) for x in (gx0 + 0.022, gx1 - 0.022) for dy in (-0.086,)], "Z", 0.006, 0.005)
    topz = gz + 0.095
    gearbox.append(s.rbox((0.100, 0.096, 0.010), (gx - 0.004, gy + 0.018, topz + 0.003), r=0.003, seg=1))
    steel += hexes([(gx - 0.004 + a * 0.040, gy + 0.018 + b * 0.038, topz + 0.007) for a in (-1, 1) for b in (-1, 1)], "Z", 0.005, 0.004, washer=False)
    eye = s.place(car.torus(0.013, 0.0035, 16, 6), rot=(math.pi / 2, 0, 0))
    steel += [s.place(eye, (gx - 0.004, gy + 0.018, topz + 0.024)), s.rcyl(0.008, 0.010, (gx - 0.004, gy + 0.018, topz + 0.010), seg=10, r=0.002, bevel_seg=1)]
    # the oil's fitting for the radiator's hose, a brass-bright union
    chrome += [s.rcyl(0.012, 0.020, (OIL_IN.x, mouth.y + OIL_IN.y, topz + 0.008), seg=6, r=0.0015, bevel_seg=1)]
    chrome += [s.rcyl(0.010, 0.006, (gx0 + 0.055, gy - 0.081, gz - 0.055), axis="Y", seg=6, r=0.001, bevel_seg=1)]
    unit = electric_motor(MOTOR_X[1] - gx1, gz + 0.004 - floor - 0.038)
    unit = [[s.place(m, (gx1, gy + 0.006, gz + 0.004)) for m in bms] for bms in unit]
    return cast, gearbox, unit[0], dark + unit[1], steel + unit[2], chrome + unit[3]


def electric_motor(length, drop):
    """A flanged electric motor along +x from its flange at the origin, its feet `drop` below its axis: cooling fins along
    it, the terminal box on top with its cable's gland to +y, the fan's cowl and grille at the far end, the rating plate:
    (body, dark, steel, chrome)."""
    body, dark, steel, chrome = [], [], [], []
    r, m0, m1 = 0.066, 0.022, length
    body.append(s.rcyl(0.083, 0.014, (0.006, 0, 0), axis="X", seg=28, r=0.003, bevel_seg=1))
    steel += hexes([(0.012, 0.074 * math.cos(t), 0.074 * math.sin(t)) for t in [math.radians(45 + 90 * k) for k in range(4)]], "X", 0.006, 0.006, washer=False)
    body.append(s.rcyl(0.074, 0.022, (m0 + 0.008, 0, 0), axis="X", seg=28, r=0.005, bevel_seg=1))
    body.append(s.rcyl(r, m1 - m0 - 0.05, ((m0 + m1) / 2 - 0.02, 0, 0), axis="X", seg=28, r=0.0))
    f0, f1 = m0 + 0.016, m1 - 0.074
    for k in range(32):                                  # the fins: none under the terminal box and the feet
        t = 2 * math.pi * k / 32
        if abs(math.degrees(t) - 90) < 26 or abs(math.degrees(t) - 270) < 14:
            continue
        body.append(s.place(s.rbox((f1 - f0, 0.012, 0.0036), ((f0 + f1) / 2, r + 0.004, 0), r=0.0, seg=1), rot=(t, 0, 0)))
    body.append(s.rcyl(0.074, 0.016, (f1 + 0.006, 0, 0), axis="X", seg=28, r=0.004, bevel_seg=1))
    cowl = s.rcyl(0.077, 0.062, (m1 - 0.031, 0, 0), axis="X", seg=28, r=0.012, bevel_seg=3)
    dark.append(s.boolean(cowl, s.rcyl(0.050, 0.030, (m1, 0, 0), axis="X", seg=28, r=0.0)))
    for rr in (0.018, 0.034):
        steel.append(s.place(car.torus(rr, 0.0018, 20, 4), (m1 - 0.004, 0, 0), rot=(0, math.pi / 2, 0)))
    for k in range(3):
        steel.append(s.place(s.rcyl(0.0018, 0.102, seg=5, r=0.0), (m1 - 0.004, 0, 0), rot=(math.radians(60 * k), 0, 0)))
    steel.append(s.rcyl(0.010, 0.012, (m1 - 0.006, 0, 0), axis="X", seg=12, r=0.002, bevel_seg=1))
    for x in (f0 + 0.03, f1 - 0.03):
        body.append(s.rbox((0.030, 0.130, drop - 0.050), (x, 0, -(drop + 0.050) / 2), r=0.004, seg=1, taper=(1, 0.6)))
    tx, tz = f0 + 0.065, r + 0.026
    dark.append(s.rbox((0.092, 0.080, 0.044), (tx, 0, tz), r=0.006, seg=1))
    dark.append(s.rbox((0.098, 0.086, 0.010), (tx, 0, tz + 0.024), r=0.004, seg=2))
    chrome += [s.rcyl(0.0045, 0.004, (tx + a * 0.040, b * 0.034, tz + 0.030), seg=8, r=0.0) for a in (-1, 1) for b in (-1, 1)]
    chrome.append(s.rcyl(0.011, 0.014, (tx - 0.02, 0.044, tz), axis="Y", seg=6, r=0.0015, bevel_seg=1))
    chrome.append(s.place(s.rbox((0.052, 0.0025, 0.026), (f1 - 0.065, -r - 0.0100, 0.0), r=0.0, seg=1), rot=(math.radians(-32), 0, 0)))
    return body, dark, steel, chrome


def gland(flange_x, way=1):
    """Where a motor's cable leaves its terminal box (x, y and z from its axis), the flange at flange_x."""
    return Vector((flange_x + way * (0.022 + 0.016 + 0.065 - 0.02), 0.048, 0.092))


OIL_IN = Vector((0.505, 0.055))        # the gearbox's oil inlet (from the mouth's middle), where the radiator's hose comes
BOX_AT = Vector((-0.535, 0.145))       # the control box's middle on the driver's side (clear of the second motor and the bottle)


def controls(mouth, floor):
    """The control box on its post: a sloped lid to whoever stands at the bumper, the emergency stop's red-on-yellow in
    the van's colours (a black mushroom on a yellow plate), a run lamp's bezel, a key switch, a warning triangle:
    (dark, hazard, steel, chrome)."""
    dark, hazard, steel, chrome = [], [], [], []
    cx, cy = mouth.x + BOX_AT.x, mouth.y + BOX_AT.y
    z0, zf, zb = floor + 0.215, floor + 0.300, floor + 0.350  # the body's bottom, its lid's front and back edges
    d = 0.055
    case = car.prism([(cy - d, z0), (cy + d, z0), (cy + d, zb), (cy - d, zf)], "X", cx - 0.066, cx + 0.066, r=0.007, seg=2)
    dark.append(case)
    steel.append(s.rbox((0.036, 0.036, z0 - floor - 0.030), (cx, cy + 0.012, (z0 + floor + 0.038) / 2), r=0.004, seg=1))
    steel.append(s.rbox((0.090, 0.080, 0.008), (cx, cy + 0.012, floor + 0.043), r=0.002, seg=1))
    steel += hexes([(cx + a * 0.034, cy + 0.012 + b * 0.029, floor + 0.047) for a in (-1, 1) for b in (-1, 1)], "Z", 0.0055, 0.004, washer=False)
    tilt = math.atan2(zb - zf, 2 * d)
    mid = Vector((cx, cy, (zf + zb) / 2))
    up = Vector((0, -math.sin(tilt), math.cos(tilt)))
    along = Vector((0, math.cos(tilt), math.sin(tilt)))
    def on(u, v, h=0.0):
        return mid + Vector((u, 0, 0)) + along * v + up * h
    def stand(bm, u, v, h):
        return s.place(bm, tuple(on(u, v, h)), rot=(tilt, 0, 0))
    hazard.append(stand(s.rcyl(0.027, 0.003, seg=24, r=0.0008, bevel_seg=1), -0.030, 0.014, 0.001))
    chrome.append(stand(s.rcyl(0.013, 0.010, seg=16, r=0.002, bevel_seg=1), -0.030, 0.014, 0.006))
    dark.append(stand(s.lathe([(0.0, 0.010), (0.013, 0.010), (0.020, 0.014), (0.021, 0.018), (0.018, 0.023), (0.010, 0.0255), (0.0, 0.026)], seg=20), -0.030, 0.014, 0.0))
    for u, v in ((0.018, 0.028), (0.046, 0.028)):         # the key switch and the lamp's bezel
        chrome.append(stand(s.rcyl(0.010, 0.006, seg=16, r=0.0015, bevel_seg=1), u, v, 0.002))
    dark.append(stand(s.rcyl(0.0065, 0.004, seg=12, r=0.001, bevel_seg=1), 0.046, 0.028, 0.005))
    steel.append(stand(s.rbox((0.003, 0.014, 0.012), r=0.001, seg=1), 0.018, 0.028, 0.009))
    tri = slab([(-0.021, 0.0), (0.021, 0.0), (0.0, 0.036)], 0.0, 0.0016)         # the triangle, then its inner sign
    for v in tri.verts:
        v.co = Vector((v.co.y, v.co.z, v.co.x))
    hazard.append(stand(tri, 0.032, -0.034, 0.0002))
    dark.append(stand(s.rbox((0.0032, 0.013, 0.001), r=0.0, seg=1), 0.032, -0.0175, 0.0018))
    dark.append(stand(s.rcyl(0.002, 0.001, seg=8, r=0.0), 0.032, -0.0275, 0.0018))
    chrome += [stand(s.rcyl(0.0035, 0.003, seg=8, r=0.0008, bevel_seg=1), a * 0.058, b * 0.050, 0.0) for a in (-1, 1) for b in (-1, 1)]
    chrome.append(s.rcyl(0.011, 0.014, (cx + 0.02, cy + d + 0.004, z0 + 0.03), axis="Y", seg=6, r=0.0015, bevel_seg=1))
    return dark, hazard, steel, chrome


def plumbing(mouth, floor):
    """The radiator's hoses to the gearbox's oil (in over the top, back round behind the box), the corrugated conduit from
    the motor's terminals behind the box to the controls: (dark, chrome)."""
    dark, chrome = [], []
    y = mouth.y
    topz = mouth.z + GEAR_Z + 0.095
    feed = [Vector((0.45, y - 0.255, 0.86)), Vector((0.505, y - 0.215, 0.885)), Vector((0.520, y - 0.06, 0.895)),
            Vector((OIL_IN.x, y + OIL_IN.y - 0.004, topz + 0.050)), Vector((OIL_IN.x, y + OIL_IN.y, topz + 0.012))]
    dark.append(s.tube(feed, 0.016, res=2, segments_per=5))
    chrome += clamp(feed[0].lerp(feed[1], 0.22), feed[1] - feed[0], 0.016) + clamp(feed[-1] + Vector((0, 0, 0.013)), (0, 0, 1), 0.016)
    back = y + BOX.y + 0.032
    drain = [Vector((-0.45, y - 0.255, 0.640)), Vector((-0.435, y - 0.10, 0.635)), Vector((-0.430, y + 0.17, 0.635)), Vector((-0.36, back, 0.638)),
             Vector((0.0, back, 0.640)), Vector((0.36, back, 0.642)), Vector((0.43, back - 0.02, 0.660)), Vector((0.44, y + GEAR_Y + 0.070, 0.665))]
    dark.append(s.tube(drain, 0.015, res=1, segments_per=3))
    chrome += clamp(drain[0].lerp(drain[1], 0.1), drain[1] - drain[0], 0.015)
    # the conduit: ribbed, clipped to the box's back
    out = gland(MOTOR_X[0]) + Vector((0, y + GEAR_Y + 0.006, mouth.z + GEAR_Z + 0.004))
    tx, tz = out.x, out.z
    line = [out, Vector((tx - 0.01, back - 0.020, tz)), Vector((tx - 0.10, back - 0.004, tz - 0.02)), Vector((0.36, back - 0.010, 0.790)),
            Vector((0.0, back - 0.012, 0.785)), Vector((-0.36, back - 0.010, 0.790)), Vector((BOX_AT.x + 0.03, back - 0.004, floor + 0.245)),
            Vector((BOX_AT.x + 0.02, y + BOX_AT.y + 0.058, floor + 0.245))]
    dark.append(s.tube(line, 0.0095, res=1, segments_per=4))
    for x in (-0.25, 0.0, 0.25):
        chrome.append(s.rbox((0.014, 0.026, 0.024), (x, back - 0.018, 0.787), r=0.005, seg=1))
    return dark, chrome


def build(mouth, floor):
    """The whole machine for a mouth's middle and the bay floor plate's underside: (finished parts, meshes for DarkBay)."""
    paint, black, steel = hopper(mouth, floor)
    comb, comb_bolts = fingers(mouth)
    cast, seal, b_steel, b_chrome = bearings(mouth)
    d_cast, gearbox, motor, d_dark, d_steel, d_chrome = drive(mouth, floor)
    c_dark, c_hazard, c_steel, c_chrome = controls(mouth, floor)
    bay, p_chrome = plumbing(mouth, floor)
    hazard = list(c_hazard)
    slants = []
    for a, b in ((-0.275, -0.045), (0.045, 0.275)):      # the hazard plates on the rim's front, the bonnet's catch between them
        plate, black_on = stripes(a, b, mouth.y - RIM.y + 0.016, mouth.y - BOX.y + WALL - 0.014, mouth.z - 0.0015, 7)
        hazard.append(plate)
        slants += black_on
    objs = [s.part("CabPaintBayHopper", paint + gearbox),
            s.part("AccentHopper", black + cast + comb + d_cast),
            s.part("CabPanelBayMotor", motor),
            s.part("DarkBayShredder", seal + d_dark + c_dark + slants),
            s.part("CabSteelBayShredder", steel + comb_bolts + b_steel + d_steel + c_steel),
            s.part("CabChromeBayShredder", b_chrome + d_chrome + c_chrome + p_chrome),
            s.part("CabHazardBayShredder", hazard)]
    for side, centre, n in zip((1, -1), axes(mouth), (1, 2)):
        objs += drum(centre, side, n)
    return objs, bay
