"""The hospital's pharmacy modelled as the things it is made of (skill designed-model): the straight dispensing counter
(pharmacy_counter) and its bow-fronted retail sister (pharmacy_counter_bow), the white wall shelving packed with
medicine (pharmacy_shelf), the retail wall unit with a dark wood base cabinet under open shelves (pharmacy_shelf_wood),
the double-sided shelf island of an automated pharmacy (pharmacy_gondola), the grey steel stock-room shelving with
cardboard overstock on top (pharmacy_steel_shelf) and the big dispensing work table piled with packs (pharmacy_table).

The references (picked by the user, 2026-12-08): a modern white dispensary — a long white counter of drawer cabinets
under a glossy top with a light strip at its foot, behind it a wall of white open shelving packed with boxes; a retail
pharmacy — a curved counter with a dark wood-veneer front and a cream rounded top, shelving over a dark wood base; a
hospital stock room — grey steel shelf units full of packs, cardboard boxes stacked on top, a big work table with a
speckled white top on grey drawer pedestals, piled with packs; an automated pharmacy — free-standing double-sided white
gondolas with packs on both sides, white counters, a blue accent band.

What a pharmacy is recognised by from 3-5 m: rows and rows of small white cartons, each with a coloured band on its
printed end (blue, red, green, yellow), stacked in columns, never perfectly full — gaps, a pack pulled forward, one
leaning, one turned askew — the pale label strip along every shelf's edge, amber bottles and white tubs among them; the
white laminate carcasses with their dark recessed plinths; the counters' long tops with an overhang and a rounded front.
The packs are plain boxes (no bevel), merged per colour: AccentPackWhite (the white cartons) and the band colours
AccentPackBlue / Red / Green / Yellow (bands on the white ones, and some cartons printed all over in that colour).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_pharmacy.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=<names, comma-separated> bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity); wall pieces have their back at +Y. Object names are material roles:
Body (the main material), Accent… / Trim… (a part of another real material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces). The drawers and doors open (Items.Storage) over hollow carcasses: BodyDrawer{n}
(its front and a tray with a bottom) and BodyDoor{n}, what rides on one named <Role>Drawer{n} / <Role>Door{n}; the
counters' and the work table's drawers face the staff side (+Y: PropOpening.OpensAtBack).
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_lab import pull  # noqa: E402
from hospital_ward import export  # noqa: E402
from rooms2_work import prism, rod  # noqa: E402

DEG = math.pi / 180
# the printed bands of the cartons (and the all-over printed cartons), the tubs' lids
COLOURS = ("AccentPackBlue", "AccentPackRed", "AccentPackGreen", "AccentPackYellow")
STOCK = ("AccentPackWhite", *COLOURS, "AccentBottle", "AccentTub")


def parts(*names):
    return {k: [] for k in names}


def add(P, name, *bms):
    P.setdefault(name, []).extend(bms)


# --------------------------------------------------------------------------- the stock

def pack(P, rng, x, y, z, w, d, h, face=-1, colour=None, white=None, yaw=0.0, roll=0.0, count=1, side=False):
    """A medicine carton w wide, d deep, h tall standing on z at (x, y) (1 mm into what it stands on), its printed end
    looking to `face` (-1: -Y, 1: +Y). A white carton carries a coloured band across its end (half in the face, so it
    overlaps by volume); otherwise the whole carton is printed in the colour. yaw turns it askew, roll leans it sideways
    (its lowest corner stays on z). count > 1: a block of that many identical cartons stacked flat (one box, a band on
    each carton's end — the bands mark the cartons; cheaper than a box per carton); side: the block's cartons stand
    side by side instead."""
    colour = colour or rng.choice(COLOURS)
    white = rng.random() < 0.8 if white is None else white
    lift = 0.5 * (abs(w * math.sin(roll)) + h * math.cos(roll))
    c = (x, y, z + lift - 0.001)
    rot = (0.0, roll, yaw)
    add(P, "AccentPackWhite" if white else colour, s.place(s.rbox((w, d, h), r=0.0), c, rot))
    if white and side:                                     # cartons standing side by side: a band across each
        wp = w / count
        bh = h * rng.uniform(0.18, 0.26)
        bz = rng.uniform(-0.15, 0.25) * h
        for k in range(count):
            band = s.rbox((wp - 0.004, 0.002, bh), (-w / 2 + wp * (k + 0.5), face * (d / 2 + 0.0004), bz), r=0.0)
            add(P, colour, s.place(band, c, rot))
    elif white:
        hp = h / count
        bh = hp * rng.uniform(0.24, 0.34)
        bz = rng.uniform(-0.1, 0.1) * hp
        for k in range(count):
            band = s.rbox((w - 0.004, 0.002, bh), (0.0, face * (d / 2 + 0.0004), -h / 2 + hp * (k + 0.5) + bz), r=0.0)
            add(P, colour, s.place(band, c, rot))


def bottle(P, x, y, z, r, h):
    """An amber medicine bottle (a pharmacy round: straight body, short shoulder, a neck) under a white screw cap."""
    add(P, "AccentBottle", s.lathe([(0.0, 0.0), (r, 0.0), (r, h * 0.72), (r * 0.5, h * 0.85), (0.0, h * 0.85)], seg=8,
                                   loc=(x, y, z - 0.0015)))
    add(P, "AccentTub", s.rcyl(r * 0.56, h * 0.17, (x, y, z - 0.0015 + h * 0.915), seg=8, r=0.0))


def tub(P, rng, x, y, z, r, h):
    """A white HDPE tablet tub (a wide jar) under a coloured snap lid a little wider than it."""
    add(P, "AccentTub", s.rcyl(r, h - 0.012, (x, y, z - 0.001 + (h - 0.012) / 2), seg=10, r=0.0))
    add(P, rng.choice(COLOURS), s.rcyl(r * 1.05, 0.016, (x, y, z - 0.001 + h - 0.01), seg=10, r=0.0))


def stock_row(P, rng, x0, x1, yf, depth, z, hmax, face=-1, fill=1.0, forward=0.008, max_stack=9,
              weights=(0.45, 0.35, 0.1, 0.1), deep=(0.14, 0.3)):
    """A shelf's run of stock from x0 to x1 on the shelf top z, its front line at yf (the shelf's edge; the packs stand
    5-20 mm behind it, now and then one pulled forward to stick up to `forward` metres over it), at most `depth` deep
    and hmax tall: columns of flat cartons stacked end-out (mostly one product per column), runs of upright cartons (the last one leaning into the gap
    after it), little groups of amber bottles, white tubs, and gaps — the stock is never perfectly full. fill < 1 leaves
    more gaps. face: where the row looks (-1: -Y, 1: +Y). weights: how often a column, an upright run, bottles, tubs;
    deep: the range of the columns' depth (a column deeper than a carton is cartons one behind another)."""
    into = -face                                           # from the front edge into the shelf
    x = x0 + rng.uniform(0.003, 0.02)
    while x < x1 - 0.04:
        if rng.random() < 0.05 + 0.25 * (1.0 - fill):     # a gap
            x += rng.uniform(0.03, 0.1)
            continue
        kind = rng.choices(("column", "upright", "bottles", "tubs"), weights=weights)[0]
        if kind == "upright" and hmax < 0.11:
            kind = "column"
        back = rng.uniform(0.005, 0.02)
        if forward > 0 and rng.random() < 0.1:
            back = -rng.uniform(0.3, 1.0) * forward         # pulled forward over the edge
        if kind == "column":
            w = rng.uniform(0.06, 0.11)
            if x + w > x1:
                break
            h = rng.uniform(0.026, 0.06)
            d = min(depth - 0.02, rng.uniform(*deep))
            top = max(1, min(max_stack, int((hmax - 0.01) / (h + 0.002))))
            n = rng.randint(max(1, int(top * 0.75)), top)
            colour, white = rng.choice(COLOURS), rng.random() < 0.8
            zz, k = z, 0
            askew = n > 1 and rng.random() < 0.1 and x0 + 0.06 < x < x1 - w - 0.06          # the top one put back askew
            b = 0
            while k < n:                                    # blocks of 1-3 cartons, each a little off the one under it
                c = min(n - k - (1 if askew else 0), rng.randint(1, 3)) or 1
                yaw = rng.choice((-1, 1)) * rng.uniform(0.15, 0.4) if askew and k == n - 1 else 0.0
                # every other block 4 mm narrower and 3 mm further back (no two blocks' faces in one plane)
                wk, hk = w - 0.004 * (b % 2) - rng.uniform(0.0, 0.001), c * (h + rng.uniform(-0.0015, 0.0015))
                yy = yf + into * (back + d / 2 + 0.003 * (b % 2) + rng.uniform(0.0, 0.001) + wk / 2 * abs(math.sin(yaw)))
                pack(P, rng, x + w / 2 + rng.uniform(-0.0005, 0.0005), yy, zz, wk, d, hk, face=face, colour=colour,
                     white=white, yaw=yaw, count=c)
                zz += hk - 0.001
                k += c
                b += 1
            x += w + rng.uniform(0.003, 0.012)
        elif kind == "upright":
            m = rng.randint(2, 5)
            w = rng.uniform(0.032, 0.06)
            if x + m * (w + 0.002) > x1:
                break
            hi = min(0.22, hmax * 0.9)
            h = rng.uniform(min(hi, max(0.1, hmax * 0.5)), hi)
            d = min(depth - 0.02, rng.uniform(deep[0] * 0.7, deep[1] * 0.85))
            colour, white = rng.choice(COLOURS), rng.random() < 0.8
            lean = rng.random() < 0.12
            k = 0
            while k < m:                                    # white ones in blocks of 1-3 (the bands part them)
                last = k == m - 1 and lean
                c = 1 if last or not white else min(m - k - (1 if lean else 0), rng.randint(1, 3)) or 1
                roll = rng.uniform(0.12, 0.22) if last else 0.0
                yy = yf + into * (back + d / 2 + rng.uniform(-0.004, 0.004))
                wk = c * w + (c - 1) * 0.002 + rng.uniform(-0.002, 0.002)
                pack(P, rng, x + wk / 2 + (h * math.sin(roll) * 0.5 if last else 0.0), yy, z, wk, d,
                     h + rng.uniform(-0.003, 0.003), face=face, colour=colour, white=white, roll=roll, count=c, side=True)
                x += wk + 0.002
                k += c
            x += rng.uniform(0.004, 0.012) + (h * 0.25 if lean else 0.0)
        elif kind == "bottles":
            k = rng.randint(2, 4)
            r = rng.uniform(0.022, 0.032)
            if x + k * (2 * r + 0.004) > x1:
                break
            h = rng.uniform(0.085, max(0.09, min(0.15, hmax - 0.02)))
            for i in range(k):
                row = i % 2
                bottle(P, x + r + i * (2 * r + 0.004) * 0.8, yf + into * (max(back, 0.006) + r + row * (2 * r + 0.01)), z,
                       r, h * rng.uniform(0.95, 1.0))
            x += k * (2 * r + 0.004) * 0.8 + r + rng.uniform(0.008, 0.02)
        else:
            k = rng.randint(1, 2)
            r = rng.uniform(0.035, 0.05)
            if x + k * (2 * r + 0.006) > x1:
                break
            h = rng.uniform(0.065, max(0.07, min(0.11, hmax - 0.01)))
            for i in range(k):
                tub(P, rng, x + r + i * (2 * r + 0.006), yf + into * (max(back, 0.006) + r + 0.01), z, r, h)
            x += k * (2 * r + 0.006) + rng.uniform(0.006, 0.015)


