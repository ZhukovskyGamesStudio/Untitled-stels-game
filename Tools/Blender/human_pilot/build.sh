#!/usr/bin/env bash
# The game's human and the whole wardrobe, built step by step into a trial folder (outside Assets):
#   build.sh <trial folder>                      everything (about two hours: most of it the clothes hanging)
#   build.sh <trial folder> <item> …             these items from their first step on, and "base" last if an item rides in it;
#                                                "head": the head, its maps, the brows, the stubble, and "base" with them; "base": the figure's own file;
#                                                a hairstyle under a hat: bob@beret, afro@hat; "hair": every hairstyle with its cuts under hats, and the beard
# What each item goes through, every step reading what those before it wrote:
#   dress     clothes hung on the figure (4–25 min each)   → cloth/<garment>.blend     (jeans first: the tops lie over them; then cargo: a coat's skirts do)
#   tailor    their game meshes and weights                → items/<item>.blend, <item>.npz       (shoes: tailor alone)
#   hats, headphones                                       → the same two
#   paint     the maps (after every one of these: a layout is not the same twice)      → maps/<item>_*.png
#   skin      the skin's and the eyes' maps, the masks     → maps/skin_*.png
#   strands   the hair's atlases                           → maps/strands.png, locks.png (the hairstyles')
#   head      skin, eyes, lashes                           → head.blend
#   hair      brows, stubble; cuts: the hairstyles, the beard   → brows.blend, items/…
#   pack      as the game's files                          → Models/Humans, Textures/Humans
# JOBS=3: how many Blenders at once. FROM=tailor|paint|pack: begin there (the cloth, the mesh, the maps are there already).
# Logs: <trial>/logs/<step>_<item>.log. Ends with 1 and a list when anything failed (a failed item's old file is taken away).
# To look: heads.py, or human_beside.py models=… textures=…
set -o pipefail
here="$(cd "$(dirname "$0")" && pwd -W 2>/dev/null || pwd)"
blender="${BLENDER:-/c/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe}"
[ -n "$1" ] || { sed -n '2,20p' "$0"; exit 2; }
to="$1"; shift
mkdir -p "$to/maps" "$to/logs"; to="$(cd "$to" && pwd -W 2>/dev/null || pwd)"
export PYTHONUTF8=1
STEPS=(dress tailor paint pack)
first=-1; for k in 0 1 2 3; do [ "${STEPS[$k]}" = "${FROM:-dress}" ] && first=$k; done
[ $first -ge 0 ] || { echo "FROM is one of: ${STEPS[*]}"; exit 2; }

TROUSERS="jeans slacks cargo wide joggers flares"
TOPS="hoodie shirt vest jumper parka tracksuit trench"
SHOES="sneakers red_sneakers boots flats"
HATS="beanie cap beret torch glasses"
CUTS="messy crop buzz bun bob"                                               # (each with a file of its own for every hat)
GROWN="long veil curtains sidepart layered loose wavy flipped shag feathered ringlets curls ringed coils antennae rolls bouffant sweep dreads neatbun highbun topknot frontbun loops pineapple mohawk tousled chopped close fade undercut quiff flames halves forelock cornrows afro short_afro ponytail"          # (one for all hats)
OWN="hoodie jeans sneakers messy"                                            # (what the base wears rides in its file: HumansBuilder makes no item of it)

