"""Hair cards: hair and beards as many narrow strips of the strand texture (Art/Textures/Humans/hair_strands.png), the
way games draw hair strand by strand without a hundred thousand hairs of geometry.

A card is rooted on the outer surface of a hairstyle's volume (face.hair / face.beard: the sculpted mass), grows along the
style's combing direction — from the crown's whorl, down under its own weight, back to a bun — lying on the volume at a
depth of its own (cards over cards: layers), and stops where the hairline is near (the skin closer than `stop`). Across
the card the strip is a few millimetres wide, narrowing towards the tip; along it the texture runs from the root (v = 0)
to the tip (v = 1), one of its four columns a card (neighbouring cards differ). The sculpted mass stays under the cards,
darker: between strands no skin shows.
"""
import math

import bpy
import numpy as np


def _grad(f, p, eps=2e-4):
    v = f(p)
    g = np.stack([(f(p + np.eye(3)[i] * eps) - v) / eps for i in range(3)], -1)
    return g / np.maximum(np.linalg.norm(g, axis=-1, keepdims=True), 1e-9), v


def smooth_normal(f, p, eps=0.0025):
    """A field's slope by central differences `eps` either side: the hairdo's broad surface, not the locks' grooves."""
    g = np.stack([f(p + np.eye(3)[i] * eps) - f(p - np.eye(3)[i] * eps) for i in range(3)], -1)
    return g / np.maximum(np.linalg.norm(g, axis=-1, keepdims=True), 1e-9)


def roots_on(obj, keep, count, rng):
    """`count` points spread evenly over the faces of a mesh where `keep(points, normals)` holds: (points, normals)."""
    me = obj.data
    me.calc_loop_triangles()
    tris = np.empty(len(me.loop_triangles) * 3, np.int64)
    me.loop_triangles.foreach_get("vertices", tris)
    tris = tris.reshape(-1, 3)
    co = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    a, b, c = co[tris[:, 0]], co[tris[:, 1]], co[tris[:, 2]]
    cross = np.cross(b - a, c - a)
    area = 0.5 * np.linalg.norm(cross, axis=1)
    nrm = cross / np.maximum(2 * area[:, None], 1e-12)
    centre = (a + b + c) / 3
    ok = keep(centre, nrm) & (area > 0)
    if not ok.any():
        return np.zeros((0, 3)), np.zeros((0, 3)), 0.0
    w = area * ok
    pick = rng.choice(len(tris), size=count, p=w / w.sum())
    r1, r2 = rng.random(count), rng.random(count)
    flip = r1 + r2 > 1
    r1, r2 = np.where(flip, 1 - r1, r1), np.where(flip, 1 - r2, r2)
    pts = a[pick] + (b[pick] - a[pick]) * r1[:, None] + (c[pick] - a[pick]) * r2[:, None]
    return pts, nrm[pick], float(w.sum())


def even(points, count, area, rng):
    """About `count` of the candidate `points` (several times more of them, random) kept no nearer each other than an
    even spacing over `area`: random roots bunch up and leave bare holes between the bunches (the scalp showed)."""
    r = 0.85 * np.sqrt(area / max(count, 1))
    cell = {}
    kept = []
    for i in rng.permutation(len(points)):
        p = points[i]
        k = tuple(np.floor(p / r).astype(int))
        near = False
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    for j in cell.get((k[0] + dx, k[1] + dy, k[2] + dz), ()):
                        if np.sum((points[j] - p) ** 2) < r * r:
                            near = True
                            break
                    if near:
                        break
                if near:
                    break
            if near:
                break
        if not near:
            cell.setdefault(k, []).append(i)
            kept.append(i)
    return points[np.array(kept, int)]


