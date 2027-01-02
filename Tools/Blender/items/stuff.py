"""What the handled things (backpack items) are made of: worn plastic, painted and bare metal, rubber, cloth, paper, wood, glass, food — each a
material whose colour, relief, metal and roughness items/bake.py bakes into the thing's own maps. Sizes are metres: these things are 5–40 cm long, seen
from half a metre. `prints`: pictures laid on the material before its wear (items/prints.py draws them, items/looks.py says where)."""
import os

import bpy

from linus.stuff import Tree

GRIME = (0.022, 0.017, 0.012)
DUSTY = (0.230, 0.200, 0.160)
MOVED = [0.0, 0.0]                                               # how far the exported model stands from its script's own middle (items/looks.py `moved`)


def rgb(r, g, b):
    """A colour as one sees it in a picture (sRGB), in the renderer's light."""
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in (r, g, b))


def times(c, k):
    return tuple(min(1.0, x * k) for x in c)


def towards(c, d, k):
    return tuple(x + (y - x) * k for x, y in zip(c, d))


class Worn(Tree):
    """A material under work: its colour `c`, roughness `r`, `metal` and height `h` go through the years one after another."""

    def __init__(self, name, c, r, m=0.0, prints=()):
        super().__init__(name)
        self.big, self.mid, self.fine, self.tiny = self.noise(13, 5), self.noise(44, 6), self.noise(150, 6), self.noise(560, 3)
        self.c, self.r, self.metal, self.h = self.mix(self.ramp(self.mid, 0.32, 0.70, 0.0, 0.22), c, times(c, 0.70)), r, m, 0.0
        self.prints = prints

    def mul(self, a, b):
        return self.math("MULTIPLY", a, b)

    def add(self, a, b):
        return self.math("ADD", a, b)

    def plus(self, a, b):
        return self.math("ADD", a, b, False)

    def over(self, f, c=None, r=None, m=None, up=0.0):
        """Something laid over what is there, `f` how much of it: its own colour, roughness, metal; `up` millimetres higher (or lower)."""
        if c is not None:
            self.c = self.mix(f, self.c, c)
        if r is not None:
            self.r = self.ramp(f, 0, 1, self.r, r)
        if m is not None:
            self.metal = self.ramp(f, 0, 1, self.metal, m)
        if up:
            self.h = self.plus(self.h, self.math("MULTIPLY", f, up, False))
        return self

    def printed(self, worn=0.35):
        """The pictures printed or stuck on it, a little of them rubbed away."""
        for p in self.prints:
            colour, alpha = self.picture(p)
            rub = p.get("worn", worn)
            stays = self.ramp(self.plus(self.fine, self.mul(self.big, 0.5)), 0.52 + 0.45 * (1 - rub), 0.50 + 0.45 * (1 - rub))
            f = self.mul(alpha, stays) if not p.get("sticker") else alpha
            self.over(f, colour, p.get("rough"), 0.0 if p.get("sticker") else None, up=0.10 if p.get("sticker") else 0.0)
        return self

    def picture(self, p):
        """One print's colour and where it is: `to` the face it lies on ("+z"), `at` its middle, `size` along the picture's own right and up, `turn` quarter
        turns; or `wrap` the axis it goes round ("x"), the picture's foot and head at `span`, `share` of the way round it goes, `start` where it begins."""
        s = self.node("SeparateXYZ")
        self.put(self.at, s.inputs[0])
        axis = {k: self.math("SUBTRACT", o, d, False) if d else o for k, o, d in zip("xyz", s.outputs, (*MOVED, 0.0))}
        if "wrap" in p:
            along, (a, b) = p["wrap"], {"x": "yz", "y": "zx", "z": "xy"}[p["wrap"]]
            ca, cb = p.get("axis", (0.0, 0.0))
            turn = self.math("DIVIDE", self.math("ARCTAN2", self.math("SUBTRACT", axis[b], cb, False), self.math("SUBTRACT", axis[a], ca, False), False), 6.283185, False)
            u = self.math("FRACT", self.math("ADD", turn, 1.0 - p.get("start", 0.0), False), 0.0, False)
            u = self.math("DIVIDE", u, p.get("share", 1.0), False)
            if p.get("flip"):
                u = self.math("SUBTRACT", 1.0, u, False)
            lo, hi = p["span"]
            v = self.ramp_free(axis[along], lo, hi)
            facing = 1.0
            if "within" in p:    # (only this near its axis: another piece of the same part keeps its own)
                out = self.math("POWER", self.add(self.math("POWER", self.math("SUBTRACT", axis[a], ca, False), 2, False), self.math("POWER", self.math("SUBTRACT", axis[b], cb, False), 2, False)), 0.5, False)
                facing = self.ramp(out, p["within"], p["within"] * 0.995)
            if p.get("sides", True):
                n = self.node("SeparateXYZ")
                self.put(self.node("NewGeometry").outputs["Normal"], n.inputs[0])
                end = self.math("ABSOLUTE", n.outputs["xyz".index(along)], 0.0, False)
                facing = self.mul(facing, self.ramp(end, 0.80, 0.70))
        else:
            side, way = p["to"][1], 1.0 if p["to"][0] == "+" else -1.0
            # (the picture's right and up, looking at that face from outside)
            right, up = {"+z": (("x", 1), ("y", 1)), "-z": (("x", -1), ("y", 1)), "-y": (("x", 1), ("z", 1)), "+y": (("x", -1), ("z", 1)),
                         "+x": (("y", 1), ("z", 1)), "-x": (("y", -1), ("z", 1))}[p["to"]]
            for _ in range(p.get("turn", 0) % 4):
                right, up = up, (right[0], -right[1])
            at = dict(zip("xyz", p["at"]))
            w, h = p["size"]
            u = self.plus(self.math("DIVIDE", self.math("SUBTRACT", axis[right[0]], at[right[0]], False), w * right[1], False), 0.5)
            v = self.plus(self.math("DIVIDE", self.math("SUBTRACT", axis[up[0]], at[up[0]], False), h * up[1], False), 0.5)
            n = self.node("SeparateXYZ")
            self.put(self.node("NewGeometry").outputs["Normal"], n.inputs[0])
            facing = self.ramp(self.math("MULTIPLY", n.outputs["xyz".index(side)], way, False), p.get("facing", 0.55), p.get("facing", 0.55) + 0.1)
            if "deep" in p:      # (only as far from the face's height as this: what lies lower keeps its own colour)
                off = self.math("ABSOLUTE", self.math("SUBTRACT", axis[side], at[side], False), 0.0, False)
                facing = self.mul(facing, self.ramp(off, p["deep"], p["deep"] * 0.9))
        where = self.node("CombineXYZ")
        self.put(u, where.inputs[0])
        self.put(v, where.inputs[1])
        img = self.node("TexImage", extension="REPEAT" if p.get("repeat") else "CLIP", interpolation="Cubic")
        img.image = bpy.data.images.load(p["file"], check_existing=True)
        self.put(where.outputs[0], img.inputs[0])
        return img.outputs["Color"], self.mul(self.mul(img.outputs["Alpha"], facing), p.get("much", 0.94))

    def ramp_free(self, f, a, z):
        r = self.node("MapRange", clamp=False)
        for i, v in enumerate((f, a, z, 0.0, 1.0)):
            self.put(v, r.inputs[i])
        return r.outputs[0]

    def rim(self, radius):
        """The outer edges where hands and bags rubbed it, in patches."""
        return self.mul(self.edge(radius), self.ramp(self.plus(self.mul(self.mid, 0.6), self.mul(self.fine, 0.4)), 0.36, 0.56))

    def scratches(self, many=1.0):
        """Thin lines lying every way, in groups."""
        f = None
        for k, (turn, long) in enumerate((((0.3, 0.2, 0.9), (0.035, 1, 1)), ((1.1, 0.4, -0.6), (1, 0.04, 1)), ((-0.5, 1.2, 0.2), (1, 1, 0.045)))):
            mp = self.node("Mapping")
            mp.inputs["Rotation"].default_value, mp.inputs["Scale"].default_value = turn, long
            mp.inputs["Location"].default_value = (k * 3.1, k * 1.7, 0)
            self.put(self.at, mp.inputs[0])
            n = self.node("TexNoise")
            n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = 420, 2
            self.put(mp.outputs[0], n.inputs["Vector"])
            line = self.ramp(n.outputs[0], 0.685 - 0.02 * many, 0.715 - 0.02 * many)
            f = line if f is None else self.math("MAXIMUM", f, line)
        return self.mul(f, self.ramp(self.big, 0.42, 0.62, 0.15, 1.0))

    def grime(self, much, far=0.010, colour=GRIME, rough=0.25):
        """Dirt in the hollows, a film of it in patches, finger marks."""
        f = self.add(self.hollow(far), self.ramp(self.mul(self.plus(self.mid, 0.12), self.plus(self.big, 0.12)), 0.33, 0.56, 0.0, 0.45))
        f = self.mul(f, much)
        self.c = self.mix(f, self.c, colour)
        self.metal = self.math("SUBTRACT", self.metal, self.mul(f, 0.7))
        self.r = self.add(self.r, self.mul(f, rough))
        return self

    def dust(self, much):
        f = self.mul(self.mul(self.upward(), self.ramp(self.plus(self.mul(self.big, 0.6), self.mul(self.fine, 0.4)), 0.38, 0.66)), much)
        return self.over(f, DUSTY, 0.85)

    def done(self, bump=0.5, deep=0.0010, round_=0.0008, ior=None):
        """The material; `round_`: how wide its sharp edges catch the light."""
        self.r = self.add(self.r, self.ramp(self.fine, 0.3, 0.7, -0.05, 0.05)) if isinstance(self.r, bpy.types.NodeSocket) else self.ramp(self.fine, 0.3, 0.7, self.r - 0.05, self.r + 0.05)
        b = self.node("Bump")
        b.inputs["Strength"].default_value, b.inputs["Distance"].default_value = bump, deep
        self.put(self.h, b.inputs["Height"])
        if round_:
            v = self.node("Bevel", samples=8)
            v.inputs[0].default_value = round_
            self.put(v.outputs[0], b.inputs["Normal"])
        self.put(b.outputs[0], self.b.inputs["Normal"])
        self.set(Base_Color=self.c, Metallic=self.metal, Roughness=self.r)
        if ior is not None:
            self.set(Specular_IOR_Level=ior)
        return self.m


