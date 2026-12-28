"""What the nurse is made of, over the guards' shape kit (guards/kit.py): white vitreous enamel on pressed iron — chipped
to the black iron, a rust ring round every chip, brown runs under them —, graphite composite, linen, brass; and the few
shapes the kit has no call for (a skin with relief, a rolled hem, a helical spring)."""
import functools
import math
from math import cos, pi, sin

import bmesh
import bpy
import numpy as np
from mathutils import Vector as V, noise as N
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

from guards import kit
from guards.kit import MT, flat, limb, mat, nd, principled, surf, wire


def enamel(name, base=(.56, .54, .48), chips=.648, scale=1.0, dirt=.9, rough=.17, seed=0):
    """Vitreous enamel on iron. Most edges are whole; where a sheet was knocked or handled the glaze is off along a hand's
    breadth of edge in shells of all sizes — a dark ground coat round bare metal —, and in the middle of a sheet it is seldom
    gone. `chips`: how high the noise must rise to break it (lower: more bare iron); `seed`: another sheet, broken elsewhere."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    b = principled(m)
    link = t.links.new
    place = nd(t, "VectorMath", operation="ADD")
    link(nd(t, "TexCoord").outputs["Object"], place.inputs[0])
    place.inputs[1].default_value = (3.7 * seed, 1.3 * seed, 2.9 * seed)
    co = place.outputs[0]

    def noi(s, d=8, ro=.6, stretch=None):
        n = nd(t, "TexNoise")
        for k, v in (("Scale", s * scale), ("Detail", d), ("Roughness", ro)):
            n.inputs[k].default_value = v
        if stretch:
            mp = nd(t, "Mapping")
            mp.inputs["Scale"].default_value = stretch
            link(co, mp.inputs[0])
            link(mp.outputs[0], n.inputs[0])
        else:
            link(co, n.inputs[0])
        return n.outputs[0]

    def ramp(f, a, z, lo=0.0, hi=1.0):
        r = nd(t, "MapRange")
        for i, v in enumerate((a, z, lo, hi)):
            r.inputs[i + 1].default_value = v
        link(f, r.inputs[0])
        return r.outputs[0]

    def ma(op, x, y):
        n = nd(t, "Math", operation=op, use_clamp=True)
        for i, v in enumerate((x, y)):
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                link(v, n.inputs[i])
        return n.outputs[0]

    def mix(f, a, c):
        n = nd(t, "Mix", data_type="RGBA")
        link(f, n.inputs[0])
        for i, v in ((6, a), (7, c)):
            if isinstance(v, tuple):
                n.inputs[i].default_value = (*v, 1)
            else:
                link(v, n.inputs[i])
        return n.outputs[2]
    big, mid, fine, run = noi(4.2), noi(17, 10, .68), noi(70, 4, .6), noi(26, 6, .55, (1, 1, .07))
    bv = nd(t, "Bevel", samples=8)
    bv.inputs[0].default_value = .011
    dp = nd(t, "VectorMath", operation="DOT_PRODUCT")
    link(bv.outputs[0], dp.inputs[0])
    link(nd(t, "NewGeometry").outputs["Normal"], dp.inputs[1])
    edge = ramp(dp.outputs["Value"], .994, .955)     # (a thin sheet's edge bends the bevel no further than this)
    knocked = ramp(noi(7.5, 2, .5), .495, .555)                       # which stretches of edge
    field = ma("ADD", ma("MULTIPLY", mid, .74), ma("MULTIPLY", big, .26))
    blow = ma("ADD", ma("MULTIPLY", noi(2.7, 3, .5), .80), ma("MULTIPLY", mid, .20))
    field = ma("MAXIMUM", field, ma("ADD", blow, chips - .618))
    shell = ma("ADD", ma("MULTIPLY", noi(34, 3, .5), .85), ma("ADD", chips - .765, ma("MULTIPLY", ma("MULTIPLY", edge, knocked), .40)))
    field = ma("MAXIMUM", field, shell)
    chip = ramp(field, chips, chips + .004)
    bare = ramp(field, chips + .045, chips + .055)
    ring = ma("MULTIPLY", ramp(field, chips - .016, chips), ramp(fine, .3, .6, .35, 1))
    ao = nd(t, "AmbientOcclusion", samples=6)
    ao.inputs["Distance"].default_value = .05
    hollow = ramp(ao.outputs["AO"], .88, .42)
    grime = ma("MULTIPLY", ma("ADD", hollow, ma("MULTIPLY", ramp(run, .50, .66), ramp(big, .42, .60, 0, .80))), dirt)
    col = mix(ramp(big, .42, .68, 0, .38), base, (base[0] * .83, base[1] * .76, base[2] * .60))     # yellowed with age
    col = mix(ma("MULTIPLY", ramp(fine, .52, .66), .16), col, (.20, .17, .13))                        # fine scuffs
    col = mix(ma("MULTIPLY", grime, .82), col, (.060, .043, .027))
    col = mix(ma("MULTIPLY", ring, .80), col, (.165, .070, .026))
    col = mix(chip, col, mix(ramp(fine, .50, .68), (.026, .025, .025), (.075, .032, .015)))
    col = mix(bare, col, mix(ramp(mid, .46, .56), (.20, .19, .18), (.105, .046, .021)))               # steel, or the rust on it
    link(col, b.inputs["Base Color"])
    link(ma("ADD", ma("MULTIPLY", chip, .3), ma("MULTIPLY", bare, .5)), b.inputs["Metallic"])
    link(ma("ADD", ma("ADD", ramp(fine, .3, .7, rough - .05, rough + .07), ma("MULTIPLY", grime, .42)),
            ma("ADD", ma("MULTIPLY", ring, .22), ma("MULTIPLY", chip, .5))), b.inputs["Roughness"])
    bp = nd(t, "Bump")
    bp.inputs["Strength"].default_value = .55
    bp.inputs["Distance"].default_value = .0016
    h = ma("SUBTRACT", ma("ADD", .6, ma("MULTIPLY", big, .08)), ma("MULTIPLY", chip, ma("ADD", .4, ma("MULTIPLY", fine, .3))))
    link(h, bp.inputs["Height"])
    link(bp.outputs[0], b.inputs["Normal"])
    return m


def materials(seed=0):
    """The kit's materials and the nurse's own; seed: where the dress's enamel is broken."""
    kit.materials()
    MT["enamel"] = enamel("enamel", seed=seed)
    MT["mask"] = enamel("mask", (.60, .575, .515), .655, 1.25, 1.0, .13)
    own = dict(
        graphite=dict(base=(.030, .031, .035), rough=.40, under=(.15, .15, .155), bare=0, edge=.9, dirt=.8, second=(.046, .046, .049), cover=.43, bump=.2),
        glove=dict(base=(.022, .022, .024), rough=.58, under=(.085, .083, .08), bare=0, edge=.8, dirt=.9, bump=.35),
        gauze=dict(base=(.195, .165, .118), rough=.95, under=(.13, .11, .08), bare=0, edge=.3, dirt=1.2, second=(.080, .042, .023), cover=.44, bump=.8, weave=True),
        painted=dict(base=(.013, .0125, .013), rough=.42, under=(.12, .115, .11), bare=0, edge=.35, dirt=.7, bump=.15),
        linen=dict(base=(.285, .250, .180), rough=.93, under=(.16, .13, .09), bare=0, edge=.35, dirt=1.3, second=(.185, .145, .095), cover=.425, scale=1.3, bump=.7, weave=True),
        cotton=dict(base=(.300, .272, .222), rough=.96, under=(.215, .185, .140), bare=0, edge=.25, dirt=1.2, second=(.225, .193, .145), cover=.43, scale=1.2, bump=.7, weave=True),
        ribbon=dict(base=(.024, .024, .027), rough=.80, under=(.085, .082, .078), bare=0, edge=.7, dirt=.9, second=(.050, .046, .042), cover=.44, scale=1.3, bump=.6, weave=True),
        bandage=dict(base=(.255, .230, .178), rough=.95, under=(.165, .140, .100), bare=0, edge=.4, dirt=1.2, second=(.135, .098, .060), cover=.455, scale=1.1, bump=.8, weave=True),
        brass=dict(base=(.30, .185, .072), rough=.40, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.06),
        chrome=dict(base=(.44, .44, .435), rough=.25, metal=.97, under=(.30, .27, .24), edge=.5, dirt=.8, rust=.18, bump=.12),
        tyre=dict(base=(.019, .0185, .018), rough=.82, under=(.075, .068, .058), bare=0, edge=.9, dirt=.7, second=(.070, .058, .044), cover=.41, bump=.4))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    for name in ("linen", "gauze", "cotton", "ribbon", "bandage"):                                 # (a thread finer than 2 texels bakes as moire: only hinted at)
        weave = next(n for n in MT[name].node_tree.nodes if n.type == "TEX_WAVE")
        weave.inputs["Scale"].default_value, weave.inputs["Distortion"].default_value = 125, .4
        weave.outputs[1].links[0].to_node.inputs[1].default_value = .13 if name == "gauze" else .06
    for name in ("linen", "cotton", "bandage"):
        folds = next(n for n in MT[name].node_tree.nodes if n.type == "AMBIENT_OCCLUSION")
        folds.inputs["Distance"].default_value = .015               # (a fold is shaded by the light, not dyed black)
    MT["dial"] = flat("dial", (.52, .50, .44), .35)
    MT["crack"] = flat("crack", (.17, .18, .18), .4)
    MT["empty"] = flat("empty", (.10, .115, .105), .08)
    for m in MT.values():
        floor_dirt(m)


