"""Do the built files keep what the game asks of them? What its tests ask (HumanRigTests, HumanLookTests, WardrobeTests), before any Unity.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/check.py -- <trial folder> [item …]

Every item of the game's folder is there (one that is new to it is only named); parts are named as the game paints them; every point has one to four of the skeleton's
bones, summing to one; the character editor's shapes are on everything but the shoes, every one moves the figure, and what lies within 8 mm of
the skin goes with it to 4 mm; every hairstyle not cut for a hat has its shape under a head torch's straps; the base's hair runs across its cards; the maps are beside it. Prints a line per fault, the triangles, and ends with 1 on any."""
import glob
import json
import os
import re
import sys

import bpy
import numpy as np
from mathutils.kdtree import KDTree

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import under  # noqa: E402
from humanlib.morph import PAINTS  # noqa: E402  (sliders of colour alone)

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = os.path.join(HERE, "..", "..", "..", "Assets", "_Game")
PARTS = re.compile(r"(Outfit|AccentBand|EyeDetails|Hair)\.(top|bottom|feet|head|eyes|hair|beard)$")
OF_BASE = {"AccentHead", "Sclera", "Brows0", "Brows1", "Brows2", "Brows3"}
NEAR, APART = 0.008, 0.004                                                  # (HumanLookTests: Near, Lag — the most a spot may lag)
STEEP = {"sex_face": 0.006}                                                 # (a whole face's form at once is steeper from one point to the next: no hair sinks by it)
LEAST, ONE_WAY = 0.001, {"nose_hump-", "lid-", "soft-"}                       # (a slider moves the figure at least so far; those with nothing at that end)
BUDGET = 60000                                                             # (HumanRigTests: a player's triangles, all brows counted)
faults = []


def fault(*what):
    faults.append(" ".join(str(w) for w in what))
    print("FAULT", faults[-1], flush=True)


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path, use_anim=False)
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    return rig, [o for o in bpy.data.objects if o.type == "MESH"]


def shapes(o):
    """(points, {shape: moves}) in the world."""
    m = np.array(o.matrix_world)[:3]
    n = len(o.data.vertices)
    keys = o.data.shape_keys.key_blocks if o.data.shape_keys else []
    co = np.empty(n * 3)
    (keys[0].data if keys else o.data.vertices).foreach_get("co", co)
    at, moves = co.reshape(-1, 3).copy(), {}
    for k in keys[1:]:
        k.data.foreach_get("co", co)
        moves[k.name] = (co.reshape(-1, 3) - at) @ m[:, :3].T
    return at @ m[:, :3].T + m[:, 3], moves


def weighed(what, o, bones):
    names = [g.name for g in o.vertex_groups]
    strange = set(names) - bones
    if strange:
        fault(what, o.name, "bones the skeleton has not:", sorted(strange))
    n = np.array([(sum(g.weight > 1e-4 for g in v.groups), sum(g.weight for g in v.groups)) for v in o.data.vertices])
    if n[:, 0].min() < 1 or n[:, 0].max() > 4 or np.abs(n[:, 1] - 1).max() > 0.02:
        fault(what, o.name, f"weights: {n[:, 0].min():.0f}–{n[:, 0].max():.0f} bones a point, sums {n[:, 1].min():.3f}–{n[:, 1].max():.3f}")


