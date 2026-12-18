"""The body under the clothes: joints (the skeleton's contract), a build, and the anatomy as a distance field.

Blender: x to the figure's left, -y its front, z up; metres. The rest pose is an A-pose (arms 38 degrees off the
body): an arm does not touch the ribs, so the shoulder, the armpit and a sleeve are sculpted and skinned cleanly and
bend well both down to the hips and up to a ladder's rung.
"""
import math
from dataclasses import dataclass

import numpy as np

from . import sdf
from .sdf import cone, ell, smin


def _v(*a):
    return np.array(a, float)


# --------------------------------------------------------------------------- joints

ARM_OUT = math.radians(38)
_ARM = _v(math.sin(ARM_OUT), 0.0, -math.cos(ARM_OUT))                  # down the upper arm
_FORE = _v(0.600, -0.130, -0.789) / np.linalg.norm(_v(0.600, -0.130, -0.789))   # the forearm hangs a little forward

J = {
    "hips": _v(0, 0.005, 0.955), "spine": _v(0, 0.005, 1.07), "chest": _v(0, 0.01, 1.24), "neck": _v(0, 0.025, 1.475),
    "head": _v(0, 0.012, 1.565), "crown": _v(0, 0.0, 1.79),
    "clavicle": _v(0.03, 0.02, 1.450), "shoulder": _v(0.165, 0.02, 1.440),
    "hip": _v(0.092, 0.005, 0.925), "knee": _v(0.098, -0.01, 0.50), "ankle": _v(0.10, 0.02, 0.085),
    "ball": _v(0.105, -0.105, 0.02), "toe": _v(0.108, -0.185, 0.02),
}
J["elbow"] = J["shoulder"] + _ARM * 0.285 + _v(0, 0.012, 0)
J["wrist"] = J["elbow"] + _FORE * 0.255
J["knuckle"] = J["wrist"] + _FORE * 0.095
J["fingertip"] = J["knuckle"] + _FORE * 0.09

# the hand's frame: along the fingers, the palm's normal (towards the thigh), the thumb's side (to the front)
HAND_D = _FORE
HAND_N = _v(-1.0, 0.0, 0.0) - HAND_D * (_v(-1.0, 0.0, 0.0) @ HAND_D)    # the palm faces the body (-x for the left hand)
HAND_N /= np.linalg.norm(HAND_N)
HAND_T = np.cross(HAND_N, HAND_D)                                       # the thumb's side: the front
if HAND_T[1] > 0:
    HAND_T = -HAND_T


def shoulder_at(b=None):
    """Where the arm's joint is in the geometry for a build — the skeleton's own (J["shoulder"]), whatever the build:
    one skeleton plays every look (the game's shapes move the skin, never the bones), so an arm sculpted round a joint
    that a broad build moved out by 2.5 cm turned about a point inside its deltoid and wrung the shoulder into a shell
    (TZ 5.1). A broader build's shoulders are its girdle's breadth and its deltoid's bulk round the same joint
    (trunk.trunk, arm.upper_arm `broad`). Every field, weight rule and cloth collider that needs the joint reads it here."""
    return np.array(J["shoulder"], float)


def side(p, s):
    """A joint of the left side on side s (+1 left, -1 right)."""
    return _v(p[0] * s, p[1], p[2])


@dataclass
class Build:
    """How one person differs from the next: breadths and girths as multipliers (the joints stay where they are, so
    every figure plays the same takes)."""
    shoulders: float = 1.0      # the breadth of the shoulder girdle and the deltoids
    chest: float = 1.0          # the rib cage
    waist: float = 1.0          # the waist's girth
    belly: float = 0.0          # metres of belly in front
    hips: float = 1.0           # pelvis and seat
    limbs: float = 1.0          # the girth of arms and legs
    neck: float = 1.0
    bust: float = 0.0           # metres of bust (a woman's chest)
    soft: float = 0.0           # 0 lean and defined … 1 soft: muscles melt into each other


