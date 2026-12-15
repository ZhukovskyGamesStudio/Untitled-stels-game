"""The eye clinic's optician's shop modelled as the things they are made of (skill designed-model): the optician's front
desk (optical_reception) and the dispensing table where frames are fitted (fitting_table). Brief:
Logs/designed/eye/brief.md.

How they are made (a calm modern private eye clinic: white and cool pale grey cabinetry, light ash, deep navy):
- the front desk is a straight two-height counter: a light ash veneer front panel in three leaves standing on a navy
  plinth recessed 4 cm under it, ash end gables stepping down from the visitors' height to the staff's, a 40 mm satin-white
  transaction top overhanging the ash by 6 cm (its shadow line), and behind it a white upstand under that top and a
  pale grey laminate work top at desk height with a white pedestal; on the work top the receptionist's monitor (its top
  shows over the counter), on the high top a card terminal on its swivel foot, a small tabletop mirror and an ash frame
  tray lined with navy velvet with glasses lying in it.
- the fitting table is a small ash table on four tapered legs with rails under its top, two navy upholstered side
  chairs facing each other across it (optician and customer), an oval mirror on a stand toward the customer, a
  frame-warmer box (white case, black grille top, where acetate frames are heated to be bent) and a tray of frames.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_eye_optician.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=optical_reception,fitting_table bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material: light ash),
Accent… / Trim… (a part of another real material has a name of its own for AssetBuilder.Surfaces.PartSurfaces), Eye (a
screen). The front desk's pedestal drawers open to the staff (Items.Storage, OpensBack: BodyDrawer{n}, riders end in Drawer{n}).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_lab import pull  # noqa: E402
from hospital_ward import export  # noqa: E402
from office_tables import monitor  # noqa: E402
from rooms2_work import orient, prism, revolve, rod  # noqa: E402

DEG = math.pi / 180
FRAMES = ("AccentFrames", "AccentFramesTortoise", "AccentFramesMetal")


# --------------------------------------------------------------------------- shared small things

def taper_leg(p0, p1, r0, r1, seg=8):
    """A plain tapering round leg from r0 at p0 to r1 at p1 (a turned ash leg; its end rounding goes in the bake)."""
    import bmesh
    from mathutils import Vector
    length = (Vector(p1) - Vector(p0)).length
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r0, radius2=r1, depth=length)
    bmesh.ops.translate(bm, vec=Vector((0, 0, length / 2)), verts=bm.verts)
    return orient(bm, p0, p1)


def placed(bms, loc, yaw=0.0):
    """Turn shapes built about the origin by yaw and move them to loc."""
    for b in bms:
        s.place(b, loc, (0, 0, yaw))
    return bms


def glasses(P, colour, x, y, z, yaw):
    """A pair of glasses lying folded on a surface at height z, front down: two oval rims (50 x 38 mm lenses) with
    their demo lenses, a bridge, the end pieces rising at the hinges and the two temples folded across over the
    lenses. About 240 triangles."""
    h = 0.004
    sx = 1.3                                        # the rims' oval: 1.3 times wider than tall
    rim, lens, bits = [], [], []
    for side in (-1, 1):
        cx = side * 0.033
        r = revolve([(0.0195, 0.0), (0.0225, 0.0), (0.0225, h), (0.0195, h)], seg=8)
        rim.append(s.place(r, (cx, 0, 0), scale=(sx, 1, 1)))
        ln = s.rcyl(0.0205, 0.0016, (0, 0, h / 2), seg=8, r=0.0)
        lens.append(s.place(ln, (cx, 0, 0), scale=(sx, 1, 1)))
        ex = side * (0.033 + 0.0225 * sx - 0.002)
        bits.append(s.rbox((0.006, 0.006, 0.017), (ex, 0.01, 0.0085), r=0.0))        # the end piece and hinge
    bits.append(s.rbox((0.012, 0.004, 0.0035), (0, 0.009, h / 2), r=0.0))            # the bridge
    # the temples folded behind the front, crossing over each other (one a little higher: no shared planes)
    span = 2 * (0.033 + 0.0225 * sx - 0.002)
    for side, zt, yt in ((-1, 0.0145, 0.012), (1, 0.0178, 0.006)):
        x0 = side * span / 2
        x1 = -side * (span / 2 - 0.012)
        bits.append(s.rbox((abs(x1 - x0), 0.0035, 0.0028), ((x0 + x1) / 2, yt, zt), r=0.0))
    add(P, colour, *placed(rim + bits, (x, y, z), yaw))
    add(P, "AccentLens", *placed(lens, (x, y, z), yaw))


def frame_tray(P, x, y, z, w, d, pairs, yaw=0.0):
    """An ash frame tray w x d on a surface at z: a 12 mm bottom, low rims, a navy velvet liner; `pairs` (colour, dx,
    dy, turn) lying on the velvet. Returns the velvet's top height."""
    bms = [s.rbox((w - 0.004, d - 0.004, 0.008), (0, 0, 0.005), r=0.003, seg=1)]
    for sy in (-1, 1):                               # (the end rims stand 1 mm inside the long ones: no shared planes)
        bms.append(s.rbox((w, 0.012, 0.026), (0, sy * (d / 2 - 0.006), 0.013), r=0.003, seg=1))
    for sx in (-1, 1):
        bms.append(s.rbox((0.012, d - 0.016, 0.0255), (sx * (w / 2 - 0.007), 0, 0.0132), r=0.003, seg=1))
    add(P, "Body", *placed(bms, (x, y, z - 0.002), yaw))
    add(P, "AccentVelvet", *placed([s.rbox((w - 0.022, d - 0.022, 0.008), (0, 0, 0.009), r=0.002, seg=1)], (x, y, z - 0.002),
                                   yaw))
    top = z - 0.002 + 0.013 - 0.0005
    for colour, dx, dy, turn in pairs:
        c, sn = math.cos(yaw), math.sin(yaw)
        glasses(P, colour, x + dx * c - dy * sn, y + dx * sn + dy * c, top, yaw + turn)
    return top


