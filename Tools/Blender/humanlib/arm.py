"""The arm by its anatomy: bones and joints first (where they are, how long, about which axes they turn), then the flesh
over them as a distance field, then the skin's weights. One left arm in the rest pose of humanlib.body (an A-pose: the
arm hangs 38 degrees off the body, the palm to the thigh, the thumb ahead) — the shoulder's cap, the upper arm, the
elbow, the forearm, the wrist, the hand.

What the numbers are (a man of 1.80 m; lengths between joint centres, metres):

  THE HAND'S BONES  (X-ray lengths: Buryanov & Kotiuk, "Proportions of Hand Segments", Int. J. Morphol. 28(3), 2010;
  the fingers' differences agree with measured hands: the middle 7–8 mm past the index, 6–11 past the ring, the ring
  about 25 past the little — Anat Cell Biol 57(2), 2024)
      metacarpals   thumb 46   index 68   middle 65   ring 58   little 54 mm
      proximal            32         40          45        41          33
      middle               –         22          26        26          18
      distal              22         16          17        17          16   (+ 3–4 mm of pulp past the bone)
    The knuckles (the metacarpals' heads) lie on an arc: the middle one furthest, the little one a centimetre and a
    half nearer the wrist; across the hand they are 20 mm apart (a hand 85–90 mm broad) and on an arch — the ring's
    and the little's a few millimetres towards the palm (the hand cups).
    A finger is not round: 16–20 mm broad, 12–15 deep, broadest at its middle joint; its palm side is padded between
    the creases, its back is bone and tendon. The web joins the fingers a third of the way down the first phalanx on
    the palm side: from the palm a finger looks shorter than from the back.

  HOW THE FINGERS BEND  (AAOS-attributed norms: knuckle 80–90°, middle joint 90–110°, last joint 65–80°; the thumb's
  knuckle 50°, its last joint 80°)
    Every joint of a finger is a hinge about one axis, and the three axes of a finger are parallel: a finger bends in
    one plane. The planes are not parallel to each other: bent, the fingers converge on the base of the thumb (the
    scaphoid's tubercle) — the little finger's hinge is turned some 10–20° from the index's. Spreading (15–20° each
    way) is the knuckle alone, about the axis out of the palm.
    The thumb is a finger turned a quarter round: its first bone (the metacarpal, inside the ball of the thumb) starts
    at the wrist's thumb side, towards the palm, on a saddle joint — it swings across the palm (opposition), away from
    it (abduction) and bends; its two outer joints are hinges that close it across the palm, over the fingers.

  THE WRIST  (flexion 80°, extension 70°, to the thumb 20°, to the little finger 30°)
    Two axes through the wrist: across the hand (bending) and out of the palm (to either side). It does not twist.

  THE FOREARM  (it turns the hand: 80–90° palm down, 80–90° palm up)
    Two bones: the ulna keeps still (its point is the elbow), the radius rolls round it and carries the hand. So the
    twist is nothing at the elbow and everything at the wrist, spread along the forearm's skin — the bones
    forearm_twist.1…3 (see TWISTS) hold the skin back at the elbow, two thirds and one third of the way. The forearm is a drumstick: muscle in its upper
    half (the flexors' mass on the palm's and the little finger's side, the extensors' and the brachioradialis on the
    thumb's side: widest a quarter of the way down), tendon and bone below; the wrist is flat — 58 mm across the hand's
    breadth, 38 deep —, with the ulna's head a knob on its back, the little finger's side.

  THE ELBOW  (0…145–150°)
    A hinge through the two epicondyles (65–70 mm apart; the inner one stands out). The ulna's point (the olecranon)
    is behind it; bent, it is the elbow's corner.

  THE UPPER ARM  (shoulder to elbow 0.186 of the height in Drillis & Contini's table, measured to the shoulder's top:
  0.29 m between the joints)
    Deeper front to back than across. The deltoid caps the shoulder and runs to a point halfway down the outer side;
    the biceps is the front (its belly a little below the middle), the triceps the back (fuller in its upper half, a
    flat tendon down to the elbow's point).
"""
import math

import numpy as np

from . import body as B
from . import sdf
from .body import HAND_D, HAND_N, HAND_T, J
from .sdf import ell, smax, smin

