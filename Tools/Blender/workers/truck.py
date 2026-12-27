"""The worker: a little round-cabbed truck of the fifties that lost its driver and grew an arm. Front is -y, its left +x, metres.

The measures the game knows are CargoMotion's (Assets/_Game/Scripts/Core/Enemies): SHOULDER, UPPER, FORE, REST, GRIP, the bed's
floor and the cab's roof and nose. Change them there and here together."""
import math
import random
from math import cos, pi, sin

import numpy as np
from mathutils import Matrix as M, Vector as V, noise as N

from guards import kit
from guards.kit import AX, AY, MT, at, bind, bolts, box, flat, frm, group, hose, lathe, mat, motor, nd, pipe, piston, principled, surf, wire
from nurses.stuff import bar, bump, cut, enamel, plate, prof, to

SHOULDER = V((0, -.02, .80))
UPPER = FORE = .62
REST = V((0, .30, .92))
GRIP = .14
CAB_TOP, BED = .74, .36                     # the cab's roof; the top of the bed's floor
WHEEL_R, WHEEL_W, TRACK = .150, .098, .283
AXLES = (-.335, .385)
EYE = V((.182, -.572, .405))                # the lens: the left headlamp
R = random.Random(5)

STILL = to("Body", "body")
DARK = .3                                       # the texture share of what is seen only through a slot or from below
UNSPRUNG = to("Axles", "axles")                  # what stays with the wheels as the body rides on its springs


# --------------------------------------------------------------------------- materials

def materials():
    kit.materials()
    MT["paint"] = enamel("paint", (.150, .205, .130), chips=.618, scale=1.15, dirt=1.35, rough=.42)
    MT["door"] = enamel("door", (.082, .108, .078), chips=.605, scale=1.3, dirt=1.3, rough=.46, seed=6)
    MT["paint2"] = enamel("paint2", (.128, .178, .118), chips=.606, scale=1.2, dirt=1.35, rough=.42, seed=3)
    MT["caution"] = enamel("caution", (.330, .205, .035), chips=.585, scale=1.6, dirt=1.3, rough=.45, seed=9)
    own = dict(
        chrome=dict(base=(.40, .40, .39), rough=.30, metal=.97, under=(.30, .27, .24), edge=.5, dirt=1.0, rust=.32, bump=.15),
        tyre=dict(base=(.019, .0185, .018), rough=.85, under=(.075, .068, .058), bare=0, edge=.9, dirt=.7, second=(.062, .052, .040), cover=.43, bump=.4),
        rim=dict(base=(.15, .16, .125), rough=.55, under=(.30, .28, .26), edge=1.0, dirt=1.2, second=(.075, .040, .022), cover=.50, rust=.55),
        plank=dict(base=(.165, .110, .062), rough=.8, under=(.26, .20, .13), bare=0, edge=.8, dirt=1.2, second=(.075, .052, .032), cover=.46, bump=.6),
        brass=dict(base=(.30, .185, .072), rough=.40, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.06),
        tape=dict(base=(.33, .29, .20), rough=.8, under=(.2, .17, .12), bare=0, edge=.3, dirt=1.0, bump=.3))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    MT["glass"] = flat("glass", (.018, .021, .020), .12)
    MT["shard"] = flat("shard", (.20, .23, .22), .08)
    lit = flat("lit", (.02, .03, .03), .1)
    b = principled(lit)
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (.10, .62, .80, 1), 2.2
    MT["lit"] = lit
    for name, m in MT.items():
        if name not in ("lit", "shard"):
            mud(m, name in ("tyre", "rim"))


def mud(m, even=False):
    """What the wheels throw up, over any material: thick under the frame, thin at the belt; on what turns `even` all round."""
    t = m.node_tree
    b, link = principled(m), t.links.new
    where = nd(t, "NewGeometry").outputs["Position"]
    xyz = nd(t, "SeparateXYZ")
    link(where, xyz.inputs[0])
    low = nd(t, "MapRange")
    for i, v in enumerate((.50, .10, 0, .52)):
        low.inputs[i + 1].default_value = v
    link(xyz.outputs[2], low.inputs[0])
    n = nd(t, "TexNoise")
    link(where, n.inputs[0])
    n.inputs["Scale"].default_value, n.inputs["Detail"].default_value, n.inputs["Roughness"].default_value = 13, 9, .66
    add = nd(t, "Math", operation="ADD")
    if even:
        add.inputs[0].default_value = .33
    else:
        link(low.outputs[0], add.inputs[0])
    link(n.outputs[0], add.inputs[1])
    f = nd(t, "MapRange")
    for i, v in enumerate((.74, 1.05, 0, .85)):
        f.inputs[i + 1].default_value = v
    link(add.outputs[0], f.inputs[0])
    for name, new in (("Base Color", (.072, .057, .040, 1)), ("Roughness", (.93, .93, .93, 1)), ("Metallic", (0, 0, 0, 1))):
        s = b.inputs[name]
        mix = nd(t, "Mix", data_type="RGBA")
        link(f.outputs[0], mix.inputs[0])
        if s.links:
            link(s.links[0].from_socket, mix.inputs[6])
        else:
            v = s.default_value
            mix.inputs[6].default_value = v if hasattr(v, "__len__") else (v, v, v, 1)
        mix.inputs[7].default_value = new
        link(mix.outputs[2], s)


# --------------------------------------------------------------------------- the cab's skin

# (along the outline from the sill over the nose, the windscreen and the roof: height, half width, its front, its back)
CAB = ((.00, .235, .270, -.516, -.092), (.08, .300, .283, -.543, -.088), (.20, .405, .289, -.556, -.086), (.27, .470, .287, -.549, -.086),
       (.315, .508, .282, -.522, -.087), (.345, .527, .277, -.490, -.088), (.42, .592, .264, -.445, -.092), (.49, .655, .250, -.402, -.098),
       (.54, .684, .234, -.372, -.108), (.59, .705, .202, -.342, -.132), (.64, .715, .142, -.302, -.172), (.70, .7195, .004, -.246, -.236))
