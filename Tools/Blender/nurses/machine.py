"""The machine every nurse is under her dress, group "Machine": a ward android out of a factory of hospital equipment. An
enamelled head with no face — one camera in a dark glass —, a rubber bellows for a waist, two graphite legs clamped into the
crown of a sprung fork, one wheel with its motor in the hub, a steel-cased syringe and a mallet.

EYE, GRIP and WHEEL_R are the game's too (NurseBuilder: EyeAt, PalmAt, WheelRadius): change them there and here together. Roles, the names of the parts in the
game: `Accent` (all that stands still), `AccentArm*` / `AccentTool*` (`Upper`, `Fore`), `AccentHammerBelt`, `AccentWheel0`."""
import math
from math import cos, pi, sin

import numpy as np
from mathutils.geometry import convex_hull_2d, intersect_line_line_2d

from guards import kit
from guards.kit import (AX, AY, M, N, V, at, bind, bolts, borrow, box, frm, group, hose, lathe, limb, motor, pipe, piston, surf, wire, wrap)

from .stuff import NECKED, WAISTED, bandage, between, bump, by_height, plate, ring_skin, solid, spring, to, turned

R = math.radians

# ------------------------------------------------------------------ the joints (her own left is +x, she looks along -y)
SHOULDER = {1: V((.20, 0, 1.40)), -1: V((-.20, 0, 1.40))}
ELBOW = {1: V((.235, .01, 1.12)), -1: V((-.25, -.02, 1.13))}
GRIP = {1: V((.24, -.04, .84)), -1: V((-.24, -.27, 1.25))}          # what the left holds, what the right does
EYE = V((0, -.11, 1.62))
WHEEL_R, WHEEL_W = .14, .104
AXLE = V((0, 0, WHEEL_R))
GREAVE = .0048                                                      # how far the white shin plate stands off the shin
HAMMER_UP = R(38)                                                   # the drawn mallet's handle above the horizontal
SYRINGE = M.Translation(GRIP[-1]) @ M.Rotation(R(-8), 4, "Y")       # needle up along z, leaning out

WAIST = V((.010, -.016, 1.10))                                      # drawn in and forward, over the cocked hip
PELVIS = M.Translation(WAIST) @ M.Rotation(R(9), 4, "Y") @ M.Rotation(R(5.5), 4, "X") @ M.Translation(-WAIST)   # her right hip up, her back arched
HEAD = M.Translation(EYE) @ M.Rotation(R(-6), 4, "Y") @ M.Rotation(R(3), 4, "X") @ M.Translation(-EYE)        # cocked, chin down

HIP = {s: PELVIS @ V((s * .083, .008, .935)) for s in (1, -1)}
SIDE = {1: "L", -1: "R"}
KNEE = {1: V((.052, -.034, .55)), -1: V((-.055, -.082, .580))}
ANKLE = {s: V((s * .040, .004, .318)) for s in (1, -1)}

FIST = (.80, .80, .82)                                              # the hands' size against the shapes in `fist`


def _palms():
    """The palms' frames, at the wrists: the fingers along z, closing towards -y. The left's from the mallet's handle it holds, the
    right's from the syringe."""
    e2 = V((0, -cos(HAMMER_UP), sin(HAMMER_UP)))                    # along what the left holds
    e1 = V((1, 0, 0))
    e3 = e2.cross(e1)                                               # up and back out of the fist
    k = SYRINGE.to_3x3() @ V((0, 0, 1))
    fwd = (V((0, -1, 0)) - k * V((0, -1, 0)).dot(k)).normalized()
    inn = fwd.cross(k)
    inn = inn if inn.x > 0 else -inn
    o = GRIP[-1] - inn * .036 - fwd * .072
    return {1: frm(GRIP[1] + e1 * .025 + e3 * .083, GRIP[1] + e1 * .025, (-1, 0, 0)), -1: frm(o, o + fwd, inn)}


PALM = _palms()
WRIST = {s: PALM[s].translation.copy() for s in (1, -1)}

# ------------------------------------------------------------------ outlines: (z, half width, half depth, cx, cy)
SKULL = [(1.512, .024, .034, 0, -.040), (1.522, .041, .056, 0, -.033), (1.540, .056, .075, 0, -.024), (1.565, .070, .090, 0, -.014),
         (1.595, .082, .102, 0, -.005), (1.625, .090, .110, 0, .001), (1.66, .0955, .116, 0, .006), (1.692, .0955, .116, 0, .010),
         (1.722, .088, .108, 0, .012), (1.745, .070, .087, 0, .012), (1.758, .046, .058, 0, .011), (1.765, .014, .018, 0, .010)]
CHEST = [(1.172, .066, .054, .010, -.014), (1.20, .078, .065, .008, -.018), (1.24, .101, .085, .005, -.023), (1.275, .121, .103, .002, -.026),
         (1.305, .134, .113, 0, -.026), (1.335, .141, .112, 0, -.022), (1.362, .146, .102, 0, -.013), (1.386, .146, .088, 0, -.005),
         (1.406, .137, .078, 0, 0), (1.426, .115, .068, 0, .002), (1.445, .086, .060, 0, .004), (1.462, .058, .052, 0, .005)]
THIGH = [(0, .070, .084, 0, .004), (.06, .080, .098, 0, .002), (.14, .076, .092, 0, -.002), (.25, .060, .071, 0, -.004), (.34, .047, .054, 0, -.002), (.40, .043, .048, 0, 0)]
SHIN = [(0, .040, .045, 0, 0), (.05, .045, .055, 0, .010), (.10, .045, .058, 0, .015), (.16, .036, .046, 0, .009), (.22, .029, .033, 0, .002), (.25, .028, .031, 0, 0)]
UPPER = [(0, .040, .043, 0, 0), (.05, .046, .049, 0, 0), (.14, .039, .042, 0, 0), (.24, .030, .032, 0, 0), (.28, .029, .031, 0, 0)]
FORE = [(0, .030, .032, 0, 0), (.04, .038, .040, 0, 0), (.11, .033, .035, 0, 0), (.18, .023, .025, 0, 0), (.24, .021, .023, 0, 0)]


def tagged(name, f, *a):
    """What f builds, by a name: a dress that covers it leaves it out of its model (the maps are the same for all)."""
    n = len(kit.PARTS)
    f(*a)
    for p in kit.PARTS[n:]:
        p.tag = name


def on(T, a, z, off=0.0, n=2.3, X=None):
    """A place on a limb's skin: its -y looks out, its z runs up the limb."""
    p = V(limb(T, a, a, 0, 1, n, off)(0, z))
    q = V(limb(T, a, a, 0, 1, n, off)(0, z + .004)) - p
    side = V(limb(T, a + 1, a + 1, 0, 1, n, off)(0, z)) - p
    out = side.cross(q).normalized()
    F = M.Translation(p) @ frm((0, 0, 0), q, out)
    return X @ F if X is not None else F


