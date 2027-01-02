"""The skin everybody shares: what lies between a clean sculpt and a person — blood and melanin by zone, pores, lines, oil, dirt;
no hair (stubble, brows and hair are cards, hair.py) — laid over the figure's own maps, on the same atlas (human_skin.py). What
makes a person is not in it: freckles, lips, the shadow round the eyes and the iris are masks that Stealth/Skin lays by the character
editor's sliders (paint1–3), the tone is the person's (HumanLookRules.SkinTone). A woman's skin is a colour of its own (soft_base: the same
skin with little of the sculpt's shade, the bags, the creases, the dirt), which the game lays over by the face's form: on her face the man's read as
a frown and hollow eyes, whatever its shape.

Run:  python Tools/Blender/human_pilot/skin.py <maps folder>     → skin_{base,soft_base,normal,mask,paint1,paint2,paint3}.png

Numbers: light skin is about sRGB (196, 148, 124) — the map times the player's tone, not a white map
with a tone over it; blood shows as red on the cheeks, nose, ears, knuckles and finger tips; the forehead is yellower; pores are 0.2–0.4 mm wide, a millimetre apart, largest on the nose and beside it; skin is
glossier down the middle of the face (0.5) than on the cheeks (0.38)."""
import copy
import glob
import hashlib
import os
import subprocess
import sys
import tempfile

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
from patterns import under_jaw  # noqa: E402
from maths import around, bump, step, unit  # noqa: E402
from texel import Sheet, dots, hexed, noise, to_linear, to_srgb  # noqa: E402

SIZE, EYE_PX = 2048, 320
EYE, MOUTH_Z = np.array((0.0304, -0.0800, 1.6676)), 1.5990             # (figure.FACE)
WAS = np.array((0.905, 0.862, 0.838))                                   # plain skin in the game's map, linear
PLAIN = np.array((0.655, 0.565, 0.590))                                 # … and here: times slot 0's tone, the albedo of light skin
FINGERS = ("thumb", "index", "middle", "ring", "little")


def figures():
    """The figure's own maps on the game's atlas (human_skin_maps.py), painted once for its sources as they are into a folder of their own."""
    key, up = hashlib.sha1(), os.path.join(HERE, "..")
    for path in [os.path.join(up, "human_skin_maps.py"), *sorted(glob.glob(os.path.join(up, "humanlib", "*.py"))), *sorted(glob.glob(os.path.join(up, "human_body", "*.[np][pn][gz]")))]:
        with open(path, "rb") as f:
            key.update(f.read())
    out = os.path.join(tempfile.gettempdir(), "usg_figure_skin_" + key.hexdigest()[:12])
    if not os.path.exists(out):
        with tempfile.TemporaryDirectory(dir=tempfile.gettempdir()) as work:
            painted = os.path.join(work, "maps")
            os.makedirs(painted)
            subprocess.run([sys.executable, os.path.join(up, "human_skin_maps.py"), painted], check=True)
            os.rename(painted, out)                                        # (whole or not there)
    return out


def sheet():
    """The skin's atlas as a Sheet, with the game's maps read on it: (sheet, colour, its normal map's normals, smoothness)."""
    d = np.load(os.path.join(HERE, "..", "human_body", "skin.npz"))
    x, tri, uv = d["x"].astype(float), d["tri"], d["uv"].astype(float)
    corner = x[tri]
    n = unit(d["form"][tri].astype(float))
    e1, e2, d1, d2 = corner[:, 1] - corner[:, 0], corner[:, 2] - corner[:, 0], uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    sign = np.where(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0] < 0, -1.0, 1.0)
    T = unit((e1 * d2[:, 1:] - e2 * d1[:, 1:]) * sign[:, None])
    part = np.zeros(len(x))
    part[tri] = d["piece"][:, None]
    flat = np.zeros(len(x))
    s = Sheet(dict(co=corner, normal=n, tangent=np.repeat(T[:, None], 3, 1), sign=sign, uv=uv, piece=np.repeat(d["piece"][:, None], 3, 1), key="co",
                   hi_co=x, hi_cut=x, hi_normal=unit(d["form"].astype(float)), hi_inner=flat, hi_piece=part, hi_ao=d["open"], hi_crest=flat), SIZE)
    s.bones = [str(b) for b in d["bones"]]
    s.weight = lambda b: sum(s.w[:, i] * d["w"][tri[:, i], s.bones.index(b)][s.tri] for i in range(3))
    s.mouth = d["mouth"][s.tri] > 0
    s.verts, s.vert_w = x, d["w"]
    read = lambda k: np.asarray(Image.open(os.path.join(figures(), f"human_base_skin_{k}.png")), np.float32)[s.on] / 255
    nm = read("normal")[:, :3] * 2.0 - 1
    return s, to_linear(read("base")[:, :3].astype(float)), nm, read("mask")