MID, TOP = -.24, CAB[-1][0]


def _ring(a, n0=3.1, n1=6.0):
    """The cab's plan at the angle a (radians, 0 is the front, + its left): x, y in half widths and half depths."""
    s, c = sin(a), cos(a)
    e = 2 / (n0 if c > 0 else n1)
    return math.copysign(abs(s) ** e, s), -math.copysign(abs(c) ** e, c)


_A = np.linspace(-pi, pi, 7201)
_XY = np.array([(x * .285, y * (.31 if y < 0 else .153)) for x, y in map(_ring, _A)])
_L = np.concatenate([[0], np.linalg.norm(np.diff(_XY, axis=0), axis=1).cumsum()])
_S = np.linspace(0, TOP, 1401)
_Z = np.array([prof(CAB, s)[0] for s in _S])


def turn(u):
    """The angle at the share u of the way round."""
    return float(np.interp(u * _L[-1], _L, _A))


def height(z):
    """Where on the outline the height z lies."""
    return float(np.interp(z, _Z, _S))


def cab(a, s, off=0.0):
    z, w, front, back = prof(CAB, s)
    x, y = _ring(a)
    d = MID - front if y < 0 else back - MID
    crest = .013 * bump(x * w, .075) * bump(z - .485, .055) if y < 0 else 0         # the bonnet's spine
    k = min(1, (.7195 - z) / .05)
    n = V((x * abs(x) ** .6, y * abs(y) ** .6, 1 - k))
    return V((x * w, MID + y * (d + crest), z)) + (n.normalized() * off if off else V())


def ahead(x, z, off=0.0):
    """The cab's skin before the driver, at x and the height z."""
    s = height(z)
    w = prof(CAB, s)[1]
    return cab(math.copysign(math.asin(min(1, abs(x) / w) ** (3.1 / 2)), x), s, off)


def beside(side, y, z, off=0.0):
    """The cab's skin on a side."""
    s = height(z)
    _, _, front, back = prof(CAB, s)
    if y < MID:
        a = math.acos(min(1, (MID - y) / (MID - front)) ** (3.1 / 2))
    else:
        a = pi - math.acos(min(1, (y - MID) / (back - MID)) ** (6 / 2))
    return cab(side * a, s, off)


def inside(px, pz, c, h, r):
    """How far a point is outside a rounded rectangle."""
    qx, qz = abs(px - c[0]) - h[0] + r, abs(pz - c[1]) - h[1] + r
    return math.hypot(max(qx, 0), max(qz, 0)) + min(max(qx, qz), 0) - r


def frame(c, h, r, n=8):
    """A rounded rectangle's outline."""
    out = []
    for k, (sx, sz) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        for i in range(n):
            a = pi / 2 * (k + i / (n - 1))
            out.append((c[0] + sx * (h[0] - r) + r * cos(a), c[1] + sz * (h[1] - r) + r * sin(a)))
    return out


PANES = [((s * .108, .594), (.097, .052), .030) for s in (-1, 1)]
DOOR = ((-.232, .598), (.086, .050), .024)                          # a side window (y, z)
GRILLE = ((0, .372), (.092, .066), .026)
ARCH = .184


def cab_edge(u, v):
    a, s = turn(u), v * TOP
    p = cab(a, s)
    arch = math.hypot(p.y - AXLES[0], p.z - WHEEL_R) - ARCH if abs(p.x) > .15 else 1.0
    if abs(a) < 1.15:
        return min(arch, *(inside(p.x, p.z, *q) for q in (*PANES, GRILLE)))
    return min(arch, inside(p.y, p.z, *DOOR) if abs(a) < 2.6 else 1.0)


def thin(f, nu, nv, th, m, X=None, grid=None, dn=0.0, bevel=.0006, reach=.006):
    """A thin piece: its game mesh is taken on a grid of its own (a closed sheet simplified as a whole cuts through itself)."""
    return plate(f, nu, nv, th, m, X, dn=dn, bevel=bevel, grid=grid or (nu, nv), back=1, reach=reach)


def loop(points, m, r):
    wire([[*points, points[0], points[1]]], m, r, 3, tol=.0012)


def cab_shell():
    bind(STILL)
    plate(lambda u, v: cab(turn(u), v * TOP), 250, 96, .004, "paint", g=cab_edge, dn=.0022, bevel=.001, tris=2300, back=.3)
    for c, h, r in PANES:
        loop([ahead(x, z, .001) for x, z in frame(c, h, r)], "rubber", .0062)
    loop([ahead(x, z, .002) for x, z in frame(*GRILLE)], "chrome", .0075)
    for s in (-1, 1):
        loop([beside(s, y, z, .001) for y, z in frame(*DOOR)], "rubber", .0055)
        # the door: its seam, hinges, handle
        seam = [(-.128, .672), (-.128, .30), (-.135, .262), (-.16, .247)]
        wire([[beside(s, y, z, .0006) for y, z in seam]], "tar", .0028, lo=False)
        wire([[beside(s, y, z, .0006) for y, z in ((-.330, .672), (-.352, .600), (-.362, .520), (-.362, .40), (-.350, .345))]], "tar", .0028, lo=False)
        for z in (.40, .50):
            p = beside(s, -.352, z, .004)
            pipe(p - V((0, 0, .016)), p + V((0, 0, .016)), .0055, "rusty", 14, lo=False)
        p = beside(s, -.160, .492, .010)
        if s > 0:
            box((.011, .052, .012), "chrome", M.Translation(p), .005, 3)
        else:                                                       # its handle is gone: a bent wire does
            wire([[p + V((.006, -.02, .002)), p + V((-.012, -.018, 0)), p + V((-.014, .015, -.006)), p + V((.006, .02, 0))]], "steel", .0028)
    # the roof's gutter, and the seam where the roof was pressed to the walls
    z = .682
    wire([[cab(turn(k / 96), height(z), .003) for k in range(97)]], "paint2", .0055, 3)
    # the bonnet's badge
    p = ahead(0, .468, .004)
    box((.034, .006, .034), "chrome", M.Translation(p) @ (p - ahead(0, .468)).to_track_quat("-Y", "Z").to_matrix().to_4x4() @ M.Diagonal((1.35, 1, .62, 1)) @ M.Rotation(pi / 4, 4, "Y"), .002)
    # rivets along the roof's edge and the sill
    for zz, step in ((.676, .062), (.252, .075)):
        pts = []
        for k in range(int(_L[-1] / step)):
            a = turn((k + .5) / int(_L[-1] / step))
            if R.random() < .82 and not (zz < .3 and abs(a) > 1.0 and abs(cab(a, height(zz)).y - AXLES[0]) < .19):
                p, q = cab(a, height(zz)), cab(a, height(zz), .01)
                pts.append((p, (q - p).to_track_quat("Z", "Y").to_matrix().to_4x4()))
        bolts(pts, "rusty", None, .0052, .005)


