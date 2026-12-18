"""The interface's metal look (UiPalette, the builder's MetalBuilder): heavy riveted steel frames round dark panels,
recessed wells and grid pockets, chunky item slot frames, bar segments (lit and empty), the blueprint panel and its body
figure, the warning triangle and the healing cross, the canvas-and-leather backpack, metal buttons and tabs, a screw head.

    python Tools/Art/generate_metal_ui.py

Writes Assets/_Game/Art/Sprites/UI/Metal/*.png (deterministic: the noise has fixed seeds).

How a piece is painted: its shape is a height map in UI units (frames raised and chamfered, panels sunk, bolts domed,
grooves cut); the colour is layers of material (painted gunmetal, bare steel where edges are worn, grime and rust in the
crevices, leather, canvas); the height map lights it from the top left (diffuse, ambient occlusion, a hard shine on
worn metal). Drawn at RES * SS pixels a UI unit and downsampled to RES: the sprites are RES times their size in the UI,
MetalBuilder imports them at 100 * RES pixels per unit, so their 9-slice borders (BORDERS, in UI units) stay as wide.

Plates, wells, slots, pockets, buttons and the bag carry their own colours; the segments, the body figure and the grid
are white so Unity tints them (Image.color from UiPalette).
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Art", "Sprites", "UI", "Metal")
RES = 3          # sprite pixels per UI unit (MetalBuilder.Res)
SS = 2           # supersampling on top of that
K = RES * SS     # render pixels per UI unit

# 9-slice borders (left, bottom, right, top) in UI units: MetalBuilder passes the same numbers.
BORDERS = {
    "plate": 26, "plate_light": 26, "well": 12, "slot": 16, "pocket": 8, "button": 14, "button_hot": 14, "tab": 12,
    "bar": 4, "bar_off": 4, "keycap": 8, "bag": 24,
}

LIGHT = np.array([-0.55, -0.68, 0.72], np.float32)
LIGHT /= np.linalg.norm(LIGHT)
HALF = LIGHT + np.array([0, 0, 1], np.float32)
HALF /= np.linalg.norm(HALF)


# ---------------------------------------------------------------- fields

class Canvas:
    """A piece w x h UI units big: coordinates in units at every render pixel, a height map, colour, alpha, shine."""

    def __init__(self, w, h):
        self.w, self.h = w, h
        self.W, self.H = int(round(w * K)), int(round(h * K))
        yy, xx = np.mgrid[0:self.H, 0:self.W].astype(np.float32)
        self.x = (xx + 0.5) / K
        self.y = (yy + 0.5) / K
        self.height = np.zeros((self.H, self.W), np.float32)
        self.color = np.zeros((self.H, self.W, 3), np.float32)
        self.alpha = np.zeros((self.H, self.W), np.float32)
        self.shine = np.zeros((self.H, self.W), np.float32)   # 0 matte … 1 bare polished metal

    def rrect(self, x0, y0, x1, y1, r):
        """Signed distance (units) to a rounded rectangle: negative inside."""
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        hx, hy = (x1 - x0) / 2 - r, (y1 - y0) / 2 - r
        qx, qy = np.abs(self.x - cx) - hx, np.abs(self.y - cy) - hy
        return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r

    def circle(self, cx, cy, r):
        return np.hypot(self.x - cx, self.y - cy) - r

    def cover(self, d):
        """Anti-aliased coverage of a signed distance field (1 inside)."""
        return np.clip(0.5 - d * K, 0, 1)

    def paint(self, mask, rgb):
        rgb = np.asarray(rgb, np.float32)
        if rgb.ndim == 1:
            rgb = rgb / 255.0
        m = mask[..., None]
        self.color = self.color * (1 - m) + rgb * m


def smooth(e0, e1, v):
    t = np.clip((v - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def fbm(c, seed, scale, octaves=4, gain=0.5):
    """Value noise in 0..1 with features about `scale` units big (independent of the render resolution)."""
    rng = np.random.default_rng(seed)
    out = np.zeros((c.H, c.W), np.float32)
    amp, total = 1.0, 0.0
    s = scale
    for _ in range(octaves):
        gw, gh = max(2, int(c.w / s) + 3), max(2, int(c.h / s) + 3)
        grid = rng.random((gh, gw)).astype(np.float32)
        up = np.asarray(Image.fromarray(grid).resize((int(gw * s * K), int(gh * s * K)), Image.BICUBIC), np.float32)
        out += amp * up[:c.H, :c.W]
        total += amp
        amp *= gain
        s /= 2
    return np.clip(out / total, 0, 1)


def streaks(c, seed, length, vertical=True):
    """Brushed or run-down streaks: noise stretched along one axis."""
    rng = np.random.default_rng(seed)
    if vertical:
        grid = rng.random((max(2, int(c.h / length) + 2), c.W)).astype(np.float32)
        up = np.asarray(Image.fromarray(grid).resize((c.W, (grid.shape[0]) * int(length * K)), Image.BILINEAR), np.float32)
        a = up[:c.H, :c.W]
    else:
        grid = rng.random((c.H, max(2, int(c.w / length) + 2))).astype(np.float32)
        up = np.asarray(Image.fromarray(grid).resize(((grid.shape[1]) * int(length * K), c.H), Image.BILINEAR), np.float32)
        a = up[:c.H, :c.W]
    a = ndimage.uniform_filter1d(a, max(1, K // 2), axis=1 if vertical else 0)
    return a


def blur(a, units):
    return ndimage.gaussian_filter(a, units * K)


# ---------------------------------------------------------------- shapes in the height map

def bolt(c, cx, cy, r, head=(118, 116, 110), slot=True, seed=0):
    """A domed bolt head with a slot: its dome in the height map, its colour, a ring of grime round it."""
    d = c.circle(cx, cy, r)
    inside = np.clip(-d / r, 0, 1)
    dome = np.sqrt(np.clip(1 - (np.hypot(c.x - cx, c.y - cy) / r) ** 2, 0, 1)) * r * 0.55
    cov = c.cover(d)
    base = c.height
    c.height = base * (1 - cov) + (base + 0.25 + dome) * cov
    rust = fbm(c, seed + 900, r * 0.8, 2)
    col = np.asarray(head, np.float32)[None, None, :] / 255 * (0.85 + 0.3 * rust[..., None])
    c.paint(cov, col)
    c.shine = np.maximum(c.shine, cov * 0.75)
    ring = np.clip(1 - np.abs(d + 0.1) / 0.7, 0, 1) * (1 - cov * 0.6)
    c.paint(ring * 0.55, (22, 18, 14))
    if slot:
        ang = (seed * 1.7) % math.pi
        dx, dy = math.cos(ang), math.sin(ang)
        along = (c.x - cx) * dx + (c.y - cy) * dy
        across = -(c.x - cx) * dy + (c.y - cy) * dx
        groove = np.clip(1 - np.abs(across) / (r * 0.16), 0, 1) * (np.abs(along) < r * 0.72) * cov
        c.height -= groove * r * 0.35
        c.paint(groove * 0.8, (18, 17, 16))


def dent(c, cx, cy, r, depth):
    c.height -= depth * np.exp(-((c.x - cx) ** 2 + (c.y - cy) ** 2) / (2 * r * r))


def groove_line(c, x0, y0, x1, y1, width, depth):
    """A cut line (a seam between sheets): sunk in the height map."""
    px, py = c.x - x0, c.y - y0
    vx, vy = x1 - x0, y1 - y0
    L2 = vx * vx + vy * vy
    t = np.clip((px * vx + py * vy) / L2, 0, 1)
    dist = np.hypot(px - t * vx, py - t * vy)
    g = np.clip(1 - dist / width, 0, 1)
    c.height -= g * depth
    return g


# ---------------------------------------------------------------- materials

GUNMETAL = np.array([78, 79, 78], np.float32) / 255
BARE = np.array([168, 164, 152], np.float32) / 255
RUST = np.array([112, 58, 26], np.float32) / 255
GRIME = np.array([24, 21, 18], np.float32) / 255


def painted_steel(c, seed, mask, base, wear=1.0, rust=0.5, brushed=True):
    """Painted steel inside `mask`: blotchy paint, brushed grain, the paint worn to bare metal on convex edges, grime and
    rust where the height map is sunk, rust blooms in patches."""
    base = np.asarray(base, np.float32) / 255
    blot = fbm(c, seed, 14, 4)
    fine = fbm(c, seed + 1, 1.6, 3)
    col = base[None, None, :] * (0.82 + 0.32 * blot[..., None] + 0.12 * (fine[..., None] - 0.5))
    if brushed:
        br = streaks(c, seed + 2, 10, vertical=False)
        col *= (0.94 + 0.12 * br[..., None])
    # convex edges (higher than their surroundings) lose their paint
    convex = np.clip((c.height - blur(c.height, 1.0)) * 1.6, 0, 1)
    chip = fbm(c, seed + 3, 2.2, 3)
    worn = np.clip(convex * 2.4 * wear * (0.4 + chip) - 0.3, 0, 1)
    col = col * (1 - worn[..., None]) + BARE[None, None, :] * (0.8 + 0.3 * fine[..., None]) * worn[..., None]
    # sunk places gather grime and rust
    concave = np.clip((blur(c.height, 1.5) - c.height) * 1.2, 0, 1)
    patch = smooth(0.52, 0.72, fbm(c, seed + 4, 9, 4)) * rust
    r = np.clip(concave * 1.4 * (0.3 + rust) + patch * 0.85, 0, 1)
    rcol = RUST[None, None, :] * (0.7 + 0.6 * fine[..., None]) * (1 - 0.5 * smooth(0.6, 0.8, chip)[..., None])
    col = col * (1 - r[..., None]) + rcol * r[..., None]
    col = col * (1 - 0.6 * concave[..., None]) + GRIME[None, None, :] * 0.6 * concave[..., None]
    m = mask[..., None]
    c.color = c.color * (1 - m) + col * m
    c.shine = c.shine * (1 - mask) + mask * (0.18 + 0.7 * worn) * (1 - r)


def grime_panel(c, seed, mask, base):
    """A dark painted panel: soft blotches, water runs down it, dirt gathered at its top and its sides."""
    base = np.asarray(base, np.float32) / 255
    blot = fbm(c, seed, 18, 4)
    fine = fbm(c, seed + 1, 1.2, 3)
    runs = streaks(c, seed + 2, 7, vertical=True)
    col = base[None, None, :] * (0.8 + 0.35 * blot[..., None] + 0.1 * (fine[..., None] - 0.5) + 0.12 * (runs[..., None] - 0.5))
    m = mask[..., None]
    c.color = c.color * (1 - m) + col * m
    c.shine = c.shine * (1 - mask) + mask * 0.1


def shade(c, bump=3.2, ao=0.9, ambient=0.42, light=0.78, spec=0.55):
    """Lights the height map from the top left: diffuse, ambient occlusion and a shine on bare metal."""
    hgt = c.height * bump
    gy, gx = np.gradient(hgt, 1.0 / K)
    n = np.stack([-gx, -gy, np.ones_like(gx)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    diff = np.clip(n @ LIGHT, 0, 1)
    flat = LIGHT[2]
    lit = ambient + light * diff / flat * 0.62
    occ = np.clip(1 - (blur(c.height, 2.0) - c.height) * ao, 0.35, 1)
    sp = np.clip(n @ HALF, 0, 1) ** 40 * spec * c.shine
    rgb = c.color * (lit * occ)[..., None] + sp[..., None] * np.array([1.0, 0.97, 0.9], np.float32)
    return rgb


def write(c, rgb, name, alpha=None):
    a = c.alpha if alpha is None else alpha
    arr = np.concatenate([np.clip(rgb, 0, 1), np.clip(a, 0, 1)[..., None]], -1)
    # premultiply for the downsample, so dark fringes do not bleed in from transparent pixels
    pm = arr.copy()
    pm[..., :3] *= pm[..., 3:4]
    im = Image.fromarray((pm * 255 + 0.5).astype(np.uint8), "RGBA")
    w, h = int(round(c.w * RES)), int(round(c.h * RES))
    small = np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255
    al = small[..., 3:4]
    small[..., :3] = np.where(al > 1e-3, small[..., :3] / np.maximum(al, 1e-3), 0)
    out = Image.fromarray((np.clip(small, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
    os.makedirs(OUT, exist_ok=True)
    out.save(os.path.join(OUT, name + ".png"))


# ---------------------------------------------------------------- pieces

def frame_profile(e, width, lip=2.2, inner=1.6, top=1.0, floor=0.15):
    """The height of a raised frame `width` units wide by the depth `e` from the outer edge: up a chamfer, flat, down a
    chamfer into the panel at `floor`."""
    up = smooth(0, lip, e) * top
    down = smooth(width - inner, width, e)
    return up * (1 - down) + floor * down


def plate(name, seed, panel_base, frame_base, rust):
    """A heavy steel frame round a dark panel: chamfered, dented, a corner bracket top left and bottom right, a bolt in
    every corner, a seam groove round the panel."""
    s = 96
    c = Canvas(s, s)
    d = c.rrect(0, 0, s, s, 5)
    e = -d
    fw = 11.0
    c.height = frame_profile(e, fw) + 0.04 * fbm(c, seed + 10, 3, 2)
    c.alpha = c.cover(d)
    frame = smooth(fw - 0.6, fw - 1.4, e)              # 1 on the frame
    for i, (dx, dy) in enumerate(((22, 4), (75, 3.5), (3.5, 60), (92.5, 34), (50, 92.5))):
        dent(c, dx, dy, 1.6, 0.25 + 0.1 * (i % 2))
    # the corner brackets: L-shaped straps of thicker steel, riveted
    br = np.zeros_like(c.height)
    for (x0, y0, sx, sy) in ((0, 0, 1, 1), (s, s, -1, -1)):
        lx, ly = (c.x - x0) * sx, (c.y - y0) * sy
        arm = ((lx < 24) & (ly < 9)) | ((lx < 9) & (ly < 24))
        bd = np.where(arm, 0.0, 1.0)
        br = np.maximum(br, ndimage.gaussian_filter(1 - bd, 0.35 * K))
    br = np.clip(br * 1.4 - 0.2, 0, 1) * c.alpha
    c.height += br * 0.45
    painted_steel(c, seed, c.alpha, frame_base, wear=1.0, rust=rust)
    # the brackets in a browner, older steel
    c2 = Canvas(s, s)
    c2.height = c.height
    painted_steel(c2, seed + 50, np.ones_like(c.alpha), (92, 76, 58), wear=1.2, rust=rust + 0.2)
    c.color = c.color * (1 - br[..., None]) + c2.color * br[..., None]
    c.shine = c.shine * (1 - br) + c2.shine * br
    # the panel
    pan = smooth(fw - 0.5, fw + 0.5, e)
    pc = Canvas(s, s)
    pc.height = c.height
    grime_panel(pc, seed + 20, np.ones_like(c.alpha), panel_base)
    c.color = c.color * (1 - pan[..., None]) + pc.color * pan[..., None]
    c.shine = c.shine * (1 - pan) + 0.1 * pan
    # grime washed into the panel's edge under the frame, the frame's shadow deepest under its top edge
    edge = np.clip(1 - (e - fw) / 7.0, 0, 1) ** 1.5 * pan
    c.paint(edge * 0.6, (12, 10, 8))
    top = np.clip(1 - (c.y - fw) / 9.0, 0, 1) * pan
    c.paint(top * 0.35, (8, 8, 8))
    # the outer rim: a thin dark line so the frame reads on any background
    c.paint(np.clip(1 - e / 0.7, 0, 1) * c.alpha * 0.8, (10, 10, 10))
    for i, (bx, by) in enumerate(((6, 6), (s - 6, 6), (6, s - 6), (s - 6, s - 6))):
        bolt(c, bx, by, 2.9, seed=seed + i)
    for i, (bx, by) in enumerate(((17, 4.5), (4.5, 17), (s - 17, s - 4.5), (s - 4.5, s - 17))):
        bolt(c, bx, by, 1.5, head=(120, 104, 84), slot=False, seed=seed + 7 + i)
    write(c, shade(c), name)


def well():
    """A recessed dark well: a thin raised lip, a slope down, a dark floor with grime (the slope at its top is in shadow)."""
    s = 48
    c = Canvas(s, s)
    d = c.rrect(0, 0, s, s, 4)
    e = -d
    c.alpha = c.cover(d)
    c.height = 0.6 * smooth(0, 1.0, e) - 0.95 * smooth(1.2, 4.5, e) + 0.02 * fbm(c, 5, 2, 2)
    painted_steel(c, 21, c.alpha, (70, 70, 68), wear=0.8, rust=0.2)
    floor = smooth(2.5, 5, e)
    pc = Canvas(s, s)
    pc.height = c.height
    grime_panel(pc, 22, np.ones_like(c.alpha), (26, 27, 29))
    c.color = c.color * (1 - floor[..., None]) + pc.color * floor[..., None]
    c.shine *= (1 - floor)
    c.paint(np.clip(1 - e / 0.6, 0, 1) * c.alpha * 0.8, (8, 8, 8))
    write(c, shade(c, ao=1.2), "well")


def slot():
    """An item slot: a chunky stepped steel frame with a bolt in each corner round a dark, sunk pane of scratched glass."""
    s = 64
    c = Canvas(s, s)
    d = c.rrect(0, 0, s, s, 4)
    e = -d
    c.alpha = c.cover(d)
    c.height = smooth(0, 1.8, e) * 1.0 - 0.25 * smooth(5.2, 6.0, e) - 0.8 * smooth(9.0, 11.0, e) + 0.04 * fbm(c, 30, 3, 2)
    for i, (dx, dy) in enumerate(((20, 3), (3, 44), (61, 24))):
        dent(c, dx, dy, 1.3, 0.25)
    painted_steel(c, 31, c.alpha, (88, 88, 84), wear=1.1, rust=0.5)
    pane = smooth(10.0, 11.5, e)
    pc = Canvas(s, s)
    pc.height = c.height
    grime_panel(pc, 33, np.ones_like(c.alpha), (24, 27, 29))
    # a faint diagonal sheen on the glass
    sheen = np.clip(1 - np.abs((c.x + c.y) - s * 0.55) / 10, 0, 1) * 0.06
    pc.color += sheen[..., None]
    c.color = c.color * (1 - pane[..., None]) + pc.color * pane[..., None]
    c.shine *= (1 - pane)
    c.paint(np.clip(1 - e / 0.6, 0, 1) * c.alpha * 0.8, (8, 8, 8))
    for i, (bx, by) in enumerate(((5, 5), (s - 5, 5), (5, s - 5), (s - 5, s - 5))):
        bolt(c, bx, by, 2.2, seed=40 + i)
    write(c, shade(c, ao=1.1), "slot")


def pocket():
    """One cell of a grid: a square pocket pressed into the tray (dark floor, the rim lit at its bottom right)."""
    s = 32
    c = Canvas(s, s)
    d = c.rrect(0.5, 0.5, s - 0.5, s - 0.5, 2.5)
    e = -d
    c.alpha = c.cover(d)
    c.height = -0.9 * smooth(0, 3.0, e) + 0.02 * fbm(c, 71, 2, 2)
    grime_panel(c, 72, c.alpha, (30, 31, 33))
    c.paint(np.clip(1 - e / 0.8, 0, 1) * c.alpha * 0.55, (6, 6, 6))
    rgb = shade(c, ao=1.0, ambient=0.5)
    write(c, rgb, "pocket", alpha=c.alpha * 0.92)


def bar():
    """A bar's lit segment or fill: white, domed and shaded in grey (Image.color tints it), a hot glint along its top."""
    s = 16
    c = Canvas(s, s)
    d = c.rrect(0, 0, s, s, 2.5)
    e = -d
    c.alpha = c.cover(d)
    c.height = smooth(0, 2.5, e) * 0.9
    c.color[:] = 1.0
    c.shine = np.full_like(c.alpha, 0.5)
    rgb = shade(c, ambient=0.62, light=0.55, spec=0.35)
    rgb = rgb / max(1e-3, float(np.percentile(rgb[c.alpha > 0.9].mean(-1), 97)))
    write(c, np.clip(rgb, 0, 1), "bar")


