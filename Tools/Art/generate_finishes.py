"""The finishes of rooms: tileable PBR surfaces for walls, floors and ceilings, made to what the real ones are.

Run:  SURFACE_SIZE=2048 python Tools/Art/generate_finishes.py [names]   (writes Assets/_Game/Art/Textures/Surfaces/<name>/;
      2048 since 2026-12-05: at 1024 a wall seen from a step away was softer than the screen — the widths are kept, PX)
      python Tools/Art/generate_finishes.py sheet x.png  (a contact sheet, lit from the side)

Each is a folder like the things' surfaces (generate_surfaces.py): albedo.jpg neutral round BASE (the material's colour
tints it), normal.jpg (OpenGL), mask.png (R metal, G occlusion, A smoothness). What makes each one read as itself is
its construction, not its colour: a glazed tile is a mirror-smooth face with a rounded edge and a matt, sunk grout
joint; a carpet tile is a pile turned a quarter from its neighbour; an acoustic tile is fissured mineral board in a
painted T-bar grid; painted block keeps its mortar joints under the paint. How many metres one texture covers is in
AssetBuilder.Surfaces (Surfaces), which must match the sizes written here.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_surfaces as gs  # noqa: E402  (its helpers: band, blobs, step, save, scratches)

N, BASE, X, Y = gs.N, gs.BASE, gs.X, gs.Y
band, blobs, step = gs.band, gs.blobs, gs.step

# Every width below (joints, bevels, the T-bar) is in pixels of a 1024 texture, and grid() hands out distances in those
# pixels: SURFACE_SIZE=2048 draws the same rooms twice as sharp, not with joints half as wide. The normals' strength
# follows too (a slope over twice the pixels is half as steep a pixel).
PX = N / 1024.0


def save(name, albedo, height, smooth, metal=0.0, ao=None, strength=1.0):
    gs.save(name, albedo, height, smooth, metal, ao, strength * PX)


def grid(cols, rows, offset=False):
    """A grid of tiles over the texture: each pixel's distance (pixels) to the nearest joint and its tile's number."""
    u, v = X * cols, Y * rows
    row = np.floor(v)
    if offset:
        u = u + 0.5 * (row % 2)
    fu, fv = u - np.floor(u), v - row
    du = np.minimum(fu, 1 - fu) * (1024.0 / cols)                     # (in pixels of a 1024 texture: PX)
    dv = np.minimum(fv, 1 - fv) * (1024.0 / rows)
    tile = (np.floor(u) % cols) + cols * row
    return np.minimum(du, dv), tile.astype(np.int64)


def per_tile(tile, seed, spread):
    """One random number a tile (zero mean): every tile of a batch a little different."""
    r = np.random.default_rng(seed).standard_normal(int(tile.max()) + 1) * spread
    return r[tile]


def face(d, joint, bevel):
    """Height over the joint: 0 in the joint, rising round the edge over `bevel` pixels, 1 on the face."""
    t = np.clip((d - joint) / max(bevel, 1e-3), 0, 1)
    return np.sin(t * np.pi / 2) ** 1.5


def glazed(name, cols, rows, joint, bevel, offset=False, seed=1, wave=0.004, tone=0.012, grout=0.74, glaze=0.86):
    """Glazed ceramic: a near-mirror face with a slow wave, rounded edges, a matt grout joint a shade off the tile."""
    d, tile = grid(cols, rows, offset)
    h = face(d, joint, bevel)
    slow = band(seed, 2, 16, fall=1.0)
    a = np.where(h > 0.05, BASE + per_tile(tile, seed + 1, tone) + 0.004 * slow, BASE * grout)
    a = a + 0.02 * band(seed + 2, 120, 400, fall=0.2) * (h < 0.05)           # sand in the grout
    smooth = np.where(h > 0.5, glaze - 0.03 * np.clip(band(seed + 3, 4, 40), 0, 3) / 3, 0.18)
    ao = np.where(h > 0.05, 1.0, 0.72)
    save(name, a, h + wave * slow * h, smooth, ao=ao, strength=2.6)


def tile_square():
    """Wall tiles 15 x 15 cm (a texture of 0.6 m: 4 x 4), 2.5 mm joints, a soft rounded edge."""
    glazed("tile_square", 4, 4, joint=2.2, bevel=3.0, seed=401)


def tile_subway():
    """Metro tiles 7.5 x 15 cm laid half-bond (0.6 m: 4 across, 8 up), a pronounced bevel."""
    glazed("tile_subway", 4, 8, joint=2.0, bevel=5.0, offset=True, seed=411, tone=0.016)


def tile_mosaic():
    """Mosaic 2.5 cm (0.3 m: 12 x 12), wide joints for its size, each chip its own shade."""
    glazed("tile_mosaic", 12, 12, joint=3.0, bevel=3.0, seed=421, tone=0.03, grout=0.8, glaze=0.8)


def tile_floor():
    """Porcelain floor tiles 30 x 30 cm (1.2 m: 4 x 4): a honed, faintly clouded face (not glazed), tight joints."""
    d, tile = grid(4, 4)
    h = face(d, 1.6, 2.5)
    cloud = band(431, 6, 60, fall=0.7)
    speck = band(432, 150, 450, fall=0.2)
    a = np.where(h > 0.05, BASE + per_tile(tile, 433, 0.015) + 0.012 * cloud + 0.01 * speck, BASE * 0.7)
    smooth = np.where(h > 0.5, 0.46 + 0.04 * np.clip(cloud, -2, 2) / 2, 0.15)
    save("tile_floor", a, h + 0.01 * speck * h, smooth, ao=np.where(h > 0.05, 1.0, 0.75), strength=2.2)


def terrazzo():
    """Terrazzo (2 m): marble chips of three sizes in a cement ground, ground flat and polished."""
    a = BASE * 0.97 + 0.012 * band(441, 3, 20, fall=1.0)
    for i, (lo, hi, amount, shade) in enumerate([(30, 70, 0.1, 0.1), (60, 140, 0.12, -0.12), (120, 260, 0.14, 0.06), (90, 200, 0.05, -0.25)]):
        chip = blobs(442 + i, lo, hi, amount, 0.25)
        a = a * (1 - chip) + (BASE + shade + 0.03 * band(450 + i, 40, 200)) * chip
    pits = blobs(460, 200, 450, 0.01, 0.3)
    save("terrazzo", a - 0.15 * pits, -pits, 0.7 - 0.4 * pits + 0.02 * band(461, 3, 20), strength=1.2)


def vinyl():
    """Sheet vinyl (1.5 m): fine flecks of lighter and darker chip through the body, a waxed, slightly uneven sheen."""
    light = blobs(471, 120, 400, 0.08, 0.3)
    dark = blobs(472, 120, 400, 0.06, 0.3)
    cloud = band(473, 3, 24, fall=1.0)
    a = BASE + 0.07 * light - 0.09 * dark + 0.012 * cloud
    save("vinyl", a, 0.3 * band(474, 80, 300, fall=0.3), 0.52 + 0.06 * np.clip(cloud, -2, 2) / 2, strength=0.25)


def carpet_tile():
    """Carpet tiles 50 x 50 cm (2 m: 4 x 4): a loop pile, each tile laid a quarter turn from its neighbours (the pile
    takes the light differently), the seams barely there."""
    d, tile = grid(4, 4)
    cols = (tile % 4) + (tile // 4)
    turned = (cols % 2).astype(bool)
    along = band(481, 120, 420, sx=0.35, fall=0.2)
    across = band(482, 120, 420, sy=0.35, fall=0.2)
    pile = np.where(turned, along, across)
    loops = band(483, 300, 500, fall=0.0)
    shade = np.where(turned, 0.02, -0.02)
    seam = 1 - step(0.0, 1.5, d)
    a = BASE + shade + 0.05 * pile + 0.03 * loops - 0.06 * seam + 0.015 * band(484, 2, 12, fall=1.0)
    save("carpet_tile", a, pile + 0.6 * loops - 1.5 * seam, 0.04 + 0.0 * pile, ao=1 - 0.15 * seam, strength=0.5)


def acoustic():
    """Acoustic ceiling tiles 60 x 60 cm in a white T-bar grid (1.2 m: 2 x 2): mineral board with worm-like fissures and
    pinholes, matt; the T-bar a painted steel strip 15 mm, a little proud and with some sheen."""
    d, tile = grid(2, 2)
    bar = 1 - step(5.5, 7.0, d)                                        # 15 mm face: half of it each side of the joint
    worm = band(491, 60, 220, fall=0.3)
    fissure = step(1.6, 2.2, np.abs(band(492, 25, 90, fall=0.6)) * 1.2) * (1 - bar)
    pin = blobs(493, 250, 480, 0.02, 0.2) * (1 - bar)
    board = BASE + 0.012 * worm + per_tile(tile, 494, 0.008) - 0.18 * fissure - 0.22 * pin
    edge = (1 - step(7.0, 12.0, d)) * (1 - bar)                        # the board's cut edge falls back from the bar
    a = np.where(bar > 0.5, BASE * 1.03, board - 0.05 * edge)
    h = 0.4 * bar - 0.25 * edge + 0.05 * worm * (1 - bar) - 0.6 * fissure - 0.8 * pin
    smooth = np.where(bar > 0.5, 0.5, 0.06)
    save("acoustic", a, h, smooth, ao=1 - 0.2 * edge - 0.3 * fissure, strength=1.4)


def paper(seed):
    """Wallpaper's own paper: a fine fibre and a slight emboss."""
    return band(seed, 150, 450, fall=0.25)


