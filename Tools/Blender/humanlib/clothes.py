"""Trousers, hands and shoes as distance fields over the body (humanlib.body).

Trousers are the legs let out by the cloth's ease, spanning the seat and hanging straight where cloth would, cut at the
waistband and the hems, with what is sewn on them (a fly, pockets, belt loops, seams) and a few deliberate folds where
cloth really breaks — behind the knee, the stack over the shoe. Tops are real cloth, cut and hung: humanlib/cloth.py.
"""
import math
from dataclasses import replace

import numpy as np

from . import body as B
from .body import J, Build
from .sdf import box, cone, ell, gauss, plane, ridge, smax, smin, win


def _mirror(p):
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    return q


def _along(a, b, t):
    return a + (b - a) * t


# --------------------------------------------------------------------------- trousers

def trousers(p, b: Build, ease=0.009, hem=0.075, waist=1.040, taper=0.0, cargo=False, stack=1.0, crease=0.0, style="jeans", loops=0.0030,
             flare=False, hem_slope=0.10):
    """Trousers from the waistband to the shoe. taper: metres narrower at the hem (slim; negative: a wide leg — each leg
    its own tube down to the hem, oval: deeper than broad, the way a hanging leg flattens between its creases, so the two
    never meet into a skirt; `flare`: fitted to the knee and widening from it); hem_slope: the hem is cut longer behind
    than in front (metres per metre front to back) — in front it breaks on the shoe's instep, behind it falls to the heel;
    cargo: a bellows pocket on the outside of each thigh; stack: how much the cloth breaks in rings over the shoe (jeans
    1, pressed slacks a little, a wide leg hangs straight: 0 — rings on every cut made them one tube with a roll at the
    ankle); crease: a pressed crease down the front of the leg; style: what is sewn on — "jeans" (a yoke, patch
    pockets behind, scooped pockets in front), "slacks" (slanted side pockets, welt pockets behind), "plain"; loops: how proud the belt loops stand (over a
    belt: more than the belt is thick; 0: none — what a belt lies on).
    The cut is symmetric, the way it sits is not quite: the folds of the two legs differ a little (`s`)."""
    q = _mirror(p)
    s = np.where(np.asarray(p)[..., 0] < 0, -1.0, 1.0)             # the wearer's left / right
    x, y, z = q[..., 0], q[..., 1], q[..., 2]
    H, K, A = J["hip"], J["knee"], J["ankle"]
    seat = B.torso(q, b) - ease
    leg = B.leg(q, b) - ease
    # cloth spans the seat from one round to the other and hangs from their fullest line: no cleft, no fold under them
    # (the body's own let out was a pair of tights)
    seat = smin(seat, ell(q, (0.0, 0.048 * b.hips, 0.925), (0.105 * b.hips, 0.064 * b.hips + ease, 0.095)), 0.03)
    hang = cone(q, (0.080 * b.hips, 0.040 * b.hips, 0.905), (K[0], K[1] + 0.022, K[2] + 0.02), 0.066 * b.hips + ease, 0.052 * b.limbs + ease)
    hz = hem + hem_slope * (A[1] - y)                                            # the hem's height here (longer behind)
    # hanging straight from the thigh; a wide leg is an oval tube of its own from the thigh (a flare: from the knee) down
    wide = max(0.0, -taper)
    if wide:
        drape, tube = _wide_leg(q, b, wide, hem, flare, ease)
    else:
        drape = cone(q, _along(H, K, 0.30), (A[0], A[1] - 0.004, hem - 0.02), 0.078 * b.limbs, 0.068 - taper)
    d = smin(leg, drape, 0.03)
    d = smin(d, hang, 0.035)
    d = smin(d, seat, 0.03)
    front = _step01(-(y - 0.005) / 0.03)                       # 1 on the front half … 0 behind
    back = _step01((y - 0.015) / 0.03)
    # folds: behind the knee, the break over the shoe, the pull lines from the crotch
    f = 0.0
    for dz, w in ((0.030, 0.012), (-0.012, 0.013)):
        f += (0.0030 + 0.0008 * s) * ridge(q + np.array((0.0, 0.0, 1.0)) * (0.007 * s)[..., None], K + (0.045, 0.055, dz), K + (-0.045, 0.055, dz - 0.004), w)
    for dz, amp in ((0.080, 0.0035), (0.038, 0.0045)):
        c = np.array((A[0], A[1] - 0.005, hem + dz))
        ring = gauss(z - (hz + dz) - 0.006 * s - 0.012 * np.sin(3.0 * np.arctan2(y - c[1], x - c[0]) + 0.9 * s), 0.013)
        f += stack * amp * (1 + 0.25 * s) * ring * win(z - hz, 0.0, 0.16, 0.02)
    for t0, t1 in ((0.05, 0.30), (0.12, 0.42)):
        a = _along(H, K, t0) + (-0.065, -0.050, 0.0)
        f += 0.0025 * (1 + 0.45 * s) * ridge(q, a, _along(H, K, t1) + (0.075, -0.030, 0.0), 0.014)
    # one leg carries a little more weight: a soft drag fold down that thigh, the other knee a little baggier
    f += 0.0016 * (s > 0) * ridge(q, _along(H, K, 0.30) + (0.060, -0.040, 0.0), _along(H, K, 0.72) + (-0.040, -0.050, 0.0), 0.020)
    f += 0.0020 * (s < 0) * gauss(np.linalg.norm(q - (K + (0.0, -0.058, 0.012)), axis=-1), 0.045)
    f -= 0.0030 * gauss(x, 0.005) * win(z, 0.80, waist - 0.05, 0.02)                # the seam between the legs, up the seat
    if crease and wide:                                                        # pressed down the front and the back of the tube
        (ct, bt, tz), (ch, bh, _) = tube
        f += crease * 0.0045 * ridge(q, (ct[0], ct[1] - bt, tz), (ch[0], ch[1] - bh, hem + 0.03), 0.006)
        f += crease * 0.0030 * ridge(q, (ct[0], ct[1] + bt, tz - 0.10), (ch[0], ch[1] + bh, hem + 0.03), 0.006)
    elif crease:
        f += crease * 0.0045 * ridge(q, _along(H, K, 0.25) + (0.004, -0.085, 0.0), (A[0], A[1] - 0.075, hem + 0.03), 0.006)
    if cargo:
        pocket = win(z, 0.640, 0.790, 0.006) * win(y, -0.050, 0.055, 0.006) * np.clip((x - H[0] - 0.02) / 0.02, 0, 1)
        flap = win(z, 0.755, 0.795, 0.004) * win(y, -0.054, 0.059, 0.005) * np.clip((x - H[0] - 0.02) / 0.02, 0, 1)
        f += 0.011 * pocket + 0.004 * flap
    # what is sewn: the fly, the pockets, the yoke, the side seams, the hem
    band = waist - 0.038                                                             # the waistband's lower edge
    f += 0.0016 * win(x, -0.01, 0.026, 0.003) * win(z, 0.875, band, 0.008) * front                  # the fly's flap …
    f -= 0.0012 * gauss(x - 0.028, 0.0022) * win(z, 0.895, band, 0.006) * front                     # … and its stitched edge
    f -= 0.0010 * gauss(y - 0.012, 0.0030) * np.clip((x - 0.10) / 0.03, 0, 1) * (z < band)           # the side seam
    f += 0.0014 * gauss(z - (hz + 0.018), 0.004) * (1 - stack * 0.6)                                 # the turned hem
    if style == "jeans":
        arc = np.hypot(x - 0.172 * b.hips, z - band) - 0.088                         # scooped front pockets
        f -= 0.0022 * gauss(arc, 0.0035) * front * (z < band) * (x < 0.172 * b.hips)
        f += 0.0012 * _step01(-arc / 0.006) * front * (z < band) * (x < 0.172 * b.hips)
        f -= 0.0014 * gauss(z - (band - 0.030 - 0.22 * x), 0.003) * back * (z > 0.90)               # the yoke's seam behind
        cx, top_z, half, deep = 0.086 * b.hips, band - 0.062, 0.062, 0.135             # patch pockets, a point down
        inside = np.minimum(np.minimum(half - np.abs(x - cx), top_z - z), z - (top_z - deep) - 0.30 * np.abs(x - cx) + 0.018)
        f += 0.0020 * _step01(inside / 0.004 + 0.5) * back
    elif style == "slacks":
        slant = (x - 0.105 * b.hips) - 0.42 * (band - z)                                  # slanted side pockets
        f -= 0.0020 * gauss(slant, 0.003) * front * win(z, band - 0.15, band, 0.006) * (x > 0.06)
        welt = np.maximum(np.abs(x - 0.088 * b.hips) - 0.058, np.abs(z - (band - 0.075)) - 0.0035)   # welt pockets behind
        f -= 0.0022 * _step01(-welt / 0.003 + 0.5) * back
    d = d - f
    # the waistband, with belt loops over it
    d = d - 0.0030 * _step01((z - band) / 0.004)
    ang = np.arctan2(x, -(y - 0.01))                                                 # 0 in front … pi behind (mirrored)
    near = np.minimum.reduce([np.abs(ang - a0) for a0 in (0.62, 1.55, 2.95)]) * 0.14
    if loops:
        d = d - loops * _step01((0.008 - near) / 0.003) * win(z, band - 0.010, waist + 0.004, 0.003)
    d = smax(d, z - waist, 0.004)
    d = smax(d, hz - z, 0.003)                                                    # (closed under the hem: the shoe goes into it)
    return d


