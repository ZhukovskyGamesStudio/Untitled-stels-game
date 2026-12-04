"""The camp of survivors in the run's first sewer (Docs/Metaprogression.md, M5): draft pieces, simple but tidy — the proper
models come with M8. Tents, a tarp canopy, a fire barrel, a garland on two poles, a long table with benches, a raised bed
under a grow lamp, a marked empty plot, a storage rack, the reactor's frame and one of its parts.

Run:  blender.exe -b --factory-startup --python Tools/Blender/camp.py -- Assets/_Game/Art/Models

Writes Art/Models/Sewer/camp_*.fbx. Origin on the ground in the middle of the piece; its front (the tent's door, the
table's long side) at Blender -Y = Unity +Z. Part names pick the material in the Unity builder (AssetBuilder.Camp):
Canvas (the building's tarp colour), Wood, Metal, Rust, Dark, Glow, Stripe, Soil, Leaf, Concrete.
"""
import math
import os
import sys

import bmesh
import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT = argv[0] if argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models")
OUT = os.path.join(ROOT, "Sewer")


def clear():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for block in (bpy.data.meshes, bpy.data.materials):
        for item in list(block):
            block.remove(item)


def part(name, build):
    bm = bmesh.new()
    build(bm)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def box(bm, x0, x1, y0, y1, z0, z1):
    vs = [bm.verts.new((x, y, z)) for z in (z0, z1) for y in (y0, y1) for x in (x0, x1)]
    for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
        bm.faces.new([vs[i] for i in f])


def beam(bm, a, b, r):
    """A square post or rod of half-width r from point a to point b."""
    from mathutils import Vector
    a, b = Vector(a), Vector(b)
    d = (b - a)
    length = d.length
    if length < 1e-6:
        return
    z = d.normalized()
    x = z.cross(Vector((0, 0, 1)))
    if x.length < 1e-3:
        x = Vector((1, 0, 0))
    x.normalize()
    y = z.cross(x)
    corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    ring0 = [bm.verts.new(a + x * (cx * r) + y * (cy * r)) for cx, cy in corners]
    ring1 = [bm.verts.new(b + x * (cx * r) + y * (cy * r)) for cx, cy in corners]
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
    bm.faces.new(list(reversed(ring0)))
    bm.faces.new(ring1)


def cyl(bm, r, depth, center, seg=16):
    m = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=depth)
    bmesh.ops.translate(bm, verts=m["verts"], vec=center)


def slab(bm, pts, thick):
    """A thin plate through the points (a convex polygon, counter-clockwise from outside), thick along its normal."""
    from mathutils import Vector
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


def export(filename):
    os.makedirs(OUT, exist_ok=True)
    for o in bpy.context.scene.objects:
        if o.type != "MESH":
            continue
        bpy.context.view_layer.objects.active = o
        for x in bpy.context.scene.objects:
            x.select_set(x == o)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.cube_project(cube_size=1.0, correct_aspect=False, scale_to_bounds=False)
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, filename + ".fbx"), use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, object_types={"MESH"},
                             mesh_smooth_type="FACE", add_leaf_bones=False)
    clear()


# --------------------------------------------------------------------------- tents

