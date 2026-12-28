#!/bin/bash
# «Ready — act» of every attacking robot (Stealth → Attack Pictures) → Logs/attacks/<robot>.png: a column a moment
# (rest, half the windup, drawn back, the blow, the way back), rows: from the side, from the front quarter. ONLY=guard,nurse; TILE=384.
# (the worker: its arm taking a thing off the floor into its bed)
# LOOKS=1 — instead, how every mobile robot looks at rest (its own lens) → Logs/attacks/looks0..4.png; with HACKED=1 switched off, in its switched-off pose → looks_hacked0..4.png.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
ONLY="$ONLY" TILE="$TILE" LOOKS="$LOOKS" LOW="$LOW" HACKED="$HACKED" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.AttackShots.Batch -logFile "$P/Logs/attacks.log"
code=$?
grep -E "error CS|Exception|\[Motion\]" "$P/Logs/attacks.log" | grep -v "^Stealth\|UnityEngine" | head -60
exit $code
