#!/bin/bash
# A person's motions frame by frame as the other players see them, the body painted by its bones (Stealth → Human Motion
# Pictures) → Logs/motion/<who>/<motion>.png: a column a frame, rows: front, right side, three quarters from behind.
# WHO=backend; MOTION=stow,pitch,unscrew,type,walk,map,sit,sitmap (seated); ITEM=finder — the thing in the hand; TILE=400; PLAIN=1 — own colours.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
WHO="$WHO" MOTION="$MOTION" ITEM="$ITEM" TILE="$TILE" PLAIN="$PLAIN" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanMotionSheet.Batch -logFile "$P/Logs/motion.log"
code=$?
grep -E "error CS|Exception|\[Motion\]" "$P/Logs/motion.log" | grep -v "^Stealth\|UnityEngine" | head -60
exit $code
