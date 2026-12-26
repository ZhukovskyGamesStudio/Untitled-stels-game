"""The trousers painted, each its own cloth and its own wear."""
import numpy as np

import patterns
from cloths import BELT, BODY, BUCKLE, CABLE, DUST, GREASE, Cloth, ribs, seam, thread
from maths import bump, step
from texel import hexed, noise, stitches


# --------------------------------------------------------------------------- shared

def places(c):
    """Where trousers wear: (the thighs' front, the knees, the seat)."""
    z, front = c.z, c.side < 0
    return (bump(c.round, 0.75) * step(z, 0.50, 0.62) * (1 - step(z, 0.86, 0.97)) * front, bump(z - 0.535, 0.075) * bump(c.round, 0.85) * front,
            bump(z - 0.86, 0.07) * bump(np.abs(c.x) - 0.09, 0.05) * ~front)


def ground(w, c, much=1.0, colour="453a2e"):
    """Mud from the ground up, dust on the knees and the seat."""
    s, z = w.s, w.at[:, 2]
    _, knee, seat = places(c)
    splash = noise(w.at, 0.030, w.seed + 60, 5, 0.7)
    s.paint(w.k * np.clip(much * step(0.36 - z, 0, 0.30) * (0.35 + 0.75 * splash), 0, 0.55), DUST * 0.85, 0.1)
    s.paint(w.k * np.clip(much * step(0.17 - z, 0, 0.09) * (0.10 + 0.8 * splash), 0, 0.55), hexed(colour), 0.12)
    s.paint(w.k * np.clip(much * (knee * 0.7 + 0.35 * seat + 0.10) * (0.35 + 0.8 * noise(w.at, 0.05, w.seed + 61, 5, 0.6)), 0, 0.50), DUST, 0.1)


def made(w, c, colour, sides=(), rows=(0.0022, 0.0078), long=0.0034):
    """The seams of all trousers: the legs' sides, the seat, the fly, the waistband."""
    z = c.z
    w.sewn(c.out_seam, z, z < 1.0, sides, colour, 0.0012, long, seed=70)
    w.sewn(c.in_seam, z, z < patterns.CROTCH, rows, colour, 0.0010, long, seed=71)
    w.sewn(c.rise, z, c.side > 0, rows, colour, 0.0012, long, seed=72)
    w.sewn(np.where(c.side < 0, c.x, 0.05), z, z > patterns.CROTCH - 0.01, (0.0022,), colour, 0.0012, long, seed=73)
    fly = np.where(c.side < 0, np.where(z > 0.925, c.x - 0.036, np.hypot(c.x - 0.004, z - 0.925) - 0.032), 0.05)
    thread(w.s, w.out * (c.x > 0) * (z < patterns.WAIST - 0.042) * (z > 0.89) * stitches(fly, z, 0.0, long, 0.0010, 0.0008), colour)
    w.patch(-c.waist, np.abs(c.waist) < 0.05, 0.0011, (-0.0022,), c.u * 2.1, colour, 0.35)


def slanted(w, c, colour, shade=0.60):
    """A slanted front pocket: its mouth's edge hemmed, a little open."""
    d = c.slant
    on = (w.out & (np.abs(d) < 0.03)).astype(float)
    on *= step(c.z, 0.846, 0.885)
    w.s.height += 0.0014 * on * step(-d, -0.0004, 0.0006) * (1 - step(-d, 0.010, 0.028))
    w.s.shade(1 - shade * on * step(d, 0, 0.0008) * (1 - step(d, 0.0014, 0.0050)))
    for r in (-0.0025, -0.0080):
        thread(w.s, on * stitches(d, c.z, r), colour)
    w.s.paint(0.40 * on * bump(d + 0.006, 0.008) * (0.6 + 0.5 * w.mid), GREASE, 0.24)


