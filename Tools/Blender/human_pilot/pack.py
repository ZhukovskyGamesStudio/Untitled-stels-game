"""The finished pieces as the game's files: every mesh on the figure's skeleton with the character editor's sliders (morphs.py),
the wardrobe's names and the maps beside them.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/pack.py -- <trial folder> base|<item> …
Reads <trial>/head.blend, brows.blend, items/<item>.blend (its objects are named after the game's parts: Outfit, AccentBand, Hair …)
and maps/; writes <trial>/Models/Humans/human_base.fbx (the body, what the base wears, the takes), human_base__<item>.fbx, their
.json, and <trial>/Textures/Humans/."""
import json
import os
import shutil
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import game  # noqa: E402
import hair  # noqa: E402
import human  # noqa: E402
import sew  # noqa: E402
import under  # noqa: E402
from humanlib import anim, build  # noqa: E402
from morphs import FAINT, add_shapes  # noqa: E402

STIFF = ("feet",)                            # (a shoe keeps its last whatever the build)
CARDS = ("Hair", "Brows")
KINDS = ("base", "normal", "mask")


def objects(path, names=None):
    with bpy.data.libraries.load(path) as (there, here):
        here.objects = [n for n in there.objects if names is None or n in names]
    out = [o for o in here.objects if o is not None and o.type == "MESH"]
    for o in out:
        bpy.context.scene.collection.objects.link(o)
        o.hide_render = False
    return out


def rename(o, name):
    o.name = o.data.name = name
    if o.name != name:
        raise SystemExit(f"{name}: there are two of them")


def fits(o, maps, stem):
    """Stops where a mesh was unwrapped anew after its maps were painted."""
    path = os.path.join(maps, stem + ".layout")
    if "layout" in o and (not os.path.exists(path) or open(path).read() != str(o["layout"])):
        raise SystemExit(f"{stem}: its maps were painted for another layout — run paint.py again")


def drawn_in(folder, o, style):
    """A hairstyle's shape under a head torch's straps (under.strapped): the game sets it while the torch is worn."""
    skin, = objects(os.path.join(folder, "head.blend"), ("skin",))
    head = hair.Head(skin)
    bpy.data.objects.remove(skin)
    x = sew.points(o)
    to = under.strapped(head, o, style)
    still = np.linalg.norm(to - x, axis=1) < FAINT
    o.shape_key_add(name=under.STRAP, from_mix=False).data.foreach_set("co", np.where(still[:, None], x, to).astype(np.float32).ravel())


def dressed(folder, item, rig):
    """An item's meshes on the skeleton, with their shapes: [objects]."""
    slot = human.ITEMS.setdefault(item.split("@")[0], ("hair", None))[0]   # (the styles human.py never made)
    out = objects(os.path.join(folder, "items", item + ".blend"))
    maps, own = os.path.join(folder, "maps"), any(not o.name.startswith(CARDS) for o in out)
    for o in out:
        fits(o, maps, item)
        rename(o, f"{o.name}.{slot}")
        if slot not in STIFF and o.data.shape_keys is None:
            has = o.data.attributes
            add_shapes(o, about=sew.points(o, "under") if "under" in has else None, hang=game.number(o, "hang") if "hang" in has else None,
                       **(dict(rides=game.number(o, "rides"), way=json.loads(o["way"])) if "way" in o else {}))
        if slot == "hair" and "@" not in item:
            drawn_in(folder, o, item)
        put(o, rig)
    if own:
        for k in KINDS:
            shutil.copy(os.path.join(maps, f"{item}_{k}.png"), os.path.join(human.TEXTURES, f"human_base__{item}_outfit_{k}.png"))
    return out


def put(o, rig):
    o.parent = rig
    o.modifiers.new("Rig", "ARMATURE").object = rig
    report = build.audit_report(o, open_ok=True)
    bad = {k: n for k, n in report["hard"].items() if n and k != "open_edges"}
    if o.name.startswith(CARDS):                                           # (cards: two on the same edge are no fault)
        bad = {k: n for k, n in bad.items() if k in ("unweighted", "over_four", "loose")}
    if bad:
        raise SystemExit(f"{o.name}: a broken mesh: {bad}")


def looks(out):
    """What the game's hair material asks of an item (its sidecar's): how much it shines, which picture its cards are cut out of."""
    return {k: o[k] for o in out for k in ("sheen", "strands") if k in o}


def tell(what, out):
    n = 0
    for o in out:
        o.data.calc_loop_triangles()
        n += len(o.data.loop_triangles)
        print(f"PACK {what} {o.name}: {len(o.data.loop_triangles)} triangles, {len(o.data.shape_keys.key_blocks) - 1 if o.data.shape_keys else 0} shapes")
    print(f"PACK {what}: {n} triangles")


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    folder = os.path.abspath(args[0])
    human.OUT, human.TEXTURES = os.path.join(folder, "Models", "Humans"), os.path.join(folder, "Textures", "Humans")
    os.makedirs(human.OUT, exist_ok=True)
    os.makedirs(human.TEXTURES, exist_ok=True)
    for what in args[1:]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.render.fps = anim.FPS
        anim.use_figure(True)
        rig = anim.skeleton()
        if what != "base":
            out = dressed(folder, what, rig)
            tell(what, out)
            human.export_item(rig, out, "base", what, **looks(out))
            continue
        out = []
        for o in objects(os.path.join(folder, "head.blend")) + objects(os.path.join(folder, "brows.blend")):
            if o.name == "lashes":                                         # (they ride with every brow: hair.py)
                bpy.data.objects.remove(o)
                continue
            rename(o, {"skin": "AccentHead", "eyes": "Sclera"}.get(o.name, o.name))
            put(o, rig)
            out.append(o)
        for item in human.DEFAULTS["base"]:
            out += dressed(folder, item, rig)
        tell("base", out)
        for k in KINDS + ("soft_base", "paint1", "paint2", "paint3"):
            shutil.copy(os.path.join(folder, "maps", f"skin_{k}.png"), os.path.join(human.TEXTURES, f"human_base_skin_{k}.png"))
        for k in ("strands", "locks"):
            shutil.copy(os.path.join(folder, "maps", k + ".png"), os.path.join(human.TEXTURES, f"hair_{k}.png"))
        anim.animate(rig)
        human.export(rig, out, "base")
        path = os.path.join(human.OUT, "human_base.json")
        with open(path, encoding="utf-8") as f:
            car = json.load(f)
        with open(path, "w", encoding="utf-8") as f:
            json.dump({**car, **looks(out)}, f, indent=1)


main()
