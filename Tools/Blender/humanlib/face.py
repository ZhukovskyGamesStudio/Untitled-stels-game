"""Heads: a skull, a jaw, cheekbones, a nose, lips and lids blended into one field, by the measurements of a real
head — and a `Face` of proportions that makes one person out of it (four of them: PEOPLE).

The head's own frame: metres from its centre, x to its left, -y the face, z up. Landmarks of the neutral head:
crown z +0.125, chin z -0.105; the brow y -0.097, the eyes z +0.008 (their centres 12 mm behind the brow), the nose's
tip y -0.117 z -0.033, the mouth z -0.062, the ears x 0.075. Everything is symmetric (|x|).
"""
import math
from dataclasses import dataclass, field

import numpy as np

from .sdf import cone, ell, gauss, rot_x, rot_y, rot_z, smax, smin, win


@dataclass
class Face:
    """One person's proportions (1.0 / 0.0 = the neutral head)."""
    skull_w: float = 1.0        # the breadth of the skull
    face_w: float = 1.0         # the breadth across the cheekbones
    face_len: float = 1.0       # the length of the lower face (nose to chin)
    jaw_w: float = 1.0          # the breadth between the jaw's corners
    jaw_sq: float = 0.5         # 0 a pointed oval … 1 a square jaw
    chin_w: float = 1.0
    chin_fwd: float = 0.0       # metres the chin juts
    cheekbone: float = 1.0      # how much the cheekbones stand out
    cheek: float = 1.0          # the fullness of the cheeks
    brow: float = 1.0           # the brow ridge
    forehead: float = 0.0       # metres the forehead bulges
    eye_gap: float = 1.0
    eye_size: float = 1.0
    eye_open: float = 1.0
    eye_tilt: float = 0.09      # radians the outer corner is higher
    eye_deep: float = 0.0       # metres the eyes sit deeper
    eye_z: float = 0.0          # metres the eyes sit higher on the face
    lid: float = 0.0            # 0 … 1 a heavy upper lid (it hangs over the eye's top)
    nose_len: float = 1.0
    nose_w: float = 1.0
    nose_out: float = 1.0       # how far the tip stands out
    nose_hump: float = 0.0      # metres of hump on the bridge
    nose_up: float = 0.0        # metres the tip is turned up
    mouth_w: float = 1.0
    lips: float = 1.0           # their fullness
    smile: float = 0.0          # metres the corners of the mouth are lifted
    folds: float = 0.3          # the creases from the nose to the mouth's corners (age)
    ear: float = 1.0
    neck: float = 1.0
    female: float = 0.0         # 0 a man's forms … 1 a woman's (a float: the character editor's slider runs between them)
    # the face's own crookedness, each about -1 … 1 (no face is its own mirror image): one eye higher, the mouth's line
    # tilted, the nose leaning to a side, the jaw shifted to a side, one eye less open, one ear higher
    asym: tuple = (0.0, 0.0, 0.0, 0.0, 0.0, 0.0)


# --------------------------------------------------------------------------- the head

EYE_R = 0.0122


def eye_centre(f: Face):
    return np.array((0.0315 * f.eye_gap, -0.0628 + f.eye_deep, 0.008 + f.eye_z))


def skew(p, f: Face):
    """A point of the real, crooked head in the straight head's space (the head's field is made symmetric and asked at
    these): Face.asym. Millimetres, as a real face's: an eye a millimetre and a half higher, the nose's tip as far off
    the middle, the jaw two."""
    a = f.asym
    p = np.asarray(p, float)
    if not any(a):
        return p
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    face_ = np.clip((-y - 0.015) / 0.045, 0, 1)                                              # the face, not the skull's back
    eyes = np.exp(-((z - 0.008) / 0.020) ** 2) * face_
    mouth = np.exp(-((z - mouth_z(f)) / 0.018) ** 2) * face_
    nose = np.exp(-((z + 0.022) / 0.024) ** 2) * np.exp(-(x / 0.030) ** 2) * np.clip((-y - 0.075) / 0.025, 0, 1)
    jaw = np.clip((-0.035 - z) / 0.045, 0, 1) * np.clip((0.03 - y) / 0.05, 0, 1)
    side = np.tanh(x / 0.012)
    ears = np.exp(-((np.abs(x) - 0.075) / 0.018) ** 2) * np.exp(-((y - 0.012) / 0.04) ** 2)
    out = np.array(p, float)
    out[..., 2] = (z + a[0] * 0.0016 * side * eyes + a[1] * 0.0016 * (x / 0.025) * mouth + a[5] * 0.0022 * side * ears
                   + a[4] * 0.10 * side * (z - 0.008 - f.eye_z) * np.exp(-((np.abs(x) - 0.0315) / 0.016) ** 2) * eyes)
    out[..., 0] = x + a[2] * 0.0017 * nose + a[3] * 0.0022 * jaw
    return out


def eye_at(f: Face, side):
    """Where an eye's ball really is (side: +1 the left, -1 the right): the straight head's place, unskewed."""
    e = eye_centre(f) * np.array((side, 1, 1))
    p = np.array(e, float)
    for _ in range(3):
        p = p - (skew(p, f) - e)
    return p


