"""Beds and bedroom storage modelled as the things they are (skill designed-model): the hospital ward bed
(PropKind.HospitalBed), the flat's double bed (DoubleBed), its two-door wardrobe (Wardrobe) and chest of drawers
(Dresser). The bedroom three are one set: the same walnut veneer, the same steel pulls.

What makes a bed read as a bed from across a room is cloth: a duvet that lies soft over the mattress and falls over
its edges in a rounded wrap with a hem and a few folds, its top turned back, pillows that puff up between their seams
and lean on the headboard. A box with a rounded box on it is a drawn bed. The cloth here is one sheet draped over the
mattress (drape(): a grid laid flat over the top, wrapped round the mattress's edge on a circle, falling, flared and
pleated, then given its thickness) — soft forms take more triangles (about 5 k a bed), as they carry the form.

What makes storage read as made: veneered board with thin dark gaps round every door and drawer, framed fields on the
doors, a set-back dark plinth, a cornice or a thicker top with its own shadow, steel pulls on standoffs.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/home_beds.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=hospital_bed,double_bed,wardrobe,dresser bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity — every piece here is symmetric in X but the wardrobe's lock).
Object names are material roles and moving parts: BodyDoor{n} / BodyDrawer{n} (Items.Storage swings / slides them;
a door pair opens from its meeting edges), Accent…Door{n} / Accent…Drawer{n} (another material riding on part n: the
number at the very end). The beds' heads are at Blender +Y (against the wall). These models used to be made by
apartments.py (double bed, wardrobe, dresser) and rooms_fit.py (hospital bed).
"""
import math
import os
import sys

import bmesh
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import kitchen  # noqa: E402  (bar_handle)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from upholstery import Soft  # noqa: E402

DEG = math.pi / 180
CLOTH = ("AccentSheet", "AccentDuvet", "AccentBlanket", "AccentMattress")   # soft parts: smooth shading all over


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor; doors, drawers and what rides on
    them stay where they are), the bounding box in Unity terms, then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms, sharp_angle=89.0 if name.startswith(CLOTH) else 35.0) for name, bms in parts.items() if bms]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    lo, hi, tris = Vector((1e9,) * 3), Vector((-1e9,) * 3), 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo, hi = Vector(map(min, lo, w)), Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: blender x {lo.x:.3f}..{hi.x:.3f} y {lo.y:.3f}..{hi.y:.3f} z {lo.z:.3f}..{hi.z:.3f}"
          f"  unity z {-hi.y:.3f}..{-lo.y:.3f}  tris~{tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- cloth

def _wrap(d, R, flare):
    """A sheet's way over a rounded edge: d metres past the start of the edge's circle (radius R) → (out, down).
    Round the quarter circle, then straight down, leaning out by `flare` per metre of fall."""
    quarter = R * math.pi / 2
    if d <= quarter:
        a = d / R
        return R * math.sin(a), R * (1 - math.cos(a))
    return R + (d - quarter) * flare, R + (d - quarter)


