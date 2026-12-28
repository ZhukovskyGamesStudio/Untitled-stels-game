"""The shelter's machines at every level (Docs/BunkerCamp.md section 2). Each builder returns a Model with its origin on
the floor and its front toward Blender -Y."""
import math

from bunker_kit import (Model, ball, box, bolts_row, cyl, lamp, lathe, loft, ring, rod, sheet, tube)
from bunker_kit import s  # noqa: E402

TAU = 2 * math.pi


# --------------------------------------------------------------------------- shared bits

def filing_cabinet(m, x, y, open_drawers=0, h=1.32, band=None):
    box(m, "enamel", (0.48, 0.62, h), (x, y, h / 2), r=0.01)
    n = 4
    dh = (h - 0.08) / n
    for i in range(n):
        z = 0.05 + dh * (i + 0.5)
        out = 0.28 if i < open_drawers else 0.0
        box(m, "enamel", (0.44, 0.03, dh - 0.03), (x, y - 0.31 - out, z), r=0.006)
        box(m, "steel", (0.12, 0.025, 0.025), (x, y - 0.335 - out, z + dh * 0.25), r=0.008)
        box(m, "label", (0.08, 0.004, 0.035), (x, y - 0.33 - out, z - 0.02), r=0.001)
        if out:
            box(m, "enamel", (0.40, 0.58, dh - 0.06), (x, y - 0.02 - out, z), r=0.004)
            for k in range(6):
                box(m, "paper", (0.36, 0.006, dh - 0.1), (x, y - 0.25 - out + k * 0.06, z + 0.02), r=0.001)
    if band:
        box(m, band, (0.485, 0.625, 0.05), (x, y, h - 0.04), r=0.004)


def counter(m, w=1.8, y=-0.55, h=1.0, top="steel"):
    box(m, "enamel", (w, 0.55, h - 0.05), (0, y, (h - 0.05) / 2), r=0.012)
    box(m, top, (w + 0.06, 0.62, 0.05), (0, y, h - 0.025), r=0.01)
    box(m, "darksteel", (w - 0.1, 0.02, 0.08), (0, y - 0.28, 0.06), r=0.004)
    # the dispensing drawer
    box(m, "darksteel", (0.5, 0.04, 0.16), (0, y - 0.28, h - 0.18), r=0.006)
    box(m, "chrome", (0.2, 0.03, 0.03), (0, y - 0.31, h - 0.18), r=0.01)


def ceiling_rail(m, x0, x1, y, z, hangers):
    """An I-beam rail with its hangers up to the ceiling plate."""
    box(m, "darksteel", (x1 - x0, 0.14, 0.02), (0.5 * (x0 + x1), y, z + 0.11), r=0.004)
    box(m, "darksteel", (x1 - x0, 0.02, 0.2), (0.5 * (x0 + x1), y, z), r=0.004)
    box(m, "darksteel", (x1 - x0, 0.14, 0.02), (0.5 * (x0 + x1), y, z - 0.11), r=0.004)
    for hx in hangers:
        rod(m, "steel", (hx, y, z + 0.12), (hx, y, 3.25), 0.018)
        box(m, "steel", (0.3, 0.3, 0.03), (hx, y, 3.26), r=0.006)
    for xe in (x0, x1):
        box(m, "hazard", (0.04, 0.16, 0.24), (xe, y, z), r=0.005)


def camera_head(m, loc, lenses=1, band="teal", lit=True, droop=0.0):
    """An industrial sensor head: a boxy housing, a hooded slit camera off to one side, a hooded work lamp."""
    x, y, z = loc
    z -= droop
    box(m, "enamel", (0.32, 0.26, 0.2), (x, y, z), r=0.025)
    box(m, band, (0.325, 0.265, 0.035), (x, y, z + 0.075), r=0.006)
    box(m, "darksteel", (0.34, 0.1, 0.03), (x, y - 0.12, z + 0.105), r=0.006)          # the hood over the front
    front = y - 0.13
    n = 1 if lenses == 1 else 2
    for k in range(n):
        sx = x - 0.06 + k * 0.0
        sz = z + 0.03 - k * 0.07
        box(m, "darksteel", (0.17, 0.04, 0.05), (sx, front - 0.01, sz), r=0.008)
        box(m, "glass", (0.14, 0.01, 0.025), (sx, front - 0.032, sz), r=0.004)
    if lenses > 1:
        rod(m, "darksteel", (x + 0.1, front, z - 0.05), (x + 0.1, front - 0.12, z - 0.05), 0.03)   # a ranging tube
        box(m, "glass", (0.045, 0.01, 0.045), (x + 0.1, front - 0.125, z - 0.05), r=0.01)
    box(m, "darksteel", (0.08, 0.05, 0.05), (x + 0.1, front - 0.01, z + 0.04), r=0.008)
    box(m, "white_lamp" if lit else "glass", (0.06, 0.01, 0.03), (x + 0.1, front - 0.035, z + 0.04), r=0.004)
    box(m, "label", (0.08, 0.004, 0.03), (x + 0.05, y + 0.0, z + 0.04), r=0.002)
    if lit:
        m.light((x + 0.1, front - 0.15, z + 0.03), "white_lamp", 6.0, 0.03, kind="SPOT", direction=(0, -1, -0.6), spot=0.9)
        ball(m, "green", 0.012, (x - 0.13, front + 0.02, z - 0.07), seg=8)


def track(m, x, length, h, w, y0=0.0, z0=0.0, mat="rubber"):
    loft(m, mat, [(-length / 2, w / 2, h / 2, 2.2), (length / 2, w / 2, h / 2, 2.2)], loc=(x, y0, z0 + h / 2), axis="Y", seg=20)
    for k in range(3):
        cyl(m, "steel", h * 0.33, w + 0.02, (x, y0 - length * 0.32 + k * length * 0.32, z0 + h / 2), axis="X", seg=16)


def part_canister(m, loc, glow=True):
    """The reactor part: a canister with a glowing core in a brass cage."""
    x, y, z = loc
    cyl(m, "darksteel", 0.17, 0.05, (x, y, z + 0.025), seg=20)
    cyl(m, "darksteel", 0.17, 0.05, (x, y, z + 0.575), seg=20)
    cyl(m, "core" if glow else "glass", 0.1, 0.5, (x, y, z + 0.3), seg=20)
    for k in range(6):
        a = TAU * k / 6
        rod(m, "brass", (x + 0.15 * math.cos(a), y + 0.15 * math.sin(a), z + 0.04),
            (x + 0.15 * math.cos(a), y + 0.15 * math.sin(a), z + 0.56), 0.012, seg=8)
    ring(m, "brass", 0.15, 0.012, (x, y, z + 0.3), minor=6)
    if glow:
        m.light((x, y - 0.25, z + 0.3), "core", 6.0, 0.1)


def beacon(m, loc, color="green", energy=6.0):
    x, y, z = loc
    cyl(m, "darksteel", 0.07, 0.04, (x, y, z), seg=16)
    lathe(m, color, [(0.055, 0), (0.055, 0.09), (0.03, 0.12), (0, 0.125)], loc=(x, y, z + 0.02), seg=16)
    for k in range(4):
        a = TAU * k / 4 + 0.4
        rod(m, "darksteel", (x + 0.06 * math.cos(a), y + 0.06 * math.sin(a), z + 0.02),
            (x + 0.06 * math.cos(a), y + 0.06 * math.sin(a), z + 0.14), 0.004, seg=6)
    m.light((x, y, z + 0.08), color, energy, 0.05)


# --------------------------------------------------------------------------- 2.1 the card clerk (personnel office)

