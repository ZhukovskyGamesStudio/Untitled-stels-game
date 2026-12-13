#!/bin/bash
# A knocked-out person dragged by an ankle by each carrier robot (Stealth → Drag Pictures) → Logs/drag/<robot>.png:
# a column a moment, rows: from the side, from behind, from above. ONLY=guard,nurse; WHO=backend; TILE=480.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
WHO="$WHO" ONLY="$ONLY" TILE="$TILE" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.DragShots.Batch -logFile "$P/Logs/drag.log"
code=$?
grep -E "error CS|Exception|\[Motion\]" "$P/Logs/drag.log" | grep -v "^Stealth\|UnityEngine" | head -60
exit $code
