"""The look "corset" (robot_nurse_corset): a ward sister of the old school. A closed enamel bodice buttoned to the throat, its
shoulders in three lames, an orthopaedic brace of leather and steel stays laced round the waist, a hip of enamel petals over a
long skirt in heavy folds that opens on her left leg, a torn veil from a band over the brow, and at the belt a chatelaine
with what a sister carries."""
import math
from math import cos, pi, sin

import numpy as np
from mathutils import noise as N

from guards.kit import AY, M, V, at, bind, bolts, box, frm, lathe, limb, pipe, surf, wire

from . import machine as mc
from .dress import CAP, CAP_ON, INNER, SKIRT, armholes, backs, breast, button, collar, grips, leaned, on_waist, tucked, waist, ward_cross
from .stuff import WAISTED, at_one, bar, bump, by_height, cut, plate, ring_skin, skirted, strung, to, torn

HIDES = ("waist", "throat", "stocking", "garters", "greave", "clamp")
SEED = 4
R = math.radians


def brace_top(a):
    """The brace's upper edge."""
    s = abs((a + 180) % 360 - 180)
    return 1.248 + .016 * bump(s, 17) - .006 * bump(s - 38, 16) + .004 * bump(s - 100, 40)


def relief(a, z):
    """A flat breastplate in panels: a seam where the yoke begins, one down each breast, a rolled rim that sits on the brace."""
    s = abs(a)
    seam = s - 45 - 120 * (z - 1.30)
    return (.55 * breast(a, z) - .0028 * bump(z - 1.378 - .010 * bump(s, 40), .0028) + (.0020 * bump(seam - 3.4, 1.7) - .0030 * bump(seam, 1.5)) * (z < 1.374)
            + .0062 * bump(z - brace_top(a) - .0085, .0052) - .0055 * bump(a - 62, 10) * bump(z - 1.310, .017))


def bodice():
    """Enamel to the throat; its foot goes under the brace."""
    bind(to("Body", "chest"), 1.25, 1.25)
    T, off = mc.CHEST, .003
    for s in (1, -1):
        lo, hi = (1.5, 95) if s > 0 else (-95, -1.5)

        def keep(u, v, s=s, lo=lo, hi=hi):
            a, z = lo + (hi - lo) * u, 1.225 + .227 * v
            if s > 0:
                return math.hypot((a - 95) / 7, (z - 1.33) / .012) - .7 - .5 * N.noise(V((a * .3, z * 60, 4)))
            return math.hypot((a + 63) / 15, (z - 1.402) / .021) - .75 - .55 * N.noise(V((a * .12, z * 40, 5))) - .2 * N.noise(V((a * .4, z * 110, 5)))
        plate(ring_skin(T, lo, hi, 1.225, 1.452, 2.3, off, relief), 104, 76, .0034, "enamel", None, keep, dn=.0003, tris=250, reach=.0035)
    backs(1.225, lambda a: 1.450, lambda a, z: -.0050 * bump(a + 130, 13) * bump(z - 1.31, .020), (1.275, 1.33, 1.392), (1.300, 1.372))
    bind(to("Body", "chest"), 1, 1.3)

    def placket(u, v):
        a, z = -5.2 + 10.4 * u, 1.226 + .224 * v
        return limb(T, a, a, 0, 1, 2.3, off + .0032 + relief(a, z))(0, z)
    plate(placket, 10, 50, .0026, "enamel", grid=(2, 9), reach=.0045)
    for z in (1.268, 1.300, 1.332, 1.364, 1.396, 1.428):
        button(mc.on(T, 0, z, off + .0036 + relief(0, z)) @ AY)
    collar(6, 1.500)
    armholes()
    # a ward cross like the cap's, pinned at the throat
    F = at(0, -.0520, 1.472, rx=.06)
    bar((.0070, .0040, .0210), "brass", F, .0010)
    bar((.0210, .0040, .0070), "brass", F @ at(0, -.0004, 0), .0010)