_heaps = 0


def pile(P, rng, x, y, z, n, w=(0.08, 0.15), d=(0.05, 0.1), h=(0.025, 0.05), spread=0.012, turn=0.35):
    """A heap of cartons put down on a table: n flat cartons one on another, each turned and shifted a little."""
    global _heaps
    _heaps += 1
    zz = z + 0.0004 * (_heaps % 4)                         # (neighbouring heaps' bottoms never in one plane)
    yaw = rng.uniform(-turn, turn)
    for _ in range(n):
        hk = rng.uniform(*h)
        pack(P, rng, x + rng.uniform(-spread, spread), y + rng.uniform(-spread, spread), zz, rng.uniform(*w),
             rng.uniform(*d), hk, face=-1, yaw=yaw)
        step = rng.uniform(0.08, 0.3)                       # each turned off the one under it
        yaw = yaw + step if yaw + step <= turn and (yaw - step < -turn or rng.random() < 0.5) else yaw - step
        zz += hk - 0.001
    return zz


def labels(z_mid, x0, x1, y_face, step=0.15, rng=None):
    """Baked only: the price / product labels on a shelf's label strip (little paper rectangles on its face)."""
    out, x = [], x0 + 0.05
    while x < x1 - 0.04:
        out.append(shapebake.plate((0.05, 0.02), (x, y_face, z_mid), "-Y" if y_face < 0 else "Y", r=0.002,
                                   proud=0.0005))
        x += step * (rng.uniform(0.7, 1.3) if rng else 1.0)
    return out


