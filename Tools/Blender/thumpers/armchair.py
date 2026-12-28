"""The thumper: a torn leather club armchair on eight steel legs that end in felt piano hammers. Front is -y, its left +x, metres; z = 0
is the floor.

It smothers the sound round it, so all that could make a noise on it is wrapped, stuffed or belted: felt under the split leather, a
quilted blanket on its right arm, its motor in a sleeve of felt. What the game moves: the legs' thighs (AccentLeg<k>Upper) and shins
(AccentLeg<k>Lower), about the hips and the knees that joints(k) gives; 0-3 stand at x < 0 from front to back, 4-7 at x > 0.
A side's legs stand in two pairs, 0 and 1, 2 and 3: a pair steps together (in turns with the other pair, crosswise to the other side),
so two hammers near each other never step past one another, and the room between the pairs is a step at a run."""
import math
import random
from math import cos, pi, radians, sin

import bmesh
import numpy as np
from mathutils import Matrix as M, Vector as V, noise as N

from guards import kit
from guards.kit import AX, AY, MT, at, bind, bolts, box, flat, frm, group, lathe, mat, motor, nd, pipe, principled, spline, wire
from nurses.stuff import bar, bump, plate, prof, to
from workers.truck import inside, loop

NAME = "Thumper"
SIZE = 1.0
STILL = to("Body", "body")
R = random.Random(23)

# (its legs from front to back: the hip along y, how far out the knee is, the foot's x and y)
# (the same joints are in Scripts/Core/Enemies/ArmchairSway.cs: its tests walk them)
LEGS = ((-.405, .685, .665, -.630), (-.160, .705, .685, -.350), (.160, .705, .685, .310), (.405, .685, .665, .610))
HIP_X, HIP_Z, KNEE_Z = .420, .306, .530

BACK = at(0, .165, .545, rx=-radians(15))       # the back's own frame: x across, z up along it, -y its face
CREST, ROLL_R, DEEP = .585, .062, .085          # where the back begins to roll over, that roll's radius, the back's thickness
DX, DZ, TOP_ROW = .148, .098, .500              # the buttons: across, between the rows, where the last row lies
ARM, ARM_R = V((.345, 0, .795)), .085           # an arm's roll
ARM_Y = (-.428, .300)
SEAT, SEAT_H = V((0, -.138, 0)), (.262, .318)
EYE_AT, EYE_H = V((.030, -.4215, .4490)), (.070, .0082)


# --------------------------------------------------------------------------- materials

def grain(m, scale, deep, crease=0.0, fibres=False):
    """Over a material's own bump: a hide's pores (cells) and its crazed creases, or a felt's fibres."""
    t = m.node_tree
    b = principled(m)
    under = b.inputs["Normal"].links[0].from_socket
    co = nd(t, "TexCoord").outputs["Object"]
    for s, d in ((scale, deep), (scale * .19, crease)):
        if not d:
            continue
        if fibres:
            n = nd(t, "TexNoise")
            n.inputs["Detail"].default_value, n.inputs["Distortion"].default_value = 4, 2.5
            out = n.outputs[0]
        else:
            n = nd(t, "TexVoronoi", feature="DISTANCE_TO_EDGE")
            r = nd(t, "MapRange")
            r.inputs[2].default_value = .16
            t.links.new(n.outputs["Distance"], r.inputs[0])
            out = r.outputs[0]
        n.inputs["Scale"].default_value = s
        bent, add = nd(t, "TexNoise"), nd(t, "VectorMath", operation="MULTIPLY_ADD")
        bent.inputs["Scale"].default_value, bent.inputs["Detail"].default_value = s * .35, 3
        add.inputs[1].default_value = (1.6 / s,) * 3
        t.links.new(co, bent.inputs["Vector"])
        t.links.new(bent.outputs["Color"], add.inputs[0])
        t.links.new(co, add.inputs[2])
        t.links.new(add.outputs[0], n.inputs["Vector"])
        bp = nd(t, "Bump")
        bp.inputs["Strength"].default_value, bp.inputs["Distance"].default_value = .8, d
        t.links.new(out, bp.inputs["Height"])
        t.links.new(under, bp.inputs["Normal"])
        under = bp.outputs[0]
    t.links.new(under, b.inputs["Normal"])


def soiled(m, z0, z1, colour):
    """What the floor leaves on a material: all of it at the height z0, nothing at z1."""
    t = m.node_tree
    b = principled(m)
    old = b.inputs["Base Color"].links[0].from_socket
    co = nd(t, "TexCoord").outputs["Object"]
    sep, n, add, r, mix = nd(t, "SeparateXYZ"), nd(t, "TexNoise"), nd(t, "Math", operation="MULTIPLY_ADD"), nd(t, "MapRange"), nd(t, "Mix", data_type="RGBA")
    n.inputs["Scale"].default_value = 45
    t.links.new(co, sep.inputs[0])
    t.links.new(co, n.inputs["Vector"])
    t.links.new(n.outputs[0], add.inputs[0])
    add.inputs[1].default_value = (z1 - z0) * .9
    t.links.new(sep.outputs[2], add.inputs[2])
    t.links.new(add.outputs[0], r.inputs[0])
    for i, v in enumerate((z0 + (z1 - z0) * .45, z1 + (z1 - z0) * .45, .92, 0)):
        r.inputs[i + 1].default_value = v
    t.links.new(r.outputs[0], mix.inputs[0])
    t.links.new(old, mix.inputs[6])
    mix.inputs[7].default_value = (*colour, 1)
    t.links.new(mix.outputs[2], b.inputs["Base Color"])


def materials():
    kit.materials()
    felt = dict(base=(.150, .146, .138), rough=.96, under=(.20, .19, .175), bare=0, edge=.25, dirt=1.0, second=(.082, .078, .071), cover=.47, scale=1.5, bump=.9)
    own = dict(
        hide=dict(base=(.0190, .0172, .0165), rough=.52, under=(.135, .086, .054), bare=0, edge=.95, dirt=1.0, second=(.066, .054, .044), cover=.462, scale=1.5, bump=.55),
        hide2=dict(base=(.034, .025, .019), rough=.60, under=(.15, .095, .058), bare=0, edge=.9, dirt=1.0, second=(.060, .044, .032), cover=.455, bump=.4),
        piping=dict(base=(.024, .019, .016), rough=.42, under=(.16, .095, .055), bare=0, edge=.5, dirt=.8, bump=.3),
        felt=felt, feltd=felt,
        plate=dict(base=(.040, .058, .070), rough=.42, under=(.27, .26, .25), edge=1.0, dirt=1.2, second=(.030, .036, .040), cover=.45, rust=.60, bump=.35),
        iron=dict(base=(.075, .072, .070), rough=.50, metal=.75, under=(.36, .35, .33), edge=1.0, dirt=1.2, second=(.066, .048, .036), cover=.46, rust=.62, bump=.5),
        brass=dict(base=(.30, .185, .072), rough=.38, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.1, rust=.06),
        quilt=dict(base=(.112, .104, .066), rough=.93, under=(.20, .185, .14), bare=0, edge=.5, dirt=1.2, second=(.070, .062, .042), cover=.45, scale=1.4, bump=.6, weave=True),
        jute=dict(base=(.200, .148, .088), rough=.95, under=(.26, .20, .13), bare=0, edge=.4, dirt=1.3, second=(.120, .086, .050), cover=.45, scale=2, bump=.7, weave=True),
        string=dict(base=(.30, .27, .21), rough=.95, under=(.22, .20, .16), bare=0, edge=.2, dirt=1.1, bump=.5),
        spring=dict(base=(.20, .185, .17), rough=.42, metal=.85, under=(.42, .40, .37), edge=.6, dirt=.9, rust=.55, bump=.2),
        crate=dict(base=(.078, .056, .036), rough=.8, under=(.17, .125, .08), bare=0, edge=.8, dirt=1.4, second=(.040, .031, .022), cover=.47, bump=.7),
        turned=dict(base=(.085, .042, .021), rough=.38, under=(.25, .17, .10), bare=0, edge=1.0, dirt=1.1, second=(.040, .022, .013), cover=.49, bump=.3))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    grain(MT["hide"], 520, .00030, .00040)
    grain(MT["hide2"], 520, .00030, .00030)
    for m in ("felt", "feltd"):
        grain(MT[m], 420, .0022, 0, True)
    soiled(MT["feltd"], .0, .105, (.026, .021, .016))
    MT["fibre"] = flat("fibre", (.135, .130, .120), 1.0)
    MT["lit"] = flat("lit", (.05, .04, .02), .12)
    b = principled(MT["lit"])
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (1, .47, .022, 1), 1.7


