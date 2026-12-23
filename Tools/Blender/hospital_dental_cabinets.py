"""The dental surgery's cabinetry modelled as the things it is made of (skill designed-model): the cabinet run on the
surgery's wall (dental_counter), the assistant's mobile pedestal beside the chair (dental_cart) and the half-height
glazed partition between two chairs of an open-plan surgery (dental_partition). Brief: Logs/designed/dental/brief.md.

The look (a modern, clean private practice): white and pale grey high-gloss cabinetry with slim steel bar handles, a
seamless white solid-surface worktop, brushed steel, a soft mint glass splashback, frosted glass in thin aluminium.

Colours are the game's, not this file's (the part rules in SurfacesBuilder): since 2026-12-22 the casework is off-white
carcasses with pigeon-blue door and drawer fronts, wood tops on the dry benches and grey tops where it is wet; the
words below still describe the first, all-white look.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_dental_cabinets.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=dental_counter,dental_cart,dental_partition bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity); wall pieces have their back at +Y. Object names are material roles:
Body (the main material), Accent… / Trim… (a part of another real material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces). The counter's and the cart's drawers and doors open (Items.Storage): each a
BodyDrawer{n} (its front and a tray with a bottom) or BodyDoor{n} over a hollow carcass, what rides on it named
<Role>Drawer{n} / <Role>Door{n}; two leaves side by side pair up and open from the middle.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital import hollow_box  # noqa: E402
from hospital_icu_carts import add, castor, centre_footprint, parts  # noqa: E402
from hospital_lab import pull  # noqa: E402
from hospital_pharmacy import bullnose_top  # noqa: E402
from hospital_ward import export  # noqa: E402
from rooms2_work import rod  # noqa: E402

DEG = math.pi / 180


# --------------------------------------------------------------------------- the counter

def swan_tap(P, fx, fy, fz, rise=0.25, reach=0.17):
    """A tall swan-neck tap on the deck at (fx, fy, fz): a round deck flange, a slim column, the neck arching forward
    (-Y) `reach` and down to an aerator; a long single lever on its +X side (worked with the wrist)."""
    add(P, "TrimTap", s.rcyl(0.028, 0.012, (fx, fy, fz + 0.004), seg=12, r=0.004, bevel_seg=1),
        s.rcyl(0.015, rise * 0.45, (fx, fy, fz + rise * 0.225), seg=10, r=0.003, bevel_seg=1),
        s.tube([(fx, fy, fz + rise * 0.4), (fx, fy, fz + rise), (fx, fy - reach * 0.3, fz + rise + 0.1),
                (fx, fy - reach * 0.75, fz + rise + 0.105), (fx, fy - reach, fz + rise + 0.03),
                (fx, fy - reach, fz + rise - 0.06)], 0.0105, res=1, segments_per=2),
        s.rcyl(0.0135, 0.022, (fx, fy - reach, fz + rise - 0.065), seg=12, r=0.003, bevel_seg=1))
    add(P, "TrimTap", s.rcyl(0.016, 0.04, (fx + 0.022, fy, fz + 0.075), axis="X", seg=12, r=0.004, bevel_seg=1),
        s.rbox((0.15, 0.016, 0.008), (fx + 0.105, fy - 0.012, fz + 0.09), r=0.003, seg=1,
               rot=(0, -10 * DEG, -8 * DEG)))


def autoclave(P, extra, cx, cy, z0):
    """A benchtop steam sterilizer standing on z0, its base centred at (cx, cy): a white moulded case 0.42 x 0.48 x
    0.38 with soft corners on four rubber feet; a pale grey front panel carrying the round chamber door (a white
    dished disc in a steel ring) with its locking lever at the right, a small dark display and the buttons over a
    printer slot to the door's right; the water tank's lid on the top at the back; vents baked into the sides."""
    w, d, h = 0.42, 0.48, 0.38
    zc = z0 + 0.012                                           # the case stands on 12 mm feet
    yf = cy - d / 2
    add(P, "AccentAutoclave", s.rbox((w, d, h), (cx, cy, zc + h / 2), r=0.03, seg=2))
    for sx in (-1, 1):
        for sy in (-1, 1):
            add(P, "AccentFoot", s.rbox((0.03, 0.03, 0.016), (cx + sx * (w / 2 - 0.05), cy + sy * (d / 2 - 0.06), z0 + 0.007),
                                        r=0.0))
    # the front panel, 6 mm proud, its edge eased
    add(P, "AccentAutoclaveFace", s.rbox((w - 0.03, 0.012, h - 0.03), (cx, yf - 0.002, zc + h / 2), r=0.005, seg=2))
    # the door: a steel ring, the dished white disc in it, the lever across its right side
    dx, dz = cx - 0.055, zc + h / 2 - 0.01
    add(P, "AccentSteel", s.rcyl(0.14, 0.014, (dx, yf - 0.012, dz), axis="Y", seg=20, r=0.004, bevel_seg=1))
    add(P, "AccentAutoclave", s.lathe([(0.0, 0.0), (0.128, 0.0), (0.128, 0.012), (0.11, 0.024), (0.06, 0.03),
                                       (0.0, 0.031)], seg=20, axis="-Y", loc=(dx, yf - 0.016, dz)))
    add(P, "AccentSteel", s.rcyl(0.018, 0.03, (dx + 0.105, yf - 0.035, dz), axis="Y", seg=12, r=0.004, bevel_seg=1),
        s.rbox((0.022, 0.024, 0.13), (dx + 0.105, yf - 0.05, dz - 0.035), r=0.008, seg=2))
    # the display and printer slot to the right of the door
    px = cx + w / 2 - 0.06
    add(P, "AccentDisplay", s.rbox((0.07, 0.006, 0.045), (px, yf - 0.009, zc + h - 0.075), r=0.003, seg=1))
    add(P, "AccentDisplay", s.rbox((0.06, 0.006, 0.008), (px, yf - 0.009, zc + 0.1), r=0.002, seg=1))
    extra += shapebake.rivets([(px, yf - 0.0085, zc + h - 0.14 - 0.03 * k) for k in range(3)], "-Y", r=0.008, h=0.0012)
    # the tank lid on the top, the vents in both sides
    add(P, "AccentAutoclaveFace", s.rbox((0.2, 0.12, 0.012), (cx, cy + d / 2 - 0.1, zc + h - 0.001), r=0.005, seg=2))
    for sx in (-1, 1):
        for k in range(6):
            extra.append(shapebake.plate((0.2, 0.008), (cx + sx * w / 2, cy + 0.04, zc + 0.1 + k * 0.022),
                                         "X" if sx > 0 else "-X", r=0.003, proud=0.0007))
    return zc + h


def glove_rack(P, extra, cx, y_wall, z0):
    """A steel triple glove-box dispenser screwed to the splashback at y_wall (looking -Y), its shelf at z0: a back
    plate, a shelf with a lip, two cheeks, a retaining bar across the front; three boxes of examination gloves standing
    on end in it (blue, violet, white), each with its oval mouth and a glove's cuff pulled half out."""
    w, dd, h = 0.415, 0.085, 0.27
    yb = y_wall
    add(P, "AccentRack", s.rbox((w, 0.006, h), (cx, yb - 0.002, z0 + h / 2 - 0.01), r=0.002, seg=1),
        s.rbox((w, dd, 0.006), (cx, yb - dd / 2, z0 - 0.003), r=0.002, seg=1),
        s.rbox((w, 0.006, 0.028), (cx, yb - dd + 0.003, z0 + 0.01), r=0.002, seg=1))
    for sx in (-1, 1):
        add(P, "AccentRack", s.rbox((0.006, dd, 0.15), (cx + sx * (w / 2 - 0.003), yb - dd / 2, z0 + 0.07), r=0.002, seg=1))
    add(P, "AccentRack", rod((cx - w / 2 + 0.002, yb - dd + 0.003, z0 + 0.16), (cx + w / 2 - 0.002, yb - dd + 0.003, z0 + 0.16),
                             0.004, seg=6))
    bw = 0.128
    for k, (col, bh) in enumerate((("AccentGloves", 0.24), ("AccentGlovesViolet", 0.236), ("AccentGlovesWhite", 0.242))):
        x = cx + (k - 1) * (bw + 0.005)
        add(P, col, s.rbox((bw, 0.074, bh), (x, yb - 0.006 - 0.037 + 0.001, z0 + bh / 2 - 0.001), r=0.002, seg=1))
        extra.append(shapebake.plate((0.075, 0.05), (x, yb - 0.0805, z0 + bh - 0.07), "-Y", r=0.02, proud=0.0007))
        add(P, "AccentGlove", s.rbox((0.04, 0.03, 0.035), (x + 0.005, yb - 0.081, z0 + bh - 0.07), r=0.01, seg=1,
                                     rot=(25 * DEG, 0, 10 * DEG)))
    extra += shapebake.rivets([(cx + sx * 0.17, yb - 0.0055, z0 + h - 0.04) for sx in (-1, 1)], "-Y", r=0.005, h=0.001)


