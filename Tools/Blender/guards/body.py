"""The guards' common body: a service robot of a lobby that has rebuilt
itself. A split service shell daubed with tar over a frame of drives, one leg's shell broken, a head with one camera left,
bandaged joints, a cracked screen, the badge and the note of its old job, a torn curtain for a skirt, keys on a ring.
Modelled in the stance of the concept: that stance is the skeleton's rest pose (guards/rig.py)."""
from math import cos, pi, sin
import math

import numpy as np

from .kit import (AX, AY, M, N, R, V, at, bind, bind_between, bind_by, bolts, borrow, box, frm, group, hand, hose, lathe, limb, motor, pipe,
                  piston, put, strap, surf, wire, wrap)

# ------------------------------------------------------------------ joints and frames
HIP = {-1: V((-.115, .0, .93)), 1: V((.115, .0, .93))}
KNEE = {-1: V((-.165, -.135, .52)), 1: V((.175, -.05, .515))}
ANKLE = {-1: V((-.185, -.075, .108)), 1: V((.215, .10, .108))}
FOOT_YAW = {-1: -.22, 1: .38}
C = at(0, -.02, 1.215, rx=.42, ry=-.07)                                     # the chest, leaning forward
TC = C @ at(0, -.005, 1.22, rx=.10).inverted()                              # upright space -> the chest's
NECK = C @ V((0, -.005, .31))
HEAD = V((-.02, -.335, 1.60))
H = M.Translation(HEAD) @ M.Rotation(-.26, 4, "Z") @ M.Rotation(.10, 4, "X") @ M.Rotation(.07, 4, "Y")    # the head: chin down, turned aside
SHOULDER = {-1: TC @ V((-.235, -.02, 1.462)), 1: TC @ V((.235, -.02, 1.462))}
ELBOW = {-1: V((-.345, -.055, 1.135)), 1: V((.385, -.07, 1.135))}
WRIST = {-1: V((-.325, -.235, .905)), 1: V((.418, -.285, 1.165))}
PALM = {-1: frm((-.325, -.242, .897), (-.315, -.285, .80), (.85, .35, 0)), 1: frm((.412, -.300, 1.168), (.405, -.42, 1.185), (.9, -.25, 0))}
STAFF0, STAFF1 = V((.47, -.47, .075)), V((.415, -.36, 1.90))                # the staff in the left hand
SIDE = {-1: "R", 1: "L"}                                                    # it looks along -y: its right is -x

# ------------------------------------------------------------------ outlines: (z, half width, half depth, cx, cy)
TH = [(0, .066, .078, 0, .0), (.08, .078, .09, 0, -.004), (.22, .072, .08, 0, -.006), (.34, .056, .062, 0, -.002), (.42, .05, .055, 0, 0)]
SH = [(0, .047, .052, 0, 0), (.08, .055, .066, 0, .012), (.18, .052, .062, 0, .012), (.30, .037, .042, 0, .002), (.40, .032, .036, 0, 0)]
UA = [(0, .05, .054, 0, 0), (.06, .056, .06, 0, 0), (.18, .046, .05, 0, 0), (.27, .038, .04, 0, 0)]
FA = [(0, .04, .043, 0, 0), (.05, .048, .05, 0, 0), (.14, .041, .042, 0, 0), (.24, .03, .029, 0, 0)]
CH = [(0, .095, .072, 0, 0), (.08, .138, .10, 0, -.004), (.2, .178, .122, 0, -.008), (.27, .172, .112, 0, -.002), (.33, .12, .08, 0, .004)]
SK = [(0, .050, .060, 0, .002), (.035, .064, .082, 0, -.002), (.08, .0745, .094, 0, -.003), (.13, .078, .097, 0, -.001), (.175, .071, .088, 0, .004),
      (.205, .052, .064, 0, .008), (.222, .020, .026, 0, .010)]
EY, EZ = 26, .127                                                           # its eyes on the skull: degrees aside, height


