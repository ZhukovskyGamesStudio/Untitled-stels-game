"""The look "micro" (robot_nurse_micro): the light one, built for work on the move. A sleeveless bib with the ward's cross on
broad plain straps over a graphite yoke, an upturned kidney dish pinned on her head for a cap, a roll of bandage wound round
the waist and tied behind in a great torn bow, a flared skirt of two tiers of enamel petals over a torn hem, and under it a
machine's plated hips and thighs, three ampoules in clips on one of them."""
import math
from math import cos, pi, sin

from mathutils import noise as N

from guards.kit import AY, M, V, at, bind, bolts, box, frm, lathe, limb, piston, surf, wire

from . import machine as mc
from .dress import INNER, along, armholes, backs, breast, button, collar, fob, knot, tail, tucked, waist, ward_cross
from .stuff import WAISTED, at_one, bump, plate, ring_skin, to, torn

HIDES = ("waist", "throat", "stocking", "garters")
SEED = 8
R = math.radians


def top(a):
    """The bodice's upper edge: straight across the breast, a little up where the straps leave it, down under the arms."""
    s = abs((a + 180) % 360 - 180)
    return 1.352 + .008 * bump(s - 34, 12) - .017 * bump(s - 90, 26) - .006 * bump(s, 10)


def relief(a, z):
    s = abs(a)
    return (breast(a, z) + .0030 * bump(z - top(a) + .003, .004) + .0024 * bump(s - 21, 1.4) * (z < 1.34) - .0060 * bump(a + 58, 11) * bump(z - 1.285, .017)
            + .0050 * bump(_hole(a, z) - 1, .3))


def _hole(a, z):
    """How far from the hole in her right flank: about 1 at its edge."""
    return math.hypot((a + 80) / 15, (z - 1.248) / .026)


def bodice():
    T, off = mc.CHEST, .003
    bind(to("Body", "chest"), 1.1, 1.0)
    plate(limb(T, 0, 360, 1.322, 1.455, 2.3, -.0014), 80, 24, .003, "graphite", bevel=0, grid=(22, 6), rim=False)   # the yoke
    for a in (-60, -20, 20, 60, 120, 160, 200, 240):
        mc.skin_bolts(T, [(a, 1.428)], r=.0034, h=.0026, off=-.0012)
    bind(to("Body", "chest"), 1.25, 1.25)
    for s in (1, -1):
        lo, hi = (0, 95) if s > 0 else (-95, 0)

        def keep(u, v, s=s, lo=lo, hi=hi):
            a = lo + (hi - lo) * u
            z = 1.170 + (top(a) - 1.170) * v
            if s < 0:
                return _hole(a, z) - .80 - .55 * N.noise(V((a * .11, z * 34, 6))) - .22 * N.noise(V((a * .32, z * 95, 6)))
            return math.hypot((a - 40) / 7, (z - top(a)) / .010) - .7 - .5 * N.noise(V((a * .3, z * 60, 8)))
        plate(ring_skin(T, lo, hi, 1.170, top, 2.3, off, relief), 104, 76, .0034, "enamel", None, keep, dn=.0003, tris=250, reach=.0035)
    backs(1.170, top, lambda a, z: .0026 * bump(z - top(a) + .003, .004), (1.215, 1.275, 1.322), (1.250, 1.312))
    # the double front: a second sheet buttoned over the first
    bind(to("Body", "chest"), 1.1, 1.3)

    def flap(u, v):
        a = -17.5 + 35 * u
        z0, z1 = 1.172, top(a) - .012
        z = z0 + (z1 - z0) * v
        return limb(T, a, a, 0, 1, 2.3, off + .0034 + relief(a, z) - .0012 * bump(abs(a) - 14.8, .8))(0, z)
    plate(flap, 34, 50, .0026, "enamel", grid=(5, 8), reach=.0045)
    for z in (1.194, 1.222, 1.250):
        for a in (-11.5, 11.5):
            button(mc.on(T, a, z, off + .0038 + relief(a, z)) @ AY)

    def skin(u, v):                                                 # the ward's cross, as large as the bib carries it
        a, z = -13.5 + 27 * u, 1.266 + .062 * v
        return limb(T, a, a, 0, 1, 2.3, off + .0072 + relief(a, z))(0, z)
    ward_cross(skin, M(), .172, .169)
    collar(9, 1.482)
    armholes()
    F = at(0, -.0530, 1.462, rx=.06)                                # a brass tag at the throat
    box((.0200, .0030, .0130), "brass", F, .0020)
    box((.0130, .0006, .0040), "tar", F @ at(0, -.0016, 0), .0001, lo=False)
    fob(52, 1.330, relief)


