"""The salesman: a Soviet soda water machine of the sixties on trolley castors, with a tin loudspeaker on its roof and a desk lamp's arm that
shoves a tray of junk at whoever it has seen. Front is -y, its left +x, metres; z = 0 is the floor.

What the game turns, and about what: Horn about HORN, a ball joint; ArmUpper, ArmLower and Tray (with it TrayGlass, the see-through things on it)
about the x axis through SHOULDER, ELBOW and WRIST; Flap about x through FLAP_AT; Glass rattles on its place GLASS_AT; AccentWheel0..3 about x through
WHEELS; Eye (EYE_AT) and Lamp, the niche's, stand still. The cabinet is rigid on its castors: it rocks about the floor's edge under a pair of them.
The rule that moves it is VendorSway (Assets/_Game/Scripts/Core/Enemies), its limits are those of check() below: change them together."""
import math
import random
from math import cos, pi, radians, sin

import numpy as np
from mathutils import Matrix as M, Vector as V
from mathutils.geometry import delaunay_2d_cdt

from guards import kit
from guards.kit import AX, AY, MT, at, bind, bolts, box, flat, frm, group, hose, lathe, mat, nd, pipe, principled, surf, wire
from nurses.stuff import bar, bump, enamel, plate, to
from workers.truck import _round, frame, inside, loop, thin

NAME, SIZE = "Salesman", 1.0
LOOSE = ("Glass", "TrayGlass", "Lamp")           # they wear materials of the game: clear glass, a lit lamp
W, D, CORNER = .300, .260, .055                 # the cabinet's half width, half depth, its corners' radius
SILL, EAVES, ROOF = .225, 1.600, 1.652          # its walls from and to; the roof's height in the middle (it falls to the front)
WHEEL_R = .076
WHEELS = [V((s * .250, y, WHEEL_R)) for y in (-.200, .200) for s in (-1, 1)]
HORN = V((0, .060, 1.706))
EYE_AT = V((-.040, -D - .008, 1.475))
NICHE = ((-.040, 1.045), (.122, .185), .035)    # (x, z), half sizes, the corners' radius
GLASS_AT = V((-.092, -.185, .894))              # the middle of its rim, on the rinser
COIN = ((.158, 1.115), (.049, .122), .012)
CUP = ((.158, .885), (.036, .030), .008)
FLAP_AT = V((.158, -D - .016, .921))
SHOULDER, ELBOW, WRIST = V((-.352, .090, 1.130)), V((-.352, -.010, .835)), V((-.376, -.352, 1.005))
TRAY = V((-.312, -.362, 1.040))                 # the middle of its floor
PANEL = ((.015, .720), (.150, .275), .025)      # the hole in its left side (y, z), its cover lost
DOOR_AT, DOOR, AJAR = V((-.234, -D, 0)), (.468, .280, .750), 2.4      # the lower door's hinge; its width, bottom and top; it does not shut
R = random.Random(11)

STILL = to("Body", "body")
DARK = .35
LEFT, RIGHT = AX, M.Rotation(-pi / 2, 4, "Y")   # what stands along z lies along x, along -x


# --------------------------------------------------------------------------- materials

def materials():
    kit.materials()
    MT["red2"] = enamel("red2", (.235, .018, .014), chips=.630, scale=1.35, dirt=1.0, rough=.30, seed=2)
    MT["reddoor"] = enamel("reddoor", (.195, .018, .013), chips=.612, scale=1.4, dirt=1.1, rough=.30, seed=6)
    MT["pale"] = enamel("pale", (.55, .53, .455), chips=.636, scale=1.10, dirt=.85, rough=.20, seed=4)
    MT["other"] = enamel("other", (.120, .185, .165), chips=.606, scale=1.25, dirt=1.3, rough=.42, seed=9)
    MT["coin"] = enamel("coin", (.42, .38, .28), chips=.560, scale=2.2, dirt=1.2, rough=.30, seed=13)
    MT["sign"] = enamel("sign", (.035, .120, .165), chips=.600, scale=2.0, dirt=1.0, rough=.22, seed=8)
    MT["base"] = enamel("base", (.030, .031, .034), chips=.585, scale=1.4, dirt=1.5, rough=.50, seed=3)
    MT["liner"] = enamel("liner", (.47, .49, .43), chips=.655, scale=1.5, dirt=1.35, rough=.22, seed=21)
    for name, worn in (("red2", (.085, .014, .011)), ("reddoor", (.075, .014, .011)), ("other", (.060, .080, .070)), ("sign", (.030, .070, .090)), ("base", (.075, .072, .066))):
        scuffs(MT[name], worn)
    dust(MT["red2"])
    own = dict(
        chrome=dict(base=(.42, .42, .41), rough=.27, metal=.97, under=(.30, .27, .24), edge=.5, dirt=1.0, rust=.30, bump=.12),
        stainless=dict(base=(.33, .33, .325), rough=.34, metal=.95, under=(.50, .49, .47), edge=.6, dirt=1.1, rust=.10),
        tin=dict(base=(.235, .225, .200), rough=.47, metal=.88, under=(.46, .44, .40), edge=.9, dirt=1.25, second=(.150, .138, .115), cover=.47, rust=.34, bump=.35),
        copper=dict(base=(.32, .125, .060), rough=.40, metal=.92, under=(.55, .28, .16), edge=.7, dirt=1.3, second=(.13, .085, .055), cover=.45),
        brass=dict(base=(.30, .185, .072), rough=.40, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.06),
        cast=dict(base=(.125, .130, .125), rough=.56, metal=.65, under=(.36, .35, .34), edge=1.0, dirt=1.6, second=(.060, .052, .044), cover=.45, rust=.70, bump=.5),
        gasbottle=dict(base=(.040, .042, .043), rough=.50, under=(.30, .29, .27), edge=1.1, dirt=1.2, second=(.075, .068, .056), cover=.43, rust=.55, bump=.4),
        tyre=dict(base=(.050, .047, .043), rough=.85, under=(.09, .08, .07), bare=0, edge=.8, dirt=1.2, second=(.085, .072, .055), cover=.45, bump=.4),
        knob=dict(base=(.030, .021, .018), rough=.32, under=(.12, .09, .07), bare=0, edge=.6, dirt=.9),
        ivory=dict(base=(.40, .345, .235), rough=.38, under=(.24, .19, .12), bare=0, edge=.7, dirt=1.2, bump=.1),
        buttonred=dict(base=(.26, .020, .014), rough=.30, under=(.36, .10, .07), bare=0, edge=.7, dirt=1.1, bump=.1),
        webbing=dict(base=(.150, .135, .085), rough=.92, under=(.22, .20, .14), bare=0, edge=.6, dirt=1.3, second=(.095, .085, .056), cover=.45, scale=1.4, bump=.6, weave=True),
        toy=dict(base=(.045, .150, .245), rough=.34, under=(.36, .35, .32), edge=1.1, dirt=1.0, scale=2.4, rust=.25),
        comb=dict(base=(.205, .085, .022), rough=.30, under=(.28, .15, .06), bare=0, edge=.5, dirt=1.0, bump=.1),
        preserve=dict(base=(.105, .030, .012), rough=.35, under=(.12, .04, .02), bare=0, edge=.2, dirt=.8),
        ghost=dict(base=(.300, .165, .130), rough=.40, under=(.52, .50, .43), bare=0, edge=.2, dirt=.9, second=(.50, .47, .40), cover=.505, scale=3.0, bump=.05),
        tape=dict(base=(.33, .29, .20), rough=.8, under=(.2, .17, .12), bare=0, edge=.3, dirt=1.0, bump=.3))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    MT["dial"] = flat("dial", (.50, .47, .39), .4)
    MT["lamp"] = flat("lamp", (.30, .030, .018), .15)
    MT["milk"], MT["bulbr"], MT["bulbb"] = flat("milk", (.46, .43, .35), .16), flat("bulbr", (.20, .022, .016), .14), flat("bulbb", (.03, .075, .14), .14)
    clear = flat("clear", (.80, .90, .86), .05)
    principled(clear).inputs["Transmission Weight"].default_value = .93
    MT["clear"] = clear
    for name, colour, power in (("lit", (.10, .62, .80, 1), 2.2), ("tube", (1, .80, .52, 1), 16.0)):
        lit = flat(name, (.02, .03, .03), .1)
        principled(lit).inputs["Emission Color"].default_value, principled(lit).inputs["Emission Strength"].default_value = colour, power
        MT[name] = lit


def scuffs(m, colour):
    """The fine scuffs of a dark enamel: `enamel` makes them for a white one, on red they are a pale rash."""
    for n in m.node_tree.nodes:
        if n.type == "MIX" and not n.inputs[7].links and abs(n.inputs[7].default_value[0] - .20) < .001:
            n.inputs[7].default_value = (*colour, 1)


