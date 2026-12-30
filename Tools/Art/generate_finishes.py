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
band, blobs, step, scratches = gs.band, gs.blobs, gs.step, gs.scratches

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


def tilt(cols, rows, offset, tile, seed, degrees, strength=2.6):
    """A height ramp across every tile of a grid: each laid a fraction of a degree out of plane (sd `degrees`), its own
    way. In the height units of a texture saved at `strength`."""
    u, v = X * cols, Y * rows
    row = np.floor(v)
    if offset:
        u = u + 0.5 * (row % 2)
    fu, fv = u - np.floor(u) - 0.5, v - row - 0.5
    r = np.random.default_rng(seed)
    slope = np.tan(np.radians(degrees)) / strength                     # (height a 1024-pixel: what the normal's strength turns into the angle)
    tx, ty = r.standard_normal(int(tile.max()) + 1) * slope, r.standard_normal(int(tile.max()) + 1) * slope
    return tx[tile] * fu * (1024.0 / cols) + ty[tile] * fv * (1024.0 / rows)


def glazed(name, cols, rows, joint, bevel, offset=False, seed=1, wave=0.04, tone=0.012, grout=0.74, glaze=0.86):
    """Glazed ceramic: a near-mirror face with a slow wave, rounded edges, a matt grout joint a shade off the tile."""
    d, tile = grid(cols, rows, offset)
    h = face(d, joint, bevel)
    slow = band(seed, 2, 16, fall=1.0)
    lean = tilt(cols, rows, offset, tile, seed + 7, 0.4) * step(0.5, 1.0, h)        # (no two tiles lie in one plane: each catches the lamp its own way)
    a = np.where(h > 0.05, BASE + per_tile(tile, seed + 1, tone) + 0.004 * slow, BASE * grout)
    a = a + 0.02 * band(seed + 2, 120, 400, fall=0.2) * (h < 0.05)           # sand in the grout
    # (a glaze shows its cleaning: dried drops of hard water and a cloth's passes dull it in places — its only marks,
    # since 2026-12-13 the shader lays no gloss pattern of its own)
    marks, _, _ = gs.story(name, streaks=0.012, spots=0.016)
    smooth = np.where(h > 0.5, glaze - 0.03 * np.clip(band(seed + 3, 4, 40), 0, 3) / 3 + marks, 0.18)
    ao = np.where(h > 0.05, 1.0, 0.72)
    a = a * (1 - 0.45 * (1 - ao))                                      # (the joint is dark under any lamp, not in ambient light alone)
    save(name, a, h + lean + wave * slow * step(0.5, 1.0, h), smooth, ao=ao, strength=2.6)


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
    # (how smooth: the level the finish is sold at — PhysicalMaterials.Sheen in the game's code; the asset builder only
    # trims it. Matt porcelain 0.68: at 0.46 it was a flat ceiling paint)
    marks, _, _ = gs.story("tile_floor", scuffs=0.015, polish=0.02)   # (heels scuff a honed face; where people walk it buffs up)
    smooth = np.where(h > 0.5, 0.68 + 0.03 * np.clip(cloud, -2, 2) / 2 + marks, 0.15)
    lean = tilt(4, 4, False, tile, 437, 0.2, 2.2) * step(0.5, 1.0, h)
    save("tile_floor", a, h + lean + 0.01 * speck * h, smooth, ao=np.where(h > 0.05, 1.0, 0.75), strength=2.2)