def floor_dirt(m):
    """What the wheel throws up, over any material: thick on the fork and the mudguard, gone at the knees. (The wheel turns,
    so on it the dirt is even all round, not deeper below.)"""
    t = m.node_tree
    b = principled(m)
    link = t.links.new

    def ma(op, x, y):
        n = nd(t, "Math", operation=op, use_clamp=op != "SUBTRACT")
        for i, v in enumerate((x, y)):
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                link(v, n.inputs[i])
        return n.outputs[0]

    def ramp(f, a, z, lo=0.0, hi=1.0):
        r = nd(t, "MapRange")
        for i, v in enumerate((a, z, lo, hi)):
            r.inputs[i + 1].default_value = v
        link(f, r.inputs[0])
        return r.outputs[0]

    def mix(f, into, new):
        """The socket's own value gives way to `new` where f is 1."""
        n = nd(t, "Mix", data_type="RGBA")
        link(f, n.inputs[0])
        if into.links:
            link(into.links[0].from_socket, n.inputs[6])
        else:
            v = into.default_value
            n.inputs[6].default_value = v if hasattr(v, "__len__") else (v, v, v, 1)
        if isinstance(new, tuple):
            n.inputs[7].default_value = (*new, 1)
        else:
            link(new, n.inputs[7])
        link(n.outputs[2], into)
        return n.outputs[2]
    at = nd(t, "NewGeometry").outputs["Position"]
    xyz = nd(t, "SeparateXYZ")
    link(at, xyz.inputs[0])
    hub = nd(t, "VectorMath", operation="DISTANCE")
    flatten = nd(t, "VectorMath", operation="MULTIPLY")
    flatten.inputs[1].default_value = (0, 1, 1)
    link(at, flatten.inputs[0])
    link(flatten.outputs[0], hub.inputs[0])
    hub.inputs[1].default_value = (0, 0, .14)
    side = ma("ABSOLUTE", xyz.outputs[0], 0)
    wheel = ma("MULTIPLY", ma("LESS_THAN", hub.outputs["Value"], .1425), ma("LESS_THAN", side, .056))
    low = ramp(xyz.outputs[2], .56, .12)
    deep = ma("ADD", ma("MULTIPLY", low, ma("SUBTRACT", 1, wheel)), ma("MULTIPLY", wheel, .50))
    cloud, drops = nd(t, "TexNoise"), nd(t, "TexNoise")
    for n, scale, detail in ((cloud, 9, 9), (drops, 130, 2)):
        link(at, n.inputs[0])
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value, n.inputs["Roughness"].default_value = scale, detail, .62
    mud = ma("MULTIPLY", ramp(ma("ADD", ma("MULTIPLY", deep, .55), ma("MULTIPLY", cloud.outputs[0], .75)), .58, 1.02), .85)
    spots = ma("MULTIPLY", ramp(ma("ADD", drops.outputs[0], ma("MULTIPLY", deep, .06)), .655, .705), ramp(deep, 0, .25, 0, .55))
    mud = ma("MAXIMUM", mud, spots)
    earth = nd(t, "Mix", data_type="RGBA")
    link(ramp(drops.outputs[0], .35, .65), earth.inputs[0])
    earth.inputs[6].default_value, earth.inputs[7].default_value = (.050, .039, .027, 1), (.110, .090, .064, 1)
    mix(mud, b.inputs["Base Color"], earth.outputs[2])
    mix(mud, b.inputs["Roughness"], (.92, .92, .92))
    mix(mud, b.inputs["Metallic"], (0.0, 0.0, 0.0))