# --------------------------------------------------------------------------- the counters

def bullnose_top(y0, y1, z0, z1, x0, x1, front=-1, seg=6):
    """A counter top x0..x1, y0..y1, z0..z1 whose front edge (at y0 if front is -1, else at y1) is a half-round
    bullnose, the other edges softly eased."""
    t = z1 - z0
    R = t / 2
    zc = (z0 + z1) / 2
    if front < 0:
        pts = [(y1, z0), (y1, z1), (y0 + R, z1)]
        pts += [(y0 + R - R * math.sin(math.pi * k / seg), zc + R * math.cos(math.pi * k / seg)) for k in range(1, seg)]
        pts += [(y0 + R, z0)]
    else:
        pts = [(y0, z1), (y0, z0), (y1 - R, z0)]
        pts += [(y1 - R + R * math.sin(math.pi * k / seg), zc - R * math.cos(math.pi * k / seg)) for k in range(1, seg)]
        pts += [(y1 - R, z1)]
    return prism(pts, "X", x0, x1, bevel=0.003)


def flip_y(bms):
    """Shapes built facing -Y turned to face +Y (mirrored across y = 0; part() recalculates the normals)."""
    return [s.place(b, scale=(1, -1, 1)) for b in bms]


def drawer_bank(P, n, xa, xb, y_back, y_face, z0, z1, hs, top_gap=0.012, pull_len=0.32, pull_dz=0.045, z_bottom=None, body="Body"):
    """A bank of drawers facing +Y (the staff side): a hollow carcass x xa..xb from y_back to its front edge at
    y_face - 0.018 and z0..z1, the drawers BodyDrawer{n}.. (a 20 mm front at y_face and a tray reaching back) from
    z1 - top_gap down, heights hs (the last None: the rest), a long bar pull on each (AccentHandleDrawer{n}). Returns
    the next free number."""
    add(P, body, *flip_y(s.cupboard(xa, xb, -(y_face - 0.018), -y_back, z0, z1, t=0.018, r=0.003)))
    fx0, fx1 = xa + 0.004, xb - 0.004
    z = z1 - top_gap
    for h in hs:
        h = h or (z - (z_bottom if z_bottom is not None else z0 + 0.017))
        P[f"BodyDrawer{n}"] = [s.rbox((fx1 - fx0, 0.02, h), ((fx0 + fx1) / 2, y_face - 0.01, z - h / 2), r=0.003, seg=1)]
        P[f"BodyDrawer{n}"] += flip_y(s.tray(xa + 0.022, xb - 0.022, -(y_face - 0.022), -(y_back + 0.03), z - h + 0.02,
                                             h - 0.035, t=0.01, r=0.0))
        P[f"AccentHandleDrawer{n}"] = pull((fx0 + fx1) / 2, z - pull_dz, y_face, out=1, length=pull_len, r=0.0055,
                                           stand=0.022)
        z -= h + 0.004
        n += 1
    return n


def staff_side(P, y_back, y_face, rng, top=0.92):
    """The counter's staff side (looking to +Y, face at y_face): two banks of four drawers (long steel bar pulls, 4 mm
    shadow gaps; they open, BodyDrawer0..7) either side of a knee-hole 0.83 wide, an apron fascia over the knee-hole,
    the banks on a recessed dark plinth. The banks reach back to y_back."""
    n = 0
    for sx in (-1, 1):
        xa, xb = sorted((sx * 0.415, sx * 1.174))
        # four drawers, the shallow ones at the top
        n = drawer_bank(P, n, xa, xb, y_back, y_face, 0.095, top + 0.002, (0.135, 0.185, 0.21, None))
    # the apron over the knee-hole, its fascia just behind the drawer fronts
    add(P, "Body", s.rbox((0.836, y_face - 0.006 - y_back, top - 0.775 + 0.002),
                          (0, (y_back + y_face - 0.006) / 2, (0.775 + top + 0.002) / 2), r=0.003, seg=1))


def counter_plinth(y_front, y_back):
    """The recessed dark plinth (U-shaped in plan: across the customer side and under the two drawer banks, the
    knee-hole open to the floor between them), 0.10 tall."""
    return prism([(-1.13, y_front), (1.13, y_front), (1.13, y_back), (0.43, y_back), (0.43, y_front + 0.09),
                  (-0.43, y_front + 0.09), (-0.43, y_back), (-1.13, y_back)], "Z", 0.0, 0.1, bevel=0.003)


