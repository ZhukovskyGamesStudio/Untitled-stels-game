"""Upholstery for the minibus's inside: cushions as dense grids pushed about by numbers (seams, pleats, the dents of who sat there, the folds round the
seams), and what is laid on them (piping, tape, webbing). Every cushion is a kit part: the dense shape and a game mesh collapsed from it."""
from contextlib import contextmanager

import bmesh
import bpy
import numpy as np
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree

from guards import kit

_P = np.random.default_rng(23).permutation(256)
_G = np.random.default_rng(24).normal(size=(256, 3))
_G /= np.linalg.norm(_G, axis=1)[:, None]


@contextmanager
def lying(layer):
    """What is made inside lies on other things: baked by itself, or each would show on the other where the game's coarser meshes cross."""
    k = len(kit.PARTS)
    yield
    for p in kit.PARTS[k:]:
        p.layer = layer


def noise(p, seed=0):
    """Smooth noise about -1..1 at the points (N, 3): one wave a unit."""
    p = np.asarray(p, float) + seed * 17.31
    i = np.floor(p).astype(int)
    f = p - i
    u = f * f * f * (f * (f * 6 - 15) + 10)
    out = np.zeros(len(p))
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                h = _P[(_P[(_P[(i[:, 0] + dx) & 255] + i[:, 1] + dy) & 255] + i[:, 2] + dz) & 255]
                w = (u[:, 0] if dx else 1 - u[:, 0]) * (u[:, 1] if dy else 1 - u[:, 1]) * (u[:, 2] if dz else 1 - u[:, 2])
                out += w * ((f - (dx, dy, dz)) * _G[h]).sum(1)
    return out * 1.5


def folds(p, seed=0):
    """Creases: sharp valleys between soft humps (0 in a valley … 1)."""
    return np.minimum(np.abs(noise(p, seed)) * 2.2, 1.0) ** 0.7