has() { case " $1 " in *" $2 "*) true ;; *) false ;; esac; }
b() { "$blender" -b --factory-startup --python-exit-code 1 --python "$here/$1.py" -- "$to" "${@:2}"; }
step() {  # step <name> <item> <command …>: its log, a line when it fails
    local log="$to/logs/$1_$2.log"
    "${@:3}" > "$log" 2>&1 || { echo "FAILED $1 $2: $(grep -E 'rror|broken' "$log" | grep -v 'Error: script failed' | tail -1) ($log)"; return 1; }
}
from() {  # from <step> <item> <command …>: unless the build begins later
    local k; for k in 0 1 2 3; do [ "${STEPS[$k]}" = "$1" ] && [ $k -lt $first ] && return 0; done
    local name="$4"; [ "$1" = paint ] && name=paint
    step "$name" "$2" "${@:3}"
}
painted() { from paint "$1" python "$here/paint.py" "$to" "$to/maps" "$1"; }
make() {
    local i="$1" style="${1%@*}"
    if has "$TROUSERS $TOPS" "$i"; then from dress "$i" b dress "$i" && from tailor "$i" b tailor "$i" && painted "$i"
    elif has "$SHOES" "$i"; then from tailor "$i" b tailor "$i" && painted "$i"
    elif has "$HATS" "$i"; then from tailor "$i" b hats "$i" && painted "$i"
    elif [ "$i" = headphones ]; then from tailor "$i" b headphones && painted "$i"
    elif has "$CUTS $GROWN beard" "$style"; then from tailor "$i" b cuts "$i"
    elif [ "$i" != stubble ] && [ "$i" != base ]; then echo "no such item: $i"; return 1               # (these two: made with the head)
    fi
}
packed() {  # what the base wears is packed with it
    rm -f "$to/Models/Humans/human_base${2-__$1}".{fbx,json}
    has "$OWN" "$1" && return 0
    step pack "$1" b pack "$1" && echo "$1: $(grep -E "^PACK $1: " "$to/logs/pack_$1.log" | tail -1 | sed 's/.*: //')"
}
one() {
    local own="__$1"; [ "$1" = base ] && own=
    { make "$1" && packed "$1" "$own"; } || { rm -f "$to/Models/Humans/human_base$own".{fbx,json}; echo "$1" >> "$to/logs/failed"; }
}
all() { local i; for i in "$@"; do while [ "$(jobs -rp | wc -l)" -ge "${JOBS:-3}" ]; do sleep 1; done; one "$i" & done; wait; }
stop() { echo "NOT BUILT: $(sort -u "$to/logs/failed" | tr '\n' ' ')"; exit 1; }
figure() { step skin all python "$here/skin.py" "$to/maps" && step strands all python "$here/strands.py" "$to/maps" && step locks all python "$here/locks.py" "$to/maps" && step head all b head && step hair all b hair || { echo head >> "$to/logs/failed"; stop; }; }

mkdir "$to/.lock" 2>/dev/null || { echo "another build runs in $to (or was killed: then remove $to/.lock)"; exit 1; }
trap 'rmdir "$to/.lock"' EXIT
rm -f "$to/logs/failed"
hairs() { echo beard $(for c in $CUTS; do echo $c $c@beret $c@beanie $c@cap; done) $(for c in $GROWN; do echo $c $c@hat; done); }
words=("$@"); set --                                                         # (each once: two Blenders at one item would write one file)
for i in "${words[@]}"; do [ "$i" = hair ] && i="$(hairs)"; for w in $i; do has "$*" "$w" || set -- "$@" "$w"; done; done
if [ $# -eq 0 ]; then
    [ $first -ge 2 ] || figure
    set -- $TROUSERS $TOPS $SHOES $HATS headphones stubble $(hairs) base
elif has "$*" head; then figure
fi
rest=(); base=
for i in jeans cargo; do has "$*" "$i" && one "$i"; done               # (what the others hang over comes first)
for i in "$@"; do
    case "$i" in head) base=1; rest+=(stubble) ;; base) base=1 ;; jeans|cargo) ;; *) rest+=("$i") ;; esac
    has "$OWN" "$i" && base=1
done
[ -s "$to/logs/failed" ] && stop
all "${rest[@]}"
for i in $OWN; do [ -s "$to/logs/failed" ] && grep -qx "$i" "$to/logs/failed" && base= && echo "the base is not packed: its $i failed"; done
[ -n "$base" ] && one base
[ -s "$to/logs/failed" ] && stop
exit 0
