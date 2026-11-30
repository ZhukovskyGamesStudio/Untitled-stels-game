"""A quick look at what a person wears on the head (headphones, a head torch, glasses, a beret) on their own head and
hair, every piece in its own colour, and how deep any of it goes into the skin or the hair (`INSIDE` lines).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_headwear.py -- <out.png> <who> <item>[,<item>…] [fine]
"""
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0])
WHO, ITEMS = argv[1], argv[2].split(",")
FINE = "fine" in argv
sys.argv = sys.argv[:1]                         # (human.py reads the arguments when it is imported)
import human  # noqa: E402
from human import H, HEAD_C, HEAD_S  # noqa: E402
from humanlib import body, face, sdf, view  # noqa: E402
from humanlib.body import Build  # noqa: E402
from humanlib.sdf import smax, smin  # noqa: E402

bpy.ops.wm.read_factory_settings(use_empty=True)
human.K = 1.0 if FINE else 1.5
c = human.Who(WHO)
b, f, person = c.b, c.f, c.person
COLOURS = [(0.95, 0.55, 0.10), (0.20, 0.60, 0.95), (0.90, 0.20, 0.55), (0.30, 0.85, 0.35), (0.95, 0.90, 0.20), (0.60, 0.35, 0.90)]


def skin_f(p):
    d = smin(c.head_f(p), body.neck(human.mx(p), Build(neck=b.neck, soft=b.soft)), 0.014)
    return smax(d, 1.405 - p[..., 2], 0.004)


def tint(o, rgb):
    n = len(o.data.vertices)
    sdf_col = np.tile(rgb, (n, 1))
    human.build.paint(o, sdf_col, 0.3)


objs = []
hd = human.sculpt("head", skin_f, (-0.116, -0.15, 1.39), (0.116, 0.14, 1.82), 0.0013)
tint(hd, (0.86, 0.70, 0.60))
objs.append(hd)
for s, sd in ((1, "L"), (-1, "R")):
    eye = human.eyeball(f"eye.{sd}", HEAD_C + face.eye_at(f, s) * HEAD_S, 32, 16)
    tint(eye, (0.95, 0.95, 0.95))
    objs.append(eye)
worn = set(ITEMS)
for pc in human.ITEM_MAKERS[person.hair](c, worn):
    if pc.part == "Hair":
        continue
    tint(pc.hi, (0.38, 0.26, 0.18))
    objs.append(pc.hi)
for k, item in enumerate(ITEMS):
    for j, pc in enumerate(human.ITEM_MAKERS[item](c, worn)):
        tint(pc.hi, COLOURS[(k * 2 + j) % len(COLOURS)])
        objs.append(pc.hi)
        pts = sdf.points_of(pc.hi)
        dh, dr = c.head_f(pts), c.hair_f(pts)
        print(f"INSIDE {item}/{pc.name}: skin {np.sum(dh < -0.0005)} of {len(pts)} (deepest {-dh.min() * 1000:.1f} mm), "
              f"hair {np.sum(dr < -0.0005)} (deepest {-dr.min() * 1000:.1f} mm), lowest gap to skin {np.min(np.abs(dh)) * 1000:.1f} mm")

cc = (0, -0.01, 1.68)
shots = [("front", (0, -1, 0), cc, 0.32), ("3/4", (0.65, -0.75, 0.05), cc, 0.32), ("side", (1, 0, 0), cc, 0.32),
         ("back 3/4", (0.6, 0.8, 0.1), cc, 0.32), ("top", (0, -0.25, 1), cc, 0.32), ("low 3/4", (0.6, -0.7, -0.35), cc, 0.32),
         ("eye", (0.4, -1, 0.05), (0.03, -0.08, 1.672), 0.10), ("side close", (1, -0.15, 0.1), (0.06, -0.02, 1.70), 0.14)]
view.sheet(os.path.splitext(OUT)[0] + ".png", objs, shots=shots, width=400, height=440, color="VERTEX")
print("DONE")
