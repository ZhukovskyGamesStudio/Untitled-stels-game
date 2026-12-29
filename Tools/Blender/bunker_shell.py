"""The bunker's walls and doors (Docs/BunkerCamp.md §3): the partitions the team built on the old facility's concrete floor
between the 8 m rooms (ceiling 3.2 m), the washroom's one real door and its two cubicles, the pre-war blast gates from the
airlock into the garage, the tarp hung across a room not open yet, and the wiring along the walls.

    blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_shell.py -- <root> [only,names]

FBX land in <root>/Sewer/Bunker/. Partition pieces are 8.0 m long along Blender X, centred on the origin, 0.2 m thick
(y -0.1..0.1), 3.2 m high, both faces finished (each divides two rooms). Openings are 3.2 m wide and 2.4 m high, in the
middle, with no door. Part names are materials (bunker_parts contract); movable leaves follow the furniture contract.

Helpers here that others may want: `extrude` (a bar of any cross-section between two points: angle, channel, flat bar at
20 tris instead of bunker_parts.angle_iron's ~90), `rivet`/`screw`/`nut` (12-20 tris instead of a 64-face ball),
`lay_courses` (breeze-block coursing as real staggered blocks with a recessed mortar core) and `corr_sheet` (corrugated
sheet with the sample count you choose).
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_parts as bp  # noqa: E402
import meshfix  # noqa: E402
import shapes as s  # noqa: E402

H = 3.2          # floor to ceiling
L = 8.0          # a partition's length (one cell)
HALF = 0.1       # half the partition's thickness
OPEN_W = 3.2     # the wide doorless opening
OPEN_H = 2.4
CH = 0.2         # block course (390x190 block + 10 mm mortar)
MOD = 0.4        # block module along the course
JOINT = 0.005    # half a mortar joint
TAU = 2 * math.pi


class Kit(bp.Kit):
    """bunker_parts.Kit with a per-part smoothing angle: cloth and corrugation must not be cut into facets."""

    def __init__(self, soft=None):
        super().__init__()
        self.soft = soft or {}

    def objects(self):
        return [s.part(n, bms, sharp_angle=self.soft.get(n, 35.0)) for n, bms in self.parts.items() if bms]


# --------------------------------------------------------------------------- cheap stock

def cube(size, loc, rot=(0, 0, 0)):
    """A box with no bevel (12 tris): blocks, studs, things whose edges the mortar or a gap already draws."""
    return s.rbox(size, loc, r=0.0, rot=rot)


def extrude(profile, a, b, up=(0, 0, 1), caps=None):
    """A straight bar from a to b with a 2D cross-section [(u, v), ...]: v runs along `up` (made square to the bar),
    u across. caps: convex pieces of the section as index tuples (concave L or C sections), default the whole section."""
    a, b = Vector(a), Vector(b)
    w = (b - a).normalized()
    v = Vector(up)
    v = (v - w * v.dot(w)).normalized()
    u = v.cross(w)
    bm = bmesh.new()
    r0 = [bm.verts.new(a + u * p[0] + v * p[1]) for p in profile]
    r1 = [bm.verts.new(b + u * p[0] + v * p[1]) for p in profile]
    n = len(profile)
    for i in range(n):
        bm.faces.new((r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]))
    for ids in caps or [tuple(range(n))]:
        bm.faces.new([r0[i] for i in reversed(ids)])
        bm.faces.new([r1[i] for i in ids])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def angle(a, b, w=0.05, t=0.005, up=(0, 0, 1), turn=0):
    """An angle iron w x w x t from a to b; the heel is on the a-b line, legs along +u and +v, `turn` quarter turns."""
    pts = [(0, 0), (w, 0), (w, t), (t, t), (t, w), (0, w)]
    for _ in range(turn % 4):
        pts = [(-q, p) for p, q in pts]
    return extrude(pts, a, b, up, caps=[(0, 1, 2, 3), (0, 3, 4, 5)])


def channel(a, b, h=0.2, w=0.075, t=0.008, up=(0, 0, 1), flip=False):
    """A C channel h deep (along v) with w flanges (along u, toward -u when flip) from a to b, centred on the line."""
    f = -1 if flip else 1
    pts = [(0, -h / 2), (f * w, -h / 2), (f * w, -h / 2 + t), (f * t, -h / 2 + t),
           (f * t, h / 2 - t), (f * w, h / 2 - t), (f * w, h / 2), (0, h / 2)]
    return extrude(pts, a, b, up, caps=[(0, 1, 2, 3), (0, 3, 4, 7), (7, 4, 5, 6)])


def flat(a, b, w, t, up=(0, 0, 1)):
    """A flat bar w wide (along v) and t thick from a to b."""
    return extrude([(-t / 2, -w / 2), (t / 2, -w / 2), (t / 2, w / 2), (-t / 2, w / 2)], a, b, up)


def rivet(p, axis="-Y", r=0.007):
    """A snap rivet head: a low six-sided dome (frustum, 20 tris) half sunk in the sheet."""
    return s.rcyl(r, 0.006, p, axis=axis, seg=6, r=0.0, radius2=r * 0.5)


def screw(p, axis="-Y"):
    """A pan screw head (12 tris: at play distance a screw is a dot)."""
    return s.rcyl(0.0055, 0.004, p, axis=axis, seg=4, r=0.0, rot=(0, 0, 0))


def nut(p, axis="-Y", r=0.012, h=0.01):
    """A hex nut or bolt head (20 tris)."""
    return s.rcyl(r, h, p, axis=axis, seg=6, r=0.0)


def ring(center, radius, r, normal="Y", n=16):
    """A closed ring of round bar (an eye, a hand wheel rim), lying square to `normal`."""
    c = Vector(center)
    pts = []
    for i in range(n + 1):
        t = TAU * i / n
        d = {"Y": (math.cos(t), 0, math.sin(t)), "X": (0, math.cos(t), math.sin(t)), "Z": (math.cos(t), math.sin(t), 0)}[normal]
        pts.append(c + Vector(d) * radius)
    return s.tube(pts, r, res=1, smooth=True, segments_per=2)


def corr_sheet(x0, x1, z0, z1, yc, amp=0.01, pitch=0.1, t=0.0015, per=6, face=-1):
    """A corrugated sheet standing in the XZ plane, ribs vertical, its crests toward `face` (-1: -Y). The wave is in
    global x, so two sheets lapped by whole pitches nest instead of cutting each other."""
    n = max(2, int(round((x1 - x0) / pitch * per)))
    bm = bmesh.new()
    bot, top = [], []
    for i in range(n + 1):
        x = x0 + (x1 - x0) * i / n
        y = yc + face * amp * math.sin(TAU * x / pitch)
        bot.append(bm.verts.new((x, y, z0)))
        top.append(bm.verts.new((x, y, z1)))
    for i in range(n):
        bm.faces.new((bot[i], bot[i + 1], top[i + 1], top[i]))
    bm.normal_update()
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=t)
    return bm


def dented_plate(x0, x1, z0, z1, y, dents, n=(14, 14), t=0.002):
    """A flat sheet standing in the XZ plane at y, pushed in (toward +Y when y < 0) by gaussian dents (x, z, r, depth)."""
    bm = bmesh.new()
    sign = 1 if y < 0 else -1
    grid = []
    for j in range(n[1] + 1):
        z = z0 + (z1 - z0) * j / n[1]
        row = []
        for i in range(n[0] + 1):
            x = x0 + (x1 - x0) * i / n[0]
            d = sum(dp * math.exp(-((x - dx) ** 2 + (z - dz) ** 2) / (r * r)) for dx, dz, r, dp in dents)
            row.append(bm.verts.new((x, y + sign * d, z)))
        grid.append(row)
    for j in range(n[1]):
        for i in range(n[0]):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    bm.normal_update()
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=t)
    return bm


def sweep_x(xs, section):
    """A solid swept along X: section(x) -> [(y, z), ...] (the same count at every x); the ends triangulated."""
    bm = bmesh.new()
    rings = [[bm.verts.new((x, y, z)) for y, z in section(x)] for x in xs]
    n = len(rings[0])
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(n):
            bm.faces.new((r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]))
    caps = [bm.faces.new(list(reversed(rings[0]))), bm.faces.new(rings[-1])]
    bmesh.ops.triangulate(bm, faces=caps)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


# --------------------------------------------------------------------------- breeze block

def lay_courses(k, x0, x1, c0, c1, holes, rnd, name="Blocks", spalls=()):
    """Breeze blocks (390 x 190, a full 0.2 thick) course by course from x0 to x1, courses c0..c1-1, stretcher bond
    (every other course half a block over), each block a little off true as laid by hand. holes: (x0, x1, z0, z1)
    the courses stop at (an opening, a lintel); a piece shorter than 8 cm is not cut, its neighbour is. spalls: Spall
    pieces knocked out of the faces (each block they reach is cut)."""
    for c in range(c0, c1):
        zb = c * CH
        ivs = [(x0, x1)]
        for hx0, hx1, hz0, hz1 in holes:
            if hz0 < zb + CH - 1e-6 and hz1 > zb + 1e-6:
                cut = []
                for a, b in ivs:
                    if hx1 <= a or hx0 >= b:
                        cut.append((a, b))
                        continue
                    if hx0 > a:
                        cut.append((a, hx0))
                    if hx1 < b:
                        cut.append((hx1, b))
                ivs = cut
        off = 0.0 if c % 2 == 0 else MOD / 2
        grid = [x0 + off + MOD * i for i in range(-1, int((x1 - x0) / MOD) + 2)]
        for a, b in ivs:
            if b - a < 0.05:
                continue
            pts = [a] + [x for x in grid if a + 0.08 < x < b - 0.08] + [b]
            for p, q in zip(pts, pts[1:]):
                blk = cube((q - p - 2 * JOINT, 2 * HALF, CH - 2 * JOINT),
                           ((p + q) / 2, rnd.uniform(-0.0025, 0.0025), zb + CH / 2 + rnd.uniform(-0.0012, 0.0012)),
                           rot=(rnd.uniform(-0.004, 0.004), 0, rnd.uniform(-0.004, 0.004)))
                for sp in spalls:
                    if sp.reaches(p, q, zb, zb + CH):
                        blk = safe_cut(blk, sp.cutter())
                k.add(name, blk)


def safe_cut(bm, cutter):
    """A boolean difference that keeps the piece whole if the exact solver ever returns nothing."""
    keep = bm.copy()
    out = s.boolean(bm, cutter)
    if out.verts:
        keep.free()
        return out
    out.free()
    print("   SPALL cut failed, piece kept whole")
    return keep


class Spall:
    """A piece knocked out of a block face (side -1: the -Y face): a ragged hollow up to `depth` deep with broken,
    sloping sides, the block's own grey inside; where it reaches an edge (an opening's reveal) the corner is gone."""

    def __init__(self, cx, cz, w, h, side, depth, rnd, n=9):
        self.cx, self.cz, self.w, self.h, self.side, self.depth = cx, cz, w, h, side, depth
        self.pts = []
        for i in range(n):
            a = TAU * (i + rnd.uniform(-0.3, 0.3)) / n
            f = rnd.uniform(0.72, 1.0) if i % 2 else rnd.uniform(0.88, 1.12)
            self.pts.append((0.5 * w * f * math.cos(a), 0.5 * h * f * math.sin(a)))
        self.floor = [(x * f, z * f) for (x, z), f in ((q, rnd.uniform(0.4, 0.6)) for q in self.pts)]   # still star-shaped

    def reaches(self, x0, x1, z0, z1):
        return x0 < self.cx + 0.6 * self.w and x1 > self.cx - 0.6 * self.w and z0 < self.cz + 0.6 * self.h and z1 > self.cz - 0.6 * self.h

    def cutter(self, grow=0.0):
        """The solid to cut away; grow (m) makes it that much bigger and deeper (the mortar core behind the blocks is
        cut a little wider so its cut faces hide inside the blocks' instead of meeting them)."""
        bm = bmesh.new()
        sd = self.side
        g = 1 + 2 * grow / min(self.w, self.h)
        front = [bm.verts.new((self.cx + x, sd * (HALF + 0.05), self.cz + z)) for x, z in self.pts]
        lip = [bm.verts.new((self.cx + x * g, sd * (HALF - 0.004), self.cz + z * g)) for x, z in self.pts]
        back = [bm.verts.new((self.cx + x * g, sd * (HALF - grow - self.depth * (0.75 + 0.25 * (i % 3) / 2)), self.cz + z * g))
                for i, (x, z) in enumerate(self.floor)]
        n = len(front)
        for r0, r1 in ((front, lip), (lip, back)):
            for i in range(n):
                bm.faces.new((r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]))
        caps = [bm.faces.new(front), bm.faces.new(list(reversed(back)))]
        bmesh.ops.triangulate(bm, faces=caps)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return bm


