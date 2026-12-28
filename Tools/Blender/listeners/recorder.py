"""The listener: a Soviet valve tape recorder on a surveyor's tripod, over it a boom with a heavy studio microphone. Front is -y,
its left +x, metres; z = 0 is the floor.

Modelled with its legs straight down and together, as TripodGait wants it: the crown (CROWN) over the origin, a leg's hinge HINGE out
from the axis, its knee THIGH down it (TripodGait.Thigh), its foot LEG down it (below the floor of the file). A leg bends at the knee, the shin (Leg0Rod)
folds between the two rails of the thigh (Leg0), and its shoe (Leg0Shoe) draws out of the shin by OUT (TripodGait.ShoeOut).
The boom's joint (JOINT) is over the crown.
What the game turns: Leg0..2 about hinge(k), the Crown with them about
the upright axis (the head over it looks where it likes); Holder about that axis; Boom about JOINT along x, BACK degrees up from how it
is modelled and DOWN degrees down, with the Holder turned anywhere; ReelA and ReelB about REELS along SPINDLE. Everything on the head stays under what the boom sweeps, and over the legs.
SPREAD: for pictures it stands on bent knees (the legs turned about their hinges, the rest lowered)."""
import math
import random
from math import cos, pi, radians, sin

import bpy
from mathutils import Matrix as M, Vector as V, noise as N

from guards import kit
from guards.kit import AX, AY, MT, at, bind, bolts, box, flat, frm, group, hose, lathe, mat, motor, nd, pipe, principled, wire
from nurses.stuff import bar, bump, enamel, plate, prof, to
from workers.truck import _round, frame, inside, loop, thin

NAME = "Listener"
LEG, THIGH, HINGE = 1.28, .62, .05
CROWN, JOINT = V((0, 0, 1.0)), V((0, 0, 1.42))
BACK, DOWN = 35, 75                             # how far the boom pitches (TripodGait.StrikeBack, StrikeDown)
REST = 45                                       # how steeply it stands as modelled, degrees over the level
REACH = .510                                     # the microphone's middle from the joint
SPREAD = True
SIZE = 1
OUT = .42                                       # how far its shoe draws out: LEG .. LEG + OUT straight

# the recorder: x across, y into it, z up its panel; it leans back a little and hangs askew
REC = at(0, -.165, 1.116, rx=radians(-5), ry=radians(2))
W, TOP, SILL, CHIN = .202, .134, -.066, -.139   # half its width; its top, its bottom, the bottom of its chin before the legs
DEEP, SHALLOW = .234, .034                      # how deep the case is, and its chin
REEL_R = .095
SPOOLS = [REC @ at(s * .105, 0, .049) @ AY for s in (-1, 1)]
REELS = [X.to_translation() for X in SPOOLS]
SPINDLE = (REC.to_3x3() @ V((0, -1, 0))).normalized()
BOOM = M.Translation(JOINT) @ M.Rotation(-radians(REST), 4, "X")       # its -y runs out along the boom
R = random.Random(23)
HEAD = to("Column", "column")
DARK = .5


def hinge(k):
    return CROWN + M.Rotation(2 * pi * k / 3, 3, "Z") @ V((0, -HINGE, 0))


# --------------------------------------------------------------------------- materials

def hammered(m, scale=230, strength=.35):
    """The dimples of hammer-finish paint over a material's own bumps."""
    t = m.node_tree
    b = principled(m)
    cells, bp = nd(t, "TexVoronoi", feature="SMOOTH_F1"), nd(t, "Bump")
    cells.inputs["Scale"].default_value = scale
    bp.inputs["Strength"].default_value, bp.inputs["Distance"].default_value = strength, .0012
    t.links.new(nd(t, "TexCoord").outputs["Object"], cells.inputs["Vector"])
    t.links.new(cells.outputs["Distance"], bp.inputs["Height"])
    t.links.new(b.inputs["Normal"].links[0].from_socket, bp.inputs["Normal"])
    t.links.new(bp.outputs[0], b.inputs["Normal"])


def grain(m, along, dark):
    """Wood's grain, long the way `along` is small: darker streaks in the colour, and pores one can feel."""
    t = m.node_tree
    b = principled(m)
    mp, n, k, mx, bp = nd(t, "Mapping"), nd(t, "TexNoise"), nd(t, "MapRange"), nd(t, "Mix", data_type="RGBA", blend_type="MULTIPLY"), nd(t, "Bump")
    mp.inputs["Scale"].default_value = along
    n.inputs["Scale"].default_value, n.inputs["Detail"].default_value, n.inputs["Roughness"].default_value = 1, 6, .62
    for i, v in enumerate((.42, .66, 0, dark)):
        k.inputs[i + 1].default_value = v
    mx.inputs[7].default_value = (.30, .22, .17, 1)
    bp.inputs["Strength"].default_value, bp.inputs["Distance"].default_value, bp.invert = .25, .0008, True
    link = t.links.new
    link(nd(t, "TexCoord").outputs["Object"], mp.inputs[0])
    link(mp.outputs[0], n.inputs[0])
    link(n.outputs[0], k.inputs[0])
    link(k.outputs[0], mx.inputs[0])
    link(b.inputs["Base Color"].links[0].from_socket, mx.inputs[6])
    link(mx.outputs[2], b.inputs["Base Color"])
    link(k.outputs[0], bp.inputs["Height"])
    link(b.inputs["Normal"].links[0].from_socket, bp.inputs["Normal"])
    link(bp.outputs[0], b.inputs["Normal"])


def materials():
    kit.materials()
    MT["panel"] = enamel("panel", (.215, .262, .222), chips=.610, scale=1.7, dirt=1.25, rough=.33, seed=4)
    hammered(MT["panel"])
    own = dict(
        veneer=dict(base=(.120, .046, .022), rough=.60, under=(.27, .17, .09), bare=0, edge=.95, dirt=1.3, second=(.066, .027, .016), cover=.415, scale=1.4, bump=.25),
        ply=dict(base=(.23, .145, .072), rough=.62, under=(.34, .25, .15), bare=0, edge=.8, dirt=1.3, second=(.11, .065, .035), cover=.44, bump=.35),
        ash=dict(base=(.360, .205, .088), rough=.48, under=(.40, .29, .17), bare=0, edge=.8, dirt=1.5, second=(.205, .108, .046), cover=.425, scale=1.6, bump=.4),
        rodred=dict(base=(.235, .030, .020), rough=.45, under=(.33, .23, .13), bare=0, edge=.8, dirt=1.2, second=(.12, .020, .015), cover=.44, scale=1.5, bump=.3),
        rodwhite=dict(base=(.43, .40, .33), rough=.45, under=(.33, .23, .13), bare=0, edge=.8, dirt=1.3, second=(.27, .22, .15), cover=.455, scale=1.5, bump=.3),
        chrome=dict(base=(.46, .455, .44), rough=.22, metal=.97, under=(.30, .27, .24), edge=.5, dirt=.9, rust=.24, bump=.10),
        gauze2=dict(base=(.36, .355, .34), rough=.34, metal=.95, under=(.50, .49, .47), edge=.4, dirt=1.0, rust=.10, bump=.05),
        cast=dict(base=(.070, .072, .072), rough=.52, metal=.55, under=(.34, .33, .31), edge=1.0, dirt=1.3, second=(.045, .040, .036), cover=.45, rust=.50, bump=.5),
        alu=dict(base=(.37, .37, .355), rough=.41, metal=.92, under=(.58, .57, .55), edge=.7, dirt=1.3, second=(.25, .24, .215), cover=.45, scale=1.6, bump=.18),
        spool=dict(base=(.47, .45, .385), rough=.26, under=(.62, .60, .54), bare=0, edge=.5, dirt=1.3, second=(.36, .30, .20), cover=.465, scale=1.5, bump=.12),
        oxide=dict(base=(.058, .027, .015), rough=.30, under=(.10, .055, .035), bare=0, edge=.2, dirt=.5, bump=.05),
        bakelite=dict(base=(.030, .017, .013), rough=.27, under=(.11, .07, .05), bare=0, edge=.6, dirt=.9, bump=.12),
        ivory=dict(base=(.42, .37, .26), rough=.36, under=(.30, .25, .16), bare=0, edge=.5, dirt=1.1, bump=.1),
        brass=dict(base=(.33, .205, .075), rough=.36, metal=.92, under=(.55, .40, .19), edge=.8, dirt=1.2, rust=.06),
        copper=dict(base=(.30, .105, .045), rough=.38, metal=.85, under=(.5, .25, .12), edge=.4, dirt=1.0),
        braid=dict(base=(.120, .072, .038), rough=.95, under=(.17, .13, .09), bare=0, edge=.3, dirt=1.0, second=(.055, .036, .024), cover=.47, scale=3, bump=.7, weave=True),
        canvas=dict(base=(.135, .125, .080), rough=.95, under=(.16, .14, .10), bare=0, edge=.4, dirt=1.3, second=(.080, .070, .045), cover=.46, bump=.7, weave=True),
        lead=dict(base=(.105, .107, .110), rough=.60, metal=.5, under=(.30, .30, .30), edge=.8, dirt=1.2, bump=.6))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    grain(MT["veneer"], (75, 2.2, 75), .62)
    grain(MT["ply"], (60, 2.5, 60), .35)
    grain(MT["ash"], (110, 110, 2.4), .85)
    MT["dial"] = flat("dial", (.50, .46, .36), .4)
    MT["valve"] = flat("valve", (.055, .060, .058), .06)
    MT["silver"] = flat("silver", (.30, .30, .31), .12, .9)
    lit = flat("lit", (.30, .16, .01), .1)
    b = principled(lit)
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (1, .36, .012, 1), 1.1
    MT["lit"] = lit