def leather(s, colour, seed):
    """A belt and its buckle; the loops over it are the trousers' own (their colour is laid before)."""
    k, x, y = s.piece == BELT, s.cut[:, 0], s.cut[:, 1]
    mid, grain = noise(s.co, 0.014, seed, 4, 0.65), np.abs(noise(s.co, 0.0016, seed + 1, 3, 0.6))
    s.paint(k, hexed(colour) * (1 + 0.18 * mid)[:, None], 0.42, 0.0)
    s.height -= k * 0.00008 * (1 - step(grain, 0.0, 0.2))
    s.paint(k * 0.55 * bump(np.abs(y) - 1.0, 0.16) * (0.6 + 0.5 * mid), hexed("8a6c4d"), 0.3)
    s.shade(1 - 0.4 * k * bump(np.abs(y) - 0.78, 0.05))
    for a in (-0.055, -0.030, 0.030, 0.055, 0.080):
        s.paint(k * (1 - step(np.hypot(x - a, y * 0.015), 0.0018, 0.0024)), hexed("0c0a08"), 0.15)
    s.shade(1 - 0.35 * k * bump(np.abs(x - 0.030) - 0.012, 0.0020))                                                       # (bent there for years)
    k, metal = s.piece == BUCKLE, s.cut[:, 2] < 1.5
    s.paint(k & metal, hexed("8d8a82") * (1 + 0.15 * mid)[:, None], 0.52, 1.0)
    s.paint((k & metal) * step(mid + noise(s.co, 0.05, seed + 2), 0.5, 1.2) * 0.7, hexed("4c3523"), 0.15, 0.0)


def loops(s, colour):
    s.paint((s.piece == BUCKLE) & (s.cut[:, 2] >= 1.5), hexed(colour) * (1 + 0.12 * noise(s.co, 0.0014, 77, 2))[:, None], 0.18, 0.0)


# --------------------------------------------------------------------------- denim

