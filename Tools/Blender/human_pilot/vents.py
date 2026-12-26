"""A long coat opened below the waist, in front and behind: closed all round, a stepping thigh drew its skirts into a wall between
the legs and came out through it. Each side goes with its own leg, one edge lies over the other."""
import bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import game
import sew
from maths import step

LAP, OVER = 0.010, 0.0065                      # how far the outer edge (his right side's) reaches over the other, how far it stands off it
APART = 0.030                                  # from its edges on the cloth is weighed at least this far from the middle


def part(o, P):
    """Cuts the hung cloth open along P.PARTS ((front: x, up to which height), (back: …), as cut). "flap": −1 his right side below, 1 his
    left. Returns where the edges hang, front and back: (heights, x), from the hem up."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    cut, was = bm.verts.layers.float_vector["cut"], bm.verts.layers.float_vector.new("was")
    for v in bm.verts:
        v[was] = v.co
    edges = []
    for back, (x, top) in enumerate(P.PARTS):
        bm.verts.index_update()
        c = P(np.array([v[cut][:] for v in bm.verts]))
        here = ((c.side > 0) == bool(back)) & ~c.sleeve & (c.z < top) & (np.abs(c.x - x) < 0.04)
        for v in bm.verts:                                               # (flat across the line: a plane cuts it, all that is on the points is shared out)
            v.co.x = v[cut][0] - x
        some = [f for f in bm.faces if all(here[v.index] for v in f.verts)]
        geom = some + list({e for f in some for e in f.edges}) + list({v for f in some for v in f.verts})
        line = [e for e in bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-4, plane_co=(0, 0, 0), plane_no=(1, 0, 0))["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
        found = sorted({(round(v[was][2], 5), v[was][0]) for e in line for v in e.verts})
        edges.append(np.array(found).T)
        bmesh.ops.split_edges(bm, edges=line)
    for v in bm.verts:
        v.co = v[was]
    bm.verts.layers.float_vector.remove(was)
    bm.verts.index_update()
    cut = bm.verts.layers.float_vector["cut"]
    f = list(bm.faces)
    c = P(np.array([np.mean([v[cut][:] for v in q.verts], 0) for q in f]))
    (x, top), (x_, top_) = P.PARTS
    side = np.where(c.sleeve | (c.z > np.where(c.side > 0, top_, top)), 0.0, np.sign(c.x - np.where(c.side > 0, x_, x)))
    total, many = np.zeros(len(bm.verts)), np.zeros(len(bm.verts))
    for q, s in zip(f, side):
        for v in q.verts:
            total[v.index] += s
            many[v.index] += 1
    bm.to_mesh(o.data)
    bm.free()
    sew.keep(o, "flap", total / np.maximum(many, 1))
    return edges


def lap(o, edges):
    """The outer edge drawn over the other one, front and back: less and less towards the opening's top and away from the edge. Where the
    other side rises beside its edge (a fold) it stands off by as much more: it went under there, and the two through each other."""
    x, flap, inner = sew.points(o), game.number(o, "flap"), game.number(o, "inner")
    other = [tuple(p.vertices) for p in o.data.polygons if all(flap[i] > 0.5 and inner[i] < 0.5 for i in p.vertices)]
    tree = BVHTree.FromPolygons([tuple(v) for v in x], other)
    for (z, at), front in zip(edges, (True, False)):
        s = -1 if front else 1
        high = np.linspace(z[0] + 0.004, z[-1] - 0.002, 40)
        met = [[tree.ray_cast(Vector((np.interp(h, z, at) + d, 0.6 * s, h)), Vector((0, -s, 0)))[0] for d in (0.0015, LAP)] for h in high]
        rise = np.array([max(s * (b[1] - a[1]), 0) if a and b else 0 for a, b in met])
        for _ in range(4):
            rise[1:-1] = 0.5 * rise[1:-1] + 0.25 * (rise[2:] + rise[:-2])
        t = np.interp(x[:, 2], z, at) - x[:, 0]                          # (from the edge into its own side)
        on = (flap < -0.5) & ((x[:, 1] < 0) == front) & (t > -0.01) & (x[:, 2] < z[-1])
        near, below = on * (1 - step(t, 0.012, 0.060)), z[-1] - x[:, 2]
        x[:, 0] += LAP * near * step(below, 0.02, 0.08)
        x[:, 1] += s * near * step(below, 0.0, 0.03) * (OVER + np.interp(x[:, 2], high, rise) * step(below, 0.02, 0.08))
    o.data.vertices.foreach_set("co", x.astype(np.float32).ravel())
    o.data.update()


def own_leg(at, flap, c):
    """Where the skirts are weighed: each side on its own side of the middle, wherever its edge hangs."""
    (_, top), (_, top_) = c.PARTS
    off = APART * step(np.where(c.side > 0, top_, top) - c.z, 0.0, 0.08)
    at = at.copy()
    at[:, 0] = np.where(flap < -0.5, np.minimum(at[:, 0], -off), np.where(flap > 0.5, np.maximum(at[:, 0], off), at[:, 0]))
    return at
