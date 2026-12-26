#!/bin/bash
# Pictures of the character editor's stage (Stealth → Human Look Pictures) in batch → Logs/look/look_sheet.png
# `Tools/human_look.sh faces` — the ready faces with their hair (Stealth → Human Face Pictures) → Logs/look/faces_{men,women}.png
# `Tools/human_look.sh hair` — the hair close up instead (Stealth → Human Hair Pictures) → Logs/look/hair_<department>_{styles,turn}.png
# `TAG=before Tools/human_look.sh close` — a few hairstyles closely, and what they cost (HAIR_STYLES=messy,curls,messy+beard) → Logs/look/hair_{close,cost}_<tag>
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
sheet=HumanLookSheet
case "$1" in "") what= ;; hair) what=Hair ;; faces) what=Faces ;; close) what= sheet=HumanHairSheet ;; *) echo "human_look.sh [hair | faces | close]"; exit 2 ;; esac
"$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.$sheet.${what}Batch -logFile "$P/Logs/look.log"
code=$?
grep -E "error CS|Exception|LookSheet" "$P/Logs/look.log" | head -30
exit $code