def dust(m):
    """What lies on its roof: years of it, wiped away here and there."""
    t = m.node_tree
    b, link = principled(m), t.links.new
    geo, up, cloud, f = nd(t, "NewGeometry"), nd(t, "SeparateXYZ"), nd(t, "TexNoise"), nd(t, "MapRange")
    link(geo.outputs["Normal"], up.inputs[0])
    link(geo.outputs["Position"], cloud.inputs[0])
    cloud.inputs["Scale"].default_value, cloud.inputs["Detail"].default_value, cloud.inputs["Roughness"].default_value = 7, 9, .66
    for i, v in enumerate((.36, .58, .35, .92)):
        f.inputs[i + 1].default_value = v
    link(cloud.outputs[0], f.inputs[0])
    flat_, share = nd(t, "MapRange"), nd(t, "Math", operation="MULTIPLY")
    for i, v in enumerate((.80, .97, 0, 1)):
        flat_.inputs[i + 1].default_value = v
    link(up.outputs[2], flat_.inputs[0])
    link(flat_.outputs[0], share.inputs[0])
    link(f.outputs[0], share.inputs[1])
    for name, new in (("Base Color", (.105, .085, .066, 1)), ("Roughness", (.95, .95, .95, 1)), ("Metallic", (0, 0, 0, 1))):
        mix = nd(t, "Mix", data_type="RGBA")
        link(share.outputs[0], mix.inputs[0])
        link(b.inputs[name].links[0].from_socket, mix.inputs[6])
        mix.inputs[7].default_value = new
        link(mix.outputs[2], b.inputs[name])


# --------------------------------------------------------------------------- the cabinet's skin

FRONT, ARC, SIDE = W - CORNER, CORNER * pi / 2, 2 * (D - CORNER)
HALF = 2 * FRONT + 2 * ARC + SIDE               # from the middle of its front to the middle of its back
CORNER_L, CORNER_B = FRONT + ARC, FRONT + ARC + SIDE


def knocked(p):
    """Where it was hit: how deep."""
    return (.012 * bump((p - V((.300, -.235, .330))).length, .060) + .010 * bump((p - V((.295, .200, 1.120))).length, .085)
            + .007 * bump((p - V((-.295, -.250, 1.500))).length, .060) + .009 * bump((p - V((.080, .260, .560))).length, .100)
            + .008 * bump((p - V((.290, -.150, 1.450))).length, .060))


def way_out(a):
    """The plan at the arc a from the middle of its front, + round its left: x, y, the way out."""
    s, a = math.copysign(1, a), abs(a)
    if a <= FRONT:
        x, y, n = a, -D, (0, -1)
    elif a <= CORNER_L:
        t = (a - FRONT) / CORNER
        x, y, n = FRONT + CORNER * sin(t), CORNER - D - CORNER * cos(t), (sin(t), -cos(t))
    elif a <= CORNER_B:
        x, y, n = W, CORNER - D + a - CORNER_L, (1, 0)
    elif a <= CORNER_B + ARC:
        t = (a - CORNER_B) / CORNER
        x, y, n = FRONT + CORNER * cos(t), D - CORNER + CORNER * sin(t), (cos(t), sin(t))
    else:
        x, y, n = FRONT - (a - CORNER_B - ARC), D, (0, 1)
    return s * x, y, V((s * n[0], n[1], 0))


def wall(a, z, off=0.0):
    x, y, n = way_out(a)
    p = V((x, y, z))
    return p + n * (off - knocked(p))


def beside(s, y, z, off=0.0):
    return wall(s * (CORNER_L + y + D - CORNER), z, off)


def roof(x, y):
    return ROOF + .110 * y + .008 * (1 - (x / W) ** 2)


def sheet(f, nu, nv, th, m, grid, X=None, g=None, dn=0.0, bevel=.0008):
    """A sheet whose back nobody sees."""
    return plate(f, nu, nv, th, m, X, g=g, dn=dn, bevel=bevel, grid=grid, back=0)


def oblong(h, r, u, n=7):
    """A rounded rectangle's outline at the share u of its corners' points."""
    pts = frame((0, 0), h, max(r, .001), n)
    k = (u % 1) * len(pts)
    i = int(k)
    (x0, y0), (x1, y1) = pts[i % len(pts)], pts[(i + 1) % len(pts)]
    return x0 + (x1 - x0) * (k - i), y0 + (y1 - y0) * (k - i)


def steps(rows, v):
    k = v * (len(rows) - 1)
    i = min(int(k), len(rows) - 2)
    return [a + (b - a) * (k - i) for a, b in zip(rows[i], rows[i + 1])]


def well(hole, rows, m, th=.002, back=False, X=None):
    """A pressed lip and what goes in from it: rows (how far outside the hole's outline, y)."""
    c, h, r = hole

    def f(u, v):
        g, y = steps(rows, v)
        x, z = oblong((h[0] + g, h[1] + g), r + g, u)
        return V((c[0] + x, y, c[1] + z))
    grid = (28, [i / (len(rows) - 1) for i in range(len(rows))])
    return (thin if back else sheet)(f, 84, 6 * (len(rows) - 1), th, m, X=X, grid=grid)


def holes(u, v):
    p = wall((2 * u - 1) * HALF, SILL + (EAVES - SILL) * v)
    if p.y < CORNER - D and abs(p.x) < W - .01:
        return inside(p.x, p.z, (0, .932), (.240, .660), .022)
    return inside(p.y, p.z, *PANEL) if p.x > W - .03 else 1.0


def shell():
    bind(STILL)
    plate(lambda u, v: wall((2 * u - 1) * HALF, SILL + (EAVES - SILL) * v), 260, 150, .0035, "red2", g=holes, dn=.0012, bevel=.001, tris=1900, back=.2, reach=.0055)
    box((.486, .020, .034), "red2", at(0, -D + .012, .768), .004)
    # the roof: a pressed cap over the walls, its hem rolled
    # (how far in, how far out of the walls, how much of the roof's fall it follows, the height at the walls, and over the roof)
    rows = [(0, .0045, 0, 1.584, 0), (0, .0085, 0, 1.581, 0), (0, .0095, 0, 1.590, 0), (0, .0090, .5, 1.602, -.036), (.006, .0075, 1, 0, -.019), (.030, .004, 1, 0, -.008), (.075, 0, 1, 0, -.002), (.30, 0, 1, 0, 0), (.97, 0, 1, 0, 0)]

    def cap(u, v):
        t, off, up, z, over = steps(rows, v)
        p = wall((2 * u - 1) * HALF, 1.60, off)
        x, y = p.x * (1 - t), p.y * (1 - t)
        z = z if up == 0 else (1 - up) * 1.606 + up * (roof(x, y) + over)
        return V((x, y, z - .010 * bump(x - .17, .06) * bump(y - .10, .07) - .006 * bump(x + .2, .05) * bump(y + .12, .08)))
    flatly(sheet(cap, 200, 72, .003, "red2", (56, [k / 8 for k in range(9)]), dn=.0012, bevel=.001))
    loop([wall((2 * k / 80 - 1) * HALF, 1.5835, .0085) for k in range(80)], "red2", .0042)
    # the seams its walls were welded along, screws where somebody closed them again
    for a in (CORNER_L + .014, -CORNER_L - .014, CORNER_B - .014, -CORNER_B + .014):
        wire([[wall(a, z, .0004) for z in np.linspace(SILL + .01, 1.575, 12)]], "tar", .0022, lo=False)
        turn = LEFT if a > 0 else RIGHT
        bolts([(wall(a - math.copysign(.012, a) * (1 if abs(a) > 1 else -1), z, .001), turn) for z in (.30, .62, 1.10, 1.34, 1.52) if R.random() < .85], "rusty", None, .0055, .005)
    # its sill: a bent channel, black
    skirt = [(.012, .188), (.013, .232), (.009, .238), (.001, .240)]
    sheet(lambda u, v: wall((2 * u - 1) * HALF, *steps(skirt, v)[::-1]), 200, 12, .003, "base", (72, 3), dn=.0014).reach = .0065
    bolts([(wall(a, .212, .013), way_out(a)[2].to_track_quat("Z", "Y").to_matrix().to_4x4()) for a in (-.20, .20, .45, .70, -.45, -.70, .95, -.95)], "rusty", None, .0065, .006)


def flatly(p):
    """The roof's game mesh runs together in slivers at its middle, too thin for a texel: its flat top is taken anew, a net of even triangles."""
    vs, fs = p.lo
    top = [abs(inside(x, y, (0, 0), (W, D), CORNER)) > .014 and z > 1.59 for x, y, z in vs]
    keep = [k for k, t in enumerate(fs) if not all(top[i] for i in t)]
    ring = sorted({i for k in keep for i in fs[k] if top[i]}, key=lambda i: math.atan2(vs[i][1], vs[i][0]))
    x1, y1 = max(vs[i][0] for i in ring), max(vs[i][1] for i in ring)
    net = [V((x, y)) for x in np.linspace(-x1, x1, 9)[1:-1] for y in np.linspace(-y1, y1, 8)[1:-1]]
    pts, _, tris, *_ = delaunay_2d_cdt([V(vs[i][:2]) for i in ring] + net, [], [list(range(len(ring)))], 1, 1e-5)
    z = lambda q: roof(q.x, q.y) - .010 * bump(q.x - .17, .06) * bump(q.y - .10, .07) - .006 * bump(q.x + .2, .05) * bump(q.y + .12, .08)
    n = len(vs)
    p.lo = (np.array([*vs, *((q.x, q.y, vs[ring[k]][2] if k < len(ring) else z(q)) for k, q in enumerate(pts))]), [fs[k] for k in keep] + [tuple(i + n for i in t) for t in tris])
    p.uv = [p.uv[k] for k in keep] + [tuple((pts[i].x, pts[i].y) for i in t) for t in tris]


