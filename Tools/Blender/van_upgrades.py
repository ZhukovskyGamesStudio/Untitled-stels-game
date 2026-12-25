"""Upgrades as the minibus (van.py) wears them: the pickup's (car_upgrades.py) redone for the van's own places.

  van_shredder.fbx  the engine's three levels on the shredder under the bonnet, each a big thing of its own colour seen as
                    soon as the bonnet is up, all under the lid when it shuts: a riveted funnel of zinc sheet on the
                    hopper's rim, wear plates in its throat (Engine1); all orange, a guard of flat bars round the funnel, a
                    second motor with its belt guard and a drive cabinet on the driver's side (Engine2); a hydraulic press in yellow and black over the
                    mouth with its two rams, their red pressure bottle over the battery, a flywheel under a striped hood
                    and gold-coated teeth (Engine3; the teeth ride on the drums: VanBuilder.BuildUpgrades).
  van_crates.fbx    the team's crates in the cabinet's rack over Linus's bed (van_interior.rack), two by two: Crate1 at the
                    bottom by the workbench — always there —, then Crate2…4, one more per trunk level (CarCrates.Fitted); in a
                    bay with no crate yet a net of orange webbing (Bay2…4).
  van_radio.fbx     the pickup's radio (car_upgrades.build_radio) in the van's DIN pocket (van.RADIO_SHIFT).
  van_panic.fbx     the pickup's panic button (car_upgrades.build_panic) on the van's dash top over the glovebox
                    (van.PANIC), level, on a black wedge filling down to the dash's slope.
  van_speakers.fbx  the radio's loudspeakers in the control header over the windscreen (van_interior.header), over its blank
                    covers.
  van_recall.fbx    the teleport's second button, on the header's switch box for those behind: the mushroom under its guard,
                    a strip of ten lamps beneath it (EyeGreenCharge0…9: how far it is charged).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/van_upgrades.py -- Assets/_Game/Art/Models
      (writes <root>/Car/van_shredder|van_crates|van_radio|van_panic|van_speakers|van_recall.fbx)
Look: Tools/Blender/car_check.py <out> <root>/Car/van.fbx --extra <root>/Car/van_shredder.fbx,… [--open --hits]

The van's frame (van.py): laid out with the driver at -x and mirrored at the end like the van (van.to_left_hand), so it
drops in under the van's model at its origin. Parts the van's colours (SewerBuilder.PaintCar: Cab<X>… wears Car<X>,
CabHazard the yellow bands); the radio and the button keep the pickup's (the bench looks). Each level's objects carry
Engine<n> / Crate<n> / Bay<n> in their names (the game shows a level as a whole: CarUpgradeLook).
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import car  # noqa: E402
import car_upgrades  # noqa: E402
import meshfix  # noqa: E402
import shapes as s  # noqa: E402
import van  # noqa: E402
import van_interior as inside  # noqa: E402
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


def sheet(corners, t):
    """A flat plate of sheet metal by its corners, `t` thick towards their normal."""
    c = [Vector(p) for p in corners]
    n = (c[1] - c[0]).cross(c[2] - c[0]).normalized() * t
    bm = bmesh.new()
    lo, hi = [bm.verts.new(p) for p in c], [bm.verts.new(p + n) for p in c]
    for k in range(len(c)):
        bm.faces.new((lo[k], lo[(k + 1) % len(c)], hi[(k + 1) % len(c)], hi[k]))
    bm.faces.new(lo[::-1])
    bm.faces.new(hi)
    return bm


def onto(bm, at, along, up):
    """What is laid out flat (x along, y up, z off the face) set on a face at `at`."""
    ex = Vector(along).normalized()
    ez = ex.cross(Vector(up)).normalized()
    ey = ez.cross(ex)
    for v in bm.verts:
        v.co = Vector(at) + ex * v.co.x + ey * v.co.y + ez * v.co.z
    return bm


def striped(a, b, up, w, n):
    """A yellow plate from a to b (the middle line of its face), `w` wide, with its black slants: (plate, slants)."""
    a, b = Vector(a), Vector(b)
    half = (b - a).length / 2
    plate, slants = van_shredder.stripes(-half, half, -w / 2, w / 2, 0.0, n)
    return onto(plate, (a + b) / 2, b - a, up), [onto(m, (a + b) / 2, b - a, up) for m in slants]


# the funnel on the hopper's rim: its back board leans back as far as the scuttle behind it lets it (that leans forward,
# van.form()), its cheeks lean out, their top edges run under the lid
RIM_Z = HOP.z - 0.003                 # the rim's top
BACK_FOOT, BACK_TOP = Vector((0, HOP.y + 0.214, RIM_Z + 0.002)), Vector((0, HOP.y + 0.229, 1.052))
FRONT_Y, FRONT_Z = HOP.y - 0.250, 0.950   # the cheeks' front ends
CHEEK_X, CHEEK_LEAN = 0.336, 0.42     # a cheek's foot; how far it leans out for its height
BOARD_UP = (BACK_TOP - BACK_FOOT).normalized()
BOARD_OUT = Vector((0, -BOARD_UP.z, BOARD_UP.y))   # off the back board, over the mouth


def cheek(sx, y, z):
    """A point of a cheek's inner face."""
    return Vector((sx * (CHEEK_X + (z - RIM_Z) * CHEEK_LEAN), y, z))