def bar_off():
    """An empty segment: only its outline, a thin bevelled ring (white: Image.color tints it)."""
    s = 16
    c = Canvas(s, s)
    d = c.rrect(0, 0, s, s, 2.5)
    e = -d
    ring = c.cover(d) * smooth(1.9, 1.3, e)
    c.alpha = ring                                     # a pure ring: drawn over a lit segment it must not tint it
    c.height = ring * 0.6
    c.color[:] = 1.0
    rgb = shade(c, ambient=0.75, light=0.4, spec=0.0)
    write(c, np.clip(rgb / rgb.max(), 0, 1), "bar_off")


def button(name, base, seed):
    """A raised steel button: a chamfered slab, a bolt in each corner."""
    w, h = 96, 40
    c = Canvas(w, h)
    d = c.rrect(0, 0, w, h, 4)
    e = -d
    c.alpha = c.cover(d)
    c.height = smooth(0, 2.4, e) * 1.0 + 0.04 * fbm(c, seed, 3, 2)
    painted_steel(c, seed, c.alpha, base, wear=0.9, rust=0.25)
    c.paint(np.clip(1 - e / 0.6, 0, 1) * c.alpha * 0.8, (8, 8, 8))
    for i, (bx, by) in enumerate(((5, 5), (w - 5, 5), (5, h - 5), (w - 5, h - 5))):
        bolt(c, bx, by, 1.7, slot=False, seed=seed + i)
    write(c, shade(c), name)