def _wide_leg(q, b: Build, wide, hem, flare, ease):
    """A wide leg's own tube (q mirrored): from the upper thigh (a flare: from the knee, opening ever faster towards the
    hem) to the hem, its section an oval deeper than broad — a hanging trouser leg flattens between its front and back
    creases — so the inner sides of the two legs stay apart down to the hem. Returns its field and its measures (centre,
    half depth, height at the top and at the hem) for the creases."""
    H, K, A = J["hip"], J["knee"], J["ankle"]
    x, y, z = q[..., 0], q[..., 1], q[..., 2]
    if flare:
        top = K + np.array((0.0, -0.004, 0.03))
        a0 = b0 = 0.054 * b.limbs + ease
        power = 1.6
    else:
        top = _along(H, K, 0.22)
        a0, b0 = 0.080 * b.limbs + ease, 0.082 * b.limbs + ease
        power = 1.0
    low = np.array((A[0] + 0.004, A[1] + 0.004, hem - 0.02))
    a1, b1 = 0.064 + 0.30 * wide, 0.073 + 0.65 * wide
    t = np.clip((top[2] - z) / (top[2] - low[2]), 0, 1)
    tw = t ** power
    cx, cy = top[0] + (low[0] - top[0]) * t, top[1] + (low[1] - top[1]) * t
    ha, hb = a0 + (a1 - a0) * tw, b0 + (b1 - b0) * tw
    d = (np.hypot((x - cx) / ha, (y - cy) / hb) - 1) * np.minimum(ha, hb)
    d = smax(d, z - top[2], 0.05)
    return d, ((top, b0, top[2]), (low, b1, hem))


