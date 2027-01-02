"""What the minibus's fittings are made of: worn procedural materials, baked onto its game meshes. All of them have driven the same roads: the road's
dust climbs from the sills, lies on what looks up and packs into the corners, so the fittings and the painted sheet are dirty alike."""
import math

import bpy

from items.stuff import Worn
from linus.stuff import Tree

DUST, MUD = (0.172, 0.138, 0.092), (0.058, 0.042, 0.027)
RUST, RUST_DARK = (0.170, 0.062, 0.021), (0.050, 0.021, 0.011)


def road(t, c, r, m, much=1.0, low=True, runs=1.0, ledge=0.22):
    """The road's dirt over a colour, a roughness and a metalness: a film of dust, thicker the lower it is (`low`), on what looks up and in the
    corners, washed through by rain (`runs`: how plainly it ran down); dried splashes low down. `ledge`: how thick it lies on what looks
    up. Returns them and how much of it lies there."""
    s = t.node("SeparateXYZ")
    t.put(t.at, s.inputs[0])
    wash = t.ramp(t.noise(26, 4, 0.55, (1, 1, 0.07)), 0.30, 0.70)
    patch = t.noise(3.2, 5)
    up = t.math("MULTIPLY", t.upward(), t.ramp(patch, 0.34, 0.66, 0.03, ledge))
    f = t.math("ADD", up, t.math("MULTIPLY", t.hollow(0.045), 0.42))
    spots = t.ramp(t.noise(75, 5, 0.6), 0.66, 0.70)
    if low:
        high = t.math("ADD", s.outputs[2], t.math("MULTIPLY", patch, 0.5, False), False)
        f = t.math("ADD", f, t.math("MULTIPLY", t.ramp(high, 1.25, 0.55), t.ramp(wash, 0, 1, 0.185 - 0.135 * runs, 0.185 + 0.135 * runs)))
        spots = t.math("MULTIPLY", spots, t.ramp(high, 1.05, 0.60))
    f = t.math("MULTIPLY", f, much)
    c = t.mix(f, c, t.mix(t.ramp(t.noise(11, 6, 0.6), 0.34, 0.68), DUST, tuple(x * 0.66 for x in DUST)))
    spots = t.math("MULTIPLY", spots, 0.75 * min(1.0, much))
    c = t.mix(spots, c, MUD)
    f = t.math("MAXIMUM", f, spots)
    r = t.math("ADD", r, t.math("MULTIPLY", f, 0.50))
    return c, r, t.math("SUBTRACT", m, t.math("MULTIPLY", f, 0.9))


def hard(name, base, rough, metal=0.0, under=None, edge=0.8, bare=0.0, rust=0.0, fade=0.0, grain=0.0, dirt=1.0, low=True, pits=0.0, bump=0.25, runs=1.0, prints=()):
    """Plastic, paint, plated or bare metal. `under`: what its rubbed edges show (`bare`: metal); `fade`: how grey the sun made its upper faces;
    `grain`: a moulding's leathery face; `pits`: plating lifted in spots; `prints`: pictures on it, under its wear (items/stuff.py Worn.picture)."""
    t = Worn(name, base, rough) if prints else Tree(name)
    fine, big = t.noise(70), t.noise(7)
    c = t.mix(t.ramp(fine, 0.35, 0.7, 0.0, 0.28), base, tuple(x * 0.62 for x in base))
    for p in prints:
        picture, alpha = t.picture(p)
        c = t.mix(alpha, c, picture)
    if fade:
        pale = tuple(x * 0.5 + 0.055 for x in base)
        c = t.mix(t.math("MULTIPLY", t.math("ADD", t.upward(), 0.15), t.ramp(big, 0.30, 0.66, 0.25 * fade, fade)), c, pale)
    under = under or tuple(min(1, x * 2.2 + 0.05) for x in base)
    worn = t.math("MULTIPLY", t.math("MULTIPLY", t.edge(0.004), t.ramp(t.noise(38), 0.38, 0.56)), edge * 1.5)
    rub = t.math("MULTIPLY", t.ramp(t.noise(60, 3, 0.5, (0.06, 0.06, 1)), 0.66, 0.73, 0.0, 0.6 * edge), t.ramp(t.noise(4.5), 0.50, 0.62))
    worn = t.math("ADD", worn, rub)
    c = t.mix(worn, c, under)
    red = 0.0
    if rust or pits:
        red = t.math("ADD", t.math("MULTIPLY", worn, rust), t.ramp(t.noise(12, 10, 0.72), 0.67 - 0.17 * rust, 0.76 - 0.15 * rust))
        if pits:
            red = t.math("ADD", red, t.ramp(t.noise(130, 4, 0.6), 0.74 - 0.08 * pits, 0.78 - 0.08 * pits))
        c = t.mix(red, c, t.mix(t.ramp(fine, 0.38, 0.62), RUST_DARK, RUST))
    shine = metal if metal else t.math("MULTIPLY", worn, bare)
    shine = t.math("SUBTRACT", shine, red)
    r = t.ramp(fine, 0.3, 0.7, rough - 0.07, rough + 0.09)
    if rust or pits:
        r = t.math("ADD", r, t.math("MULTIPLY", red, 0.45))
    c, r, shine = road(t, c, r, shine, dirt, low, runs)
    h = t.math("SUBTRACT", t.math("MULTIPLY", fine, 0.35), t.math("MULTIPLY", worn, 0.5), False)
    if rust or pits:
        h = t.math("ADD", h, t.math("MULTIPLY", red, t.noise(150, 4), False), False)
    if grain:
        v = t.node("TexVoronoi", feature="SMOOTH_F1")
        v.inputs["Scale"].default_value = 420
        t.put(t.at, v.inputs["Vector"])
        h = t.math("ADD", h, t.math("MULTIPLY", v.outputs[0], grain, False), False)
    t.bump(h, 0.0011, bump)
    return t.set(Base_Color=c, Metallic=shine, Roughness=r)


def rubber(name="rubber", base=(0.016, 0.016, 0.017), dirt=0.8, low=True):
    """Window and tyre rubber: matt, gone grey, perished into fine cracks where it bends."""
    t = Tree(name)
    fine = t.noise(60)
    c = t.mix(t.ramp(t.noise(9), 0.32, 0.68, 0.0, 0.75), base, tuple(x * 1.1 + 0.022 for x in base))
    crack = t.node("TexVoronoi", feature="DISTANCE_TO_EDGE")
    crack.inputs["Scale"].default_value = 210
    t.put(t.at, crack.inputs["Vector"])
    gap = t.math("MULTIPLY", t.ramp(crack.outputs[0], 0.05, 0.01), t.ramp(t.noise(14), 0.52, 0.64))
    c = t.mix(t.math("MULTIPLY", gap, 0.8), c, (0.006, 0.006, 0.006))
    c = t.mix(t.math("MULTIPLY", t.edge(0.004), t.ramp(fine, 0.4, 0.6, 0.0, 0.5)), c, (0.075, 0.072, 0.066))
    c, r, _ = road(t, c, t.ramp(fine, 0.3, 0.7, 0.58, 0.76), 0.0, dirt, low)
    t.bump(t.math("SUBTRACT", t.math("MULTIPLY", fine, 0.4), gap, False), 0.0009, 0.35)
    return t.set(Base_Color=c, Roughness=r)


