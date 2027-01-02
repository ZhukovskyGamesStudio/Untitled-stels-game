"""The shared vocabulary of the team's self-built bunker (Docs/BunkerCamp.md): the pieces every bunker model is made of —
scaffold tube with its couplers, angle iron, a plywood bench, a pre-war CRT, a bulb on its cord, a clamp lamp, a jerrycan,
an oil drum, a car seat, a pallet, a crate, tape, cables, rivets — so the rooms read as one hand-made place.

The look: "a precise core in a crude frame". Pre-war modules (off-white composite, graphite polymer, sealed seams, big
radii) sit in frames the team made from scaffold tube, angle iron, plywood and rusty sheet, held with bolts, rivets,
duct tape and zip-tied cables. The AI's colour is amber (screens, status lamps); no blue, yellow or red light.

A model script:

    import bunker_parts as bp
    k = bp.Kit()
    bp.bench(k, -0.45, 0.45, 0.0)
    bp.crt(k, (0, 0.1, 0.9))
    k.export("bunker_rig_keyboard")          # meshfix, FBX into <root>/Sewer/Bunker, BOUNDS line

Origin on the floor in the middle of the piece; its front at Blender -Y (Unity +Z); the import mirrors X. Up against a
wall: the wall is at +Y. Sizes are real (a bench top 0.9 m, a CRT 0.4 m, a jerrycan 0.47 m).

Part names pick the material in the Unity builder (SewerBuilder.SewerPart / CampBuilder; the new ones are added with the
game work, Docs/BunkerCamp.md §6). One part of each name per model (a second gets ".001" and is lost):

  existing   Metal (worn steel, the default)  Rust  Wood  Dark  Concrete  Canvas  Box (cardboard)  Cans  Rope (no shadow)
             Glow (a warm lamp, no shadow)  Stripe (hazard paint)  Leather
  new        Blocks (breeze block)  Plywood  Galv (galvanised tube and sheet)  Composite (pre-war off-white shell)
             Graphite (pre-war dark polymer)  Screen (an amber screen, lit)  Amber (the AI's status lamps, lit)
             Copper  Rubber (cables, tyres, gaskets)  Fabric (upholstery, blankets)  Tape  Enamel  Glass  Paper

Movable parts follow the furniture contract (designed-model skill): BodyDoor{n} / BodyDrawer{n} / BodyFlap{n}.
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

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT = argv[0] if argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models")
OUT = os.path.join(ROOT, "Sewer", "Bunker")
ONLY = set(argv[1].split(",")) if len(argv) > 1 and argv[1] else None
TAU = 2 * math.pi


# --------------------------------------------------------------------------- the kit: parts by material, export

class Kit:
    """A model being built: bmeshes gathered by part name, merged into one object per part at export."""

    def __init__(self):
        self.parts = {}

    def add(self, name, *bms):
        for b in bms:
            if isinstance(b, (list, tuple)):
                self.add(name, *b)
            elif b is not None:
                self.parts.setdefault(name, []).append(b)
        return self

    def objects(self):
        return [s.part(n, bms) for n, bms in self.parts.items() if bms]

    def export(self, name, pinned=None, folder=None, snap=None):
        """Merge, repair (meshfix, the floor as support), write <folder or OUT>/<name>.fbx; prints BOUNDS.
        snap: meshfix's pull-in distance; 0 for an add-on whose support is in another model (it must not be dragged)."""
        if ONLY and name not in ONLY:
            for bms in self.parts.values():
                for b in bms:
                    b.free()
            self.parts = {}
            return None
        objs = self.objects()
        extra = {"pinned": pinned} if pinned else {}
        if snap is not None:
            extra["snap"] = snap
        meshfix.fix_objects(objs, floor=True, name=name, **extra)
        for o in objs:
            if o.name.split(".")[0] == "Screen":
                screen_uvs(o, sum(map(ord, name)))
        os.makedirs(folder or OUT, exist_ok=True)
        path = os.path.join(folder or OUT, name + ".fbx")
        s.export_fbx(path, objs)
        lo = [min((o.matrix_world @ Vector(v))[i] for o in objs for v in o.bound_box) for i in range(3)]
        hi = [max((o.matrix_world @ Vector(v))[i] for o in objs for v in o.bound_box) for i in range(3)]
        tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)
        print("BOUNDS", name, " ".join(f"{h - l:.3f}" for l, h in zip(lo, hi)), "tris", tris)
        s.clear_scene()
        self.parts = {}
        return path


def run(models):
    """The script's main: build every model function (each ends with Kit.export)."""
    s.clear_scene()
    for fn in models:
        fn()
        print("BUNKER", fn.__name__)
    print("DONE")


# --------------------------------------------------------------------------- basic stock

