"""What does a person see of their own clothes? From between the eyes of a bowed head, looking down: the game draws only the
front of a face, so a garment seen from its wrong side where its lining is cut out is a hole to the floor.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_own.py -- [models=<folder>] [tops=vest,hoodie] [who=sysadmin]

Prints per top and look: the share of the body's part of the view that is such a hole, in % over the bows, and where the holes are (mm, at rest).
"""
import collections
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import human_look as look  # noqa: E402

TOPS = ("hoodie", "jumper", "shirt", "vest", "trench", "parka", "tracksuit")
BOWS = (("Idle", 0), ("Idle", 20), ("Idle", 40), ("Walk", 30), ("CrouchWalk", 10))     # a take and how far the neck and the head each bow over it, degrees
DOWN, ASIDE, STEP = (25, 92), 50, 1.5                      # the view's pitch, how far to either side, between the rays, degrees


def world(o, dg):
    e = o.evaluated_get(dg)
    return [(e.matrix_world @ v.co)[:] for v in e.data.vertices], [list(f.vertices) for f in e.data.polygons]


def main():
    args = dict(a.split("=", 1) for a in (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []))
    models = os.path.abspath(args.get("models", os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/_Game/Art/Models/Humans")))
    side = json.load(open(models + "/human_base.json", encoding="utf-8"))
    people = {"neutral": {}}
    for p in side["presets"]:
        people[p["who"]] = {n if n in ("sex", "sex_face") else n + ("+" if v > 0 else "-"): abs(v) for n, v in zip(["sex", "height"] + side["params"], p["values"]) if v}
    for top in args.get("tops", ",".join(TOPS)).split(","):
        rig, parts, *_ = look.dress("base", models, [top, "cargo", "boots", "buzz"])
        rig.animation_data_create()
        takes = {a.name.split("|")[-1]: a for a in bpy.data.actions}
        worn = [o for n, o in parts.items() if n.endswith((".top", ".bottom", ".feet"))]
        for who in args.get("who", ",".join(people)).split(","):
            for o in parts.values():
                for k in (o.data.shape_keys.key_blocks[1:] if o.data.shape_keys else []):
                    k.value = people[who].get(k.name, 0)
            body, holes, at = 0, 0, collections.Counter()
            for take, bow in BOWS:
                a = takes[take]
                look.bones_only(a)
                rig.animation_data.action = a
                if a.slots:
                    rig.animation_data.action_slot = a.slots[0]
                bpy.context.scene.frame_set(int(a.frame_range[0]) + 4)
                rig.animation_data.action = None                           # (the pose stays; the bow goes on top)
                for bone in ("neck", "head"):
                    b = rig.pose.bones[bone]
                    m = rig.matrix_world @ b.matrix
                    turn = Matrix.Translation(m.translation) @ Matrix.Rotation(math.radians(bow), 4, "X") @ Matrix.Translation(-m.translation)
                    b.matrix = rig.matrix_world.inverted() @ turn @ m
                    bpy.context.view_layer.update()
                dg = bpy.context.evaluated_depsgraph_get()
                eye = Vector(np.mean(world(parts["Sclera"], dg)[0], axis=0))
                v, f, rest = [], [], []
                for o in worn:
                    x, t = world(o, dg)
                    f += [[i + len(v) for i in q] for q in t]
                    v += x
                    rest += [p.co[:] for p in o.data.vertices]
                tree, rest = BVHTree.FromPolygons(v, f), np.array(rest)
                for pitch in np.radians(np.arange(*DOWN, STEP)):
                    for yaw in np.radians(np.arange(-ASIDE, ASIDE, STEP)):
                        d = Vector((math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), -math.sin(pitch)))
                        hit, n, k, _ = tree.ray_cast(eye, d, 2.0)
                        if hit is None:
                            continue
                        body += 1
                        first = k
                        while hit is not None and n.dot(d) > 0:             # (through what the game does not draw)
                            hit, n, k, _ = tree.ray_cast(hit + d * 1e-4, d, 2.0)
                        if hit is None:
                            holes += 1
                            c = rest[f[first]].mean(0) * 1000
                            at[tuple(int(round(q / 50) * 50) for q in c)] += 1
            print(f"OWN {top:9} {who:9} holes {100 * holes / max(body, 1):5.2f} % of the body in view", at.most_common(5))


if __name__ == "__main__":
    main()