def main():
    folder, *only = sys.argv[sys.argv.index("--") + 1:]
    models, maps = os.path.join(folder, "Models", "Humans"), os.path.join(folder, "Textures", "Humans")
    side = json.load(open(os.path.join(models, "human_base.json"), encoding="utf-8"))
    asked = {"sex", "sex_face"} | {p + s for p in side["params"] if p not in PAINTS and p != "sex_face" for s in "+-"}
    own = set(side["items"].values())
    part, only = bool(only), [i for i in only if i not in own | {"head", "base"}]                          # (the base is checked every time)
    names = lambda d: {os.path.basename(p)[len("human_base__"):-4] for p in glob.glob(os.path.join(d, "human_base__*.fbx"))}      # noqa: E731
    game, here = names(os.path.join(GAME, "Art", "Models", "Humans")), names(models)
    if not part:
        for lost in sorted(game - here - own):
            fault(lost, "is in the game and not here")
        for more in sorted(here - game):
            print(f"NEW {more}: is here and not in the game yet")
    rig, parts = load(os.path.join(models, "human_base.fbx"))
    bones = {b.name for b in rig.data.bones}
    skin_at, skin = shapes(next(o for o in parts if o.name == "AccentHead"))
    tree = KDTree(len(skin_at))
    for i, p in enumerate(skin_at):
        tree.insert(p, i)
    tree.balance()
    counts = {}
    for item in ["base", *(only if part else sorted(here))]:
        if item != "base":
            rig, parts = load(os.path.join(models, f"human_base__{item}.fbx"))
            car = json.load(open(os.path.join(models, f"human_base__{item}.json"), encoding="utf-8"))
            if car.get("item") != item or not parts:
                fault(item, "its .json names", car.get("item"), "—", len(parts), "parts")
        total, most = 0, {}
        for o in parts:
            o.data.calc_loop_triangles()
            total += len(o.data.loop_triangles)
            whole = PARTS.match(o.name)
            if not whole and not (item == "base" and o.name in OF_BASE):
                fault(item, o.name, "is no part the game knows")
                continue
            weighed(item, o, bones)
            slot = whole[2] if whole else "skin"
            at, moves = shapes(o)
            if slot != "feet" and o.name != "Sclera" and not set(moves) & asked:
                fault(item, o.name, "has no shapes of the editor's sliders")
            for k, v in moves.items():
                most[k] = max(most.get(k, 0), np.linalg.norm(v, axis=1).max())
            strap = {under.STRAP} if slot == "hair" and "@" not in item else set()
            if strap - set(moves):
                fault(item, o.name, "has no shape under a head torch")
            if set(moves) - asked - strap:
                fault(item, o.name, "shapes nobody asks for:", sorted(set(moves) - asked - strap))
            if whole and slot != "feet":
                pairs = [(i, *tree.find(at[i])[1:]) for i in range(len(at))]
                pairs = np.array([(i, j) for i, j, d in pairs if d < NEAR]).reshape(-1, 2)
                for k in sorted(asked) if len(pairs) else ():
                    d = np.linalg.norm((moves[k][pairs[:, 0]] if k in moves else 0) - (skin[k][pairs[:, 1]] if k in skin else np.zeros((len(pairs), 3))), axis=1)
                    if d.max() > STEEP.get(k, APART):
                        i = pairs[d.argmax(), 0]
                        fault(item, o.name, k, f"{d.max() * 1000:.1f} mm apart from the skin at", at[i].round(3), f"({(d > STEEP.get(k, APART)).mean():.1%} of the spots)")
            if o.name.startswith("Hair."):
                card = np.array([v.uv[:] for v in o.data.uv_layers[1].data])
                if item == "base" and (card[:, 0].min() > -0.2 or card[:, 0].max() < 0.2):
                    fault(item, o.name, "the card uv does not run across the card")
            elif whole and not all(os.path.exists(os.path.join(maps, f"human_base__{side['items'][slot] if item == 'base' else item}_outfit_{k}.png")) for k in ("base", "normal", "mask")):
                fault(item, "no maps")
        for k in sorted(asked - ONE_WAY) if item == "base" else ():
            if most.get(k, 0) < LEAST:
                fault("the slider", k, f"moves the figure {most.get(k, 0) * 1000:.2f} mm")
        counts[item] = total
    if counts["base"] > BUDGET:
        fault("base", counts["base"], "triangles")
    print("TRIANGLES", " ".join(f"{k}:{v}" for k, v in counts.items()))
    print(f"CHECK {len(counts)} files, {len(faults)} faults")
    sys.exit(1 if faults else 0)


main()
