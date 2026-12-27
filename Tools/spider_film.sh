#!/bin/bash
# A film of the spider in its room (Stealth → Spider Film) in batch → Logs/spider_film.mp4, with the game's own sounds where
# its needle and feet fall. ONLY=wall,corner,ceiling,web,rush,eyes,cocoon — these clips; STILL=1 — five frames of each, no film;
# NORENDER=1 — the film again of the frames that are there.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
if [ -z "$NORENDER" ]; then
  ONLY="$ONLY" STILL="$STILL" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.SpiderFilm.Batch -logFile "$P/Logs/spider_film.log"
  code=$?
  grep -E "error CS|Exception" "$P/Logs/spider_film.log" | sort | uniq -c | head -20
  [ "$code" != 0 ] && exit "$code"
fi
[ -n "$STILL" ] && exit 0
cd "$P/Logs/spider_film" || exit 1
python - "$P/Assets/_Game/Art/Audio/Robots" wall corner ceiling web rush eyes cocoon <<'PY'
import glob, os, sys, wave
import numpy as np
clips, rate = sys.argv[1], 44100
def sound(name):
    with wave.open(os.path.join(clips, name + ".wav")) as w:
        x = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(float) / 32768
        return np.interp(np.arange(int(len(x) * rate / w.getframerate())) * w.getframerate() / rate, np.arange(len(x)), x)
for d in (d for d in sys.argv[2:] if os.path.isdir(d)):
    out = np.zeros(int(len(glob.glob(d + "/f_*.jpg")) / 30 * rate))
    for line in open(d + "/sounds.txt"):
        t, name, k = line.split()
        i = int(float(t) * rate)
        x = sound(name)[:max(0, len(out) - i)] * float(k) * .7
        out[i:i + len(x)] += x
    with wave.open(d + ".wav", "wb") as w:
        w.setparams((1, 2, rate, 0, "NONE", ""))
        w.writeframes((np.clip(out, -1, 1) * 32767).astype(np.int16).tobytes())
PY
rm -f list.txt
for c in wall corner ceiling web rush eyes cocoon; do
  [ -f "$c/f_0001.jpg" ] || continue
  ffmpeg -y -loglevel error -framerate 30 -i "$c/f_%04d.jpg" -i "$c.wav" -c:v libx264 -pix_fmt yuv420p -crf 19 -c:a aac -b:a 160k -shortest "$c.mp4" && echo "file '$c.mp4'" >> list.txt
done
ffmpeg -y -loglevel error -f concat -safe 0 -i list.txt -c copy ../spider_film.mp4 && echo "film: Logs/spider_film.mp4"
