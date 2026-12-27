"""The drone: a round enamelled vacuum cleaner of the fifties that got four motors on arms, a camera in its hose's place and a
net under its belly. Front is -y, its left +x, metres; the origin is the ball's middle, which is where the robot hovers.

The measures the game knows are DroneFlight's and DroneBuilder's: HUBS, LENS, EYE_AT, NET_AT, FEET. Change them there and here."""
import math
import random
from math import cos, pi, radians, sin

import numpy as np
from mathutils import Matrix as M, Vector as V, noise as N

from guards import kit
from guards.kit import AY, MT, bind, bolts, box, flat, frm, group, hose, lathe, mat, nd, pipe, principled, surf, wire
from nurses.stuff import bar, bump, enamel, plate, to
from workers.truck import loop, thin

BALL = .215
HUB = .42                                       # the motors stand at (+-HUB, +-HUB)
ARM_Z = .085
BLADE_Z, BLADE = .140, .180                     # the propellers' height and radius
FEET = -.358
SOCKET, LOOK = -26, -35                         # degrees: where the camera sits in the ball, and where it looks (Senses.EyePitch)
R = random.Random(11)

STILL = to("Body", "body")
HUBS = [V((HUB * (1 if k % 2 else -1), HUB * (-1 if k < 2 else 1), 0)) for k in range(4)]     # front right, front left, rear right, rear left


def way(az, el):
    """A direction from the ball's middle: az 0 is the front, + its left; el up; degrees."""
    a, e = radians(az), radians(el)
    return V((cos(e) * sin(a), -cos(e) * cos(a), sin(e)))


def dent_at(az, el):
    d = way(az, el)
    return (.013 * bump((d - way(-38, 47)).length, .16) + .006 * bump((d - way(96, -38)).length, .11)
            + .006 * bump((d - way(62, 60)).length, .30) + .005 * bump((d - way(-160, 34)).length, .26) + .005 * bump((d - way(28, 24)).length, .20))


def skin(az, el, off=0.0):
    return way(az, el) * (BALL - dent_at(az, el) + off)


def on(az, el, off=0.0, roll=0.0):
    """The frame on the ball there: z outwards, y up."""
    n = way(az, el)
    x = V((0, 0, 1)).cross(n)
    x = x.normalized() if x.length > .02 else V((1, 0, 0))
    y = n.cross(x)
    p = skin(az, el, off)
    return M(((x.x, y.x, n.x, p.x), (x.y, y.y, n.y, p.y), (x.z, y.z, n.z, p.z), (0, 0, 0, 1))) @ M.Rotation(roll, 4, "Z")


EYE_AT = way(0, SOCKET) * (BALL - .035)         # what the camera turns about
EYE = M.Translation(EYE_AT) @ on(0, LOOK).to_3x3().to_4x4()
LENS = EYE @ V((0, 0, .072))
NET_AT = V((-.030, -.02, -.200))                # what the net's tube swings about
TUBE = (V((-.048, .130, -.268)), V((-.048, -.195, -.294)))


# --------------------------------------------------------------------------- materials

def materials():
    kit.materials()
    MT["paint"] = enamel("paint", (.088, .138, .072), chips=.612, scale=1.25, dirt=1.5, rough=.40)
    MT["paint2"] = enamel("paint2", (.076, .118, .064), chips=.596, scale=1.5, dirt=1.5, rough=.44, seed=4)
    own = dict(
        chrome=dict(base=(.42, .42, .41), rough=.26, metal=.97, under=(.30, .27, .24), edge=.5, dirt=1.0, rust=.30, scale=1.5, bump=.12),
        can=dict(base=(.33, .33, .325), rough=.34, metal=.95, under=(.52, .51, .49), edge=.8, dirt=1.3, rust=.22, scale=1.6),
        blade=dict(base=(.060, .062, .064), rough=.50, under=(.20, .19, .18), bare=.2, edge=1.0, dirt=.9, second=(.11, .105, .095), cover=.44, scale=1.6),
        tip=dict(base=(.36, .115, .030), rough=.55, under=(.14, .13, .12), bare=0, edge=1.1, dirt=1.1, scale=2),
        fan=dict(base=(.145, .092, .036), rough=.52, metal=.8, under=(.34, .24, .11), edge=.9, dirt=1.4, rust=.15, scale=2),
        netted=dict(base=(.105, .078, .042), rough=.98, under=(.16, .12, .07), bare=0, edge=.3, dirt=1.5, scale=2, bump=.8, weave=True),
        brass=dict(base=(.30, .185, .072), rough=.40, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.06),
        tape=dict(base=(.33, .29, .20), rough=.8, under=(.2, .17, .12), bare=0, edge=.3, dirt=1.0, bump=.3),
        rope=dict(base=(.34, .255, .135), rough=.95, under=(.40, .32, .20), bare=0, edge=.4, dirt=1.15, second=(.18, .125, .062), cover=.46, scale=2, bump=.7, weave=True),
        lead=dict(base=(.115, .118, .125), rough=.55, metal=.75, under=(.26, .26, .27), edge=.8, dirt=1.0),
        tubes=dict(base=(.120, .062, .036), rough=.7, under=(.26, .17, .11), bare=0, edge=.9, dirt=1.2, second=(.060, .034, .022), cover=.47, scale=2))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    lit = flat("lit", (.02, .03, .03), .1)
    b = principled(lit)
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (.10, .62, .80, 1), 2.2
    MT["lit"] = lit
    weathered(MT["paint"])
    for name in ("paint", "paint2", "chrome", "can", "steel", "rubber"):
        whitewash(MT[name])