def terrazzo():
    """Terrazzo (2 m): broken marble in a cement ground, ground flat and polished, poured in fields of 2 m between zinc
    strips. The chips are stones of 3-20 mm with straight broken sides, all flush: what tells them apart is their colour
    and their higher polish, never a shadow."""
    # (until 2026-12-30 round blobs up to 3 cm across, dark specks and pits with steep sides: a floor of wet gravel)
    a = np.repeat((BASE * 0.955 + 0.01 * band(441, 3, 20, fall=1.0) + 0.012 * band(440, 150, 600))[..., None], 3, -1)
    chips = np.zeros((N, N))
    #      (stones, how much of its cell each fills, their shades and shares)
    shades = np.array([(0.985, 0.98, 0.965), (0.94, 0.92, 0.885), (0.80, 0.785, 0.76), (0.88, 0.845, 0.79), (0.66, 0.64, 0.62), (0.55, 0.50, 0.46)])
    for seed, count, keep, gap, share in ((445, 90000, 0.42, 0.00035, (0.3, 0.27, 0.2, 0.12, 0.08, 0.03)), (444, 21000, 0.34, 0.0007, (0.34, 0.28, 0.16, 0.13, 0.06, 0.03)),
                                          (443, 6500, 0.2, 0.0012, (0.36, 0.3, 0.14, 0.15, 0.03, 0.02))):
        cell, edge = gs.voronoi(seed, count)
        r = np.random.default_rng(seed + 20)
        there = r.random(count) < keep
        inside = gap * (0.7 + 1.6 * r.random(count))                      # (how thick the cement stands round it)
        chip = step(0.0, 0.0006, edge - inside[cell]) * there[cell]
        colour = shades[r.choice(len(shades), count, p=np.array(share) / sum(share))] * (1 + 0.03 * r.standard_normal(count))[:, None]
        veins = 1 + 0.02 * band(seed + 30, 60, 300)
        a = a * (1 - chip[..., None]) + colour[cell] * veins[..., None] * chip[..., None]
        chips = np.maximum(chips, chip)
    d, _ = grid(1, 1)                                                     # (pixels of a 1024 texture: 2 mm each)
    strip = 1 - step(0.8, 1.4, d)
    a = a * (1 - strip[..., None]) + BASE * 0.86 * strip[..., None]
    a *= BASE / a.mean((0, 1))                                            # (each channel: the material's colour is the floor's)
    # (marble takes a higher polish than the cement round it; heels scuff both)
    sheen, _, _ = gs.story("terrazzo", scuffs=0.015, spots=0.01)
    smooth = 0.7 + 0.05 * (chips - chips.mean()) + 0.015 * band(461, 3, 20) + sheen
    save("terrazzo", a, 0.1 * band(460, 40, 200, fall=0.5) - 0.8 * strip, smooth, metal=strip, strength=0.06)


def wall_guard():
    """Rigid vinyl wall protection (1.2 m), the sheet over a hospital's lower wall: one even colour with a fine leather-like
    emboss of 1-3 mm that keeps trolleys' scratches from showing, a sheet's joint every 1.2 m."""
    cell, edge = gs.voronoi(621, 210000)
    bump = step(0.0, 0.0011, edge)
    r = np.random.default_rng(622)
    joint = 1 - step(0.7, 1.5, np.abs(X * 1024.0 - 512.0))
    a = BASE + 0.006 * (bump - bump.mean()) + 0.003 * band(623, 2, 10, fall=1.0) - 0.12 * joint
    h = bump * (0.7 + 0.6 * r.random(210000))[cell] - 1.5 * joint
    smooth = 0.57 + 0.03 * (bump - bump.mean()) - 0.12 * joint + 0.008 * band(624, 4, 30)
    save("wall_guard", a, h, smooth, strength=0.11)