def denim(s, c, base, pale, torn=True, mud=1.0):
    """Twill faded where a wearer fades it, its seams roped, its hems chewed; `torn`: a hole at one knee, a patch on the other."""
    inside = s.inner > 0.5
    at, z = s.co, c.z
    flat = np.stack([c.u + np.where(c.x > 0, 1.0, 0) + np.where(c.side > 0, 2.0, 0), z], 1)
    big = noise(at, 0.14, 61, 4)
    worn = np.clip(s.crest / 0.0040, -1, 1)
    s.colour[:] = hexed(base)
    s.smooth[:] = 0.17
    s.shade(1 + 0.10 * big)
    # the wash: thighs, knees and the seat pale, and every crest
    thigh = bump(c.round, 0.75) * step(z, 0.50, 0.62) * (1 - step(z, 0.86, 0.97)) * (c.side < 0)
    knee = bump(z - 0.545, 0.075) * bump(c.round, 0.85) * (c.side < 0)
    seat = bump(z - 0.86, 0.07) * bump(np.abs(c.x) - 0.09, 0.05) * (c.side > 0)
    calf = 0.35 * (c.side > 0) * bump(z - 0.33, 0.12)
    fade = np.clip(0.52 * thigh + 0.62 * knee + 0.5 * seat + calf + 0.10 * big, 0, 1)
    s.paint(fade * 0.85, hexed(pale))
    s.paint(0.42 * np.clip(worn, 0, 1) * (0.55 + 0.45 * noise(flat, (0.004, 0.012), 62, 2)), hexed("93a1b2"))
    s.shade(1 - 0.24 * np.clip(-worn, 0, 1))
    # whiskers fanned from the crotch
    fan = np.arctan2(z - 0.90, np.abs(c.x) - 0.005)
    ray = np.hypot(z - 0.90, np.abs(c.x) - 0.005)
    s.paint(0.30 * (c.side < 0) * bump(ray - 0.075, 0.045) * step(np.sin(fan * 11 + 1.5 * noise(at, 0.05, 63)), 0.3, 0.95), hexed("93a1b2"))
    # the weave: slubs down the warp, the twill's slant
    slub = noise(flat, (0.0011, 0.030), 64, 3, 0.7)
    fine = noise(flat, (0.0010, 0.0030), 65, 2, 0.8)
    twill = np.sin((flat[:, 0] * 0.87 + flat[:, 1] * 0.5) * 2 * np.pi / 0.0021)
    s.shade(1 + (0.13 * slub + 0.10 * fine + 0.035 * twill) * (0.8 + 0.5 * fade))
    s.height += 0.00012 * fine + 0.00006 * slub + 0.00004 * twill
    # seams
    tan = hexed("a5743c")
    rows = [(c.out_seam, z, z < 1.0, (), True), (c.in_seam, z, z < patterns.CROTCH, (0.0022, 0.0078), False), (c.rise, z, c.side > 0, (0.0022, 0.0078), False),
            (np.where(c.side < 0, c.x, 0.05), z, (z > patterns.CROTCH - 0.01), (0.0022, 0.0075), False)]
    for i, (d, run, on, needle, rails) in enumerate(rows):
        on = (on & (np.abs(d) < 0.04)).astype(float)
        seam(s, d, run, on, 0.0012, 0.0015, 0.0006, seed=70 + i)
        if rails:                                                         # (the allowances pressed through: a pale ladder both sides)
            rung = 0.55 + 0.45 * noise(np.stack([run, d * 0.4], 1), 0.007, 71, 2)
            s.paint(0.28 * on * (bump(np.abs(d) - 0.0075, 0.0022)) * rung, hexed("8494a8"))
            s.height += 0.0005 * on * bump(np.abs(d) - 0.006, 0.004)
        else:
            s.paint(0.30 * on * bump(d - 0.005, 0.004) * (0.5 + 0.5 * noise(np.stack([run, d * 0.4], 1), 0.008, 72, 2)), hexed("9aa7b6"))
            s.height += 0.0005 * on * bump(d - 0.005, 0.005)
        for r in needle:
            thread(s, on * stitches(d, run, r, 0.0036, 0.0010, 0.0008), tan)
    # pockets
    for d, on, needle in ((c.back_pocket, c.side > 0, (-0.0025, -0.0085)), (c.front_pocket, c.side < 0, (0.0025, 0.0085))):
        on = (on & (np.abs(d) < 0.04) & (z < patterns.WAIST - 0.04)).astype(float)
        sign = -1 if needle[0] < 0 else 1
        s.height += 0.0014 * on * step(sign * d, -0.0004, 0.0006)
        s.shade(1 - 0.45 * on * bump(sign * d + 0.0012, 0.0014))
        s.paint(0.40 * on * bump(d - needle[0] * 0.3, 0.0022) * (0.6 + 0.4 * noise(at, 0.006, 73, 2)), hexed("a5b0bd"))
        for r in needle:
            thread(s, on * stitches(d, np.where(np.abs(c.x - 0.088) > 0.055, z, c.x), r, 0.0036, 0.0010, 0.0008), tan)
    # the hem: turned up twice, roped by the wash, chewed at the heel
    h = c.hem
    rope = np.sin((c.u * 1.0 + h * 0.7) * 2 * np.pi / 0.013 + 1.2 * noise(flat, 0.02, 74))
    s.height += (0.0008 * (1 - step(h, 0.0115, 0.0125)) + 0.0003 * (1 - step(h, 0.010, 0.013)) * rope) * ~inside
    s.shade(1 - 0.25 * bump(h - 0.0135, 0.0014) * ~inside)
    s.paint(0.30 * (1 - step(h, 0.009, 0.012)) * step(rope, -0.2, 0.8) * ~inside, hexed("8794a6"))
    thread(s, stitches(h, c.u, 0.0100, 0.0036, 0.0010, 0.0008), tan)
    fray = np.clip(1.2 - h / 0.006 + 0.9 * noise(flat, (0.0012, 0.004), 75, 2), 0, 1) * (~inside)
    s.paint(0.65 * fray * (0.45 + 0.55 * (c.side > 0)), hexed("b3b3ac"))
    if torn:
        mended(s, c, z, inside, flat, big, fine, worn)
    # dirt: mud from the ground up, dust on the knees and the seat, oily fingers on the thighs
    splash = noise(at, 0.030, 83, 5, 0.7)
    s.paint(np.clip(step(0.36 - z, 0, 0.30) * (0.35 + 0.75 * splash), 0, 0.55) * mud, DUST * 0.85, 0.1)
    s.paint(np.clip(step(0.17 - z, 0, 0.09) * (0.10 + 0.8 * splash), 0, 0.55) * mud, hexed("453a2e"), 0.12)
    s.paint(np.clip((knee * 0.7 + 0.35 * seat + 0.10) * (0.35 + 0.8 * noise(at, 0.05, 84, 5, 0.6)), 0, 0.50), DUST, 0.1)
    wiped = np.clip(noise(np.stack([c.u, z * 0.45], 1), 0.030, 85, 4) - 0.25, 0, 1) * bump(z - 0.78, 0.08) * (c.side < 0)
    s.paint(0.50 * wiped, GREASE, 0.28)
    s.shade(np.where(inside, 0.55, 1.0))


