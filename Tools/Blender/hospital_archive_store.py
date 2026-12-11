"""The hospital records archive's store pieces modelled as the things they are made of (skill designed-model): one
carriage of mobile compact shelving (compact_shelving), the grey boltless steel shelving packed with archive boxes
(archive_shelf) and the round rolling kick stool (kick_stool). Brief: Logs/designed/archive/brief.md.

The references: a hospital medical-records store — banks of mobile shelving carriages on floor rails, each turned by a
three-spoke chrome handwheel on its painted end panel, a card in a holder over the wheel; the carriages' shelves full of
upright archive boxes and lever-arch box files, bundles of folders tied with tape; along the walls grey boltless steel
shelving packed with lidded cardboard bankers boxes (hand holes, a label panel); a round "elephant's foot" kick stool
on the floor.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_archive_store.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=compact_shelving,archive_shelf,kick_stool bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material),
Accent… / Trim… (a part of another real material has a name of its own for AssetBuilder.Surfaces.PartSurfaces).
Nothing in these models opens.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_icu_carts import centre_footprint  # noqa: E402
from hospital_pharmacy import angle_post  # noqa: E402
from hospital_ward import export  # noqa: E402
from rooms2_work import prism, revolve, rod  # noqa: E402

DEG = math.pi / 180


def parts(*names):
    return {k: [] for k in names}


def add(P, name, *bms):
    P.setdefault(name, []).extend(bms)


def box(w, d, h, c, rot=(0, 0, 0)):
    """A plain box (12 triangles) w x d x h centred at c."""
    return s.place(s.rbox((w, d, h), r=0.0), c, rot)


# --------------------------------------------------------------------------- the compact shelving carriage

def face_plate(extra, x, y, z, w, h, face):
    """Baked: a printed / pressed rectangle (a label window, a spine panel) on a box face looking to `face` (-1: -Y,
    1: +Y), its middle in the face's plane."""
    extra.append(shapebake.plate((w, h), (x, y, z), "-Y" if face < 0 else "Y", r=0.003, proud=0.0006))


def finger_hole(extra, x, y, z, r, face):
    """Baked: the ring-pull finger hole of a box file / the round grip hole of an archive box."""
    extra += shapebake.rivets([(x, y, z)], "-Y" if face < 0 else "Y", r=r, h=0.0008, seg=12)


def bundle(P, rng, x, y, z, w, d, n, face):
    """A bundle of n manila folders lying flat, each a little off the one under it, tied round the middle with a red
    cotton tape (the tape crosses the top and both long faces). Returns its top."""
    zz = z
    for k in range(n):
        h = rng.uniform(0.018, 0.034)
        add(P, "AccentFolder", box(w - rng.uniform(0.0, 0.01), d - rng.uniform(0.0, 0.012), h,
                                   (x + rng.uniform(-0.006, 0.006), y + rng.uniform(-0.004, 0.004), zz + h / 2 - 0.001),
                                   (0, 0, rng.uniform(-0.03, 0.03))))
        zz += h - 0.001
    tx = x + rng.uniform(-0.04, 0.04)
    add(P, "AccentTape", box(0.016, d + 0.008, zz - z + 0.004, (tx, y, (z + zz) / 2 + 0.001)))
    return zz