def collar(r, a):
    """The four rings a collar is laid on (r 0..3 from the neck to the shoulders), at the angle a."""
    w = (.105, .142, .178, .207)[r]
    d = (.095, .125, .15, .168)[r]
    z = (1.565, 1.538, 1.502, 1.458)[r]
    return TC @ V((w * sin(a), -.022 - d * cos(a) + .018 * (r < 2), z - .035 * cos(a) * (.4 + .25 * r) + .012 * sin(a) ** 2 + .006 * sin(5 * a)))


def on_chest(deg, z, o=.004):
    return C @ M.Translation(limb(CH, deg, deg, 0, 1, off=o)(0, z)) @ M.Rotation(math.radians(deg) * .9, 4, "Z") @ at(0, 0, 0, rx=-.16)


def on_head(deg, z, o=0):
    """A place on the skull: its z looks out, its -y is up."""
    def f(a, q):
        return V(limb(SK, a, a, 0, 1, 2.25, o)(0, q))
    p = f(deg, z)
    n = (f(deg + 1, z) - f(deg - 1, z)).cross(f(deg, z + .002) - f(deg, z - .002)).normalized()
    n = n if n.dot(p - V((0, 0, .1))) > 0 else -n
    return H @ M.Translation(p) @ frm((0, 0, 0), n, (0, 0, 1))


def head_bolts(spots, o, m, r, h):
    """Bolts on the skull: (degrees, height) each."""
    X = H.inverted()
    bolts([((X @ on_head(a, z, o)).translation, (X @ on_head(a, z)).to_3x3().to_4x4()) for a, z in spots], m, H, r, h)


def skirt_weights(pts):
    """What hangs from the belt: held at the belt, carried by the thigh of its side lower down."""
    down = np.clip((1.0 - pts[:, 2]) / .42, 0, 1) * .62
    left = np.clip(pts[:, 0] / .16 * .5 + .5, 0, 1)
    return {"hips": 1 - down, "thigh.L": down * left, "thigh.R": down * (1 - left)}


# ------------------------------------------------------------------ the parts

def _frame(X, L, r):
    for x in (-1, 1):
        pipe(X @ V((x * r, 0, .03)), X @ V((x * r, 0, L - .03)), .0085, "frame")
    for z in (.25, .5, .75):
        box((r * 2.4, .022, .016), "frame", X @ at(0, 0, L * z), .003)