def weathered(m):
    """The ball's rust and soot where they come from: under the arms' feet, along the belt, down from the seams' screws,
    round what is screwed on; soot out of the slots; the grime of the floors it lay on, on the belly."""
    t = m.node_tree
    b, link = principled(m), t.links.new
    at = nd(t, "NewGeometry").outputs["Position"]
    xyz = nd(t, "SeparateXYZ")
    link(at, xyz.inputs[0])

    def ma(op, x, y):
        n = nd(t, "Math", operation=op, use_clamp=op != "SUBTRACT")
        for i, v in enumerate((x, y)):
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                link(v, n.inputs[i])
        return n.outputs[0]

    def ranged(f, a, z, lo=0, hi=1):
        r = nd(t, "MapRange")
        for i, v in enumerate((a, z, lo, hi)):
            r.inputs[i + 1].default_value = v
        link(f, r.inputs[0])
        return r.outputs[0]

    def noise(scale, detail, stretch=(1, 1, 1)):
        mp, n = nd(t, "Mapping"), nd(t, "TexNoise")
        mp.inputs["Scale"].default_value = stretch
        link(at, mp.inputs[0])
        link(mp.outputs[0], n.inputs[0])
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value, n.inputs["Roughness"].default_value = scale, detail, .62
        return n.outputs[0]

    def near(p, far, down=.5):
        """1 at the point, 0 `far` metres off; it reaches 1 / down times as far below."""
        d = nd(t, "VectorMath", operation="SUBTRACT")
        link(at, d.inputs[0])
        d.inputs[1].default_value = p
        s = nd(t, "VectorMath", operation="MULTIPLY")
        link(d.outputs[0], s.inputs[0])
        s.inputs[1].default_value = (1, 1, down)
        l = nd(t, "VectorMath", operation="LENGTH")
        link(s.outputs[0], l.inputs[0])
        return ranged(l.outputs["Value"], far, far * .30)
    patches, runs, grain = noise(13, 9), noise(30, 6, (1, 1, .10)), noise(60, 5)
    foot = math.degrees(math.asin(ARM_Z / BALL))
    wet = None
    spots = [(way(math.degrees(math.atan2(h.x, -h.y)), foot - 9) * BALL, far) for h, far in zip(HUBS, (.105, .080, .090, .115))]
    spots += [(way(-87, -13) * BALL, .085), (way(127, -34) * BALL, .060), (way(180, 12) * BALL, .070), (way(74, 22) * BALL, .045), (way(-38, 44) * BALL, .060)]
    for p, far in spots:
        d = near(p, far)
        wet = d if wet is None else ma("MAXIMUM", wet, d)
    belt = ranged(xyz.outputs[2], -.075, -.008)                     # from under the belt down
    below = ranged(xyz.outputs[2], -.002, -.006)
    wet = ma("MAXIMUM", wet, ma("MULTIPLY", ma("MULTIPLY", belt, below), .62))
    field = ma("ADD", ma("MULTIPLY", wet, .52), ma("ADD", ma("MULTIPLY", patches, .55), ma("MULTIPLY", runs, .30)))
    rust = ranged(field, .735, .765)
    stain = ranged(field, .60, .75, 0, .55)                         # what ran out of it, over the paint
    soot = ma("MULTIPLY", near(way(180, -22) * BALL, .150, .8), ranged(patches, .30, .62, .25, .85))
    grime = ma("MULTIPLY", ranged(xyz.outputs[2], -.095, -.205), ranged(patches, .36, .60, .15, .75))

    def over(name, f, new):
        s = b.inputs[name]
        mix = nd(t, "Mix", data_type="RGBA")
        link(f, mix.inputs[0])
        if s.links:
            link(s.links[0].from_socket, mix.inputs[6])
        else:
            v = s.default_value
            mix.inputs[6].default_value = tuple(v) if hasattr(v, "__len__") else (v, v, v, 1)
        if isinstance(new, tuple):
            mix.inputs[7].default_value = (*new, 1)
        else:
            link(new, mix.inputs[7])
        link(mix.outputs[2], s)
    brown = nd(t, "Mix", data_type="RGBA")
    link(ranged(grain, .38, .62), brown.inputs[0])
    brown.inputs[6].default_value, brown.inputs[7].default_value = (.052, .024, .013, 1), (.150, .062, .024, 1)
    for f, colour, rough in ((grime, (.050, .040, .028), .85), (soot, (.018, .017, .016), .88), (stain, (.105, .058, .028), .70), (rust, brown.outputs[2], .92)):
        over("Base Color", f, colour)
        over("Roughness", f, (rough,) * 3)
    over("Metallic", rust, (0, 0, 0))


