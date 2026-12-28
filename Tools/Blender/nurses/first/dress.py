"""What the nurse wears in the look "uniform", group "Dress": a dress of enamelled sheet over the machine — a bodice of four
shells screwed together at the sides, tin puffed sleeves, a skirt of overlapping plates on steel hoops, the folded cap —, and
what is cloth and leather on it: a torn linen apron and petticoat, the belt with its vials and the mallet's loop, a stethoscope.

Roles: `Body` (all that stands still), `BodyArmUpper`, `BodyToolUpper` (the sleeves), `SerumVials`."""
import math
from math import cos, pi, sin

import bmesh

from guards import kit
from guards.kit import (AY, M, N, V, at, bind, bolts, borrow, box, frm, group, lathe, limb, pipe, surf, wire)

from . import machine as mc
from .stuff import bump, cut, plate, ring_skin, solid, torn, turned

R = math.radians

# the skirt: (z, half width, half depth, cx, cy), in the pelvis's tilted frame
SKIRT = [(.795, .206, .172, 0, .022), (.835, .203, .169, 0, .023), (.88, .194, .161, 0, .024), (.93, .178, .147, 0, .023),
         (.98, .155, .128, 0, .019), (1.02, .128, .104, 0, .013), (1.05, .106, .086, 0, .008), (1.075, .090, .073, 0, .004), (1.09, .084, .068, 0, .002)]
CAP = [(1.706, .0955, .115, 0, .012), (1.735, .098, .115, 0, .013), (1.77, .106, .115, 0, .014), (1.80, .117, .115, 0, .015), (1.83, .129, .115, 0, .016)]
BELT_Z = 1.046


def neck(a):
    """The neckline: a V down to the breast, the collar's foot."""
    return 1.306 + (1.452 - 1.306) * min(1, max(0, abs(a) - 2.5) / 37) ** .92


def front(a, z):
    """The breastplate's relief over the chest's outline."""
    s = abs(a)
    return (.0150 * bump(s - 33, 21) * bump(z - 1.318, .041) - .0035 * bump(s, 8) * bump(z - 1.31, .05)
            + .0022 * bump(s - 47, 1.6) * (z < 1.40) + .0030 * bump(z - 1.180, .005) + .0030 * bump(z - neck(a), .004)
            + .0060 * bump(_flank(a, z) - 1.0, .28) - .0060 * bump(a + 66, 9) * bump(z - 1.258, .016))    # a torn edge, a dent


def _flank(a, z):
    """How far from the hole in her left flank, where it is stove in: about 1 at its edge."""
    return math.hypot((a - 84) / 21, (z - 1.232) / .036)


