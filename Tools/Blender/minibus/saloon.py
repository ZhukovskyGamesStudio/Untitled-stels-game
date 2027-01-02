"""The minibus's soft things behind the cab: the found couch along the driver's wall — faded wide corduroy, one back cushion off another couch, a split arm
taped over, a lap belt a place, its rear end sawn out round the wheel's housing and boarded with plywood —, somebody's grandmother's crochet blanket
over its back, and the luggage in the net over it: a bedroll, a sleeping bag in its sack, a rolled blanket, a holdall. Kit parts as cab.py's, laid out in
van_interior.py's measures; inside.py bakes them onto one sheet."""
import math

import bmesh
import numpy as np
from mathutils import Matrix as M, Vector as V

import van
import van_interior as home
from guards import kit
from guards.kit import at, box, group, put, wire

from .cab import block, corded
from .soft import Skin, bell, cushion, folds, lying, noise, step
from .stuff import rgb

X, Y, Z = V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1))
FLOOR, SEAT = home.FLOOR, home.COUCH_SEAT
(Y0, Y1), FRONT, ARM = home.COUCH_Y, home.COUCH_FRONT, home.COUCH_ARM
BACK, MID, INNER = -home.WALL + 0.005, (Y0 + Y1) / 2, Y1 - Y0 - 2 * ARM
FACING = M(((0, 0, 1, 0), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))      # a cushion turned to look across the car: its x along the couch, its y up


def sheet(points, m, toward, layers=None, low=None, reach=0.010, closed=False, tris=None):
    """A grid of points (nu, nv, 3) as a part, its front to `toward` (a way, or what gives one for points); `layers`: name → a value or a colour
    for each point; `low`: the game's grid."""
    def made(p, extra=None):
        nu, nv = p.shape[:2]
        bm = bmesh.new()
        names = {k: (bm.verts.layers.float_color if v.ndim == 3 else bm.verts.layers.float).new(k) for k, v in (extra or {}).items()}
        vs = [[bm.verts.new(p[i, j]) for j in range(nv)] for i in range(nu)]
        for k, v in (extra or {}).items():
            for i in range(nu):
                for j in range(nv):
                    vs[i][j][names[k]] = (*v[i, j], 1) if v.ndim == 3 else v[i, j]
        for i in range(nu if closed else nu - 1):
            a, b = vs[i], vs[(i + 1) % nu]
            for j in range(nv - 1):
                q = (a[j], b[j], b[j + 1], a[j + 1])
                q = [x for k, x in enumerate(q) if (x.co - q[k - 1].co).length > 1e-6]
                if len(q) > 2:
                    bm.faces.new(q)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)      # (a fan's middle is one point: its faces turn one way)
        return bm
    part = put(made(points, layers), m, None, 0.0, ang=70, lo=tris if low is None else made(low))
    part.reach = reach
    front = lambda c: toward(c) if callable(toward) else np.array(toward, float)
    me = part.hi.data
    if sum(np.dot(p.normal, front(np.array(p.center))) * p.area for p in me.polygons) < 0:
        me.flip_normals()
    vs, fs = part.lo
    t = vs[np.array(fs)]
    if sum(np.dot(n, front(c)) for n, c in zip(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), t.mean(1))) < 0:
        part.lo = vs, [f[::-1] for f in fs]
    return part


# --------------------------------------------------------------------------- the couch

def worn_cloth(seed, deep=1.0):
    """The unevenness of an old cushion: lumps in the filling, slack creases in the cloth."""
    def relief(p):
        return 0.0060 * deep * noise(p * 6, seed) + 0.0022 * noise(p * 19, seed + 1) - 0.0052 * deep * (1 - folds(p * (9, 4, 9), seed + 2)) * step(-0.1, 0.5, noise(p * 3.1, seed + 3))
    return relief


def plain(size, loc, r, seed, X_=None, tris=260, use=None, m="cord"):
    lumps = worn_cloth(seed, 0.6)
    return cushion(size, r, m, at(*loc) @ X_ if X_ else at(*loc), lambda p, n: lumps(p), tris, 0.0065, use=use)