def skin_bolts(T, spots, m="steel", X=M(), r=.0045, h=.004, off=.001, n=2.3):
    """Screws on a limb's skin: (degrees, height) each."""
    bolts([(F.translation, F.to_3x3().to_4x4() @ AY) for F in (on(T, a, z, off, n) for a, z in spots)], m, X, r, h)


# ------------------------------------------------------------------ the head

CAMERA = HEAD @ M.Translation((0, -.1115, 1.62)) @ AY @ M.Scale(1.16, 4)   # the camera's frame: it looks along z
GLASS_W, GLASS_H, GLASS_Z = .060, .075, 1.624                       # the dark glass: half sizes, middle


def _relief(a, z):
    """The ghost of a face in the pressed sheet: brow, hollows where eyes would be, cheeks."""
    s = abs(a)
    return (.0045 * bump(z - 1.702, .016) * bump(s - 16, 26) - .0060 * bump(z - 1.655, .022) * bump(s - 50, 17)
            + .0050 * bump(z - 1.598, .024) * bump(s - 50, 20) - .0035 * bump(z - 1.562, .016) * bump(s - 50, 22))


def _face(t, v):
    """The mask, laid from the glass's rim (v = 0) out to its own edge (v = 1), t round it."""
    dx, dz = sin(t), cos(t)
    ia, iz = math.degrees(GLASS_W * dx / .103), GLASS_Z + GLASS_H * dz
    k = 1 / (abs(dx) ** 5 + abs(dz) ** 5) ** .2                     # the outer edge: a rounded rectangle round the head
    oa, oz = 93 * dx * k, 1.638 + (.092 if dz > 0 else .096) * dz * k
    e = v ** .9
    a, z = ia + (oa - ia) * e, iz + (oz - iz) * e
    return limb(SKULL, a, a, 0, 1, 2.25, _relief(a, z) + .0032 * bump(v, .06))(0, z)


def head():
    bind(to("Accent", "head"), 1.9, 1.7)
    # inside: a dark core with ribs, seen through the broken temple and along the seams
    plate(limb(SKULL, 0, 360, 1.53, 1.745, 2.25, -.013), 26, 16, .003, "frame", HEAD, bevel=0, grid=(13, 5), rim=False)

    def whole(u, v):                                                # the left temple is knocked out
        t = 2 * pi * u
        return .60 + .24 * N.noise(V((t * 5, v * 6, 5))) + 1.0 * abs(t - .98) - v
    plate(lambda u, v: _face(2 * pi * u, v), 176, 40, .0032, "mask", HEAD, whole, bevel=.0008, tris=430, reach=.003, uvf=lambda p: (.1 * math.atan2(p.x, -p.y), p.z))
    # the jaw: a piece of its own, a small grille for the voice screwed into it
    bind(to("Accent", "head"), 1.9, 3)
    plate(ring_skin(SKULL, -92, 92, 1.5135, lambda a: 1.5395 + .004 * cos(R(a * 1.9)), 2.25, -.0012), 110, 20, .003, "mask", HEAD, bevel=.0007, grid=(16, 2), reach=.0035)
    surf(ring_skin(SKULL, -18, 18, 1.5180, 1.5335, 2.25, .0008), 24, 6, .0020, "steel", HEAD, None, 0, .0004, lo=False)
    for a in (-13, -6.5, 0, 6.5, 13):
        surf(ring_skin(SKULL, a - 1.7, a + 1.7, 1.5205, 1.5310, 2.25, .0014), 4, 6, .0010, "tar", HEAD, None, 0, 0, lo=False)
    bind(to("Accent", "head"), 1.9, 1.7)
    # the back shell and the crown, a gap of a finger's breadth behind the mask
    plate(ring_skin(SKULL, 98, 262, 1.535, 1.752, 2.25), 60, 40, .0032, "mask", HEAD,
          lambda u, v: (u - .5) ** 2 / .035 + (v - .52) ** 2 / .055 - 1, bevel=.0008, tris=130)
    skin_bolts(SKULL, ((-84, 1.700), (84, 1.578), (-84, 1.578), (-70, 1.526), (70, 1.526), (112, 1.70), (-112, 1.70), (112, 1.565), (-112, 1.565)), X=HEAD, r=.0038, h=.003, n=2.25)
    # the glass, its bezel with screws
    plate(lambda u, v: _glass(-2 * pi * u, 1.03 * (1 - v), -.0050), 44, 10, .002, "glass", HEAD, dn=0, bevel=0, grid=(18, 2), rim=False, uvf=lambda p: (p.x, p.z))
    plate(lambda u, v: _glass(2 * pi * u, .965 + .115 * v, .0017 + .0032 * (1 - (2 * v - 1) ** 2)), 72, 6, .003, "brass", HEAD, dn=0, bevel=0, grid=(22, 2), rim=False, reach=.0035)
    for k in range(8):
        a = 2 * pi * (k + .5) / 8
        p, q = V(_glass(a, 1.02, .0045)), V(_glass(a, 1.02, .0055))
        lathe([(0, -.0015), (.0024, -.0015), (.0020, .0008), (0, .0011)], "steel", HEAD @ frm(p, q), 12, .0002, lo=False)
    hit = (.82, .62)                                                # a crack: where it was struck, its rays
    rays = [(.52, .30), (.35, .60), (.70, .98), (1.18, .99), (1.35, .70), (1.12, .36)]
    wire([[HEAD @ V(_glass(hit[0] + (t - hit[0]) * k, hit[1] + (v - hit[1]) * k, -.0046)) for k in (0, .4, 1)] for t, v in rays], "crack", .00022)
    # the camera: a stepped barrel of focus rings with a hood
    E = CAMERA
    lathe([(0, -.030), (.0265, -.030), (.0265, -.010), (.0365, -.010), (.0365, -.001), (.0345, .001), (.0345, .005), (.033, .006), (.033, .008), (0, .008)], "frame", E, 48, lo=16)
    lathe([(.0315, .007), (.0322, .008), (.0322, .0115), (.0310, .0125), (.0290, .0125), (.0290, .007)], "brass", E, 48, .0005, lo=14)
    knurl = lathe([(0, .003), (.0290, .003), (.0290, .012), (.0296, .013), (.0296, .0205), (.0285, .022), (.0262, .022), (.0225, .010), (.0225, .004), (0, .004)], "frame", E, 60, .0005, lo=16)
    knurl.reach = .004
    wire([[E @ V((.0297 * cos(a), .0297 * sin(a), z)) for z in (.0135, .020)] for a in [2 * pi * i / 40 for i in range(40)]], "steel", .0007)
    for i in range(4):
        a = pi / 4 + i * pi / 2
        lathe([(0, 0), (.0026, 0), (.0022, .0018), (0, .002)], "steel", E @ at(.0338 * cos(a), .0338 * sin(a), .0045), 10, .0002, lo=False)
    plate(lambda u, v: ((.0150 - .0030 * v) * cos(2 * pi * u), (.0150 - .0030 * v) * sin(2 * pi * u), .0122 + .0022 * sin(pi * v)), 64, 8, .0012, "frame", E,
          dn=0, bevel=0, grid=(26, [0, .3, .7, 1]), rim=False, reach=.0015)    # its iris: a round-backed ring lying on the lens
    # its lid: a hood over the upper half, a little lower at the outer corner
    def lid(u, v):
        t = R(-14 + 196 * u)
        r = .0335 - .0065 * v ** 2
        return (r * cos(t), r * sin(t), .0115 + .0165 * v)
    plate(lid, 44, 12, .0016, "mask", E @ at(0, 0, 0, rz=.10), dn=0, bevel=.0006, grid=(11, 2), back=1, reach=.002)
    for a in (0, pi):
        lathe([(0, 0), (.0040, 0), (.0036, .0022), (0, .0028)], "steel", E @ M.Rotation(a + .02, 4, "Z") @ at(.0330, 0, .0145) @ AX, 12, .0003, lo=False)
    # the ears: a sound port each side, bolted over the seam
    for s in (1, -1):
        F = HEAD @ on(SKULL, s * 97, 1.632, -.004, 2.25) @ AY
        lathe([(0, 0), (.0270, 0), (.0285, .002), (.0285, .008), (.0265, .011), (.0225, .0115), (.0205, .008), (0, .008)], "frame", F, 40, .0006, lo=14)
        lathe([(0, .007), (.0190, .007), (.0205, .010), (.0180, .0122), (.0165, .0085), (0, .0085)], "brass", F, 36, .0004, lo=False)
        bolts([(V((r * cos(a), r * sin(a), .0086)), M()) for r, n in ((.005, 5), (.0105, 10)) for a in [2 * pi * i / n for i in range(n)]], "tar", F, .0017, .0012)
    # what the broken temple shows: leads and a clip
    for k in range(4):
        wire([[HEAD @ V(limb(SKULL, a, a, 0, 1, 2.25, o)(0, z)) for a, z, o in
               ((44 + 5 * k, 1.712 - .004 * k, -.011), (54 + 5 * k, 1.698, -.003 + .002 * k), (66 + 4 * k, 1.676 - .006 * k, -.004), (74 + 3 * k, 1.660 - .004 * k, -.012))]],
             ("cable", "red", "cableg", "cable")[k], .0019, lo=False)
    chignon()