def lames():
    """The upper arms: three enamel lames over the shoulder's drive, riveted to a strap."""
    for s, role in ((1, "BodyArmUpper"), (-1, "BodyToolUpper")):
        bind(to(role, f"upper_arm.{mc.SIDE[s]}"), 1.3, 1.2)
        X = frm(mc.SHOULDER[s], mc.ELBOW[s])
        T = [(-.057, .001, .001, 0, 0), (-.055, .012, .012, 0, 0), (-.049, .029, .029, 0, 0), (-.036, .0425, .0425, 0, 0), (-.015, .0510, .0505, 0, 0), (.010, .0530, .0520, 0, 0),
             (.040, .0505, .0495, 0, 0), (.070, .0460, .0460, 0, 0), (.100, .0425, .0430, 0, 0)]
        for i, (z0, z1) in enumerate(((-.057, .004), (-.012, .040), (.024, .078))):
            def lift(a, z, i=i, z1=z1):
                return .0052 - .0026 * i + .0024 * bump(z - z1 + .003, .004) - (.0050 * bump((a * s - 20) / 24, 1) * bump(z - .055, .012) if i == 2 else 0)

            def keep(u, v, i=i, z0=z0, z1=z1, s=s):
                a, z = -180 + 360 * u, z0 + (z1 - z0) * v
                d = (a - INNER[s] + 180) % 360 - 180
                hole = math.hypot(d / 50, z / .037) - 1
                if s < 0 and i == 1:                                # the right one's middle lame is broken off in front
                    return min(hole, math.hypot(((a - 30 + 180) % 360 - 180) / 34, (z - .040) / .024) - .8 - .5 * N.noise(V((a * .07, z * 60, 2))))
                return min(hole, abs(d) / 62 - 1 if i else 9)
            plate(ring_skin(T, -180, 180, z0, z1, 2.0, 0, lift), 150, 26, .0026, "enamel", X, keep, dn=.0003, bevel=.0008, tris=(330, 210, 230)[i], back=.2)
        for d in (100, 180, 260):
            mc.skin_bolts(T, [(INNER[s] + d, .066)], X=X, r=.0034, h=.003, off=.0010, n=2.0)
            mc.skin_bolts(T, [(INNER[s] + d, .028)], X=X, r=.0034, h=.003, off=.0036, n=2.0)
        plate(ring_skin(T, 0, 360, .090, .105, 2.0, .0053), 60, 3, .0026, "leather", X, bevel=.0006, grid=(14, 1), back=1, reach=.004)
        lathe([(0, .088), (.0400, .088), (.0400, .106), (0, .106)], "frame", X, 32, .0010, lo=12)       # what it is clamped on