def clerk(level):
    m = Model()
    if level == 0:
        sheet(m, (1.95, 0.7, 1.05), (0, -0.55, 0.53), seed=2)
        box(m, "enamel", (1.8, 0.5, 0.9), (0, -0.55, 0.45), r=0.012)
    else:
        counter(m)
    cabinets = {0: 1, 1: 1, 2: 2, 3: 2, 4: 2}[level]
    for i in range(cabinets):
        filing_cabinet(m, 0.55 - i * 0.55 if cabinets > 1 else 0.55, 0.55, open_drawers=3 if level == 0 else 0,
                       band="teal" if level else None)
    if level == 0:
        ceiling_rail(m, -0.4, 0.4, 0.0, 2.55, [0.0])
        # the carriage at the stub's end, the arm hanging limp, the head down by the counter
        box(m, "enamel", (0.28, 0.26, 0.22), (0.25, 0.0, 2.35), r=0.03)
        rod(m, "steel", (0.25, 0, 2.25), (0.45, -0.12, 1.55), 0.035)
        ball(m, "darksteel", 0.06, (0.45, -0.12, 1.55))
        rod(m, "steel", (0.45, -0.12, 1.55), (0.62, -0.32, 1.2), 0.03)
        camera_head(m, (0.62, -0.42, 1.12), lit=False, band="enamel", droop=0.0)
        tube(m, "rubber", [(0.2, 0.1, 2.3), (0.0, 0.25, 1.6), (-0.2, 0.4, 0.4), (-0.5, 0.2, 0.02)], 0.012)
        return m
    gantry = level == 4
    x0, x1 = {1: (-0.8, 0.8), 2: (-0.8, 0.8), 3: (-1.3, 1.3), 4: (-1.5, 1.5)}[level]
    if gantry:
        for ry in (-0.2, 0.45):
            ceiling_rail(m, x0, x1, ry, 2.55, [x0 + 0.3, x1 - 0.3])
        box(m, "teal", (0.3, 0.9, 0.16), (-0.1, 0.12, 2.38), r=0.02)  # the cross beam
    else:
        ceiling_rail(m, x0, x1, 0.0, 2.55, [x0 + 0.25, x1 - 0.25])
    # the main carriage, its telescopic arm and the head
    cx = -0.1
    box(m, "enamel", (0.32, 0.3, 0.24), (cx, 0.0, 2.33), r=0.035)
    box(m, "teal", (0.33, 0.31, 0.06), (cx, 0.0, 2.27), r=0.01)
    for wx in (-0.1, 0.1):
        cyl(m, "darksteel", 0.04, 0.05, (cx + wx, 0.0, 2.47), axis="Y", seg=12)
    cyl(m, "steel", 0.06, 0.5, (cx, 0.0, 2.0), seg=16)
    cyl(m, "chrome", 0.045, 0.4, (cx, 0.0, 1.6), seg=16)
    ball(m, "darksteel", 0.075, (cx, 0.0, 1.4))
    rod(m, "teal", (cx, 0, 1.4), (cx, -0.32, 1.42), 0.045)
    ball(m, "darksteel", 0.06, (cx, -0.32, 1.42))
    camera_head(m, (cx, -0.48, 1.42), lenses=3 if level == 4 else 1)
    tube(m, "rubber", [(cx + 0.1, 0.05, 2.25), (cx + 0.12, 0.08, 1.9), (cx + 0.06, 0.06, 1.5)], 0.012)
    lamp(m, (cx + 0.12, -0.155, 2.38), "green", r=0.02, energy=1.2)
    if level >= 2:
        # the lower card-reader arm and its card slot
        rx = 0.55
        box(m, "enamel", (0.24, 0.26, 0.2), (rx, 0.0, 2.33), r=0.03)
        box(m, "teal", (0.245, 0.265, 0.05), (rx, 0.0, 2.27), r=0.008)
        rod(m, "steel", (rx, 0, 2.25), (rx, -0.2, 1.3), 0.03)
        ball(m, "darksteel", 0.05, (rx, -0.2, 1.3))
        box(m, "enamel", (0.26, 0.16, 0.12), (rx, -0.3, 1.2), r=0.02)
        box(m, "teal", (0.27, 0.17, 0.03), (rx, -0.3, 1.27), r=0.008)
        box(m, "darksteel", (0.16, 0.03, 0.012), (rx, -0.385, 1.2), r=0.003)
        box(m, "paper", (0.08, 0.003, 0.05), (rx, -0.39, 1.155), r=0.001)
        # the card terminal on the counter
        tx = -0.6
        box(m, "enamel", (0.42, 0.4, 0.34), (tx, -0.5, 1.2), r=0.03, taper=(0.9, 0.85))
        box(m, "crt", (0.28, 0.02, 0.2), (tx, -0.705, 1.22), r=0.02)
        box(m, "enamel", (0.4, 0.2, 0.04), (tx, -0.72, 1.04), r=0.01)
        m.light((tx, -0.9, 1.22), "crt", 1.5, 0.1)
    if level >= 3:
        # the tool carousel on the counter
        cz = 1.0
        cyl(m, "darksteel", 0.045, 0.8, (0.45, -0.55, cz + 0.4), seg=12)
        for k, tz in enumerate((0.12, 0.38, 0.62)):
            cyl(m, "teal" if k == 1 else "steel", 0.24 - k * 0.04, 0.025, (0.45, -0.55, cz + tz), seg=24)
            for j in range(4):
                a = TAU * j / 4 + k
                rr = 0.16 - k * 0.03
                box(m, ["loot_grey", "loot_green", "loot_blue", "loot_purple"][j], (0.08, 0.04, 0.05),
                    (0.45 + rr * math.cos(a), -0.55 + rr * math.sin(a), cz + tz + 0.04), r=0.01)
    if level == 4:
        # the tape-reel bank behind
        for i in range(3):
            bx = -1.25 + i * 0.6 if i < 2 else 1.3
            box(m, "enamel", (0.56, 0.5, 1.8), (bx, 0.75, 0.9), r=0.015)
            box(m, "teal", (0.565, 0.505, 0.06), (bx, 0.75, 1.75), r=0.005)
            for rz in (1.35, 0.95):
                for rx in (-0.13, 0.13):
                    cyl(m, "darksteel", 0.11, 0.02, (bx + rx, 0.49, rz), axis="Y", seg=24)
                    cyl(m, "chrome", 0.03, 0.03, (bx + rx, 0.48, rz), axis="Y", seg=12)
            box(m, "window", (0.5, 0.01, 0.6), (bx, 0.485, 1.15), r=0.004)
            for k in range(5):
                lamp(m, (bx - 0.18 + k * 0.09, 0.49, 0.55), "green" if k % 2 == 0 else "green_dim", r=0.012, energy=0.25,
                     axis="-Y")
        # a work light on the gantry
        box(m, "darksteel", (0.18, 0.12, 0.1), (0.4, -0.2, 2.35), r=0.02)
        box(m, "white_lamp", (0.14, 0.01, 0.06), (0.4, -0.26, 2.35), r=0.005)
        m.light((0.4, -0.3, 2.3), "white_lamp", 60.0, 0.1, kind="SPOT", direction=(0, -0.3, -1), spot=1.4)
    return m


# --------------------------------------------------------------------------- 2.2 the quartermaster (commissary)

def quartermaster(level):
    m = Model()
    if level == 0:
        q = Model()
        _carrier(q, 1, mast_h=1.2, lit=False)
        for mname, bms in q.parts.items():
            for bm in bms:
                import bmesh as _b
                from mathutils import Euler, Vector
                _b.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=Euler((0, math.radians(88), 0)).to_matrix(), verts=bm.verts)
                _b.ops.translate(bm, vec=Vector((0.35, 0.1, 0.48)), verts=bm.verts)
                m.add(mname, bm)
        track(m, -0.7, 1.0, 0.3, 0.2, y0=-0.6, z0=0.0)
        box(m, "cardboard", (0.4, 0.3, 0.3), (-0.6, -0.15, 0.15), r=0.02, rot=(0, 0, 0.5))
        box(m, "cardboard", (0.35, 0.35, 0.25), (-0.95, 0.35, 0.125), r=0.02, rot=(0, 0, -0.3))
        return m
    _carrier(m, level, mast_h={1: 1.25, 2: 1.9, 3: 1.9, 4: 2.5}[level], lit=True)
    return m


