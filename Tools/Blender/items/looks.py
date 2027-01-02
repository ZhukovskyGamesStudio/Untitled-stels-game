"""What every handled thing is made of: for each id of ItemCatalog its parts (by the longest name that fits) as items/stuff.py materials, the map's size, what is printed on it.

Colours are what one sees (sRGB): the hue a player knows the thing by stays, faded and worn. Lengths are the model's metres: x along the thing, z up. Not here on purpose: the book and
the magazine (printed.py's covers; their meshes are also furniture fillers), the diamond (a cut stone). Parts called Eye… glow in the game and keep their own materials."""
import os

from items.keys import board
from items.stuff import cloth, flesh, fur, glass, mapped, metal, painted, paper, plastic, rubber, sheet, wood

PRINTS = None                                                    # (items/bake.py says where items/prints.py drew them)
LABELS = os.path.abspath(os.path.join("Assets", "_Game", "Art", "Textures", "Covers", "labels.png"))
BOOTS = os.path.abspath(os.path.join("Assets", "_Game", "Art", "Textures", "Humans", "human_base__boots_outfit"))    # (items/tools.py boots)
GLOW = {"EyeLed": (0.3, 1.0, 0.4), "EyeScreen": (0.10, 0.34, 0.42), "EyeSensor": (1.0, 0.2, 0.15), "AccentLens": (0.55, 0.58, 0.60), "Eye": (0.2, 0.7, 0.8)}

BLACK, STEEL, GOLD, BRASS = (0.13, 0.13, 0.135), (0.66, 0.66, 0.65), (0.83, 0.66, 0.34), (0.74, 0.58, 0.32)
FOLDS = (("x", -0.05), ("x", 0.05), ("y", 0.0))                  # (the blueprint was carried folded in six)
FORWARD = 3                                                      # (quarter turns: the picture's head towards +x, as the thing is held)


def ink(name, **how):
    return dict(file=os.path.join(PRINTS, name + ".png"), **how)


def sticker(name, **how):
    return ink(name, sticker=True, rough=how.pop("rough", 0.45), **how)


def keys(name, drawn=None, top=0.0285):
    at, size = board(name)
    return ink("keys_" + (drawn or name), worn=0.06, to="+z", at=(*at, top), size=size, facing=0.9)


