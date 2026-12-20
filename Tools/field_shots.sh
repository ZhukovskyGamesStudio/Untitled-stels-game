#!/bin/bash
# What robots and cameras sense and the light they shine, in a dark corridor (Stealth → Field Pictures) →
# Logs/fields/<robot>_{base,beam,zone,both,litbase,lit}.png, then measured by Tools/field_check.py. ONLY=worker,warden.
# DEVICES=1 — lasers, lidars, turret, plate, camera, motion sensor, calm and alarmed → Logs/fields/device_*.png.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
ONLY="$ONLY" DEVICES="$DEVICES" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.FieldShots.Batch -logFile "$P/Logs/fields.log"
code=$?
grep -E "error CS|Exception|Shader error|\[Fields\]" "$P/Logs/fields.log" | grep -v "^Stealth\|UnityEngine" | head -60
[ $code -eq 0 ] && [ "$DEVICES" != 1 ] && python "$P/Tools/field_check.py"
exit $code
