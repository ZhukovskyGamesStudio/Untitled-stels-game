"""The guards' shape kit: every call makes a dense shape with a procedural worn material and, beside it, the game mesh of the
same shape (fewer sides, no small stuff). The dense one is baked onto the game one (guards/bake.py).

What belongs to what is set before the shapes, not passed to each of them: `group` (which mesh of the file), `bind` /
`bind_between` (which bone moves it), `detail` (triangles) and `texel` (texture) weights. A shape too small for the game
(a bolt, a scratch, a thin wire) gets no game mesh: it is baked onto the nearest shape of its group."""
import math
import random
from math import cos, pi, sin

import bmesh
import bpy
import numpy as np
from mathutils import Matrix as M, Vector as V, noise as N

R = random.Random(7)


class Part:
    """One shape: the dense object, the game mesh (vertices, faces, own UVs in metres or None) and how it is bound."""
    def __init__(self, hi):
        self.hi, self.lo, self.uv = hi, None, None
        self.group, self.bind, self.texel, self.reach = STATE.group, STATE.bind, STATE.texel, 0.006


class State:
    group, bind, detail, texel = "Body", "hips", 1.0, 1.0


STATE = State()
PARTS = []
DENSITY = 2300                  # triangles of a plate per square metre of its face, both sides together


def group(name):
    STATE.group = name


def bind(bone, detail=1.0, texel=1.0):
    """What follows moves with one bone."""
    STATE.bind, STATE.detail, STATE.texel = bone, detail, texel


def bind_between(a, b, p, q, detail=1.0, texel=1.0):
    """What follows runs from bone `a` at the point p to bone `b` at q: a cable, a piston, a cloth."""
    p, q = np.array(p, float), np.array(q, float)
    d = q - p

    def weigh(pts):
        t = np.clip((pts - p) @ d / (d @ d), 0, 1)
        t = t * t * (3 - 2 * t)
        return {a: 1 - t, b: t}
    STATE.bind, STATE.detail, STATE.texel = weigh, detail, texel


def bind_by(weigh, detail=1.0, texel=1.0):
    """What follows is weighed by a function of the points (N, 3) -> {bone: weights (N,)}."""
    STATE.bind, STATE.detail, STATE.texel = weigh, detail, texel


# --------------------------------------------------------------------------- materials

def nd(tree, kind, **kw):
    n = tree.nodes.new("ShaderNode" + kind)
    for k, v in kw.items():
        setattr(n, k, v)
    return n