def brace():
    """The brace: leather over a dark lining, twelve steel stays, a busk in front, two buckled belts, laced behind."""
    bind(to("Body", WAISTED), 1.2, 1.3)

    low, top = 1.058, brace_top
    plate(lambda u, v: waist(360 * u, low + .004 + (1.240 - low) * v, -.0030), 60, 20, .002, "ribbon", dn=0, bevel=0, grid=(18, 5), rim=False, reach=.003)
    for s in (1, -1):
        def half(u, v, s=s):
            a = s * (4 + 167 * (u if s > 0 else 1 - u))
            z = low + (top(a) - low) * v
            k = abs(((abs(a) - 18) / 25) % 1 - .5) * 2              # sewn in panels: a little full between the stays
            return waist(a, z, .0035 + .0016 * (1 - k ** 2) + .0014 * bump(z - top(a) + .003, .0035) + .0014 * bump(abs(a) - 168, 2))
        plate(half, 110, 48, .0032, "leather", dn=.0004, bevel=.0008, grid=(20, 8), reach=.007)
        for a in (18, 43, 68, 93, 118, 143):                        # the stays
            z0, z1 = low + .010, top(a) - .008
            plate(lambda u, v: waist(s * a + (u - .5) * (6.2 + 2.2 * abs(v - .4)), z0 + (z1 - z0) * v, .0066), 5, 30, .0022, "steel", bevel=.0006, grid=(1, 6), reach=.003)
            bolts([(F.translation, F.to_3x3().to_4x4() @ AY) for F in (on_waist(s * a, z, .0068) for z in (z0 + .005, z1 - .005))], "brass", M(), .0024, .0016)
        plate(lambda u, v: waist(s * 4.4 + 6.4 * (u - .5), low + .006 + (top(0) - .004 - low - .006) * v, .0068), 6, 34, .0026, "steel", bevel=.0007, grid=(1, 7), reach=.007)
        for k in range(6):                                          # the eyelets
            F = on_waist(180 - s * 13, 1.078 + .030 * k, .0072) @ AY
            lathe([(.0026, 0), (.0058, 0), (.0058, .0012), (.0036, .0020), (.0026, .0010)], "brass", F, 18, .0002, lo=False)
    for z in (1.092, 1.126, 1.160, 1.194, 1.228):                   # the busk's clasps
        F = on_waist(0, z, .0085)
        box((.0145, .0030, .0085), "steel", F, .0008, lo=False)
        lathe([(0, 0), (.0040, 0), (.0040, .0024), (.0026, .0034), (0, .0036)], "brass", F @ at(-.003, -.0014, 0) @ AY, 14, .0003, lo=False)
    for z, b in ((1.104, -30), (1.202, 30)):                        # the belts over it, their buckles
        plate(lambda u, v: waist(-171 + 342 * u, z + .017 * (v - .5) + .002 * sin(u * 9), .0092), 90, 3, .0028, "leather", bevel=.0007, grid=(24, 1), back=1, reach=.008)
        F = on_waist(b, z + .001, .0125)
        for x, y, w, h in ((0, .0115, .024, .0034), (0, -.0115, .024, .0034), (.0105, 0, .0034, .025), (-.0105, 0, .0034, .025)):
            box((w, .0030, h), "chrome", F @ at(x, 0, y), .0008, lo=False)
        pipe(F @ V((-.0100, -.0008, 0)), F @ V((.0100, -.0020, .0006)), .0013, "chrome", lo=False)
    bind(to("Body", WAISTED), 1, 1)
    for d in (1, -1):                                               # the lace, crossed, and its two ends
        P = [waist(180 - d * (13 if k % 2 else -13), 1.078 + .030 * k, .0095 + .0010 * d * (k % 2)) for k in range(6)]
        wire([[a, b] for a, b in zip(P, P[1:])], "cotton", .0026, 5, tol=.003)
        wire([[waist(180 + d * 6, 1.078, .010), *(mc.PELVIS @ V(limb(SKIRT, 180 + d * a, 180 + d * a, 0, 1, 2.35, o)(0, z))
                                                  for a, z, o in ((8, 1.046, .0170), (11, 1.008, .0215), (13, .972, .0320), (14, .930 - .010 * d, .0350)))]], "cotton", .0022, 5, tol=.003)


# the long skirt: (z, half width, half depth, cx, cy); from the belt it follows the hips, below them it hangs
LONG = [(.440, .204, .204, 0, -.004), (.480, .184, .188, 0, -.006), (.530, .170, .176, 0, -.008), (.590, .164, .168, 0, -.008), (.660, .166, .166, 0, -.004), (.740, .174, .165, 0, .004),
        (.820, .183, .162, .004, .014), (.880, .187, .160, .008, .022), (.930, .183, .153, .010, .027), (.980, .165, .138, .010, .024), (1.020, .136, .112, .010, .012), (1.050, .108, .088, .010, 0)]


