"""The driller: a Soviet cast-iron hand meat grinder the size of a calf, clamped to the deck of a small tracked tractor and turned by a
moped's engine. Front is -y, its left +x, metres; z = 0 is the floor.

What the game turns, and about what: the auger with its knife (AccentDrill) and the crank with its wheel (AccentCrank) together, about the
line parallel to y through AXIS, clockwise as seen from behind (so the threads run to the point and the knife's edges lead); the engine's small
wheel (Pulley) about the same line through DRIVE; the lens on its stalk (AccentStalk) about STALK_AT. A track is one Link, LINKS times a side
along way(), and one Idler, one Sprocket and two Rollers a side, turning about their axles: the file has one of each, on its left (the right
one's are the same turned half round), but for RollerOdd, the right rear one: it lost its tyre once and got a rubber one. BodyTracks stays on
the floor with them; everything else shakes and tips over it (Assets/_Game/Scripts/Core/Enemies/GrinderDrive.cs, TrackPath.cs)."""
import math
import random
from math import cos, pi, radians, sin

import bmesh
import bpy
import numpy as np
from mathutils import Matrix as M, Vector as V, noise as N

from guards import kit
from guards.kit import AX, AY, MT, at, bind, bolts, box, flat, frm, group, hose, lathe, mat, nd, pipe, principled, surf, wire
from nurses.stuff import bar, bump, enamel, plate, prof, spring, to
from spiders.spider import power, skin
from workers.truck import _round, mud, thin

NAME, SIZE = "Driller", 1.0
AXIS = V((0, 0, .62))                           # the auger's, the knife's and the crank's: along y
TIP = -.95                                      # the auger's point, y
KNIFE_AT, KNIFE_R = -.474, .252                 # the knife's flat back, y; its reach
STALK_AT = V((.375, -.200, .800))               # where the stalk turns in its clamp
EYE_AT = STALK_AT + V((0, -.052, .392))
FEED = V((0, -.160, 1.335))                     # the middle of the funnel's mouth
RIM_R = .262

# the tracks: a stadium of LINKS links, TEETH of them would close round the sprocket
TRACK_X, TRACK_W, LINKS, TEETH = .410, .216, 42, 18
FRONT, REAR, THICK = -.420, .620, .024          # how far they reach along y; from the links' middle line out to the grousers' edge
WAY_R = (REAR - FRONT - 2 * THICK) / (2 + pi * (LINKS / TEETH - 1))
PITCH = 2 * pi * WAY_R / TEETH
Z0 = WAY_R + THICK                              # the height of the end wheels
ENDS = (FRONT + Z0, REAR - Z0)                  # and where they are
WHEEL_R, SMALL_R = WAY_R - .009, .088
SMALL, LOW = (.003, .183), THICK + .011 + SMALL_R            # the small wheels: along y; their height
DECK, FENDER = .340, .402
ENGINE = V((-.250, .365, .512))
PULLEY_Y, PULLEY_R, DRIVE = .500, .118, V((ENGINE.x, .500, ENGINE.z))
R = random.Random(23)

STILL = to("Body", "body")
TRACKS = to("BodyTracks", "tracks")
LINK, IDLER, SPROCKET, ROLLER, ODD = (to(n, n.lower()) for n in ("Link", "Idler", "Sprocket", "Roller", "RollerOdd"))
PULLEY = to("Pulley", "pulley")
LINK_AT = V((TRACK_X, 0, Z0 + WAY_R))           # where the file's link lies: on top, its teeth down, running forwards
DRILL = to("AccentDrill", "drill")
CRANK = to("AccentCrank", "crank")
STALK = to("AccentStalk", "stalk")
ALONG = M.Translation(AXIS) @ AY                # local z runs forwards along the axis: z = -y


# --------------------------------------------------------------------------- materials

def materials():
    kit.materials()
    MT["paint"] = enamel("paint", (.098, .125, .130), chips=.610, scale=1.2, dirt=1.2, rough=.40)
    MT["tank"] = enamel("tank", (.185, .040, .026), chips=.600, scale=1.7, dirt=1.2, rough=.36, seed=4)
    own = dict(
        # (tinned once: the tin is dull and patchy, gone to grey iron where it was handled)
        cast=dict(base=(.165, .168, .166), rough=.60, metal=.48, under=(.42, .41, .39), edge=.7, dirt=1.4, second=(.082, .084, .084), cover=.480, rust=.36, scale=1.1, bump=.9),
        nut=dict(base=(.130, .131, .130), rough=.55, metal=.55, under=(.46, .45, .43), edge=.9, dirt=1.4, second=(.070, .068, .066), cover=.470, rust=.45, bump=.9),
        tin=dict(base=(.245, .248, .243), rough=.46, metal=.80, under=(.44, .43, .41), edge=.6, dirt=1.4, second=(.130, .130, .126), cover=.490, rust=.42, scale=.9, bump=.35),
        screw=dict(base=(.340, .335, .325), rough=.36, metal=.95, under=(.60, .59, .57), edge=1.0, dirt=.8, second=(.185, .176, .168), cover=.465, rust=.16, bump=.30),
        blade=dict(base=(.330, .325, .315), rough=.34, metal=.95, under=(.60, .59, .57), edge=.7, dirt=.9, second=(.165, .152, .142), cover=.460, rust=.22, bump=.30),
        link=dict(base=(.100, .088, .078), rough=.58, metal=.70, under=(.40, .38, .36), edge=1.2, dirt=1.1, second=(.075, .050, .036), cover=.475, rust=.62, bump=.55),
        wheel=dict(base=(.080, .098, .098), rough=.52, under=(.34, .33, .31), edge=1.1, dirt=1.3, second=(.070, .058, .046), cover=.450, rust=.50, bump=.40),
        chrome=dict(base=(.42, .42, .41), rough=.27, metal=.97, under=(.30, .27, .24), edge=.5, dirt=1.0, rust=.32, bump=.12),
        alloy=dict(base=(.300, .300, .295), rough=.50, metal=.85, under=(.48, .47, .46), edge=.7, dirt=1.7, second=(.170, .160, .145), cover=.460, bump=.40),
        brass=dict(base=(.30, .185, .072), rough=.40, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.06),
        burnt=dict(base=(.110, .078, .060), rough=.60, metal=.65, under=(.26, .22, .19), edge=.6, dirt=1.0, second=(.060, .042, .032), cover=.460, rust=.75, bump=.45),
        handle=dict(base=(.240, .125, .052), rough=.42, under=(.36, .25, .14), bare=0, edge=.8, dirt=1.3, second=(.120, .058, .026), cover=.440, bump=.45),
        canvas=dict(base=(.135, .125, .080), rough=.94, under=(.20, .18, .12), bare=0, edge=.5, dirt=1.3, second=(.080, .072, .048), cover=.450, scale=1.6, bump=.7),
        china=dict(base=(.52, .50, .45), rough=.20, under=(.3, .28, .25), bare=0, edge=.2, dirt=1.0))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    MT["lit"] = flat("lit", (.02, .03, .03), .1)
    b = principled(MT["lit"])
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (.10, .62, .80, 1), 2.2
    for name in ("cast", "nut"):
        grain(MT[name])
    for name, much in (("screw", .80), ("blade", .85), ("nut", .85), ("cast", .55), ("tin", .55)):
        dust(MT[name], much)
    for name, m in MT.items():
        if name not in ("lit", "screw", "blade", "nut"):
            mud(m, name in ("link", "wheel"))


def grain(m):
    """The sand of the mould on what is cast."""
    t = m.node_tree
    b = principled(m)
    n, h = nd(t, "TexNoise"), nd(t, "Bump")
    t.links.new(nd(t, "TexCoord").outputs["Object"], n.inputs[0])
    n.inputs["Scale"].default_value, n.inputs["Detail"].default_value, n.inputs["Roughness"].default_value = 210, 4, .7
    h.inputs["Strength"].default_value, h.inputs["Distance"].default_value = .55, .0016
    t.links.new(b.inputs["Normal"].links[0].from_socket, h.inputs["Normal"])
    t.links.new(n.outputs[0], h.inputs["Height"])
    t.links.new(h.outputs[0], b.inputs["Normal"])


def dust(m, much):
    """Plaster and concrete, over any material: packed in its hollows, wiped off what stands out."""
    t = m.node_tree
    b, link = principled(m), t.links.new
    where = nd(t, "TexCoord").outputs["Object"]

    def ramp(f, a, z, lo=0.0, hi=1.0):
        r = nd(t, "MapRange")
        for i, v in enumerate((a, z, lo, hi)):
            r.inputs[i + 1].default_value = v
        link(f, r.inputs[0])
        return r.outputs[0]

    def ma(op, x, y):
        n = nd(t, "Math", operation=op, use_clamp=True)
        for i, v in enumerate((x, y)):
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                link(v, n.inputs[i])
        return n.outputs[0]
    ao, cloud, grain = nd(t, "AmbientOcclusion", samples=8), nd(t, "TexNoise"), nd(t, "TexNoise")
    ao.inputs["Distance"].default_value = .075
    for n, scale, detail in ((cloud, 15, 9), (grain, 120, 4)):
        link(where, n.inputs[0])
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value, n.inputs["Roughness"].default_value = scale, detail, .66
    hollow = ramp(ao.outputs["AO"], .95, .45, 0, .66)
    f = ma("ADD", ma("ADD", hollow, ma("MULTIPLY", cloud.outputs[0], .70)), ma("MULTIPLY", grain.outputs[0], .30))
    f = ramp(f, .62, .90, 0, .92 * much)
    colour = nd(t, "Mix", data_type="RGBA")
    link(ramp(grain.outputs[0], .35, .65), colour.inputs[0])
    colour.inputs[6].default_value, colour.inputs[7].default_value = (.170, .163, .150, 1), (.330, .320, .300, 1)
    for name, new in (("Base Color", colour.outputs[2]), ("Roughness", .95), ("Metallic", 0.0)):
        s = b.inputs[name]
        mix = nd(t, "Mix", data_type="RGBA")
        link(f, mix.inputs[0])
        link(s.links[0].from_socket, mix.inputs[6])
        if isinstance(new, float):
            mix.inputs[7].default_value = (new, new, new, 1)
        else:
            link(new, mix.inputs[7])
        link(mix.outputs[2], s)


