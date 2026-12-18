"""Upgrades as the minibus (van.py) wears them: the pickup's (car_upgrades.py) redone for the van's own places.

  van_shredder.fbx  the engine's three levels on the shredder under the bonnet, nothing above the hopper's rim (the lid
                    shuts over it): steel wear plates riveted inside the hopper's throat and a riveted band round its box
                    with corner gussets (Engine1); a second electric motor beside the hopper with a belt guard to the
                    back shaft (Engine2); black armour round the box's foot and on the rim's corners, a heavy flywheel
                    on the front shaft's other end under a yellow-and-black hood (Engine3).
  van_crates.fbx    the stack of the team's crates on the floor behind the second row, across from the workbench: four
                    plywood crates with steel corners, one on another (Crate1 on the floor — always there — then
                    Crate2…4, one more per trunk level: CarCrates.Fitted).
  van_radio.fbx     the pickup's radio (car_upgrades.build_radio) in the van's DIN pocket (van.RADIO_SHIFT).
  van_panic.fbx     the pickup's panic button (car_upgrades.build_panic) on the van's dash top over the glovebox
                    (van.PANIC), level, on a black wedge filling down to the dash's slope.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/van_upgrades.py -- Assets/_Game/Art/Models
      (writes <root>/Car/van_shredder.fbx, van_crates.fbx, van_radio.fbx, van_panic.fbx)
Look: Tools/Blender/car_check.py <out> <root>/Car/van.fbx --extra <root>/Car/van_shredder.fbx,… [--open --hits]

The van's frame (van.py): laid out with the driver at -x and mirrored at the end like the van (van.to_left_hand), so it
drops in under the van's model at its origin. Parts the van's colours (SewerBuilder.PaintCar: Cab<X>… wears Car<X>,
CabHazard the yellow bands); the radio and the button keep the pickup's (the bench looks). Each level's objects carry
Engine<n> / Crate<n> in their names (the game shows a level as a whole: CarUpgradeLook).
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import car_upgrades  # noqa: E402
import meshfix  # noqa: E402
import shapes as s  # noqa: E402
import van  # noqa: E402
import van_shredder  # noqa: E402

HOP = van.MOUTH                       # the hopper's rim middle (0, -2.40, 0.93)
BOX_X, BOX_Y = van_shredder.BOX       # the hopper box's outer half sizes (0.70 x 0.48)
FLOOR = van.BAY[1] + 0.04             # the bay floor plate's top
BACK, FRONT = van_shredder.axes(HOP)  # the two shafts' axes, along x


# --------------------------------------------------------------------------- the shredder's levels

def band(z0, z1, grow, x=BOX_X, y=BOX_Y):
    """A rectangular strap round the box's outside, `grow` proud of it."""
    outer = s.rbox((2 * (x + grow), 2 * (y + grow), z1 - z0), (0, HOP.y, (z0 + z1) / 2), r=0.004, seg=1)
    return s.boolean(outer, s.rbox((2 * x - 0.002, 2 * y - 0.002, z1 - z0 + 0.1), (0, HOP.y, (z0 + z1) / 2), r=0.0, seg=1))


def rivets(points, axis, r=0.007):
    return [s.rcyl(r, 0.008, p, axis=axis, seg=8, r=0.003, bevel_seg=1) for p in points]


def engine1():
    """Wear plates riveted inside the hopper's throat (down its end walls past the discs, over the cleaner fingers' bars on
    the long ones), a riveted band round the box under the rim, gussets at its corners down to the bay floor."""
    steel, chrome = [], []
    in_x, in_y = BOX_X - van_shredder.WALL, BOX_Y - van_shredder.WALL
    for sx in (-1, 1):                                   # the ends: over the shafts' spacers
        steel.append(s.rbox((0.007, 2 * in_y - 0.044, 0.088), (sx * (in_x - 0.003), HOP.y, 0.876), r=0.002, seg=1))
        chrome += rivets([(sx * (in_x - 0.007), HOP.y + dy, z) for dy in (-0.15, -0.05, 0.05, 0.15) for z in (0.848, 0.906)], "X", 0.006)
    for sy in (-1, 1):                                   # the long walls: a lip sloped over the bar's bolts
        a, b = Vector((0, HOP.y + sy * (in_y + 0.001), 0.923)), Vector((0, HOP.y + sy * (in_y - 0.038), 0.909))
        mid, d = (a + b) / 2, b - a
        tilt = math.atan2(d.z, d.y) if d.y > 0 else math.atan2(-d.z, -d.y)
        steel.append(s.rbox((2 * in_x - 0.040, d.length, 0.004), tuple(mid), r=0.001, seg=1, rot=(tilt, 0, 0)))
        chrome += rivets([(-0.25 + 0.125 * k, mid.y, mid.z + 0.001) for k in range(5)], "Z", 0.006)
    steel.append(band(0.857, 0.882, 0.008))
    for sx in (-1, 1):
        chrome += rivets([(sx * (BOX_X + 0.009), HOP.y + dy, 0.8695) for dy in (-0.16, -0.05, 0.05, 0.16)], "X", 0.006)
    for sy in (-1, 1):
        chrome += rivets([(dx, HOP.y + sy * (BOX_Y + 0.009), 0.8695) for dx in (-0.24, -0.08, 0.08, 0.24)], "Y", 0.006)
    for sx in (-1, 1):                                   # gussets: a steel triangle at each corner, box side to floor
        for sy in (-1, 1):
            o = [(HOP.y + sy * 0.234, FLOOR), (HOP.y + sy * 0.234, FLOOR + 0.17), (HOP.y + sy * 0.222, FLOOR + 0.17), (HOP.y + sy * 0.168, FLOOR + 0.03), (HOP.y + sy * 0.168, FLOOR)]
            steel.append(van_shredder.slab(o if sy < 0 else o[::-1], *sorted((sx * (BOX_X - 0.001), sx * (BOX_X + 0.008))), r=0.0015))
    return [s.part("CabSteelEngine1", steel), s.part("CabChromeEngine1", chrome)]