def bodice():
    bind("Body", 1.25, 1.25)
    T, off = mc.CHEST, .003

    for s in (1, -1):
        lo, hi = (2.0, 95) if s > 0 else (-95, -2.0)

        def keep(u, v, s=s, lo=lo, hi=hi):
            a = lo + (hi - lo) * u
            z = 1.176 + (neck(a) - 1.176) * v
            if s > 0:                                               # her left flank is stove in: the ribs show
                return _flank(a, z) - .80 - .55 * N.noise(V((a * .11, z * 34, 3))) - .22 * N.noise(V((a * .32, z * 95, 3)))
            return math.hypot((a + 95) / 8, (z - 1.29) / .013) - .7 - .5 * N.noise(V((a * .3, z * 60, 8)))
        plate(ring_skin(T, lo, hi, 1.176, neck, 2.3, off, front), 104, 84, .0034, "enamel", None, keep, dn=.0003, tris=280, reach=.0035)
    for s in (1, -1):                                               # the back's shells, the spine's drives between them
        lo, hi = (99, 170) if s > 0 else (-170, -99)
        plate(ring_skin(T, lo, hi, 1.180, lambda a: 1.450 - .010 * bump(abs(a) - 170, 14), 2.3, off,
                       lambda a, z: .0028 * bump(z - 1.184, .005) + .0028 * bump(abs(a) - 168, 2.0) - .0022 * bump(z - 1.345, .003) * (abs(a) < 160)
                       + .0060 * bump(_flank(a, z) - 1.0, .28)),
              64, 70, .0034, "enamel", dn=.0004, tris=150)
        for z in (1.20, 1.262, 1.33, 1.392):                        # the clasps over the side seams
            F = mc.on(T, s * 97, z, off + .0035 + (.0060 * bump(_flank(97, z) - 1.0, .28) if s > 0 else 0))
            box((.020, .0035, .011), "steel", F, .0012, lo=False)
            bolts([(V((x, -.0022, 0)), AY) for x in (-.0065, .0065)], "steel", F, .0022, .0018)
        for z in (1.220, 1.310, 1.370):                             # straps across the spine
            if s > 0:
                plate(lambda u, v: mc.on(T, 180 + (u - .5) * 34, z + (v - .5) * .015, off + .0045).translation, 20, 3, .0028, "leather", bevel=.0006, grid=(4, 1), reach=.004)
                mc.skin_bolts(T, [(180 + d, z) for d in (-14, 14)], "steel", r=.0032, h=.0022, off=off + .0045)
                F = mc.on(T, 187, z, off + .0062)
                for x, y, w, h in ((0, .0085, .016, .003), (0, -.0085, .016, .003), (.0065, 0, .003, .018), (-.0065, 0, .003, .018)):
                    box((w, .0024, h), "steel", F @ at(x, 0, y), .0006, lo=False)
    # the placket and its buttons
    bind("Body", 1, 1.3)
    plate(lambda u, v: limb(T, a := -5.2 + 10.4 * u, a, 0, 1, 2.3, off + .0032 + front(a, z := 1.177 + .135 * v))(0, z), 10, 40, .0026, "enamel", grid=(2, 7), reach=.0045)
    for z in (1.200, 1.232, 1.264, 1.294):
        F = mc.on(T, 0, z, off + .0036) @ AY
        lathe([(0, 0), (.0068, 0), (.0074, .0012), (.0066, .0030), (.0050, .0024), (0, .0022)], "brass", F, 24, .0004, lo=False)
        bolts([(V((x, y, .0024)), M()) for x in (-.0015, .0015) for y in (-.0015, .0015)], "tar", F, .0007, .0004)
    # lapels: a strip turned back along each side of the V
    for s in (1, -1):
        def lapel(u, v, s=s):
            a = 3.5 + 35 * v
            w = 2.5 + 15 * math.sin(pi * min(1, v * 1.25 + .06)) ** .8 * (1 - .35 * v)
            b = a + w * (u if s > 0 else 1 - u)
            k = b - a
            z = neck(a) - .0032 - .0010 * k
            o = off + .0050 + .0042 * bump(k, 5) + front(b, z) * .9
            return limb(T, s * b, s * b, 0, 1, 2.3, o)(0, z)
        plate(lapel, 18, 44, .0024, "enamel", grid=(3, 9), back=1, reach=.003)
    # the collar: two stiff wings, open in front
    C = [(1.440, .068, .061, 0, .004), (1.458, .0555, .0535, 0, .004), (1.476, .0535, .0530, 0, .003), (1.496, .0590, .0590, 0, .002)]
    plate(ring_skin(C, 24, 336, 1.444, lambda a: 1.4935 - .006 * bump(a - 180, 40) + .004 * (bump(a - 30, 16) + bump(a - 330, 16)), 2.05, .002,
                   lambda a, z: .0022 * bump(z - 1.490, .004)),  90, 18, .003, "enamel", grid=(16, 3), back=1, reach=.003)
    # where each arm goes in: a flange with a rolled edge
    for s in (1, -1):
        lathe([(.033, -.004), (.0455, -.004), (.0480, .001), (.0470, .007), (.0420, .009), (.033, .006)], "steel", frm((s * .139, 0, 1.394), mc.SHOULDER[s]), 40, .0008, lo=11)