def _slit(q, f: Face, flat=False):
    """The almond between the lids: the lens between an upper and a lower arc (pointed corners, the upper lid more
    arched), bored straight through the lids; its outer corner a little higher. flat: the almond alone, as seen from
    the front (metres outside its outline, whatever the depth)."""
    e = eye_centre(f)
    d = q - np.array((e[0], e[1], e[2] - 0.0017))
    c, s = math.cos(f.eye_tilt), math.sin(f.eye_tilt)
    x, z = d[..., 0] * c + d[..., 2] * s, d[..., 2] * c - d[..., 0] * s
    # (at rest the upper lid covers the iris' top 1–2 mm and the lower one touches its bottom: the iris is 5 mm round the
    # ball's centre, the almond's middle 1.7 mm under it — with 6.0 / 4.7 mm the white showed under the iris all round, a stare)
    w, hu, hl = 0.0162 * f.eye_size, 0.0054 * f.eye_size * f.eye_open * (1 - 0.38 * f.lid), 0.0034 * f.eye_size * f.eye_open
    ru, rl = (w * w + hu * hu) / (2 * hu), (w * w + hl * hl) / (2 * hl)
    lens = np.maximum(np.hypot(x, z - (hu - ru)) - ru, np.hypot(x, z + (hl - rl)) - rl)
    if flat:
        return lens
    # bored only in front of the ball and of a floor 6 mm before its centre: the almond is wider than the ball, and a bore
    # straight through left black holes in the corners — now the corners are shallow pockets (the caruncle is painted in)
    # (its floor 1.2 mm under the ball's surface: at 0.4 mm the game's cut-down lids and the game's coarser ball let the
    # skin through the white in patches)
    ball = (EYE_R - 0.0012) - np.linalg.norm(q - e, axis=-1)
    floor = q[..., 1] - (e[1] - 0.006)
    return np.maximum(np.maximum(lens, ball), np.maximum(floor, -0.025 - (q[..., 1] - e[1])))


LIP_ARC = 13.0                          # how the lips' line bends back from the middle to the corners: metres per metre squared


def lips(q, f: Face, apart=False):
    """The two lips (their own volumes: the map of the face colours them); apart: the upper and the lower one."""
    z = -0.040 - 0.022 * f.face_len
    # the upper lip's Cupid's bow: two peaks either side of a dip over the middle (the whole lip follows it, so the line
    # of the mouth dips a little in the middle too, under the lip's tubercle)
    ax = np.abs(q[..., 0])
    q = np.array(q, float)
    q[..., 1] = q[..., 1] - LIP_ARC * ax * ax                                             # the lips' line bends back to the corners
    bow = 0.0019 * np.exp(-((ax - 0.0060 * f.mouth_w) / 0.0042) ** 2) - 0.0012 * np.exp(-(ax / 0.0030) ** 2)
    qu = np.array(q, float)
    qu[..., 2] = q[..., 2] - bow * np.clip((q[..., 2] - (z + 0.0036)) / (0.0044 * f.lips), 0, 1)   # (the top edge only: the line of the mouth stays shut)
    # (a lip's own height — 7 mm the upper, 9 the lower — and breadth: half as high and ending short of the corners,
    # they were a crease with paint on it)
    # In profile the upper lip is a wedge leaning forward — its most forward point at the vermilion's border, rolling
    # back and down to the line of the mouth, where it lies over the lower lip —, the lower lip leans the other way and
    # stands 1.5–2 mm behind the upper one (Ricketts' line: the upper lip 4 mm, the lower 2 mm behind the nose-tip to
    # chin line). Two upright ellipsoids were sausages one over the other: the lower one jutted as far as the upper (a
    # pout), and from the front the lit top of the lower lip read as a pale band under the line with a dark smear below.
    up = ell(qu, (0, -0.0935, z + 0.0034), (0.0300 * f.mouth_w, 0.0106, 0.0062 * f.lips), rot=_LIP_UP)
    lo = ell(q, (0, -0.0925, z - 0.0038), (0.0270 * f.mouth_w, 0.0090, 0.0070 * f.lips), rot=_LIP_LO)
    return (up, lo) if apart else np.minimum(up, lo)


_LIP_UP = rot_x(math.radians(-17))          # the upper lip's top forward (its axes' columns in the head's frame)
_LIP_LO = rot_x(math.radians(6))            # the lower lip's front a little down (more, and its underside was a cave: a dark slit under it)


def mouth_z(f: Face):
    return -0.040 - 0.022 * f.face_len


# The head's shell — the skull with the face's mask and the jaw as ONE volume given by its sections (heights; at each the
# profile's front and back, the half breadth, how square the section is, how much narrower its front is than its back),
# as the trunk is (humanlib/trunk.py): a sum of balls — a brain case, a forehead, a mask — had a ball's skull hanging over
# the neck, a box's face and no profile of its own. The numbers are a man's head 23 cm high, 19.5 long, 15.3 broad
# (anthropometric surveys: head length 19.5, breadth 15.2, across the cheekbones 14.0, across the jaw's corners 11);
# the profile: the forehead leaning back from the brows, the hollow at the nose's root, the lips' mound, the chin; behind:
# the skull's bump at the eyes' height, tucked in under it to the nape, then the jaw's back edge down to its corner.
_HZ = [-0.108, -0.100, -0.085, -0.066, -0.050, -0.033, -0.012, 0.008, 0.026, 0.046, 0.070, 0.095, 0.113, 0.124]
# (the forehead goes up from the brows 10–15 degrees off upright to the hairline — 6 cm — and only then turns back
# over the top; leaning back from the brows it was a ramp, the skull's top in its back third, its crown a point)
_HF = [-0.050, -0.074, -0.079, -0.086, -0.089, -0.088, -0.087, -0.087, -0.093, -0.094, -0.091, -0.079, -0.052, -0.014]
_HB = [-0.040, -0.026, 0.004, 0.030, 0.047, 0.068, 0.088, 0.099, 0.104, 0.107, 0.105, 0.094, 0.070, 0.038]
# (not narrower at the mouth and the jaw: 2–2.5 mm a side less, the game's faces — the base with the presets' shapes —
# came out gaunt with a pointed chin)
_HW = [0.016, 0.030, 0.0445, 0.0535, 0.0590, 0.0645, 0.0690, 0.0715, 0.0740, 0.0760, 0.0760, 0.067, 0.050, 0.026]
_HE = [2.2, 2.3, 2.4, 2.5, 2.35, 2.2, 2.1, 2.1, 2.15, 2.15, 2.15, 2.1, 2.05, 2.0]      # (the crown round, not a lid: squarer up there it was a block)
_HT = [0.08, 0.10, 0.12, 0.10, 0.12, 0.19, 0.22, 0.20, 0.19, 0.19, 0.22, 0.18, 0.12, 0.05]      # the front narrower than the back (an egg from above)