def lens(name, colour, rough=0.10):
    """A moulded lamp lens: clear where it is thin, its own colour deep in it, dusty in its ribs."""
    t = Tree(name)
    c = t.mix(t.hollow(0.012), colour, tuple(x * 0.42 for x in colour))
    c, r, _ = road(t, c, t.ramp(t.noise(50), 0.35, 0.7, rough, rough + 0.16), 0.0, 0.55)
    return t.set(Base_Color=c, Roughness=r)


def rgb(r, g, b):
    """A colour as one sees it in a picture (sRGB), in the renderer's light."""
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in (r, g, b))


GREEN, FADED, DONOR = rgb(0.345, 0.455, 0.305), rgb(0.470, 0.545, 0.405), rgb(0.300, 0.425, 0.318)
GUARD, CREAM, PRIMER, UNDER = rgb(0.160, 0.175, 0.160), rgb(0.79, 0.76, 0.63), rgb(0.600, 0.600, 0.550), rgb(0.47, 0.44, 0.40)      # (UNDER: the factory's coat under the green)
# dents: where (the middle in the van's square measures), how wide, how deep (+ in)
DENTS = [((-1.18, 2.62, 0.70), 0.15, 0.010), ((-1.18, 3.20, 1.08), 0.10, 0.006), ((1.18, 1.15, 0.66), 0.17, 0.012), ((1.18, 2.95, 1.55), 0.13, 0.006), ((0.62, 3.65, 0.62), 0.12, 0.009),
         ((-0.35, 3.65, 0.98), 0.07, 0.005), ((-0.62, -2.45, 1.08), 0.13, 0.007), ((1.18, -1.30, 0.98), 0.09, 0.005), ((-1.18, -0.95, 0.72), 0.10, 0.006), ((1.18, 0.05, 0.90), 0.08, 0.004),
         ((1.18, -2.30, 0.80), 0.17, 0.015), ((1.18, -0.20, 0.66), 0.19, 0.016), ((-1.18, 3.46, 0.92), 0.15, 0.015), ((-1.18, 1.52, 0.68), 0.22, 0.012), ((1.18, 3.40, 0.72), 0.12, 0.011),
         ((-0.55, 3.65, 0.72), 0.16, 0.011)]
CREASE = (1.18, -0.44, 1.05), (1.18, -0.16, 0.90)              # something long scraped the sliding door: from, to
# where water stands and the paint lets go: the windows' corners, the ribs' ends, the hinges, the gutter's joints: where, how wide, how badly
ROT = [((-1.18, 0.34, 1.238), 0.085, 0.60), ((-1.18, 1.88, 1.232), 0.105, 0.66), ((-1.18, 1.14, 1.240), 0.045, 0.52), ((-1.18, -0.74, 1.235), 0.060, 0.54), ((1.18, 0.32, 1.238), 0.095, 0.64),
       ((1.18, -0.66, 1.240), 0.045, 0.50), ((1.18, 0.50, 1.19), 0.055, 0.52), ((1.18, 3.38, 1.19), 0.090, 0.62), ((-1.18, 3.38, 1.19), 0.100, 0.64), ((-1.18, -1.88, 1.10), 0.050, 0.55),
       ((1.18, -1.88, 0.92), 0.060, 0.58), ((0.06, 3.65, 1.285), 0.080, 0.60), ((-0.97, 3.65, 1.29), 0.075, 0.60), ((0.98, 3.65, 1.62), 0.050, 0.55),
       ((-1.18, -0.85, 2.035), 0.16, 0.56), ((-1.18, 2.62, 2.035), 0.22, 0.60), ((1.18, 1.05, 2.035), 0.19, 0.58), ((1.18, 3.30, 2.035), 0.13, 0.60), ((0.48, 3.65, 2.05), 0.15, 0.56), ((-1.18, 0.95, 2.035), 0.07, 0.54)]
TEARS = [(0, 0.30, 0.020), (1, 0.42, 0.030), (4, 0.34, 0.026), (7, 0.24, 0.022), (8, 0.30, 0.026), (10, 0.20, 0.014), (11, 0.38, 0.022), (12, 0.26, 0.018), (15, 0.60, 0.050), (16, 0.46, 0.040), (17, 0.52, 0.034)]      # which of them run: how far down, how wide
GREASE = [((-1.18, -0.93, 1.13), 0.13), ((1.18, -0.93, 1.13), 0.13), ((1.18, -0.44, 1.05), 0.17), ((0.15, 3.65, 1.16), 0.15), ((-0.20, 3.65, 1.20), 0.12), ((0.0, -2.75, 1.0), 0.16)]