def cheek_top(y):
    """How high the cheeks' top edge is at y."""
    return FRONT_Z + (BACK_TOP.z - FRONT_Z) * (y - FRONT_Y) / (BACK_TOP.y - FRONT_Y)


def funnel_edges(past=0.0):
    """The funnel's top edges, end to end and `past` it: along each cheek, along the board."""
    ends = [(cheek(sx, FRONT_Y, FRONT_Z), cheek(sx, BACK_TOP.y, BACK_TOP.z)) for sx in (-1, 1)]
    ends.append((ends[0][1], ends[1][1]))
    return [(a - (b - a).normalized() * past, b + (b - a).normalized() * past) for a, b in ends]


def engine1():
    """A funnel of zinc sheet riveted on the hopper's rim: a board leaning back behind the mouth, a cheek either side as
    high as the shut lid lets it, hemmed edges, ribs on their backs; wear plates riveted inside the throat, a riveted band
    round the box under the rim, gussets at its corners down to the bay floor."""
    zinc, steel, chrome = [], [], []
    t = 0.004
    w0, w1 = cheek(1, 0, BACK_FOOT.z).x, cheek(1, 0, BACK_TOP.z).x
    zinc.append(sheet([(-w0, *BACK_FOOT.yz), (w0, *BACK_FOOT.yz), (w1, *BACK_TOP.yz), (-w1, *BACK_TOP.yz)], -t))
    zinc += [s.tube(list(edge), 0.0055, res=1, smooth=False) for edge in funnel_edges()]                           # the hems
    zinc.append(s.rbox((2 * CHEEK_X + 0.080, 0.046, 0.0035), (0, HOP.y + 0.2445, RIM_Z + 0.001), r=0.001, seg=1))  # its foot's flange
    chrome += rivets([(x, HOP.y + 0.250, RIM_Z + 0.004) for x in (-0.36, -0.225, -0.075, 0.075, 0.225, 0.36)], "Z", 0.007)
    for sx in (-1, 1):
        o = [cheek(sx, FRONT_Y, RIM_Z + 0.002), cheek(sx, BACK_FOOT.y + 0.002, RIM_Z + 0.002), cheek(sx, BACK_TOP.y + 0.002, BACK_TOP.z), cheek(sx, FRONT_Y, FRONT_Z)]
        zinc.append(sheet(o, sx * t))
        zinc.append(s.tube([o[1], o[2]], 0.005, res=1, smooth=False))                    # the corner's seam
        zinc.append(s.rbox((0.046, 0.468, 0.0035), (sx * (CHEEK_X + 0.020), HOP.y - 0.010, RIM_Z + 0.001), r=0.001, seg=1))
        chrome += rivets([(sx * (CHEEK_X + 0.032), HOP.y + dy, RIM_Z + 0.004) for dy in (-0.21, -0.07, 0.07, 0.19)], "Z", 0.007)
        for y in (HOP.y - 0.09, HOP.y + 0.11):                                            # the ribs on its back
            top = cheek_top(y) - 0.012
            foot, high = cheek(sx, y, RIM_Z + 0.002), cheek(sx, y, top)
            zinc.append(sheet([foot, foot + Vector((sx * 0.040, 0, 0)), high + Vector((sx * 0.008, 0, 0)), high], 0.004))
    for x in (-0.18, 0.18):                                                               # …and on the board's face: pressed swages
        a, b = BACK_FOOT.lerp(BACK_TOP, 0.2), BACK_FOOT.lerp(BACK_TOP, 0.84)
        zinc.append(s.tube([Vector((x, *a.yz)), Vector((x, *b.yz))], 0.006, res=1, smooth=False))
    in_x, in_y = BOX_X - van_shredder.WALL, BOX_Y - van_shredder.WALL
    for sx in (-1, 1):                                   # the wear plates: the ends, over the shafts' spacers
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
            steel.append(van_shredder.slab(o if sy < 0 else o[::-1], *sorted((sx * (BOX_X - 0.002), sx * (BOX_X + 0.008))), r=0.0015))
    return [s.part("CabGalvEngine1", zinc), s.part("CabSteelEngine1", steel), s.part("CabChromeEngine1", chrome)]


MOTOR = Vector((-0.455, -2.470, 0.830))     # the second motor's flange (its axis along x) on the driver's side of the hopper
DRIVE = Vector((-0.955, -2.39, 0.765))    # the drive cabinet's middle, outboard of it
DRIVE_SIZE = Vector((0.19, 0.25, 0.25))


