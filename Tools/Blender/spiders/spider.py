"""The spider: a black Soviet sewing machine that walks on needles. Front is -y, its left +x, metres; z = 0 is what it stands on
(the floor, a wall, the ceiling).

Its bed is broken off before the needle, so the head hangs out ahead and the needle stabs in the open. What the game moves: Needle
(up and down), Lever, Wheel (about WHEEL_AT along y), Yarn (about YARN_AT along x), and the legs' thighs and shins."""
import math
import random
from math import cos, pi, radians, sin

import numpy as np
from mathutils import Matrix as M, Vector as V, geometry

from guards import kit
from guards.kit import AX, AY, MT, at, bind, bolts, box, flat, frm, lathe, mat, motor, pipe, principled, surf, wire
from nurses.stuff import bar, bump, plate, prof, to
from workers.truck import loop

HEAD = V((0, -.190, 0))
WHEEL_AT = V((0, .205, .388))
YARN_AT, YARN_R, YARN_HALF = V((0, .318, .205)), .088, .078
SIZE = 1.15                                     # everything here is a real machine's size; the game's is this much bigger
NEEDLE, LEVER = (-.020, .022), (-.012, .012)         # how far the needle and its lever go down and up (SpiderStitch's)
STILL = to("Body", "body")
R = random.Random(11)

# (each leg: which side, where its hip is along the body, the angle it points at off the side, how far its foot stands)
LEGS = [(s, y, a, r) for s in (-1, 1) for y, a, r in ((-.088, 57, .50), (-.012, 20, .46), (.066, -16, .46), (.145, -50, .50))]


def materials():
    kit.materials()
    kit.group("Spider")
    own = dict(
        # black japan lacquer, once like a piano, worn to the iron where hands and work went
        japan=dict(base=(.0125, .0118, .0115), rough=.17, under=(.26, .235, .21), edge=.95, dirt=.95, second=(.022, .017, .014), cover=.42, rust=.38, bump=.18),
        iron=dict(base=(.055, .053, .052), rough=.52, metal=.55, under=(.34, .33, .31), edge=1.0, dirt=1.4, second=(.060, .044, .034), cover=.45, rust=.60, bump=.5),
        leaf=dict(base=(.46, .275, .075), rough=.34, metal=.75, under=(.05, .04, .03), bare=0, edge=.2, dirt=.6, second=(.20, .115, .035), cover=.44, bump=.05),
        chrome=dict(base=(.46, .455, .44), rough=.20, metal=.97, under=(.30, .27, .24), edge=.5, dirt=.9, rust=.28, bump=.10),
        needle=dict(base=(.50, .495, .48), rough=.20, metal=.98, under=(.22, .18, .15), edge=.3, dirt=.6, rust=.22, bump=.06),
        brass=dict(base=(.30, .185, .072), rough=.38, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.06),
        ply=dict(base=(.23, .145, .072), rough=.55, under=(.34, .25, .15), bare=0, edge=.8, dirt=1.2, second=(.11, .065, .035), cover=.44, bump=.35),
        string=dict(base=(.30, .285, .25), rough=.95, under=(.22, .20, .16), bare=0, edge=.2, dirt=1.2, second=(.17, .16, .14), cover=.46, scale=2, bump=.6),
        wool=dict(base=(.30, .018, .016), rough=.95, under=(.20, .02, .02), bare=0, edge=.2, dirt=1.0, second=(.17, .012, .012), cover=.46, scale=2, bump=.6),
        velvet=dict(base=(.20, .012, .020), rough=.98, under=(.12, .02, .02), bare=0, edge=.4, dirt=1.3, second=(.09, .010, .012), cover=.46, scale=2, bump=.5),
        tape=dict(base=(.40, .29, .085), rough=.8, under=(.25, .2, .12), bare=0, edge=.4, dirt=1.4, second=(.27, .20, .08), cover=.44, bump=.3))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    MT["bead"] = flat("bead", (.40, .36, .28), .15)
    MT["bead2"] = flat("bead2", (.03, .10, .22), .15)
    MT["lit"] = flat("lit", (.02, .03, .03), .1)
    b = principled(MT["lit"])
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (1, .62, .22, 1), 3.0


