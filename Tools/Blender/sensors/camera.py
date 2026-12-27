"""The security camera: a Soviet works' television camera hung from the ceiling on a turntable and a fork. Front is -y, its left +x,
metres; the origin is where the game puts it, CEILING under the room's ceiling.

What the game turns: Fork about the upright through the origin; Head, with it, about the axis along x at TILT_AT."""
import math
from math import cos, pi, radians, sin

import bmesh
from mathutils import Matrix as M, Vector as V

from guards.kit import AX, AY, at, bind, bolts, box, hose, lathe, motor, pipe, put, wire
from nurses.stuff import bar, plate, to
from sensors.common import rounded, rows
from workers.truck import loop, thin

CEILING = .30
TILT_AT = V((0, 0, -.050))
A, B, CORNER = .112, .092, .034                 # the housing: half width, half height, corners
BACK, FRONT = .165, -.150
LENS = V((0, -.192, TILT_AT.z))                 # the middle of its glass

STILL, FORK, HEAD = to("Body", "body"), to("Fork", "fork"), to("Head", "head")
H = M.Translation(TILT_AT)


def shell(u, y, off=0.0):
    """The housing's skin at the share u of the way round and the depth y."""
    a, b = rows(((FRONT, A, B), (.110, A, B), (.150, A - .006, B - .006), (BACK, A - .024, B - .024)), y)
    x, z, nx, nz = rounded(u, a, b, CORNER)
    soft = min(1, max(0, (y - FRONT - .050) / .012), max(0, (.118 - y) / .012))
    under = min(1, max(0, (z + .060) / .02))                        # (its floor is smooth)
    off += .0024 * soft * under * (abs(sin(pi * u * 58)) ** .6 * 2 - 1)
    hit = .008 * math.exp(-((V((x, y, z)) - V((A, .060, .050))).length / .045) ** 2)
    return V((x + nx * (off - hit), y, z + nz * (off - hit)))


def housing():
    bind(HEAD)
    plate(lambda u, v: shell(u, BACK + (FRONT - BACK) * v), 460, 60, .003, "hammer", H, dn=.0010, grid=(48, [0, .05, .12, .17, .25, .33, .42, .52, .7, .9, 1]), low=lambda u, v: shell(u, BACK + (FRONT - BACK) * v))
    back = lambda u, v: V((*(c * (1 - v) for c in rounded(1 - u, A - .024, B - .024, CORNER)[:2]), 0)).xzy + V((0, BACK - .001, 0))
    thin(back, 64, 8, .002, "hammer2", H, grid=(28, 1))
    # a flange where its front is bolted on
    for y, m in ((-.098, "hammer2"), (-.108, "hammer2")):
        loop([H @ shell(k / 60, y, .0028) for k in range(60)], m, .0042)
    bolts([(shell(u, -.103, .006), M.Rotation(pi / 2 if abs(shell(u, 0).x) > A - .01 else 0, 4, "Y")) for u in (.04, .19, .31, .46, .69, .81)], "rusty", H, .0052, .006)
    # the back: a plug socket, cooling slots, the works' number plate
    for k in range(5):
        box((.080, .006, .0060), "tar", H @ at(-.022, BACK + .001, .046 - .014 * k), .002, lo=False)
    lathe([(0, 0), (.021, 0), (.021, .008), (.016, .010), (.016, .024), (0, .024)], "cast", H @ at(.052, BACK, -.030) @ AY.inverted(), 28)
    box((.062, .003, .030), "brass", H @ at(-.026, BACK + .002, -.040), .001)


def face():
    """The tube's glass in its black rubber, under a tin hood."""
    bind(HEAD, texel=1.2)
    ring = ((0, .000, -.006), (.25, -.014, .000), (.6, -.020, -.006), (1, -.006, -.022))

    def lip(u, v):
        y, e = rows(ring, v)
        x, z, nx, nz = rounded(u, A, B, CORNER)
        return V((x + nx * e, FRONT + y, z + nz * e))
    thin(lip, 128, 18, .003, "rubber", H, grid=(48, [0, .25, .6, 1]))

    hood = lambda v: -.108 - .128 * v                               # (from the flange to its peak)

    def keep(u, v):
        x, z, *_ = rounded(u, A + .008, B + .008, CORNER + .008)
        slope = -.050 + .085 * v ** 1.2                             # it hangs over the top and the sides, cut back at a slant
        return z - slope

    def tin(u, v):
        x, z, nx, nz = rounded(u, A + .006, B + .006, CORNER + .006)
        flare = .012 * v * v
        bent = .010 * math.exp(-((V((x, z, 0)) - V((A * .45, B, 0))).length / .055) ** 2) * v ** 2     # it was hit from above
        return V((x + nx * (flare - bent), hood(v) + .3 * bent, z + nz * (flare * .6 - bent)))
    plate(tin, 220, 44, .0024, "hammer2", H, g=keep, dn=.0012, tris=520, back=1)
    bind(to("Eye", "eye"))
    # the tube's bulging glass
    bm, low = bmesh.new(), bmesh.new()
    for mesh, n, m in ((bm, 64, 10), (low, 36, 5)):
        a, b, r = A - .021, B - .021, CORNER
        rings = []
        for j in range(m):
            k = 1 - j / m
            rings.append([mesh.verts.new((rounded(i / n, a, b, r)[0] * k, FRONT - .010 - .032 * (1 - k ** 2.4), rounded(i / n, a, b, r)[1] * k)) for i in range(n)])
        tip = mesh.verts.new((0, FRONT - .042, 0))
        for p, q in zip(rings, rings[1:]):
            for i in range(n):
                mesh.faces.new((p[i], p[(i + 1) % n], q[(i + 1) % n], q[i]))
        for i in range(n):
            mesh.faces.new((rings[-1][i], rings[-1][(i + 1) % n], tip))
    put(bm, "lit", H, 0, lo=low)