def other_door():
    """The right door came from another truck."""
    c, h = (-.245, .4595), (.114, .2085)
    f = lambda u, v: beside(-1, c[0] + (1 - 2 * u) * h[0], c[1] + (2 * v - 1) * h[1], .0045)

    def g(u, v):
        p = f(u, v)
        return min(-inside(p.y, p.z, c, h, .022), inside(p.y, p.z, *DOOR) - .004, math.hypot(p.y - AXLES[0], p.z - WHEEL_R) - ARCH - .012)
    plate(f, 80, 130, .004, "door", g=g, dn=.0022, bevel=.001, tris=300)
    bolts([(beside(-1, y, z, .005), M.Rotation(-pi / 2, 4, "Y")) for y, z in ((-.345, .515), (-.345, .49), (-.345, .40), (-.345, .375))], "rusty", None, .005, .005)


def liner():
    """The cab is dark inside."""
    bind(STILL, texel=DARK)
    a, b = height(.515), height(.728)
    f = lambda u, v: cab(turn(u), a + (b - a) * v, -.0065)
    plate(f, 200, 40, .002, "tar", g=lambda u, v: cab_edge(u, (a + (b - a) * v) / TOP) + .001, dn=0, bevel=0, tris=160, back=1)


def panes():
    """Its left pane is blind with dust; the right one is gone, and a sheet with slots is riveted over the hole."""
    c, h, r = PANES[1]
    wide = lambda u, v, o: ahead(c[0] + (h[0] + .004) * (2 * u - 1), c[1] + (h[1] + .004) * (2 * v - 1), o)
    bind(STILL, texel=1.7)
    thin(lambda u, v: wide(u, v, -.006), 16, 8, .003, "glass", grid=(8, 4))
    a, b = (.20, .15), (.78, .80)
    for way in ((a, (.40, .42), (.55, .50), b), ((.40, .42), (.30, .80), (.22, .97)), ((.55, .50), (.80, .36), (.97, .30))):
        wire([[wide(x, y, -.0052) for x, y in way]], "shard", .0010, lo=False)
    bind(STILL)
    (y0, z0), (dy, dz), _ = DOOR                                    # (the left door's glass is wound half up)
    thin(lambda u, v: beside(1, y0 + (dy + .004) * (2 * u - 1), z0 - dz - .004 + 1.15 * dz * v, -.008), 12, 6, .003, "glass", grid=(6, 3))
    c, h, r = PANES[0]
    sheet = lambda u, v: ahead(c[0] + (h[0] + .012) * (2 * u - 1), c[1] + (h[1] + .010) * (2 * v - 1), .0075 + .003 * sin(u * 7 + v * 3))
    slot = lambda u, v: min(inside(u, v, (.5, z), (.34, .035), .03) for z in (.30, .50, .70))
    surf(lambda u, v: ahead(c[0] + (h[0] + .034) * (2 * u - 1), c[1] + (h[1] + .022) * (2 * v - 1), -.022), 12, 6, .003, "tar", bevel=0)
    plate(sheet, 90, 60, .0025, "sheet", g=slot, dn=.001, tris=260, back=.5)
    bolts([(sheet(x, y), AY) for x in (.05, .5, .95) for y in (.07, .93)], "steel", None, .0055, .006)
    # the only wiper left
    p, q = ahead(.055, .533, .012), ahead(.150, .600, .013)
    wire([[p, p.lerp(q, .5) + V((0, -.006, 0)), q]], "steel", .0030)
    wire([[ahead(.118, .632, .009), ahead(.150, .600, .010), ahead(.172, .562, .009)]], "rubber", .0034)
    lathe([(0, 0), (.009, 0), (.009, .010), (0, .012)], "frame", M.Translation(p) @ AY, 14)


