"""The polluter: a white Soviet washing machine with a wringer, slung on a pram's chassis. Front is -y, its left +x, metres; z = 0 is the floor.

The goo is no part of the model: it comes only while the robot pours. liquid() gives the bare surfaces it runs over, which the
game's shader (Art/Shaders/Goo.shader) makes thick where the goo is and leaves out elsewhere: their UV is metres, across the
flow and down it.

What the game turns, and about what: DRUM, KNOB, PULLEY, DOOR_AT, ROLLERS, CRANK_AT, LID_AT, EYE_AT, WHEELS. Change them there and here."""
import math
import random
from math import cos, pi, radians, sin

import bpy
import numpy as np
from mathutils import Matrix as M, Vector as V

from guards import kit
from guards.kit import AX, AY, MT, at, bind, bolts, box, flat, group, hose, lathe, mat, motor, pipe, principled, surf, wire
from nurses.stuff import bar, bump, enamel, plate, prof, to
from workers.truck import _round, frame, inside, loop, thin

W, D, CORNER = .250, .225, .085                 # the body's half width, half depth, its corners' radius
RIM = .672
MOUTH, MOUTH_R = V((-.015, -D, .365)), .122     # the porthole
EYE_AT = V((.160, -D - .012, .575))
KNOB = V((-.035, -D - .014, .577))
WHEEL_R = .098
WHEELS = [V((s * .288, y, WHEEL_R)) for y in (-.170, .175) for s in (-1, 1)]
DOOR_AT, DOOR_OPEN = V((MOUTH.x - .160, -D - .026, MOUTH.z)), 62
PANEL = ((.015, .345), (.120, .115), .030)      # the hole in its right side (y, z), its cover lost
PULLEY = V((-.196, .030, .392))
WRINGER = at(0, .070, RIM - .010, rx=radians(-4), ry=radians(3), rz=radians(5))
ROLLERS = [WRINGER @ V((0, 0, z)) for z in (.112, .165)]
CRANK_AT = WRINGER @ V((.182, 0, .112))
LID_AT, LID_LEAN = V((0, .205, RIM + .004)), 36
R = random.Random(7)

STILL = to("Body", "body")
AXLES = to("Axles", "axles")                    # what stays with the wheels while the body shakes on its springs
DARK = .35


# --------------------------------------------------------------------------- materials

def materials():
    kit.materials()
    MT["white"] = enamel("white", (.56, .54, .475), chips=.640, scale=1.15, dirt=.80, rough=.20)
    MT["white2"] = enamel("white2", (.50, .485, .43), chips=.612, scale=1.4, dirt=.85, rough=.24, seed=5)
    MT["strip"] = enamel("strip", (.060, .115, .135), chips=.600, scale=1.8, dirt=1.2, rough=.30, seed=8)
    own = dict(
        chrome=dict(base=(.42, .42, .41), rough=.27, metal=.97, under=(.30, .27, .24), edge=.5, dirt=1.0, rust=.32, bump=.12),
        drum=dict(base=(.30, .30, .295), rough=.38, metal=.95, under=(.50, .49, .47), edge=.7, dirt=1.3, rust=.25),
        tyre=dict(base=(.135, .125, .105), rough=.85, under=(.06, .055, .048), bare=0, edge=.7, dirt=1.2, second=(.060, .053, .043), cover=.46, bump=.4),
        roller=dict(base=(.120, .058, .040), rough=.75, under=(.23, .15, .11), bare=0, edge=.8, dirt=1.2, second=(.065, .040, .032), cover=.46, bump=.4),
        cast=dict(base=(.125, .130, .125), rough=.56, metal=.65, under=(.36, .35, .34), edge=1.0, dirt=1.6, second=(.060, .052, .044), cover=.45, rust=.70, bump=.5),
        knob=dict(base=(.030, .021, .018), rough=.32, under=(.12, .09, .07), bare=0, edge=.6, dirt=.9),
        rag=dict(base=(.150, .152, .138), rough=.88, under=(.12, .11, .08), bare=0, edge=.3, dirt=1.7, second=(.066, .072, .046), cover=.44, scale=1.6, bump=.6),
        brass=dict(base=(.30, .185, .072), rough=.40, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.06),
        tape=dict(base=(.33, .29, .20), rough=.8, under=(.2, .17, .12), bare=0, edge=.3, dirt=1.0, bump=.3))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    MT["glass"] = flat("glass", (.030, .042, .036), .07)
    MT["dial"] = flat("dial", (.50, .47, .39), .4)
    MT["lamp"] = flat("lamp", (.30, .030, .018), .15)
    lit = flat("lit", (.02, .03, .03), .1)
    b = principled(lit)
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (.10, .62, .80, 1), 2.2
    MT["lit"] = lit


# --------------------------------------------------------------------------- the body's skin

_SIDE, _ARC = (2 * (W - CORNER), 2 * (D - CORNER)), CORNER * pi / 2
ROUND = 2 * sum(_SIDE) + 4 * _ARC               # the way round it


