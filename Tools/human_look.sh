#!/bin/bash
# Pictures of the character editor's stage (Stealth → Human Look Pictures) in batch → Logs/look/look_sheet.png
# `Tools/human_look.sh faces` — the ready faces with their hair (Stealth → Human Face Pictures) → Logs/look/faces_{men,women}.png
# `Tools/human_look.sh hair` — the hair close up instead (Stealth → Human Hair Pictures) → Logs/look/hair_<department>_{styles,turn}.png
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
case "$1" in "") what= ;; hair) what=Hair ;; faces) what=Faces ;; *) echo "human_look.sh [hair | faces]"; exit 2 ;; esac
"$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanLookSheet.${what}Batch -logFile "$P/Logs/look.log"
code=$?
grep -E "error CS|Exception|LookSheet" "$P/Logs/look.log" | head -20
exit $code