def couch():
    """The frame, its cushions, its arms; what it is held with, what holds who sits on it."""
    group("CabCouch")
    saw, hx, hz = van.REAR_Y - 0.495, -van.HOUSING_X + 0.02, van.HOUSING_TOP + 0.015
    kicked = lambda p, n: 0.9 * step(0.3, 0.8, n[:, 0]) * step(0.02, -0.07, p[:, 2])
    kit.bind("-", 0.9, 0.95)
    plain((FRONT - BACK - 0.03, saw - Y0 - 0.01, 0.17), ((BACK + FRONT) / 2 - 0.01, (Y0 + saw) / 2, FLOOR + 0.185), 0.030, 1, use=kicked)
    plain((FRONT - hx - 0.02, Y1 - saw + 0.05, 0.17), ((hx + FRONT) / 2 - 0.015, (saw + Y1) / 2 - 0.03, FLOOR + 0.185), 0.030, 3, tris=160, use=kicked)
    kit.bind("-", 0.9, 0.7)
    plain((0.10, Y1 - Y0 - 0.03, FLOOR + 0.81 - hz), (BACK + 0.052, MID, (FLOOR + 0.81 + hz) / 2), 0.045, 2)
    plain((0.10, saw - Y0 - 0.015, 0.40), (BACK + 0.052, (Y0 + saw) / 2, FLOOR + 0.39), 0.045, 4, tris=120)
    box((hx - BACK, 0.016, hz + 0.02 - FLOOR - 0.10), "ply", at((BACK + hx) / 2, saw - 0.008, (FLOOR + 0.10 + hz + 0.02) / 2), 0.0015)
    box((hx + 0.012 - BACK, Y1 - saw + 0.012, 0.014), "ply", at((BACK + hx + 0.012) / 2, (saw + Y1) / 2 - 0.010, hz + 0.007), 0.0015)
    for y in (Y0 + 0.10, MID, Y1 - 0.10):
        kit.lathe([(0, -0.002), (0.018, -0.002), (0.019, 0.004), (0.0265, 0.090), (0.0265, 0.104), (0, 0.104)], "wood", at(FRONT - 0.07, y, FLOOR), 32, lo=10)
    for y in (Y0 + 0.17, Y1 - 0.17):                              # steel angles, screwed to the floor and to it
        box((0.090, 0.040, 0.006), "zinc", at(FRONT - 0.065, y, FLOOR + 0.0025), 0.001)
        box((0.006, 0.040, 0.160), "zinc", at(FRONT - 0.027, y, FLOOR + 0.080), 0.001)
        kit.bolts([((FRONT - 0.080, y, FLOOR + 0.0075), M()), ((FRONT - 0.022, y, FLOOR + 0.13), M.Rotation(math.pi / 2, 4, "Y"))], "screw", M(), 0.0085, 0.006)
    # two long seat cushions, two sat down on each
    w, sat = INNER / 2, []
    for k in range(2):
        half, deep = (w - 0.008) / 2, (0.046, 0.034, 0.040, 0.056)[2 * k:2 * k + 2]
        spots = [(0.02, (2 * i - 1) * w / 4, 0.16, deep[i]) for i in (0, 1)] + [(0.25, (2 * i - 1) * w / 4, 0.10, (0.012, 0.004, 0.006, 0.018)[2 * k + i]) for i in (0, 1)]
        lumps = worn_cloth(11 + k)

        def relief(p, n, spots=spots, half=half, lumps=lumps, k=k):
            up = step(0.1, 0.8, n[:, 2])
            full = np.clip(1 - (p[:, 0] / 0.28) ** 2, 0, 1) * np.clip(1 - (p[:, 1] / half) ** 2, 0, 1)
            out = lumps(p) + up * 0.030 * full ** 0.6
            for x, y, r, d in spots:
                away = np.hypot(p[:, 0] - x, p[:, 1] - y)
                out -= up * d * bell(away, r)
                # the cloth drawn into creases round where one sits
                turn = np.arctan2(p[:, 1] - y, p[:, 0] - x)
                out -= up * 0.0045 * bell(away - r * 0.95, 0.055) * (1 - folds(np.stack([np.cos(turn) * 3.4, np.sin(turn) * 3.4, away * 3], 1), 31 + k + int(y * 10)))
            front = step(0.2, 0.9, n[:, 0])
            return out + front * (0.006 * full - 0.0055 * (1 - folds(p * (6, 11, 4), 41 + k)))
        rub = lambda p, n, spots=spots: sum(0.95 * bell(np.hypot(p[:, 0] - x, p[:, 1] - y), r * 1.05) for x, y, r, _ in spots) * step(0.1, 0.8, n[:, 2]) + 0.55 * bell(p[:, 0] - 0.262, 0.025) * step(-0.05, 0.5, n[:, 2])
        kit.bind("-", 1.0, 1.2)
        X_ = at(FRONT - 0.285, Y0 + ARM + w * (k + 0.5), SEAT - 0.080)
        sat.append(cushion((0.56, w - 0.008, 0.17), 0.050, "cord", X_, relief, 1100, 0.0050, use=rub, reach=0.016))
        kit.bind("-", 0.8, 0.9)
        corded(Skin(sat[-1]), X_, 0.28, half, 0.085, 0.050, lambda v: 1, 0.0052)
    # four back cushions, the third not this couch's own
    backs = []
    for k in range(4):
        half, lumps = (INNER / 4 - 0.018) / 2, worn_cloth(51 + 3 * k)
        sag = (-0.010, 0, -0.014, -0.006)[k]

        def relief(p, n, half=half, lumps=lumps, sag=sag, k=k):
            face = step(0.0, 0.8, n[:, 2])
            full = np.clip(1 - (p[:, 0] / half) ** 2, 0, 1) * np.clip(1 - (p[:, 1] / 0.185) ** 2, 0, 1)
            out = lumps(p) + face * (0.020 + sag) * full ** 0.6 - 0.016 * face * bell(np.hypot(p[:, 0] - 0.01, p[:, 1] + 0.015), 0.10)
            out -= 0.0060 * face * bell(p[:, 1] + 0.11, 0.06) * (1 - folds(p * (4, 15, 5), 71 + k))
            if k == 2:                                            # (buttoned in the middle)
                away = np.hypot(p[:, 0], p[:, 1])
                turn = np.arctan2(p[:, 1], p[:, 0])
                out -= face * (0.020 * bell(away, 0.022) + 0.006 * np.abs(np.cos(turn * 3.5)) * bell(away - 0.030, 0.035))
            return out
        lean = math.radians(-8 + (3, -2, 5, 0)[k])
        X_ = at(BACK + 0.150 + (0.004, 0, 0.012, 0)[k], Y0 + ARM + INNER * (k + 0.5) / 4, SEAT + (0.207, 0.215, 0.196, 0.211)[k]) @ M.Rotation(lean, 4, "Y") @ M.Rotation(math.radians((3.0, -1.5, -4.5, 2.5)[k]), 4, "X") @ FACING
        kit.bind("-", 1.0, 1.1)
        rub = lambda p, n: 0.9 * step(0.0, 0.8, n[:, 2]) * bell(np.hypot(p[:, 0], (p[:, 1] - 0.03) * 0.8), 0.12) + 0.5 * bell(p[:, 1] - 0.18, 0.02)
        backs.append(cushion((2 * half, 0.37, 0.115), 0.048, "patch" if k == 2 else "cord", X_, relief, 560, 0.0050, use=rub, reach=0.014))
        kit.bind("-", 0.8, 0.9)
        corded(Skin(backs[-1]), X_, half, 0.185, 0.0575, 0.048, lambda v: 1, 0.0046)
        if k == 2:
            p, n = Skin(backs[-1]).drop(X_ @ V((0, 0, 0.3)), X_.to_3x3() @ V((0, 0, -1)))
            kit.lathe([(0, 0.006), (0.008, 0.0055), (0.0125, 0.003), (0.0125, 0), (0, 0)], "cordtrim", M.Translation(p) @ Z.rotation_difference(n).to_matrix().to_4x4(), 30, lo=8)
    # the arms: a padded roll each, its front panel corded
    kit.bind("-", 0.9, 1.05)
    elbows = lambda p, n: 0.95 * step(0.2, 0.9, n[:, 1]) * bell(p[:, 2] - 0.10, 0.17) + 0.7 * step(0.3, 0.9, n[:, 2]) * step(0.0, 0.16, p[:, 1])
    arms = []
    for k, y in enumerate((Y0 + ARM / 2, Y1 - ARM / 2)):
        high, mid = (0.48, FLOOR + 0.345) if k == 0 else (FLOOR + 0.585 - hz, (FLOOR + 0.585 + hz) / 2)
        long, lumps = FRONT - BACK - 0.05, worn_cloth(81 + k, 0.8)
        X_ = at((BACK + FRONT) / 2 - 0.015, y, mid) @ FACING
        arms.append(cushion((ARM, high, long), 0.046, "cord", X_, lambda p, n, lumps=lumps, high=high: lumps(p) + 0.005 * step(0.2, 0.9, n[:, 1]) * np.clip(1 - (p[:, 2] / 0.34) ** 2, 0, 1), 420 if k == 0 else 300, 0.0055, use=elbows))
    plain((FRONT - hx - 0.045, ARM, 0.36), ((hx + FRONT) / 2 - 0.010, Y1 - ARM / 2, FLOOR + 0.285), 0.045, 23, tris=150)
    taped(arms[1])
    with lying(1):
        belts(Skin(*sat))
    return backs


