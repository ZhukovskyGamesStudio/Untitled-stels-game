"""A game mesh's maps worked out texel by texel (system Python: numpy, scipy, Pillow). A Sheet is what game.write left: every texel
knows its place on the mesh, its tangent frame and its own point of the dense mesh; a material adds colour, smoothness and a
relief in metres, and `save` writes the three maps the game reads:

  <name>_base    colour, sRGB, crevices a little darkened          <name>_normal  tangent space, OpenGL (+Y up)
  <name>_mask    R metal, G occlusion, A smoothness                 (the guards' own packing)"""
import os

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

from maths import step, unit


def to_linear(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055)


def hexed(s):
    """"8a5b2c" → linear."""
    return to_linear(np.array([int(s[i:i + 2], 16) for i in (0, 2, 4)]) / 255)


_grids = {}


def noise(p, size, seed, octaves=3, rough=0.5):
    """Smooth noise at points (n, 2 or 3), about −1 … 1, features `size` metres large (a number or one per axis)."""
    p = np.asarray(p, np.float32) / np.asarray(size, np.float32)
    n = p.shape[1]
    side = 256 if n == 2 else 48
    if (seed, n) not in _grids:
        _grids[seed, n] = np.random.default_rng(seed).normal(size=(side,) * n).astype(np.float32)
    out, k, total = np.zeros(len(p), np.float32), 1.0, 0.0
    for o in range(octaves):
        q = p * 2 ** o + 17.3 * o
        i = np.floor(q)
        f = q - i
        q = (i + f * f * (3 - 2 * f)) % side
        out += k * ndimage.map_coordinates(_grids[seed, n], q.T, order=1, mode="grid-wrap", prefilter=False)
        total += k * k
        k *= rough
    return np.clip(out / np.sqrt(total) / 1.3, -1.6, 1.6).astype(float)


def dots(p, every, radius, seed, share=1.0):
    """Scattered round dots at points (n, 2 or 3), about one per `every` metres: (1 in a dot's middle … 0 at its edge, a number of its own)."""
    p = np.asarray(p, float)
    n = p.shape[1]
    side = 128 if n == 2 else 32
    table = np.random.default_rng(seed).random((side,) * n + (n + 3,))
    cell = np.floor(p / every).astype(int)
    best, own = np.zeros(len(p)), np.zeros(len(p))
    for step_ in np.ndindex(*(3,) * n):
        c = cell + np.array(step_) - 1
        r = table[tuple((c % side).T)]
        rad = radius * (0.5 + r[:, n])
        v = np.clip(1 - np.linalg.norm(p - (c + r[:, :n]) * every, axis=1) / rad, 0, 1) * (r[:, n + 1] < share)
        own = np.where(v > best, r[:, n + 2], own)
        best = np.maximum(best, v)
    return best, own


def stitches(d, run, at, length=0.0034, gap=0.0011, width=0.0007):
    """A row of stitches `at` metres beside a line: `d` the distance from it, `run` along it. 0–1."""
    on = ((run / (length + gap)) % 1) * (length + gap)
    across = 1 - step(np.abs(d - at), width * 0.55, width * 1.25)
    along = step(on, 0, 0.0005) * (1 - step(on, length - 0.0005, length))
    return across * along