# --------------------------------------------------------------------------- what moves with what

class Role(str):
    """A part's name in the game that also knows its bone: a name, or a function of the points (N, 3) -> {bone: weights (N,)}."""
    bone = None


def to(role, bone):
    """What `bind` takes: the shapes that follow are of this role and move with this bone (nurses/rig.py)."""
    r = Role(role)
    r.bone = bone
    return r


def at_one(weigh, p):
    """What is rigid and lies on a cloth: all of it goes as the cloth goes at the point p."""
    return lambda pts: {k: np.full(len(pts), w[0]) for k, w in weigh(np.array([p])).items()}


def strung(first, last, p, q):
    """The weights of what is strung from the point p, where it goes as `first` does, to q, as `last` does: it stays straight."""
    p, d = np.array(p, float), np.array(q, float) - np.array(p, float)

    def weigh(pts):
        t = np.clip((pts - p) @ d / (d @ d), 0, 1)
        a, b = first(np.array([p])), last(np.array([p + d]))
        return {k: (1 - t) * a.get(k, np.zeros(1))[0] + t * b.get(k, np.zeros(1))[0] for k in {**a, **b}}
    return weigh


def between(a, b, p, q):
    """The weights of what runs from bone a at the point p to bone b at q: a cable, a ram, a hose."""
    p, d = np.array(p, float), np.array(q, float) - np.array(p, float)

    def weigh(pts):
        t = np.clip((pts - p) @ d / (d @ d), 0, 1)
        t = t * t * (3 - 2 * t)
        return {a: 1 - t, b: t}
    return weigh


