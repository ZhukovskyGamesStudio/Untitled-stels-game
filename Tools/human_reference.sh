#!/bin/bash
# Our takes beside ready-made humanoid clips (Stealth → Human Reference Pictures) in batch:
# Logs/poses/_reference/<ours>__<theirs>.png (rows: ours, theirs — three quarters; ours, theirs — from the side) and compare.txt.
#   WHO=backend|qa|sysadmin|designer Tools/human_reference.sh
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
U7C="/c/Program Files/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"; U7D="/d/Apps/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"  # (this machine or the colleague's)
UNITY="${UNITY:-$([ -e "$U7C" ] && echo "$U7C" || echo "$U7D")}"
HUMAN_REF_WHO="${WHO:-backend}" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanReferenceSheet.Batch -logFile "$P/Logs/reference.log"
code=$?
grep -E "error CS|Exception|\[Reference\]" "$P/Logs/reference.log" | head -20
python - "$P/Logs/poses/_reference" <<'PY'
import glob, os, sys
from PIL import Image, ImageDraw
root = sys.argv[1]
for d in sorted(x for x in glob.glob(os.path.join(root, "*")) if os.path.isdir(x)):
    rows = []
    for view in "ab":
        for whose in ("0_mannequin", "1_ours_their_clip", "2_ours_our_take"):
            fs = sorted(glob.glob(os.path.join(d, f"{view}_{whose}_*.png")))
            if fs:
                rows.append((whose, [Image.open(f).convert("RGB") for f in fs]))
    if not rows:
        continue
    w, h = rows[0][1][0].size
    sheet = Image.new("RGB", (w * len(rows[0][1]), h * len(rows)))
    draw = ImageDraw.Draw(sheet)
    for r, (whose, ims) in enumerate(rows):
        for c, im in enumerate(ims):
            sheet.paste(im, (c * w, r * h))
        draw.text((8, r * h + 6), whose, fill=(255, 255, 255))
    sheet.save(d + ".png")
print(len(glob.glob(os.path.join(root, "*.png"))), "sheets in", root)
PY
exit $code
