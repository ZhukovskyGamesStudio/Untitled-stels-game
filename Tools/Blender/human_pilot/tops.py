"""Tops cut by their numbers (patterns.py) and hung on the wearer: a trunk's tube off the shoulders with sleeves or without; what is
sewn to the neckline afterwards — a hood, a collar, a knitted band; leaves laid on the front (lapels, flaps)."""
import bpy
import numpy as np

import field
import sew
from humanlib import sdf
from maths import step
from patterns import ARM1, ARM2, E, S, W, armhole_edge, mirrored, neckline


def along(q):
    """How far down the arm a point (x > 0) is, metres from the shoulder; and its distance from the arm's bones."""
    d1, t1 = sdf.seg_dist(q, S, E)
    d2, t2 = sdf.seg_dist(q, E, W + (W - E) * 0.3)
    fore = d2 < d1
    return np.where(fore, ARM1 + t2 * ARM2 * 1.3, t1 * ARM1), np.minimum(d1, d2)


def shape(P):
    """The cloth's surface round the wearer, as cut."""
    soft = field.spanned().blurred(0.014)
    u = (W - E) / ARM2
    r = P.ARM
    a = E + u * (P.end() - P.CUFF - 0.030 - ARM1)                        # (where the sleeve ends and the cuff begins)
    b = E + u * (P.end() - ARM1 + 0.078)

    def f(p):
        q = mirrored(p)
        z = q[..., 2]
        w, front, back = (np.interp(z, P.Z, k) for k in (P.WIDE, P.FRONT, P.BACK))
        c, h = (front + back) / 2, (back - front) / 2
        n = 2.5
        k = (np.abs(q[..., 0] / w) ** n + np.abs((q[..., 1] - c) / h) ** n) ** (1 / n)
        tube = (k - 1) * np.minimum(w, h) * 0.9
        tube = sdf.smax(tube, z - 1.43, 0.05)
        over = np.maximum(soft(q) - P.OVER, 1.22 - z)                     # the shoulders and the chest: on the body
        over = np.maximum(over, z - 1.60)
        over = np.maximum(over, q[..., 0] - 0.27)
        top = sdf.smin(tube, over, 0.03)
        arm = sdf.smin(sdf.cone(q, S + (0.0, 0.0, -0.012), E, r[0], r[1]), sdf.cone(q, E, a, r[1], r[2]), 0.02)
        arm = sdf.smin(arm, sdf.cone(q, a, b, r[3], r[4], flat=None), 0.012)
        return sdf.smin(top, arm, 0.035)
    return f


def holes(P):
    """What is cut open (< 0 is cut away): the hem, the sleeves' ends or the armholes, the neck, the front's opening."""
    def hem(p):
        return p[..., 2] - P.HEM

    def cuff(p):
        q = mirrored(p)
        u = (W - E) / ARM2
        return np.where(q[..., 0] > 0.33, P.end() - ARM1 - (q - E) @ u, 1.0)

    def neck(p):
        return neckline(P, p)

    def opening(p):
        """The front undone from the neck down: it falls open in a V."""
        q = mirrored(p)
        deep = P.NECK[1] - P.NECK[2] * 0.155 + 0.01 - P.OPENS
        half = 0.0035 + (P.SPREAD if hasattr(P, "SPREAD") else 0.36) * np.clip(p[..., 2] - P.OPENS, 0, deep) ** 1.15
        return np.where((q[..., 1] < 0) & (p[..., 2] > P.OPENS), q[..., 0] - half, 0.5)
    out = [hem, cuff if P.SLEEVES else armhole_edge, neck]
    return out + ([opening] if P.OPENS else [])


