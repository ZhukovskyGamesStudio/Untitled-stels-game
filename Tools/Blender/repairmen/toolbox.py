"""The repairman: an open cantilever toolbox on four jointed legs, with a drafting lamp for an eye and a drill on a folding arm.
Front is -y, its left +x, metres; z = 0 is what it stands on (the floor, a wall).

What the game turns, and about what: the legs' two halves (joints(k): hip, knee, foot), Lid about LID_AT along x, LampTurn (with all of the lamp)
about LAMP_FOOT along z, LampLower about LAMP_FOOT, LampUpper about LAMP_ELBOW, Lamp (and the Eye in it) about LAMP_HEAD, ArmTurn about
SHOULDER along z, ArmUpper about SHOULDER, ArmLower about ELBOW, Driver about WRIST (all three along x), DriverBit about BIT_AT along BIT_WAY. Change them there and here."""
import math
import random
from math import cos, pi, radians, sin

import bmesh
import numpy as np
from mathutils import Matrix as M, Vector as V, noise as N

from guards import kit
from guards.kit import AX, AY, MT, at, bind, bolts, box, flat, frm, group, lathe, mat, motor, pipe, principled, wire
from nurses.stuff import bar, bump, enamel, plate, spring, to
from workers.truck import _round, loop, thin

SIZE = 1.0
HALF, DEEP, FLOOR, RIM = .200, .120, .420, .520             # the box: half length, half depth, bottom, top
TRAY, TALL = .196, .050                                     # a tray: half length, height
# the trays swing on parallel links: (which side, how far out and up a tier goes); in front they are open all the way
SWING = {-1: (.085, .054), 1: (.040, .064)}
LID_AT, LID_LEAN, LID_DEEP = V((0, .201, .654)), 20, .150
LAMP_FOOT, LAMP_ELBOW, LAMP_HEAD = V((-.228, -.005, .602)), V((-.320, .0335, 1.125)), V((0, -.100, 1.148))
LOOK = V((0, -cos(radians(28)), -sin(radians(28))))         # where the shade points
SHADE = V((0, -.142, 1.078))                                # where its neck widens
SHOULDER, ELBOW, WRIST = V((.236, -.005, .585)), V((.244, .165, .805)), V((.244, -.075, .905))
BIT_WAY = V((0, -cos(radians(9)), -sin(radians(9))))
BIT_AT = WRIST + V((0, -.050 * sin(radians(9)), -.050 * cos(radians(9))))
NAME = "Repairman"
STILL = to("Body", "body")
R = random.Random(23)