def _glass(t, v, off):
    """The glass over the skull's front: t round it, v from its middle to its rim."""
    a = math.degrees(GLASS_W * v * sin(t) / .103)
    return limb(SKULL, a, a, 0, 1, 2.25, off)(0, GLASS_Z + GLASS_H * v * cos(t))


def chignon():
    """Her hair is her cable: the spare length of the loom coiled at the back of the head, a surgical clamp through it."""
    bind(to("Accent", "head"), 1.0, .9)
    C = HEAD @ at(0, .120, 1.636, rx=-pi / 2 - .12)                 # its z looks back
    for k, (m, r) in enumerate((("cable", .0066), ("rubber", .0072), ("cable", .0060), ("cableg", .0056))):
        turns, pts = 2, []
        for i in range(turns * 10 + 1):
            a = 2 * pi * i / 10 + k * 1.7
            rr = .050 - .0095 * k + .0035 * sin(3 * a + k)
            pts.append(C @ V((rr * cos(a), rr * .92 * sin(a), -.006 + .0085 * k + .006 * i / 10 + .003 * cos(2 * a + k))))
        wire([pts], m, r, 4, tol=.0035)
    lathe([(0, 0), (.020, 0), (.022, .010), (.014, .022), (0, .026)], "rubber", C @ at(0, 0, .018), 20)
    # the loom comes up out of her back into it
    loom = [[V((x, .062, 1.40)), V((x * 1.3, .098, 1.465)), V((x * 1.1, .100, 1.535)), HEAD @ V((x * .9, .112, 1.60))] for x in (-.030, -.012, .006, .024)]
    grey = [V((.036, .060, 1.40)), V((.056, .092, 1.46)), V((.046, .094, 1.53)), HEAD @ V((.030, .110, 1.61))]
    bind(to("Accent", by_height((1.485, "chest"), (1.530, "neck"), (1.575, "head"))), 1.0, .9)
    wire(loom, "cable", .0062)
    wire([grey], "cableg", .0050)
    bind(to("Accent", "chest"), 1.0, .9)
    box((.110, .014, .012), "steel", at(.008, .098, 1.478, rx=.2), .003)
    box((.104, .024, .026), "frame", at(.005, .077, 1.421, rx=-.51), .004)        # the socket its ends are screwed into
    for a, b, c, d in (*loom, grey):
        p, q = (a * (1 - t) ** 3 + b * 3 * t * (1 - t) ** 2 + c * 3 * t * t * (1 - t) + d * t ** 3 for t in (.17, .21))        # on the cable's curve
        lathe([(0, -.006), (.0098, -.006), (.0098, .0035), (.0080, .0065), (0, .0065)], "rubber", frm(p, q), 16, .0005, lo=6)
    bind(to("Accent", "head"), 1.0, .9)
    tagged("clamp", _hairpin, C)


def _hairpin(C):
    """The clamp through the coil: two crossed arms, two finger rings."""
    for s in (1, -1):
        a, b = C @ V((s * .060, -.030, .034)), C @ V((s * -.052, .048, .030))
        pipe(a, b, .0032, "chrome", lo=5)
        c = a + (a - b).normalized() * .012
        wire([[c + (C.to_3x3() @ V((.012 * cos(t), .012 * sin(t), 0))) for t in [2 * pi * i / 16 for i in range(17)]]], "chrome", .0028, tol=.0006)


def neck():
    bind(to("Accent", NECKED), 1, 1)
    a, b = V((0, .006, 1.442)), HEAD @ V((0, .000, 1.535))
    X, L = frm(a, b), (b - a).length
    pr = [(0, 0), (.034, 0)]
    for i in range(6):
        z = L * (.05 + .9 * i / 6)
        pr += [(.0345, z), (.0345, z + L * .05), (.0280, z + L * .085), (.0280, z + L * .115)]
    part = lathe(pr + [(.032, L), (0, L)], "rubber", X, 30, .0006, lo=False)
    kit.sleeve(part, X, [(0, .033, .033, 0, 0), (L, .0315, .0315, 0, 0)], .001, L - .001, .0008, 12)
    for s in (1, -1):
        piston(V((s * .058, -.022, 1.440)), HEAD @ V((s * .044, -.030, 1.545)), .0072)


