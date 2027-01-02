"""The minibus's outside, built and baked: build.py -- <folder> [quick] [size=4096] [only=paint|trim|lamp]
Writes <folder>/van_paint_*.png (the sheet metal), van_trim_*.png (every fitting and the wheel), van_lamp_*.png, van_glass.png and minibus.blend with the
game's meshes; export.py puts them into the game."""
import math
import os
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix as M, Vector as V
from mathutils.bvhtree import BVHTree

import rigid
import shapes as s
import van
from guards import bake, kit
from nurses import stuff as closed
from minibus import bend, custom, lamp, shell, stuff, trim, wheel

T = time.time()


def say(*a):
    print(f"[{time.time() - T:.0f} s]", *a, flush=True)


def glass():
    """The panes with their place on the glass's sheet: the windscreen its upper half, every other pane one of the two below."""
    rise = V((0, van.SCREEN_TOP[0] - van.SCREEN_BASE[0], van.SCREEN_TOP[1] - van.SCREEN_BASE[1]))
    mid = (V((0, *van.SCREEN_BASE)) + V((0, *van.SCREEN_TOP))) / 2
    panes = [s.rbox((2 * van.HALF_W - 0.1, 0.012, rise.length + 0.02), (0, mid.y + 0.012, mid.z), r=0.004, seg=1, rot=(-math.asin(rise.y / rise.length), 0, 0))]
    for sign, spans in van.PANES.items():
        panes += [s.rbox((0.012, y1 - y0 + 0.01, van.WIN_TOP - van.BELT_Z + 0.01), (sum(van.side_x(sign)) / 2, (y0 + y1) / 2, (van.BELT_Z + van.WIN_TOP) / 2), r=0.002, seg=1) for y0, y1 in spans]
    made = [s.part("Glass", panes)]
    lean = lambda z: van.screen_y(z) + 0.108
    for sign, n in ((-1, "DoorFront0"), (1, "DoorFront1")):
        a, b = shell.HOLE_Z
        x = sign * (van.HALF_W - 0.018)
        o = van.rounded([(lean(a) - 0.012, a - 0.01), (van.FRONT_DOOR[1] - 0.036, a - 0.01), (van.FRONT_DOOR[1] - 0.036, b + 0.01), (lean(b) - 0.012, b + 0.01)], 0.04, 4)
        made.append(s.part("Glass" + n, [van.car.prism(o, "X", x - 0.004, x + 0.004, r=0.0)]))
    a, b = shell.HOLE_Z
    made.append(s.part("GlassDoorSlide", [s.rbox((0.010, van.SLIDE[1] - van.SLIDE[0] - 0.08, b - a + 0.02), (van.HALF_W - 0.018, sum(van.SLIDE) / 2, (a + b) / 2), r=0.0)]))
    w = van.REAR_POST - 0.005
    for sign, n in ((-1, "DoorRearL"), (1, "DoorRearR")):
        made.append(s.part("Glass" + n, [s.rbox((w - 0.10, 0.010, van.WIN_TOP - 0.07 - 1.302 + 0.02), (sign * w / 2, van.TAIL_Y - 0.018, (1.302 + van.WIN_TOP - 0.07) / 2), r=0.0)]))
    for o in made:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        uv = bm.loops.layers.uv.verify()
        seen, k = set(), 0
        for f0 in bm.faces:
            if f0 in seen:
                continue
            isle, todo = [], [f0]
            seen.add(f0)
            while todo:
                f = todo.pop()
                isle.append(f)
                for e in f.edges:
                    for g in e.link_faces:
                        if g not in seen:
                            seen.add(g)
                            todo.append(g)
            pts = [v.co for f in isle for v in f.verts]
            lo, hi = [min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)]
            screen = hi[0] - lo[0] > 2.0
            side = hi[1] - lo[1] > hi[0] - lo[0]
            for f in isle:
                for l in f.loops:
                    p = l.vert.co
                    if screen:
                        q = (p.x + 1.14) / 2.28, 0.5 + 0.5 * (V((0, p.y - van.SCREEN_BASE[0], p.z - van.SCREEN_BASE[1])).length / 1.14)
                    else:
                        a = (p.y - lo[1]) / (hi[1] - lo[1]) if side else (p.x - lo[0]) / (hi[0] - lo[0])
                        q = (k % 2) / 2 + 0.005 + 0.49 * a, 0.004 + 0.49 * (p.z - lo[2]) / (hi[2] - lo[2])
                    l[uv].uv = q
            k += 1
        van.slice_big(bm, 0, van.cuts(-1.08, 1.08, 0.12), 0.14)
        van.slice_big(bm, 2, van.cuts(1.12, 2.2, 0.14), 0.16)
        bm.to_mesh(o.data)
        bm.free()
    return made


