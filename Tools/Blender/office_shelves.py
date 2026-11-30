"""Open shelving modelled as the things they are (skill designed-model; the house language of office_storage.py /
office_storage2.py): the office bookcase (PropKind.Bookshelf), the library bookcase (PropKind.TallBookcase) and the
boltless steel shelving of the storerooms (PropKind.MetalShelving).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/office_shelves.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=bookshelf,tall_bookcase,metal_shelving bakes their maps
      with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot, X mirrored). Object names are material roles.

The bookcases' contract (keep it): the game hides their own books — every part whose name begins with Accent or Trim
(AssetBuilder.Variants.ShelfBooks: PropVariants.Own; shapebake.SWAPPED bakes the rest as if they were not there) — and
stands printed books on the boards it finds in the Body parts' upward faces (Variants.Shelves: faces grouped by the
centimetre, a board is a group nearly as wide as the case and deeper than 18 cm; the clear height is the next board's top
less 4 cm). So everything that is not a book is Body, and the board tops stay where they were: the office bookcase
0.04 / 0.52 / 1.02 / 1.52 under its top at 2.0 (where the game stood them on the old
model's boards: it rounds to the centimetre), the library bookcase CASE_SHELVES under a board at 2.088 hidden in
the cornice (Furnisher.BookcaseLevels puts loot on 0.56 / 0.97 / 1.38). The steel shelving's deck tops stay 0.129,
0.609, 1.089, 1.569, 2.069 (Furnisher.StorageDecks: 0.61, 1.09, 1.57). They used to be made by generate_models.py
(bookshelf), rooms_paper.py (tall_bookcase) and rooms2_tech.py (metal_shelving), whose helpers this script borrows.
"""
import math
import os
import random
import sys

import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


def export(filename, parts):
    """The parts (name → shapes) as objects (dict order: Body first, it is the frame PropVariants reads), meshfix
    (furniture stands on the floor), then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms) for name, bms in parts.items()]
    for o in bpy.context.scene.objects:                     # parts made elsewhere (machines.plates: Print)
        if o.type == "MESH" and o not in objs:
            objs.append(o)
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def blk(x0, x1, y0, y1, z0, z1, r=0.002, seg=1):
    """A board or block by its extents."""
    return s.rbox((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), r=r, seg=seg)


def prism_z(profile, z0, z1, r=0.0008, seg=1):
    """A solid of the (x, y) profile polygon from z0 to z1, its long edges softened (a steel angle)."""
    bm = bmesh.new()
    a = [bm.verts.new((x, y, z0)) for x, y in profile]
    b = [bm.verts.new((x, y, z1)) for x, y in profile]
    n = len(profile)
    for k in range(n):
        bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bm.faces.new(a[::-1])
    bm.faces.new(b)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    s.bevel_edges(bm, r, seg, angle=30)
    return bm


# --------------------------------------------------------------------------- the office bookcase

BOOKSHELF_TOPS = (0.04, 0.52, 1.02, 1.52)   # the board tops the printed books stand on (the case's top: 2.0)


def binder(x, w, h, d, z, yf, ring=True, lean=0.0, pivot=None):
    """A lever-arch file standing spine out: a board-covered box with rounded edges, a label holder in the spine's upper
    half and the finger hole's ring below it. lean tips it about the Y axis round pivot (x, z)."""
    out = [s.rbox((w, d, h), (x, yf + d / 2, z - 0.002 + h / 2), r=0.004, seg=1)]
    out.append(s.rbox((w * 0.66, 0.004, h * 0.34), (x, yf - 0.0012, z + h * 0.62), r=0.0))
    if ring:                               # the finger hole's metal-rimmed ring (an 8-sided flat washer: own books are rarely seen)
        import rooms_paper as rp
        out.append(rp.ring(min(0.016, w * 0.32), min(0.0105, w * 0.2), 0.004, (x, yf - 0.0005, z + h * 0.24), axis="Y",
                           seg=8, r=0.0))
    if lean:
        px, pz = pivot
        for b in out:
            s.place(b, (-px, 0, -pz))
            s.place(b, (px, 0, pz), (0, lean, 0))
    return out