# --------------------------------------------------------------------------- shapes of its own

def stick(X, rows, m, n=5.0, grid=(8, 3), bow=(0, 0), dn=.0005):
    """A planed bar along the local z: rows (z, half width, half depth), its arrises rounded; bow: how far its middle is out."""
    z0, z1 = rows[0][0], rows[-1][0]

    def f(u, v, full=1.0):
        z = z0 + (z1 - z0) * v
        a, b = (q * full for q in prof(rows, z))
        c, s = cos(2 * pi * (u + .0625)), sin(2 * pi * (u + .0625))
        k = (abs(c) ** n + abs(s) ** n) ** (-1 / n)
        return V((c * k * a + bow[0] * sin(pi * v), s * k * b + bow[1] * sin(pi * v), z))
    part = plate(f, 48, 60, .002, m, X, None, dn, 0, grid=grid, rim=False, reach=.004)
    for v in (0, 1):                                                # (its sawn ends)
        plate(lambda u, w: f(u if v else -u, v, .02 + .98 * (1 - w)), 48, 3, .0008, m, X, None, 0, 0, grid=(grid[0], 1), rim=False, reach=.004)
    return part


def ribbon(points, wide, m="oxide", w=.0068, grid=14):
    """A loose piece of tape: through the points, `wide` the way its width lies at its two ends."""
    P = [V(p) for p in points]
    n = len(P) - 1

    def c(t):
        i = min(int(t * n), n - 1)
        return kit.spline(P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, n)], t * n - i)

    def f(u, v):
        d = (c(min(1, v + .01)) - c(max(0, v - .01))).normalized()
        a = V(wide[0]).lerp(V(wide[1]), v)
        return c(v) + (a - d * a.dot(d)).normalized() * w * (u - .5)
    plate(f, 2, 10 * n, .0003, m, None, None, 0, 0, grid=(1, grid), back=1, reach=.0025)


def coat(X, a, b, z0, z1, m, th=.002, n=5.0, grid=16, off=.0005):
    """A band round a bar of the half width a and half depth b."""
    def f(u, v):
        c, s = cos(2 * pi * (u + .0625)), sin(2 * pi * (u + .0625))
        k = (abs(c) ** n + abs(s) ** n) ** (-1 / n)
        return V((c * k * (a + th + off), s * k * (b + th + off), z0 + (z1 - z0) * v))
    return plate(f, 64, 4, th, m, X, None, .0002, .0005, grid=(grid, 1), reach=.004)


def wing(X, m="brass", r=.0055):
    """A wing nut on its screw, along the local z."""
    lathe([(0, 0), (r * 1.35, 0), (r * 1.25, .007), (r * .9, .009), (0, .009)], m, X, 20)
    lathe([(0, .008), (r * .55, .008), (r * .55, .016), (0, .0165)], "steel", X, 14, lo=False)
    for s in (-1, 1):
        plate(lambda u, v: V((s * (r * .8 + .0125 * v), s * -.0014, .001 + .0085 * u * (1 - .15 * v) + .007 * v ** 1.5)), 8, 10, .0028, m, X @ at(0, 0, 0, rz=.0), None, 0, .0010, grid=(1, 2), back=1)


def screws(X, points, m="steel", r=.0042, h=.0022):
    bolts([(V(p), AY) for p in points], m, X, r, h)


# --------------------------------------------------------------------------- the tripod

def crown():
    bind(to("Crown", "crown"))
    X = M.Translation(CROWN)
    # a cast plate, drawn out to its three hinges
    lobes = lambda ring: lambda u, v: (lambda p: V((p.x * (.90 + .13 * (.5 + .5 * cos(3 * (2 * pi * u + pi / 2)))), p.y * (.90 + .13 * (.5 + .5 * cos(3 * (2 * pi * u + pi / 2)))), p.z)))(_round(ring, u, v))
    thin(lobes([(.002, .0130), (.072, .0130), (.0765, .0150), (.0765, .0225), (.0730, .0255), (.036, .0275), (.034, .0300), (.002, .0300)]), 96, 42, .003, "cast", X, grid=(27, [0, 1 / 7, 3 / 7, 5 / 7, 1]), dn=.0008)
    for k in range(3):
        H = X @ M.Rotation(2 * pi * k / 3, 4, "Z") @ at(0, -HINGE, 0)
        for s in (-1, 1):
            def lug(u, v, s=s):
                z = .016 - .0285 * v
                half = .0165 - .0055 * max(0, v - .35) / .65
                return V((s * .0222, s * half * (2 * u - 1) * (1 if v < .8 else math.sqrt(max(.2, 1 - ((v - .8) / .24) ** 2))), z))
            plate(lug, 16, 20, .0072, "cast", H, None, .0004, .0014, grid=(4, [0, .5, .8, 1]), back=1)
        pipe(H @ V((-.0265, 0, 0)), H @ V((.0265, 0, 0)), .0052, "steel", 16)
        lathe([(0, 0), (.0095, 0), (.0095, .0045), (.0070, .0060), (0, .0060)], "steel", H @ at(-.0222, 0, 0) @ AX.inverted(), 6, lo=6)
        wing(H @ at(.0225, 0, 0) @ AX, "brass", .0050)