def rod(a, b, r, seg=10):
    """A straight round bar from a to b (open ends capped)."""
    a, b = Vector(a), Vector(b)
    d = b - a
    bm = bmesh.new()
    if d.length < 1e-6:
        return bm
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=d.length)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    bmesh.ops.rotate(bm, cent=Vector(), matrix=q.to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(a + b) / 2, verts=bm.verts)
    return bm


def box(size, loc, r=0.006, seg=1, rot=(0, 0, 0)):
    return s.rbox(size, loc, r=r, seg=seg, rot=rot)


def angle_iron(a, b, w=0.04, t=0.004, flip=0.0):
    """An L-section bar (angle iron) from a to b as one closed mesh (two overlapping legs z-fight at their ends);
    `flip` turns the L about its own axis (radians)."""
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    h = w / 2
    prof = [(-h, -h), (h, -h), (h, -h + t), (-h + t, -h + t), (-h + t, h), (-h, h)]
    bm = bmesh.new()
    steps = max(1, math.ceil(L / 0.3))   # a ring every 0.3 m: a bar crossed mid-length has vertices where it touches
    rings = [[bm.verts.new((x, y, -L / 2 + L * j / steps)) for x, y in prof] for j in range(steps + 1)]
    n = len(prof)
    for lo, hi in zip(rings, rings[1:]):
        for i in range(n):
            bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]))
    for ring, rev in ((rings[0], True), (rings[-1], False)):   # each end cap as two quads (the L is concave)
        for quad in ((0, 1, 2, 3), (0, 3, 4, 5)):
            vs = [ring[q] for q in quad]
            bm.faces.new(list(reversed(vs)) if rev else vs)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if flip:
        bmesh.ops.rotate(bm, cent=Vector(), matrix=Matrix.Rotation(flip, 3, "Z"), verts=bm.verts)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    bmesh.ops.rotate(bm, cent=Vector(), matrix=q.to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(a + b) / 2, verts=bm.verts)
    return bm


def sheet(size, loc, rot=(0, 0, 0), r=0.002):
    """A thin flat sheet (plywood, steel, paper); size is (x, y, z) with one small dimension."""
    return s.rbox(size, loc, r=r, seg=1, rot=rot)


def corrugated(w, h, loc, pitch=0.076, depth=0.018, axis_y=True, t=0.002):
    """A corrugated steel sheet standing in the XZ plane (ribs vertical), its face toward -Y."""
    n = max(2, int(w / pitch * 8))
    bm = bmesh.new()
    top, bot = [], []
    for i in range(n + 1):
        x = -w / 2 + w * i / n
        y = depth / 2 * math.sin(TAU * x / pitch)
        bot.append(bm.verts.new((x, y, -h / 2)))
        top.append(bm.verts.new((x, y, h / 2)))
    for i in range(n):
        bm.faces.new((bot[i], bot[i + 1], top[i + 1], top[i]))
    bm.normal_update()   # solidify reads the face normals: without this the sheet gets no thickness and meshfix drops it
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=t)
    return s.place(bm, loc)


def rivets(points, r=0.006, axis="-Y"):
    """Domed rivet heads at points, sticking out toward `axis`."""
    out = []
    for p in points:
        out.append(s.rcyl(r, r * 0.8, p, axis=axis, seg=6, r=r * 0.3, bevel_seg=1))   # ~24 tris: a flat-domed head
    return out


def bolts_hex(points, r=0.009, h=0.006, axis="-Y"):
    """Hex bolt heads (six-sided) at points."""
    return [s.rcyl(r, h, p, axis=axis, seg=6, r=0.0015, bevel_seg=1) for p in points]


def cable(points, r=0.008):
    """A sagging cable through points (smooth)."""
    return s.tube(points, r, res=1, smooth=True, segments_per=6)


def ties(points, r=0.012):
    """Zip ties: small flat rings round a cable bundle at points (bundle along X)."""
    return [s.rcyl(r, 0.006, p, axis="X", seg=8, r=0.001, bevel_seg=1) for p in points]


def tape(k, loc, w=0.05, l=0.22, rot=(0, 0, 0)):
    """A strip of duct tape lying on a face; rot turns it onto the face (default: on a -Y face, horizontal)."""
    k.add("Tape", sheet((l, 0.0016, w), loc, rot))


# --------------------------------------------------------------------------- scaffold, frames, benches

TUBE = 0.0242   # scaffold tube 48.3 mm


def coupler(loc, axis="X"):
    """A scaffold coupler: a clamp sleeve round the joint with its bolt."""
    x, y, z = loc
    return [s.rcyl(TUBE + 0.012, 0.07, loc, axis=axis, seg=12, r=0.004),
            s.rcyl(0.01, 0.045, (x, y - TUBE - 0.02, z), axis="Y", seg=6, r=0.002)]


