"""The crew room's specialist rig (Docs/BunkerCamp.md §4.1): a wall rig of tool stations on a scaffold frame, one bay per
class, the rig growing by one bay per building level (screwdriver → keyboard → radio → tablet).

The modules stand side by side along X against the wall (the wall at +Y). Every bay is 0.9 m wide and its origin is on
the floor at the bay's centre, so the builder puts bay n at x = n * 0.9 (the bare frame of level 0 stands where bay 1
will). The frame is real scaffold: 48.3 mm galvanised tube, base plates, couplers at every joint; the front uprights
at y = -0.30, the back ones at y = +0.27, the top ledgers at 2.05 m, the uprights 2.15 m tall; with its base plates the
rig is about 0.72 m deep (y -0.375 .. +0.345).

The upright rule: **a bay carries only its right-hand (+X) pair of uprights** and ledgers that run from its left edge
(x = -0.45, ending inside the neighbour's upright) to its right one; `bunker_rig_bench` (the first bay) carries both
pairs. `bunker_rig_bare` carries both pairs too (it is replaced by the bench).

Run:  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_crew.py -- <root> [names]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_parts as bp  # noqa: E402
import shapes as s  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

R = 0.45            # half a bay
Y0, Y1 = -0.30, 0.27  # the front and back upright lines
TOP = 2.05          # the top ledgers
UP_H = 2.15         # the uprights' height
T = bp.TUBE
PI = math.pi


# --------------------------------------------------------------------------- cheap versions of the shared parts
# (the shared ones are built for close-ups: a coupler 304 tris, a base plate 248, a rivet 112, a console keyboard 5.7k;
# a bay has dozens of them, so these spend a third of that on the same silhouette)

def rb(size, loc=(0, 0, 0), r=0.015, seg=1, **kw):
    """shapes.rbox with one bevel segment by default (two only where a big radius catches the light)."""
    return s.rbox(size, loc, r=r, seg=seg, **kw)


def cyl(radius, depth, loc=(0, 0, 0), axis="Z", seg=12, r=0.004, bevel_seg=1, **kw):
    """shapes.rcyl with a single chamfer by default."""
    return s.rcyl(radius, depth, loc, axis=axis, seg=seg, r=r, bevel_seg=bevel_seg, **kw)


def coupler(x, y, z, axis="Z"):
    """A scaffold coupler round a joint: the clamp sleeve and its bolt toward -Y."""
    return [cyl(T + 0.011, 0.07, (x, y, z), axis=axis, seg=8, r=0.004, bevel_seg=1),
            cyl(0.009, 0.04, (x, y - T - 0.018, z), axis="Y", seg=6, r=0.0, bevel_seg=1)]


def base_plate(x, y):
    return [rb((0.15, 0.15, 0.008), (x, y, 0.004), r=0.003, seg=1), cyl(0.032, 0.05, (x, y, 0.03), seg=8, r=0.003)]


def rivets(points, r=0.006, axis="-Y"):
    return [cyl(r, r * 0.9, p, axis=axis, seg=6, r=0.0) for p in points]     # a bevel on a rivet is invisible at 3 m


angle = bp.angle_iron   # one closed L mesh (the shared one is fixed: no z-fighting legs)


def pip(k, loc, r=0.007, axis="-Y"):
    """The AI's amber status lamp in a graphite bezel (cheap)."""
    k.add("Graphite", cyl(r * 1.6, 0.01, loc, axis=axis, seg=10, r=0.002, bevel_seg=1))
    off = {"-Y": (0, -0.006, 0), "Z": (0, 0, 0.006)}.get(axis, (0, 0, 0))
    k.add("Amber", s.place(s.ball(r, seg=8, scale=(1, 1, 0.6)), Vector(loc) + Vector(off), s._axis_rot(axis)))


def console_keys(k, loc, rows=4, cols=13):
    """A console keyboard: the graphite wedge and plain key caps (the shared one bevels every key: 5.7k tris)."""
    x, y, z = loc
    k.add("Graphite", rb((0.44, 0.17, 0.03), (x, y, z + 0.016), r=0.008, rot=(0.06, 0, 0), taper=(1, 0.9)))
    for r_ in range(rows):
        for c in range(cols):
            k.add("Composite", rb((0.026, 0.024, 0.012), (x - 0.19 + c * 0.032, y - 0.05 + r_ * 0.032, z + 0.033 + r_ * 0.002), r=0.0))
    k.add("Composite", rb((0.2, 0.024, 0.012), (x - 0.02, y - 0.082, z + 0.031), r=0.0))


def crt(k, loc, w=0.4, lit=True):
    """A pre-war CRT (the shared shape) with three vents instead of five and lighter bevels."""
    x, y, z = loc
    h = w * 0.82
    k.add("Composite", rb((w, w * 0.32, h), (x, y, z + h / 2 + 0.03), r=w * 0.06, seg=2))
    k.add("Composite", s.loft([(0, w * 0.4, h * 0.42, 6), (w * 0.5, w * 0.3, h * 0.3, 5)], seg=16, axis="Y",
                              loc=(x, y + w * 0.14, z + h / 2 + 0.03)))
    k.add("Graphite", rb((w * 0.86, 0.02, h * 0.78), (x, y - w * 0.16, z + h / 2 + 0.03), r=w * 0.05, seg=1))
    k.add("Screen" if lit else "Glass", rb((w * 0.76, 0.02, h * 0.64), (x - w * 0.02, y - w * 0.165, z + h / 2 + 0.04), r=w * 0.06, seg=2))
    k.add("Graphite", rb((w * 0.5, w * 0.36, 0.03), (x, y + 0.02, z + 0.015), r=0.01, seg=1))
    for i in range(3):
        k.add("Dark", rb((w * 0.22, 0.004, 0.006), (x, y + w * 0.62, z + h * 0.38 + i * 0.03), r=0.0))


def pegboard(k, x0, x1, y, z0, z1, pitch=0.14):
    """A pegboard on battens: the hardboard sheet and a sparse grid of dark holes (the rest for a baked map)."""
    k.add("Plywood", bp.sheet((x1 - x0, 0.006, z1 - z0), ((x0 + x1) / 2, y, (z0 + z1) / 2)))
    nx, nz = int((x1 - x0) / pitch), int((z1 - z0) / pitch)
    k.add("Dark", [rb((0.008, 0.003, 0.008), (x0 + (i + 0.5) * (x1 - x0) / nx, y - 0.0025, z0 + (j + 0.5) * (z1 - z0) / nz), r=0.0)
                   for i in range(nx) for j in range(nz)])


# --------------------------------------------------------------------------- the frame