def vinyl():
    """Sheet vinyl (1.5 m): fine flecks of lighter and darker chip through the body, a waxed, slightly uneven sheen; a
    welded seam a texture (the sheets come 2 m wide), heel scuffs and the hairlines of traffic in its polish - fine and
    directional, nothing wider than a shoe: blotches of sheen read as a wet floor."""
    # (chips of 2-6 mm: at 120-400 cycles they were a pixel or two and gone a step away - the sheet read as plain paint)
    light = blobs(471, 70, 240, 0.10, 0.25)
    dark = blobs(472, 70, 240, 0.08, 0.25)
    cloud = band(473, 3, 24, fall=1.0)
    seam = 1 - step(1.2, 2.2, np.abs(X * 1024.0 - 512.0))               # a weld rod 3 mm, trimmed flush
    scuff = np.clip(scratches(476, 40, 0.05, 2.5), 0, 1)
    hair = np.clip(scratches(477, 400, 0.12, 0.6, spread=0.5), 0, 1)
    buff = band(478, 6, 30, sx=0.3)                                    # the polisher's arcs
    a = BASE + 0.07 * light - 0.09 * dark + 0.012 * cloud - 0.04 * seam - 0.05 * scuff
    h = 0.3 * band(474, 80, 300, fall=0.3) - 1.2 * seam
    smooth = 0.70 + 0.015 * np.clip(cloud, -2, 2) / 2 + 0.012 * np.clip(buff, -2, 2) - 0.15 * seam - 0.2 * scuff - 0.06 * hair
    smooth += 0.70 - smooth.mean()                                     # (the level it is sold at stays: PhysicalMaterials.Sheen)
    save("vinyl", a, h, smooth, strength=0.12)   # (a satin floor finish; a buffed one is the builder's x 1.1)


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
    shade = np.where(turned, 0.006, -0.006)   # (0.02 until 2026-12-12: a checkerboard across a room; the turned pile and the seams still show the tiles up close)
    seam = 1 - step(0.0, 1.5, d)
    a = BASE + shade + 0.05 * pile + 0.03 * loops - 0.06 * seam + 0.015 * band(484, 2, 12, fall=1.0)
    save("carpet_tile", a, pile + 0.6 * loops - 1.5 * seam, 0.04 + 0.0 * pile, ao=1 - 0.15 * seam, strength=0.25)   # (0.5 until 2026-12-13: a 33° mean tilt, a pile like a scouring pad; ~14° now)


def acoustic():
    """Acoustic ceiling tiles 60 x 60 cm in a white T-bar grid (1.2 m: 2 x 2): mineral board with fine worm-like
    fissures (a millimetre or two wide, a finger's width long) and pinholes, matt; the tile's stepped edge leaves a
    shadow gap beside the T-bar — the dark line that draws the grid from across a room; the bar a painted steel strip
    15 mm, a little proud and with some sheen."""
    d, tile = grid(2, 2)
    bar = 1 - step(5.5, 7.0, d)                                        # 15 mm face: half of it each side of the joint
    reveal = (1 - step(7.0, 10.5, d)) * (1 - bar)                      # the stepped edge's gap, 4 mm
    worm = band(491, 60, 220, fall=0.3)
    # the fissures: stretches of the contour lines of a noise (thin, winding), where another noise lets them show
    # (at 30-80 cycles they were worms 3-6 cm long and 4 mm wide, each one seen from across a room: a fine-fissured
    # tile's are 5-20 mm by 1-2 mm and melt into a grey grain from there, 2026-12-13)
    line = 1 - step(0.10, 0.26, np.abs(band(492, 75, 190, sx=0.7, fall=0.4)))
    fissure = line * step(0.3, 0.9, band(495, 45, 120, fall=0.5)) * (1 - bar) * (1 - reveal)
    pin = blobs(493, 300, 500, 0.015, 0.2) * (1 - bar)
    board = BASE - 0.015 + 0.010 * worm + per_tile(tile, 494, 0.02) - 0.24 * fissure - 0.2 * pin
    a = np.where(bar > 0.5, BASE * 1.04, board) - 0.3 * reveal
    h = 0.5 * bar - 0.7 * reveal + 0.04 * worm * (1 - bar) - 0.5 * fissure - 0.6 * pin
    smooth = np.where(bar > 0.5, 0.5, 0.06)
    save("acoustic", a, h, smooth, ao=1 - 0.45 * reveal - 0.3 * fissure, strength=1.4)