def drape(A, zc, R, v0, v1, hang, hang_foot=None, thick=0.02, puff=0.03, flat=(10, 12), bend=3, fall=3, flare=0.08,
          pleat=0.012, wrinkle=0.006, seed=0.0):
    """A duvet, blanket or turned-down sheet lying on a mattress and falling over its sides (and its foot, unless
    hang_foot is None). The mattress's top edges are circles round the axes at x = ±A, height zc (its edge radius
    plus the gap and the cloth's thickness is R: the outer surface's radius); the flat top lies from y = v0 (the foot
    edge's axis, or the cloth's foot edge) to v1 (its head edge). The top crowns up by `puff` (a duvet's filling,
    tapering to the edges) with soft low wrinkles; what hangs falls `hang` past the circle, flares out and folds into
    pleats. Built as the outer surface, then thickened inwards by `thick` (a closed shell)."""
    import bpy
    nu, nv = flat
    us = ([(-1, A, d) for d in reversed(_falls(R, hang, bend, fall))] + [(0, A * (2 * k / nu - 1), 0.0) for k in range(nu + 1)]
          + [(1, A, d) for d in _falls(R, hang, bend, fall)])
    vs = [(v0 + (v1 - v0) * k / nv, 0.0) for k in range(nv + 1)]
    if hang_foot is not None:
        vs = [(v0, d) for d in reversed(_falls(R, hang_foot, bend, fall))] + vs
    top = zc + R
    bm = bmesh.new()
    grid = []
    for side, base, du in us:
        col = []
        x0 = base if side == 0 else side * A
        ox, dz_u = _wrap(du, R, flare)
        for v, dv in vs:
            oy, dz_v = _wrap(dv, R, flare) if dv else (0.0, 0.0)
            x = x0 + side * ox
            y = v - oy
            z = top - min(dz_u + dz_v, max(hang, hang_foot or 0) + R + 0.03)
            # the filling: full in the middle of the top, none where the cloth turns over the edge
            wu = min(1.0, max(0.0, (A - abs(x0)) / 0.18)) if side == 0 else 0.0
            wv = (min(1.0, max(0.0, (v - v0) / 0.18)) if hang_foot is not None else 1.0) * min(1.0, max(0.0, (v1 - v) / 0.06))
            wv = wv if dv == 0 else 0.0
            n = noise.noise(Vector((x * 2.2 + seed, y * 1.7, seed)))
            z += puff * (wu * wv) ** 0.6 * (0.85 + 0.3 * n)
            z += wrinkle * wu * wv * math.sin(y * 9.0 + x * 2.0 + seed) * math.cos(x * 5.0 - seed)
            # pleats in what hangs: the hem waves out and in along the side
            fu = min(1.0, max(0.0, (du - R * math.pi / 2) / max(hang, 1e-3)))
            if fu > 0:
                x += side * pleat * fu * math.sin(2 * math.pi * y / 0.34 + seed + 0.7 * n)
            if dv:
                fv = min(1.0, max(0.0, (dv - R * math.pi / 2) / max(hang_foot, 1e-3)))
                y -= pleat * fv * math.sin(2 * math.pi * x / 0.3 + seed)
            col.append(bm.verts.new((x, y, z)))
        grid.append(col)
    for i in range(len(grid) - 1):
        for j in range(len(vs) - 1):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    bm.normal_update()
    obj = s._temp_object(bm, "_drape")
    bm.free()
    mod = obj.modifiers.new("solid", "SOLIDIFY")
    mod.thickness = thick
    mod.offset = -1.0
    mod.use_even_offset = True
    mod.use_rim = True
    return s._evaluated(obj)


def rolled_fold(A, zc, Rm, y, hang, radius, flare=0.1, pleat=0.0, seed=0.0, n_top=5):
    """The rolled edge where a duvet is turned back on itself: a soft round tube at y following the cloth's way —
    across the top (no filling there: drape() thins it to nothing at its head edge), round the mattress's edges on the
    circle of radius Rm (between the two layers) and down `hang` past it on each side, the hems' pleat followed, so the
    two layers' cut ends disappear in one rounded fold instead of ending in a hard wedge."""
    pts = []
    def at(side, d):
        out, down = _wrap(d, Rm, flare)
        x = side * (A + out)
        fu = min(1.0, max(0.0, (d - Rm * math.pi / 2) / max(hang, 1e-3)))
        n = noise.noise(Vector((x * 2.2 + seed, y * 1.7, seed)))
        x += side * pleat * fu * math.sin(2 * math.pi * y / 0.34 + seed + 0.7 * n)
        return (x, y, zc + Rm - down)
    quarter = Rm * math.pi / 2
    side_ds = [quarter * k / 3 for k in (1, 2, 3)] + [quarter + hang * 0.5, quarter + hang]
    pts += [at(-1, d) for d in reversed(side_ds)]
    pts += [(A * (2 * k / (n_top - 1) - 1), y, zc + Rm) for k in range(n_top)]
    pts += [at(1, d) for d in side_ds]
    radii = [0.7] + [1.0] * (len(pts) - 2) + [0.7]        # the fold thins out at the hems
    return s.tube(pts, radius, res=2, smooth=True, caps=True, radii=radii, segments_per=3)


def _falls(R, hang, bend, fall):
    """Distances past the start of the edge's circle where a draped sheet has its rows: round the bend, then down."""
    quarter = R * math.pi / 2
    out = [quarter * k / bend for k in range(1, bend + 1)]
    if hang > 0.005:
        out += [quarter + hang * k / fall for k in range(1, fall + 1)]
    return out


def pillow(size, loc, rot, puff=0.05, seam=0.025, dent=0.0):
    """A pillow: a soft block whose two big faces puff out between a thin seamed edge all round; `dent` presses its
    top in a little off its middle, where a head lay."""
    sag = (dent, size[0] * 0.08, -size[1] * 0.12, size[0] * 0.22, size[1] * 0.25) if dent else None
    return Soft(size, loc, r=seam, puff={"+z": puff, "-z": puff * 0.7, "+x": 0.004, "-x": 0.004, "+y": 0.004, "-y": 0.004},
                sag=sag, rot=rot, cuts=(5, 4, 1), seg=2).bm


