"""The team's self-built bunker (Docs/BunkerCamp.md): its stations at every level, made of pre-war tech in scavenged-scrap
frames. Each builder returns a Model with its origin on the floor, its front toward Blender -Y and its back to a wall at +Y."""
import math
import random

import bunker_machines as mc
from bunker_kit import Model, ball, box, cyl, lathe, loft, ring, rod, sheet, tube

TAU = 2 * math.pi


# --------------------------------------------------------------------------- scrap vocabulary

def bulb(m, x, y, z, top=3.2, energy=40.0, lit=True):
    """A bare bulb on its cord."""
    rod(m, "rubber", (x, y, top), (x, y, z + 0.07), 0.005, seg=6)
    cyl(m, "graphite", 0.022, 0.05, (x, y, z + 0.06), seg=10)
    ball(m, "bulb" if lit else "glass", 0.04, (x, y, z), seg=12, scale=(1, 1, 1.25))
    if lit:
        m.light((x, y, z - 0.05), "bulb", energy, 0.04)


def clamp_lamp(m, base, head, direction=(0, -0.3, -1), energy=60.0, lit=True):
    rod(m, "galv", base, head, 0.01, seg=8)
    ball(m, "graphite", 0.02, base, seg=8)
    lathe(m, "galv", [(0.0, 0.11), (0.03, 0.11), (0.085, 0.0), (0.08, -0.005)], loc=head, seg=16)
    if lit:
        ball(m, "bulb", 0.03, (head[0], head[1], head[2] + 0.02), seg=10)
        m.light((head[0], head[1], head[2] - 0.05), "bulb", energy, 0.05, kind="SPOT", direction=direction, spot=1.6)


def headlamp(m, loc, direction=(0, -1, -0.4), energy=80.0, lit=True):
    """A car headlamp used as a work light."""
    x, y, z = loc
    lathe(m, "chrome", [(0.0, -0.06), (0.06, -0.05), (0.09, 0.0), (0.095, 0.02)], loc=(x, y + 0.02, z), axis="-Y", seg=20)
    cyl(m, "bulb" if lit else "glass", 0.085, 0.01, (x, y - 0.0, z), axis="Y", seg=20)
    if lit:
        m.light((x, y - 0.15, z), "bulb", energy, 0.06, kind="SPOT", direction=direction, spot=1.2)


def crt(m, loc, w=0.42, screen="amber_screen", case="composite", lit=True, energy=2.0):
    """A CRT monitor: a deep tapered back, a screen in a bezel."""
    x, y, z = loc
    h = w * 0.85
    box(m, case, (w, w * 0.5, h), (x, y, z + h / 2), r=0.03)
    box(m, case, (w * 0.7, w * 0.5, h * 0.7), (x, y + w * 0.45, z + h * 0.45), r=0.04)
    box(m, screen if lit else "glass", (w * 0.78, 0.02, h * 0.68), (x - w * 0.03, y - w * 0.25 - 0.005, z + h * 0.54), r=0.03)
    if lit:
        m.light((x, y - w * 0.6, z + h * 0.5), screen, energy, 0.1)
        for k in range(4):
            box(m, "bulb", (w * 0.4 - 0.04 * (k % 2), 0.004, 0.008), (x - w * 0.15, y - w * 0.25 - 0.018, z + h * 0.72 - k * 0.035), r=0.001)


def keyboard(m, loc):
    x, y, z = loc
    box(m, "composite", (0.42, 0.16, 0.035), (x, y, z + 0.018), r=0.01, rot=(0.08, 0, 0))
    for r_ in range(3):
        box(m, "graphite", (0.38, 0.03, 0.01), (x, y - 0.05 + r_ * 0.045, z + 0.04), r=0.003)


def speaker(m, loc, w=0.24):
    x, y, z = loc
    box(m, "wood", (w, w * 0.8, w * 1.3), (x, y, z + w * 0.65), r=0.01)
    cyl(m, "graphite", w * 0.36, 0.02, (x, y - w * 0.4, z + w * 0.75), axis="Y", seg=20)
    cyl(m, "rubber", w * 0.14, 0.03, (x, y - w * 0.41, z + w * 0.75), axis="Y", seg=14)


def scaffold(m, x0, x1, y0, y1, h, beams=(0.9, 2.1), mat="galv", uprights=None):
    xs = uprights or [x0, x1]
    for x in xs:
        for y in (y0, y1):
            rod(m, mat, (x, y, 0), (x, y, h), 0.024, seg=10)
            box(m, "darksteel", (0.12, 0.12, 0.01), (x, y, 0.005), r=0.003)
    for z in beams:
        for y in (y0, y1):
            rod(m, mat, (x0, y, z), (x1, y, z), 0.022, seg=10)
        for x in xs:
            rod(m, mat, (x, y0, z), (x, y1, z), 0.02, seg=10)
            for y in (y0, y1):
                ball(m, "darksteel", 0.035, (x, y, z), seg=8)


def pallet(m, loc, w=1.2, d=0.8):
    x, y, z = loc
    for k in range(5):
        box(m, "wood", (w, 0.1, 0.022), (x, y - d / 2 + 0.05 + k * (d - 0.1) / 4, z + 0.133), r=0.004)
    for k in range(3):
        box(m, "wood", (0.1, d, 0.1), (x - w / 2 + 0.05 + k * (w - 0.1) / 2, y, z + 0.072), r=0.006)
        box(m, "wood", (0.1, d, 0.022), (x - w / 2 + 0.05 + k * (w - 0.1) / 2, y, z + 0.011), r=0.004)


def jerrycan(m, loc, yaw=0.0, mat="jerry"):
    x, y, z = loc
    box(m, mat, (0.16, 0.34, 0.46), (x, y, z + 0.23), r=0.025, rot=(0, 0, yaw))
    rod(m, mat, (x, y - 0.1, z + 0.47), (x, y + 0.06, z + 0.47), 0.012)
    cyl(m, mat, 0.025, 0.05, (x, y + 0.13, z + 0.47), seg=10)


def drum(m, loc, r=0.29, h=0.88, mat="rustsheet"):
    x, y, z = loc
    cyl(m, mat, r, h, (x, y, z + h / 2), seg=24)
    for zz in (0.3, 0.6):
        ring(m, mat, r + 0.005, 0.012, (x, y, z + zz * h), minor=6)


def car_seat(m, loc, yaw=0.0, mat="fabric"):
    x, y, z = loc
    c, s_ = math.cos(yaw), math.sin(yaw)

    def P(lx, ly, lz):
        return (x + lx * c - ly * s_, y + lx * s_ + ly * c, z + lz)

    box(m, mat, (0.5, 0.5, 0.14), P(0, 0, 0.42), r=0.05, rot=(0, 0, yaw))
    box(m, mat, (0.5, 0.14, 0.62), P(0, 0.26, 0.76), r=0.05, rot=(-0.2, 0, yaw))
    box(m, mat, (0.28, 0.12, 0.16), P(0, 0.33, 1.15), r=0.05, rot=(-0.2, 0, yaw))
    box(m, "darksteel", (0.44, 0.44, 0.06), P(0, 0, 0.32), r=0.01, rot=(0, 0, yaw))
    for lx in (-0.18, 0.18):
        for ly in (-0.18, 0.18):
            rod(m, "darksteel", P(lx, ly, 0.0), P(lx, ly, 0.3), 0.015)


def stool(m, loc, h=0.48):
    x, y, z = loc
    cyl(m, "wood", 0.17, 0.04, (x, y, z + h), seg=16)
    for k in range(3):
        a = TAU * k / 3
        rod(m, "galv", (x + 0.15 * math.cos(a), y + 0.15 * math.sin(a), z), (x + 0.08 * math.cos(a), y + 0.08 * math.sin(a), z + h - 0.02), 0.012)


def crate(m, loc, s=0.5, yaw=0.0, mat="wood"):
    x, y, z = loc
    box(m, mat, (s, s, s * 0.8), (x, y, z + s * 0.4), r=0.01, rot=(0, 0, yaw))
    box(m, "darksteel", (s + 0.01, s + 0.01, 0.03), (x, y, z + s * 0.6), r=0.004, rot=(0, 0, yaw))


