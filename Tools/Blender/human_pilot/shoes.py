"""Shoes made the way shoes are: a sole with a toe spring, an upper of stitched panels on a last, a padded collar, a tongue under laces,
their ends pushed down inside. Made for the left foot; the right is its mirror. A kind is its numbers and what differs in its
build (Shoe's methods are the low trainers')."""
import functools

import bmesh
import bpy
import numpy as np

import sew
from humanlib import sdf
from maths import step

HEEL, TOE = 0.093, -0.197


@functools.lru_cache(None)
def _smooth(xs, ys, over):
    a, b = min(xs) - 0.03, max(xs) + 0.03
    g = np.arange(a, b, 0.0005)
    v = np.interp(g, xs, ys)
    k = np.exp(-0.5 * (np.arange(-int(3 * over / 0.0005), int(3 * over / 0.0005) + 1) * 0.0005 / over) ** 2)
    r = len(k) // 2
    return g, np.convolve(np.pad(v, r, mode="edge"), k / k.sum(), "valid")


def curve(x, xs, ys, over=0.008):
    """A profile through points without their corners (a polyline's kinks show as creases across the leather)."""
    g, v = _smooth(tuple(np.asarray(xs, float).tolist()), tuple(np.asarray(ys, float).tolist()), over)
    return np.interp(x, g, v)


def ribbon(paths, width, thick, name, sides=10):
    """Flat laces along paths [(points, ways out)]: an oval section swept."""
    bm = bmesh.new()
    a = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    ca, sa = np.sign(np.cos(a)) * np.abs(np.cos(a)) ** 0.7 * width / 2, np.sign(np.sin(a)) * np.abs(np.sin(a)) ** 0.7 * thick / 2
    for pts, ups in paths:
        pts, ups = np.asarray(pts, float), np.asarray(ups, float)
        t = np.gradient(pts, axis=0)
        t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
        side = np.cross(t, ups)
        side /= np.maximum(np.linalg.norm(side, axis=1, keepdims=True), 1e-9)
        up = np.cross(side, t)
        rings = [[bm.verts.new(p + s * c + u * h) for c, h in zip(ca, sa)] for p, s, u in zip(pts, side, up)]
        for r0, r1 in zip(rings, rings[1:]):
            for k in range(sides):
                bm.faces.new((r0[k], r0[(k + 1) % sides], r1[(k + 1) % sides], r1[k]))
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


