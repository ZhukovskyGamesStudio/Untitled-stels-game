"""Home kitchen, bathroom and hallway furniture modelled as the things they are (skill designed-model): the dining table
(PropKind.DiningTable), the kitchen island (KitchenIsland), the tall pantry cupboard (PantryCabinet), the double vanity
with its mirror (DoubleSink) and the flat's shoe cabinet (ShoeCabinet). They used to be made by rooms2_home.py (the
first four) and apartments.py (the shoe cabinet).

What makes cabinetry read as made (the house language of kitchen.py and home_beds.py): board with thin dark gaps round
every door and drawer, frame-and-panel fronts whose sunk fields catch a shadow line, a dark plinth set back from the
doors, a worktop or top of another material that overhangs with a rounded edge, steel pulls on standoffs, and no big
face left bare — every side is framed, every top is planked or stepped.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/home_kitchen.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx;
       SHAPEBAKE=dining_table,kitchen_island,pantry_cabinet,double_sink,shoe_cabinet bakes their maps — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Object names are material roles: Body, Accent…, Trim…, Eye (the mirror's
glass). Moving parts (Items.Storage): BodyDoor{n}, and Accent…Door{n} riding on door n (the number at the very end). A
door pair opens from its meeting edges; what hides behind a door stands on the compartment's floor (StorageMath.LootPose),
so no shelf is lower than about 0.6 m over it. The heights things are laid on are the old models' (Furnisher's item
spots: the pantry's shelves at 0.91 and 1.31, the vanity's counter at 0.85, the table at 0.75, the island at 0.92).
"""
import math
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from bathrooms import prism as gusset  # noqa: E402  (a plate of any outline in the YZ plane)
from home_beds import carcass, cuts, framed_door, framed_face  # noqa: E402
from rooms2_home import bowl, flip_y  # noqa: E402
from rooms_wet import frame, tile_grooves  # noqa: E402

DEG = math.pi / 180


def export(filename, parts, soft=()):
    """The parts (name → shapes) as objects, meshfix (it stands on the floor; doors and what rides on them stay where
    they are), the bounding box (Blender and Unity terms) and triangles printed, then the FBX into <root>/Props/.
    soft: one smooth casting (a ceramic basin) — plain smooth normals split only at 60° creases."""
    import bpy
    objs = [s.part(name, bms, sharp_angle=60.0, weighted=False) if name in soft else s.part(name, bms)
            for name, bms in parts.items() if bms]
    bpy.context.view_layer.update()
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


# --------------------------------------------------------------------------- hardware

def flat_pull(x, z, y_face, length, axis="X", width=0.022, thick=0.01, stand=0.016):
    """A flat steel bar pull on two round standoffs going 4 mm into the front (home_beds.flat_pull, lighter: the bar's
    edges in one bevel step, the standoffs eight-sided — a room has a dozen of these)."""
    y = y_face - stand
    if axis == "Z":
        bar = s.rbox((width, thick, length), (x, y, z), r=0.004, seg=1)
        ends = [(x, z + d) for d in (-(length / 2 - 0.03), length / 2 - 0.03)]
    else:
        bar = s.rbox((length, thick, width), (x, y, z), r=0.004, seg=1)
        ends = [(x + d, z) for d in (-(length / 2 - 0.03), length / 2 - 0.03)]
    posts = [s.rcyl(0.008, stand + 0.008, (px, y_face - stand / 2 + 0.004, pz), axis="Y", seg=8, r=0.0015, bevel_seg=1)
             for px, pz in ends]
    return [bar] + posts


def knob(x, y_face, z, r=0.015, stand=0.016):
    """A round steel knob on a short neck, the neck 2 mm into a front at y_face looking -Y."""
    neck = s.rcyl(r * 0.45, stand, (x, y_face - stand / 2 + 0.002, z), axis="Y", seg=8, r=0.001, bevel_seg=1)
    head = s.rcyl(r, r * 0.8, (x, y_face - stand - r * 0.3, z), axis="Y", seg=12, r=r * 0.35, bevel_seg=1)
    return [neck, head]


