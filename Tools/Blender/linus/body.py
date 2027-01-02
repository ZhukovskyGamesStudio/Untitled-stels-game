"""Linus's body without his fur: a raccoon by its anatomy, as one distance field (humanlib.sdf).

Measures: a large raccoon is 62 cm from nose to rump, 30 cm at the shoulder and 36 cm at the rump, its skull 12 cm, hind foot 12.5 cm, tail
26 cm. Linus is 1.28 of that (he carries the team's loot). What makes one: the back rises to the rump, the head hangs a little low before it;
a broad skull with a short narrow muzzle; round ears set wide; thin wrists and long bare hands, five fingers each; the hind foot on its heel.

What makes him dear to people is a young animal's: a large head with a broad round forehead, full cheeks, a short blunt muzzle with a large wet nose,
large eyes low in the face that look at you, a plump body close to the floor on short thick legs (`kit`, 0 … 1).

Blender: -y is his front, z up, metres, the paws on z = 0. `Shape` holds a build and a stance. The trunk, its neck and his load have a frame of
their own (`to_trunk`): standing it is the world's, sitting up it is turned about the rump. All but the tail and the head's turn is symmetric."""
import math

import numpy as np

from humanlib import sdf
from humanlib.sdf import chain, cone, ell, smax, smin


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def fingers(at, way, down, long_, spread, thick, curl=(-11, 50)):
    """Five fingers off a palm, going `way`, the palm looking `down`: root, the middle joint, the tip, the claw's end, the girth."""
    way, down = unit(np.asarray(way, float)), np.asarray(down, float)
    down = unit(down - way * (way @ down))
    side, out = np.cross(down, way), []
    for i, a in enumerate(spread):
        a = math.radians(a)
        d = way * math.cos(a) + side * math.sin(a)
        L = long_ * (1.0, 1.13, 1.18, 1.10, 0.92)[i]
        a1, a2 = (d * math.cos(math.radians(c)) + down * math.sin(math.radians(c)) for c in curl)
        root = at + d * 0.013
        mid = root + a1 * L * 0.5
        tip = mid + a2 * L * 0.5
        out.append((root, mid, tip, tip + unit(a2 * 0.6 + d * 0.8) * 0.0095, thick))
    return out


# the stances: (the trunk's turn in degrees and where its middle goes, arm, palm with its way and the side it looks to, the fingers' curl, leg, sole, tail, head)
STAND = dict(turn=0.0, to=(0, 0.150, 0.290),
             fore=[(0.064, -0.172, 0.250, 0.046), (0.084, -0.106, 0.172, 0.0310), (0.0845, -0.126, 0.110, 0.0255), (0.086, -0.146, 0.054, 0.0180), (0.0878, -0.160, 0.024, 0.0150)],
             palm=(0.0885, -0.170, 0.0165), hand=((0, -1, 0), (0, 0, -1)), curl=(-11, 50),
             hind=[(0.060, 0.165, 0.305, 0.070), (0.102, 0.075, 0.195, 0.052), (0.099, 0.128, 0.128, 0.035), (0.095, 0.176, 0.074, 0.0235)], sole=(0.0960, 0.092, 0.0165),
             tail=[(0, 0.222, 0.300, 0.046), (0, 0.305, 0.250, 0.036), (0, 0.390, 0.222, 0.027), (0, 0.480, 0.226, 0.024), (0, 0.560, 0.258, 0.015)],
             head=(0, -0.292, 0.398), look=(0, 0, 0), lo=(-0.22, -0.60, -0.012), hi=(0.22, 0.66, 0.70))
