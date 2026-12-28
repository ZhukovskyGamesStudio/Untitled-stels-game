"""The look "uniform" (robot_nurse): a dress of enamelled sheet — a bodice of four shells screwed together at the sides, open in
a V over the machine, tin puffed sleeves, a skirt of overlapping plates on steel hoops —, and what is cloth and leather on it:
a torn linen apron and petticoat, a stethoscope."""
import math
from math import cos, pi, sin

from mathutils import noise as N

from guards.kit import AY, V, at, bind, box, frm, lathe, limb, pipe, surf, wire

from . import machine as mc
from .dress import CAP, CAP_ON, INNER, SKIRT, armholes, backs, breast, button, collar, fob, grips, knot, tail, tucked, ward_cross
from .stuff import at_one, bar, bump, cut, plate, ring_skin, skirted, to, torn

HIDES = ()                                                          # the machine's parts (machine.tagged) that it covers or does without
SEED = 0                                                            # where its enamel is broken (stuff.materials)
R = math.radians


def neck(a):
    """The neckline: a V down to the breast, the collar's foot."""
    return 1.306 + (1.452 - 1.306) * min(1, max(0, abs(a) - 2.5) / 37) ** .92


def front(a, z):
    """The breastplate's relief over the chest's outline."""
    s = abs(a)
    return (breast(a, z)
            + .0022 * bump(s - 47, 1.6) * (z < 1.40) + .0030 * bump(z - 1.180, .005) + .0030 * bump(z - neck(a), .004)
            + .0060 * bump(_flank(a, z) - 1.0, .28) - .0060 * bump(a + 66, 9) * bump(z - 1.258, .016))    # a torn edge, a dent


def _flank(a, z):
    """How far from the hole in her left flank, where it is stove in: about 1 at its edge."""
    return math.hypot((a - 84) / 21, (z - 1.232) / .036)


def bodice():
    bind(to("Body", "chest"), 1.25, 1.25)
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
    backs(1.180, lambda a: 1.450, lambda a, z: .0060 * bump(_flank(a, z) - 1.0, .28), (1.20, 1.262, 1.33, 1.392), (1.220, 1.310, 1.370))
    # the placket and its buttons
    bind(to("Body", "chest"), 1, 1.3)
    plate(lambda u, v: limb(T, a := -5.2 + 10.4 * u, a, 0, 1, 2.3, off + .0032 + front(a, z := 1.177 + .135 * v))(0, z), 10, 40, .0026, "enamel", grid=(2, 7), reach=.0045)
    for z in (1.200, 1.232, 1.264, 1.294):
        button(mc.on(T, 0, z, off + .0036 + front(0, z)) @ AY)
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
    collar(24, 1.4935)
    armholes()


def small_things():
    """The fob watch on her left breast, a bar with no name on the right, the stethoscope round the neck."""
    T = mc.CHEST
    bind(to("Body", "chest"), 1, 1.6)
    fob(52, 1.372, front)
    F = mc.on(T, -54, 1.366, .0032 + front(-54, 1.366))
    box((.040, .0026, .012), "steel", F, .001)
    box((.034, .0008, .007), "painted", F @ at(0, -.0015, 0), .0003, lo=False)
    # the stethoscope: over the shoulders, its chest piece hanging on her right side, the ear tubes on the left
    bind(to("Body", "chest"), 1.1, 1)

    def over(a, z, o=.0085):
        return mc.on(T, a, z, o + front(a, z)).translation
    left = [over(25, 1.290, .009), over(29, 1.335, .013), over(35, 1.380, .015), over(46, 1.418, .012), V((.071, -.006, 1.464)), V((.068, .040, 1.464)), V((.040, .074, 1.462)),
            V((0, .084, 1.460)), V((-.040, .074, 1.462)), V((-.068, .040, 1.464)), V((-.071, -.006, 1.464)), over(-46, 1.418, .012), over(-35, 1.380, .015), over(-28, 1.330, .013), over(-25, 1.285, .009), over(-28, 1.245, .008)]
    wire([left], "rubber", .0046, 5, tol=.003)
    E = mc.on(T, -28, 1.226, .009 + front(-28, 1.226)) @ AY
    lathe([(0, -.006), (.0085, -.006), (.0100, -.002), (.0190, .001), (.0205, .004), (.0195, .0068), (.0175, .0072), (.0165, .0058), (0, .0058)], "chrome", E, 40, .0005, lo=12)
    pipe(over(-28, 1.245, .009), over(-28, 1.232, .009), .0042, "chrome", lo=False)
    top = over(25, 1.290, .009)
    bar((.011, .006, .016), "chrome", mc.on(T, 25, 1.286, .009 + front(25, 1.286)), .002)
    for da, dz in ((-6, -.062), (7, -.058)):
        p = over(26 + da, 1.292 + dz, .008)
        wire([[top, over(26 + da * .9, 1.272, .009), over(26 + da * 1.3, 1.25, .009), p]], "chrome", .0024)
        lathe([(0, -.006), (.0040, -.005), (.0048, 0), (.0034, .006), (0, .0075)], "rubber", frm(p, p + V((-.01 * da / 7, 0, -.01))), 12, 0, lo=False)


