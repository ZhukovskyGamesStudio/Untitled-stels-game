#!/bin/bash
# A hand reaching places with the whole body helping (Stealth → Human Reach Pictures) in batch → Logs/poses/_reach/<who>_<place>.png
# (from the side | out of its own eyes), and in the log how far the wrist is off its place. WHO=backend — one person, PLACE=floor — one place.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
WHO="$WHO" PLACE="$PLACE" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanReachSheet.Batch -logFile "$P/Logs/reach.log"
code=$?
grep -E "error CS|Exception|\[Reach\]" "$P/Logs/reach.log" | grep -v "^Stealth\|UnityEngine" | head -100
exit $code
