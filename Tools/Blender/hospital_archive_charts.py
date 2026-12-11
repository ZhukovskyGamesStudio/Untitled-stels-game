"""The hospital records archive's chart room modelled as the things it is made of (skill designed-model): the wall unit
of open steel lateral filing shelving packed with colour-coded patient charts (chart_shelf), its double-sided island
sister (chart_shelf_double) and the chart trolley (file_trolley).

The real thing: a records room is open-shelf lateral filing — powder-coated steel, the shelves 0.28 apart, every level
full of end-tab patient charts standing on their edge with the tab outwards. Each chart carries a column of
colour-coded number labels on its tab (terminal-digit filing: one colour per digit, a year band), and because the charts
are filed in number order the colours run in bands: the top label (the leading digit) stays the same along a run, the
lower ones change faster. From across the room that is THE look of a records room: shelves of manila edges crossed by
broken horizontal rainbows. Never perfectly full — a gap, a chart leaning into it, one pulled half out.

How it is built: the charts are grouped into slabs (a run of 3-20 folders is one manila box, AccentManila) with the
labels as thin colour strips on its front face — one strip across the slab in the top row, two in the middle, three at
the bottom — merged per colour (AccentFolderRed, Yellow, Green, Blue, Orange, Purple, White). The folders' edges are in
the baked maps (a ridge per folder across each slab's front), the uprights' slots and the shelves' label holders too.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_archive_charts.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=chart_shelf,chart_shelf_double,file_trolley bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (X is mirrored in Unity); wall pieces have their back at +Y. Object names are material roles: Body (the
powder-coated steel), Accent… / Trim… (a part of another real material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces). Nothing opens.
"""
import math
import os
import random
import sys

import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_icu_carts import add, castor, centre_footprint, parts, shift_all  # noqa: E402
from hospital_ward import bent, export  # noqa: E402
from rooms2_work import prism, rod  # noqa: E402

DEG = math.pi / 180
# the label colours of the charts' tabs (white: the year band and the patient label)
TABS = ("AccentFolderRed", "AccentFolderYellow", "AccentFolderGreen", "AccentFolderBlue", "AccentFolderOrange",
        "AccentFolderPurple", "AccentFolderWhite")
CHARTS = ("AccentManila", *TABS)

FOLDER_H = 0.236          # a chart standing on its edge (letter end-tab folder 9.5" + the tab)
FOLDER_D = 0.30           # how deep it reaches into the shelf
LABEL_H = 0.031           # a colour label's height on the tab (labels stack with 3 mm between them)


# --------------------------------------------------------------------------- the charts

class Run:
    """The colours of a run of charts filed in number order: the top label (the leading digit) stays the same along the
    run and changes now and then; the labels under it change from chart to chart."""

    def __init__(self, rng):
        self.rng = rng
        self.top = rng.choice(TABS)

    def next_top(self):
        if self.rng.random() < 0.3:
            self.top = self.rng.choice(TABS)
        return self.top

    def other(self, last):
        return self.rng.choice([t for t in TABS if t != last])


