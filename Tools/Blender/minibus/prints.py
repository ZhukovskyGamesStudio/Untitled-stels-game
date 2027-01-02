"""What the crew painted on the minibus and what it screwed to it with a picture on: the raccoon's stencil, the houses ticked off, a road sign, a road
barrier's plank, a warning by the shredder. Drawn as PNGs (alpha: where there is paint). No words: figures and pictures only, so that no language is missing.

The van is laid out as its own mirror image (van.py to_left_hand): every picture is saved mirrored, so that it reads right in the game.

Run (minibus/custom.py does it itself):  python Tools/Blender/minibus/prints.py <folder>"""
import math
import os
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont, ImageOps

FONTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "Assets", "_Game", "Art", "Fonts")
CREAM, INK, RED, WHITE, YELLOW = (226, 217, 188), (30, 29, 28), (168, 38, 28), (224, 222, 212), (222, 172, 30)


def sprayed(mask, colour, seed, soft=2.0, mist=26, dust=0.20):
    """A stencil's shape as paint from a can: its edge a little soft, a mist blown under the card round it, thinner here and there."""
    rng = random.Random(seed)
    w, h = mask.size
    edge = mask.filter(ImageFilter.GaussianBlur(soft))
    cloud = mask.filter(ImageFilter.GaussianBlur(mist)).point(lambda v: int(v * dust))
    grain = Image.effect_noise((w, h), 90)
    cloud = ImageChops.multiply(cloud, grain.point(lambda v: min(255, int(v * 1.5))))
    small = Image.new("L", (w // 90 + 2, h // 90 + 2))
    small.putdata([rng.randint(178, 255) for _ in range(small.size[0] * small.size[1])])
    thin = small.resize((w, h), Image.BICUBIC)
    alpha = ImageChops.lighter(ImageChops.multiply(edge, thin), cloud)
    out = Image.new("RGBA", (w, h), (*colour, 0))
    out.putalpha(alpha)
    return out


def raccoon():
    """The crew's raccoon from a cut card: his face, the nick in his ear, his dotted neckerchief; bridges hold the card's islands."""
    W, H, k = 1600, 1500, 640
    im = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(im)
    X, Y = lambda x: W / 2 + x * k, lambda y: H * 0.43 - y * k
    ell = lambda x, y, a, b, c: d.ellipse((X(x - a), Y(y + b), X(x + a), Y(y - b)), fill=c)
    poly = lambda pts, c: d.polygon([(X(x), Y(y)) for x, y in pts], fill=c)
    both = lambda pts, c: (poly(pts, c), poly([(-x, y) for x, y in pts], c))
    for s in (-1, 1):
        ell(s * 0.62, 0.56, 0.27, 0.29, 255)
        ell(s * 0.64, 0.57, 0.145, 0.165, 0)
    poly([(-0.93, 0.72), (-0.76, 0.62), (-0.92, 0.55)], 0)        # the nick: in his right ear, as Linus has it (linus/body.py)
    ell(0, 0.02, 0.86, 0.62, 255)
    both([(0.60, 0.30), (1.10, 0.10), (0.94, 0.00), (1.14, -0.16), (0.92, -0.20), (1.04, -0.38), (0.78, -0.36), (0.72, -0.56), (0.40, -0.52), (0.30, 0.0)], 255)
    poly([(-0.44, -0.44), (0.44, -0.44), (0.26, -0.68), (0.0, -0.76), (-0.26, -0.68)], 255)
    both([(0.13, 0.03), (0.26, 0.25), (0.50, 0.30), (0.76, 0.16), (0.90, -0.10), (0.78, -0.27), (0.52, -0.28), (0.28, -0.20), (0.15, -0.10)], 0)      # the mask
    for s in (-1, 1):
        ell(s * 0.43, 0.04, 0.125, 0.135, 255)                       # the eyes, a spark in each
        ell(s * 0.43, 0.04, 0.088, 0.098, 0)
        ell(s * 0.43 + 0.035, 0.085, 0.032, 0.034, 255)
        poly([(s * 0.52, -0.02), (s * 0.60, 0.02), (s * 0.60, -0.05)], 0)
    poly([(-0.045, 0.66), (0.045, 0.66), (0.085, 0.36), (0.020, 0.16), (-0.020, 0.16), (-0.085, 0.36)], 0)
    both([(0.26, 0.52), (0.33, 0.50), (0.42, 0.37), (0.36, 0.37)], 0)
    ell(0, -0.30, 0.135, 0.095, 0)
    ell(0.03, -0.265, 0.045, 0.022, 255)
    d.line([(X(0), Y(-0.38)), (X(0), Y(-0.48))], fill=0, width=int(k * 0.028))
    for s in (-1, 1):
        d.arc((X(s * 0.12 - 0.12), Y(-0.34), X(s * 0.12 + 0.12), Y(-0.56)), 20 if s > 0 else 90, 90 if s > 0 else 160, fill=0, width=int(k * 0.028))
        for a, b, c, e in ((0.44, -0.37, 0.70, -0.33), (0.43, -0.42, 0.68, -0.44), (0.40, -0.47, 0.62, -0.53)):
            d.line([(X(s * a), Y(b)), (X(s * c), Y(e))], fill=0, width=int(k * 0.016))
    poly([(-0.56, -0.72), (-0.30, -0.80), (0.0, -0.86), (0.30, -0.80), (0.56, -0.72), (0.40, -1.00), (0.05, -1.30), (-0.36, -1.02)], 255)      # the neckerchief
    for x, y in ((-0.36, -0.88), (-0.16, -0.95), (0.06, -0.98), (0.27, -0.92), (0.42, -0.82), (-0.22, -1.08), (0.0, -1.14), (0.20, -1.07)):
        ell(x, y, 0.036, 0.036, 0)
    return sprayed(im, CREAM, 3)


def tally():
    """The houses they got out of, one small stencil after another by eye; the two they did not finish are struck out in red."""
    W, H = 2200, 300
    rng = random.Random(11)
    out = Image.new("RGBA", (W, H), (*CREAM, 0))
    for n in range(13):
        im = Image.new("L", (W, H), 0)
        d = ImageDraw.Draw(im)
        x, y, a = 95 + n * 163 + rng.randint(-9, 9), 165 + rng.randint(-16, 16), 52
        tip = rng.uniform(-0.07, 0.07)
        turn = lambda px, py: (x + px * math.cos(tip) - py * math.sin(tip), y + px * math.sin(tip) + py * math.cos(tip))
        d.polygon([turn(*p) for p in ((-a, 70), (-a, -14), (-a - 15, -14), (0, -78), (a + 15, -14), (a, -14), (a, 70))], fill=255)
        for wx, wy in ((-24, 6), (24, 6), (-24, 42)):
            d.polygon([turn(wx + i, wy + j) for i, j in ((-11, -11), (11, -11), (11, 11), (-11, 11))], fill=0)
        d.polygon([turn(24 + i, 50 + j) for i, j in ((-12, -18), (12, -18), (12, 22), (-12, 22))], fill=0)
        out.alpha_composite(sprayed(im, CREAM, n, 1.6, 12, 0.28))
        if n in (4, 9):
            im = Image.new("L", (W, H), 0)
            d = ImageDraw.Draw(im)
            for sx in (-1, 1):
                d.line([(x - sx * 72, y - 82 + rng.randint(-8, 8)), (x + sx * 72, y + 78 + rng.randint(-8, 8))], fill=255, width=17)
            out.alpha_composite(sprayed(im, RED, 40 + n, 3.5, 14, 0.5))
    return out


def sign():
    """A speed limit's round plate."""
    S = 1400
    im = Image.new("RGBA", (S, S), (*WHITE, 255))
    d = ImageDraw.Draw(im)
    d.ellipse((18, 18, S - 18, S - 18), fill=(*RED, 255))
    r = int(S * 0.145)
    d.ellipse((r, r, S - r, S - r), fill=(*WHITE, 255))
    d.text((S / 2, S * 0.495), "40", font=ImageFont.truetype(os.path.join(FONTS, "PTSans-Bold.ttf"), int(S * 0.56)), fill=(*INK, 255), anchor="mm")
    return im


def barrier():
    """A road barrier's plank: slanting red on white."""
    W, H = 1800, 360
    im = Image.new("RGBA", (W, H), (*WHITE, 255))
    d = ImageDraw.Draw(im)
    for x in range(-H, W + H, 420):
        d.polygon([(x, H), (x + 210, H), (x + 210 + H, 0), (x + H, 0)], fill=(*RED, 255))
    return im


def cutters():
    """Beware: fingers between two toothed drums."""
    S = 900
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    tri = lambda by, c: d.polygon([(S / 2, 30 + by * 2), (S - 24 - by * 1.75, S - 60 - by), (24 + by * 1.75, S - 60 - by)], fill=(*c, 255))
    tri(0, INK)
    tri(36, YELLOW)
    for x in (S * 0.385, S * 0.615):
        y, r = S * 0.735, S * 0.088
        d.polygon([(x + (r + (26 if k % 2 else 0)) * math.cos(math.pi * k / 9), y + (r + (26 if k % 2 else 0)) * math.sin(math.pi * k / 9)) for k in range(18)], fill=(*INK, 255))
        d.ellipse((x - 20, y - 20, x + 20, y + 20), fill=(*YELLOW, 255))
    for n, (x, top) in enumerate(((-62, 0.375), (-21, 0.335), (21, 0.345), (62, 0.400))):
        d.rounded_rectangle((S / 2 + x - 17, S * top, S / 2 + x + 17, S * 0.60), 17, fill=(*INK, 255))
    d.rounded_rectangle((S / 2 - 79, S * 0.47, S / 2 + 79, S * 0.60), 30, fill=(*INK, 255))
    d.line([(S / 2 + 62, S * 0.565), (S / 2 + 122, S * 0.475)], fill=(*INK, 255), width=34)
    d.ellipse((S / 2 + 105, S * 0.475 - 17, S / 2 + 139, S * 0.475 + 17), fill=(*INK, 255))
    return im


def mains():
    """A bolt: the mains come in here."""
    S = 500
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.polygon([(S / 2, 20), (S - 14, S - 50), (14, S - 50)], fill=(*INK, 255))
    d.polygon([(S / 2, 64), (S - 54, S - 74), (54, S - 74)], fill=(*YELLOW, 255))
    d.polygon([(S / 2 + a * 110, S * 0.63 + b * 125) for a, b in ((0.1, -1), (-0.5, 0.12), (-0.06, 0.12), (-0.24, 1), (0.48, -0.22), (0.05, -0.22), (0.32, -1))], fill=(*INK, 255))
    return im


if __name__ == "__main__":
    folder = sys.argv[1]
    os.makedirs(folder, exist_ok=True)
    for make in (raccoon, tally, sign, barrier, cutters, mains):
        ImageOps.mirror(make()).save(os.path.join(folder, make.__name__ + ".png"))