def ring(u):
    """The body's plan at the share u of the way round, from the middle of its back by its right side: x, y, and the way out."""
    a = u * ROUND
    a -= _SIDE[0] / 2
    if a <= 0:
        return -(a + _SIDE[0] / 2), D, V((0, 1, 0))
    for (cx, cy), turn, side in (((-1, 1), 90, _SIDE[1]), ((-1, -1), 180, _SIDE[0]), ((1, -1), 270, _SIDE[1]), ((1, 1), 0, _SIDE[0] / 2)):
        if a <= _ARC:
            t = radians(turn) + a / CORNER
            break
        a -= _ARC
        if a <= side:
            t = radians(turn + 90)
            n = V((round(cos(t)), round(sin(t)), 0))
            c = V((cx * (W - CORNER), cy * (D - CORNER), 0)) + n * CORNER + V((-n.y, n.x, 0)) * a
            return c.x, c.y, n
        a -= side
    else:
        return 0, D, V((0, 1, 0))
    n = V((cos(t), sin(t), 0))
    return cx * (W - CORNER) + CORNER * n.x, cy * (D - CORNER) + CORNER * n.y, n


# (along the outline from the sill over the rim down into the tub: height, how far in from the plan)
_OUT = ((.165, .005), (.172, .000), (.270, -.005), (.400, -.007), (.540, -.004), (.622, .000), (.646, .005), (.663, .018), (RIM, .034), (.667, .050), (.652, .059), (.540, .062))
_S = [0.0]
for _p, _q in zip(_OUT, _OUT[1:]):
    _S.append(_S[-1] + math.dist(_p, _q))
OUT, TOP = tuple((s, *p) for s, p in zip(_S, _OUT)), _S[-1]
_UP = np.linspace(0, _S[8], 1201)
_Z = np.array([prof(OUT, s)[0] for s in _UP])


def height(z):
    """Where on the outline the height z lies, outside."""
    return float(np.interp(z, _Z, _UP))


def knocked(p):
    """Where it was hit: how deep."""
    return (.016 * bump((p - V((.215, -.190, .245))).length, .060) + .010 * bump((p - V((-.250, -.080, .555))).length, .070)
            + .007 * bump((p - V((.255, .080, .420))).length, .090) + .012 * bump((p - V((-.200, .200, .600))).length, .060)
            + .006 * bump((p - V((-.190, -.225, .205))).length, .050))


def skin(u, s, off=0.0):
    x, y, n = ring(u % 1 if u != 1 else 1)
    z, e = prof(OUT, s)
    (z0, e0), (z1, e1) = prof(OUT, max(0, s - .002)), prof(OUT, min(TOP, s + .002))
    out = (n * (z1 - z0) + V((0, 0, e1 - e0))).normalized()
    p = V((x, y, z)) - n * e
    return p - n * knocked(p) + out * off


def ahead(x, z, off=0.0):
    a = _SIDE[0] / 2 + _ARC + _SIDE[1] + _ARC + x + W - CORNER
    return skin(a / ROUND, height(z), off)


def beside(side, y, z, off=0.0):
    a = _SIDE[0] / 2 + _ARC + (D - CORNER - y if side < 0 else _SIDE[1] + 2 * _ARC + _SIDE[0] + y + D - CORNER)
    return skin(a / ROUND, height(z), off)


def holes(u, v):
    p = skin(u, v * TOP)
    if v * TOP > _S[7]:
        return 1.0
    if p.y < -D + .04:
        return math.hypot(p.x - MOUTH.x, p.z - MOUTH.z) - MOUTH_R - .010
    return inside(p.y, p.z, *PANEL) if p.x < -W + .04 else 1.0


def shell():
    bind(STILL)
    plate(lambda u, v: skin(u, v * TOP), 300, 116, .0035, "white", g=holes, dn=.0012, bevel=.001, tris=2600, back=.25)
    box((2 * W - .110, 2 * D - .110, .006), "tar", at(0, 0, .546), .002)                        # the tub's bottom, under the goo
    loop([skin(k / 72, height(.628), .0015) for k in range(72)], "chrome", .0055)                # the bead under the rim
    loop([skin(k / 72, height(.176), .0015) for k in range(72)], "rusty", .0070)                 # its folded sill
    # what held the lost cover: a bent lip, five screws of eight
    (y0, z0), h, r = PANEL
    loop([beside(-1, y, z, -.0015) for y, z in frame((y0, z0), h, r)], "rusty", .0036)
    pts = [(y0 + a * (h[0] + .014), z0 + b * (h[1] + .014)) for a, b in ((-1, -.8), (-1, .0), (-1, .8), (1, .8), (1, -.8))]
    bolts([(beside(-1, y, z, .001), M.Rotation(-pi / 2, 4, "Y")) for y, z in pts], "rusty", None, .0055, .005)
    bolts([(ahead(x, z, .001), AY) for x, z in ((-.205, .215), (.205, .215), (-.205, .535), (.205, .515))], "rusty", None, .0055, .005)
    # a patch over the dent on its left, riveted by somebody in a hurry
    f = lambda u, v: beside(1, -.075 + .115 * u + .012 * v, .215 + .105 * v + .010 * u, .0035 + .002 * sin(5 * u + 3 * v))
    thin(f, 24, 20, .0022, "cab", grid=(5, 4), dn=.0010)
    bolts([(f(a, b) + V((.001, 0, 0)), AX) for a, b in ((.08, .1), (.5, .07), (.92, .1), (.08, .9), (.5, .93), (.92, .9))], "steel", None, .0055, .005)