def taped(arm):
    """The rear arm split along its top: foam, tape wound over it; more tape on the plinth's front."""
    ax, ay, az = FRONT - 0.21, Y1 - ARM / 2, FLOOR + 0.585
    kit.bind("-", 0.8, 1.0)
    cushion((0.21, 0.044, 0.030), 0.014, "foam", at(ax, ay, az - 0.006), lambda p, n: 0.0035 * noise(p * 60, 3) + 0.003 * noise(p * 21, 4), 60, 0.003)
    skin, core, mark = Skin(arm), V((0, ay, az - 0.055)), len(kit.PARTS)
    for k, (dx, a) in enumerate(((-0.075, 8), (0.0, -6), (0.07, 11))):
        lean = math.tan(math.radians(a))

        def wound(u, v, dx=dx, lean=lean, k=k):
            t = math.radians(-38 + (256 - 20 * k) * u)
            d = V((0, math.cos(t), math.sin(t)))
            x = ax + dx + 0.046 * (v - 0.5) + lean * 0.05 * math.cos(t) + (0.006 * noise([(v * 5, k, 0)], 5)[0] if u in (0, 1) else 0)
            p, n = skin.drop(V((x, core.y, core.z)) + d * 0.3, -d)
            r = max((p - V((x, core.y, core.z))).length, 0.050) + 0.0016 + 0.0008 * noise([(u * 9, v * 2, k)], 9)[0]
            return V((x, core.y, core.z)) + d * r
        kit.surf(lambda u, v, f=wound: f(u, 1 - v), 44, 10, 0.001, "tape", bevel=0.0, lo=0.9)
    for y, z, a in ((MID - 0.62, FLOOR + 0.21, 4), (MID - 0.55, FLOOR + 0.18, -7)):
        box((0.0022, 0.17, 0.046), "tape", at(FRONT - 0.0235, y, z, rx=math.radians(a)), 0.0005)
    for p in kit.PARTS[mark:]:
        p.layer = 1


