"""Faces of the character creator on one sheet: each a mix of its sliders, with its own hair, brows and paint, from the files the
game loads — the front and three quarters.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/faces.py -- <out.png> <faces> [<models> <textures>]
          [cols=7] [px=340] [turns=0,35] [clay] [live]   (live: the shapes as humanlib/shape.py makes them now, not the files')
faces: men | women — the character creator's ready ones, read out of Scripts/Core/Player/HumanFaces.cs; men+<file> | women+<file> — those and new ones
          after them, the file's lines written as there: new("name", "qa", "bob", "sex_face 1, …"),
       or a .json of any people:
          [{"name": "…", "of": "qa" (a preset's sliders to start from; none: all at rest), "look": {"sex": 1, "jaw_w": -0.4, …},
          "hair": "bob", "beard": "", "brow": 0…3, "tone": [r, g, b] (linear), "iris": […], "skin": 0…3}, …]"""
import json
import math
import os
import re
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import human_beside as beside  # noqa: E402
import human_look as look  # noqa: E402
from humanlib import shape  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:]
how = dict(a.split("=", 1) for a in args if "=" in a)
files = [a if a.split("+")[0] in ("men", "women") else os.path.abspath(a) for a in args if "=" not in a and a not in ("clay", "live")]
OUT, FACES = files[:2]
MODELS = files[2] if len(files) > 2 else os.path.join(beside.GAME, "Art", "Models", "Humans")
TEXTURES = files[3] if len(files) > 3 else os.path.join(beside.GAME, "Art", "Textures", "Humans")
COLS, PX, CLAY, LIVE = int(how.get("cols", 7)), int(how.get("px", 340)), "clay" in args, "live" in args
TURNS = [float(x) for x in how.get("turns", "0,35").split(",")]
WIDE, TALL = 0.27, 0.33
TONES = ((0.012, 0.010, 0.010), (0.033, 0.015, 0.008), (0.10, 0.033, 0.012), (0.21, 0.105, 0.047))


def ready(who, new=None):
    """The game's ready faces of a form and those of a file of new ones, each with its own hair; the hair's and the skin's colours go round."""
    text = open(os.path.join(beside.GAME, "Scripts", "Core", "Player", "HumanFaces.cs"), encoding="utf-8").read()
    table = text[text.index(f"s_{who.capitalize()} ="):]
    table = table[:table.index("};")] + (open(new, encoding="utf-8").read() if new else "")
    out = []
    for i, m in enumerate(re.finditer(r'new\("(\w+)", "(\w+)", "(\w+)", "([^"]*)"\)', table)):
        name, brow, hair, sliders = m.groups()
        numbers = {k: float(v) for k, v in (s.split(" ") for s in sliders.split(", "))}
        out.append(dict(name=name, hair=hair, brow=["backend", "qa", "sysadmin", "designer"].index(brow), skin=i % 3, tone=TONES[(i * 2 + 1) % 4],
                        look=dict(numbers, sex=float(who == "women"))))
    return out


faces = ready(*FACES.split("+", 1)) if FACES.split("+")[0] in ("men", "women") else json.load(open(FACES, encoding="utf-8"))
side = json.load(open(os.path.join(MODELS, "human_base.json"), encoding="utf-8"))
PAINT = ("sex_face", "freckles", "lip_colour", "eye_shadow")         # (what the skin is painted by: human_beside.skin)
NAMES = ["sex", "height"] + side["params"]                             # (what a preset's numbers are, in their order)


def load(name):
    had = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, name + ".fbx"), use_anim=False)
    new = [o for o in bpy.data.objects if o not in had]
    for o in new:
        o.hide_render = True
    return [o for o in new if o.type == "MESH"]


read = {}


def shaped(o, weights, place, material, low=None):
    """A copy of a mesh at rest with its shapes mixed, in its place on the sheet."""
    me = o.data.copy()
    keys = o.data.shape_keys
    n = len(me.vertices)
    rest = np.empty(n * 3)
    o.data.vertices.foreach_get("co", rest)
    x = rest.copy()
    if LIVE:
        if o.name not in read:
            m = np.array(o.matrix_world)
            read[o.name] = shape.offsets(rest.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]), np.linalg.inv(m[:3, :3]).T
        off, back = read[o.name]
        x = (rest.reshape(-1, 3) + sum((off[k] * w for k, w in weights.items() if k in off), 0 * off["sex"]) @ back).ravel()
    elif keys:
        ref = np.empty(n * 3)
        keys.reference_key.data.foreach_get("co", ref)
        x = ref.copy()
        for k, w in weights.items():
            if w and k in keys.key_blocks:
                a = np.empty(n * 3)
                keys.key_blocks[k].data.foreach_get("co", a)
                x += w * (a - ref)
    c = bpy.data.objects.new("c", me)
    bpy.context.scene.collection.objects.link(c)
    if me.shape_keys:
        c.shape_key_clear()
    me.vertices.foreach_set("co", x)
    if low is not None:
        import bmesh
        m = bmesh.new()
        m.from_mesh(me)
        bmesh.ops.delete(m, geom=[v for v in m.verts if (o.matrix_world @ v.co).z < low], context="VERTS")
        m.to_mesh(me)
        m.free()
    me.materials.clear()
    me.materials.append(material)
    me.update()
    c.matrix_world = place @ o.matrix_world


