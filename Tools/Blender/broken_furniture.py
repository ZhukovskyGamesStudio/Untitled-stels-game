"""The broken models of the containers (Level/Furnishing/PropLooks.cs): what a cupboard, a desk or a cart looks like when
nobody can open it any more. Each is made from the kind's own model (Art/Models/Props/<name>.fbx), so it keeps the
footprint, the height of the top, the part names (the materials go by them) and the baked maps' UVs; the scripts that build the
models are not run again.

    blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/broken_furniture.py -- <root> [name,name]

<root> = Assets/_Game/Art/Models (or a scratch folder): reads the game's Props, writes <root>/Props/Looks/<name>_broken<k>.fbx.

What says "broken" from across a room is a big form, never a scratch: dark holes where drawers were, a door hanging off its
one hinge, a front stove in, a cart down on three wheels, planks nailed across. The verbs (class Wreck):
  gone(n…)             the door or drawer is not there: its hole is
  jam(n, …)            a drawer stuck half out and crooked
  torn(n, …)           its front torn loose of the box, hanging by one corner
  hang(n, …)           a door on its last hinge, swung out and dropped
  lean(n, …)           a door or a drawer's front that came off, standing against the piece
  dent(names, …)       sheet metal pushed in: a bowl with one sharp crease through the blow
  pry(n)               a steel door's corner bent out
  split(name, …)       a corner of a board broken off along a ragged line, pale inside, in splinters
  snap(n)              a door with its lower part broken off
  fallen(n)            half a door standing askew inside
  castor(sx, sy)       a wheel gone: the cart is down on that corner
  rack(degrees)        the whole carcass out of square
  boards(…), rubble(…) planks nailed over the front, plaster off the ceiling on top
A recipe is a function per piece and number (RECIPES); its rolls come from the name, so every run makes the same model.
The rules a recipe keeps: inside the footprint (a hand's breadth out in front, where the piece used to open, SIDE_ROOM past a
side there; what still sticks out squeezes the whole piece: SQUEEZED in the log, for a leaning carcass only), the top at its
height and level enough for what lies on it, no Loose* things (they are real items) and nothing on the shelves that looks
like a thing to take (GOODS: whoever broke it open took them).
"""
import math
import os
import random
import re
import sys

import bmesh
import bpy
from mathutils.bvhtree import BVHTree
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import shapes as S  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
PROPS = os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Models", "Props")
MOVES = re.compile(r"(Door|Drawer|Flap|Sash)([LR]?)(\d+)$")
GOODS = ("AccentGoods", "AccentLinen", "AccentBox", "AccentGloves", "AccentGlove", "AccentJar", "AccentLid")
FRONT_ROOM = 0.13  # how far past its front a broken piece may reach: the floor there was kept clear to open it
SIDE_ROOM = 0.045  # how far past its side a door or a front hanging before the piece may (the wall beside it is 5 cm off)


def bounds(objs):
    pts = [v.co for o in objs for v in o.data.vertices]
    return (Vector(min(p[k] for p in pts) for k in range(3)), Vector(max(p[k] for p in pts) for k in range(3)))