def label(x0, x1, z0, z1, proud=0.0012, sink=0.004):
    """A colour label on the slab's front face (y 0, looking -Y): a flat rectangle `proud` in front of the face whose
    back is a point `sink` inside the slab — a closed pyramid of 6 triangles (half a box's), only its face is seen."""
    bm = bmesh.new()
    q = [bm.verts.new(c) for c in ((x0, -proud, z0), (x1, -proud, z0), (x1, -proud, z1), (x0, -proud, z1))]
    apex = bm.verts.new(((x0 + x1) / 2, sink, (z0 + z1) / 2))
    bm.faces.new(q[::-1])
    for k in range(4):
        bm.faces.new((q[k], q[(k + 1) % 4], apex))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def slab(P, rng, run, w, h, d, rows, extra, loc, rot=(0.0, 0.0, 0.0), face=-1, piece=(0.02, 0.08)):
    """A slab of charts w wide (x), h tall, d deep, built with its front-left-bottom corner on the origin looking -Y and
    then (face 1: turned round to look +Y) turned by rot about that corner and moved to loc: a manila box, its colour
    labels on the front in 1 + rows rows (the top row one label across the slab in the run's colour, the rows under it
    labels `piece` wide in changing colours, 1.5 mm between them: one chart's labels end where the next one's begin),
    the folders' edges as baked ridges across the front."""
    turn = (0.0, 0.0, math.pi) if face > 0 else (0.0, 0.0, 0.0)
    shift = (w, 0.0, 0.0) if face > 0 else (0.0, 0.0, 0.0)

    def put(bm):
        s.place(bm, shift, turn)
        return s.place(bm, loc, rot)

    add(P, "AccentManila", put(s.rbox((w, d, h), (w / 2, d / 2, h / 2), r=0.0)))
    m = 0.0015
    zc = h * 0.74
    add(P, run.next_top(), put(label(m, w - m, zc - LABEL_H / 2, zc + LABEL_H / 2)))
    for k in range(1, rows + 1):
        zc = h * 0.74 - k * (LABEL_H + 0.003)
        x, last = m, None
        while x < w - m - 0.004:
            b = x + rng.uniform(*piece) * (1.4 if k == 1 else 1.0)
            if b > w - m - piece[0] * 0.6:               # (no sliver at the end: the last label takes the rest)
                b = w - m
            last = run.other(last)
            add(P, last, put(label(x, b, zc - LABEL_H / 2, zc + LABEL_H / 2)))
            x = b + 0.0015
    # baked: the folders' edges (a ridge every 12-30 mm, the pitch of the charts' thickness) down the front and across
    # the top, each a hair higher or lower than the next
    x = rng.uniform(0.006, 0.02)
    while x < w - 0.006:
        extra.append(put(shapebake.plate((0.0012, h * rng.uniform(0.9, 0.97)), (x, 0.0, h * 0.49), "-Y", r=0.0005,
                                         proud=0.0005)))
        extra.append(put(shapebake.plate((0.0012, d * 0.94), (x, d / 2, h), "Z", r=0.0005,
                                         proud=rng.uniform(0.0004, 0.0012))))
        x += rng.uniform(0.012, 0.03)


def chart_row(P, rng, x0, x1, yf, z, extra, rows=3, face=-1, fill=0.92, hmax=0.25, width=(0.1, 0.26),
              piece=(0.02, 0.08)):
    """A shelf's run of charts from x0 to x1 on the deck top z, their fronts 6-18 mm behind the front line yf (face -1:
    the row looks -Y, its charts reach +Y; face 1 the other way): slabs `width` wide with 2-4 mm between them, now and
    then a gap with a chart leaning into it, one chart pulled forward. fill < 1: more gaps. rows, piece: the labels
    (slab)."""
    run = Run(rng)
    x = x0 + rng.uniform(0.002, 0.01)
    z0 = z - 0.001                                         # (1 mm into the deck)
    while x < x1 - 0.03:
        h = min(hmax, FOLDER_H + rng.uniform(-0.008, 0.006))
        back = rng.uniform(0.006, 0.018)
        r = rng.random()
        if r < 0.05 + 0.25 * (1.0 - fill) and x1 - x > 0.25 and x > x0 + 0.05:
            # a gap, a single chart leaning into it from its right (its top resting on the slab at the gap's left)
            g = rng.uniform(0.04, 0.07)
            t = rng.uniform(0.012, 0.02)
            px = x + g                                     # the leaning chart's bottom-left corner
            a = math.asin(min(0.5, (g + 0.006) / h))
            y = yf - face * (back + 0.004)
            slab(P, rng, run, t, h, FOLDER_D, rows, extra, (px, y, z0 + 0.0005), (0.0, -a, 0.0), face=face, piece=(1, 1))
            x = px + t + 0.003
            continue
        if r > 0.96:
            # one chart pulled forward 2 cm, as somebody left it
            t = rng.uniform(0.015, 0.025)
            slab(P, rng, run, t, h, FOLDER_D, rows, extra, (x, yf + face * 0.01, z0), face=face, piece=(1, 1))
            x += t + 0.0025
            continue
        w = rng.uniform(*width)
        if x + w > x1:
            w = x1 - x
            if w < 0.03:
                break
        slab(P, rng, run, w, h, FOLDER_D, rows, extra, (x, yf - face * back, z0), face=face, piece=piece)
        x += w + rng.uniform(0.002, 0.004)


# --------------------------------------------------------------------------- the shelving

