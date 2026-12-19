"""How the cloth is skinned: which bones a garment's point follows, by where it lies on the figure (rest pose, metres). One
rule for a zone, whatever lies there — the layers worn over one another go together —, each fitted and measured on all four
departments (Docs/HumanQuality.md; the measuring stand: human_diag.py, whose `reweight=base` weighs the built models anew):

  legs_weights   the cloth from the waist down: trousers, a belt, a top's hem
  top_weights    the trunk, the shoulders and the sleeves (and the forearm's skin in a cuff)
  neckline       a collar, a band, a hood, a top's own edge: as the neck's skin in them

human.part_weights chooses among them. (Not in trunk.py: the hung cloth's cache is keyed by the sources of the forms.)"""
import os

import numpy as np

from . import arm, body, build, morph, trunk
from .body import Build, J

TORSO = ["hips", "spine", "chest"]


def _step(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


# the weight rules in force (an A/B of the weights names those it wants: HUMAN_WEIGHTS=body,cuff human_diag.py reweight=base):
# `body` — a garment weighs as the body under it (onto_body), `cuff` — the skin under a cuff read on the arm's surface too,
# `legs` — legs_weights on the trousers and the belt, `hem` — and on the tops' hems, `neck` — neckline and the neck's skin
# by the same throat, `tops` — top_weights, `hand` — the hand's long passes (human.hand_weights); what each is worth: Docs/HumanQuality.md
RULES = set(os.environ.get("HUMAN_WEIGHTS", "body,cuff,legs,hem,neck,tops,hand").split(","))


# --------------------------------------------------------------------------- on the body

def onto_body(points, b: Build):
    """Points laid onto the surface of the body `b` under the clothes, where a garment's skin
    weights are read: a layer weighs as what it lies on (the tops; the cloth from the waist down has no skin under it and is
    weighed where it is). Read at its own place, a sleeve 2–4 cm off the forearm kept a fifth of the upper arm's say below
    the elbow where the skin under it had a fiftieth — a bent elbow drew the sleeve into the arm and the skin came out
    through it."""
    field = lambda q: trunk.body(q, b)                             # noqa: E731  (the trunk, the arms, the legs, the neck)
    p = np.asarray(points, float)
    q = morph.project(field, p, iters=10)
    # the trunk's cloth from the waist down is read where it is, as it was: the hem over the trousers' waistband (laid on
    # the hips it went its own way from the waistband under it, which keeps its own rule, and the waistband came out
    # under every step), a coat's skirt between the legs (laid on the nearer thigh, each half of the back panel went
    # with its own leg and a step tore it); the arms hang out of that zone
    return p + (q - p) * (1 - hem_share(p))[:, None]


def hem_share(p):
    """How far a garment's point is the hem's: 1 on the trunk from the waist down … 0 over it and on the arms."""
    return (1 - _step(np.abs(p[:, 0]), HEM_ZONE - 0.03, HEM_ZONE)) * (1 - _step(p[:, 2], HEM_UP - 0.08, HEM_UP))


HEM_UP = 1.14           # onto_body: on the trunk, cloth under this height (metres, rest) is not laid onto the body
HEM_ZONE = 0.24         # … within this far of the middle (the hips' half-width with the cloth's ease); farther out are the arms


# --------------------------------------------------------------------------- from the waist down

# Where the cloth under the waist passes from the pelvis to the thigh and from the thigh to the shin (metres, rest): fitted on
# the four departments' trousers over 22 poses (Docs/HumanQuality.md). The middle of the groin's pass at the joint, how much
# higher it lies in front (the crease in front runs up to the hip's bone) and behind (per metre), its length and how much
# shorter it is out to the side; how far across the middle the two thighs share the seat; the knee's pass and its length;
# where the cloth becomes the pelvis' alone: the waistband and the belt (over 1.00) do not stretch
GROIN, GROIN_FRONT, GROIN_BACK, GROIN_LONG, GROIN_SIDE = 0.927, 0.94, 0.14, 0.486, 1.29
SEAT_SHARED = 0.087
KNEE, KNEE_LONG = 0.493, 0.28
CROTCH = 0.80           # the seam between the trousers' legs (the body's own crotch is 5 cm higher): under it each leg is its own
BAND = (0.92, 1.00)
TUCKED_BAND = (0.94, 1.04)   # … and for the shirt under a vest: all of its tail lies over 1.00, the pelvis' alone it stood still
                             # where the trousers round it gave way at a bent hip, and came through them in front


def legs_weights(points, seg, trousers=True, band=BAND):
    """The skin weights of the cloth from the waist down, by where it lies and not by how far from the bones: a long pass
    across the groin, the thigh the thigh's own and a pass at the knee. By the distance (build.weights) the pelvis, whose
    reach is the widest, kept a third of the thighs' inner side down to the knee, and every squat pulled it apart.
    One rule for all that lies there — the trousers, the belt, a top's hem over or in them —, so the layers go together.
    `trousers`: two legs (each side its own under the crotch, the shins under the knee); without, a hem or a skirt.
    `band`: where the cloth becomes the pelvis' alone."""
    x, y, z = points[:, 0], points[:, 1], points[:, 2]
    core = build.weights(points, seg, TORSO, body.RADIUS)
    middle = GROIN + GROIN_FRONT * np.maximum(-y, 0) + GROIN_BACK * np.maximum(y, 0)
    long = np.maximum(GROIN_LONG - GROIN_SIDE * (np.abs(x) - 0.09), 0.15)
    thigh = _step((middle - z) / long, -0.5, 0.5) * (1 - _step(z, *band))
    left = _step(x, -SEAT_SHARED, SEAT_SHARED)
    knee = np.zeros(len(points))
    if trousers:
        own = 1 - _step(z, CROTCH, CROTCH + 0.02)
        left = left * (1 - own) + (x > 0) * own
        knee = _step((KNEE - z) / KNEE_LONG, -0.5, 0.5)
    out = {b: w * (1 - thigh) for b, w in core.items()}
    for sd, w in (("L", left), ("R", 1 - left)):
        out[f"thigh.{sd}"] = thigh * w * (1 - knee)
        if trousers:
            out[f"shin.{sd}"] = thigh * w * knee
    return out


def trousers_weights(points, seg, bones):
    """The rule before legs_weights, kept for an A/B (HUMAN_WEIGHTS without `legs`): by the distance to the bones, under the
    crotch a leg's own leg alone."""
    w = build.weights(points, seg, bones, body.RADIUS)
    x, z = points[:, 0], points[:, 2]
    below = _step(0.84 - z, 0.0, 0.06)                     # 0 at the crotch and above … 1 six centimetres under it
    for name in w:
        if name.endswith(".R"):
            w[name] = w[name] * (1 - below * (x > 0))
        elif name.endswith(".L"):
            w[name] = w[name] * (1 - below * (x < 0))
    total = np.maximum(sum(w.values()), 1e-12)
    return {n: v / total for n, v in w.items()}


# --------------------------------------------------------------------------- the tops

# whose a point of a top is, the arm's or the trunk's: from this much nearer the trunk's form … to this much nearer the arm's
# (metres), and how sharply (2: the square of it); the deltoid's cap: the arm's share the helper bone takes there and how far
# down the arm; the girdle (the collar bone's say): out from the neck, up from the armpit; the elbow's pass, its length.
# SLEEVED: fitted on the tops over 20 poses, the armpit's severe stretch and the folds through the cloth weighed first.
# LAYERED: the bare trunk's own (trunk.weights), for a vest and the shirt under it: a vest has no sleeve to draw on, the
# wide pass took its sides up with the collar bone (twice the stretch), and with only the shirt on it the shirt left the vest
SLEEVED = dict(part=(-0.080, 0.065), power=1.77, cap=0.48, cap_long=0.085, out=(0.030, 0.125), up=(1.26, 1.445))
LAYERED = dict(part=(-0.030, 0.040), power=2.0, cap=0.75, cap_long=0.150, out=(0.055, 0.180), up=(1.345, 1.435))
ELBOW_LONG = 0.225


def top_weights(points, seg, b: Build, bones, layered=False):
    """A top's skin weights: the trunk by the distance to its bones, the arm by the form it is nearer to (trunk.weights'
    way), the forearm from the elbow on by a pass across the joint. The pass from the trunk to the arm is twice as wide as
    the bare trunk's (trunk.weights): what is drawn at the armpit is cloth between two layers, and over 7 cm of it every
    raised arm tore the same few faces. `bones`: the piece's own (a top without sleeves has no arm's: what would be the
    arm's is its collar bone's); `layered`: a vest or the shirt under it."""
    p = np.array(points, float)
    q = p.copy()
    q[:, 0] = np.abs(q[:, 0])
    left = p[:, 0] >= 0
    s, e, w_ = body.shoulder_at(b), J["elbow"], J["wrist"]
    d_arm = arm.sleeve(q, girth=b.limbs, shoulder=s, broad=b.shoulders)
    d_trunk = np.minimum(np.minimum(trunk.trunk(q, b), trunk.neck(q, b)), body.leg(q, b))
    upper, lower = (e - s) / np.linalg.norm(e - s), (w_ - e) / np.linalg.norm(w_ - e)
    k = LAYERED if layered else SLEEVED
    a = _step(d_trunk - d_arm, *k["part"])
    of_arm, rest = a ** k["power"], (1 - a) ** k["power"]
    half = np.maximum(1 - of_arm - rest, 0)
    cap = of_arm * k["cap"] * (1 - _step((q - s) @ upper, 0.0, k["cap_long"]))
    of_arm, half = of_arm - cap, half + cap
    top = _step(q[:, 0], *k["out"]) * _step(q[:, 2], *k["up"]) * rest
    across = upper + lower
    forearm = _step(((q - e) @ (across / np.linalg.norm(across))) / ELBOW_LONG, -0.5, 0.5)
    arms = ("shoulder.", "upper_arm.", "forearm.", "hand.")
    sleeves = any(n.startswith("upper_arm.") for n in bones)
    out = {n: np.asarray(w) * (rest - top) for n, w in build.weights(p, seg, [n for n in bones if not n.startswith(arms)], body.RADIUS).items()}
    for sd, mine in (("L", left), ("R", ~left)):
        if not sleeves:
            out[f"shoulder.{sd}"] = (top + of_arm + half) * mine
            continue
        out[f"shoulder.{sd}"] = top * mine
        out[f"{trunk.HALF}.{sd}"] = half * mine
        out[f"upper_arm.{sd}"] = of_arm * (1 - forearm) * mine
        out[f"forearm.{sd}"] = of_arm * forearm * mine
    return out


# --------------------------------------------------------------------------- the neckline

# where the neck's base passes from the chest to the neck (metres, rest), for the skin and for what lies round it alike
THROAT = (1.445, 1.565)
NECK_ZONE = (0.095, 0.135)  # the neckline: from this far out from the neck's middle a garment is its own again


def neckline(points, w):
    """A garment's weights `w` with the neckline's — a collar, a band, a hood, the top's own edge — by the neck's skin's
    rule (human.head_weights' throat): one pass from the chest to the neck for the skin and the cloth round it. By the distance
    to the bones a collar was the chest's to its upper edge (98 % at 1.50 m) where the skin in it was all the neck's:
    every bowed or lifted neck slid out of it, bare on one side and through it on the other."""
    p = np.asarray(points, float)
    near = 1 - _step(np.hypot(p[:, 0], p[:, 1] - 0.018), *NECK_ZONE)
    near = near * _step(p[:, 2], THROAT[0] - 0.02, THROAT[0] + 0.01)
    throat = _step(p[:, 2], *THROAT)
    own = {"neck": throat, "chest": 1 - throat}
    return {b: np.asarray(w.get(b, 0.0)) * (1 - near) + np.asarray(own.get(b, 0.0)) * near for b in {*w, *own}}