def frame(k, xs, ledgers=(TOP,), back=(), sides=(), brace_left=False, joint="coupler", section="tube", seed=0):
    """The bay's frame: uprights at each x of `xs` (front and back), ledgers front and back at `ledgers` and along the back
    only at `back`, each from x = -R to +R; transoms (front to back) over the top ledgers at every upright, side rails at
    `sides`. brace_left: a diagonal brace on the left side face.
    The team built it from what they found, so the bays differ: section "tube" is scaffold tube, "square" 50 mm square
    tube welded (the ledgers then too); joint "coupler" is real scaffold couplers, "wire" binding wire wrapped round the
    crossing, "weld" a welded gusset. Nothing is quite true: the uprights lean a few mm, the ledgers' ends sit a few mm
    off level (by `seed`)."""
    import random
    rnd = random.Random(seed)
    sq = section == "square"
    mat = "Rust" if sq else "Galv"

    def bar(a, b_, r=T):
        if sq:
            a, b_ = Vector(a), Vector(b_)
            d = b_ - a
            q = Vector((0, 0, 1)).rotation_difference(d.normalized())
            bm = rb((0.05, 0.05, d.length), (0, 0, 0), r=0.004)
            bm.transform(q.to_matrix().to_4x4())
            bm.transform(Matrix.Translation((a + b_) / 2))
            return bm
        return bp.rod(a, b_, r, 10)

    top = {}
    for x in xs:
        for y in (Y0, Y1):
            lx, ly = rnd.uniform(-0.006, 0.006), rnd.uniform(-0.004, 0.004)
            top[(x, y)] = (lx, ly)
            k.add(mat, bar((x, y, 0.01), (x + lx, y + ly, UP_H)))
            if sq:
                k.add("Metal", rb((0.14, 0.14, 0.008), (x, y, 0.004), r=0.003), rb((0.06, 0.06, 0.006), (x + lx, y + ly, UP_H + 0.002), r=0.002))
            else:
                k.add("Galv", base_plate(x, y))
                k.add("Dark", cyl(T + 0.002, 0.015, (x + lx, y + ly, UP_H - 0.005), seg=10, r=0.0))

    def lean(x, y, z):
        lx, ly = top.get((x, y), (0.0, 0.0))
        return x + lx * z / UP_H, y + ly * z / UP_H

    def joint_at(x, y, z, along="X"):
        x, y = lean(x, y, z)
        if joint == "coupler" and not sq:
            k.add("Metal", coupler(x, y, z))
        elif joint == "wire" and not sq:
            k.add("Metal", cyl(T + 0.003, 0.014, (x, y, z + 0.035), seg=8, r=0.0), cyl(T + 0.003, 0.014, (x, y, z - 0.035), seg=8, r=0.0),
                  cyl(T + 0.003, 0.012, (x - 0.05 if x > 0 else x + 0.05, y, z), axis=along, seg=8, r=0.0))
        else:
            k.add("Metal", rb((0.07, 0.006, 0.07), (x - 0.03 if x > 0 else x + 0.03, y - 0.028, z - 0.03), r=0.0, rot=(0, PI / 4, 0)))

    for z in ledgers:
        for y in (Y0, Y1):
            k.add(mat, bar((-R, y, z + rnd.uniform(-0.006, 0.006)), (R, y, z + rnd.uniform(-0.006, 0.006))))
    for z in back:
        k.add(mat, bar((-R, Y1, z + rnd.uniform(-0.006, 0.006)), (R, Y1, z + rnd.uniform(-0.006, 0.006))))
    for x in xs:
        for z in ledgers:
            x0, _ = lean(x, Y0, z)
            k.add(mat, bar((x0, Y0 - 0.06, z + (0.05 if sq else 0.048)), (x0, Y1 + 0.06, z + (0.05 if sq else 0.048))))
            for y in (Y0, Y1):
                joint_at(x, y, z)
        for z in back:
            joint_at(x, Y1, z)
        for z in sides:
            k.add(mat, bar((x, Y0 - 0.05, z), (x, Y1 + 0.05, z)))
    if brace_left:      # a timber plank screwed across the left side, coach bolts through it round the uprights
        x = -R - T - 0.016
        a_, b_ = Vector((x, Y0 + 0.01, 0.1)), Vector((x, Y1 - 0.01, 1.97))
        d = b_ - a_
        k.add("Wood", s.place(rb((0.032, 0.095, d.length + 0.08), (0, 0, 0), r=0.004), tuple((a_ + b_) / 2),
                              (-math.atan2(d.y, d.z), 0, 0)))
        for y, z in ((Y0, 0.16), (Y1, 1.92)):
            k.add("Metal", cyl(0.016, 0.006, (x - 0.019, y, z), axis="X", seg=6, r=0.0),
                  bp.rod((x - 0.016, y + 0.03, z), (-R + T + 0.01, y + 0.03, z), 0.004, 5),
                  bp.rod((x - 0.016, y - 0.03, z), (-R + T + 0.01, y - 0.03, z), 0.004, 5),
                  rb((0.012, 0.075, 0.02), (-R + T + 0.012, y, z), r=0.0))


def top_deck(k, n=3, sq=False):
    """Scaffold boards laid across the top ledgers (front to back), steel bands on their ends: the bay's top shelf."""
    zb = TOP + (0.025 if sq else T) + 0.018
    w = 0.225
    xs = [(-(n - 1) / 2 + i) * (w + 0.012) for i in range(n)]
    for i, x in enumerate(xs):
        k.add("Wood", rb((w, 0.66, 0.036), (x, (Y0 + Y1) / 2 + 0.01 * (i - 1), zb), r=0.005, rot=(0, 0, 0.015 * (i - 1))))
        for y in ((Y0 + Y1) / 2 - 0.32, (Y0 + Y1) / 2 + 0.32):
            k.add("Galv", rb((w + 0.006, 0.03, 0.042), (x, y + 0.01 * (i - 1), zb), r=0.0, rot=(0, 0, 0.015 * (i - 1))))
    return zb + 0.018


def back_strap_x(k, z0, z1):
    """Two flat steel straps crossed on the back of the bay, wired to the back uprights' line."""
    for sgn in (-1, 1):
        a, b_ = Vector((-R + 0.03, Y1 + T + 0.004, z0)), Vector((R - 0.03, Y1 + T + 0.004, z1))
        if sgn < 0:
            a.z, b_.z = z1, z0
        d = b_ - a
        k.add("Metal", s.place(rb((d.length, 0.004, 0.035), (0, 0, 0), r=0.0), tuple((a + b_) / 2), (0, -math.atan2(d.z, d.x), 0)))
    k.add("Metal", cyl(0.012, 0.01, (0.0, Y1 + T + 0.006, (z0 + z1) / 2), axis="Y", seg=6, r=0.0))


def cloth(k, w, h, loc, yaw=0.0, seed=0, folds=0.03, name="Canvas"):
    """A hanging sheet (a tarp, a blanket) w wide and h tall, its top edge at `loc`, facing -Y before `yaw`: vertical
    folds that deepen toward the hem, an uneven hem, 6 mm thick (a real solid, no back faces open)."""
    import random
    rnd = random.Random(seed)
    nx, nz = 10, 6
    bm = bmesh.new()
    rows = []
    ph = [rnd.random() * 6.28 for _ in range(3)]
    for j in range(nz + 1):
        f = j / nz                                    # 0 at the top, 1 at the hem
        row = []
        for i in range(nx + 1):
            x = -w / 2 + w * i / nx
            y = folds * (0.3 + f) * (math.sin(x * 19 + ph[0]) + 0.5 * math.sin(x * 7 + ph[1]))
            z = -h * f + (0.05 * (1 + math.sin(x * 9 + ph[2])) * f ** 3 if j == nz else 0.0)
            row.append(bm.verts.new((x, y, z)))
        rows.append(row)
    for j in range(nz):
        for i in range(nx):
            bm.faces.new((rows[j][i], rows[j + 1][i], rows[j + 1][i + 1], rows[j][i + 1]))
    bm.normal_update()                                # solidify offsets along the normals: they must exist
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.006)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    k.add(name, s.place(bm, loc, (0, 0, yaw)))


def jacket(k, x, y, z_top, yaw=0.0):
    """A work jacket hung by its collar over a tube: the body a soft tapered box, the hood folded down behind the
    collar, two sleeves hanging at its sides. Its collar top at z_top; it faces -Y before `yaw`."""
    parts = [s.smooth(s.rbox((0.42, 0.09, 0.62), (0, 0, -0.33), r=0.03, seg=1, taper=(0.85, 0.8)), 1),
             s.rbox((0.2, 0.08, 0.07), (0, 0.0, -0.03), r=0.03, seg=1),                  # the collar round the tube
             s.rbox((0.26, 0.05, 0.16), (0, 0.065, -0.1), r=0.025, seg=1)]                # the hood behind
    for sx in (-1, 1):
        parts.append(s.loft([(0.0, 0.055, 0.05, 2.5), (0.3, 0.05, 0.045, 2.5), (0.56, 0.045, 0.04, 2.5)], seg=8, axis="-Z",
                            loc=(sx * 0.22, 0.0, -0.06)))
    for bm in parts:
        k.add("Fabric", s.place(bm, (x, y, z_top), (0, 0, yaw)))


def cable_reel(k, x, y, yaw=0.0):
    """A cable drum standing on its rims: two plywood discs, a core wound full with black cable, the free end trailing."""
    rr, wd = 0.22, 0.26
    zc = rr - 0.003                                    # a rim vertex sunk into the floor a little
    for sx in (-1, 1):
        k.add("Plywood", s.place(cyl(rr, 0.022, (sx * wd / 2, 0, 0), axis="X", seg=12, r=0.0), (x, y, zc), (0, 0, yaw)))
    k.add("Rubber", s.place(cyl(0.16, wd - 0.024, (0, 0, 0), axis="X", seg=12, r=0.01), (x, y, zc), (0, 0, yaw)))
    c, sn = math.cos(yaw), math.sin(yaw)
    k.add("Rubber", cable([(x - 0.05 * c, y - 0.05 * sn - 0.15, rr - 0.06), (x - 0.1 * c, y - 0.3, 0.05), (x + 0.1, y - 0.45, 0.008)], 0.008))


def toolbox(k, x, y, z, yaw=0.0):
    """A painted steel cantilever toolbox with its handle."""
    k.add("Enamel", s.place(rb((0.46, 0.2, 0.17), (0, 0, 0.085), r=0.012), (x, y, z), (0, 0, yaw)))
    k.add("Metal", s.place(rb((0.47, 0.205, 0.012), (0, 0, 0.13), r=0.0), (x, y, z), (0, 0, yaw)))
    k.add("Metal", s.place(bp.rod((-0.12, 0, 0.17), (-0.12, 0, 0.21), 0.006, 6), (x, y, z), (0, 0, yaw)),
          s.place(bp.rod((0.12, 0, 0.17), (0.12, 0, 0.21), 0.006, 6), (x, y, z), (0, 0, yaw)),
          s.place(bp.rod((-0.125, 0, 0.21), (0.125, 0, 0.21), 0.008, 6), (x, y, z), (0, 0, yaw)))


