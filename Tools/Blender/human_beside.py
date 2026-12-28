"""A human of the game beside a guard of the game, in the guards' own light: what each is worth, from the same files the game
loads (FBX and maps), dressed as the game dresses them (human_look.py). The room, the lamps and the cameras are those of
the guard pictures the user approved, so a person's picture can be laid beside a guard's.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_beside.py -- <out folder>
          [who=sysadmin] [outfit=vest,cargo,…] [models=<Models/Humans>] [textures=<Textures/Humans>] [slot=2] [tag=before]
          [guard=<Art root>[:KitA]] [shots=body,head,face,profile,torso,hand,feet,far,dark] [q=60] [take=Idle] [frame=1]
          [turn=180] [clay] [flat]

`guard=…` alone (who=none) shoots the guard with the same cameras; both given: the pair in one picture (shot `pair`), at
their real sizes. `clay` — one grey material over the normal maps (is it the form or the paint?), `flat` — without them.
Pictures: <out>/<tag>_<who or guard>_<shot>.png."""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import human_look as look  # noqa: E402

GAME = os.path.join(HERE, "..", "..", "Assets", "_Game")
# PlayerLooks.cs
SKIN = [(0.93, 0.76, 0.62), (0.78, 0.58, 0.44), (0.96, 0.82, 0.7), (0.55, 0.38, 0.28)]
TEAM = [(0.95, 0.55, 0.2), (0.3, 0.7, 0.95), (0.6, 0.9, 0.3), (0.9, 0.4, 0.8)]
CLOTHES = {"hoodie": (0.22, 0.24, 0.3), "shirt": (0.85, 0.87, 0.9), "vest": (0.45, 0.43, 0.32), "jumper": (0.62, 0.52, 0.46)}
DARK = (0.06, 0.06, 0.07)
SLOT_OF = {"backend": 0, "qa": 1, "sysadmin": 2, "designer": 3}

# name: (camera, looking at, lens, width, height, f-stop) — body, head and torso are the approved guard pictures' own
SHOTS = {
    "body": ((-1.35, -3.95, 1.32), (0.05, -0.05, 0.98), 62, 1000, 1300, None),
    "head": ((-0.62, -1.42, 1.62), (0.0, -0.10, 1.66), 75, 1000, 820, 8),
    "face": ((-0.16, -1.10, 1.70), (0.0, -0.10, 1.68), 85, 900, 900, 11),
    "profile": ((-1.10, -0.18, 1.70), (0.0, -0.06, 1.68), 85, 900, 900, 11),
    "torso": ((-0.85, -1.9, 1.3), (0.03, -0.05, 1.2), 60, 1000, 1000, None),
    "hand": ((-0.75, -0.95, 1.02), (-0.27, -0.06, 0.88), 85, 900, 900, 11),
    "feet": ((-0.75, -1.35, 0.62), (0.0, -0.08, 0.16), 60, 1000, 800, None),
    "far": ((-1.7, -4.3, 1.62), (0.0, 0.0, 1.0), 38, 1000, 800, None),
    "dark": ((-0.75, -3.3, 1.55), (0.12, 0.0, 1.12), 40, 1400, 800, None),
    "pair": ((-0.55, -4.6, 1.45), (0.0, 0.0, 0.98), 50, 1500, 1300, None),
}


def srgb(c):
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c) + (1.0,)


# --------------------------------------------------------------------------- the game's materials