def keycap():
    """A keyboard key: a small raised steel cap with a dished top, worn bright at its edges, a dark gap round it."""
    s = 24
    c = Canvas(s, s)
    d = c.rrect(0, 0, s, s - 1, 3.5)
    e = -d
    c.alpha = c.cover(d)
    c.height = smooth(0, 3.0, e) * 1.2 - 0.25 * smooth(4, 9, e) + 0.03 * fbm(c, 66, 2, 2)
    painted_steel(c, 66, c.alpha, (64, 66, 68), wear=1.2, rust=0.05)
    c.paint(np.clip(1 - e / 0.6, 0, 1) * c.alpha * 0.85, (6, 6, 6))
    rgb = shade(c)
    sh = ndimage.gaussian_filter(ndimage.shift(c.alpha, (1.0 * K, 0), order=1, cval=0.0), 0.6 * K)
    a = np.maximum(c.alpha, sh * 0.6)
    write(c, rgb * (c.alpha / np.maximum(a, 1e-3))[..., None], "keycap", alpha=a)


def tab():
    w, h = 80, 36
    c = Canvas(w, h)
    d = c.rrect(0, 0, w, h + 8, 5)
    e = -d
    c.alpha = c.cover(d)
    c.height = smooth(0, 2.0, e) + 0.04 * fbm(c, 61, 3, 2)
    painted_steel(c, 61, c.alpha, (66, 68, 70), wear=0.9, rust=0.15)
    write(c, shade(c), "tab")