def cable_drop(k, x, y, z_top, z_bot, n=3, seed=0):
    """A bundle of cables dropping from a ledger in sagging loops, taped together where they hang off the tube."""
    for i in range(n):
        dx = (i - (n - 1) / 2) * 0.016
        run_cable(k, [(x + dx, y, z_top), (x + dx + 0.05, y - 0.02, z_top - 0.25), (x + dx - 0.04 * (i % 2), y - 0.04, (z_top + z_bot) / 2),
                      (x + dx + 0.02, y - 0.02, z_bot)], 0.007 - 0.001 * (i % 2))
    k.add("Tape", cyl(0.028, 0.04, (x, y, z_top - 0.05), seg=8, r=0.0))


def board_back(k, z0, z1, name="Plywood"):
    """A plywood sheet screwed to the back of the bay between z0 and z1 (behind the back uprights)."""
    k.add(name, bp.sheet((0.88, 0.016, z1 - z0), (0.0, Y1 + T + 0.01, (z0 + z1) / 2)))
    k.add("Metal", rivets([(sx * 0.4, Y1 + T + 0.0005, z) for sx in (-1, 1) for z in (z0 + 0.05, z1 - 0.05)], 0.008))


def tube_clamp(k, x, y, z, axis="Z", name="Metal"):
    """A band clamp round a tube (zip tie / hose clamp) at a point on a tube of the frame."""
    k.add(name, cyl(T + 0.004, 0.01, (x, y, z), axis=axis, seg=10, r=0.002, bevel_seg=1))


def angle_bench(k, x0, x1, yc, d, h, top, top_t=0.026, lip=False):
    """A bench of angle iron (legs, rails, a low shelf) with a top of `top` material; lip: a thin sheet top whose
    front edge is folded down (a rusty sheet), riveted to the rail."""
    for x in (x0 + 0.03, x1 - 0.03):
        for yy in (yc - d / 2 + 0.03, yc + d / 2 - 0.03):
            k.add("Metal", angle((x, yy, 0.0), (x, yy, h - 0.03), 0.04))
            k.add("Dark", rb((0.05, 0.05, 0.012), (x, yy, 0.006), r=0.003, seg=1))
    for z in (h - 0.05, 0.2):
        for yy in (yc - d / 2 + 0.03, yc + d / 2 - 0.03):
            k.add("Metal", angle((x0 + 0.01, yy, z), (x1 - 0.01, yy, z), 0.035))
    k.add("Plywood", rb((x1 - x0 - 0.04, d - 0.06, 0.018), ((x0 + x1) / 2, yc, 0.22), r=0.003))
    w = x1 - x0 + 0.04
    if lip:
        k.add(top, rb((w, d + 0.02, top_t), ((x0 + x1) / 2, yc, h - top_t / 2), r=0.002))
        k.add(top, rb((w, top_t, 0.05), ((x0 + x1) / 2, yc - d / 2 - 0.01 + top_t / 2, h - 0.024), r=0.002))
        k.add("Metal", rivets([(x0 + 0.04 + i * (w - 0.08) / 5, yc - d / 2 - 0.011, h - 0.03) for i in range(6)], 0.006))
    else:
        k.add(top, rb((w, d + 0.03, top_t), ((x0 + x1) / 2, yc, h - top_t / 2), r=0.004, seg=2))


def cable(pts, r=0.006):
    """A sagging cable through points: six sides, three steps per span (the shared one is twice as dense)."""
    return s.tube(pts, r, res=1, smooth=True, segments_per=3)


def run_cable(k, pts, r=0.006, ties_at=(), name="Rubber"):
    """A cable along points; black zip ties at the given points."""
    k.add(name, cable(pts, r))
    for p in ties_at:
        k.add("Dark", cyl(r + 0.004, 0.007, p, axis="Z", seg=8, r=0.0015))


def ai_node(k, x, y, z):
    """A pre-war sealed module the AI talks through, zip-tied to the inside of a front upright: an off-white shell with
    big radii, a graphite face with the amber pip, a short ribbon cable."""
    k.add("Composite", rb((0.075, 0.06, 0.11), (x, y, z), r=0.016, seg=3))
    k.add("Graphite", rb((0.06, 0.01, 0.085), (x, y - 0.029, z), r=0.008, seg=2))
    pip(k, (x, y - 0.035, z + 0.02), 0.007)
    for dz in (-0.035, 0.035):
        k.add("Dark", rb((0.12, 0.072, 0.008), (x + 0.03, y, z + dz), r=0.003))


def question_note(k, x, y, z):
    """A paper note taped to the front of a round tube (at x, y = the tube's front), a big hand-drawn "?" on it."""
    py = y - T - 0.0005
    k.add("Paper", rb((0.15, 0.003, 0.2), (x, py, z), r=0.001, rot=(0, 0.04, 0)))
    pts = [(-0.035, 0.035), (-0.03, 0.06), (0.0, 0.072), (0.03, 0.06), (0.033, 0.035), (0.01, 0.015), (0.0, -0.005), (0.0, -0.02)]
    k.add("Dark", s.tube([(x + px, py - 0.0025, z + pz) for px, pz in pts], 0.0045, res=1, smooth=True, segments_per=4))
    k.add("Dark", cyl(0.007, 0.003, (x, py - 0.002, z - 0.05), axis="Y", seg=10, r=0.001))
    for dz in (0.088, -0.088):
        k.add("Tape", rb((0.07, 0.004, 0.035), (x, py - 0.0005, z + dz), r=0.001, rot=(0, 0.04, 0)))


# --------------------------------------------------------------------------- the tools on the pegboard

def screwdriver(k, x, y, z_rack, length=0.16, handle="Rubber"):
    """A screwdriver standing in a rack: shaft below the rack's top (z_rack), handle above."""
    k.add("Metal", bp.rod((x, y, z_rack - length), (x, y, z_rack + 0.01), 0.0035, 6))
    k.add(handle, s.lathe([(0.006, 0.0), (0.012, 0.008), (0.014, 0.03), (0.013, 0.08), (0.011, 0.095), (0.0, 0.1)], seg=6,
                          loc=(x, y, z_rack + 0.005)))


def pliers(k, x, y, z):
    """Pliers hung jaws-up on a hook: two dipped handles spreading down, the jaws and the pivot (at z)."""
    for side in (-1, 1):
        k.add("Metal", rb((0.012, 0.008, 0.06), (x + side * 0.004, y, z + 0.03), r=0.003, rot=(0, -side * 0.12, 0)))
        k.add("Rubber", rb((0.014, 0.012, 0.13), (x + side * 0.022, y, z - 0.07), r=0.005, rot=(0, -side * 0.22, 0)))
    k.add("Metal", cyl(0.012, 0.016, (x, y, z), axis="Y", seg=10, r=0.002))


def wrench(k, x, y, z_top, length):
    """A combination spanner hung by its ring end: a flat bar, an open jaw at the bottom."""
    k.add("Metal", rb((0.016, 0.006, length), (x, y, z_top - length / 2), r=0.0025))
    k.add("Metal", cyl(length * 0.12, 0.009, (x, y, z_top - 0.005), axis="Y", seg=8, r=0.002))
    k.add("Metal", rb((length * 0.2, 0.008, length * 0.12), (x, y, z_top - length + 0.01), r=0.003))


def hook(k, x, y_face, z, out=0.05):
    """A pegboard hook: out of the board toward -Y, its tip bent up."""
    k.add("Metal", bp.rod((x, y_face + 0.004, z), (x, y_face - out, z), 0.0025, 6))
    k.add("Metal", bp.rod((x, y_face - out, z - 0.002), (x, y_face - out - 0.006, z + 0.02), 0.0025, 6))


