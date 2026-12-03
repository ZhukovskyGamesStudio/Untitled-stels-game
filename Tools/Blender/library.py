"""The library's furniture modelled as the things they are (skill designed-model; the house language of office_tables.py,
office_shelves.py and home_kitchen.py): the reading table (PropKind.ReadingTable), the floor globe (Globe), the card
catalogue (CardCatalog), the study carrel (StudyCarrel) and the lectern (Lectern). They used to be made by
rooms_paper.py (reading table, globe) and rooms2_fun.py (card catalogue, carrel, lectern), whose book helpers this
script borrows (imported, never changed).

What makes library furniture read as made: solid oak with moulded edges that step (a top of two boards, a cornice, a
plinth), turned legs and posts that catch the lamp ring by ring, every big face framed or fielded, brass that marks the
working parts (lamp, label holders, the globe's meridian), and the printed things — books, the globe's map — that say
what the room is for.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/library.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx;
       SHAPEBAKE=reading_table,globe,card_catalog,study_carrel,lectern bakes their maps — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Object names are material roles: Body, Accent…, Trim…, Eye (glows).
The game's contract kept here:
- reading table: top at 0.76 (Furnisher lays loot at 0.765–0.77 within x ±0.7, y ±0.2: the lamps stand at the ends of
  the centre line, the books by the seats); its printed books are loose things, LooseBook0..2 (PropSpots: the game
  takes them off; UVs still on Art/Textures/Covers/printed.png); its lamps' glow is Eye (GlowLamp hangs the light over it).
- globe: the ball is the only Trim* part (material GlobeMap, UVs the map's longitude/latitude — PropPicturesTests).
- card catalogue: top at 1.30 (Furnisher's item at 1.305); its 35 drawers are fixed fronts of Body (nothing in it
  opens — no BodyDrawer{n}, as before).
- study carrel: desk top at 0.76 (item at 0.765, ~0.1 in front of the middle, x ±0.3: kept clear).
- lectern: the open book is a loose thing, LooseBook0 (PropSpots); the lectern itself is Body only.
"""
import math
import os
import random
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import printed  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from office_tables import raised_field  # noqa: E402  (a fielded panel on a face)
from rooms_fun import prism  # noqa: E402  (a polygon extruded along an axis)
from rooms_paper import book_stack, open_book, ring  # noqa: E402

E = 0.004   # how deep an attached piece goes into what carries it


def export(filename):
    """Every mesh of the scene, meshfix (it stands on the floor), the bounding box (Blender and Unity terms) and
    triangles printed, then the FBX into <root>/Props/."""
    import bpy
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    lo, hi, tris = Vector((1e9,) * 3), Vector((-1e9,) * 3), 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo, hi = Vector(map(min, lo, w)), Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: blender x {lo.x:.3f}..{hi.x:.3f} y {lo.y:.3f}..{hi.y:.3f} z {lo.z:.3f}..{hi.z:.3f}"
          f"  unity x {-hi.x:.3f}..{-lo.x:.3f} z {-hi.y:.3f}..{-lo.y:.3f}  tris {tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def parts(table):
    """name → shapes as objects (dict order kept); returns name → object."""
    return {name: s.part(name, bms) for name, bms in table.items() if bms}


# --------------------------------------------------------------------------- the reading table

LEG = 0.052   # half the side of the reading table's leg blocks


def turned_leg(x, y, under):
    """A library table's leg: a square block under the apron (its top `E` into the top's underside), a turned shaft —
    ring, long vase, beads — a square block at the stretchers and a turned bun foot."""
    block = s.rbox((2 * LEG, 2 * LEG, under + E - 0.58), (x, y, (0.58 + under + E) / 2), r=0.006, seg=1)
    shaft = s.lathe([(0.0, 0.165), (0.043, 0.165), (0.049, 0.18), (0.037, 0.2), (0.032, 0.24), (0.041, 0.3), (0.05, 0.36),
                     (0.043, 0.415), (0.033, 0.465), (0.037, 0.515), (0.047, 0.54), (0.037, 0.562), (0.044, 0.585),
                     (0.0, 0.585)], seg=10, loc=(x, y, 0))
    low = s.rbox((2 * LEG - 0.01, 2 * LEG - 0.01, 0.115), (x, y, 0.06 + 0.0575), r=0.005, seg=1)
    foot = s.lathe([(0.0, 0.0), (0.035, 0.0), (0.043, 0.012), (0.043, 0.035), (0.036, 0.065), (0.0, 0.065)], seg=10,
                   loc=(x, y, 0))
    return [block, shaft, low, foot]