def bend_y(bm, y0, z0, angle, blend=0.12):
    """Raise everything past y = y0 about the line (y0, z0) by `angle` (a hospital bed's backrest), the first `blend`
    metres eased in so a mattress bends instead of breaking."""
    for v in bm.verts:
        t = (v.co.y - y0) / blend
        if t <= 0:
            continue
        a = angle * (t * t * (3 - 2 * t) if t < 1 else 1.0)
        dy, dz = v.co.y - y0, v.co.z - z0
        v.co.y = y0 + dy * math.cos(a) - dz * math.sin(a)
        v.co.z = z0 + dy * math.sin(a) + dz * math.cos(a)
    return bm


def cuts(bm, axis, values):
    """Cut the mesh through planes across `axis` at the values (points for a later bend or arch)."""
    i = "XYZ".index(axis)
    for val in values:
        co, no = Vector((0, 0, 0)), Vector((0, 0, 0))
        co[i], no[i] = val, 1.0
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
    return bm


# --------------------------------------------------------------------------- the hospital bed

def model_hospital_bed():
    """Electric hospital ward bed 0.96 x 2.1, the mattress at 0.66 (the footprint and the height of the things laid on
    it as before; its head at +Y, against the bed head unit on the wall — hospital.py). How such a bed is made: a dark
    powder-coated chassis on four 125 mm twin-wheel castors with a brake bar across the foot, two telescopic lift
    columns, a white steel deck frame whose backrest section is raised about 28°, moulded head and foot boards in
    wood-look laminate with a hand-grip cut in their arched tops, standing in steel sockets; moulded plastic split
    side rails with two windows each at the head half; a blue wipe-clean mattress bending with the backrest, a pale
    cellular blanket over the legs with the white sheet turned down over it, a pillow on the raised backrest.

    What reads at 3–5 m: the raised backrest and the bend of the mattress, the two warm boards at the ends with their
    hand grips, the windowed rails, the blue mattress edge between the white frame and the pale bedding, the dark
    chassis and wheels under it."""
    parts = {k: [] for k in ("Body", "AccentBase", "AccentCastor", "AccentBoard", "AccentRail", "AccentMattress",
                             "AccentBlanket", "AccentSheet")}
    th = 28 * DEG
    hinge_y, deck_z = 0.22, 0.515                # where the backrest bends, the deck's top
    # ---- the chassis: two long box tubes, cross members over the castors, a moulded cover between the columns
    base = parts["AccentBase"]
    for sx in (-1, 1):
        base.append(s.rbox((0.07, 1.86, 0.06), (sx * 0.3, 0.0, 0.2), r=0.012, seg=1))
    for sy in (-1, 1):
        base.append(s.rbox((0.8, 0.08, 0.05), (0.0, sy * 0.88, 0.2), r=0.012, seg=1))
    base.append(s.rbox((0.56, 1.24, 0.07), (0.0, 0.0, 0.215), r=0.03, seg=2))   # (the columns stand on it, it on the tubes)
    # the lift columns: a wide lower sleeve and a narrower inner tube up into the deck frame
    for y in (-0.52, 0.52):
        base.append(s.rbox((0.22, 0.15, 0.2), (0.0, y, 0.33), r=0.02, seg=1))
        parts["Body"].append(s.rbox((0.16, 0.1, 0.13), (0.0, y, 0.455), r=0.015, seg=1))
    # the central brake: a bar across the foot end with a pedal at each side
    base.append(s.rcyl(0.012, 0.72, (0.0, -0.93, 0.13), axis="X", seg=10, r=0.003, bevel_seg=1))
    for sx in (-1, 1):
        base.append(s.rbox((0.09, 0.07, 0.022), (sx * 0.2, -0.955, 0.13), r=0.008, seg=2, rot=(-12 * DEG, 0, 0)))
    for sx in (-1, 1):
        base.append(s.rbox((0.03, 0.04, 0.08), (sx * 0.2, -0.915, 0.165), r=0.008, seg=1))   # the bar's brackets
    # castors: twin wheels either side of a dark housing on a swivel stem under the cross member
    cast = parts["AccentCastor"]
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 0.36, sy * 0.88
            for dx in (-0.024, 0.024):
                cast.append(s.rcyl(0.0625, 0.03, (cx + dx, cy + 0.03, 0.0625), axis="X", seg=12, r=0.008, bevel_seg=1))
            cast.append(s.rbox((0.032, 0.09, 0.08), (cx, cy + 0.015, 0.09), r=0.012, seg=1))
            cast.append(s.rcyl(0.022, 0.06, (cx, cy, 0.15), seg=10, r=0.004, bevel_seg=1))
    # ---- the deck frame: white box tubes all round, sockets for the boards at the ends, IV-pole sockets at the head
    body = parts["Body"]
    for sx in (-1, 1):
        body.append(s.rbox((0.045, 1.92, 0.055), (sx * 0.425, 0.0, 0.485), r=0.01, seg=1))
    for sy in (-1, 1):
        body.append(s.rbox((0.86, 0.045, 0.055), (0.0, sy * 0.94, 0.485), r=0.01, seg=1))
        for sx in (-1, 1):
            body.append(s.rbox((0.06, 0.06, 0.13), (sx * 0.39, sy * 0.985, 0.48), r=0.012, seg=1))
    for sx in (-1, 1):
        body.append(s.rcyl(0.018, 0.1, (sx * 0.445, 0.985, 0.5), seg=12, r=0.004, bevel_seg=1))
    # the deck: a perforated steel seat and leg section, the backrest section raised with the mattress
    body.append(s.rbox((0.82, 1.17, 0.02), (0.0, hinge_y - 0.585 - 0.005, deck_z - 0.01), r=0.006, seg=1))
    back = s.rbox((0.82, 0.72, 0.02), (0.0, hinge_y + 0.365, deck_z - 0.01), r=0.006, seg=1)
    body.append(bend_y(back, hinge_y, deck_z - 0.02, th, blend=0.001))
    # cross tubes over the lift columns (the columns carry the deck by them)
    for y in (-0.52, 0.52):
        body.append(s.rbox((0.86, 0.05, 0.04), (0.0, y, 0.475), r=0.008, seg=1))
    # ---- the boards: moulded laminate panels with an arched top and a hand grip cut through it, in the sockets
    for y, z0, z1 in ((0.985, 0.45, 1.0), (-0.985, 0.45, 0.88)):
        board = s.rbox((0.92, 0.042, z1 - z0), (0.0, y, (z0 + z1) / 2), r=0.035, seg=2)
        cuts(board, "X", [-0.28, 0.0, 0.28])
        for v in board.verts:
            if v.co.z > z1 - 0.06:
                v.co.z += 0.025 * (1 - (v.co.x / 0.46) ** 2) - 0.025
        grip = s.rbox((0.32, 0.1, 0.05), (0.0, y, z1 - 0.075), r=0.024, seg=3)
        board = s.boolean(board, grip, "DIFFERENCE")
        s.bevel_edges(board, 0.004, seg=1, angle=50)
        parts["AccentBoard"].append(board)
    # ---- the side rails at the head half: moulded panels with two windows, on two arms from the frame
    rail_top = 0.92
    for sx in (-1, 1):
        x = sx * 0.452
        panel = s.rbox((0.034, 0.76, 0.27), (x, 0.36, rail_top - 0.135), r=0.016, seg=1)
        for yc in (0.17, 0.55):
            panel = s.boolean(panel, s.rbox((0.08, 0.3, 0.11), (x, yc, rail_top - 0.12), r=0.03, seg=1), "DIFFERENCE")
        s.bevel_edges(panel, 0.003, seg=1, angle=50)
        parts["AccentRail"].append(panel)
        for y in (0.08, 0.64):
            body.append(s.rbox((0.024, 0.04, 0.22), (x - sx * 0.004, y, 0.585), r=0.008, seg=1))   # (4 cm into the panel, onto the frame)
    # ---- the mattress: 14 cm of foam in a blue cover, bending with the backrest
    mat_top = deck_z + 0.14
    mattress = s.rbox((0.86, 1.9, 0.14), (0.0, -0.01, deck_z + 0.07), r=0.045, seg=3)
    cuts(mattress, "Y", [hinge_y + 0.01 + 0.03 * k for k in range(5)] + [-0.6, -0.2, 0.5])
    parts["AccentMattress"].append(bend_y(mattress, hinge_y, deck_z, th))
    # ---- the bedding: a cellular blanket over the legs, the sheet turned down over its head edge, a pillow
    A, r_m = 0.43 - 0.045, 0.045
    zc = mat_top - r_m
    parts["AccentBlanket"].append(drape(A, zc, r_m + 0.004 + 0.012, -0.95 + r_m, 0.12, hang=0.055, hang_foot=0.0,
                                        thick=0.012, puff=0.012, flat=(8, 8), bend=3, fall=2, flare=0.1,
                                        pleat=0.008, wrinkle=0.005, seed=1.3))
    parts["AccentSheet"].append(drape(A, zc, r_m + 0.004 + 0.012 + 0.009, -0.06, 0.15, hang=0.035, hang_foot=None,
                                      thick=0.008, puff=0.004, flat=(10, 2), bend=3, fall=1, flare=0.1,
                                      pleat=0.004, wrinkle=0.0, seed=2.1))
    # the pillow lies on the raised mattress, pressed 2 cm into it where it rests (not standing on its puff), its
    # head edge 10 cm short of the mattress's end
    pil = pillow((0.58, 0.38, 0.045), (0.0, hinge_y + 0.43, mat_top + 0.03), (0, 0, 0), puff=0.04, dent=0.015)
    parts["AccentSheet"].append(bend_y(pil, hinge_y, deck_z, th, blend=0.001))
    # baked only: the screws of the board sockets, the brake pedals' tread
    extra = []
    for sy in (-1, 1):
        extra += shapebake.rivets([(sx * 0.39, sy * 0.985 - sy * 0.0302, 0.5) for sx in (-1, 1)], "-Y" if sy < 0 else "Y",
                                  r=0.004, h=0.0008)
    shapebake.detail("hospital_bed", extra, waves=0.0012, wavy=("AccentBlanket", "AccentSheet"))
    return export("hospital_bed", parts)