def lamps():
    """EyeHead: the four headlamps' glasses, domed, each the whole of the lamp's picture."""
    xs, z, r = trim.LAMPS
    bm = bmesh.new()
    n = 28
    for side in (-1, 1):
        for x in xs:
            at = V((side * x, van.NOSE_Y + 0.010, z))
            rings = [[bm.verts.new(at + V((k * r * np.cos(t), -h, k * r * np.sin(t)))) for t in np.linspace(0, 2 * np.pi, n, endpoint=False)] for k, h in ((1.0, 0.004), (0.72, 0.0095), (0.36, 0.0125))]
            mid = bm.verts.new(at + V((0, -0.0135, 0)))
            faces = [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for a, b in zip(rings, rings[1:]) for k in range(n)] + [(rings[-1][k], rings[-1][(k + 1) % n], mid) for k in range(n)]
            for f in faces:
                f = bm.faces.new(f)
                f.normal_update()
                if f.normal.y > 0:
                    f.normal_flip()
    o = s.part("EyeHead", [bm], weighted=False)                  # (it lays its own map: the lamp's goes on after it)
    for l, place in zip(o.data.loops, o.data.uv_layers.active.data):
        p = o.data.vertices[l.vertex_index].co
        x = min((side * x for side in (-1, 1) for x in xs), key=lambda x: abs(x - p.x))
        place.uv = 0.5 + 0.49 * (p.x - x) / r, 0.5 + 0.49 * (p.z - z) / r
    return o


def tails():
    """The red lamps, parts of the fittings' sheet but an object of their own."""
    kit.group("EyeTail")
    kit.bind("-", 1.0, 1.4)
    for sign in (-1, 1):
        x = sign * (van.HALF_W - 0.060)
        trim.lens_block(x, 0.930, 0.076, 0.120, "red")
        trim.lens_block(x, 0.642, 0.076, 0.068, "red")
    o = van.rounded([(-0.150, van.DOOR_TOP + 0.034), (0.150, van.DOOR_TOP + 0.034), (0.150, van.DOOR_TOP + 0.066), (-0.150, van.DOOR_TOP + 0.066)], 0.008, 3)
    trim.dished(o, "Y", van.TAIL_Y + 0.010, 1, "red", lambda u, v: 0.008 - 0.003 * v ** 4 + 0.0008 * abs(np.sin(u * 60)), step=0.0022)


