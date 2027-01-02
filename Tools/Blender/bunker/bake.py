"""The bunker's furniture and machines in one worn sheet each: a model as its script left it (bunker_*.py: a part a material) is unwrapped once more, the materials of bunker/looks.py are
baked onto it — Art/Textures/Bunker/<name>_base, _normal, _mask.png (mask: R metal, G occlusion, A smoothness) — and its parts become one mesh, "Worn" (what swings with door n:
"WornDoor<n>"); what glows, is glass or printed stays a part of its own.

Run:  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker/bake.py -- <models> <art folder> [names] [look=<folder>] [size=1024] [quick] [bare]
      <models>: the folder the bunker_*.py scripts wrote to (their root's Sewer/Bunker), never Assets: what lies there is baked already;
      <art folder>: Assets/_Game/Art, or one of your own; names: ai_core,rig_bench (none: every piece of looks.py);
      look=: pictures instead, its materials as they are (_0) and baked (_1, _2 from near), nothing written into the art folder; bare: only the first; quick: few samples."""
import math
import os
import sys
import time
import zlib

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

import shapes                                                     # noqa: E402
from bunker import looks, stuff                                   # noqa: E402
from guards import bake as kit_bake                               # noqa: E402
from items import bake as thing_bake                              # noqa: E402

START = time.time()
GLOW = {"Amber": (1.0, 0.55, 0.18), "Screen": (0.55, 0.28, 0.06), "Glow": (1.0, 0.82, 0.55), "Glass": (0.02, 0.022, 0.022)}


