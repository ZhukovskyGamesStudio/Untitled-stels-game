"""The spider's web and cocoon, of a tailor's string and red wool: blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/spiders/web.py -- <root> [look <dir>]

    writes  <root>/Models/Robots/Spider/thread_web.fbx: Web0..2, sheets that stand across a room from the wall at their beginning to a
            free edge, Web3 for a wall's face, Web4 for under the ceiling; thread_cocoon.fbx: Shell and Cords; and their small maps,
            <root>/Textures/Spider/{thread,wound}_{base,normal,mask}.png, which repeat along the thread
    look    pictures of them with those maps

A web is the unit square the game stretches over its sheet (SpiderWebs.Pose): Unity's +z along it is Blender's -y, 0..-1, its up is z,
0..1, and x is as it is, metres. It is woven in metres on a sheet of the usual size (SIZE_OF) and then pressed into the square, so that
its string is round again on such a sheet. The threads are geometry: a picture of thin threads turns to milk at a distance."""
import math
import os
import random
import sys
from math import cos, pi, radians, sin

import bpy
import numpy as np
from mathutils import Matrix as M, Vector as V

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import rigid  # noqa: E402
from nurses.stuff import prof  # noqa: E402

BIG, WALL, CEILING = (4.2, 2.8), (1.25, 1.2), (1.25, .9)            # a sheet's usual length and height
STRING, WOOL = .0030, .0036                                         # their radii
SIDES = 4
STRIP = {"string": 0, "wool": 1, "small": 2, "steel": 3}            # the map's four columns
SMALL = {"ivory": .1, "blue": .3, "red": .5, "black": .7, "rust": .9}       # and the third one's rows
METRE = 5                                                           # the map repeats this many times along a metre of thread


# --------------------------------------------------------------------------- the maps

