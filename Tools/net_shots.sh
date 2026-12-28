#!/bin/bash
# The drone's net thrown at a person and past one (Stealth → Net Pictures) → Logs/net/caught.png, missed.png:
# a column a moment, rows: from the side, from the front quarter, close. TILE=480.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
TILE="$TILE" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.NetShots.Batch -logFile "$P/Logs/net.log"
code=$?
grep -E "error CS|Exception|\[Net\]" "$P/Logs/net.log" | grep -v "^Stealth\|UnityEngine" | head -40
exit $code