def leg(sx, broken):
    hip, knee, ankle, s = HIP[sx], KNEE[sx], ANKLE[sx], SIDE[sx]
    X, S = frm(hip, knee), frm(knee, ankle)
    L, LS = (knee - hip).length, (ankle - knee).length

    def e(u, v):
        return N.noise(V((u * 5, v * 7, sx * 3)))
    bind("thigh." + s)
    motor(M.Translation(hip) @ AX, .068, .085)
    _frame(X, L, .026)
    surf(limb(TH, -72, 68, .045, .385), 26, 22, .0045, "shell", X, lambda u, v: not (broken and v > .62 + .22 * e(u, v) and u > .42) and not (v > .9 and (u < .12 or u > .88)), .0022)
    surf(limb(TH, 84, 160, .06, .36, off=-.002), 14, 18, .0045, "tar", X, None, .002)
    surf(limb(TH, -160, -86, .06, .36, off=-.002), 14, 18, .0045, "tar", X, None, .002)
    for a in (-52, 50):
        bolts([(V(limb(TH, a, a, 0, 1, off=.001)(0, z)), M.Rotation(math.radians(a), 4, "Z") @ AY) for z in (.09, .33)], "steel", X, .0055)
    bind("shin." + s)
    motor(M.Translation(knee) @ AX, .05, .098)
    _frame(S, LS, .02)
    surf(limb(SH, -62, 62, .055, .36), 22, 22, .004, "shell", S, lambda u, v: not (v > .93 and abs(u - .5) < .16) and not (not broken and v < .25 + .2 * e(u, v) and u < .35), .002)
    surf(limb(SH, 95, 265, .07, .25, off=.001), 18, 14, .004, "tar", S, None, .002)
    surf(limb([(0, .03, .02, 0, -.052), (.05, .052, .026, 0, -.05), (.1, .03, .018, 0, -.05)], -80, 80, .0, .1, 2.4), 14, 10, .005, "steel", S @ at(0, 0, -.05), None, .0015)   # the knee cop: a bent pan
    wrap(S, [(z, w + .006, d + .006, cx, cy) for z, w, d, cx, cy in SH], .29, .385, 5, .03, seed=int(5 + sx))
    p, q = X @ V((sx * .034, .066, .26)), S @ V((sx * .03, .062, .15))
    bind_between("thigh." + s, "shin." + s, p, q)
    piston(p, q, .0105)
    wire([[X @ V((-sx * .045, .02 + .01 * k, .30)), X @ V((-sx * .075, .045 + .012 * k, .40)), S @ V((-sx * .07, .05 + .012 * k, .05)), S @ V((-sx * .045, .03, .17))] for k in range(3)], "cable", .0042)
    F = M.Translation((ankle.x, ankle.y, 0)) @ M.Rotation(FOOT_YAW[sx], 4, "Z") @ M.Diagonal((1.22, 1.22, 1.12, 1))
    p, q = S @ V((0, .038, LS * .62)), F @ V((0, .075, .05))
    bind_between("shin." + s, "foot." + s, p, q)
    piston(p, q, .009)
    bind("foot." + s)
    motor(M.Translation(ankle) @ AX, .034, .07)
    box((.085, .13, .02), "frame", F @ at(0, -.015, .035), .005)
    box((.075, .05, .03), "frame", F @ at(0, .075, .028), .006)
    lathe([(0, -.044), (.012, -.044), (.012, .044), (0, .044)], "steel", F @ at(0, -.082, .034) @ AX, 14)
    box((.09, .135, .016), "rubber", F @ at(0, -.015, .012), .004)
    box((.08, .055, .016), "rubber", F @ at(0, .075, .01), .004)
    surf(lambda u, v: ((u - .5) * .088 * (1 - .15 * v), -.02 - .15 * v, .095 * (1 - v) ** 1.5 + .042 + .006 * cos((u - .5) * pi) - .012 * (2 * u - 1) ** 2), 10, 14, .0035, "sheet", F,
         lambda u, v: not (u > .7 and v > .75), .002)
    bind("toe." + s)
    box((.082, .085, .018), "frame", F @ at(0, -.128, .03, rx=-.08), .005)
    box((.088, .09, .014), "rubber", F @ at(0, -.13, .011), .004)


def trunk():
    bind("hips")
    box((.15, .10, .085), "frame", at(0, .01, .95), .012)
    box((.20, .05, .04), "frame", at(0, 0, .93), .008)
    surf(limb([(0, .10, .075, 0, 0), (.05, .13, .095, 0, 0), (.12, .125, .09, 0, 0)], -155, 155, .0, .12), 36, 12, .004, "tar", at(0, .01, .91), None, .002)
    # the spine, the belly's drives, hoses: from the hips up to the chest
    bind_between("hips", "chest", (0, 0, .99), (0, 0, 1.25))

    def sp(z):
        t = (z - .98) / .27
        return V((.004 * sin(t * 3), .05 + .02 * sin(t * pi) - .035 * t, z))
    for i in range(8):
        z = 1.0 + .034 * i
        X = frm(sp(z), sp(z + .02))
        lathe([(0, 0), (.034, 0), (.038, .005), (.038, .02), (.034, .025), (0, .025)], "frame", X, 20)
        box((.09, .016, .012), "steel", X @ at(0, .03, .012), .003)
        lathe([(0, .024), (.024, .024), (.024, .036), (0, .036)], "rubber", X, 16)
    piston((-.075, .0, .985), (-.095, .0, 1.24), .015)
    piston((.075, .0, .985), (.095, .0, 1.24), .015)
    hose([(-.03, -.05, .985), (-.05, -.075, 1.07), (-.02, -.08, 1.16), (-.045, -.06, 1.26)], .0135)
    hose([(.035, -.045, .985), (.02, -.085, 1.06), (.055, -.085, 1.15), (.03, -.055, 1.26)], .011)
    wire([[(.06 * sin(k), -.03, .985), (.05 * sin(k * 2) + .03, -.07 - .004 * k, 1.07), (.06 * cos(k * 1.7), -.075, 1.17), (.05 * sin(k + 1), -.05, 1.27)] for k in range(7)], "cable", .0036)
    wire([[(-.02, -.04, .985), (-.075, -.075, 1.06), (-.05, -.09, 1.18), (.0, -.05, 1.27)]], "red", .0036)