def small_things():
    """The fob watch on her left breast, a bar with no name on the right, the stethoscope round the neck."""
    T = mc.CHEST
    bind("Body", 1, 1.6)
    F = mc.on(T, 52, 1.372, .0038 + front(52, 1.372))
    pipe(F @ V((-.016, -.001, 0)), F @ V((.016, -.001, 0)), .0031, "brass", lo=6)
    wire([[F @ V((.0012 * sin(k * 1.4), -.002, -.0045 * k)) for k in range(6)]], "brass", .0012)
    W = mc.on(T, 52, 1.334, .0085 + front(52, 1.334)) @ AY
    lathe([(0, -.004), (.0150, -.004), (.0170, -.002), (.0170, .002), (.0155, .0036), (.0142, .0028), (0, .0028)], "brass", W, 40, .0004, lo=10)
    lathe([(0, .0026), (.0140, .0026), (.0140, .0031), (0, .0031)], "dial", W, 32, 0, lo=False)
    wire([[W @ V((r0 * cos(a), r0 * sin(a), .0036)), W @ V((.0128 * cos(a), .0128 * sin(a), .0036))] for a, r0 in [(2 * pi * i / 12, .0105) for i in range(12)]]
         + [[W @ V((0, 0, .0038)), W @ V((.0085, .003, .0038))], [W @ V((0, 0, .0038)), W @ V((-.002, .0055, .0038))]], "tar", .0004)
    F = mc.on(T, -54, 1.366, .0032 + front(-54, 1.366))
    box((.040, .0026, .012), "steel", F, .001)
    box((.034, .0008, .007), "painted", F @ at(0, -.0015, 0), .0003, lo=False)
    # the stethoscope: over the shoulders, its chest piece hanging on her right side, the ear tubes on the left
    bind("Body", 1.1, 1)

    def over(a, z, o=.0085):
        return mc.on(T, a, z, o + front(a, z)).translation
    left = [over(25, 1.290, .009), over(29, 1.335, .013), over(35, 1.380, .015), over(46, 1.418, .012), V((.071, -.006, 1.464)), V((.068, .040, 1.464)), V((.040, .074, 1.462)),
            V((0, .084, 1.460)), V((-.040, .074, 1.462)), V((-.068, .040, 1.464)), V((-.071, -.006, 1.464)), over(-46, 1.418, .012), over(-35, 1.380, .015), over(-28, 1.330, .013), over(-25, 1.285, .009), over(-28, 1.245, .008)]
    wire([left], "rubber", .0046, 5, tol=.003)
    E = mc.on(T, -28, 1.226, .009 + front(-28, 1.226)) @ AY
    lathe([(0, -.006), (.0085, -.006), (.0100, -.002), (.0190, .001), (.0205, .004), (.0195, .0068), (.0175, .0072), (.0165, .0058), (0, .0058)], "chrome", E, 40, .0005, lo=12)
    pipe(over(-28, 1.245, .009), over(-28, 1.232, .009), .0042, "chrome", lo=False)
    top = over(25, 1.290, .009)
    box((.011, .006, .016), "chrome", mc.on(T, 25, 1.286, .009 + front(25, 1.286)), .002)
    for da, dz in ((-6, -.062), (7, -.058)):
        p = over(26 + da, 1.292 + dz, .008)
        wire([[top, over(26 + da * .9, 1.272, .009), over(26 + da * 1.3, 1.25, .009), p]], "chrome", .0024)
        lathe([(0, -.006), (.0040, -.005), (.0048, 0), (.0034, .006), (0, .0075)], "rubber", frm(p, p + V((-.01 * da / 7, 0, -.01))), 12, 0, lo=False)