def magazine_file(x, w, h, d, z, yf):
    """A magazine file, spine out: the spine full height, the open side cut down at a slant toward the back."""
    bm = s.rbox((w, d, h), (x, yf + d / 2, z - 0.002 + h / 2), r=0.003, seg=1)
    cut = s.rbox((w + 0.02, d * 1.4, h), (x, yf + d * 0.95, z + h * 0.55 + h / 2), r=0, rot=(math.radians(-38), 0, 0))
    bm = s.boolean(bm, cut)
    s.bevel_edges(bm, 0.0015, 1, angle=40)
    return bm


def model_bookshelf():
    """Office bookcase 1.0 x 0.36 x 2.0 (the footprint, height and board tops as before: AssetBuilder.Variants stands
    the printed books on the boards). Flat-pack melamine-faced chipboard in a light oak décor, the way such bookcases
    are made: two 25 mm sides from the floor up with 2 mm edge banding, a 24 mm top with a rounded-over edge on a bead
    strip (a stepped edge profile), overhanging the sides by 6 mm and the front by 11 mm (its shadow line), a fixed middle shelf and a fixed bottom board low on a plinth strip set 2.6 cm back (a dark slot at the
    floor), two adjustable shelves set 18 mm back from the sides' faces (a step of shadow on each), a pale 8 mm
    hardboard back let into the sides' rebate (same Body: the game paints one wood — its own colour is the light back
    of every compartment in the baked occlusion). Only in the baked maps: the steel shelf pins under the adjustable
    shelves, the cam-lock discs of the fixed boards on the sides' insides.

    The own files (Accent: lever-arch files with ring and label, magazine files, a lying pile; seen only where a style
    shows its own bookcase) are swapped out by the game.

    What reads at 3–5 m: the light frame with its thick top and its 4 compartments, the shadow under the top, the
    stepped-back shelf edges against the sides, the dark slot at the floor."""
    t, x_out = 0.025, 0.494                # the sides
    xi = x_out - t                         # their inner faces
    y_front, y_back = -0.168, 0.176        # the sides' front and back edges (the footprint is ±0.18)
    yb0, yb1 = 0.160, 0.168                # the hardboard back, in an 8 mm rebate
    body = []
    for sx in (-1, 1):
        body.append(blk(sx * x_out - (t if sx > 0 else 0), sx * x_out + (t if sx < 0 else 0), y_front, y_back, 0.0, 1.996,
                        r=0.002, seg=2))
    # the top: a 24 mm board with a rounded-over edge on a bead strip set 3 mm back under its front and ends (a stepped
    # edge profile, not a square slab); only narrow strips under it, so the game finds no board there
    body.append(blk(-0.5, 0.5, -0.179, 0.178, 1.976, 2.0, r=0.008, seg=3))
    body.append(blk(-0.497, 0.497, -0.176, -0.146, 1.962, 1.977, r=0.004, seg=2))               # the bead, front
    for sx in (-1, 1):                                                                           # and ends
        body.append(blk(min(sx * 0.467, sx * 0.497), max(sx * 0.467, sx * 0.497), -0.176, 0.175, 1.962, 1.977,
                        r=0.004, seg=2))
    body.append(blk(-xi - 0.004, xi + 0.004, yb0, yb1, 0.014, 1.976))                           # the back
    body.append(blk(-xi - 0.004, xi + 0.004, y_front + 0.006, yb0 + 0.002, 0.012, 0.04, r=0.002, seg=2))  # bottom board
    body.append(blk(-xi - 0.004, xi + 0.004, -0.146, yb0 + 0.002, 0.0, 0.014, r=0.001))         # the plinth strip
    body.append(blk(-xi - 0.004, xi + 0.004, y_front + 0.006, yb0 + 0.002, 0.995, 1.02, r=0.002, seg=2))  # fixed middle
    for top in (0.52, 1.52):                                                                     # adjustable shelves
        body.append(blk(-xi - 0.003, xi + 0.003, y_front + 0.018, yb0 + 0.002, top - 0.025, top, r=0.002, seg=2))
    parts = {"Body": body}

    rng = random.Random(3907)
    acc = []
    yf = y_front + 0.022                   # the files' spines, 1 cm behind the shelves' edges
    x0, x1 = -xi + 0.012, xi - 0.012
    # shelf 0: magazine files, a gap, lever-arch files; shelf 1: a full row, the last leaning; shelf 2: files, a lying
    # pile; shelf 3: half a row, the last leaning on the side
    for k, z in enumerate(BOOKSHELF_TOPS):
        x = x0 + rng.uniform(0.0, 0.02)
        if k == 0:
            for _ in range(4):
                w = 0.078
                acc.append(magazine_file(x + w / 2, w, 0.31, 0.245, z, yf))
                x += w + 0.004
            x += 0.07
        stop = {0: x1, 1: x1 - 0.09, 2: x1 - 0.31, 3: 0.12}[k]
        last = None
        while True:
            w = rng.choice((0.08, 0.08, 0.055))
            if x + w > stop:
                break
            acc += binder(x + w / 2, w, 0.318, 0.285, z, yf + rng.uniform(0, 0.008), ring=w > 0.06 and rng.random() < 0.35)
            last = (x + w, w)
            x += w + rng.uniform(0.002, 0.006)
        if k in (1, 3) and last:            # one tipped against the row (or the side), its foot on the shelf
            w = 0.08
            ang = math.radians(14 if k == 1 else 18)
            px = last[0] + 0.003 + w
            acc += binder(px - w / 2, w, 0.318, 0.285, z, yf, ring=True, lean=ang, pivot=(px, z))
        if k == 2:                          # a pile of files lying flat
            ztop = z
            for j in range(3):
                h = 0.06 if j else 0.08
                b = s.rbox((0.30, 0.27, h), (x1 - 0.17 + rng.uniform(-0.01, 0.01), yf + 0.14, ztop - 0.002 + h / 2),
                           r=0.004, seg=1, rot=(0, 0, rng.uniform(-0.05, 0.05)))
                acc.append(b)
                ztop += h - 0.002
    parts["Accent"] = acc

    # only in the baked maps: shelf pins under the adjustable shelves, cam-lock discs of the fixed boards
    extra = []
    for top in (0.52, 1.52):
        for sx in (-1, 1):
            extra += shapebake.rivets([(sx * xi, y, top - 0.031) for y in (-0.13, 0.12)], "X" if sx < 0 else "-X",
                                      r=0.0035, h=0.0012)
    for zc in (0.026, 1.0075, 1.96):
        for sx in (-1, 1):
            extra += shapebake.rivets([(sx * xi, y, zc + (0.02 if zc < 0.5 else -0.02 if zc > 1.5 else -0.03))
                                       for y in (-0.12, 0.1)], "X" if sx < 0 else "-X", r=0.0075, h=0.0012)
    shapebake.detail("bookshelf", extra, waves=0.0002, wavy=("Body",))
    return export("bookshelf", parts)