def hood(X, w, h, m):
    """A louvre pressed out of the sheet: open below, dark under it."""
    sheet(lambda u, v: X @ V(((2 * u - 1) * w, -.0105 * min(1, sin(pi * min(1, max(0, u))) * 3.2) ** .6 * cos(pi / 2 * v) ** .8, h * v)), 24, 8, .0015, m, (6, 2))
    box((2 * w * .94, .001, .0055), "tar", X @ at(0, -.0008, .0005), 0, lo=False)


def sides():
    """Its left: the lost cover's lip, louvres; its right: a panel off another machine."""
    bind(STILL)
    (y0, z0), h, r = PANEL
    loop([beside(1, y, z, -.0015) for y, z in frame((y0, z0), h, r)], "rusty", .0036)
    pts = [(y0 + a * (h[0] + .015), z0 + b * (h[1] + .015)) for a, b in ((-1, -.85), (-1, 0), (-1, .85), (0, 1), (.8, 1), (1, .5), (1, -.8), (.1, -1))]
    bolts([(beside(1, y, z, .001), LEFT) for y, z in pts], "rusty", None, .0055, .005)
    # a corner of the cover is still there, torn, on its two screws
    f = lambda u, v: beside(1, .172 - .105 * u * (1 - .35 * v), .998 - .120 * v * (1 - .55 * u) + .016, .0025 + .030 * (u * v) + .010 * u * u)
    thin(f, 22, 22, .0018, "red2", grid=(5, 5), dn=.0014)
    for k in range(5):
        hood(M.Translation((W - .0005, .015, 1.165 + .034 * k)) @ M.Rotation(pi / 2, 4, "Z"), .082, .020, "red2")
    # a carrying handle
    for y in (-.075, .105):
        lathe([(0, 0), (.015, 0), (.015, .004), (.009, .008), (0, .008)], "chrome", M.Translation(beside(1, y, 1.420)) @ LEFT, 24)
    wire([[beside(1, y, 1.420, o) for y, o in ((-.075, 0), (-.075, .034), (-.060, .040), (.015, .040), (.090, .040), (.105, .034), (.105, 0))]], "chrome", .0062, 5)

    lo, hi, back, fore = .300, 1.545, .195, -.200
    def g(u, v):
        return -inside((1 - 2 * u) * (back - fore) / 2, (2 * v - 1) * (hi - lo) / 2, (0, 0), ((back - fore) / 2 - .001, (hi - lo) / 2 - .001), .014)

    def other(u, v):
        d = max(0, 1 + g(u, v) * -1 / .012) if g(u, v) < .012 else 0
        y, z = back + (fore - back) * u, lo + (hi - lo) * v
        rib = .0045 * bump(max(0, abs(z - .96) - .30), .012) * bump(max(0, abs(y) - .105), .012)      # (pressed for another machine's door)
        return beside(-1, y + .010 * (z - .9), z, .0085 + rib - .007 * d * d)
    plate(other, 90, 190, .0022, "other", g=g, dn=.0016, bevel=.0008, tris=420)
    for y, z, m in ((.180, .33, "rusty"), (-.180, .33, "steel"), (.182, .92, "rusty"), (-.180, .74, "rusty"), (.186, 1.51, "steel"), (-.178, 1.51, "rusty"), (-.182, 1.12, "steel")):
        lathe([(0, 0), (.0105, 0), (.0105, .0015), (0, .0015)], "steel", M.Translation(beside(-1, y, z, .008)) @ RIGHT, 20, lo=False)
        bolts([(beside(-1, y, z, .011), RIGHT)], m, None, .0060, .005)
    # an oval hole of its former handle, closed with a tin lid
    lathe([(0, 0), (.036, 0), (.036, .003), (.030, .0035), (.028, .002), (.018, .002), (.016, .0035), (0, .0035)], "tin", M.Translation(beside(-1, .110, .520, .0085)) @ RIGHT, 40)
    bolts([(beside(-1, .110 + .031 * cos(a), .520 + .031 * sin(a), .013), RIGHT) for a in (.5, 2.6, 4.7)], "rusty", None, .0042, .003)


# --------------------------------------------------------------------------- its face

def face():
    bind(STILL)
    zs, half = (.788, 1.578), .236
    mid, tall = sum(zs) / 2, (zs[1] - zs[0]) / 2

    def edge(x, z):
        return -inside(x, z, (0, mid), (half, tall), .018)

    def f(u, v):
        x, z = (2 * u - 1) * (half + .001), mid + (2 * v - 1) * (tall + .001)
        d = max(0, 1 - edge(x, z) / .014)
        brow = .007 * min(1, max(0, (z - 1.312) / .012)) * (1 - d)      # (the sign's field is pressed out of the sheet)
        return V((x, -D - .008 - brow + .012 * d * d + .006 * bump(x - .16, .05) * bump(z - .83, .03), z))

    def g(u, v):
        p = f(u, v)
        return min(edge(p.x, p.z), inside(p.x, p.z, *NICHE), inside(p.x, p.z, *CUP), math.hypot(p.x - EYE_AT.x, p.z - EYE_AT.z) - .058)
    plate(f, 130, 210, .003, "pale", g=g, dn=.0010, bevel=.001, tris=900)
    bolts([(V((x, -D - .010 - (.007 if z > 1.4 else 0), z)), AY) for x, z in ((-.216, .81), (.218, .81), (-.217, 1.27), (.216, 1.275), (-.216, 1.555), (.217, 1.557))], "chrome", None, .0065, .005)
    # the trim under the sign
    thin(lambda u, v: V(((2 * u - 1) * .232, -D - .009 - .0105 * sin(pi * v) ** .6, 1.300 + .018 * v)), 60, 10, .0015, "chrome", grid=(10, 3), dn=.0008)
    # a blank enamel plate with a picture of a glass, screwed on askew
    P = M.Translation((.134, -D - .0165, 1.478)) @ M.Rotation(radians(2.2), 4, "Y")
    outline = lambda x, z: -inside(x, z, (0, 0), (.073, .079), .010)
    plate(lambda u, v: V(((2 * u - 1) * .074, -.003 - .0025 * (1 - (2 * u - 1) ** 4), (2 * v - 1) * .080)), 40, 44, .002, "sign", P,
          g=lambda u, v: outline((2 * u - 1) * .074, (2 * v - 1) * .080), dn=.0008, tris=80)
    loop([P @ V((x, -.0032, z)) for x, z in frame((0, 0), (.0725, .0785), .010)], "chrome", .0024)
    bolts([(V((x, -.0045, z)), AY) for x, z in ((-.063, .069), (.063, .069), (.063, -.069))], "rusty", P, .0042, .003)
    glassy = lambda u, v: V(((2 * u - 1) * (.022 + .012 * v), -.0060, -.052 + .088 * v))
    surf(glassy, 12, 12, .0008, "pale", P, bevel=0, lo=False)
    for k in range(4):                                              # (its facets)
        a = -.0135 + .009 * k
        surf(lambda u, v: V((a * (1 + .45 * v) + (u - .5) * .0016, -.0063, -.046 + .056 * v)), 1, 6, .0006, "sign", P, bevel=0, lo=False)
    surf(lambda u, v: V(((2 * u - 1) * .0325, -.0063, .016 + .003 * v)), 6, 1, .0006, "sign", P, bevel=0, lo=False)
    for x, z, r in ((-.012, .050, .0042), (.006, .058, .0055), (.020, .047, .0035), (-.030, .060, .0030), (.034, .064, .0038)):
        lathe([(0, 0), (r, 0), (r, .0008), (0, .0008)], "pale", P @ at(x, -.0056, z) @ AY, 20, 0, lo=False)
    # where letters were: strokes, most of them gone
    for k in range(12):
        x = -.196 + .0335 * k + R.uniform(-.001, .001)
        for dx, dz, w, h in ((0, 0, .0058, .034), (.017, 0, .0058, .034), (.0085, R.choice((-.014, 0, .014)), .017, .0052)):
            if R.random() < .62:
                cut = R.uniform(.35, 1)
                box((w if w < h else w * cut, .0006, h * cut if h > w else h), "ghost", at(x + dx, -D - .0152, 1.352 + dz + R.uniform(-1, 1) * (1 - cut) * h * .4 * (h > w)), 0, lo=False)


def eye():
    bind(STILL, texel=1.5)
    E = M.Translation((EYE_AT.x, -D - .0145, EYE_AT.z)) @ AY
    ring = [(.0480, -.010), (.0480, .012), (.0520, .0235), (.0610, .0245), (.0700, .016), (.0755, .006), (.0765, -.003)]
    thin(lambda u, v: _round(ring, -u, v), 80, 36, .0018, "chrome", E, grid=(32, [k / 6 for k in range(7)]), dn=.0005)
    bolts([(V((.0675 * cos(a), .0675 * sin(a), .0200)), M()) for a in (.8, 2.4, 3.9, 5.5)], "rusty", E, .0045, .005)
    lathe([(0, -.060), (.0560, -.060), (.0560, -.006), (.0475, -.004), (.0460, .006), (.0440, -.002), (.0440, -.030), (0, -.030)], "tar", E, 48, lo=24)
    for k in range(3):
        lathe([(.0420, -.004 + .005 * k), (.0478, -.002 + .005 * k), (.0478, .000 + .005 * k), (.0420, -.002 + .005 * k)], "steel", E, 48, lo=False)
    bind(to("Eye", "eye"))
    lathe([(0, -.006), (.0415, -.006), (.0405, .004), (.0340, .0120), (.0220, .0175), (.0100, .0195), (0, .0200)], "lit", E, 48, lo=28)
    # a lid of tin over it, soldered on: it looks from under a brow
    bind(STILL, texel=1.4)
    a0 = radians(158)
    thin(lambda u, v: V((.0735 * sin(a0 * (u - .5)), .0735 * cos(a0 * (u - .5)) + .004 * v, .006 + .044 * v * (1 - .75 * abs(2 * u - 1) ** 2.5) - .012 * v * bump(u - .16, .08))),
         44, 10, .0016, "tin", E, grid=(18, 2), dn=.0010)