def engine2():
    """All orange: a guard of flat bars round the funnel's upper half; on the driver's side a second electric motor beside the hopper on a foot plate, the first one's twin; a
    vented belt guard past the bearings from its pulley to the back shaft; the drive cabinet that feeds it (cooling fins on
    its lid, a red switch on a yellow plate, a warning sign), two cables between them, one on to the controls."""
    paint, dark, steel, chrome, hazard, red = [], [], [], [], [], []
    unit = van_shredder.electric_motor(0.235, MOTOR.z - FLOOR - 0.010)
    for out, bms in zip((paint, dark, steel, chrome), unit):
        out += [s.place(bm, tuple(MOTOR), scale=(-1, 1, 1)) for bm in bms]   # (s.part turns the mirrored faces back out)
    steel.append(s.rbox((0.22, 0.160, 0.012), (MOTOR.x - 0.135, MOTOR.y, FLOOR + 0.005), r=0.003, seg=1))
    paint += [s.tube(list(edge), 0.0095, res=2, smooth=False) for edge in funnel_edges(0.004)]
    deep, thick = 0.052, 0.006                            # (how far down the funnel's sides the guard's flat bars reach)
    low = BACK_TOP - BOARD_UP * deep
    w0, w1 = cheek(1, 0, low.z).x, cheek(1, 0, BACK_TOP.z).x
    paint.append(sheet([(-w0, *low.yz), (w0, *low.yz), (w1, *BACK_TOP.yz), (-w1, *BACK_TOP.yz)], thick))
    steel += van_shredder.hexes([(x, low.y + 0.012 - thick, low.z + 0.017) for x in (-0.30, -0.10, 0.10, 0.30)], "-Y", 0.008, 0.005)
    for sx in (-1, 1):
        y0, y1 = FRONT_Y + 0.004, BACK_TOP.y - 0.004
        foot = lambda y: max(cheek_top(y) - deep, RIM_Z + 0.004 + 0.4 * max(0.0, FRONT_Y + 0.03 - y))
        o = [cheek(sx, y0, foot(y0)), cheek(sx, y0 + 0.150, foot(y0 + 0.150)), cheek(sx, y1, foot(y1)), cheek(sx, y1, cheek_top(y1)), cheek(sx, y0, cheek_top(y0))]
        paint.append(sheet(o, -sx * thick))
    # the belt guard: a pan with a round end over the pulley and over the back shaft, a flange's lip, louvres, bolts
    near = -(BOX_X + van_shredder.BEARING_X + 0.004)
    def pan(r, a, b, bevel):
        o = [(BACK.y + r * math.cos(math.radians(t)), BACK.z + r * math.sin(math.radians(t))) for t in range(-90, 91, 15)]
        o += [(MOTOR.y + r * math.cos(math.radians(t)), MOTOR.z + r * math.sin(math.radians(t))) for t in range(90, 271, 15)]
        return van_shredder.slab(o, b, a, r=bevel)
    paint += [pan(0.080, near, near - 0.008, 0.002), pan(0.070, near - 0.004, near - 0.040, 0.007)]
    rise = (MOTOR.z - BACK.z) / (BACK.y - MOTOR.y)
    for k in range(6):                                   # its louvres, seen from above
        at = BACK.y - 0.020 - 0.0235 * k
        dark.append(s.rbox((0.022, 0.009, 0.004), (near - 0.022, at, BACK.z + 0.0705 + rise * (BACK.y - at)), r=0.001, seg=1, rot=(-math.atan(rise), 0, 0)))
    steel.append(s.rcyl(0.016, 0.03, (MOTOR.x + 0.010, MOTOR.y, MOTOR.z), axis="X", seg=12, r=0.002, bevel_seg=1))
    steel.append(s.rcyl(0.016, 0.03, (near + 0.008, BACK.y, BACK.z), axis="X", seg=12, r=0.002, bevel_seg=1))
    # the drive cabinet: a cast box on feet, a lid with a lip, its heat sink in the lid's back half, the switch before it
    d, h = DRIVE, DRIVE_SIZE / 2
    top = d.z + h.z
    paint.append(s.rbox(tuple(DRIVE_SIZE), tuple(d), r=0.012, seg=2))
    paint.append(s.rbox((2 * h.x + 0.012, 2 * h.y + 0.012, 0.022), (d.x, d.y, top - 0.006), r=0.006, seg=2))
    for sx in (-1, 1):
        steel.append(s.rbox((0.030, 2 * h.y + 0.040, d.z - h.z - FLOOR + 0.008), (d.x + sx * 0.065, d.y, (d.z - h.z + FLOOR) / 2), r=0.002, seg=1))
    dark.append(s.rbox((0.160, 0.130, 0.008), (d.x, d.y + 0.045, top + 0.006), r=0.002, seg=1))
    for k in range(9):
        dark.append(s.rbox((0.006, 0.124, 0.026), (d.x - 0.072 + 0.018 * k, d.y + 0.045, top + 0.020), r=0.002, seg=1))
    hazard.append(s.rbox((0.058, 0.058, 0.004), (d.x - 0.044, d.y - 0.072, top + 0.0055), r=0.002, seg=1))
    red.append(s.rcyl(0.021, 0.012, (d.x - 0.044, d.y - 0.072, top + 0.012), seg=18, r=0.003, bevel_seg=1))
    red.append(s.rbox((0.011, 0.040, 0.012), (d.x - 0.044, d.y - 0.072, top + 0.022), r=0.003, seg=1, rot=(0, 0, 0.5)))
    tri = van_shredder.slab([(-0.024, 0.0), (0.024, 0.0), (0.0, 0.042)], 0.0, 0.002)
    for v in tri.verts:
        v.co = Vector((d.x + 0.044 + v.co.y, d.y - 0.092 + v.co.z, top + 0.0045 + v.co.x))
    hazard.append(tri)
    dark.append(s.rbox((0.004, 0.015, 0.0012), (d.x + 0.044, d.y - 0.072, top + 0.0067), r=0.0, seg=1))
    dark.append(s.rcyl(0.0024, 0.0012, (d.x + 0.044, d.y - 0.084, top + 0.0067), seg=8, r=0.0))
    chrome += van_shredder.hexes([(d.x + a * (h.x - 0.006), d.y + b * (h.y - 0.006), top + 0.004) for a in (-1, 1) for b in (-1, 1)], "Z", 0.006, 0.004)
    # the cables: from the cabinet's side to the motor's terminals, from the terminals to the control box's front
    out = van_shredder.gland(0.0, -1) + MOTOR
    for dy, lift in ((-0.050, 0.0), (0.002, 0.012)):
        a = Vector((d.x + h.x, d.y + dy, top - 0.060))
        b = out + Vector((-0.040, -0.034 + 0.7 * (dy + 0.050), 0.002))              # (into the terminal box's outer side)
        for at, w in ((a, 0.004), (b, -0.004)):
            chrome.append(s.rcyl(0.0145, 0.018, tuple(at + Vector((w, 0, 0))), axis="X", seg=6, r=0.002, bevel_seg=1))
        dark.append(s.tube([a, a + Vector((0.040, 0, 0.012 + lift)), a.lerp(b, 0.5) + Vector((0, 0, 0.040 + lift)), b + Vector((-0.036, 0, 0.010 + lift)), b], 0.0095, res=3, segments_per=7))
    to = Vector((HOP.x + van_shredder.BOX_AT.x - 0.03, HOP.y + van_shredder.BOX_AT.y - 0.052, FLOOR + 0.205))
    dark.append(s.tube([out, out + Vector((-0.004, 0.030, -0.004)), to + Vector((0, -0.028, -0.012)), to], 0.007, res=1, segments_per=5))
    return [s.part("CabOrangeEngine2", paint), s.part("DarkEngine2", dark), s.part("CabSteelEngine2", steel), s.part("CabChromeEngine2", chrome),
            s.part("CabHazardEngine2", hazard), s.part("CabRedEngine2", red)]