def wallpaper_stripe():
    """Striped wallpaper (a roll 53 cm wide is the texture): a broad and a narrow stripe in two shades, a fine one between."""
    x = X * 53.0                                                       # centimetres across the roll
    stripe = np.zeros_like(X)
    for lo, hi, k in [(0, 13, 0.0), (13, 14, -0.1), (14, 26.5, -0.05), (26.5, 27.5, -0.1), (27.5, 40, 0.0), (40, 53, -0.05)]:
        stripe += np.where((x >= lo) & (x < hi), k, 0.0)
    stripe = ndimage.gaussian_filter(stripe, 0.8 * PX, mode="wrap")
    fibre = paper(501)
    a = BASE + stripe * 0.9 + 0.01 * fibre
    save("wallpaper_stripe", a, fibre + 3 * stripe, 0.22 + 0.4 * stripe, strength=0.15)


def motif(seed, count, size, kind):
    """A repeat of small printed motifs on a half-drop grid (0..1 coverage); `count` a square of an even number, so the
    drop repeats across the tile's top and bottom."""
    s = 2
    img = Image.new("L", (N * s, N * s), 0)
    d = ImageDraw.Draw(img)
    cols = int(np.sqrt(count))
    r = np.random.default_rng(seed)
    for i in range(cols):
        for j in range(cols):
            cx = (i + 0.5 + 0.5 * (j % 2)) / cols * N
            cy = (j + 0.5) / cols * N
            turns = [k * 2 * np.pi / 5 + r.random() * 0.2 for k in range(5)]   # (one sprig: the same in every copy round the tile)
            for ox in (-N, 0, N):
                for oy in (-N, 0, N):
                    x, y, q = (cx + ox) * s, (cy + oy) * s, size * N * s
                    if kind == "diamond":
                        d.polygon([(x, y - q), (x + q * 0.6, y), (x, y + q), (x - q * 0.6, y)], fill=255)
                        d.polygon([(x, y - q * 0.45), (x + q * 0.27, y), (x, y + q * 0.45), (x - q * 0.27, y)], fill=0)
                    else:                                              # a sprig: a stem and five leaves round a centre
                        for a in turns:
                            ex, ey = x + np.cos(a) * q, y + np.sin(a) * q
                            d.ellipse((ex - q * 0.32, ey - q * 0.32, ex + q * 0.32, ey + q * 0.32), fill=255)
                        d.ellipse((x - q * 0.25, y - q * 0.25, x + q * 0.25, y + q * 0.25), fill=160)
    return np.asarray(img.resize((N, N), Image.LANCZOS), dtype=np.float64) / 255.0


