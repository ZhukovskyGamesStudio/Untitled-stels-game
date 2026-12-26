"""The hung clothes (dress.py's .blend) and the shoes made game meshes with islands and weights, and what their maps are painted from.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/tailor.py -- <trial folder> <item> …
Reads <trial>/cloth/<garment>.blend; writes <trial>/<item>.npz (for paint.py) and <trial>/items/<item>.blend (the game's meshes, weighed)."""
import json
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import game  # noqa: E402
import patterns  # noqa: E402
import posed  # noqa: E402
import seams  # noqa: E402
import sew  # noqa: E402
import shoes  # noqa: E402
import vents  # noqa: E402
from humanlib import figure, sdf, shape  # noqa: E402
from maths import step  # noqa: E402
from seams import around_of, clear, cord, drawn_up, faces, join, middles, piece, slim, slope, taken_in, tee  # noqa: E402

UNDER = "jeans"                         # what every top hangs over
COAT = 0.80                             # a hem lower than this is a coat's
FULLEST = "cargo"                       # what a coat's skirts hang over: their thigh pockets, a cable in one
# a mesh's pieces: the garment, what is sewn to its neckline, cords, the T-shirt at the neck, a shirt under a vest and its collar, what hangs on it
BODY, NECK, CORDS, TEE, SHIRT, COLLAR, LANYARD, BADGE = range(8)
BELT, BUCKLE, CABLE = 1, 2, 3
TRIS = dict(hoodie=6100, shirt=5200, vest=3300, jumper=6000, parka=7000, tracksuit=5900, trench=7600,
            jeans=5800, slacks=5400, cargo=6200, wide=5800, joggers=5600, flares=5800, sneakers=2200, red_sneakers=2200, boots=2600, flats=1900)
NECKS = dict(hood=2180, collar=560, band=420, lapels=1300)              # what is sewn to a neckline
SIZE = 2048


# --------------------------------------------------------------------------- tops

def gather(o, c, legs):
    """A ribbed hem on hips and arms that hang: its rib pulled up and snug, the slack bagging over it, its flanks clear of the cuffs."""
    x = sew.points(o)
    cut = np.abs(sew.points(o, "cut"))
    trunk = 1 - step(cut[:, 0] - 0.205, -0.05, 0.0) * np.maximum(step(cut[:, 2], 1.16, 1.28), step(cut[:, 0], 0.245, 0.265))
    x[:, 2] += 0.040 * trunk * (1 - step(x[:, 2], 0.95, 1.16))
    side = np.abs(x[:, 0])
    x[:, 0] -= np.sign(x[:, 0]) * 0.78 * np.maximum(side - 0.190, 0) * trunk * (1 - step(x[:, 2], 1.12, 1.30))
    out_ = x[:, :2] - (0.0, 0.004)
    out_ /= np.maximum(np.linalg.norm(out_, axis=1), 1e-6)[:, None]
    bag = np.exp(-((-c.band - 0.032) / 0.026) ** 2) * trunk * step(np.abs(out_[:, 1]), 0.35, 0.9)
    x[:, :2] += out_ * (0.012 * bag - 0.016 * step(c.band, -0.004, 0.010) * trunk)[:, None]
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()
    sew.smooth(o, 60, where=step(c.band, -0.010, 0.012) * trunk * ~c.sleeve)     # (a rib lies flat: what crumpled in the fall is ironed)
    clear(o, legs, (c.band > -0.06) & ~c.sleeve, 0.0100)                # (the thighs move under it)


def over_belt(o, c, legs, gap=0.0075):
    """What hangs over trousers hangs over their belt too: buckle and loops stood out of its cloth, thinned to a face a hand wide. The
    round of them carried out of it, the cloth above and below leaning to it."""
    ring = [b for b, _ in belt(legs)]
    x = np.concatenate([sew.points(b) for b in ring])
    for b in ring:
        bpy.data.objects.remove(b)
    lo, hi, n = x[:, 2].min(), x[:, 2].max(), 120
    way = lambda p: (np.arctan2(p[:, 0], -(p[:, 1] + 0.01)) / (2 * np.pi) % 1) * n
    out = np.zeros(n)
    np.maximum.at(out, way(x).astype(int) % n, np.hypot(x[:, 0], x[:, 1] + 0.01))
    for _ in range(3):                                                   # (a face spans three fingers of it)
        out = np.maximum(out, 0.5 * (np.roll(out, 1) + np.roll(out, -1)))
    wide = np.max([np.roll(out, k) for k in range(-3, 4)], 0)
    for _ in range(6):
        wide = 0.5 * wide + 0.25 * (np.roll(wide, 1) + np.roll(wide, -1))
    x = sew.points(o)
    r = np.hypot(x[:, 0], x[:, 1] + 0.01)
    need = np.interp(way(x), np.arange(n + 1) + 0.5, np.append(wide, wide[0]), period=n) + gap - 0.30 * np.maximum(np.maximum(lo - x[:, 2], x[:, 2] - hi) - 0.010, 0)
    push = np.maximum(need - r, 0) * ~c.sleeve * (np.abs(x[:, 2] - (lo + hi) / 2) < 0.12)
    print(f"BELT {o.name}: {(push > 1e-4).sum()} points carried over it, the farthest {push.max() * 1000:.1f} mm")
    x[:, :2] += (x[:, :2] + (0, 0.01)) * (push / np.maximum(r, 1e-6))[:, None]
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()


