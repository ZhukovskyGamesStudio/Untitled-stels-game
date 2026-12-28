"""The pilot's headphones: an old closed studio pair, carried through a year of ruins — plastic scuffed grey, the pads'
leather peeling, the band sewn from a belt, a turn of coloured tape where it broke.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/headphones.py -- <trial folder>
Writes <trial>/headphones.npz (for paint.py) and items/headphones.blend. The fields below are plain numpy: paint.py
reads the same ones."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
from humanlib import sdf  # noqa: E402
from maths import bump, step  # noqa: E402

CUP = np.array((0.0, 0.010, 1.6480))                    # the ear's middle, in the plane of the cup
LEAN = 0.16                                             # the cup leans back with the ear
BASE_Z, TOP_Z, HALF, BAND_Y = 1.690, 1.8020, 0.1040, 0.004
TRIS = dict(shell=560, cushion=460, yoke=360, band=470, tape=130)


def cup(p):
    """(how far outside the cup's outline, along the head's side; the angle round it; metres out from the head's middle)."""
    y, z = p[..., 1] - CUP[1], p[..., 2] - CUP[2]
    u, v = y * np.cos(LEAN) + z * np.sin(LEAN) * -1, y * np.sin(LEAN) + z * np.cos(LEAN)
    e = (np.abs(u / 0.0365) ** 2.35 + np.abs(v / 0.0455) ** 2.35) ** (1 / 2.35)
    return (e - 1) * 0.040, np.arctan2(v, u), np.abs(p[..., 0])


def shell(p):
    d, a, x = cup(p)
    x = x - 0.0035 * np.sin(np.clip((p[..., 2] - CUP[2]) / 0.045, -1, 1))            # (the top a little farther out: the head widens)
    body = sdf.smax(d + 0.0010, np.abs(x - 0.0990) - 0.0120, 0.0055)
    face = step(x, 0.1045, 0.1075)
    body = body - 0.0012 * face * (1 - step(d, -0.0125, -0.0105))                       # (the plate stands a little proud)
    return body + 0.0016 * bump(x - 0.0952, 0.0016) * step(d, -0.006, -0.002)           # (where its halves meet)


def cushion(p):
    d, a, x = cup(p)
    fold = 0.00055 * np.sin(a * 31 + 2.2 * np.sin(a * 5)) + 0.00035 * np.sin(a * 53 + 1.3)
    q = np.stack([(d + 0.0115) / 0.0122, (x - 0.0792) / 0.0100], -1)
    ring = ((np.abs(q) ** 2.3).sum(-1) ** (1 / 2.3) - 1) * 0.0105
    return ring + fold * (0.4 + 0.6 * step(np.abs(d + 0.0115), 0.004, 0.011)) + 0.0010 * bump(x - 0.0855, 0.0010)


def arc(p):
    """The band's line over the head: (how far outside it, the angle along it: 0 at his left ear … π, y from its middle)."""
    x, z = p[..., 0], p[..., 2] - BASE_Z
    t = np.arctan2(z / (TOP_Z - BASE_Z), x / HALF)
    k = 2.25
    r = np.hypot(x, z)
    c, s = np.abs(x) / HALF, np.maximum(z, 0) / (TOP_Z - BASE_Z)
    e = (c ** k + s ** k) ** (1 / k)
    return r * (1 - 1 / np.maximum(e, 1e-6)), t, p[..., 1] - BAND_Y - 0.010 * np.clip(z / (TOP_Z - BASE_Z), 0, 1) * 0.4


def band(p):
    d, t, y = arc(p)
    up = np.sin(np.clip(t, 0, np.pi))
    half = 0.0100 + 0.0065 * step(up, 0.35, 0.75)
    thick = 0.0032 + 0.0026 * step(up, 0.45, 0.85)
    edge = np.abs(y) - half
    body = sdf.smax(np.abs(d) - thick, edge, 0.0035)
    body = body + 0.0007 * bump(edge + 0.0032, 0.0009)                                    # (the seam that holds the pad)
    quilt = bump(((t * HALF * 1.1) % 0.021) - 0.0105, 0.0016) * (d < 0) * step(up, 0.6, 0.85)
    ends = 0.0016 * bump(up - 0.42, 0.012)
    return sdf.smax(body + 0.0012 * quilt + ends, 0.30 - np.where(p[..., 2] > BASE_Z, up, 0), 0.002)


def yoke(p):
    """The steel: a strap out of the band's end, a fork round the cup, its two pivots."""
    d, a, x = cup(p)
    da, t, y = arc(p)
    up = np.where(p[..., 2] > BASE_Z, np.sin(np.clip(t, 0, np.pi)), 0)
    strap = sdf.smax(sdf.smax(np.abs(da + 0.0008) - 0.0014, np.abs(y) - 0.0062, 0.0008), sdf.smax(up - 0.48, 1.6935 - p[..., 2], 0.001), 0.001)
    fork = sdf.smax(sdf.smax(np.abs(d - 0.0046) - 0.0019, np.abs(x - 0.1005 - 0.0015 * step(p[..., 2], 1.67, 1.70)) - 0.0042, 0.0012), -0.012 - (p[..., 2] - CUP[2]), 0.002)
    pin = np.stack([np.zeros_like(x), np.abs(p[..., 1] - CUP[1]) - 0.0375, p[..., 2] - CUP[2] + 0.0045], -1)
    pivot = sdf.smax(np.hypot(pin[..., 2], x - 0.1005) - 0.0062, np.abs(pin[..., 1] - 0.0015) - 0.0042, 0.0012)
    knob = sdf.box(np.stack([x, p[..., 1], p[..., 2]], -1), np.array((0.1015, BAND_Y + 0.001, 1.6985)), np.array((0.0042, 0.0085, 0.0060)), 0.002)
    return sdf.smin(sdf.smin(sdf.smin(strap, knob, 0.001), fork, 0.001), pivot, 0.001)


def tape(p):
    """A turn of cloth tape round the band where it broke: the team's."""
    d, t, y = arc(p)
    return sdf.smax(band(p) - 0.0007, np.abs(t * 0.115 - 0.115 * 2.18 + 0.12 * y) - 0.0125, 0.0006)


PARTS = dict(shell=shell, cushion=cushion, yoke=yoke, band=band, tape=tape)


def main():
    import bpy

    import game
    import sew
    out = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    dense, light = [], []
    for k, (name, f) in enumerate(PARTS.items()):
        lo, hi = ((0.060, -0.045, 1.590), (0.118, 0.065, 1.750)) if name not in ("band", "tape") else ((-0.125, -0.030, 1.685), (0.125, 0.040, 1.825))
        o = sdf.mesh(name, f, lo, hi, 0.0011)
        for a, v in (("piece", float(k)), ("inner", 0.0)):
            sew.keep(o, a, np.full(len(o.data.vertices), v))
        sew.keep(o, "cut", sew.points(o))
        sew.keep(o, "crest", game.crest(o, 14))
        dense.append(o)
        light.append(game.thin(o, name + "_lo", TRIS[name]))
        print("HEADPHONES", name, len(o.data.vertices), "→", len(light[-1].data.polygons))
    bpy.ops.object.select_all(action="DESELECT")
    for o in light:
        o.select_set(True)
    bpy.context.view_layer.objects.active = light[0]
    bpy.ops.object.join()
    lo = light[0]
    lo.name = lo.data.name = "gear"
    f = np.array([list(p.vertices) for p in lo.data.polygons])
    x = sew.points(lo)[f].mean(1)
    n = np.empty(len(f) * 3)
    lo.data.polygons.foreach_get("normal", n)
    n = n.reshape(-1, 3)
    kind = game.number(lo, "piece")[f].mean(1).round().astype(int)
    d, a, out_ = cup(x)
    da, t, y = arc(x)
    way = n[:, 0] * np.cos(t) + n[:, 2] * np.sin(t)
    panel = np.select([kind == 0, kind == 1, kind == 2],
                      [np.where(n[:, 0] > 0.7, 0, np.where(n[:, 0] < -0.7, 1, 2)), np.where(d < -0.0115, 3, 4), 5 + np.argmax(np.abs(n), 1)],
                      np.where(kind == 4, 4, 0) + np.where(way > 0.6, 8, np.where(way < -0.6, 9, np.where(y > 0, 10, 11))))
    slit = lambda i, j: (np.abs(a[i] - a[j]) > np.pi) & (kind[i] < 2)
    game.unwrap(lo, panel, 1024, slit=slit, weight=np.select([panel == 1, panel == 3], [0.25, 0.5], 1.0))
    # the far cup is this one's mirror, on the same texels; the head shades neither (its pads lie on hair)
    game.shade(dense, [])
    game.write(os.path.join(out, "headphones.npz"), lo, dense, "co")
    far = game.copy(lo, "far")
    import bmesh
    sel = game.number(far, "piece").round() < 3
    bm = bmesh.new()
    bm.from_mesh(far.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not sel[v.index]], context="VERTS")
    for v in bm.verts:
        v.co.x *= -1
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(far.data)
    bm.free()
    for o in dense:
        bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action="DESELECT")
    for o in (lo, far):
        o.select_set(True)
    bpy.context.view_layer.objects.active = lo
    bpy.ops.object.join()
    game.weigh(lo, {"head": np.ones(len(lo.data.vertices))})
    lo.data.calc_loop_triangles()
    print("HEADPHONES", len(lo.data.loop_triangles), "triangles")
    game.store(out, "headphones", {"Outfit": lo, "AccentBand": game.split_off(lo, "piece", 4)})


if __name__ == "__main__":
    main()