def belts(seat):
    """A lap belt a place, screwed to the frame behind the cushions, left lying as it fell."""
    kit.bind("-", 0.8, 0.9)
    for k in range(4):
        c = Y0 + ARM + INNER * (k + 0.5) / 4
        for sgn in (-1, 1):
            yb, x0 = c + sgn * 0.20, BACK + 0.215
            long_one = (k + (sgn > 0)) % 3 == 0                   # (thrown over the front edge by who sat there last)
            far = FRONT - x0 - 0.045 if long_one else 0.18 + 0.02 * k
            line = [V((x0 - 0.02 + (far + 0.02) * q, yb - sgn * 0.045 * q * q, 0)) for q in np.linspace(0, 1, 30)]

            def web(u, v, line=line):
                p = line[min(int(round(u * 29)), 29)]
                q = p + Y * 0.040 * (v - 0.5)
                on = max(seat.drop((q.x, p.y + w, SEAT + 0.3), (0, 0, -1))[0].z for w in (-0.018, 0, 0.018))
                return V((q.x, q.y, on + 0.0024 + 0.0012 * math.sin(u * 17 + v * 2)))
            kit.surf(web, 29, 6, 0.0018, "webbing", bevel=0.0, lo=0.7)
            a, b = web(0.9, 0.5), web(1, 0.5)
            d = (b - a).normalized()
            side = Z.cross(d).normalized()
            T = M((d, side, d.cross(side))).transposed().to_4x4()
            T.translation = b + d * 0.016 + d.cross(side) * 0.005
            if sgn > 0:
                block((0.058, 0.046, 0.013), (0, 0, 0), 0.004, "plastic", X_=T)
                block((0.018, 0.024, 0.004), (0.012, 0, 0.0065), 0.0016, "button", X_=T, lo=False)
            else:
                box((0.050, 0.030, 0.0022), "chrome", T, 0.0006)
                box((0.016, 0.046, 0.008), "plastic", T @ at(-0.016, 0, 0), 0.0016)