def _shell(q, f: Face):
    """The head's shell (q mirrored: x >= 0)."""
    from .arm import _curve
    x, y, z = q[..., 0], q[..., 1], q[..., 2]
    zz = np.where(z < -0.033, -0.033 + (z + 0.033) / f.face_len, z)                          # a long face is long under the nose
    front = _curve(zz, _HZ, _HF, 0.016)                                                      # (rounded well: a profile nearly broken at its points left rings round the skull)
    back = _curve(zz, _HZ, _HB, 0.016)
    # (eased in and out: passing from one breadth's factor to the next at a corner drew a line round the head there)
    upper = np.clip((zz + 0.005) / 0.070, 0, 1)                                              # the brain case
    upper = upper * upper * (3 - 2 * upper)
    lower = np.clip((-0.026 - zz) / 0.040, 0, 1)                                             # the jaw
    lower = lower * lower * (3 - 2 * lower)
    w = _curve(zz, _HZ, _HW, 0.016) * (1 + (f.skull_w - 1) * upper + (f.jaw_w - 1) * 0.8 * lower + (f.face_w - 1) * (1 - upper) * (1 - lower))
    # a woman's forehead stands upright and round over the brows; a man's leans back from them
    front = front + float(f.female) * (-0.005 * gauss(zz - 0.075, 0.028) + 0.006 * gauss(zz - 0.026, 0.012))   # (no brow's shelf at all)
    front = front - f.forehead * gauss(zz - 0.065, 0.035) - f.chin_fwd * gauss(zz + 0.095, 0.014)
    e = _curve(zz, _HZ, _HE, 0.020) + 0.5 * f.jaw_sq * lower
    yc, hd = (front + back) * 0.5, np.maximum((back - front) * 0.5, 1e-4)
    t = np.clip((yc - y) / hd, 0, 1)                                                         # 0 at the section's middle … 1 at its front
    w = w * (1 - _curve(zz, _HZ, _HT, 0.020) * t * t)
    r = (np.abs(x / w) ** e + np.abs((y - yc) / hd) ** e) ** (1 / e)
    d = (r - 1.0) * np.minimum(w, hd)
    d = smax(d, z - (0.1262 - 2.6 * (x * x + (y - 0.012) ** 2)), 0.012)                      # the crown: a shallow dome (cut level, it had a dimple's ring)
    return smax(d, (-0.108 * f.face_len + 0.033 * (f.face_len - 1)) - z, 0.012)