def face():
    # the radiator behind the grille, and its bars: one is gone, one bent
    box((.20, .02, .15), "tar", at(0, -.500, .372), .004)
    for k in range(17):
        bar((.0022, .012, .134), "frame", at(-.084 + .0105 * k, -.514, .372))
    for k in range(6):
        z = .322 + .020 * k
        if k == 2:
            continue
        sag = (lambda x: -.011 * bump(x - .030, .030)) if k == 3 else (lambda x: 0)
        wire([[ahead(x, z + sag(x), .001 + .35 * sag(x)) for x in np.linspace(-.090, .090, 13)]], "chrome", .0056, 3, tol=.0012)
    wire([[ahead(0, z, .0045) for z in np.linspace(.310, .434, 5)]], "chrome", .0040)
    # the left lamp's shell holds the lens it sees with
    for s in (1, -1):
        p = V((s * EYE.x, -.478, EYE.z))
        lathe([(0, 0), (.056, 0), (.060, .020), (.058, .066), (0, .066)], "paint", M.Translation(p) @ AY, 48, lo=28)
        ring = [(.0445, .0665), (.0445, .083), (.052, .087), (.061, .082), (.0635, .070), (.060, .060)]
        thin(lambda u, v: _round(ring, -u, v), 64, 30, .0015, "chrome", M.Translation(p) @ AY, grid=(32, [0, .2, .4, .6, .8, 1]))
    E = M.Translation((EYE.x, -.478, EYE.z)) @ AY
    lathe([(0, .062), (.045, .062), (.045, .094), (.0435, .111), (.0385, .113), (.0370, .100), (.0330, .096), (0, .096)], "frame", E, 48, lo=28)
    for k in range(3):
        a = 2 * pi * k / 3 + .5
        bolts([(V((.0410 * cos(a), .0410 * sin(a), .1125)), M())], "brass", E, .0032, .003)
    bind(to("Eye", "eye"))
    lathe([(0, .094), (.0330, .094), (.0320, .099), (.024, .1035), (.012, .106), (0, .107)], "lit", E, 40, lo=28)
    bind(STILL)
    lathe([(.0332, .0975), (.0372, .1010), (.0376, .1000), (.0340, .0960)], "chrome", E, 40, lo=False)
    for x in (-.013, .013):                                         # (a guard of two rods)
        wire([[E @ V((x, .0405 * k / 4, .1165 - .004 * (k / 4) ** 2)) for k in range(-4, 5)]], "steel", .0024, 3, tol=.001)
    # (a hood of a cut can over it)
    thin(lambda u, v: V((.053 * sin(pi * (.62 * (2 * u - 1))), .053 * cos(pi * (.62 * (2 * u - 1))), .080 + .040 * v * cos(pi / 2 * (2 * u - 1)) ** .5 if 0 < u < 1 else .080)),
         28, 6, .0016, "rusty", E, grid=(16, 2), dn=.001)
    # the right one was knocked out: a hollow, two shards, a cross of tape
    H = M.Translation((-EYE.x, -.478, EYE.z)) @ AY
    lathe([(0, .061), (.045, .061), (.045, .0675), (0, .0675)], "tar", H, 32, lo=False)
    lathe([(0, .067), (.010, .067), (.010, .076), (.006, .079), (0, .079)], "brass", H, 16)
    for a0, a1, deep in ((196, 262, .70), (272, 330, .50), (18, 66, .62), (108, 150, .45)):
        thin(lambda u, v: V((.046 * (1 - deep * v * (1 - abs(2 * u - 1))) * cos(math.radians(a0 + (a1 - a0) * u)),
                             .046 * (1 - deep * v * (1 - abs(2 * u - 1))) * sin(math.radians(a0 + (a1 - a0) * u)), .082)), 10, 3, .0016, "shard", H, grid=(4, 1))
    for tilt in (.55, -.95):
        thin(lambda u, v: V(((2 * u - 1) * .072, (v - .5) * .022, .0905 - .030 * abs(2 * u - 1) ** 5)), 24, 2, .0010, "tape", H @ M.Rotation(tilt, 4, "Z"), grid=(12, 1), dn=.0008)
    # indicators
    for s in (-1, 1):
        p = ahead(s * .225, .318, 0)
        lathe([(0, -.004), (.013, -.004), (.013, .006), (.009, .012), (0, .013)], "brass" if s > 0 else "tar", M.Translation(p) @ M.Rotation(s * .5, 4, "Z") @ AY, 20)


def _round(ring, u, v):
    k = v * (len(ring) - 1)
    i = min(int(k), len(ring) - 2)
    r, z = (a + (b - a) * (k - i) for a, b in zip(ring[i], ring[i + 1]))
    return V((r * cos(2 * pi * u), r * sin(2 * pi * u), z))


def bumper():
    def f(u, v):
        x = (2 * u - 1) * .346
        y = -.606 + .090 * abs(2 * u - 1) ** 5 + .016 * bump(x + .20, .045)               # (it ran into something on the right)
        return V((x, y + .010 * (2 * v - 1) ** 2, .234 + .056 * v - .012 * max(0, -x - .12)))
    thin(f, 70, 10, .005, "chrome", grid=(36, 3), dn=.0018, bevel=.0012)
    for v in (0, 1):
        wire([[f(k / 30, v) + V((0, .002, 0)) for k in range(31)]], "chrome", .0052, 3)
    for s in (-1, 1):
        box((.030, .085, .034), "rusty", at(s * .13, -.555, .255), .004)
        bolts([(f(.5 + s * .185, .5) + V((0, -.002, 0)), AY)], "rusty", None, .010, .006)
        bolts([(f(.5 + s * .38, .5) + V((0, -.002, 0)), AY)], "rusty", None, .008, .005)
    box((.105, .003, .034), "sheet", at(.015, -.607, .262, rz=.0, ry=.05), .001)
    # a tow hook
    wire([[V((-.055, -.57, .225)), V((-.055, -.625, .222)), V((-.055, -.640, .205)), V((-.055, -.620, .190)), V((-.055, -.600, .200))]], "rusty", .0065)


def mudguard(side, y0, m, r, x0, x1, a0, a1, torn=0.0):
    """Over a wheel, from the angle a0 before it to a1 behind; its crown is round, its lip rolled down over the tyre."""
    def f(u, v):
        a = math.radians(a0 + (a1 - a0) * u)
        k = min(1, v / .72)
        rr = r + .016 * (1 - k ** 2.4) - .024 * max(0, (v - .72) / .28) ** 1.3
        x = x0 + (x1 - x0) * k + .004 * max(0, (v - .72) / .28)
        return V((side * x, y0 - rr * cos(a), WHEEL_R + rr * sin(a)))
    g = (lambda u, v: (1 - v) + 6 * (u - torn * (1 + .4 * N.noise(V((v * 6, 3, 1)))))) if torn else None
    plate(f, 64, 16, .003, m, g=g, dn=.0014, tris=150, back=1)
    return f


