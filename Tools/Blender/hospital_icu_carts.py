"""The intensive-care unit's carts modelled as the things they are made of (skill designed-model): the resuscitation
cart parked in every ICU corridor and room (icu_crash_cart) and the clean-supply wire cart beside the bays
(supply_cart). They replace the generic pieces the ICU used to borrow (a server-room KVM cart, a tool-chest drawer
cart, a red-cross wall cabinet).

The references (picked by the user, Logs/designed/icu): ICU rooms full of white equipment on wheels — a chrome wire
shelving cart with boxes on it against the wall, carts of drawers under the monitors; and the code cart everyone knows:
a red steel cabinet of drawers on castors with the defibrillator on top and the oxygen bottle on its side.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_icu_carts.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=icu_crash_cart,supply_cart bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material),
Accent… / Trim… (a part of another real material has a name of its own for AssetBuilder.Surfaces.PartSurfaces), Eye (a
screen). Moving parts (Items.Storage): BodyDrawer{n}, and what rides on a drawer ends in Drawer{n}. No brands, no text.
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_lab import pull  # noqa: E402
from hospital_ward import export  # noqa: E402
from rooms2_work import prism, revolve, rod  # noqa: E402

DEG = math.pi / 180


def parts(*names):
    return {k: [] for k in names}


def add(P, name, *bms):
    P.setdefault(name, []).extend(bms)


def shift_all(P, extra, d):
    """Move every shape (and the bake's detail meshes) by d."""
    for bms in list(P.values()) + [extra]:
        for b in bms:
            bmesh.ops.translate(b, vec=Vector(d), verts=b.verts)


def centre_footprint(P, extra):
    """Shift so the footprint's middle (x and y) is on the origin; returns the shift."""
    vs = [v.co for bms in P.values() for b in bms for v in b.verts]
    d = (-(min(v.x for v in vs) + max(v.x for v in vs)) / 2, -(min(v.y for v in vs) + max(v.y for v in vs)) / 2, 0.0)
    shift_all(P, extra, d)
    return d


def ring(x, y, z, r, wire, seg=10):
    """A flat steel band ring (a bottle clamp) round a vertical axis at (x, y), its middle at height z."""
    return revolve([(r, z - 0.012), (r + wire, z - 0.012), (r + wire, z + 0.012), (r, z + 0.012)], seg=seg, loc=(x, y, 0))


def castor(P, out, x, y, r=0.05, z_top=0.12, trail=0.0, brake=None):
    """A plain hospital castor, cheap in triangles: a dark rubber wheel (a 10-sided drum), a fork over it trailing by
    `trail` in y, a swivel plate under z_top; `brake` names the part of a brake pedal sticking out of the fork's front."""
    wy = y + trail
    add(P, out, rod((x - 0.016, wy, r), (x + 0.016, wy, r), r, seg=10),                      # the wheel
        rod((x - 0.021, wy, r), (x + 0.021, wy, r), r * 0.4, seg=6),                          # its hub, either side
        s.rbox((0.046, r * 1.3, 0.03), (x, wy - trail * 0.5, r * 2 + 0.008), r=0.0),           # the fork's crown
        s.rbox((0.05, 0.024, r * 1.2), (x, wy, r * 1.45), r=0.0))                              # its cheeks
    if z_top - r * 2 - 0.02 > 0.006:                                                               # the swivel stem
        add(P, out, rod((x, y, r * 2 + 0.016), (x, y, z_top + 0.004), 0.012, seg=6))
    if brake:
        add(P, brake, s.rbox((0.03, 0.05, 0.012), (x, wy - r * 0.65 - 0.02, r * 1.75), r=0.0, rot=(-12 * DEG, 0, 0)))


# --------------------------------------------------------------------------- the crash cart

def defibrillator(P, cx, cy, z0):
    """A defibrillator-monitor standing on the cart's top at (cx, cy), its foot at z0: a dark moulded case whose front
    slopes back over a lower face, the screen in a black bezel on the slope, an energy dial and a printer slot in the
    lower face, a carry handle over the flat back, and at its +X side a holster with the two paddles standing in it,
    their coiled leads back into the case. Returns the baked detail (buttons)."""
    w, d = 0.32, 0.27
    case = prism([(-d / 2, 0.0), (d / 2, 0.0), (d / 2, 0.19), (-0.005, 0.19), (-d / 2, 0.095)], "X", cx - w / 2, cx + w / 2,
                 bevel=0.012, seg=1)
    s.place(case, (0, cy, z0))
    add(P, "AccentDefib", case)
    # the screen on the slope: its normal looks out of the slope (-Y, up)
    sy0, sz0, sy1, sz1 = cy - d / 2, z0 + 0.095, cy - 0.005, z0 + 0.19
    ang = math.atan2(sz1 - sz0, sy1 - sy0)                      # the slope's rise
    rot = (-(math.pi / 2 - ang), 0, 0)
    n = Vector((0, -math.sin(ang), math.cos(ang)))
    mid = Vector((cx - 0.02, (sy0 + sy1) / 2, (sz0 + sz1) / 2))
    add(P, "AccentBezel", s.rbox((0.25, 0.008, 0.135), tuple(mid + n * 0.002), r=0.004, seg=1, rot=rot))
    add(P, "Eye", s.rbox((0.205, 0.004, 0.105), tuple(mid + n * 0.0055 + Vector((-0.012, 0, 0))), r=0.0, rot=rot))
    # the lower face: a lighter panel, the energy dial, the printer's paper slot
    yf = cy - d / 2
    add(P, "AccentDefibFace", s.rbox((w - 0.04, 0.01, 0.07), (cx, yf + 0.002, z0 + 0.048), r=0.006, seg=1))
    add(P, "AccentKnob", rod((cx + 0.1, yf + 0.002, z0 + 0.05), (cx + 0.1, yf - 0.016, z0 + 0.05), 0.022, seg=10),
        s.rbox((0.008, 0.012, 0.03), (cx + 0.1, yf - 0.018, z0 + 0.05), r=0.0))
    add(P, "AccentBezel", s.rbox((0.12, 0.006, 0.012), (cx - 0.07, yf - 0.002, z0 + 0.03), r=0.0))
    # the carry handle across the flat back of the top
    hy, ht = cy + 0.07, z0 + 0.19
    add(P, "AccentDefib", s.tube([(cx - 0.12, hy, ht - 0.01), (cx - 0.11, hy, ht + 0.045), (cx - 0.07, hy, ht + 0.06),
                                  (cx + 0.07, hy, ht + 0.06), (cx + 0.11, hy, ht + 0.045), (cx + 0.12, hy, ht - 0.01)],
                                 0.012, res=1, segments_per=2))
    # the paddle holster at its +X side, the paddles standing in it (their handles leaning out), the leads
    hx = cx + w / 2 + 0.042
    add(P, "AccentDefib", s.rbox((0.09, 0.27, 0.1), (hx - 0.004, cy - 0.005, z0 + 0.05), r=0.012, seg=1))
    for k, py in enumerate((cy - 0.07, cy + 0.065)):
        lean = (0, -8 * DEG, 0)
        add(P, "AccentPaddle", s.rbox((0.078, 0.125, 0.06), (hx, py, z0 + 0.125), r=0.014, seg=1),       # the head
            s.rbox((0.046, 0.052, 0.15), (hx + 0.01, py, z0 + 0.215), r=0.018, seg=1, rot=lean))         # the grip
        add(P, "TrimPaddle", s.rbox((0.072, 0.118, 0.006), (hx, py, z0 + 0.0965), r=0.0))
        add(P, "AccentCable", s.tube([(hx + 0.022, py + 0.01, z0 + 0.28), (hx + 0.07, py + 0.03, z0 + 0.25),
                                      (hx + 0.07, cy + 0.13, z0 + 0.12), (cx + 0.1, cy + d / 2 + 0.006, z0 + 0.06 + 0.025 * k)],
                                     0.0075, res=1, segments_per=3))
    # baked: the buttons along the screen's foot, the lower face's buttons
    extra = shapebake.rivets([tuple(mid + n * 0.0045 + Vector((0.115, 0, dz))) for dz in (-0.03, 0.0, 0.03)],
                             "-Y", r=0.007, h=0.001)
    extra += shapebake.rivets([(cx - 0.12 + 0.025 * k, yf - 0.003, z0 + 0.06) for k in range(4)], "-Y", r=0.006, h=0.001)
    return extra


def oxygen_bottle(P, bx, by, z0, r=0.048, h=0.5):
    """A medical oxygen bottle standing in the cart's side bracket: a green body, a white shoulder, a steel valve with
    a regulator and its gauge, held in a cup at its foot and two clamp rings bolted to a plate on the cart's side."""
    body = s.lathe([(0.0, z0), (r * 0.8, z0), (r, z0 + 0.02), (r, z0 + h - 0.07), (r * 0.98, z0 + h - 0.06)], seg=14)
    add(P, "AccentBottle", body)
    add(P, "AccentBottleTop", s.lathe([(0.0, z0 + h - 0.065), (r * 0.985, z0 + h - 0.065), (r * 0.9, z0 + h - 0.02),
                                       (r * 0.55, z0 + h + 0.008), (r * 0.32, z0 + h + 0.016), (0.0, z0 + h + 0.016)],
                                      seg=14, loc=(bx, by, 0)))
    s.place(body, (bx, by, 0))
    zt = z0 + h + 0.012
    add(P, "TrimValve", rod((bx, by, zt - 0.004), (bx, by, zt + 0.056), 0.017, seg=10),
        s.rbox((0.04, 0.03, 0.035), (bx, by, zt + 0.07), r=0.006, seg=1),
        rod((bx + 0.016, by, zt + 0.07), (bx + 0.05, by, zt + 0.07), 0.007, seg=6),         # the outlet
        rod((bx, by, zt + 0.085), (bx, by, zt + 0.115), 0.011, seg=8))                      # the knob's stem
    add(P, "AccentKnob", rod((bx, by, zt + 0.113), (bx, by, zt + 0.127), 0.024, seg=10))
    add(P, "AccentGauge", s.rcyl(0.026, 0.02, (bx, by - 0.024, zt + 0.07), axis="Y", seg=8, r=0.003, bevel_seg=1))
    # the bracket: a plate on the side, a cup and two rings
    side = bx - r - 0.012
    add(P, "AccentBracket", s.rbox((0.012, 0.05, 0.5), (side - 0.004, by, z0 + 0.24), r=0.0),
        s.lathe([(0.0, z0 - 0.006), (r + 0.006, z0 - 0.006), (r + 0.006, z0 + 0.034), (0.0, z0 + 0.034)],
                seg=10, loc=(bx, by, 0)))
    for z in (z0 + 0.2, z0 + 0.42):
        add(P, "AccentBracket", ring(bx, by, z, r - 0.001, 0.005),
            s.rbox((0.018, 0.026, 0.024), (side + 0.004, by, z), r=0.0))


def model_icu_crash_cart():
    """ICU resuscitation (code) cart 0.80 x 0.55, the cabinet's top at 0.98, the defibrillator to 1.28, the stowed IV pole
    to 1.50; the front of the drawers faces -Y.

    The real thing: a red powder-coated steel cabinet 0.60 wide on a grey moulded base with a perimeter bumper and four
    100 mm castors (the front two with brake pedals); grey rubber corner guards down its four edges; six drawers of
    stepped depths (BodyDrawer0 the deep bottom one .. BodyDrawer5 the shallow top one, each a front and a hollow tray
    behind it) with a long aluminium bar pull each (AccentPullDrawer{n}); a breakaway-seal lock: a steel tab on the top
    drawer (AccentHaspDrawer5) under a staple on the top's lip, a numbered plastic seal through both
    (AccentSealDrawer5). A moulded grey top with a raised rim at the back and sides; on it a defibrillator-monitor (dark
    case, the screen on its sloping front, the paddles standing in their holster at its side) and a sharps box at the
    back corner. On the +X side the oxygen bottle (green with a white shoulder) in a cup and two clamp rings; on the -X
    side a steel push handle and, at its back corner, an IV pole in two sockets; on the back a CPR backboard (orange)
    hung on two hooks and held by a strap.

    What reads at 3-5 m: the red block with its six pale pull lines stepping up, the dark defibrillator with its screen
    on top, the thin pole over it, the green bottle along its side, the orange board behind, the black wheels.

    Store: six drawers, x -0.255..0.255, y -0.23..0.19 inside (before the footprint is centred). The top's clear spot:
    the front corner beside the holster."""
    P = parts("Body", "TrimTop", "AccentBase", "AccentBumper", "AccentCastor", "AccentBrake", "AccentHasp", "TrimHandle",
              "TrimPole")
    W, x0, x1 = 0.6, -0.3, 0.3
    yf, yb = -0.228, 0.215                                    # the carcass's front edge and back
    zc0, ztop = 0.155, 0.952                                  # the carcass's bottom, the top's underside
    # ---- the carcass: an open-fronted steel box (the drawers live in it)
    add(P, "Body", *s.cupboard(x0, x1, yf, yb, zc0, ztop + 0.004, t=0.016, r=0.0))   # (its front edges under the guards)
    # ---- the base: a grey moulded plinth with a bumper all round, the castors under its corners
    add(P, "AccentBase", s.rbox((W - 0.02, yb - yf - 0.02, 0.05), (0, (yf + yb) / 2, 0.135), r=0.008, seg=1))
    add(P, "AccentBumper", s.rbox((W + 0.03, yb - yf + 0.03, 0.03), (0, (yf + yb) / 2, 0.142), r=0.012, seg=1))
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * (W / 2 - 0.06), (yf + 0.07) if sy < 0 else (yb - 0.07)
            castor(P, "AccentCastor", x, y, r=0.05, z_top=0.118, trail=0.0, brake="AccentBrake" if sy < 0 else None)
    # ---- the corner guards down the four edges (grey rubber)
    for sx in (-1, 1):
        for y in (yf + 0.006, yb - 0.006):
            add(P, "AccentBumper", s.rbox((0.026, 0.026, ztop - zc0 - 0.004), (sx * (W / 2 - 0.004), y, (zc0 + ztop) / 2),
                                          r=0.009, seg=1))
    # ---- the top: a moulded slab overhanging 2 cm, a raised rim at the back and both sides
    tz0, tz1 = ztop, ztop + 0.026
    ty0, ty1 = yf - 0.03, yb + 0.012
    add(P, "TrimTop", s.rbox((W + 0.04, ty1 - ty0, tz1 - tz0), (0, (ty0 + ty1) / 2, (tz0 + tz1) / 2), r=0.01, seg=1))
    rim_h = 0.032
    add(P, "TrimTop", s.rbox((W + 0.04, 0.03, rim_h + 0.006), (0, ty1 - 0.015, tz1 + rim_h / 2 - 0.003), r=0.012, seg=1))
    for sx in (-1, 1):
        add(P, "TrimTop", s.rbox((0.03, ty1 - ty0 - 0.03, rim_h + 0.006), (sx * (W / 2 + 0.005), (ty0 + ty1) / 2 + 0.012,
                                                                            tz1 + rim_h / 2 - 0.003), r=0.012, seg=1))
    # ---- six drawers: fronts 20 mm with 4 mm gaps, each with its hollow tray and a long bar pull near its top
    face, gap, zd0 = yf - 0.024, 0.009, zc0 + 0.008
    heights = (0.225, 0.16, 0.12, 0.105, 0.095, 0.08)
    scale = (ztop - 0.004 - zd0 - gap * (len(heights) - 1)) / sum(heights)
    z = zd0
    tray_x0, tray_x1 = x0 + 0.03, x1 - 0.03
    for n, h in enumerate(heights):
        h *= scale
        P[f"BodyDrawer{n}"] = [s.rbox((W - 0.024, 0.022, h), (0, face + 0.011, z + h / 2), r=0.005, seg=1)]
        P[f"BodyDrawer{n}"] += s.tray(tray_x0, tray_x1, face + 0.019, yb - 0.025, z + 0.014, h - 0.03, t=0.01, r=0.0)
        P[f"AccentPullDrawer{n}"] = pull(0.0, z + h - 0.032, face, out=-1, length=0.42, r=0.0075, stand=0.03)
        z += h + gap
    # ---- the breakaway lock: a tab on the top drawer, a staple on the top's lip, the plastic seal through both
    lx, top_face = 0.2, ty0
    add(P, "AccentHaspDrawer5", s.rbox((0.032, 0.004, 0.05), (lx, face - 0.006, ztop - 0.002), r=0.0),
        s.rbox((0.02, 0.008, 0.012), (lx, face - 0.002, ztop - 0.02), r=0.0))
    add(P, "AccentHasp", s.rbox((0.026, 0.016, 0.014), (lx, top_face - 0.002, tz0 + 0.012), r=0.003, seg=1))
    add(P, "AccentSealDrawer5", s.tube([(lx - 0.006, face - 0.013, ztop + 0.006), (lx - 0.012, face - 0.016, ztop - 0.02),
                                        (lx - 0.006, face - 0.018, ztop - 0.045), (lx + 0.004, face - 0.016, ztop - 0.03),
                                        (lx + 0.006, face - 0.012, ztop + 0.004)], 0.0022, res=0, segments_per=2),
        s.rbox((0.024, 0.003, 0.036), (lx - 0.004, face - 0.019, ztop - 0.062), r=0.0, rot=(0, 8 * DEG, 0)))
    # ---- on the top: the defibrillator (left and middle), the sharps box at the back right corner
    extra = defibrillator(P, -0.1, -0.02, tz1 - 0.002)
    sx_, sy_ = 0.23, 0.12
    add(P, "AccentSharps", s.rbox((0.13, 0.13, 0.16), (sx_, sy_, tz1 - 0.002 + 0.08), r=0.01, seg=1, taper=(0.96, 0.95)))
    lid = prism([(-0.068, 0.0), (0.068, 0.0), (0.068, 0.035), (-0.068, 0.012)], "X", sx_ - 0.067, sx_ + 0.067, bevel=0.006)
    add(P, "AccentSharpsLid", s.place(lid, (0, sy_, tz1 + 0.155)))
    add(P, "AccentSharpsLid", s.rbox((0.04, 0.01, 0.012), (sx_, sy_ - 0.07, tz1 + 0.164), r=0.003, seg=1))
    # ---- the IV pole in two sockets at the back corner of the handle's side, telescoped down (stowed): a two-hook top
    # at 1.50, the inner tube's collar at 1.25
    px, py = x0 + 0.015, yb + 0.022
    add(P, "TrimPole", rod((px, py, 0.3), (px, py, 1.26), 0.0125, seg=8), rod((px, py, 1.24), (px, py, 1.47), 0.009, seg=8),
        rod((px, py, 1.235), (px, py, 1.265), 0.017, seg=8),
        s.tube([(px - 0.075, py, 1.5), (px - 0.06, py, 1.47), (px, py, 1.465), (px + 0.06, py, 1.47), (px + 0.075, py, 1.5)],
               0.005, res=0, segments_per=2))
    for z in (0.34, 0.86):
        add(P, "AccentBracket", s.rbox((0.04, py - yb + 0.03, 0.04), (px, (py + yb) / 2 - 0.002, z), r=0.0))
    # ---- the push handle on the -X side
    hz, hx = 0.9, x0 - 0.068
    add(P, "TrimHandle", s.tube([(x0 - 0.005, -0.15, hz), (hx + 0.02, -0.15, hz), (hx, -0.13, hz), (hx, 0.13, hz),
                                 (hx + 0.02, 0.15, hz), (x0 - 0.005, 0.15, hz)], 0.014, res=1, smooth=True, segments_per=2))
    for y in (-0.15, 0.15):
        add(P, "AccentBase", rod((x0 + 0.004, y, hz), (x0 - 0.014, y, hz), 0.024, seg=10))
    # ---- the oxygen bottle on the +X side
    oxygen_bottle(P, x1 + 0.06, -0.06, 0.3)
    # ---- the CPR backboard on the back: two hooks over its top edge, a strap round its foot
    bw, bh, by0, bt = 0.5, 0.62, yb + 0.022, 0.022
    bz0 = 0.28
    board = s.rbox((bw, bt, bh), (0, by0 + bt / 2, bz0 + bh / 2), r=0.01, seg=1)
    for hx_, hz_, hw, hh in ((0.0, bz0 + bh - 0.06, 0.13, 0.035), (-0.2, bz0 + bh * 0.5, 0.035, 0.13),
                             (0.2, bz0 + bh * 0.5, 0.035, 0.13)):
        board = s.boolean(board, s.rbox((hw, 0.1, hh), (hx_, by0 + bt / 2, hz_), r=0.0, seg=1), "DIFFERENCE")
    s.bevel_edges(board, 0.003, 1, angle=50)
    add(P, "AccentBoard", board)
    for hx_ in (-0.12, 0.12):
        add(P, "AccentBracket", s.rbox((0.04, by0 + bt + 0.008 - yb + 0.004, 0.012), (hx_, (yb - 0.004 + by0 + bt + 0.008) / 2, bz0 + bh + 0.006),
                                       r=0.0),
            s.rbox((0.04, 0.008, 0.05), (hx_, by0 + bt + 0.004, bz0 + bh - 0.014), r=0.0),
            s.rbox((0.04, 0.03, 0.05), (hx_, yb + 0.012, bz0 + bh - 0.01), r=0.0))
    add(P, "AccentStrap", s.rbox((bw + 0.02, bt + 0.012, 0.04), (0, by0 + bt / 2 + 0.001, bz0 + 0.18), r=0.0))
    # baked: louvres in the carcass's sides? none — the sides are plain sheet; the top's moulded grip recess at its front
    extra.append(shapebake.plate((0.3, 0.012), (0.0, ty0 + 0.0003, (tz0 + tz1) / 2), "-Y", r=0.005, proud=0.0006))
    centre_footprint(P, extra)
    shapebake.detail("icu_crash_cart", extra, waves=0.0003, wavy=("Body",))
    return export("icu_crash_cart", P)


# --------------------------------------------------------------------------- the supply cart

def wire_shelf(P, z, W, D, pitch=0.12):
    """A chrome wire shelf W x D, its deck's top at z: a frame of 6 mm wire, the long sides trussed 35 mm deep (two
    rails with a zigzag between), the short sides a rail under the frame, deck wires front to back every `pitch`, a
    split collar round each corner post."""
    out = P["Body"]
    hx, hy = W / 2, D / 2
    rr = 0.0038
    for y in (-hy, hy):
        out.append(rod((-hx, y, z - rr), (hx, y, z - rr), rr, seg=4))
        out.append(rod((-hx + 0.012, y, z - 0.035), (hx - 0.012, y, z - 0.035), rr, seg=4))
        k = int(round((W - 0.024) / 0.15))
        step = (W - 0.024) / k
        for i in range(k):                                     # the zigzag
            xa, xb = -hx + 0.012 + i * step, -hx + 0.012 + (i + 1) * step
            za, zb = (z - 0.035, z - rr) if i % 2 == 0 else (z - rr, z - 0.035)
            out.append(rod((xa, y, za), (xb, y, zb), 0.0024, seg=3))
    for x in (-hx, hx):
        out.append(rod((x, -hy, z - rr), (x, hy, z - rr), rr, seg=4))
        out.append(rod((x, -hy + 0.012, z - 0.03), (x, hy - 0.012, z - 0.03), rr, seg=4))
    n = int(round(W / pitch))
    for i in range(1, n):
        x = -hx + i * W / n
        out.append(rod((x, -hy, z - 0.0035), (x, hy, z - 0.0035), 0.0028, seg=3))
    for sx in (-1, 1):
        for sy in (-1, 1):
            P["TrimCollar"].append(rod((sx * (hx - 0.012), sy * (hy - 0.012), z - 0.045),
                                       (sx * (hx - 0.012), sy * (hy - 0.012), z + 0.004), 0.019, seg=6))


def bin_(P, name, x, y, z, w, d, h, wall=0.004):
    """A stacking plastic bin standing at (x, y) on z: an open box with a rolled lip round its top (thin walls cost
    little; the lip reads). Returns the height of its floor."""
    out = [s.rbox((w, d, wall), (x, y, z + wall / 2), r=0.0),
           s.rbox((w, wall, h - 0.003), (x, y - d / 2 + wall / 2, z + (h - 0.003) / 2), r=0.0),
           s.rbox((w, wall, h - 0.003), (x, y + d / 2 - wall / 2, z + (h - 0.003) / 2), r=0.0),
           s.rbox((wall - 0.001, d - 2 * wall + 0.004, h - 0.005), (x - w / 2 + wall / 2 + 0.001, y, z + (h - 0.005) / 2 + 0.001), r=0.0),
           s.rbox((wall - 0.001, d - 2 * wall + 0.004, h - 0.005), (x + w / 2 - wall / 2 - 0.001, y, z + (h - 0.005) / 2 + 0.001), r=0.0)]
    for yy in (-1, 1):                                       # the lip along the long sides, a label slot at the front
        out.append(s.rbox((w + 0.008, 0.012, 0.012), (x, y + yy * (d / 2 - 0.002), z + h - 0.006), r=0.0))
    for xx in (-1, 1):
        out.append(s.rbox((0.011, d - 0.012, 0.011), (x + xx * (w / 2 - 0.0025), y, z + h - 0.0065), r=0.0))
    add(P, name, *out)
    return z + wall


def model_supply_cart():
    """ICU clean-supply cart 0.90 x 0.50, the posts 1.55 tall (the rolled cover on top to 1.59): chrome wire shelving on castors, the bays' stock of disposables.

    The real thing: four chrome posts 25 mm on 100 mm castors with grey bumper rings, five
    chrome wire shelves (a 6 mm frame, trussed long sides, deck wires every 10 cm, split collars round the posts) at
    0.20 / 0.53 / 0.95 / 1.24 / 1.50; on them: a grey bin of rolled bandages and peel packs at the bottom, a case of
    wraps; blue bins of dressings; a clear bin of IV bags and a stack of glove boxes; glove boxes standing and a grey bin
    of packs; at the top a rolled clear zip cover across the back and two bundles of packs. Nothing opens.

    What reads at 3-5 m: the bright thin cage of posts and shelves, the coloured bins stacked in it, the white packs.

    Loot: the middle of the 0.95 shelf, x -0.16..0.16, y -0.2..0.2, clear."""
    P = parts("Body", "TrimPost", "TrimCollar", "AccentCastor", "AccentBumper", "AccentBinBlue", "AccentBinGrey",
              "AccentBinClear", "AccentGloves", "AccentPack", "AccentBandage", "AccentBag", "AccentCarton", "AccentCover")
    W, D, H = 0.9, 0.5, 1.55
    hx, hy = W / 2 - 0.012, D / 2 - 0.012
    shelves = (0.2, 0.53, 0.95, 1.24, 1.5)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * hx, sy * hy
            add(P, "TrimPost", rod((x, y, 0.12), (x, y, H - 0.004), 0.0125, seg=8))
            add(P, "AccentBumper", rod((x, y, 0.118), (x, y, 0.16), 0.024, seg=8),
                rod((x, y, H - 0.012), (x, y, H), 0.0145, seg=6))
            castor(P, "AccentCastor", x, y, r=0.05, z_top=0.125, trail=-sy * 0.03)
    for z in shelves:
        wire_shelf(P, z, W, D)
    lay = -0.0012                                          # things sink 1 mm into the deck wires
    # ---- 0.20: a grey bin of bandages and packs (left), a case of wraps (right)
    z = shelves[0] + lay
    zb = bin_(P, "AccentBinGrey", -0.24, -0.02, z, 0.3, 0.42, 0.15)
    for k in range(5):
        add(P, "AccentBandage", rod((-0.375 + 0.055 * k, -0.17 + 0.05 * (k % 2) - 0.04, zb + 0.03 - 0.002),
                                    (-0.375 + 0.055 * k, -0.17 + 0.05 * (k % 2) + 0.04, zb + 0.03 - 0.002), 0.03, seg=8))
    for k in range(3):
        add(P, "AccentPack", s.rbox((0.22, 0.12, 0.025), (-0.24, 0.09 + k * 0.006, zb + 0.012 + k * 0.024), r=0.0,
                                    rot=(0, 0, 0.08 * (k - 1))))
    add(P, "AccentCarton", s.rbox((0.38, 0.4, 0.24), (0.215, 0.0, z + 0.12), r=0.004, seg=1))
    # ---- 0.53: three blue bins of dressings standing on edge
    z = shelves[1] + lay
    for k, x in enumerate((-0.29, 0.0, 0.29)):
        zb = bin_(P, "AccentBinBlue", x, 0.0, z, 0.27, 0.42, 0.13)
        for j in range(3):
            add(P, "AccentPack", s.rbox((0.2, 0.014, 0.15), (x + 0.005 * j, -0.12 + 0.08 * j + 0.02 * k, zb + 0.074 - 0.002),
                                        r=0.0, rot=(0.15 * (j - 1), 0, 0)))
    # ---- 0.95: a clear bin of IV bags (left), a stack of glove boxes (right), the middle clear
    z = shelves[2] + lay
    zb = bin_(P, "AccentBinClear", -0.3, 0.0, z, 0.25, 0.42, 0.14)
    for j in range(3):
        add(P, "AccentBag", s.loft([(0.0, 0.08, 0.012, 3.0), (0.03, 0.095, 0.03, 3.5), (0.16, 0.095, 0.03, 3.5),
                                    (0.19, 0.07, 0.012, 3.0)], seg=8, axis="Y",
                                   loc=(-0.3, -0.17 + 0.12 * j, zb + 0.03)))
    for k in range(3):
        add(P, "AccentGloves", s.rbox((0.135, 0.245, 0.068), (0.33, -0.08 + 0.003 * k, z + 0.034 + 0.067 * k), r=0.0,
                                      rot=(0, 0, 0.04 * (k - 1))))
    add(P, "AccentGloves", s.rbox((0.245, 0.135, 0.068), (0.3, 0.165, z + 0.034), r=0.0))
    # ---- 1.25: glove boxes standing on end, a grey bin of packs
    z = shelves[3] + lay
    for k in range(4):
        add(P, "AccentGloves", s.rbox((0.068, 0.245, 0.13), (-0.38 + 0.071 * k, -0.06, z + 0.065), r=0.0))
    zb = bin_(P, "AccentBinGrey", 0.24, 0.0, z, 0.36, 0.42, 0.13)
    for j in range(4):
        add(P, "AccentPack", s.rbox((0.3, 0.08, 0.03), (0.24, -0.15 + 0.095 * j, zb + 0.014 + 0.004 * (j % 2)), r=0.0))
    # ---- 1.53: the rolled clear cover across the back with its two ties, two bundles of packs at the front
    z = shelves[4] + lay
    add(P, "AccentCover", s.rcyl(0.045, W - 0.02, (0.0, 0.21, z + 0.044), axis="X", seg=10, r=0.018, bevel_seg=1),
        # its loose end hanging down the back, outside the top shelf's truss
        s.rbox((W - 0.06, 0.004, 0.2), (0.0, 0.258, z - 0.06), r=0.0))
    for sx in (-1, 1):
        add(P, "AccentCover", s.rcyl(0.048, 0.025, (sx * 0.3, 0.21, z + 0.044), axis="X", seg=10, r=0.0, bevel_seg=1))
    add(P, "AccentPack", s.rbox((0.3, 0.2, 0.06), (-0.2, -0.08, z + 0.03), r=0.02, seg=1),
        s.rbox((0.25, 0.18, 0.05), (0.22, -0.09, z + 0.025), r=0.018, seg=1, rot=(0, 0, 0.1)))
    shapebake.detail("supply_cart", [], waves=0.0, wavy=())
    return export("supply_cart", P)


MODELS = {
    "icu_crash_cart": model_icu_crash_cart,
    "supply_cart": model_supply_cart,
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
