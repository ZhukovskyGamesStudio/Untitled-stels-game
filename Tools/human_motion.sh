#!/bin/bash
# A person's motions frame by frame as the other players see them, the body painted by its bones (Stealth → Human Motion
# Pictures) → Logs/motion/<who>/<motion>.png: a column a frame, rows: front, right side, three quarters from behind.
# WHO=backend; MOTION=stow,pitch,unscrew,type,walk,map; ITEM=finder — the thing in the hand; TILE=400; PLAIN=1 — own colours.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
U7C="/c/Program Files/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"; U7D="/d/Apps/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"  # (this machine or the colleague's)
UNITY="${UNITY:-$([ -e "$U7C" ] && echo "$U7C" || echo "$U7D")}"
WHO="$WHO" MOTION="$MOTION" ITEM="$ITEM" TILE="$TILE" PLAIN="$PLAIN" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanMotionSheet.Batch -logFile "$P/Logs/motion.log"
code=$?
grep -E "error CS|Exception|\[Motion\]" "$P/Logs/motion.log" | grep -v "^Stealth\|UnityEngine" | head -60
exit $code
