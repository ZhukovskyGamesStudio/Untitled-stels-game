"""Tables and counters of the work floor modelled as the things they are, not as a slab on two blocks: the meeting
table, the boardroom (conference) table, the lobby's front counter (reception desk — the first piece a player sees in
almost every house) and the executive desk.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/office_tables.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=meeting_table,conference_table,reception_desk,executive_desk
      bakes their own maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Object names are material roles: Body (the piece's wood or laminate),
Accent… (steel, plastic, rubber, another laminate: a part of another material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces), Trim… (bright steel, leather), Eye (a screen's glass, a lamp's glow), Keys (keyboard.py).
Moving parts: the executive desk's BodyDrawer0..5 (Items.Storage slides them; AccentPullDrawer{n} rides on drawer n), the
reception desk's BodyDrawer0..2 (they face the receptionist, the model's +Y: Items.Storage.OpensBack).
The models used to be made by generate_models.py (meeting table, reception desk) and rooms2_work.py (conference table,
executive desk); the heights things lie on are kept (Furnisher's item spots).
"""
import math
import os
import sys

import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import keyboard  # noqa: E402
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


def export(filename):
    """meshfix (furniture stands on the floor; a drawer and what rides on it are not pulled to the carcass), then the
    FBX into <root>/Props/."""
    import bpy
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- helpers

def slab(outline, z0, z1, bevel=0.0, seg=1):
    """A board of any plan outline (counter-clockwise (x, y) points) from z0 to z1, its rim edges rounded by bevel."""
    bm = bmesh.new()
    lo = [bm.verts.new((x, y, z0)) for x, y in outline]
    hi = [bm.verts.new((x, y, z1)) for x, y in outline]
    n = len(outline)
    for k in range(n):
        bm.faces.new((lo[k], lo[(k + 1) % n], hi[(k + 1) % n], hi[k]))
    bm.faces.new(lo[::-1])
    bm.faces.new(hi)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel:
        s.bevel_edges(bm, bevel, seg, angle=50)
    return bm