# up on his rump, leaning in: one hand (his right, -x) held out with what he brings, palm up; the other at his breast
SIT = dict(turn=-50.0, to=(0, 0.150, 0.122),
           fore=[(0.066, -0.086, 0.335, 0.046), (0.112, -0.160, 0.290, 0.0310), (0.110, -0.212, 0.322, 0.0255), (0.103, -0.262, 0.362, 0.0180), (0.100, -0.280, 0.373, 0.0150)],
           palm=(0.0975, -0.296, 0.381), hand=((-0.10, -0.97, 0.10), (0, 0.1, 1)), curl=(40, 84),
           other=dict(fore=[(0.066, -0.086, 0.335, 0.046), (0.122, -0.092, 0.248, 0.0310), (0.104, -0.136, 0.258, 0.0255), (0.078, -0.178, 0.256, 0.0180), (0.067, -0.189, 0.258, 0.0150)],
                      palm=(0.0530, -0.196, 0.261), hand=((-0.94, -0.06, 0.22), (0.05, 1, 0.1)), curl=(6, 26)),
           hind=[(0.062, 0.140, 0.130, 0.074), (0.126, -0.012, 0.142, 0.054), (0.124, 0.040, 0.080, 0.038), (0.118, 0.066, 0.040, 0.0240)], sole=(0.1240, -0.032, 0.0165),
           tail=[(0, 0.205, 0.074, 0.046), (-0.030, 0.292, 0.046, 0.036), (-0.120, 0.335, 0.036, 0.029), (-0.215, 0.300, 0.034, 0.025), (-0.285, 0.215, 0.034, 0.015)],
           head=(0, -0.100, 0.500), look=(0, 0, 0), lo=(-0.36, -0.42, -0.012), hi=(0.22, 0.42, 0.78))

EYE = np.array((0.0285, -0.0590, 0.0060))
BALL = 0.0118
NOSE = np.array((0.0, -0.1335, -0.0185))
EAR = np.array((0.0520, 0.0150, 0.0370))
CUP = np.array((0.0262, 0.0105, 0.0305))                               # an ear's half-width, half-depth, half-height
SPINE = [(0, -0.165, 0.318, 0.070), (0, -0.05, 0.345, 0.078), (0, 0.08, 0.368, 0.084), (0, 0.190, 0.328, 0.068)]
MIDDLE = np.array((0, 0.150, 0.290))


class Shape:
    """`head`: the head against the body (1 true), `eye`: the eyes against the head, `muzzle`: its length, `ear`: the ears, `kit`: how much
    of a young animal he is; `lid`: how far the upper lids hang down, metres at head = 1; `stance`: where his limbs are; `look`: the head's (pitch up, yaw, tilt) in degrees."""

    def __init__(self, head=1.0, eye=1.0, muzzle=1.0, ear=1.0, pitch=-14.0, kit=0.0, lid=0.0, stance=STAND, look=None):
        self.lid = lid
        self.head, self.eye, self.muzzle, self.ear, self.kit, self.stance = head, eye, muzzle, ear, kit, stance
        up, yaw, tilt = (math.radians(a) for a in (look or stance["look"]))
        self.turn = sdf.rot_z(yaw) @ sdf.rot_x(math.radians(-pitch) - up) @ sdf.rot_y(tilt)
        grow = head - 1
        self.at = np.array(stance["head"]) + ((0, -0.05 * grow, 0.10 * grow) if stance is STAND else (0, -0.03 * grow, 0.13 * grow))
        self.back, self.to = sdf.rot_x(math.radians(stance["turn"])), np.array(stance["to"])
        if stance is STAND:                                             # (he carries his head high: it leads, not the load)
            self.at = self.at + np.array((0, 0.014, 0.040)) * kit
        self.hind, self.tail = list(stance["hind"]), list(stance["tail"])
        self.hind = [(x, y, z, r * (1 + 0.16 * kit)) for x, y, z, r in self.hind]
        self.tail = [(x, y, z, r * (1 + 0.20 * kit)) for x, y, z, r in self.tail]
        # the arms, each in the x > 0 half: (its side, its line, the palm, the way it points, the way it looks, the fingers)
        self.arms = []
        for sign, a in ((-1, stance), (1, stance.get("other", stance))):
            way, down = (unit(np.array(d, float)) for d in a["hand"])
            down = unit(down - way * (way @ down))
            palm = np.array(a["palm"])
            line = [(x, y, z, r * (1 + 0.16 * kit)) for x, y, z, r in a["fore"]]
            self.arms.append((sign, line, palm, way, down, fingers(palm, way, down, 0.036, (-38, -17, 0, 17, 40), 0.0060, a["curl"])))
        self.sole = np.array(stance["sole"])
        self.foot = fingers(self.sole, (0, -1, 0), (0, 0, -1), 0.028, (-30, -13, 1, 15, 32), 0.0076)
        self.lo, self.hi = stance["lo"], stance["hi"]
        self.even = look is None or (yaw == 0 and tilt == 0)            # (a head turned or tilted is no mirror of itself)
        self.even &= all(a[0] == 0 for a in stance["tail"]) and "other" not in stance and not kit
        k = kit                                                         # a kit's eyes lie lower and look more ahead
        self.eye_at = EYE + np.array((0.0018, -0.0005, -0.0050)) * k
        self.eye_way = unit(np.array((0.50 - 0.13 * k, -0.84, 0.13 - 0.05 * k)))
        self.ear_at = EAR + np.array((0.0085, 0.0010, -0.0080)) * k     # … his ears stand at the corners of his head, leaning out
        self.ear_out = (24 + 16 * k, 32 + 16 * k)                       # (degrees: the left, the right)
        self.pad = np.array((0.0118, 0.0088, 0.0092)) * (1 + 0.20 * k)  # … his nose large for his face: its half-width, half-depth, half-height

    # the head's own frame: x aside, -y forward, z up, metres at head = 1
    def to_head(self, p):
        return ((p - self.at) @ self.turn) / self.head

    def from_head(self, q):
        return (np.asarray(q, float) * self.head) @ self.turn.T + self.at

    def way(self, d):
        return np.asarray(d, float) @ self.turn.T

    def to_trunk(self, p):
        return (p - self.to) @ self.back + MIDDLE

    def from_trunk(self, q):
        return (np.asarray(q, float) - MIDDLE) @ self.back.T + self.to


