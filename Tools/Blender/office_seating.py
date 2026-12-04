"""Office seating modelled as the things they are, not as two slabs on a stick: the office task chair (a five-star
aluminium base on twin-wheel castors, the telescoping gas-lift shroud, the tilt mechanism with its paddle and knob, an
upholstered seat on a plastic pan, a curved upholstered back on its plastic shell carried by a flat steel spine, T-arms
with soft pads) and the visitor's chair (a chrome sled frame — one bent tube a side — with an upholstered seat and back on
dark shells and oak arm caps).

What reads across a room is the construction, not the cushions: the bright star and its castors against the floor, the
dark gap between seat and back with the spine bridging it, the arms standing clear of the seat; on the visitor's chair
the closed loop of bright tube each side and the warm arm caps.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/office_seating.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=chair,guest_chair bakes their maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), the back at +Y, z up, origin on the floor in
the middle of the footprint. Object names are material roles: Body (the upholstery), Accent… (each other real material
its own part: AccentShell plastic, AccentBase / AccentFrame steel, AccentMech powder-coated steel, AccentCastor
plastic, AccentPad / AccentArmPad the arm pads).
"""
import math
import os
import sys

import bmesh
from mathutils import Euler, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor), then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms) for name, bms in parts.items()]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- helpers

def rrect(w, h, r, n=3):
    """A rounded rectangle w x h (corner radius r, n points a corner) as (u, v) points, counter-clockwise."""
    r = min(r, 0.49 * min(w, h))
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def circle(r, seg=12):
    """A circle of radius r as (u, v) points (half a segment turned: no point on the axes)."""
    return [(r * math.cos(2 * math.pi * (k + 0.5) / seg), r * math.sin(2 * math.pi * (k + 0.5) / seg)) for k in range(seg)]


def fillet(corners, radius, n=5, closed=False):
    """A polyline through corners with every inner corner rounded (a bend of the given radius: a bent tube's elbow)."""
    out, m = [], len(corners)
    for i, c in enumerate(corners):
        c = Vector(c)
        if not closed and i in (0, m - 1):
            out.append(c)
            continue
        a, b = Vector(corners[i - 1]), Vector(corners[(i + 1) % m])
        da, db = a - c, b - c
        la, lb = da.length, db.length
        da.normalize()
        db.normalize()
        ang = da.angle(db, math.pi)
        if ang > math.radians(178):
            out.append(c)
            continue
        d = min(radius / math.tan(ang / 2), 0.45 * la, 0.45 * lb)
        p0, p1 = c + da * d, c + db * d
        for k in range(n + 1):                       # (a quadratic Bezier through the corner: close to the arc)
            t = k / n
            out.append((1 - t) ** 2 * p0 + 2 * (1 - t) * t * c + t * t * p1)
    return out


def sweep(points, side, profile, closed=False, scales=None):
    """A bar swept along a path lying in one plane: `side` is that plane's normal, the profile's (u, v) go along side and
    along the path's normal in the plane. Corners are mitred (the bar keeps its thickness round a bend); scales — a
    (ku, kv) per point (a tapering arm). Open paths are capped flat."""
    pts = [Vector(p) for p in points]
    side = Vector(side).normalized()
    n = len(pts)
    bm = bmesh.new()
    rings = []
    for i, p in enumerate(pts):
        if closed:
            t0, t1 = (p - pts[i - 1]).normalized(), (pts[(i + 1) % n] - p).normalized()
        else:
            t0 = (p - pts[i - 1]).normalized() if i > 0 else (pts[1] - p).normalized()
            t1 = (pts[i + 1] - p).normalized() if i < n - 1 else t0
        t = (t0 + t1).normalized()
        miter = 1.0 / max(0.6, t0.dot(t))
        nrm = side.cross(t).normalized()
        ku, kv = scales[i] if scales else (1.0, 1.0)
        rings.append([bm.verts.new(p + side * u * ku + nrm * v * kv * miter) for u, v in profile])
    k = len(profile)
    for a, b in zip(rings, rings[1:] + ([rings[0]] if closed else [])):
        for j in range(k):
            bm.faces.new((a[j], a[(j + 1) % k], b[(j + 1) % k], b[j]))
    if not closed:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def slab(size, cuts, shape, r=0.03, seg=3, seam=None):
    """An upholstered pad: a rounded slab (centred on the origin) cut into a grid so its shape can be pushed about —
    `shape(Vector) -> Vector` (crown, dish, waterfall, lumbar) — with a welt seam round its sides (seam = axis, width,
    depth): the line where the top panel is sewn to the border."""
    bm = s.rbox(size, (0, 0, 0), r=r, seg=seg)
    if seam:
        s.groove(bm, seam[0], 0.0, seam[1], seam[2])
    for axis, count in enumerate(cuts):
        half = size[axis] / 2
        no = Vector((0, 0, 0))
        no[axis] = 1.0
        for k in range(1, count + 1):
            co = Vector((0, 0, 0))
            co[axis] = -half + 2 * half * k / (count + 1)
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
    for v in bm.verts:
        v.co = shape(v.co.copy())
    bm.normal_update()
    return bm


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