def soldering_station(k, x, y, z):
    """A soldering iron in its coil stand: a cast foot, a sponge tray, the open coil (a few turns), the iron, its cord."""
    k.add("Metal", rb((0.12, 0.09, 0.02), (x, y, z + 0.01), r=0.005))
    k.add("Fabric", rb((0.05, 0.04, 0.012), (x - 0.03, y + 0.02, z + 0.024), r=0.004))
    a = Vector((x + 0.02, y, z + 0.02))
    d = Vector((0.0, -0.75, 0.66)).normalized()
    side = Vector((1, 0, 0))
    up = d.cross(side).normalized()
    pts = []
    for i in range(19):
        t = i / 18
        ang = t * 3 * 2 * PI
        r_ = 0.016 + 0.004 * t
        p = a + d * (0.002 + 0.108 * t) + side * (math.cos(ang) * r_) + up * (math.sin(ang) * r_)
        pts.append(tuple(p))
    k.add("Metal", s.tube(pts, 0.0022, res=0, smooth=False))
    k.add("Metal", bp.rod(tuple(a), tuple(a + d * 0.03), 0.006, 8))
    b = a + d * 0.06
    k.add("Metal", bp.rod(tuple(b), tuple(b + d * 0.1), 0.004, 6))
    k.add("Rubber", s.place(s.lathe([(0.0, 0.0), (0.009, 0.005), (0.013, 0.02), (0.012, 0.11), (0.006, 0.13)], seg=10),
                            tuple(b + d * 0.09), (math.atan2(-d.y, d.z), 0, 0)))
    tip = b + d * 0.23
    k.add("Rubber", cable([tuple(tip), (x + 0.04, y - 0.18, z + 0.05), (x + 0.09, y - 0.05, z + 0.006), (x + 0.12, y + 0.12, z + 0.006)], 0.0035))


def vice(k, x, y_front, z):
    """A bench vice at the front edge: the cast body bolted down, the fixed and the sliding jaw with steel jaw plates,
    the screw and its T-bar sticking out in front."""
    yb = y_front + 0.09
    k.add("Enamel", rb((0.14, 0.16, 0.04), (x, yb + 0.02, z + 0.02), r=0.01))           # the base
    k.add("Enamel", rb((0.11, 0.07, 0.1), (x, yb + 0.06, z + 0.08), r=0.015))           # the fixed jaw
    k.add("Enamel", rb((0.11, 0.06, 0.09), (x, y_front - 0.03, z + 0.085), r=0.015))    # the sliding jaw
    k.add("Enamel", rb((0.05, 0.16, 0.04), (x, y_front + 0.04, z + 0.055), r=0.008))         # its slide bar into the base
    k.add("Metal", rb((0.12, 0.012, 0.035), (x, yb + 0.023, z + 0.12), r=0.002))
    k.add("Metal", rb((0.12, 0.012, 0.035), (x, y_front + 0.002, z + 0.115), r=0.002))
    k.add("Metal", bp.rod((x, y_front - 0.06, z + 0.07), (x, y_front - 0.12, z + 0.07), 0.009, 10))
    k.add("Metal", bp.rod((x - 0.09, y_front - 0.115, z + 0.07), (x + 0.09, y_front - 0.115, z + 0.07), 0.005, 8))
    for sx in (-0.09, 0.09):
        k.add("Metal", cyl(0.009, 0.014, (x + sx, y_front - 0.115, z + 0.07), axis="X", seg=8, r=0.003))


def work_headlamp(k, x, y, z, tilt=0.7):
    """A car headlamp hung from the top front ledger as the bench's work light: a clamp round the ledger, a stem, a
    U-bracket with pivot bolts, the chrome bowl tilted down toward the bench, the ribbed lens (lit), its cable."""
    rot = (PI / 2 + tilt, 0, 0)
    c = (x, y, z)
    k.add("Metal", s.place(s.lathe([(0.0, -0.075), (0.05, -0.066), (0.083, -0.03), (0.094, -0.005)], seg=10), c, rot))
    k.add("Metal", s.place(cyl(0.1, 0.014, (0, 0, -0.002), seg=10, r=0.004), c, rot))
    k.add("Glow", s.place(s.lathe([(0.0, 0.0), (0.088, 0.0), (0.086, 0.008), (0.05, 0.014), (0.0, 0.016)], seg=10), c, rot))
    k.add("Dark", s.place(rb((0.035, 0.05, 0.04), (0, 0, -0.085), r=0.006), c, rot))   # the bulb socket behind
    for sx in (-1, 1):
        k.add("Metal", rb((0.008, 0.03, 0.1), (x + sx * 0.105, y + 0.005, z + 0.04), r=0.003))
        k.add("Metal", cyl(0.012, 0.012, (x + sx * 0.1, y, z), axis="X", seg=6, r=0.002))
    k.add("Metal", rb((0.22, 0.03, 0.01), (x, y + 0.005, z + 0.09), r=0.003))
    k.add("Metal", bp.rod((x, y + 0.005, z + 0.09), (x, Y0, TOP - T - 0.005), 0.008, 8))
    k.add("Metal", cyl(T + 0.01, 0.06, (x, Y0, TOP), axis="X", seg=12, r=0.004))


def parts_bins(k, x0, y, z, n=4, w=0.1):
    """A row of small open parts bins (pre-war off-white trays, the front sloped) with bits in them."""
    d, h, th = 0.11, 0.065, 0.006
    for i in range(n):
        xa = x0 + i * (w + 0.004) + w / 2
        k.add("Composite", rb((w, d, th), (xa, y, z + th / 2), r=0.0),
              rb((w, th, h), (xa, y + d / 2 - th / 2, z + h / 2), r=0.0),
              [rb((th, d, h), (xa + sx * (w / 2 - th / 2), y, z + h / 2), r=0.0) for sx in (-1, 1)],
              rb((w - 0.002, th, 0.05), (xa, y - d / 2 + 0.004, z + 0.024), r=0.0, rot=(-0.3, 0, 0)))
        k.add("Metal" if i % 2 else "Copper", rb((w - 0.03, 0.06, 0.025), (xa, y + 0.005, z + 0.02), r=0.008))


# --------------------------------------------------------------------------- the models

def bunker_rig_bare():
    """Level 0: the rig is not built yet. Two scaffold frames (the front and back uprights at x = ±0.45) joined by the
    top ledgers, base plates, couplers; a heap of scaffold tubes, a few loose couplers and two scaffold boards on the
    floor under and in front of the frame, a tarp thrown half over the heap; a paper note with a big "?" taped to the
    left front upright. Reads from 3-5 m: an empty frame, a lumpy tarp, the white note — "something will be built here"."""
    k = bp.Kit()
    frame(k, [-R, R], ledgers=(TOP,), joint="wire", seed=1)
    # the heap: tubes lying across the frame's front, in two layers, one leaning on the frame
    for i, (y, x0, x1) in enumerate(((-0.25, -0.62, 0.78), (-0.204, -0.55, 0.85), (-0.158, -0.7, 0.62), (-0.112, -0.5, 0.74),
                                     (-0.066, -0.6, 0.7))):
        k.add("Galv", bp.rod((x0, y, T), (x1, y, T), T, 10))
    for y, x0, x1 in ((-0.227, -0.45, 0.6), (-0.181, -0.58, 0.72), (-0.135, -0.4, 0.55)):
        k.add("Galv", bp.rod((x0, y, 3 * T - 0.006), (x1, y, 3 * T - 0.006), T, 10))
    k.add("Galv", bp.rod((0.62, -0.1, 0.06), (0.36, Y1 - 0.05, 1.68), T, 10))     # one stood up against the back ledger
    for p, a in (((-0.72, -0.36, T + 0.008), "X"), ((0.9, -0.3, T + 0.008), "Y"), ((-0.52, -0.16, 4 * T + 0.004), "X")):
        k.add("Metal", cyl(T + 0.011, 0.07, p, axis=a, seg=10, r=0.004))
        k.add("Metal", cyl(0.01, 0.06, (p[0], p[1], p[2] + 0.02), seg=6, r=0.002))
    # scaffold boards: one flat on the floor behind the heap, one leaning on the right uprights
    k.add("Wood", rb((1.2, 0.225, 0.038), (0.05, 0.08, 0.019), r=0.006, seg=2))
    for sx in (-0.585, 0.585):
        k.add("Galv", rb((0.03, 0.232, 0.044), (0.05 + sx, 0.08, 0.021), r=0.004))
    k.add("Wood", rb((0.225, 0.038, 1.6), (R + 0.16, Y0 + 0.03, 0.81), r=0.006, seg=2, rot=(0.0, -0.1, 0)))
    # the tarp half over the heap
    bp.tarp(k, (1.05, 0.46, 0.3), (0.22, -0.14, 0.003), seed=5)
    bp.tarp(k, (0.4, 0.3, 0.16), (-0.3, -0.12, 0.003), seed=9)
    question_note(k, -R, Y0, 1.45)
    # what the team brought for it: a cable drum, a toolbox, a jacket hung on the left transom, a stack of boxes
    cable_reel(k, 0.05, -0.62, 0.1)
    toolbox(k, -0.42, -0.55, -0.003, -0.2)
    jacket(k, -R, (Y0 + Y1) / 2, TOP + 0.048 + T, PI / 2)
    k.add("Box", rb((0.4, 0.34, 0.3), (-0.12, 0.14, 0.038 + 0.15), r=0.006, rot=(0, 0, 0.05)))
    k.add("Box", rb((0.32, 0.3, 0.24), (-0.1, 0.14, 0.338 + 0.12), r=0.006, rot=(0, 0, -0.1)))
    k.export("bunker_rig_bare")


