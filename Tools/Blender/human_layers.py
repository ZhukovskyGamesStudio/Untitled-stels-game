"""Do the layers stay in order? The skin under the clothes, the trousers under a hanging top, a tucked shirt in the trousers,
the socks in the trouser legs — through every take and with the sliders at their ends, on the files the game loads.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_layers.py -- [models=<folder>] [tops=hoodie,shirt] [bottoms=jeans] [looks=base,stout] [frames=10]

For every inner layer's spot that is covered at rest (most rays out of it, over half the sphere round its normal, meet the
outer layer) the same rays are cast in each pose: a spot none of them covers any more shows — it came through or was bared.
Skin that stands out of the cloth already at rest was never covered, so it is not counted here: human_seen.py.
Prints per pair, look and take the bared area, cm² (the mean of the frames, the worst one, where), and the sums at the end
(LAYERS …): numbers to compare two builds by.
"""
import os
import sys

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import human_look as look  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
arg = dict(a.split("=", 1) for a in argv if "=" in a)
MODELS = arg.get("models") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Models", "Humans")
TOPS = arg.get("tops", "hoodie,shirt,vest,jumper,parka,tracksuit,trench").split(",")
BOTTOMS = arg.get("bottoms", "jeans,wide,joggers,slacks").split(",")
FRAMES = int(arg.get("frames", 10))
TUCKED = ("shirt",)
# people to try, by the sliders (shape: weight)
LOOKS = {
    "base": {},
    "stout": {"belly+": 1, "waist+": 1, "chest+": 0.6, "hips+": 0.6, "limbs+": 0.6, "soft+": 1, "neck+": 1, "shoulders+": 0.5},
    "thin": {"waist-": 1, "chest-": 1, "limbs-": 1, "hips-": 1, "neck-": 1, "shoulders-": 1, "belly-": 1},
    "woman": {"sex": 1, "sex_face": 1},
    "woman_thin": {"sex": 1, "sex_face": 1, "waist-": 1, "limbs-": 1, "shoulders-": 1},
    "broad": {"shoulders+": 1, "chest+": 1, "limbs+": 1, "neck+": 1},
}
WHO = arg.get("looks", "base,stout,woman_thin,broad").split(",")


def mesh_of(objs, graph):
    X, T, N = [], [], []
    n = 0
    for o in objs:
        e = o.evaluated_get(graph)
        m = e.to_mesh()
        x = np.empty(len(m.vertices) * 3, np.float32)
        m.vertices.foreach_get("co", x)
        M = np.array(o.matrix_world)
        x = x.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
        m.calc_loop_triangles()
        t = np.empty(len(m.loop_triangles) * 3, np.int32)
        m.loop_triangles.foreach_get("vertices", t)
        T.append(t.reshape(-1, 3) + n)
        X.append(x)
        n += len(x)
        e.to_mesh_clear()
    X, T = np.concatenate(X).astype(float), np.concatenate(T)
    c = np.cross(X[T[:, 1]] - X[T[:, 0]], X[T[:, 2]] - X[T[:, 0]])
    nrm, area = np.zeros_like(X), np.zeros(len(X))
    for k in range(3):
        np.add.at(nrm, T[:, k], c)
        np.add.at(area, T[:, k], np.linalg.norm(c, axis=1) / 6)
    return X, T, nrm / np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-12), area


def fan(n):
    """Seven ways out of a point: along its normal and six tilted 50° off it."""
    u = np.cross(n, np.where(np.abs(n[:, 2:]) < 0.9, (0.0, 0, 1), (1.0, 0, 0)))
    u /= np.linalg.norm(u, axis=1, keepdims=True)
    v = np.cross(n, u)
    c, s = np.cos(np.radians(50)), np.sin(np.radians(50))
    return np.stack([n] + [n * c + (u * np.cos(a) + v * np.sin(a)) * s for a in np.arange(6) * np.pi / 3], 1)


def cover(x, n, bvh, reach=0.12):
    """How many of the seven rays of each point meet the outer layer."""
    W = fan(n)
    out = np.zeros(len(x), int)
    for i, (p, ways) in enumerate(zip(x, W)):
        for w in ways:
            if bvh.ray_cast(p + w * 0.0004, w, reach)[0] is not None:
                out[i] += 1
    return out


