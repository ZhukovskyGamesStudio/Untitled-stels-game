"""Upgrades as the minibus (van.py) wears them: the pickup's (car_upgrades.py) redone for the van's own places.

  van_shredder.fbx  the engine's three levels on the shredder under the bonnet, nothing above the hopper's rim (the lid
                    shuts over it): steel wear plates riveted inside the hopper's throat and a riveted band round its box
                    with corner gussets (Engine1); a second electric motor on a cradle beside the hopper with a belt guard
                    to the drum's shaft (Engine2); black armour plates over the box with yellow-and-black hazard bands, a
                    heavy flywheel on the drum's other end under a guard (Engine3).
  van_shelves.fbx   the trunk's shelves after the van's own behind the cab (Car.OwnShelves): a second board over it on the
                    same frame (Shelf2), a low board along the driver's wall over the housing and Linus's cushion, under
                    the window (Shelf3), and a rack board over the windows above it (Shelf4); each board 25 mm plywood
                    (<…>Shelf<n>_Board: SewerBuilder.BuildCarShelf reads it) with its lip on the aisle's edge.
  van_radio.fbx     the pickup's radio (car_upgrades.build_radio) in the van's DIN pocket (van.RADIO_SHIFT).
  van_panic.fbx     the pickup's panic button (car_upgrades.build_panic) on the van's dash top over the glovebox
                    (van.PANIC), level, on a black wedge filling down to the dash's slope.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/van_upgrades.py -- Assets/_Game/Art/Models
      (writes <root>/Car/van_shredder.fbx, van_shelves.fbx, van_radio.fbx, van_panic.fbx)
Look: Tools/Blender/car_check.py <out> <root>/Car/van.fbx --extra <root>/Car/van_shredder.fbx,… [--open --hits]

The van's frame (van.py): laid out with the driver at -x and mirrored at the end like the van (van.to_left_hand), so it
drops in under the van's model at its origin. Parts the van's colours (SewerBuilder.PaintCar: Cab<X>… wears Car<X>,
CabHazard the yellow bands); the radio and the button keep the pickup's (the bench looks). Each level's objects carry
Engine<n> / Shelf<n> in their names (the game shows a level as a whole: CarUpgradeLook).
"""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import car_upgrades  # noqa: E402
import meshfix  # noqa: E402
import shapes as s  # noqa: E402
import van  # noqa: E402

HOP = van.MOUTH                       # the hopper's rim middle (0, -2.40, 0.93)
BOX_X, BOX_Y = 0.35, 0.24             # the hopper box's outer half sizes (van.shredder: 0.70 x 0.48)
FLOOR = van.BAY[1] + 0.04             # the bay floor plate's top
DRUM = van.MOUTH.y, 0.775             # the drum's axis (y, z), along x


# --------------------------------------------------------------------------- the shredder's levels

def band(z0, z1, grow, x=BOX_X, y=BOX_Y):
    """A rectangular strap round the box's outside, `grow` proud of it."""
    outer = s.rbox((2 * (x + grow), 2 * (y + grow), z1 - z0), (0, HOP.y, (z0 + z1) / 2), r=0.006, seg=1)
    return s.boolean(outer, s.rbox((2 * x - 0.002, 2 * y - 0.002, z1 - z0 + 0.1), (0, HOP.y, (z0 + z1) / 2), r=0.0, seg=1))


def rivets(points, axis, r=0.007):
    return [s.rcyl(r, 0.008, p, axis=axis, seg=8, r=0.003, bevel_seg=1) for p in points]


