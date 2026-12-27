"""Builds the spider: blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/spiders/build.py -- <root> <draft|model|check> [--quick] [--nobake] [--size 2048]

    model   its atlas, <root>/Textures/Spider/spider_{base,normal,mask}.png, and <root>/Models/Robots/Spider/spider.fbx, no skeleton:
            Body, Needle, Lever, Wheel, Yarn, Eye (its lamp), AccentLeg{0..7}Upper / Lower, each with its origin where it turns
            (spider.pivots), and Foot{0..7}, a speck whose origin is where that foot stands. And <root>/spider.blend for rigid_shots.py
    check   moves that game mesh as the game does and prints what cuts into what
    draft   no baking: the dense shapes as they are, <root>/spider_draft.blend

Everything written is SIZE times as big as it is modelled. --quick: fewer samples. --nobake: the maps stay as they are (only if no
shape and no material changed). meshfix is not run: it moves pieces, and the maps are baked for where they are.
The web and the cocoon are made by web.py."""
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix as M, Vector as V
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import rigid  # noqa: E402
from guards import bake, kit  # noqa: E402
from spiders import spider  # noqa: E402

STEPS, TUCK = (-.20, -.10, 0, .10, .20), (0, .45)                   # how far a foot is from its rest along the way it goes, metres; ProceduralLegs.TuckIn


def baked_with(p):
    """What moves over something is not baked with it; what is far apart goes together."""
    r = str(p.bind)
    if r.startswith("AccentLeg"):
        return "shins" if r.endswith("Lower") else "thighs" + str(int(r[9]) % 2)
    return "still" if r == "Body" else "moving"


def draft(root):
    rigid.shapes(spider.build, baked_with)
    for o in bpy.data.objects:                                      # (as big as it is in the game)
        o.matrix_world = M.Scale(spider.SIZE, 4) @ o.matrix_world
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "spider_draft.blend"), compress=True)


def model(root, size, quick, nobake):
    lens = rigid.shapes(spider.build, baked_with)
    lens.hi.hide_render = True
    whole, parts, part_of, uvs = bake.join("Spider")
    bake.unwrap(whole, parts, part_of, uvs, size, [])
    maps = os.path.join(root, "Textures", "Spider")
    if not nobake:
        rigid.bake_all(whole, parts, part_of, "Spider", size, maps, quick, "spider", baked_with)
    roles = np.array([str(p.bind) for p in parts])[part_of]
    out = [rigid.object_of(whole.data, roles == r, r)[0] for r in sorted(set(roles))]
    eye = rigid.mesh_of(lens, "Eye")
    for o in list(bpy.data.objects):
        if o not in out and o is not eye:
            bpy.data.objects.remove(o)
    bpy.context.scene.collection.objects.link(eye)
    at = spider.pivots()
    feet = []
    for n in sorted(n for n in at if n.startswith("Foot")):
        me = bpy.data.meshes.new(n)
        me.from_pydata([at[n] + V(p) * .001 for p in ((0, 0, 0), (1, 0, 0), (0, 1, 0))], [], [(0, 1, 2)])
        feet.append(bpy.data.objects.new(n, me))
        bpy.context.scene.collection.objects.link(feet[-1])
    for o in [*out, eye, *feet]:
        p = at.get(o.name, V())
        o.data.transform(M.Scale(spider.SIZE, 4) @ M.Translation(-p))
        o.location = p * spider.SIZE
    path = os.path.join(root, "Models", "Robots", "Spider", "spider.fbx")
    rigid.export(path, [*out, eye, *feet])
    baked = rigid.baked_material(maps, "spider")
    for o in [*out, eye]:
        o.data.materials.append(kit.MT["lit"] if o is eye else baked)
    for o in feet:
        o.hide_render = True
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "spider.blend"), compress=True)
    count = {o.name: len(o.data.polygons) for o in [*out, eye]}
    print("WROTE", path, sum(count.values()), "triangles", count)


