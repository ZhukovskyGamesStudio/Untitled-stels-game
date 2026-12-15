# The ground truth for the game's picture: a room written out by the autopilot scenario "roomexport"
# (Assets/_Game/Scripts/Game/DevAutomation.RoomExport.cs: scene.json, meshes.bin, tex_*.png), path traced in Cycles
# from the game's own eye.
#
#   blender -b --factory-startup --python Tools/Blender/room_reference.py -- <export dir> <out dir> [variants] [samples] [scale]
#
# Variants (comma separated, default all):
#   a_direct  the game's lamps as the game has them (points with their cookies and range), no bounces: checks the export
#   a_full    the same lamps, light bounced to the end: what the game's own lighting model would look like, solved right
#   b_area    the ceiling panels as the rectangles they are (the same light straight down), bounced
#   c_matter  b, and the surfaces varied: rounded edges, uneven sheen and colour, grime where surfaces meet
# Look development on top of b (what would make the room read as real; each adds to the one before):
#   d_expose  the camera exposes for the room (its average to middle grey) and the curve has contrast
#   e_albedo  the finishes at the brightness real ones have (a vinyl floor ~0.3, painted walls ~0.55)
#   f_design  each big diffuser replaced by two louvred strips (light goes down, not sideways)
# Content experiments on top of b: the room's content changes, the light's maths stays exact (each adds to the one before):
#   m1_response  things answer light as what they are made of: satin epoxy worktops, real glass (bottles, cabinet doors,
#                window panes), glossy dark screens, scrubbable satin wall paint, vinyl and varnish with their sheen,
#                moulded plastic without the orange peel, no finish brighter than a real white (0.85)
#   m2_worn      m1 used: uneven sheen (wipe marks, smudges), grime where surfaces meet, rounded edges (c's recipe)
#   l1_louvre    m2 under louvred fittings: the same watts sent down, little of it sideways
#   l2_task      m2 lit for work, not for the room: the ceiling at 30 %, a warm strip under every bench shelf,
#                glass-fronted cabinets lit inside, screens that light what is next to them
#   l3_night     m2 after hours: the ceiling off, the strips at 40 %, cabinets and screens, a street lamp through the windows
#   l3_plain     l3's light on the game's own materials (no m1, no m2): what the lighting does alone
# The picture goes through AgX at the game's exposure (the game's "agx" shots are its neighbours on the sheet).
import bpy, hashlib, json, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SRC = os.path.abspath(argv[0])
OUT = os.path.abspath(argv[1] if len(argv) > 1 else os.path.join(SRC, "cycles"))
VARIANTS = (argv[2] if len(argv) > 2 else "a_direct,a_full,b_area,c_matter").split(",")
SAMPLES = int(argv[3]) if len(argv) > 3 else 384
SCALE = float(argv[4]) if len(argv) > 4 else 1.0
os.makedirs(OUT, exist_ok=True)

scene_data = json.load(open(os.path.join(SRC, "scene.json"), encoding="utf-8"))
# another eye for the same room: ROOMREF_EYE="x,y,z,tx,ty,tz" (where it stands and what it looks at, Unity's axes),
# ROOMREF_TAG names its pictures (cycles_<variant>_<tag>.png)
TAG = os.environ.get("ROOMREF_TAG", "")
if os.environ.get("ROOMREF_EYE"):
    v = [float(x) for x in os.environ["ROOMREF_EYE"].split(",")]
    look = np.array(v[3:6]) - np.array(v[0:3])
    scene_data["eye"], scene_data["forward"], scene_data["up"] = v[0:3], (look / np.linalg.norm(look)).tolist(), [0.0, 1.0, 0.0]

LOOKDEV = ("d_expose", "e_albedo", "f_design")
# what a finish's colour is multiplied by in e_albedo and after (by material name) — for an export made before
# 2026-12-09, when the hospital's finishes were near white; the game's own are as bright as these since (see OLD_FINISHES)
ALBEDO = {"Clinic_Floor": 0.5, "Clinic_Wall": 0.7, "Wall": 0.8, "Clinic_Guard": 0.8}
OLD_FINISHES = any(m["name"] == "Clinic_Floor" and m["baseColor"][0] > 0.6 for m in scene_data["materials"])


RECIPES = {
    "m1_response": {"response"},
    "m2_worn": {"response", "wear"},
    "l1_louvre": {"response", "wear", "louvre"},
    "l2_task": {"response", "wear", "task", "glow"},
    "l3_night": {"response", "wear", "task", "glow", "street"},
    "l3_plain": {"task", "glow", "street"},  # the same light on the game's materials as they are: what the light alone does
    "l4_keep": {"response", "wear", "task", "glow"},   # the task lights added, the ceiling left as it is: what robots see by does not change
    "l4_dim60": {"response", "wear", "task", "glow"},  # the same with the ceiling at 60 %
}
CEILING = {"l2_task": 0.3, "l4_dim60": 0.6, "l3_night": 0.001, "l3_plain": 0.001}  # the room's own ceiling lamps, as a share of what they give now (0.001: off, a grey sheet)
TASK = {"l2_task": 1.0, "l3_night": 0.4, "l3_plain": 0.4}       # the strips under the bench shelves
STRIP_WATTS = 2.1                               # per metre: the worktop under it as bright as under a ceiling lamp now
STRIP_COLOR = (1.0, 0.80, 0.60)                 # ~3800 K against the ceiling's cold white
CABINET_WATTS = 2.0
CABINET_COLOR = (0.85, 0.93, 1.0)
STREET_WATTS = 700.0
STREET_COLOR = (1.0, 0.56, 0.22)                # sodium
SCREEN_GAIN = 4.0                               # a brighter screen: seen that bright too, not only lighting more
BENCH_TOP, BENCH_SHELF = "Rack_plastic_2B2E31", "Rack_powdercoat_3B3F43"  # (this lab's benches: what the strips look for)
BOTTLES = "Rack_ceramic_7A4A20"                 # (this lab's brown bottles; glass inside a merged mesh still casts a solid shadow)
WHITE = 0.85                                    # the brightest a real finish gets
# what a material becomes in "response", by its name ("=name" is the whole name); the first that fits wins
RESPONSE = [
    ("=" + BENCH_TOP, dict(rough=0.2, bump=0.1)),                       # cast epoxy resin
    ("=" + BOTTLES, dict(glass=(0.42, 0.14, 0.02), rough=0.04)),        # the reagent bottles: amber glass
    ("StairGlass", dict(glass=(0.93, 0.97, 0.98), rough=0.02)),         # cabinet and fridge doors, glassware
    ("=Window", dict(glass=(0.92, 0.96, 0.94), rough=0.02)),
    ("=ScreenOff", dict(rough=0.06)),
    ("=PropScreen", dict(rough=0.06)),
    ("Blinds_", dict(rough=0.4)),
    ("Clinic_Wall", dict(gain=1.6)),
    ("Theatre_Wall", dict(gain=1.4)),
    ("Clinic_Guard", dict(gain=1.4)),
    ("_leather", dict(gain=1.35)),
    ("_plastic_rough", dict(bump=0.5)),
    ("_plastic", dict(gain=1.25, bump=0.3)),
    ("_wood", dict(gain=1.3)),
    ("_oak", dict(gain=1.3)),
    ("Real_DarkWood", dict(gain=1.3)),
]