class Tree:
    def __init__(self, name):
        self.m = bpy.data.materials.new(name)
        self.m.use_nodes = True
        self.t = self.m.node_tree
        self.t.nodes.clear()
        self.out = self.n("OutputMaterial")
        self.b = self.n("BsdfPrincipled")
        self.link(self.b.outputs[0], self.out.inputs[0])

    def n(self, kind, **kw):
        x = self.t.nodes.new("ShaderNode" + kind)
        for k, v in kw.items():
            setattr(x, k, v)
        return x

    def link(self, a, b):
        self.t.links.new(a, b)
        return b

    def image(self, path, colour=False, uv=None, interpolation="Linear"):
        x = self.n("TexImage", interpolation=interpolation)
        x.image = bpy.data.images.load(path, check_existing=True)
        x.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"
        x.image.alpha_mode = "CHANNEL_PACKED"
        if uv:
            self.link(uv, x.inputs[0])
        return x

    def times(self, a, b, amount=1.0):
        """a · b, colours or sockets; `amount`: a socket or a number, how much of b."""
        x = self.n("Mix", data_type="RGBA", blend_type="MULTIPLY")
        for s, v in ((x.inputs[0], amount), (x.inputs[6], a), (x.inputs[7], b)):
            if hasattr(v, "is_output"):
                self.link(v, s)
            else:
                s.default_value = v
        return x.outputs[2]


def maps(folder, stem):
    return {k: os.path.join(folder, f"{stem}_{k}.png") for k in ("base", "normal", "mask")}


def lit(name, m, tint, flat=False, clay=False):
    """URP's Lit: albedo × tint, the mask's metal (R), occlusion (G) and smoothness (A), a tangent-space normal map."""
    t = Tree(name)
    base, mask = t.image(m["base"], True), t.image(m["mask"])
    ch = t.n("SeparateColor")
    t.link(mask.outputs[0], ch.inputs[0])
    colour = (0.35, 0.35, 0.35, 1) if clay else t.times(base.outputs[0], tint)
    # (occlusion darkens what comes from all round only: as a little of the albedo here, for the lamps are area lights)
    ao = t.n("CombineColor")
    for i in range(3):
        t.link(ch.outputs[1], ao.inputs[i])
    t.link(t.times(colour, ao.outputs[0], 0.5), t.b.inputs["Base Color"])
    if clay:
        t.b.inputs["Roughness"].default_value = 0.6
    else:
        t.link(ch.outputs[0], t.b.inputs["Metallic"])
        rough = t.n("Math", operation="SUBTRACT")
        rough.inputs[0].default_value = 1.0
        t.link(mask.outputs[1], rough.inputs[1])
        t.link(rough.outputs[0], t.b.inputs["Roughness"])
    if not flat:
        nm = t.n("NormalMap")
        t.link(t.image(m["normal"]).outputs[0], nm.inputs[1])
        t.link(nm.outputs[0], t.b.inputs["Normal"])
    return t


def skin(textures, stem, tint, amounts, iris, flat, clay):
    """Stealth/Skin: Lit with the paint's masks (SkinInput.hlsl SkinPaint). `amounts`: the face's form (a woman's own colour and calmer
    relief), freckles, lips, eye shadow."""
    t = lit("Skin", maps(textures, stem), tint, flat, clay)
    if clay:
        return t.m
    hers = os.path.join(textures, stem + "_soft_base.png")
    if amounts[0] > 0 and os.path.exists(hers):
        his = next(n for n in t.m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image.filepath.endswith("_base.png"))
        ends = [l.to_socket for l in his.outputs[0].links]
        mix = t.n("Mix", data_type="RGBA")
        mix.inputs[0].default_value = amounts[0]
        t.link(his.outputs[0], mix.inputs[6])
        t.link(t.image(hers, True).outputs[0], mix.inputs[7])
        for e in ends:
            t.link(mix.outputs[2], e)
        for n in t.m.node_tree.nodes:
            if n.type == "NORMAL_MAP":
                n.inputs[0].default_value = 1 - 0.5 * amounts[0]
    into = t.b.inputs["Base Color"]
    c = into.links[0].from_socket
    p = []
    for i in (1, 2, 3):
        s = t.n("SeparateColor")
        t.link(t.image(os.path.join(textures, f"{stem}_paint{i}.png")).outputs[0], s.inputs[0])
        p.append(s)
    for mask, much, take in ((p[0].outputs[1], amounts[1], (0.18, 0.34, 0.44)), (p[0].outputs[2], amounts[2], (0.06, 0.20, 0.16)),
                             (p[1].outputs[0], amounts[3], (0.30, 0.36, 0.30))):
        k = t.n("Math", operation="MULTIPLY")
        t.link(mask, k.inputs[0])
        k.inputs[1].default_value = max(0.0, much)
        c = t.times(c, tuple(1 - x for x in take) + (1,), k.outputs[0])
    if iris:
        c = t.times(c, tuple(x / 0.62 for x in iris[:3]) + (1,), p[2].outputs[2])                             # (linear in the file)
    t.link(c, into)
    return t.m