# --------------------------------------------------------------------------- the double bed

def model_double_bed():
    """Double bed 1.6 x 2.05 (the footprint as before), mattress top 0.52: a walnut-veneered frame — four square
    posts, a tall headboard (1.0) of a framed sunk field under a rounded capping rail between the head posts, a low
    footboard under the mattress's top, side rails 20 cm deep, slats on ledges inside; a 150 x 190 mattress in a
    fitted sheet; a duvet lying soft over it, falling over the sides and the foot with a few folds and its top
    turned back; two square pillows puffed between their seams, leaning on the headboard.

    What reads at 3–5 m: the dark frame with its tall headboard and the four posts, the coloured duvet falling over
    the edges with its turned-back band and the soft roll of its fold, the two pale pillows, the band of shadow under the side rails."""
    parts = {k: [] for k in ("Body", "AccentSheet", "AccentDuvet")}
    body = parts["Body"]
    P, C = 0.056, 0.064                          # the posts and their caps (the caps reach the footprint's edges)
    px, py = 0.8 - C / 2, 1.025 - C / 2
    for sy, h in ((1, 1.0), (-1, 0.43)):
        for sx in (-1, 1):
            body.append(s.rbox((P, P, h - 0.012), (sx * px, sy * py, (h - 0.012) / 2), r=0.006, seg=2))
            body.append(s.rbox((C, C, 0.022), (sx * px, sy * py, h - 0.013), r=0.008, seg=2))   # the cap
    # the headboard: a framed panel with a sunk field, a rounded capping rail, between the posts (1 cm into each)
    head = s.rbox((1.5, 0.026, 0.58), (0.0, py, 0.32 + 0.29), r=0.004, seg=2)
    s.inset_faces(head, s.facing((0, -1, 0), min_area=0.3, tol=0.95), thickness=0.085, depth=-0.014)
    body.append(head)
    body.append(s.rbox((1.5, 0.052, 0.085), (0.0, py, 0.935), r=0.02, seg=3))
    body.append(s.rbox((1.5, 0.04, 0.06), (0.0, py, 0.32), r=0.01, seg=2))                # the bottom rail under the panel
    # the footboard: a low panel and its rail, under the mattress's top so the duvet falls over the foot
    foot = s.rbox((1.5, 0.024, 0.23), (0.0, -py, 0.13 + 0.115), r=0.004, seg=2)
    s.inset_faces(foot, s.facing((0, -1, 0), min_area=0.1, tol=0.95), thickness=0.055, depth=-0.007)
    body.append(foot)
    body.append(s.rbox((1.5, 0.04, 0.05), (0.0, -py, 0.375), r=0.014, seg=3))
    # side rails 33 mm thick, 20 cm deep, 1 cm into the posts; ledges and slats inside
    for sx in (-1, 1):
        body.append(s.rbox((0.033, 2 * (py - P / 2) + 0.02, 0.2), (sx * (px + P / 2 - 0.0215), 0.0, 0.23), r=0.006, seg=2))
        body.append(s.rbox((0.024, 1.9, 0.026), (sx * 0.75, 0.0, 0.272), r=0.003, seg=1))
    for k in range(11):
        y = -0.9 + k * 1.8 / 10
        body.append(s.rbox((1.5, 0.068, 0.016), (0.0, y, 0.292), r=0.003, seg=1))
    # the mattress in its fitted sheet: 22 cm on the slats
    m_half, m_r, m_top = 0.735, 0.045, 0.52
    m_y0, m_y1 = -0.93, 0.955
    mattress = s.rbox((2 * m_half, m_y1 - m_y0, 0.22), (0.0, (m_y0 + m_y1) / 2, m_top - 0.11), r=m_r, seg=3)
    parts["AccentSheet"].append(mattress)
    # pillows: 66 x 46, leaning back on the headboard
    for x in (-0.37, 0.37):
        parts["AccentSheet"].append(pillow((0.66, 0.48, 0.05), (x, 0.73, m_top + 0.1), (17 * DEG, 0, x * 0.06),
                                           puff=0.08, dent=0.035 if x < 0 else 0.025))
    # the duvet: from the foot to 0.42, over the sides to the rails and over the foot; its top turned back
    A, zc = m_half - m_r, m_top - m_r
    R = m_r + 0.006 + 0.024
    parts["AccentDuvet"].append(drape(A, zc, R, m_y0 + m_r, 0.42, hang=0.1, hang_foot=0.06, thick=0.024, puff=0.04,
                                      flat=(10, 12), bend=3, fall=3, flare=0.12, pleat=0.014, wrinkle=0.007, seed=0.4))
    parts["AccentDuvet"].append(drape(A, zc, R + 0.022, 0.1, 0.42, hang=0.075, hang_foot=None, thick=0.02,
                                      puff=0.045, flat=(10, 4), bend=3, fall=2, flare=0.08, pleat=0.008, wrinkle=0.006,
                                      seed=2.0))
    # the fold at the head where the duvet turns back on itself: one soft roll over both layers' ends
    parts["AccentDuvet"].append(rolled_fold(A, zc, R - 0.001, 0.412, 0.075, 0.024, flare=0.1, pleat=0.008, seed=2.0))
    shapebake.detail("double_bed", [], waves=0.0012, wavy=("AccentDuvet", "AccentSheet"))
    return export("double_bed", parts)