def paint_sheet(made, folder, size, quick):
    """The body's paint baked onto its sheet: all panels in one pass, the van shut, its fittings standing on it."""
    copies = []
    for o in made:
        c = o.copy()
        c.data = o.data.copy()
        bpy.context.scene.collection.objects.link(c)
        layers = c.data.uv_layers
        for other in [l.name for l in layers if l.name != layers.active.name]:
            layers.remove(layers[other])
        layers.active.name = "UV"                                # (joined, maps of other names would stay apart)
        copies.append(c)
        o.hide_render = True
    bpy.ops.object.select_all(action="DESELECT")
    for c in copies:
        c.select_set(True)
    bpy.context.view_layer.objects.active = copies[0]
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    me = o.data
    field = np.empty(len(me.polygons), int)
    me.attributes["field"].data.foreach_get("value", field)
    uv = np.empty(len(me.loops) * 2)
    layer = me.uv_layers.active.data
    layer.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    start, total = np.empty(len(me.polygons), int), np.empty(len(me.polygons), int)
    me.polygons.foreach_get("loop_start", start)
    me.polygons.foreach_get("loop_total", total)
    uv[np.repeat(field < 0, total)[np.argsort(np.argsort(np.concatenate([np.arange(a, a + b) for a, b in zip(start, total)])))]] += 4.0      # (edges folded over their neighbour: not drawn)
    layer.foreach_set("uv", uv.ravel())
    twice(o, uv, field, start, total)
    sc = bpy.context.scene
    bake.device()
    if not sc.world:
        sc.world = bpy.data.worlds.new("w")
    sc.world.light_settings.distance = 0.22
    bk = sc.render.bake
    bk.use_selected_to_active, bk.margin, bk.use_clear, bk.normal_space = False, 0, False, "TANGENT"
    mats = {m.material for m in o.material_slots}
    got = {}
    for kind, samples in (("normal", 4 if quick else 24), ("colour", 4 if quick else 24), ("metal", 4 if quick else 16), ("ao", 24 if quick else 128)):
        t = time.time()
        img = bake._image("sheet_" + kind, size, (0, 0, 0, 0))
        nodes = []
        for m in mats:
            n = m.node_tree.nodes.new("ShaderNodeTexImage")
            n.image = img
            m.node_tree.nodes.active = n
            nodes.append((m, n))
        sc.cycles.samples = samples
        back = bake._emitting(mats, bake._colour if kind == "colour" else bake._metal_rough) if kind in ("colour", "metal") else None
        bake._alone(o)
        bpy.ops.object.bake(type={"normal": "NORMAL", "ao": "AO"}.get(kind, "EMIT"))
        if back:
            back()
        for m, n in nodes:
            m.node_tree.nodes.remove(n)
        got[kind, "near"] = got[kind, "far"] = bake._pixels(img)
        bpy.data.images.remove(img)
        say("paint", kind, round(time.time() - t), "s")
    # (bake.write finds the drawn texels by the mesh's own map)
    me.uv_layers.active.name = "UV"
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    plain = tuple((a + b) / 2 for a, b in zip(stuff.GREEN, stuff.FADED))      # (what looks inwards lies there)
    bake.write(got, np.zeros(len(me.polygons), bool), o, size, folder, "van_paint", (*plain, 0.0, 0.45, 1.0, 0.5, 0.5, 1.0))
    jambs(os.path.join(folder, "van_paint_base.png"))
    bpy.data.objects.remove(o)
    for o in made:
        o.hide_render = False


def jambs(path):
    """The patch of old grease for what lies deep in the seams (shell.JAMB)."""
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    (u, v), wide = shell.JAMB
    a, b, c, d = (int(k / shell.SHEET * w) for k in (u, u + wide, v, v + wide))
    px[c:d, a:b, :3] = np.array((0.155, 0.160, 0.135)) * np.random.default_rng(3).uniform(0.9, 1.1, (d - c, b - a, 1))
    img.pixels.foreach_set(px.ravel())
    img.save()
    bpy.data.images.remove(img)