def ridge_tent(half_w, half_d, wall, ridge, name, door_w):
    """A tent with a ridge along Y: low walls (0 = an A-frame), a pitched roof, gables, a dark doorway in the front (-Y)."""
    t = 0.025
    eave = max(wall, 0.05)

    def canvas(bm):
        over = 0.12  # the roof overhangs the walls a little
        for s in (-1, 1):
            slab(bm, [(s * (half_w + over), -half_d - over, eave - over * 0.6), (0, -half_d - over, ridge),
                      (0, half_d + over, ridge), (s * (half_w + over), half_d + over, eave - over * 0.6)], t)
            if wall > 0.05:
                slab(bm, [(s * half_w, -half_d, 0.0), (s * half_w, half_d, 0.0), (s * half_w, half_d, wall), (s * half_w, -half_d, wall)], t)
        # the back gable, whole; the front one round its doorway
        slab(bm, [(-half_w, half_d, 0.0), (half_w, half_d, 0.0), (half_w, half_d, eave), (0, half_d, ridge), (-half_w, half_d, eave)], t)
        dw = door_w / 2
        dh = min(ridge * 0.82, eave + (ridge - eave) * 0.6) if wall > 0.05 else ridge * 0.7
        slab(bm, [(-half_w, -half_d, 0.0), (-dw, -half_d, 0.0), (-dw, -half_d, dh), (0, -half_d, ridge), (-half_w, -half_d, eave)], t)
        slab(bm, [(dw, -half_d, 0.0), (half_w, -half_d, 0.0), (half_w, -half_d, eave), (0, -half_d, ridge), (dw, -half_d, dh)], t)
        slab(bm, [(-dw, -half_d, dh), (dw, -half_d, dh), (0, -half_d, ridge)], t)
    part("Canvas", canvas)

    def inside(bm):
        dw = door_w / 2
        dh = min(ridge * 0.82, eave + (ridge - eave) * 0.6) if wall > 0.05 else ridge * 0.7
        slab(bm, [(-dw, -half_d + 0.06, 0.01), (dw, -half_d + 0.06, 0.01), (dw, -half_d + 0.06, dh), (-dw, -half_d + 0.06, dh)], 0.01)
        box(bm, -half_w + 0.03, half_w - 0.03, -half_d + 0.03, half_d - 0.03, 0.0, 0.02)  # the groundsheet
    part("Dark", inside)

    def poles(bm):
        beam(bm, (0, -half_d - 0.05, 0), (0, -half_d - 0.05, ridge + 0.12), 0.03)
        beam(bm, (0, half_d + 0.05, 0), (0, half_d + 0.05, ridge + 0.12), 0.03)
        beam(bm, (0, -half_d - 0.05, ridge + 0.03), (0, half_d + 0.05, ridge + 0.03), 0.025)
        if wall > 0.05:
            for sx in (-1, 1):
                for sy in (-1, 1):
                    beam(bm, (sx * (half_w + 0.03), sy * (half_d + 0.03), 0), (sx * (half_w + 0.03), sy * (half_d + 0.03), wall + 0.05), 0.025)
    part("Wood", poles)

    def ropes(bm):
        # guy lines from the ridge ends and the eaves down to pegs
        for sy in (-1, 1):
            beam(bm, (0, sy * (half_d + 0.05), ridge + 0.05), (0, sy * (half_d + 0.9), 0.0), 0.006)
            box(bm, -0.02, 0.02, sy * (half_d + 0.9) - 0.02, sy * (half_d + 0.9) + 0.02, -0.05, 0.08)
        for sx in (-1, 1):
            for sy in (-0.6, 0.6):
                beam(bm, (sx * (half_w + 0.1), sy * half_d, eave - 0.05), (sx * (half_w + 0.75), sy * half_d, 0.0), 0.006)
                box(bm, sx * (half_w + 0.75) - 0.02, sx * (half_w + 0.75) + 0.02, sy * half_d - 0.02, sy * half_d + 0.02, -0.05, 0.08)
    part("Metal", ropes)
    export(name)


def tent_small():
    ridge_tent(0.85, 1.05, 0.0, 1.25, "camp_tent_small", 0.7)


def tent_big():
    ridge_tent(1.75, 2.0, 1.55, 2.6, "camp_tent_big", 1.1)