def controls():
    """The strip with its clockwork timer, two switches and a lamp; the eye sits where the second dial was."""
    bind(STILL, texel=1.5)
    f = lambda u, v: ahead(-.082 + .134 * (2 * u - 1), .577 + .030 * (2 * v - 1), .0045)
    plate(f, 60, 16, .004, "strip", g=lambda u, v: -inside((2 * u - 1) * .134, (2 * v - 1) * .030, (0, 0), (.133, .0295), .012), dn=.0004, tris=60)
    loop([ahead(x, z, .0045) for x, z in frame((-.082, .577), (.134, .030), .012)], "chrome", .0030)
    K = M.Translation((KNOB.x, -D, KNOB.z)) @ AY
    lathe([(0, .004), (.0275, .004), (.0275, .010), (.0255, .0115), (0, .0115)], "dial", K, 40)
    for k in range(12):
        a = 2 * pi * k / 12
        bar((.0014, .0045, .0006), "tar", K @ M.Rotation(a, 4, "Z") @ at(0, .0225, .0118)) if k != 6 else None
    for x, tip in ((-.105, .5), (-.137, -.5)):
        T = M.Translation((x, -D, .577)) @ AY
        lathe([(0, .004), (.0095, .004), (.0095, .010), (.006, .013), (0, .013)], "chrome", T, 24)
        lathe([(0, 0), (.0028, 0), (.0042, .020), (.0030, .023), (0, .024)], "steel", T @ at(0, 0, .011, rx=tip), 16, lo=6)
    T = M.Translation((-.180, -D, .577)) @ AY
    lathe([(0, .004), (.0125, .004), (.0125, .011), (.0100, .012), (0, .012)], "chrome", T, 28)
    lathe([(0, .010), (.0092, .010), (.0085, .017), (.004, .0205), (0, .021)], "lamp", T, 24)
    bind(to("Knob", "knob"), texel=1.5)
    lathe([(0, .010), (.0195, .010), (.0190, .016), (.0165, .018), (.0155, .031), (.0130, .033), (0, .033)], "knob", K, 40)
    bar((.0060, .034, .012), "knob", K @ at(0, 0, .033), .002)
    bar((.0018, .012, .001), "dial", K @ at(0, .011, .0393))

    bind(STILL, texel=1.4)
    E = M.Translation((EYE_AT.x, -D, EYE_AT.z)) @ AY
    thin(lambda u, v: _round([(.0400, .000), (.0400, .014), (.0435, .0185), (.0500, .0175), (.0545, .010), (.0560, -.004)], -u, v), 64, 24, .0016, "chrome", E, grid=(28, [0, .2, .4, .6, .8, 1]))
    bolts([(V((.0490 * cos(a), .0490 * sin(a), .0180)), M()) for a in (.8, 2.3, 3.9, 5.5)], "rusty", E, .0040, .004)
    lathe([(0, -.040), (.0400, -.040), (.0400, .004), (0, .004)], "tar", E, 32, lo=20)
    bind(to("EyeBall", "eye"), texel=1.6)
    lathe([(0, -.020), (.0345, -.020), (.0360, .000), (.0360, .030), (.0370, .034), (.0370, .044), (.0335, .047), (.0310, .040), (.0270, .036), (0, .036)], "frame", E, 48, lo=28)
    for k in range(3):
        lathe([(.0362, .006 + .008 * k), (.0378, .007 + .008 * k), (.0378, .010 + .008 * k), (.0362, .011 + .008 * k)], "steel", E, 40, lo=False)
    bind(to("Eye", "eye"))
    lathe([(0, .034), (.0272, .034), (.0262, .0385), (.0195, .0425), (.010, .0448), (0, .0455)], "lit", E, 40, lo=28)
    # a hood of tin over it, one corner bent
    bind(STILL, texel=1.4)
    thin(lambda u, v: V((.0525 * sin(radians(150) * (u - .5)), .0525 * cos(radians(150) * (u - .5)), .010 + .052 * v * (1 - .55 * abs(2 * u - 1) ** 3) - .010 * v * bump(u - .9, .10))),
         36, 8, .0016, "rusty", E, grid=(16, 2), dn=.0008)


# --------------------------------------------------------------------------- the porthole