def carriage_run(P, extra, rng, x0, x1, face, zt, hmax):
    """One shelf's run (x0..x1) on one face of the carriage, the deck's top at zt, its front edge at y = face * 0.298:
    blocks of upright archive boxes (brown, grey, a few white), runs of lever-arch box files, now and then a lidded
    archive box lying on its side or a tied bundle of folders, small gaps. Each block is one box; the seams between the
    boxes in it, their label windows and grip holes are baked."""
    yf = face * 0.298
    into = -face
    x = x0 + rng.uniform(0.004, 0.02)
    while x < x1 - 0.06:
        r = rng.random()
        back = rng.uniform(0.006, 0.022)
        if r < 0.06:                                                         # a gap
            x += rng.uniform(0.04, 0.12)
            continue
        if r < 0.60:                                                         # upright archive boxes
            w = rng.uniform(0.085, 0.115)
            c = rng.randint(1, 3)
            while c > 1 and x + c * w > x1:
                c -= 1
            if x + c * w > x1:
                break
            h = min(hmax - 0.012, rng.choice((0.25, 0.27, 0.3)))
            d = 0.26
            colour = rng.choices(("AccentBox", "AccentBoxGrey", "AccentBoxWhite"), (0.6, 0.27, 0.13))[0]
            yc = yf + into * (back + d / 2)
            add(P, colour, box(c * w, d, h, (x + c * w / 2, yc, zt + h / 2 - 0.001)))
            for k in range(c):
                bx = x + (k + 0.5) * w
                fy = yc - into * d / 2
                if k:
                    face_plate(extra, x + k * w, fy, zt + h / 2, 0.0025, h - 0.006, face)    # the seam (a ridge)
                if colour != "AccentBoxWhite" and rng.random() < 0.7:                        # the label (not on all)
                    add(P, "AccentLabel", box(w * 0.6, 0.003, 0.075, (bx, fy - into * 0.0005, zt + h * 0.66)))
                else:
                    face_plate(extra, bx, fy, zt + h * 0.66, w * 0.6, 0.075, face)           # (its printed window)
                finger_hole(extra, bx, fy, zt + h * 0.25, 0.013, face)                       # the grip hole
            x += c * w + rng.uniform(0.003, 0.012)
        elif r < 0.78:                                                       # lever-arch box files
            w = 0.075
            c = rng.randint(2, 4)
            while c > 1 and x + c * w > x1:
                c -= 1
            if x + c * w > x1:
                break
            h = min(hmax - 0.012, 0.29)
            d = 0.28
            yc = yf + into * (back + d / 2)
            colour = rng.choices(("AccentBoxFile", "AccentBoxFileBlue"), (0.65, 0.35))[0]
            add(P, colour, box(c * w, d, h, (x + c * w / 2, yc, zt + h / 2 - 0.001)))
            for k in range(c):
                bx = x + (k + 0.5) * w
                fy = yc - into * d / 2
                if k:
                    face_plate(extra, x + k * w, fy, zt + h / 2, 0.0025, h - 0.006, face)
                if rng.random() < 0.5:                                                       # the spine label
                    add(P, "AccentLabel", box(0.04, 0.003, 0.07, (bx, fy - into * 0.0005, zt + h * 0.64)))
                finger_hole(extra, bx, fy, zt + h * 0.2, 0.014, face)                         # the ring pull
            x += c * w + rng.uniform(0.004, 0.014)
        elif r < 0.93:                                                       # an archive box lying on its side, lid on
            w, h, d = 0.33, 0.13, 0.25
            if x + w > x1:
                x += 0.05
                continue
            n = 2 if hmax > 0.29 and rng.random() < 0.6 else 1
            zz = zt
            for k in range(n):
                yc = yf + into * (back + d / 2 + 0.004 * k)
                xs = x + w / 2 + rng.uniform(-0.008, 0.008) * k
                add(P, "AccentBox" if rng.random() < 0.7 else "AccentBoxGrey", box(w, d, h, (xs, yc, zz + h / 2 - 0.001)))
                # the lid's rim: a band a little bigger round its +X end (the lid is a box over the box's end)
                add(P, "AccentBoxLid", box(0.05, d + 0.006, h + 0.006, (xs + w / 2 - 0.022, yc, zz + h / 2 - 0.001)))
                face_plate(extra, xs - 0.04, yc - into * d / 2, zz + h / 2, 0.14, 0.06, face)
                zz += h - 0.001
            x += w + 0.012
        else:                                                                # a tied bundle of folders
            w, d = 0.25, 0.25
            if x + w > x1:
                x += 0.05
                continue
            n = rng.randint(2, 4)
            bundle(P, rng, x + w / 2, yf + into * (back + d / 2), zt, w, d, n, face)
            x += w + rng.uniform(0.008, 0.02)


def handwheel(P, x, y, z):
    """The three-spoke chrome handwheel on the end panel's face at x (looking +X), its axis at (y, z): a round chrome
    escutcheon on the panel, a hub (a short drum with a domed cap), three slightly dished spokes 120° apart, a round
    black knob on the end of each."""
    add(P, "AccentWheel", s.rcyl(0.088, 0.012, (x + 0.004, y, z), axis="X", seg=16, r=0.003, bevel_seg=1))
    add(P, "AccentWheel", s.lathe([(0.0, 0.0), (0.052, 0.0), (0.05, 0.04), (0.042, 0.058), (0.024, 0.068), (0.0, 0.071)],
                                  seg=12, axis="X", loc=(x + 0.006, y, z)))
    R = 0.2
    for k in range(3):
        a = (90 + 120 * k) * DEG
        dy, dz = math.cos(a), math.sin(a)
        p0 = (x + 0.045, y + 0.02 * dy, z + 0.02 * dz)
        pm = (x + 0.058, y + 0.11 * dy, z + 0.11 * dz)
        p1 = (x + 0.066, y + R * dy, z + R * dz)
        add(P, "AccentWheel", rod(p0, pm, 0.0095, seg=6), rod(pm, p1, 0.0095, seg=6))
        add(P, "AccentKnob", s.lathe([(0.0, -0.02), (0.013, -0.019), (0.022, -0.008), (0.023, 0.004), (0.016, 0.018),
                                     (0.0, 0.022)], seg=8, axis="X", loc=(p1[0] + 0.012, p1[1], p1[2])))