def chest():
    bind("chest")
    for i in range(6):
        surf(limb([(z, w - .014, d - .012, x, y) for z, w, d, x, y in CH], -168, 168, .03 + .045 * i, .043 + .045 * i), 40, 2, .006, "frame", C, bevel=.001, lo=.8)
    box((.03, .012, .29), "frame", C @ at(0, -.085, .16), .003)
    box((.12, .09, .2), "frame", C @ at(0, .0, .16), .01)
    box((.075, .03, .09), "rubber", C @ at(.05, -.062, .10), .006)
    box((.06, .004, .05), "paper", C @ at(.052, -.0785, .105), .001, lo=False)

    def e(u, v, s):
        return N.noise(V((u * 4 + s, v * 5, s))) + .5 * N.noise(V((u * 11, v * 13, s)))
    # the service shell, one side broken out
    surf(limb(CH, -96, -3, .0, .305), 34, 30, .005, "shell", C, lambda u, v: not (v < .10 and u > .8) and not .47 < v < .485, .0028, lo=1.3)
    surf(limb(CH, 3, 96, .0, .305), 34, 30, .005, "shell", C, lambda u, v: v > .42 + .30 * e(u, v, 2.0) - .16 * (u > .7), .0028, lo=1.5)
    surf(limb(CH, 104, 256, .02, .30), 34, 26, .005, "tar", C, None, .0025)
    wire([[C @ V((.02 + .02 * k, -.06, .02)), C @ V((.05 + .018 * k, -.098, .05)), C @ V((.035 + .022 * k, -.10, .10)), C @ V((.07 + .012 * k, -.075, .15))] for k in range(5)], "cable", .004)
    wire([[C @ V((.05, -.06, .03)), C @ V((.10, -.10, .05)), C @ V((.09, -.105, .11)), C @ V((.12, -.07, .15))]], "cableg", .0045)
    bolts([(V(limb(CH, a, a, 0, 1, off=.001)(0, z)), M.Rotation(math.radians(a), 4, "Z") @ AY) for a, z in ((-14, .05), (-14, .26), (-80, .07), (-82, .25), (14, .26), (80, .25), (14, .19))], "steel", C, .006)
    # the screen of its counter, cracked
    Z = on_chest(-34, .185, .006)
    box((.112, .02, .074), "frame", Z, .007, 3)
    box((.096, .006, .058), "screen", Z @ at(0, -.0095, 0), .002, lo=False)
    hit = V((.018, -.0132, .008))
    rays = [(2 * pi * i / 9 + R.uniform(-.25, .25), R.uniform(.03, .075)) for i in range(9)]
    wire([[Z @ (hit + V((r * .25 * cos(a), 0, r * .25 * sin(a)))), Z @ (hit + V((r * .6 * cos(a + .12), 0, r * .6 * sin(a + .12)))),
           Z @ V((max(-.047, min(.047, hit.x + r * cos(a))), -.0132, max(-.028, min(.028, hit.z + r * sin(a)))))] for a, r in rays], "crack", .0006)
    # the round "information" badge and a paper with its old duties
    Z = on_chest(-60, .10, .002)
    lathe([(0, 0), (.026, 0), (.026, .0012), (0, .0012)], "blue", Z @ AY, 40, lo=12)
    lathe([(0, .0012), (.0048, .0012), (.0048, .002), (0, .002)], "white", Z @ at(0, 0, .0125) @ AY, 20, lo=False)
    box((.0085, .0012, .021), "white", Z @ at(0, -.0018, -.006), .0003, lo=False)
    Z = C @ M.Translation(limb(CH, -30, -30, 0, 1, off=.004)(0, .09)) @ M.Rotation(math.radians(-38), 4, "Z") @ at(0, 0, 0, rx=-.18, ry=.12)
    box((.082, .003, .05), "paper", Z, .001)
    box((.082, .0036, .012), "red", Z @ at(0, 0, .019), .001, lo=False)
    for w, z in ((.05, .004), (.062, -.006), (.03, -.016)):
        box((w, .0036, .0035), "keyd", Z @ at(-.036 + w / 2, 0, z), .0005, lo=False)
    battery()


