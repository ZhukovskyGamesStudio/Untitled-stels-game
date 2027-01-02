"""What the people of the bunker leave behind them, a set a room (CampPieceKind.Traces…): papers and photographs on the
walls, boots and coats by the way out, a robot's leg in pieces on a sheet, washing on a line, firewood by the stove, dirt
trodden in where they walk, oil where they work, their wiring tied to the old facility's conduit. The papers' and marks' pictures: Tools/Art/generate_bunker_papers.py.

    blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_traces.py -- [models root] [names]

A set's origin is its room's middle on the floor; everything here is given as the plan has it (CampPlan, hall-local less the
room's middle): u toward the gates, w across, z up. A model's X and Y are those negated (the import mirrors X).
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_parts as bp  # noqa: E402
import shapes as s  # noqa: E402
from bunker_ops import mug  # noqa: E402

OUTER, INNER = 3.994, 3.897     # the outer walls' faces and the partitions', from the room's middle
PLAN, TARGETS, TALLY, CHILD, CREW, FACE, ROBOT, BLUEPRINT, CITY, CALENDAR, SEA, LIST, BAND, CARD, DARTS, NOTES = range(16)
DIRT, STEPS, SPILL, CHALK, PAINT, SCRAPES = range(6)


def at(u, w, z=0.0):
    return Vector((-u, -w, z))


class Set(bp.Kit):
    """A room's things. Nothing is repaired or pulled together (they hang on walls and lie on floors of other models)."""

    def __init__(self):
        super().__init__()
        self.flat = {}          # part name -> [(a lone face's middle, the way it looks)]
        self.pictures = {}      # part name -> [(centre, right, up, half sizes, cell)]

    def picture(self, part, centre, right, up, w, h, cell):
        """A flat picture: `right` and `up` as whoever looks at it sees them (model axes)."""
        bm = bmesh.new()
        r, t = right.normalized() * w / 2, up.normalized() * h / 2
        bm.faces.new([bm.verts.new(centre + a * r + b * t) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        self.add(part, bm)
        self.flat.setdefault(part, []).append((centre.copy(), right.cross(up).normalized()))
        self.pictures.setdefault(part, []).append((centre, right.normalized(), up.normalized(), w, h, cell))

    def paper(self, wall, along, z, w, h, cell, tilt=0.0, off=0.014, part="Print", tape=True):
        """A paper on a wall: '-u', '+u', '-w', '+w' (outer) or the same with 'i' (a partition); `along` the wall in the room's axes."""
        d = (INNER if wall.endswith("i") else OUTER) - off
        sign = -1 if wall[0] == "-" else 1
        c = at(sign * d, along, z) if wall[1] == "u" else at(along, sign * d, z)
        out = at(-sign, 0) if wall[1] == "u" else at(0, -sign)
        right = Vector((0, 0, 1)).cross(out).normalized()
        turn = Matrix.Rotation(tilt, 3, out)
        right, up = turn @ right, turn @ Vector((0, 0, 1))
        self.picture(part, c, right, up, w, h, cell)
        if tape:
            strip = bmesh.new()
            m = c + up * (h / 2 - 0.004) + out * 0.002
            a, b = right * 0.03, up * 0.011
            strip.faces.new([strip.verts.new(m + p * a + q * b) for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
            self.add("Tape", strip)
            self.flat.setdefault("Tape", []).append((m, out))
        return c, right, up, out

    def mark(self, u, w, su, sw, cell, turn=0.0, z=0.004, part="Marks"):
        """Something on the floor; the picture's top toward +w, turned by `turn`."""
        t = Matrix.Rotation(turn, 3, "Z")
        self.picture(part, at(u, w, z), t @ Vector((-1, 0, 0)), t @ Vector((0, -1, 0)), su, sw, cell)

    def export(self, name):
        if bp.ONLY and name not in bp.ONLY:
            return
        objs = self.objects()
        for o in objs:
            part = o.name.split(".")[0]
            # a lone flat face has no outside for the kit to find: turned the way it was laid
            me = o.data
            turned = [p.index for p in me.polygons for c, n in self.flat.get(part, ())
                      if (c - p.center).length < 1e-4 and p.normal.dot(n) < 0]
            if turned:
                bm = bmesh.new()
                bm.from_mesh(me)
                bm.faces.ensure_lookup_table()
                bmesh.ops.reverse_faces(bm, faces=[bm.faces[i] for i in turned])
                bm.to_mesh(me)
                bm.free()
            if part not in self.pictures:
                continue
            cols = {"Print": 4, "Marks": 3}.get(part, 1)
            uv = (me.uv_layers.active or me.uv_layers.new()).data
            for p in me.polygons:
                c, r, t, w, h, cell = min(self.pictures[part], key=lambda q: (q[0] - p.center).length)
                rows = {"Print": 4, "Marks": 2}.get(part, 1)
                cx, cy = cell % cols, rows - 1 - cell // cols
                for li in p.loop_indices:
                    d = me.vertices[me.loops[li].vertex_index].co - c
                    a, b = d.dot(r) / w + 0.5, d.dot(t) / h + 0.5
                    uv[li].uv = ((cx + 0.004 + 0.992 * a) / cols, (cy + 0.004 + 0.992 * b) / rows)
        os.makedirs(bp.OUT, exist_ok=True)
        s.export_fbx(os.path.join(bp.OUT, name + ".fbx"), objs)
        print("BOUNDS", name, "tris", sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs), " ".join(o.name for o in objs))
        s.clear_scene()


def thread(k, points):
    """Red thread from pin to pin over the papers."""
    for a, b in zip(points, points[1:]):
        k.add("Cans", bp.rod(a, b, 0.0016, 4))
    for p in points:
        k.add("Metal", s.rcyl(0.006, 0.01, p, seg=6, r=0.0))


def boots(k, u, w, yaw, name="Leather", fallen=False):
    """A pair of work boots, their toes along +w turned by yaw; one may lie on its side."""
    for i, side in enumerate((-1, 1)):
        sole = s.loft([(0.0, 0.05, 0.14, 3), (0.02, 0.052, 0.145, 3)], seg=16, loc=(0, 0, 0))
        foot = s.loft([(0.018, 0.047, 0.138, 3), (0.06, 0.045, 0.125, 2.6, 0, 0.008), (0.1, 0.04, 0.075, 2.2, 0, 0.055),
                       (0.14, 0.042, 0.062, 2.2, 0, 0.066), (0.27, 0.048, 0.064, 2.2, 0, 0.07), (0.275, 0.04, 0.056, 2.2, 0, 0.07),
                       (0.2, 0.036, 0.05, 2.2, 0, 0.068)], seg=16)
        lace = [s.rbox((0.05, 0.006, 0.006), (0, -0.002 - 0.012 * j, 0.115 + 0.032 * j), r=0.0, seg=1) for j in range(4)]
        m = Matrix.Translation(at(u, w)) @ Matrix.Rotation(yaw + 0.12 * side, 4, "Z") @ Matrix.Translation((side * 0.075, 0.02 * side, 0.0))
        if fallen and i:
            m = m @ Matrix.Translation((0.06, 0, 0.05)) @ Matrix.Rotation(1.5, 4, "Y")
        for n, bms in (("Rubber", [sole]), (name, [foot]), ("Rope", lace)):
            for b in bms:
                b.transform(m)
                k.add(n, b)


def cloth(k, name, top, across, w, h, depth=0.035, seed=0, taper=1.0):
    """Cloth hanging from its top edge (`top` its middle, `across` along it): folds that deepen as they fall, both faces."""
    rnd = random.Random(seed)
    nx, nz = 14, 8
    across = across.normalized()
    out = across.cross(Vector((0, 0, 1)))
    f = [(rnd.uniform(2, 5), rnd.uniform(0, 6)) for _ in range(3)]
    bm = bmesh.new()
    sides = []
    for face in (1, -1):
        g = []
        for j in range(nz + 1):
            v = j / nz
            row = []
            for i in range(nx + 1):
                x = i / nx - 0.5
                fold = sum(math.sin(a * 2 * math.pi * x + b) for a, b in f) / 3 * depth * (0.25 + 0.75 * v)
                drop = v * h * (1 + 0.03 * math.sin(7 * x + f[0][1]))
                row.append(bm.verts.new(top + across * x * w * (1 + (taper - 1) * v) + out * (fold + face * 0.002) - Vector((0, 0, drop))))
            g.append(row)
        for j in range(nz):
            for i in range(nx):
                bm.faces.new((g[j][i], g[j + 1][i], g[j + 1][i + 1], g[j][i + 1]))
        sides.append(g[0] + [row[-1] for row in g[1:]] + g[-1][-2::-1] + [row[0] for row in g[-2:0:-1]])
    a, b = sides                    # the hem all round: a closed sheet, so its two faces look out
    for i in range(len(a)):
        n = (i + 1) % len(a)
        bm.faces.new((a[i], a[n], b[n], b[i]))
    k.add(name, bm)


def coat(k, wall_at, out, name, seed, long=0.95):
    """A coat on its hook: gathered at the loop, wide at the shoulders, open folds to the hem, a sleeve hanging in front."""
    rnd = random.Random(seed)
    side = Vector((0, 0, 1)).cross(out).normalized()
    seg, rings = 28, ((0.0, 0.05, 0.03), (0.05, 0.1, 0.045), (0.14, 0.2, 0.07), (0.3, 0.23, 0.085), (0.6, 0.24, 0.09), (0.85, 0.27, 0.1), (1.0, 0.28, 0.1))
    ph = rnd.uniform(0, 6)
    bm = bmesh.new()
    g = []
    for t, a, b in rings:
        row = []
        for i in range(seg):
            q = 2 * math.pi * i / seg
            f = 1 + 0.13 * t * math.sin(5 * q + ph) + 0.07 * t * math.sin(9 * q + 2 * ph)
            row.append(bm.verts.new(wall_at + out * (b * 1.15 + b * f * math.sin(q)) + side * a * f * math.cos(q) - Vector((0, 0, t * long))))
        g.append(row)
    for r0, r1 in zip(g, g[1:]):
        for i in range(seg):
            bm.faces.new([r0[i], r0[(i + 1) % seg], r1[(i + 1) % seg], r1[i]]).smooth = True
    bm.faces.new(g[0])
    bm.faces.new(g[-1][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    k.add(name, bm)
    for q in (-1, 1):
        p = wall_at + side * q * 0.2 + out * 0.13
        k.add(name, s.tube([p - Vector((0, 0, 0.13)), p + side * q * 0.05 - Vector((0, 0, 0.38)), p + side * q * 0.03 + out * 0.02 - Vector((0, 0, 0.7))],
                           0.05, res=2, smooth=True, segments_per=3))


def backpack(k, u, w, yaw, name="Canvas"):
    m = Matrix.Translation(at(u, w)) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Rotation(-0.16, 4, "X")
    for n, b in ((name, s.smooth(s.rbox((0.34, 0.2, 0.46), (0, 0, 0.24), r=0.07, seg=3, taper=(0.86, 0.8)), 1)),
                 (name, s.smooth(s.rbox((0.26, 0.1, 0.2), (0, -0.13, 0.17), r=0.04, seg=2), 1)),
                 (name, s.rbox((0.32, 0.23, 0.07), (0, -0.01, 0.46), r=0.03, seg=2)),
                 ("Leather", s.rbox((0.03, 0.012, 0.2), (-0.08, -0.125, 0.38), r=0.003, seg=1)),
                 ("Leather", s.rbox((0.03, 0.012, 0.2), (0.08, -0.125, 0.38), r=0.003, seg=1)),
                 ("Bag", s.rcyl(0.07, 0.4, (0, -0.02, 0.56), axis="X", seg=14, r=0.02))):
        b.transform(m)
        k.add(n, b)


def carton(k, u, w, size, yaw, z=0.0, full=False):
    """A cardboard box, its flaps up, papers sticking out."""
    a, d, h = size
    m = Matrix.Translation(at(u, w, z)) @ Matrix.Rotation(yaw, 4, "Z")
    parts = [("Box", s.rbox((a, d, h), (0, 0, h / 2), r=0.004, seg=1))]
    if full:
        parts += [("Dark", s.rbox((a - 0.02, d - 0.02, 0.004), (0, 0, h + 0.001), r=0.0, seg=1))]
        for q in (-1, 1):
            parts.append(("Box", s.rbox((a, 0.004, d * 0.45), (0, q * (d / 2 + 0.03), h + d * 0.2), r=0.0, seg=1, rot=(-q * 0.5, 0, 0))))
            parts.append(("Paper", s.rbox((a * 0.6, 0.02, 0.14), (q * 0.03, q * d * 0.18, h + 0.03), r=0.0, seg=1, rot=(0.1 * q, 0.06, 0))))
    else:
        parts += [("Tape", s.rbox((a + 0.004, 0.05, 0.002), (0, 0, h + 0.001), r=0.0, seg=1))]
    for n, b in parts:
        b.transform(m)
        k.add(n, b)


def books(k, u, w, z, n, seed):
    rnd = random.Random(seed)
    for i in range(n):
        t = rnd.uniform(0.018, 0.035)
        c = rnd.choice(("Cans", "Jars", "Tins", "Leather", "Fabric"))
        yaw = rnd.uniform(-0.4, 0.4)
        k.add(c, s.rbox((0.2, 0.145, t), at(u, w, z + t / 2), r=0.002, seg=1, rot=(0, 0, yaw)))
        k.add("Paper", s.rbox((0.194, 0.147, t - 0.008), at(u, w, z + t / 2), r=0.0, seg=1, rot=(0, 0, yaw)))
        z += t


def cables(k, points, n=3, r=0.008, name="Rubber"):
    """Leads run along the floor or a wall side by side, not quite together."""
    rnd = random.Random(len(points) * 7 + n)
    for i in range(n):
        k.add(name, bp.cable([at(u + rnd.uniform(-0.03, 0.03) + i * 0.02, w + rnd.uniform(-0.03, 0.03) + i * 0.02, z + r) for u, w, z in points], r))


def wiring(k, wall, a, b, drops=(), lamp=None, seed=0):
    """The team's own leads along an outer wall ('-u', '+u', '-w', '+w'), from a to b along it: three of them tied to the old conduit under the ceiling
    (bunker_shell.py bunker_outer_wall: 2.95 up, 3 cm off the wall), sagging between the ties, their ends gone up into the slab. `drops`: (along, down to, box) —
    one that leaves them there and goes down the wall, into a socket box or into the thing that stands there; `lamp` (along, how far into the room):
    the feed of the room's lamp, up from the run and across the ceiling on clips."""
    rnd = random.Random(seed * 31 + 5)
    sign = -1 if wall[0] == "-" else 1

    def p(along, out, z):                                                    # (out: off the wall's face, into the room)
        d = sign * (OUTER - out)
        return at(d, along, z) if wall[1] == "u" else at(along, d, z)

    def block(name, along, out, z, l, t, h):                                 # (a little box: along the wall, off it, high)
        k.add(name, s.rbox((t, l, h) if wall[1] == "u" else (l, t, h), p(along, out, z), r=min(l, t, h) * 0.2, seg=1))
    n = max(2, round((b - a) / 1.05))
    ties = [a + 0.10 + (b - a - 0.20) * (i + (rnd.uniform(-0.22, 0.22) if 0 < i < n else 0.0)) / n for i in range(n + 1)]
    for i, (r, name) in enumerate(((0.0065, "Rubber"), (0.0050, "Rubber"), (0.0055, "Rust"))):
        out, low = (0.036, 0.050, 0.047)[i], (2.926, 2.930, 2.916)[i]
        up, turn = (0.010, 0.050, 0.060)[i], (0.030, 0.044, 0.020)[i]          # (at the ends the first goes up behind the conduit, the others before it, side by side)
        under = [(0.062, 2.915)] if i == 0 else []
        pts = [p(a + turn - 0.05, up, 3.20), p(a + turn, up, 3.02), *(p(a + q, up, z) for q, z in under)]
        for t0, t1 in zip(ties, ties[1:]):
            sag = rnd.uniform(0.25, 1.0) * 0.085 * (t1 - t0) / 1.05 * (0.6, 1.0, 1.35)[i]
            pts += [p(t0, out, low), p(t0 + (t1 - t0) * rnd.uniform(0.42, 0.58), out + 0.004 * i, low - sag)]
        pts += [p(ties[-1], out, low), *(p(b - q, up, z) for q, z in under), p(b - turn, up, 3.02), p(b - turn + 0.05, up, 3.20)]
        k.add(name, s.tube(pts, r, res=0, smooth=True, segments_per=4))
    for t in ties:
        block("Dark", t, 0.040, 2.934, 0.007, 0.046, 0.062)
    for along, down, box in drops:
        x = [along + rnd.uniform(-0.012, 0.012) for _ in range(3)]
        k.add("Rubber", s.tube([p(along - 0.16, 0.040, 2.925), p(along - 0.04, 0.034, 2.912), *(p(q, 0.010, down + (2.84 - down) * f) for q, f in zip(x, (1.0, 0.62, 0.25))), p(along, 0.018, down)],
                               0.0055, res=0, smooth=True, segments_per=4))
        for q, f in zip(x, (1.0, 0.62, 0.25)) if down < 2.3 else ():
            block("Dark", q, 0.010, down + (2.84 - down) * f, 0.030, 0.016, 0.009)
        if box:
            block("Galv", along, 0.022, down - 0.045, 0.085, 0.044, 0.090)
            for side in (-1, 1):                                             # (two sockets' lids)
                block("Graphite", along + side * 0.020, 0.046, down - 0.045, 0.032, 0.008, 0.050)
    if lamp:
        along, far = lamp
        steps = [0.10 + (far - 0.10) * i / 4 for i in range(5)]
        pts = [p(along - 0.14, 0.046, 2.930), p(along - 0.02, 0.044, 3.02), p(along, 0.050, 3.170)]
        for s0, s1 in zip(steps, steps[1:]):
            pts += [p(along, s0, 3.189), p(along + rnd.uniform(-0.006, 0.006), (s0 + s1) / 2, 3.180 - rnd.uniform(0.0, 0.012))]
        k.add("Rubber", s.tube(pts + [p(along, far, 3.189)], 0.0055, res=0, smooth=True, segments_per=4))
        for q in steps:
            w = p(along, q, 3.190)
            k.add("Dark", s.rbox((0.026, 0.026, 0.020), w, r=0.003, seg=1))


def robot_leg(k, u, w, z, yaw):
    """A walker's leg on its side, opened: two shells, the joint between them, the bared cylinder, the wires out."""
    m = Matrix.Translation(at(u, w, z)) @ Matrix.Rotation(yaw, 4, "Z")
    g = [("Composite", s.loft([(0, 0.05, 0.045, 3), (0.1, 0.065, 0.055, 3), (0.32, 0.045, 0.04, 3)], seg=18, axis="X", loc=(-0.38, 0, 0.06))),
         ("Graphite", s.rcyl(0.055, 0.09, (-0.02, 0, 0.056), axis="Y", seg=18, r=0.008)),
         ("Metal", s.rcyl(0.028, 0.11, (-0.02, 0, 0.056), axis="Y", seg=12, r=0.004)),
         ("Galv", s.rcyl(0.016, 0.26, (0.14, 0.02, 0.05), axis="X", seg=12, r=0.002)),
         ("Metal", s.rcyl(0.026, 0.16, (0.2, 0.02, 0.05), axis="X", seg=14, r=0.004)),
         ("Graphite", s.rbox((0.1, 0.13, 0.05), (0.34, 0.0, 0.03), r=0.014, seg=2)),
         ("Composite", s.loft([(0, 0.02, 0.045, 3), (0.24, 0.016, 0.035, 3)], seg=16, axis="X", loc=(0.02, -0.18, 0.021)))]
    for i, c in enumerate(("Cans", "Copper", "Jars")):
        g.append((c, s.tube([(0.02, 0.01 * i, 0.09), (0.1, -0.06 - 0.02 * i, 0.07 + 0.01 * i), (0.16 + 0.03 * i, -0.1, 0.012)], 0.004, res=1, segments_per=3)))
    for n, b in g:
        b.transform(m)
        k.add(n, b)


def path(k, points, seed, size=1.7):
    """Dirt trodden in along the way people walk: patches one over the other, each turned its own way."""
    rnd = random.Random(seed)
    z = 0.003
    for (u0, w0), (u1, w1) in zip(points, points[1:]):
        n = max(1, int(math.hypot(u1 - u0, w1 - w0) / 1.0))
        for i in range(n):
            t = (i + 0.5) / n
            k.mark(u0 + (u1 - u0) * t + rnd.uniform(-0.15, 0.15), w0 + (w1 - w0) * t + rnd.uniform(-0.15, 0.15),
                   size * rnd.uniform(0.85, 1.2), size * rnd.uniform(0.85, 1.2), DIRT, rnd.uniform(0, 6.28), z)
            z += 0.0004


def stripe(k, a, b, w=0.1):
    """A line painted on the floor in the old facility's days, a metre a picture, worn through where it is crossed."""
    n = max(1, round(math.hypot(b[0] - a[0], b[1] - a[1])))
    along = Vector((b[0] - a[0], b[1] - a[1]))
    for i in range(n):
        m = Vector(a) + along * ((i + 0.5) / n)
        k.mark(m.x, m.y, w, along.length / n + 0.001, PAINT, -math.atan2(along.x, along.y) + (math.pi if i % 2 else 0), 0.0025)


# ----------------------------------------------------------------------------- the rooms

def bunker_traces_operations():
    """Round the board: the plans of the houses still to do, threads between them; the terminal's notes; boxes of papers."""
    k = Set()
    ps = [k.paper("-u", *a) for a in ((-1.15, 1.72, 0.42, 0.42, CITY, 0.03), (-1.68, 1.85, 0.3, 0.3, PLAN, -0.05), (-1.62, 1.45, 0.24, 0.24, TARGETS, 0.06),
                                     (-2.1, 1.68, 0.22, 0.26, CREW, -0.04), (-2.05, 1.3, 0.2, 0.26, LIST, 0.05), (1.1, 1.75, 0.24, 0.3, LIST, 0.05), (1.1, 1.36, 0.26, 0.26, TARGETS, -0.07))]
    pin = [c + u * 0.08 + o * 0.006 for c, r, u, o in ps]
    thread(k, [pin[3], pin[1], pin[0], pin[2]])
    for a in ((-1.05, 1.5, 0.2, 0.26, NOTES, -0.05), (-0.8, 1.72, 0.18, 0.18, FACE, 0.07), (-2.55, 1.55, 0.3, 0.38, ROBOT, 0.02), (-2.95, 1.42, 0.24, 0.24, PLAN, -0.06)):
        k.paper("+w", *a)
    carton(k, -3.62, -2.55, (0.4, 0.32, 0.3), 1.5, full=True)
    carton(k, -3.6, -3.05, (0.38, 0.3, 0.24), 1.62)
    books(k, -3.6, -3.05, 0.245, 4, 5)
    path(k, [(3.6, 0.2), (0.8, 0.6), (-1.4, 2.6)], 1)
    path(k, [(0.8, 0.6), (-2.6, 0.0)], 2, 1.4)
    k.mark(-1.0, 2.3, 0.45, 0.45, SPILL, 0.7, 0.008)
    k.mark(2.3, 0.0, 0.8, 1.7, STEPS, -1.5, 0.009)
    cables(k, [(-1.25, 3.93, 0.0), (0.4, 3.9, 0.0), (2.2, 3.92, 0.0), (3.75, 3.86, 0.0)], 3)
    wiring(k, "-u", -3.9, 3.9, drops=((3.35, 0.45, True),), lamp=(1.3, 1.75), seed=1)
    wiring(k, "+w", -3.9, 3.9, drops=((0.3, 0.60, True), (3.0, 0.45, True)), seed=2)        # (the first behind the screens' shelf, its socket under it)
    k.export("bunker_traces_operations")


def bunker_traces_server():
    """The AI's leads over the floor, a robot's leg opened on a sheet before the bench, its drawings, a box of its parts."""
    k = Set()
    k.add("Canvas", s.rbox((1.25, 0.85, 0.008), at(2.35, -1.15, 0.004), r=0.0, seg=1, rot=(0, 0, 0.35)))
    robot_leg(k, 2.35, -1.1, 0.008, 0.45)
    for i, (u, w) in enumerate(((1.95, -0.85), (2.05, -0.78), (2.75, -1.5), (2.82, -1.4))):
        k.add("Galv", s.rcyl(0.009, 0.02, at(u, w, 0.018), seg=6, r=0.0))
    k.add("Metal", s.rbox((0.2, 0.024, 0.012), at(2.7, -0.85, 0.014), r=0.003, seg=1, rot=(0, 0, 1.1)))
    for a in ((2.3, 1.62, 0.34, 0.42, ROBOT, -0.03), (2.72, 1.5, 0.22, 0.28, NOTES, 0.06), (2.68, 1.9, 0.2, 0.2, BLUEPRINT, -0.05)):
        k.paper("-wi", *a)
    cables(k, [(-3.35, 0.6, 0.02), (-2.2, 1.4, 0.0), (-1.7, 2.6, 0.0), (-1.9, 3.7, 0.0)], 4, 0.009)
    cables(k, [(-3.35, 0.0, 0.02), (-1.9, -0.5, 0.0), (-0.6, -1.5, 0.0), (1.2, -1.7, 0.0), (2.9, -2.3, 0.0), (3.6, -2.75, 0.0)], 2, 0.008)
    cables(k, [(-3.35, -0.5, 0.02), (-2.2, -1.6, 0.0), (-1.7, -2.9, 0.0), (-1.45, -3.85, 0.0)], 3, 0.009)
    carton(k, 2.75, -3.45, (0.44, 0.34, 0.28), 0.2, full=True)
    k.add("Composite", s.loft([(0, 0.07, 0.07, 3), (0.2, 0.05, 0.05, 3)], seg=16, axis="X", loc=at(2.2, -3.5, 0.07)))
    k.add("Graphite", s.rcyl(0.06, 0.07, at(2.05, -3.2, 0.035), seg=16, r=0.006))
    k.mark(2.75, -2.15, 1.0, 0.85, 0, 0.4, 0.004, part="Oil")
    k.mark(2.0, -2.8, 0.5, 0.45, SPILL, 2.0, 0.006)
    path(k, [(0.2, 3.7), (0.6, 0.6), (2.3, -1.6)], 3)
    path(k, [(0.6, 0.6), (0.2, -3.7)], 4)
    k.mark(1.5, -0.6, 0.8, 1.7, STEPS, 2.5, 0.009)
    wiring(k, "-u", -3.9, 3.9, drops=((-3.45, 0.45, True),), seed=3)
    k.export("bunker_traces_server")


def bunker_traces_bunkroom():
    """Beds people have slept in for months: photographs over them, days counted in chalk, boots kicked off, bags half packed."""
    k = Set()
    for a in ((-2.75, 1.45, 0.17, 0.17, FACE, 0.05), (-2.5, 1.62, 0.2, 0.2, SEA, -0.04), (0.25, 1.5, 0.3, 0.38, BAND, 0.03), (2.2, 1.42, 0.24, 0.24, CHILD, -0.06), (2.55, 1.55, 0.17, 0.17, CREW, 0.05)):
        k.paper("-u", *a)
    for a in ((-1.7, 1.5, 0.26, 0.32, CALENDAR, 0.03), (-1.2, 1.42, 0.17, 0.17, CREW, -0.07), (1.3, 1.5, 0.3, 0.3, SEA, 0.04), (0.9, 1.36, 0.18, 0.18, FACE, -0.05)):
        k.paper("-w", *a)
    k.paper("-u", -1.15, 1.35, 0.55, 0.55, CHALK, 0.02, 0.012, "Marks", False)
    boots(k, -2.55, 0.7, 1.2)
    boots(k, -0.95, -2.55, 0.3, "Rubber", True)
    boots(k, 2.5, -1.7, -1.7, "Leather", True)
    backpack(k, -0.045, -3.55, 0.0)
    books(k, 2.55, 0.95, 0.0, 5, 9)
    mug(k, tuple(at(2.42, 0.62)))
    path(k, [(0.3, 3.7), (0.0, 0.5), (-0.1, -2.2)], 5)
    k.mark(0.2, 2.2, 0.8, 1.7, STEPS, 3.1, 0.009)
    wiring(k, "-u", -3.9, 3.9, drops=((1.22, 0.60, True),), lamp=(-0.8, 3.95), seed=4)
    wiring(k, "-w", -3.9, 3.9, drops=((-0.1, 0.60, True),), seed=5)
    k.export("bunker_traces_bunkroom")


def bunker_traces_common():
    """Where they sit in the evenings: split wood and soot by the stove, cards on a crate before the sofa, darts, a drawing."""
    k = Set()
    rnd = random.Random(31)
    for j in range(4):
        for i in range(5 - (j > 2)):
            r = rnd.uniform(0.032, 0.05)
            k.add("Wood", s.rcyl(r, 0.3 + rnd.uniform(-0.03, 0.03), at(0.62 + i * 0.1 + 0.05 * (j % 2), 3.72 + rnd.uniform(-0.02, 0.02), 0.05 + j * 0.086), axis="Y", seg=7, r=0.003, bevel_seg=1))
    k.mark(0.05, 2.75, 1.3, 1.1, 0, 1.0, 0.004, part="Soot")
    k.paper("+w", 0.0, 1.55, 1.1, 1.9, 0, 0.0, 0.01, "Soot", False)
    k.add("Rubber", s.rcyl(0.24, 0.03, at(3.05, 3.98, 1.72), axis="Y", seg=28, r=0.004))
    k.paper("+w", 3.05, 1.72, 0.45, 0.45, DARTS, 0.0, 0.036, "Print", False)
    for u, z in ((3.02, 1.76), (3.12, 1.68), (2.98, 1.63)):
        k.add("Galv", bp.rod(at(u, 3.965, z), at(u, 3.88, z + 0.012), 0.003, 5))
        k.add("Cans", s.rbox((0.02, 0.03, 0.02), at(u, 3.875, z + 0.013), r=0.0, seg=1))
    # the crate before the sofa: cards dealt out, mugs, an ash tin
    bp.crate(k, tuple(at(-2.25, -2.95)), (0.62, 0.44, 0.4), 1.5)
    for i, (du, dw, a) in enumerate(((0.06, 0.13, 0.3), (0.0, 0.16, -0.2), (-0.07, 0.12, 0.6), (0.05, -0.18, 1.2), (-0.03, -0.2, 0.9), (0.1, -0.02, 2.2))):
        k.mark(-2.25 + du, -2.95 + dw, 0.06, 0.09, CARD, a, 0.406 + i * 0.0006, part="Print")
    mug(k, tuple(at(-2.38, -3.1, 0.402)))
    mug(k, tuple(at(-2.1, -2.72, 0.402)), "Jars")
    bp.tin(k, tuple(at(-2.4, -2.8, 0.402)), 0.036, 0.05, 12, 1)
    path(k, [(-3.7, 0.0), (-0.4, 0.8), (3.7, 0.0)], 6)
    path(k, [(0.2, 0.6), (0.0, -3.7)], 7)
    k.mark(1.9, 0.0, 0.8, 1.7, STEPS, 1.6, 0.009)
    k.mark(-1.7, -2.2, 0.4, 0.4, SPILL, 0.4, 0.008)
    wiring(k, "+w", -3.9, -0.45, drops=((-0.75, 1.30, True),), seed=6)                     # (round the stove's flue)
    wiring(k, "+w", 0.45, 3.9, drops=((2.0, 2.46, False),), lamp=(1.8, 1.75), seed=7)        # (to the speaker)
    k.export("bunker_traces_common")


def bunker_traces_generator():
    """The machine's room: oil under the diesel and before the frame, rags and tins, its drawing on the wall, leads away to the rooms."""
    k = Set()
    k.mark(-2.35, 2.35, 1.5, 1.3, 0, 0.6, 0.004, part="Oil")
    k.mark(-1.35, 0.4, 0.8, 0.7, 0, 2.2, 0.005, part="Oil")
    k.mark(-1.2, 1.9, 0.6, 0.6, SPILL, 1.1, 0.007)
    for a in ((1.75, 1.62, 0.5, 0.4, BLUEPRINT, 0.02), (1.72, 1.22, 0.2, 0.26, LIST, -0.05), (2.35, 1.5, 0.22, 0.28, NOTES, 0.05)):
        k.paper("-ui", a[0] + 1.4, *a[1:])
    k.add("Fabric", s.smooth(s.rbox((0.3, 0.22, 0.05), at(-1.65, 1.35, 0.025), r=0.02, seg=2, rot=(0, 0, 0.7)), 1))
    bp.tin(k, tuple(at(-2.3, 1.42)), 0.075, 0.2, 16, 0)
    bp.tin(k, tuple(at(-2.14, 1.5)), 0.055, 0.14, 14, 2)
    cables(k, [(-2.6, -0.9, 0.02), (-1.7, -1.2, 0.0), (-0.4, -1.9, 0.0), (1.4, -1.7, 0.0), (3.9, -1.45, 0.0)], 4, 0.011)
    cables(k, [(-2.6, 0.8, 0.02), (-1.3, 1.5, 0.0), (-0.7, 2.7, 0.0), (-1.2, 3.95, 0.0)], 3, 0.01)
    path(k, [(3.7, 0.3), (0.4, 0.2), (0.2, 3.7)], 8)
    path(k, [(0.4, 0.2), (0.3, -3.6)], 9, 1.4)
    k.mark(1.8, 0.3, 0.8, 1.7, STEPS, -1.4, 0.009)
    stripe(k, (-2.0, -1.62), (-2.0, 1.62))
    stripe(k, (-2.05, -1.62), (-3.85, -1.62))
    stripe(k, (-2.05, 1.62), (-3.85, 1.62))
    stripe(k, (-1.95, 0.95), (3.88, 0.95))
    k.mark(-0.7, -2.6, 0.9, 1.6, SCRAPES, 0.5, 0.0085)
    k.export("bunker_traces_generator")


def bunker_traces_washroom():
    """Washing on a line across the room, a puddle under it, rust run down the outer wall."""
    k = Set()
    a, b = at(-3.89, 0.9, 2.08), at(3.89, 0.9, 2.08)
    for p in (a, b):
        k.add("Metal", s.rcyl(0.018, 0.03, p, axis="X", seg=10, r=0.003))
    line = [a.lerp(b, t) - Vector((0, 0, 0.1 * math.sin(math.pi * t))) for t in (0, 0.2, 0.4, 0.6, 0.8, 1)]
    k.add("Rope", s.tube([tuple(p) for p in line], 0.004, res=1, segments_per=4))
    for t, w_, h_, n, sd in ((0.16, 0.5, 0.72, "Tins", 1), (0.27, 0.44, 0.5, "Fabric", 2), (0.37, 0.5, 0.78, "Canvas", 3), (0.66, 0.6, 0.95, "Paper", 4), (0.79, 0.4, 0.46, "Bag", 5)):
        p = a.lerp(b, t) - Vector((0, 0, 0.1 * math.sin(math.pi * t) - 0.004))
        cloth(k, n, p, b - a, w_, h_, 0.03, sd)
        for q in (-0.4, 0.4):
            k.add("Wood", s.rbox((0.012, 0.016, 0.07), p + (b - a).normalized() * q * w_ + Vector((0, 0, 0.004)), r=0.002, seg=1))
    k.mark(0.9, 0.9, 0.9, 0.7, SPILL, 0.3, 0.005)
    for u, w_ in ((1.9, 1.2), (-2.9, 0.9)):
        k.paper("-w", u, 1.95, w_, 1.9, 0, 0.0, 0.01, "Leak", False)
    path(k, [(0.0, 3.6), (0.0, 0.4), (-1.2, -1.6)], 10, 1.3)
    wiring(k, "-w", -0.40, 3.9, drops=((0.3, 1.25, True),), seed=8)                         # (beside the shower's barrel, which reaches the ceiling)
    k.export("bunker_traces_washroom")


def bunker_traces_outfitting():
    """The last room before the gates: coats and boots by the way out, bags packed and waiting, a list on the wall, chalk, boots' dirt both ways."""
    k = Set()
    # by the way out: coats on a board of hooks, muddy boots in a row under them
    wall, out = -3.885, at(0, 1)     # the sheet-steel partition's face, into the room
    k.add("Wood", s.rbox((1.4, 0.03, 0.14), at(-2.42, wall + 0.012, 1.72), r=0.004, seg=1))
    for i, (n, sd, lg) in enumerate((("Canvas", 1, 1.0), (None, 0, 0), ("Leather", 2, 0.75), ("Fabric", 3, 0.92))):
        u = -2.95 + i * 0.35
        k.add("Metal", s.tube([tuple(at(u, wall + 0.02, 1.73)), tuple(at(u, wall + 0.08, 1.71)), tuple(at(u, wall + 0.095, 1.76))], 0.006, res=1, segments_per=3))
        if n:
            coat(k, at(u, wall + 0.05, 1.72), out, n, sd, lg)
    for u, y, n in ((-2.95, 3.1, "Leather"), (-2.6, 3.25, "Rubber"), (-2.2, 3.0, "Leather"), (-1.85, 3.4, "Rubber")):
        boots(k, u, wall + 0.24, y - math.pi, n)
    k.mark(-2.4, wall + 0.5, 1.6, 0.8, DIRT, 0.0, 0.0085)
    backpack(k, 2.55, -3.55, -0.2)
    backpack(k, 3.05, -3.5, 0.25, "Fabric")
    carton(k, 3.55, -3.45, (0.42, 0.34, 0.3), 0.1, full=True)
    for a in ((1.72, 1.45, 0.2, 0.26, LIST, 0.04), (1.95, 1.72, 0.26, 0.26, PLAN, -0.05)):
        k.paper("-ui", *a)
    path(k, [(-3.7, 0.2), (0.2, 0.9), (0.2, -3.7)], 11)
    path(k, [(0.2, 0.9), (2.6, -0.9)], 12, 1.4)
    k.mark(0.2, -2.0, 0.8, 1.7, STEPS, 3.2, 0.009)
    k.mark(-1.9, 0.5, 0.8, 1.7, STEPS, 1.7, 0.009)
    k.mark(1.2, 2.2, 0.5, 0.5, SPILL, 2.6, 0.008)
    k.mark(1.0, 1.4, 0.9, 1.6, SCRAPES, -0.9, 0.0085)
    wiring(k, "+w", -3.9, -0.1, drops=((-3.3, 0.45, True),), seed=9)                        # (to the radio's mast)
    wiring(k, "+u", -3.9, 3.9, drops=((3.8, 0.45, True),), lamp=(2.5, 3.55), seed=10)          # (past the radio station's notice)
    k.export("bunker_traces_outfitting")


def bunker_traces_airlock():
    """The way in and out: mud from the gates inward, the old painted line, scrapes of crates dragged."""
    k = Set()
    path(k, [(3.6, 0.0), (0.5, 0.1), (-3.7, 0.1)], 13, 2.0)
    path(k, [(0.8, 0.1), (0.2, 3.7)], 14)
    path(k, [(0.8, 0.1), (0.2, -3.7)], 15)
    k.mark(2.2, 0.3, 0.8, 1.7, STEPS, 1.5, 0.0095)
    k.mark(0.2, -0.4, 0.8, 1.7, STEPS, 1.7, 0.0095)
    stripe(k, (-3.88, 0.95), (3.3, 0.95))
    k.mark(-2.6, 1.9, 0.9, 1.6, SCRAPES, 0.3, 0.0085)
    k.export("bunker_traces_airlock")


def bunker_traces_quarters():
    """The people brought back: pictures of whoever they had, a child's drawing, slippers' worth of dirt, a bag never unpacked."""
    k = Set()
    for a in ((-1.4, 1.5, 0.17, 0.17, FACE, 0.05), (-1.62, 1.66, 0.17, 0.17, CREW, -0.06), (-1.75, 1.42, 0.26, 0.26, CHILD, 0.04), (-2.1, 1.6, 0.2, 0.2, SEA, -0.03)):
        k.paper("+u", *a)
    k.paper("+u", -2.75, 1.3, 0.5, 0.5, CHALK, -0.02, 0.012, "Marks", False)
    backpack(k, 3.6, -0.6, math.pi / 2 - 0.2, "Fabric")
    boots(k, -0.7, -2.2, 0.2, "Leather")
    path(k, [(0.2, 3.7), (0.0, 0.2), (0.2, -2.0)], 16)
    k.mark(0.1, 1.6, 0.8, 1.7, STEPS, 3.1, 0.009)
    wiring(k, "-w", -3.9, 3.9, drops=((1.2, 0.55, True),), lamp=(0.0, 2.25), seed=11)
    wiring(k, "+u", -3.9, 3.9, drops=((2.35, 0.45, True),), seed=12)
    k.export("bunker_traces_quarters")


if __name__ == "__main__":
    bp.run([bunker_traces_operations, bunker_traces_server, bunker_traces_bunkroom, bunker_traces_common, bunker_traces_generator,
            bunker_traces_washroom, bunker_traces_outfitting, bunker_traces_airlock, bunker_traces_quarters])
