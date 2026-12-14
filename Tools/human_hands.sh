#!/bin/bash
# Close-ups of the hand's shapes (Stealth → Human Hand Shapes) in batch → Logs/poses/_hands/<who>.png: a row a shape
# (relaxed, point, flat, pinch, hooked, fist), from above, the side and below. WHO=backend — one person.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
WHO="$WHO" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanHandSheet.Batch -logFile "$P/Logs/hands.log"
code=$?
grep -E "error CS|Exception|\[Hands\]" "$P/Logs/hands.log" | grep -v "^Stealth\|UnityEngine" | head -50
exit $code
