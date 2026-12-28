#!/bin/bash
# The hands at work on the game's own things (Stealth → Human Work Films) in batch: a door pushed (door) and pulled (door_pull), shut from
# its doorway (door_shut) and from the side its leaf swings to (door_shut_ahead), a grille unscrewed from its front (grille) and from its back (grille_back), a console typed at from its chair
# before three monitors (console), six (console_six) and one (console_one), and standing (console_stand), a map read at one (map) and at a kiosk (map_kiosk), a safe's code crouched (code) and standing (code_stand), its dial (dial), a charging room's power dial (power), furniture knocked open (hit_fist, hit_fist_high, hit_kick, hit_kick_left, hit_hip, hit_head, hit_slap),
# things used with one press (drawer, drawer_low, drawer_shut, cupboard, cupboard_shut, a sink's (sink), a washing machine's door (washer), a wall cabinet (wall_open, wall_shut), door_slide, door_street, van_cab, van_slide, van_rear, hatch, vault, gate_lever, switch, grate) → Logs/poses/_work/<who>_<scene>.mp4
# (above: out of the person's own eyes; below: as a teammate sees it, close up). ONLY=door,grille — these; WHO=testing — another person; WEAR=parka,cargo — these over their own clothes; FPS=60 — so many frames a second (30).
# The log Logs/work.log ([WorkFrame]) says every frame how far the hands are off their places.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
ONLY="$ONLY" WHO="$WHO" WEAR="$WEAR" FPS="$FPS" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanWorkSheet.Batch -logFile "$P/Logs/work.log"
code=$?
grep -E "error CS|Exception|\[Work\]" "$P/Logs/work.log" | grep -v "^Stealth\|UnityEngine" | head -60
exit $code
