"""The pickup's instrument cluster face: the printed dials behind the steering wheel.

Run:  python Tools/Art/generate_car_dials.py  → Assets/_Game/Art/Textures/Covers/car_dials.png (2048 x 512)

The sheet covers the gauge face of Tools/Blender/car.py (PrintGauges, GAUGE_W x GAUGE_H = 0.42 x 0.105 m, u to the
driver's right): from left to right the fuel gauge, the tachometer, the speedometer and the temperature gauge, the two
big ones 9.5 cm across, the small ones 6 cm (car.py DIALS reads the same centres). Black faces with pale ticks and
figures, red needles at rest (idle revs, standing still, three quarters of a tank, warm), the warning symbols dim
between them: the face is backlit in the game (its emission is the same picture, dim). Deterministic.
"""
import math
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Textures", "Covers", "car_dials.png")
FONTS = os.path.join(ROOT, "Assets", "_Game", "Art", "Fonts")
W, H = 2048, 512
SS = 2                      # drawn at twice the size, then reduced: smooth edges
GAUGE_W = 0.42              # metres across the sheet (car.py)
PX = W / GAUGE_W            # pixels per metre
# (u along the sheet, radius in metres, kind): car.py DIALS
DIALS = ((0.119, 0.030, "fuel"), (0.357, 0.0475, "tach"), (0.643, 0.0475, "speed"), (0.881, 0.030, "temp"))

PANEL = (30, 30, 33)
FACE = (12, 12, 14)
INK = (236, 232, 218)
DIM = (150, 148, 140)
RED = (214, 52, 34)
AMBER = (150, 104, 30)


def font(name, size):
    return ImageFont.truetype(os.path.join(FONTS, name), int(size * SS))


def polar(cx, cy, r, deg):
    a = math.radians(deg)
    return cx + r * math.cos(a), cy - r * math.sin(a)


def tick(d, cx, cy, r0, r1, deg, width, fill):
    d.line((*polar(cx, cy, r0, deg), *polar(cx, cy, r1, deg)), fill=fill, width=int(width * SS))


def needle(d, cx, cy, r, deg):
    """A tapered red needle from behind the centre to near the ticks, its hub cap over it."""
    tip = polar(cx, cy, r, deg)
    tail = polar(cx, cy, -0.22 * r, deg)
    side = 0.035 * r
    left = polar(tail[0], tail[1], side, deg + 90)
    right = polar(tail[0], tail[1], side, deg - 90)
    d.polygon((tip, left, right), fill=RED)
    cap = 0.1 * r
    d.ellipse((cx - cap, cy - cap, cx + cap, cy + cap), fill=(40, 40, 44), outline=(90, 90, 94), width=int(2 * SS))


def face(d, cx, cy, r):
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=FACE)
    d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=(60, 60, 64), width=int(3 * SS))


def sweep_dial(d, cx, cy, r, top, step, minor, label, value, red_from=None, scale=1):
    """A big dial: 270 degrees from the lower left to the lower right, figures every `step`."""
    face(d, cx, cy, r)
    a0, a1 = 225.0, -45.0
    span = a1 - a0

    def angle(v):
        return a0 + span * v / top

    if red_from is not None:
        for k in range(60):
            v = red_from + (top - red_from) * k / 59
            tick(d, cx, cy, 0.80 * r, 0.9 * r, angle(v), 5, RED)
    v = 0.0
    while v <= top + 1e-6:
        major = abs(v / step - round(v / step)) < 1e-6
        tick(d, cx, cy, (0.76 if major else 0.83) * r, 0.92 * r, angle(v), 5 if major else 2.5,
             RED if red_from is not None and v >= red_from else INK)
        if major:
            x, y = polar(cx, cy, 0.6 * r, angle(v))
            d.text((x, y), f"{int(v * scale)}", font=font("PTSansNarrow-Bold.ttf", 34), fill=INK, anchor="mm")
        v += minor
    d.text((cx, cy + 0.42 * r), label, font=font("PTSans-Regular.ttf", 20), fill=DIM, anchor="mm")
    needle(d, cx, cy, 0.86 * r, angle(value))


