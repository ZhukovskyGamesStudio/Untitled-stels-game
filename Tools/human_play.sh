#!/bin/bash
# The player's own view at the terminals in real Play (Stealth → Human Play View): the player's prefab with its own camera, run by the
# engine's loop. ONLY=hack,map,hack_light,hack_stand,map_kiosk,power — these; LOOK=<saved look> — a character of one's own.
# → Logs/poses/_play/<scene>_<tenths of a second>.png and Logs/play_view.log ([PlayView]: the view's height, how far it is off the body's eyes).
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
ONLY="$ONLY" LOOK="$LOOK" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanPlayView.Batch -logFile "$P/Logs/play_view.log"
code=$?
grep -aE "error CS|Exception|\[PlayView\]" "$P/Logs/play_view.log" | grep -v "^Stealth\|UnityEngine" | tail -80
exit $code
