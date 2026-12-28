"""What every nurse wears, whichever her dress: the belt with its vials and the mallet's bracket — and the pieces her three
dresses are cut from (uniform.py, brace.py, short.py): the bodice's back, a collar, the arms' flanges, a fob watch, the
ward's cross for whatever is on her head, the tails of what is tied behind.

Roles: `Body` (all that stands still), `BodyArmUpper`, `BodyToolUpper` (what is on the upper arms), `SerumVials`."""
import math
from math import cos, pi, sin

import bmesh

from guards import kit
from guards.kit import (AY, M, V, at, bind, bolts, borrow, box, frm, group, lathe, limb, pipe, surf, wire)

from . import machine as mc
from .stuff import WAISTED, at_one, by_height, bump, plate, ring_skin, solid, to, torn, turned

R = math.radians

# the skirt: (z, half width, half depth, cx, cy), in the pelvis's tilted frame
SKIRT = [(.795, .216, .184, .016, .030), (.835, .213, .181, .015, .031), (.88, .207, .175, .013, .032), (.93, .194, .163, .011, .031),
         (.98, .171, .145, .010, .025), (1.02, .142, .118, .010, .013), (1.05, .112, .091, .010, 0), (1.075, .088, .072, .010, -.009), (1.09, .078, .064, .010, -.013)]
CAP = [(1.706, .0955, .115, 0, .012), (1.735, .098, .115, 0, .013), (1.77, .106, .115, 0, .014), (1.80, .117, .115, 0, .015), (1.83, .129, .115, 0, .016)]
CAP_ON = mc.HEAD @ at(0, .016, 1.730) @ at(0, 0, 0, rx=-R(10)) @ at(0, -.016, -1.730)
BELT_Z = 1.046

# what is laced or tied round her waist, from under the belt to over the bodice's foot; it leans with the pelvis below
WAIST = [(1.036, .124, .103, .010, .005), (1.060, .101, .083, .010, -.004), (1.085, .0770, .0650, .010, -.011), (1.115, .0640, .0555, .010, -.0150),
         (1.150, .0620, .0545, .010, -.0150), (1.180, .0705, .0595, .0095, -.0150), (1.21, .0850, .0715, .0073, -.0190), (1.24, .1040, .0875, .005, -.0230),
         (1.262, .1170, .0990, .003, -.0250), (1.285, .1270, .1070, .0013, -.0260)]
INNER = {1: 90, -1: -90}            # which side of an arm's frame looks at the body


def backs(low, top, relief, clasps, straps):
    """The bodice's back: two shells with the spine's drives between them, clasps over the side seams, straps across the spine."""
    T, off = mc.CHEST, .003
    for s in (1, -1):
        lo, hi = (99, 170) if s > 0 else (-170, -99)
        plate(ring_skin(T, lo, hi, low, lambda a: top(a) - .010 * bump(abs(a) - 170, 14), 2.3, off,
                       lambda a, z: .0028 * bump(z - low - .004, .005) + .0028 * bump(abs(a) - 168, 2.0) - .0022 * bump(z - 1.345, .003) * (abs(a) < 160) + relief(a, z)),
              64, 70, .0034, "enamel", dn=.0004, tris=150)
        for z in clasps:
            F = mc.on(T, s * 97, z, off + .0035 + relief(s * 97, z))
            box((.020, .0035, .011), "steel", F, .0012, lo=False)
            bolts([(V((x, -.0022, 0)), AY) for x in (-.0065, .0065)], "steel", F, .0022, .0018)
    for z in straps:
        plate(lambda u, v: mc.on(T, 180 + (u - .5) * 34, z + (v - .5) * .015, off + .0045).translation, 20, 3, .0028, "leather", bevel=.0006, grid=(4, 1), reach=.004)
        mc.skin_bolts(T, [(180 + d, z) for d in (-14, 14)], "steel", r=.0032, h=.0022, off=off + .0045)
        F = mc.on(T, 187, z, off + .0062)
        for x, y, w, h in ((0, .0085, .016, .003), (0, -.0085, .016, .003), (.0065, 0, .003, .018), (-.0065, 0, .003, .018)):
            box((w, .0024, h), "steel", F @ at(x, 0, y), .0006, lo=False)


def breast(a, z):
    """The breastplate's relief over the chest's outline, the same under every dress."""
    s = abs(a)
    return .0150 * bump(s - 33, 21) * bump(z - 1.318, .041) - .0035 * bump(s, 8) * bump(z - 1.31, .05)