def base_plate(x, y):
    return [s.rbox((0.15, 0.15, 0.008), (x, y, 0.004), r=0.003), s.rcyl(0.032, 0.05, (x, y, 0.03), seg=12)]


def scaffold(k, xs, y0, y1, h, beams, name="Galv", couplers=True):
    """A scaffold frame: uprights at each x on the front (y0) and back (y1) lines, ledgers at each beam height along the
    front and back, transoms front-to-back at each upright. Base plates; couplers at the joints."""
    for x in xs:
        for y in (y0, y1):
            k.add(name, rod((x, y, 0.01), (x, y, h), TUBE, 12), base_plate(x, y))
            k.add("Dark", s.rcyl(TUBE + 0.002, 0.015, (x, y, h - 0.005), seg=12, r=0.003))   # the open end, capped
    for z in beams:
        for y in (y0, y1):
            k.add(name, rod((xs[0] - 0.06, y, z), (xs[-1] + 0.06, y, z), TUBE, 12))
        for x in xs:
            k.add(name, rod((x, y0 - 0.06, z + 0.05), (x, y1 + 0.06, z + 0.05), TUBE, 12))
            if couplers:
                for y in (y0, y1):
                    k.add("Metal", coupler((x, y, z), "Z"))


def bench(k, x0, x1, y, depth=0.65, h=0.9, top="Plywood", shelf=True):
    """A workbench: angle-iron legs and rails, a 25 mm plywood top with its edge proud, a low shelf."""
    d = depth
    for x in (x0 + 0.03, x1 - 0.03):
        for yy in (y - d / 2 + 0.03, y + d / 2 - 0.03):
            k.add("Metal", angle_iron((x, yy, 0.0), (x, yy, h - 0.03), 0.04))
            k.add("Dark", s.rbox((0.05, 0.05, 0.012), (x, yy, 0.006), r=0.003))
    for z in (h - 0.05, 0.2):
        for yy in (y - d / 2 + 0.03, y + d / 2 - 0.03):
            k.add("Metal", angle_iron((x0 + 0.01, yy, z), (x1 - 0.01, yy, z), 0.035))
    k.add(top, s.rbox((x1 - x0 + 0.04, d + 0.03, 0.026), ((x0 + x1) / 2, y, h - 0.013), r=0.004, seg=2))
    if shelf:
        k.add("Plywood", s.rbox((x1 - x0 - 0.04, d - 0.06, 0.018), ((x0 + x1) / 2, y, 0.22), r=0.003))


def pegboard(k, x0, x1, y, z0, z1):
    """A pegboard on the wall face (toward -Y) with a grid of dark holes and a few hooks."""
    k.add("Plywood", sheet((x1 - x0, 0.006, z1 - z0), ((x0 + x1) / 2, y, (z0 + z1) / 2)))
    holes = []   # every other hole of the 25 mm grid (the rest is for a baked map): enough to read as pegboard
    nx, nz = int((x1 - x0) / 0.075), int((z1 - z0) / 0.075)
    for i in range(1, nx):
        for j in range(1, nz):
            holes.append(s.rcyl(0.004, 0.003, (x0 + i * 0.075, y - 0.0025, z0 + j * 0.075), axis="Y", seg=4, r=0.0))
    k.add("Dark", holes)


# --------------------------------------------------------------------------- pre-war modules

def crt(k, loc, w=0.4, case="Composite", lit=True):
    """A pre-war CRT monitor: a bezel box with big radii, a deep tapered back with vents, the screen recessed in its bezel."""
    x, y, z = loc
    h = w * 0.82
    k.add(case, s.rbox((w, w * 0.32, h), (x, y, z + h / 2 + 0.03), r=w * 0.06, seg=3))
    k.add(case, s.loft([(0, w * 0.4, h * 0.42, 6), (w * 0.5, w * 0.3, h * 0.3, 5)], seg=16, axis="Y",
                       loc=(x, y + w * 0.14, z + h / 2 + 0.03)))
    k.add("Graphite", s.rbox((w * 0.86, 0.02, h * 0.78), (x, y - w * 0.16, z + h / 2 + 0.03), r=w * 0.05, seg=2))
    k.add("Screen" if lit else "Glass", s.rbox((w * 0.76, 0.02, h * 0.64), (x - w * 0.02, y - w * 0.165, z + h / 2 + 0.04), r=w * 0.06, seg=3))
    k.add("Graphite", s.rbox((w * 0.5, w * 0.36, 0.03), (x, y + 0.02, z + 0.015), r=0.01))   # the foot
    k.add("Dark", s.rbox((w * 0.22, 0.004, 0.09), (x, y + w * 0.62, z + h * 0.43), r=0.001, seg=1))   # the vent panel


