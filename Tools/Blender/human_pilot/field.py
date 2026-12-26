"""The figure (humanlib/figure.py) as a volume: how far any point is from his skin, read out of a grid — so that a garment's
cut can be written as a field round his own body and not round the mannequin's, and as fine as cloth needs it."""
import functools
import os
import sys

import numpy as np
import openvdb as vdb

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from humanlib import figure  # noqa: E402

STEP = 0.005
LO, HI = np.array((-0.66, -0.30, -0.06)), np.array((0.66, 0.30, 1.92))


class Volume:
    """A dense grid of values with trilinear reading; outside it, the edge's values."""

    def __init__(self, a, lo=LO, step=STEP):
        self.a, self.lo, self.step = a.astype(np.float32), np.asarray(lo, float), step

    def __call__(self, p):
        p = np.asarray(p, float)
        q = (p.reshape(-1, 3) - self.lo) / self.step
        top = np.array(self.a.shape) - 1.001
        q = np.clip(q, 0, top)
        i = q.astype(int)
        f = q - i
        out = 0.0
        for c in range(8):
            b = np.array((c & 1, c >> 1 & 1, c >> 2 & 1))
            w = np.prod(np.where(b, f, 1 - f), axis=1)
            j = i + b
            out = out + w * self.a[j[:, 0], j[:, 1], j[:, 2]]
        return out.reshape(p.shape[:-1])

    def points(self):
        g = [self.lo[k] + self.step * np.arange(self.a.shape[k]) for k in range(3)]
        return np.stack(np.meshgrid(*g, indexing="ij"), -1)

    def blurred(self, sigma):
        """Smoothed over `sigma` metres: the folds between muscles, fingers and toes go, the masses stay."""
        s = sigma / self.step
        r = int(3 * s + 1)
        k = np.exp(-0.5 * (np.arange(-r, r + 1) / s) ** 2)
        k /= k.sum()
        a = self.a
        for axis in range(3):
            pad = [(r, r) if x == axis else (0, 0) for x in range(3)]
            b = np.moveaxis(np.pad(a, pad, mode="edge"), axis, -1)
            n = a.shape[axis]
            out = np.zeros(b.shape[:-1] + (n,), np.float32)
            for i, w in enumerate(k):
                out += w * b[..., i:i + n]
            a = np.moveaxis(out, -1, axis)
        return Volume(a, self.lo, self.step)

    def grad(self, p, e=0.003):
        p = np.asarray(p, float)
        g = np.stack([self(p + d) - self(p - d) for d in np.eye(3) * e], -1)
        return g / np.maximum(np.linalg.norm(g, axis=-1, keepdims=True), 1e-9)


def of_mesh(x, tris, reach=0.10, lo=LO, hi=HI, step=STEP):
    """The signed distance to closed triangles (negative inside), out to `reach` metres."""
    t = vdb.createLinearTransform(voxelSize=step)
    g = vdb.FloatGrid.createLevelSetFromPolygons(np.asarray(x, np.float64), triangles=np.asarray(tris, np.uint32), transform=t, halfWidth=reach / step)
    a0 = np.round(np.asarray(lo) / step).astype(int)
    a1 = np.round(np.asarray(hi) / step).astype(int)
    a = np.empty(tuple(a1 - a0 + 1), np.float32)
    g.copyToArray(a, ijk=tuple(int(v) for v in a0))
    return Volume(a, a0 * step, step)


def figure_triangles(parts):
    s = figure.source()
    out = []
    for f in s["faces"]:
        if s["part"][f[0]] in parts:
            out += [(f[0], f[k], f[k + 1]) for k in range(1, len(f) - 1)]
    return s["x"], np.array(out)


@functools.lru_cache(None)
def body():
    """The bare figure without his hair."""
    x, t = figure_triangles(figure.SKIN + figure.LEGS + figure.MOUTH + figure.FLY + figure.EYES + figure.TONGUE)
    return of_mesh(x, t)


def around(p):
    """The convex outline of points on a plane: (points on its edges, their outward normals)."""
    p = p[np.lexsort((p[:, 1], p[:, 0]))]
    def chain(q):
        out = []
        for v in q:
            while len(out) > 1 and np.cross(out[-1] - out[-2], v - out[-2]) <= 0:
                out.pop()
            out.append(v)
        return out[:-1]
    h = np.array(chain(p) + chain(p[::-1]))
    e = np.roll(h, -1, 0) - h
    n = np.stack([e[:, 1], -e[:, 0]], 1)
    return h, n / np.linalg.norm(n, axis=1, keepdims=True)


@functools.lru_cache(None)
def spanned(low=0.30, top=1.44, slack=0.002):
    """The figure with his hollows bridged, as cloth bridges them: from shoulder blade to shoulder blade, from thigh to thigh. Hung on the
    bare one a top lay down in his spine two centimetres deep, and a coat's skirts in between his legs."""
    b = body()
    a, (nx, ny, nz) = b.a.copy(), b.a.shape
    x, y = np.meshgrid(b.lo[0] + b.step * np.arange(nx), b.lo[1] + b.step * np.arange(ny), indexing="ij")
    for k in range(nz):
        z = b.lo[2] + b.step * k
        in_ = (b.a[:, :, k] < 0) & (np.abs(x) < np.interp(z, (1.26, 1.36), (0.215, 0.165)))        # (not his arms)
        if low < z < top and in_.sum() > 8:
            h, n = around(np.stack([x[in_], y[in_]], 1))
            d = np.max([(x - p[0]) * m[0] + (y - p[1]) * m[1] for p, m in zip(h, n)], 0)
            ease = np.interp(z, (low, low + 0.06, top - 0.07, top), (0.10, 0, 0, 0.10))
            a[:, :, k] = np.minimum(a[:, :, k], d + slack + ease)
    return Volume(a, b.lo, b.step).blurred(0.003)