DEAR = dict(head=1.30, eye=1.08, muzzle=0.86, ear=1.06, pitch=-5.0, kit=1.0, lid=-0.0005)


def lip_line(s, y, z):
    """How high over the line of the mouth (the muzzle's own y): level in front, its corners a little up."""
    return z + 0.0385 + 0.10 * (y + 0.11) - (0.0030 + 0.0065 * s.kit) * np.clip((y + 0.108) / 0.045, 0, 1) ** 2


def slit_of(s):
    """An open eye's measures, metres at head = 1: its half-width, and how far the upper and the lower lid are from the middle."""
    k = s.kit
    return 0.0098 * s.eye, (0.0070 - s.lid) * s.eye, (0.0078 - 0.0008 * k) * s.eye


def eye_axes(s):
    side = unit(np.cross(np.array((0, 0, 1.0)), s.eye_way))
    return side, np.cross(s.eye_way, side)


def slit(s, e):
    """How far from the eye's middle a point is (e: from the ball's middle, the x > 0 side): 1 on the lids' edge."""
    wide, high, low = slit_of(s)
    side, up = eye_axes(s)
    w = e @ up
    return np.hypot((e @ side) / wide, w / np.where(w > 0, high, low))


def ear_middle(out):
    """An ear's middle from its root, leaning out by so many degrees."""
    return sdf.rot_y(math.radians(out)) @ np.array((0, 0, 0.0145))


def in_ear(s, h):
    """Points of the head's frame as an ear sees them, the x > 0 one (the mean of the two): across it, through it, up it; its middle 0, its rim at 1."""
    out = sum(s.ear_out) / 2
    a = (np.c_[np.abs(h[:, 0]), h[:, 1:]] - s.ear_at) / s.ear
    return (a - ear_middle(out)) @ sdf.rot_y(math.radians(out)) / CUP


