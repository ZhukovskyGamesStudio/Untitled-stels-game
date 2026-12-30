"""The surfaces things are made of: tileable PBR textures of paint, plastic, laminate, cloth, leather, steel, wood…

Run:  python -I Tools/Art/fetch_surfaces.py              (once: the scans, CC0, into Tools/Art/cache/surfaces)
      python Tools/Art/generate_surfaces.py [names]      (writes Assets/_Game/Art/Textures/Surfaces/<name>/ and wear.png)
      python Tools/Art/generate_surfaces.py sheet x.png  (a contact sheet)

Most are made from scans, the plain ones (gloss paint, melamine, rubber, leaves, stone) from scratch. Every surface is a
folder: albedo.jpg (neutral round BASE: the material's colour tints it), normal.jpg (OpenGL, +Y up) and mask.png (R metal,
G occlusion, A smoothness). wear.png is laid over all of them by the Stealth/Surface shader, which also rubs the edges and
puts dirt into the corners; the variation of a surface's sheen is its own, story() (since 2026-12-13 the shader lays no
gloss pattern unless _ShaderSheenOn is set). None of it is rust. How many metres one tile
covers is in AssetBuilder.Surfaces (the models' UVs are metres).
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

N = int(os.environ.get("SURFACE_SIZE", "1024"))         # (2048 only for the scanned surfaces: the drawn ones take their relief from pixel steps)
BASE = 0.86
SCANS = os.environ.get("SURFACE_SCANS") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "cache", "surfaces")
OUT = os.environ.get("SURFACE_OUT") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Textures", "Surfaces")   # (SURFACE_OUT: somewhere else, to measure a change before it is the game's)
Y, X = np.mgrid[0:N, 0:N] / N
FX = np.fft.fftfreq(N) * N
FXX, FYY = np.meshgrid(FX, FX)


def unit(a):
    return (a - a.min()) / (a.max() - a.min() + 1e-9)


def band(seed, lo, hi, sx=1.0, sy=1.0, fall=1.0):
    """Tileable noise (zero mean, unit deviation) of the frequencies lo..hi cycles a tile; sx/sy < 1 stretch it along x/y."""
    f = np.sqrt((FXX / sx) ** 2 + (FYY / sy) ** 2)
    keep = np.exp(-(f / hi) ** 4) * (1 - np.exp(-(f / lo) ** 4)) / np.maximum(f, 1.0) ** fall
    spec = np.fft.fft2(np.random.default_rng(seed).standard_normal((N, N))) * keep
    a = np.real(np.fft.ifft2(spec))
    return (a - a.mean()) / (a.std() + 1e-9)


def step(lo, hi, a):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def scratches(seed, count, length, width=1.2, spread=3.14159, angle=0.0):
    """Thin straight scuffs (0..1), wrapped round the tile."""
    r = np.random.default_rng(seed)
    s = 2
    img = Image.new("L", (N * s, N * s), 0)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x, y = r.random(2) * N
        a = angle + (r.random() - 0.5) * spread
        n = length * N * (0.3 + 0.7 * r.random())
        x2, y2 = x + np.cos(a) * n, y + np.sin(a) * n
        bend = (r.random(2) - 0.5) * n * 0.12
        v = int(90 + 165 * r.random())
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                p = [((x + ox) * s, (y + oy) * s), (((x + x2) / 2 + bend[0] + ox) * s, ((y + y2) / 2 + bend[1] + oy) * s),
                     ((x2 + ox) * s, (y2 + oy) * s)]
                d.line(p, fill=v, width=max(1, int(width * s)))
    return np.asarray(img.resize((N, N), Image.LANCZOS), dtype=np.float64) / 255.0


def blobs(seed, lo, hi, amount, soft=0.06, sx=1.0, sy=1.0, fall=1.0):
    """Patches covering about `amount` of the tile (0..1, soft edges)."""
    a = band(seed, lo, hi, sx, sy, fall)
    cut = np.quantile(a, 1 - amount)
    return step(cut - soft, cut + soft, a)


def save(name, albedo, height, smooth, metal=0.0, ao=None, strength=1.0):
    folder = os.path.join(OUT, name)
    os.makedirs(folder, exist_ok=True)
    albedo = np.asarray(albedo, dtype=np.float64)
    if albedo.ndim == 2:
        albedo = np.stack([albedo] * 3, -1)
    Image.fromarray((np.clip(albedo, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, "albedo.jpg"), quality=90)
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * strength
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * strength
    n = np.stack([-dx, dy, np.ones_like(dx)], -1)      # row 0 is the top: +Y is towards smaller rows
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    Image.fromarray(((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, "normal.jpg"), quality=92, subsampling=0)
    full = np.ones((N, N))
    ao = full if ao is None else ao
    mask = np.stack([full * metal, ao, full * 0, full * smooth], -1)
    Image.fromarray((np.clip(mask, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(folder, "mask.png"), optimize=True)
    print(f"wrote {name}: albedo {albedo.mean():.3f} smooth {np.mean(mask[..., 3]):.2f} metal {np.mean(mask[..., 0]):.2f}")


def tone(base, warm=0.0):
    """A near-grey colour from a grey field: warm > 0 a little yellow."""
    return np.stack([base * (1 + warm * 0.5), base, base * (1 - warm)], -1)


SMUDGE = dict(lo=2, hi=14, fall=1.2)


def story(name, streaks=0.0, along=0.0, polish=0.0, spots=0.0, scuffs=0.0, dents=0.0, brushed=0.0):
    """What one kind of surface has been through, as its own pattern (the shader's wear is one pattern for everything): a
    zero-mean field for the sheen and a slope field (x, y, tangent of the tilt) for the relief, both tiling.
    streaks: wiping, mopping or brushing marks along `along` (0: x, 1: y) - the sheen's deviation they add;
    polish: patches a hand's breadth wide worn shinier; spots: small dull marks (dried drops, scale);
    scuffs: short dull scratches where things are pushed; dents: slow buckling of a sheet (degrees of tilt);
    brushed: a brushed metal's fine lines in the relief (degrees). Nothing under 4 cycles a tile: it would be seen to repeat."""
    import zlib
    seed = zlib.crc32(name.encode()) % 90000
    sheen = np.zeros((N, N))
    if streaks > 0:
        sx, sy = (0.12, 1.0) if along < 0.5 else (1.0, 0.12)   # (band(): s < 1 stretches it along that axis)
        st = band(seed + 1, 6, 90, sx=sx, sy=sy, fall=0.6)
        f = np.fft.fft2(st)                                    # (no stroke runs the whole tile: it would line up tile to tile)
        f[np.abs(FXX if along < 0.5 else FYY) < 4] = 0
        st = np.real(np.fft.ifft2(f)) * (0.6 + 0.4 * unit(band(seed + 2, 5, 12)))
        sheen += streaks * st / (st.std() + 1e-9)
    if polish > 0:
        sheen += polish * 2.2 * (blobs(seed + 3, 5, 14, 0.3, 0.25) - 0.3)
    if spots > 0:
        sp = blobs(seed + 4, 40, 160, 0.05, 0.03) * unit(band(seed + 5, 4, 10))
        sheen -= spots * 8.0 * (sp - sp.mean())
    if scuffs > 0:
        sc = scratches(seed + 6, 70, 0.06, 2.2)
        sheen -= scuffs * 6.0 * (sc - sc.mean())
    slope_x, slope_y = np.zeros((N, N)), np.zeros((N, N))
    def tilt(h, degrees):
        gx, gy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5
        k = np.tan(np.radians(degrees)) / (np.sqrt((gx ** 2 + gy ** 2).mean()) + 1e-9)
        return gx * k, gy * k
    if dents > 0:
        gx, gy = tilt(band(seed + 7, 5, 10, fall=1.0), dents)
        slope_x, slope_y = slope_x + gx, slope_y + gy
    if brushed > 0:
        sx, sy = (0.03, 1.0) if along < 0.5 else (1.0, 0.03)
        gx, gy = tilt(band(seed + 8, 120, 500, sx=sx, sy=sy, fall=0.2), brushed)
        slope_x, slope_y = slope_x + gx, slope_y + gy
    return sheen - sheen.mean(), slope_x, slope_y


# ------------------------------------------------------------------------------------------------- clean surfaces

def gloss():
    """Enamel and lacquer: a mirror-smooth coat with a slow wave in it, fingermarks only in its shine."""
    wave = band(11, 3, 30, fall=1.0)
    # (the orange peel 2.5-7 mm, as sprayed enamel has it: the 3-33 cm wave alone, at the same tilt, read as hammered
    # sheet on a vending machine's side under a grazing lamp - 2026-12-14; the wave stays only in the albedo and gloss)
    peel = band(14, 150, 400, fall=0.5)
    # (the marks sparse and the drops faint: 14 % of every glossy thing under 2-12 cm blotches, at every height, mirrored a
    # bright floor as rust or burn patches down a vending machine's side and grime on a hand dryer - the critic, 2026-12-14;
    # where hands really touch, the shader's own smudges and the model's shape story put them)
    marks = blobs(12, 8, 40, 0.04, 0.5)
    hair = scratches(13, 60, 0.07, 0.6)
    a = BASE + 0.006 * wave + 0.02 * hair
    sheen, _, _ = story("gloss", streaks=0.006, spots=0.003)   # (a cloth's passes and dried drops: a glossy coat shows both)
    save("gloss", a, peel, 0.92 - 0.03 * marks - 0.12 * hair + 0.006 * wave + sheen, strength=0.0075)   # (gloss enamel: 70–85 gloss units and over; 0.035 until 2026-12-13 — optically flat: the orange peel of sprayed enamel, mean tilt ~1°, gives the fridge a living highlight; asset-audit-2)


def laminate():
    """Melamine board: a soft pebble, pale flecks, wiping marks, hairline scratches from things pushed over it. The wiping
    marks are round, not stretched one way: a tile stretched sideways laid horizontal stripes on every door under a
    ceiling lamp's grazing light (and a door is as often turned as not)."""
    # (the pebble 2-5 mm, not 4-16: at that size a grazing ceiling lamp showed every door as stucco — the critic,
    # 2026-12-14; real melamine's texture is under a millimetre and reads near smooth from a step away)
    pebble = band(31, 150, 380, fall=0.4)
    fleck = blobs(32, 60, 200, 0.06, 0.4)
    wipe = band(33, 2, 24, fall=1.0)
    hair = scratches(34, 46, 0.2, 0.6)
    a = BASE + 0.01 * pebble - 0.06 * fleck + 0.004 * wipe + 0.03 * hair
    sheen, _, _ = story("laminate", polish=0.01, spots=0.006, scuffs=0.006)   # (round marks only: see above)
    save("laminate", a, pebble - 0.6 * hair, 0.7 + 0.008 * wipe - 0.1 * hair + sheen, strength=0.045)     # (a worktop's standard matt to satin: at 0.5 a black top was velvet)


def rubber():
    """Rubber: matt, faintly mottled, dusty in the low spots."""
    speck = band(81, 60, 300, fall=0.2)
    cloud = band(82, 3, 24, fall=1.0)
    a = BASE + 0.02 * speck + 0.012 * cloud
    sheen, _, _ = story("rubber", scuffs=0.02, polish=0.02)   # (scuffed dull where it is knocked, rubbed shiny where it is held)
    save("rubber", a, speck, 0.2 + 0.03 * cloud + sheen, strength=0.22)


def leaf():
    """Leaves: long veins, a waxy mottle."""
    mottle = band(151, 8, 60, fall=0.8)
    vein = band(152, 10, 160, sx=0.15, fall=0.6)
    a = BASE + 0.035 * vein + 0.04 * mottle
    a *= BASE / a.mean()
    save("leaf", tone(a, 0.05), vein + 0.5 * mottle, 0.42 + 0.06 * mottle, strength=0.35)


def stone():
    """Terrazzo-like pots and bases: a matt mineral body with fine grit."""
    grit = band(161, 40, 300, fall=0.2)
    cloud = band(162, 2, 20, fall=1.0)
    a = BASE + 0.035 * grit + 0.02 * cloud
    sheen, _, _ = story("stone", spots=0.012)   # (water dries in spots on a pot's rim and base)
    save("stone", a, grit, 0.22 + 0.02 * cloud + sheen, strength=0.35)


def wallpaint():
    """Painted plaster, a tile of 1.25 m (2.5 m in the houses whose looks still say so): what a short-pile roller leaves -
    a stipple of 2-5 mm, shallow (about 3 degrees of mean tilt), its passes barely there."""
    # (until 2026-12-30: drawn for 2.5 m, its orange peel 8-23 mm across and 5.7 degrees steep - from half a metre, and
    # along a wall under a lamp, every wall was a soft lumpy skin. And the plasterer's slow unevenness is not drawn in the
    # colour: clouds a hand wide and more read as smoke-stained paper from across a room; the material's own are enough.)
    roll = band(171, 330, 760, sx=0.85, fall=0.2)
    knots = np.clip(band(175, 200, 420, sx=0.85, fall=0.2) - 0.9, 0, 3)     # where the pile lifted: a drop higher here and there
    lap = band(172, 10, 70, sx=2.2, sy=0.35, fall=0.8)                       # the roller's passes, up and down
    h = roll + 0.9 * knots + 0.05 * lap
    a = BASE + 0.004 * roll + 0.0015 * lap
    a *= BASE / a.mean()
    # (how smooth: a low-sheen wall paint, 0.55 - at 0.3 it was a flat ceiling paint; the builder makes a ceiling's of it)
    smooth = 0.56 + 0.005 * lap - 0.02 * np.clip(roll, 0, 3) + 0.006 * band(174, 8, 14, sx=0.2, sy=3)
    save("wallpaint", a, h, smooth, strength=0.11 if N >= 2048 else 0.22)


def voronoi(seed, count, stretch=0.0):
    """A tileable mosaic of `count` cells: each pixel's cell number and how far it is from the cell's edge (in tiles)."""
    from scipy.spatial import cKDTree
    r = np.random.default_rng(seed)
    p = r.random((count, 2))
    around = np.concatenate([p + (i, j) for i in (-1, 0, 1) for j in (-1, 0, 1)])
    ids = np.tile(np.arange(count), 9)
    near = np.all((around > -0.2) & (around < 1.2), axis=1)
    around, ids = around[near], ids[near]
    d, k = cKDTree(around).query(np.stack([X.ravel(), Y.ravel()], -1), k=2, workers=-1)
    # (to the line half way between the two nearest: the straight side of a broken stone)
    gap = np.linalg.norm(around[k[:, 0]] - around[k[:, 1]], axis=1)
    edge = (d[:, 1] ** 2 - d[:, 0] ** 2) / np.maximum(2 * gap, 1e-9)
    return ids[k[:, 0]].reshape(N, N), edge.reshape(N, N)


def zinc():
    """Hot-dip galvanized sheet (0.6 m): ducts, trays, buckets. The zinc freezes into flat crystals of 5-20 mm - the
    spangle -, each a shade and a gloss of its own by the way it lies, not raised; no brushing, no grain."""
    a = np.full((N, N), BASE)
    smooth = np.full((N, N), 0.45)
    for seed, count, share in ((601, 1500, 0.65), (602, 5200, 0.35)):
        cell, edge = voronoi(seed, count)
        r = np.random.default_rng(seed + 10)
        tone_, dull = r.standard_normal(count), r.standard_normal(count)
        # (the crystals' feathering: fine lines one way in each)
        way = r.random(count) * np.pi
        c, s_ = np.cos(way)[cell], np.sin(way)[cell]
        feather = np.sin((X * c + Y * s_) * 2 * np.pi * 240 + r.random(count)[cell] * 6.28)
        soft = step(0.0, 0.0012, edge)
        a += share * soft * (0.018 * np.clip(tone_[cell], -2, 2) + 0.004 * feather)
        smooth += share * soft * (0.022 * np.clip(dull[cell], -2, 2))
    a += 0.008 * band(603, 2, 12, fall=1.0)
    a *= BASE / a.mean()
    save("zinc", a, 0.4 * band(604, 60, 400, fall=0.8), smooth, metal=1.0, strength=0.03)


# ------------------------------------------------------------------------------------------------- scanned surfaces

def grey(path):
    return np.asarray(Image.open(path).convert("L").resize((N, N), Image.LANCZOS), dtype=np.float64) / 255


def even(a, keep=0.45, size=0.12):
    """A scan's lightness without its large shadows (keep: how much of them stays), around 0."""
    low = ndimage.gaussian_filter(a, N * size, mode="wrap")
    return (a - low) + keep * (low - low.mean())


def scanned(name, set_name, contrast=1.0, smooth=None, sheen=1.0, metal=0.0, relief=1.0, turn=False, colour=0.0, gain=None, meso=0.004, cavity=0.0, **marks):
    """A surface from a scan (Tools/Art/fetch_surfaces.py): its lightness made neutral round BASE, its relief, its sheen as
    scanned (smooth: the mean it is moved to, sheen: how much of its unevenness). meso: what a scan made to tile has lost -
    unevenness of a few centimetres to a hand's breadth (5-40 cycles a tile), the same shape in the sheen (its deviation)
    and in the relief (about a degree of tilt at 0.03): a sheet is never one gloss and never dead flat — but nearly.
    (0.03 until 2026-12-22: measured at that size, 4-40 cycles a tile, fifteen CC0 scans of clean plastic, porcelain and
    powder coat tilt 0.02-0.14 degrees and vary 0.002-0.03 in gloss; ours tilted 1.0-1.1 and varied 0.03-0.05 — a
    ceiling lamp's reflection in a locker's wall or a worktop broke into blobs, as hammered sheet. Now about 0.13.) What is wider
    than that is the shader's (relief.png, wear.png at their own scales): in the tile it would repeat.
    cavity: how much duller its own pores and creases are than its faces (the roughness starts from the relief);
    marks: its story(): streaks, polish, spots, scuffs, dents, brushed."""
    d = os.path.join(SCANS, set_name)
    img = Image.open(os.path.join(d, "color.jpg")).convert("RGB").resize((N, N), Image.LANCZOS)
    nor = Image.open(os.path.join(d, "normal.jpg")).convert("RGB").resize((N, N), Image.LANCZOS)
    ao = np.ones((N, N))
    if os.path.exists(os.path.join(d, "arm.jpg")):
        arm = Image.open(os.path.join(d, "arm.jpg")).convert("RGB").resize((N, N), Image.LANCZOS).split()
        ao, rough = np.asarray(arm[0], float) / 255, np.asarray(arm[1], float) / 255
    else:
        rough = grey(os.path.join(d, "rough.jpg"))
        if os.path.exists(os.path.join(d, "ao.jpg")):
            ao = grey(os.path.join(d, "ao.jpg"))
    n = np.asarray(nor, float) / 127.5 - 1
    rgb = np.asarray(img, float) / 255
    if turn:                                              # a quarter turn clockwise: the grain along x
        rgb, rough, ao, n = np.rot90(rgb, -1), np.rot90(rough, -1), np.rot90(ao, -1), np.rot90(n, -1)
        n = np.stack([n[..., 1], -n[..., 0], n[..., 2]], -1)
    lum = rgb @ np.array([0.299, 0.587, 0.114])
    k = contrast / max(lum.mean(), 0.05) if gain is None else gain
    a = BASE * (1 + k * even(lum))
    hue = rgb / np.maximum(lum[..., None], 0.03)
    hue = hue / hue.mean((0, 1))
    albedo = a[..., None] * (1 + colour * (hue - 1))
    albedo *= BASE / albedo.mean()
    s = 1 - rough
    s = (s.mean() if smooth is None else smooth) + sheen * (s - s.mean())
    if cavity > 0:
        s = s - cavity * ((1 - ao) - (1 - ao).mean())
    wear_x = wear_y = 0.0
    if marks:
        worn, wear_x, wear_y = story(name, **marks)
        s = s + worn
    if meso > 0:
        import zlib
        m = band(zlib.crc32(name.encode()) % 100000, 5, 40, fall=1.0)
        s = s + meso * m
        gx, gy = (np.roll(m, -1, 1) - np.roll(m, 1, 1)) * 0.5, (np.roll(m, -1, 0) - np.roll(m, 1, 0)) * 0.5
        k = np.tan(np.radians(1.0)) * (meso / 0.03) / (np.sqrt((gx ** 2 + gy ** 2).mean()) + 1e-9)
        bend = (gx * k, gy * k)
    folder = os.path.join(OUT, name)
    os.makedirs(folder, exist_ok=True)
    Image.fromarray((np.clip(albedo, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, "albedo.jpg"), quality=91)
    n = np.stack([n[..., 0] * relief, n[..., 1] * relief, np.maximum(n[..., 2], 0.05)], -1)
    if meso > 0:                                          # (after the scan's own relief is scaled; row 0 is the top, as in save())
        n = np.stack([n[..., 0] - bend[0], n[..., 1] + bend[1], n[..., 2]], -1)
    if marks:
        n = np.stack([n[..., 0] - wear_x, n[..., 1] + wear_y, n[..., 2]], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    Image.fromarray(((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, "normal.jpg"), quality=93, subsampling=0)
    full = np.ones((N, N))
    s = np.clip(s, 0, 1)
    mask = np.stack([full * metal, ao, full * 0, s], -1)
    Image.fromarray((np.clip(mask, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(folder, "mask.png"), optimize=True)
    print(f"wrote {name} ({set_name}): albedo {albedo.mean():.3f} sd {albedo.std():.3f} smooth {s.mean():.2f} sd {s.std():.3f}")


def powdercoat():
    """Powder-coated sheet steel."""
    # (how smooth: the finish as sold, PhysicalMaterials.Sheen in the game's code — matt to semi-gloss powder coat is
    # 0.73–0.90; its unevenness less than scanned: times the builder's factor a wide one sparkled like chrome)
    scanned("powdercoat", "Metal027", contrast=0.45, smooth=0.80, sheen=0.8, relief=0.6, polish=0.008, spots=0.006, scuffs=0.008, dents=0.1)   # (reliefs of the 2K scans: at the 1K numbers their normals were 2-3x too steep and widened every highlight)


def steel():
    """Brushed, handled steel."""
    scanned("steel", "Metal009", contrast=1.0, smooth=0.58, sheen=0.5, metal=1.0, relief=1.0, streaks=0.01, brushed=0.6, polish=0.006, spots=0.006, dents=0.1)   # (metal 0.8 until 2026-12-12: a metal is a metal or it is not)


def anodised():
    """Anodised aluminium extrusion (2026-12-14): the steel scan's fine brushing, without its dents, spots and handled
    polish — on a frame 3 cm wide those bent the reflection into crumpled foil. An extrusion is straight and even."""
    scanned("anodised", "Metal009", contrast=0.5, smooth=0.62, sheen=0.35, metal=1.0, relief=0.35, brushed=0.4, polish=0.006, spots=0.004, meso=0.003)


def plastic():
    """Moulded plastic, used."""
    scanned("plastic", "Plastic013A", contrast=2.2, smooth=0.45, sheen=1.2, relief=0.4, polish=0.01, scuffs=0.01, dents=0.04)


def plastic_rough():
    """Plastic that has stood for years."""
    scanned("plastic_rough", "Plastic018B", contrast=1.2, smooth=0.4, sheen=0.5, relief=0.5, polish=0.012, scuffs=0.01)


def leather():
    """Leatherette."""
    scanned("leather", "Leather026", gain=2.0, smooth=0.42, sheen=1.6, relief=1.0, cavity=0.35, polish=0.02)


def ceramic():
    """Glazed ware."""
    scanned("ceramic", "Porcelain001", contrast=1.5, smooth=0.87, sheen=1.0, relief=1.5, spots=0.008, streaks=0.006, dents=0.03)


def cardboard():
    """Kraft board."""
    scanned("cardboard", "Cardboard004", contrast=1.3, smooth=0.2, relief=1.6, colour=0.8, cavity=0.15, scuffs=0.015, meso=0.03)   # (colour: its torn patches keep their grey fibre under the kraft's tint, 2026-12-14)


def paper():
    """Paper."""
    scanned("paper", "Paper001", contrast=2.0, smooth=0.22, relief=0.35)   # (the scan is a rough, fibrous sheet, and a tile shows it four times its size: at 1.2 its grain tilted 10 degrees and every sheet and printed pack was speckled under a low lamp, 2026-12-22)


def felt():
    """Felt and baize."""
    scanned("felt", "Fabric034", contrast=1.2, smooth=0.1, relief=0.6, meso=0.03)


def wood():
    """Walnut veneer under a satin lacquer."""
    scanned("wood", "american_walnut_veneer", contrast=1.6, smooth=0.70, sheen=0.6, relief=1.6, colour=0.8, cavity=0.3, streaks=0.01, along=1.0, polish=0.008, scuffs=0.008)   # (lacquered: the film evens the pores' sheen)


def oak():
    """Oak veneer."""
    scanned("oak", "oak_veneer_01", contrast=1.2, smooth=0.70, sheen=0.3, relief=1.5, turn=True, colour=0.8, cavity=0.3, streaks=0.01, polish=0.008, scuffs=0.008)


def timber():
    """Plain sawn wood."""
    scanned("timber", "plywood", contrast=0.75, smooth=0.22, relief=1.6, colour=0.8, cavity=0.2, scuffs=0.02, meso=0.03)


def fabric():
    """Woven upholstery."""
    scanned("fabric", "rough_linen", contrast=1.6, smooth=0.12, relief=1.5, meso=0.03)


def wool():
    """Wool upholstery (its relief; its plaid evened out — and its colours: the scan is a glen check with pink and yellow
    stripes, the only scan with much hue of its own besides the woods and cardboard; measured 2026-12-14)."""
    scanned("wool", "wool_boucle", gain=0.28, smooth=0.08, relief=1.4, meso=0.03)


def cloth():
    """Thin cloth: clothes, curtains, drapes."""
    scanned("cloth", "cotton_jersey", contrast=2.0, smooth=0.12, relief=1.6, meso=0.03)


def wear():
    """What every surface is covered with, Stealth/Surface's wear map: R fingerprints and greasy smears, G scratches, B stains
    and spots, A runs down a wall."""
    def o(name):
        return grey(os.path.join(SCANS, name, "opacity.jpg"))
    r = np.clip(o("Fingerprints002") * 1.15 + o("SurfaceImperfections003") * 0.9 - 0.08, 0, 1)
    g = np.clip(o("Scratches003") * 3.2, 0, 1)
    spots = o("SurfaceImperfections013")
    blot = step(0.45, 1.15, even(1 - grey(os.path.join(SCANS, "Plastic018B", "rough.jpg")), keep=0.8) * 3 + 0.45)
    b = np.clip(0.75 * blot + 1.2 * spots, 0, 1)
    runs = np.asarray(Image.open(os.path.join(SCANS, "Leaking001", "opacity.jpg")).convert("L").resize((N, N), Image.LANCZOS), float) / 255
    ramp = step(0.0, 0.12, Y) * 1.0
    a = np.clip(runs * ramp + 0.25 * o("SurfaceImperfections003"), 0, 1)
    Image.fromarray((np.stack([r, g, b, a], -1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(OUT, "wear.png"), optimize=True)
    print(f"wrote wear: smudges {r.mean():.2f} scratches {g.mean():.2f} stains {b.mean():.2f} runs {a.mean():.2f}")


def relief():
    """What lies under every grain, Stealth/Surface's relief map (a tile of 1.6 m): RG the slopes (x, y, over 0.2) of slow
    waves and a few dents, B clouds."""
    n = 512
    wave = band(181, 1.6, 11, fall=1.1)
    dent = ndimage.gaussian_filter(blobs(182, 5, 12, 0.006, 0.3), 16, mode="wrap")
    h = wave - 0.12 * dent / (dent.std() + 1e-9)
    h = h[::2, ::2]
    dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5
    k = 0.035 / np.sqrt((dx ** 2 + dy ** 2).mean())                     # about 2 degrees, to strengthen or weaken per surface
    clouds = np.clip(0.5 + 0.17 * band(183, 1.0, 7, fall=1.2)[::2, ::2], 0, 1)
    img = np.stack([0.5 - dx * k / 0.4, 0.5 + dy * k / 0.4, clouds, np.ones((n, n))], -1)
    Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(OUT, "relief.png"), optimize=True)
    print(f"wrote relief: slope {np.sqrt(((dx * k) ** 2 + (dy * k) ** 2).mean()):.3f}")



def pane():
    """A shop window's glass as hands leave it (the snack machine's pane, mapped once over it: the material scales the UV):
    only the shine varies, as on real glass - fingerprints and palm prints where people lean to look and point (hand
    height, 1.0-1.5 m on a machine), a cloth's arcs from the last wipe, dust settled low. Alpha: smoothness."""
    yy, xx = np.mgrid[0:N, 0:N] / N                            # (row 0 the top of the pane, 1.70 m; the last row 0.47 m: machines.WIN is x0, x1, z0, z1)
    z = 1.702 - yy * 1.234
    reach = np.exp(-((z - 1.25) / 0.28) ** 2)                  # where faces and fingers come to the glass
    prints = blobs(61, 14, 40, 0.10, 0.5) * (0.25 + 0.75 * reach)   # (soft smears: crisp 1 cm dots sparkled as specks - 2026-12-14)
    rng = np.random.default_rng(62)
    palms = np.zeros((N, N))
    for _ in range(7):                                         # a few whole hands, flat on the glass at that height
        cx, cz = rng.uniform(0.1, 0.9), rng.normal(1.3, 0.12)
        cy = (1.702 - cz) / 1.234
        palms += np.exp(-(((xx - cx) / 0.05) ** 2 + ((yy - cy) / 0.07) ** 2) ** 1.5)
    palms = np.clip(palms, 0, 1) * blobs(63, 40, 140, 0.5, 0.3)
    wipe = np.abs(np.sin(np.hypot(xx - 0.5, yy - 1.4) * 38 + band(64, 2, 6) * 0.8))
    wipe = step(0.92, 1.0, wipe) * blobs(65, 2, 6, 0.5, 0.3)   # the cloth's arcs, broken where it lifted
    dust = np.clip((z - 0.68) / -0.21, 0, 1) * (0.5 + 0.5 * band(66, 20, 80))
    smooth = 0.97 - 0.14 * prints - 0.22 * palms - 0.06 * wipe - 0.12 * np.clip(dust, 0, 1)
    folder = os.path.join(OUT, "pane")
    os.makedirs(folder, exist_ok=True)
    full = np.ones((N, N))
    mask = np.stack([full * 0, full, full * 0, smooth], -1)
    Image.fromarray((np.clip(mask, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(folder, "mask.png"), optimize=True)
    print(f"wrote pane: smooth {smooth.mean():.3f} min {smooth.min():.2f} share below 0.9 {np.mean(smooth < 0.9):.3f}")


def film():
    """What lies on the glass of furniture that is used and wiped now and then (tileable, one tile about a metre): a thin
    uneven film of dust, the cloth's strokes through it, the soft smears of hands. Clean glass between them takes a little of
    the view behind and scatters nothing. Alpha: what the pane takes of the view; colour: of that, what it throws back."""
    dust = 0.55 + 0.45 * np.clip(0.5 + 0.35 * band(71, 1.5, 7), 0, 1)
    # the strokes: long along the wipe, thin across it, the wipe itself a slow curve (whole cycles over the tile: it repeats)
    bend = 0.05 * np.sin(2 * np.pi * X) + 0.03 * band(72, 1, 3)
    at = [((Y + bend) * N) % N, (X * N) % N]
    strokes = ndimage.map_coordinates(band(73, 3, 90, sx=0.06, sy=1.0, fall=0.6), at, order=1, mode="wrap")
    wiped = blobs(74, 1.5, 5, 0.6, 0.6)                        # where the cloth went
    dust *= 1 - 0.4 * wiped * step(-1.0, 2.2, strokes)
    smears = blobs(75, 5, 40, 0.12, 1.1, sx=0.7, fall=1.6) * blobs(76, 1.5, 4, 0.4, 0.8) * (0.55 + 0.45 * unit(band(77, 60, 160, sx=0.25)))   # (dragged a little, streaked by the skin)
    lies = 0.045 * dust + 0.022 * wiped * step(0.9, 2.8, strokes) + 0.035 * smears
    clean = 0.07
    alpha = clean + lies
    colour = (np.array([0.012, 0.018, 0.016]) * clean + np.array([0.50, 0.49, 0.46]) * lies[..., None]) / alpha[..., None]   # (linear)
    colour = np.where(colour <= 0.0031308, colour * 12.92, 1.055 * np.maximum(colour, 1e-6) ** (1 / 2.4) - 0.055)
    folder = os.path.join(OUT, "pane")
    os.makedirs(folder, exist_ok=True)
    img = np.concatenate([colour, alpha[..., None]], -1)
    Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(folder, "film.png"), optimize=True)
    print(f"wrote pane/film: dust {lies.mean():.3f} most {lies.max():.3f}, takes {alpha.mean():.3f}")


SURFACES = [powdercoat, gloss, anodised, plastic, plastic_rough, laminate, fabric, wool, cloth, felt, leather, rubber, steel, ceramic, cardboard, paper, wood, oak,
            timber, leaf, stone, wallpaint, zinc]


def flat():
    """The mask of a surface with no map of its own (the style kit's finishes on Stealth/Surface): not metal, unoccluded,
    smoothness 1 — the material's own numbers say the rest. Without it the shader reads white: all metal."""
    folder = os.path.join(OUT, "flat")
    os.makedirs(folder, exist_ok=True)
    Image.new("RGBA", (8, 8), (0, 255, 255, 255)).save(os.path.join(folder, "mask.png"), optimize=True)
    print("wrote flat/mask.png")


def sheet(path):
    """A contact sheet: every surface's albedo lit from the side (with its normal map) at half size."""
    n, t = len(SURFACES), 256
    cols = 7
    img = Image.new("RGB", (cols * t, ((n + cols - 1) // cols) * t))
    for i, f in enumerate(SURFACES):
        d = os.path.join(OUT, f.__name__)
        a = np.asarray(Image.open(os.path.join(d, "albedo.jpg")).resize((512, 512), Image.LANCZOS), float) / 255
        nm = np.asarray(Image.open(os.path.join(d, "normal.jpg")).resize((512, 512), Image.LANCZOS), float) / 127.5 - 1
        l = np.array([-0.55, 0.45, 0.7])
        s = np.clip((nm * l).sum(-1), 0, 1)[..., None] / 0.75
        p = Image.fromarray((np.clip(a * s, 0, 1) * 255).astype(np.uint8)).crop((0, 0, t, t))
        ImageDraw.Draw(p).text((4, 4), f.__name__, fill=(200, 30, 30))
        img.paste(p, ((i % cols) * t, (i // cols) * t))
    img.save(path)


if __name__ == "__main__":
    args = [a for a in sys.argv[1:]]
    if args and args[0] == "sheet":
        sheet(args[1])
    else:
        for f in SURFACES:
            if not args or f.__name__ in args:
                f()
        if not args or "wear" in args:
            wear()
        if not args or "relief" in args:
            relief()
        if not args or "flat" in args:
            flat()
        if not args or "pane" in args:              # (a mask only: not in SURFACES, which the contact sheet reads whole)
            pane()
        if not args or "film" in args:              # (the furniture's glass: in the pane's folder)
            film()
