#!/usr/bin/env bash
# Watches a long job for a hang (2026-12-01): prints a line when none of the given files has changed for MINUTES, and
# keeps watching (one alert per stall); exits when the files have not existed for 2 minutes or STOPFILE appears.
#   Tools/watch_hang.sh 8 'Logs/cycle_*.log' Builds/host.log     (patterns in quotes: matched anew every round)
# Meant to run under Claude Code's Monitor tool: each printed line is a notification.
set -u
MIN="${1:?minutes}"; shift
limit=$((MIN * 60))
stalled=0
missing=0
LIFE="${WATCH_LIFE:-1900}"   # seconds: a watch never outlives its monitor (30 minutes at most), whose stop on Windows leaves it running
start=$(date +%s)   # (files left from an earlier run do not count: idle time starts no earlier than the watch)
while true; do
  # (one stat for all the files: one a file was thousands of processes a round � the watches of a day, each left running
  # when its monitor was stopped, took the processor from the runs being measured, 2026-12-16)
  newest=$(stat -c %Y $* 2>/dev/null | sort -n | tail -1); newest=${newest:-0}
  now=$(date +%s)
  if [ "$newest" -eq 0 ]; then
    missing=$((missing + 1))
    [ "$missing" -ge 4 ] && { echo "watch: none of the files exists — stopping"; exit 0; }
  else
    missing=0
    [ "$newest" -lt "$start" ] && newest=$start
    idle=$((now - newest))
    if [ "$idle" -ge "$limit" ] && [ "$stalled" -eq 0 ]; then
      busy=$(tasklist 2>/dev/null | grep -iE "Unity.exe|USG.exe|qrenderdoc" | awk '{print $1}' | sort | uniq -c | tr '\n' ' ')
      echo "watch: HANG? no log change for $((idle / 60)) min ($*) — processes: ${busy:-none}"
      stalled=1
    elif [ "$idle" -lt "$limit" ] && [ "$stalled" -eq 1 ]; then
      echo "watch: moving again"
      stalled=0
    fi
  fi
  [ $((now - start)) -ge "$LIFE" ] && exit 0
  [ -n "${STOPFILE:-}" ] && [ -e "$STOPFILE" ] && exit 0
  sleep 30
done