def model_pharmacy_counter():
    """Straight dispensing counter 2.40 x 0.75 x 0.95, free-standing: the customer at -Y, the pharmacist at +Y.

    The real thing (a modern hospital / retail dispensary counter): a white laminate (MFC with ABS edging) carcass —
    on the customer side two long flush panels with a 4 mm shadow joint between them, standing on a dark plinth recessed
    6 cm, an LED strip in the recess under the panels washing the floor (here its pale diffuser, not lit); on the staff
    side two pedestals of four drawers that open (the deep ones for boxes, long steel bar pulls) either side of a knee-hole
    with an apron over it; a glossy white compact-laminate top 30 mm thick overhanging 2.5 cm all round, its customer
    edge a half-round bullnose. A short stack of cartons waits at the right end on the staff side.

    What reads at 3-5 m: the long white slab with its bright glossy top and the dark shadow line of the plinth with
    the pale strip in it; from behind, the drawer fronts' dark joints and the long bright pulls, the knee-hole's dark
    gap between the banks.

    Loot: the top at z 0.95, clear for x -1.15..0.70, y -0.35..0.35 (the stack sits at x 0.80..1.05, y 0.12..0.30)."""
    rng = random.Random(31)
    P = parts("Body", "TrimTop", "AccentKick", "AccentStrip", "AccentHandle", *STOCK)
    top = 0.92
    add(P, "TrimTop", bullnose_top(-0.375, 0.375, top, 0.95, -1.2, 1.2, front=-1))
    # ---- customer side: a backing board, two long flush panels in front of it with a 4 mm joint in the middle
    add(P, "Body", s.rbox((2.344, 0.018, top - 0.1 + 0.002), (0, -0.318, (0.1 + top + 0.002) / 2), r=0.002, seg=1))
    pw = (2.354 - 0.004) / 2
    for k in range(2):
        x = -1.177 + pw / 2 + k * (pw + 0.004)
        add(P, "Body", s.rbox((pw, 0.024, top - 0.105 + 0.003), (x, -0.338, (0.105 + top + 0.003) / 2), r=0.002, seg=1))
    # ---- staff side
    staff_side(P, -0.322, 0.345, rng, top)
    # ---- the plinth and the light strip's diffuser along the top of its customer face
    add(P, "AccentKick", counter_plinth(-0.29, 0.29))
    add(P, "AccentStrip", s.rbox((2.2, 0.01, 0.036), (0, -0.2935, 0.079), r=0.002, seg=1))
    # ---- a short stack of cartons at the right end of the staff side
    pile(P, rng, 0.9, 0.22, 0.95, 3, turn=0.2)
    pile(P, rng, 1.0, 0.2, 0.95, 2, turn=0.3)
    extra = []
    shapebake.detail("pharmacy_counter", extra, waves=0.0, wavy=("Body",))
    return export("pharmacy_counter", P)


def bow_y(x, R, y_apex):
    """The bowed front: a circular arc whose apex (x = 0) is at y_apex, radius R, centre behind it at +Y."""
    return y_apex + R - math.sqrt(R * R - x * x)


def model_pharmacy_counter_bow():
    """The same dispensing counter with a bowed customer front (retail pharmacy): 2.40 x 1.00 x 0.95, the bow 0.25 m
    proud at the middle (its ends at y -0.25, the apex at y -0.50), the pharmacist at +Y.

    The real thing (a curved retail pharmacy counter): the staff side the straight counter's — two drawer pedestals
    and a knee-hole — but the customer face is a sweep of dark wood veneer (walnut, the grain running across) bent to
    a 3 m radius and wrapped round both ends, standing on a brushed-steel kick recessed 6 cm and following the bow; over it a cream solid-surface
    (Corian-like) top 30 mm thick, every edge rounded, overhanging the veneer 2.5 cm round the whole bow.

    What reads at 3-5 m: the dark curved front catching a long vertical highlight, the pale rounded top following
    it, the bright steel line at the floor; from behind, the white drawer banks.

    Loot: the top at z 0.95, clear for x -1.15..0.70, y -0.25..0.48 (and the bow in front of it); the stack sits at x
    0.80..1.05, y 0.24..0.44."""
    rng = random.Random(37)
    P = parts("Body", "TrimTop", "AccentVeneer", "AccentKick", "AccentHandle", *STOCK)
    top, y_back = 0.92, 0.5
    R = (1.2 ** 2 + 0.25 ** 2) / (2 * 0.25)              # the arc through the ends and the apex
    n = 24

    def arc(offset, half):
        """The bow pulled in by `offset` (concentric), from x -half to x half."""
        return [(x, bow_y(x, R - offset, -0.5 + offset)) for x in [-half + 2 * half * k / n for k in range(n + 1)]]

    # ---- the top: the bow in plan, the straight back; every edge rounded
    outline = arc(0.0, 1.2) + [(1.2, y_back), (-1.2, y_back)]
    tb = prism(outline, "Z", top, 0.95)
    s.bevel_edges(tb, 0.012, seg=3, angle=60)
    add(P, "TrimTop", tb)
    # ---- the veneer sweep (2.5 cm in under the top), its straight back hidden inside the carcass
    ven = prism(arc(0.025, 1.178) + [(1.178, -0.19), (-1.178, -0.19)], "Z", 0.098, top + 0.002)
    s.bevel_edges(ven, 0.004, seg=2, angle=60)
    add(P, "AccentVeneer", ven)
    # a modesty panel behind the knee-hole (white, the veneer's back hidden behind it)
    add(P, "Body", s.rbox((0.84, 0.024, 0.68), (0, -0.175, 0.1 + 0.34), r=0.002, seg=1))
    # ---- the steel kick under the veneer, recessed 6 cm and following the bow
    kick = prism(arc(0.085, 1.12) + [(1.12, -0.17), (-1.12, -0.17)], "Z", 0.0, 0.1)
    s.bevel_edges(kick, 0.003, seg=1, angle=60)
    add(P, "AccentKick", kick)
    # the counter's ends faced in the same veneer (under the top's overhang)
    for sx in (-1, 1):
        add(P, "AccentVeneer", s.rbox((0.016, 0.7, top - 0.1 + 0.002), (sx * 1.18, 0.12, (0.1 + top + 0.002) / 2), r=0.003,
                                      seg=1))
    # ---- staff side and its plinth
    staff_side(P, -0.215, 0.47, rng, top)
    add(P, "AccentKick", prism([(1.13, -0.2), (1.13, 0.415), (0.43, 0.415), (0.43, -0.2)], "Z", 0.0, 0.098, bevel=0.003),
        prism([(-0.43, -0.2), (-0.43, 0.415), (-1.13, 0.415), (-1.13, -0.2)], "Z", 0.0, 0.098, bevel=0.003))
    pile(P, rng, 0.9, 0.34, 0.95, 3, turn=0.2)
    pile(P, rng, 1.0, 0.33, 0.95, 2, turn=0.3)
    shapebake.detail("pharmacy_counter_bow", [], waves=0.0, wavy=("Body",))
    return export("pharmacy_counter_bow", P)