# --------------------------------------------------------------------------- bones and joints

# the hand's frame: (along the hand from the wrist's joint, towards the thumb, out of the palm), metres
SCAPHOID = np.array((0.010, 0.016, 0.0))            # bent fingers point here: the base of the thumb
CONVERGE = 0.5                                      # how far a finger's hinge is turned towards it (all the way: 1)
# a finger: its knuckle (the metacarpal's head), how it lies at rest (degrees towards the thumb), its three links,
# half its breadth and half its depth at the knuckle's end, how much it is curled when the hand hangs loose
# (the breadths leave two millimetres between neighbours at the knuckles: fingers that touch in the sculpt are one
# skin there, and it stretches between them as a web when they spread)
FINGERS = {
    "index":  ((0.093, 0.0300, -0.0010), 3.0, (0.040, 0.022, 0.0195), 0.0097, 0.0096, 1.00),
    "middle": ((0.097, 0.0100, -0.0015), 0.0, (0.045, 0.026, 0.0205), 0.0099, 0.0098, 1.10),
    "ring":   ((0.090, -0.0100, 0.0010), -4.0, (0.041, 0.026, 0.0205), 0.0094, 0.0093, 1.25),
    "little": ((0.081, -0.0290, 0.0045), -9.0, (0.033, 0.018, 0.0190), 0.0085, 0.0084, 1.40),
}
REST_CURL = (13.0, 19.0, 8.0)                      # the index's joints when the hand hangs loose, degrees
FINGER_DEEP = 0.80                                  # a finger's depth to the table's (its breadth): a finger is flatter than round — 16 mm deep, 19 broad
# A loose hand in the takes (anim.Poser.relax), past the rest pose. The rest pose bends a finger most at its middle
# joint and little at its last (REST_CURL): curled further the same way it hooks — a claw. So the curl goes on the
# knuckle and the last joint, the middle one keeps nearly its rest bend, and the three come out nearly even, a soft arc
# (the index at idle: 20/21/15 degrees, the little 25/28/17). Every finger takes the same curl: the rest pose already
# curls each one from the index to the little more (FINGERS), and more on top fans them from the side, a cascade of
# hooks. RELAX: how the curl is shared over a finger's three joints; RELAX_IN: how far each knuckle draws its finger in
# to the middle one (degrees; the rest pose fans them, a loose hand's fingers nearly touch).
# The thumb: its first bone's turns about the hand's axes (along, towards the thumb, out of the palm; degrees) — lifted
# back out of the palm's front, where the rest pose holds it opposed to the index, a little out to its side and drawn in
# to it: it lies along the index's side, its tip by the index's middle joint —, then its two outer joints' bend.
RELAX = (1.0, 0.2, 0.9)
RELAX_IN = {"index": -9.0, "middle": -2.0, "ring": 7.0, "little": 14.0}
RELAX_THUMB = (((0, 0, 1), -3.0), ((0, 1, 0), 20.0), ((1, 0, 0), -8.0))
RELAX_THUMB_BENDS = (4.0, 6.0)
# the thumb: its saddle joint at the wrist, the way its first bone goes, what it closes towards, its three links
THUMB_AT = np.array((0.016, 0.024, 0.010))
THUMB_WAY = np.array((0.80, 0.44, 0.40)) / np.linalg.norm((0.80, 0.44, 0.40))    # (a loose thumb lies by the index, a little before the palm)
THUMB_TO = np.array((0.50, -0.80, 0.35)) / np.linalg.norm((0.50, -0.80, 0.35))
THUMB_LINKS = (0.046, 0.032, 0.0255)
THUMB_REST = (15.0, 12.0)                           # its knuckle and its last joint at rest
# The forearm's twist bones: where down the forearm each one's skin is, and what share of the forearm bone's own turn
# about its length it takes back. The takes and the game's humanoid put the hand's turn on the forearm bone whole (it
# turns as a stick, elbow and all): these three, its children, turn back — wholly at the elbow, two thirds, one third —
# and the skin by the wrist stays on the forearm bone. Whoever poses the skeleton sets them from the forearm's turn
# (humanlib.anim.Poser.apply; the game's HumanRig).
TWISTS = ((0.15, -1.0), (0.43, -2 / 3), (0.71, -1 / 3))
TWIST_WHOLE = 1.0                                   # from here down the forearm the skin is the forearm bone's own