# --------------------------------------------------------------------------- the materials: each takes its colour as a picture shows it (sRGB)

def plastic(name, c, rough=0.45, edge=0.7, dirt=0.6, sun=0.0, grain=0.35, lines=0.6, dust=0.15, prints=(), round_=0.0008, worn=0.35):
    """Moulded plastic: its edges polished pale (or dirty where it is pale itself), scratched, yellowed by the sun, grimy in its joints."""
    c = rgb(*c)
    t = Worn(name, c, rough, prints=prints)
    if sun:
        t.over(t.mul(t.ramp(t.plus(t.mul(t.big, 0.7), t.mul(t.upward(), 0.3)), 0.35, 0.75), sun), (c[0] * 0.96, c[1] * 0.80, c[2] * 0.48))
    t.printed(worn)
    pale = sum(c) / 3 > 0.25
    t.over(t.mul(t.rim(0.0016), edge), towards(times(c, 0.55), (0.16, 0.13, 0.10), 0.35) if pale else towards(times(c, 1.9), (0.34, 0.33, 0.31), 0.22), rough - 0.10)
    t.over(t.mul(t.scratches(lines), 0.55 * lines), times(c, 0.55) if pale else towards(times(c, 1.6), (0.35, 0.34, 0.33), 0.30), rough + 0.18, up=-0.12)
    t.grime(dirt).dust(dust)
    v = t.node("TexVoronoi", feature="SMOOTH_F1")
    v.inputs["Scale"].default_value = 900
    t.put(t.at, v.inputs["Vector"])
    t.h = t.plus(t.h, t.plus(t.math("MULTIPLY", v.outputs[0], grain, False), t.math("MULTIPLY", t.fine, 0.12, False)))
    return t.done(0.35, 0.0006, round_)