def keyboard(k, loc, name="Graphite"):
    """A console keyboard (a part of a console, not an item): a wedge with rows of keys."""
    x, y, z = loc
    k.add(name, s.rbox((0.44, 0.17, 0.03), (x, y, z + 0.016), r=0.008, rot=(0.06, 0, 0), taper=(1, 0.9)))
    for r_ in range(4):   # each row of keys one strip with grooves between the caps (a baked map adds the rest): ~40 tris a row
        k.add("Composite", s.rbox((0.41, 0.024, 0.012), (x, y - 0.05 + r_ * 0.032, z + 0.035 + r_ * 0.002), r=0.003, seg=1))
        for c in range(1, 13):
            k.add("Dark", s.rbox((0.003, 0.026, 0.006), (x - 0.205 + c * 0.0315, y - 0.05 + r_ * 0.032, z + 0.04 + r_ * 0.002), r=0.0, seg=1))


TINS = ("Cans", "Tins", "Jars")     # faded red, cream and green paper round a bare tin


def tin(k, loc, r=0.042, h=0.11, seg=12, which=0, rot=0.0):
    """A tin standing on `loc` (the middle of its foot): a bare steel body with its two rims, a paper label round it (one
    of TINS), a plain band across the label."""
    x, y, z = loc

    def ring(profile):      # (all turned alike: a label's flats lie on the tin's)
        return s.place(s.lathe(profile, seg=seg), (x, y, z), (0, 0, rot))
    b = r * 0.9
    k.add("Galv", ring([(0, 0), (r, 0), (b, 0.006), (b, h - 0.006), (r, h), (r * 0.92, h - 0.003), (0, h - 0.003)]))
    n = TINS[which % len(TINS)]
    for name, grow, z0, z1 in ((n, 0.0025, 0.1, 0.9), ("Paper" if n != "Tins" else "Cans", 0.004, 0.46, 0.66)):
        k.add(name, ring([(b - 0.002, h * z0), (b + grow, h * z0), (b + grow, h * z1), (b - 0.002, h * z1)]))


SCREEN_COLS, SCREEN_ROWS = 4, 2     # Tools/Art/generate_bunker_screens.py: the AI's pictures, a cell each


def screen_uvs(o, seed):
    """A whole picture of the AI's sheet on each screen's glass of a `Screen` part, the right way up for whoever faces it;
    its rim and sides on the picture's dark margin. A narrow strip shows the row of bars (the last cell)."""
    me = o.data
    uv = (me.uv_layers.active or me.uv_layers.new()).data
    link = {v.index: v.index for v in me.vertices}

    def root(i):
        while link[i] != i:
            link[i] = link[link[i]]
            i = link[i]
        return i
    for p in me.polygons:
        for v in p.vertices:
            link[root(v)] = root(p.vertices[0])
    islands = {}
    for p in me.polygons:
        islands.setdefault(root(p.vertices[0]), []).append(p)
    order = sorted(islands.values(), key=lambda ps: tuple(round(c, 3) for c in min((ps[0].center.x, ps[0].center.y, ps[0].center.z), (9e9,))))
    for i, polys in enumerate(order):
        front = max(polys, key=lambda p: p.area).normal.copy()
        up = Vector((0, 0, 1)) if abs(front.z) < 0.9 else Vector((0, 1, 0))
        # (a slab has two big faces: the one towards the room is the one a viewer in front, at -Y, sees)
        if abs(front.y) > 0.5 and front.y > 0:
            front = -front
        right = up.cross(front).normalized()
        high = front.cross(right).normalized()
        pts = [me.vertices[v].co for p in polys for v in p.vertices]
        us, vs = [q.dot(right) for q in pts], [q.dot(high) for q in pts]
        u0, u1, v0, v1 = min(us), max(us), min(vs), max(vs)
        wide = (u1 - u0) / max(1e-6, v1 - v0)
        cell = SCREEN_COLS * SCREEN_ROWS - 1 if wide > 2.6 or wide < 0.4 else (seed + i * 3) % (SCREEN_COLS * SCREEN_ROWS - 1)
        cx, cy = cell % SCREEN_COLS, SCREEN_ROWS - 1 - cell // SCREEN_COLS
        for p in polys:
            face = p.normal.dot(front) > 0.6
            for li in p.loop_indices:
                q = me.vertices[me.loops[li].vertex_index].co
                a, b = (q.dot(right) - u0) / max(1e-6, u1 - u0), (q.dot(high) - v0) / max(1e-6, v1 - v0)
                if not face:
                    a = b = 0.0
                uv[li].uv = ((cx + 0.015 + 0.97 * a) / SCREEN_COLS, (cy + 0.015 + 0.97 * b) / SCREEN_ROWS)