def _carrier(m, level, mast_h, lit):
    # tracks and the hull
    for tx in (-0.38, 0.38):
        track(m, tx, 1.15, 0.32, 0.2)
        box(m, "orange", (0.06, 1.0, 0.12), (tx * 1.27, 0.0, 0.3), r=0.02)
    loft(m, "enamel", [(0.3, 0.42, 0.55, 4), (0.55, 0.44, 0.58, 4), (0.78, 0.4, 0.52, 4), (0.82, 0.36, 0.48, 4)],
         loc=(0, 0.08, 0), seg=28)
    box(m, "orange", (0.9, 1.18, 0.1), (0, 0.08, 0.6), r=0.02)
    box(m, "darksteel", (0.6, 0.02, 0.2), (0, 0.68, 0.55), r=0.01)  # rear grille
    for k in range(5):
        box(m, "steel", (0.56, 0.025, 0.012), (0, 0.69, 0.47 + k * 0.04), r=0.003)
    # the mast at the front
    fy = -0.62
    for mx in (-0.24, 0.24):
        box(m, "darksteel", (0.06, 0.08, mast_h), (mx, fy, 0.3 + mast_h / 2), r=0.008)
    box(m, "darksteel", (0.54, 0.08, 0.06), (0, fy, 0.3 + mast_h), r=0.008)
    cyl(m, "chrome", 0.03, mast_h * 0.7, (0, fy + 0.06, 0.3 + mast_h * 0.35), seg=12)
    # fork platforms with goods
    plats = [0.42] + ([1.15] if level >= 2 else []) + ([1.85] if level >= 4 else [])
    for i, pz in enumerate(plats):
        box(m, "steel", (0.6, 0.5, 0.04), (0, fy - 0.3, pz), r=0.008)
        box(m, "darksteel", (0.6, 0.04, 0.22), (0, fy - 0.05, pz + 0.11), r=0.008)
        if i == 0:
            box(m, "wood", (0.5, 0.4, 0.28), (0, fy - 0.3, pz + 0.16), r=0.015)
            box(m, "label", (0.2, 0.004, 0.1), (0, fy - 0.502, pz + 0.18), r=0.002)
        else:
            for j in range(3):
                box(m, "cardboard", (0.17, 0.2, 0.17), (-0.18 + j * 0.18, fy - 0.3, pz + 0.105), r=0.01)
    if lit:
        lamp(m, (0.3, -0.38, 0.86), "green", r=0.025, energy=2.0, axis="-Y")
    # a cab panel with a sensor eye
    box(m, "enamel", (0.5, 0.18, 0.3), (0, -0.33, 0.98), r=0.03)
    box(m, "glass", (0.32, 0.02, 0.1), (0, -0.425, 1.0), r=0.01)
    lamp(m, (-0.12, -0.42, 1.0), "green", r=0.012, energy=0.6, axis="-Y")
    if level >= 2:
        # side bins
        for sx in (-1, 1):
            box(m, "orange", (0.12, 0.5, 0.28), (sx * 0.5, 0.25, 0.75), r=0.02)
            box(m, "darksteel", (0.14, 0.04, 0.04), (sx * 0.5, 0.0, 0.92), r=0.005)
            for j in range(2):
                box(m, "tins", (0.06, 0.08, 0.1), (sx * 0.5, 0.15 + j * 0.15, 0.95), r=0.01)
    if level >= 3:
        # the shelf drum on its back
        dz = 0.86
        cyl(m, "darksteel", 0.03, 0.9, (0, 0.25, dz + 0.45), seg=12)
        trays = 4
        for k in range(trays):
            tz = dz + 0.08 + k * 0.22
            cyl(m, "steel", 0.33, 0.02, (0, 0.25, tz), seg=28)
            ring(m, "orange", 0.33, 0.012, (0, 0.25, tz + 0.03), minor=6)
            n = 6 if level == 4 else 3
            for j in range(n):
                a = TAU * j / n + k * 0.5
                mats = ["tins", "cardboard", "loot_green", "tins", "cardboard", "loot_blue"]
                box(m, mats[j], (0.1, 0.1, 0.13), (0.22 * math.cos(a), 0.25 + 0.22 * math.sin(a), tz + 0.075), r=0.012)
        for k in range(4):
            a = TAU * k / 4 + 0.78
            rod(m, "steel", (0.34 * math.cos(a), 0.25 + 0.34 * math.sin(a), dz + 0.06),
                (0.34 * math.cos(a), 0.25 + 0.34 * math.sin(a), dz + 0.82), 0.01)
        # the work lamp on a stalk
        tube(m, "darksteel", [(0.32, -0.3, 1.1), (0.4, -0.35, 1.5), (0.3, -0.5, 1.7)], 0.015)
        box(m, "darksteel", (0.16, 0.1, 0.08), (0.28, -0.56, 1.7), r=0.02, rot=(0.6, 0, 0))
        box(m, "white_lamp", (0.12, 0.01, 0.05), (0.28, -0.61, 1.67), r=0.004, rot=(0.6, 0, 0))
        m.light((0.28, -0.65, 1.65), "white_lamp", 40.0, 0.06, kind="SPOT", direction=(0, -0.5, -1), spot=1.2)
    if level >= 4:
        # the canopy over the hull and the scanner arm
        for cx_ in (-0.42, 0.42):
            for cy_ in (-0.38, 0.62):
                rod(m, "darksteel", (cx_, cy_, 0.6), (cx_, cy_, 2.0), 0.025)
        box(m, "orange", (0.95, 1.12, 0.05), (0, 0.12, 2.02), r=0.015)
        box(m, "darksteel", (0.9, 1.06, 0.04), (0, 0.12, 1.98), r=0.01)
        beacon(m, (0.35, 0.5, 2.05))
        tube(m, "steel", [(-0.42, -0.38, 1.6), (-0.6, -0.6, 1.45), (-0.55, -0.85, 1.3)], 0.02)
        box(m, "enamel", (0.12, 0.1, 0.18), (-0.55, -0.92, 1.25), r=0.02)
        box(m, "green", (0.06, 0.005, 0.02), (-0.55, -0.972, 1.22), r=0.002)
        m.light((-0.55, -1.0, 1.2), "green", 0.8, 0.02)


# --------------------------------------------------------------------------- 2.3 the warden (dormitory)

def cabins(m, lit, y=1.7, cols=4, rows=2, x0=None):
    """A wall of sleeping capsules, two high: a round frosted port each, lit warm where a rescued person lives."""
    w, h = 0.98, 1.12
    x0 = -(cols - 1) * w / 2 if x0 is None else x0
    n = 0
    for r in range(rows):
        for c in range(cols):
            x, z = x0 + c * w, 0.15 + r * h
            box(m, "enamel", (w - 0.03, 2.0, h - 0.03), (x, y + 1.0, z + h / 2), r=0.03)
            box(m, "olive", (w - 0.02, 2.01, 0.06), (x, y + 1.0, z + h - 0.05), r=0.008)
            ring(m, "darksteel", 0.27, 0.035, (x, y - 0.01, z + h / 2), axis="Y", minor=8)
            on = n < lit
            cyl(m, "frost_lit" if on else "frosted", 0.26, 0.03, (x, y, z + h / 2), axis="Y", seg=28)
            box(m, "label", (0.16, 0.004, 0.05), (x, y - 0.02, z + h - 0.13), r=0.002)
            ball(m, "green" if on else "darksteel", 0.018, (x + 0.38, y - 0.02, z + h - 0.13), seg=8)
            if on:
                m.light((x, y - 0.35, z + h / 2), "frost_lit", 5.0, 0.15)
                box(m, "darksteel", (0.12, 0.005, 0.2), (x - 0.05 + 0.05 * (c % 3), y - 0.02, z + h / 2 - 0.02), r=0.05)
            n += 1
    # the ladder to the top row and a plinth
    box(m, "darksteel", (cols * w + 0.1, 2.1, 0.15), (x0 + (cols - 1) * w / 2, y + 1.0, 0.075), r=0.01)
    for sx in (-0.2, 0.2):
        rod(m, "steel", (x0 + (cols - 1) * w + w / 2 + 0.15 + sx, y - 0.1, 0.0), (x0 + (cols - 1) * w + w / 2 + 0.15 + sx, y - 0.1, 2.4), 0.018)
    for k in range(7):
        rod(m, "steel", (x0 + (cols - 1) * w + w / 2 - 0.05, y - 0.1, 0.3 + k * 0.3), (x0 + (cols - 1) * w + w / 2 + 0.35, y - 0.1, 0.3 + k * 0.3), 0.012)


