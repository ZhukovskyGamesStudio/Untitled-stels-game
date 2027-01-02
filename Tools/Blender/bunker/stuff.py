"""What the bunker's furniture and machines are made of: worn materials for things of a metre or two, baked onto their models (bunker/bake.py).

Every loose piece of a model (a box, a plank, a tin, a cable) is told apart by what bake.py writes on it, so no two are alike:
  own    three numbers drawn for it, 0..1;
  face   where a point lies on the piece's face: metres right and up from the face's middle, and which face (0 +x, 1 -x, 2 +y, 3 -y, 4 +z, 5 -z);
  half   half the face's width and height, half the piece's depth behind it;
  grain  the piece's own space: its longest side along x, its thinnest along z;
  flat   1 on its broad faces, 0 on its narrow edges."""
import os

import bpy

from items.stuff import GRIME, Worn, rgb, times, towards

DUST = (0.215, 0.190, 0.152)                                      # concrete dust and lint
RUST, RUST_DARK = (0.215, 0.080, 0.026), (0.055, 0.023, 0.011)
PRINTS = None                                                     # (bake.py says where items/prints.py drew them)


class Old(Worn):
    """A thing of the bunker under work."""

    def __init__(self, name, colours, rough, metal=0.0, prints=(), jitter=0.10):
        """`colours`: what its pieces come in, (share, colour) each, or one colour."""
        one = rgb(*colours) if isinstance(colours[0], float) else rgb(*colours[0][1])
        super().__init__(name, one, rough, metal, prints)
        self.parts = {}
        own = self.part("own")
        base = one
        if not isinstance(colours[0], float):
            r = self.node("ValToRGB")
            e = r.color_ramp
            e.interpolation = "CONSTANT"
            at = 0.0
            for i, (share, c) in enumerate(colours):
                p = e.elements[i] if i < 2 else e.elements.new(min(at, 0.999))
                p.position, p.color = min(at, 0.999), (*rgb(*c), 1)
                at += share
            self.put(own[0], r.inputs[0])
            base = r.outputs[0]
        self.base = self.shade(base, self.ramp_to(own[1], 1 - jitter, 1 + jitter * 0.6))
        self.c = self.mix(self.ramp(self.mid, 0.32, 0.70, 0.0, 0.5), self.base, self.shade(self.base, 0.72))
        self.c = self.mix(self.ramp(self.noise(4.5, 5), 0.34, 0.66, 0.0, 0.45), self.c, self.shade(self.c, 0.78))

    def part(self, name):
        if name not in self.parts:
            a = self.node("Attribute")
            a.attribute_name = name
            s = self.node("SeparateXYZ")
            self.put(a.outputs["Vector"], s.inputs[0])
            self.parts[name] = s.outputs
        return self.parts[name]

    def ramp_to(self, f, lo, hi):
        return self.ramp(f, 0.0, 1.0, lo, hi)

    def shade(self, c, k):
        """A colour times a number (or a number's socket)."""
        g = self.node("CombineXYZ")
        for i in range(3):
            self.put(k, g.inputs[i])
        n = self.node("VectorMath", operation="MULTIPLY")
        if isinstance(c, tuple):
            n.inputs[0].default_value = c[:3]
        else:
            self.put(c, n.inputs[0])
        self.put(g.outputs[0], n.inputs[1])
        return n.outputs[0]

    def minus(self, a, b):
        return self.math("SUBTRACT", a, b, False)

    def far(self, a):
        return self.math("ABSOLUTE", a, 0.0, False)

    def on(self, *faces):
        """1 on these faces of a piece."""
        code, f = self.part("face")[2], None
        for k in faces:
            n = self.node("Math", operation="COMPARE")
            self.put(code, n.inputs[0])
            n.inputs[1].default_value, n.inputs[2].default_value = k, 0.25
            f = n.outputs[0] if f is None else self.add(f, n.outputs[0])
        return f

    def lot(self, which, a, b):
        """1 on the pieces whose number `which` was drawn between a and b."""
        x = self.part("own")[which]
        return self.mul(self.math("GREATER_THAN", x, a), self.math("LESS_THAN", x, b))

    def height(self):
        s = self.node("SeparateXYZ")
        self.put(self.at, s.inputs[0])
        return s.outputs[2]

    def noise_in(self, scale, detail, rough, stretch, twist=0.0, space="grain"):
        """Noise in the piece's own space."""
        a = self.node("Attribute")
        a.attribute_name = space
        mp = self.node("Mapping")
        mp.inputs["Scale"].default_value = stretch
        self.put(a.outputs["Vector"], mp.inputs[0])
        n = self.node("TexNoise")
        for k, v in (("Scale", scale), ("Detail", detail), ("Roughness", rough), ("Distortion", twist)):
            n.inputs[k].default_value = v
        self.put(mp.outputs[0], n.inputs["Vector"])
        return n.outputs[0]

    def label(self, name, size, at=(0.0, 0.0), faces=(3,), which=2, a=0.0, b=1.0, much=0.95, rough=0.6, up=0.15, corner=None):
        """A print stuck on the pieces drawn between a and b: its middle at `at` metres from the face's middle (`corner`: from that corner, (-1, 1) the upper left)."""
        r, u, _ = self.part("face")
        if corner:
            hr, hu, _ = self.part("half")
            r = self.minus(r, self.math("MULTIPLY", hr, corner[0], False))
            u = self.minus(u, self.math("MULTIPLY", hu, corner[1], False))
        x = self.plus(self.math("DIVIDE", self.minus(r, at[0]), size[0], False), 0.5)
        y = self.plus(self.math("DIVIDE", self.minus(u, at[1]), size[1], False), 0.5)
        w = self.node("CombineXYZ")
        self.put(x, w.inputs[0])
        self.put(y, w.inputs[1])
        img = self.node("TexImage", extension="CLIP", interpolation="Cubic")
        img.image = bpy.data.images.load(os.path.join(PRINTS, name + ".png"), check_existing=True)
        self.put(w.outputs[0], img.inputs[0])
        f = self.mul(self.mul(img.outputs["Alpha"], self.mul(self.on(*faces), self.lot(which, a, b))), much)
        return self.over(f, img.outputs["Color"], rough, 0.0, up=up)

    def screws(self, inset=0.03, r=0.0045, least=0.10, c=(0.55, 0.55, 0.54)):
        """A screw head near each corner of the broad faces of every piece wider than `least`."""
        x, y, _ = self.part("face")
        hx, hy, _ = self.part("half")
        dx, dy = self.minus(self.far(x), self.minus(hx, inset)), self.minus(self.far(y), self.minus(hy, inset))
        d = self.math("POWER", self.plus(self.math("MULTIPLY", dx, dx, False), self.math("MULTIPLY", dy, dy, False)), 0.5, False)
        big = self.mul(self.mul(self.math("GREATER_THAN", hx, least), self.math("GREATER_THAN", hy, least)), self.part("flat")[0])
        self.over(self.mul(self.ramp(d, r * 1.9, r * 1.2), self.mul(big, 0.7)), (0.030, 0.022, 0.015), 0.8, 0.0)
        return self.over(self.mul(self.ramp(d, r, r * 0.8), big), rgb(*c), 0.4, 0.9, up=0.3)

    def years(self, dirt=0.7, dust=0.5, low=0.6, drips=0.4, far=0.03):
        """Grime in the corners, lint and dust on what looks up, the floor's dirt climbing from below, what ran down the sides."""
        corner = self.math("MAXIMUM", self.mul(self.hollow(0.012), 0.85), self.mul(self.hollow(far * 2), self.ramp(self.mid, 0.30, 0.62, 0.35, 0.85)))
        film = self.ramp(self.plus(self.mul(self.noise(2.3, 6, 0.62), 0.75), self.mul(self.fine, 0.25)), 0.46, 0.72, 0.0, 0.34)
        touched = self.mul(self.ramp(self.noise(15, 7, 0.66), 0.58, 0.72), self.ramp(self.noise(2.9, 3), 0.50, 0.62, 0.0, 0.40))
        f = self.mul(self.add(self.math("MAXIMUM", corner, film), touched), dirt)
        self.c, self.metal, self.r = self.mix(f, self.c, self.mix(0.25, GRIME, self.shade(self.base, 0.30))), self.math("SUBTRACT", self.metal, self.mul(f, 0.6)), self.add(self.r, self.mul(f, 0.22))
        if drips:
            run = self.mul(self.ramp(self.noise(24, 4, 0.55, (1, 1, 0.05)), 0.56, 0.72), self.ramp(self.noise(3.1, 4), 0.44, 0.62))
            run = self.mul(self.mul(run, self.minus(1.0, self.upward())), drips)
            self.over(run, towards(GRIME, DUST, 0.15), 0.8)
        if low:
            z = self.plus(self.height(), self.math("MULTIPLY", self.minus(self.noise(5, 5), 0.5), 0.22, False))
            f = self.mul(self.ramp(z, 0.30, 0.0), self.ramp(self.noise(17, 6, 0.65), 0.28, 0.66, 0.35, 1.0))
            self.over(self.mul(f, low), towards(DUST, GRIME, 0.35), 0.9)
        if dust:
            f = self.mul(self.mul(self.ramp(self.upward(), 0.55, 1.0), self.ramp(self.plus(self.mul(self.noise(3.6, 5), 0.65), self.mul(self.fine, 0.35)), 0.34, 0.66, 0.25, 1.0)), dust)
            self.over(f, self.mix(self.ramp(self.mid, 0.3, 0.7), times(DUST, 0.72), DUST), 0.92)
        return self

    def stains(self, much, colour, rough=None, size=5.2):
        """Here and there what was spilled, soaked in and dried: a thin dark rim, a little darker within."""
        wet = self.noise(size, 4, 0.5, twist=0.5)
        here = self.mul(self.ramp(self.noise(1.9, 2), 0.47, 0.56), much)
        rim = self.mul(self.ramp(wet, 0.578, 0.592), self.ramp(wet, 0.622, 0.596))
        self.over(self.mul(self.mul(rim, here), 0.50), colour)
        return self.over(self.mul(self.ramp(wet, 0.58, 0.64), self.mul(here, 0.26)), colour, rough)

    def rust(self, much, where=0.0):
        if not much:
            return self
        big = self.noise(9, 10, 0.72)
        f = self.ramp(big, 0.68 - 0.22 * much, 0.78 - 0.20 * much)
        if not isinstance(where, float):
            f = self.math("MAXIMUM", f, self.mul(where, self.ramp(self.mid, 0.40, 0.58, 0.0, min(1.0, 1.4 * much))))
        run = self.mul(self.mul(self.ramp(self.noise(30, 3, 0.5, (1, 1, 0.045)), 0.55, 0.70), self.ramp(big, 0.55 - 0.18 * much, 0.66 - 0.18 * much)), 0.55 * much)
        self.over(self.mul(run, self.minus(1.0, self.upward())), (0.150, 0.060, 0.024), 0.8, 0.1)
        self.over(f, self.mix(self.ramp(self.fine, 0.35, 0.65), RUST_DARK, RUST), 0.90, 0.05)
        self.h = self.plus(self.h, self.math("MULTIPLY", self.mul(f, self.tiny), 0.7, False))
        return self

    def chips(self, edge, many, under, primer=None):
        """Paint gone: along the edges, in flakes, a darker ring round each. Returns where."""
        flake = self.noise(34, 8, 0.64)
        at = self.plus(self.mul(self.edge(0.005), 0.46), self.plus(self.mul(self.fine, 0.42), self.mul(self.mid, 0.38)))
        chip = self.math("MAXIMUM", self.math("GREATER_THAN", at, 0.74 - 0.11 * edge), self.ramp(flake, 0.735 - 0.07 * many, 0.742 - 0.07 * many))
        self.over(self.mul(self.ramp(flake, 0.715 - 0.07 * many, 0.722 - 0.07 * many), 0.8), rgb(*primer) if primer else self.shade(self.base, 0.42), 0.6)
        self.over(chip, rgb(*under), 0.42, 0.95, up=-0.4)
        return chip


