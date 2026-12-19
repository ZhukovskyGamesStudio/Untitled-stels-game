"""The skin's maps for the game, made from the figure's own (human_body/figure_*.png) on the atlas human_skin.py packed.

Run:  python Tools/Blender/human_skin_maps.py [folder]      (numpy, scipy, Pillow; a minute)

Writes human_base_skin_{base,normal,mask,paint1,paint2,paint3}.png into Assets/_Game/Art/Textures/Humans.

The figure came with hair painted on: the scalp, locks over the forehead, sideburns, brows, stubble. The game's hair is cards
only, of any colour or none at all, so all of it goes: there the skin gets the tone of the bare skin round it (a smooth field
over the head, `tone`) and the pores of a bare patch of it. Then the skin's own colour is divided out: the game tints a
neutral skin by the player's tone (PlayerLooks.SkinTones) — what is left is how the skin varies: lips, ears, knuckles, creases.

  base    the variation, sRGB, about 0.95 where the skin is plain
  normal  tangent-space, OpenGL (+Y up)
  mask    G occlusion, A smoothness
  paint1  G freckles, B lips     paint2  R the shadow round the eyes     paint3  B the iris     (Stealth/Skin: SkinPaint)
"""
import os
import time
import sys

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

HERE = os.path.dirname(os.path.abspath(__file__))
BODY = os.path.join(HERE, "human_body")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Textures", "Humans")
SIZE, EYE_PX = 2048, 320
EYE = np.array((0.0304, -0.0800, 1.6676))        # (figure.FACE)
MOUTH_Z = 1.5990
PLAIN = np.array((0.905, 0.862, 0.838))          # plain skin in the base map, linear (the old sculpt's: what the skin tones were chosen by)


def step(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def raster(uv, values):
    """Triangles (n, 3, 2) of the atlas drawn with their corners' values: (the texels' triangle or -1, the values)."""
    which = np.full((SIZE, SIZE), -1, np.int32)
    out = np.zeros((SIZE, SIZE, values.shape[-1]), np.float32)
    px = np.stack([uv[..., 0] * SIZE, (1 - uv[..., 1]) * SIZE], -1)
    for grow in (0.6, 0.0):                                           # (a texel's width round every triangle first, then the triangles themselves)
        for i, t in enumerate(px):
            x0, y0 = np.maximum(np.floor(t.min(0) - 1), 0).astype(int)
            x1, y1 = np.minimum(np.ceil(t.max(0) + 1), SIZE).astype(int)
            gx, gy = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
            d = (t[1, 0] - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[1, 1] - t[0, 1]) * (t[2, 0] - t[0, 0])
            if abs(d) < 1e-9:
                continue
            b = ((gx - t[0, 0]) * (t[2, 1] - t[0, 1]) - (gy - t[0, 1]) * (t[2, 0] - t[0, 0])) / d
            c = ((t[1, 0] - t[0, 0]) * (gy - t[0, 1]) - (t[1, 1] - t[0, 1]) * (gx - t[0, 0])) / d
            e = np.linalg.norm(t - np.roll(t, 1, 0), axis=1).max() / abs(d) * grow
            k = (b >= -e - 1e-6) & (c >= -e - 1e-6) & (b + c <= 1 + e + 1e-6)
            yy, xx = np.nonzero(k)
            w = np.stack([1 - b[k] - c[k], b[k], c[k]], 1)
            which[y0 + yy, x0 + xx] = i
            out[y0 + yy, x0 + xx] = w @ values[i]
    return which, out


def sample(img, uv):
    h, w = img.shape[:2]
    x, y = uv[:, 0] * w - 0.5, (1 - uv[:, 1]) * h - 0.5
    return np.stack([ndimage.map_coordinates(img[..., k], [y, x], order=1, mode="nearest") for k in range(img.shape[2])], 1)


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)


