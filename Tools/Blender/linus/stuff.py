"""What Linus and his things are made of: worn procedural materials, baked onto his game meshes (guards/bake.py). Cloth here has been carried through
ducts for a year: bleached where the light falls, dirty in its hollows, rubbed pale at its edges, with tide marks where it was wet."""
import bpy


class Tree:
    """A material's nodes in short: values in, a socket out."""

    def __init__(self, name):
        self.m = bpy.data.materials.new(name)
        self.m.use_nodes = True
        self.t = self.m.node_tree
        self.b = next(n for n in self.t.nodes if n.type == "BSDF_PRINCIPLED")
        self.at = self.node("TexCoord").outputs["Object"]

    def node(self, kind, **kw):
        n = self.t.nodes.new("ShaderNode" + kind)
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def put(self, v, into):
        if isinstance(v, bpy.types.NodeSocket):
            self.t.links.new(v, into)
        elif isinstance(v, tuple):
            into.default_value = (*v, 1) if len(into.default_value) == 4 else v
        else:
            into.default_value = v

    def set(self, **kw):
        for k, v in kw.items():
            self.put(v, self.b.inputs[k.replace("_", " ")])
        return self.m

    def noise(self, scale, detail=8.0, rough=0.6, stretch=None, twist=0.0):
        n = self.node("TexNoise")
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value, n.inputs["Roughness"].default_value = scale, detail, rough
        n.inputs["Distortion"].default_value = twist
        at = self.at
        if stretch:
            mp = self.node("Mapping")
            mp.inputs["Scale"].default_value = stretch
            self.put(at, mp.inputs[0])
            at = mp.outputs[0]
        self.put(at, n.inputs["Vector"])
        return n.outputs[0]

    def ramp(self, f, a, z, lo=0.0, hi=1.0):
        r = self.node("MapRange")
        for i, v in enumerate((f, a, z, lo, hi)):
            self.put(v, r.inputs[i])
        return r.outputs[0]

    def math(self, op, x, y=0.0, clamp=True):
        n = self.node("Math", operation=op, use_clamp=clamp)
        self.put(x, n.inputs[0])
        self.put(y, n.inputs[1])
        return n.outputs[0]

    def mix(self, f, a, b):
        n = self.node("Mix", data_type="RGBA")
        for i, v in ((0, f), (6, a), (7, b)):
            self.put(v, n.inputs[i])
        return n.outputs[2]

    def attribute(self, name, colour=False):
        n = self.node("Attribute")
        n.attribute_name = name
        return n.outputs["Color" if colour else "Fac"]

    def edge(self, radius=0.005):
        """1 on the outer edges: the bevelled normal against the flat one."""
        v = self.node("Bevel", samples=6)
        v.inputs[0].default_value = radius
        d = self.node("VectorMath", operation="DOT_PRODUCT")
        self.put(v.outputs[0], d.inputs[0])
        self.put(self.node("NewGeometry").outputs["Normal"], d.inputs[1])
        return self.ramp(d.outputs["Value"], 0.985, 0.84)

    def hollow(self, far=0.035):
        n = self.node("AmbientOcclusion", samples=8)
        n.inputs["Distance"].default_value = far
        return self.ramp(n.outputs["AO"], 0.80, 0.30)

    def upward(self):
        s = self.node("SeparateXYZ")
        self.put(self.node("NewGeometry").outputs["Normal"], s.inputs[0])
        return self.ramp(s.outputs[2], -0.2, 0.9)

    def bump(self, h, deep, strength=1.0):
        n = self.node("Bump")
        n.inputs["Strength"].default_value, n.inputs["Distance"].default_value = strength, deep
        self.put(h, n.inputs["Height"])
        self.put(n.outputs[0], self.b.inputs["Normal"])


def threads(t, scale):
    """The weave's height: fine waves along every axis."""
    h = None
    for d in "XYZ":
        q = t.node("TexWave", bands_direction=d)
        q.inputs["Scale"].default_value, q.inputs["Distortion"].default_value = scale, 0.5
        t.put(t.at, q.inputs["Vector"])
        h = q.outputs[1] if h is None else t.math("ADD", h, q.outputs[1], False)
    return h