def grid():
    """The blueprint's graph lines (a tile): white, Image.color tints them cyan over the dark blue."""
    s = 32
    W = H = s * RES * SS
    im = Image.new("RGBA", (W, H), (255, 255, 255, 0))
    d = ImageDraw.Draw(im, "RGBA")
    for i in range(0, 4):
        x = i * W // 4
        a = 130 if i == 0 else 50
        wd = K if i == 0 else max(1, K // 2)
        d.line((x, 0, x, H), fill=(255, 255, 255, a), width=wd)
        d.line((0, x, W, x), fill=(255, 255, 255, a), width=wd)
    os.makedirs(OUT, exist_ok=True)
    im.resize((s * RES, s * RES), Image.LANCZOS).save(os.path.join(OUT, "grid.png"))


def body():
    """The blueprint's figure, front view, arms a little out: white lines (tinted cyan), muscles hinted."""
    w, h = 160, 320
    W, H = w * K, h * K
    im = Image.new("RGBA", (W, H), (255, 255, 255, 0))
    d = ImageDraw.Draw(im, "RGBA")
    cx = W / 2
    U = H / 320.0
    line = (255, 255, 255, 235)
    thin = (255, 255, 255, 110)
    lw, tw = int(1.6 * K), max(1, int(0.7 * K))

    def P(x, y):
        return (cx + x * U, y * U)

    side = [(0, 6), (11, 8), (17, 18), (18, 32), (14, 44), (10, 50), (10, 56), (24, 62), (38, 66), (46, 74), (50, 92),
            (54, 112), (58, 132), (62, 150), (64, 166), (66, 176), (62, 184), (56, 180), (54, 168), (50, 152), (44, 132),
            (40, 116), (36, 100), (34, 122), (32, 142), (34, 158), (36, 174), (34, 196), (30, 222), (28, 248), (26, 270),
            (26, 290), (30, 302), (28, 308), (14, 308), (12, 296), (12, 278), (10, 252), (8, 226), (6, 200), (2, 184), (0, 182)]
    pts = [P(x, y) for x, y in side] + [P(-x, y) for x, y in reversed(side)]
    d.line(pts + [pts[0]], fill=line, width=lw, joint="curve")
    for a, b in (((-10, 58), (-34, 64)), ((10, 58), (34, 64)), ((-30, 72), (0, 80)), ((30, 72), (0, 80)),
                 ((-26, 96), (0, 100)), ((26, 96), (0, 100)), ((0, 80), (0, 172)), ((-16, 112), (16, 112)),
                 ((-17, 128), (17, 128)), ((-18, 144), (18, 144)), ((-22, 162), (0, 184)), ((22, 162), (0, 184)),
                 ((-26, 236), (-12, 238)), ((26, 236), (12, 238)), ((-44, 96), (-40, 118)), ((44, 96), (40, 118)),
                 ((-52, 138), (-46, 150)), ((52, 138), (46, 150)), ((-24, 190), (-18, 226)), ((24, 190), (18, 226)),
                 ((-22, 254), (-16, 286)), ((22, 254), (16, 286))):
        d.line((P(*a), P(*b)), fill=thin, width=tw)
    d.line((P(0, 8), P(0, 46)), fill=(255, 255, 255, 50), width=tw)
    im = im.filter(ImageFilter.GaussianBlur(K * 0.25))
    glow = im.filter(ImageFilter.GaussianBlur(K * 2.5))
    out = Image.alpha_composite(glow, im)
    os.makedirs(OUT, exist_ok=True)
    out.resize((w * RES, h * RES), Image.LANCZOS).save(os.path.join(OUT, "body.png"))


def warn():
    """A warning: a red triangle with a white '!' and a dark rim, slightly embossed (its own colours)."""
    s = 48
    c = Canvas(s, s)
    tri = [(s / 2, 3), (s - 3, s - 5), (3, s - 5)]
    m = Image.new("L", (c.W, c.H), 0)
    ImageDraw.Draw(m).polygon([(x * K, y * K) for x, y in tri], fill=255)
    m = np.asarray(m.filter(ImageFilter.GaussianBlur(K * 0.3)), np.float32) / 255
    inner = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(int(2.4 * K) | 1)), np.float32) / 255
    c.alpha = m
    c.height = blur(m, 1.0) * 1.2
    c.paint(m, (40, 10, 8))
    c.paint(inner, (214, 48, 34))
    c.shine = inner * 0.4
    ex = Image.new("L", (c.W, c.H), 0)
    dd = ImageDraw.Draw(ex)
    dd.rounded_rectangle(((s / 2 - 2.6) * K, 15 * K, (s / 2 + 2.6) * K, 31 * K), 2 * K, fill=255)
    dd.ellipse(((s / 2 - 3) * K, 34 * K, (s / 2 + 3) * K, 40 * K), fill=255)
    ex = np.asarray(ex.filter(ImageFilter.GaussianBlur(K * 0.25)), np.float32) / 255
    c.paint(ex, (250, 245, 235))
    sh = ndimage.shift(m, (1.5 * K, 0.8 * K), order=1, cval=0.0) * (1 - m)
    rgb = shade(c, ambient=0.75, light=0.4, spec=0.4)
    a = np.maximum(m, sh * 0.5)
    rgb = rgb * (m / np.maximum(a, 1e-3))[..., None]
    write(c, rgb, "warn", alpha=a)


