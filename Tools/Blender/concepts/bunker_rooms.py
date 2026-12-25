"""Concept renders of the team's self-built bunker (Docs/BunkerCamp.md): every station at every level, and the bunker's rooms
at the four camp stages.

Run:  blender.exe -b --factory-startup --python Tools/Blender/concepts/bunker_rooms.py -- <absolute out dir> [sheet,sheet,...]
Sheets: crew supply quarters generator ai ops common courier stalls plan0 plan1 plan2 plan3 room_common room_crew
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_kit as k  # noqa: E402
import bunker_stations as st  # noqa: E402
from bunker_kit import Model, box, cyl, rod, tube, sheet  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.getcwd(), "Logs", "concepts", "bunker2")
ONLY = set(argv[1].split(",")) if len(argv) > 1 else None


# --------------------------------------------------------------------------- station sheets

def backdrop(width, wall_y):
    m = Model()
    box(m, "concrete", (width + 14, 14, 0.1), (width / 2, 0, -0.05), r=0.0)
    box(m, "blocks", (width + 14, 0.3, 3.4), (width / 2, wall_y + 0.15, 1.7), r=0.0)
    box(m, "concrete_dark", (width + 14, 0.4, 0.3), (width / 2, wall_y + 0.1, 3.55), r=0.0)
    for j in range(3):
        tube(m, "rubber", [(-7, wall_y - 0.04 - j * 0.04, 3.0 - j * 0.03), (width + 7, wall_y - 0.04 - j * 0.04, 3.0 - j * 0.03)], 0.014,
             smooth=False)
    for x in range(-6, int(width) + 7, 3):
        box(m, "galv", (0.04, 0.08, 0.1), (x, wall_y - 0.04, 3.0), r=0.005)
    m.build(name="backdrop")


def lineup(name, items, spacing=None, height=2.6, title="", cam_el=16.0, cam_yaw=-24.0, lens=35.0, wall_y=1.1, res=None,
           label_size=None, key=230.0, exposure=-0.2, figure=True, tile=(960, 720), cols=None, zoom=1.0):
    """Every item in its own framed close-up (a figure beside it for scale), assembled into one labelled sheet."""
    from mathutils import Vector
    k.clear()
    k.world((0.01, 0.01, 0.012))
    gap = 14.0
    groups = []
    for i, item in enumerate(items):
        label, model = item[0], item[1]
        x = i * gap
        objs = model.build((x, 0, 0), name=f"{name}{i}")
        pts = [o.matrix_world @ Vector(c) for o in objs if o.type == "MESH" for c in o.bound_box]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), 0.0))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        if figure:
            f = Model()
            k.figure(f, lo.x - 0.45, max(lo.y + 0.2, hi.y - 0.6))
            f.build(name=f"fig{i}")
            lo.x -= 0.8
        groups.append((label, lo, hi))
        k.add_light("AREA", (x - 2.5, -4.5, 4.0), key, (1.0, 0.92, 0.82), size=4.0, target=((lo.x + hi.x) / 2, 0.3, 0.8))
        k.add_light("AREA", (x + 3.0, -4.0, 1.5), key * 0.2, (0.85, 0.9, 1.0), size=3.0, target=((lo.x + hi.x) / 2, 0, 1.0))
    total = gap * (len(items) - 1)
    backdrop(total, wall_y)
    fov = 2 * math.atan(18.0 / lens)
    el, yw = math.radians(cam_el), math.radians(cam_yaw)
    tiles = []
    # one framing for the whole sheet, so the levels compare at the same scale
    w = max(max(hi.x - lo.x for _, lo, hi in groups), 1.2)
    h = max(max(hi.z for _, lo, hi in groups), 1.8)
    for i, (label, lo, hi) in enumerate(groups):
        c = (lo + hi) / 2
        span = max(w * 1.25, h * tile[0] / tile[1] * 1.15) * zoom
        dist = span / 2 / math.tan(fov / 2)
        tgt = (c.x, c.y, h * 0.45)
        loc = (tgt[0] + dist * math.cos(el) * math.sin(yw), tgt[1] - dist * math.cos(el) * math.cos(yw), tgt[2] + dist * math.sin(el))
        k.camera(loc, tgt, lens)
        path = os.path.join(OUT, "_tiles", f"{name}_{i}.png")
        k.render(path, tile[0], tile[1], samples=40, exposure=exposure)
        tiles.append((label, path))
    _assemble(os.path.join(OUT, f"{name}.png"), title, tiles, cols or (2 if len(tiles) == 4 else min(len(tiles), 3)), tile)


def _assemble(path, title, tiles, cols, tile):
    """Blender's Python has no PIL: write the sheet's manifest; assemble_sheets.py pastes the tiles."""
    import json
    with open(path.replace(".png", ".json"), "w", encoding="utf-8") as f:
        json.dump(dict(out=path, title=title, tiles=tiles, cols=cols, tile=list(tile)), f)


SHEETS = {
    "crew": lambda: lineup("crew", [(f"{l}", st.crew_rig(l)) for l in range(5)], 4.4, height=3.0,
                           title="CREW ROOM - SPECIALIST RIG  (classes, levels 0-4)"),
    "supply": lambda: lineup("supply", [(f"{l}", st.dispenser(l)) for l in range(5)], 4.2, height=2.8,
                             title="SUPPLY ROOM - DISPENSER  (starting items, levels 0-4)"),
    "quarters": lambda: lineup("quarters", [(f"{l}", st.quarters(l)) for l in range(4)], 7.0, height=3.0, wall_y=1.15,
                               title="QUARTERS - BUNKS AND RESCUED PERSONNEL  (levels 0-3; grey figures = rescued people)"),
    "generator": lambda: lineup("generator", [(f"{l}", st.generator_room(l)) for l in range(4)], 7.4, height=3.2, wall_y=1.0,
                                title="GENERATOR ROOM - DIESEL AND REACTOR  (parts 0-3)"),
    "ai": lambda: lineup("ai", [(f"{l}", st.ai_core(l)) for l in range(4)], 6.0, height=2.8,
                         title="SERVER ROOM - THE AI'S CORE  (camp stage 0-3)"),
    "ops": lambda: lineup("ops", [(f"{l}", st.ops_terminal(l)) for l in range(4)], 6.2, height=2.8,
                          title="OPERATIONS ROOM - AI TERMINAL AND BOARD  (camp stage 0-3)"),
    "common": lambda: lineup("common", [("stage 0", st.common_room(0)), ("stage 1+", st.common_room(1))], 7.0, height=3.0,
                             wall_y=4.0, cam_el=34.0, zoom=1.25, figure=False, title="COMMON ROOM - THE NEWCOMERS' SEATS AND THE KITCHEN"),
    "courier": lambda: lineup("courier", [(f"{l} parts in", st.courier(l)) for l in range(3)], 2.4, height=1.9, label_size=0.2,
                              title="COURIER - THE AI'S REMOTE CART UNDER THE HOUSES"),
    "stalls": lambda: lineup("stalls", [("plotter - barracks 1", st.kiosk("plotter", 1)), ("plotter 2", st.kiosk("plotter", 2)),
                                        ("plotter 3", st.kiosk("plotter", 3)), ("trader 2", st.kiosk("trader", 2)),
                                        ("trader 3", st.kiosk("trader", 3)), ("sealed crate 3", st.kiosk("sealed", 3))],
                             3.2, height=2.6, label_size=0.2, wall_y=1.3, title="STALLS UNDER THE HOUSES - SCRAP KIOSKS"),
}


# --------------------------------------------------------------------------- the bunker plan

CELL = 8.0
WALL = 3.2          # the team's partitions
STAGE_LEVELS = {    # a sample of building levels per camp stage (sums 0 / 2 / 5 / 9)
    0: dict(hr=0, store=0, barracks=0, reactor=0),
    1: dict(hr=1, store=1, barracks=0, reactor=0),
    2: dict(hr=2, store=2, barracks=0, reactor=1),
    3: dict(hr=3, store=3, barracks=1, reactor=2),
}
# rooms by cell (cx, cy), cy + = left looking at the bay; the stage a room opens
ROOMS = {
    (2, 1): ("OPERATIONS", 0), (2, 0): ("AIRLOCK", 0), (2, -1): ("QUARTERS", 2),
    (1, 1): ("COMMON ROOM", 0), (1, 0): ("GENERATOR", 0), (1, -1): ("WASHROOM", 2),
    (0, 1): ("CREW ROOM", 1), (0, 0): ("SERVER ROOM", 0), (0, -1): ("SUPPLY ROOM", 1),
}


def centre(cx, cy):
    return (cx * CELL + CELL / 2, cy * CELL)


WIDE = 3.2      # a doorway between two rooms: wide, with no door
NARROW = 0.9    # the washroom's doorway: the only door in the bunker (the toilet and the shower inside have their own)


def opening(x, y):
    """The opening in the partition piece centred at (x, y): its width, or None for a solid wall.
    The washroom (cell 1,-1) is entered only from the generator room."""
    wx, wy = centre(1, -1)
    if abs(y - wy) < 0.1 and abs(x - 8.0) < 0.1 or abs(y - wy) < 0.1 and abs(x - 16.0) < 0.1:
        return None
    if abs(x - wx) < 0.1 and abs(y + 4.0) < 0.1:
        return NARROW
    return WIDE


def walls(stage, ceiling=False):
    """In the plan view (no ceiling) the walls are cut at 1.6 m so the rooms can be seen."""
    m = Model()
    WALL = 3.2 if ceiling else 1.6
    box(m, "concrete", (3 * CELL, 3 * CELL, 0.2), (12, 0, -0.1), r=0.0)
    box(m, "concrete", (2 * CELL + 1, CELL, 0.2), (32.5, 0, -0.1), r=0.0)
    # the old facility's outer walls (concrete), the team's partitions (breeze blocks, plywood, sheet steel)
    for (x0, x1, y0, y1) in ((-0.6, 24.6, 12.0, 12.6), (-0.6, 24.6, -12.6, -12.0), (-0.6, 0.0, -12.6, 12.6),
                             (24.0, 24.6, 4.0, 12.6), (24.0, 24.6, -12.6, -4.0)):
        box(m, "concrete", (x1 - x0, y1 - y0, WALL + 0.4), ((x0 + x1) / 2, (y0 + y1) / 2, (WALL + 0.4) / 2), r=0.0)
    for (y0, y1) in ((4.0, 4.6), (-4.6, -4.0)):
        box(m, "concrete", (16.6, y1 - y0, WALL + 0.4), (32.3, (y0 + y1) / 2, (WALL + 0.4) / 2), r=0.0)
    box(m, "concrete", (0.6, 9.2, WALL + 0.4), (40.3, 0, (WALL + 0.4) / 2), r=0.0)
    # cable runs and a water pipe along the old outer walls, the team's own wiring
    for j, (a_, b_) in enumerate((((0.1, 11.9), (23.9, 11.9)), ((0.1, -11.9), (23.9, -11.9)), ((0.1, -11.9), (0.1, 11.9)))):
        for q in range(3):
            zz = min(WALL, 3.2) - 0.25 - q * 0.06
            tube(m, "rubber" if q else "galv", [(a_[0], a_[1], zz), (b_[0], b_[1], zz)], 0.02 if q else 0.035, smooth=False)
    mats = ["blocks", "blocks", "plywood", "blocks", "rustsheet"]
    n = 0
    # partitions across (x = 8, 16) and along (y = ±4): a wide doorless opening in the middle of each 8 m piece,
    # the washroom's single narrow doorway with a door, a lintel over every opening
    for x in (8.0, 16.0):
        for cy in (-1, 0, 1):
            yc = cy * CELL
            w = opening(x, yc)
            spans = [(yc - CELL / 2, yc + CELL / 2)] if w is None else [(yc - CELL / 2, yc - w / 2), (yc + w / 2, yc + CELL / 2)]
            for (a, b) in spans:
                box(m, mats[n % 5], (0.2, b - a, WALL), (x, (a + b) / 2, WALL / 2), r=0.0)
                n += 1
            if w and ceiling:
                box(m, "rustsheet", (0.22, w, WALL - 2.4), (x, yc, 2.4 + (WALL - 2.4) / 2), r=0.0)
    for y in (4.0, -4.0):
        for cx in (0, 1, 2):
            xc = cx * CELL + CELL / 2
            w = opening(xc, y)
            spans = [(xc - CELL / 2, xc + CELL / 2)] if w is None else [(xc - CELL / 2, xc - w / 2), (xc + w / 2, xc + CELL / 2)]
            for (a, b) in spans:
                box(m, mats[n % 5], (b - a, 0.2, WALL), ((a + b) / 2, y, WALL / 2), r=0.0)
                n += 1
            if w and ceiling:
                box(m, "rustsheet", (w, 0.22, WALL - (2.4 if w > 1 else 2.05)), (xc, y, (2.4 if w > 1 else 2.05) + (WALL - (2.4 if w > 1 else 2.05)) / 2), r=0.0)
    # the washroom's door, ajar, and inside it the toilet's and the shower's own cubicles with doors
    wx, wy = centre(1, -1)
    box(m, "plywood", (0.86, 0.04, 2.0), (wx + 0.15, -4.35, 1.0), r=0.005, rot=(0, 0, 1.1))
    for (x0, x1, y0, y1, dside) in ((13.6, 16.0, -6.6, -4.1, "x"), (8.1, 10.6, -12.0, -9.6, "y")):
        h = min(WALL, 2.2)
        if dside == "x":   # the toilet: walls on its -y and -x sides, the door in the -x side
            box(m, "plywood", (x1 - x0, 0.06, h), ((x0 + x1) / 2, y0, h / 2), r=0.0)
            box(m, "plywood", (0.06, 0.8, h), (x0, y0 + 0.4, h / 2), r=0.0)
            box(m, "plywood", (0.06, (y1 - y0) - 1.6, h), (x0, y1 - ((y1 - y0) - 1.6) / 2, h / 2), r=0.0)
            box(m, "plywood", (0.04, 0.78, 1.95), (x0 - 0.3, y0 + 1.2, 0.98), r=0.004, rot=(0, 0, 0.8))
            box(m, "enamel", (0.4, 0.55, 0.42), (x1 - 0.4, (y0 + y1) / 2, 0.21), r=0.08)
            box(m, "enamel", (0.4, 0.2, 0.4), (x1 - 0.2, (y0 + y1) / 2, 0.6), r=0.03)
        else:              # the shower: walls on its +y and +x sides, the door in the +x side
            box(m, "rustsheet", (x1 - x0, 0.06, h), ((x0 + x1) / 2, y1, h / 2), r=0.0)
            box(m, "rustsheet", (0.06, (y1 - y0) - 1.0, h), (x1, y0 + ((y1 - y0) - 1.0) / 2, h / 2), r=0.0)
            box(m, "rustsheet", (0.04, 0.78, 1.95), (x1 + 0.3, y1 - 0.6, 0.98), r=0.004, rot=(0, 0, -0.8))
            box(m, "galv", (x1 - x0 - 0.1, (y1 - y0) - 0.1, 0.05), ((x0 + x1) / 2, (y0 + y1) / 2, 0.025), r=0.01)
    # a pre-war blast door at the airlock into the garage, open
    box(m, "darksteel", (0.4, 3.0, 2.6), (24.3, 3.0, 1.3), r=0.04)
    box(m, "hazard", (0.42, 0.3, 2.6), (24.3, 1.6, 1.3), r=0.02)
    # closed rooms: a tarp over the doorways and rubble, dark
    for (cx, cy), (rname, opens) in ROOMS.items():
        if stage < opens:
            x, y = centre(cx, cy)
            for (dx, dy, ax) in ((0, 4.0 - y if cy == 0 else (4.0 * (1 if cy > 0 else -1) - y), "y"),):
                pass
            sheet(m, (2.2, 1.6, 0.9), (x - 1.0, y + 0.6, 0.45), seed=cx * 3 + cy + 5)
            sheet(m, (1.4, 1.0, 0.6), (x + 1.8, y - 1.5, 0.3), seed=cx * 5 + cy + 9)
    if ceiling:
        box(m, "concrete_dark", (3 * CELL + 1.2, 3 * CELL + 1.2, 0.2), (12, 0, WALL + 0.1), r=0.0)
    m.build(name="walls")


def tarp_doors(stage):
    """A tarp hung in each doorway of a room not open yet."""
    m = Model()
    for (cx, cy), (rname, opens) in ROOMS.items():
        if stage >= opens:
            continue
        x, y = centre(cx, cy)
        doors = []
        if cx > 0:
            doors.append((cx * CELL, y, "x"))
        if cx < 2:
            doors.append(((cx + 1) * CELL, y, "x"))
        if cy < 1:
            doors.append((x, y + CELL / 2, "y"))
        if cy > -1:
            doors.append((x, y - CELL / 2, "y"))
        for (dx, dy, ax) in doors:
            w = opening(dx, dy)
            if w is None:
                continue
            size = (0.04, w + 0.1, 2.4) if ax == "x" else (w + 0.1, 0.04, 2.4)
            box(m, "olive", size, (dx, dy, 1.3), r=0.005)
    m.build(name="tarps")


def room_lights(stage):
    m = Model()
    for (cx, cy), (rname, opens) in ROOMS.items():
        if stage < opens:
            continue
        x, y = centre(cx, cy)
        n = 1 if stage == 0 else 2
        for j in range(n):
            st.bulb(m, x - 1.5 + 3.0 * j if n > 1 else x, y + 1.0, WALL - 0.7, top=WALL, energy=[90.0, 120.0, 160.0, 120.0][stage])
        if stage >= 3:
            box(m, "galv", (0.12, 1.4, 0.06), (x + 2.0, y, WALL - 0.05), r=0.01)
            box(m, "tube_lamp", (0.06, 1.3, 0.02), (x + 2.0, y, WALL - 0.09), r=0.004)
            m.light((x + 2.0, y, WALL - 0.15), "tube_lamp", 350.0, 0.3, kind="SPOT", direction=(0, 0, -1), spot=2.4)
    m.build(name="roomlights")


def dressing(stage):
    """Traces of the team living here."""
    m = Model()
    # washroom (stage 2+): a barrel shower, a washing machine, a drying line
    if stage >= 2:
        x, y = centre(1, -1)
        st.drum(m, (x - 2.5, y - 2.8, 0), mat="galv")
        rod(m, "galv", (x - 2.5, y - 2.8, 0.9), (x - 2.5, y - 2.8, 2.6), 0.02)
        st.drum(m, (x - 2.5, y - 2.8, 2.5), r=0.25, h=0.5, mat="rustsheet")
        box(m, "enamel", (0.6, 0.6, 0.85), (x + 2.0, y - 3.4, 0.425), r=0.03)
        cyl(m, "glass", 0.18, 0.02, (x + 2.0, y - 3.09, 0.5), axis="Y", seg=20)
        rod(m, "steel", (x - 1.2, y - 0.6, 2.0), (x + 1.4, y - 0.6, 2.0), 0.004, seg=4)
        for j in range(4):
            box(m, ["fabric", "blanket", "olive", "paper"][j], (0.5, 0.02, 0.6), (x - 0.9 + j * 0.65, y - 0.6, 1.68), r=0.005)
    # posters, a dartboard, boots, mugs in the common room and corridors
    if stage >= 2:
        for (px, py) in ((6.0, 11.8), (14.0, 11.8), (18.0, -11.8)):
            box(m, "poster", (0.6, 0.02, 0.8), (px, py, 1.7), r=0.002)
        cyl(m, "blanket", 0.22, 0.04, (11.0, 11.8, 1.6), axis="Y", seg=20)
    for j in range(4):
        box(m, "rubber", (0.12, 0.28, 0.14), (22.0 + j * 0.3, -3.6, 0.07), r=0.03)
    # stage 3: plants under a grow lamp, a hammock in the quarters
    if stage >= 3:
        x, y = centre(1, 1)
        for j in range(5):
            cyl(m, "rust", 0.14, 0.22, (x + 2.6, y - 3.4 + j * 0.4, 0.11), seg=12)
            k.ball(m, "plant", 0.16, (x + 2.6, y - 3.4 + j * 0.4, 0.34), seg=8)
        box(m, "grow", (0.12, 2.0, 0.03), (x + 2.6, y - 2.6, 1.3), r=0.01)
        for yy in (y - 3.4, y - 1.8):
            rod(m, "steel", (x + 2.6, yy, 1.3), (x + 2.6, yy, WALL), 0.004, seg=4)
        m.light((x + 2.6, y - 2.6, 1.25), "grow", 30.0, 0.3, kind="SPOT", direction=(0, 0, -1), spot=2.0)
        tube(m, "olive", [(21.0, -5.0, 1.6), (22.0, -5.6, 1.0), (23.4, -5.2, 1.6)], 0.15)
    m.build(name="dressing")


CLUTTER = {   # what fills the rest of each room, beyond its station: (kind, offset from the cell centre, yaw)
    (0, 1): [("bench", (2.2, 3.4), 0.0), ("crates", (-3.0, -3.0), 0.0), ("shelf", (3.4, -2.5), -math.pi / 2), ("table", (0.5, -0.8), 0.3)],
    (0, 0): [("crates", (2.8, 3.0), 0.0), ("shelf", (2.5, -3.4), math.pi), ("cans", (-1.0, -3.3), 0.0)],
    (0, -1): [("crates", (2.5, 2.8), 0.0), ("shelf", (-3.4, 0.5), math.pi / 2), ("shelf", (-3.4, 2.0), math.pi / 2), ("cans", (2.8, -3.2), 0.0)],
    (1, 1): [],
    (1, 0): [("cans", (2.8, -3.0), 0.0), ("shelf", (-2.0, -3.4), math.pi), ("crates", (3.0, 2.8), 0.0)],
    (1, -1): [("crates", (-3.0, 2.5), 0.0)],
    (2, 1): [("table", (0.8, -1.5), 0.0), ("crates", (2.8, -3.0), 0.0), ("shelf", (-3.4, -1.5), math.pi / 2)],
    (2, 0): [("cans", (-2.8, 3.2), 0.0), ("bench", (-1.5, -3.4), math.pi), ("crates", (-3.0, -2.0), 0.0)],
    (2, -1): [("crates", (3.0, 3.0), 0.0)],
}


def clutter_piece(kind, seed):
    m = Model()
    if kind == "bench":
        st.bench(m, -1.0, 1.0, 0.0)
        box(m, "darksteel", (0.16, 0.12, 0.1), (-0.7, -0.15, 0.95), r=0.01)
        st.crate(m, (0.5, 0.0, 0.9), 0.3)
        st.clamp_lamp(m, (0.85, 0.25, 0.9), (0.6, 0.0, 1.5), energy=25.0)
        for j in range(3):
            cyl(m, ["tins", "rust", "enamel"][j], 0.04, 0.1, (-0.2 + j * 0.12, 0.15, 0.95), seg=10)
        st.jerrycan(m, (0.6, 0.1, 0.0), 0.2)
    elif kind == "crates":
        st.pallet(m, (0, 0, 0))
        for j in range(3):
            st.crate(m, (-0.3 + 0.6 * (j % 2), 0.0, 0.145 + 0.4 * (j // 2)), 0.5, 0.1 * j, mat="wood" if j != 1 else "cardboard")
        st.tarp_pile(m, (-0.9, 0.9), (0.7, 0.6, 0.3), seed=seed)
    elif kind == "shelf":
        st.shelves(m, 0.0, 0.0, full=0.7, seed=seed)
    elif kind == "table":
        box(m, "plywood", (1.4, 0.8, 0.04), (0, 0, 0.76), r=0.006)
        for sx in (-0.65, 0.65):
            for sy in (-0.35, 0.35):
                rod(m, "darksteel", (sx, sy, 0), (sx, sy, 0.74), 0.02)
        box(m, "paper", (0.5, 0.35, 0.01), (-0.2, 0.0, 0.785), r=0.002, rot=(0, 0, 0.2))
        cyl(m, "enamel", 0.045, 0.1, (0.4, 0.1, 0.83), seg=12)
        st.stool(m, (0.3, -0.75, 0))
    elif kind == "cans":
        for j in range(5):
            st.jerrycan(m, (-0.5 + j * 0.22, 0.0, 0.0), 0.05 * j, mat="jerry" if j % 3 else "rust")
        st.drum(m, (0.9, 0.1, 0))
    return m


def clutter(stage):
    for (cx, cy), items in CLUTTER.items():
        if stage < ROOMS[(cx, cy)][1]:
            continue
        for j, (kind, off, yaw) in enumerate(items):
            if stage == 0 and kind in ("shelf", "table"):
                continue
            place(clutter_piece(kind, cx * 7 + cy * 3 + j), (cx, cy), off, yaw, f"cl{cx}{cy}{j}")


def place(model, cell, offset, yaw, name):
    x, y = centre(*cell)
    model.build((x + offset[0], y + offset[1], 0), yaw, name=name)


def bunker(stage, view="plan"):
    k.clear()
    k.world((0.004, 0.004, 0.005))
    lv = STAGE_LEVELS[stage]
    walls(stage, ceiling=view != "plan")
    tarp_doors(stage)
    room_lights(stage)
    dressing(stage)
    clutter(stage)
    place(st.crew_rig(lv["hr"]), (0, 1), (0.0, 3.0), 0.0, "crew")
    place(st.dispenser(lv["store"]), (0, -1), (0.5, -3.2), math.pi, "supply")
    place(st.quarters(lv["barracks"]), (2, -1), (0.0, -2.6), math.pi, "quarters")
    place(st.generator_room(lv["reactor"]), (1, 0), (0.0, 1.5), 0.0, "generator")
    place(st.ai_core(stage), (0, 0), (-2.9, 0.0), math.pi / 2, "ai")
    place(st.ops_terminal(stage), (2, 1), (-1.2, 3.0), 0.0, "ops")
    place(st.common_room(stage, kitchen=True), (1, 1), (0.0, -0.8), 0.0, "common")
    # the airlock: the barrier and the turnstile before the bay
    bm = Model()
    for side in (-1, 1):
        box(bm, "enamel", (0.4, 0.4, 1.0), (0, side * 3.8, 0.5), r=0.03)
        box(bm, "hazard", (0.1, 2.9, 0.12), (0, side * 2.25, 0.95), r=0.03)
    cyl(bm, "steel", 0.08, 1.0, (0, 0, 0.5), seg=16)
    for j in range(3):
        a = 2 * math.pi * j / 3
        rod(bm, "chrome", (0, 0, 0.9), (0.55 * math.cos(a), 0.55 * math.sin(a), 0.9), 0.02)
    bm.build((23.4, 0, 0), name="barrier")
    # the car in the bay
    cm = Model()
    box(cm, "van", (4.6, 1.9, 1.1), (0, 0, 0.85), r=0.15)
    box(cm, "van", (2.2, 1.8, 0.8), (-0.5, 0, 1.75), r=0.15, taper=(0.9, 0.95))
    for x in (-1.5, 1.5):
        for y in (-0.95, 0.95):
            cyl(cm, "rubber", 0.38, 0.28, (x, y, 0.38), axis="Y", seg=24)
    cm.build((31.0, 0, 0), name="car")
    # room names on the floor (a concept aid)
    if view == "plan":
        for (cx, cy), (rname, opens) in ROOMS.items():
            x, y = centre(cx, cy)
            k.text(rname, (x - 1.2, y, 1.75), size=0.6, rot=(0, 0, -math.pi / 2))
        k.text("GARAGE", (33.0, 2.8, 0.03), size=0.55, rot=(0, 0, -math.pi / 2))
        k.camera((-9.0, -11.0, 26.0), (15.0, 0.0, 0.0), 22.0)
        k.add_light("AREA", (12, 0, 16), [25.0, 50.0, 80.0, 110.0][stage], (0.85, 0.9, 1.0), size=24.0, target=(12, 0, 0))
        k.render(os.path.join(OUT, f"plan{stage}.png"), 1920, 1080, exposure=0.3)
    elif view == "common":
        k.camera((8.7, 4.7, 1.75), (14.0, 10.5, 0.9), 18.0)
        k.render(os.path.join(OUT, "room_common.png"), 1920, 1080, exposure=0.5)
    elif view == "crew":
        k.camera((6.2, 4.6, 1.7), (2.0, 11.0, 1.2), 18.0)
        k.render(os.path.join(OUT, "room_crew.png"), 1920, 1080, exposure=0.5)


SHEETS.update({
    "plan0": lambda: bunker(0), "plan1": lambda: bunker(1), "plan2": lambda: bunker(2), "plan3": lambda: bunker(3),
    "room_common": lambda: bunker(3, "common"), "room_crew": lambda: bunker(3, "crew"),
})

for name, fn in SHEETS.items():
    if ONLY and name not in ONLY:
        continue
    fn()
