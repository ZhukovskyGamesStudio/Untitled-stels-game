"""Rewrites the presets in the base's sidecar (human_base.json) from face.PEOPLE / human.BUILDS without Blender: the four
people as the character editor's sliders (humanlib/morph.py presets) — after tuning a person or a slider's change, no
need to sculpt the base again.

Run:  python Tools/Blender/human_presets.py
"""
import json
import os
import sys
import types

for m in ("bpy", "bmesh"):
    sys.modules.setdefault(m, types.ModuleType(m))
mu = types.ModuleType("mathutils")
mu.Vector, mu.Matrix = (lambda *a: a), object
sys.modules.setdefault("mathutils", mu)
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from humanlib import face, morph  # noqa: E402
from humanlib.body import Build  # noqa: E402

# (kept in step with human.py: BUILDS, HEIGHTS, HEIGHT_RANGE — importing human.py needs Blender)
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "human.py"), encoding="utf-8").read()
ns = {"Build": Build}
for name in ("BUILDS", "HEIGHTS", "HEIGHT_RANGE"):
    start = src.index(f"\n{name} = ") + 1
    end = src.index("\n\n", start) if name != "HEIGHT_RANGE" else src.index("\n", start)
    chunk = src[start:end]
    if name == "BUILDS":
        chunk = chunk[:chunk.index("\n}") + 2]
    exec(chunk, ns)
path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Models", "Humans", "human_base.json")
data = json.load(open(path, encoding="utf-8"))
data["params"] = [p[0] for p in morph.PARAMS] + morph.PAINTS
data["presets"] = morph.presets(ns["BUILDS"]["base"], face.PEOPLE["base"].face, face.PEOPLE, ns["BUILDS"], ns["HEIGHTS"], ns["HEIGHT_RANGE"])
json.dump(data, open(path, "w", encoding="utf-8"), indent=1)
print("presets:", [p["who"] for p in data["presets"]])