def mortar_core(k, holes, x0=-L / 2, x1=L / 2, name="Concrete", spalls=()):
    """The mortar behind the joints: a slab 16 mm thinner than the blocks (the joints read 8 mm deep), set back 12 mm
    from every opening's edge so the reveal shows the joints too."""
    core = cube((x1 - x0 - 0.02, 2 * HALF - 0.016, H), ((x0 + x1) / 2, 0, H / 2))
    for hx0, hx1, hz0, hz1 in holes:
        zlo = hz0 - 0.2 if hz0 < 0.01 else hz0 + 0.012
        core = s.boolean(core, cube((hx1 - hx0 + 0.024, 0.5, hz1 - zlo + 0.004 if hz0 < 0.01 else hz1 - hz0 - 0.008),
                                    ((hx0 + hx1) / 2, 0, (zlo + hz1 + 0.004) / 2 if hz0 < 0.01 else (hz0 + hz1) / 2)))
    for sp in spalls:
        core = safe_cut(core, sp.cutter(grow=0.004))
    k.add(name, core)


def cement_top(k, rnd, x0=-L / 2, x1=L / 2, name="Concrete"):
    """The last course's gap to the old ceiling packed with cement by hand: a lumpy band 0.2 m deep, proud of both
    faces, its lower edge ragged and smeared over the top blocks."""
    n = 16
    xs = [x0 + 0.005 + (x1 - x0 - 0.01) * i / n for i in range(n + 1)]
    lumps = [(rnd.uniform(0.004, 0.016), rnd.uniform(0.004, 0.016), rnd.uniform(2.955, 2.985), rnd.uniform(2.955, 2.985))
             for _ in xs]

    def section(x):
        i = min(range(len(xs)), key=lambda j: abs(xs[j] - x))
        bf, bb, zf, zb = lumps[i]
        return [(-HALF + 0.004, zf), (-HALF - bf * 0.6, zf + 0.035), (-HALF - bf, 3.1), (-HALF - 0.004, H),
                (HALF + 0.004, H), (HALF + bb, 3.1), (HALF + bb * 0.6, zb + 0.035), (HALF - 0.004, zb)]
    k.add(name, sweep_x(xs, section))


def steel_lintel(k, x0, x1, z, name="Rust"):
    """Two angle irons back to back under the course above an opening (a 100 x 200 leg on each face, a gap between the
    flat legs), tied by through bolts with nuts on both faces."""
    for side in (-1, 1):
        y = side * HALF
        k.add(name, extrude([(0, 0), (side * -0.095, 0), (side * -0.095, 0.008), (side * -0.008, 0.008),
                             (side * -0.008, 0.2), (0, 0.2)],
                            (x0, y + side * 0.008, z), (x1, y + side * 0.008, z), up=(0, 0, 1),
                            caps=[(0, 1, 2, 3), (0, 3, 4, 5)]))
    n = int((x1 - x0) / 0.6)
    for i in range(n + 1):
        x = x0 + 0.15 + (x1 - x0 - 0.3) * i / max(1, n)
        k.add("Metal", nut((x, -HALF - 0.012, z + 0.1), "-Y"), nut((x, HALF + 0.012, z + 0.1), "Y"))


def render_patch(k, cx, cz, w, h, side, rnd, name="Concrete"):
    """A cement repair on a block face (side -1: the -Y face) where a few blocks were cut out and replaced: a rough
    rectangle 6-9 mm proud, its edges trowelled out ragged, a corner run over the joint, the whole a little off square."""
    pts = []
    tilt = rnd.uniform(-0.04, 0.04)
    corners = [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)]
    for i, (ax, az) in enumerate(corners):
        bx, bz = corners[(i + 1) % 4]
        n = max(2, int(math.hypot(bx - ax, bz - az) / 0.09))
        nx, nz = (bz - az), -(bx - ax)
        ln = math.hypot(nx, nz)
        nx, nz = nx / ln, nz / ln
        for j in range(n):
            f = j / n
            o = rnd.uniform(-0.012, 0.022) if j else rnd.uniform(0.0, 0.03)
            px, pz = ax + (bx - ax) * f + nx * o, az + (bz - az) * f + nz * o
            pts.append((cx + px * math.cos(tilt) - pz * math.sin(tilt), cz + px * math.sin(tilt) + pz * math.cos(tilt)))
    proud = rnd.uniform(0.006, 0.009)
    bm = bmesh.new()
    front = [bm.verts.new((x, side * (HALF + proud * rnd.uniform(0.7, 1.0)), z)) for x, z in pts]
    back = [bm.verts.new((x, side * (HALF - 0.012), z)) for x, z in pts]
    n = len(pts)
    for i in range(n):
        bm.faces.new((front[i], front[(i + 1) % n], back[(i + 1) % n], back[i]))
    caps = [bm.faces.new(front), bm.faces.new(list(reversed(back)))]
    bmesh.ops.triangulate(bm, faces=caps)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    k.add(name, bm)


def chased_channel(k, x, z0, z1, side, rnd):
    """A cable chased into the blocks and made good: a ragged cement strip up the face to a switch box."""
    k.add("Concrete", s.rbox((0.07, 0.024, z1 - z0), (x, side * (HALF - 0.008), (z0 + z1) / 2), r=0.006, seg=1,
                             rot=(0, rnd.uniform(-0.01, 0.01), 0)))
    k.add("Metal", s.rbox((0.085, 0.04, 0.085), (x, side * (HALF + 0.0), z0 - 0.04), r=0.005, seg=1))
    k.add("Dark", s.rbox((0.014, 0.012, 0.03), (x, side * (HALF + 0.024), z0 - 0.038), r=0.003, seg=1, rot=(0.35 * side, 0, 0)))


def block_wall(k, holes, lintels, seed, wear=()):
    """Courses, the mortar core and the cement-packed top: everything a breeze-block partition shares. wear: repairs
    ("patch", x, z, w, h, side), spalls ("spall", x, z, w, h, side, depth) and chases ("chase", x, z0, z1, side) that
    make it a wall that has been lived with."""
    rnd = random.Random(seed)
    srnd = random.Random(seed * 31 + 7)
    spalls = [Spall(*w[1:], srnd) for w in wear if w[0] == "spall"]
    lay_courses(k, -L / 2, L / 2, 0, 15, holes + lintels, rnd, spalls=spalls)
    mortar_core(k, holes, spalls=spalls)
    cement_top(k, rnd)
    for w in wear:
        if w[0] == "patch":
            render_patch(k, *w[1:], srnd)
        elif w[0] == "chase":
            chased_channel(k, *w[1:], rnd)


def bunker_wall_blocks():
    """A breeze-block partition with the wide doorless opening.

    The real thing: 390 x 190 x 190 dense concrete blocks laid in stretcher bond with 10 mm cement joints, a single skin
    0.2 m thick, 15 courses to 3.0 m; the last gap to the old ceiling packed with cement by hand. Over the 3.2 x 2.4 m
    opening a lintel of two 200 x 100 angle irons back to back (rusty), bearing 0.25 m into the piers, tied with five
    through bolts. The blocks are real geometry (each one a little off true), the mortar a recessed core. Lived-in: a
    rough rectangular cement repair where blocks were cut out and replaced (ragged trowelled edges), spalls knocked out
    of the faces (one takes the corner of the opening's reveal, showing the broken block), a cable chased in and made
    good up to a switch box on the back.
    Reads from 3-5 m: the coursing and the half-bond stagger, the dark rusty lintel band, the lumpy grey cement line at
    the ceiling, the opening's blocky reveal. The Blocks material must not paint joints of its own: the joints are
    geometry."""
    k = Kit()
    hole = (-OPEN_W / 2, OPEN_W / 2, 0, OPEN_H)
    block_wall(k, [hole], [(-OPEN_W / 2 - 0.25, OPEN_W / 2 + 0.25, OPEN_H, OPEN_H + CH)], 11,
               wear=(("patch", -2.45, 1.25, 0.82, 0.58, -1), ("spall", 1.66, 1.0, 0.34, 0.44, -1, 0.05),
                     ("spall", 2.9, 0.4, 0.3, 0.2, -1, 0.035), ("chase", 2.2, 1.35, 2.97, 1),
                     ("patch", -3.3, 2.5, 0.42, 0.26, 1), ("spall", -1.66, 0.6, 0.3, 0.36, 1, 0.045)))
    steel_lintel(k, -OPEN_W / 2 - 0.25, OPEN_W / 2 + 0.25, OPEN_H)
    k.export("bunker_wall_blocks")


def bunker_wall_blocks_solid():
    """The breeze-block partition with no opening: 390 x 190 blocks in stretcher bond, 15 courses, the cement-packed top
    (see bunker_wall_blocks), with rough rectangular cement repairs, two spalls knocked out of the front face and a
    cable chased in to a switch box. Reads from 3-5 m: the coursing, the stagger, the cement line at the ceiling, the
    grey repairs and the dark broken spalls."""
    k = Kit()
    block_wall(k, [], [], 12, wear=(("patch", 1.1, 1.0, 0.95, 0.62, -1), ("spall", -2.6, 2.4, 0.42, 0.28, -1, 0.045),
                                    ("chase", -0.9, 1.35, 2.97, -1), ("patch", 2.8, 0.6, 0.5, 0.36, 1),
                                    ("spall", 0.2, 0.32, 0.46, 0.24, -1, 0.04)))
    k.export("bunker_wall_blocks_solid")


# --------------------------------------------------------------------------- plywood on studs

def bunker_wall_plywood():
    """A timber-stud partition clad with plywood on one face only, the wide opening framed with a timber header.

    The real thing: 45 x 180 studs at about 0.6 m on a sole plate and under a head plate, staggered noggins at mid
    height and a diagonal brace in one bay; 18 mm plywood sheets (1.22 x 2.4 m below, 0.8 m strips above the opening)
    screwed to the front (-Y) of the studs with 3 mm gaps, each hung a little off true. The back (+Y) is the bare frame
    showing the backs of the sheets. The opening: trimmer studs under a doubled 45 x 200 header between full-height
    king studs, cripples above; the reveal is the bare timber. The team ran short: the last lower sheet is an offcut
    topped up with three nailed boards, and one sheet has a hole patched with a screwed-on rusty sheet.
    Reads from 3-5 m: from the front the sheet grid with dark seams and screw lines, the boards and the rusty patch;
    from the back the rhythm of raw studs, noggins and the brace against the pale plywood."""
    k = Kit()
    rnd = random.Random(5)
    sy0, sy1 = -HALF + 0.018, HALF                 # the studs' depth: from the back of the plywood to the back face
    yc, dy = (sy0 + sy1) / 2, sy1 - sy0
    studs = [-3.9775, -3.37, -2.78, -2.19, -1.7125]
    for x in studs + [-x for x in studs]:
        k.add("Wood", cube((0.045, dy, H - 0.09), (x, yc, H / 2), rot=(0, rnd.uniform(-0.004, 0.004), 0)))
    for x in (-1.6275, 1.6275):                    # trimmers under the header, set 5 mm back from the opening's edge
        k.add("Wood", cube((0.045, dy - 0.004, OPEN_H - 0.045), (x, yc, (OPEN_H + 0.045) / 2)))
    for dz in (0.05, 0.15):                       # the header: two 100 mm boards on edge, one over the other
        k.add("Wood", cube((3.38, dy - 0.004 - (0.0 if dz < 0.1 else 0.006), 0.098), (0, yc, OPEN_H + dz)))
    for x in (-1.2, -0.6, 0.0, 0.6, 1.2):          # cripples
        k.add("Wood", cube((0.045, dy - 0.008, H - 0.045 - OPEN_H - 0.2), (x, yc, (OPEN_H + 0.2 + H - 0.045) / 2)))
    for x0, x1 in ((-4.0, -1.605), (1.605, 4.0)):
        k.add("Wood", cube((x1 - x0, dy, 0.045), ((x0 + x1) / 2, yc, 0.0225)))             # sole plates
    k.add("Wood", cube((L, dy, 0.045), (0, yc, H - 0.0225)))                                # head plate
    bays = sorted(studs + [-x for x in studs])
    for i, (a, b) in enumerate(zip(bays, bays[1:])):
        if b - a > 0.3 and not (a < 0 < b):
            z = 1.2 + (0.06 if i % 2 else -0.06)
            k.add("Wood", cube((b - a - 0.044, dy - 0.01, 0.09), ((a + b) / 2, yc, z)))   # noggins, staggered
    a, b = Vector((-3.37 + 0.03, 0, 0.1)), Vector((-2.78 - 0.03, 0, 1.1))
    d = b - a
    k.add("Wood", s.rbox((d.length, 0.045, 0.09), ((a.x + b.x) / 2, sy1 - 0.03, (a.z + b.z) / 2), r=0.002, seg=1,
                         rot=(0, -math.atan2(d.z, d.x), 0)))                                # a brace in one bay

    g = 0.0015
    y = -HALF + 0.009
    lower = [(-4.0, -2.78), (-2.78, -1.6), (1.6, 2.78)]
    upper = [(-4.0, -2.19), (-2.19, 0.0), (0.0, 2.19), (2.19, 4.0)]
    for x0, x1 in lower:
        k.add("Plywood", s.rbox((x1 - x0 - 2 * g, 0.018, OPEN_H - 2 * g), ((x0 + x1) / 2, y, OPEN_H / 2), r=0.002, seg=1,
                                rot=(0, rnd.uniform(-0.003, 0.003), 0)))
    for x0, x1 in upper:
        k.add("Plywood", s.rbox((x1 - x0 - 2 * g, 0.018, H - OPEN_H - 2 * g), ((x0 + x1) / 2, y, (OPEN_H + H) / 2), r=0.002, seg=1,
                                rot=(0, rnd.uniform(-0.002, 0.002), 0)))
    # the short sheet: an offcut to 1.58 m and three boards nailed across above it, none quite level
    k.add("Plywood", s.rbox((1.22 - 2 * g, 0.018, 1.58), (3.39, y, 0.79), r=0.002, seg=1, rot=(0, 0.004, 0)))
    for i, (z, tilt) in enumerate(((1.7, 0.006), (1.93, -0.004), (2.17, 0.008))):
        k.add("Wood", s.rbox((1.2, 0.022, 0.215), (3.39 + 0.01 * i, y - 0.002, z), r=0.003, seg=1, rot=(0, tilt, 0)))
        for x in (2.85, 3.37, 3.95):
            k.add("Dark", screw((x, -HALF - 0.006, z), "-Y"))
    yf = -HALF
    for x in [-3.97, -3.37, -2.80, -2.76, -2.19, -1.69, 1.69, 2.19, 2.76, 2.80, 3.37, 3.97]:
        for i in range(5):
            z = 0.08 + (OPEN_H - 0.16) * i / 4
            if (1.95 < x < 2.65 and 0.5 < z < 1.06) or (x > 2.79 and z > 1.55):
                continue                           # under the patch, over the boards
            k.add("Metal", screw((x, yf, z + rnd.uniform(-0.02, 0.02)), "-Y"))
    for x in (-3.97, -3.37, -2.78, -2.21, -2.17, -1.69, -1.2, -0.6, -0.02, 0.02, 0.6, 1.2, 1.69, 2.17, 2.21, 2.78, 3.37, 3.97):
        for z in (OPEN_H + 0.1, H - 0.05):
            k.add("Metal", screw((x, yf, z), "-Y"))
    # the patch: a rusty sheet screwed over a hole in a lower sheet, skew
    px, pz = 2.3, 0.78
    k.add("Rust", s.rbox((0.62, 0.0015, 0.47), (px, -HALF - 0.0005, pz), r=0.0006, seg=1, rot=(0, 0.05, 0)))
    for dx, dz in ((-0.28, -0.2), (0.0, -0.215), (0.28, -0.2), (-0.29, 0.0), (0.29, 0.01), (-0.27, 0.21), (0.0, 0.22), (0.27, 0.2)):
        c, sn = math.cos(0.05), math.sin(0.05)
        k.add("Metal", screw((px + dx * c + dz * sn, -HALF - 0.0028, pz - dx * sn + dz * c), "-Y"))
    k.export("bunker_wall_plywood")