RAM_X = 0.440                         # the press's rams run outside the funnel's cheeks
RAM_FOOT = Vector((0, -2.585, 0.944)) # the pin at their front ends
RAM_R = 0.024
BOTTLE = Vector((0.735, -2.50, 0.882))    # the pressure bottle's middle, over the battery
BOTTLE_R = 0.042


def teeth(centre, side, n):
    """Gold caps over one drum's hooks: the land's end, the tip, down its front face, a little proud of the hard facing."""
    gold = []
    r0, r1, way = van_shredder.ROOT_R, van_shredder.TIP_R, side
    for k, x in enumerate(van_shredder.disc_xs(side)):
        phase = k * (360 / van_shredder.HOOKS) / 4.5 + (0 if side > 0 else 11)     # (as van_shredder.drum lays its hooks)
        for h in range(van_shredder.HOOKS):
            def at(deg, r):
                a = way * math.radians(phase + (360 / van_shredder.HOOKS) * h + deg)
                return centre.y + r * math.cos(a), centre.z + r * math.sin(a)
            o = [at(27, r1 - 0.0125), at(33, r1 - 0.0032), at(48, r1 + 0.0002), at(60, r1 + 0.0004), at(73.4, r1 + 0.0004),
                 at(71.2, r0 + 0.36 * (r1 - r0)), at(62.0, r0 + 0.36 * (r1 - r0)), at(46, r1 - 0.0200)]
            half = van_shredder.DISC_T / 2 + 0.0011
            gold.append(van_shredder.slab(o if way > 0 else o[::-1], x - half, x + half, r=0.0))
    return s.part(f"CabGoldEngine3Teeth{n}", gold)