def paint(name, colours, rough=0.45, under=(0.56, 0.55, 0.53), chips=0.5, edge=0.8, rust=0.3, dirt=0.7, dust=0.5, low=0.6, lines=0.8, screws=False, primer=None, more=None, jitter=0.10):
    """Painted sheet and tube."""
    t = Old(name, colours, rough, jitter=jitter)
    t.over(t.mul(t.upward(), t.ramp(t.big, 0.35, 0.65, 0.0, 0.3)), t.mix(0.35, t.base, (0.30, 0.29, 0.27)), rough + 0.12)
    if screws:
        t.screws()
    if more:
        more(t)
    chip = t.chips(edge, chips, under, primer)
    t.over(t.mul(t.scratches(lines), 0.55 * lines), t.mix(0.45, t.shade(t.base, 1.35), rgb(*under)), rough + 0.1, up=-0.10)
    t.rust(rust, chip).years(dirt, dust, low)
    t.h = t.plus(t.h, t.math("MULTIPLY", t.fine, 0.18, False))
    return t.done(0.5, 0.0009, 0.0014)


def plastic(name, colours, rough=0.48, sun=0.5, dirt=0.8, dust=0.5, low=0.5, lines=0.7, edge=0.7, screws=False, more=None, grain=0.4, jitter=0.10):
    """Old housings: yellowed in patches, scuffed, cracked edges rubbed, grime in every joint."""
    t = Old(name, colours, rough, jitter=jitter)
    if sun:
        y = t.node("VectorMath", operation="MULTIPLY")
        t.put(t.c, y.inputs[0])
        y.inputs[1].default_value = (0.97, 0.80, 0.52)
        t.over(t.mul(t.ramp(t.plus(t.mul(t.noise(3.4, 5), 0.7), t.mul(t.part("own")[2], 0.3)), 0.32, 0.72), sun), y.outputs[0])
    if screws:
        t.screws(c=(0.40, 0.40, 0.39))
    if more:
        more(t)
    t.over(t.mul(t.rim(0.004), edge), t.mix(0.5, t.shade(t.base, 0.6), (0.20, 0.165, 0.125)), rough + 0.1)
    t.over(t.mul(t.scratches(lines), 0.55 * lines), t.shade(t.base, 0.55), rough + 0.18, up=-0.12)
    t.years(dirt, dust, low)
    v = t.node("TexVoronoi", feature="SMOOTH_F1")
    v.inputs["Scale"].default_value = 620
    t.put(t.at, v.inputs["Vector"])
    t.h = t.plus(t.h, t.plus(t.math("MULTIPLY", v.outputs[0], grain, False), t.math("MULTIPLY", t.fine, 0.15, False)))
    return t.done(0.4, 0.0008, 0.0012)