def by_height(*rows):
    """The weights of what bends from bone to bone up its height: (z, bone) from below, at each z that bone alone."""
    def weigh(pts):
        out = {b: np.zeros(len(pts)) for _, b in rows}
        z = pts[:, 2]
        out[rows[0][1]] += z <= rows[0][0]
        out[rows[-1][1]] += z > rows[-1][0]
        for (z0, a), (z1, b) in zip(rows, rows[1:]):
            here = (z > z0) & (z <= z1)
            t = np.clip((z - z0) / (z1 - z0), 0, 1)
            t = t * t * (3 - 2 * t)
            out[a] += here * (1 - t)
            out[b] += here * t
        return out
    return weigh


def skirted(top, mid, low, share=1.0, front=False):
    """The weights of a cloth that hangs from her hips: the pelvis's down to `top`, by `mid` that of the chains round
    her (skirt.FL, FR, L, R, B) or of the two before her only, from there to `low` more and more of their lower halves'.
    Those two turn about her hips and her knees, each as its leg does (rig.CHAINS). share: how freely the others hang."""
    def weigh(pts):
        x, y, z = pts[:, 0], pts[:, 1] - .01, pts[:, 2]
        turn = np.degrees(np.arctan2(x, -y))                        # round her: 0 in front, + to her left
        side = {}
        for k, a in (("F", 0), ("L", 90), ("B", 180), ("R", -90)):
            full, none = (84, 128) if k == "F" else (30, 78)        # degrees: all of one chain's, nothing of it
            t = np.clip((none - np.abs((turn - a + 180) % 360 - 180)) / (none - full), 0, 1)
            side[k] = t * t * (3 - 2 * t)
        if front:
            side = {"F": np.ones(len(pts))}
        t = np.clip((x + .045) / .09, 0, 1)
        t = t * t * (3 - 2 * t)
        ahead = side.pop("F")
        side = {k: w * (1 - ahead) for k, w in side.items()} | {"FL": ahead * t, "FR": ahead * (1 - t)}
        whole = sum(side.values()) + 1e-9

        def fall(a, b):
            t = np.clip((a - z) / (a - b), 0, 1)
            return t * t * (3 - 2 * t)
        out = {"pelvis": np.ones(len(pts))}
        for k, w in side.items():
            hung = fall(top, mid) * (1 if k[0] == "F" else share) * w / whole
            under = fall(.65, .49) if k[0] == "F" else fall(mid, low)
            out[f"skirt.{k}1"], out[f"skirt.{k}2"] = hung * (1 - under), hung * under
            out["pelvis"] = out["pelvis"] - hung
        return out
    return weigh


WAISTED = by_height((1.085, "pelvis"), (1.128, "spine"), (1.172, "chest"))     # what goes round her waist, and what runs through it
NECKED = by_height((1.452, "chest"), (1.490, "neck"), (1.530, "head"))


# --------------------------------------------------------------------------- shapes

def sides(r):
    """How many sides a round shape of radius r keeps in the game (for the kit: she is seen closer than a guard)."""
    return next((n for limit, n in ((.008, 5), (.014, 6), (.024, 8), (.036, 11), (.055, 16)) if r < limit), 20)


@functools.lru_cache(None)
def _slopes(T):
    """How fast an outline's columns change at each of its rows, so that the curve through them neither waves nor overshoots."""
    h = [q[0] - p[0] for p, q in zip(T, T[1:])]
    out = []
    for c in range(1, len(T[0])):
        d = [(q[c] - p[c]) / k for p, q, k in zip(T, T[1:], h)]
        inner = [0 if a * b <= 0 else 3 * (j + k) / ((2 * k + j) / a + (k + 2 * j) / b) for a, b, j, k in zip(d, d[1:], h, h[1:])]
        out.append([d[0], *inner, d[-1]])
    return out


def prof(T, z):
    """The kit's reading of an outline between its rows, without the ring it leaves at every row."""
    T = tuple(T)
    if z <= T[0][0] or z >= T[-1][0]:
        return list(T[0 if z <= T[0][0] else -1][1:])
    i = next(k for k in range(len(T) - 1) if z <= T[k + 1][0])
    p, q, m = T[i], T[i + 1], _slopes(T)
    h = q[0] - p[0]
    t = (z - p[0]) / h
    a, b = t * t * (3 - 2 * t), t * (1 - t)
    return [p[c + 1] * (1 - a) + q[c + 1] * a + h * b * ((1 - t) * s[i] - t * s[i + 1]) for c, s in enumerate(m)]


def bump(d, w):
    """A soft hill: 1 at d = 0, gone at about 2.5 w."""
    return math.exp(-(d / w) ** 2)