def deck(x0, x1, ya, yb, zt, lip=0.025, t=0.0015, lip_front=True, lip_back=True):
    """A folded sheet-steel shelf: a flat deck x0..x1, ya..yb, its top at zt, a 25 mm face turned down along the front
    (ya) and the back (yb) edges (the section an inverted U, 1.5 mm sheet), extruded along X."""
    pts = [(ya, zt), (yb, zt)]
    if lip_back:
        pts += [(yb, zt - lip), (yb - t * 2, zt - lip)]
    pts += [(yb - t * 2, zt - t * 2)]
    pts += [(ya + t * 2, zt - t * 2)]
    if lip_front:
        pts += [(ya + t * 2, zt - lip), (ya, zt - lip)]
    else:
        pts += [(ya, zt - t * 2)]
    return prism(pts[::-1], "X", x0, x1)


def front_lip(P, x0, x1, ya, zt, face=-1):
    """The small retaining lip along the shelf's front: a 6 mm rolled bead standing up off the deck's edge."""
    add(P, "Body", s.rbox((x1 - x0, 0.006, 0.008), ((x0 + x1) / 2, ya - face * 0.003, zt + 0.003), r=0.0))


def post(P, x, y, sx, sy, z0, z1, extra, slots=True):
    """A 30 x 30 mm roll-formed upright at the corner (x, y) (its outer corner there, the post reaching in along -sx,
    -sy); slots: a row of 6 x 18 mm adjusting slots punched up its face (baked)."""
    w = 0.03
    add(P, "Body", s.rbox((w, w, z1 - z0), (x - sx * w / 2, y - sy * w / 2, (z0 + z1) / 2), r=0.003, seg=1))
    if slots:
        for k in range(int((z1 - z0 - 0.1) / 0.05)):
            extra.append(shapebake.plate((0.006, 0.018), (x - sx * w / 2, y, z0 + 0.07 + 0.05 * k),
                                         "-Y" if sy < 0 else "Y", r=0.0028, proud=0.0006))


LEVELS = [0.095 + 0.285 * i for i in range(7)]           # the decks' tops (the bottom one on the kick plate)
TOP = 2.10


def end_panel(P, x, sx, y0, y1, extra):
    """A closed end panel of double-wall sheet steel 14 mm thick between the uprights, its outer face 3 mm inside
    theirs, a pressed panel in it (baked)."""
    add(P, "Body", s.rbox((0.014, y1 - y0, TOP - 0.024 - 0.004), (x - sx * 0.010, (y0 + y1) / 2, (TOP - 0.024 + 0.004) / 2),
                          r=0.003, seg=1))
    extra.append(shapebake.plate((y1 - y0 - 0.08, TOP - 0.25), (x - sx * 0.003, (y0 + y1) / 2, TOP / 2 - 0.02),
                                 "X" if sx > 0 else "-X", r=0.012, proud=0.0007))


def top_panel(P, W, D):
    """The closed top: sheet steel 25 mm deep with its edges rolled, 4 mm over the uprights all round."""
    add(P, "Body", s.rbox((W + 0.008, D + 0.008, 0.026), (0.0, 0.0, TOP - 0.013), r=0.005, seg=2))


def shelf_labels(P, x0, x1, y_face, z, face, extra):
    """Baked: a label holder (a little card frame) on the deck's front face every ~30 cm."""
    x = x0 + 0.09
    while x < x1 - 0.06:
        extra.append(shapebake.plate((0.075, 0.018), (x, y_face, z), "-Y" if face < 0 else "Y", r=0.002, proud=0.0006))
        x += 0.3


