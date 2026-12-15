#!/bin/bash
# A hand reaching places with the whole body helping (Stealth → Human Reach Pictures) in batch → Logs/poses/_reach/<who>_<place>.png
# (from the side | out of its own eyes | close up), and in the log how far the fingertip, palm or wrist is off its place. WHO=backend — one person, PLACE=floor — one place.
# FILM=1 — the reach in time (PLACE=code: four keys typed): Logs/poses/_reach/film/<who>_<place>.mp4 and the hand's speed over time, <who>_<place>_speed.png.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
WHO="$WHO" PLACE="$PLACE" FILM="$FILM" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanReachSheet.Batch -logFile "$P/Logs/reach.log"
code=$?
grep -E "error CS|Exception|\[Reach\]" "$P/Logs/reach.log" | grep -v "^Stealth\|UnityEngine" | head -100
if [ "$FILM" = "1" ] && [ $code -eq 0 ]; then
  for d in "$P"/Logs/poses/_reach/film/*/; do
    n=$(basename "$d")
    ffmpeg -loglevel error -y -framerate 30 -i "$d/f%03d.png" -c:v libx264 -pix_fmt yuv420p -crf 20 "$P/Logs/poses/_reach/film/$n.mp4"
  done
  python "$(dirname "${BASH_SOURCE[0]}")/reach_speed.py" "$P/Logs/reach.log" "$P/Logs/poses/_reach/film"
fi
exit $code