def head(p, f: Face, creases=True, straight=False):
    """The head without ears and hair: negative inside. (creases=False: without the creases that follow its surface — the
    surface they are laid on; straight: p is already in the straight head's space — `skew`.)"""
    q = np.array(p if straight else skew(p, f), float)
    q[..., 0] = np.abs(q[..., 0])
    L = f.face_len
    chin_z = -0.040 - 0.052 * L                                                             # the chin's centre
    d = _shell(q, f)                                                                         # the skull and the face: one volume by its sections
    d = smin(d, ell(q, (0, -0.058, -0.030 - 0.026 * L), (0.031, 0.034, 0.028)), 0.022)       # the muzzle: both jaws' teeth
    gon = np.array((0.049 * f.jaw_w, 0.006, -0.030 - 0.036 * L))                             # the jaw's corner
    chin = np.array((0.016 * f.chin_w, -0.070 - f.chin_fwd, chin_z))
    mid = gon + (chin - gon) * 0.5 + np.array((0.006 * f.jaw_sq, 0.0, -0.004 * f.jaw_sq))     # a square jaw bows out and down
    # (the jaw's border and branch are the shell's own sections: rods laid along them besides stood on the cheek as a
    # flange from the mouth's corner back to the ear, with a gutter under it)
    # (… and no knob at its corner either: on a full face it stood under the ear as a lump)
    d = smin(d, ell(q, (0, -0.077 - f.chin_fwd, chin_z - 0.001), (0.0245 * f.chin_w, 0.016, 0.0160)), 0.020)   # the chin: a round pad
    # the floor of the mouth, well inside the jaw's border (level with it, the jaw had no line: it ran into the neck)
    d = smin(d, ell(q, (0, -0.026, chin_z + 0.028), (0.028 * f.jaw_w, 0.040, 0.016)), 0.020)
    # A living face is its flesh over the bone: the cheekbone a soft turn under the eye's corner, the cheek full from
    # there down to the jaw, nothing sunk between them (bone standing out of hollow cheeks and temples is a skull —
    # the user's verdict on the first heads: "черепа прям видны")
    # (the fullness is the shell's own sections — _HW —: pads of flesh melted in beside the surface blew it up into a
    # hamster's cheeks, as round masses did the chest of the trunk)
    d = smin(d, ell(q, (0.049 * f.face_w, -0.050, -0.016), (0.020, 0.025, 0.0115 * f.cheekbone)), 0.030)   # cheekbones
    d = smin(d, cone(q, (0.056 * f.face_w, -0.042, -0.013), (0.069 * f.face_w, -0.002, -0.011), 0.0056, 0.0048), 0.030)   # … their arch to the ear
    d = smin(d, ell(q, (0.037, -0.059, -0.029 - 0.016 * L), (0.0200 * f.cheek, 0.0180 * f.cheek, 0.027)), 0.030)  # cheeks: the pad under the eye
    # (a pad sloping from the chin down to the throat, a chin 5 mm further forward and the cheek pad raised under the eye
    # made the game's faces a long pointed chin with a dark shadow under it, gaunt cheeks: don't)
    d = smin(d, cone(q, (0.0, -0.0885, 0.0255), (0.034, -0.080, 0.0280), 0.0046 * f.brow, 0.0026 * f.brow), 0.032)  # the brow ridge
    # (no hollow is cut at the temples: on a living head they are flat or full)
    e = eye_centre(f)
    # eye sockets: deep enough for the lids to stand in them as a ball's cover (flush with the face, the eyes were pasted on)
    d = smax(d, -ell(q, (e[0] + 0.001, -0.0940 + f.eye_deep, e[2] - 0.002), (0.0190, 0.0185, 0.0135)), 0.016)
    d = smax(d, -ell(q, (0.0140, -0.0915 + f.eye_deep, e[2] + 0.001), (0.0080, 0.0125, 0.0110)), 0.012)     # … deepest by the nose's root
    # the nose: the bridge from between the eyes down to the tip, the tip, the wings, the nostrils
    tip = np.array((0.0, -0.1025 - 0.0115 * f.nose_out, -0.008 - 0.0235 * f.nose_len + f.nose_up))
    root = np.array((0.0, -0.0825, 0.012))
    slight = 1.0 - 0.14 * float(f.female)                                                     # a woman's nose: a slighter bridge and tip
    d = smin(d, cone(q, root, tip, 0.0040 * slight, 0.0056 * slight), 0.013)
    d = smin(d, ell(q, (0, tip[1] + 0.025, (root[2] + 2 * tip[2]) / 3), (0.0108 * f.nose_w, 0.011, 0.020 * f.nose_len)), 0.022)   # its sides sloping to the cheeks
    if f.nose_hump:
        d = smin(d, ell(q, root + (tip - root) * 0.42 + np.array((0, -f.nose_hump, 0)), (0.0058, 0.0058, 0.010)), 0.008)
    d = smin(d, ell(q, tip + np.array((0, 0.0025, 0.0010)), (0.0055 * f.nose_w * slight, 0.0057 * slight, 0.0050 * slight)), 0.008)   # (6 mm balls: a heavy, drooping tip)
    wing = np.array((0.0124 * f.nose_w, tip[1] + 0.0140, tip[2] - 0.0042 - f.nose_up * 0.6))
    d = smin(d, ell(q, wing, (0.0056 * f.nose_w, 0.0088, 0.0058)), 0.0125)
    d = smin(d, cone(q, tip + np.array((0, 0.004, -0.004)), (0.0, tip[1] + 0.017, tip[2] - 0.0085), 0.0034, 0.0038), 0.004)   # the pillar between the nostrils
    d = smin(d, ell(q, (0, tip[1] + 0.0150, tip[2] - 0.0052), (0.0115 * f.nose_w, 0.0095, 0.0055)), 0.006)       # the nose's base
    d = smax(d, -ell(q, (0.0058 * f.nose_w, tip[1] + 0.0140, tip[2] - 0.0116 - f.nose_up * 0.5), (0.0029, 0.0062, 0.0027)), 0.0028)   # nostrils: they open downwards
    # (narrow, shallow teardrops opening downwards under the wings, not round bores: from the front and below those were
    # two black holes with the nose's base left as knobs under them)
    # (reaching 3.5 mm under the nose's base, they bored into the upper lip below it and left crumbs of skin there)
    # the mouth: its mound, the lips, the line between them, the dip under the nose and the one over the chin
    mz = mouth_z(f)
    d = smin(d, ell(q, (0, -0.0695, mz + 0.001), (0.040 * f.mouth_w, 0.0225, 0.027)), 0.022)          # (… and behind the lips: reaching their front it swallowed them)
    up, lo = lips(q, f, apart=True)
    d = smin(d, up, 0.003)                                                                   # (the upper lip's border clear: the vermilion's edge)
    d = smin(d, lo, 0.0045)                                                                  # (the lower one's softer, rolling into the chin)
    corner = np.array((0.0270 * f.mouth_w, -0.0790, mz - 0.0005 + f.smile))
    # (the corners are tucked in by the lips' own bend round the teeth: a pit cut there besides was a hole in each cheek)
    if creases:                                                                             # the line of the mouth, laid in the valley between
        d = smax(d, -_groove(q, _mouth_path(f), MOUTH_R), 0.0015)                           # the lips (a straight line missed the middle and
                                                                                            # bit pits in beside it)
    if creases:                                                                             # the philtrum, on the skin (a straight capsule
        d = smax(d, -_groove(q, _philtrum_path(f), PHILTRUM_R), 0.003)                      # dug a crumbling pit under the nose)
    d = smax(d, -ell(q, (0, -0.1025, mz - 0.0170), (0.016 * f.mouth_w, 0.0050, 0.0052)), 0.008)   # the dip over the chin (5 mm under the lower lip: 12 mm was a dark band)
    if f.folds and creases:
        # nose-to-mouth creases: a soft valley that follows the cheek's surface from the nose's wing to beside the mouth's
        # corner, deepest near the nose and fading to nothing at its end (a straight capsule left the skin in its middle
        # and dived 6 mm into the mouth's mound at its end: a dark pit by each corner)
        d = smax(d, -_groove(q, _fold_path(f), 0.0046), 0.006)
    # the eyes: lids over the ball, their crease, the slit
    d = smin(d, ell(q, e, (EYE_R + 0.0024,) * 3), 0.008)
    d = smin(d, ell(q, (e[0], e[1] - 0.0112, e[2] - 0.0082), (0.0125, 0.0036, 0.0030)), 0.004)             # the lower lid's roll
    if creases:                                                                             # the upper lid's crease, on the lid (a straight
        d = smax(d, -_groove(q, _crease_path(f)), 0.0025)                                   # capsule cut a crater where the face fell away)
    d = smax(d, -_slit(q, f), 0.0012)
    return d


GROOVE_R = 0.0024
_GROOVES = {}


MOUTH_R = 0.0012


def _groove(q, pts, r=GROOVE_R):
    """A crease along a path of capsule axes held off the skin (see _on_skin): the capsules' union, to carve out."""
    out = None
    for a, b in zip(pts[:-1], pts[1:]):
        seg = cone(q, a, b, r)
        out = seg if out is None else np.minimum(out, seg)
    return out


