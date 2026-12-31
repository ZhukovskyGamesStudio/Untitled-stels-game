#!/usr/bin/env bash
# Dev loop helpers (Git Bash on Windows). Usage:
#   Tools/dev.sh humans           only the people's prefabs and the wardrobe (after human.py), not the whole builder
#   Tools/dev.sh tests            compile + the tests the change asks for (Tools/test_scope.py: the test assemblies of every
#                                touched assembly and of those above it, by `git status`; SINCE=<ref> adds `git diff <ref>`);
#                                ALL=1: every test, FILTER=<name>: only those. With the editor open (its MCP bridge answers
#                                on port 6400) they run there, no second Unity is started; BATCH=1: batchmode anyway
#   Tools/dev.sh plans            pictures of floor plans: Logs/plans/plan_<seed>_<house>.png
#   Tools/dev.sh assets           build missing assets (FORCE=1: regenerate everything from code)
#   Tools/dev.sh player           build a Windows player: BUILD=dev | release (the default; DEV=1 = dev) | devship | ship —
#                                Development (cheats, Unity's dev console) or Release, each also as Shipping (data and content
#                                compressed, fast LZ4). Folders: Builds/Dev, Builds/Release, Builds/DevelopmentShipping,
#                                Builds/ReleaseShipping. The content is rebuilt only if its files changed (FULL=1: anyway).
#                                PLAYERDIR=Builds/DevPerf: into that folder instead (a measurement build; the variant's
#                                own player and its marks are not touched)
#   Tools/dev.sh run <scenario> [clients]   run the build with -autotest <scenario> (SEEDS=7,42,3: one window per seed, at once;
#                                BUILD=release|devship|ship: that player instead of the development one;
#                                PLAYERDIR=Builds/DevPerf: the player in that folder; PROFILE=1|all and GLOBAL=_Name=value,…:
#                                where a frame goes and shader globals held through the run — see the lampbake scenario)
#   Tools/dev.sh ward             play by hand in the cheat's nurse's ward (one room, a bed, a nurse): the development player
#                                with -host-local -ward (SEED=<n>: another house, and her other look)
#   Tools/dev.sh cycle           ONE Unity launch: missing assets + EditMode tests + development player (scripts only when
#                                only code changed). The tests as in `tests` (ALL=1: every one). FILTER / FORCE / REBUILD as
#                                above; NOASSETS / NOTESTS / NOPLAYER / FULL = 1
#   Tools/dev.sh quick           the model loop: a cycle without the tests (~5-8 min less). NOASSETS=1 too when only an FBX,
#                                a texture or a material changed and no prefab is to be made anew from code (missing-only
#                                assets would rebuild none of them); REBUILD=<Prefab> when one is. A slow disk dominates
#                                every step: keep the checkout (Library, Builds) on an SSD
set -u
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
# The test assemblies to run (';'-separated), or ALL: every test when ALL=1 or FILTER names some, else what the change asks
# for (Tools/test_scope.py prints why on stderr).
test_scope() {
  if [ -n "${ALL:-}" ] || [ -n "${FILTER:-}" ]; then echo ALL; else python "$ROOT/Tools/test_scope.py" --why; fi
}
# The folder under Builds of a build variant's player (BuildVariants.Folder), empty for a name it does not know.
variant_dir() {
  case "$(echo "$1" | tr 'A-Z' 'a-z' | tr -d '_ -')" in
    dev|development) echo Dev ;;
    release) echo Release ;;
    devship|devshipping|developmentshipping) echo DevelopmentShipping ;;
    ship|shipping|releaseship|releaseshipping) echo ReleaseShipping ;;
    *) echo "" ;;
  esac
}
P="$(cygpath -w "$ROOT" 2>/dev/null || echo "$ROOT")"
LOGS="$ROOT/Logs"
mkdir -p "$LOGS"

