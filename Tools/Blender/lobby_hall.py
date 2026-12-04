"""Lobby and hall furniture modelled as the things they are (skill designed-model): the office lobby's speed gate
(PropKind.SecurityTurnstile), the long hall bench (HallBench), the apartment block's post boxes (Mailboxes), the flat
hallway's wall coat rail with its hat shelf (HallHooks) and the lounge's round lamp table (SideTable). They used to be
made by rooms2_work.py (the turnstile), rooms2_tech.py (the bench), apartments.py (post boxes, the rail — with coats)
and rooms2_home.py (the side table); the rail the game showed was variants.py's hall_hooks_bare.

House language (office_tables.py, hospital_ward.py, home_kitchen.py): each part of another material its own name, dark
gaps 4-6 mm round every panel and door, a dark recessed plinth or glides lifting the piece off the floor, no big face
left bare (seams, frames, slats), hardware big enough to read at 3-5 m, fine detail (screws) only in the baked maps.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/lobby_hall.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx;
       SHAPEBAKE=security_turnstile,hall_bench,mailboxes,hall_hooks,side_table bakes their maps — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Wall pieces (post boxes, the rail) keep their real height with the back
flush with the footprint's back (+Y). Object names are material roles: Body, Accent…, Trim… (the prefab's trim
material: the turnstile's glass, the post boxes' steel, the side table's printed book), Eye (glows). Nothing here opens.

hall_hooks is the bare rail (the game hangs its garments, AssetBuilder.Variants.HookGarments): its hooks' cradles are
hall_hooks_bare's (Tools/Blender/variants_contract.json, holder hall_hooks_bare — five lower hooks, cradle at Unity
(x, 1.6944, -0.0859), five upper at (x, 1.754, -0.124), x = -0.4 … 0.4), so the garments fitted to those points hang right.
"""
import math
import os
import sys

import bmesh

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import printed  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from bathrooms import prism as plate_yz  # noqa: E402  (a plate of any outline in the YZ plane)
from hospital_ward import leg  # noqa: E402  (a tapered round bar)
from office_tables import rounded_outline, slab  # noqa: E402
from rooms2_work import revolve, rounded_rect  # noqa: E402
from rooms_wet import frame  # noqa: E402
from variants import catmull, circle, cradle_of, sweep  # noqa: E402  (the hall rail's hook path, read only)
from variants import knob as ball_tip  # noqa: E402

DEG = math.pi / 180


def export(filename, parts, soft=()):
    """The parts (name → shapes) as objects (with any already in the scene: the printed book), meshfix (it stands on the
    floor), the bounding box (Blender and Unity terms) and triangles printed, then the FBX into <root>/Props/.
    soft: smooth castings (glazed ceramic, glass) — plain smooth normals split only at 60° creases."""
    import bpy
    for name, bms in parts.items():
        if bms:
            if name in soft:
                s.part(name, bms, sharp_angle=60.0, weighted=False)
            else:
                s.part(name, bms)
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    lo, hi, tris = Vector((1e9,) * 3), Vector((-1e9,) * 3), 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo, hi = Vector(map(min, lo, w)), Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: blender x {lo.x:.3f}..{hi.x:.3f} y {lo.y:.3f}..{hi.y:.3f} z {lo.z:.3f}..{hi.z:.3f}"
          f"  unity x {-hi.x:.3f}..{-lo.x:.3f} z {-hi.y:.3f}..{-lo.y:.3f}  tris {tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def rounded_plate(y0, y1, z0, z1, rad, round_corners=(True, True, True, True), n=5):
    """Outline (y, z) of a rectangle whose chosen corners (y1z0, y1z1, y0z1, y0z0) are rounded."""
    pts = []
    corners = ((y1 - rad, z0 + rad, -90), (y1 - rad, z1 - rad, 0), (y0 + rad, z1 - rad, 90), (y0 + rad, z0 + rad, 180))
    sharp = ((y1, z0), (y1, z1), (y0, z1), (y0, z0))
    for (cy, cz, a0), keep, p in zip(corners, round_corners, sharp):
        if not keep:
            pts.append(p)
            continue
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            pts.append((cy + rad * math.cos(a), cz + rad * math.sin(a)))
    return pts