def hair_look(models, item):
    """How much of hair's shine an item has and which picture its cards are cut out of (its .json; the base's own hair: the base's)."""
    path = os.path.join(models, f"human_base__{item}.json")
    car = json.load(open(path if os.path.exists(path) else os.path.join(models, "human_base.json"), encoding="utf-8"))
    return car.get("sheen", 1.0), car.get("strands", "strands")


def hair(textures, tint, soft, sheen=1.0, strands="strands"):
    """Stealth/Hair, as near as a path tracer's own shader comes: the strands' alpha, the depth shade of the card's second UV."""
    t = Tree("HairSoft" if soft else "Hair")
    s = t.image(os.path.join(textures, f"hair_{strands}.png"), True)
    card = t.n("UVMap", uv_map="Card")
    xy = t.n("SeparateXYZ")
    t.link(card.outputs[0], xy.inputs[0])
    shade = t.n("MapRange")
    shade.inputs[3].default_value = 0.15
    t.link(xy.outputs[1], shade.inputs[0])
    strand = t.n("SeparateColor")                                             # (red: how light; green and blue are the game's own: strands.py)
    t.link(s.outputs[0], strand.inputs[0])
    lit_, grey = t.n("CombineColor"), t.n("CombineColor")
    for i in range(3):
        t.link(strand.outputs[0], lit_.inputs[i])
        t.link(shade.outputs[0], grey.inputs[i])
    t.link(t.times(t.times(lit_.outputs[0], tint), grey.outputs[0]), t.b.inputs["Base Color"])
    t.b.inputs["Roughness"].default_value = 0.42 + 0.30 * (1 - sheen)
    t.b.inputs["Specular IOR Level"].default_value = 0.35 * sheen
    a = t.n("Math", operation="MULTIPLY" if soft else "GREATER_THAN")
    t.link(s.outputs[1], a.inputs[0])
    a.inputs[1].default_value = 0.8 if soft else 0.45
    t.link(a.outputs[0], t.b.inputs["Alpha"])
    turn, at, way = t.n("MapRange"), t.n("NewGeometry"), t.n("VectorMath", operation="SCALE")             # (a card is lit by its hair's own round from both sides)
    turn.inputs[3].default_value, turn.inputs[4].default_value = 1, -1
    t.link(at.outputs["Backfacing"], turn.inputs[0])
    t.link(at.outputs["Normal"], way.inputs[0])
    t.link(turn.outputs[0], way.inputs["Scale"])
    t.link(way.outputs[0], t.b.inputs["Normal"])
    return t.m


# --------------------------------------------------------------------------- the two of them