def long_skirt():
    """Cotton gone grey in heavy folds, drawn in at the knee and wide under it, its hem torn on the wheel; one seam has gone from the hem to the
    thigh, and her left leg stands in the gap."""
    bind(to("Body", skirted(1.020, .962, .58)), 1.0, 1.0)      # (over the top of her legs it goes with them already)
    seam, up = 34, .84

    def gap(z):
        return -5 + 36 * max(0, (up - z) / (up - .46)) ** .8

    def f(u, v):
        z = .452 + (1.052 - .452) * v
        g = gap(z)
        a = seam + g + (360 - 2 * g) * u
        k = min(1, max(0, (.985 - z) / .36))
        w = R(a) * 11 + 1.3 * sin(R(a) * 2 + 2 * z) + .5 * sin(R(a) * 3)     # heavy folds from the hip down: round backs, narrow valleys
        folds = .0235 * (1 - abs(sin(w / 2)) ** 1.6) - .0075 + .0035 * sin(R(a) * 26 + 3 * z) * k + .0012 * sin(R(a) * 57)
        edge = bump(u, .022) + bump(u - 1, .022)                    # its two edges curl away
        o = -.004 + k ** 1.15 * folds * (1 - .7 * edge) + .020 * k * edge + .0032 * u * min(1, max(0, (z - up + .05) / .05))
        return leaned(V(limb(LONG, a, a, 0, 1, 2.2, o)(0, z)), .66, .98)

    def left(u, v):
        hem = v - .012 - (.030 + .075 * max(0, N.noise(V((u * 6, 5, 2))) + .15)) * (torn(21, u, 0, 9, 34) - .5)
        rip = min(abs(u - c - .006 * sin(v * 30)) - w * max(0, 1 - v / t) for c, w, t in ((.36, .010, .26), (.71, .014, .20)))
        frayed = min(u, 1 - u) - .010 * max(0, N.noise(V((v * 14, 2, 7))) + .4 * N.noise(V((v * 60, 2, 7))))
        return min(hem, rip + .0012 if v < .3 else 9, frayed if v < .62 else 9)
    plate(f, 380, 110, .0013, "cotton", None, left, dn=.0008, bevel=0, tris=1250, rim=False, back=.32, reach=.011)


def petals():
    """The hip: six enamel petals under the belt, one bent up, two worn to the iron."""
    P, T = mc.PELVIS, SKIRT
    half = 34
    for i in range(6):
        c = 30 + 60 * i
        o = .0030 if i % 2 else .0095
        bind(to("Body", skirted(1.040, .962, .58)), 1.25, 1.2)      # (the skirt pushes them out before it)

        def low(a, c=c, i=i):
            return .944 + .040 * (abs(a - c) / half) ** 2.2 + .005 * sin(i * 2.1)

        def lift(a, z, c=c, i=i, low=low, o=o):
            k, h = (a - c) / half, z - low(a)
            r = tucked(z, o, 1 - i % 2) + .0036 * bump(h - .003, .0038) + .0065 * bump(h, .040) - .0012 * k * k - .0024 * bump(k, .05) * (h > .020) * (z < 1.02)
            return r + (.011 * bump(h, .034) * max(0, k + .1) if i == 2 else 0) - (.0060 * bump(k + .2, .3) * bump(z - 1.000, .018) if i == 5 else 0)

        def keep(u, v, i=i):
            return 9 if i not in (0, 4) else math.hypot((u - (.80 if i == 0 else .22)) / .15, (v - .02) / .20) - .8 - .7 * N.noise(V((u * 9, v * 12, i + 3))) - .25 * N.noise(V((u * 30, v * 36, i)))
        plate(ring_skin(T, c - half, c + half, low, 1.060, 2.35, o, lift), 54, 44, .0032, "enamel", P, keep, dn=.0005, bevel=.0010, tris=130, back=.35)
        for d in (-17, 17):
            lathe([(0, 0), (.0052, 0), (.0046, .0024), (0, .0030)], "steel", P @ mc.on(T, c + d, 1.014, o + tucked(1.014, o, 1 - i % 2) + .0004, 2.35) @ AY, 14, .0004, lo=False)
    bind(to("Body", "pelvis"), 1, .8)
    plate(limb(T, 0, 360, 1.020, 1.060, 2.35, -.0045), 60, 8, .003, "graphite", P, dn=0, grid=(16, 2), rim=False)