def plus():
    """A healing cross: amber with a dark rim, embossed (its own colours)."""
    s = 40
    c = Canvas(s, s)
    a, b = 13, 27
    d = np.minimum(np.maximum(np.maximum(a - c.x, c.x - b), np.maximum(3 - c.y, c.y - (s - 3))),
                   np.maximum(np.maximum(3 - c.x, c.x - (s - 3)), np.maximum(a - c.y, c.y - b)))
    m = c.cover(d)
    inner = c.cover(d + 1.2)
    c.alpha = m
    c.height = smooth(0, 2.0, -d)
    c.paint(m, (60, 36, 6))
    c.paint(inner, (240, 178, 40))
    c.shine = inner * 0.5
    rgb = shade(c, ambient=0.78, light=0.4, spec=0.5)
    write(c, rgb, "plus")


def screw():
    s = 16
    c = Canvas(s, s)
    c.height[:] = 0
    bolt(c, s / 2, s / 2, 6.2, seed=3)
    c.alpha = c.cover(c.circle(s / 2, s / 2, 6.4))
    write(c, shade(c, ambient=0.6), "screw")


def bag():
    """The backpack: a padded canvas body with leather binding round its edge (stitched), two leather straps with steel
    buckles down its sides, a leather name tag on top, a sunk steel tray in the middle where the grid's pockets lie (the
    HUD draws them), riveted at its corners. Its size is the inventory's bag (InventoryScreenBuilder): nothing stretches."""
    w, h = 260, 176
    c = Canvas(w, h)
    body = c.rrect(3, 7, w - 3, h - 2, 14)
    e = -body
    c.alpha = c.cover(body)
    # padded canvas: a soft pillow rising from the edge, puckered by the stitching
    pillow = np.sqrt(np.clip(e / 10.0, 0, 1)) * 1.4
    weave = (np.sin(c.x * K * 1.3) * np.sin(c.y * K * 1.3)) * 0.015
    c.height = pillow + 0.06 * fbm(c, 80, 6, 3) + weave
    tray = c.rrect(30, 22, w - 30, h - 20, 6)
    te = -tray
    tray_in = c.cover(tray)
    c.height = c.height * (1 - smooth(-3, 0, te)) + (0.35 - 0.9 * smooth(0, 3.5, te)) * smooth(-3, 0, te)
    # canvas colour: olive-brown cloth, dirty, darker in the folds
    base = np.array([96, 82, 58], np.float32) / 255
    blot = fbm(c, 81, 16, 4)
    fine = fbm(c, 82, 0.8, 2)
    cloth = base[None, None, :] * (0.72 + 0.4 * blot[..., None] + 0.18 * (fine[..., None] - 0.5))
    c.color = cloth
    c.shine[:] = 0.04
    # leather binding round the edge
    bind = smooth(-0.1, 0.4, e) * smooth(7.5, 6.8, e)
    leather = np.array([78, 46, 26], np.float32) / 255 * (0.75 + 0.5 * fbm(c, 83, 4, 3)[..., None])
    c.color = c.color * (1 - bind[..., None]) + leather * bind[..., None]
    c.shine = c.shine * (1 - bind) + 0.3 * bind
    c.height += bind * 0.4
    # stitches along the binding's inner edge
    for line_e in (5.6,):
        band = np.clip(1 - np.abs(e - line_e) / 0.45, 0, 1)
        along = np.where(np.abs(c.y - h / 2) > np.abs(c.x - w / 2) * (h / w), c.x, c.y)
        dash = (np.mod(along, 4.0) < 2.4).astype(np.float32)
        st = band * dash
        c.paint(st * 0.9, (214, 192, 150))
        c.height += st * 0.15
    # the tray: dark painted steel, riveted
    tc = Canvas(w, h)
    tc.height = c.height
    painted_steel(tc, 84, np.ones_like(c.alpha), (40, 41, 42), wear=0.8, rust=0.12)
    tm = smooth(-0.6, 0.4, te)
    c.color = c.color * (1 - tm[..., None]) + tc.color * tm[..., None]
    c.shine = c.shine * (1 - tm) + tc.shine * tm
    for i, (bx, by) in enumerate(((35, 27), (w - 35, 27), (35, h - 25), (w - 35, h - 25))):
        bolt(c, bx, by, 2.0, slot=False, seed=85 + i)
    # straps down the sides with buckles
    for side, x0 in ((0, 7), (1, w - 21)):
        sx0, sx1 = x0, x0 + 14
        strap = c.rrect(sx0, 2, sx1, h + 4, 2)
        sm = c.cover(strap) * c.alpha
        c.height = c.height * (1 - sm) + (c.height + 0.5) * sm
        sc = np.array([70, 40, 22], np.float32) / 255 * (0.7 + 0.5 * fbm(c, 90 + side, 3, 3)[..., None])
        c.color = c.color * (1 - sm[..., None]) + sc * sm[..., None]
        c.shine = c.shine * (1 - sm) + 0.35 * sm
        for edge in (sx0 + 1.6, sx1 - 1.6):
            st = np.clip(1 - np.abs(c.x - edge) / 0.4, 0, 1) * (np.mod(c.y, 4) < 2.3) * sm
            c.paint(st * 0.8, (200, 176, 136))
        # the buckle: a steel frame across the strap with its tongue
        by = h * 0.55
        outer = c.rrect(sx0 - 2.5, by - 9, sx1 + 2.5, by + 9, 2)
        hole = c.rrect(sx0 - 0.5, by - 6.5, sx1 + 0.5, by + 6.5, 1)
        ring = c.cover(outer) * (1 - c.cover(hole))
        c.height += ring * 0.9
        c.paint(ring, (150, 144, 128))
        c.shine = np.maximum(c.shine, ring * 0.9)
        tongue = c.cover(c.rrect((sx0 + sx1) / 2 - 0.8, by - 7, (sx0 + sx1) / 2 + 0.8, by + 2, 0.8))
        c.height += tongue * 0.7
        c.paint(tongue, (160, 152, 134))
        c.shine = np.maximum(c.shine, tongue * 0.9)
        # the strap's end loop under the buckle
        loop = c.cover(c.rrect(sx0 - 1, by + 12, sx1 + 1, by + 17, 1)) * c.alpha
        c.height += loop * 0.35
        c.paint(loop, (60, 34, 18))
    # the name tag on top: a leather flap with a brass rivet each side and a paper label
    tag = c.rrect(w / 2 - 30, 0, w / 2 + 30, 17, 3)
    tg = c.cover(tag)
    c.alpha = np.maximum(c.alpha, tg)
    c.height = c.height * (1 - tg) + (1.6 + 0.4 * smooth(0, 2, -tag)) * tg
    lc = np.array([84, 50, 28], np.float32) / 255 * (0.75 + 0.5 * fbm(c, 95, 3, 3)[..., None])
    c.color = c.color * (1 - tg[..., None]) + lc * tg[..., None]
    c.shine = c.shine * (1 - tg) + 0.35 * tg
    label = c.cover(c.rrect(w / 2 - 20, 3.5, w / 2 + 20, 13.5, 1))
    paper = np.array([196, 182, 150], np.float32) / 255 * (0.8 + 0.3 * fbm(c, 96, 2, 3)[..., None])
    c.color = c.color * (1 - label[..., None]) + paper * label[..., None]
    c.shine *= (1 - label)
    c.height -= label * 0.15
    for bx in (w / 2 - 25, w / 2 + 25):
        bolt(c, bx, 8.5, 1.6, head=(170, 140, 80), slot=False, seed=int(bx))
    # a drop shadow under the whole bag
    rgb = shade(c, ao=0.8)
    sh = ndimage.gaussian_filter(ndimage.shift(c.alpha, (2.5 * K, 0), order=1, cval=0.0), 2.0 * K)
    a = np.maximum(c.alpha, sh * 0.55)
    rgb = rgb * (c.alpha / np.maximum(a, 1e-3))[..., None]
    write(c, rgb, "bag", alpha=a)