# Unity in batch, watched (2026-12-02): now and then it does its work, says so, and then never exits — one thread loops
# forever in its allocator's exit hook (_mi_auto_process_done -> _mi_page_free_collect, caught under cdb), and Windows
# will not terminate a process that is already exiting. Our own -executeMethod runs end before that hook
# (Assets/_Game/Editor/BatchExit.cs); this is the net for the rest (-runTests ends through Unity itself). Two minutes after
# DONE (a shell test: the log's result line, the results file) holds, the work counts as finished and the stuck thread is
# ended (Tools/kill_stuck_unity.ps1). Returns Unity's exit code, or 99 when it had to be ended.
unity_watched() {
  local done="$1"; shift
  "$UNITY" "$@" &
  local upid=$! said=0
  trap 'kill "$upid" 2>/dev/null' INT TERM
  while kill -0 "$upid" 2>/dev/null; do
    if [ "$said" -eq 0 ] && eval "$done" 2>/dev/null; then said=$(date +%s); fi
    if [ "$said" -gt 0 ] && [ $(( $(date +%s) - said )) -gt 120 ]; then
      echo "unity: finished but did not exit in 2 min - its stuck thread ended (Tools/kill_stuck_unity.ps1)"
      powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$ROOT/Tools/kill_stuck_unity.ps1")" "$(cat /proc/$upid/winpid 2>/dev/null || echo 0)" > /dev/null 2>&1
      trap - INT TERM
      return 99
    fi
    sleep 5
  done
  wait "$upid"; local code=$?
  trap - INT TERM
  return $code
}

case "${1:-}" in
  tests)
    if [ -z "${BATCH:-}" ] && python "$ROOT/Tools/unity_mcp.py" ping >/dev/null 2>&1; then
      # the editor is open (batchmode would not start): compile there, then its test runner
      echo "the editor is open: the tests run in it (BATCH=1 to close it and use batchmode)"
      python "$ROOT/Tools/unity_mcp.py" refresh_unity '{"mode":"force","scope":"all","compile":"request"}' >/dev/null 2>&1
      sleep 3
      for i in $(seq 1 120); do python "$ROOT/Tools/unity_mcp.py" ping >/dev/null 2>&1 && break; sleep 1; done   # (the bridge is down while it reloads)
      python "$ROOT/Tools/unity_mcp.py" read_console '{"action":"get","types":["error"],"count":50}' 2>/dev/null | grep -o 'error CS[^"\\]*' | sort -u | head -30
      scope="$(test_scope)"
      if [ "$scope" = ALL ]; then group="${FILTER:-Stealth.Tests}"
      else group="$(python "$ROOT/Tools/test_scope.py" --format regex)"; fi
      GROUP=1 "$ROOT/Tools/unity_test.sh" "$group"
      exit $? ;
    fi
    rm -f "$LOGS/tests.xml"
    scope="$(test_scope)"; [ "$scope" = ALL ] && scope=""
    cats=""; [ -n "$scope" ] && cats="$(python "$ROOT/Tools/test_scope.py" --format exclude)"   # (the reports and the asset scans)
    unity_watched '[ -s "$LOGS/tests.xml" ]' -batchmode $([ -n "${GRAPHICS:-}" ] || echo -nographics) -projectPath "$P" -runTests -testPlatform EditMode \
      -testResults "$P/Logs/tests.xml" -logFile "$P/Logs/tests.log" ${FILTER:+-testFilter "$FILTER"} ${scope:+-assemblyNames "$scope"} ${cats:+-testCategory "$cats"}
    code=$?
    if [ "$code" -eq 99 ]; then grep -q '<test-run[^>]* failed="0"' "$LOGS/tests.xml" 2>/dev/null && code=0 || code=2; fi   # (the run's own count, not a fixture's)
    grep -E "error CS" "$LOGS/tests.log" | sort -u | head -30
    PYTHONIOENCODING=utf-8 python - "$LOGS/tests.xml" <<'EOF'
import sys, xml.etree.ElementTree as ET
try:
    r = ET.parse(sys.argv[1]).getroot()
except Exception as e:
    print("no test results:", e); sys.exit(0)
print("tests: total=%s passed=%s failed=%s" % (r.get("total"), r.get("passed"), r.get("failed")))
for tc in r.iter("test-case"):
    if tc.get("result") == "Failed":
        msg = tc.find("failure/message")
        print("FAILED", tc.get("fullname"), "-", (msg.text or "").strip()[:400] if msg is not None else "")
