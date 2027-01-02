"""Linus's four backpacks, one for each level of the upgrade: found things carried on. Models/Raccoon/raccoon_pack.fbx, in his rest space (they hang on
his bone "pack"), and a map for each, Textures/Raccoon/raccoon_pack<n>_{base,normal,mask}.png.

  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/linus/packs.py -- <Art root> [draft] [only=0,2] [blend=<file>]
  blender … Tools/Blender/linus/packs.py -- <Art root> strap      the strap that holds a thing to the pack, alone (raccoon_strap.fbx)

0  a canvas rucksack with a bedroll, a mended pocket, an enamel mug
1  a bigger one: pockets with flaps, a steel flask, keys, a second mend from the cloth of his kerchief
2  a tall pack: a filled lid, a pocket on a pocket, a walkie-talkie
3  a frame of tubes with a plastic crate, a duffel under a net, a lantern, a long aerial with a pennant

Of each level: Pack_L<n>; DangleA (the mug), DangleB (the keys), DangleC (the lantern) with `_L<n>`, each with its origin where it hangs (it swings);
Load_L<n>, a box: what the team's things are strapped round (the game reads its size and drops it)."""
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.dirname(HERE), HERE]
import build  # noqa: E402
import gear  # noqa: E402
import parts  # noqa: E402
import stuff  # noqa: E402
from body import unit  # noqa: E402
from gear import Strap, hoop, mesh_of  # noqa: E402
from guards import bake, kit  # noqa: E402

GROUND = 0.453                                                         # the blanket's top on his back
SIZES = (1024, 1024, 2048, 2048)


def rounded(points, r, n=6):
    """A polyline with its corners rounded."""
    P = [np.asarray(p, float) for p in points]
    out = [P[0]]
    for a, b, c in zip(P, P[1:], P[2:]):
        k = min(r, np.linalg.norm(a - b) * 0.49, np.linalg.norm(c - b) * 0.49)
        p, q = b + unit(a - b) * k, b + unit(c - b) * k
        out += [(1 - t) ** 2 * p + 2 * t * (1 - t) * b + t * t * q for t in np.linspace(0, 1, n)]
    return np.array(out + [P[-1]])