def steel(name, colours, rough=0.40, rust=0.3, dirt=0.6, dust=0.35, low=0.4, lines=1.0, tarnish=0.5, spangle=0.0, edge=0.6, more=None, jitter=0.14, metal=1.0):
    """Bare or plated metal; `spangle`: zinc's frost flowers; `metal`: less where it is dulled all over (a bare metal is black where a room has little to mirror)."""
    t = Old(name, colours, rough, metal, jitter=jitter)
    if spangle:
        v = t.node("TexVoronoi", feature="F1")
        v.inputs["Scale"].default_value = 85
        t.put(t.at, v.inputs["Vector"])
        s = t.node("SeparateXYZ")
        t.put(v.outputs["Color"], s.inputs[0])
        t.c = t.shade(t.c, t.ramp_to(s.outputs[0], 1 - 0.34 * spangle, 1 + 0.16 * spangle))
        t.r = t.ramp_to(s.outputs[1], rough - 0.09, rough + 0.13)
    t.over(t.mul(t.ramp(t.plus(t.mul(t.big, 0.6), t.mul(t.mid, 0.4)), 0.38, 0.62), tarnish), t.shade(t.base, 0.45), rough + 0.22)
    if more:
        more(t)
    t.over(t.mul(t.rim(0.004), edge), t.mix(0.45, t.base, (0.68, 0.67, 0.64)), rough - 0.12)
    t.over(t.mul(t.scratches(lines), 0.55 * lines), t.mix(0.35, t.base, (0.62, 0.61, 0.58)), rough + 0.12, up=-0.10)
    t.rust(rust).years(dirt, dust, low, 0.3)
    t.h = t.plus(t.h, t.math("MULTIPLY", t.fine, 0.12, False))
    return t.done(0.45, 0.0008, 0.0012)