def battery():
    """The pack on its back: a backup battery out of a server cupboard, strapped on; the window shows the charge (the bar in
    it is the game's own part, BatteryGauge)."""
    B = BATTERY
    box((.165, .055, .215), "sheet", B, .008, 3)
    box((.175, .063, .018), "steel", B @ at(0, 0, .072), .003)
    box((.175, .063, .018), "steel", B @ at(0, 0, -.080), .003)
    box((.050, .010, .118), "frame", B @ at(.040, .0285, -.004), .003)
    box((.034, .006, .102), "glass", B @ at(.040, .0315, -.004), .001, lo=False)
    for x in (-.055, -.020):
        lathe([(0, -.004), (.011, -.004), (.011, .008), (.007, .010), (.007, .016), (0, .016)], "gold", B @ at(x, 0, .1115), 14)
    wire([[B @ V((-.055, 0, .125)), B @ V((-.060, -.010, .165)), B @ V((-.050, -.045, .175)), B @ V((-.035, -.075, .150))]], "red", .005)
    wire([[B @ V((-.020, 0, .125)), B @ V((-.015, -.010, .160)), B @ V((-.010, -.045, .170)), B @ V((-.005, -.075, .150))]], "cable", .005)
    bolts([(V((x, .029, z)), AY) for x in (-.070, .070) for z in (-.095, .095)], "steel", B, .005)
    box((.050, .002, .034), "paper", B @ at(-.040, .0280, .020), .0004, lo=False)
    box((.044, .0026, .007), "red", B @ at(-.040, .0280, .029), .0003, lo=False)


BATTERY = C @ at(0, .158, .150, rx=.02)


def battery_bar():
    """The bar in the battery's window: its middle, half width, half height and the way it looks out, in the model's space."""
    X = BATTERY @ at(.040, .0355, -.004)
    return X, .0125, .046


def neck():
    bind_between("chest", "head", NECK, HEAD)
    pipe(NECK, HEAD, .026, "frame")
    for i in range(6):
        lathe([(.026, 0), (.034, .003), (.034, .011), (.026, .014)], "rubber", frm(NECK, HEAD) @ at(0, 0, .02 + .022 * i), 20)
    for x in (-1, 1):
        piston(C @ V((x * .06, -.02, .29)), HEAD + V((x * .035, .0, -.015)), .009)
    wire([[C @ V((.05 * cos(k * .8), .02 + .03 * sin(k * .8), .29)), NECK.lerp(HEAD, .4) + V((.062 * cos(k * .8), .045, .02)), NECK.lerp(HEAD, .8) + V((.045 * cos(k * .8), .055, .02)),
           HEAD + V((.02 * cos(k), .05, .03))] for k in range(8)], "cable", .004)


