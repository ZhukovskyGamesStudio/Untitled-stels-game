"""The minibus's fittings, everything on its outside that is not painted sheet: bumpers, grille, lamps, rubbers, hinges, handles, mirrors, wipers,
flares, rails, steps, the exhaust. Each a dense shape with its worn material and a game mesh of few triangles (guards/kit.py), laid out square in
van.py's measures; build.py bends them with the body and bakes them onto one sheet. A group is an object of the game: "Trim" rides on the body,
"Trim<Door>" on its door."""
import math
import random

import bmesh
import bpy
import numpy as np
from mathutils import Matrix as M, Vector as V

import van
from guards import kit
from guards.kit import at, box, group, lathe, pipe, put, wire
from van import (ARCH_R, BELT_Z, DOOR_TOP, FRONT_DOOR, FRONT_Y, HALF_W, NOSE_Y, PANES, REAR_HINGES, REAR_POST, REAR_Y, ROOF_Z, SCREEN_BASE,
                 SCREEN_TOP, SLIDE, TAIL_Y, WIN_TOP, inset, rounded, screen_y)

from . import shell

R = random.Random(11)
X, Y, Z = V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1))
DOORS = {-1: "DoorFront0", 1: "DoorFront1"}


# --------------------------------------------------------------------------- shapes

def spaced(pts, closed, step):
    """A polyline with no stretch longer than `step` (so that it can bend with the body)."""
    pts = [V(p) for p in pts]
    out = []
    for a, b in zip(pts, pts[1:] + (pts[:1] if closed else [])):
        n = max(1, math.ceil((b - a).length / step))
        out += [a.lerp(b, k / n) for k in range(n)]
    return out if closed else out + [pts[-1]]