def enamel(arches, radius, belt, gutter, guard=0.855, name="enamel", seams=(), prints=()):
    """The body's paint. Laid on the van standing square (the vertices' attribute "flat"): green enamel gone chalky where the sun stands on it, two
    cream lines worn through, the dark stone guard below them, a sliding door of another van (attribute "donor"); then its years: dents, a primed
    repair, the ghost of a sign that was taken off, chips on what meets the road, scratches along it, rust from the edges where water stands, its runs,
    grease round the handles, the road's dirt. `arches`: the wheels' (y, z); `seams`: [(side, y)], where the body was cut and welded up, red lead
    brushed over the ground sheet; `prints`: what the crew sprayed on it (items/stuff.py Worn.picture)."""
    t = Worn(name, GREEN, 0.4)
    world = t.at
    flat = t.node("Attribute")
    flat.attribute_name = "flat"
    t.at = flat.outputs["Vector"]
    s = t.node("SeparateXYZ")
    t.put(t.at, s.inputs[0])
    x, y, z = s.outputs
    n = t.node("SeparateXYZ")
    t.put(t.node("NewGeometry").outputs["Normal"], n.inputs[0])
    add = lambda a, b, clamp=False: t.math("ADD", a, b, clamp)
    mul = lambda a, b: t.math("MULTIPLY", a, b)
    mul_ = lambda a, b: t.math("MULTIPLY", a, b, False)
    less = lambda a, b: t.math("SUBTRACT", a, b, False)

    def away(p, squash=(1, 1, 1)):
        """How far from a point (an axis squashed to 0 does not count)."""
        v = t.node("VectorMath", operation="SUBTRACT")
        t.put(t.at, v.inputs[0])
        v.inputs[1].default_value = p
        k = t.node("VectorMath", operation="MULTIPLY")
        t.t.links.new(v.outputs[0], k.inputs[0])
        k.inputs[1].default_value = squash
        d = t.node("VectorMath", operation="LENGTH")
        t.t.links.new(k.outputs[0], d.inputs[0])
        return d.outputs["Value"]

    def bell(p, wide, squash=(1, 1, 1)):
        return t.ramp(away(p, squash), wide, 0.0)

    big, mid, fine, tiny = t.noise(1.3, 5), t.noise(6.5, 8), t.noise(40, 8), t.noise(210, 4)
    # the enamel and its fading
    sun = add(mul(t.upward(), 0.75), t.ramp(z, 1.9, 2.6, 0.0, 0.25))
    fade = mul(add(t.ramp(sun, 0.15, 0.9), 0.14), t.ramp(add(mul(big, 0.65), mul(mid, 0.35)), 0.36, 0.64, 0.35, 1.0))
    c = t.mix(fade, GREEN, FADED)
    left_side, right_side, tail = t.math("LESS_THAN", x, -1.0), t.math("GREATER_THAN", x, 1.0), t.math("GREATER_THAN", y, 3.5)
    ghost = t.math("MAXIMUM", mul(left_side, t.ramp(add(away((-1.18, 2.33, 1.64), (0, 1, 1.9)), mul(mid, 0.03)), 0.306, 0.284)), mul(right_side, t.ramp(add(away((1.18, 2.02, 1.64), (0, 1, 1.9)), mul(mid, 0.03)), 0.366, 0.344)))
    c = t.mix(mul(ghost, t.ramp(big, 0.34, 0.62, 0.22, 0.70)), c, tuple(k * 0.80 for k in GREEN))
    r = add(add(t.ramp(fine, 0.3, 0.7, 0.24, 0.36), t.ramp(z, 1.0, 2.1, 0.0, 0.07)), mul(fade, 0.30))
    donor = t.attribute("donor")
    c = t.mix(donor, c, t.mix(t.ramp(mid, 0.35, 0.7, 0.0, 0.3), DONOR, tuple(k * 1.22 + 0.008 for k in DONOR)))
    r = less(r, mul(donor, 0.06))
    # the cream lines
    own = t.math("SUBTRACT", 1.0, donor)
    band = lambda lo, hi: mul(t.ramp(z, lo - 0.0012, lo + 0.0012), t.ramp(z, hi + 0.0012, hi - 0.0012))
    line = mul(t.math("MAXIMUM", band(0.928, 0.982), band(1.003, 1.015)), own)
    worn = t.noise(17, 12, 0.72, (1, 0.55, 1))
    worn = add(worn, mul(t.ramp(mid, 0.45, 0.70), 0.13))
    left = mul(line, t.ramp(worn, 0.625, 0.612))
    c = t.mix(mul(line, 0.5), c, tuple(k * 0.90 for k in GREEN))
    c = t.mix(mul(left, 0.94), c, t.mix(t.ramp(fine, 0.35, 0.7), CREAM, tuple(k * 0.74 for k in CREAM)))
    # the stone guard: lower at the front, where the bumper is
    top = t.ramp(y, -2.56, -2.30, 0.655, guard)
    below = t.ramp(less(z, top), 0.002, -0.002)
    c = t.mix(below, c, t.mix(t.ramp(t.noise(3, 6), 0.35, 0.65), GUARD, tuple(k * 1.5 + 0.006 for k in GUARD)))
    r = add(r, mul(below, 0.24))
    # a repair: filler rubbed down, its edge feathered through the old coats, primer sprayed over from a can: thick in the middle, a dust of it round
    def mend(p, squash, wide):
        d = add(away(p, squash), mul(t.math("SUBTRACT", t.noise(4.5, 4), 0.5, False), 0.10))
        mist = t.ramp(add(t.ramp(d, wide + 0.075, wide - 0.01, 0.0, 0.44), mul(t.noise(300, 2, 0.5), 0.5)), 0.56, 0.66)
        return t.ramp(d, wide + 0.005, wide - 0.004), t.math("MAXIMUM", mist, 0.0), t.ramp(d, wide * 0.62, wide * 0.40)
    sanded = t.noise(120, 3, 0.6, (1, 0.05, 1.0))
    for p, squash, wide, where in (((-1.18, 2.94, 1.05), (0, 0.72, 1.0), 0.155, left_side), ((0.66, 3.65, 0.99), (0.70, 0, 1.0), 0.105, tail)):
        core, mist, filler = (mul(k, where) for k in mend(p, squash, wide))
        grey = t.mix(t.ramp(mid, 0.38, 0.62), PRIMER, tuple(k * 0.78 for k in PRIMER))
        c = t.mix(mul(mist, 0.55), c, grey)
        c = t.mix(mul(core, t.ramp(fine, 0.25, 0.6, 0.86, 1.0)), c, grey)
        c = t.mix(mul(mul(filler, t.ramp(sanded, 0.44, 0.56)), 0.50), c, rgb(0.72, 0.65, 0.50))
        r = add(r, mul(t.math("MAXIMUM", core, mist), 0.28))
    # the weld seams: the sheet ground bare either side of the bead, red lead brushed over it in a hurry
    bead, ground = 0.0, 0.0
    for side, at_ in seams:
        where = left_side if side < 0 else right_side
        off = t.math("ABSOLUTE", add(less(y, at_), mul_(t.math("SUBTRACT", t.noise(5.5, 2, 0.5, (0, 0, 1)), 0.5, False), 0.010)), 0, False)
        # (brushed by hand: here a wide smear, there hardly over the bead)
        strokes = add(mul_(t.math("SUBTRACT", t.noise(26, 5, 0.65, (0.30, 0.30, 1)), 0.5, False), 0.060), mul_(t.math("SUBTRACT", t.noise(2.6, 3, 0.55, (0, 0, 1)), 0.5, False), 0.150))
        bare_ = mul(where, t.ramp(add(off, mul_(strokes, 1.25)), 0.066, 0.061))
        c = t.mix(mul(bare_, 0.80), c, t.mix(t.ramp(t.noise(150, 4, 0.6, (1, 0.05, 1)), 0.36, 0.64), rgb(0.47, 0.46, 0.44), rgb(0.29, 0.28, 0.27)))
        lead = mul(where, t.ramp(add(off, strokes), 0.050, 0.046))
        lead = mul(lead, t.ramp(t.noise(13, 6, 0.6, (1, 0.25, 1)), 0.38, 0.46, 0.12, 1.0))
        c = t.mix(mul(lead, 0.95), c, t.mix(t.ramp(t.noise(60, 5, 0.6, (1, 0.10, 1)), 0.35, 0.65), LEAD, tuple(k * 0.66 for k in LEAD)))
        r = add(r, mul(t.math("MAXIMUM", bare_, lead), 0.20))
        scales = t.math("SINE", mul_(z, 2 * math.pi / 0.0105), 0, False)
        bead = t.math("MAXIMUM", bead, mul(where, t.ramp(add(off, mul_(scales, 0.0007)), 0.0072, 0.0030)))
        ground = t.math("MAXIMUM", ground, mul(where, t.ramp(off, 0.030, 0.006)))
    if seams:
        c = t.mix(mul(bead, 0.75), c, t.mix(t.ramp(t.noise(90, 4), 0.38, 0.62), (0.075, 0.060, 0.052), (0.120, 0.050, 0.022)))
    for p in prints:
        picture, alpha = t.picture(p)
        # (chipped with the paint under it, thin where the can passed fast)
        alpha = mul(mul(alpha, t.ramp(worn, 0.72, 0.68, 0.35, 1.0)), mul(t.ramp(t.noise(38, 6, 0.65), 0.315, 0.345), t.ramp(t.noise(3.5, 4), 0.36, 0.62, 0.68, 1.0)))
        c = t.mix(alpha, c, picture)
        r = add(r, mul(alpha, 0.12))
    # what rusts: the sills and the doors' feet, the arches' rims, the gutter, the windows' lower corners, every edge a little
    wet = t.ramp(z, 0.52, 0.40, 0.0, 0.85)
    for ay, az in arches:
        wet = t.math("MAXIMUM", wet, mul(t.ramp(away((0, ay, az), (0, 1, 1)), radius + 0.075, radius + 0.01, 0.0, 0.80), t.ramp(t.math("ABSOLUTE", x, 0, False), 0.9, 1.0)))
    wet = t.math("MAXIMUM", wet, mul(t.ramp(t.math("ABSOLUTE", less(z, gutter), 0, False), 0.05, 0.008), 0.30))
    wet = t.math("MAXIMUM", wet, mul(t.ramp(t.math("ABSOLUTE", less(z, belt), 0, False), 0.055, 0.01), 0.12))
    ragged = mul(t.math("SUBTRACT", t.noise(16, 6, 0.65, (1, 1, 0.6)), 0.5, False), 0.5)
    for p, wide, bad in ROT:                                      # (never a round spot: the noise pulls its edge in and out by half its width)
        wet = t.math("MAXIMUM", wet, mul(t.ramp(mul_(add(away(p, (1, 1, 0.75)), mul_(ragged, wide * 2.2)), 1.0), wide * 1.25, wide * 0.15), bad + 0.20))
    edge = t.edge(0.007)
    wet = t.math("MAXIMUM", wet, mul(edge, 0.34))
    spot = add(add(mul(t.noise(8.5, 12, 0.66), 0.50), mul(t.noise(21, 8, 0.66), 0.24)), mul(t.noise(1.7, 3), 0.26))
    k = add(spot, mul(wet, 0.255))
    eaten, ring, blister = t.ramp(k, 0.672, 0.684), t.ramp(k, 0.650, 0.657), t.ramp(k, 0.610, 0.668)
    nose = mul(t.ramp(y, -2.25, -2.62), t.ramp(add(mul(n.outputs[1], -1.0), mul(n.outputs[2], 0.35)), 0.05, 0.5))
    chip = t.ramp(add(t.noise(95, 3, 0.55), mul(nose, 0.105)), 0.735, 0.752)
    heart = t.ramp(add(t.noise(95, 3, 0.55), mul(nose, 0.105)), 0.766, 0.780)
    long_ = mul(t.ramp(t.noise(74, 3, 0.55, (1, 0.022, 1)), 0.655, 0.675), t.ramp(t.noise(2.6, 4), 0.50, 0.60))
    long_ = mul(long_, t.ramp(z, 1.25, 1.05))
    c = t.mix(mul(long_, 0.75), c, tuple(k * 1.5 + 0.05 for k in GREEN))
    # the scrape: a crease in the sheet, the paint cracked off along its bottom
    (_, ya, za), (_, yb, zb) = CREASE
    long, ry, rz = math.hypot(yb - ya, zb - za), *(k / math.hypot(yb - ya, zb - za) for k in (yb - ya, zb - za))
    dy, dz = less(y, ya), less(z, za)
    run, off = add(mul_(dy, ry), mul_(dz, rz)), add(mul_(dz, ry), mul_(dy, -rz))
    off = t.math("ABSOLUTE", add(off, mul_(t.math("SUBTRACT", t.noise(9, 3), 0.5, False), 0.022)), 0, False)
    within = mul(right_side, mul(t.ramp(run, -0.02, 0.05), t.ramp(run, long + 0.03, long - 0.10)))
    flaked = mul(within, t.ramp(add(off, mul(t.noise(55, 8, 0.7), 0.020)), 0.0165, 0.0135))
    rub = mul(mul(edge, t.ramp(fine, 0.42, 0.60)), 0.8)
    c = t.mix(rub, c, UNDER)
    c = t.mix(t.math("MAXIMUM", t.math("MAXIMUM", ring, chip), flaked), c, UNDER)
    red = t.mix(t.ramp(t.noise(60, 8, 0.7), 0.36, 0.66), RUST_DARK, RUST)
    bare = t.math("MAXIMUM", t.math("MAXIMUM", eaten, heart), mul(within, t.ramp(add(off, mul(t.noise(70, 8, 0.7), 0.016)), 0.0100, 0.0085)))
    c = t.mix(bare, c, red)
    r = add(r, mul(t.math("MAXIMUM", ring, bare), 0.42), True)
    # water running from the gutter and the windows: dark lines, in groups, each as long as it got; most of it is turned aside by the rib
    drops = mul(t.ramp(t.noise(40, 5, 0.6, (1, 1, 0.03)), 0.53, 0.72), t.ramp(t.noise(3.1, 2, 0.5, (1, 1, 0.0)), 0.44, 0.60, 0.06, 1.0))
    far = t.ramp(t.noise(13, 2, 0.5, (1, 1, 0.0)), 0.34, 0.66, 0.05, 0.62)
    down = lambda top: mul(t.ramp(t.math("DIVIDE", less(top, z), far, False), 1.0, 0.15), t.math("LESS_THAN", z, top))
    fall = t.math("MAXIMUM", mul(mul(down(gutter), 0.80), t.ramp(z, belt - 0.05, belt - 0.02, 0.15, 1.0)), mul(down(belt - 0.03), 0.70))
    fall = t.math("MAXIMUM", fall, t.ramp(z, 2.35, 2.62, 0.0, 0.25))
    c = t.mix(mul(mul(drops, fall), 0.66), c, (0.022, 0.020, 0.013))
    # the rust's own tears
    thin = t.ramp(t.noise(75, 4, 0.6, (1, 1, 0.025)), 0.42, 0.66)
    for k, long_way, wide in TEARS:
        p = ROT[k][0]
        sunk = less(p[2], z)
        stain = mul(mul(t.ramp(away(p, (1, 1, 0)), wide, wide * 0.2), t.ramp(sunk, long_way, 0.0)), t.ramp(sunk, -0.01, 0.01))
        c = t.mix(mul(mul(stain, thin), 0.72), c, tuple(k * 0.8 for k in RUST))
    hands = 0.0
    for p, wide in GREASE:
        hands = t.math("MAXIMUM", hands, bell(p, wide))
    hands = mul(t.ramp(hands, 0.0, 0.8), t.ramp(t.noise(22, 5), 0.34, 0.62, 0.15, 0.62))
    c = t.mix(hands, c, (0.018, 0.016, 0.011))
    r = less(r, mul(hands, 0.05))
    # moss and dust stand on the roof
    roof = mul(t.ramp(z, 2.45, 2.62), t.upward())
    c = t.mix(mul(roof, t.ramp(t.noise(2.4, 8, 0.66), 0.40, 0.66, 0.0, 0.62)), c, (0.050, 0.052, 0.026))
    # the mud the wheels throw: a fan from the arch's back edge, a film of it under the spots, thickest at the sill
    for ay, az in arches:
        fan = mul(mul(t.ramp(away((0, ay + radius + 0.02, 0.40), (0, 1, 1.25)), 0.72, 0.05), t.ramp(less(y, ay), 0.15, radius)), t.ramp(t.math("ABSOLUTE", x, 0, False), 0.9, 1.0))
        film = mul(fan, t.ramp(mid, 0.30, 0.66, 0.25, 0.75))
        c = t.mix(film, c, tuple(k * 0.80 for k in DUST))
        spat = t.ramp(add(add(mul(t.noise(17, 10, 0.72, (1, 0.45, 1)), 0.6), mul(t.noise(62, 5, 0.6), 0.4)), mul(fan, 0.27)), 0.575, 0.625)
        spat = mul(spat, t.ramp(fan, 0.0, 0.12))
        c = t.mix(mul(spat, 0.88), c, t.mix(t.ramp(fine, 0.4, 0.6), MUD, tuple(k * 0.62 for k in DUST)))
        r = add(r, mul(t.math("MAXIMUM", film, spat), 0.45), True)
    t.at = world                                                  # (the fittings' dirt: where the bent van really is)
    c, r, m = road(t, c, r, 0.0, 1.0, runs=0.6, ledge=0.32)
    # its relief, in metres: the sheet's own waves, dents, blisters, what is eaten, chips, the guard's grain
    h = add(mul(t.noise(2.0, 2, 0.35), 0.0150), mul(t.noise(6.0, 2, 0.4), 0.0018))
    h = less(h, mul(mul(within, t.ramp(off, 0.060, 0.0)), 0.0075))
    for p, wide, deep in DENTS:
        d = add(away(p), mul_(t.math("SUBTRACT", t.noise(7, 1, 0.4), 0.5, False), wide * 0.9))
        pit = t.node("MapRange", interpolation_type="SMOOTHSTEP")
        for i, v in enumerate((d, wide, wide * 0.12, 0.0, 1.0)):
            t.put(v, pit.inputs[i])
        h = less(h, mul(pit.outputs[0], deep * 1.7))
    if seams:                                                     # (the heat drew the sheet in along them)
        h = add(less(h, mul(ground, 0.0016)), mul(bead, add(0.0026, mul_(t.math("SINE", mul_(z, 2 * math.pi / 0.0105), 0, False), 0.0006))))
    h = add(h, mul(t.math("SUBTRACT", blister, ring), 0.0007))
    h = less(h, mul(bare, t.ramp(tiny, 0.3, 0.7, 0.0002, 0.0011)))
    h = less(h, mul(t.math("MAXIMUM", chip, long_), 0.00022))
    h = add(h, mul(below, t.ramp(t.noise(330, 3, 0.6), 0.35, 0.65, 0.0, 0.00075)))
    h = add(h, mul(left, 0.00012))
    bump = t.node("Bump")
    bump.inputs["Strength"].default_value, bump.inputs["Distance"].default_value = 1.0, 1.0
    t.put(h, bump.inputs["Height"])
    bevel = t.node("Bevel", samples=12)
    bevel.inputs[0].default_value = 0.0055
    t.put(bevel.outputs[0], bump.inputs["Normal"])
    t.put(bump.outputs[0], t.b.inputs["Normal"])
    return t.set(Base_Color=c, Roughness=r)