def principled(m):
    return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def mat(name, base, rough=.5, metal=0, under=(.32, .31, .30), bare=1.0, edge=.7, dirt=.8, second=None, cover=.5, rust=0,
        scale=1.0, bump=.25, weave=False):
    """A worn material: the base paint, a second hand-brushed coat over it (`second`, `cover`), what is `under` the paint
    showing at the edges and scratches (`edge`; `bare` metal), rust, and grime in the hollows (`dirt`)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    b = principled(m)
    link = t.links.new
    co = nd(t, "TexCoord").outputs["Object"]

    def noi(s, d=8, ro=.6, st=None):
        n = nd(t, "TexNoise")
        n.inputs["Scale"].default_value = s * scale
        n.inputs["Detail"].default_value = d
        n.inputs["Roughness"].default_value = ro
        if st:
            mp = nd(t, "Mapping")
            mp.inputs["Scale"].default_value = st
            link(co, mp.inputs[0])
            link(mp.outputs[0], n.inputs[0])
        else:
            link(co, n.inputs[0])
        return n.outputs[0]

    def ramp(f, a, z, lo=0, hi=1):
        r = nd(t, "MapRange")
        for i, v in enumerate((a, z, lo, hi)):
            r.inputs[i + 1].default_value = v
        link(f, r.inputs[0])
        return r.outputs[0]

    def ma(op, x, y):
        n = nd(t, "Math", operation=op)
        for i, v in enumerate((x, y)):
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                link(v, n.inputs[i])
        n.use_clamp = True
        return n.outputs[0]

    def mix(f, a, c):
        n = nd(t, "Mix", data_type="RGBA")
        if isinstance(f, (int, float)):
            n.inputs[0].default_value = f
        else:
            link(f, n.inputs[0])
        for i, v in ((6, a), (7, c)):
            if isinstance(v, tuple):
                n.inputs[i].default_value = (*v, 1)
            else:
                link(v, n.inputs[i])
        return n.outputs[2]
    big, fine, streak = noi(5), noi(38), noi(9, 6, .6, (1, 1, .12))
    col = mix(ramp(fine, .35, .7, 0, .35), base, tuple(c * .6 for c in base))
    if second:
        coat = ma("ADD", ma("ADD", ma("MULTIPLY", big, .42), ma("MULTIPLY", streak, .33)), ma("MULTIPLY", noi(34, 12, .74), .30))
        col = mix(ramp(coat, cover + .006, cover - .004), col, second)
    # worn edges: the bevelled normal against the flat one; and scratches
    bv = nd(t, "Bevel", samples=6)
    bv.inputs[0].default_value = .007
    dp = nd(t, "VectorMath", operation="DOT_PRODUCT")
    link(bv.outputs[0], dp.inputs[0])
    link(nd(t, "NewGeometry").outputs["Normal"], dp.inputs[1])
    wear = ma("MULTIPLY", ma("MULTIPLY", ramp(dp.outputs["Value"], .985, .86), ramp(noi(26), .38, .6)), edge * 1.4)
    scratch = ramp(noi(60, 3, .5, (1, 1, .05)), .66, .72, 0, edge * .55)
    wear = ma("ADD", wear, ma("MULTIPLY", scratch, ramp(big, .45, .65)))
    col = mix(wear, col, under)
    if rust:
        rs = ma("ADD", ma("MULTIPLY", wear, rust), ramp(noi(11, 10, .7), .62 - .2 * rust, .75 - .15 * rust, 0, min(1, rust * 1.2)))
        col = mix(rs, col, mix(ramp(fine, .4, .65), (.055, .022, .011), (.17, .065, .022)))
    ao = nd(t, "AmbientOcclusion", samples=6)
    ao.inputs["Distance"].default_value = .07
    hollow = ramp(ao.outputs["AO"], .85, .35)
    grime = ma("MULTIPLY", ma("ADD", hollow, ramp(ma("MULTIPLY", streak, big), .24, .42, 0, .65)), dirt)
    link(mix(grime, col, (.022, .017, .012)), b.inputs["Base Color"])
    mt = ma("MULTIPLY", wear, bare) if not metal else metal
    if rust:
        mt = ma("SUBTRACT", mt, rs)
    link(ma("SUBTRACT", mt, ma("MULTIPLY", grime, .7)), b.inputs["Metallic"])
    ro = ma("ADD", ramp(fine, .3, .7, rough - .1, rough + .12), ma("MULTIPLY", grime, .35))
    link(ma("SUBTRACT", ro, ma("MULTIPLY", wear, .18)), b.inputs["Roughness"])
    bp = nd(t, "Bump")
    bp.inputs["Strength"].default_value = bump
    bp.inputs["Distance"].default_value = .0025
    h = ma("SUBTRACT", ma("ADD", ma("MULTIPLY", fine, .4), ma("MULTIPLY", big, .6)), ma("MULTIPLY", wear, .5))
    if weave:
        w = nd(t, "TexWave", wave_type="BANDS", bands_direction="DIAGONAL")
        w.inputs["Scale"].default_value = 95
        w.inputs["Distortion"].default_value = 1.5
        link(co, w.inputs[0])
        h = ma("ADD", ma("MULTIPLY", h, .6), ma("MULTIPLY", w.outputs[1], .4))
    link(h, bp.inputs["Height"])
    link(bp.outputs[0], b.inputs["Normal"])
    return m


def flat(name, colour, rough, metal=0.0):
    """A plain material: glass, a dead screen, a clear bag."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = principled(m)
    b.inputs["Base Color"].default_value = (*colour, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    return m


TAR = (.012, .0115, .012)
MT = {}


def materials():
    """What the guards are made of, by name."""
    s = dict(
        shell=dict(base=(.30, .275, .225), rough=.42, under=(.20, .19, .17), bare=0, edge=.6, dirt=1.0, second=TAR, cover=.575),
        face=dict(base=(.34, .31, .25), rough=.40, under=(.17, .16, .14), bare=.25, edge=.9, dirt=1.5, second=(.040, .034, .028), cover=.452, scale=1.9, bump=.3),
        tar=dict(base=TAR, rough=.38, under=(.33, .31, .27), bare=0, edge=.75, second=(.02, .019, .018), bump=.45),
        frame=dict(base=(.10, .10, .105), rough=.42, metal=.9, under=(.42, .41, .40), edge=.8, dirt=.9),
        steel=dict(base=(.36, .355, .35), rough=.36, metal=.95, under=(.55, .54, .52), edge=.8, dirt=1.0, rust=.35),
        sheet=dict(base=(.017, .017, .018), rough=.45, under=(.17, .16, .145), edge=1.0, dirt=1.0, second=(.045, .040, .034), cover=.46, rust=.75, bump=.5),
        rusty=dict(base=(.10, .085, .075), rough=.62, metal=.6, under=(.35, .33, .3), edge=.6, dirt=1.0, rust=.85),
        rubber=dict(base=(.018, .018, .018), rough=.72, under=(.05, .048, .045), bare=0, edge=.5, dirt=.9, bump=.2),
        cable=dict(base=(.022, .022, .024), under=(.05, .05, .05), bare=0, edge=.2, dirt=.9),
        cableb=dict(base=(.03, .055, .10), under=(.05, .05, .05), bare=0, edge=.2, dirt=1.0),
        cableg=dict(base=(.16, .15, .135), rough=.55, under=(.05, .05, .05), bare=0, edge=.2, dirt=1.0),
        key=dict(base=(.27, .25, .205), under=(.1, .1, .09), bare=0, edge=.3, dirt=1.0, bump=.1),
        keyd=dict(base=(.03, .03, .032), rough=.45, under=(.1, .1, .09), bare=0, edge=.3, dirt=.9, bump=.1),
        keyb=dict(base=(.035, .085, .15), under=(.1, .1, .09), bare=0, edge=.3, dirt=1.0, bump=.1),
        gold=dict(base=(.33, .20, .075), rough=.42, metal=.9, under=(.55, .40, .2), edge=.7, dirt=1.15, rust=.12),
        slat=dict(base=(.045, .085, .14), under=(.36, .35, .33), edge=.9, dirt=1.0, rust=.22),
        cloth=dict(base=(.13, .15, .14), rough=.92, under=(.10, .09, .075), bare=0, edge=.3, dirt=1.1, second=(.06, .05, .04), cover=.47, bump=.7, weave=True),
        gauze=dict(base=(.27, .235, .175), rough=.95, under=(.2, .17, .12), bare=0, edge=.3, dirt=1.1, second=(.10, .055, .03), cover=.44, bump=.8, weave=True),
        leather=dict(base=(.055, .03, .018), rough=.6, under=(.16, .09, .05), bare=0, edge=.7, dirt=.9, bump=.5),
        paper=dict(base=(.36, .33, .26), rough=.7, under=(.3, .28, .22), bare=0, edge=.3, dirt=1.0, bump=.1),
        red=dict(base=(.20, .022, .016), under=(.3, .28, .22), bare=0, edge=.6, dirt=1.0),
        blue=dict(base=(.03, .12, .28), under=(.36, .34, .29), bare=0, edge=.8, dirt=.9, second=(.36, .34, .29), cover=.40, bump=.1),
        white=dict(base=(.40, .38, .33), under=(.2, .2, .2), bare=0, edge=.3, bump=.1),
        cab=dict(base=(.085, .10, .098), rough=.44, under=(.34, .33, .31), edge=1.1, dirt=1.2, second=(.05, .045, .038), cover=.44, rust=.75, bump=.3),
        case=dict(base=(.075, .020, .018), under=(.25, .16, .13), bare=0, edge=.9, dirt=1.2, second=(.035, .022, .018), cover=.45, bump=.4),
        hose=dict(base=(.125, .045, .030), rough=.9, under=(.25, .2, .15), bare=0, edge=.5, dirt=1.3, second=(.07, .05, .04), cover=.47, bump=.8, weave=True),
        conc=dict(base=(.155, .150, .140), rough=.95, under=(.27, .26, .245), bare=0, edge=.5, dirt=1.3, second=(.075, .070, .062), cover=.45, scale=2.2, bump=.55),
        tagr=dict(base=(.10, .022, .018), rough=.7, under=(.3, .27, .2), bare=0, dirt=1.3, second=(.05, .035, .028), cover=.46, scale=3),
        tagb=dict(base=(.03, .060, .095), rough=.7, under=(.3, .27, .2), bare=0, dirt=1.3, second=(.04, .04, .038), cover=.46, scale=3),
        wood=dict(base=(.13, .075, .035), rough=.6, under=(.24, .17, .10), bare=0, edge=.8, dirt=1.1, second=(.05, .03, .02), cover=.44, bump=.5))
    for name, k in s.items():
        MT[name] = mat(name, **k)
    MT["glass"] = flat("glass", (.012, .013, .018), .08)
    MT["screen"] = flat("screen", (.016, .030, .028), .14)
    MT["crack"] = flat("crack", (.45, .47, .46), .4)
    MT["bag"] = flat("bag", (.40, .33, .20), .25)


# --------------------------------------------------------------------------- the game meshes

def _sides(r):
    """How many sides a round shape of radius r keeps in the game."""
    for limit, n in ((.008, 5), (.014, 6), (.024, 7), (.036, 9), (.055, 11)):
        if r < limit:
            return n
    return 15


def _simplify(pts, tol):
    """Douglas-Peucker: the indices of a polyline's points that must stay."""
    pts = np.array(pts, float)

    def run(a, b):
        if b <= a + 1:
            return []
        d = pts[b] - pts[a]
        L = np.linalg.norm(d)
        q = pts[a + 1:b] - pts[a]
        far = np.linalg.norm(q - np.outer(q @ d / (L * L), d), axis=1) if L > 1e-9 else np.linalg.norm(q, axis=1)
        k = int(far.argmax())
        return [] if far[k] < tol else run(a, a + 1 + k) + [a + 1 + k] + run(a + 1 + k, b)
    return [0] + run(0, len(pts) - 1) + [len(pts) - 1]


def _take(part, me):
    """A Blender mesh as the part's game mesh, in triangles."""
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.verts.index_update()
    part.lo = (np.array([v.co[:] for v in bm.verts]), [tuple(v.index for v in f.verts) for f in bm.faces])
    bm.free()


def _decimated(part, me, tris):
    """The part's game mesh: its dense plate collapsed to a number of triangles."""
    o = bpy.data.objects.new("lo", me)
    bpy.context.scene.collection.objects.link(o)
    now = sum(len(p.vertices) - 2 for p in me.polygons)
    if tris < now:
        d = o.modifiers.new("d", "DECIMATE")
        d.ratio = tris / now
    done = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    _take(part, done)
    bpy.data.objects.remove(o)
    bpy.data.meshes.remove(done)


def put(bm, m, X=None, bevel=.0015, ang=32, seg=2, lo=None):
    """The dense object of a shape. `lo`: a bmesh to take as its game mesh, a number of triangles to collapse the dense one
    to, or None: no game mesh."""
    if X is not None:
        bm.transform(X)
        if isinstance(lo, bmesh.types.BMesh):
            lo.transform(X)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(m)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(m, me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(MT[m])
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    part = Part(o)
    PARTS.append(part)
    if isinstance(lo, bmesh.types.BMesh):
        bmesh.ops.recalc_face_normals(lo, faces=lo.faces)
        tmp = bpy.data.meshes.new("lo")
        lo.to_mesh(tmp)
        lo.free()
        _take(part, tmp)
        bpy.data.meshes.remove(tmp)
    elif lo:
        _decimated(part, me.copy(), lo)
    if bevel:
        b = o.modifiers.new("b", "BEVEL")
        b.width, b.segments, b.limit_method, b.angle_limit = bevel, seg, "ANGLE", math.radians(ang)
    me.set_sharp_from_angle(angle=math.radians(ang))
    return part


def borrow(part, other, reach=None):
    """Gives a part the game mesh of another shape made only for that; the other shape goes."""
    part.lo, part.uv = other.lo, other.uv
    if reach:
        part.reach = reach
    PARTS.remove(other)
    bpy.data.objects.remove(other.hi)


def pipe_skin(part, f, nu, nv, girth, reach):
    """A closed skin f(u, v) (u goes round) as the part's game mesh, its UVs unrolled in metres."""
    rows = [[V(f(i / nu, j / nv)) for i in range(nu)] for j in range(nv + 1)]
    vs = [p for r in rows for p in r]
    mid = [sum(r, V()) / nu for r in rows]
    long = [0.0]
    for a, b in zip(mid, mid[1:]):
        long.append(long[-1] + (b - a).length)
    fs, uv, side = [], [], girth / nu
    for j in range(nv):
        for i in range(nu):
            a, b = j * nu + i, j * nu + (i + 1) % nu
            q = ((i * side, long[j]), ((i + 1) * side, long[j]), ((i + 1) * side, long[j + 1]), (i * side, long[j + 1]))
            fs += [(a, b, b + nu), (a, b + nu, a + nu)]
            uv += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]
    out = (vs[1] - vs[0]).cross(vs[nu] - vs[0]).dot(vs[0] - mid[0]) > 0
    if not out:
        fs, uv = [t[::-1] for t in fs], [t[::-1] for t in uv]
    part.lo, part.uv, part.reach = (np.array([v[:] for v in vs]), fs), uv, reach


# --------------------------------------------------------------------------- places

def at(x, y, z, rx=0, ry=0, rz=0):
    return M.Translation((x, y, z)) @ M.Rotation(rz, 4, "Z") @ M.Rotation(ry, 4, "Y") @ M.Rotation(rx, 4, "X")


def frm(p, q, front=(0, -1, 0)):
    """The frame at p with its z along p->q and its -y towards the front."""
    p, q = V(p), V(q)
    z = (q - p).normalized()
    y = -(V(front) - z * V(front).dot(z)).normalized()
    x = y.cross(z)
    return M(((x.x, y.x, z.x, p.x), (x.y, y.y, z.y, p.y), (x.z, y.z, z.z, p.z), (0, 0, 0, 1)))


AX = M.Rotation(pi / 2, 4, "Y")         # what stands along z lies along x
AY = M.Rotation(pi / 2, 4, "X")         # ... along -y


# --------------------------------------------------------------------------- shapes

def dent(v, a, s=9):
    return v + V((N.noise(v * s), N.noise(v * s + V((7, 1, 3))), N.noise(v * s + V((2, 9, 5))))) * a


def surf(f, nu, nv, th, m, X=None, keep=None, dn=.0, bevel=.0015, lo=True):
    """A plate: f(u, v) -> a point, u and v in 0..1, with a thickness inwards; keep(u, v) cuts it, `dn` dents it.
    `lo`: False — baked onto what it lies on; a number — more or fewer triangles than its size asks for."""
    bm = bmesh.new()
    P = [[V(f(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]
    normals = []
    for i in range(nu + 1):
        row = []
        for j in range(nv + 1):
            du = P[min(i + 1, nu)][j] - P[max(i - 1, 0)][j]
            dv = P[i][min(j + 1, nv)] - P[i][max(j - 1, 0)]
            n = du.cross(dv)
            row.append(n.normalized() if n.length > 1e-9 else V((0, 0, 1)))
        normals.append(row)
    outer, inner = {}, {}
    K = [[keep is None or keep((i + .5) / nu, (j + .5) / nv) for j in range(nv)] for i in range(nu)]
    area = 0.0

    def va(D, i, j, o):
        if (i, j) not in D:
            D[(i, j)] = bm.verts.new(dent(P[i][j], dn) + normals[i][j] * o)
        return D[(i, j)]
    for i in range(nu):
        for j in range(nv):
            if not K[i][j]:
                continue
            q = ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))
            area += (P[i + 1][j] - P[i][j]).cross(P[i][j + 1] - P[i][j]).length
            bm.faces.new([va(outer, *c, 0) for c in q])
            bm.faces.new([va(inner, *c, -th) for c in q[::-1]])
            for (di, dj), (c, d) in {(-1, 0): (3, 0), (1, 0): (1, 2), (0, -1): (0, 1), (0, 1): (2, 3)}.items():
                a, b = i + di, j + dj
                if not (0 <= a < nu and 0 <= b < nv and K[a][b]):
                    bm.faces.new((va(outer, *q[c], 0), va(inner, *q[c], -th), va(inner, *q[d], -th), va(outer, *q[d], 0)))
    tris = None
    if lo:
        tris = max(24, int((area * DENSITY + 14 * math.sqrt(area / .01)) * STATE.detail * lo))
    return put(bm, m, X, bevel, lo=tris)


def prof(T, z):
    if z <= T[0][0]:
        return T[0][1:]
    for p, q in zip(T, T[1:]):
        if z <= q[0]:
            t = (z - p[0]) / (q[0] - p[0])
            t = t * t * (3 - 2 * t) * .5 + t * .5
            return [a + (b - a) * t for a, b in zip(p[1:], q[1:])]
    return T[-1][1:]


def limb(T, a0, a1, z0, z1, n=2.6, off=0):
    """A patch of a limb's skin: T rows (z, half width, half depth, cx, cy); the angle 0 is the front."""
    def f(u, v):
        z = z0 + (z1 - z0) * v
        w, d, cx, cy = prof(T, z)
        t = math.radians(a0 + (a1 - a0) * u)
        s, c, e = sin(t), cos(t), 2 / n
        return (cx + (w + off) * math.copysign(abs(s) ** e, s), cy - (d + off) * math.copysign(abs(c) ** e, c), z)
    return f


def _turned(pr, seg):
    bm = bmesh.new()
    rings = []
    for r, z in pr:
        rings.append([bm.verts.new((r * cos(2 * pi * i / seg), r * sin(2 * pi * i / seg), z)) for i in range(seg)] if r > 1e-6 else [bm.verts.new((0, 0, z))])
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            if len(a) == 1 and len(b) == 1:
                continue
            if len(a) == 1:
                bm.faces.new((a[0], b[i], b[j]))
            elif len(b) == 1:
                bm.faces.new((a[i], a[j], b[0]))
            else:
                bm.faces.new((a[i], a[j], b[j], b[i]))
    for r in (rings[0], rings[-1]):
        if len(r) > 1:
            bm.faces.new(r)
    return bm


def lathe(pr, m, X=None, seg=32, bevel=.0012, lo=True):
    """A turned shape: the profile (r, z) about the local z."""
    big, tall = max(r for r, _ in pr), max(z for _, z in pr) - min(z for _, z in pr)
    low = None
    if lo and (big > .0085 or (tall > .03 and big > .003)):
        ids = _simplify([(r, z) for r, z in pr], max(.0014, big * .07))
        low = _turned([(pr[i][0] * (1.03 if pr[i][0] else 1), pr[i][1]) for i in ids], _sides(big) if lo is True else lo)
    return put(_turned(pr, seg), m, X, bevel, lo=low)


def _cube(sz):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=sz, verts=bm.verts)
    return bm


def box(sz, m, X=None, bevel=.004, seg=2, lo=True):
    a = sorted(sz)
    low = None
    if lo and a[1] > .0085 and a[2] > .016:
        low = _cube(sz)
        if a[0] > .045:
            bmesh.ops.bevel(low, geom=low.edges[:], offset=min(bevel, a[0] * .3), segments=1, profile=.5, affect="EDGES")
    return put(_cube(sz), m, X, min(bevel, a[0] * .4), seg=seg, lo=low)


def _tube(part, paths, r, n, tol):
    """Tubes along polylines as the part's game mesh, their UVs unrolled in metres."""
    vs, fs, uv = [], [], []
    for P in paths:
        P = np.array(P, float)
        P = P[_simplify(P, tol)]
        length = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))])
        u = None
        first = len(vs)
        for i, c in enumerate(P):
            d = V(P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
            u = d.orthogonal().normalized() if u is None else (u - d * u.dot(d)).normalized()
            w = d.cross(u)
            vs += [V(c) + (u * cos(2 * pi * k / n) + w * sin(2 * pi * k / n)) * r * 1.1 for k in range(n)]
        side = 2 * pi * r / n
        for i in range(len(P) - 1):
            for k in range(n):
                a, b = first + i * n + k, first + i * n + (k + 1) % n
                l0, l1 = length[i], length[i + 1]
                fs += [(a, b, b + n), (a, b + n, a + n)]
                uv += [((k * side, l0), ((k + 1) * side, l0), ((k + 1) * side, l1)), ((k * side, l0), ((k + 1) * side, l1), (k * side, l1))]
        end = len(vs) - n
        for ring, flip in ((first, True), (end, False)):
            for k in range(1, n - 1):
                t = (ring, ring + k, ring + k + 1)
                fs.append(t[::-1] if flip else t)
                q = [(side * (.3 + .4 * (j == 1)), length[-1] * (0 if flip else 1) + side * .4 * (j == 2)) for j in range(3)]
                uv.append(tuple(q[::-1] if flip else q))
    part.lo, part.uv = (np.array([v[:] for v in vs]), fs), uv


def wire(paths, m, r, res=6, cyc=False, lo=True, tol=.004):
    """Cables, wires and hooks: many paths as one shape."""
    cu = bpy.data.curves.new(m, "CURVE")
    cu.dimensions, cu.resolution_u, cu.use_fill_caps = "3D", res, True
    for p in paths:
        sp = cu.splines.new("NURBS")
        sp.points.add(len(p) - 1)
        sp.use_endpoint_u, sp.order_u, sp.use_cyclic_u = True, min(4, len(p)), cyc
        for q, c in zip(sp.points, p):
            q.co = (*c, 1)
    o = bpy.data.objects.new(m, cu)
    bpy.context.scene.collection.objects.link(o)
    cu.materials.append(MT[m])
    part = Part(o)
    PARTS.append(part)
    if lo and r > .0021:
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        lines, run, last = [], [], None
        ends = {e.vertices[0]: e.vertices[1] for e in me.edges}
        for i, v in enumerate(me.vertices):
            run.append(v.co.copy())
            if ends.get(i) != i + 1:
                lines.append(run)
                run = []
        bpy.data.meshes.remove(me)
        _tube(part, [l for l in lines if len(l) > 1], r, 3 if r < .0045 else 4 if r < .006 else 5, tol)
        part.reach = max(.0015, r * .6)
    cu.bevel_depth, cu.bevel_resolution = r, 2
    return part


def pipe(p, q, r, m, seg=20, bevel=.001, lo=True):
    p, q = V(p), V(q)
    front = (0, -1, .01) if abs((q - p).normalized().y) < .98 else (0, 0, 1)
    return lathe([(0, 0), (r, 0), (r, (q - p).length), (0, (q - p).length)], m, frm(p, q, front), seg, bevel, lo)


def bolts(pts, m, X, r=.005, h=.004):
    bm = bmesh.new()
    for p, rot in pts:
        one = bmesh.new()
        bmesh.ops.create_cone(one, cap_ends=True, segments=6, radius1=r, radius2=r * .92, depth=h)
        one.transform(M.Translation(p) @ rot)
        me = bpy.data.meshes.new("t")
        one.to_mesh(me)
        one.free()
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    return put(bm, m, X, .0006)


def motor(X, r, w, m="frame"):
    """A flat joint drive, its axis along the local z, centred."""
    h = w / 2
    lathe([(0, -h), (r * .93, -h), (r, -h * .8), (r, -h * .25), (r * .95, -h * .2), (r * .95, h * .2), (r, h * .25), (r, h * .8), (r * .93, h),
           (r * .74, h), (r * .70, h - .006), (r * .36, h - .006), (r * .33, h + .002), (0, h + .002)], m, X, 40)
    for s in (1, -1):
        bolts([(V((r * .83 * cos(a), r * .83 * sin(a), s * (h + .001))), M()) for a in [2 * pi * i / 8 for i in range(8)]], "steel", X, .0045)


def piston(p, q, r=.011):
    p, q = V(p), V(q)
    mid = p.lerp(q, .58)
    pipe(p, mid, r, "frame")
    pipe(mid, q, r * .52, "steel")
    lathe([(r * 1.02, 0), (r * 1.28, .002), (r * 1.28, .014), (r * 1.02, .016)], "steel", frm(p, mid) @ M.Translation((0, 0, (mid - p).length - .018)), 20, lo=False)
    for e in (p, q):
        lathe([(0, -.011), (r * 1.05, -.011), (r * 1.05, .011), (0, .011)], "steel", M.Translation(e) @ AX, 16, lo=False)


def hose(pts, r, m="rubber", step=.0065):
    """A corrugated hose along a spline."""
    P = [V(p) for p in pts]
    n = len(P) - 1
    C = []
    for i in range(n):
        a, b, c, d = P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, n)]
        C += [spline(a, b, c, d, k / 14) for k in range(14)]
    C.append(P[-1])
    rings, acc = [C[0]], 0
    for a, b in zip(C, C[1:]):
        L = (b - a).length
        while acc + L >= step:
            a = a.lerp(b, (step - acc) / L)
            rings.append(a.copy())
            L = (b - a).length
            acc = 0
        acc += L
    bm = bmesh.new()
    before, u, s = None, None, 12
    for i, c in enumerate(rings):
        d = (rings[min(i + 1, len(rings) - 1)] - rings[max(i - 1, 0)]).normalized()
        u = d.orthogonal().normalized() if u is None else (u - d * u.dot(d)).normalized()
        w = d.cross(u)
        rr = r * (1 if i % 2 else .82)
        ring = [bm.verts.new(c + (u * cos(2 * pi * k / s) + w * sin(2 * pi * k / s)) * rr) for k in range(s)]
        if before:
            for k in range(s):
                bm.faces.new((before[k], before[(k + 1) % s], ring[(k + 1) % s], ring[k]))
        before = ring
    part = put(bm, m, None, 0, ang=80)
    _tube(part, [C], r * .92, 6, .003)
    part.reach = .003
    return part


