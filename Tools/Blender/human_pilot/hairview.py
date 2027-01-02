"""Hair as the game draws it, without the game: Stealth/Hair (Hair.shader) in numbers, under the lamps of the character editor's stage or one
ceiling lamp, cut out at a level of its own in every pixel and blended over frames as the temporal smoothing does. Half a minute a sheet, and
no Unity: to judge a hairstyle, a drawing of strands or a change of the shader before it goes in. (heads.py's path tracer has a shader of its own.)

Two runs:
  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/hairview.py -- <trial folder> dump <item> …
      → <trial>/view/<item>.npz: the meshes of <trial>/items/<item>.blend (and view/head.npz: the head, the eyes, the brows)
  python Tools/Blender/human_pilot/hairview.py <trial folder> <out.png> <item[+item]>[:key=value,…] …
      [yaw=-30] [tone=3] [light=stage|lamp|room] [cols=4] [px=480] [span=0.33] [strands=<png>] [set=_Roughness=0.32,_Depth=0.7] [show=shade|cards]
      every key can also stand behind an item, for that picture alone (crop:yaw=90,tone=6); `far=5`: a head as small as at five metres,
      its pixels enlarged; `items=<folder>`: another folder's view/ (an older build beside this one). bob+torch: with the head torch on,
      the hair drawn in under its straps (under.strapped; `loose=1`: not drawn in).

What it does not have: the stage's softer shadow edges, the room's light of the walls (light=room: a stand-in, from above and one side)."""
import os
import sys

import numpy as np

LAYERS = ("UVMap", "Card", "Count", "Way")
THINGS = ("torch", "headphones", "glasses")                                                  # (worn with the hair, with a map of their own)


def dump():
    import bpy
    here = os.path.dirname(os.path.abspath(__file__))
    sys.path[:0] = [here, os.path.dirname(here)]
    args = sys.argv[sys.argv.index("--") + 1:]
    folder, items = os.path.abspath(args[0]), args[2:]
    os.makedirs(os.path.join(folder, "view"), exist_ok=True)

    def arrays(o):
        me = o.data
        me.calc_loop_triangles()
        get = lambda what, name, n, kind=np.float32: (lambda a: (what.foreach_get(name, a), a)[1].reshape(-1, n) if n > 1 else (what.foreach_get(name, a), a)[1])(np.empty(len(what) * n, kind))      # noqa: E731
        co, vert = get(me.vertices, "co", 3), get(me.loops, "vertex_index", 1, np.int32)
        normal = np.array([v.vector for v in me.corner_normals], np.float32)
        out = dict(co=co[vert], n=normal, t=get(me.loop_triangles, "loops", 3, np.int32))
        for name in LAYERS:
            if name in me.uv_layers:
                out[name] = get(me.uv_layers[name].data, "uv", 2)
        return out

    def write(path, parts):
        np.savez(os.path.join(folder, "view", path + ".npz"), **{f"{k}/{name}": a for name, part in parts.items() for k, a in part.items()})

    def load(path, names=None):
        with bpy.data.libraries.load(path) as (there, here_):
            here_.objects = [n for n in there.objects if names is None or n in names]
        return [o for o in here_.objects if o.type == "MESH"]

    write("head", {o.name: arrays(o) for o in load(os.path.join(folder, "head.blend"), ("skin", "eyes")) + load(os.path.join(folder, "brows.blend"), ("Brows0",))})
    import hair
    import under
    head = hair.Head(load(os.path.join(folder, "head.blend"), ("skin",))[0])
    for item in items:
        got = load(os.path.join(folder, "items", item + ".blend"))
        parts = {o.name: arrays(o) for o in got}
        for o in got:
            if o.name.startswith("Hair"):
                parts[o.name]["strapped"] = under.strapped(head, o, item)[[q.vertex_index for q in o.data.loops]].astype(np.float32)
        for o in got:
            parts[o.name]["sheen"] = np.array([o.get("sheen", 1.0)], np.float32)
            parts[o.name]["strands"] = np.array(o.get("strands", "strands"))
        write(item, parts)
        print("DUMP", item, {k: len(p["t"]) for k, p in parts.items()}, flush=True)