def bankers_lamp(x, y, top):
    """A banker's lamp standing on `top`: a stepped brass base, a stem, a harp across carrying a cased-glass shade that
    lies along X (a D section: a dome over a flat underside) between two brass end caps, a pull chain. Returns
    (brass, shade, glow) — the glow is the opal underside of the shade (Eye)."""
    brass = [s.lathe([(0.0, 0.0), (0.075, 0.0), (0.076, 0.006), (0.07, 0.014), (0.045, 0.022), (0.02, 0.03),
                      (0.014, 0.036), (0.0, 0.037)], seg=14, loc=(x, y, top - 0.002)),
             s.rcyl(0.0075, 0.25, (x, y, top + 0.155), seg=10, r=0.002, bevel_seg=1)]
    zb = top + 0.31                                                     # the shade's flat underside
    brass.append(s.rbox((0.2, 0.012, 0.012), (x, y, top + 0.275), r=0.004, seg=1))            # the harp across
    for dx in (-1, 1):
        brass.append(s.rcyl(0.005, zb - top - 0.27 + 0.008, (x + dx * 0.09, y, (top + 0.27 + zb + 0.008) / 2), seg=8,
                            r=0.0015, bevel_seg=1))                                         # its arms, into the shade
    L, A, B = 0.25, 0.07, 0.065                                         # the shade: length, the dome's height and half depth

    def dshape(half, a, b, seg, flat=-0.005):
        bm = s.loft([(-half, a, b, 2.0), (half, a, b, 2.0)], seg=seg)
        s.place(bm, (0, 0, 0), (0, math.pi / 2, 0))                     # along X; a is up, b across
        for v in bm.verts:
            v.co.z = max(v.co.z, flat)                                  # the flat underside 5 mm under the axis
        return s.place(bm, (x, y, zb + 0.005))

    shade = dshape(L / 2, A, B, 24)
    caps = []
    for dx in (-1, 1):
        cap = dshape(0.004, A + 0.004, B + 0.004, 16, flat=-0.007)   # (2 mm under the shade's: no shared face)
        s.place(cap, (dx * (L / 2 - 0.001), 0, 0))
        caps.append(cap)
    brass += caps
    brass.append(s.rcyl(0.0016, 0.06, (x + 0.07, y - 0.05, zb - 0.028), seg=6, r=0.0005, bevel_seg=1))   # the pull chain
    brass.append(s.ball(0.006, (x + 0.07, y - 0.05, zb - 0.06), seg=6))
    glow = s.rbox((L - 0.03, 2 * B - 0.02, 0.006), (x, y, zb - 0.002), r=0.002, seg=1)
    return brass, [shade], [glow]


READING_BOOKS = (((-0.5, -0.31, 0.758), 0.0), ((0.5, 0.31, 0.758), math.pi))   # open, each before a seat
READING_STACK = (0.5, -0.32)                                                   # three closed ones, spines to the seat