# --------------------------------------------------------------------------- helpers

def normal(f, u, v, e=.003):
    a, b, c, d = f(min(1, u + e), v), f(max(0, u - e), v), f(u, min(1, v + e)), f(u, max(0, v - e))
    n = (a - b).cross(c - d)
    return n.normalized() if n.length > 1e-12 else V((0, 0, 1))


def raised(f, h):
    """The skin f moved out along its normals by h(u, v)."""
    return lambda u, v: f(u, v) + normal(f, u, v) * h(u, v)


def rough(p, s, a):
    return a * N.noise(V(p) * s)


def torn(x, y, holes, seed=0.0):
    """How far a point is outside the ragged holes (x0, y0, x1, y1, r): rips from one point to another, r wide."""
    best = 9.0
    for x0, y0, x1, y1, r in holes:
        dx, dy = x1 - x0, y1 - y0
        L = dx * dx + dy * dy
        t = max(0, min(1, ((x - x0) * dx + (y - y0) * dy) / L)) if L else 0
        best = min(best, math.hypot(x - x0 - dx * t, y - y0 - dy * t) - r * (1 - .55 * t))
    p = V((x, y, seed))
    return best + rough(p, 28, .016) + rough(p, 85, .008)


def curl(g, a=.009, w=.011):
    """How a torn hide's edge stands up."""
    return a * math.exp(-max(0, g) / w)


def way(P, n=16):
    """The points P joined smoothly: the place at the share t of the length."""
    P = [V(p) for p in P]
    k = len(P) - 1
    C = [spline(P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, k)], j / n) for i in range(k) for j in range(n)] + [P[-1]]
    s = np.concatenate([[0], np.cumsum([(b - a).length for a, b in zip(C, C[1:])])])

    def f(t):
        x = min(max(t, 0), 1) * s[-1]
        i = min(int(np.searchsorted(s, x, "right")) - 1, len(C) - 2)
        return C[i].lerp(C[i + 1], (x - s[i]) / max(1e-9, s[i + 1] - s[i]))
    f.length = float(s[-1])
    return f


def ribbon(P, side, out, wd, m, th=.0035, n=12, dn=.0008, wave=0.0):
    """A strap along the points P, `side` across it, its face to `out` where it begins."""
    w, side = way(P), V(side).normalized()
    if side.cross(w(.06) - w(0)).dot(V(out)) < 0:
        side = -side

    def f(u, v):
        return w(v) + side * ((u - .5) * wd + wave * sin(9 * v))
    return plate(f, 4, max(24, int(w.length / .008)), th, m, None, None, dn, .0008, grid=(1, n), back=1)


def nails(pts, r=.0058, m="brass"):
    """Upholstery nails: (where, which way it looks)."""
    bm = bmesh.new()
    for p, n in pts:
        if R.random() < .05:                                        # (some are lost)
            continue
        X = M.Translation(V(p)) @ V(n).to_track_quat("Z", "Y").to_matrix().to_4x4()
        k = r * R.uniform(.92, 1.06)
        rings = [[bm.verts.new(X @ V((k * a * cos(2 * pi * i / 12), k * a * sin(2 * pi * i / 12), k * h))) for i in range(12)] for a, h in ((1, -.15), (.96, .15), (.75, .42), (.40, .58))]
        for a, b in zip(rings, rings[1:]):
            for i in range(12):
                bm.faces.new((a[i], a[(i + 1) % 12], b[(i + 1) % 12], b[i]))
        bm.faces.new(rings[-1])
    kit.put(bm, m, None, 0, 60)


def even(P, step):
    """Points along a line, a step apart, with the way it goes there."""
    P = [V(p) for p in P]
    s = np.concatenate([[0], np.cumsum([(b - a).length for a, b in zip(P, P[1:])])])
    n = max(1, round(s[-1] / step))
    out = []
    for x in np.linspace(0, s[-1], n + 1):
        i = min(int(np.searchsorted(s, x, "right")) - 1, len(P) - 2)
        out.append(P[i].lerp(P[i + 1], (x - s[i]) / max(1e-9, s[i + 1] - s[i])))
    return out


def fuzz(f, n, m="fibre", keep=None, long=(.012, .034), lift=.45, r=.00024):
    """Loose fibres on a felt's skin."""
    out = []
    for _ in range(n * 6):
        if len(out) == n:
            break
        u, v = R.uniform(.01, .99), R.uniform(.01, .99)
        if keep and not keep(u, v):
            continue
        p, o = f(u, v), normal(f, u, v)
        a = (lambda q: q - o * q.dot(o))(V((R.gauss(0, 1), R.gauss(0, 1), R.gauss(0, 1)))).normalized()
        L, turn = R.uniform(*long) / 5, R.uniform(-1.1, 1.1)         # (matted: each curls round, and comes back down)
        q = p - o * .001
        curled = [q]
        for i in range(5):
            q = q + (a * cos(turn * i) + o.cross(a) * sin(turn * i) + o * lift * (1.1 - .5 * i) * R.uniform(.5, 1.5)) * L
            curled.append(q)
        out.append(curled)
    wire(out, m, r, 3, lo=False)


def wad(c, size, seed, m="felt", X=None, grid=(9, 6), rag=.24, hairs=60):
    """A lump of stuffing pulled out of a tear."""
    c, X = V(c), X or M()

    def f(u, v):
        a, h = 2 * pi * (u % 1), pi * (v - .5)
        d = V((cos(a) * cos(h), sin(a) * cos(h), sin(h)))
        k = 1 + N.noise(d * 1.6 + V((seed, 0, 0))) * rag * 1.6 + N.noise(d * 4.2 + V((0, seed, 0))) * rag * .9 + abs(N.noise(d * 8 + V((0, 0, seed)))) * rag * .75 + N.noise(d * 20 + V((0, 0, seed))) * rag * .14
        return X @ (c + V((d.x * size[0], d.y * size[1], d.z * size[2])) * k)
    plate(f, 72, 46, .002, m, None, None, 0, 0, grid=grid, rim=False, reach=.013)
    if hairs:
        fuzz(f, hairs * 2, long=(.014, .040), lift=.9)
    return f


def coiled(X, r0, r1, h, turns, m="spring", wr=.0026):
    """A seat's spring along the local z, its waist narrow."""
    n = int(turns * 12)
    pts = []
    for i in range(n + 1):
        t = i / n
        r = r0 + (r1 - r0) * abs(2 * t - 1) ** 1.4
        a = 2 * pi * turns * t
        pts.append(X @ V((r * cos(a), r * sin(a), h * min(1, max(0, (t - .06) / .88)))))
    wire([pts], m, wr, 3, tol=.0038)


# --------------------------------------------------------------------------- the back

def _section(n=5.0, w=.345, d=DEEP):
    """Across the back from its one edge over the face to the other: x (-1..1) and how far out of the core (0..1), by the length."""
    P = []
    for t in np.linspace(pi, 0, 401):
        c, s = cos(t), sin(t)
        k = (abs(c) ** n + abs(s) ** n) ** (-1 / n)
        P.append((c * k, s * k))
    P = np.array(P)
    s = np.concatenate([[0], np.cumsum(np.hypot(np.diff(P[:, 0]) * w, np.diff(P[:, 1]) * d))])
    return s / s[-1], P[:, 0], P[:, 1], float(s[-1])


_SU, _SX, _SY, ACROSS = _section()
ROLL_L = ROLL_R * radians(245)
UP = CREST + ROLL_L                             # the way up the face and over the roll
WIDE = ((-.02, .318), (.15, .330), (.35, .356), (.50, .378), (CREST, .386), (.75, .380), (UP, .372))


def crest(x, z):
    """How much lower the back's edge is off its middle."""
    k = min(1, max(0, z / CREST))
    return .060 * k * k * (abs(x) / .38) ** 2.4


def puff(a, b):
    """The buttoned stuffing: a, b metres across and up; folds run from button to button, and over the crest straight up."""
    c = (b - TOP_ROW) / (2 * DZ) if b < TOP_ROW else 0.0
    s, t = a / DX + c, a / DX - c
    h = .033 * (abs(sin(pi * s)) * abs(sin(pi * t))) ** .50
    s0, t0 = round(s), round(t)
    if b > TOP_ROW:
        r = math.hypot(a - round(a / DX) * DX, b - TOP_ROW)
        h *= 1 - .45 * min(1, (b - TOP_ROW) / .20)
    else:
        r = math.hypot(a - (s0 + t0) / 2 * DX, b - TOP_ROW - (s0 - t0) * DZ)
    h = h * min(1, r / .030) ** .7 + .012 * min(1, r / .050)        # a fold is deepest at its ends
    turn = math.atan2(b, a - .3 * b)
    return h - .011 * bump(r, .014) + .0034 * sin(turn * 17 + 3 * sin(turn * 5) + 25 * r) * bump(r - .036, .022)