def warden(level, with_cabins=True):
    m = Model()
    lit = {0: 0, 1: 1, 2: 3, 3: 7}[level]
    if with_cabins:
        cabins(m, lit)
    tilt = 0.14 if level == 0 else 0.0
    S = 1.25
    # the plinth
    lathe(m, "darksteel", [(0.6, 0), (0.6, 0.12), (0.5, 0.2), (0.5, 0.32), (0.36, 0.36)], seg=8)
    if level:
        box(m, "hazard", (1.1, 1.1, 0.04), (0, 0, 0.02), r=0.01)
    top = 2.2 * S
    dx = math.sin(tilt) * top
    rod(m, "enamel", (0, 0, 0.34), (dx, 0, top), 0.3, seg=28)
    for z in (0.7, 1.9):
        box(m, "darksteel", (0.12, 0.62, 0.36), (dx * z / top, 0.4, z), r=0.02)    # ribs
    box(m, "darksteel", (0.16, 1.5, 0.16), (dx, 0.85, top + 0.3), r=0.02)   # the tie back to the capsule wall
    # the head: a drum with a visor slot all round and a cap
    hz = top
    loft(m, "enamel", [(0.0, 0.3, 0.3, 2), (0.08, 0.36, 0.36, 2), (0.42, 0.36, 0.36, 2), (0.5, 0.3, 0.3, 2)], loc=(dx, 0, hz), seg=28)
    cyl(m, "olive", 0.365, 0.07, (dx, 0, hz + 0.4), seg=28)
    cyl(m, "glass", 0.37, 0.1, (dx, 0, hz + 0.22), seg=28)
    cyl(m, "darksteel", 0.24, 0.08, (dx, 0, hz + 0.54), seg=24)
    if level:
        box(m, "darksteel", (0.16, 0.06, 0.07), (dx + 0.17, -0.34, hz + 0.22), r=0.01)
        box(m, "white_lamp", (0.12, 0.01, 0.035), (dx + 0.17, -0.37, hz + 0.22), r=0.004)
        m.light((dx + 0.17, -0.5, hz + 0.2), "white_lamp", 8.0, 0.03, kind="SPOT", direction=(0, -1, -0.4), spot=1.0)
        ball(m, "green", 0.02, (dx - 0.2, -0.33, hz + 0.43), seg=8)
    # rings of arms: each ring a collar and two long arms holding the cabins' things
    rings = max(1, level)
    held = ["paper", "chrome", "olive"]
    for k in range(rings):
        rz = 0.95 + k * 0.5
        rx = math.sin(tilt) * rz
        cyl(m, "darksteel", 0.36, 0.13, (rx, 0, rz), seg=24)
        cyl(m, "olive", 0.365, 0.04, (rx, 0, rz + 0.05), seg=24)
        for side in (-1, 1):
            a = side * 0.9 + k * 0.4
            sx, sy = rx + 0.36 * math.sin(a), -0.36 * math.cos(a)
            ball(m, "darksteel", 0.065, (sx, sy, rz))
            if level == 0:
                ex, ey, ez = sx + side * 0.12, sy - 0.05, rz - 0.42
                hx, hy, hz2 = ex + side * 0.03, ey - 0.02, ez - 0.36
            else:
                ex, ey, ez = sx + side * 0.38, sy - 0.22, rz + 0.08
                hx, hy, hz2 = ex + side * 0.08, ey - 0.4, ez - 0.14
            rod(m, "steel", (sx, sy, rz), (ex, ey, ez), 0.04)
            ball(m, "darksteel", 0.052, (ex, ey, ez))
            rod(m, "chrome", (ex, ey, ez), (hx, hy, hz2), 0.028)
            cyl(m, "darksteel", 0.04, 0.06, (hx, hy, hz2), seg=12)
            for f in (-1, 1):
                rod(m, "darksteel", (hx, hy, hz2), (hx + f * 0.06, hy - 0.08, hz2 - 0.06), 0.013, seg=6)
            if level and side == 1:
                # what this ring serves: a folded blanket, a water flask, a tray
                kind = held[k % 3]
                if kind == "paper":
                    box(m, "olive", (0.26, 0.2, 0.1), (hx, hy - 0.12, hz2 - 0.12), r=0.03)
                elif kind == "chrome":
                    cyl(m, "chrome", 0.05, 0.22, (hx, hy - 0.1, hz2 - 0.15), seg=14)
                else:
                    box(m, "steel", (0.3, 0.22, 0.02), (hx, hy - 0.12, hz2 - 0.1), r=0.005)
                    cyl(m, "enamel", 0.04, 0.08, (hx + 0.06, hy - 0.12, hz2 - 0.05), seg=12)
    if level >= 2:
        # intercom grille and the hose reel
        box(m, "enamel", (0.36, 0.14, 0.42), (0, -0.25, 0.62), r=0.02)
        box(m, "darksteel", (0.28, 0.02, 0.24), (0, -0.325, 0.66), r=0.01)
        for j in range(5):
            box(m, "steel", (0.26, 0.025, 0.014), (0, -0.33, 0.57 + j * 0.042), r=0.003)
        cyl(m, "olive", 0.24, 0.14, (0.4, 0.0, 0.62), axis="X", seg=24)
        cyl(m, "rubber", 0.19, 0.12, (0.4, 0.0, 0.62), axis="X", seg=24)
        tube(m, "rubber", [(0.46, -0.05, 0.5), (0.6, -0.35, 0.3), (0.55, -0.6, 0.02), (0.1, -0.8, 0.02)], 0.018)
    if level in (1, 2):
        beacon(m, (dx, 0, hz + 0.58), energy=8.0)
    if level == 3:
        rod(m, "steel", (0, 0, hz + 0.58), (0, 0, hz + 1.4), 0.025)
        for k in range(4):
            rod(m, "steel", (0, 0, hz + 0.8 + k * 0.18), (0.16 * (1 if k % 2 else -1), 0, hz + 0.8 + k * 0.18), 0.01)
        beacon(m, (0, 0, hz + 1.4), energy=12.0)
        box(m, "chrome", (0.14, 0.02, 0.16), (0, 0.07, hz + 1.48), r=0.01)
    return m


# --------------------------------------------------------------------------- 2.4 the reactor pit and its tender

def reactor(level, tender=True):
    m = Model()
    R = 2.2
    # the pit: a dark floor ring sunk below a curb, a railing round it
    cyl(m, "concrete_dark", R, 0.02, (0, 0, 0.01), seg=48)
    for k in range(24):
        a = TAU * k / 24
        box(m, "concrete", (0.6, 0.3, 0.25), (R * math.cos(a), R * math.sin(a), 0.125), r=0.03, rot=(0, 0, a + math.pi / 2))
        if k % 2 == 0:
            box(m, "hazard", (0.58, 0.02, 0.1), ((R - 0.16) * math.cos(a), (R - 0.16) * math.sin(a), 0.2), r=0.005,
                rot=(0, 0, a + math.pi / 2))
    for k in range(12):
        if k in (8, 9):
            continue  # the gap toward the camera's side for the tender
        a = TAU * k / 12
        rod(m, "steel", ((R + 0.05) * math.cos(a), (R + 0.05) * math.sin(a), 0.25),
            ((R + 0.05) * math.cos(a), (R + 0.05) * math.sin(a), 1.1), 0.025)
    for z in (0.65, 1.1):
        pts = [((R + 0.05) * math.cos(TAU * t / 40), (R + 0.05) * math.sin(TAU * t / 40), z) for t in range(28, 41)]
        pts += [((R + 0.05) * math.cos(TAU * t / 40), (R + 0.05) * math.sin(TAU * t / 40), z) for t in range(1, 27)]
        tube(m, "olive" if z > 1 else "steel", pts, 0.022, smooth=False)
    # the frame: four I-posts
    fh = {0: 1.4, 1: 1.6, 2: 2.0, 3: 2.6}[level]
    for k in range(4):
        a = TAU * k / 4 + math.pi / 4
        x, y = 1.1 * math.cos(a), 1.1 * math.sin(a)
        box(m, "darksteel", (0.14, 0.14, fh), (x, y, 0.02 + fh / 2), r=0.01, rot=(0, 0, a))
        box(m, "hazard", (0.15, 0.15, 0.3), (x, y, 0.2), r=0.01, rot=(0, 0, a))
    ring(m, "darksteel", 1.1, 0.05, (0, 0, fh), minor=8)
    # three cradles; level n fills n of them
    for k in range(3):
        a = TAU * k / 3 - math.pi / 2
        x, y = 0.72 * math.cos(a), 0.72 * math.sin(a)
        box(m, "steel", (0.44, 0.44, 0.08), (x, y, 0.3), r=0.015)
        for g in (-1, 1):
            box(m, "steel", (0.05, 0.05, 0.75), (x + g * 0.2 * math.sin(a), y - g * 0.2 * math.cos(a), 0.7), r=0.01)
        if k < level:
            part_canister(m, (x, y, 0.34))
        else:
            box(m, "darksteel", (0.3, 0.3, 0.02), (x, y, 0.345), r=0.01)
    # the core
    if level == 0:
        cyl(m, "darksteel", 0.32, 0.9, (0, 0, 0.47), seg=24)
        cyl(m, "rust", 0.34, 0.08, (0, 0, 0.94), seg=24)
    else:
        ch = {1: 1.1, 2: 1.7, 3: 2.7}[level]
        cyl(m, "darksteel", 0.36, 0.3, (0, 0, 0.17), seg=24)
        cyl(m, "core", 0.22, ch, (0, 0, 0.3 + ch / 2), seg=24)
        for k in range(int(ch / 0.25)):
            ring(m, "darksteel", 0.24, 0.025, (0, 0, 0.4 + k * 0.25), minor=6)
        cyl(m, "darksteel", 0.32, 0.12, (0, 0, 0.32 + ch), seg=24)
        m.light((0, 0, 0.3 + ch / 2), "core", {1: 40, 2: 90, 3: 220}[level], 0.2)
        m.light((0, -0.6, 0.3 + ch * 0.7), "core", {1: 10, 2: 25, 3: 60}[level], 0.2)
    if level >= 2:
        # the cooling ring lit and cables to the ceiling
        ring(m, "darksteel", 0.85, 0.08, (0, 0, fh - 0.35), minor=10)
        ring(m, "core", 0.85, 0.03, (0, 0, fh - 0.25), minor=8)
        for k in range(4):
            a = TAU * k / 4
            top = 0.38 + {2: 1.7, 3: 2.7}[level]
            tube(m, "rubber", [(0.25 * math.cos(a), 0.25 * math.sin(a), top), (0.45 * math.cos(a), 0.45 * math.sin(a), top + 0.35),
                               (0.5 * math.cos(a), 0.5 * math.sin(a), 3.9)], 0.04)
        cyl(m, "darksteel", 0.7, 0.12, (0, 0, 3.95), seg=28)
        cyl(m, "hazard", 0.72, 0.06, (0, 0, 3.86), seg=28)
    if level == 3:
        # vents and a little steam
        for k in range(3):
            a = TAU * k / 3 + 0.5
            x, y = 1.5 * math.cos(a), 1.5 * math.sin(a)
            cyl(m, "darksteel", 0.1, 0.5, (x, y, 0.27), seg=16)
            cyl(m, "rust", 0.13, 0.04, (x, y, 0.52), seg=16)
    if tender:
        _tender(m, level, R)
    return m


