"""The traces of living in the bunker (Docs/BunkerCamp.md §3): general room dressing the camp plan scatters — a pallet of
crates under a tarp, jerrycans by a drum, a plain workbench with a vice, a plank shelf with tins and jars, a pinned
pre-war poster (its face blank Paper: the printed picture and any ru/en text come as a texture, never baked).

Run: blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_dressing.py -- <root> [only,names]
"""
import math
import os
import random
import sys

import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_parts as bp  # noqa: E402
import shapes as s  # noqa: E402
from bunker_common import rb  # noqa: E402

TAU = math.tau
rod, sheet = bp.rod, bp.sheet


def bunker_crates():
    """A EUR pallet (1.2 × 0.8) with three wooden crates stacked on it — two side by side, one across them — and an
    olive tarp thrown over the top one and hanging down a side, a rope over it. From 3–5 m: the stepped heap of boxes,
    the slack drape of the tarp, the slatted pallet foot."""
    k = bp.Kit()
    bp.pallet(k, (0, 0, 0))
    z = 0.144
    bp.crate(k, (-0.29, 0.0, z), size=(0.58, 0.76, 0.4))
    bp.crate(k, (0.3, -0.02, z), size=(0.56, 0.72, 0.36), yaw=0.04)
    bp.crate(k, (-0.05, 0.03, z + 0.396), size=(0.7, 0.5, 0.34), yaw=-0.08)   # its end battens sit on the crate body below
    k.add("Wood", rb((0.5, 0.016, 0.09), (-0.3, -0.389, z + 0.22), r=0.003, rot=(0, 0.09, 0)))          # a plank nailed over a split
    k.add("Metal", bp.bolts_hex([(-0.52, -0.398, z + 0.2), (-0.08, -0.398, z + 0.24)], 0.006, 0.004))
    # the tarp: a cloth over the top crate, falling down its back and right side (a subdivided sheet pushed over a box)
    rnd = random.Random(9)
    n = 14
    bm = bmesh.new()
    grid = []
    cz = z + 0.396 + 0.34
    for i in range(n + 1):
        row = []
        for j in range(n + 1):
            u, v = i / n, j / n
            x, y = -0.48 + 0.96 * u, -0.38 + 0.8 * v
            inside = abs(x + 0.05) < 0.39 and abs(y - 0.03) < 0.29
            if inside:
                h = cz + 0.014 + 0.006 * rnd.random()
            else:
                dist = max(abs(x + 0.05) - 0.39, abs(y - 0.03) - 0.29)
                h = max(cz - 0.02 - dist * 5.0, z + 0.405)       # it falls over the edge and lies on the crates below
            row.append(bm.verts.new((x, y, h + 0.01 * rnd.random())))
        grid.append(row)
    for i in range(n):
        for j in range(n):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    bm.normal_update()
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.006)
    k.add("Canvas", bm)
    k.add("Rope", s.tube([(-0.12, -0.27, cz - 0.12), (-0.11, -0.255, cz + 0.012), (-0.08, 0.3, cz + 0.012), (-0.07, 0.315, cz - 0.12)], 0.009,
                         res=1, segments_per=4, smooth=False))
    k.export("bunker_crates")


def bunker_jerrycans():
    """Fuel and water: a rusty 200 l drum with a hand pump in its bung, five 20 l jerrycans round it — three in a row,
    one lying on its side, one on the drum's lid — and a funnel. From 3–5 m: the tall drum and the row of slab-sided
    cans with their three-handle tops."""
    k = bp.Kit()
    bp.drum(k, (0.42, 0.05, 0.0))
    k.add("Metal", rod((0.42 + 0.16, 0.05, 0.88), (0.42 + 0.16, 0.05, 1.12), 0.018, 10))      # the drum pump
    k.add("Metal", rod((0.58, 0.05, 1.08), (0.58, -0.12, 1.14), 0.008, 6))
    k.add("Rubber", s.tube([(0.58, 0.05, 1.0), (0.66, -0.1, 0.9), (0.7, -0.25, 0.5), (0.68, -0.3, 0.1), (0.62, -0.33, 0.025)], 0.01, res=1, segments_per=5))
    for i, (x, yaw) in enumerate(((-0.55, 0.05), (-0.33, -0.04), (-0.11, 0.1))):
        bp.jerrycan(k, (x, 0.08, 0.0), yaw=yaw, name="Metal" if i != 1 else "Rust")
    # one lying on its side in front: built standing, then laid down
    lay = bp.Kit()
    bp.jerrycan(lay, (0, 0, 0))
    for name, bms in lay.parts.items():
        for b in bms:
            s.place(b, rot=(0, math.pi / 2, 0))
            k.add(name, s.place(b, (-0.3, -0.35, 0.091), (0, 0, 0.3)))
    lay.parts = {}
    bp.jerrycan(k, (0.36, 0.05, 0.882), yaw=0.6)
    k.add("Galv", s.lathe([(0.012, 0.0), (0.014, 0.08), (0.09, 0.2), (0.095, 0.21)], seg=16, loc=(0.06, -0.3, 0.0)))   # a funnel, upside up
    k.export("bunker_jerrycans")