def model_dental_counter():
    """Dental surgery wall cabinet run 1.80 x 0.60, the worktop at 0.90, the wall cupboards (0.35 deep) at 1.50..2.10,
    its back on the wall (+Y).

    The real thing (a private practice's operatory casework): base units of white high-gloss slab fronts with 3 mm
    shadow gaps — a bank of four drawers, a bank of three, and a pair of fronts under the sink — each with a slim
    brushed steel bar handle, on a pale grey plinth recessed 4.5 cm; a seamless 30 mm white solid-surface worktop with a
    rounded front and a short coved upstand, an under-mounted steel bowl in it and a tall swan-neck tap with a wrist
    lever; a benchtop steam sterilizer (white box, the round chamber door in a steel ring, a small display) on the left
    end; a soft mint glass splashback from the worktop to the wall cupboards carrying a steel triple glove-box dispenser
    and a white paper towel dispenser; four wall cupboards over it — white slabs at the ends, frosted glass in thin
    aluminium frames in the middle, with boxes of supplies dimly behind.

    What reads at 3-5 m: the white block of fronts with the dark gap lines and the bright handle strokes, the pale
    worktop band, the mint band of the splashback with the coloured glove boxes on it, the sterilizer's round door, the
    tap's arch, the row of cupboards with the two pale glass panes.

    Loot: the worktop at z 0.900, clear for x -0.38..0.17, y -0.28..0.20 (between the sterilizer and the sink)."""
    P = parts("Body", "TrimTop", "AccentKick", "AccentHandle", "AccentSink", "TrimTap", "AccentPanel", "AccentFrame",
              "AccentGlass", "AccentBox", "AccentAutoclave", "AccentAutoclaveFace", "AccentSteel", "AccentDisplay",
              "AccentFoot", "AccentRack", "AccentGloves", "AccentGlovesViolet", "AccentGlovesWhite", "AccentGlove",
              "AccentDispenser", "AccentPaper")
    extra = []
    W, top, yb = 1.8, 0.90, 0.30
    zs = top - 0.03                                          # the worktop's underside
    sx_, sy_ = 0.45, -0.035                                  # the sink's middle
    # ---- the worktop: 30 mm, a rounded front, the sink's hole (its edge eased), a coved upstand at the wall
    slab = bullnose_top(-0.30, yb, zs, top, -W / 2, W / 2, front=-1)
    slab = s.boolean(slab, s.rbox((0.38, 0.29, 0.1), (sx_, sy_, top - 0.015), r=0.03, seg=3, vertical_only=True),
                     "DIFFERENCE")
    s.bevel_edges(slab, 0.002, 1, angle=50)
    add(P, "TrimTop", slab, s.rbox((W, 0.014, 0.06), (0, yb - 0.01 - 0.007 + 0.002, top + 0.027), r=0.004, seg=2))
    # ---- the base units: carcass to the left of the sink module, the sink module's low floor, end and back panels
    cy0 = -0.252                                              # the carcass's front edge (the fronts run 4 mm into it)
    # (hollow: the two drawer banks' carcass with a divider, the sink module's floor, end and back panels)
    add(P, "Body", *s.cupboard(-0.89, 0.0, cy0, 0.29, 0.1, zs + 0.004, t=0.018, dividers=(-0.45,), r=0.003))
    add(P, "Body", s.rbox((0.872, 0.29 - cy0, 0.018), (0.436, (cy0 + 0.29) / 2, 0.109), r=0.003, seg=1),   # the floor under the bowl
        s.rbox((0.018, 0.29 - cy0, zs + 0.004 - 0.1), (0.881, (cy0 + 0.29) / 2, (0.1 + zs + 0.004) / 2), r=0.003, seg=1),
        s.rbox((0.9, 0.016, zs + 0.004 - 0.1), (0.45, 0.282, (0.1 + zs + 0.004) / 2), r=0.003, seg=1),
        s.rbox((0.9, 0.04, 0.05), (0.45, cy0 + 0.02, zs - 0.022), r=0.003, seg=1))               # the rail over the fronts
    add(P, "AccentKick", s.rbox((W - 0.04, 0.48, 0.104), (0, 0.03, 0.052), r=0.003, seg=1))
    # ---- the fronts: 22 mm high-gloss slabs, 3 mm gaps, 6 mm shadow under the worktop
    yf, zb, zt = -0.278, 0.104, zs - 0.006
    fronts = []
    z = zt
    for h in (0.14, 0.17, 0.2, None):                         # four drawers, x -0.888..-0.4515
        h = h or (z - zb)
        fronts.append(((-0.888, -0.4515), (z - h, z), "drawer"))
        z -= h + 0.003
    z = zt
    for h in (0.14, 0.27, None):                              # three drawers, x -0.4485..-0.0015
        h = h or (z - zb)
        fronts.append(((-0.4485, -0.0015), (z - h, z), "drawer"))
        z -= h + 0.003
    fronts += [((0.0015, 0.4485), (zb, zt), "left"), ((0.4515, 0.888), (zb, zt), "right")]   # the pair under the sink
    for n, ((x0, x1), (z0, z1), kind) in enumerate(fronts):  # BodyDrawer0..6, BodyDoor7/8 (the pair under the sink)
        front = s.rbox((x1 - x0, 0.022, z1 - z0), ((x0 + x1) / 2, yf + 0.011, (z0 + z1) / 2), r=0.003, seg=1)
        if kind == "drawer":
            P[f"BodyDrawer{n}"] = [front] + s.tray(x0 + 0.02, x1 - 0.02, yf + 0.024, 0.26, z0 + 0.02, z1 - z0 - 0.035,
                                                   t=0.01, r=0.0)
            P[f"AccentHandleDrawer{n}"] = pull((x0 + x1) / 2, z1 - 0.04, yf, out=-1, length=0.3, r=0.0045, stand=0.018)
        else:
            px = x1 - 0.04 if kind == "left" else x0 + 0.04
            P[f"BodyDoor{n}"] = [front]
            P[f"AccentHandleDoor{n}"] = pull(px, z1 - 0.13, yf, out=-1, length=0.18, vertical=True, r=0.0045, stand=0.018)
    # ---- the sink: an under-mounted steel bowl (its rim 3 mm up into the slab, the slab's lip over it), a waste
    bz0 = zs + 0.003 - 0.17
    add(P, "AccentSink", hollow_box((0.42, 0.33, 0.17), (sx_, sy_, bz0 + 0.085), 0.012, r=0.025))
    add(P, "AccentSink", s.rcyl(0.03, 0.006, (sx_, sy_ + 0.05, bz0 + 0.014), seg=16, r=0.002, bevel_seg=1))
    swan_tap(P, sx_, 0.2, top)
    # ---- the splashback: mint glass on the wall from the worktop to the wall cupboards
    add(P, "AccentPanel", s.rbox((W, 0.008, 1.503 - (top - 0.003)), (0, yb - 0.004, (top - 0.003 + 1.503) / 2), r=0.002, seg=1))
    yw = yb - 0.008                                          # the splashback's face
    glove_rack(P, extra, -0.12, yw, 1.12)
    # the paper towel dispenser: a white case, a towel hanging from its slot, a push panel and lock baked
    tx = 0.75
    add(P, "AccentDispenser", s.rbox((0.26, 0.11, 0.3), (tx, yw - 0.055 + 0.003, 1.335), r=0.03, seg=2))
    add(P, "AccentPaper", s.rbox((0.2, 0.003, 0.07), (tx, yw - 0.07, 1.168), r=0.001, seg=1, rot=(-12 * DEG, 0, 0)))
    extra += [shapebake.plate((0.16, 0.09), (tx, yw - 0.1075, 1.37), "-Y", r=0.015, proud=0.0008),
              shapebake.plate((0.03, 0.012), (tx, yw - 0.1075, 1.455), "-Y", r=0.004, proud=0.0008)]
    # ---- the sterilizer on the left end
    autoclave(P, extra, -0.62, -0.005, top)
    # ---- the wall cupboards: an open carcass with a shelf, four fronts (white at the ends, frosted glass in the middle)
    u0, u1, uyf = 1.50, 2.10, yb - 0.35
    add(P, "Body", *s.cupboard(-W / 2, W / 2, uyf + 0.018, yb, u0, u1, t=0.018, back_t=0.012, dividers=(-0.45, 0.0, 0.45),
                               shelves=(1.8,), r=0.002))
    # (doors BodyDoor9..12; the glazed ones, 10 and 11, are their aluminium frames — PartSurfaces "BodyDoor10/11" —
    # with the pane AccentGlassDoor{n} riding on them)
    dw = (W - 0.006 - 3 * 0.003) / 4
    for k in range(4):
        n = 9 + k
        x0 = -W / 2 + 0.003 + k * (dw + 0.003)
        xc = x0 + dw / 2
        fy = uyf + 0.011
        if k in (0, 3):
            P[f"BodyDoor{n}"] = [s.rbox((dw, 0.022, u1 - u0 - 0.006), (xc, fy, (u0 + u1) / 2), r=0.003, seg=1)]
        else:                                                 # a 28 mm aluminium frame round a frosted pane
            fw = 0.028
            P[f"BodyDoor{n}"] = [s.rbox((fw, 0.022, u1 - u0 - 0.006), (xc + sx * (dw / 2 - fw / 2), fy, (u0 + u1) / 2),
                                        r=0.003, seg=1) for sx in (-1, 1)]
            for zz in (u0 + 0.003 + fw / 2, u1 - 0.003 - fw / 2):
                P[f"BodyDoor{n}"].append(s.rbox((dw - 2 * fw + 0.008, 0.02, fw), (xc, fy, zz), r=0.003, seg=1))
            P[f"AccentGlassDoor{n}"] = [s.rbox((dw - 2 * fw + 0.008, 0.006, u1 - u0 - 0.006 - 2 * fw + 0.008),
                                               (xc, fy, (u0 + u1) / 2), r=0.001, seg=1)]
        px = x0 + dw - 0.035 if k % 2 == 0 else x0 + 0.035
        P[f"AccentHandleDoor{n}"] = pull(px, u0 + 0.1, uyf, out=-1, length=0.14, vertical=True, r=0.0045, stand=0.018)
    # supplies behind the glass: boxes and cartons on the cupboards' floor and on the shelf
    for z, row in ((u0 + 0.018 - 0.001, ((-0.38, 0.12, 0.2), (-0.22, 0.14, 0.16), (-0.07, 0.1, 0.22), (0.1, 0.16, 0.12),
                                        (0.28, 0.13, 0.19))),
                   (1.8 + 0.009 - 0.001, ((-0.36, 0.15, 0.13), (-0.16, 0.11, 0.2), (0.05, 0.18, 0.1), (0.26, 0.12, 0.17)))):
        for x, bw, bh in row:
            add(P, "AccentBox", s.rbox((bw, 0.22, bh), (x, yb - 0.025 - 0.11, z + bh / 2), r=0.0))
    # baked: the worktop's sink edge is in the mesh; screws of the wall cupboards' hanging rail inside: none seen
    centre_footprint(P, extra)
    shapebake.detail("dental_counter", extra, waves=0.0002, wavy=("Body",))
    return export("dental_counter", P)