def note(m, loc, body="?", size=0.08, yaw=0.0):
    """A paper note taped to a surface (facing -Y), with a word on it."""
    x, y, z = loc
    box(m, "paper", (size * 1.6, 0.004, size * 2.0), (x, y, z), r=0.001, rot=(0, yaw, 0))
    box(m, "tape", (size * 0.8, 0.005, 0.02), (x, y - 0.001, z + size), r=0.001)
    m.texts.append((body, (x, y - 0.006, z - size * 0.6), (math.radians(90), 0, 0), size * 1.3, "ink"))


def cable(m, pts, r=0.012, mat="rubber"):
    tube(m, mat, pts, r)


def ai_cam(m, loc, yaw=0.0, lit=True):
    """The AI's eye in a room: a small camera on a bracket with an amber lamp."""
    x, y, z = loc
    box(m, "galv", (0.04, 0.12, 0.04), (x, y + 0.06, z + 0.05), r=0.006)
    box(m, "graphite", (0.1, 0.2, 0.09), (x, y - 0.03, z), r=0.015, rot=(0.25, 0, yaw))
    cyl(m, "glass", 0.03, 0.02, (x, y - 0.135, z - 0.025), axis="Y", seg=12)
    if lit:
        ball(m, "amber_lamp", 0.012, (x + 0.035, y - 0.125, z + 0.02), seg=8)
        m.light((x, y - 0.25, z), "amber_lamp", 0.5, 0.02)


def amber_pip(m, loc):
    ball(m, "amber_lamp", 0.014, loc, seg=8)
    m.light((loc[0], loc[1] - 0.06, loc[2]), "amber_lamp", 0.4, 0.02)


def bench(m, x0, x1, y, depth=0.65, h=0.9, top="plywood"):
    box(m, top, (x1 - x0, depth, 0.04), ((x0 + x1) / 2, y, h - 0.02), r=0.006)
    for x in (x0 + 0.05, x1 - 0.05):
        for yy in (y - depth / 2 + 0.05, y + depth / 2 - 0.05):
            box(m, "darksteel", (0.04, 0.04, h - 0.04), (x, yy, (h - 0.04) / 2), r=0.004)
    box(m, "plywood", (x1 - x0 - 0.1, depth - 0.1, 0.02), ((x0 + x1) / 2, y, 0.2), r=0.004)


def tarp_pile(m, loc, size=(1.2, 0.9, 0.6), seed=3):
    sheet(m, size, (loc[0], loc[1], size[2] / 2), seed=seed)


# --------------------------------------------------------------------------- 4.1 crew room: the specialist rig

def crew_rig(level):
    m = Model()
    W = 3.6
    x0, x1, y0, y1 = -W / 2, W / 2, -0.1, 0.55
    ups = [x0, x0 + 0.9, x0 + 1.8, x0 + 2.7, x1]
    if level == 0:
        scaffold(m, x0, x0 + 1.8, y0, y1, 2.4, beams=(2.1,), uprights=[x0, x0 + 1.8])
        for k in range(3):
            rod(m, "galv", (0.3 + k * 0.12, -0.3, 0.04 + k * 0.05), (1.6 + k * 0.1, 0.2, 0.06 + k * 0.05), 0.024)
        tarp_pile(m, (0.6, -0.1), (1.3, 0.9, 0.55))
        note(m, (-1.3, y1 + 0.25, 1.5), "?", size=0.1)
        return m
    bays = min(level, 4)
    xe = x0 + 0.9 * bays
    scaffold(m, x0, xe, y0, y1, 2.1, beams=(2.1,), uprights=ups[:bays + 1])
    box(m, "plywood", (xe - x0, 0.02, 1.9), ((x0 + xe) / 2, y1 + 0.03, 1.15), r=0.003)   # a plywood back, bay by bay
    for k in range(bays):   # cable bundles zip-tied along the top rail, taped labels on each bay
        tube(m, "rubber", [(x0 + 0.9 * k + 0.05, y1 - 0.02, 2.05), (x0 + 0.9 * k + 0.45, y1 - 0.02, 1.98), (x0 + 0.9 * k + 0.85, y1 - 0.02, 2.05)], 0.018)
        box(m, "tape", (0.22, 0.006, 0.05), (x0 + 0.9 * k + 0.45, y1 - 0.01, 1.92), r=0.001)
    # bay 1: the screwdriver bench
    bx = x0 + 0.45
    bench(m, x0 + 0.03, x0 + 0.87, 0.22)
    box(m, "plywood", (0.82, 0.02, 0.8), (bx, y1, 1.45), r=0.003)            # the pegboard
    for k in range(7):
        rod(m, "steel", (bx - 0.33 + k * 0.11, y1 - 0.0, 1.52 + 0.08 * (k % 3)), (bx - 0.33 + k * 0.11, y1 - 0.05, 1.52 + 0.08 * (k % 3)), 0.004, seg=4)
        rod(m, ["darksteel", "loot_yellow", "darksteel", "rust", "loot_green", "darksteel", "steel"][k],
            (bx - 0.33 + k * 0.11, y1 - 0.03, 1.25), (bx - 0.33 + k * 0.11, y1 - 0.03, 1.5 + 0.08 * (k % 3)), 0.012, seg=6)
    box(m, "darksteel", (0.16, 0.12, 0.1), (bx - 0.2, 0.0, 0.95), r=0.01)   # the vice
    rod(m, "chrome", (bx - 0.2, -0.06, 0.96), (bx - 0.2, -0.2, 0.96), 0.01)
    rod(m, "chrome", (bx - 0.26, -0.2, 0.96), (bx - 0.14, -0.2, 0.96), 0.008)
    for k in range(3):
        box(m, "loot_yellow" if k == 0 else "darksteel", (0.03, 0.18, 0.03), (bx + 0.05 + k * 0.08, -0.05, 0.915), r=0.008)
    headlamp(m, (bx + 0.2, y1 - 0.05, 2.0), direction=(0, -0.4, -1))
    amber_pip(m, (bx + 0.3, y1 - 0.02, 1.0))
    if level >= 2:
        # bay 2: the keyboard station
        kx = x0 + 1.35
        bench(m, x0 + 0.93, x0 + 1.77, 0.22, top="rustsheet")
        crt(m, (kx, 0.3, 0.9), w=0.44)
        keyboard(m, (kx, 0.0, 0.9))
        car_seat(m, (kx, -0.75, 0), yaw=math.pi)
        cable(m, [(kx + 0.15, 0.5, 1.0), (kx + 0.3, 0.4, 0.6), (kx + 0.1, 0.45, 0.25), (kx - 0.2, 0.5, 0.21)], 0.012)
        box(m, "composite", (0.3, 0.35, 0.12), (kx - 0.25, 0.25, 0.27), r=0.02)   # a pre-war drive on the shelf
        amber_pip(m, (kx - 0.12, 0.07, 0.29))
    if level >= 3:
        # bay 3: the radio desk
        rx = x0 + 2.25
        bench(m, x0 + 1.83, x0 + 2.67, 0.22, top="wood")
        box(m, "wood", (0.6, 0.35, 0.32), (rx, 0.3, 1.06), r=0.015)
        box(m, "amber_screen", (0.3, 0.01, 0.07), (rx - 0.08, 0.12, 1.12), r=0.005)
        m.light((rx, -0.1, 1.1), "amber_screen", 2.0, 0.05)
        for k in range(3):
            cyl(m, "chrome", 0.025, 0.02, (rx - 0.2 + k * 0.1, 0.12, 0.98), axis="Y", seg=12)
        cyl(m, "graphite", 0.05, 0.03, (rx + 0.18, 0.12, 1.06), axis="Y", seg=16)
        for k in range(3):   # valves on top glowing
            cyl(m, "glass", 0.025, 0.1, (rx - 0.1 + k * 0.1, 0.38, 1.27), seg=10)
            ball(m, "amber_lamp", 0.012, (rx - 0.1 + k * 0.1, 0.38, 1.25), seg=6)
        ring(m, "graphite", 0.09, 0.012, (rx - 0.25, -0.05, 1.0), axis="Y", minor=6)     # the headset
        cyl(m, "graphite", 0.04, 0.04, (rx - 0.34, -0.05, 0.94), axis="X", seg=12)
        cyl(m, "graphite", 0.04, 0.04, (rx - 0.16, -0.05, 0.94), axis="X", seg=12)
        pts = [(rx + 0.25, 0.4, 1.22)]
        for k in range(6):
            pts.append((rx + 0.25 + (0.12 if k % 2 else -0.12), 0.45, 1.5 + k * 0.28))
        tube(m, "copper", pts, 0.012, smooth=False)
        rod(m, "galv", (rx + 0.25, 0.4, 1.0), (rx + 0.25, 0.4, 3.0), 0.02)
        rod(m, "copper", (rx - 0.6, 0.45, 2.9), (rx + 1.1, 0.45, 2.9), 0.008)
        for k in range(4):
            box(m, "graphite", (0.05, 0.05, 0.05), (rx - 0.6 + k * 0.56, 0.45, 2.9), r=0.01)
    if level >= 4:
        # bay 4: the tablet dock
        tx = x0 + 3.15
        bench(m, x0 + 2.73, x1 - 0.03, 0.22, top="rustsheet")
        box(m, "graphite", (0.7, 0.3, 0.08), (tx, 0.25, 0.94), r=0.02)
        box(m, "composite", (0.72, 0.32, 0.03), (tx, 0.25, 0.995), r=0.01)
        for k in range(4):
            box(m, "graphite", (0.16, 0.02, 0.23), (tx - 0.25 + k * 0.165, 0.25, 1.11), r=0.01, rot=(-0.25, 0, 0))
            box(m, "tablet", (0.13, 0.01, 0.18), (tx - 0.25 + k * 0.165, 0.235, 1.11), r=0.008, rot=(-0.25, 0, 0))
        m.light((tx, -0.1, 1.15), "tablet", 6.0, 0.15)
        cable(m, [(tx - 0.3, 0.3, 0.92), (tx - 0.1, 0.45, 0.5), (tx + 0.2, 0.45, 0.22)], 0.015)
        crt(m, (tx, 0.3, 1.52), w=0.3)   # the dock's own status screen on the frame
        for x in (tx - 0.4, tx + 0.4):   # an angle-iron frame round the pre-war cradle
            box(m, "rustsheet", (0.04, 0.04, 0.6), (x, 0.08, 1.2), r=0.003)
        box(m, "rustsheet", (0.84, 0.04, 0.04), (tx, 0.08, 1.5), r=0.003)
        amber_pip(m, (tx + 0.3, 0.08, 1.45))
    return m