def human(a):
    """The person as the game dresses them, standing in a take. The objects that are seen."""
    who, models, textures = a["who"], a["models"], a["textures"]
    fig = look.Figure(who, models, a["outfit"])
    a["rise"] = 1.66 * (fig.rig.scale[2] - 1)
    fallback = os.path.join(GAME, "Art", "Textures", "Humans")
    at = lambda stem: textures if os.path.exists(os.path.join(textures, stem + "_base.png")) else fallback
    slot = a["slot"]
    top = next((i for i in fig.outfit if look.SLOTS.get(i.split("@")[0]) == "top"), "hoodie")
    sliders = look.sliders(fig.side, fig.preset["values"] if fig.preset else None)
    paint = [sliders.get(p, 0.0) for p in ("sex_face", "freckles", "lip_colour", "eye_shadow")]
    tone = srgb(SKIN[slot])
    own = fig.side.get("items", {})
    hair_c = (*fig.preset["hair_colour"], 1) if fig.preset else (0.02, 0.015, 0.01, 1)                    # (linear in the file)
    brows = tuple(c * 0.17 for c in hair_c[:3]) + (1,) if fig.preset else hair_c
    seen, tris = [], {}
    for name, o in fig.objects.items():
        if o.hide_render:
            continue
        part, _, s = name.partition(".")
        item = next((i for i in fig.outfit if s and look.SLOTS.get(i.split("@")[0], "hair") == s), None)
        stem = f"human_base__{item}_outfit"
        if not item or own.get(s) == item and not os.path.exists(os.path.join(textures, stem + "_base.png")):
            stem = "human_base_outfit"                                                                  # (the base's own things share one set)
        tex = at(stem)
        if part == "AccentHead":
            m = skin(at("human_base_skin"), "human_base_skin", tone, paint, None, a["flat"], a["clay"])
        elif part == "Sclera":
            m = skin(at("human_base_skin"), "human_base_skin", (1, 1, 1, 1), (0, 0, 0, 0), fig.preset["iris"] if fig.preset else (0.3, 0.25, 0.2), a["flat"], False)
        elif part.startswith("Brows") or name.startswith("Hair."):
            m = hair(textures if os.path.exists(os.path.join(textures, "hair_strands.png")) else fallback,
                     brows if part.startswith("Brows") else hair_c, part.startswith("Brows") or item == "stubble", *((1.0,) if part.startswith("Brows") else hair_look(models, item)))
        else:
            tint = hair_c if s in ("hair", "beard") else srgb(CLOTHES.get(top.split("@")[0], CLOTHES["hoodie"])) if part.startswith("Body") else \
                srgb(TEAM[slot]) if part.startswith("Accent") else srgb(DARK) if part.startswith("Eye") else (1, 1, 1, 1)
            m = lit(name, maps(tex, stem), tint, a["flat"], a["clay"]).m
        o.data.materials.clear()
        o.data.materials.append(m)
        o.data.calc_loop_triangles()
        tris[name] = len(o.data.loop_triangles)
        seen.append(o)
    print(f"TRIS {who}: {sum(tris.values())}", " ".join(f"{k} {v}" for k, v in tris.items()))
    if fig.missing:
        print("MISSING", fig.missing)
    act = next((x for x in bpy.data.actions if x.name.split("|")[-1] == a["take"]), None)
    if act:
        fig.rig.animation_data_create()
        fig.rig.animation_data.action = act
        if hasattr(fig.rig.animation_data, "action_slot") and act.slots:
            fig.rig.animation_data.action_slot = act.slots[0]
    bpy.context.scene.frame_set(a["frame"])
    return fig.rig, [fig.rig] + seen