# --------------------------------------------------------------------------- sheet steel on angle iron

def bunker_wall_steel():
    """A sheet-steel partition riveted on an angle-iron frame, the wide opening lined with channel.

    The real thing: 50 x 50 x 5 angle-iron uprights at about 1 m and rails at the floor, 1.2 m, the opening's head and
    the ceiling, one frame behind each face; the wall's ends and the opening's jambs are 200 mm channels through the
    whole thickness, a channel header over the opening. Front (-Y): 2 mm flat sheets (old painted steel, rusty and
    galvanised ones mixed) lapped 5 cm over each other in a checker, riveted along the frame. Back (+Y): galvanised
    corrugated sheets (100 mm pitch) on the lower parts, bolted at the rails; flat rusty sheets above the opening.
    Reads from 3-5 m: the patchwork of sheets of different colours and their lapped edges, the rivet lines, the
    ribbed back, the heavy channel round the opening."""
    k = Kit(soft={"Galv": 70.0})
    rnd = random.Random(21)
    fy = HALF - 0.005                          # the uprights' outer face; the sheets lie on it, the rails 5 mm behind

    def upright(x, z0, z1, side):
        k.add("Metal", angle((x, side * fy, z0), (x, side * fy, z1), up=(0, -side, 0)))

    def rail(x0, x1, z, side):                 # z: the rail's bottom; its flat leg stands up from there
        y = side * (fy - 0.005)
        k.add("Metal", angle((x0, y, z + (0.05 if side < 0 else 0.0)), (x1, y, z + (0.05 if side < 0 else 0.0)), up=(0, -side, 0)))

    segs = [(-3.95, -1.7), (1.7, 3.95)]
    for side in (-1, 1):
        for x in (-3.0, -2.0, 2.0, 3.0):
            upright(x, 0.003, H - 0.003, side)
        for x in (-1.0, 0.0, 1.0):
            upright(x, OPEN_H + 0.203, H - 0.003, side)
        for z in (0.0, 1.175, OPEN_H - 0.05):
            for x0, x1 in segs:
                rail(x0, x1, z, side)
        rail(-3.95, 3.95, H - 0.05, side)
    for x in (-3.995, 3.995):                   # the wall's ends: channels through it, flanges inward
        k.add("Metal", channel((x, 0, 0), (x, 0, H), h=2 * fy, w=0.05, up=(0, 1, 0), flip=x > 0))
    for x in (-1.6, 1.6):                       # the jambs: channels, the web lining the reveal, flanges over the sheets
        k.add("Rust", channel((x, 0, 0), (x, 0, OPEN_H + 0.01), h=0.23, w=0.08, up=(0, 1, 0), flip=x < 0))
    k.add("Rust", channel((-1.73, 0, OPEN_H), (1.73, 0, OPEN_H), h=0.236, w=0.2, t=0.01, up=(0, 1, 0), flip=True))

    def layer_y(lay):                           # a sheet's centre (unsigned): each layer 2.5 mm over the last
        return fy + 0.002 + 0.0025 * lay

    # front: flat sheets, the lower two rows in a checker of over / under, the top row over both
    front = []
    for c, (x0, x1) in enumerate(((-3.99, -2.72), (-2.78, -1.64), (1.64, 2.78), (2.72, 3.99))):
        for r_, (z0, z1) in enumerate(((0.02, 1.25), (1.2, OPEN_H + 0.07))):
            front.append((x0, x1, z0, z1, (c + r_) % 2))
    for c, (x0, x1) in enumerate(((-3.99, -1.95), (-2.0, 0.03), (-0.03, 2.0), (1.95, 3.99))):
        front.append((x0, x1, OPEN_H + 0.03, H - 0.01, 2 + c % 2))
    mats = ["Metal", "Rust", "Metal", "Galv", "Rust", "Metal", "Rust", "Metal", "Metal", "Rust", "Galv", "Rust"]
    CORR = 10                                   # the third top sheet: a corrugated offcut laid with its ribs level
    for i, (x0, x1, z0, z1, lay) in enumerate(front):
        if i == 0:                              # a dented sheet (something heavy hit it low down)
            k.add(mats[i], dented_plate(x0, x1, z0, z1, -layer_y(lay), [(-3.45, 0.55, 0.2, 0.022), (-3.62, 0.98, 0.1, 0.01)], n=(9, 9)))
        elif i == CORR:
            cs = corr_sheet(-(z1 - z0) / 2, (z1 - z0) / 2, -(x1 - x0) / 2, (x1 - x0) / 2, 0.0, amp=0.009, pitch=0.1, per=4)
            k.add(mats[i], s.place(cs, ((x0 + x1) / 2, -layer_y(lay) - 0.011, (z0 + z1) / 2), (0, math.pi / 2 + 0.01, 0)))
        else:
            k.add(mats[i], s.rbox((x1 - x0, 0.002, z1 - z0), ((x0 + x1) / 2, -layer_y(lay), (z0 + z1) / 2), r=0.0008, seg=1,
                                  rot=(0, rnd.uniform(-0.005, 0.005), 0)))
    # stitch welds along the two visible laps of the left pier, a bolted patch plate over a lap on the right one
    for x, z0, z1, lay in ((-2.78, 0.06, 1.2, 1), (-2.72, 1.3, OPEN_H, 1)):
        z = z0
        while z < z1:
            k.add("Metal", cube((0.009, 0.008, 0.045), (x + rnd.uniform(-0.001, 0.001), -layer_y(lay) - 0.0045, z),
                                rot=(0, rnd.uniform(-0.08, 0.08), 0)))
            z += 0.13
    k.add("Rust", s.rbox((0.52, 0.003, 0.42), (2.72, -layer_y(4), 1.25), r=0.001, seg=1, rot=(0, -0.06, 0)))
    for dx, dz in ((-0.22, -0.17), (0.22, -0.18), (-0.22, 0.17), (0.22, 0.16), (0.0, -0.18), (0.0, 0.17)):
        k.add("Metal", nut((2.72 + dx, -layer_y(4) - 0.005, 1.25 + dz), "-Y", r=0.011, h=0.008))

    def top_layer(x, z):
        hits = [lay for x0, x1, z0, z1, lay in front if x0 < x < x1 and z0 < z < z1]
        return max(hits) if hits else None

    pts = []
    for x in (-3.0, -2.0, 2.0, 3.0):
        pts += [(x + 0.025, 0.25 + i * 0.7) for i in range(4)]
    for x in (-1.0, 0.0, 1.0, -3.0, -2.0, 2.0, 3.0):
        pts += [(x + 0.025, 2.8)]
    for x in (-3.5, -2.5, 2.5, 3.5):
        pts += [(x, 0.03), (x, 1.2), (x, OPEN_H - 0.02)]
    for x in (-3.5, -2.5, -1.5, -0.5, 0.5, 1.5, 2.5, 3.5):
        pts += [(x, H - 0.03)]
    for x in (-3.97, 3.97):
        pts += [(x, 0.3 + i * 0.7) for i in range(5)]
    cx0, cx1, cz0, _, _ = front[CORR]
    for x, z in pts:
        lay = top_layer(x, z)
        if lay is not None and not (cx0 < x < cx1 and z > cz0) and not (2.44 < x < 3.0 and 1.0 < z < 1.5):
            k.add("Metal", rivet((x, -(layer_y(lay) + 0.001), z), "-Y"))
    # back: corrugated galvanised sheets (two of them old flat rusty ones), bolted on the crests at the rails
    for i, (x0, x1) in enumerate(((-3.99, -3.15), (-3.25, -2.4), (-2.5, -1.69), (1.69, 2.5), (2.4, 3.25), (3.15, 3.99))):
        lap = 0.004 * (i % 2)
        if i in (1, 3, 4):
            k.add("Rust", s.rbox((x1 - x0, 0.002, OPEN_H + 0.05), ((x0 + x1) / 2, layer_y(0) + lap, OPEN_H / 2 + 0.035), r=0.0008, seg=1))
            continue
        yc = fy + 0.0115 + lap
        k.add("Galv", corr_sheet(x0, x1, 0.02, OPEN_H + 0.07, yc, amp=0.009, pitch=0.1, per=4, face=1))
        for z in (0.025, 1.2):
            for j in range(3):
                x = x0 + 0.125 + 0.3 * j + 0.025 * 0
                x = math.floor(x / 0.1) * 0.1 + 0.025          # on a crest (sin = 1)
                if x0 + 0.04 < x < x1 - 0.04:
                    k.add("Metal", nut((x, yc + 0.0095 + 0.004, z), "Y", r=0.01, h=0.008))
    for i, (x0, x1) in enumerate(((-3.99, -1.95), (-2.0, 0.03), (-0.03, 2.0), (1.95, 3.99))):
        k.add("Rust" if i % 2 == 0 else "Metal", s.rbox((x1 - x0, 0.002, H - OPEN_H - 0.04),
                                                       ((x0 + x1) / 2, layer_y(2 + i % 2), (OPEN_H + H) / 2 + 0.01), r=0.0008, seg=1))
        for x in (x0 + 0.1, (x0 + x1) / 2, x1 - 0.1):
            k.add("Metal", rivet((x, layer_y(2 + i % 2) + 0.001, H - 0.03 - 0.012 * (i % 2)), "Y"))
    k.export("bunker_wall_steel")


# --------------------------------------------------------------------------- the washroom's door

DOOR_W, DOOR_H = 0.9, 2.05