# --------------------------------------------------------------------------- bedroom storage

def carcass(W, y_front, y_back, H, t=0.018, plinth=0.08, kick_in=0.05, shelves=(), side_rails=None, frame=0.07,
            sunk=0.006):
    """A veneered-board carcass open at the front: two sides from the floor to H, a top under the cornice, a bottom on
    the plinth, a hardboard back let in 6 mm, a kick board set back between the sides, shelves. side_rails (heights,
    () for one field): the sides' outer faces framed, a field sunk `sunk` inside a `frame`-wide border, split at the
    rails — a big bare side reads as a plank. Returns (body, back, kick) shape lists; the bottom's top is plinth + t."""
    xi = W / 2 - t
    yc, depth = (y_front + y_back) / 2, y_back - y_front
    body = []
    for sx in (-1, 1):
        side = s.rbox((t, depth, H), (sx * (W / 2 - t / 2), yc, H / 2), r=0.002, seg=1)
        if side_rails is not None:
            framed_face(side, (sx, 0, 0), "Z", side_rails, frame, sunk)
        body.append(side)
    inner = 2 * xi + 0.008
    body.append(s.rbox((inner, depth - 0.012, t), (0.0, yc - 0.004, H - t / 2), r=0.002, seg=1))
    body.append(s.rbox((inner, depth - 0.012, t), (0.0, yc - 0.004, plinth + t / 2), r=0.002, seg=1))
    for z in shelves:
        body.append(s.rbox((inner, depth - 0.03, t), (0.0, yc + 0.006, z), r=0.002, seg=1))
    back = [s.rbox((inner, 0.006, H - plinth - 0.004), (0.0, y_back - 0.009, (H + plinth) / 2), r=0.001, seg=1)]
    kick = [s.rbox((inner, 0.018, plinth + 0.004), (0.0, y_front + kick_in, plinth / 2 + 0.002), r=0.002, seg=1)]
    return body, back, kick