def model_reading_table():
    """Library reading table 2.0 x 0.9 for four, top at 0.76 (the footprint and the top as before). Solid oak: a top of
    four planks (dark joints) in two stepped boards — a 28 mm board over a 22 mm one set 2 cm in, the moulded edge
    that draws the top's outline from across the room; an apron set 1 cm behind the legs with a bead along its foot; four
    turned legs (a square block under the apron, a vase and rings, a block at the floor rail, a bun foot) joined by an
    H stretcher of boards. Two brass banker's lamps with green cased shades at the ends of the centre line (their opal
    undersides glow: Eye), two open books before two seats and a stack of three before a third (printed; loose
    things of the game: LooseBook0, LooseBook1 the open ones, LooseBook2 the stack).

    What reads at 3–5 m: the thick pale top with its stepped edge and plank lines, the shadow under it, the ringed legs,
    the H at the floor, the two green shades and their pools of light."""
    top_z = 0.76
    upper = s.rbox((2.0, 0.9, 0.028), (0, 0, top_z - 0.014), r=0.009, seg=2)
    for y in (-0.225, 0.0, 0.225):
        s.groove(upper, "Y", y, 0.005, 0.0015)                         # the plank joints
    lower = s.rbox((1.96, 0.86, 0.022), (0, 0, top_z - 0.028 - 0.011 + 0.003), r=0.006, seg=2)
    under = top_z - 0.028 - 0.022 + 0.003                               # 0.713
    lx, ly = 0.83, 0.31
    body = [upper, lower]
    for sx in (-1, 1):
        for sy in (-1, 1):
            body += turned_leg(sx * lx, sy * ly, under)
    # the apron: 22 mm boards 12 cm deep, their faces 1 cm behind the legs', ends 5 mm into the legs, a bead at the foot
    ah = 0.12
    az = under + E - ah / 2
    for sy in (-1, 1):
        body.append(s.rbox((2 * lx - 2 * LEG + 0.01, 0.022, ah), (0, sy * (ly + LEG - 0.01 - 0.011), az), r=0.003, seg=1))
        body.append(s.rbox((2 * lx - 2 * LEG + 0.004, 0.012, 0.014), (0, sy * (ly + LEG - 0.01 - 0.004), under + E - ah + 0.004),
                           r=0.005, seg=1))
    for sx in (-1, 1):
        body.append(s.rbox((0.022, 2 * ly - 2 * LEG + 0.01, ah), (sx * (lx + LEG - 0.01 - 0.011), 0, az), r=0.003, seg=1))
        body.append(s.rbox((0.012, 2 * ly - 2 * LEG + 0.004, 0.014), (sx * (lx + LEG - 0.01 - 0.004), 0, under + E - ah + 0.004),
                           r=0.005, seg=1))
    # the H stretcher: end rails into the legs' low blocks, the long rail into the end rails (none shares a face)
    for sx in (-1, 1):
        body.append(s.rbox((0.04, 2 * ly - 2 * LEG + 0.02, 0.06), (sx * lx, 0, 0.115), r=0.006, seg=1))
    body.append(s.rbox((2 * lx, 0.03, 0.045), (0, 0, 0.115), r=0.006, seg=1))
    table = {"Body": body}
    brass, shades, glows = [], [], []
    for x in (-0.8, 0.8):
        b, sh, gl = bankers_lamp(x, 0.0, top_z)
        brass += b
        shades += sh
        glows += gl
    table["AccentLamp"] = brass
    table["AccentShade"] = shades
    table["Eye"] = glows
    parts(table)

    rng = random.Random(4102)
    stack = []
    book_stack(rng, READING_STACK[0], top_z, READING_STACK[1] - 0.11, 3, stack, stack)
    opened = [(Vector(loc[:2]), (Matrix.Translation(loc) @ Matrix.Rotation(yaw, 4, "Z")).inverted()) for loc, yaw in READING_BOOKS]
    sx, sy = READING_STACK

    def print_on(n, c, co):                      # the open books' pages, the stack's cloth fronts, paper edges
        for at, back in opened:
            if (Vector((c.x, c.y)) - at).length < 0.22:
                p = back @ co
                if p.z > 0.0085 and n.z > 0.8:
                    return printed.cell_uv(printed.PAGE_L if p.x < 0 else printed.PAGE_R,
                                           abs(p.x) / 0.17 if p.x > 0 else 1 - abs(p.x) / 0.17, p.y / 0.224 + 0.5)
                return printed.cell_uv(printed.PAPER if p.z > 0.0085 else printed.CLOTH, p.x * 2 + 0.5, p.y * 2 + 0.5)
        if n.z > 0.8:
            return printed.cell_uv(printed.BOOK, 0.5 - (co.y - sy) / 0.2, 0.5 + (co.x - sx) / 0.24)
        return printed.cell_uv(printed.CLOTH if n.y < -0.6 else printed.PAPER, co.x - sx + 0.5, co.y - sy + 0.5)
    # the books are loose things of the game (PropSpots takes them off and now and then puts a real book there): each
    # open book a spot, the stack one spot (a book lies on the table, not in the air); the top is baked without them
    for k, (loc, yaw) in enumerate(READING_BOOKS):
        printed.paint(s.part(f"LooseBook{k}", open_book(loc, yaw)), print_on)
    printed.paint(s.part(f"LooseBook{len(READING_BOOKS)}", stack), print_on)
    shapebake.SWAPPED["reading_table"] = ("Loose",)
    # the screws of the lamps' bases, the dowels pinning the apron into the legs
    extra = []
    for x in (-0.8, 0.8):
        extra += shapebake.rivets([(x + 0.05 * math.cos(a), 0.05 * math.sin(a), top_z + 0.0175) for a in (0.6, 2.7, 4.8)],
                                  "Z", r=0.003, h=0.0006)
    for sx_ in (-1, 1):
        for sy_ in (-1, 1):
            extra += shapebake.rivets([(sx_ * lx + d, sy_ * (ly + LEG), under - 0.03) for d in (-0.02, 0.02)], "Y" if sy_ > 0 else "-Y",
                                      r=0.005, h=0.0006)
    shapebake.detail("reading_table", extra, waves=0.0003, wavy=("Body",))
    return export("reading_table")


