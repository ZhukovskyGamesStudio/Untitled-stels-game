"""The operations room (Docs/BunkerCamp.md §4.5): the AI's terminal where the errands come from (the game hangs a "!"
over it — nothing tall above the console), the progress board and what grows round them with the camp stage.

  0  bunker_ops_console       the AI terminal: a pre-war control desk in a plywood-and-rusty-steel frame, a big CRT,
                              the console keyboard, a dot-matrix printer feeding the errand slip to the floor, a goose-neck
                              microphone, a small loudspeaker
  0  bunker_ops_board         the progress board: a plywood pinboard (1.4 x 1.1 m) of printed slips in rows, string
  1  bunker_ops_screens       beside the console: a pole with a second CRT and the AI's horn speaker on top
  2  bunker_ops_monitor_rack  a slotted-angle stand of four CRTs beside the board
  3  bunker_ops_map_table     an old door on trestles with a city map, weights on the corners, a clamp lamp

Every piece: origin on the floor in its middle, front -Y, the wall (where there is one) at +Y — its y is in each docstring.
Helpers come from bunker_ai.py (crt, keyboard, ribbon, cable, bundle, horn, pip, slotted_upright).

    blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_ops.py -- <root> [names]
"""
import math
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_parts as bp  # noqa: E402
import shapes as s  # noqa: E402
from bunker_ai import bundle, cable, crt, horn, keyboard, mixed_uprights, pip, prism, ribbon, tf  # noqa: E402


def mug(k, loc, name="Enamel"):
    """An enamel mug with its handle."""
    x, y, z = loc
    k.add(name, s.lathe([(0.0, 0.0), (0.04, 0.0), (0.042, 0.004), (0.042, 0.095), (0.038, 0.096), (0.036, 0.02), (0.0, 0.02)], seg=14, loc=loc))
    k.add(name, cable([(x + 0.04, y, z + 0.08), (x + 0.07, y, z + 0.07), (x + 0.07, y, z + 0.03), (x + 0.04, y, z + 0.02)], 0.006, sides=5, per=2))


