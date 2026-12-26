"""From the head everything on it was made for to the pilot's: his skull is 1–2 cm narrower and shorter behind. What hugs a head —
the sculpted hairstyles, the hats, the head torch — keeps its height over the scalp: it moves in or out from the skull's middle by
as much as the skull itself does there."""
import os

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from maths import step, unit

MIDDLE = np.array((0.0, 0.004, 1.690))
ROUND, UP = 72, 37                       # directions looked in: round the head, from under it to its top
FULL, GONE = 0.035, 0.110                # what hangs farther off the scalp than the first follows it less, past the second by half, metres


def save(folder, base):
    """<folder>/_head.npz: the skin of the head the forms were fitted to, out of its human_base.fbx."""
    had = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=base, use_anim=False)
    o = next(q for q in bpy.data.objects if q not in had and q.name.startswith("AccentHead"))
    m = np.array(o.matrix_world)
    x = np.array([v.co[:] for v in o.data.vertices]) @ m[:3, :3].T + m[:3, 3]
    o.data.calc_loop_triangles()
    t = np.array([tuple(q.vertices) for q in o.data.loop_triangles])
    keep = x[t][:, :, 2].min(1) > 1.45
    np.savez_compressed(os.path.join(folder, "_head.npz"), v=x.astype(np.float32), t=t[keep].astype(np.int32))
    for q in [q for q in bpy.data.objects if q not in had]:
        bpy.data.objects.remove(q, do_unlink=True)


class Refit:
    def __init__(self, folder, head):
        """`head`: hair.Head of the pilot's skin; `folder`: where _head.npz lies."""
        d = np.load(os.path.join(folder, "_head.npz"))
        was = BVHTree.FromPolygons([tuple(p) for p in d["v"]], [tuple(int(i) for i in f) for f in d["t"]])
        az, el = np.meshgrid(np.linspace(0, 2 * np.pi, ROUND, endpoint=False), np.linspace(-np.pi / 2, np.pi / 2, UP))
        way = np.stack([np.sin(az) * np.cos(el), -np.cos(az) * np.cos(el), np.sin(el)], -1)
        r = np.zeros((2, UP, ROUND))
        for k, tree in enumerate((was, head.tree)):
            for i in np.ndindex(UP, ROUND):
                hit = tree.ray_cast(Vector(MIDDLE + way[i] * 0.4), Vector(-way[i]), 0.4)[3]
                r[k][i] = np.nan if hit is None else 0.4 - hit
        move = np.where(np.isfinite(r[0] - r[1]), r[1] - r[0], 0)
        move = np.clip(move, -0.026, 0.006) * step(el, -0.75, -0.35)             # (under the jaw and the skull it is neck: his own)
        self.high = np.where(np.isfinite(r[1]), r[1], 0.09)
        for _ in range(14):                                                     # (ears, brows and the nose do not move a hat)
            wide = np.concatenate([move[:1], move, move[-1:]])
            move = 0.4 * move + 0.15 * (np.roll(move, 1, 1) + np.roll(move, -1, 1) + wide[:-2] + wide[2:])
        self.move = move
        self.high = self.high + 0

    def _at(self, table, p):
        d = unit(p - MIDDLE)
        a = (np.arctan2(d[:, 0], -d[:, 1]) % (2 * np.pi)) / (2 * np.pi) * ROUND
        e = (np.arcsin(np.clip(d[:, 2], -1, 1)) / np.pi + 0.5) * (UP - 1)
        i, j = np.floor(a).astype(int), np.minimum(np.floor(e).astype(int), UP - 2)
        s, t = a - i, e - j
        return (table[j, i % ROUND] * (1 - s) + table[j, (i + 1) % ROUND] * s) * (1 - t) + (table[j + 1, i % ROUND] * (1 - s) + table[j + 1, (i + 1) % ROUND] * s) * t

    def __call__(self, p):
        p = np.asarray(p, float)
        far = np.linalg.norm(p - MIDDLE, axis=1) - self._at(self.high, p)
        return p + unit(p - MIDDLE) * (self._at(self.move, p) * (1 - 0.5 * step(far, FULL, GONE)))[:, None]