def twice(o, uv, field, start, total, size=1024):
    """Says where two faces that are drawn share a place of the sheet."""
    from collections import Counter
    me, face, found = o.data, np.full((size, size), -1), Counter()
    for f in np.nonzero(field >= 0)[0]:
        q = uv[start[f]:start[f] + total[f]] * size - 0.5
        for k in range(1, len(q) - 1):
            t = np.array((q[0], q[k], q[k + 1]))
            x0, y0 = np.maximum(np.ceil(t.min(0)).astype(int), 0)
            x1, y1 = np.minimum(np.floor(t.max(0)).astype(int), size - 1)
            d = (t[1, 0] - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[2, 0] - t[0, 0]) * (t[1, 1] - t[0, 1])
            if x1 < x0 or y1 < y0 or abs(d) < 1e-9:
                continue
            y, x = np.mgrid[y0:y1 + 1, x0:x1 + 1]
            a = ((t[1, 0] - x) * (t[2, 1] - y) - (t[2, 0] - x) * (t[1, 1] - y)) / d
            b = ((t[2, 0] - x) * (t[0, 1] - y) - (t[0, 0] - x) * (t[2, 1] - y)) / d
            inside, part = (a > 0.01) & (b > 0.01) & (a + b < 0.99), face[y0:y1 + 1, x0:x1 + 1]
            mine = part == f                                     # (a face with a corner turned in is no fan: its own overlaps do not count)
            for g in np.unique(part[inside & (part >= 0) & ~mine]):
                n = (inside & (part == g)).sum()
                found[tuple(np.round(me.polygons[f].center, 1)), tuple(np.round(me.polygons[g].center, 1)), list(shell.FIELDS)[field[f]]] += n
            part[inside] = f
    many = [(k, n) for k, n in found.most_common() if k[2] != "inner"]
    say("SHARED PLACES", sum(n for _, n in many), "texels of", size, "²:", [(tuple(map(float, a)), tuple(map(float, b)), c, int(n)) for (a, b, c), n in many[:12]])


def outward():
    """The closed game meshes that came out inside out turned right; says how many, and which open ones look away from their dense shape."""
    was = [p.lo for p in kit.PARTS]
    for p in kit.PARTS:
        p.hi_name = p.hi.data.materials[0].name
    closed.outward()
    say(sum(a is not p.lo for a, p in zip(was, kit.PARTS)), "game meshes were inside out")
    for p in kit.PARTS:
        if not p.lo or p.hi.type != "MESH" or not len(p.lo[1]):
            continue
        sides = {(t[k], t[(k + 1) % 3]) for t in p.lo[1] for k in range(3)}
        if all((b, a) in sides for a, b in sides):
            continue
        bm = bmesh.new()
        bm.from_mesh(p.hi.data)
        tree, agree = BVHTree.FromBMesh(bm), 0.0
        bm.free()
        for t in p.lo[1]:
            a, b, c = (V(p.lo[0][i]) for i in t)
            n = (b - a).cross(c - a)
            agree += n.dot(tree.find_nearest((a + b + c) / 3)[1])
        if agree < 0:
            say("LOOKS AWAY", p.group, p.hi_name, tuple(round(float(x), 2) for x in p.lo[0].mean(0)))


def one_sheet(folder, name, size, quick, others):
    """All the kit's parts baked on one sheet, `name`_base/_normal/_mask.png, then apart again: an object for each of their groups. What has a
    `layer` of its own (soft.lying) is baked apart from what it lies on."""
    outward()
    home = {}
    for p in kit.PARTS:
        home[id(p)], p.group = p.group, "All"
    o, parts, part_of, uvs = bake.join("All")
    bake.unwrap(o, parts, part_of, uvs, size, others)
    say("unwrapped")
    layer = lambda p: f"{name}_{getattr(p, 'layer', 0)}"
    if len({layer(p) for p in kit.PARTS}) > 1:
        rigid.bake_all(o, parts, part_of, "All", size, folder, quick, name, layer)
    else:
        source = bake.dense("All")
        bake.bake(o, parts, part_of, source, size, folder, name, quick)
        bpy.data.objects.remove(source)
    of_face = np.array([home[id(parts[part_of[p.vertices[0]]])] for p in o.data.polygons])
    out = []
    for group in dict.fromkeys(of_face):
        c = o.copy()
        c.data = o.data.copy()
        c.name = c.data.name = group
        bpy.context.scene.collection.objects.link(c)
        bm = bmesh.new()
        bm.from_mesh(c.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.nonzero(of_face != group)[0]], context="FACES")
        bm.to_mesh(c.data)
        bm.free()
        out.append(c)
        say(group, len(c.data.polygons), "triangles")
    bpy.data.objects.remove(o)
    return out