def niche():
    bind(STILL, texel=1.2)
    y = -D - .008
    well(NICHE, [(.016, y + .001), (.015, y - .007), (.010, y - .011), (.003, y - .009), (.000, y), (-.001, y + .012)], "stainless")
    well(NICHE, [(-.001, y + .010), (-.002, y + .070), (-.004, y + .172)], "liner")
    (x0, z0), (w, h), _ = NICHE
    box((2 * w + .01, .004, 2 * h + .01), "liner", at(x0, y + .174, z0), .001)
    # its lamp, behind the upper lip
    bind(to("Lamp", "lamp"))
    lathe([(0, -.082), (.0075, -.082), (.0075, .082), (0, .082)], "tube", at(x0, y + .040, z0 + h - .016) @ AX, 20, lo=10)
    bind(STILL, texel=1.2)
    for s in (-1, 1):
        lathe([(0, 0), (.0100, 0), (.0100, .018), (0, .018)], "steel", at(x0 + s * .091, y + .040, z0 + h - .016) @ (AX if s < 0 else RIGHT), 20, lo=8)
    # the floor: a sump under a grid
    top = z0 - h + .026
    box((2 * w - .012, .146, .006), "tar", at(x0, y + .092, top - .018), .001)
    box((2 * w - .010, .005, .022), "stainless", at(x0, y + .016, top - .007), .002)
    for k in range(9):
        pipe((x0 + .010 + .0125 * k, y + .018, top), (x0 + .010 + .0125 * k, y + .165, top), .0022, "steel", 10, .0004, lo=4)
    pipe((x0 + .004, y + .060, top - .003), (x0 + w - .010, y + .060, top - .003), .0022, "steel", 10, .0004, lo=False)
    # the rinser the glass stands on
    G = M.Translation((GLASS_AT.x, GLASS_AT.y, 0))
    lathe([(0, top - .018), (.050, top - .018), (.050, top + .002), (.046, top + .004), (.044, top - .004), (.012, top - .006), (.011, top + .001), (0, top + .001)], "chrome", G, 48, lo=24)
    for k in range(3):
        box((.088, .0060, .0040), "steel", G @ at(0, 0, GLASS_AT.z - .0022, rz=pi * k / 3), .001, lo=False if k else True)
    # the spout over the grid: two pipes into one nozzle
    s = V((x0 + .062, y + .088, z0 + h))
    lathe([(0, -.118), (.0065, -.118), (.0080, -.110), (.0085, -.088), (.0150, -.082), (.0165, -.052), (.0120, -.046), (.0120, -.002), (0, -.002)], "chrome", M.Translation(s), 28)
    wire([[s + V((-.014, .006, -.066)), s + V((-.045, .010, -.064)), s + V((-.060, .030, -.030)), s + V((-.062, .040, 0))]], "copper", .0045)
    bind(to("Glass", "glass"), texel=1.5)
    tumbler = [(0, .105), (.0250, .105), (.0268, .100), (.0340, .032), (.0360, .027), (.0360, .001), (.0350, 0), (.0335, .001), (.0335, .027), (.0245, .092), (0, .092)]
    p = lathe(tumbler, "clear", M.Translation(GLASS_AT), 16, 0, lo=16)
    p.hi.data.set_sharp_from_angle(angle=radians(12))
    p.lo = facets([(0, .105), (.0256, .105), (.0340, .032), (.0360, .027), (.0360, 0), (.0335, 0), (.0335, .027), (.0245, .092), (0, .092)], 16, GLASS_AT)


def facets(rows, n, at_):
    """The game mesh of a cut glass: its sides share no corners, so each is flat across."""
    vs, fs = [], []
    for i in range(n):
        k = len(vs)
        for r, z in rows:
            vs += [(at_ + V((r * cos(2 * pi * (i + e) / n), r * sin(2 * pi * (i + e) / n), z)))[:] for e in (0, 1)]
        for j in range(len(rows) - 1):
            a, b, c, d = k + 2 * j, k + 2 * j + 2, k + 2 * j + 3, k + 2 * j + 1
            fs += [t for t, whole in (((a, b, c), rows[j + 1][0] > 0), ((a, c, d), rows[j][0] > 0)) if whole]
    return np.array(vs), fs


def coins():
    bind(STILL, texel=1.5)
    (x0, z0), (w, h), r = COIN
    y = -D - .008
    f = lambda u, v: V((x0 + (2 * u - 1) * (w + .001), y - .0045 + .004 * max(0, 1 + inside((2 * u - 1) * w, (2 * v - 1) * h, (0, 0), (w, h), r) / .006) ** 2, z0 + (2 * v - 1) * (h + .001)))
    plate(f, 40, 90, .002, "coin", g=lambda u, v: -inside((2 * u - 1) * (w + .001), (2 * v - 1) * (h + .001), (0, 0), (w, h), r), dn=.0006, tris=90)
    bolts([(V((x0 + a * .040, y - .005, z0 + b * .112)), AY) for a, b in ((-1, 1), (1, 1), (-1, -1), (1, -1))], "chrome", None, .0045, .003)
    # the slot in its worn escutcheon
    S = at(x0 - .010, y - .0045, z0 + .070) @ AY
    lathe([(0, 0), (.0235, 0), (.0235, .004), (.0200, .0075), (.0125, .0090), (0, .0090)], "chrome", S, 40)
    box((.0040, .0290, .0020), "tar", S @ at(0, 0, .0088), .0005, lo=False)
    for s in (-1, 1):
        box((.0030, .0300, .0060), "steel", S @ at(s * .0046, 0, .0100), .001, lo=False)
    lathe([(0, 0), (.0090, 0), (.0090, .004), (.0062, .006), (.0058, .010), (.003, .0125), (0, .013)], "lamp", at(x0 + .028, y - .0045, z0 + .084) @ AY, 24, lo=8)
    lathe([(0, 0), (.0088, 0), (.0088, .010), (.0076, .012), (0, .012)], "steel", at(x0 + .028, y - .0045, z0 + .052) @ AY, 20, lo=8)
    # three buttons, one pushed in for good; a blank tag over each
    for k, (m, out) in enumerate((("ivory", 0), ("buttonred", -.006), ("knob", 0))):
        B = at(x0, y - .0045, z0 + .008 - .040 * k) @ AY
        lathe([(0, 0), (.0170, 0), (.0170, .006), (.0148, .008), (.0132, .006), (0, .006)], "chrome", B @ at(-.018, 0, 0), 36)
        lathe([(0, .004), (.0122, .004), (.0122, .014 + out), (.0105, .0162 + out), (.005, .0156 + out), (0, .0152 + out)], m, B @ at(-.018, 0, 0), 32)
        box((.034, .013, .0014), "dial" if k != 1 else "coin", B @ at(.021, 0, .0004), .0005, lo=False)
        bolts([(V((.021 + s * .0140, 0, .0014)), M()) for s in (-1, 1)], "rusty", B, .0018, .001)
    # the cup the change falls into, and its flap
    well(CUP, [(.0085, y + .001), (.0080, y - .004), (.0040, y - .006), (0, y - .002), (-.001, y + .008), (-.004, y + .050)], "chrome")
    (cx, cz), (cw, ch), _ = CUP
    box((2 * cw, .003, 2 * ch), "tar", at(cx, y + .048, cz), 0)
    for s in (-1, 1):
        box((.007, .012, .010), "chrome", M.Translation(FLAP_AT + V((s * .0385, .004, 0))), .002)
    bind(to("Flap", "flap"), texel=1.5)
    X = M.Translation(FLAP_AT) @ M.Rotation(radians(-7), 4, "X")
    pipe(FLAP_AT - V((.034, 0, 0)), FLAP_AT + V((.034, 0, 0)), .0032, "steel", 14, lo=6)
    leaf = lambda u, v: V(((2 * u - 1) * .0325, -.0035 * sin(pi * min(1, v * 1.2)) - .009 * max(0, .20 - v) / .20, -.0600 * (1 - v)))
    thin(leaf, 24, 24, .0018, "stainless", X, grid=(4, 6), dn=.0010)