def head_field(s, p):
    """The skull's skin with the ears; the eyes' places open."""
    k = s.kit
    p = s.to_head(p)
    q = p.copy()
    q[:, 0] = np.abs(q[:, 0])
    m = p.copy()
    m[:, 1] = np.where(p[:, 1] < -0.045, -0.045 + (p[:, 1] + 0.045) / s.muzzle, p[:, 1])                 # (a shorter muzzle)
    mq = m.copy()
    mq[:, 0] = np.abs(m[:, 0])
    d = ell(p, (0, 0.004, 0.000), (0.056, 0.060, 0.047))
    d = smin(d, ell(p, (0, -0.030, 0.007), (0.043, 0.046, 0.036)), 0.030)
    if k:
        d = smin(d, ell(p, (0, -0.014, 0.011), (0.054 * k, 0.047 * k, 0.038 * k)), 0.024)                 # a kit's forehead: broad and round
    d = smin(d, ell(q, (0.038 + 0.005 * k, -0.024 + 0.006 * k, -0.018), (0.031 + 0.003 * k, 0.042, 0.027 + 0.002 * k)), 0.026)     # cheekbones
    d = smin(d, ell(q, (0.030 + 0.012 * k, 0.004 - 0.010 * k, -0.032 + 0.004 * k), (0.030 + 0.006 * k, 0.042, 0.026 + 0.004 * k)), 0.026)     # the jaws' muscles, a kit's broad cheeks
    snout = cone(m, (0, -0.052, -0.013 - 0.003 * k), (0, -0.112, -0.0225 - 0.002 * k), 0.0305, 0.0165 + 0.0035 * k)
    snout = smin(snout, ell(mq, (0.0095 + 0.0015 * k, -0.113, -0.0290), (0.0125 + 0.0025 * k, 0.0190, 0.0115 + 0.0015 * k)), 0.010)           # the whiskers' pads
    d = smin(d, snout, 0.024)
    jaw = cone(m, (0, -0.030, -0.040), (0, -0.104, -0.0415), 0.0200, 0.0088)
    lips = np.abs(lip_line(s, m[:, 1], m[:, 2])) - 0.0007
    d = smin(d, jaw, 0.008)
    d = smax(d, -smax(smax(d + 0.0038, lips, 0.0015), m[:, 1] + 0.058, 0.004), 0.0016)                    # the mouth's line
    z = s.pad[0] / 0.0118
    o = lambda a: NOSE + np.array(a, float) * z
    n = ell(m, NOSE, s.pad)
    n = smin(n, ell(m, o((0, 0.004, 0.0040)), (0.0095 * z, 0.0090 * z, 0.0060 * z)), 0.004)
    n = smax(n, -ell(mq, o((0.0050, -0.0072, -0.0004)), (0.0026, 0.0048, 0.0030)), 0.0014)
    n = smax(n, -cone(mq, o((0.0056, -0.0060, -0.0012)), o((0.0112, -0.0010, -0.0030)), 0.0017, 0.0010), 0.0012)
    n = smax(n, -cone(m, o((0, -0.0090, -0.003)), o((0, -0.0060, -0.012)), 0.0007), 0.0012)               # the split under it
    d = smin(d, n, 0.0028)
    # the eyes: a hollow with the ball's own place in it; the lids are pieces of their own (`lids`)
    e, b = q - s.eye_at, BALL * s.eye
    d = smax(d, -(np.linalg.norm(e - s.eye_way * 0.013, axis=1) - 0.0125 * s.eye), 0.012)
    d = smin(d, np.linalg.norm(e, axis=1) - (b + 0.0030), 0.0050)
    d = smax(d, -smax((slit(s, e) - 1.24) * 0.0070, -(e @ s.eye_way), 0.001), 0.0014)
    d = smax(d, -(np.linalg.norm(e, axis=1) - (b + 0.0006)), 0.0008)
    # the ears: a round cup, open forward and a little out
    a = (q - s.ear_at) / s.ear
    def ear(out, turn, nick):
        r = sdf.rot_y(math.radians(out)) @ sdf.rot_z(math.radians(turn))
        mid = ear_middle(out)
        cup = ell(a, mid, CUP, rot=r)
        hollow = ell(a, mid + r @ np.array((0, -0.0085, 0.0018)), CUP - (0.0038, -0.0005, 0.0038), rot=r)
        e = smax(cup, -hollow, 0.0025)
        return smax(e, -(np.linalg.norm((a - mid - r @ np.array((0.0200, 0, 0.0225))) @ r * (1, 0.3, 1), axis=1) - 0.0062), 0.0012) if nick else e
    left = ear(s.ear_out[0], 28, False)                                 # his left listens to you, his right, nicked long ago, to the side
    d = smin(d, (np.where(p[:, 0] > 0, left, ear(s.ear_out[1], 50, True)) if k else left) * s.ear, 0.010)
    return d * s.head