def mended(s, c, z, inside, flat, big, fine, worn):
    """His right knee torn across, the white weft holding; the left under a patch from other jeans."""
    a = c.round * 0.075
    front = (c.side < 0) & ~inside
    across = z - 0.560 + 2.0 * a ** 2
    b = across + 0.0016 * noise(np.stack([a, a * 0], 1), 0.014, 76, 2)
    r = front & (c.x < 0)
    half = 0.0150 * np.sqrt(np.clip(1 - (a / 0.043) ** 2, 0, 1)) * (1 + 0.22 * noise(np.stack([a, np.sign(b) * 0.05], 1), 0.013, 77, 2))
    hole = r * (np.abs(a) < 0.043) * step(half - np.abs(b), -0.0004, 0.0008)
    # (a thermal's dark cloth behind it — his skin would have to be the player's own tone —, and white threads across, slack and broken)
    sag = across + 0.0022 * np.cos(np.clip(a / 0.043, -1, 1) * np.pi / 2) + 0.0005 * noise(np.stack([a, across * 6], 1), 0.020, 79, 2)
    row = np.floor(sag / 0.0026)
    whole = (np.sin(row * 12.9898) * 43758.5453) % 1
    weft = (1 - step(np.abs((sag / 0.0026) % 1 - 0.5), 0.10, 0.24)) * np.where(whole > 0.80, 0.0, np.where(whole < 0.55, 1.0, np.where(whole > 0.67, a, -a) < -0.012))
    s.paint(hole, hexed("55504a") * (1 + 0.10 * big + 0.12 * fine)[:, None], 0.12)
    s.shade(1 - hole * (0.12 + 0.55 * (1 - step(half - np.abs(b), 0.0005, 0.0070))))
    s.paint(hole * weft, hexed("d2d1ca") * (0.85 + 0.15 * fine)[:, None], 0.15)
    s.height -= hole * (0.0014 - 0.0005 * weft)
    lip = r * bump((np.abs(b) - half) / 0.0045, 1.0) * (np.abs(a) < 0.050) * (1 - hole)
    s.paint(0.85 * lip * (0.55 + 0.45 * noise(flat, (0.0012, 0.004), 80, 2)), hexed("c0c2bf"))
    s.height += 0.0006 * lip
    s.paint(0.45 * r * bump(b, 0.030) * bump(a, 0.050) * (1 - hole) * (0.5 + 0.5 * fine), hexed("aab4be"))
    r = (front & (c.x > 0)).astype(float)
    b = z - 0.548
    d = patterns.polygon(a + 0.05 * b + 0.0015 * np.sin(b * 80), b + 0.0018 * np.sin(a * 75), ((-0.047, -0.049), (0.041, -0.061), (0.050, 0.046), (-0.006, 0.058), (-0.049, 0.050)))
    patch = r * (1 - step(d, -0.0005, 0.0006))
    s.paint(patch, hexed("262f42") * (1 + 0.14 * noise(flat, (0.030, 0.0011), 81, 3, 0.7) + 0.10 * fine + 0.12 * big)[:, None], 0.18)
    s.paint(patch * 0.40 * np.clip(worn + 0.35, 0, 1) * bump(a, 0.05), hexed("6e7f95"))
    s.height += 0.0013 * patch
    s.shade(1 - 0.5 * r * step(d, 0, 0.0008) * (1 - step(d, 0.001, 0.004)))
    s.paint(0.7 * r * bump(d + 0.0012, 0.0013) * (0.5 + 0.5 * noise(flat, 0.0025, 82, 2)), hexed("a9adab"))
    run = np.where(np.abs(np.abs(a) - 0.048) < np.abs(np.abs(b) - 0.056), b, a)
    for at_, q in ((-0.0045, 0.0),):
        thread(s, r * stitches(d + 0.0006 * noise(flat, 0.012, 86, 2), run + q, at_, 0.0036, 0.0013, 0.0008) * step(noise(flat, 0.018, 87, 2), -0.8, -0.5), hexed("8f8468"), 0.0005)