def edit(obj, fn, sharp=35.0):
    """Runs fn(bmesh) on the object's mesh and gives it shading of its own again (the imported normals no longer fit)."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    fn(bm)
    bm.normal_update()
    bm.to_mesh(obj.data)
    bm.free()
    normals = obj.data.attributes.get("custom_normal")
    if normals is not None:
        obj.data.attributes.remove(normals)
    S.finish(obj, sharp)


def islands(bm):
    """The loose pieces of a part, as lists of vertices."""
    left, out = set(bm.verts), []
    while left:
        stack, piece = [left.pop()], []
        while stack:
            v = stack.pop()
            piece.append(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w in left:
                    left.discard(w)
                    stack.append(w)
        out.append(piece)
    return out


class Wreck:
    def __init__(self, name, k):
        S.clear_scene()
        bpy.ops.import_scene.fbx(filepath=os.path.join(PROPS, name + ".fbx"))
        self.name, self.k = name, k
        self.rng = random.Random(f"{name}/{k}")
        for o in list(bpy.context.scene.objects):
            if o.type != "MESH" or o.name.startswith("Loose"):
                bpy.data.objects.remove(o, do_unlink=True)
                continue
            o.data.transform(o.matrix_world)
            o.matrix_world = Matrix()
            if not o.data.uv_layers:  # (an old model without: the surfaces need them, in metres)
                bm = bmesh.new()
                bm.from_mesh(o.data)
                bm.normal_update()
                S._box_uv(bm)
                bm.to_mesh(o.data)
                bm.free()
        self.lo, self.hi = bounds(self.objs())
        self.body_lo, self.body_hi = bounds([o for o in self.objs() if not MOVES.search(o.name)])
        self.panels, self.metal, self.core = {}, [], []
        self.hinged, self.broke = {}, {}  # a door's hinge side as it was whole, the raw edges that move with it
        self.side = self.rng.choice((-1, 1))  # which way this one leans and which of a pair is gone: not every piece alike
        for o in self.objs():
            m = MOVES.search(o.name)
            if m and o.name.startswith("Body"):
                self.panels[int(m[3])] = (m[1], m[2], bounds([o]))
        self.drop(*GOODS)
        # the doors and drawers as a person reads them: from the top down, from the left (as one faces the piece) to the right
        self.order = sorted(self.panels, key=lambda n: (-round(self.panels[n][2][1].z, 1), self.panels[n][2][0].x))

    # ------------------------------------------------------------------ parts

    def objs(self):
        return [o for o in bpy.context.scene.objects if o.type == "MESH"]

    def named(self, *prefixes):
        return [o for o in self.objs() if o.name.startswith(prefixes) and not MOVES.search(o.name)]

    def moving(self, n):
        return [o for o in self.objs() if (m := MOVES.search(o.name)) and int(m[3]) == n]

    def remove(self, objs):
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)

    def drop(self, *prefixes):
        """Parts that are simply not there any more (a monitor, a cable)."""
        self.remove([o for o in self.objs() if o.name.startswith(prefixes)])

    def move(self, objs, matrix):
        for o in objs:
            o.data.transform(matrix)

    def past(self, points, room=SIDE_ROOM):
        """How far to move these to have them no further past the piece's sides than `room`."""
        a, b = min(p.x for p in points), max(p.x for p in points)
        return max(0.0, self.lo.x - room - a) - max(0.0, b - self.hi.x - room)

    # ------------------------------------------------------------------ doors and drawers

    def gone(self, *numbers):
        for n in numbers:
            if self.panels[n][0] == "Drawer":
                self.runners(n)
            self.remove(self.moving(n))

    def wall(self, p, sx, reach=0.05):
        """Where the side of a hole is, seen from inside it (None: none within reach); what opens is not a wall."""
        opens = {o.name for n in self.order for o in self.moving(n)}
        hits = []
        for o in self.objs():
            if o.name in opens or o.name.startswith("Eye"):
                continue
            tree = BVHTree.FromPolygons([v.co for v in o.data.vertices], [tuple(f.vertices) for f in o.data.polygons])
            at, *_ = tree.ray_cast(p, Vector((sx, 0, 0)), reach)
            if at is not None:
                hits.append(at.x)
        return min(hits, key=lambda x: abs(x - p.x)) if hits else None

    def runners(self, n):
        """The drawer's steel runners, left on the walls of its hole; one of them bent down in front."""
        _, _, (lo, hi) = self.panels[n]
        out = []
        for sx in (-1, 1):
            x = (hi.x if sx > 0 else lo.x) - sx * 0.0135
            z = lo.z + (hi.z - lo.z) * 0.35
            y0, y1 = max(lo.y + 0.03, self.body_lo.y + 0.006), hi.y - 0.02
            wall = self.wall(Vector((x - sx * 0.01, (y0 + y1) / 2, z)), sx)
            x = x if wall is None else wall
            bent = self.rng.uniform(0.01, 0.045) if self.rng.random() < 0.6 else 0.0
            bent = min(bent, max(0.0, (hi.z - lo.z) * 0.35 - 0.014))  # (no further than the bottom of its hole)
            for q, w in ((0.0, 0.016), (0.009, 0.006)):  # (a channel: the web and its lip)
                b = S.rbox((0.004 if q == 0 else 0.014, y1 - y0, w), (x - sx * q, (y0 + y1) / 2, z - (0.008 if q else 0)), r=0.001, seg=1)
                for v in b.verts:
                    if v.co.y < (y0 + y1) / 2:
                        v.co.z -= bent
                out.append(b)
        self.metal.extend(out)

    def jam(self, n, out=0.09, yaw=4.0, nose=3.0, roll=0.0):
        """A drawer stuck `out` metres out, turned `yaw` degrees in its hole, its front hanging down by `nose` and tipped by `roll`."""
        _, _, (lo, hi) = self.panels[n]
        pivot = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2))
        parts = self.moving(n)
        every = [o.matrix_world @ v.co for o in parts for v in o.data.vertices]
        box = [p for p in every if p.y > lo.y + 0.05]
        for t in (1.0, 0.8, 0.6, 0.4, 0.2, 0.0):  # (the lowest one tips no further than the floor lets it)
            turn = Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(nose * t), 4, "X") @ Matrix.Rotation(math.radians(roll * t), 4, "Y")
            m = Matrix.Translation((0, -out, 0)) @ Matrix.Translation(pivot) @ turn @ Matrix.Translation(-pivot)
            # (nose down, the back of its box comes up against the board over it, not through it)
            over = max((m @ p).z for p in box) - max(p.z for p in box) if box else 0.0
            m = Matrix.Translation((0, 0, -max(0.0, over - 0.004))) @ m
            if min((m @ p).z for p in every) > self.lo.z + 0.004:
                break
        self.move(parts, m)

    def torn(self, n, out=0.06, yaw=0.0, hang=24.0, side=None):
        """A drawer stuck `out` metres out whose front came off its box but for one upper corner: it hangs there askew by `hang` degrees."""
        side = side or self.side
        _, _, (lo, hi) = self.panels[n]
        wide, high = hi.x - lo.x, hi.z - lo.z
        room = max(0.0, lo.z - self.lo.z - 0.02)  # (it may not go through the floor)
        while hang > 4 and math.sin(math.radians(hang)) * wide * 0.92 > room + high * (1 - math.cos(math.radians(hang))) and lo.z < 0.5:
            hang -= 2
        pivot = Vector((lo.x + wide * 0.08 if side > 0 else hi.x - wide * 0.08, lo.y, hi.z - 0.03))
        m = Matrix.Translation((0, -0.012, 0)) @ Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(hang * side), 4, "Y") @ Matrix.Rotation(math.radians(5), 4, "X") @ Matrix.Translation(-pivot)
        m = Matrix.Translation((self.past([m @ Vector((x, lo.y, z)) for x in (lo.x, hi.x) for z in (lo.z, hi.z)]), 0, 0)) @ m

        def work(bm):
            crossing = [p for p in islands(bm) if min(v.co.y for v in p) < lo.y + 0.03 and max(v.co.y for v in p) > lo.y + 0.06]
            for p in crossing:  # (a front and box in one: cut apart, each closed)
                keep = set(p)
                faces = [f for f in bm.faces if f.verts[0] in keep]
                geom = list(keep) + list({e for f in faces for e in f.edges}) + faces
                cut = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, lo.y + 0.035, 0), plane_no=(0, 1, 0), dist=1e-5)
                bmesh.ops.split_edges(bm, edges=[e for e in cut["geom_cut"] if isinstance(e, bmesh.types.BMEdge)])
                bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
            for p in islands(bm):
                if max(v.co.y for v in p) < lo.y + 0.055:
                    for v in p:
                        v.co = m @ v.co
        for o in self.moving(n):
            edit(o, work)
        self.jam(n, out=out, yaw=yaw, nose=4.0, roll=0.0)
        self.move(self.moving(n), Matrix.Translation((self.past([v.co for o in self.moving(n) for v in o.data.vertices]), 0, 0)))

    def hinge(self, n):
        """The door's hinge side: +1 at +x. By its name, else the side its handle is not on."""
        if n not in self.hinged:
            self.hinged[n] = self._hinge(n)
        return self.hinged[n]

    def _hinge(self, n):
        _, side, (lo, hi) = self.panels[n]
        if side:
            return 1 if side == "L" else -1
        pull, tall = None, 0.0
        for o in self.moving(n):
            bm = bmesh.new()
            bm.from_mesh(o.data)
            for p in islands(bm):  # (its pull: the tallest of the narrow pieces on it — a hinge plate is lower)
                xs, zs = [v.co.x for v in p], [v.co.z for v in p]
                if max(xs) - min(xs) < (hi.x - lo.x) * 0.3 and max(zs) - min(zs) > tall and min(v.co.y for v in p) < lo.y + 0.012 and max(zs) - min(zs) < (hi.z - lo.z) * 0.8:
                    pull, tall = (max(xs) + min(xs)) / 2, max(zs) - min(zs)
            bm.free()
        if pull is None:  # (nothing on it to go by: a pair opens from the middle)
            return 1 if lo.x + hi.x > self.body_lo.x + self.body_hi.x else -1
        return -1 if pull > (lo.x + hi.x) / 2 else 1

    def hang(self, n, swing=None, sag=6.0):
        """A door swung out by `swing` degrees (as far as the room in front allows) on its upper hinge, the lower one torn out: the free side dropped by `sag`."""
        _, _, (lo, hi) = self.panels[n]
        s = self.hinge(n)
        most = math.degrees(math.asin(min(0.9, (FRONT_ROOM - 0.02 - (self.lo.y - lo.y if lo.y < self.lo.y else 0)) / (hi.x - lo.x))))
        swing = most if swing is None else min(swing, most)
        x = hi.x if s > 0 else lo.x
        top = Vector((x, hi.y - 0.01, hi.z - 0.05))
        every = [o.matrix_world @ v.co for o in self.moving(n) for v in o.data.vertices]
        floor = self.lo.z + 0.004 if self.lo.z < 0.05 else -9  # (a cupboard on the wall has none under it)
        while True:  # (it sags no further than the floor and the piece's place let it)
            turn = Matrix.Rotation(math.radians(swing * s), 4, "Z") @ Matrix.Rotation(math.radians(-sag * s), 4, "Y")
            m = Matrix.Translation(top) @ turn @ Matrix.Translation(-top)
            now = [m @ p for p in every]
            aside = self.past(now)
            if sag < 1 or min(p.z for p in now) > floor and abs(aside) < 0.035:
                break
            sag -= 0.5
        m = Matrix.Translation((aside, 0, 0)) @ m  # (the hinge that holds came half out of the wall)
        self.move(self.moving(n), m)
        for b in self.broke.get(n, []):
            b.transform(m)

    def snap(self, n, at=0.4, raw=True):
        """A door whose lower part (`at` of its height) is broken off along a slanting line."""
        self.hinge(n)
        parts, before = self.moving(n), len(self.core)
        lo, hi = bounds(parts)
        slant = self.rng.choice((-1, 1)) * self.rng.uniform(0.3, 0.55)
        self.split(parts, ((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z), (slant, 0, -1), size=(hi.z - lo.z) * at, reach=9, raw=raw)
        self.broke[n] = self.core[before:]

    def lean(self, n, x=None, out=0.1, slide=0.0, roll=0.0, front_only=True):
        """A door (or a drawer's front, off its box) that came off: on the floor, leaning back against the piece."""
        kind, _, (lo, hi) = self.panels[n]
        parts = self.moving(n)
        if kind == "Drawer" and front_only:
            for o in parts:  # (the box behind its front stayed inside; where it tore off is closed)
                edit(o, lambda bm: (bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y > lo.y + 0.05], context="VERTS"),
                                    bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)))
        lo, hi = bounds(parts)
        c = (lo + hi) / 2
        high = hi.z - lo.z
        at = Vector((x if x is not None else c.x + slide, self.body_lo.y, 0))
        tip = math.atan2(out, high)
        room = self.hi.x - self.lo.x + 2 * SIDE_ROOM
        while abs(roll) > 2 and math.cos(math.radians(roll)) * (hi.x - lo.x) + math.sin(math.radians(abs(roll))) * high > room:
            roll *= 0.9
        lift = max(0.0, math.sin(math.radians(abs(roll))) * (hi.x - lo.x) / 2)
        m = (Matrix.Translation(at + Vector((0, -out - 0.004, 0.002 + lift))) @ Matrix.Rotation(-tip, 4, "X")
             @ Matrix.Rotation(math.radians(roll), 4, "Y") @ Matrix.Translation(Vector((-c.x, -hi.y, -lo.z))))
        self.move(parts, m)
        a, b = bounds(parts)  # (a tall one leaning far still stands before the piece, not past its side)
        self.move(parts, Matrix.Translation((self.past([a, b]), 0, 0.002 - a.z)))

    def fallen(self, n, tip=13.0, side=None):
        """A door broken in two: the half that is left stands inside on its broken edge, askew against the end wall. The shelves in its way are gone."""
        side = side or self.side
        self.snap(n, at=0.42)
        lo, hi = bounds([o for o in self.moving(n) if o.name.startswith("BodyDoor")])
        high, wide = hi.z - lo.z, hi.x - lo.x
        self.settle()
        core = [o for o in self.objs() if o.name.startswith("Core")][-1:]
        top = self.body_lo.z + 0.1 + high * 1.1

        def strip(bm):
            for p in islands(bm):
                a, b = [min(v.co[k] for v in p) for k in range(3)], [max(v.co[k] for v in p) for k in range(3)]
                if b[2] - a[2] < 0.06 and b[0] - a[0] > wide * 0.7 and b[1] - a[1] > 0.12 and self.body_lo.z + 0.2 < a[2] < min(top, self.body_hi.z - 0.15):
                    bmesh.ops.delete(bm, geom=p, context="VERTS")
        for o in self.named("Body", "Accent", "Trim"):
            edit(o, strip)
        parts = self.moving(n) + core
        foot = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
        self.move(parts, Matrix.Rotation(math.radians(9), 4, "Z") @ Matrix.Rotation(math.radians(-8), 4, "X") @ Matrix.Rotation(math.radians(tip * side), 4, "Y") @ Matrix.Translation(-foot))
        a, b = bounds(parts)
        floor = self.body_lo.z + 0.03
        x = self.body_hi.x - 0.03 - b.x if side > 0 else self.body_lo.x + 0.03 - a.x
        self.move(parts, Matrix.Translation((x, (self.body_lo.y + self.body_hi.y) / 2 - (a.y + b.y) / 2 + 0.02, floor - a.z)))

    def pry(self, n, out=0.1, high=0.12):
        """A steel door's free lower corner bent out with a crowbar."""
        _, _, (lo, hi) = self.panels[n]
        x = lo.x if self.hinge(n) > 0 else hi.x
        self.dent(self.moving(n), (x, lo.y, lo.z + (hi.z - lo.z) * high), (0, -1, 0), min(0.6, (hi.z - lo.z) * 0.6), min(out, FRONT_ROOM - 0.02))

    def shelf_down(self, drop=0.16, side=None):
        """A shelf off its pins at one end: it lies slanting inside (only where the carcass has loose shelves)."""
        side = side or self.rng.choice((-1, 1))
        lo, hi = self.body_lo, self.body_hi
        roof = max(p[2][1].z for p in self.panels.values()) - 0.06  # (above the doors it is no shelf but the lid)
        fell = []
        for o in self.named("Body"):
            def work(bm):
                shelves = []
                for piece in islands(bm):
                    a = Vector(min(v.co[k] for v in piece) for k in range(3))
                    b = Vector(max(v.co[k] for v in piece) for k in range(3))
                    if b.z - a.z < 0.035 and b.x - a.x > (hi.x - lo.x) * 0.35 and b.y - a.y > (hi.y - lo.y) * 0.5 and lo.z + 0.2 < a.z < min(roof, hi.z - 0.06):
                        shelves.append((a.z, a, b, piece))
                if not shelves:
                    return
                _, a, b, piece = max(shelves, key=lambda q: q[0])
                pivot = Vector((b.x if side < 0 else a.x, 0, b.z))
                angle = math.asin(min(0.5, drop / (b.x - a.x)))
                m = Matrix.Translation(pivot) @ Matrix.Rotation(angle * side, 4, "Y") @ Matrix.Diagonal((0.985, 1, 1, 1)) @ Matrix.Translation(-pivot)
                for v in piece:
                    v.co = m @ v.co
                fell.append((a, b, m, piece[0].co.copy()))
            edit(o, work)
        for a, b, m, own in fell:  # what stood on it went to the floor long ago, a rail under it hangs with it
            for o in self.named(""):
                def clear(bm):
                    for piece in islands(bm):
                        p = Vector(min(v.co[k] for v in piece) for k in range(3))
                        q = Vector(max(v.co[k] for v in piece) for k in range(3))
                        if p.x < a.x - 0.02 or q.x > b.x + 0.02 or p.y < a.y - 0.03 or q.y > b.y + 0.03 or any((v.co - own).length < 1e-6 for v in piece):
                            continue
                        if abs(p.z - b.z) < 0.02 and q.z - p.z < 0.3:
                            bmesh.ops.delete(bm, geom=piece, context="VERTS")
                        elif 0 < a.z - q.z < 0.15 and q.x - p.x > (b.x - a.x) * 0.6:
                            for v in piece:
                                v.co = m @ v.co
                if o.data.vertices:
                    edit(o, clear)

    def part_of(self, parts, above, m):
        """Moves the pieces of these parts that stand wholly over a height; they stay over the piece, not past its side."""
        def each(bm):
            return [v for p in islands(bm) if min(v.co.z for v in p) > above for v in p]
        now = []
        for o in parts:
            edit(o, lambda bm: now.extend(m @ v.co for v in each(bm)))
        m = Matrix.Translation((self.past(now, 0.0), 0, 0)) @ m if now else m

        def work(bm):
            for v in each(bm):
                v.co = m @ v.co
        for o in parts:
            edit(o, work)

    def swept(self, x0, x1, above=0.895):
        """All that stood on the top between x0 and x1 is off it (lamps, instruments, cables)."""
        for o in self.named("Accent"):
            def work(bm):
                for p in islands(bm):
                    c = sum(v.co.x for v in p) / len(p)
                    if x0 < c < x1 and min(v.co.z for v in p) > above - 0.01:
                        bmesh.ops.delete(bm, geom=p, context="VERTS")
            edit(o, work)

    def emptied(self, name, z0, z1, wide=0.45):
        """The small things on the shelves between these heights are gone (they are pieces of the carcass's own part)."""
        for o in [o for o in self.objs() if o.name == name]:
            def work(bm):
                for p in islands(bm):
                    if min(v.co.z for v in p) > z0 and max(v.co.z for v in p) < z1 and max(v.co.x for v in p) - min(v.co.x for v in p) < wide:
                        bmesh.ops.delete(bm, geom=p, context="VERTS")
            edit(o, work)

    # ------------------------------------------------------------------ metal and wood

    def dent(self, names, at, push, radius, depth):
        """Sheet metal pushed in at a point along `push` (a direction): a smooth bowl folded along one sharp crease through its
        middle, rippled towards its rim, as a panel gives when something heavy hits it."""
        at, push = Vector(at), Vector(push).normalized()
        for b in [b for b in self.metal if min((self._closest(b.verts, at) - at).length, 9) < radius]:  # (the wall folded over them)
            self.metal.remove(b)
            b.free()
        u, w = [k for k in range(3) if abs(push[k]) < 0.9]
        m = 10
        turn = self.rng.uniform(0, math.tau)
        rim, ring = [], []
        for i in range(m):  # (two opposite corners lie on the crease: spokes 0 and m/2)
            a = turn + (i + (0 if i % (m // 2) == 0 else self.rng.uniform(-0.2, 0.2))) * math.tau / m
            q = radius * self.rng.uniform(0.8, 1.0)
            rim.append(Vector((math.cos(a) * q, math.sin(a) * q)))
            ring.append(self.rng.uniform(0.8, 1.15))
        crease = Vector((math.cos(turn), math.sin(turn)))
        steps = (0.2, 0.42, 0.64, 0.84, 1.0)
        cuts = [(Vector((0, 0)), p) for p in rim] + [(rim[i] * t, rim[(i + 1) % m] * t) for t in steps for i in range(m)]

        def share(v):
            d = v.co - at
            deep = d.dot(push)
            if deep > radius:
                return 0.0
            p = Vector((d[u], d[w]))
            for i in range(m):
                a, b = rim[i], rim[(i + 1) % m]
                det = a.x * b.y - a.y * b.x
                x, y = (p.x * b.y - p.y * b.x) / det, (a.x * p.y - a.y * p.x) / det
                if x < -1e-6 or y < -1e-6:
                    continue
                t = x + y
                if t >= 1:
                    return 0.0
                k = y / t if t > 1e-9 else 0.0
                buckle = 1 + ((ring[i] * (1 - k) + ring[(i + 1) % m] * k) - 1) * 4 * t * (1 - t)  # (the metal ripples round the blow)
                side = min(1.0, abs(p.x * crease.y - p.y * crease.x) / (radius * 0.45))
                bowl = (1 - t * t) ** 2 * (1 - 0.32 * side)                                       # (a bowl folded along the crease)
                return bowl * buckle * min(1.0, max(0.0, (radius - deep) / (radius * 0.6)))
            return 0.0
        targets = names if isinstance(names, list) else self.named(*([names] if isinstance(names, str) else names))
        for o in targets:
            if not o.data.vertices:
                continue

            def work(bm):
                for a, b in cuts:
                    lo = Vector((min(a.x, b.x) - 0.004, min(a.y, b.y) - 0.004))
                    hi = Vector((max(a.x, b.x) + 0.004, max(a.y, b.y) + 0.004))
                    near = []
                    for f in bm.faces:
                        pu, pw, pn = [v.co[u] - at[u] for v in f.verts], [v.co[w] - at[w] for v in f.verts], [(v.co - at).dot(push) for v in f.verts]
                        if min(pn) < radius and min(pu) < hi.x and max(pu) > lo.x and min(pw) < hi.y and max(pw) > lo.y:
                            near.append(f)
                    if not near:
                        continue
                    co, no = at.copy(), Vector((0, 0, 0))
                    co[u] += a.x
                    co[w] += a.y
                    no[u], no[w] = -(b.y - a.y), b.x - a.x
                    bmesh.ops.bisect_plane(bm, geom=list({v for f in near for v in f.verts}) + list({e for f in near for e in f.edges}) + near, plane_co=co, plane_no=no.normalized(), dist=0.0015)
                for v in bm.verts:
                    v.co += push * depth * share(v)
            edit(o, work, 32.0)

    @staticmethod
    def _closest(verts, at):
        """The nearest point to `at` of the box round these vertices."""
        lo = Vector(min(v.co[k] for v in verts) for k in range(3))
        hi = Vector(max(v.co[k] for v in verts) for k in range(3))
        return Vector(min(max(at[k], lo[k]), hi[k]) for k in range(3))

    def split(self, names, corner, normal, size=0.22, teeth=9, reach=0.5, raw=True):
        """A corner of a board broken off along a ragged line: `corner` a point at it, `normal` from the board into what is gone."""
        corner, normal = Vector(corner), Vector(normal).normalized()
        thin = min(range(3), key=lambda k: abs(normal[k]))  # (the board's thickness is where the line does not lean)
        across = Vector((0, 0, 0))
        across[thin] = 1
        along = normal.cross(across).normalized()
        a = corner - normal * size
        span = size * (3.2 if thin == 2 else 1.6)
        line = [(-span, 0.0)] + [(-span + 2 * span * (i + 0.5 + self.rng.uniform(-0.3, 0.3)) / teeth, self.rng.uniform(-0.028, 0.028)) for i in range(teeth)] + [(span, 0.0)]
        cutter = bmesh.new()
        ring = [a + along * u + normal * w for u, w in line] + [a + along * span + normal * size * 3, a - along * span + normal * size * 3]
        low = [cutter.verts.new(p - across * 0.4) for p in ring]
        high = [cutter.verts.new(p + across * 0.4) for p in ring]
        cutter.faces.new(low)
        cutter.faces.new(reversed(high))
        for i in range(len(ring)):
            j = (i + 1) % len(ring)
            cutter.faces.new((low[j], low[i], high[i], high[j]))
        bmesh.ops.recalc_face_normals(cutter, faces=cutter.faces)
        me = bpy.data.meshes.new("_cut")
        cutter.to_mesh(me)
        cutter.free()
        tool = bpy.data.objects.new("_cut", me)
        bpy.context.scene.collection.objects.link(tool)
        for o in (names if isinstance(names, list) else self.named(names)):
            whole = bmesh.new()
            whole.from_mesh(o.data)
            near = [v for p in islands(whole) if (self._closest(p, corner) - corner).length < size * reach for v in p]
            if not near:
                whole.free()
                continue
            # (a part is many boards run into one another: only those at the corner are cut, each closed by itself)
            board = whole.copy()
            keep = {v.index for v in near}
            bmesh.ops.delete(board, geom=[v for v in board.verts if v.index not in keep], context="VERTS")
            bmesh.ops.delete(whole, geom=near, context="VERTS")
            whole.to_mesh(o.data)
            whole.free()
            cut = bpy.data.objects.new("_board", bpy.data.meshes.new("_board"))
            board.to_mesh(cut.data)
            board.free()
            bpy.context.scene.collection.objects.link(cut)
            mod = cut.modifiers.new("cut", "BOOLEAN")
            mod.object, mod.operation, mod.solver, mod.use_self = tool, "DIFFERENCE", "EXACT", True
            deps = bpy.context.evaluated_depsgraph_get()
            done = bpy.data.meshes.new_from_object(cut.evaluated_get(deps))
            if raw and not o.name.startswith("AccentEdge"):
                self._break(done, a, along, normal, across, span)

            def join(bm):
                bm.from_mesh(done)
            edit(o, join)
            bpy.data.objects.remove(cut, do_unlink=True)
        bpy.data.objects.remove(tool, do_unlink=True)

    def stub(self, corner, size):
        """The end wall under a broken corner of the top: its upper front corner is gone with it (it stood up bare past the break)."""
        def work(bm):
            for p in islands(bm):
                lo, hi = [min(v.co[k] for v in p) for k in range(3)], [max(v.co[k] for v in p) for k in range(3)]
                if hi[0] - lo[0] > 0.05 or hi[2] < corner.z - 0.08 or hi[2] - lo[2] < 0.3 or min(abs(lo[0] - corner.x), abs(hi[0] - corner.x)) > 0.06:
                    continue
                for v in p:
                    if v.co.z > hi[2] - 0.05 and v.co.y < corner.y + size:
                        v.co.z -= 0.09
        for o in self.named("Body"):
            edit(o, work)

    def _break(self, mesh, a, along, normal, across, span):
        """The broken edge of a board: its raw inside (the faces the cut made, a hair in front of them) and splinters out of it."""
        raw = bmesh.new()
        raw.from_mesh(mesh)
        raw.normal_update()

        def made(face):
            d = face.calc_center_median() - a
            return abs(d.dot(normal)) < 0.034 and abs(d.dot(along)) < span and face.normal.dot(normal) > 0.3 and abs(face.normal.dot(across)) < 0.2
        bmesh.ops.delete(raw, geom=[q for q in raw.faces if not made(q)], context="FACES")
        if not raw.faces:
            raw.free()
            return
        for v in raw.verts:
            v.co += normal * 0.0012
        for layer in list(raw.loops.layers.uv)[1:]:  # (the baked maps know nothing of what is inside)
            raw.loops.layers.uv.remove(layer)
        self.core.append(raw)
        tris = raw.copy()
        bmesh.ops.triangulate(tris, faces=tris.faces)
        thick = max(max(v.co.dot(across) for v in raw.verts) - min(v.co.dot(across) for v in raw.verts), 0.004)
        area = [q.calc_area() for q in tris.faces]
        count = max(2, round(sum(area) / thick / 0.045))
        for q in self.rng.choices(list(tris.faces), weights=area, k=count):  # (each grows out of the raw face itself)
            i, j = sorted((self.rng.random(), self.rng.random()))
            at = q.verts[0].co * i + q.verts[1].co * (j - i) + q.verts[2].co * (1 - j)
            long, w = 0.008 + 0.07 * self.rng.random() ** 2.2, self.rng.uniform(0.005, 0.014)
            h = min(thick * 0.3, self.rng.uniform(0.0012, 0.004))
            tip = at + normal * long + along * (self.rng.uniform(-0.8, 0.8) * long) + across * self.rng.uniform(-0.1, 0.1) * long
            root = self.rng.uniform(0.004, 0.009)
            b = bmesh.new()
            base = [b.verts.new(at - normal * root + along * x * w + across * y * h) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            top = b.verts.new(tip)
            b.faces.new(base)
            for e in range(4):
                b.faces.new((base[e], base[(e + 1) % 4], top))
            bmesh.ops.recalc_face_normals(b, faces=b.faces)
            self.core.append(b)
        tris.free()

    # ------------------------------------------------------------------ the whole piece

    def settle(self):
        """The runners and the broken edges become parts of the piece: from here on they move with it."""
        if self.metal:
            S.part("Runner", self.metal)
        if self.core:
            S.part("Core" + ("B" if any(o.name == "Core" for o in self.objs()) else ""), self.core, sharp_angle=20)
        self.metal, self.core, self.broke = [], [], {}

    def castor(self, sx, sy, below=0.16, angle=None):
        """The wheel at that corner is gone: the piece is down on it, turned about the line through its neighbours."""
        self.settle()
        cx, cy = (self.body_lo.x + self.body_hi.x) / 2, (self.body_lo.y + self.body_hi.y) / 2
        gap = 0.0
        for o in self.named("Accent", "Trim", "Body"):
            def work(bm):
                nonlocal gap
                for piece in islands(bm):
                    if max(v.co.z for v in piece) > below:
                        continue
                    c = sum((v.co for v in piece), Vector()) / len(piece)
                    if (c.x - cx) * sx > 0.08 and (c.y - cy) * sy > 0.05:
                        gap = max(gap, max(v.co.z for v in piece))
                        bmesh.ops.delete(bm, geom=piece, context="VERTS")
            edit(o, work)
        lo, hi = bounds(self.objs())
        reach = abs((hi.x - lo.x) * 0.42) + abs((hi.y - lo.y) * 0.42)
        tilt = math.radians(angle) if angle else math.atan2(max(gap - 0.02, 0.03), reach)
        axis = Vector((-sy, sx, 0)).normalized()
        self.move(self.objs(), Matrix.Rotation(tilt, 4, axis))
        self.floor()

    def rack(self, degrees, back=0.0):
        """The carcass out of square: sheared to the side (and back), its foot where it was."""
        self.settle()
        m = Matrix.Identity(4)
        m[0][2], m[1][2] = math.tan(math.radians(degrees)), math.tan(math.radians(back))
        self.move(self.objs(), m)

    def floor(self):
        lo, _ = bounds(self.objs())
        if self.lo.z < 0.05:  # (a cupboard on the wall stays up there)
            self.move(self.objs(), Matrix.Translation((0, 0, -lo.z)))

    def tip(self, parts, degrees, above):
        """A screen tipped on its neck: the pieces that start over `above` turn, the foot and the neck stay."""
        head = []
        for o in parts:
            bm = bmesh.new()
            bm.from_mesh(o.data)
            head.append((o, [v.index for p in islands(bm) if min(v.co.z for v in p) > above for v in p]))
            bm.free()
        pts = [o.data.vertices[i].co for o, q in head for i in q]
        c = Vector(((min(p.x for p in pts) + max(p.x for p in pts)) / 2, 0, min(p.z for p in pts) + 0.05))
        m = Matrix.Translation(c) @ Matrix.Rotation(math.radians(degrees), 4, "Y") @ Matrix.Translation(-c)
        m = Matrix.Translation((self.past([m @ p for p in pts], 0.0), 0, 0)) @ m
        for o, q in head:
            for i in q:
                o.data.vertices[i].co = m @ o.data.vertices[i].co
            edit(o, lambda bm: None)

    # ------------------------------------------------------------------ what was put there or fell on it

    def boards(self, rows, x0=None, x1=None, width=0.1, thick=0.02, name=False):
        """Planks nailed across the front, at heights `rows` (z, tilt in degrees), rough at the ends, two nails an end."""
        x0 = self.body_lo.x if x0 is None else x0
        x1 = self.body_hi.x if x1 is None else x1
        self.remove([o for o in self.objs() if MOVES.search(o.name) and o.name.startswith(("AccentHandle", "AccentKnob", "TrimHandle", "TrimKnob"))])
        behind = [o for o in self.objs() if MOVES.search(o.name) and o.name.startswith("Body")]
        behind = [v.co.y for o in behind for v in o.data.vertices if x0 - 0.02 < v.co.x < x1 + 0.02]
        y = min(behind + [self.body_lo.y + 0.03])
        planks, nails = [], []
        for i, (z, tilt) in enumerate(rows):
            w = width * self.rng.uniform(0.85, 1.15)
            half = ((x1 - x0) / 2 - w / 2 * abs(math.sin(math.radians(tilt)))) / math.cos(math.radians(tilt)) - 0.003 - self.rng.uniform(0, 0.006)
            b = S.rbox((half * 2, thick, w), (0, 0, 0), r=0.003, seg=1)
            for v in b.verts:  # (sawn by hand: the ends not square, the edge a little wavy)
                v.co.x += (v.co.z / w) * (0.006 if v.co.x > 0 else -0.005)
                v.co.z += 0.004 * math.sin(v.co.x * 9 + i)
            m = Matrix.Translation(((x0 + x1) / 2, y - thick / 2 - 0.006 - 0.004 * i, z)) @ Matrix.Rotation(math.radians(tilt), 4, "Y")
            b.transform(m)
            planks.append(b)
            for sx in (-1, 1):
                for sz in (-1, 1):
                    p = m @ Vector((sx * (half - 0.0125), -thick / 2, sz * w * 0.24))
                    nails.append(S.rcyl(0.008, 0.007, tuple(p), axis="Y", seg=8, r=0.002, bevel_seg=1))
        S.part("Plank" + ("B" if name else ""), planks)  # (a second set of them on one piece: a part of its own)
        S.part("Nail" + ("B" if name else ""), nails)

    def under(self):
        """What a thing falling on the piece lands on: (x, y) → the height, or None off its level tops."""
        trees = []
        for o in self.objs():
            bm = bmesh.new()
            bm.from_mesh(o.data)
            trees.append(BVHTree.FromBMesh(bm))
            bm.free()

        def at(x, y):
            hits = [h for t in trees if (h := t.ray_cast(Vector((x, y, 5)), Vector((0, 0, -1))))[0] is not None]
            if not hits:
                return None
            p, normal, _, _ = max(hits, key=lambda h: h[0].z)
            return p.z if normal.z > 0.9 and p.z > self.body_lo.z + 0.35 else None
        return at

    def rubble(self, n=9, x=None, y=None, size=0.05, spread=0.16):
        """Plaster off the ceiling: broken slabs and crumbs in a heap, thin, one face still flat."""
        x = (self.body_lo.x + self.body_hi.x) / 2 + self.rng.uniform(-0.15, 0.15) if x is None else x
        y = self.body_hi.y - 0.13 if y is None else y
        out, under = [], self.under()
        for i in range(n):
            s = size * (1.5 if i < 2 else self.rng.uniform(0.35, 1.0))
            b = bmesh.new()
            k = self.rng.randint(5, 7)
            ring = [(math.cos(t * math.tau / k + self.rng.uniform(-0.3, 0.3)) * s * self.rng.uniform(0.65, 1.1),
                     math.sin(t * math.tau / k + self.rng.uniform(-0.3, 0.3)) * s * self.rng.uniform(0.5, 0.95)) for t in range(k)]
            th = min(0.022, s * 0.5)
            low = [b.verts.new((u * self.rng.uniform(0.75, 0.95), w * self.rng.uniform(0.75, 0.95), 0)) for u, w in ring]
            high = [b.verts.new((u, w, th * self.rng.uniform(0.8, 1.1))) for u, w in ring]
            b.faces.new(reversed(low))
            b.faces.new(high)
            for a in range(k):
                c = (a + 1) % k
                b.faces.new((low[a], low[c], high[c], high[a]))
            tip = self.rng.uniform(4, 20) if i > 1 else self.rng.uniform(2, 8)
            d = spread * math.sqrt(self.rng.random())
            a = self.rng.uniform(0, math.tau)
            px, py = x + math.cos(a) * d * 1.5, y + math.sin(a) * d * 0.6
            z = under(px, py)
            if z is None:
                b.free()
                continue
            b.transform(Matrix.Translation((px, py, z + 0.001 + (0.012 if i % 3 == 2 else 0)))
                        @ Matrix.Rotation(self.rng.uniform(0, math.tau), 4, "Z") @ Matrix.Rotation(math.radians(tip), 4, "X"))
            out.append(b)
        if out:
            S.part("Rubble", out, sharp_angle=25)

    # ------------------------------------------------------------------ out

    def fit(self):
        """Into the kind's own footprint again: what the leaning took past a side is squeezed back, the front may reach a little
        out, a door hanging before the piece SIDE_ROOM past its side."""
        ends = [(bounds([o]), SIDE_ROOM if MOVES.search(o.name) or o.name.startswith("Core") else 0.0) for o in self.objs()]
        lo = Vector((min(a.x + r for (a, _), r in ends), min(a.y for (a, _), _ in ends), 0))
        hi = Vector((max(b.x - r for (_, b), r in ends), max(b.y for (_, b), _ in ends), 0))
        for k in (0, 1):
            low = self.lo[k] - (FRONT_ROOM if k == 1 else 0)
            size, room = hi[k] - lo[k], self.hi[k] - low
            scale = min(1.0, room / size)
            if scale < 0.9:
                print(f"SQUEEZED {self.name}{self.k}: {'xy'[k]} {scale:.2f}")
            shift = Matrix.Identity(4)
            shift[k][k] = scale
            a, b = lo[k] * scale, hi[k] * scale
            shift[k][3] = low - a if a < low else self.hi[k] - b if b > self.hi[k] else 0.0
            self.move(self.objs(), shift)
        low = bounds(self.objs())[0].z
        if self.lo.z < 0.05 and low < -0.012:  # (else the whole piece would stand in the air on it)
            print(f"UNDER THE FLOOR {self.name}{self.k}: {low:.3f}")
        self.floor()

    def export(self, root):
        self.settle()
        self.remove([o for o in self.objs() if not o.data.vertices])
        self.fit()
        path = os.path.join(root, "Props", "Looks", f"{self.name}_broken{self.k}.fbx")
        S.export_fbx(path, self.objs())
        lo, hi = bounds(self.objs())
        tris = sum(len(p.vertices) - 2 for o in self.objs() for p in o.data.polygons)
        print(f"LOOK {self.name}_broken{self.k} tris {tris} x {lo.x:.2f}..{hi.x:.2f} y {lo.y:.2f}..{hi.y:.2f} z {hi.z:.2f} (own y {self.lo.y:.2f} z {self.hi.z:.2f})")


# --------------------------------------------------------------------------- the recipes

def fronts(w, *numbers):
    return [o for n in (numbers or w.order) for o in w.moving(n)]


def medicine_cabinet(w, k):
    """Glass doors over steel ones; nothing left on its shelves (the red cross on top is not a thing on a shelf)."""
    w.emptied("Trim", 1.1, 1.6)
    sign = [o for o in w.objs() if o.name in ("Body", "Trim")]
    if k in (1, 4):  # (the cross on top knocked askew, or gone with its feet)
        w.part_of(sign, 1.645, Matrix.Translation((0.03, 0, -0.012)) @ Matrix.Translation((0, 0, 1.65)) @ Matrix.Rotation(math.radians(13), 4, "Y") @ Matrix.Translation((0, 0, -1.65)))
    else:
        w.emptied("Body", 1.645, 9, wide=0.5)
        w.emptied("Trim", 1.645, 9)
    doors(w, k, metal=True)


def mirror_sink(w, k):
    """The washroom's basin on its cupboard, the mirror over it hung askew or gone (whole ones left are cracked in the game)."""
    mirror = [o for o in w.objs() if o.name in ("Accent", "Eye")]
    if k == 2:
        w.part_of(mirror, 1.1, Matrix.Translation((0.2, 0, 1.86)) @ Matrix.Rotation(math.radians(11), 4, "Y") @ Matrix.Translation((-0.2, 0, -1.86)))
    elif k == 3:
        w.drop("Eye")
        w.emptied("Accent", 1.11, 9, wide=9)
    doors(w, k)


def drawers(w, k, wheels=False, metal=True):
    """A stack of drawers: gutted / rammed or nailed shut / its fronts off / given way."""
    t, s = w.order, w.side
    n = len(t)
    mid = (w.body_lo + w.body_hi) / 2
    high = w.panels[t[0]][2][1].z - w.panels[t[-1]][2][0].z
    if k == 1:     # gutted: one is left, its front hanging by a corner
        keep = w.rng.randrange(max(0, n // 2 - 1), n - 1)
        w.gone(*[q for i, q in enumerate(t) if i != keep])
        w.torn(t[keep], out=0.06, yaw=5 * s, hang=26)
        if metal:
            w.dent("Body", (w.body_hi.x, 0, mid.z), (-1, 0, 0), high * 0.3, 0.05)
    elif k == 2 and metal:  # rammed: something heavy hit the fronts, they are folded into each other
        c = w.panels[t[n // 2]][2]
        w.dent(fronts(w), (mid.x + 0.04 * s, w.lo.y, (c[0].z + c[1].z) / 2), (0, 1, 0), min(0.46, high * 0.52), min(0.15, high * 0.19))
        w.jam(t[0], out=0.03, yaw=-4 * s, nose=-6, roll=3 * s)
        w.jam(t[-1], out=0.02, yaw=4 * s, nose=4)
    elif k == 2:   # planks nailed over it, a front broken under them
        w.gone(t[1])
        w.jam(t[0], out=0.0, yaw=0, nose=0, roll=3.5 * s)
        z0, z1 = w.panels[t[-1]][2][0].z, w.panels[t[0]][2][1].z
        w.boards([(z0 + (z1 - z0) * 0.72, 9 * s), (z0 + (z1 - z0) * 0.4, -12 * s), (z0 + (z1 - z0) * 0.18, 4 * s)])
    elif k == 3 and wheels:  # torn open in a hurry: one front hanging, one box nose down, the rest gone
        w.drop("AccentDefib", "AccentPaddle", "TrimPaddle", "AccentBezel", "AccentCable", "Eye", "AccentTray", "AccentInstrument", "AccentBur")
        w.emptied("AccentKnob", 0.97, 1.2)
        w.torn(t[0], out=0.06, yaw=-4 * s, hang=20)
        w.torn(t[-2], out=0.07, yaw=6 * s, hang=24, side=-s)
        w.gone(*t[1:-2])
        w.jam(t[-1], out=0.02, yaw=0, nose=5, roll=8 * s)
        w.dent("Body", (w.body_hi.x, 0, mid.z), (-1, 0, 0), high * 0.45, 0.07)
        w.rack(-4 * s)
    elif k == 3:   # the front of the lowest leaning on it, the one above hanging by a corner
        w.gone(*t[1:-2])
        w.torn(t[-2], out=0.05, yaw=-3 * s, hang=20)
        if n > 2:
            w.jam(t[0], out=0.0, yaw=0, nose=0, roll=-4 * s)
        w.runners(t[-1])
        w.lean(t[-1], out=0.1, roll=9 * s)
        w.rubble(8, spread=min(0.16, (w.body_hi.x - w.body_lo.x) * 0.22), size=0.045)
    elif wheels:   # down on three wheels, what was on it gone, drawers slid out on that side
        w.drop("AccentDefib", "AccentPaddle", "TrimPaddle", "AccentBezel", "AccentSharps", "AccentCable", "Eye", "AccentTray", "AccentInstrument", "AccentBur", "AccentCotton")
        w.emptied("AccentKnob", 0.97, 1.2)
        w.gone(t[0], t[1])
        w.torn(t[n // 2], out=0.07, yaw=5 * s, hang=20, side=-s)
        w.jam(t[-1], out=0.06, yaw=-5 * s, nose=5, roll=-3 * s)
        w.castor(s, -1)
    else:          # out of square: the carcass gave way, the drawers sit crooked in it
        w.gone(t[1])
        w.torn(t[0], out=0.03, yaw=3 * s, hang=18)
        w.jam(t[-1], out=0.03, yaw=-5 * s, nose=9, roll=8 * s)
        if n > 3:
            w.jam(t[-2], out=0.0, yaw=0, nose=-5, roll=-7 * s)
        if metal:
            w.dent("Body", (w.body_lo.x, -0.05, w.body_hi.z * 0.7), (1, 0, 0), high * 0.36, 0.09)
        w.rack(5.0)


def doors(w, k, metal=False, hung=False):
    """Doors in one row or two: one gone and one broken on its last hinge / rammed or nailed shut / off and leaning / the inside down."""
    t = w.order
    low = [n for n in t if w.panels[n][2][0].z < w.body_lo.z + 0.3] or t
    pairs = [low[i:i + 2] for i in range(0, len(low), 2)]
    upper = [n for n in t if n not in low]
    mid = (w.body_lo + w.body_hi) / 2
    z0 = min(w.panels[n][2][0].z for n in t)
    z1 = max(w.panels[n][2][1].z for n in t)
    tall = z1 - z0 > 1.2
    first = 0 if w.side < 0 else 1  # (which door of a pair is the one that is left)
    if metal and tall:
        first = k % 2
    if k == 1:
        for i, p in enumerate(pairs):
            lost = p[(i + first) % len(p)]
            w.gone(lost)
            for n in p:
                if n != lost and i < 2:
                    if not metal and not hung:
                        w.snap(n, at=0.42 if tall else 0.36)
                    w.hang(n, sag=4 if tall else 7)
        for n in upper[:1]:
            w.hang(n, sag=4)
        w.shelf_down(drop=0.24)
    elif k == 2 and metal:
        w.remove([o for o in fronts(w) if o.name.startswith("Eye")])  # (the glass is out)
        w.dent(fronts(w), (mid.x - 0.05, w.lo.y, z0 + (z1 - z0) * 0.45), (0, 1, 0), min(0.5, (z1 - z0) * 0.5), 0.15)
        w.dent("Body", (w.body_hi.x, 0, z0 + (z1 - z0) * 0.6), (-1, 0, 0), min(0.34, (z1 - z0) * 0.34), 0.06)
        w.hang(low[-1], swing=9, sag=3)
    elif k == 2:   # (the hung door in its plane, or it would stand out through the planks)
        w.gone(low[-1] if first else low[0])
        w.hang(low[0] if first else low[-1], swing=0, sag=3.5)
        tilt = w.side * (1.0 if w.body_hi.x - w.body_lo.x < 1.0 else 0.5)
        rows = [(0.8, 8), (0.52, -7), (0.24, 5)] if z1 - z0 > 0.5 else [(0.68, 5), (0.28, -6)]
        w.boards([(z0 + (z1 - z0) * (q + w.rng.uniform(-0.04, 0.04)), a * tilt) for q, a in rows])
    elif k == 3 and hung:   # off one of its hooks: the whole cupboard hangs askew, a door open under its own weight
        w.gone(low[0])
        w.hang(low[1], sag=9)
        c = Vector((w.body_hi.x - 0.05, 0, w.body_hi.z - 0.05))
        w.move(w.objs(), Matrix.Translation(c) @ Matrix.Rotation(math.radians(-9), 4, "Y") @ Matrix.Translation(-c))
    elif k == 3 and tall and metal:   # one gone, the corner of the other prised out
        for n in low:
            if n != low[first]:
                w.gone(n)
        w.pry(low[first])
        w.hang(low[first], swing=3, sag=2.5)
        for n in upper:
            w.drop(f"EyeDoor{n}")
        w.gone(*upper[1:])
        for n in upper[:1]:
            w.hang(n, sag=7)
        w.shelf_down(drop=0.3)
        w.rubble(9)
    elif k == 3 and tall:   # one broken in two, half of it standing inside, the other off its lower hinge
        w.fallen(low[1 - first], side=1 if first == 0 else -1)
        w.hang(low[first], sag=5)
        w.rubble(9)
    elif k == 3:   # one fallen crooked across the front, the other hanging behind it in its plane
        for n in low[2:3]:
            w.gone(n)
        w.hang(low[first], swing=0, sag=5)
        w.lean(low[1 - first], out=0.1, roll=17 * (1 if first else -1))
        for n in upper:
            w.drop(f"EyeDoor{n}")
        w.gone(*upper[1:])
        for n in upper[:1]:
            w.hang(n, sag=8)
        w.rubble(9)
    else:          # stripped: no door left (a steel one hangs by a corner), the shelves down, the carcass giving way
        left = low[first] if metal else None
        w.gone(*[n for n in t if n != left])
        if metal:
            w.dent("Body", (w.body_lo.x, 0, z0 + (z1 - z0) * 0.55), (1, 0, 0), min(0.42, (z1 - z0) * 0.42), 0.1)
            w.hang(left, sag=11 if tall else 16)
        w.shelf_down(drop=0.36, side=w.side)
        w.shelf_down(drop=0.24, side=-w.side)
        if w.body_hi.z < 1.0:  # (a low one is seen from above: a corner of its top broken off)
            top = [o for o in w.named("") if o.name != "Body" and bounds([o])[1].z > w.body_hi.z - 0.01]
            corner = Vector((w.body_hi.x if w.side > 0 else w.body_lo.x, w.lo.y, w.body_hi.z))
            w.stub(corner, 0.24)
            w.split(top or w.named("Body"), corner, (w.side, -0.9, 0), 0.24)
        w.rack((-4.0 if tall else -5.0) * (1 if hung else w.side))


def parts_cabinet(w, k):
    """Steel doors below, a bank of forty little drawers over them: ripped out in heaps, what is left crooked."""
    w.bank(k)
    doors(w, k, metal=True)


def desk(w, k):
    """The office desk: a pedestal of three drawers under one side of the top."""
    t = w.order
    if k == 1:    # the drawers taken, the monitor broken off its foot
        w.gone(*t)
        w.monitor(snapped=True)
        w.rubble(9, x=-0.35, y=0.12)
    elif k == 2:  # a corner of the top broken off, two drawers hanging out
        w.split(["Body"], (w.body_lo.x, w.body_lo.y, w.top), (-1, -0.8, 0), 0.24)
        w.torn(t[1], out=0.07, yaw=-4, hang=22)
        w.jam(t[2], out=0.1, yaw=9, nose=8, roll=5)
        w.gone(t[0])
        w.monitor(face_down=True)
    elif k == 3:  # the pedestal came off its screws and leans, a drawer out of it
        w.gone(t[2])
        w.torn(t[1], out=0.06, yaw=3, hang=20)
        w.pedestal(roll=7, turn=-9)
        w.monitor(tilt=-14)
    else:         # planks nailed over the drawers
        lo, hi = w.panels[t[1]][2]
        w.gone(t[1])
        w.boards([(0.55, 9), (0.3, -8)], x0=lo.x - 0.03, x1=hi.x + 0.03, width=0.085)
        w.monitor(snapped=True)
        w.rubble(7, x=0.1, y=0.18)


def executive_desk(w, k):
    """The director's desk: two pedestals of three drawers, wood, a lamp."""
    left, right = [n for n in w.order if w.panels[n][2][0].x < 0], [n for n in w.order if w.panels[n][2][0].x > 0]
    if k == 1:
        w.gone(*left, right[1])
        w.torn(right[0], out=0.08, yaw=5, hang=24)
        w.drop("AccentLamp", "AccentShade", "Eye")
        w.rubble(12, x=0.45, y=0.2, size=0.06)
    elif k == 2:
        w.split([o.name for o in w.named("Body", "Trim")], (w.body_hi.x, w.body_lo.y, w.top), (1, -0.8, 0), 0.26)
        w.torn(left[1], out=0.08, yaw=-5, hang=24)
        w.jam(right[2], out=0.05, yaw=6, nose=9, roll=6)
        w.gone(left[0])
        w.remove(w.moving(right[0]) + w.moving(right[1]))  # (their runners went with the side that broke off)
    else:
        w.gone(right[2], left[2])
        w.jam(right[1], out=0.0, yaw=0, nose=0, roll=3)
        for side in (left, right):
            lo, hi = w.panels[side[1]][2]
            w.boards([(0.58, 7), (0.33, -9)], x0=lo.x - 0.03, x1=hi.x + 0.03, width=0.09, name=side is right)
        w.drop("AccentLamp", "AccentShade", "Eye")


def dental_counter(w, k):
    """The surgery's cabinet run: drawers and a sink cupboard below, cupboards on the wall."""
    if k == 1:
        w.gone(1, 2, 5, 7, 10)
        w.torn(0, out=0.06, yaw=4, hang=20)
        w.jam(6, out=0.1, yaw=-7, nose=10, roll=5)
        w.hang(8)
        w.snap(8)
        w.hang(9, sag=10)
        w.gone(11)
    elif k == 2:
        w.dent(fronts(w, 4, 5, 6, 1, 2, 3), (-0.42, w.lo.y, 0.5), (0, 1, 0), 0.4, 0.14)
        w.drop("AccentAutoclave", "AccentFoot", "AccentSteel", "AccentDisplay")
        w.gone(8, 11, 12)
        w.hang(7, sag=7)
        w.hang(10, sag=9)
        w.jam(0, out=0.03, yaw=-3, nose=4, roll=3)
    else:
        w.gone(4, 6, 9, 12, 1, 7)
        w.torn(5, out=0.08, yaw=5, hang=24)
        w.torn(0, out=0.05, yaw=-4, hang=18, side=-w.side)
        w.jam(2, out=0.06, yaw=-7, nose=10, roll=7)
        w.jam(3, out=0.0, yaw=0, nose=0, roll=5)
        w.lean(8, out=0.1, roll=17)
        w.drop("AccentGlassDoor10")
        w.hang(11, sag=13)
        w.hang(10, swing=6, sag=6)
        w.drop("AccentDispenser", "AccentPaper", "AccentRack")


def dental_lab_bench(w, k):
    """The technicians' bench: three pedestals of drawers, two shallow ones over the knees."""
    if k == 1:     # one pedestal gutted, the gear over it swept off, a corner of the top gone
        w.gone(0, 1, 2, 9, 4)
        w.swept(-0.95, -0.1)
        w.split([o for o in w.objs() if o.name == "Body"], (-0.9, 0.36, 1.35), (-1, 0, 0.62), 0.42, reach=0.4)
        w.split([o for o in w.objs() if o.name == "AccentSteel"], (-0.9, 0.36, 1.35), (-1, 0, 0.62), 0.44, reach=0.4, raw=False)
        w.torn(3, out=0.07, yaw=5, hang=20)
        w.jam(5, out=0.05, yaw=-5, nose=5, roll=5)
        w.torn(7, out=0.08, yaw=-5, hang=26)
    elif k == 2:   # a pedestal rammed, the other emptied
        w.gone(10, 7, 8, 5)
        w.swept(0.1, 0.95)
        w.torn(6, out=0.09, yaw=5, hang=24)
        w.jam(9, out=0.08, yaw=-6, nose=16, roll=6)
        w.dent(fronts(w, 0, 1, 2), (-0.73, w.lo.y, 0.5), (0, 1, 0), 0.36, 0.12)
        w.rubble(10, x=0.45, y=0.05, size=0.055)
    else:          # everything off it
        w.gone(3, 4, 0, 8, 9)
        w.swept(-0.95, 0.95)
        w.emptied("Body", 0.9, 9, wide=9)
        w.emptied("Accent", 0.9, 9, wide=9)
        w.lean(5, out=0.1, roll=14)
        w.torn(1, out=0.08, yaw=4, hang=24)
        w.jam(6, out=0.04, yaw=0, nose=4, roll=7)
        w.jam(10, out=0.07, yaw=5, nose=16, roll=-7)
        w.rubble(12, x=-0.35, y=0.05, size=0.06)


def fridge(w, k):
    """The kitchen fridge: the freezer's door over the big one."""
    big, small = w.order[1], w.order[0]
    if k == 1:
        w.gone(big)
        w.hang(small, sag=9)
        w.dent("Body", (w.body_hi.x, 0, 0.7), (-1, 0, 0), 0.36, 0.07)
    elif k == 2:
        w.dent(fronts(w), (-0.05, w.lo.y, 0.85), (0, 1, 0), 0.5, 0.14)
        w.dent("Body", (w.body_hi.x, -0.05, 1.2), (-1, 0, 0), 0.36, 0.08)
        w.hang(big, swing=8, sag=2)
    elif k == 3:
        w.gone(small)
        w.lean(big, out=0.1, roll=8)
        w.rubble(8)
    else:
        w.gone(small)
        w.hang(big, sag=6)
        w.dent("Body", (w.body_lo.x, 0, 1.4), (1, 0, 0), 0.42, 0.12)
        w.rack(4)


def med_fridge(w, k):
    """The medicine fridge: one tall glass door."""
    door = w.order[0]
    glass = [o for o in w.objs() if o.name.startswith("TrimGlassDoor")]
    w.emptied("Body", 1.33, 1.6)
    w.emptied("Accent", 1.345, 1.6)
    if k == 1:     # no door, its side stove in, the control panel hanging out
        w.gone(door)
        w.dent("Body", (w.body_hi.x, 0, 0.9), (-1, 0, 0), 0.5, 0.12)
    elif k == 2:   # the glass is out, the frame hangs
        w.remove(glass)
        w.hang(door, sag=8)
    elif k == 3:   # half of the door's frame left on its hinge
        w.remove(glass)
        w.snap(door, at=0.52, raw=False)
        w.hang(door, sag=9)
        w.dent("Body", (w.body_lo.x, 0, 0.7), (1, 0, 0), 0.4, 0.09)
    else:          # no door, its head stove in, out of square
        w.gone(door)
        w.dent([o for o in w.objs() if o.name in ("Body", "Accent", "Eye")], (0.08, w.lo.y, 1.84), (0, 1, 0), 0.36, 0.12)
        w.dent("Body", (w.body_hi.x, 0, 1.0), (-1, 0, 0), 0.44, 0.1)
        w.rack(-4.5)


def fume_hood(w, k):
    """The laboratory's fume cupboard: a sash over the worktop, three doors below."""
    if k == 1:     # the sash dropped crooked, the doors open
        w.remove([o for o in w.moving(3) if o.name.startswith("Eye")])
        w.jam(3, out=0.0, yaw=0, nose=0, roll=9)
        w.gone(1)
        w.hang(0)
        w.hang(2, swing=8, sag=3)
    elif k == 2:   # no sash at all, the front below stove in
        w.gone(3)
        w.dent(fronts(w, 0, 1, 2), (0.05, w.lo.y, 0.5), (0, 1, 0), 0.42, 0.13)
        w.dent(("Body", "Accent", "Trim"), (0.35, w.body_lo.y, 1.95), (0, 1, 0), 0.42, 0.14)
        w.hang(2, swing=9, sag=3)
    else:
        w.gone(3, 0)
        w.dent("Body", (w.body_lo.x, 0, 1.8), (1, 0, 0), 0.42, 0.14)
        w.lean(1, out=0.09, roll=11)
        w.hang(2, sag=7)


def night_table(w, k):
    """The bedside table: one drawer, a lamp on top."""
    if k == 1:     # the drawer gone, the lamp lying down
        w.gone(0)
        w.lamp_down()
    elif k == 2:   # a leg broken off
        w.torn(0, out=0.07, yaw=5, hang=22)
        w.lamp_down()
        w.castor(1, -1, below=0.27, angle=9)
    else:          # the top split, the drawer hanging out
        w.remove([o for o in w.objs() if o.name in ("Eye", "Accent")])
        w.jam(0, out=0.1, yaw=-10, nose=12, roll=-13)
        w.split([o for o in w.objs() if o.name == "TrimTop"], (w.body_lo.x, w.body_lo.y, 0.42), (-1, -1, 0), 0.14, teeth=7)


def tv_stand(w, k):
    """The low TV bench: two sliding fronts, the set on top."""
    if k == 1:
        w.gone(0)
        w.hang(1, sag=13)
        w.tv(tilt=-7)
    elif k == 2:
        w.gone(1)
        w.jam(0, out=0.0, yaw=0, nose=0, roll=3)
        w.boards([(0.38, 4), (0.17, -4)], width=0.09)
        w.tv(gone=True)
        w.rubble(8, size=0.045, spread=0.12)
    else:
        w.gone(1)
        w.lean(0, out=0.1, slide=0.12, roll=19)
        w.tv(gone=True)
        w.rubble(12, x=0.25)


RECIPES = {
    "desk": (desk, 4), "doctor_desk": (desk, 4), "executive_desk": (executive_desk, 3),
    "cabinet": (drawers, 4), "file_pedestal": (drawers, 4), "filing_cabinet": (drawers, 4),
    "dresser": (lambda w, k: drawers(w, k, metal=False), 4),
    "medication_cart": (lambda w, k: drawers(w, k, wheels=True), 4), "dental_cart": (lambda w, k: drawers(w, k, wheels=True), 4),
    "icu_crash_cart": (lambda w, k: drawers(w, k, wheels=True), 4),
    "credenza": (doors, 4), "av_credenza": (doors, 3), "wardrobe": (doors, 4), "shoe_cabinet": (doors, 3), "pantry_cabinet": (doors, 4),
    "kitchen_counter": (doors, 4), "kitchen_sink": (doors, 3), "mirror_sink": (mirror_sink, 3),
    "wall_cabinet": (lambda w, k: doors(w, k, hung=True), 4),
    "parts_cabinet": (parts_cabinet, 4), "lockers": (lambda w, k: doors(w, k, metal=True), 4),
    "medicine_cabinet": (medicine_cabinet, 4), "louvred_cupboard": (doors, 4),
    "dental_counter": (dental_counter, 3), "dental_lab_bench": (dental_lab_bench, 3),
    "fridge": (fridge, 4), "med_fridge": (med_fridge, 4), "fume_hood": (fume_hood, 3), "night_table": (night_table, 3), "tv_stand": (tv_stand, 3),
}


class Desk(Wreck):
    """What only a desk has: a top, a monitor, a pedestal."""

    def __init__(self, name, k):
        super().__init__(name, k)
        body = next(o for o in self.objs() if o.name == "Body")
        self.top = max(v.co.z for v in body.data.vertices)

    def split(self, names, *args, **kw):
        super().split([o for o in self.objs() if o.name in names or o.name == "AccentEdge"], *args, **kw)

    def monitor(self, tilt=0.0, face_down=False, snapped=False):
        self.drop("AccentCable")
        parts = [o for o in self.objs() if o.name.startswith(("Eye", "AccentMonitor"))]
        if snapped:  # (its foot and the stub of the neck are still there)
            self.drop("Eye")
            for o in self.named("AccentMonitor"):
                edit(o, lambda bm: bmesh.ops.delete(bm, geom=[v for p in islands(bm) if min(q.co.z for q in p) > self.top + 0.09 for v in p], context="VERTS"))
                edit(o, lambda bm: [setattr(v.co, "z", min(v.co.z, self.top + 0.1 + v.co.x * 0.12)) for v in bm.verts])
            return
        lo, hi = bounds(parts)
        foot = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
        if face_down:
            m = Matrix.Translation((foot.x + 0.1, 0.12, self.top + 0.012)) @ Matrix.Rotation(math.radians(24), 4, "Z") @ Matrix.Rotation(math.radians(88), 4, "X") @ Matrix.Translation(-foot)
            self.move(parts, m)
            low, _ = bounds(parts)
            self.move(parts, Matrix.Translation((0, 0, self.top + 0.001 - low.z)))
        else:  # (turned on its foot, the head tipped on the neck)
            self.move(parts, Matrix.Translation(foot) @ Matrix.Rotation(math.radians(17), 4, "Z") @ Matrix.Translation(-foot))
            self.tip(parts, tilt, self.top + 0.09)

    def pedestal(self, roll, turn):
        """The drawer pedestal off its screws: it leans towards the knees, whatever part of the model its boards are in."""
        self.settle()
        lo, hi = bounds([o for o in self.objs() if MOVES.search(o.name) and o.name.startswith("Body")])
        s = 1 if lo.x + hi.x > 0 else -1
        foot = Vector((hi.x if s > 0 else lo.x, (lo.y + hi.y) / 2, 0))
        m = (Matrix.Translation(foot + Vector((-0.06 * s, 0, 0))) @ Matrix.Rotation(math.radians(turn * s), 4, "Z")
             @ Matrix.Rotation(math.radians(-roll * s), 4, "Y") @ Matrix.Scale(0.9, 4, (0, 0, 1)) @ Matrix.Translation(-foot))
        low = []
        pieces = {}
        for o in self.objs():
            bm = bmesh.new()
            bm.from_mesh(o.data)
            mine = [v.index for p in islands(bm) if MOVES.search(o.name)
                    or all(lo.x - 0.025 < v.co.x < hi.x + 0.025 and v.co.z < self.top - 0.02 for v in p) for v in p]
            bm.free()
            if mine:
                pieces[o] = mine
                low.append(min((m @ o.data.vertices[i].co).z for i in mine))
        m = Matrix.Translation((0, 0, -min(low))) @ m
        for o, mine in pieces.items():
            for i in mine:
                o.data.vertices[i].co = m @ o.data.vertices[i].co
            edit(o, lambda bm: None)


class Topped(Wreck):
    """A piece with a lamp or a television on it."""

    def down(self, parts, yaw, x=0.0, y=0.0, pitch=88.0, ends=(-0.05, 0.05)):
        """Lying on the top on its face, on what is under `ends[0]` and over `ends[1]` (heights from its middle)."""
        lo, hi = bounds(parts)
        c = (lo + hi) / 2
        top = lo.z
        pts = [v.co - c for o in parts for v in o.data.vertices]

        def rest(p):  # (how far apart the lowest points of its two ends are at this pitch)
            q = [Matrix.Rotation(math.radians(p), 4, "X") @ v for v in pts]
            return abs(min(b.z for a, b in zip(pts, q) if a.z < ends[0]) - min(b.z for a, b in zip(pts, q) if a.z > ends[1]))
        pitch = min(range(int(pitch) - 25, int(pitch) + 26), key=rest)
        self.move(parts, Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(pitch), 4, "X") @ Matrix.Translation(-c))
        a, b = bounds(parts)
        self.move(parts, Matrix.Translation((0, 0, top + 0.001 - a.z)))

    def lamp_down(self):
        """The bedside lamp lying on the top. Its shade was closed below, where nobody looked: lying, it is a hollow cone."""
        def hollow(bm):
            cap = [f for f in bm.faces if f.normal.z < -0.95]
            up = [f for f in bm.faces if f.normal.z > 0.95]
            low, high = ([v.co.copy() for f in q for v in f.verts] for q in (cap, up))
            c = sum(low, Vector()) / len(low)
            wide, narrow = (max((v.xy - c.xy).length for v in q) for q in (low, high))
            deep = (high[0].z - low[0].z) * 0.8
            bmesh.ops.inset_region(bm, faces=cap, thickness=0.004, depth=0.0, use_even_offset=True)
            walls = bmesh.ops.inset_region(bm, faces=cap, thickness=0.0, depth=0.0)["faces"]
            k = (wide + (narrow - wide) * 0.8 - 0.004) / (wide - 0.004)
            for v in {v for f in cap for v in f.verts}:
                v.co = Vector((c.x + (v.co.x - c.x) * k, c.y + (v.co.y - c.y) * k, v.co.z + deep))
            bm.normal_update()
            uv = bm.loops.layers.uv.active
            for f in walls:
                m = f.calc_center_median()
                mid = math.atan2(m.y - c.y, m.x - c.x)
                for q in f.loops:  # (round the wall from the face's own middle: no face runs across the seam)
                    turn = math.remainder(math.atan2(q.vert.co.y - c.y, q.vert.co.x - c.x) - mid, 2 * math.pi)
                    q[uv].uv = ((mid + turn) * wide, q.vert.co.z)
            inner.extend((c.x, c.y, low[0].z, low[0].z + deep))
        inner = []
        for o in self.objs():
            if o.name == "Eye":
                edit(o, hollow)
        x, y, z0, z1 = inner  # (in the open shade: the stem's socket, the bulb, the rod that holds the shade)
        bulb = [(0.0, z0 + 0.012), (0.015, z0 + 0.013), (0.015, z0 + 0.055), (0.018, z0 + 0.065), (0.031, z0 + 0.1), (0.028, z0 + 0.122), (0.012, z0 + 0.138), (0.004, z0 + 0.142), (0.004, z1 + 0.004), (0.0, z1 + 0.005)]
        S.part("WhiteBulb", [S.lathe(bulb, seg=14, loc=(x, y, 0))])
        self.down([o for o in self.objs() if o.name in ("Eye", "Accent", "WhiteBulb")], yaw=84, pitch=88, ends=(-0.05, -0.05))  # (on its foot and the shade's wide rim)

    def tv(self, tilt=0.0, gone=False):
        parts = [o for o in self.objs() if o.name in ("Eye", "Accent")]
        if gone:
            self.remove(parts)
        else:
            self.tip(parts, tilt, bounds(parts)[0].z + 0.1)


class Bank(Wreck):
    """The parts cabinet: forty little drawers in five columns over the doors."""

    def bank(self, k):
        """The solid block behind the little drawers' faces becomes an open bank of cells; then drawers are ripped out of it."""
        x, y0, y1, z0, z1 = 0.45, -0.194, 0.225, 0.795, 1.4
        for o in self.named("Body"):
            edit(o, lambda bm: bmesh.ops.delete(bm, geom=[v for p in islands(bm) if min(v.co.z for v in p) > 0.785 and max(v.co.z for v in p) > 1.3 for v in p], context="VERTS"))
        cells = [S.rbox((0.022, y1 - y0, z1 - z0), (sx * (x - 0.011), (y0 + y1) / 2, (z0 + z1) / 2), r=0.004, seg=1) for sx in (-1, 1)]
        cells += [S.rbox((2 * x - 0.024, y1 - y0 - 0.003, 0.022), (0, (y0 + y1) / 2, z), r=0.0, seg=1) for z in (z0 + 0.0125, z1 - 0.0125)]
        cells += [S.rbox((2 * x - 0.034, 0.01, z1 - z0 - 0.024), (0, y1 - 0.007, (z0 + z1) / 2), r=0.0, seg=1)]
        col, row = [-0.336 + c * 0.168 for c in range(5)], [0.838 + q * 0.07 for q in range(8)]
        cells += [S.rbox((0.004, 0.36, z1 - z0 - 0.03), (c + 0.084, 0.02, (z0 + z1) / 2), r=0.0, seg=1) for c in col[:4]]
        cells += [S.rbox((2 * x - 0.03, 0.36, 0.003), (0, 0.021, z + 0.035), r=0.0, seg=1) for z in row[:7]]
        for sx in (-1, 1):  # (the frame beside the outer columns)
            cells.append(S.rbox((0.022, 0.02, z1 - z0 - 0.03), (sx * (x - 0.028), y0 + 0.012, (z0 + z1) / 2), r=0.0, seg=1))
        S.part("BodyBank", cells)
        s = self.side
        gone, loose = set(), {}
        for c in range(5):
            for q in range(8):
                d = math.hypot((c - 2 - 0.7 * s) * 0.168, (q - 3.4) * 0.07) + self.rng.uniform(-0.05, 0.05)
                if k == 1:    # a third of them ripped out in one heap
                    hit, near = d < 0.19, d < 0.3
                elif k == 2:  # (rammed below: here a swathe of them knocked in and out)
                    hit, near = abs((c - 2) * 0.168 * s + (q - 3) * 0.07) < 0.13 or q < 2 and self.rng.random() < 0.5, True
                elif k == 3:  # one whole side emptied
                    hit, near = (c - 2) * s > 0.5 or self.rng.random() < 0.12, (c - 2) * s > -0.5
                else:         # all but a few
                    hit, near = self.rng.random() < 0.78, True
                if hit:
                    gone.add((c, q))
                elif near and self.rng.random() < 0.55:
                    loose[(c, q)] = (self.rng.uniform(0.012, 0.075), self.rng.uniform(-7, 7), self.rng.uniform(-5, 12), self.rng.uniform(-6, 6))

        def cell(p):
            x, z = sum(v.co.x for v in p) / len(p), sum(v.co.z for v in p) / len(p)
            return min(range(5), key=lambda i: abs(col[i] - x)), min(range(8), key=lambda i: abs(row[i] - z))

        def at(c, q):
            out, yaw, nose, roll = loose[(c, q)]
            o = Vector((col[c], -0.19, row[q]))
            return (Matrix.Translation(o + Vector((0, -out, 0))) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(nose), 4, "X")
                    @ Matrix.Rotation(math.radians(roll), 4, "Y") @ Matrix.Translation(-o))

        def work(bm):
            for p in islands(bm):
                if (i := cell(p)) in gone:
                    bmesh.ops.delete(bm, geom=p, context="VERTS")
                elif i in loose:
                    m = at(*i)
                    for v in p:
                        v.co = m @ v.co
        for name in ("Accent", "Trim"):
            for o in [o for o in self.objs() if o.name == name]:
                edit(o, work)
        trays = []
        for i in loose:  # (one that slid out shows its box)
            if loose[i][0] < 0.03:
                continue
            for size, c in (((0.1435, 0.11, 0.002), (0, 0.0555, -0.0265)), ((0.002, 0.11, 0.042), (-0.072, 0.055, -0.006)), ((0.002, 0.11, 0.042), (0.072, 0.055, -0.006))):
                b = S.rbox(size, (col[i[0]] + c[0], -0.19 + c[1], row[i[1]] + c[2]), r=0.0, seg=1)
                b.transform(at(*i))
                trays.append(b)
        if trays:
            S.part("AccentTrays", trays)


CLASSES = {"parts_cabinet": Bank, "desk": Desk, "doctor_desk": Desk, "executive_desk": Desk, "night_table": Topped, "tv_stand": Topped}


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root = args[0]
    only = args[1].split(",") if len(args) > 1 else sorted(RECIPES)
    for name in only:
        recipe, count = RECIPES[name]
        for k in range(1, count + 1):
            w = CLASSES.get(name, Wreck)(name, k)
            recipe(w, k)
            w.export(root)


if __name__ == "__main__":
    main()