def head(s, soft=0.0):
    """Colour, relief and gloss of the face, the ears and the neck (soft: 1 — the colour of a woman's)."""
    p = s.co
    k = s.piece == 0
    side, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    face = k * step(-y, 0.030, 0.062)
    m = np.stack([side, y, z], 1)
    big, mid, fine = noise(p, 0.022, 1, 4), noise(p, 0.006, 2, 4, 0.6), noise(p, 0.0016, 3, 3, 0.7)
    eye = np.hypot((side - EYE[0]) / 0.0205, (z - EYE[2]) / np.where(z > EYE[2], 0.0062, 0.0125))
    over = np.interp(side, [0, 0.0045, 0.010, 0.016, 0.022, 0.0265], [0.0070, 0.0082, 0.0074, 0.0052, 0.0024, 0.0])
    under = np.interp(side, [0, 0.006, 0.012, 0.018, 0.0225, 0.0262], [0.0092, 0.0091, 0.0078, 0.0052, 0.0026, 0.0])
    h = z - MOUTH_Z
    lip = step(np.minimum(np.minimum(over - h, under + h), 0.0270 - side) + 0.0007 * mid, -0.0010, 0.0014) * (k & ~s.mouth & (y < -0.080))
    ear = k * bump(side - 0.082, 0.012) * bump(y - 0.010, 0.026) * bump(z - 1.648, 0.040)
    # blood
    red = 0.80 * around(m, (0.046, -0.088, 1.6370), (0.022, 0.05, 0.018)) + 0.95 * around(m, (0.0, -0.118, 1.6390), (0.014, 0.025, 0.013)) + 0.55 * around(m, (0.015, -0.10, 1.632), 0.010)
    red += 0.95 * ear + 0.45 * around(m, (0.0, -0.10, 1.566), (0.020, 0.04, 0.014)) + 0.12 * bump(eye - 1.0, 0.25) * (y < -0.05) + 0.25 * around(m, (0, -0.105, 1.700), (0.03, 0.04, 0.014))
    red += 0.35 * k * step(1.52 - z, 0, 0.05) * step(-y, -0.02, 0.03)                       # (a throat the sun got)
    red = np.clip(red * (0.85 + 0.45 * big) + 0.16 * mid + 0.05, 0, 1.2) * k
    s.shade(1 - red[:, None] * (0.04, 0.27, 0.25))
    s.shade(1 - (1 - 0.4 * soft) * (0.045 * np.clip(big, -1, 1) + 0.05 * np.clip(mid, -1, 1) * 0.8 + 0.035 * fine)[:, None] * k[:, None] * (0.8, 1.1, 1.3))
    s.shade(1 - (k * step(z, 1.690, 1.712) * (1 - step(z, 1.735, 1.76)))[:, None] * (0.0, 0.02, 0.10))           # the forehead yellower
    # under the eyes: thin skin over veins, a night without sleep
    bag = around(m, (0.030, -0.092, 1.6545), (0.0165, 0.03, 0.0065)) + 0.7 * around(m, (0.0175, -0.092, 1.663), (0.005, 0.03, 0.008))
    s.shade(1 - (1 - 0.75 * soft) * np.clip(bag * (0.9 + 0.3 * mid), 0, 1)[:, None] * (0.07, 0.085, 0.05))
    s.shadow = np.clip(bag * (0.9 + 0.3 * mid) + 0.55 * (1 - step(eye, 0.9, 2.0)) * (y < -0.05), 0, 1) * k
    # the lids: the socket's shade, a dark line at the lashes' roots, the wet rim
    s.shade(1 - ((0.30 - 0.18 * soft) * bump(eye - 1.10, 0.16) * (z > EYE[2]) * (y < -0.05) * k)[:, None] * (0.8, 1.0, 1.0))
    rim = (1 - step(eye, 0.90, 1.04)) * (y < -0.05) * k
    s.paint(rim, np.array((0.54, 0.385, 0.365)) * (1 + 0.1 * mid)[:, None])
    s.paint((0.55 + 0.20 * soft) * bump(eye - 1.0, 0.07) * step(z, EYE[2] + 0.001, EYE[2] + 0.003) * (y < -0.05) * k, np.array((0.14, 0.085, 0.07)))
    # lips
    s.shade(1 - lip[:, None] * np.array((0.11 - 0.05 * soft, 0.22 + 0.02 * soft, 0.19 - 0.02 * soft)))
    s.lips = lip
    crack = noise(np.stack([p[:, 0], z * 0.12, y * 0.12], 1), 0.0011, 9, 2, 0.7)
    s.shade(1 + lip * (0.10 * crack + 0.10 * mid))
    seam = lip * bump(h, 0.0011)
    s.shade(1 - 0.22 * seam[:, None] * (0.8, 1.0, 1.0))
    s.ao = np.where(s.mouth | (lip * bump(h, 0.002) > 0.3), np.maximum(s.ao, 0.55), s.ao)
    # freckles (a mask), broken veins by the nose
    f, own_ = dots(p, 0.0042, 0.0011, 11, 0.95)
    f2, own2 = dots(p, 0.0027, 0.0008, 12, 0.95)
    s.freckles = np.clip(step(f, 0.1, 0.8) * (own_ < 0.65) + 0.7 * step(f2, 0.1, 0.8) * (own2 < 0.45), 0, 1) * k * (1 - lip) * (eye > 1.1)
    s.freckles *= np.clip(1.2 * around(m, (0.034, -0.092, 1.646), (0.028, 0.05, 0.020)) + around(m, (0.0, -0.11, 1.645), (0.020, 0.04, 0.020)) + 0.5 * around(m, (0.0, -0.1, 1.71), (0.05, 0.06, 0.02)), 0, 1)
    vein = np.abs(noise(p, 0.0042, 13, 3, 0.6))
    s.shade(1 - ((0.30 - 0.2 * soft) * (1 - step(vein, 0.03, 0.10)) * around(m, (0.020, -0.100, 1.6330), 0.010))[:, None] * (0.2, 1, 0.9))
    # relief: pores, the fine criss-cross, lines where a face moves
    w = np.clip(1.0 * around(m, (0.0, -0.115, 1.642), (0.017, 0.03, 0.020)) + 0.95 * around(m, (0.030, -0.095, 1.632), (0.020, 0.04, 0.016)) + 0.55 * around(m, (0, -0.1, 1.71), (0.045, 0.05, 0.02)) + 0.22, 0, 1) * k * (1 - lip) * (eye > 1.12)
    big_pore, a = dots(p, 0.00135, 0.00050, 21, 0.9)
    small, _ = dots(p, 0.00085, 0.00036, 22, 0.9)
    s.height -= w * (0.00012 * big_pore * (a < 0.75) + 0.00005 * small)
    s.shade(1 - (1 - 0.5 * soft) * w * 0.13 * big_pore * (a < 0.75))
    mesh_ = np.minimum(np.abs(noise(p @ TURN, (0.0011, 0.0016, 0.0030), 23, 2)), np.abs(noise(p @ TURN.T, (0.0016, 0.0011, 0.0030), 24, 2)))
    s.height -= k * (1 - lip) * 0.00005 * (1 - step(mesh_, 0.0, 0.35))
    s.height += k * 0.00016 * noise(p, 0.0045, 25, 2) * (0.35 + 0.65 * w) * (1 - lip)
    warp = 0.0016 * noise(p, 0.028, 31, 2) + 0.0005 * noise(p, 0.007, 32, 2)
    folds = []
    for c, reach, deep in ((1.7010, 0.034, 0.00026), (1.7115, 0.042, 0.00034), (1.7225, 0.038, 0.00026), (1.7065, 0.016, 0.00016)):
        d = z - c - 0.0035 * np.cos(np.clip(side / 0.05, 0, 1) * np.pi) * -1 + warp
        folds.append((d, 0.00075, 0.5 * deep * bump(side, reach) * face * (0.7 + 0.5 * noise(p, 0.013, 33))))
    for sx, deep in ((0.0065, 0.00045), (-0.0058, 0.00034)):
        folds.append((p[:, 0] - sx - warp * 0.6 - 0.12 * (z - 1.69) * np.sign(sx), 0.0008, 0.5 * deep * bump(z - 1.6895, 0.0085) * face))
    for a, deep in ((-0.35, 0.00026), (0.02, 0.00034), (0.36, 0.00030), (0.72, 0.00018)):                    # crow's feet
        r, t = np.hypot(side - 0.0405, z - 1.6655), np.arctan2(z - 1.6655, side - 0.0405)
        folds.append(((t - a) * r + warp * 0.5, 0.0006, 0.5 * deep * step(r, 0.008, 0.012) * (1 - step(r, 0.016, 0.027)) * (side > 0.040) * face))
    for c, deep in ((1.6560, 0.00034), (1.6520, 0.00022)):                                                  # under the eyes
        folds.append((z - c - 6.0 * (side - 0.029) ** 2 * 2.2 + warp * 0.35, 0.0006, deep * bump(side - 0.028, 0.014) * face))
    folds.append((side - np.interp(z, [1.596, 1.606, 1.618, 1.632], [0.0385, 0.0350, 0.0290, 0.0212]) + warp * 0.6, 0.0016, 0.0004 * step(z, 1.594, 1.606) * (1 - step(z, 1.624, 1.636)) * face))
    for c, deep in ((1.5270, 0.00020), (1.5030, 0.00026), (1.4790, 0.00020)):                                # round the neck
        folds.append((z - c + 0.18 * side + warp * 1.6 - 0.2 * np.clip(y + 0.03, 0, 1), 0.0009, deep * k * step(0.035 - y, 0, 0.03)))
    for d, wide, deep in folds:
        # (a crease is soft: a valley a few times wider than its bottom, broken where the skin is slack)
        deep = deep * np.clip(0.75 + 0.7 * mid, 0.1, 1.3)
        g, valley = bump(d, wide), bump(d, wide * 3.2)
        s.height -= deep * (0.45 * g + 0.95 * valley)
        s.shade(1 - (1 - 0.8 * soft) * (np.clip(deep / 0.0006, 0, 1) * (0.16 * g + 0.16 * valley))[:, None] * (0.8, 1.0, 1.0))
    s.height -= lip * (0.00013 * np.clip(-crack, 0, 1) + 0.00016 * bump(noise(np.stack([p[:, 0], z * 0.10, y * 0.10], 1), 0.0024, 10, 2), 0.12))
    # gloss
    oily = np.clip(around(m, (0, -0.115, 1.650), (0.014, 0.03, 0.030)) + 0.75 * around(m, (0, -0.1, 1.708), (0.036, 0.05, 0.016)) + 0.35 * around(m, (0, -0.1, 1.566), (0.018, 0.04, 0.010)), 0, 1)
    s.smooth = np.where(k, 0.40 + 0.12 * oily - 0.10 * w * big_pore + 0.03 * mid + 0.06 * bump(eye - 1.15, 0.25) * (y < -0.05), s.smooth)
    s.smooth += (0.52 - 0.06 * crack - s.smooth) * lip
    s.paint(rim, s.colour, 0.58)
    s.n = unit(s.n + (s.N - s.n) * (0.75 * (1 - step(eye, 1.0, 1.2)) * (y < -0.05) * k)[:, None])
    # dirt: rubbed over the brow and a cheek with the back of a hand, washed out of nothing — it stays in the folds, at the hairline, round the neck
    smear = np.clip(0.55 * noise(p @ TURN, (0.030, 0.012, 0.012), 51, 4, 0.6) + 0.35 * noise(p, 0.003, 52, 3, 0.7), -1, 1)
    where = 0.45 * around(p, (-0.050, -0.075, 1.625), (0.022, 0.05, 0.020)) + 0.40 * around(p, (0.030, -0.10, 1.722), (0.030, 0.05, 0.014)) + 0.35 * around(p, (0.040, -0.06, 1.580), (0.022, 0.05, 0.014))
    where += 0.55 * step(1.545 - z, 0, 0.05) + 0.35 * step(z, 1.728, 1.745) + 0.5 * ear * step(0.75 - s.ao, 0, 0.5) + 0.12
    dirt = np.clip(where * (0.42 + 0.9 * smear), 0, 0.75) * k * (1 - 0.8 * lip) * (eye > 1.0) * ~s.mouth
    s.paint((0.50 - 0.25 * soft) * dirt, hexed("6b5a49") / TONE, 0.28)