def leg(k):
    bind(to(f"Leg{k}", f"leg{k}"), texel=1.1)
    X = M.Translation(hinge(k)) @ M.Rotation(2 * pi * k / 3, 4, "Z")                # its -y is away from the axis, its foot at z = -LEG
    K, Y = X @ at(0, 0, -THIGH), X @ at(0, 0, 1.0 - LEG)                            # the knee; the shin's lower end
    # the hinge's eye and the shoulder that takes the two rails
    lathe([(0, -.0135), (.0098, -.0135), (.0110, -.0120), (.0110, .0120), (.0098, .0135), (0, .0135)], "cast", X @ AX, 28)
    stick(X, ((-.062, .0300, .0105), (-.050, .0285, .0108), (-.034, .0160, .0100), (-.018, .0128, .0098), (-.004, .0125, .0090)), "cast", 4, (10, 4))
    for s in (-1, 1):
        coat(X @ at(s * .0230, 0, 0), .0098, .0110, -.082, -.046, "cast", .0018, grid=12)
        bolts([(X @ V((s * .0230, -.0140, -.071)), X.to_3x3().to_4x4() @ AY)], "steel", None, .0046, .003)
        stick(X @ at(s * .0230, 0, 0), ((-.612, .0082, .0100), (-.30, .0092, .0112), (-.05, .0098, .0110)), "ash", bow=(s * .0010, 0), grid=(8, 3))
        coat(X @ at(s * .0230, 0, 0), .0080, .0098, -.612, -.590, "brass", .0014, grid=8)
        # the knee: a cheek on the rail's end, its axle's washer and nut
        lathe([(0, s * .0125), (.0205, s * .0125), (.0215, s * .0135), (.0215, s * .0155), (.0205, s * .0165), (0, s * .0165)][::s], "cast", K @ AX, 28)
        lathe([(0, s * .0310), (.0190, s * .0310), (.0200, s * .0320), (.0200, s * .0350), (.0110, s * .0370), (.0110, s * .0400), (0, s * .0400)][::s], "cast", K @ AX, 28)
        stick(X @ at(s * .0330, 0, 0), ((-.618, .0022, .0125), (-.560, .0022, .0085)), "cast", 5, (2, 3))
        bolts([(X @ V((s * .0350, 0, -.572)), X.to_3x3().to_4x4() @ (AX if s > 0 else M.Rotation(pi, 4, "Z") @ AX))], "steel", None, .0036, .0024)
    rod, shoe = to(f"Leg{k}Rod", f"leg{k}rod"), to(f"Leg{k}Shoe", f"leg{k}shoe")
    # the block that holds the rails apart
    stick(X, ((-.130, .0352, .0132), (-.108, .0352, .0132)), "brass", 7, (8, 1))
    bolts([(X @ V((x, -.0135, -.119)), X.to_3x3().to_4x4() @ AY) for x in (-.007, .007)], "steel", None, .0036, .002)
    # the shin: its eye on the knee's axle, its pole
    bind(rod, texel=1.1)
    lathe([(0, -.0115), (.0165, -.0115), (.0175, -.0105), (.0175, .0105), (.0165, .0115), (0, .0115)], "cast", K @ AX, 28)
    stick(K, ((-.070, .0142, .0118), (-.045, .0128, .0116), (-.012, .0108, .0125)), "cast", 4, (8, 3))
    low = {0: "ash", 1: "ash", 2: "rodwhite"}[k]
    if k == 2:                                                      # (a surveyor's ranging rod: round, red and white)
        for i, (a, b) in enumerate(((-.655, -.770), (-.770, -.880), (-.880, -.990), (-.990, -1.085), (-1.085, -1.165))):
            r = lambda z: .0124 - .0026 * max(0, -.80 - z) / .37
            lathe([(0, b), (r(b), b), (r(a), a), (0, a)], ("rodwhite", "rodred")[(i + 1) % 2], X, 28, bevel=.0002, lo=9)
    else:
        stick(X, ((-1.170, .0092, .0085), (-.90, .0120, .0098), (-.80, .0126, .0102), (-.655, .0126, .0102)), low, grid=(8, 6))
    if k == 0:                                                      # how far it is pulled out: a scale cut into the wood
        for i in range(17):
            z = -.590 - .015 * i
            box((.0110 if i % 5 == 0 else .0060, .0008, .0011), "tar", Y @ at(-.0035 + (.0025 if i % 5 == 0 else 0), -.0099 + .0013 * (i / 16), z), .0002, lo=False)
    bind(to(f"Leg{k}", f"leg{k}"), texel=1.1)
    # the clamp that held it straight: a band round the rails, its ears drawn together by a wing screw
    coat(X @ at(0, 0, .055), .0325, .0122, -.546, -.516, "steel", .0022, 8, 16)
    C = X @ at(0, -.0142, -.476)
    box((.020, .010, .022), "cast", C @ at(0, -.004, 0), .002)
    wing(C @ at(0, -.009, 0) @ AY, "brass" if k != 1 else "steel", .0062)
    bind(shoe, texel=1.1)
    pipe(Y @ V((0, 0, -.900)), Y @ V((0, 0, -.440)), .0060, "chrome", 16)            # (its rod, inside the shin till it is drawn out)
    # the shoe: rolled sheet with its seam, a step to tread it in by, the spike
    lathe([(.0085, -.850), (.0140, -.850), (.0146, -.854), (.0142, -.880), (.0120, -.925), (.0100, -.945), (0, -.945)], "steel", Y, 28, lo=9)
    lathe([(0, -1.0), (.0010, -.998), (.0052, -.962), (.0074, -.944), (.0092, -.942), (.0092, -.934), (0, -.934)], "chrome", Y, 20, lo=7)
    bolts([(Y @ V((0, -.0145, z)), Y.to_3x3().to_4x4() @ AY) for z in (-.862, -.884)], "rusty", None, .0036, .003)
    T = Y @ at(0, -.012, -.914)
    plate(lambda u, v: V(((.0115 - .003 * v) * (2 * u - 1), -.030 * v, .0040 + .0030 * v)), 10, 12, .0042, "steel", T, None, .0003, .001, grid=(2, 2), back=1)
    pipe(T @ V((0, -.020, .001)), T @ V((0, .003, -.016)), .0030, "steel", 10)
    bind(rod, texel=1.1)
    if k == 1:                                                      # it broke once: a splint of round bar, bound on with wire and tape
        pipe(Y @ V((.0165, -.004, -.835)), Y @ V((.0165, -.004, -.600)), .0046, "rusty", 14)
        for z0, z1, m in ((-.655, -.620, "steel"), (-.815, -.775, "steel")):
            n = int((z1 - z0) / .0031)
            part = wire([[Y @ V((.0035 + .0185 * cos(t), .0125 * sin(t) - .001, z0 + (z1 - z0) * i / (n * 12))) for i in range(n * 12 + 1) for t in (2 * pi * i / 12,)]], m, .0014, 3, lo=False)
            kit.sleeve(part, Y @ at(.0035, -.001, 0), [(z0 - .01, .0175, .0115, 0, 0), (z1 + .01, .0175, .0115, 0, 0)], z0 - .002, z1 + .002, .0014, 10)
        for i, z in enumerate((-.726, -.716, -.707)):
            coat(Y @ at(.0045, -.001, z, ry=.07 * (i - 1)), .0172, .0118, -.011, .011, "tar", .0012, 2.6, 10, .0004 * i)
    bind(to(f"Leg{k}", f"leg{k}"), texel=1.1)
    if k == 2:                                                      # the strap that held it folded
        X = X @ at(0, 0, .13)
        coat(X @ at(0, 0, -.487, ry=.05), .0335, .0125, -.013, .013, "canvas", .0026, 7, 16)
        loop([X @ at(0, -.0175, -.487, ry=.05) @ V((x, 0, z)) for x, z in frame((.004, 0), (.012, .017), .004)], "brass", .0021)
        ribbon([X @ V(p) for p in ((.004, -.0172, -.487), (.020, -.0205, -.486), (.036, -.0190, -.496), (.044, -.014, -.530), (.043, -.011, -.572), (.047, -.012, -.605))],
               (X.to_3x3() @ V((0, 0, 1)), X.to_3x3() @ V((.95, .1, 0))), "canvas", .021, 10)


# --------------------------------------------------------------------------- the case

def outline(y, z):
    """The case from its side: deep above, a shallow chin hanging before the legs."""
    return min(inside(y, z, (DEEP / 2, (TOP + SILL) / 2), (DEEP / 2, (TOP - SILL) / 2), .010), inside(y, z, (SHALLOW / 2, (TOP + CHIN) / 2), (SHALLOW / 2, (TOP - CHIN) / 2), .008))