# --------------------------------------------------------------------------- the white wall shelving

def model_pharmacy_shelf():
    """Wall shelving unit 1.20 x 0.42 x 2.20 of a dispensary, its back on the wall (+Y).

    The real thing (dispensary shelving, white melamine with ABS edging): two 19 mm sides, a 24 mm top, a back panel, a
    dark plinth recessed 5 cm, a bottom board and five adjustable shelves 25 mm thick, 333 mm apart; along every
    shelf's front edge a pale plastic label strip (the ticket channel) with paper labels. On every level the stock of a
    dispensary: columns of flat cartons stacked end-out, runs of upright cartons, amber bottles, white tubs — never
    perfectly full.

    What reads at 3-5 m: the tall white frame, the six bands of small white boxes with their coloured ends, the pale
    strip under each, the dark plinth.

    Loot: the top at z 2.20, clear for x -0.58..0.58, y -0.19..0.19."""
    rng = random.Random(3)
    P = parts("Body", "AccentBack", "AccentKick", "AccentLabel", *STOCK)
    H = 2.2
    add(P, "Body", s.rbox((1.2, 0.42, 0.024), (0, 0.0, H - 0.012), r=0.004, seg=2))
    for sx in (-1, 1):
        add(P, "Body", s.rbox((0.019, 0.414, H - 0.02 + 0.004), (sx * (0.5875), 0.0, (H - 0.016) / 2), r=0.003, seg=1))
    add(P, "AccentBack", s.rbox((1.162, 0.01, H - 0.024 - 0.088 + 0.004), (0, 0.198, (0.088 + H - 0.02) / 2), r=0.0))
    add(P, "AccentKick", s.rbox((1.162, 0.35, 0.096), (0, 0.025, 0.048), r=0.003, seg=1))
    extra = []
    for i in range(6):
        zt = 0.112 + i * 0.333
        y0 = -0.2
        add(P, "Body", s.rbox((1.161, 0.195 - y0, 0.025), (0, (y0 + 0.195) / 2, zt - 0.0125), r=0.003, seg=1))
        add(P, "AccentLabel", s.rbox((1.14, 0.01, 0.034), (0, y0 - 0.004, zt - 0.0135), r=0.002, seg=1))
        extra += labels(zt - 0.0135, -0.57, 0.57, y0 - 0.009, rng=rng)
        hmax = (0.333 - 0.025 - 0.02) if i < 5 else (H - 0.024 - zt - 0.03)
        stock_row(P, rng, -0.575, 0.575, y0, 0.39, zt, hmax, fill=(0.95, 0.9, 1.0, 0.9, 0.8, 0.85)[i],
                  forward=0.004, weights=(0.55, 0.3, 0.08, 0.07))
    shapebake.detail("pharmacy_shelf", extra, waves=0.0, wavy=("Body",))
    return export("pharmacy_shelf", P)


def model_pharmacy_shelf_wood():
    """Retail pharmacy wall unit 1.20 x 0.50 x 2.20, its back on the wall (+Y): a dark wood base cabinet 0.90 high with
    a light countertop at 0.92, open white shelves over it set back to 0.32 deep.

    The real thing (retail pharmacy shop-fitting): a walnut-veneered base cabinet on a recessed dark plinth, two flush
    veneer doors with a 5 mm joint and short vertical steel bar pulls by it (they open); a pale laminate countertop
    25 mm thick overhanging the doors 2 cm, eased edges; over its back part a white melamine shelf unit — sides, top,
    back panel, three shelves with label strips — the stock on the countertop's back strip and on every shelf.

    What reads at 3-5 m: the dark wood block under the pale top, the white frame of shelves full of white cartons
    over it, the bright pulls on the dark doors.

    Loot: the countertop at z 0.92, clear for x -0.56..0.56, y -0.24..-0.08 (the strip in front of the shelves)."""
    rng = random.Random(9)
    P = parts("Body", "AccentBack", "AccentVeneer", "TrimTop", "AccentKick", "AccentHandle", "AccentLabel", *STOCK)
    H, ct = 2.2, 0.92
    # ---- the base cabinet: carcass, two doors, pulls, plinth; the countertop
    # (hollow, a shelf inside; the doors BodyDoor0/1 open from the middle — PartSurfaces "PharmacyShelfWood/BodyDoor")
    add(P, "AccentVeneer", *s.cupboard(-0.597, 0.597, -0.2, 0.247, 0.095, ct - 0.023, t=0.018, shelves=(0.5,), r=0.003))
    dw = (1.188 - 0.005) / 2
    for k, sd in enumerate((-1, 1)):
        P[f"BodyDoor{k}"] = [s.rbox((dw, 0.022, 0.775), (sd * (dw + 0.005) / 2, -0.211, 0.108 + 0.3875), r=0.003, seg=1)]
        P[f"AccentHandleDoor{k}"] = pull(sd * 0.04, 0.72, -0.222, length=0.16, vertical=True, r=0.0055, stand=0.022)
    add(P, "AccentKick", s.rbox((1.17, 0.41, 0.098), (0, 0.035, 0.049), r=0.003, seg=1))
    add(P, "TrimTop", s.rbox((1.2, 0.5, 0.025), (0, 0.0, ct - 0.0125), r=0.004, seg=2))
    # ---- the shelf unit over the back of the countertop
    yf = -0.07
    add(P, "Body", s.rbox((1.2, 0.32, 0.024), (0, yf + 0.16, H - 0.012), r=0.004, seg=2))
    for sx in (-1, 1):
        add(P, "Body", s.rbox((0.019, 0.317, H - 0.02 - ct + 0.006), (sx * 0.5875, yf + 0.1595, (ct - 0.002 + H - 0.016) / 2),
                              r=0.003, seg=1))
    add(P, "AccentBack", s.rbox((1.162, 0.01, H - 0.024 - ct + 0.006), (0, 0.238, (ct - 0.002 + H - 0.02) / 2), r=0.0))
    extra = []
    levels = (ct, 1.22, 1.52, 1.82)
    for i, zt in enumerate(levels):
        if i:
            add(P, "Body", s.rbox((1.161, 0.30, 0.022), (0, yf + 0.004 + 0.15, zt - 0.011), r=0.003, seg=1))
            add(P, "AccentLabel", s.rbox((1.14, 0.006, 0.028), (0, yf + 0.002, zt - 0.012), r=0.002, seg=1))
            extra += labels(zt - 0.012, -0.57, 0.57, yf - 0.001, rng=rng)
        nxt = levels[i + 1] - 0.022 if i + 1 < len(levels) else H - 0.024
        y0 = yf + 0.006 if i == 0 else yf + 0.004
        stock_row(P, rng, -0.575, 0.575, y0, 0.29, zt, nxt - zt - 0.02, fill=(0.85, 0.95, 0.9, 0.8)[i],
                  forward=0.0 if i == 0 else 0.03, weights=(0.5, 0.38, 0.05, 0.07))
    shapebake.detail("pharmacy_shelf_wood", extra, waves=0.0, wavy=("Body",))
    return export("pharmacy_shelf_wood", P)