def hands(s):
    """Joints, knuckles and nails; hands that have been digging through other people's houses."""
    p, k = s.co, s.piece > 0
    big, mid, fine = noise(p, 0.020, 61, 4), noise(p, 0.005, 62, 4, 0.6), noise(p, 0.0013, 63, 3, 0.7)
    s.shade(1 - (k * (0.05 * big + 0.06 * mid + 0.04 * fine))[:, None] * (0.8, 1.1, 1.2))
    joint, tip, wrinkle, back, nail, bed = np.zeros((6, len(p)))
    broken = step(noise(p, 0.0045, 68, 2), -0.7, 0.5)                              # (no line runs all the way across)
    for sd, piece in (("L", 1), ("R", 2)):
        on = s.piece == piece
        name = lambda f, i: f"{f}.{i}.{sd}"
        mine = lambda b, much: s.verts[s.vert_w[:, s.bones.index(b)] > much]
        hand = mine("hand." + sd, 0.7).mean(0)
        way_out = np.array((1.0 if hand[0] > 0 else -1.0, 0, 0))
        middle = mine(name("middle", 1), 0.5).mean(0)
        along_hand = unit(middle - hand)
        across_hand = unit(mine(name("index", 1), 0.5).mean(0) - mine(name("little", 1), 0.5).mean(0))
        out = unit(np.cross(along_hand, across_hand))
        out = out if out @ way_out > 0 else -out                                       # (the back of a hanging hand looks away from the body)
        dorsal = s.N @ out
        back += on * step(dorsal, 0.0, 0.5)
        for f in FINGERS:
            for i in (1, 2, 3):
                w = s.weight(name(f, i)) * on
                before = s.weight(name(f, i - 1) if i > 1 else "hand." + sd) * on
                j = np.clip(4 * w * before, 0, 1)
                pv = mine(name(f, i), 0.6)
                c = pv.mean(0)
                axis = np.linalg.svd(pv - c, full_matrices=False)[2][0]
                axis = axis if axis @ (c - hand) > 0 else -axis
                run = (p - c) @ axis
                joint += j
                own_out = out if f != "thumb" else unit(out * 0.55 + across_hand * 0.83)
                own_out = unit(own_out - axis * (own_out @ axis))
                d = s.N @ own_out
                rows = np.abs(np.sin(run * np.pi / 0.00155 + 1.6 * noise(p, 0.004, 64, 2)))
                wrinkle += j ** 1.6 * step(d, 0.1, 0.6) * (1 - rows) ** 1.2 * broken * (0.75 if i > 1 else 0.10)
                wrinkle += 0.9 * j * step(-d, 0.1, 0.6) * bump(run - np.median(run[j > 0.8]) if (j > 0.8).any() else 1.0, 0.0008)
                if i == 3:
                    end = np.percentile((pv - c) @ axis, 99)
                    tip += on * (w > 0.5) * step(run, end - 0.022, end - 0.004)
                    cross = (p - c) @ np.cross(axis, own_out)
                    half = 0.0062 if f == "thumb" else 0.0040 if f == "little" else 0.0050
                    long = 0.0120 if f == "thumb" else 0.0092
                    q = np.maximum(np.abs(cross) / half, np.abs(run - (end - 0.0035 - long / 2)) / (long / 2))
                    q = np.maximum(q, (np.hypot(cross / half, (run - (end - 0.0035 - long / 2)) / (long / 2)) / 1.18))
                    here = on * (w > 0.5) * (d > 0.25)
                    nail = np.maximum(nail, here * (1 - step(q, 0.93, 1.0)))
                    bed = np.maximum(bed, here * bump(q - 1.04, 0.10))
                    s.shade(1 - 0.40 * here * bump(run - (end - 0.0034), 0.0007) * (q < 1.15))
    red = np.clip(0.55 * joint * (0.4 + 0.6 * back) + 0.65 * np.clip(tip, 0, 1) + 0.14 * mid + 0.15 * (1 - np.clip(back, 0, 1)), 0, 1) * k
    s.shade(1 - red[:, None] * (0.03, 0.24, 0.22))
    s.height -= k * 0.00016 * np.clip(wrinkle, 0, 1)
    s.shade(1 - k * 0.26 * np.clip(wrinkle, 0, 1))
    mesh_ = np.minimum(np.abs(noise(p @ TURN, (0.0012, 0.0017, 0.003), 65, 2)), np.abs(noise(p @ TURN.T, (0.0017, 0.0012, 0.003), 66, 2)))
    s.height -= k * 0.000045 * (1 - step(mesh_, 0.0, 0.35)) * (1 - nail)
    s.shade(1 - k * 0.07 * (1 - step(mesh_, 0.0, 0.3)) * (1 - nail))
    vein = np.abs(noise(p * (1, 1, 0.45), 0.017, 67, 2))
    v = k * np.clip(back, 0, 1) * (1 - step(vein, 0.02, 0.16)) * (1 - np.clip(tip + joint, 0, 1))
    s.height += 0.00045 * v
    s.shade(1 - v[:, None] * (0.12, 0.05, 0.02))
    # nails: a paler plate in a fold, the dirt under and round it
    s.paint(0.50 * nail, np.array((0.60, 0.47, 0.47)) * (1 + 0.05 * mid)[:, None], 0.58)
    s.height += 0.00025 * nail - 0.00030 * bed
    s.shade(1 - 0.22 * bed)
    # dirt into every line, grease on the pads, a cut across a knuckle
    grime = np.clip(0.38 + 0.55 * noise(p, 0.012, 71, 4, 0.65) + 0.8 * np.clip(wrinkle, 0, 1) + 0.35 * bed + 0.5 * step(0.55 - s.ao, 0, 0.4) + 0.35 * np.clip(tip, 0, 1), 0, 1.4)
    s.paint(np.clip(0.30 * grime, 0, 0.6) * k * (1 - 0.4 * nail), hexed("5c4a3a") / TONE, 0.30)
    s.smooth = np.where(k & (nail < 0.5), 0.36 + 0.05 * mid - 0.04 * np.clip(wrinkle, 0, 1), s.smooth)


