#!/bin/bash
# Rebuilds the game's human (the base model, its skin and takes) and the wardrobe with Tools/Blender/human_pilot and puts them into the game.
#   Tools/human_rebuild.sh                        -> everything (hours: most of it the clothes hanging)
#   FROM=tailor Tools/human_rebuild.sh            -> everything but the hanging: a slider, the skeleton, the weights changed
#   Tools/human_rebuild.sh base                   -> human_base.fbx alone: a take changed (anim.py)
#   Tools/human_rebuild.sh head shirt afro@hat    -> these; build.sh says what each is and what it goes through
#   JOBS=8 Tools/human_rebuild.sh hair            -> every hairstyle with its cuts under hats, and the beard: a hat's edge changed, a neck (collars.py first), the atlas (then: head hair)
#   TRIAL=<folder> Tools/human_rebuild.sh shirt   -> built there and left there, the game untouched (to look: human_beside.py, human_layers.py …)
# Between runs the steps' files (the hung cloth, the head, the maps) stay in Logs/human_build: an item is built on those of the others, so a
# computer without that folder begins with everything. What a run built and could not hand over (another item failed) goes in with the next.
# Then: Tools/dev.sh humans (the prefabs), the human tests; Tools/human_audit.sh if the takes or the skeleton changed.
set -e -o pipefail
P="$(cd "$(dirname "$0")/.." && pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
export BLENDER
to="${TRIAL:-$P/Logs/human_build}"
taken="$to/.taken"                                                     # when the game last took its files
bash "$P/Tools/Blender/human_pilot/build.sh" "$to" "$@"                # (ends here with a list when anything failed: the game keeps its files)
what=("$@"); [[ " $* " == *" hair "* ]] && what=()
[ -n "$TRIAL" ] || { [ -e "$taken" ] || touch -d 2000-01-01 "$taken"; what=(); }                       # (what the game gets is looked at whole)
"$BLENDER" -b --factory-startup --python-exit-code 1 --python "$P/Tools/Blender/human_pilot/check.py" -- "$to" "${what[@]}" | grep -E "^FAULT|^NEW|^TRIANGLES|^CHECK"
if [ -z "$TRIAL" ]; then
    touch "$taken.now"
    for kind in Models Textures; do
        find "$to/$kind/Humans" -type f -newer "$taken" -exec cp -t "$P/Assets/_Game/Art/$kind/Humans/" {} +
    done
    mv "$taken.now" "$taken"
fi