# --------------------------------------------------------------------------- the gondola

def model_pharmacy_gondola():
    """Free-standing double-sided shelf island (gondola) 1.80 x 0.90 x 1.50 of an automated / self-service pharmacy;
    both long sides (-Y and +Y) are fronts.

    The real thing (a white shop gondola): two end panels the full depth, a spine down the middle (the back panel both
    sides share), a dark plinth recessed 5 cm under a deep base deck, three shelves a side 0.34 apart cantilevered off
    the spine with label strips along their edges, a flat top panel and under its long edges a blue fascia band (the
    shop's colour). Stocked on both sides, the top shelf a little thinner.

    What reads at 3-5 m: the low white island with its blue band, the bands of white cartons on both sides, the
    dark plinth.

    Loot: the top at z 1.50, clear for x -0.86..0.86, y -0.42..0.42."""
    rng = random.Random(17)
    P = parts("Body", "AccentBack", "AccentKick", "AccentBand", "AccentLabel", *STOCK)
    H = 1.5
    add(P, "Body", s.rbox((1.8, 0.9, 0.026), (0, 0, H - 0.013), r=0.005, seg=2))
    for sx in (-1, 1):
        add(P, "Body", s.rbox((0.025, 0.894, H - 0.026 + 0.004), (sx * 0.8855, 0, (H - 0.022) / 2), r=0.006, seg=2))
    add(P, "AccentBack", s.rbox((1.776, 0.024, H - 0.026 - 0.09 + 0.004), (0, 0, (0.09 + H - 0.022) / 2), r=0.0))
    add(P, "AccentKick", s.rbox((1.74, 0.8, 0.1), (0, 0, 0.05), r=0.003, seg=1))
    # baked only: a pressed panel on each end (an end-panel inset)
    extra = [shapebake.plate((0.78, 1.15), (sx * 0.898, 0, 0.72), "X" if sx > 0 else "-X", r=0.01, proud=0.0008)
             for sx in (-1, 1)]
    for sy in (-1, 1):
        # the blue fascia under the top's edge, between the end panels
        add(P, "AccentBand", s.rbox((1.774, 0.02, 0.07), (0, sy * 0.435, H - 0.026 - 0.035 + 0.002), r=0.002, seg=1))
        # the band carried round the ends (2 mm proud of the end panels)
        add(P, "AccentBand", s.rbox((0.006, 0.88, 0.07), (sy * 0.897, 0, H - 0.026 - 0.035 + 0.002), r=0.002, seg=1))
        levels = (0.12, 0.46, 0.80, 1.14)
        for i, zt in enumerate(levels):
            depth = 0.432 if i == 0 else 0.37
            yfront = sy * (0.012 + depth)
            add(P, "Body", s.rbox((1.774, depth + 0.004, 0.024), (0, sy * (0.010 + depth / 2), zt - 0.012), r=0.003, seg=1))
            add(P, "AccentLabel", s.rbox((1.75, 0.006, 0.03), (0, yfront + sy * 0.002, zt - 0.013), r=0.002, seg=1))
            extra += [shapebake.plate((0.05, 0.02), (x, yfront + sy * 0.005, zt - 0.013), "Y" if sy > 0 else "-Y",
                                      r=0.002, proud=0.0005) for x in [-0.8 + 0.16 * k for k in range(11)]]
            top = levels[i + 1] - 0.024 if i + 1 < len(levels) else H - 0.026 - 0.07
            stock_row(P, rng, -0.87, 0.87, yfront, depth - 0.01, zt, top - zt - 0.02, face=sy,
                      fill=(0.75, 0.6, 0.7, 0.5)[i] if sy < 0 else (0.6, 0.75, 0.55, 0.6)[i], max_stack=3,
                      forward=0.003, weights=(0.52, 0.44, 0.02, 0.02))
    shapebake.detail("pharmacy_gondola", extra, waves=0.0, wavy=("Body",))
    return export("pharmacy_gondola", P)


# --------------------------------------------------------------------------- the steel stock-room shelving

def angle_post(cx, cy, sx, sy, z0, z1, leg=0.04, t=0.003):
    """An L-angle post (40 x 40 x 3 mm) whose outer corner is at (cx, cy), its flanges running back along -sx / -sy."""
    pts = [(cx, cy), (cx - sx * leg, cy), (cx - sx * leg, cy - sy * t), (cx - sx * t, cy - sy * t),
           (cx - sx * t, cy - sy * leg), (cx, cy - sy * leg)]
    if sx * sy < 0:
        pts = pts[::-1]
    return prism(pts, "Z", z0, z1)


def placed(P, loc, rot, build):
    """Run build() (which adds parts built around the origin) and move what it added to loc, turned by rot."""
    before = {n: len(v) for n, v in P.items()}
    build()
    for n, v in P.items():
        for bm in v[before.get(n, 0):]:
            s.place(bm, loc, rot)