def waist(a, z, off=0.0):
    """A place on the skin of what is round her waist: a its angle, z its height as if she stood straight."""
    p = V(limb(WAIST, a, a, 0, 1, 2.25, off)(0, z))
    k = min(1, max(0, (1.150 - z) / .085))
    return p.lerp(mc.PELVIS @ p, k * k * (3 - 2 * k))


def on_waist(a, z, off=0.0):
    """A frame on that skin: its -y looks out, its z runs up."""
    p = waist(a, z, off)
    q, side = waist(a, z + .004, off) - p, waist(a + 1, z, off) - p
    return M.Translation(p) @ frm((0, 0, 0), q, side.cross(q).normalized())


def leaned(p, low, high):
    """A point below her waist, moved with the tilted pelvis: wholly above `high`, not at all below `low` (a long skirt hangs)."""
    k = min(1, max(0, (p.z - low) / (high - low)))
    return p.lerp(mc.PELVIS @ p, k * k * (3 - 2 * k))


def button(F):
    """A brass button, its thread holes, on the frame F (its z looks out)."""
    lathe([(0, 0), (.0068, 0), (.0074, .0012), (.0066, .0030), (.0050, .0024), (0, .0022)], "brass", F, 24, .0004, lo=False)
    bolts([(V((x, y, .0024)), M()) for x in (-.0015, .0015) for y in (-.0015, .0015)], "tar", F, .0007, .0004)


def collar(gap, high):
    """A stiff collar round the neck, open `gap` degrees each side of the front."""
    C = [(1.440, .068, .061, 0, .004), (1.458, .0555, .0535, 0, .004), (1.476, .0535, .0530, 0, .003), (1.496, .0590, .0590, 0, .002)]
    plate(ring_skin(C, gap, 360 - gap, 1.444, lambda a: high - .006 * bump(a - 180, 40) + .004 * (bump(a - gap - 6, 16) + bump(a - 354 + gap, 16)), 2.05, .002,
                   lambda a, z: .0022 * bump(z - high + .0035, .004)), 90, 18, .003, "enamel", grid=(16, 3), back=1, reach=.003)


def armholes():
    """Where each arm goes in: a flange with a rolled edge."""
    for s in (1, -1):
        lathe([(.033, -.004), (.0455, -.004), (.0480, .001), (.0470, .007), (.0420, .009), (.033, .006)], "steel", frm((s * .139, 0, 1.394), mc.SHOULDER[s]), 40, .0008, lo=11)


def fob(a, z, relief):
    """A nurse's fob watch, pinned at an angle and a height of her breast."""
    T = mc.CHEST
    F = mc.on(T, a, z, .0038 + relief(a, z))
    pipe(F @ V((-.016, -.001, 0)), F @ V((.016, -.001, 0)), .0031, "brass", lo=6)
    wire([[F @ V((.0012 * sin(k * 1.4), -.002, -.0045 * k)) for k in range(6)]], "brass", .0012)
    W = mc.on(T, a, z - .038, .0085 + relief(a, z - .038)) @ AY
    lathe([(0, -.004), (.0150, -.004), (.0170, -.002), (.0170, .002), (.0155, .0036), (.0142, .0028), (0, .0028)], "brass", W, 40, .0004, lo=10)
    lathe([(0, .0026), (.0140, .0026), (.0140, .0031), (0, .0031)], "dial", W, 32, 0, lo=False)
    wire([[W @ V((r0 * cos(a), r0 * sin(a), .0036)), W @ V((.0128 * cos(a), .0128 * sin(a), .0036))] for a, r0 in [(2 * pi * i / 12, .0105) for i in range(12)]]
         + [[W @ V((0, 0, .0038)), W @ V((.0085, .003, .0038))], [W @ V((0, 0, .0038)), W @ V((-.002, .0055, .0038))]], "tar", .0004)


def tucked(z, off, k=0):
    """What to add to the standing-off `off` of a plate hung on the hips so that it passes flat under the belt; k: 1 for every
    other plate, which lies on its neighbours."""
    t = min(1, max(0, (z - .985) / .040))
    return (.0010 + .0016 * k - off) * t * t * (3 - 2 * t)