def timber(name, light, dark, rough=0.66, ply=False, dirt=0.7, dust=0.45, low=0.6, edge=0.7, screws=None, varnish=0.0, more=None, paint_=None, jitter=0.16):
    """Planks with their grain along each, or plywood: wide figures, its edge a dark line of plies; `paint_`: its old paint (colour, how much is left, from what height up)."""
    t = Old(name, light, rough, jitter=jitter)
    a, b = t.base, t.shade(t.base, 1.0)
    d = rgb(*dark)
    if ply:
        g = t.noise_in(7.5, 5, 0.55, (0.16, 1, 1), 1.9)
        rings = t.math("FRACT", t.math("MULTIPLY", g, 9.0, False), 0.0, False)
        line = t.ramp(t.far(t.minus(rings, 0.5)), 0.0, 0.5)
    else:
        g = t.noise_in(26, 7, 0.60, (0.045, 1, 1), 0.7)
        line = t.ramp(g, 0.34, 0.66)
    fibre = t.noise_in(210, 3, 0.55, (0.025, 1, 1))
    t.c = t.mix(t.mul(line, 0.62 if ply else 0.9), b, t.mix(0.5, d, a))
    t.c = t.mix(t.ramp(fibre, 0.45, 0.72, 0.0, 0.45), t.c, d)
    if not ply:
        knot = t.node("TexVoronoi", feature="F1")
        knot.inputs["Scale"].default_value = 4.2
        v = t.node("Attribute")
        v.attribute_name = "grain"
        mp = t.node("Mapping")
        mp.inputs["Scale"].default_value = (0.55, 1, 1)
        t.put(v.outputs["Vector"], mp.inputs[0])
        t.put(mp.outputs[0], knot.inputs["Vector"])
        t.over(t.ramp(knot.outputs["Distance"], 0.085, 0.045, 0.0, 0.8), times(d, 0.40), up=-0.2)
    else:
        t.over(t.mul(t.minus(1.0, t.part("flat")[0]), 0.75), times(d, 0.62), rough + 0.1)
    if varnish:
        gone = t.ramp(t.plus(t.mul(t.big, 0.6), t.mul(t.mid, 0.4)), 0.42, 0.60)
        t.over(t.mul(t.minus(1.0, gone), varnish), t.shade(t.c, 0.72), 0.34)
    if paint_:
        c, left, above = paint_
        gone = t.plus(t.plus(t.mul(t.noise_in(42, 8, 0.70, (0.07, 1, 1)), 0.62), t.mul(t.noise(5, 4), 0.38)), t.mul(t.edge(0.008), 0.16))
        keep = t.ramp(gone, 0.535 + 0.10 * left, 0.515 + 0.10 * left)
        keep = t.mul(keep, t.math("GREATER_THAN", t.height(), above))
        t.over(t.mul(keep, 0.94), t.shade(rgb(*c), t.ramp_to(t.fine, 0.8, 1.05)), 0.6, up=0.25)
    # rings of mugs, spilled tea, hands' grease
    t.stains(1.0, times(d, 0.50), rough - 0.12)
    if screws is None:
        screws = ply
    if screws:
        t.screws(0.028)
    if more:
        more(t)
    t.over(t.mul(t.rim(0.005), edge), t.mix(0.5, t.shade(t.base, 1.15), d), rough - 0.12)
    t.years(dirt, dust, low, 0.25)
    t.h = t.plus(t.h, t.plus(t.math("MULTIPLY", g, 0.5, False), t.math("MULTIPLY", fibre, 0.4, False)))
    return t.done(0.45, 0.0011, 0.0018, 0.35)