def paw(q, part):
    d = None
    for root, mid, tip, claw, th in part:
        c = chain(q, [(*root, th * 1.12), (*mid, th * 0.98), (*tip, th * 0.92)], 0.003)
        c = smin(c, cone(q, tip + unit(mid - tip) * 0.001, claw, 0.0032, 0.0007), 0.0010)
        d = c if d is None else np.minimum(d, c)
    return d


def legs_field(s, p, q):
    fore = None
    for sign, line, palm, way, down, hand in s.arms:
        a = p * (sign, 1, 1)
        one = chain(a, line, 0.020)
        one = smin(one, ell(a, palm, (0.0185, 0.0215, 0.0115), rot=np.stack([np.cross(down, way), way, down], 1)), 0.012)
        one = smin(one, paw(a, hand), 0.006)
        fore = one if fore is None else np.minimum(fore, one)
    hind = chain(q, s.hind, 0.026)
    heel = np.array(s.hind[-1][:3])
    foot = cone(q, heel + (0, 0, -0.006 if heel[2] > 0.06 else -0.012), s.sole + (0, 0.006, 0.006), 0.0215, 0.0205)
    foot = smin(foot, ell(q, s.sole + (0, 0, 0.002), (0.0230, 0.028, 0.0150)), 0.010)
    hind = smin(hind, foot, 0.014)
    return fore, smin(hind, paw(q, s.foot), 0.006)


def trunk_field(s, p):
    k = s.kit
    p = s.to_trunk(p)
    q = p.copy()
    q[:, 0] = np.abs(q[:, 0])
    d = ell(p, (0, -0.070, 0.268 - 0.010 * k), (0.096 + 0.008 * k, 0.160, 0.106 + 0.010 * k))              # the ribs
    d = smin(d, ell(p, (0, 0.060 - 0.008 * k, 0.250 - 0.016 * k), (0.116 + 0.022 * k, 0.150, 0.110 + 0.018 * k)), 0.05)                        # the belly, well fed
    d = smin(d, ell(p, (0, 0.150, 0.290 - 0.012 * k), (0.106 + 0.024 * k, 0.105 + 0.008 * k, 0.106 + 0.014 * k)), 0.05)
    d = smin(d, chain(p, SPINE, 0.03), 0.05)
    d = smin(d, ell(q, (0.060, -0.150, 0.292), (0.036, 0.058, 0.080)), 0.035)                             # the shoulder blades
    d = smin(d, ell(p, (0, -0.200, 0.268), (0.058, 0.058, 0.070)), 0.04)
    return d


def neck_field(s, p):
    return cone(p, s.from_trunk((0, -0.165, 0.312)), s.from_head((0, 0.030, -0.012)), 0.082, 0.060 * s.head ** 0.7)


def parts(s, p):
    """The distances to each part: what a point of the skin belongs to."""
    q = p.copy()
    q[:, 0] = np.abs(q[:, 0])
    fore, hind = legs_field(s, p, q)
    return dict(trunk=trunk_field(s, p), neck=neck_field(s, p), head=head_field(s, p), fore=fore, hind=hind, tail=chain(p, s.tail, 0.02))


def field(s, arms=True):
    """The whole skin; `arms` off: without them (what lies under an arm is hung on the breast itself)."""
    def f(p):
        d = parts(s, p)
        body = smin(d["trunk"], d["neck"], 0.055)
        body = smin(body, d["head"], 0.030)
        body = smin(body, d["hind"], 0.034)
        if arms:
            body = smin(body, d["fore"], 0.034 if s.stance is STAND else 0.024)
        return smin(body, d["tail"], 0.030)
    return f


def eyes(s):
    """The balls: (centre, radius, where they look), his left and right."""
    out = []
    for sign in (1, -1):
        m = np.array((sign, 1, 1))
        out.append((s.from_head(s.eye_at * m), BALL * s.eye * s.head, s.way(s.eye_way * m)))
    return out