def _tender(m, level, R):
    # the circular rail round the pit's curb
    rr = R + 0.45
    pts = [(rr * math.cos(TAU * t / 48), rr * math.sin(TAU * t / 48), 0.05) for t in range(49)]
    tube(m, "steel", pts, 0.03, smooth=False)
    a = -math.pi / 2 - 0.42
    x, y = rr * math.cos(a), rr * math.sin(a)
    if level == 0:
        sheet(m, (0.9, 0.7, 0.8), (x, y - 0.15, 0.4), seed=5)
        return
    yaw = a + math.pi / 2
    ca, sa = math.cos(yaw), math.sin(yaw)

    def P(lx, ly, lz):  # tender-local to model space (local x along the rail)
        return (x + lx * ca - ly * sa, y + lx * sa + ly * ca, lz)

    for side in (-1, 1):
        loft(m, "rubber", [(-0.38, 0.09, 0.13, 2.2), (0.38, 0.09, 0.13, 2.2)], loc=P(0, side * 0.3, 0.13), axis="X", seg=16)
    box(m, "hazard", (0.8, 0.5, 0.3), P(0, 0, 0.42), r=0.04, rot=(0, 0, yaw))
    box(m, "darksteel", (0.82, 0.52, 0.05), P(0, 0, 0.58), r=0.01, rot=(0, 0, yaw))
    # the arm: a turret, a shoulder, an elbow and the lead-glass camera box
    cyl(m, "darksteel", 0.16, 0.12, P(0.1, 0, 0.66), seg=20)
    sh = P(0.1, 0, 0.78)
    el = P(0.25, -0.35, 1.25)
    wr = P(0.35, -0.75, 1.05)
    ball(m, "darksteel", 0.09, sh)
    rod(m, "hazard", sh, el, 0.055)
    ball(m, "darksteel", 0.07, el)
    rod(m, "steel", el, wr, 0.045)
    ball(m, "darksteel", 0.055, wr)
    for f in (-1, 1):
        g = P(0.35 + f * 0.05, -0.92, 0.98)
        rod(m, "darksteel", wr, g, 0.015)
    # the camera box on the turret
    box(m, "darksteel", (0.26, 0.22, 0.2), P(-0.2, 0, 0.78), r=0.03, rot=(0, 0, yaw))
    box(m, "leadglass", (0.2, 0.02, 0.14), P(-0.2, -0.115, 0.78), r=0.02, rot=(0, 0, yaw))
    lamp(m, P(-0.32, -0.12, 0.88), "green", r=0.018, energy=1.0)
    tube(m, "rubber", [P(0.4, 0.2, 0.5), P(0.7, 0.4, 0.1), P(1.2, 0.6, 0.03)], 0.02)


# --------------------------------------------------------------------------- 2.5 the dispatcher

def horn(m, base, direction=(0, -1, 0), length=0.42, mouth=0.2, mat="enamel"):
    from mathutils import Vector
    b = Vector(base)
    d = Vector(direction).normalized()
    # a lathe along +Z, then rotate onto d
    import bmesh as _b
    from bunker_kit import s
    bm = s.lathe([(0.05, 0.0), (0.05, 0.08), (0.07, 0.2), (mouth * 0.8, length - 0.04), (mouth, length), (mouth * 0.93, length + 0.005),
                  (mouth * 0.75, length - 0.06), (0.05, length * 0.45), (0.0, length * 0.44)], seg=20)
    q = Vector((0, 0, 1)).rotation_difference(d)
    _b.ops.rotate(bm, cent=(0, 0, 0), matrix=q.to_matrix(), verts=bm.verts)
    _b.ops.translate(bm, vec=b, verts=bm.verts)
    m.add(mat, bm)
    cyl(m, "darksteel", 0.09, 0.12, tuple(b - d * 0.04), axis="Z", seg=16, rot=q.to_euler())


def dispatcher(level):
    m = Model()
    if level == 0:
        # a loudspeaker strapped to a hand dolly, a car battery at its foot
        rod(m, "steel", (-0.18, 0.05, 0.12), (-0.18, 0.18, 1.25), 0.018)
        rod(m, "steel", (0.18, 0.05, 0.12), (0.18, 0.18, 1.25), 0.018)
        tube(m, "steel", [(-0.18, 0.18, 1.25), (0.0, 0.22, 1.34), (0.18, 0.18, 1.25)], 0.018)
        box(m, "steel", (0.44, 0.25, 0.02), (0, -0.07, 0.04), r=0.004)
        for sx in (-0.24, 0.24):
            cyl(m, "rubber", 0.12, 0.07, (sx, 0.08, 0.12), axis="X", seg=20)
            cyl(m, "steel", 0.05, 0.08, (sx, 0.08, 0.12), axis="X", seg=12)
        box(m, "black", (0.3, 0.2, 0.22), (0, -0.05, 0.16), r=0.015)
        box(m, "rust", (0.05, 0.05, 0.03), (-0.08, -0.05, 0.285), r=0.005)
        box(m, "rust", (0.05, 0.05, 0.03), (0.08, -0.05, 0.285), r=0.005)
        horn(m, (0, 0.05, 0.85), (0.3, -1, 0.25), length=0.45, mouth=0.22)
        for z in (0.7, 1.0):
            box(m, "rubber", (0.42, 0.02, 0.03), (0, 0.07, z), r=0.005)
        tube(m, "rubber", [(0.05, 0.05, 0.3), (0.2, 0.0, 0.5), (0.05, 0.08, 0.8)], 0.008)
        return m
    # the three-wheeled base
    loft(m, "enamel", [(0.12, 0.34, 0.34, 3), (0.28, 0.3, 0.3, 3), (0.34, 0.2, 0.2, 3)], seg=24)
    box(m, "black", (0.66, 0.66, 0.06), (0, 0, 0.2), r=0.03)
    for k in range(3):
        a = TAU * k / 3 + math.pi / 2
        x, y = 0.3 * math.cos(a), 0.3 * math.sin(a)
        cyl(m, "darksteel", 0.03, 0.06, (x, y, 0.13), seg=10)
        cyl(m, "rubber", 0.08, 0.05, (x, y, 0.08), axis="X", seg=16, rot=(0, 0, a))
    mast_top = {1: 1.55, 2: 1.75, 3: 2.7}[level]
    cyl(m, "steel", 0.05, min(mast_top, 1.8) - 0.3, (0, 0.05, 0.3 + (min(mast_top, 1.8) - 0.3) / 2), seg=16)
    if level == 3:
        cyl(m, "chrome", 0.035, 0.9, (0, 0.05, 2.25), seg=16)
        cyl(m, "darksteel", 0.06, 0.06, (0, 0.05, 1.78), seg=16)
    # the CRT face
    fz = 1.32
    box(m, "enamel", (0.42, 0.36, 0.34), (0, 0.0, fz), r=0.04, taper=(0.92, 0.9))
    box(m, "black", (0.43, 0.37, 0.05), (0, 0.0, fz + 0.15), r=0.01)
    box(m, "darksteel", (0.44, 0.08, 0.3), (0, -0.17, fz), r=0.02)                   # the console bezel
    box(m, "darksteel", (0.46, 0.2, 0.04), (0, -0.25, fz + 0.18), r=0.01)            # a hood over the screen
    box(m, "crt", (0.22, 0.02, 0.15), (-0.06, -0.215, fz - 0.01), r=0.02)
    for j in range(4):
        cyl(m, "chrome", 0.012, 0.03, (0.12, -0.22, fz + 0.08 - j * 0.05), axis="Y", seg=8)
    for k in range(7):  # a waveform drawn across the screen
        h = 0.015 + 0.04 * abs(math.sin(k * 1.3))
        box(m, "white_lamp", (0.01, 0.004, h), (-0.15 + k * 0.03, -0.227, fz - 0.01), r=0.002)
    m.light((0, -0.4, fz), "crt", 2.0, 0.1)
    ball(m, "green", 0.014, (0.17, -0.22, fz + 0.12), seg=8)
    # horns
    if level == 1:
        horn(m, (0, 0.05, 1.62), (0.35, -1, 0.3))
    elif level == 2:
        horn(m, (-0.12, 0.05, 1.7), (-0.4, -1, 0.15), length=0.38, mouth=0.17)
        horn(m, (0.12, 0.05, 1.7), (0.4, -1, 0.15), length=0.38, mouth=0.17)
        beacon(m, (0, 0.05, 1.82))
    else:
        cyl(m, "darksteel", 0.12, 0.08, (0, 0.05, 2.2), seg=16)
        for k in range(4):
            a = TAU * k / 4 + math.pi / 4
            horn(m, (0.1 * math.cos(a), 0.05 + 0.1 * math.sin(a), 2.2), (math.cos(a), math.sin(a), 0.1), length=0.36, mouth=0.16)
        # the dish
        dish = s.lathe([(0.0, 0.0), (0.12, 0.02), (0.22, 0.07), (0.23, 0.08), (0.2, 0.075), (0.11, 0.03), (0.0, 0.015)], seg=24)
        import bmesh as _b
        from mathutils import Euler as _E
        _b.ops.rotate(dish, cent=(0, 0, 0), matrix=_E((math.radians(-60), 0, math.radians(25))).to_matrix(), verts=dish.verts)
        _b.ops.translate(dish, vec=(0.05, 0.12, 2.82), verts=dish.verts)
        m.add("enamel", dish)
        rod(m, "steel", (0, 0.05, 2.7), (0.05, 0.12, 2.82), 0.015)
        beacon(m, (0, 0.05, 2.62))
        box(m, "white_lamp", (0.3, 0.02, 0.06), (0, -0.3, 0.27), r=0.01, rot=(0.5, 0, 0))  # the lit nameplate on the base
        m.light((0, -0.5, 0.35), "white_lamp", 3.0, 0.1)
    if level >= 2:
        # the teleprinter on its chest with the errand slip
        box(m, "enamel", (0.44, 0.3, 0.2), (0, -0.08, 0.98), r=0.03)
        box(m, "black", (0.36, 0.2, 0.04), (0, -0.1, 1.09), r=0.01)
        cyl(m, "darksteel", 0.04, 0.32, (0, 0.02, 1.12), axis="X", seg=12)
        tube(m, "paper", [(0, -0.02, 1.12), (0, -0.22, 1.22), (0, -0.34, 1.12), (0, -0.33, 0.95)], 0.003)
        box(m, "paper", (0.18, 0.004, 0.24), (0, -0.33, 1.04), r=0.001, rot=(0.15, 0, 0))
        for k in range(6):
            box(m, "black", (0.12 - 0.02 * (k % 2), 0.002, 0.006), (0, -0.336, 1.13 - k * 0.03), r=0.0005, rot=(0.15, 0, 0))
    # the band
    box(m, "black", (0.38, 0.38, 0.06), (0, 0, 0.36), r=0.02)
    return m


