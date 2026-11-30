#!/bin/bash
# Pictures of the character editor's stage (Stealth → Human Look Pictures) in batch → Logs/look/look_sheet.png
# `Tools/human_look.sh hair` — the hair close up instead (Stealth → Human Hair Pictures) → Logs/look/hair_<department>_{styles,turn}.png
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
UNITY="${UNITY:-/d/Apps/Unity/Hub/Editor/6000.6.0f1/Editor/Unity.exe}"
"$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanLookSheet.${1:+Hair}Batch -logFile "$P/Logs/look.log"
code=$?
grep -E "error CS|Exception|LookSheet" "$P/Logs/look.log" | head -20
exit $code