# --------------------------------------------------------------------------- 4.2 supply room: the dispenser

def _vending(m, lit, items):
    W, D, H = 1.0, 0.8, 1.85
    box(m, "composite", (W, D, H), (0, 0, H / 2), r=0.03)
    box(m, "graphite", (W + 0.01, D + 0.01, 0.08), (0, 0, H - 0.1), r=0.01)
    for (fx, fz, fw, fh) in ((-0.13, 0.32, 0.66, 0.06), (-0.13, 1.68, 0.66, 0.06), (-0.45, 1.0, 0.04, 1.4), (0.19, 1.0, 0.04, 1.4)):
        box(m, "graphite", (fw, 0.03, fh), (fx, -D / 2 - 0.005, fz), r=0.008)
    box(m, "darksteel", (0.6, 0.02, 1.32), (-0.13, D / 2 - 0.12, 1.0), r=0.0)
    box(m, "window", (0.6, 0.02, 1.32), (-0.13, -D / 2 - 0.02, 1.0), r=0.005)
    for k in range(4):
        z = 0.42 + k * 0.32
        box(m, "galv", (0.58, 0.5, 0.012), (-0.13, -0.05, z), r=0.002)
        if lit:
            for j in range(4):
                kind = items[(k * 4 + j) % len(items)]
                x = -0.37 + j * 0.16
                if kind == "flash":
                    cyl(m, "graphite", 0.03, 0.18, (x, -0.2, z + 0.04), axis="X", seg=12)
                    cyl(m, "chrome", 0.04, 0.03, (x + 0.1, -0.2, z + 0.04), axis="X", seg=12)
                elif kind == "med":
                    box(m, "label", (0.12, 0.08, 0.1), (x, -0.2, z + 0.06), r=0.01)
                    box(m, "rust", (0.03, 0.082, 0.08), (x, -0.2, z + 0.06), r=0.002)
                elif kind == "coffee":
                    cyl(m, "tins", 0.04, 0.1, (x, -0.2, z + 0.06), seg=12)
                elif kind == "finder":
                    box(m, "graphite", (0.1, 0.06, 0.14), (x, -0.2, z + 0.08), r=0.01)
                    rod(m, "chrome", (x + 0.03, -0.2, z + 0.15), (x + 0.03, -0.2, z + 0.27), 0.004)
                else:
                    box(m, "fabric", (0.12, 0.08, 0.1), (x, -0.2, z + 0.06), r=0.02)
    # the right panel: the AI's screen where the coin slot was, a keypad, a hatch
    box(m, "amber_screen" if lit else "glass", (0.18, 0.02, 0.12), (0.34, -D / 2 - 0.01, 1.35), r=0.01)
    for r_ in range(3):
        for c in range(3):
            box(m, "graphite", (0.035, 0.015, 0.03), (0.29 + c * 0.05, -D / 2 - 0.008, 1.15 - r_ * 0.045), r=0.004)
    box(m, "graphite", (0.7, 0.03, 0.2), (0.0, -D / 2 - 0.01, 0.17), r=0.01)
    # scrap: a rusty sheet riveted over a hole, tape, a cable out of the back
    box(m, "rustsheet", (0.02, 0.5, 0.6), (W / 2 + 0.01, 0.0, 0.7), r=0.003)
    for k in range(6):
        ball(m, "steel", 0.008, (W / 2 + 0.022, -0.22 + (k % 3) * 0.22, 0.44 + (k // 3) * 0.52), seg=6)
    box(m, "tape", (0.25, 0.005, 0.05), (-0.3, -D / 2 - 0.03, 1.55), r=0.001, rot=(0, 0.3, 0))
    box(m, "tape", (0.25, 0.005, 0.05), (-0.1, -D / 2 - 0.03, 0.6), r=0.001, rot=(0, -0.4, 0))
    cable(m, [(0.3, D / 2, 0.4), (0.4, D / 2 + 0.2, 0.1), (0.8, D / 2 + 0.25, 0.02)], 0.015)
    if lit:
        m.light((-0.13, -0.3, 1.2), "white_lamp", 8.0, 0.2)
        m.light((0.34, -0.6, 1.35), "amber_screen", 1.0, 0.05)


def shelves(m, x, y, full=1.0, seed=0):
    rnd = random.Random(seed)
    for xx in (x - 0.55, x + 0.55):
        for yy in (y - 0.22, y + 0.22):
            rod(m, "galv", (xx, yy, 0), (xx, yy, 1.9), 0.015)
    for k, z in enumerate((0.15, 0.6, 1.05, 1.5, 1.88)):
        box(m, "galv", (1.14, 0.46, 0.02), (x, y, z), r=0.003)
        if z < 1.8:
            n = int(5 * full)
            for j in range(n):
                mat = rnd.choice(["cardboard", "tins", "jerry", "cardboard", "label"])
                hh = rnd.uniform(0.12, 0.3)
                box(m, mat, (0.18, 0.3, hh), (x - 0.45 + j * 0.22, y, z + hh / 2 + 0.01), r=0.01)


def dispenser(level):
    m = Model()
    if level == 0:
        q = Model()
        _vending(q, False, [])
        mc._merge_rotated(m, q, math.radians(-88), (0, -0.4, 0))
        shelves(m, -1.4, 0.3, full=0.0)
        tarp_pile(m, (1.2, 0.2), (0.8, 0.7, 0.4), seed=9)
        note(m, (-1.4, 0.08, 1.2), "?", size=0.1)
        return m
    _vending(m, True, ["flash", "med"] + (["coffee"] if level >= 2 else []) + (["finder"] if level >= 3 else []) +
             (["boots"] if level >= 4 else []))
    shelves(m, -1.4, 0.3, full=0.6 if level < 4 else 1.0, seed=level)
    bulb(m, -0.4, -0.6, 2.4, energy=25.0)
    if level >= 2:
        # the coffee contraption on its right side
        cx = 0.68
        box(m, "rustsheet", (0.3, 0.4, 0.04), (cx, 0.0, 1.0), r=0.005)
        cyl(m, "copper", 0.16, 0.55, (cx + 0.05, 0.05, 1.3), seg=20)
        lathe(m, "copper", [(0.16, 0), (0.1, 0.08), (0.03, 0.12)], loc=(cx + 0.05, 0.05, 1.57), seg=16)
        cyl(m, "composite", 0.07, 0.02, (cx + 0.05, -0.12, 1.4), axis="Y", seg=16)   # a pressure gauge
        cyl(m, "paper", 0.06, 0.005, (cx + 0.05, -0.132, 1.4), axis="Y", seg=16)
        cyl(m, "chrome", 0.05, 0.03, (cx, -0.075, 1.32), axis="Y", seg=16)
        cyl(m, "paper", 0.04, 0.005, (cx, -0.092, 1.32), axis="Y", seg=16)
        tube(m, "copper", [(cx, 0.05, 1.55), (cx + 0.12, -0.05, 1.6), (cx + 0.1, -0.15, 1.2), (cx, -0.15, 1.12)], 0.01)
        cyl(m, "glass", 0.06, 0.16, (cx, -0.12, 1.1), seg=16)
        cyl(m, "wood", 0.065, 0.02, (cx, -0.12, 1.02), seg=16)
        amber_pip(m, (cx + 0.1, -0.18, 1.0))
    if level >= 3:
        # the finder test rig on its top
        box(m, "darksteel", (0.6, 0.5, 0.03), (0.1, 0.0, 1.87), r=0.005)
        box(m, "composite", (0.32, 0.3, 0.2), (-0.15, 0.0, 1.98), r=0.02)
        box(m, "amber_screen", (0.18, 0.01, 0.12), (-0.15, -0.155, 1.99), r=0.01)
        rod(m, "galv", (0.25, 0.1, 1.88), (0.25, 0.1, 2.3), 0.012)
        lathe(m, "galv", [(0.0, 0.0), (0.12, 0.03), (0.2, 0.08), (0.21, 0.09)], loc=(0.25, 0.1, 2.3), seg=20)
        rod(m, "chrome", (0.1, -0.1, 1.88), (0.0, -0.15, 2.5), 0.005)
    if level >= 4:
        # the boot press beside it, and a conveyor from the shelves
        px = 1.45
        for x in (px - 0.25, px + 0.25):
            box(m, "darksteel", (0.08, 0.4, 1.4), (x, 0.0, 0.7), r=0.008)
            for zz in (0.2, 0.7, 1.2):
                ball(m, "steel", 0.012, (x, -0.205, zz), seg=6)
        box(m, "rustsheet", (0.6, 0.4, 0.1), (px, 0.0, 1.4), r=0.01)
        box(m, "rustsheet", (0.5, 0.36, 0.06), (px, 0.0, 0.55), r=0.008)
        loft(m, "composite", [(0.9, 0.08, 0.08, 2), (1.3, 0.09, 0.09, 2)], loc=(px, 0, 0), seg=16)   # the pre-war servo
        cyl(m, "chrome", 0.035, 0.3, (px, 0.0, 0.75), seg=12)
        box(m, "darksteel", (0.3, 0.25, 0.05), (px, 0.0, 0.62), r=0.01)
        rod(m, "galv", (px + 0.25, 0.0, 1.4), (px + 0.65, -0.3, 1.9), 0.02)
        box(m, "fabric", (0.12, 0.28, 0.12), (px - 0.07, 0.0, 0.64), r=0.03)
        box(m, "fabric", (0.12, 0.28, 0.12), (px + 0.07, 0.0, 0.64), r=0.03)
        amber_pip(m, (px, -0.2, 1.15))
        # a sheet-steel chute from the top shelf into the machine's hopper
        box(m, "galv", (0.9, 0.3, 0.02), (-0.55, 0.15, 2.05), r=0.004, rot=(0, 0.35, 0))
        for yy in (0.0, 0.3):
            box(m, "galv", (0.9, 0.01, 0.08), (-0.55, yy, 2.08), r=0.002, rot=(0, 0.35, 0))
        box(m, "cardboard", (0.18, 0.2, 0.14), (-0.75, 0.15, 2.2), r=0.01, rot=(0, 0.35, 0))
    return m


# --------------------------------------------------------------------------- 4.3 quarters: bunks and the rescued

def seated_figure(m, loc, yaw=0.0, mat="figure"):
    """A plain seated person (a placeholder for the rescued personnel)."""
    x, y, z = loc
    c, s_ = math.cos(yaw), math.sin(yaw)

    def P(lx, ly, lz):
        return (x + lx * c - ly * s_, y + lx * s_ + ly * c, z + lz)

    for sx in (-0.11, 0.11):
        rod(m, mat, P(sx, 0.05, 0.0), P(sx, 0.05, 0.42), 0.055)
        rod(m, mat, P(sx, 0.05, 0.42), P(sx, 0.45, 0.45), 0.07)
    loft(m, mat, [(0.0, 0.17, 0.11, 2.2), (0.25, 0.15, 0.1, 2.2), (0.5, 0.19, 0.11, 2.2), (0.62, 0.08, 0.06)], loc=P(0, 0.48, 0.42), seg=14)
    for sx in (-0.22, 0.22):
        rod(m, mat, P(sx, 0.45, 0.92), P(sx * 0.8, 0.25, 0.62), 0.04)
    ball(m, mat, 0.1, P(0, 0.46, 1.17), seg=14, scale=(0.85, 1, 1.12))


def bunk(m, loc, beds=2, people=0, lit=True, blanket="blanket", seed=0):
    """A bunk of scaffold pipes with pallet beds, along +Y from the wall (head at the wall)."""
    x, y, z = loc
    L, W = 2.0, 0.95
    y0, y1 = y - L, y
    for xx in (x - W / 2, x + W / 2):
        for yy in (y0, y1):
            rod(m, "galv", (xx, yy, 0), (xx, yy, 0.6 + 0.95 * (beds - 1) + 0.3), 0.024)
    for b in range(beds):
        zb = 0.35 + b * 0.95
        for xx in (x - W / 2, x + W / 2):
            rod(m, "galv", (xx, y0, zb), (xx, y1, zb), 0.02)
        for k in range(5):
            box(m, "wood", (W - 0.04, 0.12, 0.022), (x, y0 + 0.1 + k * 0.44, zb + 0.02), r=0.004)
        box(m, "mattress", (W - 0.08, L - 0.1, 0.12), (x, y - L / 2, zb + 0.1), r=0.04)
        box(m, blanket, (W - 0.06, L * 0.6, 0.05), (x, y - L * 0.62, zb + 0.18), r=0.02, rot=(0, 0, 0.04 * (seed - b)))
        box(m, "paper", (0.45, 0.3, 0.1), (x, y - 0.25, zb + 0.2), r=0.04)
    if people:
        seated_figure(m, (x - W / 2 - 0.25, y - 1.2, 0.09), yaw=-math.pi / 2)


def quarters(level):
    m = Model()
    if level == 0:
        # one camp bed and a sleeping bag, dark
        for xx in (-0.35, 0.35):
            rod(m, "darksteel", (xx, -1.0, 0.4), (xx, 0.9, 0.4), 0.015)
            rod(m, "darksteel", (xx, -1.0, 0.0), (xx, -0.7, 0.4), 0.012)
            rod(m, "darksteel", (xx, 0.9, 0.0), (xx, 0.6, 0.4), 0.012)
        box(m, "fabric", (0.7, 1.9, 0.02), (0, -0.05, 0.41), r=0.005)
        loft(m, "olive", [(-0.95, 0.3, 0.08, 2.2), (0.5, 0.32, 0.1, 2.2), (0.85, 0.25, 0.08, 2.2)], loc=(0, 0, 0.5), axis="Y", seg=16)
        bulb(m, 0.8, -0.5, 2.3, lit=False)
        crate(m, (0.9, 0.5, 0), 0.45)
        note(m, (0.0, 1.05, 1.4), "?", size=0.1)
        return m
    n = {1: 1, 2: 3, 3: 4}[level]
    people = {1: 1, 2: 3, 3: 7}[level]
    w = 1.25
    for i in range(n):
        x = -(n - 1) * w / 2 + i * w
        bunk(m, (x, 1.0, 0), beds=2, people=1 if i < people else 0, seed=i)
        clamp_lamp(m, (x + 0.45, 0.98, 1.7), (x + 0.3, 0.75, 1.9), energy=30.0)
    # the extra residents above the bunk count (level 3: seven) sit at a crate table and on the upper bunks
    extra = people - n
    for k in range(max(0, extra)):
        if k < 2:
            seated_figure(m, (-0.4 + k * 0.8, -1.9, 0.0), yaw=math.pi * (k % 2))
            stool(m, (-0.4 + k * 0.8, -1.9 + (0.45 if k % 2 == 0 else -0.45) * 0, 0), h=0.42)
        else:
            x = -(n - 1) * w / 2 + (k - 2) * w
            seated_figure(m, (x, -0.2, 1.3 + 0.12), yaw=math.pi / 2)
    box(m, "galv", (0.6, 0.5, 1.8), (-(n - 1) * w / 2 - 1.0, 0.7, 0.9), r=0.01)     # a locker
    if level >= 2:
        rod(m, "steel", (-(n - 1) * w / 2 - 0.5, -1.1, 2.1), ((n - 1) * w / 2 + 0.5, -1.1, 2.1), 0.004, seg=4)
        for i in range(n):   # curtains drawn back, bunched at each bunk's front posts
            for s in (-1, 1):
                xx = -(n - 1) * w / 2 + i * w + s * 0.42
                box(m, "fabric" if (i + (s > 0)) % 2 else "olive", (0.14, 0.1, 1.7), (xx, -1.1, 1.25), r=0.04)
        box(m, "enamel", (0.5, 0.15, 0.6), ((n - 1) * w / 2 + 0.9, 0.6, 0.3), r=0.02)  # an oil heater
        for k in range(6):
            box(m, "enamel", (0.03, 0.17, 0.55), ((n - 1) * w / 2 + 0.69 + k * 0.08, 0.6, 0.32), r=0.01)
    if level >= 3:
        for k in range(3):   # lockers with photos
            lx = -(n - 1) * w / 2 - 1.0 - 0.62 * (k - 0) if k else -(n - 1) * w / 2 - 1.0
            box(m, "galv", (0.6, 0.5, 1.8), (lx - 0.62 * (k > 0), 0.7, 0.9), r=0.01)
            for p in range(3):
                box(m, "poster", (0.1, 0.004, 0.13), (lx - 0.62 * (k > 0) - 0.15 + p * 0.14, 0.445, 1.45 - (p % 2) * 0.15), r=0.001)
        crate(m, (0.0, -1.9, 0), 0.6)
        crt(m, ((n - 1) * w / 2 + 0.9, 0.55, 0.62), w=0.38, screen="paper_lit", case="wood")
    if level >= 1:
        ai_cam(m, ((n - 1) * w / 2 + 0.6, 1.1, 2.4))
    return m


# --------------------------------------------------------------------------- 4.4 generator room: diesel and reactor

def diesel(m, loc, covered=False, running=True):
    x, y, z = loc
    pallet(m, (x, y, z), 1.4, 0.9)
    if covered:
        sheet(m, (1.4, 0.9, 0.9), (x, y, 0.6), seed=21)
        return
    box(m, "jerry", (1.0, 0.7, 0.6), (x - 0.1, y, 0.45), r=0.03)
    box(m, "rust", (0.5, 0.5, 0.25), (x - 0.15, y, 0.85), r=0.03)
    box(m, "darksteel", (0.12, 0.7, 0.6), (x + 0.48, y, 0.45), r=0.01)        # the radiator end
    for k in range(8):
        box(m, "steel", (0.01, 0.62, 0.012), (x + 0.545, y, 0.2 + k * 0.065), r=0.002)
    cyl(m, "darksteel", 0.16, 0.2, (x - 0.72, y, 0.45), axis="X", seg=20)       # the alternator
    tube(m, "rubber", [(x - 0.2, y + 0.2, 0.98), (x - 0.25, y + 0.5, 1.5), (x - 0.2, y + 0.6, 2.4), (x - 0.2, y + 0.6, 3.2)], 0.06)
    for k in range(3):
        jerrycan(m, (x - 1.0 + k * 0.22, y - 0.65, 0), yaw=0.1 * k, mat="jerry" if k != 1 else "rust")
    box(m, "graphite", (0.25, 0.04, 0.2), (x - 0.3, y - 0.37, 0.6), r=0.01)
    cyl(m, "glass", 0.04, 0.01, (x - 0.35, y - 0.4, 0.62), axis="Y", seg=12)
    if running:
        amber_pip(m, (x - 0.2, y - 0.4, 0.66))


def generator_room(parts):
    m = Model()
    diesel(m, (-1.7, 0.3, 0), covered=parts >= 3, running=parts < 3)
    # the scaffold frame with three cradles
    scaffold(m, 0.2, 1.8, -0.5, 0.9, 2.2, beams=(0.35, 2.1), uprights=[0.2, 1.0, 1.8])
    for k in range(3):
        cx = 0.4 + k * 0.6
        box(m, "galv", (0.42, 0.42, 0.04), (cx, 0.2, 0.37), r=0.008)
        if k < parts:
            mc.part_canister(m, (cx, 0.2, 0.39))
        else:
            box(m, "rubber", (0.34, 0.34, 0.03), (cx, 0.2, 0.4), r=0.01)
    # the switchboard on a stand
    box(m, "rustsheet", (0.9, 0.2, 1.2), (2.7, 0.7, 1.2), r=0.01)
    for k in range(3):
        rod(m, "darksteel", (2.4 + k * 0.3, 0.6, 1.3), (2.4 + k * 0.3, 0.45, 1.55 if k < parts else 1.25), 0.015)
        ball(m, "rubber", 0.025, (2.4 + k * 0.3, 0.45, 1.55 if k < parts else 1.25), seg=8)
    for k in range(3):
        cyl(m, "composite", 0.06, 0.03, (2.45 + k * 0.25, 0.59, 0.95), axis="Y", seg=16)
        cyl(m, "amber_screen" if k < parts else "glass", 0.05, 0.005, (2.45 + k * 0.25, 0.575, 0.95), axis="Y", seg=16)
    for x in (2.3, 3.1):
        rod(m, "galv", (x, 0.75, 0), (x, 0.75, 0.6), 0.02)
    if parts >= 1:
        for k in range(parts):
            cable(m, [(0.4 + k * 0.6, 0.5, 0.95), (1.2 + k * 0.4, 0.8, 0.3), (2.0, 0.8, 0.05), (2.5 + k * 0.3, 0.7, 0.6)], 0.022)
        m.light((1.0, -0.6, 1.0), "core", 15.0 * parts, 0.3)
    if parts >= 2:
        # the cooling loop: a car radiator and a fan
        box(m, "darksteel", (0.08, 1.0, 0.75), (1.95, 0.2, 1.55), r=0.01)
        for k in range(14):
            box(m, "steel", (0.085, 0.96, 0.012), (1.95, 0.2, 1.22 + k * 0.05), r=0.002)
        cyl(m, "graphite", 0.3, 0.06, (2.05, 0.2, 1.55), axis="X", seg=24)
        for k in range(4):
            a = TAU * k / 4
            box(m, "galv", (0.02, 0.06, 0.18), (2.09, 0.2 + 0.09 * math.cos(a), 1.6 + 0.09 * math.sin(a)), r=0.005, rot=(a, 0, 0))
        tube(m, "copper", [(1.9, 0.0, 1.45), (1.6, -0.3, 1.2), (1.0, -0.4, 0.9)], 0.02)
        tube(m, "copper", [(1.9, 0.4, 1.8), (1.4, 0.6, 2.0), (1.0, 0.5, 1.4)], 0.02)
    if parts >= 3:
        cyl(m, "graphite", 0.2, 0.2, (1.0, 0.2, 2.25), seg=20)
        for x in (-2.4, 0.0, 2.4):
            box(m, "galv", (1.2, 0.12, 0.06), (x, -0.2, 3.0), r=0.01)
            box(m, "tube_lamp", (1.1, 0.06, 0.02), (x, -0.2, 2.96), r=0.004)
            m.light((x, -0.2, 2.9), "tube_lamp", 150.0, 0.3, kind="SPOT", direction=(0, 0, -1), spot=2.4)
    else:
        bulb(m, -0.5, -0.4, 2.3, energy=30.0)
    return m


# --------------------------------------------------------------------------- 2 / 4.5 the AI's core and terminal

def scrap_pc(m, loc, kind):
    x, y, z = loc
    if kind == 0:
        box(m, "label", (0.2, 0.45, 0.42), (x, y, z + 0.21), r=0.01)                 # a beige tower
        box(m, "graphite", (0.15, 0.01, 0.04), (x, y - 0.226, z + 0.33), r=0.003)
    elif kind == 1:
        box(m, "graphite", (0.44, 0.4, 0.14), (x, y, z + 0.07), r=0.01)              # a rack unit
        for k in range(6):
            ball(m, "amber_lamp", 0.006, (x - 0.15 + k * 0.03, y - 0.2, z + 0.07), seg=6)
    else:
        box(m, "composite", (0.36, 0.36, 0.3), (x, y, z + 0.15), r=0.04)            # a pre-war module
        box(m, "graphite", (0.2, 0.01, 0.08), (x, y - 0.18, z + 0.18), r=0.004)
    amber_pip(m, (x + 0.06, y - 0.23, z + 0.08))


def ai_core(stage):
    """The server room: the AI's core (a facility robot's sealed brain box with its sensor head) and what grows round it."""
    m = Model()
    bench(m, -0.8, 0.8, 0.1, top="rustsheet")
    # the core
    cz = 0.9
    box(m, "composite", (0.55, 0.42, 0.36), (0, 0.15, cz + 0.18), r=0.06)
    box(m, "graphite", (0.56, 0.43, 0.08), (0, 0.15, cz + 0.2), r=0.02)
    for k in range(5):
        box(m, "graphite", (0.01, 0.3, 0.2), (-0.2 + k * 0.1, 0.36, cz + 0.2), r=0.002)
    for j in range(6):
        ball(m, "amber_lamp", 0.012, (-0.2 + j * 0.06, -0.066, cz + 0.3), seg=6)
    box(m, "amber_screen", (0.3, 0.01, 0.05), (0.0, -0.066, cz + 0.12), r=0.005)
    m.light((0, -0.4, cz + 0.25), "amber_lamp", 3.0, 0.1)
    for j in range(5):   # tape and a hand-written label on the pre-war shell
        box(m, "tape", (0.12, 0.004, 0.03), (-0.18 + j * 0.09, -0.066, cz + 0.05), r=0.001, rot=(0, 0.1 * (j - 2), 0))
    # the sensor head (on the bench at first, on an arm at stage 3)
    if stage < 3:
        hx, hy, hz = -0.45, -0.05, cz
        mc.camera_head(m, (hx, hy, hz + 0.1), band="graphite", lit=True)
    else:
        rod(m, "graphite", (0.0, 0.3, cz + 0.36), (0.0, 0.3, cz + 0.9), 0.04)
        ball(m, "graphite", 0.06, (0.0, 0.3, cz + 0.9), seg=12)
        rod(m, "graphite", (0.0, 0.3, cz + 0.9), (0.0, -0.15, cz + 1.05), 0.035)
        mc.camera_head(m, (0.0, -0.3, cz + 1.05), band="graphite", lit=True)
    for k in range(4):   # ribbon cables out of the core
        cable(m, [(-0.15 + k * 0.1, 0.36, cz + 0.12), (-0.2 + k * 0.15, 0.6, cz + 0.05), (-0.6 + k * 0.4, 0.7, 0.6)], 0.012,
              mat="graphite")
    crt(m, (0.55, 0.0, 0.9), w=0.36)
    speaker(m, (-0.65, 0.3, 0.9), 0.2)
    keyboard(m, (0.3, -0.18, 0.9))
    if stage >= 1:
        shelves_rack = [(-1.4, 0.3)]
        if stage >= 2:
            shelves_rack.append((1.4, 0.3))
        for (rx, ry) in shelves_rack:
            for xx in (rx - 0.3, rx + 0.3):
                for yy in (ry - 0.25, ry + 0.25):
                    rod(m, "galv", (xx, yy, 0), (xx, yy, 1.9), 0.015)
            for j, z in enumerate((0.1, 0.65, 1.2, 1.85)):
                box(m, "galv", (0.64, 0.54, 0.02), (rx, ry, z), r=0.003)
                if z < 1.8:
                    scrap_pc(m, (rx, ry, z + 0.01), (j + int(rx > 0)) % 3)
            cable(m, [(rx, ry + 0.3, 1.5), (rx * 0.5, 0.6, 1.3), (0.0, 0.45, 1.1)], 0.02)
        ai_cam(m, (-0.9, 0.6, 2.4))
    if stage >= 2:
        # a tape drive and a wall of small monitors
        box(m, "composite", (0.6, 0.5, 1.7), (2.3, 0.3, 0.85), r=0.02)
        for rz in (1.35, 0.95):
            for rx in (-0.13, 0.13):
                cyl(m, "graphite", 0.11, 0.02, (2.3 + rx, 0.04, rz), axis="Y", seg=24)
        box(m, "window", (0.5, 0.01, 0.6), (2.3, 0.04, 1.15), r=0.004)
        for r_ in range(2):
            for c in range(3):
                crt(m, (-0.5 + c * 0.45, 0.45, 1.45 + r_ * 0.4), w=0.3, energy=0.8)
        box(m, "plywood", (1.5, 0.5, 0.03), (0.0, 0.45, 1.44), r=0.004)
        box(m, "plywood", (1.5, 0.5, 0.03), (0.0, 0.45, 1.84), r=0.004)
    if stage >= 3:
        # the core under glass with cooling
        for x in (-0.35, 0.35):
            for y in (-0.12, 0.42):
                rod(m, "graphite", (x, y, 0.92), (x, y, 1.55), 0.012)
        for sx, sy, w_, d_ in ((0, -0.12, 0.7, 0.01), (0, 0.42, 0.7, 0.01), (-0.35, 0.15, 0.01, 0.54), (0.35, 0.15, 0.01, 0.54)):
            box(m, "window", (w_, d_, 0.62), (sx, sy, 1.23), r=0.0)
        box(m, "graphite", (0.72, 0.56, 0.03), (0.0, 0.15, 1.55), r=0.006)
        tube(m, "copper", [(0.3, 0.4, 1.5), (0.6, 0.6, 1.9), (1.0, 0.6, 2.1), (1.4, 0.5, 2.0)], 0.018)
        cyl(m, "graphite", 0.12, 0.04, (0.0, 0.15, 1.6), seg=20)
    bulb(m, 0.0, -0.6, 2.2, energy=20.0 + 10 * stage)
    return m


def ops_terminal(stage):
    """The operations room: the AI's terminal with its printer, microphone and loudspeaker, the board beside it."""
    m = Model()
    # the console: a pre-war desk in a frame of plywood and rusty steel
    box(m, "plywood", (1.6, 0.7, 0.04), (0, 0.0, 0.88), r=0.006)
    for x in (-0.75, 0.75):
        box(m, "rustsheet", (0.06, 0.66, 0.86), (x, 0.0, 0.43), r=0.006)
    box(m, "composite", (1.1, 0.5, 0.12), (0.0, 0.05, 0.96), r=0.03, rot=(0.12, 0, 0))
    for r_ in range(2):
        for c in range(8):
            box(m, "graphite", (0.04, 0.03, 0.02), (-0.4 + c * 0.11, -0.05 + r_ * 0.08, 1.02 + r_ * 0.01), r=0.005)
    crt(m, (0.0, 0.25, 1.0), w=0.5, energy=3.0)
    box(m, "label", (0.42, 0.3, 0.14), (0.55, 0.1, 0.96), r=0.02)        # the dot-matrix printer
    box(m, "graphite", (0.36, 0.05, 0.02), (0.55, -0.02, 1.04), r=0.004)
    tube(m, "paper", [(0.55, 0.15, 1.04), (0.55, -0.1, 1.06), (0.55, -0.35, 0.95), (0.55, -0.4, 0.7)], 0.002)
    box(m, "paper", (0.3, 0.004, 0.3), (0.55, -0.39, 0.8), r=0.001)
    rod(m, "graphite", (-0.5, 0.05, 0.92), (-0.45, -0.1, 1.2), 0.006)      # the microphone
    cyl(m, "graphite", 0.03, 0.08, (-0.45, -0.12, 1.22), axis="Y", seg=12)
    speaker(m, (-0.65, 0.35, 0.9), 0.24)
    m.texts.append(("!", (0.0, 0.25, 2.1), (math.radians(90), 0, 0), 0.45, "amber_lamp"))
    ai_cam(m, (0.8, 0.5, 2.3))
    # the board: a pinboard of paper lines at first, a wall of monitors round it later
    bx = 1.9
    box(m, "plywood", (1.4, 0.04, 1.1), (bx, 0.45, 1.5), r=0.005)
    for k in range(4):
        box(m, "paper", (1.2, 0.006, 0.18), (bx, 0.425, 1.88 - k * 0.25), r=0.001)
        ball(m, "loot_yellow" if k == 0 else "rust", 0.015, (bx - 0.58, 0.42, 1.9 - k * 0.25), seg=6)
    if stage >= 1:
        cable(m, [(0.3, 0.5, 1.2), (0.6, 0.55, 1.8), (0.8, 0.5, 2.25)], 0.015)
        crt(m, (-0.45, 0.3, 1.0), w=0.34)                                      # a second screen for the AI's voice log
        lathe(m, "galv", [(0.03, 0.0), (0.06, 0.12), (0.17, 0.32), (0.18, 0.33)], loc=(-0.65, 0.45, 2.2), axis="-Y", seg=20)
        rod(m, "galv", (-0.65, 0.5, 2.2), (-0.65, 0.5, 2.6), 0.015)
        for k in range(4):   # the board's slips get stamped by the AI's printer
            box(m, "paper", (0.2, 0.006, 0.26), (bx - 0.45 + k * 0.3, 0.42, 1.25), r=0.001, rot=(0, 0.05 * (k - 1.5), 0))
    if stage >= 2:
        for r_ in range(2):
            for c in range(2):
                crt(m, (bx + 0.95 + c * 0.38, 0.4, 0.95 + r_ * 0.45), w=0.32, energy=0.8)
        box(m, "galv", (0.85, 0.45, 0.02), (bx + 1.14, 0.4, 0.94), r=0.003)
        for x in (bx + 0.75, bx + 1.55):
            rod(m, "galv", (x, 0.4, 0), (x, 0.4, 1.9), 0.015)
    if stage >= 3:
        for c in range(3):
            crt(m, (bx - 0.45 + c * 0.45, 0.4, 2.12), w=0.3, energy=0.8)
        box(m, "plywood", (1.5, 0.45, 0.03), (bx, 0.42, 2.1), r=0.004)
        # a map table in front
        box(m, "plywood", (1.2, 0.8, 0.04), (bx, -1.3, 0.85), r=0.006)
        box(m, "paper", (1.1, 0.7, 0.01), (bx, -1.3, 0.875), r=0.002)
        for j in range(5):
            box(m, "ink", (0.9 - 0.12 * j, 0.006, 0.004), (bx - 0.05, -1.55 + j * 0.12, 0.882), r=0.001)
        for x in (bx - 0.55, bx + 0.55):
            for y in (-1.65, -0.95):
                rod(m, "darksteel", (x, y, 0), (x, y, 0.84), 0.02)
    bulb(m, 0.9, -0.5, 2.3, energy=20.0 + 10 * stage)
    return m


# --------------------------------------------------------------------------- 4.6 the common room

SEATS = ["car", "office", "crate", "stool", "sofa", "tyres", "folding", "bucket"]


def seat(m, kind, loc, yaw):
    x, y, z = loc
    if kind == "car":
        car_seat(m, loc, yaw)
    elif kind == "office":
        cyl(m, "fabric", 0.24, 0.08, (x, y, 0.48), seg=20)
        cyl(m, "chrome", 0.03, 0.35, (x, y, 0.27), seg=10)
        for k in range(5):
            a = TAU * k / 5
            rod(m, "graphite", (x, y, 0.08), (x + 0.28 * math.cos(a), y + 0.28 * math.sin(a), 0.05), 0.015)
        bx, by = x + 0.25 * math.sin(yaw) * -1, y + 0.25 * math.cos(yaw)
        box(m, "fabric", (0.42, 0.08, 0.45), (bx, by, 0.8), r=0.04, rot=(0, 0, yaw))
    elif kind == "crate":
        crate(m, loc, 0.48, yaw)
    elif kind == "stool":
        stool(m, loc)
    elif kind == "sofa":
        box(m, "blanket", (0.8, 0.8, 0.42), (x, y, 0.21), r=0.08, rot=(0, 0, yaw))
        box(m, "blanket", (0.8, 0.22, 0.4), (x - 0.3 * math.sin(yaw) * -1, y + 0.3 * math.cos(yaw), 0.6), r=0.08, rot=(0, 0, yaw))
    elif kind == "tyres":
        for k in range(2):
            ring(m, "rubber", 0.24, 0.1, (x, y, 0.1 + k * 0.2), minor=10)
        cyl(m, "plywood", 0.3, 0.02, (x, y, 0.42), seg=20)
    elif kind == "folding":
        box(m, "galv", (0.42, 0.4, 0.03), (x, y, 0.45), r=0.01, rot=(0, 0, yaw))
        box(m, "galv", (0.42, 0.03, 0.35), (x - 0.2 * math.sin(yaw) * -1, y + 0.2 * math.cos(yaw), 0.75), r=0.01, rot=(0, 0, yaw))
        for k in (-1, 1):
            rod(m, "galv", (x + k * 0.2, y - 0.2, 0), (x + k * 0.2, y + 0.2, 0.45), 0.012)
            rod(m, "galv", (x + k * 0.2, y + 0.2, 0), (x + k * 0.2, y - 0.2, 0.45), 0.012)
    else:
        cyl(m, "galv", 0.18, 0.4, (x, y, 0.2), seg=16, radius2=0.15)
        cyl(m, "fabric", 0.17, 0.04, (x, y, 0.42), seg=16)
    # the nickname on tape, on the seat's front edge
    box(m, "tape", (0.18, 0.012, 0.04), (x + 0.26 * math.sin(yaw), y - 0.26 * math.cos(yaw), 0.4), r=0.002, rot=(0, 0, yaw))


def common_room(stage, kitchen=True):
    m = Model()
    # the oil-drum stove and its chimney
    drum(m, (0, 0, 0))
    box(m, "darksteel", (0.24, 0.04, 0.2), (0, -0.29, 0.3), r=0.01)
    box(m, "heater", (0.18, 0.01, 0.12), (0, -0.31, 0.3), r=0.005)
    tube(m, "galv", [(0, 0, 0.88), (0, 0, 1.6), (0.0, 0.2, 2.4), (0.0, 0.25, 3.3)], 0.07, smooth=False)
    m.light((0, -0.4, 0.4), "heater", 60.0, 0.2)
    m.light((0, 0, 1.0), "heater", 25.0, 0.3)
    box(m, "darksteel", (0.5, 0.5, 0.02), (0, 0, 0.885), r=0.005)
    cyl(m, "tins", 0.08, 0.14, (0.1, 0.05, 0.96), seg=14)          # a kettle on it
    for k, kind in enumerate(SEATS):
        a = TAU * k / 8 + 0.2
        x, y = 2.1 * math.cos(a), 2.1 * math.sin(a)
        seat(m, kind, (x, y, 0), a + math.pi / 2)
    cyl(m, "fabric", 1.6, 0.012, (0, 0, 0.006), seg=40)                    # a rug under the ring
    # the long table: an old door on two trestles, mugs and plates
    tx, ty = -2.6, 2.4
    box(m, "wood", (2.0, 0.8, 0.05), (tx, ty, 0.76), r=0.01)
    cyl(m, "chrome", 0.025, 0.02, (tx + 0.7, ty - 0.3, 0.79), axis="X", seg=10)
    for sx in (-0.75, 0.75):
        for sy in (-0.3, 0.3):
            rod(m, "wood", (tx + sx - 0.12, ty + sy, 0), (tx + sx, ty + sy, 0.74), 0.025)
            rod(m, "wood", (tx + sx + 0.12, ty + sy, 0), (tx + sx, ty + sy, 0.74), 0.025)
    for j in range(5):
        cyl(m, ["enamel", "loot_green", "rust", "label", "enamel"][j], 0.045, 0.1, (tx - 0.8 + j * 0.4, ty + 0.15 * (j % 2), 0.84), seg=12)
    box(m, "paper", (0.3, 0.22, 0.01), (tx + 0.3, ty - 0.1, 0.79), r=0.002)
    if kitchen:
        kx, ky = 0.0, 3.4
        box(m, "enamel", (0.7, 0.65, 1.7), (kx + 1.75, ky, 0.85), r=0.05)   # a pre-war fridge, taped
        box(m, "tape", (0.05, 0.01, 0.9), (kx + 1.75, ky - 0.33, 1.0), r=0.002)
        box(m, "chrome", (0.03, 0.04, 0.4), (kx + 1.45, ky - 0.34, 1.2), r=0.01)
        box(m, "plywood", (2.6, 0.6, 0.04), (kx, ky, 0.9), r=0.006)
        box(m, "rustsheet", (2.6, 0.55, 0.86), (kx, ky + 0.02, 0.43), r=0.006)
        box(m, "galv", (0.5, 0.4, 0.16), (kx - 0.6, ky, 0.84), r=0.01)      # a sink
        box(m, "graphite", (0.36, 0.28, 0.08), (kx + 0.5, ky, 0.96), r=0.01)  # a camping stove
        ring(m, "darksteel", 0.06, 0.01, (kx + 0.5, ky, 1.0), minor=6)
        for k in range(4):
            cyl(m, ["enamel", "loot_green", "rust", "label"][k], 0.04, 0.09, (kx - 1.1 + k * 0.12, ky - 0.1, 0.965), seg=12)
        box(m, "plywood", (2.4, 0.3, 0.03), (kx, ky + 0.15, 1.7), r=0.004)
        for k in range(7):
            box(m, ["tins", "cardboard", "jerry", "label"][k % 4], (0.15, 0.2, 0.22), (kx - 1.0 + k * 0.33, ky + 0.15, 1.83), r=0.01)
        box(m, "poster", (0.5, 0.01, 0.7), (kx - 2.0, ky + 0.3, 1.6), r=0.002)
        if stage >= 1:
            pts = [(-2.5, -2.0, 2.6), (-1.2, -2.4, 2.3), (0.0, -2.6, 2.6), (1.3, -2.4, 2.3), (2.5, -2.0, 2.6)]
            tube(m, "rubber", pts, 0.004)
            for (px, py, pz) in (pts[0], pts[-1]):
                rod(m, "rubber", (px, py, pz), (px, py, 3.2), 0.004, seg=4)
            for k in range(9):
                t_ = k / 8
                x = -2.5 + 5.0 * t_
                yy = -2.0 - 0.6 * math.sin(math.pi * t_)
                zz = 2.6 - 0.3 * math.sin(2 * math.pi * t_) ** 2
                ball(m, "bulb", 0.03, (x, yy, zz - 0.06), seg=8)
                m.light((x, yy, zz - 0.1), "bulb", 4.0, 0.03)
    bulb(m, 0.0, 1.6, 2.4, energy=30.0)
    ai_cam(m, (1.8, 3.6, 2.4))
    return m


# --------------------------------------------------------------------------- 4.7 the courier and the stall kiosks

def courier(parts):
    m = Model()
    # a pre-war robot base: composite shell over four wheels
    loft(m, "composite", [(0.1, 0.32, 0.5, 4), (0.32, 0.34, 0.52, 4), (0.4, 0.3, 0.48, 4)], seg=24)
    box(m, "graphite", (0.7, 1.06, 0.06), (0, 0, 0.13), r=0.02)
    for sx in (-0.36, 0.36):
        for sy in (-0.36, 0.36):
            cyl(m, "rubber", 0.13, 0.11, (sx, sy, 0.13), axis="X", seg=20, r=0.02)
            cyl(m, "graphite", 0.07, 0.115, (sx, sy, 0.13), axis="X", seg=14)
    # the crate on it, strapped
    box(m, "wood", (0.6, 0.7, 0.36), (0, 0.0, 0.58), r=0.01)
    for y in (-0.2, 0.2):
        box(m, "olive", (0.64, 0.05, 0.4), (0, y, 0.58), r=0.005)
    box(m, "label", (0.2, 0.004, 0.12), (0, -0.352, 0.6), r=0.002)
    # the camera on a stick and the antenna
    rod(m, "galv", (0.25, 0.3, 0.4), (0.25, 0.3, 1.25), 0.012)
    ai_cam(m, (0.25, 0.25, 1.28))
    rod(m, "chrome", (-0.25, 0.32, 0.4), (-0.25, 0.32, 1.6), 0.004)
    ball(m, "graphite", 0.012, (-0.25, 0.32, 1.6), seg=6)
    speaker(m, (-0.2, -0.43, 0.25), 0.12)
    if parts >= 1:
        box(m, "blanket", (0.5, 0.6, 0.06), (0, 0.0, 0.77), r=0.03)          # the padded cradle
        ai_cam(m, (-0.3, -0.36, 0.86))
    if parts >= 2:
        q = Model()
        box(q, "rustsheet", (0.62, 0.72, 0.03), (0, 0.0, 0.78), r=0.005)
        box(m, "rustsheet", (0.64, 0.74, 0.03), (0, 0.0, 0.82), r=0.005)     # the lid, closed over the cradle
        for y in (-0.3, 0.3):
            box(m, "darksteel", (0.66, 0.04, 0.05), (0, y, 0.84), r=0.004)
        box(m, "amber_lamp", (0.08, 0.01, 0.03), (0.2, -0.375, 0.84), r=0.005)
        rod(m, "galv", (0.15, -0.36, 0.4), (0.15, -0.48, 0.5), 0.012)
        lathe(m, "chrome", [(0.0, -0.03), (0.03, -0.025), (0.045, 0.0)], loc=(0.15, -0.5, 0.5), axis="-Y", seg=14)
        m.light((0.15, -0.6, 0.5), "bulb", 30.0, 0.03, kind="SPOT", direction=(0, -1, -0.2), spot=1.0)
    return m


def kiosk(kind, level):
    """A stall under a house: a scrap kiosk round a pre-war machine, the AI on a small screen."""
    m = Model()
    for x in (-1.1, 1.1):
        for y in (-1.0, 0.8):
            rod(m, "galv", (x, y, 0), (x, y, 2.3), 0.025)
    box(m, "galv", (2.5, 2.1, 0.03), (0, -0.1, 2.33), r=0.004, rot=(0.06, 0, 0))
    for k in range(9):
        box(m, "galv", (0.03, 2.1, 0.03), (-1.2 + k * 0.3, -0.1, 2.35), r=0.004, rot=(0.06, 0, 0))
    box(m, "plywood", (2.2, 0.4, 0.04), (0, -1.0, 1.0), r=0.006)
    box(m, "rustsheet", (2.2, 0.03, 0.95), (0, -1.0, 0.5), r=0.004)
    box(m, "tape", (0.4, 0.005, 0.05), (0.5, -1.02, 0.7), r=0.001, rot=(0, 0.2, 0))
    box(m, "graphite", (0.3, 0.2, 0.22), (0.85, -1.0, 1.13), r=0.02)
    box(m, "amber_screen", (0.22, 0.01, 0.14), (0.85, -1.105, 1.14), r=0.01)
    m.light((0.85, -1.4, 1.2), "amber_screen", 1.5, 0.05)
    bulb(m, 0.0, -0.4, 2.0, top=2.32, energy=25.0)
    if kind == "plotter":
        inner = mc.plotter(level)
    elif kind == "trader":
        inner = mc.assayer(level)
    else:
        inner = mc.sealed_unit()
    swap = {"teal": "rustsheet", "green": "amber_screen", "green_dim": "amber_screen", "crt": "amber_screen", "loot_purple": "tins",
            "loot_blue": "tins", "screen": "amber_screen", "paper_lit": "amber_screen"}
    for mname, bms in inner.parts.items():
        for bm in bms:
            m.add(swap.get(mname, mname), bm)
    inner.lights = [tuple([l[0], swap.get(l[1], l[1])] + list(l[2:])) for l in inner.lights]
    if level >= 3:   # the top level adds a second AI screen and a work light
        crt(m, (-0.75, -0.95, 1.02), w=0.3)
        clamp_lamp(m, (-1.05, -0.9, 1.02), (-0.8, -0.6, 1.7), energy=30.0)
    m.lights += inner.lights
    m.texts += inner.texts
    return m