def _strap(s, t, off=.0055):
    """A shoulder strap at t, from its foot on the breast (0) over the shoulder to the back (1): its middle, across, outward."""
    P = [(34, 1.340), (37, 1.378), (44, 1.412), (64, 1.436), (90, 1.4425), (116, 1.436), (136, 1.412), (143, 1.378), (146, 1.340)]
    k = min(1, max(0, (.11 - min(t, 1 - t)) / .08))                 # both ends go in under the bodice's edge, still on the yoke
    F = [mc.on(mc.CHEST, s * a, z, off - (off - .0004) * k * k * (3 - 2 * k)) for a, z in P]
    p, out = along([f.translation for f in F], t), -along([f.col[1].xyz for f in F], t)
    run = along([f.translation for f in F], min(1, t + .01)) - along([f.translation for f in F], max(0, t - .01))
    side = run.cross(out).normalized()
    return p, side, side.cross(run).normalized()


def straps():
    """Two broad plain straps of enamel over the shoulders, screwed to the yoke."""
    bind(to("Body", "chest"), 1.2, 1.2)
    for s in (1, -1):
        def strap(u, v, s=s):
            p, side, out = _strap(s, v)
            return p + side * (u - .5) * .042 + out * (.0022 * bump(abs(u - .5) - .44, .05) - .010 * (u - .5) ** 2)

        def left(u, v, s=s):                                        # the right one is bitten
            return math.hypot(u / .30, (v - .40) / .07) - .8 - .6 * N.noise(V((u * 6, v * 24, 3))) if s < 0 else 9
        plate(strap, 26, 90, .0028, "enamel", None, left, bevel=.0008, tris=130, back=.4, reach=.0035)
        for t in (.17, .50, .83):
            p, _, out = _strap(s, t, .0050)
            lathe([(0, 0), (.0050, 0), (.0044, .0022), (0, .0028)], "steel", frm(p, p + out), 14, .0004, lo=False)


def caps():
    """A single enamel cup over each shoulder's drive, a turn of bandage on the clamp under it."""
    for s, role in ((1, "BodyArmUpper"), (-1, "BodyToolUpper")):
        bind(to(role, f"upper_arm.{mc.SIDE[s]}"), 1.3, 1.2)
        X = frm(mc.SHOULDER[s], mc.ELBOW[s])
        T = [(-.054, .001, .001, 0, 0), (-.052, .012, .012, 0, 0), (-.046, .029, .029, 0, 0), (-.033, .0415, .0415, 0, 0), (-.012, .0490, .0485, 0, 0), (.012, .0505, .0500, 0, 0),
             (.040, .0480, .0475, 0, 0), (.070, .0440, .0445, 0, 0), (.100, .0425, .0430, 0, 0)]

        def lift(a, z):
            return .0022 * bump(z - .040, .004) - .0020 * bump(z - .012, .003)

        def keep(u, v, s=s):
            a, z = -180 + 360 * u, -.054 + .098 * v
            d = (a - INNER[s] + 180) % 360 - 180
            hem = .043 - .020 * bump(d, 60) - z
            return min(math.hypot(d / 50, z / .037) - 1, hem / .03, 9 if s > 0 else math.hypot(((a + 60 + 180) % 360 - 180) / 24, (z - .036) / .020) - .8 - .5 * N.noise(V((a * .08, z * 60, 9))))
        plate(ring_skin(T, -180, 180, -.054, .044, 2.0, 0, lift), 170, 44, .0026, "enamel", X, keep, dn=.0003, bevel=.0008, tris=430, back=.2)
        plate(ring_skin(T, 0, 360, .066, .088, 2.0, .0015, lambda a, z: .0012 * sin(a * .16 + z * 300)), 70, 6, .0020, "bandage", X, dn=.0004, bevel=0, grid=(14, 1), back=1, reach=.004)
        lathe([(0, .064), (.0415, .064), (.0415, .090), (0, .090)], "frame", X, 32, .0010, lo=12)


# the skirt: (z, half width, half depth, cx, cy) in the pelvis's frame; under the belt the same as the others'
FLARE = [(.850, .208, .242, 0, .017), (.885, .207, .238, 0, .017), (.925, .204, .227, 0, .018), (.960, .193, .203, .003, .018), (.990, .172, .170, .006, .015),
         (1.020, .142, .125, .010, .010), (1.05, .112, .091, .010, 0), (1.075, .088, .072, .010, -.009), (1.09, .078, .064, .010, -.013)]


