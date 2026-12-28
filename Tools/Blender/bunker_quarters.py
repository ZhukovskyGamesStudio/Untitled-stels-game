"""The bunker's quarters (Docs/BunkerCamp.md §4.3): where the team and the rescued personnel sleep — a camp bed at
level 0, then double bunks the team built from scaffold tube and pallets, a curtain on a wire, a pre-war locker, an oil
heater, an old TV on a crate. Bedding and frames only: nothing that looks like an item is baked; people are the game's
own human characters, so every bed leaves room to sit on its edge.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_quarters.py -- <root> [only,names]
      (FBX into <root>/Sewer/Bunker/; bunker_parts.py holds the shared kit and the part-name contract)

Orientation: origin on the floor in the middle of the piece, front at Blender -Y, the wall behind at +Y. A bunk stands
with its long side to the wall (head end at -X), so the front long side is free to sit on; the curtain add-on shares
the bunk's origin.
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

TUBE = bp.TUBE

# --------------------------------------------------------------------------- the bunk's geometry (the curtain fits it)
BX = 1.03          # uprights at x = ±BX (the deck is 2.0 long)
BY = 0.50          # uprights at y = ±BY (the deck is 0.95 wide)
LOW = 0.35         # the lower deck's top (a pallet on transoms)
UP = 1.35          # the upper deck's top (pallet boards straight on the ledgers: headroom to sit below)
RAIL = 1.68        # the upper bed's guard rail
POST = 1.95        # the uprights' tops


# --------------------------------------------------------------------------- cloth and soft things

def cloth(nu, nv, fn, t=0.008):
    """A sheet of cloth from a parametric surface fn(u, v) -> (x, y, z), u, v in 0..1, solidified to thickness t."""
    bm = bmesh.new()
    grid = [[bm.verts.new(fn(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]
    for i in range(nu):
        for j in range(nv):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=t)
    return bm


def draped(x0, x1, top, half, hang_f, hang_b, edge_r=0.05, seed=0, folds=0.012, lift=0.0):
    """A blanket lying on a bed and falling over both long edges: x0..x1 along the bed, its flat top at `top` over
    |y| < half, wrapping round the mattress edge (radius edge_r) and hanging hang_f at the front (-Y), hang_b at the
    back. Loose folds grow toward the hem; `lift` rucks the top up a little."""
    rnd = random.Random(seed)
    ph = [rnd.uniform(0, 6.3) for _ in range(4)]
    span_f = half + edge_r * math.pi / 2 + hang_f
    span_b = half + edge_r * math.pi / 2 + hang_b
    L = x1 - x0

    def fn(u, v):
        x = x0 + L * u
        w = -span_f + (span_f + span_b) * v          # the cloth's own coordinate across, 0 at the bed's middle
        side = -1 if w < 0 else 1
        a = abs(w)
        ruck = lift * (0.5 + 0.5 * math.sin(4.3 * u * L + ph[0]) * math.cos(2.1 * w / half + ph[1])) * max(0.0, 1 - (a / half) ** 4) if half > 0 else 0
        if a <= half:
            y, z = w, top + ruck + 0.004 * math.sin(11 * u + ph[1]) * math.cos(5 * v)
            return (x, y, z)
        d = a - half
        arc = edge_r * math.pi / 2
        if d < arc:
            th = d / edge_r
            y, z = half + edge_r * math.sin(th), top - edge_r + edge_r * math.cos(th)
            return (x, side * y, z)
        h = d - arc
        f = folds * min(1.0, h / 0.1) * (math.sin(TAU_ * 1.6 * u * L + ph[2]) + 0.5 * math.sin(TAU_ * 3.7 * u * L + ph[3]))
        hem = 1.0 + 0.35 * math.sin(TAU_ * 0.9 * u * L + ph[3])          # an uneven hem
        return (x, side * (half + edge_r + abs(f) + 0.02 * h), top - edge_r - h * hem)
    return cloth(max(6, int(L / 0.14)), 6, fn, t=0.012)


TAU_ = 2 * math.pi


def subdivided_box(size, loc, r, cuts=(4, 2, 1), seg=3):
    """A rounded box cut by planes, so it can be bent and dented."""
    bm = s.rbox(size, (0, 0, 0), r=r, seg=seg)
    for axis, n in enumerate(cuts):
        no = Vector((0, 0, 0))
        no[axis] = 1.0
        for k in range(1, n + 1):
            co = Vector((0, 0, 0))
            co[axis] = -size[axis] / 2 + size[axis] * k / (n + 1)
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
    return s.place(bm, loc)


def mattress(k, x0, x1, half, z0, thick=0.12, name="Canvas", sag=0.018, seed=0):
    """A foam mattress in a ticking cover: rounded edges, a piped seam round its middle, the middle sagging under use."""
    L = x1 - x0
    bm = subdivided_box((L, 2 * half, thick), ((x0 + x1) / 2, 0, z0 + thick / 2), r=0.035, cuts=(2, 1, 0), seg=2)
    rnd = random.Random(seed)
    for v in bm.verts:
        if v.co.z > z0 + thick * 0.6:
            u, w = (v.co.x - (x0 + x1) / 2) / (L / 2), v.co.y / half
            v.co.z -= sag * max(0.0, 1 - u * u) * max(0.0, 1 - w * w) + 0.003 * rnd.random()
    k.add(name, bm)


def pillow(k, loc, yaw=0.0, size=(0.4, 0.6, 0.13), name="Canvas", squash=0.0):
    """A pillow lying across the bed: a lofted cushion with its corners pinched thin, dented where a head lay."""
    lx, ly, lz = size
    rings = [(-ly / 2, lx * 0.40, lz * 0.12, 2.6), (-ly * 0.42, lx * 0.47, lz * 0.34, 2.4),
             (-ly * 0.25, lx * 0.5, lz * 0.47, 2.2), (0.0, lx * 0.5, lz * 0.5 * (1 - squash), 2.2),
             (ly * 0.25, lx * 0.5, lz * 0.47, 2.2), (ly * 0.42, lx * 0.47, lz * 0.34, 2.4),
             (ly / 2, lx * 0.40, lz * 0.12, 2.6)]
    bm = s.loft(rings, seg=6, axis="Y")
    s.place(bm, (0, 0, 0), (0, 0, 0))
    k.add(name, s.place(bm, (loc[0], loc[1], loc[2] + lz * 0.42), (0.0, 0.0, yaw)))



def coupler(loc, axis="Z", bolt="-Y"):
    """A scaffold swivel coupler, light: the clamp sleeve round the tube and its T-bolt."""
    x, y, z = loc
    off = {"-Y": (0, -TUBE - 0.018, 0), "-X": (-TUBE - 0.018, 0, 0), "Z": (0, 0, TUBE + 0.018)}[bolt]
    return [s.rcyl(TUBE + 0.01, 0.065, loc, axis=axis, seg=8, r=0.0),
            s.rcyl(0.009, 0.04, (x + off[0], y + off[1], z + off[2]), axis={"-Y": "Y", "-X": "X", "Z": "Z"}[bolt], seg=6, r=0.0)]


# --------------------------------------------------------------------------- 1. the camp bed (level 0)

def bunker_cot():
    """A folding camp bed, the first bed in the dark quarters (level 0).

    The real thing: a military cot 1.90 x 0.68 m, 0.42 m high — two steel side rails (25 mm tube) carrying a canvas bed
    slung between them, the canvas wrapped round each rail in a sewn sleeve; three folding X legs across its width (at
    both ends and the middle), each pair pivoting on a bolt, their feet joined by a bottom bar with rubber caps; the
    tensioning end bars. On it a sleeping bag spread from the head and still rolled up at the foot (strapped), a flat
    pillow; beside it a crate stood on end as a bedside table with a candle stub on a tin lid.
    Reads from 3–5 m: the low long slung shape with the dark X legs under it, the fat roll of the bag at the foot end,
    the crate box at its head.
    """
    k = bp.Kit()
    L, W, H = 1.90, 0.68, 0.42
    rail = 0.0125
    hw = W / 2 - 0.02
    for sx in (-1, 1):   # side rails along X (the long side to the wall)
        k.add("Metal", bp.rod((-L / 2, sx * hw, H), (L / 2, sx * hw, H), rail, 10))
    for sx in (-1, 1):
        for y in (-hw, hw):
            k.add("Dark", s.rcyl(rail + 0.002, 0.025, (sx * (L / 2 + 0.01), y, H), axis="X", seg=10, r=0.004, bevel_seg=1))
    # the end bars that tension the canvas, bowed down a little below the rails
    for sx in (-1, 1):
        x = sx * (L / 2 - 0.04)
        k.add("Metal", s.tube([(x, -hw, H - 0.005), (x + sx * 0.03, 0, H - 0.03), (x, hw, H - 0.005)], 0.009, res=1, segments_per=4))
    # the canvas: slung between the rails, sagging in the middle, its sleeves round the rails
    sag = 0.075

    def dip(x, y):
        """How far the canvas hangs below the rails at (x, y): deepest mid-way, held up by the end bars."""
        u = (x + L / 2 - 0.06) / (L - 0.12)
        w = y / hw
        end = min(1.0, max(0.0, min(u, 1 - u)) / 0.15)
        return sag * max(0.0, 1 - w * w) * end * (0.85 + 0.15 * math.sin(math.pi * u))

    def canvas(u, v):
        x = -L / 2 + 0.06 + (L - 0.12) * u
        y = -hw + 2 * hw * v
        return (x, y, H + rail * 0.4 - dip(x, y))
    k.add("Canvas", cloth(14, 8, canvas, t=0.004))
    for y in (-hw, hw):
        k.add("Canvas", bp.rod((-L / 2 + 0.06, y, H), (L / 2 - 0.06, y, H), rail + 0.004, 10))
    # three X leg pairs across the width; a pivot bolt in the middle; a foot bar under each pair
    for x in (-L / 2 + 0.1, 0.0, L / 2 - 0.1):
        for sy in (-1, 1):
            k.add("Metal", bp.rod((x + 0.012 * sy, sy * hw, H + 0.005), (x + 0.012 * sy, -sy * (hw - 0.03), 0.02), 0.009, 8))
        k.add("Dark", s.rcyl(0.014, 0.05, (x, 0, H * 0.5 + 0.012), axis="X", seg=8, r=0.003, bevel_seg=1))
        for sy in (-1, 1):
            k.add("Rubber", s.rcyl(0.016, 0.03, (x + 0.012 * sy, -sy * (hw - 0.03), 0.015), seg=8, r=0.004, bevel_seg=1))
    # the sleeping bag: spread from the head end, the foot third still rolled into a strapped roll
    top = H + 0.012
    roll_x = 0.5
    bx0, bx1 = -L / 2 + 0.08, roll_x - 0.04
    bag = subdivided_box((bx1 - bx0, 2 * hw - 0.08, 0.06), ((bx0 + bx1) / 2, 0, top + 0.016), r=0.025, cuts=(0, 2, 0), seg=2)
    for i in range(4):   # the quilting seams across the bag
        s.groove(bag, "X", bx0 + 0.2 + i * (bx1 - bx0 - 0.3) / 3, width=0.014, depth=0.01)
    for v in bag.verts:   # lying in the canvas's dip, lumpy along its length
        v.co.z -= dip(v.co.x, v.co.y * 0.9) + 0.012 * max(0.0, 1 - (v.co.y / hw) ** 2) * (0.5 + 0.5 * math.sin(3.0 * (v.co.x - bx0)))
    k.add("Fabric", bag)
    # the top flap folded back at the head corner
    k.add("Fabric", s.rbox((0.34, 0.3, 0.025), (-L / 2 + 0.42, -hw + 0.2, top + 0.035 - dip(-L / 2 + 0.42, -hw + 0.2)), r=0.012, seg=2, rot=(0.0, 0.03, 0.55)))
    k.add("Fabric", s.place(s.rcyl(0.11, 2 * hw - 0.06, (0, 0, 0), axis="Y", seg=16, r=0.04, bevel_seg=2), (roll_x, 0, top + 0.085 - 0.75 * sag), (0, 0, 0), (1, 1, 0.82)))
    for y in (-0.18, 0.18):   # two webbing straps round the roll
        k.add("Dark", s.place(s.rcyl(0.114, 0.035, (0, 0, 0), axis="Y", seg=16, r=0.006, bevel_seg=1), (roll_x, y, top + 0.085 - 0.75 * sag), (0, 0, 0), (1, 1, 0.83)))
        k.add("Metal", s.rbox((0.03, 0.04, 0.03), (roll_x - 0.11, y, top + 0.11 - 0.75 * sag), r=0.005, seg=1))
    pillow(k, (-L / 2 + 0.26, 0.0, top + 0.02 - 0.8 * dip(-L / 2 + 0.26, 0.0)), yaw=0.08, size=(0.32, 0.5, 0.1), squash=0.3)
    # the crate stood on end at the head, a candle stub on a tin lid
    cx, cy = -L / 2 - 0.32, 0.12
    crate_upright(k, (cx, cy, 0.0), (0.42, 0.34, 0.48), yaw=0.06)
    zt = 0.48
    k.add("Metal", s.rcyl(0.055, 0.008, (cx + 0.05, cy - 0.03, zt + 0.003), seg=16, r=0.002))
    k.add("Paper", s.lathe([(0.0, 0.0), (0.016, 0.0), (0.0165, 0.035), (0.014, 0.045), (0.0, 0.043)], seg=12, loc=(cx + 0.05, cy - 0.03, zt + 0.006)))
    k.add("Paper", s.ball(0.009, (cx + 0.066, cy - 0.03, zt + 0.012), seg=8, scale=(1, 1.4, 1.3)))   # a wax drip
    k.add("Dark", bp.rod((cx + 0.05, cy - 0.03, zt + 0.045), (cx + 0.052, cy - 0.03, zt + 0.058), 0.0018, 4))
    k.export("bunker_cot")


def crate_upright(k, loc, size, yaw=0.0):
    """A plank crate stood on end: four corner battens, planks with dark gaps on every side, a lid of boards."""
    x, y, z = loc
    w, d, h = size
    c, sn = math.cos(yaw), math.sin(yaw)

    def P(lx, ly, lz):
        return (x + lx * c - ly * sn, y + lx * sn + ly * c, z + lz)
    k.add("Dark", s.rbox((w - 0.03, d - 0.03, h - 0.02), P(0, 0, h / 2), r=0.004, seg=1, rot=(0, 0, yaw)))   # the dark inside
    n = 3
    ph = (h - 0.01) / n
    for i in range(n):
        zc = 0.005 + ph * (i + 0.5)
        for side in (-1, 1):
            k.add("Wood", s.rbox((w - 0.012, 0.016, ph - 0.012), P(0, side * (d / 2 - 0.008), zc), r=0.003, seg=1, rot=(0, 0, yaw)))
            k.add("Wood", s.rbox((0.016, d - 0.012, ph - 0.012), P(side * (w / 2 - 0.008), 0, zc), r=0.003, seg=1, rot=(0, 0, yaw)))
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.add("Wood", s.rbox((0.035, 0.035, h - 0.004), P(sx * (w / 2 - 0.01), sy * (d / 2 - 0.01), h / 2), r=0.004, seg=1, rot=(0, 0, yaw)))
    for i in range(3):
        k.add("Wood", s.rbox((w + 0.004, (d - 0.02) / 3 - 0.008, 0.018), P(0, -d / 2 + 0.01 + (i + 0.5) * (d - 0.02) / 3, h - 0.005), r=0.003, seg=1, rot=(0, 0, yaw)))


# --------------------------------------------------------------------------- 2. the double bunk

def bunk_frame(k):
    """Four scaffold uprights, ledgers along the length, transoms under the lower deck, a guard rail round the upper bed;
    couplers at the joints, base plates, end caps."""
    for x in (-BX, BX):
        for y in (-BY, BY):
            k.add("Galv", bp.rod((x, y, 0.01), (x, y, POST), TUBE, 8))
            k.add("Metal", s.rbox((0.15, 0.15, 0.008), (x, y, 0.004), r=0.0, seg=1))
            k.add("Dark", s.rcyl(TUBE + 0.003, 0.016, (x, y, POST - 0.004), seg=8, r=0.0))
    zl_low = LOW - 0.144 - 0.048 - TUBE       # lower ledgers (under the transoms that carry the pallets)
    zl_up = UP - 0.022 - TUBE + 0.002         # upper ledgers (the pallet boards lie on them)
    for z in (zl_low, zl_up, RAIL):
        for y in (-BY, BY):
            tilt = 0.006 if (z == RAIL and y > 0) else 0.0          # (one rail clamped a little off level)
            k.add("Galv", bp.rod((-BX - 0.07, y, z - tilt), (BX + 0.07, y, z + tilt), TUBE, 8))
            for x in (-BX, BX):
                k.add("Metal", coupler((x, y, z), "Z", "-Y") if y < 0 else s.rcyl(TUBE + 0.01, 0.065, (x, y, z), seg=8, r=0.0))
    zt = zl_low + 2 * TUBE - 0.002
    for x in (-BX + 0.05, 0.0, BX - 0.05):    # transoms on the lower ledgers
        k.add("Galv", bp.rod((x, -BY - 0.07, zt), (x, BY + 0.07, zt), TUBE, 8))
        for y in (-BY, BY):
            k.add("Metal", s.rbox((0.075, 0.075, 0.05), (x, y, zl_low + TUBE), r=0.0, seg=1))   # a right-angle coupler
    for x in (-BX, BX):                        # the end rails of the upper bed: salvaged square tube, bolted on
        k.add("Metal", s.rbox((0.04, 2 * BY + 0.14, 0.04), (x, 0, RAIL + TUBE + 0.018), r=0.003, seg=1))
    # a timber batten screwed across the back (the wall side) against racking
    d = Vector((2 * BX - 0.04, 0, zl_up - zl_low - 0.12))
    k.add("Wood", s.rbox((d.length + 0.1, 0.03, 0.07), (0, BY + TUBE + 0.016, (zl_low + zl_up) / 2), r=0.004, seg=1,
                         rot=(0, -math.atan2(d.z, d.x), 0)))
    k.add("Metal", bp.bolts_hex([(x, BY + TUBE + 0.034, z) for x, z in ((-BX, zl_low + 0.06), (BX, zl_up - 0.06))], axis="Y"))
    return zl_low, zl_up


def pallet_boards(k, x0, x1, z_top, length=1.07):
    """A pallet's deck with its blocks knocked off: five boards across the bed lying on the ledgers, three stringer
    boards nailed under them along the bed (the bunk's upper deck: it keeps the headroom below)."""
    w = x1 - x0
    for i in range(5):
        bw = 0.145 if i in (0, 4) else 0.1
        x = x0 + bw / 2 + (w - bw) * i / 4 if i not in (0, 4) else (x0 + bw / 2 if i == 0 else x1 - bw / 2)
        k.add("Wood", s.rbox((bw - 0.004, length, 0.022), (x, 0, z_top - 0.011), r=0.003, seg=1))
    for y in (-0.36, 0.0, 0.36):
        k.add("Wood", s.rbox((w - 0.01, 0.1, 0.022), ((x0 + x1) / 2, y, z_top - 0.022 - 0.009), r=0.003, seg=1))


def bed(k, z_deck, seed, lower):
    """A bed on its deck: a mattress, a blanket thrown over the foot two thirds, a pillow at the head end (-X)."""
    mattress(k, -0.95, 0.95, 0.42, z_deck, seed=seed)
    top = z_deck + 0.12 - 0.006
    k.add("Fabric", draped(-0.5 + 0.08 * seed, 0.97, top + 0.004, 0.42, 0.13 if lower else 0.1, 0.05, edge_r=0.04,
                           seed=seed, folds=0.03, lift=0.045))
    # the blanket's turned-back edge: a soft roll across the bed
    xr = -0.5 + 0.08 * seed
    k.add("Fabric", s.tube([(xr - 0.02, -0.44, top), (xr - 0.04, -0.15, top + 0.025), (xr - 0.01, 0.15, top + 0.02), (xr - 0.03, 0.44, top)],
                           0.022, res=1, segments_per=4))
    pillow(k, (-0.72, 0.02 * (1 - 2 * seed), top - 0.004), yaw=0.1 * (1 - 2 * seed), squash=0.35 if lower else 0.1)


def bunker_bunk():
    """A double bunk the team built from scaffold tube and pallets (level 1; more of them at levels 2 and 3).

    The real thing: four 48.3 mm galvanised scaffold uprights on base plates, ledgers along the 2.0 m length clamped with
    swivel couplers, putlog transoms under the lower deck; the lower bed is two EUR pallets on the transoms (deck top
    0.35 m), the upper one pallet boards with their blocks knocked off laid straight on the ledgers (deck top 1.35 m) so
    a person can sit on the lower edge; a guard rail round the upper bed (its end rails salvaged square tube, one rail clamped a little off level), a timber batten screwed diagonally across the back against racking. On each deck a
    0.12 m foam mattress, a blanket thrown over, a pillow at the head end. A ladder of tube hooks over the front rail at
    the foot end; a clamp lamp on the head-end post lights the lower pillow, its cable zip-tied down the post.
    Reads from 3–5 m: the two-storey tube cage, the pallet slats and blocks under the lower mattress, the slumped
    blankets, the ladder leaning at the front right, the warm point of the lamp at the head.
    """
    k = bp.Kit()
    zl_low, zl_up = bunk_frame(k)
    zt = zl_low + 2 * TUBE - 0.002 + TUBE      # the transoms' top
    for x in (-0.5, 0.5):                      # the lower deck: two pallets, blocks and all
        bp.pallet(k, (x * 1.01, 0, zt - 0.003), w=0.95, d=0.98, yaw=math.pi / 2)
    pallet_boards(k, -1.0, 1.0, UP)
    bed(k, LOW, 0, True)
    bed(k, UP, 1, False)
    # the ladder: two tube rails from the floor, hooked over the front guard rail; rungs every 0.28 m
    lx = (0.3, 0.62)
    yb, yt = -BY - 0.30, -BY - TUBE - 0.03
    for x in lx:
        k.add("Galv", s.tube([(x, yb, 0.02), (x, yt, RAIL - 0.05), (x, yt + 0.005, RAIL + 0.05),
                              (x, -BY, RAIL + 0.075), (x, -BY + 0.04, RAIL + 0.02)], 0.017, res=1, smooth=False))
        k.add("Rubber", s.rcyl(0.022, 0.03, (x, yb, 0.015), seg=8, r=0.0))
    for i in range(1, 6):
        f = i * 0.28 / (RAIL - 0.05)
        y = yb + (yt - yb) * f
        k.add("Galv", bp.rod((lx[0] - 0.012, y, i * 0.28), (lx[1] + 0.012, y, i * 0.28), 0.013, 6))
    # the clamp lamp on the head-end back post, lighting the lower pillow; its cable down the post
    base = (-BX + 0.035, BY - 0.02, 1.02)
    bp.clamp_lamp(k, base, (-0.78, 0.22, 1.12))
    k.add("Rubber", s.tube([(base[0], base[1], base[2] - 0.03), (-BX + 0.03, BY + 0.03, 0.8), (-BX + 0.03, BY + 0.03, 0.3),
                            (-BX - 0.05, BY + 0.1, 0.01)], 0.004, res=1, segments_per=3))
    k.add("Dark", [s.rcyl(TUBE + 0.006, 0.008, (-BX, BY, z), seg=8, r=0.0) for z in (0.45, 0.75)])   # zip ties
    k.export("bunker_bunk")


# --------------------------------------------------------------------------- 3. the curtain add-on

def gathered(x, y, z0, z1, wide=0.13, deep=0.065, folds=9, tie=None, seed=0):
    """A curtain drawn back and bunched: a vertical column of cloth whose section is a wavy lens (the pleats), widest
    at the hem, pinched where a tie holds it, gathered tight at the top under its rings."""
    rnd = random.Random(seed)
    ph = rnd.uniform(0, 6.3)
    n_z, seg = 9, 20
    bm = bmesh.new()
    rings = []
    for i in range(n_z + 1):
        t = i / n_z
        z = z1 - (z1 - z0) * t
        k_w = 0.55 + 0.45 * t ** 0.8                      # gathered at the top, fuller toward the hem
        if tie is not None:
            d = abs(z - tie) / 0.18
            k_w *= 0.55 + 0.45 * min(1.0, d)            # pinched at the tie-back
        swing = 0.02 * t * t * math.sin(ph + 2.1 * t)
        ring = []
        for j in range(seg):
            a = TAU_ * j / seg
            r = 1 + (0.22 + 0.1 * t) * math.sin(folds * a + ph + 1.3 * t)
            ring.append(bm.verts.new((x + swing + wide * k_w * r * math.cos(a), y + deep * k_w * r * math.sin(a), z)))
        rings.append(ring)
    for lo, hi in zip(rings, rings[1:]):
        for j in range(seg):
            bm.faces.new((lo[j], lo[(j + 1) % seg], hi[(j + 1) % seg], hi[j]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def bunker_bunk_curtain():
    """An add-on for bunker_bunk (level 2): a privacy curtain on a wire along the bunk's front, drawn back to the posts.

    The real thing: a steel wire 3 mm clamped to the front uprights at 1.92 m with wire-rope clips and a turnbuckle, the
    curtain (a blanket or a piece of tarp fabric) hung on steel rings, now drawn back: the cloth gathered into a column
    at each end, tied back at the waist with a strip of cloth, its hem just off the floor. Same origin as the bunk.
    Reads from 3–5 m: two soft vertical bunches at the bunk's front corners, the thin line of the wire between them.
    """
    k = bp.Kit()
    zw = POST - 0.035
    yw = -BY - 0.11                       # held in front of the frame (clear of the ledgers and couplers)
    k.add("Metal", bp.rod((-BX - 0.02, yw, zw), (BX + 0.02, yw, zw), 0.0025, 6))
    for sx in (-1, 1):   # a stand-off arm clamped to each front post, the wire's eye at its end
        k.add("Galv", bp.rod((sx * BX, -BY - 0.02, zw), (sx * BX, yw - 0.02, zw), 0.012, 8))
        k.add("Metal", s.rcyl(TUBE + 0.008, 0.05, (sx * BX, -BY, zw), seg=10, r=0.003, bevel_seg=1))
        k.add("Metal", s.rcyl(0.016, 0.006, (sx * BX, yw, zw), axis="X", seg=8, r=0.0))
        k.add("Metal", s.rbox((0.03, 0.016, 0.022), (sx * (BX - 0.05), yw, zw), r=0.004, seg=1))   # a wire-rope clip
    k.add("Metal", s.rcyl(0.008, 0.11, (BX - 0.16, yw, zw), axis="X", seg=8, r=0.003, bevel_seg=1))   # the turnbuckle
    for sx, seed in ((-1, 1), (1, 2)):
        xc = sx * (BX - 0.17)
        k.add("Fabric", gathered(xc, yw, 0.16, zw - 0.02, tie=1.02, seed=seed))
        k.add("Metal", [s.rcyl(0.016, 0.005, (xc + d, yw, zw), axis="X", seg=8, r=0.0) for d in (-0.075, -0.025, 0.025, 0.075)])
        # the tie-back: a strip of cloth round the bunch at its waist, knotted to the post
        k.add("Canvas", s.place(s.rcyl(1.0, 0.035, (0, 0, 0), seg=14, r=0.0), (xc, yw, 1.02), (0, 0, 0), (0.072, 0.042, 1.0)))
        k.add("Canvas", s.tube([(xc + sx * 0.06, yw + 0.01, 1.02), (sx * (BX - 0.06), -BY - 0.06, 1.0), (sx * (BX - 0.02), -BY - 0.02, 0.99)],
                               0.01, res=1, segments_per=3))
    k.export("bunker_bunk_curtain")


# --------------------------------------------------------------------------- 4. the locker

def dented_panel(size, loc, dents, crown=0.002, r=0.006, cuts=(4, 0, 8), face=-1, creases=(), bend=0.0):
    """A sheet-steel panel (size x, y, z; thin in y) with its folded edges, a slight crown and dents pushed into its
    face (face=-1: the face at -Y). dents: (u, w, radius, depth) in panel coordinates (-1..1). creases: (x, z, angle,
    depth) — a sharp fold line through (x, z) in metres from the middle, pushed in. bend: the bottom corner at -X
    kicked out of line (metres at the corner): the whole panel bends there, not only its face."""
    bm = subdivided_box(size, (0, 0, 0), r=r, cuts=cuts, seg=2)
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
    for cx, cz, ang, cd in creases:
        no = Vector((math.cos(ang), 0, math.sin(ang)))
        co = Vector((cx, 0, cz))
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
        for v in bm.verts:
            d = abs((v.co - co).dot(no))
            if v.co.y * face > hy - r - 1e-5 and abs(v.co.x) < hx - r and abs(v.co.z) < hz - r:
                v.co.y -= face * cd * max(0.0, 1 - d / 0.05) ** 2
    if bend:
        for v in bm.verts:
            fx = max(0.0, (-v.co.x - (hx - 0.16)) / 0.16)
            fz = max(0.0, (-v.co.z - (hz - 0.35)) / 0.35)
            v.co.y += face * bend * (fx * fz) ** 1.5
    for v in bm.verts:
        if v.co.y * face > hy - r - 1e-5:
            u, w = v.co.x / hx, v.co.z / hz
            v.co.y += face * crown * (1 - min(1, u * u)) * (1 - min(1, w * w))
            for du, dw, dr, dd in dents:
                q = ((u - du) * hx) ** 2 + ((w - dw) * hz) ** 2
                v.co.y -= face * dd * math.exp(-q / (dr * dr))
    return s.place(bm, loc)


def bunker_locker():
    """A pre-war steel locker the team dragged down to the quarters (level 1; three at level 3).

    The real thing: a single-door staff locker 0.6 x 0.5 x 1.8 m of 0.8 mm sheet steel, powder-coated, on a recessed
    plinth; the door with folded edges, pressed louvre slots top and bottom, a card holder, a lever handle with its
    escutcheon, three hinge knuckles at the side; inside a hat shelf and a coat-hook rail. Kicked and dented; inside the
    door the owner taped photos and notes. The door opens (BodyDoor0, hinged at Blender +X — Unity mirrors —, the
    handle AccentHandleDoor0 at -X); the photos and tape ride on it (PaperDoor0, TapeDoor0).
    Reads from 3–5 m: the tall pale box with its dark gap round the door, the louvre stripes, the bright handle, the
    dents catching the light, the dark plinth.
    """
    k = bp.Kit()
    W, D, H = 0.6, 0.5, 1.8
    front, face = -D / 2 + 0.02, -D / 2       # the carcass's front edge, the door's face
    base = 0.08
    body = s.cupboard(-W / 2, W / 2, front, D / 2, base - 0.01, H, t=0.018, shelves=(H - 0.33,), r=0.004)
    body.append(s.rbox((W + 0.006, D + 0.004, 0.025), (0, 0.002, H - 0.008), r=0.008, seg=2))       # the top's folded lip
    # dents in the left side (the side away from the hinge)
    body.append(s.place(dented_side(D - 0.03, H - base - 0.04), (-W / 2 - 0.001, 0.01, (base + H) / 2)))
    body += [s.rcyl(0.011, 0.07, (W / 2 - 0.002, front - 0.01, z), seg=10, r=0.002, bevel_seg=1) for z in (0.35, 1.0, 1.62)]
    body.append(s.rbox((W - 0.04, 0.012, 0.012), (0, D / 2 - 0.05, H - 0.42), r=0.003))                # the hook rail
    body += [s.tube([(x, D / 2 - 0.05, H - 0.42), (x, D / 2 - 0.1, H - 0.43), (x, D / 2 - 0.12, H - 0.39)], 0.004, res=1, segments_per=3)
             for x in (-0.15, 0.0, 0.15)]
    k.add("Body", body)
    k.add("Dark", s.rbox((W - 0.06, D - 0.08, base), (0, 0.02, base / 2), r=0.004))
    # the door: a crowned, dented panel; louvres pressed top and bottom; a card holder
    dw, dz0, dz1 = W - 0.012, base + 0.004, H - 0.02
    door = [dented_panel((dw, front - face, dz1 - dz0), (0, (front + face) / 2, (dz0 + dz1) / 2),
                         [(0.35, -0.42, 0.08, 0.013), (-0.1, -0.68, 0.055, 0.009), (0.5, 0.2, 0.04, 0.006)],
                         crown=0.0025, r=0.005, cuts=(6, 0, 14), creases=((0.06, -0.25, 0.9, 0.012), (-0.12, 0.3, -0.35, 0.007)), bend=0.035)]
    for zc, n in ((H - 0.22, 6), (0.32, 5)):
        for i in range(n):
            door.append(s.rbox((0.3, 0.01, 0.012), (0, face - 0.0015, zc - i * 0.03), r=0.004, seg=1, rot=(math.radians(-25), 0, 0)))
    k.add("BodyDoor0", door)
    hx = -dw / 2 + 0.06
    k.add("AccentHandleDoor0", [s.rbox((0.04, 0.008, 0.17), (hx, face - 0.002, 1.05), r=0.004, seg=1),
                                s.rbox((0.024, 0.034, 0.1), (hx, face - 0.018, 1.03), r=0.007, seg=2),
                                s.rbox((0.11, 0.006, 0.065), (0, face - 0.002, 1.36), r=0.002, seg=1),          # the card holder
                                s.rbox((0.022, 0.03, 0.07), (hx, face - 0.012, 1.25), r=0.004, seg=1)])           # the hasp
    k.add("Body", s.rbox((0.018, 0.04, 0.04), (-W / 2 - 0.004, face + 0.012, 1.25), r=0.004, seg=1))        # its staple
    # inside the door: photos and notes taped up
    yb = front + 0.0005 + 0.001
    shots = [(-0.12, 1.42, 0.1, 0.075, 0.05), (0.05, 1.47, 0.09, 0.12, -0.08), (0.15, 1.3, 0.1, 0.07, 0.12),
             (-0.08, 1.24, 0.075, 0.105, -0.04), (0.1, 1.1, 0.14, 0.1, 0.03)]
    papers, tapes = [], []
    for x, z, w, h, a in shots:
        papers.append(s.rbox((w, 0.002, h), (x, yb, z), r=0.0006, seg=1, rot=(0, a, 0)))
        tapes.append(s.rbox((0.035, 0.0024, 0.016), (x + math.cos(a) * 0.0, yb + 0.0006, z + h / 2 - 0.003), r=0.0006, seg=1, rot=(0, a, 0)))
    papers.append(s.rbox((0.09, 0.002, 0.05), (0, face - 0.0045, 1.36), r=0.0005, seg=1))   # a name card in the holder
    tapes.append(s.rbox((0.12, 0.0024, 0.02), (0.02, face - 0.001, 1.62), r=0.0006, seg=1, rot=(0, 0.06, 0)))   # tape across the top
    k.add("PaperDoor0", papers)
    k.add("TapeDoor0", tapes)
    k.export("bunker_locker", pinned=meshfix.moving)


def dented_side(depth, height):
    """The locker's left side panel, pushed in where it was kicked."""
    bm = subdivided_box((0.008, depth, height), (0, 0, 0), r=0.003, cuts=(0, 6, 12), seg=1)
    for v in bm.verts:
        if v.co.x < 0:
            for dy, dz, rr, dd in ((0.08, -0.35, 0.09, 0.014), (-0.12, 0.4, 0.06, 0.009)):
                q = (v.co.y - dy) ** 2 + (v.co.z - dz) ** 2
                v.co.x += dd * math.exp(-q / (rr * rr))
    return bm


# --------------------------------------------------------------------------- 5. the oil heater

def bunker_heater():
    """An oil-filled radiator heater, the quarters' warmth (level 2).

    The real thing: 9 pressed-steel column sections 0.6 m tall, 0.15 deep, welded at top and bottom hubs into one
    sealed block filled with oil, enamelled; a control box at one end with the thermostat and power knobs; a castor
    frame of two pressed feet with four castors; the cable wound on the hooks at the back, its plug hanging.
    Reads from 3–5 m: the stack of rounded fins (light and shadow stripes), the box at the end, the little wheels.
    """
    k = bp.Kit()
    n, pitch = 9, 0.048
    z0 = 0.11
    xs = [-(n - 1) * pitch / 2 + i * pitch for i in range(n)]
    for x in xs:
        rings = [(0.0, 0.012, 0.045, 2.0), (0.04, 0.0205, 0.075, 3.0), (0.32, 0.016, 0.068, 3.0),
                 (0.57, 0.0205, 0.075, 3.0), (0.61, 0.012, 0.045, 2.0)]
        k.add("Enamel", s.loft(rings, seg=10, loc=(x, 0, z0)))
    for z in (z0 + 0.06, z0 + 0.55):
        k.add("Enamel", s.rcyl(0.026, (n - 1) * pitch + 0.02, (0, 0, z), axis="X", seg=10, r=0.004, bevel_seg=1))
    xe = xs[-1] + 0.062
    k.add("Graphite", s.rbox((0.075, 0.11, 0.2), (xe, 0, z0 + 0.47), r=0.016, seg=2))
    k.add("Enamel", s.rbox((0.05, 0.08, 0.05), (xs[-1] + 0.03, 0, z0 + 0.55), r=0.01, seg=1))
    for dz in (0.06, -0.04):
        k.add("Dark", s.rcyl(0.02, 0.025, (xe, -0.064, z0 + 0.47 + dz * 0.8), axis="Y", seg=12, r=0.005, bevel_seg=1))
        k.add("Metal", s.rbox((0.006, 0.01, 0.026), (xe, -0.077, z0 + 0.47 + dz * 0.8 + 0.007), r=0.002, seg=1))
    # the castor frame: two pressed feet across, four castors
    for x in (xs[1], xs[-2]):
        k.add("Metal", s.rbox((0.04, 0.34, 0.025), (x, 0, 0.075), r=0.008, seg=1, taper=(1, 0.8)))
        k.add("Metal", s.rbox((0.03, 0.03, 0.06), (x, 0, z0 + 0.0), r=0.006, seg=1))
        for y in (-0.15, 0.15):
            k.add("Dark", s.rcyl(0.012, 0.03, (x, y, 0.055), seg=8, r=0.003, bevel_seg=1))
            k.add("Rubber", s.rcyl(0.028, 0.018, (x, y + 0.012, 0.03), axis="X", seg=10, r=0.005, bevel_seg=1))
    # the cable: wound on the hooks at the back, the plug hanging off
    yb = 0.085
    k.add("Metal", [s.rbox((0.02, 0.03, 0.012), (x, yb, z0 + 0.3), r=0.004, seg=1) for x in (-0.1, 0.1)])
    coil = [(0.115 * math.cos(a), yb + 0.016 + 0.004 * math.sin(a), z0 + 0.3 + 0.028 * math.sin(a) - 0.004 * a / TAU_)
            for a in [TAU_ * q / 10 for q in range(0, 31)]]
    k.add("Rubber", s.tube(coil, 0.0045, res=0, smooth=False))
    k.add("Rubber", s.tube([(xe, 0.05, z0 + 0.32), (0.05, yb + 0.01, z0 + 0.33), coil[0]], 0.0045, res=0, segments_per=3))
    k.add("Rubber", s.tube([coil[-1], (0.1, yb + 0.03, z0 + 0.15), (0.12, yb + 0.05, 0.08), (0.2, yb + 0.1, 0.004)], 0.0045, res=0, segments_per=3))
    k.add("Graphite", s.rbox((0.04, 0.05, 0.03), (0.23, yb + 0.12, 0.015), r=0.008, seg=1))
    k.export("bunker_heater")


# --------------------------------------------------------------------------- 6. the TV on a crate

def bunker_tv_crate():
    """An old portable TV on a wooden crate (level 3): what the residents watch tapes on.

    The real thing: a 14" portable set of the 80s, 0.37 x 0.33 x 0.34 m, a dark plastic case with big radii, the screen
    bulging in a moulded bezel, a speaker grille and a column of knobs beside it, a carry handle folded over the top, a
    tapering back with vents; its telescopic aerial long gone, replaced by a wire coat hanger bent into a loop and taped
    into the socket. It stands on a plank crate (0.5 x 0.4 x 0.42).
    Reads from 3–5 m: the boxy TV with its pale screen, the silhouette of the hanger loop above it, the crate's slats.
    """
    k = bp.Kit()
    crate_upright(k, (0, 0.02, 0), (0.5, 0.4, 0.42), yaw=0.0)
    z = 0.42
    W, H, Dp = 0.37, 0.31, 0.2
    yf = -0.1
    k.add("Graphite", s.rbox((W, Dp, H), (0, yf + Dp / 2, z + H / 2 + 0.012), r=0.03, seg=3))
    k.add("Graphite", s.loft([(0.0, W * 0.42, H * 0.42, 5), (0.15, W * 0.3, H * 0.3, 4)], seg=20, axis="Y", loc=(0, yf + Dp - 0.02, z + H / 2 + 0.012)))
    k.add("Graphite", [s.rbox((0.05, 0.02, 0.014), (x, yf + Dp * 0.7, z + 0.006), r=0.004) for x in (-0.13, 0.13)])   # feet
    k.add("Glass", s.place(subdivided_box((0.255, 0.03, 0.21), (0, 0, 0), r=0.03, cuts=(3, 0, 3), seg=2), (-0.045, yf - 0.002, z + 0.17)))
    k.add("Dark", s.rbox((0.275, 0.02, 0.23), (-0.045, yf + 0.006, z + 0.17), r=0.025, seg=2))           # the bezel's dark recess
    k.add("Dark", [s.rbox((0.05, 0.006, 0.004), (0.13, yf - 0.002, z + 0.07 + i * 0.012), r=0.0, seg=1) for i in range(5)])   # speaker slots
    for i, zz in enumerate((0.27, 0.215, 0.165)):
        k.add("Metal", s.rcyl(0.014 if i else 0.018, 0.018, (0.13, yf - 0.008, z + zz), axis="Y", seg=12, r=0.004))
    for i in range(6):
        k.add("Dark", s.rbox((0.2, 0.004, 0.006), (0, yf + Dp + 0.13, z + 0.12 + i * 0.016), r=0.0, seg=1))
    # the carry handle folded back over the top
    k.add("Graphite", s.tube([(-0.16, yf + 0.06, z + H), (-0.15, yf + 0.11, z + H + 0.03), (0.15, yf + 0.11, z + H + 0.03), (0.16, yf + 0.06, z + H)],
                             0.009, res=1, segments_per=5, smooth=False))
    # the coat-hanger aerial: its bottom bar taped along the carry handle, the triangle leaning back, the hook at the top
    # bent over; a lead from its corner into the socket on the back
    yh, zh = yf + 0.11, z + H + 0.03 + 0.012          # on top of the handle's bar
    lean = 0.5
    apex = (0.0, yh + 0.24 * math.sin(lean), zh + 0.24 * math.cos(lean))
    k.add("Metal", s.tube([(-0.17, yh, zh), (0.17, yh, zh), (0.012, apex[1] - 0.006, apex[2] - 0.01), (-0.012, apex[1] - 0.006, apex[2] - 0.01), (-0.17, yh, zh)],
                          0.003, res=1, smooth=False))
    k.add("Metal", s.tube([(0.0, apex[1] - 0.006, apex[2] - 0.012), (0.0, apex[1], apex[2] + 0.04), (0.03, apex[1] + 0.01, apex[2] + 0.07),
                           (0.055, apex[1] + 0.005, apex[2] + 0.045)], 0.003, res=1, segments_per=3))
    k.add("Tape", [s.rcyl(0.016, 0.03, (x, yh, zh - 0.006), axis="X", seg=10, r=0.003, bevel_seg=1) for x in (-0.1, 0.1)])
    k.add("Dark", s.rcyl(0.012, 0.02, (0.1, yf + Dp + 0.14, z + 0.24), axis="Y", seg=10, r=0.003, bevel_seg=1))   # the aerial socket
    k.add("Rubber", s.tube([(0.16, yh, zh), (0.18, yh + 0.08, zh - 0.02), (0.13, yf + Dp + 0.17, z + 0.26), (0.1, yf + Dp + 0.15, z + 0.24)],
                           0.0035, res=1, segments_per=4))
    # the mains cable over the crate's back edge
    k.add("Rubber", s.tube([(0.0, yf + Dp + 0.13, z + 0.1), (0.02, 0.2, z + 0.02), (0.05, 0.23, 0.2), (0.08, 0.3, 0.005)], 0.004, res=1, segments_per=5))
    k.export("bunker_tv_crate")


# --------------------------------------------------------------------------- 4. the crew's beds (the bunkroom)

CB_L, CB_W = 1.98, 0.90        # the crew bed's frame: outside length and width
CB_RAIL = 0.38                 # the side rails' top: the mattress lies on the straps between them
CB_TOP = 0.50                  # the mattress top, where one sits (CampPlan.SeatTop)
CB_HEAD, CB_FOOT = 0.95, 0.72  # the head and foot frames' tops


def bunker_crew_bed():
    """One of the eight beds in the crew's bunkroom: a pre-war dormitory bed the team carried down, with an old mattress.

    The real thing: a steel institution bed 1.98 x 0.90 m — a head frame and a lower foot frame of bent 32 mm tube, each
    a hoop round five upright spindles and a cross bar; L-section angle side rails bolted to them at 0.38 m, a base of
    flat steel straps across the rails (the springs long gone) carrying a 0.12 m foam mattress, its top at 0.50 m to
    sit on. The scrap in it: the head frame's back foot lost and stood on two bricks, one rail held to the foot frame
    with twisted wire instead of its bolt, a plywood shelf strip zip-tied across the head frame for a mug and a lamp.
    Bedding is separate (bunker_crew_bedding while its sleeper is in, the folded blanket otherwise).
    Orientation: the long side along X with the head at -X, the front (to sit on) at -Y, the wall at +Y.
    Reads from 3-5 m: the hooped head and foot frames with their spindles, the dark gap of straps under the mattress
    edge, the bricks under one leg.
    """
    k = bp.Kit()
    hx, hy = CB_L / 2, CB_W / 2
    r = 0.016
    for x, top, name in ((-hx, CB_HEAD, "head"), (hx, CB_FOOT, "foot")):
        foot0 = 0.0 if name == "foot" else 0.0
        # the hoop: two legs up, bent over into the top bar
        rad = 0.07
        pts = [(x, -hy, foot0 + 0.012), (x, -hy, top - rad), (x, -hy + rad * 0.3, top - rad * 0.3), (x, -hy + rad, top),
               (x, hy - rad, top), (x, hy - rad * 0.3, top - rad * 0.3), (x, hy, top - rad), (x, hy, foot0 + 0.012)]
        k.add("Enamel", s.tube(pts, r, res=2, smooth=False))
        k.add("Enamel", bp.rod((x, -hy, CB_RAIL + 0.07), (x, hy, CB_RAIL + 0.07), 0.012, 8))   # the cross bar
        for i in range(5):   # the spindles between the cross bar and the hoop's top
            y = -hy + 0.15 + i * (CB_W - 0.3) / 4
            k.add("Enamel", bp.rod((x, y, CB_RAIL + 0.07), (x, y, top - 0.005), 0.0075, 6))
        for y in (-hy, hy):  # rubber feet (the head's back one stands on bricks)
            if name == "head" and y > 0:
                continue
            k.add("Rubber", s.rcyl(r + 0.004, 0.024, (x, y, 0.012), seg=10, r=0.003, bevel_seg=1))
    # the head frame's back leg ends short: two bricks under it
    k.add("Brick", s.rbox((0.215, 0.1, 0.065), (-hx + 0.01, hy - 0.01, 0.0325), r=0.006, seg=1, rot=(0, 0, 0.12)))
    k.add("Brick", s.rbox((0.215, 0.1, 0.065), (-hx - 0.005, hy, 0.0975 - 0.001), r=0.006, seg=1, rot=(0, 0, -0.2)))
    k.add("Dark", s.rcyl(r + 0.002, 0.02, (-hx, hy, 0.136), seg=10, r=0.003, bevel_seg=1))   # the cut tube's cap on the bricks
    # the side rails: L angles, their vertical web outside, the flange in under the straps
    for sy in (-1, 1):
        y = sy * (hy - 0.004)
        k.add("Metal", s.rbox((CB_L - 0.03, 0.004, 0.045), (0, y, CB_RAIL - 0.0225), r=0.0015, seg=1))
        k.add("Metal", s.rbox((CB_L - 0.03, 0.035, 0.004), (0, y - sy * 0.0175, CB_RAIL - 0.043), r=0.0015, seg=1))
        for x in (-hx + 0.02, hx - 0.02):   # the rail's hook plates on the frames
            k.add("Metal", s.rbox((0.05, 0.006, 0.07), (x, y + sy * 0.007, CB_RAIL - 0.03), r=0.002, seg=1))
    k.add("Metal", bp.bolts_hex([(-hx + 0.03, -hy - 0.012, CB_RAIL - 0.02), (hx - 0.03, hy + 0.012, CB_RAIL - 0.02),
                                 (-hx + 0.03, hy + 0.012, CB_RAIL - 0.02)], axis="Y"))
    # the front rail at the foot: wire twisted round it and the foot frame's leg instead of the bolt
    for i in range(4):
        z = CB_RAIL - 0.04 + i * 0.012
        k.add("Galv", s.tube([(hx - 0.04, -hy - 0.008, z), (hx + 0.005, -hy - 0.022, z + 0.004), (hx + 0.022, -hy, z + 0.006),
                              (hx + 0.005, -hy + 0.02, z + 0.008), (hx - 0.03, -hy + 0.006, z + 0.01)], 0.0022, res=1, smooth=True))
    # the straps across under the mattress (the springs' place), dark between them
    for i in range(9):
        x = -hx + 0.14 + i * (CB_L - 0.28) / 8
        k.add("Metal", s.rbox((0.04, CB_W - 0.03, 0.004), (x, 0, CB_RAIL - 0.039), r=0.0015, seg=1))
    # the mattress
    mattress(k, -hx + 0.045, hx - 0.045, hy - 0.035, CB_RAIL - 0.037, thick=CB_TOP - CB_RAIL + 0.037, name="Canvas", sag=0.02, seed=3)
    # the plywood strip zip-tied across the head frame's top: a shelf for a mug and a lamp
    k.add("Plywood", s.rbox((0.16, CB_W - 0.12, 0.015), (-hx - 0.06, 0, CB_HEAD - 0.03), r=0.003, seg=1))
    for y in (-0.25, 0.25):
        k.add("Dark", s.rbox((0.012, 0.006, 0.06), (-hx - 0.004, y, CB_HEAD - 0.035), r=0.0015, seg=1))
        k.add("Metal", s.rbox((0.012, 0.012, 0.055), (-hx - 0.125, y, CB_HEAD - 0.06), r=0.002, seg=1))   # its brackets
    k.export("bunker_crew_bed")


def bunker_crew_bedding():
    """A crew bed made up while its sleeper is in the session: a wool blanket over the foot two thirds, its turned-back
    edge, a pillow at the head end (-X), a towel hung over the foot frame, a strip of duct tape on the front rail for the
    sleeper's name. Shares bunker_crew_bed's origin."""
    k = bp.Kit()
    hx, hy = CB_L / 2, CB_W / 2
    top = CB_TOP - 0.008
    x0 = -hx + 0.55
    k.add("Fabric", draped(x0, hx - 0.05, top + 0.004, hy - 0.035, 0.14, 0.05, edge_r=0.04, seed=2, folds=0.03, lift=0.04))
    k.add("Fabric", s.tube([(x0 - 0.02, -hy + 0.02, top), (x0 - 0.04, -0.15, top + 0.026), (x0 - 0.01, 0.15, top + 0.02),
                            (x0 - 0.03, hy - 0.02, top)], 0.022, res=1, segments_per=4))
    pillow(k, (-hx + 0.28, 0.03, top - 0.004), yaw=0.08, squash=0.3)
    # the towel over the foot frame's top bar
    xf = hx
    k.add("Canvas", cloth(6, 8, lambda u, v: (xf - 0.055 + 0.11 * (0.5 + 0.5 * math.cos(math.pi * u)) * (1 if u < 0.5 else 1),
                                               -0.32 + 0.3 * v,
                                               CB_FOOT + 0.024 - 0.26 * abs(2 * u - 1) ** 1.6 + 0.01 * math.sin(7 * v)), t=0.004))
    # the strip of duct tape with the sleeper's name on the front rail at the head end, clear of the blanket's fall (the game writes the name on it)
    k.add("Tape", s.rbox((0.22, 0.0016, 0.046), (-0.72, -hy + 0.004 - 0.0028, CB_RAIL - 0.0225), r=0.0006, seg=1, rot=(0, 0.02, 0)))
    k.export("bunker_crew_bedding")


def bunker_crew_bedding_folded():
    """A crew bed nobody sleeps in now: the blanket folded in a square on the bare mattress's foot end, the pillow on
    it. Shares bunker_crew_bed's origin."""
    k = bp.Kit()
    hx = CB_L / 2
    top = CB_TOP - 0.012
    x = hx - 0.33
    for i in range(4):   # the folded blanket: four layers, each a little off the one below
        k.add("Fabric", s.rbox((0.42 - 0.004 * i, 0.5 - 0.006 * i, 0.03), (x + 0.004 * (i % 2), 0.01 * ((i % 3) - 1), top + 0.015 + 0.029 * i),
                               r=0.012, seg=2, rot=(0, 0, 0.03 * (i - 1.5))))
    pillow(k, (x - 0.01, 0.0, top + 0.118), yaw=1.62, size=(0.36, 0.56, 0.11), squash=0.1)
    k.export("bunker_crew_bedding_folded")


if __name__ == "__main__":
    bp.run([bunker_cot, bunker_bunk, bunker_bunk_curtain, bunker_locker, bunker_heater, bunker_tv_crate,
            bunker_crew_bed, bunker_crew_bedding, bunker_crew_bedding_folded])
