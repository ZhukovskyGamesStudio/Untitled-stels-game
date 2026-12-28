"""Pictures of a machine without a skeleton (<root>/<robot>.blend with its maps; draft.blend, its dense shapes) beside a guard:
blender.exe -b <root>/<robot>.blend --python-exit-code 1 --python Tools/Blender/rigid_shots.py -- <a robot of VIEWS> <out folder> [names of its views] [--wide 1400] [--samples 48]"""
import math
import os
import sys

import bpy
from mathutils import Matrix as M, Vector as V

ART = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/_Game/Art")


def standing(h, wide=1.0):
    """The usual views of a machine that stands on the floor, h metres high and about `wide` across."""
    m, d = h * .5, max(h, wide * 1.15)
    return {
        "beside": ((2.3, -4.6, 1.55), (.42, 0, .92), 46, True),
        "front": ((.95 * d, -1.85 * d, m + .55 * d), (0, 0, m), 45, False),
        "side": ((2.5 * d, .02, m + .15 * d), (0, 0, m), 55, False),
        "back": ((-1.1 * d, 1.75 * d, m + .60 * d), (0, 0, m), 45, False),
        "right": ((-1.25 * d, -1.70 * d, m + .20 * d), (0, 0, m), 45, False),
        "face": ((.30 * d, -1.05 * d, h * .95), (0, -.1, h * .72), 55, False),
        "top": ((.75 * d, -.90 * d, h + .80 * d), (0, 0, h * .65), 45, False),
    }


# (how high it hovers, {where from, what at, the lens, with the guard})
VIEWS = {
    "listener": (0, standing(1.70, .9)),
    "thumper": (0, standing(1.20, 1.4)),
    "driller": (0, standing(1.35, 1.5)),
    "exterminator": (0, standing(1.45, 1.0)),
    "banshee": (.3, standing(2.05, .9)),
    "salesman": (0, standing(1.95, .9)),
    "repairman": (0, standing(1.15, .8)),
    "worker": (0, {
       "beside": ((2.3, -4.1, 1.55), (.42, 0, .80), 50, True),
        "front": ((1.55, -2.6, 1.15), (0, .03, .70), 45, False),
        "side": ((3.5, .02, .80), (0, .02, .72), 58, False),
        "back": ((-1.75, 2.45, 1.55), (0, .03, .68), 45, False),
        "right": ((-1.75, -2.35, .95), (0, -.02, .70), 45, False),
        "reach": ((2.6, -2.1, 1.05), (0, -.22, .48), 45, False),
        "face": ((.50, -1.35, .62), (.0, -.45, .45), 50, False),
    }),
    "drone": (2.1, {
        "beside": ((1.9, -4.0, 1.45), (.50, 0, 1.30), 50, True),
        "front": ((.95, -1.75, 1.80), (0, 0, 2.08), 50, False),
        "side": ((2.4, .02, 2.12), (0, 0, 2.05), 58, False),
        "back": ((-1.05, 1.70, 2.45), (0, 0, 2.06), 50, False),
        "below": ((-.75, -1.25, 1.00), (0, 0, 2.02), 45, False),
        "above": ((-1.0, -1.35, 3.05), (0, 0, 2.08), 50, False),
        "face": ((.28, -.90, 1.86), (0, -.10, 2.02), 50, False),
        "net": ((-.62, -.55, 1.62), (-.02, -.02, 1.85), 50, False),
        "motor": ((.95, -.85, 2.38), (.40, -.40, 2.20), 60, False),
    }),
    "camera": (2.45, {
        "beside": ((2.3, -3.9, 1.50), (.45, 0, 1.50), 42, True),
        "front": ((.55, -1.05, 1.95), (0, -.03, 2.45), 55, False),
        "side": ((1.35, .05, 2.40), (0, .02, 2.47), 58, False),
        "back": ((-.80, .95, 2.25), (0, .02, 2.47), 58, False),
        "right": ((-.85, -.80, 2.20), (0, -.02, 2.46), 58, False),
        "top": ((.62, -.42, 2.78), (.04, -.05, 2.44), 75, False),
    }),
    "spider": (0, {
        "beside": ((1.9, -3.7, 1.45), (.45, 0, .72), 50, True),
        "front": ((.62, -1.35, .62), (0, -.02, .22), 50, False),
        "side": ((1.75, .02, .42), (0, .05, .24), 58, False),
        "back": ((-.95, 1.35, .85), (0, .06, .22), 50, False),
        "face": ((-.34, -.86, .20), (0, -.17, .245), 62, False),
        "top": ((.62, -.62, 1.10), (0, .04, .30), 52, False),
    }),
    "laser": (0, {
        "beside": ((1.0, -4.2, 1.45), (0, 0, 1.22), 45, False),
        "lamp": ((-.05, -.85, 1.25), (-.70, 0, 1.52), 62, False),
        "foot": ((-.10, -1.05, .65), (-.72, 0, .24), 55, False),
    }),
    "washer": (0, {
        "beside": ((2.1, -4.0, 1.45), (.50, 0, .82), 50, True),
        "front": ((1.05, -1.85, 1.15), (0, 0, .47), 50, False),
        "side": ((2.5, .02, .75), (0, 0, .48), 58, False),
        "back": ((-1.2, 1.80, 1.25), (0, .02, .47), 50, False),
        "right": ((-1.35, -1.65, .85), (0, 0, .46), 50, False),
        "face": ((.30, -1.35, .62), (0, -.10, .42), 55, False),
        "top": ((.65, -.85, 1.45), (0, .02, .72), 55, False),
    }),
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
    hover, views = VIEWS[args[0]]
    out = os.path.abspath(args[1])
    val = lambda k, d: int(args[args.index(k) + 1]) if k in args else d
    names = [a for a in args[2:] if a in views] or list(views)
    for o in bpy.data.objects:
        if o.parent is None:
            o.location.z += hover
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
    up = hover * .6
    light("key", (2.6, -3.2, 3.6 + up), (0, 0, .5 + up), 1.6, 260, (1, .95, .87))
    light("fill", (-3.4, -2.2, 1.8 + up * .5), (0, 0, .5 + up), 2.4, 85, (.75, .85, 1))
    light("rim", (-1.4, 3.4, 2.8 + up), (0, 0, .7 + up), 1.4, 210, (.85, .92, 1))
    folk = guard(1.12, .10, -.15) if any(views[n][3] for n in names) else []
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    s.collection.objects.link(cam)
    s.camera = cam
    for n in names:
        at, to, lens, both = views[n]
        for o in folk:
            o.hide_render = not both or "off" in o
        cam.location, cam.rotation_euler, cam.data.lens = at, (V(to) - V(at)).to_track_quat("-Z", "Y").to_euler(), lens
        s.render.filepath = os.path.join(out, n + ".png")
        bpy.ops.render.render(write_still=True)


main()