def cloth(name, dark, light, weave=190, rough=0.92, edge=0.5, fade=0.35, dirt=0.8, tide=0.5, scale=1.0, paint=None):
    """Worn cloth from `dark` to `light`; `paint(tree, colour)`: what is printed on it, under the wear."""
    t = Tree(name)
    big, fine = t.noise(9 * scale), t.noise(70, 4)
    c = t.mix(t.ramp(big, 0.35, 0.68), dark, light)
    if paint:
        c = paint(t, c)
    c = t.mix(t.ramp(fine, 0.3, 0.7, 0.0, 0.22), c, tuple(x * 0.5 for x in dark))
    pale = tuple(min(1.0, x * 1.9 + 0.03) for x in light)
    c = t.mix(t.math("MULTIPLY", t.upward(), t.ramp(t.noise(5 * scale), 0.35, 0.65, 0.0, fade)), c, pale)
    # a tide mark: where a wet patch dried, its rim is darkest
    wet = t.noise(4.3 * scale, 5, 0.5, twist=0.6)
    rim = t.math("MULTIPLY", t.ramp(wet, 0.545, 0.575), t.ramp(wet, 0.640, 0.580))
    c = t.mix(t.math("MULTIPLY", t.math("ADD", t.math("MULTIPLY", rim, 0.8), t.ramp(wet, 0.56, 0.60, 0.0, 0.35)), tide), c, tuple(x * 0.42 for x in dark))
    worn = t.math("MULTIPLY", t.math("MULTIPLY", t.edge(0.004), t.ramp(t.noise(30), 0.36, 0.58)), edge * 1.3)
    c = t.mix(worn, c, pale)
    grime = t.math("MULTIPLY", t.math("ADD", t.hollow(), t.ramp(t.math("MULTIPLY", big, t.noise(16)), 0.24, 0.42, 0.0, 0.5)), dirt)
    c = t.mix(grime, c, (0.018, 0.014, 0.010))
    h = t.math("ADD", t.math("MULTIPLY", threads(t, weave), 0.33), t.math("MULTIPLY", t.noise(38, 6), 0.9), False)
    t.bump(h, 0.0009, 0.55)
    return t.set(Base_Color=c, Roughness=t.ramp(grime, 0, 1, rough, rough - 0.12), Specular_IOR_Level=0.2)


def hard(name, base, rough, metal=0.0, under=(0.30, 0.27, 0.22), edge=0.8, dirt=0.8, rust=0.0, bare=1.0, chips=0.0, scale=1.0, bump=0.3):
    """Painted or bare metal, enamel, plastic: chipped at its edges, rusty where it is bare, dirty in its corners."""
    t = Tree(name)
    fine, big = t.noise(60 * scale), t.noise(8 * scale)
    c = t.mix(t.ramp(fine, 0.35, 0.7, 0.0, 0.3), base, tuple(x * 0.62 for x in base))
    worn = t.math("MULTIPLY", t.math("MULTIPLY", t.edge(0.003), t.ramp(t.noise(42 * scale), 0.36, 0.56)), edge * 1.5)
    if chips:
        worn = t.math("ADD", worn, t.ramp(t.noise(26 * scale, 6, 0.55), 0.70 - 0.1 * chips, 0.715 - 0.1 * chips))
    worn = t.math("ADD", worn, t.math("MULTIPLY", t.ramp(t.noise(70 * scale, 3, 0.5, (1, 1, 0.05)), 0.66, 0.72, 0.0, 0.45 * edge), t.ramp(big, 0.45, 0.62)))
    c = t.mix(worn, c, under)
    red = 0.0
    if rust:
        red = t.math("ADD", t.math("MULTIPLY", worn, rust), t.ramp(t.noise(13 * scale, 10, 0.7), 0.64 - 0.16 * rust, 0.76 - 0.14 * rust))
        c = t.mix(red, c, t.mix(t.ramp(fine, 0.4, 0.65), (0.060, 0.024, 0.011), (0.190, 0.072, 0.024)))
    grime = t.math("MULTIPLY", t.math("ADD", t.hollow(0.02), t.ramp(t.math("MULTIPLY", big, fine), 0.24, 0.42, 0.0, 0.5)), dirt)
    c = t.mix(grime, c, (0.020, 0.016, 0.011))
    shine = metal if metal else t.math("MULTIPLY", worn, bare)
    shine = t.math("SUBTRACT", t.math("SUBTRACT", shine, red), t.math("MULTIPLY", grime, 0.7))
    r = t.math("ADD", t.ramp(fine, 0.3, 0.7, rough - 0.08, rough + 0.10), t.math("MULTIPLY", grime, 0.35))
    if rust:
        r = t.math("ADD", r, t.math("MULTIPLY", red, 0.4))
    t.bump(t.math("SUBTRACT", t.math("MULTIPLY", fine, 0.5), t.math("MULTIPLY", worn, 0.6), False), 0.0012, bump)
    return t.set(Base_Color=c, Metallic=shine, Roughness=r)


