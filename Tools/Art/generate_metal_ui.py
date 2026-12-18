"""The interface's metal look (UiPalette, the builder's MetalBuilder): riveted steel plates, recessed wells, item slot
frames, bar segments, the blueprint panel and its body figure, the warning triangle and the healing cross, a leather
backpack frame, metal buttons and tabs, a screw head.

    python -I Tools/Art/generate_metal_ui.py

Writes Assets/_Game/Art/Sprites/UI/Metal/*.png (deterministic: the noise has fixed seeds). Plates, wells, slots, buttons
and the bag carry their own colours (dark steel, rust, leather); the segment, the body figure and the grid are white so
Unity tints them (Image.color from UiPalette). Drawn at 4x and downsampled. 9-slice borders are set by the builder
(MetalBuilder.MetalSprite), from BORDERS below (pixels of the written image).
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Art", "Sprites", "UI", "Metal")
SS = 4

# 9-slice borders (left, bottom, right, top) of the written sprites, in their own pixels: MetalBuilder reads the same numbers.
BORDERS = {
    "plate": 26, "plate_light": 26, "well": 12, "slot": 16, "button": 14, "button_hot": 14, "tab": 12, "bar": 6, "bag": 24,
}


def save(im, name, w, h):
    os.makedirs(OUT, exist_ok=True)
    im.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, name + ".png"))


def noise(w, h, seed, scale=1.0, blur=0):
    rng = np.random.default_rng(seed)
    n = rng.random((h, w)).astype(np.float32)
    im = Image.fromarray((n * 255).astype(np.uint8), "L")
    if blur:
        im = im.filter(ImageFilter.GaussianBlur(blur))
    a = np.asarray(im).astype(np.float32) / 255.0
    a = (a - a.mean()) * scale + 0.5
    return np.clip(a, 0, 1)


def steel(w, h, seed, base=(58, 60, 62), rust=0.35):
    """A sheet of worn dark steel: fine brushed grain, soft blotches, rust stains towards the edges."""
    W, H = w * SS, h * SS
    grain = noise(W, H, seed, 1.0, 0)
    grain = np.asarray(Image.fromarray((grain * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(1)).resize((W // 8, H), Image.BILINEAR).resize((W, H), Image.BILINEAR), np.float32) / 255
    blot = noise(W, H, seed + 1, 2.2, 18 * SS // 4)
    stain = noise(W, H, seed + 2, 2.6, 10 * SS // 4)
    yy, xx = np.mgrid[0:H, 0:W]
    edge = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy)).astype(np.float32)
    edge = np.clip(1 - edge / (min(W, H) * 0.35), 0, 1)
    rgb = np.zeros((H, W, 3), np.float32)
    for i, c in enumerate(base):
        rgb[..., i] = c / 255.0
    shade = 0.85 + 0.18 * (grain - 0.5) + 0.22 * (blot - 0.5)
    rgb *= shade[..., None]
    r = np.clip((stain - 0.55) * 3.0, 0, 1) * (0.25 + 0.75 * edge) * rust
    rust_col = np.array([0.42, 0.24, 0.12], np.float32)
    rgb = rgb * (1 - r[..., None]) + rust_col * r[..., None]
    return Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8), "RGB").convert("RGBA")


def scratches(im, seed, count, alpha=22):
    rng = random.Random(seed)
    d = ImageDraw.Draw(im, "RGBA")
    W, H = im.size
    for _ in range(count):
        x, y = rng.uniform(0, W), rng.uniform(0, H)
        a = rng.uniform(0, math.pi)
        L = rng.uniform(4, 18) * SS
        light = rng.random() < 0.6
        col = (210, 210, 200, alpha) if light else (10, 10, 10, alpha)
        d.line((x, y, x + math.cos(a) * L, y + math.sin(a) * L), fill=col, width=max(1, SS // 2))


def round_mask(W, H, r, inset=0):
    m = Image.new("L", (W, H), 0)
    ImageDraw.Draw(m).rounded_rectangle((inset, inset, W - 1 - inset, H - 1 - inset), r, fill=255)
    return m


def bevel(im, mask, width, light=70, dark=80):
    """A raised edge: lit from the top left, shaded at the bottom right, inside the mask."""
    W, H = im.size
    inner = mask.filter(ImageFilter.MinFilter(width * 2 + 1)) if width > 0 else mask
    ring = ImageChops.subtract(mask, inner)
    hi = Image.new("L", (W, H), 0)
    lo = Image.new("L", (W, H), 0)
    hd, ld = ImageDraw.Draw(hi), ImageDraw.Draw(lo)
    hd.polygon([(0, 0), (W, 0), (0, H)], fill=light)
    ld.polygon([(W, H), (W, 0), (0, H)], fill=dark)
    hi = ImageChops.multiply(hi, ring)
    lo = ImageChops.multiply(lo, ring)
    im.paste((235, 232, 222, 255), (0, 0), hi)
    im.paste((0, 0, 0, 255), (0, 0), lo)


def rivet(d, cx, cy, r):
    d.ellipse((cx - r, cy - r + SS, cx + r, cy + r + SS), fill=(0, 0, 0, 120))                 # its shadow
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(96, 96, 94, 255), outline=(25, 25, 25, 255), width=max(1, SS // 2))
    d.ellipse((cx - r * 0.55, cy - r * 0.65, cx + r * 0.15, cy - r * 0.05), fill=(170, 168, 160, 200))   # its shine


def plate(name, size, seed, base, rust):
    W = H = size * SS
    im = steel(size, size, seed, base, rust)
    scratches(im, seed, 16)
    mask = round_mask(W, H, 7 * SS)
    bevel(im, mask, 3 * SS, 60, 110)
    d = ImageDraw.Draw(im, "RGBA")
    d.rounded_rectangle((0, 0, W - 1, H - 1), 7 * SS, outline=(12, 12, 12, 255), width=SS)
    m = 13 * SS
    for cx, cy in ((m, m), (W - m, m), (m, H - m), (W - m, H - m)):
        rivet(d, cx, cy, 4 * SS)
    im.putalpha(mask)
    save(im, name, size, size)


def well():
    """A recessed dark well: shaded at the top left (the edge above it), lit at the bottom right."""
    s = 48
    W = H = s * SS
    im = steel(s, s, 21, (24, 25, 26), 0.0)
    mask = round_mask(W, H, 5 * SS)
    bevel(im, mask, 2 * SS, 0, 0)
    inner = mask.filter(ImageFilter.MinFilter(4 * SS + 1))
    ring = ImageChops.subtract(mask, inner)
    hi = Image.new("L", (W, H), 0)
    ImageDraw.Draw(hi).polygon([(W, H), (W, 0), (0, H)], fill=60)
    im.paste((200, 196, 186, 255), (0, 0), ImageChops.multiply(hi, ring))
    sh = Image.new("L", (W, H), 0)
    ImageDraw.Draw(sh).polygon([(0, 0), (W, 0), (0, H)], fill=150)
    im.paste((0, 0, 0, 255), (0, 0), ImageChops.multiply(sh, ring))
    im.putalpha(mask)
    save(im, "well", s, s)


def slot():
    """An item slot: a bevelled steel frame round a dark glass pane."""
    s = 64
    W = H = s * SS
    im = steel(s, s, 31, (70, 70, 68), 0.45)
    scratches(im, 31, 10)
    mask = round_mask(W, H, 6 * SS)
    bevel(im, mask, 2 * SS, 70, 120)
    pane = round_mask(W, H, 4 * SS, 9 * SS)
    glass = Image.new("RGBA", (W, H), (20, 23, 25, 255))
    g = noise(W, H, 33, 0.6, 6 * SS)
    shade = Image.fromarray((g * 40).astype(np.uint8), "L")
    glass.paste((60, 66, 70, 255), (0, 0), shade)
    im.paste(glass, (0, 0), pane)
    d = ImageDraw.Draw(im, "RGBA")
    d.rounded_rectangle((9 * SS, 9 * SS, W - 9 * SS, H - 9 * SS), 4 * SS, outline=(5, 5, 5, 255), width=SS)
    d.rounded_rectangle((0, 0, W - 1, H - 1), 6 * SS, outline=(10, 10, 10, 255), width=SS)
    im.putalpha(mask)
    save(im, "slot", s, s)


def bar():
    """A bar's segment or fill: white, rounded, a faint top light (tinted by Image.color)."""
    s = 16
    W = H = s * SS
    im = Image.new("RGBA", (W, H), (255, 255, 255, 255))
    d = ImageDraw.Draw(im, "RGBA")
    d.rectangle((0, H * 0.55, W, H), fill=(205, 205, 205, 255))
    im.putalpha(round_mask(W, H, 3 * SS))
    save(im, "bar", s, s)