def bar(sz, m, X, bevel=.0006):
    """A box too thin for `box` to give it a game mesh, and with nothing behind it that could show it: twelve triangles of its own."""
    return kit.put(kit._cube(sz), m, X, min(bevel, min(sz) * .4), lo=kit._cube(sz))


def cut(f, g, nu, nv):
    """A plate's surface f(u, v) cut along the line g(u, v) = 0 (kept where g > 0) without the steps of its grid: what
    `surf` takes as f and keep — the corners on the cut slide along the plate onto the line."""
    keep = [[g((i + .5) / nu, (j + .5) / nv) > 0 for j in range(nv)] for i in range(nu)]

    def moved(i, j):
        near = {keep[a][b] for a in (i - 1, i) for b in (j - 1, j) if 0 <= a < nu and 0 <= b < nv}
        x, y = float(i), float(j)
        if len(near) == 2:
            for _ in range(3):
                e = .35
                here = g(x / nu, y / nv)
                dx = 0 if i in (0, nu) else (g((x + e) / nu, y / nv) - g((x - e) / nu, y / nv)) / (2 * e)
                dy = 0 if j in (0, nv) else (g(x / nu, (y + e) / nv) - g(x / nu, (y - e) / nv)) / (2 * e)
                q = dx * dx + dy * dy
                if q < 1e-12:
                    break
                x, y = x - here * dx / q, y - here * dy / q
                far = max(abs(x - i), abs(y - j)) / .62
                if far > 1:
                    x, y = i + (x - i) / far, j + (y - j) / far
                    break
        return x / nu, y / nv
    return lambda u, v: f(*moved(round(u * nu), round(v * nv))), lambda u, v: keep[min(int(u * nu), nu - 1)][min(int(v * nv), nv - 1)]


def plate(f, nu, nv, th, m, X=None, g=None, dn=.0003, bevel=.0009, tris=None, grid=None, rim=True, back=0.0, reach=.004, uvf=None,
          low=None):
    """`surf` with a game mesh fit for a thin sheet: its face alone is simplified — to `tris` triangles, or taken on a
    `grid` of its own (columns, and rows or where they lie) —, then gets a rim as thick as the sheet and, where its back is
    seen, a back with that share of the face's triangles. (A closed sheet simplified as a whole cuts through itself.)
    g: where the sheet is cut (`cut`); uvf(point): its unrolling in metres (else `_unrolled`); low: a calmer skin the game mesh is taken on, when not on f."""
    skin, keep = cut(f, g, nu, nv) if g else (f, None)
    part = surf(skin, nu, nv, th, m, X, keep, dn, bevel, lo=False)
    full = _sheet(low or f, *grid, None, 0) if grid else _sheet((cut(low, g, nu, nv)[0] if g else low) if low else skin, nu, nv, keep, dn)
    face = full if grid else _fewer(full, tris)
    th = max(th, .0020)
    vs, fs, uv = [], [], []

    def add(points, faces, uvs):
        k = len(vs)
        vs.extend(points)
        fs.extend(tuple(i + k for i in t) for t in faces)
        uv.extend(uvs)

    def laid(sheet):
        out = []
        for t, c in zip(sheet.faces, sheet.corners):
            p = [sheet.points[k] for k in t]
            out.append(_even(p, tuple(uvf(q) for q in p) if uvf else full.unroll(c)))
        return out
    add(face.points, face.faces, laid(face))
    if rim:
        add(*_rim(face.points, face.normals, face.faces, th))
    if back:
        q = face if back >= 1 or grid else _fewer(full, max(12, int(tris * back)))
        add([p - n * th for p, n in zip(q.points, q.normals)] if q is face else _sunk(q, face, th), [t[::-1] for t in q.faces], [tuple((-x, y) for x, y in t[::-1]) for t in laid(q)])
    part.lo = (np.array([(X @ v if X is not None else v)[:] for v in vs]), fs)
    part.uv, part.reach = uv, reach
    return part


class Sheet:
    """A sheet's face: points, normals, triangles, and where each triangle's corners lie on the sheet's grid (column, row)."""

    def __init__(self, bm, corners, unroll=None):
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
        bm.normal_update()
        bm.verts.index_update()
        self.points, self.normals = [v.co.copy() for v in bm.verts], [v.normal.copy() for v in bm.verts]
        self.faces = [tuple(v.index for v in f.verts) for f in bm.faces]
        self.corners, self.unroll = corners(bm), unroll
        bm.free()