def dotted(t, c):
    """The kerchief's print: pale dots on the slant and a line along its hem, half washed out."""
    uv = t.node("UVMap", uv_map="UVMap").outputs["UV"]
    turn = t.node("Mapping")
    turn.inputs["Rotation"].default_value = (0, 0, 0.785)
    t.put(uv, turn.inputs[0])
    v = t.node("TexVoronoi", voronoi_dimensions="2D")
    v.inputs["Scale"].default_value, v.inputs["Randomness"].default_value = 72, 0.0
    t.put(turn.outputs[0], v.inputs["Vector"])
    hem = t.node("Math", operation="COMPARE")
    t.put(t.attribute("hem"), hem.inputs[0])
    hem.inputs[1].default_value, hem.inputs[2].default_value = 0.0095, 0.0016
    print_ = t.math("MAXIMUM", t.ramp(v.outputs[0], 0.30, 0.22), hem.outputs[0])
    return t.mix(t.math("MULTIPLY", print_, t.ramp(t.noise(60), 0.25, 0.65, 0.15, 0.85)), c, (0.50, 0.40, 0.30))


def chequered(pale, size=0.011):
    """A woven check: bands of `pale` both ways."""
    def paint(t, c):
        s = t.node("SeparateXYZ")
        t.put(t.at, s.inputs[0])
        f = None
        for i in range(3):
            w = t.math("PINGPONG", s.outputs[i], size, False)
            k = t.ramp(w, size * 0.47, size * 0.53, 0.0, 0.42)
            f = k if f is None else t.math("ADD", f, k)
        return t.mix(f, c, pale)
    return paint


def skin():
    """His skin: the colours painted on its points ("Col": under the fur the coat's own, so that no gap shows), bare places leathery, wet rims."""
    t = Tree("skin")
    wet = t.attribute("wet")
    c = t.attribute("Col", True)
    c = t.mix(t.ramp(t.noise(160, 5), 0.3, 0.7, 0.0, 0.45), c, (0.006, 0.005, 0.005))
    v = t.node("TexVoronoi")
    v.inputs["Scale"].default_value = 520
    t.put(t.at, v.inputs["Vector"])
    t.bump(t.math("MULTIPLY", v.outputs[0], t.ramp(wet, 0, 1, 1.0, 0.25)), 0.0006, 0.55)
    return t.set(Base_Color=c, Roughness=t.ramp(wet, 0, 1, 0.64, 0.17), Specular_IOR_Level=0.3)


def plush():
    """The short coat on his skin: each lock its own colour, its middle a little lighter than its edges."""
    t = Tree("plush")
    c = t.attribute("Col", True)
    c = t.mix(t.ramp(t.noise(420, 3), 0.35, 0.7, 0.0, 0.45), c, (0.020, 0.016, 0.013))
    return t.set(Base_Color=c, Roughness=0.66, Specular_IOR_Level=0.25)