def _step01(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


# --------------------------------------------------------------------------- hands

def hand_chains_local():
    """Every finger as four points in the hand's frame (along, to the thumb, out of the palm): knuckle, two joints, tip
    — humanlib/arm.py: the skeleton's finger bones lie on them."""
    from . import arm as A
    return A.hand_chains_local()


def hand_chains():
    """The left hand's fingers in the world (the rest pose): {finger: [4 points]}."""
    from . import arm as A
    return A.hand_chains()


def hand_frame(p):
    """Points of the world in the left hand's frame: along the hand, to the thumb, out of the palm."""
    from . import arm as A
    return A.hand_frame(p)


def hand(p, female=False, curl=1.0):
    """The left hand hanging loose, by its anatomy (humanlib/arm.py: metacarpals and phalanges of measured lengths, the
    knuckles on their arc and arch, pads on the palm's side, the thumb's first bone inside its ball). A woman's hand is
    finer (the joints are where a man's are: one skeleton)."""
    from . import arm as A
    return A.hand(p, 1.0 - 0.10 * float(female))


def forearm_skin(p, b: Build, hand_female=False, to=0.36):
    """The hand with the forearm up towards the elbow (rolled sleeves show it). Its upper end, inside any sleeve, runs
    thin to its cut: at the arm's full girth the cut's rim came through a long sleeve as a spot of skin whenever the
    elbow bent (the full girth is back before a rolled cuff's edge, 0.46)."""
    q = np.array(p, float)
    d = hand(q, hand_female)
    E, W = J["elbow"], J["wrist"]
    arm = B.arm(q, b)
    axis = (W - E) / np.linalg.norm(W - E)
    t = ((q - E) @ axis) / np.linalg.norm(W - E)
    arm = arm + 0.014 * np.clip((0.445 - t) / (0.445 - to), 0.0, 1.0)
    arm = smax(arm, -((q - _along(E, W, to)) @ axis), 0.003)
    return smin(d, arm, 0.012)


# --------------------------------------------------------------------------- shoes

SHOE_X, SHOE_BACK, SHOE_LEN = 0.103, 0.085, 0.282        # the left shoe: its centre line (x), the heel's back (y), its length towards -y
# Measured off real shoes (a men's 43, 28 cm outside): along the last (s: 0 the heel's back … 1 the toe's tip) the half
# breadths of the inner (medial) and outer (lateral) side — the inner side runs straight with the arch drawn in, the outer
# one curves out to the little toe's joint, the ball is ~10 cm across, the toe's point a little inward (the big toe).
_S = [0.0, 0.08, 0.22, 0.40, 0.55, 0.70, 0.82, 0.92, 1.0]
_MED = [0.031, 0.033, 0.031, 0.027, 0.036, 0.046, 0.045, 0.040, 0.034]
_LAT = [0.031, 0.034, 0.035, 0.038, 0.043, 0.048, 0.043, 0.034, 0.026]
# per kind: the sole under the heel and under the ball, how far the toe springs off the floor, a heel block (the sole's
# waist off the floor), how far the sole stands out of the upper, the upper's height over the sole along the last, the
# collar over the sole at the heel tab and where it dips under the ankle bones, the sock's (a boot's shaft's) top, the
# lace crossings (s), the toe bumper the sole climbs (a canvas sneaker's)
SHOE_KINDS = {
    "sneaker": dict(heel=0.030, fore=0.021, spring=0.016, block=False, flare=0.0035, round=0.004,
                    h=[0.064, 0.066, 0.070, 0.066, 0.052, 0.041, 0.035, 0.029, 0.022], tab=0.062, dip=0.044, top=0.150,
                    laces=(0.37, 0.43, 0.49, 0.55, 0.61), bumper=0.009, wide=0.0),
    "boot": dict(heel=0.036, fore=0.025, spring=0.012, block=True, flare=0.0050, round=0.003,
                 h=[0.076, 0.078, 0.084, 0.078, 0.060, 0.047, 0.041, 0.035, 0.026], tab=None, dip=None, top=0.190,
                 laces=(0.40, 0.47, 0.54), bumper=0.0, wide=0.003),
    "flat": dict(heel=0.026, fore=0.012, spring=0.010, block=True, flare=0.0025, round=0.002,
                 h=[0.054, 0.056, 0.058, 0.054, 0.042, 0.031, 0.025, 0.020, 0.015], tab=0.052, dip=0.038, top=0.150,
                 laces=(0.44, 0.50, 0.56), bumper=0.0, wide=-0.001),
}


def _smooth(s, ys, soft=0.05):
    from .arm import _curve
    return _curve(s, _S, ys, soft)


def _half(u, inner, wide, ends=True):
    """The last's half breadth on one side at u metres from the heel's back, the heel and the toe rounded off (`ends`)."""
    s = u / SHOE_LEN
    w = _smooth(s, _MED if inner else _LAT) + wide
    if not ends:
        return w
    rh, rt = 0.034, 0.050
    a = np.clip(u, 0.0, rh)
    b = np.clip(SHOE_LEN - u, 0.0, rt)
    return w * np.sqrt(np.clip(a * (2 * rh - a), 0, None)) / rh * np.sqrt(np.clip(b * (2 * rt - b), 0, None)) / rt


def _round_and(a, b, r):
    """The intersection of two distances with its edge rounded r over (a slab's rounded rim)."""
    qa, qb = a + r, b + r
    return np.hypot(np.maximum(qa, 0), np.maximum(qb, 0)) + np.minimum(np.maximum(qa, qb), 0) - r


def shoe_parts(p, kind="sneaker"):
    """The left shoe's pieces as fields, and the measures they are made by (shoe() joins them; human.paint_shoe colours
    by them): the sole, the upper, the sock (a boot's shaft), the tongue — distances —, and along the last `s`, across it
    `dx`, the height over the sole `zz`, the sole's top and bottom `zt`, `zb`, the collar's line over the sole `collar`."""
    k = SHOE_KINDS[kind]
    q = np.array(p, float)
    x, y, z = q[..., 0], q[..., 1], q[..., 2]
    u = SHOE_BACK - y
    s = u / SHOE_LEN
    xc = SHOE_X + 0.004 * s                                      # the foot points a little outward
    dx = x - xc
    inner = dx < 0                                               # (the left foot: its inner side towards the body's middle)
    w = np.where(inner, _half(u, True, k["wide"]), _half(u, False, k["wide"]))
    e = 0.001                                                    # (the outline's slope: its distance, not the breadth's)
    slope = np.where(inner, _half(u + e, True, k["wide"]) - _half(u - e, True, k["wide"]),
                     _half(u + e, False, k["wide"]) - _half(u - e, False, k["wide"])) / (2 * e)
    plan = (np.abs(dx) - w) / np.sqrt(1 + np.clip(slope, -12, 12) ** 2)
    plan = np.maximum(plan, np.maximum(-u, u - SHOE_LEN))
    # the sole: thicker under the heel than under the ball, springing up at the toe, its back rounded off the floor;
    # its rim rounded, standing out of the upper a few millimetres (more round the heel)
    spring = k["spring"] * np.clip((s - 0.62) / 0.38, 0, 1) ** 2
    top = k["heel"] + (k["fore"] - k["heel"]) * _step01((s - 0.22) / 0.36)
    zt = top + spring + k["bumper"] * _step01((s - 0.80) / 0.12)
    zb = spring + 0.005 * np.clip((0.07 - s) / 0.07, 0, 1) ** 2
    if k["block"]:                                               # a heel block: under the arch the sole is off the floor
        zb = zb + (top - k["fore"]) * _step01((s - 0.25) / 0.05)
    flare = k["flare"] + 0.002 * np.clip((0.25 - s) / 0.25, 0, 1)
    sole = _round_and(plan - flare, np.maximum(zb - z, z - zt), k["round"])
    if kind == "boot":                                           # the lugs of the tread, round the outsole's side
        sole = sole - 0.0012 * _step01((np.sin(u * 230) + 0.1) / 0.9) * win(z - zb, -0.01, 0.009, 0.003)
    # the upper: on the last's outline, its top a dome across the foot, the toe box rounding down to the sole
    base = top + spring - 0.004
    zz = z - base
    toe_end = np.sqrt(np.clip(1 - ((s - 0.80) / 0.20).clip(0, 1) ** 2, 0, 1))
    h = _smooth(s, k["h"]) * (0.45 + 0.55 * toe_end)
    wc = np.where(inner, _half(u, True, k["wide"], False), _half(u, False, k["wide"], False))     # (the dome across the breadth before the heel's rounding: else it sank at the heel's back)
    crown = h * np.clip(1 - np.abs(dx / wc) ** 2.2, 0, 1) ** 0.5
    upper = smax(plan + 0.0005, zz - crown, 0.010)
    upper = smax(upper, -0.002 - zz, 0.002)                      # (its foot ends inside the sole: the sole's bottom is the sole's)
    if k["tab"] is not None:                                     # the collar: high at the heel tab, low under the ankle bones
        from .arm import _curve
        collar = _curve(s, [0.0, 0.08, 0.17, 0.28, 0.37, 0.45], [k["tab"], k["tab"] - 0.007, k["dip"], k["dip"] + 0.016, k["dip"] + 0.034, 0.2], 0.035)
        upper = smax(upper, zz - collar, 0.004)
        upper = upper - 0.0030 * gauss(zz - (collar - 0.007), 0.007) * np.clip((0.33 - s) / 0.04, 0, 1)    # its padded roll
    else:
        collar = np.full_like(s, k["top"])
    # the sock round the ankle (the leg is not modelled under the trousers: it rises into them), a boot's shaft instead
    ax, ay = (0.041, 0.049) if kind == "boot" else (0.030, 0.036)
    cy = 0.030 - 0.07 * (z - 0.085)                                # (the shin leans forward a little)
    sock = (np.hypot((x - SHOE_X) / ax, (y - cy) / ay) - 1) * min(ax, ay)
    sock = smax(sock, z - k["top"], 0.02)
    sock = smax(sock, base + 0.01 - z, 0.002)
    if kind == "boot":
        sock = sock - 0.004 * gauss(z - (k["top"] - 0.012), 0.010)                      # the shaft's padded rim
    # the tongue: up out of the throat against the sock's front
    s0, s1 = (0.42, 0.335) if kind != "boot" else (0.45, 0.36)
    hz = lambda sv: float(_smooth(np.array([sv]), k["h"])[0])
    zb0 = k["heel"] + (k["fore"] - k["heel"]) * float(_step01(np.array([(s0 - 0.22) / 0.36]))[0])
    zb1 = k["heel"] + (k["fore"] - k["heel"]) * float(_step01(np.array([(s1 - 0.22) / 0.36]))[0])
    a = (SHOE_X + 0.004 * s0, SHOE_BACK - s0 * SHOE_LEN, zb0 - 0.004 + hz(s0) - 0.004)
    tip = (k["top"] - 0.048) if kind == "boot" else (hz(0.30) + 0.006)
    b = (SHOE_X + 0.004 * s1, SHOE_BACK - s1 * SHOE_LEN + 0.002, zb1 - 0.004 + tip)
    tongue = cone(q, a, b, 0.017, 0.018, flat=(1, 0.30)) if kind != "flat" else np.full_like(s, 1.0)
    return dict(sole=sole, upper=upper, sock=sock, tongue=tongue, s=s, u=u, dx=dx, zz=zz, zt=zt, zb=zb, collar=collar, h=h, w=w)


def shoe(p, kind="sneaker"):
    """The left shoe, built the way one is made: a last (along the foot every section its own breadth on the inner and
    the outer side, a narrow heel, a broad ball, a toe rounded in plan and in profile), the upper lasted over it — a dome
    across the foot, the collar high at the heel tab and low under the ankle bones with a padded roll, the tongue standing
    out of the throat, criss-crossed laces between the eyestays, a toe cap's seam, the heel counter —, standing on a sole
    of the same outline a few millimetres wider with a rounded rim (thicker under the heel, the toe springing off the
    floor; a sneaker's climbs the toe as a bumper, a boot's and a city shoe's has a heel block). Above the collar a sock
    rises into the trousers (the leg itself is not modelled); a boot has its shaft instead. Kinds: sneaker, boot, flat
    (a low city shoe)."""
    k = SHOE_KINDS[kind]
    m = shoe_parts(p, kind)
    s, u, dx, zz, h = m["s"], m["u"], m["dx"], m["zz"], m["h"]
    q = np.array(p, float)
    z = q[..., 2]
    up = m["upper"]
    on_top = np.clip((zz - 0.55 * h) / 0.010, 0, 1)                   # (the top of the upper: where the laces lie)
    lace_s = k["laces"]
    if kind == "boot":
        span = win(s, 0.36, 0.60, 0.02)
    else:
        span = win(s, lace_s[0] - 0.03, lace_s[-1] + 0.04, 0.02)
    up = up + 0.0012 * gauss(dx, 0.0045) * span * on_top                                   # the lace gap over the tongue
    up = up - 0.0012 * gauss(np.abs(dx) - 0.0155, 0.0040) * span * on_top                  # the eyestays either side
    flat2 = q.copy()
    flat2[..., 2] = 0.0
    lace = 0.0
    ys = [SHOE_BACK - sk * SHOE_LEN for sk in lace_s]
    xs = [SHOE_X + 0.004 * sk for sk in lace_s]
    lace = ridge(flat2, (xs[0] - 0.015, ys[0], 0), (xs[0] + 0.015, ys[0], 0), 0.0028, taper=False)
    for i in range(len(ys) - 1):                                  # criss-crossed, eyelet to eyelet
        lace = np.maximum(lace, ridge(flat2, (xs[i] - 0.015, ys[i], 0), (xs[i + 1] + 0.015, ys[i + 1], 0), 0.0026, taper=False))
        lace = np.maximum(lace, ridge(flat2, (xs[i] + 0.015, ys[i], 0), (xs[i + 1] - 0.015, ys[i + 1], 0), 0.0026, taper=False))
    up = up - 0.0024 * lace * on_top
    up = up + 0.0010 * gauss(s - 0.80, 0.006) * np.clip(zz / 0.006, 0, 1) * (kind != "boot")    # the toe cap's seam
    if k["tab"] is not None:
        up = up - 0.0014 * win(s, -0.1, 0.15, 0.03) * win(zz, 0.004, m["collar"] - 0.014, 0.006)   # the heel counter
    tongue = m["tongue"]
    if kind == "boot":                                               # the laces go on up the shaft's front, hook to hook
        sock = m["sock"]
        front = np.clip(-(q[..., 1] - 0.0) / 0.02, 0, 1)
        for hz in (0.104, 0.124, 0.144, 0.164):
            sock = sock - 0.0024 * gauss(z - hz, 0.0028) * gauss(dx, 0.016) * front
        upper_all = smin(smin(up, sock, 0.020), tongue, 0.004)
    else:
        upper_all = smin(smin(up, m["sock"], 0.003), tongue, 0.003)
    d = smin(upper_all, m["sole"], 0.002)
    d = d + 0.0015 * gauss(z - m["zt"] - 0.0005, 0.0020) * (s > -0.01)                         # where the upper meets the sole
    if kind == "sneaker":
        d = d + 0.0008 * gauss(z - (m["zb"] + 0.005), 0.0015)                                    # the outsole under the midsole
    d = smax(d, -z, 0.001)                                                                        # flat on the floor
    return d
