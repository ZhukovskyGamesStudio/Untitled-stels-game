"""The minibus's sheet metal: the body and its doors as pressed panels, each one sheet with its window's hole, its recessed blanks, the raised
line along the belt and the rain gutter; laid out square in van.py's measures, painted in metres (FIELDS), then bent by van.form()."""
import math

import bmesh
from mathutils import Vector as V

import car
import shapes as s
import van
from van import (ARCH_R, BAY, BELT_Z, B_PILLAR, CEIL_Z, COWL_Y, DOOR_TOP, FRONT_DOOR, FRONT_Y, HALF_W, NOSE_Y, PANES, REAR_POST, REAR_Y, ROOF_IN, ROOF_Z,
                 SCREEN_BASE, SCREEN_TOP, SILL_Z, SKIN, SLIDE, TAIL_Y, WIN_TOP, arch, arch_angle, rounded, screen_y)

# the blind sheet's pressed blanks, along the van: where a passenger van has its windows
BLANKS = {-1: [(1.98, 2.68), (2.78, 3.42)], 1: [(0.50, 1.44), (1.56, 2.48), (2.60, 3.42)]}
BLANK_Z = 1.31, 1.95
BELT = 1.187, 0.040, 0.0075      # the raised line under the windows: its middle, its height, how far it stands out
SILLS = 0.475, 0.795             # the recessed field of the lower body
RAIL = SLIDE[1] + 0.03, SLIDE[1] + 1.13, 1.205      # the sliding door's rail: from, to, its height
HOLE_Z = BELT_Z + 0.004, WIN_TOP - 0.040            # the windows' holes
CORNER = 0.055                   # their corners
FILLER = (0.47, 0.63), (0.895, 1.035)               # the fuel filler's flap on the driver's side
GAP = 0.006                      # between two panels
POCKET = 1.010, (0.738, 0.938), 0.050               # the lamps' pocket in the nose: half its width, its height, its depth
ARCH_HALF = math.sqrt(ARCH_R ** 2 - 0.04 ** 2)
LID_FRONT = -2.755, 0.95            # the bonnet's underside runs from here to its hinge
# the bonnet's face: one long curve from the front's edge up to the cowl under the windscreen (y, z)
BONNET = [(-2.742, 0.940), (-2.715, 0.975), (-2.67, 1.002), (-2.60, 1.028), (-2.45, 1.067), (-2.25, 1.107), (-2.08, 1.134), (SCREEN_BASE[0], SCREEN_BASE[1])]
# where the crew cut the body through to lengthen it and welded it up again, staggered as a welder does: which side, how far back
SEAMS = [(-1, 1.925), (1, 1.515)]
# what the crew sprayed on the door side: the picture (prints.py), its middle (y, z), its size
PAINTED = [("raccoon", (2.020, 1.628), (0.780, 0.731)), ("tally", (2.130, 1.098), (1.060, 0.1445))]


def box(y0, y1, z0, z1, r=0.05, seg=6):
    return rounded([(y0, z0), (y1, z0), (y1, z1), (y0, z1)], r, seg)