def grow(volume, skin, roots, flow, length, segments, width, depth, rng, stop=0.0022, jitter=0.35, cut=None, layer=None):
    # depth: how far into the volume the deepest layer lies (a card's layer is from 0.6 of it over the surface to all of
    # it under; the sculpted mass under the cards is deeper still)
    """Grows a card from every root: lists of spine points (segments + 1 of them at most; a card that reaches the hairline
    early is shorter) and the surface's normals along them. volume(p) — the hair's field (negative inside); skin(p) — the
    head's; flow(p) — the combing direction (any length; it is laid onto the surface); cut(p) > 0 — a card may not go
    there (inside a beret)."""
    n = len(roots)
    lengths = length * rng.uniform(0.65, 1.2, n)
    seg = lengths / segments
    d = depth * rng.uniform(-0.6, 1.0, n) if layer is None else layer          # (a card's own depth into the volume)
    p = roots.copy()
    for _ in range(4):                                                    # the root onto its own layer
        g, v = _grad(volume, p)
        p = p - g * (v + d)[:, None]
    turn = rng.uniform(-jitter, jitter, n)                                # each card's own slant off the combing
    # how far off its layer a card may go before it ends: each its own (one for all ended every card of a fringe on the
    # volume's edge at once — a straight row of blunt ends, a line where the hairdo stops)
    loose = rng.uniform(0.002, 0.005, n)          # (under 2 mm the deep cards ended half way: the field is rough there)
    spine = [p.copy()]
    normals = [_grad(volume, p)[0]]
    alive = np.ones(n, bool)
    count = np.ones(n, int)
    for _k in range(segments):
        g, _ = _grad(volume, p)
        t = flow(p)
        t = t / np.maximum(np.linalg.norm(t, axis=-1, keepdims=True), 1e-9)
        t = t - g * np.sum(t * g, -1, keepdims=True)
        # (on the crown "down" is straight into the head: nothing left of it along the surface, the cards there died and a
        # bare star showed — they lean backwards instead, as hair falls from a crown)
        weak = np.linalg.norm(t, axis=-1, keepdims=True) < 0.35
        back = np.array((0.0, 1.0, 0.0)) - g * g[..., 1:2]
        t = np.where(weak, t + back * 0.6, t)
        t /= np.maximum(np.linalg.norm(t, axis=-1, keepdims=True), 1e-9)
        b = np.cross(g, t)
        t = t * np.cos(turn)[:, None] + b * np.sin(turn)[:, None]
        q = p + t * seg[:, None]
        for _ in range(5):                                                # back onto the layer
            gq, v = _grad(volume, q)
            q = q - gq * (v + d)[:, None]
        # (off its layer by more than 4 mm: lost — deep in a volume its field is rougher, and 2 mm cut the inner cards short)
        ok = alive & (skin(q) > stop) & (np.abs(volume(q) + d) < loose)
        if cut is not None:
            ok &= cut(q) > 0.0
        alive = ok
        p = np.where(alive[:, None], q, p)
        count += alive
        spine.append(p.copy())
        normals.append(_grad(volume, p)[0])
    spine = np.stack(spine, 1)                                            # (n, segments + 1, 3)
    normals = np.stack(normals, 1)
    widths = width * rng.uniform(0.75, 1.25, n)
    return spine, normals, count, widths