# --------------------------------------------------------------------------- the blanket

YARN = dict(dark=rgb(0.150, 0.130, 0.135), cream=rgb(0.800, 0.740, 0.600), rust=rgb(0.580, 0.240, 0.135), ochre=rgb(0.740, 0.510, 0.190), teal=rgb(0.180, 0.370, 0.370), rose=rgb(0.640, 0.390, 0.350), moss=rgb(0.370, 0.400, 0.220))
SQUARES = 4, 7


def blanket(backs):
    """Crocheted squares, each of rings of treble clusters in leftover yarns, joined with a dark round: over the couch's back between its first two places,
    its foot on the seat."""
    group("CabCouch")
    kit.bind("-", 1.0, 1.35)
    wide, c = 0.49, Y0 + ARM + INNER * 0.27
    skin, high = Skin(*backs), SEAT + 0.335
    nu, nv = 210, 112
    spine = BACK + 0.120
    rows = []
    for i in range(nu + 1):
        t = i / nu
        if t < 0.62:                                              # up the cushions' faces, level rays
            o, d = V((spine + 0.5, 0, SEAT + 0.035 + (high - SEAT - 0.035) * t / 0.62)), V((-1, 0, 0))
        else:                                                     # and over their top
            a = math.radians(104) * (t - 0.62) / 0.38
            d = V((-math.cos(a), 0, -math.sin(a)))
            o = V((spine, 0, high)) - d * 0.5
        row = []
        for j in range(nv + 1):
            y = c + wide * (j / nv - 0.5) + 0.016 * math.sin(t * 2.3)
            p, _ = skin.drop(o + Y * y, d, 1.2)
            row.append((min((p - (o + Y * y)).dot(d), 0.47), o + Y * y, d))      # (all from half a metre off one line: their lengths compare)
        rows.append(row)
    far = np.array([[q[0] for q in r] for r in rows])
    start, way = np.array([[q[1][:] for q in r] for r in rows]), np.array([[q[2][:] for q in r] for r in rows])
    for _ in range(260):                                          # it bridges what it lies over
        mean = far.copy()
        mean[1:-1, 1:-1] = (far[:-2, 1:-1] + far[2:, 1:-1] + far[1:-1, :-2] + far[1:-1, 2:]) / 4
        mean[1:-1, 0], mean[1:-1, -1] = (far[:-2, 0] + far[2:, 0]) / 2, (far[:-2, -1] + far[2:, -1]) / 2
        far = np.minimum(far, mean)
    t, v = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing="ij")
    hang = step(0.75, 0.0, t)
    far -= 0.0035 + hang * 0.0085 * (1 + np.sin(v * 2 * np.pi * 4.2 + 1.2 * np.sin(t * 4))) + 0.004 * (noise(np.stack([t * 5, v * 4, t * 0], -1).reshape(-1, 3), 3).reshape(t.shape) + 0.6)
    base = start + way * far[..., None]
    low = base[::15, ::14]
    # the crochet over it
    k = 3
    fine_t, fine_v = np.linspace(0, nu, nu * k + 1), np.linspace(0, nv, nv * k + 1)
    i0, j0 = np.minimum(fine_t.astype(int), nu - 1), np.minimum(fine_v.astype(int), nv - 1)
    a, b = (fine_t - i0)[:, None, None], (fine_v - j0)[None, :, None]
    P = base[i0][:, j0] * (1 - a) * (1 - b) + base[i0 + 1][:, j0] * a * (1 - b) + base[i0][:, j0 + 1] * (1 - a) * b + base[i0 + 1][:, j0 + 1] * a * b
    du, dv = np.gradient(P, axis=0), np.gradient(P, axis=1)
    n = np.cross(du, dv)
    n /= np.linalg.norm(n, axis=2)[..., None] + 1e-12
    if (n * way[i0][:, j0]).sum() > 0:
        n = -n
    U, W = np.meshgrid(fine_t / nu * SQUARES[1], fine_v / nv * SQUARES[0], indexing="ij")
    iu, iw = np.minimum(U.astype(int), SQUARES[1] - 1), np.minimum(W.astype(int), SQUARES[0] - 1)
    x, y = U - iu - 0.5, W - iw - 0.5
    d = np.maximum(np.abs(x), np.abs(y)) * 2
    d = np.where(d < 0.45, np.hypot(x, y) * 2 * 0.9 + 0.1 * d, d)      # (the middle rounds are round)
    ring = np.minimum((d * 5.2).astype(int), 5)
    f = d * 5.2 - ring
    along = np.where(np.abs(x) > np.abs(y), y, x) * 2
    turn = np.arctan2(y, x)
    stitches = np.where(ring < 2, turn / (2 * np.pi) * (4 + 6 * ring), along * (ring + 1.5))
    s_ = np.abs(stitches - np.round(stitches)) * 2               # 0 in a gap between clusters .. 1 in a cluster
    strand = 0.5 + 0.5 * np.cos(stitches * 2 * np.pi * 3)        # the three trebles of a cluster
    hump = np.clip(1 - (2 * f - 1) ** 2, 0, 1) ** 0.6
    h = hump * (0.25 + 0.75 * step(0.10, 0.45, s_)) * (0.78 + 0.22 * strand)
    h = np.where(ring == 5, 0.55 + 0.45 * np.abs(np.cos(along * 2 * np.pi * 6)), h)
    dice = np.random.default_rng(12)
    names = ["cream", "rust", "ochre", "teal", "rose", "moss"]
    picks = np.array([[dice.choice(6, 5, replace=False) for _ in range(SQUARES[0])] for _ in range(SQUARES[1])])
    palette = np.array([YARN[q] for q in names])
    colour = palette[picks[iu, iw, np.minimum(ring, 4)]]
    colour = np.where((ring == 5)[..., None], np.array(YARN["dark"]), colour)
    colour = colour * (0.45 + 0.55 * np.clip(h, 0, 1))[..., None] * (0.90 + 0.22 * strand)[..., None]
    rim = np.minimum(np.minimum(fine_t, nu - fine_t)[:, None] * 2.4, np.minimum(fine_v, nv - fine_v)[None, :] * 2.4)
    dense = P + n * (0.0016 + 0.0052 * h * np.clip(rim / 6, 0, 1))[..., None]
    part = sheet(dense, "yarn", (0.8, 0, 0.6), {"yarn": colour}, low + np.array([0.003, 0, 0.001]), 0.014)
    # the edge turned under, so that it is not a cut sheet
    for edge in (dense[0], dense[:, 0], dense[:, -1]):
        line = [V(q) for q in edge[::9]]
        wire([line], "yarn_dark", 0.0042, res=2, tol=0.004)
    return part