def model_compact_shelving():
    """One carriage of mobile compact shelving: 2.00 long (X) x 0.62 deep x 2.20 tall, double-sided (both long faces,
    -Y and +Y, are open shelving); the handwheel on the +X end panel sticks out 0.09 more, the two floor-rail segments
    under it run along Y and stick out 3 cm front and back (y +-0.34).

    The real thing (a mobile archive / compact storage carriage): a low steel chassis on wheels running on two floor
    rails; on it a double-sided steel shelving frame — a solid steel spine down the middle, a post at mid-length, a top
    canopy and six shelves a side (folded decks with a 30 mm lip turned down at the front), 0.34 apart; at the aisle end
    (+X) a solid painted end panel 35 mm thick with rubber bumper strips down both its edges, a chrome three-spoke
    handwheel with round knobs at chest height and a card holder over it; at the far end (-X) a plain thinner panel.
    The shelves full of upright archive boxes (kraft brown, grey board, a few white), runs of lever-arch box files, a
    few archive boxes lying down and bundles of manila folders tied with red tape.

    What reads at 3-5 m: the tall beige end panel with the bright wheel on it; along the faces, the six dark lines of
    the shelves' lips over bands of brown and grey box ends with pale label windows; the rails at the floor.

    Loot: the top canopy at z 2.20 (clear, x -0.95..0.93 after centring, y -0.28..0.28)."""
    rng = random.Random(41)
    P = parts("Body", "AccentPanel", "AccentBumper", "AccentBase", "AccentRail", "AccentWheel", "AccentKnob",
              "AccentHolder", "AccentCard", "AccentBox", "AccentBoxGrey", "AccentBoxWhite", "AccentBoxLid",
              "AccentBoxFile", "AccentBoxFileBlue", "AccentLabel", "AccentFolder", "AccentTape")
    extra = []
    XA, XB = -0.98, 0.965                    # the shelving between the plain end panel and the aisle end panel
    D2 = 0.298                               # the shelves' front edges at y +-0.298
    ZB, ZTOP = 0.11, 2.2
    levels = [0.14 + 0.34 * k for k in range(6)]
    # ---- the chassis on the rails, the rails
    add(P, "AccentBase", s.rbox((XB - XA + 0.01, 0.58, ZB + 0.002 - 0.01), ((XA + XB) / 2, 0.0, (0.01 + ZB + 0.002) / 2),
                                r=0.006, seg=1))
    for rx in (-0.7, 0.7):
        rail = prism([(rx - 0.035, 0.0), (rx + 0.035, 0.0), (rx + 0.022, 0.012), (rx + 0.012, 0.012), (rx + 0.01, 0.02),
                      (rx - 0.01, 0.02), (rx - 0.012, 0.012), (rx - 0.022, 0.012)], "Y", -0.34, 0.34, bevel=0.0)
        add(P, "AccentRail", rail)
    # ---- the frame: spine, mid post, canopy, the shelves (a folded deck with a front lip) on both faces
    add(P, "Body", s.rbox((XB - XA, 0.012, ZTOP - 0.025 - ZB + 0.004), ((XA + XB) / 2, 0.0, (ZB + ZTOP - 0.025) / 2), r=0.0))
    for sy in (-1, 1):
        add(P, "Body", s.rbox((0.03, 0.03, ZTOP - 0.024 - ZB), (0.0, sy * 0.284, (ZB + ZTOP - 0.024) / 2), r=0.004, seg=1))
    add(P, "Body", s.rbox((XB - XA + 0.004, 0.604, 0.026), ((XA + XB) / 2, 0.0, ZTOP - 0.013), r=0.005, seg=1))
    for zt in levels:
        for sy in (-1, 1):
            yf, ys = sy * D2, sy * 0.005
            pts = [(ys, zt), (yf, zt), (yf, zt - 0.03), (yf - sy * 0.006, zt - 0.03), (yf - sy * 0.006, zt - 0.005),
                   (ys, zt - 0.005)]
            if sy > 0:
                pts = pts[::-1]
            add(P, "Body", prism(pts, "X", XA, XB))
    # ---- the plain end (-X): a painted panel 20 mm, the bumper strips at its edges
    add(P, "AccentPanel", s.rbox((0.022, 0.604, ZTOP - 0.03), (XA - 0.009, 0.0, 0.03 + (ZTOP - 0.03) / 2), r=0.006, seg=1))
    # ---- the aisle end (+X): the painted panel 35 mm, bumper strips, the handwheel, the card holder
    XE = XB + 0.035
    add(P, "AccentPanel", s.rbox((0.037, 0.6, ZTOP + 0.005 - 0.022), (XB + 0.0165, 0.0, 0.022 + (ZTOP + 0.005 - 0.022) / 2),
                                 r=0.012, seg=2))
    for x0_, x1_ in ((XA - 0.018, XA + 0.004), (XB - 0.002, XE - 0.004)):
        for sy in (-1, 1):
            add(P, "AccentBumper", s.rbox((x1_ - x0_, 0.016, ZTOP - 0.25), ((x0_ + x1_) / 2, sy * 0.302, 0.12 + (ZTOP - 0.25) / 2),
                                          r=0.005, seg=1))
    handwheel(P, XE - 0.002, 0.0, 1.05)
    hz = 1.55
    add(P, "AccentHolder", s.rbox((0.008, 0.19, 0.125), (XE + 0.002, 0.0, hz), r=0.004, seg=1))
    add(P, "AccentCard", s.rbox((0.004, 0.165, 0.098), (XE + 0.0055, 0.0, hz - 0.004), r=0.0))
    # baked: the end panels' pressed field, the holder's lip, a lock button under the wheel
    extra.append(shapebake.plate((0.46, 1.86), (XE, 0.0, 1.15), "X", r=0.02, proud=0.0007))
    extra.append(shapebake.plate((0.46, 1.86), (XA - 0.02, 0.0, 1.15), "-X", r=0.02, proud=0.0007))
    extra.append(shapebake.plate((0.18, 0.012), (XE + 0.0075, 0.0, hz + 0.05), "X", r=0.003, proud=0.0006))
    extra += shapebake.rivets([(XE, 0.0, 0.8)], "X", r=0.016, h=0.0012, seg=12)
    # ---- the stock, run by run: two bays a face, six levels
    for i, zt in enumerate(levels):
        hmax = (levels[i + 1] - 0.03 if i + 1 < len(levels) else ZTOP - 0.026) - zt
        for face in (-1, 1):
            for bx0, bx1 in ((XA + 0.004, -0.018), (0.018, XB - 0.004)):
                carriage_run(P, extra, rng, bx0, bx1, face, zt, hmax)
    centre_footprint(P, extra)
    shapebake.detail("compact_shelving", extra, waves=0.0003, wavy=("AccentPanel",))
    return export("compact_shelving", P)