def drafted(outline, axis, at, deep, slope, way, over=0.03):
    """A pressing's cutter: the outline at the sheet's face (`at`), narrowed by `slope` at its bottom `deep` in; `way` is where the face looks (±1)."""
    bm = bmesh.new()
    small = van.inset(outline, slope)
    rings = []
    for pts, a in ((outline, at + way * over), (outline, at + way * 0.0), (small, at - way * deep)):
        rings.append([bm.verts.new({"X": (a, u, w), "Y": (u, a, w)}[axis]) for u, w in pts])
    n = len(outline)
    for lo, hi in zip(rings, rings[1:]):
        for k in range(n):
            bm.faces.new((lo[k], lo[(k + 1) % n], hi[(k + 1) % n], hi[k]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def raised(a0, a1, z, high, proud, sign, at=HALF_W, end=0.03, sunk=0.01):
    """A line pressed outwards along a side, its section a low trapeze, its ends sloping into the sheet (end=0: running through to the panel's edge)."""
    bm = bmesh.new()
    rows = []
    for o, h, e in ((-sunk, high / 2 + sunk * 0.6, 0), (0, high / 2, 0), (proud * 0.72, high * 0.33, end * 0.6), (proud, high * 0.16, end)):
        rows.append([bm.verts.new((sign * (at + o), y, zz)) for y, zz in ((a0 + e, z - h), (a1 - e, z - h), (a1 - e, z + h), (a0 + e, z + h))])
    for lo, hi in zip(rows, rows[1:]):
        for k in range(4):
            bm.faces.new((lo[k], lo[(k + 1) % 4], hi[(k + 1) % 4], hi[k]))
    bm.faces.new(rows[0])
    bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def sheet(sign, profile, holes=(), blanks=(), fields=()):
    """A side panel: the outline, its windows cut out, its blanks and its sill's field pressed in."""
    a0, a1 = van.side_x(sign)
    bm = car.prism(profile, "X", a0, a1, r=0.004, seg=2)
    for h in holes:
        bm = s.boolean(bm, car.prism(h, "X", a0 - 0.05, a1 + 0.05, r=0.0))
    for h in blanks:
        bm = s.boolean(bm, drafted(h, "X", sign * HALF_W, 0.012, 0.016, sign))
    for h in fields:
        bm = s.boolean(bm, drafted(h, "X", sign * HALF_W, 0.009, 0.012, sign))
    return bm


def pressed(bm, *lines):
    """A sheet with its raised lines made one with it: laid on top, they would share their place of the paint's sheet with what is under them."""
    for line in lines:
        bm = s.boolean(bm, line, op="UNION")
    return bm


def sides():
    """Behind the cab's doors (the driver's side: three windows, two blanks) and behind the sliding door (blanks only); the B-pillars; the rear
    corners the rear doors shut against; the rain gutter over them all."""
    parts = []
    t0 = arch_angle(REAR_Y, REAR_Y - ARCH_HALF, SILL_Z)
    t1 = arch_angle(REAR_Y, REAR_Y + ARCH_HALF, SILL_Z)
    back = TAIL_Y - 0.085                                        # (into the corner post's round)
    for sign, start in ((-1, B_PILLAR[1] - 0.004), (1, SLIDE[1] + GAP)):
        profile = [(start, SILL_Z), (REAR_Y - ARCH_HALF, SILL_Z)] + arch(REAR_Y, t0, t1, 20)
        profile += [(back, SILL_Z), (back, WIN_TOP + 0.01), (start, WIN_TOP + 0.01)]
        holes = [box(y0 - 0.002, y1 + 0.002, *HOLE_Z, CORNER) for y0, y1 in PANES[sign]]
        blanks = [box(y0, y1, *BLANK_Z, 0.075, 7) for y0, y1 in BLANKS[sign]]
        fields = [box(start + 0.05, REAR_Y - ARCH_R - 0.085, *SILLS, 0.03, 4), box(REAR_Y + ARCH_R + 0.085, TAIL_Y - 0.20, *SILLS, 0.03, 4)]
        panel = sheet(sign, profile, holes, blanks, fields)
        if sign < 0:                                             # the fuel filler's flap: its gap cut round it
            a0, a1 = van.side_x(sign)
            ring = s.boolean(car.prism(box(*FILLER[0], *FILLER[1], 0.022), "X", a0 - 0.02, a0 + 0.007, r=0.0),
                             car.prism(van.inset(box(*FILLER[0], *FILLER[1], 0.022), 0.0035), "X", a0 - 0.05, a0 + 0.05, r=0.0))
            panel = s.boolean(panel, ring)
        belt = (start + 0.002, TAIL_Y - 0.17) if sign < 0 else (RAIL[1] + 0.05, TAIL_Y - 0.17)
        round_ = [(HALF_W - 0.047 + 0.05 * math.cos(t), y + 0.05 * math.sin(t)) for y, t0 in ((TAIL_Y - 0.05, 90), (TAIL_Y - 0.09, 0))
                  for t in [math.radians(t0 - 18 * k) for k in range(6)]]       # (round outside; square where the door shuts against it)
        post = car.prism([(sign * x, y) for x, y in [(REAR_POST, TAIL_Y)] + round_ + [(REAR_POST, TAIL_Y - 0.14)]], "Z", SILL_Z - 0.01, WIN_TOP + 0.01, r=0.004, seg=2)
        parts.append(pressed(panel, raised(*belt, *BELT, sign, end=0.03), post))
    for sign in (-1, 1):
        y0, y1 = B_PILLAR
        pillar = s.rbox((SKIN, y1 - y0, WIN_TOP + 0.02 - SILL_Z), (sign * (HALF_W - SKIN / 2), (y0 + y1) / 2, (SILL_Z + WIN_TOP) / 2), r=0.004, seg=2)
        parts.append(pillar)
    return parts


def pillars():
    """The pillars along the windscreen."""
    parts = []
    for sign in (-1, 1):
        a_base = V((sign * (HALF_W - 0.044), SCREEN_BASE[0] + 0.025, SCREEN_BASE[1] + 0.01))
        a_top = V((sign * (HALF_W - 0.052), SCREEN_TOP[0] + 0.045, WIN_TOP + 0.02))
        run = (a_top - a_base).normalized()             # (both ends buried: in the cowl, in the roof's corner)
        parts.append(s.tube([a_base - run * 0.07, a_base + run * 0.02, a_top, a_top + run * 0.05], 0.040, res=3, smooth=False))
    return parts


def gutter():
    """The rain gutter: a folded lip standing off the side under the high roof, from the windscreen's corner to the tail; none over the sliding door."""
    parts = []
    for sign, ya, yb in ((-1, SCREEN_TOP[0] + 0.05, TAIL_Y - 0.05), (1, SCREEN_TOP[0] + 0.05, SLIDE[0] - 0.012), (1, SLIDE[1] + 0.015, TAIL_Y - 0.05)):
        z, x = WIN_TOP + 0.020, HALF_W
        profile = [(x - 0.01, z - 0.004), (x + 0.013, z - 0.004), (x + 0.0175, z + 0.001), (x + 0.0175, z + 0.0135), (x + 0.0145, z + 0.0135),
                   (x + 0.0135, z + 0.0045), (x - 0.01, z + 0.006)]
        parts.append(car.prism([(sign * a, b) for a, b in profile], "Y", ya, yb, r=0.0))
    return parts


def roof():
    """The roof grown out of the walls: no step over the windows, its long and front edges one broad curve (the rest of the roundness — the crown,
    the brow over the windscreen, the walls leaning in — is van.form()'s), hollow inside down to the headliner, the hatch's and the high doors'
    openings cut through; three broad pressed ribs along each side."""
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
    # the sliding and the rear doors go up into it
    high, mid = DOOR_TOP - WIN_TOP + 0.12, (DOOR_TOP + WIN_TOP) / 2 - 0.05
    shell = s.boolean(shell, s.rbox((0.4, SLIDE[1] - SLIDE[0] + 0.01, high), (HALF_W, sum(SLIDE) / 2, mid), r=0.0, seg=1))
    shell = s.boolean(shell, s.rbox((2 * REAR_POST, 0.4, high), (0, TAIL_Y, mid), r=0.0, seg=1))
    for sign, ya, yb in ((-1, -0.80, TAIL_Y - 0.24), (1, SLIDE[1] + 0.14, TAIL_Y - 0.24)):
        for z in (2.160, 2.290, 2.420):
            shell = pressed(shell, raised(ya, yb, z, 0.085, 0.011, sign, end=0.05))
    return [shell]


def nose_wedge():
    """The bonnet and the front wings in one: a wedge from the bumper up to the windscreen's foot, the front wheel's
    arch cut out of its sides."""
    t0 = arch_angle(FRONT_Y, COWL_Y, 0.36 + math.sqrt(ARCH_R ** 2 - (COWL_Y - FRONT_Y) ** 2))
    t1 = arch_angle(FRONT_Y, FRONT_Y - math.sqrt(ARCH_R ** 2 - 0.04 ** 2), SILL_Z)
    # the front's edge rolls over into the bonnet, the bonnet rises in one long curve to the cowl under the windscreen
    profile = [(NOSE_Y, SILL_Z), (NOSE_Y, 0.90), *BONNET, (COWL_Y, SCREEN_BASE[1] + 0.01)]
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
    n = V((0, -math.sin(th), math.cos(th)))
    centre = V((0, (y0 + y1) / 2, (z0 + z1) / 2)) + n * 0.3
    slab = s.rbox((2 * HALF_W + 0.3, 1.6, 0.6), tuple(centre), r=0.0, seg=1, rot=(th, 0, 0))
    # (the bonnet ends before the cowl under the windscreen: that stays with the wings)
    return s.boolean(slab, s.rbox((3, 1, 2), (0, SCREEN_BASE[0] - 0.006 + 0.5, 1.2), r=0.0, seg=1))


def nose():
    """The wings and the front panel: the engine bay open under the bonnet, the lamps' and the grille's pocket sunk into its face."""
    half, (z0, z1), deep = POCKET
    shell = s.boolean(nose_wedge(), lid_slab())
    (y0, y1), floor = BAY
    shell = s.boolean(shell, s.rbox((2 * HALF_W - 0.09, y1 - y0, 0.9), (0, (y0 + y1) / 2, floor + 0.45), r=0.0, seg=1))
    pocket = drafted(rounded([(-half, z0), (half, z0), (half, z1), (-half, z1)], 0.045, 6), "Y", NOSE_Y, deep, 0.007, -1)
    return [s.boolean(shell, pocket)]


def front_door(sign):
    y0, y1 = FRONT_DOOR
    t0 = arch_angle(FRONT_Y, FRONT_Y + ARCH_HALF, SILL_Z)
    z_front = 0.36 + math.sqrt(ARCH_R ** 2 - (y0 - FRONT_Y) ** 2)
    t1 = arch_angle(FRONT_Y, y0, z_front)
    lean = lambda z, by: screen_y(z) + by
    top = WIN_TOP - 0.008
    profile = [(y1, SILL_Z), (FRONT_Y + ARCH_HALF, SILL_Z)] + arch(FRONT_Y, t0, t1, 16)
    profile += [(y0, BELT_Z - 0.02), (lean(BELT_Z, 0.062), BELT_Z + 0.006), (lean(top, 0.066), top), (y1, top)]
    a, b = HOLE_Z
    hole = rounded([(lean(a, 0.108), a), (y1 - 0.046, a), (y1 - 0.046, b), (lean(b, 0.108), b)], 0.045, 6)
    return [pressed(sheet(sign, profile, [hole]), raised(y0 + 0.022, y1 - 0.001, *BELT, sign, end=0.0))]


def slide_door():
    y0, y1 = SLIDE
    profile = [(y0, SILL_Z), (y1, SILL_Z), (y1, DOOR_TOP), (y0, DOOR_TOP)]
    bm = sheet(1, profile, [box(y0 + 0.046, y1 - 0.046, *HOLE_Z, CORNER)], [], [box(y0 + 0.05, y1 - 0.05, *SILLS, 0.03, 4)])
    return [pressed(bm, raised(y0 + 0.001, y1 - 0.001, *BELT, 1, end=0.0), *[raised(y0 + 0.05, y1 - 0.05, z, 0.085, 0.009, 1, end=0.04) for z in (2.160, 2.290)])]


def rear_door(sign):
    """A rear leaf: its window over a shallow field for the number, a long one below; the raised line of the sides going on round the tail."""
    w = REAR_POST - 0.005
    x0, x1 = sorted((sign * 0.003, sign * w))
    bm = car.prism([(x0, SILL_Z + 0.02), (x1, SILL_Z + 0.02), (x1, DOOR_TOP), (x0, DOOR_TOP)], "Y", TAIL_Y - SKIN, TAIL_Y, r=0.004, seg=2)
    a, b = sorted((sign * 0.058, sign * (w - 0.058)))
    bm = s.boolean(bm, car.prism(box(a, b, 1.302, WIN_TOP - 0.070, CORNER), "Y", TAIL_Y - 0.1, TAIL_Y + 0.05, r=0.0))
    a, b = sorted((sign * 0.085, sign * (w - 0.10)))
    bm = s.boolean(bm, drafted(box(a, b, 0.50, 0.81, 0.04, 5), "Y", TAIL_Y, 0.010, 0.013, 1))
    bm = s.boolean(bm, drafted(box(a, b, 2.06, 2.36, 0.05, 5), "Y", TAIL_Y, 0.010, 0.013, 1))
    bead = raised(a - 0.03, b + 0.03, 1.225, 0.034, 0.007, 1, at=TAIL_Y, end=0.02)
    for v in bead.verts:                                          # (laid for a side: turned to face the tail)
        v.co = V((v.co.y, v.co.x, v.co.z))
    bmesh.ops.recalc_face_normals(bead, faces=bead.faces)
    return [pressed(bm, bead)]


def bonnet():
    """The bonnet: the nose's top, its front lip folded down with it; under it its frame, behind the lamps' pocket, and the latch's striker."""
    lid = s.boolean(nose_wedge(), lid_slab(), op="INTERSECT")
    bmesh.ops.translate(lid, vec=V((0, 0, 0.003)), verts=lid.verts)
    th, parts = math.atan(lid_slope()), [lid]
    bar = lambda size, x, y, down, r=0.006: parts.append(s.rbox(size, (x, y, lid_under(y) - down), r=r, seg=1, rot=(th, 0, 0)))
    for x in (-0.86, -0.56, 0.56, 0.86):
        bar((0.04, 0.62, 0.03), x, -2.34, 0.013)
    for x in (-0.675, 0.675):                                     # (none in the middle: the shredder's funnel and its upgrades stand close under it)
        bar((0.45, 0.05, 0.026), x, -2.655, 0.011)
    bar((0.05, 0.030, 0.05), 0, -2.668, 0.03)
    return parts


# --------------------------------------------------------------------------- the paint's sheet

SHEET = 7.10                                # metres a side (4096 px: 577 a metre)
LOW, ROW = 0.355, 2.365                      # the height a side's field begins at, its height
INNER = 5.86, 2 * ROW + 0.06                # the sheet's own green for what nobody sees
JAMB = (5.95, 6.35), 0.30                   # the sheet's patch of old grease, a square: the doors' edges and their frames', deep in the seams. (The
#                                             cabin's lamps cast no shadows: an edge as green as the panel shone gold through the shut seam.)
# a field: the sheet's metres from the body's own (along or across, up)
FIELDS = {
    "driver": lambda p: (p.y + 2.85, p.z - LOW),
    "door": lambda p: (p.y + 2.85, p.z - LOW + ROW),
    "front": lambda p: (p.x + 1.215, p.z - LOW + 2 * ROW),
    "rear": lambda p: (p.x + 1.215 + 2.43, p.z - LOW + 2 * ROW),
    "lid": lambda p: (p.y + 2.79 + 4.87, p.x + 1.185 + 2 * ROW),
    "roof": lambda p: (6.565 + 0.215 * (p.x + 1.19), 1.38 * (p.y + 1.42)),
    "inner": lambda p: (INNER[0] + 0.13 * abs(p.x + p.y + 1.3), INNER[1] + 0.4 * p.z)}


def field_of(n, c):
    """Which field a face lies on, by where it looks and where it is, the van standing square."""
    if c.y < COWL_Y + 0.02 and n.z > 0.45 and c.z > 0.9:
        return "lid"
    if n.z > 0.74 and c.z > 2.2:
        return "roof"
    if n.y < -0.35 and abs(c.x) > 1.0 and BELT_Z < c.z < WIN_TOP and c.y < screen_y(c.z) + 0.035:      # the windscreen's pillars
        return "front"
    if abs(c.x) < HALF_W - SKIN - 0.006 or abs(c.x) < 1.0:       # the front, the tail, the roof's brow; what looks inwards
        if n.y > 0.5 and c.y > TAIL_Y - 0.02 or n.y > 0.5 and c.z > ROOF_Z - 0.3 and c.y > 3.0:
            return "rear"
        if n.y < -0.35 and (c.y < NOSE_Y + 0.07 or c.z > WIN_TOP - 0.02 and c.y < 0):
            return "front"
        return "inner"
    if n.y > 0.72 and c.y > TAIL_Y - 0.09:
        return "rear"
    if n.y < -0.72 and c.y < NOSE_Y + 0.09:
        return "front"
    if n.x * c.x < -0.3 * abs(c.x):
        return "inner"
    return "driver" if c.x < 0 else "door"


def in_seam(f, k, n, c, faces):
    """Whether a face is the edge of a door or of its frame: it runs inwards from the sides or the tail for more than a fold's width."""
    if c.y < SCREEN_BASE[0] - 0.01 or k == "roof" and c.z > 2.5 or k != "roof" and faces > 0.30:      # (the nose: the bonnet's edges show when it is up)
        return False
    if n.y > 0.8 and abs(c.y - COWL_Y) < 0.012 or n.z < -0.9 and abs(c.z - WIN_TOP) < 0.012:
        return True                                               # (the cab doors' frames: one face from side to side, its middle near no door)
    for across, near in (([w.co.x for w in f.verts], abs(n.x) < 0.4 and abs(c.x) > HALF_W - 0.10), ([w.co.y for w in f.verts], abs(n.y) < 0.4 and c.y > TAIL_Y - 0.14)):
        if near and max(across) - min(across) > 0.025:
            return True
    return False


def livery(bm, mark):
    """Every face laid on its field; `mark` (a face layer) keeps the field's number for the bake: its edges, folded over, share their neighbour's
    place and are not drawn."""
    uv = bm.loops.layers.uv.verify()
    bm.normal_update()
    names = list(FIELDS)
    for f in bm.faces:
        n, c = f.normal, f.calc_center_median()
        k = field_of(n, c)
        place = FIELDS[k]
        side = k in ("driver", "door")
        faces = {"driver": -n.x, "door": n.x, "front": -n.y, "rear": n.y, "lid": n.z, "roof": n.z, "inner": 0}[k]
        f[mark] = names.index(k) if faces > 0.30 else -1
        for loop in f.loops:
            u, v = place(loop.vert.co)
            if side and faces <= 0.30:                            # a panel's edge: folded back a little way over the panel, so it keeps its colour (past it lies the neighbour's)
                u -= math.copysign(0.25 * (HALF_W - abs(loop.vert.co.x)), n.y) if abs(n.y) > abs(n.z) else 0
                v -= math.copysign(0.25 * (HALF_W - abs(loop.vert.co.x)), n.z) if abs(n.z) >= abs(n.y) else 0
            loop[uv].uv = (u / SHEET, v / SHEET)
        if in_seam(f, k, n, c, faces):
            f[mark] = -1
            for loop in f.loops:
                x, y, z = loop.vert.co
                side = abs(c.x) > HALF_W - 0.10 or c.y < TAIL_Y - 0.14
                deep = min(HALF_W - abs(x) if side else TAIL_Y - y, 0.15)
                loop[uv].uv = ((JAMB[0][0] + 0.10 + 0.02 * (y if side else x) + 0.3 * deep) / SHEET, (JAMB[0][1] + 0.10 + 0.02 * z + 0.1 * deep) / SHEET)


def laid(name, bms):
    """One object of the shell: merged, its faces marked and laid on the sheet, cut where it bends, bent."""
    import bpy
    o = s.part(name, bms, weighted=False)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    mark = bm.faces.layers.int.new("field")
    livery(bm, mark)
    cuts = van.cuts
    van.slice_big(bm, 2, cuts(0.42, 0.82, 0.10) + cuts(1.12, 2.62, 0.10), 0.12)
    van.slice_big(bm, 1, cuts(-2.70, -0.80, 0.10) + [3.1, 3.3, 3.5, 3.56, 3.60], 0.12)
    front = [f for f in bm.faces if min(w.co.y for w in f.verts) < -0.7 or max(w.co.y for w in f.verts) > 3.4 or max(w.co.z for w in f.verts) > 2.0]
    if front:
        van.slice_big(bm, 0, cuts(-1.08, 1.08, 0.12), 0.14)
    flat, donor = bm.verts.layers.float_vector.new("flat"), bm.verts.layers.float.new("donor")      # (the paint is laid on the van standing square)
    for v in bm.verts:
        v[flat], v[donor] = v.co, float(name == "DoorSlide")
        v.co = van.form(v.co, True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.normal_update()
    bm.to_mesh(o.data)
    bm.free()
    s.finish(o, sharp_angle=24)                                  # (a pressing's slopes keep their edges: the baked bevel rounds them)
    return o


def build():
    made = [laid("Body", nose() + sides() + pillars() + roof() + gutter())]
    made += [laid("DoorFront0", front_door(-1)), laid("DoorFront1", front_door(1)), laid("DoorSlide", slide_door()),
             laid("DoorRearL", rear_door(-1)), laid("DoorRearR", rear_door(1))]
    made.append(laid("DoorBonnet", bonnet()))
    return made