def guard(root, kit, a):
    """The guard's body and one look's kit, as the game wears them."""
    before = set(bpy.data.objects)
    had = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=os.path.join(root, "Models", "Robots", "Guard", "guard.fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    rig, seen, tris = next(o for o in new if o.type == "ARMATURE"), [], 0
    for o in new:
        name = o.name.split(".")[0]
        if o.type != "MESH":
            continue
        if name.startswith("Kit") and name != kit:
            bpy.data.objects.remove(o)
            continue
        o.data.materials.clear()
        if name == "Eye":
            t = Tree("Eye")
            t.b.inputs["Emission Color"].default_value = (1, 0.30, 0.07, 1)
            t.b.inputs["Emission Strength"].default_value = 3.0
            o.data.materials.append(t.m)
        elif name.startswith("Eye"):
            o.hide_render = True
        else:
            o.data.materials.append(lit("Guard" + name, maps(os.path.join(root, "Textures", "Guard"), "guard_" + name.lower()), (1, 1, 1, 1), a["flat"], a["clay"]).m)
        o.data.calc_loop_triangles()
        tris += len(o.data.loop_triangles)
        seen.append(o)
    print("TRIS guard", tris)
    acts = [x for x in bpy.data.actions if x not in had]
    act = next((x for x in acts if x.name.split("|")[-1].split(".")[0] == "Idle"), None)
    if act:
        rig.animation_data_create()
        rig.animation_data.action = act
        if act.slots:
            rig.animation_data.action_slot = act.slots[0]
    else:
        print("guard takes:", [x.name for x in acts])
    return rig, [rig] + seen


# --------------------------------------------------------------------------- the room of the guard pictures

def surface(name, scale):
    base = os.path.join(GAME, "Art", "External", "Textures", name)
    t = Tree(name)
    co, mp = t.n("TexCoord"), t.n("Mapping")
    mp.inputs["Scale"].default_value = (scale,) * 3
    t.link(co.outputs["Object"], mp.inputs[0])
    t.b.inputs["Roughness"].default_value = 0.55
    for f in sorted(os.listdir(base)):
        low = f.lower()
        if low.endswith(".meta") or os.path.getsize(os.path.join(base, f)) < 1000:
            continue
        colour, normal = any(k in low for k in ("diff", "albedo", "col")), "nor" in low
        if not colour and not normal:
            continue
        i = t.image(os.path.join(base, f), colour, mp.outputs[0])
        i.projection, i.projection_blend = "BOX", 0.2
        if normal:
            nm = t.n("NormalMap")
            t.link(i.outputs[0], nm.inputs[1])
            t.link(nm.outputs[0], t.b.inputs["Normal"])
        else:
            t.link(i.outputs[0], t.b.inputs["Base Color"])
    return t.m


def slab(size, at, m):
    bpy.ops.mesh.primitive_cube_add(size=1, location=at)
    o = bpy.context.object
    o.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(m)


def lamp(at, to, energy, colour, size, spot=None):
    l = bpy.data.lights.new("lamp", "SPOT" if spot else "AREA")
    l.energy, l.color = energy, colour
    if spot:
        l.shadow_soft_size, l.spot_size, l.spot_blend = size, spot, 0.6
    else:
        l.shape, l.size = "DISK", size
    o = bpy.data.objects.new("lamp", l)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)


def room():
    s = bpy.context.scene
    wall = surface("plastered_wall_04", 0.45)
    slab((9, 9, 0.1), (0, 0, -0.05), surface("concrete_floor_worn_001", 0.5))
    slab((9, 0.1, 4), (0, 2.3, 2), wall)
    slab((0.1, 9, 4), (3.2, 0, 2), wall)
    lamp((-1.5, -1.9, 2.7), (0, -0.05, 1.35), 46, (1, 0.83, 0.62), 0.28)
    lamp((2.0, 1.5, 2.3), (0, 0, 1.4), 52, (0.50, 0.68, 1), 0.9)
    lamp((-1.9, 1.5, 1.9), (0, 0, 1.3), 24, (0.50, 0.68, 1), 0.6)
    lamp((0.9, -3.6, 1.2), (0, 0, 0.9), 13, (0.75, 0.85, 1), 2.0)
    s.world = bpy.data.worlds.new("Room")
    s.world.use_nodes = True
    s.world.node_tree.nodes["Background"].inputs[0].default_value = (0.012, 0.014, 0.018, 1)


def device():
    """Cycles on the graphics card, by whatever it speaks; "CPU" where there is none."""
    p = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA", "HIP"):
        try:
            p.compute_device_type = kind
        except TypeError:                                    # (not in this build or on this machine)
            continue
        p.get_devices()
        if any(d.type == kind for d in p.devices):
            for d in p.devices:
                d.use = d.type == kind
            return "GPU"
    return "CPU"


def renderer():
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device, s.cycles.use_denoising, s.cycles.max_bounces = device(), True, 6
    s.cycles.transparent_max_bounces = 48                   # (the hair's cards lie many deep)
    s.view_settings.view_transform, s.view_settings.look = "AgX", "AgX - Medium High Contrast"
    s.view_settings.exposure = 1.0


