"""The shader variants the game warms up behind the boot screen, from traced runs.

    python Tools/warm_shaders.py trace1.graphicsstate [trace2 ...] [--keep]

A trace is written by a development player started with -traceshaders <file> (DevAutomation). The list
(Assets/_Game/Data/WarmShaders.txt: shader, pass, keywords by tabs) is what the boot warms up (WarmShaders.cs); then the
asset step (Tools/dev.sh assets), for the root's links to the shaders. --keep adds to the list there is. Only shaders the content's materials use: the pipeline's own (Hidden/...) live in the
player, and naming them from the content would build them twice.
"""
import json, os, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Game", "Data", "WarmShaders.txt")
SHADERS = {"Stealth/Lit", "Stealth/Surface", "Stealth/Skin", "Stealth/Shade", "Stealth/Hair", "Stealth/Glass"}

lines = set()
if "--keep" in sys.argv and os.path.exists(OUT):
    lines = {l for l in open(OUT, encoding="utf8").read().split("\n") if l}
for path in [a for a in sys.argv[1:] if not a.startswith("--")]:
    for v in json.load(open(path, encoding="utf8"))["m_VariantInfoMap"]:
        s = v["second"]
        if s["subShaderIndex"] != 0: continue
        if s["shaderName"] in SHADERS or s["shaderName"].startswith("Universal Render Pipeline/"):
            lines.add("%s\t%d\t%s" % (s["shaderName"], s["passIndex"], " ".join(sorted(s["keywordNames"].split()))))
if not lines: sys.exit("no variants: pass the traces' paths")
open(OUT, "w", encoding="utf8", newline="\n").write("\n".join(sorted(lines)) + "\n")
print(len(lines), "variants ->", os.path.relpath(OUT, ROOT))
