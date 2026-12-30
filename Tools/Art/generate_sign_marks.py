"""What time and people did to a hospital's signs (Assets/_Game/Art/Textures/Covers/sign_<name>.png, read by WayfindingBuilder; one pixel a millimetre).

      python Tools/Art/generate_sign_marks.py

shadow  the soft shade a plate throws on its wall (sliced: 40 px of edge)
patch   the pale rectangle a plate left where it hung: cleaner paint, a rim of dust, four screw holes, crumbs of glue
dust    the film over a plate: along its top, in its corners, a wiped streak
crack   a blow's cracks from one point near a corner
cross   two strokes of a paint spray, with drips
stamp   the robots' stencil: a square head with two eyes in a ring of ticks
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "Art", "Textures", "Covers")
RNG = np.random.default_rng(405)


def noise(w, h, cell):
    small = RNG.random((h // cell + 3, w // cell + 3)).astype(np.float32)
    im = Image.fromarray(small).resize((w + cell, h + cell), Image.BICUBIC)
    return np.asarray(im)[:h, :w]


def cloud(w, h):
    return np.clip(0.5 * noise(w, h, 60) + 0.3 * noise(w, h, 22) + 0.2 * noise(w, h, 7), 0, 1)


def save(name, rgb, alpha):
    h, w = alpha.shape
    px = np.empty((h, w, 4), np.float32)
    px[..., :3] = np.asarray(rgb, np.float32)
    px[..., 3] = np.clip(alpha, 0, 1) * 255
    Image.fromarray(np.clip(px, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, f"sign_{name}.png"), optimize=True)


def drawn(w, h, draw, scale=4, blur=0.0):
    im = Image.new("L", (w * scale, h * scale), 0)
    draw(ImageDraw.Draw(im), scale)
    im = im.resize((w, h), Image.LANCZOS)
    return np.asarray(im.filter(ImageFilter.GaussianBlur(blur)) if blur else im, np.float32) / 255


def shadow():
    n, edge = 160, 40
    im = Image.new("L", (n, n), 0)
    ImageDraw.Draw(im).rectangle([edge - 10, edge - 10, n - edge + 9, n - edge + 9], fill=255)
    a = np.asarray(im.filter(ImageFilter.GaussianBlur(11)), np.float32) / 255
    save("shadow", (12, 12, 14), a * 0.62)


def patch():
    w, h, m = 440, 300, 20
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    inside = np.minimum(np.minimum(x - m, w - m - 1 - x), np.minimum(y - m, h - m - 1 - y))
    fill = np.clip(inside / 3 + 0.5, 0, 1)
    rim = np.exp(-np.square((inside + 2) / 3.0)) + 0.35 * np.exp(-np.square(np.minimum(inside + 2, 0) / 9.0)) * (inside < 0)
    grain = cloud(w, h)
    rgb = np.zeros((h, w, 3), np.float32)
    rgb[:] = (232, 231, 224)
    alpha = fill * (0.52 + 0.16 * grain)
    dark = np.clip(rim * (0.35 + 0.5 * grain), 0, 1) * 0.75
    rgb = rgb * (1 - dark[..., None]) + np.array((74, 70, 62), np.float32) * dark[..., None]
    alpha = np.maximum(alpha, dark)
    def spots(d, s):
        for sx, sy in ((46, 46), (w - 46, 46), (46, h - 46), (w - 46, h - 46)):
            ox, oy = RNG.uniform(-2, 2, 2)
            d.ellipse([(sx + ox - 4) * s, (sy + oy - 4) * s, (sx + ox + 4) * s, (sy + oy + 4) * s], fill=255)
    holes = drawn(w, h, spots)
    chipped = drawn(w, h, lambda d, s: [d.polygon([((sx + np.cos(t) * r) * s, (sy + np.sin(t) * r) * s) for t, r in zip(np.linspace(0, 6.0, 11), RNG.uniform(6, 13, 11))], fill=255)
                                        for sx, sy in ((46, 46), (w - 46, h - 46))])
    glue = drawn(w, h, lambda d, s: [d.ellipse([(gx - r) * s, (gy - r * 0.7) * s, (gx + r) * s, (gy + r * 0.7) * s], fill=255) for gx, gy, r in ((150, 96, 17), (292, 102, 14), (222, 214, 19))], blur=1)
    for mask, colour, a in ((chipped, (196, 190, 178), 0.95), (glue * (0.5 + 0.5 * grain), (172, 156, 120), 0.75), (holes, (22, 20, 18), 1.0)):
        k = np.clip(mask * a, 0, 1)
        rgb = rgb * (1 - k[..., None]) + np.array(colour, np.float32) * k[..., None]
        alpha = np.maximum(alpha, k)
    save("patch", rgb, alpha)


def dust():
    w, h = 400, 260
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    edge = np.minimum(np.minimum(x, w - 1 - x), np.minimum(y, h - 1 - y))
    grain = cloud(w, h)
    top = np.exp(-y / 34.0) * 0.9
    rim = np.exp(-edge / 16.0) * 0.45
    a = (0.22 + top + rim) * (0.35 + 0.95 * grain)
    runs = np.clip(noise(w, 8, 9)[0] - 0.62, 0, 1)[None, :] * np.exp(-y / 120.0) * 1.6
    streak = np.exp(-np.square((y - 150 - 0.22 * (x - 200) + 8 * np.sin(x / 40)) / 16.0))
    a = (a + runs) * (1 - 0.6 * streak)
    save("dust", (150, 141, 124), a * 0.5 * np.clip(edge / 9.0, 0, 1))


def crack():
    w, h = 400, 260
    at = np.array((288.0, 92.0))
    lines = []
    for k in range(9):
        angle = k * 2 * np.pi / 9 + RNG.uniform(-0.28, 0.28)
        p, length, path = at.copy(), RNG.uniform(70, 330), [tuple(at)]
        gone = 0.0
        while gone < length:
            step = RNG.uniform(12, 30)
            angle += RNG.uniform(-0.28, 0.28)
            p = p + step * np.array((np.cos(angle), np.sin(angle)))
            gone += step
            path.append(tuple(p))
            if RNG.random() < 0.22:
                b = angle + RNG.choice((-1, 1)) * RNG.uniform(0.5, 0.9)
                q = p + RNG.uniform(16, 46) * np.array((np.cos(b), np.sin(b)))
                lines.append(([tuple(p), tuple(q)], 1.0))
        lines.append((path, 1.8))
    ring = [tuple(at + r * np.array((np.cos(t), np.sin(t)))) for t, r in zip(np.linspace(0, 2 * np.pi, 13), RNG.uniform(17, 27, 13))]
    def draw(off):
        def go(d, s):
            for path, wide in lines:
                d.line([((px + off) * s, (py + off) * s) for px, py in path], fill=255, width=int(wide * s))
        return go
    dark = drawn(w, h, draw(0.0))
    pale = drawn(w, h, draw(1.4)) * 0.6
    chip = drawn(w, h, lambda d, s: d.polygon([(px * s, py * s) for px, py in ring], fill=255))
    rgb = np.zeros((h, w, 3), np.float32)
    rgb[:] = (205, 206, 203)
    rgb = rgb * (1 - chip[..., None]) + np.array((58, 57, 54), np.float32) * chip[..., None]
    rgb = rgb * (1 - dark[..., None]) + np.array((14, 14, 15), np.float32) * dark[..., None]
    save("crack", rgb, np.maximum(np.maximum(dark, pale), chip * 0.96))


def cross():
    w, h = 460, 320
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    def stroke(a, b, bend):
        a, b = np.array(a, np.float32), np.array(b, np.float32)
        d = (b - a) / np.linalg.norm(b - a)
        t = np.clip((x - a[0]) * d[0] + (y - a[1]) * d[1], 0, np.linalg.norm(b - a))
        curve = bend * np.sin(np.pi * t / np.linalg.norm(b - a))
        off = np.hypot(x - a[0] - d[0] * t + d[1] * curve, y - a[1] - d[1] * t - d[0] * curve)
        return np.exp(-np.power(off / 15.0, 4)) + 0.28 * np.exp(-np.square(off / 26.0))
    a = np.maximum(stroke((62, 52), (398, 262), 12), stroke((392, 44), (70, 268), -9))
    a = np.maximum(a, 0)
    for dx, top, long in ((150, 212, 58), (262, 172, 92), (330, 224, 50)):
        a = np.maximum(a, np.exp(-np.square((x - dx) / 2.6)) * (y > top) * (y < top + long) * 0.9)
        a = np.maximum(a, np.exp(-(np.square(x - dx) + np.square(y - top - long)) / 14.0) * 0.95)
    a = np.where(a < 0.4, a * (noise(w, h, 2) > 0.45), a)
    save("cross", (122, 27, 22), a * 0.94)


def stamp():
    n = 200
    def draw(d, s):
        def box(x0, y0, x1, y1, fill=255): d.rectangle([x0 * s, y0 * s, x1 * s, y1 * s], fill=fill)
        d.ellipse([8 * s, 8 * s, 192 * s, 192 * s], fill=255)
        d.ellipse([20 * s, 20 * s, 180 * s, 180 * s], fill=0)
        for k in range(4):                                             # a stencil's bridges
            t = np.pi / 4 + k * np.pi / 2
            c = (100 + 86 * np.cos(t), 100 + 86 * np.sin(t))
            box(c[0] - 6, c[1] - 6, c[0] + 6, c[1] + 6, 0)
        box(56, 70, 144, 142)
        box(62, 92, 90, 112, 0); box(110, 92, 138, 112, 0)             # two eyes
        box(96, 70, 104, 142, 0)                                       # the bridge down the middle
        box(72, 124, 92, 130, 0); box(108, 124, 128, 130, 0)
        box(95, 44, 105, 64); box(86, 38, 114, 46)
    a = drawn(n, n, draw, blur=0.9)
    save("stamp", (206, 116, 30), a * np.clip(0.55 + 0.75 * cloud(n, n), 0, 0.95))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for make in (shadow, patch, dust, crack, cross, stamp):
        make()
    print("signs' marks written to", os.path.normpath(OUT))