def engine1():
    """Riveted wear plates down the hopper's throat (clear of the drum's teeth: 0.135 m round its axis), a riveted band
    round the box and gussets at its corners down to the bay floor."""
    steel, chrome = [], []
    for sy in (-1, 1):                                   # front and back plates, sloped in towards the drum
        a, b = Vector((0, HOP.y + sy * 0.205, 0.915)), Vector((0, HOP.y + sy * 0.155, 0.835))
        mid, d = (a + b) / 2, b - a
        tilt = math.atan2(d.z, d.y)
        steel.append(s.rbox((0.60, d.length, 0.008), tuple(mid), r=0.002, seg=1, rot=(tilt, 0, 0)))
        n = Vector((0, -d.z, d.y)).normalized()
        n = n if n.z > 0 else -n                         # the plate's face up into the throat
        for k in range(5):
            chrome += rivets([mid + Vector((-0.24 + 0.12 * k, 0, 0)) + n * 0.004], "Z", 0.006)
    steel.append(band(0.80, 0.86, 0.008))
    for sx in (-1, 1):
        chrome += rivets([(sx * (BOX_X + 0.012), HOP.y + dy, 0.83) for dy in (-0.16, -0.05, 0.05, 0.16)], "X")
    for sy in (-1, 1):
        chrome += rivets([(dx, HOP.y + sy * (BOX_Y + 0.012), 0.83) for dx in (-0.24, -0.08, 0.08, 0.24)], "Y")
    for sx in (-1, 1):                                   # gussets: a steel triangle at each corner, box side to floor
        for sy in (-1, 1):
            g = s.rbox((0.008, 0.10, 0.16), (sx * (BOX_X + 0.004), HOP.y + sy * (BOX_Y - 0.06), FLOOR + 0.08), r=0.002, seg=1)
            cut = s.rbox((0.05, 0.16, 0.24), (sx * (BOX_X + 0.004), HOP.y + sy * (BOX_Y - 0.06) - sy * 0.09, FLOOR + 0.20), r=0.0, seg=1,
                         rot=(sy * math.radians(32), 0, 0))
            steel.append(s.boolean(g, cut))
    return [s.part("CabSteelEngine1", steel), s.part("CabChromeEngine1", chrome)]


MOTOR = Vector((-0.60, -2.50, 0.78))      # the second motor's axis middle (along x) on the driver's side of the hopper


def engine2():
    """A second electric motor on a cradle beside the hopper (the driver's side), its cooling fins and terminal box, a
    belt guard down the hopper's side over the belt to the drum's shaft."""
    paint, dark, steel = [], [], []
    paint.append(s.rcyl(0.085, 0.26, tuple(MOTOR), axis="X", seg=24, r=0.012))
    for k in range(6):                                   # cooling fins round its body
        paint.append(s.rcyl(0.092, 0.008, (MOTOR.x - 0.10 + 0.04 * k, MOTOR.y, MOTOR.z), axis="X", seg=24, r=0.002, bevel_seg=1))
    dark.append(s.rcyl(0.07, 0.03, (MOTOR.x - 0.145, MOTOR.y, MOTOR.z), axis="X", seg=20, r=0.008))     # the fan cowl's end
    dark.append(s.rbox((0.08, 0.07, 0.05), (MOTOR.x + 0.03, MOTOR.y, MOTOR.z + 0.105), r=0.008, seg=1))  # the terminal box
    steel.append(s.rcyl(0.02, 0.12, (MOTOR.x + 0.19, MOTOR.y, MOTOR.z), axis="X", seg=10, r=0.004, bevel_seg=1))
    for dx in (-0.09, 0.09):                             # the cradle: two saddles on a foot plate
        steel.append(s.rbox((0.04, 0.17, MOTOR.z - 0.07 - FLOOR), (MOTOR.x + dx, MOTOR.y, (FLOOR + MOTOR.z - 0.07) / 2), r=0.004, seg=1))
    steel.append(s.rbox((0.26, 0.20, 0.012), (MOTOR.x, MOTOR.y, FLOOR + 0.006), r=0.003, seg=1))
    # the belt guard against the hopper's side: a rounded box from the motor's pulley to the drum's shaft
    gy0, gy1 = MOTOR.y - 0.09, DRUM[0] + 0.09
    paint.append(s.rbox((0.03, gy1 - gy0, 0.20), (-(BOX_X + 0.035), (gy0 + gy1) / 2, 0.775), r=0.012, seg=2))  # (clear of the bands)
    steel.append(s.rcyl(0.02, 0.07, (-(BOX_X - 0.005), DRUM[0], DRUM[1]), axis="X", seg=10, r=0.004, bevel_seg=1))
    return [s.part("CabPaintEngine2", paint), s.part("DarkEngine2", dark), s.part("CabSteelEngine2", steel)]