LEAD = rgb(0.520, 0.235, 0.165)                                   # red lead: what a home welder paints his seams with


def all_():
    return dict(
        black=hard("black", (0.023, 0.023, 0.024), 0.50, under=(0.085, 0.084, 0.080), edge=1.0, fade=0.45, grain=0.5, runs=0.25),
        trim=hard("trim", (0.018, 0.018, 0.019), 0.42, under=(0.070, 0.068, 0.064), edge=0.7, fade=0.45, runs=0.25),
        rubber=rubber(), strip=rubber("strip", (0.020, 0.020, 0.021), 1.0),
        tyre=rubber("tyre", (0.014, 0.014, 0.015), 1.25, low=False),
        chrome=hard("chrome", (0.62, 0.61, 0.58), 0.13, 1.0, under=(0.50, 0.47, 0.42), edge=0.5, rust=0.10, pits=0.8, bump=0.18),
        alu=hard("alu", (0.50, 0.50, 0.49), 0.36, 1.0, under=(0.66, 0.66, 0.65), edge=0.5, bump=0.18),
        zinc=hard("zinc", (0.36, 0.35, 0.33), 0.44, 1.0, under=(0.55, 0.54, 0.51), rust=0.25),
        steel=hard("steel", (0.022, 0.022, 0.022), 0.48, under=(0.42, 0.40, 0.37), bare=1.0, edge=0.9, rust=0.34),
        iron=hard("iron", (0.120, 0.080, 0.055), 0.72, 0.5, under=(0.30, 0.26, 0.22), rust=1.0),
        rim=hard("rim", (0.330, 0.330, 0.300), 0.42, under=(0.10, 0.09, 0.08), edge=0.9, rust=0.50, dirt=1.15, low=False),
        silver=hard("silver", (0.300, 0.300, 0.290), 0.40, 0.25, under=(0.035, 0.035, 0.035), edge=1.0),
        plate=hard("plate", (0.560, 0.545, 0.470), 0.45, under=(0.35, 0.34, 0.32), bare=0.8, edge=0.9, rust=0.25, dirt=0.9),
        ink=hard("ink", (0.016, 0.016, 0.018), 0.5, under=(0.30, 0.29, 0.27), edge=0.25, dirt=0.35),
        amber=lens("amber", (0.480, 0.135, 0.012)), red=lens("red", (0.240, 0.010, 0.008)), clear=lens("clear", (0.300, 0.300, 0.280)),
        fog=lens("fog", (0.420, 0.300, 0.060)),
        mirror=hard("mirror", (0.56, 0.58, 0.60), 0.05, 1.0, edge=0.0, dirt=0.35, bump=0.0),
        hole=hard("hole", (0.006, 0.006, 0.006), 0.85, edge=0.0, dirt=0.35),
        core=hard("core", (0.050, 0.050, 0.048), 0.55, 0.6, edge=0.4, dirt=1.3),
        tape=hard("tape", (0.200, 0.200, 0.190), 0.40, 0.25, under=(0.10, 0.10, 0.095), edge=0.5, dirt=0.9),
        patch=hard("patch", (0.300, 0.300, 0.290), 0.50, 0.9, under=(0.50, 0.49, 0.47), rust=0.70))