def carton_box(P, rng, x, y, z, w, d, h, yaw=0.0, open_=False):
    """A corrugated cardboard shipping carton standing on z; open_: its top flaps folded up and out (the long ones
    leaning out 30° past upright, the short ones 35°), cartons of packs showing inside."""
    def build():
        if not open_:
            add(P, "AccentCardboard", s.rbox((w, d, h), (0, 0, h / 2), r=0.004, seg=1))
            return
        t = 0.005
        add(P, "AccentCardboard", *s.tray(-w / 2, w / 2, -d / 2, d / 2, 0.0, h, t=t, r=0.001),
            s.rbox((w - 0.006, t, h - 0.008), (0, -d / 2 + t / 2 + 0.0015, h / 2 + 0.001), r=0.001, seg=1))   # the front wall
        for sy in (-1, 1):                                  # the long flaps, hinged on the long top edges
            fl = s.place(s.rbox((w - 0.012, t, d * 0.5), (0, 0, d * 0.25), r=0.0), (0, 0, 0), (-sy * 30 * DEG, 0, 0))
            add(P, "AccentCardboard", s.place(fl, (0, sy * (d / 2 - t / 2), h - 0.004)))
        for sx in (-1, 1):                                  # the short flaps
            fl = s.place(s.rbox((t, d - 0.016, w * 0.3), (0, 0, w * 0.15), r=0.0), (0, 0, 0), (0, sx * 35 * DEG, 0))
            add(P, "AccentCardboard", s.place(fl, (sx * (w / 2 - t / 2), 0, h - 0.004)))
        for k in range(3):                                  # cartons inside, their tops a little under the rim
            pw = (w - 0.03) / 3 - 0.006
            pack(P, rng, -w / 2 + 0.015 + pw / 2 + k * (pw + 0.006), 0.0, t, pw, d - 0.03,
                 h - 0.025 - rng.uniform(0.0, 0.03), face=-1, white=True)
    placed(P, (x, y, z - 0.001), (0, 0, yaw), build)


def model_pharmacy_steel_shelf():
    """Grey steel stock-room shelving unit 1.00 x 0.50 x 2.00 (boltless rack), its back to the wall (+Y); two
    cardboard shipping cartons stacked on top (to ~2.36 m) and one on the bottom board.

    The real thing (a hospital pharmacy store room's steel shelving): four 40 x 40 mm L-angle uprights punched with a
    row of keyhole slots on each flange, plastic feet, five folded sheet-steel boards (a flat deck with a 30 mm lip
    turned down front and back) bolted at the corners, X bracing on the back; packed with medicine cartons, the
    overstock in brown cartons on top, one with its flaps open.

    What reads at 3-5 m: the thin grey frame and the lipped boards, the bands of white and coloured packs between them,
    the brown cartons breaking the top line.

    Loot: the top board at z 1.985, clear for x 0.06..0.46, y -0.22..0.22 (the cartons stand at x -0.48..0.0)."""
    rng = random.Random(13)
    P = parts("Body", "AccentFoot", "TrimBrace", "AccentLabel", "AccentCardboard", *STOCK)
    W, D = 1.0, 0.5
    for sx in (-1, 1):
        for sy in (-1, 1):
            add(P, "Body", angle_post(sx * W / 2, sy * D / 2, sx, sy, 0.012, 2.0))
            add(P, "AccentFoot", s.rbox((0.044, 0.044, 0.016), (sx * (W / 2 - 0.02), sy * (D / 2 - 0.02), 0.008), r=0.003,
                                        seg=1))
    levels = (0.15, 0.60, 1.05, 1.50, 1.985)
    extra = []
    for zt in levels:
        lip = 0.03
        board = prism([(-0.2485, zt), (0.2485, zt), (0.2485, zt - lip), (0.2425, zt - lip), (0.2425, zt - 0.006),
                       (-0.2425, zt - 0.006), (-0.2425, zt - lip), (-0.2485, zt - lip)], "X", -0.4985, 0.4985)
        add(P, "Body", board)
        # the corner bolts
        extra += shapebake.rivets([(sx * 0.48, -0.2486, zt - 0.015) for sx in (-1, 1)], "-Y", r=0.005, h=0.0015)
        extra += labels(zt - 0.015, -0.46, 0.46, -0.2486, step=0.2, rng=rng)
    for k, zt in enumerate(levels[:4]):
        nxt = levels[k + 1] - 0.03
        stock_row(P, rng, -0.455, 0.0 if k == 0 else 0.455, -0.2485, 0.47, zt, nxt - zt - 0.03,
                  fill=(0.8, 0.9, 1.0, 0.85)[k], max_stack=9, forward=0.0015,
                  deep=(0.26, 0.44), weights=(0.68, 0.26, 0.03, 0.03))
    carton_box(P, rng, 0.235, 0.01, levels[0], 0.42, 0.4, 0.3, yaw=-3 * DEG)     # overstock on the bottom board
    # X bracing across the back, two bays
    for z0, z1 in ((0.17, 1.03), (1.07, 1.96)):
        add(P, "TrimBrace", rod((-0.47, 0.244, z0), (0.47, 0.244, z1), 0.004, seg=6),
            rod((0.47, 0.240, z0), (-0.47, 0.240, z1), 0.004, seg=6))
    # the keyhole slots punched along the flanges facing out (front and sides)
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z in [0.05 + 0.05 * k for k in range(39)]:
                extra.append(shapebake.plate((0.008, 0.02), (sx * (W / 2 - 0.02), sy * D / 2, z), "Y" if sy > 0 else "-Y",
                                             r=0.003, proud=0.0006))
                extra.append(shapebake.plate((0.008, 0.02), (sx * W / 2, sy * (D / 2 - 0.02), z), "X" if sx > 0 else "-X",
                                             r=0.003, proud=0.0006))
    # ---- the cartons on top: a big closed one, an open one on it turned a little; (the right part clear)
    carton_box(P, rng, -0.25, 0.02, 1.985, 0.44, 0.38, 0.22, yaw=2 * DEG)
    carton_box(P, rng, -0.24, 0.0, 1.985 + 0.22 - 0.0035, 0.36, 0.3, 0.16, yaw=-9 * DEG, open_=True)
    extra.append(shapebake.plate((0.06, 0.38), (-0.25, 0.02, 1.985 + 0.219), "Z", r=0.004, proud=0.0006))   # tape
    shapebake.detail("pharmacy_steel_shelf", extra, waves=0.0, wavy=("Body",))
    return export("pharmacy_steel_shelf", P)