def engine3():
    """Black armour plates over the hopper box's sides with yellow-and-black hazard bands across its front and back,
    a heavy flywheel on the drum's shaft on the door side under a steel guard."""
    dark, hazard, steel = [], [], []
    dark.append(band(0.66, 0.795, 0.016))
    for sy in (-1, 1):                                   # the hazard band: yellow plate, black slants on it
        y = HOP.y + sy * (BOX_Y + 0.02)
        hazard.append(s.rbox((0.62, 0.006, 0.05), (0, y, 0.73), r=0.002, seg=1))
        for k in range(8):
            dark.append(s.rbox((0.022, 0.006, 0.06), (-0.27 + 0.077 * k, y + sy * 0.003, 0.73), r=0.001, seg=1,
                               rot=(0, math.radians(35), 0)))
    fx = BOX_X + 0.05
    steel.append(s.rcyl(0.02, 0.10, (BOX_X + 0.02, DRUM[0], DRUM[1]), axis="X", seg=10, r=0.004, bevel_seg=1))
    wheel = s.rcyl(0.10, 0.05, (fx, DRUM[0], DRUM[1]), axis="X", seg=28, r=0.008)
    wheel = s.boolean(wheel, s.rcyl(0.075, 0.03, (fx + 0.025, DRUM[0], DRUM[1]), axis="X", seg=28, r=0.0))
    dark.append(wheel)
    steel.append(s.rcyl(0.03, 0.06, (fx, DRUM[0], DRUM[1]), axis="X", seg=14, r=0.006))
    # the guard: a steel hoop over the flywheel, bolted to the box's side
    hoop = [Vector((BOX_X + 0.01, DRUM[0] - 0.125, DRUM[1] - 0.02)), Vector((fx + 0.045, DRUM[0] - 0.12, DRUM[1] + 0.06)),
            Vector((fx + 0.045, DRUM[0] + 0.12, DRUM[1] + 0.06)), Vector((BOX_X + 0.01, DRUM[0] + 0.125, DRUM[1] - 0.02))]
    steel.append(s.tube(hoop, 0.008, res=2))
    return [s.part("DarkEngine3", dark), s.part("CabHazardEngine3", hazard), s.part("CabSteelEngine3", steel)]


# --------------------------------------------------------------------------- the shelves

BOARD_T = 0.025                       # a shelf board's thickness (SewerBuilder.BuildCarShelf takes its top as bottom + 25 mm)
SHELF2_Z = 1.82                       # the second board over the van's own (van.SHELF_Z 1.40), on the same hangers
WALL_X = (-0.965, -0.695)             # the driver's wall shelves: from the lining out into the van
WALL_Y = (1.25, 2.61)                 # along the wall over the housing and the cushion (6 cells of 22 cm and the ends)
SHELF3_Z, SHELF4_Z = 1.22, 1.955      # the low board under the window's sill (van.BELT_Z), the rack over its top (WIN_TOP)


def board(n, x0, x1, y0, y1, top, lip_edge):
    """A plywood board (the grid's: <…>Shelf<n>_Board, exactly BOARD_T thick) and its lip on one edge."""
    wood = s.part(f"CabWoodShelf{n}_Board", [s.rbox((x1 - x0, y1 - y0, BOARD_T), ((x0 + x1) / 2, (y0 + y1) / 2, top - BOARD_T / 2), r=0.003, seg=1)])
    axis, at = lip_edge
    if axis == "x":
        lip = s.rbox((0.018, y1 - y0, 0.05), (at, (y0 + y1) / 2, top + 0.01), r=0.004, seg=1)
    else:
        lip = s.rbox((x1 - x0, 0.018, 0.05), ((x0 + x1) / 2, at, top + 0.01), r=0.004, seg=1)
    return wood, lip


