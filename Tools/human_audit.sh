#!/bin/bash
# The rigged humans' audit (Stealth → Human Rig Audit) in batch: Logs/human_audit.txt, pictures in Logs/poses/_audit.
# TRY=1: the game's side is a fresh copy configured by the builder's code as it is now (before rebuilding the assets).
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
U7C="/c/Program Files/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"; U7D="/d/Apps/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"  # (this machine or the colleague's)
UNITY="${UNITY:-$([ -e "$U7C" ] && echo "$U7C" || echo "$U7D")}"
HUMAN_AUDIT_TRY="${TRY:-0}" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanRigAudit.Batch -logFile "$P/Logs/human_audit.log"
code=$?
grep -E "error CS|Exception" "$P/Logs/human_audit.log" | head -20
cat "$P/Logs/human_audit.txt"
exit $code
