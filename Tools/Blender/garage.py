"""The auto repair shop (HouseKind.Garage): customers' cars and the shop's equipment.

Cars — a mid-size sedan built once (sedan()) and placed four ways: parked with the hood shut, with the hood up and the
engine showing, up on a two-post lift (the lift and the car are one prop: walk under it), and on jack stands with its
wheels off. Equipment of a real shop (referenced from service-bay planning guides and equipment lists): the empty lift,
a rolling tool chest, a tire changer and a wheel balancer, a tire rack and a stack of tires, an engine on a stand and an
engine hoist, an air compressor, a wheeled oil drain, a wall hose reel, a floor jack, oil drums on a pallet, a welding
cart, and the painted outline of a bay on the floor.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/garage.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> [--floor]

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint. Object names are material roles: Body (paint / main colour), Accent (rubber, dark metal), Trim (glass, chrome,
steel), Eye (glows: lamps, screens).
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import machines as mc  # noqa: E402
import meshfix  # noqa: E402
import shapes as s  # noqa: E402
from rooms2_work import caster, prism, revolve, rod  # noqa: E402

E = 0.005


def export(filename):
    """meshfix (furniture stands on the floor), then the FBX into <root>/Props/."""
    import bpy
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


class Parts:
    """Shapes collected by role, merged into one object per role at the end."""

    def __init__(self):
        self.roles = {"Body": [], "Accent": [], "Trim": [], "Eye": []}

    def add(self, role, *bms):
        """role: Body, Accent, Trim, Eye, or a part of its own material (AccentLiftArm…: its PartSurfaces rule)."""
        lst = self.roles.setdefault(role, [])
        for b in bms:
            if isinstance(b, (list, tuple)):
                lst.extend(b)
            else:
                lst.append(b)

    def finish(self):
        for role, bms in self.roles.items():
            if bms:
                s.part(role, bms)


def moved(bms, dx=0.0, dy=0.0, dz=0.0, rz=0.0):
    """Turns shapes about z (radians) and moves them."""
    out = []
    for b in bms:
        if rz:
            s.place(b, rot=(0, 0, rz))
        s.place(b, (dx, dy, dz))
        out.append(b)
    return out


# --------------------------------------------------------------------------- the sedan

WHEELBASE = 2.7
TRACK = 0.79      # wheel centres at x = +-TRACK
WHEEL_R = 0.33
TYRE_W = 0.21
BODY_W = 1.78
SILL = 0.27       # the underside of the body over the floor (on its wheels)


def tyre(loc, axis="X", r=WHEEL_R, w=TYRE_W, seg=32, light=False):
    """A tyre: a ring with rounded shoulders, a bulging sidewall and three tread grooves; its axis along x (on a car) or
    z (lying flat). light: the street's copy, many on screen and never close — the shoulders only, fewer sides."""
    g = 0.008
    if light:
        prof = [(r * 0.66, -w / 2), (r * 0.88, -w / 2), (r, -w * 0.33), (r, w * 0.33), (r * 0.88, w / 2), (r * 0.66, w / 2)]
        seg = 18
    else:
        prof = [(r * 0.66, -w / 2), (r * 0.84, -w / 2), (r * 0.93, -w * 0.46), (r - 0.012, -w * 0.4), (r, -w * 0.33),
                (r, -w * 0.21), (r - g, -w * 0.19), (r - g, -w * 0.15), (r, -w * 0.13), (r, -w * 0.03), (r - g, -w * 0.01),
                (r - g, w * 0.03), (r, w * 0.05), (r, w * 0.15), (r - g, w * 0.17), (r - g, w * 0.21), (r, w * 0.23), (r, w * 0.33),
                (r - 0.012, w * 0.4), (r * 0.93, w * 0.46), (r * 0.84, w / 2), (r * 0.66, w / 2)]
    bm = revolve(prof, seg=seg)
    if axis == "X":
        s.place(bm, rot=(0, math.pi / 2, 0))
    elif axis == "Y":
        s.place(bm, rot=(math.pi / 2, 0, 0))
    return s.place(bm, loc)


def rim(loc, axis="X", r=WHEEL_R, w=TYRE_W):
    """A pressed steel wheel inside the tyre: the dished disc with its ring of vent holes, the hub."""
    disc = s.rcyl(r * 0.68, w * 0.7, (0, 0, 0), axis="Z", seg=24, r=0.008)
    for k in range(6):
        a = 2 * math.pi * k / 6
        disc = s.boolean(disc, s.rcyl(r * 0.07, w, (r * 0.42 * math.cos(a), r * 0.42 * math.sin(a), 0), axis="Z", seg=8, r=0), "DIFFERENCE")
    hub = s.rcyl(r * 0.18, w * 0.86, (0, 0, 0), axis="Z", seg=12, r=0.006)
    out = []
    for b in (disc, hub):
        if axis == "X":
            s.place(b, rot=(0, math.pi / 2, 0))
        elif axis == "Y":
            s.place(b, rot=(math.pi / 2, 0, 0))
        out.append(s.place(b, loc))
    return out


def wheel(p, loc, axis="X"):
    """The street copy's wheel: a light tyre round a plain disc (the street puts a hub cap on it)."""
    p.add("Accent", tyre(loc, axis, light=True))
    p.add("Trim", s.place(s.place(s.rcyl(WHEEL_R * 0.68, TYRE_W * 0.7, (0, 0, 0), axis="Z", seg=14, r=0.008), rot=(0, math.pi / 2, 0)), loc))


def alloy(loc, r=WHEEL_R, w=TYRE_W):
    """A five-spoke alloy wheel inside its tyre (axis along x): the dished disc with five windows, the hub cap with its
    wheel nuts, the dark drum behind (axis along x, the face toward +x: mirror with side)."""
    disc = s.rcyl(r * 0.69, w * 0.5, (0, 0, 0), axis="X", seg=36, r=0.012)
    for k in range(5):
        a = 2 * math.pi * k / 5
        hole = s.rbox((w, r * 0.3, r * 0.26), (0, 0, 0), r=r * 0.07, seg=2, taper=(1.0, 1.0))   # a window between two spokes, wider outward
        for v in hole.verts:
            v.co.z *= 0.75 + 0.5 * (v.co.y / (r * 0.3) + 0.5)
        s.place(hole, rot=(a, 0, 0))
        s.place(hole, (0, r * 0.44 * math.cos(a), r * 0.44 * math.sin(a)))
        disc = s.boolean(disc, hole, "DIFFERENCE")
    s.bevel_edges(disc, 0.004, 1, angle=50)
    cap = s.rcyl(r * 0.16, w * 0.62, (0, 0, 0), axis="X", seg=16, r=0.008)
    nuts = [s.rcyl(0.011, w * 0.56, (0, 0.05 * math.cos(a), 0.05 * math.sin(a)), axis="X", seg=6, r=0.002, bevel_seg=1)
            for a in (2 * math.pi * k / 5 + math.pi / 5 for k in range(5))]
    drum = s.rcyl(r * 0.6, w * 0.3, (0, 0, 0), axis="X", seg=18, r=0.004)
    return [(s.place(disc, loc), "chrome"), (s.place(cap, loc), "tin"), (s.place(drum, loc), "black")] + [(s.place(n, loc), "tin") for n in nuts]


# the body's construction: a plan (half width), a side profile (top and bottom) and one cross-section, sampled on a grid
YF, YR = -2.22, 2.22
HALF_W = 0.89          # the widest half width (the doors)
NOSE_R, TAIL_R = 0.34, 0.3   # the plan's corner radii
TOP = [(-2.22, 0.70), (-2.18, 0.742), (-2.0, 0.775), (-1.5, 0.83), (-1.05, 0.88), (-0.9, 0.915), (-0.6, 0.93), (1.3, 0.93),
       (1.5, 0.948), (1.9, 0.955), (2.12, 0.946), (2.19, 0.925), (2.22, 0.89)]     # the hood, the deck under the glass, the boot
BOTTOM = [(-2.22, 0.37), (-2.0, 0.31), (-1.75, 0.28), (-1.5, 0.27), (1.6, 0.27), (1.9, 0.295), (2.22, 0.38)]
CAB = [(-1.06, 0.735, 0.02, 0.9), (-0.7, 0.73, 0.27, 0.925), (-0.32, 0.705, 0.475, 0.93), (0.3, 0.7, 0.485, 0.93),
       (0.75, 0.7, 0.475, 0.93), (1.15, 0.725, 0.24, 0.925), (1.48, 0.73, 0.02, 0.92)]   # the glass: (y, half width, half height, centre z)


def _curve(keys, y):
    """Catmull-Rom through (y, v) keys, flat beyond the ends."""
    if y <= keys[0][0]:
        return keys[0][1]
    if y >= keys[-1][0]:
        return keys[-1][1]
    i = max(k for k in range(len(keys) - 1) if keys[k][0] <= y)
    p0, p1, p2 = keys[max(0, i - 1)], keys[i], keys[i + 1]
    p3 = keys[min(len(keys) - 1, i + 2)]
    t = (y - p1[0]) / (p2[0] - p1[0])
    m1 = (p2[1] - p0[1]) / (p2[0] - p0[0]) * (p2[0] - p1[0])
    m2 = (p3[1] - p1[1]) / (p3[0] - p1[0]) * (p2[0] - p1[0])
    t2, t3 = t * t, t * t * t
    return (2 * t3 - 3 * t2 + 1) * p1[1] + (t3 - 2 * t2 + t) * m1 + (-2 * t3 + 3 * t2) * p2[1] + (t3 - t2) * m2