# ------------------------------------------------------------------ the trunk

def trunk():
    bind(to("Accent", "chest"), 1, .9)
    # the chest's frame: ribs over a dark core, seen wherever the dress ends
    plate(limb(CHEST, 0, 360, 1.178, 1.452, 2.3, -.016), 30, 16, .003, "graphite", bevel=0, grid=(18, 6), rim=False, reach=.012)
    for i in range(6):
        surf(limb(CHEST, -178, 178, 1.196 + .036 * i, 1.206 + .036 * i, 2.3, -.009), 40, 2, .005, "steel", bevel=.001, lo=False)
    for s in (1, -1):
        pipe((s * .10, 0, 1.392), SHOULDER[s], .022, "frame")
        lathe([(.022, 0), (.030, .003), (.030, .013), (.022, .016)], "steel", frm((s * .128, 0, 1.395), SHOULDER[s]), 24)
    tagged("throat", throat)
    # the back: the spine's drives between the two halves of the shell
    for i in range(7):
        F = on(CHEST, 180, 1.205 + .030 * i, -.006)
        box((.030, .022, .021), "frame", F, .004)
        lathe([(0, 0), (.0065, 0), (.0065, .0042), (0, .0048)], "steel", F @ at(0, -.011, 0) @ AY, 12, .0005, lo=False)
    for s in (1, -1):
        wire([[on(CHEST, 180 - s * 9, 1.19 + .06 * k, .002 + .003 * (k % 2)).translation for k in range(5)]], "cable", .0045)
    tagged("waist", waist)


def throat():
    """What an open neckline shows: the breastbone, two rams for collarbones, the leads to the throat."""
    for z in (1.345, 1.385):
        F = on(CHEST, 0, z, -.011)
        box((.024, .018, .030), "frame", F, .003)
        bolts([(V((x, -.0092, y)), AY) for x in (-.007, .007) for y in (-.009, .009)], "steel", F, .0026, .002)
    box((.046, .016, .018), "frame", at(0, -.069, 1.411, rx=.25), .003)
    for s in (1, -1):
        piston(V((s * .016, -.072, 1.410)), V((s * .088, -.052, 1.424)), .0066)
        wire([[on(CHEST, s * 7, 1.32, -.004).translation, on(CHEST, s * 12, 1.36, -.002).translation, on(CHEST, s * 15, 1.40, -.001).translation, V((s * .024, -.040, 1.452))]], ("red", "cable")[s > 0], .0030)


def waist():
    """A rubber bellows between two steel clamps, a drive each side of it, two hoses behind."""
    bind(to("Accent", WAISTED), 1, 1.1)
    top, low = V((.010, -.014, 1.176)), PELVIS @ V((.010, -.013, 1.070))
    X, L = frm(low, top), (top - low).length
    W = [(0, .060, .048, 0, 0), (L * .5, .0495, .041, 0, 0), (L, .061, .050, 0, 0)]
    folds = 6

    def skin(u, v):
        w, d, _, _ = kit.prof(W, v * L)
        k = abs(((v * folds) % 1) * 2 - 1)                          # 1 on a crest, 0 in a fold
        o = -.0095 * (1 - k ** 1.4) + .0012 * N.noise(V((u * 9, v * 11, 2)))
        a = 2 * pi * u
        return ((w + o) * sin(a), -(d + o) * cos(a), v * L)
    plate(skin, 54, 60, .002, "rubber", X, dn=0, bevel=0, grid=(14, 2 * folds), rim=False, reach=.003)
    for v in (0, L):
        plate(limb(W, 0, 360, v - .008, v + .008, 2.0, .0035), 48, 2, .004, "steel", X, bevel=.001, grid=(14, 1))
        box((.020, .012, .014), "steel", X @ at(.028, -.046 if v else -.044, v, rz=.5), .003)
        lathe([(0, -.012), (.0035, -.012), (.0035, .012), (0, .012)], "steel", X @ at(.028, -.052 if v else -.050, v, rz=.5) @ AX, 8, .0004, lo=False)
    for s in (1, -1):
        piston(PELVIS @ V((.010 + s * .079, -.004, 1.045)), V((.008 + s * .079, -.012, 1.205)), .0090)
        hose([PELVIS @ V((.010 + s * .034, .054, 1.03)), PELVIS @ V((.010 + s * .040, .050, 1.09)), V((.010 + s * .034, .036, 1.15)), V((.008 + s * .030, .026, 1.21))], .0088).reach = .010
    wire([[PELVIS @ V((-.040, -.046, 1.04)), PELVIS @ V((-.050, -.056, 1.10)), V((-.054, -.060, 1.16)), V((-.050, -.060, 1.21))]], "red", .0032)
    wire([[PELVIS @ V((-.048, -.038, 1.04)), PELVIS @ V((-.058, -.044, 1.10)), V((-.062, -.048, 1.16)), V((-.058, -.052, 1.21))]], "cable", .0036)


def pelvis():
    bind(to("Accent", "pelvis"), 1, .8)
    box((.15, .095, .070), "frame", PELVIS @ at(0, .008, 1.030), .014)
    box((.10, .070, .10), "frame", PELVIS @ at(0, .012, .955), .012)
    plate(limb([(.985, .126, .098, .008, .012), (1.03, .104, .082, .009, .004), (1.065, .070, .058, .010, -.008)], 0, 360, .985, 1.065), 40, 10, .004, "graphite", PELVIS, grid=(14, 2), rim=False)
    for s in (1, -1):
        motor(M.Translation(HIP[s]) @ AX, .054, .076)


# ------------------------------------------------------------------ the legs, the fork, the wheel

BAND = .196                                                         # where the stocking begins, down the thigh