def clump(spine, count, roots_of, rng, per=7, reach=0.011, pull=0.75, power=1.3, guides=None):
    """Gathers cards into locks, as a groom's clump does: a few of them are the locks' guides (or `guides`, an index
    array), every other card takes the nearest guide whose root is within `reach` and draws towards it along its
    length — the root where it grew, the tip `pull` of the way to the guide's point as far along it (`power`: how
    late the drawing in starts). Cards growing each their own way at their own slant read as a hedgehog of needles,
    every one catching its own highlight; drawn into locks they are a mass of hair with a lock's grain.
    roots_of: the cards' roots (where clumps are measured). Returns the new spines."""
    n, m, _ = spine.shape
    if n < 2:
        return spine
    if guides is None:
        guides = rng.choice(n, size=max(1, n // per), replace=False)
    from mathutils.kdtree import KDTree
    tree = KDTree(len(guides))
    for gi, i in enumerate(guides):
        tree.insert(roots_of[i], gi)
    tree.balance()
    out = spine.copy()
    is_guide = np.zeros(n, bool)
    is_guide[guides] = True
    for i in range(n):
        if is_guide[i] or count[i] < 2:
            continue
        _co, gi, d = tree.find(roots_of[i])
        if gi is None or d > reach:
            continue
        g = guides[gi]
        ci, cg = int(count[i]), int(count[g])
        if cg < 2:
            continue
        s = np.arange(ci) / (ci - 1)                                    # the card's points as shares of its length
        at = s * (cg - 1)                                               # … at the same share along its guide
        k0 = np.minimum(np.floor(at).astype(int), cg - 2)
        f = (at - k0)[:, None]
        target = spine[g, k0] * (1 - f) + spine[g, k0 + 1] * f
        # (kept off the guide by its root's offset, shrinking: a lock with a body that narrows to its tip, not one line)
        target = target + (spine[i, 0] - spine[g, 0]) * (1 - s[:, None]) * 0.35
        w = (pull * (1.0 - 0.4 * d / reach)) * s ** power
        out[i, :ci] = spine[i, :ci] + (target - spine[i, :ci]) * w[:, None]
    return out


def cover(spine, count, normals, reach=0.005, over=0.0004, full=20.0, floor=0.30):
    """How much light reaches every point of the cards (n, m: 1 … `floor`): by how many points of other cards lie over
    it — within `reach` across and more than `over` farther out along the head's normal (`full` of them: in the
    hair's full shade). The hair is shaded by its own depth, the top lit, whatever its layer was meant to be."""
    from mathutils.kdtree import KDTree
    n, m, _ = spine.shape
    on = np.arange(m)[None, :] < count[:, None]
    pts, nrm = spine[on], normals[on]
    own = np.repeat(np.arange(n), m).reshape(n, m)[on]
    tree = KDTree(len(pts))
    for i, p in enumerate(pts):
        tree.insert(p, i)
    tree.balance()
    above = np.zeros(len(pts))
    for i, p in enumerate(pts):
        near = [j for _co, j, _d in tree.find_range(p, reach) if own[j] != own[i]]
        if near:
            d = pts[near] - p
            above[i] = np.count_nonzero(d @ nrm[i] > over)
    light = np.ones((n, m))
    light[on] = floor + (1.0 - floor) * np.exp(-above / (0.5 * full))
    for k in range(1, m):                                                  # (past a card's end: its tip's)
        light[:, k] = np.where(on[:, k], light[:, k], light[:, k - 1])
    return light


def settle(spine, count, widths, skin, volume, iters=24, gap=0.00055, floor=0.00035, weight=0.00012, keep=0.12, rise=0.0004):
    """Lays the grown cards down as hair lies, a strand simulation on their spines (position-based, deterministic):
    every card's root pinned where it grew,
    the segments keep their lengths, a little weight pulls them down, the grown shape (`keep`) holds the style, the skin
    pushes them out (`floor` over it) and the volume keeps them in (`rise` past its surface at most); and cards lying
    over one another are pushed apart along the head's normal to a card's thickness (`gap`) — each rests on the one
    under it: the hair's volume is made of the cards themselves, no empty space between layers, nothing floating.
    Returns the settled spines and the normals along them (out of the head)."""
    from mathutils.kdtree import KDTree
    n, m, _ = spine.shape
    on = np.arange(m)[None, :] < count[:, None]                          # (n, m): the card's live points
    x = spine.copy()
    # (the root stays where it grew, in its layer: put down on the skin under it, a fringe's cards grew out of the
    # forehead and the fringe was gone)
    for k in range(1, m):                                                 # (points past a card's end follow its tip)
        x[:, k] = np.where(on[:, k, None], x[:, k], x[:, k - 1])
    rest = np.linalg.norm(np.diff(x, axis=1), axis=-1)                    # (n, m - 1)
    style = x.copy()
    limit = np.maximum(volume(x), rise)                                   # (n, m): how far out of the volume each point may be (capped at 2.5 mm, the fringe swung back again: its tips are past the volume by more)
    root = x[:, 0].copy()
    owner = np.repeat(np.arange(n), m).reshape(n, m)
    reach = float(np.median(widths)) * 0.5                                # (cards nearer than half a card across overlap)
    for it in range(iters):
        x += (style - x) * keep
        x[..., 2] -= weight
        for _ in range(3):                                                # the segments keep their lengths, root first
            for k in range(m - 1):
                d = x[:, k + 1] - x[:, k]
                L = np.maximum(np.linalg.norm(d, axis=-1, keepdims=True), 1e-9)
                x[:, k + 1] = x[:, k] + d / L * rest[:, k, None]
            x[:, 0] = root
        if it % 2 == 0:                                                   # cards over cards: stacked a thickness apart
            pts = x[on]
            own = owner[on]
            nrm, _ = _grad(skin, pts)
            tree = KDTree(len(pts))
            for i, p in enumerate(pts):
                tree.insert(p, i)
            tree.balance()
            ii, jj = [], []
            for i, p in enumerate(pts):
                for _co, j, _d in tree.find_range(p, reach):
                    if j > i and own[j] != own[i]:
                        ii.append(i)
                        jj.append(j)
            if ii:
                ii, jj = np.array(ii), np.array(jj)
                nn = nrm[ii] + nrm[jj]
                nn /= np.maximum(np.linalg.norm(nn, axis=-1, keepdims=True), 1e-9)
                s = np.sum((pts[ii] - pts[jj]) * nn, -1)                   # how far i is over j
                push = np.maximum(gap - np.abs(s), 0.0) * 0.5
                up = np.where(s >= 0, 1.0, -1.0)[:, None] * nn * push[:, None]
                move = np.zeros_like(pts)
                hits = np.zeros(len(pts))
                np.add.at(move, ii, up)
                np.add.at(move, jj, -up)
                np.add.at(hits, ii, 1.0)
                np.add.at(hits, jj, 1.0)
                pts = pts + move / np.maximum(hits, 1.0)[:, None] ** 0.5
                x[on] = pts
        g, v = _grad(skin, x)                                             # out of the skin
        x = x - g * np.minimum(v - floor, 0.0)[..., None]
        # in the hairdo's shape: pressed down towards the head, not back along the volume's own gradient (at a fringe's
        # edge that lifted the tips up into the volume — the fringe gone, a straight line where it had ended)
        # (and no higher than where it grew: the tips a ragged fringe lets past the volume, pressed back to it every
        # step, swung the fringe back over the head)
        _, v = _grad(volume, x)
        gs, _ = _grad(skin, x)
        x = x - gs * np.maximum(v - limit, 0.0)[..., None]
        x[:, 0] = root
    for k in range(1, m):
        x[:, k] = np.where(on[:, k, None], x[:, k], x[:, k - 1])
    normals, _ = _grad(skin, x)
    return x, normals


COLUMNS = 16         # the strand texture's columns that human_hairdo.py was drawn with (the game's own is human_pilot/strands.py)
KINDS = {"dense": (0, 1), "clump": (2, 3, 4), "loose": (5, 6), "fine": (7,), "fuzz": (8, 9, 10, 15), "stub": (11, 12), "brow": (13, 14)}


def mesh(name, spine, normals, count, widths, rng, lift=0.0003, tip_lift=0.003, taper=0.55, min_points=3, flyaways=0.07, v_from=0.0,
         cols=None, tips=None, outer=None, round=1.0, root=0.6, root_over=0.15, shade=None, cover=None):
    """The cards' strips as one mesh object: two vertices across every spine point, a quad (two triangles) between
    neighbours, UVs on one column of the strand texture (root v = 0, tip v = 1). A card's tip stands off the head by
    `tip_lift` (some, the flyaways, by three times that): the hair's outline breaks up instead of a smooth helmet.
    `v_from` > 0 starts the card up the texture, past its dense root (short cards of a beard: wisps, not scales).
    `cols`: each card's column of the texture (KINDS), `tips`: each card's own tip lift (else `tip_lift`).
    A second UV layer "Card" is for the hair shader (Stealth/Hair): x — across the card, −1 … 1 (it rounds the flat strip's
    normal into a lock's), y — how much light reaches it (`outer`: 0 a card deep at the scalp … 1 one on top; darker
    towards its root too): without it every card was lit alike and the hair had no depth. `round` < 1: flatter cards
    (short hair lying on the head — a buzz cut, a beard: rounded, every card was a little tube, a scale).
    `taper`, `root`, `root_over`, `round`: one for all or each card its own (the roots' layer: near rectangles that
    cover; the locks: pointed). `shade(points) → normals`: the normals the cards are lit by — the hairdo's own smooth
    outer surface instead of every strip's (each card caught its own highlight, a hedgehog: no shared volume)."""
    n_cards = len(spine)
    taper, root, root_over, round = (np.broadcast_to(np.asarray(a, float), (n_cards,)) for a in (taper, root, root_over, round))
    verts, faces, uvs, card, lit = [], [], [], [], []
    for i in range(len(spine)):
        m = int(count[i])
        if m < min_points:
            continue
        pts, nrm = spine[i, :m], normals[i, :m]
        along = np.gradient(pts, axis=0)
        along /= np.maximum(np.linalg.norm(along, axis=1, keepdims=True), 1e-9)
        side = np.cross(nrm, along)
        side /= np.maximum(np.linalg.norm(side, axis=1, keepdims=True), 1e-9)
        col = int(cols[i]) if cols is not None else int(rng.integers(0, COLUMNS))
        lift_i = tips[i] if tips is not None else tip_lift
        off = lift_i * (2.4 if rng.random() < flyaways else rng.uniform(0.4, 1.2))
        u0, u1 = col / COLUMNS + 0.004, (col + 1) / COLUMNS - 0.004
        base = len(verts)
        light = 0.35 + 0.65 * (float(outer[i]) if outer is not None else 1.0)
        for k in range(m):
            s = k / (m - 1)
            # (narrower at the root too: a strip's square root end showed where a lock lay over the forehead)
            # (`root`: its width at the root, a share; `root_over`: over what share of its length it widens to full —
            # a lock pointed at its root: wide there, a hairline combed back was a row of bricks)
            half = 0.5 * widths[i] * (1.0 - taper[i] * s) * (root[i] + (1.0 - root[i]) * min(1.0, s / root_over[i]))
            c = pts[k] + nrm[k] * (lift + off * s ** 1.6)
            verts += [tuple(c - side[k] * half), tuple(c + side[k] * half)]
            uvs += [(u0, v_from + (1 - v_from) * s), (u1, v_from + (1 - v_from) * s)]
            if cover is not None:
                # (lit by what really lies over this point, not by its layer: the deep layers' roots, seen at a hairline or
                # at a beret's band with nothing over them, were drawn near black — a ragged fringe of dark strokes)
                y = float(cover[i, k]) * (0.85 + 0.15 * min(1.0, s / 0.4))
            else:
                y = light * (0.6 + 0.4 * min(1.0, s / 0.5))
            card += [(-round[i], y), (round[i], y)]
            lit += [c, c]
        for k in range(m - 1):
            a = base + 2 * k
            faces += [(a, a + 2, a + 3), (a, a + 3, a + 1)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    uv = me.uv_layers.new(name="UVMap")
    loop_uv = np.empty(len(me.loops) * 2)
    vi = np.empty(len(me.loops), np.int64)
    me.loops.foreach_get("vertex_index", vi)
    loop_uv = np.asarray(uvs, float)[vi].ravel()
    uv.data.foreach_set("uv", loop_uv)
    second = me.uv_layers.new(name="Card")
    second.data.foreach_set("uv", np.asarray(card, float)[vi].ravel())
    me.uv_layers.active_index = 0
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    if shade is not None and len(lit):
        nv = shade(np.asarray(lit, float))
        nv /= np.maximum(np.linalg.norm(nv, axis=-1, keepdims=True), 1e-9)
        me.normals_split_custom_set_from_vertices([tuple(v) for v in nv])
    obj = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(obj)
    return obj


def flow_of(style, H):
    """The combing direction of a style (points of the body → directions): `H` takes body points to the head's frame."""
    whorl = np.array((0.02, 0.045, 0.118))
    knot = np.array((0.0, 0.100, 0.010))

    def down(q, share):
        return np.array((0.0, 0.0, -1.0)) * share

    def swirl(q, d, reach=0.035):
        # round the whorl, not straight out of it: hair turns about a whorl (cards fanning straight out of a point left a
        # bare star of scalp at its centre)
        r = np.linalg.norm((q - whorl)[..., :2], axis=-1, keepdims=True)
        return d + 1.1 * np.exp(-(r / reach) ** 2) * np.stack([-d[..., 1], d[..., 0], np.zeros_like(d[..., 0])], -1)

    def f(p):
        q = H(p)
        if style in ("messy", "crop"):
            d = q - whorl
            d[..., 2] *= 0.5
            d = d / np.maximum(np.linalg.norm(d, axis=-1, keepdims=True), 1e-9)
            weight = np.clip((0.07 - q[..., 2]) / 0.09, 0, 1)[..., None]
            return swirl(q, d) + weight * down(q, 1.2)
        if style == "bob":
            # away from a parting line just off the middle, from the forehead back to the crown, then down (out of a
            # parting point the cards fanned out like a whorl's: a bare star on the top)
            on = np.stack([np.full(q.shape[:-1], -0.012), np.clip(q[..., 1], -0.08, 0.035), np.full(q.shape[:-1], 0.135)], -1)
            d = q - on
            return d / np.maximum(np.linalg.norm(d, axis=-1, keepdims=True), 1e-9) + down(q, 1.6)
        if style == "bun":
            return knot - q                                               # pulled back to the knot at the nape
        if style in ("beard", "stubble"):
            # down and a little forward, and on the cheeks a little back along the jaw — not all one way (cards combed
            # alike lay side by side as vertical strips)
            side = np.sign(q[..., 0]) * np.clip((q[..., 1] + 0.06) / 0.05, 0, 1) * 0.25
            return np.stack([side * 0.6, np.full(q.shape[:-1], -0.35) + side, np.full(q.shape[:-1], -1.0)], -1)
        if style == "buzz":
            d = q - whorl
            return swirl(q, d / np.maximum(np.linalg.norm(d, axis=-1, keepdims=True), 1e-9))
        raise ValueError(style)
    return f