def mouth():
    X = M.Translation(MOUTH) @ AY
    bind(STILL)
    lip = [(MOUTH_R - .002, -.030), (MOUTH_R - .002, .008), (.1285, .0185), (.1400, .0210), (.1500, .0140), (.1540, .0020), (.1540, -.012)]
    thin(lambda u, v: _round(lip, -u, v), 96, 36, .0022, "white2", X, grid=(44, [0, 1 / 6, 2 / 6, 3 / 6, 4 / 6, 5 / 6, 1]), dn=.0006)
    # the rubber bellows behind it, perished, and the tub's dark
    bind(STILL, texel=.6)
    folds = [(MOUTH_R + .004, .004), (.112, -.004), (.121, -.014), (.112, -.024), (.121, -.034), (.123, -.215)]
    thin(lambda u, v: _round(folds[::-1], u, v), 80, 40, .003, "rubber", X, grid=(32, 5))
    lathe([(0, -.215), (.126, -.215), (.126, -.209), (0, -.209)], "tar", X, 40, lo=24)

    bind(to("Drum", "drum"), texel=.8)
    wall = [(.108, -.202), (.108, -.040), (.1040, -.036), (.1040, -.040)]
    pierced = lambda u, v: math.hypot(((u * 30) % 1 - .5) * .0226, (((v * 1.14) * 7) % 1 - .5) * .0232) - .0042 if .03 < v < .84 else 1.0
    plate(lambda u, v: _round(wall, u, v), 240, 60, .0015, "drum", X, g=pierced, grid=(30, [0, .333, .667, 1]), rim=False, back=1, low=lambda u, v: _round(wall, u, v), reach=.006)
    lathe([(0, -.206), (.108, -.206), (.108, -.200), (.045, -.198), (.030, -.186), (0, -.184)], "drum", X, 48, lo=24)
    for k in range(3):                                              # the paddles that turn the washing over
        surf(lambda u, v: V((.107 - .031 * sin(pi * u) ** .8 * min(1, (1 - v) / .16) ** .6, (u - .5) * .058, -.196 + .150 * v)), 14, 20, .003, "drum", X @ M.Rotation(2 * pi * k / 3 + .5, 4, "Z"), lo=1.2)

    # the door, hanging open on its hinge: a pressed ring, a bowl of thick glass, a latch
    bind(STILL)
    for dz in (-.040, .040):
        pipe(DOOR_AT + V((0, 0, dz - .017)), DOOR_AT + V((0, 0, dz + .017)), .0085, "chrome", 20)
        box((.034, .010, .026), "chrome", M.Translation(DOOR_AT + V((.004, .017, dz))), .003)
    bind(to("Door", "door"))
    G = M.Translation(DOOR_AT) @ M.Rotation(-radians(DOOR_OPEN), 4, "Z") @ at(MOUTH.x - DOOR_AT.x, 0, 0) @ AY
    hoop = [(.0930, -.006), (.0930, .010), (.1000, .0150), (.1220, .0140), (.1330, .0070), (.1350, -.004)]
    thin(lambda u, v: _round(hoop, -u, v), 96, 30, .0020, "chrome", G, grid=(60, [0, .2, .4, .6, .8, 1]), dn=.0006)
    thin(lambda u, v: _round([(.1350, -.0045), (.0930, -.0065)], -u, v), 64, 4, .0020, "rubber", G, grid=(60, 1))
    bowl = [(.0960, .004), (.0945, -.010), (.0880, -.034), (.0700, -.052), (.0400, -.060), (.0010, -.062)]
    thin(lambda u, v: _round(bowl, u, v), 64, 30, .004, "glass", G, grid=(48, [0, .2, .4, .6, .8, 1]))
    for dz in (-.040, .040):
        box((.052, .024, .006), "chrome", G @ at(-.139, dz, .004), .002)
    box((.030, .052, .012), "white2", G @ at(.140, 0, .010), .005)
    box((.011, .036, .016), "knob", G @ at(.143, 0, .020), .004)
    for a in (.55, 2.1):                                            # its glass is held by tape where it cracked
        thin(lambda u, v: V(((2 * u - 1) * .108, (v - .5) * .020, .0165 - .0135 * max(0, 1 - abs(2 * u - 1) ** 6))), 30, 2, .001, "tape", G @ M.Rotation(a, 4, "Z") @ at(0, .030, 0), grid=(12, 1), dn=.0006)
    lathe([(0, -.0015), (.0935, -.0015), (.0935, .0010), (0, .0010)], "glass", G, 60, lo=60)


# --------------------------------------------------------------------------- the works behind the lost cover

def works():
    bind(STILL, texel=.6)
    (y0, z0), h, _ = PANEL
    box((.008, .275, .262), "tar", at(-.152, y0, z0), .002)
    for s in (-1, 1):
        box((.092, .006, .262), "tar", at(-.198, y0 + s * .135, z0), .002)
        box((.092, .275, .006), "tar", at(-.198, y0, z0 + s * .130), .002)
    motor(at(-.196, .030, .262) @ AX, .046, .070)
    box((.060, .110, .010), "rusty", at(-.196, .030, .214), .003)
    lathe([(0, 0), (.020, 0), (.020, .003), (.015, .006), (.020, .009), (.020, .012), (0, .012)], "steel", at(-.232, .030, .262) @ M.Rotation(-pi / 2, 4, "Y"), 28)
    belt = [V((-.2385, PULLEY.y + .068 * cos(t), PULLEY.z + .068 * sin(t))) for t in np.linspace(-.35, pi + .35, 22)]
    belt += [V((-.2385, .030 + .0185 * cos(t), .262 + .0185 * sin(t))) for t in np.linspace(pi + .30, 2 * pi - .30, 8)]
    loop(belt, "rubber", .0045)
    lathe([(0, 0), (.018, 0), (.018, .072), (0, .072)], "brass", at(-.186, -.075, .318), 24)
    for k, (m, y) in enumerate((("red", -.085), ("cableb", -.074), ("cable", -.064))):
        wire([[V((-.188, y, .392)), V((-.205, y - .012, .425)), V((-.215, y + .03, .452)), V((-.180, y + .07, .458))]], m, .0034)
    wire([[V((-.200, -.075, .322)), V((-.222, -.082, .285)), V((-.215, -.055, .250)), V((-.200, -.020, .245))]], "red", .0034)
    hose([(-.180, .110, .232), (-.205, .125, .290), (-.205, .128, .370), (-.180, .115, .450)], .0110)
    bind(to("Pulley", "pulley"), texel=.8)
    Y = M.Translation(PULLEY) @ M.Rotation(-pi / 2, 4, "Y")
    rimmed = [(.058, .034), (.058, .048), (.0700, .048), (.0660, .0425), (.0660, .0395), (.0700, .034)]
    thin(lambda u, v: _round(rimmed[::-1], -u, v), 72, 25, .0015, "cast", Y, grid=(28, 5))
    lathe([(0, .020), (.015, .020), (.015, .052), (.007, .055), (0, .055)], "steel", Y, 24)
    for k in range(5):
        box((.050, .013, .006), "cast", Y @ M.Rotation(2 * pi * k / 5, 4, "Z") @ at(.036, 0, .041), .002)


