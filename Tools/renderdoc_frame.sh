#!/usr/bin/env bash
# A RenderDoc capture of one frame of the development player, taken apart by GPU time (Tools/renderdoc_frame.py).
#   SEED=42 LEVEL=3 RESW=2560 RESH=1440 Tools/renderdoc_frame.sh   -> Logs/renderdoc/frame.txt (+ the .rdc capture)
# Needs RenderDoc (winget BaldurKarlsson.RenderDoc) and a development build (Tools/dev.sh cycle). MYSETTINGS=1 as dev.sh.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
RD="${RENDERDOC:-/c/Program Files/RenderDoc/qrenderdoc.exe}"
OUT="$ROOT/Logs/renderdoc"
mkdir -p "$OUT"
W() { cygpath -w "$1" 2>/dev/null || echo "$1"; }
export RD_EXE="$(W "$ROOT/Builds/Windows/USG.exe")"
export RD_LOG="$(W "$OUT/player.log")"
export RD_CAP="$(W "$OUT/frame")"
export RD_OUT="$(W "$OUT/frame.txt")"
export RD_ARGS="-nosteam -host-local -port 7790 -autotest frame -seed ${SEED:-42} -level ${LEVEL:-3} ${MYSETTINGS:+-mysettings} ${EXTRA:-} -shotdir $(W "$OUT") -screen-width ${RESW:-2560} -screen-height ${RESH:-1440} -screen-fullscreen 0 -logFile $RD_LOG"
rm -f "$OUT/frame.txt"
"$RD" --python "$(W "$ROOT/Tools/renderdoc_frame.py")" || true
cat "$OUT/frame.txt" 2>/dev/null || echo "no report (Logs/renderdoc)"