def jeans(s):
    c = patterns.Jeans(s.cut)
    denim(s, c, "35415a", "7688a0")


def flares(s):
    """Black denim gone brown-grey, a run of vine stitched up one leg by somebody with time on their hands."""
    c = patterns.Flares(s.cut)
    denim(s, c, "26262b", "5f6066", torn=False, mud=1.25)
    out, z = s.inner < 0.5, c.z
    leg = out & (c.x > 0) & c.outer
    a = (c.round - 1.15) * 0.075
    stem = a - 0.016 * np.sin(z * 26)
    on = leg * step(z, 0.10, 0.12) * (1 - step(z, 0.47, 0.50))
    vine = on * (1 - step(np.abs(stem), 0.0011, 0.0018))
    cell = np.round(z / 0.034)
    side = np.where(cell % 2 == 0, 1.0, -1.0)
    dz = z - cell * 0.034
    x = a - 0.016 * np.sin(cell * 0.034 * 26) - side * 0.012
    q, r = x * 0.8 + side * dz * 0.6, -side * x * 0.6 + dz * 0.8
    leaf_ = on * (1 - step(np.hypot(q / 0.0105, r / 0.0046), 0.92, 1.04))
    floss = np.abs(np.sin((q * 0.5 + r) * np.pi / 0.0011))
    s.paint(vine, hexed("6f7a55"), 0.25)
    s.paint(leaf_, np.where((cell % 3 == 0)[:, None], hexed("9a4b38"), hexed("7d8a5e")) * (0.75 + 0.35 * floss)[:, None], 0.28)
    s.height += 0.0008 * np.maximum(vine, leaf_) * (0.7 + 0.3 * floss)


# --------------------------------------------------------------------------- the others

def slacks(s):
    """Wool office trousers: charcoal, what is left of a crease, shiny at the seat and the knees."""
    c = patterns.Slacks(s.cut)
    w = Cloth(s, s.piece == BODY, c, seed=800)
    dark = hexed("1f2023")
    w.wash("3b3a3d", "68666a", 0.20, 0.30, 0.45, 0.36)
    w.weave(0.0010, 0.0050, 0.10, 0.00005)
    s.shade(1 + 0.10 * w.k * step(w.noise((0.0009, 0.0009), 805, 2, 0.8), 0.7, 1.1))
    thigh, knee, seat = places(c)
    s.paint(w.out * np.clip(0.30 * thigh + 0.45 * knee + 0.45 * seat, 0, 0.6), hexed("605e62"), 0.38)
    s.height += 0.0010 * w.out * bump(c.crease, 0.0022) * step(c.z, 0.12, 0.2)
    s.paint(0.35 * w.out * bump(c.crease, 0.0016) * (0.5 + 0.5 * w.mid), hexed("7c7a7e"))
    made(w, c, dark, rows=())
    slanted(w, c, dark, 0.65)
    w.patch(c.welt, c.welt < 0.02, 0.0010, (), c.x, dark, 0.6)
    s.shade(1 - 0.7 * w.out * (c.welt < 0) * bump(c.z - 0.915, 0.0010))
    w.button(np.abs(c.x) - 0.088, c.z - 0.900, "1b1a1a", 0.0062, on=c.side > 0)
    s.shade(1 - 0.30 * w.out * bump(c.hem - 0.030, 0.0010))
    w.creases(0.0006, 0.4 + 0.6 * np.clip(knee + seat + bump(c.z - 0.86, 0.06), 0, 1))
    ground(w, c, 0.55)
    w.spill(c.x + 0.10, (c.z - 0.70) * 0.7, 0.028, 0.35, on=c.side < 0)
    s.shade(np.where(w.inside & w.k, 0.5, 1.0))
    loops(s, "3b3a3d")
    leather(s, "2c1d14", 850)