def _awning(t, c):
    """Wide stripes across the roll, one faded orange, one of them patched in with another cloth."""
    s = t.node("SeparateXYZ")
    t.put(t.at, s.inputs[0])
    wave = t.math("MULTIPLY", t.math("SUBTRACT", t.noise(7, 3), 0.5, False), 0.05, False)
    f = t.math("FRACT", t.math("ADD", t.math("MULTIPLY", s.outputs[1], 1 / 0.232, False), wave, False))
    return t.mix(t.math("MULTIPLY", t.ramp(f, 0.02, 0.03), t.ramp(f, 0.52, 0.51)), c, rgb(0.600, 0.330, 0.150))


def custom(folder):
    """What the crew's own work is made of (custom.py); `folder`: where the pictures are (prints.py)."""
    from mathutils import Vector
    from linus.stuff import cloth
    from minibus import custom as made
    from van import HALF_W, TAIL_Y, form
    have = all_()
    # (laid out square like the shapes; they are bent by now, so each picture's middle goes where its plate went)
    pic = lambda name, to, at, size, **how: dict(file=f"{folder}/{name}.png", to=to, at=form(Vector(at), True)[:], size=size, worn=0.1, much=1.0, **how)
    (sy, sz), sr = made.SIGN
    pz, ph, (pa, pb) = made.PLANK
    (wx, wy), ws = made.WARNING
    (my, mz), (mw, mh) = made.SOCKET
    boards = [pic("barrier", "+y", (side * (pa + pb) / 2, TAIL_Y, pz), (side * (pb - pa + 0.01), ph + 0.02)) for side in (-1, 1)]
    return {**{k: have[k] for k in ("trim", "strip", "zinc", "chrome", "tape", "fog", "clear", "hole", "steel", "alu")},
            "bar": hard("bar", (0.026, 0.026, 0.027), 0.46, under=(0.36, 0.34, 0.31), bare=0.9, edge=1.0, rust=0.52),
            "bead": hard("bead", (0.085, 0.072, 0.064), 0.52, 0.55, under=(0.30, 0.27, 0.23), rust=0.75),
            "redlead": hard("redlead", LEAD, 0.60, under=(0.33, 0.31, 0.29), bare=0.8, edge=0.9, rust=0.34, fade=0.25),
            # (old galvanizing is a dull grey skin, not metal to the eye: as bright metal every thin wire lit up as a white line)
            "fence": hard("fence", (0.20, 0.20, 0.19), 0.74, 0.0, under=(0.30, 0.30, 0.28), rust=0.55),
            "rope": cloth("rope", rgb(0.480, 0.370, 0.210), rgb(0.700, 0.580, 0.370), weave=500, dirt=1.0, edge=0.8),
            "sewer": hard("sewer", rgb(0.640, 0.320, 0.170), 0.46, under=rgb(0.760, 0.500, 0.350), edge=0.7, fade=0.55, dirt=1.1),
            "roofing": hard("roofing", (0.300, 0.298, 0.282), 0.50, 0.9, under=(0.50, 0.49, 0.46), rust=0.78, pits=0.5, dirt=1.4, fade=0.3),
            "patch": hard("patch2", (0.215, 0.212, 0.200), 0.50, 0.85, under=(0.46, 0.45, 0.42), rust=0.74, dirt=1.3),
            "warning": hard("warning", rgb(0.830, 0.640, 0.130), 0.44, under=(0.45, 0.44, 0.42), bare=0.9, rust=0.22, prints=[pic("cutters", "+z", (wx, wy, 1.09), (ws, ws))]),
            "sign": hard("sign", rgb(0.860, 0.850, 0.800), 0.40, under=(0.42, 0.41, 0.39), bare=0.9, edge=1.0, rust=0.36, dirt=1.1, prints=[pic("sign", "-x", (-HALF_W, sy, sz), (2 * sr, 2 * sr))]),
            "barrier": hard("barrier", rgb(0.830, 0.815, 0.760), 0.50, under=rgb(0.560, 0.450, 0.310), edge=1.0, dirt=1.25, prints=boards),
            "cabinet": hard("cabinet", rgb(0.560, 0.575, 0.540), 0.44, under=(0.34, 0.33, 0.31), bare=0.9, edge=0.9, rust=0.30,
                            prints=[pic("mains", "-x", (-HALF_W - 0.07, my + 0.062, mz + 0.070), (0.085, 0.085))]),
            "sockets": hard("sockets", (0.030, 0.030, 0.032), 0.42, under=(0.085, 0.084, 0.080), edge=0.8, fade=0.4),
            "conduit": hard("conduit", rgb(0.520, 0.520, 0.500), 0.50, under=rgb(0.700, 0.700, 0.680), edge=0.4, fade=0.3),
            "orange": hard("orange", rgb(0.690, 0.300, 0.110), 0.50, under=rgb(0.800, 0.480, 0.280), edge=0.4, fade=0.35, dirt=1.0),
            "blade": hard("blade", (0.020, 0.020, 0.021), 0.40, edge=0.6, dirt=1.3), "bladeold": hard("bladeold", rgb(0.560, 0.480, 0.380), 0.44, edge=0.6, dirt=1.3),
            "awning": cloth("awning", rgb(0.640, 0.590, 0.470), rgb(0.800, 0.760, 0.640), weave=320, dirt=0.9, fade=0.25, tide=0.5, paint=_awning),
            "tarp": cloth("tarp", rgb(0.235, 0.265, 0.200), rgb(0.335, 0.365, 0.275), weave=260, rough=0.72, dirt=0.9, fade=0.3),
            "belt": cloth("belt", rgb(0.160, 0.150, 0.120), rgb(0.260, 0.240, 0.190), weave=520),
            "pierced": hard("pierced", (0.170, 0.163, 0.147), 0.56, 0.8, under=(0.44, 0.43, 0.40), edge=1.0, rust=0.88, dirt=1.6),
            "belting": rubber("belting", (0.021, 0.020, 0.019), 1.5),
            "plank": wood("plank", rgb(0.560, 0.500, 0.420), rgb(0.380, 0.325, 0.260), 0.78, (1, 0.05, 1)),
            "tin": hard("tin", (0.560, 0.550, 0.520), 0.30, 1.0, under=(0.62, 0.61, 0.58), rust=0.28, pits=0.6)}