def button(name, base, seed):
    w, h = 96, 40
    W, H = w * SS, h * SS
    im = steel(w, h, seed, base, 0.2)
    scratches(im, seed, 6, 30)
    mask = round_mask(W, H, 5 * SS)
    bevel(im, mask, 2 * SS, 80, 120)
    ImageDraw.Draw(im, "RGBA").rounded_rectangle((0, 0, W - 1, H - 1), 5 * SS, outline=(10, 10, 10, 255), width=SS)
    im.putalpha(mask)
    save(im, name, w, h)


def tab():
    w, h = 80, 36
    W, H = w * SS, h * SS
    im = steel(w, h, 61, (52, 54, 56), 0.1)
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, W - 1, H + 8 * SS), 6 * SS, fill=255)
    bevel(im, mask, 2 * SS, 70, 60)
    im.putalpha(mask)
    save(im, "tab", w, h)


def grid():
    """The blueprint's graph lines (a tile): white, Image.color tints them cyan over the dark blue."""
    s = 32
    W = H = s * SS
    im = Image.new("RGBA", (W, H), (255, 255, 255, 0))
    d = ImageDraw.Draw(im, "RGBA")
    for i in range(0, 4):
        x = i * W // 4
        a = 120 if i == 0 else 45
        d.line((x, 0, x, H), fill=(255, 255, 255, a), width=SS if i == 0 else SS // 2)
        d.line((0, x, W, x), fill=(255, 255, 255, a), width=SS if i == 0 else SS // 2)
    save(im, "grid", s, s)


def body():
    """The blueprint's figure, front view, arms a little out: white lines (tinted cyan), muscles hinted."""
    w, h = 160, 320
    W, H = w * SS, h * SS
    im = Image.new("RGBA", (W, H), (255, 255, 255, 0))
    d = ImageDraw.Draw(im, "RGBA")
    cx = W / 2
    U = H / 320.0
    line = (255, 255, 255, 235)
    thin = (255, 255, 255, 110)
    lw, tw = int(2.2 * SS), max(1, int(1.0 * SS))

    def P(x, y):
        return (cx + x * U, y * U)

    # the outline of one side, mirrored: head, neck, shoulder, arm down to the hand, back up the arm's inside, the side,
    # the hip, the leg down to the foot and up the leg's inside to the crotch
    side = [(0, 6), (11, 8), (17, 18), (18, 32), (14, 44), (10, 50), (10, 56), (24, 62), (38, 66), (46, 74), (50, 92),
            (54, 112), (58, 132), (62, 150), (64, 166), (66, 176), (62, 184), (56, 180), (54, 168), (50, 152), (44, 132),
            (40, 116), (36, 100), (34, 122), (32, 142), (34, 158), (36, 174), (34, 196), (30, 222), (28, 248), (26, 270),
            (26, 290), (30, 302), (28, 308), (14, 308), (12, 296), (12, 278), (10, 252), (8, 226), (6, 200), (2, 184), (0, 182)]
    pts = [P(x, y) for x, y in side] + [P(-x, y) for x, y in reversed(side)]
    d.line(pts + [pts[0]], fill=line, width=lw, joint="curve")
    # the inner lines: collarbones, chest, the belly's rows, the knees, the arms' muscles, the head's middle
    for a, b in (((-10, 58), (-34, 64)), ((10, 58), (34, 64)), ((-30, 72), (0, 80)), ((30, 72), (0, 80)),
                 ((-26, 96), (0, 100)), ((26, 96), (0, 100)), ((0, 80), (0, 172)), ((-16, 112), (16, 112)),
                 ((-17, 128), (17, 128)), ((-18, 144), (18, 144)), ((-22, 162), (0, 184)), ((22, 162), (0, 184)),
                 ((-26, 236), (-12, 238)), ((26, 236), (12, 238)), ((-44, 96), (-40, 118)), ((44, 96), (40, 118)),
                 ((-52, 138), (-46, 150)), ((52, 138), (46, 150)), ((-24, 190), (-18, 226)), ((24, 190), (18, 226)),
                 ((-22, 254), (-16, 286)), ((22, 254), (16, 286))):
        d.line((P(*a), P(*b)), fill=thin, width=tw)
    d.line((P(0, 8), P(0, 46)), fill=(255, 255, 255, 50), width=tw)
    im = im.filter(ImageFilter.GaussianBlur(SS * 0.35))
    glow = im.filter(ImageFilter.GaussianBlur(SS * 3))
    out = Image.alpha_composite(glow, im)
    save(out, "body", w, h)


def warn():
    """A warning: a red triangle with a white '!' and a dark rim (its own colours)."""
    s = 48
    W = H = s * SS
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, "RGBA")
    tri = [(W / 2, 3 * SS), (W - 3 * SS, H - 5 * SS), (3 * SS, H - 5 * SS)]
    d.polygon([(x, y + 2 * SS) for x, y in tri], fill=(0, 0, 0, 140))
    d.polygon(tri, fill=(214, 48, 34, 255), outline=(40, 10, 8, 255), width=2 * SS)
    d.polygon([(W / 2, 9 * SS), (W - 10 * SS, H - 9 * SS), (W / 2, H - 9 * SS)], fill=(160, 30, 22, 90))
    d.rounded_rectangle((W / 2 - 2.6 * SS, 15 * SS, W / 2 + 2.6 * SS, 31 * SS), SS * 2, fill=(250, 245, 235, 255))
    d.ellipse((W / 2 - 3 * SS, 34 * SS, W / 2 + 3 * SS, 40 * SS), fill=(250, 245, 235, 255))
    save(im, "warn", s, s)


def plus():
    """A healing cross: amber with a dark rim (its own colours)."""
    s = 40
    W = H = s * SS
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, "RGBA")
    a, b = 13 * SS, 27 * SS
    for off, col in ((2 * SS, (0, 0, 0, 130)), (0, (240, 178, 40, 255))):
        d.rectangle((a, 3 * SS + off, b, H - 3 * SS + off), fill=col, outline=(60, 36, 6, 255) if off == 0 else None, width=SS)
        d.rectangle((3 * SS, a + off, W - 3 * SS, b + off), fill=col, outline=(60, 36, 6, 255) if off == 0 else None, width=SS)
    d.rectangle((a + SS, a, b - SS, b), fill=(240, 178, 40, 255))
    save(im, "plus", s, s)