# --------------------------------------------------------------------------- the speed gate

def model_security_turnstile():
    """Lobby speed gate 1.2 x 0.6 x 1.0 (the footprint as before; Furnisher.Rooms stands three in a row along X, 1.22
    apart, each solid — the prefab's collider): one gate cabinet with its two glass wings shut across the lanes either
    side, so three in a row read as a line of speed lanes with the wings meeting in each. How it is made: a brushed
    stainless cabinet 0.2 wide and 0.56 long running WITH the lane (along Y, people walk from the front), its sheet in one
    piece with the end castings joined at two dark vertical seams and a toe seam over a dark plinth set 2 cm in; a 40 mm
    black glass top overhanging it with a glowing LED band right under it all round; on the top a card reader at the
    entry end and a lit lane arrow at the exit end; on each end a dark indicator window with a lit arrow; at the middle
    of each long (lane-facing) side a dark brush-seal slot from which a 12 mm toughened glass wing stands out 42 cm across
    the lane — closed, as a gate stands — held at its root by two satin-steel clamps, its free corners rounded.

    What reads at 3-5 m: the narrow bright steel post with its black top and the glowing line under it, the two clear
    wings standing out from its waist across the lanes, the lit arrows at its ends, the dark notch at the floor."""
    P = {k: [] for k in ("Body", "AccentTop", "AccentKick", "AccentSeal", "AccentClamp", "AccentReader", "Trim", "Eye")}
    W, L = 0.2, 0.56                                         # the cabinet across and along the lane
    body = s.rbox((W, L, 0.873), (0.0, 0.0, 0.0855 + 0.4365), r=0.012, seg=2)
    for y in (-0.2, 0.2):
        s.groove(body, "Y", y, 0.005, 0.003)                 # the sheet's joints with the end castings
    s.groove(body, "Z", 0.135, 0.005, 0.003)                 # the toe panel's joint
    P["Body"].append(body)
    P["AccentKick"].append(s.rbox((W - 0.04, L - 0.04, 0.09), (0.0, 0.0, 0.045), r=0.006, seg=1))
    P["AccentTop"].append(s.rbox((W + 0.026, L + 0.03, 0.04), (0.0, 0.0, 0.975), r=0.01, seg=2))
    # the LED band: a 16 mm strip 2.5 mm proud of the steel all round, right under the top (its shadow line)
    P["Eye"].append(s.rbox((W + 0.005, L + 0.005, 0.016), (0.0, 0.0, 0.94), r=0.014, seg=2))
    # on the top: the reader at the entry end (dark plastic, a lit target on it), the lane arrow at the exit end
    P["AccentReader"].append(s.rbox((0.12, 0.13, 0.022), (0.0, -0.13, 1.003), r=0.008, seg=2))
    P["Eye"].append(s.rbox((0.07, 0.07, 0.006), (0.0, -0.13, 1.0145), r=0.003, seg=1))
    P["Eye"].append(s.rbox((0.05, 0.05, 0.006), (0.0, 0.205, 0.9945), r=0.002, seg=1, rot=(0, 0, 45 * DEG)))
    P["Eye"].append(s.rbox((0.026, 0.07, 0.006), (0.0, 0.15, 0.9945), r=0.002, seg=1))
    extra = []
    for sy in (-1, 1):
        # each end: a dark indicator window, 3 mm into the casting, an upward arrow of 8 mm light bars on it
        ye = sy * L / 2
        P["AccentReader"].append(s.rbox((0.13, 0.008, 0.2), (0.0, ye + sy * 0.001, 0.78), r=0.004, seg=1))
        ya = ye + sy * 0.0055
        P["Eye"].append(s.rbox((0.008, 0.004, 0.085), (0.0, ya, 0.775), r=0.0))
        for sx in (-1, 1):
            P["Eye"].append(s.rbox((0.008, 0.004, 0.06), (sx * 0.0195, ya, 0.8045), r=0.0, rot=(0, -sx * 45 * DEG, 0)))
        extra += shapebake.rivets([(x, ye + sy * 0.0002, z) for x in (-0.07, 0.07) for z in (0.17, 0.9)],
                                  "Y" if sy > 0 else "-Y", r=0.004, h=0.0008)
    for sx in (-1, 1):
        # the wing: outline (u along the lane's width, z), its root 2 cm inside the steel, the free corners rounded;
        # built as a YZ plate and turned into the XZ plane (shut across the lane)
        pts = rounded_plate(0.08, 0.52, 0.3, 0.93, 0.12, (True, True, False, False))
        wing = plate_yz(pts, -0.006, 0.006)
        for v in wing.verts:
            v.co.x, v.co.y = sx * v.co.y, v.co.x
        bmesh.ops.recalc_face_normals(wing, faces=wing.faces)
        s.bevel_edges(wing, 0.0025, 1, angle=30)
        P["Trim"].append(wing)
        # the slot it comes out of: a dark brush seal 3.4 cm wide, 2 mm proud of the steel side
        P["AccentSeal"].append(s.rbox((0.008, 0.034, 0.68), (sx * (W / 2 + 0.001), 0.0, 0.59), r=0.003, seg=1))
        # the clamps at its root, gripping the glass (satin steel)
        for z in (0.4, 0.84):
            P["AccentClamp"].append(s.rbox((0.05, 0.034, 0.08), (sx * (W / 2 + 0.022), 0.0, z), r=0.008, seg=2))
        extra += shapebake.rivets([(sx * (W / 2 + 0.0002), y, z) for y in (-0.24, 0.24) for z in (0.17, 0.9)],
                                  "X" if sx > 0 else "-X", r=0.004, h=0.0008)
    shapebake.detail("security_turnstile", extra, waves=0.0002, wavy=("Body",))
    return export("security_turnstile", P)