def bunker_ops_console():
    """Stage 0 — the AI terminal (1.6 x 0.78 m, desk at 0.77 m, the CRT's top at ~1.35 m; the wall at y = +0.42; clear
    above for the game's "!"). Real thing: a pre-war control console (an off-white composite wedge with a graphite
    keyboard deck, toggles and amber status pips) bolted into a desk the team built — plywood top and side cheeks
    edged with rusty angle iron, a riveted rusty modesty sheet — a big amber CRT on the console's back shelf, a beige
    dot-matrix printer on the right whose tractor-feed slip runs over the desk edge and pools on the floor, a fan-fold
    stack under the desk feeding it, a goose-neck microphone on a heavy base, a small loudspeaker, a mug, cables down to
    the floor. From 3-5 m: a wide low desk with a pale console and a big glowing screen, a white paper tongue to the floor."""
    k = bp.Kit()
    W, D, HT = 1.6, 0.78, 0.77
    y0, y1 = -D / 2 + 0.02, D / 2 + 0.02          # the desk from the front edge to the wall
    yc = (y0 + y1) / 2
    # the desk: plywood cheeks and top, rusty angle-iron edges, a riveted rusty modesty sheet at the back
    for sx in (-1, 1):
        k.add("Plywood", s.rbox((0.024, D - 0.02, HT - 0.025), (sx * (W / 2 - 0.03), yc, (HT - 0.025) / 2), r=0.004, seg=1))
        k.add("Rust", bp.angle_iron((sx * (W / 2 - 0.03), y0 + 0.02, 0.0), (sx * (W / 2 - 0.03), y0 + 0.02, HT - 0.03), 0.04, 0.004,
                                    0.0 if sx < 0 else math.pi / 2))
        k.add("Rust", bp.angle_iron((sx * (W / 2 - 0.03), y0 + 0.03, 0.02), (sx * (W / 2 - 0.03), y1 - 0.03, 0.02), 0.04, 0.004,
                                    0.0 if sx < 0 else math.pi / 2))
    k.add("Plywood", s.rbox((W, D, 0.025), (0, yc, HT - 0.0125), r=0.004, seg=2))
    k.add("Rust", bp.angle_iron((-W / 2 + 0.01, y0 + 0.0, HT - 0.02), (W / 2 - 0.01, y0 + 0.0, HT - 0.02), 0.03, 0.003))
    k.add("Rust", s.rbox((W - 0.1, 0.004, 0.5), (0, y1 - 0.05, 0.4), r=0.0015, seg=1))
    k.add("Metal", bp.rivets([(x, y1 - 0.053, z) for x in (-0.7, -0.35, 0.0, 0.35, 0.7) for z in (0.18, 0.62)], 0.007))
    # the pre-war console wedge across the middle
    cx0, cx1 = -0.48, 0.32
    prof = [(-0.3, HT - 0.002), (0.18, HT - 0.002), (0.18, HT + 0.14), (0.02, HT + 0.14), (-0.3, HT + 0.05)]
    k.add("Composite", prism(prof, cx0, cx1, r=0.02, seg=2))
    slope = math.atan2(0.09, 0.32)
    k.add("Graphite", s.rbox((cx1 - cx0 - 0.08, 0.3, 0.012), ((cx0 + cx1) / 2, -0.14, HT + 0.095), r=0.006, seg=1, rot=(slope, 0, 0)))
    keyboard(k, ((cx0 + cx1) / 2 - 0.04, -0.15, HT + 0.098), w=0.5, d=0.18, tilt=slope, case="Graphite", keys="Composite")
    for i in range(3):   # toggles and pips on the top strip, left of the screen
        x = cx0 + 0.05 + i * 0.045
        k.add("Metal", bp.rod((x, 0.06, HT + 0.14), (x, 0.045, HT + 0.165), 0.004, 6))
        k.add("Dark", s.rcyl(0.009, 0.006, (x, 0.06, HT + 0.142), seg=8, r=0.0))
        pip(k, (x, 0.11, HT + 0.142), 0.005, "Z")
    # the big CRT on the console's back shelf
    crt(k, (0.02, 0.1, HT + 0.14), w=0.5, yaw=0.0)
    # the dot-matrix printer on the right, the slip over the edge to the floor, the fan-fold stack under the desk
    px, py = 0.56, 0.02
    k.add("Enamel", s.rbox((0.42, 0.3, 0.1), (px, py, HT + 0.05), r=0.012, seg=2))
    k.add("Graphite", s.rbox((0.36, 0.16, 0.03), (px, py + 0.05, HT + 0.105), r=0.008, seg=1, rot=(-0.12, 0, 0)))
    k.add("Glass", s.rbox((0.3, 0.1, 0.006), (px, py + 0.04, HT + 0.124), r=0.002, seg=1, rot=(-0.12, 0, 0)))
    k.add("Dark", s.rbox((0.3, 0.02, 0.012), (px, py - 0.085, HT + 0.098), r=0.003, seg=1))
    for sx in (-1, 1):
        k.add("Graphite", s.rcyl(0.014, 0.025, (px + sx * 0.22, py - 0.06, HT + 0.07), axis="X", seg=10, r=0.003, bevel_seg=1))
    pip(k, (px + 0.16, py - 0.152, HT + 0.06), 0.004)
    PW = 0.24
    k.add("Paper", ribbon([(px, py - 0.08, HT + 0.105), (px, py - 0.2, HT + 0.06), (px + 0.005, y0 + 0.05, HT + 0.003),
                           (px + 0.01, y0 - 0.015, HT - 0.02), (px + 0.02, y0 - 0.04, HT - 0.3), (px + 0.03, y0 - 0.06, 0.15),
                           (px + 0.04, y0 - 0.1, 0.02), (px + 0.06, y0 - 0.25, 0.004), (px + 0.1, y0 - 0.42, 0.003),
                           (px + 0.13, y0 - 0.5, 0.03)], PW, 0.0012, side=(1, 0, 0), n=30))
    k.add("Paper", s.rbox((PW + 0.01, 0.3, 0.14), (px, y1 - 0.24, 0.07 + 0.0), r=0.004, seg=1))       # the fan-fold stack
    k.add("Dark", [s.rbox((PW + 0.012, 0.302, 0.002), (px, y1 - 0.24, 0.02 + i * 0.025), r=0.0, seg=1) for i in range(5)])
    k.add("Paper", ribbon([(px, y1 - 0.24, 0.14), (px, y1 - 0.09, 0.3), (px, y1 - 0.08, HT - 0.06), (px, y1 - 0.12, HT + 0.06),
                           (px, py + 0.14, HT + 0.09)], PW, 0.0012, side=(1, 0, 0), n=16))
    # the goose-neck microphone on its heavy base
    mx, my = -0.62, -0.17
    k.add("Graphite", s.rcyl(0.065, 0.028, (mx, my, HT + 0.014), seg=18, r=0.008))
    k.add("Metal", s.rbox((0.02, 0.012, 0.008), (mx + 0.03, my - 0.04, HT + 0.03), r=0.002, seg=1))
    neck = [(mx, my + 0.01, HT + 0.025), (mx, my + 0.02, HT + 0.22), (mx + 0.03, my - 0.04, HT + 0.36), (mx + 0.09, my - 0.12, HT + 0.38)]
    k.add("Metal", cable(neck, 0.0065, sides=6, per=5))
    head = s.loft([(0.0, 0.014, 0.014, 2), (0.025, 0.02, 0.02, 2), (0.09, 0.022, 0.022, 2), (0.1, 0.016, 0.016, 2)], seg=12)
    k.add("Graphite", tf([head], neck[-1], (math.radians(115), 0, -0.6)))     # the capsule, its end toward the speaker
    k.add("Rubber", cable([(mx - 0.03, my + 0.06, HT + 0.012), (mx - 0.05, 0.2, HT + 0.006), (-0.72, 0.36, HT + 0.006), (-0.74, y1 - 0.02, HT - 0.1)],
                          0.004, sides=5, per=3))
    # a small loudspeaker (the AI's voice at stage 0) and a mug
    lx, ly = -0.64, 0.22
    k.add("Wood", s.rbox((0.18, 0.16, 0.26), (lx, ly, HT + 0.13), r=0.006, seg=2))
    k.add("Rubber", s.lathe([(0.0, -0.002), (0.066, 0.0), (0.068, 0.011), (0.053, 0.014)], seg=18, axis="-Y", loc=(lx, ly - 0.08, HT + 0.12)))
    k.add("Dark", s.lathe([(0.057, 0.006), (0.026, 0.022), (0.0, 0.026)], seg=14, axis="-Y", loc=(lx, ly - 0.08, HT + 0.12)))
    mug(k, (0.34, -0.25, HT))
    # cables: from the console's back down the wall to the floor, the CRT's lead
    bundle(k, [(-0.1, 0.19, HT + 0.06), (-0.2, y1 - 0.03, HT + 0.02), (-0.3, y1 - 0.03, HT - 0.1), (-0.32, y1 - 0.04, 0.3),
               (-0.36, y1 - 0.07, 0.02), (-0.75, y1 - 0.06, 0.012)], n=3, r=0.009, ties=3)
    k.export("bunker_ops_console")


