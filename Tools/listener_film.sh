#!/bin/bash
# A film of the listener propping itself round a room (Stealth → Listener Film) in batch → Logs/listener_film.mp4.
# ONLY=ways,ceiling,chase,off — these clips; STILL=1 — eight frames of each, no film.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY
ONLY="$ONLY" STILL="$STILL" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.ListenerFilm.Batch -logFile "$P/Logs/listener_film.log"
code=$?
grep -E "error CS|Exception" "$P/Logs/listener_film.log" | sort | uniq -c | head -20
[ "$code" != 0 ] && exit "$code"
[ -n "$STILL" ] && exit 0
cd "$P/Logs/listener_film" || exit 1
rm -f list.txt
for c in ways ceiling chase off; do
  [ -f "$c/f_0001.jpg" ] || continue
  ffmpeg -y -loglevel error -framerate 30 -i "$c/f_%04d.jpg" -c:v libx264 -pix_fmt yuv420p -crf 20 "$c.mp4" && echo "file '$c.mp4'" >> list.txt
done
ffmpeg -y -loglevel error -f concat -safe 0 -i list.txt -c copy ../listener_film.mp4 && echo "film: Logs/listener_film.mp4"
