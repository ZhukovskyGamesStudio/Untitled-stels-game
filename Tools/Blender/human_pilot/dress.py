"""The wardrobe hung on the figure: each garment cut by its numbers (patterns.py) and let fall over what is worn under it → a .blend
of dense meshes, each vertex knowing where it was cut ("cut").

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/dress.py -- <trial folder> <garment> … [cell=0.008]
Writes <trial>/cloth/<garment>.blend. Trousers come before tops: every top is hung over the jeans (all trousers share their
waist and seat), the vest over its own shirt."""
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import bottoms  # noqa: E402
import field  # noqa: E402
import patterns  # noqa: E402
import sew  # noqa: E402
import shoes  # noqa: E402
import tops  # noqa: E402

UNDER = "jeans"


def shod():
    """The figure with shoes on and the floor under them: what trousers fall on."""
    b = field.body()
    p = b.points()
    low = p[..., 2] < 0.22
    shoe = np.full(b.a.shape, 0.1, np.float32)
    shoe[low] = shoes.widest(p[low])
    foot = np.where(p[..., 2] < 0.11, 0.1, b.a)                          # (his own bare feet are inside)
    return field.Volume(np.minimum(np.minimum(foot, shoe), p[..., 2]), b.lo, b.step)


def under(folder):
    """The trousers under a top, as points."""
    with bpy.data.libraries.load(os.path.join(folder, "cloth", UNDER + ".blend")) as (there, here):
        here.objects = [UNDER]
    p = sew.points(here.objects[0])
    bpy.data.objects.remove(here.objects[0])
    return p


def belted(b):
    """The wearer with his trousers' waistband on, as a tucked top finds it: inside the band it hangs on, outside it comes to rest
    on the belt's edge and leans over it."""
    p = b.points()
    off = b.a - 0.010                                                    # (how far out of the waistband's inner side)
    table = np.maximum(p[..., 2] - patterns.WAIST - 0.001 + 0.45 * np.clip(off - 0.004, 0, 0.05), -off * 0.9)
    low = np.where((p[..., 2] > 0.95) & (np.abs(p[..., 0]) < 0.26), table, 0.1)
    return field.Volume(np.minimum(b.a, low), b.lo, b.step)


def filled(b, shirt, P):
    """The wearer filled out to the shirt over his trunk: what a vest hangs on."""
    x, cut = sew.points(shirt), P(sew.points(shirt, "cut"))
    x = x[~cut.sleeve & (x[:, 2] < 1.42)]
    na, z0, dz = 96, 0.95, 0.01
    a = ((np.arctan2(x[:, 0], -x[:, 1]) / (2 * np.pi)) % 1 * na).astype(int) % na
    k = ((x[:, 2] - z0) / dz).astype(int)
    r = np.zeros((na, 50))
    np.maximum.at(r, (a, np.clip(k, 0, 49)), np.hypot(x[:, 0], x[:, 1]))
    for _ in range(6):
        near = np.maximum.reduce([np.roll(r, 1, 0), np.roll(r, -1, 0), np.pad(r, ((0, 0), (1, 0)))[:, :-1], np.pad(r, ((0, 0), (0, 1)))[:, 1:]])
        r = np.where(r == 0, near, r)
    p = b.points()
    on = (p[..., 2] > z0) & (p[..., 2] < 1.40) & (np.abs(p[..., 0]) < 0.24)
    q = p[on]
    i = ((np.arctan2(q[:, 0], -q[:, 1]) / (2 * np.pi)) % 1 * na).astype(int) % na
    out = b.a.copy()
    out[on] = np.minimum(out[on], 0.9 * (np.hypot(q[:, 0], q[:, 1]) - r[i, np.clip(((q[:, 2] - z0) / dz).astype(int), 0, 49)]) - 0.001)
    return field.Volume(out, b.lo, b.step).blurred(0.004)


def top(name, body, cell, folder):
    P = patterns.TOPS[name]
    legs = under(folder)
    if name == "vest":
        shirt = tops.make(patterns.Rolled, "shirt", belted(body), cell)
        tops.collar(patterns.Rolled, shirt, body, ends=0.93, spread=0.012, fall=(0.044, 0.068))
        tops.make(P, name, filled(body, shirt, patterns.Rolled), cell, over=np.concatenate([sew.points(shirt), legs[legs[:, 2] > 0.80]]))
        return
    o = tops.make(P, name, belted(body) if P.TUCKED else body, cell, over=None if P.TUCKED else legs[legs[:, 2] > P.HEM - 0.13])
    if name == "hoodie":
        tops.hood(P, o, body, 0.00575)
    elif name == "shirt":
        tops.collar(P, o, body, ends=0.93, spread=0.012, fall=(0.044, 0.068))
    elif name == "jumper":
        tops.neckband(P, o, 0.026)
    elif name == "tracksuit":
        tops.neckband(P, o, 0.058, lean=0.12, ends=0.84)
    elif name == "parka":
        tops.hood(P, o, body, 0.00575, bend=1.5e-5, broad=1.42)
    elif name == "trench":
        lapels = tops.lapels(P, o)
        tops.collar(P, o, body, stand=(0.034, 0.028), fall=(0.060, 0.082), spread=0.030, ends=0.90, bend=4e-5, over=lapels)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    how = dict(x.split("=", 1) for x in args if "=" in x)
    cell = float(how["cell"]) if "cell" in how else None                 # (each garment's own, patterns.py)
    folder = os.path.abspath(args[0])
    os.makedirs(os.path.join(folder, "cloth"), exist_ok=True)
    for name in [a for a in args[1:] if "=" not in a]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        if name in patterns.BOTTOMS:
            bottoms.make(patterns.BOTTOMS[name], name, shod(), cell or 0.005)
        else:
            top(name, field.spanned(), cell, folder)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(folder, "cloth", name + ".blend"), compress=True)


main()