def head():
    bind("head", 2.4, 1.7)
    box((.10, .12, .13), "frame", H @ at(0, .012, .095), .02)
    lathe([(0, -.02), (.05, -.02), (.056, .0), (.05, .03), (0, .03)], "frame", H, 28)

    def face(u, v):             # the factory face: one moulded shell, two camera holes; the left brow is knocked out
        a, z = -84 + 168 * u, .066 + .112 * v
        if any((math.radians(a - c) * .088) ** 2 + (z - EZ) ** 2 < .0245 ** 2 for c in (-EY, EY)):
            return False
        return not (a > 8 and z > .150 + .10 * N.noise(V((a * .05, z * 30, 2))) - .0011 * (a - 8))
    surf(limb(SK, -84, 84, .066, .178, 2.25), 120, 80, .0035, "face", H, face, .0014, .0007, lo=1.6)
    jaw = surf(limb(SK, -84, 84, .004, .063, 2.25, -.001), 120, 44, .0035, "face", H, lambda u, v: not (.385 < u < .615 and .36 < v < .70 and int(v * 44) % 4 < 2), .0014, .0007, lo=False)
    borrow(jaw, surf(limb(SK, -84, 84, .004, .063, 2.25, -.001), 60, 12, .0035, "face", H, None, .0014, 0, lo=1.6))     # (its speaker's slots are baked)
    surf(limb(SK, -60, 60, .012, .056, 2.25, -.008), 24, 6, .002, "rubber", H, lo=.4)
    surf(limb(SK, -180, 12, .181, .2215, 2.25), 60, 14, .0035, "tar", H, None, .0014, .0007, lo=2.2)
    surf(limb(SK, 12, 180, .181, .2215, 2.25), 60, 14, .0035, "tar", H, lambda u, v: not u + v * .35 < .27 + .03 * N.noise(V((v * 5, 1, 1))), .0014, .0007, lo=1.5)
    surf(limb(SK, 88, 272, .004, .178, 2.25), 50, 34, .0035, "tar", H, None, .0016, .0007, lo=.7)
    head_bolts(((-76, .084), (76, .084), (-76, .166), (-60, .02), (60, .02)), .001, "steel", .0042, .003)
    # the eye that works: a camera in its ring (the lens is the game's own part); the other is a hole
    E = on_head(-EY, EZ)
    lathe([(0, -.004), (.0235, -.003), (.0235, -.002), (.0275, -.002), (.0275, .003), (.0255, .006), (.0225, .006), (.0205, -.002), (0, -.003)], "frame", E, 48, lo=14)
    lathe([(.0205, -.001), (.0195, .004), (.0165, .0045), (.0155, -.001)], "steel", E, 36, lo=False)
    E = on_head(EY, EZ)
    lathe([(0, -.036), (.0235, -.034), (.0235, -.006), (.0205, -.005), (.0195, -.026), (0, -.028)], "frame", E, 40, lo=12)
    lathe([(0, -.027), (.011, -.027), (.011, -.019), (0, -.019)], "rubber", E, 20)
    # a patch wired over the split cheek, tape across the jaw's seam, a line of black paint from the good eye down
    surf(lambda u, v: limb(SK, 42 + 38 * u, 42 + 38 * u, 0, 1, 2.25, .004)(0, .052 + .046 * v + .010 * u), 26, 16, .002, "steel", H, lambda u, v: not u + v < .22, .002, .0006, lo=False)
    for a, z in ((46, .066), (56, .069), (66, .072)):
        wire([[on_head(a, z - .017, .002).translation, on_head(a + 1, z - .008, .010).translation, on_head(a, z + .004, .002).translation]], "steel", .0011)

    def tape(u, v):
        a = -66 + 9 * u + 3 * v
        return limb(SK, a, a, 0, 1, 2.25, .0025 + .0006 * sin(v * 20))(0, .040 + .052 * v)
    surf(tape, 6, 14, .0008, "gauze", H, None, .0012, 0, lo=False)

    def paint(u, v):
        a = -EY + (u - .5) * (4.6 - 2.2 * v) - 5 * v * v
        return limb(SK, a, a, 0, 1, 2.25, .0008)(0, .100 - .052 * v)
    surf(paint, 6, 30, .0006, "tar", H, lambda u, v: v < .93 - .25 * abs(u - .5), .0004, 0, lo=False)


def lens():
    """The eye that sees: the lens over its camera, the part the game lights in the colour of the guard's state."""
    return on_head(-EY, EZ), [(.0205, -.001), (.0165, .0022), (.010, .0046), (0, .0062)]