def eyeball(size):
    """An eye from the front in the atlas' square: (linear colour, smoothness, normal). Wet, veined, an iris of neutral grey with fibres and a dark rim
    (its colour is the player's: Stealth/Skin lays _IrisColor / 0.62 over the mask), and that mask."""
    g = ((np.arange(size) + 0.5) / size * 2 - 1) * 1.06
    ex, ez = np.meshgrid(g, -g)
    r, a = np.hypot(ex, ez), np.arctan2(ez, ex)
    q = np.stack([ex.ravel(), ez.ravel()], 1)
    n = lambda s_, seed, o=3: noise(q, s_, seed, o).reshape(r.shape)
    iris_r, pupil_r = 0.425, 0.165
    far = np.clip((r - 0.45) / 0.5, 0, 1)
    c = np.array((0.50, 0.445, 0.395)) * (1 - far[..., None] * (0.22, 0.44, 0.46)) * (1 + 0.05 * n(0.2, 1))[..., None]
    wander = a + 0.35 * n(0.35, 2)
    vein = np.abs(noise(np.stack([wander.ravel() * 2.2, r.ravel() * 0.9], 1), 0.16, 3, 3)).reshape(r.shape)
    c *= 1 - ((1 - step(vein, 0.02, 0.13)) * step(r, 0.55, 0.95))[..., None] * (0.10, 0.45, 0.42)
    k = np.clip((r - pupil_r) / (iris_r - pupil_r), 0, 1)
    fibre = noise(np.stack([a.ravel() * 0.9, r.ravel() * 0.28], 1), 0.030, 4, 3, 0.7).reshape(r.shape)
    crypt = noise(np.stack([a.ravel() * 0.6, r.ravel()], 1), 0.09, 5, 2).reshape(r.shape)
    iris = np.array((0.125, 0.125, 0.125)) * (1 + 0.55 * fibre + 0.25 * crypt)[..., None]
    iris = iris + (np.array((0.205, 0.165, 0.120)) * (1 + 0.5 * fibre)[..., None] - iris) * (bump(k - 0.22, 0.24))[..., None]     # (warmer round the pupil whatever the colour)
    iris *= (1 - 0.75 * step(k, 0.78, 1.0))[..., None]
    iris *= (1 + 0.40 * step(-ez, 0.05, 0.35) * (1 - step(k, 0.8, 1)))[..., None]                       # (light falls through the cornea onto its lower half)
    edge = 1 - step(r, iris_r - 0.030, iris_r + 0.022)
    c = c + (iris - c) * edge[..., None]
    c = c * step(r, pupil_r - 0.018, pupil_r + 0.018)[..., None] + 0.004
    c *= (1 - 0.72 * step(ez, -0.06, 0.36) - 0.15 * step(-ez, 0.25, 0.55))[..., None]                          # the lids' shade
    # (the cornea stands out of the ball, rounder than it: 7.8 mm to 12 — a smaller, sharper glint)
    out = 0.54 * (1 - step(r, iris_r * 0.9, iris_r * 1.12))
    normal = np.stack([ex * out, ez * out, np.ones_like(ex)], -1)
    return np.clip(c, 0.003, 0.9), np.where(r < 0.5, 0.93, 0.86), unit(normal) * 0.5 + 0.5, edge