def response_of(name):
    for key, change in RESPONSE:
        if (name == key[1:]) if key.startswith("=") else (key in name):
            return change
    return {}


def physical_lamps(variant):
    return variant in ("b_area", "c_matter") + LOOKDEV or variant in RECIPES


def in_room(p, margin=0.3):
    """A point in Unity's axes: inside the exported room's box?"""
    return all(scene_data["boundsMin"][k] - margin <= p[k] <= scene_data["boundsMax"][k] + margin for k in range(3))


def mesh_arrays(e, raw):
    nv, ni, off = e["vertices"], e["indices"], e["offset"]
    co = np.frombuffer(raw, dtype="<f4", count=nv * 3, offset=off).reshape(-1, 3)
    idx = np.frombuffer(raw, dtype="<i4", count=ni, offset=off + nv * 32).reshape(-1, 3)
    return co, idx


def flat_rects(material, lo, hi):
    """The level faces of a material between two heights over the floor, as boxes (x0, x1, z0, z1, top) in Unity's axes."""
    raw = np.memmap(os.path.join(SRC, "meshes.bin"), dtype=np.uint8, mode="r")
    names = [m["name"] for m in scene_data["materials"]]
    floor = scene_data["floorY"]
    boxes = []
    for e in scene_data["meshes"]:
        if e.get("shadowOnly"):
            continue
        co, idx = mesh_arrays(e, raw)
        at = 0
        for mi, n in zip(e["materials"], e["counts"]):
            t = idx[at:at + n // 3]
            at += n // 3
            if mi < 0 or names[mi] != material:
                continue
            tri = co[t]
            nrm = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
            up = np.abs(nrm[:, 1]) > 0.95 * np.maximum(np.linalg.norm(nrm, axis=1), 1e-9)
            h = tri[:, :, 1].mean(axis=1) - floor
            for q in tri[up & (h >= lo) & (h <= hi)]:
                if in_room(q.mean(axis=0)):
                    boxes.append([q[:, 0].min(), q[:, 0].max(), q[:, 2].min(), q[:, 2].max(), q[:, 1].max()])
    merged = True
    while merged:  # boxes that touch are one surface
        merged = False
        out = []
        for b in boxes:
            for o in out:
                if b[0] <= o[1] + 0.05 and o[0] <= b[1] + 0.05 and b[2] <= o[3] + 0.05 and o[2] <= b[3] + 0.05:
                    o[:] = [min(o[0], b[0]), max(o[1], b[1]), min(o[2], b[2]), max(o[3], b[3]), max(o[4], b[4])]
                    merged = True
                    break
            else:
                out.append(list(b))
        boxes = out
    return [b for b in boxes if (b[1] - b[0]) * (b[3] - b[2]) > 0.1]


def to_blender(v):
    """Unity (x right, y up, z forward, left-handed) -> Blender (x right, y forward, z up)."""
    return Vector((v[0], v[2], v[1]))


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


# ---------------------------------------------------------------------------------------------------------- materials
IMAGES = {}


def image(name, data=False):
    key = (name, data)
    if key not in IMAGES:
        img = bpy.data.images.load(os.path.join(SRC, name), check_existing=False)
        img.colorspace_settings.name = "Non-Color" if data else "sRGB"
        img.alpha_mode = "CHANNEL_PACKED"
        IMAGES[key] = img
    return IMAGES[key]


MEANS = {}


def tex_mean(name):
    """A colour map's average brightness (linear): what the finish's colour is multiplied by."""
    if name not in MEANS:
        img = image(name, False)
        px = np.empty(img.size[0] * img.size[1] * 4, dtype=np.float32)
        img.pixels.foreach_get(px)
        v = px.reshape(-1, 4)[::97, :3]  # (stored values: sRGB)
        MEANS[name] = float(np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4).mean())
    return MEANS[name]