def arm(side):
    sh, el, wr, s = SHOULDER[side], ELBOW[side], WRIST[side], SIDE[side]
    X, F = frm(sh, el), frm(el, wr)
    broken = side < 0
    bind("chest")
    pipe(C @ V((side * .12, 0, .245)), sh, .028, "frame")
    bind("upper_arm." + s)
    motor(M.Translation(sh) @ AX, .058, .08)
    _frame(X, (el - sh).length, .019)
    surf(limb(UA, -150, 40 if side < 0 else 30, .05, .235), 26, 16, .004, "shell", X, lambda u, v: not (broken and v > .6 and u < .4), .002)
    surf(limb(UA, 52, 196, .06, .22, off=-.002), 18, 14, .004, "tar", X, None, .002)
    if side > 0:
        surf(limb(UA, -140, 150, -.03, .05, off=.004), 30, 8, .004, "shell", X, lambda u, v: not (u < .3 and v > .5), .003)
    else:
        wrap(X, UA, .205, .25, 2.5, .028, seed=8)
    strap(X, UA, .125, .026, "leather", .008, .25)
    bind("forearm." + s)
    motor(M.Translation(el) @ AX, .038, .082)
    _frame(F, (wr - el).length, .015)
    surf(limb(FA, -120, 60, .045, .215), 24, 16, .004, "shell", F, None, .002)
    surf(limb(FA, 75, 225, .05, .2, off=-.001), 18, 12, .004, "tar", F, None, .002)
    motor(M.Translation(wr) @ frm((0, 0, 0), F.to_3x3() @ V((0, 0, 1))), .027, .03)
    wrap(F, FA, *((.06, .215, 7) if side < 0 else (.05, .19, 6)), .032, seed=3 if side < 0 else 5)
    p, q = X @ V((0, .044, .10)), F @ V((0, .036, .07))
    bind_between("upper_arm." + s, "forearm." + s, p, q)
    piston(p, q, .0085)
    wire([[X @ V((side * -.03, .02 + .008 * k, .18)), X @ V((side * -.055, .03 + .01 * k, .25)), F @ V((side * -.05, .03 + .01 * k, .05)), F @ V((side * -.03, .015, .12))] for k in range(3)], "cable", .0036)
    hand(PALM[side], .36 if side < 0 else 1.12, ("hand." + s, "fingers." + s), side=side)


def rag(a0, a1, length, seed, off=0, flare=.05, folds=5, tear=.12):
    """A torn curtain hanging from the belt in folds."""
    def f(u, v):
        a = math.radians(a0 + (a1 - a0) * u)
        k = (.012 + .020 * v) * sin(u * folds * 2 * pi + seed + N.noise(V((u * 3, v * 2, seed))) * 2)
        w, d = .146 + flare * v + k + off, .116 + flare * v * 1.1 + k + off
        return (w * sin(a) + .01 * N.noise(V((u * 4, v * 4, seed + 3))), .01 - d * cos(a), 1.012 - length * v)

    def whole(u, v):
        torn = .5 + .9 * abs(N.noise(V((u * 14, seed, 0)))) + .5 * abs(N.noise(V((u * 40, seed, 1))))
        return v < 1 - tear * torn and N.noise(V((u * 9, v * 7, seed + 5))) < .52
    surf(f, int(abs(a1 - a0) * .7) + 10, 34, .002, "cloth", None, whole, .003, 0, lo=1.2)


def belt():
    bind("hips")
    K = at(0, .01, .995)
    waist = [(0, .142, .112, 0, .0), (.05, .146, .115, 0, .0)]
    strap(K, waist, .022, .044, "leather", .003, .03)
    strap(K, waist, .050, .018, "leather", .008, -.05)
    box((.05, .012, .052), "steel", K @ at(.03, -.124, .024, rz=.1), .006)
    box((.03, .015, .032), "frame", K @ at(.03, -.126, .024, rz=.1), .003)
    # the building's keys on a ring
    A = at(-.155, -.128, .95, ry=.12, rz=-.55)
    wire([[A @ V((.021 * cos(a), 0, .021 * sin(a))) for a in [2 * pi * i / 20 for i in range(21)]]], "steel", .0022)
    wire([[A @ V((0, 0, .021)), A @ V((.002, .012, .05)), A @ V((0, .02, .075))]], "leather", .0025)
    for i, (turn, m) in enumerate(((-.42, "steel"), (-.12, "rusty"), (.16, "steel"), (.45, "steel"))):
        K = A @ M.Rotation(turn, 4, "Y") @ at(0, -.003 * i, -.021)
        lathe([(.004, -.001), (.0105, -.001), (.0105, .001), (.004, .001)], m, K @ at(0, 0, -.008) @ AY, 20, .0003, lo=6)
        box((.0090, .0018, .034), m, K @ at(.001, 0, -.035), .0004)
    bind_by(skirt_weights)
    rag(100, 262, .40, 1, 0, .07, 6)
    rag(-32, 20, .47, 4, .002, .055, 2, .2)


def build():
    group("Body")
    R.seed(7)
    leg(-1, False)
    leg(1, True)
    trunk()
    chest()
    neck()
    head()
    arm(-1)
    arm(1)
    belt()