def metal_ceiling():
    """Clip-in metal ceiling tiles 60 x 60 cm (1.2 m: 2 x 2), the hygienic ceiling of corridors and wet rooms:
    powder-coated steel pans, a plain 4 cm border round a field of 3 mm holes 8 mm apart (72 a tile's side), the pan's
    edge rounded into a dark 3 mm joint; satin."""
    d, tile = grid(2, 2)
    joint = 1 - step(1.2, 2.4, d)
    bevel = (1 - step(2.4, 7.0, d)) * (1 - joint)
    field = step(34.5, 36.0, d)                                        # (between two rows of holes: none cut in half)
    holes = 144                                                        # (a whole number a texture: the pattern tiles)
    hu, hv = X * holes, Y * holes
    r = np.hypot(hu - np.floor(hu) - 0.5, hv - np.floor(hv) - 0.5) * (1024.0 / holes)
    hole = (1 - step(1.05, 1.75, r)) * field
    dish = band(551, 2, 6, fall=1.0)                                   # (a thin pan is never quite flat)
    a = BASE + per_tile(tile, 552, 0.006) - 0.7 * hole - 0.55 * joint - 0.06 * bevel
    h = 0.03 * dish - 1.0 * hole - 1.2 * joint - 0.5 * bevel
    marks, _, _ = gs.story("metal_ceiling", spots=0.01)   # (condensation dries in spots on a wet room's pans)
    smooth = 0.52 - 0.45 * np.maximum(hole, joint) + 0.01 * dish + marks * (1 - np.maximum(hole, joint))
    save("metal_ceiling", a, h, smooth, ao=1 - 0.8 * hole - 0.6 * joint, strength=1.6)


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
    marks, _, _ = gs.story("block_painted", scuffs=0.012, polish=0.015)   # (things knocked along it, hands where it is leant on)
    save("block_painted", a, h, 0.6 - 0.12 * pores - 0.08 * joint + marks * (1 - joint), ao=1 - 0.25 * joint, strength=2.0)   # (a low-sheen wall paint, 0.58 on the whole)


def plaster_ceiling():
    """A plastered, painted ceiling (2.5 m): smoother than a wall, the trowel's slow sweeps, a dead-flat matt paint."""
    trowel = band(541, 2, 14, fall=1.1)
    fine = band(542, 120, 400, fall=0.3)
    a = BASE + 0.006 * trowel + 0.003 * fine
    save("plaster_ceiling", a, 6 * trowel + fine, 0.42 + 0.01 * trowel, strength=0.05)   # (a flat ceiling paint: ≤ 5 gloss units — not chalk)


# ------------------------------------------------------------------------------------------------- the old kit's finishes
# (2026-12-13: the house looks' walls, floors and ceilings that were 512 px pictures without relief or sheen — the
# shader's gloss patterns were all that varied them. Each texture is made at the size a room look already gives it,
# AssetBuilder.HouseLooks / Rooms: the looks are hand-editable assets the builder does not rewrite.)

def tile_small():
    """Small glazed wall tiles, 8 x 8 a texture (laid at 1.2-1.5 m: 15-19 cm tiles; a bathroom floor at 0.8 m, 10 cm),
    2-3 mm joints, a soft edge: the flats' bathrooms and kitchens, a wet room's walls."""
    glazed("tile_small", 8, 8, joint=1.1, bevel=1.8, seed=601, tone=0.01)