def wheels(one):
    """The one wheel stood up in its four places, the outer face outwards."""
    for name, side, y in (("WheelFL", -1, van.FRONT_Y), ("WheelFR", 1, van.FRONT_Y), ("WheelRL", -1, van.REAR_Y), ("WheelRR", 1, van.REAR_Y)):
        c = one.copy()
        c.data = one.data.copy()
        c.name = "Accent" + name
        bpy.context.scene.collection.objects.link(c)
        c.data.transform(M.Rotation(side * np.pi / 2, 4, "Y") @ M.Translation(-wheel.AT))
        c.location = (side * van.WHEEL_X, y, van.WHEEL_R)
    bpy.data.objects.remove(one)


def drawn():
    """The pictures on the van (prints.py), drawn anew by the system's Python (Blender's has no PIL)."""
    subprocess.run(["python", os.path.join(os.path.dirname(os.path.abspath(__file__)), "prints.py"), custom.PRINTS], check=True)


def enamel():
    """The body's paint with what the crew did to it."""
    return stuff.enamel([(van.FRONT_Y, van.WHEEL_R), (van.REAR_Y, van.WHEEL_R)], van.ARCH_R, van.BELT_Z, van.WIN_TOP + 0.02, seams=shell.SEAMS,
                        prints=[dict(file=os.path.join(custom.PRINTS, name + ".png"), to="+x", at=(van.HALF_W, *at), size=size, much=0.92, deep=0.03) for name, at, size in shell.PAINTED])


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    folder, opt = args[0], dict(a.split("=") for a in args[1:] if "=" in a)
    quick, size, only = "quick" in args, int(opt.get("size", 4096)), opt.get("only")
    os.makedirs(folder, exist_ok=True)
    s.clear_scene()
    if only in (None, "lamp"):
        lamp.dusty(lamp.render(folder))
        lamp.dirty_glass(folder)
        say("lamp, glass")
    made = shell.build()
    say("shell")
    P = np.random.default_rng(1).uniform((-1.3, -3, 0.1), (1.3, 4, 2.9), (4000, 3))
    assert max((van.form(V(p), True) - V(q)).length for p, q in zip(P, bend.form(P))) < 1e-4, "bend.form is not van.form any more"
    kit.MT.update(stuff.all_())
    bake.EVEN = True
    drawn()
    paint = enamel()
    for o in made:
        o.data.materials.clear()
        o.data.materials.append(paint)
    trim.build()
    tails()
    wheel.build()
    bend.parts(kit.PARTS, ("Wheel",))
    say(len(kit.PARTS), "fittings")
    if only in (None, "paint"):
        # (the crew's own work stands on the sheet too, for its shadows and its dirt; it is baked by inside.py)
        fitted = len(kit.PARTS)
        kit.MT.update(stuff.custom(custom.PRINTS))
        custom.build()
        bend.parts(kit.PARTS[fitted:])
        paint_sheet(made, folder, size, quick)
        for p in kit.PARTS[fitted:]:
            bpy.data.objects.remove(p.hi)
        del kit.PARTS[fitted:]
    if only in (None, "trim"):
        out = one_sheet(folder, "van_trim", size, quick, made)
        wheels(next(o for o in out if o.name == "Wheel"))
    bend.meshes([lamps(), *glass()])
    for o in made:
        o.data.materials.clear()
    s.part("Dark", van.wheel_housings())
    say("TRIANGLES", {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH"})
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(folder, "minibus.blend"))
    say("DONE")


if __name__ == "__main__":
    main()
