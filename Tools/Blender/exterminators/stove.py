"""The exterminator: a white Soviet gas stove on trolley wheels, a red gas cylinder strapped to its right side and a gas mask for a face.
Front is -y, its left +x, metres; z = 0 is the floor.

The gas is no part of the model: the game makes it. What the game moves (StovePressure, StoveBody), and about what: Mask (turns about z and tips about x at MASK_AT),
Door (about x at DOOR_AT, its top comes forward), CapA..CapD (up from CAPS by at most CAP_LIFT), NeedleA and NeedleB (about y at GAUGES),
HoseA and HoseB (sway about ROOTS), AccentWheel0..3 (about x at WHEELS). Change them there and here."""
import math
import random
from math import cos, pi, radians, sin

import numpy as np
from mathutils import Matrix as M, Vector as V, noise as N

from guards import kit
from guards.kit import AX, AY, MT, at, bind, bolts, box, flat, frm, group, hose, lathe, mat, motor, nd, pipe, principled, wire
from nurses.stuff import bar, bump, enamel, plate, prof, to
from workers.truck import _round, frame, inside, loop, thin

NAME = "Exterminator"
SIZE = 1.0
OX = .050                                       # the stove stands a little to its left: the cylinder needs the room
W, D = .290, .262                               # the stove's half width and half depth
LOW, HIGH, HOB = .240, .905, .948               # its sill, its top edge, the floor of the hob
OVEN = ((OX, .617), (.218, .150), .012)         # the hole behind the door
BACK = ((OX + .050, .585), (.150, .130), .020)  # the hole in its back, the cover lost
DOOR_AT = V((OX, -.272, .446))
DOOR = ((OX, .617), (.262, .168), .014)
MASK_AT = V((OX, .150, 1.105))
FACE = M.Translation((OX, .020, 1.262)) @ M.Rotation(radians(-5), 4, "Y") @ M.Rotation(radians(5), 4, "X") @ M.Scale(1.12, 4)
CAPS = {"CapA": V((OX - .138, -.128, .966)), "CapB": V((OX + .138, -.128, .966)), "CapC": V((OX - .138, .108, .966)), "CapD": V((OX + .138, .108, .966))}
CAP_LIFT = .012
TANK, TANK_R = V((-.367, .000, .246)), .117
GAUGES = {"NeedleA": V((-.424, -.050, 1.172)), "NeedleB": V((-.308, -.050, 1.160))}
ROOTS = {"HoseA": V((-.277, .196, .872)), "HoseB": V((.377, .130, .842))}
WHEELS = [V((-.330, -.24, .100)), V((.268, -.24, .096)), V((-.330, .24, .092)), V((.402, .24, .125))]
# How far the game moves them (Scripts/Core/Enemies/StovePressure.cs has the same numbers: change them together), degrees: the mask turns either
# way, nods down, tips back; the door opens; a hose leans forward or back, and to a side; a cap tilts as it hops
TURN, NOD, TIP, OPEN, REACH, SWAY, TILT = 32, 11, 14, 72, 9, 5, 8
NEEDLES = {"NeedleA": (-160, 88), "NeedleB": (-105, 142)}       # from how they stand, clockwise as one reads the gauge
R = random.Random(3)

STILL = to("Body", "body")
DARK = .35


def baked_with(p):
    """What moves over something is not baked with it."""
    return str(p.bind)


def check(c):
    """Every motion of the game to its limits (rigid_build.py)."""
    still = ["Body", "Door", *(f"AccentWheel{k}" for k in range(4)), *GAUGES]
    near = lambda p, r: lambda q: (q - p).length < r
    for z in range(-TURN, TURN + 1, 8):
        for x in (-TIP, -7, 0, 5, NOD):
            X = c.about(MASK_AT, z, "Z") @ c.about(MASK_AT, x, "X")
            for part in ("Mask", "Eye"):
                c.cut("looks", part, X, [*still, *CAPS], near(MASK_AT, .060))
                for hose_ in ROOTS:                                 # (it never looks up at a hose that leans over it: both at their worst)
                    for s in (-1, 1):
                        c.cut("looks", part, X, {hose_: c.about(ROOTS[hose_], REACH * s, "X") @ c.about(ROOTS[hose_], SWAY * (1 if hose_ == "HoseA" else -1), "Y")})
    for a in (2, 5, 10, 20, 30, 40, 50, 60, 66, OPEN):
        c.cut("opens", "Door", c.about(DOOR_AT, a, "X"), ["Body", "AccentWheel0", "AccentWheel1"], lambda q: math.hypot(q.y - DOOR_AT.y, q.z - DOOR_AT.z) < .016)
    for n, p in CAPS.items():
        for up in (.3, .6, 1):
            for a in range(0, 360, 45):
                X = M.Translation((0, 0, CAP_LIFT * up)) @ M.Translation(p) @ M.Rotation(radians(TILT * up), 4, V((cos(radians(a)), sin(radians(a)), 0))) @ M.Translation(-p)
                c.cut("hops", n, X, ["Body", "Mask"])
    for n, p in ROOTS.items():
        for x in (-REACH, 0, REACH):
            for y in (-SWAY, 0, SWAY):
                c.cut("sways", n, c.about(p, x, "X") @ c.about(p, y, "Y"), ["Body", *GAUGES], near(p, .045))
    for n, (lo, hi) in NEEDLES.items():
        for a in range(lo, hi + 1, 8):
            c.cut("points", n, c.about(GAUGES[n], a, "Y"), ["Body"], near(GAUGES[n], .010))
    for k, p in enumerate(WHEELS):
        for a in range(0, 360, 15):
            c.cut("rolls", f"AccentWheel{k}", c.about(p, a, "X"), ["Body", "Door"], lambda q: math.hypot(q.y - p.y, q.z - p.z) < .030)


# --------------------------------------------------------------------------- materials

def materials():
    kit.materials()
    MT["white"] = enamel("white", (.56, .54, .475), chips=.632, scale=1.1, dirt=.85, rough=.20, seed=2)
    MT["white2"] = enamel("white2", (.53, .51, .45), chips=.615, scale=1.3, dirt=.90, rough=.22, seed=5)
    MT["edging"] = enamel("edging", (.012, .012, .013), chips=.600, scale=1.9, dirt=.7, rough=.20, seed=8)
    MT["olive"] = enamel("olive", (.080, .088, .034), chips=.600, scale=2.0, dirt=1.1, rough=.45, seed=4)
    MT["tank"] = enamel("tank", (.290, .019, .013), chips=.592, scale=1.7, dirt=1.15, rough=.36, seed=3)
    MT["tank2"] = enamel("tank2", (.170, .016, .012), chips=.610, scale=1.5, dirt=1.2, rough=.50, seed=6)
    MT["lever"] = enamel("lever", (.300, .024, .014), chips=.585, scale=3.0, dirt=1.0, rough=.40, seed=1)
    own = dict(
        chrome=dict(base=(.42, .42, .41), rough=.25, metal=.97, under=(.30, .27, .24), edge=.5, dirt=1.0, rust=.30, bump=.12),
        cast=dict(base=(.030, .029, .028), rough=.62, metal=.35, under=(.30, .28, .26), edge=1.0, dirt=1.2, second=(.075, .046, .030), cover=.40, rust=.62, bump=.6),
        alloy=dict(base=(.27, .265, .25), rough=.50, metal=.85, under=(.48, .47, .45), edge=.8, dirt=1.6, second=(.12, .10, .08), cover=.44, bump=.4),
        soot=dict(base=(.030, .026, .023), rough=.9, under=(.12, .10, .08), bare=0, edge=.7, dirt=1.2, second=(.075, .050, .034), cover=.43, bump=.5),
        copper=dict(base=(.34, .135, .066), rough=.36, metal=.92, under=(.60, .31, .18), edge=.7, dirt=1.2, second=(.135, .062, .036), cover=.46, bump=.15),
        solder=dict(base=(.36, .355, .33), rough=.45, metal=.85, under=(.5, .5, .48), edge=.4, dirt=1.2, bump=.6),
        brass=dict(base=(.30, .185, .072), rough=.38, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.05),
        bakelite=dict(base=(.032, .019, .014), rough=.30, under=(.13, .085, .06), bare=0, edge=.7, dirt=.9, bump=.12),
        gum=dict(base=(.205, .190, .138), rough=.60, under=(.31, .29, .22), bare=0, edge=.35, dirt=1.15, second=(.118, .108, .080), cover=.455, scale=1.5, bump=.40),
        patch=dict(base=(.062, .048, .038), rough=.85, under=(.16, .12, .09), bare=0, edge=.8, dirt=1.2, second=(.095, .080, .060), cover=.45, scale=2, bump=.5),
        cloth2=dict(base=(.118, .112, .070), rough=.95, under=(.20, .185, .13), bare=0, edge=.6, dirt=1.3, second=(.070, .064, .040), cover=.46, scale=1.6, bump=.7, weave=True),
        web=dict(base=(.150, .128, .080), rough=.92, under=(.24, .21, .15), bare=0, edge=.6, dirt=1.2, second=(.075, .064, .042), cover=.45, scale=2, bump=.7, weave=True),
        tyre=dict(base=(.030, .029, .028), rough=.85, under=(.09, .08, .07), bare=0, edge=.9, dirt=1.0, second=(.085, .072, .056), cover=.43, bump=.4),
        tyre2=dict(base=(.150, .142, .125), rough=.80, under=(.07, .062, .053), bare=0, edge=.9, dirt=1.3, second=(.070, .062, .050), cover=.45, bump=.4),
        tape=dict(base=(.33, .29, .20), rough=.8, under=(.2, .17, .12), bare=0, edge=.3, dirt=1.2, bump=.3))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    MT["glass"] = flat("glass", (.012, .015, .016), .07)
    MT["dial"] = flat("dial", (.52, .49, .40), .35)
    MT["mark"] = flat("mark", (.015, .014, .013), .5)
    MT["scarlet"] = flat("scarlet", (.36, .020, .012), .45)
    MT["lit"] = flat("lit", (.02, .03, .03), .1)
    b = principled(MT["lit"])
    b.inputs["Emission Color"].default_value = (.045, .36, 1.0, 1)
    t = MT["lit"].node_tree                                         # (a lamp behind thick glass: bright in the middle)
    look, dim = nd(t, "LayerWeight"), nd(t, "MapRange")
    look.inputs["Blend"].default_value = .5
    for i, v in enumerate((.0, .75, 1.7, .35)):
        dim.inputs[i + 1].default_value = v
    t.links.new(look.outputs["Facing"], dim.inputs[0])
    t.links.new(dim.outputs[0], b.inputs["Emission Strength"])


