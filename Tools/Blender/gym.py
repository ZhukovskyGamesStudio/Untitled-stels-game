"""The office gym modelled as the things they are (skill designed-model): a commercial treadmill (PropKind.Treadmill),
an upright exercise bike (PropKind.ExerciseBike), a flat bench under a pair of bench-press stands with a loaded bar
(PropKind.WeightBench), a two-tier rack of rubber hex dumbbells (PropKind.DumbbellRack), an air rowing machine
(PropKind.RowingMachine) and a free-standing punching bag (PropKind.PunchingBag).

They used to be tubes and slabs in rooms_fit.py. What makes gym equipment read across a room is how it is made: thick
powder-coated steel tube bolted into frames, black rubber and plastic where hands and feet go, a moulded plastic hood
or shroud over the machinery, chrome where the steel is handled, upholstered vinyl pads sewn round a board. The house
language is that of garage_shop.py (powder-coated steel, rubber feet) and office_seating2.py (upholstered pads).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/gym.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=treadmill,exercise_bike,weight_bench,dumbbell_rack,rowing_machine,punching_bag bakes
      their maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot, X mirrored on import). Object names are material roles; a part of another real material
has its own name (AccentHood, AccentBelt, TrimBar…). Nothing here moves. The screens are Eye (ScreenLooks shows the
"treadmill" display on the treadmill's and the bike's).
"""
import math
import os
import sys

import bmesh
from mathutils import Euler, Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from office_seating import circle, fillet, slab, sweep  # noqa: E402
from rooms2_work import orient, prism  # noqa: E402


def export(filename, parts, order=None):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor), then the FBX into <root>/Props/;
    prints the bounding box (Blender metres) and the triangles."""
    import bpy
    names = order or (["Body"] + [k for k in parts if k != "Body"])
    objs = [s.part(n, parts[n]) for n in names if parts.get(n)]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    tris = 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: x {lo.x:.3f}..{hi.x:.3f}  y {lo.y:.3f}..{hi.y:.3f}  z {lo.z:.3f}..{hi.z:.3f}  tris {tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def add(parts, name, *bms):
    lst = parts.setdefault(name, [])
    for b in bms:
        if isinstance(b, (list, tuple)):
            lst.extend(b)
        else:
            lst.append(b)


def beam(p0, p1, w, d, r=0.008, seg=2):
    """A rectangular steel tube w (x) by d from p0 to p1 (both in one x plane: the tube keeps its x)."""
    length = (Vector(p1) - Vector(p0)).length
    bm = s.rbox((w, d, length), (0, 0, length / 2), r=r, seg=seg)
    return orient(bm, p0, p1)


def prism_xz(pts, x0, x1, bevel, seg=2):
    """A side outline (y, z) extruded across x0..x1, its outer edges rounded."""
    return prism(pts, "X", x0, x1, bevel=bevel, seg=seg)


def outline(corners, radius, n=4):
    """A closed (y, z) outline through corners with every corner filleted."""
    return [(p.x, p.y) for p in fillet([Vector((y, z, 0)) for y, z in corners], radius, n=n, closed=True)]


def pillow(outline_yz, rings):
    """A moulded shell across x: the side outline (y, z) scaled about its centre by k at each x of `rings` [(x, k)…],
    so its sides bulge and its edge rolls round (a plastic shroud), the end faces flat."""
    cy = sum(p[0] for p in outline_yz) / len(outline_yz)
    cz = sum(p[1] for p in outline_yz) / len(outline_yz)
    bm = bmesh.new()
    loops = [[bm.verts.new((x, cy + (y - cy) * k, cz + (z - cz) * k)) for y, z in outline_yz] for x, k in rings]
    m = len(outline_yz)
    for a, b in zip(loops, loops[1:]):
        for j in range(m):
            bm.faces.new((a[j], a[(j + 1) % m], b[(j + 1) % m], b[j]))
    bm.faces.new(loops[0])
    bm.faces.new(list(reversed(loops[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def hexprism(R, length, loc, edge=0.005):
    """A hex dumbbell head along Y (a flat up and down): its end faces chamfered, its six long edges sharp (rounded
    in the baked normal map)."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=R, radius2=R, depth=length)
    s.place(bm, rot=(0, 0, math.pi / 6))                  # (a flat, not a corner, down)
    s.bevel_edges(bm, edge, 1, angle=65)
    s.place(bm, rot=(-math.pi / 2, 0, 0))
    return s.place(bm, loc)