def lids(s, shut=0.0, smile=0.0, rings=72):
    """The lids of both eyes: (points, faces, how near to the wet rim 0 … 1) each. A rim turned round the slit's edge, then skin over the ball as far as
    under the fur. The slit is round with a small inner corner, its upper lid lower on the outer side; `shut` 1: the upper lid down on the lower, its skin drawn
    after it over the ball (the edge goes all the way, the skin under the fur stays); `smile` 1: the lower lid pushed up by the cheek (below 0: the eye wide open)."""
    b, k = BALL * s.eye, s.kit
    side, up = eye_axes(s)
    half, high, low = slit_of(s)
    t = np.linspace(0, 2 * math.pi, rings, endpoint=False)
    c, v = np.cos(t), np.sin(t)
    high, low = high * (1 - (0.24 if smile > 0 else 0.13) * smile), low * (1 - (0.42 if smile > 0 else 0.06) * smile)
    wide = half * np.where(c < 0, 1.06, 0.96)                           # (c < 0: towards the nose)
    high = high - 0.08 * wide * np.maximum(c, 0) * k
    # the edge, as a point of the ball's front: a shade pointed at the corners
    x = wide * np.sign(c) * np.abs(c) ** 0.94
    w = np.where(v > 0, high, -low) * np.abs(v) ** 1.12

    def round_ball(w):
        """Points of the edge as (how far round the ball from its front, which way)."""
        flat = np.hypot(x, w)
        return np.arcsin(np.clip(flat / b, 0, 0.98)), np.stack([x, w], 1) / np.maximum(flat, 1e-9)[:, None]

    a0, turn = round_ball(w)
    a1, turn1 = round_ball(np.where(v > 0, w + (-low * np.abs(v) ** 1.12 - w) * shut, w))
    down = a1[:, None] * turn1 - a0[:, None] * turn                     # (where the edge goes, laid flat round the ball's front)
    top = np.clip(v, 0, 1)
    # down the lid: (how far past the edge, how high over the ball)
    steps = [(0.02, -0.0002), (-0.015, 0.0004), (-0.01, 0.0012), (0.035, 0.0019), (0.10, 0.0022), (0.20, 0.0023), (0.30, 0.0018), (0.40, 0.0023), (0.60, 0.0022), (0.85, 0.0012), (1.10, 0.0002)]
    out = []
    for sign in (1, -1):
        rows = []
        for n, (da, h) in enumerate(steps):
            a = a0 + da * (1 if da < 0.3 else 0.75 + 0.25 * top)
            if n > 3:
                h = h + (min(0.0022, h + 0.0006) - h) * shut * top      # (come down, the upper lid is one smooth round)
            r = b + h * s.eye ** 0.5 - (0.0005 * top * (1 - shut) if n == 6 else 0)     # (the fold over the upper lid)
            q = a[:, None] * turn + down * (1 - max(0.0, da - 0.035) / (steps[-1][0] - 0.035))
            a = np.hypot(*q.T)
            turn2 = q / np.maximum(a, 1e-9)[:, None]
            p = s.eye_at + (np.sin(a) * r)[:, None] * (turn2[:, :1] * side + turn2[:, 1:] * up) + (np.cos(a) * r)[:, None] * s.eye_way
            rows.append(s.from_head(p * (sign, 1, 1)))
        P = np.stack(rows, 1)
        m = len(steps)
        i = (np.arange(rings)[:, None] * m + np.arange(m - 1)[None]).ravel()
        F = np.stack([i, i + 1, (i + m + 1) % (rings * m), (i + m) % (rings * m)], 1)
        out.append((P.reshape(-1, 3), F if sign > 0 else F[:, ::-1], np.tile(np.interp(np.arange(m), (0, 3, 5), (1, 1, 0)), rings)))
    return out


def along(p, line):
    """How far down a line of points each point is (0 … 1), and the line's way there."""
    line = np.asarray([a[:3] for a in line], float)
    lens = np.linalg.norm(np.diff(line, axis=0), axis=1)
    best, share, way = np.full(len(p), 9.0), np.zeros(len(p)), np.zeros((len(p), 3))
    for i, (a, b) in enumerate(zip(line, line[1:])):
        d, t = sdf.seg_dist(p, a, b)
        ok = d < best
        best[ok], share[ok] = d[ok], (lens[:i].sum() + t[ok] * lens[i]) / lens.sum()
        way[ok] = unit(b - a)
    return share, way, best