def model_chart_shelf():
    """Open lateral filing shelving, single-sided wall unit 1.00 x 0.40 x 2.10, its back on the wall (+Y).

    The real thing (records-room open-shelf filing): four 30 mm roll-formed uprights with a row of adjusting slots,
    closed end panels and a back panel between them, a closed top, a kick plate across the front at the floor; seven
    folded sheet-steel decks 0.285 apart (an inverted-U section with 25 mm faces, a small rolled bead along the front
    edge so the charts do not walk off), a label holder now and then on the decks' faces. All of it light grey
    powder-coat; the kick plate darker. Every level full of end-tab charts standing on their edge, tabs out.

    What reads at 3-5 m: the pale grey frame, seven bands of manila edges crossed by broken rows of colour (red, yellow,
    green, blue, orange, purple, white), a dark gap here and there, the dark kick at the floor.

    Loot: the top at z 2.10, clear for x -0.48..0.48, y -0.18..0.18."""
    rng = random.Random(41)
    P = parts("Body", "AccentKick", *CHARTS)
    W, D = 1.0, 0.40
    hx, hy = W / 2, D / 2
    extra = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            post(P, sx * hx, sy * hy, sx, sy, 0.0, TOP - 0.02, extra, slots=sy < 0)
        end_panel(P, sx * hx, sx, -hy + 0.025, hy - 0.025, extra)
    top_panel(P, W, D)
    add(P, "Body", s.rbox((W - 0.056, 0.008, TOP - 0.024 - 0.004), (0.0, hy - 0.013, (0.004 + TOP - 0.024) / 2), r=0.0))
    add(P, "AccentKick", s.rbox((W - 0.058, 0.012, 0.092), (0.0, -hy + 0.011, 0.048), r=0.002, seg=1))
    yf = -hy + 0.008                                       # the decks' front face
    xi = hx - 0.026                                        # (the decks run 4 mm into the uprights)
    for i, zt in enumerate(LEVELS):
        add(P, "Body", deck(-xi, xi, yf, hy - 0.015, zt, lip_back=False))
        front_lip(P, -xi + 0.002, xi - 0.002, yf, zt)
        shelf_labels(P, -xi, xi, yf, zt - 0.0125, -1, extra)
        nxt = (LEVELS[i + 1] if i + 1 < len(LEVELS) else TOP - 0.026) - 0.006
        chart_row(P, rng, -xi + 0.006, xi - 0.006, yf + 0.006, zt, extra,
                  fill=(0.95, 0.9, 1.0, 0.85, 0.95, 0.9, 0.8)[i], hmax=nxt - zt - 0.012)
    shapebake.detail("chart_shelf", extra, waves=0.0003, wavy=("Body",))
    return export("chart_shelf", P)


def model_chart_shelf_double():
    """Open lateral filing shelving, double-sided island unit 1.00 x 0.75 x 2.10: both long sides (-Y and +Y) are
    fronts, the charts reachable from either.

    The real thing (a double-sided range unit): uprights at the four corners, a sheet-steel centre divider down the
    middle (the backstop both sides share), seven decks 0.75 deep with faces turned down on both edges and a rolled
    bead along each, a kick plate both sides, a closed top. At the -X end a closed end panel with a label holder for the
    range's number range (a steel frame, a card in it); the +X end open — the next unit of the range bolts on there —
    only two tie rails and an X brace between the uprights.

    What reads at 3-5 m: the same rainbow bands on both faces; the plain grey end panel with its small white card at
    the -X end; the brace across the +X end.

    Loot: the top at z 2.10, clear for x -0.48..0.48, y -0.35..0.35."""
    rng = random.Random(43)
    P = parts("Body", "AccentKick", "TrimBrace", "TrimHolder", "AccentLabel", *CHARTS)
    W, D = 1.0, 0.75
    hx, hy = W / 2, D / 2
    extra = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            post(P, sx * hx, sy * hy, sx, sy, 0.0, TOP - 0.02, extra)
    end_panel(P, -hx, -1, -hy + 0.025, hy - 0.025, extra)
    # the open +X end: tie rails at the foot and under the top, an X brace of flat bar between them
    xe = hx - 0.015
    for z in (0.06, TOP - 0.06):
        add(P, "Body", s.rbox((0.02, D - 0.05, 0.03), (xe, 0.0, z), r=0.003, seg=1))
    for k, sgn in enumerate((-1, 1)):
        add(P, "TrimBrace", rod((xe + 0.004 - 0.008 * k, sgn * (hy - 0.04), 0.07),
                                (xe + 0.004 - 0.008 * k, -sgn * (hy - 0.04), TOP - 0.07), 0.004, seg=6))
    top_panel(P, W, D)
    # the centre divider (the backstop both sides share)
    add(P, "Body", s.rbox((W - 0.05, 0.006, TOP - 0.024 - 0.09), (0.0, 0.0, (0.09 + TOP - 0.024) / 2), r=0.0))
    for sy in (-1, 1):
        add(P, "AccentKick", s.rbox((W - 0.058, 0.012, 0.092), (0.0, sy * (hy - 0.011), 0.048), r=0.002, seg=1))
    yf = hy - 0.008
    xi = hx - 0.026
    for i, zt in enumerate(LEVELS):
        add(P, "Body", deck(-xi, xi, -yf, yf, zt))
        for face in (-1, 1):
            front_lip(P, -xi + 0.002, xi - 0.002, face * yf, zt, face=face)
            shelf_labels(P, -xi, xi, face * yf, zt - 0.0125, face, extra)
            nxt = (LEVELS[i + 1] if i + 1 < len(LEVELS) else TOP - 0.026) - 0.006
            fill = (0.95, 0.85, 1.0, 0.9, 0.9, 0.95, 0.8)[i] if face < 0 else (0.9, 1.0, 0.85, 0.95, 0.8, 0.9, 0.95)[i]
            chart_row(P, rng, -xi + 0.006, xi - 0.006, face * (yf - 0.006), zt, extra, rows=2, face=face,
                      fill=fill, hmax=nxt - zt - 0.012, width=(0.16, 0.34), piece=(0.025, 0.08))
    # the -X end's label holder: a steel card frame, the card in it, at eye height
    add(P, "TrimHolder", s.rbox((0.004, 0.16, 0.11), (-hx + 0.0015, 0.0, 1.55), r=0.0015, seg=1))
    add(P, "AccentLabel", s.rbox((0.003, 0.14, 0.09), (-hx - 0.0005, 0.0, 1.55), r=0.001, seg=1))
    shapebake.detail("chart_shelf_double", extra, waves=0.0003, wavy=("Body",))
    return export("chart_shelf_double", P)


