"""The bunker's common room (Docs/BunkerCamp.md §4.6): the oil-drum stove, the eight newcomers' seats (each with a strip of
tape on its front where a player's nickname goes), the long table, the scrap kitchen, the string of lights and the rug.

Also the helpers the other two scripts of this group use (bunker_courier.py, bunker_dressing.py): local frames, a band
round a cylinder or cone (tape on a drum, a bucket, a tyre), a torus with a superellipse section (tyres, rims, hoops),
a catenary, a curtain.

Run: blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_common.py -- <root> [only,names]
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_parts as bp  # noqa: E402
import shapes as s  # noqa: E402

TAU = math.tau
rod, box, sheet = bp.rod, bp.box, bp.sheet


def rb(size, loc=(0, 0, 0), r=0.006, seg=1, **kw):
    """A rounded box, one bevel segment unless asked (small parts: a 2-segment bevel triples their triangles)."""
    return s.rbox(size, loc, r=r, seg=seg, **kw)


def rivets(points, r=0.006, axis="-Y"):
    """Cheap rivet heads: a six-sided truncated cone (24 triangles); the dome itself is for the baked map."""
    return [s.rcyl(r, r * 0.9, p, axis=axis, seg=6, r=0.0, radius2=r * 0.6) for p in points]


# --------------------------------------------------------------------------- helpers (shared by this group's scripts)

def frame(origin=(0, 0, 0), yaw=0.0):
    """A local frame: P(lx, ly, lz) → world point, turned by yaw about Z and moved to origin."""
    ox, oy, oz = origin
    c, sn = math.cos(yaw), math.sin(yaw)

    def P(lx, ly, lz):
        return (ox + lx * c - ly * sn, oy + lx * sn + ly * c, oz + lz)
    return P


def band(r0, r1, z0, z1, a0, a1, center=(0, 0), seg=8, t=0.0016):
    """A strip lying on a cylinder (r0 == r1) or a cone round the Z axis through `center`: tape on a drum, a bucket,
    a tyre's tread. Angles from the front (a = 0 is −Y), growing toward +X. Solid (t thick, its middle on the radius)."""
    cx, cy = center
    bm = bmesh.new()
    rows = []
    for z, r in ((z0, r0), (z1, r1)):
        row = []
        for i in range(seg + 1):
            a = a0 + (a1 - a0) * i / seg
            row.append(bm.verts.new((cx + r * math.sin(a), cy - r * math.cos(a), z)))
        rows.append(row)
    for i in range(seg):
        bm.faces.new((rows[0][i], rows[0][i + 1], rows[1][i + 1], rows[1][i]))
    bm.normal_update()
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=t)
    for v in bm.verts:     # centre the shell on the radius
        d = Vector((v.co.x - cx, v.co.y - cy, 0))
        if d.length > 1e-6:
            v.co += d.normalized() * (t / 2)
    return bm


