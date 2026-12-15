"""Devices and the stationary/hovering ones: drone (jellyfish), turret (anemone), vacuum
(ceiling leech), security camera (eyestalk), lidar (anglerfish lure), motion sensor (cluster of eyes), pressure plate
(flat mimic), laser emitter (spine column)."""
import math

import bmesh
from mathutils import Euler, Matrix, Vector

import shapes as s
from common import Parts, V, lerp, ring_points  # noqa: F401
from designs import camera
from lang import align  # noqa: F401


def along_y(rings, loc, seg=24, round_caps=0.0):
    """A loft lying along -y: rings (t, half-width, half-height, n[, x, z]) with t measured from loc towards -y."""
    bm = s.loft(rings, seg=seg, round_caps=round_caps)
    return s.place(bm, loc, rot=(math.pi / 2, 0, 0))


def turn(bms, centre, rot):
    """Rotate bmeshes (Euler XYZ, radians) about a centre."""
    m = Euler(rot, "XYZ").to_matrix()
    for bm in bms:
        bmesh.ops.rotate(bm, cent=Vector(centre), matrix=m, verts=bm.verts)
    return bms


def ring(r_in, r_out, z0, z1, loc=(0, 0, 0), seg=24, axis="Z"):
    """A real ring (washer) with a hole: a revolved closed profile."""
    bm = bmesh.new()
    prof = [(r_in, z0), (r_out, z0), (r_out, z1), (r_in, z1)]
    loops = []
    for k in range(seg):
        a = k / seg * math.tau
        c, sn = math.cos(a), math.sin(a)
        loops.append([bm.verts.new((c * r, sn * r, z)) for r, z in prof])
    n = len(prof)
    for k in range(seg):
        a, b = loops[k], loops[(k + 1) % seg]
        for j in range(n):
            bm.faces.new((a[j], b[j], b[(j + 1) % n], a[(j + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    rot = {"Z": (0, 0, 0), "-Z": (math.pi, 0, 0), "Y": (-math.pi / 2, 0, 0), "-Y": (math.pi / 2, 0, 0)}[axis]
    return s.place(bm, loc, rot=rot)


# =========================================================================== drone

ROTORS = [(.42, .42), (-.42, .42), (.42, -.42), (-.42, -.42)]


def drone(L):
    """A jellyfish, 0.95 m across: a tall domed bell with a scalloped rim, glowing crown and rim ocelli, four little
    bells cupping the rotors on arms, a few thick oral arms and tentacles trailing under it, a camera eye under the
    front. Contract: rotors at (+-.42, +-.42, .065), span .34; bell within z -0.1..0.12; camera at (0, -0.36, -0.1)."""
    P = Parts()
    P.add("Body", L.lathe([(0, -.08), (.27, -.08), (.33, -.06), (.345, -.03), (.33, .02), (.28, .07), (.19, .105), (.09, .12),
                           (0, .12)], seg=24))                                                               # bell
    for k in range(12):                                                                                     # scallops
        a = k / 12 * math.tau
        P.add("Body", L.ellipsoid((math.cos(a) * .32, math.sin(a) * .32, -.085), (.07, .07, .03), seg=6))
    P.add("Eye", [s.ball(1.0, (0, 0, .115), seg=16, scale=(.1, .1, .03))])                                     # crown glow
    P.add("Eye", L.eyes([(math.cos(k / 8 * math.tau + .2) * .36, math.sin(k / 8 * math.tau + .2) * .36, -.06)
                         for k in range(8)], .024, seg=8))
    for i, (x, y) in enumerate(ROTORS):
        d = V((x, y, 0)).normalized()
        P.add("Body", L.tentacle([d * .3 + V((0, 0, -.02)), d * .45 + V((0, 0, -.03)), V((x, y, -.01))], .03, .026,
                                 res=2, per=3))
        P.add("Body", L.lathe([(0, -.1), (.06, -.095), (.09, -.07), (.1, -.03), (.09, .0), (.06, .02), (0, .028)],
                              loc=(x, y, 0), seg=16))                                                       # little bell
        P.add("Body", L.cyl(.022, .04, (x, y, .04), seg=10))                                               # hub stem
        P.add("Eye", L.eyes([(x, y, -.1)], .028, seg=8))
        P.add(f"AccentRotor{i}", L.rotor((x, y, .065), .34))
    for k in range(4):                                                                                      # oral arms
        a = k / 4 * math.tau + math.pi / 4
        c, sn = math.cos(a), math.sin(a)
        P.add("Accent", L.tentacle([(c * .06, sn * .06, -.07), (c * .11, sn * .11, -.17), (c * .06, sn * .06, -.25),
                                    (c * .1, sn * .1, -.33)], .05, .015, res=2, per=3))
    for k in range(4):                                                                                      # tentacles
        a = k / 4 * math.tau
        c, sn = math.cos(a), math.sin(a)
        P.add("Body", L.tentacle([(c * .29, sn * .29, -.08), (c * .31, sn * .31, -.18), (c * .27, sn * .27, -.28)], .022, .008,
                                 res=1, per=3))
    P.add("Accent", L.tentacle([(0, -.16, -.07), (0, -.3, -.09)], .04, .035, res=2, per=2))                   # camera neck
    acc, glow = camera(L, (0, -.359, -.1), pitch=35)                    # its camera out past the rim, looking down ahead
    P.add("Accent", acc)
    P.add("Eye", glow)
    return P


# =========================================================================== turret

COLUMN = [(.06, .22), (.25, .165), (.5, .165), (.75, .13), (.97, .145), (1.08, .17)]


def column_radius(z):
    for (z0, r0), (z1, r1) in zip(COLUMN, COLUMN[1:]):
        if z0 <= z <= z1:
            return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
    return COLUMN[-1][1]


def turret(L):
    """An anemone, 1.45 m: a sucker foot with root tendrils whose tips glow, a fleshy column with big warts and ridges,
    a ring of large glowing pores under the oral disc (still), and the turning crown — a wide ring of tentacles around
    a fat ribbed siphon barrel with a flared mouth pointing forward.
    Contract: AccentHead within z 1.17..1.45, turning about x = y = 0; the Eye never on the head."""
    P = Parts()
    P.add("Body", L.lathe([(0, 0), (.27, 0), (.3, .02), (.27, .06), (.17, .11), (0, .11)]))                    # foot
    for k in range(5):
        a = k / 5 * math.tau + .6
        c, sn = math.cos(a), math.sin(a)
        tip = (c * .5, sn * .5, .03)
        P.add("Body", L.tentacle([(c * .2, sn * .2, .07), (c * .34, sn * .34, .06), (c * .44, sn * .44, .02), tip], .05, .022,
                                 res=2, per=3))
        P.add("Eye", L.eyes([tip], .032, seg=8))
    P.add("Body", L.loft([(z, r, r) for z, r in COLUMN], seg=20))                                            # column
    for z, a, r in ((.3, .4, .065), (.55, 2.6, .055), (.78, 4.4, .05), (.42, 5.5, .045), (.9, 1.3, .045)):  # warts
        rr = column_radius(z)
        P.add("Body", L.ellipsoid((math.cos(a) * rr, math.sin(a) * rr, z), (r, r, r * 1.3), seg=10))
    for a in (1.0, 3.3, 5.0):                                                                               # ridges
        pts = [(math.cos(a + k * .15) * (column_radius(z) - .005), math.sin(a + k * .15) * (column_radius(z) - .005), z)
               for k, z in enumerate((.15, .45, .75, 1.0))]
        P.add("Body", L.tentacle(pts, .03, .022, res=1, per=3))
    P.add("Body", L.lathe([(.15, 1.04), (.21, 1.1), (.24, 1.16), (.22, 1.18), (0, 1.18)], seg=24))           # collar lip
    P.add("Eye", L.eyes(ring_points((0, 0, 1.1), .185, .185, 8), .042, seg=10))                          # pores
    H = "AccentHead"
    P.add(H, L.lathe([(0, 1.165), (.22, 1.165), (.23, 1.19), (.17, 1.23), (0, 1.25)], seg=24))              # oral disc
    for k in range(13):
        a = k / 13 * math.tau + .2
        if abs(math.sin(a) + 1) < .25:      # leave the siphon's way clear in front
            continue
        c, sn = math.cos(a), math.sin(a)
        P.add(H, L.tentacle([(c * .16, sn * .16, 1.2), (c * .34, sn * .34, 1.24), (c * .48, sn * .48, 1.33),
                             (c * .5, sn * .5, 1.43)], .06, .016, res=2, per=3))
    # the siphon: a fat ribbed barrel with a flared mouth
    prof = [(0, 0)]
    for k in range(6):
        prof += [(.1, .02 + k * .06), (.085, .05 + k * .06)]
    prof += [(.1, .4), (.13, .45), (.12, .47), (.08, .45), (0, .45)]
    P.add(H, L.lathe(prof, axis="-Y", loc=(0, -.04, 1.31), seg=20))
    return P


# =========================================================================== vacuum

def vacuum(L):
    """A ceiling leech (the game hangs it on the ceiling: +z on the ceiling, -z looks into the room): a long tapered
    annulated body with ridged segment bands, a radial sucker mouth of concentric rings on the face with a glowing
    inner ring and throat, eyes along the front edge. Contract: within r 0.36; the lens (the fan's apex) under the
    centre."""
    P = Parts()
    rings = []
    n = 18
    for k in range(n + 1):
        t = k / n
        env = math.sin(math.pi * (.06 + .88 * t)) ** .8
        w = .23 * env * (.75 + .25 * t) * (1.06 if k % 2 else .97)
        h = .06 * env ** .6 * (1.08 if k % 2 else .96)
        rings.append((t * .68, max(w, .03), max(h, .02), 2.4, 0, .03))
    P.add("Body", [along_y(rings, (0, .34, 0), seg=24, round_caps=.02)])
    P.add("Body", L.ellipsoid((0, .12, .065), (.13, .17, .04), seg=16))                                     # mount hump
    for k in (3, 7, 11, 15):                                                                               # bands
        t = k / n
        env = math.sin(math.pi * (.06 + .88 * t)) ** .8
        y = .34 - t * .68
        w, h = .23 * env * (.75 + .25 * t) * 1.1, .06 * env ** .6 * 1.12
        P.add("Accent", [along_y([(0, w, h, 2.4, 0, .03), (.022, w, h, 2.4, 0, .03)], (0, y + .011, 0), seg=24)])
    # the sucker: concentric steps down to a glowing ring and throat
    P.add("Accent", L.lathe([(0, -.0), (.17, -.0), (.18, -.02), (.165, -.035), (0, -.035)], seg=24))          # lip
    P.add("Accent", L.lathe([(0, -.03), (.13, -.03), (.13, -.045), (0, -.045)], seg=24))                      # step
    P.add("Eye", [ring(.085, .115, -.052, -.04, seg=24)])                                                   # glow ring
    P.add("Accent", L.lathe([(0, -.04), (.088, -.04), (.088, -.055), (.06, -.06), (0, -.06)], seg=24))        # inner step
    for k in range(10):                                                                                     # teeth
        a = k / 10 * math.tau
        b = V((math.cos(a) * .075, math.sin(a) * .075, -.055))
        P.add("Accent", L.cone(b, V((math.cos(a) * .035, math.sin(a) * .035, -.07)), .012, seg=6))
    P.add("Eye", L.lathe([(.035, 0), (.03, -.012), (0, -.02)], loc=(0, 0, -.058), seg=16))                    # throat
    P.add("Eye", L.eyes([(sx * (.05 + k * .03), -.27 + k * .04, .0) for sx in (-1, 1) for k in range(3)], [.026, .022, .018] * 2,
                        seg=10))
    return P


# =========================================================================== security camera

def security_camera(L):
    """An eyestalk growing from a fleshy mound on the wall: a ribbed stalk, an eyeball sitting in a lidded socket
    that covers its back, a big glowing iris in front. Contract: the wall mound (Body, still) at y 0.23..0.3; the
    stalk, socket and eye (Accent, Eye) swivel at the bracket y 0.24; the iris at y ~ -0.24."""
    P = Parts()
    P.add("Body", L.ellipsoid((0, .265, 0), (.12, .035, .14), seg=18))                                       # mound
    for sx in (-1, 1):
        for sz in (-1, 1):
            P.add("Body", L.tentacle([(sx * .06, .275, sz * .07), (sx * .12, .285, sz * .12), (sx * .14, .29, sz * .17)],
                                     .03, .01, res=2, per=3))
    path = [V((0, .27, 0)), V((0, .18, -.06)), V((0, .05, -.06)), V((0, -.05, -.03))]
    P.add("Accent", L.tentacle(path, .036, .03, res=2, per=4))
    for k in range(7):                                                                                      # rings
        t = .12 + k * .12
        q = lerp(path[0], path[1], t * 3) if t < 1 / 3 else lerp(path[1], path[2], (t - 1 / 3) * 3) if t < 2 / 3 \
            else lerp(path[2], path[3], (t - 2 / 3) * 3)
        P.add("Accent", L.ellipsoid(q, (.048, .02, .048), seg=10))
    c = V((0, -.12, -.02))
    P.add("Accent", [s.ball(.095, c, seg=20)])                                                               # eyeball
    cup = s.ball(.11, c, seg=20)
    cut = s.ball(1.0, c + V((0, -.1, -.01)), seg=20, scale=(.14, .12, .1))
    P.add("Accent", [s.boolean(cup, cut)])                                                                   # socket + lid
    P.add("Eye", L.lens(.075, c + V((0, -.085, 0))))
    return P


# =========================================================================== lidar

def lidar(L):
    """An anglerfish lure: a squat fish with fangs on the floor, webbed fins with rays, big glowing eyes, its illicium
    curving up from the forehead through a large glowing collar to the lure, which spins (AccentHead).
    Contract: AccentHead z 0.39..0.52 about x = y = 0; the Eye still (fish eyes, collar)."""
    P = Parts()
    body = along_y([(0, .05, .05, 2), (.08, .1, .085, 2.4), (.2, .15, .125, 2.6), (.3, .165, .135, 2.8),
                    (.38, .15, .12, 2.8), (.42, .11, .085, 2.6), (.43, .07, .05, 2.4)], (0, .2, .135), seg=24, round_caps=.03)
    mouth = s.ball(1.0, (0, -.24, .1), seg=20, scale=(.14, .08, .045))
    P.add("Body", [s.boolean(body, mouth)])
    for sx in (-1, 1):
        for k in range(3):                                                                                  # teeth
            x = sx * (.03 + k * .03)
            P.add("Body", L.cone((x, -.18 + abs(x) * .4, .15), (x * 1.05, -.215 + abs(x) * .4, .085), .014, seg=6))
        P.add("Body", L.cone((sx * .05, -.215, .05), (sx * .055, -.255, .16), .018, seg=6))                  # fangs
        P.add("Body", L.cone((sx * .1, -.2, .06), (sx * .11, -.24, .14), .015, seg=6))
        P.add("Body", [s.ball(.058, (sx * .09, -.1, .22), seg=14)])                                          # eye bulges
        root = V((sx * .13, 0, .08))
        tips = [V((sx * .24, .08, .14)), V((sx * .28, .02, .08)), V((sx * .25, -.04, .02))]
        P.add("Body", L.membrane(root, tips, .02))                                                          # pectoral
        for tp in tips:
            P.add("Body", L.tentacle([root, tp], .012, .008, res=1, per=2))                                 # rays
    P.add("Eye", L.eyes([(-.1, -.125, .24), (.1, -.125, .24)], .046, seg=14))
    root = V((0, .21, .14))
    tips = [V((0, .3, .27)), V((0, .34, .2)), V((0, .35, .13)), V((0, .33, .05))]
    P.add("Body", L.membrane(root, tips, .024))                                                             # tail
    for tp in tips:
        P.add("Body", L.tentacle([root, tp], .014, .009, res=1, per=2))
    P.add("Body", L.tentacle([(0, -.1, .24), (0, -.1, .32), (0, -.04, .36), (0, 0, .37)], .024, .018, per=4))  # illicium
    P.add("Eye", [ring(.025, .075, .368, .393, seg=20)])                                                     # collar
    P.add("Eye", L.cyl(.03, .03, (0, 0, .38), seg=12))
    H = "AccentHead"
    P.add(H, L.lathe([(0, .395), (.045, .4), (.07, .43), (.075, .46), (.06, .49), (.03, .512), (0, .518)], seg=20))
    for k in range(3):
        a = k / 3 * math.tau
        c, sn = math.cos(a), math.sin(a)
        P.add(H, L.cone((c * .06, sn * .06, .455), (c * .12, sn * .12, .47 + .02 * (k % 2)), .014, seg=6))   # filaments
    return P


# =========================================================================== motion sensor

def pir(L):
    """A cluster of eyes in a fleshy mound grown onto the wall, each eye in a smooth lidded socket, the lower ones
    looking down. Contract: wall at +y (y 0..0.08), looks to -y, within +-0.08."""
    P = Parts()
    P.add("Body", L.lathe([(.085, 0), (.084, .015), (.075, .04), (.055, .062), (.03, .074), (0, .078)], axis="-Y",
                          loc=(0, .08, 0), seg=24))                                                         # mound
    eyes = [((0, .0, .008), .034, 0), ((-.046, .012, .04), .02, 0), ((.048, .012, .036), .022, 0),
            ((-.05, .012, -.028), .022, 22), ((.046, .012, -.034), .02, 22), ((0, .015, -.055), .018, 30),
            ((.0, .018, .06), .015, 0)]
    for c, r, down in eyes:
        lid = s.lathe([(r * 1.35, -r * .9), (r * 1.32, -r * .1), (r * 1.15, r * .35), (r * 1.0, r * .45), (0, r * .45)],
                      seg=16, axis="Y")
        s.place(lid, rot=(math.radians(-down), 0, 0))
        P.add("Body", [s.place(lid, c)])                                                                      # socket
        P.add("Eye", L.eyes([V(c) + V((0, -r * .2, -r * .25 * math.sin(math.radians(down))))], r, seg=12))
    return P


# =========================================================================== nest of four vipers (ceiling motion sensor)

NECK_K = 10                             # segments per cable (AccentNeck{n}_{k}); the game bends them along a curve
NECK_R = (.0175, .0135)                 # cable radius at the hub and at the head (a viper's thin neck)
NECK_PITCH = math.radians(45)           # how steeply a cable leaves the hub, below level
NECK_WAVE = .3                          # its sideways S (_neck_path)
NECK_SWING = math.radians(20)           # each socket sits this far round from its head's spoke, away from the head's turn
# per head: (distance of its turning point from the axis, its height, its turn off the spoke in degrees) — two hang
# higher, two lower, each turned to its own side
VIPER_AT = ((.292, -.252, 20), (.284, -.29, -20), (.292, -.252, 20), (.284, -.29, -20))
HEAD_SCALE = 1.22                       # the head as built below, grown
SOCKET = (.097, -.076)                  # where a cable leaves the hub: radius, height
# the hub's shell: (radius, z) from the mount down to the bottom cap
HUB = [(0, -.02), (.055, -.022), (.075, -.035), (.091, -.055), (.098, -.078), (.094, -.105), (.083, -.135), (.066, -.162),
       (.05, -.18), (0, -.186)]
# the head (head frame: x forward = the look, y to the head's left, z up). Lofts are built along z and turned into the
# head frame by _HEAD; their rings are (forward, half-width, half-height, superellipse, lateral offset, up offset)
SKULL = [(-.074, .021, .02, 2.2, 0, .002), (-.062, .036, .027, 2.5, 0, .003), (-.038, .048, .031, 2.8, 0, .004),
         (-.006, .042, .029, 2.8, 0, .006), (.024, .033, .023, 2.6, 0, .006), (.048, .023, .017, 2.4, 0, .005),
         (.066, .014, .011, 2.2, 0, .003), (.077, 0, 0, 2, 0, .002)]
JAW = [(-.058, .026, .012, 2.4, 0, -.016), (-.034, .032, .013, 2.6, 0, -.019), (-.004, .028, .012, 2.6, 0, -.022),
       (.03, .02, .01, 2.4, 0, -.025), (.056, .012, .0075, 2.2, 0, -.028), (.066, 0, 0, 2, 0, -.028)]
_HEAD = Matrix(((0, 0, 1), (1, 0, 0), (0, 1, 0)))     # loft frame (x lateral, y up, z forward) -> head frame


def _length(pts):
    return sum((b - a).length for a, b in zip(pts, pts[1:]))


def _along(pts, dist):
    """(point, unit tangent) at arc length dist along a polyline."""
    acc = 0.0
    for a, b in zip(pts, pts[1:]):
        seg = (b - a).length
        if acc + seg >= dist or b is pts[-1]:
            f = min(1.0, (dist - acc) / seg) if seg else 0.0
            return a.lerp(b, f), (b - a).normalized()
        acc += seg


def _turn(bms, m, at=(0, 0, 0)):
    for bm in bms:
        bmesh.ops.rotate(bm, cent=Vector(at), matrix=m, verts=bm.verts)
    return bms


def _move(bms, v):
    for bm in bms:
        bmesh.ops.translate(bm, vec=Vector(v), verts=bm.verts)
    return bms


def _box(bms):
    lo = Vector((1e9,) * 3)
    hi = Vector((-1e9,) * 3)
    for bm in bms:
        for v in bm.verts:
            lo = Vector(map(min, lo, v.co))
            hi = Vector(map(max, hi, v.co))
    return lo, hi


def _centre(bms):
    lo, hi = _box(bms)
    return (lo + hi) / 2


def _point(bm, at, d):
    """Turn a shape built along +z so z points along d, then move it to at."""
    q = Vector((0, 0, 1)).rotation_difference(Vector(d).normalized())
    bmesh.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=q.to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(at), verts=bm.verts)
    return bm


def _orient(bm, at, fwd, up):
    """Turn a shape built with x forward and z up so they point along fwd and up, then move it to at."""
    f = Vector(fwd).normalized()
    u = Vector(up) - f * Vector(up).dot(f)
    u.normalize()
    m = Matrix((f, u.cross(f), u)).transposed()
    bmesh.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=m, verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(at), verts=bm.verts)
    return bm


def _pebble(at, size, fwd=(1, 0, 0), up=(0, 0, 1), seg=6, smooth=False):
    """A low ellipsoid (a scale, a plate, a marking, a lens): half-sizes (forward, side, up)."""
    prof = ([(0, -1), (.5, -.87), (.87, -.5), (1, 0), (.87, .5), (.5, .87), (0, 1)] if smooth else
            [(0, -1), (.75, -.66), (1, 0), (.75, .66), (0, 1)])
    bm = s.lathe(prof, seg=seg)
    bmesh.ops.scale(bm, vec=Vector((size[0], size[1], size[2])), verts=bm.verts)
    return _orient(bm, at, fwd, up)


def _stud(at, d, r, seg=6):
    """A rivet or bolt head of radius r, sunk half into the surface at `at`, its dome along d."""
    return _point(s.lathe([(r, -r * .7), (r, r * .1), (r * .65, r * .5), (0, r * .62)], seg=seg), at, d)


def _ring_at(rings, f):
    if f <= rings[0][0]:
        return rings[0][1:]
    for a, b in zip(rings, rings[1:]):
        if f <= b[0]:
            t = (f - a[0]) / (b[0] - a[0])
            return tuple(x + (y - x) * t for x, y in zip(a[1:], b[1:]))
    return rings[-1][1:]


def _surf(rings, f, deg):
    """(point, outward normal) on a head loft at `f` forward, `deg` round its section (0 = the head's left side,
    90 = the top, 180 = right, -90 = under), in the head frame."""
    a, b, n, x, y = _ring_at(rings, f)
    t = math.radians(deg)
    c, sn = math.cos(t), math.sin(t)
    px = x + a * math.copysign(abs(c) ** (2 / n), c)
    py = y + b * math.copysign(abs(sn) ** (2 / n), sn)
    nx = math.copysign(abs(c) ** (2 * (n - 1) / n), c) / max(a, 1e-4)
    ny = math.copysign(abs(sn) ** (2 * (n - 1) / n), sn) / max(b, 1e-4)
    return Vector((f, px, py)), Vector((0, nx, ny)).normalized()


def _top(rings, f, lat):
    """(point, normal) on the top of a head loft at `f` forward and `lat` to the left."""
    a = _ring_at(rings, f)[0]
    n = _ring_at(rings, f)[2]
    c = min(.999, abs(lat) / a) ** (n / 2)
    deg = math.degrees(math.acos(c))
    return _surf(rings, f, deg if lat >= 0 else 180 - deg)


def viper_head(L):
    """A viper's head in the head frame (x forward, y left, z up), as {tag: bmeshes} with "" the ochre housing and "Eye"
    the lenses, and the point at the back where the cable plugs in. The flat triangular skull, widest at the jaw
    hinges, is the housing: two plate seams across it (behind the crown and before the snout), a raised crown plate,
    keeled scales behind it. Under it a narrower dark lower jaw hangs a little open — a dark mouth inside, two pale
    fangs in the gap, pale belly scutes under the chin — on a brass hinge pin each side. A big bulging lens on each side
    in a brass bezel under a brass brow plate, a dark stripe from the eye back to the hinge, a dark V on the crown and a
    dark blotch at the nape, dark nostrils and heat pits on the snout, a brass collar at the back with rivets on the
    seam before it."""
    T = {"": [], "Dark": [], "Pale": [], "Brass": [], "Eye": []}
    skull = s.loft(SKULL, seg=14)
    s.groove(skull, "Z", -.049, width=.004, depth=.0016)
    s.groove(skull, "Z", .034, width=.0035, depth=.0012)
    jaw = s.loft(JAW, seg=12)
    mouth = s.loft([(-.046, .02, .01, 2.4, 0, -.012), (.0, .019, .01, 2.4, 0, -.014), (.044, .011, .008, 2.2, 0, -.018),
                    (.052, 0, 0, 2, 0, -.018)], seg=10)
    belly = [(-.058, 0, 0, 2, 0, -.031)]
    for i in range(11):
        f = -.052 + i * .0104
        a, b, n, x, y = _ring_at(JAW, f)
        belly.append((f, a * .4, .0042 if i % 2 == 0 else .0022, 4, 0, y - b + .0016))
    belly.append((.062, 0, 0, 2, 0, -.039))
    lofts = {"": [skull], "Dark": [jaw, mouth], "Pale": [s.loft(belly, seg=8)]}
    for tag, bms in lofts.items():
        _turn(bms, _HEAD)
        T[tag] += bms
    lo, hi = _box([skull])
    zc = (lo.z + hi.z) / 2
    # crown plate and keeled scales (ochre, raised from the skull)
    p, nr = _top(SKULL, .008, 0)
    T[""].append(_pebble(p, (.021, .013, .0042), up=nr, seg=6))
    for f, lat in ((-.034, 0),):
        p, nr = _top(SKULL, f, lat)
        T[""].append(_pebble(p, (.0062, .0042, .0026), up=nr))
    for sy in (1, -1):
        side = lambda deg: deg if sy > 0 else 180 - deg  # noqa: E731
        # the lens in its bezel, under the brow
        p, nr = _surf(SKULL, .006, side(2))
        T["Eye"].append(_pebble(p - nr * .002, (.017, .0145, .0135), up=nr, seg=10, smooth=True))
        T["Dark"].append(_pebble(p + nr * .011, (.0021, .0088, .0016), up=nr))                 # the slit pupil
        T["Brass"].append(_point(ring(.0115, .0162, -.0024, .0024, seg=10), p + nr * .0032, nr))
        p, nr = _surf(SKULL, -.004, side(52))
        T["Brass"].append(_pebble(p, (.025, .0085, .0052), fwd=(1, sy * .15, 0), up=nr, seg=8))
        # the dark stripe from behind the eye to the hinge, the hinge pin
        p0, _ = _surf(SKULL, -.014, side(6))
        p1, _ = _surf(SKULL, -.042, side(-16))
        pm, nm = _surf(SKULL, -.028, side(-5))
        T["Dark"].append(_pebble(pm, ((p0 - p1).length / 2 + .003, .0048, .003), fwd=p0 - p1, up=nm))
        p, nr = _surf(SKULL, -.046, side(-34))
        T["Brass"].append(_point(s.lathe([(.0072, -.004), (.0072, .0016), (.0048, .0034), (0, .004)], seg=6), p, nr))
        # the dark V on the crown, arm by arm
        pa, _ = _top(SKULL, .046, sy * .002)
        pb, _ = _top(SKULL, -.02, sy * .027)
        pm, nm = _top(SKULL, .013, sy * .0145)
        T["Dark"].append(_pebble(pm, ((pa - pb).length / 2, .0052, .0028), fwd=pa - pb, up=nm))
        # nostril, heat pit, fang
        p, nr = _surf(SKULL, .065, side(28))
        T["Dark"].append(_pebble(p, (.0036, .003, .0026), up=nr))
        p, nr = _surf(SKULL, .045, side(-2))
        T["Dark"].append(_pebble(p, (.0042, .0034, .0028), up=nr))
        a, b, n, x, y = _ring_at(SKULL, .056)
        base = Vector((.056, sy * .0095, y - b + .004))
        T["Pale"] += L.cone(base, base + Vector((-.006, sy * .002, -.024)), .0036, seg=6)
    # the dark blotch at the nape, the rivets behind the seam, the brass collar at the back
    p, nr = _top(SKULL, -.062, 0)
    T["Dark"].append(_pebble(p, (.0085, .0075, .0028), up=nr))
    for deg in (50, 90, 130):
        p, nr = _surf(SKULL, -.056, deg)
        T["Brass"].append(_stud(p, nr, .0031))
    col = ring(.011, .0245, -.0065, .0065, seg=12)
    _turn([col], _HEAD)
    back = Vector((-.075, 0, zc))
    T["Brass"].append(_move([col], back)[0])
    for bms in T.values():                   # (built at 1:1, grown so the head reads from across a room)
        for bm in bms:
            bmesh.ops.scale(bm, vec=Vector((HEAD_SCALE,) * 3), verts=bm.verts)
    return T, back * HEAD_SCALE


def _heading(pitch, yaw):
    return V((math.cos(pitch) * math.cos(yaw), math.cos(pitch) * math.sin(yaw), -math.sin(pitch)))


def _neck_path(sock, yaw0, yaw1, c9, wave, n=90):
    """The cable's rest curve from the socket to the last segment's centre, drawn by its heading, which eases from the
    socket's (NECK_PITCH below level, out along yaw0) to the look (level, yaw1) with no kink at either end: a bump in
    the pitch (the cable dives and levels out again before the head, like a hanging snake), a bump in the yaw (the
    sideways sweep) and a sideways S (wave). The length and both bumps are solved so the curve ends exactly at c9 —
    the turning is spread along the whole cable, so no two segments meet at a sharp angle."""
    def draw(x):
        length, dive, sweep = x
        p = sock.copy()
        pts = [p.copy()]
        for i in range(n):
            u = (i + .5) / n
            ease, bump = u * u * (3 - 2 * u), 16 * u * u * (1 - u) ** 2
            pitch = NECK_PITCH * (1 - ease) + dive * bump
            yaw = yaw0 * (1 - ease) + yaw1 * ease + sweep * bump + wave * 100 * u * u * (1 - u) ** 2 * (u - .5)
            p = p + _heading(pitch, yaw) * (length / n)
            pts.append(p.copy())
        return pts

    x = [(c9 - sock).length * 1.25, 0.0, 0.0]
    for _ in range(30):
        err = draw(x)[-1] - c9
        if err.length < 1e-7:
            break
        cols = []
        for j in range(3):
            y = list(x)
            y[j] += 1e-5
            cols.append((draw(y)[-1] - c9 - err) / 1e-5)
        jac = Matrix((cols[0], cols[1], cols[2])).transposed()
        dx = jac.inverted() @ err
        for _ in range(12):                  # (damped: a full Newton step can overshoot into a loop)
            y = [a - b for a, b in zip(x, dx)]
            if (draw(y)[-1] - c9).length < err.length:
                break
            dx = dx * .5
        x = y
    return draw(x)


def _hub(L, P):
    """The nest: a gunmetal mount plate with six brass bolts, a dark gasket, the gunmetal shell parted by two seams
    round it, a ring of brass rivets, a dark ribbed cap at the bottom with a brass
    boss."""
    P.add("Body", [s.lathe([(0, -.016), (.088, -.016), (.108, -.013), (.115, -.007), (.115, 0), (0, 0)], seg=32)])
    for i in range(6):
        a = i * math.tau / 6 + math.pi / 6
        P.add("Body_Brass", [_point(s.lathe([(.0075, -.004), (.0075, .004), (.005, .0065), (0, .0072)], seg=6),
                                    (math.cos(a) * .097, math.sin(a) * .097, -.0145), (0, 0, -1))])
    P.add("Body_Dark", [s.lathe([(0, -.03), (.066, -.03), (.071, -.025), (.071, -.018), (.064, -.0135), (0, -.0135)],
                                seg=20)])
    shell = s.lathe([(r, z) for r, z in HUB], seg=24)
    s.groove(shell, "Z", -.037, width=.005, depth=.0018)
    s.groove(shell, "Z", -.124, width=.005, depth=.0018)
    P.add("Body", [shell])

    def hub_r(z):
        for (r0, z0), (r1, z1) in zip(HUB[1:], HUB[2:]):
            if z1 <= z <= z0:
                return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
        return .05

    def hub_n(z):
        dz = .004
        dr = hub_r(z - dz) - hub_r(z + dz)
        return V((2 * dz, 0, dr)).normalized()     # outward normal in the (radial, z) plane, radial as x

    for i in range(8):                               # rivets under the lower seam
        a = math.pi / 8 + i * math.pi / 4
        u = V((math.cos(a), math.sin(a), 0))
        z = -.142
        nz = hub_n(z)
        P.add("Body_Brass", [_stud(u * hub_r(z) + V((0, 0, z)), u * nz.x + V((0, 0, nz.z)), .0042)])
    P.add("Body_Dark", [s.lathe([(0, -.172), (.062, -.172), (.06, -.178), (.053, -.181), (.053, -.187), (.046, -.19),
                                 (.046, -.196), (.036, -.2), (.021, -.204), (0, -.205)], seg=16)])
    P.add("Body_Brass", [s.lathe([(0, -.2), (.016, -.2), (.016, -.21), (.011, -.217), (0, -.219)], seg=12)])


def sensor_motion(L):
    """A nest of four mechanical vipers hanging from the ceiling: a gunmetal hub on a mount plate and from brass socket
    collars round its waist four armoured cables, banded ochre and black with a brass rim at every joint, that fan out
    each in its own quarter, swing to one side, dip under their heads and rise level into flat triangular viper heads
    (ochre skull, dark jaw, pale belly scutes and fangs, brass brows and bezels round big glowing lenses). Two heads hang
    higher, two lower, each turned 20 deg off its spoke to its own side.
    Contract: origin = the ceiling attach point, all below z = 0, within r 0.4. Body* = the hub (still).
    AccentCam{n} = head n's ochre skull (the game turns the head about its bounding box centre); AccentCam{n}_<Tag> =
    the head's details, EyeCam{n} = its two lenses (they turn with it). AccentNeck{n}_{k}[_Tag], k = 0..9 from the hub
    to the head = the cable's segments, each a ribbed sleeve with a brass rim round its mouth that the next one's tail
    slides into; the game moves each about its own centre along a curve. Segment 9's centre lies on the head's look
    axis behind it, so head centre minus segment 9's centre is the rest look direction (level)."""
    P = Parts()
    _hub(L, P)
    for n in range(4):
        sp = Euler((0, 0, n * math.pi / 2), "XYZ").to_matrix()
        dist, zh, yaw = VIPER_AT[n]
        yawm = Euler((0, 0, n * math.pi / 2 + math.radians(yaw)), "XYZ").to_matrix()
        look = yawm @ V((1, 0, 0))
        T, back = viper_head(L)
        allb = [bm for bms in T.values() for bm in bms]
        _turn(allb, yawm)
        back = yawm @ back
        c = sp @ V((dist, 0, zh))
        shift = c - _centre(T[""])           # the game turns the head about the skull's bounding box centre
        _move(allb, shift)
        back = back + shift
        # the socket in the hub's waist: a brass collar round a dark rubber boot
        sigma = 1 if yaw > 0 else -1
        yaw0 = n * math.pi / 2 - sigma * NECK_SWING
        yaw1 = n * math.pi / 2 + math.radians(yaw)
        sock = V((math.cos(yaw0) * SOCKET[0], math.sin(yaw0) * SOCKET[0], SOCKET[1]))
        sd = _heading(NECK_PITCH, yaw0)
        P.add("Body_Brass", [_point(ring(.0205, .0335, -.011, .011, seg=10), sock + sd * .002, sd)])
        P.add("Body_Dark", [_point(s.lathe([(.027, -.03), (.027, .0), (.0235, .011), (.0215, .015)], seg=10), sock, sd)])
        # the cable: segments evenly along the rest curve; the last one's centre on the look axis behind the head
        step = .04
        for _ in range(5):
            hl = .8 * step
            c9 = c - look * ((c - back).dot(look) + hl - .013)
            inv = sp.inverted()                 # (solved in the spoke's frame: the same curve for all four)
            spoke = n * math.pi / 2
            pts = [sp @ q for q in _neck_path(inv @ sock, yaw0 - spoke, yaw1 - spoke, inv @ c9, sigma * NECK_WAVE)]
            a0 = hl * .55
            step = (_length(pts) - a0) / (NECK_K - 1)
        for k in range(NECK_K):
            q, d = (c9, look) if k == NECK_K - 1 else _along(pts, a0 + k * step)
            r = NECK_R[0] + (NECK_R[1] - NECK_R[0]) * k / (NECK_K - 1)
            # a ribbed sleeve: a narrow tail (into the previous one's mouth), a rib, a flared mouth
            sleeve = s.lathe([(r * .8, -hl), (r * .86, -hl * .6), (r, -hl * .42), (r * .9, -hl * .12), (r, hl * .18),
                              (r * 1.04, hl * .6), (r * 1.04, hl)], seg=8)
            rim = ring(r * .96, r * 1.17, hl * .64, hl * .94, seg=8)
            seg_bms = [align(sleeve, q - d * hl, q + d * hl)]
            up = V((0, 0, 1)) - d * d.z
            up.normalize()
            out = (d.cross(up) * (1 if k % 2 else -1) * .9 + up * .45).normalized()
            diamond = _pebble(q + out * r * .93 - d * hl * .05, (hl * .55, r * .62, r * .3), fwd=d, up=out, seg=4)
            if k < NECK_K - 1:                  # (the last one's rim is the head's own collar)
                seg_bms.append(align(rim, q - d * hl, q + d * hl))
            if k == NECK_K - 1:                 # its bounding box centre exactly on the look axis
                off = _centre(seg_bms + [diamond]) - c
                _move(seg_bms + [diamond], -(off - look * off.dot(look)))
            P.add(f"AccentNeck{n}_{k}", [seg_bms[0]])
            P.add(f"AccentNeck{n}_{k}_Dark", [diamond])
            P.add(f"AccentNeck{n}_{k}_Brass", seg_bms[1:])
        P.add(f"AccentCam{n}", T[""])
        for tag in ("Dark", "Pale", "Brass"):
            P.add(f"AccentCam{n}_{tag}", T[tag])
        P.add(f"EyeCam{n}", T["Eye"])
    return P


# =========================================================================== pressure plate

def plate(L):
    """A flat mimic lying in the doorway: a hide with a ridged spine, two big glowing slit eyes, and its whole edge one
    shut jaw — an outer and an inner lip meeting along a glowing wavy seam. Contract: 1.1 x 1.1, at most 2 cm high."""
    P = Parts()
    S = 1.1
    P.add("Body", L.box((S - .1, S - .1, .01), (0, 0, .005), r=.004))
    for k in range(5):                                                                                       # spine
        y = .34 - k * .1
        P.add("Body", [s.rbox((.09 - k * .008, .07, .005), (0, y, .0115), r=.002, seg=1, rot=(0, 0, math.pi / 4))])
    # the jaw: two rounded lips, a wavy glowing seam between them
    def frame(half_out, half_in, z1, role):
        out = []
        w = half_out - half_in
        for k in range(4):
            length = 2 * half_out if k % 2 == 0 else 2 * half_in
            out.append(s.place(s.rbox((length, w, z1), (0, (half_out + half_in) / 2, z1 / 2 + .0005), r=.004, seg=1),
                               rot=(0, 0, k * math.pi / 2)))
        P.add(role, out)
    frame(S / 2, S / 2 - .035, .014, "Accent")                                                                # outer lip
    frame(S / 2 - .065, S / 2 - .1, .013, "Accent")                                                           # inner lip
    e = S / 2 - .05
    seam = []
    m = 64
    for k in range(m + 1):
        t = k / m * 4                       # around the square, one side per unit
        side, f = int(t) % 4, t - int(t)
        along = -e + 2 * e * f
        off = .014 * math.sin(f * math.pi * 14)
        x, y = [(along, e + off), (e + off, -along), (-along, -e - off), (-e - off, along)][side]
        seam.append((x, y, .0115))
    P.add("Eye", [s.tube(seam, .008, res=1, segments_per=1)])
    for sx in (-1, 1):                                                                                     # shut eyes
        c = (sx * .17, -.15, .0)
        P.add("Accent", L.ellipsoid((c[0], c[1], .009), (.16, .055, .007), seg=16))
        P.add("Eye", L.ellipsoid((c[0], c[1], .0115), (.15, .032, .007), seg=16))
    return P


# =========================================================================== laser emitter

def laser_emitter(L):
    """A spine column, 1.6 m, tapering and bending slightly: vertebrae with big asymmetric processes and broken ribs,
    a glowing eye per vertebra on the beam side, a glowing cap on top.
    Contract: a 0.12 wide post; the emitter on the -y face, z 0.15..1.55."""
    P = Parts()
    P.add("Body", L.lathe([(0, 0), (.08, 0), (.082, .02), (.062, .06), (.05, .1), (0, .1)], seg=16))               # foot
    n = 8
    z0, z1 = .1, 1.52
    step = (z1 - z0) / n

    def bend(z):
        return .012 * math.sin(z / 1.6 * math.tau)

    cord = []
    for k in range(n):
        z = z0 + (k + .5) * step
        x = bend(z)
        r = .058 - .014 * k / (n - 1)
        P.add("Body", L.lathe([(0, -step * .42), (r * .8, -step * .42), (r, -step * .3), (r * .85, 0), (r, step * .3),
                               (r * .8, step * .42), (0, step * .42)], loc=(x, 0, z), seg=12))           # centrum
        P.add("Body", L.claw((x, .03, z + .03), (x, .14 + .03 * (k % 2), z - .12), .028, bend=(0, .03, .02), seg=6))  # spinous
        side = 1 if k % 2 else -1
        P.add("Body", L.claw((x + side * .03, .02, z + .01), (x + side * (.1 if k % 3 else .13), .07, z - .1), .022,
                             bend=(side * .03, .0, .02), seg=6))                                         # rib
        P.add("Body", L.cone((x - side * .035, .01, z), (x - side * .07, .02, z - .03), .018, seg=6))     # short process
        if k < n - 1:
            P.add("Body", L.cyl(r * 1.1, .045, (bend(z0 + (k + 1) * step), 0, z0 + (k + 1) * step), seg=12))  # disc
        P.add("Eye", L.eyes([(x, -r * .8, z)], .022, seg=8))                                          # emitter eyes
        cord.append((x, -r * .75, z))
    P.add("Eye", [s.tube([(bend(.15), -.05, .15)] + cord + [(bend(1.55), -.04, 1.55)], .009, res=1, segments_per=3)])
    P.add("Body", L.ellipsoid((bend(1.56), 0, 1.555), (.055, .06, .04), seg=16))                                # cap
    P.add("Eye", L.ellipsoid((bend(1.56), 0, 1.585), (.03, .03, .014), seg=12))
    return P


DESIGNS = {
    "robot_drone": drone, "robot_turret": turret, "robot_vacuum": vacuum,
    "security_camera": security_camera, "sensor_lidar": lidar, "sensor_pir": pir, "sensor_plate": plate,
    "sensor_motion": sensor_motion,
    "laser_emitter": laser_emitter,
}