# --------------------------------------------------------------------------- the floor globe

def model_globe():
    """Library floor globe, 0.6 across, 1.0 tall (the footprint and the ball as before: a 0.5 m ball whose axis leans
    23.5°). A vertical brass meridian ring round the ball carries its axis pins and an hour circle at the north pole; the
    meridian stands in notches of a wide wooden horizon ring with a pale paper band inlaid in its top (the calendar
    ring) and rests below in a cradle on a turned urn post. Four curved legs carry the horizon ring, standing in
    brass cups, tied by a cross stretcher with a turned hub and a brass compass rose on it.

    What reads at 3–5 m: the printed ball (Trim, the map), the bright brass hoop round it, the pale band of the
    horizon, the four swept legs and the cross at the floor."""
    zc, tilt = 0.72, math.radians(23.5)
    t_h = 0.035
    body = [ring(0.295, 0.262, t_h, (0, 0, zc), seg=32, r=0.006)]
    feet = []
    for k in range(4):
        a = math.radians(45 + 90 * k)
        c, sn = math.cos(a), math.sin(a)
        pts = [(r * c, r * sn, z) for r, z in ((0.235, 0.02), (0.205, 0.22), (0.228, 0.48), (0.279, zc - t_h / 2 + 0.006))]
        body.append(s.tube(pts, 0.031, res=1, radii=[0.62, 1.0, 0.7, 1.05], segments_per=4))
        knee = s.rbox((0.056, 0.05, 0.07), (0, 0, 0), r=0.008, seg=1, taper=(1.25, 1.2))           # the knee under the ring
        body.append(s.place(knee, (0.279 * c, 0.279 * sn, zc - t_h / 2 - 0.03), (0, 0, a)))
        feet.append(s.rcyl(0.029, 0.032, (0.235 * c, 0.235 * sn, 0.016), seg=10, r=0.004, bevel_seg=1))
    # the cross stretcher: two boards crossing (different depths: no shared face), into the legs
    for a, h in ((45, 0.026), (-45, 0.032)):
        body.append(s.rbox((0.44, 0.03, h), (0, 0, 0.17), r=0.005, seg=1, rot=(0, 0, math.radians(a))))
    body.append(s.lathe([(0.0, 0.13), (0.04, 0.13), (0.048, 0.15), (0.044, 0.19), (0.036, 0.206), (0.0, 0.206)], seg=14))   # the hub
    body.append(s.lathe([(0.0, 0.2), (0.026, 0.2), (0.018, 0.24), (0.024, 0.27), (0.042, 0.32), (0.04, 0.36),
                         (0.022, 0.395), (0.03, 0.41), (0.024, 0.432), (0.0, 0.432)], seg=12))                     # the urn post
    body.append(s.rbox((0.06, 0.05, 0.035), (0, 0, 0.445), r=0.006, seg=1))                                         # the cradle
    table = {"Body": body}
    table["AccentHorizon"] = [ring(0.288, 0.27, 0.004, (0, 0, zc + t_h / 2 + 0.0005), seg=32, r=0.0)]              # the paper band
    meridian = ring(0.281, 0.263, 0.02, (0, 0, zc), axis="Y", seg=36, r=0.003)
    d = Vector((math.sin(tilt), 0, math.cos(tilt)))
    brass = [meridian]
    for sg in (-1, 1):
        p = d * (sg * 0.256)
        brass.append(s.rcyl(0.006, 0.03, (p.x, 0, zc + p.z), seg=8, r=0.002, bevel_seg=1, rot=(0, tilt, 0)))       # axis pins
    hc = d * 0.282
    brass.append(s.rcyl(0.032, 0.004, (hc.x, 0, zc + hc.z), seg=20, r=0.0012, bevel_seg=1, rot=(0, tilt, 0)))       # hour circle
    kb = d * 0.291
    brass.append(s.ball(0.009, (kb.x, 0, zc + kb.z), seg=10))
    brass += feet
    brass.append(s.rcyl(0.046, 0.006, (0, 0, 0.206), seg=20, r=0.0015, bevel_seg=1))                                 # the compass rose
    table["Accent"] = brass
    parts(table)

    ball = s.ball(0.25, (0, 0, 0), seg=28)
    s.place(ball, (0, 0, zc), (0, tilt, 0))
    globe = s.part("Trim", [ball])
    north = Vector((math.sin(tilt), 0, math.cos(tilt)))
    east0 = Vector((math.cos(tilt), 0, -math.sin(tilt)))
    side = north.cross(east0)

    def lonlat(p):
        q = (p - Vector((0, 0, zc))).normalized()
        return (math.atan2(q.dot(side), q.dot(east0)) / (2 * math.pi) + 0.5,
                math.asin(max(-1.0, min(1.0, q.dot(north)))) / math.pi + 0.5)

    def rule(n, c, co):                                                  # the map (Art/Textures/Covers/globe.png), whole round it
        u, v = lonlat(co)
        uc, _ = lonlat(c)
        if u - uc > 0.5:
            u -= 1.0
        elif uc - u > 0.5:
            u += 1.0
        return u, v
    printed.paint(globe, rule)
    # the compass rose's points and the meridian's degree marks: low plates on their faces
    extra = []
    for k in range(8):
        a = math.pi / 4 * k
        ln = 0.034 if k % 2 == 0 else 0.022
        extra.append(s.place(shapebake.plate((0.006, ln), (0, ln / 2, 0), axis="Z", r=0.002, proud=0.0006),
                             (0, 0, 0.209), (0, 0, a)))
    shapebake.detail("globe", extra, waves=0.0)
    return export("globe")