# --------------------------------------------------------------------------- the hall bench

def model_hall_bench():
    """Long hall bench 1.8 x 0.48, seat at 0.45 (the footprint and the seat as before: Furnisher's find lies on it at
    0.455). How it is made: seven solid oak slats 58 x 32 mm with 9 mm gaps and rounded ends, screwed to two flat-bar
    cross rails; under them two long steel rails; two welded frames of 50 x 40 mm powder-coated steel bar (a closed
    rectangle, the light through it) 18 cm in from the ends, joined low by a stretcher; rubber glides under the frames.

    What reads at 3–5 m: the warm slatted top with its dark stripes, the two dark rectangular frames standing under it
    with the floor seen through them, the overhang of the slats past the frames."""
    P = {k: [] for k in ("Body", "AccentFrame", "AccentGlide")}
    n, w, gap = 7, 0.058, 0.009
    depth = n * w + (n - 1) * gap
    for k in range(n):
        y = -depth / 2 + w / 2 + k * (w + gap)
        P["Body"].append(s.rbox((1.8, w, 0.032), (0.0, y, 0.434), r=0.008, seg=2))
    lx = 0.72
    for sx in (-1, 1):
        x = sx * lx
        # the frame: a closed rectangle of 50 (x) x 40 mm bar from the glides to under the cross rail
        P["AccentFrame"].append(frame((0.05, 0.42, 0.392), (x, 0.0, 0.012 + 0.196), 0.046, r=0.006, seg=2, axis_open="X"))
        # the cross rail the slats are screwed to (2 mm into them)
        P["AccentFrame"].append(s.rbox((0.06, 0.46, 0.022), (x, 0.0, 0.418 - 0.011 + 0.002), r=0.004, seg=1))
        P["AccentGlide"] += [s.rcyl(0.018, 0.014, (x, y, 0.007), seg=10, r=0.003, bevel_seg=1) for y in (-0.17, 0.17)]
    for y in (-0.14, 0.14):                                   # the long rails under the slats, into the cross rails
        P["AccentFrame"].append(s.rbox((2 * lx + 0.02, 0.03, 0.03), (0.0, y, 0.418 - 0.015 + 0.002), r=0.004, seg=1))
    P["AccentFrame"].append(s.rbox((2 * lx - 0.03, 0.04, 0.03), (0.0, 0.0, 0.12), r=0.005, seg=1))   # the stretcher
    extra = []
    for k in range(n):
        y = -depth / 2 + w / 2 + k * (w + gap)
        extra += shapebake.rivets([(sx * lx, y, 0.45) for sx in (-1, 1)], "Z", r=0.005, h=0.0008)
    shapebake.detail("hall_bench", extra, waves=0.0002, wavy=("Body",))
    return export("hall_bench", P)