def over_pockets(o, c, fig, gap=0.012, cell=0.007):
    """A coat's skirts hang over the fullest trousers of the wardrobe: their pockets and the cable came through it. Out by their outline round
    him, leaning to it a hand's breadth about."""
    legs = bpy.data.objects[FULLEST]
    P = patterns.BOTTOMS[FULLEST]
    k = worn(legs, P, fig)
    seams.raised(legs, k.high())
    coil = cable(legs, k)
    x = np.concatenate([sew.points(p) for p in (legs, coil[1])])
    for p in (legs, *coil):
        bpy.data.objects.remove(p)
    x = x[(x[:, 2] > 0.40) & (x[:, 2] < 0.86)]
    n, rows, low = 180, 90, 0.38                                         # (a cell is `cell` each way, two hands from his middle)
    way = lambda p: (np.arctan2(p[:, 0], -p[:, 1]) / (2 * np.pi) % 1) * n
    out = np.zeros((n, rows))
    np.maximum.at(out, (way(x).astype(int) % n, ((x[:, 2] - low) / cell).astype(int)), np.hypot(x[:, 0], x[:, 1]) + gap)
    near = lambda a: (np.roll(a, 1, 0), np.roll(a, -1, 0), np.pad(a, ((0, 0), (1, 0)))[:, :-1], np.pad(a, ((0, 0), (0, 1)))[:, 1:])
    for _ in range(24):
        out = np.maximum(out, np.max(near(out), 0) - 0.30 * cell)
    for _ in range(6):
        out = np.maximum(out, 0.5 * out + 0.125 * sum(near(out)))
    x = sew.points(o)
    r = np.hypot(x[:, 0], x[:, 1])
    a, b = way(x) - 0.5, np.clip((x[:, 2] - low) / cell - 0.5, 0, rows - 1.001)
    i, j = np.floor(a).astype(int), b.astype(int)
    fa, fb = a - i, b - j
    want = sum(out[(i + s) % n, j + t] * (fa if s else 1 - fa) * (fb if t else 1 - fb) for s in (0, 1) for t in (0, 1))
    push = np.maximum(want - r, 0) * ~c.sleeve * (x[:, 2] < 0.96)
    print(f"POCKETS {o.name}: its skirts out by {1000 * push.max():.0f} mm the most", flush=True)
    x[:, :2] *= (1 + push / np.maximum(r, 1e-6))[:, None]
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()


def on_the_waist(o, c, legs, fig, top=0.0035, high=0.050):
    """A tucked shirt's fold sits on the waistband, all of it that is outside the trousers, and the rest is out of sight under them: hung, it fell
    over the belt here and there and their faces cut each other in shards."""
    jeans = game.copy(legs, "worn")
    worn(jeans, patterns.BOTTOMS[UNDER], fig)
    waist, n = sew.points(jeans), 90
    bpy.data.objects.remove(jeans)
    waist = waist[waist[:, 2] > patterns.WAIST - 0.035]
    way = lambda p: (np.arctan2(p[:, 0], -(p[:, 1] + 0.01)) / (2 * np.pi) % 1) * n
    out = np.zeros(n)
    np.maximum.at(out, way(waist).astype(int) % n, np.hypot(waist[:, 0], waist[:, 1] + 0.01))
    for _ in range(3):
        out = np.maximum(out, 0.5 * (np.roll(out, 1) + np.roll(out, -1)))
    x = sew.points(o)
    r = np.hypot(x[:, 0], x[:, 1] + 0.01)
    air = r - np.interp(way(x), np.arange(n + 1) + 0.5, np.append(out, out[0]), period=n)
    top += waist[:, 2].max()
    trunk = ~c.sleeve & (x[:, 2] < top + high)
    outer = step(air, -0.008, -0.004) * trunk
    low = min(x[outer > 0.5, 2].min(), top)
    up = top + (x[:, 2] - low) * high / (top + high - low) - x[:, 2]      # (what hung as low as `low` is on the waist, evenly up to nothing `high` over it)
    x[:, 2] += up * outer
    skin = seams.tree_of(fig)
    for i in np.nonzero(trunk & (x[:, 2] < top - 0.001))[0]:
        way = Vector((x[i, 0], x[i, 1] + 0.01, 0)) / r[i]
        air = skin.ray_cast(Vector(x[i]), -way, 0.1)[3]
        x[i] -= np.array(way) * (0 if air is None else air + 0.018 + 0.6 * (top - x[i, 2]))      # (under it: never seen there, and on some builds trousers lie closer than any gap)
    print(f"WAIST {o.name}: its fold hung {1000 * (top - low):.0f} mm down over it", flush=True)
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()
    sew.smooth(o, 12, where=trunk * step(x[:, 2], top - 0.002, top + 0.001) * (1 - step(x[:, 2], top + 0.02, top + 0.04)))      # (pressed together, it creased)


def bodice(o, P, fig, legs, tris, rule="top"):
    """A top's cloth let down from arms held out, shaped, thinned: (the game's mesh, the dense one)."""
    c = P(sew.points(o, "cut"))
    if P.BAND:
        gather(o, c, legs)
    if P.SLEEVES:
        if P.DRAWN_UP:
            drawn_up(o, c, P.DRAWN_UP)
        slim(o, c, fig, P.SLIM)
    if P.TUCKED:
        taken_in(o, c, fig, P.HEM)
        on_the_waist(o, c, legs, fig)
    elif P.HEM < 0.95:
        over_belt(o, c, legs)
        if P.HEM < COAT:
            over_pockets(o, c, fig)
    slope(o)
    x = sew.points(o)
    side = np.abs(x[:, 0])
    if P.SLEEVES:
        sew.smooth(o, 24, where=step(side, 0.14, 0.17) * (1 - step(side, 0.24, 0.29)) * step(x[:, 2], 1.38, 1.42))                 # (no crest on the shoulder)
        clear(o, fig, np.maximum(step(side, 0.17, 0.20), step(x[:, 2], 1.30, 1.36) * step(side, 0.05, 0.09)) * (x[:, 2] > 1.0), P.GAP, open_=True)
        guide = game.thin(o, "guide", 9000, cloth=True)                 # (weighed as the game's mesh will be: every point of the dense one would take minutes)
        game.apply(guide, "TRIANGULATE")
        x = sew.points(o)
        seams.shouldered(o, seams.borrowed({}, (guide, eased(guide, seams.weights(rule, sew.points(guide)))), x, np.ones(len(x), bool)))
        bpy.data.objects.remove(guide)
    sew.smooth(o, 2)
    seams.raised(o, c.high())
    edges = vents.part(o, P) if P.PARTS else None
    c = P(sew.points(o, "cut"))
    fold = np.clip(np.abs(game.crest(o, 12)) / 0.004, 0, 1)
    want = 0.35 + 0.65 * np.maximum(fold, step(c.cuff, -0.03, 0.0) * c.sleeve)
    lo = game.thin(o, o.name + "_lo", tris, want, cloth=True)
    game.turn_in(lo, P.FACING, steps=2)
    game.turn_in(o, P.FACING)
    for m in (lo, o) if edges else ():
        vents.lap(m, edges)
    return lo, o