def _sheet(f, nu, nv, keep, dn):
    """A sheet on its whole grid."""
    rows = [j / nv for j in range(nv + 1)] if isinstance(nv, int) else nv
    nv = len(rows) - 1
    P = [[kit.dent(V(f(i / nu, v)), dn) for v in rows] for i in range(nu + 1)]
    bm = bmesh.new()
    layer = bm.loops.layers.uv.new("UV")
    vs = {}
    for i in range(nu):
        for j in range(nv):
            if keep and not keep((i + .5) / nu, (j + .5) / nv):
                continue
            q = ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))
            for c in q:
                if c not in vs:
                    vs[c] = bm.verts.new(P[c[0]][c[1]])
            face = bm.faces.new([vs[c] for c in q])
            for loop, c in zip(face.loops, q):
                loop[layer].uv = c
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    return Sheet(bm, lambda b: [tuple(tuple(l[layer].uv) for l in t.loops) for t in b.faces], _unrolled(np.array([[p[:] for p in r] for r in P])))


def _unrolled(P, width=.16):
    """How a triangle of a sheet (its corners on the grid P) is laid flat, in metres: the sheet is cut in sectors about this
    wide, each unrolled from its own middle — a flared one laid out whole would be sheared at its ends."""
    nu, nv = P.shape[0] - 1, P.shape[1] - 1
    X = np.concatenate([np.zeros((1, nv + 1)), np.linalg.norm(P[1:] - P[:-1], axis=-1).cumsum(0)])
    up = P[:, -1] - P[:, 0]
    up /= np.maximum(np.linalg.norm(up, axis=-1, keepdims=True), 1e-9)
    low = np.concatenate([[0], ((P[1:, 0] - P[:-1, 0]) * (up[1:] + up[:-1]) / 2).sum(-1).cumsum()])
    Y = low[:, None] + np.concatenate([np.zeros((nu + 1, 1)), np.linalg.norm(P[:, 1:] - P[:, :-1], axis=-1).cumsum(1)], 1)
    closed = np.linalg.norm(P[0] - P[-1], axis=-1).max() < 1e-4
    n = max(1, round(X[-1].mean() / width))

    def at(A, u, v):
        i, j = min(int(u), nu - 1), min(int(v), nv - 1)
        a, b = u - i, v - j
        return (A[i, j] * (1 - a) + A[i + 1, j] * a) * (1 - b) + (A[i, j + 1] * (1 - a) + A[i + 1, j + 1] * a) * b

    def unroll(corners):
        us = [c[0] for c in corners]
        if closed:
            us = [u - nu * round((u - us[0]) / nu) for u in us]
        k = math.floor(sum(us) / 3 / nu * n)
        mid = (k + .5) / n * nu
        out = []
        for u, (_, v) in zip(us, corners):
            turn = math.floor(u / nu) if closed and not 0 <= u <= nu else 0
            u = min(max(u - turn * nu, 0), nu)
            there = math.floor(mid / nu)
            out.append((at(X, u, v) + turn * at(X, nu, v) - at(X, mid - there * nu, v) - there * at(X, nu, v), at(Y, u, v)))
        return tuple(out)
    return unroll


def _even(p, q):
    """A triangle's UVs q, or, where they squeeze or fold it (round a dome's top), the triangle laid flat by itself."""
    sides = [((p[i] - p[i - 1]).length, math.hypot(q[i][0] - q[i - 1][0], q[i][1] - q[i - 1][1])) for i in range(3)]
    e, f = p[1] - p[0], p[2] - p[0]
    area = (q[1][0] - q[0][0]) * (q[2][1] - q[0][1]) - (q[2][0] - q[0][0]) * (q[1][1] - q[0][1])
    if area > .4 * e.cross(f).length and all(.45 * a < b < 2.2 * a for a, b in sides):
        return q
    x = f.dot(e) / max(e.length, 1e-9)
    return (0, 0), (e.length, 0), (x, math.sqrt(max(f.length_squared - x * x, 1e-12)))


def _fewer(sheet, tris):
    """A sheet collapsed to fewer triangles, their corners found again on the full one."""
    if len(sheet.faces) <= tris:
        return sheet
    me = bpy.data.meshes.new("sheet")
    me.from_pydata(sheet.points, [], sheet.faces)
    o = bpy.data.objects.new("sheet", me)
    bpy.context.scene.collection.objects.link(o)
    d = o.modifiers.new("d", "DECIMATE")
    d.ratio, d.use_collapse_triangulate = tris / len(sheet.faces), True
    bm = bmesh.new()
    bm.from_object(o, bpy.context.evaluated_depsgraph_get())
    bpy.data.objects.remove(o)
    bpy.data.meshes.remove(me)
    bmesh.ops.triangulate(bm, faces=[t for t in bm.faces if len(t.verts) > 3])
    tree = BVHTree.FromPolygons(sheet.points, sheet.faces)

    def lies(p):
        at, _, i, _ = tree.find_nearest(p)
        return barycentric_transform(at, *(sheet.points[k] for k in sheet.faces[i]), *(V((*c, 0)) for c in sheet.corners[i]))[:2]

    def corners(b):
        spot = [lies(v.co) for v in b.verts]
        return [tuple(spot[v.index] for v in t.verts) for t in b.faces]
    return Sheet(bm, corners)