MOTOR = Vector((-0.455, -2.50, 0.78))     # the second motor's flange (its axis along x) on the driver's side of the hopper


def engine2():
    """A second electric motor beside the hopper (the driver's side) on a foot plate, the first one's twin, its cable to the
    controls; a vented belt guard past the bearings from its pulley to the back shaft."""
    paint, dark, steel, chrome = [], [], [], []
    unit = van_shredder.electric_motor(0.285, MOTOR.z - FLOOR - 0.010)
    for out, bms in zip((paint, dark, steel, chrome), unit):
        out += [s.place(bm, tuple(MOTOR), scale=(-1, 1, 1)) for bm in bms]   # (s.part turns the mirrored faces back out)
    steel.append(s.rbox((0.22, 0.160, 0.012), (MOTOR.x - 0.135, MOTOR.y, FLOOR + 0.005), r=0.003, seg=1))
    # the belt guard: a pan with a round end over the pulley and over the back shaft, a flange's lip, louvres, bolts
    near = -(BOX_X + van_shredder.BEARING_X + 0.004)
    def pan(r, a, b, bevel):
        o = [(BACK.y + r * math.cos(math.radians(t)), BACK.z + r * math.sin(math.radians(t))) for t in range(-90, 91, 15)]
        o += [(MOTOR.y + r * math.cos(math.radians(t)), MOTOR.z + r * math.sin(math.radians(t))) for t in range(90, 271, 15)]
        return van_shredder.slab(o, b, a, r=bevel)
    paint += [pan(0.080, near, near - 0.008, 0.002), pan(0.070, near - 0.004, near - 0.040, 0.007)]
    for k in range(7):                                   # its louvres, seen from above
        dark.append(s.rbox((0.022, 0.009, 0.004), (near - 0.022, BACK.y - 0.022 - 0.0235 * k, BACK.z + 0.0705 + 0.0007 * k), r=0.001, seg=1))
    steel.append(s.rcyl(0.016, 0.03, (MOTOR.x + 0.010, MOTOR.y, MOTOR.z), axis="X", seg=12, r=0.002, bevel_seg=1))
    steel.append(s.rcyl(0.016, 0.03, (near + 0.008, BACK.y, BACK.z), axis="X", seg=12, r=0.002, bevel_seg=1))
    out = van_shredder.gland(0.0, -1) + MOTOR              # the cable from its terminals to the control box's front
    to = Vector((HOP.x + van_shredder.BOX_AT.x - 0.03, HOP.y + van_shredder.BOX_AT.y - 0.052, FLOOR + 0.205))
    dark.append(s.tube([out, out + Vector((-0.004, 0.030, -0.004)), to + Vector((0, -0.028, -0.012)), to], 0.007, res=1, segments_per=5))
    return [s.part("CabPaintEngine2", paint), s.part("DarkEngine2", dark), s.part("CabSteelEngine2", steel), s.part("CabChromeEngine2", chrome)]