def framed_face(bm, normal, axis, rails, frame, sunk):
    """Frame-and-panel a board's face looking along `normal`: split it across `axis` at `rails`, then sink each field
    `sunk` inside a `frame`-wide border with a 6 mm bevelled step."""
    cuts(bm, axis, rails)
    n = Vector(normal)
    faces = [f for f in bm.faces if f.normal.dot(n) > 0.95 and f.calc_area() > 0.03]
    bmesh.ops.inset_individual(bm, faces=faces, thickness=frame, depth=0.0)
    bmesh.ops.inset_individual(bm, faces=faces, thickness=0.006, depth=-sunk)
    return bm


def framed_door(x0, x1, y_face, y_back, z0, z1, rails=(), frame=0.065, depth=-0.008, r=0.004):
    """A frame-and-panel door: a slab with softly rounded edges whose face is split at the heights `rails` into
    fields, each sunk `depth` inside a `frame`-wide border (a shaker door with mid rails)."""
    bm = s.rbox((x1 - x0, y_back - y_face, z1 - z0), ((x0 + x1) / 2, (y_face + y_back) / 2, (z0 + z1) / 2), r=r, seg=2)
    return framed_face(bm, (0, -1, 0), "Z", rails, frame, -depth)


def flat_pull(x, z, y_face, length, axis="X", width=0.022, thick=0.01, stand=0.016):
    """A flat steel bar pull on two round standoffs (the house's handle, as kitchen.bar_handle), along X or Z."""
    if axis == "Z":
        return kitchen.bar_handle(x, y_face, z - length / 2, z + length / 2, width=width, thick=thick, stand=stand)
    y = y_face - stand
    bar = s.rbox((length, thick, width), (x, y, z), r=0.005, seg=2)
    posts = [s.rcyl(0.009, stand + 0.008, (x + dx, y_face - stand / 2 + 0.004, z), axis="Y", seg=12, r=0.002, bevel_seg=1)
             for dx in (-(length / 2 - 0.03), length / 2 - 0.03)]
    return [bar] + posts