def painted(name, c, rough=0.42, under=(0.60, 0.59, 0.57), chips=0.5, edge=0.9, rust=0.2, dirt=0.7, lines=0.8, dust=0.2, prints=(), round_=0.0010, primer=None):
    """Painted metal: chipped at its edges down to the bare metal (`under`), rust creeping from the chips."""
    c = rgb(*c)
    t = Worn(name, c, rough, prints=prints)
    t.over(t.mul(t.upward(), t.ramp(t.big, 0.35, 0.65, 0.0, 0.25)), towards(times(c, 1.15), (0.35, 0.34, 0.32), 0.25), rough + 0.12)
    t.printed(0.45)
    chip = t.math("MAXIMUM", t.mul(t.math("GREATER_THAN", t.plus(t.mul(t.edge(0.0020), 0.42), t.plus(t.mul(t.fine, 0.45), t.mul(t.mid, 0.35))), 0.72 - 0.10 * edge), 1.0),
                  t.ramp(t.noise(62, 7, 0.62), 0.735 - 0.05 * chips, 0.745 - 0.05 * chips))
    ring = t.ramp(t.noise(62, 7, 0.62), 0.715 - 0.05 * chips, 0.725 - 0.05 * chips)
    t.over(t.mul(ring, 0.8), rgb(*primer) if primer else times(c, 0.45), rough + 0.15)
    t.over(chip, rgb(*under), 0.38, 0.95, up=-0.25)
    t.over(t.mul(t.scratches(lines), 0.6 * lines), towards(times(c, 1.4), rgb(*under), 0.45), rough + 0.1, up=-0.10)
    _rust(t, rust, chip)
    t.grime(dirt).dust(dust)
    t.h = t.plus(t.h, t.math("MULTIPLY", t.fine, 0.16, False))
    return t.done(0.5, 0.0007, round_)