def frame(n, corners, uv, t):
    """The tangent frame at texels with normals n, of the triangles t."""
    e1, e2 = corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]
    d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]
    sign = np.where(det < 0, -1.0, 1.0)
    T = unit((e1 * d2[:, 1:] - e2 * d1[:, 1:]) * sign[:, None])[t]
    T = unit(T - n * (T * n).sum(1, keepdims=True))
    return T, np.cross(n, T) * sign[t][:, None]


def out_of(m, n, corners, uv, t):
    T, B = frame(n, corners, uv, t)
    return unit(T * m[:, :1] + B * m[:, 1:2] + n * m[:, 2:])


def into(w, n, corners, uv, t):
    T, B = frame(n, corners, uv, t)
    return np.stack([(w * T).sum(1), (w * B).sum(1), (w * n).sum(1)], 1)


def load(name):
    a = np.asarray(Image.open(os.path.join(BODY, name)), np.float32) / 255
    return a[..., None] if a.ndim == 2 else a[..., :3]


def tone(points, colour, good, sigmas=(0.008, 0.016, 0.032, 0.07), n=6000, seed=5):
    """The bare skin's colour anywhere on the head: the mean of the good texels round each point, from as near as there are
    enough of them."""
    rng = np.random.default_rng(seed)
    g = rng.choice(np.where(good)[0], min(n * 4, int(good.sum())), replace=False)
    kd = cKDTree(points[g])
    q = rng.choice(len(points), min(n * 3, len(points)), replace=False)            # (worked out on a scatter of points, spread smoothly from them)
    acc, left = np.zeros((len(q), 3)), np.ones(len(q))
    for s in sigmas:
        last = s == sigmas[-1]
        d, i = kd.query(points[q], k=400, distance_upper_bound=np.inf if last else 2.2 * s)
        ok = np.isfinite(d)
        d = np.where(ok, d, 1e9)
        w = np.where(ok, np.exp(-((d - (d[:, :1] if last else 0)) / s) ** 2), 0)       # (the last: whatever is nearest, however far)
        have = np.ones(len(q)) if last else np.clip(w.sum(1) / 14.0, 0, 1)
        c = (w[..., None] * colour[g][np.where(ok, i, 0)]).sum(1) / np.maximum(w.sum(1, keepdims=True), 1e-9)
        take = left * have
        acc += c * take[:, None]
        left -= take
    acc /= np.maximum(1 - left, 1e-6)[:, None]
    kd = cKDTree(points[q])
    d, i = kd.query(points, k=24, workers=-1)
    w = np.exp(-(d / np.maximum(d[:, -1:], 1e-6) * 1.8) ** 2)
    return (w[..., None] * acc[i]).sum(1) / w.sum(1, keepdims=True)