def skirt():
    """Two tiers of enamel petals, the lower set in the gaps of the upper; one lost where the mallet's handle hangs."""
    P, T = mc.PELVIS, FLARE

    def petal(c, half, z0, z1, o, seed, tris, bent=0.0, cut=None):
        bind(to("Body", "pelvis"), 1.25, 1.1)

        def low(a):
            return z0 + .026 * (abs(a - c) / half) ** 2.4 + .003 * sin(seed * 2.3)

        def lift(a, z):
            k, h = (a - c) / half, z - low(a)
            return (tucked(z, o, 1 - seed % 2) + .0034 * bump(h - .003, .0036) - .0020 * bump(k, .06) * (h > .012) * (h < .075) + .0050 * (1 - k * k) * bump(h, .05)
                    + bent * bump(h, .030) * max(0, .3 + k) - (.0125 * bump(z - .965, .045) * bump(a - 252, 20) if o > .01 else 0))    # pressed in by the mallet

        def keep(u, v):
            return 9 if not cut else math.hypot((u - cut) / .19, (v - .02) / .22) - .8 - .7 * N.noise(V((u * 8, v * 11, seed))) - .25 * N.noise(V((u * 28, v * 34, seed)))
        plate(ring_skin(T, c - half, c + half, low, z1, 2.35, o, lift), 40, 38, .0030, "enamel", P, keep, dn=.0004, bevel=.0009, tris=tris, back=.4)
    for i in range(10):
        if i == 7:
            continue
        petal(18 + 36 * i, 19.5, .878, .990, .0010 if i % 2 else .0058, i, 80, .016 if i == 4 else 0, .75 if i == 0 else None)
    for i in range(8):
        petal(45 * i, 24, .950, 1.050, .0130 if i % 2 else .0180, 20 + i, 90, .008 if i == 2 else 0, .25 if i == 5 else None)
        for d in (-12, 12):
            lathe([(0, 0), (.0050, 0), (.0044, .0022), (0, .0028)], "steel", P @ mc.on(T, 45 * i + d, 1.000, (.0130 if i % 2 else .0180) + tucked(1.000, .0130 if i % 2 else .0180, 1 - i % 2) + .0006, 2.35) @ AY, 14, .0004, lo=False)
    bind(to("Body", "pelvis"), 1, .8)
    wire([[P @ mc.on(T, a, .905, -.008, 2.35).translation for a in range(0, 360, 12)]], "steel", .0034, 3, True)
    plate(limb(T, 0, 360, 1.020, 1.076, 2.35, -.003), 60, 8, .003, "graphite", P, dn=0, grid=(16, 2), rim=False)

    def frill(u, v):
        a, z, k = 360 * u, .842 + .130 * v, 1 - v
        o = -.022 + k * (.0130 * sin(R(a) * 19 + 1.2 * sin(R(a) * 3)) + .0025 * sin(R(a) * 45))
        return limb(T, a, a, 0, 1, 2.2, o)(0, z)
    plate(frill, 420, 24, .0012, "cotton", P, lambda u, v: v - .05 - .30 * (torn(13, u, 0, 12, 46) - .5), dn=0, bevel=0, tris=520, rim=False, back=.35, reach=.005)