# --------------------------------------------------------------------------- the post boxes

def model_mailboxes():
    """Apartment block post boxes 1.2 x 0.25, 0.9 to 1.8 up on the entrance hall wall (the footprint and the height as
    before; nothing opens). How it is made: a painted folded-steel carcass 22 cm deep with a 3 cm face frame round a
    grid of 6 x 3 small doors (184 x 267 mm, 1.2 mm sheet with a rolled edge) set in it over a dark back plate, so the
    6 mm gaps between them read as dark lines; on each door a letter slot under a steel hood, a white number plate and
    a little steel lock; a sloping cap on top, a lip at the bottom. The carcass is a real folded box: each side two
    pressed fields with a swage line between them, louvre slots at the top and bottom, screws along the front flange;
    the back a recessed sheet in its folded rim carrying two wall cleats (the only thing touching the wall), the maker's
    plate, keyhole slots; on the right side a cable gland with the intercom cable running back into the wall.

    What reads at 3–5 m: the grid of pale doors drawn by its dark joints inside the frame, a row of dark slots with
    their bright hoods, the white plates and the locks' dots, the cap's shadow line."""
    P = {k: [] for k in ("Body", "AccentBack", "AccentSlot", "AccentPlate", "AccentGland", "Trim")}
    yb = 0.125
    y_cf = -0.085                                             # the carcass's front
    ycb = yb - 0.012                                          # the carcass's back: the cleats stand it off the wall
    carcass = s.rbox((1.19, ycb - y_cf, 0.86), (0.0, (ycb + y_cf) / 2, 1.34), r=0.006, seg=1)
    s.groove(carcass, "Z", 1.34, 0.006, 0.003)                # the sides' swage line (and the back's fold)
    for sx in (-1, 1):                                        # the sides' pressed fields, the folded rim round them
        s.inset_faces(carcass, s.facing((sx, 0, 0), min_area=0.03, tol=0.95), thickness=0.022, depth=-0.003)
    s.inset_faces(carcass, s.facing((0, 1, 0), min_area=0.2, tol=0.95), thickness=0.03, depth=-0.004)
    P["Body"].append(carcass)
    for z in (1.0, 1.66):                                     # the wall cleats: hat-section rails, 2 mm into the back
        P["Body"].append(s.rbox((1.08, yb - 0.0005 - (ycb - 0.006), 0.05), (0.0, (yb - 0.0005 + ycb - 0.006) / 2, z),
                                r=0.004, seg=1))
        P["Body"].append(s.rbox((1.1, 0.006, 0.085), (0.0, ycb - 0.003, z), r=0.002, seg=1))   # its flanges
    P["AccentPlate"].append(s.rbox((0.12, 0.004, 0.07), (0.3, ycb - 0.0045, 1.2), r=0.002, seg=1))  # maker's plate
    # the intercom cable: a gland on the right side low (Blender +X: the viewer's right, Unity mirrors X), the cable
    # running back along the side into the wall
    gx = 0.595
    P["AccentGland"].append(s.lathe([(0.0, 0.0), (0.015, 0.0), (0.015, 0.006), (0.011, 0.009), (0.011, 0.016),
                                     (0.008, 0.018), (0.0, 0.018)], seg=12, axis="X", loc=(gx - 0.003, 0.02, 0.98)))
    P["AccentGland"].append(s.tube([(gx + 0.01, 0.02, 0.98), (gx + 0.015, 0.035, 0.977), (gx + 0.016, 0.08, 0.972),
                                    (gx + 0.016, yb - 0.002, 0.97)], 0.0045, res=0, segments_per=3))
    P["Body"].append(frame((1.2, 0.034, 0.88), (0.0, y_cf - 0.013, 1.34), 0.03, r=0.005, seg=2))       # front -0.115
    P["Body"].append(s.rbox((1.214, 0.25, 0.024), (0.0, 0.0, 1.786), r=0.008, seg=2, taper=(0.985, 0.95)))   # the cap
    P["Body"].append(s.rbox((1.206, 0.236, 0.02), (0.0, 0.007, 0.906), r=0.006, seg=1))                      # the lip
    P["AccentBack"].append(s.rbox((1.146, 0.004, 0.826), (0.0, y_cf - 0.0015, 1.34), r=0.0, seg=1))
    x_in, z_in0, z_in1 = 0.57, 0.93, 1.75
    cw, rh, g_ = 2 * x_in / 6, (z_in1 - z_in0) / 3, 0.008
    y_df, y_db = -0.099, -0.087                               # a door's face (16 mm behind the frame's) and back
    for c in range(6):
        for r_ in range(3):
            x = -x_in + cw * (c + 0.5)
            z = z_in0 + rh * (r_ + 0.5)
            P["Body"].append(s.rbox((cw - g_, y_db - y_df, rh - g_), (x, (y_df + y_db) / 2, z), r=0.004, seg=1))
            zs = z + 0.07
            P["AccentSlot"].append(s.rbox((0.13, 0.006, 0.018), (x, y_df - 0.001, zs), r=0.0, seg=1))
            P["Trim"].append(s.rbox((0.142, 0.022, 0.008), (x, y_df - 0.009, zs + 0.014), r=0.003, seg=1,
                                    rot=(-20 * DEG, 0, 0)))            # the hood over the slot
            P["AccentPlate"].append(s.rbox((0.052, 0.004, 0.028), (x - 0.03, y_df - 0.001, z - 0.015), r=0.0, seg=1))
            P["Trim"].append(s.rcyl(0.010, 0.012, (x + 0.055, y_df - 0.004, z - 0.06), axis="Y", seg=10, r=0.002,
                                    bevel_seg=1))                       # the lock
    extra = []
    for c in range(6):                                        # each door's vent holes (pressed dimples) and the plates' rivets
        for r_ in range(3):
            x = -x_in + cw * (c + 0.5)
            z = z_in0 + rh * (r_ + 0.5)
            extra += shapebake.rivets([(x + dx, y_df + 0.0002, z - 0.105) for dx in (-0.045, -0.015, 0.015, 0.045)],
                                      "-Y", r=0.006, h=0.0008)
    for sx in (-1, 1):                                        # the sides: screws along the front flange, louvre slots
        xf = sx * 0.595
        extra += shapebake.rivets([(xf + sx * 0.0002, -0.07, z) for z in (0.95, 1.15, 1.34, 1.53, 1.73)],
                                  "X" if sx > 0 else "-X", r=0.004, h=0.0008)
        for z0 in (1.22, 1.66):
            extra += [shapebake.plate((0.12, 0.004), (xf + sx * 0.0005 - sx * 0.003, 0.03, z0 + k * 0.012),
                                      axis="X" if sx > 0 else "-X", r=0.0015, proud=0.0008) for k in range(5)]
    for x in (-0.45, 0.45):                                   # the back: keyhole slots, the cleats' screws, the plate's rivets
        extra += [shapebake.plate((0.008, 0.025), (x, ycb - 0.004 + 0.0002, z), axis="Y", r=0.003, proud=0.0008)
                  for z in (1.1, 1.56)]
        extra += shapebake.rivets([(x + dx, yb - 0.0005 + 0.0002, z) for dx in (-0.1, 0.1) for z in (1.0, 1.66)],
                                  "Y", r=0.005, h=0.0008)
    extra += shapebake.rivets([(0.3 + dx, ycb - 0.0025 + 0.0002, 1.2 + dz) for dx in (-0.05, 0.05) for dz in (-0.025, 0.025)],
                              "Y", r=0.003, h=0.0006)
    shapebake.detail("mailboxes", extra, waves=0.00015, wavy=("Body",))
    return export("mailboxes", P)