def knot(p, m):
    """The knot of what is tied behind her, at p."""
    bind(to("Body", at_one(WAISTED, p)), kit.STATE.detail, kit.STATE.texel)

    def shut(v):                                                    # its two ends are drawn in
        return max(.04, 1 - abs(2 * v - 1) ** 5) ** .5
    plate(lambda u, v: p + V((.0165 * cos(2 * pi * u) * (1 + .12 * sin(v * 9)) * shut(v), .0145 * sin(2 * pi * u) * shut(v), .046 * (v - .5))), 28, 20, .0016, m, dn=.0008, bevel=0, grid=(9, 4), rim=False, reach=.005)


def tail(T, p, s, end, m, off=.0260, hem=.880, sweep=12, wide=.052, seed=5, whole=False):
    """An end of it: from the knot p down over the skirt T and off its edge at `hem` to the height `end`; s: her left or right.
    A whole end is cut like a swallow's tail, the other is torn."""
    top = p.z - .012

    def f(u, v):
        z = top + (end - top) * v
        a = 180 - s * (4 + sweep * v)
        q = mc.PELVIS @ V(limb(T, a, a, 0, 1, 2.35, off)(0, max(z, hem)))
        q.z += min(0, z - hem)
        q = q.lerp(p + V((s * .012, .002, -.010)), max(0, 1 - v * 7))
        w = .018 + (wide - .018) * min(1, v * 2)
        return q + V(((u - .5) * w, .0050 * sin(u * 5 + v * 9), 0))

    def left(u, v):
        return 1.02 - v - (.13 * (1 - abs(2 * u - 1)) if whole else .05) - (.05 if whole else .13) * torn(seed, u, 0, 5, 19)
    n = mc.SIDE[s]
    bind(to("Body", by_height((.74, f"tail.{n}2"), (.86, f"tail.{n}1"), (.985, "pelvis"), (1.085, "pelvis"), (1.128, "spine"))), kit.STATE.detail, kit.STATE.texel)
    plate(f, 26, 80, .0014, m, None, left, dn=.0010, bevel=0, tris=120, back=.8, reach=.006)


def _hip():
    """Where the bracket leaves the belt, on her right hip."""
    return mc.PELVIS @ mc.on(SKIRT, -108, BELT_Z, .0120, 2.35).translation


def hung():
    """Where the mallet hangs, head up in the bracket's ring, clear of the elbow over it (machine.mallet: its handle is z)."""
    hip = _hip()
    return (M.Translation((hip.x - .128, hip.y - .010, hip.z + .010)) @ M.Rotation(R(-18), 4, "Z") @ M.Rotation(R(20), 4, "X") @ M.Rotation(R(24), 4, "Y")
            @ M.Translation((0, 0, -.262)))


def belt():
    """The belt, its buckle, the clips of the vials, the mallet's bracket. Returns where the mallet hangs."""
    P, T = mc.PELVIS, SKIRT
    bind(to("Body", "pelvis"), 1.2, 1.2)

    def strip(u, v):
        a = 360 * u
        return limb(T, a, a, 0, 1, 2.35, .0085 + .0020 * v + .0008 * sin(a * .21))(0, BELT_Z - .016 + .032 * v)
    plate(strip, 90, 4, .0034, "leather", P, bevel=.0008, grid=(24, 1), back=1)
    F = P @ mc.on(T, -3, BELT_Z, .0112, 2.35)
    borrow(surf(lambda u, v: F @ V(((u - .5) * .050, 0, (v - .5) * .044)), 20, 18, .005, "brass", None, lambda u, v: abs(u - .5) > .27 or abs(v - .5) > .25, 0, .0012, lo=False),
           box((.050, .006, .044), "brass", F, .001))
    pipe(F @ V((-.006, -.004, 0)), F @ V((.022, -.005, .001)), .0018, "steel", lo=False)
    mc.skin_bolts(T, [(a, BELT_Z) for a in (10.5, 15, 19.5)], "brass", P, .0030, .0014, .0102, 2.35)
    # the vials' clips
    for i, a in enumerate(VIALS):
        G = _vial(a)
        for z in (-.012, .010):
            plate(lambda u, v: (.0112 * cos(2 * pi * u), .0112 * sin(2 * pi * u), .006 * (v - .5)), 24, 1, .0014, "steel", G @ at(0, 0, z), dn=0, bevel=.0003, grid=(8, 1), rim=False, reach=.0015)
        for z0, z1 in ((.0265, .0405), (-.0335, -.0265)):
            lathe([(0, z0), (.0098, z0), (.0105, z0 + .002), (.0105, z1 - .002), (.0085, z1), (0, z1)], "brass", G, 20, .0004, lo=8)
        box((.012, .010, .030), "leather", G @ at(0, .008, 0), .002, lo=False)
    # the bracket on her right hip and its ring
    hip, H = _hip(), hung()
    L = H @ at(0, 0, .150)
    plate(lambda u, v: (.0175 * cos(2 * pi * u), .0175 * sin(2 * pi * u), .010 * (v - .5)), 28, 2, .0035, "steel", L, dn=0, bevel=.0008, grid=(9, 1), back=1, reach=.002)
    q = L @ V((.017, 0, 0))
    path = [q, q.lerp(hip, .35) + V((0, 0, .013)), q.lerp(hip, .7) + V((0, 0, .013)), hip + V((.006, 0, .002))]
    plate(lambda u, v: along(path, v) + V((0, 0, (u - .5) * (.014 + .012 * v))), 6, 24, .0050, "steel", bevel=.0010, grid=(1, 4), back=1, reach=.003)
    F = P @ mc.on(T, -108, BELT_Z, .0125, 2.35)                      # the bracket's foot, bolted through the belt
    box((.036, .0070, .034), "steel", F, .0015)
    bolts([(V((x, -.0036, z)), AY) for x in (-.012, .012) for z in (-.0105, .0105)], "brass", F, .0036, .0026)
    return H