class Pack:
    """One level's pack being made: its bags, and the points a strap goes round."""

    def __init__(self, n, mats, skin, pad):
        self.n, self.m, self.skin, self.pad = n, mats, skin, pad
        self.cloth, self.rest, self.fills = [], {}, []
        kit.group(f"Pack{n}")
        kit.bind("pack")

    # ------------------------------------------------------------ cloth

    def bag(self, at, half, fill=None, pin=None, seed=3, round_=0.030, **more):
        """A bag of canvas filled and left to sag; `fill`: what is in it, half its size."""
        at, half = np.array(at, float), np.array(half, float)
        if fill is not None:
            self.fills.append(gear.stuffed(tuple(at), fill, seed, 0.004 if min(fill) < 0.05 else 0.006, 0.02 if min(fill) < 0.05 else 0.045))
        o = gear.panels(f"bag{len(self.cloth)}", tuple(at), tuple(half), step=0.0075, round_=round_)
        self.rest[o.name] = (np.array([v.co[:] for v in o.data.vertices]), at, half)
        gear.hung(o, pressure=0.0, pin=pin, **more)
        self.cloth.append(o)
        return o

    def lid(self, at, half, frames=36):
        """A flap of cloth thrown over the top, its edge bound."""
        o = gear.sheet("Lid", tuple(at), tuple(half))
        gear.hung(o, frames=frames, pressure=0.0, shrink=-0.01, bend=0.35, weight=0.5)
        for _ in range(4):
            gear.smoothed(o)
        self.cloth.append(o)
        return o

    def emptied(self):
        for o in self.fills:
            bpy.data.objects.remove(o)
        self.fills = []
        for o in self.cloth:
            o.modifiers.clear()

    def leant(self, x=0.10, y=0.06):
        """The load has settled to one side and back; its bottom lies on his back."""
        for o in self.cloth:
            for v in o.data.vertices:
                k = max(v.co.z - 0.47, 0)
                v.co.x, v.co.y = v.co.x + x * k, v.co.y + y * k
        self.eased()
        gear.settled(self.cloth, self.skin)

    def eased(self, near=0.034, turns=60):
        """A sewn bag's corners drawn smooth: hung, the cloth there folds in on itself, and the bake finds the dark inside of the fold."""
        for o in self.cloth:
            if o.name not in self.rest:
                continue
            R, at, half = self.rest[o.name]
            pull = np.clip(1.3 * (1 - np.linalg.norm(np.abs(R - at) - half, axis=1) / near), 0, 1)[:, None]
            P, E = np.array([v.co[:] for v in o.data.vertices]), np.array([e.vertices[:] for e in o.data.edges])
            count = np.bincount(E.ravel(), minlength=len(P))[:, None]
            for _ in range(turns):
                total = np.zeros_like(P)
                np.add.at(total, E[:, 0], P[E[:, 1]])
                np.add.at(total, E[:, 1], P[E[:, 0]])
                P += 0.5 * pull * (total / count - P)
            o.data.vertices.foreach_set("co", P.ravel())
            o.data.update()

    def sewn(self, o, material, tris, drop=None, open_front=False, texel=1.0):
        """A bag as a part: the faces nobody sees left out (`drop(rest points)`), its walls laid out as one strip; its corners bound, a seam beside each."""
        R, at, half = self.rest[o.name]
        V = np.array([v.co[:] for v in o.data.vertices])
        me = o.data.copy()
        q = R - at
        gone = drop(q) if drop else np.zeros(len(q), bool)
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(gone[v.index] for v in f.verts)], context="FACES")
        bm.to_mesh(me)
        bm.free()
        lo = parts.fewer(me, tris)
        fn = unit(np.cross(lo[0][lo[1][:, 1]] - lo[0][lo[1][:, 0]], lo[0][lo[1][:, 2]] - lo[0][lo[1][:, 0]]))
        c = lo[0][lo[1]].mean(1) - V.mean(0)
        cut = np.where(c[:, 1] < 0, c[:, 0], 1) if open_front else np.ones(len(c))
        uv = parts.flattened(*lo, (fn[:, 2] > 0.80) + 2 * (fn[:, 2] < -0.80), cut, np.zeros(len(c), bool))
        m = o.modifiers.new("fine", "SUBSURF")
        m.levels = m.render_levels = 1
        parts.part(o, material, self.m, lo, "pack", texel, 0.014, uv)
        # its corners
        levels = np.unique(np.round(q[:, 2], 4))
        N = np.array([v.normal[:] for v in o.data.vertices])
        for sx in (-1, 1):
            for sy in (-1, 1):
                if drop is not None and drop(np.array([[sx * half[0], sy * half[1], 0.0]]))[0]:
                    continue
                row = [np.nonzero(np.abs(q[:, 2] - z) < 1e-4)[0] for z in levels]
                i = [r[np.argmax(q[r, 0] * sx + q[r, 1] * sy)] for r in row[1:-1]]
                self.bound(V[i] + N[i] * 0.0006, 0.0021)
                for near in ((0.014, 0), (0, 0.014)):
                    goal = np.array((sx * (half[0] - near[0]), sy * (half[1] - near[1])))
                    i = [r[np.argmin(np.linalg.norm(q[r, :2] - goal, axis=1))] for r in row[2:-2]]
                    self.stitched(V[i] + N[i] * 0.0005)

    def bound(self, P, r=0.0024, material="leather", closed=False):
        for _ in range(3):
            P = np.concatenate([P[:1], 0.25 * P[:-2] + 0.5 * P[1:-1] + 0.25 * P[2:], P[-1:]])
        parts.rod(P, r, material, self.m, "pack", closed=closed, lo=False)

    def stitched(self, P, step=0.0072, long_=0.0046, r=0.00075, material="thread"):
        """A row of stitches along a line: one shape of many small grains."""
        for _ in range(3):
            P = np.concatenate([P[:1], 0.25 * P[:-2] + 0.5 * P[1:-1] + 0.25 * P[2:], P[-1:]])
        s = np.concatenate([[0], np.linalg.norm(np.diff(P, axis=0), axis=1).cumsum()])
        t = np.arange(step, s[-1] - step, step)
        if len(t) < 2:
            return
        at = lambda q: np.stack([np.interp(q, s, P[:, k]) for k in range(3)], 1)
        a, b, c = at(t - long_ / 2), at(t), at(t + long_ / 2)
        d = unit(c - a)
        u = unit(np.cross(d, (0.31, 0.27, 0.91)))
        w = np.cross(d, u)
        V = np.stack([a, b + u * r, b + w * r, b - u * r, b - w * r, c], 1)
        k = np.arange(len(t))[:, None] * 6
        F = np.concatenate([k + np.array(f) for f in ((0, 2, 1), (0, 3, 2), (0, 4, 3), (0, 1, 4), (5, 1, 2), (5, 2, 3), (5, 3, 4), (5, 4, 1))])
        parts.part(mesh_of("Stitches", V, F), material, self.m)

    def covered(self, lid, half, material="lid", tris=300, thick=0.0035):
        """The lid as a part, its edge bound in leather."""
        *lo, flat = parts.shell(lid, tris, thick, 1.0)
        nx, ny = (int(round(2 * h / 0.0075)) + 1 for h in half)
        i = np.arange(nx * ny).reshape(nx, ny)
        edge = np.concatenate([i[:, 0], i[-1, 1:], i[-2::-1, -1], i[0, -2:0:-1]])
        V = np.array([v.co[:] for v in lid.data.vertices])
        N = np.array([v.normal[:] for v in lid.data.vertices])
        self.bound(V[edge] + N[edge] * thick * 0.5, 0.0030, closed=True)
        inner = np.concatenate([i[2:-2, 2], i[-3, 3:-3], i[-3:2:-1, -3], i[2, -3:2:-1]])
        self.stitched(V[inner] + N[inner] * (thick + 0.0004))
        m = lid.modifiers.new("thick", "SOLIDIFY")
        m.thickness, m.offset = thick, 1
        m = lid.modifiers.new("fine", "SUBSURF")
        m.levels = m.render_levels = 1
        parts.part(lid, material, self.m, lo, "pack", 1.0, 0.008, flat)

    def flap(self, bag, at, out, size, material="lid", tab=True):
        """A pocket's flap, closed with a strap and a buckle; `at`: the middle of its upper edge, `size`: (width, length)."""
        lay = gear.onto([bag], at, out)
        nu, nv = 24, 14
        u, v = np.linspace(-1, 1, nu), np.linspace(0, 1, nv)
        P = [lay(a * size[0] / 2 * (1 - 0.06 * b * b), -b * size[1] * (1 - 0.10 * a * a), 0.0016 + 0.0030 * b) for a in u for b in v]
        o = mesh_of("Flap", P, gear.grid(nu, nv))
        if np.array(o.data.polygons[40].normal) @ unit(np.asarray(out, float)) < 0:
            o.data.flip_normals()
        *lo, flat = parts.shell(o, 26, 0.003, 1.0)
        Q = np.array(P).reshape(nu, nv, 3)
        n = unit(np.asarray(out, float))
        edge = np.concatenate([Q[0], Q[1:-1, -1], Q[-1, ::-1]]) + n * 0.0015
        self.bound(edge, 0.0024)
        self.stitched(np.concatenate([Q[2, 1:-3], Q[3:-3, -3], Q[-3, -4:0:-1]]) + n * 0.0036)
        m = o.modifiers.new("thick", "SOLIDIFY")
        m.thickness, m.offset = 0.003, 1
        parts.part(o, material, self.m, lo, "pack", 1.0, 0.005, flat)
        if tab:
            b = np.linspace(-0.30, 1.55, 16)
            C = np.array([lay(0, -k * size[1], 0.0070 if k < 1 else 0.0046) for k in b])
            N = np.repeat(n[None], len(C), 0)
            parts.strap(Strap("tab", C, N, 0.016, False), self.m, "pack", 0.002, material="leather")
            i = int(np.argmin(np.abs(b - 0.95)))
            parts.buckle(C[i], C[i + 1] - C[i - 1], n, 0.016, self.m, "pack")

    def mend(self, bag, at, out, size, turn, material="patch"):
        piece, stitches = gear.patch(bag, at, out, size, turn)
        if material == "red":                                          # (the kerchief's print wants its places)
            L = np.array([l.vertex_index for l in piece.data.loops])
            uv = np.stack([(L // 22) / 21 * size[0], (L % 22) / 21 * size[1] + 0.02], 1)
            piece.data.uv_layers.new(name="UVMap").data.foreach_set("uv", uv.ravel())
            piece.data.attributes.new("hem", "FLOAT", "POINT").data.foreach_set("value", np.full(len(piece.data.vertices), 0.05, np.float32))
        parts.part(piece, material, self.m)
        for o in stitches:
            parts.part(o, "thread", self.m)

    # ------------------------------------------------------------ webbing

    def points(self, things=None):
        return gear.tree_of(self.cloth if things is None else things)[0]

    def cinch(self, y, wide=0.026, low=0.372, things=None, extra=None, off=0.004, buckles=(1, -1), at_z=0.60):
        """A strap over the load, down both its sides to the blanket's edge, where the girth it is held by has its buckle (so it may run at a
        slant), a buckle and a loose end on each."""
        V = self.points(things)
        P = np.array([v.co[:] for v in self.pad.data.vertices]) + (0, 0, 0.007)
        V = np.concatenate([V, P] + ([extra] if extra is not None else []))
        foot, z = min((-0.045, 0.085), key=lambda g: abs(g - y)), 0.40
        C, N = hoop(V, (0, foot, z), (0, at_z - z, foot - y), (0, 0, 1), near=0.014, off=off)
        over = C[:, 2] > low
        i = int(np.argmin(C[:, 2]))
        C, N, over = np.roll(C, -i, 0), np.roll(N, -i, 0), np.roll(over, -i)
        g = Strap(f"cinch{y:.2f}", C[over], N[over], wide, False)
        parts.strap(g, self.m, "pack")
        for s in buckles:
            k = int(np.argmin(np.linalg.norm(g.C - (s * 0.17, y, at_z), axis=1) + 0.5 * (g.C[:, 0] * s < 0)))
            k = min(max(k, 1), len(g.C) - 2)
            a = g.C[k + 1] - g.C[k - 1]
            parts.buckle(g.C[k], a, g.N[k], wide, self.m, "pack")
            a = unit(a) * (-1 if a[2] > 0 else 1)
            self.loose(g.C[k] + g.N[k] * 0.0060 + a * 0.010, a, g.N[k], wide, 0.060 + 0.012 * s)
        return g

    def loose(self, at, along, out, wide, long_):
        """The strap's free end, hanging from the buckle, its tip turned out a little."""
        t = np.linspace(0, 1, 9)[:, None]
        n, d = unit(np.asarray(out, float)), unit(np.asarray(along, float))
        C = at + d * t * long_ + n * (0.004 * np.sin(t * 2.5) + 0.006 * t ** 3) + np.cross(n, d) * 0.006 * t ** 2
        N = unit(n + d * (-0.25 * t))
        parts.strap(Strap("end", C, N, wide * 0.94, False), self.m, "pack", 0.0020)

    # ------------------------------------------------------------ things

    def roll(self, at, r=0.044, half=0.146, straps=(-0.085, 0.085), droop=0.010, material="roll"):
        """A bedroll lying across, two straps round it."""
        o = gear.bedroll(at, r, half)
        for v in o.data.vertices:
            v.co.z -= droop * ((v.co.x - at[0]) / half) ** 2
        k = np.linspace(-half - 0.004, half + 0.004, 7)
        sides, t = 14, np.linspace(0, 2 * math.pi, 14, endpoint=False)
        R = (r + 0.0045) * 1.01
        ring = lambda x, q: np.stack([np.full(sides, at[0] + x), at[1] + q * np.cos(t), at[2] + q * np.sin(t) * 0.94 - droop * (x / half) ** 2], 1)
        rows = [ring(k[0], R * 0.90)] + [ring(x, R) for x in k[1:-1]] + [ring(k[-1], R * 0.90)]
        rows[1][:, 0], rows[-2][:, 0] = at[0] - half + 0.004, at[0] + half - 0.004
        V = np.concatenate(rows + [np.array([at]) + ((k[0], 0, -droop),), np.array([at]) + ((k[-1], 0, -droop),)])
        m, F, U = len(rows), [], []
        for i in range(m - 1):
            for j in range(sides):
                F.append((i * sides + j, i * sides + (j + 1) % sides, (i + 1) * sides + (j + 1) % sides, (i + 1) * sides + j))
                x0, x1, g = rows[i][0, 0], rows[i + 1][0, 0], 2 * math.pi * R / sides
                U.append(((x0, j * g), (x0, (j + 1) * g), (x1, (j + 1) * g), (x1, j * g)))
        for e, (row, mid) in enumerate(((0, m * sides), (m - 1, m * sides + 1))):
            for j in range(sides):
                a, b = row * sides + j, row * sides + (j + 1) % sides
                F.append((mid, b, a) if e == 0 else (mid, a, b))
                c = np.array((1 + e * 0.2, 0))
                p = lambda w: tuple(c + R * 0.9 * np.array((math.cos(w), math.sin(w))))
                U.append((tuple(c), p(t[j] + t[1]), p(t[j])) if e == 0 else (tuple(c), p(t[j]), p(t[j] + t[1])))
        parts.part(o, material, self.m, (V, F), "pack", 1.0, 0.009, U)
        P = np.array([v.co[:] for v in o.data.vertices])
        for x in straps:
            C, N = hoop(P, (at[0] + x, at[1], at[2]), (1, 0, 0.0), (0, 0, 1), near=0.008, off=0.0045)
            parts.strap(Strap("rollstrap", C, N, 0.020), self.m, "pack", 0.0020)
        return o

    def dangling(self, kind, hang):
        """What is made inside `with` swings from `hang`."""
        pack = self

        class Mark:
            def __enter__(self):
                self.first = len(kit.PARTS)

            def __exit__(self, *_):
                for p in kit.PARTS[self.first:]:
                    p.kind = kind
                pack.hangs[kind] = np.asarray(hang, float)
        return Mark()

    hangs = None

    def mug(self, hook, s=-1):
        """An enamel mug hung by its handle from `hook` on a strap of his side `s`."""
        cup = [(0, 0), (0.030, 0), (0.034, 0.003), (0.036, 0.010), (0.037, 0.062), (0.0385, 0.064), (0.0385, 0.0655), (0.0355, 0.064), (0.0345, 0.010), (0.030, 0.0045), (0, 0.0045)]
        a = unit(np.array((s * 1.0, 0.42 * s, -0.16)))
        side = unit(np.array((0, 0, 1.0)) - a * a[2])
        top = hook + (s * 0.036, -0.004, -0.030)
        at = top - side * 0.056 - a * 0.034
        with self.dangling("DangleA", hook):
            parts.turned(cup, at, a, side, "enamel", self.m, "pack", 14, texel=1.3)
            t = np.linspace(0, 2 * math.pi, 40, endpoint=False)
            w = np.cross(a, side)
            parts.rod(at + a * 0.0652 + 0.0378 * (np.cos(t)[:, None] * side + np.sin(t)[:, None] * w), 0.0013, "rim", self.m, "pack", closed=True, lo=False)
            t = np.linspace(0, math.pi, 22)
            C = at + a * 0.034 + side[None] * (0.0355 + 0.023 * np.sin(t))[:, None] + a[None] * (0.021 * np.cos(t))[:, None]
            parts.strap(Strap("handle", C, unit(C - (at + a * 0.034 + side * 0.0355)), 0.009, False), self.m, "pack", 0.0024, 0.0012, 1.3, "enamel")
            self.carabiner(hook, top)

    def carabiner(self, hook, low, material="steel", r=0.0019):
        d, w = np.asarray(low) - hook, np.array((0, 1.0, 0))
        half = np.linalg.norm(d) / 2 + 0.005
        t = np.linspace(0, 2 * math.pi, 28, endpoint=False)
        wide = 0.0105 * (1 + 0.25 * np.cos(t))
        parts.rod((np.asarray(low) + hook) / 2 + np.cos(t)[:, None] * unit(d) * half + (np.sin(t) * wide)[:, None] * w, r, material, self.m, "pack", 4, True, 0.0012)

    def keys(self, hook):
        """Three keys and a tag of red plastic on a ring."""
        with self.dangling("DangleB", hook):
            low = hook + np.array((0.006, 0, -0.038))
            self.carabiner(hook, low, "blue", 0.0026)
            t = np.linspace(0, 2 * math.pi, 24, endpoint=False)
            c = low + (0, 0, -0.012)
            parts.rod(c + 0.0135 * (np.cos(t)[:, None] * np.array((0, 1.0, 0)) + np.sin(t)[:, None] * np.array((0.25, 0, 0.97))), 0.0011, "steel", self.m, "pack", 3, True, 0.0012)
            for k, (lean, m, long_) in enumerate(((-24, "brass", 0.034), (-3, "steel", 0.040), (20, "brass", 0.030))):
                X = kit.M.Translation(tuple(c + (0.002 * (k - 1) + 0.002, 0, -0.011))) @ kit.M.Rotation(math.radians(lean), 4, "X")
                kit.lathe([(0.0045, -0.0009), (0.0092, -0.0009), (0.0092, 0.0009), (0.0045, 0.0009), (0.0045, -0.0009)], m, X @ kit.at(0, 0, -0.008, 0, 90, 0), 24, 0.0003, 7)
                kit.box((0.0019, 0.0062, long_), m, X @ kit.at(0, 0, -0.016 - long_ / 2), 0.0004)
                for j, z in enumerate((0.55, 0.72, 0.9)):
                    kit.box((0.0018, 0.0042 - 0.0012 * (j == 1), 0.0032), m, X @ kit.at(0, 0.0045, -0.016 - long_ * z), 0.0003, lo=False)
            X = kit.M.Translation(tuple(c + (0.006, 0.0, -0.011))) @ kit.M.Rotation(math.radians(44), 4, "X")
            kit.box((0.0040, 0.019, 0.036), "redpaint", X @ kit.at(0, 0, -0.022), 0.0016)

    def flask(self, at, lean=(0.10, 0.06, 1), sleeve=True):
        """A steel flask: in a leather sleeve sewn to the pack, a band round its neck (without them it stands behind a pocket)."""
        X = kit.frm(at, np.asarray(at) + lean)
        if sleeve:
            kit.lathe([(0, -0.004), (0.031, -0.004), (0.0348, 0.001), (0.0352, 0.076), (0.0358, 0.079), (0.0352, 0.082), (0.0325, 0.081), (0.0318, 0.070)], "leather", X, 40, 0.0008, 12)
            kit.lathe([(0.0312, 0.100), (0.0334, 0.101), (0.0336, 0.114), (0.0312, 0.115)], "web", X, 40, 0.0006, 12)
        kit.STATE.texel = 1.1
        kit.lathe([(0, 0), (0.030, 0), (0.0315, 0.003), (0.0315, 0.120), (0.029, 0.130), (0.020, 0.138), (0.020, 0.142), (0, 0.142)], "alu", X, 40, 0.0012, 12)
        kit.lathe([(0, 0.142), (0.0215, 0.142), (0.0225, 0.145), (0.0225, 0.163), (0.019, 0.167), (0, 0.167)], "plastic", X, 40, 0.0010, 10)
        kit.STATE.texel = 1.0

    def radio(self, at, out, aerial=0.16):
        """A walkie-talkie on a strap: knobs, a grille, a stub of an aerial."""
        n = unit(np.asarray(out, float))
        X = kit.frm(at, np.asarray(at) + (0, 0.02, 1), tuple(n))
        B = lambda sz, x, y, z, m, **k: kit.box(sz, m, X @ kit.at(x, y, z), **k)
        kit.STATE.texel = 1.3
        B((0.056, 0.030, 0.100), 0, -0.016, 0.050, "plastic", bevel=0.006)
        B((0.050, 0.004, 0.056), 0, -0.032, 0.032, "yellow", bevel=0.002)
        for k in range(6):
            B((0.034, 0.003, 0.0026), 0, -0.0345, 0.014 + k * 0.0062, "plastic", bevel=0.0006, lo=False)
        B((0.040, 0.003, 0.022), 0, -0.0322, 0.080, "glass", bevel=0.0012, lo=False)
        for x in (-0.006, 0.012):
            kit.lathe([(0, 0), (0.0062, 0), (0.0058, 0.011), (0, 0.011)], "plastic", X @ kit.at(x, -0.016, 0.100), 20, 0.0008, 6)
        b = X @ kit.V((-0.020, -0.016, 0.098))
        up = np.array(X.to_3x3() @ kit.V((0, 0, 1)))
        parts.rod(np.array(b) + up * np.linspace(0, aerial, 6)[:, None] + np.array((0, 1.0, 0)) * (0.10 * np.linspace(0, 1, 6)[:, None] ** 2 * aerial), 0.0042, "plastic", self.m, "pack", 5)
        kit.STATE.texel = 1.0

    def load(self, x0, x1, y0, y1, z0, z1):
        """The box the team's things are strapped round."""
        bpy.ops.mesh.primitive_cube_add(size=1, location=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
        o = bpy.context.object
        o.name = f"Load_L{self.n}"
        o.scale = (x1 - x0, y1 - y0, z1 - z0)
        bpy.ops.object.transform_apply(location=False)
        o.hide_render = True
        self.box = o


def top_of(things, xs, ys):
    """The highest point of things over a few places."""
    lay = gear.onto(things, (0, 0, 0.9), (0, 0, 1), far=0.6)
    return max(lay(x, y, 0.0)[2] for x in xs for y in ys)


def sack(p, half, side, back, lid=True, frames=30):
    """The main bag on his back with its pockets; `side`, `back`: the pockets' half sizes. Returns (bag, (left, right), back pocket, lid)."""
    hx, hy, hz = half
    x, y, z = 0.0, 0.02, GROUND + hz
    main_fill = gear.stuffed((x, y, z - 0.004), (hx - 0.011, hy - 0.011, hz - 0.011), 3)
    p.fills.append(main_fill)
    main = p.bag((x, y, z), half, None, lambda q: q.z < z - hz + 0.011, frames=frames, shrink=-0.045, weight=0.35, bend=0.4)
    sides = []
    for s in (1, -1):
        sx, sy, sz = side
        sides.append(p.bag((x + s * (hx + sx - 0.013), y - 0.004, GROUND + 0.018 + sz), side, (sx - 0.009, sy - 0.009, sz - 0.009), lambda q, s=s: (q.x - x) * s < hx - 0.007, 5 + s, 0.014,
                           frames=24, shrink=-0.025, weight=0.3, bend=0.6))
    bx, by, bz = back
    rear = p.bag((x, y + hy + by - 0.013, GROUND + 0.020 + bz), back, (bx - 0.009, by - 0.009, bz - 0.009), lambda q: q.y < y + hy - 0.007, 9, 0.014, frames=24, shrink=-0.025, weight=0.3, bend=0.6)
    gear.solid(main)
    cover = p.lid((x, y + 0.010, z + hz + 0.017), (hx + 0.027, hy + 0.035)) if lid else None
    return main, sides, rear, cover


def pocketed(p, main, sides, rear, half, tris, lidded=True, material="canvas"):
    """The bag and its pockets as parts: what the lid and the bag hide is left out."""
    h = half
    p.sewn(main, material, tris, (lambda q: q[:, 2] > h[2] - 0.002) if lidded else None, True)
    for o, s in zip(sides, (1, -1)):
        w = p.rest[o.name][2][0]
        p.sewn(o, material, int(tris * 0.32), lambda q, s=s, w=w: q[:, 0] * s < -w + 0.002)
    w = p.rest[rear.name][2][1]
    p.sewn(rear, material, int(tris * 0.32), lambda q: q[:, 1] < -w + 0.002)


def side_of(o, s, up=0.0):
    """The middle of a pocket's outer face, `up` of its height above its middle."""
    V = np.array([v.co[:] for v in o.data.vertices])
    lo, hi = V.min(0), V.max(0)
    return np.array((hi[0] if s > 0 else lo[0], (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2 + up * (hi[2] - lo[2])))


def pack0(p):
    half = (0.133, 0.151, 0.096)
    main, sides, rear, lid = sack(p, half, (0.030, 0.080, 0.050), (0.088, 0.030, 0.053))
    p.emptied()
    p.leant()
    cloth = list(p.cloth)
    top = top_of([lid], np.linspace(-0.08, 0.08, 5), (-0.11, -0.09, -0.07))
    p.mend(sides[1], side_of(sides[1], -1, 0.02), (-1, -0.05, 0.05), (0.046, 0.054), 7)
    a, b = (p.cinch(y, things=cloth) for y in (-0.045, 0.085))
    k = int(np.argmin(np.linalg.norm(b.C - (-0.165, 0.085, 0.56), axis=1)))
    p.mug(b.C[k] + b.N[k] * 0.004, -1)
    p.roll((0.010, -0.088, top + 0.0455))
    V = p.points(cloth)
    pocketed(p, main, sides, rear, half, 680)
    p.covered(lid, (half[0] + 0.027, half[1] + 0.035))
    p.load(V[:, 0].min(), V[:, 0].max(), -0.035, V[:, 1].max(), 0.455, V[:, 2].max())


def pack1(p):
    half = (0.147, 0.160, 0.118)
    main, sides, rear, lid = sack(p, half, (0.036, 0.092, 0.066), (0.100, 0.036, 0.070))
    p.emptied()
    p.leant()
    cloth = list(p.cloth)
    top = top_of([lid], np.linspace(-0.08, 0.08, 5), (-0.11, -0.09, -0.07))
    for o, s in zip(sides, (1, -1)):
        p.flap(o, side_of(o, s, 0.44), (s, 0, 0.12), (0.150, 0.062))
    p.flap(rear, side_of(rear, 1, 0.44) * (0, 1, 1) + (0, 0.05, 0), (0, 1, 0.12), (0.165, 0.062))
    p.mend(main, (0.10, -0.15, 0.60), (0.25, -1, 0.1), (0.044, 0.050), -9, "red")
    p.mend(rear, side_of(rear, 1, -0.24) * (0, 1, 1) + (-0.045, 0.05, 0), (0, 1, 0.0), (0.050, 0.044), 6)
    a, b = (p.cinch(y, things=cloth, at_z=0.655) for y in (-0.055, 0.095))
    k = int(np.argmin(np.linalg.norm(b.C - (-0.19, 0.095, 0.62), axis=1)))
    p.mug(b.C[k] + b.N[k] * 0.004, -1)
    k = int(np.argmin(np.linalg.norm(b.C - (0.19, 0.095, 0.64), axis=1)))
    p.keys(b.C[k] + b.N[k] * 0.004)
    p.flask((0.176, -0.108, 0.535), (0.06, -0.05, 1))
    p.roll((0.010, -0.098, top + 0.0495), 0.048, 0.160, (-0.092, 0.092))
    V = p.points(cloth)
    pocketed(p, main, sides, rear, half, 760)
    p.covered(lid, (half[0] + 0.027, half[1] + 0.035))
    p.load(V[:, 0].min(), V[:, 0].max(), -0.045, V[:, 1].max(), 0.455, V[:, 2].max())


def pack2(p):
    half = (0.150, 0.165, 0.172)
    main, sides, rear, _ = sack(p, half, (0.036, 0.096, 0.072), (0.108, 0.038, 0.100), lid=False, frames=34)
    # the lid is a bag of its own, drawn down over the top
    z = GROUND + 2 * half[2]
    head = p.bag((0, 0.026, z + 0.022), (0.160, 0.182, 0.036), (0.148, 0.170, 0.026), None, 12, 0.026, frames=30, shrink=-0.02, weight=0.6, bend=0.7)
    upper = [p.bag((s * (half[0] + 0.016), 0.02, GROUND + 0.248), (0.028, 0.078, 0.050), (0.019, 0.069, 0.041), lambda q, s=s: q.x * s < half[0] - 0.007, 14 + s, 0.014, frames=24, shrink=-0.025, weight=0.3, bend=0.6) for s in (1, -1)]
    p.emptied()
    p.leant(0.05, 0.05)
    cloth = list(p.cloth)
    top = top_of([head], np.linspace(-0.08, 0.08, 5), (-0.11, -0.09, -0.07))
    for o, s in zip(sides, (1, -1)):
        p.flap(o, side_of(o, s, 0.44), (s, 0, 0.12), (0.156, 0.060))
    for o, s in zip(upper, (1, -1)):
        p.flap(o, side_of(o, s, 0.44), (s, 0, 0.12), (0.128, 0.046), tab=False)
    p.flap(rear, side_of(rear, 1, 0.45) * (0, 1, 1) + (0, 0.05, 0), (0, 1, 0.12), (0.180, 0.080))
    p.mend(upper[1], side_of(upper[1], -1, -0.16), (-1, 0, 0.0), (0.050, 0.036), 5, "red")
    p.mend(rear, side_of(rear, 1, -0.24) * (0, 1, 1) + (0.050, 0.05, 0), (0, 1, 0.0), (0.056, 0.050), -7)
    a, b = (p.cinch(y, things=cloth, at_z=0.795) for y in (-0.085, 0.118))
    k = int(np.argmin(np.linalg.norm(b.C - (-0.19, 0.118, 0.66), axis=1)))
    p.mug(b.C[k] + b.N[k] * 0.004, -1)
    k = int(np.argmin(np.linalg.norm(b.C - (0.19, 0.118, 0.70), axis=1)))
    p.keys(b.C[k] + b.N[k] * 0.004)
    p.flask((0.180, -0.070, 0.560), (0.05, -0.05, 1), False)
    k = int(np.argmin(np.linalg.norm(a.C - (-0.18, -0.085, 0.70), axis=1)))
    p.radio(a.C[k] + a.N[k] * 0.003 + (0, 0, -0.05), (-1, -0.25, 0.0))
    p.roll((0.010, -0.100, top + 0.0495), 0.050, 0.168, (-0.095, 0.095))
    V = p.points(cloth)
    pocketed(p, main, sides, rear, half, 900)
    h = half
    for o, s in zip(upper, (1, -1)):
        w = p.rest[o.name][2][0]
        p.sewn(o, "canvas", 200, lambda q, s=s, w=w: q[:, 0] * s < -w + 0.002)
    p.sewn(head, "lid", 420, None, True)
    p.load(V[:, 0].min(), V[:, 0].max(), -0.050, V[:, 1].max(), 0.455, V[:, 2].max())


def pack3(p):
    # the frame: two rails bent up behind, rungs between them
    w, y0, y1, zb, zt = 0.158, -0.155, 0.190, 0.449, 0.787
    for s in (1, -1):
        parts.rod(rounded([(s * w, y0 - 0.012, zb + 0.090), (s * w, y0, zb), (s * w, y1, zb), (s * w, y1 + 0.022, zt), (s * (w - 0.05), y1 + 0.026, zt + 0.045)], 0.05), 0.0095, "alu", p.m, "pack", 7, tol=0.0015)
    for y, z in ((y0 - 0.010, zb + 0.070), (-0.05, zb), (0.08, zb), (y1 + 0.008, 0.58), (y1 + 0.016, 0.70), (y1 + 0.026, zt + 0.045)):
        k = w if z < zt else w - 0.05
        parts.rod(np.array([(-k, y, z), (0, y, z), (k, y, z)]), 0.0075, "alu", p.m, "pack", 6)
    # a milk crate lashed to it
    cx, cy, cz, hx, hy, hz, th = 0.0, 0.015, zb + 0.012, 0.150, 0.160, 0.170, 0.007
    for s in (1, -1):
        for z, tall in ((0.010, 0.020), (hz * 0.52, 0.014), (hz - 0.016, 0.034)):
            kit.box((2 * hx, th, tall), "crate", kit.at(cx, cy + s * (hy - th / 2), cz + z), 0.002)
            kit.box((th, 2 * hy - 2 * th, tall), "crate", kit.at(cx + s * (hx - th / 2), cy, cz + z), 0.002)
        for k in np.linspace(-1, 1, 7):
            kit.box((0.012, th * 0.8, hz - 0.02), "crate", kit.at(cx + k * (hx - 0.008), cy + s * (hy - th / 2), cz + hz / 2), 0.0016)
            if abs(k) < 1:
                kit.box((th * 0.8, 0.012, hz - 0.02), "crate", kit.at(cx + s * (hx - th / 2), cy + k * (hy - 0.008), cz + hz / 2), 0.0016)
    # what is in it: bundles in canvas; a duffel over them
    inner = p.bag((cx, cy, cz + 0.090), (hx - 0.012, hy - 0.012, 0.085), (hx - 0.022, hy - 0.022, 0.076), lambda q: q.z < cz + 0.02, 21, 0.03, frames=24, shrink=-0.03, weight=0.3, bend=0.5)
    duffel = p.bag((0.0, 0.030, cz + hz + 0.078), (0.178, 0.150, 0.082), (0.164, 0.136, 0.070), None, 23, 0.060, frames=34, shrink=-0.035, weight=0.5, bend=0.5)
    panniers = [p.bag((s * (w + 0.042), 0.010, cz + 0.085), (0.038, 0.128, 0.092), (0.028, 0.118, 0.082), lambda q, s=s: q.x * s < w + 0.006, 25 + s, 0.018, frames=24, shrink=-0.025, weight=0.3, bend=0.6) for s in (1, -1)]
    p.emptied()
    p.eased()
    cloth = [duffel, *panniers]
    for o, s in zip(panniers, (1, -1)):
        p.flap(o, side_of(o, s, 0.46), (s, 0, 0.12), (0.215, 0.085), tab=False)
        for y in (-0.055, 0.075):
            lay = gear.onto([o], side_of(o, s, 0.46) + (0, y, 0), (s, 0, 0.12))
            C = np.array([lay(0, -k, 0.008 if k < 0.085 else 0.0046) for k in np.linspace(-0.014, 0.125, 16)])
            parts.strap(Strap("tab", C, np.repeat(unit(np.array((s, 0, 0.12)))[None], 16, 0), 0.016, False), p.m, "pack", 0.002, material="leather")
            parts.buckle(C[9], C[10] - C[8], (s, 0, 0.12), 0.016, p.m, "pack")
    p.mend(panniers[1], side_of(panniers[1], -1, -0.26) + (0, 0.030, 0), (-1, 0, 0), (0.056, 0.048), 8)
    p.mend(duffel, (0.12, 0.0, 0.76), (0.5, 0.1, 1), (0.060, 0.052), 12, "red")
    a, b = (p.cinch(y, things=cloth, at_z=0.735) for y in (-0.085, 0.118))
    # a net of elastic cord over the duffel
    lay = gear.onto([duffel], (0, 0.03, 0.72), (0, 0, 1), far=0.3)
    for k in np.linspace(-0.30, 0.30, 7):
        for s in (1, -1):
            C = []
            for t in np.linspace(-0.24, 0.24, 40):
                x, y = (k + t) * 0.72, t * s * 0.72
                if abs(x) < 0.168 and abs(y) < 0.140:
                    C.append(lay(x, y, 0.0030))
            if len(C) > 5:
                parts.rod(np.array(C), 0.0026, "cord", p.m, "pack", 3, tol=0.0022)
    k = int(np.argmin(np.linalg.norm(b.C - (-0.21, 0.118, 0.66), axis=1)))
    p.mug(b.C[k] + b.N[k] * 0.004, -1)
    k = int(np.argmin(np.linalg.norm(b.C - (0.21, 0.118, 0.69), axis=1)))
    p.keys(b.C[k] + b.N[k] * 0.004)
    p.flask((0.207, -0.146, 0.508), (0.03, -0.03, 1))
    p.radio((-0.150, y0 - 0.006, 0.625), (-0.6, -1, 0.0), 0.10)
    # the aerial, a pennant on it
    t = np.linspace(0, 1, 12)[:, None]
    foot = np.array((w - 0.05, y1 + 0.034, zt - 0.02))
    A = foot + (0, 0, 1) * (t * 0.42) + (0, 0.10, 0) * t ** 2.2
    parts.rod(A, 0.0027, "plastic", p.m, "pack", 4, tol=0.002)
    kit.lathe([(0, 0), (0.009, 0), (0.008, 0.050), (0.004, 0.062), (0, 0.062)], "plastic", kit.at(*(foot - (0, 0, 0.03))), 20, 0.001, 7)
    u, v = np.linspace(0, 1, 20), np.linspace(0, 1, 12)
    up = A[-1] - A[-3]
    P = [A[-2] - unit(up) * 0.055 * b * (1 - a) + np.array((0.012 * math.sin(a * 7), 0.098 * a, -0.020 * a * a - 0.027 * a)) for a in u for b in v]
    flag = mesh_of("Pennant", P, gear.grid(20, 12))
    *lo, flat = parts.shell(flag, 16, 0.0018, 0.5)
    L = np.array([l.vertex_index for l in flag.data.loops])
    flag.data.uv_layers.new(name="UVMap").data.foreach_set("uv", np.stack([(L // 12) / 19 * 0.10, (L % 12) / 11 * 0.055 + 0.02], 1).ravel())
    flag.data.attributes.new("hem", "FLOAT", "POINT").data.foreach_set("value", np.full(len(flag.data.vertices), 0.05, np.float32))
    m = flag.modifiers.new("thick", "SOLIDIFY")
    m.thickness, m.offset = 0.0012, 0
    parts.part(flag, "red", p.m, lo, "pack", 1.1, 0.004, flat)
    # a lantern behind
    hook = np.array((-0.075, y1 + 0.040, zt + 0.030))
    with p.dangling("DangleC", hook):
        c = hook + (0, 0.004, -0.165)
        X = kit.at(*c)
        kit.STATE.texel = 1.2
        kit.lathe([(0, 0), (0.030, 0), (0.034, 0.004), (0.034, 0.018), (0.026, 0.026), (0.020, 0.030), (0, 0.030)], "redpaint", X, 40, 0.0012, 11)
        kit.lathe([(0, 0.030), (0.020, 0.030), (0.0265, 0.045), (0.0265, 0.062), (0.019, 0.082), (0, 0.082)], "glass", X, 40, 0.0004, 11)
        kit.lathe([(0, 0.082), (0.022, 0.082), (0.026, 0.087), (0.018, 0.100), (0.013, 0.103), (0.015, 0.114), (0, 0.118)], "redpaint", X, 40, 0.0010, 11)
        for s in (1, -1):
            parts.rod(rounded([c + (s * 0.029, 0, 0.014), c + (s * 0.038, 0, 0.022), c + (s * 0.036, 0, 0.088), c + (s * 0.016, 0, 0.097)], 0.012), 0.0024, "redpaint", p.m, "pack", 4)
        a = np.linspace(0, math.pi, 16)
        parts.rod(c + np.stack([0.036 * np.cos(a), 0 * a, 0.060 + 0.090 * np.sin(a) ** 0.8], 1), 0.0013, "steel", p.m, "pack", 3)
        p.carabiner(hook, c + (0, 0, 0.150), r=0.0018)
        kit.STATE.texel = 1.0
    V = p.points(cloth)
    p.sewn(inner, "khaki", 150, None, True, 0.8)
    for o, s in zip(panniers, (1, -1)):
        d = p.rest[o.name][2][0]
        p.sewn(o, "canvas", 340, lambda q, s=s, d=d: q[:, 0] * s < -d + 0.002)
    p.sewn(duffel, "khaki", 700, None, True)
    p.load(V[:, 0].min(), V[:, 0].max(), V[:, 1].min() + 0.01, y1 + 0.03, 0.455, V[:, 2].max())


MAKES = (pack0, pack1, pack2, pack3)


def stash_strap(path):
    """What holds one of the team's things to the pack (RaccoonPack sizes it to each): three unit boxes the game scales, Strap_Top over the thing,
    Strap_SideL and Strap_SideR down its sides into the pack, and a buckle on the top, Metal_Buckle, in its own size. All at the origin."""
    import shapes as S
    boxes = [S.part(f"Strap_{n}", [S.rbox((1, 1, 1), (0, 0, 0), r=0.18, seg=1)]) for n in ("Top", "SideL", "SideR")]
    buckle = [S.rbox((0.034, 0.030, 0.006), (0, 0, 0), r=0.002, seg=1), S.rbox((0.004, 0.032, 0.009), (0, 0, 0.002), r=0.0012, seg=1)]
    S.export_fbx(path, [*boxes, S.part("Metal_Buckle", buckle)])


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root, t, draft = args[0], time.time(), "draft" in args
    only = next((a[5:] for a in args if a.startswith("only=")), "0,1,2,3")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if "strap" in args:
        return stash_strap(os.path.join(root, "Models", "Raccoon", "raccoon_strap.fbx"))
    textures = os.path.join(root, "Textures", "Raccoon")
    bake.SPREAD = 60                                                   # (a bag's sewn corner lies further under the game's than a ray looks)
    mats = stuff.all_()
    kit.MT.update(mats)
    skin, _ = build.sculpt(0.0060)
    pad = gear.blanket(skin)
    made = []
    for n in (int(k) for k in only.split(",")):
        p = Pack(n, mats, skin, pad)
        p.hangs = {}
        MAKES[n](p)
        print(f"PACK {n} made {time.time() - t:.0f} s", flush=True)
        o, ps, part_of, uvs = bake.join(f"Pack{n}")
        dense = bake.dense(f"Pack{n}")
        skin.hide_render = pad.hide_render = True
        size = SIZES[n] // (2 if draft else 1)
        bake.unwrap(o, ps, part_of, uvs, size, [])
        bake.bake(o, ps, part_of, dense, size, textures, f"raccoon_pack{n}", draft)
        bpy.data.objects.remove(dense)
        pieces = []
        for kind, hang in p.hangs.items():
            d, part_of = build.cut(o, ps, part_of, kind, f"{kind}_L{n}")
            d.data.transform(Matrix.Translation(tuple(-hang)))
            d.location = tuple(hang)
            pieces.append(d)
        o.name = o.data.name = f"Pack_L{n}"
        for x in (o, *pieces, p.box):
            x.hide_render = True                                         # (it must not darken the next one)
            made.append(x)
        print(f"MESH Pack_L{n}", sum(len(x.data.polygons) for x in (o, *pieces)), "triangles; load", [round(v, 3) for v in p.box.dimensions], f"{time.time() - t:.0f} s", flush=True)
    bpy.data.objects.remove(skin)
    bpy.data.objects.remove(pad)
    for x in made:
        x.hide_render = x.name.startswith("Load")
    blend = next((a[6:] for a in args if a.startswith("blend=")), None)
    if blend:
        bpy.ops.wm.save_as_mainfile(filepath=blend)
    build.export(os.path.join(root, "Models", "Raccoon", "raccoon_pack.fbx"), made)
    print(f"DONE {time.time() - t:.0f} s")


if __name__ == "__main__":
    main()