def shelf2():
    """A second board over the van's own on its frame: rails under its edges clamped to the first's hangers from the
    headliner, its door-side end clamped to the grab pole as the first's."""
    (y0, y1), (x0, x1) = van.SHELF_Y, van.SHELF_X
    wood, lip = board(2, x0, x1, y0, y1, SHELF2_Z, ("y", y1 - 0.009))
    z = SHELF2_Z - BOARD_T
    steel = [s.rbox((x1 - x0, 0.025, 0.03), ((x0 + x1) / 2, y, z - 0.015), r=0.004, seg=1) for y in (y0 + 0.0125, y1 - 0.0125)]
    for y in (y0 + 0.02, y1 - 0.02):                     # clamps round the hangers
        steel.append(s.rbox((0.05, 0.05, 0.045), (van.HANGER_X, y, z - 0.02), r=0.006, seg=1))
    steel.append(s.rbox((0.05, y1 - y0, 0.05), (van.POLE.x - 0.025, (y0 + y1) / 2, z - 0.01), r=0.008, seg=1))
    steel.append(s.rcyl(0.026, 0.07, (van.POLE.x, van.POLE.y, z - 0.01), seg=14, r=0.005, bevel_seg=1))
    mat = s.rbox((x1 - x0 - 0.02, y1 - y0 - 0.04, 0.006), ((x0 + x1) / 2, (y0 + y1) / 2 - 0.006, SHELF2_Z - 0.001), r=0.002, seg=1)  # (under the grid: board top + 4 mm)
    return [wood, s.part("CabWoodShelf2_Lip", [lip]), s.part("CabSteelShelf2", steel), s.part("CabFloorShelf2", [mat])]


def wall_shelf(n, top):
    """A board along the driver's wall on three steel brackets, its lip on the aisle's edge: under the window's sill
    the brackets are screwed to the wall's panel, over the window's top (the wall there is glass) each hangs from the
    headliner on a rod at its aisle end."""
    (x0, x1), (y0, y1) = WALL_X, WALL_Y
    wood, lip = board(n, x0, x1, y0, y1, top, ("x", x1 - 0.009))
    steel = []
    z = top - BOARD_T
    for y in (y0 + 0.10, (y0 + y1) / 2, y1 - 0.10):
        steel.append(s.rbox((x1 - x0 - 0.03, 0.025, 0.025), ((x0 + x1) / 2 - 0.015, y, z - 0.0125), r=0.003, seg=1))
        if top < van.BELT_Z:
            steel.append(s.rbox((0.012, 0.04, 0.14), (x0 + 0.004, y, z - 0.09), r=0.003, seg=1))
            steel.append(s.tube([Vector((x0 + 0.004, y, z - 0.14)), Vector((x1 - 0.06, y, z - 0.02))], 0.008, res=1, smooth=False))
        else:
            steel.append(s.tube([Vector((x1 - 0.05, y, z - 0.02)), Vector((x1 - 0.05, y, van.CEIL_Z + 0.01))], 0.008, res=1, smooth=False))
            steel.append(s.rbox((0.05, 0.05, 0.008), (x1 - 0.05, y, van.CEIL_Z - 0.002), r=0.002, seg=1))
    mat = s.rbox((x1 - x0 - 0.04, y1 - y0 - 0.02, 0.006), ((x0 + x1) / 2 - 0.006, (y0 + y1) / 2, top - 0.001), r=0.002, seg=1)
    return [wood, s.part(f"CabWoodShelf{n}_Lip", [lip]), s.part(f"CabSteelShelf{n}", steel), s.part(f"CabFloorShelf{n}", [mat])]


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

def finish(objs, name):
    van.to_left_hand(objs)
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=False, name=name)
    return objs


def export(root):
    out = os.path.join(root, "Car")
    s.clear_scene()
    levels = [engine1(), engine2(), engine3()]
    for k, objs in enumerate(levels, 1):
        finish(objs, f"van_shredder level {k}")
    s.export_fbx(os.path.join(out, "van_shredder.fbx"), [o for lv in levels for o in lv])
    s.clear_scene()
    levels = [shelf2(), wall_shelf(3, SHELF3_Z), wall_shelf(4, SHELF4_Z)]
    for k, objs in enumerate(levels, 2):
        finish(objs, f"van_shelves shelf {k}")
    s.export_fbx(os.path.join(out, "van_shelves.fbx"), [o for lv in levels for o in lv])
    objs = finish(radio(), "van_radio")
    s.export_fbx(os.path.join(out, "van_radio.fbx"), objs)
    s.clear_scene()
    objs = finish(panic(), "van_panic")
    s.export_fbx(os.path.join(out, "van_panic.fbx"), objs)


if __name__ == "__main__":
    export(sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models"))