TONE = to_linear(np.array((0.93, 0.76, 0.62)))
TURN = np.linalg.qr(np.array(((0.8, 0.5, 0.33), (-0.45, 0.86, -0.2), (0.3, 0.1, 0.95))))[0]


def skinned(s, colour, nm, mask, soft):
    """The sheet painted: the figure's own maps, then the head and the hands over them."""
    s.height, s.metal, s.smooth = np.zeros(len(s.co)), np.zeros(len(s.co)), np.full(len(s.co), 0.4)
    s.ao = np.clip(mask[:, 1].astype(float), 0, 1)
    vary = colour / WAS
    lum = vary @ (0.2126, 0.7152, 0.0722)
    jaw = under_jaw(s.co) * (s.piece == 0)                               # (head.py softens this crease: neither its shade nor its line stays)
    lum += (np.maximum(lum, 0.92) - lum) * 0.8 * jaw
    s.ao += (np.maximum(s.ao, 0.8) - s.ao) * 0.7 * jaw
    s.colour = PLAIN * np.clip(vary / np.maximum(lum[:, None], 1e-3), 0.7, 1.4) ** 0.5 * np.clip(lum, 0.12, 1.12)[:, None] ** np.where(s.piece == 0, 0.8 - 0.6 * soft, 0.7)[:, None]
    # (the figure's own relief, its painted-on light a little calmer)
    n = nm.astype(float)
    n[:, :2] *= 0.9
    n[:, :2] *= (1 - 0.9 * jaw)[:, None]
    s.n = unit(s.T * n[:, :1] + s.B * n[:, 1:2] + s.N * np.maximum(n[:, 2:], 0.2))
    head(s, soft)
    hands(s)
    s.colour = np.clip(s.colour, 0.01, 0.95)
    return s