def sleeves():
    """Tin puffs over the shoulders' drives, gathered at a band; half of the right one is torn away."""
    for s, role in ((1, "BodyArmUpper"), (-1, "BodyToolUpper")):
        bind(role, 1.5, 1.2)
        X = frm(mc.SHOULDER[s], mc.ELBOW[s])
        T = [(-.057, .001, .001, 0, 0), (-.056, .008, .008, 0, 0), (-.052, .026, .026, 0, 0), (-.040, .042, .042, 0, 0), (-.020, .0535, .0530, 0, 0), (.005, .0590, .0580, 0, 0), (.035, .0595, .0580, 0, 0),
             (.062, .0550, .0530, 0, 0), (.080, .0475, .0470, 0, 0), (.090, .0455, .0460, 0, 0), (.104, .0470, .0475, 0, 0)]

        def puff(a, z, s=s, near=True):
            gather = .0040 * abs(cos(R(a) * 8)) * bump(z - .074, .015)        # drawn in at the band, smooth above it
            dent = .0075 * bump(((a - (35 if s > 0 else -150) + 180) % 360 - 180) / 22, 1) * bump(z - .010, .016)
            return (gather if near else 0) - dent + .0025 * bump(z - .102, .003)

        def keep(u, v, s=s):
            a, z = -180 + 360 * u, -.057 + .161 * v
            d = (a - INNER[s] + 180) % 360 - 180
            hole = math.hypot(d / 46, z / .036) - 1                 # the arm's own hole towards the body
            if s > 0:
                return hole                                         # the right one is half gone: the shoulder's drive shows
            bite = math.hypot(((a - 24 + 180) % 360 - 180) / 74, (z - .030) / .037) - .92 - .5 * N.noise(V((a * .05, z * 40, 2))) - .2 * N.noise(V((a * .2, z * 110, 2)))
            return min(hole, bite)
        plate(ring_skin(T, -180, 180, -.057, .104, 2.0, 0, puff), 176, 52, .0026, "enamel", X, keep, dn=.0003, bevel=.0008, tris=820 if s > 0 else 680, back=.15,
              low=ring_skin(T, -180, 180, -.057, .104, 2.0, 0, lambda a, z, s=s: puff(a, z, s, False)))
        surf(ring_skin(T, -180, 180, .083, .094, 2.0, .0026), 60, 3, .0022, "graphite", X, None, 0, .0006, lo=False)
        mc.skin_bolts(T, [(INNER[s] + d, .088) for d in (90, 180, 270)], X=X, r=.0034, h=.003, off=.0036, n=2.0)


INNER = {1: 90, -1: -90}            # which side of an arm's frame looks at the body


def skirt():
    """Eight plates hung on two hoops, each over its neighbours; one is gone, one is bent."""
    P, T = mc.PELVIS, SKIRT
    n, half = 8, 27.5
    for i in range(n):
        c = 22.5 + 45 * i
        if i == 3:                                                  # behind her left hip: lost, the hoops and the linen show
            continue
        o = .0085 if i % 2 else .0015
        bent = i == 6
        bind("Body", 1.25, 1.1)

        def low(a, c=c, i=i):
            k = abs(a - c) / half
            return .806 + .026 * k ** 7 + .004 * sin(i * 2.7)

        def lift(a, z, c=c, bent=bent, low=low, i=i):
            k = (a - c) / half
            h = z - low(a)
            r = .0040 * bump(h - .003, .0040) + .0010 * bump(abs(k) - .90, .03) - .0015 * k * k
            r += .0026 * bump(abs(k) - .55, .03) * (h > .035) * (z < 1.0)
            if i == 1:
                r -= .0080 * bump(k + .25, .30) * bump(z - .905, .024)
            if bent:
                r += .022 * bump(h, .045) * max(0, k + .15) - .012 * bump(h - .07, .03) * bump(k - .1, .35)
            return r

        def keep(u, v, i=i):
            return 9 if i not in (1, 5) else math.hypot((u - (.93 if i == 1 else .10)) / .18, v / .15) - .8 - .8 * N.noise(V((u * 9, v * 14, i))) - .25 * N.noise(V((u * 30, v * 40, i)))
        plate(ring_skin(T, c - half, c + half, low, 1.070, 2.35, o, lift), 56, 60, .0032, "enamel", P, keep, dn=.0006, bevel=.0010, tris=130, back=.3)
        for d in (-15, 15):
            F = P @ mc.on(T, c + d, 1.012, o + .0004, 2.35) @ AY
            lathe([(0, 0), (.0052, 0), (.0046, .0024), (0, .0030)], "steel", F, 14, .0004, lo=False)
    bind("Body", 1, .8)
    for z, o in ((.835, -.010), (.935, -.010)):                      # the hoops and the tapes they hang by
        wire([[P @ mc.on(T, a, z, o, 2.35).translation for a in range(0, 360, 12)]], "steel", .0038, 3, True)
    for a in range(0, 360, 45):
        plate(lambda u, v: mc.on(T, a + (u - .5) * 6, .815 + .235 * v, -.0135, 2.35).translation, 2, 14, .0016, "leather", P, dn=0, bevel=.0004, grid=(1, 4), rim=False, reach=.007)
    # the waistband the plates are screwed to
    plate(limb(T, 0, 360, 1.020, 1.076, 2.35, -.003), 60, 8, .003, "graphite", P, dn=0, grid=(16, 2), rim=False)
    petticoat()
    apron()


