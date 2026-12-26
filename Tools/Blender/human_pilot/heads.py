"""Every hairstyle (or whatever is worn on the head) on one sheet: heads in rows, each with one item of the game's files, lit from the
front and behind.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/heads.py -- <out.png> <models> <textures> <item[+item]> …
          [turn=-30] [tilt=0] [cols=8] [px=230] [tint=0.10,0.07,0.05] [looks=belly+:1]"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import human_beside as beside  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:]
OUT, MODELS, TEXTURES = (os.path.abspath(a) for a in args[:3])
how = dict(a.split("=", 1) for a in args[3:] if "=" in a)
items = [a for a in args[3:] if "=" not in a]
COLS, PX = int(how.get("cols", 8)), int(how.get("px", 230))
WIDE, TALL = 0.36, 0.44
GAME = os.path.join(beside.GAME, "Art", "Textures", "Humans")
tint = tuple(float(x) for x in how.get("tint", "0.075,0.045,0.028").split(",")) + (1,)


def load(name):
    had = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, name + ".fbx"), use_anim=False)
    return [o for o in bpy.data.objects if o not in had]


def tex(stem):
    return TEXTURES if os.path.exists(os.path.join(TEXTURES, stem + "_base.png")) else GAME


bpy.ops.wm.read_factory_settings(use_empty=True)
soft, hard = beside.hair(TEXTURES, tint, True), {}                       # (hard: by its shine and its picture)
skin = beside.skin(TEXTURES, "human_base_skin", beside.srgb(beside.SKIN[int(how.get("skin", 0))]), (0, 0, 0, 0), None, False, False)
eyes = beside.skin(TEXTURES, "human_base_skin", (1, 1, 1, 1), (0, 0, 0, 0), (0.2, 0.15, 0.1), False, False)
whole = [o for o in load("human_base") if o.type == "MESH"]
base = [o for o in whole if o.name.split(".")[0] in ("AccentHead", "Sclera", "Brows0")]
own = {} if os.path.exists(os.path.join(MODELS, "human_base__messy.fbx")) else {"messy": [o for o in whole if o.name.startswith("Hair")]}      # (the base file's own hair, unless packed by itself for a look)
for o in whole:
    o.hide_render = True
for o in base:
    o.data.materials.clear()
    o.data.materials.append({"A": skin, "S": eyes, "B": soft}[o.name[0]])


for o in base:                                                             # (the head alone: no hands before the row under it)
    m = bmesh.new()
    m.from_mesh(o.data)
    low = [v for v in m.verts if (o.matrix_world @ v.co).z < 1.475]
    bmesh.ops.delete(m, geom=low, context="VERTS")
    m.to_mesh(o.data)
    m.free()


def still(o, place):
    """A mesh as it stands at rest, without its skeleton, put into its place on the sheet."""
    m = o.matrix_world.copy()
    c = bpy.data.objects.new("c", o.data)
    bpy.context.scene.collection.objects.link(c)
    c.matrix_world = place @ m


turn = Matrix.Translation((0, 0.0, 1.66)) @ Matrix.Rotation(math.radians(float(how.get("tilt", 0))), 4, "X") @ Matrix.Rotation(math.radians(float(how.get("turn", -30))), 4, "Z") @ Matrix.Translation((0, 0, -1.66))
for i, name in enumerate(items):
    place = Matrix.Translation(((i % COLS) * WIDE, 0, -(i // COLS) * TALL)) @ turn
    for o in base:
        still(o, place)
    for part in name.split("+"):
        if part not in own and not os.path.exists(os.path.join(MODELS, f"human_base__{part}.fbx")):
            print("MISSING", part)
            continue
        n = 0
        for o in own[part] if part in own else load(f"human_base__{part}"):
            if o.type != "MESH":
                continue
            o.data.materials.clear()
            stem = f"human_base__{part}_outfit"
            if o.name.startswith("Hair"):
                shine = beside.hair_look(MODELS, part)
                if shine not in hard:
                    hard[shine] = beside.hair(TEXTURES, tint, False, *shine)
                o.data.materials.append(soft if part == "stubble" else hard[shine])
            else:
                o.data.materials.append(beside.lit(o.name, beside.maps(tex(stem), stem), beside.srgb(beside.TEAM[1]) if o.name.startswith("Accent") else (1, 1, 1, 1)).m)
            o.data.calc_loop_triangles()
            n += len(o.data.loop_triangles)
            still(o, place)
            o.hide_render = True
        print("HEADS", i, part, n, flush=True)
for o in base:
    o.hide_render = True
rows = (len(items) + COLS - 1) // COLS
beside.renderer()
s = bpy.context.scene
s.world = bpy.data.worlds.new("w")
s.world.use_nodes = True
s.world.node_tree.nodes["Background"].inputs[0].default_value = (0.20, 0.22, 0.25, 1)
s.world.node_tree.nodes["Background"].inputs[1].default_value = 0.55
for way, energy, colour in (((-0.6, -1.0, 0.8), 2.6, (1, 0.90, 0.76)), ((0.9, 0.7, 0.7), 2.4, (0.72, 0.84, 1)), ((0.8, -0.8, 0.1), 0.6, (0.9, 0.95, 1))):
    l = bpy.data.lights.new("sun", "SUN")
    l.energy, l.color, l.angle = energy, colour, 0.2
    o = bpy.data.objects.new("sun", l)
    o.rotation_euler = (-Vector(way)).to_track_quat("-Z", "Y").to_euler()
    s.collection.objects.link(o)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
s.collection.objects.link(cam)
s.camera = cam
cam.data.type = "ORTHO"
w, h = COLS * WIDE, rows * TALL
cam.data.ortho_scale = max(w, h)
cam.location = ((COLS - 1) * WIDE / 2, -6, 1.645 - (rows - 1) * TALL / 2)
cam.rotation_euler = (math.pi / 2, 0, 0)
s.render.resolution_x, s.render.resolution_y = int(COLS * PX), int(rows * TALL / WIDE * PX)
s.cycles.samples = 40
s.view_settings.exposure = 0.3
s.render.filepath = OUT
bpy.ops.render.render(write_still=True)