class Shoe:
    """Low leather trainers worn to rags: a rubber cup sole with a foxing line."""
    # the sole's outline: y, inner x, outer x (the foot's own, let out by the upper's thickness)
    OUTLINE = np.array(((0.0905, 0.0860, 0.1120), (0.0840, 0.0730, 0.1250), (0.0700, 0.0645, 0.1335), (0.0450, 0.0600, 0.1390), (0.0100, 0.0595, 0.1455), (-0.030, 0.0610, 0.1560),
                        (-0.070, 0.0598, 0.1665), (-0.105, 0.0580, 0.1705), (-0.135, 0.0600, 0.1675), (-0.160, 0.0660, 0.1580), (-0.178, 0.0750, 0.1460), (-0.1905, 0.0880, 0.1310)))
    SOLE = 0.025
    TY = np.array((-0.200, -0.190, -0.170, -0.140, -0.110, -0.080, -0.050, -0.020, 0.010, 0.050, 0.095))
    TH = np.array((0.046, 0.058, 0.0675, 0.0715, 0.076, 0.086, 0.102, 0.116, 0.122, 0.122, 0.118))       # the closed upper's ridge by y
    CY = np.array((-0.060, -0.035, -0.010, 0.020, 0.045, 0.070, 0.095))
    CH = np.array((0.200, 0.108, 0.086, 0.076, 0.078, 0.089, 0.096))                                      # the collar's line
    ROWS = (-0.092, -0.077, -0.062, -0.047, -0.033)
    PARTS = dict(sole=0.27, upper=0.58, tongue=0.09, sock=0.06)            # what it is made of, each part's share of the triangles
    TOP, OUTSIDE = 0.150, 0.130                                                            # how high it reaches — and up to where its outside counts under a hem

    def _outline(self):
        """The outline's signed distance on a grid (x, y), and its middle line by y."""
        if not hasattr(self, "_grid"):
            self._grid = self._drawn()
        return self._grid

    def _drawn(self):
        left = self.OUTLINE[:, (1, 0)]
        right = self.OUTLINE[::-1, :][:, (2, 0)]
        loop = np.concatenate([[(0.099, HEEL)], left, [(0.110, TOE)], right])
        n = len(loop)
        out = []
        for i in range(n):                                                    # (a closed Catmull-Rom curve)
            p0, p1, p2, p3 = (loop[(i + k) % n] for k in (-1, 0, 1, 2))
            for t in np.linspace(0, 1, 14, endpoint=False):
                out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
        c = np.array(out)
        gx, gy = np.arange(0.02, 0.21, 0.001), np.arange(-0.235, 0.135, 0.001)
        X, Y = np.meshgrid(gx, gy, indexing="ij")
        P = np.stack([X, Y], -1).reshape(-1, 2)
        d = np.full(len(P), 9.0)
        inside = np.zeros(len(P), bool)
        for a, b in zip(c, np.roll(c, -1, 0)):
            ab = b - a
            t = np.clip(((P - a) @ ab) / max(ab @ ab, 1e-12), 0, 1)
            d = np.minimum(d, np.linalg.norm(P - a - t[:, None] * ab, axis=1))
            cross = (a[1] > P[:, 1]) != (b[1] > P[:, 1])
            with np.errstate(divide="ignore", invalid="ignore"):
                inside ^= cross & (P[:, 0] < (b[0] - a[0]) * (P[:, 1] - a[1]) / (b[1] - a[1]) + a[0])
        return np.where(inside, -d, d).reshape(X.shape), gx[0], gy[0]

    def flat(self, p):
        """The distance from the outline, seen from above."""
        a, x0, y0 = self._outline()
        x = np.clip((p[..., 0] - x0) / 0.001, 0, a.shape[0] - 1.001)
        y = np.clip((p[..., 1] - y0) / 0.001, 0, a.shape[1] - 1.001)
        i, j = x.astype(int), y.astype(int)
        u, v = x - i, y - j
        return (a[i, j] * (1 - u) + a[i + 1, j] * u) * (1 - v) + (a[i, j + 1] * (1 - u) + a[i + 1, j + 1] * u) * v

    def middle(self, y):
        m = (self.OUTLINE[:, 1] + self.OUTLINE[:, 2]) / 2
        return curve(-y, -self.OUTLINE[:, 0], m, 0.014)

    def spring(self, y):
        """How far the sole rises off the floor: under the toes, a touch at the heel."""
        return 0.016 * step(-y, 0.105, 0.215) ** 1.5 + 0.004 * step(y, 0.06, 0.10)

    def sole(self, p, tread=True):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        up = z - self.spring(y)
        d = self.flat(p) - 0.0045 + 0.0016 * (1 - step(up, 0.0, 0.006))
        d = d - 0.0014 * step(up, 0.0055, 0.0062) * (1 - step(up, 0.0205, 0.0212))                  # the foxing tape, proud of the cup
        d = d + 0.0009 * sdf.gauss(up - 0.0168, 0.0007)                                               # … a line pressed into it
        toe = step(-y, 0.150, 0.158)
        d = d - 0.0011 * toe * step(up, 0.006, 0.0066) * (1 - step(up, 0.0162, 0.0168))               # the bumper at the toe
        d = sdf.smax(d, up - self.SOLE - 0.004 * step(-y, 0.15, 0.20), 0.003)
        d = sdf.smax(d, -up, 0.003)
        if not tread:
            return d
        # the tread: grooves across, seen from behind when the heel lifts
        tread = np.abs(((y * 1.0 + 0.25 * np.abs(x - 0.105)) % 0.011) - 0.0055) - 0.0016
        return sdf.smax(d, -np.maximum(tread, up - 0.0035), 0.0008)

    def closed(self, p, grow=0.0):
        """The upper as a closed last."""
        y, z = p[..., 1], p[..., 2]
        base = self.SOLE - 0.008 + self.spring(y)
        h = curve(y, self.TY, self.TH) + self.spring(y) * 0.4 - base + grow
        t = np.clip((z - base) / np.maximum(h, 1e-3), 0, 1.4)
        # the sides lean in with the height, the heel stands nearly straight, the instep is a ridge over the middle
        n = curve(y, (-0.20, -0.12, -0.04, 0.03, 0.09), (2.5, 2.2, 2.0, 2.4, 3.2))
        lean = curve(y, (-0.20, -0.14, -0.04, 0.04, 0.09), (0.024, 0.040, 0.046, 0.026, 0.018))
        d = self.flat(p) + 0.002 - grow + lean * t ** n
        m = np.abs(p[..., 0] - self.middle(y))
        top = (z - base - h) + 0.5 * m ** 2 / 0.040
        d = sdf.smax(d, top * 0.9, 0.016)
        return sdf.smax(d, base - 0.004 - z, 0.002)

    def collar(self, p):
        return p[..., 2] - curve(p[..., 1], self.CY, self.CH, 0.006)

    def throat(self, p):
        """< 0 in the opening between the eyelet stays."""
        y = p[..., 1]
        m = np.abs(p[..., 0] - self.middle(y))
        half = curve(y, (-0.105, -0.095, -0.03, 0.0), (0.0, 0.0085, 0.0175, 0.022), 0.004)
        return np.where((y > -0.104) & (y < 0.025), m - half, 0.03)

    def panels(self, p):
        """What is laid over the vamp: how far inside the nearest panel a point is, by panel (metres, < 0 outside)."""
        y, z = p[..., 1], p[..., 2]
        m = np.abs(p[..., 0] - self.middle(y))
        t = self.throat(p)
        stay = np.where(y > -0.108, 0.0165 - t, -0.02) - 0.02 * step(-y, 0.10, 0.108)
        foxing = np.minimum(0.062 + 0.35 * np.clip(-y - 0.13, 0, 1) - z, -0.128 - y + 0.10 * np.clip(m - 0.01, 0, 1))          # the toe's mudguard
        heel = np.minimum(y - 0.040 - 0.20 * (0.08 - z), 0.104 - z)
        side = 0.0075 - np.abs((z - 0.052) - 0.55 * (y + 0.02) - 6.0 * (y + 0.03) ** 2)                            # a stripe swept back from the stays to the heel
        side = np.minimum(np.minimum(side, 0.035 - y), y + 0.062)
        return stay, foxing, heel, side

    def upper(self, p, fine=True):
        """`fine`: with the creases and the panels' edges (the game's mesh is thinned from the plain shell, a little thicker)."""
        y = p[..., 1]
        c = self.collar(p)
        d = self.closed(p)
        pad = 0.0042 * sdf.gauss(c + 0.013, 0.010) * step(y, -0.03, 0.0)                              # the padded collar
        lift = np.zeros(p.shape[:-1])
        for i, a in enumerate(self.panels(p)):
            lift = np.maximum(lift, (0.0013 + 0.0003 * i) * np.clip(a / 0.0007 + 0.5, 0, 1))
        m = np.abs(p[..., 0] - self.middle(y))
        # a foot has bent it for a year: creases across the vamp behind the toes, the leather bulging between them
        bent = np.zeros(p.shape[:-1])
        for k, (at, deep) in enumerate(((-0.134, 0.0011), (-0.125, 0.0019), (-0.115, 0.0016), (-0.107, 0.0009))):
            bend = at + 0.16 * m * (1 if k % 2 else -0.4) + 0.002 * np.sin(p[..., 0] * 110 + k * 2)
            bent = bent + deep * (sdf.gauss(y - bend, 0.0019) - 0.6 * sdf.gauss(y - bend - 0.005, 0.003)) * step(p[..., 2], 0.034, 0.056)
        if not fine:
            lift, bent = lift * 0 + 0.0008, bent * 0.35
        d = d - pad - lift + bent
        inner = self.closed(p) + np.where(y > -0.03, 0.0035 + pad, 0.0034) + bent + 0.6 * np.abs(bent) + (0.0 if fine else 0.0022)
        d = sdf.smax(d, -inner, 0.0008)
        d = sdf.smax(d, c, 0.003)
        return sdf.smax(d, -self.throat(p), 0.0012)

    def tongue(self, p):
        y, z = p[..., 1], p[..., 2]
        m = p[..., 0] - self.middle(y)
        s = self.closed(p) + 0.0052
        slab = np.abs(s) - 0.0030 - 0.0012 * step(y, -0.03, 0.0)
        d = sdf.smax(slab, np.abs(m) - 0.0245 + 0.0065 * step(y, -0.050, -0.015), 0.003)      # (narrower where the shoe opens: its corners stay in)
        d = sdf.smax(d, -0.112 - y, 0.002)
        d = sdf.smax(d, y - 0.004 - 0.12 * (z - 0.11), 0.003)
        return sdf.smax(d, z - 0.128 + 9.0 * m ** 2 + 0.30 * np.clip(y + 0.005, 0, 1), 0.003)

    def lining(self, p):
        """A dark sock's stump: what one sees looking down into the shoe."""
        d = sdf.smax(self.closed(p) + 0.0062, p[..., 2] - 0.150, 0.004)
        leg = sdf.cone(p, (0.099, 0.022, 0.085), (0.100, 0.022, 0.17), 0.029, 0.036)
        return sdf.smax(sdf.smin(d, leg, 0.02), p[..., 2] - 0.160, 0.003)

    def surface(self, x, y, out=0.0):
        """The upper's own point over (x, y), going up from inside, and the way out of it there."""
        z = np.linspace(0.03, 0.16, 520)
        p = np.stack([np.full(520, x), np.full(520, y), z], 1)
        d = self.closed(p)
        i = np.nonzero((d[:-1] < 0) & (d[1:] >= 0))[0]
        q = p[i[-1]] if len(i) else p[-1]
        e = np.eye(3) * 0.002
        g = np.array([self.closed(q[None] + k)[0] - self.closed(q[None] - k)[0] for k in e])
        g /= np.linalg.norm(g)
        return q + g * out, g

    def eyelets(self):
        out = []
        for y in self.ROWS:
            half = float(np.interp(y, (-0.105, -0.095, -0.03, 0.0), (0.0, 0.0085, 0.0175, 0.022))) + 0.0075
            out.append([self.surface(self.middle(np.array(y)) + s * half, y, 0.0022) for s in (-1, 1)])
        return out

    def paths(self):
        """The laces' ways: [(points, ways out)]."""
        e = self.eyelets()
        paths = []

        def over(a, b, na, nb, lift, n=16):
            t = np.linspace(0, 1, n)[:, None]
            p = a * (1 - t) + b * t
            up = na * (1 - t) + nb * t
            up /= np.linalg.norm(up, axis=1, keepdims=True)
            arch = np.clip(np.sin(t * np.pi), 0, 1) ** 0.5
            q = p.copy()
            for i in range(n):
                base, g = self.surface(p[i, 0], p[i, 1], 0.0)
                q[i] = base + g * (0.0022 + lift * float(arch[i, 0]))
                up[i] = g
            q[0] = a - na * 0.003
            q[-1] = b - nb * 0.003
            return q, up
        for i, ((l, nl), (r, nr)) in enumerate(e):                              # a bar across, and the crossing ones to the next row
            if i == 0:
                paths.append(over(l, r, nl, nr, 0.0006))
        for i in range(len(e) - 1):
            (l0, nl0), (r0, nr0) = e[i]
            (l1, nl1), (r1, nr1) = e[i + 1]
            paths.append(over(l0, r1, nl0, nr1, 0.0008))
            paths.append(over(r0, l1, nr0, nl1, 0.0030))
        # no bow, no loose ends: a bar over the top row, the rest pushed down into the shoe
        (l, nl), (r, nr) = e[-1]
        paths.append(over(l, r, nl, nr, 0.0030))
        return paths

    def laces(self, light=False):
        """The flat laces; `light`: the game mesh's, along the same paths."""
        paths = self.paths()
        if light:
            keep = lambda n: np.unique(np.round(np.linspace(0, n - 1, 5 if n < 20 else 4 + n // 7)).astype(int))
            paths = [(np.asarray(p)[keep(len(p))], np.asarray(u)[keep(len(p))]) for p, u in paths]
            o = ribbon(paths, 0.0058, 0.0022, "laces_lo", sides=4)
        else:
            o = ribbon(paths, 0.0062, 0.0021, "laces")
        n = 4 if light else 10
        sew.keep(o, "cut", [(i, 2 * np.pi * k / n, j) for j, (p, _) in enumerate(paths) for i in range(len(p)) for k in range(n)])
        return o

    def make(self, cell=0.0014, log=print):
        """The left shoe's dense parts."""
        lo, hi = (0.045, -0.215, -0.004), (0.190, 0.110, self.TOP)
        out = {}
        for name in self.PARTS:
            f, top = dict(sole=(self.sole, 0.055), sock=(self.lining, self.TOP + 0.02)).get(name) or (getattr(self, name), self.TOP)
            out[name] = sdf.mesh(name, f, lo, (hi[0], hi[1], top), cell if name != "sock" else cell * 2)
            sew.keep(out[name], "cut", sdf.points_of(out[name]))
            log(name, len(out[name].data.vertices))
        return out

    def plain(self, cell=0.0022):
        """The sole and the upper without their small relief: what the game's mesh is thinned from."""
        lo, hi = (0.045, -0.215, -0.004), (0.190, 0.110, self.TOP)
        return {"sole": sdf.mesh("sole_plain", lambda p: self.sole(p, tread=False), lo, (hi[0], hi[1], 0.055), cell),
                "upper": sdf.mesh("upper_plain", lambda p: self.upper(p, fine=False), lo, hi, cell)}

    def vamp(self, p):
        """What of the upper's outside is a piece of its own (a moccasin's top)."""
        return np.zeros(len(p), bool)

    def solid(self, p):
        """The whole shoe as one solid (either foot): what the trousers' hems lie on."""
        q = np.array(p, float)
        q[..., 0] = np.abs(q[..., 0])
        y = q[..., 1]
        tied = 0.0040 * step(0.046 - np.abs(q[..., 0] - self.middle(y)), 0.0, 0.016) * step(-y, -0.03, 0.0)                # (the laces under the hem)
        return np.minimum(np.minimum(self.sole(q), sdf.smax(self.closed(q, 0.004) - tied, q[..., 2] - self.OUTSIDE, 0.004)), self.lining(q))


class Canvas(Shoe):
    """Red canvas plimsolls: a flat rubber sole with a tape round it, a rubber toe cap, a row of metal eyelets."""
    SOLE = 0.026
    TH = np.array((0.044, 0.055, 0.063, 0.068, 0.074, 0.084, 0.100, 0.113, 0.119, 0.119, 0.115))
    CH = np.array((0.200, 0.106, 0.083, 0.072, 0.073, 0.082, 0.088))
    ROWS = (-0.098, -0.085, -0.072, -0.059, -0.046, -0.033)

    def spring(self, y):
        return 0.010 * step(-y, 0.115, 0.215) ** 1.5 + 0.002 * step(y, 0.06, 0.10)

    def sole(self, p, tread=True):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        up = z - self.spring(y)
        d = self.flat(p) - 0.0042 + 0.0010 * (1 - step(up, 0.0, 0.005))
        d = d - 0.0011 * step(up, 0.0035, 0.0041) * (1 - step(up, 0.0245, 0.0251))                          # the tape round it
        d = d + 0.0007 * sdf.gauss(up - 0.0225, 0.0006)
        toe = step(-y, 0.140, 0.150)
        d = d - 0.0010 * toe * step(up, 0.004, 0.0046) * (1 - step(up, 0.0190, 0.0196)) * (1 + 0.35 * (np.abs(((x + y) % 0.0042) - 0.0021) < 0.0012) * tread)
        d = sdf.smax(d, up - self.SOLE - 0.003 * step(-y, 0.15, 0.20), 0.002)
        d = sdf.smax(d, -up, 0.002)
        if not tread:
            return d
        dots_ = np.hypot((x % 0.009) - 0.0045, (y % 0.009) - 0.0045) - 0.0032
        return sdf.smax(d, -np.maximum(-dots_, up - 0.0022), 0.0006)

    def panels(self, p):
        y, z = p[..., 1], p[..., 2]
        t = self.throat(p)
        stay = np.where(y > -0.112, 0.0150 - t, -0.02) - 0.02 * step(-y, 0.106, 0.112)
        cap = -0.147 - y + 0.9 * np.clip(np.abs(p[..., 0] - self.middle(y)) - 0.012, 0, 1) ** 1.2 * 0.25                          # the rubber toe
        heel = np.minimum(y - 0.074, 0.2 - z)
        lip = 0.0045 + self.collar(p)
        return stay, cap, heel, lip


class Boot(Shoe):
    """Work boots laced over the ankle: a lugged sole with a heel, a capped toe, a padded collar, hooks at the top."""
    SOLE = 0.034
    TH = np.array((0.060, 0.072, 0.081, 0.0835, 0.086, 0.096, 0.112, 0.126, 0.132, 0.132, 0.128))
    TOP = 0.185
    PARTS = dict(sole=0.30, upper=0.58, tongue=0.08, sock=0.04)
    AXIS = np.array((0.100, 0.020, 0.060))                                # what the laces' rows are measured round, by angle: 0 ahead, 90° up
    ROWS = (22.0, 32.0, 42.0, 51.0, 58.0, 64.0, 69.0)
    GAP = ((0.014, 0.019, 0.032, 0.070, 0.090), (0.0, 0.0090, 0.0150, 0.0185, 0.0200))        # the opening's half width by that angle, thousandths
    RIM = 0.166
    OUTSIDE = 0.168

    def spring(self, y):
        return 0.015 * step(-y, 0.105, 0.215) ** 1.5 + 0.003 * step(y, 0.07, 0.10)

    def sole(self, p, tread=True):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        up = z - self.spring(y)
        d = self.flat(p) - 0.0065 + 0.0022 * (1 - step(up, 0.0, 0.008))
        d = d - 0.0016 * step(up, 0.0265, 0.0273)                                                              # the welt
        d = d + 0.0010 * sdf.gauss(up - 0.0262, 0.0008)
        d = sdf.smax(d, up - self.SOLE + 0.002, 0.002)
        d = sdf.smax(d, -up, 0.002)
        arch = np.maximum(np.maximum(-0.034 - y, y - 0.036 - 0.25 * up), up - 0.0125 - 0.10 * np.clip(y + 0.03, 0, 1))          # the hollow before the heel
        d = sdf.smax(d, -arch, 0.003)
        if not tread:
            return d
        lug = np.abs(((y + 0.35 * np.abs(x - 0.105)) % 0.0165) - 0.00825) - 0.0030
        return sdf.smax(d, -np.maximum(np.maximum(lug, up - 0.0095), 0.020 - np.abs(x - self.middle(y))), 0.0010)

    def shaft(self, p):
        q = p * np.array((1 / 0.88, 1, 1))
        return sdf.cone(q, (0.1 / 0.88, 0.022, 0.060), (0.1 / 0.88, 0.027, 0.215), 0.0465, 0.0475)

    def closed(self, p, grow=0.0):
        low = super().closed(p, grow)
        base = self.SOLE - 0.012 - p[..., 2]
        return sdf.smin(low, sdf.smax(self.shaft(p) - grow, base, 0.004), 0.022)

    def collar(self, p):
        return p[..., 2] - self.RIM - 0.006 * np.clip(-(p[..., 1] - 0.02) / 0.05, -1, 1)

    def turn(self, p):
        return np.degrees(np.arctan2(p[..., 2] - self.AXIS[2], -(p[..., 1] - self.AXIS[1])))

    def throat(self, p):
        a = self.turn(p)
        m = np.abs(p[..., 0] - self.middle(p[..., 1]))
        half = curve(a / 1000, self.GAP[0], self.GAP[1], 0.002)
        return np.where((a > 14.5) & (a < 89.5) & (p[..., 1] < 0.0), m - half, 0.03)

    def panels(self, p):
        y, z = p[..., 1], p[..., 2]
        a, t = self.turn(p), self.throat(p)
        stay = np.where((a > 9) & (y < 0.02), 0.0175 - t, -0.02) - 0.02 * step(-a, -15, -10)
        cap = -0.128 - y + 0.4 * np.clip(np.abs(p[..., 0] - self.middle(y)) - 0.016, 0, 1)
        heel = np.minimum(y - 0.036 - 0.35 * np.clip(z - 0.05, 0, 1), 0.098 - z)
        back = np.minimum(0.011 - np.abs(p[..., 0] - self.middle(y)), y - 0.045)
        return stay, cap, heel, back

    def upper(self, p, fine=True):
        y, z = p[..., 1], p[..., 2]
        c = self.collar(p)
        d = self.closed(p)
        pad = 0.0045 * (sdf.gauss(c + 0.009, 0.0065) + 0.9 * sdf.gauss(c + 0.026, 0.0065)) * step(y, -0.035, -0.010)       # the collar's two padded rolls
        lift = np.zeros(p.shape[:-1])
        for i, a in enumerate(self.panels(p)):
            lift = np.maximum(lift, (0.0016 + 0.0003 * i) * np.clip(a / 0.0008 + 0.5, 0, 1))
        m = np.abs(p[..., 0] - self.middle(y))
        bent = np.zeros(p.shape[:-1])
        for k, (at, deep) in enumerate(((-0.118, 0.0016), (-0.106, 0.0022), (-0.094, 0.0014))):                          # creased across the vamp …
            bend = at + 0.18 * m * (1 if k % 2 else -0.4) + 0.002 * np.sin(p[..., 0] * 110 + k * 2)
            bent = bent + deep * (sdf.gauss(y - bend, 0.0022) - 0.6 * sdf.gauss(y - bend - 0.006, 0.0035)) * step(z, 0.040, 0.062)
        for k, (at, deep) in enumerate(((0.100, 0.0018), (0.113, 0.0024), (0.127, 0.0015))):                             # … and round the ankle
            bend = at + 0.10 * (y - 0.02) * (1 if k % 2 else -1) + 0.002 * np.sin(y * 90 + k * 2 + 30 * p[..., 0])
            bent = bent + deep * (sdf.gauss(z - bend, 0.0028) - 0.6 * sdf.gauss(z - bend - 0.007, 0.004)) * step(m, 0.018, 0.030) * step(y, -0.045, -0.015)
        if not fine:
            lift, bent = lift * 0 + 0.0010, bent * 0.6
        d = d - pad - lift + bent
        inner = self.closed(p) + 0.0038 + pad * step(y, -0.05, -0.02) + bent + 0.8 * np.abs(bent) + (0.0 if fine else 0.0022)
        d = sdf.smax(d, -inner, 0.0008)
        d = sdf.smax(d, c, 0.003)
        return sdf.smax(d, -self.throat(p), 0.0012)

    def tongue(self, p):
        y, z = p[..., 1], p[..., 2]
        a = self.turn(p)
        m = p[..., 0] - self.middle(y)
        d = sdf.smax(np.abs(self.closed(p) + 0.0050) - 0.0028, np.abs(m) - 0.0250, 0.003)
        d = sdf.smax(d, y + 0.002, 0.003)
        d = sdf.smax(d, (10.0 - a) * 0.002, 0.002)
        return sdf.smax(d, z - self.RIM - 0.016 + 9.0 * m ** 2, 0.003)

    def lining(self, p):
        return sdf.smax(self.closed(p) + 0.0068, p[..., 2] - self.RIM - 0.004, 0.004)

    def ray(self, off, turn, out=0.0):
        """The upper's own point `turn` degrees round the axis, `off` metres beside the middle, and the way out of it there."""
        t = np.radians(turn)
        way = np.array((0.0, -np.cos(t), np.sin(t)))
        r = np.linspace(0.02, 0.16, 560)
        p = self.AXIS + way * r[:, None]
        p[:, 0] = self.middle(p[:, 1]) + off
        d = self.closed(p)
        i = np.nonzero((d[:-1] < 0) & (d[1:] >= 0))[0]
        q = p[i[0]] if len(i) else p[-1]
        g = np.array([self.closed(q[None] + k)[0] - self.closed(q[None] - k)[0] for k in np.eye(3) * 0.002])
        g /= np.linalg.norm(g)
        return q + g * out, g

    def half(self, turn):
        return float(curve(np.array(turn / 1000), self.GAP[0], self.GAP[1], 0.002)) + 0.0085

    def eyelets(self):
        return [[self.ray(s * self.half(t), t, 0.0026) for s in (-1, 1)] for t in self.ROWS]

    def lace(self, a, b, lift, n=16):
        """A lace from (side, row's angle) to another over the tongue."""
        pts, ups = [], []
        for i, t in enumerate(np.linspace(0, 1, n)):
            off = a[0] * self.half(a[1]) * (1 - t) + b[0] * self.half(b[1]) * t
            p, g = self.ray(off, a[1] * (1 - t) + b[1] * t)
            pts.append(p + g * (0.0026 + lift * max(np.sin(t * np.pi), 0) ** 0.5 - 0.0050 * (i in (0, n - 1))))
            ups.append(g)
        return np.array(pts), np.array(ups)

    def paths(self):
        rows = self.ROWS
        out = [self.lace((-1, rows[0]), (1, rows[0]), 0.0004)]
        for a, b in zip(rows, rows[1:]):
            out += [self.lace((-1, a), (1, b), 0.0008), self.lace((1, a), (-1, b), 0.0030)]
        return out + [self.lace((-1, rows[-1]), (1, rows[-1]), 0.0036)]


class Loafer(Shoe):
    """City loafers walked to death: a thin leather sole on a heel, a moccasin seam round the vamp, a strap over it, a sock above."""
    SOLE = 0.024
    TH = np.array((0.040, 0.049, 0.056, 0.060, 0.066, 0.076, 0.090, 0.104, 0.112, 0.114, 0.110))
    CY = np.array((-0.092, -0.074, -0.058, -0.030, 0.010, 0.050, 0.075, 0.095))
    CH = np.array((0.200, 0.110, 0.083, 0.068, 0.062, 0.066, 0.074, 0.079))
    PARTS = dict(sole=0.24, upper=0.52, strap=0.12, sock=0.12)

    def spring(self, y):
        return 0.013 * step(-y, 0.105, 0.215) ** 1.5 + 0.002 * step(y, 0.07, 0.10)

    def sole(self, p, tread=True):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        up = z - self.spring(y)
        d = self.flat(p) - 0.0032 + 0.0012 * (1 - step(up, 0.012, 0.0165))
        d = d - 0.0012 * step(up, 0.0172, 0.0178)
        d = sdf.smax(d, up - self.SOLE + 0.002, 0.0015)
        d = sdf.smax(d, -up, 0.0015)
        # thin under the ball of the foot, hollow under the arch, a stacked heel behind
        hollow = np.maximum(up - 0.0095 - 0.0045 * step(y, -0.055, -0.005), y - 0.034 - 0.15 * up)
        return sdf.smax(d, -hollow, 0.002)

    def upper(self, p, fine=True):
        y, z = p[..., 1], p[..., 2]
        c = self.collar(p)
        d = self.closed(p)
        ridge = self.flat(p) + 0.0205                                                                            # the moccasin seam
        ridge = np.where((y < -0.040) & (z > 0.040), ridge, 0.03)
        seam = 0.0016 * sdf.gauss(ridge, 0.0014) * (1 + (0.35 * np.sin((p[..., 0] * 1.0 + y) * 1500) if fine else 0))
        m = np.abs(p[..., 0] - self.middle(y))
        bent = np.zeros(p.shape[:-1])
        for k, (at, deep) in enumerate(((-0.128, 0.0010), (-0.119, 0.0016), (-0.110, 0.0011))):
            bend = at + 0.16 * m * (1 if k % 2 else -0.4) + 0.002 * np.sin(p[..., 0] * 110 + k * 2)
            bent = bent + deep * (sdf.gauss(y - bend, 0.0018) - 0.6 * sdf.gauss(y - bend - 0.005, 0.003)) * step(z, 0.030, 0.050)
        lip = 0.0008 * step(c, -0.0050, -0.0042)
        if not fine:
            seam, bent, lip = seam * 0.6, bent * 0.4, 0.0005
        d = d - seam + bent - lip
        inner = self.closed(p) + 0.0032 + bent + 0.8 * np.abs(bent) + (0.0 if fine else 0.0020)
        d = sdf.smax(d, -inner, 0.0007)
        return sdf.smax(d, c, 0.0016)

    def vamp(self, p):
        return (self.flat(p) + 0.0205 < 0) & (p[..., 1] < -0.040) & (p[..., 2] > 0.036)

    def strap(self, p):
        """The band sewn over the vamp, its slot in the middle."""
        y, z = p[..., 1], p[..., 2]
        m = p[..., 0] - self.middle(y)
        d = np.abs(self.closed(p) - 0.0018) - 0.0015
        d = sdf.smax(d, np.abs(y + 0.080 - 0.05 * np.abs(m)) - 0.0115 - 0.003 * step(np.abs(m), 0.02, 0.05), 0.001)
        d = sdf.smax(d, 0.036 - z, 0.001)
        slot = np.maximum(np.abs(m) - 0.0100 - 0.4 * (y + 0.080), np.abs(y + 0.080) - 0.0028)
        return sdf.smax(d, -slot, 0.0008)

    def lining(self, p):
        """His sock on the foot, in the shoe and out of it."""
        foot = self.closed(p) + 0.0050
        leg = sdf.cone(p, (0.099, 0.024, 0.060), (0.100, 0.022, 0.19), 0.033, 0.037)
        instep = sdf.cone(p, (0.100, 0.006, 0.068), (0.103, -0.080, 0.040), 0.033, 0.024)
        d = sdf.smin(sdf.smin(sdf.smax(foot, p[..., 2] - 0.070, 0.01), leg, 0.02), instep, 0.02)
        d = np.maximum(d, self.closed(p) + 0.0048 - 0.2 * step(self.collar(p), -0.002, 0.030))               # (below the shoe's edge it stays inside)
        return sdf.smax(sdf.smax(d, p[..., 2] - 0.168, 0.003), 0.030 - p[..., 2], 0.002)

    def laces(self, light=False):
        return None


KINDS = dict(sneakers=Shoe, red_sneakers=Canvas, boots=Boot, flats=Loafer)


def widest(p):
    """What the trousers' hems lie on: the fullest low shoe and the boot at once (any trousers go with any shoes)."""
    return np.minimum.reduce([k().solid(p) for k in (Shoe, Boot)])