class Sheet:
    def __init__(self, path, size, near=8):
        d = path if isinstance(path, dict) else np.load(path)                 # (a file tailor.py wrote, or its arrays)
        self.size, self.layout = size, str(d["layout"]) if "layout" in d else ""
        uv, co = d["uv"].astype(float), d["co"].astype(float)
        self.which, w = self._raster(uv, size)
        self.on = self.which >= 0
        t = self.which[self.on]
        self.tri, self.w = t, w[self.on]                                       # each texel's triangle and its place on it
        w = self.w
        mix = lambda a: np.einsum("ij,ij...->i...", w, a[t].astype(float))
        self.co, self.N = mix(co), unit(mix(d["normal"]))
        T = mix(d["tangent"])
        self.T = unit(T - self.N * (T * self.N).sum(1, keepdims=True))
        self.B = np.cross(self.N, self.T) * d["sign"][t][:, None]
        self.cut = mix(d["cut"]) if "cut" in d else self.co
        self.round = {int(k): float(length) for k, length in d["rings"]} if "rings" in d else {}          # (how long a closed ring of a piece is)
        self.inner = mix(d["inner"]) if "inner" in d else np.zeros(len(t))
        self.piece = np.round(d["piece"][t].mean(1)).astype(int) if "piece" in d else np.zeros(len(t), int)
        area3 = np.linalg.norm(np.cross(co[:, 1] - co[:, 0], co[:, 2] - co[:, 0]), axis=1)
        e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
        area2 = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]) * size * size
        texel = np.sqrt(area3 / np.maximum(area2, 1e-9))
        self.texel = np.clip(texel, 0, np.percentile(texel, 98))[t]                           # metres a texel is wide
        # the dense mesh's own point under each texel: the nearest one, of the same piece and side, cut from about the same place
        # (a fold's two layers lie a millimetre apart, but were cut a hand from one another)
        hn, hx, hc = (d[k].astype(float) for k in ("hi_normal", "hi_co", "hi_cut"))
        cloth = str(d["key"]) == "cut"
        key = lambda x, c, i, k, n: np.concatenate([x, c * 0.3 if cloth else n * 0.004, i[:, None] * 0.05, k[:, None] * 3.0], 1)
        tree = cKDTree(key(hx, hc, d["hi_inner"].round().astype(float), d["hi_piece"].astype(float), hn))
        r, i = tree.query(key(self.co, self.cut, np.round(self.inner), self.piece.astype(float), self.N), k=near, workers=-1)
        k = 1 / np.maximum(r, 1e-6) ** 2
        k /= k.sum(1, keepdims=True)
        read = lambda a: np.einsum("ij,ij...->i...", k, a[i].astype(float))
        self.n = unit(read(hn))
        self.ao, self.crest = read(d["hi_ao"]), read(d["hi_crest"])
        self.far = r[:, 0]
        self.cut = self._even(hx, hc, i[:, :6], r[:, :6])                      # where exactly it was cut
        self.on_it = self._even(hx, hx, i[:, :6], r[:, :6])                    # … and lies
        n = len(t)
        self.colour, self.smooth, self.metal, self.height = np.zeros((n, 3)), np.full(n, 0.2), np.zeros(n), np.zeros(n)
        print(f"SHEET {os.path.basename(path) if isinstance(path, str) else 'arrays'}: {self.on.mean():.0%} covered, {1000 * np.median(self.texel):.2f} mm a texel, dense point within {1000 * np.percentile(self.far, 95):.1f} mm")

    def _even(self, x, values, i, r, step_=400000):
        """Values at the texels by a plane laid through the nearest dense points' (their mean alone would wobble a straight line)."""
        out = np.empty((len(i), values.shape[1]))
        for a in range(0, len(i), step_):
            b = slice(a, a + step_)
            d = x[i[b]] - self.co[b][:, None]
            q = np.stack([np.ones(d.shape[:2]), np.einsum("ijk,ik->ij", d, self.T[b]) * 300, np.einsum("ijk,ik->ij", d, self.B[b]) * 300], -1)
            w = np.exp(-(r[b] / np.maximum(r[b][:, -1:], 1e-6)) ** 2)
            m = np.einsum("ij,ijk,ijl->ikl", w, q, q) + np.diag((1e-6, 1e-2, 1e-2))
            v = np.einsum("ij,ijk,ijl->ikl", w, q, values[i[b]])
            out[b] = np.linalg.solve(m, v)[:, 0]
        return out

    @staticmethod
    def _raster(uv, size):
        which = np.full((size, size), -1, np.int32)
        weight = np.zeros((size, size, 3), np.float32)
        px = np.stack([uv[..., 0] * size, (1 - uv[..., 1]) * size], -1)
        for grow in (0.75, 0.0):                                             # (first a texel's width round every triangle, then the triangles)
            for i, t in enumerate(px):
                x0, y0 = np.maximum(np.floor(t.min(0) - 1), 0).astype(int)
                x1, y1 = np.minimum(np.ceil(t.max(0) + 1), size).astype(int)
                d = (t[1, 0] - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[1, 1] - t[0, 1]) * (t[2, 0] - t[0, 0])
                if abs(d) < 1e-9 or x1 <= x0 or y1 <= y0:
                    continue
                gx, gy = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
                b = ((gx - t[0, 0]) * (t[2, 1] - t[0, 1]) - (gy - t[0, 1]) * (t[2, 0] - t[0, 0])) / d
                c = ((t[1, 0] - t[0, 0]) * (gy - t[0, 1]) - (t[1, 1] - t[0, 1]) * (gx - t[0, 0])) / d
                e = np.linalg.norm(t - np.roll(t, 1, 0), axis=1).max() / abs(d) * grow
                k = (b >= -e - 1e-6) & (c >= -e - 1e-6) & (b + c <= 1 + e + 1e-6)
                yy, xx = np.nonzero(k)
                which[y0 + yy, x0 + xx] = i
                weight[y0 + yy, x0 + xx] = np.stack([1 - b[k] - c[k], b[k], c[k]], 1)
        return which, weight

    # --- laying colours

    def paint(self, where, colour, smooth=None, metal=None):
        """Lays a colour over: `where` 0–1 per texel."""
        w = np.clip(where, 0, 1)
        self.colour += (np.asarray(colour) - self.colour) * w[:, None]
        if smooth is not None:
            self.smooth += (smooth - self.smooth) * w
        if metal is not None:
            self.metal += (metal - self.metal) * w

    def shade(self, k):
        self.colour *= np.asarray(k)[:, None] if np.ndim(k) == 1 else k

    # --- images

    def image(self, values, fill="near"):
        a = np.zeros((self.size, self.size) + np.shape(values)[1:], np.float32)
        a[self.on] = values
        if fill == "near":
            a = a[self._near()]
        return a

    def _near(self):
        if not hasattr(self, "_filled"):
            _, i = ndimage.distance_transform_edt(~self.on, return_indices=True)
            self._filled = tuple(i)
        return self._filled

    def blurred(self, values, metres):
        """Evened over the surface (within an island)."""
        s = metres / np.median(self.texel)
        a, w = np.zeros((2, self.size, self.size), np.float32)
        a[self.on], w[self.on] = values, 1
        return (ndimage.gaussian_filter(a, s)[self.on] / np.maximum(ndimage.gaussian_filter(w, s)[self.on], 1e-3))

    def save(self, folder, name, dark=0.4):
        h = self.image(self.height)
        gy, gx = np.gradient(h)
        gx, gy = gx[self.on] / self.texel, gy[self.on] / self.texel
        b = np.stack([(self.n * self.T).sum(1), (self.n * self.B).sum(1), (self.n * self.N).sum(1)], 1)
        z = np.maximum(b[:, 2], 0.25)
        n = unit(np.stack([b[:, 0] / z - gx, b[:, 1] / z + gy, np.ones(len(z))], 1))
        ao = np.clip(self.ao, 0, 1)
        colour = self.colour * (1 - dark + dark * ao[:, None] ** 0.8)
        base, normal = self.image(to_srgb(colour)), self.image(n * 0.5 + 0.5)
        mask = self.image(np.stack([self.metal, ao, np.zeros(len(ao)), np.clip(self.smooth, 0.02, 0.95)], 1))
        os.makedirs(folder, exist_ok=True)
        for kind, a in (("base", base), ("normal", normal), ("mask", mask)):
            Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, f"{name}_{kind}.png"))
        with open(os.path.join(folder, name + ".layout"), "w") as out:                   # (the mesh these maps fit: pack.py asks)
            out.write(self.layout)
        print("SAVED", name)