def bunker_wall_washroom():
    """The breeze-block wall with the bunker's only real door: the washroom's, from the generator room.

    The real thing: the block partition (see bunker_wall_blocks) with a 1.0 x 2.2 m rough opening, a precast concrete
    lintel over it, a 50 mm softwood lining (two jambs and a 150 mm head block), 70 mm architraves on both faces and a
    door stop. The leaf: an 18 mm plywood sheet on a ledged-and-braced softwood back (three ledges, two braces rising
    from the hinge side), 0.894 x 2.037 m, 40 mm thick, sitting flush near the front (-Y) face. Two black strap hinges
    on its front, pintles on the jamb; a pull handle on each face.
    Hinge: on Blender +X (the door's own left seen from the front; Unity -X after the import's mirror); it opens
    forward (-Y), into the generator room. Moving parts: BodyDoor0 (the plywood), WoodDoor0 (ledges and braces),
    DarkDoor0 (the hinge straps), AccentHandleDoor0 (both pulls and the spindle).
    Reads from 3-5 m: the narrow doorway in the block wall, the timber frame round it, the pale plywood leaf with its
    black strap hinges, the grey lintel."""
    k = Kit()
    hx = DOOR_W / 2 + 0.05
    block_wall(k, [(-hx, hx, 0, 2.2)], [(-0.75, 0.75, 2.2, 2.4)], 13)
    k.add("Concrete", s.rbox((1.5, 2 * HALF - 0.004, 0.2), (0, 0, 2.3), r=0.008, seg=1))           # the lintel
    jh = DOOR_H + 0.005
    for sx in (-1, 1):                                                                            # jambs and stop
        k.add("Wood", cube((0.05, 2 * HALF, jh), (sx * (DOOR_W / 2 + 0.025), 0, jh / 2)))
        k.add("Wood", cube((0.016, 0.02, jh - 0.02), (sx * (DOOR_W / 2 - 0.006), -0.043, (jh - 0.02) / 2)))
    k.add("Wood", cube((DOOR_W + 0.1, 2 * HALF, 0.155), (0, 0, jh + 0.155 / 2 - 0.0025)))   # head block
    k.add("Wood", cube((DOOR_W - 0.02, 0.02, 0.016), (0, -0.043, jh - 0.006)))
    for side in (-1, 1):                                                                          # architraves
        y = side * (HALF + 0.008)
        for sx in (-1, 1):
            k.add("Wood", s.rbox((0.07, 0.016, jh + 0.07), (sx * (DOOR_W / 2 + 0.04), y, (jh + 0.07) / 2), r=0.003, seg=1))
        k.add("Wood", s.rbox((DOOR_W + 0.15, 0.016, 0.07), (0, y + side * 0.001, jh + 0.035), r=0.003, seg=1))

    lw, lh = DOOR_W - 0.006, DOOR_H - 0.013
    y0 = -HALF + 0.005                                     # the leaf's front face
    k.add("BodyDoor0", s.rbox((lw, 0.018, lh), (0, y0 + 0.009, 0.008 + lh / 2), r=0.003, seg=1))
    for z in (0.3, 1.04, 1.78):
        k.add("WoodDoor0", s.rbox((lw - 0.07, 0.022, 0.12), (0, y0 + 0.029, z), r=0.003, seg=1))
    for za, zb in ((0.36, 0.98), (1.1, 1.72)):           # braces: low on the hinge side (+X), high on the latch side
        a, b = Vector((0.36, 0, za)), Vector((-0.36, 0, zb))
        d = b - a
        k.add("WoodDoor0", s.rbox((d.length, 0.02, 0.1), (0, y0 + 0.029, (za + zb) / 2), r=0.003, seg=1,
                                  rot=(0, math.atan2(d.z, -d.x), 0)))
    for z in (0.3, 1.78):                                  # strap hinges: the strap on the leaf, the pintle on the jamb
        k.add("DarkDoor0", s.rbox((0.38, 0.005, 0.035), (DOOR_W / 2 - 0.2, y0 - 0.0015, z), r=0.0015, seg=1, taper=(0.5, 1.0),
                                  rot=(0, math.pi / 2, 0)))
        k.add("DarkDoor0", s.rcyl(0.009, 0.06, (DOOR_W / 2 - 0.004, y0 - 0.008, z + 0.035), seg=8, r=0.0))
        k.add("Dark", s.rcyl(0.009, 0.06, (DOOR_W / 2 - 0.004, y0 - 0.008, z - 0.03), seg=8, r=0.0))
        k.add("Dark", s.rbox((0.06, 0.006, 0.05), (DOOR_W / 2 + 0.03, y0 - 0.012, z - 0.03), r=0.0015, seg=1))
        for dx in (-0.12, -0.25, -0.36):
            k.add("DarkDoor0", screw((DOOR_W / 2 + dx, y0 - 0.004, z), "-Y"))
    hxp = -DOOR_W / 2 + 0.07                               # the pulls, on the latch side
    for side, yy, ax in ((-1, y0, "-Y"), (1, y0 + 0.04, "Y")):
        k.add("AccentHandleDoor0", bp.rod((hxp, yy + side * 0.035, 0.93), (hxp, yy + side * 0.035, 1.13), 0.011, 8))
        for z in (0.93, 1.13):
            k.add("AccentHandleDoor0", bp.rod((hxp, yy - side * 0.002, z), (hxp, yy + side * 0.04, z), 0.008, 6))
    k.export("bunker_wall_washroom", pinned=meshfix.moving)


# --------------------------------------------------------------------------- the cubicles

def cubicle_frame(k, w, d, h, door_x0, door_x1, panel="Plywood", post="Wood", base=0.08):
    """The posts, rails and cladding of a cubicle w x d x h with its doorway in the front (-Y) side between door_x0 and
    door_x1. Returns nothing; the door is the caller's."""
    p = 0.05
    xs, ys = (-w / 2 + p / 2, w / 2 - p / 2), (-d / 2 + p / 2, d / 2 - p / 2)
    for x in xs:
        for y in ys:
            k.add(post, s.rbox((p, p, h), (x, y, h / 2), r=0.004, seg=1, vertical_only=True))
    for x in (door_x0 - p / 2, door_x1 + p / 2):
        k.add(post, s.rbox((p, p, h), (x, ys[0], h / 2), r=0.004, seg=1, vertical_only=True))
    for z in (h - 0.03, base + 0.04):
        for x in xs:
            k.add(post, cube((0.045, d - 2 * p + 0.01, 0.045), (x, 0, z)))
        k.add(post, cube((w - 2 * p + 0.01, 0.045, 0.045), (0, ys[1], z)))
    k.add(post, s.rbox((w - 2 * p + 0.01, 0.045, 0.06), (0, ys[0], h - 0.03), r=0.003, seg=1))   # over the doorway
    t = 0.012 if panel == "Plywood" else 0.002
    zc, zh = (base + h) / 2, h - base
    for sx in (-1, 1):
        k.add(panel, s.rbox((t, d + 0.006, zh), (sx * (w / 2 + t / 2), 0, zc), r=t * 0.3, seg=1))
    k.add(panel, s.rbox((w, t, zh), (0, d / 2 + t / 2, zc), r=t * 0.3, seg=1))
    for x0, x1 in ((-w / 2, door_x0 - p), (door_x1 + p, w / 2)):
        if x1 - x0 > 0.02:
            k.add(panel, s.rbox((x1 - x0 + p * 0.5, t, zh), ((x0 + x1) / 2, -d / 2 - t / 2, zc), r=t * 0.3, seg=1))


def slide_bolt(k, x, y, z, side=1):
    """A barrel slide bolt on the inside face of a door (y, facing +Y), shot toward -X into a keep on the post."""
    k.add("MetalDoor0", s.rbox((0.1, 0.006, 0.035), (x, y + 0.003, z), r=0.002, seg=1))
    k.add("MetalDoor0", bp.rod((x + 0.05, y + 0.013, z), (x - 0.095, y + 0.013, z), 0.006, 8))
    k.add("MetalDoor0", bp.rod((x + 0.01, y + 0.013, z), (x + 0.01, y + 0.045, z), 0.004, 6))
    k.add("MetalDoor0", s.ball(0.008, (x + 0.01, y + 0.047, z), seg=8))


def bunker_cubicle_toilet():
    """The washroom's toilet cubicle, 1.1 x 1.6 m: 12 mm plywood on a 50 mm timber frame, 2.1 m high, raised 8 cm off
    the floor, its door BodyDoor0 (plywood on a timber Z frame inside, 0.6 m) with a pull outside and a barrel slide bolt
    inside. Inside: a pre-war pedestal toilet (enamel bowl, wooden seat, the lid up), a cast-iron high-level cistern on
    brackets with its pull chain and flush pipe, the supply pipe in through the back panel, a cast-iron soil vent up the
    back corner clipped to the panel and on to a cowl at 2.8 m, stayed by a flat bar to the room wall 0.2 m behind
    (+Y), a coat hook, a roll on a wire holder.
    Hinge: Blender +X (the door's own left; Unity -X); it opens forward (-Y). Moving: BodyDoor0, WoodDoor0 (the Z
    frame), AccentHandleDoor0, MetalDoor0 (the bolt), DarkDoor0 (hinge leaves).
    Reads from 3-5 m: a plywood box with a gap under its walls and a narrow door, the black vent with its cowl above
    the wall line, the white bowl through the open door."""
    k = Kit()
    w, d, h = 1.1, 1.6, 2.1
    dx0, dx1 = -0.28, 0.34
    cubicle_frame(k, w, d, h, dx0, dx1)
    # the door
    yf = -d / 2 - 0.012
    lw, lh = dx1 - dx0 - 0.008, 1.92
    k.add("BodyDoor0", s.rbox((lw, 0.012, lh), ((dx0 + dx1) / 2, yf + 0.006, 0.1 + lh / 2), r=0.003, seg=1))
    for z in (0.25, 1.85):
        k.add("WoodDoor0", s.rbox((lw - 0.06, 0.022, 0.09), ((dx0 + dx1) / 2, yf + 0.023, z), r=0.003, seg=1))
    a, b = Vector((dx1 - 0.06, 0, 0.3)), Vector((dx0 + 0.06, 0, 1.8))
    dv = b - a
    k.add("WoodDoor0", s.rbox((dv.length, 0.02, 0.08), ((a.x + b.x) / 2, yf + 0.023, 1.05), r=0.003, seg=1,
                              rot=(0, math.atan2(dv.z, -dv.x), 0)))
    for z in (0.3, 1.8):
        k.add("DarkDoor0", s.rbox((0.12, 0.004, 0.05), (dx1 - 0.06, yf - 0.002, z), r=0.0015, seg=1))
        k.add("Dark", s.rcyl(0.007, 0.08, (dx1 + 0.002, yf - 0.006, z), seg=8, r=0.002, bevel_seg=1))
        k.add("Dark", s.rbox((0.05, 0.004, 0.05), (dx1 + 0.03, yf - 0.002, z), r=0.0015, seg=1))
    hx = dx0 + 0.06
    k.add("AccentHandleDoor0", bp.rod((hx, yf - 0.035, 0.95), (hx, yf - 0.035, 1.1), 0.01, 10))
    for z in (0.95, 1.1):
        k.add("AccentHandleDoor0", bp.rod((hx, yf + 0.002, z), (hx, yf - 0.04, z), 0.007, 8))
    slide_bolt(k, dx0 + 0.09, yf + 0.012, 1.25)
    k.add("Metal", s.rbox((0.03, 0.02, 0.04), (dx0 - 0.02, yf + 0.03, 1.25), r=0.002, seg=1))          # the keep

    # the toilet: a pedestal bowl lofted from its foot to the rim
    by = 0.38
    k.add("Enamel", s.loft([(0.0, 0.13, 0.17, 2.4, 0, 0.05), (0.04, 0.115, 0.15, 2.4, 0, 0.05), (0.2, 0.12, 0.16, 2.2, 0, 0.02),
                            (0.33, 0.175, 0.225, 2.1, 0, -0.03), (0.385, 0.185, 0.24, 2.1, 0, -0.04),
                            (0.4, 0.165, 0.22, 2.1, 0, -0.04)], seg=22, loc=(0, by, 0)))
    k.add("Enamel", s.rbox((0.22, 0.14, 0.12), (0, by + 0.21, 0.35), r=0.04, seg=2))                        # the back spigot
    k.add("Dark", s.loft([(0.396, 0.12, 0.16, 2.1, 0, -0.06), (0.402, 0.12, 0.16, 2.1, 0, -0.06)], seg=24, loc=(0, by, 0)))
    seat = [(0.15 * math.cos(t), by - 0.04 + 0.205 * math.sin(t), 0.415) for t in [TAU * i / 20 for i in range(21)]]
    k.add("Wood", s.tube(seat, 0.024, res=1, smooth=True, segments_per=1))
    k.add("Wood", s.loft([(0, 0.17, 0.215, 2.2), (0.018, 0.165, 0.21, 2.2)], seg=16, loc=(0, by + 0.2, 0.62), axis="Y"))  # lid up
    k.add("Metal", bp.rod((-0.08, by + 0.19, 0.42), (0.08, by + 0.19, 0.42), 0.008, 8))                     # the seat hinge bar
    # high cistern, flush pipe, chain
    cz = 1.95
    k.add("Dark", s.rbox((0.44, 0.19, 0.26), (0, d / 2 - 0.11, cz), r=0.02, seg=2))
    k.add("Dark", s.rbox((0.47, 0.21, 0.025), (0, d / 2 - 0.11, cz + 0.135), r=0.008, seg=1))
    for x in (-0.16, 0.16):
        k.add("Dark", s.rbox((0.03, 0.2, 0.15), (x, d / 2 - 0.1, cz - 0.17), r=0.006, seg=1, taper=(1, 1)))
    k.add("Metal", s.tube([(0.1, d / 2 - 0.1, cz - 0.13), (0.1, d / 2 - 0.08, 1.0), (0.05, d / 2 - 0.08, 0.5),
                           (0, by + 0.3, 0.38), (0, by + 0.25, 0.36)], 0.019, res=1, segments_per=4))
    k.add("Metal", s.tube([(-0.18, d / 2 - 0.2, cz - 0.08), (-0.2, d / 2 - 0.26, 1.55)], 0.003, res=0, segments_per=2))
    k.add("Wood", s.lathe([(0.0, -0.06), (0.014, -0.05), (0.016, 0.0), (0.0, 0.01)], seg=10, loc=(-0.2, d / 2 - 0.26, 1.55)))
    k.add("Metal", s.rbox((0.12, 0.01, 0.02), (-0.13, d / 2 - 0.2, cz - 0.06), r=0.003, seg=1, rot=(0, 0.3, 0)))   # the lever
    # the supply pipe in through the back panel from the wall behind
    k.add("Copper", s.tube([(-0.2, d / 2 - 0.08, cz + 0.06), (-0.31, d / 2 - 0.03, cz + 0.06), (-0.31, d / 2 + 0.01, cz + 0.06)],
                           0.011, res=1, segments_per=4, smooth=False))
    # the soil vent: a cast-iron pipe up the back corner from the bowl's outlet, clipped to the back panel, on up past
    # the walls to a cowl, stayed back to the wall behind
    vx, vy = -0.44, d / 2 - 0.06
    k.add("Dark", s.tube([(0.0, by + 0.26, 0.2), (-0.2, vy, 0.16), (vx, vy, 0.16), (vx, vy, 2.62)], 0.032, res=0,
                         segments_per=4, smooth=False))
    for z in (0.9, 1.75):                                                                 # pipe clips on the panel
        k.add("Metal", s.rcyl(0.04, 0.035, (vx, vy, z), seg=12, r=0.0))
        k.add("Metal", s.rbox((0.03, 0.05, 0.03), (vx, vy + 0.045, z), r=0.003, seg=1))
    k.add("Dark", s.rcyl(0.042, 0.06, (vx, vy, 1.3), seg=12, r=0.006, bevel_seg=1))       # a socket joint
    k.add("Dark", s.lathe([(0.034, 2.6), (0.045, 2.64), (0.045, 2.68), (0.036, 2.7)], seg=12, loc=(vx, vy, 0)))   # top socket
    for a in (0.0, TAU / 3, 2 * TAU / 3):                                                 # the cowl on three legs
        k.add("Metal", s.rbox((0.008, 0.008, 0.09), (vx + 0.04 * math.cos(a), vy + 0.04 * math.sin(a), 2.73), r=0.0))
    k.add("Metal", s.rcyl(0.105, 0.07, (vx, vy, 2.79), seg=16, r=0.0, radius2=0.012))     # the hood
    k.add("Metal", s.rcyl(0.048, 0.04, (vx, vy, 2.45), seg=12, r=0.0))                     # the stay's clamp
    k.add("Metal", flat((vx, vy + 0.045, 2.45), (vx, d / 2 + 0.2, 2.45), 0.03, 0.006, up=(0, 0, 1)))
    k.add("Metal", s.rbox((0.08, 0.008, 0.1), (vx, d / 2 + 0.2, 2.45), r=0.002, seg=1))   # the plate on the wall
    for dz in (-0.03, 0.03):
        k.add("Dark", screw((vx, d / 2 + 0.195, 2.45 + dz), "-Y"))
    # hook, roll
    k.add("Metal", s.tube([(w / 2 - 0.0, 0.2, 1.7), (w / 2 - 0.06, 0.2, 1.7), (w / 2 - 0.07, 0.2, 1.75)], 0.005, res=1, segments_per=3))
    k.add("Metal", s.rbox((0.006, 0.04, 0.06), (w / 2 - 0.002, 0.2, 1.7), r=0.002, seg=1))
    k.add("Metal", s.tube([(-w / 2, 0.35, 0.75), (-w / 2 + 0.09, 0.35, 0.75), (-w / 2 + 0.09, 0.47, 0.75), (-w / 2, 0.47, 0.75)],
                          0.003, res=0, smooth=False))
    k.add("Paper", s.rcyl(0.055, 0.1, (-w / 2 + 0.065, 0.41, 0.75), axis="Y", seg=14, r=0.006, bevel_seg=1))
    k.add("Box", s.rcyl(0.022, 0.104, (-w / 2 + 0.065, 0.41, 0.75), axis="Y", seg=10, r=0.0, bevel_seg=1))
    k.export("bunker_cubicle_toilet", pinned=meshfix.moving)