def card(name, colour=(0.60, 0.465, 0.31), dirt=0.55, labels=True):
    """Cartons: taped along their lids, dented, each with its own sticker."""
    t = Old(name, colour, 0.88, jitter=0.16)
    r, u, _ = t.part("face")
    hr, hu, deep = t.part("half")
    wave = t.noise_in(300, 1, 0.5, (1, 0.02, 0.02))
    t.h = t.math("MULTIPLY", wave, 0.5, False)
    wide = t.math("GREATER_THAN", hr, hu)                         # (the lid's seam runs along its longer side)
    across = t.ramp_free(wide, 0, 1)
    across = t.plus(t.math("MULTIPLY", t.far(u), across, False), t.math("MULTIPLY", t.far(r), t.minus(1.0, across), False))
    lid = t.on(4, 5)
    t.over(t.mul(t.ramp(across, 0.0022, 0.0008), lid), times(rgb(*colour), 0.16), up=-0.8)
    down = t.mul(t.mul(t.ramp(t.far(r), 0.0262, 0.0255), t.math("GREATER_THAN", u, t.minus(hu, 0.07))), t.math("LESS_THAN", hr, t.plus(deep, 0.002)))
    strip = t.math("MAXIMUM", t.mul(t.ramp(across, 0.0262, 0.0255), lid), t.mul(down, t.on(0, 1, 2, 3)))
    strip = t.mul(strip, t.lot(0, 0.0, 0.8))
    t.over(t.mul(strip, 0.80), t.mix(t.part("own")[1], rgb(0.56, 0.38, 0.17), rgb(0.36, 0.245, 0.135)), 0.24, up=0.2)
    if labels:
        for k, (n, size) in enumerate((("tag0", (0.13, 0.0484)), ("tag1", (0.14, 0.052)), ("tag2", (0.12, 0.0446)), ("hazard", (0.085, 0.085)), ("plate", (0.11, 0.0367)))):
            t.label(n, size, (-0.10 if k % 2 else 0.10, 0.055), faces=(0, 1, 2, 3), which=2, a=k * 0.19, b=k * 0.19 + 0.17, corner=(1 if k % 2 else -1, -1))
    t.over(t.mul(t.rim(0.006), 0.7), t.shade(t.base, 1.28), 0.95)
    crease = t.node("TexVoronoi", feature="DISTANCE_TO_EDGE")
    crease.inputs["Scale"].default_value = 5.0
    t.put(t.at, crease.inputs["Vector"])
    f = t.mul(t.ramp(crease.outputs[0], 0.020, 0.004), t.ramp(t.noise(6, 4), 0.52, 0.66))
    t.over(t.mul(f, 0.35), t.shade(t.base, 0.62), up=-0.5)
    t.stains(1.0, t.shade(t.base, 0.5))
    t.years(dirt, 0.55, 0.7, 0.0)
    return t.done(0.5, 0.0011, 0.0022, 0.25)