def flat_panel(k, loc, w=0.42, h=0.28, yaw=0.0):
    """A salvaged flat monitor (a facility's wall display): a graphite slab with a lit amber screen, a VESA plate at the
    back. loc = the middle of its back plate."""
    g = [s.rbox((w, 0.035, h), (0, -0.02, 0), r=0.006, seg=1), s.rbox((0.1, 0.012, 0.1), (0, 0.003, 0), r=0.0, seg=1)]
    k.add("Graphite", tf(g, loc, (0, 0, yaw)))
    k.add("Screen", tf([s.rbox((w - 0.04, 0.006, h - 0.045), (0, -0.0385, 0.004), r=0.0, seg=1)], loc, (0, 0, yaw)))


def bunker_ops_screens():
    """Stage 1 add-on, beside the console (1.2 m wide, 2.3 m high, 0.45 m deep; stands against the wall at y = +0.06):
    the AI's screen bank — an angle-iron frame (two legs on angle feet, three cross rails, flat-bar straps to the wall)
    with an 18 mm plywood backer; a full-width plywood shelf at 0.9 m on angle brackets carrying a big CRT and a small
    one, a little shelf at 1.38 m with a third, two flat facility displays screwed straight to the backer, the horn
    speaker on a bracket at the frame's top, every lead tied into one loom down the right leg. From 3-5 m: a dark
    framed wall of five amber screens of mixed sizes with a trumpet on top."""
    k = bp.Kit()
    wy = 0.06
    lx, fy = 0.58, wy - 0.05        # the legs' x, the frame's front plane
    for sx in (-1, 1):
        k.add("Metal", bp.angle_iron((sx * lx, fy, 0.0), (sx * lx, fy, 2.15), 0.05, 0.004, 0.0 if sx < 0 else math.pi / 2))
        k.add("Metal", bp.angle_iron((sx * lx, wy - 0.002, 0.0), (sx * lx, wy - 0.42, 0.0), 0.05, 0.004, 0.0))      # the foot
        k.add("Metal", bp.rod((sx * lx, wy - 0.36, 0.03), (sx * lx, fy - 0.01, 0.5), 0.007, 6))                     # its strut
        k.add("Metal", s.rbox((0.04, 0.05, 0.005), (sx * lx, wy - 0.024, 2.0), r=0.0, seg=1))                       # wall strap
    for z in (0.86, 1.4, 2.12):
        k.add("Metal", bp.angle_iron((-lx, fy, z), (lx, fy, z), 0.04, 0.004, 0.0))
    k.add("Plywood", s.rbox((2 * lx - 0.02, 0.018, 1.2), (0, fy + 0.03, 1.5), r=0.003, seg=1))
    k.add("Dark", bp.bolts_hex([(sx * lx, fy - 0.019, z) for sx in (-1, 1) for z in (0.86, 1.4, 2.12)], 0.008, 0.006))
    # the low shelf: big CRT and a small one
    zs = 0.9
    k.add("Plywood", s.rbox((2 * lx + 0.06, 0.4, 0.022), (0, fy - 0.18, zs), r=0.003, seg=1))
    for sx in (-1, 1):
        k.add("Metal", bp.rod((sx * (lx - 0.03), fy - 0.01, zs - 0.3), (sx * (lx - 0.03), fy - 0.33, zs - 0.012), 0.008, 6))
    crt(k, (-0.24, fy - 0.2, zs + 0.011), w=0.44, yaw=0.06)
    crt(k, (0.3, fy - 0.17, zs + 0.011), w=0.3, yaw=-0.18, lamp=False)
    # the little shelf on the right with a third CRT
    zs2 = 1.42
    k.add("Plywood", s.rbox((0.4, 0.3, 0.02), (0.33, fy - 0.13, zs2), r=0.003, seg=1))
    k.add("Metal", bp.rod((0.33, fy - 0.01, zs2 - 0.22), (0.33, fy - 0.24, zs2 - 0.01), 0.007, 6))
    crt(k, (0.33, fy - 0.13, zs2 + 0.01), w=0.27, yaw=-0.12, case="Enamel", lamp=False)
    # two flat displays screwed to the backer
    flat_panel(k, (-0.25, fy + 0.02, 1.68), w=0.56, h=0.36, yaw=0.0)
    flat_panel(k, (0.34, fy + 0.02, 1.9), w=0.32, h=0.21, yaw=0.0)
    # the horn on its bracket over the frame
    k.add("Metal", bp.angle_iron((-0.05, fy, 2.12), (-0.05, fy, 2.3), 0.04, 0.004, 0.0))
    k.add("Galv", s.rbox((0.04, 0.14, 0.008), (-0.03, fy - 0.07, 2.3), r=0.002, seg=1))
    horn(k, (-0.03, fy - 0.05, 2.25), tilt=-0.12, mouth=0.15, length=0.3, seg=16)
    # the loom: every lead to the right leg and down it, taped, out along the wall
    ends = [(-0.24, fy - 0.04, zs + 0.25), (0.3, fy - 0.05, zs + 0.18), (0.33, fy - 0.03, zs2 + 0.15), (0.05, fy + 0.0, 1.68),
            (0.18, fy + 0.0, 1.9), (-0.03, fy + 0.03, 2.25)]
    for i, p0 in enumerate(ends):
        zt = p0[2] - 0.05
        k.add("Rubber", cable([p0, (lx - 0.07, fy - 0.02 - 0.004 * i, zt), (lx - 0.045 + 0.003 * i, fy - 0.035, zt - 0.1 - 0.013 * i)], 0.0055, sides=5, per=3))
    k.add("Rubber", cable([(lx - 0.03, fy - 0.035, 2.0), (lx - 0.03, fy - 0.035, 1.0), (lx - 0.03, fy - 0.035, 0.2), (lx + 0.02, fy - 0.01, 0.04),
                           (lx + 0.3, wy - 0.06, 0.012)], 0.016, sides=7, per=3))
    k.add("Tape", [bp.rod((lx - 0.03, fy - 0.035, zz - 0.02), (lx - 0.03, fy - 0.035, zz + 0.02), 0.02, 8) for zz in (0.45, 1.1, 1.6)])
    k.export("bunker_ops_screens")


