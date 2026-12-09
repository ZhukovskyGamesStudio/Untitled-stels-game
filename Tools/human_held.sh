#!/bin/bash
# Every thing in the hand (Stealth → Human Held Pictures) in batch → Logs/held/<who>/<NN>_<id>.png: a strip a thing —
# as the holder sees it, as a teammate sees it, the hand close up from its right, the front, above and its left.
# The grips are the baked ones the game uses (Data/HeldGrips; Tools/held_grips.sh bakes them); SOLVE=1 — made anew on this person.
# WHO=backend — the person (default backend); ONLY=hammer,radio — these things; TILE=512 — pixels of a view.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
U7C="/c/Program Files/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"; U7D="/d/Apps/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"  # (this machine or the colleague's)
UNITY="${UNITY:-$([ -e "$U7C" ] && echo "$U7C" || echo "$U7D")}"
WHO="$WHO" ONLY="$ONLY" TILE="$TILE" GRIPS="$GRIPS" SOLVE="$SOLVE" PITCH="$PITCH" USE="$USE" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanHeldSheet.Batch -logFile "$P/Logs/held.log"
code=$?
grep -E "error CS|Exception|\[Held\]|\[Cuts\]" "$P/Logs/held.log" | grep -v "^Stealth\|UnityEngine" | head -200
exit $code