def back_skin(u, v, stuffed=1.0, off=0.0):
    b = v * UP
    cx, cy = float(np.interp(u, _SU, _SX)), float(np.interp(u, _SU, _SY))
    if b < CREST:
        face, core = V((0, 0, b)), V((0, prof(((0, DEEP), (.42, DEEP), (CREST, ROLL_R)), b)[0], b))
    else:
        t = pi - (b - CREST) / ROLL_R
        core = V((0, ROLL_R, CREST))
        face = core + V((0, cos(t), sin(t))) * ROLL_R
    w, = prof(WIDE, b)
    out = (face - core).normalized()
    a = (u - .5) * ACROSS
    k = max(0, min(1, (cy - .55) / .40)) * min(1, max(0, (UP - b) / .05))
    h = stuffed * k * (puff(a, b) - .020) + off - .010 * bump(math.hypot(a - .04, b - .16), .12)
    h += .0016 * N.noise(V((a * 14, b * 14, 3))) + .0016 * (1 - k) * sin(b * 95 + 3 * sin(9 * b)) * (1 if b < CREST else .4)
    p = core + (face - core) * cy + out * h * min(1, cy * 1.5)
    x = w * cx * (1 + h * .35)
    return BACK @ V((x, p.y, p.z - crest(x, min(b, CREST))))


BACK_HOLES = ((.215, .605, .262, .560, .032), (-.315, .420, -.290, .530, .026), (-.075, .335, -.060, .285, .004), (-.215, .165, -.140, .110, .030))


def back_tear(u, v):
    return torn((u - .5) * ACROSS, v * UP, BACK_HOLES, 2.0)


def patch(f, u0, u1, v0, v1):
    return lambda u, v: f(u0 + (u1 - u0) * u, v0 + (v1 - v0) * v)


def on_back(a, b):
    u, v = a / ACROSS + .5, b / UP
    return back_skin(u, v), normal(back_skin, u, v)


def back():
    bind(STILL)
    plate(raised(back_skin, lambda u, v: curl(back_tear(u, v))), 210, 200, .0034, "hide", None, back_tear, .0004, .0008, tris=1900, reach=.0074)
    for x0, y0, x1, y1, r in BACK_HOLES:                             # the felt under its tears
        a0, a1, b0, b1 = min(x0, x1) - r - .035, max(x0, x1) + r + .035, min(y0, y1) - r - .035, max(y0, y1) + r + .035
        under = patch(lambda u, v: back_skin(u, v, .7), a0 / ACROSS + .5, a1 / ACROSS + .5, b0 / UP, b1 / UP)
        lump = lambda u, v, f=under: f(u, v) - normal(f, u, v) * (.010 - .030 * bump(math.hypot(u - .5, v - .5), .24)) + V((rough(f(u, v), 60, .010),) * 3)
        plate(lump, 40, 40, .002, "felt", None, None, 0, 0, grid=(5, 5), rim=False, reach=.010)
        fuzz(lump, 420, lift=1.0, keep=lambda u, v: math.hypot(u - .5, v - .5) < .33)
    # the buttons: covered with the same hide; two are gone, their twine is left
    row = 0
    for b in (TOP_ROW - DZ * k for k in range(5)):
        xs = [i * DX for i in range(-2, 3)] if row % 2 == 0 else [(i + .5) * DX for i in range(-2, 2)]
        for a in xs:
            p, n = on_back(a, b)
            X = M.Translation(p + n * .005) @ n.to_track_quat("Z", "Y").to_matrix().to_4x4()
            if (row, round(a, 2)) in ((1, .07), (3, -.22)):
                wire([[X @ V((.002, 0, -.004)), X @ V((.004, .003, .010)), X @ V((.012, -.002, .012)), X @ V((.018, -.022, .008))]], "string", .0011, lo=False)
                continue
            lathe([(0, -.005), (.0125, -.005), (.0138, .000), (.0122, .0050), (.0070, .0080), (0, .0088)], "hide2", X, 24, lo=6)
        row += 1
    for a, b, size, seed in ((-.300, .485, (.040, .030, .055), 31), (.245, .575, (.042, .026, .030), 32), (-.185, .130, (.055, .030, .034), 33)):
        p, n = on_back(a, b)
        wad(p + n * .004, size, seed, grid=(11, 7), hairs=300)
    # a spring has worked through the tear under the crest
    p, n = on_back(.228, .592)
    coiled(M.Translation(p - n * .02) @ (n + V((.35, 0, .1))).to_track_quat("Z", "Y").to_matrix().to_4x4(), .013, .020, .075, 4.5)
    # the outside of the back: a flat hide nailed on, split along its left where the frame shows
    holes = ((.140, .310, .185, .130, .046), (-.20, .42, -.12, .455, .010))
    rear = lambda u, v: (lambda b: (lambda x: BACK @ V((x, .083 + .004 * sin(9 * x + 5 * b) + rough((x, b, 0), 9, .008), b - crest(x, max(0, b)))))((1 - 2 * u) * (prof(WIDE, b)[0] - .010)))(-.115 + .665 * v)
    tear = lambda u, v: torn((1 - 2 * u) * .36, -.115 + .665 * v, holes, 6.0)
    plate(raised(rear, lambda u, v: curl(tear(u, v), .014, .016)), 130, 130, .0034, "hide2", None, tear, .0006, .0008, tris=400, back=.2, reach=.0074)
    sewn = lambda u, v: rear(.60 + .20 * u + .02 * v, .60 + .16 * v - .02 * u) + BACK.to_3x3() @ V((0, .0040 + .003 * sin(9 * u + 4 * v), 0))
    plate(sewn, 40, 40, .004, "quilt", None, None, .0010, .001, grid=(4, 4))
    for a, b in [(k / 9, e) for k in range(10) for e in (0, 1)] + [(e, k / 8) for k in range(1, 8) for e in (0, 1)]:
        p, q = sewn(a + (.5 - a) * .11 * (b in (0, 1) and .6 or 1), b + (.5 - b) * .14), sewn(a, b) + (sewn(a, b) - sewn(a + (.5 - a) * .15, b + (.5 - b) * .15)) * .55
        o = BACK.to_3x3() @ V((0, 1, 0))
        wire([[p - o * .004, p + o * .0016, q + o * .0008, q - o * .006]], "string", .0011, lo=False)
    border = [rear(.012, k / 40) for k in range(41)] + [rear(k / 40, .985) for k in range(1, 40)] + [rear(.988, 1 - k / 40) for k in range(41)]
    nails([(p, BACK.to_3x3() @ V((0, 1, 0))) for p in even(border, .024)])
    for s in (-1, 1):                                               # piping down its edges
        wire([[BACK @ V((s * (prof(WIDE, b)[0] + .001), .083, b - crest(prof(WIDE, b)[0], max(0, b)))) for b in np.linspace(-.10, .55, 14)]], "piping", .0055, 4)
    # in the hole: laths, webbing, springs on their twine, felt
    for x in (.075, .245):
        box((.034, .022, .50), "wood", BACK @ at(x, .058, .20), .003)
    for z in (.100, .235, .360):
        ribbon([BACK @ V((x, .064 + .004 * sin(30 * x), z + .01 * x)) for x in (.05, .12, .19, .26)], BACK.to_3x3() @ V((0, 0, 1)), (0, 1, .2), .036, "jute", .0022, 5)
    for x, z in ((.160, .165), (.155, .295)):
        coiled(BACK @ at(x, .012, z) @ M.Rotation(-pi / 2, 4, "X"), .020, .031, .055, 4)
    wad((.205, .040, .075), (.050, .035, .060), 4, X=BACK, grid=(12, 8), hairs=160)
    wad((.110, .035, .375), (.045, .028, .030), 9, X=BACK, hairs=90)


# --------------------------------------------------------------------------- the arms

INNER = .250                                    # up the arm's inner face before the roll begins
ARM_L = INNER + ARM_R * radians(278)