def engine3():
    """A hydraulic press over the mouth, parked over the funnel's back board: a ribbed plate in yellow and black with a
    toothed lower edge, hung from a shaft through the cheeks, a lever and a ram either side of them, the red pressure bottle
    over the battery that drives them; a black band round the box's foot; a flywheel on the front shaft's end under a
    striped hood; gold caps on the drums' teeth."""
    cast, dark, hazard, steel, chrome, red = [], [], [], [], [], []
    # its shaft through the cheeks; the plate hangs from it, near upright: the loot heaps up before it (Shredder.RoomBack)
    pin = BACK_FOOT + BOARD_UP * 0.104 + BOARD_OUT * 0.026
    steel.append(s.rcyl(0.0115, 2 * RAM_X + 0.040, (0, *pin.yz), axis="X", seg=16, r=0.002, bevel_seg=1))
    swing = math.radians(6)
    down = Vector((0, -math.sin(swing), -math.cos(swing)))
    out = Vector((0, -math.cos(swing), math.sin(swing)))
    wide = 2 * cheek(1, 0, RIM_Z + 0.016).x - 0.030
    def hung(size, x, along, off, r=0.003, **more):
        """A box of the press by how far down the plate and how far off its middle it sits."""
        return s.rbox(size, (x, *(pin + down * along + out * off).yz), r=r, seg=1, rot=(-swing, 0, 0), **more)
    cast.append(hung((wide, 0.020, 0.094), 0, 0.049, 0.0))
    cast.append(hung((wide, 0.040, 0.014), 0, 0.010, 0.010))                       # its upper and lower flanges, the ribs between them
    cast.append(hung((wide, 0.044, 0.016), 0, 0.090, 0.012))
    for k in range(4):
        cast.append(hung((0.014, 0.034, 0.078), wide * (k / 3 - 0.5) * 0.965, 0.050, 0.012))
    for x in (-0.20, 0.20):                              # the knuckles round the shaft
        cast.append(s.rcyl(0.019, 0.070, (x, *pin.yz), axis="X", seg=16, r=0.003, bevel_seg=1))
    for k in range(3):                                   # the striped panels between the ribs, the steel teeth under them
        x = wide * ((k + 0.5) / 3 - 0.5) * 0.965
        plate, slants = striped(*(pin + down * 0.050 + out * 0.0110 + Vector((x + w * (wide * 0.965 / 6 - 0.009), 0, 0)) for w in (-1, 1)), -down, 0.064, 4)
        hazard.append(plate)
        dark += slants
    for k in range(12):
        steel.append(hung((0.026, 0.026, 0.018), wide * ((k + 0.5) / 12 - 0.5), 0.103, 0.010, taper=(1, 1)))
    eye = Vector((0, pin.y - 0.052, pin.z - 0.036))
    for sx in (-1, 1):
        x = sx * RAM_X
        cast.append(s.rcyl(0.017, 0.022, (sx * (cheek(1, 0, pin.z).x + 0.012), *pin.yz), axis="X", seg=16, r=0.002, bevel_seg=1))   # the bush in the cheek, its flange inside
        cast.append(s.rcyl(0.021, 0.012, (sx * (cheek(1, 0, pin.z).x - 0.010), *pin.yz), axis="X", seg=16, r=0.002, bevel_seg=1))
        d = (eye - pin).normalized()
        n = Vector((0, -d.z, d.y))
        arm = [pin - d * 0.016 + n * 0.012, pin - d * 0.016 - n * 0.012, eye + d * 0.012 - n * 0.010, eye + d * 0.012 + n * 0.010]
        for off in (-0.014, 0.014):
            cast.append(van_shredder.slab([(p.y, p.z) for p in arm], x + off - 0.004, x + off + 0.004, r=0.001))
        steel += [s.rcyl(0.008, 0.044, (x, *eye.yz), axis="X", seg=12, r=0.002, bevel_seg=1), s.rcyl(0.008, 0.074, (x, *RAM_FOOT.yz), axis="X", seg=12, r=0.002, bevel_seg=1)]
        a, b = Vector((x, *RAM_FOOT.yz)), Vector((x, *eye.yz))
        run = (b - a).normalized()
        def along(r, p, q, bevel=0.003):
            return car.orient(s.rcyl(r, q - p, seg=20, r=bevel, bevel_seg=1), run, a + run * (p + q) / 2)
        chrome.append(along(0.0125, 0.18, (b - a).length - 0.010, 0.001))
        chrome.append(s.rcyl(0.015, 0.018, tuple(b), axis="X", seg=16, r=0.002, bevel_seg=1))
        hazard.append(along(RAM_R, 0.020, 0.225))
        dark += [along(RAM_R + 0.0025, 0.014, 0.036, 0.002), along(RAM_R + 0.0025, 0.206, 0.232, 0.002)]
        cast.append(s.rcyl(0.018, 0.024, tuple(a), axis="X", seg=16, r=0.002, bevel_seg=1))
        cast.append(s.rbox((0.100, 0.052, 0.010), (sx * 0.420, RAM_FOOT.y, 0.9095), r=0.002, seg=1))                             # the foot's bracket under the rim's fold
        for off in (-0.030, 0.030):
            cast.append(s.rbox((0.007, 0.038, 0.046), (x + off, RAM_FOOT.y, 0.932), r=0.002, seg=1))
    # the pressure bottle on its cradle over the battery, its valve and gauge, the hoses to the rams
    c, r = BOTTLE, BOTTLE_R
    half = 0.130
    red.append(s.lathe([(0.0, -half), (r * 0.45, -half + 0.004), (r * 0.80, -half + 0.017), (r, -half + 0.042), (r, half - 0.042), (r * 0.80, half - 0.017),
                        (r * 0.45, half - 0.004), (0.0, half)], seg=26, axis="X", loc=tuple(c)))
    for x in (c.x - 0.066, c.x + 0.066):
        steel.append(s.rcyl(r + 0.003, 0.020, (x, c.y, c.z), axis="X", seg=26, r=0.001, bevel_seg=1))
    for sy in (-1, 1):
        steel.append(s.rbox((0.316, 0.016, 0.012), (0.7035, c.y + sy * 0.030, c.z - 0.0345), r=0.002, seg=1))
    for x in (0.5555, 0.8515):
        steel.append(s.rbox((0.014, 0.176, 0.012), (x, c.y, c.z - 0.043), r=0.002, seg=1))
        for sy in (-1, 1):
            steel.append(s.rbox((0.014, 0.014, c.z - 0.043 - FLOOR + 0.006), (x, c.y + sy * 0.081, (c.z - 0.043 + FLOOR) / 2), r=0.002, seg=1))
    valve = Vector((c.x - half - 0.012, c.y, c.z))
    chrome.append(s.rbox((0.034, 0.036, 0.036), tuple(valve), r=0.003, seg=1))
    chrome.append(s.rcyl(0.007, 0.018, tuple(valve + Vector((0, 0, 0.024))), seg=8, r=0.001, bevel_seg=1))
    chrome.append(s.rcyl(0.021, 0.014, tuple(valve + Vector((0, 0, 0.038))), seg=20, r=0.003, bevel_seg=1))
    dark.append(s.rcyl(0.0165, 0.002, tuple(valve + Vector((0, 0, 0.0455))), seg=20, r=0.0))
    behind, low = -2.131, 0.838                          # behind the box, under the rim's fold, over the conduit
    ports = [Vector((sx * (RAM_X + RAM_R), RAM_FOOT.y + 0.050, RAM_FOOT.z + 0.008)) for sx in (1, -1)]
    lines = [[ports[0], ports[0] + Vector((0.022, 0.002, 0)), Vector((0.545, -2.530, 0.918)), valve + Vector((-0.026, -0.010, 0.006)), valve + Vector((-0.014, -0.008, 0.002))],
             [ports[1], ports[1] + Vector((-0.018, 0.012, 0)), Vector((-0.480, -2.420, 0.945)), Vector((-0.452, -2.200, 0.900)), Vector((-0.420, -2.140, 0.850)), Vector((-0.340, behind, low)), Vector((-0.170, behind, low)),
              Vector((0.170, behind, low)), Vector((0.340, behind, low)), Vector((0.440, -2.145, 0.862)), Vector((0.500, -2.200, 0.925)), Vector((0.570, -2.340, 0.945)), valve + Vector((-0.002, 0.050, 0.012)), valve + Vector((0, 0.014, 0.002))]]
    for line in lines:
        dark.append(s.tube(line, 0.0085, res=1, segments_per=4))
        chrome.append(car.orient(s.rcyl(0.012, 0.016, seg=6, r=0.001, bevel_seg=1), line[1] - line[0], line[0] + (line[1] - line[0]).normalized() * 0.006))
        chrome.append(car.orient(s.rcyl(0.012, 0.016, seg=6, r=0.001, bevel_seg=1), line[-1] - line[-2], line[-1] - (line[-1] - line[-2]).normalized() * 0.008))
    # the foot's band, the flywheel past the gears' cover on the door side
    dark.append(band(FLOOR + 0.012, FLOOR + 0.090, 0.013))
    steel += van_shredder.hexes([(-(BOX_X + 0.012), HOP.y + dy, FLOOR + 0.052) for dy in (-0.12, 0.0, 0.12)], "-X", 0.008, 0.005)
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
    return [s.part("CabGraphiteEngine3", cast), s.part("DarkEngine3", dark), s.part("CabHazardEngine3", hazard), s.part("CabSteelEngine3", steel),
            s.part("CabChromeEngine3", chrome), s.part("CabRedEngine3", red), teeth(BACK, 1, ""), teeth(FRONT, -1, 2)]