# --------------------------------------------------------------------------- the luggage

AXIS_X = -0.905


def round_thing(y0, y1, rad, outline, m, n=150, step_=0.0035, seed=0, tris=230, flat=0.86, rings=None):
    """Something round lying along the net: outline(t, s, y) → its radius there (t round it, s 0..1 along it), settled flat onto the cords.
    `rings`: where along it the game's mesh has its rings (else its triangles fall where they like)."""
    ny = max(8, int((y1 - y0) / step_))
    t, s_ = np.meshgrid(np.linspace(0, 2 * np.pi, n + 1)[:-1], np.linspace(0, 1, ny + 1), indexing="ij")
    r = outline(t, s_, y0 + (y1 - y0) * s_)
    x, z = r * np.cos(t), r * np.sin(t)
    low, soft_ = -rad * flat, 0.022
    under = low + (z - low) * 0.12                                # (pressed, not cut: a cut's faces lie in one another)
    q = np.clip(soft_ - np.abs(z - under), 0, None) / soft_
    z = np.maximum(z, under) + q * q * soft_ / 4
    p = np.stack([AXIS_X + x, y0 + (y1 - y0) * s_, home.NET_Z + 0.020 + rad * flat + z], -1)
    low = None if rings is None else few(p[:, [int(round((y - y0) / (y1 - y0) * ny)) for y in rings]])
    sheet(p, m, lambda c: (c - p.mean((0, 1))) * (1, 0, 1), None, low, 0.012, closed=True, tris=tris)
    return p