def door():
    """The lower door: the works behind it are looked after by somebody without the key."""
    X = M.Translation(DOOR_AT) @ M.Rotation(-radians(AJAR), 4, "Z")
    wide, low, high = DOOR
    bind(STILL)
    box((.540, .004, .560), "tar", at(0, -.205, .510), 0)
    box((.540, .480, .004), "tar", at(0, 0, .232), 0)
    outline = lambda x, z: -inside(x, z, (wide / 2, (low + high) / 2), (wide / 2, (high - low) / 2), .016)
    hit = lambda x, z: .024 * bump(math.hypot((x - .150) * .8, z - .372), .052) + .007 * bump((x - .150) * .5 + (z - .372) * .8, .012) * bump(math.hypot(x - .15, z - .372), .10)

    def f(u, v):
        x, z = -.001 + (wide + .002) * u, low - .001 + (high - low + .002) * v
        d = max(0, 1 - outline(x, z) / .014)
        field = .005 * min(1, max(0, (outline(x, z) - .030) / .008))
        return V((x, -.010 - field + .011 * d * d + hit(x, z), z))
    plate(f, 150, 150, .0025, "reddoor", X, g=lambda u, v: outline(f(u, v).x, f(u, v).z), dn=.0012, bevel=.001, tris=800, back=.15)
    for k in range(4):
        hood(X @ at(wide / 2, -.0145, .640 + .021 * k), .115, .014, "reddoor")
    for z in (.330, .700):
        pipe(DOOR_AT + V((-.002, -.012, z - .026)), DOOR_AT + V((-.002, -.012, z + .026)), .0065, "steel", 16)
    # the service lock, picked with a chisel; a pull above it
    L = X @ at(wide - .052, -.0148, .500) @ AY
    lathe([(0, 0), (.0215, 0), (.0215, .003), (.0185, .006), (.0130, .0065), (.0120, .003), (0, .003)], "chrome", L, 40)
    lathe([(0, .002), (.0060, .002), (.0060, .009), (0, .009)], "brass", L, 3, .0006, lo=False)
    wire([[X @ V((wide - .052 + dx, y, .435)) for dx, y in ((-.030, -.012), (-.030, -.034), (0, -.040), (.030, -.034), (.030, -.012))]], "chrome", .0052, 5)
    # a strip of tin riveted along the edge that was levered open
    f2 = lambda u, v: V((wide - .024 + .026 * u, -.0128 - .003 * sin(pi * u) + .010 * max(0, u - .8) / .2, .335 + .072 * v + .006 * u))
    thin(f2, 10, 18, .0014, "tin", X, grid=(3, 4), dn=.0012)
    bolts([(V((wide - .016, -.0165, .345 + .025 * k)), AY) for k in range(3)], "rusty", X, .0040, .003)


def belt():
    """The strap round it that keeps the door shut."""
    bind(STILL, texel=1.2)
    z0 = .578
    out = ((-HALF, .017), (-CORNER_B - ARC, .015), (-CORNER_B, .010), (-CORNER_B + .03, .016), (-CORNER_L - .02, .016), (-CORNER_L, .009), (-FRONT, .008), (-.22, .021), (.228, .040), (FRONT, .038), (CORNER_L, .010), (CORNER_L + .05, .005), (CORNER_B + ARC, .006), (HALF - .20, .015), (HALF, .017))

    def f(u, v):
        a = (2 * u - 1) * HALF
        o = float(np.interp(a, *zip(*out)))
        n = way_out(a)
        return V((n[0], n[1], z0 + (v - .5) * .036 + .004 * sin(a * 3) + .012 * bump(a - .60, .25) * -1)) + n[2] * (o + .0012 * sin(a * 23 + v * 2))
    thin(f, 220, 6, .0028, "webbing", grid=(72, 1), dn=.0008)
    p = f(.5 + .13 / HALF / 2, .5) + V((0, -.004, 0))
    B = M.Translation(p) @ M.Rotation(-radians(AJAR), 4, "Z")
    loop([B @ V((x, -.003, z)) for x, z in frame((0, 0), (.024, .027), .006)], "steel", .0038)
    wire([[B @ V((-.024, -.005, 0)), B @ V((0, -.009, .002)), B @ V((.024, -.007, 0))]], "steel", .0026)
    thin(lambda u, v: V((.020 - .125 * u, -.0045 - .006 * sin(pi * min(1, u * 1.5)) - .010 * u * u, (v - .5) * .035 - .030 * u ** 2.2)), 28, 5, .0028, "webbing", B, grid=(8, 1), dn=.0010)


def works():
    """Behind the lost cover: the gas bottle, the vessel that makes the water fizz, their pipes."""
    bind(STILL, texel=.7)
    (y0, z0), (h, t), _ = PANEL
    box((.006, 2 * h + .07, 2 * t + .06), "tin", at(.098, y0, z0), .001)
    for s in (-1, 1):
        box((.200, .006, 2 * t + .06), "tin", at(.196, y0 + s * (h + .030), z0), .001)
    box((.200, 2 * h + .06, .006), "tin", at(.196, y0, z0 + t + .026), .001)
    box((.200, 2 * h + .06, .010), "rusty", at(.196, y0, z0 - t - .012), .002)
    floor = z0 - t - .007
    G = at(.212, .092, floor)
    lathe([(0, 0), (.044, 0), (.054, .008), (.056, .020), (.056, .285), (.050, .318), (.034, .345), (.020, .358), (.018, .372), (0, .372)], "gasbottle", G, 44)
    lathe([(.0568, .225), (.0575, .228), (.0575, .252), (.0568, .255)], "buttonred", G, 44, lo=False)
    lathe([(0, .368), (.0130, .368), (.0130, .400), (.0085, .404), (.0085, .418), (0, .418)], "brass", G, 24)
    lathe([(0, 0), (.0230, 0), (.0250, .005), (.0230, .011), (0, .011)], "cast", G @ at(0, 0, .416), 10)
    pipe(G @ V((0, 0, .386)), G @ V((.034, -.030, .386)), .0070, "brass", 16)
    lathe([(0, -.008), (.0210, -.008), (.0210, .006), (.0185, .008), (0, .0065)], "brass", G @ at(.046, -.040, .392) @ LEFT, 32)
    lathe([(0, .0062), (.0175, .0062), (.0175, .0078), (0, .0078)], "dial", G @ at(.046, -.040, .392) @ LEFT, 32, lo=False)
    box((.0012, .0020, .0140), "tar", G @ at(.0545, -.037, .397, rx=.7), 0, lo=False)
    for z in (.105, .250):
        lathe([(.0555, z), (.0595, z), (.0595, z + .014), (.0555, z + .014)], "steel", G, 44, lo=11)
    # the vessel: stainless, two domed ends, a ring of bolts
    S = at(.205, -.066, floor + .050)
    lathe([(0, 0), (.030, .004), (.048, .018), (.052, .034), (.052, .196), (.060, .198), (.060, .212), (.050, .214), (.044, .232), (.024, .244), (0, .246)], "stainless", S, 44)
    bolts([(V((.0560 * cos(a), .0560 * sin(a), .214)), M()) for a in [2 * pi * k / 10 for k in range(10)]], "steel", S, .0045, .005)
    for a in (.5, 2.6, 4.7):
        pipe(S @ V((.036 * cos(a), .036 * sin(a), .012)), S @ V((.042 * cos(a), .042 * sin(a), -.050)), .0045, "rusty", 12)
    # the cooler: a copper pipe wound up over it
    wire([[V((.205 + .043 * cos(t), -.066 + .043 * sin(t), floor + .325 + .0135 * t / (2 * pi) * 1.0)) for t in np.linspace(-.6, 9 * 2 * pi, 100)]], "copper", .0048, 2, tol=.006)
    wire([[S @ V((0, 0, .240)), S @ V((.004, 0, .275)), S @ V((.030, -.020, .270)), V((.241, -.090, floor + .323))]], "copper", .0048)
    wire([[V((.248, -.066, floor + .446)), V((.250, -.030, floor + .490)), V((.200, .020, floor + .520)), V((.130, .020, floor + .530))]], "copper", .0048)
    wire([[G @ V((.034, -.030, .386)), G @ V((.040, -.066, .350)), V((.262, .000, floor + .200)), V((.252, -.030, floor + .110)), V((.250, -.045, floor + .090))]], "copper", .0040)
    hose([(.150, .150, floor + .55), (.170, .140, floor + .50), (.262, .040, floor + .468), (.268, .010, floor + .395), (.262, .010, floor + .300), (.200, .015, floor + .21), (.150, .010, floor + .10), (.140, .010, floor)], .0085)
    for k, m in enumerate(("red", "cableb", "cable")):
        wire([[V((.130, .120 - .012 * k, floor + .52)), V((.225, .140 - .014 * k, floor + .500)), V((.262, .128 - .010 * k, floor + .455 - .012 * k)), V((.200, .165, floor + .40)), V((.130, .160, floor + .36))]], m, .0032)


# --------------------------------------------------------------------------- what is on its roof

def garland():
    bind(STILL, texel=1.3)
    xs = [-.268, -.176, -.084, .010, .104, .196, .270]
    y = -D - .018
    line = []
    for a, b in zip(xs, xs[1:]):
        line += [V((a + (b - a) * t, y - (.004 if 0 < t < 1 else 0), 1.598 - .072 * t * (1 - t))) for t in (0, .25, .5, .75)]
    wire([[V((-.312, -.180, 1.592)), V((-.312, -.262, 1.594)), *line, V((xs[-1], y, 1.598)), V((.312, -.262, 1.594)), V((.314, -.200, 1.560)), V((.310, -.190, 1.500))]], "cable", .0030, 3)
    for x in xs:
        box((.010, .006, .016), "steel", at(x, y + .003, 1.602), .001)
    kinds = ["milk", "bulbr", "milk", "bulbb", None, "milk", "bulbr", "milk", "bulbb", "bulbr", "milk"]
    spots = [(a + (b - a) * t) for a, b in zip(xs, xs[1:]) for t in (.27, .73)][:11]
    for x, m in zip(spots, kinds):
        X = at(x, y - .005, 1.587, ry=R.uniform(-.35, .35)) @ M.Rotation(pi - R.uniform(.05, .45), 4, "X")
        lathe([(0, -.004), (.0062, -.004), (.0066, .010), (.0056, .013), (0, .013)], "knob", X, 18, lo=6)
        if m:
            lathe([(0, .012), (.0050, .012), (.0060, .016), (.0100, .024), (.0108, .030), (.0085, .037), (.0040, .0405), (0, .041)], m, X, 22, 0, lo=9)
        else:                                                       # (one was knocked out: its foot is left)
            lathe([(0, .012), (.0048, .012), (.0050, .015), (.0020, .016), (.0012, .024), (0, .024)], "milk", X, 12, 0, lo=False)