def arc_dial(d, cx, cy, r, low, high, value, warn_high, symbol):
    """A small dial: a 100-degree arc over the top, two letters at its ends, its symbol under the hub."""
    face(d, cx, cy, r)
    a0, a1 = 140.0, 40.0
    for k in range(5):
        v = k / 4
        hot = (warn_high and v > 0.85) or (not warn_high and v < 0.15)
        tick(d, cx, cy, (0.62 if k % 2 == 0 else 0.7) * r, 0.86 * r, a0 + (a1 - a0) * v, 5, RED if hot else INK)
    for v, text in ((0.0, low), (1.0, high)):
        x, y = polar(cx, cy, 0.5 * r, a0 + (a1 - a0) * v)
        d.text((x, y + 0.08 * r), text, font=font("PTSansNarrow-Bold.ttf", 30), fill=INK, anchor="mm")
    symbol(d, cx, cy + 0.62 * r, 0.14 * r)
    needle(d, cx, cy + 0.25 * r, 0.72 * r, a0 + (a1 - a0) * value)


def pump(d, x, y, s):
    """A fuel pump: its body, a window, the hose curling out on the right."""
    d.rectangle((x - s, y - s, x + 0.4 * s, y + s), outline=DIM, width=int(3 * SS))
    d.rectangle((x - 0.7 * s, y - 0.7 * s, x + 0.1 * s, y - 0.2 * s), fill=DIM)
    d.line((x + 0.4 * s, y - 0.5 * s, x + 0.9 * s, y - 0.1 * s, x + 0.9 * s, y + 0.6 * s), fill=DIM, width=int(3 * SS))


def thermometer(d, x, y, s):
    d.line((x, y - s, x, y + 0.5 * s), fill=DIM, width=int(4 * SS))
    d.ellipse((x - 0.4 * s, y + 0.3 * s, x + 0.4 * s, y + 1.1 * s), fill=DIM)
    for k in range(3):
        d.line((x + 0.2 * s, y - 0.7 * s + k * 0.4 * s, x + 0.6 * s, y - 0.7 * s + k * 0.4 * s), fill=DIM, width=int(2 * SS))


def battery(d, x, y, s, fill):
    d.rectangle((x - s, y - 0.6 * s, x + s, y + 0.6 * s), outline=fill, width=int(3 * SS))
    for sx in (-0.55, 0.55):
        d.rectangle((x + sx * s - 0.15 * s, y - 0.85 * s, x + sx * s + 0.15 * s, y - 0.6 * s), fill=fill)


def oil(d, x, y, s, fill):
    d.polygon(((x - s, y), (x + 0.6 * s, y), (x + s, y - 0.5 * s), (x + 0.2 * s, y - 0.5 * s), (x - 0.4 * s, y - 0.8 * s), (x - s, y - 0.5 * s)), outline=fill)
    d.ellipse((x + 1.05 * s, y - 0.05 * s, x + 1.3 * s, y + 0.3 * s), fill=fill)


def main():
    img = Image.new("RGB", (W * SS, H * SS), PANEL)
    d = ImageDraw.Draw(img)
    cy = H * SS / 2
    # a faint frame round each pair of dials, as a moulded panel has
    for x0, x1 in ((0.03, 0.50), (0.50, 0.97)):
        d.rounded_rectangle((x0 * W * SS, 10 * SS, x1 * W * SS, (H - 10) * SS), radius=60 * SS, outline=(44, 44, 48), width=int(4 * SS))
    for u, radius, kind in DIALS:
        cx, r = u * W * SS, radius * PX * SS
        if kind == "tach":
            sweep_dial(d, cx, cy, r, 7.0, 1.0, 0.5, "×1000 r/min", 0.9, red_from=5.5)
        elif kind == "speed":
            sweep_dial(d, cx, cy, r, 140.0, 20.0, 10.0, "km/h", 0.0)
        elif kind == "fuel":
            arc_dial(d, cx, cy, r, "E", "F", 0.75, False, pump)
        else:
            arc_dial(d, cx, cy, r, "C", "H", 0.45, True, thermometer)
    # the warning symbols low between the big dials, dim, either side of the high beam's own lens (the model's EyeTell,
    # car.py TELL: 3.8 cm under the face's middle)
    low = cy + 0.038 / 0.105 * H * SS
    battery(d, 0.462 * W * SS, low, 14 * SS, (120, 40, 30))
    oil(d, 0.53 * W * SS, low + 6 * SS, 14 * SS, AMBER)
    img = img.resize((W, H), Image.LANCZOS)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    img.save(OUT, optimize=True)
    print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