def bunker_ops_board():
    """Stage 0 — the progress board on the wall (1.4 x 1.1 m, centre at 1.5 m; the wall at y = +0.04). Real thing: an
    18 mm plywood pinboard in a batten frame, screwed to two wall battens, covered the way a board fills up over weeks:
    two header strips of different length, full sheets, tractor-feed printouts, torn slips and small notes, all crooked
    and overlapping, held by push pins or bits of tape, a string run between two pins, a clipboard on a nail, a pencil on
    a string. From 3-5 m: a pale ply rectangle with a messy spread of white paper, denser at the top left."""
    k = bp.Kit()
    wy = 0.04
    bz = 1.5
    W, H = 1.4, 1.1
    for x in (-0.45, 0.45):
        k.add("Wood", s.rbox((0.06, 0.03, H + 0.1), (x, wy - 0.015, bz), r=0.004, seg=1))
    k.add("Plywood", s.rbox((W, 0.018, H), (0, wy - 0.039, bz), r=0.003, seg=1))
    fy = wy - 0.048
    for z in (bz - H / 2 + 0.02, bz + H / 2 - 0.02):
        k.add("Wood", s.rbox((W + 0.04, 0.03, 0.04), (0, wy - 0.05, z), r=0.005, seg=1))
    for x in (-W / 2 - 0.0, W / 2 + 0.0):
        k.add("Wood", s.rbox((0.04, 0.03, H - 0.04), (x, wy - 0.05, bz), r=0.005, seg=1))
    k.add("Dark", bp.bolts_hex([(x, fy - 0.003, z) for x in (-0.45, 0.45) for z in (bz - 0.4, bz + 0.4)], 0.008, 0.006))
    # (x, z offset from the board's middle, width, height, angle, how it is held): drawn in order, later ones on top
    sheets = [(-0.3, 0.42, 0.62, 0.05, -0.012, "pin2"), (0.36, 0.41, 0.4, 0.045, 0.02, "tape2"),
              (-0.5, 0.17, 0.21, 0.29, -0.06, "pin"), (-0.27, 0.2, 0.2, 0.15, 0.09, "pin"), (-0.2, 0.06, 0.14, 0.1, -0.15, "tape"),
              (0.02, 0.15, 0.08, 0.36, 0.03, "pin"), (0.18, 0.22, 0.21, 0.29, 0.05, "tape2"), (0.44, 0.16, 0.12, 0.09, -0.1, "pin"),
              (0.5, 0.05, 0.1, 0.13, 0.13, "pin"), (-0.45, -0.17, 0.16, 0.12, 0.11, "tape"), (-0.24, -0.15, 0.21, 0.29, -0.03, "pin"),
              (-0.08, -0.25, 0.1, 0.07, -0.2, "pin"), (0.12, -0.12, 0.18, 0.13, -0.07, "pin"), (0.27, -0.2, 0.08, 0.3, 0.06, "tape"),
              (-0.55, -0.38, 0.12, 0.08, -0.05, "pin"), (0.05, -0.36, 0.15, 0.1, 0.16, "tape")]
    pins, pinned = [], {}
    for i, (x, dz, w, h, a, held) in enumerate(sheets):
        y = fy - 0.0007 - 0.0002 * i
        z = bz + dz
        rot = (0, a, 0)
        k.add("Paper", s.rbox((w, 0.0012, h), (x, y, z), r=0.0, seg=1, rot=rot))
        ca, sa = math.cos(a), math.sin(a)

        def at(lx, lz):   # a point on the sheet, turned with it (rot about Y: x' = x cos + z sin, z' = -x sin + z cos)
            return (x + lx * ca + lz * sa, y - 0.0012, z - lx * sa + lz * ca)
        if held == "pin":
            pins.append(at(0, h / 2 - 0.015))
            pinned[i] = pins[-1]
        elif held == "pin2":
            pins += [at(-w / 2 + 0.03, 0), at(w / 2 - 0.03, 0)]
        else:
            for sx in ((-1, 1) if held == "tape2" else (-1,)):
                c = at(sx * (w / 2 - 0.01), h / 2 - 0.01)
                bp.tape(k, (c[0], c[1] - 0.0004, c[2]), 0.02, 0.05, (0, a + sx * 0.7, 0))
    k.add("Metal", [s.rcyl(0.007, 0.008, (p[0], p[1] - 0.004, p[2]), axis="Y", seg=8, r=0.002, bevel_seg=1) for p in pins])
    # one string between two pinned notes, another from the first to a third
    for i0, i1, sag in ((3, 5, 0.04), (10, 12, 0.03)):
        a_, b_ = pinned[i0], pinned[i1]
        k.add("Rope", cable([(a_[0], a_[1] - 0.006, a_[2]), ((a_[0] + b_[0]) / 2, a_[1] - 0.006, (a_[2] + b_[2]) / 2 - sag), (b_[0], b_[1] - 0.006, b_[2])],
                            0.0015, sides=4, per=4))
    # a clipboard on a nail at the bottom right, a pencil on a string
    cxp, czp = 0.52, bz - 0.33
    k.add("Dark", bp.rod((cxp, fy + 0.01, czp + 0.12), (cxp, fy - 0.025, czp + 0.12), 0.003, 6))
    k.add("Wood", s.rbox((0.23, 0.006, 0.31), (cxp, fy - 0.022, czp), r=0.004, seg=1, rot=(0.04, 0.03, 0)))
    k.add("Metal", s.rbox((0.1, 0.012, 0.03), (cxp, fy - 0.03, czp + 0.13), r=0.004, seg=1, rot=(0.04, 0.03, 0)))
    k.add("Paper", s.rbox((0.21, 0.0012, 0.27), (cxp, fy - 0.0258, czp - 0.015), r=0.0, seg=1, rot=(0.04, 0.03, 0)))
    k.add("Rope", cable([(cxp + 0.1, fy - 0.03, czp + 0.12), (cxp + 0.13, fy - 0.04, czp - 0.05), (cxp + 0.12, fy - 0.04, czp - 0.2)], 0.0015, sides=4, per=4))
    k.add("Wood", bp.rod((cxp + 0.12, fy - 0.04, czp - 0.2), (cxp + 0.13, fy - 0.04, czp - 0.37), 0.004, 6))
    k.export("bunker_ops_board")