def skin(f, nu, nv, m, grid, dn=0.0, reach=.0045, low=None, th=.002):
    """A closed shape, f(round, along): its game mesh is its face alone, taken on a grid."""
    plate(f, nu, nv, th, m, None, None, dn, 0, grid=grid, rim=False, reach=reach, low=low)


# --------------------------------------------------------------------------- the casting

# (the share of the way from the bed up the pillar and forward along the arm: y, z, half width across, half thickness)
SPINE = ((0, .112, .182, .066, .074), (.07, .114, .200, .052, .055), (.24, .118, .268, .041, .044), (.44, .108, .342, .042, .046), (.58, .068, .388, .040, .044),
         (.72, .000, .399, .035, .037), (.88, -.095, .398, .032, .034), (1, -.170, .396, .033, .036))


def power(t, n):
    c, s = cos(t), sin(t)
    k = (abs(c) ** n + abs(s) ** n) ** (-1 / n)
    return c * k, s * k


def cast(u, v, off=0.0):
    """The skin of the pillar and the arm: u round it from its left side over its outside, v along it."""
    y, z, a, b = prof(SPINE, v)
    y0, z0, *_ = prof(SPINE, max(0, v - .004))
    y1, z1, *_ = prof(SPINE, min(1, v + .004))
    t = V((0, y1 - y0, z1 - z0)).normalized()
    out = V((0, t.z, -t.y))                                         # (up the pillar: backwards; along the arm: up)
    c, s = power(2 * pi * u, 2.7)
    p = V((0, y, z)) + V((c * a, 0, 0)) + out * s * b
    n = (V((c / a, 0, 0)) + out * (s / b)).normalized()
    return p + n * (off - .004 * bump((p - V((.040, .080, .380))).length, .022))


HEADS = ((.258, .002, .002), (.2585, .025, .024), (.266, .031, .030), (.350, .0335, .0315), (.428, .0345, .0320), (.441, .030, .028), (.447, .018, .017), (.449, .002, .002))


def head_skin(u, v):
    z = .258 + .191 * v
    a, b = prof(HEADS, z)
    c, s = power(2 * pi * u, 4.2)
    return HEAD + V((c * a, s * b, z))


def scroll(path, turns, r, way=1, a0=0.0, n=60):
    """A curl of the ornament, from its middle out: points in the plane of (along, up)."""
    out = []
    for k in range(n + 1):
        t = k / n
        a = a0 + way * turns * 2 * pi * t
        out.append((path[0] + r * t ** .8 * cos(a), path[1] + r * t ** .8 * sin(a)))
    return out


def ornament():
    """Gold leaf on both sides of the arm and the pillar, rubbed off in places."""
    for side in (0, 1):
        def on(along, up):                                          # along: v; up: -1..1 across the side
            u = up * .165
            return cast((u if side == 0 else .5 - u) % 1, along, .0004)
        lines = []
        for up in (-.95, .95):                                      # the two bordering lines
            lines += [[on(.22 + .74 * k / 60, up) for k in range(a, b)] for a, b in ((0, 13), (15, 34), (36, 61))]
        for c, r, w, a in ((.80, .74, 1, .4), (.685, .74, -1, 2.4), (.905, .70, -1, .2), (.57, .70, 1, 3), (.45, .72, 1, 1.5), (.33, .72, -1, 4)):
            S = scroll((0, 0), 1.9, 1, w, a)
            lines.append([on(c + p[0] * r * .062, p[1] * r) for p in S])
            for k in range(3):                                      # leaves off the curl
                p = S[26 + 12 * k]
                q = (p[0] * 1.38 + .12 * w, p[1] * 1.38)
                if abs(q[1] * r) < .92:
                    lines.append([on(c + (p[0] + (q[0] - p[0]) * t) * r * .062, (p[1] + (q[1] - p[1]) * t + .10 * sin(pi * t)) * r) for t in (0, .35, .7, 1)])
        wire([l for l in lines if len(l) > 2], "leaf", .0014, lo=False)