def main():
    out = sys.argv[1]
    s, *maps = sheet()
    hers = skinned(copy.copy(s), *maps, 1.0)
    dark = np.where(s.piece == 0, 0.12, 0.35)[:, None]
    hers = hers.image(to_srgb(hers.colour * (1 - dark + dark * np.clip(hers.ao, 0, 1)[:, None] ** 0.8)))
    s = skinned(s, *maps, 0.0)
    s.save(out, "skin", dark=0.35)
    Image.fromarray((np.clip(hers, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, "skin_soft_base.png"))
    # the eyes' square
    c = (slice(SIZE - EYE_PX, SIZE), slice(SIZE - EYE_PX, SIZE))
    col, shine, bulge, tinted = eyeball(EYE_PX)
    for kind, a in (("base", to_srgb(col)), ("soft_base", to_srgb(col)), ("normal", bulge), ("mask", np.stack([shine * 0, shine * 0 + 1, shine * 0, shine], -1))):
        path = os.path.join(out, f"skin_{kind}.png")
        im = np.asarray(Image.open(path)).copy()
        im[c] = (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
        Image.fromarray(im).save(path)
    # what the sliders lay over it: 1 — freckles, lips; 2 — the shadow round the eyes; 3 — the iris
    none = np.zeros(len(s.co))
    for i, rgb in enumerate(((none, s.freckles, s.lips), (s.shadow, none, none), (none, none, none)), 1):
        im = (np.clip(s.image(np.stack(rgb, -1)), 0, 1) * 255 + 0.5).astype(np.uint8)
        im[c] = 0
        if i == 3:
            im[c] = (np.stack([tinted * 0, tinted * 0, tinted], -1) * 255 + 0.5).astype(np.uint8)
        Image.fromarray(im).save(os.path.join(out, f"skin_paint{i}.png"))


if __name__ == "__main__":
    main()