def pattern(P, cut, sleeve, length, wide, loose, uneven, cuff, drawn):
    """The cloth as it is sewn: the sleeves longer and wider than the arm, the body longer than the trunk, the ribs narrower."""
    p = cut.copy()
    side = np.sign(p[:, 0]) + (p[:, 0] == 0)
    q = mirrored(p)
    s, _ = along(q)
    # (the flank under the armpit is never the sleeve: low down it lies beside the wrist, and would be sewn in as a cuff)
    arm = step(q[:, 0], 0.17, 0.25) * np.maximum(step(q[:, 2], 1.16, 1.24), step(q[:, 0], 0.25, 0.28)) * P.SLEEVES
    u1, u2 = (E - S) / ARM1, (W - E) / ARM2
    end = P.end()
    rib = step(s, end - P.CUFF - 0.006, end - P.CUFF + 0.004)
    # along the arm: longer, but not the cuff
    more = (sleeve - 1) * np.minimum(s, end - P.CUFF)
    t = step(s, ARM1 - 0.05, ARM1 + 0.05)
    way = u1 * (1 - t)[:, None] + u2 * t[:, None]
    # across it: wider; the cuff narrower
    axis = np.where((s < ARM1)[:, None], S + u1 * s[:, None], E + u2 * (s - ARM1)[:, None])
    off = q - axis
    cuffed = off / np.maximum(np.linalg.norm(off, axis=1, keepdims=True), 1e-6) * cuff - off
    q = q + arm[:, None] * (way * more[:, None] + off * ((loose - 1) * (1 - rib))[:, None] + cuffed * rib[:, None])
    # the body: longer above the band, the band drawn in
    z = cut[:, 2]
    trunk = 1 - arm
    band = (1 - step(z, P.HEM + P.BAND - 0.004, P.HEM + P.BAND + 0.006)) * (P.BAND > 0)
    low = np.clip(1.36 - z, 0, 1.36 - P.HEM - P.BAND)
    q[:, 2] -= trunk * (length - 1) * low
    q[:, 0] *= 1 + trunk * ((wide - 1) * (1 - band) - drawn * band)
    q[:, 1] = q[:, 1] + trunk * (q[:, 1] + 0.01) * ((wide - 1) * (1 - band) - drawn * band)
    q[:, 0] *= side
    return q + sew.wander(cut, uneven, 0.30, 7) + sew.wander(cut, 0.6 * uneven, 0.10, 8) * (arm * (1 - rib))[:, None], np.maximum(rib * arm, band * trunk)


def make(P, name, body, cell=None, seconds=2.0, over=None, log=print):
    """`over`: points of what is worn under it (trousers, a shirt)."""
    cell = cell or P.CELL
    f = shape(P)
    o = sew.cloth(name, f, (0.0, -0.32, P.HEM - 0.07), (0.66, 0.28, 1.62), cell, holes(P))
    sew.even_edge(o, f, lambda c: c[2] > 1.38 and abs(c[0]) < 0.14)
    if not P.SLEEVES:
        sew.even_edge(o, f, lambda c: c[2] > 1.20 and abs(c[0]) > 0.14)
    cut = sew.points(o)
    rest, rib = pattern(P, cut, **P.SEWN)
    held = (neckline(P, cut) < 0.010) & (cut[:, 2] > 1.38)
    if P.TUCKED:                                                         # (its hem is held where the trousers will hold it)
        held |= cut[:, 2] < P.HEM + 0.022
    if P.GRIPS:
        held |= P(cut).cuff > 0.4 * P.CUFF
    how = P.CLOTH
    # (a front that is sewn up behind its placket or zip is stiff there)
    front = 0.0 if not P.OPENS else (np.abs(cut[:, 0]) < 0.018) * (cut[:, 1] < 0)
    sew.drape(o, body, rest, seconds, held=held, weight=how["weight"], bend=how["bend"], stiffer=1 + how["ribbed"] * rib + 6 * front, thick=min(0.005, cell * 0.8), against=over, log=log)
    return o


# --------------------------------------------------------------------------- what is sewn to the neckline

HOOD_TALL, HOOD_FRONT = 0.335, -0.085         # a hood worn: how high over the neckline, how far forward its face edge is


def ring_of(P, top, n=150):
    """The neckline as a loop from the front's middle round the nape and back: points on the hung cloth, evenly spaced."""
    x = sew.points(top)
    a = np.linspace(-np.pi, np.pi, n, endpoint=False)                  # 0: the nape
    c = np.array((0.0, 0.036))
    cut = sew.points(top, "cut")
    near = np.abs(neckline(P, cut)) < 0.006
    p = x[near & (cut[:, 2] > 1.38)]
    at = np.arctan2(p[:, 0], p[:, 1] - c[1])
    out = np.zeros((n, 3))
    for i, t in enumerate(a):
        d = np.abs((at - t + np.pi) % (2 * np.pi) - np.pi)
        w = np.exp(-(d / 0.09) ** 2)
        out[i] = (p * w[:, None]).sum(0) / w.sum()
    for _ in range(12):
        out = 0.5 * out + 0.25 * (np.roll(out, 1, 0) + np.roll(out, -1, 0))
    return out