# (where the bed is snapped off: across, along)
CRACK = ((-1, -.86, -.60, -.52, -.30, -.12, -.02, .14, .30, .42, .66, .80, 1), (-.070, -.092, -.101, -.088, -.110, -.116, -.099, -.108, -.090, -.112, -.104, -.082, -.062))


def body():
    bind(STILL)
    skin(cast, 120, 150, "japan", (20, 26), .0006)
    skin(head_skin, 96, 70, "japan", (24, [0, .02, .06, .5, .90, .955, .985, 1]), .0004)
    ornament()
    # the bed: a slab with rolled edges, snapped off across the front
    def bed(u, v):
        c, s = power(2 * pi * u, 9)
        y = .040 + s * .168
        if s < 0:                                                   # the break
            y = max(y, float(np.interp(c, *CRACK)))
        k = 1 - .05 * max(0, abs(v * 2 - 1) - .75) / .25
        return V((c * .080 * k, .040 + (y - .040) * k, .152 + .036 * v))
    skin(bed, 160, 12, "japan", (56, [0, .12, .88, 1]), .0006)
    for z, m in ((.1875, "japan"), (.1530, "iron")):
        surf(lambda u, v: (lambda p: V((p.x * v, .040 + (p.y - .040) * v, z)))(bed(u if z > .17 else 1 - u, 0 if z < .17 else 1)), 160, 6, .003, m, None)
    box((.060, .045, .002), "chrome", at(0, -.088, .1912), .0006)     # what is left of the needle plate
    bar((.030, .080, .0018), "chrome", at(.055, .000, .1914), .0005)  # the slide over the shuttle
    bolts([(V((x, y, .1922)), M()) for x, y in ((-.022, -.074), (.022, -.074), (-.064, .180), (.064, .180))], "steel", None, .0045, .002)
    # the box of drives it stands on
    box((.130, .305, .063), "iron", at(0, .035, .1265), .008)
    box((.100, .250, .016), "iron", at(0, .030, .090), .006)
    for s in (-1, 1):
        for k in range(3):
            bolts([(V((s * .0655, -.05 + .078 * k, .124)), M.Rotation(s * pi / 2, 4, "Y"))], "rusty", None, .0065, .005)
    # the works' badge at the foot of the pillar
    lathe([(0, 0), (.017, 0), (.017, .0015), (.0145, .0022), (.0145, .0012), (0, .0012)], "brass", M.Translation(cast(0, .30)) @ AX @ M.Diagonal((1.35, 1, 1, 1)), 40)