def wallpaper_diamond():
    """Wallpaper with a small diamond repeat (53 cm roll), printed a shade darker, slightly glossier ink."""
    m = motif(511, 64, 0.03, "diamond")   # (an even number of rows: the half-drop repeats over the tile)
    fibre = paper(512)
    a = BASE - 0.11 * m + 0.01 * fibre
    save("wallpaper_diamond", a, fibre + 1.5 * m, 0.2 + 0.12 * m, strength=0.15)


def wallpaper_floral():
    """Wallpaper with scattered small sprigs (53 cm roll), the print a shade off the ground."""
    m = motif(521, 36, 0.03, "sprig")
    fibre = paper(522)
    a = BASE - 0.14 * m + 0.01 * fibre
    save("wallpaper_floral", a, fibre + 1.2 * m, 0.18 + 0.1 * m, strength=0.15)


def block_painted():
    """Concrete block 40 x 20 cm painted over (1.2 m: 3 x 6, half-bond): the concave mortar joint and the block's open
    texture still show through the paint; a satin wall paint."""
    d, tile = grid(3, 6, offset=True)
    joint = 1 - step(3.0, 7.0, d)                                     # tooled concave joint ~1 cm
    pores = blobs(531, 150, 450, 0.12, 0.3)
    lump = band(532, 20, 120, fall=0.5)
    a = BASE + 0.012 * lump - 0.03 * pores - 0.04 * joint + per_tile(tile, 533, 0.006)
    h = -1.0 * joint ** 0.7 - 0.25 * pores + 0.1 * lump
    save("block_painted", a, h, 0.32 - 0.1 * pores - 0.05 * joint, ao=1 - 0.25 * joint, strength=2.0)