# --------------------------------------------------------------------------- the crates

PLY = 0.012                           # the plywood's thickness


def bay(n):
    """The n-th bay of the rack (from 1: the lower row from the workbench on, then the upper): along the car, up, its front's x."""
    j, k = divmod(n - 1, 2)
    y0, z0 = inside.RACK_Y + k * inside.BAY_W + 0.034, inside.RACK_Z + j * inside.BAY_H + 0.0085
    return y0, y0 + inside.BAY_W - 0.038, z0, z0 + inside.BAY_H - 0.052, inside.WALL - inside.RACK_DEEP


def crate(n):
    """A plywood crate in its bay: boards, slotted steel angles on its upright edges, a batten round it, its lid's strap
    and hasp, a hand hole with a steel rim and a stencilled number plate on the front."""
    y0, y1, z0, z1, front = bay(n)
    x0, x1 = front + 0.008, inside.WALL - 0.080                # (the wall leans in over the upper row)
    cx, cy, h, d = (x0 + x1) / 2, (y0 + y1) / 2, z1 - z0, y1 - y0
    lid = 0.016
    body = s.rbox((x1 - x0, d, h - lid - 0.004), (cx, cy, z0 + (h - lid - 0.004) / 2), r=0.003, seg=1)
    hole = s.rbox((0.05, 0.115, 0.036), (x0, cy, z0 + h * 0.66), r=0.016, seg=3)
    wood = [s.boolean(body, s.copy(hole)), s.rbox((x1 - x0 + 0.006, d + 0.006, lid), (cx, cy, z1 - lid / 2), r=0.004, seg=1)]
    dark = [s.rbox((0.002, d - 0.02, 0.005), (x0 + 0.0002, cy, z1 - lid - 0.002), r=0.0, seg=1)]                # the shadow under the lid
    dark.append(s.rbox((0.004, 0.110, 0.032), (x0 + 0.022, cy, z0 + h * 0.66), r=0.0, seg=1))                   # the hole's dark inside
    for k in range(5):                                         # the slots of the angles on its front's ends
        for y in (y0 + 0.0165, y1 - 0.0165):
            dark.append(s.rbox((0.0016, 0.012, 0.0060), (x0 - 0.0026, y, z0 + 0.043 + 0.05 * k), r=0.0, seg=1))
    battens = [s.rbox((0.010, d - 0.076, 0.036), (x0 - 0.003, cy, z), r=0.003, seg=1) for z in (z0 + 0.030, z1 - lid - 0.030)]
    steel, chrome = [], []
    for y, sy in ((y0, 1), (y1, -1)):
        steel.append(s.rbox((0.003, 0.034, h - lid - 0.008), (x0 - 0.0010, y + sy * 0.0165, z0 + (h - lid) / 2), r=0.001, seg=1))
        steel.append(s.rbox((0.034, 0.003, h - lid - 0.008), (x0 + 0.0160, y - sy * 0.0010, z0 + (h - lid) / 2), r=0.001, seg=1))
        chrome += [s.rcyl(0.0045, 0.004, (x0 - 0.0028, y + sy * 0.018, z), axis="X", seg=8, r=0.0015, bevel_seg=1) for z in (z0 + 0.018, z0 + h * 0.36, z0 + h * 0.62, z1 - 0.036)]
    rim = s.rbox((0.004, 0.142, 0.062), (x0 - 0.0008, cy, z0 + h * 0.66), r=0.0015, seg=1)
    steel.append(s.boolean(rim, hole))
    steel += [s.rbox((0.004, 0.030, 0.050), (x0 - 0.0100, cy, z1 - 0.022), r=0.001, seg=1), s.rbox((0.016, 0.030, 0.004), (x0 - 0.002, cy, z1 + 0.0008), r=0.001, seg=1)]
    chrome.append(s.rcyl(0.006, 0.014, (x0 - 0.0130, cy, z1 - 0.036), axis="X", seg=10, r=0.002, bevel_seg=1))
    plate = [s.rbox((0.002, 0.090, 0.052), (x0 - 0.0008, cy, z0 + h * 0.33), r=0.0005, seg=1)]
    ink = []                                                   # its number, stencilled: bars as on a jerrycan
    for k in range(n):
        ink.append(s.rbox((0.0012, 0.008, 0.032), (x0 - 0.0020, cy + (k - (n - 1) / 2) * 0.016, z0 + h * 0.33), r=0.0, seg=1))
    return [s.part(f"CabPlyCrate{n}", wood + battens), s.part(f"CabSteelCrate{n}", steel), s.part(f"CabChromeCrate{n}", chrome), s.part(f"CabHoleCrate{n}", dark + ink),
            s.part(f"CabEnamelCrate{n}", plate)]