def shoot(path, name, q, shift=(0, 0, 0)):
    s = bpy.context.scene
    at, to, lens, w, h, f = SHOTS[name]
    at, to = Vector(at) + Vector(shift), Vector(to) + Vector(shift)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    s.collection.objects.link(cam)
    s.camera, cam.location, cam.data.lens = cam, at, lens
    cam.rotation_euler = (to - at).to_track_quat("-Z", "Y").to_euler()
    if f:
        cam.data.dof.use_dof, cam.data.dof.aperture_fstop = True, f
        cam.data.dof.focus_distance = (to - at).length - 0.05
    s.render.resolution_x, s.render.resolution_y = w * q // 100, h * q // 100
    s.cycles.samples = max(24, int(1.3 * q))
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("DONE", os.path.basename(path), flush=True)


def carry(things, move):
    """Moves someone as a whole (a take holds the armature itself in its place, and a part may hang on nothing: an empty takes
    all that has no parent)."""
    e = bpy.data.objects.new("carry", None)
    bpy.context.scene.collection.objects.link(e)
    for o in things:
        while o.parent:
            o = o.parent
        if o is not e:
            o.parent = e
    e.matrix_world = move


def options(args, **more):
    """What a command line says: `name=value`s over the defaults, `clay` and `flat`."""
    a = {"guard": None, "shots": "body,head,torso", "q": 60, "take": "Idle", "frame": 1, "turn": 0.0, **more}
    a.update({k: v for k, v in (x.split("=", 1) for x in args if "=" in x)})
    a["frame"], a["clay"], a["flat"] = int(a["frame"]), "clay" in args, "flat" in args
    return a


def stage(things, a, out, label):
    """Everybody in the room (`things`: those of the person, if any), beside a["guard"] if there is one, each turned by a["turn"]:
    the shots of a["shots"], as <out>/<label>_<shot>.png."""
    os.makedirs(out, exist_ok=True)
    who = [things] if things else []
    if a["guard"]:
        root, _, kit = a["guard"].rpartition(":") if ":Kit" in a["guard"] else (a["guard"], "", "KitA")
        who.append(guard(root, kit, a)[1])
    turn = Matrix.Rotation(math.radians(float(a["turn"])), 4, "Z")
    for things, x in zip(who, (-0.52, 0.55) if len(who) == 2 else (0,)):
        carry(things, Matrix.Translation((x, 0, 0)) @ turn)
    bpy.context.view_layer.update()
    room()
    renderer()
    for name in a["shots"].split(","):
        if name == "dark":
            for o in bpy.context.scene.objects:
                if o.type == "LIGHT":
                    o.data.energy *= 0.035
            lamp((2.9, 1.7, 2.2), (0, 0.1, 1.2), 70, (0.45, 0.62, 1), 0.5)
            lamp((-0.55, -3.9, 1.45), (0.02, 0, 1.45), 75, (1, 0.95, 0.86), 0.02, 0.26)
        # (a head's pictures at the height of the person's own head)
        shoot(os.path.join(out, f"{label}_{name}.png"), name, int(a["q"]), (0, 0, a.get("rise", 0.0) if name in ("head", "face", "profile") else 0.0))


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    a = options(args[1:], who="sysadmin", models=os.path.join(GAME, "Art", "Models", "Humans"), textures=os.path.join(GAME, "Art", "Textures", "Humans"),
                outfit=None, slot=None, tag="now")
    who = a["who"]
    a["slot"] = int(a["slot"]) if a["slot"] else SLOT_OF.get(who, 0)
    a["outfit"] = look.outfit_of(who, a["outfit"].split(",")) if a["outfit"] else None
    things = None
    if who != "none":
        things = human(a)[1]                                 # (reads the factory settings anew: first)
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    label = a["tag"] + "_" + (who if who != "none" else "guard" + (a["guard"].split(":Kit")[-1] if ":Kit" in a["guard"] else "A"))
    stage(things, a, os.path.abspath(args[0]), label)


if __name__ == "__main__":
    main()