def case():
    bind(HEAD)
    tall, mid = TOP - CHIN, (TOP + CHIN) / 2
    for s in (-1, 1):
        f = lambda u, v: V((s * (W - .001 + .0015 * sin(3 * v) * sin(2.5 * u)), DEEP * (u if s > 0 else 1 - u), CHIN + tall * v))
        plate(f, 44, 52, .011, "veneer", REC, lambda u, v: -outline(DEEP * (u if s > 0 else 1 - u), CHIN + tall * v), .0004, .0016, tris=60, back=.6)
    for z, y, d, m in ((TOP - .0055, DEEP / 2, DEEP, "veneer"), (SILL + .0055, (DEEP + SHALLOW) / 2, DEEP - SHALLOW, "ply")):
        box((2 * W - .022, d - .002, .011), m, REC @ at(0, y, z), .0014)
    box((2 * W - .022, .009, SILL - CHIN), "ply", REC @ at(0, SHALLOW - .005, (SILL + CHIN) / 2), .0014)
    box((2 * W - .022, SHALLOW - .002, .009), "veneer", REC @ at(0, SHALLOW / 2, CHIN + .0045), .0014)
    # the panel: pressed steel, let into the case, with a bright strip round it
    plate(lambda u, v: V(((W - .003) * (2 * u - 1), -.0030 - .0008 * bump((v - .1) * 3, 1), mid + (tall / 2 - .003) * (2 * v - 1))), 120, 84, .003, "panel", REC,
          lambda u, v: -inside((W - .003) * (2 * u - 1), (tall / 2 - .003) * (2 * v - 1), (0, 0), (W - .0035, tall / 2 - .0035), .012), .0004, .0008, tris=90)
    loop([REC @ V((x, -.0012, z)) for x, z in frame((0, mid), (W - .002, tall / 2 - .002), .013)], "chrome", .0032)
    screws(REC, [(s * (W - .014), -.0040, z) for s in (-1, 1) for z in (TOP - .014, CHIN + .015)][:3] + [(0, -.0040, CHIN + .011)], "steel", .0046, .0026)
    # pressed corners of tin, nailed over the wood
    r = .034
    for sx in (-1, 1):
        for y, z, sy, sz in ((DEEP, TOP, 1, 1), (DEEP, SILL, 1, -1), (0, CHIN, -1, -1)):
            if (sx, z) == (1, SILL):
                continue                                            # (one lost)
            flip = sx * sy * sz > 0

            def cap(u, v):
                a, b = (u if flip else 1 - u) * pi / 2, .04 + (pi / 2 - .04) * v
                d = V((cos(b) * cos(a), cos(b) * sin(a), sin(b)))
                q = d * (abs(d.x) ** 14 + abs(d.y) ** 14 + abs(d.z) ** 14) ** (-1 / 14)
                q *= 1 - .14 * bump(min(d.x, d.y, d.z), .06)         # (scalloped between the three edges)
                return V((sx * (W + .0008 - r + r * q.x), y + sy * (.0008 - r + r * q.y), z + sz * (.0008 - r + r * q.z)))
            thin(cap, 24, 24, .0014, "steel" if y else "rusty", REC, grid=(4, 4), dn=.0004)
    # what holds it: a steel tray under it, bolted to the crown, and a cast collar on its roof that grips the column
    box((.250, .150, .0045), "rusty", REC @ at(-.004, .150, SILL - .0022), .001)
    for x in (-.105, .097):
        bolts([(REC @ V((x, y, SILL - .006)), REC.to_3x3().to_4x4()) for y in (.095, .205)], "steel", None, .0065, .004)
    z = (REC @ V((0, .165, TOP))).z
    lathe([(.0120, -.003), (.036, -.003), (.036, .0025), (.0235, .0050), (.0215, .0180), (.0120, .0190)], "cast", at(0, 0, z, rx=radians(-5), ry=radians(2)), 40, lo=16)
    bolts([(V((.030 * cos(a), .030 * sin(a), z + .004)), M()) for a in (.4, 2.0, 3.6, 5.2)], "steel", None, .0044, .004)
    pipe((0, 0, CROWN.z + .022), (0, 0, 1.352), .0118, "chrome", 28)
    lathe([(.0118, 0), (.020, 0), (.020, .010), (.0118, .010)], "steel", at(0, 0, CROWN.z + .0295), 28)


def works():
    """Its back cover is broken off: motor, transformer, valves."""
    bind(HEAD, texel=DARK)
    box((2 * W - .024, .0020, TOP - SILL - .024), "steel", REC @ at(0, .016, (TOP + SILL) / 2), .0005)
    box((.180, .100, .0022), "steel", REC @ at(.098, .150, -.012), .0006)                                  # the amplifier's shelf
    for y in (.103, .199):
        box((.180, .0020, .024), "steel", REC @ at(.098, y, -.024), .0005)
    # the motor with its flywheel, a belt over the capstan's pulley
    Y = REC @ at(-.098, .118, .024) @ AY.inverted()
    motor(Y, .046, .092)
    box((.108, .012, .012), "cast", REC @ at(-.110, .110, -.026), .002)
    lathe([(0, .050), (.024, .050), (.0215, .054), (.024, .058), (0, .058)], "brass", Y, 30)
    F = REC @ at(-.128, .118, .088) @ AY.inverted()
    pipe(F @ V((0, 0, -.095)), F @ V((0, 0, .052)), .0040, "steel", 12)
    lathe([(0, .050), (.029, .050), (.0265, .054), (.029, .058), (.022, .0585), (.020, .0545), (.008, .0545), (.007, .064), (0, .064)], "cast", F, 36)
    loop([REC @ V((-.098 + .0225 * cos(a), .172, .024 + .0225 * sin(a))) for a in [pi + .45 + (pi - .3) * k / 9 for k in range(10)]]
         + [REC @ V((-.128 + .0272 * cos(a), .172, .088 + .0272 * sin(a))) for a in [.35 + (pi - .25) * k / 9 for k in range(10)]], "rubber", .0020)
    # the transformer: laminations between two shells, its winding wrapped in oiled paper
    T = REC @ at(.150, .150, .020)
    box((.050, .062, .052), "rusty", T, .002)
    for k in range(9):
        box((.0508, .0012, .0528), "tar", T @ at(0, -.026 + .0065 * k, 0), .0002, lo=False)
    box((.034, .086, .034), "ivory", T, .008)
    for s in (-1, 1):
        box((.020, .003, .012), "copper", T @ at(0, s * .044, .005), .0008, lo=False)
    # valves in their sockets, a can of a condenser, resistors slung between tags
    for x, y, h, m in ((.030, .185, .058, "valve"), (.070, .190, .066, "valve"), (.105, .184, .050, "valve")):
        Z = REC @ at(x, y, -.011)
        lathe([(0, 0), (.0130, 0), (.0130, .009), (.0105, .011), (0, .011)], "bakelite", Z, 24)
        lathe([(0, .010), (.0098, .011), (.0104, .016), (.0104, h * .72), (.0080, h * .90), (.0030, h * .97), (0, h)], m, Z, 24, lo=9)
        lathe([(.0107, h * .66), (.0107, h * .73), (.0084, h * .905), (.0032, h * .985), (0, h * 1.02)], "silver", Z, 24, lo=False)
    lathe([(0, 0), (.0155, 0), (.0155, .050), (.0135, .053), (0, .053)], "alu", REC @ at(.066, .140, -.011), 28)
    for k, (m, x) in enumerate((("red", .020), ("cableb", .034), ("cableg", .048), ("cable", .060), ("red", .078))):
        wire([[REC @ V(p) for p in ((x, .196, -.030), (x - .01, .200 + .003 * k, -.044), (-.02 - .012 * k, .185, -.050 + .003 * k), (-.080, .150, -.046), (-.095, .125, -.020))]], m, .0023)
    wire([[REC @ V(p) for p in ((.150, .194, .028), (.140, .205, .060), (.095, .198, .088), (.030, .188, .100), (-.060, .182, .110), (-.110, .130, .105))]], "braid", .0030)
    # what is left of the back: a board of pressed card with its slots, snapped off past the middle
    bind(HEAD)
    y, z0, z1 = DEEP - .0045, SILL + .013, TOP - .013

    def g(u, v):
        x, z = W - .013 - .262 * u, z0 + (z1 - z0) * v
        edge = x - (.064 + .060 * N.noise(V((v * 2.6, 3, 1))) + .030 * N.noise(V((v * 8, 1, 5))) + .012 * N.noise(V((v * 31, 7, 2))) + .030 * (v - .5))
        slots = min((inside(x, z, (.166 - .017 * k, .072), (.0034, .034), .0034) for k in range(5)))
        return min(edge, slots)
    plate(lambda u, v: V((W - .013 - .262 * u, y + .006 * max(0, u - .55) ** 2 * (1 + sin(6 * v)), z0 + (z1 - z0) * v)), 170, 90, .0026, "ply", REC, g, .0003, .0004, tris=300, back=.5)
    bolts([(REC @ V((x, y + .001, z)), REC.to_3x3().to_4x4() @ AY.inverted()) for x, z in ((W - .024, z0 + .008), (W - .024, z1 - .008), (W - .066, z0 + .008))], "rusty", None, .0042, .0024)


# --------------------------------------------------------------------------- the face

def knob(x, z, r, tall=.019, turn=.6, m="bakelite", plate_=True):
    X = REC @ at(x, -.0036, z) @ AY
    if plate_:
        lathe([(0, 0), (r * 1.42, 0), (r * 1.42, .0008), (0, .0012)], "dial", X, 40, bevel=.0002, lo=False)
        for k in range(11):
            a = -2.2 + 4.4 * k / 10
            box((.0008, r * .20, .0004), "tar", X @ M.Rotation(a, 4, "Z") @ at(0, r * 1.24, .0013), .0001, lo=False)
    ribs = lambda ring: lambda u, v: (lambda p, q: V((p.x * q, p.y * q, p.z)))(_round(ring, u, v), 1 - .055 * (.5 + .5 * cos(18 * 2 * pi * u)) * (1 if .12 < v < .72 else 0))
    ring = [(r, .0012), (r, .004), (r * .94, tall * .9), (r * .84, tall), (r * .55, tall), (.0008, tall * .985)]
    thin(ribs(ring), 144, 25, .002, m, X, grid=(14, [0, .2, .4, .6, 1]), dn=0)
    lathe([(0, tall * .9), (r * .52, tall * .97), (r * .50, tall + .0010), (0, tall + .0014)], "alu", X, 28, lo=False)
    box((.0018, r * .42, .0010), "ivory", X @ M.Rotation(turn, 4, "Z") @ at(0, r * .70, tall + .0002), .0002, lo=False)


