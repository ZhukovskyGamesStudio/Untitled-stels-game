#!/usr/bin/env bash
# The humans measured: the stand's own tests first (a stand that fails one measures nothing), then the four departments side
# by side (Tools/Blender/human_diag.py: every frame of the takes, the diagnostic poses, the joints' sweeps), then the report.
#   Tools/human_quality.sh [<run id>] [human_diag.py's arguments: poses=… shapes=… models=… reweight=…]
#   WHO=qa,designer Tools/human_quality.sh …            only these
#   Tools/human_quality.sh repro <run folder> <failure id>,…|top:<count>    a failure brought back: debug/<id>.blend and .png
# → Logs/human_quality/<run id>/: summary.md, summary.json, failures.json, metrics.json, run.json, tests.json, poses/, weights/
set -euo pipefail
cd "$(dirname "$0")/.."
source Tools/paths.sh
WHO="${WHO:-sysadmin,backend,qa,designer}"
run() { "$BLENDER" -b --factory-startup --python-exit-code 1 --python "$@"; }

# each person in a Blender of its own, all at once; fails if any of them did
each() {
  local out="$1" log="$2" pids=() bad=0; shift 2
  for w in ${WHO//,/ }; do run Tools/Blender/human_diag.py -- "$out" who="$w" "$@" > "$out/$log$w.log" 2>&1 & pids+=($!); done
  for p in "${pids[@]}"; do wait "$p" || bad=1; done
  grep -h "^DIAG\|^REPRO\|Error" "$out/$log"*.log || true
  return $bad
}

if [ "${1:-}" = repro ]; then
  each "$2" repro_ repro="$3"
  exit
fi
ID="$(date +%Y-%m-%d_%H%M%S)"
case " $* " in *" who="*) echo "the people are named by WHO=qa,designer before the command"; exit 1 ;; esac
case "${1:-}" in ""|*=*|sheets) ;; *) ID="$1"; shift ;; esac
OUT="Logs/human_quality/$ID"
[ -e "$OUT/people" ] && { echo "$OUT is there already: a run is never written over"; exit 1; }
mkdir -p "$OUT"
run Tools/Blender/human_diag_test.py -- "$OUT/tests.json" > "$OUT/tests.log" 2>&1 || { grep "^TEST" "$OUT/tests.log"; exit 1; }
grep "^TESTS" "$OUT/tests.log"
each "$OUT" "" "$@"
python Tools/Blender/human_diag_summary.py "$OUT"
