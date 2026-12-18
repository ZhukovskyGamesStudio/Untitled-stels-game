"""Each model's own sheen pattern, into the alpha of its baked mask (Art/Textures/Shapes/<name>_m.png, shapebake.py).

The shader's wear is one pattern laid over everything; what a model has been through follows its own shape, and that
needs the neighbourhood a pixel shader does not see: a hand's polish spreads a few centimetres from the edges it
brushes, grime creeps out of the crevices and the sheltered corners it gathers in, and between them the faces are
wiped unevenly - each model its own blotches. Read from the mask's own channels (R occlusion, G edges, B cavities),
spread in the model's second UV set, broken up by noise seeded with the model's name:

  A   0.5 nothing · above: handled, shinier (to 1) · below: grimy, duller and a little darker (to 0)

Stealth/Surface reads it with the material's _SheenVary. Run after every bake (shapebake writes RGB: no alpha reads as
1 - polished all over):  python Tools/Art/shape_story.py [name ...]     (-I not needed: reads only our own files)
"""
import glob
import os
import sys
import zlib

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Textures")
SHAPES = os.path.join(ROOT, "Shapes")
NEUTRAL = os.path.join(ROOT, "ShapeNeutral", "neutral_m.png")


def noise(rng, n, cycles):
    """Smooth noise 0..1 of about `cycles` blotches across the map."""
    small = rng.standard_normal((cycles * 2, cycles * 2))
    a = ndimage.zoom(small, n / (cycles * 2.0), order=3, mode="wrap")[:n, :n]
    a = (a - a.mean()) / (a.std() + 1e-9)
    return np.clip(0.5 + a / 4.0, 0.0, 1.0)


def story(path):
    name = os.path.basename(path)[:-len("_m.png")]
    with Image.open(path) as f:
        img = f.convert("RGBA")
    m = np.asarray(img, dtype=np.float32) / 255.0
    n = m.shape[0]
    assert m.shape[0] == m.shape[1], f"{name}: the mask is not square"
    px = n / 2048.0
    shut, edge, cavity = 1.0 - m[..., 0], np.clip((1.0 - m[..., 1]) * 1.7, 0, 1), 1.0 - m[..., 2]
    rng = np.random.default_rng(zlib.crc32(name.encode()))
    handled = np.clip(ndimage.gaussian_filter(edge, 9 * px) * 2.4, 0, 1)
    grime = np.clip(ndimage.gaussian_filter(cavity, 12 * px) * 1.3 + np.clip(ndimage.gaussian_filter(shut, 22 * px) - 0.15, 0, 1) * 0.35, 0, 1)
    wipe = noise(rng, n, 9) - 0.5 + 0.5 * (noise(rng, n, 31) - 0.5)
    s = 0.36 * handled * (0.35 + 0.65 * noise(rng, n, 14)) - 0.45 * grime * (0.45 + 0.55 * noise(rng, n, 20)) + 0.3 * wipe
    s -= np.median(s[m[..., 0] > 0.9]) if (m[..., 0] > 0.9).any() else 0.0   # (an open face on the whole is as its material says)
    # (16 steps a side of the middle, and smooth: the alpha would otherwise double the file)
    alpha = np.round(np.clip(0.5 + s, 0.0, 1.0) * 32.0) / 32.0
    out = np.dstack([m[..., :3], np.clip(alpha, 8 / 255.0, 1.0)])   # (never 0: a loader may drop the colour under it)
    Image.fromarray((out * 255 + 0.5).astype(np.uint8), "RGBA").save(path + ".tmp", format="PNG", optimize=False, compress_level=9)
    os.replace(path + ".tmp", path)                        # (a run cut short leaves no half-written mask)
    return name, float(out[..., 3].mean()), float(out[..., 3].std())


if __name__ == "__main__":
    only = set(sys.argv[1:])
    for path in sorted(glob.glob(os.path.join(SHAPES, "*_m.png"))):
        if only and os.path.basename(path)[:-len("_m.png")] not in only:
            continue
        print("%-28s mean %.3f sd %.3f" % story(path), flush=True)
    if True:
        img = Image.open(NEUTRAL).convert("RGBA")
        a = np.asarray(img).copy()
        a[..., 3] = 128
        Image.fromarray(a, "RGBA").save(NEUTRAL)
        print("neutral_m: alpha 0.5")