def tangent(c, r, p, side):
    """Where a tape from the roller at p meets the winding round c."""
    d = p - c
    a = math.atan2(d.y, d.x) + side * math.acos(r / d.length)
    return c + V((cos(a), sin(a))) * r


POSTS = [V((s * .134, -.0585)) for s in (-1, 1)]
PACKS = (.080, .058)                            # how much tape is on each


def face():
    bind(HEAD, texel=1.4)
    # the head cover: a bent sheet, a slot along it, the tape running in at its ends
    H = REC @ at(0, -.0036, -.0720)
    cover = ((0, -.0235, -.004), (.10, -.0205, -.0200), (.22, -.0135, -.0265), (.78, .0135, -.0265), (.90, .0205, -.0200), (1, .0235, -.004))

    def f(u, v):
        z, y = prof(cover, v)
        return V((.066 * (2 * u - 1), y + .0015 * bump((u - .8) * 3, .4), z))
    plate(f, 60, 36, .0016, "alu", H, lambda u, v: inside(.066 * (2 * u - 1), .047 * (v - .5), (0, .0045), (.050, .0024), .0024), .0003, .0005, grid=(1, [0, .10, .22, .78, .90, 1]), back=1)
    for s in (-1, 1):
        kit.surf(lambda u, v: (lambda q: V((s * .0655, q[1] * (1 - .98 * v), q[0])))(prof(cover, u if s > 0 else 1 - u)), 30, 6, .0014, "alu", H, bevel=.0003, lo=.5)
    screws(H, [(s * .057, -.0268, -.0095) for s in (-1, 1)], "steel", .0034, .002)
    box((.110, .012, .030), "tar", H @ at(0, -.010, 0), .001, lo=False)
    for k, x in enumerate((-.036, -.012, .014, .038)):              # the heads behind the slot
        lathe([(0, 0), (.0075, 0), (.0075, .0085), (0, .0085)], "chrome", H @ at(x, -.0190, .0005), 20, lo=False)
    y0 = -.0118                                                     # (midway between a reel's cheeks)
    for s, p, r, c in zip((-1, 1), POSTS, PACKS, (V((-.105, .049)), V((.105, .049)))):
        P = REC @ at(p.x, -.0006, p.y) @ AY
        lathe([(0, 0), (.0100, 0), (.0100, .0042), (.0062, .0055), (.0062, .0165), (.0100, .0175), (.0100, .0205), (.0050, .0225), (0, .0225)], "chrome", P, 28, lo=10)
        q = tangent(c, r, p + V((s * .0062, 0)), s)
        a, b = p + V((s * .0066, .001)), p + V((s * .002, -.0068))
        e = V((s * .064, -.0660))
        ribbon([REC @ V((t.x, y0, t.y)) for t in (q, q.lerp(a, .5), a, b, b.lerp(e, .5), e)], (REC.to_3x3() @ V((0, 1, 0)),) * 2, grid=10)
    # keys like a piano's, one of them lost to a bent piece of steel
    box((.108, .0060, .032), "tar", REC @ at(-.002, -.0050, -.1165), .002)
    for k in range(6):
        K = REC @ at(-.0455 + .0174 * k, -.0055, -.1050, rx=radians(-13 if k == 3 else -4))
        if k == 4:
            box((.0080, .020, .0030), "rusty", K @ at(0, -.010, -.004), .0008)
            box((.0080, .0030, .016), "rusty", K @ at(0, -.019, -.011, rx=.2), .0008)
            continue
        box((.0154, .0170, .0235), "red" if k == 5 else "ivory", K @ at(0, -.0095, -.0115), .0030, 3)
    # the meter: its glass gone, the needle against the stop
    G = REC @ at(-.098, -.0036, -.1110)
    thin(lambda u, v: (lambda q, w: V((q[0] * w, -.0105 + .0085 * v ** 2 - .002 * sin(pi * v), q[1] * w)))(ring_at(u, .0255, .0175, .005), .82 + .20 * v), 72, 10, .0014, "bakelite", G, grid=(20, 3), dn=0)
    box((.0430, .0020, .0285), "dial", G @ at(0, -.0030, 0), .0004)
    for k in range(12):
        a = radians(-48 + 96 * k / 11)
        box((.0009, .0004, .0045 if k % 3 == 0 else .0028), "red" if k > 8 else "tar", G @ at(.021 * sin(a), -.0042, -.0125 + .021 * cos(a), ry=a), .0001, lo=False)
    box((.0008, .0005, .021), "tar", G @ at(-.0072, -.0058, -.0040, ry=radians(-44)), .0001, lo=False)
    knob(-.160, -.1060, .0170, turn=1.1)
    knob(.161, -.1050, .0200, .022, turn=-.7)
    knob(.111, -.1150, .0105, .015, turn=.3, m="ivory")             # (not its own)
    for x, tip in ((.078, .45), (.078, -.45)):
        T = REC @ at(x, -.0036, -.103 - (.021 if tip < 0 else 0)) @ AY
        lathe([(0, 0), (.0070, 0), (.0070, .004), (.0045, .0065), (0, .0065)], "chrome", T, 20)
        lathe([(0, 0), (.0022, 0), (.0034, .013), (.0024, .0155), (0, .0160)], "steel", T @ at(0, 0, .005, rx=tip), 12, lo=6)
    # terminals somebody drilled into it, and the wires between them
    ends = [(.128, -.0770), (.182, -.0660), (-.182, -.0660), (-.131, -.0840)]
    for x, z in ends:
        T = REC @ at(x, -.0036, z) @ AY
        lathe([(0, 0), (.0052, 0), (.0052, .0025), (.0024, .003), (.0024, .006), (.0046, .0065), (.0046, .0115), (0, .0120)], "brass", T, 18, lo=6)
    wire([[REC @ V(p) for p in ((.128, -.010, -.077), (.134, -.026, -.070), (.150, -.033, -.077), (.166, -.029, -.081), (.182, -.010, -.066))]], "red", .0022)
    wire([[REC @ V(p) for p in ((.128, -.0085, -.077), (.112, -.020, -.082), (.096, -.022, -.094), (.084, -.012, -.108))]], "braid", .0022)
    wire([[REC @ V(p) for p in ((-.182, -.010, -.066), (-.194, -.024, -.090), (-.192, -.022, -.130), (-.172, -.014, -.150), (-.150, .006, -.150), (-.140, .014, -.134))]], "cable", .0024)
    wire([[REC @ V(p) for p in ((-.131, -.010, -.084), (-.124, -.020, -.090), (-.117, -.016, -.099), (-.110, -.012, -.104))]], "red", .0021)
    # the level lamp, between the reels
    E = REC @ at(0, -.0036, .1095) @ AY
    bind(HEAD, texel=1.5)
    lathe([(.0150, 0), (.0235, 0), (.0235, .0050), (.0215, .0085), (.0215, .0150), (.0190, .0180), (.0168, .0165), (.0160, .0090)], "chrome", E, 40, lo=20)
    for k in range(4):
        lathe([(.0215, .0092 + .0015 * k), (.0222, .0098 + .0015 * k), (.0215, .0104 + .0015 * k)], "chrome", E, 32, lo=False)
    bind(to("Eye", "column"))
    lathe([(0, .0040), (.0168, .0060), (.0165, .0130), (.0125, .0185), (.0060, .0215), (0, .0222)], "lit", E, 40, lo=20)


def ring_at(u, w, h, r):
    """A point of a rounded rectangle at the share u of the turns round it, from its right side downwards."""
    P = frame((0, 0), (w, h), r, 6)
    k = (-u % 1) * len(P)
    a, b = P[int(k) % len(P)], P[(int(k) + 1) % len(P)]
    t = k - int(k)
    return a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t


# --------------------------------------------------------------------------- the reels