def cloth(name, colours, weave=150, rough=0.93, dirt=0.8, dust=0.35, low=0.5, edge=0.6, fade=0.5, stripe=None, more=None, deep=0.0016, jitter=0.12):
    """Cloth and canvas: its threads, faded folds, tide marks of old wet."""
    t = Old(name, colours, rough, jitter=jitter)
    if stripe:
        c, wide, every, axis = stripe
        x = t.part("grain")[axis]
        f = t.math("FRACT", t.math("DIVIDE", x, every, False), 0.0, False)
        t.over(t.mul(t.ramp(f, 0.0, 0.01), t.ramp(f, wide / every + 0.01, wide / every)), rgb(*c))
        t.over(t.mul(t.ramp(f, wide / every + 0.10, wide / every + 0.11), t.ramp(f, wide / every + 0.19, wide / every + 0.18)), rgb(*c))
    t.over(t.mul(t.ramp(t.noise(3.2, 5), 0.38, 0.66), t.mul(t.upward(), fade)), t.mix(0.35, t.base, (0.42, 0.40, 0.36)))
    t.stains(0.9, t.shade(t.base, 0.45))
    if more:
        more(t)
    t.over(t.mul(t.rim(0.006), edge), t.mix(0.55, t.base, (0.50, 0.48, 0.43)))
    t.years(dirt, dust, low, 0.0, 0.05)
    warp = None
    for d, s in (("X", weave), ("Y", weave), ("Z", weave)):
        q = t.node("TexWave", bands_direction=d)
        q.inputs["Scale"].default_value, q.inputs["Distortion"].default_value = s, 0.5
        t.put(t.at, q.inputs["Vector"])
        warp = q.outputs[1] if warp is None else t.plus(warp, q.outputs[1])
    t.h = t.plus(t.h, t.plus(t.math("MULTIPLY", warp, 0.20, False), t.math("MULTIPLY", t.noise(26, 6), 1.1, False)))
    return t.done(0.6, deep, 0.0025, 0.2)


def rubber(name, colours=(0.120, 0.120, 0.123), rough=0.66, dirt=0.6, dust=0.5, low=0.5, edge=0.6):
    t = Old(name, colours, rough, jitter=0.25)
    t.over(t.ramp(t.big, 0.34, 0.66, 0.0, 0.5), t.mix(0.3, t.base, (0.11, 0.11, 0.11)))
    t.over(t.mul(t.rim(0.004), edge), t.mix(0.35, t.shade(t.base, 1.7), (0.17, 0.165, 0.16)), rough - 0.12)
    t.years(dirt, dust, low, 0.0)
    t.h = t.plus(t.h, t.math("MULTIPLY", t.fine, 0.3, False))
    return t.done(0.4, 0.0008, 0.0012, 0.35)