def bunker_rig_bench():
    """Bay 1, the screwdriver class: a full scaffold bay (both upright pairs, a diagonal brace on the left side) with a
    18 mm plywood back bolted on behind the back ledgers; an angle-iron workbench with a 25 mm plywood top and a low
    shelf (a painted steel toolbox on it); a cast bench vice at the front left; a pegboard on battens over the plywood
    with a screwdriver rack, pliers, spanners and a hammer on hooks; a soldering iron in its coil stand; a row of
    off-white parts bins; a car headlamp clamped to the top ledger as the work light; the AI's sealed module with its
    amber pip zip-tied to the right upright, the lamp's cable run down to it. Reads from 3-5 m: the plywood back with
    the dark tool silhouettes, the bright headlamp under the top ledger, the vice at the bench edge."""
    k = bp.Kit()
    frame(k, [-R, R], ledgers=(TOP,), back=(0.95,), sides=(0.15,), brace_left=True, joint="coupler", seed=2)
    zt = top_deck(k, 3)
    k.add("Box", rb((0.34, 0.3, 0.2), (-0.16, 0.0, zt + 0.1), r=0.006, rot=(0, 0, 0.06)))     # spares up on the boards
    k.add("Plywood", bp.sheet((0.86, 0.018, 1.12), (0.0, 0.30, 1.47)))
    k.add("Metal", [cyl(0.01, 0.008, (x, 0.289, z), axis="Y", seg=6, r=0.0) for x in (-0.38, 0.38) for z in (0.95, 2.0)])
    angle_bench(k, -0.41, 0.41, -0.02, 0.48, 0.9, "Plywood")
    # the pegboard on two battens
    for x in (-0.39, 0.17):
        k.add("Wood", rb((0.04, 0.022, 0.86), (x, 0.282, 1.45), r=0.003))
    pegboard(k, -0.41, 0.2, 0.272, 1.02, 1.88)
    # a schematic pinned to the plywood beside the pegboard
    k.add("Paper", rb((0.17, 0.002, 0.24), (0.31, 0.2905, 1.38), r=0.0008, rot=(0, -0.05, 0)))
    k.add("Paper", rb((0.15, 0.002, 0.2), (0.32, 0.2895, 1.66), r=0.0008, rot=(0, 0.06, 0)))
    k.add("Metal", rivets([(0.25, 0.288, 1.49), (0.37, 0.288, 1.48), (0.27, 0.287, 1.75), (0.38, 0.287, 1.74)], 0.005))
    yf = 0.269
    # the screwdriver rack
    k.add("Wood", rb((0.27, 0.06, 0.026), (-0.23, yf - 0.028, 1.6), r=0.004))
    for i in range(5):
        screwdriver(k, -0.33 + i * 0.05, yf - 0.03, 1.613, 0.12 + 0.02 * (i % 3), "Rubber" if i % 2 else "Composite")
    # pliers, spanners, a hammer
    for x in (0.0,):
        hook(k, x, yf, 1.75)
        pliers(k, x, yf - 0.035, 1.75)
    for i, L in enumerate((0.18, 0.24)):
        x = -0.34 + i * 0.06
        hook(k, x, yf, 1.32)
        wrench(k, x, yf - 0.035, 1.33, L)
    hook(k, 0.08, yf, 1.42)
    k.add("Metal", rb((0.15, 0.03, 0.03), (0.08, yf - 0.035, 1.44), r=0.008))
    k.add("Wood", s.place(s.loft([(0.0, 0.014, 0.01, 3), (0.28, 0.012, 0.009, 3)], seg=10), (0.15, yf - 0.035, 1.17)))
    # the bench top
    vice(k, -0.27, -0.27, 0.9)
    soldering_station(k, 0.24, -0.08, 0.9)
    parts_bins(k, -0.06, 0.16, 0.9)
    k.add("Enamel", rb((0.46, 0.2, 0.17), (-0.08, -0.02, 0.229 + 0.085), r=0.012, seg=2))   # the toolbox
    k.add("Metal", rb((0.47, 0.205, 0.012), (-0.08, -0.02, 0.36), r=0.004))
    k.add("Metal", bp.rod((-0.2, -0.02, 0.4), (0.04, -0.02, 0.4), 0.007, 8))
    for x in (-0.2, 0.04):
        k.add("Metal", bp.rod((x, -0.02, 0.36), (x, -0.02, 0.4), 0.006, 8))
    # the light and the AI
    work_headlamp(k, 0.0, Y0 + 0.03, 1.86)
    ai_node(k, R - 0.062, Y0, 1.25)
    run_cable(k, [(0.12, Y0 + 0.0, TOP - 0.03), (0.3, Y0 - 0.005, TOP - 0.035), (R - 0.03, Y0 - 0.03, TOP - 0.06),
                  (R - 0.035, Y0 - 0.032, 1.6), (R - 0.05, Y0 - 0.03, 1.31)], 0.006,
              ties_at=[(R - 0.035, Y0 - 0.032, 1.6), (R - 0.03, Y0 - 0.03, TOP - 0.06)])
    run_cable(k, [(R - 0.07, Y0 + 0.01, 1.19), (R - 0.05, Y0 + 0.0, 0.9), (R - 0.04, Y0 - 0.02, 0.4), (R - 0.03, Y0 + 0.05, 0.01)], 0.007)
    k.export("bunker_rig_bench")


