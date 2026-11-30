#!/bin/bash
# The trunk's stand (Tools/Blender/human_trunk.py): rows of renders pasted into a sheet.
#   Tools/human_trunk.sh [out folder] [who] [draft]   -> <out>/trunk_<who>.png
P="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:-$P/Logs/trunk}"
WHO="${2:-backend}"
BLENDER="${BLENDER:-/d/Apps/Steam/steamapps/common/Blender/blender.exe}"
mkdir -p "$OUT/rows_$WHO" && rm -f "$OUT/rows_$WHO"/*.png
"$BLENDER" -b --factory-startup --python-exit-code 1 --python "$P/Tools/Blender/human_trunk.py" -- "$OUT/rows_$WHO" "$WHO" $3 $4 $5 $6 2>&1 | grep -E "^TRUNK|TOPO|Error|Traceback|  File" | tail -8
python - "$OUT" "$WHO" <<'PY'
import glob, os, sys
from PIL import Image, ImageDraw
out, who = sys.argv[1], sys.argv[2]
files = sorted(glob.glob(os.path.join(out, "rows_" + who, "trunk_*.png")))
rows = [Image.open(f).convert("RGB") for f in files]
if rows:
    sheet = Image.new("RGB", (rows[0].width, sum(r.height for r in rows)))
    draw, y = ImageDraw.Draw(sheet), 0
    for f, r in zip(files, rows):
        sheet.paste(r, (0, y))
        draw.text((8, y + 6), os.path.basename(f)[9:-4].replace("_", " "), fill=(20, 20, 20))
        y += r.height
    sheet.resize((int(sheet.width * 0.7), int(sheet.height * 0.7))).save(os.path.join(out, f"trunk_{who}.png"))
    print(os.path.join(out, f"trunk_{who}.png"))
PY