def model_wardrobe():
    """Two-door wardrobe 1.2 x 0.6 x 2.1 (the footprint as before; Items.Storage swings the doors, loot and the
    shelter map stand on its floor): a walnut-veneered carcass of 18 mm board — the sides to the floor, each framed
    with two fields sunk 6 mm (split at 1.04), a dark kick
    board set 5 cm back under the bottom, a hat shelf at 1.76 and a steel hanging rail in sockets under it, nothing
    lower (what is hidden stands on the bottom behind the doors: StorageMath.LootPose) — under a stepped cornice
    that overhangs it; two frame-and-panel doors (one tall field each, sunk 11 mm) overlaying the
    carcass, BodyDoor0 at -X and BodyDoor1 at +X, hinged at the outer edges, opening from the meeting edges with a
    6 mm dark gap between them (their 7 mm rounded edges darken it further); a vertical steel bar pull by each meeting edge and a keyhole escutcheon under the
    right one (AccentHandleDoor{n}). Hinge cups only in the baked maps.

    What reads at 3–5 m: the tall dark box under its overhanging cornice, the two doors' framed fields and the dark
    line between them, the two bright pulls side by side at hand height, the shadow notch of the plinth."""
    W, H = 1.17, 2.03
    y_front, y_back = -0.272, 0.29
    body, back, kick = carcass(W, y_front, y_back, H, shelves=(1.76,), side_rails=(1.04,), frame=0.075, sunk=0.006)
    # the cornice, 7 cm in three steps stepping out to the footprint's edges: a frieze over the doors, a cove, the cap
    body.append(s.rbox((1.178, 0.57, 0.03), (0.0, 0.009, H + 0.012), r=0.004, seg=1))
    body.append(s.rbox((1.17, 0.565, 0.026), (0.0, 0.0105, H + 0.036), r=0.012, seg=3, taper=(1.02, 1.04)))
    body.append(s.rbox((1.2, 0.6, 0.026), (0.0, -0.0, H + 0.057), r=0.009, seg=3))
    parts = {"Body": body, "AccentBack": back, "AccentKick": kick}
    # the hanging rail (oval steel tube) in its end sockets, under the hat shelf
    xi = W / 2 - 0.018
    parts["Trim"] = ([s.rcyl(0.013, 2 * xi + 0.006, (0.0, 0.01, 1.66), axis="X", seg=12, r=0.002, bevel_seg=1)]
                     + [s.rcyl(0.024, 0.014, (sx * (xi - 0.005), 0.01, 1.66), axis="X", seg=14, r=0.003, bevel_seg=1)
                        for sx in (-1, 1)])
    # the doors: 20 mm, overlaying the sides' edges (1 mm in front of them), from 1 cm under the bottom's top to under
    # the cornice
    face, d_back = y_front - 0.021, y_front - 0.001
    z0, z1 = 0.08 + 0.018 - 0.01, H - 0.006
    for i, sx in enumerate((-1, 1)):
        xa, xb = sx * 0.003, sx * (W / 2 - 0.002)
        parts[f"BodyDoor{i}"] = [framed_door(min(xa, xb), max(xa, xb), face, d_back, z0, z1, frame=0.075,
                                                 depth=-0.011, r=0.007)]
        pull = flat_pull(sx * 0.045, 1.1, face, 0.32, axis="Z", stand=0.013)
        if i == 1:      # the lock: an escutcheon with its key slot under the pull
            pull.append(s.rbox((0.026, 0.006, 0.05), (sx * 0.045, face - 0.002, 0.88), r=0.004, seg=2))
        parts[f"AccentHandleDoor{i}"] = pull
    extra = []
    for i, sx in enumerate((-1, 1)):            # the concealed hinges' cups on the doors' backs, at the outer edges
        extra += shapebake.rivets([(sx * (W / 2 - 0.045), d_back + 0.0002, z) for z in (0.25, 1.05, 1.85)], "Y",
                                  r=0.0175, h=0.0015)
    extra += shapebake.rivets([(0.045, face - 0.006, 0.88)], "-Y", r=0.003, h=0.001)     # (the key slot reads as a dot)
    shapebake.detail("wardrobe", extra, waves=0.0002, wavy=("Body",))
    return export("wardrobe", parts)