def bunker_rig_keyboard():
    """Bay 2, the keyboard class: the bay (its right uprights, the top ledgers and a second pair at 1.45 m carrying
    three scaffold boards as a high shelf) with a bench topped by a 4 mm rusty steel sheet, its front edge folded down
    and riveted; a pre-war CRT and console keyboard on it; on the boards above a beige scrap PC tower, a box of disks
    and a second dead monitor; cables from the tower hang in loops along the shelf front and run zip-tied down the
    right upright; a clamp lamp clipped to the shelf; a pre-war power module with the AI's pip under the bench. The car
    seat is its own model (bunker_rig_seat). Reads from 3-5 m: the amber screen under a filled high shelf, cable loops."""
    k = bp.Kit()
    frame(k, [R], ledgers=(TOP,), back=(0.95,), joint="wire", seed=3)
    # the shelf's bearers: two angle irons bolted across at 1.45 with U-bolts round the uprights
    for y in (Y0, Y1):
        k.add("Metal", angle((-R, y + 0.0, 1.45 + T), (R, y, 1.45 + T), 0.05, 0.005, flip=PI / 2 if y < 0 else 0.0))
        tube_clamp(k, R, y, 1.45 + T + 0.03)
    yb = Y1 + 2 * T - 0.004
    k.add("Galv", bp.rod((R, yb, 0.1), (-R + 0.05, yb, 0.95 + 0.02), T, 10))       # a diagonal brace behind, up to the back ledger
    k.add("Metal", cyl(T + 0.003, 0.014, (-R + 0.08, (Y1 + yb) / 2, 0.95), axis="X", seg=8, r=0.0))   # wired on
    angle_bench(k, -0.41, 0.41, -0.02, 0.48, 0.9, "Rust", top_t=0.005, lip=True)
    board_back(k, 0.92, 1.44)
    zt = top_deck(k, 2)
    k.add("Box", rb((0.4, 0.34, 0.26), (-0.1, 0.0, zt + 0.13), r=0.006, rot=(0, 0, 0.07)))
    k.add("Composite", rb((0.3, 0.3, 0.2), (-0.08, 0.0, zt + 0.36), r=0.02, rot=(0, 0, -0.05)))   # a dead monitor on it
    cable_drop(k, -0.3, Y0, TOP, 1.5, n=2)
    crt(k, (0.04, -0.01, 0.9), w=0.42)
    console_keys(k, (0.0, -0.2, 0.9))
    # the high shelf: three scaffold boards across the 1.45 ledgers, steel bands on their ends
    zb = 1.45 + T + 0.017
    for i in range(3):
        x = -0.24 + i * 0.235
        k.add("Wood", rb((0.225, 0.64, 0.036), (x, (Y0 + Y1) / 2, zb), r=0.005))
        for y in ((Y0 + Y1) / 2 - 0.31, (Y0 + Y1) / 2 + 0.31):
            k.add("Galv", rb((0.232, 0.03, 0.042), (x, y, zb), r=0.0))
    z0 = zb + 0.018
    # the scrap PC tower: a beige steel case, a darker front with drive bays and a button
    k.add("Enamel", rb((0.19, 0.42, 0.4), (-0.2, 0.02, z0 + 0.2), r=0.01))
    k.add("Composite", rb((0.19, 0.03, 0.4), (-0.2, -0.2, z0 + 0.2), r=0.012))
    for j in range(3):
        k.add("Dark", rb((0.15, 0.012, 0.038), (-0.2, -0.216, z0 + 0.34 - j * 0.045), r=0.003))
    k.add("Dark", rb((0.1, 0.012, 0.02), (-0.2, -0.216, z0 + 0.2), r=0.003))
    pip(k, (-0.15, -0.218, z0 + 0.08), 0.006)
    # a box of disks and a dead small monitor face down
    k.add("Box", rb((0.2, 0.18, 0.12), (0.06, 0.0, z0 + 0.06), r=0.006))
    k.add("Composite", rb((0.25, 0.26, 0.18), (0.29, 0.03, z0 + 0.09), r=0.02, rot=(0, 0, 0.15)))
    k.add("Glass", rb((0.2, 0.01, 0.13), (0.3, -0.1, z0 + 0.09), r=0.01, rot=(0, 0, 0.15)))
    # cables: loops along the front of the shelf, down to the CRT and down the right upright
    yl = Y0 - 0.01
    run_cable(k, [(-0.2, 0.02, z0 + 0.03), (-0.25, Y0 + 0.04, zb - 0.01), (-0.28, yl, 1.36), (-0.12, yl, 1.29), (0.0, yl, 1.4),
                  (0.12, yl, 1.33), (0.25, yl, 1.41), (R - 0.04, yl - 0.02, 1.43)], 0.0065)
    run_cable(k, [(-0.15, 0.2, z0 + 0.02), (-0.1, 0.24, 1.3), (0.02, 0.24, 1.1), (0.04, 0.2, 0.93)], 0.006)
    for dx, r_ in ((-0.012, 0.0065), (0.01, 0.0055)):
        run_cable(k, [(R - 0.04 + dx, yl - 0.02, 1.43), (R - 0.04 + dx, Y0 - 0.03, 1.2), (R - 0.045 + dx, Y0 - 0.03, 0.6),
                      (R - 0.05 + dx, Y0 - 0.01, 0.01)], r_)
    for z in (1.2, 0.5):
        k.add("Dark", cyl(0.032, 0.008, (R - 0.04, Y0 - 0.03, z), seg=10, r=0.002))
        tube_clamp(k, R, Y0, z, name="Dark")
    # a clamp lamp on the front ledger, over the screen
    bp.clamp_lamp(k, (-0.3, Y0, 1.45 - T - 0.02), (-0.15, Y0 + 0.08, 1.38))
    # the AI's power module under the bench
    k.add("Composite", rb((0.3, 0.3, 0.14), (0.15, 0.0, 0.229 + 0.07), r=0.03, seg=3))
    k.add("Graphite", rb((0.24, 0.01, 0.07), (0.15, -0.15, 0.3), r=0.008))
    pip(k, (0.24, -0.156, 0.3), 0.007)
    k.add("Screen", rb((0.1, 0.006, 0.03), (0.09, -0.155, 0.3), r=0.004))
    k.export("bunker_rig_keyboard")


def bunker_rig_seat():
    """The keyboard station's chair as a bay of the rig: the same scaffold — an upright pair on each side with base
    plates, top ledgers, transoms and three boards on top, joints in real couplers — and low ledgers front and back at
    0.2 m with two tubes coupled across them, on which a car seat (cloth, side bolsters, a headrest on two posts, a tear
    in the cushion taped over, the recline lever) sits bolted through its slide rails to a welded frame of 40 mm square
    tube. The seat faces -Y out of the bay; it stands opposite the keyboard bay, turned to face it (0.75 m of floor
    between their fronts). Origin at the floor under the bay's centre. ~1.0 × 0.75 × 2.2 m."""
    k = bp.Kit()
    frame(k, [-R, R], ledgers=(TOP,), sides=(0.95,), joint="coupler", seed=6)
    top_deck(k, 3)
    zl = 0.2
    for y in (Y0, Y1):
        k.add("Galv", bp.rod((-R, y, zl), (R, y, zl), T, 10))
        for x in (-R, R):
            k.add("Metal", coupler(x, y, zl))
    zc = zl + 2 * T - 0.004
    for x in (-0.17, 0.17):
        k.add("Galv", bp.rod((x, Y0 - 0.05, zc), (x, Y1 + 0.05, zc), T, 10))
        for y in (Y0, Y1):
            k.add("Metal", cyl(T + 0.004, 0.016, (x, y, zc), axis="Y", seg=8, r=0.0),
                  cyl(T + 0.004, 0.016, (x + 0.04, y, zl), axis="X", seg=8, r=0.0))      # wire ties round the crossing
    seat = bp.Kit()
    _car_seat(seat)
    m = Matrix.Translation((0, -0.08, zc + T - 0.265 - 0.002))
    for name, bms in seat.parts.items():
        for b_ in bms:
            b_.transform(m)
        k.add(name, bms)
    # the operator's things: a jacket on the right side rail, boxes up on the boards, a cable bundle from the top
    jacket(k, R, (Y0 + Y1) / 2 + 0.02, 0.95 + T, PI / 2)
    zt = TOP + T + 0.036
    k.add("Box", rb((0.42, 0.36, 0.24), (-0.18, 0.0, zt + 0.12), r=0.006, rot=(0, 0, 0.06)))
    k.add("Box", rb((0.3, 0.3, 0.18), (0.2, 0.02, zt + 0.09), r=0.006, rot=(0, 0, -0.12)))
    k.add("Box", rb((0.26, 0.26, 0.14), (-0.16, 0.0, zt + 0.31), r=0.006, rot=(0, 0, -0.08)))
    cable_drop(k, -R + 0.05, Y0, TOP, 0.6)
    k.export("bunker_rig_seat")


def _car_seat(k):
    """The car seat on its welded base, at the origin facing -Y (see bunker_rig_seat)."""
    f = "Fabric"
    k.add(f, s.loft([(0.0, 0.245, 0.235, 4), (0.06, 0.26, 0.25, 4), (0.11, 0.25, 0.24, 3.5), (0.13, 0.22, 0.22, 3)], seg=28,
                    loc=(0, -0.02, 0.37)))
    for sx in (-1, 1):
        k.add(f, s.loft([(0.0, 0.045, 0.2, 3), (0.06, 0.05, 0.2, 3), (0.09, 0.035, 0.17, 2.5)], seg=14,
                        loc=(sx * 0.215, -0.03, 0.43)))
    back = s.loft([(0.0, 0.245, 0.07, 4), (0.3, 0.255, 0.08, 4), (0.55, 0.22, 0.07, 3.5), (0.6, 0.2, 0.06, 3)], seg=28)
    k.add(f, s.place(back, (0, 0.24, 0.47), (-0.28, 0, 0)))
    for sx in (-1, 1):
        bol = s.loft([(0.0, 0.04, 0.09, 3), (0.35, 0.045, 0.1, 3), (0.5, 0.03, 0.08, 2.5)], seg=14)
        k.add(f, s.place(bol, (sx * 0.22, 0.22, 0.5), (-0.28, 0, 0)))
    k.add(f, s.place(rb((0.26, 0.09, 0.17), (0, 0, 0), r=0.04, seg=3), (0, 0.43, 1.2), (-0.28, 0, 0)))
    for sx in (-0.07, 0.07):
        k.add("Metal", bp.rod((sx, 0.42, 1.03), (sx, 0.445, 1.13), 0.006, 8))
    # the seat's shell, its slide rails and the recline lever
    k.add("Graphite", rb((0.46, 0.46, 0.06), (0, 0.0, 0.36), r=0.02, seg=2))
    for sx in (-0.17, 0.17):
        k.add("Metal", rb((0.04, 0.52, 0.03), (sx, 0.0, 0.32), r=0.006))
    k.add("Graphite", rb((0.03, 0.12, 0.1), (0.245, 0.17, 0.42), r=0.01))
    k.add("Graphite", rb((0.015, 0.13, 0.02), (0.265, 0.07, 0.4), r=0.006, rot=(0.15, 0, 0)))
    k.add("Tape", rb((0.16, 0.1, 0.004), (0.06, -0.08, 0.5), r=0.0015, rot=(0.0, 0, 0.4)))
    k.add("Tape", rb((0.15, 0.003, 0.05), (-0.05, 0.258, 0.83), r=0.0015, rot=(-0.28, 0.0, 0.3)))
    # the welded base: a square-tube frame (it sits on the bay's cross tubes)
    sq = 0.04
    for y in (-0.2, 0.2):
        k.add("Metal", rb((0.42, sq, sq), (0, y, 0.285), r=0.004))
    for x in (-0.17, 0.17):
        k.add("Metal", rb((sq, 0.44, sq), (x, 0, 0.285), r=0.004))