def horn():
    bind(STILL)
    z = roof(0, HORN.y)
    lathe([(0, 0), (.072, 0), (.072, .005), (.052, .009), (.036, .016), (.030, .034), (.031, .044), (.026, .046), (0, .040)], "cast", at(0, HORN.y, z - .001, rx=.10), 48)
    bolts([(V((.060 * cos(a), .060 * sin(a), .009)), M()) for a in (.4, 1.7, 3.3, 4.8)], "rusty", at(0, HORN.y, z - .001, rx=.10), .0070, .007)
    lathe([(0, 0), (.014, 0), (.014, .010), (.009, .013), (.009, .020), (0, .020)], "knob", at(.110, .150, roof(.110, .150) - .001), 24)
    bind(to("Horn", "horn"))
    lathe([(0, -.022), (.015, -.018), (.022, -.008), (.0235, .002), (.020, .013), (.014, .020), (0, .022)], "steel", M.Translation(HORN), 32)
    H = M.Translation(HORN + V((0, .020, .104))) @ M.Rotation(radians(85), 4, "X")
    wire([[HORN, HORN + V((0, .008, .030)), HORN + V((0, .034, .055)), HORN + V((0, .036, .080)), H @ V((0, .006, .012))]], "cast", .0125, 6)
    box((.052, .020, .026), "cast", H @ at(0, -.032, .010), .005)
    lathe([(.0300, -.004), (.0375, -.004), (.0375, .024), (.0300, .024)], "steel", H, 40, lo=16)
    for s in (-1, 1):
        pipe(H @ V((s * .034, -.026, .010)), H @ V((s * .034, -.050, .010)), .0045, "rusty", 12, lo=False)
    # the bell: tin rolled into a cone and spun out, its rim knocked
    long, r0, r1 = .400, .0265, .166

    def bell(u, v):
        t = v ** .85
        r = r0 + (r1 - r0) * (.20 * t + .80 * t ** 3.1)
        a = 2 * pi * u
        for a0, deep, w in ((.95, .013, .17), (3.85, .005, .40), (5.4, .005, .12)):
            d = (a - a0 + pi) % (2 * pi) - pi
            r -= deep * bump(d, w) * t ** 7
        z = .012 + (long - .012) * t - .009 * bump((a - .95 + pi) % (2 * pi) - pi, .30) * t ** 9
        r += .0011 * bump((t * 7) % 1 - .5, .06) * (t < .72)
        return V((r * cos(a), r * sin(a), z))
    thin(bell, 120, 80, .0016, "tin", H, grid=(36, [0, .22, .40, .55, .67, .77, .86, .94, 1]), dn=.0010)
    loop([H @ bell(k / 90, 1) for k in range(90)], "tin", .0050)
    wire([[H @ (bell(.70, v) * 1.0 + V((cos(1.4 * pi), sin(1.4 * pi), 0)) * .0012) for v in np.linspace(.02, .98, 24)]], "steel", .0019, 3, lo=False)       # its soldered seam
    f = lambda u, v: bell(.02 + .13 * u + .015 * v, .60 + .22 * v) + V((cos(2 * pi * (.085)), sin(2 * pi * (.085)), -.15)) * .0032
    thin(f, 20, 16, .0014, "cab", H, grid=(5, 4), dn=.0008)
    bolts([(f(a, b), (V((cos(2 * pi * (.02 + .13 * a)), sin(2 * pi * (.02 + .13 * a)), -.5))).to_track_quat("Z", "Y").to_matrix().to_4x4()) for a in (.08, .5, .92) for b in (.12, .88)], "steel", H, .0042, .004)
    # what throws the sound back in its throat
    lathe([(0, .175), (.016, .180), (.029, .200), (.034, .225), (.031, .250), (.020, .268), (0, .275)], "tin", H, 40, lo=16)
    for a in (.5, 2.6, 4.7):
        box((.034, .002, .012), "steel", H @ M.Rotation(a, 4, "Z") @ at(.034, 0, .212), .0005)
    # its driver
    lathe([(0, -.098), (.030, -.098), (.042, -.092), (.046, -.082), (.046, -.050), (.050, -.048), (.050, -.036), (.046, -.034), (.043, -.018), (.030, -.008), (.030, .014), (0, .014)], "cab", H, 48)
    bolts([(V((.0480 * cos(a), .0480 * sin(a), -.034)), M()) for a in [2 * pi * k / 6 for k in range(6)]], "rusty", H, .0045, .005)
    box((.030, .014, .018), "knob", H @ at(0, -.046, -.066), .003)
    wire([[H @ V((.006, -.050, -.066)), H @ V((.012, -.085, -.078)), HORN + V((.030, .085, .010)), HORN + V((.034, .040, -.014)), HORN + V((.018, .012, -.008))]], "cable", .0040)


# --------------------------------------------------------------------------- the arm

def spring(p, q, r, m="steel"):
    p, q = V(p), V(q)
    n = max(6, round((q - p).length / .0052))
    step = (q - p).length / n
    lathe([(0, 0)] + [(r * (1 if k % 2 else .74), step * (k + .5) / 1) for k in range(n)] + [(0, (q - p).length)], m, frm(p, q, (1, .01, 0)), 14, 0, lo=5)


def joint(p, x0, x1, r=.017, m="cast"):
    """A pivot along x from x0 to x1 with its nut."""
    pipe((x0, p.y, p.z), (x1, p.y, p.z), .0050, "steel", 14)
    lathe([(0, 0), (r, 0), (r, .005), (r * .7, .008), (0, .008)], m, M.Translation((x0, p.y, p.z)) @ RIGHT, 28)
    bolts([(V((x0 - .010, p.y, p.z)), RIGHT)], "rusty", None, .0075, .006)


def link(p, q, x, gap, m, coil):
    """Two rods between two pivots, a spring between them: a lamp's arm."""
    d = (q - p).normalized()
    n = V((0, -d.z, d.y)) * gap
    a, b = V((x, p.y, p.z)), V((x, q.y, q.z))
    for s in (-1, 1):
        pipe(a + d * .012 + n * s, b - d * .012 + n * s, .0058, m, 18, lo=6)
    for c in (a, b):
        for s in (-1, 1):
            f = lambda u, v: V((s * .0072, (.022 + .004 * sin(pi * v)) * (2 * u - 1) * (1 - .35 * abs(2 * v - 1) ** 4), .024 * (2 * v - 1)))
            thin(f, 12, 12, .003, m, M.Translation(c) @ frm((0, 0, 0), d, (0, d.z, -d.y)), grid=(3, 4))
    spring(a.lerp(b, .20), a.lerp(b, .66), coil)
    for t0, t1 in ((.04, .20), (.66, .96)):
        wire([[a.lerp(b, t0), a.lerp(b, t1)]], "steel", .0022)


def arm():
    bind(STILL)
    # the foot it is bolted on by, through a board
    y, z = SHOULDER.y, SHOULDER.z
    box((.012, .110, .150), "wood", at(-W - .015, y, z), .003)
    box((.006, .080, .105), "cast", at(-W - .024, y, z), .003)
    bolts([(V((-W - .029, y + a * .030, z + b * .042)), RIGHT) for a in (-1, 1) for b in (-1, 1)], "rusty", None, .0065, .006)
    for s in (-1, 1):
        box((.024, .005, .050), "cast", at(-W - .031, y + s * .020, z - .002), .002)
    bind(to("ArmUpper", "upper"), texel=1.3)
    joint(SHOULDER, SHOULDER.x - .012, -W - .028)
    link(SHOULDER, ELBOW, SHOULDER.x, .0125, "chrome", .0085)
    bind(to("ArmLower", "lower"), texel=1.3)
    joint(ELBOW, WRIST.x - .012, SHOULDER.x + .012)
    link(ELBOW, WRIST, WRIST.x, .0110, "other", .0078)
    d = WRIST - ELBOW                                               # a splint where it once broke, wound with tape
    d.x = 0
    m = V((WRIST.x, ELBOW.y, ELBOW.z)) + d * .80
    F = frm(m, m + d, (1, .01, 0))
    lathe([(0, -.026), (.0185, -.026), (.0195, -.012), (.0185, -.004), (.0200, .006), (.0190, .026), (0, .026)], "tape", F, 24, .0008, lo=8)

    bind(to("Tray", "tray"), texel=1.3)
    joint(WRIST, WRIST.x - .012, WRIST.x + .016, .014)
    box((.005, .034, .036), "steel", at(WRIST.x + .012, WRIST.y, WRIST.z + .012), .001)
    box((.150, .034, .004), "steel", at(TRAY.x - .010, WRIST.y, TRAY.z - .0045), .001)
    # the tray: pressed tin, somebody's canteen's
    h, r = (.131, .083), .024
    rows = [(-.004, .0175), (-.0045, .0205), (-.0015, .0215), (.0015, .0190), (.0060, .0040), (.0100, .0008), (.030, 0), (h[1] - .0006, .0005)]

    def f(u, v):
        g, z = steps(rows, v)
        x, y = oblong((h[0] - g, h[1] - g), r - g, u)
        return TRAY + V((x, y, z - .005 * bump(x - .09, .04) * bump(y + .05, .03)))
    thin(f, 84, 42, .0016, "stainless", grid=(28, [k / 7 for k in range(8)]), dn=.0008)