def amber_pip(k, loc, r=0.008, axis="-Y"):
    """An AI status lamp: an amber lens in a graphite bezel."""
    k.add("Graphite", s.rcyl(r * 1.6, 0.01, loc, axis=axis, seg=8, r=0.0015, bevel_seg=1))
    off = Vector({"-Y": (0, -0.006, 0), "Z": (0, 0, 0.006), "Y": (0, 0.006, 0)}.get(axis, (0, 0, 0)))
    k.add("Amber", s.rcyl(r, 0.008, Vector(loc) + off, axis=axis, seg=8, r=r * 0.4, bevel_seg=1))   # ~40 tris


def ai_camera(k, loc, yaw=0.0):
    """The AI's eye on a wall: a wall bracket, a ball joint, a hooded camera body tilted down, an amber lamp."""
    x, y, z = loc
    k.add("Graphite", s.rbox((0.08, 0.02, 0.12), (x, y + 0.01, z), r=0.006))
    k.add("Graphite", rod((x, y, z), (x, y - 0.1, z - 0.02), 0.012))
    k.add("Graphite", s.ball(0.022, (x, y - 0.1, z - 0.02), seg=12))
    k.add("Composite", s.rbox((0.08, 0.17, 0.08), (x, y - 0.17, z - 0.05), r=0.02, seg=2, rot=(0.3, 0, yaw)))
    k.add("Graphite", s.rbox((0.09, 0.06, 0.012), (x, y - 0.24, z - 0.02), r=0.004, rot=(0.3, 0, yaw)))      # the hood
    k.add("Glass", s.rcyl(0.022, 0.012, (x, y - 0.255, z - 0.075), axis="Y", seg=14, r=0.002, rot=(0.3, 0, 0)))
    amber_pip(k, (x + 0.027, y - 0.25, z - 0.045), 0.006)


# --------------------------------------------------------------------------- lights the team hung

def bulb(k, x, y, z, top, lit=True):
    """A bare bulb on its cord from a ceiling hook at height `top`: a bakelite holder and the bulb."""
    k.add("Rubber", rod((x, y, top), (x, y, z + 0.08), 0.0035, 6))
    k.add("Dark", s.rcyl(0.002 * 6, 0.008, (x, y, top - 0.004), seg=8, r=0.001))   # the ceiling hook plate
    k.add("Graphite", s.lathe([(0.012, 0.11), (0.02, 0.1), (0.021, 0.05), (0.017, 0.035)], seg=12, loc=(x, y, z)))
    k.add("Glow" if lit else "Glass", s.lathe([(0.0, -0.035), (0.03, -0.02), (0.033, 0.0), (0.016, 0.03), (0.014, 0.04)], seg=14, loc=(x, y, z)))


def clamp_lamp(k, base, head, lit=True):
    """A clamp work lamp: a G-clamp, a sprung two-part arm, a pressed-steel shade with a bulb."""
    b, h = Vector(base), Vector(head)
    k.add("Metal", s.rbox((0.03, 0.05, 0.06), b, r=0.004))
    k.add("Rubber", s.rcyl(0.012, 0.02, b + Vector((0, 0, -0.04)), seg=8, r=0.002))
    elbow = (b + h) / 2 + Vector((0, 0.08, 0.15))
    k.add("Metal", rod(b, elbow, 0.006, 8), rod(elbow, h, 0.006, 8), s.ball(0.012, elbow, seg=8))
    k.add("Metal", s.place(s.lathe([(0.012, 0.13), (0.03, 0.12), (0.075, 0.02), (0.08, 0.0)], seg=18), h + Vector((0, 0, -0.12))))
    k.add("Glow" if lit else "Glass", s.ball(0.03, h + Vector((0, 0, -0.1)), seg=12))


def headlamp(k, loc, facing="-Y", lit=True):
    """A car headlamp used as a work light: a chrome bowl, a ribbed lens, a bracket."""
    x, y, z = loc
    k.add("Metal", s.lathe([(0.0, -0.07), (0.05, -0.06), (0.085, -0.02), (0.095, 0.0)], seg=22, axis=facing, loc=(x, y, z)))
    k.add("Glow" if lit else "Glass", s.rcyl(0.088, 0.012, (x, y - 0.002, z), axis="Y", seg=22, r=0.004))
    k.add("Metal", s.rbox((0.03, 0.06, 0.12), (x, y + 0.08, z - 0.08), r=0.004))


# --------------------------------------------------------------------------- scavenged stuff