def tins(name, colours, band=0.72):
    """Food tins: each its own faded label round it, its rims and lid bare."""
    t = Old(name, (0.66, 0.66, 0.64), 0.34, 1.0, jitter=0.1)
    own = t.part("own")
    r = t.node("ValToRGB")
    e = r.color_ramp
    e.interpolation = "CONSTANT"
    for i, c in enumerate(colours):
        p = e.elements[i] if i < 2 else e.elements.new(i / len(colours))
        p.position, p.color = i / len(colours), (*rgb(*c), 1)
    t.put(own[2], r.inputs[0])
    _, u, _ = t.part("face")
    _, hu, _ = t.part("half")
    share = t.math("DIVIDE", t.far(u), hu, False)
    side = t.on(0, 1, 2, 3)
    t.over(t.mul(t.ramp(share, band + 0.01, band), side), r.outputs[0], 0.55, 0.0, up=0.1)
    t.over(t.mul(t.mul(t.ramp(share, 0.30, 0.28), side), 0.85), rgb(0.80, 0.76, 0.66), 0.55, 0.0)
    t.over(t.mul(t.mul(t.ramp(share, 0.11, 0.09), side), 0.8), t.shade(r.outputs[0], 0.55), 0.55, 0.0)
    t.rust(0.35).years(0.6, 0.5, 0.0, 0.0)
    return t.done(0.4, 0.0007, 0.0010)


def paper(name, colour=(0.78, 0.745, 0.65), written=0.7, labels=()):
    """Sheets and cards, written over by hand in rows."""
    t = Old(name, colour, 0.90, jitter=0.16)
    r, u, _ = t.part("face")
    hr, hu, _ = t.part("half")
    if written:
        row = t.math("FRACT", t.math("MULTIPLY", u, 78.0, False), 0.0, False)
        n = t.node("TexNoise")
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = 1.0, 2
        w = t.node("CombineXYZ")
        t.put(t.math("MULTIPLY", r, 190.0, False), w.inputs[0])
        t.put(t.math("MULTIPLY", t.math("FLOOR", t.math("MULTIPLY", u, 78.0, False), 0.0, False), 7.3, False), w.inputs[1])
        t.put(t.math("MULTIPLY", t.part("own")[0], 50.0, False), w.inputs[2])
        t.put(w.outputs[0], n.inputs["Vector"])
        ink = t.mul(t.mul(t.ramp(t.far(t.minus(row, 0.45)), 0.27, 0.20), t.ramp(n.outputs[0], 0.47, 0.50)),
                    t.mul(t.ramp(t.far(r), t.minus(hr, 0.010), t.minus(hr, 0.014)), t.ramp(t.far(u), t.minus(hu, 0.012), t.minus(hu, 0.016))))
        t.over(t.mul(t.mul(ink, t.part("flat")[0]), written), (0.045, 0.050, 0.085), 0.8)
    for args in labels:
        t.label(**args)
    t.over(t.mul(t.rim(0.004), 0.5), t.shade(t.base, 0.7))
    t.stains(1.0, t.shade(t.base, 0.5), size=11.0)
    t.years(0.5, 0.3, 0.0, 0.0)
    return t.done(0.35, 0.0006, 0.0008, 0.2)