def arm_skin(s, u, v, off=0.0):
    """u from its back to its front, v from the seat up the inside, over the roll and under it."""
    q = u / .93
    y = ARM_Y[1] + (ARM_Y[0] + .020 - ARM_Y[1]) * min(1, q)
    e = 0.0
    if u > .93:
        t = (u - .93) / .07 * pi / 2
        y, e = y - .020 * sin(t), .030 * (1 - cos(t))
    b = v * ARM_L
    if y > .15 and b < INNER:                                       # (inside, it ends before the outside of the back)
        y = .15 + (y - .15) * (.080 + .268 * b) / .150
    front = bump(y - ARM_Y[0], .050)
    r = ARM_R + .004 * sin(7 * y + s) + .004 * bump(y + .30, .12) + off - e
    r += .0016 * N.noise(V((y * 16, b * 16, 5 * s)))
    if b < INNER:
        k = b / INNER
        x, z = ARM.x - ARM_R, .545 + k * (ARM.z - .545)
        d = -.012 * bump(k - .55, .30) + off - e + .003 * sin(26 * y + 4 * k) * bump(k - .5, .4)
        return V((s * (x - d), y, z))
    t = pi - (b - INNER) / ARM_R
    r -= .010 * bump(t - 1.7, .55) * bump(y + .16, .13)             # worn hollow where elbows lay
    r += front * (.0050 * abs(sin(9 * t + .6)) - .0020) * min(1, (b - INNER) / .04)
    r += .0018 * sin(34 * y + 2.2 * sin(3 * t)) * (1 - front) * bump(t + .1, .8)
    return V((s * (ARM.x + r * cos(t)), y, ARM.z + r * sin(t)))


# (rips over an arm: y, and the way round from the seat)
ARM_HOLES = {1: ((-.215, .400, .070, .368, .074), (-.300, .470, -.235, .490, .016), (.135, .440, .190, .400, .022)),
             -1: ((-.352, .400, -.330, .440, .017), (.150, .385, .215, .400, .040))}


def outline(s, r, n=28):
    """The front of an arm: from the outside of its foot up and round the roll to the inside."""
    P = [V((ARM.x + .013, 0, .404)), V((ARM.x + .022, 0, .700))]
    a0 = -radians(68)
    P += [V((ARM.x + r * cos(a), 0, ARM.z + r * sin(a))) for a in np.linspace(a0, pi, n)]
    P += [V((ARM.x - r, 0, .60)), V((ARM.x - r + .008, 0, .404))]
    return [V((s * p.x, ARM_Y[0], p.z)) for p in P]


def arm(s):
    bind(STILL)
    way_u = (lambda u: u) if s > 0 else (lambda u: 1 - u)
    f = lambda u, v: arm_skin(s, way_u(u), v)
    where = lambda u, v: (ARM_Y[1] + (ARM_Y[0] - ARM_Y[1]) * way_u(u), v * ARM_L)
    tear = lambda u, v: torn(*where(u, v), ARM_HOLES[s], 10 + s)
    plate(raised(f, lambda u, v: curl(tear(u, v), .007)), 170, 150, .0034, "hide", None, tear, .0004, .0008, tris=640, reach=.0074)
    under = lambda u, v: arm_skin(s, way_u(.04 + .88 * u), .42 + .50 * v, -.0050 + rough((u * 9, v * 9, s), 1.0, .006) + rough((u * 34, v * 24, s), 1.0, .004) + .009 * bump(tear(.04 + .88 * u, .42 + .50 * v) + .035, .03))
    plate(under, 120, 60, .002, "felt", None, None, .0008, 0, grid=(16, 7), rim=False, reach=.011)
    fuzz(under, 1800 if s > 0 else 700, keep=lambda u, v: tear(.04 + .88 * u, .42 + .50 * v) < -.004, lift=.5)
    # its front: a cut plate over the gathered hide, a cord round it, nails
    P = outline(s, ARM_R - .009)
    zs = [p.z for p in P]
    top = max(range(len(P)), key=lambda i: zs[i])
    left, right = sorted((p.z, abs(p.x)) for p in P[:top + 1]), sorted((p.z, abs(p.x)) for p in P[top:])
    edge = lambda side, z: float(np.interp(z, *zip(*side)))

    def face(u, v):
        z = .404 + (zs[top] - .404) * sin(pi / 2 * v)
        a, b = edge(right, z), edge(left, z)
        x = a + (b - a) * (u if s > 0 else 1 - u)
        return V((s * x, ARM_Y[0] - .0065 + .0018 * sin(13 * z + s) - .004 * bump(z - .43, .03) * s * (u - .5), z))
    plate(face, 30, 90, .0045, "plate", None, None, .0006, .0012, tris=110)
    wire([outline(s, ARM_R - .006)], "piping", .0062, 3)
    nails([(V((p.x, ARM_Y[0] - .0070, p.z)) + (V((s * ARM.x, 0, max(.43, min(ARM.z, p.z)))) - V((p.x, 0, p.z))).normalized() * .011, (0, -1, 0)) for p in even(P, .0215)])
    # the outside: a hide drawn flat down to the frame
    rear_y = lambda z: .245 + (z - .45) * .27

    def wall(u, v):
        z = .405 + .335 * v
        y = -.424 + (rear_y(z) + .424) * (u if s > 0 else 1 - u)
        return V((s * (.352 + .022 * v + .010 * sin(pi * v) * sin(pi * u) + rough((y, z, s), 8, .010) + .0025 * sin(40 * y + 30 * z) * bump(v - .95, .25)), y, z))
    holes = ((.055, .650, -.060, .545, .045), (-.30, .58, -.27, .66, .007)) if s > 0 else ((-.22, .50, -.17, .56, .010), (.17, .62, .20, .55, .024))
    split = lambda u, v: (lambda p: torn(p.y, p.z, holes, 20 + s))(wall(u, v))
    plate(raised(wall, lambda u, v: curl(split(u, v), .012, .014)), 150, 70, .0034, "hide2", None, split, .0005, .0008, tris=230, back=.2, reach=.0074)
    foot = [wall(k / 40, .045) for k in range(41)]
    nails([(p + V((s * .002, 0, 0)), (s, 0, 0)) for p in even(foot, .023)])
    nails([(wall(.985 if s > 0 else .015, k / 13) + V((s * .002, 0, 0)), (s, 0, 0)) for k in range(1, 13)])
    # behind: the roll's end is stopped with a disc, the outside is closed to the back
    Y = at(s * ARM.x, ARM_Y[1] - .012, ARM.z) @ M.Rotation(-pi / 2, 4, "X")
    lathe([(0, 0), (.080, 0), (.0835, .006), (.082, .013), (.070, .018), (.030, .021), (.012, .016), (0, .016)], "hide2", Y, 44, lo=14)
    rim = lambda z: BACK @ V((s * (prof(WIDE, z - .545)[0] - .006), .080, (z - .545) / cos(radians(15)) - .022))
    shut = lambda u, v: wall(1 if s > 0 else 0, v).lerp(rim(.405 + .335 * v), u if s > 0 else 1 - u) + V((0, .006 * sin(pi * u), 0))
    plate(shut, 10, 40, .003, "hide2", None, None, .0006, .0006, grid=(2, 4))
    if s > 0:
        box((.022, .50, .040), "wood", at(.310, -.06, .625), .003)
        wad((.345, .000, .590), (.042, .085, .052), 14, grid=(16, 9), hairs=500)
        wad((.352, -.050, .535), (.036, .040, .034), 15, hairs=240)
        coiled(at(.345, -.075, .560, ry=1.1, rx=.4), .013, .021, .085, 4.5)
        # a strap for the wrist, open
        q, k = -.335, ARM_R + .0065
        ribbon([(ARM.x - k, q, .640), (ARM.x - k, q, .740)] + [(ARM.x + k * cos(a), q + .004 * sin(2 * a), ARM.z + k * sin(a)) for a in np.linspace(pi, 1.15, 6)]
               + [(ARM.x + .062, q - .010, ARM.z + .105), (ARM.x + .098, q - .022, ARM.z + .092), (ARM.x + .108, q - .030, ARM.z + .052)], (0, 1, 0), (-1, 0, 0), .034, "hide2", .004, 20)
    else:
        wad((-.350, .185, .590), (.032, .045, .055), 16, hairs=240)


# --------------------------------------------------------------------------- the seat

def plan(u, n=6.5):
    c, s = cos(2 * pi * u), sin(2 * pi * u)
    k = (abs(c) ** n + abs(s) ** n) ** (-1 / n)
    return c * k, s * k


SIDE = ((0, .060, .487), (.05, .014, .491), (.11, .001, .507), (.18, -.003, .550), (.26, .000, .594), (.31, .009, .611), (.36, .030, .622))