# --------------------------------------------------------------------------- the library bookcase

CASE_SHELVES = (0.15, 0.56, 0.97, 1.38, 1.79)  # shelf tops (rooms_paper.CASE_SHELVES); the books stand on them


def model_tall_bookcase():
    """Library bookcase 1.0 x 0.35 x 2.2 (footprint, height and shelf tops as before). Stained solid wood, built like a
    library case: a carcass of 26 mm sides on a moulded plinth (a toe recess under an ogee), a face frame in front of
    it — two 50 mm stiles, each with a pair of flutes, and a frieze rail under the cornice — that overlaps the opening
    by 2 cm on each side, so the shelves' ends hide behind it; five shelves with a 40 mm lipping on the front edge (a
    deep, solid edge with a shadow under it), a back of vertical tongue-and-groove boards (V-joints) on a plain backing sheet, and a stepped
    cornice with a cove and a bead, overhanging the face frame by 2.5 cm (3 cm at the sides); plinth and
    cornice have square mitred corners. Everything wood is Body (the game finds the
    shelves in it); only the shelf pins are in the baked maps.

    The own books (Accent, contrasting ones Trim: rows of varying height, a few leaning, small piles) are swapped out by
    the game for the printed ones (rooms_paper's book helpers, same seed).

    What reads at 3–5 m: the dark case with its heavy base and crown, the fluted stiles framing five deep shelves whose
    thick edges carry the light, the boarded back between the books."""
    back = 0.175
    side_x0, side_x1 = 0.444, 0.470        # the sides' inner and outer faces (abs x)
    frame_y0, frame_y1 = -0.150, -0.130    # the face frame's front and back
    body = []
    for sx in (-1, 1):
        body.append(blk(min(sx * side_x0, sx * side_x1), max(sx * side_x0, sx * side_x1), frame_y1 - 0.004, back,
                        0.12, 2.088, r=0.003, seg=1))   # (their tops in the crown, level with the top's)
        stile = blk(min(sx * 0.422, sx * 0.472), max(sx * 0.422, sx * 0.472), frame_y0, frame_y1, 0.125, 2.06,
                    r=0.003, seg=2)
        for f in (-0.011, 0.011):                                              # a pair of flutes
            s.groove(stile, "X", sx * 0.447 + f, 0.007, 0.0028)
        body.append(stile)
    body.append(blk(-0.426, 0.426, frame_y0, frame_y1, 2.0, 2.062, r=0.003, seg=2))      # the frieze rail
    # the back: boards with V-joints, let into the sides
    pitch = (2 * side_x0 + 0.008) / 9      # nine boards, each with chamfered edges: the V-joints (front and back alike)
    for k in range(9):
        bx = -side_x0 - 0.004 + pitch * (k + 0.5)
        body.append(s.rbox((pitch + 0.0015, 0.012, 1.945), (bx, 0.164, 0.125 + 1.945 / 2), r=0.003, seg=1))
    # and a plain backing sheet behind them, let in between the sides: from behind (or at a grazing lamp) nine V-joints
    # read as a dense grid of plank lines; inside, between the books, the boards stay
    body.append(blk(-side_x0 - 0.002, side_x0 + 0.002, 0.1695, 0.1745, 0.125, 2.07, r=0.001))
    yf = frame_y1 + 0.002                  # the shelves' front (just behind the frame)
    for t in CASE_SHELVES:
        body.append(blk(-side_x0 - 0.004, side_x0 + 0.004, yf + 0.018, 0.160, t - 0.022, t, r=0.002, seg=1))
        body.append(blk(-side_x0 - 0.003, side_x0 + 0.003, yf, yf + 0.020, t - 0.040, t, r=0.003, seg=1))   # lipping
    body.append(blk(-side_x0 - 0.004, side_x0 + 0.004, yf, 0.160, 2.06, 2.088, r=0.002))   # the top (inside the crown)
    import rooms_paper as rp
    # plinth and cornice: mitred, square-cornered (a superellipse of high power), stepped profiles
    body.append(rp.molding([(0.0, 0.486, -0.161), (0.022, 0.486, -0.161), (0.026, 0.5, -0.175), (0.088, 0.5, -0.175),
                            (0.094, 0.497, -0.172), (0.1, 0.492, -0.167), (0.11, 0.484, -0.159), (0.118, 0.48, -0.155),
                            (0.13, 0.478, -0.153)], back, n=40))
    cornice = rp.molding([(2.045, 0.476, -0.153), (2.062, 0.478, -0.155), (2.066, 0.484, -0.161), (2.09, 0.484, -0.161),
                          (2.098, 0.488, -0.165), (2.11, 0.494, -0.17), (2.124, 0.499, -0.174), (2.13, 0.5, -0.175),
                          (2.2, 0.5, -0.175)], back, n=40)
    s.groove(cornice, "Z", 2.17, 0.008, 0.003)
    body.append(cornice)
    parts = {"Body": body}

    rng = random.Random(4101)
    acc, trim = [], []
    x0, x1, y0 = -0.424, 0.424, yf + 0.022
    for k, z in enumerate(CASE_SHELVES):
        clear = (CASE_SHELVES[k + 1] - 0.04 if k + 1 < len(CASE_SHELVES) else 2.0) - z
        max_h = min(0.33, clear - 0.03)
        if k == 0:
            right, h = rp.book_row(rng, x0, x1 - 0.13, z, y0, max_h, acc, trim)
            acc.append(rp.lean_book(0.034, 0.22, h * 0.92, math.radians(16), z, y0, right, 1))
        elif k == 1:
            rp.book_stack(rng, x0 + 0.135, z, y0, 5, acc, trim)
            rp.book_row(rng, x0 + 0.29, x1, z, y0, max_h, acc, trim)
        elif k == 2:
            right, h = rp.book_row(rng, x0, -0.05, z, y0, max_h, acc, trim)
            trim.append(rp.lean_book(0.03, 0.2, h * 0.9, math.radians(22), z, y0, right, 1))
            rp.book_row(rng, 0.1, x1, z, y0, max_h, acc, trim)
        elif k == 3:
            rp.book_row(rng, x0, x1 - 0.29, z, y0, max_h, acc, trim)
            rp.book_stack(rng, x1 - 0.135, z, y0, 4, acc, trim)
        else:
            rp.book_row(rng, x0 + 0.1, x1, z, y0, max_h, acc, trim)
            acc.append(rp.lean_book(0.03, 0.2, max_h * 0.75, math.radians(14), z, y0, x0 + 0.1, -1))
    parts["Accent"] = acc
    parts["Trim"] = trim

    extra = []                                                                 # brass shelf pins
    for t in CASE_SHELVES[1:]:
        for sx in (-1, 1):
            extra += shapebake.rivets([(sx * side_x0, y, t - 0.028) for y in (-0.08, 0.12)], "X" if sx < 0 else "-X",
                                      r=0.004, h=0.0014)
    shapebake.detail("tall_bookcase", extra, waves=0.00025, wavy=("Body",))
    return export("tall_bookcase", parts)