def inwards():
    """What drives it where the driver sat, seen through the side windows."""
    bind(STILL, texel=.6)
    box((.40, .27, .02), "tar", at(0, -.24, .505), .004)
    box((.40, .012, .135), "tar", at(0, -.175, .585), .003)
    box((.012, .22, .135), "tar", at(.045, -.28, .585), .003)
    box((.17, .13, .115), "frame", at(-.05, -.25, .575), .010)
    for k in range(9):
        bar((.176, .003, .100), "steel", at(-.05, -.308 + .0145 * k, .578))
    motor(at(.125, -.235, .585) @ AX, .050, .070)
    lathe([(0, 0), (.032, 0), (.032, .055), (.022, .064), (0, .064)], "brass", at(.06, -.18, .512), 28)
    for k, m in enumerate(("cable", "cableb", "cable", "red")):
        y = -.29 + .025 * k
        wire([[V((.12, y, .62)), V((.07, y - .02, .655 - .004 * k)), V((0, y, .652)), V((-.05, y + .01, .63))]], m, .0042)
    hose([(-.15, -.27, .515), (-.185, -.25, .56), (-.17, -.22, .62), (-.11, -.22, .625)], .012)


# --------------------------------------------------------------------------- under and behind the cab

def chassis():
    bind(STILL, texel=.5)
    for s in (-1, 1):
        box((.028, 1.09, .058), "rusty", at(s * .135, .02, .222), .004)
        box((.036, 1.07, .007), "frame", at(s * .135, .02, .250), .002)
    for y in (-.46, -.12, .12, .36, .54):
        box((.27, .034, .036), "rusty", at(0, y, .215), .004)
    box((.35, .40, .010), "sheet", at(0, -.31, .247), .003)
    bind(UNSPRUNG, texel=.5)
    for y in AXLES:
        pipe((-TRACK + .03, y, WHEEL_R), (TRACK - .03, y, WHEEL_R), .019, "rusty", 24)
        lathe([(0, -.052), (.036, -.050), (.058, -.022), (.058, .022), (.036, .050), (0, .052)], "frame", at(.03, y, WHEEL_R) @ AX, 32)
    bind(STILL, texel=.5)
    for y in AXLES:
        for s in (-1, 1):
            for k in range(4):
                half, z = .150 - .030 * k, .192 - .0075 * k
                thin(lambda u, v: V((s * .185 + (v - .5) * .034, y + (2 * u - 1) * half, z + .026 * ((2 * u - 1) * half / .150) ** 2)), 18, 2, .0058, "rusty", grid=(6, 1))
            for d in (-.022, .022):
                wire([[V((s * .185 + e * .021, y + d, z)) for e, z in ((-1, .205), (-1, .135), (-.7, .124), (.7, .124), (1, .135), (1, .205))]], "steel", .0034)
            for e in (-1, 1):
                box((.022, .026, .040), "frame", at(s * .172, y + e * .150, .228), .003)
    pipe((.03, AXLES[0] + .05, .155), (.03, AXLES[1] - .05, .155), .014, "steel", 20)


def between():
    """What hangs between the axles: on its left the motor, on its right the battery it was given."""
    bind(STILL)
    X = at(.232, -.040, .205) @ M.Rotation(-pi / 2, 4, "X")
    fins = [(0, 0), (.050, 0), (.058, .006)]
    for k in range(11):
        z = .022 + .0125 * k
        fins += [(.058, z), (.069, z + .001), (.069, z + .0045), (.058, z + .0055)]
    lathe([*fins, (.058, .168), (.063, .172), (.063, .196), (.046, .206), (0, .206)], "frame", X, 48)
    lathe([(0, -.030), (.020, -.030), (.030, -.012), (.030, .002), (0, .002)], "rusty", X, 28)
    for y in (.0, .125):
        thin(lambda u, v: V((.0725 * sin(pi * (1.5 * u - .75)), -.0725 * cos(pi * (1.5 * u - .75)), y + .018 * v)), 26, 2, .003, "steel", X @ at(0, 0, 0, rz=pi), grid=(16, 1))
    box((.06, .055, .034), "rusty", at(.225, .085, .272), .006)
    # the battery in its cradle, a strap over it
    box((.118, .205, .105), "case", at(-.232, .025, .200), .008)
    box((.124, .211, .018), "tar", at(-.232, .025, .254), .005)
    for y in (-.045, .095):
        lathe([(0, 0), (.010, 0), (.009, .016), (0, .016)], "brass" if y > 0 else "steel", at(-.258, y, .262), 16)
    box((.134, .222, .008), "rusty", at(-.232, .025, .143), .002)
    for y in (-.02, .07):
        thin(lambda u, v: V((-.232 + [.066, .066, -.066, -.066][min(int(u * 3 + .001), 3)] * 1.0, y + .024 * v, [.143, .266, .266, .143][min(int(u * 3 + .001), 3)])), 3, 1, .0025, "leather")
    wire([[V((-.258, .095, .276)), V((-.240, .110, .300)), V((-.14, .06, .300)), V((-.05, .02, .275))]], "red", .0055)
    wire([[V((-.258, -.045, .276)), V((-.245, -.075, .296)), V((-.15, -.06, .285)), V((-.05, -.05, .260))]], "cable", .0055)
    hose([(.225, .085, .285), (.215, .06, .325), (.15, .01, .335), (.055, -.015, .33)], .0125)
    wire([[V((.20, -.045, .26)), V((.17, -.075, .32)), V((.09, -.075, .37)), V((.035, -.05, .42))]], "hose", .0075)