def seat_skin(u, v, off=0.0):
    """The cushion, sat into a hollow."""
    cx, cy = plan(u)
    ins, z = prof(SIDE, v)
    k = 1.0 if v < .36 else (1 - v) / .64
    x, y = cx * (SEAT_H[0] - ins) * k, cy * (SEAT_H[1] - ins) * k
    top = min(1, max(0, (v - .28) / .10))
    s, t = x / .105 + y / .105, x / .105 - y / .105
    q = (abs(sin(pi * s / 1)) * abs(sin(pi * t / 1))) ** .5 * min(1, (1 - v) * 14 + .4)
    z += top * (.011 * q - .008 - .052 * bump(x - .02, .150) * bump(y + .03, .185) + .010 * N.noise(V((x * 8, y * 8, 1))))
    side = (1 - top) * (.007 * abs(sin(pi * (x * abs(cy) ** 3 + y * abs(cx) ** 3) / .066)) ** .6 + .005 * N.noise(V((x * 14, y * 14, z * 14))))
    k2 = side + off * (1 - top)
    return SEAT + V((x + cx * k2, y + cy * k2, z + off * top))


SEAT_HOLES = ((-.080, -.045, .055, .080, .215), (.020, -.250, .110, -.290, .080), (-.20, -.29, -.23, -.315, .03))


def seat():
    bind(STILL)
    plate(seat_skin, 200, 130, .002, "felt", None, None, .0010, 0, grid=(28, 14), rim=False, reach=.014)
    for v in (.055, .300):
        wire([[seat_skin(k / 90 % 1, v, .003) for k in range(92)]], "piping", .0056, 3, tol=.0035)
    # what is left of its hide: a rag along its left and back
    def rag(u, v):
        p = seat_skin(u, v) - SEAT
        return min(torn(p.x, p.y, SEAT_HOLES, 31), torn(p.x, p.y, ((-.29, .10, -.29, -.33, .16),), 37)) if v > .30 else 1.0
    fuzz(seat_skin, 4200, keep=lambda u, v: v > .08 and (v < .30 or rag(u, v) < -.004), lift=.45)
    plate(raised(seat_skin, lambda u, v: .0020 + curl(rag(u, v), .010, .012)), 200, 130, .0030, "hide", None,
          lambda u, v: min(rag(u, v), (v - .305) * .3, (.93 - v) * .3), .0010, .0008, tris=300, back=0, reach=.0074)
    # straps over its front edge: one holds, one has torn out
    y = SEAT.y - SEAT_H[1]
    ribbon([(-.120, y + .165, .606), (-.120, y + .070, .628), (-.121, y + .010, .624), (-.122, y - .012, .595), (-.122, y - .014, .540), (-.121, y - .008, .497), (-.120, y + .014, .470), (-.120, y + .018, .425)], (1, 0, 0), (0, 0, 1), .034, "hide2", .004, 16)
    box((.046, .007, .040), "iron", at(-.122, y - .019, .556), .002)
    box((.030, .009, .026), "tar", at(-.122, y - .0205, .556), .001, lo=False)
    bar((.006, .005, .034), "brass", at(-.122, y - .0245, .558), .001)
    ribbon([(.115, y + .150, .604), (.117, y + .075, .630), (.122, y + .012, .628), (.130, y - .022, .606), (.140, y - .036, .572), (.146, y - .030, .548)], (1, .1, 0), (0, 0, 1), .034, "hide2", .004, 12)
    wad((-.225, y + .022, .592), (.052, .036, .036), 5, grid=(12, 8), hairs=420)
    wad((.205, y + .012, .512), (.060, .026, .026), 8, grid=(12, 7), hairs=360)
    wad((.255, .110, .628), (.036, .075, .030), 17, grid=(12, 7), hairs=360)
    wad((-.250, .130, .630), (.034, .060, .032), 18, grid=(12, 7), hairs=300)
    rail()


def rail():
    """The padded front under the seat; its eye is a slit in it."""
    def f(u, v):
        x, z = (2 * u - 1) * .264, .402 + .098 * v
        d = inside(x, z, (EYE_AT.x, EYE_AT.z), EYE_H, .009)
        swell = .024 * (1 - abs(2 * v - 1) ** 3.5)
        lid = .019 * bump(d - .021, .014) - .012 * bump(max(0, d), .006)
        return V((x, -.412 - swell - lid - .0022 * sin(60 * x + 4 * sin(20 * z)) * bump(v - .1, .35) - rough((x, z, 0), 16, .006), z))
    def slit(u, v):                                                 # (drawn to a point at its ends, the upper lip heavy)
        x, z = (2 * u - 1) * .264 - EYE_AT.x, .402 + .098 * v - EYE_AT.z
        k = max(0, 1 - (x / EYE_H[0]) ** 2) ** .6
        return max(z - EYE_H[1] * k * (.80 + .20 * sin(35 * x + 1)), -z - EYE_H[1] * 1.1 * k, abs(x) - EYE_H[0])
    plate(f, 150, 50, .0040, "hide", None, slit, .0004, .0010, tris=420, reach=.0074)
    nails([(f(k / 24, .075) + V((0, -.001, 0)), (0, -1, -.3)) for k in range(25)])
    E = M.Translation(EYE_AT)
    box((.200, .006, .050), "hide2", E @ at(0, .030, 0), .001)
    for z in (-.022, .022):
        box((.200, .036, .004), "tar", E @ at(0, .012, z), .001)
    for s in (-1, 1):                                               # the lamp's sockets
        lathe([(0, 0), (.0155, 0), (.0155, .014), (.0125, .017), (0, .017)], "brass", E @ at(s * .081, 0, 0) @ (AX if s < 0 else M.Rotation(-pi / 2, 4, "Y")), 24)
    bind(to("Eye", "eye"))
    lathe([(0, -.073), (.0130, -.073), (.0130, .073), (0, .073)], "lit", E @ AX, 24, .003, lo=14)


# --------------------------------------------------------------------------- the blanket on its right arm

def blanket():
    """A padded quilt thrown over its right arm and belted down to the frame, stitched in channels as a wadded jacket is."""
    bind(STILL)
    r = ARM_R + .010
    P = [(ARM.x - r + .002, 0, .612), (ARM.x - r - .001, 0, .690)]
    P += [(ARM.x + r * cos(a), 0, ARM.z + r * sin(a)) for a in np.linspace(pi, .05, 9)]
    P += [(ARM.x + r + .001, 0, .745), (ARM.x + r - .004, 0, .680), (ARM.x + r - .012, 0, .612)]
    w = way(P)
    y0, y1, belts = -.325, .100, (-.235, .012)

    def f(u, v):
        t = .5 + (v - .5) * (1 - .035 * sin(5 * u + 1) ** 2 - .03 * u)
        c, a, b = w(t), w(max(0, t - .01)), w(min(1, t + .01))
        d = (b - a).normalized()
        out = V((-d.z, 0, d.x))
        y = y0 + (y1 - y0) * u + .010 * sin(5 * t + 1)
        pinch = sum(bump(y - q, .014) for q in belts)
        edge = min(1, min(u, 1 - u) / .03, min(v, 1 - v) / .02)
        h = (.0145 * abs(sin(pi * u * 11)) ** .55 * (1 - .75 * pinch) * edge + .004 * N.noise(V((u * 9, t * 14, 2)))
             + .0035 * sin(38 * t + 7 * sin(6 * u)) * edge * (1 - pinch) - .003 * pinch)
        p = c + out * h
        return V((-p.x, y, p.z))
    hem = lambda u, v: min(torn(u * .425, v * w.length, ((.36, w.length - .03, .425, w.length, .045),), 41), (1 - v) * .5 + .010 * N.noise(V((u * 30, 0, 0))) + .004)
    plate(f, 170, 110, .0060, "quilt", None, hem, .0006, .0012, tris=800, back=.2, reach=.0100)
    wad((-(ARM.x + r - .004), y1 - .040, .640), (.014, .038, .030), 12, hairs=300)
    for q, lean in zip(belts, (.010, -.016)):
        t_ = r + .0075
        B = [(-(ARM.x - t_ + .004), q, .600), (-(ARM.x - t_), q, .700)]
        B += [(-(ARM.x + t_ * cos(a)), q, ARM.z + t_ * sin(a)) for a in np.linspace(pi, 0, 7)]
        B += [(-(ARM.x + t_ - .001), q + lean * .4, .700), (-(ARM.x + t_ - .010), q + lean * .7, .610), (-(ARM.x + .062), q + lean, .500), (-(ARM.x + .046), q + lean, .400)]
        ribbon(B, (0, 1, 0), (1, 0, 0), .030, "hide2", .004, 26)
        X = at(-(ARM.x + t_ + .003), q + lean * .2, .760)
        for dz in (-.019, .019):
            bar((.006, .046, .006), "iron", X @ at(0, 0, dz), .0015)
        for dy in (-.020, .020):
            bar((.006, .006, .044), "iron", X @ at(0, dy, 0), .0015)
        bar((.005, .005, .038), "brass", X @ at(-.003, 0, .002), .001)
        for k in range(3):
            lathe([(0, 0), (.0024, 0), (.0024, .0008), (0, .0008)], "tar", at(-(ARM.x + t_ - .001 - .002 * k), q + lean * (.4 + .1 * k), .715 - .026 * k) @ M.Rotation(-pi / 2, 4, "Y"), 10, lo=False)