def whitewash(m):
    """It bumps into ceilings: splashes of whitewash and a dusting of plaster on whatever looks up."""
    t = m.node_tree
    b, link = principled(m), t.links.new
    geo = nd(t, "NewGeometry")
    xyz = nd(t, "SeparateXYZ")
    link(geo.outputs["Normal"], xyz.inputs[0])

    def ranged(f, *v):
        r = nd(t, "MapRange")
        for i, x in enumerate(v):
            r.inputs[i + 1].default_value = x
        link(f, r.inputs[0])
        return r.outputs[0]

    def noise(scale, detail):
        n = nd(t, "TexNoise")
        link(geo.outputs["Position"], n.inputs[0])
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = scale, detail
        return n.outputs[0]

    def times(x, y):
        n = nd(t, "Math", operation="MULTIPLY")
        link(x, n.inputs[0])
        link(y, n.inputs[1])
        return n.outputs[0]
    up = ranged(xyz.outputs[2], .15, .75, 0, 1)
    drops = times(ranged(noise(52, 2), .665, .685, 0, .9), ranged(noise(7, 2), .46, .58, 0, 1))
    dust = times(ranged(noise(20, 9), .48, .78, 0, .55), up)
    both = nd(t, "Math", operation="MAXIMUM")
    link(times(drops, ranged(xyz.outputs[2], -.05, .35, 0, 1)), both.inputs[0])
    link(times(dust, up), both.inputs[1])
    for name, new in (("Base Color", (.36, .345, .30, 1)), ("Roughness", (.9, .9, .9, 1)), ("Metallic", (0, 0, 0, 1))):
        s = b.inputs[name]
        mix = nd(t, "Mix", data_type="RGBA")
        link(both.outputs[0], mix.inputs[0])
        if s.links:
            link(s.links[0].from_socket, mix.inputs[6])
        else:
            v = s.default_value
            mix.inputs[6].default_value = v if hasattr(v, "__len__") else (v, v, v, 1)
        mix.inputs[7].default_value = new
        link(mix.outputs[2], s)


# --------------------------------------------------------------------------- the ball

VENT = [(180, -14 - 6.2 * k) for k in range(5)]                     # the slots its air came out of


def ball_edge(az, el):
    """Above 0 where there is sheet: not under the camera's socket, not in the slots; in metres."""
    d = way(az, el)
    eye = (d.angle(way(0, SOCKET)) - .325) * BALL
    slots = 1.0
    if cos(radians(az)) < -.7:
        a = (az % 360) - 180
        for _, e in VENT:
            wide = 21 * cos(radians((e + 26) * 1.6))
            x, y = max(abs(a) - wide, 0) * cos(radians(el)), el - e
            slots = min(slots, (math.hypot(x, y) - 1.55) * radians(1) * BALL)
    return min(eye, slots)


def ball():
    bind(STILL, texel=1.15)
    for upper in (True, False):                                     # two pressed halves
        e0, e1 = (.05, 84) if upper else (-84, -.05)
        f = lambda u, v: skin(360 * u, e0 + (e1 - e0) * v)
        g = lambda u, v: ball_edge(360 * u, e0 + (e1 - e0) * v)
        plate(f, 300, 90, .003, "paint", g=g, dn=.0010, bevel=.0008, tris=1500 if upper else 1900, back=0)
    bind(STILL, texel=.3)
    thin(lambda u, v: way(150 + 60 * u, -48 + 42 * v) * (BALL - .016), 24, 14, .002, "tar", grid=(8, 5))        # dark behind the slots
    bind(STILL)
    # the halves' seams down the front and the back, with their screws
    for az, a, b in ((14, 80, 8), (180, 78, 34), (150, -10, -76), (-28, -8, -76)):
        wire([[skin(az, a + (b - a) * k / 24, .0006) for k in range(25)]], "chrome" if az == 14 else "tar", .0022, lo=False)
        bolts([(skin(az + 5 / max(.2, cos(radians(e))), e, .001), on(az, e).to_3x3().to_4x4()) for e in np.linspace(a, b, 6)[1:-1]], "rusty", None, .0050, .004)
    # the belt that holds them together: broken at the camera
    ring = lambda r, e, a0, a1, n=72: [way(a0 + (a1 - a0) * k / n, e) * r for k in range(n + 1)]
    thin(lambda u, v: way(24 + 312 * u, 3.1 * (2 * v - 1)) * (BALL + .0030), 90, 4, .003, "chrome", grid=(44, 1))
    for e in (2.6, -2.6):
        wire([ring(BALL + .0038, e, 24, 336)], "chrome", .0032, 2, tol=.0010)
    for az, big in ((31, 0), (-31, 0), (88, 1), (-92, 1), (152, 0), (-150, 0)):
        X = on(az, 0, .006)
        if big:                                                     # the two latches that opened it
            box((.030, .034, .012), "chrome", X, .003)
            box((.018, .052, .007), "can", X @ M.Translation((0, -.012, .009)) @ M.Rotation(-.12, 4, "X"), .002)
            wire([[X @ V((x, y, z)) for x, y, z in ((-.012, .014, .006), (-.012, .030, .007), (.012, .030, .007), (.012, .014, .006))]], "steel", .0024)
        else:
            box((.012, .024, .010), "can", X, .002)
            bolts([(X @ V((0, 0, .007)), X.to_3x3().to_4x4())], "steel", None, .0042, .004)
    lid()
    belly()
    odds()