def _on_skin(f: Face, name, a, b, depth, r=GROOVE_R):
    """The axis of a crease that follows the skin: points on the line a→b brought onto the surface of the head without
    its creases straight along the line of sight (the line keeps its course), then held off it so a capsule of GROOVE_R
    bites exactly depth(t) into the skin (Newton steps along the field's gradient: the skin curves). A straight capsule
    left the skin in one place and dived into it in another — a crease that vanished midway and ended in a pit."""
    key = (name, repr(f))
    if key in _GROOVES:
        return _GROOVES[key]
    t = np.linspace(0, 1, 9)[:, None]
    pts = np.asarray(a, float) + (np.asarray(b, float) - np.asarray(a, float)) * t
    skin = lambda x: head(x, f, creases=False, straight=True)
    eps = 1e-4
    for _ in range(8):
        v = skin(pts)
        dy = (skin(pts + np.array((0, eps, 0))) - v) / eps
        pts[:, 1] -= v / np.where(np.abs(dy) < 0.2, -0.2, dy)
    v = skin(pts)
    g = np.stack([(skin(pts + np.eye(3)[i] * eps) - v) / eps for i in range(3)], -1)
    g /= np.linalg.norm(g, axis=-1, keepdims=True)
    hold = r - depth(t[:, 0])
    out = pts + g * hold[:, None]
    for _ in range(6):
        out = out + g * (hold - skin(out))[:, None]
    _GROOVES[key] = out
    return out


def _fold_path(f: Face):
    """The nose-to-mouth crease: from the nose's wing to beside the mouth's corner, deepest near the nose, nothing at
    the end."""
    tip = np.array((0.0, -0.1025 - 0.0115 * f.nose_out, -0.008 - 0.0235 * f.nose_len + f.nose_up))
    wing = np.array((0.0112 * f.nose_w, tip[1] + 0.0140, tip[2] - 0.0042 - f.nose_up * 0.6))
    mz = mouth_z(f)
    depth = lambda t: 0.0011 * f.folds * np.sin(np.pi * np.clip(t * 1.1 + 0.08, 0, 1)) ** 0.8 - 0.0003 * t ** 3
    return _on_skin(f, "fold", wing + np.array((0.0045, 0.0, 0.0015)), (0.0245 * f.mouth_w + 0.0085, -0.080, mz - 0.0015 + f.smile), depth)


def _mouth_path(f: Face):
    """The line of the mouth: from the middle to the corner, a millimetre deep, a little deeper into the corner."""
    mz = mouth_z(f)
    depth = lambda t: 0.0005 + 0.0002 * t * t
    return _on_skin(f, "mouth", (0.0, -0.13, mz - 0.0002), (0.0228 * f.mouth_w, -0.13, mz - 0.0005 + f.smile), depth, MOUTH_R)      # (inside the lips: run to their ends it went on over the cheek as a stitch)


PHILTRUM_R = 0.0030


def _philtrum_path(f: Face):
    """The philtrum: the shallow trough from under the nose down to the bow of the upper lip, fading at both ends."""
    tip = np.array((0.0, -0.1025 - 0.0115 * f.nose_out, -0.008 - 0.0235 * f.nose_len + f.nose_up))
    mz = mouth_z(f)
    depth = lambda t: 0.0006 * np.sin(np.pi * np.clip(t * 1.15 + 0.05, 0, 1)) ** 0.6 - 0.0002
    return _on_skin(f, "philtrum", (0.0, -0.13, tip[2] - 0.0125), (0.0, -0.13, mz + 0.0075), depth, PHILTRUM_R)


def _crease_path(f: Face):
    """The upper lid's crease: over the lid from the inner corner to the outer, fading out at both ends."""
    e = eye_centre(f)
    depth = lambda t: 0.0011 * np.sin(np.pi * np.clip(t * 1.1 - 0.05, 0, 1)) ** 0.7 - 0.0002
    up = 0.0112 - 0.0030 * f.lid                                                             # (a heavy lid's crease lies low, on the lashes)
    return _on_skin(f, "crease", e + np.array((-0.012, -0.03, up)), e + np.array((0.0140, -0.03, up - 0.0014)), depth)


def ear(p):
    """An ear in its own frame: x out of the head, y to the back, z up."""
    d = ell(p, (0.004, 0.002, 0.0), (0.0062, 0.0160, 0.0300))                             # the shell
    d = smin(d, ell(p, (0.003, -0.006, -0.0255), (0.0048, 0.0078, 0.0088)), 0.006)        # the lobe
    d = smin(d, ell(p, (-0.004, -0.008, -0.002), (0.009, 0.010, 0.020)), 0.006)           # where it grows from the head
    d = smax(d, -ell(p, (0.0105, -0.004, -0.005), (0.0066, 0.0080, 0.0110)), 0.004)       # the bowl
    d = smax(d, -ell(p, (0.0105, 0.004, 0.013), (0.0048, 0.0068, 0.0098)), 0.004)         # the hollow under the rim
    d = smin(d, ell(p, (0.0060, -0.0140, -0.006), (0.0038, 0.0038, 0.0048)), 0.003)       # the tragus
    # the helix: a roll round the shell's edge, from the top down the back to the lobe (not along the front, below)
    ring = (np.sqrt(((p[..., 1] - 0.002) / 0.0160) ** 2 + (p[..., 2] / 0.0300) ** 2) - 1.0) * 0.020
    rim = np.hypot(ring, p[..., 0] - 0.0085) - 0.0026
    d = smin(d, smax(rim, -(p[..., 2] + 0.016) - 0.6 * (p[..., 1] + 0.004), 0.004), 0.0028)
    d = smin(d, cone(p, (0.0098, 0.0030, -0.015), (0.0098, 0.0070, 0.010), 0.0030, 0.0024), 0.0028)   # the fold inside it
    d = smin(d, cone(p, (0.0098, 0.0070, 0.010), (0.0098, 0.0010, 0.019), 0.0022, 0.0018), 0.0025)    # … forking under the rim
    return d


EAR_AT = np.array((0.0735, 0.012, -0.002))
EAR_ROT = np.array(rot_z(math.radians(-25)) @ rot_x(math.radians(-15)))        # (leaning back as the jaw's branch does; upright, it was a handle)


def head_with_ears(p, f: Face):
    p = skew(p, f)
    q = p.copy()
    q[..., 0] = np.abs(q[..., 0])
    local = ((q - EAR_AT * np.array((f.skull_w, 1, 1))) @ EAR_ROT) / (0.93 * f.ear)
    return smin(head(p, f, straight=True), ear(local) * 0.93 * f.ear, 0.0035)


# --------------------------------------------------------------------------- hair