def goods():
    """What it sells."""
    bind(to("Tray", "tray"), texel=1.6)
    T = M.Translation(TRAY)
    caps = ((-.105, -.052, 0, .1), (-.083, -.060, 0, 2.9), (-.094, -.034, .006, .5), (-.030, -.062, 0, 0), (.028, -.066, 0, 3.0), (.104, -.050, 0, .2), (.012, .058, 0, .1))
    for k, (x, y, z, turn) in enumerate(caps):                      # crown corks
        n = 21
        X = T @ at(x, y, z + (.0062 if turn > 2 else .0008), rx=turn, rz=k)
        crown = lambda u, v: V(((.0118 + (.0032 + .0010 * cos(2 * pi * u * n)) * max(0, v - .5) * 2) * min(1, v * 2 + .02) * cos(-2 * pi * u),
                                (.0118 + (.0032 + .0010 * cos(2 * pi * u * n)) * max(0, v - .5) * 2) * min(1, v * 2 + .02) * sin(-2 * pi * u), .0062 * (1 - max(0, v - .5) * 2)))
        thin(crown, 84, 6, .0006, ("tin", "buttonred", "sign", "brass", "tin", "buttonred", "tin")[k], X, grid=(9, [0, .5, 1]), bevel=0)
    # a tin car with its key
    C = T @ at(.066, .010, .0012, rz=radians(-62)) @ M.Scale(1.4, 4)
    box((.066, .029, .013), "toy", C @ at(0, 0, .0135), .005, 3)
    surf(lambda u, v: V((-.004 + (.0195 - .006 * v) * math.copysign(abs(cos(2 * pi * u)) ** .5, cos(2 * pi * u)), (.0125 - .0025 * v) * math.copysign(abs(sin(2 * pi * u)) ** .5, sin(2 * pi * u)), .019 + .013 * v)), 40, 6, .001, "ivory", C, lo=1.0)
    box((.0295, .0215, .0040), "buttonred", C @ at(-.004, 0, .0318), .0012)
    for x in (-.021, .021):
        for s in (-1, 1):
            lathe([(0, 0), (.0078, 0), (.0078, .004), (.004, .005), (0, .005)], "rubber", C @ at(x, s * .0125, .0078) @ (AY if s < 0 else AY.inverted()), 20, lo=8)
    for s in (-1, 1):
        lathe([(0, 0), (.0034, 0), (.0025, .003), (0, .003)], "chrome", C @ at(.033, s * .009, .0150) @ AX, 14, lo=False)
    pipe(C @ V((-.006, .014, .015)), C @ V((-.006, .027, .015)), .0018, "steel", 10, lo=4)
    bar((.016, .0016, .009), "brass", C @ at(-.006, .029, .015))
    # a comb with teeth out
    K = T @ at(-.042, -.024, .0040, rz=radians(12), rx=radians(3))
    bar((.104, .0100, .0034), "comb", K)
    for k in range(20):
        if k not in (6, 7, 13):
            bar((.0026 if k > 9 else .0034, .0190, .0022), "comb", K @ at(-.0495 + .0052 * k, -.0140, 0))
    # a jar of something red, its lid
    J = T @ at(-.092, .036, .0010)
    bind(to("TrayGlass", "tray"))
    lathe([(0, 0), (.0240, 0), (.0270, .003), (.0275, .046), (.0230, .055), (.0215, .058), (.0215, .066), (0, .066)], "clear", J, 40, lo=16)
    bind(to("Tray", "tray"), texel=1.6)
    lathe([(0, .003), (.0225, .003), (.0235, .006), (.0235, .036), (0, .037)], "preserve", J, 32, lo=14)
    lathe([(0, .0625), (.0245, .0625), (.0250, .0655), (.0240, .0730), (.0215, .0745), (.0195, .0730), (0, .0730)], "tin", J, 40, lo=16)
    thin(lambda u, v: V((.0281 * cos(2 * pi * (.55 + .4 * u)), .0281 * sin(2 * pi * (.55 + .4 * u)), .014 + .024 * v)), 20, 6, .0006, "paper", J, grid=(7, 1), bevel=0)
    # a light bulb
    B = T @ at(-.032, .030, .0235, rz=radians(35)) @ M.Rotation(radians(97), 4, "Y")
    lathe([(0, 0), (.0045, 0), (.0080, .004), (.0130, .006)] + [(.0130 + .0007 * (k % 2), .007 + .0020 * k) for k in range(8)] + [(.0130, .0245), (0, .0245)], "brass", B, 28, .0002, lo=9)
    for a, b in (((-.004, 0, .022), (-.009, 0, .052)), ((.004, 0, .022), (.009, 0, .052)), ((-.009, 0, .052), (.009, 0, .052))):
        pipe(B @ V(a), B @ V(b), .0011, "steel", 8, 0, lo=4)
    bind(to("TrayGlass", "tray"))
    lathe([(0, .024), (.0125, .024), (.0140, .032), (.0215, .046), (.0245, .058), (.0225, .070), (.0140, .0785), (0, .0810)], "clear", B, 40, 0, lo=14)
    bind(to("Tray", "tray"), texel=1.6)
    # a price without a number, clipped to the rim and hanging out over it
    P = T @ at(.052, -.0905, .021) @ M.Rotation(radians(10), 4, "X") @ M.Rotation(radians(5), 4, "Y")
    thin(lambda u, v: V(((2 * u - 1) * .0300, -.004 * sin(pi * v) * (2 * u - 1) - .002, -.050 + .052 * v)), 14, 12, .0010, "paper", P, grid=(4, 3), dn=.0006, bevel=.0002)
    box((.0200, .0050, .0160), "steel", P @ at(0, .0005, .001), .001)
    for k in range(2):
        surf(lambda u, v: V((-.018 + .036 * u, -.004 * sin(pi * (.26 + .2 * k)) * (1.2 * u - .6) - .0024, -.036 + .010 * k + .0022 * v)), 6, 1, .0003, "ghost", P, bevel=0, lo=False)


# --------------------------------------------------------------------------- what it rolls on, its back

def castors():
    bind(STILL, texel=.7)
    box((.560, .480, .012), "rusty", at(0, 0, .192), .003)
    for s in (-1, 1):
        box((.034, .470, .022), "rusty", at(s * .160, 0, .178), .003)
    for k, p in enumerate(WHEELS):
        s = 1 if p.x > 0 else -1
        bind(STILL)
        X = M.Translation(p)
        lathe([(0, .090), (.024, .090), (.027, .094), (.027, .102), (.020, .108), (0, .108)], "steel", X @ at(0, .026, 0), 28)
        box((.070, .070, .005), "steel", X @ at(0, .020, .1085), .001)
        for t in (-1, 1):                                           # the fork: two pressed cheeks that lean back to the swivel
            def f(u, v):
                y = .026 * v ** 1.4 + (.0110 + .0160 * v) * (2 * u - 1)
                return V((t * (.0275 - .004 * v), t * y * (1 if .02 < v else .85) + (0 if t > 0 else .052 * v ** 1.4), -.012 + .108 * v))
            thin(f, 10, 16, .003, "rusty" if k == 1 else "chrome", X, grid=(3, 4), dn=.0006, bevel=.0008)
        box((.050, .052, .005), "rusty" if k == 1 else "chrome", X @ at(0, .024, .092), .002)
        pipe(p - V((.034, 0, 0)), p + V((.034, 0, 0)), .0050, "steel", 14)
        bolts([(p + V((e * .033, 0, 0)), LEFT) for e in (-1, 1)], "rusty", None, .0085, .006)
        bind(to(f"AccentWheel{k}", f"wheel{k}"), texel=1.2)
        Y = X @ (LEFT if s > 0 else RIGHT)
        r = WHEEL_R
        tread = [(r * .72, -.0125), (r * .84, -.0165), (r * .95, -.0140), (r, -.0060), (r, .0060), (r * .95, .0140), (r * .84, .0165), (r * .72, .0125)]
        sheet(lambda u, v: _round(tread, u, v), 72, 28, .003, "tyre", (28, [i / 7 for i in range(8)]), X=Y, dn=.0006)
        lathe([(0, -.018), (.017, -.018), (.018, -.010), (.026, -.006), (r * .60, -.005), (r * .66, -.011), (r * .74, -.012), (r * .74, .012), (r * .66, .011), (r * .60, .005),
               (.026, .006), (.018, .010), (.017, .018), (0, .018)], ("cast", "cast", "other", "cast")[k], Y, 48, lo=24)
        for i in range(5):                                          # (holes in the disc: they show that it turns)
            a = 2 * pi * i / 5 + .4 * k
            for e in (-1, 1):
                lathe([(0, 0), (.0075, 0), (.0075, .0012), (0, .0012)], "tar", Y @ at(.036 * cos(a), .036 * sin(a), e * .0050 - .0006), 20, 0, lo=False)
        if k == 2:                                                  # string and hair wound round the hub
            for i in range(5):
                loop([Y @ V(((.0215 + .001 * i) * cos(t), (.0215 + .001 * i) * sin(t), -.012 + .0035 * i + .002 * sin(t))) for t in np.linspace(0, 2 * pi, 14)[:-1]], "cable", .0015)