def drum_light(k, loc, r=0.29, h=0.88, name="Rust"):
    """A 200 l drum, lighter than bunker_parts.drum: the shell, two rolling hoops, the chimes, the bungs."""
    x, y, z = loc
    k.add(name, s.rcyl(r, h - 0.02, (x, y, z + h / 2), seg=18, r=0.008, bevel_seg=1))
    for zz in (0.012, h - 0.012):
        k.add(name, s.rcyl(r + 0.007, 0.022, (x, y, z + zz), seg=18, r=0.0))
    for f in (0.33, 0.66):
        k.add(name, s.rcyl(r + 0.011, 0.028, (x, y, z + f * h), seg=18, r=0.0))
    k.add("Dark", s.rcyl(0.03, 0.02, (x + r * 0.55, y, z + h + 0.002), seg=8, r=0.003, bevel_seg=1))


def bunker_cubicle_shower():
    """The washroom's shower cubicle, 1.1 x 1.1 m: rusty sheet walls 2.1 m high on four angle-iron corner posts that run
    on up to 2.25 m and carry a stand of angle iron and planks; a 200 l oil drum on it is the water tank (filled by
    hand), feeding through a gate valve and a pipe down to a shower rose; a pull cord on the valve lever. On the floor a
    galvanised tray with a raised lip and a drain, a slatted duckboard in it. Its door BodyDoor0 is a rusty sheet on a
    flat-bar frame, 0.6 m, with a pull outside and a slide bolt inside.
    Hinge: Blender +X (the door's own left; Unity -X); it opens forward (-Y). Moving: BodyDoor0, MetalDoor0 (frame and
    bolt), AccentHandleDoor0, DarkDoor0 (hinge leaves).
    Reads from 3-5 m: a rusty tin booth with a drum on top and its pipe down, the shiny tray edge at the door."""
    k = Kit()
    w, d, h, top = 1.1, 1.1, 2.1, 2.25
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * w / 2, sy * d / 2
            k.add("Metal", angle((x, y, 0.0), (x, y, top), w=0.045, t=0.005, up=(0, 1, 0),
                                 turn={(1, 1): 2, (-1, 1): 3, (-1, -1): 0, (1, -1): 1}[(sx, sy)]))
    dx0, dx1 = -0.3, 0.32
    k.add("Metal", angle((dx0, -d / 2, 0.0), (dx0, -d / 2, h), w=0.04, t=0.004, up=(0, 1, 0), turn=1))
    k.add("Metal", angle((dx1, -d / 2, 0.0), (dx1, -d / 2, h), w=0.04, t=0.004, up=(0, 1, 0), turn=0))
    for z in (h - 0.02, 0.12):
        for sx in (-1, 1):
            k.add("Metal", angle((sx * w / 2, -d / 2 + 0.03, z), (sx * w / 2, d / 2 - 0.03, z), w=0.035, t=0.004,
                                 up=(0, 0, 1), turn=1 if sx < 0 else 0))
        k.add("Metal", angle((-w / 2 + 0.03, d / 2, z), (w / 2 - 0.03, d / 2, z), w=0.035, t=0.004, up=(0, 0, 1), turn=1))
    k.add("Metal", angle((-w / 2 + 0.03, -d / 2, h - 0.02), (w / 2 - 0.03, -d / 2, h - 0.02), w=0.035, t=0.004,
                         up=(0, 0, 1), turn=0))
    # the walls: rusty sheet, the sides corrugated
    for sx in (-1, 1):   # crests outward
        k.add("Rust", s.place(corr_sheet(-d / 2 + 0.02, d / 2 - 0.02, 0.12, h, 0.0, amp=0.008, pitch=0.1, per=4),
                              (sx * (w / 2 + 0.0095), 0, 0), (0, 0, sx * math.pi / 2)))
    k.add("Rust", s.rbox((w + 0.01, 0.002, h - 0.12), (0, d / 2 + 0.0015, (h + 0.12) / 2), r=0.0008, seg=1))
    for x0, x1 in ((-w / 2 - 0.004, dx0 - 0.005), (dx1 + 0.005, w / 2 + 0.004)):
        k.add("Rust", s.rbox((x1 - x0, 0.002, h - 0.12), ((x0 + x1) / 2, -d / 2 - 0.0015, (h + 0.12) / 2), r=0.0008, seg=1))
    for x in (-0.52, 0.52):
        for z in (0.25, 0.75, 1.25, 1.75):
            k.add("Metal", rivet((x, -d / 2 - 0.0025, z), "-Y"))
    # the door: a rusty sheet on a flat-bar frame
    yf = -d / 2 - 0.006                       # the door sheet, in front of the doorway's angle jambs
    lw, lh = dx1 - dx0 - 0.03, 1.9
    xc = (dx0 + dx1) / 2
    k.add("BodyDoor0", s.rbox((lw, 0.002, lh), (xc, yf, 0.15 + lh / 2), r=0.0008, seg=1))
    for z in (0.17, 0.15 + lh / 2, 0.13 + lh):
        k.add("MetalDoor0", s.rbox((lw - 0.02, 0.006, 0.03), (xc, yf + 0.004, z), r=0.0015, seg=1))
    for x in (dx0 + 0.025, dx1 - 0.025):
        k.add("MetalDoor0", s.rbox((0.03, 0.0064, lh - 0.02), (x, yf + 0.004, 0.15 + lh / 2), r=0.0015, seg=1))
    for z in (0.35, 1.8):
        k.add("DarkDoor0", s.rbox((0.1, 0.004, 0.045), (dx1 - 0.05, yf - 0.003, z), r=0.0015, seg=1))
        k.add("Dark", s.rcyl(0.007, 0.07, (dx1 + 0.002, yf - 0.001, z), seg=8, r=0.0))
    k.add("AccentHandleDoor0", bp.rod((dx0 + 0.07, yf - 0.035, 0.95), (dx0 + 0.07, yf - 0.035, 1.1), 0.01, 10))
    for z in (0.95, 1.1):
        k.add("AccentHandleDoor0", bp.rod((dx0 + 0.07, yf + 0.002, z), (dx0 + 0.07, yf - 0.04, z), 0.007, 8))
    slide_bolt(k, dx0 + 0.11, yf + 0.007, 0.15 + lh / 2)
    k.add("Metal", s.rbox((0.03, 0.02, 0.04), (dx0 + 0.005, yf + 0.02, 0.15 + lh / 2), r=0.002, seg=1))   # the keep
    # the stand and the drum
    for sx in (-1, 1):
        k.add("Metal", angle((sx * w / 2, -d / 2, top), (sx * w / 2, d / 2, top), w=0.05, t=0.005, up=(0, 0, 1),
                             turn=1 if sx < 0 else 0))
    for i in range(5):
        k.add("Wood", s.rbox((w - 0.04, 0.17, 0.03), (0, -d / 2 + 0.12 + i * 0.215, top + 0.019), r=0.004, seg=1))   # on the angles' flat legs
    drum_light(k, (0.0, 0.12, top + 0.033))
    k.add("Metal", s.rcyl(0.025, 0.06, (0.0, 0.12, top + 0.003), seg=10, r=0.004, bevel_seg=1))
    k.add("Galv", s.tube([(0.0, 0.12, top - 0.017), (0.0, 0.12, top - 0.1), (0.0, 0.05, 2.12), (0.0, 0.0, 2.02)],
                         0.013, res=1, segments_per=4, smooth=False))
    k.add("Metal", s.rbox((0.06, 0.06, 0.07), (0.0, 0.12, top - 0.12), r=0.008, seg=1))                    # the valve
    k.add("Metal", s.rbox((0.22, 0.012, 0.02), (0.1, 0.12, top - 0.1), r=0.004, seg=1))                   # its lever
    k.add("Rope", s.tube([(0.2, 0.12, top - 0.1), (0.21, 0.1, 1.9), (0.2, 0.09, 1.55)], 0.004, res=0, segments_per=3))
    k.add("Metal", s.lathe([(0.012, 0.06), (0.014, 0.03), (0.07, 0.0), (0.075, -0.012), (0.0, -0.018)], seg=16,
                           loc=(0.0, -0.005, 1.99)))                                                    # the rose
    # the tray, its drain and the duckboard
    k.add("Galv", s.rbox((w - 0.06, d - 0.06, 0.012), (0, 0, 0.006), r=0.004, seg=1))
    for sx in (-1, 1):                         # the kerbs 1 mm inside the base's edge, standing in its top
        k.add("Galv", s.rbox((0.012, d - 0.062, 0.07), (sx * (w / 2 - 0.037), 0, 0.036), r=0.004, seg=1))
        k.add("Galv", s.rbox((w - 0.082, 0.012, 0.07), (0, sx * (d / 2 - 0.037), 0.036), r=0.004, seg=1))
    k.add("Dark", s.rcyl(0.04, 0.006, (0.25, 0.25, 0.013), seg=12, r=0.0, bevel_seg=1))
    k.add("Galv", s.rcyl(0.05, 0.006, (0.25, 0.25, 0.012), seg=12, r=0.0))
    for y in (-0.3, 0.3):
        k.add("Wood", s.rbox((0.85, 0.05, 0.03), (0, y, 0.025), r=0.004, seg=1))     # bearers sunk 2 mm into the tray
    for i in range(9):
        k.add("Wood", s.rbox((0.08, 0.92, 0.022), (-0.4 + i * 0.1, 0, 0.048), r=0.003, seg=1, vertical_only=True,
                             rot=(0, 0, 0.004 * (i % 3 - 1))))
    k.export("bunker_cubicle_shower", pinned=meshfix.moving)