def _scalp(p, f, thick):
    """The head let out by `thick` metres: hair lying on it."""
    return head(p, f) - thick


def _face_cut(q, f, fringe=0.0, temple=0.0):
    """What a hairline leaves bare: the face from the forehead's hairline down, forward of the ears."""
    return ell(q, (0, -0.139, -0.040 + fringe), (0.094 - temple, 0.126, 0.128))


def _strands(p, amount=1.0):
    """Combed locks: ridges fanning out from the whorl at the back of the crown (0..1, 1 on a lock's crest)."""
    w = np.array((0.02, 0.045, 0.118))
    v = p - w
    e1 = np.array((1.0, 0.0, 0.0))
    e2 = np.array((0.0, -0.92, 0.39))
    phi = np.arctan2(v @ e2, v @ e1)
    r = np.linalg.norm(v, axis=-1)
    # many narrow locks, a little wavy and of uneven width (seven broad ones read as the segments of a pumpkin)
    locks = np.abs(np.sin(17.0 * phi + 12.0 * r + 1.4 * np.sin(29.0 * r + 3.0 * phi) + 0.9 * np.sin(5.0 * phi)))
    fine = 0.5 + 0.5 * np.sin(53.0 * phi + 64.0 * r + 2.0 * np.sin(11.0 * phi))
    v = 0.6 * locks ** 0.6 + 0.4 * fine
    return (1.0 - 0.55 * (1.0 - v)) * amount                  # (shallow: hair is a mass with a grain, not ropes)


def hair(p, f: Face, style: str):
    """Hair as a volume over the skull, thinning to nothing at the hairline, in combed locks. Styles: crop (short, a
    side parting), messy (longer on top, pushed forward), bob (to the jaw, a fringe), bun (pulled back to a knot at
    the nape), buzz (a few millimetres)."""
    p = np.asarray(p, float)
    q = p.copy()
    q[..., 0] = np.abs(q[..., 0])
    y, z = p[..., 1], p[..., 2]
    ear_hole = ell(q, (0.080 * f.skull_w, 0.014, -0.004), (0.019, 0.0180, 0.0280))
    nape = lambda low: -(z + 0.44 * (y + 0.02) + low) / 1.09                        # everything under the nape's line
    locks = _strands(p)

    def lying(thick, cut, low, groove=0.0010):
        """Hair of a thickness lying on the scalp inside a hairline: tapering to it, grooved between the locks."""
        edge = np.clip(np.minimum(cut, -nape(low)) / 0.036, 0.0, 1.0)               # 0 at the hairline … 1 well inside it: thinning to it, no rim
        edge = edge * edge * (3 - 2 * edge)
        d = head(p, f) - (0.0012 + thick * edge) + groove * (1.0 - locks) * edge
        d = smax(d, -(cut + 0.0022 * (locks - 0.75)), 0.0015)                       # (the hairline breaks into locks, a little)
        d = smax(d, nape(low) - 0.004 * (locks - 0.55), 0.003)
        return d

    if style == "buzz":
        return smax(lying(0.0030, _face_cut(q, f, 0.004, -0.002), 0.030, 0.0004), -ear_hole, 0.002)
    if style in ("crop", "messy"):
        top = 0.013 if style == "crop" else 0.012
        up = np.clip((z - 0.005) / 0.105, 0, 1)
        t = 0.0035 + top * up * up * (3 - 2 * up)                                   # short at the sides and the back (tapered, not a bowl), longer on top
        d = lying(t, _face_cut(q, f, 0.0 if style == "crop" else 0.004), 0.022)
        if style == "crop":
            d = smin(d, ell(p, (0.018, -0.060, 0.094), (0.048, 0.022, 0.016)) + 0.0016 * (1 - locks), 0.014)   # the fringe swept to one side
            d = smax(d, -cone(p, (-0.034, -0.085, 0.108), (-0.040, 0.020, 0.126), 0.0024), 0.005)              # the parting
        else:
            # a mop pushed forward: tapering locks from the crown that fall over the hairline and end in points (a blob
            # of an ellipsoid over the forehead ended in a blunt brim: a helmet, a bowl cut, from every side)
            for a, b, r in (((0.010, -0.025, 0.118), (-0.024, -0.090, 0.074), 0.0105), ((0.026, -0.030, 0.114), (0.030, -0.088, 0.072), 0.0095),
                            ((-0.012, -0.018, 0.121), (-0.048, -0.076, 0.078), 0.0090), ((0.042, -0.016, 0.110), (0.060, -0.068, 0.070), 0.0080),
                            ((-0.032, -0.010, 0.114), (-0.064, -0.050, 0.076), 0.0075), ((0.0, -0.040, 0.118), (0.006, -0.094, 0.080), 0.0085)):
                d = smin(d, cone(p, a, b, r, 0.0012) + 0.0016 * (1 - locks), 0.010)
        return smax(d, -ear_hole, 0.003)
    if style == "bob":
        t = 0.007 + 0.007 * np.clip((z - 0.0) / 0.08, 0, 1)
        d = head(p, f) - t + 0.0018 * (1 - locks)
        d = smin(d, ell(q, (0.066 * f.skull_w, 0.026, -0.040), (0.018, 0.054, 0.058)) + 0.0020 * (1 - locks), 0.022)   # the sides falling to the jaw
        d = smin(d, ell(p, (0, 0.066, -0.040), (0.064, 0.032, 0.058)) + 0.0020 * (1 - locks), 0.024)                   # the back
        d = smin(d, ell(p, (0.0, -0.064, 0.092), (0.058, 0.020, 0.014)) + 0.0016 * (1 - locks), 0.012)                 # the fringe: over the forehead, clear of the brows
        d = smax(d, -ell(q, (0, -0.150, -0.043), (0.096, 0.136, 0.126)), 0.006)                 # the face looks out of it, cheekbones and all
        d = smax(d, -(z + 0.080 + 0.008 * (locks - 0.5)), 0.004)                               # cut level at the jaw, in locks
        return d
    if style == "bun":
        t = 0.007 + 0.004 * np.clip((z - 0.02) / 0.07, 0, 1)
        d = lying(t, _face_cut(q, f, -0.008, -0.003), 0.036, 0.0014)   # (the hairline of a head, and a centimetre lower than a fringe's: combed back flat, hair that starts where the skull turns over is not seen from the front — a bare dome; a centimetre back at the temples — made under a beret — it had bald corners too)
        d = smin(d, ell(p, (0, 0.100, 0.010), (0.034, 0.030, 0.032)) + 0.0016 * (1 - locks), 0.014)   # the knot
        return smax(d, -ear_hole, 0.003)
    raise ValueError(style)