def turned(v, axis, degrees):
    """v turned about an axis (Rodrigues)."""
    a = math.radians(degrees)
    k = np.asarray(axis, float)
    k = k / np.linalg.norm(k)
    return v * math.cos(a) + np.cross(k, v) * math.sin(a) + k * (k @ v) * (1 - math.cos(a))


def finger_hinge(name):
    """The axis a finger bends about, in the hand's frame (a positive turn closes it into the palm): square to the way
    from the base of the thumb to its knuckle, part of the way from square to its own length."""
    knuckle, lie = np.array(FINGERS[name][0]), FINGERS[name][1]
    to = math.degrees(math.atan2(knuckle[1] - SCAPHOID[1], knuckle[0] - SCAPHOID[0]))
    way = math.radians(lie + CONVERGE * (to - lie))
    c = np.array((math.cos(way), math.sin(way), 0.0))
    return np.cross(c, (0.0, 0.0, 1.0))


def thumb_hinge():
    """The axis the thumb's outer joints close about (the hand's frame)."""
    k = np.cross(THUMB_WAY, THUMB_TO)
    return k / np.linalg.norm(k)


def hand_chains_local():
    """Every finger as four points in the hand's frame — knuckle, two joints, tip — in the rest pose (a hand hanging
    loose: the fingers a little curled, the little one most)."""
    out = {}
    for name, (knuckle, lie, links, _, _, curl) in FINGERS.items():
        d = np.array((math.cos(math.radians(lie)), math.sin(math.radians(lie)), 0.0))
        k = finger_hinge(name)
        pts, bend = [np.array(knuckle, float)], 0.0
        for link, at_rest in zip(links, REST_CURL):
            bend += at_rest * curl
            pts.append(pts[-1] + turned(d, k, bend) * link)
        out[name] = pts
    k = thumb_hinge()
    pts, bend = [THUMB_AT.copy(), THUMB_AT + THUMB_WAY * THUMB_LINKS[0]], 0.0
    for link, at_rest in zip(THUMB_LINKS[1:], THUMB_REST):
        bend += at_rest
        pts.append(pts[-1] + turned(THUMB_WAY, k, bend) * link)
    out["thumb"] = pts
    return out


def to_world(q):
    """A point of the hand's frame in the figure (the left hand, the rest pose)."""
    q = np.asarray(q, float)
    return J["wrist"] + q[..., 0:1] * HAND_D + q[..., 1:2] * HAND_T + q[..., 2:3] * HAND_N


def way_world(v):
    v = np.asarray(v, float)
    return v[0] * HAND_D + v[1] * HAND_T + v[2] * HAND_N


def hand_chains():
    """The left hand's fingers in the figure: {finger: [4 points]} — the skeleton's finger bones lie on them."""
    return {n: [to_world(p) for p in pts] for n, pts in hand_chains_local().items()}


def hand_frame(p):
    w = J["wrist"]
    return np.stack([(p - w) @ HAND_D, (p - w) @ HAND_T, (p - w) @ HAND_N], -1)


def elbow_frame():
    """The elbow's hinge (a positive turn bends the forearm forward), the way back to the olecranon, down the upper arm."""
    s, e = J["shoulder"], J["elbow"]
    u = (e - s) / np.linalg.norm(e - s)
    hinge = np.cross(u, (0.0, -1.0, 0.0))
    hinge /= np.linalg.norm(hinge)
    return hinge, np.cross(u, hinge), u


def forearm_frame():
    """Down the forearm, across the wrist to the thumb's side, out of the wrist's palm side."""
    e, w = J["elbow"], J["wrist"]
    u = (w - e) / np.linalg.norm(w - e)
    t = HAND_T - u * (HAND_T @ u)
    t /= np.linalg.norm(t)
    n = HAND_N - u * (HAND_N @ u) - t * (HAND_N @ t)
    return u, t, n / np.linalg.norm(n)


# --------------------------------------------------------------------------- the flesh

