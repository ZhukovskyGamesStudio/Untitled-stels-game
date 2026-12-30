"""The ward's bed and what stands round it, modelled as the things they are made of (skill designed-model): the electric
ward bed (hospital_bed), its bedding as three pieces of its own laid on that bed (ward_bedding_made, ward_bedding_turned,
ward_bedding_stripped: the game shows one at a time), the bedside cabinet (bedside_locker) and the visitors' sofa bed
(ward_sofa).

How they are made. The bed: a dark powder-coated chassis on twin castors, two lift columns, a white tube frame,
moulded off-white plastic head and foot boards and four split side rails - every one a soft tube of a frame round a
thinner web with a coloured plate let into it, a hand grip left open above the web. The bedding is cloth: the made
blanket and sheet are one dense surface wrapped round the mattress's edges with their folds, the blanket thrown back
and the pillows are drawn as dense surfaces too, and every one is then thinned out to the game's triangles, its fine
creases baked from the dense cloth (shapebake.detail). The cabinet: laminate boards with rounded ABS edges, one drawer
over an open niche over a door. The sofa: wipe-clean vinyl pads with piped seams between slim laminate arms on steel
sleds.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_ward_bed.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=<names> bakes their maps, then python Tools/Art/shape_story.py <names>)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). The bed's head is at +Y (against the wall). Object names are material
roles: Body, Accent… / Trim… (another real material), AccentHouse… (the parts the game paints in the hospital's own
colour, and nothing else). Only the cabinet moves: BodyDrawer0, BodyDoorL1 and what rides on them (…Drawer0, …Door1:
a rider's name carries the bare number, StorageMath.Follows does not read "DoorL1").
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from home_beds import bend_y, cuts  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_ward import bent, export  # noqa: E402
from office_seating import rrect, smoothstep, sweep  # noqa: E402

DEG = math.pi / 180

# the bed the bedding lies on: one set of numbers for both
HINGE, DECK, BACK = 0.22, 0.515, 28 * DEG    # where the backrest bends, the deck's top, how far it is raised
TOP, HALF, EDGE = 0.66, 0.425, 0.045         # the made-up mattress (its fitted sheet on): its top, half its width, its edge's radius
FOOT, HEAD = -0.96, 0.93                     # its ends (the head's along the bent mattress)
RAIL_X, RAIL_T = 0.463, 0.028                # the side rails: their middle, their thickness
BOARD_Y = 1.012                              # the boards' middle


# --------------------------------------------------------------------------- moulded panels

def outline(corners, radii, d=0.0, n=3):
    """A closed outline through convex corners (counter-clockwise), each rounded on an arc of its own radius, drawn in by
    d (n points a corner, or a list of them): the same number of points whatever d is, so two of them can be skinned."""
    pts, m = [], len(corners)
    P = [Vector(c) for c in corners]
    lines = []
    n = [n] * m if isinstance(n, int) else n
    for i in range(m):
        t = (P[(i + 1) % m] - P[i]).normalized()
        nrm = Vector((-t.y, t.x))                                # (inward for a counter-clockwise outline)
        lines.append((P[i] + nrm * d, t))
    for i in range(m):
        p0, t0 = lines[i - 1]
        p1, t1 = lines[i]
        cross = t0.x * t1.y - t0.y * t1.x
        k = ((p1.x - p0.x) * t1.y - (p1.y - p0.y) * t1.x) / cross
        c = p0 + t0 * k
        r = max(0.002, radii[i] - d)
        ang = math.atan2(cross, t0.dot(t1))
        back = r * math.tan(ang / 2)
        centre = c - t0 * back + Vector((-t0.y, t0.x)) * r
        a0 = math.atan2(-t0.x, t0.y)                             # (the direction from the centre to the arc's start)
        for j in range(n[i] + 1):
            a = a0 + ang * j / n[i]
            pts.append(centre + Vector((math.cos(a), math.sin(a))) * r)
    return pts


def stacked(rings, plane, at):
    """Skin outlines of equal point count into a solid: rings = [(points, depth)], the points in the plane 'X' (y, z) or
    'Y' (x, z), the depth across it, measured from `at`."""
    bm = bmesh.new()
    loops = []
    for pts, w in rings:
        if plane == "X":
            loops.append([bm.verts.new((at + w, p.x, p.y)) for p in pts])
        else:
            loops.append([bm.verts.new((p.x, at + w, p.y)) for p in pts])
    k = len(loops[0])
    for a, b in zip(loops, loops[1:]):
        for j in range(k):
            bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
    bm.faces.new(loops[0])
    bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def moulded(P, role, plane, at, corners, radii, tube, thick, web_top, web_t, posts, insert, sides=(-1, 1)):
    """A moulded plastic panel as ward beds have them: a soft tube of a frame (tube wide, thick deep) round the outline, a
    thinner web filling it up to web_top(u) (the hand grip stays open over it) with `posts` across the grip, and a
    coloured plate (AccentHouseInsert) let into the web's face on the given sides. insert = (u0, u1, z0, z1, radius)."""
    ring = outline(corners, radii, tube / 2, [(5 if plane == "Y" else 4) if 0.09 < r < 0.3 else 2 if r < 0.3 else 1 for r in radii])
    side = (1, 0, 0) if plane == "X" else (0, 1, 0)
    path = [(at, p.x, p.y) if plane == "X" else (p.x, at, p.y) for p in ring]
    prof = rrect(thick, tube, min(thick, tube) * 0.36, n=1)
    add(P, role, sweep(path, side, prof, closed=True))
    # the web: the lower part of the outline, its edge running in the frame's middle
    us = [c[0] for c in corners]
    u0, u1 = min(us) + tube * 0.5, max(us) - tube * 0.5
    zlo = {u0: min(c[1] for c in corners if c[0] < (u0 + u1) / 2) + tube * 0.5,
           u1: min(c[1] for c in corners if c[0] > (u0 + u1) / 2) + tube * 0.5}
    wc = [(u0, zlo[u0]), (u1, zlo[u1]), (u1, web_top(u1)), (u0, web_top(u0))]
    wr = [max(0.012, radii[0] - tube / 2), max(0.012, radii[1] - tube / 2), 0.02, 0.02]
    iu0, iu1, iz0, iz1, ir = insert
    ic = [(iu0, iz0(iu0)), (iu1, iz0(iu1)), (iu1, iz1(iu1)), (iu0, iz1(iu0))]
    w = web_t / 2
    rings = [(outline(wc, wr, 0.0, 2), -w), (outline(wc, wr, 0.0, 2), w)]     # (its edge runs inside the frame)
    lip = 0.004                                                  # the seat pressed for the plate: its wall, its floor
    for sgn, end in ((-1, 0), (1, -1)):
        if sgn in sides:
            seat = [(outline(ic, [ir] * 4, -0.004, 2), sgn * w), (outline(ic, [ir] * 4, 0.0, 2), sgn * (w - lip))]
            rings = list(reversed(seat)) + rings if end == 0 else rings + seat
    add(P, role, stacked(rings, plane, at))
    for sgn in sides:                                            # the plate: 1.5 mm under the web's face, a hairline round it
        add(P, "AccentHouseInsert", stacked([(outline(ic, [ir] * 4, 0.003, 2), sgn * (w - lip - 0.002)),
                                             (outline(ic, [ir] * 4, 0.003, 2), sgn * (w - 0.0014))], plane, at))
    for u in posts:                                              # (up into the frame where it runs over the post)
        top = max(p.y + (q.y - p.y) * (u - p.x) / (q.x - p.x) for p, q in zip(ring, ring[1:] + ring[:1])
                  if abs(q.x - p.x) > 1e-6 and min(p.x, q.x) <= u <= max(p.x, q.x))
        lo = web_top(u) - 0.008
        size = (web_t * 0.9, 0.04, top - lo) if plane == "X" else (0.045, web_t * 0.9, top - lo)
        z = (top + lo) / 2
        add(P, role, s.rbox(size, (at, u, z) if plane == "X" else (u, at, z), r=0.005, seg=1, vertical_only=True))


