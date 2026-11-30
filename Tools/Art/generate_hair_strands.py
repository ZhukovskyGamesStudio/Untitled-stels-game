"""The strand texture of hair cards: Assets/_Game/Art/Textures/Humans/hair_strands.png.

Sixteen columns of 128 px, each a kind of card from its root (v = 0, the bottom of the image) to its tip (v = 1) —
humanlib/cards.py picks a column by the card's layer:

  0, 1  dense locks: the layer next to the scalp, wide; many hairs, a ragged root, ending unevenly far up;
  2…4   locks gathering into clumps: hairs drawn in towards a few points as they go, tips pointed — the hair's body;
  5, 6  loose strands: a few long wavy hairs apart — the top, the hairs that stray from a lock;
  7     short fine hairs, tapered at both ends — a beard's edge;
  8…10  fuzz: a field of short hairs, opaque through its body, a ragged root and a ragged tip — a buzz cut, a beard
        (the dense column's long pointed card, cut short, was a scale: a tooth of one colour with skin between);
  11,12 stubble: a few short separate hairs — drawn blended (Stealth/Hair, soft), many cards over one another;
  13,14 a brow's hairs: fine, along the card, each tapered at both ends — blended too;
  15    fuzz again.

Thin anti-aliased hairs of uneven brightness, darker towards the root (the depth under the hair). White: the material's
colour is the hair's. Alpha is the coverage (the game cuts it at 0.45 and keeps the coverage in the mips).

Run:  python Tools/Art/generate_hair_strands.py   (deterministic)
"""
import os

import numpy as np
from PIL import Image

W, H = 2048, 1024
COLUMNS = 16
CW = W // COLUMNS
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Textures", "Humans", "hair_strands.png")
V = np.arange(H, dtype=np.float32)[:, None] / (H - 1)          # 0 at the root … 1 at the tip
X = np.arange(CW, dtype=np.float32)[None, :]


def hair(alpha, value, centre, half, start, end, bright, both_ends=False, fade=0.12):
    """One hair along the column: its centre line (per row), half-width in pixels, where it starts and ends."""
    # (fading in over a root of its own length: a card's root, often on top of others, was a blunt edge — sticks)
    on = np.clip((V - start) / (0.015 if both_ends else fade), 0, 1) * np.clip((end - V) / 0.04, 0, 1)
    s = np.clip((V - start) / max(end - start, 1e-3), 0, 1)
    taper = (1.0 - 0.6 * s) if not both_ends else np.sin(np.pi * np.clip(s, 0.02, 0.98)) ** 0.6
    d = np.abs(X - centre) - half * taper
    a = np.clip(0.5 - d, 0, 1) * on
    depth = 0.55 + 0.45 * np.clip(V / 0.35, 0, 1) if not both_ends else 1.0      # darker at the root
    b = bright * depth
    np.copyto(value, np.where(a > alpha, b, value))
    np.maximum(alpha, a, out=alpha)


def across(rng, spread):
    """Where a hair runs across the column: thick in its middle, thinning out to its sides (hairs right up to the edges
    made every card a strip with a straight side — rectangles over the face)."""
    while True:                                   # (thrown again past the edge: clipped, they piled up on it — a hard side)
        x = CW / 2 + rng.normal(0, CW * spread)
        if 6 < x < CW - 6:
            return float(x)


