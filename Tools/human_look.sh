#!/bin/bash
# Pictures of the character editor's stage (Stealth → Human Look Pictures) in batch → Logs/look/look_sheet.png
# `Tools/human_look.sh hair` — the hair close up instead (Stealth → Human Hair Pictures) → Logs/look/hair_<department>_{styles,turn}.png
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
U7C="/c/Program Files/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"; U7D="/d/Apps/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"  # (this machine or the colleague's)
UNITY="${UNITY:-$([ -e "$U7C" ] && echo "$U7C" || echo "$U7D")}"
"$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanLookSheet.${1:+Hair}Batch -logFile "$P/Logs/look.log"
code=$?
grep -E "error CS|Exception|LookSheet" "$P/Logs/look.log" | head -20
exit $code