# --------------------------------------------------------------------------- the picture
TONES = ((0.07, 0.06, 0.06), (0.20, 0.13, 0.09), (0.36, 0.20, 0.11), (0.50, 0.36, 0.24), (0.62, 0.28, 0.12), (0.80, 0.66, 0.42), (0.62, 0.62, 0.62))        # HumanLookRules.HairColours
MATERIAL = dict(_Cutoff=0.45, _SpecTint=0.45, _SpecStrength=0.9, _Roughness=0.42, _Through=1.2, _Ambient=2.0, _Jitter=0.30, _Vary=0.35, _Round=0.55, _Wrap=0.40, _Depth=0.7,
                _Absorb=0.22, _ThroughSheen=1.0, _OwnNoise=1.0)                             # HumansBuilder.HairCardMaterial
BROWS = dict(_Through=0.35, _Ambient=0.7, _Opacity=1.4)                                        # HumansBuilder.BrowMaterial
SKIN = (0.93, 0.76, 0.62)
AT = 1.66                                                                                   # the height the camera looks at


def linear(c):
    c = np.asarray(c, np.float32)
    return np.where(c <= 0.04045, c / 12.92, ((np.maximum(c, 0) + 0.055) / 1.055) ** 2.4)


def srgb(c):
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055)


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)


def dot(a, b):
    return (a * b).sum(-1)


def sat(x):
    return np.clip(x, 0, 1)


class Tex:
    """A picture with its mips: plain halves, as it is imported."""

    def __init__(self, path, colour=True):
        from PIL import Image
        a = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255
        a = np.concatenate([linear(a[..., :3]) if colour else a[..., :3], a[..., 3:]], -1).astype(np.float32)[::-1]
        self.mips = [a]
        while min(self.mips[-1].shape[:2]) > 4:
            m = self.mips[-1]
            m = (m[0::2, 0::2] + m[1::2, 0::2] + m[0::2, 1::2] + m[1::2, 1::2]) / 4
            self.mips.append(m)

    def __call__(self, uv, lod):
        out = np.zeros((len(uv), 4), np.float32)
        lod = np.clip(lod, 0, len(self.mips) - 1.001)
        for k in (0, 1):
            level = np.floor(lod).astype(int) + k
            share = (1 - (lod % 1)) if k == 0 else lod % 1
            for m in np.unique(level):
                i = np.nonzero(level == m)[0]
                a = self.mips[m]
                h, w = a.shape[:2]
                x, y = uv[i, 0] * w - 0.5, uv[i, 1] * h - 0.5
                x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
                fx, fy = (x - x0)[:, None], (y - y0)[:, None]
                g = lambda dx, dy: a[(y0 + dy) % h, (x0 + dx) % w]           # noqa: E731
                out[i] += ((g(0, 0) * (1 - fx) + g(1, 0) * fx) * (1 - fy) + (g(0, 1) * (1 - fx) + g(1, 1) * fx) * fy) * share[i, None].astype(np.float32)
        return out