def _rust(t, rust, where=0.0):
    if not rust:
        return
    spots = t.ramp(t.noise(30, 9, 0.70), 0.70 - 0.17 * rust, 0.78 - 0.16 * rust)
    f = t.add(t.mul(where, t.ramp(t.mid, 0.40, 0.58, 0.0, rust)), spots) if not isinstance(where, float) else spots
    t.over(f, t.mix(t.ramp(t.fine, 0.35, 0.65), (0.060, 0.024, 0.011), (0.230, 0.085, 0.027)), 0.88, 0.05)
    t.h = t.plus(t.h, t.math("MULTIPLY", t.mul(f, t.tiny), 0.45, False))


def metal(name, c, rough=0.34, rust=0.1, dirt=0.6, lines=1.0, tarnish=0.25, brushed=None, prints=(), round_=0.0008, edge=0.6, dust=0.1):
    """Bare or plated metal: `c` what it gives back, dulled in patches (`tarnish`), scratched, its edges bright; `brushed`: the way it was ground ("x")."""
    c = rgb(*c)
    t = Worn(name, c, rough, 1.0, prints)
    t.over(t.mul(t.ramp(t.plus(t.mul(t.big, 0.6), t.mul(t.mid, 0.4)), 0.38, 0.62), tarnish), times(c, 0.42), rough + 0.24)
    t.printed(0.4)
    if brushed:
        way = {"x": (0.02, 1, 1), "y": (1, 0.02, 1), "z": (1, 1, 0.02)}[brushed]
        g = t.noise(700, 2, 0.5, way)
        t.h = t.plus(t.h, t.math("MULTIPLY", g, 0.20, False))
        t.r = t.add(t.r, t.ramp(g, 0.35, 0.65, 0.0, 0.10))
    t.over(t.mul(t.rim(0.0014), edge), towards(c, (0.85, 0.84, 0.82), 0.45), rough - 0.12)
    t.over(t.mul(t.scratches(lines), 0.55 * lines), towards(c, (0.80, 0.79, 0.77), 0.35), rough + 0.12, up=-0.10)
    _rust(t, rust)
    t.grime(dirt).dust(dust)
    t.h = t.plus(t.h, t.math("MULTIPLY", t.fine, 0.10, False))
    return t.done(0.45, 0.0006, round_)


def rubber(name, c=(0.115, 0.115, 0.118), rough=0.72, dirt=0.6, cracks=0.4, dust=0.35, edge=0.7, prints=(), round_=0.0010):
    """Rubber gone grey and dull, its edges scuffed, fine cracks where it bends."""
    c = rgb(*c)
    t = Worn(name, c, rough, prints=prints)
    t.over(t.ramp(t.big, 0.34, 0.66, 0.0, 0.55), towards(times(c, 1.5), (0.10, 0.10, 0.10), 0.3))
    t.printed(0.3)
    t.over(t.mul(t.rim(0.0018), edge * 0.8), towards(times(c, 1.9), (0.20, 0.19, 0.18), 0.35), rough - 0.14)
    if cracks:
        v = t.node("TexVoronoi", feature="DISTANCE_TO_EDGE")
        v.inputs["Scale"].default_value = 330
        t.put(t.at, v.inputs["Vector"])
        gap = t.mul(t.ramp(v.outputs[0], 0.06, 0.015), t.ramp(t.mid, 0.66 - 0.16 * cracks, 0.76 - 0.14 * cracks))
        t.over(t.mul(gap, 0.8), times(c, 0.35), up=-0.5)
    t.grime(dirt).dust(dust)
    t.h = t.plus(t.h, t.math("MULTIPLY", t.fine, 0.35, False))
    return t.done(0.45, 0.0007, round_, 0.35)