# --------------------------------------------------------------------------- the trolley

def lipped_tray(P, name, x0, x1, y0, y1, zt, lip=0.02, t=0.003):
    """A sheet-steel deck with its top at zt and a lip turned up all round, `lip` tall (the short sides' lips 1 mm lower
    than the long ones', their ends inside them)."""
    add(P, name, s.rbox((x1 - x0, y1 - y0, t), ((x0 + x1) / 2, (y0 + y1) / 2, zt - t / 2), r=0.0))
    for y in (y0 + t / 2, y1 - t / 2):
        add(P, name, s.rbox((x1 - x0, t, lip + t), ((x0 + x1) / 2, y, zt - t + (lip + t) / 2), r=0.001, seg=1))
    for x in (x0 + t / 2 + 0.0005, x1 - t / 2 - 0.0005):
        add(P, name, s.rbox((t, y1 - y0 - 2 * t + 0.002, lip + t - 0.001),
                            (x, (y0 + y1) / 2, zt - t + (lip + t - 0.001) / 2), r=0.0))


def model_file_trolley():
    """Chart trolley 0.90 x 0.50, the handle at 0.99 (the charts in the rack to ~1.0): a steel frame on four castors,
    the push handle at the +X end.

    The real thing (a medical-records chart cart): four 25 mm square steel posts on 75 mm swivel castors with grey
    bumper rings at their feet; a lipped steel bottom shelf at 0.22 with a stack of charts lying on it; a lipped top
    deck at 0.70 with a slanted file rack standing on its -X two thirds — a sloping floor (10 deg, down to the back)
    between two trapezoid end plates, a low front lip and a taller back — the charts standing in it leaning back, their
    tabs to the front (-Y); a bent tube handle with a dark grip over the +X end. Powder-coated light grey.

    What reads at 3-5 m: the low grey cart on its dark wheels, the slanted row of manila charts with its colour bands
    on top, the stack on the bottom shelf, the handle at one end.

    Loot (after the footprint is centred, Blender x; the model sits 1.9 mm lower than the numbers above): the top deck
    at z 0.698, clear for x 0.145..0.36, y -0.19..0.19; the bottom shelf at z 0.218, clear for x -0.03..0.36,
    y -0.19..0.19."""
    rng = random.Random(47)
    P = parts("Body", "AccentCastor", "AccentBumper", "AccentCap", "AccentGrip", *CHARTS)
    extra = []
    px, py = 0.405, 0.21
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * px, sy * py
            add(P, "Body", s.rbox((0.025, 0.025, 0.72 - 0.095), (x, y, (0.095 + 0.72) / 2), r=0.003, seg=1))
            add(P, "AccentBumper", rod((x, y, 0.095), (x, y, 0.132), 0.024, seg=10))
            castor(P, "AccentCastor", x, y, r=0.038, z_top=0.1, trail=-sy * 0.02)
            if sx < 0:                                     # the plastic caps on the -X posts (the +X ones carry the handle)
                add(P, "AccentCap", s.rbox((0.029, 0.029, 0.012), (x, y, 0.72 + 0.004), r=0.003, seg=1))
    lipped_tray(P, "Body", -0.42, 0.42, -0.225, 0.225, 0.22)
    lipped_tray(P, "Body", -0.42, 0.42, -0.225, 0.225, 0.70, lip=0.018)
    # ---- the handle: a bent tube rising out of the +X posts, a rubber grip across the top
    for sy in (-1, 1):
        add(P, "Body", s.rbox((0.03, 0.03, 0.03), (px, sy * py, 0.72), r=0.003, seg=1))    # the socket on the post
    add(P, "Body", bent([(px, -py, 0.71), (px, -py, 0.93), (px + 0.05, -py, 0.99), (px + 0.05, py, 0.99), (px, py, 0.93),
                         (px, py, 0.71)], 0.05, 0.0115))
    add(P, "AccentGrip", rod((px + 0.05, -0.15, 0.99), (px + 0.05, 0.15, 0.99), 0.0165, seg=10, bevel=0.004))
    # ---- the slanted rack on the top deck: x -0.40..0.16, its floor sloping 10 deg down to the back
    xa, xb = -0.40, 0.16
    tilt = -10 * DEG
    zc, ry = 0.736, 0.2                                   # the floor's middle height, its half-depth

    def zf(y):
        return zc + y * math.sin(tilt)

    for x in (xa, xb):                                    # the trapezoid end plates
        add(P, "Body", prism([(-ry - 0.004, 0.698), (ry + 0.004, 0.698), (ry + 0.004, zf(ry) + 0.13),
                              (-ry - 0.004, zf(-ry) + 0.05)], "X", x - 0.0025, x + 0.0025, bevel=0.0008))
    floor = s.rbox((xb - xa - 0.004, 2 * ry / math.cos(tilt), 0.003), (0, 0, 0), r=0.0)
    add(P, "Body", s.place(floor, ((xa + xb) / 2, 0.0, zc - 0.0015), (tilt, 0, 0)))
    lip_top = zf(-ry) + 0.047                            # (the front reaches down to the deck: no dark slot under the floor)
    add(P, "Body", s.rbox((xb - xa - 0.004, 0.003, lip_top - 0.698), ((xa + xb) / 2, -ry - 0.0015, (lip_top + 0.698) / 2), r=0.0),
        s.rbox((xb - xa - 0.004, 0.003, 0.13), ((xa + xb) / 2, ry + 0.0015, zf(ry) + 0.06), r=0.0))
    # the charts in it: a run along x, tilted with the floor about its front edge
    run_extra = []
    sub = {}
    chart_row(sub, rng, xa + 0.006, xb - 0.006, 0.0, 0.0, run_extra, fill=0.9, hmax=0.24, width=(0.06, 0.16))
    for name, bms in sub.items():
        for bm in bms:
            s.place(bm, (0.0, -ry + 0.004, zf(-ry) + 0.0005), (tilt, 0, 0))
        add(P, name, *bms)
    for bm in run_extra:
        s.place(bm, (0.0, -ry + 0.004, zf(-ry) + 0.0005), (tilt, 0, 0))
    extra += run_extra
    # ---- the bottom shelf: a stack of charts lying flat at -X, their tabs to the front, the labels in a row along it
    z = 0.22 - 0.001
    for k in range(6):
        t = rng.uniform(0.02, 0.04)
        yaw = rng.uniform(-5, 5) * DEG
        cx, cy = -0.2 + rng.uniform(-0.012, 0.012), -0.04 + rng.uniform(-0.01, 0.01)
        bms = [s.rbox((FOLDER_D, 0.24, t), (0.0, 0.0, t / 2), r=0.0)]
        add(P, "AccentManila", s.place(bms[0], (cx, cy, z), (0, 0, yaw)))
        x = -FOLDER_D / 2 + rng.uniform(0.02, 0.05)
        for j in range(3):
            w = rng.uniform(0.035, 0.05)
            c = rng.choice(TABS)
            add(P, c, s.place(s.rbox((w, 0.003, t - 0.004), (x + w / 2, -0.12, t / 2), r=0.0), (cx, cy, z), (0, 0, yaw)))
            x += w + 0.004
        z += t - 0.0008
    centre_footprint(P, extra)
    shift_all(P, extra, (0.0, 0.0, -0.0019))              # (the castors' 10-sided wheels down onto the floor)
    shapebake.detail("file_trolley", extra, waves=0.0002, wavy=("Body",))
    return export("file_trolley", P)


MODELS = {
    "chart_shelf": model_chart_shelf,
    "chart_shelf_double": model_chart_shelf_double,
    "file_trolley": model_file_trolley,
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