def chatelaine():
    """A brass plate hooked over the belt with three chains, straight down over the petals: scissors, a ward key, a needle case."""
    P, T = mc.PELVIS, SKIRT
    bind(to("Body", "pelvis"), 1.1, 1.3)
    F = P @ mc.on(T, -24, 1.040, .0125, 2.35)
    box((.0260, .0032, .0340), "brass", F, .0030, lo=True)
    box((.0052, .0016, .0170), "tar", F @ at(0, -.0020, .0020), .0004, lo=False)
    box((.0170, .0016, .0052), "tar", F @ at(0, -.0020, .0020), .0004, lo=False)
    wire([[F @ V((-.0170, -.0030, -.0150)), F @ V((.0170, -.0030, -.0150))]], "brass", .0026, 1)

    def plumb(x, down, off):
        """Straight below a place of the plate's bar, on the petals: a frame that hangs true, its -y looking out."""
        to = F @ V((x, -.0030, -.0150)) - V((0, 0, down))
        a, z = -24.0, 1.040 - down
        for _ in range(8):
            p = P @ mc.on(T, a, z, off, 2.35).translation
            a, z = a + (to.x - p.x) * 330, z + to.z - p.z
        return M.Translation(p) @ M.Rotation(R(a), 4, "Z")
    ends = []
    hangs = skirted(1.030, .955, .58)                               # they lie on the petals
    for x, down, off in ((-.0140, .098, .0290), (0, .128, .0290), (.0140, .088, .0290)):
        path = [F @ V((x, -.0030, -.0150)), *(plumb(x, down * k / 5, .0150 + (off - .0150) * min(1, k / 2.5)).translation for k in range(1, 6))]
        end = plumb(x, down, off)
        bind(to("Body", strung(lambda pts: {"pelvis": np.ones(len(pts))}, hangs, path[0], end.translation)), 1.1, 1.3)
        wire([path], "brass", .0022, 2, tol=.003)
        ends.append(end)
    bind(to("Body", at_one(hangs, ends[0].translation)), 1.1, 1.3)
    grips(ends[0] @ at(0, 0, -.030), .0080, .0098, .030, .0022)
    wire([[ends[0] @ V((-.0110, 0, .0080)), ends[0] @ V((.0110, 0, .0080))]], "brass", .0022, 1)     # the bar both its rings hang on
    for s in (1, -1):                                               # the scissors' blades
        bar((.0050, .0016, .062), "chrome", ends[0] @ at(s * .0022, -.0010 * s, -.080, ry=s * .045))
    K = ends[1]
    bind(to("Body", at_one(hangs, K.translation)), 1.1, 1.3)
    wire([[K @ V((.0085 * cos(t), 0, -.009 + .0085 * sin(t))) for t in [2 * pi * i / 12 for i in range(13)]]], "steel", .0022, tol=.0008)
    wire([[K @ V((0, 0, -.017)), K @ V((0, 0, -.068))]], "steel", .0024, 1)
    bar((.0125, .0024, .0140), "steel", K @ at(.0070, 0, -.060))
    bind(to("Body", at_one(hangs, ends[2].translation)), 1.1, 1.3)
    lathe([(0, -.052), (.0060, -.052), (.0068, -.049), (.0068, -.022), (.0062, -.021), (.0072, -.020), (.0072, -.008), (.0040, -.003), (0, -.002)], "chrome", ends[2], 20, .0004, lo=8)


def band():
    """What holds the veil: a low band of enamel over the brow, the ward's cross on it."""
    X, T = CAP_ON, CAP
    bind(to("Body", "head"), 1.5, 1.4)

    def high(a):
        return 1.7500 - .016 * (abs(a) / 122) ** 2.2

    def lift(a, z):
        return .0040 + .0030 * bump(z - high(a) + .003, .0036) + .0022 * bump(z - 1.7115, .0032)
    plate(ring_skin(T, -122, 122, lambda a: 1.7085 + .010 * max(0, (abs(a) - 84) / 38) ** 1.5, high, 2.5, 0, lift), 130, 20, .0028, "enamel", X, dn=.0003, bevel=.0009, grid=(26, 3), back=1, reach=.0035)

    def skin(u, v):
        a, z = -11 + 22 * u, 1.7135 + .0320 * v
        return limb(T, a, a, 0, 1, 2.5, .0050 + lift(a, 1.73))(0, z)
    ward_cross(skin, X, .172, .169)
    for s in (1, -1):
        F = X @ mc.on(T, 106 * s, 1.734, .0072, 2.5) @ AY           # a pin through the band and the veil's corner under it
        lathe([(0, -.030), (.0030, -.030), (.0030, 0), (.0062, 0), (.0056, .0026), (0, .0034)], "brass", F, 16, .0004, lo=6)