def things():
    """id → size: the map's, parts: name → its material, texel: a part's share of the map, keep: parts left as they are, moved: how far the export's middle
    lies from the model script's (x, y), so that the prints are placed by the script's numbers."""
    def of(make, *a, **k):
        return lambda name: make(name, *a, **k)

    steel, dark = of(metal, STEEL), of(metal, (0.40, 0.40, 0.41), rough=0.42, rust=0.35)
    gum, lace = of(rubber), of(cloth, (0.50, 0.41, 0.25), weave=700, stain=0.3)
    tin = of(metal, (0.70, 0.70, 0.68), rough=0.30, rust=0.45, lines=0.7)
    card = of(paper, (0.60, 0.46, 0.30), rough=0.90, creases=0.3)
    label = of(sheet, LABELS)
    t = {
        # ---- tools
        "radio": dict(size=1024, moved=(-0.0178, 0.002), parts=dict(
            Body=of(plastic, (0.235, 0.245, 0.205), rough=0.50, edge=0.9, prints=[
                ink("korva", worn=0.2, to="+z", at=(0.0085, -0.006, 0.036), size=(0.030, 0.0056), turn=FORWARD), sticker("tag0", to="+y", at=(-0.040, 0.031, 0.020), size=(0.040, 0.0149))]),
            Accent=of(rubber, BLACK, prints=[sticker("lcd_radio", to="+z", at=(-0.014, 0, 0.0374), size=(0.0262, 0.0300), turn=FORWARD, rough=0.14, deep=0.0007)]))),
        "keyboard": dict(size=2048, moved=(0, -0.006), texel=dict(Body=0.72), parts=dict(
            Body=of(plastic, (0.60, 0.575, 0.505), rough=0.52, sun=0.55, prints=[
                ink("corva_dark", worn=0.15, to="+z", at=(0.150, 0.0725, 0.0281), size=(0.034, 0.0063)), sticker("mask", to="+z", at=(0.196, 0.0725, 0.0281), size=(0.0122, 0.0122)),
                sticker("tag1", to="-z", at=(0.10, 0.0, 0.003), size=(0.060, 0.0223))]),
            Accent=of(plastic, (0.745, 0.720, 0.640), rough=0.44, sun=0.45, edge=0.35, dirt=0.9, lines=0.3, grain=0.2, prints=[keys("keyboard")]),
            Trim=of(plastic, (0.490, 0.475, 0.435), rough=0.46, sun=0.25, edge=0.35, dirt=0.9, lines=0.3, grain=0.2, prints=[keys("keyboard")]),
            TrimOdd=of(plastic, (0.165, 0.165, 0.17), rough=0.40, edge=0.5, lines=0.3, prints=[keys("keyboard", "odd")]),
            TrimTape=of(cloth, (0.50, 0.515, 0.53), weave=1100, rough=0.40, edge=0.5, stain=0.3, fuzz=0.05, deep=0.0006))),
        "prokeyboard": dict(size=2048, moved=(-0.0495, 0), parts=dict(
            Body=of(painted, (0.185, 0.195, 0.215), rough=0.40, chips=0.35, rust=0.0, dirt=0.6, prints=[sticker("tag2", to="-z", at=(0.05, 0.0, 0.002), size=(0.060, 0.0223))]),
            Accent=of(plastic, (0.275, 0.285, 0.305), rough=0.44, edge=0.5, dirt=0.7, lines=0.3, prints=[keys("prokeyboard")]))),
        "gamekeyboard": dict(size=2048, parts=dict(
            Body=of(plastic, (0.15, 0.15, 0.16), rough=0.42), Accent=of(plastic, (0.245, 0.25, 0.265), rough=0.42, edge=0.5, lines=0.3, prints=[keys("gamekeyboard")]),
            Trim=of(plastic, (0.76, 0.75, 0.73), rough=0.40, edge=0.35, lines=0.3, dirt=0.8, prints=[keys("gamekeyboard", "gamekeyboard_pale")]))),
        "screwdriver": dict(size=1024, parts=dict(
            Body=of(plastic, (0.76, 0.47, 0.10), rough=0.34, edge=0.6, lines=1.3, dirt=1.0, sun=0.25, grain=0.1, prints=[
                sticker("grip", wrap="x", axis=(0, 0.0175), span=(-0.104, -0.044), rough=0.80, sides=False), ink("paint", worn=0.35, to="+z", at=(-0.060, 0, 0.030), size=(0.085, 0.040), rough=0.6, facing=0.1)]),
            Accent=of(metal, STEEL, rough=0.30, rust=0.45, lines=1.3, tarnish=0.5, brushed="x", prints=[ink("burnt", worn=0.0, wrap="x", axis=(0, 0.0175), span=(0.080, 0.116), sides=False, rough=0.5)]))),
        "proscrewdriver": dict(size=1024, parts=dict(
            Body=of(plastic, (0.78, 0.40, 0.11), rough=0.46, dirt=0.8, prints=[ink("korva", worn=0.2, to="-y", at=(-0.020, -0.0228, 0.0249), size=(0.046, 0.0085)),
                                                                               sticker("plate", to="+y", at=(-0.020, 0.0228, 0.0249), size=(0.042, 0.014))]),
            TrimSteel=of(metal, STEEL, rough=0.28, rust=0.15), Trim=of(metal, BRASS, rough=0.34, rust=0.0, tarnish=0.5), Accent=gum)),
        "tablet": dict(size=1024, moved=(0.0017, 0), parts=dict(
            Body=of(rubber, (0.74, 0.50, 0.13), dirt=0.9, cracks=0.25, prints=[sticker("tag1", to="-z", at=(0.0, 0.03, 0.0015), size=(0.070, 0.026))]),
            Accent=of(plastic, (0.155, 0.155, 0.165), rough=0.32, prints=[ink("korva", worn=0.2, to="+z", at=(0, -0.0705, 0.0238), size=(0.030, 0.0056))]))),
        "protablet": dict(size=1024, moved=(0.0113, -0.0011), parts=dict(
            Body=of(rubber, (0.20, 0.205, 0.215), prints=[sticker("tag2", to="-z", at=(0.0, 0.03, 0.0015), size=(0.070, 0.026))]),
            Accent=of(plastic, (0.76, 0.44, 0.13), rough=0.42, prints=[ink("korva", worn=0.2, to="+z", at=(0, -0.0705, 0.0238), size=(0.030, 0.0056))]))),
        "medkit": dict(size=1024, moved=(0, -0.0048), parts=dict(
            Body=of(plastic, (0.585, 0.105, 0.085), rough=0.42, edge=0.9, lines=1.0, prints=[sticker("aid", to="-y", at=(0, -0.1, 0.034), size=(0.118, 0.0307))]),
            Trim=of(plastic, (0.84, 0.82, 0.77), rough=0.42, dirt=0.8, edge=0.4), Accent=of(metal, (0.68, 0.68, 0.67), rust=0.3))),
        "finder": dict(size=1024, moved=(-0.0304, 0), parts=dict(
            Body=of(plastic, (0.285, 0.365, 0.305), rough=0.50, edge=0.9, prints=[sticker("tag2", to="-z", at=(0.0, 0.0, 0.0), size=(0.050, 0.0186), turn=FORWARD, facing=0.3)]),
            Accent=of(metal, (0.60, 0.61, 0.61), rust=0.15, prints=[sticker("dial", to="+z", at=(0.012, 0, 0.0406), size=(0.0252, 0.0252), turn=FORWARD, rough=0.12, deep=0.0004)]))),
        "profinder": dict(size=1024, moved=(0.001, 0), parts=dict(
            Body=of(plastic, (0.545, 0.145, 0.105), rough=0.46, edge=0.9), Accent=of(metal, (0.56, 0.57, 0.58), rust=0.15), Trim=of(plastic, BLACK, rough=0.5),
            TrimLcd=of(plastic, (0.50, 0.55, 0.42), rough=0.16, lines=0.2, prints=[sticker("lcd_finder", to="+z", at=(-0.034, -0.014, 0.0383), size=(0.0265, 0.0325), turn=FORWARD, rough=0.14)]))),
        "flashlight": dict(size=1024, keep=("Eye", "AccentLens"), parts=dict(
            Body=of(painted, (0.165, 0.165, 0.175), rough=0.38, rust=0.0, chips=0.3, prints=[ink("korva", worn=0.2, to="+z", at=(0.022, 0, 0.048), size=(0.040, 0.0074), facing=0.75)]),
            Accent=of(metal, (0.60, 0.61, 0.62), rough=0.32, rust=0.1))),
        "hammer": dict(size=1024, parts=dict(Body=of(wood, (0.60, 0.44, 0.27), (0.36, 0.23, 0.12), dirt=0.9), Accent=dark, Trim=gum)),
        "shovel": dict(size=1024, parts=dict(Body=of(wood, (0.50, 0.36, 0.22), (0.29, 0.18, 0.10), rough=0.62, dirt=0.9), Accent=of(metal, (0.46, 0.46, 0.46), rough=0.42, rust=0.6, lines=1.2))),
        "mop": dict(size=1024, parts=dict(Body=of(painted, (0.22, 0.37, 0.52), chips=0.6, rust=0.35), Accent=of(cloth, (0.62, 0.59, 0.52), weave=420, dirt=1.0, stain=0.8))),
        "gasmask": dict(size=1024, parts=dict(
            BodyStrap=of(rubber, (0.20, 0.205, 0.185)), Body=of(rubber, (0.215, 0.23, 0.185), dirt=0.7, cracks=0.5), AccentFilter=of(painted, (0.335, 0.355, 0.225), chips=0.6, rust=0.35),
            Accent=of(glass, (0.16, 0.22, 0.22), rough=0.10, lines=0.9), Trim=of(metal, (0.42, 0.43, 0.42), rough=0.42, rust=0.25))),
        "stun": dict(size=2048, moved=(0, 0.0065), parts=dict(
            Body=of(painted, (0.285, 0.33, 0.305), chips=0.6, rust=0.3), Accent=gum, AccentSteel=of(metal, (0.58, 0.58, 0.58), rust=0.25),
            AccentCoil=of(metal, (0.74, 0.43, 0.27), rough=0.36, rust=0.0, tarnish=0.6),
            Trim=of(painted, (0.76, 0.58, 0.14), chips=0.7, rust=0.25, prints=[sticker("shock", to="-y", at=(-0.062, -0.1422, 0.061), size=(0.040, 0.040))]))),
        "robosensor": dict(size=1024, parts=dict(
            Body=of(painted, (0.275, 0.285, 0.30), chips=0.4, rust=0.15), Accent=of(plastic, (0.80, 0.79, 0.75), rough=0.26, lines=0.3, edge=0.3, sun=0.3), Trim=of(plastic, (0.76, 0.58, 0.16), rough=0.5))),
        "chessdetector": dict(size=1024, parts=dict(
            Body=of(plastic, (0.185, 0.32, 0.46), rough=0.44, edge=0.9), Trim=of(metal, GOLD, rough=0.34, rust=0.0, tarnish=0.4), Accent=of(rubber, BLACK))),
        "map": dict(size=1024, moved=(0.0015, 0), parts=dict(
            Body=of(paper, (0.72, 0.64, 0.47), stain=0.9, creases=0.35, edge=0.8, prints=[ink("map", to="+z", at=(0, 0, 0.022), size=(0.29, 0.2127), much=0.85)]),
            Accent=of(cloth, (0.42, 0.28, 0.18), weave=900, stain=0.2), Trim=of(plastic, (0.44, 0.09, 0.07), rough=0.30, edge=0.3, lines=0.3, grain=0.0))),
        "blueprint": dict(size=1024, parts=dict(Body=of(paper, (0.205, 0.315, 0.47), creases=0.12, edge=0.9, folds=FOLDS), Accent=of(paper, (0.70, 0.75, 0.78), creases=0.0, stain=0.1, edge=0.0, folds=FOLDS))),
        "reactor": dict(size=1024, parts=dict(
            Body=of(metal, (0.57, 0.58, 0.58), rust=0.2, prints=[sticker("rays", to="+z", at=(0, 0, 0.42), size=(0.08, 0.08))]), Accent=of(metal, BRASS, rough=0.36, rust=0.0, tarnish=0.6), Trim=gum)),
        "key": dict(parts=dict(Body=of(metal, BRASS, rough=0.30, rust=0.0, tarnish=0.5), Accent=of(metal, STEEL, rough=0.28), Trim=of(plastic, (0.60, 0.14, 0.11), rough=0.40))),
        "cagekey": dict(parts=dict(Body=of(metal, (0.34, 0.33, 0.32), rough=0.48, rust=0.6), Accent=of(metal, BRASS, rough=0.32, rust=0.0, tarnish=0.5))),
        # ---- worn
        "boots": dict(size=1024, parts=dict(Body=of(mapped, BOOTS))),
        "jumpboots": dict(size=1024, parts=dict(Body=of(mapped, BOOTS, (0.95, 0.52, 0.42)), TrimSpring=of(metal, (0.64, 0.64, 0.64), rust=0.35, dirt=0.8),
                                                Accent=of(painted, (0.74, 0.55, 0.14), rough=0.45, chips=0.8, rust=0.3, dirt=0.9), AccentRubber=of(rubber, (0.155, 0.15, 0.145), dirt=1.0))),
        "gloves": dict(size=1024, parts=dict(Body=of(cloth, (0.60, 0.51, 0.345), weave=420, dirt=1.0, stain=0.8), Accent=of(cloth, (0.23, 0.315, 0.45), weave=300))),
        "socks": dict(parts=dict(Body=of(cloth, (0.74, 0.72, 0.67), weave=380, dirt=0.9, fuzz=0.6), Accent=of(cloth, (0.215, 0.315, 0.50), weave=380, fuzz=0.6))),
        "beltbag": dict(size=1024, parts=dict(Body=of(cloth, (0.255, 0.335, 0.40), weave=520, rough=0.80), AccentZip=steel, Accent=of(cloth, (0.16, 0.16, 0.165), weave=420, rough=0.72, stain=0.1))),
        # ---- food and the bathroom
        "cans": dict(size=1024, parts=dict(
            Body=of(paper, (0.72, 0.66, 0.52), creases=0.6, stain=0.5, gloss=0.42, prints=[
                ink("can_fruit", wrap="z", axis=(-0.0405, 0), span=(0.0085, 0.1015), within=0.0402, start=0.52),
                ink("can_fish", wrap="y", axis=(0.040, 0.039), span=(0.0415, -0.0415), within=0.0402, flip=True, start=0.30)]), Accent=tin)),
        "tomatoes": dict(parts=dict(Body=label, Accent=tin)),
        "coffee": dict(parts=dict(Body=of(glass, (0.17, 0.095, 0.055), rough=0.12), Trim=label, Accent=of(painted, (0.66, 0.54, 0.27), rough=0.36, chips=0.4, rust=0.2))),
        "espresso": dict(parts=dict(Body=of(paper, (0.82, 0.80, 0.74), creases=0.5, stain=0.9), TrimBand=of(paper, (0.74, 0.58, 0.26), creases=0.2, gloss=0.38),
                                    Trim=of(paper, (0.50, 0.36, 0.235), creases=0.2), Accent=of(plastic, (0.155, 0.15, 0.15), rough=0.38))),
        "applecore": dict(parts=dict(Body=of(flesh, (0.80, 0.70, 0.46), (0.45, 0.28, 0.13), rough=0.55), Trim=of(wood, (0.30, 0.20, 0.12), (0.18, 0.11, 0.06)),
                                     Accent=of(flesh, (0.55, 0.115, 0.085), (0.34, 0.15, 0.07), rough=0.32, spots=0.3))),
        "pills": dict(parts=dict(Body=label, Accent=of(metal, (0.70, 0.71, 0.72), rough=0.28, rust=0.0))),
        "bandage": dict(parts=dict(Body=of(cloth, (0.79, 0.76, 0.69), weave=620, deep=0.0012, dirt=0.6, stain=0.5), Accent=of(cloth, (0.56, 0.13, 0.11), weave=620))),
        "toothpaste": dict(moved=(-0.003, 0), parts=dict(Body=of(plastic, (0.83, 0.82, 0.79), rough=0.32, edge=0.3, lines=0.5, grain=0.0, prints=[ink("toothpaste", to="+z", at=(-0.012, 0, 0.02), size=(0.140, 0.035), facing=0.35)]),
                                      Accent=of(plastic, (0.19, 0.345, 0.56), rough=0.38))),
        "soap": dict(parts=dict(Body=of(plastic, (0.80, 0.69, 0.68), rough=0.36, edge=0.15, lines=0.4, grain=0.0, dirt=0.5),
                                Accent=of(paper, (0.27, 0.42, 0.53), creases=0.25, prints=[ink("soap", wrap="x", axis=(0, 0.0166), span=(-0.017, 0.017), start=0.15)]))),
        "toiletpaper": dict(parts=dict(Body=of(paper, (0.82, 0.80, 0.75), rough=0.95, fibre=0.8, creases=0.2, stain=0.35), Accent=card)),
        "matches": dict(parts=dict(Body=label, Trim=of(plastic, (0.50, 0.125, 0.09), rough=0.75, grain=1.0), Accent=of(wood, (0.70, 0.56, 0.37), (0.55, 0.40, 0.24), dirt=0.4))),
        # ---- paper, play, jewels
        "chess": dict(size=1024, parts=dict(Body=of(wood, (0.36, 0.215, 0.13), (0.20, 0.11, 0.065), varnish=0.8), Accent=of(wood, (0.73, 0.62, 0.43), (0.57, 0.44, 0.27), varnish=0.7))),
        "plush": dict(size=1024, parts=dict(Body=of(fur, (0.47, 0.33, 0.21), (0.33, 0.215, 0.13)), Trim=of(glass, (0.10, 0.08, 0.07), rough=0.16), Accent=of(fur, (0.69, 0.585, 0.435), (0.54, 0.43, 0.30)))),
        "necklace": dict(parts=dict(Body=of(metal, GOLD, rough=0.24, rust=0.0, tarnish=0.35), Accent=of(glass, (0.45, 0.05, 0.085), rough=0.06, dirt=0.2))),
        "tape": dict(parts=dict(Body=of(cloth, (0.47, 0.485, 0.50), weave=1100, rough=0.40, edge=0.3, stain=0.15, fuzz=0.05, deep=0.0005), Accent=card)),
        # ---- electronics
        "battery": dict(parts=dict(Body=of(plastic, (0.13, 0.15, 0.17), rough=0.34, edge=0.5, grain=0.0, prints=[
            ink("battery", worn=0.08, wrap="x", axis=(y, 0.017), span=(0.0248, -0.0248), within=0.01465, flip=True, start=s) for y, s in ((0.0145, 0.05), (-0.0145, 0.62))]),
            Accent=of(metal, (0.68, 0.68, 0.67), rust=0.35))),
        "canister": dict(size=1024, moved=(-0.0023, 0.0015), parts=dict(
            Body=of(painted, (0.535, 0.115, 0.085), chips=0.8, rust=0.55, dirt=0.9), Accent=of(rubber, BLACK), Trim=of(painted, (0.68, 0.33, 0.13), rust=0.1, chips=0.3, prints=[
                sticker("hazard", to="-y", at=(0, -0.082, 0.18), size=(0.1202, 0.1202), facing=0.5)]))),
        "ssd": dict(parts=dict(Body=of(painted, (0.20, 0.20, 0.21), rough=0.38, rust=0.0, chips=0.3),
                               Trim=of(plastic, (0.60, 0.16, 0.13), prints=[sticker("ssd", to="+z", at=(0.020, -0.010, 0.0074), size=(0.044, 0.034))]), Accent=of(metal, GOLD, rust=0.0))),
        "cassette": dict(moved=(0, 0.005), parts=dict(Body=of(plastic, (0.155, 0.155, 0.16), rough=0.42), Trim=of(paper, (0.78, 0.73, 0.61), creases=0.2, prints=[ink("cassette", worn=0.05, to="+z", at=(0, 0.006, 0.0129), size=(0.088, 0.040))]),
                                    AccentStripe=of(paper, (0.72, 0.33, 0.16), creases=0.2, gloss=0.45), AccentReel=of(plastic, (0.80, 0.79, 0.76), rough=0.4), Accent=of(glass, (0.15, 0.115, 0.09), rough=0.14))),
        "gamepad": dict(size=1024, parts=dict(Body=of(plastic, (0.215, 0.22, 0.245), rough=0.46, edge=0.9, lines=1.0), Trim=of(plastic, (0.62, 0.20, 0.16), rough=0.38), Accent=of(rubber, (0.125, 0.125, 0.13)))),
        "mouse": dict(size=1024, parts=dict(Body=of(plastic, (0.70, 0.685, 0.63), rough=0.42, sun=0.5, dirt=0.9, edge=0.35), TrimSteel=steel, Trim=gum, Accent=of(plastic, (0.15, 0.15, 0.155), rough=0.5))),
        "circuit": dict(size=1024, parts=dict(
            Body=of(plastic, (0.08, 0.29, 0.165), rough=0.34, grain=0.0, edge=0.3, lines=0.4, prints=[ink("traces", to="+z", at=(0, 0, 0.0016), size=(0.14, 0.07), worn=0.1)]),
            TrimGold=of(metal, GOLD, rust=0.0), Trim=of(metal, (0.66, 0.67, 0.68), rust=0.0), Accent=of(plastic, (0.135, 0.135, 0.14), rough=0.5))),
        "wires": dict(parts=dict(Body=of(plastic, (0.58, 0.13, 0.10), rough=0.42), AccentYellow=of(plastic, (0.76, 0.60, 0.16), rough=0.42), Accent=of(plastic, (0.16, 0.29, 0.56), rough=0.42),
                                 TrimCopper=of(metal, (0.74, 0.43, 0.27), rust=0.0), Trim=of(plastic, BLACK))),
        "chip": dict(parts=dict(Body=of(plastic, (0.13, 0.13, 0.135), rough=0.5), Trim=of(metal, GOLD, rough=0.28, rust=0.0),
                                Accent=of(metal, (0.66, 0.67, 0.68), rough=0.34, rust=0.0, brushed="x", prints=[ink("chip", to="+z", at=(0, 0, 0.006), size=(0.020, 0.020))]))),
        "stethoscope": dict(size=1024, parts=dict(Body=of(rubber, (0.34, 0.105, 0.13), rough=0.50), Trim=gum, Accent=of(metal, (0.70, 0.71, 0.72), rough=0.24, rust=0.1))),
    }
    felt = of(cloth, (0.17, 0.29, 0.19), weave=900, stain=0.1)
    for piece in ("pawn", "knight", "bishop", "rook", "queen", "king"):
        t[piece + "_w"] = dict(parts=dict(Body=of(plastic, (0.77, 0.70, 0.55), rough=0.32, edge=0.3, dirt=0.9, sun=0.35, grain=0.0), Accent=felt))
        t[piece + "_b"] = dict(parts=dict(Body=of(wood, (0.20, 0.165, 0.145), (0.115, 0.09, 0.08), rough=0.45, varnish=0.9, dirt=0.4, edge=0.8), Accent=felt))
    return t