def save(path, a, alpha=False):
    h, w = a.shape[:2]
    out = np.ones((h, w, 4), np.float32)
    out[..., :a.shape[2]] = a
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=alpha)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    img.pixels.foreach_set(out.ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()


def normals(height, steep):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * steep
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * steep
    n = np.stack([-dx, -dy, np.ones_like(dx)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5


def noise(rng, h, w, cells):
    """Soft noise 0..1 that repeats at the edges."""
    out = np.zeros((h, w))
    for c, k in cells:
        g = rng.random((c, c))
        y, x = np.meshgrid(np.arange(h) / h * c, np.arange(w) / w * c, indexing="ij")
        i, j = y.astype(int), x.astype(int)
        fy, fx = (3 * t ** 2 - 2 * t ** 3 for t in (y - i, x - j))
        at = lambda a, b: g[a % c, b % c]
        out += k * ((at(i, j) * (1 - fx) + at(i, j + 1) * fx) * (1 - fy) + (at(i + 1, j) * (1 - fx) + at(i + 1, j + 1) * fx) * fy)
    return out / sum(k for _, k in cells)


def thread_maps(folder):
    """Four columns: string, wool (both twisted, round the thread across and along it up), small things' plain colours, steel."""
    n, w = 512, 128
    rng = np.random.default_rng(7)
    y, x = np.meshgrid(np.arange(n) / n, np.arange(w) / w, indexing="ij")
    base, height, rough, metal, ao = np.zeros((n, 4 * w, 3)), np.zeros((n, 4 * w)), np.ones((n, 4 * w)) * .95, np.zeros((n, 4 * w)), np.ones((n, 4 * w))
    for col, plies, turns, light, dark in ((0, 3, 9, (.60, .575, .52), (.30, .28, .24)), (1, 2, 6, (.60, .055, .050), (.26, .014, .014))):
        p = (x * plies + y * turns * plies) % 1                      # across one ply
        up = np.sqrt(np.maximum(0, 1 - (2 * p - 1) ** 2))
        hair = np.sin(2 * pi * (p * 5 - y * 40)) * .5 + .5           # its fibres run the other way
        dirt = noise(rng, n, w, ((4, 1), (11, .6), (37, .4)))
        k = np.clip(up * .75 + hair * .15 + dirt * .35 - .12, 0, 1)[..., None]
        s = slice(col * w, (col + 1) * w)
        base[:, s] = np.array(dark) * (1 - k) + np.array(light) * k
        height[:, s] = up + hair * .12
        ao[:, s] = .45 + .55 * up
    s = slice(2 * w, 3 * w)
    band = (y * 5).astype(int)
    for i, c in enumerate(((.62, .57, .46), (.08, .17, .33), (.42, .03, .035), (.035, .034, .036), (.27, .135, .075))):
        base[:, s][band == i] = c
    base[:, s] *= (.78 + .3 * noise(rng, n, w, ((8, 1), (31, 1))))[..., None]
    rough[:, s] = np.where(band == 4, .8, .35)
    s = slice(3 * w, 4 * w)
    base[:, s] = (.66 * (.85 + .2 * noise(rng, n, w, ((5, 1), (40, .6)))))[..., None]
    metal[:, s], rough[:, s] = .95, .28
    write(folder, "thread", base, normals(height, 1.6), metal, ao, rough)


def wound_maps(folder):
    """String wound round and round something, crossing itself, layer over layer; repeats both ways."""
    n = 512
    rng = np.random.default_rng(12)
    y, x = np.meshgrid(np.arange(n) / n, np.arange(n) / n, indexing="ij")
    height, tone, red = np.zeros((n, n)), np.full((n, n), .25), np.zeros((n, n))
    half = 1 / 80
    ways = ((0, 1), (1, 3), (-1, 3), (1, 4), (-1, 5), (1, 2), (-1, 2))
    for layer in range(170):
        a, b = ways[rng.integers(len(ways))]
        wave = .010 * np.sin(2 * pi * (x + rng.random()))
        d = np.abs((a * x + b * y + wave * b + rng.random()) % 1 - .5) / math.hypot(a, b)      # how far from the thread's line
        on = d < half
        up = np.sqrt(np.maximum(0, 1 - (d / half) ** 2))
        z = layer * .022 + up
        over = on & (z > height)
        twist = .5 + .5 * np.sin(2 * pi * ((b * x - a * y) * 26 / math.hypot(a, b) + d / half * .35))
        height = np.where(over, z, height)
        tone = np.where(over, (.55 + .3 * rng.random()) * (.45 + .55 * up) * (.80 + .2 * twist), tone)
        red = np.where(over, float(rng.random() < .055), red)
    low = height
    for r in (2, 5, 11):                                            # how deep a place lies under what is round it
        low = np.maximum(low, np.maximum.reduce([np.roll(height, (dy, dx), (0, 1)) for dy, dx in ((r, 0), (-r, 0), (0, r), (0, -r), (r, r), (-r, -r), (r, -r), (-r, r))]) - r * .05)
    ao = np.clip(1.05 - (low - height) * .33, .2, 1)
    dirt = .72 + .42 * noise(rng, n, n, ((3, 1), (9, .7), (40, .3)))
    k = (tone * dirt * (.5 + .5 * ao))[..., None]
    base = np.where(red[..., None] > .5, np.array((.80, .075, .065)), np.array((.86, .82, .73))) * k
    write(folder, "wound", base, normals(np.minimum(height, height), 1.1), np.zeros((n, n)), ao, np.full((n, n), .95))


def write(folder, name, base, normal, metal, ao, rough):
    os.makedirs(folder, exist_ok=True)
    save(os.path.join(folder, name + "_base.png"), np.clip(base, 0, 1))
    save(os.path.join(folder, name + "_normal.png"), normal)
    save(os.path.join(folder, name + "_mask.png"), np.stack([metal, ao, np.zeros_like(ao), 1 - rough], -1), True)


# --------------------------------------------------------------------------- the weaving

class Weave:
    """Threads, knots and small things as one mesh."""

    def __init__(self, seed):
        self.vs, self.fs, self.uv, self.r = [], [], [], random.Random(seed)

    def ring(self, c, z, r, u=None):
        u = z.orthogonal().normalized() if u is None else (u - z * u.dot(z)).normalized()
        w = z.cross(u)
        first = len(self.vs)
        self.vs += [c + (u * cos(2 * pi * k / SIDES) + w * sin(2 * pi * k / SIDES)) * r for k in range(SIDES)]
        return first, u

    def thread(self, points, stuff="string", r=None, taper=False):
        r = r or {"string": STRING, "wool": WOOL, "steel": .0024}[stuff]
        u0, u1 = (STRIP[stuff] + .02) / 4, (STRIP[stuff] + .98) / 4
        along, u, was = self.r.random(), None, None
        scale = METRE * min(1, STRING / r)
        for i, c in enumerate(points):
            z = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            here, u = self.ring(c, z, r * (.08 if taper and i == len(points) - 1 else 1), u)
            if was is not None:
                step = (c - points[i - 1]).length * scale
                for k in range(SIDES):
                    a, b = was + k, was + (k + 1) % SIDES
                    ua, ub = u0 + (u1 - u0) * k / SIDES, u0 + (u1 - u0) * (k + 1) / SIDES
                    self.fs.append((a, b, b - was + here, a - was + here))
                    self.uv.append(((ua, along), (ub, along), (ub, along + step), (ua, along + step)))
                along += step
            was = here

    def ball(self, c, r, stuff="string", flat=1.0):
        u0 = (STRIP[stuff] + .1) / 4
        turn = M.Rotation(self.r.uniform(0, pi), 3, "Z") @ M.Rotation(self.r.uniform(0, pi), 3, "X")
        rows, n = ((0, 1), (.87, .5), (.87, -.5), (0, -1)), 5
        at, v0 = [], self.r.random()
        for rr, z in rows:
            at.append(len(self.vs))
            self.vs += [c + turn @ V((cos(2 * pi * k / n) * rr * r, sin(2 * pi * k / n) * rr * r, z * r * flat)) for k in range(n if rr else 1)]
        for j in range(3):
            for k in range(n):
                q = [at[j] + k, at[j + 1] + k, at[j + 1] + (k + 1) % n, at[j] + (k + 1) % n]
                if j == 0:
                    q = [at[0], q[1], q[2]]
                if j == 2:
                    q = [q[0], at[3], q[3]]
                self.fs.append(tuple(q))
                self.uv.append(tuple((u0 + .2 * ((k + i // 2) / n), v0 + .03 * (j + (i % 3 > 0))) for i in range(len(q))))

    def plain(self, points, face, colour):
        first = len(self.vs)
        self.vs += points
        spot = ((2.5) / 4, SMALL[colour])
        for f in face:
            self.fs.append(tuple(first + i for i in f))
            self.uv.append(tuple((spot[0] + .004 * (i % 2), spot[1] + .004 * (i // 2)) for i in range(len(f))))

    def disc(self, c, axis, r, thick, colour, n=14):
        """A button or a nail's head."""
        q = axis.to_track_quat("Z", "Y").to_matrix()
        rows = ((r * .62, thick * .10), (r * .74, thick * .5), (r, thick * .30), (r, -thick * .30), (r * .74, -thick * .5), (r * .62, -thick * .10))
        P = [c + q @ V((cos(2 * pi * k / n) * a, sin(2 * pi * k / n) * a, z)) for a, z in rows for k in range(n)]
        F = [(j * n + k, (j + 1) * n + k, (j + 1) * n + (k + 1) % n, j * n + (k + 1) % n) for j in range(5) for k in range(n)]
        self.plain(P, [*F, tuple(range(n)), tuple(range(5 * n, 6 * n))[::-1]], colour)

    def nail(self, c, way):
        """Driven in along `way` at c, the thread wound round it."""
        q = way.to_track_quat("Z", "Y").to_matrix()
        P = [c + q @ V((cos(2 * pi * k / 6) * .0034, sin(2 * pi * k / 6) * .0034, z)) for z in (-.030, .05) for k in range(6)]
        self.plain(P, [(k, (k + 1) % 6, 6 + (k + 1) % 6, 6 + k) for k in range(6)], "rust")
        self.disc(c - way * .031, way, .0085, .004, "rust", 8)
        self.ball(c - way * .004, .0095, "string", 1.1)

    def button(self, p, way, r, colour):
        self.disc(p, way, r, .0052, colour)
        s = way.orthogonal().normalized() * r * .30
        self.thread([p - s - way * .001, p - s + way * .0036, p + s + way * .0036, p + s - way * .001], "wool" if colour in ("ivory", "black") else "string", .0016)

    def needle(self, p, down, length=.11):
        """Hangs from its eye at p."""
        self.thread([p, p + down * length * .7, p + down * length], "steel", None, True)

    def object(self, name, long=None, high=None):
        me = bpy.data.meshes.new(name)
        press = V((1, 1 / long, 1 / high)) if long else V((1, 1, 1))
        me.from_pydata([tuple(a * b for a, b in zip(v, press)) for v in self.vs], [], self.fs)
        me.uv_layers.new(name="UV").data.foreach_set("uv", [c for f in self.uv for p in f for c in p])
        me.polygons.foreach_set("use_smooth", [True] * len(self.fs))
        me.set_sharp_from_angle(angle=radians(62))
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        return o


def sag(a, b, d, n):
    return [a.lerp(b, i / n) - V((0, 0, d * sin(pi * i / n))) for i in range(n + 1)]


def sheet(name, seed, hubs, size=BIG, kind="across"):
    """hubs: where its middles are, shares of its length and height, and how far each one's threads reach along it."""
    w, R = Weave(seed), None
    R = w.r
    L, H = size
    P = lambda along, up, x=0.0: V((x, -along, up))
    drawn = lambda up: L - .16 * sin(pi * min(1, max(0, up / H)))    # the free edge, pulled in by its threads
    red = lambda share: "wool" if R.random() < share else "string"
    # what it is tied to: on a sheet across a room the wall (into which its beginning goes 4 cm), the floor and the ceiling
    if kind == "across":
        free = [P(drawn(H * k / 8), H * k / 8) for k in range(9)]
        free[0], free[-1] = P(L, -.012), P(L, H)
        w.thread(free, r=.0050)
        w.nail(P(L, .02), V((0, 0, -1)))
        w.nail(P(L, H - .06), V((0, 0, 1)))
    hung = []

    def rim(hub, a, reach):
        """Where a ray from the hub ends: its point, and which way a nail goes in there (none: it is tied to the free edge)."""
        dy, dz = cos(a), sin(a)
        lo, hi = hub[0] - reach, hub[0] + reach
        best = (9, None)
        for t, at in ((-hub[0] / dy if dy < 0 else 9, "wall"), ((L - .11 - hub[0]) / dy if dy > 0 else 9, "free"), (hub[1] / -dz if dz < 0 else 9, "floor"), ((H - hub[1]) / dz if dz > 0 else 9, "top")):
            if t < best[0]:
                best = (t, at)
        t, at = best
        if not lo <= hub[0] + dy * t <= hi:
            t = (reach if dy > 0 else -reach) / dy                   # (the neighbour's side: tied to its threads)
            at = "mate"
        return hub[0] + dy * t, hub[1] + dz * t, at
    for h in hubs:
        hub = (h[0] * L, h[1] * H)
        n = h[3]
        ends = []
        for k in range(n):
            # as many threads to each metre of the rim: more of them along the longer way
            a = 2 * pi * (k + R.uniform(-.18, .18)) / n
            a = math.atan2(sin(a) * H, cos(a) * 2 * h[2] * L)
            y, z, at = rim(hub, a, h[2] * L)
            x = 0.0
            if kind == "wall":                                       # (its foot stands off the wall, its top lies on it)
                x = .035 + .10 * (1 - z / H)
            elif kind == "ceiling":                                  # (its beginning is in the corner, it droops from there)
                x = -(.01 + .09 * z / H)
            e = P(drawn(z) if at == "free" and kind == "across" else y, z, x)
            ends.append(e)
            m = red(.10)
            c = P(*hub, 0)
            mid = P(hub[0] + (y - hub[0]) * .8, hub[1] + (z - hub[1]) * .8, 0) if x else c.lerp(e, .5) + V((R.uniform(-.012, .012), 0, 0))
            w.thread([c + V((R.uniform(-.006, .006), 0, 0)), mid, e + (V((x, 0, 0)).normalized() * .05 if x else V())], m, STRING * 1.15 if m == "string" else None)
            if kind != "across":
                w.nail(e, V((1 if x > 0 else -1, 0, 0)))
            elif at == "wall":
                w.nail(P(.046, z + (hub[1] - z) * .046 / hub[0]), V((0, 1, 0)))
            elif at == "floor":
                w.nail(P(y, .02), V((0, 0, -1)))
            elif at == "top":
                w.nail(P(y, H - .055), V((0, 0, 1)))
            elif at == "free":
                w.ball(e, .011, m)
        c = P(*hub)
        rings = h[4]
        for ring in range(rings):
            f = .05 + (.90 if kind == "across" else .72) * ((ring + .6) / rings) ** 1.12
            Q = [c.lerp(P(-e.y, e.z), f + R.uniform(-.010, .010)) + V((R.uniform(-.006, .006), 0, 0)) for e in ends]
            for k in range(n):
                a, b = Q[k], Q[(k + 1) % n]
                w.ball(a, .0062)
                if R.random() < .075:                                # torn: its end hangs
                    w.thread([a, a + V((.004, R.uniform(-.02, .02), -.09)), a + V((0, R.uniform(-.03, .03), -R.uniform(.15, .30)))])
                    continue
                mended = R.random() < .075
                w.thread(sag(a, b, (b - a).length * R.uniform(.04, .13), 2 if (b - a).length < .22 else 4), "wool" if mended else "string")
                if mended:
                    w.ball(a, .0098, "wool")
                    w.ball(b, .0098, "wool")
                    w.thread([b, b + V((.008, .006, -.05)), b + V((.010, R.uniform(-.02, .02), -R.uniform(.09, .16)))], "wool")
                hung.append(a.lerp(b, .5) - V((0, 0, (b - a).length * .08)))
        w.ball(c, .021, "wool", .6)
    # what it has sewn into it: buttons, and needles on red wool
    few = 4 if kind == "across" else 1
    side = V((1, 0, 0))
    for p, colour in zip(R.sample(hung, few + 1), ("ivory", "blue", "red", "black", "ivory")):
        w.thread([p, p + V((.004, 0, -.05))])
        w.button(p + V((.005, 0, -.07)), side, R.uniform(.018, .026), colour)
    for p in R.sample(hung, few + 1):
        l = R.uniform(.10, .24)
        w.thread([p, p + V((.006, .004, -l * .5)), p + V((.004, 0, -l))], "wool")
        w.ball(p, .0085, "wool")
        w.needle(p + V((.004, 0, -l)), V((R.uniform(-.1, .1), R.uniform(-.1, .1), -1)).normalized())
    return w.object(name, L, H)


# --------------------------------------------------------------------------- the cocoon

TALL, ROPE = 1.9, 1.5
# (height; half its width and depth: feet, knees, hips, crossed arms, shoulders, neck, head)
BODY = ((0, .004, .004), (.015, .055, .055), (.08, .115, .12), (.20, .148, .14), (.45, .160, .142), (.70, .190, .152), (.95, .215, .162), (1.10, .230, .172), (1.25, .262, .200), (1.40, .290, .210),
        (1.48, .285, .200), (1.56, .205, .170), (1.63, .150, .150), (1.70, .142, .150), (1.79, .125, .130), (1.86, .080, .085), (1.895, .030, .030), (1.90, .004, .004))


def wrapped(th, z, lift=0.0):
    """The bundle's skin: round it from its left (+x) over its back; a body's lumps under it."""
    a, b = prof(BODY, z)
    near = lambda c, wide: math.exp(-(((th - c + pi) % (2 * pi) - pi) / wide) ** 2)
    k = 1 + .022 * sin(3 * th + z * 7) * sin(z * 5.3 + 1) + .014 * sin(5 * th - z * 11)
    k -= .16 * max(0, 1 - abs(z - .45) / .42) * (near(-pi / 2, .28) + near(pi / 2, .28))       # between the legs
    k += .09 * max(0, 1 - abs(z - 1.2) / .13) * near(-pi / 2, .9)                              # the arms crossed on the chest
    k += .07 * max(0, 1 - abs(z - 1.72) / .07) * near(-pi / 2, .5)                             # the face
    for c, d in ((.33, .06), (.86, .05), (1.34, .035), (1.60, .05)):                           # drawn tight by its belts
        k -= d * math.exp(-((z - c - .02 * sin(th)) / .035) ** 2)
    return V(((a * k + lift) * cos(th), (b * k + lift) * sin(th), z))


def cocoon():
    nu, nv = 40, 56
    zs = [TALL * (.5 - .5 * cos(pi * j / nv)) * .35 + TALL * j / nv * .65 for j in range(nv + 1)]
    vs = [wrapped(2 * pi * i / nu, z) for z in zs for i in range(nu)]
    fs, uv = [], []
    for j in range(nv):
        for i in range(nu):
            k = (i + 1) % nu
            fs.append((j * nu + i, j * nu + k, (j + 1) * nu + k, (j + 1) * nu + i))
            uv.append(tuple((5 * (i + du) / nu, 4 * zs[j + dv]) for du, dv in ((0, 0), (1, 0), (1, 1), (0, 1))))
    me = bpy.data.meshes.new("Shell")
    me.from_pydata(vs, [], fs)
    me.uv_layers.new(name="UV").data.foreach_set("uv", [c for f in uv for p in f for c in p])
    me.polygons.foreach_set("use_smooth", [True] * len(fs))
    shell = bpy.data.objects.new("Shell", me)
    bpy.context.scene.collection.objects.link(shell)

    w = Weave(3)
    R = w.r
    for k in range(9):                                               # long turns laid on last, both ways round
        z0, z1, turns, f = R.uniform(.06, .5), R.uniform(1.2, 1.84), R.uniform(2, 4) * (1 if k % 2 else -1), R.uniform(0, 6)
        n = int(abs(turns) * 16)
        w.thread([wrapped(f + 2 * pi * turns * i / n, z0 + (z1 - z0) * i / n, .0022) for i in range(n + 1)], "wool" if k in (2, 5) else "string", R.uniform(.0032, .0046))
    for z, m in ((.33, "string"), (.86, "wool"), (1.34, "string"), (1.60, "string")):          # its belts, each a few tight turns
        n = 74
        w.thread([wrapped(2 * pi * 3.6 * i / n, z - .022 + .044 * i / n + .02 * sin(2 * pi * 3.6 * i / n), .004) for i in range(n + 1)], m, .0062)
        p = wrapped(-pi / 2 + .3, z, .010)
        w.ball(p, .017, m, .8)
        w.thread([p, p + V((.02, -.018, -.05)), p + V((.03, -.012, -.13))], m)
    top = V((0, 0, TALL - .03))
    for k in range(3):                                               # the rope it hangs by
        w.thread([top + V((cos(a) * .010, sin(a) * .010, (ROPE + .03) * i / 40)) for i in range(41) for a in [2 * pi * (k / 3 + i / 40 * 5)]], "wool" if k == 0 else "string", .0095)
    for k in range(6):
        th = 2 * pi * k / 6 + .3
        a, b = wrapped(th, R.uniform(1.45, 1.75), -.002), V((0, 0, TALL + R.uniform(.10, .30)))
        w.thread([b, b.lerp(a, .5) + V((0, 0, -.02)), a], "string", .0040)
    for th, z, colour in ((-1.2, 1.28, "ivory"), (-1.9, .98, "black"), (-1.35, .62, "blue")):
        p = wrapped(th, z, .003)
        w.button(p, (p - V((0, 0, p.z))).normalized(), .022, colour)
    for th, z in ((-.7, 1.42), (-2.3, 1.12), (-1.0, .40), (2.0, 1.2)):  # the needles it left in it
        p, q = wrapped(th, z, -.015), wrapped(th + .25, z + .06, .055)
        w.thread([q, q.lerp(p, .7), p], "steel")
        w.thread([q, q + V((.01, -.01, -.08)), q + V((0, -.004, -.17))], "wool")
    return [shell, w.object("Cords")]


# --------------------------------------------------------------------------- the files

def tiled(folder, name):
    m = rigid.baked_material(folder, name)
    m.node_tree.nodes["Principled BSDF"].inputs["Specular IOR Level"].default_value = .3
    return m


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root = os.path.abspath(args[0])
    maps, models = os.path.join(root, "Textures", "Spider"), os.path.join(root, "Models", "Robots", "Spider")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    thread_maps(maps)
    wound_maps(maps)
    webs = [sheet("Web0", 0x5E90, ((.47, .50, .56, 24, 11),)),
            sheet("Web1", 0x5E91, ((.33, .56, .34, 19, 10), (.80, .36, .21, 13, 7))),
            sheet("Web2", 0x5E92, ((.25, .42, .26, 16, 9), (.72, .58, .29, 17, 9))),
            sheet("Web3", 0x5E93, ((.46, .55, .6, 13, 6),), WALL, "wall"),
            sheet("Web4", 0x5E94, ((.55, .45, .6, 13, 6),), CEILING, "ceiling")]
    held = cocoon()
    for file, what in (("thread_web", webs), ("thread_cocoon", held)):
        rigid.export(os.path.join(models, file + ".fbx"), what)
    print("WROTE", {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in [*webs, *held]}, "triangles")
    if "look" in args:
        look(args[args.index("look") + 1], webs, held, maps)


def look(out, webs, held, maps):
    thread, wound = tiled(maps, "thread"), tiled(maps, "wound")
    s = bpy.context.scene
    for o in [*webs, *held]:
        o.data.materials.append(wound if o.name == "Shell" else thread)
    shown = []
    for k, (o, (L, H)) in enumerate(zip(webs, (BIG, BIG, BIG, WALL, CEILING))):
        o.scale = (1, L, H)
        o.location = (0, (-4.6 * k if k < 3 else -13.8 - 1.7 * (k - 3)), 0 if k < 3 else 1.2)
        shown.append(o)
    for o in held:
        o.location = (0, 1.2, .5)
        o.rotation_euler.z = -pi / 2
    s.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "OPTIX"
    s.cycles.device, s.cycles.samples, s.cycles.use_denoising = "GPU", 48, True
    s.view_settings.view_transform = "AgX"
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (.05, .06, .07, 1)
    s.world = world
    lamp = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    lamp.data.energy, lamp.rotation_euler = 4, (radians(40), radians(-50), 0)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    for o in (lamp, cam):
        s.collection.objects.link(o)
    s.camera = cam
    for name, at, to, lens in (("web0", (-5.4, -2.1, 1.4), (0, -2.1, 1.4), 38), ("web1", (-5.4, -6.7, 1.4), (0, -6.7, 1.4), 38), ("small", (-3.4, -15.2, 1.7), (0, -15.2, 1.7), 38),
                               ("close", (-.75, -1.7, 1.55), (0, -1.5, 1.45), 40), ("cocoon", (-3.6, .3, 1.7), (0, 1.2, 1.55), 45), ("wound", (-1.2, .9, 1.95), (0, 1.2, 1.75), 50)):
        cam.location, cam.data.lens = at, lens
        cam.rotation_euler = (V(to) - V(at)).to_track_quat("-Z", "Y").to_euler()
        s.render.resolution_x, s.render.resolution_y = 1000, 760
        s.render.filepath = os.path.join(os.path.abspath(out), name + ".png")
        bpy.ops.render.render(write_still=True)


main()