def cargo(s):
    """Ripstop work trousers: khaki gone grey, doubled knees, bellows pockets, oil, a burn; a patch cable in a pocket."""
    c = patterns.Cargo(s.cut)
    w = Cloth(s, s.piece == BODY, c, seed=900)
    sand = hexed("8a8063")
    w.wash("544d3b", "857d66", 0.17, 0.45, 0.60, 0.40)
    w.weave(0.0011, 0.0026, 0.06, 0.00006)
    for p in (w.flat[:, 0], w.flat[:, 1]):                                 # (ripstop: a thicker thread every six millimetres)
        t = np.abs((p / 0.0060) % 1 - 0.5) * 0.0060
        s.height += 0.00016 * w.k * bump(t, 0.0006)
        s.shade(1 + 0.08 * w.k * bump(t, 0.0007))
    made(w, c, sand, (0.0022, 0.0078))
    slanted(w, c, sand)
    # the knees doubled, worn pale and black with kneeling
    w.patch(c.knee, c.knee < 0.03, 0.0012, (-0.0025, -0.0085), c.round * 0.075 + c.z, sand, 0.5)
    pad = w.out * (c.knee < 0)
    s.paint(pad * 0.35, hexed("6b634f"), 0.16)
    s.paint(pad * np.clip(bump(c.z - 0.500, 0.055) * bump(c.round, 0.55) * (0.6 + 0.6 * w.mid), 0, 0.65), hexed("35302a"), 0.18)
    # the thighs' pockets and their flaps
    x, d = (c.round - 1.62) * 0.082, c.thigh
    w.patch(d, d < 0.03, 0.0008, (-0.0022, -0.0080), np.where(np.abs(np.abs(x) - 0.074) < 0.012, c.z, x), sand, 0.6)
    s.shade(1 - 0.30 * w.out * (d < 0) * bump(x, 0.0016) * (c.z < 0.68))                                               # (a pleat down its middle)
    e = np.where(d < 0.002, 0.684 - c.z, 0.05)
    near = (w.out & (d < 0.002)).astype(float)
    s.shade(1 - 0.60 * near * step(e, 0, 0.0008) * (1 - step(e, 0.0015, 0.0075)))
    s.shade(1 + 0.25 * near * bump(e + 0.0010, 0.0010))
    thread(s, near * stitches(-e, x, 0.0050), sand)
    for a in (-0.045, 0.045):
        w.button(x - a, c.z - 0.698, "3c3a34", 0.0060, 0, 0.8, 0.45, on=d < 0)
    w.patch(c.back_pocket, c.back_pocket < 0.03, 0.0012, (-0.0022, -0.0080), np.where(np.abs(np.abs(c.x) - 0.088) > 0.052, c.z, c.x), sand, 0.55)
    channel = np.where(c.hem < 0.05, c.hem - 0.020, 1.0)
    w.sewn(channel, c.u, channel < 0.5, (0.0,), sand, 0.0005, seed=74)
    oil = noise(w.at, 0.045, 921, 4, 0.6)
    s.paint(w.out * np.clip(step(oil, 0.55, 0.95) * step(c.z, 0.45, 0.60) * (1 - step(c.z, 0.85, 0.95)) * 0.38, 0, 0.4), GREASE, 0.30)
    w.creases(0.0008, 0.7)
    w.spill(c.x + 0.10, (c.z - 0.76) * 0.7, 0.034, 0.45, on=c.side < 0)
    ground(w, c, 1.15)
    s.shade(np.where(w.inside & w.k, 0.5, 1.0))
    loops(s, "544d3b")
    leather(s, "3a2a1c", 950)
    # the cable (neutral: the game lays the team's colour over it)
    k = s.piece == CABLE
    s.paint(k, hexed("b4b1aa") * (1 + 0.10 * noise(s.co, 0.02, 960, 4))[:, None], 0.42, 0.0)
    s.paint(k * np.clip(0.45 * noise(s.co, 0.03, 961, 4), 0, 0.45), hexed("5c564b"), 0.25)


