"""Pictures of the truck (worker.blend; draft.blend — its dense shapes) beside a guard: blender.exe -b <root>/worker.blend --python-exit-code 1 --python Tools/Blender/workers/shots.py -- <out folder> [names of VIEWS] [--wide 1400] [--samples 48]"""
import math
import os
import sys

import bpy
from mathutils import Matrix as M, Vector as V

ART = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../Assets/_Game/Art")
# where from, what at, the lens, with the guard
VIEWS = {
    "beside": ((2.3, -4.1, 1.55), (.42, 0, .80), 50, True),
    "front": ((1.55, -2.6, 1.15), (0, .03, .70), 45, False),
    "side": ((3.5, .02, .80), (0, .02, .72), 58, False),
    "back": ((-1.75, 2.45, 1.55), (0, .03, .68), 45, False),
    "right": ((-1.75, -2.35, .95), (0, -.02, .70), 45, False),
    "reach": ((2.6, -2.1, 1.05), (0, -.22, .48), 45, False),
    "face": ((.50, -1.35, .62), (.0, -.45, .45), 50, False),
}


def picture(name, colour):
    img = bpy.data.images.load(os.path.join(ART, "Textures", "Guard", name + ".png"), check_existing=True)
    img.colorspace_settings.name = "sRGB" if colour else "Non-Color"
    if not colour:
        img.alpha_mode = "CHANNEL_PACKED"
    return img


def guard(x, y, turn):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ART, "Models", "Robots", "Guard", "guard.fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    out = []
    for o in new:
        if o.name.startswith("Eye"):                                # (they hang on bones only in the game)
            o.matrix_world = M.Translation((x, y, 0)) @ M.Rotation(turn, 4, "Z") @ o.matrix_world
        if o.type == "ARMATURE":
            o.location, o.rotation_euler[2] = (x, y, 0), o.rotation_euler[2] + turn
            o.animation_data_clear()
            o.data.pose_position = "REST"
        if o.type != "MESH":
            continue
        out.append(o)
        if o.name.startswith("Kit") and not o.name.startswith("KitA"):
            o.hide_render = True
            o["off"] = True
        m = bpy.data.materials.new(o.name)
        m.use_nodes = True
        t = m.node_tree
        b = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
        if o.name.startswith("Eye"):
            b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (.10, .62, .80, 1), 2.2
        else:
            tex = {}
            for k in ("base", "normal", "mask"):
                tex[k] = t.nodes.new("ShaderNodeTexImage")
                tex[k].image = picture(f"guard_{o.name.split('.')[0].lower()}_{k}", k == "base")
            sep, inv, nm = t.nodes.new("ShaderNodeSeparateColor"), t.nodes.new("ShaderNodeInvert"), t.nodes.new("ShaderNodeNormalMap")
            link = t.links.new
            link(tex["base"].outputs[0], b.inputs["Base Color"])
            link(tex["mask"].outputs[0], sep.inputs[0])
            link(sep.outputs[0], b.inputs["Metallic"])
            link(tex["mask"].outputs[1], inv.inputs[1])
            link(inv.outputs[0], b.inputs["Roughness"])
            link(tex["normal"].outputs[0], nm.inputs[1])
            link(nm.outputs[0], b.inputs["Normal"])
        o.data.materials.clear()
        o.data.materials.append(m)
    return out


def light(name, at, to, size, power, colour):
    d = bpy.data.lights.new(name, "AREA")
    d.size, d.energy, d.color = size, power, colour
    o = bpy.data.objects.new(name, d)
    o.location, o.rotation_euler = at, (V(to) - V(at)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out = os.path.abspath(args[0])
    val = lambda k, d: int(args[args.index(k) + 1]) if k in args else d
    names = [a for a in args[1:] if a in VIEWS] or list(VIEWS)
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "OPTIX"
    s.cycles.device, s.cycles.samples, s.cycles.use_denoising = "GPU", val("--samples", 48), True
    s.render.resolution_x = val("--wide", 1400)
    s.render.resolution_y = int(s.render.resolution_x * .80)
    s.view_settings.view_transform = "AgX"
    s.render.use_persistent_data = True
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.20, .22, .26, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = .8
    s.world = w
    bpy.ops.mesh.primitive_plane_add(size=60)
    f = bpy.data.materials.new("floor")
    f.use_nodes = True
    b = next(n for n in f.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value, b.inputs["Roughness"].default_value = (.10, .10, .105, 1), .7
    bpy.context.object.data.materials.append(f)
    light("key", (2.6, -3.2, 3.6), (0, 0, .5), 1.6, 260, (1, .95, .87))
    light("fill", (-3.4, -2.2, 1.8), (0, 0, .5), 2.4, 85, (.75, .85, 1))
    light("rim", (-1.4, 3.4, 2.8), (0, 0, .7), 1.4, 210, (.85, .92, 1))
    folk = guard(1.12, .10, -.15) if any(VIEWS[n][3] for n in names) else []
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    s.collection.objects.link(cam)
    s.camera = cam
    for n in names:
        at, to, lens, both = VIEWS[n]
        for o in folk:
            o.hide_render = not both or "off" in o
        cam.location, cam.rotation_euler, cam.data.lens = at, (V(to) - V(at)).to_track_quat("-Z", "Y").to_euler(), lens
        s.render.filepath = os.path.join(out, n + ".png")
        bpy.ops.render.render(write_still=True)


main()