def bunker_workbench():
    """A plain workbench (1.6 × 0.65, top 0.9): angle-iron legs and rails, a 25 mm plywood top with a steel strip on the
    front edge, a low shelf; a cast bench vice bolted at the left front corner; clutter that is not items — offcuts of
    angle iron, a coil of wire, a paint tin with a stick, rag, a scatter of bolts, a tin of nails — and a pegboard
    behind with outlines but no tools. From 3–5 m: the long top, the heavy vice at the corner, the heap of scrap."""
    k = bp.Kit()
    bp.bench(k, -0.8, 0.8, 0.0, depth=0.65)
    k.add("Metal", rb((1.64, 0.004, 0.03), (0, -0.342, 0.885), r=0.001))
    # the vice: a base, the fixed and moving jaws, the screw and its tommy bar
    vx, vy, vz = -0.6, -0.27, 0.9
    k.add("Metal", rb((0.16, 0.2, 0.04), (vx, vy + 0.05, vz + 0.02), r=0.01))
    k.add("Metal", rb((0.14, 0.06, 0.1), (vx, vy + 0.1, vz + 0.09), r=0.01))
    k.add("Metal", rb((0.13, 0.08, 0.09), (vx, vy - 0.04, vz + 0.085), r=0.01))
    k.add("Dark", rb((0.14, 0.012, 0.03), (vx, vy + 0.064, vz + 0.125), r=0.002))
    k.add("Dark", rb((0.14, 0.012, 0.03), (vx, vy + 0.0, vz + 0.125), r=0.002))
    k.add("Metal", rod((vx, vy - 0.08, vz + 0.07), (vx, vy - 0.2, vz + 0.07), 0.01, 8))
    k.add("Metal", rod((vx - 0.1, vy - 0.19, vz + 0.07), (vx + 0.1, vy - 0.19, vz + 0.07), 0.006, 6))
    k.add("Metal", bp.bolts_hex([(vx + dx, vy + 0.12, vz + 0.04) for dx in (-0.06, 0.06)], 0.01, 0.01, axis="Z"))
    # clutter on the top
    rnd = random.Random(21)
    for i in range(3):
        k.add("Rust", bp.angle_iron((-0.2 + i * 0.05, -0.1 + i * 0.04, 0.9 + 0.015 + 0.03 * (i == 2)), (0.25 + i * 0.07, 0.05 + i * 0.03, 0.9 + 0.015 + 0.03 * (i == 2)), 0.03))
    from bunker_common import torus
    k.add("Copper", torus(0.07, 0.012, 0.018, (0.45, 0.15, 0.9 + 0.018), seg=16, minor=6))
    k.add("Cans", s.rcyl(0.08, 0.12, (0.62, 0.12, 0.96), seg=16, r=0.006, bevel_seg=1))
    k.add("Wood", rb((0.02, 0.012, 0.3), (0.64, 0.12, 1.05), r=0.003, rot=(0.25, 0.1, 0)))
    k.add("Fabric", s.smooth(rb((0.22, 0.16, 0.03), (0.3, -0.18, 0.915), r=0.01), 1))
    for i in range(9):
        k.add("Metal", bp.bolts_hex([(0.0 + 0.2 * rnd.random(), -0.2 + 0.1 * rnd.random(), 0.905)], 0.008, 0.008, axis="Z"))
    k.add("Galv", s.rcyl(0.05, 0.08, (-0.3, 0.18, 0.94), seg=12, r=0.004, bevel_seg=1))
    # the pegboard behind on two angle uprights
    for x in (-0.76, 0.76):
        k.add("Metal", bp.angle_iron((x, 0.3, 0.9), (x, 0.3, 1.7), 0.03))
    bp.pegboard(k, -0.78, 0.78, 0.315, 1.0, 1.65)
    k.add("Metal", bp.angle_iron((-0.79, 0.3, 1.69), (0.79, 0.3, 1.69), 0.03))
    k.export("bunker_workbench")