def sweep(profile, frames, m, closed=False, bevel=0.0012, lo=True, tol=0.004, fine=0.0026, reach=None, far=0.24, sunk=True, piece=0.95):
    """A section drawn along a path. `profile`: a closed polygon (out, up); `frames`: [(point, out, up)], `closed`: the path meets its start.
    The game's mesh leaves out the section's back where it lies in the sheet (`sunk`); its picture is unrolled straight, in pieces."""
    bm = bmesh.new()
    rings = [[bm.verts.new(p + o * a + u * b) for a, b in profile] for p, o, u in frames]
    n = len(profile)
    for r0, r1 in zip(rings, rings[1:] + (rings[:1] if closed else [])):
        for k in range(n):
            bm.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k]))
    if not closed:
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1])
    part = put(bm, m, None, bevel)
    if reach:
        part.reach = reach
    if not lo:
        return part
    pts = [f[0] for f in frames]
    ids = kit._simplify([p[:] for p in pts + (pts[:1] if closed else [])], tol)
    keep = [ids[0]]
    for a, b in zip(ids, ids[1:]):                                # (a long straight keeps its bends' points)
        k = max(1, math.ceil((pts[b % len(pts)] - pts[a]).length / far))
        keep += [a + round((b - a) * j / k) for j in range(1, k + 1)]
    keep = sorted({i % len(pts) for i in keep})
    sect = [profile[i] for i in kit._simplify([(a, b, 0) for a, b in profile + profile[:1]], fine)[:-1]]
    q, back = len(sect), min(a for a, _ in sect)
    shown = [not (sunk and max(sect[j][0], sect[(j + 1) % q][0]) < back + 0.0005) for j in range(q)]
    start = next((j for j in range(q) if not shown[j]), q - 1)
    order = [(start + 1 + j) % q for j in range(q)]               # the edges in a row, the buried ones last
    high, at = {}, 0.0
    for j in order:
        wide = math.dist(sect[j], sect[(j + 1) % q])
        high[j] = at, at + wide
        at += wide
    vs = [p + o * a + u * b for p, o, u in (frames[i] for i in keep) for a, b in sect]
    fs, uv, run, cut = [], [], 0.0, 0
    c = len(keep)
    middle = sum(pts, V()) / len(pts)
    for i in range(c if closed else c - 1):
        i1 = (i + 1) % c
        long_ = (pts[keep[i1]] - pts[keep[i]]).length
        if run + long_ > piece and run > 0.3:
            run, cut = 0.0, cut + 1
        for j in range(q):
            if not shown[j]:
                continue
            j1, (h0, h1), up = (j + 1) % q, high[j], cut * 4.0
            A, B, C, D = i * q + j, i * q + j1, i1 * q + j1, i1 * q + j
            a, b, e, d = (run, h0 + up), (run, h1 + up), (run + long_, h1 + up), (run + long_, h0 + up)
            fs += [(A, B, C), (A, C, D)]
            uv += [(a, b, e), (a, e, d)]
        run += long_
    if not closed:
        for r, turn in ((0, True), (c - 1, False)):
            for j in range(1, q - 1):
                fs.append((r * q, r * q + j, r * q + j + 1) if turn else (r * q, r * q + j + 1, r * q + j))
                uv.append(None)
    # facing outwards: a face's own way against the section's middle
    f = next(k for k, u in enumerate(uv) if u is not None)
    mid = (sum(a for a, _ in sect) / q, sum(b for _, b in sect) / q)
    good = 0.0
    for k, (A, B, C) in enumerate(fs):
        if uv[k] is None:
            continue
        g = frames[keep[A // q]]
        heart = g[0] + g[1] * mid[0] + g[2] * mid[1]
        nrm = (vs[B] - vs[A]).cross(vs[C] - vs[A])
        good += nrm.dot(vs[A] - heart)
    if good < 0:
        fs, uv = [(a, c_, b) for a, b, c_ in fs], [u and (u[0], u[2], u[1]) for u in uv]
    part.lo, part.uv = (np.array([v[:] for v in vs]), np.array(fs)), uv
    return part


def ring(outline, axis, a, way, step=0.09):
    """The frames of a closed outline in a plane `axis` = a: out is where the plane faces (`way`), up is away from the outline's middle."""
    flat = spaced([(u, w, 0) for u, w in outline], True, step)
    mid = sum(flat, V()) / len(flat)
    out = []
    for k, p in enumerate(flat):
        d = flat[(k + 1) % len(flat)] - flat[k - 1]
        n = V((-d.y, d.x, 0)).normalized()
        if n.dot(p - mid) < 0:
            n = -n
        if axis == "X":
            out.append((V((a, p.x, p.y)), X * way, V((0, n.x, n.y))))
        else:
            out.append((V((p.x, a, p.y)), Y * way, V((n.x, 0, n.y))))
    return out


def along(p, q, out, up, step=0.10):
    return [(x, V(out), V(up)) for x in spaced([p, q], False, step)]


def plan(points, radius, step=0.10, seg=8):
    """The frames of a line lying flat with round corners (a bumper): out is to the left of the way it runs."""
    pts = [V((*p, 0)) for p in points]
    line = [pts[0]]
    for a, b, c in zip(pts, pts[1:], pts[2:]):
        u, w = (a - b).normalized(), (c - b).normalized()
        half = u.angle(w) / 2
        run, mid = radius / math.tan(half), b + (u + w).normalized() * (radius / math.sin(half))
        p0, p1 = b + u * run - mid, b + w * run - mid
        whole = p0.angle(p1)
        for k in range(seg + 1):
            t = k / seg
            line.append(mid + (p0 * math.sin((1 - t) * whole) + p1 * math.sin(t * whole)) / math.sin(whole))
    line = spaced(line + [pts[-1]], False, step)
    out = []
    for k, p in enumerate(line):
        d = (line[min(k + 1, len(line) - 1)] - line[max(k - 1, 0)]).normalized()
        out.append((p, V((-d.y, d.x, 0)), Z.copy()))
    return out


def lifted(frames, z):
    return [(p + Z * z, o, u) for p, o, u in frames]


def dished(outline, axis, a, way, m, high, lo_seg=True, step=0.0035, bevel=0.0):
    """A lens: an outline filled with a fine grid standing `high(u, v)` metres off its plane (u, v: −1..1 over the outline's box)."""
    us, ws = [p[0] for p in outline], [p[1] for p in outline]
    u0, u1, w0, w1 = min(us), max(us), min(ws), max(ws)
    nu, nw = max(4, int((u1 - u0) / step)), max(4, int((w1 - w0) / step))
    poly = np.array(outline)

    def inside(p):
        x, y = p
        xj, yj = np.roll(poly[:, 0], 1), np.roll(poly[:, 1], 1)
        c = ((poly[:, 1] > y) != (yj > y)) & (x < (xj - poly[:, 0]) * (y - poly[:, 1]) / (yj - poly[:, 1] + 1e-12) + poly[:, 0])
        return c.sum() % 2 == 1

    def point(u, w, h):
        return V((a + way * h, u, w)) if axis == "X" else V((u, a + way * h, w))

    def height(u, w):
        return high(2 * (u - u0) / (u1 - u0) - 1, 2 * (w - w0) / (w1 - w0) - 1)
    bm = bmesh.new()
    grid = {}
    for i in range(nu + 1):
        for j in range(nw + 1):
            u, w = u0 + (u1 - u0) * i / nu, w0 + (w1 - w0) * j / nw
            grid[i, j] = bm.verts.new(point(u, w, height(u, w)))
    for i in range(nu):
        for j in range(nw):
            if inside((u0 + (u1 - u0) * (i + 0.5) / nu, w0 + (w1 - w0) * (j + 0.5) / nw)):
                bm.faces.new((grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]))
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    low = bmesh.new()                                             # the game's: the outline and a middle, domed as the lens is
    rim = [low.verts.new(point(u, w, height(u, w))) for u, w in outline[::max(1, len(outline) // 16)]]
    um, wm = (u0 + u1) / 2, (w0 + w1) / 2
    half = [low.verts.new(point(um + (p[0] - um) * 0.55, wm + (p[1] - wm) * 0.55, height(um + (p[0] - um) * 0.55, wm + (p[1] - wm) * 0.55)))
            for p in outline[::max(1, len(outline) // 16)]]
    n = len(rim)
    for k in range(n):
        low.faces.new((rim[k], rim[(k + 1) % n], half[(k + 1) % n], half[k]))
    low.faces.new(half)
    want = (X if axis == "X" else Y) * way
    for b in (bm, low):
        b.normal_update()
        bmesh.ops.recalc_face_normals(b, faces=b.faces)
        b.normal_update()
        if sum((f.normal * f.calc_area() for f in b.faces), V()).dot(want) < 0:
            bmesh.ops.reverse_faces(b, faces=b.faces)
    part = put_as_is(bm, m, low)
    return part


def put_as_is(bm, m, low):
    """kit.put for an open sheet: its faces stay turned as they are."""
    me = bpy.data.meshes.new(m)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(m, me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(kit.MT[m])
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    part = kit.Part(o)
    kit.PARTS.append(part)
    tmp = bpy.data.meshes.new("lo")
    low.to_mesh(tmp)
    low.free()
    kit._take(part, tmp)
    bpy.data.meshes.remove(tmp)
    return part


def plate(outline, axis, a0, a1, m, bevel=0.002, holes=(), lo=True, fine=False):
    """A flat piece cut to an outline; the holes are in the dense one and in the game's. `fine`: the game's keeps all of the outline."""
    import car
    import shapes as s

    def made(pts, cuts):
        bm = car.prism(pts, axis, a0, a1, r=0.0)
        for h in cuts:
            bm = s.boolean(bm, car.prism(h, axis, min(a0, a1) - 0.02, max(a0, a1) + 0.02, r=0.0))
        return bm
    thin = lambda pts, n: pts[::max(1, len(pts) // n)] if len(pts) > n else pts
    return put(made(outline, holes), m, None, bevel, lo=made(outline if fine else thin(outline, 20), [thin(h, 18) for h in holes]) if lo else None)


def circle(cx, cz, r, n=36):
    return [(cx + r * math.cos(2 * math.pi * k / n), cz + r * math.sin(2 * math.pi * k / n)) for k in range(n)]


def facing(p, way):
    """The frame at p with its z along `way` and its y up."""
    z = V(way).normalized()
    x = Z.cross(z).normalized() if abs(z.z) < 0.95 else X
    y = z.cross(x)
    return M(((x.x, y.x, z.x, p[0]), (x.y, y.y, z.y, p[1]), (x.z, y.z, z.z, p[2]), (0, 0, 0, 1)))


def screw(p, way, r=0.006, m="zinc"):
    """A hexagon head on its washer (baked only)."""
    F = facing(p, way)
    lathe([(0, 0), (r * 1.7, 0), (r * 1.7, r * 0.25), (0, r * 0.25)], m, F, 20, 0.0003, lo=False)
    kit.bolts([((0, 0, r * 0.6), M.Rotation(R.random(), 4, "Z"))], m, F, r, r * 0.8)


def rivet(p, way, r=0.0045, m="zinc"):
    lathe([(0, r * 0.55), (r * 0.6, r * 0.48), (r, r * 0.12), (r, 0), (0, 0)], m, facing(p, way), 16, 0.0, lo=False)


def chequer(x0, x1, y0, y1, z, m="zinc"):
    """The raised lozenges of a tread plate (baked only)."""
    step, k = 0.030, 0
    y = y0 + 0.012
    while y < y1 - 0.006:
        x = x0 + 0.012 + (k % 2) * step / 2
        while x < x1 - 0.008:
            box((0.020, 0.0045, 0.0022), m, at(x, y, z, rz=0.8 if (k % 2) else -0.8), 0.0008, lo=False)
            x += step
        y += step / 2
        k += 1


# --------------------------------------------------------------------------- the face

WIPERS = -0.66, 0.02                       # where the wipers turn, across
LAMPS = (0.655, 0.835), 0.838, 0.064         # the round headlamps: across, their height, their radius
FACE_Y = NOSE_Y - 0.002


def face():
    """What sits in the nose's pocket: a chrome surround, the radiator seen between the grille's silver slats (one broken), a round badge; each
    side a black panel with two round lamps in chrome rings and the amber indicator."""
    half, (z0, z1), deep = shell.POCKET
    back = NOSE_Y + deep
    group("Trim")
    kit.bind("-", 1.0, 1.25)
    frame = rounded([(-half + 0.002, z0 + 0.002), (half - 0.002, z0 + 0.002), (half - 0.002, z1 - 0.002), (-half + 0.002, z1 - 0.002)], 0.043, 7)
    sweep([(-0.012, -0.010), (0.004, -0.010), (0.0085, -0.006), (0.0085, 0.001), (0.004, 0.006), (-0.012, 0.006)], ring(frame, "Y", FACE_Y, -1), "chrome", True, tol=0.0008)
    zc = (z0 + z1) / 2
    for x0, x1 in ((-0.50, 0.0), (0.0, 0.50)):                    # the radiator: fins between flat tubes
        box((x1 - x0, 0.006, z1 - z0 - 0.01), "core", at((x0 + x1) / 2, back - 0.004, zc), 0.0005)
    for k in range(9):
        box((0.99, 0.004, 0.004), "core", at(0, back - 0.008, z0 + 0.018 + 0.0205 * k), 0.0008, lo=False)
    for k in range(165):
        box((0.0012, 0.0035, z1 - z0 - 0.012), "core", at(-0.492 + 0.006 * k, back - 0.0075, zc), 0.0, lo=False)
    # the grille: a frame of its own, five slats leaning back, two ribs behind them
    for x in (-0.5, 0.5):
        box((0.014, 0.036, z1 - z0 - 0.012), "trim", at(x, NOSE_Y + 0.020, zc), 0.003)
    for x in (-0.17, 0.17):
        box((0.008, 0.012, z1 - z0 - 0.014), "trim", at(x, NOSE_Y + 0.034, zc), 0.002)
    for k in range(5):
        z = z0 + 0.029 + 0.0355 * k
        runs = [(-0.494, 0.494)] if k != 3 else [(-0.494, 0.205), (0.338, 0.494)]
        for a, b in runs:
            slat = [(-0.014, -0.0065), (0.008, -0.0085), (0.0135, -0.004), (0.0135, 0.0015), (0.006, 0.0055), (-0.014, 0.0045)]
            droop = -0.010 if (a, b) == (0.338, 0.494) else 0.0
            sweep(slat, along((a, NOSE_Y + 0.014, z + droop), (b, NOSE_Y + 0.014, z), (0, -1, 0), (0, 0, 1)), "silver", bevel=0.0016)
    lathe([(0.030, -0.006), (0.0385, -0.006), (0.0425, 0.002), (0.0425, 0.008), (0.0395, 0.011), (0.0345, 0.008), (0.0335, 0.002), (0.030, 0.002)], "chrome",
          facing((0, NOSE_Y + 0.002, zc), (0, -1, 0)), 48, lo=16)
    lathe([(0, 0.004), (0.0335, 0.004), (0.0335, -0.004), (0, -0.004)], "ink", facing((0, NOSE_Y + 0.002, zc), (0, -1, 0)), 40, lo=16)
    for a in (-0.55, 0.55):                                       # the badge's sign: two strokes meeting at the top
        box((0.0055, 0.046, 0.004), "chrome", facing((0.0115 * math.copysign(1, a), NOSE_Y - 0.003, zc), (0, -1, 0)) @ M.Rotation(a * math.copysign(1, 1), 4, "Z"), 0.001, lo=False)
    xs, zl, r = LAMPS
    for side in (-1, 1):
        kit.bind("-", 1.0, 1.35)
        edge = lambda a, b, by, rr: rounded([(side * a, z0 + by), (side * b, z0 + by), (side * b, z1 - by), (side * a, z1 - by)], rr, 5)
        plate(spaced(edge(0.520, 0.998, 0.004, 0.036), True, 0.05), "Y", NOSE_Y + 0.010, NOSE_Y + 0.030, "trim", 0.002, [circle(side * x, zl, r + 0.006) for x in xs], fine=True)
        box((0.46, 0.004, 0.17), "hole", at(side * 0.75, NOSE_Y + 0.036, zl), 0.0)
        for x in xs:
            F = facing((side * x, NOSE_Y + 0.010, zl), (0, -1, 0))
            lathe([(r - 0.004, -0.014), (r + 0.011, -0.002), (r + 0.011, 0.004), (r + 0.007, 0.0095), (r + 0.001, 0.0095), (r - 0.004, 0.003)], "chrome", F, 64, lo=28)
            for k in range(3):                                    # the ring's three adjusting screws
                t = 2 * math.pi * k / 3 + 0.5
                rivet((side * x + (r + 0.0075) * math.cos(t), NOSE_Y - 0.0005, zl + (r + 0.0075) * math.sin(t)), (0, -1, 0), 0.0035)
        o = rounded([(side * 0.945 - 0.030, zl - 0.070), (side * 0.945 + 0.030, zl - 0.070), (side * 0.945 + 0.030, zl + 0.070), (side * 0.945 - 0.030, zl + 0.070)], 0.010, 4)
        sweep([(-0.004, -0.001), (0.004, -0.001), (0.005, 0.004), (-0.004, 0.005)], ring(o, "Y", NOSE_Y + 0.010, -1, 0.05), "trim", True, 0.0006)
        dished(o, "Y", NOSE_Y + 0.008, -1, "amber", lambda u, v: 0.010 - 0.004 * u * u - 0.003 * v ** 6 + 0.0011 * abs(math.sin(v * 24)) + 0.0006 * abs(math.sin(u * 14)), step=0.0016)


def bumpers():
    """Front: a black moulding in three pieces round the corners, a rubber strip let into it, two rubber blocks, an intake, a pair of fog lamps (one
    lost its glass), a towing eye, the plate. Rear: lower, its top a tread plate."""
    group("Trim")
    kit.bind("-", 1.0, 1.0)
    side, back, front, z = HALF_W + 0.035, NOSE_Y + 0.33, NOSE_Y - 0.15, 0.53
    path = plan([(side, back), (side, front), (-side, front), (-side, back)], 0.140, 0.05, 10)
    path = [(p, -o, u) if o.dot(p - V((0, -2.0, 0))) < 0 else (p, o, u) for p, o, u in lifted(path, z)]
    beam = [(-0.13, -0.126), (-0.034, -0.130), (-0.007, -0.112), (0.003, -0.066), (0.003, -0.037), (-0.008, -0.033), (-0.008, 0.035), (0.003, 0.039), (0.002, 0.070),
            (-0.012, 0.104), (-0.036, 0.120), (-0.13, 0.128)]
    fat = [(a + (0.004 if a > -0.1 else 0), b * 1.02) for a, b in beam]
    cut = 0.70
    middle = [f for f in path if abs(f[0].x) < cut - 0.003 and f[0].y < front + 0.02]
    middle = [(V((cut - 0.004, front, z)), *middle[0][1:])] + middle + [(V((-cut + 0.004, front, z)), *middle[-1][1:])]
    sweep(beam, middle, "black", bevel=0.005, fine=0.006, reach=0.012, tol=0.0015)
    for s in (-1, 1):
        cap = [f for f in path if s * f[0].x > cut + 0.003]
        joint = (V((s * (cut + 0.002), front, z)), *[f for f in path if f[0].y < front + 0.001][0][1:])
        cap = cap + [joint] if s > 0 else [joint] + cap
        sweep(fat, cap, "black", bevel=0.005, fine=0.006, reach=0.012, tol=0.0015)
        for dy in (0.0, 0.16):
            screw((s * (side - 0.055), back - 0.05 - dy, z + 0.126), (0, 0, 1))
        screw((s * 0.745, front + 0.060, z + 0.1235), (0, 0, 1))
    kit.bind("-", 1.0, 1.1)
    strip = [(-0.010, -0.032), (0.006, -0.032), (0.0125, -0.025), (0.0125, -0.012), (0.0090, -0.009), (0.0090, -0.006), (0.0135, -0.003), (0.0135, 0.008), (0.0090, 0.011),
             (0.0090, 0.014), (0.0125, 0.017), (0.0125, 0.028), (0.006, 0.034), (-0.010, 0.034)]
    sweep(strip, path[2:-2], "strip", bevel=0.0015, fine=0.007, reach=0.009, tol=0.0015)
    for x in (-0.435, 0.435):                                     # rubber blocks on steel feet
        box((0.078, 0.050, 0.215), "strip", at(x, front - 0.016, z + 0.004), 0.016, 3)
        box((0.060, 0.030, 0.195), "steel", at(x, front + 0.002, z + 0.004), 0.004, lo=False)
        for dz in (-0.075, -0.045, -0.015, 0.015, 0.045, 0.075):
            box((0.052, 0.004, 0.008), "strip", at(x, front - 0.0415, z + 0.004 + dz), 0.002, lo=False)
    # the intake under the plate
    box((0.56, 0.010, 0.048), "hole", at(0, front - 0.001, 0.443), 0.002)
    for k in range(11):
        box((0.010, 0.012, 0.050), "black", at(-0.25 + 0.05 * k, front - 0.003, 0.443), 0.002, lo=False)
    for s in (-1, 1):                                             # fog lamps let into the corners' mouldings
        F = facing((s * 0.865, front + 0.002, 0.452), (0, -1, 0))
        lathe([(0.036, -0.004), (0.054, -0.004), (0.054, 0.008), (0.050, 0.013), (0.043, 0.012), (0.040, 0.004), (0.036, 0.002)], "trim", F, 48, lo=18)
        if s < 0:
            dished(circle(s * 0.865, 0.452, 0.041, 32), "Y", front, -1, "fog",
                   lambda u, v: 0.010 * (1 - 0.8 * (u * u + v * v)) + 0.0008 * abs(math.sin(u * 22)), step=0.0015)
        else:                                                     # (the lost one: the bowl, its bulb, splinters in the ring)
            lathe([(0.041, 0.004), (0.034, -0.006), (0.020, -0.011), (0.0, -0.012)], "chrome", F, 40, lo=12)
            lathe([(0, 0.006), (0.005, 0.004), (0.007, -0.002), (0.006, -0.012), (0, -0.012)], "clear", F, 18, lo=False)
            for t in (0.4, 0.9, 2.9, 3.3, 5.2):
                box((0.014, 0.011 + 0.006 * math.sin(7 * t), 0.002), "fog", F @ M.Rotation(t, 4, "Z") @ M.Translation((0, 0.034, 0.005)), 0.0003, lo=False)
    wire([[(0.60, front + 0.05, 0.40), (0.60, front - 0.02, 0.375), (0.60, front - 0.045, 0.395), (0.60, front - 0.045, 0.415), (0.60, front - 0.01, 0.425), (0.60, front + 0.05, 0.415)]],
         "steel", 0.008)
    number(front - 0.012, 0.555, -1)
    # the rear one
    side, back, rear, z = HALF_W + 0.035, TAIL_Y - 0.16, TAIL_Y + 0.13, 0.31
    path = lifted(plan([(-side, back), (-side, rear), (side, rear), (side, back)], 0.130, 0.06, 9), z)
    path = [(p, -o, u) if o.dot(p - V((0, 3.0, 0))) < 0 else (p, o, u) for p, o, u in path]
    kit.bind("-", 1.0, 1.0)
    low = [(-0.12, -0.096), (-0.030, -0.100), (-0.005, -0.084), (0.002, -0.050), (0.002, -0.026), (-0.006, -0.022), (-0.006, 0.030), (0.002, 0.034), (0.001, 0.062), (-0.012, 0.088),
           (-0.030, 0.098), (-0.12, 0.100)]
    sweep(low, path, "black", bevel=0.004, fine=0.006, reach=0.012, tol=0.0015)
    sweep([(-0.009, -0.021), (0.007, -0.021), (0.0105, -0.014), (0.0105, 0.022), (0.007, 0.029), (-0.009, 0.029)], path[2:-2], "strip", bevel=0.0015, fine=0.006, reach=0.009, tol=0.0015)
    box((1.50, 0.105, 0.005), "zinc", at(0, TAIL_Y + 0.064, z + 0.1025), 0.0015)
    chequer(-0.75, 0.75, TAIL_Y + 0.012, TAIL_Y + 0.116, z + 0.1052)
    for x in (-0.72, -0.24, 0.24, 0.72):
        screw((x, TAIL_Y + 0.030, z + 0.105), (0, 0, 1), 0.005)
    number(TAIL_Y + 0.144, 0.325, 1, bent=True)
    box((0.125, 0.034, 0.028), "trim", at(0, TAIL_Y + 0.151, 0.398), 0.007, 3)
    box((0.090, 0.020, 0.004), "clear", at(0, TAIL_Y + 0.151, 0.3835), 0.001, lo=False)


def number(y, z, way, bent=False):
    """A number plate: pressed tin in a black frame, held by two screws; its characters stand in both alphabets, and mirrored: the game mirrors the van."""
    w, h, first = 0.520, 0.112, len(kit.PARTS)
    kit.bind("-", 1.0, 1.0)
    box((w + 0.026, 0.012, h + 0.024), "trim", at(0, y - way * 0.003, z), 0.004)
    o = rounded([(-w / 2, z - h / 2), (w / 2, z - h / 2), (w / 2, z + h / 2), (-w / 2, z + h / 2)], 0.010, 4)
    plate(o, "Y", *sorted((y + way * 0.0035, y + way * 0.0055)), "plate", 0.0006, lo=False)
    sweep([(0.0, -0.006), (0.0022, -0.0045), (0.0022, -0.0025), (0.0, -0.001)], ring(o, "Y", y + way * 0.0054, way), "ink", True, 0.0, lo=False)
    sweep([(-0.001, -0.0035), (0.0035, -0.0035), (0.0040, 0.0), (0.0035, 0.0055), (-0.001, 0.0065)], ring(o, "Y", y + way * 0.0030, way, 0.05), "trim", True, 0.0006, lo=False)
    cu = bpy.data.curves.new("number", "FONT")
    cu.body, cu.align_x, cu.align_y, cu.size, cu.extrude, cu.bevel_depth, cu.space_character = "K 417 EM", "CENTER", "CENTER", 0.098, 0.0009, 0.0004, 1.05
    t = bpy.data.objects.new("number", cu)
    bpy.context.scene.collection.objects.link(t)
    me = bpy.data.meshes.new_from_object(t.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(t)
    bm = bmesh.new()
    bm.from_mesh(me)
    put(bm, "ink", facing((0, y + way * 0.0060, z - 0.002), (0, way, 0)) @ M.Scale(-1, 4, X), 0.0)
    for x in (-0.205, 0.205):
        rivet((x, y + way * 0.0055, z + 0.040), (0, way, 0), 0.006)
    for p in kit.PARTS[first:]:                                   # (flat tin: it does not bend with the bumper)
        p.stiff = V((0, y, z))


# --------------------------------------------------------------------------- rubbers and frames

SEAL = [(-0.006, -0.0165), (0.003, -0.0165), (0.0078, -0.0125), (0.0085, -0.0045), (0.0062, -0.0030), (0.0062, 0.0005), (0.0085, 0.0020), (0.0085, 0.0095), (0.0035, 0.0145),
        (-0.006, 0.0145)]


def window(outline, axis, a, way, slider=False):
    """A window's rubber over the edge of its hole, a filler strip pressed into its groove; a slider's aluminium frames and its latch behind it."""
    sweep(SEAL, ring(outline, axis, a, way, 0.11), "rubber", True, 0.0008, fine=0.0032)
    if not slider:
        return
    small = inset(outline, 0.0235)
    sweep([(-0.023, -0.0075), (-0.0085, -0.0075), (-0.0085, 0.0085), (-0.023, 0.0085)], ring(small, axis, a, way, 0.11), "alu", True, 0.001, sunk=False)
    us, ws = [p[0] for p in outline], [p[1] for p in outline]
    mid, z0, z1 = (min(us) + max(us)) / 2, min(ws) + 0.03, max(ws) - 0.03
    for d, deep in ((-0.007, 0.011), (0.009, 0.019)):
        box((0.010, 0.020, z1 - z0), "alu", at(a - way * deep, mid + d, (z0 + z1) / 2), 0.0015)
    box((0.016, 0.018, 0.055), "trim", at(a - way * 0.008, mid + 0.016, 1.50), 0.004)


def rubbers():
    kit.bind("-", 1.0, 0.95)
    a, b = shell.HOLE_Z
    group("Trim")
    for y0, y1 in PANES[-1]:
        window(shell.box(y0 - 0.002, y1 + 0.002, a, b, shell.CORNER, 7), "X", -HALF_W, -1, slider=True)
    lean = lambda z, by: screen_y(z) + by
    for s in (-1, 1):
        group("Trim" + DOORS[s])
        y1 = FRONT_DOOR[1]
        window(rounded([(lean(a, 0.108), a), (y1 - 0.046, a), (y1 - 0.046, b), (lean(b, 0.108), b)], 0.045, 7), "X", s * HALF_W, s)
        quarter = lean(WIN_TOP - 0.046, 0.10) + 0.014           # the bar between the quarter light and the window that winds down
        box((0.016, 0.022, b - a), "rubber", at(s * (HALF_W - 0.012), quarter, (a + b) / 2), 0.003)
    group("TrimDoorSlide")
    window(shell.box(SLIDE[0] + 0.046, SLIDE[1] - 0.046, a, b, shell.CORNER, 7), "X", HALF_W, 1, slider=True)
    for s in (-1, 1):
        group("TrimDoorRear" + ("L" if s < 0 else "R"))
        w = REAR_POST - 0.005
        x0, x1 = sorted((s * 0.058, s * (w - 0.058)))
        window(shell.box(x0, x1, 1.302, WIN_TOP - 0.070, shell.CORNER, 7), "Y", TAIL_Y, 1)
    # the windscreen's: along the cowl, up the pillars, under the roof's brow
    group("Trim")
    lo, hi = V((HALF_W - 0.075, SCREEN_BASE[0] + 0.006, SCREEN_BASE[1] + 0.018)), V((HALF_W - 0.085, SCREEN_TOP[0] + 0.004, WIN_TOP - 0.012))
    rise = (hi - lo).normalized()
    out = V((0, -rise.z, rise.y)).normalized()
    flat = rounded([(-lo.x, 0.0), (lo.x, 0.0), (hi.x, (hi - lo).length), (-hi.x, (hi - lo).length)], 0.045, 7)
    frames = [(V((p.x, lo.y, lo.z)) + V((0, rise.y, rise.z)).normalized() * p.z, out, u) for p, _, u in ring(flat, "Y", 0.0, -1, 0.10)]
    up = V((0, rise.y, rise.z)).normalized()
    frames = [(p, o, (X * u.x + up * u.z).normalized()) for p, o, u in frames]
    sweep([(-0.016, -0.022), (0.004, -0.022), (0.011, -0.014), (0.012, 0.000), (0.008, 0.002), (0.008, 0.006), (0.012, 0.008), (0.010, 0.018), (-0.016, 0.018)], frames, "rubber", True,
          0.0012, fine=0.004, reach=0.009)


def strips():
    """The rubber rails along the sides at knee height; the black flares bolted round the arches."""
    def rail(s, y0, y1, flat):
        k = 0.62 if flat else 1.0
        prof = [(-0.004, -0.0235), (0.005 * k, -0.0235), (0.0115 * k, -0.017), (0.0115 * k, -0.006), (0.0078 * k, -0.003), (0.0078 * k, 0.003), (0.0115 * k, 0.006), (0.0115 * k, 0.017),
                (0.005 * k, 0.0235), (-0.004, 0.0235)]
        sweep(prof, along((s * HALF_W, y0, 0.86), (s * HALF_W, y1, 0.86), (s, 0, 0), (0, 0, 1)), "strip", bevel=0.0016, fine=0.005)
        for y in (y0 + 0.02, y1 - 0.02):
            rivet((s * (HALF_W + 0.0078 * k), y, 0.86), (s, 0, 0), 0.0045)
    kit.bind("-", 1.0, 0.9)
    group("Trim")
    for s in (-1, 1):
        start = van.B_PILLAR[1] + 0.012 if s < 0 else SLIDE[1] + 0.02
        rail(s, start, REAR_Y - ARCH_R - 0.075, s > 0)
        rail(s, REAR_Y + ARCH_R + 0.075, TAIL_Y - 0.15, s > 0)
    for s in (-1, 1):
        group("Trim" + DOORS[s])
        rail(s, FRONT_Y + ARCH_R + 0.085, FRONT_DOOR[1] - 0.015, False)
    group("TrimDoorSlide")
    rail(1, SLIDE[0] + 0.015, SLIDE[1] - 0.015, True)

    def flare(s, cy, d0, d1, flat, seam=None):
        """`seam`: (which end, its place along the van): cut upright there, where the door's share meets the wing's."""
        k = 0.55 if flat else 1.0
        prof = [(-0.034, -0.008), (0.010 * k, -0.010), (0.0155 * k, -0.004), (0.0150 * k, 0.010), (0.0065 * k, 0.040), (0.0015 * k, 0.047), (-0.004, 0.047)]
        n = max(3, int((d1 - d0) / 5))
        frames = []
        for j in range(n + 1):
            t = math.radians(d0 + (d1 - d0) * j / n)
            r = V((0, math.cos(t), math.sin(t)))
            frames.append((V((s * HALF_W, cy, 0.36)) + r * ARCH_R, X * s, r))
        if seam:
            end, y = seam
            up = math.sqrt(ARCH_R ** 2 - (y - cy) ** 2)
            frames[end] = V((s * HALF_W, y, 0.36 + up)), X * s, Z * (ARCH_R / up)
        sweep(prof, frames, "black", bevel=0.002, tol=0.0010, fine=0.004, reach=0.010)
        for j in range(int((d1 - d0) / 17)):
            t = math.radians(d0 + 9 + 17 * j)
            r = V((0, math.cos(t), math.sin(t)))
            screw(V((s * (HALF_W + 0.0068 * k), cy, 0.36)) + r * (ARCH_R + 0.030), V((s, 0, 0)) + r * 0.25, 0.0042)
    for s in (-1, 1):
        group("Trim")
        flare(s, REAR_Y, 5.5, 174.5, s > 0)
        meet = math.degrees(math.acos((FRONT_DOOR[0] - FRONT_Y) / ARCH_R))
        flare(s, FRONT_Y, meet, 174.5, False, (0, FRONT_DOOR[0] - 0.003))
        group("Trim" + DOORS[s])
        flare(s, FRONT_Y, 5.5, meet, False, (-1, FRONT_DOOR[0] + 0.003))


# --------------------------------------------------------------------------- hinges, handles, mirrors

def handles():
    """A pull in its cup on each door, its lock beside it."""
    def pull(p, way, long, name, tall=0.036):
        group(name)
        kit.bind("-", 1.1, 1.5)
        F = facing(p, way)
        cup = rounded([(-long / 2 - 0.022, -tall), (long / 2 + 0.022, -tall), (long / 2 + 0.022, tall), (-long / 2 - 0.022, tall)], 0.024, 6)
        rim = [(F @ V((u, w, 0)), F.to_3x3() @ Z, F.to_3x3() @ n) for (u, w), n in zip(cup, _normals(cup))]
        sweep([(-0.003, -0.007), (0.003, -0.007), (0.0045, -0.002), (0.003, 0.003), (-0.003, 0.003)], rim, "trim", True, 0.0008)
        box((long + 0.030, 2 * tall - 0.008, 0.003), "hole", F @ M.Translation((0, 0, 0.0005)), 0.0)
        lever = [(-long / 2 - 0.004, 0.005), (-long / 2 + 0.012, 0.016), (-long / 4, 0.021), (long / 4, 0.021), (long / 2 - 0.012, 0.016), (long / 2 + 0.004, 0.005)]
        frames = [(F @ V((u, 0.006, h)), F.to_3x3() @ Z, F.to_3x3() @ Y) for u, h in lever]
        sweep([(-0.005, -0.014), (0.004, -0.014), (0.006, -0.009), (0.006, 0.009), (0.004, 0.014), (-0.005, 0.014)], frames, "trim", bevel=0.0015)
        L = F @ M.Translation((long / 2 + 0.050, 0.0, 0.0))
        lathe([(0, 0.0055), (0.0095, 0.0055), (0.0125, 0.003), (0.0135, 0), (0, 0)], "chrome", L, 28, lo=8)
        box((0.0022, 0.009, 0.002), "hole", L @ M.Translation((0, 0, 0.0055)), 0.0, lo=False)
    for s in (-1, 1):
        pull((s * HALF_W, FRONT_DOOR[1] - 0.17, 1.13), (s, 0, 0), 0.15, "Trim" + DOORS[s], 0.030)
    pull((HALF_W, SLIDE[0] + 0.20, 1.05), (1, 0, 0), 0.19, "TrimDoorSlide")
    pull((0.150, TAIL_Y, 1.160), (0, 1, 0), 0.15, "TrimDoorRearR", 0.030)


def _normals(pts):
    out = []
    mid = sum((V(p) for p in pts), V((0, 0))) / len(pts)
    for k, p in enumerate(pts):
        d = V(pts[(k + 1) % len(pts)]) - V(pts[k - 1])
        n = V((-d.y, d.x)).normalized()
        out.append(V((*(n if n.dot(V(p) - mid) > 0 else -n), 0)))
    return out


def hinges():
    """The cab doors' two on the wings; the rear leaves' straps, the one at the window short."""
    for s in (-1, 1):
        group("Trim")
        kit.bind("-", 1.0, 1.1)
        for z in (0.915, 1.085):
            y = FRONT_DOOR[0] - 0.003
            lathe([(0, 0), (0.0095, 0), (0.0095, 0.024), (0.0088, 0.0245), (0.0088, 0.0265), (0.0095, 0.027), (0.0095, 0.051), (0.0088, 0.0515), (0.0088, 0.0535), (0.0095, 0.054), (0.0095, 0.078),
                   (0.006, 0.083), (0, 0.084)], "steel", at(s * (HALF_W + 0.008), y, z - 0.04), 20, 0.0005, lo=8)
            box((0.008, 0.055, 0.062), "steel", at(s * (HALF_W + 0.002), y - 0.030, z), 0.0025)
            for dz in (-0.017, 0.017):
                screw((s * (HALF_W + 0.006), y - 0.036, z + dz), (s, 0, 0), 0.005, "steel")
        name = "TrimDoorRear" + ("L" if s < 0 else "R")
        for z, long in zip(REAR_HINGES, (0.255, 0.046, 0.205)):
            group(name)
            x = REAR_POST - 0.006
            o = [(s * x, z - 0.030), (s * x, z + 0.030), (s * (x - long * 0.35), z + 0.026), (s * (x - long + 0.012), z + 0.014), (s * (x - long), z + 0.006), (s * (x - long), z - 0.006),
                 (s * (x - long + 0.012), z - 0.014), (s * (x - long * 0.35), z - 0.026)]
            plate(o, "Y", TAIL_Y - 0.001, TAIL_Y + 0.0065, "steel", 0.0018)
            if long > 0.1:
                for dz in (-0.007, 0.007):
                    box((long * 0.74, 0.005, 0.0045), "steel", at(s * (x - long * 0.44), TAIL_Y + 0.0075, z + dz), 0.0018, lo=False)
            for k in range(1 if long < 0.1 else 3):
                screw((s * (x - 0.030 - k * long * 0.34), TAIL_Y + 0.0065, z), (0, 1, 0), 0.0055, "steel")
            group("Trim")
            lathe([(0, 0), (0.0125, 0), (0.0125, 0.030), (0.0115, 0.0305), (0.0115, 0.0335), (0.0125, 0.034), (0.0125, 0.066), (0.0115, 0.0665), (0.0115, 0.0695), (0.0125, 0.070), (0.0125, 0.100),
                   (0.008, 0.106), (0, 0.107)], "steel", at(s * (REAR_POST + 0.008), TAIL_Y + 0.008, z - 0.05), 20, 0.0005, lo=9)
            box((0.060, 0.008, 0.070), "steel", at(s * (REAR_POST + 0.034), TAIL_Y + 0.003, z), 0.0025)


def mirrors():
    """Tall lorry mirrors on bent tubes; the passenger's cracked and taped."""
    for s in (-1, 1):
        group("Trim" + DOORS[s])
        kit.bind("-", 1.1, 1.2)
        x, y, z = s * (HALF_W + 0.165), -1.800, 1.445
        for z0, z1, back in ((1.225, 1.345, -1.785), (1.235, 1.560, -1.752)):
            foot = V((s * (HALF_W - 0.004), back, z0))
            wire([[foot, foot + V((s * 0.05, -0.004, 0.005)), V((s * (HALF_W + 0.11), y + 0.004, z1 - 0.030)), V((x - s * 0.03, y, z1)), V((x, y, z1))]], "steel", 0.0085)
        box((0.008, 0.075, 0.040), "steel", at(s * (HALF_W + 0.002), -1.768, 1.230), 0.003)
        for dy in (-0.026, 0.026):
            screw((s * (HALF_W + 0.006), -1.768 + dy, 1.230), (s, 0, 0), 0.0045, "steel")
        w, h = 0.082, 0.152
        rim = rounded([(x - w, z - h), (x + w, z - h), (x + w, z + h), (x - w, z + h)], 0.036, 7)
        nor = _normals(rim)
        prof = [(0.030, 0.0), (0.026, 0.004), (-0.004, 0.003), (-0.024, -0.005), (-0.036, -0.015), (-0.042, -0.027)]      # (out is back along the van; the shell closes in front, drawn in less than its corners' round)

        def shellmesh(pts, ns, p2):
            bm = bmesh.new()
            rows = [[bm.verts.new((u + n.x * k, y + o, v + n.y * k)) for (u, v), n in zip(pts, ns)] for o, k in p2]
            for r0, r1 in zip(rows, rows[1:]):
                for k in range(len(pts)):
                    bm.faces.new((r0[k], r0[(k + 1) % len(pts)], r1[(k + 1) % len(pts)], r1[k]))
            tip = bm.verts.new((x, y - 0.0440, z))                # (its front a low dome: a flat one of many corners is cut into slivers)
            for k in range(len(pts)):
                bm.faces.new((rows[-1][k], rows[-1][(k + 1) % len(pts)], tip))
            bm.faces.new(rows[0])
            return bm
        keep = list(range(0, len(rim), 2))
        put(shellmesh(rim, nor, prof), "trim", None, 0.002, lo=shellmesh([rim[k] for k in keep], [nor[k] for k in keep], [prof[k] for k in (0, 2, 3, 5)]))
        glass = inset(rim, 0.007)
        plate(glass, "Y", y + 0.0285, y + 0.0315, "mirror", 0.0008)
        sweep([(-0.001, -0.005), (0.0035, -0.005), (0.0045, 0.0), (0.0035, 0.004), (-0.001, 0.004)], ring(rim, "Y", y + 0.030, 1, 0.05), "trim", True, 0.0008, lo=False)
        if s > 0:                                                 # the crack: a star low in its outer corner, tape over it
            c = V((x + 0.030, y + 0.0317, z - 0.070))
            lines = []
            for t, long in ((0.2, 0.05), (1.1, 0.13), (1.9, 0.20), (2.7, 0.12), (3.6, 0.07), (4.7, 0.06), (5.6, 0.06)):
                p, line = c.copy(), [c.copy()]
                for k in range(5):
                    p = p + V((math.cos(t + R.uniform(-0.25, 0.25)), 0, math.sin(t + R.uniform(-0.25, 0.25)))) * long / 5
                    if abs(p.x - x) < w - 0.01 and abs(p.z - z) < h - 0.01:
                        line.append(p.copy())
                if len(line) > 1:
                    lines.append(line)
            wire(lines, "hole", 0.0006, lo=False)
            box((0.175, 0.0012, 0.046), "tape", at(x, y + 0.0335, z - 0.100, ry=0.10), 0.0003)
            box((0.0012, 0.060, 0.046), "tape", at(x + 0.0875, y + 0.004, z - 0.109, ry=0.10), 0.0003)


# --------------------------------------------------------------------------- the glass's and the roof's

def wipers():
    group("Trim")
    kit.bind("-", 1.0, 1.1)
    lean = math.atan2(SCREEN_TOP[0] - SCREEN_BASE[0], SCREEN_TOP[1] - SCREEN_BASE[1])
    off = V((0, -math.cos(lean), math.sin(lean)))
    for x in WIPERS:                                              # (at rest: lying along the screen's foot)
        base, tip = V((x, -1.985, 1.158)), V((x + 0.655, screen_y(1.262) - 0.019, 1.262))
        run = (tip - base).normalized()
        side = run.cross(off).normalized()
        lathe([(0, 0.030), (0.010, 0.030), (0.0165, 0.024), (0.019, 0.012), (0.019, 0), (0, 0)], "trim", facing(base - V((0, 0, 0.012)), (0, -0.35, 1)), 28, lo=9)
        arm = [(base + off * 0.014, 1.0), (base.lerp(tip, 0.18) + off * 0.016, 1.0), (base.lerp(tip, 0.30) + off * 0.014, 0.62), (base.lerp(tip, 0.55) + off * 0.012, 0.5), (base.lerp(tip, 0.60) + off * 0.008, 0.45)]
        bm, lo = bmesh.new(), bmesh.new()
        for b in (bm, lo):
            rings = [[b.verts.new(p + side * (0.0095 * k * a) + off * (0.0045 * c)) for a, c in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for p, k in arm]
            for r0, r1 in zip(rings, rings[1:]):
                for k in range(4):
                    b.faces.new((r0[k], r0[(k + 1) % 4], r1[(k + 1) % 4], r1[k]))
            b.faces.new(rings[0])
            b.faces.new(rings[-1])
        put(bm, "trim", None, 0.0015, lo=lo)
        wire([[base.lerp(tip, 0.20) + off * 0.008, base.lerp(tip, 0.28) + off * 0.006]], "zinc", 0.004, lo=False)
        a, b = base.lerp(tip, 0.20), tip
        sweep([(-0.0005, -0.0016), (0.0055, -0.0035), (0.0105, -0.0048), (0.0125, -0.0030), (0.0125, 0.0030), (0.0105, 0.0048), (0.0055, 0.0035), (-0.0005, 0.0016)],
              [(p - off * 0.006, off, side) for p in spaced([a, b], False, 0.06)], "rubber", bevel=0.0006, fine=0.0035)
        for t in (0.34, 0.60, 0.86):
            box((0.014, 0.060, 0.007), "trim", facing(base.lerp(tip, t) + off * 0.0095, off) @ M.Rotation(math.atan2(*reversed([run.dot(facing((0, 0, 0), off).to_3x3() @ X), run.dot(facing((0, 0, 0), off).to_3x3() @ Y)])) - math.pi / 2, 4, "Z"),
                0.002, lo=False)
    # the heater's two louvres in the bonnet's back corners, the washers' jets
    group("TrimDoorBonnet")
    slope = math.atan2(1.15 - 1.107, -1.95 + 2.25)
    for s in (-1, 1):
        F = at(s * 0.56, -2.075, 1.1405, rx=slope)
        box((0.36, 0.078, 0.006), "trim", F, 0.002)
        for k in range(6):
            box((0.335, 0.0075, 0.005), "hole", F @ M.Translation((0, -0.0285 + 0.0115 * k, 0.0012)), 0.0, lo=False)
            box((0.340, 0.0075, 0.0035), "trim", F @ M.Translation((0, -0.0235 + 0.0115 * k, 0.0050)) @ M.Rotation(0.5, 4, "X"), 0.0010, lo=False)
        J = at(s * 0.33, -2.190, 1.1215, rx=slope)
        box((0.026, 0.036, 0.012), "trim", J, 0.005)


def roof():
    """The hatch's frame and lid, three amber clearance lamps on the brow, the whip aerial."""
    group("Trim")
    kit.bind("-", 1.0, 0.5)
    o = rounded([(-0.32, 0.64), (0.32, 0.64), (0.32, 1.10), (-0.32, 1.10)], 0.04, 4)
    frames = [(V((p.x, p.z, ROOF_Z)), Z, V((u.x, u.z, 0))) for p, _, u in ring(o, "Y", 0, -1, 0.14)]
    sweep([(-0.02, -0.02), (0.022, -0.02), (0.026, -0.01), (0.022, 0.016), (-0.02, 0.022)], frames, "black", True, 0.003)
    bm = lambda: shellbox((0.60, 0.42, 0.030), (0, 0.87, ROOF_Z + 0.034))
    put(bm(), "black", None, 0.012, lo=bm())
    kit.bind("-", 1.0, 0.8)
    for x in (-0.30, 0.0, 0.30):
        box((0.108, 0.060, 0.016), "trim", at(x, SCREEN_TOP[0] + 0.155, ROOF_Z - 0.004), 0.006)
        box((0.086, 0.040, 0.026), "amber", at(x, SCREEN_TOP[0] + 0.155, ROOF_Z + 0.014), 0.010, 3)
    lathe([(0, 0.034), (0.006, 0.034), (0.011, 0.026), (0.020, 0.006), (0.020, 0), (0, 0)], "trim", at(0.45, SCREEN_TOP[0] + 0.14, ROOF_Z - 0.008), 20, lo=8)
    wire([[(0.45, SCREEN_TOP[0] + 0.14, ROOF_Z + 0.02), (0.45, SCREEN_TOP[0] + 0.36, ROOF_Z + 0.075), (0.45, SCREEN_TOP[0] + 0.60, ROOF_Z + 0.090)]], "steel", 0.0028)


def shellbox(size, loc):
    import shapes as s
    return s.rbox(size, loc, r=0.0, seg=1)


# --------------------------------------------------------------------------- the tail, the door side, below

def tail():
    """The rear lamps' clusters (the red lenses are the lamps' own object), the high brake lamp's base."""
    for s in (-1, 1):
        group("Trim")
        kit.bind("-", 1.0, 1.4)
        x, y = s * (HALF_W - 0.060), TAIL_Y
        o = rounded([(x - 0.050, 0.575), (x + 0.050, 0.575), (x + 0.050, 1.015), (x - 0.050, 1.015)], 0.014, 5)
        plate(o, "Y", y - 0.004, y + 0.014, "trim", 0.003)
        sweep([(-0.002, -0.006), (0.004, -0.006), (0.0055, -0.002), (0.004, 0.002), (-0.002, 0.002)], ring(inset(o, 0.003), "Y", y + 0.014, 1, 0.07), "chrome", True, 0.0008, lo=False)
        for z, h, m in ((0.815, 0.098, "amber"), (0.718, 0.072, "clear")):
            lens_block(x, z, 0.076, h, m)
        for z in (0.592, 0.998):
            screw((x, y + 0.014, z), (0, 1, 0), 0.004)
    box((0.330, 0.020, 0.048), "trim", at(0, TAIL_Y + 0.002, DOOR_TOP + 0.050), 0.006)


def lens_block(x, z, w, h, m):
    o = rounded([(x - w / 2, z - h / 2), (x + w / 2, z - h / 2), (x + w / 2, z + h / 2), (x - w / 2, z + h / 2)], 0.007, 3)
    dished(o, "Y", TAIL_Y + 0.016, 1, m, lambda u, v: 0.013 - 0.005 * u ** 4 - 0.003 * v ** 6 + (0.0011 * abs(math.sin(v * h * 400)) + 0.0004 * math.sin(u * 30)) * (1 - v ** 6), step=0.0016)


def repeaters():
    """The side indicators on the wings: a ribbed amber lens on a rubber base."""
    group("Trim")
    kit.bind("-", 1.0, 1.3)
    for s in (-1, 1):
        y, z = -2.25, 0.892
        outline = lambda by: rounded([(y - 0.038 + by, z - 0.0165 + by), (y + 0.038 - by, z - 0.0165 + by), (y + 0.038 - by, z + 0.0165 - by), (y - 0.038 + by, z + 0.0165 - by)], 0.010 - by, 4)
        a, b = sorted((s * (HALF_W - 0.006), s * (HALF_W + 0.0035)))
        plate(outline(0.0), "X", a, b, "trim", 0.0015)
        dished(outline(0.0035), "X", s * (HALF_W + 0.003), s, "amber", lambda u, v: 0.0105 - 0.005 * u ** 4 - 0.004 * v ** 4 + 0.0008 * abs(math.sin(u * 22)), step=0.0014)


def door_side():
    """The sliding door's rail and its end stop; the folding step under it, its tread worn bright."""
    group("Trim")
    kit.bind("-", 1.0, 0.9)
    y0, y1, z = shell.RAIL
    c = [(-0.004, -0.019), (0.009, -0.019), (0.0115, -0.016), (0.0115, -0.0075), (0.0085, -0.0075), (0.0085, 0.0075), (0.0115, 0.0075), (0.0115, 0.016), (0.009, 0.019), (-0.004, 0.019)]
    sweep(c, along((HALF_W, y0, z), (HALF_W, y1, z), (1, 0, 0), (0, 0, 1)), "alu", bevel=0.0008, fine=0.004)
    sweep([(0.0075, -0.0073), (0.0090, -0.0073), (0.0090, 0.0073), (0.0075, 0.0073)], along((HALF_W, y0 + 0.004, z), (HALF_W, y1 - 0.01, z), (1, 0, 0), (0, 0, 1)), "hole", bevel=0.0, lo=False)
    box((0.014, 0.030, 0.050), "trim", at(HALF_W + 0.005, y1 + 0.004, z), 0.004)
    for k in range(6):
        rivet((HALF_W + 0.0112, y0 + 0.05 + k * 0.20, z + 0.0125), (1, 0, 0), 0.003)
    kit.bind("-", 1.0, 0.8)
    a, b, top = SLIDE[0] + 0.06, SLIDE[1] - 0.06, van.STEP_Z
    box((0.215, b - a, 0.006), "zinc", at(HALF_W - 0.005, (a + b) / 2, top - 0.003), 0.0015)
    chequer(HALF_W - 0.105, HALF_W + 0.085, a + 0.01, b - 0.01, top + 0.0006)
    sweep([(-0.010, -0.036), (0.010, -0.036), (0.016, -0.028), (0.016, 0.002), (0.008, 0.009), (-0.010, 0.009)], along((HALF_W + 0.092, a, top), (HALF_W + 0.092, b, top), (1, 0, 0), (0, 0, 1)),
          "strip", bevel=0.002)
    for y in (a + 0.14, b - 0.14):
        box((0.20, 0.008, 0.040), "steel", at(HALF_W - 0.010, y, top - 0.026), 0.002)
        box((0.012, 0.045, 0.170), "steel", at(HALF_W - 0.085, y, top + 0.065), 0.002)
    # the brackets that carry the sliding door on its rail
    group("TrimDoorSlide")
    for z in (0.47, BELT_Z + 0.01):
        box((0.030, 0.050, 0.030), "steel", at(HALF_W - 0.04, SLIDE[1] - 0.03, z), 0.004)


def below():
    """The exhaust: pipe, clamps, silencer, a tail pipe under the bumper; the foot bar behind it."""
    group("Trim")
    kit.bind("-", 1.0, 0.55)
    line = [(0.30, -2.0, 0.30), (0.30, -0.6, 0.26), (0.42, -0.4, 0.26), (0.64, -0.1, 0.26), (0.64, 1.4, 0.26), (0.64, 2.9, 0.26), (0.64, 3.45, 0.19), (0.64, 3.74, 0.17)]
    wire([line], "iron", 0.024, res=10)
    lathe([(0, 0), (0.060, 0.004), (0.092, 0.022), (0.099, 0.030), (0.099, 0.510), (0.092, 0.518), (0.060, 0.536), (0, 0.540)], "iron", facing((0.64, 0.18, 0.26), (0, 1, 0)), 40, lo=14)
    for y in (0.13, 0.78, 2.35):
        lathe([(0.027, 0), (0.034, 0.002), (0.034, 0.020), (0.027, 0.022)], "zinc", facing((0.64, y, 0.26), (0, 1, 0)), 24, lo=8)
    y, z = TAIL_Y + 0.14, 0.15
    bar = [(-0.50, TAIL_Y - 0.12, 0.30), (-0.47, y - 0.06, z + 0.035), (-0.42, y, z), (-0.10, y, z), (0.20, y, z), (0.25, y - 0.06, z + 0.035), (0.28, TAIL_Y - 0.12, 0.30)]
    wire([bar], "steel", 0.018, res=10)
    for x in [-0.33 + 0.05 * k for k in range(10)]:
        lathe([(0.0178, 0), (0.0205, 0.003), (0.0205, 0.013), (0.0178, 0.016)], "strip", facing((x, y, z), (1, 0, 0)), 20, lo=False)


def repairs():
    """What the crew did to it: a sheet riveted over a hole in the driver's side, sealant round it; the filler flap's lock."""
    group("Trim")
    kit.bind("-", 1.0, 1.2)
    x = -(HALF_W - 0.009)
    y0, y1, z0, z1 = 2.72, 3.20, 0.515, 0.765
    o = [(y0, z0), (y1, z0 + 0.006), (y1 - 0.004, z1), (y0 + 0.055, z1 - 0.004), (y0 + 0.004, z1 - 0.050)]
    plate(o, "X", x - 0.0025, x + 0.004, "patch", 0.0006)
    sweep([(-0.001, -0.004), (0.0022, -0.003), (0.0030, 0.002), (0.0012, 0.008), (-0.001, 0.009)], ring(o, "X", x, -1, 0.03), "trim", True, 0.0006, lo=False)
    for (a, b), n in zip(zip(o, o[1:] + o[:1]), (7, 4, 6, 2, 3)):
        d = (V(b) - V(a)).normalized()
        inwards = V((-d.y, d.x)) * 0.016
        for k in range(n):
            p = V(a).lerp(V(b), (k + 0.5) / n) + inwards
            rivet((x - 0.0025, p.x + R.uniform(-0.004, 0.004), p.y + R.uniform(-0.003, 0.003)), (-1, 0, 0), 0.0048)
    (a, b), (c, d) = shell.FILLER
    lathe([(0, 0.006), (0.009, 0.006), (0.012, 0.003), (0.013, 0), (0, 0)], "chrome", facing((-HALF_W, b - 0.030, (c + d) / 2), (-1, 0, 0)), 24, lo=7)


def build():
    face()
    bumpers()
    rubbers()
    strips()
    handles()
    hinges()
    mirrors()
    wipers()
    roof()
    tail()
    repeaters()
    door_side()
    below()
    repairs()