# --------------------------------------------------------------------------- the office task chair

def castor(angle, r_tip):
    """A twin-wheel castor under an arm's tip (the arm pointing at `angle` from +X): a stem up into the arm's socket, a
    hood over two wheels on one axle, trailing outwards — the dark beads round the foot of every office chair."""
    hood = [s.rbox((0.052, 0.042, 0.016), (0, 0.008, 0.05), r=0.006, seg=1),            # the hood over the wheels
            s.rcyl(0.0065, 0.03, (0, 0, 0.065), seg=8, r=0.002, bevel_seg=1)]          # the stem (into the socket)
    # both wheels as one drum split by a deep groove (the gap between the twins: one mesh, half the triangles)
    pair = s.rcyl(0.024, 0.048, (0, 0, 0), axis="X", seg=10, r=0.005, bevel_seg=1)
    s.groove(pair, "X", 0.0, 0.006, 0.008)
    wheels = [s.place(pair, (0, 0.012, 0.024 * math.cos(math.pi / 10)))]   # (a flat of the 10-gon on the floor)
    out = []
    rot = Euler((0, 0, angle - math.pi / 2), "XYZ")
    for bm in hood + wheels:
        bmesh.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=rot.to_matrix(), verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector((r_tip * math.cos(angle), r_tip * math.sin(angle), 0)), verts=bm.verts)
        out.append(bm)
    return out