# --------------------------------------------------------------------------- sheets

def outline(c, h, r, n=7, step=.022):
    """A rounded rectangle in the plan as a closed row of points with their ways out, close together at the corners."""
    P = [V(p) for p in frame(c, h, r, n)]
    out = []
    for i, p in enumerate(P):
        q, turn = P[(i + 1) % len(P)], pi / 2 * (i // n + (i % n) / (n - 1))
        a = V((cos(turn), sin(turn)))
        out.append((p, a))
        if i % n == n - 1:
            k = int((q - p).length / step)
            out += [(p.lerp(q, j / k), a) for j in range(1, k)]
    return out + out[:1]


def along(row, u):
    k = min(max(u, 0), 1) * (len(row) - 1)
    i = min(int(k), len(row) - 2)
    (p, a), (q, b) = row[i], row[i + 1]
    p, a = p.lerp(q, k - i), a.lerp(b, k - i).normalized()
    return V((p.x, p.y, 0)), V((a.x, a.y, 0))


def pressed(X, h, r, deep, m, hole=None, tris=200, round_=.012, dn=.0008, back=.4, knock=None):
    """A pressed front: a sheet in the plane x, z looking to -y with rolled edges and side walls `deep` back; hole: (c, h, r)."""
    def f(u, v):
        x, z = (2 * u - 1) * h[0], (2 * v - 1) * h[1]
        d = min(1, max(0, 1 + inside(x, z, (0, 0), h, r) / round_))
        return V((x, round_ * (1 - math.sqrt(max(0, 1 - d * d))) + (knock(x, z) if knock else 0), z))
    g = lambda u, v: min(-inside((2 * u - 1) * h[0], (2 * v - 1) * h[1], (0, 0), (h[0] + 1e-4, h[1] + 1e-4), r), inside((2 * u - 1) * h[0], (2 * v - 1) * h[1], *hole) if hole else 1)
    plate(f, max(20, int(h[0] * 220)), max(16, int(h[1] * 220)), .003, m, X, g=g, dn=dn, tris=tris, back=back)
    row = outline((0, 0), (h[0] - .0022, h[1] - .0022), r, 6, .05)
    plate(lambda u, v: (lambda p: V((p.x, round_ * .80 + (deep - round_ * .80) * v, p.y)))(along(row, 1 - u)[0]), len(row) - 1, 3, .0025, m, X, grid=(len(row) - 1, 1), dn=dn * .5, bevel=.0006, rim=False)


BODY = outline((OX, 0), (W, D), .020)


def knocked(p):
    return (.014 * bump((p - V((OX + W, -.170, .330))).length, .055) + .009 * bump((p - V((OX + W, .060, .700))).length, .085)
            + .008 * bump((p - V((OX - .200, D, .400))).length, .070) + .010 * bump((p - V((OX + W, .200, .820))).length, .045))


def skin(u, v, off=0.0):
    p, n = along(BODY, u)
    z = LOW + (HIGH - LOW) * v
    p.z = z
    e = .006 * max(0, 1 - (z - LOW) / .012) ** 2                    # (its sill is folded in)
    return p + n * (off - e - knocked(p))


def side(y, z, off=0.0):
    """On its left wall."""
    p = V((OX + W, y, z))
    return p + V((off - knocked(p), 0, 0))


def shell():
    bind(STILL)
    def holes(u, v):
        p = skin(u, v)
        if p.y < -D + .012:
            return inside(p.x, p.z, *OVEN)
        if p.y > D - .012:
            return inside(p.x, p.z, *BACK)
        return 1.0
    plate(skin, len(BODY) - 1, 96, .003, "white", g=holes, dn=.0010, bevel=.0008, tris=1250)       # (no back: both its openings are lined)
    # the hob: a pressed tray with a rolled rim, and its floor
    row = outline((OX, 0), (W + .012, D + .014), .034, 7, .130)
    lip = [(HIGH - .004, .001), (.945, .000), (.9565, .004), (.9630, .012), (.9640, .020), (.9600, .028), (.9515, .034), (HOB, .042)]

    def rim(u, v):
        p, n = along(row, u)
        k = v * (len(lip) - 1)
        i = min(int(k), len(lip) - 2)
        z, e = (a + (b - a) * (k - i) for a, b in zip(lip[i], lip[i + 1]))
        q = p - V((OX, 0, 0))
        q = V((q.x * (1 - e / (W + .012)), q.y * (1 - e / (D + .014)), z))
        return q + V((OX, 0, -.006 * bump((q - V((W, -D, .955))).length, .040)))
    plate(rim, 3 * (len(row) - 1), 28, .003, "white2", grid=(len(row) - 1, [k / 7 for k in range(8)]), dn=.0006)
    thin(lambda u, v: V((OX + (2 * u - 1) * .270, (2 * v - 1) * .240, HOB + .0005)), 40, 36, .003, "white2", grid=(6, 5), dn=.0014)
    loop([(lambda p, n: p + n * .0012 + V((0, 0, HIGH - .002)))(*along(row, k / 70)) for k in range(70)], "edging", .0042)
    loop([skin(k / 70, .012, .001) for k in range(70)], "edging", .0052)
    # the front's own frame: the strips between panel, door and drawer
    for z in (.4365, .7945):
        bar((2 * W - .030, .004, .008), "edging", at(OX, -D - .001, z), .001)
    # louvres in its left wall
    for k in range(7):
        z = .745 - .021 * k
        thin(lambda u, v: side(-.150 + .120 * u, z - .011 * v, .0095 * v * (1 - abs(2 * u - 1) ** 6)), 24, 6, .0018, "white", grid=(6, 1), dn=.0002)
        box((.004, .108, .007), "mark", at(OX + W - .001, -.090, z - .0125), .001, lo=False)


def splashback():
    """The high back the wall was kept clean with; its left corner was bent in a doorway."""
    bind(STILL)
    way = [(.247, HOB - .010), (.247, 1.040), (.247, 1.148), (.243, 1.168), (.232, 1.181), (.216, 1.184), (.203, 1.178), (.199, 1.168)]

    def f(u, v, off=0.0):
        k = v * (len(way) - 1)
        i = min(int(k), len(way) - 2)
        y, z = (a + (b - a) * (k - i) for a, b in zip(way[i], way[i + 1]))
        x = (2 * u - 1) * (W - .012)
        d = max(0, 1 - (W - .012 - abs(x)) / .014)
        q = V((OX + x, y - .024 * d * d, z))
        hit = bump((q - V((OX + W - .01, .22, 1.18))).length, .050)
        return q + V((0, .022 * hit + off, -.020 * hit))
    edge = lambda u: float(np.interp(u, [0, 3 / 16, 13 / 16, 1], [0, .0255, 1 - .0255, 1]))     # (columns enough where its sides are folded round)
    thin(lambda u, v: f(edge(u), v), 96, 49, .0028, "white2", grid=(16, [k / 7 for k in range(8)]), dn=.0009)
    for s in (0, 1):
        wire([[f(s, k / 24) for k in range(25)]], "edging", .0040, 3)
    wire([[f(k / 30, 1) for k in range(31)]], "edging", .0040, 3)
    bolts([(V((OX + x, .2435, .985)), AY) for x in (-.235, -.08, .235)], "rusty", None, .0060, .005)
    for s in (-1, 1):                                               # what holds it from behind: two straps of iron down to the body
        box((.030, .005, .270), "rusty", at(OX + s * .165, .2535, 1.012), .001)
        bolts([(V((OX + s * .165, .257, z)), AY.inverted()) for z in (1.125, 1.05, .985)], "steel", None, .0060, .005)
        box((.030, .014, .012), "rusty", at(OX + s * .165, .2600, .915), .001)
    # the relay box that works the mask, its lid held by one screw and tape
    B = at(OX + .170, .226, 1.085, ry=radians(3))
    box((.092, .036, .070), "cab", B, .005)
    box((.096, .006, .074), "sheet", B @ at(0, -.020, 0), .002)
    bolts([(V((x, -.024, z)), AY) for x, z in ((-.038, .028), (.038, -.028), (.038, .028))], "steel", B, .0042, .003)
    lathe([(0, 0), (.0095, 0), (.0095, .004), (.007, .009), (0, .010)], "scarlet", B @ at(-.018, -.023, -.010) @ AY, 20)
    for k, (m, dx) in enumerate((("cable", -.028), ("red", -.010), ("cableb", .010))):
        wire([[B @ V((dx, -.004, -.034)), B @ V((dx - .02, -.030, -.075 - .006 * k)), V((OX + .060, .185 - .006 * k, 1.000)), V((OX + .036, .174, .996 + .012 * k)), V((OX + .022, .156, 1.030 + .008 * k)), V((OX + .006, .150, 1.058))]], m, .0034)


# --------------------------------------------------------------------------- the hob

def burner(name, c, r, m):
    bind(STILL)
    X = M.Translation((c.x, c.y, 0))
    z = c.z
    lathe([(0, HOB + .001), (r + .030, HOB + .001), (r + .032, HOB + .005), (r + .026, HOB + .0065), (r + .008, HOB + .002), (0, HOB + .002)], "edging", X, 48, lo=20)
    lathe([(0, HOB), (r - .010, HOB), (r - .006, z - .009), (r, z - .006), (r, z - .0005), (0, z - .0005)], "alloy", X, 44, lo=18)
    n = int(r * 700)
    for k in range(n):
        box((.0045, .0030, .0052), "mark", X @ M.Rotation(2 * pi * k / n, 4, "Z") @ at(r - .001, 0, z - .0030), .0006, lo=False)
    bind(to(name, name.lower()), texel=1.3)
    lathe([(0, z), (r + .002, z), (r + .0035, z + .0022), (r + .002, z + .0060), (r * .72, z + .0088), (r * .55, z + .0078), (0, z + .0082)], m, X, 48, lo=20)


def grate(c, turn, lost):
    """A cast-iron grate over two burners: a frame with fingers that reach in over them, some burnt off."""
    G = M.Translation(c) @ M.Rotation(radians(turn), 4, "Z")
    a, b = .124, .232
    def rod(p, q, w0, w1, h0, h1):
        p, q = V(p), V(q)
        d = (q - p).normalized()
        s = V((-d.y, d.x, 0))

        def f(u, v):
            k = min(1, v / .02, (1 - v) / .02)
            t = min(1, max(0, (v - .02) / .96))
            c, e = cos(2 * pi * u), sin(2 * pi * u)
            c, e = (math.copysign(abs(q) ** .6, q) * (.02 + .98 * min(1, k)) for q in (c, e))
            return p.lerp(q, t) + s * (w0 + (w1 - w0) * t) * c + V((0, 0, (h0 + (h1 - h0) * t) * (e - 1)))
        plate(f, 16, 50, .002, "cast", G, dn=.0009, bevel=0, grid=(6, [0, .02, .98, 1]), rim=False, reach=.004)
    for s in (-1, 1):
        rod((s * a, -b - .005, 0), (s * a, b + .005, 0), .0058, .0058, .0085, .0085)
        rod((-a, s * b, 0), (a, s * b, 0), .0058, .0058, .0085, .0085)
        for t in (-1, 1):
            box((.014, .014, .022), "cast", G @ at(s * a, t * b, -.014), .003)
    rod((-a, 0, 0), (a, 0, 0), .0058, .0058, .0085, .0085)
    k = 0
    for y in (-.118, .118):
        for ang, far in ((0, a), (90, .114), (180, a), (270, .114)):
            k += 1
            d = V((cos(radians(ang)), sin(radians(ang)), 0))
            p = V((0, y, .0))
            end = .070 if k in lost else .043
            rod(p + d * far, p + d * end + V((0, 0, .002)), .0056, .0036, .0085, .0070 if k not in lost else .006)


def hob():
    for name, r, m in (("CapA", .036, "edging"), ("CapB", .030, "brass"), ("CapC", .030, "edging"), ("CapD", .033, "cast")):
        burner(name, CAPS[name], r, m)
    bind(STILL)
    grate(V((OX - .138, -.010, .990)), 0, ())
    grate(V((OX + .138, -.012, .990)), -1.2, (3, 6))


# --------------------------------------------------------------------------- the front

def taps():
    bind(STILL, texel=1.3)
    X = at(OX, -D - .013, .850)
    pressed(X, (.276, .048), .010, .013, "white2", tris=60, round_=.008, dn=.0005)
    loop([X @ V((x, .0005, z)) for x, z in frame((0, 0), (.262, .036), .010)], "edging", .0016)
    for k, x in enumerate((-.205, -.105, .000, .105, .205)):
        K = X @ at(x, 0, -.002) @ AY @ M.Rotation((.1, -.5, .9, 0, -1.3)[k], 4, "Z")
        lathe([(0, 0), (.0235, 0), (.0235, .0025), (.0205, .0045), (0, .0045)], "chrome", K, 36)
        for j in range(7):                                          # the marks round it
            a = pi * (.0 + j / 6)
            lathe([(0, 0), (.0016 + .0004 * j, 0), (.0016 + .0004 * j, .0006), (0, .0006)], "mark", X @ at(x + .032 * cos(a), 0, -.002 + .032 * sin(a)) @ AY, 10, bevel=0, lo=False)
        if k == 3:                                                  # this one is lost: a spindle, and the nut that turns it now
            lathe([(0, .003), (.0070, .003), (.0070, .034), (0, .034)], "brass", K, 20)
            lathe([(0, .012), (.0135, .012), (.0135, .021), (0, .021)], "rusty", K, 6)
            box((.0056, .058, .0088), "steel", K @ at(0, .012, .026, rx=.08), .001)
            continue
        lathe([(0, .003), (.0190, .003), (.0200, .006), (.0180, .011), (.0165, .013), (.0155, .027), (.0135, .0295), (0, .030)], "bakelite", K, 40)
        box((.0085, .042, .018), "bakelite", K @ at(0, 0, .024), .003, 3)
        bar((.0016, .016, .0008), "dial", K @ at(0, .012, .0333))


def door():
    """The oven's door: a pressed skin over a liner, a window with half its glass, a chromed handle bent by a fall."""
    bind(to("Door", "door"))
    (cx, cz), h, r = DOOR
    y = -D - .032
    X = at(cx, y, cz)
    win = ((0, -.026), (.142, .074), .024)
    pressed(X, h, r, .026, "white", win, tris=330, knock=lambda x, z: .006 * bump(math.hypot(x + .20, z + .12), .040) + .004 * bump(math.hypot(x - .21, z - .06), .05))
    loop([X @ V((x, .0035, z)) for x, z in frame((0, 0), (h[0] - .003, h[1] - .003), r)], "edging", .0038)
    loop([X @ V((x, .000, z)) for x, z in frame(*win)], "chrome", .0060)
    # the liner, and the walls of the window through the door's thickness
    pressed(X @ at(0, .0275, 0) @ M.Rotation(pi, 4, "Z"), (h[0] - .027, h[1] - .012), .010, .004, "soot", win, tris=80, round_=.004)
    row = outline(*win, 6, .05)
    thin(lambda u, v: (lambda p: V((p.x, .002 + .023 * v, p.y)))(along(row, 1 - u)[0]), len(row) - 1, 2, .002, "soot", X, grid=(len(row) - 1, 1))
    broken = ((.016, .080), (.034, .030), (.058, .036), (.070, .004), (.092, -.008), (.100, -.040), (.128, -.052), (.150, -.050))
    def g(u, v):
        x = (2 * u - 1) * .146
        return float(np.interp(x, [-.146, .010, *(p[0] for p in broken)], [.30, .13, *(p[1] for p in broken)])) - (2 * v - 1) * .078
    plate(lambda u, v: V(((2 * u - 1) * .146, .010, win[0][1] + (2 * v - 1) * .078)), 110, 60, .004, "glass", X, g=g, dn=0, bevel=.0004, tris=60, back=1)
    a = V((.016, .0085, .050))
    wire([[a, V((-.030, .0085, .022)), V((-.062, .0085, .000)), V((-.120, .0085, -.012))], [V((-.030, .0085, .022)), V((-.020, .0085, -.03)), V((-.034, .0085, -.09))]], "crack", .0006, lo=False)
    kit.PARTS[-1].hi.matrix_world = X
    # the handle
    z = .126
    H = [V((-.196, -.004, z)), V((-.196, -.034, z)), V((-.186, -.047, z)), V((-.10, -.049, z + .001)), V((.02, -.050, z)), V((.10, -.048, z - .003)), V((.172, -.041, z - .011)), V((.190, -.032, z - .013)), V((.192, -.002, z - .010))]
    wire([[X @ p for p in H]], "chrome", .0092, 6, tol=.0015)
    for x, dz in ((-.196, 0), (.192, -.010)):
        lathe([(0, 0), (.0180, 0), (.0180, .004), (.0140, .008), (0, .008)], "chrome", X @ at(x, 0, z + dz) @ AY, 28)
    bolts([(V((x, .001, zz)), AY) for x, zz in ((-.244, .150), (.244, .150), (-.244, -.150), (.244, -.152))], "rusty", X, .0052, .005)
    # its hinges at the lower edge
    for s in (-1, 1):
        pipe(DOOR_AT + V((s * .205 - .022, 0, 0)), DOOR_AT + V((s * .205 + .022, 0, 0)), .0075, "steel", 18)


def drawer():
    """The warming drawer, never quite shut."""
    bind(STILL)
    X = at(OX, -D - .030, .337, rx=radians(-1.2), ry=radians(-.7))
    pressed(X, (.268, .083), .012, .036, "white2", tris=190, knock=lambda x, z: .009 * bump(math.hypot(x - .235, z + .055), .045))
    loop([X @ V((x, .0035, z)) for x, z in frame((0, 0), (.265, .080), .012)], "edging", .0036)
    loop([X @ V((x, -.001, z)) for x, z in frame((0, .010), (.052, .018), .016)], "chrome", .0050)
    box((.098, .002, .030), "mark", X @ at(0, -.0006, .010), .0008, lo=False)
    box((.092, .010, .006), "chrome", X @ at(0, -.0035, .020), .002)
    bolts([(V((x, .001, z)), AY) for x, z in ((-.250, .068), (.250, .068), (-.250, -.068))], "rusty", X, .0052, .005)
    # a corner that rusted through, a tin riveted over it
    thin(lambda u, v: V((-.268 + .086 * u + .008 * v, -.0030 - .0015 * sin(4 * u + 3 * v), -.084 + (.070 - .016 * u) * v)), 16, 14, .0018, "cab", X, grid=(4, 3), dn=.0010)
    bolts([(V((-.268 + x, -.0045, -.084 + z)), AY) for x, z in ((.010, .010), (.076, .009), (.014, .060), (.048, .055), (.080, .044))], "steel", X, .0046, .004)


def oven():
    """Inside it: soot, a rack, and the bellows it breathes with."""
    bind(STILL, texel=.6)
    (cx, cz), h, _ = OVEN
    y0, y1 = -D + .004, .100
    m, dy = (y0 + y1) / 2, y1 - y0
    box((2 * h[0] + .012, .006, 2 * h[1] + .012), "soot", at(cx, y1, cz), .001)
    for s in (-1, 1):
        box((.006, dy, 2 * h[1] + .012), "soot", at(cx + s * (h[0] + .003), m, cz), .001)
        box((2 * h[0] + .012, dy, .006), "soot", at(cx, m, cz + s * (h[1] + .003)), .001)
    folds = [(0, -.090), (.060, -.090), (.064, -.082)] + [(.078 if k % 2 else .056, -.076 + .0155 * k) for k in range(10)] + [(.064, .078), (.060, .086), (0, .086)]
    lathe(folds, "tape", at(cx + .076, -.158, cz - .024), 44, .0006, lo=18)
    lathe([(0, .084), (.066, .084), (.066, .092), (.020, .094), (.020, .112), (.012, .114), (.012, .160), (0, .160)], "brass", at(cx + .076, -.158, cz - .024), 32)
    hose([(cx + .076, -.150, cz + .100), (cx + .02, -.090, cz + .112), (cx - .06, -.050, cz + .080), (cx - .11, .02, cz + .020), (cx - .12, .098, cz)], .0110)
    wire([[V((cx + x, y0 + .020, cz - .118)), V((cx + x, y1 - .006, cz - .118))] for x in np.linspace(-.20, .20, 9)], "rusty", .0026)
    for y in (y0 + .020, -.02):
        wire([[V((cx - .212, y, cz - .121)), V((cx + .212, y, cz - .121))]], "rusty", .0034)


# --------------------------------------------------------------------------- behind

def works():
    """What drives it, behind the lost cover."""
    bind(STILL, texel=.6)
    (cx, cz), h, _ = BACK
    y0 = .106
    box((2 * h[0] + .030, .005, 2 * h[1] + .030), "tar", at(cx, y0, cz), .001)
    for s in (-1, 1):
        box((.005, D - y0, 2 * h[1] + .030), "tar", at(cx + s * (h[0] + .012), (D + y0) / 2 - .002, cz), .001)
        box((2 * h[0] + .030, D - y0, .005), "tar", at(cx, (D + y0) / 2 - .002, cz + s * (h[1] + .012)), .001)
    bind(STILL)
    motor(at(cx - .062, .190, cz - .062) @ AX, .054, .096)
    box((.120, .090, .010), "rusty", at(cx - .062, .180, cz - .122), .003)
    lathe([(0, 0), (.030, 0), (.034, .006), (.034, .060), (.028, .072), (.016, .076), (.016, .090), (0, .090)], "brass", at(cx + .078, .185, cz - .110), 32)
    pipe((cx - .012, .190, cz - .062), (cx + .052, .188, cz - .062), .0090, "steel", 16)
    # a coil of copper from the pump up to a cross of taps
    pts = [V((cx + .078 + .030 * cos(t), .188 + .030 * sin(t), cz - .014 + .0026 * t)) for t in np.linspace(0, 8 * pi, 65)]
    wire([[V((cx + .078, .185, cz - .025)), *pts, V((cx + .060, .190, cz + .075)), V((cx + .010, .195, cz + .082))]], "copper", .0052, 3)
    box((.070, .032, .034), "brass", at(cx - .020, .195, cz + .080), .004)
    for x in (-.040, .002):
        lathe([(0, 0), (.010, 0), (.010, .014), (.006, .016), (.006, .026), (0, .026)], "brass", at(cx + x, .212, cz + .080) @ AY.inverted(), 20)
        wire([[V((cx + x - .014, .236, cz + .080 - .006)), V((cx + x + .014, .236, cz + .080 + .006))]], "steel", .0036)
    for k, m in enumerate(("red", "cableb", "cable")):
        wire([[V((cx - .090 + .012 * k, .190, cz - .012)), V((cx - .105 + .01 * k, .225, cz + .035)), V((cx - .120 + .016 * k, .215, cz + .090)), V((cx - .100 + .010 * k, .180, cz + .135))]], m, .0036)
    # the edge of the hole, and what held the cover
    loop([V((x, D + .001, z)) for x, z in frame(*BACK)], "rusty", .0034)
    bolts([(V((cx + a * (h[0] + .015), D + .002, cz + b * (h[1] + .015))), AY.inverted()) for a, b in ((-1, -.9), (-1, .9), (1, .9), (1, .1), (0, -1), (-.5, 1))], "rusty", None, .0055, .005)
    # the stub of its flue
    F = at(OX - .160, D, .790) @ AY.inverted()
    lathe([(0, 0), (.052, 0), (.052, .003), (.044, .005), (0, .005)], "white2", F, 40)
    thin(lambda u, v: _round([(.038, .002), (.038, .060), (.041, .064)], u, v), 44, 8, .002, "rusty", F, grid=(20, [0, .5, 1]), dn=.0010)
    lathe([(0, .012), (.036, .012), (.036, .014), (0, .014)], "tar", F, 24)
    # the gas pipe up its back, soldered
    copper([V((OX - .070, D + .014, .300)), V((OX + W + .020, D + .014, .300)), V((OX + W + .020, .130, .300)), V((OX + W + .020, .130, .800))], (.20, .55))
    copper([V((OX - .070, D + .014, .300)), V((OX - .250, D + .014, .300)), V((OX - .250, D + .014, .800)), V((-.270, .196, .800)), V((-.270, .196, .840))], (.45,))
    box((.040, .034, .034), "brass", at(OX - .070, D + .016, .300), .004)
    lathe([(0, 0), (.0125, 0), (.0125, .018), (.0095, .020), (.0095, .040), (0, .040)], "brass", at(OX - .070, D + .018, .312), 6)


def copper(P, clips=()):
    """A run of copper pipe with soldered elbows, held by clips at shares of its length."""
    r = .0072
    path = [P[0]]
    for a, b, c in zip(P, P[1:], P[2:]):
        path += [b + (a - b).normalized() * .014, b + (a - b).normalized() * .004 + (c - b).normalized() * .004, b + (c - b).normalized() * .014]
    path.append(P[-1])
    for a, b in zip(path, path[1:]):
        if (b - a).length > .012:
            pipe(a, b, r, "copper", 16, .0004)
    for k in range(1, len(P) - 1):
        a, b, c = P[k - 1], P[k], P[k + 1]
        i, o = b + (a - b).normalized() * .022, b + (c - b).normalized() * .022
        wire([[i, b.lerp(i, .3), b.lerp(o, .3), o]], "copper", r * 1.35, 4)
        for e, f in ((i, a), (o, c)):
            d = (f - e).normalized()
            lathe([(r, -.003), (r * 1.62, -.002), (r * 1.55, .003), (r * 1.1, .006)], "solder", frm(e, e + d), 18, lo=False)


# --------------------------------------------------------------------------- the cylinder

_TANK = ((0, .030, .0), (.010, .070, 0), (.030, .101, 0), (.055, .1145, 0), (.085, TANK_R, 0), (.560, TANK_R, 0), (.592, .1145, 0), (.622, .101, 0), (.650, .073, 0), (.668, .040, 0), (.674, .026, 0))


def tank_skin(u, z, off=0.0):
    r, _ = prof(_TANK, z)
    a = 2 * pi * u
    n = V((cos(a), sin(a), 0))
    r += .0022 * bump(z - .090, .007) + .0022 * bump(z - .555, .007)                 # the welds of its domes
    p = n * r + V((0, 0, z))
    d = (.011 * bump((p - V((-.075, -.090, .400))).length, .045) + .008 * bump((p - V((-.112, .03, .200))).length, .040)
         + .009 * bump((p - V((-.02, -.112, .610))).length, .034) + .005 * bump((p - V((-.10, -.06, .300))).length, .030))
    return TANK + p + n * (off - d)


def band(z, m, wd, gap=30, lug=True):
    """A steel band round the cylinder, its ends turned out and bolted to the stove's side."""
    a0, a1 = radians(gap), radians(360 - gap)
    f = lambda u, v: tank_skin((a0 + (a1 - a0) * u) / (2 * pi), z + wd * (v - .5) + .004 * sin(5 * u), .0035)
    thin(f, 64, 4, .003, m, grid=(26, 1), dn=.0006)
    if lug:
        for s in (-1, 1):
            p = f(0 if s > 0 else 1, .5)
            e = V((OX - W, s * .092, TANK.z + z))
            wide = lambda u, v: (p.lerp(e + V((-.012, 0, 0)), min(1, u * 1.6)) if u < .625 else V((OX - W - .002, s * (.092 + .034 * (u - .625) / .375), e.z))) + V((0, 0, wd * (v - .5)))
            thin(wide if s < 0 else (lambda u, v, w=wide: w(u, 1 - v)), 16, 3, .003, m, grid=(8, 1), dn=.0004)
            bolts([(V((OX - W - .005, s * .114, e.z)), M.Rotation(-pi / 2, 4, "Y"))], "rusty", None, .0085, .009)


def cylinder():
    bind(STILL)
    plate(lambda u, v: tank_skin(u, .674 * v), 110, 150, .003, "tank", None, None, .0007, 0, grid=(24, [0, .03, .07, .130, .30, .45, .60, .75, .82, .87, .91, .95, .985, 1]), rim=False, reach=.005)
    # its shoe
    T = M.Translation(TANK)
    thin(lambda u, v: _round([(.094, -.004), (.093, .034), (.090, .046)], u, v), 60, 8, .003, "tank", T, grid=(24, [0, .5, 1]), dn=.0012)
    band(.165, "steel", .034)
    band(.500, "steel", .034)
    # a leather belt helps where a band's thread is gone
    ring = lambda u, v: tank_skin(u, .345 + .030 * (v - .5) + .012 * sin(2 * pi * u + 1), .0050 + .0008 * sin(31 * u))
    thin(ring, 80, 4, .0035, "leather", grid=(30, 1), dn=.0006)
    q, n = tank_skin(.70, .345 + .012 * sin(1.4 * pi + 1), .009), V((cos(1.4 * pi), sin(1.4 * pi), 0))
    B = frm(q, q + V((0, 0, 1)), n)
    loop([B @ V((x, -.002, z)) for x, z in frame((0, 0), (.017, .022), .005)], "brass", .0030)
    wire([[B @ V((0, -.003, -.020)), B @ V((0, -.005, .021))]], "brass", .0024)
    thin(lambda u, v: B @ V((-.090 * u - .006, -.002 + .006 * sin(3 * u) + .018 * u * u, (.0135 - .004 * u ** 6) * (2 * v - 1) - .022 * u * u)), 20, 3, .003, "leather", grid=(6, 1), dn=.0006)

    # the collar with its two windows, the valve, the hand wheel
    def guardring(u, v):
        a = 2 * pi * u
        return V((.060 * cos(a), .060 * sin(a), .628 + .070 * v))
    g = lambda u, v: min(min(inside(((u - c + .5) % 1 - .5) * .377, .070 * v, (0, .040), (.044, .017), .012) for c in (.12, .62)), 1)
    plate(guardring, 60, 14, .004, "tank2", T, g=g, dn=.0010, tris=230, back=1)
    loop([T @ V((.0590 * cos(a), .0590 * sin(a), .698)) for a in np.linspace(0, 2 * pi, 40)[:-1]], "tank", .0050)
    lathe([(0, .668), (.024, .668), (.024, .684), (.017, .688), (.017, .735), (.013, .738), (.013, .752), (0, .752)], "brass", T, 32)
    lathe([(0, .690), (.0205, .690), (.0205, .704), (0, .704)], "brass", T, 6)
    H = T @ at(-.014, 0, .722) @ M.Rotation(-pi / 2, 4, "Y") @ at(0, 0, .0)
    lathe([(0, 0), (.0110, 0), (.0110, .018), (.0060, .020), (.0060, .038), (0, .038)], "brass", H, 24)
    wheel_ = [(H @ V(((.026 + .0025 * cos(6 * a)) * cos(a), (.026 + .0025 * cos(6 * a)) * sin(a), .034))) for a in np.linspace(0, 2 * pi, 49)[:-1]]
    loop(wheel_, "cast", .0052)
    for k in range(3):
        wire([[H @ V((0, 0, .034)), H @ V((.026 * cos(2.1 * k), .026 * sin(2.1 * k), .034))]], "cast", .0040)


def gauges():
    """The regulator's cross-piece with two gauges off two other machines."""
    bind(STILL, texel=1.3)
    A, B = GAUGES.values()
    z = TANK.z + .800
    M0 = V((TANK.x, 0, z))
    pipe((TANK.x, 0, TANK.z + .750), M0 + V((0, 0, .026)), .0095, "brass", 24)
    lathe([(0, 0), (.0170, 0), (.0170, .015), (0, .015)], "brass", M.Translation((TANK.x, 0, TANK.z + .762)), 6)
    lathe([(0, 0), (.0130, 0), (.0130, .012), (.0060, .014), (.0060, .034), (.0110, .036), (.0110, .042), (0, .042)], "steel", M.Translation(M0 + V((0, 0, .022))), 24)
    pipe(V((A.x, 0, z)), V((B.x, 0, z)), .0085, "brass", 24)
    for x in (A.x + .022, TANK.x - .022, TANK.x + .022, B.x - .022):
        lathe([(0, -.007), (.0140, -.007), (.0140, .007), (0, .007)], "brass", M.Translation((x, 0, z)) @ AX, 6)
    # the diaphragm's drum before it
    lathe([(0, -.006), (.030, -.006), (.0335, .000), (.0335, .008), (.030, .012), (.014, .017), (.010, .028), (0, .029)], "alloy", M.Translation(M0 + V((0, -.012, 0))) @ AY, 40)
    bolts([(V((.0285 * cos(a), .0285 * sin(a), .010)), M()) for a in [2 * pi * k / 6 for k in range(6)]], "steel", M.Translation(M0 + V((0, -.012, 0))) @ AY, .0038, .005)
    for (name, c), roll, r, at_, red in zip(GAUGES.items(), (-14, 9), (.046, .041), (-52, 28), (30, 60)):
        bind(STILL, texel=1.4)
        lathe([(0, -.012), (.0115, -.012), (.0115, .012), (0, .012)], "brass", M.Translation((c.x, 0, z)), 20)
        wire([[V((c.x, 0, z)), V((c.x, 0, z + .030)), V((c.x, -.012, c.z - r - .012)), V((c.x, -.030, c.z - r - .002)), V((c.x, -.030, c.z - r + .010))]], "brass", .0066, 4)
        lathe([(0, 0), (.0105, 0), (.0105, .012), (0, .012)], "brass", M.Translation((c.x, -.030, c.z - r - .010)), 6)
        G = M.Translation(c) @ AY @ M.Rotation(radians(roll), 4, "Z")                 # (z out of the dial; the needle at z = 0)
        lathe([(0, -.036), (r * .80, -.036), (r * .97, -.030), (r, -.024), (r, .000), (r * 1.05, .002), (r * 1.05, .008), (r * .94, .011), (r * .90, .006), (r * .90, -.004), (0, -.004)], ("brass", "steel")[name == "NeedleB"], G, 52, lo=26)
        lathe([(0, -.0045), (r * .895, -.0045), (r * .895, -.0030), (0, -.0030)], "dial", G, 44, lo=24)
        for k in range(21):
            a = radians(225 - 270 * k / 20)
            long = .0085 if k % 5 == 0 else .0045
            bar((long, .0014 if k % 5 == 0 else .0008, .0004), "mark", G @ M.Rotation(a, 4, "Z") @ at(r * .84 - long / 2, 0, -.0028))
            kit.PARTS[-1].lo = None
        thin(lambda u, v: (lambda a, q: V((q * cos(a), q * sin(a), -.0024)))(radians(-45 + red * (1 - u)), r * (.62 + .07 * v)), 14, 1, .0005, "scarlet", G, grid=(5, 1), bevel=0)
        kit.PARTS[-1].lo = None
        bind(to(name, name.lower()), texel=1.5)
        Q = M.Translation(c) @ AY @ M.Rotation(radians(at_), 4, "Z")
        thin(lambda u, v: V(((.0032 - .0027 * v) * (2 * u - 1), -r * .24 + r * 1.02 * v, .0012)), 4, 10, .0014, "mark", Q, grid=(1, 2), bevel=0)
        lathe([(0, -.0030), (.0050, -.0030), (.0050, .0020), (.0035, .0032), (0, .0034)], "brass", Q, 20, lo=8)
    # the black hose from it round behind to the stove's own pipe
    bind(STILL)
    S = V((B.x + .016, .012, z))
    path = [S, S + V((.014, .030, -.004)), V((-.272, .100, .990)), V((-.312, .150, .860)), V((-.306, .240, .690)), V((-.190, D + .046, .470)), V((OX - .110, D + .040, .370)), V((OX - .070, D + .018, .352))]
    wire([path], "rubber", .0098, 6)
    for p, q in ((path[0], path[1]), (path[-1], path[-2])):
        X = frm(p.lerp(q, .15), q)
        lathe([(.0095, 0), (.0118, 0), (.0118, .010), (.0095, .010)], "steel", X, 24, lo=10)
        box((.010, .008, .009), "steel", X @ at(0, -.0135, .005), .001)


# --------------------------------------------------------------------------- the mask

def head(u, v, off=0.0):
    """The head under the rubber, in the mask's own frame: u round it from its back over its right (the middle is its front), v from the chin to the crown."""
    a, t = radians(-180 + 360 * u), pi * min(max(v, 1e-3), 1 - 1e-3)
    zn, rr = -cos(t), sin(t) ** .80
    chin = max(0, -zn)
    w, d = .087 * rr * (1 - .30 * chin ** 1.3), .104 * rr * (1 - .06 * chin)
    s, c, e = sin(a), cos(a), 2 / 2.25
    p = V((w * math.copysign(abs(s) ** e, s), -d * math.copysign(abs(c) ** e, c) - .012 * chin, .137 * zn))
    n = V((p.x / .087 ** 2, p.y / .104 ** 2, p.z / .137 ** 2)).normalized()
    return p + n * off, n


def face_skin(u, v, off=0.0):
    """The rubber stretched over it."""
    p, n = head(u, v)
    front = max(0, -p.y / .104)
    q = V((abs(p.x), p.y, p.z))
    snout = (p - V((0, -.092, -.066))).length
    o = .024 * bump(snout, .034) + .0018 * bump(p.x, .0030) * (p.y < 0)
    o += .008 * bump((q - EYES[1]).length, .037)
    o -= .012 * bump((q - V((.062, -.056, -.052))).length, .030) + .009 * bump((p - V((0, -.110, .030))).length, .014)
    o += .0075 * bump(p.z - (.058 + .42 * q.x), .010) * bump(q.x - .036, .034) * front       # the brow: low in the middle
    o += .0022 * sin((snout - .034) * 400 + 1.0 * N.noise(p * 30)) * bump(snout - .056, .013) * front      # rings where it is drawn to the snout
    o += .0022 * sin((p.z + .4 * q.x + .010 * N.noise(p * 24)) * 380) * bump(p.z - .088, .012) * front     # a frown
    o += .0030 * sin((p.z * .7 + p.y * 1.2) * 250 + 3 * N.noise(p * 18)) * bump(q.x - .080, .018) * bump(p.y + .015, .035)      # pulled to the straps
    o += .0018 * N.noise(p * 40)
    return p + n * (o + off)


EYES = [V((s * .0405, -.0905, .0290)) for s in (-1, 1)]


def eye_frame(k):
    s = 2 * k - 1
    ax = V((s * .34, -1, .03)).normalized()
    return FACE @ M.Translation(EYES[k] + ax * .0035) @ ax.to_track_quat("Z", "Y").to_matrix().to_4x4()


TABS = (90, 152, 28, 212, 328)                   # the ways, from between its eyes, to the tabs the straps are sewn to


def kept(p):
    """How far inside the rubber's edge a point is: it ends behind the cheeks and over the brow."""
    q = abs(p.x)
    behind = .010 + .034 * bump(p.z - .056, .016) + .030 * bump(p.z + .070, .015) - p.y
    above = .092 + .10 * q + .026 * bump(q, .014) - p.z
    return min(behind, above)


def rim_at(turn, share=1.0):
    """The place on the sheet where it ends, going that way (degrees) from between the eyes."""
    d = (.5 * cos(radians(turn)), .5 * sin(radians(turn)))
    lo, hi = .2, 1.0
    for _ in range(24):
        m = (lo + hi) / 2
        lo, hi = (m, hi) if kept(face_skin(.5 + d[0] * m, .5 + d[1] * m)) > 0 else (lo, m)
    return .5 + d[0] * lo * share, .5 + d[1] * lo * share


def rubber():
    bind(to("Mask", "mask"), texel=1.3)
    E = [(FACE.inverted() @ eye_frame(k)) for k in (0, 1)]

    def g(u, v):
        p = face_skin(u, v)
        holes = 1.0
        if p.y < 0:
            holes = min(math.hypot(*(X.inverted() @ p)[:2]) - .0300 for X in E)
        return min(kept(p), holes)
    plate(face_skin, 340, 230, .0032, "gum", FACE, g=g, dn=.0003, bevel=.0008, tris=1500, back=.15)
    loop([FACE @ face_skin(*rim_at(4 * k), -.0014) for k in range(90)], "gum", .0036)      # the thick bead of its edge
    c = V((.040, .372))                                             # a bicycle's patch on its left cheek, one edge coming off
    def patch(u, v):
        a, r = 2 * pi * u, v * (1 - .10 * abs(sin(2 * pi * u)))
        return face_skin(.5 + c.x + .052 * r * cos(a) + .085, c.y + .070 * r * sin(a), .0022 - .0010 * v ** 4 + .0025 * bump(cos(a - .8) * r - 1, .2))
    plate(patch, 44, 8, .0014, "patch", FACE, dn=.0002, bevel=0, grid=(14, [0, .6, 1]))
    kit.PARTS[-1].lo = None                                         # (baked on the rubber)
    # the eyepieces
    for k in (0, 1):
        X = eye_frame(k)
        lathe([(0, -.014), (.0375, -.014), (.0395, -.004), (.0395, .003), (.0375, .0055), (.0360, .006), (.0360, .0115), (.0335, .0140), (.0305, .0135), (.0288, .0095), (.0288, .0060), (0, .0060)], "alloy", X, 52, lo=26)
        loop([X @ V((.0372 * cos(a), .0372 * sin(a), .0050)) for a in np.linspace(0, 2 * pi, 40)[:-1]], "steel", .0019)
        bolts([(V((.0378 * cos(a), .0378 * sin(a), .004)), M()) for a in (.6, 3.4)], "steel", X, .0038, .006)
    X = eye_frame(0)                                                # its right one is blind
    lathe([(0, .0055), (.0290, .0055), (.0280, .0095), (.0200, .0122), (0, .0135)], "glass", X, 40, lo=22)
    hit = V((.006, .004))
    rays = []
    for a, l in ((.3, .023), (1.2, .021), (2.3, .031), (3.4, .032), (4.2, .028), (5.4, .024)):
        pts = [hit + V((cos(a + .16 * sin(7 * t + a)), sin(a + .16 * sin(7 * t + a)))) * l * t for t in (0, .3, .6, 1)]
        rays.append([X @ V((p.x, p.y, .0137 - .0030 * (p.length / .028) ** 2)) for p in pts])
    rays.append([X @ V((hit.x + .009 * cos(a), hit.y + .009 * sin(a), .0134)) for a in np.linspace(0, 4.6, 9)])
    wire(rays, "crack", .00055, lo=False)
    bind(to("Eye", "eye"))
    lathe([(0, .0055), (.0290, .0055), (.0280, .0095), (.0205, .0122), (.0105, .0133), (0, .0137)], "lit", eye_frame(1), 44, lo=30)


SNOUT = V((0, -.112, -.070))
DOWN = V((0, -.66, -.75))


def filter_():
    """The socket at its mouth and the canister screwed into it."""
    bind(to("Mask", "mask"), texel=1.3)
    X = FACE @ frm(SNOUT, SNOUT + DOWN, (0, -1, .5))
    lathe([(0, -.014), (.0300, -.014), (.0310, .000), (.0290, .006), (.0310, .008), (.0310, .017), (.0270, .019), (.0270, .026), (0, .026)], "alloy", X, 44, lo=20)
    for k in range(20):
        box((.0030, .0026, .0085), "alloy", X @ M.Rotation(2 * pi * k / 20, 4, "Z") @ at(.0312, 0, .0125), .0006, lo=False)
    lathe([(0, .022), (.0245, .022), (.0245, .030), (.0230, .031), (.0245, .033), (0, .033)], "rusty", X, 36, lo=16)
    T = X @ at(.0, 0, .031, ry=radians(3))
    ribs = [(0, .000), (.026, .000), (.030, .003), (.044, .006), (.0475, .010), (.0475, .017), (.0450, .019), (.0450, .022), (.0475, .024), (.0475, .035), (.0450, .037), (.0450, .040), (.0475, .042),
            (.0475, .054), (.0490, .055), (.0490, .059), (.0465, .061), (.0400, .059), (.0390, .056), (0, .056)]
    lathe(ribs, "olive", T, 56, .0006, lo=24)
    lathe([(0, .0555), (.0150, .0555), (.0150, .0580), (.0125, .0590), (0, .0590)], "rusty", T, 28, lo=12)
    for j, (rr, n) in enumerate(((.021, 8), (.030, 12))):
        for k in range(n):
            a = 2 * pi * k / n + j
            lathe([(0, .0555), (.0026, .0555), (.0026, .0566), (0, .0566)], "mark", T @ at(rr * cos(a), rr * sin(a), 0), 8, bevel=0, lo=False)


def ribbon(X, pts, w, th, m, centre, nv=34, low=9):
    """A flat strap along points, its face turned away from a centre."""
    rows = tuple((k / (len(pts) - 1), *p) for k, p in enumerate(pts))

    def f(u, v):
        p, a, b = V(prof(rows, v)), V(prof(rows, max(0, v - .02))), V(prof(rows, min(1, v + .02)))
        t = (b - a).normalized()
        s = t.cross(p - V(centre)).normalized()
        return p + s * w * (.5 - u) * -1
    thin(f, 4, nv, th, m, X, grid=(1, low), dn=.0006, bevel=.0004)
    return f


def skull():
    """What the rubber is stretched over: a former of steel ribs on a drive, and the straps that pull it on."""
    bind(to("Mask", "mask"), texel=1.1)
    Y = AY.inverted()
    lathe([(0, -.030), (.055, -.030), (.058, -.024), (.058, .012), (.050, .016), (.050, .036), (.056, .038), (.056, .052), (.048, .056), (.030, .058), (.030, .070), (.022, .073), (0, .073)], "frame", FACE @ Y, 48, lo=20)
    for k in range(6):
        lathe([(.0500, .018 + .003 * k), (.0535, .0186 + .003 * k), (.0535, .0198 + .003 * k), (.0500, .0204 + .003 * k)], "steel", FACE @ Y, 44, lo=False)
    bolts([(V((.041 * cos(a), .041 * sin(a), .0565)), M()) for a in [2 * pi * k / 6 for k in range(6)]], "steel", FACE @ Y, .0050, .006)
    rib = []
    for k in range(36):                                             # the hoop just behind the rubber's edge
        a = 2 * pi * k / 36
        rib.append(FACE @ V((.080 * sin(a), .020 + .010 * cos(2 * a), .002 + .122 * cos(a))))
    loop(rib, "steel", .0042)
    for a, l in ((.0, .122), (pi / 2, .080), (pi, .120), (3 * pi / 2, .080)):
        wire([[FACE @ V((.045 * sin(a), .030, .045 * cos(a))), FACE @ V((l * .8 * sin(a), .036, l * .8 * cos(a))), FACE @ V((l * sin(a), .022 + .006 * cos(2 * a), .002 + l * cos(a)))]], "rusty", .0050)
    lathe([(0, -.095), (.026, -.095), (.030, -.060), (.030, -.030), (0, -.030)], "tar", FACE @ at(.034, 0, .026) @ Y, 28, lo=12)      # the lamp behind its eye
    # over it a colander: somebody's kitchen gave it a skull
    dome = lambda u, v: head(u, .5 + .5 * v, -.0075)[0]
    plate(lambda u, v: dome(u, .08 + .92 * v), 72, 30, .002, "alloy", FACE, dn=.0010, grid=(22, 6), back=0, rim=True)
    loop([FACE @ dome(k / 50, .08) for k in range(50)], "alloy", .0034)
    for j, vv in enumerate((.22, .34, .46, .58, .70, .82)):
        n = (30, 28, 24, 20, 14, 8)[j]
        for k in range(n):
            u = (k + .5 * (j % 2)) / n
            p, out = dome(u, vv), head(u, .5 + .5 * vv)[1]
            if p.y > -.03 or p.z > .09:
                lathe([(0, 0), (.0036, 0), (.0036, .0008), (0, .0008)], "mark", FACE @ frm(p, p + out, (0, -1, .02)), 10, bevel=0, lo=False)
    # the straps: from the tabs to a pad at the back
    pad = head(0, .56, .006)[0]
    for i, turn in enumerate(TABS):
        (u0, v0), (u1, v1) = rim_at(turn, .86), rim_at(turn)
        far = .56 + (.03 if v1 > .5 else -.03)
        u2 = u1 if turn == 90 else float(u1 > .5)
        if turn == 90:                                              # (over the crown and down the back)
            pts = [face_skin(u0, v0, .0035), face_skin(u1, v1, .0030), *(head(.5, x, .003)[0] for x in (.93, .985)), *(head(0, x, .003)[0] for x in (.97, .90, .80, .70)), pad + V((0, 0, .010))]
        else:
            pts = [face_skin(u0, v0, .0035), face_skin(u1, v1, .0030)] + [head(u1 + (u2 - u1) * x, v1 + (far - v1) * x, .003)[0] for x in (.25, .5, .75)] + [head(u2, far, .004)[0]]
        ribbon(FACE, pts, .0165, .0022, "web", (0, 0, 0))
        c, d = V(pts[2]), (V(pts[3]) - V(pts[1])).normalized()
        out = V((c.x, c.y * .6, c.z * .6)).normalized()
        B = FACE @ frm(c + out * .0025, c + out * .0025 + d, out)
        loop([B @ V((x, -.0012, zz)) for x, zz in frame((0, 0), (.0115, .0085), .003)], "steel", .0021)
        wire([[B @ V((-.0115, -.0025, .001)), B @ V((.0115, -.0025, .001))]], "steel", .0016, lo=False)
        for j in (-1, 1):                                           # the tab's stitches
            a, b = FACE @ (V(pts[0]) + V((0, 0, .004 * j))), FACE @ (V(pts[1]).lerp(V(pts[0]), .3) + V((0, 0, .004 * j)))
            wire([[a.lerp(b, (k + .1) / 5), a.lerp(b, (k + .7) / 5)] for k in range(5)], "dial", .0007, lo=False)
    thin(lambda u, v: pad + V(((2 * u - 1) * .026 * (1 - .3 * (2 * v - 1) ** 2), .003 - .006 * (2 * u - 1) ** 2, (2 * v - 1) * .026 * (1 - .3 * (2 * u - 1) ** 2))), 14, 14, .004, "leather", FACE, grid=(4, 4), dn=.0006)


def neck():
    """An elbow off a drawing lamp: a foot bolted through the hob, a post, a ball that lets it look about at MASK_AT."""
    bind(STILL)
    foot = V((OX, .186, HOB))
    lathe([(0, 0), (.040, 0), (.042, .004), (.040, .010), (.024, .013), (.020, .030), (.0165, .034), (0, .034)], "cast", M.Translation(foot), 40)
    bolts([(foot + V((.031 * cos(a), .031 * sin(a), .012)), M()) for a in (.8, 2.4, 3.9, 5.5)], "rusty", None, .0060, .006)
    neck_ = MASK_AT + V((0, 0, -.046))
    pipe(foot + V((0, 0, .030)), neck_, .0125, "steel", 24)
    lathe([(0, 0), (.0175, 0), (.0175, .022), (0, .022)], "brass", frm(foot.lerp(neck_, .45), neck_), 24)
    # the cup of its ball joint, pinched by a clamp with a wing nut
    lathe([(0, -.052), (.0170, -.052), (.0170, -.036), (.0290, -.022), (.0315, -.006), (.0300, .005), (.0262, .007), (0, .007)], "cast", M.Translation(MASK_AT), 40)
    lathe([(.0300, -.014), (.0340, -.014), (.0340, -.001), (.0300, -.001)], "steel", M.Translation(MASK_AT), 40, lo=16)
    for s in (-1, 1):
        box((.004, .024, .015), "steel", M.Translation(MASK_AT + V((s * .0045, .043, -.0075))), .001)
    pipe(MASK_AT + V((-.016, .046, -.0075)), MASK_AT + V((.014, .046, -.0075)), .0036, "steel", 12)
    for s in (-1, 1):
        box((.004, .010, .022), "brass", M.Translation(MASK_AT + V((.016, .046, -.0075 + s * .010))) @ M.Rotation(s * .35, 4, "X"), .0015)
    bind(to("Mask", "mask"))
    lathe([(.0255 * sin(pi * k / 14), -.0255 * cos(pi * k / 14)) for k in range(13)] + [(.0090, .0250), (.0090, .032), (0, .032)], "chrome", M.Translation(MASK_AT), 36, lo=14)
    box((.036, .024, .018), "cab", M.Translation(MASK_AT + V((0, -.002, .038))), .003)
    top = FACE @ V((0, .062, -.020))
    k = V((OX, .128, 1.185))
    for s in (-1, 1):
        for p, q in ((MASK_AT + V((0, -.002, .040)), k), (k, top)):
            a, b = p + V((s * .012, 0, 0)), q + V((s * .012, 0, 0))
            X = frm(a, b, (0, -1, .001))
            box((.0060, .022, (b - a).length + .020), "cab", X @ at(0, 0, (b - a).length / 2), .002)
    lathe([(0, -.019), (.0145, -.019), (.0145, .019), (0, .019)], "steel", M.Translation(k) @ AX, 28)
    # its spring, and the wires that go up it
    a, b = MASK_AT + V((.021, .004, .042)), FACE @ V((.024, .052, -.034))
    X = frm(a, b)
    n = 90
    wire([[X @ V((.0056 * cos(2 * pi * i / 8), .0056 * sin(2 * pi * i / 8), (b - a).length * i / n)) for i in range(n + 1)]], "steel", .0014, 3, lo=False)
    pipe(a, b, .0046, "steel", 8)
    for j, m in enumerate(("cable", "red", "cableb")):
        wire([[MASK_AT + V((-.016 - .002 * j, .010, .036)), k + V((-.024 - .004 * j, .026 + .005 * j, .000)), FACE @ V((-.030, .078 + .006 * j, -.030)), FACE @ V((-.020 + .008 * j, .066, .004))]], m, .0034)


# --------------------------------------------------------------------------- the hoses

def armoured(way, r, m, pitch=.0078):
    """A hose wound of steel strip: rounded ribs, a dark groove between them."""
    n = len(way) - 1
    C = [kit.spline(way[max(i - 1, 0)], way[i], way[i + 1], way[min(i + 2, n)], k / 24) for i in range(n) for k in range(24)] + [way[-1]]
    far = np.concatenate([[0], np.cumsum([(b - a).length for a, b in zip(C, C[1:])])])
    rows, turns = [], int(far[-1] / pitch)
    side = None
    for k in range(turns * 6 + 1):
        i = min(int(np.searchsorted(far, far[-1] * k / (turns * 6), "right")) - 1, len(C) - 2)
        p = C[i].lerp(C[i + 1], (far[-1] * k / (turns * 6) - far[i]) / (far[i + 1] - far[i]))
        d = (C[i + 1] - C[i]).normalized()
        side = d.orthogonal().normalized() if side is None else (side - d * side.dot(d)).normalized()
        rows.append((p, side, d.cross(side)))
    f = lambda u, v: (lambda q, k: q[0] + (q[1] * cos(2 * pi * u) + q[2] * sin(2 * pi * u)) * r * (.84 + .16 * abs(sin(pi * k / 6)) ** .6))(rows[round(v * turns * 6)], round(v * turns * 6))
    part = kit.surf(f, 20, turns * 6, .002, m, bevel=0, lo=False)
    kit._tube(part, [C], r * .92, 6, .003)
    part.reach = .0052                                              # (over the ribs' crests at the middle of its flats too)


def hoses():
    # HoseA: behind the cylinder and over the gauges, a stove's burner at its end; HoseB: up its left, a blowlamp's bell
    ways = {"HoseA": [(-.277, .196, .895), (-.288, .205, .960), (-.322, .226, 1.075), (-.392, .218, 1.200), (-.438, .140, 1.300), (-.446, .040, 1.345), (-.444, -.040, 1.346)],
            "HoseB": [(.377, .130, .872), (.387, .134, .930), (.424, .158, 1.040), (.452, .150, 1.170), (.446, .076, 1.292), (.428, -.010, 1.342), (.420, -.080, 1.332)]}
    for name, way in ways.items():
        way = [V(p) for p in way]
        root = ROOTS[name]
        bind(STILL, texel=1.2)
        s = -1 if name == "HoseA" else 1
        box((.030, .044, .036), "brass", M.Translation(root + V((0, 0, -.028))), .004)
        lathe([(0, 0), (.0140, 0), (.0140, .014), (.0110, .016), (.0110, .024), (0, .024)], "brass", M.Translation(root + V((0, -.020, -.028))) @ AY, 6)
        if name == "HoseB":                                         # its tap's lever
            box((.008, .010, .072), "lever", M.Translation(root + V((0, -.050, -.004))) @ M.Rotation(.35, 4, "Y"), .002)
        bind(to(name, name.lower()), texel=1.5)
        lathe([(0, -.012), (.0190, -.012), (.0190, .010), (.0165, .012), (.0165, .026), (0, .026)], "brass", M.Translation(root), 6)
        armoured(way, .0155, "steel")
        end, d = way[-1], (way[-1] - way[-2]).normalized()
        d = (d + V((0, 0, -.16))).normalized()
        X = frm(end - d * .012, end + d, (0, 0, 1))
        lathe([(0, 0), (.0185, 0), (.0185, .016), (.0130, .019), (.0130, .032), (.0165, .034), (.0165, .044), (0, .044)], "brass", X, 6)
        if name == "HoseA":
            lathe([(0, .040), (.0135, .040), (.0125, .056), (.0160, .066), (.0330, .078), (.0350, .083), (.0350, .097), (0, .097)], "alloy", X, 44, lo=18)
            for k in range(22):
                box((.0046, .0032, .0085), "mark", X @ M.Rotation(2 * pi * k / 22, 4, "Z") @ at(.0338, 0, .0905), .0006, lo=False)
            lathe([(0, .0965), (.0365, .0965), (.0375, .0985), (.0350, .1030), (.0240, .1060), (.0190, .1040), (0, .1045)], "edging", X, 44, lo=18)
        else:
            bell = [(.0135, .040), (.0135, .056), (.0200, .064), (.0275, .072), (.0275, .118), (.0310, .124)]
            thin(lambda u, v: _round(bell, u, v), 48, 25, .0020, "copper", X, grid=(20, [k / 5 for k in range(6)]), dn=.0007)
            lathe([(0, .058), (.026, .070), (.026, .076), (0, .076)], "tar", X, 28, lo=14)
            lathe([(0, .070), (.0085, .070), (.0065, .098), (.0030, .100), (0, .100)], "brass", X, 24)
            for k in range(7):
                lathe([(0, 0), (.0042, 0), (.0042, .0008), (0, .0008)], "mark", X @ M.Rotation(2 * pi * k / 7, 4, "Z") @ at(.0274, 0, .083) @ AX, 14, bevel=0, lo=False)
        # the spark's needle, on a clamp of its own; its cable tied along the outside of the hose, clear of it (or it is baked into its ribs)
        def beside(k, off):
            t, n = (way[k + 1] - way[k - 1]).normalized(), V((s, .35, 0))
            return way[k] + (n - t * n.dot(t)).normalized() * off
        lathe([(.0130, .046), (.0195, .046), (.0195, .054), (.0130, .054)], "steel", X, 28, lo=12)
        lathe([(0, 0), (.0050, 0), (.0062, .004), (.0050, .008), (.0062, .012), (.0050, .016), (.0062, .020), (.0040, .026), (0, .026)], "dial", X @ at(0, -.0235, .046), 20, lo=8)
        wire([[X @ V((0, -.0235, .070)), X @ V((0, -.040, .086)), X @ V((0, -.044, .112)), X @ V((0, -.022, .130)), X @ V((0, -.008, .128))]], "steel", .0022)
        wire([[X @ V((0, -.0235, .048)), X @ V((.004, -.030, .010)), *(beside(k, .0240) for k in (5, 4, 3, 2, 1)), root + V((s * .0240, .004, .004))]], "cable", .0032)
        for k in (3, 4):
            c, t = way[k], (way[k + 1] - way[k - 1]).normalized()
            lathe([(.0140, -.007), (.0175, -.007), (.0175, .007), (.0140, .007)], "tape", frm(c, c + t), 20, lo=9)


# --------------------------------------------------------------------------- the frame and the wheels

def angle(p, q, up, out, m="rusty", w=.030, th=.004):
    """A length of angle steel from p to q: one flange lies towards `out`, the other stands `up`."""
    p, q, up, out = V(p), V(q), V(up), V(out)
    z = (q - p).normalized()
    X = M(((up.x, out.x, z.x, p.x), (up.y, out.y, z.y, p.y), (up.z, out.z, z.z, p.z), (0, 0, 0, 1)))
    L = (q - p).length
    bar((w, th, L), m, X @ at(w / 2, 0, L / 2), .0008)
    bar((th, w, L), m, X @ at(0, w / 2, L / 2), .0008)


def weld(p, q, n=9):
    p, q = V(p), V(q)
    for k in range(n):
        c = p.lerp(q, (k + .5) / n) + V([R.uniform(-.0012, .0012) for _ in range(3)])
        lathe([(0, -.003), (.0042, -.002), (.0050, 0), (.0040, .002), (0, .003)], "solder", M.Translation(c) @ M.Rotation(R.uniform(-.5, .5), 4, "X"), 10, lo=False)


def chassis():
    bind(STILL, texel=.8)
    z = .212
    x0, x1 = -.470, .345
    for s in (-1, 1):                                               # (its front rail sags under the cylinder)
        dz = -.006 if s < 0 else 0
        angle((x0, s * .252, z + dz), (x1, s * .252, z), (0, 0, 1), (0, -s, 0), "cab")
    angle((x0, -.250, z - .002), (x0, .250, z + .004), (0, 0, 1), (1, 0, 0), "cab")
    angle((x1, .250, z + .004), (x1, -.250, z + .004), (0, 0, 1), (-1, 0, 0), "rusty")
    angle((-.244, .250, z + .004), (-.244, -.250, z + .002), (0, 0, 1), (-1, 0, 0), "rusty")
    box((.226, .372, .006), "sheet", at(-.356, -.061, .238), .001)     # the shelf the cylinder stands on
    box((.560, .480, .005), "soot", at(OX, 0, .236), .001)
    for a, b in (((x0 + .004, -.256, z), (x0 + .004, -.256, z + .026)), ((-.244, -.256, z + .002), (-.244, -.256, z + .028)), ((x1 - .004, -.256, z), (x1 - .004, -.256, z + .028)), ((x0 - .004, .24, z + .028), (x0 + .03, .254, z + .028)), ((-.36, -.125, .242), (-.30, -.125, .242))):
        weld(a, b)
    # an upright of bent angle holds the cylinder's foot
    for y in (-.124, .124):
        thin(lambda u, v: V((-.367 + .044 * (2 * u - 1) * (1 - .3 * v), y * (1 - .15 * v * v), .238 + .060 * v)), 8, 10, .004, "rusty", grid=(2, 3), dn=.0010)
    for k, p in enumerate(WHEELS):
        r = p.z
        if k == 3:                                                  # its back left one stands outside, on an arm of its own
            angle((.300, .222, .214), (.300, .222, p.z - .020), (1, 0, 0), (0, 1, 0), "rusty", .036)
            pipe((.300, p.y, p.z), (p.x + .024, p.y, p.z), .0085, "steel", 18)
            box((.010, .060, .060), "rusty", at(.312, p.y, p.z), .002)
            lathe([(0, 0), (.0150, 0), (.0150, .010), (0, .010)], "rusty", at(p.x + .020, p.y, p.z) @ AX, 6)
            continue
        half = (.026, .021, .022)[k]
        top = z - .010 if k else z - .008
        box((2 * half + .034, .078, .005), "steel", at(p.x, p.y, z - .002), .001)
        bolts([(V((p.x + a * (half + .010), p.y + b * .030, z - .007)), M()) for a in (-1, 1) for b in (-1, 1)], "rusty", None, .0060, .006)
        for s in (-1, 1):
            thin(lambda u, v: V((p.x + s * (half + .004 + .002 * v), p.y + (2 * u - 1) * s * (.014 + .020 * v ** 1.5), p.z - .014 + (z - .004 - p.z + .014) * v)), 10, 14, .004, "steel" if k != 1 else "cab", grid=(2, 4), dn=.0006)
            lathe([(0, 0), (.0115, 0), (.0115, .008), (0, .008)], "rusty", M.Translation(p + V((s * (half + .003), 0, 0))) @ (AX if s > 0 else AX.inverted()), 6)
        pipe(p - V((half + .006, 0, 0)), p + V((half + .006, 0, 0)), .0062, "steel", 14)


def wheels():
    for k, p in enumerate(WHEELS):
        bind(to(f"AccentWheel{k}", f"wheel{k}"), texel=1.2)
        X = M.Translation(p) @ (AX if p.x > 0 else AX.inverted()) @ M.Rotation(.6 * k, 4, "Z")
        r, w = p.z, (.021, .016, .017, .015)[k]
        tyre = [(r * .74, -w * .80), (r * .84, -w), (r * .95, -w * .84), (r, -w * .35), (r, w * .35), (r * .95, w * .84), (r * .84, w), (r * .74, w * .80)]
        if k == 1:                                                  # an iron one, off a workshop's cart
            felloe = [(r * .82, 0), (r * .82, -w * .9), (r * .87, -w), (r * .985, -w), (r, -w * .8), (r, w * .8), (r * .985, w), (r * .87, w), (r * .82, w * .9), (r * .82, 0)]
            plate(lambda u, v: _round(felloe, u, v), 96, 36, .002, "cast", X, dn=.0010, bevel=0, grid=(32, [k / 9 for k in range(10)]), rim=False)
            lathe([(0, -w * 1.15), (.020, -w * 1.15), (.022, 0), (.020, w * 1.15), (0, w * 1.15)], "cast", X, 30)
            for j in range(5):
                box((r * .66, .015, .012), "cast", X @ M.Rotation(2 * pi * j / 5, 4, "Z") @ at(r * .50, 0, 0), .003)
            continue
        cut_ = lambda u, v: _round(tyre, u, v) - (V((cos(2 * pi * u), sin(2 * pi * u), 0)) * .006 * bump(u - (.3 + .2 * k), .012) * (.2 < v < .8))
        plate(cut_, 110, 28, .004, ("tyre", "", "tyre2", "tyre")[k], X, bevel=0, grid=(32, [j / 7 for j in range(8)]), rim=False)
        if k == 3:                                                  # a barrow's: spokes and a tin rim
            thin(lambda u, v: _round([(r * .77, -w), (r * .72, -w * .6), (r * .72, w * .6), (r * .77, w)], u, 1 - v), 72, 12, .002, "chrome", X, grid=(28, 3))
            lathe([(0, -.022), (.017, -.022), (.017, -.016), (.011, -.012), (.011, .012), (.017, .016), (.017, .022), (0, .022)], "chrome", X, 28)
            for j in range(12):
                if j == 7:
                    continue
                s, a = (1 if j % 2 else -1), 2 * pi * j / 12
                b = a + (.5 if j % 4 < 2 else -.5)
                wire([[X @ V((.013 * cos(b), .013 * sin(b), s * .018)), X @ V((r * .73 * cos(a), r * .73 * sin(a), s * .003))]], "steel", .0026)
        else:
            m = ("olive", "", "alloy")[k]
            disc = [(0, -w * .5), (r * .30, -w * .5), (r * .34, -w * .15), (r * .62, -w * .15), (r * .70, -w * .95), (r * .77, -w * .95), (r * .77, w * .95), (r * .70, w * .95), (r * .62, w * .15), (r * .34, w * .15), (r * .30, w * .9), (0, w * .9)]
            lathe(disc, m, X, 52, .001, lo=26)
            for s in (-1, 1):
                for j in range(5 - k):
                    a = 2 * pi * j / (5 - k)
                    lathe([(0, 0), (r * .085, 0), (r * .085, .001), (0, .001)], "mark", X @ at(r * .48 * cos(a), r * .48 * sin(a), s * (w * .15) - (.0004 if s > 0 else .0006)), 16, bevel=0, lo=False)


# --------------------------------------------------------------------------- what else it carries

def accumulator():
    """What runs its motors: a lorry's battery on the corner of the frame."""
    bind(STILL)
    X = at(-.358, -.188, .241, rz=radians(3))
    box((.156, .100, .128), "bakelite", X @ at(0, 0, .064), .004)
    box((.162, .106, .010), "bakelite", X @ at(0, 0, .010), .003)
    box((.164, .108, .016), "bakelite", X @ at(0, 0, .126), .003)
    for s in (-1, 1):
        for k in range(4):
            box((.006, .003, .084), "bakelite", X @ at(-.055 + .037 * k, s * .0515, .066), .001, lo=False)
    for k in range(3):
        lathe([(0, 0), (.0125, 0), (.0125, .006), (.0100, .010), (.0040, .010), (.0040, .012), (0, .012)], ("brass", "bakelite", "bakelite")[k], X @ at(-.045 + .045 * k, .012, .133), 8, lo=8)
    for s, m, end in ((-1, "cable", V((-.244, -.060, .420))), (1, "red", V((-.244, -.080, .455)))):
        p = X @ V((s * .060, -.030, .133))
        lathe([(0, 0), (.0085, 0), (.0070, .018), (0, .018)], "solder", M.Translation(p), 16)
        box((.030, .017, .010), "solder", M.Translation(p + V((-.004, 0, .011))) @ M.Rotation(.4 * s, 4, "Z"), .002)
        wire([[p + V((-.002, 0, .012)), p + V((.012, -.004, .042)), V((-.290 + .012 * s, -.150, .455)), end + V((-.030, -.012, .010)), end + V((.004, 0, 0))]], m, .0048)
    hold = lambda u, v: X @ (lambda q: V((-.018 + .026 * (v - .5), q[0], q[1])))(prof(((0, -.056, .002), (.30, -.0565, .128), (.36, -.050, .1365), (.64, .050, .1365), (.70, .0565, .128), (1, .056, .002)), u))
    thin(hold, 40, 3, .003, "leather", grid=(9, 1), dn=.0006, bevel=.0005)


def satchel():
    """The bag the mask came in, hung on its left by its own strap: something round is still inside."""
    bind(STILL)
    X = at(OX + W + .034, -.118, .432, rx=radians(-3))              # (out of its side is +x)

    def sack(u, v, off=0.0, flat=False):
        t = 2 * pi * u
        z = -.112 + .216 * v
        c, s = cos(t), sin(t)
        k = (abs(c) ** 3.2 + abs(s) ** 3.2) ** (-1 / 3.2)
        shut = 0 if flat else min(1, (v + .015) / .10, (1.03 - v) / .16) ** .45
        thick = (.031 - .010 * v) * shut
        y = (.100 - .008 * v) * k * s
        x = thick * k * c + (.015 * bump(math.hypot(y - .020, z + .040), .042) + .0035 * sin(38 * y + 30 * z + 5 * N.noise(V((y, z, 0)) * 14)) + .0028 * sin(70 * z + 22 * y)) * (c > 0) * shut
        return X @ V((max(x + (off if c > 0 else 0), -.031), y, z - .010 * (1 - (y / .10) ** 2) * (1 - v)))
    plate(sack, 90, 60, .002, "cloth2", None, None, .0010, 0, grid=(18, [0, .001, .04, .12, .3, .5, .7, .9, .999, 1]), rim=False, reach=.005,
          low=lambda u, v: sack(u, v, flat=v in (0, 1)))                     # (the game mesh is closed at both ends: no hole to look into)
    flap = lambda u, v: sack((.2325 * (1 - 2 * u)) % 1, 1.0 - (.56 - .10 * abs(2 * u - 1) ** 3) * v, .0050 + .0030 * v * abs(sin(9 * u)))
    thin(flap, 44, 26, .0025, "cloth2", grid=(10, 5), dn=.0008)
    wire([[flap(.03 + .94 * k / 30, .965) + V((.0012, 0, 0)) for k in range(31)]], "web", .0008, lo=False)
    p = flap(.52, .86)
    lathe([(0, 0), (.0085, 0), (.0085, .003), (.006, .0045), (0, .0045)], "brass", M.Translation(p) @ AX, 20)
    # the strap goes up to a hook under the hob
    H = V((OX + W + .020, -.128, .872))
    for s, y1 in ((-1, -.006), (1, .006)):
        a = X @ V((-.004, s * .092, .070))
        pts = [a, a + V((.002, -s * .006, .080)), V((H.x + .002, H.y + s * .030, H.z - .110)), V((H.x, H.y + y1, H.z - .004))]
        rows = tuple((k / 3, *q) for k, q in enumerate(pts))
        thin(lambda u, v: V(prof(rows, v)) + V((.004 * sin(3 * v) * (2 * u - 1), .0125 * (2 * u - 1) * (1 - .35 * v), 0)), 4, 26, .0024, "web", grid=(1, 7), dn=.0008, bevel=.0004)
    wire([[V((OX + W - .004, H.y, H.z + .012)), V((OX + W + .022, H.y, H.z + .010)), H + V((.012, 0, -.004)), H + V((.018, 0, .014))]], "rusty", .0044)


def build():
    kit.PARTS.clear()
    materials()
    group(NAME)
    shell()
    splashback()
    hob()
    taps()
    door()
    drawer()
    oven()
    works()
    cylinder()
    gauges()
    rubber()
    filter_()
    skull()
    neck()
    hoses()
    chassis()
    wheels()
    accumulator()
    satchel()