def lid():
    """The lid with the handle it was carried by."""
    X = on(0, 90)
    lathe([(0, .004), (.030, .004), (.046, .000), (.052, -.0055), (.050, -.010), (0, -.010)], "chrome", X, 56, lo=32)
    bolts([(X @ V((.040 * cos(a), .040 * sin(a), .0032)), M()) for a in [2 * pi * k / 6 for k in range(6)]], "steel", None, .0040, .0035)
    H = X @ M.Rotation(.35, 4, "Z")
    for s in (-1, 1):
        box((.014, .012, .018), "can", H @ M.Translation((s * .027, 0, .010)), .002)
    wire([[H @ V((x, 0, z)) for x, z in ((-.027, .014), (-.026, .026), (-.012, .0315), (.012, .0315), (.026, .026), (.027, .014))]], "rubber", .0062, 5, tol=.0012)


def belly():
    X = on(0, -90)
    lathe([(0, .010), (.044, .010), (.060, .004), (.062, -.012), (0, -.012)], "steel", X, 48, lo=26)
    bolts([(X @ V((.050 * cos(a), .050 * sin(a), .0085)), M()) for a in [2 * pi * k / 8 + .2 for k in range(8)]], "rusty", None, .0045, .005)


def odds():
    """What was repaired, and what is left of the vacuum cleaner."""
    # a patch over a hole in its right side
    f = lambda u, v: skin(-104 + 34 * u, -42 + 25 * v, .0035 + .0015 * sin(5 * u + 3 * v))
    g = lambda u, v: .5 - max(abs(u - .5), abs(v - .5)) - (.06 if u + v < .16 else 0) + .008 * N.noise(V((u * 9, v * 9, 2)))
    plate(f, 50, 40, .0022, "sheet", g=g, dn=.0014, tris=150, back=0)
    bolts([(f(u, v), on(-104 + 34 * u, -42 + 25 * v).to_3x3().to_4x4()) for u, v in ((.08, .1), (.5, .07), (.92, .1), (.93, .9), (.5, .93), (.07, .9))], "steel", None, .0052, .005)
    # the maker's plate: a comet
    P = on(74, 33, .0025)
    lathe([(0, .0022), (.030, .0022), (.0315, 0), (.030, -.004), (0, -.004)], "chrome", P @ M.Diagonal((1.25, .72, 1, 1)), 40, lo=22)
    for k in range(3):
        bar((.030 - .006 * k, .0024, .002), "tar", P @ M.Translation((-.009 + .003 * k, -.006 + .006 * k, .0030)), .0004)
    lathe([(0, .0044), (.0055, .0040), (.0062, .002), (0, .002)], "brass", P @ M.Translation((.016, .002, 0)), 16, lo=False)
    # where its hose went in: a stub of it is left, torn
    S = on(180, 21, -.004)
    lathe([(0, 0), (.040, 0), (.040, .010), (.033, .014), (.031, .040), (.027, .042), (.026, .012), (0, .012)], "chrome", S, 44, lo=26)
    bolts([(S @ V((.0365 * cos(a), .0365 * sin(a), .0115)), S.to_3x3().to_4x4()) for a in [2 * pi * k / 5 + .5 for k in range(5)]], "steel", None, .0036, .0035)
    hose([S @ V(p) for p in ((0, 0, .015), (0, 0, .050), (-.006, -.018, .085), (-.012, -.052, .100), (-.014, -.082, .097))], .0245, "rubber", step=.0050)
    lathe([(.0250, 0), (.0275, .001), (.0275, .010), (.0250, .011)], "steel", S @ M.Translation((0, 0, .034)), 28, lo=False)
    end, before = S @ V((-.014, -.082, .097)), S @ V((-.013, -.070, .099))
    lathe([(0, 0), (.021, 0), (.0215, .004), (0, .0041)], "tar", frm(before, end) @ M.Translation((0, 0, (end - before).length - .002)), 20)
    # its cord, wound on a hook, the plug hanging
    C = on(127, -24, .012)
    box((.026, .012, .012), "can", C @ M.Translation((0, .034, -.004)), .002)
    wire([[C @ V(((.030 + .003 * sin(3.1 * k / 20)) * sin(2 * pi * k / 20), .008 + (.036 + .004 * sin(1.7 * k / 20)) * cos(2 * pi * k / 20), .003 + .0055 * ((k / 20) % 3) + .002 * sin(k))) for k in range(82)]], "cable", .0036, 3, tol=.0012)
    a = C @ V((.002, .044, .010))
    down = [a, a + V((.012, .012, -.03)), a + V((.016, .014, -.085)), a + V((.014, .012, -.135))]
    wire([down], "cable", .0036, 4, tol=.0012)
    Q = frm(down[-1], down[-1] + V((-.002, .004, -.03)))
    lathe([(0, -.004), (.006, -.004), (.0095, .004), (.0145, .014), (.0150, .026), (0, .026)], "keyd", Q, 24, lo=12)
    for s in (-1, 1):
        pipe(Q @ V((s * .0062, 0, .024)), Q @ V((s * .0062, 0, .045)), .0026, "brass", 10)
    # an aerial
    p = skin(-150, 52, .001)
    lathe([(0, -.004), (.010, -.004), (.009, .008), (.004, .014), (0, .014)], "rubber", on(-150, 52), 20)
    wire([[p + way(-150, 62) * .010, p + way(-150, 75) * .09, p + way(-150, 72) * .175]], "steel", .0022, 6, tol=.002)


