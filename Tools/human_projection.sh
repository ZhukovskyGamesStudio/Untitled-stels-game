#!/bin/bash
# The first-person frame through several lenses (Stealth → Human Projection Pictures) in batch → Logs/projection/<shot>__<variant>.png:
# the game's camera as it is, and the camera in the body's own eyes through the rectilinear, stereographic and equidistant lens.
# WHO=backend — the person.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
WHO="$WHO" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanProjectionSheet.Batch -logFile "$P/Logs/projection.log"
code=$?
grep -E "error CS|Exception|\[Projection\]" "$P/Logs/projection.log" | grep -v "^Stealth\|UnityEngine" | head -100
exit $code
