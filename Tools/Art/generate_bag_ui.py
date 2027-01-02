"""The inventory's bags as they look from above, opened: a worn canvas backpack and the belt pouch, their insides a dark
lining the things lie on, and one cell of that lining (`bag_cell`: seams of thread instead of a steel grid).

Real cloth: the weave, the leather and the webbing are the game's own scans (Art/Textures/Surfaces, CC0), shaded with the
same light as the steel (generate_metal_ui: Canvas, shade, write). Run:  python Tools/Art/generate_bag_ui.py
The sizes are the inventory's (InventoryScreenBuilder): nothing stretches but the cell.
"""
import os

import numpy as np
from PIL import Image

from generate_metal_ui import Canvas, K, bolt, blur, fbm, shade, smooth, write
from scipy import ndimage

SURFACES = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Art", "Textures", "Surfaces")
CELL = 32
BAG = (260, 176)        # the backpack's picture, its grid 6 x 4 cells from (34, 24)
POUCH = (156, 180)      # the belt pouch's, its grid 4 x 4 from (14, 38)

OLIVE = (84, 80, 58)
LINING = (50, 47, 42)
WEBBING = (58, 54, 44)
LEATHER = (82, 52, 32)


def scan(c, name, units, shift=(0, 0)):
    """A scan's light and dark over the canvas, 0 in the mean: `units` UI units to its repeat."""
    im = Image.open(os.path.join(SURFACES, name, "albedo.jpg")).convert("L")
    side = max(8, int(round(units * K)))
    tile = np.asarray(im.resize((side, side), Image.LANCZOS), np.float32) / 255
    ys = (np.arange(c.H) + int(shift[1] * K)) % side
    xs = (np.arange(c.W) + int(shift[0] * K)) % side
    out = tile[np.ix_(ys, xs)]
    return (out - out.mean()) / max(1e-3, out.std())


def cloth(c, mask, colour, name, units, seed, dirt=0.3, relief=0.05):
    """Dyed cloth inside `mask`: the scan's weave in colour and relief, faded and dirty in blotches."""
    weave = np.clip(scan(c, name, units, (seed * 7 % 50, seed * 13 % 50)), -2.5, 2.5)
    blot = fbm(c, seed, 26, 4)
    stain = smooth(0.52, 0.72, fbm(c, seed + 1, 18, 4))
    col = np.asarray(colour, np.float32)[None, None] / 255 * (0.78 + 0.4 * blot + 0.07 * weave)[..., None]
    col = col * (1 - dirt * stain[..., None] * 0.6)
    m = mask[..., None]
    c.color = c.color * (1 - m) + col * m
    c.shine = c.shine * (1 - mask) + 0.02 * mask
    c.height += weave * relief * mask


def folds(c, seed, scale, stretch=(1.0, 1.0)):
    """Soft creases of hanging cloth, 0..1: ridges of slow noise, longer one way."""
    k = Canvas(c.w * stretch[0], c.h * stretch[1])
    n = fbm(k, seed, scale, 3, 0.45)
    n = np.asarray(Image.fromarray(n).resize((c.W, c.H), Image.BICUBIC), np.float32)
    return 1 - np.abs(n - 0.5) * 4


def along(c, x0, y0, x1, y1, r):
    """How far along a rounded rectangle's outline a pixel lies (units), for teeth and stitches: by its angle on the
    corners, by its side on the straight runs."""
    cx, cy = np.clip(c.x, x0 + r, x1 - r), np.clip(c.y, y0 + r, y1 - r)
    ang = np.arctan2(c.y - cy, c.x - cx)
    corner = (c.x != cx) & (c.y != cy)
    return np.where(corner, ang * r, np.where(c.x != cx, c.y, c.x))


def stitches(c, line, run, colour, strength=0.7, step=3.2):
    """A row of thread along `line` (a signed distance to it): each stitch a short raised dash in a shallow furrow."""
    furrow = np.clip(1 - np.abs(line) / 1.1, 0, 1)
    c.height -= furrow * 0.22
    st = np.clip(1 - np.abs(line) / 0.42, 0, 1) * (np.mod(run, step) < step * 0.62)
    c.paint(st * strength, colour)
    c.height += st * 0.22