def tile_checker():
    """Vinyl composition tiles 30 x 30 cm (1.2 m: 4 x 4) laid as a checkerboard of a pale and a dark tile: a satin wax
    coat, the faint mottle of the chips in the body, tight butt joints, heel scuffs, buffed where people walk."""
    d, tile = grid(4, 4)
    dark = ((tile % 4) + (tile // 4)) % 2 == 1
    h = face(d, 0.6, 1.2)
    mottle = band(611, 40, 160, fall=0.5)
    cloud = band(612, 3, 24, fall=1.0)
    a = np.where(dark, BASE * 0.34, BASE) * (1 + 0.04 * mottle + per_tile(tile, 613, 0.02) + 0.01 * cloud)
    a = a * (1 - 0.3 * (1 - step(0.0, 0.8, d)))                      # (the joint a hairline darker)
    marks, _, _ = gs.story("tile_checker", scuffs=0.02, polish=0.03, spots=0.01)
    smooth = 0.58 + 0.02 * np.clip(cloud, -2, 2) / 2 + marks - 0.2 * (1 - h)
    save("tile_checker", a, h + 0.05 * mottle, smooth, ao=np.where(d > 0.6, 1.0, 0.85), strength=1.2)


def wallpaper_damask():
    """Damask wallpaper (a texture of 1.2 m, two repeats of 60 cm across and up, half-dropped): a medallion of scrolls
    and leaves printed a shade darker in a slightly glossier ink, on a faintly striped ground; an emboss in the paper."""
    s = 2
    img = Image.new("L", (N * s, N * s), 0)
    d = ImageDraw.Draw(img)
    cols = 2
    lw = max(1, int(0.004 * N * s))
    for i in range(cols):
        for j in range(cols):
            cx, cy = (i + 0.5) / cols * N, (j + 0.25 + 0.5 * (i % 2)) / cols * N
            for ox in (-N, 0, N):
                for oy in (-N, 0, N):
                    x, y, q = (cx + ox) * s, (cy + oy) * s, 0.17 * N * s
                    d.ellipse((x - q * 0.55, y - q, x + q * 0.55, y + q), outline=255, width=lw * 2)       # the medallion's frame
                    d.ellipse((x - q * 0.2, y - q * 0.38, x + q * 0.2, y + q * 0.38), fill=255)           # its heart
                    for k in range(8):                                                                    # leaves round it
                        a = k * np.pi / 4
                        ex, ey = x + np.cos(a) * q * 0.38, y + np.sin(a) * q * 0.62
                        d.ellipse((ex - q * 0.09, ey - q * 0.16, ex + q * 0.09, ey + q * 0.16), fill=255)
                    for sy in (-1, 1):                                                                    # finials above and below
                        d.polygon([(x, y + sy * q * 1.45), (x + q * 0.16, y + sy * q * 1.12), (x, y + sy * q * 1.02), (x - q * 0.16, y + sy * q * 1.12)], fill=255)
                    for sx in (-1, 1):                                                                    # scrolls at the sides
                        d.arc((x + sx * q * 0.55 - q * 0.3, y - q * 0.3, x + sx * q * 0.55 + q * 0.3, y + q * 0.3),
                              start=90 if sx < 0 else 270, end=270 if sx < 0 else 450, fill=255, width=lw * 2)
    m = np.asarray(img.resize((N, N), Image.LANCZOS), dtype=np.float64) / 255.0
    stripe = 0.012 * np.sign(np.sin(2 * np.pi * X * 24))                 # (the ground's faint satin stripe, 2.5 cm)
    fibre = paper(621)
    a = BASE - 0.12 * m + stripe + 0.01 * fibre
    save("wallpaper_damask", a, fibre + 1.4 * m, 0.2 + 0.14 * m + 0.6 * stripe, strength=0.15)


def wall_panel():
    """Steel wall panels, satin powder-coated (a texture of two panels across, one joint up: laid at 1 m in a paint booth,
    at 2 m in a data hall): a V-joint between panels, each panel's face never quite flat (oil-canning), a hand's polish
    and dried drops in its sheen."""
    u = X * 2.0
    du = np.minimum(u - np.floor(u), 1 - (u - np.floor(u))) * 512.0      # (pixels of a 1024 texture to the vertical joint)
    dv = np.minimum(Y, 1 - Y) * 1024.0
    d = np.minimum(du, dv)
    panel = (np.floor(u) % 2).astype(np.int64)
    h = face(d, 1.2, 4.0)
    dish = band(631, 2, 6, fall=1.0)
    a = BASE + per_tile(panel, 632, 0.006) - 0.4 * (1 - step(0.0, 2.5, d))
    marks, _, _ = gs.story("wall_panel", polish=0.012, spots=0.012, scuffs=0.008)
    smooth = 0.72 + 0.01 * dish + marks - 0.3 * (1 - h)
    save("wall_panel", a, h + 0.08 * dish, smooth, ao=1 - 0.5 * (1 - step(0.0, 2.5, d)), strength=1.4)


def padding():
    """Gym wall padding (1.2 m: two panels 60 cm wide, one joint up): foam under a vinyl cover, each panel pillowed
    between its seams, a fine leather-like grain, the seams sunk; rubbed shinier where bodies hit it."""
    u = X * 2.0
    du = np.minimum(u - np.floor(u), 1 - (u - np.floor(u))) * 512.0
    dv = np.minimum(Y, 1 - Y) * 1024.0
    d = np.minimum(du, dv)
    pillow = np.sqrt(np.clip(d / 60.0, 0, 1))                           # (the foam rises over the first 7 cm from a seam)
    grain = band(641, 250, 600, fall=0.2)
    a = BASE + 0.012 * grain - 0.12 * (1 - step(0.0, 3.0, d))
    marks, _, _ = gs.story("padding", polish=0.022, scuffs=0.015)
    smooth = 0.42 + 0.03 * grain + marks - 0.2 * (1 - step(0.0, 3.0, d))
    save("padding", a, 30 * pillow + 0.3 * grain, smooth, ao=1 - 0.4 * (1 - step(0.0, 6.0, d)), strength=0.25)


def epoxy():
    """A workshop's resin floor (2 m): self-levelled, satin-gloss, a faint orange peel and the trowel's slow sweeps;
    tyre marks — long, broad, curving, darker and duller — and the scuffs of things dragged; dried spills dull in spots."""
    peel = band(651, 80, 260, fall=0.3)
    sweep = band(652, 2, 10, fall=1.1)
    r = np.random.default_rng(653)
    tyre = np.zeros((N, N))
    for _ in range(5):                                                   # (arcs across the tile, wrapped)
        cx, cy, rad = r.random() * N, r.random() * N, (0.6 + 1.2 * r.random()) * N
        w = (0.06 + 0.03 * r.random()) * N
        k = 0.3 + 0.7 * r.random()                                       # (one strength an arc: every wrapped copy the same)
        reach = int(np.ceil(rad / N)) + 1                                # (an arc wider than the tile: its copies two tiles off cross it too)
        for ox in range(-reach, reach + 1):
            for oy in range(-reach, reach + 1):
                dist = np.abs(np.hypot(X * N - cx - ox * N, Y * N - cy - oy * N) - rad)
                if dist.min() < 3 * w:
                    tyre = np.maximum(tyre, np.exp(-(dist / w) ** 2) * k)
    tyre = tyre * gs.unit(band(654, 2, 8))                              # (fading in and out along their run)
    marks, _, _ = gs.story("epoxy", scuffs=0.02, spots=0.015)
    a = BASE + 0.008 * sweep - 0.12 * tyre
    smooth = 0.74 + 0.012 * peel / 3 + marks - 0.12 * tyre
    save("epoxy", a, 0.6 * peel + 3 * sweep, smooth, strength=0.04)


def corrugated():
    """Galvanized corrugated sheet (1 m: 13 corrugations of 76 mm, 18 mm deep) — bare zinc: a metal, its spangle of
    crystals a few centimetres wide in its colour and sheen, white-rust spots duller."""
    wave = np.sin(2 * np.pi * 13 * X)
    cells = band(661, 15, 45, fall=0.2)
    spangle = ndimage.gaussian_filter(np.round(cells * 1.5) / 1.5, 1.0 * PX, mode="wrap")   # (flat facets with sharp edges: the zinc's crystals)
    marks, _, _ = gs.story("corrugated", spots=0.02, streaks=0.01, along=1.0)
    a = BASE + 0.03 * spangle
    smooth = 0.46 + 0.05 * spangle / 1.5 + marks
    # (height in 1024-texture pixels, about 1 mm each at 1 m: a sine 9 mm either side of the middle, 18 mm deep — its
    # steepest slope pi * 18 / 76, about 37 degrees)
    save("corrugated", a, 9.2 * wave, smooth, metal=1.0, strength=1.0)


def diamond_plate():
    """Steel tread plate (1 m: 32 x 32 lugs, 31 mm apart): raised lugs 25 x 6 mm in alternate directions, the plate
    satin, the lugs' tops worn shinier by feet, grime round their feet; a metal."""
    k = 32
    u, v = X * k, Y * k
    cu, cv = u - np.floor(u) - 0.5, v - np.floor(v) - 0.5
    turn = ((np.floor(u) + np.floor(v)) % 2) * 2 - 1                   # (+1 / -1: the lug's direction)
    ru, rv = (cu + turn * cv) / np.sqrt(2), (cv - turn * cu) / np.sqrt(2)
    e = (ru / 0.4) ** 2 + (rv / 0.1) ** 2
    lug = np.sqrt(np.clip(1 - e, 0, 1))
    foot = np.clip(1 - np.abs(e - 1.2) / 0.5, 0, 1) * (lug < 0.05)
    mill = band(671, 6, 40, fall=0.8)
    marks, _, _ = gs.story("diamond_plate", scuffs=0.02, spots=0.015)
    a = BASE + 0.01 * mill - 0.08 * foot + 0.04 * step(0.6, 1.0, lug)
    smooth = 0.48 + 0.02 * mill + 0.2 * step(0.6, 1.0, lug) - 0.1 * foot + marks
    save("diamond_plate", a, 4.0 * lug + 0.1 * mill, smooth, metal=1.0, ao=1 - 0.3 * foot, strength=1.2)


def grating():
    """Galvanized bar grating (1 m: load bars 3 mm thick 31 mm apart, cross bars every 100 mm): the bars a dull zinc,
    worn shinier on top, the gaps between them dark — the void under the floor (no cut-out: the floor is solid)."""
    k, kc = 32, 10
    du = np.abs(X * k - np.floor(X * k) - 0.5) * (1024.0 / k)          # (pixels from the middle between two bars)
    bar = step(13.5, 15.5, du)                                          # (a bar 3 mm: half on 1.5 px of a 1024 texture each side of the line)
    dv = np.abs(Y * kc - np.floor(Y * kc) - 0.5) * (1024.0 / kc)
    cross = step(48.5, 50.5, dv)
    solid = np.maximum(bar, cross)
    zinc = band(681, 20, 80, fall=0.3)
    a = np.where(solid > 0.5, BASE + 0.02 * zinc, BASE * 0.07)
    smooth = np.where(solid > 0.5, 0.42 + 0.03 * zinc, 0.1)
    metal = np.where(solid > 0.5, 1.0, 0.0)
    save("grating", a, 3.0 * solid, smooth, metal=metal, ao=np.where(solid > 0.5, 1.0, 0.25), strength=1.5)


def rubber_floor():
    """Recycled rubber gym flooring (1 m): black granules bound together with paler flecks of 1-4 mm, matt, the flecks'
    faces a little smoother; scuffs where weights are dropped and dragged."""
    fleck = blobs(691, 60, 220, 0.12, 0.2)
    grain = band(692, 200, 500, fall=0.1)
    marks, _, _ = gs.story("rubber_floor", scuffs=0.02, polish=0.015)
    a = BASE * (0.75 + 0.5 * fleck) + 0.02 * grain
    a *= BASE / a.mean()
    smooth = 0.2 + 0.08 * fleck + 0.02 * grain + marks
    save("rubber_floor", a, grain + 0.6 * fleck, smooth, strength=0.35)


FINISHES = [tile_square, tile_subway, tile_mosaic, tile_floor, terrazzo, wall_guard, vinyl, carpet_tile, acoustic, metal_ceiling,
            wallpaper_stripe, wallpaper_diamond, wallpaper_floral, block_painted, plaster_ceiling,
            tile_small, tile_checker, wallpaper_damask, wall_panel, padding, epoxy, corrugated, diamond_plate, grating, rubber_floor]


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