# --------------------------------------------------------------------------- the camera

def ring(points, m, X, n=44, th=.0015, bevel=.0006):
    """A turned shell, open inside: the profile (r, z)."""
    def f(u, v):
        k = v * (len(points) - 1)
        i = min(int(k), len(points) - 2)
        r, z = (a + (b - a) * (k - i) for a, b in zip(points[i], points[i + 1]))
        return V((r * cos(-2 * pi * u), r * sin(-2 * pi * u), z))
    rows = [k / (len(points) - 1) for k in range(len(points))]
    thin(f, 72, 6 * (len(points) - 1), th, m, X, grid=(n, rows), bevel=bevel)


def camera():
    bind(STILL, texel=1.4)
    F = M.Translation(way(0, SOCKET) * BALL) @ on(0, SOCKET).to_3x3().to_4x4()
    ring([(.064, -.030), (.0635, .004), (.068, .013), (.077, .0125), (.088, .001), (.0935, -.012), (.094, -.026)], "chrome", F)
    ring([(.004, -.090), (.045, -.072), (.0655, -.028)], "tar", F, 24)
    bolts([(F @ V((.0825 * cos(a), .0825 * sin(a), .0078)), F.to_3x3().to_4x4() @ M.Rotation(a, 4, "Z") @ M.Rotation(.75, 4, "Y")) for a in [2 * pi * (k + .5) / 10 for k in range(10) if k != 6]], "steel", None, .0052, .006)
    bind(to("EyeBall", "eyeball"), texel=1.5)
    T = [(.060 * sin(a), -.060 * cos(a)) for a in np.linspace(.9, 2.45, 10)]
    lathe([(0, T[0][1]), *T, (0, T[-1][1])], "frame", EYE, 48, lo=28)
    ring([(.0425, .030), (.0430, .056), (.0500, .062), (.0520, .066), (.0520, .098), (.0500, .1005), (.0475, .098), (.0455, .078), (.0385, .071)], "can", EYE, 40)
    for z in (.072, .080):
        wire([[EYE @ V((.0522 * cos(2 * pi * i / 40), .0522 * sin(2 * pi * i / 40), z)) for i in range(42)]], "frame", .0018, 2, lo=False)
    for k in range(3):
        a = 2 * pi * k / 3 + pi / 2
        X = EYE @ M.Rotation(a, 4, "Z") @ M.Translation((.0535, 0, .090))
        box((.005, .012, .010), "brass" if k == 0 else "frame", X, .001)
    wire([[EYE @ V(p) for p in ((.020, .050, .070), (.026, .062, .045), (.022, .056, .015), (.010, .040, -.010))]], "cableb", .0030, 5, tol=.0015)
    # (one crack across the hood's glass ring was closed with tape)
    thin(lambda u, v: V((.0533 * cos(2.0 + .75 * u), .0533 * sin(2.0 + .75 * u), .070 + .026 * v)), 14, 4, .0008, "tape", EYE, grid=(7, 1), dn=.0006)
    bind(to("Eye", "eye"))
    lathe([(0, .060), (.0390, .060), (.0375, .067), (.028, .073), (.014, .0765), (0, .0775)], "lit", EYE, 44, lo=30)


# --------------------------------------------------------------------------- arms, motors, propellers