def table_mirror(P, x, y, z, w, h, tilt=8 * DEG, frame="AccentMirrorFrame", stand="AccentSteel", base_r=0.06):
    """A tabletop mirror at (x, y) on a surface at z, its glass (w x h, oval) facing -Y and leaning back by tilt: a
    satin frame ring, the mirror glass in it, a back boss, a steel stem down to a round weighted foot."""
    zc = z + 0.06 + h / 2 + 0.01
    r_out = 0.5
    k = (w / 2 / r_out, h / 2 / r_out, 1.0)             # the ring built round a unit circle, scaled to the oval
    ring = revolve([(0.47, -0.008), (0.5, -0.008), (0.5, 0.008), (0.47, 0.008)], seg=20)
    s.place(ring, scale=(k[0], k[1], 1.0))
    back = s.rcyl(0.476, 0.006, (0, 0, 0.005), seg=20, r=0.0)
    s.place(back, scale=(k[0], k[1], 1.0))
    boss = s.rcyl(0.022, 0.02, (0, 0, 0.012 + 0.008), seg=10, r=0.003, bevel_seg=1)
    glass = s.rcyl(0.478, 0.003, (0, 0, -0.002), seg=20, r=0.0)
    s.place(glass, scale=(k[0], k[1], 1.0))
    # the face looks -Z in the build: Rx(-90) turns it to look -Y (y' = z, the boss behind at +Y), a further -tilt
    # leans its top back
    for role, b in ((frame, ring), (frame, back), (frame, boss), ("AccentMirror", glass)):
        s.place(b, rot=(-math.pi / 2 - tilt, 0, 0))
        s.place(b, (x, y, zc))
        add(P, role, b)
    # the stem from the foot up behind the boss
    boss_y = y + 0.022 * math.cos(tilt)
    add(P, stand, s.rcyl(base_r, 0.012, (x, y + 0.01, z + 0.006 - 0.001), seg=16, r=0.004, bevel_seg=1),
        rod((x, boss_y, z + 0.01), (x, boss_y, zc + 0.004), 0.0065, seg=8))