VIALS = (27, 38.5, 50)


def _vial(a):
    """The frame of the vial at an angle of the belt: its glass along z."""
    return mc.PELVIS @ mc.on(SKIRT, a, BELT_Z, .0212, 2.35)


def along(P, t):
    n = len(P) - 1
    i = min(int(t * n), n - 1)
    return kit.spline(P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, n)], t * n - i)


def grips(F, r, x, z, w):
    """The finger rings and shanks of scissors, crossing down into a pocket at F."""
    for s in (1, -1):
        c = V((s * x, -.002 * (s > 0), z))
        ring = [c + V((r * cos(t), 0, r * 1.25 * sin(t))) for t in [-pi / 2 - s * pi / 4 + 2 * pi * i / 12 for i in range(13)]]
        wire([[F @ p for p in [V((-s * .004, .007, -.022)), V((-s * .003, c.y + .002, 0)), *ring]]], "chrome", w, tol=.0010)


def ward_cross(f, X, w, h):
    """The ward's cross on a patch of skin f(u, v): half its arms' width as shares of the patch across and up."""
    borrow(surf(f, 48, 52, .0046, "painted", X, lambda u, v: abs(u - .5) < w or abs(v - .5) < h, 0, .0012, lo=False), _cross(f, X, w, h))


def _cross(f, X, w, h):
    """The cross's game mesh: twelve corners, a front and its sides."""
    bm = bmesh.new()
    a, b, c, d = .5 - w, .5 + w, .5 - h, .5 + h
    ring = [(a, 0), (.5, 0), (b, 0), (b, c), (1, c), (1, d), (b, d), (b, 1), (.5, 1), (a, 1), (a, d), (0, d), (0, c), (a, c)]
    out = [X @ V(f(u, v)) for u, v in ring]
    mid = X @ V(f(.5, .5))
    n = (out[4] - out[11]).cross(out[8] - out[1]).normalized()
    front = [bm.verts.new(p) for p in out]
    back = [bm.verts.new(p - n * .0055) for p in out]
    m = bm.verts.new(mid)
    for i in range(len(ring)):
        j = (i + 1) % len(ring)
        bm.faces.new((m, front[i], front[j]))
        bm.faces.new((front[j], front[i], back[i], back[j]))
    return kit.put(bm, "painted", None, 0, lo=bm.copy())


def loose():
    """The serum in the three vials on the belt."""
    vs, fs = [], []
    for i, a in enumerate(VIALS):
        G = _vial(a)
        v, f = turned([(0, -.0270), (.0092, -.0270), (.0092, .0270), (0, .0270)], 10, G)
        fs += [[k + len(vs) for k in q] for q in f]
        vs += v
    return {"SerumVials": solid("SerumVials", vs, fs)}


def build(look):
    """The dress of a look (a module with a build()), then what all of them have. Returns where the mallet hangs."""
    group("Dress")
    look.build()
    return belt()