def hips():
    """The machine's own plating under the skirt: one graphite shell round the pelvis, on each thigh a cuff, an enamel guard on its
    outer side and a ram in front."""
    P = mc.PELVIS
    T = [(.842, .150, .110, 0, .010), (.870, .163, .125, 0, .013), (.920, .168, .133, 0, .017), (.970, .154, .122, .004, .014), (1.020, .124, .100, .008, .006), (1.050, .100, .080, .010, -.001)]
    bind(to("Body", "pelvis"), 1.1, 1.0)

    def seams(a, z):
        s = abs((a + 180) % 360 - 180)
        return -.0026 * (bump(s - 88, 1.3) + bump(s, 1.2) + bump(s - 180, 1.2)) - .0024 * bump(z - .955 + .020 * bump(s, 50), .0026) + .0024 * bump(z - .846, .004)
    plate(ring_skin(T, 0, 360, lambda a: .842 + .030 * bump(abs((a + 180) % 360 - 180) - 90, 40), 1.050, 2.4, 0, seams), 150, 70, .004, "graphite", P, dn=.0004, bevel=.0010, grid=(28, 7), reach=.005)
    for a in (-70, -35, 35, 70, 110, 145, 215, 250):
        lathe([(0, 0), (.0055, 0), (.0048, .0026), (0, .0032)], "steel", P @ mc.on(T, a, .905, .0004, 2.4) @ AY, 14, .0004, lo=False)

    def floor(u, v):
        p = V(limb(T, 360 * u, 360 * u, 0, 1, 2.4, -.004)(0, .872))
        return V((0, .013, .858)).lerp(p, v)
    plate(floor, 40, 6, .003, "graphite", P, dn=0, bevel=0, grid=(16, 2), rim=False)
    for s in (1, -1):
        bind(to("Body", f"thigh.{mc.SIDE[s]}"), 1.1, 1.0)
        X = frm(mc.HIP[s], mc.KNEE[s])
        plate(ring_skin(mc.THIGH, 0, 360, .034, lambda a: .112 + .008 * cos(R(a)), 2.3, .0060, lambda a, z: .0026 * bump(z - .108 - .008 * cos(R(a)), .004)), 70, 24, .0036, "graphite", X, dn=.0004,
              bevel=.0009, grid=(18, 3), reach=.0045)
        out = -90 * s                                               # the outer side, in the leg's frame

        def rim(a, z, out=out):
            return .0024 * bump(abs(a - out) - 45, 2.6) + .0024 * bump(z - .149, .0032) + .0024 * bump(z - .259 + .024 * ((a - out) / 47) ** 2, .0032)

        def left(u, v, s=s):                                        # the right one has lost a corner
            return math.hypot((u - .02) / .30, (v - 1) / .24) - .8 - .4 * N.noise(V((u * 8, v * 8, 5))) if s < 0 else 9
        plate(ring_skin(mc.THIGH, out - 47, out + 47, .146, lambda a, out=out: .262 - .024 * ((a - out) / 47) ** 2, 2.3, .0065, rim), 60, 50, .0030, "enamel", X, left, dn=.0004,
              bevel=.0009, tris=130, back=.3)
        for d, z in ((-36, .160), (36, .160), (-34, .236), (34, .236)):
            if s > 0 or (d, z) != (-34, .236):
                lathe([(0, 0), (.0050, 0), (.0044, .0022), (0, .0028)], "steel", X @ mc.on(mc.THIGH, out + d, z, .0068) @ AY, 14, .0004, lo=False)
        a = out + 66 * s                                            # towards the front
        ends = [mc.on(mc.THIGH, a, z, .0150, X=X) for z in (.118, .268)]
        piston(ends[0].translation, ends[1].translation, .0066)
        for F in ends:                                              # the feet it stands on
            box((.018, .020, .020), "frame", F @ at(0, .0080, 0), .002)


def ampoules():
    """Three glass ampoules in the clips of a steel rail, screwed on her left thigh's guard."""
    X = frm(mc.HIP[1], mc.KNEE[1])
    T = mc.THIGH
    bind(to("Body", "thigh.L"), 1.1, 1.3)
    z = .200
    plate(ring_skin(T, -116, -64, z - .008, z + .008, 2.3, .0095), 24, 3, .0030, "steel", X, bevel=.0008, grid=(6, 1), reach=.003)
    for a in (-106, -90, -74):
        G = mc.on(T, a, z, .0175, X=X)
        lathe([(0, -.030), (.0056, -.030), (.0066, -.028), (.0066, .014), (.0030, .019), (.0034, .027), (0, .029)], "empty", G, 16, .0003, lo=7)
        lathe([(0, -.0305), (.0070, -.0305), (.0070, -.022), (0, -.022)], "brass", G, 16, .0003, lo=False)
        surf(lambda u, v: (.0078 * cos(2 * pi * u), .0078 * sin(2 * pi * u), .010 * (v - .5)), 20, 2, .0014, "steel", G, None, 0, .0003, lo=False)
    for a in (-113, -67):
        bolts([(V(), AY)], "brass", mc.on(T, a, z, .0099, X=X), .0032, .0024)