def valve(k, x, y, z, h=0.07, r=0.017):
    """A radio valve standing in its socket: a glass envelope and its glowing top."""
    k.add("Dark", cyl(r + 0.004, 0.012, (x, y, z + 0.006), seg=8, r=0.0))
    k.add("Glass", s.lathe([(r * 0.9, 0.0), (r, 0.01), (r, h * 0.75), (r * 0.75, h * 0.95), (0.0, h)], seg=8, loc=(x, y, z + 0.008)))
    k.add("Amber", s.ball(r * 0.72, (x, y, z + h * 0.82), seg=6, scale=(1, 1, 0.7)))


def headphones(k, x, y, z):
    """A pair of headphones hung on a hook: the steel band arc, two cups with pads, the cord dangling."""
    pts = [(x + 0.085 * math.cos(a), y, z - 0.085 * math.sin(a) + 0.0) for a in [PI * (1 + i / 6) for i in range(7)]]
    k.add("Metal", s.tube(pts, 0.005, res=1, smooth=True, segments_per=2))
    for sx in (-1, 1):
        cx = x + sx * 0.088
        k.add("Graphite", cyl(0.04, 0.035, (cx, y, z - 0.03), axis="X", seg=10, r=0.006))
        k.add("Fabric", cyl(0.035, 0.012, (cx - sx * 0.022, y, z - 0.03), axis="X", seg=10, r=0.0))
    k.add("Rubber", cable([(x + 0.1, y, z - 0.05), (x + 0.12, y - 0.02, z - 0.3), (x + 0.07, y - 0.03, z - 0.42), (x + 0.0, y - 0.01, z - 0.36)], 0.003))


def bunker_rig_radio():
    """Bay 3, the radio class: the bay with a plywood desk; a wooden-cased valve receiver-transmitter (0.56 × 0.3 × 0.3 m,
    its top cover gone so the valves stand open on the chassis, their tops glowing amber) with a black bakelite front,
    a wide lit dial, a meter and big knobs; a desk microphone, a morse key, a logbook; a pre-war sealed decoder module
    beside it with an amber strip; headphones hung on the right upright; under the desk a car battery feeding it. A mast
    tube rises behind the back ledger, coupled to it, to 2.9 m, the feed cable taped down it, a wire dipole across its
    top with egg insulators. Reads from 3-5 m: the mast and dipole above the frame, the amber dial and valve glow."""
    k = bp.Kit()
    frame(k, [R], ledgers=(TOP,), back=(1.0,), joint="wire", seed=4)
    back_strap_x(k, 0.25, 0.95)
    zt = top_deck(k, 2)
    cloth(k, 0.6, 1.0, (R + T + 0.01, (Y0 + Y1) / 2, TOP + 0.048 + T), yaw=PI / 2, seed=3)     # a tarp hung down the right side
    k.add("Canvas", rb((0.04, 0.62, 0.05), (R + T - 0.004, (Y0 + Y1) / 2, TOP + 0.048 + T), r=0.02))   # its fold over the transom
    k.add("Box", rb((0.28, 0.3, 0.3), (0.18, 0.0, 0.229 + 0.15), r=0.006, rot=(0, 0, 0.08)))
    k.add("Wood", rb((0.2, 0.26, 0.14), (0.12, -0.03, zt + 0.07), r=0.006))                     # a spare valve box
    angle_bench(k, -0.41, 0.41, -0.02, 0.48, 0.9, "Plywood")
    z = 0.9
    # the radio: a wooden case open on top, the bakelite front panel, the chassis with valves
    x0, yc, w, d, h = -0.1, 0.06, 0.6, 0.32, 0.34
    k.add("Wood", rb((w, d, 0.02), (x0, yc, z + 0.01), r=0.005))
    for sx in (-1, 1):
        k.add("Wood", rb((0.022, d, h), (x0 + sx * (w / 2 - 0.011), yc, z + h / 2), r=0.006))
    k.add("Wood", rb((w - 0.03, 0.02, h - 0.03), (x0, yc + d / 2 - 0.01, z + h / 2 - 0.01), r=0.004))
    k.add("Graphite", rb((w - 0.034, 0.022, h - 0.03), (x0, yc - d / 2 + 0.012, z + h / 2 - 0.01), r=0.006))
    yf = yc - d / 2
    k.add("Amber", rb((0.34, 0.006, 0.075), (x0 + 0.03, yf - 0.001, z + 0.2), r=0.006))
    k.add("Metal", rb((0.36, 0.008, 0.09), (x0 + 0.03, yf + 0.002, z + 0.2), r=0.006))
    k.add("Enamel", cyl(0.032, 0.008, (x0 - 0.2, yf - 0.002, z + 0.2), axis="Y", seg=10, r=0.0))
    k.add("Glass", cyl(0.028, 0.006, (x0 - 0.2, yf - 0.006, z + 0.2), axis="Y", seg=10, r=0.0))
    for i, (kx, kr) in enumerate(((-0.19, 0.022), (-0.06, 0.03), (0.08, 0.022), (0.19, 0.028))):
        k.add("Graphite", s.lathe([(kr, 0.0), (kr, 0.01), (kr * 0.85, 0.028), (0.0, 0.03)], seg=8, axis="-Y",
                                  loc=(x0 + kx, yf - 0.002, z + 0.08)))
    k.add("Metal", rb((w - 0.06, d - 0.06, 0.01), (x0, yc + 0.01, z + 0.25), r=0.002))      # the chassis deck
    for i in range(4):
        valve(k, x0 - 0.16 + i * 0.09, yc + 0.06 - (i % 2) * 0.05, z + 0.255, 0.075 + 0.015 * (i % 3), 0.016)
    k.add("Metal", rb((0.08, 0.07, 0.07), (x0 + 0.21, yc + 0.06, z + 0.29), r=0.006))      # the transformer
    k.add("Metal", cyl(0.022, 0.07, (x0 + 0.21, yc - 0.04, z + 0.29), seg=8, r=0.0))
    # the microphone, the morse key, the logbook
    mx, my = -0.33, -0.16
    k.add("Graphite", cyl(0.055, 0.02, (mx, my, z + 0.01), seg=10, r=0.004))
    k.add("Metal", bp.rod((mx, my, z + 0.02), (mx, my + 0.01, z + 0.2), 0.006, 8))
    k.add("Metal", s.place(s.lathe([(0.0, -0.04), (0.028, -0.03), (0.032, 0.0), (0.028, 0.03), (0.0, 0.04)], seg=10), (mx, my + 0.0, z + 0.22), (0.4, 0, 0)))
    k.add("Metal", rb((0.1, 0.06, 0.012), (0.3, -0.17, z + 0.006), r=0.003))
    k.add("Metal", rb((0.09, 0.012, 0.008), (0.3, -0.18, z + 0.02), r=0.002, rot=(0, 0.06, 0)))
    k.add("Graphite", cyl(0.012, 0.008, (0.26, -0.18, z + 0.026), seg=8, r=0.0))
    k.add("Paper", rb((0.15, 0.17, 0.012), (0.07, -0.19, z + 0.006), r=0.002, rot=(0, 0, 0.2)))
    # the decoder: a pre-war sealed module with an amber strip, a ribbon cable to the radio
    k.add("Wood", rb((0.2, 0.2, 0.24), (0.3, 0.1, z + 0.12), r=0.008))            # the speaker cabinet
    k.add("Fabric", rb((0.16, 0.01, 0.17), (0.3, -0.002, z + 0.13), r=0.01))
    k.add("Composite", rb((0.17, 0.2, 0.1), (0.3, 0.1, z + 0.29), r=0.025, seg=2))       # the decoder on it
    k.add("Screen", rb((0.1, 0.006, 0.025), (0.3, -0.002, z + 0.3), r=0.004))
    pip(k, (0.35, -0.002, z + 0.27), 0.006)
    run_cable(k, [(0.24, 0.14, z + 0.31), (0.2, 0.15, z + 0.33), (0.16, 0.12, z + 0.3)], 0.005)
    # headphones on a hook at the right front upright
    k.add("Metal", bp.rod((R, Y0, 1.55), (R - 0.07, Y0, 1.55), 0.005, 8))
    k.add("Metal", bp.rod((R - 0.07, Y0, 1.55), (R - 0.075, Y0, 1.58), 0.005, 8))
    tube_clamp(k, R, Y0, 1.55)
    headphones(k, R - 0.07, Y0, 1.6)
    # the car battery under the desk, its leads up to the radio
    k.add("Dark", rb((0.24, 0.17, 0.19), (-0.2, 0.0, 0.229 + 0.095), r=0.008))
    k.add("Rubber", rb((0.25, 0.18, 0.02), (-0.2, 0.0, 0.229 + 0.18), r=0.006))
    for sx in (-0.08, 0.08):
        k.add("Copper", cyl(0.01, 0.025, (-0.2 + sx, -0.05, 0.229 + 0.2), seg=6, r=0.0))
    run_cable(k, [(-0.28, -0.05, 0.229 + 0.21), (-0.32, 0.12, 0.5), (-0.3, 0.2, 0.85), (-0.25, 0.22, z + 0.05)], 0.006)
    # the mast behind the back ledger, coupled to it, the feed taped down it, a wire dipole on top
    mx, my = 0.3, Y1 + 2 * T + 0.002
    k.add("Galv", bp.rod((mx, my, 0.01), (mx, my, 2.92), 0.022, 8), base_plate(mx, my))
    k.add("Copper", cyl(0.04, 0.22, (mx, my, 2.5), seg=10, r=0.006))                      # the loading coil
    k.add("Enamel", [cyl(0.046, 0.025, (mx, my, zz), seg=8, r=0.004) for zz in (2.385, 2.615)])
    for zc in (1.0, TOP):
        k.add("Metal", rb((0.07, 0.1, 0.07), (mx, (Y1 + my) / 2, zc), r=0.01))
    k.add("Enamel", cyl(0.03, 0.08, (mx, my, 2.9), seg=8, r=0.006))
    k.add("Enamel", rb((0.12, 0.03, 0.03), (mx, my, 2.95), r=0.01))
    for sx in (-1, 1):
        end = (mx + sx * 0.75, my, 2.88)
        k.add("Copper", cable([(mx + sx * 0.06, my, 2.95), (mx + sx * 0.4, my, 2.9), end], 0.004))
        k.add("Enamel", s.ball(0.022, end, seg=8, scale=(1.6, 1, 1)))
    feed = [(mx - 0.02, my - 0.025, 2.86), (mx - 0.022, my - 0.025, 2.0), (mx - 0.022, my - 0.025, 1.3), (mx - 0.05, my - 0.04, z + 0.33),
            (x0 + 0.1, yc + d / 2 + 0.03, z + 0.22)]
    run_cable(k, feed, 0.006)
    for zt in (2.2, 1.7, 1.3):
        k.add("Tape", cyl(0.028, 0.03, (mx - 0.008, my - 0.01, zt), seg=8, r=0.0))
    k.export("bunker_rig_radio")