def bed():
    bind(STILL)
    for k in range(6):
        w = .0895
        box((w - .004, .535, .018), "plank", at(-.226 + .0903 * k, .315, BED - .009 + R.uniform(-.0015, .0008)), .003)
    for y in (.07, .23, .40, .555):
        box((.45 if y == .40 else .53, .030, .040), "rusty", at(0, y, BED - .037), .004)
    for s in (-1, 1):
        box((.030, .52, .062), "frame", at(s * .135, .315, BED - .080), .004)
        box((.026, .56, .030), "rusty", at(s * .277, .315, BED - .012), .004)                         # the bed's side rail
        for y in (.055, .575):
            box((.030, .030, .165), "rusty", at(s * .277, y, BED + .066), .004)                       # corner posts
    # its left side is as it was: pressed steel with ribs
    def pressed(u, v):
        rib = max(bump(u - c, .018) for c in (.17, .39, .61, .83))
        z = BED + .004 + .128 * v
        return V((.284 + .007 * rib * (1 if .10 < v < .90 else 0) + .005 * bump(v - 1, .05), .072 + .486 * u, z))
    plate(pressed, 110, 24, .004, "paint2", dn=.002, tris=260, back=1)
    wire([[pressed(k / 16, 1) + V((-.001, 0, .001)) for k in range(17)]], "paint2", .0060, 3)
    # its right one was lost: two boards wired to the posts
    for k, (z, tip) in enumerate(((.036, .006), (.106, -.016))):
        box((.017, .53, .058), "plank", at(-.286, .315, BED + z, rx=tip), .003)
        bolts([(V((-.2965, y, BED + z)), M.Rotation(-pi / 2, 4, "Y")) for y in (.062, .57)], "rusty", None, .0065, .006)
    for y in (.23, .42):
        box((.012, .034, .150), "rusty", at(-.272, y, BED + .068), .002)
    # tailgate
    def gate(u, v):
        rib = max(bump(u - c, .022) for c in (.2, .5, .8))
        return V((.262 * (1 - 2 * u), .583 + .006 * rib * (1 if .1 < v < .9 else 0), BED + .002 + .118 * v))
    plate(gate, 70, 24, .004, "paint2", dn=.0025, tris=200, back=1)
    wire([[gate(k / 12, 1) for k in range(13)]], "paint2", .0060, 3)
    for s in (-1, 1):
        pipe((s * .20 - .022, .590, BED - .004), (s * .20 + .022, .590, BED - .004), .0085, "steel", 16)
        wire([[V((s * .277, .592, BED + .125)), V((s * .262, .606, BED + .10)), V((s * .24, .598, BED + .075))]], "steel", .0040)
        box((.050, .016, .030), "red" if s > 0 else "tar", at(s * .215, .566, .268), .004)
    # the headboard and its rail of bent pipe
    box((.54, .010, .150), "paint2", at(0, .046, BED + .072), .003)
    wire([[V((-.235, .046, BED + .10)), V((-.235, .046, BED + .185)), V((-.205, .046, BED + .215)), V((-.10, .046, BED + .215)), V((-.065, .046, BED + .200)), V((-.060, .046, BED + .10))]], "steel", .0085)
    # rear mudguards: black, the right one torn
    for s in (-1, 1):
        mudguard(s, AXLES[1], "sheet", .176, .225, .340, 8, 172, .10 if s < 0 else 0)
        box((.10, .008, .105), "rubber", at(s * .283, .568, .165, rx=.10), .002)


def post():
    """The arm's column, from the frame up between the cab and the bed."""
    bind(STILL)
    X = at(SHOULDER.x, SHOULDER.y, 0)
    lathe([(0, .250), (.066, .250), (.066, .275), (.050, .282), (.050, .400), (.062, .404), (.062, .424), (.048, .430), (0, .430)], "frame", X, 48)
    bolts([(V((.056 * cos(a), .056 * sin(a), .426)), M()) for a in [2 * pi * k / 8 for k in range(8)]], "rusty", X, .0048, .006)
    box((.196, .124, .016), "rusty", at(0, SHOULDER.y, .284), .003)
    bolts([(V((x, SHOULDER.y + y, .293)), M()) for x in (-.084, .084) for y in (-.048, .048)], "steel", None, .0075, .008)
    for s in (-1, 1):                                               # (gussets)
        thin(lambda u, v: V((s * (.046 + .046 * u * (1 - .85 * v)), SHOULDER.y, .290 + .092 * v)), 6, 8, .010, "frame", grid=(1, 1), bevel=.001)
    for k in range(10):                                             # the slip rings' cage
        a = 2 * pi * k / 10
        pipe((.041 * cos(a), .041 * sin(a) + SHOULDER.y, .43), (.041 * cos(a), .041 * sin(a) + SHOULDER.y, .53), .0045, "steel", 10, lo=False)
    lathe([(0, .428), (.034, .428), (.034, .532), (0, .532)], "brass", X, 32)
    lathe([(0, .528), (.060, .528), (.060, .550), (.043, .556), (.041, .700), (.056, .706), (.056, .728), (.036, .734), (0, .734)], "frame", X, 48)
    lathe([(.044, .575), (.049, .577), (.049, .595), (.044, .597)], "rusty", X, 40, lo=False)
    for s in (-1, 1):                                               # the fork the shoulder turns in
        thin(lambda u, v: V((s * .066, SHOULDER.y + (.046 - .010 * v) * (2 * u - 1), .722 + .080 * v)), 6, 8, .009, "rusty", grid=(1, 1), bevel=.0015)
        lathe([(0, 0), (.036, 0), (.036, .007), (.020, .010), (0, .010)], "steel", M.Translation(SHOULDER + V((s * .063, 0, 0))) @ (AX if s > 0 else AX @ M.Rotation(pi, 4, "X")), 32)
        bolts([(SHOULDER + V((s * .0715, .027 * sin(a), .027 * cos(a))), M.Rotation(s * pi / 2, 4, "Y")) for a in [2 * pi * k / 6 for k in range(6)]], "rusty", None, .0045, .004)
    box((.140, .080, .012), "rusty", at(0, SHOULDER.y, .727), .003)
    wire([[V((.048, -.045, .44)), V((.075, -.055, .52)), V((.074, -.045, .62)), V((.052, -.050, .70)), V((.040, -.060, .775))]], "cable", .0060)
    wire([[V((-.045, .025, .44)), V((-.072, .030, .54)), V((-.070, .025, .66)), V((-.045, .035, .77))]], "hose", .0065)


def wheels():
    n = 0
    for y in AXLES:
        for s in (-1, 1):
            wheel(n, s, V((s * TRACK, y, WHEEL_R)), n * .9)
            n += 1