def _weave(t, scale):
    """Threads along the three axes, each only where the surface runs across it (along it, a thread would draw contour lines)."""
    n = t.node("SeparateXYZ")
    t.put(t.node("NewGeometry").outputs["Normal"], n.inputs[0])
    h = 0.0
    for d, flat in zip("XYZ", n.outputs):
        q = t.node("TexWave", bands_direction=d)
        q.inputs["Scale"].default_value, q.inputs["Distortion"].default_value = scale, 0.6
        t.put(t.at, q.inputs["Vector"])
        h = t.plus(h, t.math("MULTIPLY", q.outputs[1], t.ramp(t.math("ABSOLUTE", flat, 0.0, False), 0.92, 0.55), False))
    return h


def cloth(name, c, c2=None, weave=330, rough=0.92, edge=0.5, dirt=0.7, stain=0.5, prints=(), deep=0.0009, fuzz=0.3, round_=0.0012):
    """Cloth, knit or gauze: two shades of its thread, faded on its edges, a dried stain with its dark rim."""
    c, c2 = rgb(*c), rgb(*(c2 or times(c, 0.78)))
    t = Worn(name, c, rough, prints=prints)
    w = _weave(t, weave)
    t.over(t.ramp(t.mid, 0.32, 0.70, 0.0, 0.8), c2)
    t.over(t.ramp(w, 1.2, 0.35, 0.0, 0.45), times(c2, 0.55))
    t.printed(0.25)
    t.over(t.mul(t.rim(0.0025), edge), towards(times(c, 1.25), (0.5, 0.48, 0.44), 0.25))
    wet = t.noise(17, 4, 0.5, twist=0.6)
    rim = t.mul(t.ramp(wet, 0.580, 0.600), t.ramp(wet, 0.650, 0.610))
    t.over(t.mul(t.add(t.mul(rim, 0.55), t.ramp(wet, 0.58, 0.62, 0.0, 0.25)), stain), times(towards(c, (0.20, 0.13, 0.07), 0.6), 0.55))
    t.grime(dirt, 0.014, rough=0.0)
    t.h = t.plus(t.math("MULTIPLY", w, 0.30, False), t.plus(t.math("MULTIPLY", t.fine, 0.5, False), t.math("MULTIPLY", t.tiny, fuzz, False)))
    return t.done(0.6, deep, round_, 0.2)