def hardboard_back(x0, x1, z0, z1, y_face, t=0.006, pitch=0.16, inset=0.014, rails=()):
    """A hardboard back (the face at y_face looking +Y, set in behind the carcass's back edges: the reveal) and its
    screws, baked: a row along each edge `inset` in from it at about `pitch`, and along the battens behind at `rails`
    (heights) — a back seen from the room reads as a sheet nailed on, not a slab. Returns (panel, screws)."""
    panel = s.rbox((x1 - x0, t, z1 - z0), ((x0 + x1) / 2, y_face - t / 2, (z0 + z1) / 2), r=0.001, seg=1)
    pts = []
    nx = max(2, round((x1 - x0 - 2 * inset) / pitch) + 1)
    xs = [x0 + inset + (x1 - x0 - 2 * inset) * k / (nx - 1) for k in range(nx)]
    for z in (z0 + inset, z1 - inset, *rails):
        pts += [(x, y_face, z) for x in xs]
    nz = max(2, round((z1 - z0 - 2 * inset) / pitch) + 1)
    for k in range(1, nz - 1):
        z = z0 + inset + (z1 - z0 - 2 * inset) * k / (nz - 1)
        pts += [(x0 + inset, y_face, z), (x1 - inset, y_face, z)]
    return panel, shapebake.rivets(pts, "Y", r=0.0045, h=0.0012)


# --------------------------------------------------------------------------- the dining table

def model_dining_table():
    """Farmhouse dining table 1.6 x 0.9 for six, top at 0.75 (the footprint and the top as before). A 40 mm solid oak
    top of four planks of unequal width with dark V-joints between them, held flat by breadboard ends across the grain
    at both ends (each pinned by three dowels: baked), overhanging the frame by 13 cm at the ends and 5 cm at the sides;
    under it a painted frame — a 10 cm apron set 1 cm behind the legs' faces and four 75 mm square legs tapered on their
    two inside faces only (to 45 mm at the foot), standing on dark glides.

    What reads at 3–5 m: the thick warm top with its plank lines and the two cross-grain ends, its overhang and the
    shadow line of the apron under it, the four pale legs splaying in toward the floor."""
    top_z, t = 0.75, 0.04
    # the top: a field of four planks between two breadboard ends (the field 0.5 mm lower and 1.5 mm thinner, its ends
    # 2 mm inside the breadboards: no two faces in one plane)
    field = s.rbox((1.444, 0.9, t - 0.0015), (0.0, 0.0, top_z - 0.0005 - (t - 0.0015) / 2), r=0.007, seg=2)
    for y in (-0.21, 0.02, 0.235):
        s.groove(field, "Y", y, 0.005, 0.002)
    ends = [s.rbox((0.08, 0.9, t), (sx * 0.76, 0.0, top_z - t / 2), r=0.008, seg=2) for sx in (-1, 1)]
    parts = {"Body": [field, *ends]}
    # the legs: 75 mm under the top, their outer faces plumb, the inner two faces leaning in to 45 mm at the foot
    under = top_z - t
    lx, ly, L, foot = 0.6325, 0.3625, 0.075, 0.045
    z0 = 0.006
    legs = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            leg = s.rbox((L, L, under + 0.002 - z0), (0, 0, 0), r=0.0, seg=1)
            for v in leg.verts:
                if v.co.z < 0:                       # the foot: the inner faces come in
                    if v.co.x * sx < 0:
                        v.co.x += sx * (L - foot)
                    if v.co.y * sy < 0:
                        v.co.y += sy * (L - foot)
            s.bevel_edges(leg, 0.005, 2, angle=20)
            legs.append(s.place(leg, (sx * lx, sy * ly, (under + 0.002 + z0) / 2)))
    # the apron: 22 mm boards 10 cm deep, 1 cm behind the legs' outer faces, 5 mm into the legs, 2 mm into the top
    ah, at = 0.10, 0.022
    az = under + 0.002 - ah / 2
    ay = ly + L / 2 - 0.01 - at / 2
    ax = lx + L / 2 - 0.01 - at / 2
    apron = [s.rbox((2 * (lx - L / 2) + 0.01, at, ah), (0.0, sy * ay, az), r=0.004, seg=2) for sy in (-1, 1)]
    apron += [s.rbox((at, 2 * (ly - L / 2) + 0.01, ah), (sx * ax, 0.0, az), r=0.004, seg=2) for sx in (-1, 1)]
    parts["AccentFrame"] = legs + apron
    parts["AccentGlide"] = [s.rcyl(0.018, 0.008, (sx * (lx + (L - foot) / 2), sy * (ly + (L - foot) / 2), 0.004), seg=12,
                                   r=0.002, bevel_seg=1) for sx in (-1, 1) for sy in (-1, 1)]
    extra = shapebake.rivets([(sx * 0.76, y, top_z) for sx in (-1, 1) for y in (-0.32, 0.0, 0.32)], "Z", r=0.006, h=0.0006)
    shapebake.detail("dining_table", extra, waves=0.0003, wavy=("Body",))
    return export("dining_table", parts)