# --------------------------------------------------------------------------- the boltless archive shelving

def bankers_box(P, extra, x, y, z, w, d, h, colour="AccentBox", yaw=0.0, lid_ajar=False):
    """A lidded cardboard archive (bankers) box w x d x h standing at (x, y) on z, its end with the hand hole and the
    label panel looking -Y: the body, the lid over its top 5 cm (6 mm bigger all round), a dark hand hole under the lid
    line, a blank paper label panel below it. lid_ajar: the lid pushed back and tilted, its front edge up."""
    hb = h - 0.035
    rot = (0, 0, yaw)

    def at(px, py, pz):
        c, sn = math.cos(yaw), math.sin(yaw)
        return (x + px * c - py * sn, y + px * sn + py * c, z + pz)

    add(P, colour, s.place(s.rbox((w, d, hb), r=0.003, seg=1), at(0, 0, hb / 2 - 0.001), rot))
    if lid_ajar:
        add(P, colour, s.place(s.rbox((w + 0.012, d + 0.012, 0.05), r=0.003, seg=1), at(0, 0.012, hb + 0.022),
                               (-7 * DEG, 0, yaw)))
    else:
        add(P, colour, s.place(s.rbox((w + 0.012, d + 0.012, 0.05), r=0.003, seg=1), at(0, 0, hb - 0.015 + 0.025), rot))
    fy = -d / 2
    add(P, "AccentHole", s.place(s.rbox((0.1, 0.004, 0.03), r=0.0), at(0, fy - 0.0005, hb - 0.07), rot))
    add(P, "AccentLabel", s.place(s.rbox((min(0.15, w * 0.55), 0.004, 0.085), r=0.0), at(0, fy - 0.0005, hb * 0.38), rot))
    # baked: the hand hole's pressed rim, the label panel's printed frame, the lid's front fold
    extra.append(shapebake.plate((0.13, 0.05), at(0, fy, hb - 0.07), "-Y", r=0.01, proud=0.0006))
    if not lid_ajar and abs(yaw) < 1e-6:
        extra.append(shapebake.plate((w - 0.02, 0.004), at(0, fy - 0.006, hb + 0.035), "-Y", r=0.001, proud=0.0006))


