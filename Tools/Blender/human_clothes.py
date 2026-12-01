"""The clothes' stand: a person dressed (the painted sculpts, no baking, no skeleton) from the front, three quarters, the
side and the back, and the upper body closer — a look at a garment's cut, ease and folds in a minute, before a figure is
built (a quarter of an hour).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_clothes.py -- <out.png> <who>
          [items=hoodie,jeans,sneakers] [fine] [bare]

`items`: what is worn (default: the person's own top, trousers and shoes; any top or trousers of the wardrobe fits);
`fine`: the figure's own resolution (default: coarser, quick); `bare`: no head and hands (quicker still).
"""
import os
import sys
import time

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0])
WHO = argv[1]
ITEMS = next((a[6:].split(",") for a in argv if a.startswith("items=")), None)
FINE, BARE = "fine" in argv, "bare" in argv
sys.argv = sys.argv[:1]                         # (human.py reads the arguments when it is imported)
import human  # noqa: E402
from humanlib import view  # noqa: E402

bpy.ops.wm.read_factory_settings(use_empty=True)
human.K = 1.0 if FINE else 1.7
t0 = time.time()
worn = ITEMS or [i for i in human.DEFAULTS[WHO] if human.ITEMS[i][0] in ("top", "bottom", "feet")]
pieces = human.figure(WHO, worn, body_too=not BARE)
objs = [p.hi for p in pieces]
# every piece in its own colour (one grey hides where a garment ends and what pokes through what)
PALETTE = [(0.85, 0.35, 0.30), (0.30, 0.55, 0.85), (0.40, 0.75, 0.40), (0.90, 0.75, 0.25), (0.65, 0.40, 0.80), (0.30, 0.75, 0.75),
           (0.90, 0.55, 0.20), (0.75, 0.75, 0.78), (0.55, 0.30, 0.25), (0.95, 0.60, 0.75)]
names = sorted({p.name.split(".")[0] for p in pieces})
for p in pieces:
    p.hi.color = (*PALETTE[names.index(p.name.split(".")[0]) % len(PALETTE)], 1.0)
print("CLOTHES colours:", {n: PALETTE[i % len(PALETTE)] for i, n in enumerate(names)})
print(f"CLOTHES sculpt: {len(objs)} pieces, {time.time() - t0:.0f} s")
base, ext = os.path.splitext(OUT)
view.sheet(OUT, objs, shots=view.FULL)
at = (0.0, 0.0, 1.22)
view.sheet(base + "_top" + ext, objs, shots=[("front", (0, -1, 0.05), at, 1.0), ("3/4", (0.7, -0.7, 0.15), at, 1.0), ("side", (1, 0, 0.05), at, 1.0),
                                             ("back 3/4", (-0.7, 0.7, 0.2), at, 1.0), ("back", (0, 1, 0.05), at, 1.0)], width=440, height=520)
view.sheet(base + "_paint" + ext, objs, shots=[("front", (0, -1, 0.05), at, 1.0), ("3/4", (0.7, -0.7, 0.15), at, 1.0), ("back", (0, 1, 0.05), at, 1.0),
                                               ("hips", (0.3, -1, 0.1), (0, 0, 0.85), 0.7), ("seat", (-0.3, 1, 0.1), (0, 0, 0.85), 0.7)], width=440, height=520, color="VERTEX")
print(f"CLOTHES DONE {WHO} {worn} in {time.time() - t0:.0f} s")