def arms():
    for k, hub in enumerate(HUBS):
        bind(STILL, texel=1.1)
        d = hub.normalized()
        side = d.cross(V((0, 0, 1)))
        p = lambda r, z=0.0, s=0.0: d * r + V((0, 0, ARM_Z + z)) + side * s
        az = math.degrees(math.atan2(d.x, -d.y))
        root = on(az, math.degrees(math.asin(ARM_Z / BALL)))
        A = frm(p(.190), p(.60), (0, 0, 1))                         # z along the arm
        # the foot of the arm: a plate on the ball, and a cage of ribs down to the collar
        lathe([(0, .004), (.043, .004), (.047, -.002), (.047, -.010), (0, -.010)], "rusty", root, 40, lo=22)
        bolts([(root @ V((.038 * cos(a), .038 * sin(a), .0045)), root.to_3x3().to_4x4()) for a in [2 * pi * i / 6 + .5 for i in range(6)]], "steel", None, .0044, .004)
        for i in range(6):
            a = 2 * pi * i / 6
            q = [root @ V((.034 * cos(a), .034 * sin(a), .002)), A @ V((.040 * cos(a), .040 * sin(a), .040)), A @ V((.030 * cos(a), .030 * sin(a), .064)), A @ V((.0245 * cos(a), .0245 * sin(a), .078))]
            wire([q], "rusty", .0044, 4, tol=.0015)
        lathe([(.018, .068), (.029, .068), (.030, .072), (.030, .086), (.028, .090), (.018, .090)], "rusty", A, 32, lo=18)
        if k == 2:                                                  # this one broke: a length of its own chrome wand is in its place
            pipe(p(.20), p(.400), .0170, "chrome", 28, lo=14)
            lathe([(.016, 0), (.0225, .002), (.0225, .030), (.0205, .034), (.016, .034)], "can", frm(p(.375), p(.5)), 28, lo=14)
            pipe(p(.400), p(.560), .0150, "chrome", 28, lo=14)
            wrapped(p(.300), p(.352), .0185)
        else:
            lathe([(0, 0), (.0225, 0), (.0225, .02), (.0190, .345), (0, .345)], "paint2", frm(p(.215), p(.6)), 32, lo=16)
            for r in (.33, .47):
                lathe([(.018, 0), (.0238, .001), (.0238, .010), (.018, .011)], "steel", frm(p(r), p(.6)), 28, lo=False)
        # its cables run under the arm, held by clips
        n = {0: ("cable", "cableb"), 1: ("cable", "cableg"), 2: ("cable", "cableb", "cableg"), 3: ("cable",)}[k]
        for i, m in enumerate(n):
            s = (i - (len(n) - 1) / 2) * .0085
            sag = -.030 if (k, i) == (3, 0) else 0
            wire([[p(.205, -.040, s), p(.250, -.030, s), p(.330, -.0255, s), p(.400, -.026 + sag, s * 1.3), p(.470, -.0245, s), p(.535, -.026, s), p(.560, -.036, s)]], m, .0036, 5, tol=.0015)
        motor_pod(k, V((hub.x, hub.y, 0)), d)
        propeller(k, V((hub.x, hub.y, 0)))


def wrapped(a, b, r, m="tape", turns=4):
    X, L = frm(a, b), (V(b) - V(a)).length
    f = lambda u, v: V(((r + .0012 * ((u * turns) % 1) + .0006 * sin(9 * u)) * cos(2 * pi * u * turns), (r + .0012 * ((u * turns) % 1)) * sin(2 * pi * u * turns), L * (u * .78 + .22 * v)))
    surf(f, 26 * turns, 3, .0009, m, X, dn=.0008, bevel=0, lo=False)
    low = [(r * .9, -.001), (r + .0012, 0), (r + .0022, L * .5), (r + .0012, L), (r * .9, L + .001)]
    ring(low, m, X, 14, .001)


def motor_pod(k, c, d):
    X = M.Translation(c)
    lathe([(0, .050), (.050, .050), (.055, .054), (.055, .066), (.050, .069), (0, .069)], "rusty", X, 48, lo=24)
    lathe([(0, .068), (.0475, .068), (.0480, .072), (.0480, .100), (.0450, .106), (.030, .109), (.018, .110), (.016, .116), (0, .116)], "can", X, 48, lo=24)
    for i in range(14):                                             # its windings show between the ribs
        a = 2 * pi * i / 14
        box((.0025, .0075, .018), "gold", X @ M.Rotation(a, 4, "Z") @ M.Translation((.0480, 0, .086)), .0008, lo=False)
    bolts([(X @ V((.0385 * cos(a), .0385 * sin(a), .1068)), M()) for a in [2 * pi * i / 4 + .4 for i in range(4)]], "steel", None, .0036, .0035)
    # the peg it stood on before it could fly
    q = c + d * .022 + V((0, 0, -.108))
    lathe([(0, 0), (.0185, 0), (.0180, .006), (.0135, .140), (.0125, .148), (0, .148)], "paint2" if k != 2 else "chrome", frm(c + V((0, 0, .052)) + d * .004, q), 26, lo=13)
    lathe([(0, 0), (.0150, .001), (.0155, .010), (.0125, .013), (0, .013)], "rusty", frm(q + (c - q).normalized() * .012 + V((0, 0, 0)), q + (q - c).normalized() * .01), 22, lo=12)
    # the wire guard; one was bent by a wall
    bent = lambda a, z: .078 - (.019 * bump(math.atan2(sin(a - 3.6), cos(a - 3.6)), .42) if k == 1 else 0) + (.002 if z > .08 else 0)
    point = lambda a, z: c + V((bent(a, z) * cos(a), bent(a, z) * sin(a), z - (.010 * bump(math.atan2(sin(a - 3.6), cos(a - 3.6)), .5) if k == 1 and z > .08 else 0)))
    for z in (.058, .112):
        wire([[point(2 * pi * i / 40, z) for i in range(42)]], "steel", .0025, 2, tol=.0010)
    for i in range(6):
        a = 2 * pi * i / 6 + .26
        wire([[c + V((.050 * cos(a), .050 * sin(a), .058)), point(a, .058), point(a, .075), point(a, .112)]], "steel", .0023, 4, tol=.0010)