# --------------------------------------------------------------------------- the bed

def lying_block(rings, mid, L, grow=0.0, n=2, r=0.055):
    """A mattress-like block from rounded outlines: rings = [(z, how far drawn in)], the plan as the mattress's, `grow` bigger."""
    bm = bmesh.new()
    loops = [[bm.verts.new((x, y + mid, z)) for x, y in rrect(2 * (HALF + grow - d), L + 2 * (grow - d), max(0.012, r - d), n=n)]
             for z, d in rings]
    k = len(loops[0])
    for a, b in zip(loops, loops[1:]):
        for j in range(k):
            bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
    bm.faces.new(list(reversed(loops[0])))
    bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def model_hospital_bed():
    """Electric hospital ward bed 0.96 x 2.1, the mattress at 0.66 (the footprint and the height of the things laid on it
    as before; its head at +Y, before the bed head unit on the wall). How such a bed is made: a dark powder-coated chassis
    on four 125 mm twin-wheel castors with a brake bar across the foot, two telescopic lift columns, a white steel deck
    frame whose backrest section is raised about 28 degrees, moulded off-white plastic head and foot boards in steel
    sockets with bumper rollers at their corners, four split side rails (the head pair up, the foot pair let down beside
    the frame), a coloured plate let into every one of them; a foam mattress bending with the backrest in a white fitted
    sheet, the blue cover showing only under the sheet's edge.

    What reads at 3-5 m: the pale rounded boards with their long hand grips and the hospital's colour in them, the raised
    backrest in white cloth between the two raised rails, the dark chassis and wheels under it. The blanket, the top sheet
    and the pillow are not here: ward_bedding_* lie on it."""
    P = parts("Body", "AccentBase", "AccentCastor", "AccentBoard", "AccentRail", "AccentHouseInsert", "AccentMattress",
              "AccentSheet")
    # ---- the chassis: two long box tubes, cross members over the castors, a moulded cover between the columns
    for sx in (-1, 1):
        add(P, "AccentBase", s.rbox((0.07, 1.86, 0.06), (sx * 0.3, 0.0, 0.2), r=0.012, seg=1))
    for sy in (-1, 1):
        add(P, "AccentBase", s.rbox((0.8, 0.08, 0.05), (0.0, sy * 0.88, 0.2), r=0.012, seg=1))
    add(P, "AccentBase", s.rbox((0.56, 1.24, 0.07), (0.0, 0.0, 0.215), r=0.025, seg=1))
    for y in (-0.52, 0.52):                                       # the lift columns: a wide sleeve, a narrower tube out of it
        add(P, "AccentBase", s.rbox((0.22, 0.15, 0.2), (0.0, y, 0.33), r=0.02, seg=1))
        add(P, "Body", s.rbox((0.16, 0.1, 0.13), (0.0, y, 0.455), r=0.012, seg=1, vertical_only=True))
    add(P, "AccentBase", s.rcyl(0.012, 0.72, (0.0, -0.93, 0.13), axis="X", seg=8, r=0.0))     # the brake bar, a pedal each side
    for sx in (-1, 1):
        add(P, "AccentBase", s.rbox((0.09, 0.07, 0.022), (sx * 0.2, -0.955, 0.13), r=0.008, seg=1, rot=(-12 * DEG, 0, 0)))
        add(P, "AccentBase", s.rbox((0.03, 0.04, 0.08), (sx * 0.2, -0.915, 0.165), r=0.0))
    for sx in (-1, 1):                                             # castors: twin wheels either side of a dark housing
        for sy in (-1, 1):
            cx, cy = sx * 0.36, sy * 0.88
            for dx in (-0.024, 0.024):
                add(P, "AccentCastor", s.rcyl(0.0625, 0.03, (cx + dx, cy + 0.03, 0.0625 * math.cos(math.pi / 10)), axis="X", seg=10, r=0.007, bevel_seg=1))
            add(P, "AccentCastor", s.rbox((0.032, 0.09, 0.08), (cx, cy + 0.015, 0.09), r=0.0))
            add(P, "AccentCastor", s.rcyl(0.022, 0.06, (cx, cy, 0.15), seg=6, r=0.0))
    # ---- the deck frame: white box tubes, sockets for the boards at its ends
    for sx in (-1, 1):
        add(P, "Body", s.rbox((0.045, 1.94, 0.055), (sx * 0.411, 0.0, 0.485), r=0.01, seg=1))
    for sy in (-1, 1):
        add(P, "Body", s.rbox((0.83, 0.045, 0.054), (0.0, sy * 0.95, 0.4848), r=0.01, seg=1))
        for sx in (-1, 1):
            add(P, "Body", s.rbox((0.055, 0.075, 0.11), (sx * 0.33, sy * 0.975, 0.478), r=0.012, seg=1))
    add(P, "Body", s.rbox((0.8, 1.17, 0.02), (0.0, HINGE - 0.585 - 0.005, DECK - 0.01), r=0.006, seg=1))
    back = s.rbox((0.8, 0.70, 0.02), (0.0, HINGE + 0.355, DECK - 0.01), r=0.006, seg=1)
    add(P, "Body", bend_y(back, HINGE, DECK - 0.02, BACK, blend=0.001))
    for y in (-0.52, 0.52):                                       # the columns carry the deck by cross tubes
        add(P, "Body", s.rbox((0.81, 0.05, 0.04), (0.0, y, 0.475), r=0.0))
    for sx in (-1, 1):                                            # the backrest's struts: from the frame up under it
        add(P, "Body", s.rbox((0.03, 0.03, 0.27), (sx * 0.3, 0.70, 0.60), r=0.0, rot=(-22 * DEG, 0, 0)))
    # ---- the boards: the head board higher; bumper rollers low on their outer corners
    for sy, z0, z1 in ((1, 0.44, 1.06), (-1, 0.44, 0.87)):
        W = 0.462
        corners = [(-W, z0), (W, z0), (W, z1 - 0.03), (0, z1), (-W, z1 - 0.03)]
        wt = z1 - 0.142
        moulded(P, "AccentBoard", "Y", sy * BOARD_Y, corners, [0.07, 0.07, 0.16, 0.5, 0.16], 0.064, 0.044,
                lambda u, wt=wt: wt, 0.027, (-0.14, 0.14),
                (-0.33, 0.33, (lambda u, z=z0: z + (0.1 if sy < 0 else 0.26)), (lambda u, wt=wt: wt - 0.045), 0.045),
                sides=(-1, 1) if sy < 0 else (1,))              # (the head board's inner side is behind the raised mattress)
        for sx in (-1, 1):
            add(P, "AccentCastor", s.lathe([(0.0, 0.485), (0.021, 0.485), (0.027, 0.492), (0.027, 0.523), (0.021, 0.53),
                                            (0.0, 0.53)], seg=8, loc=(sx * 0.447, sy * 1.0225, 0)))
    # ---- the side rails: the head pair up, the foot pair let down beside the frame
    for sx in (-1, 1):
        head = [(0.09, 0.585), (0.80, 0.625), (0.80, 1.0), (0.09, 0.90)]
        foot = [(-0.74, 0.205), (-0.05, 0.205), (-0.05, 0.452), (-0.74, 0.425)]

        def top_h(u):
            return 0.90 + (u - 0.09) / 0.71 * 0.10 - 0.095

        def low_h(u):
            return 0.585 + (u - 0.09) / 0.71 * 0.04 + 0.055

        def top_f(u):
            return 0.425 + (u + 0.74) / 0.69 * 0.027 - 0.088
        for corners, radii, top, posts, insert in (
                (head, [0.07, 0.07, 0.13, 0.13], top_h, (0.445,), (0.19, 0.70, low_h, lambda u: top_h(u) - 0.022, 0.025)),
                (foot, [0.06, 0.07, 0.10, 0.10], top_f, (-0.395,), (-0.65, -0.14, lambda u: 0.262, lambda u: top_f(u) - 0.014, 0.022))):
            moulded(P, "AccentRail", "X", sx * RAIL_X, corners, radii, 0.05, RAIL_T, top, 0.019, posts, insert, sides=(sx,))
        for y in (0.22, 0.66):                                     # the raised rail's two swing arms, up from the frame
            add(P, "Body", s.rbox((0.028, 0.045, 0.165), (sx * 0.445, y, 0.5475), r=0.0))
        for y in (-0.60, -0.19):                                   # the lowered one's, down from it
            add(P, "Body", s.rbox((0.028, 0.045, 0.16), (sx * 0.445, y, 0.40), r=0.0))
    # ---- the mattress in its blue cover, the fitted sheet over it with its elastic edge
    L, mid = HEAD - FOOT, (HEAD + FOOT) / 2
    rows = [HINGE + 0.03 * k for k in range(5)] + [-0.6, -0.2, 0.6]
    core = lying_block([(DECK + 0.001, 0.02), (DECK + 0.014, 0.006), (DECK + 0.06, 0.006), (DECK + 0.10, 0.012)], mid, L, n=1)
    add(P, "AccentMattress", bend_y(cuts(core, "Y", rows), HINGE, DECK, BACK))
    z0 = DECK + 0.036
    sheet = lying_block([(z0 - 0.002, 0.012), (z0 + 0.006, 0.0015), (TOP - EDGE, 0.0), (TOP - 0.021, 0.0075), (TOP - 0.007, 0.022),
                         (TOP - 0.0015, 0.038), (TOP, 0.062)], mid, L)
    add(P, "AccentSheet", bend_y(cuts(sheet, "Y", rows), HINGE, DECK, BACK))
    extra = []
    for sy in (-1, 1):
        extra += shapebake.rivets([(sx * 0.33, sy * 1.0128, 0.5) for sx in (-1, 1)], "-Y" if sy < 0 else "Y", r=0.004, h=0.0008)
    shapebake.detail("hospital_bed", extra, waves=0.0012, wavy=("AccentSheet",))
    return mended(export("hospital_bed", P, soft=("AccentSheet", "AccentMattress", "AccentBoard", "AccentRail")))