def few(p, out=0.0):
    """The game's points round a thing's rings (nu, nv, 3): every eleventh or so, moved out to where the round between them lies."""
    at_ = np.round(np.linspace(0, len(p), 15)[:-1]).astype(int)
    heart = p.mean(0, keepdims=True)
    way = (p - heart)[at_]
    way[..., 1] = 0
    return p[at_] + way * (0.012 + out / np.maximum(np.linalg.norm(way, axis=-1, keepdims=True), 1e-6))


def rolled(y0, y1, rad, m, strap, seed, turns=5):
    """A mat rolled up: its outer turn ends along it, the turns spiral at its ends, two straps draw it in."""
    straps = y0 + (y1 - y0) * np.array([0.24, 0.77])
    end = -0.6                                                    # where the outer turn ends, round the roll

    def outline(t, s_, y):
        q = ((t - end) / (2 * np.pi)) % 1.0
        r = rad * (0.955 + 0.075 * q)
        pts = np.stack([np.cos(t) * 2.2, np.sin(t) * 2.2, y * 9], -1).reshape(-1, 3)
        r = r + 0.0045 * noise(pts, seed).reshape(t.shape) + 0.0018 * noise(pts * 3.1, seed + 1).reshape(t.shape)
        for ys in straps:
            near = bell(y - ys, 0.016)
            r = r - 0.0125 * near + 0.0040 * bell(np.abs(y - ys) - 0.045, 0.025)
            r = r - 0.0045 * bell(y - ys, 0.055) * (1 - folds(np.stack([np.cos(t) * 5, np.sin(t) * 5, y * 5], -1).reshape(-1, 3), seed + 2).reshape(t.shape))
        return r * (1 - 0.05 * (bell(s_, 0.03) + bell(1 - s_, 0.03)))
    kit.bind("-", 0.9, 1.0)
    rings = [y0] + [ys + d for ys in straps for d in (-0.045, -0.015, 0, 0.015, 0.045)] + [y1]
    p = round_thing(y0, y1, rad, outline, m, seed=seed, rings=rings)
    for side, rim in ((0, p[:, 0]), (-1, p[:, -1])):              # the ends: a spiral of edges, some pushed out
        way = -1 if side == 0 else 1
        heart = rim.mean(0)
        k = np.linspace(1, 0.02, 64)
        t = np.linspace(0, 2 * np.pi, len(rim) + 1)[:-1]
        q = ((t - end) / (2 * np.pi)) % 1.0
        phase = k[None, :] * turns - q[:, None]
        layer = np.floor(phase)
        f = phase - layer
        out = 0.0110 * np.clip(1 - np.abs(2 * f - 1) ** 3, 0, 1) + 0.0065 * np.sin(layer * 2.7 + seed) + 0.003 * np.sin(t[:, None] * 2 + layer)
        out *= np.clip((1 - k[None, :]) * 14, 0, 1)
        grid = heart + (rim[:, None] - heart) * k[None, :, None]
        grid[..., 1] += way * out - way * 0.004 * np.clip((1 - k[None, :]) * 14, 0, 1)
        edge = few(rim[:, None])
        sheet(grid, m, (0, way, 0), None, np.concatenate([edge, np.repeat(heart[None, None], len(edge), 0) + [[[0, way * 0.005, 0]]]], 1), 0.016, closed=True)
    mark = len(kit.PARTS)
    for ys in straps:
        j = int(round((ys - y0) / (y1 - y0) * (p.shape[1] - 1)))
        loop = p[:, j]
        heart = loop.mean(0)

        out = (loop - heart) / np.linalg.norm(loop - heart, axis=-1, keepdims=True)
        band = (loop + out * 0.0024)[:, None] + np.linspace(-0.013, 0.013, 5)[None, :, None] * np.array((0, 1, 0))
        sheet(band, strap, lambda c, heart=heart: (c - heart) * (1, 0, 1), None, few(band[:, [0, -1]], 0.0045), 0.008, closed=True)
        b = V(band[int(round(0.13 * len(loop))), 2])
        d = (b - V(heart)).normalized()
        T = M.Translation(b + d * 0.003) @ Z.rotation_difference(V((d.x, 0, d.z))).to_matrix().to_4x4()
        for x in (-0.011, 0.011):
            box((0.0030, 0.034, 0.0030), "chrome", T @ at(x, 0, 0), 0.0008, lo=False)
        for y in (-0.0155, 0.0155):
            box((0.024, 0.0030, 0.0030), "chrome", T @ at(0, y, 0), 0.0008, lo=False)
        box((0.022, 0.0025, 0.0025), "chrome", T @ at(0, 0, 0.001), 0.0006, lo=False)
    for p in kit.PARTS[mark:]:
        p.layer = 1