def spline(a, b, c, d, t):
    return .5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)


def wrap(X, T, z0, z1, turns, wd=.035, m="gauze", off=.004, seed=0):
    """A bandage wound round a limb, layer over layer, uneven; in the game a sleeve with the windings baked on it."""
    rr = random.Random(seed)
    jit = [rr.uniform(-.006, .006) for _ in range(int(turns) + 2)]

    def f(u, v):
        a, k = u * turns * 2 * pi, u * turns
        z = z0 + (z1 - z0) * u + wd * (v - .5) + jit[int(k)] * (1 - k % 1) + jit[int(k) + 1] * (k % 1)
        w, d, cx, cy = prof(T, z)
        o = off + .0035 * (k % 2 / 2) + .002 * sin(a * 3 + v * 5) + .0025 * (1 - abs(2 * v - 1))
        return (cx + (w + o) * sin(a), cy - (d + o) * cos(a), z)
    part = surf(f, int(turns * 26), 4, .0018, m, X, dn=.002, bevel=0, lo=False)
    sleeve(part, X, T, z0 - wd * .45, z1 + wd * .45, off + .004)


def sleeve(part, X, T, z0, z1, off, n=10):
    """A ring of a limb's skin, open inside, as the part's game mesh: what a winding is baked on."""
    bm = bmesh.new()
    rings = []
    for z, o in ((z0, 0), (z0 + .004, off), ((z0 + z1) / 2, off), (z1 - .004, off), (z1, 0)):
        w, d, cx, cy = prof(T, z)
        rings.append([bm.verts.new((cx + (w + o) * sin(2 * pi * k / n) * 1.03, cy - (d + o) * cos(2 * pi * k / n) * 1.03, z)) for k in range(n)])
    for a, b in zip(rings, rings[1:]):
        for k in range(n):
            bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bm.transform(X)
    me = bpy.data.meshes.new("lo")
    bm.to_mesh(me)
    bm.free()
    _take(part, me)
    bpy.data.meshes.remove(me)
    part.reach = .009