# --------------------------------------------------------------------------- the blast gates

GATE_W, GATE_H = 3.45, 3.0       # clear opening, above the sill
WALL_T = 0.4
SILL = 0.08                      # the raised steel sill
LINER_W = 3.65                   # the jamb liner's inner width (the stop narrows it to GATE_W)
LINER_H = SILL + GATE_H + 0.05   # the liner's head (the stop drops it to the clear height)
HINGES = (0.5, 1.62, 2.74)       # the hinge barrels' middles
HINGE_R = 0.066                  # barrel radius (132 mm)


def gate_leaf(k, sx, has_wheel):
    """One blast leaf, modelled shut: it lies on the garage-side (+Y) face of the frame against the stop, its hinge
    edge at x = sx * 1.80 on three barrels at (sx * 1.84, 0.305), its leading edge meeting the other leaf at the middle;
    it opens toward the garage (+Y, the back). sx = +1: BodyDoorR0 (Blender +X), -1: BodyDoorL1 (Blender -X): with
    OpensAtBack the game's "left" is -transform.right, Blender -X (see home_kitchen.py). Followers are <Role>Door{n}
    with no side letter (Storage reads the number after "Door").
    The airlock face (-Y) is solid plate with its stiffening grid proud on it (the same steel, part of the body), two
    locking bars across both leaves in guides; the garage face is the plain blast plate."""
    n = 0 if sx > 0 else 1
    tag = "Door%d" % n
    body = "BodyDoor%s%d" % ("R" if sx > 0 else "L", n)
    x0, x1 = 0.006, 1.80                        # leading edge .. hinge edge
    y0, y1 = 0.23, 0.38                         # 150 mm plate: y0 toward the airlock, y1 toward the garage
    z0, z1 = SILL + 0.01, LINER_H + 0.03
    k.add(body, s.rbox((x1 - x0, y1 - y0, z1 - z0), (sx * (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), r=0.016, seg=2))
    # the stiffening grid on the airlock face, inside the clear opening: 100 mm box sections, 80 mm proud
    zg0, zg1 = SILL + 0.05, SILL + GATE_H - 0.04
    xs = (0.07, 0.62, 1.15, 1.66)
    for x in xs:
        k.add(body, s.rbox((0.1, 0.083, zg1 - zg0), (sx * x, y0 - 0.0385, (zg0 + zg1) / 2), r=0.006, seg=1))
    for z in (zg0 + 0.05, SILL + 1.56, zg1 - 0.05):
        for a, b in zip(xs, xs[1:]):
            k.add(body, cube((b - a - 0.096, 0.078, 0.1), (sx * (a + b) / 2, y0 - 0.036, z)))
    # hazard paint: the leading edge itself and a band on the garage face
    k.add("Stripe" + tag, s.rbox((0.003, y1 - y0 - 0.03, z1 - z0 - 0.04), (sx * (x0 - 0.0005), (y0 + y1) / 2, (z0 + z1) / 2), r=0.001, seg=1))
    k.add("Stripe" + tag, s.rbox((0.16, 0.003, z1 - z0 - 0.04), (sx * (x0 + 0.09), y1 + 0.0015, (z0 + z1) / 2), r=0.001, seg=1))
    # gaskets where the leaf seals on the stop: the hinge side and the head
    k.add("Rubber" + tag, s.rbox((0.07, 0.028, LINER_H - SILL - 0.06), (sx * 1.765, 0.217, (LINER_H + SILL) / 2), r=0.004, seg=1))
    k.add("Rubber" + tag, s.rbox((x1 - x0 - 0.12, 0.028, 0.04), (sx * (x0 + x1 - 0.12) / 2, 0.217, LINER_H - 0.025), r=0.004, seg=1))
    # hinge straps on the garage face, each wrapping round its barrel's leaf knuckle (the upper half)
    for z in HINGES:
        k.add("Metal" + tag, s.rbox((0.5, 0.035, 0.16), (sx * 1.58, y1 + 0.014, z + 0.09), r=0.008, seg=1))
        k.add("Metal" + tag, s.rbox((0.09, 0.12, 0.16), (sx * 1.80, 0.33, z + 0.09), r=0.008, seg=1))
        k.add("Metal" + tag, s.rcyl(HINGE_R, 0.17, (sx * 1.84, 0.305, z + 0.088), seg=12, r=0.01, bevel_seg=1))
    # the locking bars: 90 x 50 steel in guides on the grid, shot into the stop on the hinge side; the +X leaf's run on
    # over the leading edge into the -X leaf's keepers
    by0, by1 = y0 - 0.126, y0 - 0.076
    for bz in (SILL + 0.9, SILL + 2.12):
        xa = -0.1 if has_wheel else 0.13
        k.add("Metal" + tag, s.rbox((1.70 - xa, by1 - by0, 0.09), (sx * (xa + 1.70) / 2, (by0 + by1) / 2, bz), r=0.006, seg=1))
        for gx in (0.36, 0.88, 1.42):
            k.add("Metal" + tag, cube((0.09, 0.138, 0.14), (sx * gx, y0 - 0.066, bz)))
        if not has_wheel:
            k.add("Metal" + tag, cube((0.11, 0.14, 0.15), (sx * 0.065, y0 - 0.067, bz)))     # the keeper for the other bar
    if has_wheel:
        wx, wz, wy = sx * 0.88, SILL + 1.5, y0 - 0.25
        k.add("Metal" + tag, s.rbox((0.26, 0.155, 0.34), (wx, y0 - 0.0745, wz), r=0.02, seg=2))               # the gearbox
        k.add("Metal" + tag, bp.rod((wx, y0 - 0.14, wz), (wx, wy, wz), 0.026, 10))                       # spindle
        k.add("Metal" + tag, ring((wx, wy, wz), 0.26, 0.02, "Y", 16))
        k.add("Metal" + tag, s.rcyl(0.055, 0.05, (wx, wy, wz), axis="Y", seg=12, r=0.006, bevel_seg=1))
        for a in (0.3, 0.3 + TAU / 3, 0.3 + 2 * TAU / 3):
            k.add("Metal" + tag, bp.rod((wx, wy, wz), (wx + 0.25 * math.cos(a), wy, wz + 0.25 * math.sin(a)), 0.012, 8))
        for za, zb in ((wz + 0.17, SILL + 2.12 - 0.045), (wz - 0.17, SILL + 0.9 + 0.045)):              # links to the bars
            k.add("Metal" + tag, cube((0.06, 0.04, abs(zb - za) + 0.02), (wx + sx * 0.08, y0 - 0.1, (za + zb) / 2)))
    else:                                                                                                  # drop bolts
        bx = sx * 0.36
        for za, zb in ((SILL + 2.3, SILL + GATE_H + 0.03), (SILL + 0.72, SILL - 0.01)):
            k.add("Metal" + tag, bp.rod((bx, y0 - 0.1, za), (bx, y0 - 0.1, zb), 0.022, 10))
            k.add("Metal" + tag, cube((0.08, 0.138, 0.07), (bx, y0 - 0.066, (za + zb) / 2)))
            k.add("Metal" + tag, bp.rod((bx, y0 - 0.12, za), (bx - sx * 0.12, y0 - 0.16, za), 0.014, 8))


def bunker_blast_gate():
    """The pre-war blast gates from the airlock into the garage: a steel bulkhead that fills the airlock's 8 m wide
    opening between the old concrete walls (0.4 m deep, Blender x -4..4), the gates in its middle.

    The real thing: a heavy steel box frame 0.42 m deep lining the whole reveal (150 mm face), a stop inside it (100 mm,
    at the garage end) that the leaves shut against, so the reveal steps; on the airlock side a second frame ring (250 mm
    face, 70 mm proud) with the hazard paint and anchor bolts; either side a bulkhead of rusty plate on a box frame with
    seam straps on both faces. A raised steel sill 80 mm high with a sloped nose runs through under the leaves. Two
    leaves of 150 mm plate, 1.79 x 3.1 m each, with a grid of 100 mm box stiffeners proud on the airlock face, hung on
    three 132 mm barrel hinges each (a frame knuckle on a bracket under a leaf knuckle on a wrapped strap, one pin).
    Two 90 x 50 locking bars run across both leaves in guides, shot into the stop; the +X leaf's hand wheel drives
    them through a gearbox, the -X leaf has drop bolts into the sill and head. Gaskets on the sealing faces. Old and
    worn: the paint and wear are the materials' (Stripe, Metal, Rust).
    Hinges: BodyDoorR0 (followers MetalDoor0, StripeDoor0, RubberDoor0; the wheel leaf) at Blender +X on the axis
    (1.84, 0.305), BodyDoorL1 (followers ...Door1) at -X (-1.84, 0.305) - with OpensAtBack Storage's left is Blender -X;
    modelled shut, opening toward +Y (the back: PropOpening.OpensAtBack). Clear opening 3.45 x 3.0 m above the sill.
    Reads from 3-5 m (and 6): from the airlock the massive striped frame, the deep stepped reveal, the thick sill and
    the stiffened grey leaves crossed by two heavy bars with the wheel; from the garage the blast plates and three big
    hinge barrels a side."""
    k = Kit()
    fw = 0.15
    ow = LINER_W + 2 * fw
    frame = cube((ow, WALL_T + 0.02, H), (0, 0, H / 2))
    frame = s.boolean(frame, cube((LINER_W, 1.0, LINER_H + 0.3), (0, 0, (LINER_H - 0.3) / 2)))
    k.add("Metal", s.bevel_edges(frame, 0.008, seg=1))
    stop = cube((LINER_W + 0.01, 0.155, LINER_H + 0.005), (0, 0.1275, (LINER_H + 0.005) / 2))      # y 0.05..0.205
    stop = s.boolean(stop, cube((GATE_W, 1.0, 2 * (SILL + GATE_H)), (0, 0.1275, 0)))
    k.add("Metal", s.bevel_edges(stop, 0.006, seg=1))
    rw, ry = 0.25, -(WALL_T / 2 + 0.01) - 0.032           # the airlock-side ring: 250 mm face, 70 mm proud
    ringf = cube((LINER_W + 2 * rw, 0.07, H), (0, ry, H / 2))
    ringf = s.boolean(ringf, cube((LINER_W, 1.0, 2 * LINER_H), (0, ry, 0)))
    k.add("Metal", s.bevel_edges(ringf, 0.012, seg=1))
    # the raised sill: a sloped nose on both sides, through under the leaves
    k.add("Metal", sweep_x([-LINER_W / 2 - 0.004, LINER_W / 2 + 0.004],
                           lambda x: [(-0.30, 0.0), (0.44, 0.0), (0.40, SILL), (-0.24, SILL)]))
    k.add("Stripe", s.rbox((GATE_W, 0.05, 0.003), (0, -0.215, SILL + 0.0012), r=0.001, seg=1))
    fy = ry - 0.035                                        # the ring's face
    for sx in (-1, 1):
        k.add("Stripe", s.rbox((rw - 0.05, 0.003, H - 0.03), (sx * (LINER_W / 2 + rw / 2), fy - 0.002, (H - 0.03) / 2),
                               r=0.001, seg=1))
        for i in range(7):
            k.add("Metal", nut((sx * (LINER_W / 2 + rw - 0.014), fy - 0.004, 0.2 + i * 0.47), "-Y", r=0.013, h=0.014))
        for bz in (SILL + 0.9, SILL + 2.12):              # the keepers the bars shoot into
            k.add("Metal", cube((0.06, 0.1, 0.16), (sx * (GATE_W / 2 - 0.02), 0.105, bz)))
    k.add("Stripe", s.rbox((LINER_W, 0.003, H - LINER_H - 0.03), (0, fy - 0.002, (LINER_H + H) / 2), r=0.001, seg=1))
    # the bulkheads either side: plate boxes with seam straps on both faces
    for sx in (-1, 1):
        x0, x1 = ow / 2 - 0.01, L / 2 - 0.005
        k.add("Rust", s.rbox((x1 - x0, WALL_T - 0.01, H - 0.002), (sx * (x0 + x1) / 2, 0, H / 2), r=0.008, seg=1))
        for side in (-1, 1):
            yv = side * (WALL_T / 2 + 0.001)
            for x in (2.65, 3.3, 3.93):
                k.add("Metal", cube((0.1, 0.012, H - 0.004), (sx * x, yv, H / 2)))
            for z in (0.06, 1.6, H - 0.06):
                k.add("Metal", cube((x1 - x0 - 0.02, 0.012, 0.1), (sx * (x0 + x1) / 2, yv + side * 0.0025, z)))
    # hinge brackets and the frame's knuckles (the lower half of each barrel), the pin through both
    for sx in (-1, 1):
        for z in HINGES:
            k.add("Metal", s.rbox((0.16, 0.13, 0.16), (sx * 1.93, WALL_T / 2 + 0.065, z - 0.09), r=0.01, seg=1))   # the bracket
            k.add("Dark", s.rcyl(HINGE_R, 0.17, (sx * 1.84, 0.305, z - 0.088), seg=12, r=0.01, bevel_seg=1))
            k.add("Dark", s.rcyl(0.026, 0.4, (sx * 1.84, 0.305, z), seg=8, r=0.003, bevel_seg=1))              # the pin
            k.add("Dark", s.rcyl(0.04, 0.03, (sx * 1.84, 0.305, z + 0.2), seg=8, r=0.005, bevel_seg=1))       # its head
            for dz in (-0.13, -0.05):
                k.add("Metal", nut((sx * 1.97, WALL_T / 2 + 0.131, z + dz), "Y", r=0.016, h=0.012))
        gate_leaf(k, sx, has_wheel=sx > 0)
    k.export("bunker_blast_gate", pinned=meshfix.moving)


# --------------------------------------------------------------------------- the tarp across a closed room

def bunker_tarp_curtain():
    """A tarp hung across a 3.2 m opening of a room not open yet, on the -Y face of the wall (the wall face at y -0.1).

    The real thing: a 3.5 x 2.4 m canvas tarp clipped every 0.35 m to a steel wire strung at 2.4 m between two eye bolts
    in the wall either side of the opening; the wire sags a little under it, the tarp droops between the clips, hangs in
    loose, uneven folds bunched toward one end, a few deep ones hanging from single clips, pools on the floor, held down
    by two bricks on its hem; the left bottom corner is hitched up short, off the floor.
    Reads from 3-5 m: a sagging folded sheet closing the opening, the scalloped top edge on the wire, the bricks on the
    hem."""
    k = Kit(soft={"Canvas": 80.0})
    rnd = random.Random(41)
    W, ty = 3.5, -0.17
    cols, rows = 54, 6
    span = 1.78
    # clips: wide apart on the left, the tarp bunched up toward the right end of the wire
    clips, x = [], -W / 2 + 0.05
    while x < W / 2 - 0.04:
        clips.append(x + rnd.uniform(-0.03, 0.03))
        x += 0.46 if x < -0.3 else (0.34 if x < 0.8 else 0.22)
    clips.append(W / 2 - 0.05)
    sags = [rnd.uniform(0.02, 0.075) for _ in clips]

    def wire_z(x):
        return 2.4 - 0.022 * (1 - (x / span) ** 2)

    def droop(x):
        for j in range(len(clips) - 1):
            a, b = clips[j], clips[j + 1]
            if a <= x <= b:
                f = (x - a) / (b - a)
                return sags[j] * (b - a) / 0.4 * math.sin(math.pi * f) ** 1.3
        return 0.0

    ph = [rnd.uniform(0, TAU) for _ in range(8)]
    # a few deep folds hanging from single clips, the rest of the cloth between them shallower and uneven
    deep = [(clips[i] + rnd.uniform(-0.04, 0.04), rnd.uniform(0.05, 0.085), rnd.uniform(0.08, 0.14))
            for i in sorted(rnd.sample(range(1, len(clips) - 1), 4))]
    # the fold phase: a local pitch that wanders irregularly, and shortens where the cloth is bunched
    xs = [-W / 2 + W * i / cols for i in range(cols + 1)]
    phase, acc = [], 0.0
    for i, x in enumerate(xs):
        pitch = 0.36 * (1 + 0.35 * math.sin(1.3 * x + ph[0]) + 0.22 * math.sin(3.7 * x + ph[6])) \
            * (1.0 if x < 0.6 else 1.0 - 0.38 * min(1.0, (x - 0.6) / 1.0))
        if i:
            acc += TAU * (xs[i] - xs[i - 1]) / pitch
        phase.append(acc)
    bm = bmesh.new()
    grid = []
    for j in range(rows + 2):
        t = min(1.0, j / rows)
        row = []
        for i, x in enumerate(xs):
            bunch = 1.0 + 0.7 * max(0.0, (x - 0.6) / 1.15)
            n_ = (0.5 + 0.5 * math.sin(2.3 * x + ph[1]) * math.sin(0.9 * x + ph[3])) * (0.6 + 0.4 * math.sin(5.1 * x + ph[7]))
            amp = (0.008 + 0.03 * t) * (0.2 + 1.3 * n_) * bunch
            wander = 1.6 * t * math.sin(0.8 * x + ph[2]) + 0.9 * t * t * math.sin(2.7 * x + ph[7])   # folds run off the vertical
            yy = ty + amp * math.sin(phase[i] + wander) + 0.045 * t * math.sin(x * 1.1 + ph[3]) - 0.03 * t * t * max(0.0, x - 0.9)
            for dx, dd, dw in deep:                  # a deep fold: pulled out toward the room, widening as it falls
                ww = dw * (0.6 + 0.8 * t)
                yy -= dd * (0.08 + 0.92 * t) * math.exp(-((x - dx - 0.12 * t * t) / ww) ** 2)
            zt = wire_z(x) - 0.035 - droop(x) * (1 - t)
            z = zt * (1 - t) + (0.012 + 0.03 * max(0.0, math.sin(1.7 * x + ph[4]))) * t
            # the left bottom corner hitched up short (caught on itself), no flare: the hem lifts off the floor
            lift = 0.3 * min(1.0, max(0.0, (-1.05 - x) / 0.7)) ** 1.5
            if j == rows + 1:                        # the hem pooled on the floor, more where the cloth is bunched
                pool = 1.0 - min(1.0, lift / 0.12)
                z = 0.004 * pool + (zt * (1 - t) + 0.012 * t + lift - 0.02) * (1 - pool)
                yy = ty - (0.06 + 0.07 * bunch * (0.5 + 0.5 * math.sin(x * 2.1 + ph[5]))) * pool + (yy - ty) * (1 - pool) - 0.01 * (1 - pool)
            else:
                z += lift * t ** 2
            row.append(bm.verts.new((x, yy, z)))
        grid.append(row)
    for j in range(rows + 1):
        for i in range(cols):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    bm.normal_update()
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.003)
    k.add("Canvas", bm)
    # the wire, eye bolts, clips
    k.add("Metal", s.tube([(x, ty, wire_z(x)) for x in (-span, -0.9, 0.0, 0.9, span)], 0.003, res=0, segments_per=6))
    for sx in (-1, 1):
        k.add("Metal", ring((sx * span, ty + 0.0, 2.4), 0.016, 0.004, "X", 10))
        k.add("Metal", bp.rod((sx * span, ty + 0.014, 2.4), (sx * span, -0.06, 2.4), 0.006, 8))
        k.add("Metal", nut((sx * span, -0.105, 2.4), "-Y", r=0.012, h=0.008))
    for x in clips:
        zc = wire_z(x)
        k.add("Metal", cube((0.03, 0.022, 0.045), (x, ty, zc - 0.022)))
        k.add("Metal", bp.rod((x, ty, zc - 0.002), (x, ty, zc + 0.006), 0.004, 6))
    # two bricks on the hem
    for x, yaw in ((-0.7, 0.25), (1.05, -0.4)):
        k.add("Blocks", s.rbox((0.215, 0.102, 0.065), (x, ty - 0.1, 0.0385), r=0.006, seg=1, rot=(0, 0, yaw)))
    k.export("bunker_tarp_curtain")


