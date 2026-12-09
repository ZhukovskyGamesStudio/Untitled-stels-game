#!/bin/bash
# «Ready — act» of every attacking robot (Stealth → Attack Pictures) → Logs/attacks/<robot>.png: a column a moment
# (rest, half the windup, drawn back, the blow, the way back), rows: from the side, from the front quarter. ONLY=guard,nurse; TILE=384.
# LOOKS=1 — instead, how every mobile robot looks at rest (its own lens) → Logs/attacks/looks0..3.png.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
U7C="/c/Program Files/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"; U7D="/d/Apps/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"  # (this machine or the colleague's)
UNITY="${UNITY:-$([ -e "$U7C" ] && echo "$U7C" || echo "$U7D")}"
ONLY="$ONLY" TILE="$TILE" LOOKS="$LOOKS" LOW="$LOW" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.AttackShots.Batch -logFile "$P/Logs/attacks.log"
code=$?
grep -E "error CS|Exception|\[Motion\]" "$P/Logs/attacks.log" | grep -v "^Stealth\|UnityEngine" | head -60
exit $code