def main():
    d = np.load(os.path.join(BODY, "skin.npz"))
    x, tri, uv, src, piece, turn, open_, normal0, form, mouth = (d[k] for k in ("x", "tri", "uv", "source_uv", "piece", "turn", "open", "normal", "form", "mouth"))
    which, v = raster(uv, np.concatenate([x[tri], src, open_[tri][..., None], normal0, form[tri]], -1).astype(np.float32))
    inside = which >= 0
    P, S, opened = v[inside][:, :3].astype(float), v[inside][:, 3:5], v[inside][:, 5]
    t = which[inside]
    rgb = to_linear(sample(load("figure_basecolor.png"), S).astype(float))
    nrm = sample(load("figure_normal.png"), S).astype(float) * 2 - 1
    rough = sample(load("figure_roughness.png"), S)[:, 0].astype(float)
    for k in range(1, 4):                                             # (an island turned on the atlas: its normals turn with it)
        m = turn[t] == k
        for _ in range(k):
            nrm[m] = np.stack([-nrm[m, 1], nrm[m, 0], nrm[m, 2]], 1)
    # (the figure's map was baked for its corner normals, creased along the brow and the jaw: read in them, written in the
    # smooth form's — where the painted hair's relief goes, no crease is left over)
    way = unit(v[inside][:, 9:12].astype(float))
    nrm = into(out_of(nrm, unit(v[inside][:, 6:9].astype(float)), x[tri], uv, t), way, x[tri], uv, t)
    nrm[:, 2] = np.maximum(nrm[:, 2], 0.15)
    # (along those creases a texel between two frames read neither: a dashed line — the odd ones out take their neighbours' middle)
    for _ in range(2):
        a = np.zeros((SIZE, SIZE, 3), np.float32)
        a[inside] = nrm
        mid = np.stack([ndimage.median_filter(a[..., k], 5) for k in range(3)], -1)[inside]
        odd = (np.linalg.norm(nrm - mid, axis=1) > 0.22) & (mid[:, 2] > 0.2)
        nrm = unit(np.where(odd[:, None], mid, nrm))
        print(f"NORMALS {odd.sum()} odd texels evened")
    print(f"ATLAS {100 * inside.mean():.0f} % covered")

    head = piece[t] == 0
    side = np.abs(P[:, 0])
    z, y = P[:, 2], P[:, 1]
    lum = rgb @ (0.2126, 0.7152, 0.0722)
    eye = np.hypot((side - EYE[0]) / 0.0205, (z - EYE[2]) / np.where(z > EYE[2], 0.0062, 0.0125))      # 1 at the lids' outer edge
    front = y < -0.045
    mouth_in = mouth[t]
    ear = head & (side > 0.0745) & (y > -0.012) & (y < 0.034) & (z > 1.612) & (z < 1.685)
    nostril = head & (side < 0.016) & (z > 1.612) & (z < 1.626) & (y < -0.094) & (opened < 0.34)

    # where hair was painted: by place (the scalp, sideburns, the nape, the beard), and round it by the dark of it
    hairline = np.interp(y, [-0.11, -0.085, -0.062, -0.040, -0.004, 0.018, 0.040, 0.085], [1.698, 1.690, 1.668, 1.632, 1.628, 1.590, 1.574, 1.572])
    scalp = head & (z > hairline) & ~((eye < 1.9) & front) & ~ear
    beard = head & (y < 0.012) & (z < np.interp(y, [-0.12, -0.095, -0.06, -0.03, 0.01], [1.616, 1.622, 1.630, 1.640, 1.640])) & (z > 1.485)
    brow = head & front & (z > 1.6715) & (z < 1.6985) & (side > 0.004) & (side < 0.062) & (eye > 1.05)
    red = (rgb[:, 0] - rgb[:, 1]) / np.maximum(rgb.sum(1), 1e-6)
    # the lips, by their outline in front view: the bow of the upper one, the lower's curve
    over = np.interp(side, [0, 0.0045, 0.010, 0.016, 0.022, 0.0265], [0.0070, 0.0082, 0.0074, 0.0052, 0.0024, 0.0])
    under = np.interp(side, [0, 0.006, 0.012, 0.018, 0.0225, 0.0262], [0.0092, 0.0091, 0.0078, 0.0052, 0.0026, 0.0])
    h = z - MOUTH_Z
    lip = step(np.minimum(np.minimum(over - h, under + h), 0.0270 - side), -0.0006, 0.0010) * (head & ~mouth_in & (y < -0.080))

    good = head & ~scalp & ~beard & ~brow & ~mouth_in & ~ear & ~nostril & (eye > 1.6) & (z > 1.42)
    good &= lum > np.median(lum[good]) * 0.80
    T = np.ones_like(rgb)
    T[head] = tone(P[head], rgb[head], good[head])
    ratio = lum / np.maximum(T @ (0.2126, 0.7152, 0.0722), 1e-6)
    dark = head & (ratio < 0.80) & (scalp | brow | ((z > 1.655) & (eye > 1.45) & front) | ((y > -0.07) & (z > 1.60) & ~ear & (side > 0.05)) | ((y > 0.02) & (z > 1.555)))
    def sheet(values, fill=0.0):
        a = np.full((SIZE, SIZE) + np.shape(values)[1:], fill, np.float32)
        a[inside] = values
        return a

    def soft(mask, grow, blur):
        a = sheet(mask.astype(np.float32)) > 0.5
        a = ndimage.binary_dilation(a, iterations=grow) if grow else a
        return np.clip(ndimage.gaussian_filter((a & inside).astype(np.float32), blur)[inside] / share(blur), 0, 1)

    def share(blur):                                                  # (how much of the blur's reach is on an island: none lost at its edge, a seam)
        if blur not in shares:
            shares[blur] = np.maximum(ndimage.gaussian_filter(inside.astype(np.float32), blur)[inside], 0.05)
        return shares[blur]
    shares = {}
    hair = np.maximum.reduce([soft(scalp, 2, 4), soft(dark & ~beard, 7, 4), soft(brow, 1, 3), soft(ear & (ratio < 0.78) & (opened > 0.50), 4, 3)])
    keep_eye = 1 - step(eye, 0.96, 1.16)
    hair *= np.where(head & front & (z < 1.69), 1 - keep_eye, 1.0)
    chin = soft(beard, 0, 12) * (1 - lip) * ~mouth_in
    gone = np.where(head, np.clip(np.maximum(hair, chin), 0, 1), 0.0)
    print(f"HAIR off {100 * (gone > 0.5)[head].mean():.0f} % of the head's skin")

    # the sculpt's eye whites painted on the lids' rims: the rim's own wet pink
    white = head & (eye < 1.15) & (red < np.median(red[good]) * 0.55) & (lum > 0.30 * np.median(lum[good]))
    rim = soft(white, 2, 1.2)[:, None]
    rgb = rgb * (1 - rim) + np.median(rgb[good], 0) * (0.80, 0.62, 0.62) * rim
    print(f"LID RIMS: {white.sum()} texels of white painted over")

    # the pores of a bare patch (the cheek under the eye), mirrored into a tile
    img, T_img, n_img = sheet(rgb), sheet(T), sheet(nrm)
    r_img = sheet(rough)
    cheek = head & (np.abs(P[:, 0] - 0.044) < 0.010) & (np.abs(z - 1.640) < 0.009) & (y < -0.06)
    yy, xx = np.nonzero(inside)
    cy, cx = int(np.median(yy[cheek])), int(np.median(xx[cheek]))
    half = 24
    cut = (slice(cy - half, cy + half), slice(cx - half, cx + half))
    assert inside[cut].all()
    high = lambda a: a - ndimage.gaussian_filter(a, (9, 9) + (0,) * (a.ndim - 2), mode="reflect")
    pore = high(np.log(np.maximum(img[cut] / T_img[cut], 1e-3)))
    pore_n, pore_r = high(n_img[cut][..., :2]), high(r_img[cut])
    tile = lambda a: np.concatenate([np.concatenate([a, a[:, ::-1]], 1), np.concatenate([a[::-1], a[::-1, ::-1]], 1)], 0)
    ti = lambda a: tile(a)[yy % (2 * half), xx % (2 * half)]
    print("PORES std colour %.3f normal %.3f" % (pore.std(), pore_n.std()))
    bare = T * np.exp(ti(pore))
    rgb = rgb * (1 - gone[:, None]) + bare * gone[:, None]
    hole = soft(nostril, 0, 2.0)[:, None]
    rgb = rgb * (1 - hole) + T * (0.40, 0.24, 0.20) * hole
    flat = np.stack([ti(pore_n)[:, 0], ti(pore_n)[:, 1], np.ones(len(P))], 1)
    nrm = nrm * (1 - gone[:, None]) + flat * gone[:, None]
    nrm /= np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-6)
    plain_rough = np.median(rough[good])
    rough = rough * (1 - gone) + (plain_rough + ti(pore_r)) * gone
    # the light and shade the figure's colours came with (the game has its own light): the skin's broad contrasts halved, the
    # lids' dark line eased, the creases left
    ratio = (rgb @ (0.2126, 0.7152, 0.0722)) / np.maximum(T @ (0.2126, 0.7152, 0.0722), 1e-6)
    ease = np.where(eye < 1.25, 0.72, 0.55)
    calm = head & ~mouth_in & ~nostril
    rgb = np.where(calm[:, None], rgb * (np.clip(ratio, 0.02, 4) ** (ease - 1) * (1 - 0.45 * lip) + 0.45 * lip)[:, None], rgb)

    # (its highlights were painted cold, a blue nose: what is bluer than the skin round it takes its hue; the ears a little redder)
    hue, own = rgb / np.maximum(rgb.sum(1, keepdims=True), 1e-6), T / np.maximum(T.sum(1, keepdims=True), 1e-6)
    cold = step(hue[:, 2] / own[:, 2], 1.0, 1.06) * calm * (eye > 1.1)
    rgb = rgb * (1 - cold[:, None]) + own * rgb.sum(1, keepdims=True) * cold[:, None]
    rgb *= 1 - soft(ear, 2, 8)[:, None] * (0.02, 0.10, 0.11)

    # the plain skin's colour divided out (the hands' and the head's own: they came a shade apart)
    out = np.zeros_like(rgb)
    for k in range(3):
        m = piece[t] == k
        ref = np.median(rgb[m & (good if k == 0 else True)], 0)
        print(f"PLAIN {('head', 'left hand', 'right hand')[k]}: {np.round(to_srgb(ref), 3)}")
        out[m] = rgb[m] / ref * PLAIN
    over = out.max(1, keepdims=True)
    out = np.where(over > 0.93, out / over * (0.93 + 0.07 * np.tanh((over - 0.93) / 0.07)), out)

    base = np.full((SIZE, SIZE, 3), 0.5, np.float32)
    base[inside] = to_srgb(out)
    normal = np.zeros((SIZE, SIZE, 3), np.float32)
    normal[..., 2] = 1
    normal[inside] = nrm
    smooth = np.clip(1 - rough, 0, 1)
    print("SMOOTHNESS median %.2f, 5–95 %% %.2f–%.2f" % (np.median(smooth), *np.percentile(smooth, (5, 95))))
    # (the figure's is flat: the nose, the brow's middle and the lips shine a little more)
    oily = np.clip(np.exp(-((side / 0.016) ** 2 + ((z - 1.640) / 0.03) ** 2)) + 0.8 * np.exp(-((side / 0.03) ** 2 + ((z - 1.705) / 0.016) ** 2)), 0, 1) * head * (y < -0.07)
    smooth = np.clip(0.33 + 0.07 * oily + (smooth - np.median(smooth)) * 0.8 + 0.12 * lip, 0.12, 0.75)
    occ = np.ones((SIZE, SIZE), np.float32)
    occ[inside] = np.clip(0.10 + 0.95 * opened, 0, 1)
    gloss = np.full((SIZE, SIZE), 0.34, np.float32)
    gloss[inside] = smooth

    # the paint masks
    near = lambda c, r: np.exp(-((side - c[0]) ** 2 + (y - c[1]) ** 2 + (z - c[2]) ** 2) / r ** 2)
    spots = np.random.default_rng(11)
    n = 900
    at = np.where(head & (y < -0.05) & (z > 1.60) & (z < 1.70))[0]
    c = P[spots.choice(at, n)]
    r = spots.uniform(0.0004, 0.0011, n)
    dist, i = cKDTree(c).query(P, workers=-1)
    freckle = np.clip(1.4 - dist / r[i], 0, 1) * spots.uniform(0.4, 1.0, n)[i]
    freckle *= np.clip(near((0.030, -0.088, 1.6420), 0.026) + near((0, -0.118, 1.6430), 0.018), 0, 1) * (eye > 1.1) * head
    shadow = np.clip(near((EYE[0], -0.093, EYE[2] - 0.003), 0.0205), 0, 1) * head * ~mouth_in
    paint1, paint2, paint3 = (np.zeros((SIZE, SIZE, 3), np.float32) for _ in range(3))
    paint1[inside] = np.stack([np.zeros(len(P)), freckle, lip], 1)
    paint2[inside] = np.stack([shadow, np.zeros(len(P)), np.zeros(len(P))], 1)

    # the atlas' empty texels: the nearest island's
    _, (iy, ix) = ndimage.distance_transform_edt(~inside, return_indices=True)
    base, normal, occ, gloss, paint1, paint2 = (a[iy, ix] for a in (base, normal, occ, gloss, paint1, paint2))

    # the eyes' own square, the bottom right corner: an eyeball from the front (both eyes share it)
    g = (np.arange(EYE_PX) + 0.5) / EYE_PX * 2 - 1
    ex, ez = np.meshgrid(g, -g)
    s = 1.06      # the square's half side, eyeball radii
    e = np.stack([ex * s, np.zeros_like(ex), ez * s], -1)
    col, shine, iris = eye_paint(e)
    c = (slice(SIZE - EYE_PX, SIZE), slice(SIZE - EYE_PX, SIZE))
    base[c], normal[c], occ[c], gloss[c] = col, (0, 0, 1), 1.0, shine
    paint1[c] = paint2[c] = 0
    paint3[c] = np.stack([iris * 0, iris * 0, iris], -1)

    def save(name, a):
        im = Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8))
        for attempt in range(5):                                     # (Windows holds a file just read by something else: a moment later it lets go)
            try:
                return im.save(os.path.join(OUT, f"human_base_skin_{name}.png"))
            except OSError:
                if attempt == 4:
                    raise
                time.sleep(1)
    save("base", base)
    save("normal", normal / np.linalg.norm(normal, axis=-1, keepdims=True) * 0.5 + 0.5)
    save("mask", np.stack([occ * 0, occ, occ * 0, gloss], -1))
    save("paint1", paint1)
    save("paint2", paint2)
    save("paint3", paint3)