def pairs(parts, top):
    of = lambda slot: [o for n, o in parts.items() if n.split(".")[-1] == slot]
    out = [("skin<top", [parts["AccentHead"]], of("top"), lambda x: (x[:, 2] < 1.60) | (np.abs(x[:, 0]) > 0.30))]
    if top in TUCKED or top == "vest":
        pass
    else:
        out.append(("bottom<top", of("bottom"), of("top"), lambda x: x[:, 2] > 0.80))
    out.append(("feet<bottom", of("feet"), of("bottom"), lambda x: x[:, 2] > 0.06))
    return out


def main():
    total = {}
    sets = [(t, BOTTOMS[i % len(BOTTOMS)]) for i, t in enumerate(TOPS)]
    for top, bottom in sets:
        rig, parts, side, preset, missing = look.dress("base", MODELS, [top, bottom, "sneakers", "buzz"])
        acts = {a.name.split("|")[-1]: a for a in bpy.data.actions if "|" not in a.name or a.name.count("|") >= 1}
        sc = bpy.context.scene
        for who in WHO:
            for o in parts.values():
                if o.data.shape_keys:
                    for k in o.data.shape_keys.key_blocks[1:]:
                        k.value = LOOKS[who].get(k.name, 0.0)
            rig.animation_data_create()
            rig.animation_data.action = None
            for pb in rig.pose.bones:
                pb.matrix_basis.identity()
            bpy.context.view_layer.update()
            g = bpy.context.evaluated_depsgraph_get()
            todo = []
            for name, inner, outer, where in pairs(parts, top):
                X, T, N, A = mesh_of(inner, g)
                O = mesh_of(outer, g)
                at = np.where(where(X))[0]
                c = cover(X[at], N[at], BVHTree.FromPolygons(O[0].tolist(), O[1].tolist()))
                todo.append((name, inner, outer, at[c >= 6], X))
            for take in ("Idle", "Walk", "Run", "CrouchIdle", "CrouchWalk", "Sit", "Climb", "Terminal", "Work", "Down"):
                a = acts.get(take)
                if a is None:
                    raise SystemExit(f"no take {take}: {list(acts)}")
                look.bones_only(a)
                rig.animation_data.action = a
                if a.slots:
                    rig.animation_data.action_slot = a.slots[0]
                f0, f1 = a.frame_range
                bare = {n: [] for n, *_ in todo}
                spot = {}
                for f in np.linspace(f0, f1, FRAMES, endpoint=False):
                    sc.frame_set(int(f), subframe=float(f) % 1)
                    g = bpy.context.evaluated_depsgraph_get()
                    for name, inner, outer, at, rest in todo:
                        X, T, N, A = mesh_of(inner, g)
                        O = mesh_of(outer, g)
                        c = cover(X[at], N[at], BVHTree.FromPolygons(O[0].tolist(), O[1].tolist()))
                        out = c <= 1
                        area = A[at][out].sum() * 1e4
                        if area > spot.get(name, (0,))[0]:
                            w = (rest[at][out] * A[at][out][:, None]).sum(0) / A[at][out].sum()
                            spot[name] = (area, w.round(2).tolist(), int(f))
                        bare[name].append(area)
                for name, v in bare.items():
                    total.setdefault((name, top, who), []).append(np.mean(v))
                    if max(v) > 0.5:
                        print(f"BARE {name} {top}/{bottom} {who} {take}: mean {np.mean(v):.1f}, worst {max(v):.1f} cm2 at {spot[name][1]} frame {spot[name][2]}")
    for (name, top, who), v in total.items():
        print(f"LAYERS {name:12s} {top:10s} {who:11s} {np.mean(v):7.2f} cm2, the worst take {max(v):7.2f}")
    for name in sorted({k[0] for k in total}):
        print(f"LAYERS SUM {name}: {np.mean([np.mean(v) for k, v in total.items() if k[0] == name]):.2f}")


if __name__ == "__main__":
    main()
