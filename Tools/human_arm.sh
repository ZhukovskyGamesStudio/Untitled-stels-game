#!/bin/bash
# The anatomical arm's stand (Tools/Blender/human_arm.py): rows of renders pasted into sheets.
#   Tools/human_arm.sh [out folder] [hand|draft|skin]   -> <out>/hand.png, <out>/arm.png   (hand: the hand alone, a minute;
#   skin: the hand's skin lit and close, rows/skin_1.png and rows/skin_2.png — humanlib/handskin.py)
P="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$P/Logs/arm}"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
mkdir -p "$OUT/rows" && rm -f "$OUT/rows"/*.png
"$BLENDER" -b --factory-startup --python-exit-code 1 --python "$P/Tools/Blender/human_arm.py" -- "$OUT/rows" $2 2>&1 | grep -E "^ARM|TOPO|Error|Traceback|  File" | tail -8
python - "$OUT" <<'PY'
import glob, os, sys
from PIL import Image, ImageDraw
out = sys.argv[1]
for prefix, scale in (("hand", 0.8), ("arm", 0.62)):
    files = sorted(glob.glob(os.path.join(out, "rows", prefix + "_*.png")))
    if not files:
        continue
    rows = [Image.open(f).convert("RGB") for f in files]
    sheet = Image.new("RGB", (rows[0].width, sum(r.height for r in rows)))
    draw, y = ImageDraw.Draw(sheet), 0
    for f, r in zip(files, rows):
        sheet.paste(r, (0, y))
        draw.text((8, y + 6), os.path.basename(f)[len(prefix) + 3:-4].replace("_", " "), fill=(20, 20, 20))
        y += r.height
    sheet.resize((int(sheet.width * scale), int(sheet.height * scale))).save(os.path.join(out, prefix + ".png"))
    print(os.path.join(out, prefix + ".png"))
PY