def plaster_ceiling():
    """A plastered, painted ceiling (2.5 m): smoother than a wall, the trowel's slow sweeps, a dead-flat matt paint."""
    trowel = band(541, 2, 14, fall=1.1)
    fine = band(542, 120, 400, fall=0.3)
    a = BASE + 0.006 * trowel + 0.003 * fine
    save("plaster_ceiling", a, 6 * trowel + fine, 0.12 + 0.01 * trowel, strength=0.05)


FINISHES = [tile_square, tile_subway, tile_mosaic, tile_floor, terrazzo, vinyl, carpet_tile, acoustic,
            wallpaper_stripe, wallpaper_diamond, wallpaper_floral, block_painted, plaster_ceiling]


def sheet(path):
    t = 384
    cols = 5
    img = Image.new("RGB", (cols * t, ((len(FINISHES) + cols - 1) // cols) * t))
    for i, f in enumerate(FINISHES):
        d = os.path.join(gs.OUT, f.__name__)
        a = np.asarray(Image.open(os.path.join(d, "albedo.jpg")).resize((768, 768), Image.LANCZOS), float) / 255
        nm = np.asarray(Image.open(os.path.join(d, "normal.jpg")).resize((768, 768), Image.LANCZOS), float) / 127.5 - 1
        sm = np.asarray(Image.open(os.path.join(d, "mask.png")).resize((768, 768), Image.LANCZOS), float)[..., 3] / 255
        l = np.array([-0.55, 0.45, 0.7]); l /= np.linalg.norm(l)
        hv = l + np.array([0, 0, 1.0]); hv /= np.linalg.norm(hv)
        diff = np.clip((nm * l).sum(-1), 0, 1)
        spec = np.clip((nm * hv).sum(-1), 0, 1) ** (2 + 200 * sm ** 3) * sm * 0.6
        p = np.clip(a * (0.25 + diff[..., None]) + spec[..., None], 0, 1)
        p = Image.fromarray((p * 255).astype(np.uint8)).crop((0, 0, t, t))
        ImageDraw.Draw(p).text((4, 4), f.__name__, fill=(220, 30, 30))
        img.paste(p, ((i % cols) * t, (i // cols) * t))
    img.save(path)


if __name__ == "__main__":
    args = sys.argv[1:]
    if args and args[0] == "sheet":
        sheet(args[1])
    else:
        for f in FINISHES:
            if not args or f.__name__ in args:
                f()