IRIS, PUPIL = 0.425, 0.185                       # shares of the eyeball's radius (an iris of 11.6 mm)


def eye_paint(p):
    """An eyeball from the front, p in its radii: (sRGB colour, smoothness, where the iris is). The iris neutral grey, its
    fibres and dark rim: the game tints it (Paint3); the white off-white, greying and reddening to the corners; the upper
    lid's shade painted on (the eye does not turn in the head)."""
    r, a = np.hypot(p[..., 0], p[..., 2]), np.arctan2(p[..., 2], p[..., 0])
    far = np.clip((r - 0.50) / 0.45, 0, 1)
    white = np.array((0.84, 0.82, 0.79)) * (1 - 0.14 * far)[..., None] * np.array((1.0, 0.95, 0.94)) ** far[..., None]
    rng = np.random.default_rng(3)
    waves = sum(rng.uniform(0.4, 1) * np.sin(a * k + rng.uniform(0, 6.3) + 2 * np.sin(3 * a)) for k in (23, 31, 38, 47, 59)) / 5
    k = np.clip((r - PUPIL) / (IRIS - PUPIL), 0, 1)
    ring = step(k, 0.72, 1.0)
    iris = 0.62 * (0.86 + 0.22 * waves * (0.4 + 0.6 * k)) * (1.18 - 0.62 * ring) * (0.72 + 0.42 * step(k, 0.0, 0.45))
    soft = 0.022
    in_iris, in_pupil = 1 - step(r, IRIS - soft, IRIS + soft), 1 - step(r, PUPIL - soft, PUPIL + soft)
    col = white * (1 - in_iris)[..., None] + iris[..., None] * in_iris[..., None]
    col = col * (1 - in_pupil)[..., None] + 0.015 * in_pupil[..., None]
    col *= (1 - 0.38 * np.clip((p[..., 2] - 0.04) / 0.36, 0, 1))[..., None]
    return col, np.full(r.shape, 0.92), in_iris * (1 - in_pupil)


if __name__ == "__main__":
    main()