def beard_zone(q, f: Face):
    """Where a short boxed beard grows, as metres inside its outline (negative outside), for points mirrored to x >= 0:
    under the cheek line (from the sideburn in front of the ear, sagging a little, to above the mouth's corner), in front
    of the jaw's corner, above the neckline under the jaw (rising towards the ear)."""
    y, z = q[..., 1], q[..., 2]
    mz = mouth_z(f)
    t = np.clip((-0.010 - y) / 0.075, 0.0, 1.0)                       # 0 at the sideburn … 1 at the mouth's corner
    cheek_line = 0.006 + (mz + 0.008 - 0.006) * t - 0.009 * np.sin(np.pi * t)        # (it starts in the sideburn: no bare gap to the hair)
    chin_z = -0.040 - 0.052 * f.face_len
    neckline = chin_z - 0.030 + 0.42 * np.clip(y + 0.070, 0.0, 0.2)   # under the chin, rising to the jaw's corner
    return np.minimum(np.minimum(cheek_line - z, 0.014 - y), z - neckline)


def moustache_zone(q, f: Face):
    """Metres inside the moustache's outline: a soft crescent between the nose's base and the upper lip, drooping to
    just past the mouth's corners."""
    mz = mouth_z(f)
    x, y, z = q[..., 0], q[..., 1], q[..., 2]
    half_w = 0.034 * f.mouth_w
    mid = mz + 0.0130 - 0.0050 * (x / half_w) ** 2                    # its middle line droops towards the corners
    half_h = 0.0078 * np.sqrt(np.clip(1.0 - (x / half_w) ** 2, 0.0, 1.0)) + 0.0006
    return np.minimum(np.minimum(half_h - np.abs(z - mid), half_w - x), -0.064 - y)


def beard(p, f: Face, length=0.0050):
    """A short boxed beard and a moustache: hair lying on the jaw, fullest on the chin and thinning to nothing along
    the cheek line and the neckline (no edge: the skin under it is painted with its shadow), the lips bare. Its
    surface is plain — the hairs are painted and lit by their own roughness, not sculpted in stripes."""
    p = np.asarray(p, float)
    q = p.copy()
    q[..., 0] = np.abs(q[..., 0])
    y = q[..., 1]
    skin = head(p, f)
    inside = beard_zone(q, f)
    edge = np.clip(inside / 0.012, 0.0, 1.0)
    edge = edge * edge * (3 - 2 * edge)
    full = 0.55 + 0.45 * np.clip((-0.045 - y) / 0.03, 0.0, 1.0)        # fuller on the chin than on the cheeks
    tufts = 0.5 + 0.5 * np.sin(q[..., 0] * 190 + 2.2 * np.sin(q[..., 2] * 130)) * np.sin(q[..., 2] * 170 + 1.7 * np.sin(y * 150))
    mz = mouth_z(f)
    mouth = ell(q, (0, -0.094, mz - 0.0008), (0.0200 * f.mouth_w, 0.014, 0.0052 * f.lips))   # the lips and the corners of the mouth: bare
    bare = smin(lips(q, f) - 0.0014, mouth, 0.002)                     # metres outside the bare patch round the lips
    by_lips = np.clip(bare / 0.011, 0.0, 1.0)                          # the beard thins to the lips (a thick rim round them read as a mask's window)
    skin = smin(skin, ell(q, (0, -0.0900, mz - 0.0165), (0.017 * f.mouth_w, 0.0075, 0.0055)), 0.006)   # (hair fills the dip under the lower lip)
    # at its outline (and round the lips) the beard sinks SINK under the skin, so its edge is where it meets the skin, and
    # the cuts that bound it lie inside the head: ending in a sheet 0.4 mm over the skin (finer than the sculpt's 1.3 mm
    # cells) it tore into flaps and stood as a step all round in the game
    near_lips = np.clip((bare - 0.0004) / 0.0030, 0.0, 1.0)            # (it grows right up to the lips: a wide bare ring read as a mask's window)
    d = skin - (-SINK + (length * full * (0.25 + 0.75 * by_lips) + SINK) * edge * near_lips) + 0.0005 * tufts * edge
    d = smax(d, -(inside + 0.004), 0.002)
    tin = moustache_zone(q, f)
    te = np.clip(tin / 0.0030, 0.0, 1.0)
    te = te * te * (3 - 2 * te)
    # (the moustache keeps most of its thickness down to the lip: thinned like the beard, only a thin bar of it rose
    # above the skin, apart from the beard)
    tash = skin - (-SINK * 0.5 + (length * 0.75 * (0.65 + 0.35 * by_lips) + SINK * 0.5) * te * near_lips) + 0.0004 * tufts * te
    tash = smax(tash, -(tin + 0.004), 0.002)
    d = smin(d, tash, 0.003)
    d = smax(d, -(bare + 0.001), 0.002)
    return d


SINK = 0.0015


# --------------------------------------------------------------------------- the four people

@dataclass
class Person:
    face: Face
    hair: str
    hair_colour: tuple
    iris: tuple
    beard: bool = False
    stubble: float = 0.0        # 0..1 the shadow on the jaw
    brow_colour: tuple = None
    brow_thick: float = 1.0
    brow_arch: float = 1.0      # how high the brow's arc rises (0: a straight brow)
    brow_peak: float = 0.4      # where along the brow its arc is highest (0.3 near the nose … 0.75 far out: an angled brow)
    brow_slant: float = 0.0     # metres its tail lies higher than its head (negative: falling)
    brow_len: float = 1.0
    lip_colour: float = 0.5     # 0 pale … 1 painted
    freckles: float = 0.0
    eye_shadow: float = 0.2     # the darkness round the eyes (tired)