# --------------------------------------------------------------------------- the work table

def model_pharmacy_table():
    """Pharmacy work (dispensing / packing) table 2.40 x 1.20 x 0.92, free-standing; the staff side at +Y.

    The real thing (a hospital pharmacy prep table): a 30 mm speckled white solid-surface / compact-laminate top with
    eased edges; under both ends of the +Y side a grey steel drawer pedestal (four drawers, long bar pulls — they
    open) on a recessed plinth; elsewhere open: two square steel legs on feet at the -Y corners, aprons under the top
    joining them to the pedestals. Piled at both ends with heaps of cartons, a carton tray, a few amber bottles and
    tubs, the middle clear to work on.

    What reads at 3-5 m: the big pale slab, the two grey pedestals under it at the back and the thin legs at the front,
    the heaps of white-and-coloured cartons at its ends.

    Loot: the top at z 0.92, clear for x -0.45..0.45, y -0.55..0.55 (the heaps start at x -0.53 and 0.50)."""
    rng = random.Random(21)
    P = parts("Body", "TrimTop", "TrimLeg", "AccentFoot", "AccentKick", "AccentHandle", "AccentCardboard", *STOCK)
    top = 0.92
    add(P, "TrimTop", s.rbox((2.4, 1.2, 0.03), (0, 0, top - 0.015), r=0.006, seg=2))
    zu = top - 0.03                                       # under the top
    # ---- the pedestals at the +Y ends, drawers to +Y
    for sx in (-1, 1):
        xa, xb = sorted((sx * 0.72, sx * 1.17))
        xc = (xa + xb) / 2
        add(P, "AccentKick", s.rbox((xb - xa - 0.04, 0.49, 0.062), (xc, 0.261, 0.031), r=0.003, seg=1))
        # a hollow pedestal, its four drawers BodyDrawer{n} sliding out to +Y (OpensAtBack)
        n = drawer_bank(P, 0 if sx < 0 else 4, xa, xb, 0.006, 0.572, 0.06, zu + 0.003, (0.12, 0.17, 0.21, None),
                        top_gap=0.009, pull_len=0.26, pull_dz=0.04, z_bottom=0.065)
    # ---- the open frame: legs at the -Y corners, aprons
    for sx in (-1, 1):
        add(P, "TrimLeg", s.rbox((0.05, 0.05, zu - 0.03 + 0.003), (sx * 1.13, -0.53, (0.03 + zu + 0.003) / 2), r=0.004, seg=1))
        add(P, "AccentFoot", s.rcyl(0.022, 0.034, (sx * 1.13, -0.53, 0.017), seg=10, r=0.003, bevel_seg=1))
        add(P, "TrimLeg", s.rbox((0.03, 0.56, 0.06), (sx * 1.14, -0.25 + 0.0, zu - 0.03 + 0.002), r=0.003, seg=1))   # end apron
    add(P, "TrimLeg", s.rbox((2.21, 0.03, 0.06), (0, -0.54, zu - 0.03 + 0.002), r=0.003, seg=1))               # front apron
    add(P, "TrimLeg", s.rbox((1.45, 0.03, 0.06), (0, 0.3, zu - 0.03 + 0.002), r=0.003, seg=1))                  # back rail
    # ---- the heaps on the top: at the left end heaps of cartons round a carton tray of packs, at the right end amber
    # bottles and tubs at the front, heaps and an open delivery carton behind; the middle (x within +-0.45) clear
    def tray_of_packs():                                  # a carton tray of packs, turned a little
        add(P, "AccentCardboard", *s.tray(-0.2, 0.2, -0.14, 0.14, 0.0, 0.08, t=0.005, r=0.001),
            s.rbox((0.394, 0.005, 0.076), (0, -0.1375, 0.039), r=0.0))
        for k in range(4):
            pack(P, rng, -0.15 + k * 0.095, 0.0, 0.005, 0.074, 0.22, rng.uniform(0.05, 0.07), face=-1,
                 yaw=rng.uniform(-0.05, 0.05))
    placed(P, (-0.73, -0.36, top - 0.001), (0, 0, 8 * DEG), tray_of_packs)
    carton_box(P, rng, 0.86, 0.33, top, 0.4, 0.3, 0.2, yaw=-6 * DEG, open_=True)
    for x, y in ((0.79, -0.42), (0.85, -0.36), (0.76, -0.33), (0.83, -0.27)):
        bottle(P, x, y, top, rng.uniform(0.024, 0.03), rng.uniform(0.1, 0.13))
    tub(P, rng, 1.02, -0.4, top, 0.045, 0.09)
    tub(P, rng, 1.07, -0.28, top, 0.04, 0.08)
    tub(P, rng, 0.96, -0.3, top, 0.035, 0.07)
    for x in (-1.1, -0.95, -0.8, -0.64):
        for y in (-0.48, -0.3, -0.12, 0.06, 0.24, 0.4):
            if x > -0.95 and y < -0.2 or rng.random() < 0.15:     # (the tray's place; now and then a bare patch)
                continue
            pile(P, rng, x + rng.uniform(-0.02, 0.02), y + rng.uniform(-0.03, 0.03), top, rng.randint(1, 4))
    for x in (0.6, 0.76, 0.92, 1.08):
        for y in (-0.12, 0.06):
            if rng.random() < 0.2:
                continue
            pile(P, rng, x + rng.uniform(-0.02, 0.02), y + rng.uniform(-0.03, 0.03), top, rng.randint(1, 4))
    pile(P, rng, 0.62, -0.42, top, 3)
    pile(P, rng, 0.6, 0.4, top, 2)
    shapebake.detail("pharmacy_table", [], waves=0.0, wavy=("Body",))
    return export("pharmacy_table", P)


MODELS = {
    "pharmacy_counter": model_pharmacy_counter,
    "pharmacy_counter_bow": model_pharmacy_counter_bow,
    "pharmacy_shelf": model_pharmacy_shelf,
    "pharmacy_shelf_wood": model_pharmacy_shelf_wood,
    "pharmacy_gondola": model_pharmacy_gondola,
    "pharmacy_steel_shelf": model_pharmacy_steel_shelf,
    "pharmacy_table": model_pharmacy_table,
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
