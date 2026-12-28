"""The thrown net's texture: Art/Textures/Drone/net_rope_base.png (needs numpy and Pillow: ComfyUI's Python).

    python Tools/Art/generate_net_rope.py

Four bands across, tiled along (one repeat is one turn of the twist, 9 cm: NetShape.Twist): hemp twine, the green nylon a
few cords were mended with, the hem's tarred rope, lead. NetShape.Bands says which cord takes which.
"""
import os
import numpy as np
from PIL import Image

W, H = 256, 512
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Art", "Textures", "Drone", "net_rope_base.png")


def noise(rng, w, h, cells_x, cells_y):
    """Smooth noise that tiles both ways."""
    g = rng.random((cells_y, cells_x))
    y, x = np.meshgrid(np.arange(h) / h * cells_y, np.arange(w) / w * cells_x, indexing="ij")
    y0, x0 = y.astype(int), x.astype(int)
    fy, fx = y - y0, x - x0
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    at = lambda j, i: g[j % cells_y, i % cells_x]
    return (at(y0, x0) * (1 - fx) + at(y0, x0 + 1) * fx) * (1 - fy) + (at(y0 + 1, x0) * (1 - fx) + at(y0 + 1, x0 + 1) * fx) * fy


def rope(rng, dark, light, turns, dirt, fibres=.22):
    w = W // 4
    v, u = np.meshgrid((np.arange(H) + .5) / H, (np.arange(w) + .5) / w, indexing="ij")
    strand = np.abs(np.sin(np.pi * (v * turns + u * 2)))                    # the strands' roundness, dark in the grooves
    shade = .35 + .65 * strand ** .6
    fine = noise(rng, w, H, 24, 128) * .6 + noise(rng, w, H, 48, 256) * .4
    shade = shade * (1 - fibres + 2 * fibres * fine)
    grime = noise(rng, w, H, 3, 5) * dirt
    colour = np.array(dark) + (np.array(light) - np.array(dark)) * shade[..., None]
    return colour * (1 - .55 * grime[..., None])


def lead(rng):
    w = W // 4
    base = np.array([.23, .235, .245])
    n = noise(rng, w, H, 6, 24) * .5 + noise(rng, w, H, 20, 80) * .5
    dents = noise(rng, w, H, 9, 36) > .78
    c = base * (.7 + .6 * n)[..., None]
    c[dents] *= 1.45                                                        # (bright where it was knocked)
    return c


rng = np.random.default_rng(7)
sheet = np.concatenate([
    rope(rng, (.13, .095, .055), (.50, .41, .27), 6, .8),
    rope(rng, (.03, .09, .07), (.17, .36, .27), 6, .6, .10),
    rope(rng, (.07, .05, .03), (.33, .25, .155), 4, .9),
    lead(rng)], axis=1)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
Image.fromarray((np.clip(sheet, 0, 1) * 255).astype(np.uint8)).save(OUT)
print("WROTE", os.path.normpath(OUT))