def face():
    """The end of the arm: an engraved plate with the slot of the thread lever, the needle and the foot under it."""
    bind(STILL, texel=1.3)
    y = HEAD.y - .0315
    box((.050, .0070, .142), "chrome", at(0, y + .00075, .350), .0012)
    box((.007, .003, .066), "tar", at(0, y - .0020, .380), .001, lo=False)
    for r in (.006, .011, .016):
        loop([V((r * cos(a), y - .0030, .310 + r * sin(a) * 1.3)) for a in [2 * pi * k / 40 for k in range(40)]], "tar", .0006)
    bolts([(V((x, y - .003, z)), AY) for x, z in ((0, .4135), (-.017, .287), (.017, .287))], "steel", None, .0042, .002)
    # the needle's bar in its sleeve, the presser's behind it with two bent toes
    lathe([(0, .236), (.0105, .236), (.0115, .240), (.0115, .262), (0, .262)], "chrome", M.Translation(HEAD), 28)
    q = HEAD + V((0, .021, 0))
    pipe(q + V((0, 0, .262)), q + V((0, 0, .150)), .0048, "chrome", 18)
    box((.016, .012, .022), "chrome", M.Translation(q + V((0, -.002, .150))), .002)
    for s in (-1, 1):                                               # the foot, its toes bent apart like jaws
        toe = [q + V(p) for p in ((s * .005, -.002, .146), (s * .013, -.006, .128), (s * .023, -.022, .112), (s * .027, -.048, .106), (s * .021, -.070, .114))]
        wire([toe], "chrome", .0048)
    lathe([(0, 0), (.009, 0), (.009, .004), (0, .004)], "steel", M.Translation(q + V((.010, -.002, .152))) @ AX, 18)
    # the thread's tension: two discs, a spring, a knurled nut, on its left cheek
    X = M.Translation(HEAD + V((.033, 0, .338))) @ AX
    pipe(X @ V((0, 0, -.006)), X @ V((0, 0, .028)), .0048, "steel", 12)
    for z, r in ((.002, .0150), (.0065, .0150)):
        lathe([(0, z), (r, z + (.002 if z < .004 else 0)), (r, z + .0032), (0, z + .0025)], "chrome", X, 36)
    lathe([(0, .009), (.0075, .009), (.0055, .012), (.0075, .015), (.0055, .018), (.0075, .021), (0, .021)], "steel", X, 24)
    lathe([(0, .021), (.0095, .021), (.0095, .030), (.0070, .033), (0, .033)], "brass", X, 24)
    bind(to("Needle", "needle"), texel=1.4)
    pipe(HEAD + V((0, 0, .300)), HEAD + V((0, 0, .196)), .0052, "chrome", 20)
    lathe([(0, .184), (.0115, .184), (.0125, .187), (.0125, .206), (.0115, .209), (0, .209)], "steel", M.Translation(HEAD), 24)
    lathe([(0, 0), (.0042, 0), (.0042, .012), (.0055, .013), (.0055, .017), (0, .017)], "steel", M.Translation(HEAD + V((-.007, 0, .198))) @ M.Rotation(-pi / 2, 4, "Y"), 18)
    lathe([(0, .026), (.0008, .029), (.0030, .058), (.0052, .090), (.0062, .120), (.0062, .158), (.0078, .162), (.0078, .190), (0, .190)], "needle", M.Translation(HEAD), 24)
    box((.0036, .014, .014), "tar", M.Translation(HEAD + V((0, 0, .074))), .001, lo=False)
    bind(to("Lever", "lever"), texel=1.3)
    P = [V((0, y + .004, .376)), V((0, y - .018, .384)), V((0, y - .034, .398)), V((0, y - .040, .405))]
    wire([P], "chrome", .0034)
    loop([P[-1] + V((0, .0065 * cos(a) - .004, .0065 * sin(a) + .004)) for a in [2 * pi * k / 20 for k in range(20)]], "chrome", .0024)
    # its little work lamp, turned on the needle
    bind(STILL, texel=1.2)
    L = V((.074, -.168, .300))
    wire([[V((.032, -.110, .392)), V((.056, -.112, .390)), V((.076, -.132, .366)), L + V((.010, .012, .024))]], "steel", .0042)
    X = frm(L + V((.012, .014, .026)), HEAD + V((.004, -.030, .110)))
    lathe([(0, 0), (.009, 0), (.011, .010), (.021, .030), (.0245, .046), (.0225, .046), (.0190, .031), (.009, .014), (0, .014)], "japan", X, 36)
    bind(to("Eye", "eye"))
    lathe([(0, .013), (.006, .014), (.0125, .027), (.0125, .034), (.008, .042), (0, .0445)], "lit", X, 24)


