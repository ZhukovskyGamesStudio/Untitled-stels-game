"""The hospital's clinical laboratory modelled as the things it is made of (skill designed-model): the floor-standing
automated blood analyser with its sample racks of coloured-cap tubes (blood_analyser), the wall reagent shelving with its
rows of bottles and vials over a closed chemical cabinet (reagent_shelf), the double-sided lab island with its reagent
spine (lab_island), the class II biological safety cabinet on its stand (biosafety_cabinet) and the upright -80 °C sample
freezer whose door opens on shelves of sample boxes (lab_freezer). Off-white powder-coated steel and moulded plastic,
stainless where it is washed down, dark epoxy on the worktop, glass and tinted plastic where one looks in, and the five
cap colours of blood tubes (lavender EDTA, red plain, light-blue citrate, green heparin, gold serum) — the thing that
reads from across the room.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_lab.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=<names, comma-separated> bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity); wall pieces have their back at +Y. Object names are material roles:
Body (the main material), Accent… / Trim… (a part of another real material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces), Eye (a display's glass). The freezer's door opens: BodyDoor1 hinged at Blender +X
(Unity mirrors X, so the latch is at -X), what rides on it is <Role>Door1 (Items.Storage.Follows); behind it a hollow
compartment with three shelves. The reagent shelf's cabinet doors (BodyDoor0/1) and the island's front-side drawers and
door (BodyDrawer{n}, BodyDoor{n}) open too, over hollow carcasses; the analyser's service panels and the island's +Y
side stay shut (Storage moves a piece's parts one way).
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_morgue import crowned_door, frame_ring  # noqa: E402
from hospital_ward import bent, export  # noqa: E402
from rooms2_work import prism, rod  # noqa: E402

DEG = math.pi / 180
# the five blood-tube cap colours (EDTA lavender, plain red, citrate light blue, heparin green, serum gold) — each its own
# part, so each gets its own colour (PartSurfaces)
CAPS = ("AccentCapPurple", "AccentCapRed", "AccentCapBlue", "AccentCapGreen", "AccentCapYellow")


def parts(*names):
    return {k: [] for k in names}


def add(P, name, *bms):
    P.setdefault(name, []).extend(bms)


# --------------------------------------------------------------------------- small things shared by the pieces

def capped(P, x, y, z0, r, h, cap, body="AccentTube", cap_h=None, seg=6, cap_seg=6):
    """A tube or vial standing at (x, y) from z0, h tall, radius r, under a screw / push cap of the given part (a little
    wider, its skirt 35 % down over the tube's top: overlap by volume)."""
    add(P, body, s.rcyl(r, h, (x, y, z0 + h / 2), seg=seg, r=0.0, bevel_seg=1))
    ch = cap_h or r * 1.7
    add(P, cap, s.rcyl(r * 1.25, ch, (x, y, z0 + h + ch * 0.5 - ch * 0.35), seg=cap_seg, r=0.0, bevel_seg=1))


def cap_order(rng, n, main):
    """Cap colours along a rack: racks are sorted by tube type, so mostly one colour, now and then another."""
    return [main if rng.random() < 0.7 else rng.choice(CAPS) for _ in range(n)]


def bench_rack(P, rng, x, y, z, nx, ny, pitch=0.026, main=None, rack="AccentRack", tube_h=0.1, r=0.0065):
    """A two-tier tube rack on a bench (a moulded top plate with holes, a bottom plate, two end walls) with nx x ny
    capped tubes; the tubes stand on the bottom plate and pass through the top one. Bottom of the rack at z."""
    w, d = nx * pitch + 0.02, ny * pitch + 0.014
    add(P, rack, s.rbox((w, d, 0.008), (x, y, z + 0.004), r=0.0),
        s.rbox((w - 0.004, d - 0.003, 0.008), (x, y, z + 0.056), r=0.0),
        *[s.rbox((0.007, d - 0.008, 0.062), (x + sx * (w / 2 - 0.006), y, z + 0.03), r=0.0) for sx in (-1, 1)])
    main = main or rng.choice(CAPS)
    for j in range(ny):
        cols = cap_order(rng, nx, main)
        for i in range(nx):
            capped(P, x - (nx - 1) * pitch / 2 + i * pitch, y - (ny - 1) * pitch / 2 + j * pitch, z + 0.006, r, tube_h,
                   cols[i])


def vial_rack(P, rng, x, y, z, nx, ny, pitch=0.028, main=None, rack="AccentRack", vial="AccentVial"):
    """A block rack of small screw-cap vials (2–4 ml): a moulded block 5 cm tall, the vials standing in it 2.5 cm proud
    under their coloured caps. Bottom at z."""
    w, d = nx * pitch + 0.012, ny * pitch + 0.012
    add(P, rack, s.rbox((w, d, 0.05), (x, y, z + 0.025), r=0.004, seg=1))
    main = main or rng.choice(CAPS)
    for j in range(ny):
        cols = cap_order(rng, nx, main)
        for i in range(nx):
            capped(P, x - (nx - 1) * pitch / 2 + i * pitch, y - (ny - 1) * pitch / 2 + j * pitch, z + 0.03, 0.0075, 0.045,
                   cols[i], body=vial, cap_h=0.014)


def reagent_bottle(P, kind, x, y, z, rad, h, seg=8):
    """A reagent bottle on a shelf (its bottom 2 mm into it): amber Duran glass with a blue screw cap, clear glass with a
    blue cap, white HDPE with its own white cap, or a brown chemical bottle with a red cap."""
    zb = z - 0.002
    if kind == "jar":                                    # a squat wide-neck jar with a broad white lid
        add(P, "AccentAmber", s.lathe([(0, 0), (rad, 0), (rad, h * 0.8), (rad * 0.86, h * 0.86), (0, h * 0.86)], seg=seg,
                                      loc=(x, y, zb)))
        add(P, "AccentPlastic", s.rcyl(rad * 0.9, h * 0.2, (x, y, zb + h * 0.9), seg=seg, r=0.0, bevel_seg=1))
        return
    body = s.lathe([(0, 0), (rad, 0), (rad, h * 0.68), (rad * 0.8, h * 0.8), (rad * 0.42, h * 0.88), (rad * 0.4, h * 0.93),
                    (0, h * 0.93)], seg=seg, loc=(x, y, zb))
    cap = s.rcyl(rad * 0.48, h * 0.11, (x, y, zb + h * 0.95), seg=seg, r=0.0, bevel_seg=1)
    role, cap_role = {"amber": ("AccentAmber", "AccentCapBlue"), "clear": ("AccentGlass", "AccentCapBlue"),
                      "white": ("AccentPlastic", "AccentPlastic"), "brown": ("AccentAmber", "AccentCapRed")}[kind]
    add(P, role, body)
    add(P, cap_role, cap)


def carton(P, x, y, z, w, d, h, role="AccentBox", band=None):
    """A box of consumables (gloves, tips, slides) standing on a shelf, a coloured band printed across its front."""
    add(P, role, s.rbox((w, d, h), (x, y, z + h / 2 - 0.002), r=0.0))
    if band:
        add(P, band, s.rbox((w * 0.72, 0.003, h * 0.3), (x, y - d / 2 - 0.0003, z + h * 0.55), r=0.001, seg=1))


def pull(x, z, y_face, out=-1, length=0.16, vertical=False, r=0.0055, stand=0.026):
    """A steel bow pull on two posts standing `stand` off a face at y_face that looks along `out` (-1: -Y, 1: +Y)."""
    y_bar = y_face + out * stand
    bms = [s.rcyl(r, length, (x, y_bar, z), axis="Z" if vertical else "X", seg=6, r=0.0, bevel_seg=1)]
    ends = [(x, z + d * (length / 2 - 0.014)) for d in (-1, 1)] if vertical else \
        [(x + d * (length / 2 - 0.014), z) for d in (-1, 1)]
    bms += [s.rbox((r * 1.6, stand + 0.003, r * 1.6), (ex, y_face + out * (stand / 2 - 0.0015), ez), r=0.0)
            for ex, ez in ends]
    return bms


def flask(P, x, y, z, rb=0.05, h=0.16, level=0.38, liquid="AccentLiquid", seg=10):
    """An Erlenmeyer flask: a conical glass body on a flat base, a narrow neck with a rolled rim; the liquid in it is
    its own part (the lower body, a little inside the glass at the water line)."""
    zl = h * level

    def rad(zz):                                   # the cone's radius at height zz (base to the neck at 0.78 h)
        return rb + (rb * 0.3 - rb) * min(1.0, zz / (h * 0.78))

    add(P, liquid, s.lathe([(0.0, 0.0), (rb, 0.0), (rb, 0.006), (rad(zl), zl), (0.0, zl)], seg=seg, loc=(x, y, z - 0.002)))
    add(P, "AccentGlass", s.lathe([(0.0, zl - 0.004), (rad(zl - 0.004) + 0.0015, zl - 0.004), (rb * 0.3 + 0.0012, h * 0.78),
                                   (rb * 0.3, h * 0.95), (rb * 0.37, h * 0.97), (rb * 0.37, h), (0.0, h)], seg=seg,
                                  loc=(x, y, z - 0.002)))


def centrifuge(P, cx, cy, top, face=-1):
    """A benchtop centrifuge (the clinic bench's): a rounded drum, a dark domed lid, a fascia leaning back with its
    display and two knobs, turned to face `face` (-1: -Y, 1: +Y)."""
    from mathutils import Vector
    add(P, "AccentDevice", s.loft([(0.0, 0.155, 0.175, 4.5), (0.1, 0.16, 0.18, 4.5), (0.15, 0.155, 0.175, 4.5)], seg=14,
                                  round_caps=0.02, loc=(cx, cy, top - 0.002)))
    add(P, "AccentDark", s.loft([(0.0, 0.15, 0.17, 4.0), (0.025, 0.148, 0.168, 4.0), (0.045, 0.11, 0.125, 3.0),
                                 (0.052, 0.0, 0.0)], seg=14, loc=(cx, cy - face * 0.005, top + 0.14)))
    c, sn = math.cos(28 * DEG), math.sin(28 * DEG)
    tilt = 28 * DEG * face                              # the fascia leans back, away from the side it faces
    fc = Vector((cx, cy + face * 0.17, top + 0.065))
    n = Vector((0, face * c, sn))                       # the fascia's normal
    u = Vector((0, -face * sn, c))                      # up along the fascia
    add(P, "AccentDark", s.rbox((0.3, 0.06, 0.1), fc, r=0.012, seg=2, rot=(tilt, 0, 0)))
    add(P, "Eye", s.rbox((0.12, 0.006, 0.042), fc + n * 0.031 + u * 0.01 + Vector((0.06 * face, 0, 0)), r=0.002, seg=1,
                         rot=(tilt, 0, 0)))
    add(P, "AccentDevice", *[s.rcyl(0.014, 0.012, fc + n * 0.034 + u * 0.005 + Vector((-face * (0.07 + k * 0.04), 0, 0)),
                                    axis="Y", seg=8, r=0.003, bevel_seg=1, rot=(tilt, 0, 0)) for k in (0, 1)])


# --------------------------------------------------------------------------- the blood analyser

def model_blood_analyser():
    """Floor-standing automated clinical analyser (a haematology / chemistry line module) 1.40 x 0.80 x 1.25 against a
    wall, its touchscreen on an arm at 1.5 m.

    The real thing (a Sysmex XN / Roche cobas floor unit): a desk-high cabinet of off-white powder-coated steel with
    big radiused vertical corners, its front three hinged service panels (reagent and waste bays) with 8 mm shadow gaps
    and finger-pull recesses, standing on a recessed dark kick plinth. Its top is the instrument: at the front-left the
    sampler — a moulded grey tray sticking out over the front on which racks of ten blood tubes queue, every tube
    under a coloured cap (lavender EDTA mostly, red, light-blue, green, gold); behind it the barcode reader's housing;
    at the right the work area (the reagent carousel and the pipetting arms) under a big tinted smoked-plastic lid
    whose front slopes up and back to a tall rear housing (the fluidics, the power, a row of status lamps on its face)
    across the back. From the rear housing a pole and an arm carry the operator's touchscreen at eye level, turned to
    the front and tilted back. Louvres on the side.

    What reads at 3–5 m: the white block with its big soft corners and the dark plinth, the dark glossy slope of the
    smoked lid, the rows of bright coloured caps on the tray at the front-left (the lab's signature), the screen held
    up on its arm, the dark lines between the panels."""
    rng = random.Random(41)
    P = parts("Body", "AccentKick", "AccentGrip", "AccentShelf", "AccentRack", "AccentTube", *CAPS, "AccentLid",
              "AccentLidHandle", "AccentGrille", "AccentIndicator", "TrimArm", "AccentScreen", "Eye")
    W = 1.40
    yf, yb = -0.28, 0.40                                  # the cabinet's front and back
    # ---- the cabinet: radiused vertical corners, its top the instrument deck at 0.80 (the instrument over it ~0.45)
    zd = 0.80
    cab = s.rbox((W, yb - yf, zd - 0.10), (0, (yf + yb) / 2, (0.10 + zd) / 2), r=0.045, seg=3, vertical_only=True)
    s.bevel_edges(cab, 0.012, seg=2, angle=60)
    add(P, "Body", cab)
    add(P, "AccentKick", s.rbox((W - 0.08, 0.6, 0.106), (0, 0.07, 0.053), r=0.006, seg=1))
    # the service panels, unequal (the reagent bay, the main bay, the waste bay with its louvre), 8 mm apart, 2.6 cm
    # proud (the shadow gaps show the cabinet face behind them); a finger-pull slot at each one's top
    widths = (0.38, 0.52, W - 0.06 - 0.016 - 0.38 - 0.52)
    x = -(W - 0.06) / 2
    panels = []
    for k, pw in enumerate(widths):
        xc = x + pw / 2
        panels.append((xc, pw))
        add(P, "Body", s.rbox((pw, 0.028, zd - 0.17), (xc, yf - 0.008, (0.13 + zd - 0.04) / 2), r=0.012, seg=2))
        add(P, "AccentGrip", s.rbox((min(0.16, pw - 0.12), 0.012, 0.022), (xc, yf - 0.022, zd - 0.085), r=0.005, seg=1))
        x += pw + 0.008
    xc, pw = panels[2]
    add(P, "AccentGrille", *s.grille((xc, yf - 0.022, 0.3), pw - 0.12, 0.16, n=4, bar=0.012, proud=0.008, axis="-Y",
                                     frame=0.012))
    # a status strip along the deck's front edge
    add(P, "AccentIndicator", s.rbox((0.5, 0.008, 0.012), (0.3, yf - 0.002, zd - 0.025), r=0.003, seg=1))
    # ---- the sampler at the front-left: a moulded tray 2.5 cm into the deck, sticking out 12 cm over the panels, a lip
    # at its front; on it three rows of two racks, ten tube places each (six tubes in)
    sx0, sx1 = -0.68, -0.07
    sxc = (sx0 + sx1) / 2
    add(P, "AccentShelf", s.rbox((sx1 - sx0, 0.42, 0.035), (sxc, -0.19, zd - 0.0075), r=0.008, seg=2),
        s.rbox((sx1 - sx0 - 0.004, 0.022, 0.05), (sxc, -0.392, zd + 0.005), r=0.008, seg=2))
    deck = zd + 0.01
    for row, y in enumerate((-0.33, -0.235, -0.14)):
        for x in (sxc - 0.15, sxc + 0.15):
            add(P, "AccentRack", s.rbox((0.27, 0.036, 0.07), (x, y, deck + 0.033), r=0.005, seg=1))
            main = CAPS[(row * 2 + (x > sxc)) % 5] if rng.random() < 0.6 else "AccentCapPurple"
            cols = cap_order(rng, 6, main)
            for i in range(6):
                capped(P, x - 0.1 + i * 0.04, y, deck + 0.01, 0.0085, 0.12, cols[i], cap_h=0.022)
    # the barcode reader's housing behind the racks (a hood over the lane)
    add(P, "Body", s.rbox((sx1 - sx0 - 0.03, 0.2, 0.2), (sxc, 0.08, zd + 0.09), r=0.03, seg=2))
    add(P, "AccentGrille", s.rbox((0.28, 0.01, 0.04), (sxc, -0.022, zd + 0.11), r=0.004, seg=1))   # the reader's window
    # ---- the work area at the right under the big smoked lid: low at the front, sloping up to the rear housing
    lx0, lx1 = -0.04, 0.665
    lid = prism([(-0.292, zd - 0.006), (-0.292, zd + 0.1), (-0.1, zd + 0.4), (0.2, zd + 0.4), (0.2, zd - 0.006)], "X",
                lx0, lx1)
    s.bevel_edges(lid, 0.012, seg=2, angle=30)
    add(P, "AccentLid", lid)
    add(P, "AccentLidHandle", s.rbox((0.42, 0.03, 0.026), ((lx0 + lx1) / 2, -0.298, zd + 0.05), r=0.01, seg=2),
        s.rbox((lx1 - lx0 - 0.03, 0.02, 0.022), ((lx0 + lx1) / 2, 0.16, zd + 0.405), r=0.008, seg=1))   # the hinge
    # ---- the rear housing across the back, the status lamps on its face over the lid, louvres on the side
    zh = zd + 0.46
    add(P, "Body", s.rbox((W, 0.235, zh - zd + 0.02), (0, 0.2825, (zd - 0.02 + zh) / 2), r=0.04, seg=3))
    add(P, "AccentIndicator", s.rbox((0.34, 0.01, 0.014), (0.3, 0.163, zh - 0.035), r=0.003, seg=1))
    add(P, "AccentGrille", *s.grille((W / 2, 0.06, 0.5), 0.36, 0.2, n=4, bar=0.012, proud=0.01, axis="X", frame=0.014))
    # ---- the touchscreen: a pole from the rear housing, an arm forward over the sampler, the screen tilted back 15°
    px, py = -0.42, 0.30
    add(P, "TrimArm", s.rcyl(0.045, 0.02, (px, py, zh - 0.002), seg=14, r=0.004, bevel_seg=1),
        rod((px, py, zh - 0.01), (px, py, 1.45), 0.02, seg=10))
    from mathutils import Vector
    tilt = -15 * DEG
    n = Vector((0, -math.cos(15 * DEG), math.sin(15 * DEG)))          # the screen's normal (forward and up)
    sc = Vector((px - 0.04, 0.06, 1.52))
    add(P, "TrimArm", s.rcyl(0.028, 0.05, (px, py, 1.455), seg=12, r=0.006, bevel_seg=1),
        rod((px, py, 1.46), tuple(sc - n * 0.03), 0.016, seg=8))
    add(P, "AccentScreen", s.rbox((0.44, 0.036, 0.32), sc, r=0.014, seg=2, rot=(tilt, 0, 0)),
        s.rbox((0.12, 0.03, 0.1), sc - n * 0.026, r=0.01, seg=1, rot=(tilt, 0, 0)))
    add(P, "Eye", s.rbox((0.39, 0.006, 0.27), sc + n * 0.0175, r=0.003, seg=1, rot=(tilt, 0, 0)))
    # baked only: the panels' screws and badge, the lid's hinge line
    extra = []
    for xc, pw in panels:
        extra += shapebake.rivets([(xc + sx * (pw / 2 - 0.025), yf - 0.0218, z) for sx in (-1, 1) for z in (0.17, zd - 0.06)],
                                  "-Y", r=0.0045, h=0.001)
    extra.append(shapebake.plate((0.16, 0.035), (-0.3, 0.1625, zh - 0.06), "-Y", r=0.004, proud=0.0008))
    shapebake.detail("blood_analyser", extra, waves=0.0002, wavy=("Body",))
    return export("blood_analyser", P)


# --------------------------------------------------------------------------- the reagent shelf

def model_reagent_shelf():
    """Wall reagent shelving 1.20 x 0.42 x 2.00 over a closed chemical cabinet, its back on the wall (+Y).

    The real thing (a lab's reagent rack over a ventilated chemical storage cabinet): a white powder-coated steel
    cabinet 0.88 high on a recessed plinth, two full doors with vertical bow pulls meeting in the middle, a lock and
    the yellow hazard diamond on the door; over it four 30 mm stainless uprights carry three folded steel shelves with
    a raised lip at the front (bottles must not walk off) and a top shelf, a pale perforated back panel between them.
    On the shelves and on the cabinet's top the stock of a clinical lab: amber Duran bottles with blue GL45 caps, clear
    bottles with blue caps, white HDPE wash and reagent bottles, brown chemical bottles with red caps, block racks of
    small screw-cap vials in rows of coloured caps at the front of every shelf, a few boxes of consumables.

    What reads at 3–5 m: the white closed base and the bright stainless frame over it, the rows of coloured dots (the
    vial caps) along every shelf's front, the amber and clear bottles behind them, the yellow diamond on the door, the
    lips of the shelves catching the lamp."""
    rng = random.Random(7)
    P = parts("Body", "AccentKick", "AccentHandle", "AccentHazard", "TrimLock", "TrimFrame", "AccentBack", "AccentRack",
              "AccentVial", *CAPS, "AccentAmber", "AccentGlass", "AccentPlastic", "AccentBox")
    W, yf, yb = 1.20, -0.21, 0.21
    zc = 0.88                                            # the cabinet's top
    cf = -0.19                                           # the carcass's front (the doors in front of it)
    # the carcass hollow behind its two doors (Items.Storage: BodyDoor0 left, BodyDoor1 right, opening from the middle),
    # one shelf inside; what is on a door rides on it (<Role>Door{n})
    add(P, "Body", *s.cupboard(-W / 2, W / 2, cf, yb, 0.08, zc, t=0.018, shelves=(0.47,), r=0.004))
    add(P, "AccentKick", s.rbox((W - 0.08, 0.34, 0.086), (0, 0.03, 0.043), r=0.004, seg=1))
    dw = (W - 0.03 - 0.006) / 2
    for k, sd in enumerate((-1, 1)):
        P[f"BodyDoor{k}"] = [s.rbox((dw, 0.024, 0.76), (sd * (dw + 0.006) / 2, yf + 0.011, 0.48), r=0.008, seg=2)]
        P[f"AccentHandleDoor{k}"] = pull(sd * 0.035, 0.66, yf - 0.001, length=0.18, vertical=True, r=0.006)
    add(P, "AccentHazardDoor0", s.rbox((0.13, 0.003, 0.13), (-0.31, yf - 0.0015, 0.64), r=0.005, seg=1, rot=(0, 45 * DEG, 0)))
    add(P, "AccentHazardDoor1", s.rbox((0.16, 0.003, 0.05), (0.31, yf - 0.0015, 0.70), r=0.003, seg=1))   # the 'FLAMMABLE' strip
    add(P, "TrimLockDoor1", s.rcyl(0.011, 0.02, (0.035, yf - 0.01, 0.80), axis="Y", seg=10, r=0.002, bevel_seg=1))
    # ---- the frame: four stainless uprights 1 cm into the cabinet's top, the back panel, three shelves and a top
    for sx in (-1, 1):
        for y in (-0.188, 0.188):
            add(P, "TrimFrame", s.rbox((0.03, 0.03, 2.0 - zc + 0.01), (sx * 0.585, y, (zc - 0.01 + 2.0) / 2), r=0.004, seg=1))
    for sx in (-1, 1):                                    # cross bracing on the sides
        for a, b in ((-0.188, 0.188), (0.188, -0.188)):
            add(P, "TrimFrame", rod((sx * 0.603, a, zc + 0.03), (sx * 0.603, b, 1.955), 0.005, seg=6))
    add(P, "AccentBack", s.rbox((1.144, 0.012, 1.104), (0, 0.192, zc + 0.554), r=0.002, seg=1))
    levels = [zc]
    for z in (1.22, 1.47, 1.73, 1.985):
        add(P, "TrimFrame", s.rbox((1.172, 0.39, 0.02), (0, 0.0, z - 0.01), r=0.004, seg=1),
            s.rbox((1.168, 0.016, 0.045), (0, -0.192, z - 0.006), r=0.005, seg=1))
        levels.append(z)
    # ---- the stock: per level, vial racks along the front, bottles and boxes behind
    plans = [
        # (cabinet top) 2.5 l winchesters, a carton, wide-neck jars, two racks
        [("amber", -0.47, 0.065, 0.3), ("brown", -0.33, 0.06, 0.28), ("box", -0.1, 0.2, 0.12), ("jar", 0.15, 0.055, 0.11),
         ("jar", 0.29, 0.05, 0.1), ("clear", 0.45, 0.05, 0.22), ("rack", -0.3, 5, 2), ("rack", 0.3, 5, 2)],
        [("amber", -0.47, 0.045, 0.19), ("amber", -0.36, 0.045, 0.19), ("clear", -0.24, 0.04, 0.17), ("amber", 0.2, 0.045, 0.19),
         ("brown", 0.32, 0.04, 0.17), ("rack", -0.26, 5, 2), ("rack", 0.12, 5, 2)],
        # (half used up: the right end bare)
        [("box", -0.4, 0.22, 0.1), ("clear", -0.1, 0.045, 0.19), ("jar", 0.3, 0.05, 0.1), ("rack", -0.2, 5, 2)],
        [("brown", -0.45, 0.045, 0.18), ("box", 0.02, 0.2, 0.09), ("amber", 0.3, 0.045, 0.18),
         ("clear", 0.43, 0.04, 0.16), ("rack", -0.3, 5, 2), ("rack", 0.1, 4, 2)],
    ]
    for z, plan in zip(levels, plans):
        for item in plan:
            kind, x = item[0], item[1]
            if kind == "rack":
                vial_rack(P, rng, x, -0.115, z - 0.002, item[2], item[3])
            elif kind == "box":
                carton(P, x, 0.07, z, item[2], 0.15, item[3], band=rng.choice(("AccentCapBlue", "AccentCapGreen")))
            else:
                reagent_bottle(P, kind, x, 0.075 if item[2] > 0.045 else 0.06, z, item[2], item[3])
    # baked only: the perforations of the back panel (a grid of dimples), the hinge screws on the doors
    extra = [shapebake.plate((1.1, 0.006), (0, 0.186, z), "-Y", r=0.002, proud=0.0006)
             for z in [zc + 0.05 + 0.05 * k for k in range(21)]]
    extra += shapebake.rivets([(sd * (W / 2 - 0.04), yf - 0.0012, z) for sd in (-1, 1) for z in (0.16, 0.8)], "-Y",
                              r=0.005, h=0.001)
    shapebake.detail("reagent_shelf", extra, waves=0.0002, wavy=("Body",))
    return export("reagent_shelf", P)


# --------------------------------------------------------------------------- the lab island

def model_lab_island():
    """Lab bench module 1.80 x 1.50, the worktop at 0.92, open reagent shelving over it to 1.98 m: one unit of the rows
    a clinical lab is known by (Furnisher lays them end to end out from a wall, two or three rows side by side; both
    long sides are fronts, the ends square so the next module butts on: one long top, one duct, one run of shelves).

    The real thing (the references of 2026-12-08: an open-plan hospital lab, a research lab's island benches): a
    phenolic-resin worktop 25 mm thick (pale grey there; dark grey in the game since 2026-12-23, the fronts blue: the
    colours are the part rules in SurfacesBuilder) on a light grey powder-coated C-frame (square legs on levelling feet,
    rails under the top, a low rail), white suspended units hung on it each side — a pedestal of three drawers and a
    one-door cupboard, swapped end for end on the other side — a knee space for a stool between them closed by a
    modesty panel down the middle; along the top's middle a service duct with sockets, and two uprights carrying two
    open steel shelves with turned-up lips and a top rail, loaded with what a lab keeps at hand: amber and clear
    reagent bottles, flasks, racks of capped vials, boxes of gloves and tips. On the top a benchtop centrifuge and a
    tube rack on one side, a pipette carousel, a rack and flasks on the other — each side's middle clear for work (the
    loot's place).

    What reads at 3-5 m, and down a row: the light slab over the white units with the dark knee space between them,
    the uprights and the two lipped shelves crowded with glass and coloured caps above it, repeated module after module."""
    rng = random.Random(23)
    P = parts("Trim", "AccentFrame", "AccentFoot", "Body", "BodyFront", "TrimPull", "AccentPanel", "AccentDuct", "AccentDevice",
              "AccentShelf", "AccentRack", "AccentTube", "AccentVial", *CAPS, "AccentAmber", "AccentGlass",
              "AccentPlastic", "AccentLiquid", "AccentBox", "AccentDark", "Eye")
    L, D, top = 1.80, 1.50, 0.92
    add(P, "Trim", s.rbox((L - 0.002, D, 0.025), (0, 0, top - 0.0125), r=0.004, seg=1))
    # ---- the C-frame: four square legs on feet at the module's ends, rails along both sides and across, a low rail
    lx, ly = 0.85, 0.68
    for x in (-lx, lx):
        for sy in (-1, 1):
            add(P, "AccentFrame", s.rbox((0.05, 0.05, 0.86), (x, sy * ly, 0.035 + 0.43), r=0.006, seg=1))
            add(P, "AccentFoot", s.rcyl(0.026, 0.04, (x, sy * ly, 0.02), seg=8, r=0.0, bevel_seg=1))
        add(P, "AccentFrame", s.rbox((0.046, 2 * ly - 0.04, 0.05), (x, 0, top - 0.05), r=0.006, seg=1))   # across
    for sy in (-1, 1):
        add(P, "AccentFrame", s.rbox((2 * lx + 0.046, 0.048, 0.06), (0, sy * ly, top - 0.054), r=0.006, seg=1))
        add(P, "AccentFrame", s.rbox((2 * lx - 0.04, 0.044, 0.044), (0, sy * ly, 0.15), r=0.006, seg=1))   # low rail
    add(P, "AccentPanel", s.rbox((2 * lx - 0.04, 0.022, 0.62), (0, 0, top - 0.05 - 0.29), r=0.004, seg=1))   # modesty panel
    # ---- the units hung on the frame: a drawer pedestal and a cupboard each side, swapped end for end on the other;
    # the knee space between them (a stool's place, Furnisher: LabIslandStool)
    # (the front side's units open, Items.Storage: a hollow carcass, the drawers BodyDrawer{n} with their trays, the
    # cupboard's door BodyDoor{n}, a pull riding on its part as TrimPullDrawer{n} / TrimPullDoor{n}; Storage moves a
    # piece's parts one way, so the +Y side's units stay shut: their fronts are one part, BodyFront, so both sides'
    # fronts take the fronts' colour — the part rules "LabIsland/BodyD" and "LabIsland/BodyFront")
    cz0, cz1, fz0, fz1 = 0.22, top - 0.075, 0.226, 0.828
    n = 0
    for sy in (-1, 1):
        fy = sy * 0.685                                   # the fronts' faces
        opens = sy < 0
        for k, (xc, cw) in enumerate(((-0.56, 0.48), (0.57, 0.46))):
            drawers = (k == 0) == (sy < 0)
            xc = xc if sy < 0 else -xc
            if opens:
                add(P, "Body", *s.cupboard(xc - cw / 2, xc + cw / 2, -0.665, -0.065, cz0, cz1, t=0.016, r=0.004))
            else:
                add(P, "Body", s.rbox((cw, 0.6, cz1 - cz0), (xc, sy * 0.365, (cz0 + cz1) / 2), r=0.01, seg=1))
            if drawers:
                z = fz1
                for h in (0.15, 0.2, fz1 - fz0 - 0.35 - 0.008):
                    front = s.rbox((cw - 0.008, 0.022, h), (xc, fy - sy * 0.011, z - h / 2), r=0.004, seg=1)
                    if opens:
                        P[f"BodyDrawer{n}"] = [front] + s.tray(xc - cw / 2 + 0.02, xc + cw / 2 - 0.02, -0.661, -0.09,
                                                                z - h + 0.012, h - 0.03, t=0.01, r=0.0)
                        P[f"TrimPullDrawer{n}"] = pull(xc, z - 0.045, fy, out=sy, length=0.18, r=0.0065)
                        n += 1
                    else:
                        add(P, "BodyFront", front)
                        add(P, "TrimPull", *pull(xc, z - 0.045, fy, out=sy, length=0.18, r=0.0065))
                    z -= h + 0.004
            else:
                front = s.rbox((cw - 0.008, 0.022, fz1 - fz0), (xc, fy - sy * 0.011, (fz0 + fz1) / 2), r=0.004, seg=1)
                hx = xc + (cw / 2 - 0.06) * (1 if (xc > 0) else -1) * -1
                handle = pull(hx, fz1 - 0.14, fy, out=sy, length=0.18, vertical=True, r=0.0065)
                if opens:                                 # (the pull at its -X edge: hinged at +X, Storage's default)
                    P[f"BodyDoor{n}"] = [front]
                    P[f"TrimPullDoor{n}"] = handle
                    n += 1
                else:
                    add(P, "BodyFront", front)
                    add(P, "TrimPull", *handle)
    # ---- the spine: the service duct end to end (sockets on both faces), two uprights, two lipped shelves, the top rail
    add(P, "AccentDuct", s.rbox((L - 0.004, 0.16, 0.12), (0, 0, top - 0.005 + 0.06), r=0.012, seg=2))
    for sy in (-1, 1):
        for x in (-0.5, -0.4, 0.4, 0.5):
            add(P, "AccentDevice", s.rbox((0.07, 0.012, 0.07), (x, sy * 0.082, top + 0.058), r=0.0))
    up_top, shelves = 1.98, (1.30, 1.64)
    for x in (-0.84, 0.84):
        add(P, "AccentFrame", s.rbox((0.04, 0.05, up_top - top + 0.01), (x, 0, (top - 0.01 + up_top) / 2), r=0.006, seg=1))
    add(P, "AccentFrame", s.rbox((1.72, 0.04, 0.035), (0, 0, up_top - 0.02), r=0.006, seg=1))
    sw = 1.644                                            # between the uprights (2 mm into each)
    for z in shelves:
        add(P, "AccentShelf", s.rbox((sw, 0.36, 0.014), (0, 0, z - 0.007), r=0.003, seg=1))
        for sy in (-1, 1):
            add(P, "AccentShelf", s.rbox((sw, 0.012, 0.04), (0, sy * 0.174, z + 0.006), r=0.003, seg=1))   # the lips
    # ---- what stands on the shelves (seen from both sides): bottles, flasks, racks of vials, boxes — packed, as at hand
    def stock(z, plan):
        for kind, x in plan:
            y = rng.choice((-0.08, 0.0, 0.08))
            if kind in ("amber", "clear", "white", "brown"):
                reagent_bottle(P, kind, x, y, z, rng.uniform(0.035, 0.05), rng.uniform(0.13, 0.2))
            elif kind == "flask":
                flask(P, x, y, z, rb=rng.uniform(0.04, 0.055), h=rng.uniform(0.13, 0.18),
                      liquid=rng.choice(("AccentLiquid", "AccentCapGreen", "AccentAmber")))
            elif kind == "vials":
                vial_rack(P, rng, x, 0.0, z - 0.002, 3, 2)
            else:
                carton(P, x, 0.0, z, rng.uniform(0.12, 0.18), 0.2, rng.uniform(0.1, 0.14),
                       band=rng.choice(("AccentCapBlue", "AccentCapGreen", "AccentCapPurple")))
    stock(shelves[0], (("amber", -0.74), ("amber", -0.64), ("clear", -0.53), ("vials", -0.36), ("flask", -0.16),
                       ("white", -0.04), ("box", 0.14), ("amber", 0.32), ("brown", 0.43), ("vials", 0.6), ("clear", 0.75)))
    stock(shelves[1], (("box", -0.7), ("box", -0.53), ("flask", -0.36), ("clear", -0.24), ("amber", -0.13),
                       ("vials", 0.06), ("white", 0.24), ("amber", 0.35), ("flask", 0.5), ("box", 0.7)))
    # ---- on the worktop: the -Y side has the centrifuge and a rack at its ends, the +Y side the pipettes, a rack, flasks
    # (x within +-0.4 on both sides left clear: the loot's strip)
    centrifuge(P, 0.62, -0.42, top, face=-1)
    bench_rack(P, rng, -0.66, -0.4, top - 0.002, 4, 2, main="AccentCapPurple")
    bench_rack(P, rng, 0.56, 0.36, top - 0.002, 3, 2, main="AccentCapYellow")
    flask(P, 0.72, 0.5, top, rb=0.055, h=0.18)
    px, py = -0.64, 0.42
    add(P, "AccentPlastic", s.rcyl(0.085, 0.022, (px, py, top + 0.009), seg=12, r=0.006, bevel_seg=1),
        rod((px, py, top + 0.015), (px, py, top + 0.33), 0.009, seg=6),
        s.rcyl(0.07, 0.014, (px, py, top + 0.30), seg=12, r=0.0, bevel_seg=1))
    for k in range(5):
        a = (90 + 72 * k) * DEG
        x, y = px + 0.068 * math.cos(a), py - 0.068 * math.sin(a)
        add(P, "AccentDevice", s.rcyl(0.012, 0.16, (x, y, top + 0.235), seg=6, r=0.0, bevel_seg=1),
            s.rcyl(0.007, 0.05, (x, y, top + 0.135), seg=6, r=0.0, bevel_seg=1, radius2=0.0045))
        add(P, CAPS[k], s.rcyl(0.008, 0.025, (x, y, top + 0.325), seg=6, r=0.0, bevel_seg=1))
    # baked only: the duct's cover screws
    extra = shapebake.rivets([(x, sy * 0.0805, top + 0.09) for x in (-0.7, -0.2, 0.2, 0.7) for sy in (-1, 1)],
                             "-Y", r=0.004, h=0.001)
    shapebake.detail("lab_island", extra, waves=0.0002, wavy=("Body",))
    return export("lab_island", P)


# --------------------------------------------------------------------------- the biological safety cabinet

def model_biosafety_cabinet():
    """Class II biological safety cabinet 1.30 x 0.80 x 2.10 on its steel stand, its back on the wall (+Y).

    The real thing (a class II A2 microbiological safety cabinet): a white powder-coated steel cabinet on a 0.72 m
    painted stand with levelling feet; the work chamber's stainless liner and its one-piece stainless work tray at
    0.85, a perforated air-intake grille along the front of the tray under a padded armrest; the front opening ~20 cm
    tall under a sliding glass sash that leans back ~7° in aluminium rails, the side walls' front edges following it; a
    lamp behind the fascia lighting the work area; above, the HEPA filter / blower housing with the control panel
    (display, keys, status lamps) on its fascia and the exhaust collar on top. In it a tube rack and a bottle.

    What reads at 3–5 m: the tall white box on its thin dark stand, the big leaning glass front with the lit steel box
    behind it, the dark slot of the open front over the armrest, the fascia with its small dark panel and display,
    the round collar on top."""
    rng = random.Random(5)
    P = parts("Body", "AccentStand", "AccentFoot", "TrimInterior", "TrimTray", "AccentGrille", "AccentArmrest",
              "AccentGlass", "TrimSash", "AccentLamp", "AccentPanel", "Eye", "AccentIndicator", "TrimCollar",
              "AccentRack", "AccentTube", *CAPS, "AccentPlastic")
    W, yf, yb = 1.30, -0.40, 0.40
    zb, zw, zt = 0.72, 0.86, 1.62                          # the cabinet's bottom, the work tray's top, the chamber's top
    slope = 0.10 / 0.80                                    # the front leans back 10 cm over 0.8 m

    def front(z):                                          # the side walls' front edge at height z
        return yf + (z - 0.84) * slope

    # ---- the stand: four square legs on feet, rails at the top and low down
    for sx in (-1, 1):
        for y in (-0.31, 0.33):
            add(P, "AccentStand", s.rbox((0.06, 0.06, zb - 0.03 + 0.01), (sx * 0.58, y, 0.03 + (zb - 0.02) / 2), r=0.006,
                                         seg=1))
            add(P, "AccentFoot", s.rcyl(0.025, 0.035, (sx * 0.58, y, 0.0175), seg=10, r=0.004, bevel_seg=1))
        add(P, "AccentStand", s.rbox((0.046, 0.62, 0.04), (sx * 0.58, 0.01, 0.2), r=0.006, seg=1))
    for y in (-0.31, 0.33):
        add(P, "AccentStand", s.rbox((1.2, 0.044, 0.05), (0, y, zb - 0.03), r=0.006, seg=1),
            s.rbox((1.19, 0.04, 0.04), (0, y, 0.2), r=0.006, seg=1))
    # ---- the cabinet: the base under the tray, the side walls (their front edges lean with the sash), the back, the
    # filter housing on top with a seam under its fascia, the collar
    add(P, "Body", s.rbox((W, yb - yf, 0.135), (0, 0.0, zb + 0.0675), r=0.012, seg=2))
    for sx in (-1, 1):
        wall = prism([(yf + 0.002, 0.84), (yb - 0.002, 0.84), (yb - 0.002, zt + 0.02), (front(zt + 0.02), zt + 0.02)], "X",
                     sx * (W / 2 - 0.058), sx * (W / 2 - 0.002))
        s.bevel_edges(wall, 0.008, seg=2, angle=30)
        add(P, "Body", wall)
    add(P, "Body", s.rbox((W - 0.11, 0.05, zt - 0.84 + 0.02), (0, yb - 0.025, (0.84 + zt + 0.02) / 2), r=0.004, seg=1))
    house = s.rbox((W, yb - yf + 0.0, 1.99 - zt), (0, 0.0, (zt + 1.99) / 2), r=0.02, seg=2)
    s.groove(house, "Z", 1.86, 0.008, 0.004)
    add(P, "Body", house)
    add(P, "TrimCollar", s.rcyl(0.17, 0.02, (0, 0.06, 1.995), seg=20, r=0.004, bevel_seg=1),
        s.rcyl(0.15, 0.12, (0, 0.06, 2.04), seg=20, r=0.006, bevel_seg=1),
        s.rcyl(0.158, 0.02, (0, 0.06, 2.07), seg=20, r=0.004, bevel_seg=1))       # the damper's band
    # ---- the chamber: a stainless liner on the walls and the back, the tray, the intake grille, the armrest, the lamp
    for sx in (-1, 1):
        add(P, "TrimInterior", prism([(front(zw) + 0.012, zw - 0.005), (yb - 0.052, zw - 0.005), (yb - 0.052, zt + 0.005),
                                      (front(zt) + 0.012, zt + 0.005)], "X",
                                     sx * (W / 2 - 0.066), sx * (W / 2 - 0.054)))
    add(P, "TrimInterior", s.rbox((W - 0.124, 0.012, zt - zw + 0.01), (0, yb - 0.054, (zw + zt) / 2), r=0.002, seg=1))
    add(P, "TrimTray", s.rbox((W - 0.13, 0.6, 0.022), (0, 0.04, zw - 0.011), r=0.004, seg=1))
    add(P, "AccentGrille", s.rbox((W - 0.13, 0.085, 0.014), (0, -0.30, zw - 0.009), r=0.003, seg=1))
    add(P, "AccentArmrest", s.rbox((W - 0.1, 0.07, 0.04), (0, yf + 0.005, zw - 0.01), r=0.016, seg=2))
    add(P, "AccentLamp", s.rbox((W - 0.2, 0.09, 0.016), (0, front(zt) + 0.09, zt - 0.004), r=0.004, seg=1))
    # ---- the sash: glass leaning back between the side walls, aluminium rails top and bottom, a pull bar on the bottom one
    z0s, z1s = 1.07, zt + 0.005
    tilt = -math.atan(slope)
    zc = (z0s + z1s) / 2
    yc = front(zc) + 0.018
    length = (z1s - z0s) / math.cos(tilt)
    add(P, "AccentGlass", s.rbox((W - 0.124, 0.008, length), (0, yc, zc), r=0.002, seg=1, rot=(tilt, 0, 0)))
    add(P, "TrimSash", s.rbox((W - 0.118, 0.03, 0.05), (0, front(z0s + 0.02) + 0.014, z0s + 0.02), r=0.008, seg=1,
                              rot=(tilt, 0, 0)),
        s.rbox((W - 0.118, 0.026, 0.03), (0, front(z1s - 0.02) + 0.016, z1s - 0.02), r=0.006, seg=1, rot=(tilt, 0, 0)),
        rod((-0.4, front(z0s + 0.03) - 0.04, z0s + 0.03), (0.4, front(z0s + 0.03) - 0.04, z0s + 0.03), 0.011, seg=10))
    for x in (-0.4, 0.4):
        add(P, "TrimSash", rod((x, front(z0s + 0.03) - 0.002, z0s + 0.03), (x, front(z0s + 0.03) - 0.045, z0s + 0.03),
                               0.008, seg=8))
    # ---- the control panel on the fascia
    add(P, "AccentPanel", s.rbox((0.72, 0.012, 0.14), (0.12, yf - 0.004, 1.74), r=0.01, seg=1))
    add(P, "Eye", s.rbox((0.26, 0.006, 0.075), (-0.06, yf - 0.011, 1.745), r=0.002, seg=1))
    add(P, "AccentIndicator", *[s.rbox((0.02, 0.006, 0.01), (0.3 + 0.04 * k, yf - 0.011, 1.785), r=0.002, seg=1)
                                for k in range(3)])
    # ---- in the chamber: a tube rack and a white bottle on the tray
    bench_rack(P, rng, -0.18, 0.0, zw, 5, 2, main="AccentCapRed")
    reagent_bottle(P, "white", 0.25, 0.08, zw, 0.04, 0.16)
    # baked only: the intake grille's slots, the fascia's keys, the back liner's perforations
    extra = [shapebake.plate((0.008, 0.06), (-0.55 + 0.024 * k, -0.305, zw - 0.005), "Z", r=0.002, proud=0.0008)
             for k in range(46)]
    extra += shapebake.rivets([(0.3 + 0.04 * k, yf - 0.0102, z) for k in range(5) for z in (1.72, 1.75)], "-Y", r=0.01,
                              h=0.0015)
    extra += [shapebake.plate((W - 0.2, 0.005), (0, yb - 0.0601, z), "-Y", r=0.002, proud=0.0006)
              for z in [zw + 0.08 + 0.06 * k for k in range(11)]]
    shapebake.detail("biosafety_cabinet", extra, waves=0.0002, wavy=("Body",))
    return export("biosafety_cabinet", P)


# --------------------------------------------------------------------------- the -80 freezer

def model_lab_freezer():
    """Upright ultra-low-temperature (-80 °C) sample freezer 0.85 x 0.85 x 1.95, its back to the wall (+Y).

    The real thing (a Thermo TSX / Eppendorf CryoCube upright ULT): a heavy white powder-coated cabinet with walls ~9 cm
    thick (vacuum panels and foam), a 9.5 cm insulated outer door with a pressed face and a black silicone gasket
    round its back, hung on two heavy hinges at one side; at the other side the big vertical latch handle — a cast
    base plate with a key lock and a thick grip you pull out, its tongue hooking a strike on the cabinet's side. Over
    the door the control header: a dark panel with the temperature display, keys and the alarm lamp. Low down the
    compressor's grille in a recessed kick panel, the cabinet riding on four castors behind it; a vacuum-release
    port on the side. Inside (here one compartment) stainless shelves with racks of cardboard / plastic cryoboxes,
    lids in colours.

    Sizes: 0.85 wide (with the hinges 0.87), 0.85 deep with the handle; the door 0.17–1.64, the header 1.66–1.95;
    the compartment's floor at 0.18 (the door's bottom + 1 cm: Storage.LootPose stands loot there), shelves at 0.80,
    1.08 and 1.36 (nothing below 0.80: the floor is the loot's).

    What reads at 3–5 m: the tall white block, the big flat door with its dark seal line and the shadow under it, the
    chunky dark handle at its side, the dark header band with the bright display, the dark kick with its grille.

    Moving: BodyDoor1 (hinged at its +X side); riding on it AccentHandleDoor1 (base, grip, tongue), TrimLockDoor1,
    TrimHingeDoor1 (the hinge barrels), AccentGasketDoor1 (the seal on its back)."""
    rng = random.Random(80)
    P = parts("Body", "AccentKick", "AccentGrille", "AccentCastor", "TrimCastor", "AccentPanel", "Eye",
              "AccentIndicator", "TrimLock", "TrimHinge", "TrimPort", "TrimShelf", "AccentBox", *CAPS)
    W = 0.85
    cf, yb = -0.325, 0.425                                # the cabinet's front, its back
    door_face, door_back = -0.425, -0.335
    z0, z1 = 0.17, 1.64                                   # the door
    # ---- the carcass, hollowed: a throat behind the door's opening and the compartment behind it, its floor 1 cm over
    # the door's bottom
    shell = s.rbox((W, yb - cf, 1.95 - 0.13), (0, (cf + yb) / 2, (0.13 + 1.95) / 2), r=0.028, seg=3)
    throat = s.rbox((0.66, 0.1, 1.61 - 0.2), (0, cf + 0.03, (0.2 + 1.61) / 2), r=0.008, seg=1)
    shell = s.boolean(shell, throat, "DIFFERENCE")
    chamber = s.rbox((0.68, 0.62, 1.59 - 0.18), (0, (cf + 0.035 + cf + 0.655) / 2, (0.18 + 1.59) / 2), r=0.0, seg=1)
    shell = s.boolean(shell, chamber, "DIFFERENCE")
    add(P, "Body", shell)
    # the header over the door, flush with its face: the dark control panel, the display, keys (baked), the alarm lamp
    add(P, "Body", s.rbox((W - 0.004, cf - door_face + 0.03, 1.948 - 1.66), (0, (door_face + cf + 0.03) / 2, (1.66 + 1.948) / 2),
                          r=0.024, seg=3))
    add(P, "AccentPanel", s.rbox((0.62, 0.012, 0.22), (-0.06, door_face - 0.004, 1.80), r=0.012, seg=2))
    add(P, "Eye", s.rbox((0.24, 0.006, 0.1), (-0.19, door_face - 0.011, 1.83), r=0.003, seg=1))
    add(P, "AccentIndicator", s.rcyl(0.016, 0.01, (0.17, door_face - 0.012, 1.86), axis="Y", seg=10, r=0.002, bevel_seg=1))
    add(P, "TrimLock", s.rcyl(0.013, 0.016, (0.17, door_face - 0.012, 1.76), axis="Y", seg=10, r=0.003, bevel_seg=1))
    # ---- the kick: castors behind a recessed panel with the compressor's grille
    for sx in (-1, 1):
        for y in (-0.2, 0.33):
            wy = y - math.copysign(0.025, y)              # a 100 mm castor: tyre, fork, swivel stem into the carcass
            add(P, "AccentCastor", s.rcyl(0.05, 0.03, (sx * 0.34, wy, 0.05 * math.cos(math.pi / 10)), axis="X", seg=10, r=0.0, bevel_seg=1))
            add(P, "TrimCastor", s.rbox((0.044, 0.07, 0.03), (sx * 0.34, (wy + y) / 2, 0.112), r=0.0),
                *[s.rbox((0.006, 0.04, 0.07), (sx * 0.34 + d * 0.019, wy, 0.07), r=0.0) for d in (-1, 1)],
                rod((sx * 0.34, y, 0.12), (sx * 0.34, y, 0.14), 0.014, seg=6))
    add(P, "AccentKick", s.rbox((W - 0.05, 0.022, 0.12), (0, cf + 0.03, 0.075), r=0.005, seg=1))
    add(P, "AccentGrille", *s.grille((0, cf + 0.019, 0.075), 0.62, 0.085, n=4, bar=0.01, proud=0.008, axis="-Y",
                                     frame=0.012))
    for sx in (-1, 1):                                    # the condenser's louvres low on both sides
        add(P, "AccentGrille", *s.grille((sx * W / 2, 0.16, 0.36), 0.32, 0.14, n=4, bar=0.01, proud=0.008,
                                         axis="X" if sx > 0 else "-X", frame=0.012))
    add(P, "TrimPort", s.rcyl(0.032, 0.03, (-W / 2 - 0.01, 0.12, 1.35), axis="X", seg=12, r=0.004, bevel_seg=1),
        s.rcyl(0.02, 0.02, (-W / 2 - 0.03, 0.12, 1.35), axis="X", seg=10, r=0.0, bevel_seg=1))
    # ---- the door and what rides on it
    P["BodyDoor1"] = [crowned_door(W - 0.02, door_face, door_back, z0, z1, 0.0, r=0.03, crown=0.005)]
    P["AccentGasketDoor1"] = [frame_ring(-0.39, 0.39, z0 + 0.02, z1 - 0.02, door_back - 0.002, cf - 0.003, 0.03)]
    hx, hz = -0.35, 1.02                                   # the latch's base
    P["AccentHandleDoor1"] = [
        s.rbox((0.09, 0.026, 0.46), (hx, door_face - 0.008, hz), r=0.012, seg=2),
        bent([(hx, door_face - 0.015, hz + 0.19), (hx, door_face - 0.085, hz + 0.16), (hx, door_face - 0.085, hz - 0.14),
              (hx, door_face - 0.015, hz - 0.17)], 0.035, 0.019, n=3),
        s.rbox((0.05, 0.03, 0.05), (-W / 2, door_face + 0.073, hz + 0.1), r=0.006, seg=1)]     # the tongue
    P["TrimLockDoor1"] = [s.rcyl(0.014, 0.018, (hx, door_face - 0.025, hz + 0.205), axis="Y", seg=12, r=0.003, bevel_seg=1)]
    hingex = W / 2 - 0.004
    P["TrimHingeDoor1"] = [rod((hingex, door_face + 0.02, z), (hingex, door_face + 0.02, z + 0.13), 0.017, seg=10)
                           for z in (z0 + 0.12, z1 - 0.25)]
    add(P, "TrimHinge", *[s.rbox((0.014, 0.1, 0.15), (W / 2 + 0.006, cf - 0.025, z + 0.065), r=0.003, seg=1)
                          for z in (z0 + 0.12, z1 - 0.25)])
    add(P, "TrimHinge", s.rbox((0.014, 0.05, 0.07), (-W / 2 - 0.006, cf + 0.005, hz + 0.1), r=0.003, seg=1))   # the strike
    # ---- the shelves (stainless, on side rails) and the cryoboxes on them
    yc0, yc1 = cf + 0.035, cf + 0.655
    for z in (0.80, 1.08, 1.36):
        add(P, "TrimShelf", s.rbox((0.684, 0.58, 0.014), (0, (yc0 + 0.02 + yc1) / 2, z - 0.007), r=0.003, seg=1),
            s.rbox((0.676, 0.016, 0.03), (0, yc0 + 0.03, z - 0.012), r=0.004, seg=1))
        for col in range(4):
            x = -0.24 + col * 0.16
            for y in (yc0 + 0.13, yc0 + 0.31):
                n = rng.choice((1, 2, 2, 3))
                for k in range(n):
                    zb = z + k * 0.054
                    add(P, "AccentBox", s.rbox((0.136, 0.136, 0.044), (x, y, zb + 0.022 - 0.003), r=0.0))
                    add(P, rng.choice(CAPS), s.rbox((0.14, 0.14, 0.012), (x, y, zb + 0.047), r=0.0))
    # baked only: the hinge and strike screws, the door's pressed panel line, the keys on the panel
    extra = shapebake.rivets([(-0.29 + 0.045 * k, door_face - 0.0101, z) for k in range(5) for z in (1.725, 1.755)], "-Y",
                             r=0.01, h=0.0015)
    extra += [shapebake.plate((W - 0.12, 0.012), (0, door_face - 0.005, z), "-Y", r=0.004, proud=0.0007)
              for z in (z0 + 0.06, z1 - 0.06)]
    shapebake.detail("lab_freezer", extra, waves=0.0003, wavy=("BodyDoor",))
    return export("lab_freezer", P)


MODELS = {
    "blood_analyser": model_blood_analyser,
    "reagent_shelf": model_reagent_shelf,
    "lab_island": model_lab_island,
    "biosafety_cabinet": model_biosafety_cabinet,
    "lab_freezer": model_lab_freezer,
}


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = None
    if "--only" in args:
        only = set(args[args.index("--only") + 1].split(","))
    s.clear_scene()
    for name, fn in MODELS.items():
        if only is None or name in only:
            fn()
    print("DONE")