def half_width(y):
    """The plan: straight flanks, the four corners rounded."""
    if y < YF + NOSE_R:
        d = YF + NOSE_R - y
        return HALF_W - NOSE_R + math.sqrt(max(0.0, NOSE_R * NOSE_R - d * d))
    if y > YR - TAIL_R:
        d = y - (YR - TAIL_R)
        return HALF_W - TAIL_R + math.sqrt(max(0.0, TAIL_R * TAIL_R - d * d))
    return HALF_W


def outline_y(x, front=True):
    """The plan's end at half width x (the nose or the tail line)."""
    r = NOSE_R if front else TAIL_R
    e = max(0.0, abs(x) - (HALF_W - r))
    d = r - math.sqrt(max(0.0, r * r - e * e))
    return YF + d if front else YR - d


def section(y):
    """The right half of the body's cross-section at y, (x, z) from the bottom middle round the flank to the top middle:
    a rounded rocker, a flank that swells a little below the middle, a crisp shoulder line under the top, a crowned top."""
    w, zb, zt = half_width(y), _curve(BOTTOM, y), _curve(TOP, y)
    zs = zt - 0.045
    h = zs - zb
    return [(0.0, zb), (w - 0.12, zb), (w - 0.045, zb + 0.018), (w - 0.018, zb + 0.06), (w - 0.006, zb + 0.16), (w, zb + 0.42 * h),
            (w - 0.004, zb + 0.72 * h), (w - 0.014, zs), (w - 0.028, zs + 0.014), (w - 0.06, zs + 0.032), (w - 0.14, zt - 0.006),
            (w * 0.45, zt - 0.001), (0.0, zt)]


def flank(y, z):
    """The body's half width at (y, z) (on the flank part of the section)."""
    pts = section(y)[2:9]
    for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
        if z0 <= z <= z1:
            return x0 + (x1 - x0) * (z - z0) / max(1e-6, z1 - z0)
    return pts[0][0] if z < pts[0][1] else pts[-1][0]


def body_shell():
    """The body as one closed grid: a ring of the section at every station along the car, the two ends capped."""
    ys = [YF + (YR - YF) * k / 74 for k in range(75)] + [YF + 0.006, YF + 0.016, YF + 0.03, YR - 0.006, YR - 0.016, YR - 0.03]
    ys = sorted(set(round(y, 4) for y in ys))
    bm = bmesh.new()
    rings = []
    for y in ys:
        half = section(y)
        ring = [(x, y, z) for x, z in half] + [(-x, y, z) for x, z in reversed(half[1:-1])]
        rings.append([bm.verts.new(c) for c in ring])
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for j in range(n):
            bm.faces.new((a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]))
    caps = [bm.faces.new(rings[0]), bm.faces.new(list(reversed(rings[-1])))]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.poke(bm, faces=caps)                             # a fan from the middle: the ring has straight runs (no slivers)
    return bm


def seam(bm, axis, value, where, width=0.007, depth=0.0035):
    """A panel gap (s.groove) only where `where(centre)` holds: a door's edge on the flank, the hood's on the top."""
    i = "XYZ".index(axis)
    no = Vector((0, 0, 0))
    no[i] = 1.0
    for off in (-width, -width / 2, width / 2, width):
        co = Vector((0, 0, 0))
        co[i] = value + off
        faces = [f for f in bm.faces if where(f.calc_center_median())]
        bmesh.ops.bisect_plane(bm, geom=faces + list({e for f in faces for e in f.edges}) + list({v for f in faces for v in f.verts}),
                               plane_co=co, plane_no=no)
    bm.normal_update()
    band = {v for f in bm.faces if where(f.calc_center_median()) for v in f.verts if abs(v.co[i] - value) <= width / 2 + 1e-6}
    for v, nrm in [(v, v.normal.copy()) for v in band]:
        nrm[i] = 0.0
        if nrm.length > 1e-6:
            v.co -= nrm.normalized() * depth
    return bm


