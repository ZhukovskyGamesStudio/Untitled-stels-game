"""The character editor's sliders on a finished game mesh: shape keys, each the warp of space of humanlib/shape.py read at its
vertices — skin, cloth and hair read the same warp, so what lies on the body goes with it."""
import numpy as np

import sew
from humanlib import shape

LEAST = 0.0003                  # a shape that moves nothing further than this is not made, metres
FAINT = 0.00015                 # and a point that it moves less than this stays: nobody sees it, and a third of the hair's files was such points


def add_shapes(o, about=None, hang=None, rides=None, way=None):
    """`about`: where each vertex reads the warp instead of at itself (a stiff thing goes whole with one point of it); `hang`:
    how freely cloth hangs there, 0–1 by vertex: under a belly it falls from the fullest line instead of following the body in; `rides`:
    how far a vertex goes with one stiff thing hung on the clothes instead, 0–1, that thing's own way with every slider in `way`
    ({slider: [x, y, z]}, tailor.stiff)."""
    x = sew.points(o)
    o.shape_key_add(name="Basis", from_mix=False)
    made = 0
    at = x if about is None else about
    shapes = shape.offsets(at)
    if hang is not None and np.max(hang) > 0:
        shapes = hung(at, shapes, np.asarray(hang, float))
    for name, off in shapes.items():
        if rides is not None:
            own, r = off, np.asarray(rides, float)
            off = off + (np.array(way.get(name, (0, 0, 0))) - off) * r[:, None]
            off[:, 1] = np.where(r < 1, np.minimum(off[:, 1], own[:, 1]), off[:, 1])      # (a strap going along no further in than the cloth under it)
        far = np.linalg.norm(off, axis=1)
        if far.max() >= LEAST:
            o.shape_key_add(name=name, from_mix=False).data.foreach_set("co", (x + off * (far >= FAINT)[:, None]).astype(np.float32).ravel())
            made += 1
    return made


def hung(x, shapes, free, top=1.36, every=0.02, back=0.18):
    """What bulges higher up carries the cloth below it: at every point the most any point straight above it goes out, less
    `back` metres a metre further down."""
    out_ = x * (1, 1, 0) - (0, 0.005, 0)
    out_ /= np.maximum(np.linalg.norm(out_, axis=1, keepdims=True), 1e-6)
    some = np.nonzero(free > 0)[0]
    best = {n: (off[some] * out_[some]).sum(1) for n, off in shapes.items()}
    own = {n: b.copy() for n, b in best.items()}
    for k in range(1, int((top - x[some, 2].min()) / every) + 1):
        p = x[some] + (0, 0, k * every)
        under = p[:, 2] < top
        if not under.any():
            break
        for n, off in shape.offsets(p[under]).items():
            best[n][under] = np.maximum(best[n][under], (off * out_[some][under]).sum(1) - back * k * every)
    done = {}
    for n, off in shapes.items():
        off = off.copy()
        off[some] += out_[some] * (np.maximum(best[n] - np.maximum(own[n], 0), 0) * (best[n] > 0) * free[some])[:, None]
        done[n] = off
    return done