def petticoat():
    bind("Body", 1.0, .8)

    def f(u, v):
        a = 360 * u
        z = .752 + .140 * v
        k = 1 - v
        o = -.020 + k * (.010 * sin(R(a) * 17 + 1.3 * sin(R(a) * 4)) + .002 * sin(R(a) * 47) - .012 + .034 * (bump(a - 50, 26) + bump(a - 324, 26)))       # over her thighs
        return limb(SKIRT, a, a, 0, 1, 2.2, o)(0, z)
    plate(f, 420, 26, .0012, "linen", mc.PELVIS, lambda u, v: v - .06 - .34 * (torn(3, u, 0, 12, 46) - .5) - .30 * bump(u - .435, .022), dn=0, bevel=0, tris=430, rim=False, back=.3, reach=.005)


def _drape(a, z):
    """How far the apron hangs off the skirt: folds that open downwards, its two edges curling away."""
    u, k = (a + 39) / 78, max(0, (1.054 - z) / .332)
    folds = sum(h * bump(u - c - .02 * sin(k * 5 + c * 9), w) * max(0, k - k0) for c, w, h, k0 in
                ((.05, .040, .020, .2), (.24, .034, .026, .52), (.45, .040, .024, .55), (.63, .036, .030, .05), (.80, .032, .026, .15)))
    curl = .016 * max(0, u - .90) / .10 * k + .010 * max(0, .06 - u) / .06 * k
    return .0115 + .0125 * min(1, k * 3.5) - .004 * k + folds + curl + .0018 * sin(u * 40 + z * 30) * k


def apron():
    """The apron: linen gone brown, ripped twice from the hem, a long strip of it left on her right; a pocket with what a
    nurse carries."""
    P = mc.PELVIS
    bind("Body", 1.1, 1.2)

    def low(u):
        return .735 - .115 / (1 + math.exp((u - .265) / .006))

    def f(u, v):
        z = low(u) + (1.054 - low(u)) * v
        a = -39 + 78 * u + 3.5 * u ** 6 * (sin(z * 38) - 1.2 * (1 - v)) - 2.5 * (1 - u) ** 6 * sin(z * 31)
        k = max(0, (.85 - z) / .23) ** 1.3 / (1 + math.exp((u - .265) / .003))              # the strip: it turns as it hangs
        out = k * (.040 * (.55 - u / .265) + .012 * sin(z * 34) + .014 * cos(u * 48))
        a += k * (4.5 * sin((.85 - z) * 19) - 11 * (u / .265 - .5) * (.85 - z) / .23)
        return limb(SKIRT, a, a, 0, 1, 2.35, _drape(a, z) + out)(0, z)

    def left(u, v):
        hem = v - .015 - (.03 + .13 * max(0, N.noise(V((u * 5, 3, 1))) + .25) + .09 * (u < .265)) * (torn(9, u, 0, 6, 23) - .5)
        rips = min(abs(u - c - .012 * sin(v * 21 + c)) - w * max(0, 1 - v / top) for c, w, top in ((.265, .016, .46), (.71, .022, .33)))
        hole = .3 * (math.hypot((u - .56) / .035, (v - .30) / .05) - .8 - .7 * N.noise(V((u * 30, v * 30, 4))))
        frayed = u - .045 * max(0, N.noise(V((v * 9, 1, 7))) + .3 * N.noise(V((v * 40, 1, 7)))) if v < .5 else 9
        return min(hem, rips + .0015 if v < .46 else 9, hole, frayed)
    plate(f, 220, 100, .0014, "linen", P, left, dn=.0008, bevel=0, tris=520, rim=False, back=.35, reach=.005)

    def pocket(u, v):
        a, z = -27 + 29 * u, .872 + .070 * v
        return limb(SKIRT, a, a, 0, 1, 2.35, _drape(a, z) + .0020 + .0060 * sin(pi * u) + .0045 * v)(0, z)
    plate(pocket, 30, 16, .0022, "linen", P, bevel=0, grid=(6, 1))
    # in the pocket: scissors and a clamp
    _grips(P @ mc.on(SKIRT, -20, .945, .0290, 2.35), .0085, .0105, .034, .0024)
    _grips(P @ mc.on(SKIRT, -6, .940, .0290, 2.35), .0062, .0080, .038, .0022)