def rounded_outline(w, d, rad, n=5):
    """Plan outline of a w x d rectangle with rounded corners (radius rad, n segments a corner), counter-clockwise."""
    pts = []
    for cx, cy, a0 in ((w / 2 - rad, -d / 2 + rad, -90), (w / 2 - rad, d / 2 - rad, 0), (-w / 2 + rad, d / 2 - rad, 90),
                       (-w / 2 + rad, -d / 2 + rad, 180)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            pts.append((cx + rad * math.cos(a), cy + rad * math.sin(a)))
    return pts


def boat_outline(half_len, w_mid, w_end, end_len, n=16, n_end=8):
    """Plan outline of a boat-shaped table top, counter-clockwise: widest in the middle, elliptic ends (rooms2_work's)."""
    x_end = half_len - end_len
    top = []
    for k in range(n + 1):
        x = -x_end + 2 * x_end * k / n
        top.append((x, w_mid - (w_mid - w_end) * (x / x_end) ** 2))
    right = [(x_end + end_len * math.sin(math.pi * k / n_end), w_end * math.cos(math.pi * k / n_end)) for k in range(1, n_end)]
    loop = [(x, -y) for x, y in top]
    loop += list(reversed(right))
    loop += list(reversed(top))
    loop += [(-x, y) for x, y in right]
    return loop


def inset_outline(outline, k_x, k_y):
    """The outline scaled about the origin (a smaller copy: an apron under a top)."""
    return [(x * k_x, y * k_y) for x, y in outline]


def flush_lid(x, y, z_top, w, d):
    """A power and data box set into a table top: a satin-aluminium frame standing 1.5 mm proud, two hinged flaps with a
    seam between them and a finger notch in each (the seams read as dark lines on the bright plate). Its body goes 18 mm
    into the top. Returns the bmesh."""
    lid = s.rbox((w, d, 0.02), (x, y, z_top - 0.0085), r=0.003, seg=1)
    s.groove(lid, "X", x, 0.004, 0.0025)                               # the flaps' seam
    s.groove(lid, "Y", y, 0.003, 0.0015)                               # the hinge line across
    return lid


def bracket_feet(xs, ys, z=0.0, r=0.017, h=0.02):
    """Levelling glides: a dark plastic foot under each (x, y), 2 mm into what stands on them."""
    return [s.rcyl(r, h, (x, y, z + h / 2), seg=10, r=0.003, bevel_seg=1) for x in xs for y in ys]


def monitor(x, y_glass, z0, w, h, lift=0.10, depth=0.03, facing=-1):
    """A flat monitor on the desk top z0: a thin housing with a narrow bezel and a deeper chin, a rounded hump on its
    back, a neck down to a foot; its bottom `lift` over the top. facing -1: the glass looks -Y; +1: +Y (a counter whose
    sitter is behind it). Returns (housing parts, glass) — office_desks.monitor with a lower neck."""
    zc = z0 + lift + h / 2
    sy = -facing                                                      # +1: the housing behind the glass is at +Y
    yc = y_glass + sy * depth / 2
    housing = [s.rbox((w, depth, h), (x, yc, zc), r=0.006, seg=2),
               s.rbox((w * 0.6, 0.05, h * 0.55), (x, y_glass + sy * (depth + 0.012), zc), r=0.018, seg=2),
               s.rbox((0.06, 0.028, lift + 0.08), (x, y_glass + sy * (depth + 0.04), z0 + (lift + 0.08) / 2 + 0.006), r=0.011, seg=2),
               s.rbox((0.22, 0.16, 0.012), (x, y_glass + sy * (depth + 0.03), z0 + 0.0045), r=0.006, seg=2)]
    chin = 0.022
    gw, gh = w - 0.022, h - 0.011 - chin
    glass = s.rbox((gw, 0.004, gh), (x, y_glass - sy * 0.001, zc + (chin - 0.011) / 2), r=0.0008, seg=1)
    return housing, glass


# --------------------------------------------------------------------------- the meeting table

def model_meeting_table():
    """Meeting table 3.2 x 1.3 for eight to ten, top at 0.78 (the footprint and the top as before: Furnisher's item
    lies at 0.78). A 36 mm veneered top of barrel plan (an 18 mm visible edge over a board set 2 cm in), floating over a dark steel
    under-frame set 9 cm in (the shadow line that draws the top's edge from across the room); two powder-coated steel
    trapezoid legs of 70 x 50 tube — a foot rail on levelling glides, posts leaning in, a top rail screwed under the top —
    32 cm in from the ends, clear of the chairs; a cable tray (a steel channel) hung under the middle between them, and
    a satin-aluminium power box with two flaps set flush in the top's centre. What reads at 3–5 m: the thin pale top
    over its shadow, the two dark frames with the light through them, the bright lid in the middle."""
    top_z, t = 0.78, 0.036
    under = top_z - t
    # the top: a barrel plan (1.3 across the middle, 1.22 at the ends, tight round corners), two boards — the visible
    # 18 mm edge and a board 2 cm in under it (the edge reads thin and sharp, the top heavy)
    parts = {"Body": [slab(boat_outline(1.6, 0.65, 0.61, 0.07, n=16, n_end=6), under + 0.016, top_z, bevel=0.007, seg=2),
                      slab(boat_outline(1.58, 0.63, 0.59, 0.06, n=16, n_end=6), under, under + 0.019, bevel=0.004, seg=1)]}
    frame, glides = [], []
    # the under-frame: two long rails and the legs' top rails, 3 mm into the top's underside
    for sy in (-1, 1):
        frame.append(s.rbox((2.86, 0.04, 0.05), (0, sy * 0.46, under - 0.022), r=0.006, seg=1))
    lx = 1.28
    for sx in (-1, 1):
        x = sx * lx
        frame.append(s.rbox((0.07, 1.02, 0.045), (x, 0, under - 0.0195), r=0.008, seg=2))              # top rail, into the long rails
        frame.append(s.rbox((0.08, 1.1, 0.045), (x, 0, 0.0385), r=0.01, seg=2))                        # foot rail 16..61 mm
        for sy in (-1, 1):
            # a post leaning in: from the foot rail's end (y 0.47) up to the top rail (y 0.36)
            y0, y1, z0, z1 = sy * 0.47, sy * 0.36, 0.04, under - 0.03
            ln = math.hypot(y1 - y0, z1 - z0)
            ang = math.atan2(y1 - y0, z1 - z0)
            post = s.rbox((0.07, 0.05, ln + 0.03), (0, 0, 0), r=0.008, seg=1)
            s.place(post, (x, (y0 + y1) / 2, (z0 + z1) / 2), (-ang, 0, 0))
            frame.append(post)
        glides += bracket_feet([x], (-0.5, 0.5), z=0.0, r=0.018, h=0.02)
    # the cable tray: a steel channel 2.2 long under the middle, hung from the long rails' cross bars
    tray_z0, tray_z1 = 0.62, 0.70
    tray = [s.rbox((2.19, 0.236, 0.006), (0, 0, tray_z0 + 0.006), r=0.002, seg=1)]           # (its faces off the sides')
    tray += [s.rbox((2.2, 0.006, tray_z1 - tray_z0), (0, sy * 0.117, (tray_z0 + tray_z1) / 2), r=0.002, seg=1) for sy in (-1, 1)]
    for x in (-0.9, 0.0, 0.9):
        tray.append(s.rbox((0.04, 0.96, 0.03), (x, 0, under - 0.012), r=0.005, seg=1))               # cross bar under the top
        for sy in (-1, 1):
            tray.append(s.rbox((0.03, 0.004, under - 0.024 - tray_z1 + 0.02), (x, sy * 0.121, (under - 0.024 + tray_z1 - 0.02) / 2),
                               r=0.0015, seg=1))                                                    # hangers, into the bar and the tray
    parts["AccentFrame"] = frame + tray
    parts["AccentGlide"] = glides
    parts["TrimLid"] = [flush_lid(0, 0, top_z + 0.0015, 0.42, 0.15)]
    for name, bms in parts.items():
        s.part(name, bms)
    extra = []
    for sx in (-1, 1):                                   # the screws of the top rails, the glides' adjusting nuts
        extra += shapebake.rivets([(sx * lx + dx, y, under - 0.042) for dx in (-0.018, 0.018) for y in (-0.3, 0.3)], "-Z",
                                  r=0.004, h=0.001)
    shapebake.detail("meeting_table", extra, waves=0.0)
    return export("meeting_table")


# --------------------------------------------------------------------------- the conference table

def model_conference_table():
    """Boardroom table 3.6 x 1.2, boat-shaped (widest in the middle, elliptic ends), top at 0.75 (the footprint and the
    top as before: Furnisher's item lies at 0.755). A 45 mm veneered top with a soft 1 cm edge over a dark apron set
    7 cm in (its shadow line); two slim veneered column bases (0.3 x 0.5 at the foot flaring to 0.34 x 0.66 under the
    top, corners rounded 5 cm), fluted on the faces the long sides see and with a shadow reveal under the capital, each
    on a satin-steel shoe over a dark plinth set 3 cm in; a steel beam between them under the top (the cables run in
    the bases), two flush power boxes in the top, one for each half of the table. What reads at 3–5 m: the boat outline
    with its thin shadow line, the two flaring fluted columns, the bright shoe and the dark recess at the floor, the lids."""
    top_z = 0.75
    outline = boat_outline(1.8, 0.6, 0.42, 0.2)
    parts = {"Body": [slab(outline, 0.705, top_z, bevel=0.01, seg=3)]}
    apron = [slab(inset_outline(outline, 0.955, 0.88), 0.668, 0.708, bevel=0.004, seg=1)]
    bases = []
    kicks = []
    band = []
    # each base: a slim veneered column, its plan a long rounded oblong (0.3 x 0.5 at the foot flaring to 0.34 x 0.66
    # under the top), reeded on the faces the table's long sides see (three flutes the lamp picks out), a shadow reveal under its capital;
    # it stands on a satin-steel shoe over a dark plinth set 3 cm in (the recessed plinth: a line of shadow at the floor)
    z0, z1 = 0.085, 0.673                           # the column (into the apron at the top)
    bw, bd = 0.3, 0.5
    for sx in (-1, 1):
        x = sx * 1.0
        col = s.rbox((bw, bd, z1 - z0), (0, 0, (z0 + z1) / 2), r=0.05, seg=2, taper=(0.34 / bw, 0.66 / bd))
        for gx in (-0.075, 0.0, 0.075):             # three flutes up the faces the table's sides see
            s.groove(col, "X", gx, 0.016, 0.005)
        s.groove(col, "Z", z1 - 0.07, 0.014, 0.006)  # the reveal under the capital
        bases.append(s.place(col, (x, 0, 0)))
        kicks.append(s.rbox((bw - 0.06, bd - 0.06, 0.066), (x, 0, 0.033), r=0.012, seg=2))
        band.append(s.rbox((bw + 0.012, bd + 0.012, 0.026), (x, 0, 0.066 + 0.011), r=0.02, seg=2))   # the shoe, 6 mm proud

    apron.append(s.rbox((1.78, 0.07, 0.06), (0, 0, 0.66), r=0.008, seg=1))                         # the beam, into both bases
    parts["BodyBase"] = bases
    parts["AccentApron"] = apron
    parts["AccentKick"] = kicks
    parts["TrimBand"] = band
    parts["TrimLid"] = [flush_lid(x, 0, top_z + 0.0015, 0.32, 0.14) for x in (-0.62, 0.62)]
    for name, bms in parts.items():
        s.part(name, bms)
    shapebake.detail("conference_table", [], waves=0.0)
    return export("conference_table")


# --------------------------------------------------------------------------- the reception desk

def model_reception_desk():
    """Lobby front counter 2.5 x 0.88 (the footprint as before; the visitor at -Y, the receptionist at +Y): a front of
    18 vertical veneered slats with dark gaps over a black backer — the counter's face, the one thing every lobby
    shows first — between two 40 mm end panels with soft edges standing 2 cm proud of it; a 41 mm pale solid-surface transaction ledge
    at 1.26..1.30 (as before) with a rounded front edge, overhanging the slats 8 cm (its deep shadow line) and floating
    18 mm over the front's cap on satin-steel stand-offs; a dark plinth set 5 cm back under the slats. Behind: a pale
    laminate work top at 0.918 (as before: the office desk's), a three-drawer pedestal under it (a hollow carcass, the
    drawers open towards the receptionist), a pale lining under the ledge's back edge on three steel brackets; on the
    work top a monitor facing the receptionist and a desk phone (no keyboard: one baked in looked like the hacker's). What reads at 3–5 m: the rhythm of the slats, the bright ledge and its shadow, the dark
    gap at the floor, the end panels framing it all."""
    W = 2.4                                         # between the end panels' outer faces
    xe = W / 2 - 0.04                               # the end panels' inner faces (1.16)
    y_face = -0.40                                  # the slats' faces
    cap_z = 1.24                                    # the front's cap
    ledge_z0, ledge_z1 = 1.258, 1.299
    top_z = 0.918
    body = []
    for sx in (-1, 1):                              # the end panels: 40 mm, front edge 2 cm proud of the slats
        body.append(s.rbox((0.04, 0.82, cap_z), (sx * (xe + 0.02), -0.01, cap_z / 2), r=0.012, seg=3))
    # the slats: 115 mm boards with 14 mm dark gaps (fewer and wider: 26 shimmered into stripes at 64 px), 22 mm thick, 2 mm into the backer; from over the plinth to under the cap
    n = 18
    pitch = (2 * xe) / n
    sw = pitch - 0.014
    slat_z0, slat_z1 = 0.105, cap_z - 0.016
    for k in range(n):
        x = -xe + pitch * (k + 0.5)
        body.append(s.rbox((sw, 0.022, slat_z1 - slat_z0), (x, y_face + 0.011, (slat_z0 + slat_z1) / 2), r=0.004, seg=1,
                            vertical_only=True))                     # (their ends are in the cap's shadow and over the plinth)
    # the cap: a board over the slats and the backer, its ends 2 mm into the end panels, 3 mm over the slats' tops
    body.append(s.rbox((2 * xe + 0.004, 0.072, 0.019), (0, y_face + 0.032, cap_z - 0.0095), r=0.004, seg=2))
    parts = {"Body": body}
    parts["AccentBacker"] = [s.rbox((2 * xe + 0.004, 0.024, cap_z - 0.015 - 0.09), (0, y_face + 0.033, 0.09 + (cap_z - 0.015 - 0.09) / 2),
                                    r=0.002, seg=1)]
    parts["AccentKick"] = [s.rbox((2 * xe + 0.004, 0.30, 0.11), (0, -0.20, 0.055), r=0.003, seg=1)]   # 5 cm behind the slats, under the front
    # the transaction ledge (as before: 2.5 wide, -0.48 .. , 1.258 .. 1.299), its front edge rounded
    ledge = s.rbox((2.5, 0.28, ledge_z1 - ledge_z0), (0, -0.48 + 0.14, (ledge_z0 + ledge_z1) / 2), r=0.016, seg=3)
    parts["Accent"] = [ledge]
    pins = []
    for x in (-1.0, -0.5, 0.0, 0.5, 1.0):
        pins.append(s.rcyl(0.011, ledge_z0 - cap_z + 0.006, (x, y_face + 0.034, (cap_z + ledge_z0) / 2), seg=10, r=0.0015, bevel_seg=1))
    # the staff side: a lining panel under the ledge's back edge, from the work top to the ledge, and its brackets
    lin_y0, lin_y1 = y_face + 0.044, y_face + 0.062
    lining = [s.rbox((2 * xe + 0.004, lin_y1 - lin_y0, ledge_z0 - top_z + 0.004), (0, (lin_y0 + lin_y1) / 2, (top_z + ledge_z0) / 2),
                     r=0.002, seg=1)]
    for x in (-0.8, 0.0, 0.8):                      # L brackets: a plate on the lining, a plate under the ledge
        pins.append(s.rbox((0.03, 0.004, 0.12), (x, lin_y1 + 0.001, ledge_z0 - 0.06), r=0.0015, seg=1))
        pins.append(s.rbox((0.03, 0.10, 0.004), (x, lin_y1 + 0.05, ledge_z0 - 0.0015), r=0.0015, seg=1))
    parts["TrimPin"] = pins
    # the work top: 30 mm pale laminate between the end panels (2 mm into them), from the lining to 3 cm short of their back
    wt_y0, wt_y1 = lin_y1 - 0.003, 0.37
    worktop = [s.rbox((2 * xe + 0.004, wt_y1 - wt_y0, 0.03), (0, (wt_y0 + wt_y1) / 2, top_z - 0.015), r=0.004, seg=2)]
    # the pedestal under it at Blender -X, its front to the receptionist (+Y): a hollow carcass (built facing -Y, then
    # mirrored), three drawers with 4 mm gaps (BodyDrawer0 bottom .. 2 top: a box behind each front), a lip pull each
    px, pw, p_front = -0.84, 0.42, 0.33

    def to_back(bms):
        for bm in bms:
            s.place(bm, scale=(1, -1, 1))
        return bms
    ped = to_back(s.cupboard(px - pw / 2, px + pw / 2, -p_front, -p_front + 0.56, 0.108, top_z - 0.026, t=0.018, r=0.003))
    fronts = [(0.115, 0.43, 0.26), (0.434, 0.66, 0.17), (0.664, top_z - 0.034, 0.12)]
    for k, (z0, z1, h) in enumerate(fronts):
        front = s.rbox((pw - 0.006, 0.02, z1 - z0), (px, p_front + 0.008, (z0 + z1) / 2), r=0.003, seg=2)
        tray = to_back(s.tray(px - pw / 2 + 0.024, px + pw / 2 - 0.024, -p_front, -p_front + 0.5, z0 + 0.016, h, t=0.012, r=0.0))
        parts[f"BodyDrawer{k}"] = [front] + tray
        parts[f"AccentPullDrawer{k}"] = [s.rbox((0.2, 0.03, 0.012), (px, p_front + 0.018 + 0.012, z1 - 0.008), r=0.003, seg=1)]
    parts["AccentTop"] = worktop + lining + ped
    # the monitor (facing the receptionist at +Y), its cable down behind the work top
    housing, glass = monitor(0.4, 0.15, top_z, 0.55, 0.32, lift=0.1, facing=1)
    parts["AccentMonitor"] = housing
    parts["Eye"] = [glass]
    # a desk phone: a wedge body, the handset in its cradle, a dark key field
    ph_x, ph_y = -0.2, 0.12
    phone = [s.rbox((0.2, 0.19, 0.05), (ph_x, ph_y, top_z + 0.022), r=0.012, seg=2, taper=(1.0, 0.7)),
             s.rbox((0.055, 0.2, 0.035), (ph_x - 0.06, ph_y - 0.005, top_z + 0.058), r=0.016, seg=2)]
    parts["AccentPhone"] = phone
    for name, bms in parts.items():
        s.part(name, bms)
    shapebake.detail("reception_desk", [], waves=0.0)
    return export("reception_desk")


# --------------------------------------------------------------------------- the executive desk

def bail_pull(x, z, y_face, width=0.15):
    """A cast brass drawer pull: a backplate 3.5 cm tall with rounded ends lying on the front, two posts and a bail
    hanging from them — the warm mark on each drawer that reads across the room."""
    plate = s.rbox((width, 0.006, 0.036), (x, y_face - 0.001, z), r=0.0028, seg=1)
    out = [plate]
    for dx in (-1, 1):
        out.append(s.rcyl(0.0065, 0.016, (x + dx * (width / 2 - 0.022), y_face - 0.009, z + 0.006), axis="Y", seg=8, r=0.002, bevel_seg=1))
    span = width / 2 - 0.022
    # the bail: three straight round bars (a curve tube came out inside out after meshfix on one drawer)
    pts = [(x - span, y_face - 0.016, z + 0.006), (x - span * 0.75, y_face - 0.021, z - 0.016),
           (x + span * 0.75, y_face - 0.021, z - 0.016), (x + span, y_face - 0.016, z + 0.006)]
    for p0, p1 in zip(pts, pts[1:]):
        out.append(rod(p0, p1, 0.0045))
    return out


def rod(p0, p1, r, seg=8):
    """A straight round bar from p0 to p1, 3 mm longer at each end (into what it joins)."""
    from mathutils import Vector
    d = Vector(p1) - Vector(p0)
    bm = s.rcyl(r, d.length + 0.006, (0, 0, 0), seg=seg, r=0.0, bevel_seg=1)      # (its ends are inside what it joins)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    bmesh.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=q.to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(Vector(p0) + Vector(p1)) / 2, verts=bm.verts)
    return bm


def raised_field(size, loc, axis="-Y", proud=0.004, r=0.004):
    """A raised (fielded) panel on a face: a slab `proud` out of the face looking along axis, sunk 2 mm into it,
    its edges rounded — the panel of a traditional desk's fronts, sides and back. size: across the face (w, h)."""
    w, h = size
    t = proud + 0.002
    off = proud / 2 - 0.001
    x, y, z = loc
    if axis == "-Y":
        return s.rbox((w, t, h), (x, y - off, z), r=r, seg=1)
    if axis == "Y":
        return s.rbox((w, t, h), (x, y + off, z), r=r, seg=1)
    if axis == "X":
        return s.rbox((t, w, h), (x + off, y, z), r=r, seg=1)
    return s.rbox((t, w, h), (x - off, y, z), r=r, seg=1)


def model_executive_desk():
    """Executive desk 1.8 x 0.9, top at 0.76 (the footprint, the top and the drawers as before: Furnisher's item lies at
    0.765, Items.Storage slides BodyDrawer0..2 at Blender -X and 3..5 at +X, bottom to top — a deep file drawer and two
    box drawers each). The traditional double-pedestal desk in walnut: a top of two stepped boards (a moulded edge),
    a green leather writing inlay; two pedestals on a solid base moulding standing proud of them, every outer side and
    back with two raised fields, the drawer fronts overlaid with 6 mm dark gaps and a raised field each, a cast brass
    bail pull on every one and a lock in the top ones; an apron rail with a long raised field over the kneehole, a modesty panel with raised
    fields set 3 cm back between the pedestals (the side the guests and the door see: the desk stands with its drawers to the boss); a banker's lamp at
    the back left — a brass base and stem, a green glass shade, its glow under it (Eye). What reads at 3–5 m: the
    stepped edge of the dark top and its pale inlay, the raised panels catching the lamp, the brass marks on the
    drawers, the base line at the floor, the green shade."""
    top_z = 0.76
    t1 = 0.025                                      # the upper board
    parts = {}
    body = [s.rbox((1.8, 0.9, t1), (0, 0, top_z - t1 / 2), r=0.008, seg=2),
            s.rbox((1.774, 0.874, 0.022), (0, 0, top_z - t1 - 0.011 + 0.003), r=0.006, seg=2)]
    under = top_z - t1 - 0.022 + 0.003               # 0.716: the stepped board's underside
    ped_y0, ped_y1 = -0.40, 0.42                    # the pedestal carcass's front edge and back
    base_z = 0.078
    pulls, k = {}, 0
    for sx in (-1, 1):
        x = sx * 0.64
        x0, x1 = x - 0.22, x + 0.22
        body += s.cupboard(x0, x1, ped_y0, ped_y1, base_z - 0.004, under + 0.002, t=0.019, shelves=(0.386, 0.542), r=0.003)
        # the base moulding: proud of the sides by 8 mm and of the fronts by 5 mm, its top edge rounded
        # (two steps: a plinth on the floor and a moulding over it, each standing out of the one above)
        body.append(s.rbox((0.47, 0.876, 0.05), (x, 0.004, 0.025), r=0.006, seg=2))
        body.append(s.rbox((0.456, 0.862, base_z - 0.045), (x, 0.003, 0.045 + (base_z - 0.045) / 2), r=0.008, seg=2))
        # raised fields: two on the outer side, two on the back
        xo = x1 if sx > 0 else x0
        for z0, z1 in ((0.11, 0.39), (0.43, 0.68)):
            body.append(raised_field((0.66, z1 - z0), (xo, 0.005, (z0 + z1) / 2), axis="X" if sx > 0 else "-X"))
            body.append(raised_field((0.33, z1 - z0), (x, ped_y1 - 0.002, (z0 + z1) / 2), axis="Y"))   # (on the back panel's face)
        # the drawers: overlay fronts with 6 mm gaps (dark: they look 2.5 cm into the carcass, and the fronts' 7 mm
        # rounded edges turn away from the lamp either side of them), a raised field each, the box behind
        for z0, z1, h in ((base_z + 0.01, 0.383, 0.25), (0.389, 0.539, 0.1), (0.545, 0.696, 0.1)):
            face = ped_y0 - 0.024                   # the front's face (2 mm of its back into the carcass's edge)
            front = s.rbox((0.428, 0.022, z1 - z0), (x, face + 0.011, (z0 + z1) / 2), r=0.007, seg=2)
            field = raised_field((0.428 - 0.07, z1 - z0 - 0.06), (x, face, (z0 + z1) / 2), axis="-Y", proud=0.005, r=0.005)
            drawer = [front, field]
            drawer += s.tray(x - 0.2, x + 0.2, face + 0.02, 0.25, z0 + 0.012, h, t=0.012, r=0.0)          # (2 mm into the front)
            parts[f"BodyDrawer{k}"] = drawer
            pz = z1 - 0.07 if z1 - z0 > 0.2 else (z0 + z1) / 2
            pull = bail_pull(x, pz, face - 0.005)
            if z1 > 0.6 and sx < 0:                 # the lock (one, in the top drawer at Blender -X), over the pull
                pull.append(s.rcyl(0.008, 0.01, (x, face - 0.003, z1 - 0.016), axis="Y", seg=12, r=0.0025, bevel_seg=1))   # (over the field)
            pulls[k] = pull
            k += 1
    # the modesty panel, 3 cm in from the pedestals' backs, into their inner sides; raised fields on the guests' side
    my0, my1 = 0.39, 0.41
    body.append(s.rbox((2 * 0.42 + 0.008, my1 - my0, under - 0.2), (0, (my0 + my1) / 2, 0.2 + (under - 0.2) / 2 + 0.001), r=0.004, seg=2))
    for x in (-0.2, 0.2):
        body.append(raised_field((0.36, under - 0.2 - 0.08), (x, my1, 0.2 + (under - 0.2) / 2), axis="Y"))
    # the apron over the kneehole: a rail flush with the drawer fronts, into both pedestals, a long raised field on it
    ay = ped_y0 - 0.024
    body.append(s.rbox((2 * 0.42 + 0.008, 0.022, 0.085), (0, ay + 0.011, under - 0.0415), r=0.004, seg=1))
    body.append(raised_field((0.74, 0.045), (0, ay, under - 0.0425), axis="-Y", proud=0.004))
    parts["Body"] = body
    parts["Trim"] = [s.rbox((1.0, 0.5, 0.004), (0, -0.03, top_z + 0.0005), r=0.0015, seg=1)]       # the leather inlay, 2.5 mm proud
    # the banker's lamp at the back left
    lx, ly = -0.64, 0.25
    lamp = [s.lathe([(0.0, top_z - 0.002), (0.08, top_z - 0.002), (0.081, top_z + 0.006), (0.072, top_z + 0.016),
                     (0.03, top_z + 0.024), (0.016, top_z + 0.032), (0.0, top_z + 0.033)], seg=16, loc=(lx, ly, 0)),
            s.rcyl(0.007, 0.22, (lx, ly, top_z + 0.13), seg=10, r=0.002, bevel_seg=1),                 # the stem
            s.rbox((0.22, 0.012, 0.012), (lx, ly, top_z + 0.24), r=0.004, seg=1),                     # the harp across
            ]
    for dx in (-1, 1):
        lamp.append(s.rcyl(0.005, 0.035, (lx + dx * 0.1, ly, top_z + 0.255), seg=8, r=0.0015, bevel_seg=1))   # harp arms up into the shade
    lamp.append(s.rcyl(0.0016, 0.055, (lx + 0.06, ly - 0.036, top_z + 0.222), seg=6, r=0.0005, bevel_seg=1))   # the pull chain
    lamp.append(s.ball(0.006, (lx + 0.06, ly - 0.036, top_z + 0.194), seg=8))                         # and its bob
    shade = s.rbox((0.27, 0.12, 0.075), (lx, ly - 0.012, top_z + 0.285), r=0.036, seg=3, rot=(math.radians(-14), 0, 0))
    parts["AccentLamp"] = lamp
    parts["AccentShade"] = [shade]
    parts["Eye"] = [s.rbox((0.2, 0.075, 0.01), (lx, ly - 0.012, top_z + 0.249), r=0.004, seg=1, rot=(math.radians(-14), 0, 0))]
    for name, bms in parts.items():
        s.part(name, bms)
    for k, bms in pulls.items():
        s.part(f"AccentPullDrawer{k}", bms)
    shapebake.detail("executive_desk", [], waves=0.0)
    return export("executive_desk")


MODELS = {
    "meeting_table": model_meeting_table,
    "conference_table": model_conference_table,
    "reception_desk": model_reception_desk,
    "executive_desk": model_executive_desk,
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
