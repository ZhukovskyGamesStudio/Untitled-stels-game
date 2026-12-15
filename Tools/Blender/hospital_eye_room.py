"""The eye clinic's examination room pieces modelled as the things they are made of (skill designed-model): the
visual-acuity chart on the wall (vision_chart) and the trial lens cabinet with its open lens case (trial_lens_cabinet).
Brief: Logs/designed/eye/brief.md.

The look (a calm modern private eye clinic): white and cool pale grey cabinetry, deep navy velvet, brushed steel and
satin black on the instruments.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_eye_room.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=vision_chart,trial_lens_cabinet bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity); wall pieces have their back at +Y. Object names are material roles:
Body (the main material), Accent… / Trim… (a part of another real material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces). The trial lens cabinet's trays open (Items.Storage: BodyDrawer{n}, what rides on one ends in Drawer{n}).
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital import hollow_box  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_lab import pull  # noqa: E402
from hospital_ward import export  # noqa: E402
from rooms2_work import revolve, rod  # noqa: E402

DEG = math.pi / 180


# --------------------------------------------------------------------------- the vision chart

# Strokes of the abstract optotypes on a 5 x 5 grid (x0, z0, x1, z1): two or three that keep a cell apart make one
# symbol, so the rows read as chart symbols from across the room without spelling anything.
STROKES = ((0, 4, 5, 5), (0, 2, 5, 3), (0, 0, 5, 1), (0, 0, 1, 5), (4, 0, 5, 5), (2, 0, 3, 5), (0, 4, 3, 5),
           (2, 0, 5, 1), (0, 2, 3, 3), (4, 2, 5, 5), (0, 0, 1, 3), (2, 2, 3, 5), (2, 4, 5, 5), (0, 0, 3, 1),
           (4, 0, 5, 3), (0, 2, 1, 5), (2, 2, 5, 3))


# The chart's rows from the top: (symbol height, symbols in the row) — a Snellen-like progression.
ROWS = ((0.085, 1), (0.064, 2), (0.05, 3), (0.04, 4), (0.032, 5), (0.026, 5), (0.021, 6), (0.017, 6), (0.014, 7),
        (0.011, 8))


def apart(p, q):
    """Two strokes leave at least one grid cell between them."""
    return p[2] < q[0] or q[2] < p[0] or p[3] < q[1] or q[3] < p[1]


def symbol(P, rnd, cx, z0, h, yface, strokes=3):
    """One abstract optotype h tall, its bottom-left corner at (cx - h/2, z0), standing on the screen face at yface
    (looking -Y): up to `strokes` bars of h/5 from STROKES that keep a cell apart (so no two bars touch or share a
    face), each 0.9 mm proud and sunk 0.4 mm into the screen."""
    picked = [rnd.choice(STROKES)]
    for _ in range(40):
        if len(picked) == strokes:
            break
        q = rnd.choice(STROKES)
        if all(apart(p, q) for p in picked):
            picked.append(q)
    u = h / 5
    for a, b, c, d in picked:
        add(P, "AccentLetters", s.rbox(((c - a) * u, 0.0013, (d - b) * u),
                                       (cx - h / 2 + (a + c) / 2 * u, yface - 0.00025, z0 + (b + d) / 2 * u), r=0.0))


def model_vision_chart():
    """Wall-hung LCD visual-acuity chart 0.55 x 0.80 x 0.05, hung with its bottom edge at 1.10 (top 1.90), the back on
    the wall (+Y); a small remote shelf on the wall under it.

    The real thing (an eye clinic's LCD chart, replacing the old light box): a slim white moulded case with soft
    edges, its face a bezel round a recessed screen — narrow at the sides and top, wider at the bottom where the IR
    window sits; the bright white screen shows rows of black optotypes shrinking downward (a big one at the top, eight
    small ones at the bottom) and the red / green duochrome band under them; below the chart a white wall shelf with a
    lip holding the dark remote control.

    What reads at 3-5 m: a bright white portrait panel on the wall with the dark pyramid of symbols on it, the red and
    green band at its foot, the white frame, the little shelf with the dark remote under it.

    Loot: none (a wall piece; the shelf is 7 cm deep and holds the remote)."""
    P = parts("Body", "AccentScreen", "AccentLetters", "AccentRed", "AccentGreen", "AccentSensor", "AccentRemote")
    extra = []
    W, D, H, z0 = 0.55, 0.05, 0.80, 1.10
    yb, yf = D / 2, -D / 2
    zc = z0 + H / 2
    # ---- the case: a soft white box, the screen's opening cut 4 mm into its face (bezel 2.5 cm, 6 cm at the bottom)
    bz0, bz1 = z0 + 0.06, z0 + H - 0.025
    ow = W - 0.05
    case = s.rbox((W, D, H), (0, 0, zc), r=0.012, seg=2)
    case = s.boolean(case, s.rbox((ow, 0.02, bz1 - bz0), (0, yf - 0.006, (bz0 + bz1) / 2), r=0.004, seg=1,
                                  vertical_only=True), "DIFFERENCE")
    s.bevel_edges(case, 0.0015, 1, angle=50)
    add(P, "Body", case)
    yr = yf + 0.004                                          # the recess floor
    # ---- the screen: a slab 2 mm proud of the recess floor, its edges 2 mm under the bezel
    add(P, "AccentScreen", s.rbox((ow - 0.004, 0.003, bz1 - bz0 - 0.004), (0, yr - 0.0005, (bz0 + bz1) / 2), r=0.0))
    ys = yr - 0.002                                          # the screen's face
    # ---- the optotype rows, scaled to fit between the top margin and the duochrome band
    top, bottom = bz1 - 0.035, bz0 + 0.105
    total = sum(h for h, _ in ROWS) + sum(0.5 * h + 0.012 for h, _ in ROWS[:-1])
    k = (top - bottom) / total
    rnd = random.Random(20261212)
    z = top
    for i, (h, n) in enumerate(ROWS):
        h *= k
        z -= h
        gap = h * 0.85
        x = -(n * h + (n - 1) * gap) / 2 + h / 2
        for j in range(n):
            symbol(P, rnd, x + j * (h + gap), z, h, ys, strokes=3 if h > 0.02 else 2)
        z -= (0.5 * h / k + 0.012) * k if i < len(ROWS) - 1 else 0
    # ---- the duochrome band: red on the left, green on the right, three small symbols on each
    dz0, dz1, dw = bz0 + 0.028, bz0 + 0.083, 0.17
    for sx, col in ((-1, "AccentRed"), (1, "AccentGreen")):
        add(P, col, s.rbox((dw, 0.0012, dz1 - dz0), (sx * (dw / 2 + 0.002), ys - 0.0002, (dz0 + dz1) / 2), r=0.0))
        for j in range(3):
            symbol(P, rnd, sx * (dw / 2 + 0.002) + (j - 1) * 0.05, (dz0 + dz1) / 2 - 0.0125, 0.025, ys - 0.0008,
                   strokes=2)
    # ---- the IR window in the bottom bezel
    add(P, "AccentSensor", s.rbox((0.032, 0.004, 0.013), (W / 2 - 0.06, yf - 0.0006, z0 + 0.03), r=0.002, seg=1))
    # ---- the remote shelf on the wall: a back plate (its top tucked under the case), a ledge, a lip; the remote on it
    add(P, "Body", s.rbox((0.17, 0.012, 0.08), (0, yb - 0.006, z0 - 0.034), r=0.003, seg=1),
        s.rbox((0.17, 0.075, 0.01), (0, yb - 0.009 - 0.0375 + 0.003, z0 - 0.07), r=0.003, seg=1),
        s.rbox((0.17, 0.008, 0.026), (0, yb - 0.081, z0 - 0.0575), r=0.003, seg=1))
    rz = z0 - 0.065 - 0.001                                  # the ledge's face (the remote sinks 1 mm)
    add(P, "AccentRemote", s.rbox((0.15, 0.042, 0.016), (0, yb - 0.047, rz + 0.008), r=0.006, seg=2))
    # baked: the remote's buttons, the case's moulding seam round its sides, the screws of the shelf's plate
    extra += shapebake.rivets([(-0.05 + 0.022 * i, yb - 0.047 + 0.011 * j, rz + 0.016) for i in range(5)
                               for j in (-1, 1)], "Z", r=0.005, h=0.0012)
    extra += [shapebake.plate((D - 0.016, H - 0.03), (sx * W / 2, 0.004, zc), "X" if sx > 0 else "-X", r=0.002,
                              proud=0.0005) for sx in (-1, 1)]
    extra += shapebake.rivets([(sx * 0.08, yb - 0.012, z0 - 0.04) for sx in (-1, 1)], "-Y", r=0.004, h=0.0008)
    centre_footprint(P, extra)
    shapebake.detail("vision_chart", extra, waves=0.0002, wavy=("Body",))
    return export("vision_chart", P)


# --------------------------------------------------------------------------- the trial lens cabinet

def lens(P, x, y, z, rim="AccentRim", r=0.019, glass=True):
    """A trial lens lying in its pocket on the velvet whose face is at z: a metal rim (6 mm, sunk 2 mm) and, inside it,
    the glass standing 0.7 mm proud of the rim."""
    add(P, rim, s.rcyl(r, 0.006, (x, y, z + 0.001), seg=8, r=0.0, bevel_seg=1))
    if glass:
        add(P, "AccentLens", s.rcyl(r * 0.8, 0.0062, (x, y, z + 0.0016), seg=6, r=0.0, bevel_seg=1, rot=(0, 0, math.pi / 6)))


def turned(bms, angle, centre):
    """Rotate the shapes about the X axis through centre (the case lid on its hinge)."""
    m = Matrix.Rotation(angle, 3, "X")
    for b in bms:
        bmesh.ops.rotate(b, cent=Vector(centre), matrix=m, verts=b.verts)
    return bms


def trial_frame(P, fx, y0, T):
    """A trial frame lying on the top at T, its front at y0 facing -Y: two round lens cells (PD 64 mm) standing on
    their rims, a top bar across them with the steel PD knob, a nose bridge arching between them, the two temples
    running back from the bar's ends down to their curled tips on the top."""
    ro, ri, t = 0.026, 0.019, 0.008
    zc = T + ro - 0.001
    for sx in (-1, 1):
        cell = revolve([(ri, -t / 2), (ro, -t / 2), (ro, t / 2), (ri, t / 2)], seg=10)
        add(P, "AccentTrialFrame", s.place(cell, (fx + sx * 0.032, y0 + t / 2, zc), (math.pi / 2, 0, 0)))
    add(P, "AccentTrialFrame", s.rbox((0.132, 0.008, 0.008), (fx, y0 + 0.004, zc + 0.024), r=0.002, seg=1))
    for sx in (-1, 1):
        xe = fx + sx * 0.062
        add(P, "AccentTrialFrame", s.rbox((0.012, 0.014, 0.014), (xe, y0 + 0.006, zc + 0.02), r=0.002, seg=1),
            s.tube([(xe, y0 + 0.008, zc + 0.02), (xe + sx * 0.003, y0 + 0.07, zc + 0.008),
                    (xe + sx * 0.004, y0 + 0.12, T + 0.01), (xe + sx * 0.004, y0 + 0.138, T + 0.0022)],
                   0.0025, res=1, segments_per=2))
    add(P, "AccentTrialFrame", s.tube([(fx - 0.01, y0 + 0.004, zc - 0.004), (fx, y0 - 0.002, zc + 0.006),
                                       (fx + 0.01, y0 + 0.004, zc - 0.004)], 0.0022, res=1, segments_per=3))
    add(P, "AccentRim", s.rcyl(0.006, 0.01, (fx, y0 + 0.004, zc + 0.031), seg=10, r=0.0015, bevel_seg=1))


def model_trial_lens_cabinet():
    """Trial lens cabinet 0.90 x 0.50 x 0.85: a low white cabinet of shallow trays with the open trial lens case and a
    trial frame on its top.

    The real thing (the refraction room's lens store beside the exam chair): a white carcass on a recessed dark grey
    plinth, two banks of tray drawers (eight shallow lens trays on the left; three shallow and two deep on the
    right; they open: BodyDrawer0..12) with 3 mm shadow gaps and slim steel bar pulls, a pale grey laminate top; on the top's left an aluminium
    trial lens case standing open — the lid up at the back, both halves lined with deep navy velvet, the base holding
    four rows of six round lenses in metal rims (a few red and black rims among them) and a column of black occluder
    discs, the lid a cross cylinder under an elastic strap —, beside it a satin black trial frame lying with its temples
    back.

    What reads at 3-5 m: the white block with its ladder of thin dark gap lines and bright pull strokes, the dark
    plinth, the open case's silver rim and upright lid, the navy field dotted with bright lens rings, the black frame.

    Loot: the top at z 0.850, clear for x 0.06..0.43, y -0.24..0.07 (the right front, in Blender terms before centring;
    see the report for the centred patch)."""
    P = parts("Body", "TrimTop", "AccentKick", "AccentHandle", "AccentCase", "AccentVelvet", "AccentRim",
              "AccentRimRed", "AccentRimBlack", "AccentLens", "AccentStrap", "AccentTrialFrame")
    extra = []
    W, D, T = 0.90, 0.50, 0.85
    zt = T - 0.025                                           # the top's underside
    zk = 0.085                                               # the plinth's top
    # ---- the top: 25 mm pale grey laminate, 1 cm over the carcass at the sides and front
    add(P, "TrimTop", s.rbox((W, D, T - zt), (0, 0, (zt + T) / 2), r=0.004, seg=2))
    # ---- the carcass and plinth
    cy0 = -0.217                                             # the carcass's open front, just behind the tray fronts
    # (hollow: every tray front is a drawer, Items.Storage — BodyDrawer{n} the front and its tray, the pull riding on it
    # as AccentHandleDrawer{n}; a divider between the two banks)
    add(P, "Body", *s.cupboard(-(W - 0.02) / 2, (W - 0.02) / 2, cy0, 0.245, zk - 0.004, zt + 0.003, t=0.016, dividers=(0.0,),
                               r=0.003))
    add(P, "AccentKick", s.rbox((W - 0.06, 0.43, zk), (0, 0.02, zk / 2), r=0.003, seg=1))
    # ---- the tray drawers: 18 mm slab fronts, 3 mm gaps, a slim pull near the top of each
    yf, zb, zf = -0.24, zk + 0.002, zt - 0.004
    fronts = []
    z = zf
    hs = (zf - zb - 7 * 0.003) / 8
    for _ in range(8):
        fronts.append(((-0.44, -0.0015), (z - hs, z)))
        z -= hs + 0.003
    z = zf
    hd = (zf - zb - 3 * hs - 4 * 0.003) / 2
    for h in (hs, hs, hs, hd, hd):
        fronts.append(((0.0015, 0.44), (z - h, z)))
        z -= h + 0.003
    for n, ((x0, x1), (z0, z1)) in enumerate(fronts):
        P[f"BodyDrawer{n}"] = [s.rbox((x1 - x0, 0.022, z1 - z0), ((x0 + x1) / 2, yf + 0.011, (z0 + z1) / 2), r=0.003, seg=1)]
        tx0, tx1 = (x0 + 0.02, -0.012) if x0 < 0 else (0.012, x1 - 0.02)   # (inside the sides and the divider)
        P[f"BodyDrawer{n}"] += s.tray(tx0, tx1, cy0 + 0.001, 0.22, z0 + 0.01, z1 - z0 - 0.028, t=0.01, r=0.0)
        pz = z1 - 0.03 if z1 - z0 < 0.1 else z1 - 0.045
        P[f"AccentHandleDrawer{n}"] = pull((x0 + x1) / 2, pz, yf, out=-1, length=0.16, r=0.004, stand=0.014)
        # baked: the label card holder under the pull
        extra.append(shapebake.plate((0.07, 0.022), ((x0 + x1) / 2 - 0.14, yf - 0.0002, pz - 0.006), "-Y", r=0.003,
                                     proud=0.0008))
    # ---- the trial lens case: an aluminium base (open tray) lined with velvet, the lenses in rows
    cx, cy, cw, cd, ch = -0.21, 0.0, 0.46, 0.34, 0.045
    add(P, "AccentCase", hollow_box((cw, cd, ch), (cx, cy, T - 0.001 + ch / 2), 0.008, r=0.008))
    zv = T - 0.001 + ch - 0.008                              # the velvet's face
    add(P, "AccentVelvet", s.rbox((cw - 0.012, cd - 0.012, zv - (T + 0.005)), (cx, cy, (zv + T + 0.005) / 2), r=0.003,
                                  seg=1))
    px, py = 0.058, 0.07
    for row in range(4):
        for i in range(6):
            x = cx - cw / 2 + 0.045 + i * px
            y = cy + cd / 2 - 0.06 - row * py
            q = (i * 3 + row * 5) % 11
            rim = "AccentRimRed" if q == 0 or q == 6 else "AccentRimBlack" if q == 3 else "AccentRim"
            lens(P, x, y, zv, rim=rim)
    for row in range(4):                                      # the accessory column: occluders, a pinhole, a red lens
        x = cx + cw / 2 - 0.05
        y = cy + cd / 2 - 0.06 - row * py
        if row == 3:
            lens(P, x, y, zv, rim="AccentRimRed")
        else:
            lens(P, x, y, zv, rim="AccentRimBlack", glass=False)
    # baked: the velvet's slots between the rows, the pinhole in one occluder
    for row in range(4):
        extra.append(shapebake.plate((cw - 0.03, 0.006), (cx, cy + cd / 2 - 0.06 - row * py - 0.033, zv), "Z", r=0.002,
                                     proud=0.0008))
    # the latches and the folded carry handle on the case's front, the piano hinge along its back
    yc = cy - cd / 2
    for sx in (-1, 1):
        add(P, "AccentCase", s.rbox((0.04, 0.012, 0.03), (cx + sx * 0.15, yc - 0.004, T + ch - 0.014), r=0.003, seg=1))
    add(P, "AccentCase", s.rbox((0.12, 0.012, 0.014), (cx, yc - 0.008, T + 0.022), r=0.005, seg=2),
        *[s.rbox((0.014, 0.012, 0.02), (cx + sx * 0.06, yc - 0.004, T + 0.022), r=0.003, seg=1) for sx in (-1, 1)])
    yh = cy + cd / 2
    add(P, "AccentCase", s.rcyl(0.006, cw - 0.06, (cx, yh + 0.002, T + ch - 0.002), axis="X", seg=8, r=0.001,
                                bevel_seg=1))
    # ---- the lid: an aluminium tray (25 mm) lined with velvet, a cross cylinder under a strap, open and leaning back
    # 4 degrees from upright on the hinge at the base's back edge. Built lying open face up, then turned up.
    lh = 0.025
    lz = 0.020                                               # the lid velvet's face (local, lying open face up)
    L = {"AccentCase": [hollow_box((cw, cd, lh), (0, 0, lh / 2), 0.008, r=0.008)],
         "AccentVelvet": [s.rbox((cw - 0.012, cd - 0.012, 0.013), (0, 0, 0.0135), r=0.003, seg=1)],
         "AccentStrap": [s.rbox((cw - 0.01, 0.025, 0.003), (0, 0.12, lh + 0.001), r=0.001, seg=1)],
         "AccentRimBlack": [], "AccentLens": [], "AccentRim": []}
    L["AccentRim"].append(s.rcyl(0.019, 0.006, (0.05, 0.06, lz + 0.001), seg=8, r=0.0, bevel_seg=1))
    L["AccentLens"].append(s.rcyl(0.0152, 0.0062, (0.05, 0.06, lz + 0.0016), seg=6, r=0.0, bevel_seg=1,
                                  rot=(0, 0, math.pi / 6)))
    L["AccentRimBlack"].append(rod((0.05, 0.072, lz + 0.002), (0.05, 0.17, lz + 0.002), 0.004, seg=6))
    lid_extra = [shapebake.plate((0.09, 0.09), (-0.12, -0.02, lz), "Z", r=0.01, proud=0.0008),
                 shapebake.plate((0.09, 0.09), (-0.12, -0.02 - 0.1, lz), "Z", r=0.01, proud=0.0008)]
    hinge_z = T - 0.001 + ch - 0.003
    for name, bms in L.items():
        for b in bms:
            # lying open face up -> standing with its open face toward -Y, its bottom edge on the hinge
            bmesh.ops.rotate(b, cent=Vector((0, 0, 0)), matrix=Matrix.Rotation(math.pi / 2, 3, "X"), verts=b.verts)
            bmesh.ops.translate(b, vec=Vector((cx, yh - 0.004 + lh, hinge_z + cd / 2)), verts=b.verts)
        turned(bms, -4 * DEG, (cx, yh, hinge_z))
        add(P, name, *bms)
    for b in lid_extra:
        bmesh.ops.rotate(b, cent=Vector((0, 0, 0)), matrix=Matrix.Rotation(math.pi / 2, 3, "X"), verts=b.verts)
        bmesh.ops.translate(b, vec=Vector((cx, yh - 0.004 + lh, hinge_z + cd / 2)), verts=b.verts)
    extra += turned(lid_extra, -4 * DEG, (cx, yh, hinge_z))
    # ---- the trial frame on the top's back right
    trial_frame(P, 0.25, 0.09, T)
    centre_footprint(P, extra)
    shapebake.detail("trial_lens_cabinet", extra, waves=0.0002, wavy=("Body",))
    return export("trial_lens_cabinet", P)


MODELS = {
    "vision_chart": model_vision_chart,
    "trial_lens_cabinet": model_trial_lens_cabinet,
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