def drives():
    """The hand wheel, and the motor that somebody gave it, with a belt."""
    bind(STILL)
    pipe((0, .090, WHEEL_AT.z), (0, .222, WHEEL_AT.z), .0095, "chrome", 20)
    lathe([(0, 0), (.022, 0), (.022, .018), (.014, .022), (0, .022)], "japan", M.Translation((0, .138, WHEEL_AT.z)) @ AY.inverted(), 30)
    C = V((-.063, .120, .238))
    lathe([(0, -.052), (.018, -.052), (.026, -.042), (.026, .040), (.021, .050), (.010, .053), (.010, .060), (0, .060)], "japan", M.Translation(C) @ AY.inverted(), 40)
    for k in range(9):
        a = 2 * pi * k / 9
        bar((.004, .056, .005), "tar", M.Translation(C) @ M.Rotation(a, 4, "Y") @ at(0, -.004, .0257), .001)
    box((.030, .034, .014), "iron", at(-.044, .118, .250), .003)
    box((.018, .012, .024), "brass", M.Translation(C + V((-.004, -.02, .030))) @ M.Rotation(radians(84), 4, "Y"), .002)
    lathe([(0, .055), (.013, .055), (.010, .066), (.013, .072), (0, .072)], "steel", M.Translation(C) @ AY.inverted(), 24)
    y = C.y + .066
    a, b, ra, rb = V((C.x, y, C.z)), V((0, y, WHEEL_AT.z)), .0115, .030
    d = (b - a).normalized()
    n = V((-d.z, 0, d.x))
    t0 = math.atan2(n.z, n.x)
    way = [a + V((cos(t0 + pi * k / 10), 0, sin(t0 + pi * k / 10))) * ra for k in range(11)] + [b + V((cos(t0 + pi + pi * k / 14), 0, sin(t0 + pi + pi * k / 14))) * rb for k in range(15)]
    loop(way, "rubber", .0036)
    lathe([(0, -.022), (.032, -.022), (.028, -.018), (.032, -.014), (0, -.014)], "steel", M.Translation(WHEEL_AT) @ AY.inverted(), 32)
    wire([[C + V((-.008, -.050, .006)), C + V((-.012, -.085, -.01)), V((-.080, .02, .200)), V((-.050, -.02, .180))]], "cable", .0040)
    bind(to("Wheel", "wheel"), texel=1.1)
    lathe([(0, -.010), (.018, -.010), (.020, .000), (.017, .014), (.012, .019), (0, .019)], "chrome", M.Translation(WHEEL_AT) @ AY.inverted(), 32)
    skin(lambda u, v: WHEEL_AT + V((cos(2 * pi * u) * (.0655 + .0085 * cos(2 * pi * v)), .0110 * sin(-2 * pi * v), sin(2 * pi * u) * (.0655 + .0085 * cos(2 * pi * v)))), 72, 16, "chrome", (28, 8))
    for k in range(5):
        t = 2 * pi * k / 5 + .3
        e = V((cos(t), 0, sin(t)))
        side = V((-sin(t), 0, cos(t)))
        P = [WHEEL_AT + e * r + side * .009 * sin(pi * (r - .014) / .046) for r in (.014, .030, .046, .060)]
        wire([P], "japan", .0052)