def lids():
    t = Tree("lids")
    wet = t.attribute("wet")
    return t.set(Base_Color=(0.0125, 0.0100, 0.0092), Roughness=t.ramp(wet, 0, 1, 0.52, 0.20), Specular_IOR_Level=0.45)


def all_():
    """Every material by name."""
    m = dict(
        skin=skin(), plush=plush(), lids=lids(),
        canvas=cloth("canvas", (0.060, 0.058, 0.036), (0.125, 0.115, 0.072)),
        khaki=cloth("khaki", (0.090, 0.074, 0.044), (0.180, 0.150, 0.092)),
        leather=cloth("leather", (0.052, 0.034, 0.021), (0.105, 0.070, 0.042), weave=60, rough=0.70, edge=0.8, tide=0.2),
        lid=cloth("lid", (0.052, 0.040, 0.028), (0.105, 0.080, 0.055)),
        web=cloth("web", (0.040, 0.030, 0.020), (0.080, 0.060, 0.038), weave=230, rough=0.85, edge=0.3, fade=0.2, tide=0.25),
        patch=cloth("patch", (0.060, 0.085, 0.110), (0.120, 0.155, 0.185), weave=260, rough=0.95, paint=chequered((0.30, 0.29, 0.25))),
        wool=cloth("wool", (0.045, 0.050, 0.055), (0.085, 0.092, 0.095), weave=120, rough=0.98, edge=0.3),
        roll=cloth("roll", (0.110, 0.075, 0.032), (0.200, 0.140, 0.065), weave=120, rough=0.98, edge=0.2),
        red=cloth("red", (0.130, 0.020, 0.014), (0.300, 0.070, 0.048), weave=520, rough=0.95, edge=0.15, fade=0.0, dirt=0.5, tide=0.30, paint=dotted),
        rope=cloth("rope", (0.120, 0.090, 0.050), (0.260, 0.205, 0.125), weave=340, rough=0.95, edge=0.2),
        thread=cloth("thread", (0.38, 0.32, 0.22), (0.50, 0.42, 0.29), weave=600, rough=0.9, edge=0.0, dirt=0.3, tide=0.0),
        steel=hard("steel", (0.30, 0.27, 0.22), 0.40, 1.0, under=(0.55, 0.53, 0.49), rust=0.45),
        alu=hard("alu", (0.42, 0.42, 0.41), 0.38, 1.0, under=(0.66, 0.66, 0.65), rust=0.0),
        brass=hard("brass", (0.52, 0.33, 0.11), 0.33, 1.0, under=(0.72, 0.52, 0.24)),
        enamel=hard("enamel", (0.50, 0.47, 0.40), 0.20, under=(0.030, 0.026, 0.026), bare=0.0, rust=0.12, chips=0.45, dirt=0.6),
        rim=hard("rim", (0.030, 0.050, 0.110), 0.22, under=(0.05, 0.04, 0.035), bare=0.0, chips=0.3),
        tin=hard("tin", (0.075, 0.170, 0.180), 0.34, under=(0.46, 0.44, 0.40), edge=1.0, rust=0.25),
        blue=hard("blue", (0.030, 0.085, 0.190), 0.38, under=(0.50, 0.48, 0.44), edge=1.0),
        redpaint=hard("redpaint", (0.250, 0.030, 0.020), 0.38, under=(0.50, 0.48, 0.44), edge=1.0),
        plastic=hard("plastic", (0.045, 0.047, 0.045), 0.52, under=(0.11, 0.11, 0.105), bare=0.0, edge=0.6),
        yellow=hard("yellow", (0.420, 0.230, 0.030), 0.42, under=(0.16, 0.13, 0.10), bare=0.0, edge=0.8),
        crate=hard("crate", (0.040, 0.095, 0.150), 0.50, under=(0.130, 0.190, 0.240), bare=0.0, edge=0.9, dirt=1.0),
        cord=cloth("cord", (0.018, 0.018, 0.018), (0.040, 0.036, 0.032), weave=520, rough=0.8, edge=0.0, tide=0.0),
        glass=hard("glass", (0.060, 0.064, 0.056), 0.08, edge=0.0, dirt=0.5, bump=0.05))
    return m
