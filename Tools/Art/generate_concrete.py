"""The bunker's shell (BunkerBuilder): poured concrete, the old facility's oil paint and the floor slab, in the colours they are.

The CC0 scans of Art/External/Textures were taken of other walls: a rust-brown concrete, a salmon paint, a floor as dark as
coal (3 % of the light). Multiplied by a tint they stayed brown, brown and black (measured 2026-12-28: "grey-green oil
paint" came out 15/10/6 %). Here each keeps its marks, cracks and relief and is moved to the colour it is meant to have:

    python Tools/Art/generate_concrete.py [out folder]    -> Art/Textures/Surfaces/{concrete_poured,oil_paint,concrete_slab}

albedo.jpg (sRGB), normal.jpg (the scan's own), mask.png (R metal, G occlusion, A smoothness). Colours are linear shares of
the light sent back: dry old concrete 25-35 %, a trodden floor 18-22 %, a mid grey-green gloss paint about 25 %.
"""
import os
import shutil
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "..", "Assets", "_Game", "Art")
SCANS = os.path.join(ART, "External", "Textures")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ART, "Textures", "Surfaces")

POURED = (0.31, 0.30, 0.275)
SLAB = (0.205, 0.20, 0.19)
PAINT = (0.21, 0.265, 0.215)
BARE = (0.33, 0.315, 0.28)      # the plaster where the paint came off


def linear(a):
    return np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)


def srgb(a):
    a = np.clip(a, 0, 1)
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - 0.055)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def read(scan):
    folder = os.path.join(SCANS, scan)
    rgb = linear(np.asarray(Image.open(os.path.join(folder, "albedo.jpg")).convert("RGB"), float) / 255)
    mask = np.asarray(Image.open(os.path.join(folder, "mask.png")).convert("RGBA"), float) / 255
    return folder, rgb, mask


def write(name, folder, rgb, ao, gloss):
    to = os.path.join(OUT, name)
    os.makedirs(to, exist_ok=True)
    Image.fromarray((srgb(rgb) * 255 + 0.5).astype(np.uint8)).save(os.path.join(to, "albedo.jpg"), quality=92, subsampling=0)
    shutil.copyfile(os.path.join(folder, "normal.jpg"), os.path.join(to, "normal.jpg"))
    mask = np.stack([ao * 0, ao, ao * 0, np.clip(gloss, 0, 1)], -1)
    Image.fromarray((mask * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(to, "mask.png"), optimize=True)
    print(f"{name}: sends back {rgb.mean((0, 1)).round(3)}, darkest 2 % {np.percentile(rgb.mean(-1), 2):.3f}, smooth {gloss.mean():.2f}")


def moved(rgb, to, contrast, hue):
    """A scan's marks round another colour: its light and dark as shares of the mean (contrast), its own tints kept in part (hue)."""
    light = rgb @ np.array([0.2126, 0.7152, 0.0722])
    tint = rgb / np.maximum(light[..., None], 1e-3)
    tint = tint / tint.mean((0, 1))
    out = np.maximum(light / light.mean(), 0.05)[..., None] ** contrast * (1 + hue * (tint - 1))
    return np.maximum(out, 0) * (np.array(to) / out.mean((0, 1)))


def poured():
    folder, rgb, mask = read("concrete_wall_006")
    write("concrete_poured", folder, moved(rgb, POURED, 0.75, 0.45), mask[..., 1], 0.24 + 2.0 * (mask[..., 3] - mask[..., 3].mean()))


def slab():
    folder, rgb, mask = read("hangar_concrete_floor")
    # (trowelled and walked smooth: a dull sheen, a little uneven)
    light = rgb.mean(-1)
    worn = np.clip(light / light.mean() - 1, -0.5, 0.5)
    write("concrete_slab", folder, moved(rgb, SLAB, 0.9, 0.5), mask[..., 1], 0.40 - 0.12 * worn + 1.5 * (mask[..., 3] - mask[..., 3].mean()))


def paint():
    folder, rgb, mask = read("peeling_painted_wall")
    # the paint is what is red: red over green 2 there, about 1.1 on the bare plaster and in the cracks
    red = rgb[..., 0] / np.maximum(rgb[..., 1], 1e-3)
    on = smooth(1.35, 1.7, red)
    light = rgb @ np.array([0.2126, 0.7152, 0.0722])
    painted, bare = on > 0.95, on < 0.05
    level = np.where(on > 0.5, light / light[painted].mean(), light / light[bare].mean())
    colour = np.array(PAINT) * on[..., None] + np.array(BARE) * (1 - on[..., None])
    write("oil_paint", folder, colour * (np.clip(level, 0.15, 1.6) ** 0.9)[..., None], mask[..., 1], 0.52 * on + 0.18 * (1 - on) + 1.5 * (mask[..., 3] - mask[..., 3].mean()))


if __name__ == "__main__":
    poured()
    slab()
    paint()