def build_material(m, index, variant):
    mat = bpy.data.materials.new(f"{index:03d}_{m['name']}")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    N = nt.nodes.new
    L = nt.links.new
    out = N("ShaderNodeOutputMaterial")
    bsdf = N("ShaderNodeBsdfPrincipled")
    base = list(m["baseColor"])
    flags = RECIPES.get(variant, ())
    change = response_of(m["name"]) if "response" in flags else {}
    glass = change.get("glass")
    if "response" in flags and not glass and not m.get("emission") and not m.get("shader", "").endswith("/Unlit"):
        seen = max(base[:3]) * (tex_mean(m["baseMap"]) if m.get("baseMap") else 1.0)
        if seen > WHITE:
            base[:3] = [c * WHITE / seen for c in base[:3]]
    if variant in ("e_albedo", "f_design") and OLD_FINISHES and m["name"] in ALBEDO:
        base[:3] = [c * ALBEDO[m["name"]] for c in base[:3]]
    tile = m.get("tile") or [1, 1, 0, 0]
    mapping = None

    def tex(name, data):
        nonlocal mapping
        if mapping is None:
            uv = N("ShaderNodeTexCoord")
            mapping = N("ShaderNodeMapping")
            mapping.inputs["Scale"].default_value = (tile[0], tile[1], 1)
            mapping.inputs["Location"].default_value = (tile[2], tile[3], 0)
            L(uv.outputs["UV"], mapping.inputs["Vector"])
        t = N("ShaderNodeTexImage")
        t.image = image(name, data)
        L(mapping.outputs["Vector"], t.inputs["Vector"])
        return t

    color = None  # a socket, or None for the plain colour
    if m.get("baseMap"):
        t = tex(m["baseMap"], False)
        mul = N("ShaderNodeMix")
        mul.data_type = "RGBA"
        mul.blend_type = "MULTIPLY"
        mul.inputs[0].default_value = 1
        L(t.outputs["Color"], mul.inputs[6])
        mul.inputs[7].default_value = (base[0], base[1], base[2], 1)
        color = mul.outputs[2]
    rough = None
    smooth = m.get("smoothness", 0.5) * change.get("gain", 1.0)
    metal = m.get("metallic", 0.0)
    flat = max(0.03, 1 - smooth)  # the roughness where no map gives it
    if "rough" in change:
        flat = change["rough"]
    if m.get("maskMap") and m.get("surface") and "rough" in change:
        t = tex(m["maskMap"], True)  # (the metal still comes from the map)
        sep = N("ShaderNodeSeparateColor")
        L(t.outputs["Color"], sep.inputs["Color"])
        mx = N("ShaderNodeMath")
        mx.operation = "MAXIMUM"
        L(sep.outputs["Red"], mx.inputs[0])
        mx.inputs[1].default_value = metal
        L(mx.outputs[0], bsdf.inputs["Metallic"])
    elif m.get("maskMap") and m.get("surface"):
        t = tex(m["maskMap"], True)
        s = N("ShaderNodeMath")
        s.operation = "MULTIPLY"
        L(t.outputs["Alpha"], s.inputs[0])
        s.inputs[1].default_value = smooth
        inv = N("ShaderNodeMath")
        inv.operation = "SUBTRACT"
        inv.inputs[0].default_value = 1
        L(s.outputs[0], inv.inputs[1])
        rough = inv.outputs[0]
        sep = N("ShaderNodeSeparateColor")
        L(t.outputs["Color"], sep.inputs["Color"])
        mx = N("ShaderNodeMath")
        mx.operation = "MAXIMUM"
        L(sep.outputs["Red"], mx.inputs[0])
        mx.inputs[1].default_value = metal
        L(mx.outputs[0], bsdf.inputs["Metallic"])
    else:
        bsdf.inputs["Metallic"].default_value = metal
    normal = None
    if m.get("bumpMap"):
        t = tex(m["bumpMap"], True)
        nm = N("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = m.get("bumpScale", 1.0) * change.get("bump", 1.0)
        L(t.outputs["Color"], nm.inputs["Color"])
        normal = nm.outputs["Normal"]

    opaque = m.get("queue", 2000) < 2500 or (m.get("surface") and m.get("queue", 2000) < 3000)
    if (variant == "c_matter" or "wear" in flags) and opaque and not m.get("emission") and not glass:
        # the surfaces varied: sheen and colour uneven over a metre or two, grime where surfaces meet, edges rounded
        geo = N("ShaderNodeNewGeometry")
        big = N("ShaderNodeTexNoise")
        big.inputs["Scale"].default_value = 0.9
        big.inputs["Detail"].default_value = 6
        big.inputs["Roughness"].default_value = 0.65
        L(geo.outputs["Position"], big.inputs["Vector"])
        fine = N("ShaderNodeTexNoise")
        fine.inputs["Scale"].default_value = 14
        fine.inputs["Detail"].default_value = 4
        L(geo.outputs["Position"], fine.inputs["Vector"])
        vary = N("ShaderNodeMath")  # −0.5 .. 0.5, mostly the big waves
        vary.operation = "MULTIPLY_ADD"
        L(big.outputs["Fac"], vary.inputs[0])
        vary.inputs[1].default_value = 0.75
        vary.inputs[2].default_value = -0.5
        vary2 = N("ShaderNodeMath")
        vary2.operation = "MULTIPLY_ADD"
        L(fine.outputs["Fac"], vary2.inputs[0])
        vary2.inputs[1].default_value = 0.25
        L(vary.outputs[0], vary2.inputs[2])
        r0 = N("ShaderNodeMath")
        r0.operation = "MULTIPLY_ADD"
        L(vary2.outputs[0], r0.inputs[0])
        r0.inputs[1].default_value = 0.45
        if rough is not None:
            L(rough, r0.inputs[2])
        else:
            r0.inputs[2].default_value = flat
        clamp = N("ShaderNodeClamp")
        clamp.inputs["Min"].default_value = 0.06
        L(r0.outputs[0], clamp.inputs["Value"])
        rough = clamp.outputs["Result"]
        ao = N("ShaderNodeAmbientOcclusion")
        ao.inputs["Distance"].default_value = 0.12
        ao.samples = 8
        grime = N("ShaderNodeMapRange")
        grime.inputs["From Min"].default_value = 0.35
        grime.inputs["From Max"].default_value = 0.95
        grime.inputs["To Min"].default_value = 0.55
        grime.inputs["To Max"].default_value = 1.0
        L(ao.outputs["AO"], grime.inputs["Value"])
        tone = N("ShaderNodeMath")  # 0.94 .. 1.06 of the colour
        tone.operation = "MULTIPLY_ADD"
        L(vary.outputs[0], tone.inputs[0])
        tone.inputs[1].default_value = 0.12
        tone.inputs[2].default_value = 1.0
        both = N("ShaderNodeMath")
        both.operation = "MULTIPLY"
        L(tone.outputs[0], both.inputs[0])
        L(grime.outputs["Result"], both.inputs[1])
        dark = N("ShaderNodeMix")
        dark.data_type = "RGBA"
        dark.blend_type = "MULTIPLY"
        dark.inputs[0].default_value = 1
        if color is not None:
            L(color, dark.inputs[6])
        else:
            dark.inputs[6].default_value = (base[0], base[1], base[2], 1)
        L(both.outputs[0], dark.inputs[7])
        color = dark.outputs[2]
        bevel = N("ShaderNodeBevel")
        bevel.samples = 6
        bevel.inputs["Radius"].default_value = 0.004
        if normal is not None:
            L(normal, bevel.inputs["Normal"])
        normal = bevel.outputs["Normal"]

    if glass:
        color = None  # (clear through: its colour is what it lets pass)
        base[:3] = glass
    if color is not None:
        L(color, bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (base[0], base[1], base[2], 1)
    if rough is not None:
        L(rough, bsdf.inputs["Roughness"])
    else:
        bsdf.inputs["Roughness"].default_value = flat
    if normal is not None:
        L(normal, bsdf.inputs["Normal"])
    if glass:
        for socket in bsdf.inputs:
            if socket.name in ("Transmission Weight", "Transmission"):
                socket.default_value = 1.0
        bsdf.inputs["IOR"].default_value = 1.5
        bsdf.inputs["Roughness"].default_value = change.get("rough", 0.02)

    surface = bsdf.outputs["BSDF"]
    glow = m.get("emission")
    if m.get("shader", "").endswith("/Unlit"):
        glow = base[:3]  # (an unlit thing is its own light: a lamp's glowing face)
    if glow and max(glow) > 0:
        em = N("ShaderNodeEmission")
        glow_map = m.get("emissionMap") or (m.get("baseMap") if m.get("shader", "").endswith("/Unlit") else None)
        if glow_map:
            t = tex(glow_map, False)
            mul = N("ShaderNodeMix")
            mul.data_type = "RGBA"
            mul.blend_type = "MULTIPLY"
            mul.inputs[0].default_value = 1
            L(t.outputs["Color"], mul.inputs[6])
            mul.inputs[7].default_value = (glow[0], glow[1], glow[2], 1)
            L(mul.outputs[2], em.inputs["Color"])
        else:
            em.inputs["Color"].default_value = (glow[0], glow[1], glow[2], 1)
        # what glows is drawn glowing and seen in mirrors, as in the game; it lights nothing (the lamps do that)
        if "glow" in flags and not m["name"].startswith("Lamp"):
            em.inputs["Strength"].default_value = SCREEN_GAIN  # (a screen lights what is next to it)
        else:
            lp = N("ShaderNodeLightPath")
            seen = N("ShaderNodeMath")
            seen.operation = "MAXIMUM"
            L(lp.outputs["Is Camera Ray"], seen.inputs[0])
            L(lp.outputs["Is Glossy Ray"], seen.inputs[1])
            L(seen.outputs[0], em.inputs["Strength"])
        if opaque:
            add = N("ShaderNodeAddShader")
            L(surface, add.inputs[0])
            L(em.outputs["Emission"], add.inputs[1])
            surface = add.outputs["Shader"]
        else:  # an additive glow (a halo, a lamp's hot middle): light over what is behind it
            tr = N("ShaderNodeBsdfTransparent")
            add = N("ShaderNodeAddShader")
            L(tr.outputs["BSDF"], add.inputs[0])
            L(em.outputs["Emission"], add.inputs[1])
            surface = add.outputs["Shader"]
    elif not opaque and not glass:
        alpha = base[3] if len(base) > 3 else 1.0
        bsdf.inputs["Alpha"].default_value = alpha
        bsdf.inputs["Roughness"].default_value = max(0.02, 1 - smooth)
    L(surface, out.inputs["Surface"])
    mat["glows"] = bool(glow and max(glow) > 0)
    mat["opaque"] = opaque
    return mat


# ------------------------------------------------------------------------------------------------------------- meshes
def stand_in():
    m = bpy.data.materials.get("stand_in")
    if m is None:
        m = bpy.data.materials.new("stand_in")
        m["glows"] = False
        m["opaque"] = True
    return m


def build_meshes(materials, panels=(), as_game=False, dark=False):
    path = os.path.join(SRC, "meshes.bin")
    raw = np.memmap(path, dtype=np.uint8, mode="r")
    count = 0
    written = set()
    for e in scene_data["meshes"]:
        if e.get("shadowOnly") and not as_game:
            continue  # (the game's shadow stand-ins: with real lamps the things themselves cast)
        nv, ni, off = e["vertices"], e["indices"], e["offset"]
        # every renderer of a static batch is written with the whole batch: one copy of it is enough
        key = (hashlib.md5(raw[off:off + nv * 32 + ni * 4].tobytes()).hexdigest(), tuple(e["materials"]), bool(e.get("shadowOnly")))
        if key in written:
            continue
        written.add(key)
        co = np.frombuffer(raw, dtype="<f4", count=nv * 3, offset=off).reshape(-1, 3)
        no = np.frombuffer(raw, dtype="<f4", count=nv * 3, offset=off + nv * 12).reshape(-1, 3)
        uv = np.frombuffer(raw, dtype="<f4", count=nv * 2, offset=off + nv * 24).reshape(-1, 2)
        idx = np.frombuffer(raw, dtype="<i4", count=ni, offset=off + nv * 32).reshape(-1, 3)[:, ::-1]  # (mirrored: the winding turns)
        co = co[:, [0, 2, 1]]
        no = no[:, [0, 2, 1]]
        me = bpy.data.meshes.new(e["name"])
        me.from_pydata(co.tolist(), [], idx.tolist())
        layer = me.uv_layers.new(name="UVMap")
        layer.data.foreach_set("uv", uv[idx.ravel()].ravel())
        slots = []
        face_mat = np.zeros(len(idx), dtype=np.int32)
        at = 0
        for mi, n in zip(e["materials"], e["counts"]):
            if mi not in slots:
                slots.append(mi)
            face_mat[at:at + n // 3] = slots.index(mi)
            at += n // 3
        for mi in slots:
            me.materials.append(materials[mi] if mi >= 0 else stand_in())
        me.polygons.foreach_set("material_index", face_mat)
        me.polygons.foreach_set("use_smooth", np.ones(len(idx), dtype=bool))
        me.update()
        lengths = np.linalg.norm(no, axis=1)
        if (lengths > 0.5).all():
            try:
                me.normals_split_custom_set_from_vertices(no.tolist())
            except Exception as ex:
                print("ROOMREF normals:", e["name"], ex)
        ob = bpy.data.objects.new(e["name"], me)
        bpy.context.collection.objects.link(ob)
        if as_game:  # shadows as the game casts them: its stand-ins cast, what it draws without a shadow has none
            if e.get("shadowOnly"):
                ob.visible_camera = ob.visible_diffuse = ob.visible_glossy = ob.visible_transmission = False
            elif not e.get("shadows", True):
                ob.visible_shadow = False
        # a glowing diffuser or halo casts no shadow of its lamp
        if all(mi >= 0 and (materials[mi]["glows"] or not materials[mi]["opaque"]) for mi in slots) and not e.get("shadowOnly"):
            ob.visible_shadow = False
            lamp = all(scene_data["materials"][mi]["name"].startswith("Lamp") for mi in slots)
            if dark and lamp and in_room(((co.min(axis=0) + co.max(axis=0)) * 0.5)[[0, 2, 1]]):
                ob.hide_render = True  # (the room's ceiling is off: its lamps' glow and halo with it)
            if panels and lamp:
                # a batch holds several lamps' faces: each piece (what is within a metre of a panel) must sit on its panel
                mid = [((np.array(lo) + np.array(hi)) * 0.5, lo, hi) for lo, hi in panels]
                near = np.stack([np.abs(co - c).max(axis=1) for c, _, _ in mid], axis=1)
                owner = near.argmin(axis=1)
                if (near.min(axis=1) < 1.0).all() and all(
                        all(mid[k][1][a] - 0.06 <= co[owner == k].mean(axis=0)[a] <= mid[k][2][a] + 0.06 for a in range(3))
                        for k in set(owner.tolist())):
                    ob.hide_render = True  # (the area lamp is the diffuser now)
        count += 1
    return count


# ------------------------------------------------------------------------------------------------------------- lights
def lamp_nodes(light, e, physical):
    """The game's lamp: its cookie (what goes up, the pool under it) and URP's cut at the range."""
    light.use_nodes = True
    nt = light.node_tree
    nt.nodes.clear()
    N = nt.nodes.new
    L = nt.links.new
    out = N("ShaderNodeOutputLight")
    em = N("ShaderNodeEmission")
    em.inputs["Color"].default_value = (1, 1, 1, 1)
    L(em.outputs["Emission"], out.inputs["Surface"])
    strength = None

    def times(a, b):
        if a is None:
            return b
        m = N("ShaderNodeMath")
        m.operation = "MULTIPLY"
        L(a, m.inputs[0])
        L(b, m.inputs[1])
        return m.outputs[0]

    if not physical and e["range"] > 0:
        lp = N("ShaderNodeLightPath")
        f = N("ShaderNodeMath")
        f.operation = "DIVIDE"
        L(lp.outputs["Ray Length"], f.inputs[0])
        f.inputs[1].default_value = e["range"]
        f4 = N("ShaderNodeMath")
        f4.operation = "POWER"
        L(f.outputs[0], f4.inputs[0])
        f4.inputs[1].default_value = 4
        s = N("ShaderNodeMath")
        s.operation = "SUBTRACT"
        s.use_clamp = True
        s.inputs[0].default_value = 1
        L(f4.outputs[0], s.inputs[1])
        s2 = N("ShaderNodeMath")
        s2.operation = "POWER"
        L(s.outputs[0], s2.inputs[0])
        s2.inputs[1].default_value = 2
        strength = times(strength, s2.outputs[0])
    cookie = e.get("cookie") or ""
    if cookie in ("hard", "soft", "pool") and e["type"] == "Point":
        tc = N("ShaderNodeTexCoord")
        sep = N("ShaderNodeSeparateXYZ")
        turn = N("ShaderNodeVectorMath")
        turn.operation = "SCALE"
        turn.inputs["Scale"].default_value = COOKIE_SIGN
        L(tc.outputs["Normal"], turn.inputs[0])
        L(turn.outputs["Vector"], sep.inputs[0])
        up = e.get("up", 0.0)
        fade = N("ShaderNodeMapRange")
        fade.interpolation_type = "SMOOTHSTEP"
        fade.inputs["From Min"].default_value = -0.02
        fade.inputs["From Max"].default_value = 0.2
        fade.inputs["To Min"].default_value = 1.0
        fade.inputs["To Max"].default_value = up
        L(sep.outputs["Z"], fade.inputs["Value"])
        base, strength = strength, fade.outputs["Result"]
        if cookie == "pool":
            down = N("ShaderNodeMath")
            down.operation = "MULTIPLY"
            down.use_clamp = True
            L(sep.outputs["Z"], down.inputs[0])
            down.inputs[1].default_value = -1
            p = N("ShaderNodeMath")
            p.operation = "POWER"
            L(down.outputs[0], p.inputs[0])
            p.inputs[1].default_value = 1.4
            pool = N("ShaderNodeMath")
            pool.operation = "MULTIPLY_ADD"
            L(p.outputs[0], pool.inputs[0])
            pool.inputs[1].default_value = 1 - 0.42
            pool.inputs[2].default_value = 0.42
            strength = times(strength, pool.outputs[0])
            # the trial's flat panel (LightMath.PanelShape): towards the cosine from straight down, none level or up
            shape = min(max(e.get("shape", 0.0), 0.0), 1.0)
            if shape > 0:
                keep = N("ShaderNodeMath")
                keep.operation = "MULTIPLY"
                L(strength, keep.inputs[0])
                keep.inputs[1].default_value = 1 - shape
                flat = N("ShaderNodeMath")
                flat.operation = "MULTIPLY_ADD"
                L(down.outputs[0], flat.inputs[0])
                flat.inputs[1].default_value = shape
                L(keep.outputs[0], flat.inputs[2])
                strength = flat.outputs[0]
        strength = times(base, strength)
    if strength is not None:
        L(strength, em.inputs["Strength"])


STRIP_GAIN = 1.0  # (set by calibrate: a narrowed lamp of the same watts is brighter straight down)
COOKIE_SIGN = 1.0
POINT_WATTS = 4 * math.pi * math.pi  # a Unity point light of intensity 1 lights a white wall at 1 m to 1: Cycles gives P / (4 π² d²)


def build_lights(variant, area_per_intensity):
    room = scene_data["room"]
    made = []
    for e in scene_data["lights"]:
        color = e["color"]
        pos = to_blender(e["position"])
        panel = e.get("panelSize") and max(e["panelSize"]) > 0.05
        physical = physical_lamps(variant)
        if panel:
            pc, ps = e["panelCenter"], e["panelSize"]
            under = Vector((pc[0], pc[2], pc[1] - ps[1] * 0.5 - 0.015))
        mine = e["room"] == scene_data["room"] if "room" in e else in_room(e["position"])
        own = CEILING.get(variant, 1.0) if mine else 1.0  # (the room's own ceiling, dimmed or off)
        if (variant == "f_design" or "louvre" in RECIPES.get(variant, ())) and e.get("roomLamp") and panel:
            # two louvred strips in the diffuser's place: the same light straight down in all, little of it sideways
            long_x = ps[0] >= ps[2]
            fitted = variant != "f_design"  # (f_design: the old single panel's strips, as they were rendered then)
            length = (max(ps[0], ps[2]) - 0.1) if fitted else 1.2
            apart = min(ps[0], ps[2]) * 0.25 if fitted else 0.75
            gain = 1.0 if fitted else STRIP_GAIN  # fitted: the same watts sent down, the floor under it brighter
            for side in (-1, 1):
                data = bpy.data.lights.new(e["name"], "AREA")
                data.shape = "RECTANGLE"
                data.size = length if long_x else 0.2
                data.size_y = 0.2 if long_x else length
                data.spread = math.radians(110)
                data.energy = e["intensity"] * area_per_intensity * 0.5 * gain * own
                data.color = color
                ob = bpy.data.objects.new(e["name"], data)
                ob.location = under + Vector((0, side * apart, 0) if long_x else (side * apart, 0, 0))
                bpy.context.collection.objects.link(ob)
                made.append(ob)
            continue
        if physical and e.get("roomLamp") and panel:
            data = bpy.data.lights.new(e["name"], "AREA")
            data.shape = "RECTANGLE"
            data.size = max(ps[0], 0.05)
            data.size_y = max(ps[2], 0.05)
            data.energy = e["intensity"] * area_per_intensity * own
            data.color = color
            ob = bpy.data.objects.new(e["name"], data)
            ob.location = under  # (an area lamp shines along its −Z: down as it lies)
            ob.visible_camera = True
            bpy.context.collection.objects.link(ob)
            made.append(ob)
            continue
        if e["type"] == "Spot":
            data = bpy.data.lights.new(e["name"], "SPOT")
            data.spot_size = math.radians(min(e["spotAngle"], 179.0))
            inner, outer = math.radians(e["innerSpotAngle"]) * 0.5, math.radians(e["spotAngle"]) * 0.5
            data.spot_blend = max(0.0, min(1.0, 1 - math.tan(min(inner, 1.5)) / max(math.tan(min(outer, 1.5)), 1e-3)))
        else:
            data = bpy.data.lights.new(e["name"], "POINT")
        data.shadow_soft_size = 0.0
        data.energy = e["intensity"] * POINT_WATTS
        data.color = color
        for owner, attr in ((data, "use_shadow"), (getattr(data, "cycles", None), "cast_shadow")):
            try:
                setattr(owner, attr, bool(e.get("shadows", True)))
            except Exception:
                pass
        lamp_nodes(data, e, physical)
        ob = bpy.data.objects.new(e["name"], data)
        ob.location = pos  # (where the game has it: a little under its fixture, which casts no shadow there)
        if e["type"] == "Spot":
            f = to_blender(e["forward"])
            ob.rotation_euler = f.to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(ob)
        made.append(ob)
    flags = RECIPES.get(variant, ())
    if "task" in flags:
        made += task_strips(TASK.get(variant, 1.0)) + cabinet_lights()
    if "street" in flags:
        made += street_lamps()
    return made


def area_lamp(name, at, size_x, size_y, watts, color):
    """A rectangle shining down, at a point in Unity's axes (its x size along Unity's x, its y size along Unity's z)."""
    data = bpy.data.lights.new(name, "AREA")
    data.shape = "RECTANGLE"
    data.size, data.size_y = size_x, size_y
    data.energy = watts
    data.color = color
    ob = bpy.data.objects.new(name, data)
    ob.location = to_blender(at)
    bpy.context.collection.objects.link(ob)
    return ob


def task_strips(share):
    """A strip under the front edge of every bench shelf that has worktop in front of it."""
    made = []
    tops = flat_rects(BENCH_TOP, 0.8, 1.0)
    for s in flat_rects(BENCH_SHELF, 1.15, 1.35):
        top = next((t for t in tops if t[0] <= s[1] and s[0] <= t[1] and t[2] <= s[3] and s[2] <= t[3]), None)
        if top is None:
            continue
        y = s[4] - 0.035  # (the shelf is 2 cm thick: just under it)
        if s[3] - s[2] > s[1] - s[0]:  # the shelf runs along z
            length = s[3] - s[2] - 0.1
            for edge, out in ((s[0], -1), (s[1], 1)):
                if (top[0] < s[0] - 0.15) if out < 0 else (top[1] > s[1] + 0.15):
                    made.append(area_lamp("Strip", (edge - out * 0.04, y, (s[2] + s[3]) * 0.5), 0.03, length, STRIP_WATTS * length * share, STRIP_COLOR))
        else:
            length = s[1] - s[0] - 0.1
            for edge, out in ((s[2], -1), (s[3], 1)):
                if (top[2] < s[2] - 0.15) if out < 0 else (top[3] > s[3] + 0.15):
                    made.append(area_lamp("Strip", ((s[0] + s[1]) * 0.5, y, edge - out * 0.04), length, 0.03, STRIP_WATTS * length * share, STRIP_COLOR))
    print(f"ROOMREF strips: {len(made)} under {len(tops)} worktops' shelves, {sum(o.data.energy for o in made):.0f} W")
    return made


def glass_fronts(prefixes, windows=False):
    """The thin glass sheets of the room by their meshes' names: (centre, half size, the thin axis), Unity's axes."""
    raw = np.memmap(os.path.join(SRC, "meshes.bin"), dtype=np.uint8, mode="r")
    names = [m["name"] for m in scene_data["materials"]]
    found = {}
    for e in scene_data["meshes"]:
        if not e["name"].startswith(prefixes) or e.get("shadowOnly"):
            continue
        co, idx = mesh_arrays(e, raw)
        at = 0
        for mi, n in zip(e["materials"], e["counts"]):
            t = idx[at:at + n // 3]
            at += n // 3
            if mi < 0 or not (names[mi] == "Window" if windows else names[mi].startswith("StairGlass")):
                continue
            pts = co[t].reshape(-1, 3)
            lo, hi = pts.min(axis=0), pts.max(axis=0)
            c, h = (lo + hi) * 0.5, (hi - lo) * 0.5
            thin = int(np.argmin(h))
            if thin != 1 and in_room(c) and h[1] > 0.2:
                found[tuple(np.round(c, 1))] = (c, h, thin)
    return list(found.values())


def faces_near(lo, hi):
    raw = np.memmap(os.path.join(SRC, "meshes.bin"), dtype=np.uint8, mode="r")
    count = 0
    for e in scene_data["meshes"]:
        if e.get("shadowOnly"):
            continue
        co, _ = mesh_arrays(e, raw)
        count += int(np.all((co >= lo) & (co <= hi), axis=1).sum())
    return count


def cabinet_lights():
    """A small lamp under the top of every glass-fronted cabinet (the fridge, the wall cabinets, the fume hood)."""
    made = []
    for c, h, thin in glass_fronts(("TrimGlassDoor", "EyeDoor", "EyeSash")):
        step = np.zeros(3)
        step[thin] = 0.22
        box = h.copy()
        box[thin] = 0.2
        inside = max((1, -1), key=lambda side: faces_near(c + step * side - box, c + step * side + box))  # (the side with the shelves)
        at = c + step * inside
        at[1] = c[1] + h[1] - 0.04
        wide = [0.2, 0.2]
        wide[0 if thin == 2 else 1] = max(0.1, h[2 if thin == 0 else 0] * 1.4)
        made.append(area_lamp("Cabinet", at, wide[0], wide[1], CABINET_WATTS, CABINET_COLOR))
    print(f"ROOMREF cabinets lit: {len(made)}")
    return made


def street_lamps():
    """A sodium lamp outside every window of the room, high and to one side: light and the blinds' shadow across the room."""
    made = []
    centre = (np.array(scene_data["boundsMin"]) + np.array(scene_data["boundsMax"])) * 0.5
    for c, h, thin in glass_fronts(("Eye",), windows=True):
        out = np.zeros(3)
        out[thin] = 1 if c[thin] > centre[thin] else -1
        side = np.zeros(3)
        side[2 if thin == 0 else 0] = 1
        at = c + out * 1.6 + side * -1.2 + np.array([0, 1.4, 0])
        aim = c - out * 3.0 + side * 1.0
        aim[1] = scene_data["floorY"]
        data = bpy.data.lights.new("Street", "SPOT")
        data.spot_size = math.radians(75)
        data.spot_blend = 0.3
        data.shadow_soft_size = 0.04
        data.energy = STREET_WATTS
        data.color = STREET_COLOR
        ob = bpy.data.objects.new("Street", data)
        ob.location = to_blender(at)
        ob.rotation_euler = (to_blender(aim) - to_blender(at)).to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(ob)
        made.append(ob)
    print(f"ROOMREF street lamps: {len(made)}")
    return made


def calibrate():
    """What an area lamp of 1 W gives straight under itself against a point lamp: measured, not taken from a formula."""
    clear()
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 64
    sc.cycles.use_denoising = False
    sc.render.resolution_x = sc.render.resolution_y = 16
    sc.view_settings.view_transform = "Raw"
    sc.world = bpy.data.worlds.new("w")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs["Color"].default_value = (0, 0, 0, 1)
    bpy.ops.mesh.primitive_plane_add(size=0.2)
    plane = bpy.context.object
    mat = bpy.data.materials.new("white")
    mat.use_nodes = True
    b = mat.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (1, 1, 1, 1)
    b.inputs["Roughness"].default_value = 1
    try:
        b.inputs["Specular IOR Level"].default_value = 0
    except Exception:
        pass
    plane.data.materials.append(mat)
    cam = bpy.data.cameras.new("c")
    cam.type = "ORTHO"
    cam.ortho_scale = 0.1
    co = bpy.data.objects.new("c", cam)
    co.location = (0, 0, 1)
    sc.collection.objects.link(co)
    sc.camera = co
    results = {}
    for kind in ("POINT", "AREA", "STRIP", "COOKIE"):
        data = bpy.data.lights.new(kind, "AREA" if kind in ("AREA", "STRIP") else "POINT")
        if kind in ("AREA", "STRIP"):
            data.shape = "SQUARE"
            data.size = 0.1
            data.energy = 1.0
            if kind == "STRIP":
                data.spread = math.radians(110)
        else:
            data.shadow_soft_size = 0
            data.energy = POINT_WATTS
            if kind == "COOKIE":
                lamp_nodes(data, {"range": 0, "cookie": "hard", "type": "Point", "up": 0.0}, True)
        ob = bpy.data.objects.new(kind, data)
        ob.location = (0, 0, 2)
        sc.collection.objects.link(ob)
        path = os.path.join(OUT, f"_cal_{kind}.exr")
        sc.render.image_settings.file_format = "OPEN_EXR"
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(path)
        px = np.array(img.pixels[:]).reshape(-1, 4)
        results[kind] = float(px[:, :3].mean())
        bpy.data.images.remove(img)
        bpy.data.objects.remove(ob)
        os.remove(path)
    print(f"ROOMREF calibrate: point {results['POINT']:.4f} (expect 0.25), area 1 W {results['AREA']:.5f}, cookie down {results['COOKIE']:.4f} (expect 0.25)")
    global COOKIE_SIGN, STRIP_GAIN
    STRIP_GAIN = results["AREA"] / max(results["STRIP"], 1e-9)
    if results["COOKIE"] < 0.05:
        COOKIE_SIGN = -1.0  # (a lamp's "Normal" points back at it here)
    return results["POINT"] / max(results["AREA"], 1e-9)  # the area lamp's watts per Unity intensity 1


def setup_render(sc, direct):
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = kind
            prefs.get_devices()
            used = [d for d in prefs.devices if d.type == kind]
            if used:
                for d in prefs.devices:
                    d.use = d.type == kind
                sc.cycles.device = "GPU"
                print("ROOMREF device:", kind, [d.name for d in used])
                break
        except Exception as ex:
            print("ROOMREF no", kind, ex)
    sc.cycles.samples = SAMPLES
    sc.cycles.use_adaptive_sampling = True
    sc.cycles.adaptive_threshold = 0.01
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 0 if direct else 12
    sc.cycles.diffuse_bounces = 0 if direct else 8
    sc.cycles.glossy_bounces = 0 if direct else 6
    sc.cycles.transmission_bounces = 8
    sc.cycles.transparent_max_bounces = 12
    sc.cycles.caustics_reflective = False
    sc.cycles.caustics_refractive = False
    sc.cycles.sample_clamp_indirect = 10.0
    sc.render.resolution_x = int(scene_data["width"] * SCALE)
    sc.render.resolution_y = int(scene_data["height"] * SCALE)
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = scene_data.get("postExposure", 0.0)
    sc.view_settings.gamma = 1.0
    sc.world = bpy.data.worlds.new("night")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs["Color"].default_value = (0, 0, 0, 1)


def render(variant, area_per_intensity):
    clear()
    IMAGES.clear()
    sc = bpy.context.scene
    setup_render(sc, variant == "a_direct")
    materials = [build_material(m, i, variant) for i, m in enumerate(scene_data["materials"])]
    panels = []
    if physical_lamps(variant):
        for e in scene_data["lights"]:
            if e.get("roomLamp") and e.get("panelSize") and max(e["panelSize"]) > 0.05:
                c, h = to_blender(e["panelCenter"]), to_blender(e["panelSize"]) * 0.5
                panels.append(((c.x - h.x, c.y - h.y, c.z - h.z), (c.x + h.x, c.y + h.y, c.z + h.z)))
    n = build_meshes(materials, panels, as_game=variant.startswith("a_"), dark=CEILING.get(variant, 1.0) < 0.01)
    lights = build_lights(variant, area_per_intensity)
    cam = bpy.data.cameras.new("eye")
    cam.sensor_fit = "VERTICAL"
    cam.angle_y = math.radians(scene_data["fov"])
    cam.clip_start = 0.05
    cam.clip_end = 200
    ob = bpy.data.objects.new("eye", cam)
    f, u = to_blender(scene_data["forward"]).normalized(), to_blender(scene_data["up"]).normalized()
    r = f.cross(u).normalized()
    u = r.cross(f).normalized()
    ob.matrix_world = Matrix(((r.x, u.x, -f.x, 0), (r.y, u.y, -f.y, 0), (r.z, u.z, -f.z, 0), (0, 0, 0, 1)))
    ob.location = to_blender(scene_data["eye"])
    sc.collection.objects.link(ob)
    sc.camera = ob
    sc.render.image_settings.file_format = "PNG"
    sc.render.filepath = os.path.join(OUT, f"cycles_{variant}.png")
    if variant in LOOKDEV:
        # the camera exposes for the room: a small quick picture's average brightness goes to middle grey
        full = (sc.render.resolution_x, sc.render.resolution_y, sc.cycles.samples)
        sc.render.resolution_x, sc.render.resolution_y, sc.cycles.samples = 192, 144, 48
        sc.view_settings.view_transform = "Raw"
        sc.render.image_settings.file_format = "OPEN_EXR"
        sc.render.filepath = os.path.join(OUT, "_meter.exr")
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(sc.render.filepath)
        px = np.array(img.pixels[:]).reshape(-1, 4)
        lum = px[:, 0] * 0.2126 + px[:, 1] * 0.7152 + px[:, 2] * 0.0722
        lum = np.sort(lum)[len(lum) // 20: -len(lum) // 20]  # (without the darkest and the brightest twentieth)
        key = float(np.exp(np.log(np.maximum(lum, 1e-4)).mean()))
        bpy.data.images.remove(img)
        os.remove(sc.render.filepath)
        sc.render.resolution_x, sc.render.resolution_y, sc.cycles.samples = full
        sc.view_settings.view_transform = "AgX"
        sc.view_settings.exposure = math.log2(0.18 / max(key, 1e-4))
        for look in ("AgX - Medium High Contrast", "Medium High Contrast"):
            try:
                sc.view_settings.look = look
                break
            except Exception:
                pass
        print(f"ROOMREF {variant}: the room's average {key:.3f} -> exposure {sc.view_settings.exposure:+.2f} stops (the game has {scene_data.get('postExposure', 0.0):+.2f}), look {sc.view_settings.look}")
    sc.render.image_settings.file_format = "PNG"
    sc.render.filepath = os.path.join(OUT, f"cycles_{variant}{'_' + TAG if TAG else ''}.png")
    print(f"ROOMREF {variant}: {n} meshes, {len(materials)} materials, {len(lights)} lights, {SAMPLES} samples, exposure {sc.view_settings.exposure:.2f}")
    bpy.ops.render.render(write_still=True)
    if os.environ.get("KEEP_BLEND"):
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"room_{variant}.blend"))
    print(f"ROOMREF {variant}: saved {sc.render.filepath}")


area = calibrate()
print(f"ROOMREF area lamp: {area:.3f} W per intensity 1")
for v in VARIANTS:
    render(v, area)
print("ROOMREF done")