def propeller(k, c):
    bind(to(f"Rotor{k}", f"rotor{k}"), texel=1.0)
    X = M.Translation(c)
    lathe([(0, .110), (.0100, .110), (.0100, .128), (.0190, .130), (.0190, .146), (.0140, .150), (0, .150)], "frame", X, 32, lo=16)
    lathe([(0, .148), (.0130, .148), (.0135, .154), (.0110, .163), (.0055, .169), (0, .170)], "chrome", X, 32, lo=16)
    spin = 1 if k in (0, 3) else -1                                 # neighbours turn against each other
    fan = k == 2                                                    # (this one's came off a table fan)
    n = 3 if fan else 2
    for i in range(n):
        B = X @ M.Rotation(2 * pi * i / n + .7 * k + .3, 4, "Z")
        r1 = .150 if fan else BLADE

        def f(u, v, tip=False):
            r = .012 + (r1 - .012) * u
            w = .5 * (.030 + .050 * math.sin(pi * min(1, u * .62 + .12)) ** 1.5) if fan else .5 * (.016 + .025 * bump(u - .30, .26) + .010 * (1 - u))
            w *= math.sqrt(max(0.0, 1 - max(0, (u - .86) / .14) ** 2)) * .92 + .08
            twist = spin * radians(24 - 15 * u) if not fan else spin * radians(26 - 8 * u)
            x = (2 * v - 1) * w
            camber = .10 * w * (1 - (2 * v - 1) ** 2)
            return V((r, x * cos(twist) - (0 if fan else spin * .006 * u), BLADE_Z + x * sin(twist) + camber + .010 * u * u))
        torn_off = (lambda u, v: .965 - u - .05 * abs(N.noise(V((v * 6, 3, 1)))) - .10 * max(0, v - .5)) if (k, i) == (1, 1) else None
        if torn_off:                                                # (a tip knocked off)
            plate(lambda u, v: f(u * .97, v), 60, 14, .0024, "blade", B, g=torn_off, dn=.0002, bevel=.0008, tris=110, back=1)
        else:
            cut = 1.0 if fan else .90
            thin(lambda u, v: f(u * cut, v), 50, 12, .0024, "fan" if fan else "blade", B, grid=(12, 3), bevel=.0008)
            if not fan:
                thin(lambda u, v: f(cut + (1 - cut) * u, v), 12, 12, .0024, "tip", B, grid=(4, 3), bevel=.0008)


# --------------------------------------------------------------------------- legs, the net

def legs():
    bind(STILL)
    feet = {}
    for sx in (-1, 1):
        for sy in (-1, 1):
            az = (50 if sy < 0 else 130) * sx
            top_, foot = skin(az, -46), V((sx * .178, sy * .160, FEET + .015))
            feet[sx, sy] = top_, foot
            X = on(az, -46)
            lathe([(0, .006), (.016, .006), (.021, .001), (.022, -.008), (0, -.008)], "chrome", X, 32, lo=16)
            if (sx, sy) == (-1, 1):                                 # one leg is a stick
                lathe([(0, 0), (.0092, 0), (.0102, .07), (.0088, (foot - top_).length), (0, (foot - top_).length)], "wood", frm(top_, foot), 14, lo=9)
                wrapped(top_.lerp(foot, .10), top_.lerp(foot, .38), .0112, "gauze", 4)
            else:
                pipe(top_, foot, .0082, "frame", 20, lo=9)
                lathe([(0, 0), (.0118, 0), (.0118, .020), (.0100, .024), (0, .024)], "rusty", frm(top_, foot), 20, lo=False)
            lathe([(.015 * sin(a), -.015 * cos(a)) for a in np.linspace(0, pi, 11)], "rubber", M.Translation(foot), 24, lo=18)
    (a, b), (c, d) = feet[1, -1], feet[1, 1]                        # a strut between the left ones
    pipe(a.lerp(b, .80), c.lerp(d, .80), .0055, "frame", 16)