def hood(P, top, body, cell=0.007, seconds=2.0, bend=1e-5, broad=1.35, back=135, log=print):
    """The hood thrown back: sewn as it is worn (two sides joined over the crown), swung back over the nape and let go."""
    ring = ring_of(P, top, 240)
    a = np.linspace(-np.pi, np.pi, 240, endpoint=False)                  # 0: the nape
    nu, nv = int(0.56 / cell) // 2 * 2 + 1, int(0.36 / cell)
    u = np.linspace(-1, 1, nu)                                           # −1 … 1: from one side of the face round the back to the other
    h = np.linspace(0, 1, nv)
    foot = np.stack([np.interp(u * np.pi * 0.985, a, ring[:, k]) for k in range(3)], 1)
    foot[:, 0] = np.where(np.abs(u) > 0.985, np.sign(u) * 0.004, foot[:, 0])
    s = np.abs(u)
    nape = foot[np.argmin(s)]
    y = nape[1] + 0.045 + (HOOD_FRONT - nape[1] - 0.045) * s ** 1.15
    wide = 0.098 * broad * np.sin(np.clip(s / 0.62, 0, 1) * np.pi / 2) ** 0.8 * (1 - 0.10 * s)
    tall = 0.215 + (HOOD_TALL - 0.215) * step(s, 0.0, 0.40)
    worn = np.zeros((nu, nv, 3))
    for k, v in enumerate(h):
        t = step(v, 0.0, 0.30)
        x = np.sign(u) * wide * np.sqrt(np.clip(1 - v ** 5, 0, 1))
        z = foot[:, 2] * (1 - v) + (nape[2] + 0 * u) * v + tall * v
        worn[:, k] = np.stack([foot[:, 0] * (1 - t) + x * t, foot[:, 1] * (1 - t) + y * t, z], 1)
    # swung back over the nape: the higher the further
    hinge = nape + (0, -0.010, 0.010)
    ang = np.radians(back) * step(h, 0.02, 0.45)[None, :] * np.ones((nu, 1))
    d = worn - hinge
    c_, s_ = np.cos(-ang), np.sin(-ang)
    laid = np.stack([worn[..., 0] * (1 + 0.15 * step(h, 0.2, 0.6))[None], hinge[1] + d[..., 1] * c_ - d[..., 2] * s_, hinge[2] + d[..., 1] * s_ + d[..., 2] * c_], -1)
    index = np.arange(nu * nv).reshape(nu, nv)
    index[:, -1] = np.minimum(index[:, -1], index[::-1, -1])            # (the crown's seam: the two sides are one there)
    keep_ = np.unique(index)
    new = np.full(nu * nv, -1)
    new[keep_] = np.arange(len(keep_))
    index = new[index]
    faces = []
    for i in range(nu - 1):
        for k in range(nv - 1):
            f = [int(index[i, k]), int(index[i + 1, k]), int(index[i + 1, k + 1]), int(index[i, k + 1])]
            f = [q for n_, q in enumerate(f) if q != f[n_ - 1]]
            if len(set(f)) == len(f) >= 3:
                faces.append(f)
    me = bpy.data.meshes.new("hood")
    me.from_pydata(laid.reshape(-1, 3)[keep_].tolist(), [], faces)
    o = bpy.data.objects.new("hood", me)
    bpy.context.scene.collection.objects.link(o)
    uv = np.stack([np.repeat(u, nv), np.tile(h, nu), np.zeros(nu * nv)], 1)[keep_]
    sew.keep(o, "cut", uv)
    rest = worn.reshape(-1, 3)[keep_]
    rest = rest + sew.wander(rest, 0.005, 0.2, 3)
    # (no head: a hood lies behind it)
    P = body.points()
    bare = field.Volume(np.where(P[..., 2] > 1.585, 0.1, body.a), body.lo, body.step)
    rim = step(np.abs(uv[:, 0]), 0.90, 0.93)
    sew.drape(o, bare, rest, seconds, held=uv[:, 1] < 0.5 / nv, weight=0.55, bend=bend, stiffer=1 + 2 * rim, thick=min(0.005, cell * 0.8), gap=0.006, grow=0.5,
              against=sew.points(top), log=log)
    return o


