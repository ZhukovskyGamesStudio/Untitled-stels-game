"""The AI's server room (Docs/BunkerCamp.md §2): the AI has no body — its core is the sealed brain box of a captured
facility robot with its sensor head still on a cable, wired into scrap computers. Amber is its colour (lit parts are only
`Screen` and `Amber`); many cables converge on it. No face: the sensor head has one hooded slit, never a pair of eyes.

Stages (camp stage 0-3, the builder adds modules):
  0  bunker_ai_core      the workbench with the core, its sensor head, a CRT, a loudspeaker, a keyboard
  1  bunker_ai_rack      a rack of scrap computers (one at stage 1, a second at stage 2), bunker_ai_camera in the rooms
  2  bunker_ai_monitors  six small CRTs on a plywood shelf over the bench; bunker_ai_tape — the tape-drive cabinet beside
  3  bunker_ai_cabinet   replaces bunker_ai_core: the core under a glass cabinet with a copper cooling loop, the sensor head
                         on a jointed arm looking down at the room (same bench, same origin, the CRT in place, no keyboard)
  -  bunker_ai_camera    the AI's eye on a wall (every room); bunker_ai_speaker — a horn loudspeaker on a wall bracket

The bench pieces (core, monitors, cabinet) share one origin: the bench's middle on the floor, the wall at y = +0.46.
Wall pieces stand at their mounting height above the floor origin; their wall plane is in each docstring.

Helpers here (crt, keyboard, ribbon, bundle, slotted angle, horn, sensor head) are imported by bunker_ops.py.

    blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_ai.py -- <root> [names]
"""
import math
import os
import sys

import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_parts as bp  # noqa: E402
import shapes as s  # noqa: E402

WALL = 0.46          # the wall plane behind the bench pieces
BENCH_Y = 0.07       # the bench's middle line (depth 0.7: front -0.28, back 0.42)
TOP = 0.9            # the bench top


# --------------------------------------------------------------------------- small geometry helpers

def tf(bms, loc=(0, 0, 0), rot=(0, 0, 0)):
    """Rotate (Euler XYZ about the local origin) and move a list of bmeshes built in local coordinates."""
    out = []
    for b in bms:
        if isinstance(b, (list, tuple)):
            out += tf(b, loc, rot)
        elif b is not None:
            out.append(s.place(b, loc, rot))
    return out


def _catmull(points, n):
    """n+1 points along a Catmull-Rom spline through `points` (ends clamped)."""
    P = [Vector(p) for p in points]
    P = [P[0] + (P[0] - P[1]) * 0.01] + P + [P[-1] + (P[-1] - P[-2]) * 0.01]
    spans = len(P) - 3
    out = []
    for i in range(n + 1):
        t = i / n * spans
        j = min(int(t), spans - 1)
        u = t - j
        p0, p1, p2, p3 = P[j], P[j + 1], P[j + 2], P[j + 3]
        out.append(0.5 * ((2 * p1) + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (-p0 + 3 * p1 - 3 * p2 + p3) * u ** 3))
    return out


def ribbon(points, width, thick=0.002, side=(1, 0, 0), n=9):
    """A flat band through points (a ribbon cable, a paper slip): its width lies along `side` projected off the path."""
    pts = _catmull(points, n)
    sd = Vector(side).normalized()
    bm = bmesh.new()
    rows = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, n)] - pts[max(i - 1, 0)]).normalized()
        w = sd - t * sd.dot(t)
        if w.length < 1e-4:
            w = Vector((0, 0, 1)) - t * t.z
        w.normalize()
        rows.append((bm.verts.new(p - w * width / 2), bm.verts.new(p + w * width / 2)))
    for (a, b), (c, d) in zip(rows, rows[1:]):
        bm.faces.new((a, b, d, c))
    bm.normal_update()   # solidify offsets along the face normals: without them it adds no thickness
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=thick)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def frame_at(pts, i):
    t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
    side = t.cross(Vector((0, 0, 1)))
    if side.length < 0.2:
        side = t.cross(Vector((1, 0, 0)))
    side.normalize()
    return t, side, side.cross(t).normalized()


def bundle(k, points, n=4, r=0.007, spread=None, name="Rubber", ties=3, tie_name="Dark"):
    """A bundle of n cables along a path (each offset round the path), zip ties at `ties` points along it."""
    spread = spread if spread is not None else r * 1.6
    pts = _catmull(points, max(6, len(points) * 3))
    offs = [(0.0, 0.0)] if n == 1 else [(spread * math.cos(TAU * j / n), spread * math.sin(TAU * j / n)) for j in range(n)]
    for j, (ox, oy) in enumerate(offs):
        path = []
        for i, p in enumerate(points):
            ii = min(len(pts) - 1, round(i / max(1, len(points) - 1) * (len(pts) - 1)))
            _, sd, up = frame_at(pts, ii)
            path.append(Vector(p) + sd * ox + up * oy)
        k.add(name, cable([tuple(q) for q in path], r * (0.85 + 0.3 * ((j * 37) % 5) / 4), sides=5, per=2))
    for m in range(ties):
        i = int((m + 1) / (ties + 1) * (len(pts) - 1))
        t, _, _ = frame_at(pts, i)
        k.add(tie_name, bp.rod(pts[i] - t * 0.005, pts[i] + t * 0.005, spread + r + 0.0025, 6))


TAU = 2 * math.pi


def cable(points, radius, res=None, smooth=True, segments_per=None, sides=6, per=3, caps=True):
    """A cheap round cable/pipe: a `sides`-gon swept along a Catmull-Rom path (per samples a span) with parallel transport.
    smooth=False runs straight between the points (a bent pipe). The signature takes s.tube's keywords."""
    pts = _catmull(points, max(2, (len(points) - 1) * per)) if smooth and len(points) > 2 else [Vector(p) for p in points]
    bm = bmesh.new()
    t0 = (pts[1] - pts[0]).normalized()
    nrm = t0.cross(Vector((0, 0, 1)))
    if nrm.length < 0.2:
        nrm = t0.cross(Vector((1, 0, 0)))
    nrm.normalize()
    rings, prev = [], t0
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        nrm = prev.rotation_difference(t) @ nrm
        prev = t
        b2 = t.cross(nrm).normalized()
        rings.append([bm.verts.new(p + (nrm * math.cos(TAU * j / sides) + b2 * math.sin(TAU * j / sides)) * radius) for j in range(sides)])
    for a, b in zip(rings, rings[1:]):
        for j in range(sides):
            bm.faces.new((a[j], a[(j + 1) % sides], b[(j + 1) % sides], b[j]))
    if caps:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def lens(r, loc, axis="-Y", seg=8):
    """A small domed lamp lens (cheap: ~30 tris) facing `axis`."""
    return s.place(s.lathe([(r, 0.0), (r * 0.75, r * 0.45), (0.0, r * 0.6)], seg=seg), loc, s._axis_rot(axis))


def pip(k, loc, r=0.006, axis="-Y"):
    """The AI's status lamp (cheap): an amber dome in a graphite bezel ring, facing `axis` (-Y or Z)."""
    d = Vector({"-Y": (0, -1, 0), "Z": (0, 0, 1), "X": (1, 0, 0), "-X": (-1, 0, 0)}[axis])
    k.add("Graphite", s.place(s.rcyl(r * 1.6, 0.008, (0, 0, 0), seg=8, r=0.0), Vector(loc), s._axis_rot(axis)))
    k.add("Amber", lens(r, tuple(Vector(loc) + d * 0.004), axis))