def net():
    """A tube on two hangers under the belly with a bottle that blows; the net is rolled round it, and gone once thrown."""
    a, b = TUBE
    L = (b - a).length
    X = frm(a, b, (0, 0, 1))
    P = lambda r, t, z: X @ V((r * cos(t), r * sin(t), z))
    bind(to("Launcher", "launcher"), texel=1.1)
    lathe([(0, 0), (.0250, 0), (.0265, .003), (.0265, L - .002), (.0250, L), (.0205, L), (.0200, L - .050), (0, L - .050)], "tubes", X, 36, lo=18)
    ring([(.0200, L - .006), (.0205, L + .001), (.0275, L + .001), (.0290, L - .004), (.0290, L - .014), (.0262, L - .016)][::-1], "steel", X, 30, bevel=0)
    lathe([(0, -.012), (.016, -.012), (.020, -.006), (.028, -.002), (.028, .016), (.025, .019), (0, .019)], "steel", X, 32, lo=16)
    plate_ = NET_AT + V((0, 0, .003))
    box((.058, .150, .008), "steel", M.Translation(plate_), .002)
    bolts([(plate_ + V((x, y, -.005)), M()) for x in (-.020, .020) for y in (-.062, .062)], "rusty", None, .0050, .005)
    for z in (.026, L - .030):
        c = X @ V((0, 0, z))
        lathe([(.0258, z - .007), (.0300, z - .006), (.0300, z + .006), (.0258, z + .007)], "rusty", X, 32, lo=16)
        for s in (-1, 1):
            q = V((plate_.x + s * .016, max(-.090, min(.050, c.y)), plate_.z))
            wire([[q, V((c.x + s * .026, c.y, (q.z + c.z) / 2 + .004)), V((c.x + s * .0285, c.y, c.z + .004))]], "steel", .0034, 4, tol=.0012)
    # the bottle
    p, q = V((.022, .085, -.250)), V((.022, -.070, -.258))
    B, H = frm(p, q, (0, 0, 1)), (q - p).length
    lathe([(0, 0), (.014, .001), (.022, .007), (.0245, .016), (.0245, H - .024), (.020, H - .010), (.010, H - .003), (.0090, H + .010), (0, H + .010)], "chrome", B, 36, lo=18)
    lathe([(.0243, .045), (.0256, .046), (.0256, .064), (.0243, .065)], "red", B, 36, lo=False)
    lathe([(0, H + .006), (.0125, H + .006), (.0125, H + .018), (0, H + .018)], "brass", B, 18)
    for z in (.030, H - .040):
        c = B @ V((0, 0, z))
        lathe([(.0243, z - .005), (.0268, z - .004), (.0268, z + .004), (.0243, z + .005)], "steel", B, 32, lo=False)
        wire([[c + V((0, 0, .020)), V((c.x - .010, c.y, -.215)), V((plate_.x + .024, c.y, plate_.z))]], "steel", .0034, 4, tol=.0012)
    wire([[B @ V((0, 0, H + .014)), B @ V((.004, .006, H + .038)), B @ V((-.030, .020, H + .020)), V((-.040, .02, -.226)), V((-.040, .110, -.232)), X @ V((0, .004, -.020)), X @ V((0, 0, -.008))]], "cable", .0042, 6, tol=.0015)
    rolled(X, P, L)


def rolled(X, P, L):
    bind(to("Net", "net"), texel=1.3)
    z0, z1 = .044, L - .074
    lump = lambda t, z: .0450 + .0040 * sin(3 * t + 20 * z) * sin(31 * z) + .0025 * N.noise(V((2 * cos(t), 2 * sin(t), z * 26)))
    prof_ = lambda z: math.sqrt(max(0.0, 1 - (abs((z - z0) / (z1 - z0) * 2 - 1)) ** 7))
    skin_ = lambda u, v: P(.026 + (lump(-2 * pi * u, z0 + (z1 - z0) * v) - .026) * prof_(z0 + (z1 - z0) * v), -2 * pi * u, z0 + (z1 - z0) * v)
    thin(skin_, 72, 60, .002, "netted", grid=(18, [0, .04, .12, .3, .5, .7, .88, .96, 1]), dn=.0012, reach=.0072)
    # the meshes: cords wound both ways round the roll, knotted where they cross
    n, long = 9, z1 - z0 - .012
    lift = lambda a, z, o: P(.0262 + (lump(a, z) + o - .026) * prof_(z), a, z)
    slope = 2 * pi / .125                                           # radians a metre: a cord goes once round in 12.5 cm
    for s in (-1, 1):
        for k in range(n):
            pts = [lift(s * (2 * pi * k / n + slope * long * i / 40) + .12 * sin(9 * i + k), z0 + .006 + long * i / 40, .0022 + .0008 * s) for i in range(41)]
            wire([pts], "rope", .0024, 2, lo=False)
    knots = kit.bmesh.new()
    for k in range(n):
        for m in range(-n, 3 * n):
            z = (2 * pi * (m - k) / n) / (2 * slope)                # (a cord each way meets there)
            if .004 < z < long - .004:
                kit.bmesh.ops.create_icosphere(knots, subdivisions=1, radius=.0046, matrix=M.Translation(lift(2 * pi * k / n + slope * z, z0 + .006 + z, .0026)))
    kit.put(knots, "rope", None, 0)
    # its edge rope, coiled at the muzzle's end
    coil = []
    for i in range(150):
        t = 2 * pi * i / 34
        coil.append(P(.0405 + .0060 * sin(t * .77) + .002 * sin(t * 2.3), t, z1 - .010 + .024 * (.5 + .5 * sin(t * .23)) + .004 * sin(t * 1.9)))
    wire([coil], "rope", .0052, 2, tol=.0022)
    # the leads that spread it in the air
    low = V((0, 0, -1))
    for z, dx, deep in ((.075, -.014, .012), (.130, .006, .019), (.185, -.010, .008), (z1 + .012, .012, .016)):
        c = X @ V((0, 0, z))
        q = c + V((dx, 0, -.040 - deep))
        q.z = max(q.z, FEET + .012)
        wire([[c + V((-.036 if dx < 0 else .036, 0, -.018)), c + V((dx * 1.9, .003, -.041)), q + V((0, 0, .006))]], "rope", .0026, 4, tol=.0015)
        lathe([(0, -.012), (.006, -.011), (.0095, -.005), (.0095, .003), (.005, .009), (0, .010)], "lead", M.Translation(q), 20, lo=14)


def build():
    materials()
    group("Drone")
    ball()
    camera()
    arms()
    legs()
    net()