def model_archive_shelf():
    """Grey boltless steel shelving unit 1.20 x 0.45 x 2.10 of a records store packed with cardboard archive boxes, its
    back to the wall (+Y) — or back to back with another in a row.

    The real thing (boltless rivet shelving): four 40 x 40 mm L-angle uprights punched with a row of keyhole slots on
    each flange, plastic feet; five levels, each a pair of stepped steel beams (front and back, riveted into the slots)
    carrying a sheet-steel deck; the top level flush with the uprights' tops. On the four lower levels lidded bankers
    boxes stand end-out (kraft brown, a few darker brown, two white), a hand hole under the lid line and a blank label
    panel on every end; one box pulled forward, one lid pushed back ajar, a flat box and a tied folder bundle on top of
    others; a clear stretch on the third level.

    What reads at 3-5 m: the thin grey frame and the beams' bright lines, four bands of brown box ends with dark hand
    holes and pale labels, the lids' line across each box.

    Loot: the top deck at z 2.098, clear for x -0.56..0.15, y -0.20..0.20 (one flat box at x 0.22..0.55); the third
    level (deck at z 1.115) clear for x 0.12..0.56, y -0.20..0.20."""
    rng = random.Random(7)
    P = parts("Body", "AccentFoot", "AccentBox", "AccentBoxDark", "AccentBoxWhite", "AccentHole", "AccentLabel",
              "AccentFolder", "AccentTape")
    W, D, H = 1.2, 0.45, 2.1
    extra = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            add(P, "Body", angle_post(sx * W / 2, sy * D / 2, sx, sy, 0.012, H))
            add(P, "AccentFoot", s.rbox((0.044, 0.044, 0.016), (sx * (W / 2 - 0.02), sy * (D / 2 - 0.02), 0.008), r=0.003,
                                        seg=1))
            for z in [0.05 + 0.05 * k for k in range(41)]:
                extra.append(shapebake.plate((0.008, 0.02), (sx * (W / 2 - 0.02), sy * D / 2, z), "Y" if sy > 0 else "-Y",
                                             r=0.003, proud=0.0006))
                extra.append(shapebake.plate((0.008, 0.02), (sx * W / 2, sy * (D / 2 - 0.02), z), "X" if sx > 0 else "-X",
                                             r=0.003, proud=0.0006))
    levels = (0.12, 0.6115, 1.103, 1.5945, 2.086)
    xb = W / 2 - 0.0035                        # the beams' ends, inside the uprights' outer faces
    for zt in levels:
        top = min(zt + 0.014, H)
        for sy in (-1, 1):
            yo = sy * (D / 2 - 0.0035)          # the beam's outer face, just inside the uprights' flanges
            pts = [(yo, top - 0.05), (yo, top), (yo - sy * 0.03, top), (yo - sy * 0.03, top - 0.012),
                   (yo - sy * 0.016, top - 0.012), (yo - sy * 0.016, top - 0.05)]
            if sy > 0:
                pts = pts[::-1]
            add(P, "Body", prism(pts, "X", -xb, xb))
            extra += shapebake.rivets([(sx * (xb - 0.02), yo, top - 0.025) for sx in (-1, 1)], "-Y" if sy < 0 else "Y",
                                      r=0.006, h=0.0012)
        # the deck between the beams' ledges, its top 2 mm under the beams' tops
        add(P, "Body", s.rbox((2 * xb - 0.004, D - 2 * 0.0035 - 0.034, 0.012), (0, 0, top - 0.002 - 0.006), r=0.0))
    deck = [min(zt + 0.014, H) - 0.002 for zt in levels]
    # ---- the boxes, level by level (x is the box's middle; w 0.32 x d 0.39 x h 0.27)
    yb = 0.004                                  # a box in line: its lid's front 2.5 cm behind the beam's face
    rows = [
        [(-0.39, "AccentBox", 0, 0), (-0.05, "AccentBoxWhite", 0, 0), (0.30, "AccentBox", 0.01, 0)],
        [(-0.39, "AccentBox", 0, 0), (-0.055, "AccentBoxDark", 0, 0), (0.29, "AccentBox", 0, "ajar")],
        [(-0.39, "AccentBox", 0, 0), (-0.06, "AccentBox", -0.02, "pulled")],             # pulled forward; right clear
        [(-0.38, "AccentBoxDark", 0, 0), (-0.04, "AccentBox", 0, 0), (0.30, "AccentBoxWhite", 0.008, 0)],
    ]
    for k, row in enumerate(rows):
        z = deck[k]
        for x, colour, dy, how in row:
            h = 0.27
            still = how in ("ajar", "pulled")       # (the pulled box's lid just reaches the beams' face)
            bankers_box(P, extra, x + rng.uniform(-0.004, 0.004), yb + dy + (0.0 if still else rng.uniform(-0.004, 0.004)), z,
                        0.31, 0.39, h, colour, yaw=0.0 if still else rng.uniform(-0.012, 0.012),
                        lid_ajar=how == "ajar")
    # a flat box on the first level's left box, a folder bundle on the fourth level's middle box, a flat box on top
    bankers_box(P, extra, -0.385, -0.01, deck[0] + 0.27 - 0.004, 0.33, 0.39, 0.12, "AccentBoxDark", yaw=0.05)
    zz = deck[3] + 0.27 - 0.001
    for n in range(4):
        hh = rng.uniform(0.02, 0.03)
        add(P, "AccentFolder", box(0.24, 0.32 - 0.006 * n, hh, (-0.03 + rng.uniform(-0.006, 0.006), 0.0, zz + hh / 2 - 0.001),
                                   (0, 0, rng.uniform(-0.04, 0.04))))
        zz += hh - 0.001
    add(P, "AccentTape", box(0.016, 0.328, zz - deck[3] - 0.27 + 0.005,
                             (0.0, 0.0, (deck[3] + 0.27 - 0.001 + zz) / 2 + 0.001)))
    bankers_box(P, extra, 0.385, 0.0, deck[4], 0.32, 0.39, 0.12, "AccentBox", yaw=-0.04)
    shapebake.detail("archive_shelf", extra, waves=0.0, wavy=("Body",))
    return export("archive_shelf", P)


