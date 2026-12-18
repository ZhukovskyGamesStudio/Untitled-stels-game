"""The trunk by its anatomy: one volume from the pelvis to the neck given by its sections (not masses stacked on each
other), the shoulder girdle on top of it, the neck — as a distance field; how the shoulder girdle goes with a raised
arm; the skin's weights round the shoulder. The rest pose of humanlib.body: an A-pose, x the figure's left, -y its
front, z up, metres; a field takes points mirrored to x >= 0.

What the numbers are (a man of 1.80 m):

  HEIGHTS  (shares of the stature, Drillis & Contini's figure and artists' canons: the notch over the breastbone 0.82,
  the nipples 0.72, the navel 0.60, the crotch 0.47)
      the seventh neck vertebra 1.52   the shoulder's point (acromion) 1.47   the notch 1.465   the armpit 1.37
      the nipples 1.30   the breastbone's end 1.25   the lowest ribs at the side 1.12   the navel 1.08
      the hip bone's crest 1.06   its front point 0.99   the thigh bone's knob (the hips' widest) 0.93   the crotch 0.85
  BREADTHS AND DEPTHS  (standing men, NIOSH and ANSUR surveys: chest breadth 0.37, chest depth 0.28 in a well-fed
  sample; the shoulders' points 0.40–0.43 apart, 0.47–0.54 across the deltoids; a lean man is a tenth less)
      the chest 0.34–0.36 broad and 0.23–0.25 deep, deepest at the nipples; the waist 0.30 by 0.20; the hips 0.34
      across the thigh bones' knobs; the neck 0.12 thick.
    A man's trunk is a wedge — the chest broader than the hips — with almost no waist; a woman's hips are as broad as
    her chest or broader and her waist is marked (Build.hips, .waist, .chest).
  THE SPINE'S CURVES  seen from the side the back is not a board: hollow at the loins (the lumbar curve), round between
    the shoulder blades (the thoracic curve), the neck leaning forward out of it; the chest's front is furthest forward
    at the nipples, the belly's at the navel or under it.

  THE SHOULDER GIRDLE  A collar bone (15 cm, from the notch out and a little back to the shoulder's point) and a shoulder
    blade (on the ribs behind, its inner edge 6–7 cm from the spine, from the 2nd rib to the 7th) carry the arm's joint:
    the girdle lies on the rib cage, held to the trunk only at the breastbone. The deltoid caps the joint; the
    pectoral is the armpit's front wall (from the breastbone and the collar bone to the arm), the latissimus its
    back wall; the trapezius is the slope from the neck to the shoulder's point.
  HOW IT MOVES  (shoulder: flexion and abduction 180°, extension 50–60°; the scapulohumeral rhythm, Inman: about 2 : 1)
    The first 30° of raising an arm are the arm's joint alone; after that for every 2° at the joint the girdle turns 1°
    — an arm overhead is 120° at the joint and 60° of the shoulder blade, and the shoulder's point has risen 5–8 cm
    (the collar bone itself rises about 30° and swings 15–20° forward or back with the shoulder blade round the ribs).
    A skeleton that raises the arm at its joint alone folds the shoulder into a wing (the skin there has nowhere to
    go): the collar bone's bone must go up with the arm (Poser.raise_arm; girdle_lift).
  THE SPINE BENDS  (regions: the loins bow 60° and arch 25°, lean 25° to a side and hardly twist — 5–10°; the chest's
    part twists — 35° and more — and bends little: the ribs; the neck bows 50°, arches 60°, turns 80°)
    So of a bow the loins take most, of a twist the chest: the takes share them between hips / spine / chest so.
"""
import math

import numpy as np

from . import arm as A
from . import body as B
from . import sdf
from .body import Build, J
from .sdf import cone, ell, gauss, smax, smin

