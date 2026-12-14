#!/bin/bash
# What a player sees of himself (Stealth → Human Own View Pictures) in batch → Logs/poses/_own/<who>_<shot>.png, and in the log
# where the body's own eyes are against the view. WHO=backend — one person (default: all).
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
WHO="$WHO" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanOwnViewSheet.Batch -logFile "$P/Logs/own_view.log"
code=$?
grep -E "error CS|Exception|\[OwnView\]" "$P/Logs/own_view.log" | grep -v "^Stealth\|UnityEngine" | head -100
exit $code