def step(a, b, v):
    t = np.clip((np.asarray(v, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bell(d, wide):
    return np.exp(-(np.asarray(d, float) / wide) ** 2)


def cushion(size, r, m, X, relief=None, tris=700, grid=0.004, shape=None, use=None, reach=0.012, bevel=0.0):
    """A rounded box of `size` about its middle, its face up (+z), stood in its place by X. `relief(p, n)`: how far each point of the plain box goes
    out along its normal; `shape(p)`: the box drawn out of square first; `use(p, n)`: how rubbed it is (0..1, the material's "use")."""
    half = np.array(size, float) / 2
    r = min(r, *(half - 1e-4))
    axis = [np.linspace(-h, h, max(3, int(round(2 * h / grid)) + 1)) for h in half]
    ps, fs, k = [], [], 0
    for a in range(3):
        b, c = (a + 1) % 3, (a + 2) % 3
        B, C = np.meshgrid(axis[b], axis[c], indexing="ij")
        for side in (-1, 1):
            q = np.empty((B.size, 3))
            q[:, a], q[:, b], q[:, c] = side * half[a], B.ravel(), C.ravel()
            n = np.arange(B.size).reshape(B.shape) + k
            f = np.stack([n[:-1, :-1], n[1:, :-1], n[1:, 1:], n[:-1, 1:]], -1).reshape(-1, 4)
            ps.append(q)
            fs.append(f if side > 0 else f[:, ::-1])
            k += B.size
    p, f = np.concatenate(ps), np.concatenate(fs)
    _, first, back = np.unique(np.round(p / 1e-6).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    p, f = p[first], back.reshape(-1)[f]
    core = np.clip(p, -(half - r), half - r)
    n = p - core
    n /= np.linalg.norm(n, axis=1)[:, None]
    p = core + n * r
    out = shape(p) if shape else p
    if relief:
        out = out + n * relief(p, n)[:, None]
    me = bpy.data.meshes.new(m)
    me.from_pydata(out.tolist(), [], f.tolist())
    me.attributes.new("use", "FLOAT", "POINT").data.foreach_set("value", np.clip(use(p, n), 0, 1) if use else np.zeros(len(p)))
    bm = bmesh.new()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    part = kit.put(bm, m, X, bevel, ang=60, lo=max(24, int(tris * kit.STATE.detail)))
    part.reach = reach
    return part


class Skin:
    """The surface of a dense part: where something laid on it comes to lie."""

    def __init__(self, *parts):
        bm = bmesh.new()
        for p in parts:
            bm.from_mesh(p.hi.data)
        self.tree = BVHTree.FromBMesh(bm)
        bm.free()

    def drop(self, p, way, far=0.5):
        """The point first met from p along `way`, and the surface's normal there."""
        way = V(way).normalized()
        at, n, _, _ = self.tree.ray_cast(V(p), way, far)
        if at is None:
            at, n, _, _ = self.tree.find_nearest(V(p))
        return at, (-n if n.dot(way) > 0 else n)


def piping(skin, pts, way, r=0.0042, m="piping", sunk=0.25, closed=False, lo=True):
    """A cord sewn along a line: the points let down `way` onto the surface."""
    path = []
    for p in pts:
        at, n = skin.drop(p, way)
        path.append(at + n * r * (1 - 2 * sunk))
    path = smooth(path, closed, 2)
    return kit.wire([path], m, r, res=3, cyc=closed, lo=lo, tol=0.0025)


def smooth(path, closed=False, turns=1):
    path = [V(p) for p in path]
    n = len(path)
    for _ in range(turns):
        path = [p if not closed and k in (0, n - 1) else (path[k - 1] + p * 2 + path[(k + 1) % n]) / 4 for k, p in enumerate(path)]
    return path


def band(skin, line, wide, way, m, off=0.0009, thick=0.0008, across=None, lo=False, ripple=0.0, tear=0.0, seed=1, step_=0.006):
    """A strip let down `way` onto a surface along the line (tape, webbing): it bridges the narrow grooves. `tear`: how ragged its ends are."""
    line = [V(p) for p in line]
    long = [0.0]
    for a, b in zip(line, line[1:]):
        long.append(long[-1] + (b - a).length)
    nu, nv = max(2, int(long[-1] / step_)), max(2, int(wide / step_))

    def spot(s):
        for a, b, x, y in zip(line, line[1:], long, long[1:]):
            if s <= y + 1e-9:
                return a.lerp(b, (s - x) / (y - x)), (b - a).normalized()
        return line[-1], (line[-1] - line[-2]).normalized()
    grid, up = [], []
    for i in range(nu + 1):
        s = long[-1] * i / nu
        row, nrm = [], []
        for j in range(nv + 1):
            e = 0.0
            if tear and i in (0, nu):
                e = tear * (noise([(j * 0.9, 0, 0)], seed)[0] + 0.5) * (1 if i == 0 else -1)
            p, d = spot(s + e)
            side = V(across) if across else d.cross(V(way)).normalized()
            at, n = skin.drop(p + side * wide * (j / nv - 0.5), way)
            row.append(at)
            nrm.append(n)
        grid.append(row)
        up.append(nrm)
    for _ in range(3):                                            # (stiffer than what it lies on)
        new = [list(r) for r in grid]
        for i in range(1, nu):
            for j in range(1, nv):
                mid = (grid[i - 1][j] + grid[i + 1][j] + grid[i][j - 1] + grid[i][j + 1]) / 4
                if (mid - grid[i][j]).dot(up[i][j]) > 0:
                    new[i][j] = mid
        grid = new
    def at(u, v):
        i, j = min(nu, int(round(u * nu))), min(nv, int(round(v * nv)))
        h = off + (ripple * noise([(i * 0.7, j * 0.35, 3)], seed)[0] if ripple else 0.0)
        return grid[i][j] + up[i][j] * max(h, 0.0004)
    # (kit.surf gives its thickness inwards: the grid's normal has to look out)
    n = (at(1 / nu, 0) - at(0, 0)).cross(at(0, 1 / nv) - at(0, 0))
    flip = n.dot(up[0][0]) < 0
    return kit.surf((lambda u, v: at(u, 1 - v)) if flip else at, nu, nv, thick, m, bevel=0.0, lo=lo)