def sleeves():
    """Tin puffs over the shoulders' drives, gathered at a band; half of the right one is torn away."""
    for s, role in ((1, "BodyArmUpper"), (-1, "BodyToolUpper")):
        bind(to(role, f"upper_arm.{mc.SIDE[s]}"), 1.5, 1.2)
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
        bind(to("Body", "pelvis"), 1.25, 1.1)

        def low(a, c=c, i=i):
            k = abs(a - c) / half
            return .806 + .026 * k ** 7 + .004 * sin(i * 2.7)

        def lift(a, z, c=c, bent=bent, low=low, i=i, o=o):
            k = (a - c) / half
            h = z - low(a)
            r = tucked(z, o, i % 2) + .0040 * bump(h - .003, .0040) + .0010 * bump(abs(k) - .90, .03) - .0015 * k * k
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
            if abs((c + d + 180) % 360 - 180) < 40:                 # under the apron: they would come through the linen
                continue
            F = P @ mc.on(T, c + d, 1.012, o + tucked(1.012, o, i % 2) + .0004, 2.35) @ AY
            lathe([(0, 0), (.0052, 0), (.0046, .0024), (0, .0030)], "steel", F, 14, .0004, lo=False)
    bind(to("Body", "pelvis"), 1, .8)
    for z, o in ((.835, -.010), (.935, -.010)):                      # the hoops and the tapes they hang by
        wire([[P @ mc.on(T, a, z, o, 2.35).translation for a in range(0, 360, 12)]], "steel", .0038, 3, True)
    for a in range(0, 360, 45):
        plate(lambda u, v: mc.on(T, a + (u - .5) * 6, .815 + .235 * v, -.0135, 2.35).translation, 2, 14, .0016, "leather", P, dn=0, bevel=.0004, grid=(1, 4), rim=False, reach=.007)
    # the waistband the plates are screwed to
    plate(limb(T, 0, 360, 1.020, 1.076, 2.35, -.003), 60, 8, .003, "graphite", P, dn=0, grid=(16, 2), rim=False)
    petticoat()
    apron()


def petticoat():
    bind(to("Body", skirted(.862, .795, .60, .75)), 1.0, .8)

    def f(u, v):
        a = 360 * u
        z = .682 + .210 * v
        k = 1 - v
        folds = k * (.010 * sin(R(a) * 17 + 1.3 * sin(R(a) * 4)) + .002 * sin(R(a) * 47))
        side = min(1, max(0, (abs((a - 2 + 180) % 360 - 180) - 50) / 24))       # in front it lies on her thighs
        side *= side * (3 - 2 * side)
        o = side * (-.020 - .012 * k + folds) + (1 - side) * (-.006 + .016 * k + .4 * folds)
        return limb(SKIRT, a, a, 0, 1, 2.2, o)(0, z)
    plate(f, 420, 26, .0012, "linen", mc.PELVIS, lambda u, v: v - .04 - .23 * (torn(3, u, 0, 12, 46) - .5) - .30 * bump(u - .435, .022), dn=0, bevel=0, tris=430, rim=False, back=.3, reach=.005)


def _drape(a, z):
    """How far the apron hangs off the skirt: folds that open downwards, its two edges curling away, its top
    drawn in under the belt."""
    u, k = (a + 39) / 78, max(0, (1.054 - z) / .400)
    folds = sum(h * bump(u - c - .02 * sin(k * 5 + c * 9), w) * max(0, k - k0) for c, w, h, k0 in
                ((.05, .040, .020, .2), (.24, .034, .026, .52), (.45, .040, .024, .55), (.63, .036, .030, .05), (.80, .032, .026, .15)))
    curl = .016 * max(0, u - .90) / .10 * k + .010 * max(0, .06 - u) / .06 * k
    out = .0115 + .0125 * min(1, k * 3.5) - .004 * k + folds + curl + .0018 * sin(u * 40 + z * 30) * k
    under = min(1, max(0, (z - .985) / .036))
    under *= under * (3 - 2 * under)
    return out + (.0044 - out) * under