def jerrycan(k, loc, yaw=0.0, name="Metal"):
    """A 20 l jerrycan (470×345×165 mm): pressed X on the sides, the three-handle top, the spout cap."""
    x, y, z = loc
    k.add(name, s.rbox((0.165, 0.345, 0.47), (x, y, z + 0.235), r=0.022, seg=2, rot=(0, 0, yaw)))
    c, sn = math.cos(yaw), math.sin(yaw)
    for side in (-1, 1):
        for a, off in ((0.62, 0.083), (-0.62, 0.0845)):   # the X's two bars a millimetre apart: coplanar faces z-fight
            k.add(name, s.rbox((0.012, 0.36, 0.03), (x + side * off * c, y + side * off * sn, z + 0.235), r=0.006, rot=(a, 0, yaw)))
    for i in (-1, 0, 1):   # each handle bar on a post down into the body (a bar alone floats 19 mm above it)
        k.add(name, rod((x - i * 0.085 * sn - 0.05 * c, y + i * 0.085 * c - 0.05 * sn, z + 0.49), (x - i * 0.085 * sn + 0.05 * c, y + i * 0.085 * c + 0.05 * sn, z + 0.49), 0.011, 8))
        k.add(name, s.rbox((0.012, 0.02, 0.03), (x - i * 0.085 * sn, y + i * 0.085 * c, z + 0.475), r=0.0, seg=1, rot=(0, 0, yaw)))
    k.add("Dark", s.rcyl(0.024, 0.04, (x - 0.13 * sn, y + 0.13 * c, z + 0.48), seg=12, r=0.003))


def drum(k, loc, r=0.29, h=0.88, name="Rust", lid=True):
    """A 200 l oil drum: two rolling hoops, the chime rings at top and bottom, the bung on the lid."""
    x, y, z = loc
    k.add(name, s.rcyl(r, h - 0.02, (x, y, z + h / 2), seg=28, r=0.008))
    for zz in (0.012, h - 0.012):
        k.add(name, s.rcyl(r + 0.008, 0.022, (x, y, z + zz), seg=28, r=0.006))
    for f in (0.33, 0.66):
        k.add(name, s.rcyl(r + 0.012, 0.03, (x, y, z + f * h), seg=28, r=0.01))
    if lid:
        k.add("Dark", s.rcyl(0.03, 0.02, (x + r * 0.55, y, z + h + 0.002), seg=10, r=0.003))


