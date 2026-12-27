#!/bin/bash
# The polluter pouring its goo and goo running down a staircase (Stealth → Goo Pictures) → Logs/goo/pour.png, stairs.png:
# a column a moment. TILE=640.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
TILE="$TILE" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.GooShots.Batch -logFile "$P/Logs/goo.log"
code=$?
grep -E "error CS|Exception|\[Goo\]" "$P/Logs/goo.log" | grep -v "^Stealth\|UnityEngine" | head -40
exit $code