# --------------------------------------------------------------------------- the card catalogue

CAT_COLS, CAT_ROWS = 5, 7


def model_card_catalog():
    """Library card catalogue 0.8 x 0.46 x 1.3 (the footprint and the top as before: Furnisher lays its item on the top
    at 1.305; nothing in it opens). An oak cabinet of 5 x 7 drawers for index cards (each front 126 x 100 mm, as the
    real ones for 3 x 5 inch cards) set in a face frame — 4 mm dark gaps round every front, the frame 1 cm behind them;
    a brass label holder with its white card and a brass cup pull on each drawer, the rod-lock button under it (baked);
    a top board with a cove under it, a base moulding, fielded sides; the cabinet on a stand of tapered legs in brass
    ferrules with an apron and a pull-out reference slide.

    What reads at 3–5 m: the grid of dark lines, the rows of bright brass and white labels, the stepped top and base,
    the open stand under it."""
    X = 0.38                                       # the case's half width
    yf = -0.192                                    # the case's front, behind the frame
    zb, zt = 0.385, 1.27                           # the case's bottom and top
    body = [s.rbox((2 * X, 0.215 - yf, zt - zb), (0, (0.215 + yf) / 2, (zb + zt) / 2), r=0.006, seg=1)]
    body.append(s.rbox((0.8, 0.46, 0.03), (0, 0, 1.285), r=0.009, seg=2))                         # the top 1.27..1.30
    body.append(s.rbox((0.78, 0.44, 0.02), (0, 0.01, 1.262), r=0.007, seg=2))                     # the cove under it
    body.append(s.rbox((0.78, 0.44, 0.03), (0, 0.01, zb), r=0.006, seg=2))                        # the base moulding
    body.append(s.rbox((0.796, 0.456, 0.016), (0, 0.002, zb - 0.02), r=0.005, seg=2))             # its lower step
    for sx in (-1, 1):                                                                             # fielded sides
        body.append(raised_field((0.33, 0.74), (sx * X, 0.012, (zb + zt) / 2), axis="X" if sx > 0 else "-X", proud=0.005))
    # the face frame: outer stiles, the top and bottom rails, inner stiles 12 mm, inner rails 12 mm 1 mm behind them
    f_front = -0.206
    st, rl = 0.012, 0.012
    x_in = X - 0.022
    z_lo, z_hi = zb + 0.03, zt - 0.03
    frame = []
    def board(x0, x1, y0, y1, z0, z1, r=0.0):
        return s.rbox((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), r=r, seg=1)

    for sx in (-1, 1):                             # (backs in the case at three depths: no two faces share a plane)
        frame.append(board(sx * X - 0.022 if sx > 0 else -X, X if sx > 0 else -X + 0.022, f_front, yf + 0.002, zb, zt, r=0.003))
    for z0, z1 in ((zb, z_lo), (z_hi, zt)):
        frame.append(board(-x_in - 0.002, x_in + 0.002, f_front + 0.001, yf + 0.003, z0, z1))
    w_o = (2 * x_in - (CAT_COLS - 1) * st) / CAT_COLS
    h_o = (z_hi - z_lo - (CAT_ROWS - 1) * rl) / CAT_ROWS
    for i in range(1, CAT_COLS):
        x = -x_in + i * (w_o + st) - st / 2
        frame.append(board(x - st / 2, x + st / 2, f_front, yf + 0.0025, z_lo - 0.002, z_hi + 0.002))
    for j in range(1, CAT_ROWS):
        z = z_lo + j * (h_o + rl) - rl / 2
        frame.append(board(-x_in - 0.002, x_in + 0.002, f_front + 0.001, yf + 0.003, z - rl / 2, z + rl / 2))
    body += frame
    # the drawers: fronts 3 mm proud of the frame, 4 mm gaps, their backs 3 mm into the case
    gap = 0.004
    fw, fh = w_o - 2 * gap, h_o - 2 * gap
    face = f_front - 0.003
    brass, labels, extra = [], [], []
    for i in range(CAT_COLS):
        x = -x_in + w_o / 2 + i * (w_o + st)
        for j in range(CAT_ROWS):
            z = z_lo + h_o / 2 + j * (h_o + rl)
            body.append(s.rbox((fw, yf + 0.003 - face, fh), (x, (face + yf + 0.003) / 2, z), r=0.004, seg=1))
            brass.append(s.rbox((0.058, 0.004, 0.03), (x, face - 0.002 + E / 2, z + 0.022), r=0))            # label holder
            labels.append(s.rbox((0.048, 0.004, 0.021), (x, face - 0.0025 + E / 2, z + 0.022), r=0))        # its card
            zp = z - 0.021
            brass.append(prism([(face + 0.002, zp + 0.009), (face + 0.002, zp - 0.008), (face - 0.016, zp - 0.008),
                                (face - 0.012, zp + 0.003)], "X", x - 0.026, x + 0.026))                   # cup pull
            extra += shapebake.rivets([(x, face, z - 0.041)], "-Y", r=0.0045, h=0.0012)                     # rod-lock button
    # the stand: an apron under the base moulding, a reference slide in its front, tapered legs in brass ferrules
    body.append(s.rbox((0.72, 0.38, 0.09), (0, 0.015, 0.33), r=0.005, seg=1))                       # 0.285..0.375
    body.append(s.rbox((0.56, 0.02, 0.026), (0, -0.18, 0.33), r=0.004, seg=1))                      # the slide's lip
    for sx in (-1, 1):
        brass.append(s.rcyl(0.009, 0.02, (sx * 0.2, -0.195, 0.33), axis="Y", seg=10, r=0.003, bevel_seg=1))   # its knobs
    for x in (-0.325, 0.325):
        for y in (-0.135, 0.165):
            body.append(s.rbox((0.036, 0.036, 0.29), (x, y, 0.145 + 0.002), r=0.005, seg=1, taper=(1.55, 1.55)))
            brass.append(s.rcyl(0.021, 0.03, (x, y, 0.015), seg=8, r=0.003, bevel_seg=1))
    parts({"Body": body, "Accent": brass, "AccentLabel": labels})
    shapebake.detail("card_catalog", extra, waves=0.0002, wavy=("Body",))
    return export("card_catalog")