def leg(s):
    """A leg that has not walked for years: graphite shells over two rails, the knee's drive, the shin clamped in the fork."""
    X, S = frm(HIP[s], KNEE[s]), frm(KNEE[s], ANKLE[s])
    L, LS = (KNEE[s] - HIP[s]).length, (ANKLE[s] - KNEE[s]).length
    thigh = f"thigh.{SIDE[s]}"
    for x in (1, -1):                                               # (the shin and the knee stand fast in the fork)
        bind(to("Accent", thigh), 1, 1.1)
        pipe(X @ V((x * .020, .006, .03)), X @ V((x * .020, .004, L - .02)), .0080, "frame")
        bind(to("Accent", "fork"), 1, 1.1)
        pipe(S @ V((x * .014, .004, .03)), S @ V((x * .014, .002, LS)), .0070, "steel")
    bind(to("Accent", thigh), 1, 1.1)
    out = -s * 90                                                   # the outer side, in the leg's frame
    plate(ring_skin(THIGH, -80, 80, .030, lambda a: L - .046 - .018 * cos(R(a * 1.1)), 2.3, 0), 44, 40, .004, "graphite", X, dn=.0005, bevel=.0014, tris=100, back=.4)
    plate(ring_skin(THIGH, 98, 262, .045, L - .062, 2.3, -.001), 40, 34, .004, "graphite", X, dn=.0005, bevel=.0014, tris=80, back=.4)
    for a in (-66, 66, 112, 248):
        skin_bolts(THIGH, ((a, .075), (a, L - .095)), X=X)
    tagged("stocking", stocking, X)
    tagged("garters", garters, s, X)
    # the knee: a drive with a pan over it
    bind(to("Accent", "fork"), 1, 1.1)
    motor(M.Translation(KNEE[s]) @ AX, .0415, .082)
    plate(limb([(0, .020, .016, 0, -.034), (.035, .041, .026, 0, -.034), (.070, .029, .019, 0, -.032)], -86, 86, 0, .070, 2.3), 26, 16, .004, "enamel", S @ at(0, 0, -.036), dn=.0004, grid=(11, 5), reach=.003)
    # the shin
    plate(ring_skin(SHIN, -76, 76, .046, LS - .020, 2.3), 36, 30, .004, "graphite", S, dn=.0005, bevel=.0012, tris=80, back=.4)
    if s > 0:
        plate(ring_skin(SHIN, 100, 260, .040, LS - .040, 2.3), 34, 26, .004, "graphite", S, dn=.0005, bevel=.0012, tris=70, back=.4)
        tagged("greave", greave, S, LS)
    else:                                                           # one calf's shell is lost: the rails, the ram, a bandage
        piston(S @ V((0, .040, .020)), S @ V((0, .030, LS - .02)), .0085)
        bandage(S, SHIN, LS * .66, LS - .040, 3, .026, seed=11, rows=7)
    p, q = X @ V((out / 90 * .040, .030, L - .10)), S @ (V((out / 90 * .040, .034, .07)) if s > 0 else V((.015, .012, .115)))
    bind(to("Accent", between(thigh, "fork", p, q)), 1, 1.1)
    wire([[p, p.lerp(q, .35) + V((s * .020, .030, 0)), p.lerp(q, .7) + V((s * .020, .030, 0)), q]], "cable", .0046, tol=.0014)


def greave(S, LS):
    """What is left of the white greaves she was sold with."""
    plate(ring_skin(SHIN, -64, 64, .056, LS - .030, 2.3, GREAVE), 60, 50, .0024, "enamel", S,
          lambda u, v: .92 - v - .34 * u + .22 * N.noise(V((u * 4, v * 4, 8))) + .06 * N.noise(V((u * 17, v * 17, 3))), bevel=.0008, tris=130, back=.3)
    skin_bolts(SHIN, ((-50, .070), (50, .070)), X=S, off=GREAVE + .001)


def stocking(X):
    """A knitted band over the thigh's shell."""
    band = surf(ring_skin(THIGH, 0, 360, BAND, BAND + .034, 2.3, .0035, lambda a, z: .0015 * sin(R(a * 24)) + .0028 * bump(z - BAND - .003, .004) + .0028 * bump(z - BAND - .031, .004)),
                120, 10, .003, "glove", X, None, 0, 0, lo=False)
    kit.sleeve(band, X, THIGH, BAND - .002, BAND + .036, .0055, 16)


def garters(s, X):
    """The straps that hold the stocking's band up."""
    for a in (-38 * s, 38 * s):
        plate(lambda u, v: on(THIGH, a + (u - .5) * 13, .020 + (BAND - .014) * v, .0045, X=X).translation, 4, 24, .002, "leather", bevel=.0006, grid=(1, 5), reach=.003)
        bolts([(V(), AY)], "chrome", on(THIGH, a, BAND - .010, .0058, X=X), .0045, .003)


def _girth(z):
    """The line round both legs at a height, as a strap pulled tight would lie: its middle y, its radius at an angle."""
    P = []
    for s in (1, -1):
        T, X = (THIGH, frm(HIP[s], KNEE[s])) if z > KNEE[s].z else (SHIN, frm(KNEE[s], ANKLE[s]))
        over = GREAVE if s > 0 and T is SHIN else 0
        for a in range(0, 360, 10):
            t = .1
            for _ in range(4):
                p = X @ V(limb(T, a, a, 0, 1, 2.3, over)(0, t))
                t += (z - p.z) / X.col[2].z
            P.append(p.to_2d())
    H = [P[i] for i in convex_hull_2d(P)]
    mid = (min(p.y for p in H) + max(p.y for p in H)) / 2

    def radius(a):
        d, best = V((sin(R(a)), -cos(R(a)))), 0
        for p, q in zip(H, H[1:] + H[:1]):
            hit = intersect_line_line_2d((0, mid), V((0, mid)) + d, p, q)
            best = max(best, (hit - V((0, mid))).length if hit else 0)
        return best
    return mid, radius


def clamps():
    """What holds the two legs as one: a split collar round both under the knees and one over them, pulled tight."""
    for z in (.452, .646):
        bind(to("Accent", "fork" if z < KNEE[-1].z else by_height((0, "thigh.L"), (2 * z, "thigh.R"))), 1, 1)      # (the upper one goes with both thighs, half with each)
        y, radius = _girth(z)

        def collar(u, v, a0, a1):
            a = a0 + (a1 - a0) * u
            r = radius(a) + .0050
            return (r * sin(R(a)), y - r * cos(R(a)), z + .024 * (v - .5))
        for a0, a1 in ((-84, 84), (96, 264)):
            plate(lambda u, v: collar(u, v, a0, a1), 90, 2, .0045, "steel", None, bevel=.0012, grid=(18, 1), back=1, reach=.003)
        for s in (1, -1):
            w = radius(90 * s) + .004
            for d in (-.0175, .0175):
                box((.020, .008, .026), "steel", at(s * (w + .002), y + d, z), .002)
            lathe([(0, -.027), (.0055, -.027), (.0055, .028), (0, .028)], "chrome", at(s * (w + .005), y, z) @ AY, 6, .0005)