def bunker_ops_monitor_rack():
    """Stage 2 — a slotted-angle stand of four CRTs beside the board (0.86 x 0.46 m, 1.9 m high; the wall at y = +0.25).
    Real thing: four mismatched uprights (slotted angle, square tube, a timber post), galvanised shelves and a plywood top, two shelves of two 0.32 m CRTs, a junction box and a
    VCR-like recorder on the bottom shelf, the leads zip-tied down the back corner to the floor. From 3-5 m: a steel
    stand with a 2 x 2 block of amber screens at head height."""
    k = bp.Kit()
    x0, x1, y0, y1 = -0.42, 0.42, -0.2, 0.23
    mixed_uprights(k, x0, x1, y0, y1, 1.9)
    for i, z in enumerate((0.12, 0.92, 1.36, 1.88)):
        tilt = (0.005 * (-1) ** i, 0.004 * ((i % 3) - 1), 0.0)
        if z == 1.88:
            k.add("Plywood", s.rbox((x1 - x0 + 0.05, y1 - y0 + 0.045, 0.02), (0.01, (y0 + y1) / 2, z), r=0.003, seg=1, rot=tilt))
            continue
        k.add("Galv", s.rbox((x1 - x0 + 0.034, y1 - y0 + 0.042, 0.022), (0, (y0 + y1) / 2, z), r=0.004, seg=1, rot=tilt))
        k.add("Galv", s.rbox((x1 - x0 + 0.03, 0.006, 0.04), (0, y0 - 0.014, z - 0.012), r=0.002, seg=1, rot=tilt))
    for x in (x0 - 0.016, x1 + 0.016):
        k.add("Metal", bp.rod((x, y0 + 0.02, 0.15), (x, y1 - 0.02, 0.88), 0.006, 6), bp.rod((x, y1 - 0.02, 0.15), (x, y0 + 0.02, 0.88), 0.006, 6))
    for z in (0.931, 1.371):
        for x in (-0.19, 0.19):
            crt(k, (x, -0.02, z), w=0.32, yaw=-x * 0.3, lamp=(x < 0))
    k.add("Dark", s.rbox((0.42, 0.3, 0.09), (-0.1, 0.0, 0.131 + 0.045), r=0.008, seg=1))
    k.add("Graphite", s.rbox((0.3, 0.01, 0.03), (-0.1, -0.152, 0.18), r=0.003, seg=1))
    pip(k, (0.05, -0.155, 0.19), 0.0045)
    k.add("Metal", s.rbox((0.2, 0.15, 0.15), (0.24, 0.02, 0.131 + 0.075), r=0.006, seg=1))
    for z in (1.05, 1.5):
        for x in (-0.19, 0.19):
            k.add("Rubber", cable([(x, 0.16, z), (x * 0.5, y1 - 0.01, z - 0.05), (x0 + 0.04, y1 - 0.0, z - 0.1)], 0.006, sides=5, per=3))
    bundle(k, [(x0 + 0.04, y1, 1.42), (x0 + 0.04, y1 + 0.005, 0.9), (x0 + 0.05, y1, 0.3), (x0 + 0.02, y1 - 0.02, 0.025),
               (x0 - 0.3, y1 - 0.08, 0.012)], n=3, r=0.008, ties=3)
    k.export("bunker_ops_monitor_rack")