# --------------------------------------------------------------------------- the study carrel

def carrel_end():
    """The (y, z) outline of a carrel's end panel: to the floor at the front and back, its top at 1.3 over the back
    half, its front edge sweeping down in a quarter ellipse to the desk's height."""
    pts = [(-0.34, 0.012), (0.35, 0.012), (0.35, 1.3), (0.02, 1.3)]
    for k in range(1, 8):
        t = math.pi / 2 * (1 - k / 8)
        pts.append((0.02 - 0.36 * math.cos(t), 0.86 + 0.44 * math.sin(t)))
    pts.append((-0.34, 0.86))
    return pts


def model_study_carrel():
    """Library study carrel 1.0 x 0.7 for one (the footprint and the desk at 0.76 as before: Furnisher lays an item on
    the desk in front of the middle). Two 30 mm oak end panels to the floor on dark glides, their front edges sweeping
    down to the desk, a kick line and the desk's line grooved round them; a 32 mm oak desk top between them; at the back a privacy panel — an
    oak rail top and bottom framing a fabric tack panel set 1 cm back, two notes pinned on it — an oak shelf over it
    with a task light under the shelf (its diffuser glows: Eye), a power module at the back of the desk and an oak
    modesty panel under it.

    What reads at 3–5 m: the two curved oak ends framing a dark-fabric hollow, the pale desk line, the shelf and the
    strip of light under it."""
    trim = [prism(carrel_end(), "X", x0, x0 + 0.03, bevel=0.008) for x0 in (-0.5, 0.47)]
    for end in trim:
        s.groove(end, "Z", 0.11, 0.006, 0.003)                                                    # the kick line
        s.groove(end, "Z", 0.744, 0.006, 0.003)                                                   # the desk's line
    trim.append(s.rbox((0.944, 0.69, 0.032), (0, 0.0, 0.744), r=0.01, seg=2))                       # the desk 0.728..0.76
    trim.append(s.rbox((0.944, 0.03, 0.05), (0, 0.325, 1.265), r=0.005, seg=2))                     # the top rail
    trim.append(s.rbox((0.944, 0.03, 0.04), (0, 0.325, 0.778), r=0.005, seg=2))                     # the bottom rail
    trim.append(s.rbox((0.944, 0.22, 0.025), (0, 0.22, 1.17), r=0.006, seg=2))                      # the shelf
    trim.append(s.rbox((0.944, 0.02, 0.5), (0, 0.30, 0.48), r=0.004, seg=1))                        # the modesty panel
    body = [s.rbox((0.944, 0.018, 0.446), (0, 0.329, 1.019), r=0.003, seg=1)]                       # the tack panel
    notes = [s.rbox((0.15, 0.002, 0.21), (-0.22, 0.3195, 1.02), r=0, rot=(0, math.radians(4), 0)),
             s.rbox((0.1, 0.002, 0.1), (0.05, 0.3195, 1.1), r=0, rot=(0, math.radians(-6), 0))]
    light = [s.rbox((0.6, 0.055, 0.03), (0, 0.17, 1.1435), r=0.008, seg=2)]
    eye = [s.rbox((0.57, 0.035, 0.006), (0, 0.165, 1.1285), r=0.002, seg=1)]
    power = [s.rbox((0.28, 0.06, 0.035), (0.22, 0.27, 0.775), r=0.006, seg=2)]
    glides = [s.rcyl(0.018, 0.016, (sx * 0.485, y, 0.008), seg=10, r=0.003, bevel_seg=1) for sx in (-1, 1) for y in (-0.3, 0.3)]
    parts({"Body": body, "Trim": trim, "AccentLight": light, "AccentPower": power, "AccentGlide": glides,
           "AccentNote": notes, "Eye": eye})
    # the sockets and the switch of the power module, the screws holding the light
    extra = [shapebake.plate((0.032, 0.022), (0.15 + k * 0.06, 0.24, 0.775), axis="-Y", r=0.003, proud=0.0008) for k in range(3)]
    extra += shapebake.rivets([(x, 0.17, 1.1585) for x in (-0.25, 0.25)], "-Z", r=0.004, h=0.0008)
    shapebake.detail("study_carrel", extra, waves=0.0002, wavy=("Trim",))
    return export("study_carrel")


