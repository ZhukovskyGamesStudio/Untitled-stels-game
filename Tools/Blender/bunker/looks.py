"""What each part of the bunker's furniture and machines is made of (bunker/stuff.py), by the longest name that fits; a model's own table goes over the common one.

Colours are what one sees (sRGB). The bunker's two hands: the old facility's off-white housings, gone yellow, and what the team built out of scrap. No blue, yellow or red lights; words on
things are made-up Latin brands and numbers, never a language. KEPT: what glows, is glass or is printed already keeps the game's own material."""
from bunker.stuff import braid, card, cloth, concrete, dark, duct, paint, paper, plastic, rubber, steel, timber, tins

KEPT = ("Amber", "Screen", "Glow", "Glass", "Print", "Marks", "Oil", "Soot", "Leak")

CREAM, OLIVE, MILITARY, OXIDE, GREY = (0.715, 0.695, 0.625), (0.365, 0.360, 0.285), (0.290, 0.345, 0.295), (0.400, 0.215, 0.150), (0.400, 0.420, 0.425)
PLY, PLY_DARK, PLANK, PLANK_DARK = (0.640, 0.530, 0.380), (0.410, 0.305, 0.200), (0.520, 0.420, 0.305), (0.280, 0.205, 0.140)


def of(make, *a, **k):
    return lambda name: make(name, *a, **k)


def housing(t):
    """What is stuck on the old machines' sides."""
    t.label("tag2", (0.090, 0.0335), (-0.075, 0.045), faces=(3,), which=1, a=0.0, b=0.45, corner=(1, -1))
    t.label("korva", (0.070, 0.0130), (0.060, -0.030), faces=(3,), which=2, a=0.35, b=1.0, corner=(-1, 1), up=0.0, much=0.8)


COMMON = {
    "Plywood": of(timber, PLY, PLY_DARK, ply=True), "Wood": of(timber, PLANK, PLANK_DARK),
    "Galv": of(steel, (0.600, 0.615, 0.620), rough=0.46, rust=0.22, spangle=0.8, tarnish=0.35, metal=0.65),
    "Metal": of(paint, ((0.62, (0.335, 0.345, 0.340)), (0.38, (0.250, 0.255, 0.260))), rough=0.44, rust=0.40, chips=0.6),
    "Composite": of(plastic, CREAM, screws=True, more=housing),
    "Graphite": of(plastic, (0.165, 0.165, 0.170), sun=0.0, edge=0.5, lines=0.5, rough=0.52),
    "Dark": of(dark), "Concrete": of(concrete), "Brick": of(concrete, (0.430, 0.255, 0.190)),
    "Rubber": of(rubber),
    "Rust": of(paint, OXIDE, rust=0.85, chips=0.8, rough=0.62, edge=1.0),
    "Enamel": of(paint, (0.740, 0.720, 0.640), rough=0.30, chips=0.5, rust=0.35, primer=(0.10, 0.11, 0.13), under=(0.20, 0.20, 0.21)),
    "Copper": of(steel, (0.700, 0.420, 0.270), rough=0.36, rust=0.0, tarnish=0.7),
    "Canvas": of(cloth, OLIVE, weave=120), "Fabric": of(cloth, (0.345, 0.350, 0.305)),
    "Leather": of(cloth, (0.270, 0.180, 0.115), weave=40, rough=0.60, deep=0.0008),
    "Tape": of(duct), "Paper": of(paper), "Box": of(card), "Rope": of(cloth, (0.520, 0.430, 0.285), weave=90),
    "Cans": of(tins, ((0.50, 0.14, 0.10), (0.20, 0.32, 0.22), (0.62, 0.45, 0.16), (0.18, 0.27, 0.38))), "Tins": of(tins, ((0.62, 0.45, 0.16), (0.47, 0.16, 0.12), (0.25, 0.36, 0.30))),
    "Jars": of(plastic, ((0.5, (0.300, 0.215, 0.120)), (0.5, (0.340, 0.330, 0.200))), rough=0.14, sun=0.0, lines=0.2, grain=0.0),
    "Bag": of(cloth, (0.480, 0.420, 0.300), weave=100), "Body": of(paint, MILITARY, rust=0.4), "AccentHandle": of(steel, (0.55, 0.55, 0.54)), "Accent": of(steel, (0.55, 0.55, 0.54)),
}

BIG, MID, SMALL = 2048, 1024, 512
# the cables between the machines: mostly black, some whatever was found (a chair's castors and a tyre's lugs are not)
CABLED = ("ai_", "ops_", "rig_", "reactor_", "diesel", "dispenser")
CABLES = of(rubber, ((0.70, (0.115, 0.115, 0.118)), (0.14, (0.300, 0.300, 0.290)), (0.08, (0.345, 0.150, 0.115)), (0.08, (0.430, 0.330, 0.165))))


def recipes(name, look):
    """The model's table: part → its material."""
    return {**COMMON, **({"Rubber": CABLES} if name.startswith(CABLED) else {}), **look.get("parts", {})}