def braid(name, colours, wide=0.052):
    """A round rug plaited of old clothes and sewn up in a coil: every turn its own rag, three strands wide."""
    t = Old(name, colours[0], 0.95)
    s = t.node("SeparateXYZ")
    t.put(t.at, s.inputs[0])
    x, y = s.outputs[0], s.outputs[1]
    d = t.math("POWER", t.plus(t.math("MULTIPLY", x, x, False), t.math("MULTIPLY", y, y, False)), 0.5, False)
    round_ = t.math("DIVIDE", t.math("ARCTAN2", y, x, False), 6.283185, False)
    turns = t.plus(t.math("DIVIDE", d, wide, False), round_)      # (a coil, not rings)
    ring, in_ = t.math("FLOOR", turns, 0.0, False), t.math("FRACT", turns, 0.0, False)
    along = t.math("MULTIPLY", t.math("MULTIPLY", t.plus(ring, 0.5), wide, False), t.math("MULTIPLY", round_, 6.283185, False), False)
    lot = t.node("TexWhiteNoise", noise_dimensions="2D")
    w = t.node("CombineXYZ")
    t.put(t.math("FLOOR", t.math("DIVIDE", ring, 2.0, False), 0.0, False), w.inputs[0])
    t.put(t.math("FLOOR", t.plus(t.math("DIVIDE", along, 2.3, False), t.math("MULTIPLY", ring, 0.37, False)), 0.0, False), w.inputs[1])
    t.put(w.outputs[0], lot.inputs["Vector"])
    ramp = t.node("ValToRGB")
    e = ramp.color_ramp
    e.interpolation = "CONSTANT"
    for i, c in enumerate(colours):
        p = e.elements[i] if i < 2 else e.elements.new(i / len(colours))
        p.position, p.color = i / len(colours), (*rgb(*c), 1)
    t.put(lot.outputs["Value"], ramp.inputs[0])
    t.base = ramp.outputs[0]
    t.c = t.mix(t.ramp(t.mid, 0.3, 0.7, 0.0, 0.5), t.base, t.shade(t.base, 0.68))
    strand = None
    for side in (1, -1):                                          # (two sets of strands crossing in a V)
        k = t.math("SINE", t.math("MULTIPLY", t.plus(along, t.math("MULTIPLY", t.far(t.minus(in_, 0.5)), side * 0.045, False)), 6.283185 / 0.034, False), 0.0, False)
        strand = k if strand is None else t.math("MAXIMUM", strand, k)
    lump = t.ramp(strand, -0.2, 1.0)
    gap = t.ramp(t.far(t.minus(in_, 0.5)), 0.43, 0.50)
    t.over(t.mul(t.minus(1.0, lump), 0.55), t.shade(t.base, 0.42))
    t.over(t.mul(gap, 0.85), t.shade(t.base, 0.22))
    t.over(t.mul(t.ramp(t.noise(1.5, 4), 0.46, 0.66), 0.35), times(DUST, 0.8))    # (trodden grey across its middle)
    t.stains(0.9, t.shade(t.base, 0.4), size=3.0)
    t.h = t.plus(t.math("MULTIPLY", lump, 1.0, False), t.plus(t.math("MULTIPLY", gap, -1.6, False), t.math("MULTIPLY", t.noise(190, 3), 0.5, False)))
    return t.done(0.8, 0.0050, 0.0, 0.15)


def duct(name, colour=(0.60, 0.61, 0.61)):
    """Duct tape: a little shiny, ribbed, its edges black."""
    t = Old(name, colour, 0.40, jitter=0.1)
    t.over(t.mul(t.rim(0.003), 0.9), (0.050, 0.045, 0.040), 0.7)
    t.years(0.8, 0.3, 0.0, 0.0)
    t.h = t.plus(t.h, t.plus(t.math("MULTIPLY", t.noise(420, 2), 0.4, False), t.math("MULTIPLY", t.mid, 0.8, False)))
    return t.done(0.5, 0.0008, 0.0008)


def concrete(name, colour=(0.50, 0.49, 0.47), rough=0.92):
    t = Old(name, colour, rough, jitter=0.12)
    holes = t.node("TexVoronoi", feature="F1")
    holes.inputs["Scale"].default_value = 75
    t.put(t.at, holes.inputs["Vector"])
    t.over(t.mul(t.ramp(holes.outputs["Distance"], 0.16, 0.08), t.ramp(t.mid, 0.50, 0.58)), t.shade(t.base, 0.35), up=-1.2)
    t.over(t.mul(t.rim(0.010), 0.8), t.shade(t.base, 1.25))
    t.years(0.7, 0.4, 0.7, 0.6)
    t.h = t.plus(t.h, t.math("MULTIPLY", t.noise(60, 8, 0.7), 1.4, False))
    return t.done(0.6, 0.0020, 0.0040, 0.25)


def dark(name, colour=(0.075, 0.075, 0.078), rough=0.78):
    """The gaps, the insides."""
    t = Old(name, colour, rough, jitter=0.1)
    t.years(0.4, 0.4, 0.3, 0.0)
    return t.done(0.2, 0.0006, 0.0)