def model_chair():
    """Office task chair 0.6 x 0.6 x 1.0 (the footprint as before), what sits at every desk. Real construction: a cast
    aluminium five-star base 0.55 across on 50 mm twin-wheel castors, one arm pointing forward; a gas-lift column in a
    three-step telescoping plastic shroud; a powder-coated tilt mechanism under the seat (paddle lever on the right, the
    tension knob under the front); the seat — a moulded foam cushion 48 x 47 cm, 9 cm thick, top at 0.49, dished where one sits,
    with side bolsters and a waterfall front edge — on a dark plastic pan; a gap of 4 cm, then the back, 46 x 50 cm,
    reclined 10°, wings curving forward and a lumbar bulge, on its own plastic shell, held by a flat steel spine (the
    J-bar) that leaves the mechanism, turns up behind the seat and follows the shell; two T-arms from under the seat with
    soft pads at 0.65. Reads from 4 m: the bright star and dark castors on the floor, the seat-back gap and the spine,
    the arms standing clear of the seat, the welt seam round seat and back."""
    parts = {}
    # --- base: hub, five arms, sockets (polished aluminium), the gas column (chrome)
    base = [s.rcyl(0.046, 0.06, (0, 0, 0.095), seg=20, r=0.008, bevel_seg=2, radius2=0.036)]
    castors = []
    r_tip = 0.25
    for k in range(5):
        a = -math.pi / 2 + k * 2 * math.pi / 5            # one arm forward (-Y): symmetric about x = 0
        d = Vector((math.cos(a), math.sin(a), 0))
        path = [d * 0.02 + Vector((0, 0, 0.098)), d * 0.13 + Vector((0, 0, 0.094)), d * (r_tip - 0.004) + Vector((0, 0, 0.077))]
        prof = rrect(0.046, 0.034, 0.012, n=2)
        base.append(sweep(path, Vector((0, 0, 1)).cross(d), [(u, v) for u, v in prof], scales=[(1, 1), (0.86, 0.86), (0.68, 0.74)]))
        base.append(s.rcyl(0.018, 0.04, (d.x * r_tip, d.y * r_tip, 0.074), seg=12, r=0.006, bevel_seg=1))   # the castor's socket
        castors += castor(a, r_tip)
    base.append(s.rcyl(0.0145, 0.09, (0, 0, 0.33), seg=20, r=0.002, bevel_seg=1))                        # the chrome column
    parts["AccentBase"] = base
    parts["AccentCastor"] = castors

    # --- gas-lift shroud (three telescoping steps), the tension knob: dark plastic
    shell = [s.lathe([(0.031, 0.118), (0.031, 0.196), (0.0285, 0.2), (0.0285, 0.252), (0.026, 0.256), (0.026, 0.30),
                      (0.018, 0.304)], seg=18)]
    shell.append(s.rcyl(0.024, 0.032, (0, -0.122, 0.358), axis="Y", seg=20, r=0.006, bevel_seg=2))

    # --- mechanism, paddle lever, spine: powder-coated steel
    mech = [s.rbox((0.19, 0.24, 0.055), (0, 0.01, 0.36), r=0.01, seg=2),
            s.rbox((0.08, 0.012, 0.012), (0.13, -0.05, 0.362), r=0.004, seg=1),                    # the paddle's rod (into the mechanism)
            s.rbox((0.045, 0.03, 0.008), (0.185, -0.05, 0.358), r=0.003, seg=1, rot=(0, math.radians(-12), 0))]   # …and its paddle

    # --- seat: cushion (Body) on its pan (shell)
    sw, sd, st = 0.48, 0.47, 0.09
    sy, sz = -0.025, 0.445

    def seat_shape(co):
        u, v, top = co.x / (sw / 2), co.y / (sd / 2), (co.z + st / 2) / st
        dz = -0.012 * (1 - min(1, u * u)) * (1 - min(1, v * v)) * top          # dished where one sits
        dz += 0.012 * smoothstep(0.55, 0.95, abs(u)) * top                     # side bolsters
        dz -= 0.034 * smoothstep(-0.4, -1.0, v) * top                          # the waterfall front
        dz += 0.006 * smoothstep(0.5, 1.0, v) * top                            # a lip at the back
        return Vector((co.x, co.y, co.z + dz)) + Vector((0, sy, sz))
    body = [slab((sw, sd, st), (5, 5, 0), seat_shape, r=0.03, seg=2, seam=("Z", 0.008, 0.004))]
    shell.append(s.rbox((0.45, 0.43, 0.022), (0, sy + 0.005, 0.394), r=0.009, seg=2))                  # the pan (into the cushion)

    # --- back: cushion (Body) on its shell, reclined 10°
    bw, bt, bh = 0.46, 0.06, 0.5
    recline = Euler((math.radians(-10), 0, 0), "XYZ").to_matrix()
    bc = Vector((0, 0.2, 0.775))

    def curve(co):
        """The back's form in its own frame: wings forward, a lumbar bulge low down, the shoulders narrowing to the top."""
        dy = -0.045 * (co.x / 0.23) ** 2 - 0.028 * math.exp(-((co.z + 0.11) / 0.12) ** 2)
        return Vector((co.x * (1 - 0.09 * smoothstep(0.0, bh / 2, co.z)), co.y + dy, co.z))

    def to_world(co):
        return recline @ curve(co) + bc

    def back_shape(co):
        front = smoothstep(0.0, -bt / 2, co.y)
        pillow = 0.007 * (1 - min(1, (co.x / (bw / 2)) ** 2)) * (1 - min(1, (co.z / (bh / 2)) ** 2)) * front
        return to_world(Vector((co.x, co.y - pillow, co.z)))
    body.append(slab((bw, bt, bh), (4, 0, 5), back_shape, r=0.028, seg=2, seam=("Y", 0.008, 0.004)))
    sh_t = 0.03

    def shell_shape(co):
        return to_world(Vector((co.x, co.y + 0.026, co.z)))
    shell.append(slab((bw + 0.012, sh_t, bh + 0.012), (4, 0, 4), shell_shape, r=0.012, seg=2))
    parts["Body"] = body

    # the spine: a flat bar 60 x 12 mm from inside the mechanism, back under the seat, up behind the shell (following it)
    y_on = 0.026 + sh_t / 2 + 0.006 - 0.003               # its centre: half its thickness behind the shell, 3 mm into it
    up = [to_world(Vector((0, y_on, z))) for z in (-0.32, -0.26, -0.2, -0.14, -0.09)]
    spine = fillet([Vector((0, 0.0, 0.366)), Vector((0, up[0].y - 0.01, 0.364))] + up, 0.05, n=4)
    mech.append(sweep(spine, (1, 0, 0), rrect(0.06, 0.012, 0.005, n=1)))
    parts["AccentMech"] = mech

    # --- T-arms: an L of dark plastic from under the seat pan (each its own) up beside the seat, a soft pad on a plate on top
    pads = []
    for sx in (-1, 1):
        path = fillet([Vector((sx * 0.15, 0.0, 0.376)), Vector((sx * 0.262, 0.0, 0.376)), Vector((sx * 0.262, 0.0, 0.628))], 0.045, n=4)
        shell.append(sweep(path, (0, 1, 0), rrect(0.05, 0.02, 0.007, n=2)))
        shell.append(s.rbox((0.056, 0.17, 0.014), (sx * 0.262, -0.01, 0.624), r=0.005, seg=1))           # the pad's plate
        pads.append(s.rbox((0.072, 0.25, 0.03), (sx * 0.262, -0.015, 0.643), r=0.013, seg=3))
    parts["AccentShell"] = shell
    parts["AccentPad"] = pads

    # baked detail: the screws holding the shell to the spine, the mechanism's bolts and the arm plates' screws
    det = shapebake.rivets([to_world(Vector((sx * 0.018, y_on + 0.0058, z))) for sx in (-1, 1) for z in (-0.2, -0.12)],
                           axis="Y", r=0.0045)
    for sx, axis in ((-1, "-X"), (1, "X")):
        det += shapebake.rivets([(sx * 0.0955, y, 0.364) for y in (-0.06, 0.08)], axis=axis, r=0.005)
    shapebake.detail("chair", det, waves=0.0)
    return export("chair", parts)