def canopy():
    """A tarp on four poles, sagging a little to the back (rain runs off), its ropes to pegs."""
    hw, hd = 1.6, 1.5
    front, back = 2.3, 2.0

    def tarp(bm):
        n = 6
        for i in range(n):
            y0 = -hd + 2 * hd * i / n
            y1 = -hd + 2 * hd * (i + 1) / n

            def z(y):
                f = (y + hd) / (2 * hd)
                return front + (back - front) * f - 0.12 * math.sin(math.pi * f)
            slab(bm, [(-hw - 0.1, y0, z(y0)), (hw + 0.1, y0, z(y0)), (hw + 0.1, y1, z(y1)), (-hw - 0.1, y1, z(y1))], 0.02)
    part("Canvas", tarp)

    def poles(bm):
        for sx in (-1, 1):
            beam(bm, (sx * hw, -hd, 0), (sx * hw, -hd, front + 0.08), 0.035)
            beam(bm, (sx * hw, hd, 0), (sx * hw, hd, back + 0.08), 0.035)
    part("Wood", poles)

    def ropes(bm):
        for sx in (-1, 1):
            for sy, top in ((-1, front), (1, back)):
                beam(bm, (sx * hw, sy * hd, top), (sx * (hw + 0.7), sy * (hd + 0.7), 0.0), 0.006)
    part("Metal", ropes)
    export("camp_canopy")


# --------------------------------------------------------------------------- the rest of the camp

def fire_barrel():
    def drum(bm):
        cyl(bm, 0.3, 0.86, (0, 0, 0.43), seg=18)
    part("Rust", drum)

    def holes(bm):
        # dark vents round the drum's lower half, the fire's glow behind them
        for k in range(8):
            a = k * math.tau / 8
            # a thin plate on the drum's face, a hair proud (it reads as a hole glowing from within)
            c, s_ = math.cos(a), math.sin(a)
            w, r0, r1 = 0.035, 0.296, 0.304
            slab(bm, [(c * r1 - s_ * w, s_ * r1 + c * w, 0.18), (c * r1 + s_ * w, s_ * r1 - c * w, 0.18),
                      (c * r1 + s_ * w, s_ * r1 - c * w, 0.26), (c * r1 - s_ * w, s_ * r1 + c * w, 0.26)], r1 - r0)
    part("Glow", holes)

    def flames(bm):
        cyl(bm, 0.27, 0.04, (0, 0, 0.85), seg=18)
        for k in range(5):
            a = k * math.tau / 5 + 0.3
            r = 0.12
            h = 0.13 + 0.05 * (k % 2)
            m = bmesh.ops.create_cone(bm, cap_ends=True, segments=7, radius1=0.11, radius2=0.025, depth=h)
            bmesh.ops.translate(bm, verts=m["verts"], vec=(math.cos(a) * r, math.sin(a) * r, 0.87 + h / 2))
    part("Glow", flames).name = "GlowFlames"

    def grill(bm):
        for k in range(-2, 3):
            beam(bm, (-0.26, k * 0.1, 0.9), (0.26, k * 0.1, 0.9), 0.008)
    part("Metal", grill)
    export("camp_fire_barrel")


def garland():
    """Two poles 6 m apart and a sagging wire between them with bulbs on it (local X along the wire)."""
    span, top = 6.0, 2.7

    def poles(bm):
        for s in (-1, 1):
            beam(bm, (s * span / 2, 0, 0), (s * span / 2, 0, top + 0.1), 0.04)
            box(bm, s * span / 2 - 0.22, s * span / 2 + 0.22, -0.22, 0.22, 0.0, 0.08)  # a weighted foot
    part("Wood", poles)

    def wire_z(x):
        f = (x + span / 2) / span
        return top - 0.45 * math.sin(math.pi * f)

    def wire(bm):
        n = 12
        for i in range(n):
            x0 = -span / 2 + span * i / n
            x1 = -span / 2 + span * (i + 1) / n
            beam(bm, (x0, 0, wire_z(x0)), (x1, 0, wire_z(x1)), 0.008)
    part("Dark", wire)

    def bulbs(bm):
        n = 11
        for i in range(n):
            x = -span / 2 + span * (i + 0.5) / n
            m = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=6, radius=0.045)
            bmesh.ops.translate(bm, verts=m["verts"], vec=(x, 0, wire_z(x) - 0.07))
    part("Glow", bulbs)
    export("camp_garland")


