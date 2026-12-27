#!/bin/bash
# The live floor in a real house's room (Stealth → Live Floor Pictures) → Logs/floor/<seed>.png: a column a moment (rest,
# warning, on, tripped). SEED=55433 LEVEL=0 TILE=640.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
"$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.LiveFloorShots.Batch -logFile "$P/Logs/floor.log"
code=$?
grep -E "error CS|Exception|\[Floor\]|Shader error" "$P/Logs/floor.log" | grep -v "^Stealth\|UnityEngine" | head -30
exit $code