# the sections: heights, and at each the half breadth, the front and the back (y), how square the section is
_ZW = [0.80, 0.86, 0.93, 1.00, 1.07, 1.15, 1.25, 1.33, 1.40, 1.450, 1.475, 1.495, 1.515, 1.54, 1.57]
# (the rib cage stays inside the arms' joints — 0.165 out: as broad as the joints it swallowed half of each arm, the arms
# read as sticks on a box and there was no armpit; the shoulders' breadth is the girdle's and the deltoids', not the ribs')
# (a wedge: the broadest under the armpits — the latissimus —, the narrowest over the hip bones' crests, no shelf at the hips)
# (… and the shoulders' line falls straight from the neck's side to the shoulder's point — no level shelf with a drop at its end)
_W = [0.150, 0.163, 0.166, 0.158, 0.148, 0.142, 0.159, 0.173, 0.176, 0.177, 0.166, 0.130, 0.096, 0.068, 0.058]
_ZF = [0.80, 0.88, 0.96, 1.04, 1.12, 1.20, 1.30, 1.38, 1.44, 1.48, 1.53, 1.57]
_F = [-0.080, -0.091, -0.096, -0.095, -0.090, -0.099, -0.116, -0.112, -0.092, -0.070, -0.048, -0.040]
_ZB = [0.80, 0.86, 0.91, 0.98, 1.07, 1.16, 1.26, 1.34, 1.42, 1.48, 1.53, 1.57]
_BK = [0.092, 0.116, 0.123, 0.103, 0.073, 0.081, 0.108, 0.126, 0.117, 0.090, 0.064, 0.056]
_ZE = [0.80, 0.93, 1.07, 1.30, 1.44, 1.57]
_E = [2.3, 2.5, 2.2, 2.5, 2.0, 2.0]
ARMPIT = 1.37
# how much of Build.shoulders goes into the girdle's breadth over the joints (the arm's joint itself stays: body.shoulder_at);
# all of it narrowed the slope to 0.106 at 0.6 under a joint at 0.165 — a notch between the trapezius and the deltoid
GIRDLE_BREADTH = 0.5