def strap(c, x0, y0, x1, y1, seed, lift=0.7):
    """Webbing laid over the cloth: a ribbed band with worn edges, its shadow beside it."""
    d = c.rrect(x0, y0, x1, y1, 0.8)
    m = c.cover(d) * c.alpha
    sh = ndimage.gaussian_filter(ndimage.shift(m, (1.2 * K, 0.8 * K), order=1), 1.0 * K)
    c.color *= (1 - 0.45 * sh * (1 - m))[..., None]
    flat = blur(c.height, 2.5)
    c.height = c.height * (1 - m) + (flat + lift) * m
    vertical = (y1 - y0) > (x1 - x0)
    across = c.x if vertical else c.y
    c.height += m * 0.05 * np.cos(across * 2 * np.pi / 1.5)
    cloth(c, m, WEBBING, "fabric", 22, seed, dirt=0.5)
    edge = np.clip(1 - np.abs(d + 0.7) / 0.5, 0, 1) * m
    c.paint(edge * 0.25, (150, 140, 112))
    return m


def buckle(c, cx, cy, half, seed):
    """A dull steel ladder buckle across a strap: a frame with a bar over its middle."""
    outer = c.rrect(cx - half - 1.6, cy - 5.2, cx + half + 1.6, cy + 5.2, 1.6)
    ring = c.cover(outer)
    for y in (cy - 2.5, cy + 2.5):
        ring = ring * (1 - c.cover(c.rrect(cx - half + 0.2, y - 1.3, cx + half - 0.2, y + 1.3, 0.6)))
    sh = ndimage.gaussian_filter(ndimage.shift(ring, (1.0 * K, 0.6 * K), order=1), 0.7 * K)
    c.color *= (1 - 0.5 * sh * (1 - ring))[..., None]
    c.height += ring * (0.8 + 0.25 * smooth(0, 1.2, -outer))
    c.paint(ring, np.asarray((92, 90, 84), np.float32)[None, None] / 255 * (0.7 + 0.5 * fbm(c, seed, 2.5, 3))[..., None])
    c.shine = np.maximum(c.shine, ring * 0.55)


def body(c, mouth, r, outline, or_, seed):
    """The bag round its mouth: stuffed canvas, a rolled hem, the zip's tape and teeth, the dark inside hanging in folds.
    Returns how deep inside the mouth each pixel is (units)."""
    d = c.rrect(*outline, or_)
    wobble = (fbm(c, seed, 40, 3) - 0.5) * 2.4                       # a soft bag has no straight side
    e = -(d + wobble)
    c.alpha = c.cover(-e)
    m = -c.rrect(*mouth, r)                                          # > 0 inside the mouth
    c.height = np.sqrt(np.clip(e / 13.0, 0, 1)) * 4.2 + folds(c, seed + 3, 30, (0.6, 1.0)) * 0.5 + folds(c, seed + 4, 13) * 0.18
    cloth(c, np.ones_like(c.alpha), OLIVE, "fabric", 34, seed + 5, dirt=0.55, relief=0.05)
    # the cloth worn pale where it stands out, dark with grime at its foot
    rub = np.clip((c.height - blur(c.height, 2.0)) * 2.2, 0, 1) * (0.4 + fbm(c, seed + 6, 5, 3))
    c.paint(np.clip(rub, 0, 0.5) * 0.6, (150, 142, 112))
    c.paint(np.clip(1 - e / 5, 0, 1) * 0.35, (26, 23, 18))
    stitches(c, e - 5.2, along(c, *outline, or_), (150, 138, 104), 0.5)
    # the rolled hem round the mouth
    hem = np.clip(1 - ((m + 4.6) / 3.0) ** 2, 0, 1)
    c.height += np.sqrt(hem) * 1.5
    stitches(c, m + 8.6, along(c, *mouth, r), (156, 144, 110), 0.55)
    # the zip's tape and its teeth: brass gone brown
    run = along(c, *mouth, r)
    tape = smooth(-2.1, -1.7, m)
    flat = blur(c.height, 2.0)
    c.height = c.height * (1 - tape) + (flat * 0.7) * tape
    cloth(c, tape, (44, 42, 37), "fabric", 20, seed + 7, dirt=0.4)
    tooth = np.clip(1 - np.abs(m + 0.4) / 0.95, 0, 1)
    on = smooth(0.0, 0.25, np.minimum(np.mod(run, 2.0) / 2.0, 1 - np.mod(run, 2.0) / 2.0) * 2 - 0.25)
    teeth = np.clip(tooth * 2.2, 0, 1) * on
    c.height += teeth * 0.7
    c.paint(teeth, np.asarray((128, 104, 62), np.float32)[None, None] / 255 * (0.6 + 0.6 * fbm(c, seed + 8, 5, 3))[..., None])
    c.shine = np.maximum(c.shine, teeth * 0.5)
    # the inside: lining sunk below the mouth, sagging in folds, black under the hem
    inside = smooth(0.7, 1.4, m)
    sink = -3.2 * smooth(0.5, 7, m) + folds(c, seed + 9, 34, (1.0, 0.7)) * 0.42 + folds(c, seed + 10, 15) * 0.12
    c.height = c.height * (1 - inside) + sink * inside
    cloth(c, inside, LINING, "cloth", 26, seed + 11, dirt=0.16, relief=0.035)
    return m, inside