def torus(R, a, b, loc=(0, 0, 0), axis="Z", seg=24, minor=8, n=2.0):
    """A ring round the axis: R the radius of the section's centre, a its radial half-size, b its axial half-size,
    n the superellipse exponent of the section (2 round, 3–4 a tyre's squarish section)."""
    bm = bmesh.new()
    sec = []
    for j in range(minor):
        t = TAU * j / minor
        c, sn = math.cos(t), math.sin(t)
        sec.append((a * math.copysign(abs(c) ** (2 / n), c), b * math.copysign(abs(sn) ** (2 / n), sn)))
    rings = []
    for i in range(seg):
        ang = TAU * i / seg
        ca, sa = math.cos(ang), math.sin(ang)
        rings.append([bm.verts.new(((R + u) * ca, (R + u) * sa, w)) for u, w in sec])
    for i in range(seg):
        for j in range(minor):
            bm.faces.new((rings[i][j], rings[(i + 1) % seg][j], rings[(i + 1) % seg][(j + 1) % minor], rings[i][(j + 1) % minor]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    s.place(bm, rot=s._axis_rot(axis))
    return s.place(bm, loc)


def catenary(a, b, sag, n=12):
    """Points of a hanging cord from a to b sagging by `sag` in the middle (a parabola is close enough)."""
    a, b = Vector(a), Vector(b)
    return [tuple(a.lerp(b, i / n) - Vector((0, 0, sag * 4 * (i / n) * (1 - i / n)))) for i in range(n + 1)]


def curtain(x0, x1, y, z0, z1, folds=7, depth=0.035, t=0.004, seed=0):
    """A hanging cloth curtain in the XZ plane at y: vertical folds, the hem a little uneven (a solid sheet)."""
    rnd = random.Random(seed)
    n = folds * 6
    bm = bmesh.new()
    cols = []
    ph = 0.0
    for i in range(n + 1):
        f = i / n
        x = x0 + (x1 - x0) * (f ** 1.35)               # pulled toward one side: the folds bunch on the left
        ph += TAU * folds / n * (0.6 + 0.9 * rnd.random())
        amp = depth / 2 * (1.4 - 0.8 * f) * (0.6 + 0.4 * rnd.random())
        dy = amp * math.sin(ph)
        hem = z0 + 0.03 * f + 0.012 * rnd.random()     # the hem a little higher where it is pulled
        mid = (z0 + z1) / 2
        cols.append((bm.verts.new((x + 0.01 * rnd.random(), y + dy, hem)), bm.verts.new((x, y + dy * 0.8, mid)),
                     bm.verts.new((x, y + dy * 0.35, z1))))
    for i in range(n):
        for r in range(2):
            bm.faces.new((cols[i][r], cols[i + 1][r], cols[i + 1][r + 1], cols[i][r + 1]))
    bm.normal_update()
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=t)
    return bm


def cushion(size, loc, sag=0.03, puff=0.012, seed=0, rot=(0, 0, 0), cuts=3):
    """An upholstered cushion: a subdivided box cage, the top sagging in the middle where people sit, a little uneven,
    softened by one subdivision level."""
    w, d, h = size
    rnd = random.Random(seed)
    bm = s.rbox(size, (0, 0, 0), r=0.0, seg=1)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
    for v in bm.verts:
        u, q = v.co.x / (w / 2), v.co.y / (d / 2)
        fall = max(0.0, 1 - u * u) * max(0.0, 1 - q * q)
        if v.co.z > 0:
            v.co.z -= sag * fall - puff * rnd.random() * fall
        else:
            v.co.z += 0.004 * rnd.random()
    return s.place(s.smooth(bm, 1), loc, rot)


def piping(points, r=0.0055):
    """The piped seam of upholstery along points."""
    return s.tube(points, r, res=1, segments_per=3, smooth=False)


def rug_lift(r, da):
    """How far the rug's kicked-up edge rises at radius r and angle da from the kick: a flap folding up past r 1.2,
    smooth across about 70 degrees."""
    across = math.cos(min(abs(da), 0.6) / 0.6 * math.pi / 2) ** 2
    return max(0.0, r - 1.2) * 0.22 * across


def nick_tape(k, loc, face="-Y", l=0.2, w=0.045, tilt=0.0):
    """The strip of duct tape a player's nickname is written on (the game prints the name over it): on a flat face
    looking toward `face` (−Y, or Z for a top), its middle in the face's plane."""
    rot = {"-Y": (0, tilt, 0), "Z": (math.pi / 2, 0, tilt)}[face]
    k.add("Tape", sheet((l, 0.0018, w), loc, rot, r=0.0006))


def ring_of_rods(center, r, z, seg, rad, name_k, k):
    """A bent bar ring (rebar, wire) made of straight runs."""
    cx, cy = center
    pts = [(cx + r * math.cos(TAU * i / seg), cy + r * math.sin(TAU * i / seg), z) for i in range(seg)]
    for i in range(seg):
        k.add(name_k, rod(pts[i], pts[(i + 1) % seg], rad, 6))


# --------------------------------------------------------------------------- the stove

def bunker_stove():
    """An oil-drum stove: a 200 l drum (Ø 0.58, 0.88 tall) stood on four welded round-bar legs 0.16 high, a fire door
    cut in its front (0.30 × 0.22) on two hinge knuckles with a twisted-rod handle and a wooden grip, left ajar so the
    grate's glow shows; a 6 mm steel plate on top as the hob with a kettle on it; a Ø 130 mm flue from the back of the
    lid with an elbow toward the wall and a damper, rising to the ceiling at 3.2 m. From 3–5 m: the rusty drum with its
    hoops, the warm slot of the open door, the tall thin pipe and its dog-leg, the kettle on the plate."""
    k = bp.Kit()
    R, H, Z0 = 0.29, 0.88, 0.16
    zc = Z0 + H / 2
    # the drum, with the fire door's hole cut into it (a pocket: the drum is a solid, the cut leaves the chamber's walls)
    body = s.rcyl(R, H - 0.02, (0, 0, zc), seg=32, r=0.008)
    cut = rb((0.30, 0.34, 0.22), (0, -R, Z0 + 0.3), r=0.012, seg=2)
    body = s.boolean(body, cut)
    k.add("Rust", body)
    for zz in (0.012, H - 0.012):
        k.add("Rust", torus(R + 0.004, 0.006, 0.011, (0, 0, Z0 + zz), seg=32, minor=6))
    for f in (0.52, 0.8):       # the rolling hoops (the lower one is under the door)
        k.add("Rust", torus(R + 0.006, 0.01, 0.014, (0, 0, Z0 + f * H), seg=32, minor=6))
    # inside the hole: a soot-black liner, the grate bars and the embers (Glow)
    k.add("Dark", rb((0.28, 0.3, 0.012), (0, -R + 0.13, Z0 + 0.195), r=0.004))
    k.add("Dark", rb((0.28, 0.012, 0.2), (0, -R + 0.27, Z0 + 0.3), r=0.004))
    for i in range(6):
        k.add("Metal", rod((-0.13 + i * 0.052, -R + 0.03, Z0 + 0.22), (-0.13 + i * 0.052, -R + 0.27, Z0 + 0.22), 0.007, 6))
    rnd = random.Random(3)
    embers = rb((0.25, 0.22, 0.05), (0, -R + 0.15, Z0 + 0.235), r=0.02, seg=2)
    for v in embers.verts:
        if v.co.z > Z0 + 0.24:
            v.co.z += 0.02 * rnd.random()
    k.add("Glow", embers)
    # the door: a curved piece of the drum's own wall, on two knuckles at its right edge, opened ~55°
    hx, hy = 0.155, -math.sqrt(R * R - 0.155 ** 2)
    door = band(R + 0.004, R + 0.004, Z0 + 0.19, Z0 + 0.41, -0.56, 0.56, seg=8, t=0.004)
    door = s.place(door, (-hx, -hy, 0))
    s.place(door, rot=(0, 0, 1.0))
    s.place(door, (hx, hy, 0))
    k.add("Rust", door)
    for z in (Z0 + 0.23, Z0 + 0.37):
        k.add("Metal", s.rcyl(0.011, 0.04, (hx + 0.004, hy - 0.006, z), seg=8, r=0.002))
        k.add("Metal", rb((0.05, 0.006, 0.028), (hx + 0.03, hy + 0.004, z), r=0.002, rot=(0, 0, 0.5)))
    rot_d = Matrix.Rotation(1.0, 3, "Z")
    hc = Vector((hx, hy, 0))
    hp = [rot_d @ (Vector(p) - hc) + hc for p in ((-0.12, -0.26, Z0 + 0.3), (-0.12, -0.305, Z0 + 0.3), (-0.05, -0.305, Z0 + 0.3), (-0.05, -0.278, Z0 + 0.3))]
    k.add("Metal", rod(hp[0], hp[1], 0.005, 6), rod(hp[1], hp[2], 0.005, 6), rod(hp[2], hp[3], 0.005, 6))
    k.add("Wood", rod(hp[1].lerp(hp[2], 0.15), hp[1].lerp(hp[2], 0.85), 0.012, 8))
    # the ash slot below and a draft cover
    k.add("Dark", rb((0.16, 0.02, 0.035), (0, -R - 0.002, Z0 + 0.1), r=0.006))
    k.add("Metal", rb((0.2, 0.006, 0.06), (0.03, -R - 0.012, Z0 + 0.1), r=0.003, rot=(0, 0.12, 0)))
    k.add("Metal", bp.bolts_hex([(0.11, -R - 0.016, Z0 + 0.1)], 0.008, 0.008))
    # the legs: angle iron welded to the bottom chime, splayed a little, on pads
    for a in (0.8, 2.35, 3.95, 5.5):
        c, sn = math.cos(a), math.sin(a)
        k.add("Metal", rod((c * (R - 0.025), sn * (R - 0.025), Z0 + 0.08), (c * (R + 0.03), sn * (R + 0.03), 0.01), 0.013, 8))
        k.add("Metal", rb((0.05, 0.006, 0.07), (c * (R + 0.002), sn * (R + 0.002), Z0 + 0.04), r=0.002, rot=(0, 0, a + math.pi / 2)))
        k.add("Dark", rb((0.07, 0.07, 0.01), (c * (R + 0.03), sn * (R + 0.03), 0.005), r=0.003))
    # the hob: a square steel plate on the lid, welded tabs at its corners
    zt = Z0 + H
    k.add("Metal", rb((0.56, 0.54, 0.008), (0, -0.01, zt + 0.004), r=0.004, seg=1))
    for sx in (-1, 1):
        k.add("Metal", rb((0.04, 0.005, 0.05), (sx * 0.18, -R + 0.05, zt - 0.02), r=0.002))
    # the kettle on the plate: an enamel kettle body, a spout, a bail handle
    kx, ky = -0.14, -0.12
    k.add("Enamel", s.lathe([(0.0, 0.0), (0.09, 0.0), (0.105, 0.03), (0.1, 0.11), (0.06, 0.155), (0.03, 0.165), (0.0, 0.168)], seg=22,
                            loc=(kx, ky, zt + 0.008)))
    k.add("Enamel", s.tube([(kx - 0.08, ky, zt + 0.06), (kx - 0.13, ky - 0.01, zt + 0.1), (kx - 0.16, ky - 0.015, zt + 0.15)], 0.014,
                           res=1, segments_per=4, radii=[1.0, 0.75, 0.5]))
    k.add("Metal", s.tube([(kx - 0.055, ky, zt + 0.14), (kx - 0.04, ky, zt + 0.25), (kx + 0.04, ky, zt + 0.25), (kx + 0.055, ky, zt + 0.14)],
                          0.004, res=1, segments_per=5, caps=False))
    k.add("Dark", s.rcyl(0.018, 0.02, (kx, ky, zt + 0.178), seg=10, r=0.004))
    # the flue: up from the back of the lid, a dog-leg toward the wall (two 45° elbows), a damper, up to 3.2 m
    PR = 0.075
    p0 = Vector((0.08, 0.1, zt))
    p1 = Vector((0.08, 0.1, 1.85))
    p2 = Vector((0.08, 0.34, 2.09))
    p3 = Vector((0.08, 0.34, 3.2))
    k.add("Galv", s.rcyl(PR + 0.012, 0.05, (p0.x, p0.y, zt + 0.03), seg=20, r=0.004))     # the spigot collar
    k.add("Galv", rod(p0, p1, PR, 20), rod(p1, p2, PR, 20), rod(p2, p3 - Vector((0, 0, 0.01)), PR, 20))
    for p in (p1, p2):
        k.add("Galv", s.ball(PR + 0.004, p, seg=20))
    for z in (1.1, 1.62, 2.55, 2.95):       # the pipe's push-fit joints
        k.add("Galv", s.rcyl(PR + 0.006, 0.04, (p0.x, (p0.y if z < 1.85 else p3.y), z), seg=20, r=0.003, bevel_seg=1))
    k.add("Dark", s.rcyl(0.16, 0.012, (p3.x, p3.y, 3.194), seg=20, r=0.003))          # the ceiling plate
    zd = 1.3        # the damper: its spindle through the pipe, a flat handle outside
    k.add("Metal", rod((p0.x - PR - 0.03, p0.y, zd), (p0.x + PR + 0.012, p0.y, zd), 0.005, 6))
    k.add("Metal", rb((0.012, 0.09, 0.006), (p0.x - PR - 0.03, p0.y - 0.035, zd), r=0.002))
    k.export("bunker_stove")


# --------------------------------------------------------------------------- the eight newcomers' seats

def bunker_seat_car():
    """A car seat on a welded frame: a scrapped front seat (cushion and backrest with bolsters, a headrest on posts, the
    recline lever) bolted onto a frame of 16 mm tube; a flat bar across the frame's front carries the name tape. Seat
    height ~0.48. From 3–5 m: the reclined backrest and headrest, the tube legs, the tape on the front bar."""
    k = bp.Kit()
    bp.car_seat(k, (0, 0, -0.01))
    k.add("Graphite", rb((0.04, 0.12, 0.03), (0.27, -0.05, 0.38), r=0.008))        # the recline lever
    k.add("Graphite", rb((0.03, 0.2, 0.18), (0.255, 0.18, 0.43), r=0.01))          # the hinge cover
    k.add("Metal", rb((0.4, 0.006, 0.07), (0, -0.172, 0.22), r=0.002))            # the front bar
    for sx in (-1, 1):
        k.add("Metal", rod((sx * 0.186, -0.17, 0.02), (sx * 0.186, -0.17, 0.28), 0.012, 8))
    nick_tape(k, (0, -0.176, 0.22), l=0.22)
    # a rip in the backrest held with tape
    k.add("Tape", s.place(s.place(sheet((0.12, 0.0018, 0.035), (0, 0, 0)), (0, 0, 0), (0, 0.5, 0)), (0.045, 0.2800, 0.834), (-0.3, 0, 0)))
    k.export("bunker_seat_car")


def bunker_seat_office():
    """A broken office chair: a five-spoke base (one caster gone, a block of wood under that spoke), a gas lift, a seat
    pan in worn fabric on a graphite shell, the backrest on a bent steel spine, cracked and sagging back, one armrest
    left and patched with tape. Seat at 0.46. Name tape on the shell's front lip. From 3–5 m: the star base, the
    tall tilted back, the single arm."""
    k = bp.Kit()
    zs = 0.46
    for i in range(5):
        a = TAU * i / 5 + 0.3
        c, sn = math.cos(a), math.sin(a)
        k.add("Graphite", rb((0.3, 0.045, 0.035), (c * 0.15, sn * 0.15, 0.085), r=0.012, rot=(0, -0.08, a)))
        if i == 3:
            k.add("Wood", rb((0.06, 0.08, 0.05), (c * 0.29, sn * 0.29, 0.025), r=0.004, rot=(0, 0, a + 0.3)))
            continue
        k.add("Rubber", s.rcyl(0.027, 0.025, (c * 0.29, sn * 0.29, 0.03), axis="X", seg=12, r=0.006, rot=(0, 0, a + 1.57)))
        k.add("Graphite", rb((0.03, 0.04, 0.035), (c * 0.29, sn * 0.29, 0.065), r=0.008))
    k.add("Graphite", s.rcyl(0.04, 0.06, (0, 0, 0.1), seg=16, r=0.01))
    k.add("Metal", s.rcyl(0.022, 0.26, (0, 0, 0.24), seg=14, r=0.003))
    k.add("Graphite", s.rcyl(0.032, 0.14, (0, 0, 0.18), seg=14, r=0.006))            # the lift's shroud
    k.add("Graphite", rb((0.2, 0.18, 0.04), (0, 0.0, zs - 0.07), r=0.01))          # the tilt mechanism
    k.add("Graphite", rb((0.49, 0.47, 0.03), (0, 0, zs - 0.045), r=0.03, seg=2))   # the shell
    k.add("Graphite", rb((0.3, 0.012, 0.05), (0, -0.236, zs - 0.06), r=0.004))     # the shell's front lip
    nick_tape(k, (0, -0.2425, zs - 0.06), l=0.2, w=0.035)
    k.add("Fabric", s.loft([(zs - 0.035, 0.235, 0.225, 4), (zs - 0.01, 0.245, 0.235, 4), (zs + 0.015, 0.22, 0.21, 3)], seg=24))
    # the spine and the backrest, sagged back
    k.add("Metal", s.tube([(0, 0.06, zs - 0.06), (0, 0.27, zs - 0.06), (0, 0.32, zs + 0.06), (0, 0.38, zs + 0.18)], 0.018, res=1, segments_per=5))
    back = s.loft([(0, 0.21, 0.04, 3), (0.2, 0.23, 0.05, 3), (0.42, 0.2, 0.045, 3), (0.5, 0.15, 0.035, 2.5)], seg=24)
    k.add("Fabric", s.place(back, (0, 0.39, zs + 0.1), (-0.42, 0, 0.04)))
    k.add("Graphite", s.place(rb((0.38, 0.03, 0.34), (0, 0, 0), r=0.03, seg=2), (0, 0.42, zs + 0.28), (-0.42, 0, 0.04)))
    # the one armrest
    k.add("Graphite", s.tube([(-0.2, 0.02, zs - 0.05), (-0.26, 0.02, zs + 0.05), (-0.26, 0.02, zs + 0.18)], 0.016, res=1, segments_per=4))
    k.add("Graphite", rb((0.07, 0.26, 0.03), (-0.26, 0.0, zs + 0.2), r=0.012))
    k.add("Tape", s.rcyl(0.022, 0.05, (-0.26, 0.02, zs + 0.11), seg=10, r=0.002))
    k.add("Dark", rb((0.05, 0.04, 0.03), (0.22, 0.02, zs - 0.06), r=0.006))      # the stub of the other arm
    k.export("bunker_seat_office")


def bunker_seat_crate():
    """A crate for a seat: a nailed wooden crate (0.5 × 0.42, 0.42 high) its slats nailed to corner posts, a folded
    canvas sack on top as the cushion. Name tape across the front boards. From 3–5 m: the boxy crate, the board
    lines, the soft sack, the tape."""
    k = bp.Kit()
    W, D, H = 0.5, 0.42, 0.41
    for side in (-1, 1):            # front and back: three slats each with finger gaps
        for j in range(3):
            k.add("Wood", rb((W - 0.01, 0.014, 0.11), (0, side * (D / 2 - 0.007), 0.075 + j * 0.13), r=0.003))
        for j in range(3):          # the ends, slats too
            k.add("Wood", rb((0.014, D - 0.03, 0.11), (side * (W / 2 - 0.007), 0, 0.075 + j * 0.13), r=0.003))
    for sx in (-1, 1):              # corner posts inside, which the slats are nailed to
        for sy in (-1, 1):
            k.add("Wood", rb((0.035, 0.035, H - 0.012), (sx * (W / 2 - 0.03), sy * (D / 2 - 0.03), H / 2 - 0.006), r=0.003))
    for j in range(4):              # the top boards
        k.add("Wood", rb(((W - 0.004), D / 4 - 0.008, 0.016), (0, -D / 2 + D / 8 + j * D / 4, H - 0.008), r=0.003))
    k.add("Dark", rb((W - 0.06, D - 0.06, 0.01), (0, 0, 0.012), r=0.002))      # the shadowed floor inside
    k.add("Metal", rivets([(x, -D / 2 - 0.0005, 0.075 + j * 0.13) for x in (-W / 2 + 0.03, W / 2 - 0.03) for j in range(3)], 0.005))
    sack = rb((0.44, 0.36, 0.06), (0, 0, 0.0), r=0.025, seg=2)
    rnd = random.Random(5)
    for v in sack.verts:
        if v.co.z > 0.01:
            v.co.z += 0.012 * rnd.random()
    k.add("Canvas", s.place(s.smooth(sack, 1), (0.01, 0.0, 0.415), (0, 0, 0.06)))
    nick_tape(k, (0, -D / 2 - 0.0005, 0.205), l=0.22, w=0.04)
    k.export("bunker_seat_crate")


def bunker_seat_stool():
    """A welded rebar stool: four legs of 12 mm rebar splayed out, two rebar rings welded round them, a square of 18 mm
    plywood bolted on through a steel flat; a flat bar across the front legs carries the name tape. Seat 0.45. From
    3–5 m: the thin splayed legs, the rings, the pale square top."""
    k = bp.Kit()
    top = 0.45
    legs = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            a, b = Vector((sx * 0.13, sy * 0.13, top - 0.03)), Vector((sx * 0.19, sy * 0.19, 0.005))
            legs.append((a, b))
            k.add("Rust", rod(a, b, 0.0065, 6))
    for z in (0.12, 0.3):
        f = (top - 0.03 - z) / (top - 0.035)
        rr = 0.13 + 0.06 * f
        pts = [(sx * rr, sy * rr, z) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for i in range(4):
            k.add("Rust", rod(pts[i], pts[(i + 1) % 4], 0.0055, 6))
    for sx in (-1, 1):
        k.add("Metal", rb((0.04, 0.3, 0.006), (sx * 0.13, 0, top - 0.027), r=0.002))
    k.add("Plywood", rb((0.36, 0.36, 0.018), (0, 0, top - 0.015), r=0.004, seg=2, rot=(0, 0, 0.04)))
    k.add("Metal", bp.bolts_hex([(sx * 0.13, sy * 0.12, top - 0.004) for sx in (-1, 1) for sy in (-1, 1)], 0.008, 0.006, axis="Z"))
    rr = 0.13 + 0.06 * (top - 0.03 - 0.2) / (top - 0.035)
    k.add("Metal", rb((2 * rr + 0.02, 0.006, 0.05), (0, -rr - 0.004, 0.2), r=0.002))
    nick_tape(k, (0, -rr - 0.0075, 0.2), l=0.2, w=0.035)
    k.export("bunker_seat_stool")


def bunker_seat_sofa():
    """A single sofa section, torn: the end seat of a sectional sofa (0.8 wide, 0.85 deep) with its one arm, a loose
    seat cushion and a back cushion, the fabric split on the arm with foam showing and taped over, short wooden feet.
    Seat at 0.44. Name tape on the plinth's front. From 3–5 m: the fat arm, the soft cushions, the dark split."""
    k = bp.Kit()
    W, D = 0.8, 0.85
    k.add("Fabric", rb((W, D, 0.25), (0, 0, 0.165), r=0.04, seg=3))                         # the base
    k.add("Fabric", rb((0.2, D, 0.42), (W / 2 - 0.1, 0, 0.42), r=0.07, seg=3))                # the arm
    k.add("Fabric", rb((W - 0.02, 0.22, 0.5), (0, D / 2 - 0.11, 0.53), r=0.06, seg=3))       # the back frame
    k.add("Fabric", cushion((0.56, 0.68, 0.15), (-0.09, -0.07, 0.365), sag=0.035, seed=1))
    k.add("Fabric", cushion((0.56, 0.2, 0.42), (-0.09, D / 2 - 0.22, 0.65), sag=-0.02, seed=2, rot=(-0.2, 0, 0), cuts=2))
    # piped seams: round the seat cushion's top edge, along the base's and the arm's front
    zc = 0.43
    k.add("Fabric", piping([(0.18, 0.26, zc - 0.005), (0.185, -0.4, zc), (-0.36, -0.405, zc), (-0.365, 0.26, zc - 0.005)]))
    k.add("Fabric", piping([(-W / 2 + 0.03, -D / 2 - 0.0, 0.287), (W / 2 - 0.03, -D / 2 - 0.0, 0.287)]))
    k.add("Fabric", piping([(W / 2 - 0.2, -D / 2 + 0.002, 0.6), (W / 2 - 0.1, -D / 2 - 0.004, 0.632), (W / 2, -D / 2 + 0.002, 0.6)]))
    # a tear in the seat: a dark split with the foam pushing out
    k.add("Dark", rb((0.2, 0.025, 0.02), (-0.16, -0.18, 0.402), r=0.008, rot=(0, 0, 0.4)))
    k.add("Canvas", s.smooth(rb((0.14, 0.03, 0.03), (-0.16, -0.18, 0.41), r=0.01, rot=(0, 0, 0.4)), 1))
    # the split on the arm: dark gap, pale foam, tape strips across it
    k.add("Dark", rb((0.012, 0.36, 0.05), (W / 2 + 0.002, -0.08, 0.5), r=0.004))
    k.add("Canvas", rb((0.02, 0.3, 0.035), (W / 2 + 0.004, -0.08, 0.5), r=0.01))
    for y in (-0.18, -0.06, 0.05):
        k.add("Tape", sheet((0.0018, 0.045, 0.12), (W / 2 + 0.0008, y, 0.5), rot=(0.25, 0, 0)))
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.add("Wood", s.rcyl(0.025, 0.05, (sx * (W / 2 - 0.06), sy * (D / 2 - 0.06), 0.03), seg=10, r=0.004, radius2=0.02))
    nick_tape(k, (-0.08, -D / 2 - 0.0005, 0.17), l=0.22)
    # the other arm torn off: a ragged stub with the foam showing, taped
    k.add("Fabric", rb((0.15, D - 0.1, 0.26), (-W / 2 + 0.075, 0.02, 0.41), r=0.03, rot=(0, -0.05, 0)))
    rnd = random.Random(13)
    for i in range(5):
        k.add("Canvas", rb((0.05 + 0.03 * rnd.random(), 0.09, 0.03 + 0.03 * rnd.random()), (-W / 2 + 0.06 + 0.04 * rnd.random(), -0.25 + i * 0.12, 0.545),
                           r=0.01, rot=(0.2 * rnd.random(), 0.3 * rnd.random(), 0.4 * rnd.random())))
    k.add("Tape", sheet((0.0018, 0.05, 0.16), (-W / 2 - 0.0015, 0.15, 0.45), rot=(0.4, 0, 0)))
    # the side it was cut from the rest of the sofa: a raw plywood board screwed over, a batten
    k.add("Plywood", rb((0.014, D - 0.04, 0.6), (-W / 2 - 0.004, 0, 0.36), r=0.003))
    k.add("Wood", rb((0.03, D - 0.1, 0.04), (-W / 2 - 0.016, 0, 0.12), r=0.003))
    k.add("Metal", rivets([(-W / 2 - 0.012, y, z) for y in (-0.33, 0.0, 0.33) for z in (0.12, 0.6)], 0.006, axis="-X"))
    k.export("bunker_seat_sofa")


def tyre(k, at, turn=0.0, blocks=26, seed=0):
    """A car's tyre lying on its side: the bulging walls with their rim bead and a raised ring, and a band of tread round them — two rows of blocks and the shoulders' own,
    parted by three grooves round the tyre and slots across it, worn unevenly."""
    cx, cy, cz = at
    rnd = random.Random(seed)
    half = [(0.190, 0.066), (0.196, 0.083), (0.214, 0.090), (0.221, 0.0935), (0.226, 0.091), (0.252, 0.0945), (0.278, 0.087), (0.295, 0.070)]
    k.add("Rubber", turned([(r, -z) for r, z in half] + half[::-1], 36, (cx, cy, cz)))
    # the tread: a ring of points across it for every edge of a block; down in a groove or a slot, up on a block
    across = [-0.0705, -0.066, -0.0425, -0.0385, -0.0345, -0.0035, 0.0, 0.0035, 0.0345, 0.0385, 0.0425, 0.066, 0.0705]
    row = [0, 0, 0, None, 1, 1, None, 2, 2, None, 3, 3, 3]                                      # (which row of blocks a point is on; None: in a groove)
    bm = bmesh.new()
    low = [[0.0055 + 0.0035 * rnd.random() if rnd.random() < 0.9 else 0.002 for _ in range(blocks)] for _ in range(4)]
    rings = []
    for b in range(blocks):
        for along, up in ((0.0, True), (0.82, True), (0.91, False)):
            ring = []
            for z, r in zip(across, row):
                a = TAU * (b + along + 1.6 * z * (1 if z > 0 else -1)) / blocks + turn     # (the slots lean back from the middle)
                edge = 0.0045 if abs(z) > 0.068 else 0.0
                high = low[r][b] if r is not None and up else 0.0
                radius = 0.3015 + high - edge - 0.55 * max(0.0, abs(z) - 0.035) ** 1.5
                ring.append(bm.verts.new((radius * math.cos(a), radius * math.sin(a), z)))
            ring.append(bm.verts.new((0.270 * math.cos(a), 0.270 * math.sin(a), 0.0)))         # (its back, inside the walls)
            rings.append(ring)
    for a_, b_ in zip(rings, rings[1:] + rings[:1]):
        for q in range(len(a_)):
            w = (q + 1) % len(a_)
            bm.faces.new((a_[q], b_[q], b_[w], a_[w]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    k.add("Rubber", s.place(bm, (cx, cy, cz)))


def turned(profile, seg, at):
    """A closed profile (radius, height) turned round the vertical."""
    bm = bmesh.new()
    rings = [[bm.verts.new((r * math.cos(TAU * i / seg), r * math.sin(TAU * i / seg), z)) for r, z in profile] for i in range(seg)]
    for a, b in zip(rings, rings[1:] + rings[:1]):
        for q in range(len(a)):
            w = (q + 1) % len(a)
            bm.faces.new((a[q], b[q], b[w], a[w]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return s.place(bm, at)


def bunker_seat_tyres():
    """Two car tyres stacked, a round of plywood screwed on top with a cushion tied to it by its four corners: seat at 0.43. The name tape is wrapped round the top tyre's
    tread at the front. From 3–5 m: the black rings with their tread and the dark hole between them, the pale disc, the cushion."""
    k = bp.Kit()
    for i in range(2):
        tyre(k, (0.025 * i, -0.012 * i, 0.0945 + i * 0.186), turn=0.4 * i, seed=40 + i)
    top = (0.02, -0.01)
    k.add("Plywood", s.rcyl(0.3, 0.018, (*top, 0.383), seg=40, r=0.003))
    for q in range(4):
        a = TAU * (q + 0.5) / 4 + 0.2
        k.add("Metal", s.rcyl(0.007, 0.004, (top[0] + 0.272 * math.cos(a), top[1] + 0.272 * math.sin(a), 0.393), seg=8, r=0.001))
    k.add("Fabric", [s.place(b, (*top, 0.402), (0, 0, 0.12)) for b in bp.pillow(0.40, 0.40, 0.042, 0.006)])
    for sx in (-1, 1):                                                       # (the cushion's ties, knotted through holes in the board)
        for sy in (-1, 1):
            a = (top[0] + sx * 0.178 - sy * 0.024, top[1] + sy * 0.178 + sx * 0.024, 0.402)
            b = (top[0] + sx * 0.200 - sy * 0.027, top[1] + sy * 0.200 + sx * 0.027, 0.392)
            k.add("Canvas", s.tube([a, ((a[0] + b[0]) / 2 + 0.006, (a[1] + b[1]) / 2, 0.406), b], 0.0035, res=2, segments_per=2, smooth=False))
            k.add("Canvas", s.rcyl(0.007, 0.007, (*b[:2], 0.394), seg=8, r=0.002))
    k.add("Tape", band(0.3125, 0.3125, 0.252, 0.297, -0.3, 0.3, center=(0.025, -0.012), seg=10))
    k.export("bunker_seat_tyres")


def bunker_seat_folding():
    """A folding steel chair: two bent 22 mm tube frames crossed (front legs running up into the back frame, rear legs
    pivoted under the seat), a pressed-steel seat with a turned-down lip and a curved steel back panel; the name tape
    on the back panel's front. Seat 0.45. From 3–5 m: the X of the legs from the side, the thin frame, the panels."""
    k = bp.Kit()
    zs = 0.45
    for sx in (-1, 1):
        x = sx * 0.2
        k.add("Metal", s.tube([(x, -0.2, 0.005), (x, -0.05, zs - 0.03), (x, 0.13, 0.62), (x, 0.17, 0.82)], 0.011, res=1, segments_per=6, smooth=False))
        k.add("Metal", s.tube([(x * 0.9, 0.22, 0.005), (x * 0.9, -0.12, zs - 0.03)], 0.01, res=1, smooth=False))
        k.add("Rubber", s.rcyl(0.014, 0.02, (x, -0.2, 0.01), seg=8, r=0.003))
        k.add("Rubber", s.rcyl(0.013, 0.02, (x * 0.9, 0.22, 0.01), seg=8, r=0.003))
        k.add("Metal", s.rcyl(0.013, 0.03, (x * 0.95, -0.075, zs - 0.03), axis="X", seg=8, r=0.002))   # the pivot
    k.add("Metal", s.tube([(0.2, 0.17, 0.82), (0.0, 0.18, 0.835), (-0.2, 0.17, 0.82)], 0.011, res=1, segments_per=4))
    k.add("Metal", rod((-0.18, 0.126, 0.12), (0.18, 0.126, 0.12), 0.008, 6))
    k.add("Metal", rod((-0.2, -0.16, 0.08), (0.2, -0.16, 0.08), 0.008, 6))
    k.add("Galv", rb((0.42, 0.4, 0.012), (0, -0.04, zs - 0.006), r=0.02, seg=2))
    k.add("Galv", rb((0.42, 0.012, 0.03), (0, -0.236, zs - 0.02), r=0.004))
    for name, rr, z0, z1, a in (("Galv", 1.1, 0.0, 0.17, 0.18), ("Tape", 1.1 - 0.0035, 0.06, 0.105, 0.09)):
        pnl = band(rr, rr, z0, z1, -a, a, seg=8, t=0.006 if name == "Galv" else 0.0018)
        s.place(pnl, (0, 1.1, 0))
        k.add(name, s.place(pnl, (0, 0.128, 0.6), (-0.2, 0, 0)))
    k.export("bunker_seat_folding")


def bunker_seat_bucket():
    """An upturned 20 l steel bucket (Ø 0.30 rim on the floor, Ø 0.26 bottom up, 0.35 high) with its rolled rim and
    two pressed ribs, the wire bail flipped up against its side, a folded sack tied on top with a cord: seat 0.43. Name
    tape round its front. From 3–5 m: a slim tapered pail, the hoop at its foot, the pad, the tape."""
    k = bp.Kit()
    H, R0, R1 = 0.35, 0.15, 0.13

    def rz(z):
        return R0 - (R0 - R1) * z / H
    k.add("Galv", s.rcyl(R0, H, (0, 0, H / 2), seg=28, r=0.002, radius2=R1))
    k.add("Galv", torus(R0 - 0.001, 0.005, 0.004, (0, 0, 0.004), seg=28, minor=6))
    for z in (0.1, 0.29):
        k.add("Galv", torus(rz(z), 0.003, 0.005, (0, 0, z), seg=28, minor=6))
    for sx in (-1, 1):
        k.add("Galv", rb((0.01, 0.03, 0.04), (sx * rz(0.06), 0, 0.06), r=0.003))
    pts = []
    for i in range(9):          # the bail: from one ear up over the front to the other, lying on the side
        a = -math.pi / 2 + math.pi * i / 8
        z = 0.06 + 0.22 * math.sin(math.pi * i / 8)
        r = rz(z) + 0.005
        pts.append((r * math.sin(a), -r * math.cos(a), z))
    k.add("Metal", s.tube(pts, 0.003, res=1, segments_per=3))
    k.add("Canvas", cushion((0.3, 0.26, 0.05), (0.01, 0.0, H + 0.03), sag=0.02, puff=0.03, seed=4, rot=(0, 0, 0.3), cuts=2))   # a folded sack
    k.add("Canvas", cushion((0.08, 0.26, 0.03), (0.15, 0.04, H + 0.03), sag=0.0, puff=0.01, seed=5, rot=(0, 0.9, 0.3), cuts=1))   # its fold hanging over
    k.add("Rope", torus(R1 + 0.001, 0.004, 0.004, (0, 0, H - 0.02), seg=20, minor=5))
    zt0, zt1 = 0.17, 0.215
    k.add("Tape", band(rz(zt0), rz(zt1), zt0, zt1, 0.9, 1.9, seg=8))
    k.export("bunker_seat_bucket")


# --------------------------------------------------------------------------- the table, the kitchen, lights, the rug

def bunker_long_table():
    """The long table: an old four-panel door (2.0 × 0.8, 40 mm, raised stiles and rails round recessed panels, the
    lock's hole plugged, hinge mortises on its edge) laid on two wooden sawhorses with splayed 2×4 legs and steel
    hinge brackets; top at 0.76. Plates and mugs are items and are not part of it. From 3–5 m: the long pale top with
    its panel lines, the A-legs."""
    k = bp.Kit()
    L, W, T, ZT = 2.0, 0.8, 0.045, 0.76
    zb = ZT - T
    k.add("Wood", rb((L, W, T - 0.02), (0, 0, zb + (T - 0.02) / 2), r=0.004, seg=1))       # the door's core
    st = 0.12
    for y in (-W / 2 + st / 2, W / 2 - st / 2):                                                    # stiles (along the length)
        k.add("Wood", rb((L, st, 0.022), (0, y, ZT - 0.011), r=0.004, seg=2))
    for x in (-L / 2 + 0.07, -0.02, L / 2 - 0.1):                                                  # rails
        w = 0.14 if abs(x) > 0.5 else 0.2
        k.add("Wood", rb((w, W - 2 * st + 0.01, 0.022), (x, 0, ZT - 0.011), r=0.004, seg=2))
    k.add("Wood", rb((L - 0.4, 0.1, 0.022), (0, 0, ZT - 0.011), r=0.004, seg=2))                # the middle mullion
    k.add("Dark", s.rcyl(0.018, 0.006, (-0.02, W / 2 - 0.06, ZT - 0.001), seg=12, r=0.001))       # the plugged lock hole
    k.add("Metal", rb((0.05, 0.004, 0.16), (-0.02, W / 2 - 0.06, ZT - 0.002), r=0.001, rot=(math.pi / 2, 0, 0)))
    for x in (-0.75, 0.7):                                                                          # hinge mortises
        k.add("Dark", rb((0.1, 0.004, 0.026), (x, -W / 2 - 0.0005, zb + T / 2 - 0.006), r=0.001))
    # 2×4 battens screwed under both long edges to stiffen the door (and give it a thick edge)
    for sy in (-1, 1):
        k.add("Wood", rb((1.9, 0.045, 0.09), (0, sy * (W / 2 - 0.04), zb - 0.044), r=0.004, rot=(0, 0.002 * sy, 0)))
    # the sawhorses
    for x in (-0.68, 0.68):
        k.add("Wood", rb((0.09, 0.84, 0.07), (x, 0, zb - 0.035), r=0.005, seg=2))
        for sy in (-1, 1):
            for sx in (-1, 1):
                a = Vector((x + sx * 0.04, sy * 0.33, zb - 0.06))
                b = Vector((x + sx * 0.2, sy * 0.38, 0.0))
                d = b - a
                leg = rb((0.04, 0.088, d.length + 0.02), (0, 0, 0), r=0.004, seg=1)
                q = Vector((0, 0, 1)).rotation_difference(d.normalized())
                bmesh.ops.rotate(leg, cent=Vector(), matrix=q.to_matrix(), verts=leg.verts)
                k.add("Wood", s.place(leg, (a + b) / 2))
            k.add("Metal", rb((0.17, 0.004, 0.08), (x, sy * 0.375, zb - 0.075), r=0.002))     # the steel brackets
            k.add("Metal", bp.bolts_hex([(x + dx, sy * 0.38, zb - 0.075) for dx in (-0.06, 0.06)], 0.007, 0.005, axis="-Y" if sy < 0 else "Y"))
        k.add("Wood", rb((0.25, 0.03, 0.08), (x, 0, 0.3), r=0.004))   # the spreader
        k.add("Wood", rb((0.02, 0.58, 0.07), (x - 0.12, 0, 0.3), r=0.004))
        k.add("Wood", rb((0.02, 0.58, 0.07), (x + 0.12, 0, 0.3), r=0.004))
    k.export("bunker_long_table")


def bunker_kitchen():
    """A scrap kitchen run 2.6 m long against the wall: a frame of angle iron clad at the front in riveted rusty sheet
    and plywood, a 30 mm plywood worktop with a galvanised sheet over it and a lip at the wall; an enamel sink bowl set
    into it fed by a cast hand pump (its hose runs down to a jerrycan below); a two-burner camping stove with its lid as
    a windshield and a hose to a gas bottle under the counter; the space under the sink behind a curtain on a wire, the
    one under the stove open; a plank shelf above on angle-iron uprights standing off the worktop, a rail with hanging pots. From 3–5 m: the long
    counter with the bright bowl, the pump's upright lever, the curtain folds, the pots under the shelf."""
    k = bp.Kit()
    L, D, H = 2.6, 0.6, 0.9
    x0, x1 = -L / 2, L / 2
    yf, yb = -D / 2 + 0.03, D / 2 - 0.03
    # the frame
    for x in (x0 + 0.03, -0.42, 0.42, x1 - 0.03):
        for y in (yf, yb):
            k.add("Metal", bp.angle_iron((x, y, 0.0), (x, y, H - 0.04), 0.04))
            k.add("Dark", rb((0.05, 0.05, 0.012), (x, y, 0.006), r=0.0))
    for z in (H - 0.06, 0.12):
        for y in (yf, yb):
            k.add("Metal", bp.angle_iron((x0 + 0.01, y, z), (x1 - 0.01, y, z), 0.035))
    k.add("Plywood", rb((L - 0.06, D - 0.08, 0.018), (0, 0, 0.14), r=0.003))                   # the bottom shelf
    k.add("Plywood", rb((L - 0.04, 0.012, H - 0.1), (0, yb + 0.02, H / 2), r=0.003))          # the back
    for x in (x0 + 0.005, x1 - 0.005):                                                             # the ends
        k.add("Plywood", rb((0.012, D - 0.03, H - 0.06), (x, 0, H / 2 - 0.01), r=0.003))
    # the left bay: closed with a sheet of rusty corrugated roofing laid sideways (ribs horizontal), riveted to the frame
    cor = bp.corrugated(H - 0.2, -0.86 - x0 + 0.42, (0, 0, 0), pitch=0.1, depth=0.018)
    s.place(cor, rot=(0, math.pi / 2, 0))
    k.add("Rust", s.place(cor, ((x0 - 0.42) / 2 + 0.01, yf - 0.032, H / 2 + 0.016)))
    k.add("Metal", rivets([(xx, yf - 0.042, zz) for xx in (x0 + 0.04, -0.42 - 0.03) for zz in (0.2, 0.47, 0.77)], 0.007))
    k.add("Metal", bp.angle_iron((x0 + 0.03, yf - 0.035, 0.12), (-0.45, yf - 0.035, 0.12), 0.03, flip=math.pi / 2))
    # the middle bay: a curtain on a wire under the sink
    k.add("Metal", rod((-0.42, yf - 0.04, H - 0.09), (0.42, yf - 0.04, H - 0.09), 0.003, 5))
    k.add("Canvas", curtain(-0.41, 0.41, yf - 0.05, 0.03, H - 0.1, folds=6, depth=0.03, seed=2))
    for x in (-0.38, -0.2, 0.0, 0.2, 0.38):
        k.add("Metal", rb((0.012, 0.006, 0.03), (x, yf - 0.045, H - 0.095), r=0.0))
    # the right bay: open, the gas bottle on the shelf, a jerrycan for the pump in the middle bay behind the curtain
    bx = 0.85
    k.add("Enamel", s.lathe([(0.0, 0.0), (0.14, 0.0), (0.15, 0.02), (0.15, 0.42), (0.12, 0.5), (0.04, 0.53), (0.0, 0.53)], seg=24, loc=(bx, 0.02, 0.15)))
    k.add("Enamel", s.rcyl(0.145, 0.04, (bx, 0.02, 0.17), seg=18, r=0.008, bevel_seg=1))
    k.add("Metal", s.rcyl(0.022, 0.06, (bx, 0.02, 0.71), seg=10, r=0.004))
    k.add("Metal", torus(0.085, 0.008, 0.008, (bx, 0.02, 0.668), seg=16, minor=6))   # the guard collar, resting on the shoulder
    k.add("Rubber", s.tube([(bx, 0.02, 0.74), (bx + 0.05, 0.12, 0.82), (0.75, 0.22, 0.86), (0.7, 0.24, H + 0.06)], 0.008, res=1, segments_per=5))
    # the worktop: plywood with a galvanised sheet over, its front edge turned down, a lip up the wall
    k.add("Plywood", rb((L + 0.04, D + 0.03, 0.03), (0, -0.015, H - 0.015), r=0.004, seg=2))
    top = rb((L + 0.05, D + 0.04, 0.004), (0, -0.015, H + 0.002), r=0.0015)
    hole = s.rcyl(0.19, 0.2, (-0.02, -0.02, H), seg=28, r=0.0)
    k.add("Galv", s.boolean(top, hole))
    k.add("Galv", rb((L + 0.05, 0.004, 0.04), (0, -D / 2 - 0.037, H - 0.016), r=0.0015))
    k.add("Galv", rb((L + 0.05, 0.012, 0.09), (0, D / 2 - 0.004, H + 0.045), r=0.003))
    # the sink bowl, its rolled rim resting on the top
    k.add("Enamel", s.lathe([(0.0, -0.17), (0.12, -0.165), (0.17, -0.12), (0.19, -0.04), (0.2, 0.0), (0.215, 0.01), (0.212, 0.018),
                             (0.19, 0.012), (0.18, -0.03), (0.16, -0.11), (0.11, -0.152), (0.0, -0.157)], seg=22,
                            loc=(-0.02, -0.02, H + 0.004)))
    k.add("Dark", s.rcyl(0.025, 0.006, (-0.02, -0.02, H - 0.152), seg=12, r=0.001))
    # the hand pump: a cast body on a block behind the bowl, a spout over it, the lever up
    px, py = -0.02, 0.2
    k.add("Wood", rb((0.16, 0.14, 0.05), (px, py, H + 0.03), r=0.006))
    k.add("Metal", s.lathe([(0.0, 0.0), (0.05, 0.0), (0.052, 0.02), (0.04, 0.04), (0.042, 0.22), (0.05, 0.24), (0.05, 0.26), (0.03, 0.28), (0.0, 0.285)],
                           seg=18, loc=(px, py, H + 0.055)))
    k.add("Metal", s.tube([(px, py - 0.03, H + 0.2), (px, py - 0.12, H + 0.21), (px, py - 0.17, H + 0.17)], 0.016, res=1, segments_per=4,
                          radii=[1, 0.9, 0.8]))
    k.add("Metal", rb((0.012, 0.03, 0.06), (px, py + 0.03, H + 0.36), r=0.004))
    k.add("Metal", s.tube([(px, py + 0.0, H + 0.34), (px, py + 0.12, H + 0.46), (px, py + 0.2, H + 0.6)], 0.011, res=1, segments_per=4))
    k.add("Wood", s.rcyl(0.016, 0.1, (px, py + 0.22, H + 0.64), seg=10, r=0.004, rot=(-0.6, 0, 0)))
    k.add("Rubber", s.tube([(px + 0.03, py + 0.03, H + 0.07), (px + 0.1, py + 0.06, H + 0.02), (px + 0.12, py + 0.06, H - 0.1)], 0.01,
                           res=1, segments_per=4))
    bp.jerrycan(k, (0.1, 0.0, 0.149), yaw=0.0)
    # the camping stove: a graphite case, two burners with pan supports, the lid up as a windshield
    sx, sy = 0.75, -0.02
    zc = H + 0.004
    k.add("Graphite", rb((0.56, 0.3, 0.085), (sx, sy, zc + 0.0425), r=0.012, seg=2))
    k.add("Metal", rb((0.52, 0.26, 0.006), (sx, sy, zc + 0.086), r=0.003))
    k.add("Graphite", rb((0.56, 0.012, 0.28), (sx, sy + 0.15, zc + 0.23), r=0.006, rot=(-0.12, 0, 0)))   # the lid
    for sxx in (-1, 1):
        k.add("Graphite", rb((0.012, 0.3, 0.2), (sx + sxx * 0.28, sy + 0.03, zc + 0.16), r=0.004, taper=(1, 0.4)))  # side flaps
    for i, bxx in enumerate((sx - 0.13, sx + 0.13)):
        k.add("Dark", s.rcyl(0.045, 0.018, (bxx, sy - 0.01, zc + 0.095), seg=16, r=0.003, bevel_seg=1))
        k.add("Metal", torus(0.045, 0.004, 0.004, (bxx, sy - 0.01, zc + 0.106), seg=12, minor=4))
        for j in range(4):
            a = TAU * j / 4 + 0.785
            k.add("Metal", rb((0.07, 0.006, 0.012), (bxx + 0.055 * math.cos(a), sy - 0.01 + 0.055 * math.sin(a), zc + 0.112), r=0.0, rot=(0, 0, a)))
        k.add("Graphite", s.rcyl(0.016, 0.02, (bxx, sy - 0.16, zc + 0.045), axis="Y", seg=10, r=0.004, bevel_seg=1))
        k.add("Metal", rb((0.006, 0.008, 0.022), (bxx, sy - 0.171, zc + 0.045), r=0.001))
    # a pot on the left burner (a cooking pot is part of the kitchen's dressing, not a loose item)
    k.add("Enamel", s.lathe([(0.0, 0.0), (0.085, 0.0), (0.09, 0.01), (0.09, 0.11), (0.096, 0.115)], seg=20, loc=(sx - 0.13, sy - 0.01, zc + 0.117)))
    k.add("Metal", s.lathe([(0.0, 0.0), (0.095, 0.0), (0.08, 0.012), (0.02, 0.02), (0.01, 0.035), (0.0, 0.037)], seg=20, loc=(sx - 0.13, sy - 0.01, zc + 0.23)))
    # the wall shelf on brackets, the pot rail under it
    zsh = 1.55
    k.add("Wood", rb((1.5, 0.24, 0.028), (-0.3, D / 2 - 0.14, zsh), r=0.004, seg=2))
    for xb in (-0.95, 0.35):
        k.add("Metal", bp.angle_iron((xb, D / 2 - 0.02, H + 0.004), (xb, D / 2 - 0.02, zsh - 0.016), 0.03))   # an upright off the worktop
        k.add("Metal", bp.angle_iron((xb, D / 2 - 0.035, zsh - 0.016), (xb, D / 2 - 0.22, zsh - 0.016), 0.03, flip=math.pi))
        k.add("Metal", rod((xb, D / 2 - 0.02, zsh - 0.18), (xb, D / 2 - 0.2, zsh - 0.03), 0.006, 6))
    rnd = random.Random(11)
    for i in range(7):       # jars and tins on the shelf (food stores: dressing, not items)
        x = -0.95 + i * 0.2 + 0.04 * rnd.random()
        if i % 3 == 1:
            k.add("Glass", s.lathe([(0.0, 0.0), (0.045, 0.0), (0.047, 0.11), (0.035, 0.13), (0.0, 0.13)], seg=14, loc=(x, D / 2 - 0.14, zsh + 0.014)))
            k.add("Metal", s.rcyl(0.037, 0.022, (x, D / 2 - 0.14, zsh + 0.15), seg=12, r=0.003, bevel_seg=1))
        else:
            h = 0.11 if i % 2 else 0.16
            bp.tin(k, (x, D / 2 - 0.13, zsh + 0.014), 0.042, h, 14, int(x * 100))
    k.add("Metal", rod((-1.0, D / 2 - 0.13, 1.25), (-0.33, D / 2 - 0.13, 1.25), 0.008, 8))
    k.add("Metal", rod((-0.95, D / 2 - 0.13, 1.25), (-0.95, D / 2 - 0.03, 1.25), 0.008, 6))          # to the upright
    k.add("Metal", rod((-0.36, D / 2 - 0.13, 1.25), (-0.36, D / 2 - 0.13, zsh - 0.012), 0.004, 6))   # a wire hanger to the shelf
    for i, xp in enumerate((-0.84, -0.64, -0.47)):          # pots and a pan hanging on S-hooks
        rr = (0.085, 0.07, 0.11)[i]
        k.add("Metal", s.tube([(xp, D / 2 - 0.13, 1.255), (xp + 0.012, D / 2 - 0.145, 1.24), (xp, D / 2 - 0.13 - rr - 0.0, 1.21)], 0.0035, res=1, segments_per=3))
        if i == 2:     # a frying pan hanging flat by its handle
            k.add("Metal", rod((xp, D / 2 - 0.13 - rr, 1.21), (xp, D / 2 - 0.13 - rr, 1.15), 0.01, 8))
            k.add("Dark", s.place(s.lathe([(0.0, 0.0), (0.085, 0.0), (0.1, 0.035), (0.096, 0.04)], seg=20), (xp, D / 2 - 0.13 - rr + 0.02, 1.05), (math.pi / 2 - 0.1, 0, 0)))
        else:
            k.add("Enamel", s.lathe([(0.0, 0.0), (rr - 0.01, 0.0), (rr, 0.01), (rr, 0.12), (rr + 0.006, 0.125)], seg=18,
                                    loc=(xp, D / 2 - 0.13 - rr, 1.08)))
            k.add("Metal", rod((xp - rr, D / 2 - 0.13 - rr, 1.18), (xp - rr - 0.01, D / 2 - 0.13 - rr, 1.21), 0.005, 6))
            k.add("Metal", rod((xp + rr, D / 2 - 0.13 - rr, 1.18), (xp + rr + 0.01, D / 2 - 0.13 - rr, 1.21), 0.005, 6))
    k.export("bunker_kitchen")


def bunker_string_lights():
    """A string of warm bulbs: a rubber flex sagging between two ceiling hooks 5 m apart (the hooks at 2.6 m, the
    middle down to 2.3 m), eleven little bulbs in bakelite holders hanging from it on short tails. Origin under the
    middle; the hooks at x = ±2.5. From 3–5 m: a sagging line of warm dots."""
    k = bp.Kit()
    a, b = (-2.5, 0.0, 2.62), (2.5, 0.0, 2.62)
    pts = catenary(a, b, 0.3, n=16)
    k.add("Rubber", s.tube(pts, 0.004, res=1, segments_per=3))
    for p in (a, b):
        k.add("Dark", s.rcyl(0.025, 0.012, (p[0], p[1], 2.69), seg=10, r=0.003))
        k.add("Metal", s.tube([(p[0], p[1], 2.69), (p[0], p[1], 2.64), (p[0] + (0.02 if p[0] < 0 else -0.02), p[1], 2.62)], 0.003, res=1, segments_per=3))
    n = 11
    for i in range(n):
        t = (i + 0.5) / n
        x = -2.5 + 5.0 * t
        z = 2.62 - 0.3 * 4 * t * (1 - t)
        k.add("Rubber", rod((x, 0, z + 0.002), (x, 0, z - 0.05), 0.0025, 5))
        k.add("Graphite", s.lathe([(0.0, 0.03), (0.012, 0.028), (0.013, 0.0), (0.011, -0.005)], seg=10, loc=(x, 0, z - 0.08)))
        k.add("Glow", s.lathe([(0.008, 0.0), (0.02, -0.015), (0.022, -0.03), (0.014, -0.05), (0.0, -0.055)], seg=10, loc=(x, 0, z - 0.083)))
    k.export("bunker_string_lights")


def bunker_rug():
    """A worn round rug Ø 3.2 m: a braided rag rug, thicker rings showing as soft ridges, the edge frayed and uneven,
    9 mm thick with a rolled bound edge, one side kicked up. From 3–5 m: a soft round island under the seats round the stove."""
    k = bp.Kit()
    rnd = random.Random(7)
    seg, radii = 56, [0.4, 0.8, 1.1, 1.3, 1.45, 1.53, 1.58]
    lift_a = 0.7                     # the corner kicked up
    bm = bmesh.new()
    centre = bm.verts.new((0, 0, 0.009))
    rings = []
    for r in radii:
        row = []
        for i in range(seg):
            a = TAU * i / seg
            rr = r + (0.015 * (rnd.random() - 0.5) if r > 1.5 else 0.0)
            da = math.atan2(math.sin(a - lift_a), math.cos(a - lift_a))
            lift = rug_lift(rr, da)
            row.append(bm.verts.new((rr * math.cos(a), rr * math.sin(a), 0.009 + lift)))
        rings.append(row)
    for i in range(seg):
        bm.faces.new((centre, rings[0][i], rings[0][(i + 1) % seg]))
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(seg):
            bm.faces.new((r0[i], r1[i], r1[(i + 1) % seg], r0[(i + 1) % seg]))
    bm.normal_update()
    for f in bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.009)
    k.add("Fabric", bm)
    # the rolled, bound edge (it rides up with the kicked corner)
    edge = []
    for i in range(seg + 1):
        a = TAU * i / seg
        da = math.atan2(math.sin(a - lift_a), math.cos(a - lift_a))
        lift = rug_lift(1.58, da)
        edge.append((1.585 * math.cos(a), 1.585 * math.sin(a), 0.006 + lift))
    k.add("Fabric", s.tube(edge, 0.0075, res=1, segments_per=1, smooth=False))
    for r in (0.6, 1.2):             # the braid's coils show as soft ridges
        k.add("Fabric", torus(r, 0.02, 0.003, (0, 0, 0.0095), seg=40, minor=4))
    # frayed tufts at the edge
    for i in range(36):
        a = TAU * i / 36 + 0.05 * rnd.random()
        if abs(math.atan2(math.sin(a - lift_a), math.cos(a - lift_a))) < 0.5:
            continue
        r = 1.6 + 0.004
        k.add("Fabric", rb((0.05 + 0.03 * rnd.random(), 0.008, 0.003), (r * math.cos(a), r * math.sin(a), 0.003), r=0.0, rot=(0, 0, a + 0.3 * (rnd.random() - 0.5))))
    k.export("bunker_rug")


MODELS = [bunker_stove, bunker_seat_car, bunker_seat_office, bunker_seat_crate, bunker_seat_stool, bunker_seat_sofa,
          bunker_seat_tyres, bunker_seat_folding, bunker_seat_bucket, bunker_long_table, bunker_kitchen,
          bunker_string_lights, bunker_rug]

if __name__ == "__main__":
    bp.run(MODELS)