def prism(profile_yz, x0, x1, r=0.01, seg=2):
    """An extruded profile: a polygon in the YZ plane (counter-clockwise seen from +X) from x0 to x1, edges rounded."""
    bm = bmesh.new()
    a = [bm.verts.new((x0, y, z)) for y, z in profile_yz]
    b = [bm.verts.new((x1, y, z)) for y, z in profile_yz]
    m = len(a)
    bm.faces.new(list(reversed(a)))
    bm.faces.new(b)
    for i in range(m):
        bm.faces.new((a[i], a[(i + 1) % m], b[(i + 1) % m], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if r > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=r, offset_type="OFFSET", segments=seg, profile=0.5,
                        affect="EDGES", clamp_overlap=True)
    return bm


# --------------------------------------------------------------------------- pre-war electronics

def crt(k, loc, w=0.36, yaw=0.0, case="Composite", lamp=True, tilt=0.0):
    """A pre-war CRT monitor (cheap: ~600 tris): a radiused front shell, a tapered tube housing, the domed amber screen
    sitting back in a graphite bezel, two knobs, vent slots, a swivel foot. loc = the middle of its foot on the surface."""
    h = w * 0.8
    zc = 0.035 + h / 2
    yf = -0.15 * w
    sa, sb = w * 0.37, h * 0.36
    g = []
    sh = s.rbox((w, 0.3 * w, h), (0, 0, zc), r=w * 0.06, seg=2)
    k.add(case, tf([sh, s.loft([(0.08 * w, 0.45 * w, 0.37 * w, 4), (0.62 * w, 0.27 * w, 0.22 * w, 3)], seg=16, axis="Y", loc=(0, 0, zc + 0.01 * w))],
                   loc, (tilt, 0, yaw)))
    g.append(s.rbox((2 * sa + 0.08 * w, 0.014, 2 * sb + 0.08 * w), (0, yf - 0.004, zc + 0.02 * w), r=0.004, seg=1))
    k.add("Screen", tf([s.loft([(0, sa, sb, 4), (0.006, sa * 0.97, sb * 0.96, 4), (0.011, sa * 0.88, sb * 0.86, 4)], seg=20, axis="-Y",
                               loc=(0, yf - 0.006, zc + 0.02 * w))], loc, (tilt, 0, yaw)))
    for sx in (-1, 1):      # the bezel lip stands proud of the screen: the screen reads as set back
        g.append(s.rbox((0.03 * w, 0.012, 2 * sb + 0.08 * w), (sx * (sa + 0.025 * w), yf - 0.016, zc + 0.02 * w), r=0.0, seg=1))
    for sz in (-1, 1):
        g.append(s.rbox((2 * sa + 0.02 * w, 0.0118, 0.03 * w), (0, yf - 0.016, zc + 0.02 * w + sz * (sb + 0.025 * w)), r=0.0, seg=1))
    for i in range(2):
        g.append(s.rcyl(0.012 * w / 0.36, 0.014, (w * (0.3 + i * 0.07), yf - 0.004, zc - h * 0.42), axis="-Y", seg=8, r=0.0))
    g.append(s.rbox((w * 0.5, w * 0.42, 0.024), (0, 0.04 * w, 0.012), r=0.006, seg=1))
    g.append(s.rcyl(w * 0.16, 0.016, (0, 0.04 * w, 0.03), seg=10, r=0.0))
    k.add("Graphite", tf(g, loc, (tilt, 0, yaw)))
    k.add("Dark", tf([s.rbox((w * 0.55, 0.012, 0.004), (0, 0.06 * w + i * 0.03 * w, zc + h / 2 + 0.001), r=0.0, seg=1) for i in range(4)],
                     loc, (tilt, 0, yaw)))
    if lamp:
        x, y, z = loc
        c, sn = math.cos(yaw), math.sin(yaw)
        lx, lz = -w * 0.38, zc - h * 0.42
        pip(k, (x + lx * c - (yf - 0.004) * sn, y + lx * sn + (yf - 0.004) * c, z + lz), 0.005)


def keyboard(k, loc, yaw=0.0, w=0.44, d=0.17, rows=4, cols=13, case="Graphite", keys="Composite", tilt=0.07):
    """A console keyboard (part of the console, `Keys` in the contract sense): a wedge case with plain key blocks."""
    g = [s.rbox((w, d, 0.03), (0, 0, 0.016), r=0.008, seg=2, taper=(1, 0.88))]
    kk = []
    pitch = (w - 0.04) / cols
    for r_ in range(rows):
        for c in range(cols):
            kk.append(s.rbox((pitch * 0.82, 0.024, 0.014), (-w / 2 + 0.02 + pitch * (c + 0.5) + (r_ % 2) * 0.004,
                                                            -d / 2 + 0.035 + r_ * 0.03, 0.032 + r_ * 0.002), r=0.0, seg=1))
    kk.append(s.rbox((pitch * 6, 0.022, 0.012), (0, -d / 2 + 0.008 + 0.0, 0.031), r=0.0, seg=1))
    k.add(case, tf(g, loc, (tilt, 0, yaw)))
    k.add(keys, tf(kk, loc, (tilt, 0, yaw)))


def scrap_tower(k, loc, yaw=0.0, lying=False, name="Enamel"):
    """A scavenged beige PC tower (painted steel case): a front bezel with drive bays, a vent, an amber activity pip."""
    w, d, h = 0.19, 0.42, 0.40
    parts = {name: [s.rbox((w, d, h), (0, 0, h / 2), r=0.008, seg=2),
                    s.rbox((w + 0.006, 0.03, h + 0.004), (0, -d / 2 + 0.01, h / 2), r=0.01, seg=2)],
             "Dark": [s.rbox((w * 0.78, 0.01, 0.042), (0, -d / 2 - 0.006, h - 0.05 - i * 0.05), r=0.0, seg=1) for i in range(2)]
             + [s.rbox((w * 0.6, 0.008, 0.006), (0, -d / 2 - 0.006, 0.06 + i * 0.016), r=0.0, seg=1) for i in range(4)],
             "Graphite": [s.rcyl(0.008, 0.008, (0.05, -d / 2 - 0.008, 0.2), axis="Y", seg=10, r=0.001, bevel_seg=1)],
             "Amber": [lens(0.005, (0.05, -d / 2 - 0.011, 0.2))]}
    for nm, bms in parts.items():
        if lying:   # turned onto its side: the old bottom faces +X, it rests on loc
            bms = tf(bms, (-h / 2, 0, w / 2), (0, math.pi / 2, 0))
        k.add(nm, tf(bms, loc, (0, 0, yaw)))


def rack_unit(k, loc, w=0.44, d=0.36, h=0.09, pips=6, name="Metal"):
    """A 19-inch rack unit (scavenged): a steel box, rack ears, a dark face with a row of amber activity pips."""
    x, y, z = loc
    k.add(name, s.rbox((w, d, h), (x, y, z + h / 2), r=0.004, seg=1))
    k.add("Dark", s.rbox((w - 0.02, 0.01, h - 0.016), (x, y - d / 2 - 0.002, z + h / 2), r=0.002, seg=1))
    for sx in (-1, 1):
        k.add(name, s.rbox((0.03, 0.006, h), (x + sx * (w / 2 + 0.012), y - d / 2 + 0.002, z + h / 2), r=0.002, seg=1))
    for i in range(pips):
        pip(k, (x - w * 0.36 + i * 0.026, y - d / 2 - 0.01, z + h * 0.62), 0.0042)
    k.add("Graphite", s.rbox((w * 0.3, 0.008, h * 0.3), (x + w * 0.22, y - d / 2 - 0.005, z + h * 0.45), r=0.0015, seg=1))


def prewar_module(k, loc, w=0.4, d=0.34, h=0.24, strip=True):
    """A pre-war computing module pulled from a facility: an off-white composite shell, graphite bands, an amber strip."""
    x, y, z = loc
    k.add("Composite", s.rbox((w, d, h), (x, y, z + h / 2), r=0.05, seg=3))
    for sx in (-1, 1):
        k.add("Graphite", s.rbox((0.045, d + 0.008, h + 0.008), (x + sx * (w / 2 - 0.06), y, z + h / 2), r=0.052, seg=2))
    k.add("Graphite", s.rbox((w * 0.42, 0.012, h * 0.34), (x, y - d / 2 - 0.001, z + h * 0.56), r=0.006, seg=1))
    if strip:
        k.add("Amber", s.rbox((w * 0.3, 0.008, 0.012), (x, y - d / 2 - 0.007, z + h * 0.6), r=0.003, seg=1))


def slotted_upright(k, x, y, z0, z1, flip=0.0, name="Metal", w=0.04, slots_x=None, pitch=0.15):
    """A slotted-angle upright (the shelving kit's punched L-bar) on a foot plate. flip turns the L: 0 — its corner
    toward (-X, -Y), pi/2 — (+X, -Y), pi — (+X, +Y), -pi/2 — (-X, +Y). slots_x: x of a column of dark slots on the
    front (-Y) leg (the punched holes; only where the eye looks)."""
    k.add(name, bp.angle_iron((x, y, z0), (x, y, z1), w, 0.0025, flip))
    k.add("Dark", s.rbox((0.05, 0.05, 0.008), (x, y, z0 + 0.004), r=0.0, seg=1))
    if slots_x is not None:
        k.add("Dark", [s.rbox((0.012, 0.004, 0.04), (slots_x, y - w / 2 - 0.001, z0 + 0.06 + i * pitch), r=0.0, seg=1)
                       for i in range(int((z1 - z0 - 0.08) / pitch))])


def mixed_uprights(k, x0, x1, y0, y1, h):
    """The four corners of a scrap shelving unit, each from what was to hand: a punched slotted angle (front left), a
    square steel tube (front right), a slotted angle (back right) and a sawn timber post (back left), bolted through."""
    slotted_upright(k, x0, y0, 0.0, h, 0.0, slots_x=x0 + 0.008)
    k.add("Metal", s.rbox((0.04, 0.04, h), (x1 + 0.0, y0 + 0.0, h / 2), r=0.004, seg=1))
    k.add("Dark", s.rbox((0.05, 0.05, 0.008), (x1, y0, 0.004), r=0.0, seg=1))
    slotted_upright(k, x1, y1, 0.0, h, math.pi)
    k.add("Wood", s.rbox((0.05, 0.07, h + 0.03), (x0 - 0.005, y1, (h + 0.03) / 2), r=0.005, seg=1, rot=(0.0, 0.004, 0)))
    k.add("Dark", bp.bolts_hex([(x0 - 0.031, y1, z) for z in (0.12, 0.64, 1.16, 1.64)], 0.008, 0.006, "-X"))


def horn(k, loc, yaw=0.0, tilt=-0.2, mouth=0.16, length=0.32, name="Galv", seg=26):
    """A re-entrant PA horn: a flared galvanised bell with a rolled rim folding back to the throat, a phase plug inside,
    the driver can behind. loc = the driver's back; the horn points along -Y turned by yaw/tilt."""
    L, R = length, mouth
    prof = [(0.0, -0.005), (0.06, 0.0), (0.062, 0.04), (0.07, 0.12), (0.1, 0.22), (R - 0.01, L - 0.006), (R + 0.006, L),
            (R + 0.004, L + 0.008), (R - 0.012, L + 0.002), (0.085, 0.24), (0.05, 0.17), (0.0, 0.15)]
    bell = s.lathe(prof, seg=seg, axis="-Y")
    ds = max(12, int(seg * 0.77))
    drv = [s.rcyl(0.07, 0.11, (0, 0.045, 0), axis="Y", seg=ds, r=0.008), s.rcyl(0.073, 0.012, (0, 0.01, 0), axis="Y", seg=ds, r=0.003)]
    for i in range(3 if seg > 20 else 1):
        drv.append(s.rcyl(0.073, 0.008, (0, 0.03 + i * 0.022, 0), axis="Y", seg=ds, r=0.002, bevel_seg=1))
    plug = s.lathe([(0.0, 0.13), (0.03, 0.15), (0.0, 0.22)], seg=12, axis="-Y")
    k.add(name, tf([bell], loc, (tilt, 0, yaw)))
    k.add("Graphite", tf(drv, loc, (tilt, 0, yaw)))
    k.add("Dark", tf([plug], loc, (tilt, 0, yaw)))


def sensor_head(k, loc, rot=(0, 0, 0), neck=True):
    """The captured robot's sensor head: a composite shell lofted front to back, a graphite band, a graphite hood
    overhanging one wide slit (the amber sensor line under a glass cover) — one slit, no pair of eyes. A side
    mic grille, a neck collar with severed bolts underneath. loc = the bottom of the neck collar; faces -Y."""
    shell = s.loft([(-0.11, 0.07, 0.055, 2.5), (-0.06, 0.115, 0.08, 3), (0.04, 0.12, 0.085, 3.2), (0.10, 0.105, 0.07, 3.6),
                    (0.115, 0.09, 0.058, 3.6)], seg=22, axis="-Y", loc=(0, 0.0, 0.13))
    band = s.loft([(-0.05, 0.121, 0.086, 3), (-0.02, 0.121, 0.086, 3)], seg=24, axis="-Y", loc=(0, 0.0, 0.13))
    hood = s.loft([(0.06, 0.122, 0.04, 6), (0.135, 0.115, 0.03, 6)], seg=20, axis="-Y", loc=(0, 0.0, 0.17))
    bm = s.rbox((0.2, 0.03, 0.05), (0, -0.112, 0.128), r=0.012, seg=1)       # the sensor bar across the face
    g = [band, hood, bm, s.rcyl(0.05, 0.05, (0, 0.0, 0.035), seg=14, r=0.006, bevel_seg=1),       # the neck collar
         s.rcyl(0.062, 0.014, (0, 0.0, 0.012), seg=14, r=0.003, bevel_seg=1)]
    g += [s.rcyl(0.007, 0.012, (0.05 * math.cos(a), 0.05 * math.sin(a), 0.004), seg=6, r=0.0)
          for a in (0.4, 2.0, 3.6, 5.2)]
    g.append(s.rbox((0.012, 0.06, 0.04), (0.122, -0.01, 0.13), r=0.004, seg=1))      # the side mic grille
    dark = [s.rbox((0.004, 0.05, 0.004), (0.1295, -0.01, 0.116 + i * 0.008), r=0.0, seg=1) for i in range(4)]
    k.add("Composite", tf([shell], loc, rot))
    k.add("Graphite", tf(g, loc, rot))
    k.add("Dark", tf(dark, loc, rot))
    k.add("Amber", tf([s.rbox((0.16, 0.01, 0.012), (0, -0.124, 0.128), r=0.004, seg=1)], loc, rot))
    k.add("Glass", tf([s.rbox((0.175, 0.006, 0.026), (0, -0.128, 0.128), r=0.005, seg=1)], loc, rot))


def bench_core_common(k, cabinet=False):
    """The terminal bench shared by stage 0 (bunker_ai_core) and stage 3 (bunker_ai_cabinet): an angle-iron bench, a
    rusty steel heat mat, the CRT and keyboard, the loudspeaker cabinet (stage 0), a car battery and a scrap power supply on the
    shelf, the power lead up the back leg."""
    bp.bench(k, -0.8, 0.8, BENCH_Y, depth=0.7, h=TOP)
    bundle(k, [(0.72, 0.42, 0.03), (0.74, 0.4, 0.5), (0.72, 0.4, 0.85), (0.6, 0.3, TOP + 0.02)], n=1, r=0.007, ties=2)   # the power lead
    k.add("Rust", s.rbox((0.78, 0.5, 0.003), (-0.02, BENCH_Y + 0.06, TOP + 0.0005), r=0.001, seg=1, rot=(0, 0, 0.03)))
    crt(k, (0.56, 0.08, TOP), w=0.36, yaw=0.22)
    if not cabinet:   # at stage 3 the AI needs no keyboard: it talks
        keyboard(k, (0.4, -0.19, TOP), yaw=0.12, d=0.15, rows=3, cols=12)
    if not cabinet:   # the loudspeaker cabinet (a scavenged hi-fi box): wood, a cone in its rubber surround
        sx, sy = -0.66, 0.24
        k.add("Wood", s.rbox((0.2, 0.18, 0.3), (sx, sy, TOP + 0.15), r=0.006, seg=1))
        k.add("Rubber", s.lathe([(0.0, -0.002), (0.075, 0.0), (0.078, 0.012), (0.06, 0.016)], seg=14, axis="-Y", loc=(sx, sy - 0.09, TOP + 0.13)))
        k.add("Dark", s.lathe([(0.066, 0.007), (0.03, 0.025), (0.018, 0.028), (0.0, 0.03)], seg=12, axis="-Y", loc=(sx, sy - 0.09, TOP + 0.13)))
        k.add("Dark", s.rcyl(0.02, 0.012, (sx, sy - 0.095, TOP + 0.255), axis="-Y", seg=10, r=0.002))
        k.add("Rubber", cable([(sx + 0.05, sy + 0.09, TOP + 0.08), (sx + 0.1, sy + 0.14, TOP + 0.02), (-0.76, 0.3, TOP + 0.03), (-0.897, 0.24, 1.08)],
                               0.004, res=1, smooth=True, segments_per=5))
    if cabinet:   # stage 3 runs off the reactor: the battery and its supply are gone
        return
    # a car battery on the lower shelf feeding a scrap power supply
    k.add("Dark", s.rbox((0.28, 0.18, 0.19), (-0.4, 0.1, 0.23 + 0.095), r=0.01, seg=1))
    k.add("Rubber", [s.rcyl(0.012, 0.03, (-0.4 + sx_ * 0.1, 0.06, 0.43), seg=10, r=0.003) for sx_ in (-1, 1)])


TZ = 2.28    # the wall cable tray over the bench
BOX_Z = TZ - 0.16   # the junction box under the tray's left end, where the mainframe's loom enters


def cable_tray(k, x0=-1.0, x1=1.0):
    """A galvanised ladder tray on the wall over the bench (rails 0.06 m deep, rungs, four wall hangers: a flat bar to
    the wall with a diagonal strut) heaped over its rails with the trunk line from the rooms — eight fat cables in two
    layers, strapped, every camera and speaker in the bunker wired back to here; at the left end they bend down into the
    junction box over the mainframe, at the right end two drop out over the edge toward the rack."""
    y = WALL - 0.1
    for dy in (-0.085, 0.085):
        k.add("Galv", s.rbox((x1 - x0, 0.006, 0.06), ((x0 + x1) / 2, y + dy, TZ + 0.022), r=0.002, seg=1))
    hang = (x0 + 0.3, -0.1, 0.4, x1 - 0.1)
    k.add("Galv", [s.rbox((0.03, 0.17, 0.008), (xx, y, TZ - 0.006), r=0.002, seg=1) for xx in hang + (x0 + 0.06, -0.4, 0.15, 0.65)])
    for xx in hang:   # wall hangers, each under a rung
        k.add("Metal", s.rbox((0.035, 0.2, 0.006), (xx, WALL - 0.1, TZ - 0.012), r=0.0, seg=1))
        k.add("Metal", s.rbox((0.035, 0.006, 0.22), (xx, WALL - 0.003, TZ - 0.11), r=0.0, seg=1))
        k.add("Metal", bp.rod((xx, WALL - 0.005, TZ - 0.19), (xx, WALL - 0.17, TZ - 0.016), 0.008, 6))
    lay = ((-0.06, 0.02), (-0.02, 0.02), (0.02, 0.02), (0.06, 0.02), (-0.045, 0.054), (-0.005, 0.056), (0.035, 0.054), (0.0, 0.088))
    for j, (dy, dz) in enumerate(lay):
        p = [(x0 + 0.12, y + dy, TZ + dz), (x0 * 0.4, y + dy * 0.9, TZ + dz + 0.004), (x1 * 0.4, y + dy * 1.05, TZ + dz), (x1 - 0.05, y + dy, TZ + dz)]
        if j < 5:   # into the junction box at the left end
            p = [(-1.03 + 0.015 * j, WALL - 0.06 + 0.004 * j, BOX_Z + 0.118), (-1.03 + 0.015 * j, y + dy * 0.6, TZ + dz * 0.6)] + p
        if j in (5, 7):   # out over the right end, hanging down
            p = p + [(x1 + 0.04, y + dy, TZ + dz - 0.02), (x1 + 0.07, y + dy, TZ - 0.12)]
        k.add("Rubber", cable(p, 0.018, sides=6, per=2))
    k.add("Dark", [s.rbox((0.012, 0.19, 0.12), (xx, y, TZ + 0.05), r=0.004, seg=1) for xx in (-0.45, 0.25)])   # straps over the heap


MF = (-1.25, 0.14)       # the mainframe's middle on the floor, left of the bench
MF_W, MF_D, MF_H = 0.7, 0.6, 1.5
MF_TOP = 0.06 + MF_H     # its body's top (over the plinth)


def mainframe(k, stage3=False):
    """The AI's body: a salvaged facility mainframe cabinet (0.7 x 0.6 x 1.5 m on a graphite plinth) standing on the
    floor left of the bench. An off-white composite case with radiused edges; at head height a big amber window
    (0.5 x 0.24 m, lit) behind four louvres in a deep graphite bezel, below it a recessed bay of six graphite modules with
    amber pips, a vent grille at the foot; on top a cooling stack of three fans facing the room. Stage 3 adds modules
    bolted into the bay's gaps. Returns the case's front y."""
    cx, cy = MF
    yf = cy - MF_D / 2
    k.add("Graphite", s.rbox((MF_W - 0.04, MF_D - 0.04, 0.06), (cx, cy, 0.03), r=0.006, seg=1))
    k.add("Composite", s.rbox((MF_W, MF_D, MF_H), (cx, cy, 0.06 + MF_H / 2), r=0.035, seg=2))
    zw = 1.22
    k.add("Graphite", s.rbox((0.58, 0.03, 0.32), (cx, yf + 0.008, zw), r=0.014, seg=1))          # the window's bezel
    k.add("Screen", s.rbox((0.5, 0.012, 0.24), (cx, yf - 0.012, zw), r=0.008, seg=1))
    k.add("Graphite", [s.rbox((0.52, 0.014, 0.014), (cx, yf - 0.022, zw + dz), r=0.0, seg=1) for dz in (-0.075, -0.025, 0.025, 0.075)])
    # the module bay
    k.add("Dark", s.rbox((0.6, 0.012, 0.66), (cx, yf - 0.002, 0.68), r=0.004, seg=1))
    slots = [(-0.15, 0.92), (0.15, 0.92), (-0.15, 0.76), (0.15, 0.6), (-0.15, 0.44), (0.15, 0.44)]
    if stage3:
        slots += [(0.15, 0.76), (-0.15, 0.6)]
    k.add("Graphite", [s.rbox((0.27, 0.03, 0.13), (cx + dx, yf - 0.018, z), r=0.004, seg=1) for dx, z in slots])
    k.add("Amber", [lens(0.008, (cx + dx + 0.09, yf - 0.034, z + 0.03)) for dx, z in slots])
    k.add("Dark", [s.rbox((0.56, 0.012, 0.012), (cx, yf - 0.004, 0.12 + i * 0.03), r=0.0, seg=1) for i in range(4)])   # the foot vent
    # the cooling stack on top: three fans facing the room
    st = MF_TOP
    sy = cy - 0.06
    k.add("Graphite", s.rbox((0.64, 0.42, 0.22), (cx, sy, st + 0.11), r=0.012, seg=1))
    k.add("Dark", s.rbox((0.6, 0.38, 0.014), (cx, sy, st + 0.007), r=0.0, seg=1))
    for dx in (-0.2, 0.0, 0.2):
        k.add("Dark", s.rcyl(0.088, 0.012, (cx + dx, sy - 0.21, st + 0.11), axis="Y", seg=14, r=0.0))
        k.add("Graphite", s.rcyl(0.025, 0.02, (cx + dx, sy - 0.215, st + 0.11), axis="Y", seg=10, r=0.003, bevel_seg=1))
        k.add("Metal", [s.rbox((0.18, 0.006, 0.008), (cx + dx, sy - 0.222, st + 0.11), r=0.0, seg=1, rot=(0, a, 0)) for a in (0.785, -0.785)])
    bp.tape(k, (cx - 0.22, yf - 0.0004, 1.45), 0.04, 0.16, (0, -0.12, 0))
    k.add("Paper", s.rbox((0.09, 0.0012, 0.03), (cx - 0.22, yf - 0.0014, 1.45), r=0.0, seg=1, rot=(0, -0.12, 0)))
    return yf


def mainframe_cables(k, floor_trunk=True, through=0.0):
    """The cables that make the mainframe the heart: the fat sleeved loom out of its top, straight up into the junction
    box under the tray's left end; a ribbon cable across the bench's back to the terminal CRT; a trunk to the floor toward
    the rack. `through` — the housing roof the loom passes (stage 3), 0 for none."""
    cx, cy = MF
    lp = [(-1.04, 0.33, MF_TOP - 0.01), (-1.03, 0.35, MF_TOP + 0.12), (-1.01, WALL - 0.055, BOX_Z - 0.3), (-1.0, WALL - 0.055, BOX_Z - 0.13)]
    k.add("Rubber", cable(lp, 0.034, sides=8, per=3))
    k.add("Dark", [bp.rod((-1.03, 0.36 + 0.03 * i, zz - 0.01), (-1.025, 0.36 + 0.03 * i, zz + 0.01), 0.04, 8) for i, zz in enumerate((1.68, 1.84))])
    k.add("Galv", s.rbox((0.26, 0.11, 0.24), (-1.0, WALL - 0.055, BOX_Z), r=0.01, seg=1))            # the junction box
    k.add("Galv", s.rbox((0.27, 0.012, 0.25), (-1.0, WALL - 0.112, BOX_Z), r=0.004, seg=1))          # its lid
    k.add("Dark", bp.bolts_hex([(-1.0 + sx * 0.11, WALL - 0.12, BOX_Z + sz * 0.1) for sx in (-1, 1) for sz in (-1, 1)], 0.007, 0.005))
    k.add("Galv", s.rcyl(0.042, 0.03, (-1.0, WALL - 0.055, BOX_Z - 0.13), seg=12, r=0.003, bevel_seg=1))   # the gland
    # the ribbon to the terminal, lying along the bench's back edge
    k.add("Graphite", ribbon([(cx + MF_W / 2 + 0.003, 0.3, 1.02), (-0.82, 0.34, TOP + 0.08), (-0.5, 0.37, TOP + 0.012), (0.3, 0.37, TOP + 0.012),
                              (0.5, 0.3, TOP + 0.12), (0.56, 0.26, TOP + 0.16)], 0.05, 0.0025, side=(0, 0, 1)))
    if floor_trunk:
        bundle(k, [(cx + MF_W / 2 + 0.01, 0.32, 0.5), (-0.86, 0.36, 0.2), (-0.8, WALL - 0.06, 0.02), (-0.4, WALL - 0.08, 0.012),
                   (0.98, WALL - 0.1, 0.012)], n=2, r=0.014, ties=3)


def bunker_ai_core():
    """Stage 0 — the AI's core (2.6 x 0.7 m; origin in the bench's middle, so the tray and the screen shelves line up;
    the mainframe stands 0.45-1.6 m left of it). Real thing: a salvaged facility mainframe cabinet on the floor, the AI's
    body (off-white case, a big amber window behind louvres at head height, a module bay, a fan stack on top), its fat
    sleeved loom going straight up into the junction box under the tray; beside it an angle-iron bench with the
    terminal: a CRT, a keyboard, a hi-fi speaker, a car battery on the shelf, and the captured robot's sensor head on a
    rolled rag, wired back to the mainframe, looking at the room. From 3-6 m: a tall pale cabinet with one big amber
    window and a thick black loom rising out of it — the bench beside it is plainly its terminal."""
    k = bp.Kit()
    bench_core_common(k)
    mainframe(k)
    mainframe_cables(k)
    # the sensor head on a rolled rag, turned toward the room, its neck cable back to the mainframe
    k.add("Fabric", s.loft([(-0.14, 0.03, 0.026, 2.2, 0.0, 0.004), (-0.1, 0.05, 0.036, 2.4), (-0.02, 0.046, 0.04, 2.2, 0.006, 0.0),
                            (0.06, 0.054, 0.038, 2.4, -0.004, 0.003), (0.12, 0.044, 0.032, 2.2), (0.15, 0.03, 0.024, 2.2, 0.0, -0.004)],
                           seg=12, axis="X", loc=(-0.3, -0.1, TOP + 0.034)))
    sensor_head(k, (-0.3, -0.11, TOP + 0.06), rot=(-0.18, 0, 0.35))
    bundle(k, [(-0.28, -0.07, TOP + 0.07), (-0.3, 0.06, TOP + 0.03), (-0.6, 0.12, TOP + 0.04), (-0.82, 0.12, TOP + 0.12),
               (MF[0] + MF_W / 2 + 0.003, 0.1, 1.0)], n=2, r=0.008, ties=2)
    k.export("bunker_ai_core")


def bunker_ai_cabinet():
    """Stage 3 — replaces bunker_ai_core (same origin and bench): the same mainframe, now with every module slot filled,
    shut in a welded housing — a square-tube frame (0.84 x 0.68 x 1.92 m) with glass sides and front split by a middle
    rail, a galvanised roof carrying a second fan stack and two extra rack modules; the loom leaves through the roof into
    the junction box; the captured robot's sensor head on a jointed pre-war arm (composite links, graphite joints) rising
    from the roof's front corner and leaning out over the bench to look down at the room. From 3-6 m: a glass-walled box
    with the amber window glowing inside, fans on its roof, the head hanging over everything on its arm."""
    k = bp.Kit()
    bench_core_common(k, cabinet=True)
    mainframe(k, stage3=True)
    mainframe_cables(k, floor_trunk=False)
    cx, cy = MF
    x0, x1, y0, y1, z1 = cx - 0.42, cx + 0.42, cy - 0.37, WALL - 0.01, 1.92
    posts = [s.rbox((0.04, 0.04, z1), (x, y, z1 / 2), r=0.003, seg=1) for x in (x0, x1) for y in (y0, y1)]
    rails = []
    for z in (0.03, 0.95, z1 - 0.02):
        rails += [s.rbox((x1 - x0 - 0.04, 0.04, 0.04), (cx, y, z), r=0.003, seg=1) for y in (y0, y1)]
        rails += [s.rbox((0.04, y1 - y0 - 0.04, 0.04), (x, (y0 + y1) / 2, z), r=0.003, seg=1) for x in (x0, x1)]
    k.add("Metal", posts + rails)
    gz = [(0.05, 0.93), (0.97, z1 - 0.04)]
    k.add("Glass", [s.rbox((x1 - x0 - 0.04, 0.006, b - a), (cx, y0, (a + b) / 2), r=0.0, seg=1) for a, b in gz])
    k.add("Glass", [s.rbox((0.006, y1 - y0 - 0.04, b - a), (x, (y0 + y1) / 2, (a + b) / 2), r=0.0, seg=1) for x in (x0, x1) for a, b in gz])
    k.add("Galv", s.rbox((x1 - x0 + 0.04, y1 - y0 + 0.03, 0.012), (cx, (y0 + y1) / 2, z1 + 0.006), r=0.003, seg=1))   # the roof
    k.add("Dark", bp.bolts_hex([(x, y0 - 0.021, z) for x in (x0, x1) for z in (0.5, 1.4)], 0.008, 0.006))
    # on the roof: the second fan stack (two fans looking up), two rack modules
    rz = z1 + 0.012
    k.add("Graphite", s.rbox((0.42, 0.3, 0.16), (cx - 0.14, cy - 0.12, rz + 0.08), r=0.01, seg=1))
    for dx in (-0.1, 0.1):
        k.add("Dark", s.rcyl(0.085, 0.012, (cx - 0.14 + dx, cy - 0.12, rz + 0.163), seg=14, r=0.0))
        k.add("Metal", [s.rbox((0.17, 0.008, 0.006), (cx - 0.14 + dx, cy - 0.12, rz + 0.172), r=0.0, seg=1, rot=(0, 0, a)) for a in (0.785, -0.785)])
    for i, (w, h) in enumerate(((0.3, 0.1), (0.26, 0.08))):
        zz = rz + 0.05 + i * 0.1 + (0.01 if i else 0.0)
        k.add("Graphite" if i else "Enamel", s.rbox((w, 0.26, h), (cx + 0.2, cy + 0.1, zz), r=0.006, seg=1))
        pip(k, (cx + 0.2 + w / 2 - 0.04, cy + 0.1 - 0.132, zz + 0.01), 0.005)
    # the jointed arm: a turntable on the roof's front-right corner, two links out over the bench
    tb = Vector((x1 - 0.1, y0 + 0.1, rz))
    sh = tb + Vector((0, 0, 0.16))
    elbow = Vector((x1 + 0.05, y0 + 0.02, rz + 0.48))
    wrist = Vector((x1 + 0.42, y0 - 0.12, rz + 0.36))
    k.add("Graphite", s.rcyl(0.08, 0.04, tuple(tb + Vector((0, 0, 0.02))), seg=16, r=0.008, bevel_seg=1))
    k.add("Graphite", s.rcyl(0.055, 0.1, tuple(tb + Vector((0, 0, 0.09))), seg=14, r=0.006, bevel_seg=1))

    def link(a, b, r0, r1):
        d = b - a
        L = d.length
        bm = s.loft([(0, r0, r0 * 0.85, 2.6), (L * 0.18, r0 * 1.1, r0 * 0.95, 2.6), (L * 0.82, r1 * 1.08, r1 * 0.95, 2.6), (L, r1, r1 * 0.85, 2.6)], seg=14)
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        bmesh.ops.rotate(bm, cent=Vector(), matrix=q.to_matrix(), verts=bm.verts)
        bmesh.ops.translate(bm, vec=a, verts=bm.verts)
        return bm
    k.add("Composite", link(sh, elbow, 0.045, 0.036), link(elbow, wrist, 0.036, 0.03))
    for j, r in ((sh, 0.058), (elbow, 0.05), (wrist, 0.042)):
        k.add("Graphite", s.rcyl(r, 0.1 if r > 0.045 else 0.085, tuple(j), axis="Y", seg=14, r=0.008, bevel_seg=1))
    k.add("Graphite", bp.rod(tuple(wrist), tuple(wrist + Vector((0, 0, 0.05))), 0.03, 14))
    bundle(k, [tuple(tb + Vector((-0.07, 0.04, 0.02))), tuple(sh + Vector((-0.0, 0.065, 0.0))), tuple(elbow + Vector((0.0, 0.06, 0.0))),
               tuple((elbow + wrist) / 2 + Vector((0.0, 0.055, 0.05))), tuple(wrist + Vector((0.03, 0.05, 0.04)))], n=1, r=0.009, ties=2)
    sensor_head(k, tuple(wrist + Vector((0, 0, 0.04))), rot=(0.4, 0, -0.35))
    if os.environ.get("NOGLASS"):   # a look at what the glass hides (review renders glass opaque)
        for b in k.parts.pop("Glass", []):
            b.free()
    k.export("bunker_ai_cabinet")


def bunker_ai_tray():
    """Stage 0 on — the wall cable tray over the core bench (2.0 m long at 2.28 m; same origin as bunker_ai_core, the
    wall at y = +0.46): a galvanised ladder tray on flat-bar brackets with the trunk line from every room lying in it;
    the core's left trunk rises into it. Placed with the core (and the cabinet) at every stage. From 3-5 m: a grey
    rail of cables over the bench — everything in the bunker is wired back to here."""
    k = bp.Kit()
    cable_tray(k)
    k.export("bunker_ai_tray")


def bunker_ai_rack():
    """A rack of scrap computers (stage 1 adds one, stage 2 a second; 0.9 x 0.46 m, 1.95 m high, the scaffold tube to
    2.32 m; the wall at y = +0.27; its cable trunk leaves toward -X — mirror the second rack). Real thing: slotted-angle
    shelving (punched L-bars, galvanised shelves with folded lips), a scaffold tube up its back corner with a ledger
    that carries the cable bundle over to the core; on the shelves a UPS, a beige PC tower, 19-inch rack units, a
    pre-war composite module, a modem; amber activity pips everywhere, zip-tied bundles down the back corner to the
    floor. From 3-5 m: a dense dark-and-beige stack twinkling amber, a thick cable trunk leaving it high and low."""
    k = bp.Kit()
    x0, x1, y0, y1 = -0.44, 0.44, -0.22, 0.24
    mixed_uprights(k, x0, x1, y0, y1, 1.95)
    for i, z in enumerate((0.1, 0.62, 1.14, 1.62, 1.93)):
        tilt = (0.006 * (-1) ** i, 0.004 * ((i % 3) - 1), 0.0)     # nothing in it is quite level
        if z == 1.14:   # one shelf is a plank of plywood laid across
            k.add("Plywood", s.rbox((x1 - x0 + 0.05, y1 - y0 + 0.045, 0.02), (0.01, (y0 + y1) / 2, z), r=0.003, seg=1, rot=tilt))
            continue
        k.add("Galv", s.rbox((x1 - x0 + 0.034, y1 - y0 + 0.042, 0.022), (0, (y0 + y1) / 2, z), r=0.004, seg=1, rot=tilt))
        k.add("Galv", s.rbox((x1 - x0 + 0.03, 0.006, 0.04), (0, y0 - 0.014, z - 0.012), r=0.002, seg=1, rot=tilt))
    k.add("Rust", s.rbox((0.3, 0.2, 0.004), (0.2, 0.05, 0.62 + 0.012), r=0.001, seg=1, rot=(0, 0, 0.2)))    # a rusty plate patching a shelf
    for x in (x0 - 0.016, x1 + 0.016):   # flat-bar cross braces on the sides
        k.add("Metal", bp.rod((x, y0 + 0.02, 0.14), (x, y1 - 0.02, 0.6), 0.006, 6), bp.rod((x, y1 - 0.02, 0.14), (x, y0 + 0.02, 0.6), 0.006, 6))
    # the scaffold tube: up the back-left corner to 2.32 m, a ledger off toward the core with a coupler
    tx, ty = x0 - 0.06, y1 - 0.02
    LZ = 1.94 + bp.TUBE + 0.002     # the ledger lies on the top shelf, clamped to the upright
    k.add("Galv", bp.rod((tx, ty, 0.012), (tx, ty, 2.12), bp.TUBE, 12), bp.base_plate(tx, ty))
    k.add("Galv", bp.rod((tx - 0.5, ty - 0.06, LZ), (x1 - 0.06, ty - 0.06, LZ), bp.TUBE, 12))
    k.add("Dark", [s.rcyl(bp.TUBE + 0.002, 0.012, (xx, ty - 0.06, LZ), axis="X", seg=12, r=0.003) for xx in (tx - 0.5, x1 - 0.06)])
    k.add("Metal", bp.coupler((tx, ty - 0.03, LZ), "X"))
    k.add("Galv", [s.rbox((0.04, 0.06, 0.006), (xx, ty - 0.06, 1.943 + 0.003), r=0.002, seg=1) for xx in (-0.2, 0.3)])
    k.add("Galv", s.rbox((0.08, 0.006, 0.04), (tx + 0.04, ty, 1.0), r=0.0, seg=1))   # a strap to the rack
    k.add("Dark", s.rcyl(bp.TUBE + 0.002, 0.015, (tx, ty, 2.12), seg=12, r=0.003))
    # the machines
    k.add("Dark", s.rbox((0.42, 0.32, 0.22), (-0.18, 0.0, 0.111 + 0.11), r=0.012, seg=1))          # a UPS on the floor shelf
    k.add("Graphite", s.rbox((0.3, 0.01, 0.12), (-0.18, -0.162, 0.24), r=0.004, seg=1))
    pip(k, (-0.06, -0.168, 0.28), 0.005)
    scrap_tower(k, (0.24, 0.0, 0.111), yaw=0.05)
    rack_unit(k, (-0.02, 0.0, 0.631), pips=3)
    rack_unit(k, (-0.02, 0.0, 0.72), pips=2, h=0.07, name="Dark")
    rack_unit(k, (0.02, 0.01, 0.789), pips=3, h=0.11)
    prewar_module(k, (-0.16, 0.0, 1.151))
    scrap_tower(k, (0.27, -0.01, 1.151), yaw=-0.04)
    rack_unit(k, (0.0, 0.0, 1.631), w=0.5, h=0.13, pips=4)
    k.add("Enamel", s.rbox((0.26, 0.2, 0.07), (-0.1, -0.02, 1.761 + 0.035), r=0.008, seg=2))   # a modem on top of it
    pip(k, (-0.05, -0.125, 1.8), 0.004)
    # cables: from every machine to the back-left corner, down to the floor, and up the scaffold tube over to the core
    for z in (0.75, 1.7):
        k.add("Rubber", cable([(0.1 if z != 0.3 else -0.1, 0.15, z), (-0.2, y1 - 0.01, z - 0.05), (tx + 0.04, ty + 0.03, z - 0.12)], 0.006,
                               res=1, smooth=True, segments_per=5))
    bundle(k, [(tx + 0.04, ty + 0.04, 1.75), (tx + 0.045, ty + 0.045, 1.0), (tx + 0.05, ty + 0.04, 0.3), (tx + 0.02, ty, 0.03),
               (tx - 0.3, ty - 0.1, 0.012)], n=2, r=0.011, ties=2)
    bundle(k, [(tx + 0.04, ty + 0.035, 1.6), (tx + 0.035, ty + 0.0, 1.9), (tx - 0.02, ty - 0.06, LZ + 0.04), (tx - 0.25, ty - 0.06, LZ + 0.035),
               (tx - 0.45, ty - 0.06, LZ + 0.035)], n=2, r=0.01, ties=2)
    k.export("bunker_ai_rack")


def bunker_ai_monitors():
    """Stage 2 — the wall of small CRTs over the core bench (same origin as bunker_ai_core, the wall at y = +0.46):
    two plywood boards (1.5 x 0.36 m) on angle-iron brackets bolted to two slotted-angle wall strips, six small pre-war
    CRTs (0.3 m) — the AI watching the cameras — their leads bundled along the back and up the left wall strip into
    the cable tray; every shelf hangs from the wall on a bracket with a diagonal strut, nothing reaches the floor. From 3-5 m: two rows of amber squares above the core, like a control room built from scrap."""
    k = bp.Kit()
    y0, y1 = WALL - 0.37, WALL - 0.01
    for z in (1.4, 1.82):
        k.add("Plywood", s.rbox((1.5, y1 - y0, 0.024), (0, (y0 + y1) / 2, z), r=0.004, seg=2))
        for x in (-0.56, 0.64):    # brackets bolted through the wall strips
            k.add("Metal", bp.angle_iron((x, y0 + 0.04, z - 0.026), (x, WALL - 0.004, z - 0.026), 0.03, 0.003))
            k.add("Metal", bp.rod((x, y0 + 0.07, z - 0.035), (x, WALL - 0.0045, z - 0.27), 0.007, 6))
    for x in (-0.56, 0.64):   # the slotted-angle wall strips
        k.add("Metal", bp.angle_iron((x, WALL - 0.02, 1.08), (x, WALL - 0.02, 2.1), 0.04, 0.0025, math.pi))
        k.add("Dark", [s.rbox((0.012, 0.004, 0.03), (x - 0.008, WALL - 0.0035, 1.15 + i * 0.1), r=0.0, seg=1) for i in range(9) if i not in (2, 6)])
    k.add("Dark", bp.bolts_hex([(x - 0.008, WALL - 0.006, z) for x in (-0.56, 0.64) for z in (1.12, 1.76, 2.06)], 0.008, 0.006))
    rnd = [0.08, -0.05, 0.03, -0.1, 0.06, -0.02]
    j = 0
    for z in (1.412, 1.832):
        for x in (-0.47, 0.0, 0.47):
            crt(k, (x, y0 + 0.11, z), w=0.3, yaw=rnd[j] - x * 0.25, lamp=(j % 2 == 0))
            k.add("Rubber", cable([(x, y0 + 0.24, z + 0.08), (x - 0.05, WALL - 0.05, z + 0.03), (-0.66, WALL - 0.04, z + 0.02)], 0.006,
                                   res=1, smooth=True, segments_per=5))
            j += 1
    bundle(k, [(-0.66, WALL - 0.045, 1.44), (-0.67, WALL - 0.05, 1.7), (-0.67, WALL - 0.05, 1.95), (-0.66, WALL - 0.08, TZ - 0.04),
               (-0.6, WALL - 0.1, TZ + 0.012)], n=3, r=0.009, ties=3)
    k.add("Tape", [s.rbox((0.07, 0.0016, 0.025), (x, y0 - 0.0005, z - 0.004), r=0.0, seg=1, rot=(0, 0.1 * (i - 1), 0))
                   for i, (x, z) in enumerate(((-0.45, 1.4), (0.02, 1.82), (0.5, 1.4)))])
    k.export("bunker_ai_monitors")


def bunker_ai_tape():
    """Stage 2 — the tape-drive cabinet beside the bench (0.62 x 0.55 x 1.75 m on skids; the wall at y = +0.3).
    Real thing: a pre-war reel-to-reel tape unit — off-white composite cabinet, graphite plinth, a recessed bay behind
    glass (its door standing open) with two 10.5-inch reels, the tape running between them over the head block, a control strip with amber pips and toggles,
    a vent grille low down. The team stood it on two timber skids, riveted a rusty sheet over a missing side panel,
    taped a cracked corner and led its cable bundle out of the top to the wall. From 3-5 m: a tall pale cabinet with
    two dark reel discs behind glass."""
    k = bp.Kit()
    W, D, H = 0.62, 0.55, 1.75
    yb = 0.3 - D / 2 - 0.01
    zb = 0.09
    for sx in (-1, 1):
        k.add("Wood", s.rbox((0.09, D + 0.08, 0.09), (sx * 0.2, yb, 0.045), r=0.008, seg=1))
    k.add("Graphite", s.rbox((W - 0.04, D - 0.06, 0.08), (0, yb + 0.02, zb + 0.04), r=0.01, seg=1))
    zc0 = zb + 0.07
    cab = []
    for sx in (-1, 1):
        cab.append(s.rbox((0.05, D, H - 0.07), (sx * (W / 2 - 0.025), yb, zc0 + (H - 0.07) / 2), r=0.02, seg=2))
    cab.append(s.rbox((W, D, 0.08), (0, yb, zc0 + H - 0.07 - 0.04), r=0.03, seg=2))                  # the top
    cab.append(s.rbox((W - 0.08, D - 0.008, 0.86), (0, yb + 0.006, zc0 + 0.43), r=0.01, seg=1))      # the lower body
    cab.append(s.rbox((W - 0.08, 0.04, H - 0.07 - 0.86 - 0.08), (0, yb + D / 2 - 0.03, zc0 + 0.86 + (H - 1.01) / 2), r=0.004, seg=1))
    k.add("Composite", cab)
    zr0, zr1 = zc0 + 0.86, zc0 + H - 0.07 - 0.08
    yf = yb - D / 2                                   # the cabinet's front
    yp = yf + 0.13                                    # the reel plate, set back in the open bay
    k.add("Graphite", s.rbox((W - 0.09, 0.03, zr1 - zr0), (0, yp + 0.015, (zr0 + zr1) / 2), r=0.004, seg=1))   # the reel plate
    k.add("Graphite", s.rbox((W - 0.08, 0.15, 0.02), (0, yf + 0.07, zr0 + 0.01), r=0.004, seg=1))             # the bay's sill
    rz = zr1 - 0.2
    for sx in (-1, 1):
        rx = sx * 0.14
        k.add("Graphite", s.rcyl(0.135, 0.012, (rx, yp - 0.04, rz), axis="Y", seg=24, r=0.003, bevel_seg=1))
        k.add("Dark", s.rcyl(0.1 if sx < 0 else 0.07, 0.022, (rx, yp - 0.025, rz), axis="Y", seg=20, r=0.003, bevel_seg=1))   # the tape packs
        k.add("Metal", s.rcyl(0.03, 0.03, (rx, yp - 0.05, rz), axis="Y", seg=12, r=0.004, bevel_seg=1))
        k.add("Metal", bp.rod((rx, yp, rz), (rx, yp - 0.075, rz), 0.012, 8))
    k.add("Metal", s.rbox((0.12, 0.05, 0.08), (0, yp - 0.025, zr0 + 0.12), r=0.008, seg=1))           # the head block
    k.add("Metal", [bp.rod((sx * 0.09, yp, zr0 + 0.12), (sx * 0.09, yp - 0.05, zr0 + 0.12), 0.01, 8) for sx in (-1, 1)])
    k.add("Dark", ribbon([(-0.24, yp - 0.025, rz - 0.01), (-0.1, yp - 0.025, zr0 + 0.13), (0.0, yp - 0.025, zr0 + 0.075),
                          (0.1, yp - 0.025, zr0 + 0.13), (0.21, yp - 0.025, rz - 0.01)], 0.012, 0.001, side=(0, 1, 0), n=10))
    k.add("Graphite", [s.rbox((W - 0.08, 0.03, 0.03), (0, yf + 0.015, z), r=0.004, seg=1) for z in (zr0 + 0.01, zr1 - 0.01)])
    # the glass door of the bay, swung open on its left hinges
    dl, dh = W - 0.09, zr1 - zr0 - 0.05
    hx, hy = -W / 2 + 0.04, yf - 0.01
    door = [s.rbox((0.025, 0.02, dh), (0.0125, 0, 0), r=0.003, seg=1), s.rbox((0.025, 0.02, dh), (dl - 0.0125, 0, 0), r=0.003, seg=1),
            s.rbox((dl, 0.0198, 0.025), (dl / 2, 0, dh / 2 - 0.0125), r=0.003, seg=1), s.rbox((dl, 0.0198, 0.025), (dl / 2, 0, -dh / 2 + 0.0125), r=0.003, seg=1)]
    k.add("Graphite", tf(door, (hx, hy, (zr0 + zr1) / 2), (0, 0, -1.75)))
    k.add("Glass", tf([s.rbox((dl - 0.03, 0.005, dh - 0.03), (dl / 2, 0, 0), r=0.0, seg=1)], (hx, hy, (zr0 + zr1) / 2), (0, 0, -1.75)))
    k.add("Metal", [s.rcyl(0.01, 0.06, (hx - 0.004, hy + 0.004, (zr0 + zr1) / 2 + dz), seg=8, r=0.002, bevel_seg=1) for dz in (-0.25, 0.25)])
    # the control strip and the vent
    k.add("Graphite", s.rbox((W - 0.12, 0.014, 0.1), (0, yb - D / 2 + 0.005, zc0 + 0.74), r=0.006, seg=1))
    for i in range(7):
        pip(k, (-0.2 + i * 0.035, yb - D / 2 - 0.004, zc0 + 0.76), 0.0045)
    k.add("Metal", [bp.rod((0.12 + i * 0.04, yb - D / 2 - 0.002, zc0 + 0.72), (0.12 + i * 0.04, yb - D / 2 - 0.025, zc0 + 0.735), 0.004, 6) for i in range(3)])
    k.add("Dark", [s.rbox((W - 0.2, 0.008, 0.012), (0, yb - D / 2 + 0.008, zc0 + 0.08 + i * 0.03), r=0.0, seg=1) for i in range(5)])
    s_ = (0, yb - D / 2 + 0.008, zc0 + 0.5)
    k.add("Dark", s.rbox((W - 0.1, 0.004, 0.006), s_, r=0.0, seg=1))       # a panel seam
    # the crude frame: a rusty patch riveted on the side, tape, a bundle out of the top
    k.add("Rust", s.rbox((0.004, 0.36, 0.5), (W / 2 + 0.0005, yb + 0.02, zc0 + 0.42), r=0.0015, seg=1, rot=(0.03, 0, 0)))
    k.add("Metal", bp.rivets([(W / 2 + 0.003, yb + 0.02 + dy, zc0 + 0.42 + dz) for dy in (-0.16, 0.0, 0.16) for dz in (-0.23, 0.23)], 0.006, "X"))
    bp.tape(k, (-W / 2 + 0.06, yb - D / 2 - 0.0002, zc0 + H - 0.2), 0.05, 0.16, (0, 0.7, 0))
    bundle(k, [(0.1, yb + 0.1, zc0 + H - 0.08), (0.12, yb + 0.15, zc0 + H + 0.1), (0.1, 0.315, zc0 + H + 0.06), (0.08, 0.32, zc0 + H - 0.3), (0.06, 0.32, zc0 + H - 0.7)],
           n=3, r=0.008, ties=2)
    if os.environ.get("NOGLASS"):
        for b in k.parts.pop("Glass", []):
            b.free()
    k.export("bunker_ai_tape")


def bunker_ai_camera():
    """The AI's eye on a wall, hung in every room (mounted at 2.35 m; the wall at y = +0.12). Real thing: a small CCTV
    camera — an off-white composite housing with a graphite sun hood, the lens in a dark bezel behind glass, an amber
    "recording" lamp on its back — on a pan joint and tilt yoke, its arm on a graphite wall plate with four bolts; a
    galvanised conduit stub rises from the plate with a saddle clip, the cable leaving its open end. From 3-5 m: a pale
    lozenge with a dark hood pointing down at you, a dot of amber behind it."""
    k = bp.Kit()
    wy, z = 0.12, 2.35
    k.add("Graphite", s.rbox((0.1, 0.014, 0.15), (0, wy - 0.007, z), r=0.005, seg=2))
    k.add("Dark", bp.bolts_hex([(sx * 0.035, wy - 0.015, z + sz * 0.055) for sx in (-1, 1) for sz in (-1, 1)], 0.007, 0.006))
    k.add("Graphite", s.rbox((0.05, 0.05, 0.06), (0, wy - 0.035, z - 0.02), r=0.008, seg=1))       # the junction block
    arm_end = Vector((0, wy - 0.17, z - 0.04))
    k.add("Graphite", bp.rod((0, wy - 0.05, z - 0.02), tuple(arm_end), 0.014, 12))
    k.add("Graphite", s.rcyl(0.022, 0.03, tuple(arm_end + Vector((0, 0, -0.01))), seg=14, r=0.004, bevel_seg=1))     # the pan joint
    # the yoke and the camera body, tilted down
    tilt = -0.38
    piv = arm_end + Vector((0, 0, -0.055))
    y_ = [s.rbox((0.012, 0.03, 0.05), (sx * 0.05, 0, 0.02), r=0.003, seg=1) for sx in (-1, 1)]
    y_.append(s.rbox((0.112, 0.03, 0.01), (0, 0, 0.045), r=0.003, seg=1))
    k.add("Graphite", tf(y_, tuple(piv)))
    body = s.loft([(-0.09, 0.03, 0.028, 3), (-0.06, 0.042, 0.038, 3.4), (0.07, 0.042, 0.038, 3.6), (0.1, 0.038, 0.035, 3.6)], seg=20, axis="-Y")
    hood = s.loft([(-0.05, 0.05, 0.012, 6), (0.145, 0.05, 0.01, 6)], seg=14, axis="-Y", loc=(0, 0, 0.044))
    bez = s.rcyl(0.03, 0.02, (0, -0.105, 0), axis="Y", seg=16, r=0.004, bevel_seg=1)
    knobs = [s.rcyl(0.012, 0.012, (sx * 0.046, 0, 0), axis="X", seg=8, r=0.002, bevel_seg=1) for sx in (-1, 1)]
    k.add("Composite", tf([body], tuple(piv), (tilt, 0, 0)))
    k.add("Graphite", tf([hood, bez] + knobs, tuple(piv), (tilt, 0, 0)))
    k.add("Dark", tf([s.rcyl(0.021, 0.01, (0, -0.112, 0), axis="Y", seg=14, r=0.0)], tuple(piv), (tilt, 0, 0)))
    k.add("Glass", tf([s.lathe([(0.0, 0.0), (0.02, 0.002), (0.022, 0.006)], seg=16, axis="-Y", loc=(0, -0.114, 0))], tuple(piv), (tilt, 0, 0)))
    k.add("Amber", tf([lens(0.007, (0.0, 0.07, 0.038), "Z", 10)], tuple(piv), (tilt, 0, 0)))
    k.add("Graphite", tf([s.rcyl(0.011, 0.006, (0.0, 0.07, 0.037), seg=10, r=0.001)], tuple(piv), (tilt, 0, 0)))
    # the camera's cable from its back to the junction block
    back = piv + Vector((0, 0.08 * math.cos(tilt), 0.08 * math.sin(tilt)))
    k.add("Rubber", cable([tuple(back + Vector((0.0, 0.0, 0.01))), tuple(back + Vector((0.03, 0.04, 0.05))), (0.022, wy - 0.05, z - 0.05)], 0.005,
                           res=1, smooth=True, segments_per=6))
    # the conduit stub: up from the plate, a saddle clip, a coupling, the cable out of its open end
    k.add("Galv", bp.rod((0, wy - 0.02, z + 0.075), (0, wy - 0.02, z + 0.36), 0.011, 12))
    k.add("Galv", s.rcyl(0.0145, 0.04, (0, wy - 0.02, z + 0.2), seg=12, r=0.003, bevel_seg=1))
    k.add("Galv", s.rbox((0.06, 0.006, 0.018), (0, wy - 0.005, z + 0.3), r=0.002, seg=1))
    k.add("Galv", s.rbox((0.026, 0.03, 0.018), (0, wy - 0.02, z + 0.3), r=0.004, seg=1))
    k.add("Rubber", cable([(0, wy - 0.02, z + 0.33), (0.0, wy - 0.022, z + 0.4), (0.0, wy - 0.012, z + 0.45), (0.0, wy + 0.008, z + 0.47)], 0.005,
                           res=1, smooth=True, segments_per=6))
    k.export("bunker_ai_camera")


def bunker_ai_speaker():
    """The AI's voice: a horn loudspeaker on a wall bracket (mounted at 2.4 m; the wall at y = +0.2). Real thing: a
    re-entrant PA horn (galvanised bell, mouth 0.33 m, rolled rim, a dark phase plug in the throat) with its graphite
    driver can, held in a galvanised U-bracket by two wing knobs on a flat-bar arm from a wall plate with four bolts;
    its cable runs down into a small junction box. From 3-5 m: a grey trumpet tilted down at the room."""
    k = bp.Kit()
    wy, z = 0.2, 2.4
    k.add("Galv", s.rbox((0.12, 0.01, 0.16), (0, wy - 0.005, z), r=0.004, seg=1))
    k.add("Dark", bp.bolts_hex([(sx * 0.042, wy - 0.012, z + sz * 0.06) for sx in (-1, 1) for sz in (-1, 1)], 0.007, 0.006))
    k.add("Galv", s.rbox((0.04, 0.12, 0.008), (0, wy - 0.065, z + 0.0), r=0.002, seg=1))           # the arm
    k.add("Galv", s.rbox((0.04, 0.008, 0.06), (0, wy - 0.01, z - 0.025), r=0.002, seg=1))
    piv = Vector((0, wy - 0.13, z - 0.0))
    tilt = -0.28
    u = [s.rbox((0.2, 0.03, 0.008), (0, 0, 0.0), r=0.002, seg=1)]
    for sx in (-1, 1):
        u.append(s.rbox((0.008, 0.03, 0.09), (sx * 0.096, 0, -0.045), r=0.002, seg=1))
    k.add("Galv", tf(u, tuple(piv + Vector((0, 0, 0.0)))))
    k.add("Dark", [s.rcyl(0.018, 0.012, tuple(piv + Vector((sx * 0.106, 0, -0.08))), axis="X", seg=6, r=0.002) for sx in (-1, 1)])
    k.add("Dark", [s.rbox((0.006, 0.012, 0.05), tuple(piv + Vector((sx * 0.112, 0, -0.08))), r=0.001, seg=1) for sx in (-1, 1)])
    hz = piv + Vector((0, 0.05, -0.08))
    horn(k, tuple(hz), tilt=tilt, mouth=0.165, length=0.34)
    k.add("Rubber", cable([tuple(hz + Vector((0, 0.11, 0.02))), tuple(hz + Vector((0.04, 0.16, -0.06))), (0.05, wy - 0.03, z - 0.2),
                            (0.05, wy - 0.025, z - 0.3)], 0.006, res=1, smooth=True, segments_per=6))
    k.add("Galv", s.rbox((0.08, 0.04, 0.08), (0.05, wy - 0.02, z - 0.33), r=0.006, seg=1))
    k.export("bunker_ai_speaker")


if __name__ == "__main__":
    bp.run([bunker_ai_core, bunker_ai_tray, bunker_ai_rack, bunker_ai_monitors, bunker_ai_tape, bunker_ai_cabinet, bunker_ai_camera, bunker_ai_speaker])