def yarn():
    """What it spins with: a great reel of grey yarn behind it, a few turns of red over it."""
    bind(STILL)
    for s in (-1, 1):
        x = s * (YARN_HALF + .017)
        wire([[V((s * .050, .172, .125)), V((x + s * .004, .186, .125)), V((x + s * .006, .240, .140)), V((x + s * .002, .285, .172)), V((x, YARN_AT.y, YARN_AT.z))]], "iron", .0080)
        lathe([(0, 0), (.014, 0), (.014, .008), (.007, .010), (.007, .018), (0, .018)], "steel", M.Translation((x, YARN_AT.y, YARN_AT.z)) @ (AX if s > 0 else M.Rotation(-pi / 2, 4, "Y")), 24)
    bind(to("Yarn", "yarn"))
    X = M.Translation(YARN_AT) @ AX
    for s in (-1, 1):
        z = s * (YARN_HALF + .003)
        lathe([(0, z - .004), (.092, z - .004), (.095, z), (.092, z + .004), (0, z + .004)], "ply", X, 56).reach = .0055
        bolts([(X @ V((.055 * cos(a), .055 * sin(a), z + s * .004)), AX if s > 0 else M.Rotation(-pi / 2, 4, "Y")) for a in (.4, 2.5, 4.6)], "rusty", None, .005, .003)

    def wound(u, v):
        z = (2 * v - 1) * YARN_HALF
        a = 2 * pi * u
        w = abs(sin((z + .010 * sin(a)) / .0052 * pi)) ** .6
        r = YARN_R - .012 + .008 * cos(z / YARN_HALF * 1.2) + .0028 * w + .004 * sin(3 * z / YARN_HALF + 1.3 * sin(a))
        return X @ V((r * cos(a), r * sin(a), z))
    calm = lambda u, v: X @ V(((YARN_R - .003 + .006 * cos((2 * v - 1) * 1.2) - .004) * cos(2 * pi * u), (YARN_R - .003 + .006 * cos((2 * v - 1) * 1.2) - .004) * sin(2 * pi * u), (2 * v - 1) * YARN_HALF))
    skin(wound, 90, 190, "string", (32, 6), 0, .0070, calm)
    for m, n, z0, wd in (("string", 7, -.03, .055), ("string", 6, .035, -.05), ("wool", 5, .030, .030)):      # loose turns laid across
        for k in range(n):
            f, z1 = R.uniform(0, 6), z0 + R.uniform(-.02, .02)
            wire([[X @ V(((YARN_R + .0010) * cos(a), (YARN_R + .0010) * sin(a), z1 + wd * .5 * sin(a + f))) for a in [2 * pi * i / 44 for i in range(45)]]], m, .0024, lo=False)


def thread():
    """Its spools, the thread through all its guides to the needle, and the pincushion."""
    bind(STILL, texel=1.2)
    for y, m, h, r0, r1 in ((-.012, "string", .066, .0250, .0170), (-.078, "wool", .044, .0165, .0165)):
        top = .398 + .035
        Y = M.Translation((0, y, top)) @ M.Rotation(radians(-5 if m == "wool" else 4), 4, "X")
        pipe(Y @ V((0, 0, -.006)), Y @ V((0, 0, h + .018)), .0026, "steel", 12)
        lathe([(0, .001), (r0 + .003, .001), (r0 + .003, .005), (0, .005)], "ply", Y, 32)
        lathe([(0, h), (r1 + .003, h), (r1 + .003, h + .004), (0, h + .004)], "ply", Y, 32)
        def reel(u, v, k=.0011):
            r = r0 + (r1 - r0) * v + k * abs(sin(v * pi * h / .0030))
            return Y @ V((r * cos(2 * pi * u), r * sin(2 * pi * u), .005 + (h - .005) * v))
        skin(reel, 48, 110, m, (16, 1), 0, .0025, lambda u, v: reel(u, v, 0) + (Y.to_3x3() @ V((cos(2 * pi * u), sin(2 * pi * u), 0))) * .0007)
    y = HEAD.y - .0315
    e = V((0, y - .0445, .4085))
    way = [V((.016, -.080, .462)), V((.030, -.120, .432)), V((.036, HEAD.y + .012, .372)), V((.041, HEAD.y + .012, .334)), V((.041, HEAD.y - .013, .328)), V((.030, y - .010, .360)), V((.012, y - .010, .366)), V((.004, y + .006, .366))]
    wire([way], "wool", .0022)
    # (the lever's own piece goes in at its slot, the needle's comes out from under the head: each rides with what pulls it)
    bind(to("Lever", "lever"), texel=1.2)
    wire([[V((.0015, y + .006, .372)), V((.0060, y - .020, .380)), e, V((-.0060, y - .022, .392)), V((-.0015, y + .006, .388))]], "wool", .00215)
    bind(to("Needle", "needle"), texel=1.2)
    wire([[V((.0085, HEAD.y - .004, .296)), V((.0085, HEAD.y - .004, .212)), V((.014, HEAD.y, .204)), V((.0085, HEAD.y + .002, .140)), V((.004, HEAD.y + .002, .076)), V((-.010, HEAD.y + .016, .058)), V((-.026, HEAD.y + .040, .050)), V((-.040, HEAD.y + .056, .037))]], "wool", .00215)
    # the pincushion, strapped on its shoulder
    X = M.Translation((0, .072, .4305)) @ M.Rotation(radians(-32), 4, "X")
    dome = lambda a, h: V((cos(a) * .036 * cos(h) * (1 + .05 * cos(6 * a)), sin(a) * .036 * cos(h) * (1 + .05 * cos(6 * a)), .024 * sin(h)))
    skin(lambda u, v: X @ dome(2 * pi * u, -.5 + 2.07 * v), 72, 26, "velvet", (24, 6))
    for k in range(13):
        a, h = 2.4 * k, .35 + 1.1 * ((k * .618) % 1)
        p = dome(a, h)
        n = V((p.x / .036 ** 2, p.y / .036 ** 2, p.z / .024 ** 2)).normalized()
        n = (n + V((R.uniform(-.35, .35), R.uniform(-.35, .35), .1))).normalized()
        q = p + n * R.uniform(.022, .040)
        wire([[X @ (p - n * .006), X @ q]], "needle", .00215)
        lathe([(0, -.0040), (.0030, -.0030), (.0042, 0), (.0030, .0030), (0, .0040)], ("bead", "wool", "bead2")[k % 3], X @ M.Translation(q), 14, lo=6)