def upholstered(rows, seg=28, n=3.2, front=None):
    """A stuffed seat part as its cover makes it: rings (z, half-width, half-depth, y) up its length, rounded at both ends; front(u, v) — how far its face (−Y)
    stands out there, metres (u: −1 … 1 across it, v: 0 … 1 up it)."""
    bm = bmesh.new()
    rings = []
    low, high = rows[0][0], rows[-1][0]
    for z, w, d, y in rows:
        ring = []
        for q in range(seg):
            a = math.tau * q / seg
            c, sn = math.cos(a), math.sin(a)
            px = math.copysign(abs(c) ** (2 / n), c)
            py = math.copysign(abs(sn) ** (2 / n), sn)
            out = front(px, (z - low) / (high - low)) * min(1.0, max(0.0, -py) ** 0.5) if front and py < 0 else 0.0
            ring.append(bm.verts.new((w * px, y + d * py - out, z)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for q in range(seg):
            bm.faces.new((a[q], a[(q + 1) % seg], b[(q + 1) % seg], b[q]))
    for ring, up in ((rings[0], False), (rings[-1], True)):
        mid = bm.verts.new(sum((v.co for v in ring), Vector()) / seg)
        for q in range(seg):
            f = (ring[q], ring[(q + 1) % seg], mid)
            bm.faces.new(f if up else f[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def _stuffed(length, width, depth, ends=0.035, rings=10):
    """Rings for upholstered(): a part as long as `length`, its ends turned over `ends` round; width(v), depth(v): half of each."""
    rows = []
    for a in (0.0, 0.35, 0.75, 1.15):                                        # (the lower end's round, then the length, then the upper end's)
        k = math.sin(a + 0.42)
        rows.append((ends * (1 - math.cos(a)) * 1.4, k))
    body = [(ends * 0.85 + (length - 1.7 * ends) * i / (rings - 1), 1.0) for i in range(rings)]
    upper = [(length - z, k) for z, k in reversed(rows)]
    out = []
    for z, k in rows + body + upper:
        v = z / length
        e = ends * (1 - k)
        out.append((z, width(v) - e, max(0.012, depth(v) - e * 0.9), 0.0))
    out.sort(key=lambda r: r[0])
    return out


def pillow(w, d, h, seam=0.006, cuts=12):
    """A stuffed cushion lying on something flat, h high over its seam and a quarter of it under: two covers sewn together along a piped edge, pinched towards its corners and by four buttons."""
    bm = bmesh.new()
    sheets = []
    for up in (1, -1):
        rows = []
        for j in range(cuts + 1):
            row = []
            for i in range(cuts + 1):
                u, v = math.sin(math.pi * (i / cuts - 0.5)), math.sin(math.pi * (j / cuts - 0.5))            # (closer together towards the seam: round there)
                edge = max(0.0, 1 - u * u) ** 0.5 * max(0.0, 1 - v * v) ** 0.5
                dent = sum(math.exp(-((u - a) ** 2 + (v - b) ** 2) / 0.018) for a in (-0.42, 0.42) for b in (-0.42, 0.42))
                z = h * edge ** 0.75 * ((1 - 0.55 * dent) if up > 0 else -0.25)
                pull = 0.018 * (1 - abs(u * v) ** 2) * abs(u) ** 6           # (the edges draw in between the corners)
                pull_v = 0.018 * (1 - abs(u * v) ** 2) * abs(v) ** 6
                row.append(bm.verts.new((w / 2 * u - math.copysign(pull, u), d / 2 * v - math.copysign(pull_v, v), z)))
            rows.append(row)
        sheets.append(rows)
    for rows, flip in zip(sheets, (False, True)):
        for j in range(cuts):
            for i in range(cuts):
                f = (rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i])
                bm.faces.new(f[::-1] if flip else f)
    rim = [v.co.copy() for v in sheets[0][0]] + [r[-1].co.copy() for r in sheets[0][1:]] + [v.co.copy() for v in sheets[0][-1][-2::-1]] + [r[0].co.copy() for r in sheets[0][-2:0:-1]]
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    return [bm, ring_tube(rim, seam)]


def ring_tube(points, r, seg=5):
    """A closed cord along a ring of points that lies about flat."""
    bm = bmesh.new()
    n = len(points)
    rings = []
    for i, p in enumerate(points):
        way = (points[(i + 1) % n] - points[i - 1]).normalized()
        out = way.cross(Vector((0, 0, 1))).normalized()
        rings.append([bm.verts.new(p + out * (r * math.cos(math.tau * q / seg)) + Vector((0, 0, r * math.sin(math.tau * q / seg)))) for q in range(seg)])
    for a, b in zip(rings, rings[1:] + rings[:1]):
        for q in range(seg):
            bm.faces.new((a[q], a[(q + 1) % seg], b[(q + 1) % seg], b[q]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def car_seat(k, loc, yaw=0.0, name="Fabric", sides="Leather"):
    """A front seat out of a scrapped car on a welded tube base: cushion and backrest with raised bolsters of worn vinyl, the cloth panel let in between them
    sewn in pleats, a tunnel between cushion and back, the headrest on its two chromed posts."""
    x, y, z = loc
    c, sn = math.cos(yaw), math.sin(yaw)

    def P(lx, ly, lz):
        return (x + lx * c - ly * sn, y + lx * sn + ly * c, z + lz)

    def bump(a, b, t):                                                       # (0 … 1, soft at both ends)
        t = min(1.0, max(0.0, (t - a) / (b - a)))
        return t * t * (3 - 2 * t)

    def bolsters(high, low):                                                 # (the sides stand out of the face; over the top they run out)
        return lambda u, v: high * bump(0.56, 0.80, abs(u)) * (low + (1 - low) * bump(0.0, 0.3, v) * (1 - bump(0.72, 0.98, v)))

    def pleats(count, deep, end):                                            # (the panel between: stuffed tubes across it, the stitching between them; end: its rounded ends' share, so that a ring lies in every seam)
        return lambda u, v: deep * abs(math.sin(math.pi * count * min(1.0, max(0.0, (v - end) / (1 - 2 * end))))) ** 0.6 * (1 - bump(0.80, 1.0, abs(u)))

    lean = -0.30
    # the cushion lies on its back: its length is the seat's depth (front edge up), its face the seat
    cushion = upholstered(_stuffed(0.50, lambda v: 0.252 - 0.012 * v, lambda v: 0.062 + 0.012 * bump(0.55, 1.0, v), ends=0.040), front=bolsters(0.034, 0.5))
    panel = upholstered(_stuffed(0.43, lambda v: 0.142, lambda v: 0.020, ends=0.012, rings=25), seg=16, n=5, front=pleats(6, 0.007, 0.0102 / 0.43))
    for part, bm, up, far in ((sides, cushion, 0.415, 0.245), (name, panel, 0.463, 0.215)):
        for v in bm.verts:                                                   # (laid down: its length from the back to the front, its face up)
            v.co = Vector((-v.co.x, -v.co.z, -v.co.y))
        k.add(part, s.place(bm, P(0, far, up), (-0.045, 0, yaw)))
    back = upholstered(_stuffed(0.62, lambda v: 0.245 - 0.045 * bump(0.45, 1.0, v) - 0.010 * (1 - bump(0.0, 0.2, v)), lambda v: 0.058 - 0.014 * v, ends=0.040, rings=12),
                       front=bolsters(0.040, 0.45))
    inset = upholstered(_stuffed(0.50, lambda v: 0.140 - 0.018 * bump(0.45, 1.0, v), lambda v: 0.018, ends=0.012, rings=29), seg=16, n=5, front=pleats(7, 0.007, 0.0102 / 0.50))
    k.add(sides, s.place(back, P(0, 0.235, 0.455), (lean, 0, yaw)))
    step = Matrix.Rotation(yaw, 3, "Z") @ (Matrix.Rotation(lean, 3, "X") @ Vector((0, -0.046, 0.055)))
    k.add(name, s.place(inset, tuple(Vector(P(0, 0.235, 0.455)) + step), (lean, 0, yaw)))
    head = upholstered(_stuffed(0.165, lambda v: 0.128 - 0.018 * bump(0.5, 1.0, v), lambda v: 0.044 - 0.010 * v, ends=0.040, rings=5), seg=24,
                       front=lambda u, v: 0.008 * (1 - u * u) * math.sin(math.pi * v))
    k.add(sides, s.place(head, P(0, 0.465, 1.075), (lean * 0.8, 0, yaw)))
    for lx in (-0.062, 0.062):
        k.add("Metal", rod(P(lx, 0.425, 1.03), P(lx, 0.475, 1.11), 0.0065, 8))
        k.add("Graphite", s.place(s.rcyl(0.013, 0.014, (0, 0, 0), seg=10, r=0.003), P(lx, 0.432, 1.055), (lean, 0, yaw)))
    k.add("Metal", s.rbox((0.42, 0.42, 0.03), P(0, 0.02, 0.345), r=0.008, rot=(0, 0, yaw)))
    for lx in (-0.19, 0.19):
        for ly in (-0.17, 0.2):
            k.add("Metal", rod(P(lx, ly, 0.0), P(lx * 0.9, ly * 0.9, 0.345), 0.012, 8))
        k.add("Metal", rod(P(lx, -0.17, 0.02), P(lx, 0.2, 0.02), 0.011, 8))


def pallet(k, loc, w=1.2, d=0.8, yaw=0.0):
    """A EUR pallet: five top boards, three stringer boards on nine blocks."""
    x, y, z = loc
    c, sn = math.cos(yaw), math.sin(yaw)

    def P(lx, ly, lz):
        return (x + lx * c - ly * sn, y + lx * sn + ly * c, z + lz)
    for i in range(5):
        ly = -d / 2 + 0.05 + i * (d - 0.1) / 4
        k.add("Wood", s.rbox((w, 0.1 if i % 4 else 0.145, 0.022), P(0, ly, 0.133), r=0.003, seg=1, rot=(0, 0, yaw)))
    for i in range(3):
        lx = -w / 2 + 0.05 + i * (w - 0.1) / 2
        for j in range(3):
            k.add("Wood", s.rbox((0.1, 0.145 if j != 1 else 0.1, 0.08), P(lx, -d / 2 + 0.07 + j * (d - 0.14) / 2, 0.061), r=0.004, seg=1, rot=(0, 0, yaw)))
        # the stringer board along each row of blocks, under all five top boards (the EUR stack: 22 top, 22 stringer, 78 block, 22 bottom)
        k.add("Wood", s.rbox((0.1, d, 0.0235), P(lx, 0, 0.11175), r=0.003, seg=1, rot=(0, 0, yaw)))
        k.add("Wood", s.rbox((0.1, d, 0.022), P(lx, 0, 0.011), r=0.003, seg=1, rot=(0, 0, yaw)))


def crate(k, loc, size=(0.6, 0.4, 0.34), yaw=0.0, name="Wood"):
    """A wooden crate: boards with gaps, end battens, rope handles."""
    x, y, z = loc
    w, d, h = size
    k.add(name, s.rbox((w - 0.02, d - 0.02, h - 0.01), (x, y, z + h / 2), r=0.004, rot=(0, 0, yaw)))
    c, sn = math.cos(yaw), math.sin(yaw)
    for f in (-1, 1):
        k.add(name, s.rbox((0.03, d + 0.004, h), (x + f * (w / 2 - 0.025) * c, y + f * (w / 2 - 0.025) * sn, z + h / 2), r=0.004, rot=(0, 0, yaw)))
    for j in (1, 2):
        k.add("Dark", s.rbox((w - 0.08, d + 0.002, 0.006), (x, y, z + j * h / 3), r=0.0, rot=(0, 0, yaw)))


def tarp(k, size, loc, seed=0, name="Canvas"):
    """A tarp thrown over a heap: a lumpy draped shape (subdivided, pushed by noise)."""
    import random
    rnd = random.Random(seed)
    w, d, h = size
    bm = s.rbox((w, d, h), (0, 0, h / 2), r=min(w, d, h) * 0.3, seg=3)
    for v in bm.verts:
        if v.co.z > 0.03:
            v.co.z *= 0.85 + 0.3 * rnd.random()
            v.co.x *= 1.0 + 0.05 * rnd.random()
    k.add(name, s.place(s.smooth(bm, 1), loc))