def paper(name, c, rough=0.86, dirt=0.5, stain=0.5, edge=0.6, creases=0.5, prints=(), fibre=0.3, worn=0.25, round_=0.0006, gloss=None, folds=()):
    """Paper or card: yellowed towards its edges, creased, a coffee stain; `gloss`: its print is varnished; `folds`: where it was folded flat, ("x", metres) each."""
    c = rgb(*c)
    t = Worn(name, c, rough, prints=prints)
    t.over(t.ramp(t.big, 0.36, 0.68, 0.0, 0.5), (c[0] * 0.90, c[1] * 0.78, c[2] * 0.58))
    t.printed(worn)
    if gloss:
        t.r = gloss
    v = t.node("TexVoronoi", feature="DISTANCE_TO_EDGE")
    v.inputs["Scale"].default_value = 26
    warp = t.node("VectorMath", operation="ADD")
    t.put(t.at, warp.inputs[0])
    k = t.node("VectorMath", operation="SCALE")
    k.inputs["Scale"].default_value = 0.025
    n = t.node("TexNoise")
    n.inputs["Scale"].default_value = 20
    t.put(t.at, n.inputs["Vector"])
    t.put(n.outputs["Color"], k.inputs[0])
    t.put(k.outputs[0], warp.inputs[1])
    t.put(warp.outputs[0], v.inputs["Vector"])
    fold = t.mul(t.ramp(v.outputs[0], 0.020, 0.003), t.ramp(t.mid, 0.40, 0.58, 0.0, creases))
    t.over(t.mul(fold, 0.55), towards(c, (0.75, 0.72, 0.66), 0.5), rough, up=-0.5)
    if folds:
        axes = t.node("SeparateXYZ")
        t.put(t.at, axes.inputs[0])
        for axis, place in folds:
            off = t.math("ABSOLUTE", t.plus(t.math("SUBTRACT", axes.outputs["xyz".index(axis)], place, False), t.math("MULTIPLY", t.plus(t.mid, -0.5), 0.0016, False)), 0.0, False)
            line = t.ramp(off, 0.0011, 0.0002)
            t.over(t.mul(line, t.ramp(t.fine, 0.25, 0.65, 0.35, 0.9)), towards(times(c, 1.3), (0.72, 0.68, 0.60), 0.6), rough, up=-0.9)
            t.over(t.ramp(off, 0.007, 0.001, 0.0, 0.25), times(c, 0.55))
    t.over(t.mul(t.rim(0.0020), edge), towards(times(c, 0.9), (0.60, 0.52, 0.40), 0.55), rough)
    wet = t.noise(12, 4, 0.5, twist=0.5)
    t.over(t.mul(t.add(t.mul(t.mul(t.ramp(wet, 0.585, 0.600), t.ramp(wet, 0.640, 0.608)), 0.7), t.ramp(wet, 0.59, 0.62, 0.0, 0.22)), stain), (0.190, 0.110, 0.050))
    t.grime(dirt, 0.010, rough=0.0)
    t.h = t.plus(t.h, t.plus(t.math("MULTIPLY", t.fine, fibre, False), t.math("MULTIPLY", t.mid, 0.8, False)))
    return t.done(0.45, 0.0008, round_, 0.3)


def wood(name, light, dark, rough=0.55, along="x", dirt=0.7, edge=0.7, varnish=0.0, prints=(), rings=1.0, round_=0.0010, dust=0.15):
    """Wood with its grain along the piece, handled smooth and dark, dented; `varnish`: how much of its old coat is left."""
    light, dark = rgb(*light), rgb(*dark)
    t = Worn(name, light, rough, prints=prints)
    way = {"x": (0.05, 1, 1), "y": (1, 0.05, 1), "z": (1, 1, 0.05)}[along]
    g = t.noise(75 * rings, 7, 0.62, way, 0.7)
    t.c = t.mix(t.ramp(g, 0.36, 0.66), light, dark)
    pore = t.ramp(t.noise(620, 2, 0.5, way), 0.62, 0.70)
    t.over(t.mul(pore, 0.5), times(dark, 0.45), up=-0.3)
    t.printed(0.35)
    if varnish:
        coat = t.ramp(t.plus(t.mul(t.mid, 0.6), t.mul(t.edge(0.003), -0.3)), 0.34, 0.24 + 0.1 * varnish, 1.0, 0.0)
        t.r = t.ramp(coat, 0, 1, rough, rough - 0.30)
    t.over(t.mul(t.rim(0.0025), edge), times(towards(light, (0.55, 0.42, 0.28), 0.3), 1.15), rough + 0.1)
    t.over(t.mul(t.scratches(0.8), 0.45), times(dark, 0.6), up=-0.35)
    t.grime(dirt).dust(dust)
    t.h = t.plus(t.h, t.math("MULTIPLY", g, 0.45, False))
    return t.done(0.45, 0.0008, round_)


def glass(name, c, rough=0.10, dirt=0.35, lines=0.5, prints=(), round_=0.0006):
    """Glass or clear plastic shown as a dark glossy thing: finger marks, a few scratches."""
    c = rgb(*c)
    t = Worn(name, c, rough, prints=prints)
    t.printed(0.2)
    t.over(t.ramp(t.big, 0.50, 0.70, 0.0, 0.6), None, rough + 0.16)
    t.over(t.mul(t.scratches(lines), 0.35), towards(c, (0.5, 0.5, 0.5), 0.3), rough + 0.25, up=-0.05)
    t.grime(dirt)
    return t.done(0.3, 0.0004, round_, 0.6)