# The production builds of the four departments' people (the presets the game's editor starts from: human.py writes
# them into human_base.json through morph.presets) and of the base. Every stand reads these — no copies (a stand's own
# copy drifted from what the game has: a slimmer neck, a smaller belly).
BUILDS = {
    "backend": Build(shoulders=0.97, chest=0.95, waist=0.93, limbs=0.92),
    "qa": Build(shoulders=0.88, chest=0.88, waist=0.80, hips=1.10, limbs=0.86, neck=0.90, bust=0.008, soft=0.6),
    "sysadmin": Build(shoulders=1.08, chest=1.10, waist=1.28, belly=0.065, hips=1.10, limbs=1.14, neck=1.12, soft=0.7),
    "designer": Build(shoulders=0.87, chest=0.86, waist=0.76, hips=1.05, limbs=0.80, neck=0.88, bust=0.006, soft=0.5),
    "scientist": Build(),
    "base": Build(),
}
# how far each bone's say reaches in the skin's weights by distance (build.weights): a thigh further than a finger
RADIUS = {"hips": 0.17, "spine": 0.15, "chest": 0.17, "neck": 0.06, "head": 0.10, "shoulder": 0.085, "upper_arm": 0.055, "forearm": 0.045,
          "hand": 0.040, "thigh": 0.085, "shin": 0.06, "foot": 0.055, "toe": 0.04}


# --------------------------------------------------------------------------- anatomy

def _along(a, b, t, off=(0, 0, 0)):
    return a + (b - a) * t + _v(*off)


def _limb_rot(a, b):
    """Columns: two axes across a limb and the axis along it (for ellipsoids lying along the limb)."""
    z = (b - a) / np.linalg.norm(b - a)
    x = np.cross(_v(0, 1, 0), z)
    x /= np.linalg.norm(x)
    y = np.cross(z, x)
    return np.stack([x, y, z], 1)


def torso(p, b: Build):
    """Pelvis to the base of the neck, with the shoulder girdle (p mirrored: x >= 0): humanlib/trunk.py — one volume by
    its sections, the back's curves, the collar bones and the shoulder's slope."""
    from . import trunk as T
    return T.trunk(p, b)


def arm(p, b: Build, hand=True):
    """The left arm from the deltoid to the wrist (p is mirrored: x >= 0): humanlib/arm.py — the shoulder's cap, the
    biceps and the triceps, the elbow's bones, the forearm's drumstick, a flat wrist."""
    from . import arm as A
    return A.sleeve(p, girth=b.limbs, shoulder=shoulder_at(b), broad=b.shoulders)


def leg(p, b: Build):
    """The left leg from the hip to the ankle (p is mirrored: x >= 0)."""
    H, K, A = J["hip"], J["knee"], J["ankle"]
    g = b.limbs
    k = 0.03 + 0.02 * b.soft
    th, sh = _limb_rot(H, K), _limb_rot(K, A)
    d = cone(p, H, K, 0.086 * g * (0.5 + 0.5 * b.hips), 0.054 * g)
    d = smin(d, ell(p, _along(H, K, 0.40, (0.004, -0.022, 0.0)), (0.066 * g, 0.060 * g, 0.185), th), k)     # the quadriceps
    d = smin(d, ell(p, _along(H, K, 0.45, (0.0, 0.030, 0.0)), (0.060 * g, 0.050 * g, 0.170), th), k)        # the hamstrings
    d = smin(d, ell(p, _along(H, K, 0.20, (-0.032, 0.004, 0.0)), (0.050 * g, 0.060 * g, 0.125), th), k)     # the adductors
    d = smin(d, ell(p, K + _v(0.0, -0.012, 0.004), (0.046 * g, 0.046 * g, 0.050)), 0.035)                   # the knee
    d = smin(d, cone(p, K, A, 0.051 * g, 0.037), 0.025)
    d = smin(d, ell(p, _along(K, A, 0.30, (0.004, 0.030, 0.0)), (0.050 * g, 0.050 * g, 0.115), sh), 0.03)    # the calf
    d = smin(d, ell(p, _along(K, A, 0.42, (0.0, -0.022, 0.0)), (0.030, 0.022, 0.150), sh), 0.02)            # the shin bone
    return d


def neck(p, b: Build):
    """The neck with the trapezius' slopes (p mirrored: x >= 0): humanlib/trunk.py."""
    from . import trunk as T
    return T.neck(p, b)


def body(p, b: Build):
    """The whole body without the head, the hands and the feet (symmetric)."""
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    d = torso(q, b)
    d = smin(d, arm(q, b), 0.035)
    d = smin(d, leg(q, b), 0.045)
    d = smin(d, neck(q, b), 0.04)
    return d