# --------------------------------------------------------------------------- the cart

def instrument(P, x, y, z, yaw, length=0.16):
    """A dental hand instrument lying on a tray at (x, y) on z: a knurled hexagonal handle with a slim neck to the
    working tip at either end (mirror, probe, excavator — at this size the same steel stroke)."""
    c, sn = math.cos(yaw), math.sin(yaw)
    a = (x - c * length / 2, y - sn * length / 2, z + 0.0045)
    b = (x + c * length / 2, y + sn * length / 2, z + 0.0045)
    hl = 0.32
    ha = (x - c * length * hl, y - sn * length * hl, z + 0.0045)
    hb = (x + c * length * hl, y + sn * length * hl, z + 0.0045)
    add(P, "AccentInstrument", rod(ha, hb, 0.0045, seg=6), rod(a, ha, 0.0018, seg=5), rod(hb, b, 0.0018, seg=5))


def model_dental_cart():
    """Dental assistant's mobile cabinet 0.45 x 0.50 x 0.80 (the top inside its rim at 0.79), the drawers facing -Y.

    The real thing (a mobile pedestal parked by the dental chair): a white moulded body with soft rounded edges; four
    drawers of stepped depths with pale grey high-gloss fronts, 4 mm shadow gaps and a slim steel bar handle each; a
    dark grey base on four twin castors; a brushed steel push rail along its +X side; a white top with a low raised rim
    all round; on its back half two steel instrument trays — one with a row of hand instruments, a smaller one with
    cotton rolls — and a blue anodised bur block bristling with burs.

    What reads at 3-5 m: the small white block on dark wheels, the stack of pale fronts with their handle strokes, the
    steel rail on its side, the bright trays on top.

    Loot: the top at z 0.790, clear for x -0.19..0.19, y -0.22..-0.01 (the front half)."""
    P = parts("Body", "AccentFront", "TrimTop", "AccentBase", "AccentCastor", "AccentHandle", "AccentRail", "AccentTray",
              "AccentInstrument", "AccentCotton", "AccentBurBlock", "AccentBur")
    extra = []
    W, D = 0.45, 0.50
    zc0, zc1 = 0.145, 0.772                                   # the body's bottom and top (the top slab over it)
    bw, bd = W - 0.02, D - 0.03
    yfc = -bd / 2                                            # the body's front face
    # (hollow: the drawers BodyDrawer0..3 — a pale front, PartSurfaces "DentalCart/BodyDrawer", and a tray — slide out)
    add(P, "Body", *s.cupboard(-bw / 2, bw / 2, yfc, bd / 2, zc0, zc1, t=0.016, r=0.006))
    # ---- the base and castors
    add(P, "AccentBase", s.rbox((bw - 0.02, bd - 0.02, 0.05), (0, 0, zc0 - 0.02), r=0.012, seg=2))
    for sx in (-1, 1):
        for sy in (-1, 1):
            castor(P, "AccentCastor", sx * (bw / 2 - 0.055), sy * (bd / 2 - 0.06), r=0.035, z_top=0.12)
    # ---- the drawers: fronts 18 mm, 4 mm gaps, a slim bar handle each, a tray behind
    z = zc1 - 0.012
    zb = zc0 + 0.02
    for n, h in enumerate((0.11, 0.13, 0.15, None)):
        h = h or (z - zb)
        P[f"BodyDrawer{n}"] = [s.rbox((bw - 0.03, 0.018, h), (0, yfc - 0.009 + 0.004, z - h / 2), r=0.004, seg=2)]
        P[f"BodyDrawer{n}"] += s.tray(-bw / 2 + 0.02, bw / 2 - 0.02, yfc + 0.006, bd / 2 - 0.02, z - h + 0.012, h - 0.03,
                                      t=0.008, r=0.0)
        P[f"AccentHandleDrawer{n}"] = pull(0, z - 0.035, yfc - 0.014, out=-1, length=0.26, r=0.0045, stand=0.016)
        z -= h + 0.004
    # ---- the push rail on the +X side
    rx = bw / 2
    add(P, "AccentRail", s.tube([(rx - 0.008, -0.17, 0.69), (rx + 0.03, -0.165, 0.69), (rx + 0.04, -0.12, 0.69),
                                 (rx + 0.04, 0.12, 0.69), (rx + 0.03, 0.165, 0.69), (rx - 0.008, 0.17, 0.69)],
                                0.009, res=1, segments_per=4))
    for y in (-0.17, 0.17):
        add(P, "AccentRail", s.rcyl(0.016, 0.012, (rx + 0.002, y, 0.69), axis="X", seg=12, r=0.003, bevel_seg=1))
    # ---- the top: a white slab, a low rim round it
    tz = zc1 + 0.018                                         # the top's face (loot)
    add(P, "TrimTop", s.rbox((W, D, tz - zc1 + 0.004), (0, 0, (zc1 - 0.004 + tz) / 2), r=0.008, seg=2))
    rim, rh = 0.016, 0.012
    for sy in (-1, 1):
        add(P, "TrimTop", s.rbox((W, rim, rh + 0.004), (0, sy * (D / 2 - rim / 2), tz + rh / 2 - 0.002), r=0.006, seg=2))
    for sx in (-1, 1):
        add(P, "TrimTop", s.rbox((rim, D - 2 * rim + 0.008, rh + 0.004), (sx * (W / 2 - rim / 2), 0, tz + rh / 2 - 0.002),
                                 r=0.006, seg=2))
    # ---- on the top: the instrument tray (back left), the small tray of cotton rolls (back right), the bur block
    t1x, t1y = -0.07, 0.13
    add(P, "AccentTray", hollow_box((0.26, 0.17, 0.016), (t1x, t1y, tz + 0.008 - 0.001), 0.003, r=0.006))
    for k in range(5):
        instrument(P, t1x - 0.01 + 0.004 * (k % 2), t1y - 0.06 + 0.03 * k, tz + 0.002, (2 - k) * 1.5 * DEG,
                   length=0.165 - 0.006 * (k % 3))
    t2x, t2y = 0.14, 0.15
    add(P, "AccentTray", hollow_box((0.13, 0.12, 0.016), (t2x, t2y, tz + 0.008 - 0.001), 0.003, r=0.005))
    for k in range(6):
        add(P, "AccentCotton", s.rcyl(0.0055, 0.038, (t2x - 0.03 + 0.03 * (k // 3) + 0.004 * (k % 2),
                                                      t2y - 0.035 + 0.025 * (k % 3), tz + 0.0075),
                                      axis="X", seg=8, r=0.002, bevel_seg=1))
    bx, by = 0.13, 0.035
    add(P, "AccentBurBlock", s.rbox((0.09, 0.05, 0.028), (bx, by, tz + 0.014 - 0.001), r=0.006, seg=2))
    for i in range(5):
        for j in range(2):
            x, y = bx - 0.032 + 0.016 * i, by - 0.01 + 0.02 * j
            add(P, "AccentBur", rod((x, y, tz + 0.024), (x, y, tz + 0.045 + 0.003 * ((i + j) % 2)), 0.0014, seg=5))
    # baked: the body's moulding seam, the drawer fronts' finger grooves are their handles; screws of the rail cups
    extra.append(shapebake.plate((bd - 0.06, 0.004), (bw / 2 + 0.0002, 0, zc0 + 0.04), "X", r=0.0015, proud=0.0006))
    extra.append(shapebake.plate((bd - 0.06, 0.004), (-bw / 2 - 0.0002, 0, zc0 + 0.04), "-X", r=0.0015, proud=0.0006))
    centre_footprint(P, extra)
    shapebake.detail("dental_cart", extra, waves=0.0002, wavy=("Body",))
    return export("dental_cart", P)


# --------------------------------------------------------------------------- the partition

def model_dental_partition():
    """Half-height partition between two dental chairs 1.80 x 0.10 x 1.50, standing free (both faces finished), its +X
    end against a wall.

    The real thing (an open-plan surgery's screen): slim satin aluminium — a 50 mm post at each end (the free -X end
    rounded, the wall end square with a wall channel), a top rail, a transom at 0.90 and a bottom rail — on a dark
    recessed plinth 60 mm tall; below the transom a white laminate panel, above it a 10 mm frosted glass pane running
    4 mm into the frame, a glazing bead round it on both faces.

    What reads at 3-5 m: the thin bright frame drawing a white lower half and a pale milky upper half, the dark line of
    the plinth at the floor, the rounded free end.

    Loot: none (the top rail is 0.1 wide)."""
    P = parts("Body", "AccentFrame", "AccentGlass", "AccentKick")
    extra = []
    L, T, H = 1.8, 0.1, 1.5
    zk = 0.06                                                  # the plinth's top
    add(P, "AccentKick", s.rbox((L - 0.06, T - 0.024, zk + 0.004), (-0.01, 0, (zk + 0.004) / 2), r=0.003, seg=1))
    # the posts: the free end rounded, the wall end square
    add(P, "AccentFrame", s.rbox((0.05, T, H), (-L / 2 + 0.025, 0, H / 2), r=0.02, seg=3, vertical_only=True),
        s.rbox((0.05, T, H), (L / 2 - 0.025, 0, H / 2), r=0.003, seg=1))
    xi0, xi1 = -L / 2 + 0.05 - 0.004, L / 2 - 0.05 + 0.004   # (the rails run 4 mm into the posts)
    xm, lm = (xi0 + xi1) / 2, xi1 - xi0
    for z0, z1, t in ((zk - 0.002, zk + 0.04, T - 0.006), (0.88, 0.92, T - 0.004), (H - 0.04, H - 0.001, T - 0.004)):
        add(P, "AccentFrame", s.rbox((lm, t, z1 - z0), (xm, 0, (z0 + z1) / 2), r=0.004, seg=2))
    # the lower panel (8 mm shy of the frame's faces either side), the glass, the glazing beads
    add(P, "Body", s.rbox((lm, T - 0.016, 0.88 - zk - 0.04 + 0.008), (xm, 0, (zk + 0.04 + 0.88) / 2), r=0.003, seg=1))
    ga, gb = 0.92 - 0.004, H - 0.04 + 0.004
    add(P, "AccentGlass", s.rbox((lm, 0.01, gb - ga), (xm, 0, (ga + gb) / 2), r=0.001, seg=1))
    for fy in (-1, 1):
        yc = fy * 0.0095
        add(P, "AccentFrame", s.rbox((lm, 0.009, 0.014), (xm, yc, ga + 0.009), r=0.002, seg=1),
            s.rbox((lm, 0.009, 0.014), (xm, yc, gb - 0.009), r=0.002, seg=1),
            s.rbox((0.014, 0.0088, gb - ga - 0.03), (xi0 + 0.009, yc, (ga + gb) / 2), r=0.002, seg=1),
            s.rbox((0.014, 0.0088, gb - ga - 0.03), (xi1 - 0.009, yc, (ga + gb) / 2), r=0.002, seg=1))
    # baked: the screws of the wall channel, the panel's laminate seams where it meets the frame
    for sy in (-1, 1):
        extra += shapebake.rivets([(L / 2 - 0.025, sy * (T / 2 + 0.0002), z) for z in (0.25, 0.75, 1.25)],
                                  "Y" if sy > 0 else "-Y", r=0.004, h=0.001)
    centre_footprint(P, extra)
    shapebake.detail("dental_partition", extra, waves=0.0002, wavy=("Body",))
    return export("dental_partition", P)


MODELS = {
    "dental_counter": model_dental_counter,
    "dental_cart": model_dental_cart,
    "dental_partition": model_dental_partition,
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