def bunker_ops_map_table():
    """Stage 3 — the map table in front of the board (2.0 x 0.8 m, top at 0.86 m; free-standing). Real thing: an old
    four-panel door (its lever handle and hinges still on the edges) laid on two timber sawhorses; a city map pinned
    flat with a red-less route of string between pins, held at the corners by a mug, a tin, a spanner and a brick; a
    ruler, a pencil, two notes; a clamp lamp on the door's edge. From 3-5 m: a long pale table with a big paper sheet
    lit by a lamp, a door handle sticking out of its end."""
    k = bp.Kit()
    L, Wd, T = 1.98, 0.78, 0.04
    zt = 0.82
    # the sawhorses
    for sx in (-0.68, 0.68):
        k.add("Wood", s.rbox((0.09, 0.86, 0.07), (sx, 0, zt - 0.035), r=0.006, seg=1))
        for ly in (-0.34, 0.34):
            for lx in (-1, 1):
                k.add("Wood", s.rbox((0.045, 0.07, 0.86), (sx + lx * 0.16, ly, (zt - 0.07) / 2), r=0.006, seg=1, rot=(0, -lx * 0.36, 0)))
            k.add("Metal", s.rbox((0.12, 0.075, 0.06), (sx, ly, zt - 0.1), r=0.004, seg=1))
        k.add("Wood", s.rbox((0.07, 0.66, 0.04), (sx + 0.14, 0, 0.3), r=0.004, seg=1))
    # the door: a slab with raised stiles and rails (its four panels read sunk), handle and hinges on the edges
    k.add("Wood", s.rbox((L, Wd, T), (0, 0, zt + T / 2), r=0.004, seg=1))
    rails = [s.rbox((L, 0.12, 0.008), (0, sy * (Wd / 2 - 0.06), zt + T + 0.002), r=0.003, seg=1) for sy in (-1, 1)]
    rails += [s.rbox((0.12, Wd - 0.24, 0.008), (x, 0, zt + T + 0.002), r=0.003, seg=1) for x in (-L / 2 + 0.06, 0.0, L / 2 - 0.06)]
    rails += [s.rbox((L - 0.24, 0.1, 0.008), (0, 0, zt + T + 0.002), r=0.003, seg=1)]
    k.add("Plywood", rails)
    k.add("Metal", s.rbox((0.012, 0.05, 0.03), (L / 2 + 0.004, -0.2, zt + T / 2), r=0.003, seg=1))
    k.add("Metal", bp.rod((L / 2 + 0.012, -0.2, zt + T / 2), (L / 2 + 0.07, -0.2, zt + T / 2), 0.008, 8))
    k.add("Metal", bp.rod((L / 2 + 0.065, -0.2, zt + T / 2), (L / 2 + 0.065, -0.31, zt + T / 2), 0.008, 8))
    k.add("Metal", [s.rbox((0.1, 0.006, 0.035), (x, Wd / 2 + 0.002, zt + T / 2), r=0.002, seg=1) for x in (-0.7, 0.0, 0.7)])
    # the map: a big sheet lying flat, its folds lifting, pins and a string route, the weights
    mz = zt + T + 0.0075
    k.add("Paper", s.rbox((1.2, 0.68, 0.0012), (0.0, 0.0, mz), r=0.0, seg=1, rot=(0, 0, 0.02)))
    k.add("Paper", s.rbox((0.4, 0.68, 0.0012), (0.4, 0.0, mz + 0.0025), r=0.0, seg=1, rot=(0, -0.012, 0.02)))
    route = [(-0.45, -0.2), (-0.2, -0.05), (0.05, -0.12), (0.25, 0.1), (0.45, 0.18)]
    k.add("Metal", [s.rcyl(0.006, 0.008, (x, y, mz + 0.006 + (0.0025 if x > 0.2 else 0)), seg=8, r=0.002, bevel_seg=1) for x, y in route])
    for (ax, ay), (bx, by) in zip(route, route[1:]):
        za = mz + 0.0045 + (0.0025 if ax > 0.2 else 0)
        zb = mz + 0.0045 + (0.0025 if bx > 0.2 else 0)
        k.add("Rope", bp.rod((ax, ay, za), (bx, by, zb), 0.0014, 4))
    mug(k, (-0.56, 0.3, mz + 0.0006))
    k.add("Cans", s.rcyl(0.04, 0.11, (0.57, -0.3, mz + 0.055 + 0.0045), seg=14, r=0.004))
    k.add("Concrete", s.rbox((0.21, 0.1, 0.065), (0.55, 0.29, mz + 0.0325 + 0.0047), r=0.008, seg=1, rot=(0, 0, 0.3)))
    k.add("Metal", s.rbox((0.22, 0.025, 0.008), (-0.55, -0.3, mz + 0.0045), r=0.003, seg=1, rot=(0, 0, -0.4)))
    k.add("Metal", [s.rcyl(0.022, 0.009, (-0.55 + sx * 0.12 * math.cos(-0.4), -0.3 + sx * 0.12 * math.sin(-0.4), mz + 0.0045), seg=10, r=0.002, bevel_seg=1)
                    for sx in (-1, 1)])
    k.add("Wood", s.rbox((0.5, 0.035, 0.004), (-0.2, 0.25, mz + 0.0028), r=0.001, seg=1, rot=(0, 0, 0.15)))
    k.add("Wood", bp.rod((0.12, -0.26, mz + 0.004), (0.27, -0.22, mz + 0.004), 0.0035, 6))
    k.add("Paper", [s.rbox((0.1, 0.08, 0.0012), (x, y, z), r=0.0, seg=1, rot=(0, 0, a)) for x, y, z, a in ((-0.7, -0.1, zt + T + 0.0006, 0.2), (0.75, 0.05, mz + 0.0018, -0.15))])
    bp.clamp_lamp(k, (-0.97, 0.3, zt + 0.01), (-0.6, 0.05, zt + 0.55))
    k.add("Rubber", cable([(-0.97, 0.33, zt + 0.0), (-0.98, 0.36, zt - 0.3), (-1.0, 0.38, 0.01), (-1.2, 0.4, 0.008)], 0.004, sides=5, per=3))
    k.export("bunker_ops_map_table")


if __name__ == "__main__":
    bp.run([bunker_ops_console, bunker_ops_screens, bunker_ops_board, bunker_ops_monitor_rack, bunker_ops_map_table])