def tablet(k, x, y, z, tilt):
    """A pre-war tablet standing in a cradle slot, leaning back: a graphite shell, the lit screen in its bezel."""
    rot = (-tilt, 0, 0)
    k.add("Graphite", s.place(rb((0.15, 0.013, 0.22), (0, 0, 0.11), r=0.01, seg=2), (x, y, z), rot))
    k.add("Screen", s.place(rb((0.128, 0.004, 0.185), (0, -0.0065, 0.115), r=0.006), (x, y, z), rot))


def bunker_rig_dock():
    """Bay 4, the tablet class: the bay with a bench topped by galvanised sheet; on it a welded angle-iron rack leaning
    back, holding a pre-war charging cradle (graphite body, off-white end caps, four slots each with an amber charge
    lamp) with four tablets standing in it, their screens lit; a small status CRT on the rack's top shelf; the cradle's
    cables bundled down to two car batteries and a pre-war charger module on the low shelf. Reads from 3-5 m: the row of
    four glowing tablets at chest height under the little CRT on its rack."""
    k = bp.Kit()
    frame(k, [R], ledgers=(TOP,), back=(0.95,), section="square", joint="weld", seed=5)
    angle_bench(k, -0.41, 0.41, -0.02, 0.48, 0.9, "Galv", top_t=0.004, lip=True)
    zt = top_deck(k, 3, sq=True)
    for i, (x, h) in enumerate(((-0.25, 0.22), (0.05, 0.3), (0.3, 0.18))):
        k.add("Box", rb((0.26, 0.4, h), (x, 0.0, zt + h / 2), r=0.006, rot=(0, 0, 0.04 * (i - 1))))
    cable_drop(k, 0.38, Y0, TOP, 0.95, n=3)
    z = 0.9
    tilt = 0.26
    # the rack: two angle uprights from the bench top leaning back, cross bars, a shelf on top, braces to the bench
    yb = 0.12
    top_z = 1.78
    lean = (top_z - z) * math.tan(tilt)
    for sx in (-0.33, 0.33):
        k.add("Metal", angle((sx, yb - 0.02, z - 0.01), (sx, yb + lean, top_z), 0.04))
        k.add("Metal", angle((sx + 0.006, -0.2, z - 0.005), (sx + 0.006, yb + 0.25 * lean, z + 0.25 * (top_z - z)), 0.035))
        k.add("Metal", rb((0.07, 0.07, 0.006), (sx, yb - 0.02, z + 0.003), r=0.002))
    for f in (0.12, 0.55, 1.0):
        zz = z + f * (top_z - z) - 0.02
        k.add("Metal", angle((-0.35, yb + f * lean - 0.006, zz), (0.35, yb + f * lean - 0.006, zz), 0.04, flip=PI / 2))
    k.add("Galv", rb((0.7, 0.24, 0.004), (0.0, yb + lean - 0.06, top_z + 0.002), r=0.001))
    k.add("Metal", angle((-0.35, yb + lean - 0.18, top_z - 0.015), (0.35, yb + lean - 0.18, top_z - 0.015), 0.03))
    # the cradle on the lower cross bar
    cz = z + 0.12 * (top_z - z) + 0.01
    cy = yb + 0.12 * lean - 0.04
    k.add("Graphite", s.place(rb((0.6, 0.12, 0.07), (0, 0, 0.035), r=0.025, seg=3), (0, cy, cz), (-tilt, 0, 0)))
    for sx in (-1, 1):
        k.add("Composite", s.place(rb((0.05, 0.13, 0.09), (0, 0, 0.04), r=0.022, seg=3), (sx * 0.31, cy, cz), (-tilt, 0, 0)))
    for i in range(4):
        x = -0.21 + i * 0.14
        tablet(k, x, cy + 0.005, cz + 0.05, tilt)
        k.add("Amber", s.place(rb((0.02, 0.006, 0.008), (0, -0.062, 0.03), r=0.002), (x, cy, cz), (-tilt, 0, 0)))
    # the status CRT on the top shelf
    crt(k, (0.0, yb + lean - 0.1, top_z + 0.004), w=0.26)
    # cables: the bundle from the cradle down the rack's right upright to the low shelf
    run_cable(k, [(0.25, cy + 0.07, cz + 0.02), (0.3, cy + 0.12, cz - 0.04), (0.34, 0.17, 0.86), (0.36, 0.2, 0.5), (0.25, 0.15, 0.25)], 0.007)
    run_cable(k, [(-0.25, cy + 0.07, cz + 0.02), (-0.3, cy + 0.12, cz - 0.04), (-0.34, 0.19, 0.84), (-0.3, 0.2, 0.5), (-0.2, 0.12, 0.26)], 0.006)
    run_cable(k, [(0.05, yb + lean - 0.02, top_z + 0.02), (0.15, yb + lean + 0.0, top_z - 0.15), (0.32, yb + 0.15, 1.2), (0.33, yb + 0.07, cz + 0.04)], 0.005)
    # two car batteries and the charger on the low shelf
    for x in (-0.25, 0.0):
        k.add("Dark", rb((0.2, 0.17, 0.19), (x, 0.03, 0.229 + 0.095), r=0.008, seg=2))
        k.add("Rubber", rb((0.21, 0.18, 0.02), (x, 0.03, 0.229 + 0.18), r=0.006))
        for sx in (-0.06, 0.06):
            k.add("Copper", cyl(0.01, 0.025, (x + sx, -0.02, 0.229 + 0.2), seg=8, r=0.002))
    k.add("Composite", rb((0.17, 0.26, 0.16), (0.25, 0.0, 0.229 + 0.08), r=0.03, seg=3))
    k.add("Screen", rb((0.09, 0.006, 0.03), (0.25, -0.131, 0.229 + 0.1), r=0.004))
    pip(k, (0.25, -0.132, 0.229 + 0.05), 0.006)
    run_cable(k, [(-0.19, -0.02, 0.229 + 0.21), (-0.1, -0.06, 0.48), (0.18, -0.08, 0.36)], 0.005)
    k.export("bunker_rig_dock")


if __name__ == "__main__":
    bp.run([bunker_rig_bare, bunker_rig_bench, bunker_rig_keyboard, bunker_rig_seat, bunker_rig_radio, bunker_rig_dock])