def model_dresser():
    """Chest of drawers 1.0 x 0.5, its top at 0.85 (the footprint and the top as before: Furnisher stands a thing on
    it): a walnut-veneered carcass with a face frame — the sides to the floor, rails between the drawers — and three
    drawers set into it 3 mm back with 5 mm dark gaps (their 7 mm rounded edges widen the dark line), graduated (the deepest at the bottom: BodyDrawer0 .. 2 top), each a
    slab front with a rounded edge on a box tray whose floor is 2.5 cm over the front's bottom (StorageMath
    .DrawerFloor) and a flat steel pull (AccentHandleDrawer{n}); a 19 mm top overhanging front and ends with a
    rounded edge over a cove strip set 9 mm in (TrimTop: the worn, handled surface); the sides framed, one field sunk 5 mm; a dark kick board set back under the bottom drawer.

    What reads at 3–5 m: the three stacked drawers in their frame with dark lines round each, the three bright
    pulls, the thicker top with its shadow line, the notch of the plinth."""
    W, y_front, y_back = 0.97, -0.237, 0.235
    t, plinth, top_z = 0.018, 0.06, 0.822
    body, back, kick = carcass(W, y_front, y_back, top_z, t=t, plinth=plinth, kick_in=0.04, side_rails=(), frame=0.06,
                               sunk=0.005)
    # the face frame: a top rail under the top and rails between the drawers (front strips, 2 mm proud of the carcass)
    xi = W / 2 - t
    z_a = plinth + t
    hs = (0.282, 0.226, 0.17)                    # graduated: 1.25 / 1.0 / 0.75
    openings, z = [], z_a
    for h in hs:
        openings.append((z, z + h))
        z += h + 0.018
    openings = tuple(openings)
    rails = [(o1, n0) for (_, o1), (n0, _) in zip(openings, openings[1:])] + [(openings[-1][1], top_z - t + 0.002)]
    for za, zb in rails:
        body.append(s.rbox((2 * xi + 0.008, 0.04, zb - za), (0.0, y_front + 0.018, (za + zb) / 2), r=0.002, seg=1))
    parts = {"Body": body, "AccentBack": back, "AccentKick": kick}
    # the top: a 19 mm board with a rounded upper edge over a cove strip set 9 mm in (a thin top with a stepped
    # edge, not a 28 mm slab); its surface stays at 0.85
    ty0, ty1 = y_front - 0.022, y_back + 0.012
    parts["TrimTop"] = [s.rbox((1.0, ty1 - ty0, 0.019), (0.0, (ty0 + ty1) / 2, 0.85 - 0.0095), r=0.007, seg=3),
                        s.rbox((1.0 - 0.018, ty1 - ty0 - 0.018, 0.0105), (0.0, (ty0 + ty1) / 2 + 0.0045, top_z + 0.0035),
                               r=0.0045, seg=2)]
    gap = 0.005
    face = y_front + 0.001                       # (3 mm behind the face frame: a shadow step round every drawer)
    for k, (za, zb) in enumerate(openings):
        f0, f1 = za + gap, zb - gap
        front = s.rbox((2 * xi - 2 * gap, 0.019, f1 - f0), (0.0, face + 0.0095, (f0 + f1) / 2), r=0.007, seg=2)
        tray = s.tray(-xi + 0.012, xi - 0.012, face + 0.016, y_back - 0.025, f0 + 0.013, (f1 - f0) - 0.045, t=0.012)
        # the side runners: a strip on each side of the box out to the carcass's side (1 mm into it), as it hangs
        tray += [s.rbox((0.014, y_back - 0.06 - face, 0.012), (sx * (xi - 0.006), (face + y_back - 0.03) / 2 + 0.01,
                                                              f0 + 0.04), r=0.001, seg=1) for sx in (-1, 1)]
        parts[f"BodyDrawer{k}"] = [front] + tray
        parts[f"AccentHandleDrawer{k}"] = flat_pull(0.0, (f0 + f1) / 2 + 0.02, face, 0.2)
    extra = []
    for k, (za, zb) in enumerate(openings):     # the pulls' screws through the front (baked, inside the tray)
        extra += shapebake.rivets([(dx, face + 0.019 + 0.0002, (za + zb) / 2 + 0.02) for dx in (-0.07, 0.07)], "Y",
                                  r=0.004, h=0.001)
    shapebake.detail("dresser", extra, waves=0.0002, wavy=("Body",))
    return export("dresser", parts)


MODELS = {
    "hospital_bed": model_hospital_bed,
    "double_bed": model_double_bed,
    "wardrobe": model_wardrobe,
    "dresser": model_dresser,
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