def wheel(k, side, at_, spin):
    bind(to(f"AccentWheel{k}", f"wheel{k}"), texel=1.6)
    X = M.Translation(at_) @ AX @ (M() if side > 0 else M.Rotation(pi, 4, "X")) @ M.Rotation(spin, 4, "Z")
    w, r = WHEEL_W / 2, WHEEL_R
    outline = [(r * .60, -w * .66), (r * .66, -w * .92), (r * .78, -w), (r * .90, -w * .97), (r * .965, -w * .84), (r, -w * .52), (r, w * .52),
               (r * .965, w * .84), (r * .90, w * .97), (r * .78, w), (r * .66, w * .92), (r * .60, w * .66)]
    m = len(outline) - 1

    def skin(u, v, tread=True):
        i = min(int(v * m), m - 1)
        (r0, z0), (r1, z1) = outline[i], outline[i + 1]
        t = v * m - i
        rr, z = r0 + (r1 - r0) * t, z0 + (z1 - z0) * t
        q = u * 22 + (.5 if z > 0 else 0) + .30 * sin(abs(z) / w * 2.6)
        if tread and rr > r * .905 and (q % 1 < .24 or abs(z) < w * .08):
            rr -= .0085
        return V((rr * cos(2 * pi * u), rr * sin(2 * pi * u), z))
    plate(skin, 220, m * 5, .006, "tyre", X, dn=0, bevel=0, grid=(40, [i / m for i in (0, 2, 4, 5, 6, 7, 9, 11)]), rim=False, low=lambda u, v: skin(u, v, False))
    # the pressed rim: deep, with eight round holes, its hub and nuts rusty
    dish = [(.030, .030), (.044, .030), (.050, .020), (.070, .016), (.080, .026), (.086, .040), (.094, .043), (.097, .036)]

    def rim(u, v):
        t = v * (len(dish) - 1)
        i = min(int(t), len(dish) - 2)
        a, z = (p + (q - p) * (t - i) for p, q in zip(dish[i], dish[i + 1]))
        return V((a * cos(2 * pi * u), -a * sin(2 * pi * u), z))
    plate(rim, 128, 28, .003, "rim", X, lambda u, v: math.hypot(((u * 8) % 1 - .5) * .39, (v - .415) * .85) - .088, grid=(24, 7), rim=False, reach=.007)
    lathe([(0, -.040), (.092, -.040), (.092, .002), (0, .002)], "tar", X, 32)
    lathe([(0, .0), (.036, .0), (.036, .034), (.030, .040), (.020, .043), (.019, .056), (0, .058)], "rusty", X, 36)
    bolts([(V((.040 * cos(a), .040 * sin(a), .034)), M()) for a in [2 * pi * i / 6 for i in range(6)]], "steel", X, .0056, .008)


# --------------------------------------------------------------------------- the arm

def elbow(hand):
    """CargoMotion.ElbowFor here: the joint of two equal links, bent up."""
    d = hand - SHOULDER
    m = d.length
    h = math.sqrt(max(0, UPPER ** 2 - m * m / 4))
    n = V((0, -d.z, d.y)) / m
    return SHOULDER + d / 2 + (n if n.z > 0 else -n) * h


def cheek(X, x, L, r0, r1, waist, m, holes=()):
    """A side plate of a link: round at its joints, drawn in between."""
    def f(u, v):
        z = -r0 + (L + r0 + r1) * v
        if z < 0:
            h = math.sqrt(max(0, r0 * r0 - z * z))
        elif z > L:
            h = math.sqrt(max(0, r1 * r1 - (z - L) ** 2))
        else:
            t = z / L
            h = r0 + (r1 - r0) * t - waist * sin(pi * t)
        return V((x, max(h, .0004) * (2 * u - 1), z))
    g = (lambda u, v: min(inside(f(u, v).y, f(u, v).z, c, h, min(h)) for c, h in holes)) if holes else None
    plate(f, 26, 130, .006, m, X, g=g, dn=.0006, bevel=.0012, tris=120, back=1)


def along(p, q):
    """The frame of a link from p to q as the game turns it, about x only: standing up, its -y is the front."""
    z = (q - p).normalized()
    y = z.cross(V((1, 0, 0)))
    return M(((1, 0, 0, p.x), (0, y.y, z.y, p.y), (0, y.z, z.z, p.z), (0, 0, 0, 1)))


def arm(hand=REST):
    el = elbow(hand)
    U, F = along(SHOULDER, el), along(el, hand)
    bind(to("ArmUpper", "upper"))
    motor(M.Translation(SHOULDER) @ AX, .045, .088)
    for s in (-1, 1):
        cheek(U, s * .050, UPPER, .044, .043, .008, "paint2" if s > 0 else "paint", [((0, z), (.012, h)) for z, h in ((.17, .045), (.34, .055), (.49, .035))])
    for z in (.11, .255, .43):
        pipe(U @ V((-.046, 0, z)), U @ V((.046, 0, z)), .011, "rusty", 18)
        for s in (-1, 1):
            bolts([(V((s * .0525, 0, z)), M.Rotation(s * pi / 2, 4, "Y"))], "steel", U, .0085, .008)
    piston(U @ V((0, .058, .06)), U @ V((0, .040, .53)), .0165)
    for z, y in ((.06, .034), (.53, .026)):
        box((.026, .052, .024), "rusty", U @ at(0, y, z), .004)
    wire([[U @ V((x, -.022, .05)), U @ V((x * 1.3, -.028, .18)), U @ V((x, -.022, .33)), U @ V((x, -.030, .50)), U @ V((x, -.046, .60))] for x in (-.012, .002)], "cable", .0055)
    wire([[U @ V((.018, -.020, .05)), U @ V((.022, -.029, .22)), U @ V((.014, -.024, .40)), U @ V((.018, -.046, .60))]], "hose", .0060)

    bind(to("ArmFore", "fore"))
    motor(M.Translation(el) @ AX, .044, .084)
    lathe([(0, -.062), (.030, -.062), (.030, .062), (0, .062)], "rusty", M.Translation(el) @ AX, 32)
    for s in (-1, 1):
        lathe([(0, 0), (.014, 0), (.014, .009), (0, .009)], "steel", M.Translation(el + V((s * .061, 0, 0))) @ (AX if s > 0 else AX @ M.Rotation(pi, 4, "X")), 6)
        cheek(F @ at(0, 0, .515), s * .0405, .105, .026, .030, .002, "rusty")
        bolts([(V((s * .0445, 0, z)), M.Rotation(s * pi / 2, 4, "Y")) for z in (.515, .550)], "steel", F, .0055, .005)
    # a box girder, thinner to the wrist; a patch where it broke
    T = [(.030, .034, .040), (.12, .034, .042), (.36, .029, .033), (.575, .024, .024)]

    def girder(u, v):
        z = .030 + .545 * v
        w, d = prof(T, z)
        a = 2 * pi * u
        c, s_ = cos(a), sin(a)
        return V((w * math.copysign(abs(s_) ** .32, s_), -d * math.copysign(abs(c) ** .32, c), z))
    plate(girder, 72, 80, .004, "paint", F, g=lambda u, v: min(math.hypot((((u * 2) % 1) - .5) * .150, (v - c) * .545) - .013 for c in (.62, .72, .82)), dn=.0008, tris=420, back=.5)
    for s in (-1, 1):
        thin(lambda u, v: V((s * (.0365 - .003 * u), (v - .5) * .058, .185 + .11 * u)), 12, 6, .003, "sheet", F, grid=(3, 2), dn=.0012)
        bolts([(V((s * .0375, y, z)), M.Rotation(s * pi / 2, 4, "Y")) for y in (-.020, .020) for z in (.195, .285)], "steel", F, .0050, .005)
    wire([[F @ V((x, -.052, -.01)), F @ V((x, -.056, .10)), F @ V((x * .8, -.044, .32)), F @ V((x * .8, -.036, .52)), F @ V((x * .6, -.034, .60))] for x in (-.010, .003)], "cable", .0050)
    for z in (.13, .34, .50):
        w, d = prof(T, z)
        thin(lambda u, v: V(((w + .005) * math.copysign(abs(sin(2 * pi * u)) ** .32, sin(2 * pi * u)), -(d + .006) * math.copysign(abs(cos(2 * pi * u)) ** .32, cos(2 * pi * u)), z + .012 * v)),
             56, 2, .002, "steel", F, grid=(28, 1))
    gripper(hand)