# --------------------------------------------------------------------------- boltless steel shelving

DECK_TOPS = (0.129, 0.609, 1.089, 1.569, 2.069)   # Furnisher.StorageDecks stands loot on 0.61, 1.09, 1.57


def model_metal_shelving():
    """Boltless (rivet) shelving 1.8 x 0.5 x 2.2, the storeroom kind (footprint and deck heights as before). Four
    slotted steel angle posts, 40 mm, powder-coated, each on a black plastic foot; at each of five levels a box-section
    step beam front and back (52 mm, flush with the deck) and a shorter one across each end, a centre tie under the
    middle; the decks are two raw particleboard panels a level, butted over the tie (a dark seam down the middle),
    resting on the beams' inner ledges. Only in the baked maps: the beam ends' rivets in the posts' slots.
    On the decks, as before: cartons with tape and labels, plastic picking bins with what is in them and their labels
    (Print — machines.plates; rooms2_tech's helpers, same layout).

    What reads at 3–5 m: the thin grey frame, the five strong horizontal beam lines, the warm board of each deck
    between them with its seam, the dark feet; the colourful bins and the kraft boxes on it."""
    W, D = 0.9, 0.25                        # half width, half depth (outer corners of the posts)
    a, th = 0.040, 0.003                    # the angle's flange and thickness
    body, feet = [], []
    for sx in (-1, 1):
        for sy in (-1, 1):
            prof = [(-W, -D), (-W + a, -D), (-W + a, -D + th), (-W + th, -D + th), (-W + th, -D + a), (-W, -D + a)]
            prof = [(x * -sx, y * -sy) for x, y in prof]
            body.append(prism_z(prof, 0.008, 2.2, r=0.0009))
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (W - 0.024), sy * (D - 0.024)
            feet.append(s.rbox((0.048, 0.048, 0.014), (cx, cy, 0.007), r=0.004, seg=1))
    decks = []
    bi = 0.0205                             # a beam's depth (box section)
    for dt in DECK_TOPS:
        for sy in (-1, 1):
            yo = sy * (D - th + 0.0005)     # the beam's outer face, half a millimetre into the post's flange
            yi = yo - sy * bi
            body.append(blk(-W + a - 0.004, W - a + 0.004, min(yo, yi), max(yo, yi), dt - 0.052, dt, r=0.002))
            # the inner ledge the deck rests on
            body.append(blk(-W + a, W - a, min(yi + sy * 0.002, yi - sy * 0.014), max(yi + sy * 0.002, yi - sy * 0.014),
                            dt - 0.022, dt - 0.0155, r=0))
        for sx in (-1, 1):                  # the end beams, front to back between the posts
            xo = sx * (W - th + 0.0005)
            xi = xo - sx * 0.02
            body.append(blk(min(xo, xi), max(xo, xi), -D + a - 0.004, D - a + 0.004, dt - 0.035, dt, r=0.0015))
        y_in = D - th - bi + 0.001          # the decks reach 1 mm into the beams
        body.append(blk(-0.0125, 0.0125, -y_in, y_in, dt - 0.042, dt - 0.0155, r=0))     # the centre tie
        for sx in (-1, 1):
            x_in = W - th - 0.02 + 0.001
            decks.append(blk(min(sx * 0.0015, sx * x_in), max(sx * 0.0015, sx * x_in), -y_in, y_in, dt - 0.016, dt,
                             r=0.0015))
    parts = {"Body": body, "AccentDeck": decks, "AccentFoot": feet}

    # what stands on the decks (rooms2_tech.model_metal_shelving's layout)
    import machines as mc
    import rooms2_tech as rt
    tops = list(DECK_TOPS)
    specs = [(0.52, 0.4, 0.4, -0.58, 0.0, tops[0], 0.03), (0.44, 0.42, 0.34, -0.03, 0.01, tops[0], -0.04), (0.56, 0.42, 0.38, 0.53, -0.01, tops[0], 0.0),
             (0.6, 0.4, 0.32, 0.45, 0.0, tops[1], 0.02), (0.45, 0.38, 0.36, -0.6, 0.0, tops[2], -0.03), (0.36, 0.4, 0.25, -0.12, 0.0, tops[2], 0.0),
             (0.3, 0.32, 0.14, -0.1, 0.01, tops[2] + 0.25, 0.12), (0.55, 0.4, 0.38, 0.45, 0.0, tops[2], 0.02), (0.6, 0.4, 0.3, -0.5, 0.0, tops[3], -0.02),
             (0.4, 0.3, 0.18, -0.4, 0.0, tops[4], 0.05)]
    goods, labels = [], []
    for k, (w, d, h, x, y, zb, rz) in enumerate(specs):
        goods.append((rt.carton(w, d, h, x, y, zb, rz), mc.front("carton2" if k % 3 == 1 else "carton", x, zb, w, h, "kraft")))
    colours = ("binblue", "binred", "bingrey", "binyellow", "binblue", "bingreen")
    fill = ("chrome", "copper", "black", "brass", "tin", "white2")
    spots = [(0.3, 0.2, x, tops[1]) for x in (-0.72, -0.4, -0.08)] + [(0.28, 0.18, x, tops[3]) for x in (0.14, 0.44, 0.74)]
    for k, (w, h, x, zb) in enumerate(spots):
        goods.append((rt.bin_box(w, 0.42, h, x, 0.0, zb), colours[k]))
        goods.append((s.rbox((w - 0.04, 0.36, h * 0.3), (x, 0.0, zb + h * 0.42), r=0.01, seg=1), fill[k]))
        labels.append(mc.Plate(f"binlabel{k}", (x, -0.2155, zb + h * 0.45), 0.12, 0.06, thick=0.004, rest="white2"))
    mc.plates("Print", labels, goods)

    extra = []                                                                 # the beam ends' rivets in the posts' slots
    for dt in DECK_TOPS:
        for sx in (-1, 1):
            for sy in (-1, 1):
                extra += shapebake.rivets([(sx * (W - 0.02), sy * D, z) for z in (dt - 0.014, dt - 0.038)],
                                          "Y" if sy > 0 else "-Y", r=0.0045, h=0.0012)
    shapebake.detail("metal_shelving", extra, waves=0.0003, wavy=("Body",))
    return export("metal_shelving", parts)


MODELS = {
    "bookshelf": model_bookshelf,
    "tall_bookcase": model_tall_bookcase,
    "metal_shelving": model_metal_shelving,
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
