#!/bin/bash
# Quick look at the showreel's clips: rebuilds the human rigs' prefabs, renders three frames of every clip (ONLY=… these)
# and pastes them into Logs/showreel/<who>_stills_<n>.png (six clips a sheet).
P="$(cd "$(dirname "$0")/.." && pwd)"
WHO="${WHO:-sysadmin}"
if [ -z "$NOASSETS" ]; then REBUILD="HumanRig_Backend,HumanRig_Qa,HumanRig_Sysadmin,HumanRig_Designer,HumanRig_Scientist" "$P/Tools/dev.sh" assets | grep -E "error|Exception" ; fi
STILL=1 WHO="$WHO" ONLY="$ONLY" "$P/Tools/human_showreel.sh" | grep -E "error CS|Exception|dbg"
python - "$P/Logs/showreel/$WHO" "$ONLY" <<'PY'
import sys, glob, os
from PIL import Image
root, only = sys.argv[1], [x for x in sys.argv[2].split(",") if x]
clips = only or sorted(d for d in os.listdir(root) if os.path.isdir(os.path.join(root, d)))
rows = []
for c in clips:
    fs = sorted(glob.glob(os.path.join(root, c, "f_*.png")))[:3]
    if fs:
        rows.append([Image.open(f).convert("RGB").resize((560, 315)) for f in fs])
for k in range(0, len(rows), 6):
    part = rows[k:k + 6]
    s = Image.new("RGB", (560 * 3, 315 * len(part)))
    for y, r in enumerate(part):
        for x, im in enumerate(r):
            s.paste(im, (x * 560, y * 315))
    out = f"{root}_stills_{k // 6}.png"
    s.save(out)
    print(out, clips[k:k + 6])
PY