def gripper(hand, grip=0.0):
    """The hand hangs level under the wrist; two fingers of cut plate slide to the middle."""
    H = M.Translation(hand)
    bind(to("ArmHand", "hand"))
    motor(H @ AX, .032, .068)
    lathe([(0, 0), (.026, 0), (.030, -.008), (.030, -.020), (.022, -.026), (0, -.026)][::-1], "frame", H @ at(0, 0, -.018), 28)
    box((.186, .056, .030), "caution", H @ at(0, 0, -.052), .005)
    pipe(H @ V((-.099, -.017, -.052)), H @ V((.099, -.017, -.052)), .0050, "steel", 14)
    pipe(H @ V((-.099, .017, -.052)), H @ V((.099, .017, -.052)), .0050, "steel", 14)
    hose([hand + V(p) for p in ((0, .034, .01), (.03, .052, -.02), (.035, .044, -.045), (.03, .022, -.05))], .0075)
    for s, name in ((-1, "ArmFingerL"), (1, "ArmFingerR")):
        bind(to(name, name[3:].lower()))
        G = H @ at(s * .072 * (1 - .5 * grip), 0, -.060)
        box((.032, .070, .028), "caution", G @ at(0, 0, -.004), .004)
        for y in (-.023, .023):
            box((.026, .011, .054), "steel", G @ at(s * .003, y, -.030, ry=s * -.10), .003)
        lathe([(0, -.034), (.011, -.034), (.011, .034), (0, .034)], "rusty", G @ at(s * .005, 0, -.049) @ AY, 18)
        box((.018, .040, .050), "caution", G @ at(s * .002, 0, -.067, ry=s * .22), .003)
        box((.008, .036, .034), "rubber", G @ at(-s * .010, 0, -.069, ry=s * .22), .002)


# --------------------------------------------------------------------------- odds and ends that make it somebody's

def belongings():
    bind(STILL)
    # its left mirror on a pipe; of the right one only the stub is left
    p = beside(1, -.372, .528, 0)
    wire([[p, p + V((.045, -.010, .010)), p + V((.066, -.014, .045)), p + V((.066, -.014, .085))]], "steel", .0040)
    q = p + V((.066, -.018, .108))
    surf(lambda u, v: V(((u - .5) * .050 * (1 - .25 * abs(2 * v - 1) ** 4), 0, (v - .5) * .092 * (1 - .12 * abs(2 * u - 1) ** 3))), 12, 14, .010, "sheet", M.Translation(q) @ M.Rotation(.25, 4, "Z"), bevel=.003, lo=1.6)
    p = beside(-1, -.372, .528, 0)
    wire([[p, p + V((-.030, -.006, .006)), p + V((-.036, -.004, -.012))]], "rusty", .0040)
    # a beacon on the roof, a coil of rope, a bent aerial
    X = at(-.13, -.285, .700)
    lathe([(0, 0), (.032, 0), (.032, .010), (.026, .012), (0, .012)], "frame", X, 32)
    lathe([(.024, .010), (.024, .030), (.016, .040), (0, .043)], "brass", X, 28)
    wire([[V((.205, -.285, .655)), V((.222, -.290, .76)), V((.243, -.276, .88)), V((.272, -.235, .97))]], "steel", .0022)
    for k in range(4):
        wire([[V((-.150 + (.050 + .002 * k) * cos(2 * pi * i / 14), .030 - .006 * (k % 2), BED + .108 + (.064 + .003 * k) * sin(2 * pi * i / 14) - .012)) for i in range(16)]], "hose", .0055, 3)


def build(hand=REST):
    kit.PARTS.clear()
    materials()
    group("Cab")
    cab_shell()
    other_door()
    panes()
    face()
    bumper()
    for s in (-1, 1):
        mudguard(s, AXLES[0], "paint" if s > 0 else "paint2", .185, .170, .348, 18, 172)
    belongings()
    group("Works")
    liner()
    inwards()
    chassis()
    between()
    bed()
    post()
    wheels()
    arm(hand)