def coil(X, r, z0, z1, turns, wd, m, th=.0015, reach=.007):
    """A strip wound round a pole; in the game a sleeve."""
    part = surf(lambda u, v: (r * sin(u * turns * 2 * pi), -r * cos(u * turns * 2 * pi), z0 + (z1 - z0) * u + wd * (v - .5)), int(turns * 22), 2, th, m, X, None, .0012, 0, lo=False)
    sleeve(part, X, [(z0 - wd, r - .002, r - .002, 0, 0), (z1 + wd, r - .002, r - .002, 0, 0)], z0 - wd * .5, z1 + wd * .5, .003, 7)
    part.reach = reach


def strap(X, T, z, wd, m="leather", off=.006, tilt=0):
    def f(u, v):
        p = limb(T, 0, 360, z - wd / 2, z + wd / 2, 2.2, off)(u, v)
        return (p[0], p[1], p[2] + tilt * p[0])
    borrow(surf(f, 40, 2, .003, m, X, bevel=.0008, lo=False), surf(f, 16, 1, .003, m, X, bevel=0, lo=99))


def hand(X, curl, bones, m="frame", side=1, thumb=.6):
    """A palm at the origin, fingers along +z closing towards -y. `bones`: the hand's bone and the fingers' (they curl)."""
    bind(bones[0], 1.2, 1.2)
    box((.078, .03, .082), m, X @ at(0, .0, .04), .008)
    surf(limb([(0, .043, .02, 0, .004), (.05, .046, .021, 0, .004), (.085, .04, .017, 0, .004)], 70, 290, .004, .08, 3), 14, 8, .003, "shell", X, dn=.001)
    for i in range(4):
        x = (-.03 + .02 * i) * side
        Y = X @ at(x, 0, .082, rz=(i - 1.5) * -.03 * side)
        bind(bones[1], 1, 1.2)
        for k, l in enumerate([(.04, .036, .03), (.044, .038, .031), (.042, .036, .03), (.034, .03, .026)][i]):
            Y = Y @ M.Rotation(curl * (.75, 1.15, .8)[k] + .05 * R.random(), 4, "X")
            lathe([(0, -.0085), (.0085, -.0085), (.0085, .0085), (0, .0085)], "steel", Y @ AX, 14, .0008, lo=False)
            box((.0145, .016 - .0015 * k, l - .004), m if k < 2 else "rubber", Y @ at(0, 0, l / 2), .004)
            if k < 2:
                box((.012, .004, l * .6), "shell", Y @ at(0, .0085, l * .5), .0015, lo=False)
            Y = Y @ M.Translation((0, 0, l))
    Y = X @ at(.042 * side, -.006, .02, ry=.75 * side, rx=.35)
    bind(bones[0], 1, 1.2)
    for k, l in enumerate((.04, .036)):
        Y = Y @ M.Rotation(thumb, 4, "X")
        lathe([(0, -.01), (.0095, -.01), (.0095, .01), (0, .01)], "steel", Y @ AX, 14, .0008, lo=False)
        box((.017, .017, l), m if k < 1 else "rubber", Y @ at(0, 0, l / 2), .005)
        Y = Y @ M.Translation((0, 0, l))


def keycap(m, X, long=1.0, r1=.0148, r2=.0108, h=.0095, wide=1.0):
    """A key of a keyboard standing along the local z."""
    def one():
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=4, radius1=r1, radius2=r2, depth=h)
        bm.transform(M.Rotation(pi / 4, 4, "Z"))
        bm.transform(M.Diagonal((wide, long, 1, 1)))
        return bm
    low = one()
    low.normal_update()
    bmesh.ops.delete(low, geom=[f for f in low.faces if f.normal.z < -.9], context="FACES_ONLY")
    put(one(), m, X, .0014, lo=low).reach = .0022          # (less than the gap to the next key)