def table():
    """A long table of planks on two trestles and two benches (its long side to -Y)."""
    def wood(bm):
        for k in range(4):
            y = -0.4 + k * 0.2 + 0.01
            box(bm, -1.2, 1.2, y, y + 0.18, 0.74, 0.78)
        for s in (-1, 1):
            beam(bm, (s * 0.95, -0.35, 0.0), (s * 0.95, 0.05, 0.74), 0.03)
            beam(bm, (s * 0.95, 0.35, 0.0), (s * 0.95, -0.05, 0.74), 0.03)
            beam(bm, (s * 0.95, -0.4, 0.72), (s * 0.95, 0.4, 0.72), 0.03)
        for by in (-0.75, 0.75):
            box(bm, -1.1, 1.1, by - 0.13, by + 0.13, 0.42, 0.46)
            for s in (-1, 1):
                box(bm, s * 0.9 - 0.03, s * 0.9 + 0.03, by - 0.12, by + 0.12, 0.0, 0.42)
    part("Wood", wood)

    def things(bm):
        # mugs and a pot on the table
        for x in (-0.7, -0.2, 0.5):
            cyl(bm, 0.045, 0.1, (x, -0.2, 0.83), seg=10)
        cyl(bm, 0.14, 0.18, (0.1, 0.1, 0.87), seg=14)
    part("Metal", things)
    export("camp_table")


def garden():
    """A raised bed of planks with soil and rows of greens, a grow lamp on a post over it."""
    hw, hd = 1.0, 0.45

    def wood(bm):
        for s in (-1, 1):
            box(bm, -hw, hw, s * hd - 0.03, s * hd + 0.03, 0.0, 0.4)
            box(bm, s * hw - 0.03, s * hw + 0.03, -hd, hd, 0.0, 0.4)
        beam(bm, (hw + 0.15, 0, 0), (hw + 0.15, 0, 1.75), 0.035)
        beam(bm, (hw + 0.15, 0, 1.7), (-hw * 0.6, 0, 1.7), 0.02)
    part("Wood", wood)
    part("Soil", lambda bm: box(bm, -hw + 0.03, hw - 0.03, -hd + 0.03, hd - 0.03, 0.0, 0.34))

    def leaves(bm):
        for row in (-0.22, 0.0, 0.22):
            for k in range(6):
                x = -hw + 0.2 + k * 0.32
                h = 0.12 + 0.04 * ((k + int(row * 10)) % 3)
                m = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=0.12)
                bmesh.ops.scale(bm, vec=(1.0, 1.0, h / 0.24), verts=m["verts"])
                bmesh.ops.translate(bm, verts=m["verts"], vec=(x, row, 0.34 + h / 2))
    part("Leaf", leaves)
    part("Glow", lambda bm: box(bm, -hw * 0.6, hw * 0.6, -0.06, 0.06, 1.6, 1.66))
    export("camp_garden")


