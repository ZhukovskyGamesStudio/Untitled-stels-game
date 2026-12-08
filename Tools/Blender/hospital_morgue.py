"""The hospital's morgue modelled as the things it is made of (skill designed-model): the mortuary refrigerator cabinet
(morgue_cooler 3 x 3 doors, morgue_cooler_small 2 x 3), the autopsy table with its sink (autopsy_table; with a body
under a white sheet: autopsy_table_covered), the body transport trolley with a closed body bag on it (body_trolley;
with a sheeted body: body_trolley_sheet; bare: body_trolley_empty), the stainless wall counter with its deep bowl
(morgue_counter) and the wall-hung X-ray film viewer (xray_viewer, modelled at its hanging height). Brushed stainless
steel throughout, dark rubber where things seal or roll, black PVC on the bag, white cotton on the sheets.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_morgue.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=<names, comma-separated> bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity); wall pieces have their back at +Y. Object names are material roles:
Body (the main material), Accent… / Trim… (a part of another real material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces), Eye (the display glass, the viewer's lit panels). The coolers' doors open:
BodyDoor{n} hinged at Blender +X (Unity mirrors X, so the latches are at -X), what rides on door n is <Role>Door{n}
(Items.Storage.Follows); behind each door a hollow compartment with a steel tray. Nothing else moves.
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_ward import bent, export  # noqa: E402
from rooms2_work import rod  # noqa: E402

DEG = math.pi / 180


def shifted(bms, dx=0.0, dy=0.0, dz=0.0):
    """Move bmeshes (a helper built at x = 0) by (dx, dy, dz)."""
    for bm in bms:
        bmesh.ops.translate(bm, vec=Vector((dx, dy, dz)), verts=bm.verts)
    return bms


def frame_ring(x0, x1, z0, z1, y0, y1, bar):
    """A flat rectangular frame (a door's rubber seal): outer box x0..x1, z0..z1, a bar wide, from y0 to y1 — 32
    triangles, no bevel (it lives in the shadow of the gap)."""
    bm = bmesh.new()
    rings = []
    for y in (y0, y1):
        outer = [bm.verts.new((x, y, z)) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
        inner = [bm.verts.new((x, y, z)) for x, z in ((x0 + bar, z0 + bar), (x1 - bar, z0 + bar), (x1 - bar, z1 - bar),
                                                       (x0 + bar, z1 - bar))]
        rings.append((outer, inner))
    (o0, i0), (o1, i1) = rings
    for k in range(4):
        j = (k + 1) % 4
        bm.faces.new((o0[k], o0[j], i0[j], i0[k]))      # the front face
        bm.faces.new((o1[k], i1[k], i1[j], o1[j]))      # the back face
        bm.faces.new((o0[k], o1[k], o1[j], o0[j]))      # outside
        bm.faces.new((i0[k], i0[j], i1[j], i1[k]))      # inside
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def crowned_door(width, y_front, y_back, z0, z1, x, r=0.016, crown=0.004):
    """An insulated steel door: a slab with a rolled edge (radius r) whose face bulges out by `crown` in the middle
    (one cut each way: a low pyramid the lamp's highlight slides over). The face's highest point is at y_front."""
    depth, height = y_back - y_front, z1 - z0
    bm = s.rbox((width, depth, height), (0, 0, 0), r=r, seg=2)
    for axis in (0, 2):
        no = Vector((0, 0, 0))
        no[axis] = 1.0
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=Vector((0, 0, 0)), plane_no=no)
    for v in bm.verts:
        if v.co.y < -depth / 2 + r + 1e-5:
            u, w = v.co.x / (width / 2 - r), v.co.z / (height / 2 - r)
            v.co.y += crown * (1.0 - (1.0 - min(1.0, u * u)) * (1.0 - min(1.0, w * w)))
    return s.place(bm, (x, (y_front + y_back) / 2, (z0 + z1) / 2))


SEGMENTS = {0: "abcdef", 1: "bc", 2: "abged", 3: "abgcd", 4: "fgbc", 5: "afgcd", 6: "afgedc", 7: "abc", 8: "abcdefg",
            9: "abcdfg"}


def digits(text, x, z, y_face, h=0.032, proud=0.0007):
    """Raised seven-segment numerals (a stamped number plate's figures) centred at x, z on a face at y_face looking
    -Y — bake detail only."""
    out, w, t = [], h * 0.55, h * 0.16
    x0 = x - (len(text) - 1) * (w + t * 1.6) / 2
    for i, ch in enumerate(text):
        cx = x0 + i * (w + t * 1.6)
        segs = {"a": (cx, z + h / 2, w, t), "g": (cx, z, w, t), "d": (cx, z - h / 2, w, t),
                "f": (cx - w / 2, z + h / 4, t, h / 2), "b": (cx + w / 2, z + h / 4, t, h / 2),
                "e": (cx - w / 2, z - h / 4, t, h / 2), "c": (cx + w / 2, z - h / 4, t, h / 2)}
        for key in SEGMENTS[int(ch)]:
            sx, sz, sw, sh = segs[key]
            out.append(shapebake.plate((sw, sh), (sx, y_face, sz), "-Y", r=t * 0.4, proud=proud))
    return out


# --------------------------------------------------------------------------- the mortuary cooler

def morgue_cabinet(name, cols):
    """A mortuary refrigerator cabinet, cols columns x 3 tiers of doors (morgue_cooler 3, morgue_cooler_small 2).

    The real thing (a front-loading body refrigerator, e.g. a 3-tier wall unit): a brushed stainless cabinet of
    foam-insulated panels with rounded vertical corners, standing on a recessed kick strip; across its front a grid of
    square insulated doors (~0.56 x 0.52, 4–5 cm thick, the face pressed with a rolled edge) set in a stainless face
    frame with 10 cm stiles; each door hung on two chunky chrome hinges with exposed barrels on one side and held by
    the iconic cast chrome lever latch on the other — a lever you pull out, its tongue hooking a strike on the frame —
    and a small stamped number plate / card holder at the top. Behind each door a stainless compartment the full depth
    of the cabinet with a body tray on rollers (real trays run 2.2 m, here the game's 1.1 m deep cabinet). Over the
    doors a fascia with the refrigeration unit's louvred grille and a small digital thermometer.

    Sizes: 0.66 per column + 0.12 (2.10 / 1.44 wide) x 1.11 deep (with the latches) x 2.05 tall; door rows 0.58 apart
    from 0.15 (the lowest compartment's floor at 0.115), the fascia 1.87–2.05.

    What reads at 3–5 m: the grid of bright square doors on a steel wall, the dark seal line round every door and the
    shadow under it, the chunky latch on each door's side and the hinge barrels on the other, the dark louvred band at
    the top with its small red display, the dark kick strip lifting it off the floor.

    Moving parts: BodyDoor{n} (n = tier * cols + col, bottom-left first), hinged at its +X side; riding on it
    AccentLatchDoor{n} (the latch lever and tongue), TrimPlateDoor{n} (the number plate and hinge barrels),
    AccentGasketDoor{n} (the seal on its back)."""
    pitch_x, pitch_z = 0.66, 0.58
    dw, dh = 0.56, 0.52                   # door size
    W = cols * pitch_x + 0.12
    front, back = -0.45, 0.55             # the face frame's front, the cabinet's back
    door_back, door_face = -0.462, -0.507
    zs = [0.15 + k * pitch_z for k in range(3)]            # the doors' bottoms
    fascia = 1.87                                           # the fascia's bottom (a seam)
    H = 2.05
    xs = [(c - (cols - 1) / 2) * pitch_x for c in range(cols)]
    P = {"Body": [], "AccentKick": [], "AccentGrille": [], "AccentDisplay": [], "Eye": [], "TrimHinge": [], "TrimTray": []}

    # ---- the carcass: one insulated box with rounded vertical corners, a seam under the fascia, hollowed per door:
    # a throat behind the door's opening and a deeper compartment behind it (its floor 3.5 cm under the door's bottom:
    # the tray on its rollers lies there, its top level with the door's bottom — Storage.LootPose stands loot on it)
    shell = s.rbox((W, back - front, H - 0.1), (0, (front + back) / 2, 0.1 + (H - 0.1) / 2), r=0.035, seg=3,
                   vertical_only=True)
    s.bevel_edges(shell, 0.006, seg=1, angle=60)
    s.groove(shell, "Z", fascia - 0.02, 0.008, 0.004)
    for z0 in zs:
        for x in xs:
            z1 = z0 + dh
            throat = s.rbox((0.54, 0.08, z1 - 0.012 - (z0 + 0.004)), (x, front + 0.03, (z0 + 0.004 + z1 - 0.012) / 2),
                            r=0.006, seg=1)
            shell = s.boolean(shell, throat, "DIFFERENCE")
            chamber = s.rbox((0.544, back - 0.05 - (front + 0.05), z1 - 0.008 - (z0 - 0.035)),
                             (x, (front + 0.05 + back - 0.05) / 2, (z0 - 0.035 + z1 - 0.008) / 2), r=0.0, seg=1)
            shell = s.boolean(shell, chamber, "DIFFERENCE")
    P["Body"].append(shell)

    # ---- in each compartment: two roller tracks along its floor and a steel body tray on them (a shallow pan; the
    # rollers in the tracks are baked)
    for z0 in zs:
        fl = z0 - 0.035
        for x in xs:
            for sx in (-1, 1):
                P["TrimTray"].append(s.rbox((0.04, back - 0.06 - (front + 0.06), 0.022), (x + sx * 0.2, (front + back) / 2,
                                                                                         fl + 0.0095), r=0.0, seg=1))
            tray = s.rbox((0.5, back - 0.07 - (front + 0.06), 0.026), (x, (front + 0.06 + back - 0.07) / 2, fl + 0.0175 + 0.013),
                          r=0.006, seg=1)
            s.inset_faces(tray, s.facing((0, 0, 1), min_area=0.1, tol=0.95), thickness=0.018, depth=-0.012)
            P["TrimTray"].append(tray)

    # ---- the doors and what rides on them; the hinge leaves and latch strikes on the frame
    plates, n = [], 0
    for z0 in zs:
        z1 = z0 + dh
        zc = (z0 + z1) / 2
        for x in xs:
            xl, xh = x - dw / 2, x + dw / 2           # the latch edge (-X), the hinge edge (+X)
            P[f"BodyDoor{n}"] = [crowned_door(dw, door_face, door_back, z0, z1, x)]
            P[f"AccentGasketDoor{n}"] = [frame_ring(xl + 0.006, xh - 0.006, z0 + 0.006, z1 - 0.006, door_back + 0.003,
                                                    front - 0.002, 0.024)]
            # the latch: a cast base on the door near its edge, the pivot boss, a lever angled out and down, the
            # tongue reaching past the door's edge over the strike
            bx = xl + 0.05
            latch = [s.rbox((0.056, 0.018, 0.2), (bx, door_face - 0.004, zc - 0.01), r=0.008, seg=1),
                     rod((bx, door_face - 0.008, zc + 0.06), (bx, door_face - 0.042, zc + 0.06), 0.024, seg=8),
                     s.rbox((0.036, 0.026, 0.2), (bx, door_face - 0.034, zc - 0.035), r=0.009, seg=1,
                            taper=(1.15, 1.0), rot=(-5 * DEG, 0, 0)),
                     s.rbox((bx - xl + 0.05, 0.022, 0.046), ((bx + xl - 0.05) / 2, door_face - 0.008, zc + 0.06), r=0.006,
                            seg=1)]
            P[f"AccentLatchDoor{n}"] = latch
            # the number plate at the top and the hinge barrels on the hinge edge (on the door: it turns about them)
            trim = [s.rbox((0.12, 0.008, 0.06), (x, door_face - 0.002, z1 - 0.085), r=0.004, seg=1)]
            trim += [rod((xh + 0.006, door_face + 0.012, z - 0.045), (xh + 0.006, door_face + 0.012, z + 0.045), 0.016,
                         seg=8) for z in (z0 + 0.085, z1 - 0.085)]
            P[f"TrimPlateDoor{n}"] = trim
            plates.append((str(n + 1), x, z1 - 0.085, door_face - 0.006))
            # on the frame: hinge leaves behind the barrels, the strike the latch's tongue hooks
            P["TrimHinge"] += [s.rbox((0.042, 0.055, 0.07), (xh + 0.024, front - 0.022, z), r=0.0, seg=1)
                               for z in (z0 + 0.085, z1 - 0.085)]
            P["TrimHinge"].append(s.rbox((0.045, 0.058, 0.075), (xl - 0.032, front - 0.019, zc + 0.06), r=0.0, seg=1))
            n += 1

    # ---- the fascia: the refrigeration unit's louvred grille, the thermometer's bezel and display
    gw = W - 0.62
    P["AccentGrille"] += s.grille((-0.15, front - 0.004, fascia + 0.09), gw, 0.12, n=3, bar=0.016, proud=0.014,
                                  axis="-Y", frame=0.016)
    dx = W / 2 - 0.22
    P["AccentDisplay"].append(s.rbox((0.17, 0.016, 0.08), (dx, front - 0.006, fascia + 0.09), r=0.006, seg=1))
    P["Eye"].append(s.rbox((0.09, 0.006, 0.036), (dx - 0.025, front - 0.015, fascia + 0.092), r=0.002, seg=1))
    # ---- the kick strip, 5 cm back, 2 mm into the carcass's bottom
    P["AccentKick"].append(s.rbox((W - 0.08, back - front - 0.08, 0.102), (0, (front + back) / 2 + 0.02, 0.051), r=0.006,
                                  seg=1))

    # baked only: the numbers on the plates, the plates' screws, the frame's screws, the display's buttons
    extra = []
    for text, x, z, y in plates:
        extra += digits(text, x, z, y)
        extra += shapebake.rivets([(x + sx * 0.05, y + 0.0004, z) for sx in (-1, 1)], "-Y", r=0.0035, h=0.0008)
    for z0 in zs:
        for x in xs:
            extra += shapebake.rivets([(x + dw / 2 + 0.024, front - 0.0495, z) for z in (z0 + 0.065, z0 + 0.105,
                                                                                          z0 + dh - 0.105, z0 + dh - 0.065)],
                                      "-Y", r=0.004, h=0.001)
    extra += shapebake.rivets([(dx + 0.05, front - 0.0137, fascia + 0.09 + dz) for dz in (-0.018, 0.0, 0.018)], "-Y",
                              r=0.005, h=0.001)
    extra += [shapebake.plate((W - 0.1, 0.02), (0, front, z), "-Y", r=0.004, proud=0.0006) for z in (0.12, fascia - 0.05)]
    for z0 in zs:                                         # the rollers in the tracks
        for x in xs:
            for sx in (-1, 1):
                extra += shapebake.rivets([(x + sx * 0.2, y, z0 - 0.035 + 0.0205) for y in (-0.3, -0.1, 0.1, 0.3)], "Z",
                                          r=0.012, h=0.003)
    shapebake.detail(name, extra, waves=0.0004, wavy=("BodyDoor",))
    return export(name, P)


def model_morgue_cooler():
    return morgue_cabinet("morgue_cooler", 3)


def model_morgue_cooler_small():
    return morgue_cabinet("morgue_cooler_small", 2)


# --------------------------------------------------------------------------- the autopsy table

def model_autopsy_table():
    """The stainless autopsy table with its sink, nothing on it (autopsy_table_parts)."""
    P, extra = autopsy_table_parts()
    shapebake.detail("autopsy_table", extra, waves=0.0003, wavy=("Body",))
    return export("autopsy_table", P)


def autopsy_table_parts():
    """The autopsy table's parts and its baked-only details (P, extra). Stainless autopsy (dissection) table 0.84 x 2.55 with its sink, the top at 0.88 (long along Y: the head at -Y,
    the sink at the foot, +Y).

    The real thing (a fixed pedestal autopsy table): a one-piece dished top of 14-gauge stainless, ~2.2 x 0.76, its
    edge turned up into a raised rim; inside the rim a gutter runs all round and falls to a drain at the foot; on it
    lie removable perforated / ribbed draining sections the body rests on, and a black rubber head block. The top sits
    on a cradle on one heavy stainless pedestal (a tapered column on a broad base plate bolted to the floor). At the
    foot an integrated deep sink basin takes the gutter's outlet; behind it a tall gooseneck faucet with wrist-blade
    levers and a pre-rinse spray hose on a holster; the drain and the supplies go down through the floor.

    What reads at 3–5 m: the long bright slab at hip height and its thick rim, the dark gutter line round the
    draining sections and the black head block, the single heavy column and base in the shadow under it, the deep
    box of the sink at the foot and the tall arc of the faucet over it, the black hose."""
    P = {k: [] for k in ("Body", "TrimPanel", "AccentHeadrest", "AccentDrain", "TrimFaucet", "AccentHose", "AccentGrip",
                         "TrimPipe")}
    y0, y1 = -1.275, 0.925            # the top's head and foot ends
    yc, L, Wd = (y0 + y1) / 2, y1 - y0, 0.76
    ztop = 0.88
    # ---- the top: a 9 cm apron-deep slab dished inside a 4.5 cm rim, a notch in the rim at the foot spilling into the sink
    top = s.rbox((Wd, L, 0.09), (0, yc, ztop - 0.045), r=0.022, seg=2)
    s.inset_faces(top, s.facing((0, 0, 1), min_area=0.5, tol=0.95), thickness=0.045, depth=-0.034)
    top = s.boolean(top, s.rbox((0.13, 0.09, 0.05), (0, y1 - 0.03, ztop), r=0.0, seg=1), "DIFFERENCE")
    s.bevel_edges(top, 0.004, seg=1, angle=60)
    P["Body"].append(top)
    floor_z = ztop - 0.034
    P["Body"].append(s.rbox((0.11, 0.07, 0.008), (0, y1 + 0.02, floor_z - 0.006), r=0.003, seg=1,
                            rot=(-12 * DEG, 0, 0)))                                # the spout lip over the sink
    # three draining sections on low cross ribs, gaps between them, the gutter round them
    secs = [(-1.2, -0.56), (-0.54, 0.1), (0.12, 0.78)]
    for a, b in secs:
        P["TrimPanel"].append(s.rbox((0.6, b - a, 0.008), (0, (a + b) / 2, floor_z + 0.012), r=0.003, seg=1))
        for y in (a + 0.06, (a + b) / 2, b - 0.06):
            P["Body"].append(s.rbox((0.56, 0.02, 0.012), (0, y, floor_z + 0.004), r=0.0, seg=1))
    P["AccentDrain"].append(s.rcyl(0.03, 0.006, (0, 0.85, floor_z + 0.001), seg=12, r=0.001, bevel_seg=1))
    # the head block: a rubber cradle with a dip for the neck
    head = s.rbox((0.22, 0.13, 0.085), (0, -1.08, floor_z + 0.016 + 0.04), r=0.025, seg=2)
    s.inset_faces(head, s.facing((0, 0, 1), min_area=0.005, tol=0.95), thickness=0.035, depth=-0.025)
    P["AccentHeadrest"].append(head)
    # ---- the cradle under the top, the pedestal column, the base plate
    P["Body"].append(s.rbox((0.46, 1.3, 0.04), (0, -0.25, ztop - 0.09 - 0.016), r=0.01, seg=1))
    P["Body"].append(s.rbox((0.32, 0.44, 0.74), (0, -0.25, 0.06 + 0.37), r=0.03, seg=2, taper=(0.82, 0.82),
                            vertical_only=False))
    P["Body"].append(s.rbox((0.6, 0.95, 0.07), (0, -0.25, 0.035), r=0.03, seg=2, taper=(0.93, 0.95)))
    # ---- the sink at the foot: a deep box basin, its top a little under the table's, its back deck for the taps
    sy0, sy1, sw = y1 - 0.01, 1.235, 0.80
    sink = s.rbox((sw, sy1 - sy0, 0.36), (0, (sy0 + sy1) / 2, 0.865 - 0.18), r=0.018, seg=2)
    s.inset_faces(sink, s.facing((0, 0, 1), min_area=0.1, tol=0.95), thickness=0.035, depth=-0.26)
    P["Body"].append(sink)
    P["Body"].append(s.rbox((sw, 0.06, 0.05), (0, sy1 - 0.02, 0.865 + 0.02), r=0.01, seg=1))    # the back deck's riser
    P["AccentDrain"].append(s.rcyl(0.032, 0.006, (0, (sy0 + sy1) / 2, 0.865 - 0.26 + 0.001), seg=12, r=0.001,
                                   bevel_seg=1))
    # ---- the gooseneck faucet: an escutcheon on the deck riser, the tall arc over the basin, wrist-blade levers
    fx, fy, fz = 0.0, sy1 - 0.02, 0.91
    P["TrimFaucet"].append(s.rcyl(0.03, 0.03, (fx, fy, fz), seg=14, r=0.006, bevel_seg=1))
    P["TrimFaucet"].append(s.tube([(fx, fy, fz), (fx, fy, 1.22), (fx, fy - 0.04, 1.33), (fx, fy - 0.12, 1.345),
                                   (fx, fy - 0.17, 1.28), (fx, fy - 0.175, 1.17)], 0.013, res=1, segments_per=4))
    P["TrimFaucet"].append(s.rcyl(0.017, 0.03, (fx, fy - 0.175, 1.165), seg=12, r=0.004, bevel_seg=1))   # the aerator
    for sx in (-1, 1):
        P["TrimFaucet"].append(s.rcyl(0.018, 0.04, (sx * 0.09, fy, fz), seg=10, r=0.004, bevel_seg=1))
        P["TrimFaucet"].append(s.rbox((0.022, 0.14, 0.008), (sx * 0.09, fy - 0.06, fz + 0.03), r=0.003, seg=1,
                                      rot=(12 * DEG, 0, sx * 20 * DEG)))
    # ---- the spray hose: out of a fitting low on the sink's end wall, hanging in a loop, up to the spray head in its
    # holster at the wall's top corner
    ye = sy1
    P["TrimFaucet"].append(rod((-0.22, ye - 0.01, 0.62), (-0.22, ye + 0.025, 0.62), 0.016, seg=10))
    P["AccentHose"].append(s.tube([(-0.22, ye + 0.02, 0.62), (-0.18, ye + 0.035, 0.5), (0.02, ye + 0.035, 0.46),
                                   (0.2, ye + 0.035, 0.56), (0.25, ye + 0.03, 0.7)], 0.009, res=1, segments_per=4))
    P["TrimFaucet"].append(s.rbox((0.07, 0.024, 0.06), (0.25, ye + 0.008, 0.8), r=0.005, seg=1))      # the holster
    P["AccentGrip"].append(s.rcyl(0.018, 0.12, (0.25, ye + 0.03, 0.79), seg=12, r=0.005, bevel_seg=1))   # the spray head
    P["TrimFaucet"].append(s.rcyl(0.022, 0.03, (0.25, ye + 0.03, 0.715), seg=12, r=0.005, bevel_seg=1))
    # ---- under the sink: the trap and drain down into the floor, two supply pipes, a floor flange each
    cy = (sy0 + sy1) / 2
    P["TrimPipe"].append(s.rcyl(0.028, 0.51, (0, cy, 0.505 / 2 + 0.002), seg=12, r=0.004, bevel_seg=1))
    P["TrimPipe"].append(s.rcyl(0.06, 0.02, (0, cy, 0.01), seg=14, r=0.004, bevel_seg=1))
    for sx in (-1, 1):
        P["TrimFaucet"].append(rod((sx * 0.12, sy1 - 0.05, 0.0), (sx * 0.12, sy1 - 0.05, 0.508), 0.009, seg=8))
        P["TrimFaucet"].append(s.rcyl(0.025, 0.012, (sx * 0.12, sy1 - 0.05, 0.006), seg=10, r=0.003, bevel_seg=1))
    # baked only: the base plate's anchor bolts, the draining sections' ribs, screws on the cradle
    extra = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            extra += shapebake.rivets([(sx * 0.24, -0.25 + sy * 0.4, 0.07)], "Z", r=0.012, h=0.004)
    for a, b in secs:
        ny = int((b - a) / 0.04)
        extra += [shapebake.plate((0.56, 0.012), (0, a + (k + 0.5) * (b - a) / ny, floor_z + 0.016), "Z", r=0.003,
                                  proud=0.0012) for k in range(ny)]
    return P, extra


# --------------------------------------------------------------------------- the body trolley

BAG_KEYS = [  # (y, half width of the body under the bag, its height over the tray, legs apart: 0 one form .. 1 two)
    (-0.92, 0.05, 0.010, 1.0),
    (-0.86, 0.15, 0.190, 1.0),     # the feet's tips, standing up
    (-0.80, 0.15, 0.170, 1.0),
    (-0.72, 0.14, 0.100, 1.0),     # ankles
    (-0.48, 0.16, 0.125, 1.0),     # calves
    (-0.32, 0.165, 0.115, 1.0),    # knees
    (-0.10, 0.19, 0.145, 0.7),     # thighs
    (0.04, 0.215, 0.180, 0.0),     # hips
    (0.20, 0.20, 0.185, 0.0),      # belly
    (0.36, 0.225, 0.215, 0.0),     # chest
    (0.50, 0.245, 0.175, 0.0),     # shoulders
    (0.58, 0.10, 0.120, 0.0),      # neck
    (0.68, 0.105, 0.175, 0.0),     # head
    (0.80, 0.09, 0.150, 0.0),
    (0.90, 0.05, 0.020, 0.0),
]


def _bag_key(y):
    if y <= BAG_KEYS[0][0]:
        return BAG_KEYS[0][1:]
    for (ya, *a), (yb, *b) in zip(BAG_KEYS, BAG_KEYS[1:]):
        if y <= yb:
            t = (y - ya) / (yb - ya)
            t = t * t * (3 - 2 * t)
            return tuple(p + (q - p) * t for p, q in zip(a, b))
    return BAG_KEYS[-1][1:]


def bag_height(x, y):
    """How high the closed bag stands over the tray at (x, y): the body's form under it (one rounded form over the
    torso and head, two over the legs with the bag sagging between them, the feet's two tips standing up), the loose
    PVC draping from it to the flat skirt round its edge, a few soft folds."""
    a, h, apart = _bag_key(y)
    a += 0.035                                                   # the bag is loose over the body
    h *= 1.12
    one = h * max(0.0, 1.0 - (abs(x) / a) ** 2.2) ** 0.45
    lw = a * 0.52
    leg = h * max(0.0, 1.0 - ((abs(x) - a * 0.48) / lw) ** 2) ** 0.5
    sag = h * (0.78 if y > -0.78 else 0.55) * max(0.0, 1.0 - (abs(x) / a) ** 2)
    two = max(leg, sag)
    body = one + (two - one) * apart
    skirt = 0.012
    k = 0.03                                                     # smooth max: the PVC drapes from the body to the skirt
    hh = 0.5 * (body + skirt + math.sqrt((body - skirt) ** 2 + k * k)) - 0.5 * k
    fold = 0.0045 * math.sin(23 * y + 5 * x) * math.sin(11 * x - 7 * y + 1.3) + 0.003 * math.sin(41 * y + 2.0)
    return max(0.006, hh + fold * min(1.0, body / 0.05))


def bag_mesh(z_base, half_w=0.27, y_end=0.92, nu=15, nv=37):
    """The closed body bag as one soft solid: a top surface over a grid (x across, y along) raised by bag_height, its
    outline a rectangle with rounded corners, a flat bottom on the tray, a 6 mm edge round it (the welded seam)."""
    bm = bmesh.new()

    def width(y):
        c = y_end - 0.1
        if abs(y) <= c:
            return half_w
        t = (abs(y) - c) / 0.1
        return half_w - 0.1 + 0.1 * math.sqrt(max(0.0, 1.0 - t * t))

    top = []
    for j in range(nv):
        y = -y_end + 2 * y_end * j / (nv - 1)
        w = width(y)
        row = []
        for i in range(nu):
            u = -1 + 2 * i / (nu - 1)
            u = math.copysign(abs(u) ** 0.85, u)                 # a little denser at the edges
            x = u * w
            z = z_base + (0.006 if i in (0, nu - 1) or j in (0, nv - 1) else bag_height(x, y))
            row.append(bm.verts.new((x, y, z)))
        top.append(row)
    for j in range(nv - 1):
        for i in range(nu - 1):
            bm.faces.new((top[j][i], top[j][i + 1], top[j + 1][i + 1], top[j + 1][i]))
    loop = ([top[0][i] for i in range(nu)] + [top[j][nu - 1] for j in range(1, nv)]
            + [top[nv - 1][i] for i in range(nu - 2, -1, -1)] + [top[j][0] for j in range(nv - 2, 0, -1)])
    bottom = [bm.verts.new((v.co.x, v.co.y, z_base)) for v in loop]
    m = len(loop)
    for k in range(m):
        bm.faces.new((loop[k], bottom[k], bottom[(k + 1) % m], loop[(k + 1) % m]))
    centre = bm.verts.new((0.0, 0.0, z_base))               # the bottom as a fan (an n-gon of collinear edges triangulates into slivers)
    for k in range(m):
        bm.faces.new((bottom[(k + 1) % m], bottom[k], centre))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def castor(out, hub, x, y, r=0.0625, w=0.032, z_top=0.17):
    """A 125 mm swivel castor: a grey rubber tyre, a bright hub, a pressed fork (two cheeks and a crown plate) trailing
    3 cm toward the middle of the trolley, the swivel stem up into the leg."""
    wy = y - math.copysign(0.03, y)
    out.append(s.rcyl(r, w, (x, wy, r), axis="X", seg=12, r=0.012, bevel_seg=1))
    hub.append(rod((x - w / 2 - 0.004, wy, r), (x + w / 2 + 0.004, wy, r), r * 0.4, seg=8))
    for sx in (-1, 1):
        hub.append(s.rbox((0.006, r * 0.9, r * 1.5), (x + sx * (w / 2 + 0.006), wy + math.copysign(0.012, y), r * 1.47),
                          r=0.0, seg=1))
    hub.append(s.rbox((w + 0.03, r * 1.3, 0.012), (x, (wy + y) / 2 + math.copysign(0.004, y), 2 * r + 0.016), r=0.0,
                      seg=1))
    hub.append(rod((x, y, 2 * r + 0.016), (x, y, z_top), 0.017, seg=8))


def model_body_trolley():
    """Mortuary body transport trolley 0.66 x 2.05, the tray's top at 0.78, with a closed body bag on it.

    The real thing (a mortuary / post-mortem trolley): a flat stainless tray ~0.62 x 1.95 with a low turned-up rim, on
    a welded frame of 38 mm stainless tube — two rails under the tray, four legs, a low stretcher frame — on four
    125 mm castors with grey rubber tyres; a U push bar at each end just past the tray. On it a closed heavy black PVC
    body bag (2.2 x 0.9 flat, closed over the body): the human outline shows through it — shoulders wider than the
    head, the hips, the legs apart, the feet's tips standing up at the foot end — the loose PVC lies flat round it
    with a welded seam at its edge, a heavy zip runs along its top from foot to head with a pull at the head, and
    webbing carry handles sit along both sides.

    What reads at 3–5 m: the bright flat tray at hip height with a black human-shaped mass on it (the head, the
    shoulders, the feet up), the thin bright frame and the push bars, the castors in the shadow under it, the zip's
    line along the bag."""
    P = {k: [] for k in ("Body", "TrimFrame", "AccentCastor", "AccentBag", "AccentZip", "AccentHandle")}
    tz = trolley_frame(P)
    # ---- the bag on the tray (2 mm into its dished floor), its zip along the top, a pull at the head, handles
    zb = tz - 0.012 - 0.002
    hw = 0.268
    P["AccentBag"].append(bag_mesh(zb, half_w=hw))
    zip_pts = [(0.0, y, zb + bag_height(0.0, y) - 0.001) for y in [-0.8 + 1.58 * k / 30 for k in range(31)]]
    P["AccentZip"].append(s.tube(zip_pts, 0.006, res=0, smooth=False))
    yp = 0.78
    P["AccentZip"].append(s.rbox((0.022, 0.05, 0.006), (0.0, yp + 0.03, zb + bag_height(0.0, yp + 0.03) + 0.002), r=0.002,
                                 seg=1, rot=(-0.4, 0, 0)))
    for sx in (-1, 1):
        for y in (-0.5, 0.05, 0.5):
            xa = sx * (hw - 0.07)
            za = zb + bag_height(xa, y) - 0.002
            xb = sx * (hw - 0.012)
            P["AccentHandle"].append(s.tube([(xa, y - 0.07, za), (sx * (hw - 0.03), y - 0.055, za + 0.02),
                                             (xb, y, zb + 0.035), (sx * (hw - 0.03), y + 0.055, za + 0.02),
                                             (xa, y + 0.07, za)], 0.0065, res=0, segments_per=2))
    # baked only: the castors' axle nuts, the bag's welded seam round its skirt
    extra = []
    shapebake.detail("body_trolley", extra, waves=0.0008, wavy=("AccentBag",))
    return export("body_trolley", P, soft=("AccentBag",))


def trolley_frame(P):
    """The body trolley without its load, into P (Body: the tray, TrimFrame, AccentCastor); returns the tray's top z."""
    tz = 0.78
    # ---- the tray: a 3 cm slab, its top dished 1.2 mm.. 12 mm inside a 2.2 cm rolled rim
    tray = s.rbox((0.62, 1.95, 0.03), (0, 0, tz - 0.015), r=0.01, seg=2)
    s.inset_faces(tray, s.facing((0, 0, 1), min_area=0.5, tol=0.95), thickness=0.022, depth=-0.012)
    P["Body"].append(tray)
    # ---- the frame: rails under the tray, cross bars, four legs, the low stretcher, a push bar at each end
    lx, ly = 0.25, 0.82
    rz = tz - 0.03 - 0.016
    for sx in (-1, 1):
        P["TrimFrame"].append(rod((sx * lx, -0.9, rz), (sx * lx, 0.9, rz), 0.019, seg=8))
        P["TrimFrame"].append(rod((sx * lx, -ly, 0.22), (sx * lx, ly, 0.22), 0.016, seg=8))
    for sy in (-1, 1):
        P["TrimFrame"].append(rod((-lx, sy * ly, rz), (lx, sy * ly, rz), 0.016, seg=8))
        P["TrimFrame"].append(rod((-lx, sy * ly, 0.22), (lx, sy * ly, 0.22), 0.016, seg=8))
        for sx in (-1, 1):
            P["TrimFrame"].append(rod((sx * lx, sy * ly, 0.165), (sx * lx, sy * ly, rz + 0.01), 0.019, seg=8))
            castor(P["AccentCastor"], P["TrimFrame"], sx * lx, sy * ly)
        ye = sy * 1.005
        P["TrimFrame"].append(bent([(-lx, sy * 0.86, rz), (-lx, ye, rz), (-lx, ye, tz + 0.1), (lx, ye, tz + 0.1),
                                    (lx, ye, rz), (lx, sy * 0.86, rz)], 0.05, 0.014, n=2))
    return tz


def model_body_trolley_empty():
    """The body trolley with nothing on it: the bare dished stainless tray on its tube frame and castors (what is left
    once the body went into the cooler). What reads at 3–5 m: the bright flat tray at hip height with its shallow dish
    and rolled rim, the thin frame and push bars, the castors under it."""
    P = {k: [] for k in ("Body", "TrimFrame", "AccentCastor")}
    trolley_frame(P)
    shapebake.detail("body_trolley_empty", [], waves=0.0004, wavy=("Body",))
    return export("body_trolley_empty", P)


def model_body_trolley_sheet():
    """The body trolley with a body under a white cotton sheet instead of the bag.

    The real thing: a flat hospital sheet (~1.8 x 2.6) laid over the body from head to feet; it rises over the head,
    the shoulders, the chest, the hips, splits a little over the two legs and tents over the feet's tips, bridges
    softly from the body down to the tray's rim and falls ~15 cm over both long edges of the tray in loose pleats; its
    ends lie on the tray's end rims (the push bars stand just past them).

    What reads at 3–5 m: the white human-shaped mound on the bright tray (head, shoulders, the tented feet), the
    white hem hanging over the tray's sides, the thin frame and castors in the shadow under it."""
    P = {k: [] for k in ("Body", "TrimFrame", "AccentCastor", "AccentSheet")}
    tz = trolley_frame(P)
    floor = tz - 0.012                                     # the tray's dished floor; its rim's top at tz

    def top(x, y):
        rim = max(_ease((abs(x) - 0.248) / 0.04), _ease((abs(y) - 0.913) / 0.04))
        base = floor + 0.005 + (tz + 0.006 - floor - 0.005) * rim
        return _smax(base, floor + 0.006 + body_form(x, y), 0.035) + _folds(x, y, 0.004, 1.0 - rim)

    P["AccentSheet"].append(sheet_mesh(0.302, -0.962, 0.962, top, R=0.014, hang=0.15, seed=0.4))
    shapebake.detail("body_trolley_sheet", [], waves=0.0004, wavy=("Body",))
    return export("body_trolley_sheet", P, soft=("AccentSheet",))


# --------------------------------------------------------------------------- a body under a sheet

def _ease(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def _smax(a, b, k):
    """Smooth max: a sheet over two supports bridges between them instead of creasing."""
    return 0.5 * (a + b + math.sqrt((a - b) ** 2 + k * k))


def _folds(x, y, amp, weight):
    """Low soft folds in the cloth (none where it lies tight over a rim)."""
    from mathutils import noise
    n = noise.noise(Vector((x * 7.0 + 3.1, y * 3.3, 0.7))) + 0.5 * noise.noise(Vector((x * 13.0, y * 9.0 + 1.7, 2.3)))
    return amp * n * max(0.0, weight)


def body_form(x, y):
    """How high a body lying on its back stands under a sheet at (x, y) — the bag's body (BAG_KEYS, head at +Y) a
    little looser and rounder: one form over the torso and head, two over the legs, the feet's tips up."""
    if y < BAG_KEYS[0][0] or y > BAG_KEYS[-1][0]:
        return 0.0
    a, h, apart = _bag_key(y)
    a += 0.03
    feet = _ease((-0.72 - y) / 0.08)
    h *= 1.04 + 0.12 * feet                              # the sheet tents over the feet's tips,
    apart *= 1.0 - 0.6 * feet                            # bridging between them in one ridge
    one = h * max(0.0, 1.0 - (abs(x) / a) ** 2.2) ** 0.45
    lw = a * 0.52
    leg = h * max(0.0, 1.0 - ((abs(x) - a * 0.48) / lw) ** 2) ** 0.5
    sag = h * (0.85 if y > -0.78 else 0.6) * max(0.0, 1.0 - (abs(x) / a) ** 2)
    two = max(leg, sag)
    return one + (two - one) * apart


def sheet_mesh(A, v0, v1, top, R=0.014, hang=0.14, hang_v0=0.0, thick=0.004, nu=14, nv=34, flare=0.05, pleat=0.012,
               seed=0.0):
    """A sheet lying over a body on a slab and falling over its long edges (and its v0 end, if hang_v0): the outer
    surface over a grid — across x from -A to A at top(x, y), along y from v0 to v1 — turning over a rounded edge
    (radius R) at x = ±A and falling `hang` past it, leaning out by `flare` and waving into pleats toward the hem;
    then thickened inwards by `thick` (a closed shell: Unity sees the hem's inside too)."""
    from mathutils import noise
    from home_beds import _falls, _wrap
    side_falls = _falls(R, hang, 2, 3)
    cols = ([(-1, d) for d in reversed(side_falls)] + [(0, -A + 2 * A * k / nu) for k in range(nu + 1)]
            + [(1, d) for d in side_falls])
    rows = [(v0 + (v1 - v0) * k / nv, 0.0) for k in range(nv + 1)]
    if hang_v0:
        rows = [(v0, d) for d in reversed(_falls(R, hang_v0, 2, 2))] + rows
    quarter = R * math.pi / 2
    bm = bmesh.new()
    grid = []
    for side, a in cols:
        x0, du = (a, 0.0) if side == 0 else (side * A, a)
        ox, dzu = _wrap(du, R, flare) if du else (0.0, 0.0)
        fu = min(1.0, max(0.0, (du - quarter) / max(hang, 1e-3)))
        col = []
        for v, dv in rows:
            oy, dzv = _wrap(dv, R, flare) if dv else (0.0, 0.0)
            fv = min(1.0, max(0.0, (dv - quarter) / max(hang_v0, 1e-3)))
            wave = noise.noise(Vector((v * 4.2 + seed, side * 1.7, 0.3))) + 0.4 * math.sin(2 * math.pi * v / 0.23 + seed)
            x = x0 + side * ox + side * pleat * fu * wave
            y = v - oy - pleat * fv * math.sin(2 * math.pi * x0 / 0.27 + seed)
            z = top(x0, v) - min(dzu + dzv, max(hang, hang_v0) + R + 0.03) + 0.012 * fu * noise.noise(Vector((v * 2.6, side * 3.1 + seed, 1.1)))
            col.append(bm.verts.new((x, y, z)))
        grid.append(col)
    for i in range(len(grid) - 1):
        for j in range(len(rows) - 1):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    bm.normal_update()
    obj = s._temp_object(bm, "_sheet")
    bm.free()
    mod = obj.modifiers.new("solid", "SOLIDIFY")
    mod.thickness = thick
    mod.offset = -1.0
    mod.use_even_offset = False                          # (even offset shoots the folded corners' vertices out)
    mod.use_rim = True
    return s._evaluated(obj)


def model_autopsy_table_covered():
    """The autopsy table (autopsy_table_parts, unchanged) with a body on it under a white sheet.

    The real thing: the body lies on its back on the draining sections, the head on the rubber head block at the head
    end, the feet toward the sink; a white cotton sheet covers it completely, head to feet: it rises over the head
    (lifted by the block), the shoulders and chest, the hips, two soft forms over the legs and a tent over the feet's
    tips, bridges from the body down into the table's dish, lies over the raised rim and falls ~13 cm over both long
    edges and ~10 cm over the head end in loose pleats; past the feet it lies flat in the dish short of the drain.

    What reads at 3–5 m: the white human-shaped mound on the long steel slab, the white hems over its sides and head
    end, the sink and its faucet left clear at the foot."""
    P, extra = autopsy_table_parts()
    ztop, floor = 0.88, 0.846 + 0.016                     # the rim's top, the draining sections' top

    def top(x, y):
        rim = max(_ease((abs(x) - 0.30) / 0.04), _ease((-1.19 - y) / 0.04))
        base = floor + 0.005 + (ztop + 0.006 - floor - 0.005) * rim
        yb = -0.40 - y                                    # the bag's y (head at +Y) on the table (head at -Y)
        lift = 0.06 * _ease((-0.86 - y) / 0.14) * _ease((0.21 - abs(x)) / 0.1)   # the head and neck on the block
        return _smax(base, floor + 0.006 + body_form(x, yb) + lift, 0.035) + _folds(x, y, 0.004, 1.0 - rim)

    P["AccentSheet"] = [sheet_mesh(0.372, -1.268, 0.78, top, R=0.016, hang=0.13, hang_v0=0.1, nv=38, seed=1.3)]
    shapebake.detail("autopsy_table_covered", extra, waves=0.0003, wavy=("Body",))
    return export("autopsy_table_covered", P, soft=("AccentSheet",))


# --------------------------------------------------------------------------- the wall counter

def gooseneck(P, fx, fy, fz, rise=0.27, lever=0.09):
    """The autopsy table's gooseneck faucet (same tube, aerator, wrist blades) on a deck at (fx, fy, fz): an escutcheon,
    the tall arc reaching 17.5 cm forward (-Y), two wrist-blade levers either side — into P["TrimFaucet"]."""
    P["TrimFaucet"].append(s.rcyl(0.03, 0.03, (fx, fy, fz), seg=14, r=0.006, bevel_seg=1))
    P["TrimFaucet"].append(s.tube([(fx, fy, fz), (fx, fy, fz + rise), (fx, fy - 0.04, fz + rise + 0.11),
                                   (fx, fy - 0.12, fz + rise + 0.125), (fx, fy - 0.17, fz + rise + 0.06),
                                   (fx, fy - 0.175, fz + rise - 0.05)], 0.013, res=1, segments_per=4))
    P["TrimFaucet"].append(s.rcyl(0.017, 0.03, (fx, fy - 0.175, fz + rise - 0.055), seg=12, r=0.004, bevel_seg=1))
    for sx in (-1, 1):
        P["TrimFaucet"].append(s.rcyl(0.018, 0.04, (fx + sx * lever, fy, fz), seg=10, r=0.004, bevel_seg=1))
        P["TrimFaucet"].append(s.rbox((0.022, 0.14, 0.008), (fx + sx * lever, fy - 0.06, fz + 0.03), r=0.003, seg=1,
                                      rot=(12 * DEG, 0, sx * 20 * DEG)))


def model_morgue_counter():
    """Stainless wall counter (a mortuary / lab sink bench) 2.4 x 0.70, the worktop at 0.90, its back on the wall (+Y).

    The real thing: a one-piece worktop of 1.2 mm stainless, its 40 mm front edge folded down, its field pressed 10 mm
    lower than a 22 mm marine edge (a raised lip round the front and ends, so spills stay on the top), a 150 mm
    upstand coved up the wall at the back; one deep welded bowl (500 x 400 x 280) toward the +X end with a waste and
    a trap going back into the wall, a tall gooseneck faucet with wrist-blade levers on the deck behind it, pressed
    drainer ribs on the top beside the bowl; under it an open full-length undershelf at 0.2 m (no doors: the morgue
    hoses it down) on six 41 mm round stainless legs with gussets under the top, collars at the shelf and adjustable
    bullet feet.

    What reads at 3–5 m: the long bright slab at 0.9 with its thick front edge and the bright lip catching the lamp,
    the band of the upstand on the wall, the dark mouth of the bowl and the tall arc of the faucet over it, the open
    shelf low down with the thin legs and the shadow under everything."""
    P = {k: [] for k in ("Body", "TrimShelf", "TrimLeg", "AccentFoot", "TrimFaucet", "AccentDrain", "TrimPipe")}
    L, D, ztop = 2.4, 0.70, 0.90
    back = D / 2
    sx, sy = 0.72, -0.03                                 # the bowl's middle
    bw, bd, bz = 0.50, 0.40, 0.28                        # its inside: width, depth, depth down
    # ---- the worktop: 4 cm slab, the field 7 mm under the marine edge, the bowl's mouth cut through it
    top = s.rbox((L, D, 0.04), (0, 0, ztop - 0.02), r=0.012, seg=2)
    s.inset_faces(top, s.facing((0, 0, 1), min_area=0.5, tol=0.95), thickness=0.022, depth=-0.01)
    field = ztop - 0.01
    top = s.boolean(top, s.rbox((bw - 0.01, bd - 0.01, 0.12), (sx, sy, ztop), r=0.02, seg=2, vertical_only=True),
                    "DIFFERENCE")
    s.bevel_edges(top, 0.003, seg=1, angle=60)
    P["Body"].append(top)
    # the upstand on the wall: a 3 cm thick board from inside the top up to 1.05, its top edge rounded
    P["Body"].append(s.rbox((L, 0.03, 0.165), (0, back - 0.015, field + 0.0775), r=0.008, seg=2))
    # ---- the bowl: a deep box under the mouth (its walls 5 mm outside the mouth's), the drain, the waste and trap
    # back into the wall
    bowl = s.rbox((bw + 0.02, bd + 0.02, bz + 0.02), (sx, sy, field - 0.008 - (bz + 0.02) / 2), r=0.02, seg=2)
    s.inset_faces(bowl, s.facing((0, 0, 1), min_area=0.1, tol=0.95), thickness=0.01, depth=-bz)
    P["Body"].append(bowl)
    zb = field - 0.008 - bz                              # the bowl's floor inside
    P["AccentDrain"].append(s.rcyl(0.035, 0.006, (sx, sy, zb + 0.001), seg=12, r=0.001, bevel_seg=1))
    zo = zb - 0.02                                       # the bowl's underside
    P["TrimPipe"].append(s.rcyl(0.03, 0.03, (sx, sy, zo - 0.01), seg=12, r=0.004, bevel_seg=1))    # the waste nut
    P["TrimPipe"].append(bent([(sx, sy, zo - 0.02), (sx, sy, 0.40), (sx, back - 0.03, 0.40)], 0.06, 0.02, n=3))
    P["TrimPipe"].append(s.rcyl(0.04, 0.02, (sx, back - 0.012, 0.40), axis="Y", seg=14, r=0.004, bevel_seg=1))
    # ---- the faucet on the deck behind the bowl
    gooseneck(P, sx, back - 0.065, field + 0.012)
    # ---- the undershelf, the legs with their gussets, collars and bullet feet
    zs = 0.215
    P["TrimShelf"].append(s.rbox((L - 0.1, D - 0.1, 0.03), (0, 0, zs), r=0.008, seg=2))
    for lx in (-L / 2 + 0.07, 0.0, L / 2 - 0.07):
        for ly in (-D / 2 + 0.07, D / 2 - 0.07):
            P["TrimLeg"].append(rod((lx, ly, 0.055), (lx, ly, ztop - 0.035), 0.0205, seg=12))
            P["TrimLeg"].append(s.rbox((0.09, 0.09, 0.012), (lx, ly, ztop - 0.04 - 0.004), r=0.003, seg=1))
            P["TrimLeg"].append(s.rcyl(0.028, 0.045, (lx, ly, zs), seg=12, r=0.004, bevel_seg=1))
            P["AccentFoot"].append(s.lathe([(0.0, 0.0), (0.019, 0.0), (0.023, 0.008), (0.026, 0.03), (0.022, 0.065),
                                            (0.0, 0.065)], seg=12, loc=(lx, ly, 0.0)))
    # baked only: the drainer's pressed ribs beside the bowl, the screws of the gussets
    extra = [shapebake.plate((0.012, bd - 0.06), (sx - bw / 2 - 0.05 - 0.04 * k, sy, field), "Z", r=0.004, proud=0.0012)
             for k in range(9)]
    shapebake.detail("morgue_counter", extra, waves=0.0004, wavy=("Body", "TrimShelf"))
    return export("morgue_counter", P)


# --------------------------------------------------------------------------- the X-ray film viewer

def ribbon(pts, width, y_back, y_front):
    """A flat raised strip along a polyline of (x, z) points on a wall facing -Y (a bone's shadow on a film): width
    across, standing from y_back to y_front."""
    bm = bmesh.new()
    n = len(pts)
    rows = []
    for k, (x, z) in enumerate(pts):
        a = Vector(pts[max(0, k - 1)])
        b = Vector(pts[min(n - 1, k + 1)])
        t = (b - a).normalized()
        nx, nz = -t.y * width / 2, t.x * width / 2
        rows.append([bm.verts.new((x + sx * nx, y, z + sx * nz)) for y in (y_front, y_back) for sx in (-1, 1)])
    for k in range(n - 1):
        a, b = rows[k], rows[k + 1]
        for i, j in ((0, 1), (1, 3), (3, 2), (2, 0)):
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new((rows[0][0], rows[0][2], rows[0][3], rows[0][1]))
    bm.faces.new((rows[-1][0], rows[-1][1], rows[-1][3], rows[-1][2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def ellipse_plate(cx, cz, rx, rz, y_back, y_front, seg=16):
    """A flat elliptic plate on a wall facing -Y (the heart's pale shadow on a film)."""
    bm = bmesh.new()
    rings = [[bm.verts.new((cx + rx * math.cos(2 * math.pi * k / seg), y, cz + rz * math.sin(2 * math.pi * k / seg)))
              for k in range(seg)] for y in (y_front, y_back)]
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[1])))
    for k in range(seg):
        j = (k + 1) % seg
        bm.faces.new((rings[0][k], rings[1][k], rings[1][j], rings[0][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def chest_film(cx, cz, yf, scale=1.0, drop=0.0):
    """The pale bones of a PA chest radiograph, raised on a film whose face is at yf (facing -Y), centred at (cx, cz):
    the spine, the clavicles, six pairs of ribs arcing out and down from it (each overlapping the next ones), the
    diaphragm's two domes and the heart's shadow off the middle. Each strip stands 0.6–2.4 mm proud and sinks
    0.3–1.8 mm into the film, every one at its own depths (where two cross, no shared plane: z-fighting)."""
    def d(back, front):
        return yf + back, yf - front
    k = scale
    bones = [ribbon([(cx, cz - 0.16 * k), (cx, cz + 0.19 * k)], 0.02 * k, *d(0.0012, 0.0019))]         # the spine
    for sx in (-1, 1):
        bones.append(ribbon([(cx + sx * 0.016 * k, cz + 0.135 * k), (cx + sx * 0.07 * k, cz + 0.142 * k),
                             (cx + sx * 0.13 * k, cz + 0.162 * k)], 0.011 * k, *d(0.00135, 0.0021)))   # a clavicle
        for r in range(6):
            w0 = cz + (0.115 - r * (0.043 + drop)) * k
            reach = (0.118 + 0.006 * min(r, 3)) * k
            bones.append(ribbon([(cx + sx * 0.012 * k, w0), (cx + sx * 0.05 * k, w0 + 0.014 * k),
                                 (cx + sx * 0.09 * k, w0 + 0.008 * k), (cx + sx * reach, w0 - 0.02 * k),
                                 (cx + sx * (reach + 0.012 * k), w0 - 0.06 * k),
                                 (cx + sx * (reach + 0.008 * k), w0 - 0.095 * k)], 0.008 * k,
                                *d(0.0003 + 0.00015 * r, 0.0009 + 0.00015 * r)))                       # a rib
        bones.append(ribbon([(cx + sx * 0.014 * k, cz - 0.135 * k), (cx + sx * 0.06 * k, cz - 0.118 * k),
                             (cx + sx * 0.11 * k, cz - 0.128 * k), (cx + sx * 0.145 * k, cz - 0.165 * k)],
                            0.012 * k, *d(0.0015, 0.0024)))                                            # a diaphragm dome
    heart = ellipse_plate(cx - 0.035 * k, cz - 0.075 * k, 0.065 * k, 0.05 * k, *d(0.0018, 0.0006))
    return bones, heart


def model_xray_viewer():
    """Wall-hung X-ray film viewer (a double-bank light box) 0.95 x 0.55 x 0.08, hung at 1.22..1.77 (its middle at
    1.5), the back on the wall (+Y).

    The real thing: a shallow white powder-coated steel case with rounded corners, its face a 35 mm bezel round a
    recess holding two opal acrylic diffusers lit from behind (one per film bank) with a narrow divider between
    them; along the top of each bank a dark spring clip bar that grips the film's top edge; a rocker switch in the
    bottom bezel. On it two 14 x 17 in chest films (dark blue-grey) with the pale shadows of the spine, the
    clavicles, the ribs, the diaphragm and the heart.

    What reads at 3–5 m: a bright glowing rectangle in a white frame on the wall, two dark plates on it with the pale
    rib cages, the dark clip bars at the top. Parts: Body (the case), Eye (the lit diffusers), AccentFilm, TrimRibs
    (the pale bones), AccentClip (the clip bars and the switch)."""
    P = {k: [] for k in ("Body", "Eye", "AccentFilm", "TrimRibs", "AccentClip")}
    W, H, zc = 0.95, 0.55, 1.495
    yb, yf = 0.04, -0.036                                # the back on the wall, the bezel's face
    case = s.rbox((W, yb - yf, H), (0, (yb + yf) / 2, zc), r=0.012, seg=2)
    s.inset_faces(case, s.facing((0, -1, 0), min_area=0.2, tol=0.95), thickness=0.035, depth=-0.008)
    P["Body"].append(case)
    yr = yf + 0.008                                      # the recess's floor
    P["Body"].append(s.rbox((0.02, 0.01, 0.456), (0, yr - 0.003, zc), r=0.003, seg=1))    # the divider
    for bx in (-0.219, 0.219):
        P["Eye"].append(s.rbox((0.414, 0.004, 0.452), (bx, yr - 0.001, zc), r=0.003, seg=1))
    yfilm = yr - 0.0045                                  # the films' face
    for bx, scale, drop in ((-0.219, 1.0, 0.0), (0.219, 0.93, 0.002)):
        P["AccentFilm"].append(s.rbox((0.356, 0.002, 0.43), (bx, yfilm + 0.001, zc - 0.005), r=0.0008, seg=1))
        bones, heart = chest_film(bx, zc - 0.005, yfilm, scale, drop)
        P["TrimRibs"] += bones + [heart]
        P["AccentClip"].append(s.rbox((0.40, 0.014, 0.028), (bx, yfilm - 0.004, 1.70), r=0.005, seg=1))
    P["AccentClip"].append(s.rbox((0.03, 0.008, 0.016), (0.40, yf - 0.003, zc - H / 2 + 0.024), r=0.003, seg=1))
    # baked only: the bezel's corner screws
    extra = shapebake.rivets([(sx * (W / 2 - 0.018), yf - 0.0002, zc + sz * (H / 2 - 0.018)) for sx in (-1, 1)
                              for sz in (-1, 1)], "-Y", r=0.004, h=0.0008)
    shapebake.detail("xray_viewer", extra, waves=0.0002, wavy=("Body",))
    return export("xray_viewer", P)


MODELS = {
    "morgue_cooler": model_morgue_cooler,
    "morgue_cooler_small": model_morgue_cooler_small,
    "autopsy_table": model_autopsy_table,
    "body_trolley": model_body_trolley,
    "morgue_counter": model_morgue_counter,
    "autopsy_table_covered": model_autopsy_table_covered,
    "body_trolley_sheet": model_body_trolley_sheet,
    "body_trolley_empty": model_body_trolley_empty,
    "xray_viewer": model_xray_viewer,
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