def joints(k):
    """Hip, knee and foot of the leg k: 0 right front, 1 left front, 2 right back, 3 left back. (The knee stands well out,
    not up: on the stairs a foot comes within 40 cm of its hip, and the shin has to let it.)"""
    s, e = (-1, 1)[k % 2], (-1, 1)[k // 2]
    return V((s * .250, e * .100, .480)), V((s * .400, e * .295, .600)), V((s * .365, e * .265, 0))


def baked_with(p):
    """What moves over something is not baked with it; what is far apart goes together."""
    r = str(p.bind)
    if r.startswith("AccentLeg"):
        return "shins" if r.endswith("Lower") else "thighs"
    return {"Body": "still", "LampTurn": "still", "ArmTurn": "still", "Lamp": "upper", "ArmUpper": "upper", "Driver": "tool", "LampUpper": "tool", "Lid": "tool"}.get(r, "moving")


# --------------------------------------------------------------------------- materials

def materials():
    kit.materials()
    MT["paint"] = enamel("paint", (.300, .017, .012), chips=.606, scale=1.7, dirt=1.0, rough=.30)
    MT["paint2"] = enamel("paint2", (.255, .016, .012), chips=.590, scale=1.9, dirt=1.1, rough=.36, seed=4)
    MT["green"] = enamel("green", (.085, .135, .105), chips=.606, scale=2.2, dirt=.9, rough=.24, seed=2)
    MT["white"] = enamel("white", (.55, .53, .46), chips=.63, scale=2.0, dirt=.8, rough=.25, seed=7)
    own = dict(
        oil=dict(base=(.035, .105, .150), rough=.48, under=(.30, .30, .29), edge=1.2, dirt=1.4, second=(.150, .158, .158), cover=.505, rust=.45, bump=.35),
        zinc=dict(base=(.255, .265, .265), rough=.50, metal=.85, under=(.40, .40, .39), edge=.8, dirt=1.5, second=(.150, .158, .160), cover=.48, rust=.55, bump=.35),
        arm=dict(base=(.165, .155, .135), rough=.45, under=(.33, .32, .30), edge=1.0, dirt=1.2, second=(.120, .108, .092), cover=.45, rust=.55, bump=.3),
        hammered=dict(base=(.330, .335, .330), rough=.36, metal=.88, under=(.50, .50, .49), edge=.8, dirt=1.4, second=(.265, .270, .265), cover=.47, scale=2.6, bump=1.1),
        chrome=dict(base=(.42, .42, .41), rough=.26, metal=.97, under=(.30, .27, .24), edge=.5, dirt=1.0, rust=.32, bump=.12),
        alu=dict(base=(.40, .40, .39), rough=.38, metal=.95, under=(.55, .55, .54), edge=.7, dirt=1.2, bump=.2),
        tool=dict(base=(.175, .172, .165), rough=.40, metal=.93, under=(.44, .43, .41), edge=1.0, dirt=1.2, rust=.42, bump=.3),
        black=dict(base=(.030, .029, .028), rough=.48, metal=.5, under=(.33, .32, .30), edge=1.1, dirt=1.0, rust=.35, bump=.3),
        bakelite=dict(base=(.052, .021, .013), rough=.24, under=(.13, .07, .045), bare=0, edge=.6, dirt=.9, second=(.030, .014, .010), cover=.45, bump=.1),
        amber=dict(base=(.46, .235, .022), rough=.28, under=(.30, .18, .06), bare=0, edge=.5, dirt=1.2, bump=.1),
        grip=dict(base=(.40, .27, .025), rough=.55, under=(.20, .15, .05), bare=0, edge=.7, dirt=1.5, bump=.2),
        bluetape=dict(base=(.022, .072, .215), rough=.38, under=(.05, .10, .20), bare=0, edge=.4, dirt=1.0, bump=.2),
        copper=dict(base=(.42, .165, .070), rough=.34, metal=.95, under=(.55, .28, .14), edge=.5, dirt=1.0, bump=.1),
        brass=dict(base=(.30, .185, .072), rough=.38, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.06),
        sucker=dict(base=(.082, .030, .022), rough=.72, under=(.21, .11, .08), bare=0, edge=.7, dirt=1.4, second=(.070, .031, .024), cover=.46, bump=.3),
        rag=dict(base=(.235, .225, .195), rough=.95, under=(.16, .14, .11), bare=0, edge=.3, dirt=1.5, second=(.150, .137, .110), cover=.50, scale=1.8, bump=.5),
        ply=dict(base=(.36, .235, .110), rough=.55, under=(.42, .30, .17), bare=0, edge=.7, dirt=1.4, second=(.24, .145, .065), cover=.45, bump=.4))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    MT["void"] = flat("void", (.006, .0055, .005), .85)
    MT["hem"] = mat("hem", (.240, .017, .012), rough=.38, under=(.36, .35, .34), edge=1.0, dirt=1.0, second=(.270, .262, .250), cover=.505, rust=.30, scale=1.6, bump=.2)
    MT["vial"] = flat("vial", (.22, .42, .06), .08)
    MT["lit"] = flat("lit", (.02, .03, .04), .1)
    b = principled(MT["lit"])
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (.20, .58, .95, 1), 1.9
    t = MT["lit"].node_tree                                         # (thick glass: bright in its middle)
    face, dim = t.nodes.new("ShaderNodeLayerWeight"), t.nodes.new("ShaderNodeMapRange")
    for i, v in enumerate((.02, .55, 2.3, .35)):
        dim.inputs[i + 1].default_value = v
    t.links.new(face.outputs["Facing"], dim.inputs[0])
    t.links.new(dim.outputs[0], b.inputs["Emission Strength"])


# --------------------------------------------------------------------------- shapes of its own

def cutout(points, th, m, X, bevel=.0007):
    """A piece cut out of sheet: an outline in the local x, y, as thick as `th` about z = 0."""
    def one():
        bm = bmesh.new()
        lo, hi = ([bm.verts.new((x, y, z)) for x, y in points] for z in (-th / 2, th / 2))
        bm.faces.new(hi)
        bm.faces.new(lo[::-1])
        for i in range(len(points)):
            j = (i + 1) % len(points)
            bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
        return bm
    return kit.put(one(), m, X, bevel, lo=one())


def slab(a, b, ra, rb, n=5):
    """The outline of a bar from a to b with round ends."""
    a, b = V((*a, 0)), V((*b, 0))
    t = math.atan2(b.y - a.y, b.x - a.x)
    return [(b.x + rb * cos(t - pi / 2 + pi * k / n), b.y + rb * sin(t - pi / 2 + pi * k / n)) for k in range(n + 1)] + \
           [(a.x + ra * cos(t + pi / 2 + pi * k / n), a.y + ra * sin(t + pi / 2 + pi * k / n)) for k in range(n + 1)]


def flank(x):
    """The upright plane across x: the local x is the model's y, the local y its z."""
    return M(((0, 0, 1, x), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))


def plan(u, half, y0, y1, r):
    """Round a box's plan: its corners and sides take equal shares of u."""
    k = (u % 1) * 8
    i, t = int(k), k % 1
    cx, cy = ((half - r, y1 - r), (r - half, y1 - r), (r - half, y0 + r), (half - r, y0 + r))[i // 2]
    if i % 2 == 0:
        a = pi / 2 * (i // 2 + t)
        return cx + r * cos(a), cy + r * sin(a)
    nx, ny = ((r - half, y1 - r), (r - half, y0 + r), (half - r, y0 + r), (half - r, y1 - r))[i // 2]
    a = pi / 2 * (i // 2 + 1)
    return cx + (nx - cx) * t + r * cos(a), cy + (ny - cy) * t + r * sin(a)


def tray(half, y0, y1, z0, z1, m, X=M(), seed=0, floor=None):
    """An open box of folded sheet: its walls knocked about, their edge rolled over a wire."""
    def f(u, v):
        x, y = plan(u, half, y0, y1, .007)
        e = 4 * v * (1 - v) + .8 * v
        k = .0022 * N.noise(V((x * 9, y * 9 + 3 * seed, seed))) * e
        return V((x + k * (abs(x) > half - .008), y + k * (abs(x) < half - .008), z0 + (z1 - z0) * v))
    plate(f, 160, 12, .0016, m, X, dn=.0004, bevel=.0004, grid=(16, 1), back=1)
    box((2 * half - .004, y1 - y0 - .004, .003), floor or m, X @ at(0, (y0 + y1) / 2, z0 + .002), .0008)
    loop([X @ f(k / 48, 1) for k in range(48)], "hem", .0026)                # (worn to the steel by hands)


def wingnut(X, r=.0055, m="steel"):
    lathe([(0, 0), (r, 0), (r * .85, r * 1.1), (0, r * 1.1)], m, X, 16, lo=6)
    for s in (-1, 1):
        cutout(slab((s * r * .6, r * .7), (s * r * 2.1, r * 1.7), r * .55, r * .95, 4), .0022, m, X @ M.Rotation(pi / 2, 4, "X"), .0005)


def rivet(p, side, m="steel", r=.0048, h=.0035):
    """A round head on a side wall, out along x."""
    lathe([(0, 0), (r, 0), (r * .8, h * .75), (0, h)], m, M.Translation(p) @ (AX if side > 0 else M.Rotation(-pi / 2, 4, "Y")), 16, lo=6)


# --------------------------------------------------------------------------- the tools (each lies along its local x, z up)

def adjustable(X, k=1.0, m="tool"):
    P = [(-.100, -.0075), (-.106, 0), (-.100, .0075), (.026, .0085), (.040, .0165), (.058, .0215), (.082, .0165), (.090, .0060), (.066, .0040), (.064, -.0100), (.084, -.0120), (.082, -.0195),
         (.058, -.0225), (.040, -.0165), (.026, -.0085)]
    cutout([(x * k, y * k) for x, y in P], .0095 * k, m, X, .0016)
    lathe([(0, -.006), (.0058, -.006), (.0058, .006), (0, .006)], "steel", X @ at(.054 * k, -.006 * k, 0) @ AX, 16, lo=8)
    lathe([(.0050, -.0050 * k), (.0078, -.0050 * k), (.0078, .0050 * k), (.0050, .0050 * k)], "tar", X @ at(-.094 * k, 0, 0), 16, lo=False)


def pliers(X, m="grip", gape=.10):
    for s in (-1, 1):
        Y = X @ M.Rotation(s * gape, 4, "Z")
        cutout([(-.012, s * -.008), (.004, s * -.010), (.022, s * -.002), (.050, s * .0006), (.052, s * .0050), (.030, s * .0105), (.008, s * .0125), (-.012, s * .004)][::s], .0085, "tool", Y, .0010)
        wire([[Y @ V(p) for p in ((-.008, s * -.004, 0), (-.026, s * -.013, 0), (-.060, s * -.019, 0), (-.100, s * -.013, 0), (-.118, s * -.015, 0))]], m, .0056, tol=.002)
    lathe([(0, -.006), (.0075, -.006), (.0075, .006), (0, .006)], "steel", X, 18, lo=8)


def shafted(X, handle, m, blade, L=.10, w=.0035):
    """What has a turned handle: a screwdriver, a file, a chisel, an awl."""
    prof_ = {"wood": [(0, 0), (.0085, .001), (.0125, .014), (.0112, .040), (.0130, .068), (.0085, .088), (.0085, .098), (0, .098)],
             "amber": [(0, 0), (.0100, .001), (.0128, .010), (.0128, .066), (.0085, .074), (.0100, .086), (.0075, .092), (0, .092)]}["wood" if handle == "wood" else "amber"]
    Y = X @ AX
    lathe(prof_, m, Y, 28, lo=9)
    e = prof_[-1][1]
    if handle != "wood":                                            # (flutes)
        for k in range(6):
            a = pi / 3 * k
            box((.0024, .0034, .050), "void", Y @ M.Rotation(a, 4, "Z") @ at(.0119, 0, .038), .001, lo=False)
    else:
        lathe([(.0086, e - .012), (.0094, e - .012), (.0094, e + .001), (0, e + .001)], "brass", Y, 20, lo=8)
    if blade == "rod":
        lathe([(0, e - .002), (w, e - .002), (w, e + L - .012), (w * .9, e + L - .010), (0, e + L - .008)], "chrome", Y, 14, lo=6)
        cutout([(e + L - .014, -w * .9), (e + L, -w * 1.35), (e + L, w * 1.35), (e + L - .014, w * .9)], .0020, "chrome", X)
    elif blade == "file":
        cutout([(e - .002, -.004), (e + .012, -.0075), (e + L * .7, -.0078), (e + L, -.0040), (e + L, .0040), (e + L * .7, .0078), (e + .012, .0075), (e - .002, .004)], .0045, "black", X)
    else:
        cutout([(e - .002, -.0045), (e + .014, -.0050), (e + .022, -.0100), (e + L, -.0105), (e + L, .0105), (e + .022, .0100), (e + .014, .0050), (e - .002, .0045)], .0036, "tool", X)


def hammer(p, q):
    """Its grip at p, its head at q."""
    X = frm(p, q, (0, -1, 0))
    L = (V(q) - V(p)).length
    lathe([(0, 0), (.0135, .002), (.0150, .030), (.0120, .080), (.0100, L * .72), (.0125, L - .02), (.0115, L + .016), (0, L + .017)], "ply", X @ M.Diagonal((1, .78, 1, 1)), 28, lo=9)
    Y = X @ at(0, 0, L)
    box((.054, .024, .026), "tool", Y, .003)
    lathe([(0, 0), (.0125, 0), (.0110, .007), (.0150, .012), (.0150, .026), (.0130, .029), (0, .029)], "tool", Y @ at(.026, 0, 0) @ AX, 28, lo=10)
    cutout([(0, -.013), (.030, -.004), (.040, -.0015), (.040, .0015), (.030, .004), (0, .013)], .024, "tool", Y @ at(-.026, 0, 0) @ M.Rotation(pi, 4, "Y") @ M.Rotation(pi / 2, 4, "X"), .0012)


def tin(X):
    """A tin full of screws; some have got out."""
    thin(lambda u, v: V((.029 * cos(2 * pi * u) * (1 + .02 * sin(4 * pi * u + 1)), .029 * sin(2 * pi * u), .046 * v)), 56, 10, .0010, "chrome", X, grid=(14, 1))
    lathe([(0, 0), (.028, 0), (.028, .032), (0, .034)], "rusty", X, 28, lo=12)
    loop([X @ V((.029 * cos(a), .029 * sin(a), .046)) for a in np.linspace(0, 2 * pi, 28, endpoint=False)], "chrome", .0014)
    for k in range(18):
        a, r = 2.4 * k, .005 * math.sqrt(k)
        screw(X @ at(r * cos(a), r * sin(a), .036 + .002 * (k % 3), rx=R.uniform(-1.1, 1.1), ry=R.uniform(-1.1, 1.1)), R.uniform(.016, .026))


def screw(X, L=.022):
    m = R.choice(("steel", "brass", "rusty", "steel"))
    lathe([(0, 0), (.0014, .003), (.0021, .006), (.0021, L - .003), (.0044, L), (0, L + .0010)], m, X, 10, .0002, lo=False)


def coiled(X, r, m, n, wd=.0014, fat=.007):
    """A coil of wire, tied in two places."""
    P = []
    for k in range(n * 20 + 1):
        a = 2 * pi * k / 20
        rr = r + fat * sin(a * .37 + 1.7 * sin(a * .11))
        P.append(X @ V((rr * cos(a), rr * sin(a) * .94, fat + fat * .8 * cos(a * .53 + 1))))
    wire([P], m, wd, 3, lo=False).reach = .006
    loop([X @ V((r * cos(a), r * sin(a) * .94, fat)) for a in np.linspace(0, 2 * pi, 18, endpoint=False)], m, fat * .80)
    for a in (.7, 3.4):
        C = X @ at(r * cos(a), r * sin(a) * .94, fat, rz=a) @ M.Rotation(pi / 2, 4, "X")
        loop([C @ V(((fat + .004) * cos(t), (fat + .003) * sin(t), 0)) for t in np.linspace(0, 2 * pi, 14, endpoint=False)], "cable", .0022)


def reel(X, m="bluetape", r=.034, w=.019):
    lathe([(.017, 0), (r, 0), (r + .0006, w * .5), (r, w), (.017, w)], m, X, 48, lo=20)
    lathe([(.0145, .0005), (.0175, .0005), (.0175, w - .0005), (.0145, w - .0005), (.0145, .0005)], "paper", X, 36, lo=12)


# --------------------------------------------------------------------------- the box

def case():
    bind(STILL)
    tray(HALF, -DEEP, DEEP, FLOOR, RIM, "paint", seed=1)
    # a pressed rib round its foot
    loop([V((*plan(k / 48, HALF + .0012, -DEEP - .0012, DEEP + .0012, .008), FLOOR + .012)) for k in range(48)], "paint", .0028)
    for e, (dy, dz) in SWING.items():
        for n in (1, 2):
            a, b = sorted((e * (.001 + dy * n), e * (.119 + dy * n)))
            z0 = .472 + dz * n
            tray(TRAY, a, b, z0, z0 + TALL, "paint" if (e, n) != (1, 1) else "paint2", seed=e * n + 5)
        # the links: two long flat ones an end, a rivet at every tier
        for s in (-1, 1):
            for y, tiers in ((.045 if e < 0 else .030, 2), (.095 if e < 0 else .075, 2)):
                if (e, s, y) == (1, -1, .075):                      # (one is gone: a twisted wire holds in its place)
                    a, b = V((s * .204, y, .508)), V((s * .204, y + dy, .508 + dz))
                    wire([[a + V((0, .004 * sin(9 * t + f), 0)) + (b - a) * t + V((s * .003 * cos(9 * t + f), 0, 0)) for t in np.linspace(0, 1, 9)] for f in (0, pi)], "steel", .0022)
                    tiers = 0
                p = [(e * (y + dy * n), .508 + dz * n) for n in range(3)]
                if tiers:
                    cutout(slab(p[0], p[tiers], .0072, .0072), .0026, "zinc", flank(s * .2045))
                for q in p:
                    rivet(V((s * .2050, *q)), s)
    dy, dz = SWING[-1]
    # the half-round strips to pull the front trays by; one has lost its other half
    arc = lambda r, t: V((0, -r * sin(t), -r * cos(t)))
    for n, x0, x1 in ((1, -.176, .176), (2, -.176, .012)):
        c = V((0, -.119 - dy * n, .472 + dz * n + .027))
        thin(lambda u, v: c + V((x0 + (x1 - x0) * u, 0, 0)) + arc(.0088, pi * (1 - v)) + V((0, .002, 0)), 40, 10, .0014, "alu", grid=(1, 4), dn=.0004)
        bolts([(c + V((x, -.0078, 0)), AY) for x in np.linspace(x0 + .012, x1 - .012, 3)], "steel", None, .0034, .002)
    c = V((0, -.119 - dy * 2, .472 + dz * 2 + .027))
    for x in (.040, .110, .164):
        lathe([(0, 0), (.0024, 0), (.0024, .0012), (0, .0012)], "tar", M.Translation(c + V((x, .0002, 0))) @ AY, 12, lo=False)
    # a split corner of the box, patched
    f = lambda u, v: V((-.172 + .110 * u + .008 * v, -DEEP - .0032 - .0012 * sin(4 * u + 2 * v), .437 + .066 * v - .007 * u))
    thin(f, 24, 14, .0020, "zinc", grid=(4, 3), dn=.0010)
    bolts([(f(a, b) + V((0, -.001, 0)), AY) for a, b in ((.07, .12), (.5, .10), (.93, .13), (.07, .88), (.48, .9), (.93, .86))], "steel", None, .0042, .003)
    # partitions
    for x, y0, y1, z in ((-.012, -.287, -.173, .582), (-.030, -.202, -.088, .528), (.085, .083, .197, .602), (-.070, .043, .157, .538)):
        bar((.0016, y1 - y0, .034), "paint2", at(x, (y0 + y1) / 2, z + .017), .0003)
    # a hasp on the front tray and a barn lock that shuts nothing any more
    f = -.119 - 2 * dy
    box((.020, .003, .034), "zinc", at(.078, f - .003, .614), .001)
    loop([V((.078 + .0065 * cos(a), f - .010 - .0065 * sin(a), .606)) for a in np.linspace(0, 2 * pi, 14, endpoint=False)], "steel", .0022)
    P = M.Translation((.080, f - .0140, .560)) @ M.Rotation(radians(7), 4, "Y")
    cutout([(-.020, -.004), (-.015, -.019), (0, -.023), (.015, -.019), (.020, -.004), (.018, .017), (-.018, .017)], .0145, "brass", P @ M.Rotation(pi / 2, 4, "X"), .0022)
    wire([[P @ V((s * .0115, 0, z)) if s else P @ V((x, 0, z)) for s, x, z in ((-1, 0, .012), (-1, 0, .034), (0, -.009, .046), (0, 0, .050), (0, .009, .046), (1, 0, .034), (1, 0, .012))]], "steel", .0033, tol=.0015)
    lathe([(0, 0), (.0062, 0), (.0062, .0012), (0, .0012)], "tar", P @ at(0, -.0074, -.006) @ AY, 16, lo=False)


def lid():
    c, s = cos(radians(LID_LEAN)), sin(radians(LID_LEAN))
    X = M(((1, 0, 0, 0), (0, s, -c, 0), (0, c, s, 0), (0, 0, 0, 1)))        # its x; up it; out of its inside
    X = M.Translation(LID_AT) @ X @ at(0, .003, -.026)
    bind(STILL)
    for x in (-.130, .125):
        pipe(LID_AT + V((x - .020, 0, 0)), LID_AT + V((x + .020, 0, 0)), .0042, "steel", 14)
        box((.036, .002, .020), "zinc", at(x, LID_AT.y - .0005, LID_AT.z - .015), .0006)
    bind(to("Lid", "lid"))
    tray(TRAY + .002, 0, LID_DEEP, 0, .026, "paint2", X, seed=9)
    for x in (-.130, .125):
        box((.036, .022, .002), "zinc", X @ at(x, .0125, .0045), .0006)
        bolts([(V((x + a, .014, .006)), M()) for a in (-.011, .011)], "steel", X, .0032, .002)
    for y in (.045, .105):                                          # ribs pressed into it
        wire([[X @ V((-.165, y, -.0004)), X @ V((0, y, -.0010)), X @ V((.165, y, -.0004))]], "paint2", .0032)
    # its carrying handle, folded down outside, and the latch at its free edge
    H = [(-.070, .092, -.003), (-.070, .092, -.012), (-.066, .060, -.014), (-.050, .050, -.015), (.050, .050, -.015), (.066, .060, -.014), (.070, .092, -.012), (.070, .092, -.003)]
    wire([[X @ V(p) for p in H]], "chrome", .0042, tol=.0015)
    for a in (-1, 1):
        box((.022, .024, .004), "zinc", X @ at(a * .070, .092, -.003), .001)
    lathe([(0, -.040), (.0085, -.040), (.0095, 0), (.0085, .040), (0, .040)], "bakelite", X @ at(0, .050, -.015) @ AX, 20, lo=8)
    box((.030, .004, .030), "chrome", X @ at(.010, LID_DEEP + .003, .012), .001)
    wire([[X @ V(p) for p in ((-.003, LID_DEEP + .004, .022), (-.003, LID_DEEP + .012, .034), (.010, LID_DEEP + .014, .040), (.023, LID_DEEP + .012, .034), (.023, LID_DEEP + .004, .022))]], "steel", .0023)
    # what somebody kept in it: a strip of leather with drill bits
    cutout([(-.062, -.012), (.058, -.010), (.060, .010), (-.060, .012)], .0030, "leather", X @ at(-.075, .080, .0065))
    for k in range(6):
        r = .0046 - .0005 * k
        lathe([(0, 0), (r, .001), (r, .070 - .006 * k), (0, .074 - .006 * k)], "tool" if k % 2 else "black", X @ at(-.125 + .020 * k, .052, .0085, rx=-pi / 2, rz=.05 * (k % 3 - 1)), 10, lo=5)


def frame_and_works():
    """What the legs are bolted to, and what drives them."""
    bind(STILL)
    ears = [(-.128, .405), (.128, .405), (.132, .440), (.130, .492), (.116, .508), (.084, .508), (.070, .486), (.060, .458), (-.060, .458), (-.070, .486), (-.084, .508), (-.116, .508), (-.130, .492), (-.132, .440)]
    for s in (-1, 1):
        cutout(ears, .005, "black", flank(s * .2105), .0010)
        for y in (-.100, .100):
            motor(M.Translation((s * .2215, y, .480)) @ AX, .0265, .018, "hammered")
            pipe((s * .228, y, .480), (s * .246, y, .480), .0105, "steel", 16)
            wire([[V((s * .216, y * .74, .462)), V((s * .230, y * .66, .450)), V((s * .226, y * .52, .432)), V((s * .212, y * .46, .418))]], "cable", .0034)
        for y in (-.045, .045):
            bolts([(V((s * .2135, y, .430)), M.Rotation(s * pi / 2, 4, "Y"))], "rusty", None, .0065, .005)
    for y in (-.100, .100):                                         # two angles under the box
        box((.418, .028, .004), "black", at(0, y, .4165), .001)
        box((.418, .004, .026), "black", at(0, y + math.copysign(.012, y), .4035), .001)
    # slung between them: a battery in a strap, a gear motor
    box((.150, .096, .062), "tar", at(-.050, -.010, .382), .005)
    box((.156, .102, .010), "bakelite", at(-.050, -.010, .410), .002)
    for y in (-.036, .018):
        lathe([(0, 0), (.0085, 0), (.0075, .012), (0, .012)], "brass", at(-.127, y, .386) @ M.Rotation(-pi / 2, 4, "Y"), 16, lo=7)
    for x in (-.095, -.010):
        w = [(.0, -.062), (.0, .042)]
        for y in (-.0600, .0400):
            box((.018, .0024, .070), "leather", at(x, y, .381), .0006)
        box((.018, .102, .0024), "leather", at(x, -.010, .3495), .0006)
        box((.022, .004, .016), "steel", at(x, -.0625, .375), .001)
    lathe([(0, -.045), (.026, -.045), (.030, -.036), (.030, .030), (.022, .036), (.022, .046), (0, .046)], "hammered", at(.100, .010, .384) @ AY, 36, lo=14)
    pipe((.100, -.036, .384), (.100, -.070, .384), .0060, "steel", 14)
    lathe([(0, 0), (.024, 0), (.024, .012), (0, .012)], "brass", at(.100, -.055, .384) @ AY, 40, lo=16)
    for k in range(18):
        a = 2 * pi * k / 18
        box((.0040, .012, .0050), "brass", at(.100 + .0252 * cos(a), -.061, .384 + .0252 * sin(a), ry=-a), .0008, lo=False)
    for m, y, z in (("red", -.036, .404), ("cable", .018, .398)):
        wire([[V((-.136, y, .386)), V((-.158, y, .384)), V((-.172, y * .8, z)), V((-.176, y * .7, .422))]], m, .0036)
    wire([[V((.126, .030, .392)), V((.148, .034, .396)), V((.156, .030, .410)), V((.156, .028, .424))]], "cableg", .0036)
    # a grille it has not put back yet, wired to the back
    G = at(-.040, DEEP + .010, .462, ry=radians(-4))
    for z in (-.036, .036):
        box((.196, .006, .010), "white", G @ at(0, 0, z), .0012)
    for x in (-.093, .093):
        box((.010, .006, .064), "white", G @ at(x, 0, 0), .0012)
    for k in range(5):
        bar((.178, .0022, .0125), "white", G @ at(0, .000, -.024 + .012 * k, rx=radians(38)), .0004)
    for x in (-.070, .060):
        wire([[G @ V((x, -.011, .030)), G @ V((x, .005, .034)), G @ V((x + .003, .006, .042)), G @ V((x, -.011, .046))]], "steel", .0022)


def inside_of_it():
    """The deep part between the trays: its brain, and the hammer that did not fit anywhere else."""
    bind(STILL, texel=.7)
    box((.390, .232, .003), "tar", at(0, 0, FLOOR + .005), .001)
    # a transformer
    box((.062, .050, .054), "rusty", at(-.120, -.012, .452), .002)
    for s in (-1, 1):
        box((.036, .012, .036), "copper", at(-.120, -.012 + s * .030, .453), .005, 3)
    for k in range(5):
        lathe([(0, 0), (.0055, 0), (.0055, .007), (0, .007)], "brass", at(-.140 + .010 * k, -.012, .478), 12, lo=6)
    for k in range(4):                                              # relays under clear-gone caps
        box((.022, .034, .036), ("tar", "bakelite", "tar", "cab")[k], at(.020 + .029 * k, .012, .444), .003)
        box((.012, .018, .008), "copper", at(.020 + .029 * k, .012, .464), .002)
    for k, m in enumerate(("red", "cableb", "cable", "cableg", "red", "cable")):
        y = -.050 + .013 * k
        wire([[V((-.095, y * .4 - .01, .474)), V((-.060, y, .492 + .004 * (k % 3))), V((-.010, y + .018 * sin(k * 2.1), .482 + .005 * (k % 2))), V((.030 + .02 * k, .012 + .5 * y, .474))]], m, .0032)
    bind(STILL)
    hammer(V((.130, -.040, .458)), V((-.085, -.020, .612)))


def contents():
    bind(STILL, texel=1.2)
    # the front upper tray: what is wanted most
    adjustable(at(-.100, -.252, .594, rz=radians(6), rx=radians(8)), .92)
    adjustable(at(-.098, -.205, .592, rz=radians(172), rx=radians(-5)), .78, "black")
    pliers(at(.120, -.224, .594, rz=radians(5), ry=radians(-4)))
    shafted(at(-.186, -.190, .640, rz=radians(-24), ry=radians(17)), "amber", "amber", "rod", .110)
    shafted(at(.010, -.292, .642, rz=radians(68), ry=radians(26)), "amber", "bakelite", "rod", .085, .0030)
    shafted(at(.186, -.192, .634, rz=radians(190), ry=radians(16)), "wood", "wood", "file", .125)
    for p, a in (((-.150, -.268), .4), ((-.022, -.270), 2.0), ((.090, -.268), 1.0), ((.105, -.185), 2.6), ((-.160, -.226), 1.7)):
        screw(at(*p, .5866, rx=pi / 2, rz=a))
    # the front lower one
    tin(at(.150, -.128, .5325))
    for x, y, a in ((.095, -.110, .7), (.105, -.140, 2.2), (.070, -.150, 1.2), (.050, -.105, 2.9), (.080, -.128, .1)):
        screw(at(x, y, .5326, rx=pi / 2, rz=a))
    shafted(at(-.188, -.150, .558, rz=radians(4), ry=radians(5)), "wood", "wood", "chisel", .070)
    shafted(at(-.182, -.110, .552, rz=radians(-5), ry=radians(3)), "wood", "grip", "chisel", .060)
    reel(at(.010, -.132, .552, rx=radians(28), ry=radians(-8)))
    # the back ones
    coiled(at(-.120, .142, .606, rx=radians(8)), .044, "copper", 7)
    coiled(at(.010, .150, .606), .036, "rusty", 6, .0012, .006)
    adjustable(at(.078, .140, .620, rz=radians(10), ry=radians(-4)), .95)
    reel(at(.150, .112, .606), "tar", .030, .016)
    shafted(at(-.030, .058, .584, rz=radians(6), ry=radians(4)), "amber", "amber", "rod", .070)
    rag()


def rag():
    """An oily rag thrown over the edge of the front tray."""
    way = [(-.216, .600), (-.232, .612), (-.262, .622), (-.282, .637), (-.2925, .638), (-.2985, .622), (-.3010, .590), (-.3000, .560), (-.2985, .534)]
    rows = tuple((k / (len(way) - 1), *p) for k, p in enumerate(way))

    def f(u, v):
        y, z = kit.prof(rows, v)
        free = min(1, abs(v - .5) * 2.4)
        w = u + .10 * sin(3.0 * v + 1) + .04 * sin(8 * u + 5 * v)
        k = free * (.0070 * sin(10.5 * w + .6) + .0030 * sin(24 * w * (1 + .2 * v)))
        x = .1500 + (.030 + .010 * v) * (2 * u - 1) + .008 * sin(5 * v)
        return V((x, y - abs(k) * (v > .5) - .003, z + (k if v < .45 else 0) - max(0, v - .75) * (.10 * u - .03 * sin(8 * u))))
    thin(f, 60, 60, .0022, "rag", grid=(12, 14), dn=.0010, bevel=0)


# --------------------------------------------------------------------------- the legs

def square(a, b, w, m, front=(0, -1, 0)):
    """A square tube from a to b."""
    X = frm(a, b, front)
    L = (V(b) - V(a)).length
    return bar((w, w, L), m, X @ at(0, 0, L / 2), .0022)


def leg(k):
    hip, knee, foot = joints(k)
    s, e = (1 if hip.x > 0 else -1), (1 if hip.y > 0 else -1)
    d = V((knee.x - hip.x, knee.y - hip.y, 0)).normalized()
    side = V((-d.y, d.x, 0))
    across = lambda p: M.Translation(p) @ M(((d.x, 0, side.x, 0), (d.y, 0, side.y, 0), (0, -1, 0, 0), (0, 0, 0, 1)))      # its z along the knee's axle
    bind(to(f"AccentLeg{k}Upper", f"u{k}"))
    lathe([(0, -.0150), (.009, -.0135), (.0150, 0), (.009, .0135), (0, .0150)], "chrome", M.Translation(hip), 24)
    L = (knee - hip).length
    F = M.Translation(hip) @ M([(*c, 0) for c in zip((knee - hip).normalized(), side.cross((knee - hip).normalized()), side)] + [(0, 0, 0, 1)])       # its x along the thigh, z along the axle
    for w in (-1, 1):                                               # two cheeks, on one leg cut from the lid's lost half
        cutout(slab((0, 0), (L, 0), .0135, .0190), .0042, "paint2" if k == 1 else "zinc", F @ at(0, 0, w * .0190), .0008)
        bolts([(V((0, 0, w * .0222)), M())], "steel", F, .0080, .004)
        bolts([(V((x, 0, w * .0218)), M()) for x in (L * .30, L * .72)], "rusty", F, .0048, .003)
    # a door closer between them: its cylinder, its rod, the screw that sets it
    p, q = F @ V((L * .13, 0, 0)), F @ V((L * .60, 0, 0))
    X = frm(p, q, side)
    lathe([(0, 0), (.0115, 0), (.0145, .004), (.0145, .088), (.0115, .092), (.0090, .092), (.0090, .102), (0, .102)], ("hammered", "green", "green", "hammered")[k], X, 28, lo=10)
    pipe(q, F @ V((L * .92, 0, 0)), .0058, "chrome", 14)
    T = [F @ V(p) for p in ((.012, .016, .010), (L * .25, .024, .012), (L * .55, .025, .010), (L * .84, .024, .008))]
    wire([T], "cable", .0034)
    motor(across(knee), .0245, .034, "hammered" if k in (0, 3) else "black")

    bind(to(f"AccentLeg{k}Lower", f"l{k}"), texel=1.1)
    z = (foot - knee).normalized()
    ln = (foot - knee).length
    P = lambda t: knee + z * (ln * t)
    fr = -V((d.x, d.y, 0))
    lathe([(0, -.0295), (.0090, -.0295), (.0090, .0295), (0, .0295)], "steel", across(knee), 18, lo=8)
    for w in (-1, 1):                                               # the fork that takes the knee
        G = M.Translation(knee + side * w * .0255) @ M([(*c, 0) for c in zip(z, side.cross(z), side)] + [(0, 0, 0, 1)])
        cutout(slab((0, 0), (.066, 0), .0175, .0110), .0040, "black", G, .0008)
        bolts([(V((.052, 0, w * .0030)), M())], "steel", G, .0050, .003)
    pin = across(P(.078))
    lathe([(0, -.0250), (.0055, -.0250), (.0055, .0250), (0, .0250)], "steel", pin, 14, lo=6)
    low = P(1 - .058 / ln)
    if k in (0, 3):                                                 # a square tube, a thinner one out of it, held by a clamp
        square(P(.050), P(.56), .0280, "zinc", fr)
        X = frm(P(.56), foot, fr)
        box((.0400, .0400, .026), "rusty", X @ at(0, 0, -.004), .003)
        for w in (-1, 1):
            box((.010, .022, .022), "rusty", X @ at(w * .0055, -.028, -.004), .0015)
        lathe([(0, -.022), (.0040, -.022), (.0040, .022), (0, .022)], "steel", X @ at(0, -.032, -.004) @ AX, 12, lo=6)
        wingnut(X @ at(.013, -.032, -.004) @ AX, .0060)
        square(P(.54), low, .0205, "zinc", fr)
        square(P(.86), low, .0245, "rusty", fr)
        if k == 0:                                                  # (a magnet on it, bristling with what it picked up)
            X = frm(P(.63), foot, side)
            box((.0230, .0130, .044), "tagr", X @ at(0, -.0165, .022), .002)
            for z_ in (.0045, .0395):
                box((.0236, .0136, .009), "steel", X @ at(0, -.0165, z_), .001)
            for i in range(9):
                screw(X @ at(R.uniform(-.008, .008), -.0225, (.004, .040)[i % 2] + R.uniform(-.003, .003), rx=pi / 2 + R.uniform(-1.0, 1.0), ry=R.uniform(-.9, .9)), R.uniform(.016, .024))
        if k == 3:                                                  # (it broke once: a joiner's rule for a splint, wire and tape)
            box((.026, .0050, .185), "ply", frm(P(.22), P(.8), fr) @ at(0, -.0175, .088), .0008)
            for t in (.24, .43):
                X = frm(P(t), P(t + .1), fr)
                strip(X, .0168, .0190, .030, "bluetape" if t < .3 else "steel")
    else:                                                           # scaffold tube with a coupler
        pipe(P(.050), P(.50), .0142, "zinc" if k == 1 else "oil", 26)
        X = frm(P(.47), foot, fr)
        lathe([(0, 0), (.0190, 0), (.0205, .003), (.0205, .033), (.0190, .036), (0, .036)], "rusty", X, 28, lo=12)
        for w in (-1, 1):
            box((.012, .028, .030), "rusty", X @ at(w * .0075, -.0300, .018), .003)
        lathe([(0, -.026), (.0045, -.026), (.0045, .024), (0, .024)], "steel", X @ at(0, -.034, .018) @ AX, 12, lo=6)
        bolts([(V((w * .0170, -.034, .018)), AX) for w in (-1, 1)], "steel", X, .0085, .007)
        pipe(P(.49), low, .0115, "chrome" if k == 1 else "zinc", 24)
        if k == 1:                                                  # (a joiner's level tied to it, so that it knows where down is)
            Y = frm(P(.17), P(.8), side) @ at(0, -.0225, .080)
            box((.022, .0160, .172), "ply", Y, .0015)
            box((.0225, .0165, .034), "brass", Y @ at(0, 0, .010), .0008)
            lathe([(0, -.012), (.0042, -.011), (.0042, .011), (0, .012)], "vial", Y @ at(0, -.0068, .010), 14, lo=6)
            for t in (-.062, .060):
                strip(frm(P(.17), P(.8), side) @ at(0, -.0100, .080 + t), .0165, .0255, .010, "cable")
        if k == 2:
            strip(frm(P(.66), foot, fr), .0118, .0118, .055, "bluetape")
    # a cable down to the foot's magnet, tied with wire
    o = -fr * .0215 + side * .004
    wire([[P(.05) - fr * .020 + side * .012, P(.16) + o * 1.15, P(.33) + o, P(.50) + o * 1.45, P(.68) + o * .95, P(.84) + o, low + o * .7]], "cable", .0036)
    # the foot: a chair leg's rubber end, a ball, a sucker
    lathe([(0, 0), (.0165, 0), (.0190, .004), (.0190, .030), (.0205, .034), (.0205, .040), (0, .040)], "rubber", frm(low - z * .012, foot), 28, lo=11)
    lathe([(0, .024), (.0085, .026), (.0110, .034), (.0085, .042), (0, .044)], "chrome", M.Translation((foot.x, foot.y, 0)), 20, lo=8)
    lathe([(0, .0285), (.0125, .0285), (.0140, .0200), (.0240, .0125), (.0330, .0040), (.0360, .0010), (.0350, 0), (0, 0)], "sucker", M.Translation((foot.x, foot.y, 0)), 40, lo=18)


def strip(X, a, b, h, m, boxy=True):
    """Something wound round a tube, a lap over a lap: half widths a, b."""
    def f(u, v, k=.0011):
        t = 2 * pi * u
        c, s_ = cos(t), sin(t)
        q = (abs(c) ** 5 + abs(s_) ** 5) ** (-1 / 5) if boxy and a != b else 1
        g = k * ((5 * v + u) % 1)
        return X @ V(((a + g) * c * q, (b + g) * s_ * q, h * v))
    plate(f, 48, 30, .0010, m, dn=.0003, bevel=0, grid=(12, 1), rim=False, reach=.004, low=lambda u, v: f(u, v, 0))


# --------------------------------------------------------------------------- the lamp: its eye

def parallel(p, q, back, m="arm", start=.012, end=.012):
    """An arm of the drafting lamp: two square tubes side by side in its plane, `back` across them."""
    L = (q - p).length
    X = frm(p, q, back)
    for w in (-1, 1):
        bar((.0092, .0092, L - start - end), m, X @ at(0, w * .0135, start + (L - start - end) / 2), .0010)
    return X, L


def lamp():
    d = V((LAMP_HEAD.x - LAMP_FOOT.x, LAMP_HEAD.y - LAMP_FOOT.y, 0)).normalized()        # the way it reaches
    n = V((-d.y, d.x, 0))                                                                 # its axles
    axle = lambda p: M.Translation(p) @ n.to_track_quat("Z", "Y").to_matrix().to_4x4()
    bind(STILL, texel=1.2)
    # a draughtsman's table clamp bitten into the end of the box
    x, y = LAMP_FOOT.x, LAMP_FOOT.y
    box((.052, .030, .009), "arm", at(-.206, y, .5290), .002)
    box((.009, .030, .056), "arm", at(x - .0015, y, .5030), .002)
    box((.010, .030, .020), "arm", at(-.183, y, .5170), .002)
    pipe((x - .024, y, .494), (-.202, y, .494), .0042, "steel", 14)
    lathe([(0, 0), (.0095, 0), (.0095, .004), (0, .005)], "steel", at(-.2115, y, .494) @ AX, 18, lo=8)
    pipe((x - .024, y - .016, .492), (x - .024, y + .016, .496), .0036, "steel", 12)
    lathe([(0, .532), (.0150, .532), (.0150, .538), (.0105, .542), (.0105, .572), (.0140, .574), (.0140, .580), (0, .580)], "arm", at(x, y, 0), 28, lo=10)
    bind(to("LampTurn", "lampturn"), texel=1.2)                     # (the fork turns on its post)
    for w in (-1, 1):
        cutout([(-.018, -.026), (.018, -.026), (.020, -.004), (.012, .014), (-.012, .014), (-.020, -.004)], .0030, "arm", axle(LAMP_FOOT) @ M([(1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 1, w * .0125), (0, 0, 0, 1)])
               @ M.Rotation(level(axle(LAMP_FOOT)), 4, "Z"), .0006)
    wingnut(axle(LAMP_FOOT) @ at(0, 0, .0145))
    bolts([(V((0, 0, -.0155)), M())], "steel", axle(LAMP_FOOT), .0065, .004)

    bind(to("LampLower", "lamp0"), texel=1.2)
    X, L = parallel(LAMP_FOOT, LAMP_ELBOW, d)
    pipe(axle(LAMP_FOOT) @ V((0, 0, -.0105)), axle(LAMP_FOOT) @ V((0, 0, .0105)), .0050, "steel", 12)
    for w in (-1, 1):                                               # the springs that carry it, hooked on a pin
        spring(X @ at(w * .0125, 0, 0), .0072, .040, .235, 34, .0015, "chrome")
        lathe([(0, .036), (.0048, .036), (.0048, .239), (0, .239)], "tar", X @ at(w * .0125, 0, 0), 12, lo=False)      # (dark between its coils)
        wire([[X @ V((w * .0125, 0, .236)), X @ V((w * .0125, 0, .300)), X @ V((w * .0125, .010, .330))]], "steel", .0022)
        wire([[X @ V((w * .0125, 0, .042)), X @ V((w * .0125, .004, .022)), X @ V((w * .004, .011, .016))]], "steel", .0022)
    pipe(X @ V((-.017, .0135, .332)), X @ V((.017, .0135, .332)), .0032, "steel", 10)
    wire([[X @ V(p) for p in ((.0085, -.014, .020), (.0100, -.020, .12), (.0095, -.020, .30), (.0095, -.019, L - .05), (.004, -.024, L - .01))]], "cableg", .0030)
    for t in (.10, .27, .42):
        box((.0100, .0125, .004), "tar", X @ at(.004, -.0165, t), .001)
    for w in (-1, 1):                                               # the elbow's two cheeks
        E = X @ at(0, 0, L) @ M(((0, 0, 1, w * .0088), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
        cutout([(-.0200, -.030), (.0200, -.030), (.0240, -.004), (.0170, .0165), (0, .0210), (-.0170, .0165), (-.0240, -.004)], .0030, "arm", E, .0006)
        bolts([(V((a, -.021, w * .0025)), M()) for a in (-.0135, .0135)], "steel", E, .0042, .003)
    wingnut(axle(LAMP_ELBOW) @ at(0, 0, .0105), .0066)
    bolts([(V((0, 0, -.0120)), M())], "steel", axle(LAMP_ELBOW), .0070, .004)

    bind(to("LampUpper", "lamp1"), texel=1.2)
    X, L = parallel(LAMP_ELBOW, LAMP_HEAD, (0, 0, 1), start=.004, end=.010)
    pipe(axle(LAMP_ELBOW) @ V((0, 0, -.0070)), axle(LAMP_ELBOW) @ V((0, 0, .0070)), .0095, "steel", 16)
    spring(X @ at(0, 0, 0), .0066, .036, .170, 26, .0015, "chrome")
    lathe([(0, .032), (.0042, .032), (.0042, .174), (0, .174)], "tar", X, 12, lo=False)
    wire([[X @ V((0, 0, .171)), X @ V((0, 0, .215)), X @ V((0, .010, .236))]], "steel", .0022)
    wire([[X @ V((0, 0, .037)), X @ V((0, .003, .022)), X @ V((0, .012, .014))]], "steel", .0022)
    wire([[X @ V(p) for p in ((.0070, -.016, .012), (.0085, -.020, .10), (.0085, -.0205, .22), (.0070, -.019, L - .03), (.004, -.014, L - .004))]], "cableg", .0030)
    strip(X @ at(0, 0, L * .70), .0075, .0205, .034, "tar")
    for w in (-1, 1):
        E = X @ at(0, 0, L) @ M(((0, 0, 1, w * .0065), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
        cutout([(-.0190, -.026), (.0190, -.026), (.0170, .004), (.0080, .0125), (-.0080, .0125), (-.0170, .004)], .0026, "arm", E, .0006)
    shade(axle(LAMP_HEAD))


def level(X):
    """How far the frame X has to be turned about its z for its y to stand up."""
    up = X.to_3x3().inverted() @ V((0, 0, 1))
    return math.atan2(up.y, up.x) - pi / 2


def shade(axle):
    bind(to("Lamp", "lamp2"), texel=1.4)
    X = frm(SHADE, SHADE + LOOK, (0, 0, 1))                         # its z where it looks, its -y up
    neck = X @ V((0, -.0300, -.040))
    lathe([(0, -.0052), (.0120, -.0052), (.0120, .0052), (0, .0052)], "arm", axle, 24, lo=10)
    wingnut(axle @ at(0, 0, .0085), .0058)
    pipe(LAMP_HEAD + V((0, 0, -.006)), neck, .0058, "chrome", 16)
    lathe([(0, 0), (.0110, 0), (.0110, .008), (.0075, .012), (0, .012)], "steel", frm(neck, LAMP_HEAD, (0, -1, .01)) @ at(0, 0, -.002), 20, lo=8)
    ring = [(.0295, -.084), (.0310, -.078), (.0310, -.016), (.0335, -.008), (.0450, .004), (.0600, .020), (.0705, .040), (.0755, .062), (.0770, .066)]

    def bell(u, v, off=0.0):
        r, z = kit.prof(ROWS, v)
        a = 2 * pi * u
        dent = max(0, v - .55) / .45
        r -= dent * (.0080 * bump(math.remainder(a - 5.4, 2 * pi), .36) - .0040 * bump(math.remainder(a - 6.05, 2 * pi), .25) + .0035 * bump(math.remainder(a - 2.2, 2 * pi), .4))
        if off:                                                     # (square to the skin)
            (r0, z0), (r1, z1) = kit.prof(ROWS, max(0, v - .01)), kit.prof(ROWS, min(1, v + .01))
            n = V((z1 - z0, r0 - r1)).normalized() * off
            r, z = r + n.x, z + n.y
        return V((r * cos(a), r * sin(a), z + .006 * dent * bump(math.remainder(a - 5.4, 2 * pi), .35)))
    far = [0.0]
    for a, b in zip(ring, ring[1:]):
        far.append(far[-1] + math.dist(a, b))
    ROWS = tuple((s / far[-1], *p) for s, p in zip(far, ring))
    slot = lambda u, v: max(abs(((u * 10) % 1) - .5) / 10 * 2 * pi * .031 - .0032, abs(kit.prof(ROWS, v)[1] + .050) - .0150)
    plate(bell, 130, 80, .0014, "green", X, g=slot, dn=.0003, bevel=.0004, grid=(26, [0, .05, .42, .50, .62, .76, .90, 1]), back=0)
    plate(lambda u, v: bell(1 - u, .42 + .58 * v, -.0021), 90, 36, .0006, "white", X, dn=.0002, bevel=0, grid=(26, [0, .25, .5, .75, 1]), rim=False)
    loop([X @ bell(k / 60, 1, -.0004) for k in range(60)], "green", .0022)
    lathe([(0, -.092), (.0140, -.092), (.0270, -.087), (.0300, -.082), (0, -.080)], "green", X, 36, lo=16)
    lathe([(0, -.080), (.0270, -.080), (.0270, -.010), (0, -.010)], "tar", X, 28, lo=12)             # the holder behind the slots
    wire([[X @ V((.004, .006, -.090)), X @ V((.006, .004, -.108)), X @ V((.010, -.020, -.112)), X @ V((.012, -.048, -.088)), LAMP_HEAD + V((.010, .010, -.004)), LAMP_HEAD + V((.002, .016, .002))]], "cableg", .0031)
    lathe([(0, -.004), (.0330, -.004), (.0380, .004), (.0400, .012), (.0400, .024), (.0370, .027), (.0345, .020), (0, .018)], "black", X, 44, lo=24)
    bolts([(V((.0378 * cos(a), .0378 * sin(a), .0262)), M()) for a in (.5, 2.6, 4.7)], "steel", X, .0030, .002)
    lathe([(.0345, .0170), (.0345, .0215), (.0285, .0260), (.0262, .0255), (.0262, .0170), (.0345, .0170)], "chrome", X, 44, lo=24)
    bind(to("Eye", "eye"))
    lathe([(0, .017), (.0275, .017), (.0275, .0225), (.0225, .0280), (.0215, .0268), (.0155, .0325), (.0145, .0312), (.0080, .0350), (0, .0362)], "lit", X, 40, lo=24)


# --------------------------------------------------------------------------- the arm with the drill

def beam(p, q, w0, w1):
    """A frame whose x runs from p to q, z along the model's x."""
    a = (q - p).normalized()
    return M.Translation(p) @ M([(*c, 0) for c in zip(a, V((1, 0, 0)).cross(a), V((1, 0, 0)))] + [(0, 0, 0, 1)]), (q - p).length


def arm():
    bind(STILL, texel=1.2)
    x, y = SHOULDER.x, SHOULDER.y
    box((.010, .036, .046), "black", at(.2065, y, .500), .002)
    box((.044, .036, .008), "black", at(.2235, y, .5250), .002)
    lathe([(0, .529), (.0190, .529), (.0190, .541), (.0150, .543), (.0150, .550), (0, .550)], "hammered", at(x, y, 0), 32, lo=12)
    bind(to("ArmTurn", "armturn"), texel=1.2)
    for s in (-1, 1):
        cutout([(-.020, .5490), (.020, .5490), (.019, .580), (.012, .598), (-.012, .598), (-.019, .580)], .0034, "black", M.Translation((0, y, 0)) @ flank(x + s * .0190), .0007)
    bind(to("ArmUpper", "arm0"), texel=1.2)
    motor(M.Translation(SHOULDER) @ AX, .0190, .0320, "hammered")
    X, L = beam(SHOULDER, ELBOW, 0, 0)
    tilt = lambda s: X @ M.Translation((0, 0, s))
    for s in (-1, 1):                                               # two perforated strips, as from a big mechano
        cutout(slab((.012, 0), (L, 0), .0125, .0125), .0030, "zinc", tilt(s * .0125 + (.001 if s > 0 else 0)), .0006)
        for k in range(1, 10):
            lathe([(0, 0), (.0038, 0), (.0038, .0006), (0, .0006)], "tar", tilt(0) @ at(L * k / 10.2 + .012, 0, s * .0143 + (.001 if s > 0 else -.0006)), 12, lo=False)
    for t in (.30, .62):
        lathe([(0, -.0185), (.0055, -.0185), (.0055, .0185), (0, .0185)], "steel", X @ at(L * t, 0, 0), 12, lo=6)
        bolts([(V((L * t, 0, s * .0165)), M()) for s in (-1, 1)], "steel", X, .0070, .005)
    kit.piston(X @ V((L * .14, .024, 0)), X @ V((L * .86, .022, 0)), .0100)
    for t, o in ((.14, .024), (.86, .022)):
        cutout(slab((L * t, 0), (L * t, o), .0080, .0070), .0200, "black", X, .0008)
    wire([[X @ V(p) for p in ((.020, -.016, .012), (L * .3, -.024, .014), (L * .7, -.022, .013), (L * .95, -.020, .010))]], "cable", .0036)
    motor(M.Translation(ELBOW) @ AX, .0230, .0340, "black")

    bind(to("ArmLower", "arm1"), texel=1.2)
    X, L = beam(ELBOW, WRIST, 0, 0)
    for s in (-1, 1):
        cutout(slab((0, 0), (.062, 0), .0160, .0115), .0034, "arm", X @ at(0, 0, s * .0200), .0007)
        bolts([(V((.046, 0, s * .0230)), M())], "steel", X, .0055, .004)
    lathe([(0, -.0235), (.0080, -.0235), (.0080, .0235), (0, .0235)], "steel", X, 14, lo=7)
    box((.030, .018, .037), "arm", X @ at(.046, 0, 0), .003)
    pipe(X @ V((.040, 0, 0)), X @ V((L - .022, 0, 0)), .0105, "chrome", 26)
    lathe([(.0106, 0), (.0135, .001), (.0135, .012), (.0106, .013)], "steel", X @ at(.066, 0, 0) @ AX, 20, lo=9)
    # the drill's cord wound round it like a telephone's
    spring(X @ at(0, 0, 0) @ AX, .0150, .092, .186, 11, .0034, "cable")
    wire([[X @ V(p) for p in ((.024, .022, .004), (.050, .022, .006), (.074, .018, .004), (.092, .008, .012))]], "cable", .0036)
    motor(M.Translation(WRIST) @ AX, .0205, .0320, "hammered")
    box((.026, .022, .026), "black", X @ at(L - .026, 0, 0), .003)

    bind(to("Driver", "driver"), texel=1.5)
    D = frm(BIT_AT, BIT_AT + BIT_WAY, (0, 0, -1))                   # its z along the bit, its -y down
    for s in (-1, 1):                                               # what it hangs by: a pipe clamp round its barrel
        cutout([(-.013, -.018), (.013, -.018), (.016, .036), (.011, .056), (0, .0615), (-.011, .056), (-.016, .036)][::1], .0034, "black", D @ M(((0, 0, 1, s * .0200), (0, 1, 0, 0), (-1, 0, 0, 0), (0, 0, 0, 1))), .0007)
    lathe([(0, -.0235), (.0065, -.0235), (.0065, .0235), (0, .0235)], "steel", M.Translation(WRIST) @ AX, 14, lo=7)
    for z in (-.012, .012):
        lathe([(.0330, z - .005), (.0362, z - .005), (.0362, z + .005), (.0330, z + .005)], "zinc", D, 36, lo=16)
    # its cast body in two halves, the gearbox, the vents of the motor
    lathe([(0, -.068), (.0180, -.068), (.0270, -.062), (.0320, -.050), (.0335, -.030), (.0340, .030), (.0330, .058), (.0300, .068), (.0290, .076), (.0275, .098), (.0220, .108), (.0195, .112), (.0195, .122), (0, .122)],
          "hammered", D @ M.Diagonal((.94, 1.04, 1, 1)), 56, lo=20)
    wire([[D @ V((0, y, z)) for y, z in ((.0350, -.050), (.0356, .0), (.0345, .056), (.0288, .080), (.0282, .098), (.0205, .112))]], "tar", .0010, lo=False)
    for s in (-1, 1):
        for a in (-.5, -.2, .1, .4):
            box((.004, .0036, .020), "void", D @ M.Rotation(a + (0 if s > 0 else pi), 4, "Z") @ at(.0304, 0, -.036), .001, lo=False)
        for a in (-.45, .0, .45):
            box((.004, .0036, .012), "void", D @ M.Rotation(a + (0 if s > 0 else pi), 4, "Z") @ at(.0304, 0, .048), .001, lo=False)
        bolts([(V((s * .0262, y, z)), M.Rotation(s * pi / 2, 4, "Y")) for y, z in ((-.012, .080), (.012, .080))], "steel", D, .0036, .004)
    box((.0020, .022, .032), "alu", D @ at(.0322, 0, .008), .0006)                               # its maker's plate, worn blank
    # a bakelite grip, the trigger, the cord's boot
    H = D @ at(0, -.026, -.030) @ M.Rotation(radians(90 + 12), 4, "X")
    rows = ((0, .0155, .0235), (.018, .0145, .0200), (.050, .0160, .0215), (.082, .0170, .0230), (.096, .0165, .0225), (.103, .0110, .0150), (.1045, .0010, .0010))

    def grip(u, v):
        w, dd = kit.prof(rows, .1045 * v)
        a = 2 * pi * u
        c, s_ = cos(a), sin(a)
        q = (abs(c) ** 2.8 + abs(s_) ** 2.8) ** (-1 / 2.8)
        return V((w * c * q, dd * s_ * q, .1045 * v))
    plate(grip, 48, 44, .002, "bakelite", H, dn=.0002, bevel=0, grid=(12, [0, .2, .5, .8, .93, .985, 1]), rim=False)
    for k in range(7):
        for s in (-1, 1):
            box((.0030, .024, .0018), "void", H @ at(s * (kit.prof(rows, .030 + .0075 * k)[0] - .0011), 0, .030 + .0075 * k), .0005, lo=False)
    front = 1 if (H.to_3x3() @ V((0, 1, 0))).dot(BIT_WAY) > 0 else -1
    box((.011, .014, .030), "black", H @ at(0, front * .0220, .020), .004, 3)
    e = H @ V((0, 0, .102))
    lathe([(0, 0), (.0085, 0), (.0070, .010), (.0055, .024), (0, .024)], "rubber", H @ at(0, 0, .100), 18, lo=8)
    f = H @ V((0, 0, .122))
    wire([[e, f, f + V((0, .022, -.022)), f + V((.006, .070, .000)), f + V((.012, .078, .070)), WRIST + V((.024, .062, -.020)), WRIST + V((.022, .020, .006))]], "cable", .0038)
    # tape round it, where its halves come apart
    strip(D @ at(0, 0, .021), .0324, .0358, .017, "bluetape", False)

    bind(to("DriverBit", "bit"), texel=1.5)
    lathe([(0, .123), (.0150, .123), (.0195, .126), (.0195, .147), (.0185, .149), (.0195, .151), (.0195, .164), (.0110, .178), (0, .178)], "tool", D, 40, lo=16)
    for k in range(3):
        a = 2 * pi * k / 3
        lathe([(0, 0), (.0032, 0), (.0032, .001), (0, .001)], "tar", D @ M.Rotation(a, 4, "Z") @ at(.0190, 0, .1555) @ AX, 12, lo=False)
        box((.0055, .0045, .016), "steel", D @ M.Rotation(a + .5, 4, "Z") @ at(.0062, 0, .182), .001)
    for k in range(20):
        box((.0016, .0020, .017), "void", D @ M.Rotation(2 * pi * k / 20, 4, "Z") @ at(.0194, 0, .1365), .0004, lo=False)
    lathe([(0, .176), (.0050, .176), (.0050, .216), (.0036, .220), (.0036, .240), (0, .240)], "steel", D, 6, .0004, lo=6)
    cutout([(.236, -.0036), (.248, -.0062), (.262, -.0058), (.262, .0058), (.248, .0062), (.236, .0036)], .0030, "chrome", D @ M.Rotation(-pi / 2, 4, "Y") , .0004)


def build():
    kit.PARTS.clear()
    materials()
    group("Repairman")
    case()
    lid()
    frame_and_works()
    inside_of_it()
    contents()
    lamp()
    arm()
    for k in range(4):
        leg(k)


# --------------------------------------------------------------------------- its motions, tried

# The same numbers as ToolboxLife's (Assets/_Game/Scripts/Core/Enemies/ToolboxLife.cs): change them there and here.
# the lamp: how far its foot is turned (to its left: over 0), how far out and up from the foot its head is; where the shade looks: to its left, down
LAMP = {"rest": (0, .247, .546, 0, 28), "ahead": (-14, .330, .500, 0, 14), "stretch": (-45, .448, .378, -4, 16), "low": (-53, .511, .150, -6, 52), "back": (62, .190, .560, 140, 20),
        "right": (-88, .175, .520, -70, 12), "left": (4, .366, .518, 60, 14), "tools": (-6, .250, .440, 0, 66), "high": (-22, .240, .625, 0, -4), "off": (-62, .560, -.170, -10, 62)}
# the arm: where its wrist is, ahead of its shoulder and over it; how far down the drill points
ARM = {"rest": (.070, .320, 9), "fidget": (.150, .290, 17), "fidget2": (.050, .335, -4), "start": (.020, .365, -16), "work": (.415, -.265, 80), "off": (.190, .250, 20)}
# the ways it takes to its work and down, bent by these (a Bezier's inner points): the drill keeps off its own arm and the box
ARM_OUT, ARM_DOWN = ((.260, .330, 0), (.560, .100, 30)), ((.210, .330, 5),)
LID_SHUT, LID_FLAP = 96, 14
SINK, SPREAD = .18, .15


def two_bones(r, h, a, b):
    """How far from upright the two links of an arm lean for its end to be r out and h up: the elbow over and behind."""
    d = min(max(math.hypot(r, h), abs(a - b) + .01), a + b - .005)
    way = math.atan2(r, h)
    first = way - math.acos((a * a + d * d - b * b) / (2 * a * d))
    end = V((d * sin(way), d * cos(way)))
    mid = V((a * sin(first), a * cos(first)))
    return first, math.atan2(end.x - mid.x, end.y - mid.y)


def lamp_pose(turn, r, h, left, down):
    """What each part of the lamp is moved by."""
    d = V((LAMP_HEAD.x - LAMP_FOOT.x, LAMP_HEAD.y - LAMP_FOOT.y, 0))
    out = d.length
    d.normalize()
    axle = V((0, 0, 1)).cross(d)
    flat = lambda p, q: ((q - p).dot(d), (q - p).z)
    a0, b0 = (math.atan2(*flat(p, q)) for p, q in ((LAMP_FOOT, LAMP_ELBOW), (LAMP_ELBOW, LAMP_HEAD)))
    a1, b1 = two_bones(r, h, (LAMP_ELBOW - LAMP_FOOT).length, (LAMP_HEAD - LAMP_ELBOW).length)
    about = lambda p, a, ax: M.Translation(p) @ M.Rotation(a, 4, ax) @ M.Translation(-p)
    T = about(LAMP_FOOT, radians(turn), "Z")
    A = T @ about(LAMP_FOOT, a1 - a0, axle)
    B = A @ about(LAMP_ELBOW, (b1 - b0) - (a1 - a0), axle)
    G = M.Rotation(radians(left), 4, "Z") @ M.Rotation(radians(down - 28), 4, "X")
    H = M.Translation(B @ LAMP_HEAD) @ G @ M.Translation(-LAMP_HEAD)
    return {"LampTurn": T, "LampLower": A, "LampUpper": B, "Lamp": H, "Eye": H}


def arm_pose(r, h, down):
    flat = lambda p, q: (p.y - q.y, q.z - p.z)
    a0, b0 = (math.atan2(*flat(p, q)) for p, q in ((SHOULDER, ELBOW), (ELBOW, WRIST)))
    a1, b1 = two_bones(r, h, math.hypot(*flat(SHOULDER, ELBOW)), math.hypot(*flat(ELBOW, WRIST)))
    about = lambda p, a: M.Translation(p) @ M.Rotation(a, 4, "X") @ M.Translation(-p)
    A = about(SHOULDER, a1 - a0)
    B = A @ about(ELBOW, (b1 - b0) - (a1 - a0))
    D = M.Translation(B @ WRIST) @ M.Rotation(radians(down - 9), 4, "X") @ M.Translation(-WRIST)
    return {"ArmUpper": A, "ArmLower": B, "Driver": D, "DriverBit": D}


def arm_way(inner, end, t):
    """The arm between its rest and the pose `end`, a share t of its way along a Bezier curve."""
    ps = [V(ARM["rest"]), *map(V, inner), V(ARM[end])]
    while len(ps) > 1:
        ps = [a.lerp(b, t) for a, b in zip(ps, ps[1:])]
    return arm_pose(*ps[0])


def leg_pose(k, step, body=M()):
    """A leg whose foot stands `step` off its place while the body is moved by `body` (all in the body's own space)."""
    hip, knee, foot = joints(k)
    at_ = body.inverted() @ (foot + V(step))
    u, l = (knee - hip).length, (foot - knee).length
    d = at_ - hip
    n = min(max(d.length, l - u + .001), l + u - .001)
    z = d.normalized()
    c = (u * u + n * n - l * l) / (2 * u * n)
    x = knee - hip
    x = (x - z * x.dot(z)).normalized()
    bent = hip + (z * c + x * math.sqrt(max(0, 1 - c * c))) * u
    A = (knee - hip).rotation_difference(bent - hip).to_matrix().to_4x4()
    T = M.Translation(hip) @ A @ M.Translation(-hip)
    B = (A.to_3x3() @ (foot - knee)).rotation_difference(at_ - bent).to_matrix().to_4x4()
    return {f"AccentLeg{k}Upper": T, f"AccentLeg{k}Lower": M.Translation(bent) @ B @ A @ M.Translation(-knee)}


def meeting(c, a, X, b, Y, room):
    """Where two neighbours go into each other farther than `room` from their common joint: a place on b as it stands at rest, once for each such pair of faces."""
    from mathutils.geometry import intersect_ray_tri
    P, Q = ([((Z or M()) @ v) for v in c.shape[n][0]] for n, Z in ((a, X), (b, Y)))
    fa, fb = c.shape[a][1], c.shape[b][1]
    back = (Y or M()).inverted()
    out = []
    for i, j in c.tree(a, X).overlap(c.tree(b, Y)):
        spots = []
        for one, two in (([P[k] for k in fa[i]], [Q[k] for k in fb[j]]), ([Q[k] for k in fb[j]], [P[k] for k in fa[i]])):
            for u, v in zip(one, one[1:] + one[:1]):
                for k in range(1, len(two) - 1):
                    hit = intersect_ray_tri(two[0], two[k], two[k + 1], v - u, u, True)
                    if hit and 0 <= (hit - u).dot(v - u) <= (v - u).length_squared:
                        spots.append(back @ hit)
        out += [q for q in spots if not room(q)][:1]
    return out


def check(c):
    """The lamp in every place it looks from and on the way between them, the lid, the arm at its work, the legs in their steps."""
    LAMPS, ARMS = ("LampTurn", "LampLower", "LampUpper", "Lamp"), ("ArmUpper", "ArmLower", "Driver", "DriverBit")
    LEGS = [f"AccentLeg{k}{h}" for k in range(4) for h in ("Upper", "Lower")]
    next_to = {frozenset(p) for p in (("LampTurn", "LampLower"), ("LampTurn", "Body"), ("LampLower", "LampUpper"), ("LampUpper", "Lamp"), ("ArmTurn", "ArmUpper"), ("ArmUpper", "ArmLower"),
                                      ("ArmLower", "Driver"), ("Driver", "DriverBit"), ("Lid", "Body"), *((f"AccentLeg{k}Upper", f"AccentLeg{k}Lower") for k in range(4)), *(("Body", f"AccentLeg{k}Upper") for k in range(4)))}
    joints_ = [(LAMP_FOOT, .034), (LAMP_ELBOW, .055), (LAMP_HEAD, .056), (SHOULDER, .040), (ELBOW, .058), (WRIST, .070), *((p, .085) for k in range(4) for p in joints(k)[:2])]          # (folded, the cheeks of one link go between those of the other)
    joint = lambda q: any((q - p).length < r for p, r in joints_) or abs(q.y - LID_AT.y) < .030 and abs(q.z - LID_AT.z) < .030

    def one(what, a, X, b, Y):
        if frozenset((a, b)) not in next_to:
            c.cut(what, a, X, {b: Y})
        elif at := meeting(c, a, X, b, Y, joint):
            c.found[(what, a, b)] = at

    def tried(what, moved, others):
        """The moved parts against the others and against each other (neighbours but at their joint)."""
        names = list(moved)
        for i, n in enumerate(names):
            for b in names[i + 1:]:
                one(what, n, moved[n], b, moved[b])
            for b in others:
                if b not in moved:
                    one(what, n, moved[n], b, None)
    lit = lambda p: {n: X for n, X in lamp_pose(*p).items() if n != "Eye"}
    calm = [n for n in LAMP if n != "off"]
    for i, a in enumerate(calm):
        tried("looks " + a, lit(LAMP[a]), ["Body", "Lid", "ArmTurn", *ARMS, *LEGS])
        for b in calm[i + 1:]:
            if {a, b} == {"low", "back"}:                           # (through the drill: it goes by its rest)
                continue
            for t in (.25, .5, .75):
                tried(f"looks {a}-{b}", lit([x + (y - x) * t for x, y in zip(LAMP[a], LAMP[b])]), ["Body", "Lid", "ArmTurn", *ARMS, *LEGS])
    for a in range(0, LID_SHUT + 1, 8):
        for n in ("rest", "high"):
            tried(f"lid {a}", {"Lid": c.about(LID_AT, a, "X"), **lit(LAMP[n])}, ["Body", *ARMS])
        tried(f"lid {a}", {"Lid": c.about(LID_AT, a, "X")}, [*LEGS])
        tried(f"lid {a}", {"Lid": c.about(LID_AT, a, "X"), **arm_pose(*ARM["start"])}, ["Body"])
    for n in calm:                                                  # its small doings, whatever it looks at
        tried(f"flaps, looks {n}", {"Lid": c.about(LID_AT, LID_FLAP, "X"), **lit(LAMP[n])}, [])
        for a in ("fidget", "fidget2"):
            for t in (.5, 1):
                tried(f"arm {a}, looks {n}", {**arm_pose(*(x + (y - x) * t for x, y in zip(ARM["rest"], ARM[a]))), **lit(LAMP[n])}, ["Body", "Lid"])
    for a in ("fidget", "fidget2", "start"):
        tried("arm " + a, arm_pose(*ARM[a]), ["Body", "Lid", *LEGS])
    climbs = lambda e: {n: X for k in range(4) for n, X in leg_pose(k, (0, .09 * e * (1 if k in (0, 3) else -1), 0)).items()}
    for k in range(11):
        t = k / 10
        moved = arm_way(ARM_OUT, "work", t)
        for e in (-1, 1):
            tried(f"works {t:.1f}", {**moved, **climbs(e)}, ["Body", "Lid"])
        tried(f"works {t:.1f}", moved, [f"AccentLeg{k}{h}" for k in range(4) for h in ("Upper", "Lower")])
        tried(f"works {t:.1f}", {**moved, **lit(LAMP["low"])}, ["Body"])
    for k in range(6):
        t = k / 5
        mix = lambda A, B: [x + (y - x) * t for x, y in zip(A, B)]
        legs = {}
        for q in range(4):
            f = joints(q)[2]
            legs |= leg_pose(q, V((f.x, f.y, 0)).normalized() * SPREAD * t, M.Translation((0, 0, -SINK * t)))
        tried(f"off {t:.1f}", {**legs, **lit(mix(LAMP["rest"], LAMP["off"])), **arm_way(ARM_DOWN, "off", t), "Lid": c.about(LID_AT, LID_SHUT * t, "X")}, ["Body"])
    low = min((X @ v).z for n, X in lit(LAMP["off"]).items() for v in c.shape[n][0])
    print(f"OFF: the lamp comes down to {low - SINK:.3f} m over the floor; the least reach of a leg {min((joints(k)[2] - joints(k)[1]).length - (joints(k)[1] - joints(k)[0]).length for k in range(4)):.3f}")
    # on the flat, and tilted on the stairs
    for tip in (-32, 0, 32):
        body = M.Translation((0, 0, .06 if tip else 0)) @ c.about((0, 0, .48), tip, "X")
        for y in (-.13, 0, .13):
            for lift in (0, .066):
                for g in (0, 1):
                    legs = {}
                    for k in range(4):
                        mine = (k in (0, 3)) == (g == 0)
                        f = joints(k)[2]
                        ground = f.y * math.tan(radians(-tip)) if tip else 0
                        legs |= leg_pose(k, (0, y if mine else -y, (lift if mine else 0) - ground), body)
                    tried(f"steps {tip}", legs, ["Body", "Lid", *LAMPS, "ArmTurn", *ARMS])