# --------------------------------------------------------------------------- the hall rail

def model_hall_hooks():
    """Flat hallway coat rail 1.0 wide, 0.3 deep, bare (the game hangs its garments on the hooks: the cradles stand where
    hall_hooks_bare's do — the module docstring). How it is made: a 25 mm beech board 15 cm tall screwed to the wall
    with two beads run along it, a rounded cap rail on top; five cast brass double hooks on oval rosettes — the long
    lower arm with its cradle 9 cm out, the short upper one rising, ball tips; a hat shelf at 1.9 of three beech slats
    on two shaped wooden brackets standing on the cap rail.

    What reads at 3–5 m: the pale board with its bead lines, the row of five bright hooks, the slatted shelf above with
    its dark gaps and the two curved brackets under it."""
    P = {k: [] for k in ("Body", "Accent")}
    yb = 0.175
    yf = yb - 0.025                                           # the board's front face (as hall_hooks_bare's)
    board = s.rbox((1.0, 0.025, 0.15), (0.0, yb - 0.0125, 1.70), r=0.006, seg=2)
    for z in (1.645, 1.755):
        s.groove(board, "Z", z, 0.005, 0.003)                 # the beads
    P["Body"].append(board)
    P["Body"].append(s.rbox((1.02, 0.036, 0.026), (0.0, yb - 0.018, 1.785), r=0.01, seg=2))     # the cap rail
    for k in range(3):                                        # the shelf's slats, 6 mm apart
        sw = 0.092
        y0 = yb - 0.003 - k * (sw + 0.006)
        P["Body"].append(s.rbox((1.0, sw, 0.022), (0.0, y0 - sw / 2, 1.9), r=0.006, seg=2))
    for x in (-0.44, 0.44):                                   # the brackets: a cove under the slats down to the cap
        # (y, z): the back on the wall, the top under the slats, a short front edge, then a cove back to the wall
        pts = [(yb - 0.002, 1.792), (yb - 0.002, 1.892), (-0.098, 1.892), (-0.098, 1.874)]
        pts += [(-0.098 + 0.255 * math.sin(a * DEG), 1.796 + 0.078 * math.cos(a * DEG)) for a in range(10, 91, 10)]
        br = plate_yz(pts, x - 0.011, x + 0.011)
        s.bevel_edges(br, 0.004, 1, angle=30)
        P["Body"].append(br)
    hooks = []
    for x in (-0.4, -0.2, 0.0, 0.2, 0.4):
        P["Accent"].append(s.rcyl(0.024, 0.008, (x, yf - 0.002, 1.722), axis="Y", seg=12, r=0.003, bevel_seg=1))   # the rosette
        low_ctrl = [(x, yf, 1.72), (x, 0.12, 1.703), (x, 0.088, 1.688), (x, 0.068, 1.698), (x, 0.062, 1.722)]
        low = catmull(low_ctrl, 3)
        P["Accent"].append(sweep(low, circle(0.0065, 8), up=(1, 0, 0)))
        P["Accent"].append(ball_tip(0.011, low[-1] + Vector((0, -0.001, 0.005)), seg=10))
        high = catmull([(x, yf, 1.73), (x, 0.125, 1.748), (x, 0.112, 1.785)], 3)
        P["Accent"].append(sweep(high, circle(0.0058, 8), up=(1, 0, 0)))
        P["Accent"].append(ball_tip(0.0095, high[-1] + Vector((0, 0, 0.005)), seg=10))
        c = cradle_of(low_ctrl, 0.0065)
        hooks.append((x, round(-c.y, 4), round(c.z, 4)))
    print("HOOKS lower cradles (unity x, z, y):", [(round(-x, 4), z, y) for x, y, z in hooks])
    extra = []
    for x in (-0.47, 0.47):                                   # the board's screws, the rosettes' screws
        extra += shapebake.rivets([(x, yf - 0.0002, 1.70)], "-Y", r=0.006, h=0.001)
    for x in (-0.4, -0.2, 0.0, 0.2, 0.4):
        extra += shapebake.rivets([(x, yf - 0.006 - 0.0002, z) for z in (1.704, 1.74)], "-Y", r=0.003, h=0.0008)
    shapebake.detail("hall_hooks", extra, waves=0.0)
    return export("hall_hooks", P)


