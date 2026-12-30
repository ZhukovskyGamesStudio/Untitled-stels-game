#!/usr/bin/env bash
# Bakes every piece of furniture's own maps (Tools/Blender/shapebake.py): runs the furniture scripts with SHAPEBAKE=all,
# two at a time, and writes Logs/shapebake/<script>.log. Hours of CPU. Then: Tools/dev.sh assets (the builder lists the
# pictures in Data/ShapeLibrary) and REBUILD=<the props> so their prefabs name their slices.
#   Tools/Blender/shapebake_all.sh [script ...]        (default: all the furniture scripts)
#   ONLY=a,b (bake only these models; the scripts still write every FBX: revert the others)   SIZE=2048 (the pictures' side; the game's arrays want one size and read it full, half or a quarter)   JOBS=3
set -u
cd "$(dirname "$0")/../.."
. "$(dirname "${BASH_SOURCE[0]}")/../paths.sh"  # UNITY, BLENDER
SCRIPTS=("$@")
[ ${#SCRIPTS[@]} -eq 0 ] && SCRIPTS=(rooms2_work rooms2_tech rooms2_home rooms2_body rooms2_fun rooms2_special rooms_paper rooms_fit rooms_fun rooms_wet hospital garage apartments poi kitchen \
    office_seating office_seating2 office_storage office_storage2 office_desks upholstery bins wall_units tech_units misc_designed office_tables office_shelves office_boards home_beds hospital_ward hospital_ward_bed hospital_ward_bay hospital_theatre bathrooms garage_shop home_appliances home_kitchen gym game_room control_desks server_room library lobby_hall studio studio2 rest_rooms doors storage fittings)
mkdir -p Logs/shapebake
run() {
    local s=$1
    SHAPEBAKE="${ONLY:-all}" SHAPEBAKE_SIZE="${SIZE:-2048}" "$BLENDER" -b --factory-startup --python-exit-code 1 \
        --python "Tools/Blender/$s.py" -- Assets/_Game/Art/Models > "Logs/shapebake/$s.log" 2>&1
    echo "$s: exit $? — $(grep -c '^SHAPEBAKE [a-z]' "Logs/shapebake/$s.log") baked, $(grep -c 'SHAPEBAKE FAILED' "Logs/shapebake/$s.log") failed"
}
i=0
for s in "${SCRIPTS[@]}"; do
    run "$s" &
    i=$((i + 1))
    if [ $((i % ${JOBS:-3})) -eq 0 ]; then wait; fi
done
wait
# the bake writes RGB: the models' own sheen pattern goes back into the masks' alpha
python "$(dirname "$0")/../Art/shape_story.py" ${ONLY//,/ }
echo "ALL DONE"