bpy.ops.wm.read_factory_settings(use_empty=True)
whole = load("human_base")
parts = {o.name.split(".")[0]: o for o in whole}
own = [o for o in whole if o.name.startswith("Hair")]
loaded = {}
rows = 0
for i, f in enumerate(faces):
    preset = next((p for p in side["presets"] if p["who"] == f.get("of")), None)
    values = look.sliders(side, preset["values"] if preset else None, {k: v for k, v in f.get("look", {}).items() if k not in PAINT[1:] and k != "height"})
    paint = [f.get("look", {}).get(p, preset["values"][NAMES.index(p)] if preset else 0.0) for p in PAINT]
    weights = look.keys_of(values)
    tone = tuple(f.get("tone", preset["hair_colour"] if preset else (0.045, 0.028, 0.018)))
    iris = tuple(f.get("iris", preset["iris"] if preset else (0.25, 0.18, 0.11)))
    skin = beside.skin(TEXTURES, "human_base_skin", beside.srgb(beside.SKIN[f.get("skin", 0)]), paint, None, False, CLAY)
    for n in skin.node_tree.nodes:
        if n.type == "NORMAL_MAP":
            n.inputs[0].default_value *= f.get("relief", 1.0)
        if f.get("flat") and n.type == "BSDF_PRINCIPLED":
            for l in list(n.inputs["Base Color"].links):
                skin.node_tree.links.remove(l)
            n.inputs["Base Color"].default_value = (0.45, 0.30, 0.24, 1)
    eyes = beside.skin(TEXTURES, "human_base_skin", (1, 1, 1, 1), (0, 0, 0, 0), iris, False, False)
    fine = beside.hair(TEXTURES, tuple(c * 0.17 for c in tone) + (1,), True)
    brow = f.get("brow", ("backend", "qa", "sysadmin", "designer").index(preset["brow"]) if preset else 0)
    for j, turn in enumerate(TURNS):
        row = (i // COLS) * len(TURNS) + j
        rows = max(rows, row + 1)
        place = Matrix.Translation(((i % COLS) * WIDE, 0, -row * TALL)) @ Matrix.Rotation(math.radians(-turn), 4, "Z")
        shaped(parts["AccentHead"], weights, place, skin, 1.49)
        shaped(parts["Sclera"], weights, place, eyes)
        shaped(parts[f"Brows{brow}"], weights, place, fine)
        for item in (f.get("hair", preset["hair"] if preset else ""), f.get("beard", "")):
            if not item:
                continue
            if item not in loaded:
                loaded[item] = own if item == "messy" else load(f"human_base__{item}")
            soft = item == "stubble"
            m = beside.hair(TEXTURES, tone + (1,), soft, *beside.hair_look(MODELS, item))
            for o in loaded[item]:
                shaped(o, weights, place, m)

beside.renderer()
s = bpy.context.scene
s.world = bpy.data.worlds.new("w")
s.world.use_nodes = True
s.world.node_tree.nodes["Background"].inputs[0].default_value = (0.20, 0.22, 0.25, 1)
s.world.node_tree.nodes["Background"].inputs[1].default_value = 0.7
for way, energy, colour in (((-0.6, -1.0, 0.7), 2.4, (1, 0.92, 0.80)), ((0.9, 0.7, 0.7), 1.8, (0.75, 0.86, 1)), ((0.9, -0.8, 0.1), 0.7, (0.9, 0.95, 1))):
    l = bpy.data.lights.new("sun", "SUN")
    l.energy, l.color, l.angle = energy, colour, 0.25
    o = bpy.data.objects.new("sun", l)
    o.rotation_euler = (-Vector(way)).to_track_quat("-Z", "Y").to_euler()
    s.collection.objects.link(o)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
s.collection.objects.link(cam)
s.camera, cam.data.type = cam, "ORTHO"
cols = min(COLS, len(faces))
w, h = cols * WIDE, rows * TALL
cam.data.ortho_scale = max(w, h)
cam.location = ((cols - 1) * WIDE / 2, -6, 1.655 - (rows - 1) * TALL / 2)
cam.rotation_euler = (math.pi / 2, 0, 0)
s.render.resolution_x, s.render.resolution_y = int(cols * PX), int(rows * TALL / WIDE * PX)
s.cycles.samples = 48
s.view_settings.exposure = 0.35
s.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("FACES", len(faces), "->", OUT)