# --------------------------------------------------------------------------- the wringer, the lid

def bracket(s):
    """A cast cheek of the wringer: wide at its foot, a window between the rollers' bearings."""
    X = WRINGER @ at(s * .158, 0, 0)

    def f(u, v):
        z = -.022 + .232 * v
        half = .030 + .018 * bump(z + .02, .035) + .004 * bump(z - .112, .02) + .004 * bump(z - .165, .02) - .012 * max(0, (z - .190) / .02) ** 2
        return V((s * .007, s * half * (2 * u - 1), z))

    def g(u, v):
        p = f(u, v)
        return inside(p.y, p.z, (0, .055), (.013, .026), .012)
    plate(f, 26, 100, .014, "cast", X, g=g, dn=.0012, bevel=.0025, tris=130, back=1)
    for z in (.112, .165):
        lathe([(0, .004), (.019, .004), (.019, .012), (.012, .015), (0, .015)], "cast", X @ at(0, 0, z) @ (AX if s > 0 else M.Rotation(-pi / 2, 4, "Y")), 28)
    bolts([(V((s * .0085, y, z)), M.Rotation(s * pi / 2, 4, "Y")) for y, z in ((-.030, -.006), (.030, -.006))], "rusty", X, .0070, .006)


def wringer():
    bind(STILL, texel=1.3)
    for s in (-1, 1):
        bracket(s)
        # the clamp that holds it on the rim
        box((.030, .070, .012), "cast", WRINGER @ at(s * .158, 0, -.016), .003)
    leaf = lambda u, v: V(((2 * u - 1) * .158, (v - .5) * .030, .196 + .022 * (1 - (2 * u - 1) ** 2)))
    for k in range(2):
        thin(lambda u, v: leaf(.5 + (u - .5) * (1 - .35 * k), v) + V((0, 0, .0062 * k)), 30, 2, .005, "steel", WRINGER, grid=(10, 1), bevel=.0008)
    box((.330, .034, .012), "cast", WRINGER @ at(0, 0, .197), .004)
    lathe([(0, .200), (.0085, .200), (.0085, .262), (0, .262)], "steel", WRINGER, 20)
    for k in range(6):
        lathe([(.0085, .232 + .004 * k), (.0100, .2335 + .004 * k), (.0085, .235 + .004 * k)], "steel", WRINGER, 20, lo=False)
    pipe(WRINGER @ V((-.045, .012, .262)), WRINGER @ V((.045, -.012, .262)), .0065, "knob", 18)
    # the tray that let the water back
    thin(lambda u, v: V(((2 * u - 1) * .140, -.030 + .085 * v, .062 + .030 * v + .010 * abs(2 * u - 1) ** 8)), 40, 12, .002, "white2", WRINGER, grid=(10, 2), dn=.0010)

    for name, z, off in (("RollerA", .112, 0), ("RollerB", .165, .4)):
        bind(to(name, name.lower()), texel=1.3)
        Y = WRINGER @ at(0, 0, z) @ AX
        lathe([(0, -.150), (.008, -.150), (.008, -.136), (.0245, -.134), (.0258, -.120), (.0252, .0), (.0258, .120), (.0245, .134), (.008, .136), (.008, .150), (0, .150)], "roller", Y, 40, lo=16)
        for k in range(9):                                          # (worn grooves: they show that it turns)
            a = 2 * pi * k / 9 + off
            box((.0030, .0034, .236), "tar", Y @ M.Rotation(a, 4, "Z") @ at(.0250, 0, 0), .001, lo=False)

    bind(to("Crank", "crank"), texel=1.2)
    C = M.Translation(CRANK_AT) @ WRINGER.to_3x3().to_4x4()
    pipe(C @ V((-.014, 0, 0)), C @ V((.020, 0, 0)), .0085, "steel", 20)
    T = C @ M.Rotation(radians(-38), 4, "X")
    thin(lambda u, v: V((.012 + .010 * v * v, (.0125 - .004 * v) * (2 * u - 1) * (1 if .05 < v < .95 else .8), -.014 + .096 * v)), 8, 24, .007, "cast", T, grid=(1, 4), bevel=.002)
    pipe(T @ V((.018, 0, .070)), T @ V((.034, 0, .070)), .0060, "steel", 16)
    lathe([(0, .0235), (.0100, .0235), (.0100, .0290), (.0080, .0310), (.0125, .044), (.0140, .066), (.0115, .090), (.0070, .098), (0, .099)], "wood", T @ at(0, 0, .070) @ AX, 28)


