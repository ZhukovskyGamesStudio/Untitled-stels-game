#!/bin/bash
# Rebuilds the game's human (the base model) and its wardrobe items with Tools/Blender/human.py, several at once.
#   Tools/human_rebuild.sh                  -> the base and every wardrobe item (each its own Blender, JOBS at a time)
#   Tools/human_rebuild.sh base shirt vest  -> only these (base = human_base.fbx; an item = human_base__<item>.fbx;
#                                              a hair under a hat: bob@beret)
#   Tools/human_rebuild.sh hairpack         -> the sculpted hairstyles (human_hairpack.py, all in one Blender, ~2 min; after the hats)
# Logs: Logs/human_build/<what>.log (the TOPO / CLEAN lines) and .json (the audit report, human.write_report).
# Then: Tools/dev.sh humans (the prefabs), the human tests; Tools/human_audit.sh if the takes or the skeleton changed.
P="$(cd "$(dirname "$0")/.." && pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
JOBS="${JOBS:-6}"
OUT="${OUT:-$P/Assets/_Game/Art/Models/Humans}"      # (OUT=<folder>/Models/Humans: a trial build beside the game's; its maps go to <folder>/Textures/Humans)
mkdir -p "$P/Logs/human_build"
if [ $# -eq 0 ]; then
    set -- base $(python - "$P" <<'PY'
import ast, sys
src = open(sys.argv[1] + "/Tools/Blender/human.py", encoding="utf-8").read()
tree = ast.parse(src)
val = lambda name: next(ast.literal_eval(n.value) for n in tree.body if isinstance(n, ast.Assign) and getattr(n.targets[0], "id", "") == name)
items, defaults = val("ITEMS"), val("DEFAULTS")
own = [n for n in items if n not in defaults["base"]]
hair = [n for n, (slot, _) in items.items() if slot == "hair"]
print(" ".join(own + [f"{h}@{hat}" for h in hair for hat in ("beret", "beanie", "cap")] + ["hairpack"]))
PY
)
fi
once() {
    if [ "$1" = base ]; then
        "$BLENDER" -b --factory-startup --python-exit-code 1 --python "$P/Tools/Blender/human.py" -- "$OUT" base > "$2" 2>&1 &&
            python "$P/Tools/Blender/human_skin_maps.py" "$(dirname "$(dirname "$OUT")")/Textures/$(basename "$OUT")" >> "$2" 2>&1     # (his skin: painted, not baked)
    elif [ "$1" = hairpack ]; then
        "$BLENDER" -b --factory-startup --python-exit-code 1 --python "$P/Tools/Blender/human_hairpack.py" -- "$OUT" all > "$2" 2>&1
    else
        "$BLENDER" -b --factory-startup --python-exit-code 1 --python "$P/Tools/Blender/human.py" -- "$OUT" base "item=$1" > "$2" 2>&1
    fi
}
run() {
    local what="$1" log="$P/Logs/human_build/${1}.log"
    # (with several at once a baked map's write now and then fails — "Could not write image": once more, alone of it)
    once "$what" "$log" || { grep -q "Could not write image\|Errno 22" "$log" && once "$what" "$log"; }
    echo "$what: $([ $? -eq 0 ] && echo ok || echo FAILED) $(grep -E '^(DONE|ITEM|HAIR)' "$log" | tail -1)"
}
pack=""
for what in "$@"; do
    [ "$what" = hairpack ] && { pack=1; continue; }        # (last: it reads the hats' files)
    while [ "$(jobs -rp | wc -l)" -ge "$JOBS" ]; do sleep 2; done
    run "$what" &
done
wait
[ -n "$pack" ] && run hairpack
grep -l "SURFACE LOST\|TOPOLOGY ERRORS" "$P"/Logs/human_build/*.log 2>/dev/null | sed 's/^/CHECK: /'