# --------------------------------------------------------------------------- the kitchen island

def model_kitchen_island():
    """Kitchen island 2.0 x 0.91, worktop at 0.92 (the footprint and the worktop as before). A 40 mm
    pale quartz worktop overhanging the stool side (-Y) by 30 cm on three painted corbels, 2 cm at the ends and 2.5 cm
    over the cook's side; under it a painted cabinet: framed end panels to the floor, a stool-side back of shaker fields
    matching the fronts' columns (a narrow one over each big one), and on the cook's side (+Y) three columns of a drawer over a frame-and-panel door, 4 mm dark gaps between
    every front, steel bar pulls; a dark plinth set back 5 cm on both sides; a ceramic fruit bowl on the overhang.

    What reads at 3–5 m: the thin pale slab floating on its shadow over the slate-blue cabinet, the corbels, the grid of
    fronts with their dark joints and bright pulls, the dark notch at the floor.

    What opens (Items.Storage): the cook side's fronts — the model's back, +Y — so the prefab needs Storage.OpensBack
    (every moving part faces +Y; the stool side has none). Doors BodyDoorL0, BodyDoorL1 (hinged at Blender -X: with
    OpensBack, Storage's "left" is its -transform.right side, Unity +X = Blender -X) and BodyDoorR2 (at Blender +X), each
    hinged away from its pull; the drawers over them BodyDrawer3..5 (front and box); pulls ride as AccentHandleDoor{n} /
    AccentHandleDrawer{n}. Behind them the carcass is hollow: a bottom board level with the doors' bottoms (the loot
    stands on it), two dividers between the columns, a board under the drawers."""
    top_z = 0.92
    xo = 0.975                                  # the cabinet's ends
    yb, yc = -0.155, 0.43                      # the stool-side back's face, the cook side's front edge
    zc = 0.882                                  # the cabinet's top (2 mm into the worktop)
    body = []
    for sx in (-1, 1):                          # end panels to the floor, framed
        end = s.rbox((0.022, yc - yb, zc), (sx * (xo - 0.011), (yb + yc) / 2, zc / 2), r=0.003, seg=1)
        framed_face(end, (sx, 0, 0), "Z", (), 0.07, 0.006)
        body.append(end)
    xi = xo - 0.022                             # inside the ends
    back = s.rbox((2 * xi + 0.008, 0.02, zc - 0.1), (0.0, yb + 0.003 + 0.01, (zc + 0.1) / 2), r=0.003, seg=1)
    # shaker fields like the cook side's fronts: three columns (stiles behind its mullions), a narrow field over each
    # big one where the drawers are
    cuts(back, "X", (-xi / 3, xi / 3))
    cuts(back, "Z", (0.726,))
    for upper, frame_w in ((False, 0.065), (True, 0.04)):
        s.inset_faces(back, lambda f, u=upper: (f.normal.y < -0.95 and f.calc_area() > 0.03
                                                and (f.calc_center_median().z > 0.726) == u), frame_w, -0.008)
    body.append(back)
    # corbels under the overhang: 5 cm plates of a concave scroll, 1.2 cm into the back, 2 mm into the worktop
    curve = [(-0.38 + 0.24 * math.cos(a * DEG), 0.66 + 0.19 * math.sin(a * DEG)) for a in range(90, -1, -15)]
    for x in (-0.8, 0.0, 0.8):
        c = gusset([(yb + 0.015, zc), (-0.38, zc)] + curve[1:], x - 0.019, x + 0.019)   # (the curve ends on the back)
        s.bevel_edges(c, 0.005, 1, angle=40)
        body.append(c)
    # the cook's side, built facing -Y and turned round (flip_y): three columns of a drawer over a door, each a moving
    # part (OpensBack) with its pull riding on it; a door is hinged away from its pull
    cw = 2 * xi / 3
    parts = {}
    face, f_back = -(yc - 0.002), -(yc - 0.022)  # 2 mm behind the end panels' edges, 20 mm board
    y_box = -(yb + 0.03)                         # a drawer box's back, 1.4 cm before the stool side's back
    for k in range(3):
        x0 = -xi + k * cw + 0.002
        x1 = x0 + cw - 0.004
        xm = (x0 + x1) / 2
        door = f"Door{'R' if k == 2 else 'L'}{k}"
        parts[f"Body{door}"] = [flip_y(framed_door(x0, x1, face, f_back, 0.104, 0.724, frame=0.065, depth=-0.008, r=0.004))]
        hx = x1 - 0.045 if k != 2 else x0 + 0.045
        parts[f"AccentHandleDoor{k}"] = [flip_y(b) for b in flat_pull(hx, 0.6, face, 0.16, axis="Z")]
        # the drawer: its front and its box between the dividers (4 mm clear of them), over the board under it
        bx0 = -xi + k * cw + (0.013 if k else 0.004)
        bx1 = -xi + (k + 1) * cw - (0.013 if k < 2 else 0.004)
        drawer = [s.rbox((x1 - x0, 0.02, 0.146), (xm, (face + f_back) / 2, 0.728 + 0.073), r=0.004, seg=2)]
        drawer += s.tray(bx0, bx1, f_back - 0.004, y_box, 0.738, 0.12, t=0.012)
        parts[f"BodyDrawer{k + 3}"] = [flip_y(b) for b in drawer]
        parts[f"AccentHandleDrawer{k + 3}"] = [flip_y(b) for b in flat_pull(xm, 0.801, face, 0.22)]
    # the face frame the fronts hang on: mullions behind the joints between the columns, a rail under the fronts
    # (1 mm into their backs; seen only as the dark joints' floor)
    body += [s.rbox((0.04, 0.04, zc - 0.1), (x, yc - 0.041, (zc + 0.1) / 2), r=0.002, seg=1) for x in (-xi / 3, xi / 3)]
    body.append(s.rbox((2 * xi + 0.006, 0.04, 0.03), (0.0, yc - 0.041, 0.095), r=0.002, seg=1))
    # the hollow behind the fronts: a bottom board on the plinth (its top level with the doors' bottoms), a board under
    # the drawers, dividers between the columns — 4 mm into the end panels, the stool side's back and the face frame
    yi0, yi1 = yb + 0.019, yc - 0.058
    for z0, z1 in ((0.096, 0.112), (0.716, 0.734)):
        body.append(s.rbox((2 * xi + 0.008, yi1 - yi0, z1 - z0), (0.0, (yi0 + yi1) / 2, (z0 + z1) / 2), r=0.002, seg=1))
    body += [s.rbox((0.018, yi1 - yi0, zc - 0.108), (x, (yi0 + yi1) / 2, (zc + 0.108) / 2), r=0.002, seg=1)
             for x in (-xi / 3, xi / 3)]
    parts["Body"] = body
    parts["Trim"] = [s.rbox((2.0, 0.91, 0.04), (0.0, 0.0, top_z - 0.02), r=0.006, seg=2)]   # (a crisp eased edge: a slab)
    parts["AccentKick"] = [s.rbox((2 * xi + 0.006, (yc - 0.05) - (yb + 0.05), 0.104), (0.0, (yb + yc) / 2, 0.052),
                                  r=0.004, seg=1)]
    # the fruit bowl on the overhang, near one end
    bx, by = 0.6, -0.27
    parts["AccentBowl"] = [bowl(0.13, 0.13, top_z - 0.002, 0.075, wall=0.007, seg=28, loc=(bx, by))]
    fruit = []
    for (dx, dy, r, z) in ((-0.04, -0.03, 0.04, 0.962), (0.05, -0.02, 0.038, 0.962), (0.0, 0.05, 0.04, 0.962),
                           (0.01, 0.0, 0.036, 1.005)):
        fruit.append(s.ball(r, (bx + dx, by + dy, z), seg=10))
    parts["AccentFruit"] = fruit
    extra = []                                  # the pulls' screws (baked)
    for k in range(3):
        xm = -xi + (k + 0.5) * cw
        extra += shapebake.rivets([(xm + d, yc - 0.002 - 0.0002, 0.801) for d in (-0.08, 0.08)], "Y", r=0.004, h=0.001)
    shapebake.detail("kitchen_island", extra, waves=0.0002, wavy=("Body",))
    return export("kitchen_island", parts, soft=("AccentBowl",))