def bunker_wall_shelf():
    """A plank shelf on the wall: two 25 mm planks (1.2 × 0.25) on pressed-steel brackets screwed to battens, tins (food
    cans, some labelled, one opened), glass jars with lids, a paint tin and a stack of tins on the lower plank. Hung at
    1.2 and 1.6 m. The wall is at +Y. From 3–5 m: two dark lines of planks dotted with cylinders."""
    k = bp.Kit()
    rnd = random.Random(31)
    for x in (-0.45, 0.45):     # the battens on the wall the brackets are screwed to
        k.add("Wood", rb((0.05, 0.018, 0.62), (x, 0.006, 1.32), r=0.003))
    for z in (1.2, 1.6):
        k.add("Wood", rb((1.2, 0.25, 0.025), (0, -0.125, z), r=0.004, seg=2))
        for x in (-0.45, 0.45):
            k.add("Metal", rb((0.03, 0.006, 0.2), (x, -0.003, z - 0.11), r=0.002))
            k.add("Metal", rb((0.03, 0.2, 0.006), (x, -0.1, z - 0.016), r=0.002))
            k.add("Metal", rod((x, -0.006, z - 0.18), (x, -0.18, z - 0.02), 0.005, 6))
        x = -0.52
        while x < 0.52:
            kind = rnd.random()
            if kind < 0.3:
                jr, jh = rnd.choice(((0.045, 0.14), (0.035, 0.1), (0.055, 0.17), (0.04, 0.2)))
                k.add("Glass", s.lathe([(0.0, 0.0), (jr, 0.0), (jr + 0.002, jh * 0.85), (jr * 0.78, jh), (0.0, jh)], seg=12, loc=(x, -0.13, z + 0.0125)))
                k.add("Metal", s.rcyl(jr * 0.82, 0.02, (x, -0.13, z + 0.0125 + jh + 0.008), seg=12, r=0.003, bevel_seg=1))
                x += 2 * jr + 0.03 + 0.03 * rnd.random()
            else:
                h = rnd.choice((0.1, 0.11, 0.16))
                rr = rnd.choice((0.033, 0.04, 0.05))
                k.add("Cans", s.rcyl(rr, h, (x, -0.12 + 0.04 * rnd.random(), z + 0.0125 + h / 2), seg=12, r=0.003, bevel_seg=1,
                                     rot=(0, 0.0 if rnd.random() > 0.15 else 0.08, 0)))
                if kind > 0.85 and z < 1.5:
                    k.add("Cans", s.rcyl(0.04, h, (x, -0.12, z + 0.0125 + h * 1.5 + 0.001), seg=12, r=0.003, bevel_seg=1))
                x += 0.08 + 0.05 * rnd.random()
    k.export("bunker_wall_shelf")


def bunker_poster():
    """A pre-war poster pinned to the wall: a sheet 0.5 × 0.7 slightly wavy, its corners curling away from the wall, four
    drawing pins; the face is plain Paper for the printed texture (the picture and any ru/en text come as a texture).
    The wall at +Y, the face toward −Y, the bottom edge 1.2 m up. From 3–5 m: a pale rectangle with lifted corners."""
    k = bp.Kit()
    W, H, z0 = 0.5, 0.7, 1.2
    nx, nz = 10, 14
    bm = bmesh.new()
    grid = []
    for i in range(nx + 1):
        row = []
        for j in range(nz + 1):
            u, v = i / nx, j / nz
            x, z = -W / 2 + W * u, z0 + H * v
            cu, cv = abs(u - 0.5) * 2, abs(v - 0.5) * 2
            curl = max(0.0, cu - 0.75) * max(0.0, cv - 0.75) * 16 * 0.03       # the corners lift off the wall
            wave = 0.002 * math.sin(u * 7 + v * 3)
            row.append(bm.verts.new((x, -0.002 - curl - wave, z)))
        grid.append(row)
    for i in range(nx):
        for j in range(nz):
            bm.faces.new((grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j]))
    bm.normal_update()
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.004)
    k.add("Paper", bm)
    for sx in (-1, 1):       # pins a little in from the corners (the corners themselves curl)
        for zz in (z0 + 0.06, z0 + H - 0.06):
            k.add("Metal", s.rcyl(0.007, 0.004, (sx * (W / 2 - 0.06), -0.004, zz), axis="Y", seg=8, r=0.001, bevel_seg=1))
    k.export("bunker_poster")


MODELS = [bunker_crates, bunker_jerrycans, bunker_workbench, bunker_wall_shelf, bunker_poster]

if __name__ == "__main__":
    bp.run(MODELS)