# --------------------------------------------------------------------------- the legs

def joints(k):
    s, y, a, r = LEGS[k]
    d = V((s * cos(radians(a)), -sin(radians(a)), 0))
    hip = V((s * .098, y, .128))
    return hip, hip + d * (r * .46) + V((0, 0, .215 + (.02 if abs(a) > 40 else 0))), V((hip.x + d.x * r, hip.y + d.y * r, 0)), d


def tapered(P, rows, m, v0=0, v1=1, seg=20, n=60):
    """A round bar along a curve, its radius read from rows."""
    pts = geometry.interpolate_bezier(*P, 121)
    x = (P[3] - P[0]).cross(V((0, 0, 1))).normalized()              # (it bends in one upright plane: this is square to it)

    def f(u, v):
        t = v0 + (v1 - v0) * v
        i = min(119, int(t * 120))
        c = pts[i].lerp(pts[i + 1], t * 120 - i)
        z = (pts[i + 1] - pts[i]).normalized()
        w = z.cross(x)
        r, = prof(rows, t)
        return c + (x * cos(2 * pi * u) + w * sin(2 * pi * u)) * r
    skin(f, seg, n, m, (8, 11 if v1 == 1 else 9), 0, .003, None, .0001)
    return pts


def leg(k):
    s, y, a, r = LEGS[k]
    hip, knee, foot, d = joints(k)
    side = V((-d.y, d.x, 0))
    across = M.Translation(knee) @ M((( d.x, 0, side.x, 0), (d.y, 0, side.y, 0), (0, -1, 0, 0), (0, 0, 0, 1)))     # its z along the knee's axle
    bind(STILL)
    pipe((s * .050, y, .128), (s * .084, y, .128), .0135, "iron", 16)
    motor(M.Translation(hip), .025, .046, "iron")
    bind(to(f"AccentLeg{k}Upper", f"u{k}"))
    L = (knee - hip).length
    X = frm(hip, knee, front=d)
    lathe([(0, -.020), (.012, -.016), (.0195, 0), (.012, .016), (0, .020)], "chrome", M.Translation(hip), 24)
    wood = k == 6                                                   # one thigh is a piece of a school ruler
    if wood:
        box((.012, .036, L - .010), "ply", X @ at(0, 0, L / 2), .002)
        for z in (.30, .62):
            kit.coil(X, .0195, L * z, L * z + .024, 6, .004, "wool")
    else:
        for x in (-.0125, .0125):
            box((.0050, .030, L - .012), "japan", X @ at(x, 0, L / 2), .0016)
        pipe(X @ V((0, .002, .012)), X @ V((0, .002, L - .012)), .0062, "chrome", 14)
        bolts([(X @ V((s_ * .0155, 0, z)), X.to_3x3().to_4x4() @ M.Rotation(s_ * pi / 2, 4, "Y")) for s_ in (-1, 1) for z in (L * .30, L * .70)], "steel", None, .0055, .003)
    wire([[X @ V((.006, .020, .015)), X @ V((.010, .026, L * .35)), X @ V((.006, .021, L * .7)), knee - d * .010 + V((0, 0, -.026))]], "cable", .0032)
    motor(across, .0235, .040, "iron")
    bind(to(f"AccentLeg{k}Lower", f"l{k}"), texel=1.2)
    lathe([(0, -.026), (.012, -.026), (.012, .026), (0, .026)], "steel", across, 20)
    if abs(a) == 57:                                                # the front pair: a half of a tailor's shears each
        z = (foot - knee).normalized()
        n = side.cross(z).normalized()                              # (the blade's flat lies in the leg's own plane)
        ln = (foot - knee).length
        c = knee + z * .046 + n * .006
        loop([c + z * .034 * cos(t) + n * .024 * sin(t) for t in [2 * pi * i / 40 for i in range(40)]], "japan", .0062)
        shape = ((.18, -.007, .008), (.28, -.008, .010), (.36, -.013, .016), (.42, -.014, .018), (.60, -.012, .015), (.82, -.009, .010), (.95, -.004, .004), (1.0, -.0006, .0004))

        def blade(u, v):
            t = .18 + .82 * v
            p, q = prof(shape, t)
            curve = -.018 * sin(pi * t)
            return knee + z * ln * t + n * (p + (q - p) * u + curve) + side * (.0032 * (1 - (2 * u - 1) ** 4))
        plate(blade, 10, 90, .0052, "needle", None, None, .0003, .0006, grid=(5, 16), back=1, reach=.0032)
        e = knee + z * ln * .40 + n * (-.018 * sin(pi * .4))
        lathe([(0, -.006), (.0085, -.006), (.0085, .0065), (.006, .008), (0, .008)], "brass", M.Translation(e) @ across.to_3x3().to_4x4(), 22)
        return
    P = (knee, knee + d * (r * .22) + V((0, 0, -.05)), foot + d * .045 + V((0, 0, .150)), foot)
    tapered(P, ((0, .0125), (.15, .0120), (.50, .0088)), "japan", 0, .50)
    pts = tapered(P, ((.46, .0075), (.60, .0072), (.80, .0052), (.94, .0027), (1, .0004)), "needle", .46, 1)
    i = 58
    lathe([(0, -.014), (.0115, -.014), (.0125, -.011), (.0125, .011), (.0115, .014), (0, .014)], "steel", frm(pts[i], pts[i + 1]), 22)
    i = 72
    box((.0030, .020, .020), "tar", frm(pts[i], pts[i + 1], front=side), .001, lo=False)      # the needle's eye
    if k in (2, 5):                                                 # bandaged with a tailor's tape
        X = frm(pts[14], pts[44])
        tape = lambda u, v, k=.0012: X @ V(((.0158 - .0010 * v + k * ((6 * v + u) % 1)) * cos(2 * pi * u), (.0158 - .0010 * v + k * ((6 * v + u) % 1)) * sin(2 * pi * u), (pts[44] - pts[14]).length * v))
        skin(tape, 30, 48, "tape", (10, 3), .0006, .004, lambda u, v: tape(u, v, 0))
    if k == 1:
        kit.coil(frm(pts[20], pts[40]), .0128, 0, .05, 9, .004, "string")


def pivots():
    """Where each piece turns or slides from, and where the feet stand."""
    at_ = {"Needle": HEAD, "Lever": HEAD, "Wheel": WHEEL_AT, "Yarn": YARN_AT}
    for k in range(len(LEGS)):
        at_[f"AccentLeg{k}Upper"], at_[f"AccentLeg{k}Lower"], at_[f"Foot{k}"], _ = joints(k)
    return at_


def build():
    for f in (body, face, drives, yarn, thread):
        f()
    for k in range(len(LEGS)):
        leg(k)