def engine3():
    """Black armour: a heavy band round the box's foot, bolted plates on the rim's corners; a heavy flywheel on the front
    shaft's end on the door side (past the gears' cover, before the gearbox) under a hood in yellow-and-black hazard."""
    dark, hazard, steel = [], [], []
    dark.append(band(FLOOR + 0.012, FLOOR + 0.090, 0.013))
    steel += van_shredder.hexes([(sx * (BOX_X + 0.012), HOP.y + dy, FLOOR + 0.052) for sx in (-1, 1) for dy in (-0.12, 0.0, 0.12)][:3], "-X", 0.008, 0.005)
    rim = van_shredder.RIM
    for sx in (-1, 1):
        for sy in (-1, 1):                               # the corner plates, between the rim's bolts
            x, y = sx * (rim.x - 0.006 + BOX_X - van_shredder.WALL + 0.004) / 2, HOP.y + sy * 0.2150
            dark.append(s.rbox((rim.x - BOX_X + van_shredder.WALL - 0.012, 0.110, 0.008), (x, y, HOP.z + 0.0005), r=0.002, seg=1))
            steel += van_shredder.hexes([(x, y + dy, HOP.z + 0.0035) for dy in (-0.040, 0.040)], "Z", 0.0075, 0.004)
    x0, r = BOX_X + van_shredder.COVER_X + 0.010, 0.088
    c = FRONT
    steel.append(s.rcyl(0.016, 0.066, (x0 + 0.023, c.y, c.z), axis="X", seg=14, r=0.003, bevel_seg=1))
    wheel = s.lathe([(0.0, 0.0), (0.030, 0.0), (0.030, 0.012), (r - 0.022, 0.012), (r - 0.018, 0.0), (r, 0.0), (r, 0.046), (r - 0.018, 0.046),
                     (r - 0.022, 0.030), (0.030, 0.030), (0.030, 0.044), (0.0, 0.044)], seg=32, axis="X", loc=(x0, c.y, c.z))
    for k in range(5):
        t = math.radians(72 * k + 20)
        wheel = s.boolean(wheel, s.rcyl(0.012, 0.1, (x0 + 0.02, c.y + 0.048 * math.cos(t), c.z + 0.048 * math.sin(t)), axis="X", seg=12, r=0.0))
    steel.append(wheel)
    # the hood over it: rolled sheet, open below, hazard slants round it, two feet onto the cover's flange
    def arc(ri, ro, t0, t1, a, b, lean=0.0, n=14):
        bm = bmesh.new()
        rows = []
        for k in range(n + 1):
            t = math.radians(t0 + (t1 - t0) * k / n)
            e = math.radians(lean)
            rows.append([bm.verts.new((x, c.y + q * math.cos(t + w), c.z + q * math.sin(t + w))) for x, q, w in ((a, ri, 0), (a, ro, 0), (b, ro, e), (b, ri, e))])
        for p, q in zip(rows, rows[1:]):
            for j in range(4):
                bm.faces.new((p[j], p[(j + 1) % 4], q[(j + 1) % 4], q[j]))
        bm.faces.new(rows[0][::-1])
        bm.faces.new(rows[-1])
        return bm
    hazard.append(arc(r + 0.006, r + 0.009, -8, 188, x0 - 0.004, x0 + 0.054, n=28))
    for k in range(8):
        dark.append(arc(r + 0.0080, r + 0.0105, -2 + 22.5 * k, 9 + 22.5 * k, x0 - 0.0045, x0 + 0.0545, lean=10, n=2))
    for t in (12, 168):
        a = math.radians(t)
        steel.append(s.rbox((0.030, 0.012, 0.004), (x0 - 0.008, c.y + (r + 0.011) * math.cos(a) * 0.93, c.z + (r + 0.011) * math.sin(a)), r=0.001, seg=1))
    return [s.part("DarkEngine3", dark), s.part("CabHazardEngine3", hazard), s.part("CabSteelEngine3", steel)]


# --------------------------------------------------------------------------- the crates

CRATE_X = (-0.70, -0.14)              # the stack on the floor behind the second row, across from the workbench (VanBuilder.CrateX)
CRATE_Y = (1.28, 1.86)                # before Linus's cushion (van.CUSHION_Y), clear of the wheel housing (van.HOUSING_X)
CRATE_H = 0.30                        # each crate, its lid shut (VanBuilder.CrateHeight); four make the stack
PLY = 0.012                           # the plywood's thickness