def wide(s):
    """Wide corduroys: tobacco brown, the cords gone flat at the knees and the seat, hems trodden to rags."""
    c = patterns.Wide(s.cut)
    w = Cloth(s, s.piece == BODY, c, seed=1000)
    dark = hexed("3a2418")
    w.wash("60412c", "8f7257", 0.12, 0.35, 0.50, 0.36)
    thigh, knee, seat = places(c)
    bald = np.clip(0.9 * knee + 0.8 * seat + 0.3 * thigh + 0.25 * w.mid, 0, 1)
    t = np.abs(np.cos(np.pi * w.flat[:, 0] / 0.0040))
    s.height += 0.0010 * w.k * t ** 0.6 * (1 - 0.65 * bald)
    s.shade(1 - 0.45 * w.k * (1 - step(t, 0.05, 0.60)) * (1 - 0.6 * bald))
    pile = w.noise((0.0012, 0.010), 1005, 3, 0.7)
    s.shade(1 + 0.14 * w.k * pile)
    s.paint(w.out * 0.45 * bald, hexed("94795e"), 0.2)
    made(w, c, dark, rows=(0.0025,))
    slanted(w, c, dark)
    w.patch(c.back_pocket, c.back_pocket < 0.03, 0.0014, (-0.0025,), np.where(np.abs(np.abs(c.x) - 0.088) > 0.052, c.z, c.x), dark, 0.55)
    s.shade(1 - 0.30 * w.out * bump(c.hem - 0.026, 0.0012))
    ground(w, c, 1.35)
    rag = np.clip(1.3 - c.hem / 0.012 + 0.9 * w.noise((0.0012, 0.004), 1010, 2), 0, 1) * w.out * (0.35 + 0.65 * (c.side > 0))
    s.paint(0.75 * rag, hexed("2f251b"), 0.12)
    s.shade(np.where(w.inside & w.k, 0.5, 1.0))


def joggers(s):
    """Grey marl joggers: pilled, bagged at the knees and rubbed thin there; ribs at the ankles, a cord at the waist."""
    c = patterns.Joggers(s.cut)
    w = Cloth(s, s.piece == BODY, c, seed=1100)
    dark = hexed("45464a")
    w.wash("5f6166", "8b8c8f", 0.12, 0.40, 0.45, 0.34)
    marl = w.noise((0.0014, 0.0050), 1105, 3, 0.8)
    s.shade(1 + 0.20 * w.k * marl * w.lie)
    s.height += 0.00010 * w.k * marl
    cuff = step(c.CUFF - c.hem, -0.001, 0.001)
    band = step(c.waist, -0.001, 0.001)
    ribs(s, w.k * np.maximum(cuff, band), np.where(cuff > 0.5, c.round * 0.045, c.u * 2.1), 0.0043, 0.0009)
    thigh, knee, seat = places(c)
    w.pills(np.clip(thigh * 0.5 + seat + bump(c.in_seam, 0.05) + 0.25, 0, 1), 0.65)
    made(w, c, dark, (0.003,), (0.003,))
    w.sewn(c.hem - c.CUFF, c.round * 0.05, c.z < 0.3, (0.003,), dark, seed=75)
    slanted(w, c, dark)
    for sd in (-1, 1):                                                    # (the waist's cord hanging out)
        x = c.x - sd * (0.012 + 0.10 * np.clip(0.985 - c.z, 0, 0.2)) - 0.003 * np.sin(c.z * 60)
        on = w.out * (c.side < 0) * (c.z < 0.985) * (c.z > (0.885 if sd > 0 else 0.905))
        cord = on * (1 - step(np.abs(x), 0.0026, 0.0032))
        s.shade(1 - 0.5 * on * bump(np.abs(x) - 0.0036, 0.0012))
        s.paint(cord, hexed("a8a49a"), 0.2)
        s.height += 0.0026 * cord * np.sqrt(np.clip(1 - (x / 0.0032) ** 2, 0, 1))
    s.shade(1 - 0.25 * w.out * bump(c.z - 0.50, 0.03) * bump(c.round, 0.7))
    worn = bump(np.abs(c.x) - 0.105, 0.050) * bump(c.z - 0.52, 0.075) + 0.6 * bump(np.abs(c.x) - 0.10, 0.045) * bump(c.z - 0.73, 0.10)     # (knees and thighs rubbed thin)
    s.paint(w.out * (c.side < 0) * np.clip(worn * (0.55 + 0.35 * w.mid + 0.25 * marl), 0, 0.6), hexed("a3a3a2"))
    ground(w, c, 0.9)
    s.shade(np.where(w.inside & w.k, 0.5, 1.0))