def fork():
    """The crown the shins end in, two sprung legs down to the axle, the motor's lead, half a mudguard."""
    sprung = by_height((.215, "axle"), (.330, "fork"))              # what runs from the wheel to what its springs carry
    bind(to("Accent", "fork"), 1, 1.1)
    for z, h, w in ((.322, .026, .194), (.372, .016, .178)):
        box((w, .074, h), "frame", at(0, .004, z), .008, 3)
        for x in (-.052, 0, .052):
            lathe([(0, 0), (.0065, 0), (.0065, .0028), (0, .0033)], "steel", at(x, -.033, z) @ AY, 6, .0006, lo=False)
    for s in (1, -1):
        x = s * .0755
        bind(to("Accent", "fork"), 1, 1.1)
        lathe([(0, -.012), (.0165, -.012), (.0165, .012), (.010, .015), (0, .015)], "steel", at(x, .004, .384), 24)
        pipe((x, .004, .20), (x, .004, .39), .0098, "chrome")
        bind(to("Accent", "axle"), 1, 1.1)
        lathe([(0, 0), (.0170, 0), (.0170, .070), (.0190, .073), (.0190, .083), (.0120, .086), (0, .086)], "steel", at(x, .004, .152), 28)
        bind(to("Accent", by_height((.240, "axle"), (.306, "fork"))), 1, 1.1)
        spring(at(x, .004, 0), .0165, .240, .306, 6.5)
        bind(to("Accent", "axle"), 1, 1.1)
        box((.017, .054, .052), "frame", at(x, 0, WHEEL_R + .004), .007, 3)                     # the axle's lug
        lathe([(0, 0), (.0190, 0), (.0190, .006), (.0125, .008), (.0125, .017), (0, .018)], "brass", at(x + s * .008, 0, WHEEL_R) @ (AX if s > 0 else AX @ M.Rotation(pi, 4, "X")), 6, .0008, lo=6)
    pipe((-.083, 0, WHEEL_R), (.083, 0, WHEEL_R), .0085, "steel")
    bind(to("Accent", sprung), 1, 1.1)
    wire([[V((.082, .020, WHEEL_R + .012)), V((.101, .040, .22)), V((.095, .044, .31)), V((.070, .040, .40)), V((.054, .046, .47))]], "cable", .0050, tol=.0014)
    wire([[V((.093, .032, z)), V((.101, .018, z)), V((.091, .004, z + .002)), V((.083, .020, z)), V((.093, .032, z))] for z in (.215, .295)], "tar", .0018, lo=False)

    def guard(u, v):                                                # the mudguard: from over the crown round the back
        t = R(14 + 92 * v)
        x = (2 * u - 1)
        r = WHEEL_R + .0145 - .012 * abs(x) ** 3
        return (x * .0580, r * sin(t), WHEEL_R + r * cos(t))
    bind(to("Accent", "axle"), 1.2, 1.1)
    plate(guard, 22, 60, .0028, "enamel", None, lambda u, v: .16 * max(0, .62 - u) + .92 - v + .10 * N.noise(V((u * 5, v * 9, 1))), dn=.0006, tris=150, back=.5)
    for s in (1, -1):
        wire([[V((s * .0755, .010, WHEEL_R + .010)), V((s * .073, .07, .172)), V((s * .062, .118, WHEEL_R + .066)), V((s * .055, .122, WHEEL_R + .070))]], "steel", .0040)
    box((.034, .005, .034), "steel", at(0, .041, .300, rx=.2), .001)         # what the guard hangs from


def wheel():
    """The wheel: a worn tyre with blocks, a pressed rim with six holes, the motor's finned drum. Round about its axle."""
    bind(to("AccentWheel0", "wheel"), 1, 1.2)
    X = M.Translation(AXLE) @ AX
    w, r = WHEEL_W / 2, WHEEL_R
    outline = [(r * .69, -w * .70), (r * .74, -w * .92), (r * .84, -w), (r * .93, -w * .95), (r * .982, -w * .72), (r, -w * .34), (r, w * .34),
               (r * .982, w * .72), (r * .93, w * .95), (r * .84, w), (r * .74, w * .92), (r * .69, w * .70)]
    n, m = 192, len(outline) - 1

    def skin(u, v, tread=True):
        k = v * m
        i = min(int(k), m - 1)
        (r0, z0), (r1, z1) = outline[i], outline[i + 1]
        rr, z = r0 + (r1 - r0) * (k - i), z0 + (z1 - z0) * (k - i)
        t = u * 24 + (.5 if z > 0 else 0) + abs(z) / w * .35
        cut = tread and (t % 1 < .20 or abs(z) < w * .07) and rr > r * .915
        rr -= .0055 if cut else 0
        a = 2 * pi * u
        return (rr * cos(a), rr * sin(a), z)
    plate(skin, n, m * 5, .006, "tyre", X, dn=0, bevel=0, grid=(44, [i / m for i in (0, 2, 4, 5, 6, 7, 9, 11)]), rim=False, reach=.0075, low=lambda u, v: skin(u, v, False))
    for s in (1, -1):
        F = X @ (M.Rotation(pi, 4, "X") if s < 0 else M())
        plate(lambda u, v: ((.052 + (r * .715 - .052) * v) * cos(2 * pi * u), -(.052 + (r * .715 - .052) * v) * sin(2 * pi * u), .026 + .010 * v ** 2 - .006 * bump(v - .85, .10)),
              144, 18, .003, "steel", F, lambda u, v: math.hypot(((u * 6) % 1 - .5) / .27, (v - .50) / .25) - 1, bevel=.0007, grid=(24, 3), rim=False, reach=.009)
        lathe([(0, .004), (.098, .004), (.098, .008), (0, .008)], "tar", F, 40, 0, lo=False)      # what the holes look into
        lathe([(0, .001), (.054, .001), (.054, .028), (.050, .033), (.034, .035), (.031, .039), (0, .039)], "frame", F, 48, .0008, lo=16)
        bolts([(V((.042 * cos(a), .042 * sin(a), .035)), M()) for a in [2 * pi * i / 8 for i in range(8)]], "steel", F, .0036, .003)


# ------------------------------------------------------------------ the arms