def knee(hip, foot, upper, lower, hint):
    """LegMath.Knee."""
    to = foot - hip
    d = min(max(to.length, abs(upper - lower) + 1e-4), upper + lower - 1e-4)
    way = to.normalized()
    side = (hint - way * hint.dot(way)).normalized()
    a = (upper * upper - lower * lower + d * d) / (2 * d)
    return hip + way * a + side * math.sqrt(max(0, upper * upper - a * a))


def checked(root):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(root, "spider.blend"))
    S = spider.SIZE
    shape = {o.name: ([o.matrix_world @ v.co for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons]) for o in bpy.data.objects if o.type == "MESH"}
    tree = lambda n, X=M(): BVHTree.FromPolygons([X @ v for v in shape[n][0]], shape[n][1])
    fixed = {n: tree(n) for n in shape}
    middle = {n: [sum((vs[i] for i in f), V()) / len(f) for f in fs] for n, (vs, fs) in shape.items()}
    at = {n: p * S for n, p in spider.pivots().items()}
    cuts = {}

    def cut(what, a, ta, b, held=lambda q: False):
        for _, j in ta.overlap(fixed[b]):
            if not held(middle[b][j]):
                cuts.setdefault((what, a, b), []).append(middle[b][j])
    head = at["Needle"]
    for t in np.linspace(0, 1, 9):
        z = spider.NEEDLE[0] + (spider.NEEDLE[1] - spider.NEEDLE[0]) * t
        cut("strokes", "Needle", tree("Needle", M.Translation((0, 0, z * S))), "Body", lambda q: q.z > .232 * S)       # (its sleeve and the head it goes up into)
        z = spider.LEVER[0] + (spider.LEVER[1] - spider.LEVER[0]) * t
        cut("strokes", "Lever", tree("Lever", M.Translation((0, 0, z * S))), "Body", lambda q: abs(q.x) < .012 * S and q.y > head.y - .037 * S)
    for n, axis, step, held in (("Wheel", "Y", 9, .024), ("Yarn", "X", 10, .020)):
        p = at[n]
        for a in range(0, 360, step):
            X = M.Translation(p) @ M.Rotation(math.radians(a), 4, axis) @ M.Translation(-p)
            near = (lambda q: (q - p).xz.length < held * S) if axis == "Y" else (lambda q: (q - p).yz.length < held * S)
            cut("turns", n, tree(n, X), "Body", near)
    turned = lambda a, b, p, to: M.Translation(to) @ (b - a).rotation_difference(p).to_matrix().to_4x4() @ M.Translation(-a)
    for k in range(8):
        hip, kn, foot = at[f"AccentLeg{k}Upper"], at[f"AccentLeg{k}Lower"], at[f"Foot{k}"]
        up, low = (kn - hip).length, (foot - kn).length
        for step in STEPS:
            for tuck in TUCK:
                f = V((foot.x * (1 - tuck), (foot.y + step) * (1 - tuck), 0))
                g = knee(hip, f, up, low, V((0, 0, 1)))
                U = turned(hip, kn, g - hip, hip)
                L = turned(kn, foot, f - g, g)
                for n, X in ((f"AccentLeg{k}Upper", U), (f"AccentLeg{k}Lower", L)):
                    t = tree(n, X)
                    for b in ("Body", "Yarn", "Wheel", "Needle"):
                        cut(f"steps {step} tuck {tuck}", n, t, b, lambda q: (q - hip).length < .050 * S)
    for key, where in sorted(cuts.items()):
        lo, hi = (tuple(round(f(p[i] for p in where), 3) for i in range(3)) for f in (min, max))
        print("CUTS", *key, len(where), "faces at", lo, hi)
    print("CUTS IN ALL", len(cuts))


def main():
    args, t = sys.argv[sys.argv.index("--") + 1:], time.time()
    root, what = os.path.abspath(args[0]), args[1]
    os.makedirs(root, exist_ok=True)
    if what == "check":
        checked(root)
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    spider.materials()
    if what == "draft":
        draft(root)
    elif what == "model":
        model(root, int(args[args.index("--size") + 1]) if "--size" in args else 2048, "--quick" in args, "--nobake" in args)
    else:
        sys.exit(f"no such build: {what}")
    print(f"DONE spider {what} in {time.time() - t:.0f} s", flush=True)


main()