def pieces():
    """model → size: its sheet's; parts: what differs from the common table; texel: a part's share of the sheet; round: seen from every side (the others stand against a wall)."""
    return {
        "ai_cabinet": dict(size=BIG), "ai_core": dict(size=BIG), "ai_monitors": dict(size=BIG), "ai_rack": dict(size=BIG, parts={"Composite": of(plastic, CREAM, screws=True)}), "ai_tape": dict(size=BIG),
        "ai_camera": dict(size=SMALL), "ai_speaker": dict(size=SMALL), "ai_tray": dict(size=MID),
        "bunk": dict(size=BIG), "bunk_curtain": dict(size=MID), "cot": dict(round=True, size=MID),
        "crates": dict(round=True, size=BIG, parts={"Wood": of(timber, PLANK, PLANK_DARK, paint_=((0.320, 0.335, 0.250), 0.82, 0.155), screws=True)}),
        "crew_bed": dict(round=True, size=BIG, parts={"Metal": of(paint, (0.300, 0.360, 0.320), chips=0.8, rust=0.45), "Canvas": of(cloth, (0.560, 0.530, 0.450), weave=130, stripe=((0.290, 0.340, 0.400), 0.012, 0.085, 1))}),
        "crew_bedding": dict(round=True, size=MID, parts={"Fabric": of(cloth, (0.315, 0.335, 0.300), weave=90, stripe=((0.580, 0.560, 0.480), 0.030, 0.62, 0)), "Canvas": of(cloth, (0.660, 0.640, 0.580), weave=170)}),
        "crew_bedding_folded": dict(round=True, size=SMALL, parts={"Fabric": of(cloth, (0.315, 0.335, 0.300), weave=90), "Canvas": of(cloth, (0.660, 0.640, 0.580), weave=170)}),
        "diesel": dict(round=True, size=BIG, parts={"Enamel": of(paint, MILITARY, chips=0.9, rust=0.45, rough=0.40)}),
        "diesel_covered": dict(round=True, size=BIG, parts={"Enamel": of(paint, MILITARY, chips=0.9, rust=0.45, rough=0.40)}),
        "dispenser": dict(size=BIG), "dispenser_coffee": dict(size=MID), "dispenser_down": dict(size=BIG), "dispenser_press": dict(size=MID), "dispenser_tester": dict(size=MID),
        "heater": dict(round=True, size=MID),
        "jerrycans": dict(round=True, size=BIG, parts={"Rust": of(paint, ((0.45, (0.330, 0.355, 0.235)), (0.35, OXIDE), (0.20, (0.300, 0.330, 0.345))), rust=0.55, chips=0.9), "Metal": of(paint, ((0.5, (0.330, 0.355, 0.235)), (0.5, (0.28, 0.29, 0.29))), rust=0.5, chips=0.9)}),
        "kitchen": dict(size=BIG), "lamp": dict(round=True, size=SMALL, parts={"Enamel": of(paint, (0.300, 0.365, 0.320), rough=0.32, chips=0.6, rust=0.3)}),
        "locker": dict(size=BIG, parts={"Body": of(paint, (0.365, 0.430, 0.400), rust=0.45, chips=0.7)}),
        "long_table": dict(round=True, size=BIG, parts={"Wood": of(timber, (0.520, 0.390, 0.255), PLANK_DARK, varnish=0.5, screws=True)}),
        "ops_board": dict(size=BIG, parts={"Plywood": of(timber, (0.620, 0.470, 0.290), (0.470, 0.330, 0.190), ply=True)}),
        "ops_console": dict(size=BIG), "ops_map_table": dict(round=True, size=BIG), "ops_monitor_rack": dict(size=BIG), "ops_screens": dict(size=BIG),
        "reactor_cooling": dict(size=BIG), "reactor_frame": dict(round=True, size=BIG, parts={"Enamel": of(paint, (0.335, 0.390, 0.365), chips=0.8, rust=0.45)}), "reactor_hood": dict(size=BIG),
        "rig_bare": dict(size=BIG), "rig_bench": dict(size=BIG), "rig_dock": dict(size=BIG), "rig_keyboard": dict(size=BIG), "rig_radio": dict(size=BIG), "rig_seat": dict(round=True, size=BIG),
        "rug": dict(round=True, size=BIG, parts={"Fabric": of(braid, ((0.400, 0.205, 0.160), (0.285, 0.325, 0.360), (0.560, 0.485, 0.345), (0.330, 0.345, 0.275), (0.225, 0.200, 0.185), (0.470, 0.440, 0.390)))}),
        "seat_car": dict(round=True, size=MID, parts={"Fabric": of(cloth, (0.255, 0.265, 0.280), weave=160), "Leather": of(cloth, (0.400, 0.350, 0.270), weave=40, rough=0.50, deep=0.0006)}),
        "seat_sofa": dict(round=True, size=BIG, parts={"Fabric": of(cloth, (0.395, 0.270, 0.170), weave=100)}), "seat_tyres": dict(round=True, size=MID),
        "stove": dict(size=BIG), "supply_shelf": dict(size=BIG), "tv_crate": dict(round=True, size=MID), "wall_shelf": dict(size=MID), "workbench": dict(size=BIG),
    }