def reel(k):
    bind(to("Reel" + "AB"[k], "reel" + "ab"[k]), texel=1.2)
    X = SPOOLS[k] @ M.Rotation((.35, -.2)[k], 4, "Z")
    m, n, half, r0, r1 = (("spool", 5, .40, .033, .086), ("alu", 3, .74, .036, .084))[k]
    warp = lambda a: .0007 * sin(2 * a + 1) + (.0016 * bump(math.remainder(a - 2.2, 2 * pi), .35) if k == 0 else 0)

    def f(u, v):
        r = REEL_R + (.0100 - REEL_R) * v
        return V((r * cos(2 * pi * u), r * sin(2 * pi * u), .0196 + warp(2 * pi * u) * r / REEL_R + .0008 * bump(r - .030, .004)))

    def g(u, v):
        r = REEL_R + (.0100 - REEL_R) * v
        a = math.remainder(2 * pi * u, 2 * pi / n)
        whole = inside(a * r, r, (0, (r0 + r1) / 2), (half * r - .001, (r1 - r0) / 2), .007)
        if k == 0:                                                  # (a piece of its rim is broken out)
            p = V((r * cos(2 * pi * u), r * sin(2 * pi * u)))
            whole = min(whole, (p - V((-.0610, .0728))).length - .0150 - .0022 * sin(7 * math.atan2(p.y - .0728, p.x + .0610)))
        return whole
    plate(f, 240, 50, .0016, m, X, g, 0, .0004, tris=470, back=.5)
    cheek = [(0, .0060), (REEL_R, .0060), (REEL_R, .0076), (0, .0076)]
    kit.put(kit._turned(cheek, 72), m, X, .0004, lo=kit._turned(cheek, 30)).reach = .004        # (too thin for lathe: its game mesh would be one sheet)
    rim = lambda z, a: X @ V((REEL_R * cos(a), REEL_R * sin(a), z + (warp(a) if z > .01 else 0)))
    loop([rim(.0068, 2 * pi * i / 60) for i in range(60)], m, .0013)
    gap = radians(9.5) if k == 0 else 0
    wire([[rim(.0190, radians(130) + gap + (2 * pi - 2 * gap) * i / 60) for i in range(61)]], m, .0013, 3)
    # the winding, its layers not quite level
    r = PACKS[k]
    rows = [(0, .0078)] + [(r, .0078)] + [(r - .0015 * i, .0160 + .0004 * sin(2.1 * i) + .0005 * sin(.68 * i)) for i in range(int((r - .026) / .0015))] + [(0, .0160)]
    lathe(rows, "oxide", X, 90, bevel=0, lo=26)
    lathe([(0, .0150), (.0275, .0150), (.0275, .0200), (.0255, .0212), (0, .0212)], m, X, 40, lo=18)
    # the spindle: three lugs and the bakelite nut that holds it
    lathe([(0, 0), (.0060, 0), (.0060, .0360), (.0040, .0385), (0, .0385)], "chrome", X, 24)
    for i in range(3):
        bar((.0042, .0100, .0040), "chrome", X @ M.Rotation(2 * pi * i / 3, 4, "Z") @ at(0, .0095, .0225), .0008)
    if k == 0:
        lathe([(0, .0210), (.0190, .0210), (.0195, .0230), (.0180, .0300), (.0125, .0330), (.0115, .0420), (.0090, .0440), (0, .0440)], "bakelite", X, 36, lo=16)
        for i in range(3):
            box((.0040, .0070, .0060), "bakelite", X @ M.Rotation(2 * pi * i / 3 + .4, 4, "Z") @ at(0, .0165, .0325), .0015)
    else:                                                           # (this one's is lost: a wing nut over a washer)
        lathe([(0, .0210), (.0170, .0210), (.0170, .0228), (0, .0228)], "rusty", X, 30)
        wing(X @ at(0, 0, .0226), "brass", .0085)


# --------------------------------------------------------------------------- the boom

SIDE = -.044                                    # the boom's pole passes the column on this side
AXIS = (V((SIDE, 0, 0)), V((0, -(REACH - .078), 0)))        # it runs from beside the column to the middle


def on_pole(d, off=(0, 0, 0)):
    """A point of the pole d from the joint along it (behind: d < 0), in the boom's space."""
    a, b = AXIS
    return a + (b - a) * (d / (b - a).length) + V(off)


def holder():
    bind(to("Holder", "holder"), texel=1.2)
    J = M.Translation(JOINT)
    lathe([(.0122, -.082), (.0185, -.082), (.0195, -.080), (.0195, -.046), (.0170, -.042), (.0122, -.0415), (0, -.0415)], "cast", J, 32, lo=14)
    wing(J @ at(.0185, 0, -.062) @ AX, "steel", .0058)
    # its cheek: from the sleeve up beside the joint, toothed where the boom's own disc meets it
    stick(J @ at(.002, 0, 0), ((-.050, .0150, .0150), (-.034, .0095, .0140), (-.012, .0072, .0165)), "cast", 4, (10, 2))
    lathe([(0, -.0090), (.0215, -.0090), (.0225, -.0070), (.0225, .0050), (.0200, .0080), (0, .0080)], "cast", J @ at(.002, 0, 0) @ AX, 36, lo=16)
    lathe([(0, .0080), (.0080, .0080), (.0080, .0140), (.0165, .0150), (.0180, .0180), (.0170, .0290), (.0140, .0320), (.0050, .0325), (.0050, .0300), (0, .0300)], "bakelite", J @ AX, 9, lo=9)
    # the microphone's wire comes out of the hollow bolt and goes down to a brush on the two rings
    wire([[J @ V(p) for p in ((.029, 0, 0), (.044, 0, .002), (.046, .004, -.030), (.040, .006, -.066), (.030, .006, -.084))]], "braid", .0032)
    box((.012, .016, .006), "bakelite", J @ at(.0215, .004, -.084), .0012)
    for z in (-.094, -.105):
        wire([[J @ V((.026, .004, -.084)), J @ V((.029, .004, z)), J @ V((.0195, .001, z - .001))]], "copper", .0022)
    bind(HEAD, texel=1.2)
    lathe([(.0118, -.117), (.0160, -.117), (.0170, -.115), (.0170, -.086), (.0160, -.084), (.0118, -.084)], "bakelite", J, 32, lo=12)
    for z in (-.094, -.105):
        lathe([(.0165, z - .0035), (.0192, z - .0035), (.0192, z + .0035), (.0165, z + .0035)], "brass", J, 32, lo=12)
    top = lambda x, y: REC @ V((x, y, TOP))
    wire([[J @ V((0, -.0165, -.112)), J @ V((.002, -.0185, -.130)), top(.006, .143) + V((0, 0, .022)), top(.030, .136) + V((0, 0, .008)), top(.062, .128) + V((0, 0, .010)), top(.076, .124) + V((0, 0, .004))]], "braid", .0032)
    lathe([(0, 0), (.0085, 0), (.0085, .003), (.0055, .0045), (.0055, .0090), (0, .0095)], "brass", REC @ at(.078, .123, TOP), 20)


def boom():
    bind(to("Boom", "boom"), texel=1.2)
    P = lambda d, *off: BOOM @ on_pole(d, off or (0, 0, 0))
    lathe([(0, -.0400), (.0075, -.0400), (.0095, -.0380), (.0095, .0160), (0, .0160)], "steel", BOOM @ at(SIDE + .012, 0, 0) @ AX, 20, lo=8)
    lathe([(0, 0), (.0205, 0), (.0225, .0020), (.0225, .0075), (.0195, .0100), (0, .0100)], "cast", BOOM @ at(-.0180, 0, 0) @ AX, 36, lo=16)
    X = frm(P(-.02), P(.02), front=(1, 0, 0))
    stick(X, ((-.004, .0135, .0150), (.006, .0165, .0175), (.034, .0165, .0175), (.044, .0135, .0150)), "cast", 4, (10, 3))
    bolts([(X @ V((x, .0178, z)), X.to_3x3().to_4x4() @ AY.inverted()) for x in (-.009, .009) for z in (.010, .030)], "steel", None, .0036, .003)
    # the pole: a tube, a collar, a thinner one drawn out of it
    pipe(P(-.157), P(.225), .0085, "chrome", 24)
    pipe(P(.215), P(REACH - .070), .0062, "chrome", 20)
    lathe([(.0060, 0), (.0110, 0), (.0118, .002), (.0118, .022), (.0095, .028), (.0060, .029)], "bakelite", frm(P(.212), P(.3)), 28, lo=10)
    # what weighs against the microphone: market scales' weights of cast iron on a bolt
    X = frm(P(-.088), P(-.2))
    for i, (r, h) in enumerate(((.0262, .024), (.0245, .021), (.0215, .018))):
        z = (0, .0250, .0470)[i]
        lathe([(.0085, z), (r * .94, z), (r, z + .0025), (r, z + h - .0045), (r * .93, z + h - .0020), (r * .60, z + h - .0020), (r * .56, z + h - .0040), (.0085, z + h - .0040)], ("cast", "lead", "cast")[i], X @ at(0, 0, 0, rz=.3 * i), 36, lo=14)
    lathe([(0, .0640), (.0130, .0640), (.0130, .0720), (0, .0720)], "rusty", X, 6, lo=6)
    # the wire wound along it, taped down at both ends
    n, d0, d1 = 6, .036, REACH - .100
    way = []
    a, b = AXIS
    F = frm(a, b)
    for i in range(n * 10 + 1):
        t = i / (n * 10)
        d = d0 + (d1 - d0) * (t + .010 * sin(9 * t))
        r = (.0085 if d < .222 else .0062) + .0036 + (.006 * bump(d - .226, .016)) + .0022 * max(0, sin(17 * t)) ** 4
        q = 2 * pi * n * t + 1.0
        way.append(BOOM @ F @ V((r * cos(q), r * sin(q), d)))
    head = [BOOM @ V(p) for p in ((SIDE - .031, 0, 0), (SIDE - .046, -.004, .004), (SIDE - .040, -.024, .012))]
    wire([head + way], "braid", .0032, 5, tol=.0025)
    for d in (.052, .150, .392):
        T = frm(P(d), P(d + .02))
        q = .0085 if d < .2 else .0062
        lathe([(q, -.0145), (q + .0050, -.0140), (q + .0058, -.0040), (q + .0067, -.0032), (q + .0070, .0060), (q + .0060, .0068), (q + .0056, .0135), (q, .0140)], "rubber", T, 28, bevel=.0005, lo=9)
    microphone()