# --------------------------------------------------------------------------- the front desk

def model_optical_reception():
    """Optician's front desk 2.00 x 0.75: a transaction top at 1.05 to the visitors (-Y), a work top at 0.74 for the
    staff behind it (+Y).

    The real thing (the counter of a modern optician's in a private clinic): a straight counter whose face is one light
    ash veneer panel in three leaves (the joints baked) floating over a navy plinth recessed 4 cm; ash end gables 25
    mm, full height at the front and stepping down behind to the work top; a 40 mm satin-white transaction top 0.31
    deep overhanging the ash by 6 cm with a softly rounded front edge (its shadow line draws the counter). Behind: a
    white upstand under the high top's back, a pale grey laminate work top 25 mm, a white pedestal of three drawers
    under its right end (they open to the staff: BodyDrawer0..2), knee space in the middle; the monitor on the work top faces the receptionist and its top shows
    over the counter. On the high top: a card terminal on its swivel foot at the right, a small oval tabletop mirror at
    the left, an ash frame tray with a navy velvet liner and three pairs of glasses next to it.

    What reads at 3-5 m: the warm ash block under the bright white top and its shadow, the navy line at the floor, the
    step of the gables, the monitor's back over the top, the mirror and tray on it.

    Loot: the high top at z 1.050, clear for x -0.25..0.60 over its whole depth (y -0.375..-0.065 before centring)."""
    P = parts("Body", "TrimTop", "AccentPlinth", "AccentCarcass", "AccentWorktop", "AccentHandle", "AccentMonitor", "Eye",
              "AccentTerminal", "AccentMirror", "AccentMirrorFrame", "AccentSteel", "AccentVelvet", *FRAMES, "AccentLens")
    extra = []
    W = 2.0
    xg = W / 2 - 0.0125                              # the gables' middles (25 mm, flush with the tops' ends)
    xi = W / 2 - 0.025 + 0.002                       # what spans between the gables goes 2 mm into them
    y_face = -0.315                                  # the ash panel's visitor face (the top overhangs it 6 cm)
    hz0, hz1 = 1.01, 1.05                            # the high top, 40 mm
    hy0, hy1 = -0.375, -0.065
    wz = 0.74                                        # the work top
    wy1 = 0.375
    # ---- the navy plinth under the panel (4 cm in), the ash panel on it, a navy reveal 1.5 cm in between the ash and
    # the high top (the top floats over a dark line, the ash is framed in navy at its foot and head)
    pz1 = hz0 - 0.045                                # the ash panel's top edge
    add(P, "AccentPlinth", s.rbox((2 * xi, 0.06, 0.1), (0, y_face + 0.04 + 0.03, 0.05), r=0.003, seg=1),
        s.rbox((2 * xi, 0.03, hz0 - pz1 + 0.006), (0, y_face + 0.015 + 0.015, (pz1 + hz0) / 2), r=0.003, seg=1))
    add(P, "Body", s.rbox((2 * xi, 0.025, pz1 - 0.097), (0, y_face + 0.0125, (0.097 + pz1) / 2), r=0.004, seg=1))
    for x in (-W / 6, W / 6):                        # the veneer leaves' joints
        extra.append(shapebake.plate((0.003, pz1 - 0.12), (x, y_face, (0.1 + pz1) / 2), "-Y", r=0.0005, proud=0.0006))
    # ---- the gables: full height at the front, stepping down behind to carry the work top
    for sx in (-1, 1):
        gp = prism([(y_face - 0.01, 0.0), (wy1, 0.0), (wy1, wz - 0.025 + 0.002), (hy1 + 0.02, wz - 0.025 + 0.002),
                    (hy1 + 0.02, hz0 + 0.002), (y_face - 0.01, hz0 + 0.002)], "X", -0.0125, 0.0125, bevel=0.004, seg=1)
        add(P, "Body", s.place(gp, (sx * xg, 0, 0)))
    # ---- the satin-white high top, its front edge well rounded
    add(P, "TrimTop", s.rbox((W, hy1 - hy0, hz1 - hz0), (0, (hy0 + hy1) / 2, (hz0 + hz1) / 2), r=0.01, seg=2))
    # ---- the staff side: the white upstand under the high top, the work top, the pedestal
    up_y0, up_y1 = y_face + 0.025 - 0.003, hy1 - 0.025
    add(P, "AccentCarcass", s.rbox((2 * xi, up_y1 - up_y0, hz0 - wz + 0.006), (0, (up_y0 + up_y1) / 2, (wz + hz0) / 2), r=0.003,
                                   seg=1))
    add(P, "AccentWorktop", s.rbox((W, wy1 - up_y1 + 0.005, 0.025), (0, (up_y1 - 0.005 + wy1) / 2, wz - 0.0125), r=0.004,
                                   seg=1))
    px0, px1, py0, py1 = 0.5, xi, 0.0, 0.355        # the pedestal under the right end, its fronts to the staff (+Y)
    pc = (px0 + px1) / 2
    ph = wz - 0.025 - 0.06 + 0.003
    # (the pedestal opens to the staff, Items.Storage with OpensBack: a hollow carcass open toward +Y, its fronts the
    # drawers BodyDrawer0..2 each with its tray, the pulls riding as AccentHandleDrawer{n}; built facing -Y, mirrored)
    def to_back(bms):
        return [s.place(b, scale=(1, -1, 1)) for b in bms]
    cy1 = py1 - 0.024                                # the carcass's open front, just behind the drawer fronts
    add(P, "AccentCarcass", *to_back(s.cupboard(px0, px1, -cy1, -py0, 0.06, 0.06 + ph, t=0.016, r=0.003)))
    add(P, "AccentPlinth", s.rbox((px1 - px0 - 0.03, py1 - py0 - 0.07, 0.064), (pc, (py0 + py1) / 2 - 0.03, 0.032), r=0.003,
                                  seg=1))
    z = wz - 0.025 - 0.004
    for n, hh in enumerate((0.14, 0.18, z - 0.064 - 0.14 - 0.18 - 0.008)):
        P[f"BodyDrawer{n}"] = [s.rbox((px1 - px0 - 0.006, 0.018, hh), (pc, py1 - 0.014, z - hh / 2), r=0.003, seg=1)]
        P[f"BodyDrawer{n}"] += to_back(s.tray(px0 + 0.02, px1 - 0.02, -cy1, -py0 - 0.02, z - hh + 0.012, hh - 0.03,
                                              t=0.01, r=0.0))
        P[f"AccentHandleDrawer{n}"] = pull(pc, z - 0.03, py1 - 0.007, out=1, length=0.2, r=0.005, stand=0.022)
        z -= hh + 0.004
    # ---- the monitor on the work top, facing the receptionist (its top over the high top)
    housing, glass = monitor(-0.3, 0.06, wz, 0.56, 0.33, lift=0.1, facing=1)
    add(P, "AccentMonitor", *housing)
    add(P, "Eye", glass)
    # ---- on the high top: the card terminal at the right on its swivel foot, leaning toward the visitor
    tx, ty = 0.82, -0.22
    add(P, "AccentTerminal", s.rcyl(0.05, 0.014, (tx, ty, hz1 + 0.006), seg=14, r=0.004, bevel_seg=1),
        s.rcyl(0.018, 0.04, (tx, ty, hz1 + 0.03), seg=8, r=0.003, bevel_seg=1))
    lean = (28 * DEG, 0, 0)                          # its face turned up toward the visitor (-Y)
    term = s.rbox((0.078, 0.17, 0.034), (0, 0, 0), r=0.012, seg=2, taper=(0.92, 0.95))
    s.place(term, (tx, ty, hz1 + 0.068), lean)
    add(P, "AccentTerminal", term)
    scr = s.rbox((0.056, 0.05, 0.004), (0, 0.045, 0.0165), r=0.0015, seg=1)
    add(P, "Eye", s.place(scr, (tx, ty, hz1 + 0.068), lean))
    for i in range(4):                               # the keypad rows (baked)
        kp = shapebake.plate((0.052, 0.009), (0, -0.012 - 0.015 * i, 0.017), "Z", r=0.003, proud=0.0006)
        extra.append(s.place(kp, (tx, ty, hz1 + 0.068), lean))
    # ---- the tabletop mirror at the left, the frame tray beside it
    table_mirror(P, -0.80, -0.23, hz1, 0.21, 0.3, base_r=0.06)
    frame_tray(P, -0.48, -0.215, hz1, 0.36, 0.2, [("AccentFrames", -0.1, -0.02, 0.15), ("AccentFramesTortoise", 0.02, 0.025, -0.2),
                                                ("AccentFramesMetal", 0.11, -0.03, 0.4)], yaw=4 * DEG)
    centre_footprint(P, extra)
    shapebake.detail("optical_reception", extra, waves=0.0002, wavy=("Body",))
    return export("optical_reception", P)


