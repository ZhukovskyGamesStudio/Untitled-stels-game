"""What is seen through the clothes? The tops as the game loads them, looked at from sixteen sides: what each ray meets
first. An island of skin or trousers with the top all round it came through it, or shows in a slit between two pieces; an
island of a top's wrong side is its own lining come through; a dark island of its own painted colour is a layer from under
another (a shirt through a vest, a collar's stand through its leaf: baked dark there), or a pocket's shade.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_seen.py -- [models=<folder>] [textures=<folder>] [tops=hoodie,shirt] [bottom=jeans]
          [at=neck|wrist|trunk|hips] [take=Climb,CrouchWalk] [frames=4] [list=3] [who=neutral,sysadmin]          (without a take: as he stands at rest)

Prints per top and look (the neutral body and the departments') the islands' area per kind (skin, bottom, lining), mm² summed over the views, and the
largest ones: (mm², the view's way round and up in degrees, where in mm). 0 is the aim; an open collar's slit is real skin.
"""
import json
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import human_layers as layers  # noqa: E402
import human_look as look  # noqa: E402

PLACES = {"neck": ((0.0, 0.018, 1.47), 0.20, 0.11, 0.0015), "wrist": ((0.492, 0.0, 1.065), 0.09, 0.09, 0.0015),
          "trunk": ((0.0, 0.02, 1.30), 0.26, 0.28, 0.003), "hips": ((0.0, 0.02, 0.98), 0.28, 0.20, 0.003)}     # the middle, half the width, half the height, between the rays, metres
LARGEST = 0.0012                                           # an island of more than this is the neck itself, not a hole, m²
DARK, LOOK_ROUND, SMALLEST = 0.75, 7, 4              # darker than so much of the middle colour so many rays round; rays in the least island told
KINDS = ("skin", "bottom", "lining", "under")


def islands(seen, part, most):
    """The islands of a part in a first-hit map that only other parts border: lists of cells."""
    left = {tuple(c) for c in np.argwhere(seen == part)}
    while left:
        todo, cells, closed = [left.pop()], [], True
        while todo:
            a, b = todo.pop()
            cells.append((a, b))
            for c in ((a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)):
                if c in left:
                    left.discard(c)
                    todo.append(c)
                elif not (0 <= c[0] < seen.shape[0] and 0 <= c[1] < seen.shape[1]) or seen[c] < 0:
                    closed = False
        if closed and len(cells) < most:
            yield cells


def shades(parts, names, texture):
    """The lightness painted at the corners' places of the tops' triangles: (n, 3, 2) places and the picture, by part."""
    image = bpy.data.images.load(texture)
    w, h = image.size
    light = np.empty(w * h * 4, np.float32)
    image.pixels.foreach_get(light)
    light = light.reshape(h, w, 4)[:, :, :3].mean(2)
    at = []
    for name in names:
        m = parts[name].data
        m.calc_loop_triangles()
        loops = np.array([t.loops[:] for t in m.loop_triangles])
        uv = np.empty(len(m.loops) * 2, np.float32)
        m.uv_layers[0].data.foreach_get("uv", uv)
        at.append(uv.reshape(-1, 2)[loops])
    return np.concatenate(at), light


def darker(light):
    """Where a picture (nan: nothing) is much darker than the middle of what is round it."""
    k = LOOK_ROUND
    wide = np.pad(light, k, constant_values=np.nan)
    round_ = np.lib.stride_tricks.sliding_window_view(wide, (2 * k + 1, 2 * k + 1))[:, :, ::2, ::2]
    with np.errstate(all="ignore"):
        return light < DARK * np.nanmedian(round_.reshape(*light.shape, -1), axis=2)