# --------------------------------------------------------------------------- 2.6 service machines

def crawler(trailer=False):
    m = Model()
    for tx in (-0.2, 0.2):
        track(m, tx, 0.6, 0.16, 0.1)
    box(m, "enamel", (0.36, 0.56, 0.22), (0, 0, 0.26), r=0.04, taper=(0.9, 0.85))
    box(m, "teal", (0.37, 0.57, 0.04), (0, 0, 0.21), r=0.01)
    cyl(m, "darksteel", 0.11, 0.12, (0, 0.12, 0.42), axis="X", seg=20)
    cyl(m, "rubber", 0.09, 0.1, (0, 0.12, 0.42), axis="X", seg=20)
    tube(m, "rubber", [(0, 0.2, 0.36), (0, 0.38, 0.12), (0, 0.6, 0.02), (0.1, 1.2, 0.02)], 0.012)
    box(m, "darksteel", (0.34, 0.06, 0.06), (0, -0.3, 0.3), r=0.01)
    box(m, "glass", (0.2, 0.01, 0.025), (-0.04, -0.333, 0.3), r=0.004)
    lamp(m, (0.12, -0.28, 0.36), "green", r=0.014, energy=0.8, axis="-Y")
    rod(m, "steel", (-0.12, 0.2, 0.37), (-0.12, 0.2, 0.75), 0.006)
    ball(m, "green", 0.012, (-0.12, 0.2, 0.76))
    if trailer:
        rod(m, "steel", (0, 0.28, 0.12), (0, 0.55, 0.12), 0.015)
        box(m, "steel", (0.4, 0.5, 0.04), (0, 0.85, 0.15), r=0.01)
        for sx in (-0.22, 0.22):
            cyl(m, "rubber", 0.07, 0.05, (sx, 0.85, 0.07), axis="X", seg=16)
        for j in range(2):
            box(m, "cardboard", (0.18, 0.2, 0.16), (-0.09 + j * 0.18, 0.85, 0.25), r=0.01)
        box(m, "wood", (0.3, 0.22, 0.12), (0, 0.85, 0.39), r=0.01)
    return m


def pipe_walker():
    m = Model()
    # a piece of wall with its pipe for context
    box(m, "concrete", (1.4, 0.2, 2.0), (0, 0.35, 1.0), r=0.02)
    for z in (1.6, 1.25):
        cyl(m, "steel" if z > 1.5 else "rust", 0.06, 1.38, (0, 0.18, z), axis="X", seg=16)
    for x in (-0.55, 0.55):
        box(m, "darksteel", (0.06, 0.14, 0.5), (x, 0.22, 1.4), r=0.01)
    # the walker clamped on the upper pipe
    px, pz = 0.05, 1.6
    loft(m, "enamel", [(-0.18, 0.1, 0.13, 3), (0.0, 0.12, 0.15, 3), (0.18, 0.1, 0.13, 3)], loc=(px, 0.04, pz), axis="X",
         seg=20, round_caps=0.03)
    box(m, "olive", (0.37, 0.2, 0.04), (px, 0.04, pz + 0.12), r=0.01)
    for cx in (-0.14, 0.14):
        ring(m, "darksteel", 0.08, 0.02, (px + cx, 0.18, pz), axis="X", minor=6)
        rod(m, "darksteel", (px + cx, 0.06, pz), (px + cx, 0.14, pz), 0.02)
    ball(m, "glass", 0.04, (px - 0.1, -0.09, pz - 0.02), scale=(1, 0.5, 1))
    lamp(m, (px + 0.1, -0.1, pz + 0.02), "green", r=0.013, energy=0.8, axis="-Y")
    # a sensor arm feeling the lower pipe
    rod(m, "steel", (px, -0.02, pz - 0.1), (px + 0.1, 0.04, 1.3), 0.012)
    ball(m, "darksteel", 0.022, (px + 0.1, 0.06, 1.3))
    return m


def welder():
    m = Model()
    # a three-legged stand with a torch arm, working on a pipe joint
    for k in range(3):
        a = TAU * k / 3 + math.pi / 2
        rod(m, "steel", (0, 0, 0.9), (0.45 * math.cos(a), 0.45 * math.sin(a), 0.02), 0.022)
        ball(m, "rubber", 0.03, (0.45 * math.cos(a), 0.45 * math.sin(a), 0.03))
    cyl(m, "enamel", 0.16, 0.28, (0, 0, 1.02), seg=20)
    cyl(m, "orange", 0.165, 0.04, (0, 0, 1.12), seg=20)
    cyl(m, "rust", 0.11, 0.5, (0.32, 0.18, 0.27), seg=16)  # the gas bottle
    lathe(m, "rust", [(0.11, 0), (0.06, 0.08), (0.02, 0.1)], loc=(0.32, 0.18, 0.52), seg=16)
    tube(m, "rubber", [(0.32, 0.18, 0.6), (0.2, 0.1, 1.0), (0.05, 0.0, 1.15)], 0.01)
    ball(m, "darksteel", 0.05, (0, -0.05, 1.18))
    rod(m, "steel", (0, -0.05, 1.18), (0.05, -0.45, 1.32), 0.025)
    ball(m, "darksteel", 0.035, (0.05, -0.45, 1.32))
    rod(m, "chrome", (0.05, -0.45, 1.32), (0.1, -0.62, 1.12), 0.015)
    cyl(m, "brass", 0.012, 0.08, (0.11, -0.65, 1.08), seg=10, rot=(0.5, 0, 0))
    box(m, "glass", (0.16, 0.02, 0.1), (-0.05, -0.15, 1.08), r=0.02)
    lamp(m, (0.1, -0.16, 1.12), "green", r=0.012, energy=0.6, axis="-Y")
    # the work: a pipe on two stands and the spark
    cyl(m, "steel", 0.06, 1.0, (0.1, -0.75, 1.0), axis="X", seg=16)
    for x in (-0.3, 0.5):
        rod(m, "darksteel", (x, -0.75, 0.0), (x, -0.75, 0.94), 0.02)
        box(m, "darksteel", (0.2, 0.2, 0.03), (x, -0.75, 0.015), r=0.005)
    ball(m, "spark", 0.02, (0.11, -0.69, 1.04))
    for k in range(6):
        a = k * 1.1
        rod(m, "spark", (0.11, -0.69, 1.04), (0.11 + 0.08 * math.cos(a), -0.69 - 0.04, 1.04 + 0.06 * math.sin(a)), 0.002, seg=4)
    m.light((0.11, -0.6, 1.06), "spark", 8.0, 0.02)
    return m


# --------------------------------------------------------------------------- 2.7 the courier