def plot():
    """An empty plot: stakes at the corners of a 4.6 m square, a striped tape between them, a few bricks and a pallet."""
    h = 2.3

    def stakes(bm):
        for sx in (-1, 1):
            for sy in (-1, 1):
                beam(bm, (sx * h, sy * h, -0.05), (sx * h, sy * h, 0.62), 0.025)
    part("Wood", stakes)

    def tape(bm):
        corners = [(-h, -h), (h, -h), (h, h), (-h, h)]
        for i in range(4):
            (x0, y0), (x1, y1) = corners[i], corners[(i + 1) % 4]
            sag = 0.05
            n = 4
            for k in range(n):
                f0, f1 = k / n, (k + 1) / n
                z0 = 0.55 - sag * math.sin(math.pi * f0)
                z1 = 0.55 - sag * math.sin(math.pi * f1)
                p0 = (x0 + (x1 - x0) * f0, y0 + (y1 - y0) * f0, z0)
                p1 = (x0 + (x1 - x0) * f1, y0 + (y1 - y0) * f1, z1)
                beam(bm, p0, p1, 0.012)
    part("Stripe", tape)

    def pallet(bm):
        for k in range(5):
            x = -0.5 + k * 0.25
            box(bm, x - 0.05, x + 0.05, -0.6, 0.6, 0.1, 0.13)
        for y in (-0.5, 0.0, 0.5):
            box(bm, -0.6, 0.6, y - 0.05, y + 0.05, 0.0, 0.1)
    part("Wood", pallet).name = "WoodPallet"
    part("Concrete", lambda bm: [box(bm, 1.2 + k * 0.24, 1.42 + k * 0.24, 0.9, 1.02, 0.0, 0.07) for k in range(3)])
    export("camp_plot")


def rack():
    """A metal storage rack (2 m long, four shelves)."""
    hw, hd, top = 1.0, 0.3, 1.9

    def frame(bm):
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(bm, sx * hw - 0.03, sx * hw + 0.03, sy * hd - 0.03, sy * hd + 0.03, 0.0, top)
    part("Metal", frame)

    def shelves(bm):
        for z in (0.12, 0.62, 1.12, 1.62):
            box(bm, -hw, hw, -hd, hd, z, z + 0.03)
    part("Rust", shelves)
    export("camp_rack")


def reactor_frame():
    """The reactor's frame: a concrete pad, a steel cage round three cradles where its parts go, cables to a box."""
    def pad(bm):
        box(bm, -1.5, 1.5, -1.3, 1.3, 0.0, 0.15)
    part("Concrete", pad)

    def cage(bm):
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(bm, sx * 1.3 - 0.05, sx * 1.3 + 0.05, sy * 1.1 - 0.05, sy * 1.1 + 0.05, 0.15, 2.3)
        for z in (0.2, 2.25):
            for sy in (-1, 1):
                box(bm, -1.3, 1.3, sy * 1.1 - 0.04, sy * 1.1 + 0.04, z, z + 0.08)
            for sx in (-1, 1):
                box(bm, sx * 1.3 - 0.04, sx * 1.3 + 0.04, -1.1, 1.1, z, z + 0.08)
        for k in range(3):
            x = -0.85 + k * 0.85
            box(bm, x - 0.38, x + 0.38, -0.38, 0.38, 0.15, 0.25)  # a cradle
    part("Metal", cage)

    def cables(bm):
        beam(bm, (1.3, 0.6, 0.3), (1.9, 0.9, 0.05), 0.03)
        beam(bm, (1.3, -0.6, 0.3), (1.9, -0.9, 0.05), 0.03)
        box(bm, 1.7, 2.1, -1.2, 1.2, 0.0, 0.9)
    part("Dark", cables)
    part("Stripe", lambda bm: box(bm, -1.5, 1.5, -1.32, -1.28, 0.15, 0.22))
    export("camp_reactor_frame")


def reactor_part():
    """One of the reactor's parts sitting in its cradle: a heavy square block with a glowing core band."""
    def block(bm):
        box(bm, -0.36, 0.36, -0.36, 0.36, 0.0, 0.62)
    part("Metal", block)
    part("Glow", lambda bm: box(bm, -0.37, 0.37, -0.37, 0.37, 0.28, 0.36))
    part("Dark", lambda bm: [box(bm, x - 0.05, x + 0.05, -0.05, 0.05, 0.62, 0.8) for x in (-0.18, 0.18)])
    export("camp_reactor_part")


if __name__ == "__main__":
    clear()
    for fn in (tent_small, tent_big, canopy, fire_barrel, garland, table, garden, plot, rack, reactor_frame, reactor_part):
        fn()
        print("CAMP", fn.__name__)
    print("DONE")