# --------------------------------------------------------------------------- wiring

def bunker_cable_run():
    """A 4 m piece of the team's wiring along a wall at ceiling height (the wall face at y +0.035, the run at z 3.0-3.1).

    The real thing: a 20 mm galvanised steel conduit on saddle clips every 0.8 m with a coupler, and under it three
    cables of different sizes bundled with black zip ties to adhesive-base clips screwed to the wall; one steel junction
    box on the conduit with a screwed lid, a gland under it and a drop of cable down the wall, clipped, to a switch box
    at 1.35 m. The run continues into the next piece at both ends.
    Reads from 3-5 m: the grey line of conduit under the ceiling with the sagging black bundle under it, the box and
    the cable dropping to the switch."""
    k = Kit()
    wy = 0.035
    cz, cy = 3.08, wy - 0.012
    k.add("Galv", bp.rod((-2.0, cy, cz), (0.88, cy, cz), 0.0105, 12), bp.rod((0.96, cy, cz), (2.0, cy, cz), 0.0105, 12))   # into the box
    k.add("Galv", s.rcyl(0.0135, 0.05, (-0.6, cy, cz), axis="X", seg=12, r=0.002, bevel_seg=1))
    for x in (-1.6, -0.8, 0.0, 1.6):
        arc = [(x, wy - 0.012 - 0.0125 * math.sin(a), cz + 0.0125 * math.cos(a)) for a in [math.pi * i / 6 for i in range(7)]]
        k.add("Metal", s.tube(arc, 0.0022, res=0, smooth=True, segments_per=2))
        for dz in (0.019, -0.019):
            k.add("Metal", cube((0.012, 0.012, 0.014), (x, wy - 0.006, cz + dz)))          # the saddle's feet, on the wall
    # the bundle: three cables, clips every 0.8 m, sagging between
    bz = 3.02
    clips = [-1.95, -1.2, -0.4, 0.4, 1.2, 1.95]
    for n, (dy, dz, r) in enumerate(((-0.009, 0.0, 0.0058), (-0.02, -0.004, 0.0048), (-0.012, -0.011, 0.0042))):
        pts = []
        for a, b in zip(clips, clips[1:]):
            pts.append((a, wy + dy, bz + dz))
            pts.append(((a + b) / 2, wy + dy - 0.003, bz + dz - 0.016 - 0.003 * n))
        pts.append((clips[-1], wy + dy, bz + dz))
        pts = [(-2.0, wy + dy, bz + dz)] + pts[1:-1] + [(2.0, wy + dy, bz + dz)]
        k.add("Rubber", s.tube(pts, r, res=1, smooth=True, segments_per=2))
    for x in clips[1:-1]:
        k.add("Dark", s.rbox((0.022, 0.004, 0.022), (x, wy - 0.002, bz - 0.004), r=0.002, seg=1))
        k.add("Dark", s.loft([(0, 0.019, 0.016, 2.0, 0, 0), (0.005, 0.019, 0.016, 2.0, 0, 0)], seg=8, axis="X",
                             loc=(x - 0.0025, wy - 0.014, bz - 0.005)))
        k.add("Dark", s.rbox((0.006, 0.006, 0.01), (x, wy - 0.033, bz - 0.005), r=0.001, seg=1))      # the tie's head
    # the junction box, its drop and the switch
    jx = 0.92
    k.add("Metal", s.rbox((0.1, 0.05, 0.1), (jx, wy - 0.025, cz - 0.01), r=0.006, seg=1))
    k.add("Metal", s.rbox((0.106, 0.008, 0.106), (jx, wy - 0.052, cz - 0.01), r=0.003, seg=1))
    for dx in (-0.04, 0.04):
        for dz in (-0.04, 0.04):
            k.add("Dark", screw((jx + dx, wy - 0.056, cz - 0.01 + dz), "-Y"))
    k.add("Dark", s.rcyl(0.01, 0.025, (jx, wy - 0.025, cz - 0.07), seg=8, r=0.002, bevel_seg=1))
    k.add("Rubber", s.tube([(jx, wy - 0.025, cz - 0.07), (jx + 0.005, wy - 0.012, 2.6), (jx + 0.0, wy - 0.008, 2.0),
                            (jx - 0.004, wy - 0.008, 1.6), (jx, wy - 0.02, 1.38)], 0.005, res=1, segments_per=4))   # into the switch box
    for z in (2.5, 2.0, 1.6):
        k.add("Dark", s.rbox((0.018, 0.012, 0.012), (jx + 0.001, wy - 0.008, z), r=0.002, seg=1))
    k.add("Metal", s.rbox((0.08, 0.045, 0.08), (jx, wy - 0.0225, 1.35), r=0.005, seg=1))
    k.add("Dark", s.rbox((0.012, 0.025, 0.03), (jx, wy - 0.055, 1.355), r=0.003, seg=1, rot=(0.35, 0, 0)))
    k.export("bunker_cable_run")