def fragments(p, tris, w, h):
    """Every pixel of every triangle: (pixel, triangle, barycentrics, depth). p: (n, 3) in pixels and depth."""
    a, b, c = (p[tris[:, i]] for i in range(3))
    lo = np.floor(np.minimum(np.minimum(a, b), c)[:, :2] - 0.5).astype(int) + 0
    hi = np.ceil(np.maximum(np.maximum(a, b), c)[:, :2] - 0.5).astype(int) + 1
    lo, hi = np.maximum(lo, 0), np.minimum(hi, (w, h))
    size = hi - lo
    area = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])
    ok = (size > 0).all(1) & (np.abs(area) > 1e-9)
    out = []
    step = np.maximum(2 ** np.ceil(np.log2(np.maximum(size, 1))).astype(int), 1)
    kinds = step[:, 0] * 100000 + step[:, 1]
    for kind in np.unique(kinds[ok]):
        some = np.nonzero(ok & (kinds == kind))[0]
        sx, sy = kind // 100000, kind % 100000
        gx, gy = (q.ravel() for q in np.meshgrid(np.arange(sx), np.arange(sy)))
        for i in np.array_split(some, max(1, len(some) * len(gx) // 4000000 + 1)):
            x, y = lo[i, 0, None] + gx, lo[i, 1, None] + gy
            fx, fy = x + 0.5, y + 0.5
            e = lambda q, r: (r[i, 0, None] - q[i, 0, None]) * (fy - q[i, 1, None]) - (r[i, 1, None] - q[i, 1, None]) * (fx - q[i, 0, None])       # noqa: E731
            u, v = e(b, c) / area[i, None], e(c, a) / area[i, None]
            t = 1 - u - v
            on = (u >= 0) & (v >= 0) & (t >= 0) & (x < w) & (y < h)
            k = np.nonzero(on)
            bary = np.stack([u[k], v[k], t[k]], 1).astype(np.float32)
            tri = i[k[0]]
            z = (bary * np.stack([a[tri, 2], b[tri, 2], c[tri, 2]], 1)).sum(1)
            out.append((y[k] * w + x[k], tri, bary, z.astype(np.float32)))
    if not out:
        return np.zeros(0, int), np.zeros(0, int), np.zeros((0, 3), np.float32), np.zeros(0, np.float32)
    return tuple(np.concatenate(q) for q in zip(*out))


class Mesh:
    def __init__(self, part):
        self.co, self.n, self.t, self.uv = part["co"].astype(np.float32), part["n"].astype(np.float32), part["t"], part["UVMap"]
        m = len(self.co)
        self.card = part.get("Card", np.zeros((m, 2), np.float32))
        self.count = np.concatenate([part["Count"], part["Way"]], 1) if "Way" in part else None
        self.sheen = float(part["sheen"][0]) if "sheen" in part else 1.0
        self.sheet = str(part["strands"]) if "strands" in part else "strands"
        # the tangent along u, as the import makes it
        e1, e2 = self.co[self.t[:, 1]] - self.co[self.t[:, 0]], self.co[self.t[:, 2]] - self.co[self.t[:, 0]]
        d1, d2 = self.uv[self.t[:, 1]] - self.uv[self.t[:, 0]], self.uv[self.t[:, 2]] - self.uv[self.t[:, 0]]
        det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
        r = np.where(np.abs(det) > 1e-12, 1 / np.where(np.abs(det) > 1e-12, det, 1), 0)[:, None]
        tan = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) * r
        T, hand = np.zeros_like(self.co), np.zeros(m)
        for i in range(3):
            np.add.at(T, self.t[:, i], tan)
            np.add.at(hand, self.t[:, i], np.sign(det))
        T = unit(T - self.n * dot(self.n, T)[:, None])
        self.tan, self.hand = T, np.where(hand < 0, -1.0, 1.0).astype(np.float32)     # (off the picture alone, as the import does)
        area3 = np.linalg.norm(np.cross(e1, e2), axis=1)
        self.dense = np.sqrt(np.abs(det) / np.maximum(area3, 1e-12))                     # (uv across a metre)
        wide = np.linalg.norm(tan, axis=1)                                             # (metres of one u: hair is filtered across, not along)
        self.across = 1 / np.maximum(wide, 1e-9)


def turned(a, yaw):
    c, s = np.cos(np.radians(yaw)), np.sin(np.radians(yaw))
    return np.stack([a[..., 0] * c - a[..., 1] * s, a[..., 0] * s + a[..., 1] * c, a[..., 2]], -1).astype(np.float32)


class Eye:
    """The stage's camera on the head: before the person (−y), looking back, `span` metres high."""

    def __init__(self, px, span, at=AT, far=3.1):
        self.px, self.at, self.far, self.k = px, at, far, px / span * far

    def __call__(self, x):
        d = x[:, 1] + self.far
        return np.stack([self.px / 2 + x[:, 0] / d * self.k, self.px / 2 - (x[:, 2] - self.at) / d * self.k, d], 1)

    def place(self):
        return np.array((0, -self.far, self.at), np.float32)


class Lamp:
    def __init__(self, at, strength, colour, reach=8.0, shadow=False):
        self.at, self.power, self.reach, self.shadow, self.map = np.array(at, np.float32), strength * linear(colour).astype(np.float32), reach, shadow, None

    def light(self, x):
        way = self.at - x
        d2 = dot(way, way)
        return way / np.sqrt(d2)[:, None], (1 / d2 * sat(1 - (d2 / self.reach ** 2) ** 2) ** 2)[:, None] * self.power

    def draw(self, meshes, sheets, res=1100, span=0.52):
        """The depth it sees, hair cut out."""
        z = unit(np.array((0, 0, 1.68)) - self.at)
        x = unit(np.cross(z, (0, 0, 1.0)))
        self.axes, self.res, self.scale = np.stack([x, np.cross(x, z), z], 1), res, res / span
        self.centre = (np.array((0, 0, 1.68)) - self.at) @ self.axes
        best = np.full(res * res, 1e9, np.float32)
        for mesh in meshes:
            pix, tri, bary, d = fragments(self.project(mesh.co), mesh.t, res, res)
            if mesh.kind == "hair":
                alpha = sheets(mesh)
                uv = (mesh.uv[mesh.t[tri]] * bary[..., None]).sum(1)
                on = alpha(uv, np.log2(np.maximum(mesh.across[tri] / self.scale * alpha.mips[0].shape[1], 1)))[:, 3] > mesh.cut
                pix, d = pix[on], d[on]
            np.minimum.at(best, pix, d)
        self.map = best

    def project(self, x):
        q = (x - self.at) @ self.axes
        s = self.scale * self.centre[2] / q[:, 2]
        return np.stack([self.res / 2 + (q[:, 0] - self.centre[0]) * s, self.res / 2 - (q[:, 1] - self.centre[1]) * s, q[:, 2]], 1).astype(np.float32)

    def seen(self, x):
        if self.map is None:
            return np.ones(len(x), np.float32)
        q, out = self.project(x), np.zeros(len(x), np.float32)
        for dx in (-2.5, -0.8, 0.8, 2.5):
            for dy in (-2.5, -0.8, 0.8, 2.5):
                i = np.clip((q[:, 0] + dx).astype(int), 0, self.res - 1) + np.clip((q[:, 1] + dy).astype(int), 0, self.res - 1) * self.res
                out += self.map[i] > q[:, 2] - 0.004
        return out / 16


# (the stage's own: Unity's (x, y, z) is (−x, z, −y) here; the person faces −y)
def lamps(kind):
    if kind == "lamp":
        return [Lamp((-0.5, -0.7, 2.7), 5.0, (1, 0.93, 0.82), 7.0, True)], linear((0.06, 0.06, 0.065)), None
    stage = [Lamp((-1.6, -2.6, 2.3), 4.0, (1, 0.96, 0.9), 8, True), Lamp((2.2, -2.2, 1.4), 1.6, (0.85, 0.9, 1)), Lamp((-0.6, 2.2, 2.6), 3.0, (1, 1, 1))]
    if kind == "room":                                                  # (a lit room: its walls' light, most of it from above and his left)
        return [], np.array((0.13, 0.125, 0.12)), (unit(np.array((0.5, -0.45, 0.75))), np.array((0.42, 0.40, 0.37)))
    return stage, linear((0.42, 0.42, 0.44)), None


def bell(wide, x):
    return np.exp(-0.5 * x * x / (wide * wide)) / (2.50663 * wide)


def glass(c):
    return 0.0465 + 0.9535 * (1 - c) ** 5


def lobes(m, l, v, t, pigment, sheen, area, through, gloss, gloss_through):
    """Hair.shader's Lobes, line by line. → (what comes off the hairs' surface, what went through them)"""
    vl, sl, sv = dot(v, l), dot(t, l), dot(t, v)
    cd = np.cos(0.5 * np.abs(np.arcsin(np.clip(sv, -1, 1)) - np.arcsin(np.clip(sl, -1, 1))))
    lp, vp = l - sl[:, None] * t, v - sv[:, None] * t
    cp = dot(lp, vp) / np.sqrt(dot(lp, lp) * dot(vp, vp) + 1e-4)
    ch, r2, tilt = np.sqrt(sat(0.5 + 0.5 * cp)), m["_Roughness"] ** 2, 0.035
    shift = 2 * np.sin(-2 * tilt) * (np.cos(2 * tilt) * ch * np.sqrt(sat(1 - sv * sv)) + np.sin(-2 * tilt) * sv)
    r = bell((area + r2) * 1.41421 * np.maximum(ch, 0.2), sl + sv - shift) * 0.25 * ch * glass(np.sqrt(sat(0.5 + 0.5 * vl)))
    f = glass(cd * 0.5)
    again = pigment ** (0.8 / cd)[:, None] * (bell(area + r2 * 2, sl + sv - 4 * tilt) * (1 - f) ** 2 * f * np.exp(17 * cp - 16.78))[:, None]
    a = 1 / (1.19 / cd + 0.36 * cd)
    h = ch * (1 + a * (0.6 - 0.8 * cp))
    e = 1 - glass(cd * np.sqrt(sat(1 - h * h)))
    past = pigment ** (0.5 * np.sqrt(sat(1 - h * h * a * a)) / cd)[:, None] * (bell(area + r2 * 0.5, sl + sv - tilt) * e * e * np.exp(-3.65 * cp - 3.98) * through)[:, None]
    past = past / (1 + past.max(1, keepdims=True))
    return sheen * r[:, None] * gloss * np.pi, again * gloss * np.pi, past * gloss_through * np.pi


def lit(m, x, v, tex, n, tan, hand, card, base, scene, mesh_sheen, count=None):
    """Hair.shader's Frag."""
    lights, ambient, way = scene
    own = tex[:, 1] * 2 - 1
    tint = base * (1 + m["_Vary"] * own[:, None] * np.array((1.15, 0.95, 0.70), np.float32))
    albedo = tex[:, :1] * tint
    n = unit(n)
    across = unit(tan)
    along = unit(np.cross(n, across) * hand[:, None])
    xx = np.clip(card[:, 0], -1, 1) * m["_Round"]
    lock = unit(n * np.sqrt(sat(1 - xx * xx))[:, None] + across * xx[:, None])
    lean = np.clip(tex[:, 2] * 2 - 1, -0.98, 0.98)
    t = unit(along * np.sqrt(1 - lean * lean)[:, None] + across * lean[:, None] + n * (0.5 * own * m["_Jitter"])[:, None])
    occ = 1 + (sat(card[:, 1]) - 1) * m["_Depth"]
    rim = 1 - sat(dot(n, v))
    rim = rim ** 3
    pigment = sat(tint * 1.6 + 0.004)
    spec = linear((1, 0.95, 0.88))
    sheen = spec * (1 + (tint / np.maximum(tint.max(1, keepdims=True), 1e-4) - 1) * m["_SpecTint"])
    isa = card[:, 2]
    gloss = (0.15 + 0.85 * isa)[:, None]
    gloss_t = gloss if m["_ThroughSheen"] > 0 else 1.0
    s = m["_SpecStrength"] * mesh_sheen
    # the hairs between here and the light, as they were counted when the hairstyle was made
    def past(l):
        if count is None or m["_Absorb"] <= 0:
            return None
        return np.maximum(count[:, 0] + dot(count[:, 1:], l), 0)
    def through(hairs):                                                  # (light that went by others: greyer hair keeps it, dark hair eats it, its blue first)
        return np.exp(-m["_Absorb"] * hairs[:, None] * (1.0 - 0.75 * pigment)), np.exp(-1.6 * m["_Absorb"] * hairs)[:, None]
    amb = ambient
    if count is not None and m["_Absorb"] > 0:
        soft, _ = through(np.maximum(count[:, 0] + 0.6 * dot(count[:, 1:], lock), 0))
        colour = amb * albedo * soft * occ[:, None]
    else:
        colour = amb * albedo * occ[:, None]
    if way is not None:
        w, strong = way
        w = np.broadcast_to(w, x.shape)
        a, b, c = lobes(m, w, v, t, pigment, sheen, 0.16, m["_Through"] * rim, gloss, gloss_t)
        k = occ * (1 if count is None or m["_Absorb"] <= 0 else through(past(w))[1][:, 0])
        colour = colour + strong * (a + b + c) * (s * m["_Ambient"] * k * sat(dot(lock, w) + 0.6))[:, None] + strong * albedo * (k * sat((dot(lock, w) + 0.4) / 1.4))[:, None]
    for lamp in lights:
        l, power = lamp.light(x)
        nl = dot(lock, l)
        diffuse = sat((nl + m["_Wrap"]) / (1 + m["_Wrap"]))[:, None]
        a, b, c = lobes(m, l, v, t, pigment, sheen, 0.02, m["_Through"] * rim, gloss, gloss_t)
        shine = (a + b + c) * (s * sat(nl * 2 + 0.6 + rim))[:, None]
        hairs, seen = past(l), lamp.seen(x)[:, None] if lamp.shadow else 1.0
        if hairs is None:
            colour = colour + power * seen * occ[:, None] * (albedo * diffuse + shine)
        else:
            deep, grey = through(hairs)
            colour = colour + power * occ[:, None] * (albedo * diffuse * np.minimum(seen, deep) + shine * np.minimum(seen, grey))
    return colour


def skinned(x, v, n, albedo, scene):
    lights, ambient, way = scene
    n = unit(n)
    colour = albedo * ambient
    if way is not None:
        colour = colour + albedo * way[1] * sat((dot(n, np.broadcast_to(way[0], n.shape)) + 0.3) / 1.3)[:, None]
    for lamp in lights:
        l, power = lamp.light(x)
        h = unit(l + v)
        nl = dot(n, l)
        soft = np.stack([sat((nl + w) / (1 + w)) for w in (0.28, 0.12, 0.08)], 1)
        colour = colour + power * (lamp.seen(x)[:, None] if lamp.shadow else 1.0) * (albedo * soft + 0.10 * (sat(dot(n, h)) ** 24 * sat(nl))[:, None])
    return colour


def shot(folder, names, how, textures):
    """One picture, (px, px, 3) linear."""
    n = lambda k, d: float(how.get(k, d))                                # noqa: E731
    px, over = int(n("px", 480)), 2
    if "far" in how:                                                     # (a head is 35 pixels high at five metres)
        px, over = int(round(35 * 5 / n("far", 5) / 0.24 * n("span", 0.33))), 2
    m = dict(MATERIAL)
    for part in str(how.get("set", "")).split(";" if ";" in str(how.get("set", "")) else "/"):
        if "=" in part:
            k, val = part.split("=")
            m[k] = float(val)
    eye, w = Eye(px * over, n("span", 0.33), n("at", AT)), px * over
    scene = lamps(how.get("light", "stage"))
    view = how.get("items", folder)
    tone = linear(TONES[int(n("tone", 3)) - 1]).astype(np.float32)
    sheets = lambda mesh: textures(how.get("strands", os.path.join(view, "maps", mesh.sheet + ".png")))          # noqa: E731
    skin = textures(os.path.join(folder, "maps", "skin_base.png"))
    meshes = []
    for name, kind in (("head", None), *((q, "thing" if q in THINGS else "hair") for q in names if q)):
        with np.load(os.path.join(view if kind else folder, "view", name + ".npz")) as f:
            parts = {}
            for key in f.files:
                part, what = key.split("/")[::-1][0], key.split("/")[0]
                parts.setdefault(part, {})[what] = f[key]
        for part, arrays in parts.items():
            if "torch" in names and "strapped" in arrays and "loose" not in how:
                arrays["co"] = arrays["strapped"]
            mesh = Mesh(arrays)
            if kind == "thing":
                mesh.sheet = name + "_base"
            mesh.kind, mesh.name = kind or {"skin": "skin", "eyes": "eyes"}.get(part, "brows"), part
            mesh.cut, mesh.soft = m["_Cutoff"], mesh.kind == "brows" or name == "stubble"
            mesh.co, mesh.n, mesh.tan = (turned(a, n("yaw", -30)) for a in (mesh.co, mesh.n, mesh.tan))
            if mesh.count is not None:                                  # (stored in the vertex's own axes: across, along, normal)
                along = np.cross(mesh.n, mesh.tan) * mesh.hand[:, None]
                c = mesh.count
                mesh.count = np.concatenate([c[:, :1], mesh.tan * c[:, 1:2] + along * c[:, 2:3] + mesh.n * c[:, 3:4]], 1)
            meshes.append(mesh)
    if "bare" in how:
        meshes = [q for q in meshes if q.kind == "hair"]
    for lamp in scene[0]:
        if lamp.shadow:
            lamp.draw([q for q in meshes if q.kind != "brows" and not q.soft], sheets)
    frag = []
    for k, mesh in enumerate(meshes):
        pix, tri, bary, z = fragments(eye(mesh.co), mesh.t, w, w)
        uv = (mesh.uv[mesh.t[tri]] * bary[..., None]).sum(1)
        cards = mesh.kind in ("hair", "brows")
        tex = sheets(mesh) if cards or mesh.kind == "thing" else skin
        metre = eye.k / np.maximum(z, 0.1)
        lod = np.log2(np.maximum((mesh.across if cards else mesh.dense)[tri] / metre * tex.mips[0].shape[1], 1))
        if cards:
            lod = np.minimum(lod, 4)
        c = tex(uv, lod)
        a = c[:, 3] if cards else np.ones(len(c), np.float32)
        on = a > 0.03
        frag.append([q[on] for q in (pix, z, a, c, tri, bary)] + [np.full(on.sum(), k)])
    pix, z, a, c, tri, bary, which = (np.concatenate(q) for q in zip(*frag))
    order = np.lexsort((z, pix))
    pix, z, a, c, tri, bary, which = (q[order] for q in (pix, z, a, c, tri, bary, which))
    is_soft = np.array([q.soft for q in meshes])[which]
    firm = np.array([BROWS["_Opacity"] if q.kind == "brows" else 0.85 for q in meshes])[which]
    back = linear((0.36, 0.38, 0.41) if how.get("light") in ("lamp", "room") else (0.885, 0.870, 0.808)).astype(np.float32)
    colour, done = np.zeros((len(pix), 3), np.float32), np.zeros(len(pix), bool)

    def shade(want):
        want = want[~done[want]]
        for k in np.unique(which[want]):
            i, mesh = want[which[want] == k], meshes[k]
            corner = mesh.t[tri[i]]
            mix = lambda q: (q[corner] * bary[i][..., None]).sum(1).astype(np.float32)          # noqa: E731
            x = mix(mesh.co)
            v = unit(eye.place() - x)
            if mesh.kind in ("hair", "brows"):
                card = mix(np.concatenate([mesh.card, (np.abs(mesh.card[:, :1]) >= 0.01).astype(np.float32)], 1))
                if how.get("show") == "cards":
                    r = np.random.default_rng(1).random((len(mesh.co) // 4 + 8, 3))
                    colour[i] = 0.08 + 0.8 * r[mesh.t[tri[i]][:, 0] // max(int(n("per", 28)), 1)]
                    continue
                colour[i] = lit({**m, **BROWS} if mesh.kind == "brows" else m, x, v, c[i], mix(mesh.n), mix(mesh.tan), mix(mesh.hand[:, None])[:, 0], card, tone * (0.5 if mesh.kind == "brows" else 1), scene, 0.45 if mesh.kind == "brows" else mesh.sheen, None if mesh.count is None else mix(mesh.count))
            else:
                base = c[i, :3] * linear(SKIN) if mesh.kind == "skin" else c[i, :3] * 0.55
                colour[i] = skinned(x, v, mix(mesh.n), base.astype(np.float32), scene)
        done[want] = True

    frames, spread = 8, n("spread", 0.5)
    out = np.zeros((w * w, 3), np.float32)
    px_x, px_y = pix % w // over, pix // w // over
    for f in range(frames):
        noise = 52.9829189 * np.modf(np.stack([px_x + 5.588238 * f, px_y + 5.588238 * f], 1).astype(np.float64) @ np.array((0.06711056, 0.00583715)))[0] % 1
        # (the two by two of a pixel stand for the camera's own jitter: each a level of its own)
        noise = (noise + (pix % w % over + 2 * (pix // w % over)) * 0.25) % 1
        if m["_OwnNoise"] > 0:
            noise = (noise + c[:, 1]) % 1
        on = is_soft | (a + (noise - 0.5) * spread > m["_Cutoff"])
        # soft things are blended over what is behind them
        k = np.nonzero(on & ~is_soft)[0]
        first = k[np.concatenate([[True], pix[k][1:] != pix[k][:-1]])] if len(k) else k
        shade(first)
        frame = np.broadcast_to(back, (w * w, 3)).copy()
        frame[pix[first]] = colour[first]
        depth = np.full(w * w, 1e9, np.float32)
        depth[pix[first]] = z[first]
        s = np.nonzero(is_soft & (z < depth[pix] + 0.0004))[0][::-1]       # (far to near)
        if len(s):
            shade(s)
            rank = np.zeros(len(s), int)
            same = np.concatenate([[False], pix[s][1:] == pix[s][:-1]])
            for j in np.nonzero(same)[0]:
                rank[j] = rank[j - 1] + 1
            for r in range(rank.max() + 1):
                q = s[rank == r]
                frame[pix[q]] += (colour[q] - frame[pix[q]]) * np.minimum(c[q, 3] * firm[q], 1)[:, None]
        out += frame / frames
    out = out.reshape(px, over, px, over, 3).mean((1, 3))
    return out


def main():
    from concurrent.futures import ProcessPoolExecutor
    from PIL import Image, ImageDraw
    args = sys.argv[1:]
    folder, path = os.path.abspath(args[0]), args[1]
    how = dict(a.split("=", 1) for a in args[2:] if "=" in a and ":" not in a.split("=")[0])
    jobs = []
    for a in args[2:]:
        head = a.split("=")[0]
        if "=" in a and ":" not in head:
            continue
        names, _, own = a.partition(":")
        jobs.append((folder, names.split("+"), {**how, **dict(q.split("=", 1) if "=" in q else (q, "1") for q in own.split(",") if q)}))
    tile = int(how.get("tile", how.get("px", 480)))
    with ProcessPoolExecutor(min(len(jobs), int(how.get("jobs", 6)))) as pool:
        done = list(pool.map(_one, jobs))
    cols = min(int(how.get("cols", 4)), len(jobs))
    rows = (len(jobs) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * tile, rows * tile))
    for i, (im, job) in enumerate(zip(done, jobs)):
        im = Image.fromarray((np.clip(srgb(im), 0, 1) * 255 + 0.5).astype(np.uint8)).resize((tile, tile), Image.NEAREST if "far" in job[2] else Image.LANCZOS)
        if "label" in job[2]:
            ImageDraw.Draw(im).text((8, 6), job[2]["label"], fill=(255, 255, 255))
        sheet.paste(im, (i % cols * tile, i // cols * tile))
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    sheet.save(path)
    print("HAIRVIEW", path, sheet.size)


_TEX = {}


def _one(job):
    def textures(path):
        if path not in _TEX:
            _TEX[path] = Tex(path)
        return _TEX[path]
    folder, names, how = job
    return shot(folder, names, how, textures)


if __name__ == "__main__":
    if "bpy" in sys.modules or sys.argv[0].endswith("blender.exe") or "--" in sys.argv:
        dump()
    else:
        main()