def courier(parts):
    m = Model()
    box(m, "enamel", (0.6, 1.0, 0.22), (0, 0, 0.3), r=0.03)
    box(m, "hazard", (0.61, 1.01, 0.06), (0, 0, 0.36), r=0.01)
    box(m, "label", (0.18, 0.004, 0.08), (0.15, -0.502, 0.27), r=0.002)
    box(m, "darksteel", (0.62, 1.02, 0.04), (0, 0, 0.42), r=0.01)
    for sx in (-0.33, 0.33):
        for sy in (-0.34, 0.34):
            cyl(m, "rubber", 0.14, 0.13, (sx, sy, 0.14), axis="X", seg=24, r=0.02)
            cyl(m, "darksteel", 0.09, 0.135, (sx, sy, 0.14), axis="X", seg=16)
            for b in range(5):
                a = TAU * b / 5
                cyl(m, "steel", 0.012, 0.14, (sx, sy + 0.06 * math.cos(a), 0.14 + 0.06 * math.sin(a)), axis="X", seg=6)
            if parts >= 1:
                loft(m, "darksteel", [(-0.2, 0.06, 0.06, 4), (0.2, 0.06, 0.06, 4)], loc=(sx * 1.05, sy, 0.3), axis="Y", seg=8)
                box(m, "hazard", (0.13, 0.36, 0.03), (sx * 1.05, sy, 0.31), r=0.01)
    # the cradle with the part
    if parts < 2:
        for cy in (-0.22, 0.22):
            tube(m, "steel", [(-0.2, cy, 0.44), (-0.22, cy, 0.7), (0.22, cy, 0.7), (0.2, cy, 0.44)], 0.02, smooth=False)
    part_canister(m, (0, 0, 0.44), glow=True)
    # the reel and its cable home
    cyl(m, "darksteel", 0.17, 0.2, (0, 0.42, 0.62), axis="X", seg=24)
    cyl(m, "rubber", 0.14, 0.18, (0, 0.42, 0.62), axis="X", seg=24)
    tube(m, "rubber", [(0, 0.55, 0.55), (0.0, 0.7, 0.2), (0.05, 0.9, 0.02), (0.3, 1.6, 0.02), (0.1, 2.2, 0.02)], 0.012)
    # the lamp(s)
    box(m, "darksteel", (0.14, 0.1, 0.1), (0.18, -0.52, 0.48), r=0.02)
    box(m, "white_lamp", (0.1, 0.01, 0.07), (0.18, -0.575, 0.48), r=0.01)
    m.light((0.18, -0.65, 0.48), "white_lamp", 25.0, 0.05, kind="SPOT", direction=(0, -1, -0.15), spot=0.9)
    lamp(m, (-0.15, -0.51, 0.46), "green", r=0.014, energy=0.8, axis="-Y")
    if parts >= 1:
        box(m, "darksteel", (0.14, 0.1, 0.1), (-0.18, -0.52, 0.56), r=0.02)
        box(m, "white_lamp", (0.1, 0.01, 0.07), (-0.18, -0.575, 0.56), r=0.01)
        m.light((-0.18, -0.65, 0.56), "white_lamp", 20.0, 0.05, kind="SPOT", direction=(0, -1, -0.15), spot=0.9)
        # a folding crane arm that lifts the part in
        cyl(m, "darksteel", 0.06, 0.08, (-0.22, 0.25, 0.48), seg=14)
        rod(m, "enamel", (-0.22, 0.25, 0.5), (-0.25, 0.15, 1.05), 0.035)
        cyl(m, "darksteel", 0.04, 0.09, (-0.25, 0.15, 1.05), axis="X", seg=12)
        rod(m, "enamel", (-0.25, 0.15, 1.05), (-0.02, -0.12, 1.12), 0.03)
        rod(m, "steel", (-0.02, -0.12, 1.12), (-0.02, -0.12, 0.98), 0.006, seg=6)
        cyl(m, "darksteel", 0.05, 0.03, (-0.02, -0.12, 0.97), seg=12)
        # the trefoil plate
        box(m, "loot_yellow", (0.24, 0.01, 0.16), (0.0, -0.515, 0.3), r=0.01)
        cyl(m, "black", 0.025, 0.012, (0, -0.522, 0.3), axis="Y", seg=12)
        for k in range(3):
            a = TAU * k / 3 + math.pi / 2
            ball(m, "black", 0.035, (0.05 * math.cos(a), -0.521, 0.3 + 0.05 * math.sin(a)), seg=8, scale=(1, 0.15, 1))
    if parts >= 2:
        lathe(m, "leadglass", [(0.3, 0), (0.3, 0.2), (0.25, 0.4), (0.12, 0.52), (0, 0.55)], loc=(0, -0.02, 0.44), seg=28)
        ring(m, "darksteel", 0.3, 0.02, (0, -0.02, 0.45), minor=6)
        beacon(m, (0.0, 0.4, 0.8))
    return m


# --------------------------------------------------------------------------- 2.8 the stall machines

def _merge_rotated(m, q, rx, pivot):
    """Add model q into m rotated by rx about the X axis through pivot (lights too)."""
    import bmesh as _b
    from mathutils import Euler as _E, Vector as _V
    R = _E((rx, 0, 0)).to_matrix()
    pv = _V(pivot)
    for mname, bms in q.parts.items():
        for bm in bms:
            _b.ops.translate(bm, vec=-pv, verts=bm.verts)
            _b.ops.rotate(bm, cent=(0, 0, 0), matrix=R, verts=bm.verts)
            _b.ops.translate(bm, vec=pv, verts=bm.verts)
            m.add(mname, bm)
    for (p, col, energy, radius, kind, direction, spot) in q.lights:
        m.lights.append((R @ (p - pv) + pv, col, energy, radius, kind, None if direction is None else tuple(R @ _V(direction)), spot))


def plotter(level):
    """An upright drafting plotter: a tilted drawing board on an A-frame, an XY gantry drawing on the sheet."""
    m = Model()
    W, H, B0 = 1.3, 1.05, 0.75     # board width and height, its bottom edge's height
    tilt = math.radians(-22)
    # the A-frame stand
    for sx in (-1, 1):
        rod(m, "darksteel", (sx * 0.6, -0.35, 0.02), (sx * 0.6, 0.0, 1.5), 0.03)
        rod(m, "darksteel", (sx * 0.6, 0.45, 0.02), (sx * 0.6, 0.0, 1.5), 0.03)
        box(m, "darksteel", (0.12, 0.95, 0.05), (sx * 0.6, 0.05, 0.025), r=0.01)
    rod(m, "darksteel", (-0.6, 0.25, 0.5), (0.6, 0.25, 0.5), 0.02)
    box(m, "enamel", (0.5, 0.35, 0.4), (0, 0.25, 0.3), r=0.03)     # the controller box at its foot
    box(m, "teal", (0.51, 0.36, 0.05), (0, 0.25, 0.47), r=0.008)
    lamp(m, (0.15, 0.07, 0.36), "green", r=0.014, energy=0.6, axis="-Y")
    tube(m, "rubber", [(-0.2, 0.25, 0.5), (-0.5, 0.1, 0.9), (-0.62, -0.05, 1.3)], 0.012)
    # the board, built upright about y = 0 and tilted back
    q = Model()
    zc = B0 + H / 2
    box(q, "enamel", (W + 0.12, 0.08, H + 0.12), (0, 0.04, zc), r=0.02)
    box(q, "teal", (W + 0.13, 0.085, 0.04), (0, 0.04, B0 - 0.04), r=0.006)
    box(q, "paper_lit" if level >= 2 else "paper", (W - 0.06, 0.01, H - 0.06), (0, -0.005, zc), r=0.003)
    if level >= 2:
        q.light((0, -0.4, zc), "white_lamp", 6.0, 0.4)
    for k in range(7):
        box(q, "ink", (0.5 - 0.08 * (k % 3), 0.004, 0.006), (-0.2 + 0.06 * (k % 2), -0.012, B0 + 0.2 + k * 0.1), r=0.001)
    box(q, "ink", (0.006, 0.004, 0.6), (0.3, -0.012, zc), r=0.001)
    ring(q, "ink", 0.12, 0.003, (0.3, -0.012, B0 + 0.75), axis="Y", minor=4)
    # the gantry: rails top and bottom, an upright bridge, the pen head
    for z in (B0 - 0.02, B0 + H + 0.02):
        box(q, "steel", (W + 0.1, 0.05, 0.04), (0, -0.03, z), r=0.006)
    bx = 0.18
    box(q, "enamel", (0.09, 0.08, H + 0.1), (bx, -0.07, zc), r=0.02)
    for z in (B0 - 0.02, B0 + H + 0.02):
        box(q, "darksteel", (0.13, 0.1, 0.1), (bx, -0.06, z), r=0.015)
    hz = B0 + 0.62
    box(q, "enamel", (0.14, 0.12, 0.14), (bx, -0.15, hz), r=0.02)
    rod(q, "ink", (bx, -0.1, hz - 0.03), (bx, -0.02, hz - 0.03), 0.006)
    ball(q, "green", 0.012, (bx + 0.05, -0.215, hz + 0.04), seg=8)
    if level >= 2:
        cyl(q, "darksteel", 0.07, 0.04, (bx, -0.24, hz), axis="Y", seg=16)
        for k in range(6):
            a = TAU * k / 6
            rod(q, ["ink", "loot_green", "black", "ink", "rust", "black"][k], (bx + 0.05 * math.cos(a), -0.26, hz + 0.05 * math.sin(a)),
                (bx + 0.05 * math.cos(a), -0.33, hz + 0.05 * math.sin(a)), 0.008, seg=6)
    if level >= 2:
        # a paper roll over the board feeding down
        for sx in (-1, 1):
            box(q, "enamel", (0.08, 0.2, 0.3), (sx * (W / 2 + 0.06), 0.0, B0 + H + 0.2), r=0.02)
        cyl(q, "darksteel", 0.1, W + 0.1, (0, -0.02, B0 + H + 0.22), axis="X", seg=24)
        cyl(q, "paper", 0.09, W - 0.05, (0, -0.02, B0 + H + 0.22), axis="X", seg=24)
        box(q, "paper", (W - 0.06, 0.006, 0.2), (0, -0.11, B0 + H + 0.15), r=0.002)
    if level >= 3:
        bx2 = -0.35
        box(q, "enamel", (0.09, 0.08, H + 0.1), (bx2, -0.07, zc), r=0.02)
        box(q, "enamel", (0.14, 0.12, 0.14), (bx2, -0.15, B0 + 0.35), r=0.02)
        beacon(q, (W / 2 + 0.06, 0.0, B0 + H + 0.36))
    _merge_rotated(m, q, tilt, (0, 0.0, 0.75))
    if level >= 3:
        # a tape cabinet beside it feeding the drawings
        box(m, "enamel", (0.5, 0.5, 1.5), (1.05, 0.2, 0.75), r=0.02)
        box(m, "teal", (0.505, 0.505, 0.05), (1.05, 0.2, 1.45), r=0.006)
        for rx in (-0.12, 0.12):
            cyl(m, "darksteel", 0.1, 0.02, (1.05 + rx, -0.06, 1.1), axis="Y", seg=20)
        box(m, "window", (0.44, 0.01, 0.3), (1.05, -0.055, 1.1), r=0.004)
        tube(m, "rubber", [(0.85, 0.1, 0.3), (0.6, 0.15, 0.1), (0.25, 0.25, 0.25)], 0.014)
    if level >= 2:
        # a work lamp on a stalk from the frame
        tube(m, "darksteel", [(0.6, 0.0, 1.5), (0.55, -0.3, 1.95), (0.25, -0.55, 2.0)], 0.014)
        lathe(m, "teal", [(0.0, 0.1), (0.04, 0.1), (0.09, 0.0), (0.08, -0.005)], loc=(0.22, -0.58, 1.92), seg=16)
        m.light((0.22, -0.6, 1.88), "white_lamp", 15.0, 0.05, kind="SPOT", direction=(-0.1, 0.5, -0.6), spot=1.4)
    return m