# --------------------------------------------------------------------------- the pantry cupboard

def model_pantry_cabinet():
    """Tall larder cupboard 0.9 x 0.61 x 2.0 (the footprint as before; Items.Storage swings its doors): a painted carcass
    of 18 mm board, the sides framed with two sunk fields each, a dark kick board set 5 cm back, shelves with their
    tops at 0.91, 1.31 and 1.66 (Furnisher lays a find on the first two, in the middle) and none lower — what is hidden
    stands on the bottom behind the doors — tins, jars and boxes at the shelves' ends; a 10 cm stepped cornice flaring out over it;
    two frame-and-panel doors with a mid rail (BodyDoor0 at -X, BodyDoor1 at +X, hinged at the outer edges, opening
    from the middle with a 5 mm dark gap, fields sunk 12 mm), a long steel bar pull by each meeting edge (AccentHandleDoor{n}).

    What reads at 3–5 m: the tall pale box under its cornice, the four sunk fields of the doors and the dark line
    between them, the two bright pulls side by side at hand height, the dark notch at the floor."""
    W, H = 0.88, 1.9
    y_front, y_back = -0.262, 0.29
    t, plinth = 0.018, 0.09
    body, back, kick = carcass(W, y_front, y_back, H, t=t, plinth=plinth, kick_in=0.05,
                               shelves=(0.91 - t / 2, 1.31 - t / 2, 1.66 - t / 2), side_rails=(1.0,), frame=0.07,
                               sunk=0.006)
    # the cornice, 10 cm: a frieze over the doors, a cove flaring out, the cap out to the footprint's edges
    body.append(s.rbox((0.886, 0.566, 0.042), (0.0, 0.012, H + 0.017), r=0.004, seg=1))
    body.append(s.rbox((0.874, 0.556, 0.036), (0.0, 0.005, H + 0.054), r=0.008, seg=2, taper=(1.024, 1.07)))
    body.append(s.rbox((0.9, 0.61, 0.028), (0.0, 0.0, H + 0.086), r=0.009, seg=3))
    parts = {"Body": body, "AccentBack": back, "AccentKick": kick}
    face, d_back = y_front - 0.021, y_front - 0.001
    z0, z1 = plinth + t - 0.01, H - 0.006
    for i, sx in enumerate((-1, 1)):
        xa, xb = sx * 0.0025, sx * (W / 2 - 0.002)
        parts[f"BodyDoor{i}"] = [framed_door(min(xa, xb), max(xa, xb), face, d_back, z0, z1, rails=(0.98,), frame=0.07,
                                             depth=-0.012, r=0.007)]
        parts[f"AccentHandleDoor{i}"] = flat_pull(sx * 0.05, 1.05, face, 0.36, axis="Z", stand=0.012)
    # what is kept: at the shelves' ends (the middle is for Furnisher's find), tins, jars, packets
    xi = W / 2 - t
    goods = []
    for z in (0.91, 1.31, 1.66):
        for k, x in enumerate((-xi + 0.06, -xi + 0.16, xi - 0.16, xi - 0.06)):
            kind = (k + int(z * 10)) % 3
            y = 0.06 + 0.06 * (k % 2)
            if kind == 0:     # a cereal packet
                goods.append(s.rbox((0.075, 0.18, 0.26), (x, y + 0.02, z - 0.002 + 0.13), r=0.006, seg=1))
            elif kind == 1:   # a tin
                goods.append(s.rcyl(0.04, 0.11, (x, y, z - 0.002 + 0.055), seg=14, r=0.004, bevel_seg=1))
            else:             # a jar with its lid
                goods.append(s.lathe([(0.0, z - 0.002), (0.045, z - 0.002), (0.047, z + 0.12), (0.035, z + 0.15),
                                      (0.036, z + 0.17), (0.0, z + 0.17)], seg=14, loc=(x, y, 0)))
    parts["AccentGoods"] = goods
    extra = []
    for sx in (-1, 1):                           # the concealed hinges' cups on the doors' backs, at the outer edges
        extra += shapebake.rivets([(sx * (W / 2 - 0.045), d_back + 0.0002, z) for z in (0.3, 1.0, 1.7)], "Y",
                                  r=0.0175, h=0.0015)
    shapebake.detail("pantry_cabinet", extra, waves=0.0002, wavy=("Body",))
    return export("pantry_cabinet", parts)