# --------------------------------------------------------------------------- the frame under it

def chassis():
    bind(STILL, texel=.7)
    for s in (-1, 1):
        bar((.028, .795, .008), "iron", at(s * .366, .0430, .388), .0014)   # (no flange hangs from it: the thighs turn under it)
        bar((.026, .85, .012), "wood", at(s * .352, .000, .400), .002)
    for y in (-.418, -.02, .425):
        box((.704, .030, .020), "iron", at(0, y, .387), .003)
    for k in range(2 * len(LEGS)):                                  # a hip's bracket, bolted up through the frame, behind the thigh's plates
        hip, _, _, d = joints(k)
        X = M.Translation(hip) @ M(((d.x, -d.y, 0, 0), (d.y, d.x, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
        box((.008, .046, .130), "iron", X @ at(-.0580, 0, .011), .002)
        box((.036, .046, .008), "iron", X @ at(-.0720, 0, .072), .002)
        box((.040, .008, .040), "iron", X @ at(-.0790, 0, .050), .002)
        box((.018, .040, .034), "iron", X @ at(-.0480, 0, 0), .003)
        bolts([(X @ V((-.0620, e, -.036)), X.to_3x3().to_4x4() @ M.Rotation(-pi / 2, 4, "Y")) for e in (-.015, .015)], "rusty", None, .0065, .006)
    # webbing, slack; the springs stand on it, felt sags through
    sag = lambda x, y: .384 - .026 * (1 - (x / .37) ** 2) * (1 - (y / .43) ** 2)
    for y in (-.33, -.225, -.12, .085, .19, .30):
        ribbon([(x, y + .006 * sin(12 * x + 40 * y), sag(x, y) + .003 * sin(9 * x + 30 * y)) for x in np.linspace(-.365, .365, 7)], (0, 1, 0), (0, 0, -1), .046, "jute", .0025, 4)
    for x in (-.24, -.08, .08, .24):
        ribbon([(x, y, sag(x, y) - .004) for y in np.linspace(-.415, .42, 7)], (1, 0, 0), (0, 0, -1), .046, "jute", .0025, 4)
    for x in (-.24, -.08, .08, .24):
        for y in ((-.33,) if abs(x) < .1 else (-.33, .19)):
            coiled(at(x, y, sag(x, y) + .002), .024, .036, .110, 3, wr=.0030)
    box((.64, .66, .010), "tar", at(0, -.06, .482), .002)
    wad((.10, -.215, .352), (.085, .065, .042), 21, grid=(14, 8), hairs=500)
    wad((-.16, .060, .350), (.070, .090, .055), 22, grid=(14, 8), hairs=500)


def works():
    """Behind it on the frame: the accumulators in a crate, and the pump's motor sewn into felt so that it is not heard."""
    bind(STILL)
    for k, y in enumerate((.352, .402, .452)):
        box((.700 - .03 * (k % 2), .046, .012), "crate", at(.008 * (k - 1), y, .401, rz=.008 * (k - 1)), .002)
    X = at(.115, .405, .408)
    for z in (.030, .078, .126):                                    # the crate's boards
        for y in (-.062, .062):
            box((.200, .010, .042), "crate", X @ at(0, y, z), .002)
        for x in (-.095, .095):
            box((.010, .114, .042), "crate", X @ at(x, 0, z), .002)
    for x in (-.088, .088):
        box((.018, .006, .140), "crate", X @ at(x, .070, .076), .002)
    for k in range(3):
        box((.054, .106, .140), "rubber", X @ at(-.058 + .058 * k, 0, .078), .004)
        for y, m in ((-.030, "brass"), (.030, "steel")):
            lathe([(0, 0), (.008, 0), (.007, .012), (0, .013)], m, X @ at(-.058 + .058 * k, y, .148), 16, lo=6)
    for k, y in ((0, .030), (1, -.030)):
        wire([[X @ V((-.058 + .058 * k, y, .158)), X @ V((-.040 + .058 * k, y * .5, .176)), X @ V((-.018 + .058 * k, -y * .4, .176)), X @ V((.058 * k, y, .158))]], "cable", .0042)
    ribbon([X @ V(p) for p in ((-.030, .068, .000), (-.030, .076, .080), (-.028, .068, .152), (-.026, .000, .162), (-.026, -.066, .152), (-.028, -.070, .080))], (1, 0, 0), (0, 1, 0), .026, "hide2", .0035, 14)
    # the motor
    Y = at(-.130, .415, .462) @ AX
    muff = lambda u, v: Y @ V((lambda r: (r * cos(2 * pi * u), r * sin(2 * pi * u), -.088 + .176 * v))((.054 + .008 * sin(pi * v) ** .5 - .007 * (bump(v - .28, .035) + bump(v - .74, .035)) + .0035 * sin(6 * pi * u + 9 * v)) * (1 if .02 < v < .98 else .80)))
    plate(muff, 70, 60, .008, "felt", None, None, .0016, 0, grid=(16, [0, .03, .18, .28, .38, .62, .74, .84, .97, 1]), reach=.011)
    fuzz(muff, 700)
    for v in (.28, .74):
        for k in range(3):
            z = -.088 + .176 * (v + .02 * (k - 1))
            loop([Y @ V((.0555 * cos(a), .0555 * sin(a), z + .003 * sin(a + k))) for a in np.linspace(0, 2 * pi, 24, endpoint=False)], "string", .0018)
    lathe([(0, -.100), (.040, -.100), (.043, -.094), (.043, .094), (.040, .100), (.014, .100), (.014, .122), (0, .122)], "iron", Y, 36)
    for x in (-.055, .055):
        box((.030, .110, .010), "iron", at(-.130 + x, .415, .405), .002)
    # its wires: from the crate to the motor, and along the frame to the hips
    wire([[X @ V((-.058, -.030, .158)), X @ V((-.090, -.020, .185)), V((-.040, .400, .545)), V((-.075, .400, .520)), V((-.095, .405, .500))]], "red", .0042)
    for s in (-1, 1):
        x = s * .300
        run = [V((s * .06, .372, .420)), V((s * .20, .372, .396)), V((x, .345, .374))] + [V((x + s * .004 * (k % 2), y, .366 - .008 * (k % 2))) for k, y in enumerate((.24, .10, -.05, -.18, -.30))]
        wire([run], "cable", .0060)
        for k in range(4):
            hip, _, _, d = joints(k if s < 0 else k + 4)
            near = min(run[2:], key=lambda p: abs(p.y - hip.y - .03))
            wire([[near + V((0, 0, .002)), hip - d * .090 + V((0, 0, .028)), hip - d * .072 + V((0, 0, .012)), hip - d * .063 + V((0, 0, .012))]], "cable", .0042)


# --------------------------------------------------------------------------- the legs

def joints(k):
    """A leg's hip, knee and foot, and the way it points."""
    s = -1 if k < 4 else 1
    y, kx, fx, fy = LEGS[k % 4]
    hip, foot = V((s * HIP_X, y, HIP_Z)), V((s * fx, fy, 0))
    knee = V((s * kx, y + (fy - y) * (kx - HIP_X) / (fx - HIP_X), KNEE_Z))
    return hip, knee, foot, V((foot.x - hip.x, foot.y - hip.y, 0)).normalized()


def link(X, x, L, r0, r1, waist, m, th=.0065, rows=(.5,)):
    """A side plate of a thigh or a fork: round at its joints, drawn in between."""
    def f(u, v):
        z = -r0 + (L + r0 + r1) * v
        t = min(1, max(0, z / L))
        if z < 0 or z > L:
            h = math.sqrt(max(0, r0 * r0 - z * z) if z < 0 else max(0, r1 * r1 - (z - L) ** 2))
        else:
            h = r0 + (r1 - r0) * t - waist * sin(pi * t)
        return V((x, max(h, .0004) * (2 * u - 1), z))
    A, B = r0 / (L + r0 + r1), r1 / (L + r0 + r1)
    plate(f, 26, 130, th, m, X, None, .0008, .0014, grid=(1, [0, A * .10, A * .45, A, *rows, 1 - B, 1 - B * .45, 1 - B * .10, 1]), back=1)


def leg(k):
    hip, knee, foot, d = joints(k)
    side = V((-d.y, d.x, 0))
    axle = lambda p: M.Translation(p) @ M(((d.x, 0, side.x, 0), (d.y, 0, side.y, 0), (0, -1, 0, 0), (0, 0, 0, 1)))
    bind(STILL)
    motor(axle(hip), .050, .046, "iron")
    bind(to(f"AccentLeg{k}Upper", f"u{k}"))
    X, L = frm(hip, knee, front=d), (knee - hip).length
    pipe(axle(hip) @ V((0, 0, -.043)), axle(hip) @ V((0, 0, .043)), .014, "steel", 18)
    for x in (-.0290, .0290):
        link(X, x, L, .042, .034, .002, "plate" if k in (1, 4, 7) else "iron", rows=(.72,))
        bolts([(X @ V((x * 1.16, 0, 0)), X.to_3x3().to_4x4() @ M.Rotation(math.copysign(pi / 2, x), 4, "Y"))], "steel", None, .014, .009)
    pipe(X @ V((0, .004, .058)), X @ V((0, .004, L * .60)), .0215, "iron", 24)          # the ram that lifts it
    pipe(X @ V((0, .004, L * .60)), X @ V((0, .004, L - .036)), .0115, "steel", 16)
    lathe([(.0215, 0), (.0250, .002), (.0250, .018), (.0215, .020)], "steel", X @ at(0, .004, L * .56), 22, lo=False)
    pipe(X @ V((-.030, -.012, L * .30)), X @ V((.030, -.012, L * .30)), .0065, "steel", 12)
    wire([[X @ V((.016, .031, .020)), X @ V((.017, .033, L * .4)), X @ V((.014, .030, L * .75)), knee - d * .036 + V((0, 0, .004))]], "cable", .0040)
    motor(axle(knee), .036, .057, "iron")

    bind(to(f"AccentLeg{k}Lower", f"l{k}"), texel=1.1)
    X, L = frm(knee, foot, front=d), (foot - knee).length
    end = L - .165                                                  # where the hammer's wood begins
    for x in (-.0620, .0620):                                       # a fork outside the thigh, loose on it: the leg twists in its knee as it steps aside
        link(X, x, .160, .027, .019, .007, "iron", .0075, (.34, .52, .70))
        lathe([(0, 0), (.013, 0), (.013, .004), (.008, .007), (0, .007)], "steel", X @ at(math.copysign(.0620, x), 0, 0) @ (AX if x > 0 else M.Rotation(-pi / 2, 4, "Y")), 20, lo=8)
    box((.130, .028, .032), "iron", X @ at(0, -.013, .158), .005)       # (set back: folded right up, the thigh comes down in front of it)
    bolts([(X @ V((x, -.027, .158)), X.to_3x3().to_4x4() @ AY) for x in (-.030, .030)], "rusty", None, .008, .006)
    if k in (1, 6):                                                 # a chair's own turned leg
        rows = [(0, .120), (.028, .120), (.031, .144), (.022, .156), (.030, .167), (.022, .179), (.028, .204), (.0335, .250), (.031, .320), (.0235, .400), (.0205, .440), (.028, .452), (.0205, .464), (.024, .476)]
        rows = [(r, .160 + (z - .120) * (end - .175) / .356) for r, z in rows] + [(.022, end + .01), (0, end + .01)]
        lathe(rows, "turned", X, 32, lo=10)
        kit.coil(X, .0342, .222, .249, 6, .0045, "string")
    elif k in (2, 7):                                               # angle steel off a bed
        for i, (sz, p) in enumerate((((.050, .006, end - .172), (0, .0220, 0)), ((.006, .050, end - .172), (.0220, 0, 0)))):
            bar(sz, "iron", X @ at(p[0], p[1], .172 + (end - .172) / 2), .0012)
        for z in np.arange(.195, end - .03, .046):
            lathe([(0, 0), (.0052, 0), (.0052, .0006), (0, .0006)], "tar", X @ at(-.004, .0186, z) @ AY, 14, lo=False)
        box((.052, .052, .024), "iron", X @ at(0, 0, end - .006), .003)
        pipe(X @ V((-.004, -.002, .16)), X @ V((-.004, -.002, end)), .0125, "spring", 16)
    else:
        lathe([(0, .158), (.017, .158), (.027, .200), (.0275, .24), (.0225, end - .05), (.0225, end + .01), (0, end + .01)], "iron", X, 26, lo=8)
        lathe([(.0230, 0), (.0290, .001), (.0290, .024), (.0230, .025)], "steel", X @ at(0, 0, end - .036), 26, lo=8)
        # a return spring beside it, from a lug under the knee to a clamp
        for z in (.184, .318):
            box((.014, .036, .016), "iron", X @ at(0, -.038, z), .002)
        coiled(X @ at(0, -.047, .189), .0088, .0098, .124, 8, "spring", .0026)
    if k in (0, 5):                                                 # where it knocked, a sleeve of felt tied on
        z0, z1 = .222, .305
        sleeve = lambda u, v: X @ V((lambda r: (r * cos(2 * pi * u), r * sin(2 * pi * u), z0 + (z1 - z0) * v))((.0370 + .003 * sin(4 * pi * u + 5 * v) - .0065 * (bump(v - .22, .05) + bump(v - .80, .05))) * (1 if .03 < v < .97 else .86)))
        plate(sleeve, 40, 40, .006, "felt", None, None, .0014, 0, grid=(11, [0, .04, .22, .5, .80, .96, 1]), reach=.010)
        fuzz(sleeve, 260)
        for v in (.22, .80):
            for e in (-.0022, .0022):
                loop([X @ V((.0325 * cos(a), .0325 * sin(a), z0 + (z1 - z0) * v + e)) for a in np.linspace(0, 2 * pi, 18, endpoint=False)], "string", .0016)
    hammer(foot, X @ V((0, 0, end)), k, (knee - foot) / (knee - foot).z)


HAMMER = ((0, .0360), (.05, .0490), (.13, .0600), (.32, .0685), (.55, .0670), (.76, .0570), (.91, .0430), (1, .0300))


def hammer(foot, top, k, lean):
    """A piano's hammer grown to a foot: a wooden core, thick felt drawn round it and sewn up at the back, worn flat below."""
    X = M.Translation(foot) @ M.Rotation(1.7 * k, 4, "Z")
    lean = V((lean.x, lean.y, 0))
    h, seam = .128, 0.0

    def f(u, v):
        if v < .16:                                                 # its sole, a little flat: it rolls over it as the shin leans
            r, z = .0360 * v / .16, .0012 * (1 - v / .16)
        else:
            t = (v - .16) / .84
            (r,), z = prof(HAMMER, t), h * t
        a = 2 * pi * u
        near = min(u, 1 - u)
        r *= 1 + .05 * N.noise(V((cos(a) * 1.4, sin(a) * 1.4, z * 14 + 5 * k))) + .050 * N.noise(V((cos(a) * 4, sin(a) * 4, z * 42 + 5 * k))) + .020 * N.noise(V((cos(a) * 11, sin(a) * 11, z * 120)))
        r -= .0065 * bump(near, .012) * min(1, z / .02) * (r / .06)
        return X @ V((r * cos(a), r * sin(a), z)) + lean * z
    plate(f, 84, 60, .003, "feltd", None, None, .0010, 0, grid=(14, [0, .16, .205, .27, .43, .66, .88, 1]), rim=False, reach=.011)
    fuzz(f, 900, keep=lambda u, v: v > .22, long=(.010, .024), lift=.6)
    for i in range(7):                                              # the stitches
        v = .30 + .085 * i
        a, b = f(.022, v), f(.978, v + .03)
        o = X.to_3x3() @ V((1, 0, 0))
        wire([[a - o * .002, a + o * .0015, (a + b) / 2 + o * .0005, b + o * .0015, b - o * .002]], "string", .0011, lo=False)
    base = foot + V((0, 0, h - .014)) + lean * (h - .014)
    W, L = frm(base, top, front=(0, -1, 0)), (top - base).length
    lathe([(0, 0), (.0360, 0), (.0375, .010), (.0340, .018), (.0300, .030), (.0280, L + .008), (0, L + .008)], "turned", W, 30, lo=10)
    lathe([(.0280, L - .008), (.0315, L - .007), (.0315, L + .011), (.0240, L + .013)], "brass", W, 30, lo=8)
    kit.coil(M.Translation(foot + lean * h), .0455, h - .014, h - .004, 3, .003, "string")
    kit.PARTS[-1].lo = None                                         # (baked on the felt)


def pivots():
    out = {}
    for k in range(2 * len(LEGS)):
        out[f"AccentLeg{k}Upper"], out[f"AccentLeg{k}Lower"], out[f"Foot{k}"], _ = joints(k)
    return out


def baked_with(p):
    """A thigh and a shin turn: each is baked alone, or the other one's shadow stays on it."""
    return "body" if p.bind in ("Body", "Eye") else str(p.bind)


def build():
    kit.PARTS.clear()
    materials()
    group("Thumper")
    for f in (back, seat, blanket, chassis, works):
        f()
    for s in (-1, 1):
        arm(s)
    for k in range(2 * len(LEGS)):
        leg(k)


# --------------------------------------------------------------------------- what goes into what as it moves

# (the limits of Scripts/Core/Enemies/ArmchairSway.cs, change them together: metres down and up and degrees its springs give; reared up —
# degrees nose up, metres up and back; slammed down — degrees nose down, metres down and forward; switched off — metres down, degrees
# to a side and nose down)
SWAY, REAR, SLAM, OFF = (.045, .035, 4), (14, .05, .08), (7, .055, .13), (.165, 4, 2)
TUCK = .6 * .45                                 # reared up: TelegraphRules.Pose's Tuck of a blow by ProceduralLegs.TuckIn
# (its walk: AnimationSettings StepTime, StepStride, StepLift; StepTurns.JoinTill; LegMath.CycleReach)
STEP, STRIDE, LIFT, JOIN, CYCLE = .14, .06, .085, .35, .7


def held_up(up, down, side, fwd=0.0):
    """The body's place: metres up, degrees nose down, degrees to its left, metres forward (about the middle of the floor under it)."""
    return M.Translation((0, -fwd, up)) @ M.Rotation(radians(down), 4, "X") @ M.Rotation(radians(side), 4, "Y")


def bent(k, B, foot):
    """The thigh and the shin of leg k with the body at B and the foot at `foot`, as LegMath.Knee and ProceduralLegs.Solve put them."""
    hip, knee, sole, d = joints(k)
    a, b, h = (knee - hip).length, (sole - knee).length, B @ hip
    way = foot - h
    n = min(max(way.length, abs(a - b) + .001), a + b - .001)
    way.normalize()
    axis = way.cross(d + V((0, 0, 1))).normalized()
    new = h + (M.Rotation(math.acos((a * a + n * n - b * b) / (2 * a * n)), 4, axis) @ way) * a
    q = B.to_quaternion()
    q1 = (q @ (knee - hip)).rotation_difference(new - h) @ q
    q2 = (q1 @ (sole - knee)).rotation_difference(foot - new) @ q1
    put = lambda q, p, at_: M.Translation(at_) @ q.to_matrix().to_4x4() @ M.Translation(-p)
    return put(q1, hip, h), put(q2, knee, new)


def walk(speed, turn, seconds=1.7, fps=30):
    """The feet, frame by frame, in the robot's own axes: ProceduralLegs.Step with StepTurns on a flat floor."""
    J = [joints(k) for k in range(8)]
    size = [(j[1] - j[0]).length + (j[2] - j[1]).length for j in J]
    side = [(k % 4 // 2 + k // 4) % 2 for k in range(8)]
    pos, yaw, v, last, dt = V(), 0.0, 0.0, 1, 1 / fps
    planted, come, t = [j[2].copy() for j in J], [None] * 8, [None] * 8
    for i in range(int(seconds * fps)):
        go = min(1, i * dt / .4)
        yaw += radians(turn) * go * dt
        Q = M.Rotation(yaw, 3, "Z")
        pos = pos + Q @ V((0, -speed * go * dt, 0))
        v += (speed * go - v) * (1 - math.exp(-8 * dt))
        want = [pos + Q @ (J[k][2] + V((0, -v * STEP * .6, 0))) for k in range(8)]
        due = [t[k] is None and (planted[k] - want[k]).length > size[k] * STRIDE for k in range(8)]
        busy = [k for k in range(8) if t[k] is not None]
        if busy:
            may = side[busy[0]] if max(t[k] for k in busy) <= JOIN else -1
        else:
            may = next((g for g in (1 - last, last) if any(due[k] and side[k] == g for k in range(8))), -1)
        feet = []
        for k in range(8):
            if due[k] and side[k] == may:
                t[k], come[k], last = 0.0, planted[k].copy(), may
            foot = planted[k]
            if t[k] is not None:
                t[k] += dt / max(.05, min(STEP, max(.06, CYCLE * size[k] / (2 * max(v, .01)))))
                e = min(1, t[k])
                foot = come[k].lerp(want[k], e * e * (3 - 2 * e)) + V((0, 0, sin(pi * e) * LIFT * size[k]))
                if t[k] >= 1:
                    t[k], planted[k] = None, want[k].copy()
            feet.append(Q.inverted() @ (foot - pos))
        yield feet


def check(c):
    """Everything the game does to it: walking and turning while the springs sway to their stops, the blow, sinking switched off."""
    J = [joints(k) for k in range(8)]
    low = {n: min(v.z for v in vs) for n, (vs, _) in c.shape.items()}
    print("LOWEST", {n: round(z, 3) for n, z in low.items()})

    def posed(what, B, feet):
        X = [bent(k, B, feet[k]) for k in range(8)]
        away = B.inverted()
        for k in range(8):
            hip, knee, *_ = J[k]
            up, lo = f"AccentLeg{k}Upper", f"AccentLeg{k}Lower"
            c.cut(what, up, away @ X[k][0], ["Body"], lambda q: (q - hip).length < .056)
            c.cut(what, lo, away @ X[k][1], ["Body"])
            # (the knee is loose: turned aside up to 32 degrees, the plates' rims brush each other within 9 cm of it; the fork's plates are
            # long faces, their middles lie farther down)
            c.cut(what, lo, X[k][1], {up: X[k][0]}, lambda q: (q - knee).length < .120)
            if k % 4 < 3:
                there = {f"AccentLeg{k + 1}Upper": X[k + 1][0], f"AccentLeg{k + 1}Lower": X[k + 1][1]}
                c.cut(what, up, X[k][0], there)
                c.cut(what, lo, X[k][1], there)
            c.least = min(getattr(c, "least", 9), min((X[k][1] @ v).z for v in c.shape[lo][0]))
        floor = min((B @ v).z for v in c.shape["Body"][0])
        c.floor = min(getattr(c, "floor", 9), floor)
        return floor

    rest = [j[2] for j in J]
    posed("rest", M(), rest)
    down, up, lean = SWAY
    corners = [(z, a, b) for z in (-down, up) for a in (-lean, lean) for b in (-lean, lean)]
    for z, a, b in corners:
        posed("sways", held_up(z, a, b), rest)
    n = 0
    for speed, turn in ((1.2, 0), (2.2, 0), (3, 0), (0, 120), (0, -120), (1.2, 60), (1.2, -60)):
        for i, feet in enumerate(walk(speed, turn)):
            if i % 2 == 0 and i > 8:
                z, a, b = corners[n % 8]
                n += 1
                posed(f"walks {speed} {turn}", held_up(z, a * .6, b * .6), feet)
    for u in (.25, .5, .75, 1):
        for b in (-lean, 0, lean):
            drawn = [f.lerp(V((0, 0, f.z)), TUCK * u) for f in rest]
            for a in (-lean / 2, lean / 2):
                posed("rears", held_up(REAR[1] * u + (up if a < 0 else -down), -REAR[0] * u + a, b, -REAR[2] * u), drawn)
            for a in (-lean, lean):
                print("slam", u, a, b, round(posed("slams", held_up(-SLAM[1] * u - down, SLAM[0] * u + a, b, SLAM[2] * u), rest), 3))
    # (as ArmchairSway.Show goes down: metres, degrees to the side that gives first, nose down; and what is left of the springs)
    for z, side, nod in ((.063, 4.4, .2), (.096, 4.2, .5), (.125, 3.4, 1), (.150, 2.3, 1.7), (OFF[0], 1.7, OFF[2])):
        for q in (-1, 1):
            print("off", z, q * side, round(posed("sinks", held_up(-z - .008, nod + .3, q * side), rest), 3))
    print("LOWEST OF THE SHINS", round(c.least, 3), "OF THE BODY", round(c.floor, 3))