# --------------------------------------------------------------------------- what is cast: a solid given by its distance function

def smin(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def d_box(P, c, h, r):
    q = np.abs(P - np.array(c)) - np.stack(np.broadcast_arrays(*h), -1) + r
    return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(-1), 0) - r


def d_disc(rad, z, r, z0, z1, e=.004):
    """A round plate about any axis: `rad` from it, z along it."""
    a, b = rad - r + e, np.abs(z - (z0 + z1) / 2) - (z1 - z0) / 2 + e
    return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - e


def settle(sdf, P, times=4):
    """Points brought onto the solid's surface."""
    e = .0006
    for _ in range(times):
        d = sdf(P)
        g = np.stack([(sdf(P + e * a) - sdf(P - e * a)) / (2 * e) for a in np.eye(3)], -1)
        P = P - np.clip(d / np.maximum((g * g).sum(-1), .2), -.006, .006)[:, None] * g
    return P


def sculpt(sdf, lo, hi, step, m, tris, ang=50):
    """The surface of a solid as a mesh (surface nets), its game mesh collapsed to `tris`."""
    ax = [np.arange(a, b + step, step) for a, b in zip(lo, hi)]
    n = [len(a) for a in ax]
    G = np.stack(np.meshgrid(*ax, indexing="ij"), -1)
    D = np.concatenate([sdf(s.reshape(-1, 3)).reshape(s.shape[:-1]) for s in np.array_split(G, 8)])
    S = D < 0
    total, count = np.zeros((*[k - 1 for k in n], 3)), np.zeros([k - 1 for k in n])
    quads = []
    ids = np.arange(np.prod([k - 1 for k in n])).reshape([k - 1 for k in n])
    for a in range(3):
        b, c = [k for k in range(3) if k != a]
        low, high = [slice(None)] * 3, [slice(None)] * 3
        low[a], high[a] = slice(None, -1), slice(1, None)
        low, high = tuple(low), tuple(high)
        I = np.argwhere(S[low] != S[high])
        J = I.copy()
        J[:, a] += 1
        d0, d1 = D[tuple(I.T)], D[tuple(J.T)]
        p = G[tuple(I.T)] + (G[tuple(J.T)] - G[tuple(I.T)]) * (d0 / (d0 - d1))[:, None]
        around = []
        for db, dc in ((0, 0), (-1, 0), (-1, -1), (0, -1)):
            K = I.copy()
            K[:, b] += db
            K[:, c] += dc
            np.add.at(total, tuple(K.T), p)
            np.add.at(count, tuple(K.T), 1)
            around.append(ids[tuple(K.T)])
        quads.append(np.stack(around, -1))
    quads = np.concatenate(quads)
    used, inv = np.unique(quads, return_inverse=True)
    P = settle(sdf, total.reshape(-1, 3)[used] / count.reshape(-1)[used][:, None])
    P = np.array([kit.dent(kit.dent(V(p), .0022, 13), .0008, 60)[:] for p in P])       # (a mould is never true)
    me = bpy.data.meshes.new("cast")
    me.from_pydata(P.tolist(), [], inv.reshape(-1, 4).tolist())
    bm = bmesh.new()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    part = kit.put(bm, m, None, 0, ang, lo=tris)
    part.reach = .0065
    return part


def merged(boxes, m, bevel=.0015, low=None):
    """Many plain boxes (size, place) as one shape; low: other boxes as its game mesh."""
    def one(B):
        bm = bmesh.new()
        for sz, X in B:
            new = bmesh.ops.create_cube(bm, size=1)["verts"]
            bmesh.ops.transform(bm, matrix=X @ M.Diagonal((*sz, 1)), verts=new)
        bm.normal_update()
        return bm
    return kit.put(one(boxes), m, None, bevel, lo=one(low or boxes))


def loft(rows, m, X=None, low=None, bevel=.0012, ang=25):
    """A solid through closed outlines of equally many points; low: which of them the game mesh keeps."""
    def one(Q):
        bm = bmesh.new()
        ring = [[bm.verts.new(p) for p in q] for q in Q]
        for a, b in zip(ring, ring[1:]):
            for i in range(len(a)):
                j = (i + 1) % len(a)
                bm.faces.new((a[i], a[j], b[j], b[i]))
        bm.faces.new(ring[0][::-1])
        bm.faces.new(ring[-1])
        return bm
    return kit.put(one(rows), m, X, bevel, ang, lo=one([rows[i] for i in low] if low else rows))


def disc(X, ring, m, holes=(), th=.006, grid=(24, 3), nu=144, nv=30, back=1):
    """A pressed or turned plate with holes (x, y, radius) in it; in the game the holes are only baked."""
    g = lambda u, v: min(math.hypot(p.x - x, p.y - y) - r for x, y, r in holes) if (p := _round(ring, u, v)) and holes else 1.0
    f = lambda u, v: _round(ring, u, v)
    return plate(f, nu, nv, th, m, X, g=g if holes else None, dn=.0002, bevel=.0008, grid=grid, back=back, low=f, reach=.006)


def loop(points, m, r, tol=.003, lo=True):
    wire([[*points, points[0], points[1]]], m, r, 3, lo=lo, tol=tol)


def around(r, n, a0=0.0):
    return [(r * cos(a0 + 2 * pi * k / n), r * sin(a0 + 2 * pi * k / n)) for k in range(n)]


# --------------------------------------------------------------------------- the grinder

BARREL = ((-.400, .186), (-.372, .186), (-.352, .172), (-.290, .168), (-.160, .176), (-.040, .166), (.040, .142), (.085, .108), (.110, .096), (.200, .092))


def grinder(P):
    """The casting: a barrel that swells under its neck, a foot, and a clamp's jaw that reaches round the deck's edge."""
    x, y, z = P.T
    q = np.stack([x, y, z - AXIS.z], -1)
    rad = np.hypot(x, z - AXIS.z)
    b = np.array(BARREL)
    d = smax(rad - np.interp(y, b[:, 0], b[:, 1]), np.abs(y + .115) - .285, .008)
    belly = (np.linalg.norm(q / np.array((.205, .185, .205)) - np.array((0, -.165 / .185, .10)), axis=-1) - 1) * .185
    d = smin(d, belly, .05)
    nr = np.hypot(x, y - FEED.y)
    neck = smax(smax(nr - np.interp(z, (.70, .80, .93), (.128, .112, .108)), .62 - z, .01), z - .965, .004)
    d = smin(d, neck, .075)
    lobes = .134 + .012 * np.cos(4 * np.arctan2(y - FEED.y, x) + pi)
    d = smin(d, d_disc(nr, z, lobes, .944, .966, .005), .012)
    for s in (-1, 1):                                               # webs before and behind the neck, bosses on its cheeks
        d = smin(d, d_box(P, (0, FEED.y + s * .115, .850), (.010, .045 - .010 * (s < 0), .055), .008), .030)
    d = smin(d, d_disc(np.hypot(y + .030, z - .640), x, .034, .10, .186, .006), .020)
    for y0 in (-.285, .012):                                        # raised bands
        d = smin(d, smax(rad - (np.interp(y, b[:, 0], b[:, 1]) + .0085), np.abs(y - y0) - .011, .005), .008)
    # the foot
    leg = smax(d_box(P, (0, -.150, .430), (.058 + .035 * np.clip((.46 - z) / .1, 0, 1), .115, .095), .035), z - .52, .01)
    d = smin(d, leg, .045)
    d = smin(d, d_box(P, (0, -.150, DECK + .021), (.140, .155, .015), .010), .022)
    # the jaw: down before the deck's edge and back under it
    jaw = smin(d_box(P, (0, -.352, .310), (.036, .026, .165), .016), d_box(P, (0, -.312, .176), (.036, .066, .024), .016), .035)
    jaw = smin(jaw, d_disc(np.hypot(x, y + .272), z, .040, .150, .204, .006), .015)
    d = smin(d, jaw, .030)
    # hollow: where the auger runs, and the throat
    d = smax(d, -smax(rad - .142, y + .022, .02), .006)
    return smax(d, -smax(nr - .092, .62 - z, .01), .008)


def nut(P):
    """The ring nut: a collar with eight lugs, one knocked off."""
    x, y, z = P[:, 0], P[:, 1], P[:, 2] - AXIS.z
    rad, a = np.hypot(x, z), np.arctan2(z, x)
    d = d_disc(rad, y, .212, -.452, -.366, .010)
    k = np.round((a - .2) / (pi / 4))
    c = k * pi / 4 + .2
    lug = d_disc(np.hypot(x - .212 * np.cos(c), z - .212 * np.sin(c)), y, .036, -.462, -.374, .008)
    broken = np.mod(k, 8) == 5
    lug = np.where(broken, np.maximum(lug, rad - .221 - .004 * np.sin(23 * a + 50 * y) - .003 * np.sin(41 * a - 70 * y)), lug)
    d = smin(d, lug, .024)
    d = smax(d, -(rad - np.where(y < -.440, .182, .168)), .003)      # (a lip that keeps the plate in)
    return d