def sewn_on(kind, fig, over=None):
    """What is sewn to a neckline — a hood, a collar, a band, lapels lying on the cloth `over` —, let down with the shoulders: (the game's
    mesh, the dense one)."""
    o = bpy.data.objects[kind]
    thick = dict(hood=0.0034, collar=0.0020, band=0.0032, lapels=0.0024)[kind]
    slope(o)
    if kind == "lapels":                                                 # (what they lie on has been eased since they were hung)
        x = sew.points(o)
        clear(o, over, np.ones(len(x)), 0.0065, open_=True)
        x[:, 1] = sew.points(o)[:, 1]                                    # (forward only: pushed off every wrinkle its own way, its cut edge was a saw)
        o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
        o.data.update()
    if kind == "hood":
        sew.smooth(o, 6)
        clear(o, fig, sew.points(o)[:, 2] > 1.40, 0.007, open_=True)
    if kind == "band":
        seams.seam_behind(o)
    lo = game.thin(o, o.name + "_lo", NECKS[kind] // 2 - 40, cloth=kind == "hood")
    if "ring" in o:                                                      # (thinning takes the mean of two points: across the seam that is the throat)
        x, tree = sew.points(o, "cut"), KDTree(len(o.data.vertices))
        for i, q in enumerate(sew.points(o)):
            tree.insert(q, i)
        tree.balance()
        sew.keep(lo, "cut", x[[tree.find(q)[1] for q in sew.points(lo)]])
    game.two_sided(lo, thick)
    game.two_sided(o, thick)
    return lo, o


def drop(lo, away):
    """Faces whose every point is `away` taken off: what is never seen."""
    bm = bmesh.new()
    bm.from_mesh(lo.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(away[v.index] for v in f.verts)], context="FACES")
    bm.to_mesh(lo.data)
    bm.free()
    return lo


def badge(on):
    """A pass on a lanyard: two straps out from under the collar to a clip on the chest, the card on it. [(mesh, piece)]"""
    shirt = seams.tree_of(on)

    def front(x, z):
        """The shirt's front there, or nothing: over the shoulder."""
        at = shirt.ray_cast((float(x), -0.6, float(z)), (0, 1, 0))[0]
        return None if at is None or at[1] > 0.06 else at[1]
    clip = np.array((0.006, 0.0, 1.180))
    paths = []
    for s in (1, -1):
        t = np.linspace(0, 1, 26)
        high = max(z for z in np.arange(1.46, 1.54, 0.002) if front(s * 0.080, z) is not None)                     # (up over the shoulder, under the collar)
        x = s * 0.074 * (1 - t) ** 0.8 + clip[0] + 0.004 * s * t
        z = high + (clip[2] - high) * t
        y = np.array([front(a, b) or 0.03 for a, b in zip(x, z)])
        for _ in range(30):
            y[1:-1] = np.minimum(y[1:-1], 0.5 * (y[2:] + y[:-2]))
        p = np.stack([x, y - 0.0016 - 0.0004 * (s > 0), z], 1)
        out = np.tile((0.25 * s, -1.0, 0.12), (len(p), 1))
        paths.append((p, out / np.linalg.norm(out, axis=1, keepdims=True)))
    band = seams.strap("lanyard", paths, 0.0125, 0.0010)
    y = min(front(clip[0] + a, b) for a in (-0.025, 0, 0.025) for b in (1.07, 1.10, 1.13, 1.16)) - 0.004
    right, up, out = np.array((1.0, 0, 0)), np.array((0.06, 0, 0.998)), np.array((0, -1.0, 0))
    right = np.array((0.998, 0, -0.06))
    card = np.array((clip[0] - 0.002, y, 1.112))
    parts = [seams.frame(card, right, up, out, 0.058, 0.090, 0.0022, r=0.004, back=True), seams.frame(card + up * 0.0560 + out * 0.0005, right, up, out, 0.011, 0.026, 0.0045, r=0.002, n=2)]
    return [(band, LANYARD), (seams.solid("badge", parts), BADGE)]