def column(kind, rng):
    alpha = np.zeros((H, CW), np.float32)
    value = np.zeros((H, CW), np.float32)
    if kind == "dense":
        for _ in range(420):                                                   # (near opaque in its middle: nothing under it but the skin)
            cx, lean = across(rng, 0.18), rng.uniform(-6, 6)
            wa, wf, wp = rng.uniform(0.3, 1.6), rng.uniform(1.5, 4.0), rng.uniform(0, 6.28)
            centre = cx + lean * V + wa * np.sin(V * wf * 6.283 + wp)
            hair(alpha, value, centre, rng.uniform(0.8, 1.5), rng.uniform(0.0, 0.10), rng.uniform(0.70, 1.0) ** 0.6, rng.uniform(0.62, 1.0), fade=0.05)   # (the under layer covers nearly from its root, a ragged one)
    elif kind == "clump":
        clumps = CW / 2 + rng.uniform(-28, 28, int(rng.integers(2, 4)))
        for _ in range(170):
            cx = across(rng, 0.25)
            target = clumps[np.argmin(np.abs(clumps - cx))] + rng.normal(0, 6)
            # drawn into the clump as it goes, each hair as far as its own (some barely: a lock, not a cone)
            pull = rng.uniform(0.3, 0.95) * np.clip(V / 0.9, 0, 1) ** rng.uniform(1.0, 2.2)
            wa, wf, wp = rng.uniform(0.3, 1.2), rng.uniform(1.0, 3.0), rng.uniform(0, 6.28)
            centre = cx + (target - cx) * pull + wa * np.sin(V * wf * 6.283 + wp)
            hair(alpha, value, centre, rng.uniform(0.55, 1.05), rng.uniform(0.0, 0.18), rng.uniform(0.55, 1.0) ** 0.5, rng.uniform(0.75, 1.0))
    elif kind == "loose":
        for _ in range(int(rng.integers(16, 26))):
            cx, lean = across(rng, 0.2), rng.uniform(-14, 14)
            wa, wf, wp = rng.uniform(1.0, 4.0), rng.uniform(1.0, 2.5), rng.uniform(0, 6.28)
            centre = cx + lean * V + wa * np.sin(V * wf * 6.283 + wp)
            hair(alpha, value, centre, rng.uniform(0.6, 1.0), rng.uniform(0.0, 0.15), rng.uniform(0.7, 1.0), rng.uniform(0.8, 1.0))
    elif kind == "fine":
        for _ in range(90):
            cx, lean = rng.uniform(3, CW - 3), rng.uniform(-10, 10)
            start = rng.uniform(0.0, 0.35)
            end = min(1.0, start + rng.uniform(0.35, 0.75))
            centre = cx + lean * V + rng.uniform(0.2, 1.0) * np.sin(V * 9 + rng.uniform(0, 6.28))
            hair(alpha, value, centre, rng.uniform(0.7, 1.3), start, end, rng.uniform(0.7, 1.0), both_ends=True)
    elif kind == "fuzz":
        for _ in range(520):
            cx, lean = across(rng, 0.33), rng.uniform(-9, 9)                     # (out to its sides: cards side by side left cracks of skin)
            start = rng.uniform(0.0, 0.55) ** 1.4                                # (a ragged root: no straight upper edge)
            end = min(0.99, start + rng.uniform(0.35, 0.85))                     # (and a ragged tip: ending together, the cards were tiles)
            centre = cx + lean * (V - 0.5) + rng.uniform(0.2, 1.0) * np.sin(V * rng.uniform(4, 10) + rng.uniform(0, 6.28))
            hair(alpha, value, centre, rng.uniform(0.8, 1.4), start, end, rng.uniform(0.6, 1.0), fade=0.10)
    elif kind == "stub":
        for _ in range(22):                                                      # (46 to a card: every card a blotch — lichen)
            cx, lean = rng.uniform(14, CW - 14), rng.uniform(-40, 40)
            start = rng.uniform(0.04, 0.70)
            end = start + rng.uniform(0.16, 0.26)
            centre = cx + lean * (V - start)
            hair(alpha, value, centre, rng.uniform(1.0, 1.7), start, end, rng.uniform(0.75, 1.0), both_ends=True)
    elif kind == "brow":
        for _ in range(60):
            cx, lean = across(rng, 0.22), rng.uniform(-12, 12)
            start = rng.uniform(0.0, 0.45)
            end = min(1.0, start + rng.uniform(0.4, 0.75))
            centre = cx + lean * (V - 0.5) + rng.uniform(0.2, 0.8) * np.sin(V * 7 + rng.uniform(0, 6.28))
            hair(alpha, value, centre, rng.uniform(0.9, 1.5), start, end, rng.uniform(0.75, 1.0), both_ends=True)
    return alpha, value


def main():
    rng = np.random.default_rng(1907)
    alpha = np.zeros((H, W), np.float32)
    value = np.zeros((H, W), np.float32)
    kinds = ["dense", "dense", "clump", "clump", "clump", "loose", "loose", "fine", "fuzz", "fuzz", "fuzz", "stub", "stub", "brow", "brow", "fuzz"]
    for c, kind in enumerate(kinds):
        a, b = column(kind, rng)
        alpha[:, c * CW:(c + 1) * CW] = a
        value[:, c * CW:(c + 1) * CW] = b
    rgb = np.repeat(value[..., None], 3, 2)
    img = np.concatenate([rgb, alpha[..., None]], 2)
    img = (np.clip(img, 0, 1) * 255).astype(np.uint8)[::-1]            # (row 0 of a PNG is the top: the root is at the bottom, v = 0)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    Image.fromarray(img, "RGBA").save(OUT)
    print("wrote", os.path.abspath(OUT), "coverage by column at the middle:",
          [round(float(alpha[int(H * 0.5), c * CW:(c + 1) * CW].mean()), 2) for c in range(COLUMNS)])


if __name__ == "__main__":
    main()
