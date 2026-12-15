"""The intensive-care unit's fit-out modelled as the things it is made of (skill designed-model): the wall counter of an
ICU room (icu_wall_counter), the glass partition between bed bays (glass_partition), the tall louvred linen cupboard
(louvred_cupboard), the nurse's workstation at the glass (advanced_pc) and its tall task stool (tall_stool).

The references (picked by the user, 2026-12-09, Logs/designed/icu): a single ICU room — dark wood-veneer wall
cabinets over a white solid-surface counter with an inset sink, a tall tap, a paper towel dispenser and a soap
dispenser on a white tiled backsplash; an open ward of bed bays parted by floor-to-ceiling glass in thin black frames,
white louvred cupboard doors along the wall; a nurse's workstation between two glass rooms — a counter-height desk with
a worn wood-look top and a dark edge, a pole with articulated arms holding two patient monitors one over the other,
a third monitor on its own stand, keyboard, mouse, a desk phone with a coiled cord, papers, a wipes tub, a grey steel
drawer pedestal under it, a tall black stool with a foot ring. The user wants this desk as the "advanced hospital PC".

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_icu_fit.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=<names, comma-separated> bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity); wall pieces have their back at +Y. Object names are material roles:
Body (the main material), Accent… / Trim… (a part of another real material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces), Eye… (a screen). Moving parts (Items.Storage): BodyDoor{n} / BodyDrawer{n}, and
what rides on them ends in Door{n} / Drawer{n}. Loose<Item>{n}: something that looks like an item (keyboard, mouse, a
binder) — a spot where a real one may lie (Items.PropSpots).
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import keyboard  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital import hollow_box  # noqa: E402
from hospital_lab import pull  # noqa: E402
from hospital_pharmacy import bullnose_top  # noqa: E402
from hospital_ward import export  # noqa: E402
from office_seating import castor  # noqa: E402
from rooms2_work import prism, revolve, rod, rounded_rect  # noqa: E402

DEG = math.pi / 180


def parts(*names):
    return {k: [] for k in names}


def add(P, name, *bms):
    P.setdefault(name, []).extend(bms)


def bar(p0, p1, w, h, r=0.006, seg=2):
    """A flat bar (an arm of a monitor mount) w wide and h tall between two points at the same height."""
    d = Vector(p1) - Vector(p0)
    mid = (Vector(p0) + Vector(p1)) / 2
    return s.rbox((d.length, w, h), tuple(mid), r=r, seg=seg, rot=(0, 0, math.atan2(d.y, d.x)))


def coil(path, radius, wire, pitch=0.007, per_turn=6):
    """A coiled cord (a telephone's) along a polyline: a helix of `radius` round the path, one turn every `pitch` m."""
    pts = [Vector(p) for p in path]
    out, acc = [], 0.0
    for a, b in zip(pts, pts[1:]):
        t = (b - a).normalized()
        n = t.cross(Vector((0, 0, 1)))
        if n.length < 1e-4:
            n = t.cross(Vector((1, 0, 0)))
        n.normalize()
        m = t.cross(n)
        seg_len = (b - a).length
        steps = max(1, int(seg_len / pitch * per_turn))
        for k in range(steps):
            u = k / steps
            th = 2 * math.pi * (acc + u * seg_len) / pitch
            c = a + (b - a) * u
            out.append(tuple(c + radius * (math.cos(th) * n + math.sin(th) * m)))
        acc += seg_len
    out.append(tuple(pts[-1]))
    return s.tube(out, wire, res=0, smooth=False)


# --------------------------------------------------------------------------- the ICU room's wall counter

def model_icu_wall_counter():
    """ICU room wall counter 2.40 x 0.62, its back on the wall (+Y): base cabinets under a white solid-surface top at
    0.92, a white tiled backsplash, dark wood-veneer wall cabinets 0.35 deep from 1.45 to 2.20.

    The real thing (a patient room's casework): base cabinets of dark wood-veneer slab fronts with 3 mm shadow gaps — a
    bank of four drawers (left), a single door, a pair of doors under the sink, a narrow door (right) — on a dark plinth
    recessed 6 cm, long steel bar pulls; a 30 mm white solid-surface top with a rounded front, a coved 10 cm upstand
    at the wall and an under-mounted steel bowl in it; a tall gooseneck tap with wrist-blade levers; above, white
    subway tile to the wall cabinets (its tiles are the finish's: surface tile_subway); the wall cabinets four veneer
    doors with vertical pulls at their lower meeting corners and a light strip under their front edge; a dark smoke
    paper towel dispenser (a towel hanging from its slot) and a white soap dispenser on the tiles either side of the tap.
    The drawers and doors open (Items.Storage) over hollow carcasses: BodyDrawer{n} with their trays, the doors named
    with their hinge side (BodyDoorL{n} / BodyDoorR{n}: the pulls decide it, not the rule of pairs), a shelf behind
    each single door; a pull rides on its part (AccentHandleDrawer{n} / AccentHandleDoor{n}).

    What reads at 3-5 m: the dark wood blocks top and bottom with the bright white top between, the pale tile band,
    the dark dispenser, the tap's arch, the bright pulls on the dark fronts and the shadow line of the plinth.

    Loot: the top at z 0.92, clear for x -1.15..-0.05, y -0.29..0.20 (the sink's hole is x 0.06..0.54)."""
    P = parts("Body", "TrimTop", "AccentTile", "AccentKick", "AccentHandle", "AccentSink", "TrimTap", "AccentLight",
              "AccentDispenser", "AccentSoap", "AccentPaper")
    top, yb = 0.92, 0.31
    sx_, sy_ = 0.3, -0.03                                   # the sink's middle
    # ---- the top: a 30 mm slab with a rounded front, the sink's hole cut in it (its edge eased), the coved upstand
    slab = bullnose_top(-0.31, yb, top - 0.03, top, -1.2, 1.2, front=-1)
    slab = s.boolean(slab, s.rbox((0.48, 0.36, 0.1), (sx_, sy_, top - 0.015), r=0.03, seg=3, vertical_only=True),
                     "DIFFERENCE")
    s.bevel_edges(slab, 0.002, 1, angle=50)
    add(P, "TrimTop", slab, s.rbox((2.4, 0.015, 0.1), (0, yb - 0.0075, top + 0.045), r=0.004, seg=2))
    # ---- the tiles from the upstand to the wall cabinets (8 mm on the wall)
    add(P, "AccentTile", s.rbox((2.398, 0.008, 1.455 - 1.008), (0, yb - 0.004, (1.008 + 1.455) / 2), r=0.001, seg=1))
    # ---- base cabinets: the hollow carcass (no top board of its own: the slab is its top, the bowl hangs in), the
    # compartments parted at x -0.6, 0 and 0.6 (the drawers', the single door's, the sink's, the narrow door's), a shelf
    # behind each single door; the plinth
    add(P, "Body", *s.cupboard(-1.19, 1.19, -0.265, 0.30, 0.1, top - 0.026, t=0.018, top=False, dividers=(-0.6, 0.0, 0.6),
                               r=0.003))
    for x0, x1 in ((-0.591, -0.009), (0.609, 1.172)):
        add(P, "Body", s.rbox((x1 - x0 + 0.008, 0.52, 0.018), ((x0 + x1) / 2, 0.025, 0.5), r=0.002, seg=1))
    add(P, "AccentKick", s.rbox((2.34, 0.5, 0.104), (0, 0.03, 0.052), r=0.003, seg=1))
    yf, zb, zt = -0.285, 0.104, top - 0.036                  # the fronts' faces, bottom and top (a shadow under the top)
    fronts = []
    z = zt                                                   # the drawer bank, x -1.19..-0.60, shallow drawers on top
    for h in (0.14, 0.17, 0.2, None):
        h = h or (z - zb)
        fronts.append(((-1.188, -0.6015), (z - h, z), "drawer", 0))
        z -= h + 0.003
    fronts += [((-0.5985, -0.0015), (zb, zt), "door", 1),    # 600 modules: a single door, its pull at its right edge,
               ((0.0015, 0.2985), (zb, zt), "door", 1),      # the pair under the sink (pulls at the meeting edges),
               ((0.3015, 0.5985), (zb, zt), "door", -1),
               ((0.6015, 1.188), (zb, zt), "door", -1)]      # a single door, its pull at its left edge
    n = 0
    for (x0, x1), (z0, z1), kind, side in fronts:
        front = s.rbox((x1 - x0, 0.022, z1 - z0), ((x0 + x1) / 2, yf + 0.011, (z0 + z1) / 2), r=0.003, seg=2)
        if kind == "drawer":
            P[f"BodyDrawer{n}"] = [front] + s.tray(x0 + 0.02, x1 - 0.02, yf + 0.024, 0.27, z0 + 0.012, z1 - z0 - 0.03,
                                                   t=0.01, r=0.0)
            P[f"AccentHandleDrawer{n}"] = pull((x0 + x1) / 2, z1 - 0.05, yf, out=-1, length=0.22, r=0.006, stand=0.019)
        else:                                                # (the pull at +X: hinged at -X, the model's right in Unity)
            px = x1 - 0.045 if side > 0 else x0 + 0.045
            hinge = "R" if side > 0 else "L"
            P[f"BodyDoor{hinge}{n}"] = [front]
            P[f"AccentHandleDoor{n}"] = pull(px, z1 - 0.12, yf, out=-1, length=0.16, vertical=True, r=0.006, stand=0.019)
        n += 1
    # ---- the sink: an under-mounted steel bowl (its rim 3 mm up into the slab, the slab's lip 5 mm over it), a drain
    bz0 = top - 0.027 - 0.18
    add(P, "AccentSink", hollow_box((0.52, 0.40, 0.18), (sx_, sy_, bz0 + 0.09), 0.015, r=0.02))
    add(P, "TrimTap", s.rcyl(0.032, 0.006, (sx_, sy_ + 0.04, bz0 + 0.017), seg=16, r=0.002, bevel_seg=1))
    # ---- the tap: a deck flange, a column, a tall gooseneck over the bowl, two wrist-blade levers
    ty = 0.215
    add(P, "TrimTap", s.rcyl(0.03, 0.014, (sx_, ty, top + 0.005), seg=16, r=0.004, bevel_seg=1),
        s.rcyl(0.016, 0.16, (sx_, ty, top + 0.08), seg=16, r=0.003, bevel_seg=1),
        s.tube([(sx_, ty, top + 0.15), (sx_, ty, top + 0.3), (sx_, ty - 0.07, top + 0.37), (sx_, ty - 0.16, top + 0.33),
                (sx_, ty - 0.19, top + 0.24)], 0.011, res=1, segments_per=6),
        s.rcyl(0.013, 0.02, (sx_, ty - 0.19, top + 0.236), seg=12, r=0.003, bevel_seg=1))
    for sx in (-1, 1):
        add(P, "TrimTap", s.rcyl(0.014, 0.05, (sx_ + sx * 0.03, ty, top + 0.06), axis="X", seg=12, r=0.003, bevel_seg=1),
            s.rbox((0.12, 0.016, 0.006), (sx_ + sx * 0.11, ty - 0.01, top + 0.075), r=0.003, seg=1,
                   rot=(0, sx * 12 * DEG, sx * 8 * DEG)))
    # ---- the wall cabinets: a hollow carcass of two compartments with a shelf, four doors (two pairs opening from the
    # middle), pulls at the pairs' lower meeting corners, the light strip
    u0, u1, uyf = 1.45, 2.2, -0.04
    add(P, "Body", *s.cupboard(-1.19, 1.19, uyf + 0.022, yb, u0, u1, t=0.018, dividers=(0.0,), shelves=(1.83,), r=0.003))
    dw = (2.376 - 3 * 0.003) / 4
    for k in range(4):
        x0 = -1.188 + k * (dw + 0.003)
        px = x0 + dw - 0.045 if k % 2 == 0 else x0 + 0.045
        hinge = "R" if k % 2 == 0 else "L"
        P[f"BodyDoor{hinge}{n}"] = [s.rbox((dw, 0.022, u1 - u0 - 0.006), (x0 + dw / 2, uyf + 0.011, (u0 + u1) / 2), r=0.003, seg=2)]
        P[f"AccentHandleDoor{n}"] = pull(px, u0 + 0.12, uyf, out=-1, length=0.16, vertical=True, r=0.006, stand=0.026)
        n += 1
    add(P, "AccentLight", s.rbox((2.2, 0.03, 0.014), (0, uyf + 0.06, u0 - 0.005), r=0.004, seg=1))
    # ---- the paper towel dispenser (dark smoke), a towel from its slot; the soap dispenser (white, a dark window)
    tx = -0.13
    add(P, "AccentDispenser", s.rbox((0.26, 0.1, 0.3), (tx, yb - 0.008 - 0.05 + 0.002, 1.25), r=0.028, seg=3),
        s.rbox((0.1, 0.012, 0.075), (0.68, yb - 0.008 - 0.104, 1.24), r=0.004, seg=1))
    add(P, "AccentPaper", s.rbox((0.2, 0.003, 0.07), (tx, yb - 0.055, 1.082), r=0.001, seg=1, rot=(-10 * DEG, 0, 0)))
    add(P, "AccentSoap", s.rbox((0.11, 0.1, 0.21), (0.68, yb - 0.008 - 0.05 + 0.002, 1.215), r=0.025, seg=3),
        s.rbox((0.06, 0.03, 0.022), (0.68, yb - 0.008 - 0.095, 1.112), r=0.006, seg=1))
    # baked: the dispenser's lock and push panel, the wall cabinets' and base doors' hinge cups are inside: none
    extra = [shapebake.plate((0.16, 0.1), (tx, yb - 0.106, 1.29), "-Y", r=0.015, proud=0.0008),
             shapebake.plate((0.03, 0.012), (tx, yb - 0.106, 1.365), "-Y", r=0.004, proud=0.0008)]
    shapebake.detail("icu_wall_counter", extra, waves=0.0, wavy=("Body",))
    return export("icu_wall_counter", P)


# --------------------------------------------------------------------------- the glass partition

def model_glass_partition():
    """Floor-to-ceiling glass partition panel 3.00 x 0.06 x 2.75 (the room's height: its top on the ceiling), the
    middle of it on the origin.

    The real thing (an ICU bay's glazed screen): thin black anodised aluminium — a post 50 mm wide at each end, a floor
    channel and a ceiling channel 70 / 50 mm tall and 60 mm deep (a little proud of the posts: the channels read as
    their own extrusions), a mullion 40 mm in the middle — holding two 10 mm toughened glass panes 1.45 m wide, the
    glass running 4 mm into every member.

    What reads at 3-5 m: the thin black lines drawing the panes against the room behind, the dark floor channel.
    The glass is its own part, AccentGlass (the game puts it on a see-through layer with a glass material)."""
    P = parts("Body", "AccentGlass")
    H, L = 2.75, 3.0
    for sx in (-1, 1):
        add(P, "Body", s.rbox((0.05, 0.05, H), (sx * (L / 2 - 0.025), 0, H / 2), r=0.003, seg=2))
    add(P, "Body", s.rbox((L - 0.092, 0.06, 0.068), (0, 0, 0.002 + 0.034), r=0.003, seg=2),        # the floor channel
        s.rbox((L - 0.092, 0.06, 0.05), (0, 0, H - 0.002 - 0.025), r=0.003, seg=2),               # the ceiling channel
        s.rbox((0.04, 0.045, H - 0.12 + 0.008), (0, 0, (0.07 + H - 0.052) / 2), r=0.003, seg=2))   # the mullion
    for sx in (-1, 1):
        x0, x1 = sorted((sx * 0.016, sx * (L / 2 - 0.046)))
        add(P, "AccentGlass", s.rbox((x1 - x0, 0.01, H - 0.052 - 0.07 + 0.008), ((x0 + x1) / 2, 0, (0.066 + H - 0.048) / 2),
                                     r=0.001, seg=1))
        # glazing beads round the pane's opening on both faces (a step in the frame's profile that catches the light)
        ax0, ax1, az0, az1 = sorted((sx * 0.02, sx * (L / 2 - 0.05)))[0], sorted((sx * 0.02, sx * (L / 2 - 0.05)))[1], 0.07, H - 0.052
        for fy in (-1, 1):
            yc = fy * 0.0085
            add(P, "Body", s.rbox((ax1 - ax0 + 0.004, 0.009, 0.014), ((ax0 + ax1) / 2, yc, az0 + 0.005), r=0.002, seg=1),
                s.rbox((ax1 - ax0 + 0.004, 0.009, 0.014), ((ax0 + ax1) / 2, yc, az1 - 0.005), r=0.002, seg=1),
                s.rbox((0.014, 0.0088, az1 - az0 - 0.02), (ax0 + 0.005, yc, (az0 + az1) / 2), r=0.002, seg=1),
                s.rbox((0.014, 0.0088, az1 - az0 - 0.02), (ax1 - 0.005, yc, (az0 + az1) / 2), r=0.002, seg=1))
    shapebake.detail("glass_partition", [], waves=0.0, wavy=())
    return export("glass_partition", P)


# --------------------------------------------------------------------------- the louvred cupboard

def louvred_door(xc, w, y_face, z0, z1, mid=(1.0, 1.1), t=0.036, pitch=0.034):
    """A painted louvred door w wide, t thick (its face at y_face, looking -Y), z0..z1: two stiles 70 mm, a top rail,
    a deep bottom rail and a lock rail, and between them slats 36 mm wide tilted 45° (their front edge low: one
    cannot see in from standing), each 4 mm into the stiles."""
    yc = y_face + t / 2
    sw = 0.07
    out = [s.rbox((sw, t, z1 - z0), (xc + k * (w / 2 - sw / 2), yc, (z0 + z1) / 2), r=0.004, seg=1) for k in (-1, 1)]
    rails = [(z1 - 0.09, z1), mid, (z0, z0 + 0.14)]
    for a, b in rails:                                      # (2 mm shy of the stiles' faces: no faces in one plane)
        out.append(s.rbox((w - 2 * sw + 0.008, t - 0.004, b - a), (xc, yc, (a + b) / 2), r=0.003, seg=1))
    ln = w - 2 * sw + 0.008
    for a, b in ((z0 + 0.14, mid[0]), (mid[1], z1 - 0.09)):
        n = int(round((b - a) / pitch))
        off = (b - a - n * pitch) / 2
        for k in range(n):
            z = a + off + pitch * (k + 0.5)
            out.append(s.rbox((ln, 0.042, 0.007), (xc, yc, z), r=0.0, rot=(45 * DEG, 0, 0)))
    return out


def model_louvred_cupboard():
    """Tall white storage cupboard 1.20 x 0.60 x 2.20 with two louvred doors, its back on the wall (+Y).

    The real thing (a ward's linen / supply cupboard, as along the wall of the bay ward): a white melamine carcass on
    a dark plinth recessed 2 cm, one compartment with three shelves (none under 0.9: what is stored stands on the
    floor of it — Items.StorageMath.LootPose), two full-height painted louvred doors that open from the middle, each
    hinged at its outer side (BodyDoor0 at -X, BodyDoor1 at +X; hinge knuckles on the carcass's sides), a bar pull on
    each door's stile at the meeting edge (AccentHandleDoor0/1). Inside: stacks of folded linen (white sheets, pale
    blue gowns) on the two lower shelves, boxes of supplies on the top one.

    What reads at 3-5 m: the tall white block ribbed all over with louvres catching the lamp along their lips, the
    vertical dark line of the doors' meeting, the two bright pulls by it, the lock rail across at hand height, the
    shadow of the plinth.

    Store: one compartment x -0.581..0.581, y -0.242..0.286, its floor at z 0.099 and the lowest shelf over it at 0.95
    (shelves 0.95 / 1.40 / 1.82, 19 mm)."""
    rng = random.Random(5)
    P = parts("Body", "BodyDoor0", "BodyDoor1", "AccentHandleDoor0", "AccentHandleDoor1", "AccentKick", "AccentLinen",
              "AccentLinenBlue", "AccentBox")
    W, H = 1.2, 2.2
    front, door_face, base = -0.245, -0.28, 0.1
    add(P, "Body", *s.cupboard(-W / 2, W / 2, front, 0.3, base - 0.02, H, t=0.019, shelves=(0.95, 1.4, 1.82), r=0.003))
    # hinge knuckles on the outer sides, just past the doors' outer edges
    for sx in (-1, 1):
        for z in (0.36, 1.94):
            add(P, "Body", s.rcyl(0.006, 0.07, (sx * 0.5935, front - 0.012, z), seg=8, r=0.002, bevel_seg=1))
    add(P, "AccentKick", s.rbox((W - 0.04, 0.5, base - 0.02 + 0.004), (0, 0.025, (base - 0.016) / 2), r=0.004, seg=1))
    dw = 0.583
    for i, sx in enumerate((-1, 1)):
        xc = sx * (0.002 + dw / 2)
        add(P, f"BodyDoor{i}", *louvred_door(xc, dw, door_face, base + 0.002, H - 0.006, mid=(1.02, 1.12)))
        hx = xc - sx * (dw / 2 - 0.035)                       # at the meeting edge, on the stile
        add(P, f"AccentHandleDoor{i}", *pull(hx, 1.08, door_face, out=-1, length=0.24, vertical=True, r=0.0065, stand=0.016))
    # ---- inside: folded linen on the two lower shelves (white sheets, pale blue gowns), boxes on the top one
    for zs, xs in ((0.95 + 0.0095, (-0.37, 0.0, 0.37)), (1.4 + 0.0095, (-0.3, 0.12))):
        for x in xs:
            blue = rng.random() < 0.4
            n = rng.randint(3, 4)
            z = zs - 0.001
            for k in range(n):
                h = rng.uniform(0.035, 0.05)
                add(P, "AccentLinenBlue" if blue else "AccentLinen",
                    s.rbox((0.32 + rng.uniform(-0.01, 0.01), 0.28, h), (x + rng.uniform(-0.008, 0.008),
                           0.02 + rng.uniform(-0.01, 0.01), z + h / 2), r=0.012, seg=1, rot=(0, 0, rng.uniform(-0.03, 0.03))))
                z += h - 0.002
    zs = 1.82 + 0.0095
    for x, w, h in ((-0.33, 0.4, 0.22), (0.12, 0.34, 0.16), (0.42, 0.22, 0.26)):
        add(P, "AccentBox", s.rbox((w, 0.32, h), (x, 0.04, zs - 0.001 + h / 2), r=0.004, seg=1))
    shapebake.detail("louvred_cupboard", [], waves=0.0, wavy=("Body",))
    return export("louvred_cupboard", P)


# --------------------------------------------------------------------------- the nurse's workstation

def monitor(P, x, y, zc, w, h, screen="EyeScreen", case="AccentMonitor"):
    """A flat monitor (its glass looking -Y at y): a thin case with a deeper chin, a hump on its back, the screen a thin
    slab 1 mm proud of the bezel. Returns the y of its back (the mount)."""
    d = 0.04
    add(P, case, s.rbox((w, d, h), (x, y + d / 2, zc), r=0.007, seg=2),
        s.rbox((w * 0.55, 0.04, h * 0.6), (x, y + d + 0.012, zc - h * 0.05), r=0.016, seg=1))
    chin = 0.026
    add(P, screen, s.rbox((w - 0.024, 0.004, h - 0.012 - chin), (x, y - 0.001, zc + (chin - 0.012) / 2), r=0.0008, seg=1))
    return y + d + 0.032


def model_advanced_pc():
    """The nurse's workstation 1.50 x 0.70, top at 0.90 (counter height), its back on the wall (+Y); the nurse sits
    (on the tall stool) at -Y.

    The real thing (an ICU charting station between two glass rooms): a 25 mm board under a light worn wood-look
    laminate with a dark 3 mm PVC edge all round, on a grey steel frame (four square legs on glides, aprons, a back
    rail); under its right side a grey steel 3-drawer pedestal (a pencil drawer, a drawer, a file drawer — they open:
    BodyDrawer0 file, 1 middle, 2 top, the pulls AccentHandleDrawer{n}, the lock TrimLockDrawer2); a PC tower under
    the left end. On the desk: a monitor pole in a grommet at the back with two articulated arms holding two patient
    monitors one over the other, a third monitor on its own stand to the left (EyeScreen: the three screens), the
    keyboard and mouse (spots: LooseGamekeyboard0, LooseMouse0), a desk phone with its coiled cord, a few papers, a
    binder standing at the back left (LooseBook0), a wipes tub, cables from the screens down through the grommet.

    What reads at 3-5 m: the two dark screens stacked on the pole over the bright desk top with its dark edge, the
    third screen beside them, the grey pedestal under the right with its three drawer lines, the dark tower under the
    left, the thin legs.

    Loot: the top at z 0.90, clear for x -0.73..-0.42, y -0.33..-0.05 (front left; the phone starts at x -0.40)."""
    rng = random.Random(11)
    P = parts("Body", "TrimTop", "AccentEdge", "AccentFoot", "AccentKick", "AccentCase", "TrimPole", "AccentMonitor",
              "EyeScreen", "AccentPhone", "AccentPaper", "AccentTub", "AccentLid", "AccentCable",
              "BodyDrawer0", "BodyDrawer1", "BodyDrawer2", "AccentHandleDrawer0", "AccentHandleDrawer1",
              "AccentHandleDrawer2", "TrimLockDrawer2")
    top = 0.9
    # ---- the top: the dark edge band (the board), the laminate skin over it (its top at 0.90)
    add(P, "AccentEdge", s.rbox((1.5, 0.7, 0.0255), (0, 0, top - 0.028 + 0.01275), r=0.004, seg=2))
    add(P, "TrimTop", s.rbox((1.494, 0.694, 0.004), (0, 0, top - 0.002), r=0.0012, seg=1))
    under = top - 0.028
    # ---- the frame: four square legs on glides, side aprons, a back rail
    for sx in (-1, 1):
        for sy in (-1, 1):
            add(P, "Body", s.rbox((0.05, 0.05, under - 0.012 + 0.004), (sx * 0.71, sy * 0.31, (0.012 + under + 0.004) / 2),
                                  r=0.004, seg=2))
            add(P, "AccentFoot", s.rcyl(0.016, 0.016, (sx * 0.71, sy * 0.31, 0.008), seg=8, r=0.003, bevel_seg=1))
        add(P, "Body", s.rbox((0.03, 0.58, 0.06), (sx * 0.71, 0, under - 0.03 + 0.003), r=0.003, seg=1))
    add(P, "Body", s.rbox((1.38, 0.03, 0.08), (0, 0.31, under - 0.04 + 0.003), r=0.003, seg=1),
        s.rbox((1.38, 0.025, 0.03), (0, 0.31, 0.16), r=0.003, seg=1),                      # the low back stretcher
        s.rbox((1.38, 0.025, 0.06), (0, -0.31, under - 0.03 + 0.003), r=0.003, seg=1))     # the front apron
    # ---- the pedestal under the right side: a hollow carcass, three drawers that open, a recessed plinth
    px0, px1, pyf, pyb, ptop = 0.23, 0.67, -0.28, 0.26, 0.68
    add(P, "Body", *s.cupboard(px0, px1, pyf, pyb, 0.04, ptop, t=0.014, r=0.002))
    add(P, "AccentKick", s.rbox((px1 - px0 - 0.04, pyb - pyf - 0.06, 0.044), ((px0 + px1) / 2, (pyf + pyb) / 2 + 0.02, 0.022),
                                r=0.003, seg=1))
    xc = (px0 + px1) / 2
    for n, (z0, z1, depth) in enumerate(((0.043, 0.384, 0.27), (0.388, 0.553, 0.12), (0.557, ptop - 0.003, 0.08))):
        front = s.rbox((px1 - px0 - 0.004, 0.019, z1 - z0), (xc, pyf - 0.0085, (z0 + z1) / 2), r=0.003, seg=2)
        box = s.tray(px0 + 0.02, px1 - 0.02, pyf + 0.001, pyb - 0.03, z0 + 0.016, depth, t=0.01, r=0.0)
        add(P, f"BodyDrawer{n}", front, *box)
        add(P, f"AccentHandleDrawer{n}", *pull(xc, z1 - 0.035, pyf - 0.018, out=-1, length=0.14, r=0.0055, stand=0.022))
    add(P, "TrimLockDrawer2", s.rcyl(0.009, 0.01, (px1 - 0.045, pyf - 0.02, ptop - 0.03), axis="Y", seg=12, r=0.002,
                                     bevel_seg=1))
    # ---- the PC tower under the left end, on its little feet
    tx, ty = -0.58, 0.04
    add(P, "AccentCase", s.rbox((0.19, 0.42, 0.42), (tx, ty, 0.012 + 0.21), r=0.008, seg=2))
    for sx in (-1, 1):
        for sy in (-1, 1):
            add(P, "AccentFoot", s.rbox((0.03, 0.05, 0.014), (tx + sx * 0.07, ty + sy * 0.17, 0.008), r=0.004, seg=1))
    case_extra = [shapebake.plate((0.15, 0.2), (tx, ty - 0.21, 0.3), "-Y", r=0.01, proud=0.0008),     # the front's mesh panel
                  shapebake.plate((0.15, 0.04), (tx, ty - 0.21, 0.44), "-Y", r=0.006, proud=0.0008)]   # its button strip
    case_extra += shapebake.rivets([(tx, ty - 0.21, 0.4)], "-Y", r=0.007, h=0.0015)
    # ---- the pole in a grommet at the back, two articulated arms, two monitors stacked
    plx, ply = -0.02, 0.275
    add(P, "TrimPole", s.rcyl(0.032, 0.012, (plx, ply, top + 0.005), seg=20, r=0.003, bevel_seg=1),
        s.rcyl(0.017, 0.9, (plx, ply, top + 0.45), seg=16, r=0.002, bevel_seg=1),
        s.rcyl(0.019, 0.02, (plx, ply, top + 0.9), seg=16, r=0.006, bevel_seg=1))
    mx, my = 0.28, 0.125
    for zc, h in ((1.17, 0.33), (1.53, 0.33)):
        back = monitor(P, mx, my, zc, 0.54, h)
        elbow = (0.12, 0.315)
        za = zc - 0.02
        add(P, "AccentMonitor", s.rcyl(0.028, 0.06, (plx, ply, za), seg=12, r=0.004, bevel_seg=1),          # the collar
            bar((plx, ply, za), (elbow[0], elbow[1], za), 0.04, 0.03, seg=1),
            s.rcyl(0.022, 0.05, (elbow[0], elbow[1], za), seg=12, r=0.004, bevel_seg=1),                  # the elbow
            bar((elbow[0], elbow[1], za + 0.012), (mx, back + 0.012, za + 0.012), 0.036, 0.026, seg=1),
            s.rcyl(0.02, 0.05, (mx, back + 0.012, za + 0.012), seg=12, r=0.004, bevel_seg=1),             # the swivel
            s.rbox((0.09, back - my - 0.036 + 0.006, 0.09), (mx, (back + my + 0.036) / 2 + 0.006, zc), r=0.008, seg=1))  # the tilt head
    # ---- the third monitor on its own stand, to the left
    m3x, m3y, m3z = -0.38, 0.11, 1.13
    monitor(P, m3x, m3y, m3z, 0.5, 0.31)
    add(P, "AccentMonitor", s.rbox((0.06, 0.03, m3z - top), (m3x, m3y + 0.075, top + (m3z - top) / 2 + 0.004), r=0.008, seg=2),
        s.rbox((0.22, 0.17, 0.012), (m3x, m3y + 0.07, top + 0.0045), r=0.006, seg=2))
    # ---- cables from the screens' backs down into the grommet and under the desk to the tower
    # (they hang down the back, behind the back rail, out of sight of the sitter's knees)
    for k, (cx, cz) in enumerate(((mx - 0.05, 1.08), (mx + 0.04, 1.42), (m3x + 0.03, 1.02))):
        add(P, "AccentCable", s.tube([(cx, my + 0.07, cz), (cx - 0.03, 0.235, cz - 0.1),
                                      (plx + 0.03 - 0.02 * k, ply + 0.01, top + 0.06), (plx + 0.012 - 0.012 * k, ply + 0.02, top - 0.03),
                                      (plx - 0.06 * k, 0.305, 0.62), (tx + 0.06 - 0.025 * k, 0.29, 0.5),
                                      (tx + 0.045 - 0.025 * k, ty + 0.17, 0.425)], 0.004, res=0, segments_per=4))
    # ---- the keyboard and mouse (spots), the phone, papers, the wipes tub, the binder (a spot)
    keyboard.add("LooseGamekeyboard0", (0.25, -0.17, top), yaw=0.0, light=False, mouse=0.0)
    add(P, "LooseMouse0", s.loft([(0.0, 0.029, 0.054, 2.6), (0.012, 0.031, 0.056, 2.5), (0.026, 0.027, 0.047, 2.3, 0, 0.004),
                                  (0.034, 0.016, 0.03, 2.2, 0, 0.008), (0.0365, 0.0, 0.0, 2, 0, 0.01)], seg=20,
                                 loc=(0.535, -0.2, top - 0.001)))
    # the phone: a sloped base with its keypad, the handset in the cradle on its left, a coiled cord to the side
    phx, phy, yaw = -0.27, -0.12, 12 * DEG

    def turned(bm):
        return s.place(bm, (phx, phy, 0), (0, 0, yaw))
    # the base in side view: low at the front, rising over the keypad to a flat back (its sides along X)
    base = prism([(-0.105, 0.0), (0.105, 0.0), (0.105, 0.072), (0.045, 0.075), (-0.105, 0.032)], "X", -0.1, 0.1,
                 bevel=0.006, seg=1)
    add(P, "AccentPhone", turned(s.place(base, (0, 0, top - 0.001))),
        turned(s.rbox((0.05, 0.22, 0.032), (-0.06, 0.0, top + 0.088), r=0.014, seg=2)),           # the handset
        turned(s.rbox((0.054, 0.065, 0.036), (-0.06, -0.08, top + 0.074), r=0.014, seg=2)),       # its mouth / ear ends
        turned(s.rbox((0.054, 0.065, 0.036), (-0.06, 0.08, top + 0.078), r=0.014, seg=2)))
    def at(lx, ly, z):                                                                              # the phone's frame → world
        return (phx + lx * math.cos(yaw) - ly * math.sin(yaw), phy + lx * math.sin(yaw) + ly * math.cos(yaw), z)
    # the coiled cord: out of the handset's lower end, a loop on the desk in front, into the base's side
    add(P, "AccentPhone", coil([at(-0.085, -0.12, top + 0.045), at(-0.1, -0.15, top + 0.008), at(-0.02, -0.19, top + 0.008),
                                at(0.08, -0.16, top + 0.008), at(0.11, -0.05, top + 0.012), at(0.098, 0.0, top + 0.02)],
                               0.006, 0.0018, pitch=0.012, per_turn=3))
    # the keypad's keys: a low raised block on the base's slope (Accent), the keys themselves baked
    slope = math.atan2(0.075 - 0.032, 0.15)
    add(P, "AccentPhone", turned(s.rbox((0.09, 0.1, 0.008), (0.035, -0.03, top - 0.001 + 0.0535 + 0.002), r=0.003, seg=1,
                                        rot=(slope, 0, 0))))
    phone_extra = []
    # papers: three sheets, each turned off the one under it
    for k in range(3):
        add(P, "AccentPaper", s.rbox((0.21, 0.297, 0.0012), (0.615 + rng.uniform(-0.012, 0.012), 0.0 + rng.uniform(-0.01, 0.01),
                                                             top + 0.0003 + k * 0.0016), r=0.0, rot=(0, 0, rng.uniform(-0.25, 0.1))))
    # the wipes tub: a white canister with a dark lid
    add(P, "AccentTub", s.rcyl(0.052, 0.15, (0.665, 0.25, top + 0.075 - 0.001), seg=16, r=0.004, bevel_seg=1))
    add(P, "AccentLid", s.rcyl(0.055, 0.025, (0.665, 0.25, top + 0.16), seg=16, r=0.006, bevel_seg=1))
    # the binder standing at the back left, its spine to -X
    add(P, "LooseBook0", s.rbox((0.06, 0.29, 0.32), (-0.7, 0.19, top + 0.16 - 0.001), r=0.006, seg=2))
    shapebake.detail("advanced_pc", case_extra + phone_extra, waves=0.0, wavy=("Body",))
    return export("advanced_pc", P)


# --------------------------------------------------------------------------- the tall task stool

def model_tall_stool():
    """Tall black task stool 0.60 x 0.60, the seat at 0.68 (counter height), a small backrest to 1.06; the sitter
    faces -Y.

    The real thing (a lab / nurse-station draughtsman's chair): a black nylon five-star base 0.52 across on twin-wheel
    castors, a tall gas-lift column in a black shroud with a chrome piston showing over it, a chrome foot ring 0.40
    across at 0.40 on a clamp collar with three spokes, a steel tilt mechanism with its lever under a black padded
    seat (a moulded foam cushion with a waterfall front on a plastic pan), a flat steel bar curving up behind it to a
    small padded backrest.

    What reads at 3-5 m: the bright ring floating at shin height round the dark column, the star and its castors on
    the floor, the thick black seat high up and the little back over it."""
    P = parts("Body", "AccentCushion", "TrimChrome", "AccentCastor")
    # ---- base: a hub, five arms sloping down to the castors' sockets
    add(P, "Body", s.rcyl(0.048, 0.075, (0, 0, 0.125), seg=16, r=0.01, bevel_seg=1, radius2=0.04))
    r_tip = 0.255
    for k in range(5):
        a = -math.pi / 2 + k * 2 * math.pi / 5
        arm = s.loft([(0.0, 0.03, 0.026, 3), (0.13, 0.024, 0.022, 3), (r_tip, 0.017, 0.017, 3)], seg=12, axis="X")
        s.place(arm, (0, 0, 0), (0, 0, 0))
        arm = s.place(arm, rot=(0, 6 * DEG, 0))
        arm = s.place(arm, (0, 0, 0.115), (0, 0, a))
        add(P, "Body", arm, s.rcyl(0.018, 0.04, (r_tip * math.cos(a), r_tip * math.sin(a), 0.082), seg=8, r=0.006,
                                   bevel_seg=1))
        add(P, "AccentCastor", *castor(a, r_tip))
    # ---- the column: shroud, chrome piston, the mechanism and its lever
    add(P, "Body", s.lathe([(0.032, 0.14), (0.032, 0.36), (0.029, 0.365), (0.029, 0.44), (0.02, 0.445)], seg=16))
    add(P, "TrimChrome", s.rcyl(0.0145, 0.15, (0, 0, 0.505), seg=16, r=0.002, bevel_seg=1))
    add(P, "Body", s.rbox((0.2, 0.22, 0.05), (0, 0.01, 0.585), r=0.01, seg=2),
        s.rbox((0.09, 0.012, 0.012), (0.13, -0.04, 0.582), r=0.004, seg=1),
        s.rbox((0.045, 0.03, 0.008), (0.185, -0.04, 0.579), r=0.003, seg=1, rot=(0, -12 * DEG, 0)))
    # ---- the foot ring: a chrome tube ring on three spokes from a clamp collar on the shroud
    zr = 0.40
    add(P, "TrimChrome", revolve(rounded_rect(0.2 - 0.011, 0.2 + 0.011, zr - 0.011, zr + 0.011, 0.0105, n=1), seg=32))
    add(P, "Body", s.rcyl(0.042, 0.04, (0, 0, zr), seg=12, r=0.008, bevel_seg=1))
    for k in range(3):
        a = math.pi / 2 + k * 2 * math.pi / 3
        add(P, "TrimChrome", rod((0.035 * math.cos(a), 0.035 * math.sin(a), zr), (0.196 * math.cos(a), 0.196 * math.sin(a), zr),
                                 0.008, seg=6))
    # ---- the seat: the pan, the cushion (dished a little, a waterfall front)
    add(P, "Body", s.loft([(0.6, 0.19, 0.18, 3.2), (0.625, 0.198, 0.188, 3.2)], seg=32, loc=(0, -0.005, 0)))   # the pan (into the cushion)
    add(P, "AccentCushion", s.loft([(0.612, 0.2, 0.19, 3.2), (0.632, 0.216, 0.206, 3.4), (0.668, 0.22, 0.21, 3.4),
                                    (0.684, 0.205, 0.196, 3.2), (0.688, 0.17, 0.165, 3.0)], seg=32, loc=(0, -0.005, 0)))
    # ---- the back: a flat steel bar from the mechanism back and up, a small padded back on a shell
    bar_pts = [(0, 0.08, 0.587), (0, 0.19, 0.582), (0, 0.235, 0.63), (0, 0.25, 0.78), (0, 0.255, 0.9)]
    add(P, "Body", s.tube(bar_pts, 0.017, res=1, segments_per=3))
    tilt = (-8 * DEG, 0, 0)
    add(P, "Body", s.rbox((0.3, 0.025, 0.2), (0, 0.262, 0.94), r=0.01, seg=2, rot=tilt))
    add(P, "AccentCushion", s.rbox((0.32, 0.055, 0.22), (0, 0.233, 0.945), r=0.024, seg=3, rot=tilt))
    shapebake.detail("tall_stool", [], waves=0.0, wavy=())
    return export("tall_stool", P)


MODELS = {
    "icu_wall_counter": model_icu_wall_counter,
    "glass_partition": model_glass_partition,
    "louvred_cupboard": model_louvred_cupboard,
    "advanced_pc": model_advanced_pc,
    "tall_stool": model_tall_stool,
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