# --------------------------------------------------------------------------- the fitting table

def side_chair(P, x, y, yaw):
    """A navy upholstered side chair (seat 0.465) at (x, y), facing -Y turned by yaw: a domed seat cushion, a curved
    back pad raked 10° rising out of the seat's back, four tapered ash legs splayed a little."""
    up = [s.loft([(0.392, 0.222, 0.214, 5.0), (0.41, 0.24, 0.232, 5.0), (0.44, 0.242, 0.234, 4.5), (0.461, 0.232, 0.224, 4.0),
                  (0.472, 0.205, 0.196, 3.5)], seg=16)]
    # the back: a loft along X (half height a, half thickness b), its ends wrapping toward the sitter
    rings = []
    for xb in (-0.215, -0.11, 0.0, 0.11, 0.215):
        rings.append((xb, 0.17, 0.026, 4.0, 0.0, -0.75 * xb * xb))
    back = s.loft(rings, seg=12, axis="X", round_caps=0.018)
    s.place(back, rot=(-10 * DEG, 0, 0))
    s.place(back, (0, 0.2, 0.635))
    up.append(back)
    wood = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            top = (sx * 0.17, sy * 0.165, 0.39)
            foot = (sx * 0.19, sy * 0.185, 0.0015)
            wood.append(taper_leg(foot, top, 0.011, 0.016, seg=8))
    # a thin ash seat frame the legs and the cushion sit on
    wood.append(s.rbox((0.4, 0.39, 0.024), (0, 0, 0.392), r=0.006, seg=1))
    add(P, "AccentUpholstery", *placed(up, (x, y, 0), yaw))
    add(P, "Body", *placed(wood, (x, y, 0), yaw))