def plan_band(front, prof, side_len=0.28):
    """A band round one end of the plan (a bumper, its rubbing strip, the air dam): `prof` is its closed section as
    (out, z) pairs, `out` measured outward from the plan's edge; it runs from the flank (to y = x_end along it) round the
    corner and across (`side_len` metres along the flank)."""
    r = NOSE_R if front else TAIL_R
    sy = -1 if front else 1
    yc = (YF + r) if front else (YR - r)
    path = []                                                   # (x, y, outward nx, ny) from the left flank to the right
    for k in range(4):
        y = yc - sy * side_len * (1 - k / 3)
        path.append((-HALF_W, y, -1.0, 0.0))
    for k in range(1, 9):
        a = math.pi / 2 * k / 9
        path.append((-(HALF_W - r) - r * math.cos(a), yc + sy * r * math.sin(a), -math.cos(a), sy * math.sin(a)))
    for k in range(5):
        x = -(HALF_W - r) + (HALF_W - r) * 2 * k / 4
        path.append((x, yc + sy * r, 0.0, float(sy)))
    for k in range(8, 0, -1):
        a = math.pi / 2 * k / 9
        path.append(((HALF_W - r) + r * math.cos(a), yc + sy * r * math.sin(a), math.cos(a), sy * math.sin(a)))
    for k in range(3, -1, -1):
        y = yc - sy * side_len * (1 - k / 3)
        path.append((HALF_W, y, 1.0, 0.0))
    bm = bmesh.new()
    rings = [[bm.verts.new((x + nx * o, y + ny * o, z)) for o, z in prof] for x, y, nx, ny in path]
    m = len(prof)
    for a, b in zip(rings, rings[1:]):
        for j in range(m):
            bm.faces.new((a[j], a[(j + 1) % m], b[(j + 1) % m], b[j]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def rounded(o0, o1, z0, z1, r):
    """A closed rounded rectangle (out, z) for plan_band."""
    pts = []
    for (cx, cz), a0 in (((o1 - r, z0 + r), -90), ((o1 - r, z1 - r), 0), ((o0 + r, z1 - r), 90), ((o0 + r, z0 + r), 180)):
        for k in range(3):
            a = math.radians(a0 + 45 * k)
            pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    return pts


def cab_ring(y):
    """The glass loft's ring at y, interpolated between the keys (as the loft joins them)."""
    for (y0, *v0), (y1, *v1) in zip(CAB, CAB[1:]):
        if y0 <= y <= y1:
            t = (y - y0) / (y1 - y0)
            return [a + (b - a) * t for a, b in zip(v0, v1)]
    return list(CAB[0][1:]) if y < CAB[0][0] else list(CAB[-1][1:])


def cab_loft(grow):
    rings = []
    for k in range(len(CAB) - 1):
        for j in range(4):
            y = CAB[k][0] + (CAB[k + 1][0] - CAB[k][0]) * j / 4
            a, b, zc = cab_ring(y)
            rings.append((y, a + grow, max(0.004, b + grow), 5.0, 0, -zc))
    y, a, b, zc = CAB[-1]
    rings.append((y, a + grow, max(0.004, b + grow), 5.0, 0, -zc))
    return s.loft(rings, seg=48, axis="Y")


def band_box(p0, p1, back, fwd, x0, x1):
    """A cutter along a pillar's line p0 -> p1 (y, z): `back` metres to one side of the line in the yz plane, `fwd` to
    the other, x from x0 to x1."""
    d = Vector((0, p1[0] - p0[0], p1[1] - p0[1]))
    ln = d.length
    ang = math.atan2(d.z, d.y)
    n = Vector((0, math.sin(ang), -math.cos(ang)))              # the line's normal pointing down/back
    mid = Vector((0.5 * (x0 + x1), 0.5 * (p0[0] + p1[0]), 0.5 * (p0[1] + p1[1]))) + n * (back - fwd) / 2
    bm = s.rbox((x1 - x0, ln + 0.3, back + fwd), (0, 0, 0), r=0)
    s.place(bm, rot=(ang, 0, 0))
    return s.place(bm, mid)


def sedan(p, hood_open=False, wheels=True, extras=None):
    """A four-door notchback sedan of the late eighties, 4.44 x 1.78 x 1.42 m, front at -y, on its wheels at z 0 (move
    it with moved()). The body is one grid built from its plan, its side profile and one cross-section — a rocker
    rounded under, a flank swelling a little below the middle, a crisp shoulder line, a crowned hood and boot — with the
    arches cut out and the panel gaps of the doors, hood and boot pressed in; bumpers wrap round the corners. The cabin is
    the glass with its painted roof and pillars (a skin a few millimetres over the glass), a black B pillar and seals.
    `extras`: a list that gets what a workshop's car shows close up and has no part for — (shape, colour) pairs: alloy
    wheels, red tail lenses, number plates, chrome, black trim (machines.plates paints them); without it the wheels are
    plain and the trim goes to Accent."""
    yf, yr = YF, YR
    ex = extras if extras is not None else []

    def dark(*bms):                                           # black plastic and rubber trim
        for b in bms:
            if extras is not None:
                ex.append((b, "black"))
            else:
                p.add("Accent", b)

    body = body_shell()
    # the panel gaps: the doors' edges on the flank, the hood's and the boot's on the top and round the tail
    on_flank = lambda c: abs(c.x) > 0.6 and 0.3 < c.z < 0.9      # noqa: E731
    for y in (-0.98, 0.04, 0.96):
        seam(body, "Y", y, on_flank)
    seam(body, "Y", -0.99, lambda c: abs(c.x) < 0.8 and c.z > 0.8)
    seam(body, "Y", 1.47, lambda c: abs(c.x) < 0.8 and c.z > 0.85)
    for sx in (-1, 1):
        seam(body, "X", sx * 0.745, lambda c: -2.16 < c.y < -0.99 and c.z > 0.7)
        seam(body, "X", sx * 0.72, lambda c: 1.47 < c.y < 2.2 and c.z > 0.8)
    seam(body, "Z", 0.6, lambda c: c.y > 2.1 and abs(c.x) < 0.72)
    seam(body, "Y", 0.04, lambda c: abs(c.x) > 0.6 and 0.9 <= c.z)     # (the door's gap reaches the belt)
    bmesh.ops.dissolve_degenerate(body, dist=2e-4, edges=body.edges)   # (where two gaps cross, the cuts leave slivers)
    bmesh.ops.triangulate(body, faces=[f for f in body.faces if len(f.verts) > 4])
    hood_line = [(x, outline_y(x) + 0.05 + 0.04 * (abs(x) / 0.74) ** 2) for x in [-0.745 + 1.49 * k / 12 for k in range(13)]]
    if hood_open:                                             # the engine bay, open to the sky
        bay = prism([(x, y) for x, y in hood_line] + [(0.745, -0.99), (-0.745, -0.99)], "Z", 0.55, 1.3)
        body = s.boolean(body, bay, "DIFFERENCE")
    for wy in (-WHEELBASE / 2, WHEELBASE / 2):
        body = s.boolean(body, s.rcyl(WHEEL_R + 0.045, BODY_W + 0.2, (0, wy, WHEEL_R), axis="X", seg=36, r=0), "DIFFERENCE")
        for sx in (-1, 1):                                    # the dark liner of every arch: a curved shell over the wheel, not a box
            liner = s.boolean(s.rcyl(WHEEL_R + 0.047, 0.34, (sx * 0.7, wy, WHEEL_R), axis="X", seg=32, r=0),
                              s.rcyl(WHEEL_R + 0.027, 0.5, (sx * 0.7, wy, WHEEL_R), axis="X", seg=32, r=0), "DIFFERENCE")
            liner = s.boolean(liner, s.rbox((0.5, 1.0, 0.5), (sx * 0.7, wy, WHEEL_R + 0.23), r=0), "INTERSECT")
            p.add("Accent", liner)
    s.bevel_edges(body, 0.01, 2, angle=50)
    bmesh.ops.dissolve_degenerate(body, dist=2e-4, edges=body.edges)
    lips = []
    for wy in (-WHEELBASE / 2, WHEELBASE / 2):                # the flared lip round every wheel arch
        for sx in (-1, 1):
            pts = []
            for k in range(15):
                t = math.radians(8 + 164 * k / 14)
                y, z = wy + (WHEEL_R + 0.049) * math.cos(t), WHEEL_R + (WHEEL_R + 0.049) * math.sin(t)
                pts.append((sx * (flank(y, z) - 0.002), y, z))
            lips.append(s.tube(pts, 0.013, res=1, segments_per=2))
    # the cabin: the glass, and over it a painted skin (roof, A and C pillars) and the black B pillar
    glass = cab_loft(0.0)
    skin = s.boolean(cab_loft(0.003), cab_loft(-0.012), "DIFFERENCE")
    paint = s.rbox((1.8, 1.6, 0.3), (0, 0.22, 1.372 + 0.15), r=0)                        # the roof
    for sx in (-1, 1):
        x0, x1 = (0.57, 1.0) if sx > 0 else (-1.0, -0.57)
        for cut in (band_box((-1.1, 0.88), (-0.3, 1.42), 0.045, 0.035, x0, x1),         # A
                    band_box((1.52, 0.88), (0.72, 1.42), 0.04, 0.13, x0, x1)):          # C (wide, over the rear quarter)
            paint = s.boolean(paint, cut, "UNION")
    painted = s.boolean(s.boolean(cab_loft(0.003), cab_loft(-0.012), "DIFFERENCE"), paint, "INTERSECT")
    bpost = s.rbox((2.0, 0.09, 0.5), (0, 0.06, 1.14), r=0)
    bpost = s.boolean(bpost, s.rbox((1.14, 0.2, 0.6), (0, 0.06, 1.13), r=0), "DIFFERENCE")
    dark(s.boolean(skin, bpost, "INTERSECT"))
    rails = []
    for sx in (-1, 1):                                        # the drip rail over the side windows
        pts = []
        for k in range(9):
            y = -0.3 + 1.04 * k / 8
            a, b, zc = cab_ring(y)
            z = 1.372
            x = a * max(0.0, 1 - min(1.0, (z - zc) / b) ** 5) ** 0.2
            pts.append((sx * (x + 0.006), y, z))
        rails.append(s.tube(pts, 0.008, res=1, segments_per=2))
        dark(s.rbox((0.022, 2.4, 0.024), (sx * 0.722, 0.21, 0.938), r=0.006, seg=1))        # the belt seal along the glass' foot
    dark(s.rbox((1.42, 0.07, 0.03), (0, -1.1, 0.885), r=0.01, seg=1))                      # the cowl under the windscreen
    dark(s.rbox((1.4, 0.05, 0.02), (0, 1.5, 0.945), r=0.008, seg=1))                       # …and the rear screen's foot
    hood = None
    if hood_open:                                             # the hood: the top over the bay, as thin as a panel, swung up on its hinges
        bm = bmesh.new()
        grid = []
        nx, ny = 12, 10
        for i in range(ny + 1):
            row = []
            for j in range(nx + 1):
                x = -0.735 + 1.47 * j / nx
                y0 = outline_y(x) + 0.055 + 0.04 * (abs(x) / 0.74) ** 2
                y = y0 + (-0.995 - y0) * i / ny
                w = half_width(y) - 0.14
                z = _curve(TOP, y) - 0.006 * min(1.0, abs(x) / max(0.2, w)) ** 2 + 0.003
                row.append((x, y, z))
            grid.append(row)
        top = [[bm.verts.new(c) for c in row] for row in grid]
        bot = [[bm.verts.new((x, y, z - 0.022)) for x, y, z in row] for row in grid]
        for i in range(ny):
            for j in range(nx):
                bm.faces.new((top[i][j], top[i][j + 1], top[i + 1][j + 1], top[i + 1][j]))
                bm.faces.new((bot[i][j], bot[i + 1][j], bot[i + 1][j + 1], bot[i][j + 1]))
        rim_t = [top[0][j] for j in range(nx + 1)] + [top[i][nx] for i in range(1, ny + 1)] + [top[ny][j] for j in range(nx - 1, -1, -1)] + [top[i][0] for i in range(ny - 1, 0, -1)]
        rim_b = [bot[0][j] for j in range(nx + 1)] + [bot[i][nx] for i in range(1, ny + 1)] + [bot[ny][j] for j in range(nx - 1, -1, -1)] + [bot[i][0] for i in range(ny - 1, 0, -1)]
        for k in range(len(rim_t)):
            bm.faces.new((rim_t[k], rim_b[k], rim_b[(k + 1) % len(rim_b)], rim_t[(k + 1) % len(rim_t)]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        hood = bm
        hinge = (-0.995, _curve(TOP, -0.995))
        s.place(hood, (0, -hinge[0], -hinge[1]))
        s.place(hood, rot=(-math.radians(50), 0, 0))   # (open under 1.75 m: not a tall piece of furniture)
        s.place(hood, (0, hinge[0], hinge[1]))
        p.add("Accent", s.rbox((0.62, 0.55, 0.26), (0, -1.55, 0.66), r=0.03), s.rbox((0.3, 0.26, 0.22), (0.5, -1.85, 0.66), r=0.02),
              s.rbox((1.46, 1.1, 0.03), (0, -1.55, 0.55), r=0.004, seg=1))                                   # the block, the battery, the bay's dark floor
        for sx in (-1, 1):                                    # the bay's inner walls (the wing's inside)
            p.add("Accent", s.rbox((0.02, 1.1, 0.3), (sx * 0.735, -1.55, 0.7), r=0.004, seg=1))
        p.add("Trim", s.rbox((0.5, 0.18, 0.06), (0, -1.5, 0.81), r=0.02), s.rcyl(0.11, 0.08, (-0.45, -1.4, 0.76), seg=14),
              rod((0.0, -1.85, 0.7), (0.0, -2.02, 0.62), 0.05, seg=10), rod((0.66, -2.0, 0.8), (0.6, -1.5, 1.345), 0.008, seg=6))  # …and the hood's prop
        ex += [(s.rcyl(0.04, 0.03, (-0.15, -1.7, 0.8), seg=10, r=0.004), "yellow"), (s.rcyl(0.035, 0.03, (0.2, -1.4, 0.8), seg=10, r=0.004), "blue")]  # oil and washer caps
    p.add("Body", [body, painted] + rails + lips + ([hood] if hood else []))
    p.add("Trim", glass)
    if extras is not None:                                    # what one sees through the glass: the deck, seats, the dash, the wheel
        ex.append((s.rbox((1.3, 2.2, 0.03), (0, 0.2, 0.94), r=0.008, seg=1), "black"))
        for sx in (-1, 1):
            ex.append((s.rbox((0.46, 0.12, 0.42), (sx * 0.36, 0.05, 1.06), r=0.05, seg=2, rot=(-0.2, 0, 0)), "canvas"))
            ex.append((s.rbox((0.22, 0.08, 0.12), (sx * 0.36, 0.11, 1.29), r=0.035, seg=2, rot=(-0.2, 0, 0)), "canvas"))
            ex.append((s.rbox((0.2, 0.08, 0.1), (sx * 0.36, 0.8, 1.215), r=0.03, seg=2, rot=(-0.25, 0, 0)), "canvas"))
        ex.append((s.rbox((1.2, 0.13, 0.34), (0, 0.73, 1.04), r=0.05, seg=2, rot=(-0.25, 0, 0)), "canvas"))
        ex.append((s.rbox((1.34, 0.36, 0.1), (0, -0.76, 0.97), r=0.04, seg=2), "black"))
        ex.append((s.rbox((0.34, 0.2, 0.07), (-0.36, -0.68, 1.03), r=0.03, seg=2), "black"))                       # the binnacle
        ring = [(-0.36 + 0.17 * math.cos(2 * math.pi * k / 12), -0.49 - 0.07 * math.sin(2 * math.pi * k / 12), 1.06 + 0.16 * math.sin(2 * math.pi * k / 12)) for k in range(13)]
        ex.append((s.tube(ring, 0.014, res=1, segments_per=1), "black"))
        ex.append((s.rbox((0.3, 0.03, 0.03), (-0.36, -0.49, 1.06), r=0.01, seg=1), "black"))
        ex.append((rod((-0.36, -0.49, 1.06), (-0.36, -0.68, 0.99), 0.02, seg=6), "black"))
        ex.append((s.rbox((0.2, 0.03, 0.06), (0, -0.36, 1.3), r=0.012, seg=1), "black"))                           # the mirror on the screen
        for wx, wr in ((-0.3, 0.07), (0.28, 0.07)):           # the wipers, parked on the cowl
            ex.append((s.rbox((0.5, 0.018, 0.012), (wx, -1.09, 0.905), r=0.004, seg=1, rot=(0.3, 0, wr)), "black"))
        ex.append((s.rcyl(0.034, 0.14, (0.45, yr - 0.01, 0.29), axis="Y", seg=12, r=0.006), "chrome"))            # the tail pipe
        ex.append((rod((0.45, 0.62, 1.405), (0.45, 0.7, 1.44), 0.012, seg=6), "black"))                            # the aerial
    # the bumpers: painted, wrapping round the corners, a black rubbing strip along them, the air dam under the nose
    for front in (True, False):
        z0 = 0.31 if front else 0.33
        p.add("Body", plan_band(front, rounded(-0.03, 0.06, z0, z0 + 0.2, 0.035), 0.24))
        dark(plan_band(front, rounded(0.045, 0.07, z0 + 0.09, z0 + 0.125, 0.008), 0.22))
    p.add("Accent", plan_band(True, rounded(-0.04, 0.035, 0.26, 0.315, 0.012), 0.12))
    # the nose: the grille between the lamps, the lamps in their dark bezels, the indicators under them
    p.add("Accent", s.rbox((0.6, 0.05, 0.115), (0, yf - 0.002, 0.605), r=0.012, seg=1))
    ex += [(s.rbox((0.56, 0.012, 0.012), (0, yf - 0.03, 0.57 + k * 0.024), r=0.003, seg=1), "chrome") for k in range(4)]
    ex += [(s.rbox((0.38, 0.016, 0.1), (0, yf - 0.068, 0.41), r=0.004, seg=1), "white2"), (s.rbox((0.4, 0.016, 0.1), (0, yr + 0.012, 0.64), r=0.004, seg=1), "white2")]
    p.add("Accent", s.rbox((0.86, 0.03, 0.06), (0, yf - 0.058, 0.355), r=0.015, seg=1))                           # the lower intake
    for sx in (-1, 1):
        x = sx * 0.475
        y = outline_y(0.475)
        p.add("Accent", s.rbox((0.35, 0.05, 0.13), (x, y + 0.004, 0.605), r=0.02, seg=2, rot=(0, 0, sx * 0.12)))   # the bezel
        p.add("Eye", s.rbox((0.32, 0.04, 0.1), (x, y - 0.02, 0.605), r=0.02, seg=2, rot=(0, 0, sx * 0.12)))
        ex.append((s.rbox((0.12, 0.03, 0.045), (sx * 0.71, outline_y(0.71) - 0.005, 0.6), r=0.01, seg=1, rot=(0, 0, sx * 0.55)), "orange"))   # the corner indicators
        ex.append((s.rcyl(0.04, 0.03, (sx * 0.56, yf - 0.062, 0.4), axis="Y", seg=12, r=0.006), "white2"))         # the fog lamps in the bumper
        # the tail lamps (where the street's copy puts its lenses), the reversing lamps, the boot's black garnish between
        p.add("Accent", s.rbox((0.37, 0.1, 0.13), (sx * 0.49, yr - 0.03, 0.665), r=0.03, seg=2, rot=(0, 0, sx * -0.08)))
        ex.append((s.rbox((0.34, 0.09, 0.1), (sx * 0.49, yr - 0.015, 0.665), r=0.022, seg=2, rot=(0, 0, sx * -0.08)), "red"))
        ex.append((s.rbox((0.1, 0.02, 0.045), (sx * 0.24, yr + 0.016, 0.74), r=0.008, seg=1), "white2"))
        # the mirrors on the doors' front corners, the door handles under the shoulder line
        p.add("Body", s.rbox((0.15, 0.09, 0.1), (sx * 0.925, -0.86, 0.99), r=0.03, seg=2), s.rbox((0.14, 0.06, 0.09), (sx * 0.8, -0.88, 0.935), r=0.012, seg=1))
        dark(s.rbox((0.012, 0.075, 0.08), (sx * 0.996, -0.86, 0.99), r=0.006, seg=1))
        for hy in (-0.14, 0.84):
            dark(s.rbox((0.012, 0.16, 0.04), (sx * (flank(hy, 0.84) - 0.002), hy, 0.84), r=0.006, seg=1))
            ex.append((s.rbox((0.022, 0.13, 0.02), (sx * (flank(hy, 0.84) + 0.004), hy, 0.84), r=0.008, seg=2), "chrome"))
        dark(s.rbox((0.016, 1.86, 0.035), (sx * (flank(0, 0.56) + 0.004), 0.0, 0.56), r=0.006, seg=1))           # the rubbing strip
        dark(s.rbox((0.03, 1.86, 0.06), (sx * (flank(0, 0.33) - 0.004), 0.0, 0.315), r=0.01, seg=1))             # the sill's cover
    dark(s.rbox((0.62, 0.02, 0.06), (0, yr + 0.003, 0.74), r=0.008, seg=1))
    if wheels:
        for wy in (-WHEELBASE / 2, WHEELBASE / 2):
            for sx in (-1, 1):
                if extras is None:
                    wheel(p, (sx * TRACK, wy, WHEEL_R))
                else:
                    p.add("Accent", tyre((sx * TRACK, wy, WHEEL_R), "X"))
                    ex += alloy((sx * (TRACK + 0.03), wy, WHEEL_R))
    return yf, yr


def details(extras, dz=0.0):
    """What the sedan handed back (its plates, lenses, alloys, chrome) as one printed part, lifted with the car."""
    for b, _ in extras:
        if dz:
            s.place(b, (0, 0, dz))
    if extras:
        mc.plates("Print", [], extras)


def lift(p, raised):
    """A floor-plate two-post lift (the common workshop hoist), the posts beside the car's middle. Real construction:
    each column a formed steel channel 3 m tall, open on its inner face where the carriage rides up it on its locking
    ladder, standing on a base plate held by four anchor bolts, a cap and the cable sheave on top, rubber door guards
    on its edges; two telescopic arms per carriage (a box section and a smaller one sliding out of it) pinned to it, a
    toothed restraint arc at each pivot, screw-up rubber pads at their ends; the power unit — motor, white oil tank,
    the up button and the lowering lever — on the front of the right column, its hose down into the diamond-plate
    cover that hides the hoses and cables crossing between the columns. Raised, the arms' pads sit under the car's
    jacking points; lowered, they are swung in along the columns, out of the bay.
    Parts have their own materials (AccentLift…, PartSurfaces): the lift is no longer painted in the car's colour."""
    h = 2.95
    ax = SILL + 1.55 - 0.125 if raised else 0.13             # the arms' height (raised: the pads' tops at the car's sill)
    for sx in (-1, 1):
        x = sx * 1.42
        col = s.rbox((0.3, 0.32, h), (x, 0, h / 2), r=0.012, seg=2, vertical_only=True)
        col = s.boolean(col, s.rbox((0.25, 0.26, h - 0.1), (x + sx * 0.005, 0, h / 2 + 0.02), r=0.004, seg=1))   # hollow channel
        col = s.boolean(col, s.rbox((0.1, 0.12, h - 0.3), (x - sx * 0.14, 0, h / 2 + 0.05), r=0.01, seg=1))     # its open inner face
        p.add("AccentLiftColumn", col)
        p.add("AccentLiftCap", s.rbox((0.34, 0.36, 0.06), (x, 0, h + 0.03), r=0.012, seg=2),
              s.rcyl(0.1, 0.07, (x, 0, h + 0.1), axis="Y", seg=18, r=0.008, bevel_seg=1))      # the sheave's housing
        p.add("AccentLiftRack", s.rbox((0.02, 0.05, h - 0.45), (x + sx * 0.02, 0, h / 2 + 0.05), r=0.003, seg=1))
        for k in range(26):                                   # the locking ladder's rungs, seen through the slot
            p.add("AccentLiftRack", s.rbox((0.03, 0.07, 0.012), (x + sx * 0.01, 0, 0.35 + 0.095 * k), r=0.002, seg=1))
        p.add("AccentLiftPlate", s.rbox((0.5, 0.52, 0.02), (x, 0, 0.01), r=0.006, seg=1))
        for bx in (-0.19, 0.19):
            for by in (-0.2, 0.2):
                p.add("AccentLiftBolt", s.rcyl(0.022, 0.03, (x + bx, by, 0.03), seg=6, r=0.003, bevel_seg=1),
                      s.rcyl(0.01, 0.05, (x + bx, by, 0.05), seg=8, r=0.002, bevel_seg=1))
        for gy in (-1, 1):                                    # the door guards on the column's inner edges
            p.add("AccentLiftGuard", s.rbox((0.04, 0.03, 1.0), (x - sx * 0.15, gy * 0.16, 1.15), r=0.01, seg=2))
        # the carriage: a box riding in the channel, its two pivot plates out toward the car
        cz = ax + 0.25
        p.add("AccentLiftCarriage", s.rbox((0.16, 0.2, 0.62), (x - sx * 0.06, 0, cz), r=0.012, seg=2),
              s.rbox((0.2, 0.4, 0.02), (x - sx * 0.22, 0, ax + 0.06), r=0.006, seg=1),
              s.rbox((0.2, 0.4, 0.02), (x - sx * 0.22, 0, ax - 0.06), r=0.006, seg=1))
        for ay in (-1, 1):
            pv = Vector((x - sx * 0.25, ay * 0.13, ax))
            pad = Vector((sx * 0.64, ay * 0.85, ax)) if raised else Vector((sx * 1.08, ay * 1.08, ax))
            d = (pad - pv).normalized()
            reach = (pad - pv).length
            mid = pv + d * (reach * 0.55)
            p.add("AccentLiftArm", rod(tuple(pv - Vector((0, 0, 0.08))), tuple(pv + Vector((0, 0, 0.08))), 0.022, seg=10),   # the pin
                  orient_box(pv, mid + d * 0.05, 0.11, 0.075), orient_box(mid - d * 0.1, pad, 0.085, 0.06))
            arc = s.rcyl(0.1, 0.02, tuple(pv + Vector((0, 0, 0.075))), seg=20, r=0.003, bevel_seg=1)
            p.add("AccentLiftRack", arc)                      # the restraint gear over the pivot
            p.add("AccentLiftPost", s.rcyl(0.022, 0.07, (pad.x, pad.y, ax + 0.06), seg=10, r=0.004, bevel_seg=1))
            p.add("AccentLiftPad", s.rcyl(0.07, 0.035, (pad.x, pad.y, ax + 0.105), seg=20, r=0.008, bevel_seg=1))
    # the power unit on the front of the right column (Blender +x), its hose into the cover
    ux, uy = 1.42, -0.16
    p.add("AccentLiftMotor", s.rcyl(0.085, 0.3, (ux, uy - 0.1, 1.16), seg=18, r=0.01, bevel_seg=1),
          s.rbox((0.22, 0.03, 0.5), (ux, uy - 0.015, 1.05), r=0.006, seg=1))
    p.add("AccentLiftTank", s.rbox((0.15, 0.15, 0.3), (ux, uy - 0.1, 0.84), r=0.02, seg=2))
    p.add("AccentLiftButton", s.rbox((0.06, 0.035, 0.08), (ux - 0.12, uy - 0.03, 1.12), r=0.008, seg=1))
    p.add("AccentLiftArm", rod((ux + 0.1, uy - 0.03, 0.9), (ux + 0.17, uy - 0.08, 0.98), 0.008, seg=6))       # lowering lever
    p.add("AccentLiftHose", s.tube([(ux - 0.05, uy - 0.1, 0.68), (ux - 0.12, uy - 0.16, 0.3), (ux - 0.22, uy - 0.1, 0.06),
                                    (ux - 0.4, -0.05, 0.03)], 0.012, res=1, segments_per=4))
    cover = prism([(-0.22, 0.0), (-0.21, 0.012), (-0.12, 0.06), (0.12, 0.06), (0.21, 0.012), (0.22, 0.0)], "X", -1.17, 1.17,
                  bevel=0.006, seg=2)
    p.add("AccentLiftCover", cover)                           # the diamond-plate cover over the lines


def orient_box(a, b, w, hgt):
    """A rectangular tube from a to b (a horizontal arm): w wide, hgt tall, its rounded edges along it."""
    a, b = Vector(a), Vector(b)
    d = b - a
    bm = s.rbox((w, d.length, hgt), (0, 0, 0), r=0.01, seg=2)
    s.place(bm, rot=(0, 0, math.atan2(-d.x, d.y)))
    return s.place(bm, tuple((a + b) / 2))


def underside(p, dz):
    """What one sees walking under the car on the lift: the dark floor pan between the sills, the front subframe and the
    oil pan, the exhaust from the engine down the tunnel to its silencers, the fuel tank ahead of the rear axle, the rear
    beam with its springs, the brake discs behind the wheels."""
    z0 = SILL + dz
    p.add("AccentUnderPan", s.rbox((1.62, 2.0, 0.03), (0, 0.0, z0 - 0.012), r=0.01, seg=1))        # (between the arches, under the body)
    p.add("AccentUnderAxle", s.rbox((1.3, 0.12, 0.08), (0, -1.15, z0 - 0.02), r=0.02, seg=1),          # front subframe
          s.rbox((0.12, 0.7, 0.07), (-0.45, -1.3, z0 - 0.02), r=0.02, seg=1), s.rbox((0.12, 0.7, 0.07), (0.45, -1.3, z0 - 0.02), r=0.02, seg=1),
          s.rbox((1.35, 0.1, 0.1), (0, WHEELBASE / 2 - 0.05, z0 - 0.01), r=0.03, seg=1))             # rear beam
    for sx in (-1, 1):
        p.add("AccentUnderAxle", rod((sx * 0.45, -WHEELBASE / 2, WHEEL_R + dz), (sx * 0.12, -WHEELBASE / 2 + 0.05, WHEEL_R + dz + 0.05), 0.025, seg=8))  # drive shafts
        for wy in (-WHEELBASE / 2, WHEELBASE / 2):
            p.add("AccentUnderDisc", s.rcyl(0.15, 0.025, (sx * (TRACK - 0.12), wy, WHEEL_R + dz), axis="X", seg=20, r=0.003, bevel_seg=1))
    for sx in (-1, 1):                                       # the rear coil springs
        coil = [(sx * 0.55 + 0.05 * math.cos(t), WHEELBASE / 2 - 0.05 + 0.05 * math.sin(t), z0 - 0.06 + 0.012 * t)
                for t in (k * 0.6 for k in range(22))]
        p.add("AccentUnderAxle", s.tube(coil, 0.008, res=1, smooth=False, segments_per=1))
    p.add("AccentUnderOil", s.rbox((0.45, 0.35, 0.12), (0, -1.55, z0 - 0.05), r=0.03, seg=2))
    p.add("AccentUnderTank", s.rbox((1.0, 0.5, 0.18), (0, 0.85, z0 - 0.07), r=0.06, seg=2))
    pipe = [(0.0, -1.7, z0 - 0.04), (0.05, -1.2, z0 - 0.05), (0.05, 0.2, z0 - 0.05), (0.3, 0.6, z0 - 0.06), (0.32, 1.5, z0 - 0.06),
            (0.4, 2.1, z0 - 0.05)]
    p.add("AccentUnderExhaust", s.tube(pipe, 0.028, res=1, segments_per=3),
          s.rcyl(0.07, 0.45, (0.05, -0.4, z0 - 0.06), axis="Y", seg=16, r=0.015, bevel_seg=1),          # the middle silencer
          s.rbox((0.45, 0.32, 0.17), (0.32, 1.65, z0 - 0.08), r=0.07, seg=2))                            # the rear box


def jack_stand(p, x, y, top):
    """A ratchet jack stand: a pyramid of four pressed-steel legs welded to a square tube, the toothed bar through it
    with its V saddle under the car, the release lever."""
    base = 0.17
    for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        p.add("AccentStand", rod((x + dx * base, y + dy * base, 0.0), (x + dx * 0.035, y + dy * 0.035, top - 0.2), 0.024, seg=6))
    for k in range(4):                                       # the foot ring tying the legs
        a, b = [(x + dx * base, y + dy * base, 0.03) for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1))][k], \
               [(x + dx * base, y + dy * base, 0.03) for dx, dy in ((1, -1), (1, 1), (-1, 1), (-1, -1))][k]
        p.add("AccentStand", rod(a, b, 0.014, seg=6))
    p.add("AccentStand", s.rbox((0.08, 0.08, 0.1), (x, y, top - 0.22), r=0.008, seg=1))
    p.add("AccentStandBar", s.rbox((0.04, 0.04, 0.24), (x, y, top - 0.1), r=0.005, seg=1),
          s.rbox((0.1, 0.06, 0.03), (x, y, top - 0.005), r=0.006, seg=1))
    p.add("AccentStandBar", rod((x + 0.04, y, top - 0.2), (x + 0.14, y - 0.06, top - 0.13), 0.009, seg=6))


def model_car_parked():
    p, ex = Parts(), []
    sedan(p, extras=ex)
    p.finish()
    details(ex)
    return export("car_parked")


def model_car_hood_open():
    p, ex = Parts(), []
    sedan(p, hood_open=True, extras=ex)
    p.finish()
    details(ex)
    return export("car_hood_open")


def model_lift_car():
    """The lift with a sedan up on it: walk under the car (its underside at ~1.8 m)."""
    p = Parts()
    lift(p, raised=True)
    car, ex = Parts(), []
    sedan(car, extras=ex)
    for role, bms in car.roles.items():
        p.add(role, moved(bms, dz=1.55))
    underside(p, 1.55)                                       # what a player looks up at
    p.finish()
    details(ex, 1.55)
    return export("lift_car")


def model_lift_empty():
    p = Parts()
    lift(p, raised=False)
    p.finish()
    return export("lift_empty")


def model_car_on_stands():
    """A sedan up on four jack stands, its wheels off and leaning against the stands."""
    p = Parts()
    car, ex = Parts(), []
    sedan(car, wheels=False, extras=ex)
    for role, bms in car.roles.items():
        p.add(role, moved(bms, dz=0.28))
    for sy in (-1, 1):
        for sx in (-1, 1):
            jack_stand(p, sx * 0.7, sy * 0.95, 0.28 + SILL - 0.01)
    for wy in (-WHEELBASE / 2, WHEELBASE / 2):               # the bare hubs: brake discs and calipers where the wheels were
        for sx in (-1, 1):
            p.add("AccentUnderDisc", s.rcyl(0.15, 0.025, (sx * (TRACK - 0.02), wy, WHEEL_R + 0.28), axis="X", seg=24, r=0.003, bevel_seg=1),
                  s.rcyl(0.06, 0.06, (sx * (TRACK + 0.01), wy, WHEEL_R + 0.28), axis="X", seg=12, r=0.006, bevel_seg=1))
            p.add("AccentCaliper", s.rbox((0.05, 0.12, 0.08), (sx * (TRACK - 0.02), wy - 0.11, WHEEL_R + 0.28 + 0.07), r=0.015, seg=2))
    # two wheels lying flat, one standing against the car's flank
    for loc in ((-1.25, -0.6, TYRE_W / 2), (-1.25, -0.6, TYRE_W * 1.5)):
        p.add("Accent", tyre(loc, axis="Z"))
        p.add("AccentRim", rim(loc, axis="Z"))
    standing = (1.12, 0.9, WHEEL_R)
    p.add("Accent", tyre(standing, axis="X"))
    p.add("AccentRim", rim(standing, axis="X"))
    p.finish()
    details(ex, 0.28)
    return export("car_on_stands")


# --------------------------------------------------------------------------- equipment


def model_tire_changer():
    """Tire changer: a cabinet with the turntable and its four jaws on top, a tyre clamped on it, the column at the back
    with the mounting head swung over the tyre, the bead breaker arm on the side, foot pedals."""
    p = Parts()
    p.add("Body", s.rbox((0.8, 0.95, 0.75), (0, 0.05, 0.375), r=0.03))
    p.add("Accent", s.rcyl(0.3, 0.05, (0, -0.05, 0.775), seg=24, r=0.01))
    for a in range(4):
        ang = a * math.pi / 2 + math.pi / 4
        p.add("Trim", s.rbox((0.1, 0.05, 0.06), (0.24 * math.cos(ang), -0.05 + 0.24 * math.sin(ang), 0.83), r=0.01, rot=(0, 0, ang)))
    p.add("Accent", tyre((0, -0.05, 0.92), axis="Z", r=0.33, w=0.2))
    p.add("Trim", rim((0, -0.05, 0.92), axis="Z", r=0.33, w=0.2))
    p.add("Body", s.rbox((0.18, 0.2, 1.3), (0, 0.42, 0.75 + 0.65), r=0.02))
    p.add("Trim", rod((0, 0.42, 1.9), (0, -0.05, 1.9), 0.04, seg=10), rod((0, -0.05, 1.92), (0, -0.05, 1.18), 0.035, seg=10))
    p.add("Accent", s.rbox((0.12, 0.1, 0.1), (0, -0.05, 1.14), r=0.02))
    p.add("Body", rod((0.42, 0.3, 0.45), (0.62, -0.4, 0.55), 0.035, seg=8))
    p.add("Accent", s.rbox((0.16, 0.04, 0.26), (0.62, -0.42, 0.5), r=0.02))
    for x in (-0.18, 0.0, 0.18):
        p.add("Accent", s.rbox((0.1, 0.22, 0.03), (x, -0.5, 0.05), r=0.01))
    p.finish()
    return export("tire_changer")


def model_wheel_balancer():
    """Wheel balancer: a cabinet with the tool tray on top, the display at the back, the shaft out of its left side with a
    wheel clamped on it and the hood guard raised over it."""
    p = Parts()
    p.add("Body", s.rbox((0.75, 0.6, 0.85), (0.15, 0.0, 0.425), r=0.03))
    p.add("Accent", s.rbox((0.7, 0.5, 0.04), (0.15, -0.02, 0.87), r=0.01))
    p.add("Body", s.rbox((0.5, 0.08, 0.4), (0.15, 0.3, 1.1), r=0.02, rot=(math.radians(-12), 0, 0)))
    p.add("Eye", s.rbox((0.4, 0.01, 0.28), (0.15, 0.255, 1.11), r=0.01, rot=(math.radians(-12), 0, 0)))
    p.add("Trim", rod((-0.23, 0, 0.7), (-0.6, 0, 0.7), 0.025, seg=10))
    p.add("Accent", tyre((-0.45, 0, 0.7), axis="X", r=0.32, w=0.2))
    p.add("Trim", rim((-0.45, 0, 0.7), axis="X", r=0.32, w=0.2))
    hood = revolve([(0.4, -0.13), (0.42, -0.13), (0.42, 0.13), (0.4, 0.13)], seg=20, a0=math.radians(10), a1=math.radians(170))
    s.place(hood, rot=(0, math.pi / 2, 0))
    s.place(hood, (-0.45, 0.0, 0.7))
    s.place(hood, rot=(0, 0, 0))
    p.add("Body", hood)
    # the hood's arm: a post up the cabinet's left edge and a bar across into the hood (it hinged on there)
    p.add("Trim", rod((-0.19, 0.0, 0.84), (-0.19, 0.0, 1.12), 0.025, seg=10),
          rod((-0.19, 0.0, 1.12), (-0.37, 0.0, 1.12), 0.025, seg=10))
    p.finish()
    return export("wheel_balancer")


def model_tire_stack():
    """Five worn tyres stacked on the floor, each a little off the one under it."""
    p = Parts()
    offs = [(0, 0), (0.03, -0.02), (-0.02, 0.03), (0.04, 0.02), (-0.03, -0.03)]
    for k, (dx, dy) in enumerate(offs):
        p.add("Accent", tyre((dx, dy, TYRE_W / 2 + k * TYRE_W), axis="Z", seg=20))
    p.finish()
    return export("tire_stack")


def model_engine_hoist():
    """A folding engine hoist (shop crane): two legs forward on casters, the mast, the boom with its hydraulic ram, a chain
    and a hook; 1.0 x 1.7 x 1.9."""
    p = Parts()
    for sx in (-1, 1):
        p.add("Body", rod((sx * 0.12, 0.55, 0.08), (sx * 0.4, -1.05, 0.08), 0.04, seg=6))
        stem, wh = caster(sx * 0.4, -1.0, 0.06, wheel_r=0.04)
        p.add("Trim", stem)
        p.add("Accent", wh)
        stem, wh = caster(sx * 0.18, 0.6, 0.06, wheel_r=0.04)
        p.add("Trim", stem)
        p.add("Accent", wh)
    p.add("Body", s.rbox((0.4, 0.1, 0.08), (0, 0.6, 0.1), r=0.01), s.rbox((0.1, 0.1, 1.5), (0, 0.55, 0.85), r=0.01))
    p.add("Body", rod((0, 0.6, 1.55), (0, -0.85, 1.85), 0.05, seg=6))
    p.add("Trim", rod((0, 0.5, 0.6), (0, 0.0, 1.62), 0.035, seg=10))
    p.add("Accent", rod((0, 0.5, 0.6), (0, 0.35, 0.9), 0.05, seg=10))
    p.add("Trim", rod((0, -0.85, 1.83), (0, -0.85, 1.25), 0.012, seg=6))
    p.add("Accent", s.rbox((0.05, 0.03, 0.1), (0, -0.85, 1.2), r=0.01))
    p.finish()
    return export("engine_hoist")


def model_air_compressor():
    """An air compressor: a horizontal tank on feet, the motor and the pump on a plate over it, the belt guard, a gauge."""
    p = Parts()
    tank = s.lathe([(0.0, -0.6), (0.2, -0.59), (0.25, -0.5), (0.25, 0.5), (0.2, 0.59), (0.0, 0.6)], seg=20)
    s.place(tank, rot=(0, math.pi / 2, 0))
    s.place(tank, (0, 0, 0.33))
    p.add("Body", tank)
    for x in (-0.4, 0.4):
        p.add("Accent", s.rbox((0.08, 0.36, 0.1), (x, 0, 0.05), r=0.01))
    p.add("Accent", s.rbox((0.8, 0.36, 0.03), (0, 0, 0.6), r=0.01), s.rcyl(0.12, 0.3, (-0.2, 0, 0.75), axis="X", seg=16))
    p.add("Trim", s.rbox((0.25, 0.22, 0.22), (0.2, 0, 0.73), r=0.03), s.rcyl(0.06, 0.03, (0.45, -0.2, 0.5), axis="Y", seg=12))
    p.add("Body", s.rbox((0.1, 0.34, 0.28), (0.02, 0, 0.75), r=0.04))
    p.finish()
    return export("air_compressor")


def model_oil_drain():
    """A wheeled waste-oil drainer, 1.55 m to the bowl's rim: a ribbed steel tank on a base ring with four casters, a
    filler cap, a pressure gauge and a sight tube on it, a push handle, a telescopic riser with its clamp collar, a
    wide bowl with a rolled rim and a strainer in it, the drain hose coiled on its hook."""
    p = Parts()
    tank = s.lathe([(0.0, 0.1), (0.2, 0.1), (0.262, 0.13), (0.28, 0.2), (0.28, 0.5), (0.262, 0.57), (0.16, 0.63), (0.0, 0.64)], seg=28)
    for z in (0.26, 0.44):
        s.groove(tank, "Z", z, 0.012, -0.006)                                         # rolled ribs stand out
    p.add("Body", tank, s.rbox((0.5, 0.5, 0.018), (0, 0, 0.1), r=0.006, seg=1))
    for a in range(4):
        ang = a * math.pi / 2 + math.pi / 4
        stem, wh = caster(0.26 * math.cos(ang), 0.26 * math.sin(ang), 0.1, wheel_r=0.035)
        p.add("Trim", stem)
        p.add("Accent", wh)
    p.add("Trim", rod((0, 0, 0.6), (0, 0, 1.05), 0.034, seg=14), rod((0, 0, 0.98), (0, 0, 1.36), 0.024, seg=14),
          s.rcyl(0.044, 0.05, (0, 0, 1.04), seg=14, r=0.006), rod((0.044, 0, 1.04), (0.1, 0, 1.04), 0.007, seg=6), s.ball(0.016, (0.1, 0, 1.04), seg=8),  # collar, its screw
          s.rcyl(0.04, 0.03, (0.15, -0.1, 0.63), seg=12, r=0.006),                                                                                  # filler cap
          rod((-0.12, 0.1, 0.6), (-0.12, 0.1, 0.7), 0.006, seg=6), s.rcyl(0.035, 0.022, (-0.12, 0.088, 0.725), axis="Y", seg=14, r=0.004),            # gauge
          rod((0.283, 0.03, 0.2), (0.283, 0.03, 0.5), 0.007, seg=6))                                                                               # sight tube
    # the push handle: a hoop from the tank's back
    p.add("Trim", s.tube([(-0.14, 0.24, 0.5), (-0.16, 0.34, 0.86), (0.0, 0.36, 0.92), (0.16, 0.34, 0.86), (0.14, 0.24, 0.5)], 0.012, res=2, segments_per=4))
    # the bowl: deep, a rolled rim, a strainer plate
    bowl = s.lathe([(0.0, 1.335), (0.035, 1.335), (0.06, 1.37), (0.2, 1.5), (0.228, 1.53), (0.24, 1.545), (0.232, 1.556), (0.216, 1.545), (0.19, 1.515), (0.05, 1.395), (0.0, 1.39)], seg=28)
    p.add("Body", bowl)
    p.add("Accent", s.rcyl(0.1, 0.006, (0, 0, 1.44), seg=18, r=0.001, bevel_seg=1))
    # the hose: from the tank's foot up to a hook on the handle
    p.add("Accent", s.tube([(0.2, 0.18, 0.16), (0.3, 0.3, 0.3), (0.26, 0.38, 0.62), (0.15, 0.37, 0.84), (0.1, 0.4, 0.7), (0.1, 0.4, 0.55)], 0.013, res=2, segments_per=5))
    p.finish()
    return export("oil_drain")


def model_hose_reel():
    """A wall hose reel: a bracket flush with the wall, the drum with coiled air hose, its end with the nozzle hanging."""
    p = Parts()
    yb = 0.1
    p.add("Accent", s.rbox((0.36, 0.02, 0.36), (0, yb - 0.01, 1.85), r=0.01))
    for x in (-0.12, 0.12):
        p.add("Body", s.rbox((0.02, 0.27, 0.4), (x, yb - 0.145, 1.85), r=0.008))
    yc = -0.09                                                   # the drum's axle: its discs clear of the wall
    p.add("Body", s.rcyl(0.17, 0.02, (-0.11, yc, 1.85), axis="X", seg=20), s.rcyl(0.17, 0.02, (0.11, yc, 1.85), axis="X", seg=20))
    p.add("Accent", s.rcyl(0.13, 0.2, (0, yc, 1.85), axis="X", seg=20, r=0.02))
    p.add("Accent", s.tube([(0, yc - 0.12, 1.75), (0, yc - 0.16, 1.5), (0.04, yc - 0.14, 1.25)], 0.012, smooth=True))
    p.add("Trim", s.rbox((0.04, 0.03, 0.12), (0.04, yc - 0.14, 1.2), r=0.01))
    p.finish()
    return export("hose_reel")


def model_floor_jack():
    """A trolley jack 0.34 x 1.0 m: two profiled side plates tied by cross tubes, steel rollers at the front and swivel
    casters at the back, the lifting arm half raised with its ribbed saddle, the pump and its ram between the plates, the
    handle socket and a long handle with a rubber grip standing back."""
    p = Parts()
    side = [(-0.52, 0.03), (-0.5, 0.13), (-0.2, 0.17), (0.3, 0.17), (0.46, 0.13), (0.48, 0.04), (0.3, 0.03), (0.2, 0.06), (-0.3, 0.06), (-0.4, 0.03)]
    for sx in (-1, 1):
        p.add("Body", prism(side, "X", sx * 0.12 - 0.012, sx * 0.12 + 0.012, bevel=0.006, seg=1))
    p.add("Body", s.rbox((0.25, 0.22, 0.012), (0, 0.3, 0.172), r=0.004, seg=1))                    # the cover plate over the pump
    for y in (-0.44, 0.0, 0.42):
        p.add("Trim", rod((-0.13, y, 0.1), (0.13, y, 0.1), 0.012, seg=8))
    # front rollers (steel), rear casters
    for sx in (-1, 1):
        p.add("Trim", s.rcyl(0.045, 0.05, (sx * 0.155, -0.44, 0.045), axis="X", seg=16, r=0.006))
        stem, wh = caster(sx * 0.15, 0.44, 0.08, wheel_r=0.032)
        p.add("Trim", stem)
        p.add("Accent", wh)
    # the lifting arm and its saddle
    a, b = Vector((0, 0.05, 0.12)), Vector((0, -0.42, 0.25))
    for sx in (-1, 1):
        p.add("Body", rod((sx * 0.06, a.y, a.z), (sx * 0.06, b.y, b.z), 0.022, seg=8))
    p.add("Trim", rod((-0.09, b.y, b.z), (0.09, b.y, b.z), 0.014, seg=8), s.rcyl(0.065, 0.022, (0, b.y, b.z + 0.03), seg=20, r=0.004),
          *[s.rbox((0.11, 0.012, 0.008), (0, b.y, b.z + 0.043), r=0.002, seg=1, rot=(0, 0, k * math.pi / 3)) for k in range(3)])
    # the pump: ram, block, handle socket
    p.add("Trim", rod((0, 0.02, 0.13), (0, 0.24, 0.11), 0.022, seg=12), s.rbox((0.12, 0.16, 0.09), (0, 0.32, 0.115), r=0.012, seg=2),
          s.rcyl(0.012, 0.03, (0.07, 0.38, 0.13), axis="X", seg=8, r=0.003))                         # the release valve
    p.add("Body", rod((0, 0.4, 0.13), (0, 0.5, 0.3), 0.03, seg=12))
    p.add("Trim", rod((0, 0.48, 0.27), (0, 0.86, 0.92), 0.015, seg=10))
    p.add("Accent", rod((0, 0.79, 0.8), (0, 0.875, 0.945), 0.021, seg=12))                         # the grip
    p.finish()
    return export("floor_jack")


def model_oil_drums():
    """Three oil drums on a wooden pallet, one with a hand pump in its bung."""
    p = Parts()
    p.add("Accent", s.rbox((1.2, 1.0, 0.13), (0, 0, 0.065), r=0.01))
    for x, y in ((-0.3, -0.24), (0.3, -0.24), (0.0, 0.26)):
        drum = s.rcyl(0.29, 0.88, (x, y, 0.13 + 0.44), seg=22, r=0.02)
        for z in (0.36, 0.72):
            s.groove(drum, "Z", 0.13 + z, 0.012, 0.006)
        p.add("Body", drum)
    p.add("Trim", rod((0.0, 0.26, 1.01), (0.0, 0.26, 1.35), 0.02, seg=8), rod((0.0, 0.26, 1.3), (0.15, 0.26, 1.3), 0.012, seg=6))
    p.finish()
    return export("oil_drums")


def model_welding_cart():
    """A welding cart: a two-wheel trolley with the welder on its shelf, a gas cylinder chained at the back, coiled leads."""
    p = Parts()
    p.add("Accent", s.rbox((0.5, 0.7, 0.03), (0, 0, 0.18), r=0.01), s.rbox((0.5, 0.06, 0.8), (0, 0.32, 0.55), r=0.01))
    p.add("Body", s.rbox((0.4, 0.55, 0.32), (0, -0.05, 0.36), r=0.03))
    p.add("Eye", s.rbox((0.12, 0.01, 0.06), (0.08, -0.33, 0.44), r=0.005))
    p.add("Trim", s.rcyl(0.11, 1.15, (0, 0.5, 0.65), seg=16, r=0.03), s.rcyl(0.04, 0.08, (0, 0.5, 1.26), seg=10))
    for x in (-0.24, 0.24):
        p.add("Accent", s.rcyl(0.12, 0.05, (x, 0.32, 0.12), axis="X", seg=14))
    p.add("Accent", s.tube([(0.2, -0.3, 0.3), (0.32, -0.2, 0.55), (0.25, 0.0, 0.62), (0.2, -0.25, 0.5)], 0.012, smooth=True))
    p.add("Trim", rod((-0.25, 0.32, 0.95), (0.25, 0.32, 0.95), 0.015, seg=8))
    p.finish()
    return export("welding_cart")


def model_bay_lines():
    """The painted outline of a service bay on the floor, 3.4 x 6.0 m: a yellow frame with an entry chevron (one flat
    part, a millimetre proud; it stops nothing)."""
    p = Parts()
    w, l, t, z = 3.4, 6.0, 0.1, 0.004
    p.add("Body", s.rbox((t, l, z), (-w / 2 + t / 2, 0, z / 2), r=0), s.rbox((t, l, z), (w / 2 - t / 2, 0, z / 2), r=0),
          s.rbox((w, t, z), (0, l / 2 - t / 2, z / 2), r=0))
    for sx in (-1, 1):
        p.add("Body", s.rbox((0.7, t, z), (sx * 0.3, -l / 2 + 0.6, z / 2), r=0, rot=(0, 0, sx * math.radians(30))))
    p.finish()
    return export("bay_lines")


def model_garage_door():
    """A closed sectional garage door seen from inside, 3.2 x 3.5 m and 8 cm deep against the wall: six ribbed panels,
    a row of windows, the side tracks running up into the curve under the ceiling, a pull handle and a lock bar."""
    p = Parts()
    w, h, yb = 3.2, 3.5, 0.0
    ph = h / 6
    for k in range(6):
        z = k * ph
        panel = s.rbox((w, 0.045, ph - 0.012), (0, yb - 0.03, z + ph / 2), r=0.008, seg=1)
        s.groove(panel, "Z", z + ph * 0.35, 0.01, 0.006)
        s.groove(panel, "Z", z + ph * 0.7, 0.01, 0.006)
        p.add("Body", panel)
    for i in range(6):
        x = -w / 2 + w / 12 + i * w / 6
        p.add("Trim", s.rbox((w / 6 - 0.12, 0.052, ph * 0.5), (x, yb - 0.03, 4 * ph + ph / 2), r=0.01))
    for sx in (-1, 1):
        p.add("Accent", s.rbox((0.08, 0.08, h + 0.1), (sx * (w / 2 + 0.05), yb - 0.04, (h + 0.1) / 2), r=0.006))
        p.add("Accent", s.rbox((0.06, 0.06, 0.22), (sx * (w / 2 - 0.25), yb - 0.07, 0.95), r=0.01))
    p.add("Accent", s.rbox((w + 0.2, 0.08, 0.1), (0, yb - 0.04, h + 0.05), r=0.01))
    p.add("Trim", rod((-0.15, yb - 0.07, 0.9), (0.15, yb - 0.07, 0.9), 0.015, seg=8))
    p.add("Accent", s.rbox((0.3, 0.02, 0.06), (0, yb - 0.06, 0.12), r=0.005))
    p.finish()
    return export("garage_door")


def model_paint_rack():
    """The paint booth's mixing rack: a steel shelf unit with cans of paint, a scale on the work board and spray guns on
    hooks at its side; 1.3 x 0.5 x 1.9."""
    p = Parts()
    w, d, h = 1.3, 0.48, 1.9
    for x in (-w / 2 + 0.03, w / 2 - 0.03):
        for y in (-d / 2 + 0.03, d / 2 - 0.03):
            p.add("Accent", s.rbox((0.04, 0.04, h), (x, y, h / 2), r=0.005, vertical_only=True))
    boards = (0.12, 0.85, 1.3, 1.75)
    for z in boards:
        p.add("Accent", s.rbox((w, d, 0.025), (0, 0, z), r=0.005))
    cans = []
    k = 0
    for z in (0.12, 1.3, 1.75):
        for i in range(6):
            x = -w / 2 + 0.13 + i * 0.205
            hgt = 0.17 if (i + k) % 3 else 0.24
            cans += mc.can(f"paint{(i * 3 + k * 5) % 8}", 0.075, hgt, (x, -0.06 + 0.12 * ((i + k) % 2), z + 0.0115))
        k += 1
    p.add("Trim", s.rbox((0.28, 0.25, 0.08), (-0.3, -0.05, 0.85 + 0.05), r=0.01))
    p.add("Eye", s.rbox((0.12, 0.01, 0.04), (-0.3, -0.18, 0.92), r=0.004))
    yp = -d / 2 + 0.03                                       # the front post: the hooks are screwed into it
    for z in (1.15, 1.55):
        p.add("Trim", rod((w / 2 - 0.04, yp, z), (w / 2 + 0.1, yp, z), 0.008, seg=6))
        p.add("Body", s.rbox((0.05, 0.16, 0.14), (w / 2 + 0.11, yp - 0.02, z - 0.08), r=0.015))
        p.add("Trim", s.rcyl(0.04, 0.09, (w / 2 + 0.11, yp - 0.02, z + 0.02), seg=10))
    p.finish()
    mc.plates("Print", [], cans)                                         # every tin its paint
    return export("paint_rack")


MODELS = {
    "car_parked": model_car_parked,
    "car_hood_open": model_car_hood_open,
    "lift_car": model_lift_car,
    "lift_empty": model_lift_empty,
    "car_on_stands": model_car_on_stands,
    "tire_changer": model_tire_changer,
    "wheel_balancer": model_wheel_balancer,
    "tire_stack": model_tire_stack,
    "engine_hoist": model_engine_hoist,
    "air_compressor": model_air_compressor,
    "oil_drain": model_oil_drain,
    "hose_reel": model_hose_reel,
    "floor_jack": model_floor_jack,
    "oil_drums": model_oil_drums,
    "welding_cart": model_welding_cart,
    "bay_lines": model_bay_lines,
    "garage_door": model_garage_door,
    "paint_rack": model_paint_rack,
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