def net(n):
    """The net over a bay with no crate in it: orange webbing hooked to the rack."""
    y0, y1, z0, z1, front = bay(n)
    y0, y1, z0, z1, x = y0 - 0.018, y1 + 0.018, z0 - 0.002, z1 + 0.030, front + 0.010 + 0.003 * (n % 2)     # (beside its neighbour's, not in it)
    web, hooks = [], []
    for k in range(6):
        y, z = y0 + (y1 - y0) * k / 5, z0 + (z1 - z0) * k / 5
        slack = 0.010 * math.sin(math.pi * k / 5)
        web.append(s.tube([Vector((x, y, z0)), Vector((x + slack, y, (z0 + z1) / 2 - 0.004)), Vector((x, y, z1))], 0.0042, res=2, segments_per=4))
        web.append(s.tube([Vector((x, y0, z)), Vector((x + slack, (y0 + y1) / 2, z - 0.006)), Vector((x, y1, z))], 0.0042, res=2, segments_per=4))
        hooks += [s.ball(0.0065, p, seg=8) for p in ((x, y, z0), (x, y, z1))]
    return [s.part(f"CabStrapBay{n}", web), s.part(f"CabSteelBay{n}", hooks)]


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


def speakers():
    """Two round loudspeakers with steel bars before their cones, over the header's blank covers."""
    f, out = inside.HeaderFace, inside.SPEAKERS_OUT
    inside.PARTS.clear()
    for x in inside.SPEAKERS_X:
        f.disc("Accent", 0.103, 0.022, x, 0.0, out + 0.008, seg=40)
        f.disc("CabHole", 0.088, 0.004, x, 0.0, out + 0.018, seg=40)
        inside.add("CabGraphite", van.car.orient(s.lathe([(0.084, 0.0), (0.084, 0.0034), (0.072, 0.0056), (0.030, -0.001), (0.0, -0.001)], seg=32), f.OUT, f.at(x, 0.0, out + 0.0213)))
        f.disc("CabSpeaker", 0.028, 0.006, x, 0.0, out + 0.0233, seg=20)
        for k in range(7):
            u = -0.072 + 0.024 * k
            half = math.sqrt(max(0.0, 0.091 ** 2 - u * u))
            f.wire("CabSteel", [(x - half, u, out + 0.0275), (x + half, u, out + 0.0275)], 0.0026)
        f.screws([(x + 0.096 * math.cos(a), 0.096 * math.sin(a)) for a in (math.radians(45 + 90 * k) for k in range(4))], out + 0.020)
    return inside.collect("_Speakers")