def _grips(F, r, x, z, w):
    """The finger rings and shanks of scissors, crossing down into a pocket at F."""
    for s in (1, -1):
        c = V((s * x, -.002 * (s > 0), z))
        ring = [c + V((r * cos(t), 0, r * 1.25 * sin(t))) for t in [-pi / 2 - s * pi / 4 + 2 * pi * i / 12 for i in range(13)]]
        wire([[F @ p for p in [V((-s * .004, .007, -.022)), V((-s * .003, c.y + .002, 0)), *ring]]], "chrome", w, tol=.0010)


def belt():
    """The belt, its buckle, the clips of the vials, the mallet's loop. Returns where the mallet hangs."""
    P, T = mc.PELVIS, SKIRT
    bind("Body", 1.2, 1.2)

    def strip(u, v):
        a = 360 * u
        return limb(T, a, a, 0, 1, 2.35, .0152 + .0060 * v + .0008 * sin(a * .21))(0, BELT_Z - .016 + .032 * v)
    plate(strip, 90, 4, .0034, "leather", P, bevel=.0008, grid=(24, 1), back=1)
    F = P @ mc.on(T, -3, BELT_Z, .0190, 2.35)
    borrow(surf(lambda u, v: F @ V(((u - .5) * .050, 0, (v - .5) * .044)), 20, 18, .005, "brass", None, lambda u, v: abs(u - .5) > .27 or abs(v - .5) > .25, 0, .0012, lo=False),
           box((.050, .006, .044), "brass", F, .001))
    pipe(F @ V((-.006, -.004, 0)), F @ V((.022, -.005, .001)), .0018, "steel", lo=False)
    mc.skin_bolts(T, [(a, BELT_Z) for a in (10.5, 15, 19.5)], "brass", P, .0030, .0014, .0182, 2.35)
    # the vials' clips
    for i, a in enumerate(VIALS):
        G = _vial(a)
        for z in (-.012, .010):
            plate(lambda u, v: (.0112 * cos(2 * pi * u), .0112 * sin(2 * pi * u), .006 * (v - .5)), 24, 1, .0014, "steel", G @ at(0, 0, z), dn=0, bevel=.0003, grid=(8, 1), rim=False, reach=.0015)
        for z0, z1 in ((.0265, .0405), (-.0335, -.0265)):
            lathe([(0, z0), (.0098, z0), (.0105, z0 + .002), (.0105, z1 - .002), (.0085, z1), (0, z1)], "brass", G, 20, .0004, lo=8)
        box((.012, .010, .030), "leather", G @ at(0, .008, 0), .002, lo=False)
    # the loop on her right hip; the mallet hangs in it head up
    hip = P @ mc.on(T, -90, BELT_Z, .020, 2.35).translation
    H = M.Translation((hip.x - .058, hip.y - .012, hip.z - .010)) @ M.Rotation(R(20), 4, "X") @ M.Rotation(R(15), 4, "Y") @ M.Translation((0, 0, -.205))
    L = H @ at(0, 0, .150)
    plate(lambda u, v: (.0205 * cos(2 * pi * u), .0205 * sin(2 * pi * u), .010 * (v - .5)), 28, 2, .0035, "steel", L, dn=0, bevel=.0008, grid=(9, 1), back=1, reach=.002)
    q = L @ V((.020, 0, 0))
    w = V((0, 1, 0))
    path = [q, q.lerp(hip, .5) + V((.004, 0, -.010)), hip + V((.010, 0, -.034)), hip + V((.006, 0, .016))]
    plate(lambda u, v: _along(path, v) + w * (u - .5) * .026, 3, 24, .0034, "leather", bevel=.0008, grid=(1, 6), back=1, reach=.003)
    return H