# --------------------------------------------------------------------------- the double vanity

def model_double_sink():
    """Double vanity 1.4 x 0.56, counter at 0.85 (the footprint, the counter and the mirror's height as before): a
    painted cabinet on a dark plinth set back 8 cm, its ends framed, a divider in the middle and no shelf (what is hidden
    stands on the bottom), the basins' bottle traps against the back; four frame-and-panel doors opening in two pairs
    from their meeting edges (BodyDoor0..3) with a round steel knob each at the meeting edge (AccentKnobDoor{n}); a 30 mm
    stone counter overhanging the doors by 3 cm; two white china vessel basins on it, a tall chrome single-lever mixer
    behind each; a tiled splashback up to a framed mirror 1.1–1.9 (the glass: Eye, a hardboard back behind it);
    the cabinet's and the mirror's backs hardboard (AccentBack) set in behind their edges, screws baked.

    What reads at 3–5 m: the two white bowls on the dark counter line, the chrome taps, the four doors with their dark
    joints and fields, the bright framed mirror over the tile band."""
    cz = 0.85
    body = s.cupboard(-0.68, 0.68, -0.225, 0.275, 0.11, cz - 0.02, t=0.018, top=False, dividers=(0.0,), r=0.003)
    framed_face(body[0], (-1, 0, 0), "Z", (), 0.06, 0.005)
    framed_face(body[1], (1, 0, 0), "Z", (), 0.06, 0.005)
    # the back: hardboard set 8 mm in behind the sides and the bottom's edge (the reveal), screwed along its edges
    del body[3]                                  # (s.cupboard's back board: sides, bottom, back, divider)
    panel, screws = hardboard_back(-0.666, 0.666, 0.124, cz - 0.02, 0.267)
    parts = {"Body": body, "AccentBack": [panel]}
    parts["AccentKick"] = [s.rbox((1.32, 0.42, 0.12), (0.0, 0.05, 0.06), r=0.004, seg=1)]
    face, d_back = -0.247, -0.227
    z0, z1 = 0.11 + 0.018 - 0.01, cz - 0.034
    spans = ((-0.678, -0.3405), (-0.3375, -0.0015), (0.0015, 0.3375), (0.3405, 0.678))
    for i, (x0, x1) in enumerate(spans):
        parts[f"BodyDoor{i}"] = [framed_door(x0, x1, face, d_back, z0, z1, frame=0.06, depth=-0.008, r=0.004)]
        kx = x1 - 0.035 if i in (0, 2) else x0 + 0.035          # at the pair's meeting edge
        parts[f"AccentKnobDoor{i}"] = knob(kx, face, z1 - 0.07, r=0.02, stand=0.016)
    parts["Trim"] = [s.rbox((1.4, 0.56, 0.03), (0.0, 0.0, cz - 0.015), r=0.006, seg=3)]
    # the tiled splashback: 20 x 12.8 cm tiles, from the counter up under the mirror
    tiles = s.rbox((1.396, 0.017, 0.258), (0.0, 0.2705, cz - 0.002 + 0.129), r=0.003, seg=1)
    tile_grooves(tiles, "X", [-0.6 + 0.2 * k for k in range(7)], width=0.005, depth=0.0025)
    tile_grooves(tiles, "Z", [cz - 0.002 + 0.129], width=0.005, depth=0.0025)
    parts["AccentTile"] = [tiles]
    basins, chrome = [], []
    for bx in (-0.36, 0.36):
        basins.append(bowl(0.2, 0.16, cz - 0.002, 0.13, wall=0.011, seg=32, loc=(bx, -0.03)))
        chrome.append(s.rcyl(0.024, 0.006, (bx, -0.03, cz + 0.011), seg=12, r=0.002, bevel_seg=1))     # the drain
        # the mixer: a tall column, a spout reaching over the bowl, a lever on top
        ty = 0.185
        chrome.append(s.lathe([(0.0, cz - 0.002), (0.028, cz - 0.002), (0.028, cz + 0.006), (0.019, cz + 0.014),
                               (0.017, cz + 0.2), (0.019, cz + 0.215), (0.0, cz + 0.22)], seg=12, loc=(bx, ty, 0)))
        chrome.append(s.tube([(bx, ty - 0.005, cz + 0.2), (bx, ty - 0.06, cz + 0.205), (bx, ty - 0.13, cz + 0.195),
                              (bx, ty - 0.15, cz + 0.175)], 0.011, res=1, segments_per=4))
        chrome.append(s.rbox((0.014, 0.075, 0.012), (bx, ty + 0.03, cz + 0.228), r=0.005, seg=1, rot=(12 * DEG, 0, 0)))
        # the bottle trap behind the doors, against the back (its tail comes down through the counter there)
        chrome.append(s.rcyl(0.016, 0.2, (bx, 0.2, cz - 0.13), seg=8, r=0.002, bevel_seg=1))
        chrome.append(s.rcyl(0.032, 0.11, (bx, 0.2, cz - 0.27), seg=10, r=0.008, bevel_seg=1))
        chrome.append(s.rcyl(0.016, 0.07, (bx, 0.228, cz - 0.25), axis="Y", seg=8, r=0.002, bevel_seg=1))
    parts["AccentBasin"] = basins
    parts["AccentTap"] = chrome
    # the mirror: a 30 mm deep, 35 mm wide frame standing on the tiles, the glass 1 cm behind its face and 3 mm into
    # it, a hardboard back behind the glass (the frame's back 0.5 mm off the tiles' back: no shared plane)
    parts["AccentFrame"] = [frame((1.3, 0.03, 0.8), (0.0, 0.2635, 1.5), 0.035, r=0.008, seg=2)]
    # the mirror's back: hardboard 4.5 mm in behind the frame's back edge, 3 mm into the frame each side, its brads
    mback, mscrews = hardboard_back(-0.618, 0.618, 1.132, 1.868, 0.274, t=0.004, inset=0.02, pitch=0.2)
    parts["AccentBack"].append(mback)
    parts["Eye"] = [s.rbox((1.236, 0.006, 0.736), (0.0, 0.263, 1.5), r=0.0, seg=1)]
    extra = list(screws) + list(mscrews)
    for bx in (-0.36, 0.36):                     # the basins' overflow slots
        extra.append(s.rbox((0.05, 0.004, 0.012), (bx, -0.03 - 0.16 + 0.006, cz + 0.095), r=0.002, seg=1))
    shapebake.detail("double_sink", extra, waves=0.0002, wavy=("Body",))
    return export("double_sink", parts, soft=("AccentBasin",))