def girdle(coat, P):
    """A coat's own belt, drawn tight over it: the strap, its end hanging from the buckle, two loops. [((the game's mesh, the dense one), piece)]"""
    c, x = P(sew.points(coat, "cut")), sew.points(coat)
    on = (c.belt < 0) & ~c.sleeve
    mid, half = x[on, 2].mean(), (P.BELT[1] - P.BELT[0]) / 2 - 0.004
    trunk = [tuple(p.vertices) for p in coat.data.polygons if not c.sleeve[p.vertices[0]]]
    tree = BVHTree.FromPolygons([tuple(v) for v in x], trunk)
    made = []
    for n, m in ((44, 26), (132, 90)):
        strap, v = hoop(tree, mid - half, mid + half, n, 0.0036, 0.0010, drawn=True)
        # its end, through the buckle and let hang
        t = np.linspace(0, 1, m)
        side, z = -0.026 - 0.020 * t - 0.010 * np.sin(t * 3), mid + 0.010 - 0.235 * t
        y = np.array([tree.ray_cast((float(a), -0.6, float(b)), (0, 1, 0))[0][1] for a, b in zip(side, z)])
        for _ in range(3 * m):                                           # (it hangs from its fullest place: no hollow holds it)
            y[1:-1] = np.minimum(y[1:-1], 0.5 * (y[2:] + y[:-2]))
        p = np.stack([side, y - 0.0050 - 0.0040 * np.exp(-(t / 0.12) ** 2), z], 1)
        end = seams.strap("end", [(p, np.tile((0.10, -1.0, 0.05), (m, 1)) / np.linalg.norm((0.10, -1.0, 0.05)))], 2 * half - 0.003, 0.0026)
        cut = sew.points(end, "cut") + (0, 0, 1)
        sew.keep(end, "cut", cut)
        sew.keep(strap, "inner", np.zeros(len(strap.data.vertices)))
        made.append(seams.join([strap, end], f"girdle{n}"))
    game.apply(made[1], "SUBSURF", levels=3, render_levels=3, subdivision_type="SIMPLE")                 # (points across it too: its shade has to come from somewhere)
    def on(i):                                                           # (a place in the strap's middle, the way up it)
        a, b = np.array(v[4 * i + 1]), np.array(v[4 * i + 2])
        return (a + b) / 2, (b - a) / np.linalg.norm(b - a)
    n = len(v) // 4 - 1
    (front, up), right = on(n // 2), np.array((1.0, 0, 0))
    out = np.cross(right, up)
    parts = [seams.frame(front + out * 0.0002, right, up, out, 0.058, 2 * half + 0.016, 0.0050, hollow=0.0075, r=0.009), seams.frame(front + right * 0.006 + out * 0.0030, right, up, out, 0.040, 0.0046, 0.0032, r=0.0016, n=2)]
    for a in (-1.45, 1.45):
        q, up = on(int(round((a + np.pi) / (2 * np.pi) * n)))
        side = np.array((np.cos(a), np.sin(a), 0.0))
        d = np.cross(side, up)
        parts.append(seams.frame(q - d * 0.0006, side, up, d, 0.014, 2 * half + 0.024, 0.0030, r=0.002, n=2))
    return [(tuple(made), LANYARD), (fine(seams.solid("buckle", parts)), BADGE)]


def fine(o):
    """A stiff thing's dense twin: the same faces cut small."""
    d = game.copy(o, o.name + "_hi")
    game.apply(d, "SUBSURF", levels=3, render_levels=3, subdivision_type="SIMPLE")
    game.apply(o, "TRIANGULATE")
    return o, d


def top(name, fig):
    P = patterns.TOPS[name]
    legs = bpy.data.objects[UNDER]
    made = []                                                            # (the game's mesh, the dense one, piece, weights' rule, bones)
    upper = seams.CHEST + ["shoulder.L", "shoulder.R"]
    if name == "vest":
        lo, hi = bodice(bpy.data.objects["shirt"], patterns.Rolled, fig, legs, 4200, "shirt")
        c = patterns.Rolled(sew.points(lo, "cut"))
        drop(lo, ~c.sleeve & (c.z < 1.07) & (c.armhole < -0.03))         # (the shirt under the vest)
        made += [(lo, hi, SHIRT, "shirt", seams.SLEEVED), (*sewn_on("collar", fig), COLLAR, "collar", upper)]
    lo, hi = bodice(bpy.data.objects[name], P, fig, legs, TRIS[name])
    made.append((lo, hi, BODY, "vest" if name == "vest" else "top", seams.SLEEVED if P.SLEEVES else upper))
    if name != "vest":
        for kind in ("hood", "collar", "band"):
            if kind in bpy.data.objects:
                made.append((*sewn_on(kind, fig), NECK, "collar", upper))
    if name == "trench":
        made.append((*sewn_on("lapels", fig, hi), COLLAR, "over", []))
        flap = made[-1][1]                                               # (what of the coat lies under them goes: thinned, it came through in shards)
        tree = seams.tree_of(flap)
        found = [tree.find_nearest(Vector(p)) for p in sew.points(lo)]
        fold = sew.points(flap, "cut")[:, 2]
        edge = [fold[list(p.vertices)].mean() for p in flap.data.polygons]
        sew.keep(lo, "hidden", np.array([float(d < 0.012 and edge[f] > 0.018) for _, _, f, d in found]))
        made += [(*pieces, k, "over", []) for pieces, k in girdle(hi, P)]
    if name == "hoodie":
        dense, light = (cord(seams.string_paths(bpy.data.objects["hoodie"], bpy.data.objects["hood"], n), 0.0027, f"strings{n}", s) for n, s in ((60, 12), (17, 6)))
        made.append((light, dense, CORDS, "strings", seams.CHEST))
    if name == "shirt":
        made += [(*fine(o), k, "lanyard", seams.CHEST) for o, k in badge(bpy.data.objects["shirt"])]
    over = made[0][0]
    made.append((tee(fig, over, 36, (-1, 0, 0.0085, 0.0170, 0.0185, 0.034, 0.050, 0.065, 0.080), "tee_lo"), tee(fig, over, 180, np.concatenate([[-1], np.linspace(0, 0.080, 64)]), "tee"), TEE, "collar", upper))
    return finish(name, made, P, fig, [legs])


def laid_on(at, legs):
    """Where a top's hem is weighed: at the trousers under it (their depth and height), as they are. Weighed two fingers farther out
    it gives way to a bent hip a little later than they do, and they come through it. What hangs free is weighed where it is."""
    tree = BVHTree.FromPolygons([tuple(v) for v in sew.points(legs)], [tuple(p.vertices) for p in legs.data.polygons])
    out = at.copy()
    for i in np.nonzero((at[:, 2] < 1.14) & (np.abs(at[:, 0]) < 0.24))[0]:
        q, _, _, d = tree.find_nearest(Vector(at[i]))
        out[i, 1:] += (np.array(q)[1:] - at[i, 1:]) * (1 - step(d, 0.040, 0.085))
    return out


def eased(lo, w, rounds=9):
    """The weights round the armpit spread along the cloth: from trunk to arm within three centimetres, an arm let down crushed it into
    spikes and a raised one drew it out as a web."""
    x, names = sew.points(lo), list(w)
    e = np.array([q.vertices[:] for q in lo.data.edges])
    e = np.concatenate([e, e[:, ::-1]])
    many = np.maximum(np.bincount(e[:, 0], minlength=len(x)), 1)[:, None]
    near = 1 - step(np.linalg.norm(np.stack([np.abs(x[:, 0]) - 0.215, 0.7 * x[:, 1], x[:, 2] - 1.27]), axis=0), 0.080, 0.150)
    m = np.stack([w[n] for n in names], 1)
    e = e[near[e[:, 0]] > 0]
    some = np.nonzero(m[e].any((0, 1)))[0]
    for _ in range(rounds):
        s = np.stack([np.bincount(e[:, 0], m[e[:, 1], k], len(x)) for k in some], 1)
        m[:, some] += (s / many - m[:, some]) * 0.8 * near[:, None]
    return {n: m[:, i] for i, n in enumerate(names)}


def slimmer(fig, much=0.022):
    """The body as what shades the clothes from inside: a shoulder let down and a hip drawn in go into it, where it does not show in the
    game, but was baked into them as a black patch. What is thin (a hand) keeps most of itself."""
    o, tree = game.copy(fig, "within"), seams.tree_of(fig)
    x, n = sew.points(o), game.normals(o)
    thick = np.array([tree.ray_cast(Vector(p - q * 0.002), Vector(-q), 0.2)[3] or 0.2 for p, q in zip(x, n)])
    o.data.vertices.foreach_set("co", (x - n * np.minimum(much, 0.25 * thick)[:, None]).astype(np.float32).ravel())
    o.data.update()
    return o


def shod_hem(w, at):
    """A trouser leg's weights with its hem taken along by the foot it lies on, more by the heel than by the instep: with the shin alone
    a heel and a boot's shaft came out through the back of it at every step."""
    foot = (0.3 + 0.6 * step(at[:, 1], -0.03, 0.05)) * (1 - step(at[:, 2], 0.08, 0.18))
    w = dict(w)
    for s in "LR":
        w[f"foot.{s}"] = w.get(f"foot.{s}", 0) + w[f"shin.{s}"] * foot
        w[f"shin.{s}"] = w[f"shin.{s}"] * (1 - foot)
    return w


def finish(name, made, P, fig, near):
    """The pieces one mesh: their weights, islands, what the paint needs."""
    weights = {}
    for lo, hi, k, rule, bones in made:
        game.apply(lo, "TRIANGULATE")
        if "crest" not in hi.data.attributes:
            sew.keep(hi, "crest", game.crest(hi, 12 if k in (BODY, SHIRT) else 8))
        piece(lo, k)
        piece(hi, k)
        if k == (CORDS if issubclass(P, patterns.Top) else CABLE):
            game.ring(hi, 1, 2 * np.pi)
        if k in (BODY, SHIRT):
            game.apply(hi, "SUBSURF", levels=1, render_levels=1)
        at = sew.points(lo)
        if k == BODY and issubclass(P, patterns.Top):                    # (a coat's skirts stand out as far as the arms' rule reaches)
            skirt = ~P(sew.points(lo, "cut")).sleeve & (at[:, 2] < 1.16)
            at[skirt, 0] = np.clip(at[skirt, 0], -0.205, 0.205)
            if P.PARTS:
                at = vents.own_leg(at, game.number(lo, "flap"), P(sew.points(lo, "cut")))
        if k == BADGE and issubclass(P, patterns.Top):                    # (stiff: whole with its middle)
            part = sew.points(lo, "cut")[:, 2].round() * (rule == "over")           # (a coat's belt: its buckle with the prong, its loops each alone)
            for i in np.unique(np.maximum(part, 1)):
                at[np.maximum(part, 1) == i] = at[np.maximum(part, 1) == i].mean(0)
        if k in (BODY, SHIRT) and issubclass(P, patterns.Top):
            at = laid_on(at, near[0])
        weights[k] = seams.borrowed({}, (made[0][0], weights[made[0][2]]), at, np.ones(len(at), bool)) if rule == "over" else seams.weights(rule, at, bones)
        tree = seams.tree_of(made[0][0])                                 # (what is sewn on takes the sliders of the cloth under it, not its own: they parted by millimetres)
        there = np.array([tree.find_nearest(Vector(p))[0][:] for p in at])
        laid = np.ones(len(at)) if rule == "over" else game.number(lo, "laid") if k == TEE and issubclass(P, patterns.Top) else np.zeros(len(at))
        sew.keep(lo, "under", sew.points(lo) + (there - sew.points(lo)) * laid[:, None])                 # (the T-shirt's end with the garment it is laid against)
        if rule == "vest":                                               # (its shoulders go as the shirt's under them: by a rule of its own the shirt came through)
            under, high = seams.borrowed({}, (made[0][0], weights[SHIRT]), at, np.ones(len(at), bool)), step(at[:, 2], 1.27, 1.37)
            weights[k] = {b: weights[k].get(b, 0) * (1 - high) + under.get(b, 0) * high for b in {**weights[k], **under}}
        if k == BODY and rule == "trousers":
            weights[k] = shod_hem(weights[k], at)
        if k == SHIRT or k == BODY and issubclass(P, patterns.Top) and P.SLEEVES:
            weights[k] = eased(lo, weights[k])
        if k == TEE and issubclass(P, patterns.Top):                     # (that number is a cable on trousers)
            weights[k] = seams.borrowed(weights[k], (made[0][0], weights[made[0][2]]), at, game.number(lo, "laid") > 0.5)
    lo = join([m[0] for m in made], name)
    which = game.number(lo, "piece").round().astype(int)               # (joined in an order of Blender's own)
    w = {}
    for k, part in weights.items():
        for bone, v in part.items():
            w.setdefault(bone, np.zeros(len(which)))[which == k] = v
    game.weigh(lo, w)
    if "hidden" in lo.data.attributes:
        drop(lo, game.number(lo, "hidden") > 0.5)
        which = game.number(lo, "piece").round().astype(int)
    f = faces(lo)
    kind = game.number(lo, "piece")[f].mean(1).round().astype(int)
    inner = (game.number(lo, "inner")[f].mean(1) > 0.5).astype(int)
    rings = {m[2]: tuple(m[1]["ring"]) for m in made if "ring" in m[1]}
    m = game.unrolled(sew.points(lo, "cut")[f], kind, rings).mean(1)
    if BADGE in weights:                                                 # (the card's back: an island of its own)
        n = np.array([q.normal[:] for q in lo.data.polygons])
        inner = np.where((kind == BADGE) & (n[:, 1] > 0.9), 1, inner)
    panel, around, share = kind * 40 + inner, np.zeros(len(f)), np.where(inner == 1, 0.35, 1.0)
    is_top = issubclass(P, patterns.Top)
    for k, cut in ((BODY, P), (SHIRT, patterns.Rolled)):
        if k == SHIRT and not is_top:                                  # (that number is nobody's on trousers)
            continue
        c = cut(m)
        panel = np.where(kind == k, kind * 40 + c.panel() * 2 + inner, panel)
        if is_top:
            around = np.where(kind == k, c.round * c.sleeve, around)
        else:
            share = np.where((kind == k) & (inner == 0) & (c.z > 0.97), 0.6, share)
    for k in (CORDS, LANYARD) if is_top else (CABLE,):
        panel = np.where(kind == k, kind * 40 + m[:, 2].round().astype(int) * 2 + inner, panel)
    if is_top:
        share = np.select([kind == TEE, (kind == NECK) & (inner == 1), kind == BADGE], [np.where(inner == 1, 0.35, 0.8), 0.55, np.where(inner == 1, 0.2, 1.3)], share)
    else:
        around = np.where(kind == BELT, m[:, 0] / 0.16, around)
    for k, (axis, length) in rings.items():                              # (slit at its seam)
        around = np.where(kind == k, m[:, int(axis)] / length * 2 * np.pi, around)
    game.unwrap(lo, panel, SIZE, slit=lambda a, b: np.abs(around[a] - around[b]) > np.pi, weight=share, hard=inner)
    if is_top:
        which = game.number(lo, "piece").round().astype(int)           # (the unwrapping may have taken a broken point out)
        c = P(sew.points(lo, "cut"))                                     # (what a belly carries: morphs.py; behind there is none, and it stood off his back as a bell)
        cloth_ = step(-c.armhole, 0.0, 0.05) * (1 - step(c.z, 1.24, 1.34))
        hang, x, tree = P.HANGS * cloth_ * (which == BODY) * (1 - 0.75 * step(sew.points(lo)[:, 1], -0.03, 0.07)), sew.points(lo), KDTree(int((which == BODY).sum()))
        for i in np.nonzero(which == BODY)[0]:
            tree.insert(x[i], int(i))
        tree.balance()
        under = sew.points(lo, "under")
        goes = np.where(np.isin(which, [m[2] for m in made if m[3] == "over"]), 1.0, game.number(lo, "laid") * (which == TEE))
        for i in np.nonzero(goes)[0]:
            hang[i] = hang[tree.find(under[i])[1]] * goes[i]
        sew.keep(lo, "hang", hang)
        if P is patterns.TOPS["shirt"]:
            stiff(lo, which)
    return lo, [m[1] for m in made], [slimmer(fig), *near]


def stiff(lo, which):
    """The pass on its lanyard under the sliders (morphs.add_shapes): whole with its middle — each point by its own place, a belly bent
    and stretched it —, out as far as it takes to stay as far over the shirt as it hangs (sliders add up: each allowed to eat
    a little of that, four together drew it in); the strap's ends go along with it."""
    x, card = sew.points(lo), which == BADGE
    at, own = x[card].mean(0), shape.offsets(x)
    f = [tuple(p.vertices) for p in lo.data.polygons if (which[list(p.vertices)] == BODY).all()]
    def over(cloth, go):
        """How far over the shirt the card is, both moved."""
        shirt = BVHTree.FromPolygons([tuple(v) for v in x + cloth], f)
        behind = [shirt.ray_cast((q[0], -0.6, q[2]), (0, 1, 0))[0] for q in x[card] + go]
        return min((h[1] - q[1] - go[1] for h, q in zip(behind, x[card]) if h), default=1.0)
    way, rest = {}, over(0 * x, 0 * at)
    for name, off in shape.offsets(np.stack([at, at])).items():
        way[name] = [float(v) for v in off[0] - (0, max(rest - over(own[name], off[0]), 0), 0)]
    lo["way"] = json.dumps(way)
    top_ = x[card][:, 2].max()
    sew.keep(lo, "rides", np.where(card, 1.0, 0.99 * (which == LANYARD) * (1 - step(x[:, 2], top_ + 0.005, top_ + 0.13))))


# --------------------------------------------------------------------------- trousers

def settle(o, c, fig, ankles, knees):
    """Trousers that have been lived in: the crotch sits higher than they hung, cloth stacked in folds over the ankles and
    broken behind the knees."""
    x = sew.points(o)
    z = x[:, 2]
    x[:, 2] += 0.034 * np.exp(-(x[:, 0] / 0.075) ** 2) * step(z, 0.52, 0.80) * (1 - step(z, 0.90, 0.99))
    side = np.abs(x[:, 0])                                               # (slack cloth hangs between the thighs: no arch)
    x[:, 0] -= np.sign(x[:, 0]) * np.minimum(0.020 * step(0.10 - side, 0, 0.07), 0.8 * side) * step(z, 0.50, 0.70) * (1 - step(z, 0.86, 0.93))
    n = game.normals(o)
    turn = c.round + np.where(c.x > 0, 0.7, 0.0)
    run = z / 0.036 + 0.55 * np.sin(turn * 1.0 + 0.6) + 0.30 * np.sin(turn * 2.3 + z * 40)
    ridge = 1 - 2 * np.abs(np.sin(np.pi * run)) ** 0.8
    where = ankles * np.exp(-((z - 0.175) / 0.050) ** 2) + knees * np.exp(-((z - 0.515) / 0.050) ** 2) * step(c.side, -0.02, 0.05)
    x += n * (ridge * where * (0.6 + 0.4 * np.sin(turn * 1.7 + 2 + z * 25)))[:, None]
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()
    clear(o, fig, z > 0.45, 0.003)


def hoop(tree, lo, hi, n, deep, off=0.0012, drawn=False):
    """A strap round the waist over a cloth's `tree`, from the height `lo` to `hi`: (the mesh, its points, four by four round him).
    `drawn`: tight — it leans as the cloth under it does and its edges close down to that (standing straight on the fullest place it left a
    finger's gap, and the wearer looked down behind it to the floor)."""
    v, cut, down = [], [], []
    rows = ((lo, 0.0), (lo + 0.001, deep), (hi - 0.001, deep), (hi, 0.0))
    for a in np.linspace(-np.pi, np.pi, n + 1):
        d = Vector((np.sin(a), -np.cos(a), 0.0))
        at = np.array([(tree.ray_cast(Vector((0, -0.01, z)) + d * 0.5, -d)[0] - Vector((0, -0.01, z))).dot(d) for z in np.linspace(lo, hi, 5)])
        below, above = (max(at[:3].max(), at[2:].max() - 0.010), max(at[2:].max(), at[:3].max() - 0.010)) if drawn else (at.max(), at.max())
        down.append((at[0] - 0.004, at[-1] - 0.004))
        for (z, out), r in zip(rows, (below, below, above, above)):
            v.append(Vector((0, -0.01, z)) + d * (r + off + out))
            cut.append((a * 0.16, (z - lo) / (hi - lo) * 2 - 1, 0.0))
    r = np.array([(p - Vector((0, -0.01, p.z))).length for p in v]).reshape(-1, 4)
    for _ in range(6 * max(n // 56, 1) ** 2):                            # (leather spans the gathers under it)
        r[1:-1] = np.maximum(r[1:-1], (r[2:] + r[:-2]) / 2)
    r[0] = r[-1] = np.maximum(r[0], r[-1])
    if drawn:
        r[:, (0, 3)] = down
    for i in range(n + 1):
        for k in range(4):
            c = Vector((0, -0.01, v[4 * i + k].z))
            v[4 * i + k] = c + (v[4 * i + k] - c).normalized() * r[i, k]
    f = [(4 * i + k, 4 * i + 4 + k, 4 * i + 5 + k, 4 * i + 1 + k) for i in range(n) for k in range(3)]
    me = bpy.data.meshes.new("belt")
    me.from_pydata([tuple(p) for p in v], [], f)
    me.polygons.foreach_set("use_smooth", [True] * len(f))
    b = bpy.data.objects.new("belt", me)
    bpy.context.scene.collection.objects.link(b)
    if me.polygons[(n // 2) * 3 + 1].normal[1] > 0:
        me.flip_normals()
    sew.keep(b, "cut", np.array(cut))
    sew.keep(b, "crest", np.zeros(len(v)))
    return b, v


def belt(o):
    """A leather belt round the waistband with a buckle in front: [(mesh, piece)]."""
    lo, hi, n = 0.9805, 1.0105, 56
    b, v = hoop(seams.tree_of(o), lo, hi, n, 0.0034)
    out = np.array((0.0, -1.0, 0.0))
    at = np.array(v[4 * (n // 2) + 1]) * (1, 1, 0) + (0, 0, (lo + hi) / 2) + out * 0.0002
    right, up = np.array((1.0, 0, 0)), np.array((0, 0, 1.0))
    parts = [seams.frame(at, right, up, out, 0.046, 0.041, 0.0040, hollow=0.0055, r=0.007), seams.frame(at + right * 0.006 + out * 0.0024, right, up, out, 0.030, 0.0042, 0.0028, r=0.0015, n=2)]
    # the trousers' loops over it
    for a in (-2.65, -1.75, -0.62, 0.62, 1.75, 2.65):
        i = int(round((a + np.pi) / (2 * np.pi) * n))
        q = np.array(v[4 * i + 1]) * (1, 1, 0) + (0, 0, (lo + hi) / 2)
        d = np.array((np.sin(a), -np.cos(a), 0.0))
        parts.append(seams.frame(q - d * 0.0006, np.array((np.cos(a), np.sin(a), 0.0)), up, d, 0.0115, 0.049, 0.0026, r=0.002, n=2))
    return [(b, BELT), (seams.solid("buckle", parts), BUCKLE)]


def cable(o, c):
    """A patch cable coiled into his left thigh pocket, its loops out from under the flap (on the belt it came through every top longer
    than a vest). (the game's mesh, the dense one)"""
    tree, x = seams.tree_of(o), sew.points(o)
    mid = x[(c.thigh < -0.070) & (x[:, 0] > 0)].mean(0)
    made = []
    for n, s in ((26, 5), (120, 10)):
        paths = []
        for k in range(3):
            t = np.linspace(0, 2 * np.pi, n)
            y = mid[1] + (0.036 + 0.006 * k) * np.sin(t) + 0.007 * (k - 1)
            z = mid[2] - 0.004 - 0.004 * k + (0.066 + 0.006 * k) * np.cos(t)
            p = []
            for a, b in zip(y, z):
                at = tree.ray_cast(Vector((0.6, a, b)), Vector((-1, 0, 0)))[0]
                p.append(((at.x if at else 0.18) + 0.0050 + 0.0045 * k + 0.0045 * max(np.cos(t[len(p)]), 0) ** 4, a, b))
            p = np.array(p)
            x = p[:, 0].copy()
            for _ in range(n):
                x[1:-1] = np.maximum(x[1:-1], (x[2:] + x[:-2]) / 2)
            p[:, 0] = x - 0.018 * step(z, mid[2] + 0.040, mid[2] + 0.052)     # (into the pocket)
            paths.append(p)
        made.append(cord(paths, 0.0029, f"cable{n}", s))
    return made


def worn(o, P, fig):
    """Trousers from how they were hung to how he wears them."""
    sew.smooth(o, 2)
    low = sew.points(o)[:, 2]
    sew.smooth(o, 26, where=1 - step(low, 0.10, 0.20))                   # (the hems break over the shoes: no frills)
    sew.smooth(o, 14, where=step(low, 0.18, 0.26) * (1 - step(low, 0.42, 0.52)))
    c = P(sew.points(o, "cut"))
    settle(o, c, fig, *P.SETTLED)
    return c


def trousers(name, fig):
    P = patterns.BOTTOMS[name]
    o = bpy.data.objects[name]
    c = worn(o, P, fig)
    if name != UNDER:
        x = sew.points(o)
        jeans = bpy.data.objects[UNDER]
        worn(jeans, patterns.BOTTOMS[UNDER], fig)
        seams.within(o, jeans, step(x[:, 2], 0.80, 0.87), step(x[:, 2], 0.56, 0.68))
        bpy.data.objects.remove(jeans)                                   # (what lies in the scene is nobody's: game.store, game.shade take their own)
    seams.raised(o, c.high())
    extra = []
    if P.BELTED:
        extra = [(*fine(b), k, "belt", seams.CHEST) for b, k in belt(o)]
    if name == "cargo":
        light, dense = cable(o, c)
        extra.append((light, dense, CABLE, "trousers", ["hips"]))
    fold = np.clip(np.abs(game.crest(o, 12)) / 0.004, 0, 1)
    lo = game.thin(o, name + "_lo", TRIS[name], (0.35 + 0.65 * fold) * (1 - 0.8 * step(c.z, 0.95, 0.99)), cloth=True)
    # (under any top: his hips a few millimetres slimmer than they were hung, or a pocket's corner comes through its hem)
    less = 0.006 * step(sew.points(lo, "cut")[:, 2], 0.93, 0.965) * (not P.BELTED)
    lo.data.vertices.foreach_set("co", (sew.points(lo) - game.normals(lo) * less[:, None]).astype(np.float32).ravel())
    lo.data.update()
    shod = sdf.mesh("shod", shoes.widest, (-0.190, -0.215, -0.004), (0.190, 0.110, 0.200), 0.004)
    low = sew.points(lo)[:, 2]
    clear(lo, shod, low < 0.20, 0.0045 + 0.0035 * step(low, 0.10, 0.13))      # (thinned, a hem cuts across the heel; a boot's shaft moves in it)
    bpy.data.objects.remove(shod)
    game.turn_in(lo, 0.022, 0.0016, steps=2)
    game.turn_in(o, 0.022, 0.0016)
    return finish(name, [(lo, o, BODY, "trousers", ["hips"]), *extra], P, fig, [])


# --------------------------------------------------------------------------- shoes

def shoe(kind, tris=2200):
    """A kind's left shoe: (the game's mesh, the dense parts)."""
    make = shoes.KINDS[kind]()
    make.make(log=lambda *a: None)
    lace = make.laces()
    parts = [bpy.data.objects[n] for n in make.PARTS] + ([lace] if lace else [])
    piece_of = dict(sole=0, upper=1, tongue=2, strap=2, sock=3, laces=4)
    plain = make.plain()
    lo = []
    for o in parts:
        k = piece_of[o.name]
        piece(o, k)
        sew.keep(o, "crest", game.crest(o, 10))
        if o.name == "laces":
            light = make.laces(light=True)
            game.apply(light, "TRIANGULATE")
            lo.append(piece(light, k))
            continue
        from_ = plain.get(o.name, o)
        x = sew.points(from_)
        want = np.full(len(x), 0.6)
        if o.name in ("tongue", "sock"):                                 # (seen only in the opening)
            want = 0.1 + 0.8 * step(x[:, 2], make.TOP - 0.075, make.TOP - 0.05)
        if o.name == "sock" and kind == "flats":
            want = np.full(len(x), 0.7)
        if o.name == "sole":
            want = np.maximum(0.05 + 0.85 * step(x[:, 2] - make.spring(x[:, 1]), 0.003, 0.006), 0.8 * step(make.flat(x), -0.010, -0.004))
        if o.name == "upper":
            want = np.where(make.closed(x) > -0.0016, 0.8, 0.15 + 0.4 * step(make.collar(x), -0.02, -0.005))
        thin = game.thin(from_, o.name + "_lo", int(tris * make.PARTS[o.name]), want)
        if o.name == "sock" and kind == "flats":                        # (his foot in the shoe is not seen)
            thin = drop(thin, make.collar(sew.points(thin)) < -0.016)
        lo.append(piece(thin, k))
    for o in plain.values():
        bpy.data.objects.remove(o)
    lo = join(lo, "shoes")
    f = faces(lo)
    kind_ = game.number(lo, "piece")[f].mean(1).round().astype(int)
    x = sew.points(lo)[f].mean(1)
    n = np.empty(len(f) * 3)
    lo.data.polygons.foreach_get("normal", n)
    n = n.reshape(-1, 3)
    out_ = make.closed(x) > -0.0030
    m = x[:, 0] - make.middle(x[:, 1])
    strand, around = middles(lo)[:, 2].round().astype(int), around_of(lo, kind_ == 4)
    outward = (n * _out(make, x)).sum(1) > 0
    panel = np.select([kind_ == 0, kind_ == 1, kind_ == 2, kind_ == 3], [np.where(n[:, 2] < -0.6, 0, np.where((n[:, 2] > 0.75) & (make.flat(x) < -0.004), 1, 2)),
                      np.where(out_, np.where(make.vamp(x), 8, 3), 4), np.where(outward, 5, 6), 7], 10 + strand)
    behind = (x[:, 1] > 0.05)
    slit = lambda a, b: (behind[a] & behind[b] & ((m[a] > 0) != (m[b] > 0)) & np.isin(kind_[a], (0, 1, 3)) & (panel[a] != 0) & (panel[a] != 1)) | (np.abs(around[a] - around[b]) > np.pi)
    share = np.select([panel == 0, panel == 1, panel == 4, panel == 6, panel == 7], [0.4, 0.3, 0.4, 0.2, 0.8 if kind == "flats" else 0.5], 1.0)
    game.unwrap(lo, panel, 1024, slit=slit, weight=share, hard=np.where(panel == 0, 1, np.where(panel == 4, 2, 0)))
    return lo, parts


def _out(make, x, e=0.002):
    """The way out of the closed shoe at points."""
    return np.stack([make.closed(x + d) - make.closed(x - d) for d in np.eye(3) * e], -1)


def pair(lo):
    """Both shoes: the right one the left's mirror on the same texels."""
    c = game.copy(lo, "shoe_r")
    x = sew.points(c)
    x[:, 0] *= -1
    c.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    c.data.flip_normals()
    counts = len(lo.data.vertices)
    both = join([lo, c], "shoes")
    x = sew.points(both)
    seg = {n: (np.array(h), np.array(t)) for n, h, t, _ in figure.bones()}
    ball = seg["foot.L"][1][1]
    bend = step(-(x[:, 1] - ball), -0.014, 0.014)                        # (it bends across the ball of the foot)
    ankle = seg["foot.L"][0][2]
    leg = step(x[:, 2], ankle - 0.003, ankle + 0.077)                    # (a sock, a boot's shaft go with the shin: stiff with the foot they came out through the trousers)
    side = np.arange(len(x)) < counts
    game.weigh(both, {f"{bone}.{s}": w * on for s, on in (("L", side), ("R", ~side)) for bone, w in (("shin", leg), ("foot", (1 - bend) * (1 - leg)), ("toe", bend * (1 - leg)))})
    return both


ITEMS = dict(top="hoodie", trousers="jeans", shoes="sneakers")               # (the wardrobe's names)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    folder = os.path.abspath(args[0])
    if set(args[1:]) & set(patterns.TOPS):
        posed.down()                                                     # (first: it empties the scene)
    for item in args[1:]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        if item in shoes.KINDS:
            lo, dense = shoe(item, TRIS[item])
            game.shade(dense, [])
            game.write(os.path.join(folder, item + ".npz"), lo, dense, "co")
            pair(lo)
            game.store(folder, item, {"Outfit": lo})
            continue
        load(folder, item)
        fig = seams.body()
        if item != UNDER:
            load(folder, UNDER)
        if item in patterns.TOPS and patterns.TOPS[item].HEM < COAT:
            load(folder, FULLEST)
        lo, dense, near = (top if item in patterns.TOPS else trousers)(item, fig)
        game.shade(dense, near)
        game.write(os.path.join(folder, item + ".npz"), lo, dense, "cut")
        parts = {"Outfit": lo}
        coloured = LANYARD if item == "shirt" else CABLE if item == "cargo" else None
        if coloured:
            parts["AccentBand"] = game.split_off(lo, "piece", coloured)
        game.store(folder, item, parts)


def load(folder, garment):
    with bpy.data.libraries.load(os.path.join(folder, "cloth", garment + ".blend")) as (there, here):
        here.objects = there.objects
    for o in here.objects:
        bpy.context.scene.collection.objects.link(o)


if __name__ == "__main__":
    main()