def sack(y0, y1, rad, m, seed):
    """A sleeping bag stuffed in its nylon sack: full, drawn in with a cord at one end."""
    def outline(t, s_, y):
        round_ = np.clip(1 - np.abs(2 * s_ - 1) ** 5, 0, 1) ** 0.5
        neck = step(0.80, 1.0, s_)
        r = rad * (0.10 + 0.90 * round_) * (1 - 0.30 * neck)
        pts = np.stack([np.cos(t) * 2.5, np.sin(t) * 2.5, y * 11], -1).reshape(-1, 3)
        r = r + 0.0085 * noise(pts, seed).reshape(t.shape) - 0.0062 * (1 - folds(pts * (1.6, 1.6, 0.9), seed + 1).reshape(t.shape))
        gather = step(0.62, 0.95, s_)
        return np.maximum(r - gather * 0.010 * np.abs(np.cos(t * 9 + 0.4 * np.sin(t * 3))) * round_, 0.002)
    kit.bind("-", 1.0, 1.0)
    p = round_thing(y0, y1, rad, outline, m, 170, 0.0030, seed, 420, 0.80)
    heart = V(p[:, -1].mean(0))
    kit.bind("-", 0.8, 0.9)
    cord = [heart + V((0, 0.006, 0)), heart + V((0.02, 0.026, -0.016)), heart + V((0.035, 0.030, -0.045)), heart + V((0.030, 0.022, -0.075))]
    wire([cord, [V(q) + V((0.012, 0.004, -0.004)) for q in cord[:3]]], "webbing", 0.0030)
    block((0.017, 0.013, 0.024), heart + V((0.008, 0.014, -0.004)), 0.005, "plastic")


def holdall(y0, y1, m, seed):
    """A canvas holdall lying on its side: a zip, two handles, bound ends."""
    long, mid, z = y1 - y0, (y0 + y1) / 2, home.NET_Z + 0.020 + 0.082
    lumps = worn_cloth(seed, 1.5)
    kit.bind("-", 1.0, 1.0)

    def relief(p, n):
        ends = 0.0055 * bell(np.abs(p[:, 1]) - long / 2 + 0.030, 0.004)
        return lumps(p) * 1.3 + 0.012 * step(0.0, 0.9, n[:, 2]) * np.clip(1 - (p[:, 1] / long * 2) ** 2, 0, 1) + ends - 0.004 * bell(p[:, 0] - 0.030, 0.005) * step(0.3, 0.8, n[:, 2])
    bag = cushion((0.200, long, 0.165), 0.066, m, at(AXIS_X, mid, z), relief, 420, 0.0045, use=lambda p, n: 0.4 * np.ones(len(p)))
    skin = Skin(bag)
    line = [skin.drop((AXIS_X + 0.030, mid + long * 0.40 * q, z + 0.3), (0, 0, -1))[0] + Z * 0.0005 for q in np.linspace(-1, 1, 60)]
    wire([line], "zinc", 0.0030, lo=False)
    kit.bind("-", 0.8, 0.9)
    for dx, way in ((0.085, 1), (-0.02, -1)):
        pts = []
        for q in np.linspace(0, 1, 26):
            y = mid + long * 0.17 * math.cos(math.pi * q)
            lift = math.sin(math.pi * q)
            foot, n = skin.drop((AXIS_X + dx, y, z + 0.3), (0, 0, -1))
            pts.append(foot + V((way * 0.030 * lift, 0, 0.0025 + 0.020 * lift ** 2)))
        wire([pts], "webbing_rust", 0.0058)


def luggage():
    group("CabLuggage")
    rolled(-0.215, 0.245, 0.094, "canvas", "webbing_rust", 3, 5)
    sack(0.355, 0.760, 0.098, "nylon", 8)
    rolled(0.870, 1.290, 0.086, "wool", "webbing", 13, 4)
    holdall(1.395, 1.745, "canvas_brown", 17)


def build():
    backs = couch()
    with lying(2):
        blanket(backs)
    luggage()
