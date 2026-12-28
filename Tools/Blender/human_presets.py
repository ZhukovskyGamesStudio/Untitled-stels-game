"""Rewrites the presets in the base's sidecar (human_base.json) from face.PEOPLE / body.BUILDS / shape.FACES without Blender: the four
people as the character editor's sliders (humanlib/morph.py presets) — after tuning a person or a slider's change, no
need to sculpt the base again.

Run:  python Tools/Blender/human_presets.py
"""
import ast
import json
import os
import re
import sys
import types

for m in ("bpy", "bmesh"):
    sys.modules.setdefault(m, types.ModuleType(m))
mu = types.ModuleType("mathutils")
mu.Vector, mu.Matrix = (lambda *a: a), object
sys.modules.setdefault("mathutils", mu)
for sub, kind in (("bvhtree", "BVHTree"), ("kdtree", "KDTree")):
    m = types.ModuleType("mathutils." + sub)
    setattr(m, kind, object)
    sys.modules.setdefault(m.__name__, m)
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from humanlib import face, morph, shape  # noqa: E402
from humanlib.body import BUILDS  # noqa: E402

# (human.py's own two lines: importing it needs Blender)
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "human.py"), encoding="utf-8").read()
HEIGHTS, HEIGHT_RANGE = (ast.literal_eval(re.search(rf"^{name} = (.+)$", src, re.M)[1]) for name in ("HEIGHTS", "HEIGHT_RANGE"))
path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Models", "Humans", "human_base.json")
data = json.load(open(path, encoding="utf-8"))
data["params"] = [p[0] for p in morph.PARAMS] + morph.PAINTS + ["sex_face"]
data["presets"] = morph.presets(BUILDS["base"], face.PEOPLE["base"].face, face.PEOPLE, BUILDS, HEIGHTS, HEIGHT_RANGE, shape.FACES)
json.dump(data, open(path, "w", encoding="utf-8"), indent=1)
print("presets:", [p["who"] for p in data["presets"]])