# --------------------------------------------------------------------------- the inside: nothing here was rained on; people sat on it

def crazed(t, scale, wide, where):
    """A net of cracks (1 in a crack), only where `where` is high."""
    v = t.node("TexVoronoi", feature="DISTANCE_TO_EDGE")
    v.inputs["Scale"].default_value = scale
    warp = t.node("VectorMath", operation="ADD")
    n = t.node("TexNoise")
    n.inputs["Scale"].default_value = scale * 0.6
    t.put(t.at, n.inputs["Vector"])
    k = t.node("VectorMath", operation="SCALE")
    k.inputs["Scale"].default_value = 0.9 / scale
    t.put(n.outputs["Color"], k.inputs[0])
    t.put(t.at, warp.inputs[0])
    t.put(k.outputs[0], warp.inputs[1])
    t.put(warp.outputs[0], v.inputs["Vector"])
    return t.math("MULTIPLY", t.ramp(v.outputs[0], wide, wide * 0.25), where)


def hide(name, base, rough=0.46, rubbed=None, under=(0.300, 0.265, 0.205), sun=0.0, grain=0.55, cracks=1.0, dirt=0.75, edge=0.6):
    """Vinyl and leathercloth: grained, polished dark and then pale where people rubbed it ("use", the cushions' own attribute), cracked there down to
    its cloth, greasy in its seams, bleached where the sun lay (`sun`)."""
    t = Tree(name)
    big, mid, fine = t.noise(5, 6), t.noise(23, 6), t.noise(95, 4)
    rubbed = rubbed or tuple(min(1, x * 1.75 + 0.012) for x in base)
    c = t.mix(t.ramp(big, 0.32, 0.68), tuple(x * 0.72 for x in base), tuple(x * 1.14 for x in base))
    c = t.mix(t.ramp(fine, 0.35, 0.70, 0.0, 0.25), c, tuple(x * 0.60 for x in base))
    if sun:
        pale = tuple(x * 0.55 + 0.040 for x in base)
        c = t.mix(t.math("MULTIPLY", t.math("MULTIPLY", t.upward(), t.ramp(big, 0.28, 0.62, 0.35, 1.0)), sun), c, pale)
    use = t.attribute("use")
    worn = t.math("MULTIPLY", use, t.ramp(mid, 0.26, 0.66, 0.25, 1.0))
    c = t.mix(t.math("MULTIPLY", worn, 0.55), c, rubbed)
    rim = t.math("MULTIPLY", t.math("MULTIPLY", t.edge(0.006), t.ramp(t.noise(34), 0.36, 0.60)), edge)
    c = t.mix(rim, c, rubbed)
    here = t.ramp(t.math("MULTIPLY", use, t.ramp(t.noise(9, 5), 0.34, 0.60)), 0.25, 0.70, 0.0, cracks)
    net = t.math("MAXIMUM", crazed(t, 75, 0.050, t.math("MULTIPLY", here, t.ramp(t.noise(40, 5), 0.42, 0.60))),
                 crazed(t, 230, 0.070, t.math("MULTIPLY", here, t.ramp(t.noise(31, 5), 0.47, 0.62, 0.0, 0.8))))
    bare = t.ramp(t.math("MULTIPLY", use, t.noise(21, 9, 0.70)), 0.515, 0.535, 0.0, cracks)      # (the vinyl gone altogether)
    c = t.mix(t.math("MULTIPLY", net, 0.80), c, tuple(x * 0.16 for x in base))
    c = t.mix(bare, c, t.mix(t.ramp(fine, 0.3, 0.7), tuple(x * 0.6 for x in under), under))
    grime = t.math("MULTIPLY", t.math("ADD", t.hollow(0.022), t.ramp(t.math("MULTIPLY", big, t.noise(13)), 0.25, 0.42, 0.0, 0.35)), dirt)
    c = t.mix(grime, c, (0.016, 0.012, 0.009))
    dust = t.math("MULTIPLY", t.math("MULTIPLY", t.upward(), t.ramp(t.noise(3.4, 5), 0.42, 0.72, 0.0, 0.16)), t.math("SUBTRACT", 1.0, use))
    c = t.mix(dust, c, DUST)
    r = t.ramp(mid, 0.3, 0.7, rough - 0.05, rough + 0.08)
    r = t.math("SUBTRACT", r, t.math("MULTIPLY", worn, 0.13))
    r = t.math("ADD", r, t.math("ADD", t.math("MULTIPLY", bare, 0.45), t.math("MULTIPLY", dust, 0.8)))
    v = t.node("TexVoronoi", feature="SMOOTH_F1")
    v.inputs["Scale"].default_value = 520
    t.put(t.at, v.inputs["Vector"])
    h = t.math("MULTIPLY", v.outputs[0], t.math("SUBTRACT", grain, t.math("MULTIPLY", worn, grain * 0.7)), False)
    h = t.math("ADD", h, t.math("MULTIPLY", mid, 0.5), False)
    h = t.math("SUBTRACT", h, t.math("ADD", t.math("MULTIPLY", net, 0.55), t.math("MULTIPLY", bare, 0.50)), False)
    t.bump(h, 0.0010, 0.42)
    return t.set(Base_Color=c, Roughness=r, Specular_IOR_Level=0.45)