def screw():
    s = 16
    W = H = s * SS
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im, "RGBA")
    rivet(d, W / 2, H / 2 - SS, 6 * SS)
    d.line((W / 2 - 4 * SS, H / 2 - 3 * SS, W / 2 + 4 * SS, H / 2 + SS), fill=(20, 20, 20, 255), width=SS)
    save(im, "screw", s, s)


def bag():
    """The backpack's frame: worn brown leather round a dark steel tray, stitched, two buckled straps at the sides and a
    tag on top (its own colours); the grid's cells are drawn by the HUD on the tray."""
    w, h = 300, 168
    W, H = w * SS, h * SS
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    leather = steel(w, h, 71, (92, 62, 38), 0.0)
    lm = round_mask(W, H, 16 * SS, 6 * SS)
    im.paste(leather, (0, 0), lm)
    bevel(im, lm, 3 * SS, 50, 110)
    d = ImageDraw.Draw(im, "RGBA")
    # the stitches round the edge
    r = 12 * SS
    for x in range(int(18 * SS), int(W - 18 * SS), int(6 * SS)):
        d.line((x, r, x + 3 * SS, r), fill=(214, 190, 150, 170), width=SS)
        d.line((x, H - r, x + 3 * SS, H - r), fill=(214, 190, 150, 170), width=SS)
    # the tray
    tray = steel(w, h, 73, (34, 36, 37), 0.25)
    tm = round_mask(W, H, 6 * SS, 20 * SS)
    im.paste(tray, (0, 0), tm)
    d.rounded_rectangle((20 * SS, 20 * SS, W - 20 * SS, H - 20 * SS), 6 * SS, outline=(10, 10, 10, 255), width=2 * SS)
    # the straps with buckles, left and right
    for x0 in (2 * SS, W - 16 * SS):
        d.rectangle((x0, 40 * SS, x0 + 14 * SS, H - 40 * SS), fill=(70, 46, 28, 255), outline=(30, 18, 10, 255), width=SS)
        d.rectangle((x0 - SS, H / 2 - 10 * SS, x0 + 15 * SS, H / 2 + 10 * SS), outline=(150, 140, 120, 255), width=2 * SS)
    # the tag on top
    d.rounded_rectangle((W / 2 - 28 * SS, 0, W / 2 + 28 * SS, 16 * SS), 3 * SS, fill=(150, 120, 80, 255), outline=(50, 34, 20, 255), width=SS)
    save(im, "bag", w, h)


def main():
    plate("plate", 96, 11, (54, 56, 58), 0.45)
    plate("plate_light", 96, 13, (78, 80, 80), 0.3)
    well()
    slot()
    bar()
    button("button", (66, 68, 70), 41)
    button("button_hot", (96, 84, 56), 43)
    tab()
    grid()
    body()
    warn()
    plus()
    screw()
    bag()


if __name__ == "__main__":
    main()