MIC = BOOM @ at(0, -REACH, 0, rx=radians(16))   # its middle; its head is along z


def microphone():
    r, z0, z1 = .0450, -.100, .098
    turn = lambda rr, z, a: MIC @ V((rr * cos(a), rr * sin(a), z))
    # below: a turned housing, ribbed; above: a cage of wire gauze under bright ribs
    ribs = [(r + (.0016 if i % 2 else -.0016), -.072 + .0036 * (i // 2) + (.0018 if i % 4 in (1, 2) else 0)) for i in range(16)]
    lathe([(0, z0), (.0200, z0), (.0300, z0 + .003), (.0400, z0 + .010), (r, z0 + .022)] + [(q, z) for q, z in ribs] + [(r + .0016, -.040), (r + .0030, -.036), (r + .0030, -.022), (r + .0010, -.019), (0, -.019)], "chrome", MIC, 64, lo=22)
    core = [(0, -.020), (.0405, -.020), (.0405, .052), (.0370, .070), (.0270, .084), (.0140, .0905), (0, .0920)]
    lathe(core, "tar", MIC, 48, lo=22)
    shape = ((-.020, .0418), (.052, .0418), (.066, .0395), (.080, .0315), (.089, .0200), (.0935, .0050))

    def skin(t):
        k = t * (len(shape) - 1)
        L = [0.0]
        for p, q in zip(shape, shape[1:]):
            L.append(L[-1] + math.dist(p, q))
        s = t * L[-1]
        i = max(j for j in range(len(shape) - 1) if L[j] <= s)
        w = (s - L[i]) / (L[i + 1] - L[i])
        return [shape[i + 1][c] * w + shape[i][c] * (1 - w) for c in (0, 1)]
    paths = []
    for way in (-1, 1):
        for k in range(44):
            a = 2 * pi * k / 44
            paths.append([turn(q, z, a + way * 1.5 * i / 22) for i in range(23) for z, q in (skin(i / 22),)])
    wire(paths, "gauze2", .00085, 2, lo=False)
    for k in range(8):
        a = 2 * pi * (k + .5) / 8
        if k == 2:                                                  # (one was beaten in, one is gone)
            continue
        dip = .0060 if k == 5 else 0
        wire([[turn(q + .0024 - dip * bump(i - 7, 2.2), z, a) for i in range(14) for z, q in (skin(i / 13),)]], "chrome", .0030, 4)
    lathe([(0, .0900), (.0125, .0900), (.0130, .0930), (.0100, .0975), (0, z1)], "chrome", MIC, 28, lo=10)
    lathe([(r - .0030, .0480), (r + .0012, .0480), (r + .0020, .0500), (r + .0020, .0550), (r + .0008, .0570), (r - .0030, .0570)], "chrome", MIC, 56, lo=22)
    # its cradle: a band round it, a frame of two hoops, elastic between
    lathe([(r + .0008, -.0330), (r + .0050, -.0330), (r + .0050, -.0210), (r + .0008, -.0210)], "cast", MIC, 56, lo=22)
    big, zs = .0700, (-.050, -.004)
    for z in zs:
        loop([turn(big, z, 2 * pi * i / 40) for i in range(40)], "steel", .0034)
    angles = [pi / 2 + pi / 4 + pi / 2 * i for i in range(4)]
    for a in angles:
        pipe(turn(big, zs[0], a), turn(big, zs[1], a), .0032, "steel", 12)
    for i in range(8):
        a, b = 2 * pi * (i + .5) / 8, 2 * pi * (i + 1.0) / 8
        for z in zs:
            wire([[turn(big, z, a), turn(r + .0070, -.027, b), turn(big, z, a + 2 * pi / 8)]], "rubber" if i != 5 else "red", .0022, 2)
    for i in range(8):
        bolts([(turn(r + .0055, -.027, 2 * pi * (i + 1.0) / 8), MIC.to_3x3().to_4x4() @ M.Rotation(2 * pi * (i + 1.0) / 8, 4, "Z") @ AX)], "steel", None, .0042, .004)
    # the arm between the cradle and the pole: a knuckle with its screw
    e = BOOM @ V((0, -(REACH - .078), 0))
    a, b = (turn(big + .001, z, pi / 2) for z in zs)
    pipe(a, b, .0052, "steel", 14)
    m = a.lerp(b, .5)
    lathe([(0, -.0110), (.0125, -.0110), (.0135, -.0095), (.0135, .0095), (.0125, .0110), (0, .0110)], "cast", M.Translation(e.lerp(m, .45)) @ AX, 28, lo=12)
    pipe(e.lerp(m, .45), m, .0062, "cast", 14)
    wing(M.Translation(e.lerp(m, .45)) @ at(.011, 0, 0) @ AX, "steel", .0052)
    # its plug and the slack of the wire up to the pole
    lathe([(0, -.128), (.0050, -.128), (.0085, -.122), (.0092, -.104), (.0110, -.102), (.0110, -.098), (0, -.098)], "alu", MIC, 24, lo=10)
    tail = BOOM @ on_pole(REACH - .100, (0, 0, -.0095))
    wire([[turn(0, -.124, 0), turn(.002, -.142, pi / 2), turn(.028, -.153, pi / 2), turn(.066, -.120, pi / 2), turn(.092, -.070, pi / 2), tail + V((0, 0, -.012)), tail]], "braid", .0032)


# --------------------------------------------------------------------------- what hangs on it

def belongings():
    # a battery on its right side, held by a strap that is screwed to the case
    bind(HEAD)
    B = REC @ at(-W - .0225, .118, .040)
    box((.042, .108, .092), "cast", B, .004, 3)
    box((.043, .109, .012), "tar", B @ at(0, 0, .041), .003)
    for y, m in ((-.032, "red"), (.030, "cable")):
        lathe([(0, 0), (.0065, 0), (.0065, .006), (.0040, .008), (.0040, .014), (0, .014)], "lead", B @ at(.002, y, .046), 18, lo=7)
        wire([[B @ V((.002, y, .056)), B @ V((.002, y + .004, .066)), B @ V((.006, y + .016, .074)), B @ V((.016, y + .020, .072)), B @ V((.030, y + .020, .070))]], m, .0030)
        lathe([(0, 0), (.0068, 0), (.0068, .0020), (.0045, .0042), (0, .0042)], "rubber", B @ at(.0226, y + .020, .070) @ AX.inverted(), 20, lo=False)
    half = (.0245, .0565)

    def belt(u, v):
        way = ((0, .0230, -.082), (.10, .0205, -.066), (.17, .0180, -half[1]), (.20, .0150, -half[1] - .0016), (.36, -half[0] + .003, -half[1] - .0010), (.40, -half[0], -half[1] + .004),
               (.60, -half[0], half[1] - .004), (.64, -half[0] + .003, half[1] + .0010), (.80, .0150, half[1] + .0016), (.83, .0180, half[1]), (.90, .0205, .066), (1, .0230, .082))
        x, y = prof(way, v)                                          # (out from the wood, round the battery, back to the wood)
        return B @ V((x, y, -.010 + .026 * (u - .5) + .003 * sin(3 * v)))
    plate(belt, 4, 90, .0026, "leather", None, None, .0004, .0006, grid=(1, [0, .1, .17, .2, .36, .40, .60, .64, .8, .83, .9, 1]), back=1)
    for y in (-.074, .074):
        bolts([(B @ V((.0195, y, -.010)), B.to_3x3().to_4x4() @ AX.inverted())], "brass", None, .0060, .004)
    loop([B @ V((-half[0] - .0020, y, z - .0075)) for y, z in frame((-.020, 0), (.012, .0165), .003)], "steel", .0021)
    # its handle on the other: leather over a strip of steel, one end torn out and wired up
    H = REC @ at(W, .118, .052)
    way = ((0, .0030, -.074), (.10, .0075, -.062), (.25, .0200, -.046), (.50, .0235, 0), (.75, .0200, .046), (.90, .0075, .062), (1, .0030, .074))

    def grip(u, v):
        x, y = prof(way, v)
        w = .0090 + .0035 * bump(v - .5, .22)
        return H @ V((x + .0040 * (1 - (2 * u - 1) ** 2), y, w * (2 * u - 1) - .010 * sin(pi * v)))
    plate(grip, 10, 60, .0050, "leather", None, None, .0005, .0014, grid=(2, 10), back=1)
    for y in (-.071, .071):
        box((.006, .017, .026), "chrome", H @ at(.004, y, 0), .0015)
        bolts([(H @ V((.0085, y, z)), H.to_3x3().to_4x4() @ AX) for z in (-.007, .007)], "steel", None, .0036, .002)
    # sockets under it, a cord plugged in that runs round to the works
    for i in range(3):
        S = REC @ at(W + .0005, .070 + .034 * i, -.030) @ AX
        lathe([(.0045, 0), (.0100, 0), (.0100, .0025), (.0070, .0040), (.0045, .0040), (.0045, .001), (0, .001)], "chrome", S, 24, lo=10)
    S = REC @ at(W, .104, -.030) @ AX
    lathe([(0, .001), (.0070, .003), (.0078, .020), (.0050, .027), (0, .027)], "bakelite", S, 20, lo=8)
    wire([[REC @ V(p) for p in ((W + .026, .104, -.030), (W + .042, .106, -.034), (W + .040, .150, -.052), (W + .020, .205, -.050), (W + .010, .246, -.030), (W - .030, .250, -.012), (W - .050, .215, -.005))]], "cable", .0038)
    # tape come off the reel: it hangs over the knobs and under the chin
    d = REC.to_3x3() @ V((0, 1, 0))
    e = REC.to_3x3() @ V((1, .3, 0))
    q = lambda *P: [REC @ V(p) for p in P]
    ribbon(q((.201, -.0145, .008), (.200, -.016, -.020), (.190, -.026, -.066), (.196, -.032, -.118), (.196, -.028, -.170), (.172, -.024, -.188), (.150, -.028, -.166), (.146, -.034, -.128), (.128, -.030, -.092)), (d, e), grid=22)
    ribbon(q((.200, -.0115, .000), (.204, -.016, -.034), (.206, -.021, -.090), (.199, -.016, -.150), (.186, -.012, -.204), (.150, -.016, -.222), (.118, -.024, -.196), (.106, -.030, -.150), (.090, -.030, -.128)), (d, e), grid=22)
    ribbon(q((.090, -.030, -.128), (.070, -.034, -.150), (.052, -.024, -.180), (.030, -.018, -.186), (.018, -.026, -.160), (.030, -.034, -.142)), (e, d), grid=14)


# --------------------------------------------------------------------------- all of it

def baked_with(p):
    """What moves over something is not baked with it; what is far apart may go together."""
    return {"ReelA": "reels", "ReelB": "reels", "Holder": "boom", "Boom": "boom"}.get(p.bind, "still" if not p.bind.startswith("Leg") else p.bind[4:] or "legs")


def pose():
    """The stance, for pictures only: the shapes stay as they were modelled, their objects are turned."""
    thigh, shin = radians(48), radians(8)
    down = M.Translation((0, 0, -1.0 + THIGH * cos(thigh) + (LEG - THIGH) * cos(shin)))
    for p in kit.PARTS:
        X = down
        if p.bind.startswith("Leg"):
            k = int(p.bind[3])
            Z, knee = M.Rotation(2 * pi * k / 3, 4, "Z"), M.Translation((0, 0, -THIGH))
            bent = M.Rotation(-thigh, 4, "X")
            if p.bind[4:]:
                bent = bent @ knee @ M.Rotation(thigh - shin, 4, "X") @ knee.inverted()
            X = down @ M.Translation(hinge(k)) @ Z @ bent @ Z.inverted() @ M.Translation(-hinge(k))
        p.hi.matrix_world = X


LEANS = (0, 12, 25, 38, 50, 62)                  # the thighs from straight down: together .. as far out as they lean (TripodGait.MaxLean)


def check(c):
    """Everything TripodRig and RecorderBody turn, to its limits."""
    up, off = (0, 0, 1), lambda q: math.hypot(q.x, q.y)
    still = ("Column", "Eye", "ReelA", "ReelB")
    for yaw in range(0, 360, 15):                                   # the boom at every pitch, turned anywhere
        Y = c.about(JOINT, yaw, up)
        c.cut("listens", "Holder", Y, still + ("Crown",), lambda q: off(q) < .026)      # (its sleeve on the column, its brush on the rings)
        for a in range(-BACK, DOWN + 1, 10):
            c.cut(f"swings {a}", "Boom", Y @ c.about(JOINT, a, "X"), still + ("Crown",), lambda q: off(q) < .013 and q.z > 1.29)
    for a in range(-BACK, DOWN + 1, 5):
        c.cut(f"pitches {a}", "Boom", c.about(JOINT, a, "X"), ("Holder",), lambda q: math.hypot(q.y, q.z - JOINT.z) < .028 or (q - JOINT).length < .05)
    for k, r in enumerate(("ReelA", "ReelB")):
        vs, fs = c.shape[r]                                         # (without its spindle, which goes into the panel)
        c.shape["rim of " + r] = vs, [f for f in fs if all((vs[i] - REELS[k]).cross(SPINDLE).length > .012 for i in f)]
        for a in range(0, 360, 10):
            c.cut("winds", "rim of " + r, c.about(REELS[k], a, SPINDLE), ("Column", "Eye", "ReelB" if k == 0 else "ReelA"),
                  lambda q, k=k: abs((q - REELS[k]).cross(SPINDLE).length - PACKS[k]) < .012)      # (the tape lies on its winding there)
    for s in LEANS:                                               # the crown and the legs under the head, turned anywhere
        lean = {}
        for k in range(3):
            Z = M.Rotation(2 * pi * k / 3, 4, "Z")
            lean[f"Leg{k}"] = M.Translation(hinge(k)) @ Z @ M.Rotation(-radians(s), 4, "X") @ Z.inverted() @ M.Translation(-hinge(k))
        for k, (n, X) in enumerate(lean.items()):
            c.cut(f"stands {s}", n, X, ("Crown",), lambda q, k=k: (q - hinge(k)).length < .032)
            c.cut(f"stands {s}", n, X, {m: Y for m, Y in lean.items() if m > n})
            for yaw in range(0, 360, 10):
                c.cut(f"slews {s}", n, c.about(CROWN, yaw, up) @ X, still, lambda q: q.y < -.19 and q.z < .945)   # (what hangs under its chin is brushed aside)
    for k in range(3):                                              # the knee, either way; the shoe drawn out past the splint
        Z = M.Rotation(2 * pi * k / 3, 3, "Z")
        knee = hinge(k) - V((0, 0, THIGH))
        for a in range(-115, 116, 10):
            for n in ("Rod", "Shoe"):
                c.cut(f"bends {a}", f"Leg{k}{n}", c.about(knee, a, Z @ V((1, 0, 0))), (f"Leg{k}",), lambda q: (q - knee).length < .042)
        for i in range(1, 6):
            c.cut(f"draws {i}", f"Leg{k}Shoe", M.Translation((0, 0, -OUT * i / 5)), (f"Leg{k}Rod",), lambda q: q.z < 1.0 - 1.12 or (k == 2 and q.z < .22))   # (its rod is inside the shin)
    for yaw in range(0, 360, 10):
        c.cut("slews", "Crown", c.about(CROWN, yaw, up), still, lambda q: off(q) < .037)


def build():
    kit.PARTS.clear()
    materials()
    group("Listener")
    crown()
    for k in range(3):
        leg(k)
    case()
    works()
    face()
    for k in range(2):
        reel(k)
    holder()
    boom()
    belongings()
    if SPREAD:
        pose()