def recall():
    """The button under its hinged guard on the switch box, a strip of ten little lamps beneath it."""
    f, x, u, out = inside.HeaderFace, inside.BUTTON_X, 0.018, inside.BUTTON_OUT + 0.010
    inside.PARTS.clear()
    f.plate("CabGrey", 0.176, 0.160, x, 0.0, 0.010, out + 0.004)
    f.screws([(x + 0.078 * a, 0.070 * b) for a in (-1, 1) for b in (-1, 1)], out + 0.010)
    f.disc("Accent", 0.050, 0.016, x, u, out + 0.014, seg=32)
    f.disc("CabTin", 0.036, 0.024, x, u, out + 0.024, seg=28)
    inside.add("CabRed", van.car.orient(s.lathe([(0.0, 0.0), (0.033, 0.0), (0.036, 0.008), (0.033, 0.020), (0.020, 0.030), (0.0, 0.033)], seg=24), f.OUT, f.at(x, u, out + 0.035)))
    for y in (-0.062, 0.062):                                  # the guard: two bows and a yellow bar over the button
        f.wire("CabHazard", [(x + y, u - 0.044, out + 0.008), (x + y, u - 0.040, out + 0.082), (x + y, u + 0.040, out + 0.082), (x + y, u + 0.044, out + 0.008)], 0.0045, res=2)
    f.wire("CabHazard", [(x - 0.062, u + 0.030, out + 0.082), (x + 0.062, u + 0.030, out + 0.082)], 0.0040, res=2)
    f.plate("CabHole", 0.150, 0.018, x, -0.056, 0.006, out + 0.009, 0.001)
    objs = inside.collect("_Recall")
    for k in range(10):
        inside.add(f"EyeGreenCharge{k}", s.ball(0.0048, tuple(f.at(x - 0.063 + 0.014 * k, -0.056, out + 0.0125)), seg=8))
    return objs + inside.collect()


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
    levels = [crate(n) for n in range(1, 5)] + [net(n) for n in range(2, 5)]
    for k, objs in enumerate(levels, 1):
        finish(objs, f"van_crates {k}", hung=True)
    s.export_fbx(os.path.join(out, "van_crates.fbx"), [o for lv in levels for o in lv])
    objs = finish(radio(), "van_radio")
    s.export_fbx(os.path.join(out, "van_radio.fbx"), objs)
    s.clear_scene()
    objs = finish(panic(), "van_panic")
    s.export_fbx(os.path.join(out, "van_panic.fbx"), objs)
    for name, make in (("van_speakers", speakers), ("van_recall", recall)):
        s.clear_scene()
        s.export_fbx(os.path.join(out, name + ".fbx"), finish(make(), name, hung=True))


if __name__ == "__main__":
    export(sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models"))