def arm(s):
    """The left (1) hangs, its fist loose round what it drags; the right (-1) holds the syringe up."""
    key = "Arm" if s > 0 else "Tool"
    X = frm(SHOULDER[s], ELBOW[s])
    L = (ELBOW[s] - SHOULDER[s]).length
    out = -s * 90
    n = SIDE[s]
    bind(to(f"Accent{key}Upper", f"upper_arm.{n}"), 1, 1)
    motor(M.Translation(SHOULDER[s]) @ AX, .043, .062)
    for x in (1, -1):
        pipe(X @ V((x * .014, .004, .02)), X @ V((x * .014, .002, L - .02)), .0068, "frame")
    box((.047, .018, .014), "frame", X @ at(-s * .007, .003, L * .72), .003)             # (out to the plate it carries)
    plate(ring_skin(UPPER, out - 112, out + 112, .088, L - .040, 2.3), 44, 26, .0032, "enamel", X, tris=110, back=.4)
    skin_bolts(UPPER, ((out - 98, .110), (out + 98, .110), (out - 98, L - .056), (out + 98, L - .056)), X=X, r=.0038, h=.003)
    wire([[X @ V((s * .020, y, .06)), X @ V((s * .034, y * 1.3, .13)), X @ V((s * .030, y * 1.2, .21)), X @ V((s * .012, y, L))] for y in (-.010, .004)], "cable", .0036)

    palm, wrist = PALM[s], WRIST[s]
    if s > 0:
        curl, side = 1.13, -1
        thumb = ((.040, -.008, .018), (.047, -.045, .032), (.019, -.066, .056))
    else:
        curl, side = .98, 1
        thumb = ((.040, -.008, .018), (.050, -.049, .036), (.029, -.081, .064))
    F = frm(ELBOW[s], wrist)
    LF = (wrist - ELBOW[s]).length
    bind(to(f"Accent{key}Fore", f"forearm.{n}"), 1, 1.1)
    motor(M.Translation(ELBOW[s]) @ AX, .0295, .060)
    for x in (1, -1):
        pipe(F @ V((x * .012, 0, .02)), F @ V((x * .010, 0, LF)), .0062, "frame")
    k = LF / .205
    T = [(z * k, w, d, x, y) for z, w, d, x, y in FORE]
    plate(ring_skin(T, -100, 100, .034, LF - .022, 2.2), 40, 26, .0032, "glove", F, tris=90, back=.4)
    plate(ring_skin(T, 112, 248, .040, LF - .030, 2.2, -.001), 30, 20, .0032, "graphite", F, tris=50, back=.4)
    lathe([(0, -.010), (.0235, -.010), (.025, -.007), (.025, .003), (.021, .006), (0, .006)], "steel", F @ at(0, 0, LF - .008), 28)
    if s > 0:
        bandage(F, T, LF * .46, LF * .80, 4, .026, seed=4)
    else:
        p, q = X @ V((0, .040, L - .10)), F @ V((0, .030, .075))
        bind(to(f"Accent{key}Fore", between(f"upper_arm.{n}", f"forearm.{n}", p, q)), 1, 1.1)
        piston(p, q, .0068)
    fist(palm @ M.Diagonal((*FIST, 1)), curl, f"Accent{key}Fore", side, thumb, n)


def fist(X, curl, role, side, thumb, n):
    """A hand closed round a grip: the palm at the origin, slim fingers along +z closing towards -y (kit.hand's order of
    joints), the thumb — where its three joints are — laid over them from the other side."""
    bind(to(role, f"hand.{n}"), 1.2, 1.2)
    box((.076, .028, .080), "frame", X @ at(0, 0, .040), .009)
    plate(limb([(0, .041, .019, 0, .004), (.045, .046, .022, 0, .005), (.086, .041, .017, 0, .004)], 72, 288, .003, .083, 2.8), 20, 12, .0028, "enamel", X, grid=(7, 3), reach=.0035)
    bolts([(V((x, .0265, .042)), AY) for x in (-.020, .020)], "steel", X, .0040, .003)
    for i in range(4):
        Y = X @ at((-.030 + .020 * i) * side, 0, .082, rz=(i - 1.5) * -.03 * side)
        for k, l in enumerate([(.040, .036, .030), (.044, .038, .031), (.042, .036, .030), (.034, .030, .026)][i]):
            bind(to(role, f"{'tips' if k else 'fingers'}.{n}"), 1, 1.2)
            Y = Y @ M.Rotation(curl * (.75, 1.15, .8)[k] + .05 * kit.R.random(), 4, "X")
            _digit(Y, l, .0150 - .0012 * k, .0165 - .0018 * k, k == 2)
            Y = Y @ M.Translation((0, 0, l))
    a, b, c = (V((x * side, y, z)) for x, y, z in thumb)
    bind(to(role, f"thumb.{n}"), 1, 1.2)
    for k, (p, q) in enumerate(((a, b), (b, c))):
        _digit(X @ frm(p, q, (0, 1, .3)), (q - p).length, .0165 - .0015 * k, .0165 - .0015 * k, k == 1)


def _digit(Y, l, w, d, last):
    """One bone of a finger along the local z: a pin, a tapered body, an enamel plate on its back or a rubber tip."""
    lathe([(0, -w * .60), (d * .52, -w * .60), (d * .52, w * .60), (0, w * .60)], "steel", Y @ AX, 16, .0008, lo=False)
    T = [(0, w * .46, d * .48, 0, 0), (l * .55, w * .43, d * .44, 0, 0), (l * .90, w * .40, d * .40, 0, -.0005), (l, w * .28, d * .28, 0, -.0010)]
    part = surf(limb(T, 0, 360, .002, l, 2.8), 20, 10, .004, "rubber" if last else "frame", Y, None, 0, .0005, lo=False)
    borrow(part, box((w, d, l - .003), "frame", Y @ at(0, 0, l / 2), .004), .0015)
    if last:
        lathe([(0, 0), (w * .29, 0), (w * .20, .003), (0, .004)], "rubber", Y @ at(0, -.001, l - .0005), 14, .0008, lo=False)
    else:
        surf(limb(T, 128, 232, l * .20, l * .84, 2.8, .0016), 8, 6, .0022, "enamel", Y, None, 0, .0005, lo=False)


