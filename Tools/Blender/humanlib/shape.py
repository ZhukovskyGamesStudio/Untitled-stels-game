"""The character editor's sliders on the figure (humanlib/figure.py): every slider's end is a smooth warp of the space the
figure stands in, and its blend shape is that warp read at a mesh's vertices — the skin's, the clothes', the hair's and the
hats' alike. What lies on the body goes with the body: a warp cannot put one layer through another, whatever the garment and
whatever sliders are added up (each is far from folding the space: `folding` measures it).

Shape names (the game's HumanLookRules.Params): "<slider>+" / "<slider>-", and "sex" for the one that runs from this man to a
woman's forms. The joints stay where they are, so the takes play on any shape; the height is the rig's scale in the game.
Sizes are metres on the figure; `PARAMS` has the size of each slider's end, the rest of the numbers are where on him it is.
"""
import numpy as np

from . import figure

F = figure.FACE
_v = lambda *a: np.array(a, float)


def _step(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def _win(x, lo, up, down, hi):
    """0 … 1 over lo–up, 1 … 0 over down–hi."""
    return _step(x, lo, up) * (1 - _step(x, down, hi))


def _bump(p, c, r):
    """1 at c falling smoothly round it; `r`: the fall's radius, one or per axis."""
    return np.exp(-(((p - c) / np.asarray(r, float)) ** 2).sum(-1))


class Where:
    """Points of the rest pose and what part of the figure each is by (soft shares of a whole, smooth in space)."""

    def __init__(self, points):
        j = figure.joints()
        self.p = np.array(points, float)
        self.s = np.tanh(self.p[:, 0] / 0.004)                        # the side: -1 … 1 over the middle
        q = self.q = self.p * _v(0, 1, 1) + np.abs(self.p[:, :1]) * _v(1, 0, 0)
        self.z = q[:, 2]
        S, E, W = j["upper_arm.L"], j["forearm.L"], j["hand.L"]
        H, K, A = j["thigh.L"], j["shin.L"], j["foot.L"]
        self.S = S
        self.arm_out, self.arm_t = self._off(q, [S, E, W])              # the way out of the arm's axis, how far along it (0 the shoulder, 1 the elbow, 2 the wrist)
        self.leg_out, self.leg_t = self._off(q, [H, K, A])
        # the trunk's middle line, by height
        zs = [0.80, 0.95, 1.08, 1.24, 1.40, 1.50, 1.60, 1.80]
        ys = [0.000, 0.005, 0.010, 0.010, 0.020, 0.030, 0.012, 0.000]
        self.axis_y = np.interp(self.z, zs, ys)
        self.out = np.stack([q[:, 0], q[:, 1] - self.axis_y, np.zeros(len(q))], 1)      # … and the way out of it, level
        # an arm or the trunk: by whose surface is nearer (the arm about 5 cm round its axis, the trunk an oval)
        trunk = (np.hypot(q[:, 0] / 0.165, self.out[:, 1] / 0.115) - 1) * 0.135
        arm = np.linalg.norm(self.arm_out, axis=1) - 0.048
        self.arm = _step(trunk - arm, -0.035, 0.055) * _step(self.arm_t, 0.02, 0.50) * (1 - _step(self.z, 1.49, 1.53))
        self.leg = (1 - _step(self.z, 0.80, 0.94)) * (1 - self.arm)
        self.trunk = (1 - self.arm) * _step(self.z, 0.80, 0.94)
        self.head = _step(self.z, 1.50, 1.56)

    @staticmethod
    def _off(q, line):
        """(the way out of a limb's axis, how far along it): at a joint the two bones' are blended — switched, the space inside
        the bend tore."""
        D, O, T = [], [], []
        for i, (a, b) in enumerate(zip(line, line[1:])):
            ab = b - a
            k = ((q - a) @ ab) / (ab @ ab)
            k = np.clip(k, -1e9 if i == 0 else 0, 1e9 if i == len(line) - 2 else 1)
            O.append(q - (a + k[:, None] * ab))
            D.append(np.linalg.norm(O[-1], axis=1))
            T.append(i + k)
        w = np.exp(-(np.array(D) - np.min(D, 0)) / 0.012)
        w /= w.sum(0)
        return (np.array(O) * w[..., None]).sum(0), (np.array(T) * w).sum(0)

    def mirrored(self, off):
        """An offset worked out on the left half (x out from the middle) as the figure's."""
        return off * _v(0, 1, 1) + (off[:, :1] * self.s[:, None]) * _v(1, 0, 0)


# --------------------------------------------------------------------------- the build

def _section(w, kx, ky, share):
    return w.mirrored(w.out * _v(1, 0, 0) * (kx * share)[:, None] + w.out * _v(0, 1, 0) * (ky * share)[:, None])


def shoulders(w, k):
    """The girdle's breadth: the deltoids fuller about their joint, the trunk between them broader."""
    cap = np.exp(-(np.linalg.norm(w.q - w.S - _v(0.005, 0, -0.030), axis=1) / 0.095) ** 2)
    near = 1 / np.maximum(1, np.linalg.norm(w.q - w.S, axis=1) / 0.085)
    off = (w.q - w.S) * _v(1.0, 0.8, 0.45) * (k * 1.15 * cap * near)[:, None]
    off[:, 0] += k * 0.085 * _win(w.z, 1.20, 1.36, 1.43, 1.50) * _step(w.q[:, 0], 0.03, 0.17) * (1 - w.arm)
    return w.mirrored(off)


def chest(w, k):
    return _section(w, k, k * 1.05, _win(w.z, 1.06, 1.24, 1.34, 1.475) * w.trunk)


def waist(w, k):
    return _section(w, k * 0.92, k * 0.45, _win(w.z, 0.93, 1.08, 1.12, 1.27) * w.trunk)


def belly(w, k):
    front = _step(-w.out[:, 1], -0.02, 0.10)
    round_ = np.exp(-(w.q[:, 0] / 0.135) ** 2) * _win(w.z, 0.94, 1.08, 1.11, 1.28) * w.trunk
    off = np.zeros_like(w.q)
    off[:, 1] = -k * front * round_
    off[:, 0] = 0.18 * k * _step(w.q[:, 0], 0.02, 0.14) * _win(w.z, 0.96, 1.08, 1.11, 1.25) * w.trunk
    return w.mirrored(off)


def hips(w, k):
    share = _win(w.z, 0.62, 0.86, 0.98, 1.10) * (1 - w.arm)
    return _section(w, k, k * 0.95, share)


def limbs(w, k):
    """Arms and legs thicker about their bones; the wrists and the ankles half as much, the hands and the feet not."""
    arm = w.arm * _step(w.arm_t, 0.05, 0.40) * (1 - 0.55 * _step(w.arm_t, 1.2, 1.85)) * (1 - _step(w.arm_t, 1.88, 2.12))
    leg = w.leg * _step(w.leg_t, 0.05, 0.40) * (1 - 0.60 * _step(w.leg_t, 1.3, 1.9))
    off = w.leg_out * (k * leg)[:, None]
    off[:, 0] *= _step(w.q[:, 0], 0.0, 0.06)                              # (none across the middle: from both sides at once it folded a coat's skirts there)
    return w.mirrored(w.arm_out * (k * arm)[:, None] + off)


def neck(w, k):
    off = w.q - np.stack([np.zeros(len(w.q)), np.interp(w.z, [1.44, 1.50, 1.61], [0.032, 0.034, 0.014]), w.z], 1)
    r = np.linalg.norm(off, axis=1)
    top = 1.585 + 0.35 * np.clip(w.q[:, 1], -0.07, 0.07)                 # up to under the jaw in front, to the skull behind
    share = _step(w.z, 1.435, 1.49) * (1 - _step(w.z, top - 0.045, top)) * (1 - _step(r, 0.085, 0.15))
    return w.mirrored(off * (k * share)[:, None])


def soft(w, k):
    """Fat under the skin: everything a little fuller, the flanks and the lower belly most."""
    off = _section(w, 0.05 * k, 0.03 * k, _win(w.z, 0.90, 1.02, 1.30, 1.46) * w.trunk) + limbs(w, 0.07 * k)
    side = np.zeros_like(w.q)
    side[:, 0] = 0.012 * k * _step(w.q[:, 0], 0.05, 0.15) * _win(w.z, 0.95, 1.04, 1.06, 1.17) * w.trunk
    return off + w.mirrored(side) + belly(w, 0.004 * k)


def bust(w, k):
    off = np.zeros_like(w.q)
    off[:, 1] = -k * _bump(w.q, _v(0.080, -0.125, 1.285), (0.062, 0.110, 0.062)) * _step(-w.out[:, 1], -0.01, 0.09) * w.trunk
    return w.mirrored(off)


# --------------------------------------------------------------------------- the face

def _scale_x(w, k, share):
    off = np.zeros_like(w.q)
    off[:, 0] = w.q[:, 0] * k * share
    return w.mirrored(off)


def _push(w, way, share):
    return w.mirrored(_v(*way) * share[:, None])


def skull_w(w, k):
    share = np.maximum(_step(w.z, 1.655, 1.715), _step(w.q[:, 1], -0.01, 0.05) * _step(w.z, 1.60, 1.66))
    return _scale_x(w, k, share)


def face_w(w, k):
    """Across the cheekbones: the sides of the face, not the eyes, the nose and the mouth."""
    share = _win(w.z, 1.565, 1.635, 1.665, 1.735) * _step(w.q[:, 0], 0.036, 0.080) * (1 - 0.75 * _step(w.q[:, 1], 0.00, 0.07))
    return _scale_x(w, 0.75 * k, share)                      # (from the lids' outer corner out: begun nearer, it pressed them 2 mm into the ball)


def face_len(w, k):
    """From the nose's root of the lip to the chin: longer; the throat under the chin takes it up again."""
    top, low = 1.632, 1.560
    down = np.clip(top - w.z, 0, top - low)
    down = down * down / (down + 0.006)                                      # (an easy start)
    front = 1 - _step(w.q[:, 1], -0.03, 0.045)
    give = _step(w.z, 1.475, 1.555)
    off = np.zeros_like(w.q)
    off[:, 2] = -k * down * front * give
    return off


def jaw_w(w, k):
    share = _bump(w.q, _v(0.060, -0.018, 1.588), (0.034, 0.052, 0.034))
    return _scale_x(w, 0.80 * k, share * _step(w.q[:, 0], 0.018, 0.050))


def jaw_sq(w, k):
    """A square jaw: its corners out, down and a little forward (a pointed oval: the other way)."""
    corner = _bump(w.q, _v(0.060, -0.020, 1.580), (0.026, 0.036, 0.024))
    return _push(w, (0.0105 * k, -0.002 * k, -0.0070 * k), corner * _step(w.q[:, 0], 0.015, 0.045))


def chin_w(w, k):
    return _scale_x(w, 0.95 * k, _bump(w.q, F["chin"] + _v(0, 0.010, -0.004), (0.034, 0.030, 0.019)))


def chin_fwd(w, k):
    return _push(w, (0, -1.3 * k, 0), _bump(w.q, F["chin"] + _v(0, 0.005, -0.004), (0.026, 0.034, 0.022)))


def cheekbone(w, k):
    return _push(w, (0.0130 * k, -0.0110 * k, 0.003 * k), _bump(w.q, _v(0.056, -0.072, 1.645), (0.022, 0.026, 0.015)))


def cheek(w, k):
    return _push(w, (0.0150 * k, -0.0110 * k, -0.002 * k), _bump(w.q, _v(0.052, -0.066, 1.608), (0.024, 0.030, 0.022)))


def brow(w, k):
    return _push(w, (0, -0.0055 * k, -0.0008 * k), _bump(w.q * _v(1, 1, 1), _v(0.022, -0.105, 1.6845), (0.034, 0.030, 0.0105)))


def forehead(w, k):
    return _push(w, (0, -1.1 * k, 0), _bump(w.q, _v(0, -0.100, 1.728), (0.060, 0.045, 0.030)))


def _eye_zone(w, flat=0.45):
    """The eye and its lids whole (1 over them), falling over the socket; in front of the ball's middle and a little behind."""
    d = w.q - F["eye"]
    r = np.sqrt((d[:, 0] / 0.0265) ** 2 + (d[:, 2] / 0.0200) ** 2)
    return (1 - _step(r, flat, 1.25)) * (1 - _step(d[:, 1], 0.010, 0.030))


def eye_gap(w, k):
    return _push(w, (F["eye"][0] * k, 0, 0), _eye_zone(w, 0.70))


def eye_deep(w, k):
    return _push(w, (0, k, 0), _eye_zone(w, 0.70))


def eye_z(w, k):
    return _push(w, (0, 0, k), _eye_zone(w, 0.70))


def _lids(w, moved):
    """The lids moved in the face's plane by `moved(x out, z up)` → (dx, dz), sliding over the ball: near it a point keeps its
    distance from the ball's middle."""
    d = w.q - F["eye"]
    zone = _eye_zone(w, 0.75) * (1 - _step(d[:, 1], -0.004, 0.004))
    dx, dz = moved(d[:, 0], d[:, 2])
    off = np.stack([dx * zone, np.zeros(len(d)), dz * zone], 1)
    r0, to = np.linalg.norm(d, axis=1), d + off
    r1 = np.maximum(np.linalg.norm(to, axis=1), 1e-9)
    near = 1 - _step(r0, figure.EYE_R + 0.0035, figure.EYE_R + 0.0100)
    return w.mirrored(off + (to * (r0 / r1)[:, None] - to) * near[:, None])


SLIT_Z = 0.0006                          # the slit's middle over the ball's


def eye_size(w, k):
    return _lids(w, lambda x, z: (0.75 * k * x, k * (z - SLIT_Z)))


def eye_open(w, k):
    return _lids(w, lambda x, z: (0 * x, k * (z - SLIT_Z) * np.exp(-(z / 0.0150) ** 2)))


def eye_tilt(w, k):
    c, s = np.cos(k), np.sin(k)
    return _lids(w, lambda x, z: (x * (c - 1) - (z - SLIT_Z) * s, x * s + (z - SLIT_Z) * (c - 1)))


def lid(w, k):
    upper = lambda x, z: _win(z, -0.0025, 0.0044, 0.0062, 0.0155) * np.exp(-(x / 0.0150) ** 2)
    return _lids(w, lambda x, z: (0 * x, -0.0027 * k * upper(x, z)))


def _nose(w, z0, z1, wide=0.021):
    """The nose between two heights, its back and wings; not the cheeks."""
    return _win(w.z, z0 - 0.008, z0 + 0.004, z1 - 0.004, z1 + 0.012) * np.exp(-(w.q[:, 0] / wide) ** 4) * (1 - _step(w.q[:, 1], -0.106, -0.088))


def nose_len(w, k):
    root, base = 1.668, 1.616
    down = np.clip(root - w.z, 0, root - base)
    hold = _step(w.z, 1.600, base + 0.004)                                  # (the lip under it takes it up)
    off = np.zeros_like(w.q)
    off[:, 2] = -k * down * down / (down + 0.012) * hold * np.exp(-(w.q[:, 0] / 0.023) ** 4) * (1 - _step(w.q[:, 1], -0.106, -0.084))
    return off


def nose_w(w, k):
    return _scale_x(w, k, _win(w.z, 1.605, 1.620, 1.634, 1.664) * np.exp(-(w.q[:, 0] / 0.026) ** 4) * (1 - _step(w.q[:, 1], -0.104, -0.084)))


def nose_out(w, k):
    out = np.clip(-0.104 - w.q[:, 1], 0, 0.04)
    off = np.zeros_like(w.q)
    off[:, 1] = -k * (out + 0.004) * _nose(w, 1.615, 1.658)
    return off


def nose_hump(w, k):
    return _push(w, (0, -1.1 * k, 0), _bump(w.q, _v(0, -0.122, 1.6490), (0.0105, 0.022, 0.0095)))


def nose_up(w, k):
    return _push(w, (0, -0.15 * k, 1.1 * k), _bump(w.q, _v(0, -0.127, 1.6250), (0.017, 0.022, 0.0120)))


def mouth_w(w, k):
    return _scale_x(w, 1.25 * k, _bump(w.q * _v(0, 1, 1), _v(0, -0.105, F["mouth"][2]), (1, 0.030, 0.0140)) * np.exp(-(w.q[:, 0] / 0.036) ** 4))


def lips(w, k):
    """Fuller lips: each taller away from the mouth's line and rolled out."""
    z = w.z - F["mouth"][2]
    share = np.exp(-(z / 0.0100) ** 2) * np.exp(-(w.q[:, 0] / 0.0235) ** 4) * (1 - _step(w.q[:, 1], -0.100, -0.088))
    off = np.zeros_like(w.q)
    off[:, 2] = k * 0.95 * z * share
    off[:, 1] = -k * 0.0052 * share
    return off


def smile(w, k):
    """The mouth's corners up, out and a little back."""
    return _push(w, (0.6 * k, 0.4 * k, 1.5 * k), _bump(w.q, F["mouth_corner"] + _v(0.001, 0, 0), (0.0115, 0.022, 0.0120)))


def folds(w, k):
    """The creases from the nose's wings past the mouth's corners: the skin drawn in along them, the cheek beside them out."""
    a, b = _v(0.0195, -0.101, 1.6240), _v(0.0330, -0.092, 1.5985)
    t = np.clip(((w.q - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
    d = np.linalg.norm((w.q - a - t[:, None] * (b - a)) * _v(1, 0.5, 1), axis=1)
    c = _bump(w.q, _v(0.0345, -0.090, 1.6170), (0.0100, 0.020, 0.0130))
    return _push(w, (0.15, -0.6, 0), k * 0.006 * c) + _push(w, (0, 1, 0), k * 0.0060 * np.exp(-(d / 0.0050) ** 2) * _win(t, -0.01, 0.1, 0.9, 1.01))


def ear(w, k):
    at = F["ear"] + _v(-0.006, 0, 0)
    share = _bump(w.q, F["ear"], (0.026, 0.036, 0.042)) * _step(w.q[:, 0], 0.064, 0.074)
    return w.mirrored((w.q - at) * (1.6 * k * share)[:, None])


# Every slider: (name, its size at either end — metres, radians or a share). The names and the order are morph.PARAMS'
# (the game's HumanLookRules.Params). A side whose size is None has no shape.
PARAMS = [
    (shoulders, 0.15, 0.15), (chest, 0.13, 0.14), (waist, 0.30, 0.22), (belly, 0.075, 0.014), (hips, 0.12, 0.10), (limbs, 0.18, 0.16),
    (neck, 0.15, 0.15), (soft, 1.0, None), (skull_w, 0.08, 0.07), (face_w, 0.15, 0.15), (face_len, 0.15, 0.15), (jaw_w, 0.22, 0.20), (jaw_sq, 0.5, 0.5),
    (chin_w, 0.35, 0.35), (chin_fwd, 0.0045, 0.0045), (cheekbone, 0.25, 0.25), (cheek, 0.40, 0.40), (brow, 0.7, 0.7), (forehead, 0.0045, 0.004),
    (eye_gap, 0.07, 0.07), (eye_size, 0.16, 0.16), (eye_open, 0.32, 0.36), (eye_tilt, 0.22, 0.20), (eye_deep, 0.0025, 0.0022), (eye_z, 0.0022, 0.0022),
    (lid, 1.0, None), (nose_len, 0.18, 0.16), (nose_w, 0.28, 0.24), (nose_out, 0.22, 0.20), (nose_hump, 0.0030, None), (nose_up, 0.0040, 0.0028),
    (mouth_w, 0.10, 0.10), (lips, 0.35, 0.35), (smile, 0.0015, 0.0012), (folds, 0.3, 0.25), (ear, 0.10, 0.10),
]


def sex(w):
    """This man's body to a woman's: narrower shoulders and rib cage, a waist over broader hips, finer limbs and neck, a bust (the face is `sex_face`)."""
    return shoulders(w, -0.13) + chest(w, -0.09) + waist(w, -0.15) + hips(w, 0.07) + limbs(w, -0.11) + neck(w, -0.17) + bust(w, 0.030)


def head_size(w, k):
    """The whole head about its joint with the neck."""
    return (w.p - _v(0, 0.010, 1.560)) * (k * w.head)[:, None]


def taper(w, k):
    """The lower face drawn in towards the chin (an oval; the other way: a box)."""
    share = (1 - _step(w.z, 1.560, 1.640)) * _step(w.z, 1.490, 1.555) * (1 - _step(w.q[:, 1], 0.010, 0.060))
    return _scale_x(w, k, share)


def socket(w, k):
    """What lies between the brow and the upper lid fuller, and the brow with it further from the eye — its inner end most (low, it frowns)."""
    over = _bump(w.q, _v(0.031, -0.094, 1.6850), (0.021, 0.022, 0.0095))
    head = _bump(w.q, _v(0.0130, -0.106, 1.6800), (0.0120, 0.022, 0.0085))
    return _push(w, (0, -0.0030 * k, 0.0026 * k), over * (1 - _eye_zone(w, 0.80))) + _push(w, (0.0010 * k, -0.0004 * k, 0.0028 * k), head * (1 - _eye_zone(w, 0.80)))


def inner_corner(w, k):
    """The hollow between the nose's root and the inner corner of the eye, under the brow's head: filled."""
    return _push(w, (0, -0.0026 * k, 0), _bump(w.q, _v(0.0165, -0.0930, 1.6790), (0.0110, 0.0200, 0.0150)) * (1 - _eye_zone(w, 0.80)))


def nose_ball(w, k, r=0.0088):
    """The nose's end rounded: its planes and corners drawn towards one small ball."""
    d = w.q - _v(0, -0.1205, 1.6275)
    far = np.linalg.norm(d, axis=1)
    share = np.exp(-(far / 0.0165) ** 4) * _step(-d[:, 1], -0.007, 0.002)
    return w.mirrored(d * (k * share * (r / np.maximum(far, 0.004) - 1))[:, None])


def chin_round(w, k):
    """The dimple of the chin filled and its two corners taken off: one small round."""
    return (_push(w, (0, -0.0016 * k, 0), _bump(w.q, _v(0, -0.1060, 1.5720), (0.0050, 0.016, 0.0100)))
            + _push(w, (-0.0024 * k, 0.0022 * k, 0.0012 * k), _bump(w.q, _v(0.0165, -0.1000, 1.5670), (0.0085, 0.016, 0.0110))))


def lip_up(w, k):
    """The mouth nearer to the nose: a shorter upper lip."""
    return _push(w, (0, 0, k), _win(w.z, 1.562, 1.588, 1.603, 1.6135) * np.exp(-(w.q[:, 0] / 0.036) ** 4) * (1 - _step(w.q[:, 1], -0.092, -0.070)))


def sex_face(w):
    """This man's face to a woman's (the body's own form is `sex`): the brow ridge gone, the brow higher over a fuller lid, a round upright
    forehead; larger eyes; a short narrow nose with a small round end; full lips near it; full cheeks over an oval that ends in a small round chin."""
    return (head_size(w, -0.030) + brow(w, -1.6) + socket(w, 1.05) + inner_corner(w, 1.2) + forehead(w, 0.0050)
            + eye_size(w, 0.18) + eye_open(w, 0.15) + eye_tilt(w, 0.08)
            + nose_len(w, -0.17) + nose_w(w, -0.30) + nose_out(w, -0.30) + nose_ball(w, 0.60) + nose_up(w, 0.0012) + nose_hump(w, -0.0018)
            + lip_up(w, 0.0012) + lips(w, 0.50) + mouth_w(w, -0.05) + smile(w, 0.0016)
            + face_len(w, -0.14) + face_w(w, -0.03) + taper(w, -0.045) + jaw_w(w, -0.23) + jaw_sq(w, -0.95) + chin_w(w, -0.26) + chin_round(w, 1.0)
            + cheekbone(w, 0.20) + cheek(w, 0.40) + folds(w, -0.55) + ear(w, -0.14))


# The two women of the four template people, by the face's sliders on top of `sex_face` (the men's are read off the mannequin's: morph.presets)
FACES = {
    "qa": dict(face_w=0.2, face_len=-0.25, cheek=0.25, nose_len=-0.3, nose_w=0.1, nose_up=0.3, lips=0.2, eye_size=0.2, eye_gap=0.1, smile=0.4, ear=-0.3),
    "designer": dict(face_w=-0.1, face_len=0.25, cheekbone=0.6, cheek=-0.3, chin_fwd=0.2, brow=-0.2, eye_deep=-0.3, eye_tilt=0.6, eye_open=-0.1, lid=0.2, nose_out=0.1, lips=0.25),
}


def names():
    out = ["sex", "sex_face"]
    for fn, up, down in PARAMS:
        out += [fn.__name__ + "+"] + ([fn.__name__ + "-"] if down is not None else [])
    return out


def offsets(points):
    """{shape name: (n, 3) offsets} of points of the figure's rest pose."""
    w = Where(points)
    out = {"sex": sex(w), "sex_face": sex_face(w)}
    for fn, up, down in PARAMS:
        out[fn.__name__ + "+"] = fn(w, up)
        if down is not None:
            out[fn.__name__ + "-"] = fn(w, -down)
    return out


def folding(points, weights, h=2e-4):
    """How near a mix of shapes ({name: weight}) comes to folding the space at points: the least determinant of the warp's
    slope there (1: undisturbed, 0: flat, below 0: inside out)."""
    def at(q):
        o = offsets(q)
        return q + sum(o[n] * k for n, k in weights.items())
    p = np.asarray(points, float)
    J = np.stack([(at(p + e) - at(p - e)) / (2 * h) for e in np.eye(3) * h], -1)
    return np.linalg.det(J)