# --------------------------------------------------------------------------- cloth

def ridge(x, y, seed):
    """Creases: narrow rounded crests between broad soft hollows, 0..1."""
    return math.exp(-(noise.noise(Vector((x, y, seed))) * 4.2) ** 2)


def cloth_shell(us, vs, outer, inner):
    """A closed piece of cloth over a parameter grid: outer(u, v) and inner(u, v) give the two faces, the hem between
    them rounded. Returns (the solid, the outer face alone for the bake)."""
    bm, top = bmesh.new(), bmesh.new()
    O = [[Vector(outer(u, v)) for v in vs] for u in us]
    I = [[Vector(inner(u, v)) for v in vs] for u in us]
    a = [[bm.verts.new(p) for p in col] for col in O]
    b = [[bm.verts.new(p) for p in col] for col in I]
    c = [[top.verts.new(p) for p in col] for col in O]
    nu, nv = len(us), len(vs)
    for i in range(nu - 1):
        for j in range(nv - 1):
            bm.faces.new((a[i][j], a[i + 1][j], a[i + 1][j + 1], a[i][j + 1]))
            bm.faces.new((b[i][j], b[i][j + 1], b[i + 1][j + 1], b[i + 1][j]))
            top.faces.new((c[i][j], c[i + 1][j], c[i + 1][j + 1], c[i][j + 1]))
    loop = [(i, 0) for i in range(nu)] + [(nu - 1, j) for j in range(1, nv)] + [(i, nv - 1) for i in range(nu - 2, -1, -1)] \
        + [(0, j) for j in range(nv - 2, 0, -1)]
    mids = []
    for i, j in loop:
        i2, j2 = min(max(i, 1), nu - 2), min(max(j, 1), nv - 2)
        out = (O[i][j] - O[i2][j2]).normalized()
        mids.append(bm.verts.new((O[i][j] + I[i][j]) / 2 + out * (O[i][j] - I[i][j]).length * 0.45))
    m = len(loop)
    for k in range(m):
        (i, j), (i2, j2) = loop[k], loop[(k + 1) % m]
        bm.faces.new((a[i2][j2], a[i][j], mids[k], mids[(k + 1) % m]))
        bm.faces.new((mids[(k + 1) % m], mids[k], b[i][j], b[i2][j2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    top.normal_update()
    return bm, top


def thinned(bm, target):
    """Decimate to about `target` triangles: flat cloth goes, the folds keep theirs."""
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    n = len(bm.faces)
    if n <= target:
        return bm
    obj = s._temp_object(bm, "_thin")
    bm.free()
    mod = obj.modifiers.new("dec", "DECIMATE")
    mod.ratio = target / n
    out = s._evaluated(obj)
    bmesh.ops.dissolve_degenerate(out, dist=1e-5, edges=out.edges[:])
    bmesh.ops.triangulate(out, faces=out.faces[:])
    return out


def lifted(bm, d=0.0008):
    """The dense cloth a hair over the game's (the bake then reads its creases, never the thinned surface under it)."""
    bm.normal_update()
    moves = [(v, v.normal.copy()) for v in bm.verts]
    for v, n in moves:
        v.co += n * d
    return bm


DENSE = {}           # model name -> the dense cloth its maps are baked from, its faces the way they really face


def cloth_detail(name, bms, waves=0.0, wavy=()):
    """shapebake.detail for thin cloth. The bake turns its detail's faces outward by a guess that needs a body: an open sheet or
    a pillow's thin corner came out inside out, and its normals with it. So the cloth is kept here as it was drawn, and
    put back over the guessed one (_detailed below)."""
    joined = bmesh.new()
    for b in bms:
        meshfix.turn_outward(b)                                  # (closed pieces by what they enclose; open ones as drawn)
        me = bpy.data.meshes.new("_dense")
        b.to_mesh(me)
        joined.from_mesh(me)
        bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new("_dense_" + name)
    joined.to_mesh(me)
    joined.free()
    for p in me.polygons:
        p.use_smooth = True
    DENSE[name] = me
    shapebake.detail(name, bms, waves=waves, wavy=wavy)


_guessed = shapebake._detailed


def _detailed(objs, name):
    made = _guessed(objs, name)
    if name in DENSE:
        for h in made:
            if h.name.startswith("_hi_detail"):
                h.data = DENSE.pop(name)
    return made


shapebake._detailed = _detailed


def mended(path):
    """The baked normals put right after the export: where a ray met the back of a surface (two parts pressed together, the
    bottom of a tight fold) the pixel points into the face and would be drawn black; it becomes the face's own normal."""
    name = os.path.splitext(os.path.basename(path))[0]
    if not shapebake.wanted(path):
        return path
    import numpy as np
    full = os.path.abspath(path).replace("\\", "/")
    root = full[:full.index("/Art/Models/")] + "/Art" if "/Art/Models/" in full else os.path.dirname(os.path.dirname(os.path.dirname(full)))
    img = bpy.data.images.load(os.path.join(root, "Textures", "Shapes", name + "_n.png"))
    img.colorspace_settings.name = "Non-Color"
    px = np.empty(len(img.pixels), np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    bad = px[:, 2] < 0.55
    px[bad, :3] = (0.5, 0.5, 1.0)
    img.pixels.foreach_set(px.ravel())
    img.save()
    bpy.data.images.remove(img)
    print(f"   MENDED {name}: {100.0 * bad.mean():.1f}% of the normal map")
    return path


def on_bed(bm):
    """Laid flat along the mattress, then bent with the backrest."""
    return bend_y(bm, HINGE, DECK, BACK)


def steps(a, b, h):
    n = max(1, int(round((b - a) / h)))
    return [a + (b - a) * k / n for k in range(n + 1)]


def over_mattress(d, off, drop, lean):
    """The way across the mattress: d metres from its middle, `off` over its surface -> (x, z): flat, round the edge on a
    circle, then down (never further than `drop`), leaning out by `lean` per metre."""
    A, R = HALF - EDGE, EDGE + off
    sgn, e = (1 if d >= 0 else -1), abs(d) - A
    if e <= 0:
        return d, TOP + off
    q = R * math.pi / 2
    if e <= q:
        return sgn * (A + R * math.sin(e / R)), TOP + off - R * (1 - math.cos(e / R))
    h = min(e - q, drop)
    return sgn * (A + R + h * lean), TOP + off - R - h


def pillow_cloth(seed, a=0.30, b=0.20, up=0.105, down=0.036, slack=1.0):
    """A pillow about the origin, dense: two sheets sewn round their edge over a soft filling. Its corners are pointed and
    thin, its sides drawn in between them, the cloth puckers along the seam and creases from the corners in; the underside
    lies flat. slack: how loose the case is (its creases)."""
    nx, ny = 56, 40
    bm = bmesh.new()

    def spread(k, n):                                            # (points closer together toward the seam)
        q = 2 * k / n - 1
        return math.sin(q * math.pi / 2) * 0.6 + q * 0.4

    def at(u, v, side):
        x, y = a * u * (1 - 0.07 * (1 - v * v)), b * v * (1 - 0.09 * (1 - u * u))
        full = ((1 - abs(u) ** 2.4) * (1 - abs(v) ** 2.4)) ** 0.55
        seam = min((1 - abs(u)) * a, (1 - abs(v)) * b)
        along = y if (1 - abs(u)) * a < (1 - abs(v)) * b else x
        lump = 1 + 0.16 * noise.noise(Vector((x * 6, y * 6, seed)))
        z = (up * lump if side else -down) * full
        if side:
            near = math.exp(-seam / 0.045) * min(1.0, seam / 0.012)
            z += slack * near * 0.005 * math.sin(along * 95 + 5 * noise.noise(Vector((along * 14, seed, u + v))))
            cx, cy = a - abs(x), b - abs(y)                      # creases fanning from each corner in
            ang, far = math.atan2(cy, cx), math.hypot(cx, cy)
            z += slack * 0.007 * math.cos(ang * 13 + seed + math.copysign(1.0, x) * 2) * math.exp(-far / 0.10) * min(1.0, far / 0.03)
            z += slack * 0.0045 * (ridge(x * 4 + 2 * y, y * 8 - x * 2, seed + 5) - 0.25) * min(1.0, seam / 0.05)
        return Vector((x, y, z))
    grid = {}
    for side in (0, 1):
        for i in range(nx + 1):
            for j in range(ny + 1):
                if side and (i in (0, nx) or j in (0, ny)):
                    grid[1, i, j] = grid[0, i, j]
                else:
                    grid[side, i, j] = bm.verts.new(at(spread(i, nx), spread(j, ny), side))
        for i in range(nx):
            for j in range(ny):
                q = [grid[side, i, j], grid[side, i + 1, j], grid[side, i + 1, j + 1], grid[side, i, j + 1]]
                bm.faces.new(q if side else list(reversed(q)))
    bm.normal_update()
    return bm


def lay_pillow(bm, y, turn=0.0, x=0.0, sink=0.003):
    """A pillow on the bed: turned, its flat underside `sink` into the sheet, along the raised backrest."""
    lo = min(v.co.z for v in bm.verts)
    s.place(bm, rot=(0, 0, turn))
    s.place(bm, (x, y, TOP - lo - sink))
    # the backrest is straight there: turned as one piece (the mattress's own bend would shear it)
    return bend_y(bm, HINGE, DECK, BACK, blend=0.001)


def model_ward_bedding_made():
    """The bed made: the top sheet and a thin blanket smooth over the mattress, tucked between it and the foot board, falling
    17 cm down both sides with a hem and a few soft folds (at the head end tucked behind the raised rails), the sheet
    turned down over the blanket at the chest, a plump white pillow on the backrest, a folded throw in the hospital's
    colour across the foot third. Its flat place for a thing: x +-0.2, 0.4 m footwards of the middle."""
    P = parts("BodySheet", "AccentBlanket", "AccentPillow", "AccentHouseThrow")
    extra = []
    A = HALF - EDGE

    def free(y):
        """1 beside the lowered rails (the cloth falls outside the frame), 0 behind the raised ones."""
        return 1.0 - smoothstep(-0.06, 0.07, y)

    def fold(y, sgn):
        """The falling cloth's folds along the side, about -1..1: soft, uneven."""
        w = y * 1.0 + 0.10 * noise.noise(Vector((y * 2.3, sgn * 4.0, 2.7)))
        return (math.sin(2 * math.pi * w / 0.31 + sgn) + 0.5 * math.sin(2 * math.pi * w / 0.17 + 2.0 * sgn)) / 1.5

    def surface(d, y, off, drop, flat, amp):
        """A point of the bedding's face: over the mattress, down its sides, down behind the foot board."""
        sgn = 1 if d >= 0 else -1
        k = free(y)
        hang = drop * (0.55 + 0.45 * k) + 0.006 * noise.noise(Vector((y * 3.1, sgn, 0.4)))
        x, z = over_mattress(d, off, hang, 0.08 * k)
        e = abs(d) - A - (EDGE + off) * math.pi / 2
        fall = min(1.0, max(0.0, (abs(d) - A) / ((EDGE + off) * math.pi / 2 + hang)))
        x += sgn * k * (0.017 * fold(y, sgn) + 0.007) * fall ** 1.2
        # the foot: over the mattress's end and down before the board
        yy = y
        f = FOOT + EDGE - y
        if f > 0:
            R = EDGE + off
            q = R * math.pi / 2
            if f <= q:
                yy, dz = FOOT + EDGE - R * math.sin(f / R), R * (1 - math.cos(f / R))
            else:
                yy, dz = FOOT + EDGE - R, R + (f - q)
            z = min(z, TOP + off - dz)
        if not flat:
            calm = 1.0 - 0.75 * math.exp(-((abs(x) - 0.2) / 0.13) ** 2 - ((y + 0.4) / 0.13) ** 2)
            on = min(1.0, max(0.0, 1.0 - fall * 0.8)) * (1.0 if f <= 0 else 0.3)
            h = 0.55 * ridge(x * 1.6 + 0.6 * y, y * 4.2, 1.0) + 0.45 * ridge(x * 3.4 - 1.5 * y, y * 2.2 + x, 7.0)
            h += 0.5 * noise.noise(Vector((x * 2.0, y * 2.4, 3.0)))
            z += amp * h * on * calm
        return Vector((x, yy, z))
    half = A + (EDGE + 0.011) * math.pi / 2 + 0.114

    def grid(y0, y1, hu, hv, half=half):
        return steps(-half, half, hu), steps(y0, y1, hv)
    foot = FOOT + EDGE - (EDGE + 0.011) * math.pi / 2 - 0.02
    # the blanket: its head edge under the turned-down sheet
    us, vs = grid(foot, 0.36, 0.018, 0.018)
    bm, top = cloth_shell(us, vs, lambda d, y: surface(d, y, 0.011 - 0.005 * smoothstep(0.262, 0.29, y), 0.114, False, 0.010),
                          lambda d, y: surface(d, y, 0.002, 0.114, True, 0.0))
    add(P, "AccentBlanket", thinned(on_bed(bm), 1850))
    extra.append(on_bed(lifted(top)))
    # the sheet turned down over it: 24 cm of it, its head side the fold it turns in, under
    # the pillow's edge

    def sheet_out(d, y):
        nose = max(0.0, (y - 0.48) / 0.02)
        return surface(d, y, 0.0200 - 0.007 * min(1.0, nose) ** 2, 0.112, False, 0.010)

    def sheet_in(d, y):
        return surface(d, y, 0.0130 - 0.0120 * smoothstep(0.36, 0.385, y), 0.112, False, 0.010 * (1 - smoothstep(0.36, 0.385, y)))
    us, vs = grid(0.255, 0.50, 0.02, 0.016)
    bm, top = cloth_shell(us, vs, sheet_out, sheet_in)
    add(P, "BodySheet", thinned(on_bed(bm), 620))
    extra.append(on_bed(lifted(top)))
    # the throw: folded in two, laid across the foot third, its ends hanging short of the blanket's hem
    thalf = A + (EDGE + 0.026) * math.pi / 2 + 0.075

    def throw(d, y, off, amp):
        p = surface(d, y + 0.02 * d, off, 0.075, False, 0.010)
        p.z += amp * ridge(d * 4.0 + y, y * 5.0 - d, 12.0)
        return p
    us, vs = steps(-thalf, thalf, 0.02), steps(-0.885, -0.565, 0.018)
    bm, top = cloth_shell(us, vs, lambda d, y: throw(d, y, 0.027, 0.004), lambda d, y: throw(d, y, 0.0125, 0.0))
    add(P, "AccentHouseThrow", thinned(bm, 760))
    extra.append(lifted(top))
    # the pillow, its front edge on the sheet's fold (two pieces apart, meshfix would shift it off its place on the bed)
    pil = pillow_cloth(8.0)
    extra.append(lay_pillow(lifted(pil.copy()), 0.645))
    add(P, "AccentPillow", lay_pillow(thinned(pil, 1000), 0.645))
    cloth_detail("ward_bedding_made", extra)
    return mended(export("ward_bedding_made", P, soft=tuple(P)))


def raw_part(name, bm):
    """An object of an open cloth face, its faces kept facing as they are (part() would guess)."""
    s._box_uv(bm)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return s.finish(obj, 89.0)


def model_ward_bedding_turned():
    """The bed someone has just got up from: the blanket and the top sheet thrown back together, diagonally, in soft heaps
    toward the foot (the sheet, its inner side, on top where they are turned over), the fitted sheet creased where they
    lay, the pillow askew with the head's hollow in it."""
    P = parts("BodySheet", "AccentPillow")
    extra = []
    # ---- the blanket (its middle surface): from the foot board over the bed to a slanting line, there rolled over and back
    # toward the foot in long soft waves that lean over, its sides falling where they pass the mattress's edge
    nu, nv, wide, long = 76, 120, 0.54, 1.55
    a = 17 * DEG
    n, t, p0 = Vector((math.sin(a), math.cos(a))), Vector((math.cos(a), -math.sin(a))), Vector((0.0, -0.17))
    lying = bmesh.new()
    rows = []

    def thrown(u, v):
        q = Vector((u, v)) - p0
        along, dist = q.dot(t), q.dot(n) + 0.05 * noise.noise(Vector((u * 2.2, 1.0, 9.0)))
        rho = 0.036 + 0.012 * noise.noise(Vector((along * 3.0, 0.5, 2.0)))
        low = TOP + 0.010
        z = low + 0.016 * smoothstep(-0.30, -0.02, dist) * (1 + noise.noise(Vector((u * 4, v * 3, 2.0)))) \
            + 0.010 * ridge(u * 3 + v, v * 4 - u, 3.0)
        if dist <= 0:
            pos, lift = Vector((u, v)), z
        elif dist < math.pi * rho:
            th = dist / rho
            pos = p0 + t * along + n * (rho * 1.25 * math.sin(th))
            lift = z + rho * (1 - math.cos(th))
        else:
            rest = dist - math.pi * rho
            ph = 2 * math.pi * rest / 0.33 + 1.5 * noise.noise(Vector((along * 2.2, rest * 1.5, 5.0))) + along * 2.4
            high = (0.5 + 0.5 * noise.noise(Vector((along * 2.6, rest * 2.4, 14.0))) + 0.25) * min(1.0, rest / 0.12) \
                * (1 - 0.8 * smoothstep(1.32, 1.55, v - FOOT))     # (the hem comes to rest on the blanket)
            wave = 0.5 - 0.5 * math.cos(ph)
            pos = p0 + t * along * (1 - 0.10 * min(1.0, rest / 0.4)) - n * (rest * 0.60 - 0.034 * high * math.sin(ph))
            lift = z + 2 * rho * (1 - 0.75 * smoothstep(0.0, 0.22, rest)) + 0.014 + 0.085 * high * wave ** 0.8 \
                + 0.012 * ridge(along * 5 + rest, rest * 2 - along, 21.0)
        x, y = pos.x, pos.y
        over = abs(x) - (HALF - EDGE)
        if over > 0:                                             # over the mattress's edge and down
            off = lift - TOP
            x2, z2 = over_mattress(math.copysign(HALF - EDGE + over, x), min(off, 0.03 + 0.3 * off), 0.3, 0.05)
            k = smoothstep(0.0, 0.05, over)
            lift = lift + (z2 - lift) * k
            fall = min(1.0, max(0.0, (over - 0.06) / 0.1))
            x = x2 + math.copysign(0.012 * fall * math.sin(y * 21 + 4 * noise.noise(Vector((y * 3, x, 6.0)))), x)
        x = max(-0.481, min(0.481, x))
        return Vector((x, max(y, -0.968), lift))
    for i in range(nu + 1):
        rows.append([lying.verts.new(thrown(0.045 + wide * (2 * i / nu - 1), FOOT + 0.012 + long * j / nv)) for j in range(nv + 1)])
    for i in range(nu):
        for j in range(nv):
            lying.faces.new((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1]))
    for _ in range(3):
        bmesh.ops.smooth_vert(lying, verts=lying.verts[:], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    lying.normal_update()
    if sum(f.normal.z for f in lying.faces if f.calc_center_median().y < -0.8) < 0:
        bmesh.ops.reverse_faces(lying, faces=lying.faces[:])
        lying.normal_update()
    # two cloths of one lying surface: the blanket its outer side, the sheet its inner side
    thin = thinned(lying.copy(), 1050)
    thin.normal_update()
    up = {v.index: v.normal.copy() for v in thin.verts}
    for name, sgn in (("AccentBlanket", 1), ("BodySheetTop", -1)):
        b = thin.copy()
        b.verts.ensure_lookup_table()
        for v in b.verts:
            v.co += up[v.index] * sgn * 0.0035
        edge = [e for e in b.edges if e.is_boundary]
        if sgn < 0:
            bmesh.ops.reverse_faces(b, faces=b.faces[:])
        else:                                                     # the hem: the blanket's edge turned round to the sheet
            res = bmesh.ops.extrude_edge_only(b, edges=edge)
            new = [x for x in res["geom"] if isinstance(x, bmesh.types.BMVert)]
            tree = {}
            for v in thin.verts:
                tree[tuple(round(c, 6) for c in (v.co + up[v.index] * 0.0035))] = v.co - up[v.index] * 0.0035
            for v in new:
                v.co = tree[tuple(round(c, 6) for c in v.co)]
        P[name] = b
        d = lying.copy()
        d.normal_update()
        mv = [(v, v.normal.copy()) for v in d.verts]
        for v, nn in mv:
            v.co += nn * sgn * 0.0043
        if sgn < 0:
            bmesh.ops.reverse_faces(d, faces=d.faces[:])
        extra.append(d)
    thin.free()
    lying.free()
    blanket, top = P.pop("AccentBlanket"), P.pop("BodySheetTop")
    # ---- the fitted sheet's creases: a thin skin over the mattress's head half, its rim under the sheet's face
    seed = 4.0

    def skin(x, y, k):
        """k 1 the creased face, 0 its underside."""
        w = min(1.0, (0.375 - abs(x)) / 0.05, (y + 0.36) / 0.07, (0.875 - y) / 0.05)
        w = max(0.0, w)
        c = 0.75 * ridge(x * 3.0 + 1.1 * y, y * 2.0 - 1.4 * x, seed) + 0.6 * ridge(x * 1.5 - 2.4 * y, y * 5.0 + x, seed + 3.3)
        c += 0.35 * ridge(x * 6.0, y * 3.0 + 2.0 * x, seed + 8.0)
        return Vector((x, y, TOP + (-0.002 + w * (0.0035 + 0.011 * c) if k else -0.004)))
    us, vs = steps(-0.375, 0.375, 0.015), steps(-0.36, 0.875, 0.015)
    sk, face = cloth_shell(us, vs, lambda x, y: skin(x, y, 1), lambda x, y: skin(x, y, 0))
    add(P, "BodySheet", thinned(on_bed(sk), 900))
    extra.append(on_bed(lifted(face)))
    # ---- the pillow, a head's hollow in it, askew
    pil = pillow_cloth(12.0)
    for v in pil.verts:
        if v.co.z > -0.03:
            v.co.z -= 0.066 * math.exp(-((v.co.x - 0.03) / 0.13) ** 2 - ((v.co.y + 0.02) / 0.10) ** 2) * min(1.0, (v.co.z + 0.03) / 0.05)
            v.co.z += 0.006 * ridge(v.co.x * 7 + 3 * v.co.y, v.co.y * 6, 2.0) * min(1.0, max(0.0, v.co.z) / 0.03)
    extra.append(lay_pillow(lifted(pil.copy()), 0.655, turn=17 * DEG, x=-0.045))
    add(P, "AccentPillow", lay_pillow(thinned(pil, 740), 0.655, turn=17 * DEG, x=-0.045))
    raw_part("AccentBlanket", blanket)
    # the sheet's two pieces in one part, the open one's facing kept
    skinned = P.pop("BodySheet")[0]
    me = bpy.data.meshes.new("_j")
    top.to_mesh(me)
    top.free()
    skinned.from_mesh(me)
    bpy.data.meshes.remove(me)
    raw_part("BodySheet", skinned)
    cloth_detail("ward_bedding_turned", extra)
    return mended(export("ward_bedding_turned", P, soft=tuple(P)))


def folded(w, d, layers, t, seed, sag=0.012):
    """A folded cloth in a pile, dense: `layers` soft folds t thick, each a fat round nose at its front and sides, no two
    quite the same size, the whole sinking toward its corners; about the origin, standing on z = 0."""
    outs = [(0.10, 0.45 * t), (0.25, 0.14 * t), (0.5, 0.0), (0.75, 0.14 * t), (0.93, 0.45 * t)]
    bm = bmesh.new()
    loops = []
    H = layers * t
    n = 5

    def at(x, y, z):
        far = min(1.0, max(abs(x) / (w / 2), abs(y) / (d / 2)))
        low = z / H * (sag * far ** 4 + 0.5 * sag * abs(x) / (w / 2) * abs(y) / (d / 2))
        return (x, y, z - low + 0.004 * z / H * noise.noise(Vector((x * 7, y * 7, seed))))
    for k in range(layers):
        dw, dd = (0.012 * noise.noise(Vector((k * 1.7 + seed, q, 0.3))) for q in (1.0, 9.0))
        dx, dy = (0.008 * noise.noise(Vector((k * 2.3 + seed, q, 4.1))) for q in (3.0, 7.0))
        for f, inset in outs:
            pts = rrect(w + dw - 2 * inset, d + dd - 2 * inset, 0.030 - inset * 0.5, n=n)
            ring = []
            for a, b in zip(pts, pts[1:] + pts[:1]):               # (points along the straight sides: they wave a little)
                run = math.hypot(b[0] - a[0], b[1] - a[1])
                m = max(1, int(run / 0.04))
                for j in range(m):
                    x, y = a[0] + (b[0] - a[0]) * j / m, a[1] + (b[1] - a[1]) * j / m
                    wob = 0.004 * noise.noise(Vector((x * 9, y * 9, k * 3.0 + seed)))
                    ring.append((x * (1 + wob / (w / 2)) + dx, y * (1 + wob / (d / 2)) + dy, (k + f) * t))
            loops.append(ring)
    size = max(len(r) for r in loops)
    even = []
    for ring in loops:                                           # the same count of points in every ring, by length
        L = [0.0]
        for a, b in zip(ring, ring[1:] + ring[:1]):
            L.append(L[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
        out, j = [], 0
        for q in range(size):
            s_ = L[-1] * q / size
            while L[j + 1] < s_:
                j += 1
            a, b = ring[j], ring[(j + 1) % len(ring)]
            f = (s_ - L[j]) / max(1e-9, L[j + 1] - L[j])
            out.append(bm.verts.new(at(a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f, a[2])))
        even.append(out)
    for lo, up in zip(even, even[1:]):
        for j in range(size):
            bm.faces.new((lo[j], lo[(j + 1) % size], up[(j + 1) % size], up[j]))
    bm.faces.new(list(reversed(even[0])))
    prev = even[-1]                                              # the top: rings drawing in to its middle, crowned
    mid = Vector((sum(v.co.x for v in prev) / size, sum(v.co.y for v in prev) / size, 0))
    rim = [v.co.copy() for v in prev]
    for f in (0.93, 0.84, 0.68, 0.45, 0.2):
        ring = []
        for c in rim:
            x, y = mid.x + (c.x - mid.x) * f, mid.y + (c.y - mid.y) * f
            ring.append(bm.verts.new(at(x, y, H + 0.0 * f)))
        for j in range(size):
            bm.faces.new((prev[j], prev[(j + 1) % size], ring[(j + 1) % size], ring[j]))
        prev = ring
    bm.faces.new(prev)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def model_ward_bedding_stripped():
    """The bed stripped: no sheet - the mattress in its wipe-clean cover (a slip that takes the white fitted sheet of
    hospital_bed inside it), a blanket and two sheets folded in a neat pile at the foot, the pillow without its case.
    Its flat place for a thing: x +-0.2, 0.4 m footwards of the middle."""
    P = parts("BodySheet", "AccentVinyl", "AccentBlanket", "AccentPillow")
    extra = []
    L, mid, e = HEAD - FOOT, (HEAD + FOOT) / 2, 0.0045
    vinyl = lying_block([(DECK - 0.002, 0.006), (DECK + 0.008, 0.0), (TOP - EDGE - 0.009, 0.0), (TOP - EDGE - 0.001, -0.004),
                         (TOP - EDGE + 0.007, 0.0), (TOP - 0.021 + e, 0.0075), (TOP - 0.007 + e, 0.022), (TOP - 0.0015 + e, 0.038), (TOP + e, 0.062)],
                        mid, L, grow=e, n=3)                      # (the ring standing out: the welt round its edge)
    cuts(vinyl, "Y", [HINGE + 0.03 * k for k in range(5)] + [-0.6, -0.2, 0.6])
    add(P, "AccentVinyl", on_bed(vinyl))
    zt = TOP + e
    for part, size, layers, thick, seed, x, y, z, turn, target in (
            ("AccentBlanket", (0.52, 0.33), 3, 0.030, 1.0, 0.0, -0.735, zt - 0.004, 1.5, 620),
            ("BodySheet", (0.43, 0.27), 3, 0.017, 5.0, -0.02, -0.735, zt + 0.075, -5, 560)):
        bm = folded(*size, layers, thick, seed)
        s.place(bm, rot=(0, 0, turn * DEG))
        s.place(bm, (x, y, z))
        extra.append(lifted(bm.copy()))
        add(P, part, thinned(bm, target))
    pil = pillow_cloth(5.0, up=0.11, slack=0.5)
    extra.append(lay_pillow(lifted(pil.copy()), 0.69, turn=-4 * DEG, sink=-0.0015))
    add(P, "AccentPillow", lay_pillow(thinned(pil, 900), 0.69, turn=-4 * DEG, sink=-0.0015))
    cloth_detail("ward_bedding_stripped", extra, waves=0.0012, wavy=("AccentVinyl",))
    return mended(export("ward_bedding_stripped", P, soft=tuple(P)))


# --------------------------------------------------------------------------- the bedside cabinet

def pull(x, z, yf, length):
    """A bent steel bar pull along X on the face y = yf."""
    out = yf - 0.026
    return bent([(x - length / 2, yf + 0.004, z), (x - length / 2, out, z), (x + length / 2, out, z),
                 (x + length / 2, yf + 0.004, z)], 0.013, 0.0068, n=2)


def model_bedside_locker():
    """Ward bedside cabinet 0.48 x 0.46, its top at 0.86. How it is made: a pale laminate carcass between two side panels
    with thick rounded ABS edges, on four 50 mm castors; a moulded top with a lip along its back and sides (things do not
    roll off) and a plain rounded front edge; one drawer, an open niche for the patient's things, a door under it (hinged
    at Blender +X), their fronts carrying a band of the hospital's colour, bent steel pulls, a dark gap round each.

    What reads at 3 m: the white tray of a top, the coloured drawer front over the dark niche, the castors' gap under it.
    The top is a climbing step: flat inside its lip (15 mm) at 0.86."""
    P = parts("Body", "TrimTop", "AccentEdge", "AccentCastor")
    W, yf, yb = 0.452, -0.198, 0.206                                # the carcass: its width, its front edge, its back
    z0, z1 = 0.092, 0.836
    zd0, zn0 = 0.652, 0.455                                         # the drawer's foot, the niche's floor
    t = 0.018
    for sx in (-1, 1):
        x = sx * (W / 2 - t / 2)
        add(P, "Body", s.rbox((t, yb - yf, z1 - z0), (x, (yf + yb) / 2, (z0 + z1) / 2), r=0.002, seg=1))
        # the ABS nosing on the side panels' front edge: a rounded post, thicker than the board
        add(P, "AccentEdge", s.rbox((0.026, 0.026, z1 - z0 + 0.004), (sx * (W / 2 - 0.0125), yf - 0.004, (z0 + z1) / 2 - 0.001),
                                    r=0.009, seg=2))
    xi = W / 2 - t + 0.004
    for z in (z0 + t / 2 + 0.002, zn0 - t / 2, zd0 - t / 2, z1 - t / 2 + 0.004):
        add(P, "Body", s.rbox((2 * xi, yb - yf - 0.012, t), (0, (yf + yb) / 2 - 0.004, z), r=0.002, seg=1))
    add(P, "Body", s.rbox((2 * xi, 0.012, z1 - z0 - 0.008), (0, yb - 0.009, (z0 + z1) / 2), r=0.002, seg=1))
    # ---- the top: a slab with a rounded front, the lip a rail round its back and sides
    TW, TF, TB, top = 0.48, -0.23, 0.226, 0.86
    add(P, "TrimTop", s.rbox((TW, TB - TF, 0.03), (0, (TF + TB) / 2, top - 0.015), r=0.012, seg=2))
    r = 0.011
    path = [(-TW / 2 + r, TF + 0.035, top - 0.004), (-TW / 2 + r, TF + 0.075, top + 0.004), (-TW / 2 + r, TB - r - 0.03, top + 0.004),
            (-TW / 2 + r + 0.009, TB - r - 0.009, top + 0.004), (-TW / 2 + r + 0.03, TB - r, top + 0.004)]
    path = path + [(-x, y, z) for x, y, z in reversed(path)]
    add(P, "TrimTop", s.tube(path, r, res=1, smooth=False))
    # ---- the drawer and the door: laminate fronts on their boxes, a band of the house's colour let into each
    gap = 0.005
    fw = W - 2 * 0.026 - 2 * gap + 0.002
    ft = 0.018
    yface = yf - 0.012                                              # the fronts' face
    dz0, dz1 = zd0 - t + gap, z1 - t - 0.002
    hz = (dz0 + dz1) / 2
    front = s.rbox((fw, ft, dz1 - dz0), (0, yface + ft / 2, hz), r=0.004, seg=1)
    s.inset_faces(front, s.facing((0, -1, 0), 0.01), thickness=0.012, depth=-0.003)
    P["BodyDrawer0"] = [front] + s.tray(-xi + 0.012, xi - 0.012, yface + ft - 0.003, yb - 0.03, zd0 + 0.008, 0.10)
    P["AccentHouseDrawer0"] = [s.rbox((fw - 0.03, 0.005, dz1 - dz0 - 0.03), (0, yface + 0.0035, hz), r=0.0015, seg=1)]
    P["AccentHandleDrawer0"] = [pull(0, hz + 0.012, yface + 0.0015, 0.15)]
    oz0, oz1 = z0 + gap, zn0 - gap + 0.0
    door = s.rbox((fw, ft, oz1 - oz0), (0, yface + ft / 2, (oz0 + oz1) / 2), r=0.004, seg=1)
    P["BodyDoorL1"] = [door]
    bz = oz1 - 0.062                                                # the door's band: under its top edge, the pull on it
    P["AccentHouseDoor1"] = [s.rbox((fw - 0.012, 0.005, 0.082), (0, yface + 0.001, bz), r=0.0015, seg=1)]
    P["AccentHandleDoor1"] = [pull(-0.09, bz, yface, 0.12)]
    # ---- castors: twin 50 mm wheels under a hood, a plate up into the bottom board
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 0.178, (yf + yb) / 2 + sy * 0.155
            wheel = s.rcyl(0.025, 0.04, (cx, cy + 0.01, 0.025), axis="X", seg=12, r=0.005, bevel_seg=1)
            s.groove(wheel, "X", cx, 0.005, 0.006)
            add(P, "AccentCastor", wheel, s.rbox((0.044, 0.042, 0.02), (cx, cy + 0.006, 0.05), r=0.007, seg=1),
                s.rcyl(0.009, 0.04, (cx, cy, 0.072), seg=8, r=0.0),
                s.rbox((0.05, 0.05, 0.006), (cx, cy, z0 + 0.001), r=0.0))
    extra = shapebake.rivets([(sx * (W / 2 + 0.0002), y, z) for sx in (-1, 1) for y in (-0.14, 0.15) for z in (0.13, 0.62)], "X", r=0.005, h=0.0008)
    centre_footprint(P, extra)
    shapebake.detail("bedside_locker", extra, waves=0.0002, wavy=("Body",))
    return mended(export("bedside_locker", P))


# --------------------------------------------------------------------------- the visitors' sofa

def model_ward_sofa():
    """Visitors' sofa bed of a ward 1.75 x 0.80, the seat at 0.44, the back to 0.82. How it is made: a slim pale deck and a
    back panel between two moulded arms, on bent steel sleds that leave the floor free for the mop; three seat pads and
    three back pads of firm foam in wipe-clean vinyl, a piped seam round each, the deep tuck of shadow between them; the
    back folds down (its two hinge covers at the arms).

    What reads at 5 m: a long low bar of the hospital's colour in three and three, thin arms, air under it."""
    P = parts("Body", "AccentHouseVinyl", "AccentSteel", "AccentGlide")
    W, D = 1.75, 0.80
    arm = 0.05
    inner = W - 2 * arm - 0.004
    pw = inner / 3
    # ---- the deck and the back panel
    add(P, "Body", s.rbox((W - 2 * arm + 0.01, 0.60, 0.035), (0, -0.075, 0.274), r=0.012, seg=1))
    tilt = -11 * DEG
    panel = s.rbox((W - 2 * arm + 0.008, 0.024, 0.50), (0, 0, 0.25), r=0.01, seg=1)
    s.place(panel, rot=(tilt, 0, 0))
    add(P, "Body", s.place(panel, (0, 0.283, 0.275)))
    # ---- the arms: a moulded panel, rounded, its rim standing proud of the web
    for sx in (-1, 1):
        corners = [(-0.385, 0.232), (0.36, 0.232), (0.385, 0.635), (-0.385, 0.60)]
        radii = [0.06, 0.06, 0.07, 0.09]
        o = [outline(corners, radii, d, 4) for d in (0.010, 0.003, 0.0, 0.0, 0.003, 0.010, 0.034, 0.039)]
        w = arm / 2
        rings = [(o[7], -w + 0.007), (o[6], -w), (o[1], -w), (o[2], -w + 0.004), (o[3], w - 0.004), (o[4], w), (o[6], w), (o[7], w - 0.007)]
        rings[1:3] = [(o[6], -w), (o[0], -w), (o[1], -w + 0.002), (o[2], -w + 0.009)]
        rings[-4:] = [(o[3], w - 0.009), (o[4], w - 0.002), (o[5], w), (o[6], w), (o[7], w - 0.007)]
        add(P, "Body", stacked(rings, "X", sx * (W / 2 - arm / 2)))
    # ---- the sleds: a bent tube loop under each end and a pair of cross tubes under the deck
    for x in (-0.795, 0.795):
        add(P, "AccentSteel", bent([(x, -0.315, 0.262), (x, -0.335, 0.0185), (x, 0.315, 0.0185), (x, 0.295, 0.262)], 0.07, 0.0165, n=3))
        for y in (-0.22, 0.2):
            add(P, "AccentGlide", s.rbox((0.04, 0.05, 0.012), (x, y, 0.006), r=0.0))
    for y in (-0.31, 0.22):
        add(P, "AccentSteel", s.rcyl(0.0155, 1.60, (0, y, 0.246), axis="X", seg=8, r=0.0))
    # ---- the pads

    def seat_shape(v):
        if v.z > 0:
            v.z += 0.012 * max(0.0, 1 - (v.x / (pw / 2)) ** 2) * max(0.0, 1 - (v.y / 0.29) ** 2)
            v.z -= 0.012 * max(0.0, (-v.y - 0.17) / 0.12) ** 2
        return v

    def back_shape(v):
        if v.y < 0:
            k = max(0.0, 1 - (v.x / (pw / 2)) ** 2) * max(0.0, 1 - (v.z / 0.2) ** 2)
            v.y -= 0.014 * k
        return v
    def pad(size, axis, seam, grid, shape):
        """A foam pad: a rolled block with a piping cord standing out of the seam round its sitting face."""
        bm = s.groove(s.rbox(size, (0, 0, 0), r=0.032, seg=2), axis, seam, 0.0065, -0.0055)
        for i, count in enumerate(grid):
            cuts(bm, "XYZ"[i], [size[i] * (k / (count + 1) - 0.5) for k in range(1, count + 1)])
        for v in bm.verts:
            v.co = shape(v.co.copy())
        bm.normal_update()
        return bm
    for k in range(3):
        x = (k - 1) * pw
        seat = pad((pw - 0.005, 0.60, 0.145), "Z", 0.036, (2, 3, 0), seat_shape)
        add(P, "AccentHouseVinyl", s.place(seat, (x, -0.095, 0.3575)))
        back = pad((pw - 0.005, 0.12, 0.40), "Y", -0.024, (2, 0, 2), back_shape)
        s.place(back, (0, 0, 0.0), rot=(tilt, 0, 0))
        add(P, "AccentHouseVinyl", s.place(back, (x, 0.268, 0.614)))
    # the bed's hinge covers on the back panel's lower corners
    for sx in (-1, 1):
        add(P, "AccentGlide", s.rcyl(0.024, 0.05, (sx * (W / 2 - arm - 0.02), 0.312, 0.30), axis="X", seg=10, r=0.005, bevel_seg=1))
    shapebake.detail("ward_sofa", [], waves=0.0012, wavy=("AccentHouseVinyl",))
    return mended(export("ward_sofa", P, soft=("AccentHouseVinyl",)))


MODELS = {
    "hospital_bed": model_hospital_bed,
    "ward_bedding_made": model_ward_bedding_made,
    "ward_bedding_turned": model_ward_bedding_turned,
    "ward_bedding_stripped": model_ward_bedding_stripped,
    "bedside_locker": model_bedside_locker,
    "ward_sofa": model_ward_sofa,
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