def sheet(name, file, c=(0.9, 0.9, 0.9), rough=0.5, metal_=0.0, dirt=0.45, edge=0.6, creases=0.35):
    """What is printed already by the model's own map (Textures/Covers): that picture, worn."""
    t = Worn(name, rgb(*c), rough, metal_)
    uv = t.node("UVMap", uv_map="UVMap")
    img = t.node("TexImage")
    img.image = bpy.data.images.load(file, check_existing=True)
    t.put(uv.outputs["UV"], img.inputs[0])
    t.c = t.mix(t.ramp(t.mid, 0.34, 0.70, 0.0, 0.20), img.outputs["Color"], (0.20, 0.16, 0.11))
    t.over(t.mul(t.rim(0.0016), edge), (0.58, 0.54, 0.47), 0.75)
    t.over(t.mul(t.scratches(0.9), 0.5 * creases * 2), (0.60, 0.57, 0.50), 0.7, up=-0.08)
    t.grime(dirt)
    t.h = t.plus(t.h, t.math("MULTIPLY", t.mid, 0.5, False))
    return t.done(0.35, 0.0006, 0.0005)


def mapped(name, maps, tint=(1.0, 1.0, 1.0)):
    """What has its worn maps already (<maps>_base / _normal / _mask.png, read by the model's own coordinates): the people's boots, as they are, or dyed."""
    t = Worn(name, rgb(0.5, 0.5, 0.5), 0.5)
    uv = t.node("UVMap", uv_map="UVMap")

    def read(kind, colour=False):
        n = t.node("TexImage")
        n.image = bpy.data.images.load(f"{maps}_{kind}.png", check_existing=True)
        n.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"
        n.image.alpha_mode = "CHANNEL_PACKED"
        t.put(uv.outputs["UV"], n.inputs[0])
        return n
    mask, rgb_ = read("mask"), t.node("SeparateColor")
    t.put(mask.outputs["Color"], rgb_.inputs[0])
    dye = t.node("Mix", data_type="RGBA", blend_type="MULTIPLY")
    dye.inputs[0].default_value = 1.0
    t.put(read("base", True).outputs["Color"], dye.inputs[6])
    dye.inputs[7].default_value = (*tint, 1.0)
    bump = t.node("NormalMap", uv_map="UVMap")
    t.put(read("normal").outputs["Color"], bump.inputs["Color"])
    t.set(Base_Color=dye.outputs[2], Metallic=rgb_.outputs[0], Roughness=t.math("SUBTRACT", 1.0, mask.outputs["Alpha"]))
    t.put(bump.outputs[0], t.b.inputs["Normal"])
    return t.m


def fur(name, c, c2, dirt=0.6, bald=0.5):
    """A soft toy's plush: tufts, rubbed down to its backing where it was held."""
    c, c2 = rgb(*c), rgb(*c2)
    t = Worn(name, c, 0.95)
    tuft = t.noise(210, 5, 0.65, twist=1.2)
    t.c = t.mix(t.ramp(tuft, 0.34, 0.66), c2, c)
    t.over(t.mul(t.rim(0.006), bald), towards(c, (0.50, 0.42, 0.31), 0.5))
    t.over(t.ramp(t.noise(19, 4, twist=0.5), 0.60, 0.68, 0.0, 0.4), times(c2, 0.45))
    t.grime(dirt, 0.02, rough=0.0)
    t.h = t.plus(t.math("MULTIPLY", tuft, 1.6, False), t.math("MULTIPLY", t.tiny, 0.6, False))
    return t.done(0.8, 0.0022, 0.002, 0.15)


def flesh(name, c, old, rough=0.5, spots=0.5, wet=0.0, dirt=0.3, deep=0.0012):
    """What was eaten or washed with: an apple's flesh gone brown, its skin, a cracked piece of soap."""
    c, old = rgb(*c), rgb(*old)
    t = Worn(name, c, rough)
    t.over(t.ramp(t.plus(t.mul(t.big, 0.5), t.mul(t.mid, 0.5)), 0.40, 0.60, 0.1, 0.95), old)
    t.over(t.mul(t.ramp(t.noise(240, 3), 0.66, 0.70), spots), times(towards(c, (0.8, 0.75, 0.5), 0.4), 1.2))
    t.over(t.ramp(t.noise(24, 5), 0.62, 0.68, 0.0, 0.6), times(old, 0.45), rough + 0.1, up=-0.5)
    if wet:
        t.r = t.math("SUBTRACT", t.r, wet)
    t.grime(dirt, 0.008)
    t.h = t.plus(t.h, t.plus(t.math("MULTIPLY", t.mid, 0.9, False), t.math("MULTIPLY", t.fine, 0.3, False)))
    return t.done(0.5, deep, 0.001)