def _step(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def trunk(p, b: Build):
    """The trunk from under the hips to the neck's base with the shoulder girdle (p mirrored: x >= 0)."""
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    chest = _step(z, 1.10, 1.22) * (1 - _step(z, 1.40, 1.46))             # where the rib cage is
    waist = gauss(z - 1.11, 0.09)                                         # (over the hip bones' crests, not at them)
    hips = 1 - _step(z, 0.99, 1.08)
    girdle = _step(z, 1.40, 1.45)
    lean = 1 - 0.6 * b.soft                                               # how much of the bones and muscles shows
    w = A._curve(z, _ZW, _W, 0.026) * (1 + 1.3 * b.belly * gauss(z - 1.03, 0.06)) * (1 + (b.chest - 1) * chest * 0.9 + (b.waist - 1) * waist + (b.hips - 1) * hips + GIRDLE_BREADTH * (b.shoulders - 1) * girdle)
    front = A._curve(z, _ZF, _F, 0.030) * (1 + (b.chest - 1) * chest + (b.waist - 1) * 0.8 * waist + (b.hips - 1) * 0.5 * hips)
    front = front - 1.4 * b.belly * (gauss(z - 1.03, 0.10) + 0.35 * gauss(z - 1.20, 0.07))      # (its apex under the navel)
    back = A._curve(z, _ZB, _BK, 0.030) * (1 + (b.chest - 1) * 0.6 * chest + (b.waist - 1) * 0.6 * waist + (b.hips - 1) * hips)
    e = A._curve(z, _ZE, _E, 0.03)
    yc, hd = (front + back) * 0.5, (back - front) * 0.5
    r = (np.abs(x / w) ** e + np.abs((y - yc) / hd) ** e) ** (1 / e)
    d = (r - 1.0) * np.minimum(w, hd)
    # (its underside is the pelvis' — rising from the crotch to the hips' sides, the legs come out of it: cut level
    # under the legs' tops it filled the crotch a hand lower than it is, and trousers took it for theirs)
    d = smax(d, 0.852 + 0.25 * x - z, 0.02)
    d = smax(d, z - 1.565, 0.01)
    # the seat: two rounds with the cleft between them, the fold under them
    d = smin(d, ell(p, (0.074 * b.hips, 0.050 * b.hips, 0.905), (0.074 * b.hips, 0.062 * b.hips, 0.086)), 0.035)
    d = d + 0.012 * gauss(x, 0.013) * _step(y, 0.03, 0.08) * (1 - _step(z, 0.97, 1.02))
    # the back: the spine's furrow, the shoulder blades, the loins' two columns either side of the furrow
    # (the furrow is deep at the loins — between the two columns of muscle — and all but gone over the ribs and the
    # sacrum: one gutter of one depth from the neck to the cleft was a seam; two dimples over the sacrum)
    deep = 0.0060 * gauss(z - 1.10, 0.07) + 0.0020 * _step(z, 1.00, 1.06) * (1 - _step(z, 1.28, 1.44))
    d = d + deep * lean * gauss(x, 0.014) * _step(y, 0.02, 0.06)
    d = d + 0.0030 * lean * np.exp(-((x - 0.042) ** 2 + (z - 1.015) ** 2) / (2 * 0.011 ** 2)) * _step(y, 0.03, 0.07)
    # (the shoulder blade: a flat three-cornered plate a few millimetres proud — its inner edge by the spine, its point
    # down; the surface itself let out there: a rounded mass melted into the back swelled into a dome each side)
    low = 1.275 + 0.55 * np.abs(x - 0.100 * b.shoulders)
    # (its edges are slopes a few centimetres wide: steps, they drew a slot each side of the spine)
    blade = _step(x, 0.038, 0.098) * (1 - _step(x, 0.100, 0.172)) * _step(z, low, low + 0.095) * (1 - _step(z, 1.36, 1.47)) * _step(y, 0.02, 0.06)
    d = d - (0.0060 * lean + 0.0012) * blade
    # the chest: the pectorals (flat, meeting at the breastbone's groove, running out to the armpit's front wall)
    if b.bust <= 0:
        # (a man's: a flat plate a few millimetres proud of the ribs, its lower edge level under the nipple and rising
        # only in its outer third to the armpit — the surface let out, no mass added: any round mass melted in there is
        # a woman's breast; an edge rising all the way from the breastbone drew a bib)
        low = 1.288 - 0.010 * np.sin(np.pi * np.clip(x / 0.13, 0, 1)) + 0.075 * _step(x, 0.095, 0.170)     # (a shallow bow, not a ruled line)
        blur = 0.05 * b.soft                                              # (under fat its edges are slopes, not steps)
        plate = (_step(x, 0.0, 0.062 + blur) * (1 - _step(x, 0.112 - blur, 0.172)) * _step(z, low - blur, low + 0.085 + blur)
                 * (1 - _step(z, 1.335 - blur, 1.45)) * _step(-y, 0.0, 0.05))
        d = d - (0.0031 * lean + 0.0045 * b.soft) * plate
    else:
        # (two, each by itself: broad and melted far, the pair was one shelf with a crease down the middle)
        # (a drop, not a half ball: its fullness low, a long slope down to it from the collar bone)
        at = -0.068 * b.chest - 0.5 * b.bust
        d = smin(d, ell(p, (0.073, at, 1.283), (0.048, 0.026 + b.bust, 0.050)), 0.044)
        d = smin(d, ell(p, (0.066, at + 0.014, 1.323), (0.044, 0.016 + 0.6 * b.bust, 0.050)), 0.050)
    # (the breastbone's groove is the gap between the two plates: cut besides, it was a slit on the game mesh)
    # the collar bone: from the notch out and a little back to the shoulder's point
    s = B.shoulder_at(b)
    mid = (0.5 * s[0] + 0.022, -0.050, 1.467)
    bone = np.minimum(cone(p, (0.027, -0.059, 1.459), mid, 0.0068, 0.0064), cone(p, mid, (s[0] + 0.012, -0.006, 1.476), 0.0064, 0.0075))
    d = smin(d, bone, 0.030 + 0.02 * b.soft)
    d = smin(d, ell(p, (s[0] + 0.014, 0.012, 1.468), (0.018, 0.022, 0.009)), 0.03)       # the shoulder's point over the joint
    d = d + 0.0022 * np.exp(-(x ** 2 + (z - 1.462) ** 2) / (2 * 0.016 ** 2)) * _step(-y, 0.03, 0.06)      # the pit of the neck
    # the trapezius: a straight slope from the neck's middle to the shoulder's point, 7 cm of fall (the trunk's, not the
    # neck's: it is what a collar lies on — as the neck's it stood out of every neckline as skin)
    d = smin(d, cone(p, (0.036, 0.034, 1.548), (s[0] - 0.022, 0.022, 1.480), 0.028 * b.neck, 0.017), 0.050)
    # (the armpit's walls are the trunk's and the arm's own melting into each other: folds added there as separate
    # forms stood out of the chest and the back as knobs)
    return d


def neck(p, b: Build):
    """The neck: a column leaning forward out of the back, the trapezius' slopes to the shoulders, the two muscles from
    the notch to behind the ears, a man's larynx."""
    # (leaning forward from the back's top to under the skull; the nape's muscles from the shoulders' slope up to the
    # skull's back — without them the skull's back hung over a pipe)
    # (its front well behind the chin — 4–5 cm of the jaw's underside before the neck begins —, hardly broader at its
    # base than under the skull: a base a third broader was a pedestal, most of all a woman's)
    d = cone(p, (0, 0.044, 1.440), (0, 0.014, 1.625), 0.053 * b.neck, 0.052 * b.neck)             # (a column, set forward)
    d = smin(d, cone(p, (0, 0.056, 1.470), (0, 0.040, 1.640), 0.034 * b.neck, 0.030 * b.neck), 0.030)
    # (the muscle from the notch up to behind the ear, ending inside the skull: ending under it, its end was a ball under each ear)
    # (… full where it passes behind the jaw's corner: the cheek's back runs into the neck there, not into a pit)
    # (… and not out past the jaw's corner: ending 6.6 cm out it was the widest thing under the ear, and from the front the
    # neck went straight down from the face's outline — a column with no jaw over it)
    d = smin(d, cone(p, (0.018, -0.030, 1.468), (0.047 * b.neck, 0.033, 1.650), 0.0085, 0.0110), 0.040)
    if b.soft < 0.4:
        d = smin(d, ell(p, (0, -0.012 * b.neck, 1.522), (0.011, 0.010, 0.017)), 0.022)       # (on the neck's front where it now is: before it, a ball on the throat)
    return d


def body(p, b: Build, arm_girth=1.0):
    """The whole body without the head, the hands and the feet (symmetric): this trunk, the anatomical arms, the legs."""
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    s = B.shoulder_at(b)
    d = trunk(q, b)
    d = smin(d, A.sleeve(q, girth=b.limbs * arm_girth, shoulder=s, broad=b.shoulders), 0.032)
    d = smin(d, B.leg(q, b), 0.045)
    d = smin(d, neck(q, b), 0.035)
    return d


# --------------------------------------------------------------------------- the girdle goes with the arm

GIRDLE_FREE, GIRDLE_SHARE, GIRDLE_MOST = 30.0, 0.28, 38.0
GIRDLE_AHEAD, GIRDLE_BACK = 16.0, 10.0


def girdle_lift(raised):
    """How far the collar bone's bone lifts its outer end (degrees up, about the figure's front-to-back axis) for an arm
    raised `raised` degrees from hanging: nothing for the first 30, then a quarter of every degree more. (The shoulder
    blade's 60° are its turn on the ribs; the collar bone itself rises about 30°: a bone a hand long turning 32°
    carries the arm's joint 7 cm up and 2 cm in — the 5–8 cm a shoulder's point rises.)"""
    return float(np.clip((raised - GIRDLE_FREE) * GIRDLE_SHARE, 0.0, GIRDLE_MOST))


def girdle_ahead(ahead):
    """How far the collar bone's bone swings forward (degrees; back: negative) for an arm pointing `ahead` (the share
    of its direction that is to the figure's front, -1…1): the shoulder blade slides round the ribs after a reaching arm."""
    return float(np.clip(ahead, 0, 1) * GIRDLE_AHEAD + np.clip(ahead, -1, 0) * GIRDLE_BACK)


# --------------------------------------------------------------------------- the skin's weights

HALF = "upper_arm_half"         # the helper bone at the arm's joint: the collar bone's child, turned half of what the upper arm is
HALF_SHARE = 0.5


def half_bone():
    """The left helper bone: (name without the side, head, tail) — it lies as the upper arm does."""
    s, e = J["shoulder"], J["elbow"]
    return HALF, s, s + (e - s) * 0.4


def weights(points, segments, radius, b: Build = None, arm_girth=1.0, half=True, bones=None):
    """{bone: weights} of points on a body or on what it wears (both sides): the trunk by the distance to its bones; an
    arm's own bones where the surface is the arm's; between them the girdle — the shoulder's top, from the neck's side
    to the shoulder's point, follows the collar bone's bone (it rises with a raised arm). Whose a point is, the arm's or
    the trunk's, is read off the forms themselves — which of the two fields it is nearer —, so the armpit's walls pass
    from one to the other over the width the forms melt into each other, and a flank beside a hanging arm stays the
    trunk's (by the distance to the arm's bone it went up with the arm as a curtain).
    `half`: the skin between the trunk and the arm and the deltoid's cap go with HALF.L/R (halfway between a trunk that
    stays and an arm turned 130 degrees the skin is wrung to a neck; through a bone that is halfway it goes round).
    `bones`: the piece's own bones (a top without sleeves has no arm's: what would be the arm's is its collar bone's)."""
    from . import build
    b = b or Build()
    p = np.array(points, float)
    q = p.copy()
    q[:, 0] = np.abs(q[:, 0])
    left = p[:, 0] >= 0
    s = B.shoulder_at(b)
    d_arm = A.sleeve(q, girth=b.limbs * arm_girth, shoulder=s, broad=b.shoulders)
    d_trunk = np.minimum(np.minimum(trunk(q, b), neck(q, b)), B.leg(q, b))
    e = J["elbow"]
    u = (e - s) / np.linalg.norm(e - s)
    along = (q - s) @ u
    girdle = _step(q[:, 0], 0.055, 0.180) * _step(q[:, 2], 1.345, 1.435)
    if half:
        a = _step(d_trunk - d_arm, -0.030, 0.040)
        arm, mid, rest = a * a, 2 * a * (1 - a), (1 - a) ** 2
        cap = arm * 0.75 * (1 - _step(along, 0.0, 0.150))             # the deltoid's cap: the helper's down to its point
        arm, mid = arm - cap, mid + cap
        top = girdle * rest
    else:
        arm = _step(d_trunk - d_arm, -0.022, 0.030)
        # the deltoid's cap lies over the joint: it goes half with the girdle, half with the arm, down to its point a hand
        # under the joint (all the arm's from the joint on, a raised arm was wrung thin at its root)
        cap = arm * 0.60 * (1 - _step(along, -0.03, 0.125))
        arm = arm - cap
        top = girdle * (1 - arm - cap) + cap
        mid = np.zeros(len(p))
    out = {}
    bones = list(bones) if bones is not None else ["hips", "spine", "chest", "neck", "head", "thigh.L", "thigh.R"] + [f"{n}.{sd}" for n in ("shoulder", "upper_arm", "forearm") for sd in "LR"]
    of_arm = ("shoulder.", "upper_arm.", "forearm.", "hand.", HALF + ".")
    core = build.weights(p, segments, [n for n in bones if not n.startswith(of_arm)], radius)
    for name, w in core.items():
        out[name] = np.asarray(w) * (1 - arm - top - mid)
    for sd, mine in (("L", left), ("R", ~left)):
        mine_bones = [n for n in bones if n.startswith(("upper_arm.", "forearm.", "hand.")) and n.endswith("." + sd)]
        if not mine_bones:                                             # (no sleeves: the armhole's edge goes with the shoulder)
            out[f"shoulder.{sd}"] = (top + arm + mid) * mine
            continue
        limb = build.weights(p, segments, mine_bones, radius)
        for name, w in limb.items():
            out[name] = np.asarray(w) * arm * mine
        out[f"shoulder.{sd}"] = top * mine
        if half:
            out[f"{HALF}.{sd}"] = mid * mine
    names = sorted(out)
    m = np.stack([out[k] for k in names], 1)
    m = np.where(m >= np.sort(m, axis=1)[:, -4][:, None], m, 0.0)
    m /= np.maximum(m.sum(1, keepdims=True), 1e-12)
    return {k: m[:, i] for i, k in enumerate(names)}