def behind():
    bind(STILL)
    # the back cover: a sheet on wing nuts, bellied
    lo, hi, w = .300, .880, .205
    g = lambda u, v: -inside((2 * u - 1) * w, (2 * v - 1) * (hi - lo) / 2, (0, 0), (w - .001, (hi - lo) / 2 - .001), .016)
    f = lambda u, v: V(((1 - 2 * u) * w, D + .004 + .007 * sin(pi * u) * sin(pi * v) - .014 * bump((1 - 2 * u) * w - .08, .07) * bump(lo + (hi - lo) * v - .56, .08), lo + (hi - lo) * v))
    plate(f, 80, 100, .002, "tin", g=g, dn=.0014, bevel=.0008, tris=260)
    for x, z in ((-.19, .32), (.19, .32), (-.19, .59), (.19, .86), (-.19, .86)):
        lathe([(0, 0), (.0100, 0), (.0100, .002), (.0055, .003), (.0055, .010), (0, .011)], "brass", at(x, D + .004, z) @ AY.inverted(), 20)
        box((.026, .003, .010), "brass", at(x, D + .012, z, ry=R.uniform(-1, 1)), .001)
    # the condenser's grille and its fan
    F = at(-.085, D, 1.240) @ AY.inverted()
    loop([F @ V((.102 * cos(t), .102 * sin(t), .003)) for t in np.linspace(0, 2 * pi, 49)[:-1]], "steel", .0062)
    lathe([(0, .0005), (.0980, .0005), (.0980, .0015), (0, .0015)], "tar", F, 48, lo=28)
    for k in range(4):
        surf(lambda u, v: V(((.018 + .070 * u) * cos(.9 * v - .45), (.018 + .070 * u) * sin(.9 * v - .45), .0025 + .0045 * v)), 8, 8, .001, "tin", F @ M.Rotation(pi / 2 * k + .3, 4, "Z"), lo=False)
    for r in (.030, .052, .075):
        loop([F @ V((r * cos(t), r * sin(t), .0125)) for t in np.linspace(0, 2 * pi, 33)[:-1]], "steel", .0022)
    for k in range(3):
        a = pi * k / 3 + .3
        wire([[F @ V((s * .102 * cos(a), s * .102 * sin(a), .0110)) for s in (-1, -.5, 0, .5, 1)]], "steel", .0026)
    lathe([(0, .008), (.016, .008), (.016, .014), (0, .015)], "steel", F, 24, lo=False)
    # its cord, wound on two hooks, the plug hanging
    x0, z0, y = .150, 1.260, D + .017
    for k in range(5):
        h, w2 = .100 + .004 * k, .046 + .003 * (k % 2)
        wire([[V((x0 + w2 * math.copysign(abs(sin(t)) ** .7, sin(t)), y + .004 * (k % 2) + .002 * k, z0 + h * math.copysign(abs(cos(t)) ** .8, cos(t)))) for t in np.linspace(0, 2 * pi, 17)]], "cable", .0043, 3)
    for z, e in ((z0 + .100, .016), (z0 - .100, -.016)):
        wire([[V((x0, D - .004, z - e * .3)), V((x0, D + .036, z - e * .3)), V((x0, D + .040, z + e))]], "steel", .0045)
    wire([[V((x0 - .046, y + .010, z0 + .02)), V((x0 - .052, y + .012, z0 - .10)), V((x0 - .040, y + .010, z0 - .185))]], "cable", .0043)
    P = at(x0 - .040, y + .010, z0 - .183) @ M.Rotation(pi, 4, "X")
    lathe([(0, 0), (.007, 0), (.010, .012), (.0185, .020), (.0185, .034), (.015, .037), (0, .037)], "knob", P, 28)
    for s in (-.0095, .0095):
        pipe(P @ V((s, 0, .036)), P @ V((s, 0, .055)), .0026, "brass", 10)
    wire([[V((x0 + .046, y + .006, z0 - .04)), V((x0 + .062, y + .004, z0 - .16)), V((x0 + .066, D + .014, .960)), V((x0 + .060, D + .012, .925)), V((x0 + .050, D - .010, .915))]], "cable", .0043)
    lathe([(0, 0), (.013, 0), (.013, .005), (.008, .010), (0, .010)], "knob", at(x0 + .050, D, .915) @ AY.inverted(), 20)
    # the water inlet, cut off, a rag of a hose still clamped on it
    lathe([(0, 0), (.017, 0), (.017, .006), (.011, .008), (.011, .026), (0, .026)], "brass", at(-.215, D, .960) @ AY.inverted(), 24)
    hose([(-.215, D + .020, .960), (-.215, D + .050, .955), (-.216, D + .062, .920), (-.219, D + .056, .860), (-.224, D + .050, .800)], .0120)
    lathe([(.0125, 0), (.0150, 0), (.0150, .009), (.0125, .009)], "steel", at(-.215, D + .018, .960) @ AY.inverted(), 24, lo=10)


def baked_with(p):
    """What moves over something is not baked with it; what is far apart goes together."""
    return {"Body": "still", "ArmLower": "lower", "Tray": "tray"}.get(str(p.bind), "moving")


# --------------------------------------------------------------------------- how far it all goes (VendorSway: the same numbers)

YAW, NOD_DOWN, NOD_UP = 75, 7, 14               # the horn, degrees (MaxYaw, MaxNodDown, MaxNodUp)
AHEAD, UP = (.352, .565), (.860, 1.120)         # where the wrist goes: before the middle, over the floor (HandNear, HandFar, HandLow, HandHigh)
UP_FAR = .980                                   # the lowest at its farthest, in between along a line: lower the arm comes up through the tray (HandLowFar)
LEVEL = 6                                       # the tray is held level as the cabinet rocks (MaxLean)
FLAP = 38                                       # it opens (MaxFlap)
RATTLE = .0008                                  # the glass goes about on its rinser, metres (MaxRattle)


def check(c):
    near = lambda p, r: lambda q: (q - p).length < r
    about_x = lambda p, r: lambda q: math.hypot(q.y - p.y, q.z - p.z) < r
    for yaw in range(-YAW, YAW + 1, 15):
        for nod in (-NOD_UP, 0, NOD_DOWN):
            X = M.Translation(HORN) @ M.Rotation(radians(yaw), 4, "Z") @ M.Rotation(radians(nod), 4, "X") @ M.Translation(-HORN)
            c.cut("talks", "Horn", X, ("Body", "Tray", "Eye"), near(HORN, .050))
    flatly = lambda p: V((0, p.y, p.z))
    s, e, w = map(flatly, (SHOULDER, ELBOW, WRIST))
    long, fore = (e - s).length, (w - e).length
    turn = lambda a, b: math.degrees(math.atan2(b.z, -b.y) - math.atan2(a.z, -a.y)) * -1        # (about x, the front going down: over 0)
    for ahead in np.linspace(*AHEAD, 6):
        for up in np.linspace(UP[0] + (UP_FAR - UP[0]) * (ahead - AHEAD[0]) / (AHEAD[1] - AHEAD[0]), UP[1], 6):
            hand = V((0, -ahead, up))
            d = hand - s
            k = (long ** 2 - fore ** 2 + d.length ** 2) / (2 * d.length)
            side = V((0, d.z, -d.y)).normalized()                   # (the elbow hangs below the line to the hand)
            side = -side if side.z > 0 else side
            elbow = s + d.normalized() * k + side * math.sqrt(max(0, long ** 2 - k * k))
            U = c.about(SHOULDER, turn(e - s, elbow - s), "X")
            L = M.Translation(elbow - e) @ c.about(ELBOW, turn(w - e, hand - elbow), "X")
            c.cut("offers", "ArmUpper", U, ("Body", "AccentWheel0", "AccentWheel2"), about_x(SHOULDER, .045))
            c.cut("offers", "ArmLower", L, ("Body",))
            for lean in (-LEVEL, 0, LEVEL):
                T = M.Translation(hand - w) @ c.about(WRIST, lean, "X")
                for part in ("Tray", "TrayGlass"):
                    c.cut("offers", part, T, ("Body", "Flap"))
                    c.cut("offers", part, T, {"ArmUpper": U})
                    c.cut("offers", part, T, {"ArmLower": L}, about_x(WRIST, .035))
    for a in np.linspace(0, FLAP, 5):
        c.cut("claps", "Flap", c.about(FLAP_AT, a, "X"), ("Body",), about_x(FLAP_AT, .016))        # (its hinge lies in the lip of the cup)
    for x, y in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        c.cut("rattles", "Glass", M.Translation((x * RATTLE, y * RATTLE, 0)), ("Body",), lambda q: q.z < GLASS_AT.z + .004)
    for k, hub in enumerate(WHEELS):
        for a in range(0, 360, 20):
            c.cut("rolls", f"AccentWheel{k}", c.about(hub, a, "X"), ("Body",), about_x(hub, .020))


def build():
    kit.PARTS.clear()
    R.seed(11)
    materials()
    group("Salesman")
    shell()
    sides()
    face()
    eye()
    niche()
    coins()
    door()
    belt()
    works()
    garland()
    horn()
    arm()
    goods()
    castors()
    behind()