# The zone lamp on the clock plate's left edge: an old filament bulb in a brass screw base, held by a bolted steel collar.
# Two sprites of one size drawn over each other: `lamp` (the collar, the base, the smoky glass) and `lamp_glow` (the
# filament, the light in the glass and a halo round it: white, tinted by the zone's colour; hidden, the bulb is dark).
LAMP_W, LAMP_H = 44, 84
LAMP_X = LAMP_W / 2
GLASS = (12.5, 6, 31.5, 55)          # the capsule's box


def lamp():
    c = Canvas(LAMP_W, LAMP_H)
    x0, y0, x1, y1 = GLASS
    # the steel collar the base sits in, bolted at the sides
    collar = c.cover(c.rrect(8, 64, 36, 76, 2.5))
    c.height += collar * (0.9 + 0.25 * smooth(0, 1.6, -c.rrect(8, 64, 36, 76, 2.5)))
    painted_steel(c, 151, collar, (58, 59, 60), wear=1.2, rust=0.4)
    c.alpha = np.maximum(c.alpha, collar)
    for bx in (11.5, 32.5):
        bolt(c, bx, 70, 1.9, seed=int(bx * 7))
    # the brass screw base: ridges round it, worn bright on their crests
    bd = c.rrect(13.5, 54, 30.5, 66, 2)
    base = c.cover(bd)
    ridge = 0.5 + 0.5 * np.cos((c.y - 54) / 2.2 * 2 * math.pi + (c.x - LAMP_X) * 0.12)
    rx = np.clip(1 - ((c.x - LAMP_X) / 8.5) ** 2, 0, 1)
    c.height = c.height * (1 - base) + (1.4 + rx * 1.2 + ridge * 0.45) * base
    brass = np.array([168, 134, 62], np.float32) / 255 * (0.8 + 0.35 * fbm(c, 152, 2, 3)[..., None])
    c.color = c.color * (1 - base[..., None]) + brass * base[..., None]
    c.shine = np.maximum(c.shine, base * 0.9)
    c.paint(base * (1 - ridge) * 0.35, (60, 40, 14))
    c.alpha = np.maximum(c.alpha, base)
    rgb = shade(c, bump=2.4)
    a = c.alpha.copy()
    # the glass: smoky amber, clearer in the middle, darker and denser at its rim (looked through more glass there)
    gd = c.rrect(x0, y0, x1, y1, (x1 - x0) / 2)
    g = c.cover(gd)
    rim = np.clip(1 + gd / 2.2, 0, 1) * g
    ga = g * (0.42 + 0.4 * rim)
    gcol = np.array([58, 46, 30], np.float32) / 255 * (0.85 + 0.3 * rim[..., None])
    # the stem and the two lead wires inside
    stem = c.cover(c.rrect(LAMP_X - 1.6, 38, LAMP_X + 1.6, 56, 0.8)) * g
    wires = np.zeros_like(g)
    for wx in (-3.5, 3.5):
        wires = np.maximum(wires, np.clip(1 - np.abs(c.x - LAMP_X - wx * np.clip((c.y - 36) / 18, 0, 1)) / 0.35, 0, 1) * (c.y > 34) * (c.y < 55))
    gcol = gcol * (1 - stem[..., None] * 0.5) + np.array([0.55, 0.5, 0.42], np.float32) * wires[..., None] * 0.7
    ga = np.maximum(ga, np.maximum(stem * 0.6, wires * 0.85 * g))
    # reflections: a long streak down the left of the capsule, a small one at the top right
    streak = np.clip(1 - np.abs(c.x - (x0 + 3.6)) / 1.1, 0, 1) * smooth(y0 + 5, y0 + 12, c.y) * smooth(y1 - 4, y1 - 12, c.y) * g
    dot = np.clip(1 - np.hypot(c.x - (x1 - 5), c.y - (y0 + 7)) / 1.6, 0, 1) * g
    refl = np.clip(streak * 0.85 + dot * 0.7, 0, 1)
    gcol = gcol * (1 - refl[..., None]) + refl[..., None]
    ga = np.maximum(ga, refl * 0.9)
    # the glass over the metal: "over" compositing (the glass's own alpha over the base and the collar)
    out_a = ga + a * (1 - ga)
    rgb = (gcol * ga[..., None] + rgb * (a * (1 - ga))[..., None]) / np.maximum(out_a, 1e-4)[..., None]
    write(c, rgb, "lamp", alpha=out_a)


