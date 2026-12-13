#!/bin/bash
# Bakes how the hand holds every thing (Stealth → Bake Held Grips) in batch → Assets/_Game/Data/HeldGrips.asset.
# Run after a held model, a held pose (ItemCatalog.HeldPoseOf), the hand's model or the solver changes; then look at
# them with Tools/human_held.sh (pictures and Logs/held/<who>/cuts.txt).
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
"$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HeldGripBaker.Batch -logFile "$P/Logs/held_grips.log"
code=$?
grep -E "error CS|Exception|\[Grip\]" "$P/Logs/held_grips.log" | grep -v "^Stealth\|UnityEngine" | head -200
exit $code