def casting():
    bind(STILL)
    sculpt(grinder, (-.225, -.415, .125), (.225, .180, .985), .0052, "cast", 2600)
    # the parting line, never quite filed off: over the barrel, round the neck, down the jaw
    def seam(rays):
        out = []
        for o, d in rays:
            t = np.linspace(.02, .32, 301)
            P = np.array(o) + np.outer(t, d)
            k = np.nonzero(grinder(P) > 0)[0]
            k = k[k > np.argmax(grinder(P) < 0)]
            out.append(V(P[k[0]] - np.array(d) * .0006))
        return out
    lines = [seam([((0, y, .62), (0, 0, 1)) for y in np.linspace(a, b, 14)]) for a, b in ((-.35, -.305), (.028, .085))]
    lines += [seam([((s * .0001, FEED.y, z), (0, w, 0)) for z in np.linspace(.915, .935, 4)]) for s, w in ((1, 1), (1, -1))]
    lines += [seam([((0, -.352, z), (0, -1, 0)) for z in np.linspace(.20, .43, 20)])]
    lines += [seam([((0, y, .60), (s * cos(a), 0, sin(a))) for y in np.linspace(-.345, .075, 40)]) for s, a in ((1, -.30), (-1, -.30))]
    wire(lines, "cast", .0021, 3, lo=False)
    # it cracked once: welded along the crack, and three iron cramps let in across it
    way_ = seam([((0, y, AXIS.z), (-cos(a), 0, sin(a))) for y, a in ((-.262, .30), (-.232, .33), (-.200, .22), (-.165, .25), (-.130, .15), (-.092, .19), (-.055, .08), (-.030, .10))])
    rope = [p.lerp(q, t) + V((0, 0, .0009 * (-1) ** k)) for i, (p, q) in enumerate(zip(way_, way_[1:])) for k, t in enumerate((0, .2, .4, .6, .8))]
    wire([rope], "burnt", .0052, 3, tol=.0025)
    for i in (1, 3, 5):
        c = way_[i].lerp(way_[i + 1], .5)
        out = V((c.x, 0, c.z - AXIS.z)).normalized()
        up = out.cross(V((0, 1, 0))).normalized()
        d = (up + V((0, (.10, -.22, .05)[i // 2], 0))).normalized()
        wire([[c + d * .036 - out * .014, c + d * .034 + out * .001, c + out * .006, c - d * .034 + out * .001, c - d * .036 - out * .014]], "steel", .0062)
    sculpt(nut, (-.262, -.475, .355), (.262, -.355, .885), .0046, "nut", 1300)
    for k in range(8):
        if k != 5:
            c = pi / 4 * k + .2
            bolts([(V((.214 * cos(c), -.464, AXIS.z + .214 * sin(c))), AY)], "steel" if k % 3 else "rusty", None, .0115, .009)
    # the plate with its holes, and the dark behind it
    holes = [(*p, .0125) for p in around(.078, 8)] + [(*p, .0135) for p in around(.112, 12, .1)] + [(*p, .0125) for p in around(.146, 18)]
    disc(ALONG @ at(0, 0, .444), [(.176, 0), (.030, 0)], "blade", holes, .012, (28, 1), 288, 64, 0).reach = .020
    lathe([(0, .436), (.170, .436), (.170, .441), (0, .441)], "tar", ALONG, 64, lo=False)      # (what the holes show: near enough to be baked)
    lathe([(0, .405), (.166, .405), (.166, .410), (0, .410)], "tar", ALONG, 32, lo=20)
    # what the flange of the neck is bolted down with, an oil cup, the plug of the drain
    pts = [V((.129 * cos(a), FEED.y + .129 * sin(a), .970)) for a in (pi / 4, 3 * pi / 4, 5 * pi / 4, 7 * pi / 4)]
    bolts([(p, M()) for p in pts], "rusty", None, .0110, .010)
    O = at(.186, -.030, .640) @ AX
    lathe([(0, 0), (.021, 0), (.021, .010), (.012, .013), (.012, .026), (.017, .029), (.017, .044), (.010, .050), (0, .050)], "brass", O, 28)
    # the clamp's wing screw
    lathe([(0, 0), (.030, 0), (.030, .008), (.016, .014), (0, .014)], "steel", at(0, -.272, DECK - .026), 28)
    lathe([(0, 0)] + [(r, .002 + .0045 * k + d) for k in range(30) for r, d in ((.0115, 0), (.0135, .0022))] + [(.0115, .1405), (0, .1405)], "steel", at(0, -.272, .175), 24, lo=False)
    pipe((0, -.272, .175), (0, -.272, .315), .0120, "steel", 16)
    lathe([(0, .104), (.016, .104), (.018, .110), (.018, .134), (.012, .140), (.012, .180), (0, .180)], "nut", at(0, -.272, 0), 24)
    for s in (-1, 1):
        rows = []
        for v in np.linspace(0, 1, 9):
            h = .012 + .015 * v * (1 - max(0, v - .7) / .3 * .7)
            c = V((s * (.012 + .050 * v), 0, .121 + .016 * v))
            rows.append([c + V((0, a * .0060, b * h)) for a, b in ((-.6, -1), (.6, -1), (1, 0), (.6, 1), (-.6, 1), (-1, 0))])
        loft(rows, "nut", at(0, -.272, 0, rz=.5), [0, 3, 6, 8])


def funnel():
    bind(STILL)
    X = M.Translation((FEED.x, FEED.y, 0))
    cone = [(.108, .966), (.108, .994), (.226, 1.190), (.246, 1.212), (RIM_R - .003, 1.330)]

    def f(u, v):
        p = _round(cone, u, v)
        out = V((cos(2 * pi * u), sin(2 * pi * u), 0))
        hit = .020 * bump((p - V((.215, -.105, 1.27))).length, .055) + .014 * bump((p - V((-.060, -.235, 1.25))).length, .06) + .012 * bump((p - V((-.20, .10, 1.16))).length, .05)
        hit += .017 * bump((p - V((.10, -.24, 1.31))).length, .050) + .010 * bump((p - V((.10, -.17, 1.13))).length, .035) - .008 * sin(2 * (2 * pi * u) + .8) * v
        return p - out * hit + V((0, 0, -.012 * bump((p - V((.10, -.24, 1.33))).length, .060)))
    thin(f, 160, 60, .0035, "tin", X, grid=(36, [0, .06, .25, .5, .62, .75, .87, 1]), dn=.0016)
    loop([X @ (f(k / 48, 1) + V((0, 0, .004))) for k in range(48)], "tin", .0088, .0022)
    # the lap where the sheet was closed, riveted; the hoop at its knee; the collar that sits on the flange
    a0 = -.62
    lap = lambda u, v: f(a0 / (2 * pi) + 1 + .024 * (u - .5) * (1.6 - v), .10 + .88 * v) + V((cos(a0), sin(a0), 0)) * .0045
    thin(lap, 8, 40, .003, "tin", X, grid=(2, 6), dn=.0006)
    rows = [(lap(u, v) + V((cos(a0), sin(a0), 0)) * .001, (V((cos(a0), sin(a0), -.5 if v < .7 else 0))).to_track_quat("Z", "Y").to_matrix().to_4x4()) for v in np.linspace(.08, .95, 9) for u in (.22, .78)]
    bolts(rows, "steel", X, .0048, .005)
    loop([X @ (f(k / 48, .667) + V((.002 * cos(2 * pi * k / 48), .002 * sin(2 * pi * k / 48), 0))) for k in range(48)], "tin", .0050, .0030)
    lathe([(.090, .966), (.118, .966), (.126, .972), (.126, .990), (.118, .997), (.109, .999)], "cast", X, 56, lo=28)
    # a patch over a hole, and what is left of the bars that were welded across its mouth
    a1 = 3.75
    patch = lambda u, v: f((a1 + .42 * (u - .5) + .05 * v) / (2 * pi), .70 + .26 * v + .02 * u) + V((cos(a1), sin(a1), 0)) * .0045
    thin(patch, 20, 12, .0028, "paint", X, grid=(6, 2), dn=.0012)
    bolts([(patch(u, v) + V((cos(a1), sin(a1), 0)) * .001, V((cos(a1 + .42 * (u - .5)), sin(a1 + .42 * (u - .5)), 0)).to_track_quat("Z", "Y").to_matrix().to_4x4()) for u in (.07, .36, .66, .93) for v in (.10, .90)], "rusty", X, .0052, .005)
    for a, long, up in ((.35, .150, .035), (1.25, .105, -.055), (2.05, .185, .030), (2.9, .090, -.050), (3.9, .125, .045), (4.75, .060, -.030), (5.5, .165, -.060)):
        p = f(a / (2 * pi), .80)
        d = V((-cos(a), -sin(a), 0))
        wire([[X @ (p - d * .002), X @ (p + d * long * .45), X @ (p + d * long * .85 + V((0, 0, up * .5))), X @ (p + d * long + V((.010, 0, up)))]], "rusty", .0085)
        lathe([(0, 0), (.017, 0), (.013, .006), (0, .008)], "burnt", frm(X @ (p - d * .001), X @ (p + d * .1), (0, 0, 1)), 14, lo=False)
    for k in range(11):                                             # teeth of a harrow, welded in a ring over the throat; two are gone
        if k in (3, 8):
            continue
        a = 2 * pi * k / 11 + R.uniform(-.06, .06)
        T = X @ M.Rotation(a, 4, "Z") @ at(.103, 0, 1.038) @ M.Rotation(radians(-112 + R.uniform(-9, 7)), 4, "Y")
        loft([[V((x * w, y * w * .55, z)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for z, w in ((-.006, .0170), (.040, .0140), (.092 + R.uniform(-.010, .006), .0018))], "screw", T, bevel=.0010)
    for s in (-1, 1):                                               # two stays that hold it from behind
        a = pi / 2 - s * .62
        p, q = X @ (f(a / (2 * pi), .69) + V((cos(a), sin(a), 0)) * .012), V((s * .108, .150, .822))
        e = (q - p).normalized()
        w = e.cross(V((0, 0, 1))).normalized()
        path = [p + V((.012 * cos(a), .012 * sin(a), .034)), p, p.lerp(q, .5) + V((0, .006, .004)), q, q + V((0, .034, .009))]
        rows = tuple((k / 4, *c) for k, c in enumerate(path))
        thin(lambda u, v: V(prof(rows, v)) + w * (.022 * (u - .5)), 2, 40, .005, "rusty", grid=(1, 8), bevel=.0008)
        bolts([(path[0] - V((0, 0, .012)) + V((cos(a), sin(a), 0)) * .003, V((cos(a), sin(a), 0)).to_track_quat("Z", "Y").to_matrix().to_4x4()), (path[4] + V((0, -.010, .004)), M())], "steel", None, .0080, .009)


# --------------------------------------------------------------------------- the auger and the knife

def flight(name, y0, y1, turns, core, big, thick, m, cols, lean=0.0, chips=1.0, a0=0.0):
    """A deep helical thread from y0 forwards to y1; core, big: its root's and its edge's radius over the share of its length."""
    nodes = [0, .40, .47, .53, .60, 1]

    def f(u, v):
        v = 1 - v
        a = a0 - 2 * pi * turns * u                                  # (turned clockwise from behind, it runs forwards)
        k = N.noise(V((a * 2.1, 3, 0))) + .6 * N.noise(V((a * 6.3, 9, 0)))
        r1 = prof(big, u)[0] - chips * .016 * max(0, k - .16) - chips * .0015 * N.noise(V((a * 17, 1, 1)))
        r0 = min(prof(core, u)[0] - .008, r1 - .001)
        w = thick * (.45 + .55 * (r1 / big[0][1]))
        half = ((r0, w * .62), (r1 - .003, w * .20), (r1, w * .10), (r1, -w * .10), (r1 - .003, -w * .20), (r0, -w * .62))
        i = min(4, next(j for j in range(5) if v <= nodes[j + 1] + 1e-9))
        t = (v - nodes[i]) / (nodes[i + 1] - nodes[i])
        r, dy = (p + (q - p) * t for p, q in zip(half[i], half[i + 1]))
        y = y0 + (y1 - y0) * u - lean * ((r - r0) / max(1e-4, r1 - r0)) ** 2
        return V((r * cos(a), y + dy, AXIS.z + r * sin(a)))
    n = int(cols * turns)
    skin(f, n * 5, 30, m, (n, nodes), .0003, .004)
    for u in (0, 1):                                                # its two cut ends
        cap([f(u, v) for v in nodes], m)


def cap(pts, m):
    """A flat end over an outline; in the game seen from both its sides."""
    bm = bmesh.new()
    bm.faces.new([bm.verts.new(p) for p in pts])
    n = len(pts)
    fan = [(0, k, k + 1) for k in range(1, n - 1)]
    kit.put(bm, m, None, 0).lo = (np.array([p[:] for p in pts] * 2), fan + [(a + n, c + n, b + n) for a, b, c in fan])


def drill():
    bind(DRILL, texel=1.2)
    y0, y1 = -.512, -.915
    core = ((0, .056), (.35, .046), (.75, .029), (1, .020))
    rows = [(0, .474), (.066, .474), (.070, .480), (.070, .504), (.060, .512)] + [(core_r, -y0 + (y0 - y1) * t) for t, core_r in core] + [(.0195, .922), (.0150, .932), (.0010, -TIP), (0, -TIP)]
    lathe(rows, "screw", ALONG, 48, lo=16)
    flight("outer", y0 - .004, y1 + .004, 4.6, core, ((0, .138), (.22, .128), (.60, .088), (.88, .050), (1, .024)), .034, "screw", 20, .010, 1.0, 2.2)
    for k in range(3):                                              # hard teeth brazed to its point
        X = ALONG @ M.Rotation(2 * pi * k / 3, 4, "Z")
        loft([[V((.010, -.004, .905)), V((.030, -.004, .905)), V((.030, .004, .905)), V((.010, .004, .905))],
              [V((.004, -.003, .938)), V((.0235, -.003, .925)), V((.0235, .003, .925)), V((.004, .003, .938))]], "blade", X, bevel=.0004)
    # inside, under the open throat
    bind(DRILL, texel=.7)
    pipe((0, -.010, AXIS.z), (0, -.430, AXIS.z), .048, "screw", 32)
    flight("inner", -.046, -.380, 2.7, ((0, .048), (1, .048)), ((0, .132), (1, .132)), .024, "screw", 16, 0, .5)

    # the knife: four arms, flat on the plate, each ground to an edge that hooks forwards
    bind(DRILL, texel=1.4)
    lathe([(0, .464), (.060, .464), (.064, .468), (.064, .490), (.060, .494), (0, .494)], "blade", ALONG, 48, lo=18)
    for k in range(4):
        a0 = pi / 2 * k + .32
        rows = []
        for i, r in enumerate(np.linspace(.040, KNIFE_R, 40)):
            t = i / 39
            w = float(np.interp(t, (0, .25, .60, .86, 1), (.040, .029, .031, .036, .010)))
            sweep = .035 * t * t
            nick = .007 * max(0, N.noise(V((r * 60, k * 7.3, 0))) - .25) * (t > .2)
            thick = .021 - .008 * t
            lead, back = w + sweep - nick, -w + sweep * (.6 if t < .9 else 1.35)
            o = [(back, 0), (lead, .0005), (lead, .0025), (max(back + .010, lead - .020), thick), (back + .006, thick), (back, thick - .006)]
            e, s = V((cos(a0), 0, sin(a0))), V((-sin(a0), 0, cos(a0)))
            c = V((0, KNIFE_AT, AXIS.z))
            rows.append([c + e * math.sqrt(max(r * r - min(p, r) ** 2 * .75, 1e-6)) + s * p - V((0, q, 0)) for p, q in o])
        loft(rows, "blade", None, [0, 8, 16, 24, 30, 34, 37, 39], .0006, 18)


# --------------------------------------------------------------------------- the tractor

def hull():
    bind(STILL, texel=.7)
    for s in (-1, 1):
        box((.010, .800, .215), "paint", at(s * .272, .185, .230), .003)
        box((.008, .920, .062), "paint", at(s * .281, .120, .368), .002)
    box((.540, .780, .008), "rusty", at(0, .180, .124), .002)
    bind(STILL)
    box((.566, .945, .014), "paint", at(0, .1425, DECK - .007), .003)
    nose = ((0, -.150, .120), (.30, -.196, .150), (.55, -.214, .205), (1, -.218, .330))
    thin(lambda u, v: V((.268 * (1 - 2 * u), *prof(nose, v))), 40, 24, .006, "paint", grid=(4, 6), dn=.0016)
    for z in (.312, .160):
        pts = [(V((x, prof(nose, float(np.interp(z, (.120, .330), (0, 1))))[0] - (.010 if z < .2 else .004), z)), AY @ M.Rotation(.0 if z > .2 else .7, 4, "X")) for x in np.linspace(-.245, .245, 9) if abs(x) > .07]
        bolts(pts, "rusty", None, .0075, .008)
    # a patch welded on aslant, the bead round it
    f = lambda u, v: V((.215 - .118 * u + .012 * v, -.224 - .002 * sin(4 * u + 2 * v), .205 + .082 * v + .012 * u))
    thin(f, 14, 10, .004, "rusty", grid=(3, 2), dn=.0012)
    edge = [f(k / 8, 0) for k in range(9)] + [f(1, k / 6) for k in range(1, 7)] + [f(1 - k / 8, 1) for k in range(1, 9)] + [f(0, 1 - k / 6) for k in range(1, 6)]
    loop([p + V((R.uniform(-.0015, .0015), 0, R.uniform(-.0015, .0015))) for p in edge], "burnt", .0050)
    # tow hooks: a forged one in front, one behind
    for x, y, way in ((-.170, -.222, -1), (0, .592, 1)):
        box((.066, .012, .072), "wheel", at(x, y, .225), .003)
        bolts([(V((x + a, y + way * .008, .225 + b)), AY if way < 0 else AY.inverted()) for a in (-.023, .023) for b in (-.025, .025)], "rusty", None, .0070, .007)
        wire([[V((x, y, .232)), V((x, y + way * .030, .238)), V((x, y + way * .066, .226)), V((x, y + way * .078, .196)), V((x, y + way * .062, .170)), V((x, y + way * .036, .172)), V((x, y + way * .030, .190))]], "steel", .0115, 6)
    # its back: a plate with a hatch
    box((.540, .010, .205), "paint", at(0, .580, .228), .003)
    bolts([(V((x, .587, z)), AY.inverted()) for x in np.linspace(-.245, .245, 8) for z in (.140, .318)], "rusty", None, .0070, .007)
    for s in (-1, 1):
        surf(lambda u, v: V((s * .155 + .062 * (1 - 2 * u) * -1, .588, .190 + .080 * v)), 4, 4, .004, "sheet", bevel=.001)


def fender(s):
    """Sheet on angle iron, its ends bent down; the left one is dented in front, the right one torn behind."""
    x0, x1, y0, y1 = .284, .522, FRONT - .048, REAR + .045

    def f(u, v):
        x, y = x0 + (x1 - x0) * u, y0 + (y1 - y0) * v
        z = FENDER - .085 * max(0, (y0 + .125 - y) / .125) ** 2 - .075 * max(0, (y - y1 + .115) / .115) ** 2
        z -= .014 * max(0, (u - .955) / .045) ** 1.5
        if s > 0:
            z += .050 * max(0, u - .35) * max(0, (.075 - v) / .075) + .004 * sin(9 * v + 3 * u)
            z -= .012 * bump(math.hypot(x - .43, y + .02), .07)
        else:
            z += .004 * sin(7 * v + 2) - .010 * bump(math.hypot(x - .46, y + .30), .07) - .030 * max(0, u - .5) * max(0, (v - .90) / .10)
        return V((s * x, y, z))
    tear = lambda u, v: (1 - v) * 1.13 - .050 - max(0, u - .52) * .34 - .010 * N.noise(V((u * 9, 4, 0))) - .005 * N.noise(V((u * 31, 7, 0)))
    g = (lambda u, v: tear(u, v)) if s < 0 else None
    plate((lambda u, v: f(u, v)) if s > 0 else (lambda u, v: f(1 - u, v)), 44, 170, .0035, "paint", None, (lambda u, v: g(1 - u, v)) if g else None, .0014, .0010, tris=330, back=1)
    for y in (-.33, .10, .52):                                      # the brackets under it
        box((.225, .028, .008), "rusty", at(s * .395, y, FENDER - .012), .002)
    bolts([(f(.07, v) + V((0, 0, .003)), M()) for v in np.linspace(.13, .88, 11)], "rusty", None, .0065, .006)


def way(s):
    """A point of the links' middle line at the length s: y, z, and the direction outwards."""
    run = ENDS[1] - ENDS[0]
    whole = 2 * run + 2 * pi * WAY_R
    s %= whole
    if s < run:
        return ENDS[0] + s, THICK, V((0, 0, -1))
    s -= run
    if s < pi * WAY_R:
        a = s / WAY_R - pi / 2
        n = V((0, cos(a), sin(a)))
        return ENDS[1] + n.y * WAY_R, Z0 + n.z * WAY_R, n
    s -= pi * WAY_R
    if s < run:
        sag = .010 * sin(pi * s / run) ** 2
        return ENDS[1] - s, Z0 + WAY_R - sag, V((0, 0, 1))
    a = (s - run) / WAY_R + pi / 2
    n = V((0, cos(a), sin(a)))
    return ENDS[0] + n.y * WAY_R, Z0 + n.z * WAY_R, n


def link():
    """One link of the track, flat, its outer side up; the file has it once."""
    X, L = M.Translation(LINK_AT), PITCH
    plates = [((TRACK_W, L * .80, .0085), X)]
    for x in (-.082, -.041, 0, .041, .082):                         # the knuckles of the hinge, those of the next link between them
        plates.append(((.0195, .016, .0165), X @ at(x, L * .44, 0)))
        if x < .08:
            plates.append(((.0195, .016, .0165), X @ at(x + .0205, -L * .44, 0)))
    lugs = [((w, .0090, .0185), X @ at(x, 0, .0125)) for x, w in ((-.075, .056), (0, .066), (.075, .056))]       # the grouser, in three pieces, and its stiffeners
    lugs += [((.007, L * .62, .0080), X @ at(x, 0, .0080)) for x in (-.100, -.036, .036, .100)]
    teeth = [((.0105, .024, .034), X @ at(x, 0, -.019, ry=.16 if x > 0 else -.16)) for x in (-.058, .058)]        # the guide teeth
    merged(plates, "link", .0016, [((TRACK_W, L * .80, .0100), X), ((.184, .016, .0165), X @ at(0, L * .44, 0))]).reach = .014
    merged(lugs + teeth, "link", .0022, [((.206, .0090, .0185), X @ at(0, 0, .0125))] + teeth).reach = .014
    for x in (-TRACK_W / 2 - .001, TRACK_W / 2 + .001):             # the pin's heads
        bolts([(V((x, L * .44, 0)), AX)], "link", X, .0060, .005)


def out(s, y, z):
    """A wheel's place: local z outwards."""
    return M.Translation((s * TRACK_X, y, z)) @ (AX if s > 0 else M.Rotation(-pi / 2, 4, "Y"))


def big(y, r, n):
    """A big wheel on its left: cast, with a dished web of n holes."""
    X = out(1, y, Z0) @ M.Rotation(.3 + y, 4, "Z")
    rim = [(r - .020, -.044), (r - .002, -.044), (r, -.040), (r, .040), (r - .002, .044), (r - .020, .044), (r - .022, .036), (r - .022, -.036)]
    skin(lambda u, v: X @ _round(rim + rim[:1], u, v), 96, 32, "wheel", (24, [0, 1 / 8, 4 / 8, 6 / 8, 1]), 0, .006)
    disc(X, [(r - .017, .024), (r * .74, .010), (r * .42, .016), (.030, .022)], "wheel", [(*c, .0175) for c in around(r * .62, n)], .008, (24, 2), 200, 40, 1).reach = .016
    lathe([(0, -.002), (r * .84, -.002), (r * .84, .001), (0, .001)], "tar", X, 48, lo=False)       # (behind its holes)
    lathe([(0, -.040), (.044, -.040), (.044, .020), (.040, .034), (.026, .038), (.024, .050), (.015, .053), (0, .053)], "wheel", X, 40, lo=16)
    bolts([(V((*c, .030)), M()) for c in around(.0350, 6)], "steel", X, .0062, .008)


def small(i, s, m):
    """A small wheel: the i-th from the front."""
    X, r = out(s, SMALL[i], LOW) @ M.Rotation(1.1 * i + .4 * s, 4, "Z"), SMALL_R
    lathe([(r - .018, -.040), (r - .002, -.040), (r, -.036), (r, .036), (r - .002, .040), (r - .018, .040), (r - .018, .030), (r - .020, .014), (.020, .020), (0, .020), (0, -.02), (r - .018, -.02)], m, X, 64, lo=24)
    lathe([(0, .012), (.030, .012), (.030, .034), (.024, .042), (.012, .044), (0, .044)], "wheel", X, 32, lo=14)
    bolts([(V((*c, .020)), M()) for c in around(.0500, 5)], "rusty", X, .0070, .009)
    bolts([(V((0, 0, .046)), M())], "steel", X, .0105, .010)


def rolling():
    """What runs, once each: a tooth of the sprocket points straight back, the game turns it into the joints (TrackPath.Tooth)."""
    bind(LINK, texel=2.2)
    link()
    bind(IDLER, texel=1.1)
    big(ENDS[0], WHEEL_R, 6)
    bind(SPROCKET, texel=1.1)
    big(ENDS[1], WHEEL_R - .010, 5)
    tooth = lambda k, x: M.Translation((TRACK_X + x, ENDS[1], Z0)) @ M.Rotation(2 * pi * k / TEETH, 4, "X") @ M.Translation((0, WAY_R - .009, 0))
    merged([((.0300, .030, .013), tooth(k, x)) for k in range(TEETH) for x in (-.022, .022)], "link", .003)
    bind(ROLLER, texel=1.1)
    small(0, 1, "wheel")
    bind(ODD, texel=1.1)
    small(1, -1, "rubber")


def carriage(s):
    """What carries them, and stays on the floor: the axles, two beams, a pack of leaf springs."""
    side = AX if s > 0 else M.Rotation(-pi / 2, 4, "Y")
    for y in ENDS:
        pipe(V((s * .262, y, Z0)), V((s * (TRACK_X - .02), y, Z0)), .024, "rusty", 24)
    lathe([(0, 0), (.095, 0), (.088, .030), (.060, .052), (0, .052)], "cast", M.Translation((s * .275, ENDS[1], Z0)) @ side, 40, lo=16)
    for y in SMALL:
        pipe(V((s * .325, y, LOW)), V((s * TRACK_X, y, LOW)), .013, "steel", 18)
    x = s * .336
    box((.026, .270, .040), "rusty", at(x, (SMALL[0] + SMALL[1]) / 2, LOW + .012), .004)
    box((.030, ENDS[1] - ENDS[0], .036), "rusty", at(s * .306, (ENDS[0] + ENDS[1]) / 2, Z0 + .020), .004)
    mid, top = (SMALL[0] + SMALL[1]) / 2, .286
    for k in range(4):
        half = .150 - .032 * k
        leaf = lambda u, v: V((s * (TRACK_X - .004) + s * (.5 - u) * -.038, mid + (2 * v - 1) * half, top + .0068 * k - .052 * ((2 * v - 1) * half / .150) ** 2))
        thin(leaf, 3, 26, .0056, "steel" if k % 2 else "rusty", grid=(1, 8), bevel=.0008)
    X = at(s * (TRACK_X - .004), mid, top + .010)
    box((.048, .034, .040), "wheel", X, .004)
    for y in (-.012, .012):
        bolts([(V((.012 * a, y, .022)), M()) for a in (-1, 1)], "steel", X, .0050, .010)
    pipe(V((s * .300, mid, top - .008)), V((s * (TRACK_X - .02), mid, top - .008)), .012, "rusty", 18)
    for e in (-1, 1):                                               # the shackles between the springs and the beam
        y = mid + e * .146
        pipe(V((s * .325, y, top - .052)), V((s * (TRACK_X + .020), y, top - .052)), .0080, "steel", 14)
        box((.012, .022, .110), "rusty", at(s * .338, y - e * .008, top - .100), .003)


def tracks():
    bind(TRACKS)
    for s in (-1, 1):
        carriage(s)
    rolling()


# --------------------------------------------------------------------------- its works

HOUSE = V((0, .250, 0))
SHELL = ((0, .200, .186, DECK), (.10, .199, .185, .390), (.55, .176, .168, .640), (.82, .156, .152, .792), (.90, .144, .140, .818), (.95, .118, .114, .8295), (1, .001, .001, .834))


def house(u, v, off=0.0):
    a, b, z = prof(SHELL, v)
    c, s = power(2 * pi * u, 5.0)
    a2, b2, z2 = prof(SHELL, max(0, v - .01))
    slope = 0 if v > .9 else (a2 - a) / max(1e-6, z - z2)
    n = V((c * abs(c), s * abs(s), slope)).normalized() if v < .9 else V((0, 0, 1))
    p = HOUSE + V((c * a, s * b, z))
    return p + n * (off - .010 * bump((p - V((.170, .150, .720))).length, .050))


def flank(side, y, z, off=0.0):
    """The cover's skin on a side, at y and the height z."""
    v = float(np.interp(z, [r[3] for r in SHELL], [r[0] for r in SHELL]))
    for _ in range(3):
        v += (z - prof(SHELL, v)[2]) / 560e-3
    b = prof(SHELL, v)[1]
    t = math.asin(max(-1, min(1, (y - HOUSE.y) / b * .985)))
    a = math.atan2(sin(t), 1 if abs(sin(t)) < .9 else cos(t))
    a = math.atan(max(-1, min(1, (y - HOUSE.y) / b)))
    return house((a / (2 * pi)) % 1 if side > 0 else (.5 - a / (2 * pi)) % 1, v, off)


def cover():
    """The sheet cover over the gears, with pressed slots; the filler; what the barrel's tail enters it by."""
    bind(STILL)
    skin(house, 160, 90, "paint", (36, [0, .10, .32, .55, .82, .86, .90, .95, 1]), .0014)
    for s in (-1, 1):
        n = 6 if s > 0 else 4
        for k in range(n):                                          # louvres: a dark slot under a pressed hood
            y, z = HOUSE.y + (.010 if s > 0 else -.062), .610 + .0235 * k
            w = .072 if s > 0 else .040
            f = lambda u, v: flank(s, y + w * (2 * u - 1), z + .017 * v, .0005 + .0105 * (1 - v) ** .7 * min(1, (1 - abs(2 * u - 1)) * 7) ** .5)
            thin(f if s < 0 else (lambda u, v: f(1 - u, v)), 30, 6, .0014, "paint", grid=(4, 1), dn=.0002)
            bar((.0030, 2 * w - .010, .006), "tar", M.Translation(flank(s, y, z, .0025)))
    base = [house(k / 90, .012, .004) for k in range(90)]
    loop(base, "rusty", .0070, .005)
    bolts([(house(u, .045, .002), M.Rotation(2 * pi * round(u * 4) / 4, 4, "Z") @ AX) for u in (.03, .97, .47, .53, .22, .28, .72, .78)], "rusty", None, .0070, .007)
    # the seam where its two halves meet, held by four toggles
    wire([[house(.125 + .5 * h + .0, v, .0008) for v in np.linspace(.03, .88, 16)] for h in (0, 1)], "tar", .0030, lo=False)
    F = at(-.015, .205, .832)
    lathe([(0, -.006), (.082, -.006), (.082, .006), (.078, .009), (0, .009)], "rusty", F, 48, lo=22)
    bolts([(V((*c, .011)), M()) for c in around(.0700, 8)], "steel", F, .0058, .006)
    lathe([(0, .008), (.052, .008), (.054, .012), (.054, .046), (.050, .052), (.020, .055), (0, .055)], "rubber", F, 48, lo=22)
    for k in range(18):
        box((.003, .006, .030), "rubber", F @ M.Rotation(2 * pi * k / 18, 4, "Z") @ at(.0545, 0, .030), .001, lo=False)
    wire([[F @ V((.056, .01, .034)), F @ V((.085, .02, .020)), F @ V((.108, .030, -.001))]], "steel", .0028)
    # the ring round the barrel's tail
    y = house(.75, .55).y
    lathe([(.090, 0), (.128, 0), (.132, .004), (.132, .014), (.116, .020), (.104, .021), (.102, .030), (.094, .030)], "cast", M.Translation((0, y + .006, AXIS.z)) @ AY, 56, lo=24)
    bolts([(V((x, y - .013, AXIS.z + z)), AY) for x, z in around(.1200, 8, .39)], "steel", None, .0078, .008)
    # a hose for the grease, as thick as a thumb, from the barrel down into the deck
    wire([[V((.150, -.250, .690)), V((.215, -.262, .672)), V((.243, -.235, .600)), V((.236, -.170, .480)), V((.212, -.090, .400)), V((.205, -.060, DECK))]], "rubber", .0105, 6)
    lathe([(0, 0), (.019, 0), (.019, .012), (.014, .016), (.014, .030), (0, .030)], "brass", frm((.140, -.250, .694), (.215, -.262, .672)), 6, lo=6)
    lathe([(0, 0), (.022, 0), (.022, .008), (.015, .020), (0, .020)], "steel", at(.205, -.060, DECK), 24)


def engine():
    """A moped's engine on the right fender: crankcase, finned cylinder, carburettor, a pipe that runs back to its silencer."""
    bind(STILL, texel=1.2)
    E = M.Translation(ENGINE) @ AY.inverted()                       # (local z backwards)
    lathe([(0, -.058), (.040, -.058), (.046, -.054), (.066, -.050), (.070, -.044), (.070, -.006), (.075, -.003), (.075, .003), (.070, .006), (.070, .046), (.062, .056), (.034, .060), (.030, .074), (0, .074)], "alloy", E, 56, lo=20)
    bolts([(V((*c, z)), M()) for c in around(.0580, 6, .3) for z in (-.053, .053)], "steel", E, .0055, .008)
    bolts([(V((*c, -.004)), M()) for c in around(.0730, 6)], "alloy", E, .0100, .022)
    box((.110, .100, .040), "rusty", at(ENGINE.x - .012, ENGINE.y, .424), .004)
    box((.150, .070, .010), "rusty", at(ENGINE.x - .030, ENGINE.y, FENDER + .006), .002)
    d = V((-.40, -.06, .915)).normalized()
    C = frm(ENGINE + d * .055, ENGINE + d * .20, (0, -1, 0))
    pipe(C @ V((0, 0, 0)), C @ V((0, 0, .150)), .043, "alloy", 36)
    for k in range(9):
        r = .064 if k < 6 else .060
        lathe([(0, 0), (r - .004, 0), (r, .0015), (r, .0030), (r - .004, .0045), (0, .0045)], "alloy", C @ at(0, .003 * sin(k * 2.2), .018 + .0142 * k), 48, lo=14)
    lathe([(0, .146), (.046, .146), (.044, .160), (.020, .167), (0, .167)], "alloy", C, 32)
    bolts([(V((*c, .148)), M()) for c in around(.0360, 4, .8)], "steel", C, .0062, .012)
    lathe([(0, .166), (.0105, .166), (.0105, .176), (.0065, .178), (.0065, .200), (.0040, .202), (.0040, .210), (0, .210)], "china", C, 20)
    lathe([(0, .196), (.0095, .196), (.0095, .218), (.005, .222), (0, .222)], "rubber", C, 18)
    wire([[C @ V((0, 0, .218)), C @ V((.02, -.02, .245)), V((-.260, .250, .740)), V((-.200, .200, .700)), V((-.165, .190, .665))]], "cable", .0046, 6)
    # the carburettor in front, its bell covered with gauze
    q = ENGINE + d * .125
    pipe(q + V((0, -.035, 0)), q + V((.004, -.085, .004)), .0150, "alloy", 20)
    lathe([(0, 0), (.021, 0), (.021, .052), (.017, .056), (.012, .075), (0, .075)], "brass", M.Translation(q + V((.004, -.092, -.034))), 28)
    lathe([(0, 0), (.018, 0), (.020, .010), (.030, .026), (.032, .030), (.028, .031), (0, .024)], "alloy", M.Translation(q + V((.004, -.104, .004))) @ AY, 32, lo=16)
    lathe([(0, .024), (.027, .026), (.022, .036), (0, .040)], "steel", M.Translation(q + V((.004, -.104, .004))) @ AY, 28)
    # fuel: from the tank's tap into it
    wire([[TANK + V((-.100, 0, -.078)), TANK + V((-.105, -.02, -.120)), V((-.235, .330, .760)), q + V((.040, -.095, .070)), q + V((.004, -.092, .040))]], "cableg", .0052, 6)
    # the pipe
    p = ENGINE + d * .075
    way_ = [p + V((-.040, 0, -.016)), p + V((-.090, .000, -.040)), V((-.430, .345, .520)), V((-.462, .330, .470)), V((-.466, .355, .452)), V((-.466, .400, .452))]
    wire([way_], "burnt", .0165, 8)
    lathe([(0, 0), (.026, 0), (.026, .008), (0, .008)], "burnt", frm(way_[0] + V((.006, 0, .003)), way_[1]), 24)
    X = M.Translation((-.466, .390, .452)) @ AY.inverted()
    lathe([(0, 0), (.020, 0), (.036, .022), (.038, .030), (.038, .034), (.036, .036), (.036, .170), (.038, .172), (.038, .176), (.036, .184), (.018, .206), (.018, .270), (.0145, .270), (.0145, .215), (0, .215)], "burnt", X, 40, lo=16)
    for y in (.455, .545):
        thin(lambda u, v: V((-.466 + .0395 * cos(pi * (1.2 - 1.4 * u)), y + .016 * (v - .5), .452 + .0395 * sin(pi * (1.2 - 1.4 * u)))), 24, 2, .002, "steel", grid=(10, 1))
        box((.010, .016, .032), "steel", at(-.498, y, .418), .002)
        box((.010, .016, .032), "steel", at(-.434, y, .418), .002)
    # its pulley, and the belt up to the crank's
    Y = M.Translation(DRIVE) @ AY.inverted()
    pipe(Y @ V((0, 0, -.066)), Y @ V((0, 0, .022)), .0110, "steel", 16)
    bind(PULLEY, texel=1.2)
    lathe([(0, -.015), (.040, -.015), (.040, -.012), (.031, -.003), (.031, .003), (.040, .012), (.040, .015), (.018, .017), (.018, .024), (0, .024)], "alloy", Y, 40, lo=16)
    bolts([(V((*c, .017)), M()) for c in around(.0280, 3)], "rusty", Y, .0060, .008)
    bind(STILL, texel=1.2)
    a, b, ra, rb = DRIVE, V((0, PULLEY_Y, AXIS.z)), .0345, PULLEY_R - .006
    g = (b - a).normalized()
    off = math.asin((rb - ra) / (b - a).length)
    t0 = math.atan2(g.z, g.x)
    arc = lambda c, r, f0, f1, n: [c + V((cos(f0 + (f1 - f0) * k / n), 0, sin(f0 + (f1 - f0) * k / n))) * r for k in range(n + 1)]
    belt = arc(b, rb, t0 - pi / 2 - off, t0 + pi / 2 + off, 26) + arc(a, ra, t0 + pi / 2 + off, t0 + 3 * pi / 2 - off, 10)
    wire([[*belt, belt[0], belt[1]]], "rubber", .0085, 2, tol=.0030)


TANK = V((0, .474, .922))


def tank():
    """The moped's tank, lashed on two brackets over the crank."""
    bind(STILL)
    T = M.Translation(TANK) @ AX
    lathe([(0, -.182), (.030, -.180), (.058, -.170), (.072, -.150), (.075, -.130), (.0745, 0), (.075, .130), (.072, .150), (.058, .170), (.030, .180), (0, .182)], "tank", T, 64, lo=24)
    for x in (-.138, .138):
        loop([V((x, TANK.y + .0755 * cos(a), TANK.z + .0755 * sin(a))) for a in np.linspace(0, 2 * pi, 40, endpoint=False)], "tank", .0032, lo=False)
    for x in (-.085, .085):
        thin(lambda u, v: V((x + .024 * (.5 - v), TANK.y + .0775 * cos(2 * pi * u), TANK.z + .0775 * sin(2 * pi * u))), 60, 2, .0022, "steel" if x > 0 else "leather", grid=(18, 1))
        box((.030, .110, .012), "rusty", at(x, TANK.y - .040, TANK.z - .084), .003)
        rows = [V((x, .375, .800)), V((x, .425, .818)), V((x, .470, .842))]
        wire([rows], "rusty", .0110)
        box((.020, .018, .026), "steel", at(x, TANK.y - .080, TANK.z + .010), .003)
    lathe([(0, 0), (.026, 0), (.026, .008), (.022, .010), (.022, .016), (.029, .018), (.029, .030), (.024, .034), (0, .034)], "chrome", at(.030, TANK.y, TANK.z + .072), 32)
    lathe([(0, 0), (.010, 0), (.010, .020), (.007, .022), (.007, .034), (0, .034)], "brass", at(-.100, TANK.y, TANK.z - .106), 16)


def crank():
    bind(CRANK, texel=1.1)
    X = M.Translation((0, 0, AXIS.z)) @ AY.inverted()               # (local z is y)
    pipe(X @ V((0, 0, .430)), X @ V((0, 0, .606)), .0190, "steel", 28)
    r = PULLEY_R
    ring = [(r - .016, PULLEY_Y - .014), (r, PULLEY_Y - .014), (r, PULLEY_Y - .011), (r - .011, PULLEY_Y - .004), (r - .011, PULLEY_Y + .004), (r, PULLEY_Y + .011), (r, PULLEY_Y + .014), (r - .016, PULLEY_Y + .014), (r - .018, PULLEY_Y), (r - .016, PULLEY_Y - .014)]
    skin(lambda u, v: X @ _round(ring, u, v), 96, 36, "cast", (26, [0, 1 / 9, 3 / 9, 5 / 9, 7 / 9, 1]), 0, .006)
    lathe([(0, PULLEY_Y - .022), (.034, PULLEY_Y - .022), (.036, PULLEY_Y - .018), (.036, PULLEY_Y + .020), (.028, PULLEY_Y + .026), (0, PULLEY_Y + .026)], "cast", X, 32)
    for k in range(5):
        Y = X @ M.Rotation(2 * pi * k / 5 + .5, 4, "Z")
        loft([[V((x, a * w, PULLEY_Y + b * .0065)) for a, b in ((-1, -.6), (0, -1.2), (1, -.6), (1, .6), (0, 1.2), (-1, .6))] for x, w in ((.030, .0125), (.060, .0095), (r - .014, .0110))], "cast", Y)
    # the arm: forged, bent back and widened at both ends, a wing screw through its eye
    A = X @ M.Rotation(radians(-50), 4, "Z")
    rows = []
    for t in np.linspace(0, 1, 26):
        x, z = -.024 + .226 * t, .588 + .026 * (1 - cos(pi * min(1, t * 1.25))) / 2
        w = .0155 + .0140 * bump(x, .030) + .0045 * bump(x - .188, .022)
        w *= math.sqrt(max(.08, 1 - max(0, abs(t - .5) - .44) / .06 * .92))
        rows.append([V((x, a * w, z + b * .0095)) for a, b in ((-1, -.55), (-.6, -1), (.6, -1), (1, -.55), (1, .55), (.6, 1), (-.6, 1), (-1, .55))])
    loft(rows, "cast", A, [0, 1, 3, 6, 10, 14, 18, 21, 24, 25])
    lathe([(0, .594), (.017, .594), (.017, .604), (.011, .608), (.011, .626), (0, .628)], "steel", X, 24)
    for s in (-1, 1):
        q = [[V((s * (.006 + .034 * t), a * .0045, .616 + .010 * t + b * (.008 + .008 * t * (1 if t < .8 else .5)))) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for t in np.linspace(0, 1, 6)]
        loft(q, "steel", X @ M.Rotation(.9, 4, "Z"), [0, 3, 5])
    G = A @ at(.180, 0, 0)
    lathe([(0, .622), (.0170, .622), (.0170, .632), (.0085, .634), (.0085, .760), (.0125, .761), (.0125, .768), (0, .770)], "steel", G, 24)
    lathe([(.009, .637), (.0200, .637), (.0210, .641), (.0205, .648), (.0190, .650), (.0220, .666), (.0262, .690), (.0255, .714), (.0195, .738), (.0190, .744), (.0215, .750), (.0195, .757), (.009, .758)], "handle", G, 40, lo=14)
    lathe([(.0205, .637), (.0222, .638), (.0222, .648), (.0200, .649)], "brass", G, 32, lo=False)


# --------------------------------------------------------------------------- the lens on its stalk, and what rides along

def stalk():
    bind(STILL, texel=1.2)
    x, y, z = STALK_AT
    box((.080, .080, .010), "rusty", at(x, y, FENDER + .004), .002)
    bolts([(V((x + a, y + b, FENDER + .012)), M()) for a in (-.028, .028) for b in (-.028, .028)], "steel", None, .0060, .006)
    lathe([(0, 0), (.026, 0), (.024, .006), (.016, .012), (.0145, .030), (.0145, z - FENDER - .014), (0, z - FENDER - .014)], "chrome", at(x, y, FENDER + .006), 28)
    lathe([(0, -.046), (.021, -.046), (.022, -.042), (.022, -.004), (.020, 0), (0, 0)], "cast", M.Translation(STALK_AT), 28)
    # a strut to the barrel: a flat bar, bent, bolted to a boss
    way_ = ((0, .172, -.215, .668), (.35, .245, -.212, .678), (.75, .330, -.204, .692), (1, .372, -.200, .696))
    thin(lambda u, v: V(prof(way_, v)) + V((0, .006, .026 * (.5 - u))), 2, 24, .006, "rusty", grid=(1, 5), bevel=.0008)
    bolts([(V((.182, -.222, .669)), AY)], "steel", None, .0085, .010)
    lathe([(.0150, -.017), (.0215, -.017), (.0215, .017), (.0150, .017)], "rusty", at(x, y, .696), 24, lo=12)

    bind(STALK, texel=1.5)
    S = M.Translation(STALK_AT)
    lathe([(0, .001), (.019, .001), (.021, .004), (.021, .020), (.013, .026), (.0085, .030), (0, .030)], "brass", S, 28)
    spring(S, .0125, .030, .100, 9, .0026)
    lathe([(0, .098), (.0145, .098), (.0145, .112), (.0080, .118), (.0080, .345), (0, .345)], "chrome", S, 24)
    kit.coil(S, .0095, .200, .262, 7, .010, "gauze")            # (snapped once, and splinted)
    wire([[S @ V((.013, .004, .190)), S @ V((.0125, .003, .270))]], "steel", .0036)
    E = M.Translation((EYE_AT.x, STALK_AT.y, EYE_AT.z)) @ AY        # (local z forwards from the stalk's line)
    wire([[E @ V((s * .046, 0, 0)) for s in (1,)] + [E @ V((.047, -.030, 0)), E @ V((.026, -.056, 0)), E @ V((0, -.060, 0)), E @ V((-.026, -.056, 0)), E @ V((-.047, -.030, 0)), E @ V((-.046, 0, 0))]], "steel", .0052, 6)
    for s in (-1, 1):
        lathe([(0, 0), (.011, 0), (.011, .008), (.006, .010), (.006, .015), (0, .015)], "brass", E @ at(s * .041, 0, 0) @ (AX if s > 0 else M.Rotation(-pi / 2, 4, "Y")), 20)
    lathe([(0, -.052), (.012, -.051), (.028, -.040), (.038, -.022), (.041, .000), (.041, .036), (.0460, .038), (.0470, .042), (.0470, .052), (.0440, .056), (.0375, .057), (.0355, .050), (.0330, .044), (0, .044)], "paint", E, 56, lo=24)
    lathe([(.0365, .0565), (.0395, .0600), (.0455, .0590), (.0480, .0530), (.0480, .0440), (.0470, .0430)], "chrome", E, 56, lo=28)
    bolts([(E @ V((*c, .0600)), AY) for c in around(.0425, 3, .5)], "steel", None, .0032, .003)
    lathe([(0, -.058), (.010, -.058), (.010, -.049), (0, -.049)], "rubber", E, 16)
    wire([[E @ V((0, 0, -.054)), E @ V((.004, -.020, -.070)), E @ V((.010, -.070, -.050)), S @ V((.010, .012, .285)), S @ V((.010, .011, .180)), S @ V((.016, .014, .115)), S @ V((.0245, .010, .060)), S @ V((.020, .012, .015))]], "cable", .0036, 6)
    f = lambda u, v: V((.0490 * sin(radians(170) * (u - .5)), .0490 * cos(radians(170) * (u - .5)), .036 + .046 * v * (1 - .45 * abs(2 * u - 1) ** 3)))
    thin(f, 36, 6, .0016, "rusty", E, grid=(14, 1), dn=.0008)       # (a hood of a cut can)
    bind(to("Eye", "eye"))
    lathe([(0, .0435), (.0345, .0435), (.0330, .0500), (.0250, .0560), (.0130, .0595), (0, .0605)], "lit", E, 40, lo=24)


def belongings():
    bind(STILL)
    # spare links on its left fender, on two studs
    s = 1
    for k in range(3):
        X = at(.408, .040 + .0555 * k, FENDER + .014 + .001 * k, rz=.02 * k)
        merged([((TRACK_W, .046, .0085), X), *[((.0195, .016, .0165), X @ at(x, .025 * w, 0)) for x in (-.082, -.041, 0, .041, .082) for w in (-1, 1)]], "link", .0016, [((TRACK_W, .053, .011), X)])
        merged([((w, .009, .0185), X @ at(x, 0, .0125)) for x, w in ((-.075, .056), (0, .066), (.075, .056))], "link", .002, [((.206, .009, .0185), X @ at(0, 0, .0125))])
    bar((.030, .180, .006), "rusty", at(.408, .096, FENDER + .039), .001)
    bolts([(V((.408, y, FENDER + .045)), M()) for y in (.012, .180)], "steel", None, .0085, .010)
    # a roll of tools in canvas behind them, two straps
    T = at(.405, .425, FENDER + .046, rz=.05) @ AY.inverted()

    def roll(u, v):
        a, z = 2 * pi * u, (2 * v - 1) * .118
        r = .044 + .004 * u - .006 * (bump(z - .060, .016) + bump(z + .055, .016)) + .0018 * sin(9 * a + 30 * z) * abs(z) / .118 + .002 * sin(3 * a)
        return V((1.08 * r * cos(a), .92 * r * sin(a), z + .006 * sin(2 * a)))
    skin(lambda u, v: T @ roll(u, v), 80, 60, "canvas", (18, [0, .20, .27, .36, .65, .75, .82, 1]), .0010)
    for e in (0, 1):
        cap([T @ roll(k / 18, e) for k in range(18)], "canvas")
        for x, r0, h in ((.012, .0085, .030), (-.016, .0070, .018), (.002, .0060, .040)):       # ends of what is rolled in it
            pipe(T @ V((x, .010 - abs(x) * .6, (2 * e - 1) * .100)), T @ V((x, .010 - abs(x) * .6, (2 * e - 1) * (.120 + h * (1 if e else .5)))), r0, "steel", 12)
    for z in (-.055, .060):
        thin(lambda u, v: T @ V((1.08 * .0425 * cos(-2 * pi * u), .92 * .0425 * sin(-2 * pi * u), z + .020 * (v - .5))), 40, 2, .0025, "leather", grid=(18, 1))
        box((.022, .024, .006), "steel", T @ at(.018, -.0395, z, rz=-.45) @ M.Rotation(pi / 2, 4, "X"), .002)
    # a crowbar in two clips on the right one
    P = [V((-.420, -.300, FENDER + .040)), V((-.432, -.322, FENDER + .044)), V((-.458, -.325, FENDER + .030)), V((-.464, -.290, FENDER + .016)), V((-.462, -.240, FENDER + .016)), V((-.452, .000, FENDER + .016)), V((-.444, .190, FENDER + .016)), V((-.442, .230, FENDER + .022))]
    wire([P], "steel", .0095, 8)
    for y in (-.180, .110):
        x = -.459 + (y + .18) * .035
        thin(lambda u, v: V((x + (2 * u - 1) * .028, y + .018 * (v - .5), FENDER + .004 + .0245 * max(0, 1 - abs(2 * u - 1) * 1.45) ** .35)), 24, 2, .002, "rusty", grid=(9, 1))
        bolts([(V((x + a * .023, y, FENDER + .007)), M()) for a in (-1, 1)], "steel", None, .0050, .005)
    # a steel rope coiled on the deck behind, and the cable that feeds the lens
    for k in range(4):
        loop([V((.03 + (.150 - .010 * (k % 2)) * cos(a), .515 + .050 * sin(a) + .003 * k, DECK + .009 + .012 * k)) for a in np.linspace(0, 2 * pi, 28, endpoint=False)], "rusty", .0068, .0060)
    wire([[V((STALK_AT.x + .016, STALK_AT.y + .012, .700)), V((STALK_AT.x + .018, STALK_AT.y + .016, .560)), V((STALK_AT.x + .020, STALK_AT.y + .030, .430)), V((.330, -.080, FENDER + .008)), V((.300, .060, FENDER + .008)), V((.240, .130, .420)), V((.190, .150, .440))]], "cable", .0046, 6)
    for z in (.480, .600):
        lathe([(.0150, 0), (.0195, 0), (.0195, .010), (.0150, .010)], "gauze", at(STALK_AT.x + .003, STALK_AT.y + .003, z), 20, lo=False)


def baked_with(p):
    """What moves over another part is baked away from it; the wheels stand clear of each other."""
    own = {"Eye": "stalk", "AccentStalk": "stalk", "AccentDrill": "drill", "AccentCrank": "crank", "Pulley": "pulley", "BodyTracks": "tracks", "Link": "link"}
    return own.get(str(p.bind)) or ("wheels" if str(p.bind) in ("Idler", "Sprocket", "Roller", "RollerOdd") else "body")


# the most each part does in the game: Assets/_Game/Scripts/Core/Enemies/GrinderDrive.cs, change them together
LOOK, WHIP = 38, 5                              # MaxGaze, MaxWhip: the stalk turns and sways, degrees
SHAKE, TIP_OVER = .005, 1.3                     # MaxShift, MaxTip: what stands on the tracks, metres and degrees


def on_way(k, s):
    """The file's link moved to be the k-th from way()'s beginning (TrackPath.Link)."""
    (y0, z0, _), (y1, z1, _) = way(k * PITCH + s), way((k + 1) * PITCH + s)
    t = V((0, y1 - y0, z1 - z0)).normalized()
    X = M(((1, 0, 0, 0), (0, -t.y, t.z, 0), (0, -t.z, -t.y, 0), (0, 0, 0, 1)))
    return M.Translation((0, (y0 + y1) / 2, (z0 + z1) / 2)) @ X @ M.Translation((0, -LINK_AT.y, -LINK_AT.z))


def tooth_at(s):
    """Degrees from straight back up to the first joint on the sprocket (TrackPath.Tooth)."""
    run = ENDS[1] - ENDS[0]
    return math.degrees((math.ceil((run - s) / PITCH) * PITCH + s - run) / WAY_R) - 90


def check(c):
    near = lambda q, r=.06: math.hypot(q.x - AXIS.x, q.z - AXIS.z) < r
    for a in range(0, 360, 5):
        c.cut("auger", "AccentDrill", c.about(AXIS, -a, "Y"), ["Body"], lambda q: near(q, .13) and (q.y > -.03 or q.y < -.40))    # (its shaft goes through the back and the dark disc)
        c.cut("crank", "AccentCrank", c.about(AXIS, -a, "Y"), ["Body", "Pulley"], lambda q: near(q, .05) and q.y < .47 or .48 < q.y < .52)       # (the belt lies in its groove)
        c.cut("small wheel", "Pulley", c.about(DRIVE, -a, "Y"), ["Body"], lambda q: math.hypot(q.x - DRIVE.x, q.z - DRIVE.z) < .046 or .49 < q.y < .51)
    foot = lambda q: (q - STALK_AT).length < .035
    for turn in range(-LOOK, LOOK + 1, 19):
        for x, y in ((0, 0), (WHIP, 0), (-WHIP, 0), (0, WHIP), (0, -WHIP)):
            X = c.about(STALK_AT, x, "X") @ c.about(STALK_AT, y, "Y") @ c.about(STALK_AT, turn, "Z")
            for part in ("AccentStalk", "Eye"):
                c.cut("lens", part, X, ["Body"], foot)
    rests = lambda q: q.y > ENDS[1] - .1 and abs(q.x) < .33 or abs(q.x) < .35 and abs(q.z - Z0) < .05     # (the axles go into the hull)
    for x in (-1, 1):
        for y in (-1, 1):
            for z in (-1, 0, 1):
                X = M.Translation((SHAKE * x, SHAKE * y, SHAKE * z)) @ c.about((0, 0, 0), TIP_OVER * y, "X") @ c.about((0, 0, 0), TIP_OVER * x, "Y")
                c.cut("hull", "Body", X, ["BodyTracks"], rests)
                for s in (-1, 1):
                    for k in range(LINKS):
                        if abs(k * PITCH - .75 * LINKS * PITCH) < .55 or z < 0:
                            c.cut("hull over the track", "Link", X.inverted() @ on_way(k, 0) if s > 0 else X.inverted() @ M.Translation((-2 * TRACK_X, 0, 0)) @ on_way(k, 0), ["Body"])
    for step in (0, .25, .5, .75):
        s = PITCH * step
        spin = {"Idler": c.about((0, ENDS[0], Z0), math.degrees(s / WAY_R), "X"), "Sprocket": c.about((0, ENDS[1], Z0), tooth_at(s), "X"), "Roller": None}
        hinge = lambda q: math.hypot(q.y - ENDS[1], q.z - Z0) > WHEEL_R - .012                                  # (its teeth stand in the joints)
        for k in range(LINKS):
            X = on_way(k, s)
            c.cut("track", "Link", X, {"Idler": spin["Idler"], "Roller": None, "BodyTracks": None})
            c.cut("track", "Link", X, {"Sprocket": spin["Sprocket"]}, hinge)
            c.cut("track on the right", "Link", M.Translation((-2 * TRACK_X, 0, 0)) @ X, ["RollerOdd", "BodyTracks"])
    hub = lambda q: min(math.hypot(q.y - y, q.z - z) for y, z in ((ENDS[0], Z0), (ENDS[1], Z0), (SMALL[0], LOW), (SMALL[1], LOW))) < .05
    for a in range(0, 360, 30):
        for part, y, z in (("Idler", ENDS[0], Z0), ("Sprocket", ENDS[1], Z0), ("Roller", SMALL[0], LOW), ("RollerOdd", SMALL[1], LOW)):
            c.cut("wheel", part, c.about((0, y, z), a, "X"), ["BodyTracks", "Body"], hub)
    c.cut("wheel", "Roller", M.Translation((0, SMALL[1] - SMALL[0], 0)), ["Sprocket", "BodyTracks"], hub)


def build():
    kit.PARTS.clear()
    materials()
    group("Driller")
    casting()
    funnel()
    drill()
    hull()
    for s in (-1, 1):
        fender(s)
    tracks()
    cover()
    engine()
    tank()
    crank()
    stalk()
    belongings()