def rag():
    """What it washes: jammed in the wringer for good."""
    bind(STILL, texel=1.2)
    way = [(-.082, -.092), (-.074, -.030), (-.060, .040), (-.045, .082), (-.026, .118), (.000, .1385), (.026, .1420), (.050, .128), (.062, .098), (.066, .050), (.074, -.020), (.080, -.092)]
    rows = tuple((k / (len(way) - 1), *p) for k, p in enumerate(way))

    def f(u, v):
        y, z = prof(rows, v)
        x = -.045 + (.066 + .018 * abs(2 * v - 1) ** 1.5) * (2 * u - 1)
        free = min(1, abs(v - .47) * 3.2)
        w = u + .10 * sin(3.1 * v + 1) + .05 * sin(9 * u + 4 * v)     # (wet cloth: a few heavy folds, no two alike, that run together where it is squeezed)
        fold = free * (.0110 * sin(9.5 * w + 1.3) * (.6 + .4 * sin(5 * v)) + .0045 * sin(23 * w * (1 + .2 * v)) + .0016 * sin(61 * w + 11 * v))
        return V((x + .010 * sin(v * 6), y + fold, z + .5 * fold - (.020 * u + .006 * sin(21 * u) + .004 * sin(47 * u)) * max(0, v - .7) / .3 + (.012 * (1 - u) + .005 * sin(26 * u)) * max(0, .3 - v) / .3))
    thin(f, 90, 76, .0034, "rag", WRINGER, grid=(22, 18), dn=.0012, bevel=.0012)


def lid():
    X = M.Translation(LID_AT) @ at(0, 0, 0, rz=radians(-4)) @ M.Rotation(-radians(LID_LEAN), 4, "X") @ at(0, 0, 0, ry=radians(4))
    bind(STILL)
    for s in (-1, 1):
        box((.040, .030, .010), "chrome", at(s * .150, .200, RIM - .002), .003)
        pipe((s * .150 - .022, LID_AT.y, LID_AT.z + .004), (s * .150 + .022, LID_AT.y, LID_AT.z + .004), .0065, "chrome", 18)
    bind(to("Lid", "lid"))
    half, tall, r = .205, .300, .050

    def edge(u, v):
        return -inside((2 * u - 1) * (half + .002), v * tall, (0, tall / 2), (half, tall / 2), r)

    def f(u, v):                                                    # (its inside looks forward; the edge is folded to the back)
        d = max(0, 1 - edge(u, v) / .016)
        x, z = (2 * u - 1) * (half + .002), v * tall
        return V((x, .016 * d * d + .010 * bump(x - .09, .05) * bump(z - .20, .06), z + .006))
    plate(f, 100, 74, .003, "white2", X, g=edge, dn=.0012, tris=420, back=1)
    loop([X @ V((x, .0165, z + .006)) for x, z in frame((0, tall / 2), (half - .002, tall / 2 - .002), r)], "chrome", .0050)
    for s in (-1, 1):
        box((.032, .008, .050), "chrome", X @ at(s * .150, -.004, .030), .002)
        bolts([(V((s * .150, -.009, z)), AY) for z in (.020, .042)], "rusty", X, .0048, .004)


# --------------------------------------------------------------------------- the pram it rides on

def chassis():
    bind(STILL, texel=.6)
    box((.470, .420, .012), "rusty", at(0, 0, .162), .003)
    for s in (-1, 1):
        box((.028, .430, .026), "rusty", at(s * .185, 0, .146), .004)
    lathe([(0, 0), (.052, 0), (.056, .010), (.056, .040), (0, .040)], "frame", at(.060, .060, .118), 32)          # the pump
    hose([(.060, .060, .125), (.120, .075, .110), (.175, .120, .118), (.215, .175, .150), (.224, .205, .185)], .0125)
    bind(AXLES)
    for y in (WHEELS[0].y, WHEELS[2].y):
        pipe((-.300, y, WHEEL_R), (.300, y, WHEEL_R), .0075, "steel", 18)
    for s in (-1, 1):
        pipe((s * .243, WHEELS[0].y, WHEEL_R - .004), (s * .243, WHEELS[2].y, WHEEL_R - .004), .0070, "chrome", 18)
        for y in (WHEELS[0].y, WHEELS[2].y):                        # its springs: flat steel bowed out past the axle and back under the body
            e = -1 if y < 0 else 1
            rows = ((0, y, WHEEL_R), (.25, y + e * .040, WHEEL_R + .006), (.5, y + e * .058, WHEEL_R + .036), (.75, y + e * .036, WHEEL_R + .062), (1, y - e * .040, WHEEL_R + .060))

            def f(u, v):
                q = prof(rows, v)
                return V((s * .243 + (u - .5) * .026, q[0], q[1]))
            thin(f, 3, 40, .0045, "chrome", grid=(1, 10), bevel=.0006)
            box((.034, .024, .020), "rusty", at(s * .243, y - e * .030, WHEEL_R + .058), .003)