VIALS = (27, 38.5, 50)


def _vial(a):
    """The frame of the vial at an angle of the belt: its glass along z."""
    return mc.PELVIS @ mc.on(SKIRT, a, BELT_Z, .0290, 2.35)


def _along(P, t):
    n = len(P) - 1
    i = min(int(t * n), n - 1)
    return kit.spline(P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, n)], t * n - i)


def cap():
    """The cap: one sheet of tin folded as linen would be — a low crown on the back of the head, and the brim stood up in
    front like a fan, its corners drawn out."""
    X, T = mc.HEAD @ at(0, .016, 1.730) @ at(0, 0, 0, rx=-R(10)) @ at(0, -.016, -1.730), CAP
    bind("Body", 1.5, 1.4)

    def top(a):
        return 1.768 + .004 * cos(R(a))
    plate(ring_skin(T, 0, 360, 1.710, top, 2.4, 0), 120, 20, .0028, "enamel", X, dn=.0005, grid=(20, 2))

    def lid(u, v):
        a, r = 360 * u, 1 - v
        p = V(limb(T, a, a, 0, 1, 2.4, -.0030)(0, 1.762))
        return V((0, .017, 1.782 - .004 * bump(r, .4))).lerp(p, r) + V((0, 0, .006 * sin(pi * r)))
    plate(lid, 90, 14, .0024, "enamel", X, dn=.0005, bevel=0, grid=(16, 2), rim=False, uvf=lambda p: (p.x, p.y))

    def low(a):
        return 1.7085 + .022 * max(0, (abs(a) - 92) / 38) ** 1.5

    def high(a):
        s = abs(a)
        return 1.806 + .011 * bump(s - 60, 20) - .060 * max(0, (s - 72) / 56) ** 1.25

    def brim(a, z):
        k = (z - 1.7085) / .098
        s = abs(a)
        cuff = .0034 / (1 + math.exp((k - .23) / .012))              # its foot is folded up once
        return .0032 + .0130 * max(0, k) ** 1.25 + .0170 * k * bump(s - 62, 20) + .0028 * bump(z - high(a), .0035) - .0034 * bump(s - 34, 2.4) * k + cuff

    def whole(u, v):
        return math.hypot((u - .835) / .040, (v - 1) / .20) - .8 - .6 * N.noise(V((u * 30, v * 5, 6)))
    plate(ring_skin(T, -128, 128, low, high, 2.7, 0, brim), 170, 36, .0028, "enamel", X, whole, dn=.0003, bevel=.0010, tris=360, back=.4)
    # the band painted along the brim, the cross, the pins that hold the fold
    band, keep = cut(ring_skin(T, -116, 116, lambda a: high(a) - .0190, lambda a: high(a) - .0115, 2.7, .0006, brim), lambda u, v: whole(.5 + (u - .5) * 232 / 256, .84 + .07 * v) - .04, 150, 3)
    surf(band, 150, 3, .0010, "painted", X, keep, .0003, 0, lo=False)
    c, w, h = 1.7535, 6.2, .0088

    def cross(u, v):
        a = -18 + 36 * u
        z = c - .026 + .052 * v
        return limb(T, a, a, 0, 1, 2.7, .0040 + brim(a, z))(0, z)
    borrow(surf(cross, 48, 52, .0046, "painted", X, lambda u, v: abs(-18 + 36 * u) < w or abs((v - .5) * .052) < h, 0, .0012, lo=False), _cross(cross, X, w / 36, h / .052))
    for a in (-110, 110):
        F = X @ mc.on(T, a, 1.742, .0085, 2.7) @ AY
        lathe([(0, 0), (.0062, 0), (.0056, .0026), (0, .0034)], "brass", F, 16, .0004, lo=False)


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


def build():
    group("Dress")
    bodice()
    small_things()
    sleeves()
    skirt()
    H = belt()
    cap()
    return H