EOF
    exit $code ;;
  ward)
    # A game by hand that starts in the cheat's nurse's ward: one room with a hospital bed and a nurse, a walk before its
    # doorway where she cannot come (NurseWard). SEED=7 picks the house (and which of her looks she wears), BUILD the player.
    vdir="$(variant_dir "${BUILD:-dev}")"
    [ -n "$vdir" ] || { echo "ward: BUILD=$BUILD is not a build variant (dev, release, devship, ship)"; exit 1; }
    [ -f "$ROOT/Builds/$vdir/USG.exe" ] || { echo "ward: no player in Builds/$vdir (Tools/dev.sh player with BUILD=${BUILD:-dev})"; exit 1; }
    if [ -z "${ALONGSIDE:-}" ] && tasklist 2>/dev/null | grep -qi "USG.exe"; then
      echo "ward: another USG.exe is running - close it first (ALONGSIDE=1 to run next to it)"; exit 1
    fi
    "$ROOT/Builds/$vdir/USG.exe" -nosteam -host-local -ward ${SEED:+-seed $SEED} ${LEVEL:+-level $LEVEL} -logFile "$P/Builds/host.log"
    exit $? ;;
  plans)
    rm -rf "$LOGS/plans"
    FILTER="Stealth.Tests.PlanPictures" "$0" tests
    ls "$LOGS/plans" 2>/dev/null
    exit 0 ;;
  assets)
    rm -f "$LOGS/build_assets.log"
    [ -e "$LOGS/build_assets.log" ] && { echo "Logs/build_assets.log is held by another Unity (a stuck one? Tools/kill_stuck_unity.ps1)"; exit 1; }
    unity_watched 'grep -aq "\[Builder\] Assets built" "$LOGS/build_assets.log"' -batchmode -nographics -projectPath "$P" \
      -executeMethod Stealth.EditorTools.AssetBuilder.BuildAllBatch ${FORCE:+-force} -logFile "$P/Logs/build_assets.log"
    code=$?
    [ "$code" -eq 99 ] && code=0
    grep -E "error CS|Exception|\[Builder\] Assets built" "$LOGS/build_assets.log" | sort -u | head -30
    exit $code ;;
  humans)
    # only the people: the wardrobe's and the departments' prefabs (AssetBuilder.BuildHumansBatch), not the whole builder
    rm -f "$LOGS/build_humans.log"
    [ -e "$LOGS/build_humans.log" ] && { echo "Logs/build_humans.log is held by another Unity (a stuck one? Tools/kill_stuck_unity.ps1)"; exit 1; }
    unity_watched 'grep -aq "\[Builder\] Humans built" "$LOGS/build_humans.log"' -batchmode -nographics -projectPath "$P" \
      -executeMethod Stealth.EditorTools.AssetBuilder.BuildHumansBatch -logFile "$P/Logs/build_humans.log"
    code=$?
    [ "$code" -eq 99 ] && code=0
    grep -E "error CS|Exception|\[Builder\] (step|Humans)" "$LOGS/build_humans.log" | sort -u | head -30
    exit $code ;;
  player)
    variant="${BUILD:-$([ "${DEV:-}" = 1 ] && echo dev || echo release)}"; vdir="$(variant_dir "$variant")"
    [ -n "$vdir" ] || { echo "player: BUILD=$variant is not a build variant (dev, release, devship, ship)"; exit 1; }
    export BUILD="$variant"
    # (Builds/last_cycle.txt speaks of the development player in Builds/Dev: only its build touches it)
    # (PLAYERDIR=Builds/DevPerf: a measurement build into a folder of its own — Builds/Dev and its marks stay as they are)
    mark() { [ "$vdir" = Dev ] && [ -z "${PLAYERDIR:-}" ] && echo "$1" > "$ROOT/Builds/last_cycle.txt"; true; }
    mkdir -p "$ROOT/Builds"; mark running; rm -f "$LOGS/build_player.log"
    [ -e "$LOGS/build_player.log" ] && { echo "Logs/build_player.log is held by another Unity (a stuck one? Tools/kill_stuck_unity.ps1)"; mark 1; exit 1; }
    unity_watched 'grep -aq "\[Builder\] Player build:" "$LOGS/build_player.log"' -batchmode -nographics -projectPath "$P" \
      -executeMethod Stealth.EditorTools.AssetBuilder.BuildPlayerBatch -logFile "$P/Logs/build_player.log"
    code=$?
    if [ "$code" -eq 99 ]; then grep -aq "\[Builder\] Player build: Succeeded" "$LOGS/build_player.log" && code=0 || code=1; fi
    grep -E "error CS|\[Builder\] Player|\[Content\] (build|up to date|scripts)" "$LOGS/build_player.log" | sort -u | head -30
    if grep -q "Shader error in" "$LOGS/build_player.log" 2>/dev/null; then
      grep "Shader error in" "$LOGS/build_player.log" | sort -u
      echo "player: FAILED - a shader does not compile"
      code=1
    fi
    mark "$code"
    exit $code ;;
  quick)
    NOTESTS=1 exec bash "$0" cycle ;;
  cycle)
    start=$(date +%s)
    # Builds/last_cycle.txt: whether the player in Builds/Dev is a good build of the code as it is — "running" while a
    # cycle is at it (a killed one leaves that), 0 only after the player step ran and all went well; a cycle without the
    # player step (NOPLAYER) that succeeds leaves what was there.
    mkdir -p "$ROOT/Builds"; was="$(cat "$ROOT/Builds/last_cycle.txt" 2>/dev/null || echo 1)"; [ "$was" = running ] && was=1
    echo running > "$ROOT/Builds/last_cycle.txt"; rm -f "$LOGS/cycle.log" 2>/dev/null
    # (a log of its own each run: a Unity stuck in its shutdown keeps the old cycle.log open — it cannot be deleted, and its
    # "[Cycle] done" would be read as this run's; copied to cycle.log at the end)
    clog="cycle_$(date +%s).log"
    # Unity now and then finishes the cycle (the log says "[Cycle] done" / "FAILED") and then never exits — stuck in its
    # own shutdown, a process Windows cannot even end (2026-11-30, twice after content builds). So it runs in the
    # background and is watched: two minutes after the cycle said its result, that result counts and we go on.
    if [ -z "${NOTESTS:-}" ]; then TEST_ASSEMBLIES="$(test_scope)"; [ "$TEST_ASSEMBLIES" = ALL ] && TEST_ASSEMBLIES=""; export TEST_ASSEMBLIES; TEST_CATEGORIES=""; [ -n "$TEST_ASSEMBLIES" ] && TEST_CATEGORIES="$(python "$ROOT/Tools/test_scope.py" --format exclude)"; export TEST_CATEGORIES; fi
    "$UNITY" -batchmode -nographics -projectPath "$P" -executeMethod Stealth.EditorTools.DevCycle.RunBatch ${FORCE:+-force} -logFile "$P/Logs/$clog" &
    upid=$!
    trap 'kill "$upid" 2>/dev/null' INT TERM
    said=0; stuck=0
    while kill -0 "$upid" 2>/dev/null; do
      if [ "$said" -eq 0 ] && grep -aqE "^\[Cycle\] (done|FAILED)" "$LOGS/$clog" 2>/dev/null; then said=$(date +%s); fi
      if [ "$said" -gt 0 ] && [ $(( $(date +%s) - said )) -gt 120 ]; then
        echo "cycle: Unity finished but did not exit in 2 min — its threads ended (Tools/kill_stuck_unity.ps1)"
        powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$ROOT/Tools/kill_stuck_unity.ps1")" "$(cat /proc/$upid/winpid 2>/dev/null || echo 0)" > /dev/null 2>&1
        stuck=1
        break
      fi
      sleep 5
    done
    if [ "$stuck" -eq 1 ]; then
      grep -aq "^\[Cycle\] done" "$LOGS/$clog" && code=0 || code=1
    else
      wait "$upid"; code=$?
    fi
    trap - INT TERM
    grep -E "error CS|Exception|\[Builder\] Assets built|\[Cycle\]" "$LOGS/$clog" | sed 's/^\[Cycle\] //' | awk '!seen[$0]++' | head -60
    # A shader that does not compile does not stop Unity's build: the player is made and draws the house with a broken
    # shader. So the cycle fails, and its stamp goes — the next cycle builds everything again (a scripts-only build would
    # compile no shader and print no error).
    [ -f "$LOGS/$clog" ] || { echo "cycle: Unity wrote no log (did it start?)"; code=1; }
    if grep -q "Shader error in" "$LOGS/$clog" 2>/dev/null; then
      grep "Shader error in" "$LOGS/$clog" | sort -u
      rm -f "$ROOT/Builds/Dev/dev_build_stamp.txt"
      echo "cycle: FAILED - a shader does not compile (the player was built with it: do not judge pictures by it)"
      code=1
    fi
    if [ "$code" -ne 0 ]; then echo "$code" > "$ROOT/Builds/last_cycle.txt"
    elif [ "${NOPLAYER:-}" = 1 ]; then echo "$was" > "$ROOT/Builds/last_cycle.txt"
    else echo 0 > "$ROOT/Builds/last_cycle.txt"; fi
    cp -f "$LOGS/$clog" "$LOGS/cycle.log" 2>/dev/null && rm -f "$LOGS/$clog" 2>/dev/null || echo "cycle: Logs/cycle.log is held by a stuck Unity — this run's log is Logs/$clog"
    echo "cycle: $(( $(date +%s) - start )) s, exit $code"
    exit $code ;;
  run)
    scenario="${2:-full}"; clients="${3:-0}"
    # The window size and mode a run is given are saved by Unity on quit, over the player's own (registry
    # HKCU\Software\DefaultCompany\USG): kept aside now and put back when this script ends, however it ends.
    prefs_backup="$ROOT/Builds/prefs_before_run.reg"
    if reg.exe export 'HKCU\Software\DefaultCompany\USG' "$(cygpath -w "$prefs_backup" 2>/dev/null || echo "$prefs_backup")" //y > /dev/null 2>&1; then
      trap 'reg.exe import "$(cygpath -w "$prefs_backup" 2>/dev/null || echo "$prefs_backup")" > /dev/null 2>&1' EXIT
    elif ! reg.exe query 'HKCU\Software\DefaultCompany\USG' > /dev/null 2>&1; then
      # no settings saved yet (a fresh machine): the run's own must not become the player's
      trap 'reg.exe delete "HKCU\Software\DefaultCompany\USG" //f > /dev/null 2>&1' EXIT
    fi
    # The player in Builds/Dev is whatever the last successful build left: after a failed cycle it is not what the
    # code is now (STALE=1 runs it anyway). And another running game shares the GPU and the window: its frame times
    # and pictures are not this run's (ALONGSIDE=1 runs next to it anyway).
    vdir="$(variant_dir "${BUILD:-dev}")"
    [ -n "$vdir" ] || { echo "run: BUILD=$BUILD is not a build variant (dev, release, devship, ship)"; exit 1; }
    # (PLAYERDIR=Builds/DevPerf: the measurement build in that folder is run — Builds/Dev's mark says nothing of it)
    pdir="${PLAYERDIR:-Builds/$vdir}"
    [ -f "$ROOT/$pdir/USG.exe" ] || { echo "run: no player in $pdir (${PLAYERDIR:+PLAYERDIR=$PLAYERDIR }BUILD=${BUILD:-dev} Tools/dev.sh player; the folder is given from the project's root)"; exit 1; }
    if [ "$vdir" = Dev ] && [ -z "${PLAYERDIR:-}" ] && [ -z "${STALE:-}" ] && [ -f "$ROOT/Builds/last_cycle.txt" ] && [ "$(cat "$ROOT/Builds/last_cycle.txt")" != "0" ]; then
      echo "run: the last cycle failed or is still running - the player is not a good build of the code (STALE=1 to run it anyway)"; exit 1
    fi
    if [ -z "${ALONGSIDE:-}" ] && tasklist 2>/dev/null | grep -qi "USG.exe"; then
      echo "run: another USG.exe is running - close it first (ALONGSIDE=1 to run next to it)"; exit 1
    fi
    # what the house and the render are like: the same for one window or a window per seed
    house=(${PEACEFUL:+-peaceful} ${LEVEL:+-level $LEVEL} ${HOSTILE:+-hostile} ${KINDS:+-kinds $KINDS} ${HOUSEKIND:+-housekind $HOUSEKIND} ${HOUSES:+-houses $HOUSES} ${SPECIALTY:+-specialty $SPECIALTY} ${TEXSIZE:+-texsize $TEXSIZE} ${PERFOFF:+-perfoff $PERFOFF} ${SHADOWBUDGET:+-shadowbudget $SHADOWBUDGET} ${LAMPBAKE:+-lampbake $LAMPBAKE} ${REBAKERAYS:+-rebakerays $REBAKERAYS} ${BAKERAYS:+-bakerays $BAKERAYS} ${SHOW:+-show $SHOW} ${DOORS:+-doors $DOORS} ${CRAWLS:+-crawls $CRAWLS} ${CORRIDORS:+-corridors $CORRIDORS} ${MOVERS:+-movers $MOVERS} ${ROOMS:+-rooms $ROOMS} ${ONLY:+-only $ONLY} ${LAMPSTATE:+-lampstate} ${PROFILE:+-profile $PROFILE} ${GLOBAL:+-global $GLOBAL} ${MYSETTINGS:+-mysettings} ${SMOOTHING:+-smoothing $SMOOTHING} ${SHAPESKIP:+-shapeskip $SHAPESKIP} ${NOSTREAM:+-nostream} ${POINTLAMPS:+-pointlamps} ${NOGRID:+-nogrid} ${NOFOCUS:+-nofocus} ${PART:+-part $PART} ${TIME:+-time $TIME} ${NOPROXIES:+-noshadowproxies} ${NOSHADOWCACHE:+-noshadowcache} ${MERGEZTEST:+-mergeztest $MERGEZTEST} ${SOFTSHADOWS:+-softshadows $SOFTSHADOWS} ${GFXAPI:+-force-$GFXAPI} ${DEPTHPRIMING:+-depthpriming $DEPTHPRIMING} ${TRACESHADERS:+-traceshaders $TRACESHADERS})
    if [ -n "${SEEDS:-}" ] && [ "$clients" -eq 0 ]; then
      # one quiet window per seed, all at once: shots in Builds/shots/<scenario>_<seed>, logs in Builds/host_<seed>.log
      exe="$ROOT/$pdir/USG.exe"
      pids=()
      port=7790
      for seed in ${SEEDS//,/ }; do
        dir="$ROOT/Builds/shots/${scenario}_$seed"; rm -rf "$dir"; mkdir -p "$dir"
        port=$((port + 1))   # each window hosts on its own UDP port
        python "$ROOT/Tools/launch_quiet.py" "$exe" -nosteam -host-local -port $port -autotest "$scenario" -seed "$seed" "${house[@]}"           -shotdir "$(cygpath -w "$dir" 2>/dev/null || echo "$dir")" -screen-width ${RESW:-1280} -screen-height ${RESH:-720} -screen-fullscreen 0           -logFile "$P/Builds/host_$seed.log" &
        pids+=($!)
      done
      for pid in "${pids[@]}"; do wait "$pid"; done
      for seed in ${SEEDS//,/ }; do
        echo "== seed $seed"
        grep -h -E "AUTOTEST" "$ROOT/Builds/host_$seed.log" | grep -v screenshot
        grep -h -i -E "exception" "$ROOT/Builds/host_$seed.log" | sort | uniq -c | head -5
        python "$ROOT/Tools/shot_tones.py" "$ROOT/Builds/shots/${scenario}_$seed" 2>/dev/null || true
      done
      exit 0
    fi
    shots="$P/Builds/shots/$scenario"
    rm -rf "$ROOT/Builds/shots/$scenario"; mkdir -p "$ROOT/Builds/shots/$scenario"
    exe="$ROOT/$pdir/USG.exe"
    rm -f "$ROOT"/Builds/client*.log
    linger=""; [ "$clients" -gt 0 ] && linger="-autotest-linger"
    cscenario="client"; [ "$scenario" != "full" ] && cscenario="$scenario"
    # Muted and behind other windows (the developer keeps working); SOUND=1 / FRONT=1 to hear / watch it.
    launch=(python "$ROOT/Tools/launch_quiet.py" "$exe")
    [ -n "${FRONT:-}" ] && launch=("$exe")
    extra=(); [ -n "${SOUND:-}" ] && extra+=(-autotest-sound); [ -n "${FRONT:-}" ] && extra+=(-autotest-front)
    "${launch[@]}" $([ -z "${STEAM:-}" ] && echo -nosteam) -host-local "${extra[@]}" -autotest "$scenario" $linger ${SEED:+-seed $SEED} "${house[@]}" -shotdir "$shots" -screen-width ${RESW:-1280} -screen-height ${RESH:-720} -screen-fullscreen ${FULLSCREEN:-0} -logFile "$P/Builds/host.log" &
    pids=($!)
    for i in $(seq 1 "$clients"); do
      sleep 5
      "${launch[@]}" -nosteam -join-local 127.0.0.1 "${extra[@]}" -autotest "$cscenario" -shotdir "$shots" -screen-width ${RESW:-1280} -screen-height ${RESH:-720} -screen-fullscreen 0 -logFile "$P/Builds/client$i.log" &
      pids+=($!)
    done
    for pid in "${pids[@]}"; do wait "$pid"; done
    shopt -s nullglob
    logs=("$ROOT/Builds/host.log" "$ROOT"/Builds/client*.log)
    grep -h -E "AUTOTEST" "${logs[@]}" | grep -v screenshot
    grep -h -i -E "exception|error" "${logs[@]}" | grep -v -i -E "memorysetup|d3d12|licens" | sort | uniq -c | head -20
    # where the pictures sit in tone and colour (tones.txt beside them; a line here): Tools/shot_tones.py
    python "$ROOT/Tools/shot_tones.py" "$ROOT/Builds/shots/$scenario" 2>/dev/null || true
    ls "$ROOT/Builds/shots/$scenario" ;;
  *) echo "usage: $0 cycle|quick|tests|assets|player|ward|run <scenario> [clients]"; exit 1 ;;
esac
