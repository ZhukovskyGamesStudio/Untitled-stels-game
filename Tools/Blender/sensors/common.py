"""What the sensors are made of, and the outlines they share."""
import math
from math import cos, pi, sin

from guards import kit
from guards.kit import MT, flat, mat, principled
from mathutils import Vector as V


def materials():
    kit.materials()
    kit.group("Sensor")
    own = dict(
        # hammered grey-green factory paint, brushed over once more by somebody with what was left in another tin
        hammer=dict(base=(.125, .150, .128), rough=.40, metal=.10, under=(.34, .33, .31), edge=1.0, dirt=1.2, second=(.095, .112, .105), cover=.45, rust=.55, bump=.7),
        hammer2=dict(base=(.090, .108, .094), rough=.46, metal=.10, under=(.36, .35, .33), edge=1.1, dirt=1.4, rust=.65, bump=.7, scale=1.4),
        pot=dict(base=(.290, .315, .300), rough=.34, under=(.13, .10, .08), bare=.3, edge=.9, dirt=1.4, second=(.215, .235, .225), cover=.45, rust=.55, bump=.3, scale=1.6),
        pole=dict(base=(.200, .215, .205), rough=.42, metal=.25, under=(.36, .34, .31), edge=.9, dirt=1.3, rust=.70, bump=.3, scale=1.5),
        cast=dict(base=(.125, .130, .125), rough=.56, metal=.65, under=(.36, .35, .34), edge=1.0, dirt=1.6, second=(.060, .052, .044), cover=.45, rust=.70, bump=.5),
        chrome=dict(base=(.42, .42, .41), rough=.27, metal=.97, under=(.30, .27, .24), edge=.5, dirt=1.0, rust=.32, bump=.12),
        knob=dict(base=(.030, .021, .018), rough=.32, under=(.12, .09, .07), bare=0, edge=.6, dirt=.9),
        braid=dict(base=(.25, .22, .16), rough=.92, under=(.16, .13, .09), bare=0, edge=.4, dirt=1.4, second=(.12, .10, .07), cover=.44, scale=2, bump=.7, weave=True),
        brass=dict(base=(.30, .185, .072), rough=.40, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.06),
        tape=dict(base=(.030, .070, .110), rough=.6, under=(.2, .17, .12), bare=0, edge=.3, dirt=1.0, bump=.3))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    MT["glass"] = flat("glass", (.030, .042, .036), .07)
    for name, colour, power in (("lit", (.10, .62, .80, 1), 1.6), ("red", (1, .0, .0, 1), 1.0), ("beam", (1, .0, .0, 1), 1.6)):
        MT[name] = flat(name, (.02, .02, .02), .1)
        b = principled(MT[name])
        b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = colour, power
        if name == "lit":                                           # a tube's glass: brightest where one looks straight into it
            t = MT[name].node_tree
            face, power_ = t.nodes.new("ShaderNodeLayerWeight"), t.nodes.new("ShaderNodeMapRange")
            face.inputs["Blend"].default_value = .5
            for k, v in (("From Min", 0), ("From Max", .75), ("To Min", power * .75), ("To Max", power * .05)):
                power_.inputs[k].default_value = v
            t.links.new(face.outputs["Facing"], power_.inputs["Value"])
            t.links.new(power_.outputs[0], b.inputs["Emission Strength"])


def rounded(u, a, b, r):
    """The rounded rectangle (half sides a, b, corners r) at the share u of the way round it, counter-clockwise from the middle of
    its right side: the point (x, z) and the way out there."""
    sides = (2 * (b - r), 2 * (a - r))
    arc = r * pi / 2
    s = (u % 1) * (2 * sum(sides) + 4 * arc) + sides[0] / 2
    corners = ((1, 1), (-1, 1), (-1, -1), (1, -1))
    for k in range(5):
        side = sides[k % 2]
        c = corners[(k - 1) % 4]                                    # (the corner this side starts from)
        t = k * pi / 2
        n = (round(cos(t)), round(sin(t)))
        if s <= side:
            return c[0] * (a - r) + n[0] * r - n[1] * s, c[1] * (b - r) + n[1] * r + n[0] * s, *n
        s -= side
        c = corners[k % 4]
        if s <= arc:
            t += s / r
            return c[0] * (a - r) + r * cos(t), c[1] * (b - r) + r * sin(t), cos(t), sin(t)
        s -= arc
    raise ValueError(u)


def rows(T, v):
    """A table of rows ((v, value…), …) read at v, straight between them."""
    for p, q in zip(T, T[1:]):
        if v <= q[0]:
            k = (v - p[0]) / max(1e-9, q[0] - p[0])
            return [a + (b - a) * k for a, b in zip(p[1:], q[1:])]
    return list(T[-1][1:])