def webbing(name, colour, rough=0.80):
    """A belt's weave: fine ribs across, its edges rubbed pale and furry."""
    t = Tree(name)
    c = t.mix(t.ramp(t.noise(30), 0.3, 0.7), tuple(x * 0.7 for x in colour), colour)
    c = t.mix(t.math("MULTIPLY", t.edge(0.004), t.ramp(t.noise(55), 0.34, 0.60, 0.1, 0.9)), c, tuple(min(1, x * 3 + 0.05) for x in colour))
    c = t.mix(t.ramp(t.noise(6, 6), 0.52, 0.72, 0.0, 0.5), c, tuple(x * 0.35 for x in colour))
    q = t.node("TexWave", bands_direction="Z")
    q.inputs["Scale"].default_value, q.inputs["Distortion"].default_value = 260, 0.4
    t.put(t.at, q.inputs["Vector"])
    t.bump(t.math("ADD", q.outputs[1], t.noise(200, 3), False), 0.0006, 0.5)
    return t.set(Base_Color=c, Roughness=rough, Specular_IOR_Level=0.2)


def cabin():
    """What the cab is made of."""
    within = dict(low=False, runs=0.2)
    seat, dark, card = rgb(0.405, 0.265, 0.165), (0.0320, 0.0308, 0.0292), rgb(0.640, 0.590, 0.480)
    ink = lambda name, c: hard(name, c, 0.55, edge=0.6, under=(0.05, 0.05, 0.05), dirt=0.35, **within)
    return dict(
        vinyl=hide("vinyl", seat), piping=hide("piping", tuple(x * 0.42 for x in seat), 0.42, edge=1.0, cracks=0.0, grain=0.2),
        dashvinyl=hide("dashvinyl", dark, 0.56, rubbed=(0.062, 0.058, 0.052), under=(0.150, 0.120, 0.070), sun=0.95, grain=0.9, dirt=0.35),
        card=hide("card", card, 0.50, rubbed=rgb(0.545, 0.475, 0.365), under=rgb(0.43, 0.34, 0.24), grain=0.6, dirt=0.95, edge=0.35),
        card_dark=hide("card_dark", rgb(0.330, 0.255, 0.190), 0.44, grain=0.6),
        dash=hard("dash", (0.040, 0.0385, 0.0365), 0.50, under=(0.105, 0.100, 0.090), edge=0.9, fade=0.35, grain=0.75, dirt=0.75, **within),
        plastic=hard("plastic", (0.0165, 0.0165, 0.0165), 0.40, under=(0.080, 0.077, 0.071), edge=0.9, grain=0.35, dirt=0.65, **within),
        pad=hard("pad", (0.0185, 0.0180, 0.0175), 0.44, under=(0.060, 0.057, 0.052), edge=1.0, grain=0.7, dirt=0.35, **within),
        wheel=hard("wheel", (0.0150, 0.0145, 0.0140), 0.30, under=(0.046, 0.042, 0.037), edge=0.8, grain=0.15, dirt=0.25, **within),
        tape_black=hard("tape_black", (0.024, 0.024, 0.025), 0.62, under=(0.095, 0.092, 0.085), edge=0.9, dirt=0.6, **within),
        boot=hard("boot", (0.0170, 0.0165, 0.0160), 0.62, under=(0.055, 0.052, 0.047), edge=0.7, dirt=1.0, **within),
        frame=hard("frame", (0.0250, 0.0250, 0.0250), 0.46, under=(0.40, 0.38, 0.35), bare=1.0, edge=0.9, rust=0.28, dirt=1.0, **within),
        spoke=hard("spoke", (0.022, 0.022, 0.022), 0.38, under=(0.46, 0.44, 0.40), bare=1.0, edge=1.0, rust=0.10, dirt=0.4, **within),
        steel_rod=hard("steel_rod", (0.48, 0.47, 0.45), 0.28, 1.0, under=(0.62, 0.61, 0.58), rust=0.14, pits=0.5, dirt=0.5, **within),
        chrome=hard("chrome", (0.62, 0.61, 0.58), 0.15, 1.0, under=(0.50, 0.47, 0.42), edge=0.5, rust=0.08, pits=0.6, dirt=0.6, bump=0.18, **within),
        zinc=hard("zinc", (0.36, 0.35, 0.33), 0.44, 1.0, under=(0.55, 0.54, 0.51), rust=0.22, dirt=0.9, **within),
        screw=hard("screw", (0.33, 0.32, 0.30), 0.34, 1.0, under=(0.55, 0.54, 0.51), rust=0.25, dirt=0.9, **within),
        alu=hard("alu", (0.50, 0.50, 0.49), 0.38, 1.0, under=(0.66, 0.66, 0.65), edge=0.5, dirt=0.6, bump=0.18, **within),
        hole=hard("hole", (0.0055, 0.0055, 0.0055), 0.90, edge=0.0, dirt=0.35, **within),
        webbing=webbing("webbing", (0.036, 0.034, 0.030)),
        tape=hard("tape", (0.215, 0.212, 0.200), 0.42, 0.25, under=(0.10, 0.10, 0.095), edge=0.6, dirt=0.8, **within),
        button=hard("button", (0.300, 0.022, 0.014), 0.40, edge=0.6, dirt=0.5, **within),
        badge=hard("badge", (0.150, 0.020, 0.014), 0.30, under=(0.45, 0.42, 0.36), bare=0.9, edge=0.7, dirt=0.4, **within),
        paper=hard("paper", (0.560, 0.500, 0.360), 0.80, edge=0.3, under=(0.30, 0.25, 0.17), dirt=0.7, **within),
        ink=ink("ink", (0.020, 0.022, 0.040)), ink_pale=ink("ink_pale", (0.520, 0.510, 0.470)), ink_blue=ink("ink_blue", (0.050, 0.130, 0.330)),
        ink_red=ink("ink_red", (0.380, 0.045, 0.026)), ink_amber=ink("ink_amber", (0.500, 0.190, 0.030)))