def plain_cyl(radius, length, loc, axis="Y", seg=8):
    """A bare cylinder (its ends hidden inside something)."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=radius, radius2=radius, depth=length)
    s.place(bm, rot=s._axis_rot(axis))
    return s.place(bm, loc)


def frame_of(origin, angle):
    """A matrix taking a tray's local frame (x along, y across, z up from its surface) into the world: turned about X
    by `angle` (positive: the front, -y, lower) at origin."""
    return Matrix.Translation(Vector(origin)) @ Euler((angle, 0, 0), "XYZ").to_matrix().to_4x4()


def into(bms, m):
    if isinstance(bms, bmesh.types.BMesh):
        bms.transform(m)
        return bms
    for b in bms:
        b.transform(m)
    return bms


# --------------------------------------------------------------------------- the treadmill

def model_treadmill():
    """Commercial treadmill 0.84 x 1.9, console top at 1.5 (footprint as before: Furnisher.Foot +-0.42 x +-0.95). The
    runner faces the console at Blender +Y (the wall when it stands in a row); you step on at -Y (Unity front).
    Real construction: a steel frame of two deep side members on rubber levelling feet; a black rubber belt 0.56 wide
    over a deck, wrapping round the rear roller between two black end caps; aluminium foot rails on both sides, a rubber
    tread strip on each; at the front a moulded plastic motor hood (a seam splits its skirt from the cover, vents in its
    face, two transport wheels under it); two powder-coated uprights leaning back over the belt to the console — a dark
    housing tilted to the runner, the screen in the middle, key pads either side, a reading ledge under it; a front grab
    bar and two side handrails with rubber grips.
    What reads at 3-5 m: the long dark belt between two bright rails, the dark hood block at one end, the two light
    uprights and the console's bright screen over it, the handrails' rubber grips."""
    parts = {}
    # -- the frame: side members on feet, the foot rails on them, the tread strips
    for sx in (-1, 1):
        x = sx * 0.355
        add(parts, "Body", s.rbox((0.11, 1.46, 0.13), (x, -0.2, 0.125), r=0.014, seg=2))
        add(parts, "AccentRail", s.rbox((0.12, 1.42, 0.036), (x, -0.21, 0.205), r=0.012, seg=2))
        add(parts, "AccentTread", s.rbox((0.078, 1.3, 0.008), (x, -0.23, 0.2245), r=0.003, seg=1))
        for y in (-0.82, 0.42):
            add(parts, "AccentFoot", s.rcyl(0.032, 0.07, (x, y, 0.035), seg=8, r=0.006, bevel_seg=1))
        add(parts, "AccentHood", s.rbox((0.125, 0.085, 0.15), (x, -0.895, 0.125), r=0.022, seg=3, taper=(0.96, 0.8)))
    # -- the belt over the deck, wrapping the rollers: a dark gap each side down to the frame
    add(parts, "AccentBelt", s.rbox((0.565, 1.47, 0.05), (0, -0.19, 0.188), r=0.024, seg=3))
    # -- the motor hood: a moulded cover over a skirt, sloping down to the belt
    hood = prism_xz(outline([(0.47, 0.05), (0.935, 0.05), (0.935, 0.27), (0.86, 0.34), (0.66, 0.345), (0.47, 0.25)], 0.05, n=3),
                    -0.415, 0.415, bevel=0.03, seg=2)
    s.groove(hood, "Z", 0.15, 0.006, 0.004)
    add(parts, "AccentHood", hood)
    for sx in (-1, 1):                                         # transport wheels under the front of the hood
        add(parts, "AccentFoot", s.rcyl(0.035, 0.03, (sx * 0.33, 0.9, 0.035), axis="X", seg=10, r=0.006, bevel_seg=1))
    # -- the uprights: from inside the hood up and back over the belt to the console
    z0, z1, y0, y1 = 0.15, 1.18, 0.80, 0.64

    def up_y(z):
        return y0 + (y1 - y0) * (z - z0) / (z1 - z0)
    xu = 0.38
    for sx in (-1, 1):
        add(parts, "Body", beam((sx * xu, y0, z0), (sx * xu, y1, z1), 0.07, 0.1, r=0.016, seg=2))
    # -- the console: a dark housing tilted to the runner; the screen, the key pads, the reading ledge
    tc = -0.5
    con_c = Vector((0, 0.62, 1.25))
    n = Vector((0, -math.cos(tc), -math.sin(tc)))             # the console's face normal (to the runner)
    up = Vector((0, -math.sin(tc), math.cos(tc)))              # up the face
    con = s.rbox((0.84, 0.17, 0.3), con_c, r=0.04, seg=3, rot=(tc, 0, 0))
    add(parts, "AccentHood", con)
    add(parts, "Eye", s.rbox((0.32, 0.012, 0.19), con_c + n * 0.086 + up * 0.02, r=0.005, seg=1, rot=(tc, 0, 0)))
    for sx in (-1, 1):
        add(parts, "AccentKeys", s.rbox((0.17, 0.012, 0.2), con_c + n * 0.085 + up * 0.0 + Vector((sx * 0.29, 0, 0)),
                                         r=0.008, seg=1, rot=(tc, 0, 0)))
    ledge_c = con_c + n * 0.09 - up * 0.155
    add(parts, "AccentHood", s.rbox((0.6, 0.09, 0.028), ledge_c, r=0.01, seg=2, rot=(tc * 0.3, 0, 0)))
    # -- the grab bar under the console and the side handrails, rubber grips on them
    zg = 1.05
    yu = up_y(zg)
    gpath = fillet([Vector((-xu, yu, zg)), Vector((-0.3, 0.52, zg)), Vector((0.3, 0.52, zg)), Vector((xu, yu, zg))], 0.06, n=4)
    add(parts, "Body", sweep(gpath, (0, 0, 1), circle(0.017, 10)))
    add(parts, "AccentGrip", s.rcyl(0.024, 0.4, (0, 0.52, zg), axis="X", seg=12, r=0.006, bevel_seg=1))
    zh = 0.97
    for sx in (-1, 1):
        x = sx * 0.395
        hp = fillet([Vector((sx * xu, up_y(zh) + 0.02, zh)), Vector((x, up_y(zh) - 0.08, zh + 0.03)),
                     Vector((x, 0.12, zh + 0.03)), Vector((x, 0.02, zh - 0.02))], 0.05, n=4)
        add(parts, "Body", sweep(hp, (1, 0, 0), circle(0.017, 10)))
        add(parts, "AccentGrip", s.rcyl(0.024, 0.32, (x, 0.3, zh + 0.03), axis="Y", seg=12, r=0.006, bevel_seg=1))
    order = ["Body", "AccentRail", "AccentTread", "AccentBelt", "AccentHood", "AccentKeys", "AccentGrip", "AccentFoot", "Eye"]
    # baked detail: the tread strips' ribs, the hood's vent slots, the frame's bolts, the console's screws and buttons
    det = []
    for sx in (-1, 1):
        det += [shapebake.plate((0.07, 0.006), (sx * 0.355, -0.86 + 0.04 * i, 0.2285), "Z", r=0.002, proud=0.0008)
                for i in range(32)]
        det += shapebake.rivets([(sx * 0.4105, y, 0.125) for y in (-0.8, -0.4, 0.0, 0.4)], "X" if sx > 0 else "-X", r=0.007, h=0.002)
    det += [shapebake.plate((0.5, 0.008), (0, 0.935, 0.12 + 0.025 * i), "Y", r=0.003, proud=0.0009) for i in range(5)]
    for sx in (-1, 1):
        for k in range(3):
            for j in range(2):
                p = con_c + n * 0.0915 + up * (0.06 - 0.06 * k) + Vector((sx * (0.25 + 0.075 * j), 0, 0))
                b = s.ball(0.016, (0, 0, 0), seg=10, scale=(1, 0.06, 0.8))
                s.place(b, rot=(tc, 0, 0))
                det.append(s.place(b, p))
    shapebake.detail("treadmill", det, waves=0.0003, wavy=("AccentHood",))
    return export("treadmill", parts, order)


# --------------------------------------------------------------------------- the exercise bike

def model_exercise_bike():
    """Upright exercise bike 0.56 x 1.1 x 1.36 (footprint as before: +-0.28 x +-0.55). The rider sits at Blender -Y and
    faces the console at +Y. Real construction (a club's upright bike): two powder-coated stabiliser tubes with rubber
    feet and end caps, a beam between them; a moulded two-piece plastic shroud over the flywheel and the drive (a parting
    seam down its middle, a round flywheel cover on each side); polished alloy cranks out of its sides, pedals with toe
    straps; a seat tube out of the shroud's back with a sliding post, the pop-pin knob and an upholstered saddle on a
    clamp; a handlebar mast out of its top carrying a bent bar with foam grips and the console tilted to the rider.
    What reads at 3-5 m: the big light shroud like a teardrop between two dark feet, the dark saddle on its post, the
    bent bar and the console's lit screen on the mast."""
    parts = {}
    # -- stabilisers, the beam, rubber feet and end caps
    for y in (-0.46, 0.40):
        add(parts, "AccentFrame", s.rbox((0.5, 0.08, 0.06), (0, y, 0.05), r=0.014, seg=2))
        for sx in (-1, 1):
            add(parts, "AccentFoot", s.rbox((0.035, 0.088, 0.068), (sx * 0.255, y, 0.05), r=0.012, seg=1),
                s.rcyl(0.026, 0.024, (sx * 0.2, y, 0.012), seg=8, r=0.004, bevel_seg=1))
    add(parts, "AccentFrame", s.rbox((0.07, 0.56, 0.06), (0, -0.2, 0.075), r=0.012, seg=2))
    # -- the shroud: a teardrop side over the flywheel (front) and the crank (back), split down its middle
    half = ((0.105, 0.7), (0.101, 0.82), (0.094, 0.9), (0.08, 0.955), (0.055, 0.985), (0.004, 1.0), (0.0, 0.988))
    rings = [(-x, k) for x, k in half] + [(x, k) for x, k in reversed(half[:-1])]   # (the parting seam pinched in at x 0)
    side = outline([(-0.17, 0.04), (0.43, 0.04), (0.47, 0.44), (0.31, 0.76), (0.15, 0.8), (-0.22, 0.43), (-0.23, 0.2)], 0.14, n=5)
    add(parts, "Body", pillow(side, rings))
    for sx in (-1, 1):                                       # the round flywheel covers, raised
        add(parts, "AccentDisc", s.rcyl(0.11, 0.016, (sx * 0.106, 0.22, 0.4), axis="X", seg=20, r=0.005, bevel_seg=1))
    # -- the crank: alloy arms out of the shroud's sides, pedals with toe straps
    cy, cz, arm = -0.07, 0.29, 0.17
    add(parts, "AccentCrank", s.rcyl(0.045, 0.23, (0, cy, cz), axis="X", seg=12, r=0.006, bevel_seg=1))
    for sx, th in ((1, math.radians(-35)), (-1, math.radians(145))):
        d = Vector((0, math.cos(th), math.sin(th)))
        p0 = Vector((sx * 0.122, cy, cz))
        p1 = p0 + d * arm
        add(parts, "AccentCrank", beam(p0 - d * 0.02, p1 + d * 0.02, 0.018, 0.036, r=0.008, seg=2),
            s.rcyl(0.008, 0.06, (sx * 0.15, p1.y, p1.z), axis="X", seg=8, r=0.002, bevel_seg=1))
        pc = Vector((sx * 0.2, p1.y, p1.z))
        add(parts, "AccentPedal", s.rbox((0.12, 0.1, 0.03), pc, r=0.008, seg=2),
            sweep(fillet([pc + Vector((0, -0.045, 0.0)), pc + Vector((0, -0.03, 0.05)), pc + Vector((0, 0.035, 0.05)),
                          pc + Vector((0, 0.045, 0.0))], 0.02, n=3), (1, 0, 0), [(u, v) for u, v in
                         ((0.05, -0.003), (-0.05, -0.003), (-0.05, 0.003), (0.05, 0.003))]))
    # -- the seat tube, the sliding post, the pop-pin, the saddle on its clamp
    st0, st1 = Vector((0, -0.14, 0.42)), Vector((0, -0.265, 0.8))
    add(parts, "AccentFrame", beam(st0, st1, 0.058, 0.058, r=0.01, seg=2))
    dpost = (st1 - st0).normalized()
    add(parts, "AccentPost", beam(st1 - dpost * 0.05, st1 + dpost * 0.13, 0.04, 0.04, r=0.006, seg=2))
    add(parts, "AccentFrame", beam(st1 - dpost * 0.03, st1 + dpost * 0.006, 0.07, 0.07, r=0.01, seg=2))   # the collar
    add(parts, "AccentKnob", s.rcyl(0.01, 0.06, (0, st1.y - 0.045, st1.z - 0.012), axis="Y", seg=8, r=0.002, bevel_seg=1),
        s.ball(0.022, (0, st1.y - 0.078, st1.z - 0.012), seg=8))
    top = st1 + dpost * 0.125
    add(parts, "AccentPost", s.rbox((0.05, 0.1, 0.03), (0, top.y, top.z), r=0.008, seg=1))
    saddle = s.loft([(0.0, 0.1, 0.045, 3), (0.05, 0.12, 0.052, 3.2), (0.12, 0.09, 0.048, 2.8), (0.2, 0.046, 0.04, 2.4),
                     (0.27, 0.03, 0.032, 2.2)], seg=16, axis="Y", loc=(0, top.y - 0.12, top.z + 0.06), round_caps=0.022)
    s.groove(saddle, "Z", top.z + 0.05, 0.003, 0.002)
    add(parts, "AccentSeat", saddle)
    # -- the mast, the bar and its grips, the console
    m0, m1 = Vector((0, 0.2, 0.68)), Vector((0, 0.32, 1.14))
    add(parts, "AccentFrame", beam(m0, m1, 0.06, 0.07, r=0.012, seg=2))
    zb = 1.06
    yb = m0.y + (m1.y - m0.y) * (zb - m0.z) / (m1.z - m0.z)
    bar_pts = [(-0.23, 0.07, 0.99), (-0.235, 0.17, 1.03), (-0.17, yb - 0.01, zb), (0, yb + 0.01, zb), (0.17, yb - 0.01, zb),
               (0.235, 0.17, 1.03), (0.23, 0.07, 0.99)]
    add(parts, "AccentFrame", s.tube(bar_pts, 0.016, res=2, smooth=True, segments_per=4))
    for sx in (-1, 1):
        add(parts, "AccentGrip", s.tube([(sx * 0.2305, 0.075, 0.992), (sx * 0.2335, 0.165, 1.027)], 0.023, res=1,
                                        smooth=False, segments_per=1))
    tc = -0.6
    con_c = Vector((0, 0.36, 1.195))
    n = Vector((0, -math.cos(tc), -math.sin(tc)))
    add(parts, "AccentConsole", s.rbox((0.27, 0.07, 0.18), con_c, r=0.022, seg=3, rot=(tc, 0, 0)))
    add(parts, "Eye", s.rbox((0.19, 0.012, 0.11), con_c + n * 0.033, r=0.004, seg=1, rot=(tc, 0, 0)))
    order = ["Body", "AccentFrame", "AccentDisc", "AccentCrank", "AccentPedal", "AccentPost", "AccentKnob", "AccentSeat",
             "AccentGrip", "AccentConsole", "AccentFoot", "Eye"]
    # baked detail: the shroud halves' screws, the vent slots at its top, the disc's ring, the frame's bolts
    det = []
    cy_ = sum(p[0] for p in side) / len(side)
    cz_ = sum(p[1] for p in side) / len(side)

    def on_side(y, z):                                     # a point of the outline's frame onto the flat end face (k 0.7)
        return cy_ + (y - cy_) * 0.62, cz_ + (z - cz_) * 0.62
    for sx, ax in ((-1, "-X"), (1, "X")):
        det += shapebake.rivets([(sx * 0.105, *on_side(y, z)) for y, z in ((-0.14, 0.25), (0.05, 0.1), (0.4, 0.12), (0.42, 0.55),
                                                                          (0.12, 0.68))], ax, r=0.006, h=0.0015)
        det += [shapebake.plate((0.06, 0.006), (sx * 0.105, *on_side(0.0 + 0.025 * i, 0.66 - 0.025 * i)), ax, r=0.002, proud=0.0008)
                for i in range(4)]
        det += shapebake.rivets([(sx * 0.114, 0.22, 0.4)], ax, r=0.06, h=0.0012, seg=20)
    det += shapebake.rivets([(0, y, 0.08) for y in (-0.44, 0.38)], "Z", r=0.008, h=0.002)
    shapebake.detail("exercise_bike", det, waves=0.0, wavy=())
    return export("exercise_bike", parts, order)


# --------------------------------------------------------------------------- the weight bench

def weight_plate(R, t, x, y, z, axis="X", seg=24):
    """A cast-iron plate: a raised rim round a recessed face (the hub boss and the lettering are in the bake)."""
    h = t / 2
    prof = [(0.0, -h + 0.005), (R * 0.84, -h + 0.005), (R, -h + 0.002), (R, h - 0.002), (R * 0.84, h - 0.005), (0.0, h - 0.005)]
    return s.lathe(prof, seg=seg, axis=axis, loc=(x, y, z))


def model_weight_bench():
    """Flat bench with bench-press stands and a loaded bar, 1.58 x 1.25 (footprint as before: +-0.8 x +-0.65). The
    stands at the back (Blender +Y), the bar along X over the head end of the bench.
    Real construction: the bench — an upholstered vinyl pad sewn round its sides (a welt seam), on a plywood board, on a
    76 mm steel spine with two legs on foot bars and rubber end caps; the stands — two uprights of 60 x 75 steel tube on
    base feet, a low stretcher and back braces between them, J-hooks with plastic liners at 1 m, a storage horn on the
    back of each with a plate on it; the bar — a 25 mm chrome bar with its inner collars, two cast-iron plates a side,
    spin-lock collars. A thing may lie on the floor beside it (Furnisher: P(0.6, 0.4)), clear of the stands' feet.
    What reads at 3-5 m: the two dark uprights with the big round plates hung high between them, the dark pad on its
    T-legs, the bright bar."""
    parts = {}
    # -- the bench: spine, legs, foot bars with rubber caps, the board and the pad
    add(parts, "Body", s.rbox((0.076, 0.94, 0.05), (0, -0.1, 0.36), r=0.012, seg=2))
    for y in (-0.5, 0.27):
        add(parts, "Body", s.rbox((0.064, 0.064, 0.32), (0, y, 0.2), r=0.01, seg=1),
            s.rbox((0.42, 0.07, 0.05), (0, y, 0.035), r=0.012, seg=1))
        for sx in (-1, 1):
            add(parts, "AccentFoot", s.rbox((0.04, 0.078, 0.058), (sx * 0.22, y, 0.029), r=0.012, seg=1))
    add(parts, "AccentBoard", s.rbox((0.262, 1.0, 0.018), (0, -0.09, 0.378), r=0.004, seg=1))

    def crown(co):
        if co.z > 0:
            co.z += 0.006 * (1 - min(1.0, (co.x / 0.14) ** 2)) * (1 - min(1.0, (co.y / 0.51) ** 4))
        return co
    pad = slab((0.28, 1.02, 0.08), (3, 5, 0), crown, r=0.03, seg=3, seam=("Z", 0.0035, 0.0025))
    add(parts, "AccentPad", s.place(pad, (0, -0.09, 0.42)))
    # -- the stands: base feet, uprights, the stretcher, back braces, J-hooks, horns
    xs, yu = 0.52, 0.45
    for sx in (-1, 1):
        x = sx * xs
        add(parts, "Body", s.rbox((0.07, 0.42, 0.06), (x, 0.41, 0.03), r=0.012, seg=1),
            s.rbox((0.06, 0.075, 1.2), (x, yu, 0.63), r=0.012, seg=2),
            beam((x, 0.6, 0.04), (x, 0.47, 0.46), 0.05, 0.05, r=0.01, seg=1))
        add(parts, "AccentFoot", [s.rbox((0.072, 0.02, 0.062), (x, y, 0.031), r=0.008, seg=1) for y in (0.2, 0.62)],
            s.rbox((0.064, 0.079, 0.02), (x, yu, 1.232), r=0.008, seg=1))
        # J-hook: the plate on the upright's face, the tongue, the front lip, the liner
        add(parts, "AccentHook", s.rbox((0.07, 0.012, 0.13), (x, 0.41, 0.99), r=0.004, seg=1),
            s.rbox((0.05, 0.086, 0.014), (x, 0.37, 0.98), r=0.004, seg=1),
            s.rbox((0.05, 0.012, 0.05), (x, 0.333, 0.999), r=0.004, seg=1))
        add(parts, "AccentLiner", s.rbox((0.044, 0.07, 0.008), (x, 0.367, 0.9885), r=0.003, seg=1))
        # the storage horn on the back, a plate on it
        add(parts, "AccentHook", s.rcyl(0.024, 0.15, (x, 0.555, 0.55), axis="Y", seg=12, r=0.004, bevel_seg=1))
        add(parts, "AccentPlate", weight_plate(0.16, 0.03, x, 0.575, 0.55, axis="Y", seg=20))
    add(parts, "Body", s.rbox((1.0, 0.06, 0.06), (0, 0.57, 0.085), r=0.012, seg=2),
        s.rbox((0.06, 0.32, 0.05), (0, 0.42, 0.05), r=0.01, seg=1))      # the bench bolted to the stands' stretcher
    # -- the bar: shaft, inner collars, sleeves, two plates a side, spin-lock collars
    by, bz = 0.36, 0.9995
    add(parts, "TrimBar", s.rcyl(0.0125, 1.58, (0, by, bz), axis="X", seg=10, r=0.003, bevel_seg=1))
    for sx in (-1, 1):
        add(parts, "TrimBar", s.rcyl(0.026, 0.03, (sx * 0.585, by, bz), axis="X", seg=12, r=0.004, bevel_seg=1),
            s.rcyl(0.022, 0.03, (sx * 0.705, by, bz), axis="X", seg=12, r=0.004, bevel_seg=1))
        for xp, R in ((0.62, 0.2), (0.656, 0.16)):            # a 20 then a 10: the stack steps down outwards
            add(parts, "AccentPlate", weight_plate(R, 0.034, sx * xp, by, bz))
    order = ["Body", "AccentPad", "AccentBoard", "AccentHook", "AccentLiner", "AccentPlate", "TrimBar", "AccentFoot"]
    # baked detail: bolts at the bench's joints and through the hooks, the plates' raised lettering ring
    det = []
    for y in (-0.5, 0.27):
        det += shapebake.rivets([(sx * 0.032, y, 0.06) for sx in (-1, 1)], "Z", r=0.007, h=0.002)
    for sx in (-1, 1):
        det += shapebake.rivets([(sx * xs, 0.404, z) for z in (0.94, 1.04)], "-Y", r=0.008, h=0.0025)
        det += shapebake.rivets([(sx * xs, 0.4125, z) for z in (0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 1.1, 1.18)], "-Y", r=0.01, h=0.0008)
        # the plates' outer faces (the inner plate's -x side, the outer plate's +x side; the horn plate's both sides):
        # the hub boss and a ring of raised lettering on each, centred in the face
        for xf, sgn in ((0.62 - 0.012, -1), (0.656 + 0.012, 1)):
            ax = "X" if sx * sgn > 0 else "-X"
            det += shapebake.rivets([(sx * xf, by, bz)], ax, r=0.045, h=0.003, seg=16)
            det += shapebake.rivets([(sx * xf, by + 0.135 * math.cos(a), bz + 0.135 * math.sin(a))
                                     for a in [2 * math.pi * k / 10 for k in range(10)]], ax, r=0.012, h=0.001)
        det += shapebake.rivets([(sx * xs, 0.575 - 0.01, 0.55)], "-Y", r=0.04, h=0.003, seg=16)
        det += shapebake.rivets([(sx * xs, 0.575 + 0.01, 0.55)], "Y", r=0.04, h=0.003, seg=16)
    shapebake.detail("weight_bench", det, waves=0.0, wavy=())
    return export("weight_bench", parts, order)


# --------------------------------------------------------------------------- the dumbbell rack

def dumbbell(m, x, R, head, grip, parts, bake):
    """A rubber hex dumbbell across a tray (along its y), a flat on the tray: two heads, the chrome grip; `m` is the
    tray's frame. The heads' steel end discs go into the bake."""
    zc = 0.0105 + R * math.cos(math.pi / 6)
    for d in (-1, 1):
        add(parts, "AccentHead", into(hexprism(R, head, (x, d * (grip + head) / 2, zc)), m))
        b = s.ball(R * 0.45, (0, 0, 0), seg=14, scale=(1, 0.03, 1))
        bake.append(into(s.place(b, (x, d * (grip + head), zc)), m))
    add(parts, "TrimHandle", into(plain_cyl(0.016, grip + 0.03, (x, 0, zc), seg=8), m))


def tray(m, depth, front_lip, back_lip, parts):
    """A formed steel tray in its frame (surface at z 0, -y front): the floor, the lips, the rubber mat on it."""
    add(parts, "Body", into([s.rbox((1.38, depth, 0.012), (0, 0, -0.006), r=0.004, seg=1),
                             s.rbox((1.376, 0.012, front_lip + 0.009), (0, -depth / 2 + 0.006, front_lip / 2 - 0.0045), r=0.004, seg=1),
                             s.rbox((1.376, 0.012, back_lip + 0.009), (0, depth / 2 - 0.006, back_lip / 2 - 0.0045), r=0.004, seg=1)], m))
    add(parts, "AccentMat", into(s.rbox((1.24, depth - 0.03, 0.008), (0, 0, 0.004), r=0.003, seg=1), m))


def model_dumbbell_rack():
    """Two-tier dumbbell rack 1.4 x 0.48 x 0.82 (footprint as before: +-0.7 x +-0.25). Real construction (a club's
    horizontal rack): two end frames of 60 mm steel tube — a foot on rubber pads, a short front post, a tall back post
    with a plastic cap — joined by a back stretcher; two formed steel trays tilted to the front, each with lips and a
    rubber mat, on arms welded into the end frames; on them rubber hex dumbbells in pairs, heavier below (four pairs),
    lighter above (five pairs, one missing), chrome knurled grips between the heads.
    What reads at 3-5 m: two rows of black hex heads striped by the bright grips between them, on two dark tilted
    shelves between the end frames."""
    parts = {}
    bake = []
    a = 0.2
    m_lo = frame_of((0, -0.04, 0.40), a)
    m_hi = frame_of((0, 0.05, 0.70), a)
    d_lo, d_hi = 0.36, 0.3
    tray(m_lo, d_lo, 0.05, 0.03, parts)
    tray(m_hi, d_hi, 0.045, 0.03, parts)
    xe = 0.66
    for sx in (-1, 1):
        x = sx * xe
        add(parts, "AccentFrame", s.rbox((0.07, 0.46, 0.05), (x, -0.01, 0.037), r=0.012, seg=1),
            beam((x, -0.2, 0.05), (x, -0.2, 0.39), 0.06, 0.06, r=0.012, seg=2),
            beam((x, 0.17, 0.05), (x, 0.17, 0.86), 0.06, 0.06, r=0.012, seg=2))
        add(parts, "AccentFrame", into(s.rbox((0.05, d_lo + 0.05, 0.04), (0, 0, -0.03), r=0.01, seg=1), Matrix.Translation((x, 0, 0)) @ m_lo))
        add(parts, "AccentFrame", into(s.rbox((0.05, d_hi + 0.06, 0.04), (0, 0.02, -0.03), r=0.01, seg=1), Matrix.Translation((x, 0, 0)) @ m_hi))
        add(parts, "AccentFoot", [s.rbox((0.072, 0.06, 0.014), (x, y, 0.007), r=0.004, seg=1) for y in (-0.21, 0.19)],
            s.rbox((0.066, 0.066, 0.022), (x, 0.17, 0.865), r=0.008, seg=1))
    add(parts, "AccentFrame", s.rbox((1.3, 0.05, 0.05), (0, 0.17, 0.14), r=0.01, seg=1))
    # the dumbbells: four pairs below, five pairs above (one gone), side by side with a hand's gap
    for m, radii, heads, grip, missing in ((m_lo, (0.06, 0.066, 0.072, 0.079), (0.075, 0.083, 0.091, 0.1), 0.13, None),
                                           (m_hi, (0.037, 0.042, 0.048, 0.054, 0.06), (0.048, 0.054, 0.06, 0.066, 0.072), 0.115, 7)):
        rs = [r for r in radii for _ in range(2)]
        hs = [h for h in heads for _ in range(2)]
        gap = 0.012
        width = sum(2 * r for r in rs) + gap * (len(rs) - 1)
        x = -width / 2
        for k, (r, h) in enumerate(zip(rs, hs)):
            x += r
            if k != missing:
                dumbbell(m, x, r, h, grip, parts, bake)
            x += r + gap
    order = ["Body", "AccentMat", "AccentFrame", "AccentHead", "TrimHandle", "AccentFoot"]
    for sx, ax in ((-1, "-X"), (1, "X")):
        bake += shapebake.rivets([(sx * (xe + 0.035), y, z) for y, z in ((-0.2, 0.32), (0.17, 0.42), (0.17, 0.66), (0.17, 0.14))],
                                 ax, r=0.009, h=0.002)
    shapebake.detail("dumbbell_rack", bake, waves=0.0, wavy=())
    return export("dumbbell_rack", parts, order)


# --------------------------------------------------------------------------- the rowing machine

def model_rowing_machine():
    """Air rowing ergometer 0.6 x 2.06 (footprint as before: Furnisher.Foot +-0.3 x +-1.03), the fan at the front
    (Blender -Y), the rower sitting toward +Y and facing it. Real construction (a club's air rower): a front stabiliser
    with two transport wheels; a round moulded fan housing whose side covers are pierced with radial vent slots over a
    dark fan, a damper lever by the hub; the handle parked on its hook on the housing, its chain running into a guide; the
    monitor on a bent arm over the housing turned to the seat; a front leg into a neck that carries two angled footplates
    with heel cups and straps; an aluminium monorail with a steel track on top, a moulded seat on a carriage riding four
    rollers along it, a rear leg with a stabiliser and a rubber end stop.
    What reads at 3-5 m: the big dark round housing with its pale slot pattern, the long pale rail with the dark seat,
    the two slanted footplates, the handle bar across the housing, the small screen on its arm."""
    parts = {}
    hc, R, W = Vector((0, -0.75, 0.43)), 0.265, 0.24        # the housing's centre, radius, width
    # -- the front stabiliser, its wheels and the front leg
    add(parts, "Body", s.rbox((0.5, 0.075, 0.055), (0, -0.955, 0.045), r=0.016, seg=2),
        beam((0, -0.93, 0.06), (0, -0.84, 0.25), 0.07, 0.05, r=0.012),
        beam((0, -0.66, 0.2), (0, -0.52, 0.33), 0.08, 0.06, r=0.012))           # the neck under the footrests
    for sx in (-1, 1):
        add(parts, "AccentWheel", s.rcyl(0.04, 0.026, (sx * 0.265, -0.985, 0.04), axis="X", seg=16, r=0.006, bevel_seg=1))
        add(parts, "Trim", s.rbox((0.05, 0.06, 0.02), (sx * 0.2, -0.95, 0.01), r=0.006, seg=1))
    # -- the housing: a moulded drum with rolled rims, the dark fan seen through its covers' slots
    drum = s.loft([(z, r, r, 2.0) for r, z in [(R - 0.02, -W / 2), (R - 0.004, -W / 2 + 0.004), (R, -W / 2 + 0.02), (R + 0.004, 0), (R, W / 2 - 0.02),
                    (R - 0.004, W / 2 - 0.004), (R - 0.02, W / 2)]], seg=36, axis="X", loc=hc,
                  cap=False)                              # (open: the covers close it, the fan shows through their slots)
    add(parts, "AccentHousing", drum)
    for sx in (-1, 1):
        # (a moulded cover domed 18 mm toward its hub, set inside the shroud's rolled rim: a flat disc read as a puck)
        cover = s.lathe([(0.0, 0.0), (R - 0.016, 0.0), (R - 0.016, 0.012), (R - 0.06, 0.02), (0.15, 0.026), (0.08, 0.03),
                         (0.0, 0.03)], seg=36, axis="X" if sx > 0 else "-X", loc=hc + Vector((sx * (W / 2 - 0.022), 0, 0)))
        for k in range(18):                                   # the vent slots, radial, between the hub and the rim
            a = 2 * math.pi * k / 18
            d = Vector((0, math.cos(a), math.sin(a)))
            slot = s.rbox((0.09, 0.018, 0.13), (0, 0, 0), r=0.008, seg=1)
            s.place(slot, rot=(a - math.pi / 2, 0, 0))
            s.place(slot, hc + Vector((sx * (W / 2 - 0.012), 0, 0)) + d * 0.165)
            cover = s.boolean(cover, slot)
        add(parts, "AccentCover", cover)
        add(parts, "AccentHub", s.rcyl(0.055, 0.02, hc + Vector((sx * (W / 2 + 0.014), 0, 0)), axis="X", seg=24, r=0.006, bevel_seg=1))
    add(parts, "AccentFan", s.rcyl(R - 0.03, W - 0.07, hc, axis="X", seg=32, r=0.004, bevel_seg=1))
    for k in range(10):                                       # the fan's blades, seen through the slots
        a = 2 * math.pi * k / 10
        blade = s.rbox((W - 0.05, 0.012, R - 0.08), (0, 0, 0), r=0.003, seg=1)
        s.place(blade, (0, 0, (R - 0.08) / 2 + 0.03))
        s.place(blade, rot=(a, 0, 0))
        add(parts, "AccentFan", s.place(blade, hc))
    lever = s.rbox((0.012, 0.018, 0.09), (0, 0, 0.045), r=0.005, seg=1)   # the damper lever on the right cover
    s.place(lever, rot=(math.radians(35), 0, 0))
    add(parts, "AccentLever", s.place(lever, hc + Vector((W / 2 + 0.028, 0, 0.0))),
        s.rcyl(0.016, 0.03, hc + Vector((W / 2 + 0.026, 0, 0)), axis="X", seg=12, r=0.004, bevel_seg=1))
    # -- the chain guide, the hook, the parked handle and its chain
    add(parts, "AccentHousing", s.rbox((0.12, 0.05, 0.06), (0, hc.y + R - 0.005, 0.54), r=0.02, seg=2))   # chain guide
    add(parts, "Trim", s.rbox((0.07, 0.012, 0.022), (0, hc.y + R + 0.02, 0.54), r=0.006, seg=1))
    add(parts, "Body", s.rbox((0.05, 0.12, 0.03), (0, hc.y + R - 0.045, 0.635), r=0.01, seg=1))          # handle hook
    hy, hz = hc.y + R + 0.03, 0.655
    add(parts, "AccentHandle", s.tube([(-0.29, hy + 0.015, hz - 0.01), (-0.17, hy, hz), (0, hy - 0.006, hz + 0.004),
                                       (0.17, hy, hz), (0.29, hy + 0.015, hz - 0.01)], 0.012, res=2, smooth=True, segments_per=6))
    for sx in (-1, 1):
        add(parts, "AccentGrip", s.tube([(sx * 0.17, hy, hz), (sx * 0.285, hy + 0.014, hz - 0.009)], 0.018, res=2,
                                        smooth=False, segments_per=1))
    add(parts, "AccentChain", s.tube([(0, hy - 0.004, hz - 0.01), (0, hy - 0.02, 0.6), (0, hc.y + R + 0.012, 0.55)],
                                     0.006, res=1, smooth=True, segments_per=4))
    # -- the monitor arm and the monitor, turned to the seat
    add(parts, "Body", s.tube([(0, hc.y + 0.04, hc.z + R - 0.01), (0, hc.y + 0.06, 0.8), (0, hc.y + 0.13, 0.87)], 0.017,
                              res=2, smooth=True, segments_per=6))
    tilt = math.radians(20)                                 # (tipped up to the rower's eyes)
    mc = Vector((0, hc.y + 0.15, 0.9))
    n = Vector((0, math.cos(tilt), math.sin(tilt)))
    add(parts, "AccentConsole", s.rbox((0.2, 0.05, 0.15), mc, r=0.018, seg=2, rot=(tilt, 0, 0)))
    add(parts, "Eye", s.rbox((0.15, 0.008, 0.1), mc + n * 0.024, r=0.003, seg=1, rot=(tilt, 0, 0)))
    # -- the footrests: a moulded bracket on the neck, two plates with heel cups and straps
    add(parts, "Body", s.rbox((0.28, 0.14, 0.15), (0, -0.44, 0.385), r=0.02, seg=2))      # (up under the plates)
    ang = -math.radians(55)
    for sx in (-1, 1):
        plate_ = [s.rbox((0.13, 0.3, 0.018), (0, 0, 0), r=0.007, seg=2),
                  s.rbox((0.012, 0.28, 0.03), (0.06, 0, 0.012), r=0.005, seg=1),
                  s.rbox((0.012, 0.28, 0.03), (-0.06, 0, 0.012), r=0.005, seg=1)]
        add(parts, "AccentPlate", on(plate_, (sx * 0.085, -0.4, 0.49), (ang, 0, 0)))
        cup = [s.rbox((0.135, 0.035, 0.06), (0, 0.15, 0.03), r=0.012, seg=2)]
        add(parts, "AccentPlate", on(cup, (sx * 0.085, -0.4, 0.49), (ang, 0, 0)))
        strap = [s.rbox((0.145, 0.05, 0.022), (0, 0.02, 0.03), r=0.008, seg=1),
                 s.rbox((0.03, 0.035, 0.01), (sx * 0.05, 0.02, 0.043), r=0.003, seg=1)]
        add(parts, "AccentStrap", on(strap, (sx * 0.085, -0.4, 0.49), (ang, 0, 0)))
    # -- the monorail: an aluminium beam with side flutes, the steel track on top, the rear leg and the end stop
    y0, y1, zt = -0.55, 0.985, 0.355
    rail = prism([(-0.04, zt - 0.06), (0.04, zt - 0.06), (0.04, zt - 0.035), (0.034, zt - 0.03), (0.034, zt - 0.022),
                  (0.04, zt - 0.017), (0.04, zt), (-0.04, zt), (-0.04, zt - 0.017), (-0.034, zt - 0.022),
                  (-0.034, zt - 0.03), (-0.04, zt - 0.035)], "Y", y0, y1, bevel=0.004, seg=1)
    add(parts, "AccentRail", rail)
    add(parts, "AccentTrack", s.rbox((0.05, y1 - y0 - 0.05, 0.004), (0, (y0 + y1) / 2, zt + 0.001), r=0.0015, seg=1))
    add(parts, "Body", s.rbox((0.07, 0.06, zt - 0.06), (0, 0.93, (zt - 0.06) / 2 + 0.03), r=0.012, seg=2),
        s.rbox((0.48, 0.07, 0.05), (0, 0.93, 0.035), r=0.015, seg=2))
    for sx in (-1, 1):
        add(parts, "Trim", s.rbox((0.06, 0.08, 0.02), (sx * 0.2, 0.93, 0.01), r=0.006, seg=1))
    add(parts, "Trim", s.rbox((0.085, 0.03, 0.07), (0, 1.0, zt - 0.03), r=0.012, seg=2))               # the end stop
    # -- the seat on its carriage and rollers
    sy = 0.25
    add(parts, "Body", s.rbox((0.12, 0.2, 0.03), (0, sy, zt + 0.032), r=0.008, seg=1))
    for sx in (-1, 1):
        add(parts, "Body", s.rbox((0.012, 0.2, 0.05), (sx * 0.052, sy, zt + 0.005), r=0.004, seg=1))
        for dy in (-0.07, 0.07):
            add(parts, "AccentRoller", s.rcyl(0.02, 0.018, (sx * 0.05, sy + dy, zt - 0.005), axis="X", seg=12, r=0.004, bevel_seg=1))
    seat = s.loft([(-0.15, 0.13, 0.024, 4), (-0.12, 0.165, 0.03, 4), (0.04, 0.17, 0.03, 4), (0.12, 0.15, 0.028, 4),
                   (0.15, 0.11, 0.022, 4)], seg=32, axis="Y", loc=(0, sy, zt + 0.075), round_caps=0.014)
    for v in seat.verts:                                    # the two hollows the rower sits in
        if v.co.z > zt + 0.075:
            hol = sum(math.exp(-((v.co.x - c) ** 2) / 0.0035) for c in (-0.075, 0.075))
            v.co.z -= 0.016 * hol * math.exp(-((v.co.y - sy - 0.02) ** 2) / 0.012)
    add(parts, "AccentSeat", seat)
    order = ["Body", "AccentHousing", "AccentCover", "AccentHub", "AccentFan", "AccentLever", "AccentHandle", "AccentGrip",
             "AccentChain", "AccentConsole", "AccentPlate", "AccentStrap", "AccentRail", "AccentTrack", "AccentRoller",
             "AccentSeat", "AccentWheel", "Trim", "Eye"]
    det = []                                                  # baked: the covers' screws, the plates' tread, the rail's bolts
    for sx, ax in ((-1, "-X"), (1, "X")):
        det += shapebake.rivets([(sx * (W / 2 + 0.003), hc.y + 0.235 * math.cos(a), hc.z + 0.235 * math.sin(a))
                                 for a in (2 * math.pi * k / 6 + 0.26 for k in range(6))], ax, r=0.006, h=0.0015)
        det += shapebake.rivets([(sx * 0.04, y, zt - 0.045) for y in (-0.48, 0.9)], ax, r=0.008, h=0.002)
    shapebake.detail("rowing_machine", det, waves=0.0, wavy=())
    return export("rowing_machine", parts, order)


def on(bms, loc=(0, 0, 0), rot=(0, 0, 0)):
    """Shapes built about the origin, turned by rot and moved to loc."""
    out = []
    for b in bms:
        s.place(b, rot=rot)
        out.append(s.place(b, loc))
    return out


# --------------------------------------------------------------------------- the punching bag

def model_punching_bag():
    """Free-standing punching bag 0.6 across, 1.62 tall (footprint as before: +-0.3). Real construction: a moulded
    polyethylene base filled with water or sand — a drum with two carry grips cut in its side, a stepped shoulder with
    radial ribs and a screw fill cap, a rubber ring under it; a rubber bellows boot over the spring neck; the bag of vinyl
    over foam, black end panels piped onto a coloured body sewn of four panels, a flared foam skirt at its foot.
    What reads at 3-5 m: the dark wide base, the ribbed boot, the tall coloured bag between its black ends and pipings."""
    parts = {}
    base = s.lathe([(0.0, 0.0), (0.285, 0.0), (0.296, 0.012), (0.296, 0.165), (0.29, 0.188), (0.27, 0.2), (0.215, 0.207),
                    (0.2, 0.225), (0.14, 0.265), (0.115, 0.29), (0.09, 0.305), (0.0, 0.305)], seg=36)
    for sx in (-1, 1):                                        # the carry grips
        base = s.boolean(base, s.rbox((0.08, 0.16, 0.045), (sx * 0.3, 0, 0.13), r=0.018, seg=2))
    add(parts, "Body", base)
    for k in range(8):                                        # the shoulder's ribs
        a = 2 * math.pi * k / 8 + math.pi / 8
        rib = s.rbox((0.1, 0.016, 0.03), (0.165, 0, 0.237), r=0.006, seg=1, rot=(0, math.radians(34), 0))
        add(parts, "Body", s.place(rib, rot=(0, 0, a)))
    add(parts, "AccentCap", s.rcyl(0.04, 0.026, (0.24 * math.cos(0.0), 0.24 * math.sin(0.0), 0.212), seg=20, r=0.006,
                                   bevel_seg=1))
    add(parts, "Trim", s.lathe([(0.27, 0.0), (0.298, 0.0), (0.3, 0.006), (0.3, 0.016), (0.27, 0.016)], seg=36))   # foot ring
    # -- the bellows boot over the neck
    prof = [(0.0, 0.29), (0.1, 0.29)]
    z = 0.3
    for k in range(7):
        prof += [(0.085, z + 0.012), (0.072, z + 0.026)]
        z += 0.03
    prof += [(0.085, z + 0.012), (0.1, z + 0.03), (0.0, z + 0.03)]
    add(parts, "Trim", s.lathe(prof, seg=32))
    # -- the bag: a flared foot panel, the body of four panels, the top panel; piping at the joins
    za, zb, zc = 0.6, 1.53, 1.6
    foot = s.lathe([(0.0, 0.5), (0.13, 0.5), (0.2, 0.515), (0.205, 0.53), (0.19, 0.565), (0.178, za + 0.006), (0.0, za + 0.006)],
                   seg=36)
    top = s.lathe([(0.0, zb - 0.006), (0.176, zb - 0.006), (0.175, zb + 0.025), (0.165, zb + 0.05), (0.13, zb + 0.065),
                   (0.06, zc - 0.001), (0.0, zc)], seg=36)   # (a flat sewn cap: a 12 cm dome read as a tin can - the critic)
    add(parts, "AccentCapEnd", foot, top)
    prof = [(0.178, za), (0.184, za + 0.1), (0.19, za + 0.3), (0.191, (za + zb) / 2), (0.188, zb - 0.25), (0.183, zb - 0.08),
            (0.177, zb)]                                      # (filled vinyl bellies ~6 % between its ends)

    def radius_at(z):
        for (r0, z0), (r1, z1) in zip(prof, prof[1:]):
            if z <= z1:
                return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
        return prof[-1][0]
    body = s.lathe([(0.0, za)] + prof + [(0.0, zb)], seg=48)
    for ax in ("X", "Y"):
        s.groove(body, ax, 0.0, 0.01, 0.005)
    for v in body.verts:                                      # the panels pucker toward their seams, a slow sag low down
        rr = math.hypot(v.co.x, v.co.y)
        if rr > 0.1 and za + 0.01 < v.co.z < zb - 0.01:
            a = math.atan2(v.co.y, v.co.x)
            mid = abs(math.sin(2 * a)) ** 0.5                 # (0 at a seam, 1 mid-panel)
            k = 1.0 - 0.012 * (1.0 - mid) + 0.004 * math.sin(3 * a + 7 * v.co.z) * math.sin(math.pi * (v.co.z - za) / (zb - za))
            v.co.x *= k
            v.co.y *= k
    add(parts, "Accent", body)
    for zz, rr in ((za, 0.18), (zb, 0.178)):
        add(parts, "AccentCapEnd", s.lathe([(rr - 0.004, zz - 0.006), (rr + 0.004, zz - 0.004), (rr + 0.006, zz),
                                            (rr + 0.004, zz + 0.004), (rr - 0.004, zz + 0.006)], seg=36))
    order = ["Body", "Accent", "AccentCapEnd", "AccentCap", "Trim"]
    det = []                                                  # baked: stitching beside the panel seams and round the ends
    for a, ax in ((0.0, "X"), (math.pi / 2, "Y"), (math.pi, "-X"), (3 * math.pi / 2, "-Y")):
        for side in (-1, 1):
            b = a + side * 0.035
            det += shapebake.rivets([(0.988 * radius_at(z) * math.cos(b), 0.988 * radius_at(z) * math.sin(b), z) for z in
                                     (za + 0.03 + 0.018 * i for i in range(48))], ax, r=0.0016, h=0.0006, seg=6)
    shapebake.detail("punching_bag", det, waves=0.0, wavy=())
    return export("punching_bag", parts, order)


MODELS = {
    "treadmill": model_treadmill,
    "exercise_bike": model_exercise_bike,
    "weight_bench": model_weight_bench,
    "dumbbell_rack": model_dumbbell_rack,
    "rowing_machine": model_rowing_machine,
    "punching_bag": model_punching_bag,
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