def apron():
    """The apron: linen gone brown, ripped twice from the hem, a long strip of it left on her right; a pocket with what a
    nurse carries."""
    P = mc.PELVIS
    hangs = skirted(.960, .880, .62, front=True)
    bind(to("Body", hangs), 1.1, 1.2)

    def low(u):
        return .655 - .105 / (1 + math.exp((u - .265) / .006))

    def f(u, v):
        z = low(u) + (1.038 - low(u)) * v
        a = -39 + 78 * u + 3.5 * u ** 6 * (sin(z * 38) - 1.2 * (1 - v)) - 2.5 * (1 - u) ** 6 * sin(z * 31)
        k = max(0, (.85 - z) / .30) ** 1.3 / (1 + math.exp((u - .265) / .003))              # the strip: it turns as it hangs
        out = k * (.014 * (.55 - u / .265) + .006 * sin(z * 34) + .010 * cos(u * 48))
        a += k * (1.6 * sin((.85 - z) * 19) - 6 * (u / .265 - .5) * (.85 - z) / .30)
        return limb(SKIRT, a, a, 0, 1, 2.35, _drape(a, z) + out)(0, z)

    def left(u, v):
        hem = v - .015 - (.03 + .13 * max(0, N.noise(V((u * 5, 3, 1))) + .25) + .09 * (u < .265)) * (torn(9, u, 0, 6, 23) - .5)
        rips = min(abs(u - c - .012 * sin(v * 21 + c)) - w * max(0, 1 - v / top) for c, w, top in ((.265, .016, .46), (.71, .022, .33)))
        hole = .3 * (math.hypot((u - .56) / .035, (v - .30) / .05) - .8 - .7 * N.noise(V((u * 30, v * 30, 4))))
        frayed = u - .045 * max(0, N.noise(V((v * 9, 1, 7))) + .3 * N.noise(V((v * 40, 1, 7)))) if v < .5 else 9
        return min(hem, rips + .0015 if v < .46 else 9, hole, frayed)
    plate(f, 220, 100, .0014, "linen", P, left, dn=.0008, bevel=0, tris=520, rim=False, back=.35, reach=.005)

    # (the pocket is below the fold the apron makes at her hips when she bends)
    def pocket(u, v):
        a, z = -17 + 25 * u, .805 + .070 * v
        return limb(SKIRT, a, a, 0, 1, 2.35, _drape(a, z) + .0024 + (.0050 + .0080 * v) * sin(pi * u) ** .6 + .0024 * bump(v - .90, .07))(0, z)
    plate(pocket, 40, 30, .0022, "linen", P, bevel=0, grid=(6, 1))
    # in the pocket: scissors and a clamp
    for a, z, size in ((-11, .878, (.0085, .0105, .034, .0024)), (2, .873, (.0062, .0080, .038, .0022))):
        bind(to("Body", at_one(hangs, P @ mc.on(SKIRT, a, .858, .0280, 2.35).translation)), 1.1, 1.2)
        grips(P @ mc.on(SKIRT, a, z, .0280, 2.35), *size)


def cap():
    """The winged cap: one sheet of tin folded as linen would be — a low crown on the back of the head, and the brim stood up in
    front like a fan, its corners drawn out."""
    X, T = CAP_ON, CAP
    bind(to("Body", "head"), 1.5, 1.4)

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

    def cross(u, v):
        a = -18 + 36 * u
        z = 1.7275 + .052 * v
        return limb(T, a, a, 0, 1, 2.7, .0040 + brim(a, z))(0, z)
    ward_cross(cross, X, .172, .169)
    for a in (-110, 110):
        F = X @ mc.on(T, a, 1.742, .0085, 2.7) @ AY
        lathe([(0, 0), (.0062, 0), (.0056, .0026), (0, .0034)], "brass", F, 16, .0004, lo=False)


def ties():
    """What the apron is tied on by: two straps round over the plates, their knot behind, one end of them trailing long."""
    P = mc.PELVIS
    bind(to("Body", "pelvis"), 1.0, 1.1)
    for s in (1, -1):
        def strap(u, v, s=s):
            along = u if s > 0 else 1 - u
            a = s * (36 + 143 * along)
            z = 1.012 - .008 * min(1, along * 5) + .008 * along + (.030 - .010 * sin(pi * u)) * (v - .5)
            sewn = max(0, 1 - along * 9)                                # its first end lies on the apron
            lie = .0150 - .0050 * min(1, max(0, (z - .985) / .036))     # then on the plates, which go in under the belt
            off = lie + (_drape(s * 36, z) + .0024 - lie) * sewn + .0012 * sin(v * 11 + u * 9) * (1 - sewn)
            return limb(SKIRT, a, a, 0, 1, 2.35, off)(0, z)
        plate(strap, 70, 8, .0016, "linen", P, dn=.0006, bevel=0, grid=(14, 2), back=1, reach=.005)
    p = P @ V(limb(SKIRT, 180, 180, 0, 1, 2.35, .0230)(0, 1.010))
    knot(p, "linen")
    tail(SKIRT, p, 1, .800, "linen", .0190, .835, 10, .046, 11, whole=True)
    tail(SKIRT, p, -1, .640, "linen", .0190, .835, 16, .070, 12)


def build():
    bodice()
    small_things()
    sleeves()
    skirt()
    ties()
    cap()