# --------------------------------------------------------------------------- the side table

def model_side_table():
    """Round lamp table 0.5 across, top at 0.55 (the footprint and the top as before: Furnisher's find lies on its front
    half at 0.555; the lamp's light hangs over the shade, GlowLamp). How it is made: a 24 mm veneered top with its edge
    undercut to a thin rim, a ring apron under it, three solid oak legs tapering 36 → 22 mm and splaying out to brass
    ferrules, a round lower shelf they pass through at 0.2; on the top, at the back, a glazed ceramic table lamp
    (a round-bellied base, a brass stem) under a fabric drum shade (it glows), a paperback beside it.

    What reads at 3–5 m: the glowing shade over the round top, the dark-edged top over the thin legs splaying to the
    floor, the second disc low down, the bright ferrules."""
    P = {k: [] for k in ("Body", "AccentLeg", "AccentFerrule", "AccentLampBase", "AccentStem", "Eye")}
    top = s.lathe([(0.0, 0.526), (0.238, 0.526), (0.246, 0.529), (0.25, 0.536), (0.25, 0.542), (0.247, 0.548),
                   (0.241, 0.55), (0.0, 0.55)], seg=40)
    P["Body"].append(top)
    P["Body"].append(s.lathe([(0.0, 0.196), (0.168, 0.196), (0.174, 0.2), (0.174, 0.212), (0.168, 0.216),
                              (0.0, 0.216)], seg=32))                                         # the lower shelf
    P["AccentLeg"].append(revolve(rounded_rect(0.125, 0.145, 0.478, 0.528, 0.006, n=1), seg=32))   # the apron ring
    for k in range(3):
        a = (90 + 120 * k) * DEG
        p0 = Vector((0.135 * math.cos(a), 0.135 * math.sin(a), 0.52))
        p1 = Vector((0.205 * math.cos(a), 0.205 * math.sin(a), 0.03))
        P["AccentLeg"].append(leg(p1, p0, 0.013, 0.021, seg=12))
        P["AccentFerrule"].append(leg(Vector((p1.x * 1.003, p1.y * 1.003, 0.0)), p1 + (p1 - p0).normalized() * -0.03,
                                      0.013, 0.0133, seg=12))
    lx, ly = 0.07, 0.1
    P["AccentLampBase"].append(s.lathe([(0.0, 0.548), (0.045, 0.548), (0.062, 0.565), (0.074, 0.6), (0.07, 0.64),
                                        (0.05, 0.68), (0.022, 0.7), (0.018, 0.712), (0.0, 0.712)], seg=24,
                                       loc=(lx, ly, 0)))
    P["AccentStem"].append(s.lathe([(0.0, 0.706), (0.02, 0.706), (0.021, 0.716), (0.008, 0.722), (0.007, 0.81),
                                    (0.0, 0.81)], seg=12, loc=(lx, ly, 0)))
    P["Eye"].append(s.lathe([(0.0, 0.79), (0.112, 0.79), (0.114, 0.794), (0.096, 0.946), (0.092, 0.95), (0.0, 0.95)],
                            seg=32, loc=(lx, ly, 0)))
    # the paperback lying on the top beside the lamp, its spine to the left (the printed atlas)
    bc = Vector((-0.12, 0.06, 0.5605))
    turn_a = 24 * DEG
    book = s.rbox((0.125, 0.185, 0.022), tuple(bc), r=0.004, seg=1, rot=(0, 0, turn_a))
    turn = Matrix.Rotation(-turn_a, 3, "Z")

    def cover(n, c, co):
        p = turn @ (co - bc)
        if n.z > 0.7:
            return printed.cell_uv(printed.BOOK, p.x / 0.125 + 0.5, p.y / 0.185 + 0.5)
        return printed.cell_uv(printed.CLOTH if (turn @ n).x < -0.5 or n.z < -0.5 else printed.PAPER, p.x + 0.5, p.y + 0.5)
    printed.paint(s.part("Trim", [book]), cover)
    shapebake.detail("side_table", [], waves=0.0)
    return export("side_table", P, soft=("AccentLampBase",))


MODELS = {
    "security_turnstile": model_security_turnstile,
    "hall_bench": model_hall_bench,
    "mailboxes": model_mailboxes,
    "hall_hooks": model_hall_hooks,
    "side_table": model_side_table,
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