def wheels():
    for k, p in enumerate(WHEELS):
        bind(to(f"AccentWheel{k}", f"wheel{k}"), texel=1.3)
        X = M.Translation(p) @ (AX if p.x > 0 else M.Rotation(-pi / 2, 4, "Y")) @ M.Rotation(.5 * k, 4, "Z")
        wheel(X, k)


def wheel(X, k):
    r = WHEEL_R
    circle = lambda rr, z, n: [X @ V((rr * cos(2 * pi * i / n), rr * sin(2 * pi * i / n), z)) for i in range(n)]
    if k == 0:                                                      # (its front right one is a hospital trolley's: solid, with a fat tyre)
        lathe([(r * .66, -.017), (r * .80, -.021), (r * .95, -.017), (r, -.006), (r, .006), (r * .95, .017), (r * .80, .021), (r * .66, .017)], "rubber", X, 56, lo=44)
        lathe([(0, -.010), (r * .70, -.010), (r * .72, .018), (r * .66, .019), (r * .58, .008), (r * .30, .006), (r * .26, .020), (0, .022)], "cast", X, 48, lo=44)
        bolts([(V((r * .43 * cos(a), r * .43 * sin(a), .010)), M()) for a in [2 * pi * i / 5 for i in range(5)]], "rusty", X, .0060, .006)
        return
    tread = [(r - .0215, -.0065), (r - .0130, -.0115), (r - .0040, -.0095), (r, -.0030), (r, .0030), (r - .0040, .0095), (r - .0130, .0115), (r - .0215, .0065)]
    thin(lambda u, v: _round(tread, u, v), 96, 28, .003, "tyre", X, grid=(36, [0, 1 / 7, 2 / 7, 3 / 7, 4 / 7, 5 / 7, 6 / 7, 1]))
    rimmed = [(r - .0200, .0085), (r - .0260, .0070), (r - .0260, -.0070), (r - .0200, -.0085)]
    thin(lambda u, v: _round(rimmed, u, v), 96, 12, .002, "chrome", X, grid=(36, 3))
    lathe([(0, -.020), (.0145, -.020), (.0145, -.014), (.0090, -.011), (.0090, .011), (.0145, .014), (.0145, .020), (.0110, .026), (0, .028)], "chrome", X, 28)
    n = 14
    for i in range(n):
        if k == 3 and i in (4, 5):                                  # (two spokes gone)
            continue
        side = 1 if i % 2 else -1
        a, b = 2 * pi * i / n, 2 * pi * (i + (1.1 if i % 4 < 2 else -1.1)) / n
        wire([[X @ V((.0125 * cos(b), .0125 * sin(b), side * .0165)), X @ V(((r - .025) * cos(a), (r - .025) * sin(a), side * .002))]], "steel", .0023)


# --------------------------------------------------------------------------- what hangs on it

def belongings():
    bind(STILL)
    # the drain hose, lifted out of the way on its left and dripping there
    hose([(.224, .205, .185), (.262, .165, .260), (.272, .135, .400), (.272, .130, .520), (.274, .105, .575), (.278, .065, .560), (.278, .052, .505), (.274, .050, .462)], .0130)
    for z in (.300, .500):
        thin(lambda u, v: V((.268 + .0155 * cos(radians(-120 + 240 * u)), .134 + .0155 * sin(radians(-120 + 240 * u)), z + .014 * v)), 20, 2, .002, "steel", grid=(8, 1))
    lathe([(.0125, 0), (.0165, 0), (.0165, .012), (.0125, .012)], "steel", at(.274, .050, .466), 24, lo=12)
    # its cord, wound on two hooks at the back, the round plug hanging
    y = D + .016
    for k in range(4):
        h, w = .078 + .004 * k, .050 + .003 * (k % 2)
        wire([[V((-.070 + w * math.copysign(abs(sin(t)) ** .7, sin(t)), y + .004 * (k % 2) + .002 * k, .400 + h * math.copysign(abs(cos(t)) ** .8, cos(t)))) for t in np.linspace(0, 2 * pi, 17)]], "cable", .0042, 3)
    for z in (.478, .322):
        wire([[V((-.070, D - .004, z)), V((-.070, D + .034, z)), V((-.070, D + .036, z + (.014 if z > .4 else -.014)))]], "steel", .0040)
    wire([[V((-.020, y, .400)), V((-.004, y + .006, .330)), V((.004, y + .008, .270))]], "cable", .0042)
    lathe([(0, 0), (.007, 0), (.010, .012), (.0185, .020), (.0185, .034), (.015, .037), (0, .037)], "knob", at(.004, y + .008, .272) @ M.Rotation(pi, 4, "X"), 28)
    for x in (-.0095, .0095):
        pipe((.004 + x, y + .008, .236), (.004 + x, y + .008, .218), .0026, "brass", 10)
    # slots at the back
    for k in range(6):
        box((.110, .006, .0065), "tar", at(.105, D + .003, .470 + .018 * k), .002, lo=False)
    box((.090, .004, .052), "steel", at(.105, D + .005, .395), .001)
    bolts([(V((.105 + x, D + .008, .395 + z)), M.Rotation(-pi / 2, 4, "X")) for x in (-.038, .038) for z in (-.019, .019)], "rusty", None, .0034, .003)