def sheet(name, at, cut, wrap=False):
    """A cloth out of a grid of places (nu, nv, 3) with its "cut" coordinates."""
    nu, nv = at.shape[:2]
    index = np.arange(nu * nv).reshape(nu, nv)
    faces = [(int(index[i, k]), int(index[(i + 1) % nu, k]), int(index[(i + 1) % nu, k + 1]), int(index[i, k + 1])) for i in range(nu if wrap else nu - 1) for k in range(nv - 1)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(at.reshape(-1, 3).tolist(), [], faces)
    me.polygons.foreach_set("use_smooth", [True] * len(faces))
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    sew.keep(o, "cut", cut.reshape(-1, 3))
    return o


def collar(P, top, body, cell=0.004, stand=(0.030, 0.024), fall=(0.046, 0.066), spread=0.020, ends=0.86, lean=0.10, seconds=1.2, bend=2e-5, weight=0.3, over=None, log=print):
    """A collar folded over: a stand up the neck and a leaf falling over it, longer to its points. `stand`, `fall`: at the nape and at
    the front; `spread`: how far its points lie apart from the opening; `ends`: how far round towards the front it goes (1: they meet);
    `over`: what else it lies on.
    "cut": (metres round the neck, metres along it from the neckline over the fold to the leaf's edge, 1 on the leaf)."""
    ring = ring_of(P, top, 240)
    a = np.linspace(-np.pi, np.pi, 240, endpoint=False)
    around = np.linalg.norm(np.roll(ring, -1, 0) - ring, axis=1).sum() * ends
    nu = int(around / cell) // 2 * 2 + 1
    u = np.linspace(-1, 1, nu)
    foot = np.stack([np.interp(u * np.pi * ends, a, ring[:, k]) for k in range(3)], 1)
    s = np.abs(u)
    out_ = foot - (0.0, 0.030, 0.0)
    out_[:, 2] = 0
    out_ /= np.linalg.norm(out_, axis=1, keepdims=True)
    tall, long_ = stand[0] + (stand[1] - stand[0]) * s ** 1.5, fall[0] + (fall[1] - fall[0]) * s ** 2.2
    ns, nf = max(int(stand[0] / cell), 3), int(fall[1] / cell)
    t = np.concatenate([np.linspace(0, 1, ns, endpoint=False), 1 + np.linspace(0, 1, nf)])
    up = np.array((0.0, -0.22, 0.975))                                   # (the neck leans forward)
    at, rest, cut = (np.zeros((nu, len(t), 3)) for _ in range(3))
    along_ = np.gradient(foot, axis=0)
    along_ /= np.linalg.norm(along_, axis=1, keepdims=True)
    for k, v in enumerate(t):
        x = foot + up * (tall * min(v, 1))[:, None] - out_ * (lean * tall * min(v, 1))[:, None]
        y = x
        if v > 1:
            q = v - 1
            slant = along_ * np.sign(u)[:, None] * (-spread * step(s, 0.72, 1.0) * q)[:, None]                 # (its front edge runs aside)
            deep = long_ * q
            y = x + out_ * (0.52 * deep + 0.0040 * step(q, 0, 0.15))[:, None] - up * (0.85 * deep)[:, None] + slant      # (cut flatter, it stands off like a wing)
        at[:, k] = y
        cut[:, k] = np.stack([u * around / 2, np.where(v > 1, tall + long_ * (v - 1), tall * v), np.full(nu, float(v > 1))], 1)
    o = sheet("collar", at, cut)
    c = sew.points(o, "cut")
    fold = np.abs(np.tile(t, nu) - 1) < 0.6 / nf
    # (no neck above its root: the body's shoulders and the shirt are what it falls on)
    sew.drape(o, body, at.reshape(-1, 3), seconds, held=np.tile(t, nu) <= 1.0 + 1e-6, weight=weight, bend=bend, stiffer=np.where(fold, 0.05, 1.0) + 0 * c[:, 0], thick=0.0032,
              gap=0.006, grow=0.2, against=np.concatenate([sew.points(q) for q in (top, over) if q]), log=log)
    sew.smooth(o, 3)
    return o


def neckband(P, top, tall=0.022, lean=0.35, ends=1.0, cell=0.004, folded=True):
    """A knitted band standing on the neckline (a crew neck), or, `ends` under 1, a stand collar open in front."""
    ring = ring_of(P, top, 240)
    a = np.linspace(-np.pi, np.pi, 240, endpoint=False)
    around = np.linalg.norm(np.roll(ring, -1, 0) - ring, axis=1).sum() * ends
    nu = int(around / cell) // 2 * 2 + (ends < 1)
    u = np.linspace(-1, 1, nu, endpoint=ends < 1)
    foot = np.stack([np.interp(u * np.pi * ends, a, ring[:, k], period=2 * np.pi) for k in range(3)], 1)
    out_ = foot - (0.0, 0.030, 0.0)
    out_[:, 2] = 0
    out_ /= np.linalg.norm(out_, axis=1, keepdims=True)
    up = np.array((0.0, -0.22, 0.975))
    nv = max(int(tall / cell), 4) + 1
    at, cut = np.zeros((nu, nv, 3)), np.zeros((nu, nv, 3))
    for k, v in enumerate(np.linspace(0, 1, nv)):
        apart = 0.022 * step(np.abs(u), 0.80, 1.0) * v if ends < 1 else 0.0            # (its corners fall apart)
        at[:, k] = foot + up * (tall * v - 0.004 * (1 - v)) - out_ * (lean * tall * v ** 1.5 - 0.003 * np.sin(v * np.pi)) + out_ * np.reshape(apart, (-1, 1))
        cut[:, k] = np.stack([u * around / 2, np.full(nu, tall * v), np.zeros(nu)], 1)
    return sheet("band", at, cut, wrap=ends >= 1)


def leaf(name, outline, onto, lift=0.004, cell=0.004, curl=0.0):
    """A leaf of cloth lying on the front: `outline` a polygon in (x, z) as worn, cast onto the hung cloths `onto`, `lift` over them.
    "cut": (x, z, how far inside its edge)."""
    import patterns
    from mathutils.bvhtree import BVHTree
    trees = [BVHTree.FromPolygons(sew.points(o).tolist(), [list(p.vertices) for p in o.data.polygons]) for o in onto]
    outline = np.asarray(outline, float)
    lo, hi = outline.min(0) - cell, outline.max(0) + cell
    nx, nz = (np.ceil((hi - lo) / cell).astype(int) + 1)
    x, z = np.meshgrid(lo[0] + cell * np.arange(nx), lo[1] + cell * np.arange(nz), indexing="ij")
    y = np.full(x.shape, np.nan)
    for i in np.ndindex(*x.shape):
        hits = [h[1] for h in (t.ray_cast((float(x[i]), -0.6, float(z[i])), (0, 1, 0))[0] for t in trees) if h]
        if hits:
            y[i] = min(hits)
    y[y > np.nanmin(y, 0, keepdims=True) + 0.05] = np.nan                # (past the cloth's edge a ray meets the inside of his back: the leaf had a wall running in to there)
    there = np.argwhere(~np.isnan(y))
    for i in np.argwhere(np.isnan(y)):
        y[tuple(i)] = y[tuple(there[((there - i) ** 2).sum(1).argmin()])]
    for _ in range(6):                                                   # (a stiff leaf spans the hollows under it)
        e = np.pad(y, 1, mode="edge")
        y = np.minimum(y, (e[2:, 1:-1] + e[:-2, 1:-1] + e[1:-1, 2:] + e[1:-1, :-2]) / 4)
    d = patterns.polygon(x, z, outline)
    at = np.stack([x, y - lift - curl * step(-d, 0.02, 0.0), z], -1)
    o = sheet(name, at, np.stack([x, z, -d], -1))
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(o.data)
    sew.cut_open(bm, lambda p: -patterns.polygon(p[:, 0], p[:, 2], outline))
    bm.to_mesh(o.data)
    bm.free()
    if np.array([p.normal[1] for p in o.data.polygons]).mean() > 0:
        o.data.flip_normals()
    return o


def lapels(P, top):
    """A coat's two lapels: its front turned back along the opening it was undone to, widest at the breast, a notch under the collar.
    "cut": (x, z, how far inside its edge)."""
    x, cut = sew.points(top), sew.points(top, "cut")
    q, opening, made = np.abs(cut[:, 0]), holes(P)[-1](cut), []
    line = (np.abs(opening) < 0.004) & (cut[:, 2] > P.OPENS) & (cut[:, 2] < 1.47) & (cut[:, 1] < 0.0)
    for s in (1, -1):
        p = x[line & (cut[:, 0] * s > 0)][:, (0, 2)]
        z = np.linspace(p[:, 1].min() - 0.004, p[:, 1].max(), 26)        # (the edge as it hangs, from where it is buttoned up to the neck)
        edge = np.array([(p[:, 0] * w).sum() / w.sum() for w in (np.exp(-((p[:, 1] - k) / 0.007) ** 2) + 1e-12 for k in z)])
        for _ in range(4):
            edge[1:-1] = 0.5 * edge[1:-1] + 0.25 * (edge[2:] + edge[:-2])
        t = (z - z[0]) / (z[-1] - z[0])
        wide = np.interp(t, (0, 0.10, 0.35, 0.62, 0.74), (0.003, 0.020, 0.052, 0.080, 0.088))
        low = t <= 0.74
        inner = np.stack([edge - s * 0.003, z], 1)
        outer = np.stack([edge + s * wide, z + 0.10 * wide], 1)[low]
        notch = np.array([(edge[low][-1] + s * 0.048, outer[-1, 1] + 0.004), (edge[-1] + s * 0.020, z[-1])])
        made.append(leaf(f"lapel{s}", np.concatenate([inner, notch[::-1], outer[::-1]]), [top], 0.0045, 0.004))
    import seams
    return seams.join(made, "lapels")