def sash():
    """A wide bandage wound three times round the waist, a great bow of it behind, one tail torn short."""
    bind(to("Body", WAISTED), 1.1, 1.1)
    for i, (z, tilt) in enumerate(((1.082, .006), (1.160, -.007), (1.120, .003))):
        def band(u, v, i=i, z=z, tilt=tilt):
            a = 360 * u
            return waist(a, z + tilt * sin(R(a + 40 * i)) + .046 * (v - .5), .0050 + .0030 * i + .0016 * sin(v * 15 + .6 * sin(R(a * 3))) - .0020 * abs(2 * v - 1) ** 3)
        plate(band, 90, 16, .0018, "bandage", dn=.0006, bevel=0, grid=(20, 3), reach=.005)
    p = waist(180, 1.112, .020)
    bind(to("Body", at_one(WAISTED, p)), 1.1, 1.1)                  # the bow goes with its knot, whole
    for s in (1, -1):
        # a loop: out along the back, round, and home again nearer to it; her left one stands higher
        k = 1.0 if s > 0 else .92
        P = [p + V((s * x * k, y, z + .012 * (s > 0) * x / .16)) for x, y, z in ((.004, .004, 0), (.052, .034, .024), (.116, .040, .030), (.164, .022, .006), (.150, .000, -.016), (.088, .002, -.006), (.006, -.002, 0))]

        def loop(u, v, s=s, P=P):
            u = u if s > 0 else 1 - u                               # (its face out)
            q = along(P, v)
            far = abs(q.x - p.x)
            pinch = max(0, 1 - far / .070)
            return q + V((s * .012 * (u - .5), .0060 * pinch * sin(u * 14) + .005 * sin(u * 6 + v * 4), (u - .5) * (.022 + .066 * min(1, far / .115) ** .8) - .014 * (far / .14) ** 2))
        plate(loop, 24, 70, .0014, "bandage", None, dn=.0010, bevel=0, tris=150, back=.8, reach=.008)
    tail(FLARE, p, 1, .700, "bandage", .0405, wide=.064, seed=6, whole=True)
    tail(FLARE, p, -1, .800, "bandage", .0360, wide=.060, seed=4)
    knot(p, "bandage")


DISH = [(.0072, -.0012), (.0082, .0016), (.0050, .0040), (.0004, .0060), (-.0036, .0210), (-.0078, .0370), (-.0112, .0425), (-.0165, .0450)]


def dish():
    """Her cap: an enamelled kidney dish turned over, its round side to the front, held by a long needle through it and the
    crown; the dark line round its rim, the ward's cross in front."""
    X = mc.HEAD @ at(.002, -.016, 1.7430) @ M.Rotation(R(-5), 4, "Y") @ M.Rotation(R(-9), 4, "X")
    bind(to("Body", "head"), 1.5, 1.4)
    plate(limb(mc.SKULL, 0, 360, 1.692, 1.7645, 2.25, -.0048), 60, 20, .003, "graphite", mc.HEAD, bevel=0, grid=(16, 4), rim=False)     # the crown, closed: the dish leaves it bare

    def outline(a, o, z):
        s, c = sin(R(a)), cos(R(a))
        x, y = (math.copysign(abs(k) ** .87, k) for k in (s, c))
        return V(((.104 + o) * x, .030 * abs(x) ** 2.2 - (.060 + o) * y, z))

    def side(a, v):
        """Its wall: v from the rim (0) to the edge of its bottom, which is on top (1)."""
        k = min(int(v * 7), 6)
        (o0, z0), (o1, z1) = DISH[k], DISH[k + 1]
        t = v * 7 - k
        dent = .0055 * bump(((a - 62 + 180) % 360 - 180) / 17, 1) * bump(v - .62, .20)
        return o0 + (o1 - o0) * t - dent, z0 + (z1 - z0) * t

    def wall(u, v):
        return outline(360 * u, *side(360 * u, v))
    plate(wall, 150, 28, .0024, "enamel", X, dn=.0003, bevel=.0006, grid=(28, 7), back=1, reach=.0035)

    def lid(u, v):
        return outline(360 * u, *DISH[-1]).lerp(V((0, .004, .0462)), v) - V((0, 0, .0010 * bump(v - .10, .05)))
    plate(lid, 90, 14, .0024, "enamel", X, dn=.0003, bevel=0, grid=(28, 2), rim=False, back=1, uvf=lambda p: (p.x, p.y))

    def line(u, v):
        o, z = side(360 * u, .02 + .33 * v)
        return outline(360 * u, o + .0006, z)
    surf(line, 150, 5, .0010, "painted", X, None, .0002, 0, lo=False)

    def skin(u, v):
        o, z = side(0, .455 + .345 * v)
        return outline(-9 + 18 * u, o + .0038, z)
    ward_cross(skin, X, .172, .169)
    a, b = V((-.1085, .012, .0180)), V((.116, .020, .0290))
    wire([[X @ a, X @ b]], "chrome", .0023, 1)
    lathe([(0, -.0082), (.0056, -.0066), (.0088, 0), (.0056, .0066), (0, .0082)], "brass", X @ frm(a, b), 16, .0004, lo=6)


def build():
    bodice()
    straps()
    caps()
    hips()
    skirt()
    ampoules()
    sash()
    dish()