PEOPLE = {
    # Four faces told apart by their proportions before their details: a long narrow one, a broad short one, a round small
    # one, a heart — and by their eyes: deep-set and tired, small wide-set under heavy lids, big and round, long and
    # tilted up; each crooked in its own way (asym).
    # (Read as the editor's sliders over the pilot's head, whose own features are strong already: chosen by pictures there, half of
    # what the first sculpts took. The women's jaws go past what `Face` sculpts: a slider's end on top of the "sex" shape.)
    # the backend developer: a lean long face, a long nose with a hump, deep-set tired eyes, two days of stubble
    "backend": Person(Face(skull_w=0.98, face_w=0.94, face_len=1.08, jaw_w=0.94, jaw_sq=0.41, chin_w=0.97, chin_fwd=0.0018, cheekbone=1.0, cheek=0.94,
                           brow=1.09, eye_deep=0.0013, eye_size=0.99, eye_open=0.93, eye_tilt=0.04, eye_gap=0.98, lid=0.33,
                           nose_len=1.08, nose_out=1.08, nose_hump=0.0014, nose_w=0.96, lips=0.83, mouth_w=1.0, folds=0.22,
                           asym=(0.8, -0.6, 1.0, 0.5, 0.7, -0.6)),
                      "messy", (0.10, 0.075, 0.06), (0.30, 0.22, 0.13), stubble=0.8, brow_thick=1.0, eye_shadow=0.45,
                      brow_arch=0.45, brow_peak=0.5, brow_slant=0.0005, brow_len=1.0),                # straight, low
    # the QA engineer: a round small face, a short turned-up nose, big round eyes set a little low, freckles
    "qa": Person(Face(skull_w=0.97, face_w=0.97, face_len=0.89, jaw_w=0.66, jaw_sq=-0.28, chin_w=0.61, cheekbone=0.97, cheek=1.14, brow=-0.35,
                      forehead=0.0012, eye_size=1.19, eye_open=1.1, eye_tilt=0.08, eye_gap=0.99, eye_z=-0.0006,
                      nose_len=0.79, nose_w=0.66, nose_out=0.88, nose_up=0.0012, lips=1.48, mouth_w=0.98, smile=0.0006, folds=0.0, ear=0.94,
                      neck=0.86, female=True, asym=(0.5, 0.7, -0.4, 0.3, -0.8, 0.5)),
                 "bob", (0.19, 0.085, 0.04), (0.20, 0.42, 0.30), brow_thick=0.72, lip_colour=0.75, freckles=0.6, eye_shadow=0.1,
                 brow_arch=1.5, brow_peak=0.45, brow_slant=0.0, brow_len=0.92),                       # a high round arc, short
    # the sysadmin: a broad short square head, small wide-set eyes under heavy lids, a wide nose, a wide mouth
    "sysadmin": Person(Face(skull_w=1.04, face_w=1.07, face_len=0.96, jaw_w=1.12, jaw_sq=0.8, chin_w=1.18, cheekbone=0.97, cheek=1.15, brow=1.21,
                            eye_size=0.94, eye_open=0.91, eye_tilt=-0.01, eye_deep=0.0009, eye_gap=1.04, lid=0.27,
                            nose_w=1.15, nose_len=0.96, nose_out=0.98, lips=0.9, mouth_w=1.05, folds=0.3, ear=1.06, neck=1.12,
                            asym=(-0.6, 0.9, -0.7, -0.8, -0.5, 0.7)),
                       "buzz", (0.33, 0.20, 0.11), (0.25, 0.38, 0.52), beard=True, brow_thick=1.25, eye_shadow=0.3,
                       brow_arch=0.3, brow_peak=0.35, brow_slant=-0.0022, brow_len=1.06),             # heavy, flat, falling outwards
    # the designer: a heart — a broad forehead and cheekbones, a narrow jaw, a pointed chin —, long eyes tilted up, full lips
    "designer": Person(Face(skull_w=0.96, face_w=0.97, face_len=0.96, jaw_w=0.68, jaw_sq=-0.28, chin_w=0.65, chin_fwd=0.0005, cheekbone=1.23, cheek=1.0,
                            brow=-0.35, forehead=0.0015, eye_size=1.18, eye_open=1.03, eye_tilt=0.23, eye_gap=1.01, eye_z=0.0005,
                            nose_len=0.94, nose_w=0.72, nose_out=0.9, nose_up=0.0006, lips=1.51, mouth_w=1.01, folds=0.0, ear=0.92,
                            neck=0.84, female=True, asym=(-0.7, -0.5, 0.5, -0.4, 0.6, -0.5)),
                       "bun", (0.045, 0.04, 0.045), (0.16, 0.11, 0.07), brow_thick=0.78, lip_colour=1.0, eye_shadow=0.15,
                       brow_arch=0.55, brow_peak=0.55, brow_slant=0.0008, brow_len=1.04),             # an arched brow peaking over the eye (rising 4 mm out to a peak far out, the brows read as a scowl)
    # the one person every player is made of (the character editor's base: humanlib/morph.py makes a blend shape of
    # every parameter, the four above are presets of them): the neutral head, a little crooked, hair and beard baked
    # light and neutral — the game tints them the player's colour (HumanRig.ApplyLook)
    # (its skin clean: no brows, stubble, freckles or shadows — the game lays those per player from baked masks,
    # human.paint_head_masks and the Stealth/Skin shader)
    "base": Person(Face(asym=(0.4, -0.3, 0.4, 0.2, 0.3, -0.3)), "messy", (0.80, 0.80, 0.80), (0.30, 0.26, 0.20), stubble=0.0,
                   brow_colour=(0.07, 0.055, 0.045), brow_thick=0.0, eye_shadow=0.0, lip_colour=0.2),
}
# the station scientist of the old S16 look: a plain neutral man
PEOPLE["scientist"] = Person(Face(), "crop", (0.16, 0.12, 0.09), (0.3, 0.3, 0.25), stubble=0.4)