def veil():
    """A sister's veil: grey cotton from behind the band over the crown and the coil, falling in folds behind her shoulders,
    longer on her left, a dark ribbon sewn along what is left of its hem."""
    bind(to("Body", by_height((1.36, "veil.2"), (1.53, "veil.1"), (1.665, "head"))), 1.0, .9)

    def way(s):
        """A thread of it from the brow to the hem; s: how far to her left (-1 to 1)."""
        out = 1 - .60 * s * s
        A, B = (V(limb(CAP, a, a, 0, 1, 2.4, o)(0, z)) for a, z, o in ((112 * s, 1.738, .0004), (180 - 70 * s, 1.738, .0120)))
        C = (A + B) / 2
        C.z = 1.742 + .064 * max(0, 1 - (C.x / .104) ** 2 - ((C.y - .014) / .122) ** 2) ** .6
        return [CAP_ON @ A, CAP_ON @ C, CAP_ON @ B, V((s * .124, .030 + .158 * out, 1.648)), V((s * .150, .036 + .150 * out, 1.530)), V((s * .170, .052 + .120 * out, 1.425)),
                V((s * .184, .056 + .130 * out, 1.300 - .050 * s + .022 * cos(5 * s + 1)))]

    def f(u, v, up=0.0):
        s = 2 * u - 1
        P = way(s)
        t = v * 6
        i = min(int(t), 5)
        t -= i
        p, q, m0, m1 = P[i], P[i + 1], (P[i + 1] - P[max(i - 1, 0)]) / 2, (P[min(i + 2, 6)] - P[i]) / 2
        c = p * (2 * t ** 3 - 3 * t * t + 1) + m0 * (t ** 3 - 2 * t * t + t) + q * (3 * t * t - 2 * t ** 3) + m1 * (t ** 3 - t * t)
        k = min(1, max(0, v - .34) * 2.1)
        w = s * 13 + 1.2 * sin(s * 3 + v * 2)
        fold = k * (.0300 * (1 - abs(sin(w / 2)) ** 1.5) - .0100 + .0030 * sin(s * 31 + 4 * v))
        return c + V((s * .5, 1, 0)).normalized() * (fold + .010 * k * abs(s) ** 6 + up)

    def left(u, v):
        hem = 1 - v - .012 - (.040 + .16 * max(0, N.noise(V((u * 4, 8, 3))) + .1)) * (torn(33, u, 0, 7, 26) - .5)
        side = min(u, 1 - u) - .012 * max(0, N.noise(V((v * 10, 6, 7))) + .4 * N.noise(V((v * 40, 6, 7))))
        rips = min(abs(u - c - .012 * sin(v * 17)) - w * max(0, (v - t) / (1 - t)) for c, w, t in ((.70, .022, .72), (.27, .030, .80)))
        return min(hem, side if v > .42 else 9, rips + .0012 if v > .70 else 9)
    plate(f, 220, 130, .0013, "cotton", None, left, dn=.0005, bevel=0, tris=900, rim=False, back=.4, reach=.010)

    def line(u, v):
        return .862 + .030 * v + .012 * N.noise(V((u * 5, 1, 4)))
    ribbon, keep = cut(lambda u, v: f(u, line(u, v), .0011), lambda u, v: min(left(u, line(u, v)), .10 + N.noise(V((u * 6, 3, 9)))), 220, 4)
    surf(ribbon, 220, 4, .0010, "ribbon", None, keep, 0, 0, lo=False)


def build():
    bodice()
    lames()
    brace()
    long_skirt()
    petals()
    chatelaine()
    band()
    veil()