def frame_warmer(P, extra, x, y, z):
    """A frame warmer on a surface at z: a white rounded case 0.26 x 0.17 x 0.10, a black grille set in its top where
    the hot air comes out (the slots baked), a dial and a rocker switch on its -Y face."""
    W, D, H = 0.26, 0.17, 0.1
    add(P, "AccentHeater", s.rbox((W, D, H), (x, y, z + H / 2 - 0.001), r=0.018, seg=2, taper=(0.96, 0.95)))
    add(P, "AccentGrille", s.rbox((0.19, 0.11, 0.008), (x, y + 0.005, z + H - 0.003), r=0.004, seg=1))
    for i in range(7):
        extra.append(shapebake.plate((0.17, 0.006), (x, y + 0.005 - 0.042 + 0.014 * i, z + H + 0.001), "Z", r=0.0025,
                                     proud=0.0006))
    fy = y - D / 2 * 0.975                           # the face, leaning in with the taper
    add(P, "AccentGrille", s.rcyl(0.014, 0.014, (x - 0.07, fy - 0.004, z + 0.05), axis="Y", seg=10, r=0.003, bevel_seg=1),
        s.rbox((0.022, 0.01, 0.014), (x + 0.075, fy - 0.002, z + 0.05), r=0.003, seg=1))