def finish(c, m, inside, name):
    """Light it, let the hem's shadow fall into the mouth, set the whole bag's shadow under it."""
    rgb = shade(c, bump=1.5, ao=0.28, ambient=0.44, light=0.74, spec=0.5)
    top = ndimage.shift(1 - np.clip(inside, 0, 1), (5.0 * K, 3.0 * K), order=1, mode="nearest")
    fall = ndimage.gaussian_filter(top, 3.0 * K) * inside
    deep = np.exp(-np.clip(m, 0, None) / 2.6) * inside
    rgb = rgb * (1 - np.clip(0.62 * fall + 0.5 * deep, 0, 0.9))[..., None]
    sh = ndimage.gaussian_filter(ndimage.shift(c.alpha, (1.8 * K, 0), order=1), 1.8 * K)
    a = np.maximum(c.alpha, sh * 0.6)
    write(c, rgb * (c.alpha / np.maximum(a, 1e-3))[..., None], name, alpha=a)


def bag():
    w, h = BAG
    c = Canvas(w, h)
    m, inside = body(c, (29, 19, w - 29, h - 19), 19, (4, 8, w - 4, h - 3), 27, 210)
    out = 1 - inside
    # the compression straps down its sides, each with its buckle and a loose end
    for i, x in enumerate((9, w - 19)):
        strap(c, x, 30, x + 10, h - 22, 230 + i)
        buckle(c, x + 5, h * 0.42 + i * 3, 5, 240 + i)
        strap(c, x + 1.2, h * 0.42 + i * 3 + 7, x + 8.8, h * 0.42 + 27 + i * 5, 250 + i, lift=0.5)
    # the carrying loop on top, sewn down by leather patches, and the owner's leather label between them
    strap(c, w / 2 - 44, 9.5, w / 2 + 44, 16, 260, lift=0.9)
    for i, x in enumerate((w / 2 - 50, w / 2 + 50)):
        patch(c, x - 9, 7.5, x + 9, 17.5, 270 + i, rivet=True)
    # two patches of a mended bag at its foot
    patch(c, 62, h - 14.5, 92, h - 5.5, 274, colour=(70, 72, 60), name="cloth")
    c.height = c.height * out + c.height * inside
    finish(c, m, inside, "bag")


def patch(c, x0, y0, x1, y1, seed, rivet=False, colour=LEATHER, name="leather"):
    """A piece sewn on: leather (or cloth) with a stitched edge, and a brass rivet in its middle."""
    d = c.rrect(x0, y0, x1, y1, 2)
    m = c.cover(d)
    flat = blur(c.height, 3.0)
    c.height = c.height * (1 - m) + (flat + 0.55 * smooth(0, 1.2, -d)) * m
    cloth(c, m, colour, name, 24, seed, dirt=0.5, relief=0.03)
    c.shine = np.maximum(c.shine, m * (0.22 if name == "leather" else 0.03))
    stitches(c, d + 1.7, along(c, x0, y0, x1, y1, 2), (168, 148, 108), 0.6, 2.6)
    if rivet:
        bolt(c, (x0 + x1) / 2, (y0 + y1) / 2, 1.9, head=(140, 112, 64), slot=False, seed=seed)


def pouch():
    w, h = POUCH
    c = Canvas(w, h)
    m, inside = body(c, (10, 33, w - 10, h - 9), 9, (2, 3, w - 2, h - 2), 14, 310)
    # the belt runs through behind: its two loops at the top, the label's leather between them is the caption's place
    patch(c, 20, 8, w - 20, 25, 330)
    finish(c, m, inside, "pouch")


def bag_cell():
    """One cell of the lining: nothing but thread, a cross where four cells meet and a faint run between."""
    s = CELL
    c = Canvas(s, s)
    edge = np.minimum(np.minimum(c.x, s - c.x), np.minimum(c.y, s - c.y))
    run = np.where(np.minimum(c.x, s - c.x) < np.minimum(c.y, s - c.y), c.y, c.x)
    line = np.clip(1 - np.abs(edge - 0.5) / 0.55, 0, 1) * (np.mod(run - 0.7, 4.0) < 2.3)
    near = np.abs(run - s / 2) / (s / 2)                             # 1 at a corner
    c.color[:] = np.asarray((176, 166, 142), np.float32) / 255
    c.alpha = line * (0.10 + 0.34 * smooth(0.55, 0.9, near))
    write(c, c.color, "bag_cell")


if __name__ == "__main__":
    bag()
    pouch()
    bag_cell()
