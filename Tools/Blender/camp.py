"""The camp of survivors in the run's first sewer (Docs/Metaprogression.md, M5 drafts, M8 models): tents, a tarp canopy, a
fire barrel, a garland on two poles, a long table with benches, a raised bed under a grow lamp, a marked empty plot, the
storehouse's rack of food and its sacks on a pallet, a floor of planks, the progress board under its tin roof, the
reactor's frame and one of its parts.

Made from the concepts in Logs/comfy/camp (ComfyUI, 2026-12-03; sheet.jpg): the big wall tent (tent_696348) — olive
canvas sagging between its frames, a rolled door flap, sandbags at the corners, guy ropes; the small A-frame tent
(tent_small_4075799) — patched canvas, flaps tied back, a sleeping bag in the door; the storehouse (storehouse_9615278) —
wire racks of tins and boxes, sacks on pallets; the reactor (reactor_14119853) — a scaffold on a concrete pad, glowing
canisters in cages, a control box with hazard stripes, cables on the floor; the board (board_11267104) — plywood on posts
under a corrugated roof; the props (props_12644820) — an oil drum fire, a plank table with benches, a raised bed of
seedlings under a lamp.

Run:  blender.exe -b --factory-startup --python Tools/Blender/camp.py -- Assets/_Game/Art/Models

Writes Art/Models/Sewer/camp_*.fbx. Origin on the ground in the middle of the piece; its front (the tent's door, the
table's long side, the board's face) at Blender -Y = Unity +Z; the import mirrors X. Part names pick the material in the
Unity builder (AssetBuilder.Camp / SewerPart): Canvas (the building's tarp colour), Patch, Wood, Metal, Rust, Cage, Dark,
Glow, Stripe, Soil, Leaf, Concrete, Sack, Bag, Cans, Box, Rope (no shadows).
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
OUT = os.path.join(ROOT, "Sewer")
ONLY = set(argv[1].split(",")) if len(argv) > 1 else None


# --------------------------------------------------------------------------- helpers

def new():
    return bmesh.new()


def box(bm, x0, x1, y0, y1, z0, z1):
    vs = [bm.verts.new((x, y, z)) for z in (z0, z1) for y in (y0, y1) for x in (x0, x1)]
    for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
        bm.faces.new([vs[i] for i in f])
    return bm


def rod(a, b, r, seg=8):
    """A round rod (pole, rope, pipe) from point a to point b."""
    a, b = Vector(a), Vector(b)
    d = b - a
    bm = new()
    if d.length < 1e-6:
        return bm
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=d.length)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=q.to_matrix())
    bmesh.ops.translate(bm, verts=bm.verts, vec=(a + b) / 2)
    return bm


def rope(points, r=0.007):
    """A line through points, a rod per run (the runs overlap at the joints)."""
    return [rod(points[i], points[i + 1], r, seg=6) for i in range(len(points) - 1)]


def slab(pts, thick, bm=None):
    """A thin plate through the points (a convex polygon), thick along its normal."""
    bm = bm or new()
    pts = [Vector(p) for p in pts]
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0]).normalized() * (thick / 2)
    top = [bm.verts.new(p + n) for p in pts]
    bot = [bm.verts.new(p - n) for p in pts]
    bm.faces.new(top)
    bm.faces.new(list(reversed(bot)))
    k = len(pts)
    for i in range(k):
        j = (i + 1) % k
        bm.faces.new((bot[i], bot[j], top[j], top[i]))
    return bm


def sheet(fn, nu, nv, thick):
    """A cloth or sheet: fn(u, v) -> point for u, v in 0..1, given a thickness along its normal (a closed shell)."""
    bm = new()
    P = [[Vector(fn(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]
    top, bot = [], []
    for i in range(nu + 1):
        rt, rb = [], []
        for j in range(nv + 1):
            du = P[min(i + 1, nu)][j] - P[max(i - 1, 0)][j]
            dv = P[i][min(j + 1, nv)] - P[i][max(j - 1, 0)]
            n = du.cross(dv)
            n = n.normalized() * (thick / 2) if n.length > 1e-9 else Vector((0, 0, thick / 2))
            rt.append(bm.verts.new(P[i][j] + n))
            rb.append(bm.verts.new(P[i][j] - n))
        top.append(rt)
        bot.append(rb)
    for i in range(nu):
        for j in range(nv):
            bm.faces.new((top[i][j], top[i + 1][j], top[i + 1][j + 1], top[i][j + 1]))
            bm.faces.new((bot[i][j], bot[i][j + 1], bot[i + 1][j + 1], bot[i + 1][j]))
    rim = [(i, 0) for i in range(nu)] + [(nu, j) for j in range(nv)] + [(i, nv) for i in range(nu, 0, -1)] + [(0, j) for j in range(nv, 0, -1)]
    for k in range(len(rim)):
        (i0, j0), (i1, j1) = rim[k], rim[(k + 1) % len(rim)]
        bm.faces.new((bot[i0][j0], bot[i1][j1], top[i1][j1], top[i0][j0]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def turned(bm, yaw=0.0, pitch=0.0, roll=0.0, at=(0, 0, 0)):
    """Rotate (degrees: roll about X, pitch about Y, yaw about Z) about the origin, then move."""
    m = (Matrix.Rotation(math.radians(yaw), 3, "Z") @ Matrix.Rotation(math.radians(pitch), 3, "Y")
         @ Matrix.Rotation(math.radians(roll), 3, "X"))
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=m)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector(at))
    return bm


def sack(size, at, yaw=0.0, pitch=0.0):
    """A filled sack or sandbag lying down: a soft pillow, fuller in the middle, its ends pinched."""
    x, y, z = size
    bm = s.loft([(-x / 2, x * 0.055, y * 0.36, 2.6), (-x * 0.44, x * 0.085, y * 0.46, 3.0), (-x * 0.3, x * 0.1, y * 0.5, 3.4),
                 (0.0, x * 0.1, y * 0.5, 3.6), (x * 0.3, x * 0.1, y * 0.5, 3.4), (x * 0.44, x * 0.085, y * 0.46, 3.0),
                 (x / 2, x * 0.055, y * 0.36, 2.6)], seg=14, axis="X")
    # the loft's section is a (narrow) ring round X: squash it to the sack's height
    for v in bm.verts:
        v.co.z = v.co.z / (x * 0.1) * (z / 2) if abs(v.co.z) > 0 else 0.0
    return turned(bm, yaw, pitch, 0.0, (at[0], at[1], at[2] + z / 2))


def export(name, objs=None, folder=None):
    if ONLY and name not in ONLY:
        s.clear_scene()
        return
    objs = objs or [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=name)
    s.export_fbx(os.path.join(folder or OUT, name + ".fbx"), objs)
    lo = [min(v[i] for o in objs for v in o.bound_box) for i in range(3)]
    hi = [max(v[i] for o in objs for v in o.bound_box) for i in range(3)]
    print("BOUNDS", name, " ".join(f"{h - l:.3f}" for l, h in zip(lo, hi)))
    s.clear_scene()


def P(name, *parts):
    """One part of the model (a material role) from bmeshes and lists of them."""
    flat = []
    for p in parts:
        flat.extend(p if isinstance(p, (list, tuple)) else [p])
    return s.part(name, flat)


# --------------------------------------------------------------------------- tents

def tent_small():
    """A two-person A-frame tent: patched canvas sagging between the ridge and the pegged hem, the door's two flaps tied
    back on either side of its front pole, a sleeping bag half out of the door, guy ropes from the ridge."""
    hw, hd, ridge = 0.9, 1.05, 1.22

    def roof(side):
        def fn(u, v):
            y = -hd - 0.04 + (2 * hd + 0.08) * u
            r = Vector((0, y, ridge))
            g = Vector((side * (hw + 0.04), y, 0.02))
            out = Vector((side * ridge, 0, hw)).normalized()
            return r + (g - r) * v - out * (0.055 * math.sin(math.pi * u) * math.sin(math.pi * v))
        return fn

    canvas = [sheet(roof(sd), 12, 6, 0.018) for sd in (-1, 1)]
    canvas.append(slab([(-hw, hd - 0.01, 0.02), (hw, hd - 0.01, 0.02), (0, hd - 0.01, ridge - 0.02)], 0.016))
    # the door's flaps, folded back round the line from the ridge to the corner
    apex = Vector((0, -hd, ridge - 0.02))
    for sd in (-1, 1):
        corner = Vector((sd * hw, -hd, 0.03))
        axis = (corner - apex).normalized()
        best = None
        for ang in (125, -125):
            c = apex + Matrix.Rotation(math.radians(ang), 3, axis) @ (Vector((sd * 0.05, -hd, 0.06)) - apex)
            if best is None or c.y < best.y:
                best = c
        canvas.append(slab([apex, corner, best], 0.014))
    P("Canvas", canvas)

    def patch(side, u0, u1, v0, v1):
        f = roof(side)
        out = Vector((side * ridge, 0, hw)).normalized()
        return sheet(lambda u, v: Vector(f(u0 + (u1 - u0) * u, v0 + (v1 - v0) * v)) + out * 0.012, 2, 2, 0.008)
    P("Patch", patch(1, 0.58, 0.78, 0.3, 0.55), patch(-1, 0.18, 0.32, 0.45, 0.7))

    P("Dark", slab([(-hw * 0.82, -hd + 0.1, 0.03), (hw * 0.82, -hd + 0.1, 0.03), (0, -hd + 0.1, ridge * 0.92)], 0.01),
      box(new(), -hw + 0.05, hw - 0.05, -hd + 0.05, hd - 0.05, 0.0, 0.02))
    P("Wood", rod((0, -hd - 0.02, 0), (0, -hd - 0.02, ridge + 0.1), 0.02), rod((0, hd + 0.02, 0), (0, hd + 0.02, ridge + 0.1), 0.02))
    P("Bag", turned(s.rbox((0.6, 1.05, 0.15), r=0.07, seg=3), 7, 0, 0, (0.4, -hd - 0.02, 0.075)),
      turned(s.rcyl(0.11, 0.6, axis="X", r=0.03), 7, 0, 0, (0.43, -hd + 0.42, 0.1)))
    ropes = []
    for sy in (-1, 1):
        ropes += rope([(0, sy * (hd + 0.02), ridge + 0.06), (0, sy * (hd + 0.85), 0.0)])
        ropes.append(s.rbox((0.03, 0.03, 0.12), (0, sy * (hd + 0.85), 0.03), r=0.006, seg=1))
    for sx in (-1, 1):
        for sy in (-1, 1):
            ropes.append(s.rbox((0.03, 0.03, 0.1), (sx * (hw + 0.05), sy * hd, 0.03), r=0.006, seg=1))
    P("Rope", ropes)
    export("camp_tent_small")


def tent_big():
    """A wall tent on three frames: the walls and the roof sag between them, a sod cloth flares at the hem, the door's
    flap is rolled up over the dark doorway and tied, sandbags weigh the corners, guy ropes run from the eaves."""
    hw, hd, wall, ridge, over = 1.75, 2.0, 1.5, 2.55, 0.15
    eave = wall - over * (ridge - wall) / hw
    dw, dh = 0.55, 1.95

    def bays(y):
        f = (y + hd) / (2 * hd)
        return abs(math.sin(2 * math.pi * f)) if 0.0 <= f <= 1.0 else 0.0

    def side_wall(sd):
        def fn(u, v):
            y = -hd + 2 * hd * u
            z = wall * v
            x = sd * (hw - 0.035 * bays(y) * math.sin(math.pi * min(1.0, v * 1.15)) + (0.05 * (1 - v / 0.12) if v < 0.12 else 0.0))
            return (x, y, z)
        return fn

    def roof(sd):
        def fn(u, v):
            y = -hd - over + (2 * hd + 2 * over) * u
            r = Vector((0, y, ridge))
            e = Vector((sd * (hw + over), y, eave))
            n = (e - r).cross(Vector((0, 1, 0)))
            n = n if n.z > 0 else -n
            return r + (e - r) * v - n.normalized() * (0.07 * bays(y) * math.sin(math.pi * v))
        return fn

    canvas = [sheet(side_wall(sd), 16, 5, 0.02) for sd in (-1, 1)]
    canvas += [sheet(roof(sd), 18, 6, 0.022) for sd in (-1, 1)]
    canvas.append(slab([(-hw, hd, 0), (hw, hd, 0), (hw, hd, wall), (0, hd, ridge - 0.02), (-hw, hd, wall)], 0.02))
    zt = ridge - (ridge - wall) * dw / hw
    for sd in (-1, 1):
        canvas.append(slab([(sd * hw, -hd, 0), (sd * dw, -hd, 0), (sd * dw, -hd, wall), (sd * hw, -hd, wall)][::sd], 0.02))
        canvas.append(slab([(sd * hw, -hd, wall - 0.01), (sd * dw, -hd, wall - 0.01), (sd * dw, -hd, zt)][::sd], 0.02))
    canvas.append(slab([(-dw, -hd, dh), (dw, -hd, dh), (dw, -hd, zt), (0, -hd, ridge - 0.02), (-dw, -hd, zt)], 0.02))
    canvas.append(s.rcyl(0.085, 2 * dw + 0.2, (0, -hd - 0.08, dh + 0.05), axis="X", seg=12, r=0.02))  # the rolled flap
    P("Canvas", canvas)

    P("Dark", box(new(), -dw, dw, -hd + 0.06, -hd + 0.1, 0.0, dh + 0.02),
      box(new(), -hw + 0.05, hw - 0.05, -hd + 0.05, hd - 0.05, 0.0, 0.02))
    wood = [rod((0, -hd - 0.25, ridge + 0.03), (0, hd + 0.25, ridge + 0.03), 0.04)]
    for sd in (-1, 1):
        for y in (-hd, 0.0, hd):
            wood.append(rod((sd * (hw + 0.03), y, 0), (sd * (hw + 0.03), y, wall + 0.06), 0.03))
    wood.append(rod((0, hd + 0.03, 0), (0, hd + 0.03, ridge + 0.06), 0.035))   # the back frame's upright, seen in the gable
    P("Wood", wood)

    bags = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (hw + 0.2), sy * (hd + 0.05)
            bags.append(sack((0.5, 0.3, 0.15), (cx, cy, 0.0), yaw=90 if sx < 0 else 90, pitch=0))
            bags.append(sack((0.48, 0.28, 0.14), (cx + 0.02, cy, 0.12), yaw=80))
    P("Sack", bags)

    ropes = []
    for sd in (-1, 1):
        for y in (-hd * 0.5, hd * 0.5):
            ropes += rope([(sd * (hw + over - 0.02), y, eave + 0.01), (sd * (hw + 0.6), y, 0.0)])
            ropes.append(s.rbox((0.03, 0.03, 0.12), (sd * (hw + 0.6), y, 0.03), r=0.006, seg=1))
    for sy in (-1, 1):
        ropes += rope([(0, sy * (hd + 0.22), ridge + 0.03), (0, sy * (hd + 0.48), 0.0)])
        ropes.append(s.rbox((0.03, 0.03, 0.12), (0, sy * (hd + 0.48), 0.03), r=0.006, seg=1))
    for x in (-dw * 0.55, dw * 0.55):   # the flap's ties
        ropes += rope([(x, -hd - 0.02, dh + 0.12), (x, -hd - 0.17, dh + 0.06), (x, -hd - 0.1, dh - 0.12)], r=0.009)
    P("Rope", ropes)
    export("camp_tent_big")


def canopy():
    """A tarp on four poles, sagging between them and lower at the back (rain runs off), its corners tied to the
    poles and the poles guyed to pegs."""
    hw, hd = 1.6, 1.5
    front, back = 2.3, 2.0

    def fn(u, v):
        x = -hw - 0.12 + (2 * hw + 0.24) * u
        y = -hd - 0.12 + (2 * hd + 0.24) * v
        z = front + (back - front) * v - 0.12 * math.sin(math.pi * u) - 0.07 * math.sin(math.pi * v) \
            - 0.06 * math.sin(math.pi * u) * math.sin(math.pi * v)
        return (x, y, z)

    P("Canvas", sheet(fn, 14, 12, 0.02))

    def top(sx, sy):
        u = (sx * hw + hw + 0.12) / (2 * hw + 0.24)
        v = (sy * hd + hd + 0.12) / (2 * hd + 0.24)
        return fn(u, v)[2]
    P("Wood", [rod((sx * hw, sy * hd, 0), (sx * hw, sy * hd, top(sx, sy) + 0.08), 0.035, seg=10) for sx in (-1, 1) for sy in (-1, 1)])
    ropes = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            peg = (sx * (hw + 0.4), sy * (hd + 0.4), 0.0)
            ropes += rope([(sx * hw, sy * hd, top(sx, sy) + 0.05), peg])
            ropes.append(s.rbox((0.03, 0.03, 0.12), (peg[0], peg[1], 0.03), r=0.006, seg=1))
    P("Rope", ropes)
    export("camp_canopy")


# --------------------------------------------------------------------------- the rest of the camp

def fire_barrel():
    """An oil drum with a fire in it: rolling hoops, a rolled rim, glowing vents punched round its foot, embers and flames
    under a grill of bars laid across the top."""
    prof = [(0.0, 0.0), (0.28, 0.0), (0.29, 0.015), (0.29, 0.2), (0.302, 0.21), (0.302, 0.235), (0.29, 0.245), (0.29, 0.58),
            (0.302, 0.59), (0.302, 0.615), (0.29, 0.625), (0.29, 0.86), (0.302, 0.872), (0.302, 0.89), (0.27, 0.89),
            (0.27, 0.8), (0.0, 0.8)]
    P("Rust", s.loft([(z, r, r, 2.0) for r, z in prof], seg=24))
    vents = []
    for k in range(9):
        a = k * math.tau / 9 + 0.2
        c, sn = math.cos(a), math.sin(a)
        w, r = 0.04, 0.292
        vents.append(slab([(c * r - sn * w, sn * r + c * w, 0.07), (c * r + sn * w, sn * r - c * w, 0.07),
                           (c * r + sn * w, sn * r - c * w, 0.17), (c * r - sn * w, sn * r + c * w, 0.17)], 0.008))
    P("Glow", vents, s.rcyl(0.266, 0.04, (0, 0, 0.82), seg=20, r=0.01))
    flames = []
    # a few broad tongues round one tall one, melting into each other at the base: a fire, not a crown of spikes
    for k, (a, h, lean) in enumerate(((0.3, 0.2, 0.04), (1.9, 0.17, -0.03), (3.3, 0.22, 0.05), (4.7, 0.16, 0.02), (0, 0.3, 0.0))):
        r = 0.1 if k < 4 else 0.0
        x, y = math.cos(a) * r, math.sin(a) * r
        w = 0.13 if k < 4 else 0.16
        flames.append(s.loft([(0.82, w, w * 0.9, 2, x, y), (0.82 + h * 0.35, w * 0.85, w * 0.75, 2, x + lean * 0.4, y),
                              (0.82 + h * 0.7, w * 0.45, w * 0.4, 2, x + lean, y + lean * 0.3), (0.82 + h, 0.0, 0.0, 2, x + lean * 1.2, y)], seg=10))
    P("GlowFlames", flames)
    P("Metal", [rod((-0.31, k * 0.09, 0.892), (0.31, k * 0.09, 0.892), 0.009, seg=6) for k in range(-2, 3)])
    export("camp_fire_barrel")


def garland():
    """Two poles 6 m apart, each stood in a bucket of concrete, and a sagging wire between them with bulbs hanging from
    their sockets (local X along the wire), the feed cable down one pole."""
    span, top = 6.0, 2.7

    def wire_z(x):
        return top - 0.45 * math.sin(math.pi * (x + span / 2) / span)

    wood, rust, conc = [], [], []
    for sd in (-1, 1):
        x = sd * span / 2
        wood.append(s.rcyl(0.04, top + 0.1, (x, 0, (top + 0.1) / 2 + 0.02), seg=12, r=0.01))
        rust.append(s.lathe([(0.17, 0.0), (0.2, 0.32), (0.215, 0.33), (0.215, 0.345), (0.19, 0.345), (0.19, 0.3), (0.0, 0.3)], seg=16, loc=(x, 0, 0)))
        conc.append(s.rcyl(0.192, 0.03, (x, 0, 0.3), seg=16, r=0.005))
    P("Wood", wood)
    P("Rust", rust)
    P("Concrete", conc)
    n = 16
    dark = [rod((-span / 2 + span * i / n, 0, wire_z(-span / 2 + span * i / n)),
                (-span / 2 + span * (i + 1) / n, 0, wire_z(-span / 2 + span * (i + 1) / n)), 0.007, seg=6) for i in range(n)]
    dark += rope([(span / 2 + 0.045, 0, top), (span / 2 + 0.045, 0, 0.36)], r=0.008)
    bulbs = []
    for i in range(11):
        x = -span / 2 + span * (i + 0.5) / 11
        z = wire_z(x)
        dark.append(s.rcyl(0.016, 0.06, (x, 0, z - 0.03), seg=8, r=0.004))
        bulbs.append(s.ball(0.04, (x, 0, z - 0.09), seg=10, scale=(1, 1, 1.2)))
    P("Dark", dark)
    P("Glow", bulbs)
    export("camp_garland")


def table():
    """A long table of planks with gaps on two trestles and two benches (its long side to -Y); mugs, a pot and a lamp on it."""
    wood = []
    for k in range(5):
        y = -0.4 + k * 0.2
        wood.append(s.rbox((2.4 - 0.04 * (k % 2), 0.185, 0.04), (0.01 * (k % 3), y, 0.76), r=0.01, seg=2))
    for sd in (-1, 1):
        x = sd * 0.95
        wood.append(rod((x, -0.36, 0.0), (x, 0.04, 0.73), 0.03, seg=6))
        wood.append(rod((x, 0.36, 0.0), (x, -0.04, 0.73), 0.03, seg=6))
        wood.append(s.rbox((0.06, 0.86, 0.05), (x, 0, 0.715), r=0.01))
    wood.append(s.rbox((1.96, 0.05, 0.05), (0, -0.19, 0.3), r=0.01))
    for by in (-0.75, 0.75):
        wood.append(s.rbox((2.2, 0.28, 0.05), (0, by, 0.44), r=0.012))
        for sd in (-1, 1):
            wood.append(s.rbox((0.05, 0.24, 0.43), (sd * 0.9, by, 0.21), r=0.01))
        wood.append(s.rbox((1.76, 0.04, 0.04), (0, by, 0.15), r=0.008))
    P("Wood", wood)
    metal = []
    for x, y in ((-0.75, -0.25), (-0.25, -0.18), (0.55, -0.3), (0.85, 0.22)):
        metal.append(s.lathe([(0.04, 0.778), (0.042, 0.88), (0.036, 0.88), (0.036, 0.79), (0.0, 0.79)], seg=12, loc=(x, y, 0)))
        metal.append(rod((x + 0.035, y, 0.86), (x + 0.065, y, 0.8), 0.008, seg=6))
    metal.append(s.lathe([(0.12, 0.778), (0.15, 0.8), (0.15, 0.95), (0.155, 0.96), (0.0, 0.96)], seg=16, loc=(0.1, 0.12, 0)))
    metal.append(s.rcyl(0.025, 0.04, (0.1, 0.12, 0.975), seg=8, r=0.005))
    metal += [s.rcyl(0.11, 0.02, (x, -0.28, 0.785), seg=16, r=0.006) for x in (-0.45, 0.25)]
    metal.append(s.rcyl(0.07, 0.03, (-0.6, 0.2, 0.79), seg=10, r=0.006))           # the lamp's foot and cap
    metal.append(s.rcyl(0.055, 0.03, (-0.6, 0.2, 0.98), seg=10, r=0.006))
    metal.append(rod((-0.6, 0.2, 0.99), (-0.6, 0.2, 1.06), 0.008, seg=6))
    P("Metal", metal)
    P("Glow", s.rcyl(0.045, 0.17, (-0.6, 0.2, 0.885), seg=10, r=0.01))
    export("camp_table")


def garden():
    """A raised bed of boards on corner posts, its soil heaped a little, rows of seedlings and a row of cabbages; a grow lamp
    hangs from an arm on a post by its end, its cable down the post; a watering can on the ground."""
    hw, hd = 1.0, 0.45
    wood = []
    for sd in (-1, 1):
        for z in (0.1, 0.3):
            wood.append(s.rbox((2 * hw, 0.05, 0.19), (0, sd * hd, z), r=0.012))
            wood.append(s.rbox((0.05, 2 * hd, 0.19), (sd * hw, 0, z), r=0.012))
        for sy in (-1, 1):
            wood.append(s.rbox((0.08, 0.08, 0.44), (sd * hw, sy * hd, 0.22), r=0.012))
    wood.append(s.rbox((0.08, 0.08, 1.8), (hw + 0.1, 0, 0.9), r=0.012))
    wood.append(s.rbox((1.7, 0.06, 0.06), (hw + 0.1 - 0.83, 0, 1.75), r=0.01))
    wood.append(rod((hw + 0.1, 0, 1.4), (hw - 0.3, 0, 1.74), 0.025, seg=6))
    P("Wood", wood)
    soil = s.loft([(0.0, hw - 0.03, hd - 0.03, 6), (0.33, hw - 0.03, hd - 0.03, 6), (0.37, hw - 0.12, hd - 0.12, 4)], seg=24)
    P("Soil", soil)
    leaves = []
    for row in (-0.25, 0.25):
        for k in range(7):
            x = -hw + 0.18 + k * 0.275
            base = Vector((x, row + 0.02 * ((k * 7) % 3 - 1), 0.36))
            for j in range(4):
                yaw = j * 90 + k * 23 + (40 if row > 0 else 0)
                L = 0.1 + 0.03 * ((k + j) % 3)
                leaf = slab([(0, 0, 0), (L * 0.35, 0.03, 0.01), (L, 0, 0.02), (L * 0.35, -0.03, 0.01)], 0.006)
                leaves.append(turned(leaf, yaw, -38, 0, base))
    for k in range(5):
        x = -hw + 0.22 + k * 0.39
        leaves.append(s.ball(0.12, (x, 0.0, 0.4), seg=10, scale=(1, 1, 0.55)))
        for j in range(5):   # its loose outer leaves
            leaves.append(turned(slab([(0, 0, 0), (0.06, 0.05, 0.01), (0.16, 0, 0.03), (0.06, -0.05, 0.01)], 0.006), j * 72 + k * 31, -12, 0, (x, 0.0, 0.37)))
    P("Leaf", leaves)
    P("Metal", s.rbox((1.2, 0.18, 0.07), (-0.05, 0, 1.6), r=0.02), rope([(-0.5, 0, 1.63), (-0.5, 0, 1.75)], 0.008),
      rope([(0.4, 0, 1.63), (0.4, 0, 1.75)], 0.008),
      s.lathe([(0.1, 0.0), (0.11, 0.24), (0.06, 0.28), (0.0, 0.28)], seg=14, loc=(hw + 0.12, -hd - 0.35, 0)),
      rod((hw + 0.2, -hd - 0.35, 0.12), (hw + 0.42, -hd - 0.35, 0.3), 0.016, seg=6),
      rod((hw + 0.02, -hd - 0.35, 0.29), (hw + 0.17, -hd - 0.35, 0.29), 0.008, seg=6))
    P("Dark", rope([(hw + 0.15, -0.045, 1.6), (hw + 0.15, -0.045, 0.0)], 0.009), rope([(0.55, 0, 1.6), (hw + 0.14, -0.045, 1.6)], 0.009))
    P("Glow", s.rbox((1.1, 0.12, 0.02), (-0.05, 0, 1.565), r=0.006))
    export("camp_garden")


def plot():
    """An empty plot: stakes at the corners and the middles of a 4.6 m square, a striped tape sagging between them, a flag,
    a pallet, a stack of planks and a few bricks waiting."""
    h = 2.3
    pts = [(-h, -h), (0, -h), (h, -h), (h, 0), (h, h), (0, h), (-h, h), (-h, 0)]
    P("Wood", [s.rbox((0.05, 0.05, 0.72), (x, y, 0.36), r=0.008, seg=1, taper=(0.8, 0.8)) for x, y in pts])
    tape = []
    for i in range(len(pts)):
        (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % len(pts)]
        n = 4
        for k in range(n):
            f0, f1 = k / n, (k + 1) / n
            z0 = 0.58 - 0.05 * math.sin(math.pi * f0)
            z1 = 0.58 - 0.05 * math.sin(math.pi * f1)
            a = (x0 + (x1 - x0) * f0, y0 + (y1 - y0) * f0)
            b = (x0 + (x1 - x0) * f1, y0 + (y1 - y0) * f1)
            tape.append(slab([(a[0], a[1], z0 - 0.025), (b[0], b[1], z1 - 0.025), (b[0], b[1], z1 + 0.025), (a[0], a[1], z0 + 0.025)], 0.006))
    tape.append(slab([(-h, -h, 0.66), (-h + 0.28, -h, 0.6), (-h, -h, 0.54)], 0.006))
    P("Stripe", tape)
    wood = []
    for k in range(5):
        wood.append(s.rbox((0.1, 1.2, 0.025), (-0.5 + k * 0.25, 0.4, 0.115), r=0.006, seg=1))
    for y in (-0.15, 0.4, 0.95):
        wood.append(s.rbox((1.2, 0.1, 0.1), (0, y, 0.05), r=0.01, seg=1))
    for k in range(4):
        wood.append(s.rbox((1.6, 0.14, 0.04), (-0.9 + 0.01 * k, -1.1 + 0.005 * k, 0.02 + 0.04 * k - 0.002 * k), r=0.008, seg=1, rot=(0, 0, 0.05 * (k % 2))))
    P("WoodPallet", wood)
    P("Concrete", [s.rbox((0.22, 0.11, 0.07), (1.25 + k * 0.235, 1.0, 0.035), r=0.008, seg=1) for k in range(3)],
      s.rbox((0.22, 0.11, 0.07), (1.37, 1.0, 0.1), r=0.008, seg=1, rot=(0, 0, 0.2)))
    export("camp_plot")


def rack():
    """The storehouse's shelving (2 m long, four shelves): angle posts, shelves with a lip, tins in rows and stacks, jars,
    cardboard boxes, a sack on the bottom shelf."""
    hw, hd, top = 1.0, 0.3, 1.9
    shelves = (0.12, 0.62, 1.12, 1.62)
    metal = [s.rbox((0.04, 0.04, top), (sx * (hw - 0.02), sy * (hd - 0.02), top / 2), r=0.006, seg=1) for sx in (-1, 1) for sy in (-1, 1)]
    for z in shelves:
        metal.append(s.rbox((2 * hw, 2 * hd, 0.025), (0, 0, z + 0.0125), r=0.006, seg=1))
        for sy in (-1, 1):
            metal.append(s.rbox((2 * hw, 0.02, 0.05), (0, sy * (hd - 0.01), z + 0.025), r=0.005, seg=1))
    metal.append(rod((-hw + 0.02, hd - 0.02, 0.2), (hw - 0.02, hd - 0.02, 1.6), 0.008, seg=6))   # the back's cross brace
    metal.append(rod((hw - 0.02, hd - 0.02, 0.2), (-hw + 0.02, hd - 0.02, 1.6), 0.008, seg=6))
    P("Metal", metal)
    cans = []
    for i, x0 in enumerate((-0.85, 0.15)):
        for c in range(4):
            for r_ in range(3):
                for lay in range(2 if i == 0 else 1):
                    cans.append(s.rcyl(0.042, 0.115, (x0 + c * 0.09, -0.18 + r_ * 0.12, 0.6575 + 0.0125 + lay * 0.113), seg=10, r=0.006))
    for c in range(6):                                                 # jars on the third shelf
        cans.append(s.lathe([(0.045, 0.0), (0.05, 0.02), (0.05, 0.14), (0.035, 0.16), (0.035, 0.18), (0.0, 0.18)], seg=10,
                            loc=(-0.85 + c * 0.11, -0.12, 1.1475)))
    P("Cans", cans)
    boxes = []
    for k, (x, w, d, ht) in enumerate(((0.25, 0.34, 0.4, 0.28), (0.62, 0.3, 0.4, 0.22), (-0.2, 0.36, 0.44, 0.3))):
        boxes.append(s.rbox((w, d, ht), (x, 0.0, 1.145 + ht / 2), r=0.01, seg=1, rot=(0, 0, 0.04 * (k - 1))))
    for k, x in enumerate((-0.7, -0.3, 0.12, 0.55)):
        ht = 0.26 + 0.04 * (k % 2)
        boxes.append(s.rbox((0.36, 0.46, ht), (x, 0.02, 1.645 + ht / 2), r=0.01, seg=1, rot=(0, 0, 0.05 * ((k % 3) - 1))))
    boxes.append(s.rbox((0.4, 0.44, 0.3), (0.65, 0.0, 0.145 + 0.15), r=0.01, seg=1))
    P("Box", boxes)
    P("Sack", sack((0.75, 0.42, 0.22), (-0.45, 0.0, 0.142), yaw=0), sack((0.5, 0.36, 0.18), (0.18, 0.0, 0.142), yaw=8))
    export("camp_rack")


def sacks():
    """Sacks of grain and flour on a pallet: two layers, crossed, their tied ends showing."""
    wood = [s.rbox((0.1, 1.2, 0.025), (-0.5 + k * 0.25, 0, 0.115), r=0.006, seg=1) for k in range(5)]
    wood += [s.rbox((1.2, 0.1, 0.1), (0, y, 0.05), r=0.01, seg=1) for y in (-0.55, 0.0, 0.55)]
    P("Wood", wood)
    bags = [sack((0.95, 0.4, 0.22), (0, y, 0.122), yaw=0) for y in (-0.38, 0.02, 0.4)]
    bags += [sack((0.92, 0.38, 0.21), (x, 0, 0.33), yaw=90 + (x * 10)) for x in (-0.22, 0.2)]
    bags.append(sack((0.85, 0.36, 0.2), (0.02, 0.05, 0.53), yaw=6))
    P("Sack", bags)
    export("camp_sacks")


def deck():
    """A floor of planks (4.3 x 4.5 m) on three sleepers, the planks of uneven length and height, with gaps."""
    wood = [s.rbox((4.3, 0.12, 0.045), (0, y, 0.0225), r=0.008, seg=1) for y in (-2.0, 0.0, 2.0)]
    for k in range(9):
        x = -1.9 + k * 0.475
        ln = 4.5 - 0.06 * ((k * 5) % 3)
        dz = 0.003 * ((k * 7) % 3 - 1)
        wood.append(s.rbox((0.43, ln, 0.04), (x, 0.03 * ((k * 3) % 3 - 1), 0.06 + dz), r=0.008, seg=1))
    P("Wood", wood)
    export("camp_deck")


def board():
    """The camp's progress board: a plywood board on two posts with a batten frame and a shelf for chalk, under a
    corrugated tin roof on brackets (its face, where the builder pins the sheet, at y = -0.02)."""
    wood = [s.rbox((0.09, 0.09, 2.36), (sx * 1.0, 0.05, 1.18), r=0.012) for sx in (-1, 1)]
    wood.append(s.rbox((2.1, 0.04, 1.42), (0, 0, 1.5), r=0.006, seg=1))
    for z in (0.775, 2.225):
        wood.append(s.rbox((2.18, 0.05, 0.05), (0, -0.01, z), r=0.01))
    for x in (-1.075, 1.075):
        wood.append(s.rbox((0.05, 0.05, 1.5), (x, -0.01, 1.5), r=0.01))
    wood.append(s.rbox((1.0, 0.09, 0.025), (0.4, -0.06, 0.745), r=0.006))
    for sx in (-1, 1):
        wood.append(rod((sx * 1.0, 0.05, 2.0), (sx * 1.0, -0.25, 2.36), 0.022, seg=6))
    P("Wood", wood)

    def roof(u, v):
        x = -1.28 + 2.56 * u
        y = -0.4 + 0.66 * v
        return (x, y, 2.43 - 0.12 * v + 0.02 * math.sin(u * math.tau * 14))
    P("Rust", sheet(roof, 112, 2, 0.008))
    export("camp_board")


def reactor_frame():
    """The reactor's frame: a concrete pad, a scaffold of tubes braced at the back and sides with a hoist beam and a chain
    block over the middle, three steel cradles with guide posts where its parts go, cables along the floor to a control
    box with hazard stripes, a dark screen and lamps."""
    P("Concrete", s.rbox((3.0, 2.6, 0.15), (0, 0, 0.075), r=0.03))
    tubes = []
    cx, cy = 1.3, 1.1
    for sx in (-1, 1):
        for sy in (-1, 1):
            tubes.append(rod((sx * cx, sy * cy, 0.14), (sx * cx, sy * cy, 2.36), 0.035, seg=10))
            tubes.append(s.rbox((0.16, 0.16, 0.012), (sx * cx, sy * cy, 0.152), r=0.003, seg=1))
    for z in (0.7, 2.3):
        for sy in (-1, 1):
            tubes.append(rod((-cx - 0.05, sy * cy, z), (cx + 0.05, sy * cy, z), 0.03, seg=10))
        for sx in (-1, 1):
            tubes.append(rod((sx * cx, -cy - 0.05, z), (sx * cx, cy + 0.05, z), 0.03, seg=10))
    tubes.append(rod((-cx, cy, 0.7), (cx, cy, 2.3), 0.025, seg=8))                 # braces: the back and both sides
    for sx in (-1, 1):
        tubes.append(rod((sx * cx, -cy, 0.7), (sx * cx, cy, 2.3), 0.025, seg=8))
    tubes.append(rod((-cx - 0.05, 0, 2.38), (cx + 0.05, 0, 2.38), 0.045, seg=10))  # the hoist beam
    P("Metal", tubes)
    cradles = []
    for k in range(3):
        x = -0.85 + k * 0.85
        cradles.append(s.rbox((0.7, 0.7, 0.1), (x, 0, 0.198), r=0.012))
        for sx in (-1, 1):
            for sy in (-1, 1):
                cradles.append(s.rbox((0.05, 0.05, 0.22), (x + sx * 0.33, sy * 0.33, 0.33), r=0.008, seg=1))
    cradles.append(s.rbox((0.34, 0.24, 0.22), (0.0, 0, 1.92), r=0.03))           # the chain block
    cradles += rope([(0.0, 0, 2.33), (0.0, 0, 2.03)], r=0.018)
    cradles += rope([(0.05, 0, 1.81), (0.05, 0, 1.25)], r=0.012)
    cradles.append(s.rbox((0.08, 0.04, 0.09), (0.05, 0, 1.22), r=0.01))
    P("Rust", cradles)
    dark = []
    for k in range(3):
        x = -0.85 + k * 0.85
        dark.append(s.tube([(x + 0.2, 0.36, 0.2), (x + 0.3, 0.75, 0.16), (min(1.0, x + 0.9), 1.0, 0.17), (1.55, 0.6 - 0.15 * k, 0.03),
                            (1.78, 0.25 - 0.1 * k, 0.03), (1.82, 0.2 - 0.1 * k, 0.4)], 0.025, res=1, segments_per=4))
    dark.append(s.rbox((0.03, 0.42, 0.3), (1.73, 0.02, 0.72), r=0.006, seg=1))        # the screen
    P("Dark", dark)
    P("MetalBox", s.rbox((0.45, 0.85, 1.15), (1.98, 0.05, 0.575), r=0.025), s.rbox((0.5, 0.9, 0.04), (1.98, 0.05, 1.16), r=0.01))
    P("Stripe", s.rbox((0.47, 0.87, 0.12), (1.98, 0.05, 0.08), r=0.01), s.rbox((3.02, 0.03, 0.06), (0, -1.3, 0.12), r=0.006, seg=1))
    P("Glow", [s.rcyl(0.025, 0.03, (1.745, -0.3 + k * 0.08, 0.98), axis="X", seg=10, r=0.005) for k in range(3)])
    export("camp_reactor_frame")


def reactor_part():
    """One of the reactor's parts in its cradle: a canister with a glowing core seen through the bars of its cage, heavy
    flanges top and bottom, a lifting handle."""
    P("Metal", s.lathe([(0.0, 0.0), (0.3, 0.0), (0.3, 0.07), (0.25, 0.09), (0.0, 0.09)], seg=20),
      s.lathe([(0.0, 0.6), (0.25, 0.6), (0.3, 0.62), (0.3, 0.69), (0.16, 0.71), (0.16, 0.76), (0.0, 0.76)], seg=20))
    P("Glow", s.rcyl(0.22, 0.56, (0, 0, 0.345), seg=20, r=0.01))
    bars = [rod((0.262 * math.cos(k * math.tau / 10), 0.262 * math.sin(k * math.tau / 10), 0.06),
                (0.262 * math.cos(k * math.tau / 10), 0.262 * math.sin(k * math.tau / 10), 0.64), 0.014, seg=6) for k in range(10)]
    bars.append(s.lathe([(0.255, 0.33), (0.28, 0.33), (0.28, 0.37), (0.255, 0.37)], seg=20))
    P("Cage", bars)
    P("Dark", s.tube([(-0.12, 0, 0.74), (-0.1, 0, 0.88), (0.1, 0, 0.88), (0.12, 0, 0.74)], 0.018, res=1, segments_per=4))
    export("camp_reactor_part")


def reactor_item():
    """A reactor part as the item a player carries (ItemCatalog.Reactor, 4 x 4 cells): the cradle's canister lying on its
    side along X, smaller (0.62 m long), its parts named as an item's (Body steel, Accent the cage, Trim the handle, Eye
    the core: it glows) — Art/Models/Items/item_reactor_model.fbx."""
    k = 0.62 / 0.88
    def lay(bm):
        bm = turned(bm, pitch=90.0)              # its axis (Z) along X
        bmesh.ops.scale(bm, vec=(k, k, k), verts=bm.verts)
        bmesh.ops.translate(bm, vec=(-0.44 * k, 0.0, 0.3 * k), verts=bm.verts)
        return bm
    P("Body", lay(s.lathe([(0.0, 0.0), (0.3, 0.0), (0.3, 0.07), (0.25, 0.09), (0.0, 0.09)], seg=20)),
      lay(s.lathe([(0.0, 0.6), (0.25, 0.6), (0.3, 0.62), (0.3, 0.69), (0.16, 0.71), (0.16, 0.76), (0.0, 0.76)], seg=20)))
    P("Eye", lay(s.rcyl(0.22, 0.56, (0, 0, 0.345), seg=20, r=0.01)))
    bars = [lay(rod((0.262 * math.cos(q * math.tau / 10), 0.262 * math.sin(q * math.tau / 10), 0.06),
                    (0.262 * math.cos(q * math.tau / 10), 0.262 * math.sin(q * math.tau / 10), 0.64), 0.014, seg=6)) for q in range(10)]
    bars.append(lay(s.lathe([(0.255, 0.33), (0.28, 0.33), (0.28, 0.37), (0.255, 0.37)], seg=20)))
    P("Accent", bars)
    P("Trim", lay(s.tube([(-0.12, 0, 0.74), (-0.1, 0, 0.88), (0.1, 0, 0.88), (0.12, 0, 0.74)], 0.018, res=1, segments_per=4)))
    export("item_reactor_model", folder=os.path.join(ROOT, "Items"))


def backpack():
    """A worn canvas rucksack of a camp's person (Level/Sewer/Camp/Backpack, hung on a resident's chest bone): its back at
    y 0 against the wearer (the pack goes +Y, behind), bottom at z 0 — a soft body 0.32 x 0.16 x 0.42 m fuller at the
    bottom, a top flap with two leather straps and buckles, a front pocket, two side pockets, and the shoulder straps
    rising from its top over the shoulders and down the chest a little."""
    body = s.loft([(0.0, 0.135, 0.07, 3.2), (0.04, 0.155, 0.082, 3.4), (0.2, 0.16, 0.08, 3.6), (0.36, 0.15, 0.072, 3.4),
                   (0.42, 0.125, 0.06, 3.0)], seg=24, loc=(0, 0.082, 0))
    flap = s.loft([(0.30, 0.152, 0.074, 3.6), (0.40, 0.142, 0.068, 3.2), (0.445, 0.12, 0.055, 2.8)], seg=24, loc=(0, 0.088, 0))
    pocket = s.rbox((0.22, 0.05, 0.16), (0, 0.172, 0.13), r=0.02, seg=2)
    sides = [s.rbox((0.045, 0.1, 0.15), (sd * 0.165, 0.085, 0.12), r=0.018, seg=2) for sd in (-1, 1)]
    P("Canvas", [body, pocket] + sides)
    P("Patch", flap)
    leather = []
    for sd in (-1, 1):
        x = sd * 0.07
        leather.append(s.rbox((0.028, 0.006, 0.20), (x, 0.170, 0.33), r=0.002, seg=1, rot=(-0.12, 0, 0)))   # down the flap's front
        pts = [(sd * 0.085, 0.01, 0.40), (sd * 0.095, -0.03, 0.50), (sd * 0.10, -0.12, 0.535), (sd * 0.105, -0.20, 0.49),
               (sd * 0.11, -0.235, 0.40)]
        for p0, p1 in zip(pts, pts[1:]):                                              # a flat strap, 4.5 cm wide, segment by segment
            d = Vector(p1) - Vector(p0)
            leather.append(s.rbox((0.045, 0.008, d.length + 0.012), tuple((Vector(p0) + Vector(p1)) / 2), r=0.003, seg=1,
                                  rot=(math.atan2(-d.y, d.z), 0, 0)))
    P("Leather", leather)
    P("Metal", [s.rbox((0.034, 0.012, 0.03), (sd * 0.07, 0.178, 0.24), r=0.003, seg=1) for sd in (-1, 1)])
    export("camp_backpack")


# --------------------------------------------------------------------------- the campfire and its seats

def campfire():
    """The camp's campfire, where newcomers sit down (CampPlan.Fire): a ring of rough stones round a bed of embers, split
    logs leaned into a cone over it, charred ends glowing, broad flames melting into each other at the base."""
    stones = []
    for k in range(13):                                                 # long side along the ring: each leans on its neighbours
        a = k * math.tau / 13 + 0.08 * math.sin(k * 2.3)
        r = 0.5 + 0.025 * math.sin(k * 1.7)
        w = 0.17 + 0.025 * math.sin(k * 3.1)
        stones.append(s.rbox((w * 1.45, w, w * 0.8), (math.cos(a) * r, math.sin(a) * r, w * 0.32), r=w * 0.35, seg=2,
                             rot=(0.15 * math.sin(k), 0.12 * math.cos(k * 1.3), a + math.pi / 2)))
    P("Concrete", stones)
    P("Glow", s.rcyl(0.36, 0.05, (0, 0, 0.02), seg=20, r=0.02))
    logs = []
    for k in range(6):
        a = k * math.tau / 6 + 0.3
        foot = Vector((math.cos(a) * 0.38, math.sin(a) * 0.38, 0.04))
        top = Vector((math.cos(a) * 0.05, math.sin(a) * 0.05, 0.52 + 0.04 * (k % 2)))
        logs.append(rod(foot, top, 0.045 + 0.008 * (k % 3), seg=7))
    for k, (a, l) in enumerate(((0.9, 0.7), (2.6, 0.6))):                # two logs lying ready by the ring
        c, sn = math.cos(a), math.sin(a)
        logs.append(rod((c * 0.66 - sn * l / 2, sn * 0.66 + c * l / 2, 0.07), (c * 0.66 + sn * l / 2, sn * 0.66 - c * l / 2, 0.07), 0.06, seg=7))
    P("Wood", logs)
    flames = []
    for k, (a, h, lean) in enumerate(((0.3, 0.38, 0.05), (1.9, 0.32, -0.04), (3.3, 0.42, 0.06), (4.7, 0.3, 0.03), (0, 0.6, 0.0))):
        r = 0.13 if k < 4 else 0.0
        x, y = math.cos(a) * r, math.sin(a) * r
        w = 0.17 if k < 4 else 0.22
        z0 = 0.06
        flames.append(s.loft([(z0, w, w * 0.9, 2, x, y), (z0 + h * 0.35, w * 0.85, w * 0.75, 2, x + lean * 0.4, y),
                              (z0 + h * 0.7, w * 0.45, w * 0.4, 2, x + lean, y + lean * 0.3), (z0 + h, 0.0, 0.0, 2, x + lean * 1.2, y)], seg=10))
    P("GlowFlames", flames)
    export("camp_campfire")


def chair():
    """A plain wooden chair someone dragged down (its seat's front to -Y): four square legs with stretchers, a seat of three
    planks at 0.45 m, a back of two slats between the rear legs."""
    wood = []
    hw, hd, seat = 0.21, 0.2, 0.45
    for sx in (-1, 1):
        wood.append(s.rbox((0.04, 0.04, seat), (sx * hw, -hd, seat / 2), r=0.006, seg=1))          # front legs
        wood.append(s.rbox((0.04, 0.04, 0.92), (sx * hw, hd, 0.46), r=0.006, seg=1, rot=(-0.06, 0, 0)))  # rear legs, raked
        wood.append(s.rbox((0.025, 2 * hd, 0.03), (sx * hw, 0, 0.16), r=0.004, seg=1))             # side stretchers
    wood.append(s.rbox((2 * hw, 0.025, 0.03), (0, -hd, 0.2), r=0.004, seg=1))
    for k in range(3):
        wood.append(s.rbox((2 * hw + 0.04, 0.13, 0.025), (0, -hd + 0.07 + k * 0.135, seat + 0.012), r=0.006, seg=1))
    for z in (0.66, 0.84):
        wood.append(s.rbox((2 * hw, 0.022, 0.09), (0, hd + 0.03 + (z - 0.46) * 0.06, z), r=0.006, seg=1, rot=(-0.06, 0, 0)))
    P("Wood", wood)
    export("camp_chair")


def seat():
    """A newcomer's seat by the campfire (CampSeat): a low oak keg on end, its staves bulging between two iron hoops, a lid
    of planks with a sack folded on it for a cushion; the newcomer's name is painted on its side (the builder's label)."""
    prof = [(0.0, 0.0), (0.22, 0.0), (0.235, 0.02), (0.258, 0.12), (0.268, 0.24), (0.258, 0.36), (0.235, 0.46),
            (0.225, 0.47), (0.0, 0.47)]
    P("Wood", s.loft([(z, r, r, 2.0) for r, z in prof], seg=24))
    hoops = [s.lathe([(r + 0.006, z - 0.02), (r + 0.008, z), (r + 0.006, z + 0.02), (0.0, z + 0.02)], seg=24) for r, z in ((0.247, 0.07), (0.249, 0.4))]
    P("Metal", hoops)
    P("Sack", sack((0.36, 0.3, 0.05), (0.0, 0.02, 0.468), yaw=12))
    export("camp_seat")


MODELS = (tent_small, tent_big, canopy, fire_barrel, garland, table, garden, plot, rack, sacks, deck, board, reactor_frame, reactor_part, reactor_item, backpack, campfire, chair, seat)

if __name__ == "__main__":
    s.clear_scene()
    for fn in MODELS:
        fn()
        print("CAMP", fn.__name__)
    print("DONE")