# --------------------------------------------------------------------------- the kick stool

def model_kick_stool():
    """Round rolling step stool ("elephant's foot") of libraries and archives: 0.42 across the base, 0.29 across the
    top, 0.42 tall.

    The real thing: a moulded plastic body flaring from the top to a wide foot, a shallow rib round its waist; spring
    castors hidden under the rim (it rolls when pushed, sits on its rim when stood on); a fat black rubber bumper ring
    round its foot and a black rubber tread disc set into the top, standing 2 cm proud of the shoulder, its concentric
    ridges in the baked maps.

    What reads at 3-5 m: the squat beehive of colour with the black band at the floor and the black disc on top.

    Loot: the top tread at z 0.42, flat for r < 0.12."""
    P = parts("Body", "AccentBumper", "AccentTread")
    seg = 24
    # the body: a convex beehive — a wide foot, a steady taper that rounds over into the shoulder
    add(P, "Body", s.lathe([(0.0, 0.02), (0.19, 0.02), (0.193, 0.05), (0.186, 0.11), (0.176, 0.18), (0.163, 0.26),
                            (0.152, 0.33), (0.143, 0.375), (0.135, 0.4), (0.0, 0.406)], seg=seg))
    add(P, "AccentBumper", revolve([(0.18, 0.0), (0.206, 0.0), (0.213, 0.022), (0.206, 0.048), (0.18, 0.05)], seg=seg))
    add(P, "AccentTread", s.lathe([(0.0, 0.396), (0.128, 0.396), (0.131, 0.414), (0.126, 0.42), (0.0, 0.42)], seg=seg))
    # baked: the tread's concentric ridges
    extra = [revolve([(rr, 0.4195), (rr + 0.004, 0.4195), (rr + 0.004, 0.4211), (rr, 0.4211)], seg=40)
             for rr in (0.035, 0.065, 0.095, 0.115)]
    shapebake.detail("kick_stool", extra, waves=0.0, wavy=())
    return export("kick_stool", P)


MODELS = {
    "compact_shelving": model_compact_shelving,
    "archive_shelf": model_archive_shelf,
    "kick_stool": model_kick_stool,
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