def _sunk(back, face, th):
    """The points of a sheet's back, simplified more than its face: a thickness under it, and further — up to 1 cm — where
    it would still come out through the face."""
    deep, clear = [th] * len(back.points), .0008
    front = BVHTree.FromPolygons(face.points, face.faces)
    spots = [(i / 4, j / 4, (4 - i - j) / 4) for i in range(5) for j in range(5 - i)]
    for _ in range(8):
        P = [p - n * d for p, n, d in zip(back.points, back.normals, deep)]
        push = [0.0] * len(P)

        def mend(corners, off, n, way):                             # (off a sheet's edge there is nothing to come through)
            if abs(off.dot(n)) > .8 * off.length:
                for k in corners:
                    push[k] = max(push[k], off.dot(n) * way + clear)
        for t in back.faces:
            for w in spots:
                q = sum((P[k] * x for k, x in zip(t, w)), V())
                at, n, _, _ = front.find_nearest(q)
                mend(t, q - at, n, 1)
        behind = BVHTree.FromPolygons(P, back.faces)
        for q in face.points:
            at, n, i, _ = behind.find_nearest(q)
            mend(back.faces[i], q - at, n, -1)
        if not any(push):
            break
        deep = [min(d + x, .010) for d, x in zip(deep, push)]
    return P


def _rim(points, normals, faces, th):
    """The strip round a sheet's open edges, as thick as the sheet."""
    sides = {(t[k], t[(k + 1) % 3]) for t in faces for k in range(3)}
    left = {}
    for a, b in sorted(sides):
        if (b, a) not in sides:
            left.setdefault(a, []).append(b)
    vs, fs, uv, strip = [], [], [], 0
    while left:
        a, run = min(left), 0.0
        while a in left:
            b = left[a].pop()
            if not left[a]:
                del left[a]
            k = len(vs)
            vs += [points[a], points[b], points[b] - normals[b] * th, points[a] - normals[a] * th]
            fs += [(k + 1, k, k + 3), (k + 1, k + 3, k + 2)]
            x0, x1, y = run, run + (points[b] - points[a]).length, strip * 1.0        # (every strip an island of its own)
            uv += [((x1, y), (x0, y), (x0, y + th)), ((x1, y), (x0, y + th), (x1, y + th))]
            run = x1
            if run > .16:
                run, strip = 0.0, strip + 1
            a = b
        strip += 1
    return vs, fs, uv


def outward():
    """Turns the closed game meshes that came out inside out: the kit's plain boxes do when they are turned over (they take
    their normals from before the turn)."""
    for p in kit.PARTS:
        if not p.lo:
            continue
        vs, fs = p.lo
        sides = {(t[k], t[(k + 1) % 3]) for t in fs for k in range(3)}
        if any((b, a) not in sides for a, b in sides):
            continue
        t = vs[np.array(fs)] - vs.mean(0)
        if np.einsum("ij,ij->i", t[:, 0], np.cross(t[:, 1], t[:, 2])).sum() < 0:
            p.lo = (vs, [f[::-1] for f in fs])
            p.uv = [u[::-1] for u in p.uv] if p.uv else None


def clearance(baked_with):
    """A baking ray that starts inside a detail brings back its black inside: every part's rays start above what stands on
    it without a game mesh of its own (buttons, bolts), though at most 4 mm higher than its own reach — a box's rays by
    more, its faces are carried out along the corners' normals. baked_with(part): a key, the same for the parts that are
    baked together."""
    groups = {}
    for p in kit.PARTS:
        groups.setdefault(baked_with(p), []).append(p)
        if p.lo and p.hi.type == "CURVE":                           # a cable is a three-sided tube in the game
            p.reach = max(p.reach, min(p.hi.data.bevel_depth * 1.25, .0074))
    for parts in groups.values():
        vs, fs, own, high = [], [], [], {}
        for p in parts:
            if p.lo:
                fs += [tuple(i + len(vs) for i in t) for t in p.lo[1]]
                own += [(p, k) for k in _lean(p.lo)]
                vs += [V(v) for v in p.lo[0]]
        tree = BVHTree.FromPolygons(vs, fs)
        for p in parts:
            if p.lo or p.hi.type != "MESH":
                continue
            for v in p.hi.data.vertices:
                at, n, i, _ = tree.find_nearest(v.co, .012)
                if at is not None:
                    q, lean = own[i]
                    high[q] = max(high.get(q, 0), ((v.co - at).dot(n) + .0006) / lean)
        for p, h in high.items():
            p.reach = max(p.reach, min(h, p.reach + .004, .0074))     # (above .0075 the bake looks deep: guards/bake.py)


def _lean(lo):
    """What share of a part's reach each face of its game mesh is moved out by: the bake moves the corners along their
    normals (guards/bake.py: _cage), which lean away from the face on a box."""
    me = bpy.data.meshes.new("lean")
    me.from_pydata([tuple(v) for v in lo[0]], [], lo[1])
    out = [max(.5, min(me.vertices[i].normal.dot(f.normal) for i in f.vertices)) for f in me.polygons]
    bpy.data.meshes.remove(me)
    return out