def crate(n):
    """A plywood crate (<…>Crate<n>), the n-th of the stack from the floor: a box with its lid shut, a batten round its
    middle, steel angles on its upright edges and corner caps on the lid, a hand hole in each end and a hasp on the
    aisle's face; it stands on the one below (the first on the floor)."""
    (x0, x1), (y0, y1) = CRATE_X, CRATE_Y
    z0 = van.FLOOR_Z + (n - 1) * CRATE_H
    lid_t = 0.018
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    w, d, h = x1 - x0 - 0.01, y1 - y0 - 0.01, CRATE_H - lid_t - 0.004
    wood = [s.rbox((w, d, h), (cx, cy, z0 + h / 2), r=0.004, seg=1),
            s.rbox((w + 0.008, d + 0.008, lid_t), (cx, cy, z0 + h + lid_t / 2 + 0.002), r=0.004, seg=1)]
    # battens round the middle and along the lid's edges (pale wood: the crate's own)
    batten = [s.rbox((w + 0.016, 0.03, 0.04), (cx, y, z0 + h / 2), r=0.004, seg=1) for y in (y0 + 0.006, y1 - 0.006)]
    batten += [s.rbox((0.03, d + 0.016, 0.04), (x, cy, z0 + h / 2), r=0.004, seg=1) for x in (x0 + 0.006, x1 - 0.006)]
    steel = []
    for x, sx in ((x0, 1), (x1, -1)):
        for y, sy in ((y0, 1), (y1, -1)):
            # an angle on the upright edge: two leaves, and a cap over the lid's corner
            steel.append(s.rbox((0.045, 0.003, h - 0.01), (x + sx * 0.0215, y - sy * 0.0005, z0 + h / 2), r=0.001, seg=1))
            steel.append(s.rbox((0.003, 0.045, h - 0.01), (x - sx * 0.0005, y + sy * 0.0215, z0 + h / 2), r=0.001, seg=1))
            steel.append(s.rbox((0.05, 0.05, 0.003), (x + sx * 0.024, y + sy * 0.024, z0 + h + lid_t + 0.004), r=0.001, seg=1))
    # the hasp on the aisle's face (+x): a plate on the box, a staple, the hinged strap down from the lid over it
    steel.append(s.rbox((0.003, 0.06, 0.04), (x1 + 0.0005, cy, z0 + h - 0.05), r=0.001, seg=1))
    steel.append(s.rbox((0.004, 0.035, 0.075), (x1 + 0.004, cy, z0 + h - 0.012), r=0.0015, seg=1))
    steel.append(s.rcyl(0.004, 0.02, (x1 + 0.009, cy, z0 + h - 0.05), axis="X", seg=10, r=0.001, bevel_seg=1))
    # a hand hole in each end (±y): dark in a steel rim
    dark = []
    for y, sy in ((y0, -1), (y1, 1)):
        dark.append(s.rbox((0.11, 0.004, 0.03), (cx, y + sy * 0.0055 - sy * 0.001, z0 + h * 0.72), r=0.012, seg=2))
        steel.append(s.rbox((0.13, 0.003, 0.05), (cx, y + sy * 0.0055 - sy * 0.003, z0 + h * 0.72), r=0.015, seg=2))
    return [s.part(f"CabWoodCrate{n}", wood + batten), s.part(f"CabSteelCrate{n}", steel), s.part(f"DarkCrate{n}", dark)]


# --------------------------------------------------------------------------- the radio and the button

def moved(objs, by):
    for o in objs:
        o.location += by
    return objs


def radio():
    return moved(car_upgrades.build_radio(), van.RADIO_SHIFT)


def panic():
    """The pickup's button made level (the van's dash top over the glovebox is near flat), a black wedge under its
    housing down to the dash's slope."""
    car_upgrades.PANIC = Vector(van.PANIC)
    car_upgrades.PANIC_TILT = 0.0
    objs = car_upgrades.build_panic()
    x, y, z = van.PANIC
    wedge = s.rbox((0.14, 0.12, 0.045), (x, y, z - 0.027), r=0.006, seg=1)   # (its bottom into the dash all along)
    return objs + [s.part("Dark_Panic_Wedge", [wedge])]


# --------------------------------------------------------------------------- run

def finish(objs, name, hung=False):
    """hung: the parts hold on to the van's own model, not to each other (the engine's levels): none is moved to another."""
    van.to_left_hand(objs)
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=False, snap=0 if hung else meshfix.SNAP, name=name)
    return objs


def export(root):
    out = os.path.join(root, "Car")
    s.clear_scene()
    levels = [engine1(), engine2(), engine3()]
    for k, objs in enumerate(levels, 1):
        finish(objs, f"van_shredder level {k}", hung=True)
    s.export_fbx(os.path.join(out, "van_shredder.fbx"), [o for lv in levels for o in lv])
    s.clear_scene()
    levels = [crate(n) for n in range(1, 5)]
    for k, objs in enumerate(levels, 1):
        finish(objs, f"van_crates crate {k}")
    s.export_fbx(os.path.join(out, "van_crates.fbx"), [o for lv in levels for o in lv])
    objs = finish(radio(), "van_radio")
    s.export_fbx(os.path.join(out, "van_radio.fbx"), objs)
    s.clear_scene()
    objs = finish(panic(), "van_panic")
    s.export_fbx(os.path.join(out, "van_panic.fbx"), objs)


if __name__ == "__main__":
    export(sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models"))