# --------------------------------------------------------------------------- where the goo runs

STEP = .011                                     # the surfaces' mesh, metres
LIP = ((.118, .008), (.1285, .0185), (.1400, .0210), (.1500, .0140), (.1540, .0020), (.160, 0))       # the porthole's: radius, how far out


def carrier(name, f, across, down, keep=lambda x, y: True):
    """A bare surface f(x, y) with the goo's metres as its UV; its front is to the right of x going down y."""
    nx, ny = (max(2, round((b - a) / STEP)) for a, b in (across, down))
    xs, ys = np.linspace(*across, nx + 1), np.linspace(*down, ny + 1)
    me = bpy.data.meshes.new(name)
    fs = [(i, j) for j in range(ny) for i in range(nx) if all(keep(xs[a], ys[b]) for a, b in ((i, j), (i + 1, j), (i, j + 1), (i + 1, j + 1)))]
    used = sorted({(a, b) for i, j in fs for a, b in ((i, j), (i + 1, j), (i, j + 1), (i + 1, j + 1))})
    at_ = {k: n for n, k in enumerate(used)}
    me.from_pydata([f(xs[a], ys[b])[:] for a, b in used], [], [[at_[i, j], at_[i, j + 1], at_[i + 1, j + 1], at_[i + 1, j]] for i, j in fs])
    me.uv_layers.new(name="UV").data.foreach_set("uv", [c for l in me.loops for c in (xs[used[l.vertex_index][0]], ys[used[l.vertex_index][1]])])
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    return bpy.data.objects.new(name, me)


def liquid():
    """GooFilm: from the tub over the rim and down, its front and round the corner its left; GooStream: out of the porthole, over its
    lip and through the air to the floor; GooPool: what stands in the tub, at height 0 of its own."""
    first, last = _SIDE[0] / 2 + _ARC + _SIDE[1] + _ARC, _SIDE[0] + _SIDE[1] + 2 * _ARC + _SIDE[0] / 2
    begin, sill = _S[-1] - .055, height(.178)
    lip = lambda x, z: prof(LIP, min(.160, max(.118, math.hypot(x - MOUTH.x, z - MOUTH.z))))[0]

    def over(a, d):
        s = begin - d
        off = .0015
        if a < _SIDE[0] and s < _S[7]:                              # (its front: the strip and the lip stand out of it)
            x, z = a - (W - CORNER), prof(OUT, s)[0]
            off += .0045 * bump(max(0, inside(x, z, (-.082, .577), (.134, .030), .012)), .014) + lip(x, z)
        elif a > _SIDE[0] + _ARC:                                   # (its left: the patch)
            off += .004 * bump(max(0, .200 - prof(OUT, s)[0], prof(OUT, s)[0] - .335), .02)
        return skin((first + a) / ROUND, s, off)

    def there(a, d):
        x, z = a - (W - CORNER), prof(OUT, begin - d)[0]
        return a > _SIDE[0] or begin - d > _S[7] or not (abs(x - MOUTH.x) < .119 and z < MOUTH.z + math.sqrt(max(0, .119 ** 2 - (x - MOUTH.x) ** 2)))
    film = carrier("GooFilm", over, (.010, _SIDE[0] + _ARC + .235), (0, begin - sill), there)

    # out of the drum along its bottom, over the lip, then it falls: the wider the slower
    x, y, z = MOUTH
    way = [V((x, y + .150, z - .094)), V((x, y + .060, z - .100)), V((x, y + .004, z - .114)), V((x, y - .020, z - .128)), V((x + .002, y - .034, z - .150)),
           V((x + .003, y - .043, .150)), V((x + .004, y - .049, .080)), V((x + .004, y - .052, .000))]
    far = [0.0]
    for a, b in zip(way, way[1:]):
        far.append(far[-1] + (b - a).length)
    rows = tuple((d, p.y, p.z) for d, p in zip(far, way))
    half = ((0, .062, .012), (.09, .074, .012), (.150, .076, .010), (.190, .066, .011), (.24, .042, .012), (.30, .028, .012), (far[-1], .022, .012))

    def falls(a, d):
        c, e = V((0, *prof(rows, d))), .004
        t = (V((0, *prof(rows, min(far[-1], d + e)))) - V((0, *prof(rows, max(0, d - e))))).normalized()
        w, h = prof(half, d)
        k = 2 * pi * a / .20
        return V((x, 0, 0)) + c + V((w * cos(k), 0, 0)) + V((0, t.z, -t.y)) * -h * sin(k)
    stream = carrier("GooStream", falls, (0, .20), (0, far[-1]))
    w, d = W - .053, D - .053
    pool = carrier("GooPool", lambda a, b: V((a, -b, 0)), (-w, w), (-d, d), lambda a, b: inside(a, b, (0, 0), (w + 1e-4, d + 1e-4), .020) <= .001)
    return film, stream, pool


def build():
    kit.PARTS.clear()
    materials()
    group("Washer")
    shell()
    controls()
    mouth()
    works()
    wringer()
    rag()
    lid()
    chassis()
    wheels()
    belongings()