def ring_skin(T, a0, a1, z0, z1, n=2.3, off=0.0, lift=None):
    """A patch of a limb's skin between heights that may change round it (z0, z1: numbers or functions of the angle in
    degrees), raised by lift(angle, z)."""
    low = z0 if callable(z0) else lambda a: z0
    high = z1 if callable(z1) else lambda a: z1

    def f(u, v):
        a = a0 + (a1 - a0) * u
        z = low(a) + (high(a) - low(a)) * v
        o = off + (lift(a, z) if lift else 0)
        return limb(T, a, a, 0, 1, n, o)(0, z)
    return f


def torn(seed, u, v, coarse=14, fine=40):
    """How deep a cloth's edge is torn at u: 0.5 .. about 1.6."""
    return .5 + .9 * abs(N.noise(V((u * coarse, seed, v)))) + .5 * abs(N.noise(V((u * fine, seed, 1))))


def bandage(X, T, z0, z1, turns, wd=.026, seed=0, sides=14, rows=8):
    """The kit's `wrap` seen from near: its game mesh steps out and in with the windings and begins and ends where they do,
    instead of being a smooth sleeve."""
    kit.wrap(X, T, z0, z1, turns, wd, seed=seed)
    part = kit.PARTS[-1]
    dense = BVHTree.FromObject(part.hi, bpy.context.evaluated_depsgraph_get())

    def height(a, z):
        """A point of the limb, its outward direction, and how far the winding stands off it there (0: none)."""
        w, d, cx, cy = kit.prof(T, z)
        out = V((sin(a), -cos(a), 0))
        p = V((cx + w * sin(a), cy - d * cos(a), z))
        hit = dense.ray_cast(X @ (p + out * .03), X.to_3x3() @ -out, .03)[0]
        return p, out, (X.inverted() @ hit - p).dot(out) if hit else 0
    vs, fs = [], []
    for i in range(sides + 1):                                      # (the first and the last column: the winding's two ends, one over the other)
        a = 2 * pi * i / sides
        seen = min(max(a, .03), 2 * pi - .03)
        near = [min(max(a + d, .03), 2 * pi - .03) for d in (-pi / sides, 0, pi / sides)]       # (so that it covers the winding between the columns too)
        there = [z for z in np.arange(z0 - wd, z1 + wd, .001) if any(height(b, z)[2] > .0005 for b in near)]
        for j in range(rows + 1):
            z = there[0] + (there[-1] - there[0]) * j / rows
            h = height(seen, z)[2]
            p, out, _ = height(a - .06 * (i == 0), z)
            vs.append(X @ (p + out * (h + .0008 if 0 < j < rows else -.001)))
    for i in range(sides):
        for j in range(rows):
            q = i * (rows + 1) + j
            fs += [(q, q + rows + 1, q + rows + 2), (q, q + rows + 2, q + 1)]
    part.lo, part.reach = (np.array([v[:] for v in vs]), fs), .006


def spring(X, r, z0, z1, turns, wd=.0023, m="chrome"):
    """A coil spring about the local z; in the game it is baked on a sleeve."""
    k = int(turns * 10)
    part = wire([[X @ V((r * cos(2 * pi * i / 10), r * sin(2 * pi * i / 10), z0 + (z1 - z0) * i / k)) for i in range(k + 1)]], m, wd, 3, lo=False)
    T = [(z0 - .01, r - .001, r - .001, 0, 0), (z1 + .01, r - .001, r - .001, 0, 0)]
    kit.sleeve(part, X, T, z0 - .002, z1 + .002, wd * .7, 8)
    part.reach = .006


def solid(role, verts, faces):
    """A mesh that is not baked (it wears a material of the game: the lens, the serum)."""
    me = bpy.data.meshes.new(role)
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in verts]
    for f in faces:
        bm.faces.new([vs[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.set_sharp_from_angle(angle=math.radians(40))
    me.uv_layers.new(name="UV")
    return me


def turned(profile, seg, X):
    """Vertices and faces of a turned shape for `solid`: the profile (r, z), its ends on the axis."""
    vs, fs, before = [], [], None
    for r, z in profile:
        ring = list(range(len(vs), len(vs) + (seg if r else 1)))
        vs += [X @ V((r * cos(2 * pi * i / seg), r * sin(2 * pi * i / seg), z)) for i in range(seg)] if r else [X @ V((0, 0, z))]
        if before:
            for i in range(seg):
                j = (i + 1) % seg
                f = [before[i % len(before)], before[j % len(before)], ring[j % len(ring)], ring[i % len(ring)]]
                fs.append(list(dict.fromkeys(f)))
        before = ring
    return vs, fs
