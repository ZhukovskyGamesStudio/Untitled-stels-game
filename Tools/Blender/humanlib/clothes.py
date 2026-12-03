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

def trousers(p, b: Build, ease=0.009, hem=0.075, waist=1.040, taper=0.0, cargo=False, stack=1.0, crease=0.0, style="jeans", loops=0.0030):
    """Trousers from the waistband to the shoe. taper: metres narrower at the hem (slim; negative: a wide leg);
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
    # hanging straight from the thigh; a wide leg is wide from the hip down (wider at the hem alone it is a flare)
    wide = max(0.0, -taper)
    drape = cone(q, _along(H, K, 0.30 - 4.0 * wide), (A[0], A[1] - 0.004, hem - 0.02), 0.078 * b.limbs + 0.75 * wide, 0.068 - taper)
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
        ring = gauss(z - c[2] - 0.006 * s - 0.012 * np.sin(3.0 * np.arctan2(y - c[1], x - c[0]) + 0.9 * s), 0.013)
        f += stack * amp * (1 + 0.25 * s) * ring * win(z, hem, hem + 0.16, 0.02)
    for t0, t1 in ((0.05, 0.30), (0.12, 0.42)):
        a = _along(H, K, t0) + (-0.065, -0.050, 0.0)
        f += 0.0025 * (1 + 0.45 * s) * ridge(q, a, _along(H, K, t1) + (0.075, -0.030, 0.0), 0.014)
    # one leg carries a little more weight: a soft drag fold down that thigh, the other knee a little baggier
    f += 0.0016 * (s > 0) * ridge(q, _along(H, K, 0.30) + (0.060, -0.040, 0.0), _along(H, K, 0.72) + (-0.040, -0.050, 0.0), 0.020)
    f += 0.0020 * (s < 0) * gauss(np.linalg.norm(q - (K + (0.0, -0.058, 0.012)), axis=-1), 0.045)
    f -= 0.0030 * gauss(x, 0.005) * win(z, 0.80, waist - 0.05, 0.02)                # the seam between the legs, up the seat
    if crease:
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
    f += 0.0014 * gauss(z - (hem + 0.018), 0.004) * (1 - stack * 0.6)                                # the turned hem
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
    d = smax(d, hem - z, 0.003)                                                   # (closed under the hem: the shoe goes into it)
    return d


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

def shoe(p, kind="sneaker"):
    """The left shoe, built on a last: along the foot from the heel to the toe every cross-section has its own breadth
    and height (narrow heel, broad ball, a low rounded toe that lifts off the floor), the upper standing on a sole of
    the same outline a few millimetres wider. Kinds: sneaker (a thick sole, a padded collar, laces), boot (a shaft
    over the ankle, a tread), flat (a low city shoe)."""
    x0 = 0.103
    sole_h = {"sneaker": 0.026, "boot": 0.030, "flat": 0.016}[kind]
    top_z = {"sneaker": 0.125, "boot": 0.19, "flat": 0.085}[kind]
    low = 0.84 if kind == "flat" else 1.0
    q = np.array(p, float)
    x, y, z = q[..., 0], q[..., 1], q[..., 2]
    back, length = 0.085, 0.282                                  # the heel's back (y) and the shoe's length towards -y
    t = np.clip((back - y) / length, 0.0, 1.0)                   # 0 at the heel … 1 at the toe's tip
    w = np.interp(t, [0.0, 0.05, 0.30, 0.68, 0.90, 1.0], [0.012, 0.029, 0.036, 0.047, 0.040, 0.010])        # half the breadth
    h = np.interp(t, [0.0, 0.10, 0.30, 0.50, 0.70, 0.92, 1.0], [0.070, 0.105, 0.105, 0.062, 0.042, 0.030, 0.016]) * low
    xc = x0 + 0.005 * t                                          # the foot points a little outward
    spring = 0.011 * np.clip((t - 0.76) / 0.24, 0.0, 1.0) ** 2   # the toe lifts off the floor
    zz = z - sole_h - spring                                     # the height over the sole
    ends = np.maximum(y - back, (back - length) - y)             # past the heel or the toe
    r = np.sqrt(((x - xc) / w) ** 2 + (np.maximum(zz, 0.0) / h) ** 2)
    d = smax((r - 1.0) * np.minimum(w, h) * 0.9, ends, 0.030)
    d = smin(d, cone(q, (x0, 0.022, 0.07), (x0, 0.020, top_z), 0.042, 0.044), 0.02)             # the collar round the ankle
    d = smax(d, z - top_z, 0.006)
    if kind != "flat":
        d = d - 0.004 * gauss(z - (top_z - 0.012), 0.012) * win(y, -0.03, 0.2, 0.02)             # the padded rim
        d = d - 0.0040 * ridge(q, (x0 + 0.002, -0.040, 0.100), (x0 + 0.003, -0.122, 0.064), 0.017, taper=False)  # the tongue under the laces
        for s in (0.15, 0.38, 0.62, 0.86):
            c = np.array((x0 + 0.003, -0.042 - 0.082 * s, 0.103 - 0.038 * s))
            d = d - 0.0026 * ridge(q, c + (-0.023, 0, -0.004), c + (0.023, 0, -0.004), 0.004)    # the laces
        d = d + 0.0014 * gauss(t - 0.80, 0.007) * np.clip(zz / 0.006, 0, 1)                      # the toe cap's seam
        d = d - 0.0016 * win(t, -0.1, 0.17, 0.02) * win(zz, 0.004, 0.060, 0.008)                 # the heel's stiff counter
    else:
        d = d + 0.0012 * gauss(t - 0.78, 0.006) * np.clip(zz / 0.006, 0, 1)                      # a city shoe's toe seam
    # the sole: the same outline a little wider, lifting with the toe; a groove where the upper meets it
    out = smax(np.abs(x - xc) - (w + 0.0032), ends - 0.003, 0.030)
    sole = smax(out, np.maximum(spring - z, z - (sole_h + spring)), 0.004)
    d = smax(d, (sole_h * 0.6 + spring) - z, 0.003)
    d = smin(d, sole, 0.003)
    d = d + 0.0018 * gauss(zz - 0.002, 0.0025)
    if kind == "sneaker":
        d = d + 0.0010 * gauss(zz + 0.013, 0.002) * (t > 0.03)                                    # a line round the midsole
    if kind == "boot":
        d = d - 0.002 * (np.sin(y * 260) > 0.3) * win(z - spring, 0.0, sole_h * 0.7, 0.002)      # the tread's teeth
    if kind != "sneaker":
        d = smin(d, smax(smax(np.abs(x - xc) - (w + 0.0032), np.maximum(y - back - 0.003, (back - 0.062) - y), 0.012),
                         np.maximum(-z, z - (sole_h + 0.008)), 0.003), 0.003) if kind == "flat" else d   # a city shoe's heel
    d = smax(d, -z, 0.001)                                                                        # flat on the floor
    return d