# --------------------------------------------------------------------------- the old facility's shell
# The pre-war building the team moved into, poured in place: a room's floor slab and its ceiling (8 x 8 m, one per room,
# centred on the room), the outer walls round the rooms and the building's front over the blast gates as one sees it
# from the garage (the sewer). Board-formed concrete: the faces are cut into form panels, each standing a millimetre
# or three out of the backing, with a 3 mm joint between neighbours; the lower walls painted in the old facility's
# grey-green with a dark line over the paint and a dark skirting.

SLAB = 0.2           # the floor slab under z = 0
OUTER_T = 0.4        # the outer walls' concrete behind their inner face (as deep as the blast gates' wall, WALL_T)
FORM_GAP = 0.003     # a joint between two form panels
DADO = 1.6           # the paint's top
SPRING, RISE = 4.2, 2.8   # the camp hall's vault: SewerHall.Springing[1], sewer.py HALL_HEIGHTS[1]


def panel(name, k, u0, u1, v0, v1, place, off, back=0.02):
    """One form panel between u0..u1 (along) and v0..v1 (up), its face `off` out of the backing's plane, `back` into it."""
    k.add(name, place(u0, u1, v0, v1, -off, back))


def bunker_outer_wall():
    """An outer wall of the old facility: 8 m along X, 3.2 m floor to ceiling, its inner face at y = 0 looking -Y (into
    the room), 0.4 m of concrete behind it (y 0..0.4). Board-formed in 1 x 1.6 m panels, the
    lower panels painted grey-green up to 1.6 m with a dark line over the paint and a dark skirting, a galvanised
    conduit on saddles along the top (it runs on round the rooms and through the partitions). From 3-5 m: the two-tone
    wall, the panel grid, the line of the conduit under the ceiling."""
    k = Kit()
    rnd = random.Random(61)
    k.add("Poured", cube((L, OUTER_T - 0.004, H), (0, (0.004 + OUTER_T) / 2, H / 2)))      # the backing: y 0.004..0.4

    def place(u0, u1, v0, v1, out, back):
        return cube((u1 - u0, back - out, v1 - v0), ((u0 + u1) / 2, (out + back) / 2, (v0 + v1) / 2))
    cols, rows = 8, (0.0, DADO, H)
    for i in range(cols):
        a, b = -L / 2 + L * i / cols, -L / 2 + L * (i + 1) / cols
        ga = FORM_GAP / 2 if i > 0 else 0.0          # (the wall's ends meet the next wall or a partition: no joint there)
        gb = FORM_GAP / 2 if i < cols - 1 else 0.0
        for r in range(2):
            z0, z1 = rows[r] + (FORM_GAP / 2 if r else 0.0), rows[r + 1] - (0.0 if r else FORM_GAP / 2)
            off = rnd.uniform(0.0008, 0.0035)
            panel("Paint" if r == 0 else "Poured", k, a + ga, b - gb, z0, z1, place, off)
    k.add("Dark", cube((L - 0.002, 0.016, 0.03), (0, 0.002, DADO + 0.01)))               # the line over the paint
    k.add("Dark", cube((L - 0.002, 0.016, 0.13), (0, 0.002, 0.055)))                      # the skirting (down into the slab)
    # the conduit under the ceiling on saddles every metre
    cz, cy, cr = H - 0.25, -0.032, 0.0125
    k.add("Galv", bp.rod((-L / 2, cy, cz), (L / 2, cy, cz), cr, 10))
    for i in range(8):
        x = -L / 2 + 0.5 + i
        k.add("Galv", s.rbox((0.022, 0.032, 0.05), (x, cy + 0.017, cz), r=0.003, seg=1))
        k.add("Dark", screw((x, cy + 0.0005, cz + 0.016), "-Y"))
    k.export("bunker_outer_wall")


def bunker_floor():
    """A room's floor: the old facility's slab, 8 x 8 m centred on the origin, its top at z = 0, 0.2 m deep, saw-cut into
    four 4 x 4 m bays (6 mm joints, 8 mm deep), each bay a little off true as poured."""
    k = Kit()
    rnd = random.Random(23)
    k.add("Screed", cube((L, L, SLAB - 0.008), (0, 0, -0.008 - (SLAB - 0.008) / 2)))
    g = 0.003
    for i in range(2):
        for j in range(2):
            x0, x1 = -L / 2 + i * L / 2 + (g if i else 0.0), -L / 2 + (i + 1) * L / 2 - (0.0 if i else g)
            y0, y1 = -L / 2 + j * L / 2 + (g if j else 0.0), -L / 2 + (j + 1) * L / 2 - (0.0 if j else g)
            top = -rnd.uniform(0.0, 0.0015) if (i, j) != (0, 0) else 0.0
            k.add("Screed", cube((x1 - x0, y1 - y0, top + 0.03), ((x0 + x1) / 2, (y0 + y1) / 2, (top - 0.03) / 2)))
    k.export("bunker_floor")


def bunker_ceiling():
    """A room's ceiling: the old facility's slab over the 8 x 8 m room (its underside at 3.2 m, the same height the
    partitions reach), board-formed in 7 x 3 panels, a galvanised conduit across its middle to a cast junction box. From
    3-5 m: the panel grid overhead, the conduit's line through the room and on through the walls."""
    k = Kit()
    rnd = random.Random(41)
    k.add("Poured", cube((L, L, 0.25), (0, 0, H + 0.004 + 0.125)))                      # the backing: 3.204..3.454

    def place(u0, u1, v0, v1, out, back):     # u along x, v along y; out/back below/above the underside
        return cube((u1 - u0, v1 - v0, back - out), ((u0 + u1) / 2, (v0 + v1) / 2, H + (out + back) / 2))
    nx, ny = 7, 3
    for i in range(nx):
        for j in range(ny):
            u0, u1 = -L / 2 + L * i / nx + (FORM_GAP / 2 if i else 0.0), -L / 2 + L * (i + 1) / nx - (FORM_GAP / 2 if i < nx - 1 else 0.0)
            v0, v1 = -L / 2 + L * j / ny + (FORM_GAP / 2 if j else 0.0), -L / 2 + L * (j + 1) / ny - (FORM_GAP / 2 if j < ny - 1 else 0.0)
            panel("Poured", k, u0, u1, v0, v1, place, rnd.uniform(0.001, 0.0035))
    # the conduit across the room (through the partitions at its ends) on saddles, to the junction box in the middle
    cz, cr = H - 0.032, 0.0125
    for sx in (-1, 1):
        k.add("Galv", bp.rod((sx * L / 2, 0, cz), (sx * 0.05, 0, cz), cr, 10))
        for x in (0.6, 1.6, 2.6, 3.6):
            k.add("Galv", s.rbox((0.022, 0.05, 0.034), (sx * x, 0, cz + 0.017), r=0.003, seg=1))
    k.add("Galv", s.rcyl(0.055, 0.05, (0, 0, H - 0.027), seg=12, r=0.004, bevel_seg=1))      # the junction box
    k.add("Galv", s.rcyl(0.062, 0.008, (0, 0, H - 0.054), seg=12, r=0.002, bevel_seg=1))     # its lid
    for a in range(4):
        q = TAU * (a + 0.5) / 4
        k.add("Dark", screw((0.045 * math.cos(q), 0.045 * math.sin(q), H - 0.06), "-Z"))
    k.export("bunker_ceiling")


def bunker_lamp():
    """A room's lamp, its origin on the floor under it: a rose on the slab, a rubber cord 0.65 m down, an enamel industrial
    shade, the bulb in a wire guard. From 3-5 m: the white shade low over a table on a thin black line, its bright bulb."""
    k = Kit()
    # a rose on the slab, the cord, a cast cap, the enamel shade (a shell, open below), the bulb and its guard
    k.add("Galv", s.rcyl(0.05, 0.03, (0, 0, H - 0.013), seg=14, r=0.006, bevel_seg=1))
    k.add("Rubber", bp.rod((0, 0, H + 0.02), (0, 0, 2.555), 0.0045, 8))
    k.add("Metal", s.rcyl(0.032, 0.05, (0, 0, 2.54), seg=12, r=0.006, bevel_seg=1))
    shade = [(0.03, 2.53), (0.07, 2.52), (0.15, 2.48), (0.2, 2.42), (0.205, 2.41), (0.2, 2.407),
             (0.145, 2.47), (0.068, 2.51), (0.028, 2.518)]
    k.add("Enamel", s.lathe(shade, seg=24))
    k.add("Metal", s.rcyl(0.022, 0.035, (0, 0, 2.5), seg=10, r=0.003, bevel_seg=1))       # the socket
    k.add("Glow", s.lathe([(0.0, 2.485), (0.026, 2.477), (0.034, 2.455), (0.03, 2.435), (0.016, 2.423), (0.0, 2.42)], seg=14))
    for a in (0.0, math.pi / 2):                                                              # the guard: two hoops under the bulb
        c, sn = math.cos(a), math.sin(a)
        pts = [(c * 0.19 * math.cos(t), sn * 0.19 * math.cos(t), 2.415 - 0.05 * math.sin(t))
               for t in [math.pi * i / 10 for i in range(11)]]
        k.add("Metal", s.tube(pts, 0.003, res=1, smooth=True, segments_per=2))
    k.add("Metal", ring((0, 0, 2.414), 0.192, 0.003, "Z", 24))
    k.export("bunker_lamp")


def slab_xz(pts, y0, y1):
    """A slab standing in the XZ plane between y0 and y1, its outline pts [(x, z), ...] (counter-clockwise from -Y)."""
    bm = bmesh.new()
    a = [bm.verts.new((x, y0, z)) for x, z in pts]
    b = [bm.verts.new((x, y1, z)) for x, z in pts]
    n = len(pts)
    for i in range(n):
        bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(list(reversed(a)))
    bm.faces.new(b)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def bunker_front():
    """The building's front over the blast gates as one sees it from the garage (the sewer's bay): the old facility's
    concrete filling the bay's end from the gates' top (3.2 m) up into the vault (its top 0.3 m over the vault's edge
    arch, out of sight; the hall's arch and columns there are dropped), in the blast gates' frame (Blender x -4..4, y -0.2..0.2, the
    garage at +Y). On its garage face: a cast lintel over the gates, the pour's lift lines, a louvred vent and a rusty
    pipe coming down out of the vault into the wall. From the car: a grey wall closing the vault, the heavy lintel and
    the dark vent."""
    k = Kit()

    def top(x):
        return SPRING + 0.3 + RISE * math.sqrt(max(0.0, 1.0 - (x / 4.0) ** 2))
    xs = [4.0 * math.cos(math.pi * i / 24) for i in range(25)]                              # 4 .. -4 over the crown
    k.add("Poured", slab_xz([(-4.0, H), (4.0, H)] + [(x, top(x)) for x in xs], -0.2, 0.2))
    fy = 0.2                                                                                  # the garage face
    k.add("Poured", s.rbox((L - 0.02, 0.07, 0.4), (0, fy + 0.025, H + 0.2), r=0.012, seg=1))   # the lintel
    for z in (4.6, 5.8):                                                                      # the lift lines
        w = 4.0 * math.sqrt(max(0.0, 1.0 - ((z - SPRING) / RISE) ** 2)) if z > SPRING else 4.0
        k.add("Poured", cube((2 * w - 0.1, 0.012, 0.025), (0, fy + 0.002, z)))
    # the vent: a steel frame, louvres slanted down, the dark duct behind
    vz = 5.0
    k.add("Dark", cube((0.96, 0.02, 0.56), (0, fy + 0.0, vz)))
    for sx in (-1, 1):
        k.add("Rust", s.rbox((0.05, 0.06, 0.66), (sx * 0.505, fy + 0.02, vz), r=0.004, seg=1))
    for sz in (-1, 1):
        k.add("Rust", s.rbox((1.06, 0.06, 0.05), (0, fy + 0.02, vz + sz * 0.305), r=0.004, seg=1))
    for i in range(6):
        k.add("Rust", s.rbox((0.96, 0.004, 0.1), (0, fy + 0.022, vz - 0.23 + i * 0.092), r=0.001, seg=1, rot=(0.7, 0, 0)))
    # the pipe: down out of the vault, a bend into the wall over the lintel, on two brackets
    px, py = -3.4, fy + 0.11
    k.add("Rust", s.tube([(px, py, top(px) + 0.2), (px, py, 3.95), (px, py - 0.02, 3.86), (px, fy - 0.02, 3.84)], 0.05,
                         res=1, segments_per=3))
    for z in (4.4, 5.3):
        k.add("Metal", s.rbox((0.13, 0.12, 0.03), (px, fy + 0.055, z), r=0.004, seg=1))
    k.export("bunker_front")


if __name__ == "__main__":
    bp.run([bunker_wall_blocks, bunker_wall_blocks_solid, bunker_wall_plywood, bunker_wall_steel, bunker_wall_washroom,
            bunker_cubicle_toilet, bunker_cubicle_shower, bunker_blast_gate, bunker_tarp_curtain, bunker_cable_run,
            bunker_outer_wall, bunker_floor, bunker_ceiling, bunker_lamp, bunker_front])