def syringe():
    """A steel-cased syringe of the old kind: the case cut open along both sides so that the glass and the dose show."""
    X = SYRINGE
    bind(to("AccentToolFore", "syringe"), 1.2, 1.5)
    r = .0225
    lathe([(0, -.040), (.0262, -.040), (.0270, -.037), (.0270, -.018), (.0255, -.015), (0, -.015)], "chrome", X, 36, lo=14)              # the lower cap
    lathe([(0, .184), (.0255, .184), (.0270, .187), (.0270, .202), (.0245, .208), (.0110, .212), (.0085, .216), (0, .216)], "chrome", X, 36, lo=14)
    lathe([(.0272, .189), (.0282, .191), (.0282, .198), (.0272, .200)], "brass", X, 40, .0004, lo=False)
    for a in (0, pi):                                               # the case's two strips, a scale cut in one
        plate(lambda u, v: ((r + .0032) * cos(a + (u - .5) * 1.05), (r + .0032) * sin(a + (u - .5) * 1.05), -.020 + .208 * v), 10, 20, .0022, "chrome", X, dn=.0004, bevel=.0006, grid=(3, 1), reach=.002)
    ticks = [(z, .52 if i % 5 else .62) for i, z in enumerate([.050 + .0085 * k for k in range(16)])]
    wire([[X @ V(((r + .0036) * cos(a), (r + .0036) * sin(a), z)) for a in (-t, -t + .16 + (.12 if t > .6 else 0))] for z, t in ticks], "tar", .0006)
    for z in (.082, .142):
        plate(lambda u, v: ((r + .0040) * cos(2 * pi * u), (r + .0040) * sin(2 * pi * u), z + .006 * (v - .5)), 40, 2, .0022, "chrome", X, dn=0, bevel=.0006, grid=(12, 1), reach=.002)
    inner = X.inverted()

    def glass(pts):                                                 # the glass under the piston: longer when the plunger goes in
        up = (pts @ np.array(inner)[2, :3] + inner[2][3]) > 0
        return {"syringe": 1.0 - up, "plunger": 1.0 * up}
    bind(to("AccentToolFore", glass), 1.2, 1.5)
    lathe([(0, -.015), (r - .001, -.015), (r - .001, .034), (0, .034)], "empty", X, 28, 0, lo=12)                                       # the glass under the piston
    bind(to("AccentToolFore", "plunger"), 1.2, 1.5)
    lathe([(0, .030), (r - .0004, .030), (r - .0004, .036), (r - .003, .038), (r - .003, .041), (r - .0004, .043), (r - .0004, .047), (0, .047)], "rubber", X, 28, .0004, lo=12)
    bind(to("AccentToolFore", "syringe"), 1.2, 1.5)
    lathe([(0, .152), (r - .001, .152), (r - .001, .186), (0, .186)], "empty", X, 28, 0, lo=14)                                         # what she has used up
    # the plunger, its ring, the finger plate, the nozzle and the needle
    bind(to("AccentToolFore", "plunger"), 1.2, 1.5)
    lathe([(0, -.092), (.0058, -.092), (.0058, -.038), (0, -.038)], "chrome", X, 18, lo=7)
    wire([[X @ V((.0185 * cos(t), 0, -.110 + .0185 * sin(t))) for t in [2 * pi * i / 16 for i in range(17)]]], "chrome", .0042, tol=.0007)
    bind(to("AccentToolFore", "syringe"), 1.2, 1.5)
    box((.092, .030, .0060), "chrome", X @ at(0, 0, -.043), .0028, 3)
    for s in (1, -1):
        wire([[X @ V((s * (.044 + .0125 - .0125 * cos(t)), 0, -.043 + .0125 * sin(t))) for t in [2 * pi * i / 16 for i in range(17)]]], "chrome", .0032, tol=.0006)
    lathe([(0, .214), (.0088, .214), (.0098, .218), (.0098, .226), (.0065, .230), (.0050, .240), (0, .240)], "brass", X, 20, .0004, lo=9)
    bind(to("AccentToolFore", "syringe"), 1.2, 4)
    for shaft in ([(0, .238), (.0036, .238), (.0031, .300), (0, .300)], [(0, .299), (.0031, .299), (0, .345)]):
        lathe(shaft, "chrome", X, 12, 0, lo=5).reach = .0024


def mallet(X, role):
    """The reflex mallet, a foot long: a double rubber head on a steel shank, the grip bound with tape. Its handle is the
    local z, gripped at the origin; its head lies across along y."""
    bind(to(role, "hammer_belt"), 1, 1.1)
    H = X @ at(0, 0, .205) @ AY
    half = [(.0290, .016), (.0300, .021), (.0375, .024), (.0415, .029), (.0425, .034), (.0425, .043), (.0400, .0445), (.0400, .0475), (.0425, .049), (.0425, .060), (.0405, .067),
            (.0350, .072), (.0270, .0735), (.0250, .0715), (.0130, .0715), (.0110, .0735)]
    pr = [(0, -.0735)] + [(r, -z) for r, z in half[::-1]] + half + [(0, .0735)]
    head = lathe(pr, "tyre", H, 48, .0008, lo=False)
    borrow(head, lathe([(0, -.0735), (.034, -.0735), (.0425, -.062), (.0425, -.033), (.030, -.018), (.030, .018), (.0425, .033), (.0425, .062), (.034, .0735), (0, .0735)], "tyre", H, 8, 0, lo=20), .007)
    surf(lambda u, v: (.0315 * cos(2 * pi * u), .0315 * sin(2 * pi * u), -.018 + .036 * v), 48, 6, .003, "steel", H, None, .0004, .0008, lo=False)
    for s in (1, -1):
        lathe([(.0305, -.0025), (.0345, -.0020), (.0345, .0020), (.0305, .0025)], "steel", H @ at(0, 0, s * .0165), 36, .0005, lo=False)
    lathe([(0, -.036), (.0095, -.036), (.0095, .036), (0, .036)], "steel", H @ at(0, 0, 0, ry=pi / 2), 6, .0008, lo=False)
    lathe([(0, .160), (.0150, .160), (.0165, .164), (.0165, .172), (.0110, .176), (.0110, .240), (.0135, .243), (.0135, .248), (0, .252)], "steel", X, 24, lo=9)
    lathe([(0, .03), (.0078, .03), (.0078, .170), (0, .170)], "chrome", X, 20, lo=8)
    lathe([(0, -.084), (.0110, -.083), (.0150, -.077), (.0150, -.070), (.0120, -.066), (0, -.066)], "steel", X, 24, lo=9)
    G = [(-.07, .0118, .0118, 0, 0), (.05, .0112, .0112, 0, 0)]
    lathe([(0, -.068), (.0112, -.068), (.0112, .050), (.0090, .054), (0, .054)], "rubber", X, 18, lo=False)
    wrap(X, G, -.058, .040, 7, .020, "gauze", .0010, seed=2)


# ------------------------------------------------------------------ what wears a material of the game

def loose():
    """The lens and the serum in the syringe: role -> mesh."""
    E = CAMERA
    dose = [(0, .0475), (.0221, .0475), (.0221, .1522), (0, .1522)]
    return {"Eye": solid("Eye", *turned([(.0224, .0045), (.0205, .0085), (.0150, .0120), (.0080, .0140), (0, .0147)], 20, E)),
            "SerumToolFore": solid("SerumToolFore", *turned(dose, 14, SYRINGE))}


def build(belt):
    """`belt`: where the mallet hangs (the dress decides)."""
    group("Machine")
    kit.R.seed(5)
    head()
    neck()
    trunk()
    pelvis()
    for s in (1, -1):
        leg(s)
    clamps()
    fork()
    wheel()
    for s in (1, -1):
        arm(s)
    syringe()
    mallet(belt, "AccentHammerBelt")