def through(parts, middle, wide, high, step, shade):
    """The islands of a dressed human in the pose he is in: {kind: [(mm², way round, way up, [x, y, z] mm)], the largest first}."""
    kind = {n: 0 if n == "AccentHead" else 1 if n.endswith(".bottom") else 3 for n in parts if n == "AccentHead" or n.endswith((".bottom", ".top"))}
    kind = dict(sorted(kind.items(), key=lambda k: k[1]))
    graph = bpy.context.evaluated_depsgraph_get()
    points, faces, part, n = [], [], [], 0
    for name in kind:
        x, tri, _, _ = layers.mesh_of([parts[name]], graph)
        points.append(x)
        faces.append(tri + n)
        part.append(np.full(len(tri), kind[name]))
        n += len(x)
    part = np.concatenate(part)
    points, faces, first = np.concatenate(points), np.concatenate(faces), int((part != 3).sum())           # (the tops come last)
    tree = BVHTree.FromPolygons(points.tolist(), faces.tolist())
    us, vs = np.arange(-wide, wide, step), np.arange(-high, high, step)
    out = {k: [] for k in KINDS}
    for az in range(0, 360, 45):
        for el in (0, 30):
            a, e = np.radians(az), np.radians(el)
            back = np.array([np.sin(a) * np.cos(e), -np.cos(a) * np.cos(e), np.sin(e)])
            back_ = Vector((-back).tolist())
            right = np.array([np.cos(a), np.sin(a), 0.0])
            up = np.cross(back, right)
            light = np.full((len(vs), len(us)), np.nan)
            seen, where = np.full((len(vs), len(us)), -1), np.zeros((len(vs), len(us), 3))
            for i, v in enumerate(vs):
                for j, u in enumerate(us):
                    hit = tree.ray_cast((middle + back * 0.6 + right * u + up * v).tolist(), (-back).tolist(), 1.2)
                    if hit[0] is not None:
                        k = part[hit[2]]
                        seen[i, j], where[i, j] = 2 if k == 3 and hit[1].dot(back_) > 0.05 else k, hit[0]
                        if k == 3:
                            t = hit[2] - first
                            share = np.linalg.lstsq(np.vstack([points[faces[hit[2]]].T, np.ones(3)]), np.append(np.array(hit[0]), 1.0), rcond=None)[0]
                            u_, v_ = share @ shade[0][t]
                            light[i, j] = shade[1][int(v_ % 1 * shade[1].shape[0]), int(u_ % 1 * shade[1].shape[1])]
            under = np.where(np.isnan(light), seen, np.where(darker(light), 3, 4))
            for k, of in enumerate(KINDS):
                for cells in islands(under if k == 3 else seen, k, LARGEST / step ** 2):
                    if k == 3 and len(cells) < SMALLEST:
                        continue
                    out[of].append((round(len(cells) * step * step * 1e6), az, el,
                                    (np.mean([where[c] for c in cells], 0) * 1000).round().astype(int).tolist()))
    return {k: sorted(v, reverse=True) for k, v in out.items()}


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    arg = dict(a.split("=", 1) for a in argv if "=" in a)
    models = arg.get("models") or layers.MODELS
    middle, wide, high, step = PLACES[arg.get("at", "neck")]
    with open(os.path.join(models, "human_base.json"), encoding="utf-8") as f:
        side = json.load(f)
    people = {"neutral": {}}
    for p in side["presets"]:
        people[p["who"]] = {n if n == "sex" else n + ("+" if v > 0 else "-"): abs(v) for n, v in zip(["sex", "height"] + side["params"], p["values"]) if v}
    for top in arg.get("tops", "hoodie,shirt,vest,jumper,parka,tracksuit,trench").split(","):
        rig, parts, *_ = look.dress("base", models, [top, arg.get("bottom", "jeans"), "sneakers", "buzz"])
        textures = arg.get("textures") or os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(models))), "Textures", "Humans")
        worn = [n for n in parts if n.endswith(".top")]
        shade = shades(parts, worn, os.path.join(textures, "human_base_outfit_base.png" if top == "hoodie" else f"human_base__{top}_outfit_base.png"))
        takes = {a.name.split("|")[-1]: a for a in bpy.data.actions}
        rig.animation_data_create()
        for who, shapes in people.items():
            if who not in arg.get("who", who).split(","):
                continue
            for o in parts.values():
                if o.data.shape_keys:
                    for k in o.data.shape_keys.key_blocks[1:]:
                        k.value = shapes.get(k.name, 0.0)
            for take in arg.get("take", "rest").split(","):
                rig.animation_data.action = None
                for pb in rig.pose.bones:
                    pb.matrix_basis.identity()
                frames = [None]
                if take != "rest":
                    act = takes[take]
                    look.bones_only(act)
                    rig.animation_data.action = act
                    if act.slots:
                        rig.animation_data.action_slot = act.slots[0]
                    frames = np.linspace(*act.frame_range, int(arg.get("frames", 4)), endpoint=False).astype(int)
                for f in frames:
                    at = np.array(middle)
                    if f is not None:
                        bpy.context.scene.frame_set(int(f))
                        bone = rig.pose.bones["hips" if arg.get("at") == "hips" else "chest"]          # (the middle goes with the body)
                        at = np.array((rig.matrix_world @ bone.matrix @ bone.bone.matrix_local.inverted() @ Vector(middle))[:])
                    bpy.context.view_layer.update()
                    for kind, found in through(parts, at, wide, high, step, shade).items():
                        if found:
                            print(f"SEEN {top} {who} {take} {'' if f is None else f} {kind}: {sum(q[0] for q in found)} mm2 {found[:int(arg.get("list", 3))]}")
            print(f"LOOKED {top} {who}")


if __name__ == "__main__":
    main()