def corduroy(name, dark, light, wale=0.0066):
    """Wide corduroy bleached by years of windows: its ribs run down and forwards, flat and shiny-bald where people sat ("use"), dark in the folds."""
    t = Tree(name)
    big, mid = t.noise(4.5, 6), t.noise(21, 6)
    face = t.node("SeparateXYZ")
    t.put(t.node("NewGeometry").outputs["Normal"], face.inputs[0])
    sideways = t.ramp(t.math("MULTIPLY", face.outputs[1], face.outputs[1]), 0.45, 0.60)
    ribs = []
    for d in "YX":
        q = t.node("TexWave", bands_direction=d)
        q.inputs["Scale"].default_value, q.inputs["Distortion"].default_value = 2 * math.pi / (20 * wale), 0.9
        q.inputs["Detail Scale"].default_value = 0.35
        t.put(t.at, q.inputs["Vector"])
        ribs.append(q.outputs[1])
    rib = t.ramp(sideways, 0, 1, ribs[0], ribs[1])
    use = t.attribute("use")
    bald = t.math("MULTIPLY", use, t.ramp(mid, 0.28, 0.62, 0.35, 1.0))
    c = t.mix(t.ramp(big, 0.34, 0.66), dark, light)
    c = t.mix(t.math("MULTIPLY", t.upward(), t.ramp(t.noise(3.1, 5), 0.36, 0.64, 0.0, 0.5)), c, tuple(min(1, x * 1.45 + 0.02) for x in light))
    c = t.mix(t.math("MULTIPLY", t.ramp(rib, 0.45, 0.10), t.math("SUBTRACT", 0.62, t.math("MULTIPLY", bald, 0.40))), c, tuple(x * 0.30 for x in dark))
    c = t.mix(t.math("MULTIPLY", bald, 0.55), c, tuple(min(1, x * 1.25 + 0.035) for x in light))
    c = t.mix(t.ramp(t.math("MULTIPLY", use, t.noise(33, 7, 0.68)), 0.56, 0.62, 0.0, 0.75), c, (0.330, 0.290, 0.215))      # (down to the backing)
    wet = t.noise(3.6, 5, 0.5, twist=0.6)                         # old spills, each dark at its rim
    rim = t.math("MULTIPLY", t.ramp(wet, 0.575, 0.600), t.ramp(wet, 0.650, 0.605))
    c = t.mix(t.math("ADD", t.math("MULTIPLY", rim, 0.26), t.ramp(wet, 0.58, 0.62, 0.0, 0.10)), c, tuple(x * 0.38 for x in dark))
    c = t.mix(t.math("MULTIPLY", t.math("ADD", t.hollow(0.030), t.ramp(t.math("MULTIPLY", big, t.noise(13)), 0.25, 0.42, 0.0, 0.40)), 0.75), c, (0.022, 0.016, 0.010))
    lint = t.ramp(t.noise(150, 3), 0.70, 0.74, 0.0, 0.30)
    c = t.mix(lint, c, (0.42, 0.40, 0.35))
    h = t.math("MULTIPLY", rib, t.math("SUBTRACT", 1.0, t.math("MULTIPLY", bald, 0.75)), False)
    t.bump(t.math("ADD", h, t.math("MULTIPLY", t.noise(120, 4), 0.25), False), 0.0014, 0.75)
    return t.set(Base_Color=c, Roughness=t.ramp(bald, 0, 1, 0.92, 0.74), Specular_IOR_Level=0.18, Sheen_Weight=0.0)


def yarn(name, own=None):
    """Crochet wool, each strand its own colour (the blanket's "yarn"), or one colour: felted, pilled, a little dusty."""
    t = Tree(name)
    c = own or t.attribute("yarn", True)
    c = t.mix(t.ramp(t.noise(120, 4), 0.30, 0.70, 0.0, 0.35), c, (0.030, 0.024, 0.020))
    c = t.mix(t.ramp(t.noise(4, 5), 0.45, 0.70, 0.0, 0.22), c, DUST)
    c = t.mix(t.math("MULTIPLY", t.hollow(0.008), 0.55), c, (0.012, 0.010, 0.008))
    t.bump(t.noise(330, 3), 0.0012, 0.6)
    return t.set(Base_Color=c, Roughness=0.95, Specular_IOR_Level=0.12)


def wood(name, light, dark, rough=0.62, grain=(1, 0.06, 1), edge=0.8):
    """Raw or once varnished wood: its grain along the piece, rubbed at the edges, dirty in the joints."""
    t = Tree(name)
    g = t.noise(34, 8, 0.62, grain, 0.6)
    c = t.mix(t.ramp(g, 0.34, 0.66), light, dark)
    c = t.mix(t.math("MULTIPLY", t.edge(0.004), t.ramp(t.noise(40), 0.35, 0.6, 0.2, 1.0)), c, tuple(min(1, x * 1.5 + 0.03) for x in light))
    c = t.mix(t.math("ADD", t.math("MULTIPLY", t.hollow(), 0.6), t.ramp(t.noise(6, 6), 0.52, 0.70, 0.0, 0.5)), c, tuple(x * 0.28 for x in dark))
    t.bump(g, 0.0008, 0.4 * edge)
    return t.set(Base_Color=c, Roughness=t.ramp(g, 0.3, 0.7, rough, rough + 0.14), Specular_IOR_Level=0.3)


def saloon():
    """What the soft things behind the cab are made of."""
    from linus.stuff import cloth
    have = cabin()
    return {**{k: have[k] for k in ("tape", "webbing", "chrome", "zinc", "screw", "plastic", "button")},
            "cord": corduroy("cord", rgb(0.450, 0.355, 0.215), rgb(0.600, 0.495, 0.325)),
            "piping": cloth("cordtrim", rgb(0.270, 0.190, 0.100), rgb(0.360, 0.265, 0.150), edge=0.9),
            "cordtrim": cloth("button_cloth", rgb(0.110, 0.170, 0.220), rgb(0.170, 0.250, 0.310), edge=0.9),
            "patch": cloth("patch_cloth", rgb(0.150, 0.235, 0.300), rgb(0.265, 0.370, 0.430), weave=120, fade=0.5),
            "foam": cloth("foam", rgb(0.560, 0.430, 0.190), rgb(0.720, 0.590, 0.300), weave=60, edge=0.2, dirt=1.0),
            "yarn": yarn("yarn"), "yarn_dark": yarn("yarn_dark", rgb(0.160, 0.140, 0.140)),
            "ply": wood("ply", rgb(0.600, 0.470, 0.310), rgb(0.470, 0.345, 0.210)), "wood": wood("wood", rgb(0.330, 0.200, 0.110), rgb(0.190, 0.110, 0.060), 0.42, (1, 1, 0.06)),
            "canvas": cloth("canvas", rgb(0.260, 0.270, 0.170), rgb(0.380, 0.380, 0.250), weave=150), "canvas_brown": cloth("canvas_brown", rgb(0.280, 0.200, 0.130), rgb(0.420, 0.320, 0.210), weave=150, edge=0.9),
            "nylon": cloth("nylon", rgb(0.090, 0.145, 0.230), rgb(0.145, 0.220, 0.330), weave=260, rough=0.62, fade=0.25, tide=0.3),
            "wool": cloth("wool", rgb(0.330, 0.330, 0.320), rgb(0.480, 0.475, 0.450), weave=110, paint=_stripes),
            "webbing_rust": webbing("webbing_rust", rgb(0.540, 0.290, 0.120))}


def _stripes(t, c):
    """An army blanket's stripes, across the roll."""
    s = t.node("SeparateXYZ")
    t.put(t.at, s.inputs[0])
    f = t.math("FRACT", t.math("MULTIPLY", s.outputs[1], 6.5, False))
    return t.mix(t.math("MULTIPLY", t.ramp(f, 0.10, 0.11), t.ramp(f, 0.34, 0.33)), c, rgb(0.400, 0.130, 0.100))