# --------------------------------------------------------------------------- the lectern

def model_lectern():
    """Reading lectern 0.5 x 0.5 x 1.2 (the footprint and the desk as before). Oak: a moulded plinth on four bun feet
    and a stepped base, a tapered square column 18 cm across, five flutes on every face, between a collar with a
    torus step and a two-step capital with an astragal band under it, a desk
    box carrying the sloped reading board (20°) with a raised book ledge along its front, an open book on it (a loose
    thing of the game: LooseBook0).

    What reads at 3–5 m: the plinth's two steps at the floor, the fluted column catching the lamp in lines, the heavy
    slanted board with the pale open book on it."""
    a = math.radians(20)
    R = Matrix.Rotation(a, 3, "X")
    C = Vector((0, 0, 1.112))

    def on_board(p):
        return tuple(C + R @ Vector(p))

    def z_under(y):
        return C.z - 0.015 / math.cos(a) + math.tan(a) * y

    body = [s.lathe([(0.0, 0.0), (0.026, 0.0), (0.032, 0.012), (0.031, 0.026), (0.022, 0.037), (0.0, 0.037)], seg=12,
                    loc=(x, y, 0)) for x in (-0.19, 0.19) for y in (-0.19, 0.19)]
    body.append(s.rbox((0.46, 0.46, 0.05), (0, 0, 0.06), r=0.014, seg=2))                       # the plinth 0.035..0.085
    body.append(s.rbox((0.34, 0.34, 0.045), (0, 0, 0.105), r=0.01, seg=2))                      # the step 0.0825..0.1275
    col = s.rbox((0.18, 0.18, 0.80), (0, 0, 0.52), r=0.014, seg=2, vertical_only=True, taper=(0.92, 0.92))
    for v in (-0.05, -0.025, 0.0, 0.025, 0.05):
        s.groove(col, "X", v, 0.008, 0.004)
        s.groove(col, "Y", v, 0.008, 0.004)
    body.append(col)
    body.append(s.rbox((0.22, 0.22, 0.035), (0, 0, 0.15), r=0.008, seg=2))                      # the collar
    body.append(s.rbox((0.198, 0.198, 0.022), (0, 0, 0.178), r=0.008, seg=2))                   # its torus step
    body.append(s.rbox((0.18, 0.18, 0.016), (0, 0, 0.845), r=0.006, seg=2))                     # the astragal
    body.append(s.rbox((0.19, 0.19, 0.03), (0, 0, 0.9), r=0.008, seg=2))                        # the capital
    body.append(s.rbox((0.24, 0.24, 0.03), (0, 0, 0.926), r=0.008, seg=2))
    body.append(prism([(-0.19, 0.938), (0.19, 0.938), (0.19, z_under(0.19) + 0.006), (-0.19, z_under(-0.19) + 0.006)],
                      "X", -0.21, 0.21, bevel=0.008))                                              # the desk box
    body.append(s.rbox((0.44, 0.012, 0.018), (0, -0.195, 0.95), r=0.004, seg=1))                # a bead under its front
    body.append(raised_field((0.34, 0.05), (0, -0.19, 0.99), axis="-Y", proud=0.005))            # a field on its front
    body.append(s.rbox((0.5, 0.42, 0.03), tuple(C), r=0.008, seg=2, rot=(a, 0, 0)))             # the reading board
    body.append(s.rbox((0.5, 0.032, 0.05), on_board((0, -0.192, 0.015 + 0.025 - 0.005)), r=0.008, seg=2,
                       rot=(a, 0, 0)))                                                              # the book ledge
    # the open book is a loose thing of the game (LooseBook0: PropSpots takes it off and now and then puts a real book
    # there); the board is baked as if it were not there
    book = open_book((0, 0, 0), 0, w=0.36, d=0.26)
    for b in book:
        s.place(b, on_board((0, 0.02, 0.015 - 0.002)), (a, 0, 0))
    parts({"Body": body, "LooseBook0": book})
    shapebake.SWAPPED["lectern"] = ("Loose",)
    shapebake.detail("lectern", [], waves=0.0002, wavy=("Body",))
    return export("lectern")


MODELS = {
    "reading_table": model_reading_table,
    "globe": model_globe,
    "card_catalog": model_card_catalog,
    "study_carrel": model_study_carrel,
    "lectern": model_lectern,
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
