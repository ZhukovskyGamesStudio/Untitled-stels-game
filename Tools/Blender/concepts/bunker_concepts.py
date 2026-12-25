"""Concept renders of the shelter (Docs/BunkerCamp.md): every machine at every level, and the hall at its four stages.

Run:  blender.exe -b --factory-startup --python Tools/Blender/concepts/bunker_concepts.py -- <out dir> [sheet,sheet,...]
Sheets: clerk quartermaster warden reactor dispatcher service courier plotter assayer sealed hall0 hall1 hall2 hall3
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_kit as k  # noqa: E402
import bunker_machines as mc  # noqa: E402
from bunker_kit import Model, box, cyl, rod, tube, lamp, ring, sheet  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.getcwd(), "Logs", "concepts", "bunker")
ONLY = set(argv[1].split(",")) if len(argv) > 1 else None


# --------------------------------------------------------------------------- machine sheets

def backdrop(width, depth=4.5, wall_y=3.4):
    m = Model()
    box(m, "concrete", (width + 12, depth + 10, 0.1), (width / 2, 0, -0.05), r=0.0)
    box(m, "concrete", (width + 12, 0.3, 5.0), (width / 2, wall_y, 2.5), r=0.0)
    box(m, "olive", (width + 12, 0.02, 1.0), (width / 2, wall_y - 0.16, 0.5), r=0.0)   # the painted dado
    box(m, "floorpaint", (width + 12, 0.08, 0.003), (width / 2, -1.6, 0.002), r=0.0)
    # pilasters and a cable tray on the wall
    for x in range(-4, int(width) + 6, 4):
        box(m, "concrete", (0.6, 0.3, 5.0), (x, wall_y - 0.25, 2.5), r=0.02)
    box(m, "darksteel", (width + 12, 0.3, 0.06), (width / 2, wall_y - 0.3, 3.6), r=0.005)
    for j in range(3):
        tube(m, "rubber", [(-6, wall_y - 0.3 + j * 0.06 - 0.06, 3.66), (width + 6, wall_y - 0.3 + j * 0.06 - 0.06, 3.66)], 0.018,
             smooth=False)
    m.build(name="backdrop")


def lineup(name, items, spacing, height=2.4, title="", cam_el=12.0, cam_yaw=-18.0, lens=50.0, wall_y=3.4, res=(1920, 900),
           exposure=0.0, key=600.0, extra=None, scale_figure=True, label_size=0.32):
    """items: [(label, Model)], laid along +X spacing apart, labelled on the floor in front."""
    k.clear()
    k.world()
    n = len(items)
    width = spacing * (n - 1)
    x0 = 1.4 if scale_figure else 0.0
    if scale_figure:
        f = Model()
        k.figure(f, 0.0, 0.2)
        f.build(name="fig")
    for i, item in enumerate(items):
        label, model = item[0], item[1]
        x = x0 + i * spacing
        model.build((x, 0, 0), name=f"{name}{i}", scale=item[2] if len(item) > 2 else 1.0)
        k.text(label, (x, -1.45, 0.02), size=label_size)
    total = x0 + width
    backdrop(total, wall_y=wall_y)
    if title:
        k.text(title, (x0 - 0.8, wall_y - 0.42, height + 0.35), size=0.26, align="LEFT")
    # light: a soft overhead key, a cool fill from the front, a rim from behind
    cx = total / 2
    k.add_light("AREA", (cx - 2, -4.5, 5.5), key, (1.0, 0.95, 0.88), size=6.0, target=(cx, 0.5, 0.6))
    k.add_light("AREA", (cx + 3, -6, 1.6), key * 0.25, (0.8, 0.88, 1.0), size=5.0, target=(cx, 0, 1.0))
    k.add_light("AREA", (cx, 2.6, 4.6), key * 0.35, (1.0, 0.9, 0.8), size=total + 4, target=(cx, -1, 0))
    if extra:
        extra(total)
    # frame the row: a camera on the front-left, far enough to fit width and height
    span = max(total + 2.6, height * res[0] / res[1] * 1.25)
    fov = 2 * math.atan(18.0 / lens)  # horizontal, 36 mm sensor
    dist = span / 2 / math.tan(fov / 2) * 0.98
    el, yw = math.radians(cam_el), math.radians(cam_yaw)
    tgt = (cx, -0.3, height * 0.45)
    loc = (tgt[0] + dist * math.cos(el) * math.sin(yw), tgt[1] - dist * math.cos(el) * math.cos(yw), tgt[2] + dist * math.sin(el))
    k.camera(loc, tgt, lens)
    k.render(os.path.join(OUT, f"{name}.png"), *res, exposure=exposure)


def sheet_clerk():
    lineup("clerk", [(f"{l}", mc.clerk(l)) for l in range(5)], 3.4, height=3.3,
           title="PERSONNEL OFFICE - CARD CLERK  (levels 0-4)")


def sheet_quartermaster():
    lineup("quartermaster", [(f"{l}", mc.quartermaster(l), 1.6) for l in range(5)], 4.3, height=4.2,
           title="COMMISSARY - QUARTERMASTER  (levels 0-4)")


def sheet_warden():
    lineup("warden", [(f"{l}", mc.warden(l)) for l in range(4)], 5.2, height=4.0, wall_y=3.4,
           title="DORMITORY - WARDEN  (levels 0-3, lit capsules = rescued people)")


def sheet_reactor():
    lineup("reactor", [(f"{l}", mc.reactor(l)) for l in range(4)], 6.4, height=3.8, cam_el=22.0, wall_y=4.0,
           title="REACTOR PIT - CORE AND TENDER  (parts 0-3)", res=(1920, 820), scale_figure=True)


def sheet_dispatcher():
    lineup("dispatcher", [(f"{l}", mc.dispatcher(l)) for l in range(4)], 1.9, height=3.2,
           title="DISPATCHER  (camp stage 0-3)")


def sheet_service():
    lineup("service", [("crawler - stage 0", mc.crawler()), ("pipe walker - 1", mc.pipe_walker()),
                       ("welding tripod - 2", mc.welder()), ("crawler + trailer - 3", mc.crawler(trailer=True))],
           2.6, height=2.2, label_size=0.2, title="SERVICE MACHINES  (come with the camp stage)")


def sheet_courier():
    lineup("courier", [(f"{l} parts in", mc.courier(l), 1.3) for l in range(3)], 2.4, height=1.9, label_size=0.22,
           title="COURIER UNDER THE HOUSES  (by parts handed in)")


def sheet_plotter():
    lineup("plotter", [(f"barracks {l}", mc.plotter(l)) for l in (1, 2, 3)], 2.6, height=2.3, label_size=0.22,
           title="STALL - PLOTTER (blueprints)")


def sheet_assayer():
    lineup("assayer", [("barracks 2", mc.assayer(2)), ("barracks 3", mc.assayer(3))], 3.0, height=2.2, label_size=0.22,
           title="STALL - ASSAYER (trades down a colour)")


def sheet_sealed():
    lineup("sealed", [("barracks 3", mc.sealed_unit())], 1.0, height=1.9, label_size=0.22, title="STALL - SEALED UNIT")


# --------------------------------------------------------------------------- the hall

CELL = 8.0
WALL_H = 6.0
STAGE_LEVELS = {  # a sample of building levels per camp stage (sum 0 / 2 / 5 / 9)
    0: dict(hr=0, store=0, barracks=0, reactor=0),
    1: dict(hr=1, store=1, barracks=0, reactor=0),
    2: dict(hr=2, store=2, barracks=0, reactor=1),
    3: dict(hr=3, store=3, barracks=1, reactor=2),
}


def yaw_of(unity_yaw):
    """A machine faces local -Y; the plan's yaw is Unity's (front +Z rotated toward +X)."""
    return math.pi - math.radians(unity_yaw)


def hall_shell(stage, ceiling=False):
    m = Model()
    # floors: the room and the bay
    box(m, "concrete", (3 * CELL, 3 * CELL, 0.2), (12, 0, -0.1), r=0.0)
    box(m, "concrete", (2 * CELL + 1, CELL, 0.2), (32.5, 0, -0.1), r=0.0)
    # walls: far side (y=+12) and the bay's walls full height; the near side and the back cut low (a cutaway)
    box(m, "concrete", (3 * CELL + 1.2, 0.6, WALL_H), (12, 12.3, WALL_H / 2), r=0.0)
    box(m, "concrete", (3 * CELL + 1.2, 0.6, 0.9), (12, -12.3, 0.45), r=0.0)
    box(m, "concrete", (0.6, 3 * CELL, 0.9), (-0.3, 0, 0.45), r=0.0)
    for y0, y1 in ((4, 12.6), (-12.6, -4)):
        box(m, "concrete", (0.6, y1 - y0, WALL_H), (24.3, (y0 + y1) / 2, WALL_H / 2), r=0.0)
    box(m, "concrete", (0.6, 8, WALL_H - 4.2), (24.3, 0, 4.2 + (WALL_H - 4.2) / 2), r=0.0)  # over the bay mouth
    for y in (4.3, -4.3):
        box(m, "concrete", (2 * CELL, 0.6, WALL_H), (32.3, y, WALL_H / 2), r=0.0)
    box(m, "concrete", (0.6, 8.6, WALL_H), (40.3, 0, WALL_H / 2), r=0.0)
    # the dado and pilasters on the tall walls
    box(m, "olive", (3 * CELL, 0.02, 1.2), (12, 11.99, 0.6), r=0.0)
    for x in (0, 8, 16):
        box(m, "concrete", (0.7, 0.35, WALL_H), (x + (0.35 if x == 0 else 0), 11.85, WALL_H / 2), r=0.02)
    for y in (8, -8):
        box(m, "concrete", (0.35, 0.7, WALL_H), (23.85, y, WALL_H / 2), r=0.02)
    # columns, with hazard bands
    for x in (8, 16):
        for y in (4, -4):
            box(m, "concrete", (0.76, 0.76, WALL_H), (x, y, WALL_H / 2), r=0.02)
            box(m, "hazard", (0.78, 0.78, 0.9), (x, y, 0.45), r=0.02)
    # three blast gates out of the bay: straight on, left and right
    for (gx, gy, rot) in ((40.0, 0.0, 0.0), (36.0, 4.0, math.pi / 2), (36.0, -4.0, math.pi / 2)):
        g = Model()
        box(g, "darksteel", (0.5, 6.2, 0.6), (0, 0, 4.4), r=0.03)
        for sy in (-3.1, 3.1):
            box(g, "hazard", (0.6, 0.5, 4.4), (0, sy, 2.2), r=0.02)
        box(g, "concrete_dark", (0.1, 5.6, 4.1), (0.2, 0, 2.05), r=0.0)
        box(g, "darksteel", (0.4, 1.4, 4.1), (-0.1, 3.0, 2.05), r=0.02)  # the gate leaf pulled aside
        g.build((gx, gy, 0), yaw=rot, name="gate")
    # cable trays along the tall walls: fallen at stage 0
    if stage == 0:
        box(m, "darksteel", (6, 0.35, 0.08), (5, 11.0, 0.3), r=0.005, rot=(0.4, 0.15, 0))
        box(m, "darksteel", (16, 0.35, 0.08), (16, 11.7, 4.6), r=0.005)
    else:
        box(m, "darksteel", (24, 0.35, 0.08), (12, 11.7, 4.6), r=0.005)
    for j in range(3):
        y = 11.6 + j * 0.06
        tube(m, "rubber", [(0.5 if stage else 10, y, 4.67), (23.6, y, 4.67)], 0.025, smooth=False)
    if ceiling:
        # the slab and its beams (only for the views from inside)
        box(m, "concrete_dark", (3 * CELL + 1.2, 3 * CELL + 1.2, 0.3), (12, 0, WALL_H + 0.15), r=0.0)
        box(m, "concrete_dark", (2 * CELL + 1, CELL + 1, 0.3), (32.5, 0, WALL_H + 0.15), r=0.0)
        for x in (2, 6, 10, 14, 18, 22):
            box(m, "concrete_dark", (0.4, 3 * CELL, 0.6), (x, 0, WALL_H - 0.3), r=0.01)
        for x in (28, 34, 38):
            box(m, "concrete_dark", (0.4, CELL, 0.6), (x, 0, WALL_H - 0.3), r=0.01)
        box(m, "concrete", (0.6, 3 * CELL, WALL_H), (-0.3, 0, WALL_H / 2), r=0.0)
        box(m, "concrete", (3 * CELL + 1.2, 0.6, WALL_H), (12, -12.3, WALL_H / 2), r=0.0)
    # floor lines from stage 2
    if stage >= 2:
        for y in (-3.2, 3.2):
            box(m, "floorpaint", (16, 0.12, 0.004), (16, y, 0.003), r=0.0)
        box(m, "floorpaint", (0.12, 6.4, 0.004), (8, 0, 0.003), r=0.0)
    m.build(name="shell")


def emergency_lamps(stage=0):
    m = Model()
    spots = [(x, 11.9, 3.2) for x in (4, 12, 20)] + [(23.95, y, 3.2) for y in (10, -10)] + [(32, 3.95, 3.2), (32, -3.95, 3.2)]
    for (x, y, z) in spots:
        box(m, "darksteel", (0.25, 0.12, 0.18), (x, y, z), r=0.02)
        k.ball(m, "amber", 0.06, (x, y - 0.08 if y > 11 else y, z) if y > 11 else (x - 0.08, y, z))
        m.light((x, y - 0.4 if y > 11 else y, z) if y > 11 else (x - 0.4, y, z), "amber", [60.0, 35.0, 15.0, 6.0][stage], 0.1)
    m.build(name="emerg")


def ceiling_fittings(stage, housings=True):
    m = Model()
    spots = []
    if stage >= 1:
        spots += [(12.6, 8.2), (21.5, 8.3), (12.0, 0.0)]
    if stage >= 2:
        spots += [(4, 8), (4, -8), (20, -8), (4, 0), (20, 0), (30, 0)]
    if stage >= 3:
        spots += [(12, -8), (12, 4.5), (12, -4.5), (36, 0), (8, 0), (16, 0)]
    for (x, y) in spots:
        bx = min((2, 6, 10, 14, 18, 22, 28, 34, 38), key=lambda b: abs(b - x))
        if not housings:
            m.light((bx, y, 5.2), "tube_lamp", 650.0, 0.6, kind="SPOT", direction=(0, 0, -1), spot=2.4)
            continue
        rod(m, "steel", (bx, y - 0.6, 5.4), (bx, y - 0.6, WALL_H - 0.6), 0.01)
        rod(m, "steel", (bx, y + 0.6, 5.4), (bx, y + 0.6, WALL_H - 0.6), 0.01)
        x = bx
        box(m, "enamel", (0.3, 1.4, 0.1), (x, y, 5.38), r=0.02)
        box(m, "tube_lamp", (0.18, 1.3, 0.02), (x, y, 5.32), r=0.006)
        m.light((x, y, 5.2), "tube_lamp", 650.0, 0.6, kind="SPOT", direction=(0, 0, -1), spot=2.4)
    m.build(name="ceiling")


def warmup_ring(stage):
    m = Model()
    # the round heater
    cyl(m, "darksteel", 0.45, 0.12, (0, 0, 0.06), seg=24)
    cyl(m, "enamel", 0.38, 0.7, (0, 0, 0.47), seg=24)
    cyl(m, "heater", 0.3, 0.45, (0, 0, 0.45), seg=24)
    for kk in range(16):
        a = 2 * math.pi * kk / 16
        rod(m, "darksteel", (0.39 * math.cos(a), 0.39 * math.sin(a), 0.2), (0.39 * math.cos(a), 0.39 * math.sin(a), 0.72), 0.012, seg=6)
    lathe_top = [(0.42, 0.0), (0.42, 0.04), (0.2, 0.1), (0.0, 0.12)]
    k.lathe(m, "enamel", lathe_top, loc=(0, 0, 0.82))
    m.light((0, 0, 0.6), "heater", 250.0, 0.4)
    # eight stools with name plates
    for kk in range(8):
        a = 2 * math.pi * kk / 8
        x, y = 2.3 * math.cos(a), 2.3 * math.sin(a)
        cyl(m, "steel", 0.2, 0.05, (x, y, 0.48), seg=16)
        cyl(m, "teal" if kk < 2 else "enamel", 0.205, 0.02, (x, y, 0.51), seg=16)
        for j in range(3):
            b = a + 2 * math.pi * j / 3
            rod(m, "darksteel", (x + 0.15 * math.cos(b), y + 0.15 * math.sin(b), 0.02), (x + 0.1 * math.cos(b), y + 0.1 * math.sin(b), 0.46), 0.014)
        box(m, "label", (0.18, 0.01, 0.06), (x * 0.92, y * 0.92, 0.42), r=0.004, rot=(0, 0, a + math.pi / 2))
    if stage == 0:
        sheet(m, (1.0, 1.0, 0.5), (2.9, 0.6, 0.25), seed=7)
    m.build((12.6, 8.2, 0), name="warmup")


def ops_table(stage):
    m = Model()
    box(m, "enamel", (2.0, 1.2, 0.9), (0, 0, 0.45), r=0.02)
    box(m, "paper_lit", (1.9, 1.1, 0.02), (0, 0, 0.91), r=0.005)
    for kk in range(5):
        box(m, "ink", (1.2, 0.01, 0.004), (0, -0.4 + kk * 0.2, 0.925), r=0.001)
    m.light((0, 0, 1.4), "white_lamp", 30.0, 0.5)
    rod(m, "steel", (0, 0, 2.6), (0, 0, WALL_H), 0.01)
    k.lathe(m, "olive", [(0.0, 0.2), (0.1, 0.2), (0.35, 0.0), (0.34, -0.01)], loc=(0, 0, 2.4))
    m.light((0, 0, 2.3), "white_lamp", 80.0 if stage else 0.0, 0.2, kind="SPOT", direction=(0, 0, -1), spot=1.4)
    # the progress board on the bay-side wall behind the table
    box(m, "darksteel", (0.1, 3.2, 1.8), (2.3, 0, 1.8), r=0.02)
    for kk in range(4):
        box(m, "paper_lit" if kk < 1 + stage else "paper", (0.03, 2.8, 0.3), (2.24, 0, 2.45 - kk * 0.42), r=0.005)
        k.ball(m, "green" if kk < stage else "green_dim", 0.04, (2.22, 1.25, 2.45 - kk * 0.42))
    for kk, (cx, cy) in enumerate(((-1.6, 0.5), (-1.6, -0.5), (0, 1.0))):
        cyl(m, "steel", 0.2, 0.04, (cx, cy, 0.46), seg=12)
        rod(m, "darksteel", (cx, cy, 0.02), (cx, cy, 0.44), 0.03)
    m.build((21.5, 8.3, 0), name="ops")


def personnel_booth(level):
    """A glazed office booth over the card clerk (the clerk's rail hangs from its roof at 3.25 m)."""
    m = Model()
    W, D, H = 4.6, 3.4, 3.3
    box(m, "enamel", (W, 0.1, 1.0), (0, D / 2 - 0.4, 0.5), r=0.01)
    for sx in (-1, 1):
        box(m, "enamel", (0.1, D, 1.0), (sx * W / 2, 0.3, 0.5), r=0.01)
        box(m, "window", (0.02, D, H - 1.0), (sx * W / 2, 0.3, 1.0 + (H - 1.0) / 2), r=0.0)
        rod(m, "darksteel", (sx * W / 2, -1.4, 0), (sx * W / 2, -1.4, H), 0.04)
        rod(m, "darksteel", (sx * W / 2, D / 2 + 0.3, 0), (sx * W / 2, D / 2 + 0.3, H), 0.04)
    # the roof: a teal frame round a glazed top, two beams the clerk's rail hangs from
    for sy in (-1, 1):
        box(m, "teal", (W + 0.2, 0.15, 0.25), (0, 0.3 + sy * (D / 2 + 0.03), H + 0.1), r=0.02)
    for sx in (-1, 1):
        box(m, "teal", (0.15, D + 0.2, 0.25), (sx * (W / 2 + 0.03), 0.3, H + 0.1), r=0.02)
    box(m, "darksteel", (W, 0.3, 0.12), (0, 0.0, H + 0.02), r=0.01)
    box(m, "window", (W, D, 0.02), (0, 0.3, H + 0.2), r=0.0)
    m.build(name="booth")
    return m


def commissary_cage(level):
    m = Model()
    W, D = 6.0, 4.0
    # mesh cage walls at the back and the sides, shelving inside
    for (cx, cy, w, d) in ((0, D / 2, W, 0.05), (-W / 2, 0, 0.05, D), (W / 2, 0, 0.05, D)):
        box(m, "darksteel", (w, d, 0.06), (cx, cy, 2.6), r=0.005)
        n = int(max(w, d) / 0.2)
        for i in range(n + 1):
            t = -0.5 + i / n
            if w > d:
                rod(m, "steel", (cx + t * w, cy, 0), (cx + t * w, cy, 2.6), 0.006, seg=4)
            else:
                rod(m, "steel", (cx, cy + t * d, 0), (cx, cy + t * d, 2.6), 0.006, seg=4)
    shelves = {0: 1, 1: 1, 2: 2, 3: 3, 4: 3}[level]
    for i in range(shelves):
        sx = -2.0 + i * 2.0
        for z in (0.1, 0.6, 1.1, 1.6, 2.1):
            box(m, "steel", (1.6, 0.6, 0.03), (sx, D / 2 - 0.45, z), r=0.004)
            if level and (z < 1.7 or level >= 3):
                for j in range(5):
                    box(m, ["tins", "cardboard", "tins", "loot_green", "cardboard"][(j + i) % 5], (0.22, 0.4, 0.3 if j % 2 else 0.2),
                        (sx - 0.6 + j * 0.3, D / 2 - 0.45, z + 0.13), r=0.01)
        for dx in (-0.8, 0.8):
            for dy in (-0.3, 0.3):
                rod(m, "darksteel", (sx + dx, D / 2 - 0.45 + dy, 0), (sx + dx, D / 2 - 0.45 + dy, 2.3), 0.015)
    if level == 0:
        box(m, "steel", (1.6, 0.6, 0.03), (1.6, D / 2 - 1.2, 0.3), r=0.004, rot=(0, 0.3, 0.5))
    m.build(name="cage")
    return m


def hall(stage, inside=False):
    k.clear()
    k.world((0.006, 0.007, 0.009))
    lv = STAGE_LEVELS[stage]
    hall_shell(stage, ceiling=inside)
    emergency_lamps(stage)
    ceiling_fittings(stage, housings=inside)
    warmup_ring(stage)
    ops_table(stage)
    # personnel office, back left (plan (3.6, 8.6), yaw 180)
    b = personnel_booth(lv["hr"])
    for o in [o for o in k.bpy.data.objects if o.name.startswith("booth")]:
        o.matrix_world = k.Matrix.Translation((3.6, 9.0, 0)) @ k.Euler((0, 0, yaw_of(180))).to_matrix().to_4x4() @ o.matrix_world
    mc.clerk(lv["hr"]).build((3.6, 9.0, 0), yaw_of(180), name="clerk")
    # commissary, back right (3.6, -8.6), yaw 0
    commissary_cage(lv["store"])
    for o in [o for o in k.bpy.data.objects if o.name.startswith("cage")]:
        o.matrix_world = k.Matrix.Translation((3.6, -9.2, 0)) @ k.Euler((0, 0, yaw_of(0))).to_matrix().to_4x4() @ o.matrix_world
    mc.quartermaster(lv["store"]).build((5.2, -6.3, 0), yaw_of(0) + 0.3, name="qm", scale=1.6)
    # dormitory by the bay right (21.4, -9.2), yaw 0 — the cabins along the wall
    mc.warden(lv["barracks"]).build((19.6, -8.4, 0), yaw_of(0), name="warden")
    # the reactor pit in the middle (12.6, 0), yaw 90
    mc.reactor(lv["reactor"]).build((12.6, 0, 0), yaw_of(90), name="reactor")
    # the dispatcher by the personnel office (7.0, 6.2)
    mc.dispatcher(stage).build((7.0, 6.2, 0), yaw_of(100), name="disp")
    # service machines by stage
    mc.crawler().build((9.5, -2.0, 0), 0.6, name="svc0")
    if stage >= 1:
        mc.welder().build((18.5, 10.8, 0), yaw_of(0), name="svc2") if stage >= 2 else None
    if stage >= 3:
        mc.crawler(trailer=True).build((19.0, 2.6, 0), yaw_of(250), name="svc3")
    # the barrier before the bay: two lift arms and a turnstile in the 1.3 m gap
    bm = Model()
    for side in (-1, 1):
        y = side * 2.4
        box(bm, "enamel", (0.4, 0.4, 1.0), (0, y + side * 1.4, 0.5), r=0.03)
        box(bm, "hazard", (0.1, 2.4, 0.12), (0, y - side * 0.1, 0.95), r=0.03)
        for j in range(3):
            cyl(bm, "hazard", 0.1, 0.9, (0.6, side * (1.0 + j * 0.9), 0.45), seg=16)
    cyl(bm, "steel", 0.08, 1.0, (0, 0, 0.5), seg=16)
    for j in range(3):
        a = 2 * math.pi * j / 3
        rod(bm, "chrome", (0, 0, 0.9), (0.55 * math.cos(a), 0.55 * math.sin(a), 0.9), 0.02)
    bm.build((23.6, 0, 0), name="barrier")
    # the car in the bay
    cm = Model()
    box(cm, "van", (4.6, 1.9, 1.1), (0, 0, 0.85), r=0.15)
    box(cm, "van", (2.2, 1.8, 0.8), (-0.5, 0, 1.75), r=0.15, taper=(0.9, 0.95))
    box(cm, "glass", (0.05, 1.6, 0.55), (0.63, 0, 1.75), r=0.03)
    for x in (-1.5, 1.5):
        for y in (-0.95, 0.95):
            cyl(cm, "rubber", 0.38, 0.28, (x, y, 0.38), axis="Y", seg=24)
    box(cm, "white_lamp", (0.04, 0.3, 0.12), (2.31, 0.6, 0.95), r=0.01)
    box(cm, "white_lamp", (0.04, 0.3, 0.12), (2.31, -0.6, 0.95), r=0.01)
    cm.build((30.0, 0, 0), name="car")
    # stage 0: dust sheets; stage 2: the mess counter; stage 3: the hydroponic rack and the flag
    xm = Model()
    if stage == 0:
        for (wx, wy) in ((3.6, 7.0), (4.6, -6.5), (19.6, -7.0), (12.6, -2.6), (7.0, 5.0)):
            xm.light((wx, wy, 4.0), "white_lamp", 120.0, 0.3, kind="SPOT", direction=(0, 0, -1), spot=1.0)
        sheet(xm, (1.8, 1.2, 1.1), (6.5, 2.5, 0.55), seed=11)
        sheet(xm, (1.2, 1.2, 1.6), (17.5, 7.0, 0.8), seed=12)
    if stage >= 2:
        box(xm, "enamel", (3.0, 0.8, 1.0), (4.0, 0.0, 0.5), r=0.02)
        box(xm, "steel", (3.1, 0.85, 0.05), (4.0, 0.0, 1.02), r=0.01)
        cyl(xm, "chrome", 0.18, 0.5, (3.2, 0.0, 1.3), seg=20)
        for j in range(4):
            cyl(xm, "steel", 0.2, 0.04, (2.9 + j * 0.7, -0.8, 0.7), seg=12)
            rod(xm, "darksteel", (2.9 + j * 0.7, -0.8, 0.02), (2.9 + j * 0.7, -0.8, 0.68), 0.03)
    if stage >= 3:
        for j in range(2):
            y = -1.0 + j * 0.9
            for z in (0.4, 1.0, 1.6):
                box(xm, "steel", (2.4, 0.6, 0.04), (7.2, y - 2.0, z), r=0.005)
                box(xm, "darksteel", (2.4, 0.04, 0.12), (7.2, y - 2.0 + 0.3, z + 0.5), r=0.005)
                for p in range(8):
                    k.ball(xm, "plant", 0.12, (6.15 + p * 0.3, y - 2.0, z + 0.12), seg=8, scale=(1, 1, 0.8))
                box(xm, "grow", (2.2, 0.08, 0.03), (7.2, y - 2.0, z + 0.5), r=0.01)
                xm.light((7.2, y - 2.0, z + 0.45), "grow", 25.0, 0.4, kind="SPOT", direction=(0, 0, -1), spot=2.0)
        for j in range(2):
            y = -1.0 + j * 0.9 - 2.0
            for lx in (6.0, 8.4):
                for ly in (-0.28, 0.28):
                    rod(xm, "darksteel", (lx, y + ly, 0.0), (lx, y + ly, 2.15), 0.02)
        box(xm, "flag", (2.0, 0.03, 1.4), (12.0, 11.9, 3.6), r=0.01)
        box(xm, "enamel", (0.6, 0.032, 0.6), (12.0, 11.9, 3.7), r=0.01)
    xm.build(name="extras")
    # the view: from high over the near corner toward the bay
    if inside:
        k.camera((0.8, -3.5, 1.75), (24.0, 2.0, 2.0), 18.0)
        k.render(os.path.join(OUT, f"inside{stage}.png"), 1920, 1080, exposure=1.1 if stage == 0 else 0.4)
    else:
        k.camera((-8.0, -10.0, 15.5), (15.0, 0.5, 0.0), 22.0)
        k.add_light("AREA", (12, 0, 14), [80.0, 140.0, 220.0, 320.0][stage], (0.85, 0.9, 1.0), size=20.0, target=(12, 0, 0))
        k.render(os.path.join(OUT, f"hall{stage}.png"), 1920, 1080, exposure=0.1)


SHEETS = {
    "clerk": sheet_clerk, "quartermaster": sheet_quartermaster, "warden": sheet_warden, "reactor": sheet_reactor,
    "dispatcher": sheet_dispatcher, "service": sheet_service, "courier": sheet_courier, "plotter": sheet_plotter,
    "assayer": sheet_assayer, "sealed": sheet_sealed,
    "inside0": lambda: hall(0, True), "inside3": lambda: hall(3, True),
    "hall0": lambda: hall(0), "hall1": lambda: hall(1), "hall2": lambda: hall(2), "hall3": lambda: hall(3),
}

for name, fn in SHEETS.items():
    if ONLY and name not in ONLY:
        continue
    fn()
