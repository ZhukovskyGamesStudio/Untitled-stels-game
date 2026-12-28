"""The sewer stalls' and the reactor's camp pieces (Docs/Metaprogression.md, M8 models; the bunker itself is
Tools/Blender/bunker_*.py): a tarp canopy, a fire barrel, the stall's rack of food and its sacks on a pallet, the reactor's
part (in its cradle and as the item a player carries) and a rescued person's rucksack.

Made from the concepts in Logs/comfy/camp (ComfyUI, 2026-12-03; sheet.jpg): the storehouse (storehouse_9615278) — wire
racks of tins and boxes, sacks on pallets; the reactor (reactor_14119853) — glowing canisters in cages; the props
(props_12644820) — an oil drum fire.

Run:  blender.exe -b --factory-startup --python Tools/Blender/camp.py -- Assets/_Game/Art/Models

Writes Art/Models/Sewer/camp_*.fbx. Origin on the ground in the middle of the piece; its front at Blender -Y = Unity +Z;
the import mirrors X. Part names pick the material in the Unity builder (CampBuilder.CampModel / SewerBuilder.SewerPart):
Canvas, Patch, Wood, Metal, Rust, Cage, Dark, Glow, Stripe, Concrete, Sack, Bag, Cans, Box, Rope (no shadows).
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


MODELS = (canopy, fire_barrel, rack, sacks, reactor_part, reactor_item, backpack)

if __name__ == "__main__":
    s.clear_scene()
    for fn in MODELS:
        fn()
        print("CAMP", fn.__name__)
    print("DONE")