def _curve(x, xs, ys, soft=0.06):
    """A profile through (xs, ys), smooth: the broken line of np.interp rounded over `soft` of x (a limb's girth given
    as a broken line left a crease round the limb at every corner of it — rings at the elbow)."""
    grid = np.linspace(xs[0] - 3 * soft, xs[-1] + 3 * soft, 400)
    step = grid[1] - grid[0]
    k = np.exp(-0.5 * (np.arange(-int(3 * soft / step), int(3 * soft / step) + 1) * step / soft) ** 2)
    table = np.convolve(np.pad(np.interp(grid, xs, ys), len(k) // 2, mode="edge"), k / k.sum(), "valid")
    return np.interp(x, grid, table)


def _flat(q, a, b, ra, rb, side, wide, girth=None):
    """A limb's link from a to b, ra and rb deep (half), `wide` times as broad along `side` (a finger is broader than
    deep; so is a wrist). `girth(share along) -> depth`, if given, in place of the straight taper from ra to rb."""
    a, b, side = np.asarray(a, float), np.asarray(b, float), np.asarray(side, float)
    u = (b - a) / np.linalg.norm(b - a)
    side = side - u * (side @ u)
    side /= np.linalg.norm(side)
    rel = q - a
    across = rel @ side
    rel = rel - (across * (1 - 1 / wide))[..., None] * side
    ab = b - a
    t = np.clip((rel @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(rel - t[..., None] * ab, axis=-1) - (girth(t) if girth else ra + (rb - ra) * t)


def hand(p, girth=1.0):
    """The left hand in the rest pose (a field over the figure's points). `girth`: how thick its fingers and its palm
    are (a woman's hand is finer; the joints stay where they are: one skeleton)."""
    q = hand_frame(p)
    a, t, n = q[..., 0], q[..., 1], q[..., 2]
    chains = hand_chains_local()
    N = np.array((0.0, 0.0, 1.0))

    def at(*v):
        return np.array(v, float)
    # the metacarpus: a slab broad at the knuckles and narrow at the wrist, arched across (its edges towards the palm:
    # the back a low dome, highest over the middle finger's metacarpal, the palm cupped), thinner towards the fingers.
    # (The arch once bent the edges towards the back: it cancelled the lens's own curve and the back was a flat brick
    # with the knuckles buried in it.)
    arch = n - 2.2 * t * t
    # (profiles smoothed: a broken line drew a crease across the hand's back at each of its corners)
    half = _curve(a, [-0.005, 0.030, 0.085, 0.105], [0.0280, 0.0330, 0.0415, 0.0400], 0.010)
    # the palm's side, and the back's: the back falls from the wrist to the knuckles, where the metacarpals' heads stand
    # out of it
    palm_deep = _curve(a, [0.0, 0.050, 0.100], [0.0200, 0.0168, 0.0132], 0.012)
    back_deep = _curve(a, [0.0, 0.045, 0.090, 0.105], [0.0185, 0.0140, 0.0100, 0.0094], 0.010)
    side = np.clip(0.5 + arch / 0.008, 0, 1)                    # 0 the back, 1 the palm (blended: the field stays whole)
    deep = (back_deep + (palm_deep - back_deep) * side) * (0.5 + 0.5 * girth)
    half = half * (0.7 + 0.3 * girth)
    lo, hi = -0.014, 0.103
    # (its section a rounded lens, not a box: a box's flat top lay on the hand's back as a plate with corners; rounder
    # on the back, where the edges roll into the palm, than on the palm)
    expo = 2.15 + 0.45 * side
    rr = (np.abs((t - 0.001) / half) ** expo + np.abs(arch / deep) ** expo) ** (1 / expo)
    d = (rr - 1.0) * deep
    d = smax(d, np.maximum(lo - a, a - hi), 0.012)
    d = smin(d, ell(q, at(0.052, -0.002, 0.0045), (0.042, 0.0300, 0.0090)), 0.014)      # the palm's middle: hollow, but not a tray
    # the palm's pads: the ball of the thumb (the biggest: from the wrist to the thumb's knuckle), the heel under the
    # little finger, the row under the fingers; between them the palm is hollow
    d = smin(d, ell(q, at(0.035, 0.024, 0.0160), (0.039, 0.0225, 0.0178), sdf.rot_z(0.62)), 0.016)
    d = smin(d, ell(q, at(0.036, -0.0290, 0.0115), (0.038, 0.0135, 0.0140)), 0.016)
    d = smin(d, ell(q, at(0.096, 0.000, 0.0095), (0.0170, 0.0385, 0.0070)), 0.016)      # … and the web: on the palm's side the fingers begin a third down their first bone
    # the wrist: flat, the ulna's head on its back by the little finger's side, the radius's end by the thumb's
    d = smin(d, _flat(q, at(-0.050, 0.0, 0.0), at(0.008, 0.0, 0.0), 0.0206, 0.0196, at(0, 1, 0), 1.42), 0.022)
    d = smin(d, ell(q, at(-0.010, -0.0235, -0.0125), (0.0105, 0.0090, 0.0085)), 0.007)
    d = smin(d, ell(q, at(-0.004, 0.0270, -0.0040), (0.0130, 0.0070, 0.0085)), 0.007)
    # the extensor tendons: four cords under the back's skin, out from under the wrist's band and fanning to the
    # knuckles (the surface itself pushed out — added masses fused into lumps)
    back = np.clip((-n - 0.003) / 0.004, 0, 1)
    for name, start in (("index", 0.0085), ("middle", 0.0030), ("ring", -0.0030), ("little", -0.0085)):
        end = chains[name][0] + at(-0.008, 0.0, 0.0)
        a0, a1 = 0.006, end[0]
        s = np.clip((a - a0) / (a1 - a0), 0, 1)
        off = t - (start + (end[1] - start) * s)
        cord = np.exp(-(off / 0.0045) ** 2) * _step(a, a0, 0.045) * (1 - _step(a, a1 - 0.010, a1 + 0.004))
        d = d - 0.0006 * cord * back
    fingers = None
    for name, (_, _, links, wide, deep_, _) in FINGERS.items():
        wide, deep_ = wide * girth, deep_ * girth * FINGER_DEEP
        pts = chains[name]
        k = finger_hinge(name)
        r = (deep_, deep_ * 0.95, deep_ * 0.86, deep_ * 0.76)
        # its girth along its length: the joints broader than the shafts between them, tapering to the tip (two links
        # with straight sides met at a narrower joint: rings, a caterpillar)
        ends = np.cumsum([0.0] + [np.linalg.norm(pts[i + 1] - pts[i]) for i in range(3)])
        girth_at = ((0.0, 1.0), (0.45, 0.93), (1.0, 0.97), (1.45, 0.87), (2.0, 0.88), (2.5, 0.82), (3.0, 0.74))
        xs = [ends[int(g)] + (ends[min(int(g) + 1, 3)] - ends[int(g)]) * (g - int(g)) for g, _ in girth_at]
        f = None
        for i in range(3):
            # (the last link broader for its depth: a fingertip is a spatula — the nail flat on top, the pulp under it — not a capsule)
            seg = _flat(q, pts[i], pts[i + 1], r[i], r[i + 1], k, wide / deep_ * (1.12 if i == 2 else 1.0),
                        girth=lambda x, s0=ends[i], s1=ends[i + 1]: deep_ * _curve(s0 + (s1 - s0) * x, xs, [g for _, g in girth_at], 0.003))
            # (a fine blend: links of one radius meet smoothly by themselves, and a broad one swelled every joint into a ring)
            f = seg if f is None else smin(f, seg, 0.0012)
            u = (pts[i + 1] - pts[i]) / np.linalg.norm(pts[i + 1] - pts[i])
            palm = np.cross(k, u)                                       # the finger's palm side at this link
            mid = pts[i] + (pts[i + 1] - pts[i]) * (0.52 if i < 2 else 0.70)
            # its pad on the palm side (the last one is the fingertip's pulp)
            # (long and shallow, running into the next one: short full pads with notches at the joints read as beads on a string)
            pad = (links[i] * (0.60 if i < 2 else 0.54), wide * (0.86 if i < 2 else 1.02), r[i] * (0.46 if i < 2 else 0.76))
            frame = np.stack([u, k, palm], 1)
            f = smin(f, ell(q, mid + palm * r[i] * 0.34, pad, frame), 0.0045)
        # the knuckle: the metacarpal's head under the skin of the hand's back
        f = smin(f, ell(q, pts[0] + at(-0.002, 0.0, -0.0030), (0.0125, 0.0098, 0.0052)), 0.0075)
        fingers = f if fingers is None else np.minimum(fingers, f)       # (fingers do not melt into each other)
    d = smin(d, fingers, 0.0050)
    # the thumb: its first bone inside the ball of the thumb, two links broader than a finger's, a broad flat tip
    th, k = chains["thumb"], thumb_hinge()
    r = tuple(x * girth for x in (0.0136, 0.0118, 0.0106, 0.0089))
    tf = None
    for i in range(3):
        seg = _flat(q, th[i], th[i + 1], r[i], r[i + 1], k, 1.0 if i == 0 else 1.14)
        tf = seg if tf is None else smin(tf, seg, 0.0035)
    u = (th[3] - th[2]) / np.linalg.norm(th[3] - th[2])
    frame = np.stack([u, k, np.cross(k, u)], 1)
    tf = smin(tf, ell(q, th[2] + (th[3] - th[2]) * 0.60 + np.cross(k, u) * 0.0030, (0.0125, 0.0108, 0.0070), frame), 0.0035)   # its pulp
    tf = smin(tf, ell(q, th[2], (0.0100, 0.0112, 0.0098), frame), 0.0030)                                                    # its last joint
    d = smin(d, tf, 0.0075)
    d = smin(d, ell(q, at(0.064, 0.0330, 0.0050), (0.0200, 0.0130, 0.0055), sdf.rot_z(0.45)), 0.008)        # the web to the index
    return d


def forearm(p, girth=1.0, grow=0.0):
    """The forearm from the elbow to the wrist: a drumstick — the flexors' mass on the palm's and the little finger's
    side, the extensors' and the brachioradialis on the thumb's side, flat tendons above the wrist. `girth`: how
    thick (the wrist's bones stay: it thickens above them); `grow`: metres let out all round (a sleeve)."""
    e, w = J["elbow"], J["wrist"]
    u, t, n = forearm_frame()
    length = float(np.linalg.norm(w - e))
    q = np.stack([(p - e) @ u, (p - e) @ t, (p - e) @ n], -1)
    s = q[..., 0] / length
    wide = _curve(s, [-0.05, 0.05, 0.22, 0.50, 0.75, 1.0, 1.1], [0.040, 0.0445, 0.0490, 0.0415, 0.0345, 0.0318, 0.0318])
    deep = _curve(s, [-0.05, 0.05, 0.22, 0.50, 0.75, 1.0, 1.1], [0.037, 0.0400, 0.0425, 0.0352, 0.0265, 0.0206, 0.0200])
    # (its middle line leans to the thumb's side above — the brachioradialis — and to the palm's below the elbow)
    ct = _curve(s, [0.0, 0.25, 0.6, 1.0], [0.004, 0.006, 0.002, 0.0])
    cn = _curve(s, [0.0, 0.25, 0.6, 1.0], [0.002, 0.004, 0.001, 0.0])
    # (it runs out inside the upper arm and inside the wrist: an end cut square stood on the elbow as a ring)
    fade = _curve(s, [-0.30, -0.04, 1.0, 1.16], [0.30, 1.0, 1.0, 0.55])
    thick = _curve(s, [0.0, 0.7, 1.0], [girth, girth, 0.5 + 0.5 * girth])
    wide, deep = wide * fade * thick + grow, deep * fade * thick + grow
    r = np.sqrt(((q[..., 1] - ct) / wide) ** 2 + ((q[..., 2] - cn) / deep) ** 2)
    d = (r - 1.0) * np.minimum(wide, deep)
    d = smax(d, -q[..., 0] - 0.075, 0.03)
    d = smax(d, q[..., 0] - length - 0.035, 0.015)
    # the two cords of the wrist's palm side
    for off in (0.0075, -0.0055):
        cord = np.hypot(q[..., 1] - off, q[..., 2] - (_curve(s, [0.6, 1.0], [0.0215, 0.0170]))) - 0.0042
        d = smin(d, np.maximum(cord, np.maximum(0.62 * length - q[..., 0], q[..., 0] - length)), 0.006)
    return d


def upper_arm(p, cap=True, girth=1.0, grow=0.0, shoulder=None, broad=1.0):
    """The upper arm from the shoulder to the elbow: the deltoid's cap running to a point down the outer side, the
    biceps in front, the triceps behind, the elbow — two epicondyles and the olecranon's point. `girth`, `grow`: as the
    forearm's; `shoulder`: where the arm begins if not at the joint (a broader figure's is further out); `broad`: the
    deltoid's bulk."""
    s, e = (J["shoulder"] if shoulder is None else np.asarray(shoulder, float)), J["elbow"]
    hinge, back0, _ = elbow_frame()
    u = (e - s) / np.linalg.norm(e - s)
    out = hinge if hinge[0] > 0 else -hinge                               # away from the body
    out = out - u * (out @ u)
    out /= np.linalg.norm(out)
    back = np.cross(u, out)
    if back @ back0 < 0:
        back = -back
    length = float(np.linalg.norm(e - s))
    q = np.stack([(p - s) @ u, (p - s) @ out, (p - s) @ back], -1)        # down the arm, outward, backward
    x = q[..., 0] / length
    wide = _curve(x, [-0.1, 0.1, 0.5, 0.8, 1.0, 1.1], [0.043, 0.044, 0.0410, 0.0360, 0.0375, 0.037])
    deep = _curve(x, [-0.1, 0.1, 0.5, 0.8, 1.0, 1.1], [0.046, 0.049, 0.0480, 0.0400, 0.0360, 0.036])
    fade = _curve(x, [-0.22, -0.05, 1.0, 1.28], [0.55, 1.0, 1.0, 0.35])
    wide, deep = wide * fade * girth + grow, deep * fade * girth + grow
    r = np.sqrt((q[..., 1] / wide) ** 2 + (q[..., 2] / deep) ** 2)
    d = (r - 1.0) * np.minimum(wide, deep)
    d = smax(d, -q[..., 0] - 0.055, 0.03)
    d = smax(d, q[..., 0] - length - 0.075, 0.03)
    frame = np.eye(3)

    def at(*v):
        return np.array(v, float)
    g = girth
    d = smin(d, ell(q, at(0.56 * length, 0.000, -0.0210 * g), (0.085, 0.0300 * g + grow, 0.0300 * g + grow), frame), 0.028)     # the biceps
    d = smin(d, ell(q, at(0.40 * length, 0.004, 0.0210 * g), (0.100, 0.0320 * g + grow, 0.0290 * g + grow), frame), 0.028)      # the triceps
    if cap:
        d = smin(d, ell(q, at(0.020, 0.014 + 0.03 * (broad - 1), 0.000), (0.074, 0.0500 * broad * g + grow, 0.0560 * g + grow), frame), 0.030)   # the deltoid over the joint (a broad build's fuller and further out round the same joint) …
        d = smin(d, _flat(q, at(0.05, 0.030 * g, 0.0), at(0.47 * length, 0.030 * g, 0.004), 0.026 * g + grow, 0.010 * g + grow, at(0, 0, 1), 1.5), 0.030)   # … down to its point
    # the elbow's bones, each by itself (full and close together they stood round the elbow as a cuff)
    d = smin(d, ell(q, at(length, -0.0315 * g, 0.004), (0.0135, 0.0090 + grow, 0.0105 + grow), frame), 0.014)       # the inner epicondyle
    d = smin(d, ell(q, at(length, 0.0295 * g, 0.004), (0.0115, 0.0065 + grow, 0.0095 + grow), frame), 0.014)        # the outer one
    d = smin(d, ell(q, at(length + 0.006, 0.000, 0.0275 * g), (0.0190, 0.0115 + grow, 0.0105 + grow), frame), 0.014)   # the olecranon
    return d


def arm(p, girth=1.0, hand_girth=1.0, shoulder=None, broad=1.0):
    """The whole bare left arm."""
    return smin(sleeve(p, girth, 0.0, shoulder, broad), hand(p, hand_girth), 0.016)


def sleeve(p, girth=1.0, grow=0.0, shoulder=None, broad=1.0, cap=True):
    """The arm without the hand, `grow` metres let out: the bare arm at 0, what a sleeve lies on."""
    return smin(upper_arm(p, cap, girth, grow, shoulder, broad), forearm(p, girth, grow), 0.030)


# --------------------------------------------------------------------------- the skin's weights

def _step(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def weights(points, segments, radius, sd="L"):
    """{bone: weights} of the left arm's points: the upper arm, the forearm and the hand by the distance to their bones;
    the forearm's part shared down its length among forearm and forearm_twist.1…3; every finger on its own three bones
    (a point belongs to the finger it is nearest to; its weight passes from bone to bone across each joint and from the
    hand to the finger across the knuckle). Four bones a point."""
    from . import build
    p = np.array(points, float)
    base = build.weights(p, segments, [f"upper_arm.{sd}", f"forearm.{sd}", f"hand.{sd}"], radius)
    out = {b: np.array(w) for b, w in base.items()}
    chains = hand_chains()
    names = list(chains)
    n = len(p)
    near, own = np.full(n, 1e9), np.zeros(n, int)
    along = np.zeros((len(names), n, 3))
    for k, name in enumerate(names):
        pts = chains[name]
        best = np.full(n, 1e9)
        for i in range(3):
            d, _ = sdf.seg_dist(p, pts[i], pts[i + 1])
            ab = pts[i + 1] - pts[i]
            along[k, :, i] = ((p - pts[i]) @ ab) / np.linalg.norm(ab)
            best = np.minimum(best, d)
        own = np.where(best < near, k, own)
        near = np.minimum(near, best)
    for k, name in enumerate(names):
        mine = own == k
        a = along[k]
        if name == "thumb":             # its first bone is inside the palm: it takes the ball of the thumb as far as the thumb's flesh reaches
            w_in = _step(a[:, 0], -0.006, 0.020) * mine * _step(0.026 - near, 0.0, 0.012)
        else:
            w_in = _step(a[:, 0], -0.008, 0.007) * mine
        w23, w3 = _step(a[:, 1], -0.006, 0.006), _step(a[:, 2], -0.005, 0.005)
        for b in list(out):
            out[b] = out[b] * (1 - w_in)
        for i, w in enumerate((w_in * (1 - w23), w_in * w23 * (1 - w3), w_in * w23 * w3)):
            out[f"{name}.{i + 1}.{sd}"] = w
    return twist_split(out, points, sd)


def _lin(x, lo, hi):
    return np.clip((x - lo) / (hi - lo), 0, 1)


def twist_split(out, points, sd="L"):
    """A piece's weights ({bone: weights}, as humanlib.build.weights gives them) with the forearm's share spread down its
    length among forearm and forearm_twist.1…3 — skin, a sleeve, a cuff: whatever lies on the forearm turns with it by
    where it lies. The four strongest bones are kept."""
    key = f"forearm.{sd}"
    if key not in out:
        return out
    p = np.array(points, float)
    if sd == "R":
        p[:, 0] *= -1
    e, w_ = J["elbow"], J["wrist"]
    s = ((p - e) @ (w_ - e)) / ((w_ - e) @ (w_ - e))
    n = len(p)
    nodes = [at for at, _ in TWISTS] + [TWIST_WHOLE]
    hats = []
    for i in range(len(nodes)):
        up = _lin(s, nodes[i - 1], nodes[i]) if i else np.ones(n)
        down = 1 - _lin(s, nodes[i], nodes[i + 1]) if i + 1 < len(nodes) else np.ones(n)
        hats.append(np.minimum(up, down))
    total = np.maximum(sum(hats), 1e-9)
    out = dict(out)
    whole = np.asarray(out[key], float)
    out[key] = whole * hats[-1] / total
    for i in range(len(TWISTS)):
        out[f"forearm_twist.{i + 1}.{sd}"] = whole * hats[i] / total
    bones = sorted(out)
    m = np.stack([np.asarray(out[b], float) for b in bones], 1)
    if m.shape[1] > 4:
        m = np.where(m >= np.sort(m, axis=1)[:, -4][:, None], m, 0.0)
    m /= np.maximum(m.sum(1, keepdims=True), 1e-12)
    return {b: m[:, i] for i, b in enumerate(bones)}


def twist_bones():
    """The left forearm's twist bones: [(name without the side, head, tail)] along the forearm."""
    e, w_ = J["elbow"], J["wrist"]
    return [(f"forearm_twist.{i + 1}", e + (w_ - e) * (at - 0.14), e + (w_ - e) * at) for i, (at, _) in enumerate(TWISTS)]