# --------------------------------------------------------------------------- the visitor's chair

def model_guest_chair():
    """Visitor's chair 0.57 x 0.53 x 0.86 (the footprint as before: 0.6 x 0.55, Blender y -0.26 … 0.29), the one in
    front of an executive desk and in waiting rooms. Real construction: a chrome sled frame — each side one 28 mm tube
    bent into a closed loop: a runner on the floor on two plastic glides, the front leg leaning forward, the arm, the rear
    leg leaning back — joined by two flat seat rails; an upholstered seat (top at 0.47) on a dark plastic pan; the back
    (44 x 30 cm, reclined 12°) on its shell, held in a U of 22 mm tube bolted under the seat that runs up its sides and
    across its top; oak caps clamped on the arms. Reads from 4 m: the bright closed loop each side (the chair is
    see-through between seat and floor), the bright line framing the back, the dark cushions, the warm arm caps."""
    parts = {}
    xf, tr = 0.268, 0.014                        # the loops' plane, the tube's radius (28 mm tube)
    lift = 0.0085                                # the runner's bottom over the floor (the glides under it)
    zr, zt = lift + tr, 0.664                    # runner and arm centre heights
    yrf, yrb, ytf, ytb = -0.232, 0.262, -0.19, 0.212
    loop = [(yrf, zr), (yrb, zr), (ytb, zt), (ytf, zt)]
    frame, shell = [], []
    for sx in (-1, 1):
        x = sx * xf
        frame.append(sweep(fillet([Vector((x, y, z)) for y, z in loop], 0.06, n=6, closed=True), (1, 0, 0), circle(tr, 12), closed=True))
        for y in (yrf + 0.07, yrb - 0.07):                                                          # glides (4 mm into the runner)
            shell.append(s.rbox((0.026, 0.05, 0.0125), (x, y, 0.0062), r=0.004, seg=1))

    def leg_y(z, yb, yt):
        return yb + (yt - yb) * (z - zr) / (zt - zr)
    zs = 0.376                                   # the seat rails' centre height
    yf, yb = leg_y(zs, yrf, ytf), leg_y(zs, yrb, ytb)
    for sx in (-1, 1):                           # a flat rail along each side, its ends in the legs
        frame.append(s.rbox((0.03, yb - yf, 0.012), (sx * (xf - 0.012), (yf + yb) / 2, zs), r=0.004, seg=1))

    # --- seat: cushion on its pan
    sw, sd, st = 0.47, 0.44, 0.075
    sy, sz = -0.012, 0.434

    def seat_shape(co):
        u, v, top = co.x / (sw / 2), co.y / (sd / 2), (co.z + st / 2) / st
        dz = 0.006 * (1 - min(1, u * u)) * (1 - min(1, v * v)) * top          # crowned, a firm seat
        dz -= 0.024 * smoothstep(-0.45, -1.0, v) * top                         # the front rolls down
        return Vector((co.x, co.y, co.z + dz)) + Vector((0, sy, sz))
    body = [slab((sw, sd, st), (5, 5, 0), seat_shape, r=0.026, seg=3, seam=("Z", 0.008, 0.004))]
    shell.append(s.rbox((0.49, 0.43, 0.02), (0, sy + 0.004, 0.389), r=0.008, seg=2))                   # the pan (on the rails)

    # --- back: cushion on its shell, reclined 12°, on two stays
    bw, bt, bh = 0.44, 0.05, 0.3
    recline = Euler((math.radians(-12), 0, 0), "XYZ").to_matrix()
    bc = Vector((0, 0.2, 0.705))

    def curve(co):
        return Vector((co.x, co.y - 0.022 * (co.x / 0.22) ** 2, co.z))

    def to_world(co):
        return recline @ curve(co) + bc

    def back_shape(co):
        front = smoothstep(0.0, -bt / 2, co.y)
        pillow = 0.006 * (1 - min(1, (co.x / (bw / 2)) ** 2)) * (1 - min(1, (co.z / (bh / 2)) ** 2)) * front
        return to_world(Vector((co.x, co.y - pillow, co.z)))
    body.append(slab((bw, bt, bh), (5, 0, 4), back_shape, r=0.024, seg=3, seam=("Y", 0.008, 0.004)))
    sh_t = 0.024

    def shell_shape(co):
        return to_world(Vector((co.x, co.y + 0.022, co.z)))
    shell.append(slab((bw + 0.01, sh_t, bh + 0.01), (4, 0, 3), shell_shape, r=0.01, seg=2))
    parts["Body"] = body

    # the back's frame: one 22 mm tube bent into a U — its feet bolted under the pan, up along the shell's sides (half
    # sunk into its edges) and across its top, following the back's curve
    xu, yu = 0.229, 0.022
    side = [to_world(Vector((xu, yu, z))) for z in (-bh / 2 - 0.07, bh / 2 + 0.004)]
    top = [to_world(Vector((x, yu, bh / 2 + 0.004))) for x in (0.12, 0.0, -0.12)]
    left = [Vector((-p.x, p.y, p.z)) for p in side]
    pts = [Vector((xu, 0.17, 0.372))] + side + top + left[::-1] + [Vector((-xu, 0.17, 0.372))]
    frame.append(s.tube(fillet(pts, 0.04, n=5), 0.011, res=2, smooth=False))
    parts["AccentShell"] = shell
    parts["AccentFrame"] = frame

    # --- oak arm caps on the loops' tops (the tube runs into them)
    parts["AccentArmPad"] = [s.rbox((0.042, 0.25, 0.026), (sx * xf, 0.01, zt + 0.012), r=0.011, seg=3) for sx in (-1, 1)]

    # baked detail: the screws holding the back's shell to its padding
    det = shapebake.rivets([to_world(Vector((sx * 0.13, yu + sh_t / 2, z))) for sx in (-1, 1) for z in (-0.09, 0.09)],
                           axis="Y", r=0.004)
    shapebake.detail("guest_chair", det, waves=0.0)
    return export("guest_chair", parts)


MODELS = {
    "chair": model_chair,
    "guest_chair": model_guest_chair,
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