def pieces_of(me):
    """Which loose piece of a mesh each of its faces belongs to."""
    parent = list(range(len(me.vertices)))

    def root(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for p in me.polygons:
        a = root(p.vertices[0])
        for v in p.vertices[1:]:
            parent[root(v)] = a
    return np.array([root(p.vertices[0]) for p in me.polygons])


def describe(name, parts):
    """What stuff.py reads of every corner of the joined mesh: own, face, half, grain, flat (see there)."""
    rng = np.random.default_rng(zlib.crc32(name.encode()))
    out = {k: [] for k in ("own", "face", "half", "grain", "flat")}
    for o in parts:
        me = o.data
        at = np.array([v.co for v in me.vertices])
        tri = np.array([p.vertices[:] for p in me.polygons])
        nor = np.array([p.normal for p in me.polygons])
        of = pieces_of(me)
        got = {k: np.zeros((len(tri), 3, 3)) for k in out}
        for piece in np.unique(of):
            f = of == piece
            p = at[np.unique(tri[f])]
            turn = min(range(0, 90, 2), key=lambda d: _ground(p, d) * (1.0 if d == 0 else 1.03))
            c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
            m = np.array(((c, s, 0), (-s, c, 0), (0, 0, 1)))
            p, n = p @ m.T, nor[f] @ m.T
            lo, hi = p.min(0), p.max(0)
            q, h = (at[tri[f]] @ m.T) - (lo + hi) / 2, (hi - lo) / 2
            own = rng.random(3)
            got["own"][f] = own
            order = np.argsort(-h, kind="stable")
            got["grain"][f] = q[..., order] + own * 37
            got["flat"][f] = (np.abs(n[:, order[2]]) > 0.7)[:, None, None]
            axis = np.abs(n).argmax(1)
            plus = n[np.arange(len(n)), axis] > 0
            for a in range(3):
                for side in (True, False):
                    g = np.nonzero((axis == a) & (plus == side))[0]
                    if not len(g):
                        continue
                    right, up = {0: (1, 2), 1: (0, 2), 2: (0, 1)}[a]
                    flip = {(0, True): 1, (0, False): -1, (1, True): -1, (1, False): 1, (2, True): 1, (2, False): -1}[a, side]
                    k = np.nonzero(f)[0][g]
                    got["face"][k] = np.stack([q[g][..., right] * flip, q[g][..., up], np.full(q[g].shape[:2], a * 2 + (not side))], -1)
                    got["half"][k] = (h[right], h[up], h[a])
        for k in out:
            out[k].append(got[k].reshape(-1, 3))
    return {k: np.concatenate(v) for k, v in out.items()}


def _ground(p, degrees):
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    x, y = p[:, 0] * c + p[:, 1] * s, p[:, 1] * c - p[:, 0] * s
    return (np.ptp(x) + 1e-4) * (np.ptp(y) + 1e-4)


def shown(whole, all_round):
    """How much of the sheet each face is worth: what looks down, or into the wall the piece stands against, half."""
    n = np.array([p.normal for p in whole.data.polygons])
    at = np.array([p.center for p in whole.data.polygons])
    less = (n[:, 2] < -0.7) & (at[:, 2] < 1.5)
    if not all_round:
        less |= n[:, 1] > 0.7
    return np.where(less, 0.5, 1.0)


def part_of_a_door(o):
    """The number of the door the part swings with, or none."""
    tail = o.name.rstrip("0123456789")
    return o.name[len(tail):] if tail.endswith(("Door", "DoorL", "DoorR")) else None


def one(name, look, models, art, out, size=None, quick=False, pictures=None, bare=False):
    parts = thing_bake.load(os.path.join(models, f"bunker_{name}.fbx"))
    if any(o.name.startswith("Worn") for o in parts):
        raise SystemExit(f"{name}: baked already: run its script (bunker_*.py) into a folder of your own and bake from there")
    keep = [o for o in parts if o.name.startswith(looks.KEPT)]
    worn = sorted((o for o in parts if o not in keep), key=lambda o: (part_of_a_door(o) or "", o.name))
    size = size or look["size"]
    recipes = looks.recipes(name, look)
    materials, texel = [], []
    for o in worn:
        role = next((k for k in sorted(recipes, key=len, reverse=True) if o.name.startswith(k)), None)
        if role is None:
            raise SystemExit(f"{name}: no look for the part {o.name}")
        materials.append(recipes[role](f"{name}_{o.name}"))
        texel.append(look.get("texel", {}).get(role, 0.45 if role == "Dark" else 1.0))
    said = describe(name, worn)
    whole, materials, part_of, slot = thing_bake.joined(worn, materials)
    for m in materials:
        whole.data.materials.append(m)
    for k, v in said.items():
        whole.data.attributes.new(k, "FLOAT_VECTOR", "CORNER").data.foreach_set("vector", v.astype(np.float32).ravel())
    for o in worn:
        o.hide_render = True
    glow = {o.name: next((c for k, c in GLOW.items() if o.name.startswith(k)), (0.4, 0.38, 0.33)) for o in keep}

    def picture(tail, **how):
        thing_bake.picture([whole, *keep], keep, glow, os.path.join(pictures, f"{name}_{tail}.png"), way=(-0.55, -1.0, 0.42), frame=(620, 620), fill=0.52, **how)
    if pictures:
        picture(0)
        if bare:
            print(f"PIECE {name}: {len(slot)} triangles, {time.time() - START:.0f} s", flush=True)
            return
    for o in keep:                                                # (they stand there and shade it)
        o.data.materials.clear()
    kit_bake.unwrap(whole, [thing_bake.Piece(t) for t in texel], part_of, [None] * len(slot), size, [], "CONVEX", shown(whole, look.get("round", False)))
    got = thing_bake.bake(whole, size, quick, 0.30)
    kit_bake.write(got, np.zeros(len(slot), bool), whole, size, out, name)
    me = whole.data
    for k in said:
        me.attributes.remove(me.attributes[k])
    me.uv_layers.remove(me.uv_layers["UVMap"])
    me.uv_layers["UV"].name = "Skin"
    doors = sorted({part_of_a_door(o) for o in worn} - {None})
    door = np.array([part_of_a_door(o) or "" for o in worn])[np.array(slot)]
    for o in worn:
        bpy.data.objects.remove(o)
    made = [_share(whole, door == "", "Worn")] + [_share(whole, door == n, f"WornDoor{n}") for n in doors]
    bpy.data.objects.remove(whole)
    if pictures:
        skin = thing_bake.worn_skin(out, name)
        for o in made:
            o.data.materials.append(skin)
        whole = made[0]
        keep += made[1:]
        for i, near in ((1, False), (2, True)):
            thing_bake.picture([*made, *(o for o in keep if o not in made)], [o for o in keep if o not in made], glow, os.path.join(pictures, f"{name}_{i}.png"), close=near,
                               way=(-0.55, -1.0, 0.42), frame=(620, 620), fill=0.52)
    else:
        for o in keep:
            o.data.materials.clear()
        shapes.export_fbx(os.path.join(art, "Models", "Sewer", "Bunker", f"bunker_{name}.fbx"), made + keep)
    print(f"PIECE {name}: {len(slot)} triangles, {size} px, {time.time() - START:.0f} s", flush=True)


def _share(whole, faces, name):
    """The joined mesh's faces that go together, as an object: its normals and its place on the sheet kept."""
    me = whole.data
    tri = np.array([p.vertices[:] for p in me.polygons])[faces]
    used, tri = np.unique(tri, return_inverse=True)
    corner = np.repeat(faces, 3)
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers["Skin"].data.foreach_get("uv", uv)
    normals = np.array([tuple(n.vector) for n in me.corner_normals])[corner]
    at = np.array([v.co for v in me.vertices])[used]
    new = bpy.data.meshes.new(name)
    new.from_pydata([tuple(v) for v in at], [], [tuple(int(i) for i in t) for t in tri.reshape(-1, 3)])
    new.polygons.foreach_set("use_smooth", [True] * int(faces.sum()))
    new.normals_split_custom_set([tuple(n) for n in normals])
    new.uv_layers.new(name="Skin").data.foreach_set("uv", uv.reshape(-1, 2)[corner].ravel())
    o = bpy.data.objects.new(name, new)
    bpy.context.scene.collection.objects.link(o)
    return o


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    opt = dict(a.split("=", 1) for a in args[2:] if "=" in a)
    names = next((a.split(",") for a in args[2:] if "=" not in a and a not in ("quick", "bare")), None)
    models, art = os.path.abspath(args[0]), os.path.abspath(args[1])
    stuff.PRINTS = thing_bake.prints()
    pictures = os.path.abspath(opt["look"]) if "look" in opt else None
    out = os.path.join(pictures, "maps") if pictures else os.path.join(art, "Textures", "Bunker")
    if pictures:
        os.makedirs(pictures, exist_ok=True)
    table = looks.pieces()
    for n in names or table:
        one(n, table[n], models, art, out, int(opt["size"]) if "size" in opt else None, "quick" in args, pictures, "bare" in args)
    print(f"[{time.time() - START:.0f} s] DONE")


if __name__ == "__main__":
    main()