def lamp_glow():
    c = Canvas(LAMP_W, LAMP_H)
    x0, y0, x1, y1 = GLASS
    # the filament: six fine wires strung from a crown at the top down to the stem, looped at both ends
    fil = np.zeros((c.H, c.W), np.float32)
    top, bot = 13.0, 33.0
    for i in range(6):
        fx = LAMP_X - 6.2 + i * 2.48
        sway = 0.5 * np.sin((c.y - top) / (bot - top) * math.pi) * (1 if i % 2 else -1)
        on = (c.y > top) * (c.y < bot)
        fil = np.maximum(fil, np.clip(1 - np.abs(c.x - fx - sway) / 0.42, 0, 1) * on)
    for yy, xs in ((top, (LAMP_X - 6.2, LAMP_X + 6.2)), (bot, (LAMP_X - 6.2, LAMP_X + 6.2))):
        fil = np.maximum(fil, np.clip(1 - np.abs(c.y - yy) / 0.42, 0, 1) * (c.x > xs[0] - 0.3) * (c.x < xs[1] + 0.3))
    fil = np.maximum(fil, np.clip(1 - np.abs(c.x - LAMP_X) / 0.32, 0, 1) * (c.y > bot) * (c.y < 38))
    gd = c.rrect(x0, y0, x1, y1, (x1 - x0) / 2)
    g = c.cover(gd)
    inner = blur(fil, 1.6) * 4.0 + blur(fil, 4.0) * 3.0
    fill = g * (0.35 + 0.65 * smooth(28, 6, np.hypot((c.x - LAMP_X) * 1.6, c.y - 23)))
    halo = blur(g, 6.0) * 0.55
    a = np.clip(fil + inner * 0.9 + fill * 0.28 + halo * 0.8, 0, 1)
    c.alpha = a
    # the colour: white, the filament itself a touch brighter than its light (the tint does the rest)
    core = np.clip(fil + inner * 0.3, 0, 1)
    rgb = np.ones((c.H, c.W, 3), np.float32) * (0.78 + 0.22 * core)[..., None]
    write(c, rgb, "lamp_glow")


def main():
    plate("plate", 11, (46, 47, 48), (62, 60, 56), 0.55)
    plate("plate_light", 13, (64, 65, 66), (84, 82, 76), 0.4)
    well()
    slot()
    pocket()
    bar()
    bar_off()
    button("button", (72, 74, 76), 41)
    button("button_hot", (120, 96, 54), 43)
    tab()
    keycap()
    grid()
    body()
    warn()
    plus()
    screw()
    bag()
    lamp()
    lamp_glow()


if __name__ == "__main__":
    main()