# --------------------------------------------------------------------------- the shoe cabinet

def model_shoe_cabinet():
    """Hallway shoe cabinet 0.9 x 0.35 x 0.95 (the footprint as before; Items.Storage swings its doors and the shelter
    map may hide behind them): a veneered carcass of 18 mm board, the sides framed, a dark kick board set 4 cm back, one
    shelf at 0.66 (what is hidden stands on the bottom under it), a 30 mm top overhanging front and ends with a rounded
    edge; two louvred doors — a 30 mm frame of 6 cm stiles and rails and a mid rail round two panels of 36 mm slats at
    45°, so the shoes breathe — BodyDoor0 at
    -X, BodyDoor1 at +X, opening from the middle, a round knob on each meeting stile (AccentKnobDoor{n}); the top bare;
    a hardboard back (AccentBack) set 9 mm in behind the sides, its screws baked.

    What reads at 3–5 m: the louvres' fine stripes inside their frames, the dark line between the doors, the thicker top
    with its shadow, the notch of the plinth."""
    W, H = 0.896, 0.922
    y_front, y_back = -0.13, 0.155
    t, plinth = 0.018, 0.07
    body, back, kick = carcass(W, y_front, y_back, H, t=t, plinth=plinth, kick_in=0.04, shelves=(0.66 - t / 2,),
                               side_rails=(), frame=0.06, sunk=0.005)
    # the back: hardboard set 9 mm in behind the sides (the reveal), screwed along its edges and to the shelf
    panel, screws = hardboard_back(-(W / 2 - t + 0.004), W / 2 - t + 0.004, plinth + 0.002, H - 0.002, y_back - 0.009,
                                   rails=(0.66,))
    parts = {"Body": body, "AccentBack": [panel], "AccentKick": kick}
    parts["TrimTop"] = [s.rbox((0.902, 0.33, 0.03), (0.0, -0.005, H + 0.013), r=0.008, seg=3)]
    face, d_back = y_front - 0.031, y_front - 0.001
    z0, z1 = plinth + t - 0.01, H - 0.004
    bd, rail = 0.06, 0.06                        # the frame's border, the mid rail
    for i, sx in enumerate((-1, 1)):
        xa, xb = sx * 0.0025, sx * (W / 2 - 0.001)
        x0, x1 = min(xa, xb), max(xa, xb)
        xm, zm = (x0 + x1) / 2, (z0 + z1) / 2
        yd = (face + d_back) / 2
        door = [frame((x1 - x0, d_back - face, z1 - z0), (xm, yd, zm), bd, r=0.005, seg=2)]
        ow = (x1 - x0) - 2 * bd + 0.006          # (3 mm into each stile)
        zr = 0.48                                # the mid rail's middle (4 mm into the stiles, 1 mm thinner)
        door.append(s.rbox((ow + 0.002, d_back - face - 0.002, rail), (xm, yd, zr), r=0.004, seg=2))
        # two panels of 36 mm slats at 45°, 34 mm apart (a dark slit between each pair: broad stripes, not a hatch)
        for oz0, oz1 in ((z0 + bd, zr - rail / 2), (zr + rail / 2, z1 - bd)):
            n = max(1, round((oz1 - oz0) / 0.034))
            pitch = (oz1 - oz0) / n
            for k in range(n):
                door.append(s.rbox((ow, 0.036, 0.007), (xm, yd, oz0 + pitch * (k + 0.5)), r=0.0, rot=(-45 * DEG, 0, 0)))
        parts[f"BodyDoor{i}"] = door
        kx = x1 - 0.028 if i == 0 else x0 + 0.028
        parts[f"AccentKnobDoor{i}"] = knob(kx, face, 0.8, r=0.014)
    # (no shoes on top: baked shoes looked like a thing to take and were not)
    extra = list(screws)
    for sx in (-1, 1):                           # the hinges' cups on the doors' backs, at the outer edges
        extra += shapebake.rivets([(sx * (W / 2 - 0.03), d_back + 0.0002, z) for z in (0.2, 0.78)], "Y", r=0.0175, h=0.0015)
    shapebake.detail("shoe_cabinet", extra, waves=0.0002, wavy=("Body",))
    return export("shoe_cabinet", parts)


MODELS = {
    "dining_table": model_dining_table,
    "kitchen_island": model_kitchen_island,
    "pantry_cabinet": model_pantry_cabinet,
    "double_sink": model_double_sink,
    "shoe_cabinet": model_shoe_cabinet,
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