def assayer(level):
    m = Model()
    # the frame
    for sx in (-0.35, 0.35):
        for sy in (-0.3, 0.3):
            box(m, "darksteel", (0.05, 0.05, 1.7), (sx, sy, 0.85), r=0.008)
    box(m, "steel", (0.8, 0.7, 0.04), (0, 0, 1.7), r=0.008)
    def hopper(x):
        loft(m, "enamel", [(1.1, 0.06, 0.06, 4), (1.35, 0.25, 0.22, 4), (1.62, 0.3, 0.26, 4), (1.66, 0.31, 0.27, 4)], loc=(x, 0, 0),
             seg=24)
        box(m, "olive", (0.63, 0.55, 0.05), (x, 0, 1.62), r=0.01)
        cyl(m, "darksteel", 0.05, 0.08, (x, 0, 1.06), seg=12)
    hopper(0.0)
    # the beam balance and its pan
    rod(m, "darksteel", (0, 0, 0.6), (0, 0, 0.9), 0.025)
    box(m, "steel", (0.6, 0.04, 0.03), (0, 0, 0.9), r=0.005)
    for sx in (-0.28, 0.28):
        rod(m, "chrome", (sx, 0, 0.9), (sx, 0, 0.78), 0.005, seg=6)
        lathe(m, "brass", [(0.0, 0.0), (0.12, 0.02), (0.13, 0.04)], loc=(sx, 0, 0.76), seg=20)
    box(m, "enamel", (0.4, 0.3, 0.5), (0, 0.05, 0.3), r=0.03)
    box(m, "crt", (0.2, 0.02, 0.1), (0, -0.105, 0.42), r=0.01)
    m.light((0, -0.3, 0.42), "crt", 0.8, 0.05)
    lamp(m, (0.14, -0.105, 0.42), "green", r=0.012, energy=0.6, axis="-Y")
    # the claw on a swing arm
    ball(m, "darksteel", 0.05, (0.35, -0.3, 1.5))
    rod(m, "steel", (0.35, -0.3, 1.5), (0.1, -0.45, 1.25), 0.025)
    ball(m, "darksteel", 0.04, (0.1, -0.45, 1.25))
    rod(m, "chrome", (0.1, -0.45, 1.25), (0.05, -0.45, 1.05), 0.018)
    for k in range(3):
        a = TAU * k / 3
        tube(m, "darksteel", [(0.05, -0.45, 1.05), (0.05 + 0.07 * math.cos(a), -0.45 + 0.07 * math.sin(a), 0.98),
                              (0.05 + 0.04 * math.cos(a), -0.45 + 0.04 * math.sin(a), 0.92)], 0.008)
    box(m, "loot_purple", (0.08, 0.08, 0.08), (0.05, -0.45, 0.93), r=0.015)
    # two chutes down to bins
    for sx in (-1, 1):
        box(m, "steel", (0.2, 0.5, 0.02), (sx * 0.5, -0.1, 0.55), r=0.004, rot=(0.5, 0, 0))
        box(m, "olive", (0.26, 0.26, 0.22), (sx * 0.5, -0.45, 0.11), r=0.02)
    if level >= 3:
        hopper(0.75)
        for sy in (-0.3, 0.3):
            box(m, "darksteel", (0.05, 0.05, 1.7), (1.1, sy, 0.85), r=0.008)
        box(m, "steel", (0.8, 0.7, 0.04), (0.75, 0, 1.7), r=0.008)
        # the conveyor along the front
        box(m, "darksteel", (1.8, 0.3, 0.06), (0.35, -0.55, 0.65), r=0.01)
        box(m, "rubber", (1.76, 0.28, 0.02), (0.35, -0.55, 0.69), r=0.005)
        for k in range(10):
            cyl(m, "steel", 0.03, 0.3, (-0.5 + k * 0.19, -0.55, 0.62), axis="Y", seg=10)
        for x in (-0.45, 1.15):
            rod(m, "darksteel", (x, -0.55, 0.0), (x, -0.55, 0.62), 0.025)
        for k, c in enumerate(["loot_grey", "loot_green", "loot_blue", "loot_purple", "loot_yellow"]):
            box(m, c, (0.1, 0.03, 0.06), (0.0 + k * 0.17, -0.71, 0.66), r=0.008)
            lamp(m, (0.0 + k * 0.17, -0.71, 0.75), "green" if k == 3 else "green_dim", r=0.012, energy=0.4 if k == 3 else 0.05,
                 axis="-Y")
        box(m, "loot_green", (0.1, 0.1, 0.06), (0.6, -0.55, 0.73), r=0.015)
        box(m, "loot_green", (0.1, 0.1, 0.06), (0.85, -0.55, 0.73), r=0.015)
    return m


def sealed_unit():
    m = Model()
    for sx in (-0.4, 0.4):
        box(m, "darksteel", (0.1, 1.0, 0.08), (sx, 0, 0.04), r=0.01)
    box(m, "olive", (0.95, 0.85, 0.9), (0, 0, 0.53), r=0.04)
    for z in (0.2, 0.86):
        box(m, "darksteel", (0.97, 0.87, 0.05), (0, 0, z), r=0.01)
    for x in (-0.47, 0.47):
        box(m, "darksteel", (0.05, 0.87, 0.9), (x, 0, 0.53), r=0.01)
    bolts_row(m, "steel", (-0.4, -0.44, 0.86), (0.4, -0.44, 0.86), 8, r=0.015)
    bolts_row(m, "steel", (-0.4, -0.44, 0.2), (0.4, -0.44, 0.2), 8, r=0.015)
    # the one lens
    lathe(m, "darksteel", [(0.17, 0), (0.17, 0.06), (0.13, 0.1), (0.0, 0.105)], loc=(0.12, -0.42, 0.55), axis="-Y", seg=28)
    ball(m, "glass", 0.11, (0.12, -0.52, 0.55), seg=20, scale=(1, 0.45, 1))
    ring(m, "green_dim", 0.12, 0.008, (0.12, -0.53, 0.55), axis="Y", minor=6)
    m.light((0.12, -0.7, 0.55), "green", 0.6, 0.05)
    # the slot and stencils
    box(m, "black", (0.3, 0.03, 0.04), (-0.22, -0.43, 0.42), r=0.008)
    box(m, "label", (0.25, 0.004, 0.1), (-0.22, -0.43, 0.7), r=0.002)
    # chains round it
    for x in (-0.25, 0.3):
        for k in range(9):
            z = 0.12 + k * 0.095
            ring(m, "steel", 0.03, 0.007, (x, -0.445, z), axis="Y" if k % 2 else "X", seg=12, minor=6)
    return m