def model_fitting_table():
    """Dispensing (fitting) table 1.10 x 0.70, top at 0.74, with two chairs facing each other across it: 1.10 x ~1.45.

    The real thing (the optician's fitting desk): a light ash table — a 30 mm top with softly rounded edges, rails 7 cm
    under it, four tapered round legs set 6 cm in —, two navy upholstered side chairs pulled up to its long sides, one
    for the optician (+Y) and one for the customer (-Y); on the top an oval mirror on a steel stand at the left facing
    the customer, a frame warmer at the back right (white case, black grille top) and an ash tray of frames lined in
    navy velvet at the front right.

    What reads at 3-5 m: the pale ash top with the two dark navy chair backs either side, the oval mirror standing on
    it, the white warmer box.

    Loot: the table top at z 0.740, clear for x -0.22..0.15, y -0.30..0.30 (before centring; the middle of the top)."""
    P = parts("Body", "AccentUpholstery", "AccentGlide", "AccentHeater", "AccentGrille", "AccentMirror", "AccentMirrorFrame",
              "AccentSteel", "AccentVelvet", *FRAMES, "AccentLens")
    extra = []
    TW, TD, TZ = 1.1, 0.7, 0.74
    add(P, "Body", s.rbox((TW, TD, 0.03), (0, 0, TZ - 0.015), r=0.012, seg=2))
    lx, ly = TW / 2 - 0.07, TD / 2 - 0.07
    for sx in (-1, 1):
        for sy in (-1, 1):
            add(P, "Body", taper_leg((sx * (lx + 0.008), sy * (ly + 0.008), 0.008), (sx * lx, sy * ly, TZ - 0.028), 0.016, 0.026, seg=10))
            add(P, "AccentGlide", s.rcyl(0.021, 0.012, (sx * (lx + 0.008), sy * (ly + 0.008), 0.006), seg=10, r=0.0))
    for sy in (-1, 1):                               # the rails, into the legs and up into the top
        add(P, "Body", s.rbox((2 * lx, 0.022, 0.07), (0, sy * ly, TZ - 0.03 - 0.035 + 0.003), r=0.004, seg=1))
    for sx in (-1, 1):
        add(P, "Body", s.rbox((0.022, 2 * ly, 0.07), (sx * lx, 0, TZ - 0.03 - 0.035 + 0.003), r=0.004, seg=1))
    # ---- the chairs on the long sides, facing each other (seat fronts tucked under the top's edges)
    side_chair(P, 0.0, 0.47, 0.0)
    side_chair(P, 0.03, -0.48, math.pi + 4 * DEG)
    # ---- on the top: the mirror toward the customer, the warmer at the back right, the tray at the front right
    table_mirror(P, -0.4, -0.12, TZ, 0.2, 0.3, tilt=10 * DEG, base_r=0.065)
    frame_warmer(P, extra, 0.36, 0.17, TZ)
    frame_tray(P, 0.33, -0.17, TZ, 0.3, 0.18, [("AccentFramesTortoise", -0.075, 0.0, 0.1), ("AccentFrames", 0.0, -0.01, -0.15),
                                              ("AccentFramesMetal", 0.075, 0.015, 0.3)], yaw=-6 * DEG)
    centre_footprint(P, extra)
    shapebake.detail("fitting_table", extra, waves=0.0002, wavy=("Body",))
    return export("fitting_table", P, soft=("AccentUpholstery",))


MODELS = {
    "optical_reception": model_optical_reception,
    "fitting_table": model_fitting_table,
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
