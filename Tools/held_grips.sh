#!/bin/bash
# Bakes how the hand holds every thing (Stealth → Bake Held Grips) in batch → Assets/_Game/Data/HeldGrips.asset.
# Run after a held model, a held pose (ItemCatalog.HeldPoseOf), the hand's model or the solver changes; then look at
# them with Tools/human_held.sh (pictures and Logs/held/<who>/cuts.txt).
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
U7C="/c/Program Files/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"; U7D="/d/Apps/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"  # (this machine or the colleague's)
UNITY="${UNITY:-$([ -e "$U7C" ] && echo "$U7C" || echo "$U7D")}"
"$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HeldGripBaker.Batch -logFile "$P/Logs/held_grips.log"
code=$?
grep -E "error CS|Exception|\[Grip\]" "$P/Logs/held_grips.log" | grep -v "^Stealth\|UnityEngine" | head -200
exit $code
