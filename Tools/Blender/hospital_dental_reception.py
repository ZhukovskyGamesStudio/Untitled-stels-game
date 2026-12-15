"""The dental clinic's front of house modelled as the things they are made of (skill designed-model): the practice's
front desk (dental_reception), the waiting room's children's corner (kids_corner), the oral-care retail stand by the
desk (oral_care_display) and the waiting room's fish tank (aquarium). Brief: Logs/designed/dental/brief.md.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_dental_reception.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=dental_reception,kids_corner,oral_care_display,aquarium
      bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material),
Accent… / Trim… (a part of another real material has a name of its own for AssetBuilder.Surfaces.PartSurfaces), Eye (a
screen). The desk's pedestal drawers open to the staff (Items.Storage, OpensBack: BodyDrawer{n}, riders end in Drawer{n}); the
stand's cupboard fronts are static detail.
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_lab import pull  # noqa: E402
from hospital_ward import export  # noqa: E402
from office_tables import monitor  # noqa: E402
from rooms2_work import prism, rod  # noqa: E402

DEG = math.pi / 180


def flat_caps(bm):
    """Triangulate a prism's big (possibly concave) caps here, so no importer has to guess them."""
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    return bm


def strip(front, back, z0, z1, bevel=0.0, seg=1):
    """A slab in plan between two polylines of the same length (front and back, both from -X to +X), z0..z1 thick,
    built of quads (curved counter parts: every cap face a quad), its rims bevelled."""
    bm = bmesh.new()
    n = len(front)
    fb = [bm.verts.new((x, y, z0)) for x, y in front]
    ft = [bm.verts.new((x, y, z1)) for x, y in front]
    bb = [bm.verts.new((x, y, z0)) for x, y in back]
    bt = [bm.verts.new((x, y, z1)) for x, y in back]
    for i in range(n - 1):
        bm.faces.new((fb[i], fb[i + 1], ft[i + 1], ft[i]))       # front face
        bm.faces.new((bb[i + 1], bb[i], bt[i], bt[i + 1]))       # back face
        bm.faces.new((ft[i], ft[i + 1], bt[i + 1], bt[i]))       # top
        bm.faces.new((fb[i + 1], fb[i], bb[i], bb[i + 1]))       # bottom
    bm.faces.new((fb[0], ft[0], bt[0], bb[0]))
    bm.faces.new((ft[-1], fb[-1], bb[-1], bt[-1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel:
        s.bevel_edges(bm, bevel, seg, angle=30)
    return bm


# --------------------------------------------------------------------------- the front desk

R_LEDGE = 3.205         # the plan radius of the ledge's front edge (2.0 wide, bowed 16 cm toward the visitors)
YC = -0.40 + R_LEDGE    # the bow's centre (far behind the desk)


def arc(r, x0, x1, n):
    """Points of the desk's bow at radius r from x0 to x1 (concentric with the ledge's front)."""
    return [(x, YC - math.sqrt(r * r - x * x)) for x in (x0 + (x1 - x0) * i / n for i in range(n + 1))]


def band(r_out, r_in, x, z0, z1, n=16, bevel=0.0, seg=1):
    """A curved slab of the desk's front between radii r_out (its visitor face) and r_in, -x..x, z0..z1."""
    return strip(arc(r_out, -x, x, n), arc(r_in, -x, x, n), z0, z1, bevel, seg)


def on_bow(r, x, z, w, h, proud=0.0006):
    """A baked plate (w wide, h tall) lying on the bow's face at radius r, at x and height z."""
    th = math.asin(x / r)
    b = shapebake.plate((w, h), (0, 0, 0), "-Y", r=0.0005, proud=proud)
    return s.place(b, (x, YC - math.sqrt(r * r - x * x), z), (0, 0, th))


def model_dental_reception():
    """Dental practice front desk 2.00 x 0.80, a transaction ledge at 1.10 to the visitors (-Y), a work top at 0.74 for
    the staff behind it (+Y).

    The real thing (a modern private practice's reception): a counter bowed 16 cm toward the waiting room, its face a
    light oak veneer panel in three leaves (the joints baked), floating over a dark plinth recessed 3.5 cm, a 6 cm mint
    accent band along the panel's foot, a big mint tooth logo in relief in the middle of the oak; a 40 mm white solid-surface ledge 30 cm deep with a soft rounded front edge
    overhanging the oak by 10 cm (its deep shadow line); white solid-surface end gables standing 1 cm over the ledge and
    stepping down behind it to the work top. Behind: a white lining under the ledge's back edge, a pale grey laminate
    work top 25 mm, a white pedestal of three drawers under its right end (they open to the staff: BodyDrawer0..2), knee space in the middle; on it a monitor
    facing the receptionist (its top shows over the ledge) and a desk phone; on the ledge a hand-sanitiser pump bottle
    and an acrylic leaflet stand at the ends.

    What reads at 3-5 m: the warm oak bow under the bright white ledge and its shadow, the mint line at the floor, the
    white end frames, the monitor's back over the ledge.

    Loot: the ledge at z 1.100, clear for x -0.60..0.60 over its 0.30 depth (y from the bow's front edge, -0.40 at
    x 0, -0.34 at x +-0.6, to 0.30 behind it); the work top at z 0.740, clear for x 0.35..0.90, y 0.10..0.37."""
    P = parts("Body", "TrimTop", "AccentStrip", "AccentKick", "AccentLining", "AccentWorktop", "AccentPedestal",
              "AccentHandle", "AccentMonitor", "Eye", "AccentPhone", "AccentBottle", "AccentPump", "AccentAcrylic",
              "AccentLeaflet")
    extra = []
    xe = 0.96                                   # the gables' inner faces
    xi = xe + 0.002                              # everything between them goes 2 mm into them
    r_oak = R_LEDGE - 0.10                       # the oak face, 10 cm behind the ledge's front
    ledge_z0, ledge_z1 = 1.06, 1.10
    top_z = 0.74
    # ---- the visitors' face: the plinth, the mint band, the oak panel
    add(P, "AccentKick", band(r_oak - 0.035, r_oak - 0.09, xi, 0.0, 0.104, n=10, bevel=0.003))
    add(P, "AccentStrip", band(r_oak + 0.003, r_oak - 0.02, xi, 0.10, 0.164, n=12, bevel=0.003))
    cap_z = ledge_z0 - 0.024                     # the counter's cap: the ledge floats 24 mm over it on steel pins
    add(P, "Body", band(r_oak, r_oak - 0.025, xi, 0.16, cap_z, n=16, bevel=0.004))
    for x in (-0.32, 0.32):                      # the veneer leaves' joints
        extra.append(on_bow(r_oak, x, 0.58, 0.003, 0.86))
    # the practice's mark on the oak: a plain mint tooth, 36 cm tall, 8 mm proud (4 mm into the veneer)
    t_ = prism(tooth(0.28, 0.36), "Y", -0.006, 0.006, bevel=0.003, seg=1)
    add(P, "AccentStrip", flat_caps(s.place(t_, (0, -0.40 + 0.10 - 0.002, 0.63))))
    # ---- the ledge: 40 mm solid surface, 0.30 deep, its rims rounded
    add(P, "TrimTop", band(R_LEDGE, R_LEDGE - 0.30, xi, ledge_z0, ledge_z1, n=14, bevel=0.012, seg=2))
    # ---- the end gables: white solid surface 40 mm, 1 cm proud of the ledge's ends, stepping down behind it
    y_f = arc(R_LEDGE, xi, xi, 1)[0][1] - 0.01
    y_step = arc(R_LEDGE - 0.30, xi, xi, 1)[0][1] + 0.012
    for sx in (-1, 1):
        g_ = prism([(y_f, 0.0), (0.40, 0.0), (0.40, top_z + 0.02), (y_step, top_z + 0.02), (y_step, ledge_z1 + 0.01),
                    (y_f, ledge_z1 + 0.01)], "X", -0.02, 0.02, bevel=0.006, seg=2)
        add(P, "TrimTop", flat_caps(s.place(g_, (sx * (xe + 0.02), 0, 0))))
    # ---- the staff side: the lining under the ledge's back edge, the work top, the pedestal
    r_lin = R_LEDGE - 0.30 + 0.01
    add(P, "AccentLining", band(r_lin + 0.018, r_lin, xi, top_z - 0.002, cap_z, n=8, bevel=0.002),
        band(r_oak - 0.012, r_lin + 0.006, xi, cap_z - 0.018, cap_z + 0.002, n=8, bevel=0.002))      # the cap board
    for x in (-0.84, -0.28, 0.28, 0.84):         # the pins: polished steel stand-offs, two rows
        for r in (r_oak - 0.05, r_lin + 0.04):
            y = YC - math.sqrt(r * r - x * x)
            add(P, "AccentHandle", s.rcyl(0.012, ledge_z0 - cap_z + 0.006, (x, y, (cap_z + ledge_z0) / 2), seg=8, r=0.0))
    add(P, "AccentWorktop", strip(arc(r_oak - 0.022, -xi, xi, 16), [(x, 0.385) for x, _ in arc(r_oak, -xi, xi, 16)],
                                  top_z - 0.025, top_z, bevel=0.004, seg=1))
    px0, px1, py0, py1 = 0.48, 0.94, 0.1, 0.37        # the pedestal under the right end, its fronts to the staff (+Y)
    pc = (px0 + px1) / 2
    # (the pedestal opens to the staff, Items.Storage with OpensBack: a hollow carcass open toward +Y, its fronts the
    # drawers BodyDrawer0..2 each with its tray, the pulls riding as AccentHandleDrawer{n}; built facing -Y, mirrored)
    def to_back(bms):
        return [s.place(b, scale=(1, -1, 1)) for b in bms]
    ped_z1 = top_z - 0.025 + 0.003
    add(P, "AccentPedestal", *to_back(s.cupboard(px0, px1, -(py1 - 0.02), -py0, 0.06, ped_z1, t=0.016, r=0.003)))
    add(P, "AccentKick", s.rbox((px1 - px0 - 0.03, py1 - py0 - 0.07, 0.064), (pc, (py0 + py1) / 2 - 0.03, 0.032), r=0.003,
                                seg=1))
    z = top_z - 0.025 - 0.004
    for n, h in enumerate((0.14, 0.18, z - 0.064 - 0.14 - 0.18 - 0.008)):
        P[f"BodyDrawer{n}"] = [s.rbox((px1 - px0 - 0.006, 0.018, h), (pc, py1 - 0.009 + 0.006, z - h / 2), r=0.003, seg=1)]
        P[f"BodyDrawer{n}"] += to_back(s.tray(px0 + 0.02, px1 - 0.02, -(py1 - 0.009 + 0.006 - 0.009) + 0.001, -py0 - 0.02, z - h + 0.012,
                                              h - 0.03, t=0.01, r=0.0))
        P[f"AccentHandleDrawer{n}"] = pull(pc, z - 0.03, py1 + 0.006, out=1, length=0.24, r=0.005, stand=0.031)
        z -= h + 0.004
    # ---- on the work top: the monitor facing the receptionist (its top over the ledge), the phone
    housing, glass = monitor(-0.25, 0.075, top_z, 0.56, 0.33, lift=0.1, facing=1)
    add(P, "AccentMonitor", *housing)
    add(P, "Eye", glass)
    ph_x, ph_y = 0.2, 0.2
    add(P, "AccentPhone", s.rbox((0.2, 0.19, 0.05), (ph_x, ph_y, top_z + 0.022), r=0.012, seg=2, taper=(1.0, 0.7)),
        s.rbox((0.055, 0.2, 0.035), (ph_x - 0.06, ph_y + 0.005, top_z + 0.058), r=0.016, seg=2))
    extra.append(shapebake.plate((0.08, 0.06), (ph_x + 0.035, ph_y, top_z + 0.047), "Z", r=0.004, proud=0.0007))  # keys
    # ---- on the ledge: a sanitiser pump bottle at the right end, a leaflet stand at the left end
    bx, by = 0.8, arc(R_LEDGE - 0.15, 0.8, 0.8, 1)[0][1]
    add(P, "AccentBottle", s.lathe([(0.0, 0.0), (0.032, 0.0), (0.034, 0.01), (0.034, 0.13), (0.026, 0.148), (0.012, 0.155),
                                    (0.0, 0.155)], seg=12, loc=(bx, by, ledge_z1 - 0.002)))
    add(P, "AccentPump", s.rcyl(0.011, 0.04, (bx, by, ledge_z1 + 0.17), seg=8, r=0.002, bevel_seg=1),
        s.rbox((0.016, 0.055, 0.014), (bx, by - 0.018, ledge_z1 + 0.193), r=0.005, seg=1))
    lx, ly = -0.8, arc(R_LEDGE - 0.14, -0.8, -0.8, 1)[0][1]
    lean = (-14 * DEG, 0, 0)                     # the leaflets lean back, their faces to the visitors
    add(P, "AccentAcrylic", s.rbox((0.17, 0.11, 0.008), (lx, ly, ledge_z1 + 0.002), r=0.002, seg=1),
        s.place(s.rbox((0.17, 0.006, 0.17), (0, 0.0, 0.085), r=0.002, seg=1), (lx, ly + 0.03, ledge_z1), lean),
        s.place(s.rbox((0.17, 0.03, 0.05), (0, -0.016, 0.03), r=0.002, seg=1), (lx, ly + 0.03, ledge_z1), lean))
    for k, dx in enumerate((-0.04, 0.04)):
        add(P, "AccentLeaflet", s.place(s.rbox((0.075, 0.01, 0.16 - 0.015 * k), (dx, -0.009, 0.088 - 0.0075 * k), r=0.0),
                                        (lx, ly + 0.03, ledge_z1 + 0.003), lean))
    centre_footprint(P, extra)
    shapebake.detail("dental_reception", extra, waves=0.0002, wavy=("Body",))
    return export("dental_reception", P)


# --------------------------------------------------------------------------- the children's corner

PLASTIC = ("AccentPlasticRed", "AccentPlasticBlue", "AccentPlasticYellow", "AccentPlasticGreen")


def kid_chair(P, colour, x, y, yaw):
    """A one-piece moulded children's chair (seat 0.30 high) at (x, y), its front turned by yaw from -Y: a seat with a
    rolled front edge, four thick splayed legs tapering to the floor, one raked back panel with a hand hole (baked)."""
    bms = [s.rbox((0.31, 0.29, 0.05), (0, 0, 0.30 - 0.025), r=0.02, seg=2)]
    for sx in (-1, 1):                              # splayed legs, tapering to the floor (their ends rounded in the bake)
        for sy in (-1, 1):
            bms.append(s.rcyl(0.026, 0.27, (sx * 0.105, sy * 0.095, 0.138), seg=8, r=0.0, radius2=0.034,
                              rot=(sy * 6 * DEG, -sx * 6 * DEG, 0)))
    # the back: one moulded panel rising out of the seat's back edge, raked back 12°
    bms.append(s.rbox((0.29, 0.045, 0.24), (0, 0.13, 0.385), r=0.02, seg=2, rot=(-12 * DEG, 0, 0)))
    for b in bms:
        s.place(b, (x, y, 0), (0, 0, yaw))
    add(P, colour, *bms)
    hole = shapebake.plate((0.11, 0.03), (0, -0.0225, 0.07), "-Y", r=0.012, proud=0.0007)
    return s.place(s.place(s.place(hole, rot=(-12 * DEG, 0, 0)), (0, 0.13, 0.385)), (x, y, 0), (0, 0, yaw))


def bead_maze(P, cx, cy, z0):
    """A wooden bead maze on the table at (cx, cy): a beech block, four coated wires looping over it, beads on them."""
    add(P, "Body", s.rbox((0.24, 0.16, 0.04), (cx, cy, z0 + 0.019), r=0.008, seg=2))
    rng = random.Random(4)
    loops = [(-0.09, 0.09, -0.04, 0.17), (-0.1, 0.06, 0.0, 0.13), (-0.04, 0.1, 0.04, 0.2), (-0.07, 0.03, -0.02, 0.1)]
    for k, (xa, xb, yo, h) in enumerate(loops):
        pts = []
        for i in range(11):
            t = i / 10
            x = xa + (xb - xa) * t
            z = 0.03 + h * math.sin(math.pi * t) ** 0.8 + 0.025 * math.sin(3 * math.pi * t) * (k % 2)
            pts.append((cx + x, cy + yo + 0.02 * math.sin(2 * math.pi * t), z0 + z))
        add(P, PLASTIC[k], s.tube(pts, 0.005, res=0, smooth=True, segments_per=1))
        for t in (0.25, 0.42, 0.7):
            i = t * 10
            p = Vector(pts[int(i)]).lerp(Vector(pts[min(10, int(i) + 1)]), i - int(i))
            col = PLASTIC[(k + 1 + int(t * 7)) % 4]
            add(P, col, s.rbox((0.03, 0.03, 0.03), tuple(p), r=0.008, seg=1, rot=(0, 0, rng.uniform(0, 1))))


def toy_crate(P, extra, cx, cy, yaw):
    """A pine toy crate 0.48 x 0.34 x 0.30 at (cx, cy): corner posts, three boards a side with gaps between, a bottom,
    hand holes in the ends (baked); in it a ball, a toy lorry and wooden blocks sticking over the top."""
    W, D, H = 0.48, 0.34, 0.30
    bms = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            bms.append(s.rbox((0.03, 0.03, H), (sx * (W / 2 - 0.015), sy * (D / 2 - 0.015), H / 2), r=0.004, seg=1))
    bms.append(s.rbox((W - 0.02, D - 0.02, 0.012), (0, 0, 0.026), r=0.002, seg=1))
    for z in (0.065, 0.155, 0.25):
        for sy in (-1, 1):
            bms.append(s.rbox((W - 0.03, 0.014, 0.08), (0, sy * (D / 2 - 0.01), z), r=0.0))   # (edges rounded in the bake)
        for sx in (-1, 1):
            bms.append(s.rbox((0.014, D - 0.03, 0.08), (sx * (W / 2 - 0.01), 0, z), r=0.0))
    for b in bms:
        s.place(b, (cx, cy, 0), (0, 0, yaw))
    add(P, "AccentCrate", *bms)
    for sx in (-1, 1):
        extra.append(s.place(shapebake.plate((0.1, 0.03), (sx * (W / 2 - 0.003 + 0.0002), 0, 0.25), "X" if sx > 0 else "-X",
                                             r=0.012, proud=0.0007), (cx, cy, 0), (0, 0, yaw)))
        extra += [s.place(b, (cx, cy, 0), (0, 0, yaw)) for b in
                  shapebake.rivets([(sx * (W / 2 - 0.015), -D / 2 - 0.0002, z) for z in (0.065, 0.155, 0.25)], "-Y", r=0.003,
                                   h=0.0008)]
    toys = [(PLASTIC[0], s.ball(0.085, (0.1, 0.03, 0.27), seg=10)),
            (PLASTIC[2], s.rbox((0.2, 0.1, 0.07), (-0.1, -0.03, 0.26), r=0.012, seg=1, rot=(0, 0.25, 0.2))),   # a lorry's body
            (PLASTIC[1], s.rbox((0.08, 0.1, 0.07), (-0.2, -0.03, 0.3), r=0.012, seg=1, rot=(0, 0.25, 0.2))),   # its cab
            (PLASTIC[3], s.rbox((0.06, 0.06, 0.06), (-0.02, 0.1, 0.28), r=0.006, seg=1, rot=(0.4, 0.3, 0))),
            (PLASTIC[1], s.rbox((0.06, 0.06, 0.06), (0.17, -0.09, 0.27), r=0.006, seg=1, rot=(0.2, 0.6, 0.3)))]
    for col, b in toys:
        add(P, col, s.place(b, (cx, cy, 0), (0, 0, yaw)))
    # the toys fill the crate under them: a heap (one rough slab of mixed toys, its top just under the ones on show)
    add(P, PLASTIC[3], s.place(s.rbox((W - 0.05, D - 0.05, 0.18), (0, 0, 0.12), r=0.01, seg=1), (cx, cy, 0), (0, 0, yaw)))


def stacking_rings(P, cx, cy, z0):
    """A stacking-rings toy standing on the mat: a wooden base and pole, five rings in rainbow colours, a ball on top."""
    add(P, "Body", s.rcyl(0.078, 0.03, (cx, cy, z0 + 0.014), seg=12, r=0.006, bevel_seg=1),
        s.rcyl(0.013, 0.24, (cx, cy, z0 + 0.135), seg=8, r=0.003, bevel_seg=1))
    z = z0 + 0.03
    for k, (r, h) in enumerate(((0.072, 0.042), (0.062, 0.039), (0.053, 0.036), (0.044, 0.034), (0.035, 0.031))):
        add(P, PLASTIC[k % 4], s.rcyl(r, h, (cx, cy, z + h / 2 - 0.001), seg=9, r=min(0.011, h * 0.44), bevel_seg=1))
        z += h - 0.002
    add(P, PLASTIC[0], s.ball(0.028, (cx, cy, z + 0.024), seg=8))


def model_kids_corner():
    """Children's corner of a dental waiting room, 1.20 x 1.20, on a foam puzzle mat.

    The real thing (any practice's waiting room): a mat of four interlocking foam tiles in bright colours (the
    interlocking teeth baked), a low round play table 0.60 across at 0.50 high — a white laminate top on four beech
    legs —, three one-piece moulded children's chairs in red, blue and yellow pulled up to it at odd angles, a pine toy
    crate in the back corner with a ball, a toy lorry and blocks sticking over its rim, a wooden bead maze on the table,
    a stacking-rings toy and two blocks on the mat.

    What reads at 3-5 m: the four bright squares on the floor, the white disc of the table with the three primary-colour
    chairs round it, the wire loops of the bead maze, the crate's slats.

    Loot: the table top at z 0.500 (a disc r 0.30 centred at x -0.045, y -0.036 after centring), clear on its front
    half, y < -0.06 (the bead maze stands at x -0.09..0.16, y -0.02..0.15)."""
    P = parts("Body", "TrimTop", "AccentCrate", "AccentMat", "AccentMatBlue", "AccentMatGreen", "AccentMatYellow", *PLASTIC)
    extra = []
    # ---- the mat: four 0.6 tiles, 12 mm foam, a 1 mm gap at the joins (their teeth baked over them)
    mats = (("AccentMat", -1, -1), ("AccentMatBlue", 1, -1), ("AccentMatGreen", -1, 1), ("AccentMatYellow", 1, 1))
    for name, sx, sy in mats:
        add(P, name, s.rbox((0.5995, 0.5995, 0.012), (sx * 0.30025, sy * 0.30025, 0.006), r=0.003, seg=1))
    for k in range(4):                                # the jigsaw teeth along the joins
        for axis, t in (("x", -0.45 + 0.3 * k), ("y", -0.45 + 0.3 * k)):
            loc = (t, 0.0, 0.012) if axis == "x" else (0.0, t, 0.012)
            extra.append(shapebake.plate((0.05, 0.05), loc, "Z", r=0.012, proud=0.0006))
    # ---- the table: a white top 0.60 across on four beech legs, an apron disc under it
    tx, ty, top = -0.05, -0.05, 0.50
    add(P, "TrimTop", s.rcyl(0.3, 0.034, (tx, ty, top - 0.017), seg=28, r=0.012, bevel_seg=2))
    add(P, "Body", s.rcyl(0.22, 0.03, (tx, ty, top - 0.024 - 0.012), seg=16, r=0.0))
    for k in range(4):
        a = (45 + 90 * k) * DEG
        add(P, "Body", s.rcyl(0.036, top - 0.024 - 0.012 + 0.002, (tx + 0.17 * math.cos(a), ty + 0.17 * math.sin(a),
                                                                   0.012 + (top - 0.036 - 0.012) / 2), seg=8, r=0.0,
                              radius2=0.034))
    # ---- the chairs pulled up to it, a little crooked
    for col, a, jit, dist in ((PLASTIC[0], 180, 9, 0.37), (PLASTIC[1], 268, -12, 0.38), (PLASTIC[2], 352, 6, 0.38)):
        ar = a * DEG
        extra.append(kid_chair(P, col, tx + dist * math.cos(ar), ty + dist * math.sin(ar), ar - math.pi / 2 + jit * DEG))
    bead_maze(P, tx + 0.08, ty + 0.1, top)
    toy_crate(P, extra, 0.33, 0.39, -6 * DEG)
    stacking_rings(P, -0.42, 0.4, 0.012)
    add(P, PLASTIC[1], s.rbox((0.08, 0.08, 0.08), (-0.28, 0.46, 0.012 + 0.039), r=0.008, seg=1, rot=(0, 0, 0.5)))
    add(P, PLASTIC[0], s.rbox((0.08, 0.08, 0.08), (0.42, -0.45, 0.012 + 0.039), r=0.008, seg=1, rot=(0, 0, -0.3)))
    centre_footprint(P, extra)
    shapebake.detail("kids_corner", extra, waves=0.0)
    return export("kids_corner", P, soft=("AccentPlasticRed", "AccentPlasticBlue", "AccentPlasticYellow", "AccentPlasticGreen"))


# --------------------------------------------------------------------------- the oral-care display stand

PACKS = ("AccentPackRed", "AccentPackBlue", "AccentPackWhite", "AccentPackGreen")


def tooth(w, h):
    """A plain molar pictogram's outline (x, z), w wide and h tall, its middle at the origin: a crown with two soft
    cusps, two roots."""
    half = [(0.0, 0.40), (0.1, 0.47), (0.22, 0.5), (0.34, 0.49), (0.43, 0.43), (0.49, 0.32), (0.5, 0.18), (0.47, 0.03),
            (0.41, -0.12), (0.36, -0.3), (0.32, -0.45), (0.27, -0.5), (0.21, -0.47), (0.17, -0.33), (0.11, -0.16),
            (0.04, -0.1), (0.0, -0.09)]
    pts = [(x * w, z * h) for x, z in half] + [(-x * w, z * h) for x, z in reversed(half[1:-1])]
    return pts


def model_oral_care_display():
    """Oral-care retail stand 0.60 x 0.35 x 1.60 beside the desk, its shelves to the visitors (-Y).

    The real thing (the toothbrush and toothpaste stand of a practice's waiting room): a slim white tower — two side
    panels whose front edges slope back as they rise (deep at the foot, shallow at the top), a pale mint back panel, a
    dark recessed plinth, a white top and a white header panel over it with a plain mint tooth pictogram; four shelves
    slanting 15° toward the visitor, each with a clear acrylic lip: bottles of mouthwash at the bottom, toothpaste
    cartons stacked three high, a row of toothbrush packs standing up, small floss and paste cartons at the top — every
    row a slab of one colour with the packs' joins baked.

    What reads at 3-5 m: the white tower with the tooth on top, the bands of red, blue, white and green packs stepping
    back up the slanted shelves against the mint back.

    Loot: the top board at z 1.362, clear in front of the header for x -0.28..0.28, y -0.06..0.09 (the shelves are
    full)."""
    P = parts("Body", "AccentBack", "AccentKick", "AccentLip", "AccentPictogram", "AccentCap", *PACKS)
    extra = []
    W, D, H = 0.6, 0.35, 1.34
    yb = D / 2
    side = 0.02
    xi = W / 2 - side
    y_top_front = -0.07                                 # the sides' front edge at the top (at the foot: -D/2)

    def y_front(z):
        return -D / 2 + (y_top_front + D / 2) * z / H

    for sx in (-1, 1):
        sp = prism([(-D / 2, 0.0), (yb, 0.0), (yb, H), (y_top_front, H)], "X", -side / 2, side / 2, bevel=0.005, seg=2)
        add(P, "Body", s.place(sp, (sx * (W / 2 - side / 2), 0, 0)))
    add(P, "AccentKick", s.rbox((2 * xi + 0.004, D - 0.06, 0.075), (0, 0.02, 0.0375), r=0.003, seg=1))
    add(P, "Body", s.rbox((2 * xi + 0.004, D - 0.03, 0.02), (0, 0.0, 0.085), r=0.003, seg=1))            # the base deck
    add(P, "AccentBack", s.rbox((2 * xi + 0.004, 0.012, H - 0.07), (0, yb - 0.018, 0.07 + (H - 0.07) / 2), r=0.002, seg=1))
    add(P, "Body", s.rbox((W + 0.006, yb - y_top_front + 0.006, 0.022), (0, (yb + y_top_front) / 2, H + 0.009), r=0.005,
                          seg=2))                                                                     # the top
    # the header: a white panel on the top at the back, the tooth on its face (and on its back)
    hz0, hz1 = H + 0.018, 1.60
    hy = yb - 0.06
    add(P, "Body", s.rbox((W, 0.03, hz1 - hz0), (0, hy, (hz0 + hz1) / 2), r=0.008, seg=2))
    for face in (-1, 1):
        t = prism(tooth(0.15, 0.17), "Y", -0.004, 0.004, bevel=0.002, seg=1)
        add(P, "AccentPictogram", flat_caps(s.place(t, (0, hy + face * 0.0155, (hz0 + hz1) / 2))))
    extra.append(shapebake.plate((W - 0.04, 0.006), (0, hy - 0.015 - 0.0002, hz0 + 0.025), "-Y", r=0.002, proud=0.0006))
    # ---- the shelves: slanting 15°, front lips at these heights; their loads built in the shelf's own frame
    a = 15 * DEG
    rng = random.Random(9)
    for k, zf in enumerate((0.16, 0.47, 0.78, 1.07)):
        yf = y_front(zf) + 0.012
        d = (yb - 0.024 - yf) / math.cos(a) + 0.002     # to 2 mm into the back panel
        frame = ((0, yf, zf), (a, 0, 0))

        def put(name, bm):
            add(P, name, s.place(bm, *frame))

        put("Body", s.rbox((2 * xi + 0.004, d, 0.016), (0, d / 2, -0.008), r=0.003, seg=1))
        put("AccentLip", s.rbox((2 * xi, 0.006, 0.05), (0, 0.003, 0.009), r=0.002, seg=1))
        put("AccentBack", s.rbox((2 * xi - 0.01, 0.003, 0.014), (0, -0.0005, 0.0), r=0.0))          # its price strip
        y0 = 0.009                                        # the packs' front, just behind the lip (inside it 1 mm)
        if k == 0:                                        # mouthwash bottles: a row of 6, a slab of the rows behind
            for i in range(6):
                x = -xi + 0.045 + i * ((2 * xi - 0.09) / 5)
                col = ("AccentPackGreen", "AccentPackBlue")[i // 3]
                put(col, s.rbox((0.07, 0.06, 0.2), (x, y0 + 0.03, 0.1 - 0.002), r=0.018, seg=2))
                put("AccentCap", s.rcyl(0.018, 0.035, (x, y0 + 0.03, 0.2 + 0.015), seg=8, r=0.003, bevel_seg=1))
            put("AccentPackGreen", s.rbox((2 * xi - 0.02, d - 0.1, 0.18), (0, y0 + 0.065 + (d - 0.1) / 2, 0.088), r=0.01,
                                          seg=1))
        elif k == 1:                                      # toothpaste cartons lying, three high, three stacks
            for i in range(3):
                x = -xi + (2 * xi) * (i + 0.5) / 3
                col = PACKS[i]
                depth = d - 0.02
                for j in range(3 - (i == 2)):           # three cartons high (one stack sold down to two)
                    off = rng.uniform(-0.006, 0.006)
                    put(col, s.rbox((0.172, depth - 0.01, 0.036), (x + off, y0 + depth / 2 + 0.004 * j, 0.0175 + j * 0.0355),
                                    r=0.004, seg=1))
        elif k == 2:                                      # toothbrush packs standing, a row of 9
            n = 9
            pitch = (2 * xi - 0.01) / n
            for i in range(n):
                x = -xi + 0.005 + pitch * (i + 0.5)
                col = PACKS[(i + rng.randrange(2)) % 4] if i % 3 else "AccentPackBlue"
                hh = 0.23 + rng.uniform(-0.01, 0.01)
                put(col, s.rbox((pitch - 0.004, d - 0.04, hh), (x, y0 + 0.012 + (d - 0.04) / 2, hh / 2 - 0.002), r=0.004, seg=1))
                put("AccentLip", s.rbox((0.022, 0.016, hh * 0.72), (x, y0 + 0.012, hh * 0.52), r=0.0))   # the brush's blister
                extra.append(s.place(shapebake.plate((pitch - 0.02, 0.1), (x, y0 - 0.0002, hh * 0.6), "-Y", r=0.004,
                                                     proud=0.0007), *frame))      # the window on the brush
        else:                                             # small cartons: floss and travel paste, slabs of rows
            widths = (0.1, 0.12, 0.09, 0.13, 0.1)
            x = -xi + 0.008
            for i, w in enumerate(widths):
                col = PACKS[(i + 2) % 4]
                hh = (0.12, 0.08, 0.14, 0.09, 0.11)[i]
                put(col, s.rbox((w - 0.004, d - 0.03, hh), (x + w / 2, y0 + (d - 0.03) / 2, hh / 2 - 0.002), r=0.004, seg=1))
                x += w
    centre_footprint(P, extra)
    shapebake.detail("oral_care_display", extra, waves=0.0)
    return export("oral_care_display", P)


# --------------------------------------------------------------------------- the aquarium

def blade(P, rng, x, y, z0, h, lean, turn, w=0.026, name="AccentPlant", box=(1.0, 1.0)):
    """One sword-plant leaf rising from the gravel at (x, y, z0): a ribbon 2 mm thick, narrow at its stalk, w wide past
    its middle, pointed at its tip, h tall, arching over by lean toward turn (no further than the box: |x|, |y| inside
    the water). Returns its middle line (a fish may swim at one point of it)."""
    ex, ey = x + lean * math.cos(turn), y + lean * math.sin(turn)
    if abs(ex) > box[0] or abs(ey) > box[1]:
        k = min((box[0] - abs(x)) / max(1e-6, abs(ex - x)) if abs(ex) > box[0] else 1.0,
                (box[1] - abs(y)) / max(1e-6, abs(ey - y)) if abs(ey) > box[1] else 1.0)
        lean *= max(0.0, k)
    n = 5
    pts = []
    for i in range(n):
        t = i / (n - 1)
        bend = lean * t * t
        pts.append(Vector((x + bend * math.cos(turn), y + bend * math.sin(turn), z0 - 0.012 + h * t)))
    side = Vector((-math.sin(turn), math.cos(turn), 0.0))
    widths = (0.3, 0.8, 1.0, 0.6, 0.08)
    bm = bmesh.new()
    rings = []
    for i, c in enumerate(pts):
        tan = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        nrm = tan.cross(side).normalized()
        hw, ht = w * widths[i] / 2, 0.001
        rings.append([bm.verts.new(c + side * a * hw + nrm * b * ht) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    for A, B in zip(rings, rings[1:]):
        for j in range(4):
            bm.faces.new((A[j], A[(j + 1) % 4], B[(j + 1) % 4], B[j]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    add(P, name, bm)
    return [tuple(p) for p in pts]


def fish(P, name, x, y, z, yaw, L=0.045):
    """A small tropical fish (static): a lens body loft, a tail fin."""
    body = s.loft([(-L / 2, 0.0, 0.0), (-L * 0.32, L * 0.08, L * 0.17), (0.0, L * 0.13, L * 0.25), (L * 0.3, L * 0.09, L * 0.17),
                   (L / 2, 0.0, 0.0)], seg=8, axis="X")
    tail = prism([(0.0, 0.0), (-L * 0.28, L * 0.2), (-L * 0.22, 0.0), (-L * 0.28, -L * 0.2)], "Y", -0.0015, 0.0015)
    s.place(tail, (-L * 0.42, 0, 0))
    for b in (body, tail):
        add(P, name, s.place(b, (x, y, z), (0, 0, yaw)))


def model_aquarium():
    """Waiting-room fish tank 1.20 x 0.45, 1.40 tall: the tank on its own cabinet stand.

    The real thing (a 250-litre community tank): a dark graphite cabinet stand 0.75 high — top, sides, two flush
    handle-less fronts with dark 4 mm gaps, a black recessed plinth; on it a glass tank 0.55 tall of 8 mm panes held in a
    black plastic frame at the foot and the top; a dark blue backdrop film on the back pane; inside: water with a slight
    blue tint 4 cm under the rim, a bed of pale gravel sloping up to the back, grey rocks, clumps of green plants (tall
    at the back corners, low at the front), a black internal filter in the back left corner, six small fish among the
    plants; over it the black hood with a feeding flap and a white LED strip under its front edge.

    What reads at 3-5 m: the bright blue-tinted box over the dark stand, the green plants against the dark backdrop,
    the sandy band of gravel, the black frame lines and hood.

    Loot: the hood at z 1.400, clear for x -0.58..0.58, y -0.21..0.21 (flat but for the baked flap)."""
    rng = random.Random(21)
    P = parts("Body", "AccentKick", "AccentGap", "AccentGlass", "AccentRim", "AccentWater", "AccentBackdrop",
              "AccentGravel", "AccentRock", "AccentWood", "AccentPlant", "AccentPlantRed", "AccentFish", "AccentFishBlue", "AccentHood",
              "AccentLight")
    extra = []
    W, D = 1.2, 0.45
    sz = 0.75                                         # the stand's top
    # ---- the stand: carcass, fronts with dark gaps over a black inner panel, recessed plinth
    add(P, "Body", s.rbox((W, D, 0.025), (0, 0, sz - 0.0125), r=0.004, seg=2))
    for sx in (-1, 1):
        add(P, "Body", s.rbox((0.022, D - 0.004, sz - 0.08 - 0.022), (sx * (W / 2 - 0.011), 0.0, 0.08 + (sz - 0.1) / 2),
                              r=0.003, seg=1))
    add(P, "AccentKick", s.rbox((W - 0.06, D - 0.07, 0.085), (0, 0.025, 0.0425), r=0.003, seg=1))
    add(P, "AccentGap", s.rbox((W - 0.04, 0.02, sz - 0.025 - 0.08 + 0.004), (0, -D / 2 + 0.03, 0.08 + (sz - 0.105) / 2),
                               r=0.0))
    fz0, fz1 = 0.085, sz - 0.025 - 0.004
    for sx in (-1, 1):
        x0, x1 = (-W / 2 + 0.024, -0.002) if sx < 0 else (0.002, W / 2 - 0.024)
        add(P, "Body", s.rbox((x1 - x0, 0.019, fz1 - fz0), ((x0 + x1) / 2, -D / 2 + 0.0105, (fz0 + fz1) / 2), r=0.003,
                              seg=2))
    add(P, "Body", s.rbox((W - 0.044, D - 0.06, 0.02), (0, 0.01, 0.09), r=0.002, seg=1),          # the bottom board
        s.rbox((W - 0.04, 0.012, sz - 0.025 - 0.08 + 0.004), (0, D / 2 - 0.008, 0.08 + (sz - 0.105) / 2), r=0.002, seg=1))
    # (and the back panel)
    # ---- the tank: 8 mm panes, a black frame at the foot and the top
    t = 0.008
    gz0, gz1 = sz + 0.004, sz + 0.595
    zb = gz0 + t                                      # the bottom pane's top
    gx, gy = W / 2 - 0.01, D / 2 - 0.01               # the panes' outer faces (set in 1 cm on the stand)
    add(P, "AccentGlass", s.rbox((2 * gx, 2 * gy, t), (0, 0, gz0 + t / 2), r=0.0015, seg=1))
    for sy in (-1, 1):                                # (the panes' ends stand 1-2 mm apart in height: no shared planes)
        add(P, "AccentGlass", s.rbox((2 * gx, t, gz1 - gz0 - 0.002), (0, sy * (gy - t / 2), (gz0 + gz1) / 2 + 0.001), r=0.0015,
                                     seg=1))
    for sx in (-1, 1):
        add(P, "AccentGlass", s.rbox((t, 2 * gy - 2 * t + 0.003, gz1 - gz0 - 0.005), (sx * (gx - t / 2), 0, (gz0 + gz1) / 2 + 0.0015),
                                     r=0.0015, seg=1))
    for zc, hh in ((gz0 + 0.012, 0.028), (gz1 - 0.008, 0.022)):    # the frames: four bars each, mitred by overlap
        for sy in (-1, 1):
            add(P, "AccentRim", s.rbox((2 * gx + 0.012, 0.012, hh), (0, sy * (gy + 0.002), zc), r=0.0015, seg=1))
        for sx in (-1, 1):
            add(P, "AccentRim", s.rbox((0.012, 2 * gy + 0.008, hh), (sx * (gx + 0.002), 0, zc), r=0.0015, seg=1))
    add(P, "AccentBackdrop", s.rbox((2 * gx - 0.03, 0.003, gz1 - gz0 - 0.06), (0, gy + 0.001, (gz0 + gz1) / 2 - 0.004),
                                    r=0.0))
    # ---- inside: the water, the gravel, rocks, plants, the filter, the fish
    wx, wy = gx - t - 0.0015, gy - t - 0.0015
    wz1 = gz1 - 0.04
    add(P, "AccentWater", s.rbox((2 * wx, 2 * wy, wz1 - zb - 0.0015), (0, 0, (zb + 0.0015 + wz1) / 2), r=0.0))
    gravel = prism([(-gy + t - 0.001, zb - 0.002), (gy - t + 0.001, zb - 0.002), (gy - t + 0.001, zb + 0.085),
                    (0.0, zb + 0.06), (-gy + t - 0.001, zb + 0.035)], "X", -gx + t - 0.001, gx - t + 0.001)
    add(P, "AccentGravel", gravel)

    def g_top(y):                                     # the gravel's top at depth y
        f = (y + gy) / (2 * gy)
        return zb + (0.035 + 0.05 * f if f < 0.5 else 0.06 + 0.05 * (f - 0.5)) - 0.002

    for i in range(260):                              # baked pebbles on the gravel's top
        x, y = rng.uniform(-gx + 0.02, gx - 0.02), rng.uniform(-gy + 0.02, gy - 0.02)
        extra.append(s.place(s.ball(rng.uniform(0.004, 0.008), seg=6, scale=(1, 1, 0.35)), (x, y, g_top(y) + 0.002)))
    for x, y, r, sc in ((-0.3, 0.04, 0.085, (1.3, 0.9, 0.8)), (-0.16, 0.1, 0.06, (1.0, 1.1, 0.85)),
                        (0.34, -0.05, 0.07, (1.2, 0.9, 0.65))):
        rock = bmesh.new()
        bmesh.ops.create_icosphere(rock, subdivisions=2, radius=r)
        for v in rock.verts:
            v.co *= 1.0 + rng.uniform(-0.12, 0.12)
        s.place(rock, (x, y, g_top(y) + r * sc[2] * 0.55), (0, 0, rng.uniform(0, 3)), scale=sc)
        add(P, "AccentRock", rock)
    swim = []
    clumps = ((-0.47, 0.11, 8, 0.4, "AccentPlant"), (0.47, 0.12, 8, 0.42, "AccentPlant"), (-0.05, 0.13, 6, 0.32, "AccentPlantRed"),
              (-0.3, -0.07, 5, 0.13, "AccentPlant"), (0.4, -0.1, 4, 0.11, "AccentPlant"), (-0.2, 0.14, 5, 0.24, "AccentPlant"))
    for cx, cy, n, h, name in clumps:
        for i in range(n):
            a = 2 * math.pi * i / n + rng.uniform(-0.3, 0.3)
            bx, by = cx + 0.025 * math.cos(a), cy + 0.02 * math.sin(a)
            pts = blade(P, rng, bx, by, g_top(by), h * rng.uniform(0.7, 1.05), h * rng.uniform(0.25, 0.5), a,
                        w=0.045 if h > 0.2 else 0.03, name=name, box=(wx - 0.016, wy - 0.016))
            if h > 0.2 and math.sin(a) < -0.3:      # a leaf arching toward the front: a fish by it
                swim.append(pts[3])
    # a gnarled root of driftwood lying across the gravel, rising toward the back
    add(P, "AccentWood", s.tube([(-0.02, -0.07, g_top(-0.07) - 0.01), (0.08, -0.01, g_top(-0.01) + 0.012),
                                 (0.17, 0.05, g_top(0.05) + 0.05), (0.26, 0.1, g_top(0.1) + 0.13), (0.3, 0.13, g_top(0.13) + 0.2)],
                                0.028, res=1, segments_per=3, radii=[1.0, 1.0, 0.85, 0.6, 0.3]),
        s.tube([(0.14, 0.03, g_top(0.03) + 0.03), (0.2, -0.04, g_top(-0.04) + 0.07), (0.26, -0.06, g_top(-0.06) + 0.1)],
               0.014, res=1, segments_per=3, radii=[1.0, 0.7, 0.3]))
    add(P, "AccentRim", s.rbox((0.07, 0.05, 0.3), (-gx + t + 0.034, gy - t - 0.024, wz1 - 0.15 - 0.02), r=0.008, seg=1),
        s.rcyl(0.008, 0.05, (-gx + t + 0.05, gy - t - 0.045, wz1 - 0.02), seg=8, r=0.002, bevel_seg=1))      # the filter
    for k in range(6):                                # its intake slots
        extra.append(shapebake.plate((0.04, 0.004), (-gx + t + 0.034, gy - t - 0.049 - 0.0002, wz1 - 0.3 + 0.03 + 0.012 * k),
                                     "-Y", r=0.0015, proud=0.0006))
    for k, p in enumerate(swim[:7]):                   # side-on to the room, swimming either way
        fish(P, ("AccentFish", "AccentFishBlue")[k % 2], p[0] + 0.01, p[1] - 0.004, p[2] + 0.004 * (k % 3),
             (180 if k % 3 == 1 else 0) * DEG + (k % 2 * 2 - 1) * 15 * DEG, L=0.065 if k % 2 == 0 else 0.05)
    # ---- the hood and its LED strip
    add(P, "AccentHood", s.rbox((W + 0.004, D + 0.004, 0.055), (0, 0, 1.40 - 0.0275), r=0.006, seg=2))
    add(P, "AccentLight", s.rbox((2 * gx - 0.06, 0.03, 0.01), (0, -gy + 0.04, 1.345 - 0.004), r=0.002, seg=1))
    extra.append(shapebake.plate((0.3, 0.14), (-0.25, -0.05, 1.40 + 0.0001), "Z", r=0.004, proud=0.0006))   # feeding flap
    if os.environ.get("PEEK"):                        # (a look inside for review sheets only: no glass, no water)
        P["AccentGlass"], P["AccentWater"] = [], []
    centre_footprint(P, extra)
    shapebake.detail("aquarium", extra, waves=0.0)
    return export("aquarium", P, soft=("AccentRock", "AccentWood", "AccentFish", "AccentFishBlue"))


MODELS = {
    "dental_reception": model_dental_reception,
    "kids_corner": model_kids_corner,
    "oral_care_display": model_oral_care_display,
    "aquarium": model_aquarium,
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