def belongings():
    """What was put on it since: an ear, a rod aerial, a lamp, tape."""
    bind(HEAD, texel=1.2)
    # the microphone, on its right cheek
    X = H @ at(-A - .020, -.074, .010) @ AY
    lathe([(0, -.036), (.012, -.036), (.0145, -.030), (.0145, .010), (.0165, .012), (.0165, .018), (0, .018)], "cast", X, 28)
    lathe([(0, .018), (.0150, .018), (.0150, .028), (.0110, .036), (0, .039)], "chrome", X, 28)
    for z in (-.018, .002):
        bar((.022, .012, .006), "steel", H @ at(-A - .006, -.074 - z, .010), .001)
    wire([[H @ V(p) for p in ((-A - .020, -.040, .010), (-A - .012, -.022, .034), (-A - .009, .012, .040), (-A - .010, .050, .030), (-A + .004, .062, .026))]], "cable", .0030)
    # a tuning knob on its left cheek
    K = H @ at(A, -.050, -.045) @ AX
    lathe([(0, 0), (.021, 0), (.021, .006), (.0155, .008), (.0145, .022), (.0125, .024), (0, .024)], "knob", K, 36)
    # an aerial wound round a screw, bent back
    lathe([(0, 0), (.010, 0), (.010, .007), (.0055, .010), (.0055, .018), (0, .018)], "chrome", H @ at(.066, .125, B - .006, rx=radians(-50)), 24)
    P = [(.066, .130, B + .004), (.064, .155, B + .002), (.060, .180, B - .007), (.057, .208, B - .006)]      # (flat: hung down, it goes under the fork)
    wire([[H @ V(p) for p in P]], "steel", .0024)
    lathe([(0, -.0055), (.004, -.004), (.0055, 0), (.004, .004), (0, .0055)], "chrome", H @ at(*P[-1]), 16, lo=8)
    # blue tape round the front, where the flange leaks light
    thin(lambda u, v: shell(.055 + .135 * u, -.086 + .026 * v + .004 * sin(9 * u), .0050), 40, 6, .001, "tape", H, grid=(10, 1), dn=.0010)
    # the tilt drive's hubs
    bind(HEAD)
    for s in (-1, 1):
        pipe(H @ V((s * (A - .004), 0, 0)), H @ V((s * (A + .012), 0, 0)), .024, "cast", 28)


def fork():
    bind(FORK)
    x, z0, z1 = A + .024, TILT_AT.z, .168
    lathe([(0, .172), (.052, .172), (.056, .178), (.056, .196), (.050, .200), (.050, .222), (.058, .226), (.058, .240), (0, .240)], "cast", M(), 44)
    bolts([(V((.050 * cos(a), .050 * sin(a), .243)), M()) for a in [2 * pi * i / 6 + .3 for i in range(6)]], "rusty", None, .005, .004)
    way = ((0, -x, z0 - .024), (.32, -x, z1 - .035), (.36, -x + .010, z1 - .010), (.40, -x + .035, z1), (.60, x - .035, z1), (.64, x - .010, z1 - .010), (.68, x, z1 - .035), (1, x, z0 - .024))

    def strap(u, v):                                                # a flat bar bent into a fork, narrowing to the hubs
        a, z = rows(way, v)
        w = .026 + .014 * max(0, 1 - abs(2 * v - 1) * 1.4)
        return V((a, (2 * u - 1) * w, z))
    thin(strap, 6, 90, .006, "hammer2", None, grid=(1, [0, .16, .32, .34, .36, .40, .5, .60, .64, .66, .68, .84, 1]), dn=.0006, bevel=.001)
    motor(M.Translation((x + .018, 0, z0)) @ AX, .036, .030, "cast")
    lathe([(0, 0), (.026, 0), (.026, .006), (.012, .008), (.012, .016), (0, .016)], "steel", M.Translation((-x - .002, 0, z0)) @ M.Rotation(-pi / 2, 4, "Y"), 28)
    # its armoured cable, from the turntable to the hub
    hose([(.030, .046, .205), (.060, .085, .190), (.128, .098, .130), (.172, .070, .040), (.170, .030, -.030), (x + .030, .006, z0)], .0085, "steel", .0055)


def mount():
    bind(STILL)
    z = CEILING
    box((.190, .150, .010), "hammer2", at(0, 0, z - .005), .002)
    bolts([(V((sx * .078, sy * .058, z - .013)), M()) for sx in (-1, 1) for sy in (-1, 1) if (sx, sy) != (1, 1)], "rusty", None, .0085, .007)
    lathe([(0, .238), (.040, .238), (.040, .256), (.030, .262), (.030, .278), (.052, .291), (0, .291)], "cast", M(), 36)
    box((.052, .040, .034), "cast", at(-.055, .046, z - .026), .004)
    pipe((-.055, .066, z - .026), (-.055, .096, z - .026), .010, "steel", 18)
    hose([(-.055, .092, z - .026), (-.055, .122, z - .030), (-.055, .140, z - .014), (-.055, .146, z + .012)], .0090, "steel", .0055)


def build():
    for f in (housing, face, belongings, fork, mount):
        f()
