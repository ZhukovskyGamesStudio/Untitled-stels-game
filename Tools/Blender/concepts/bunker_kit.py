"""Shared kit for the bunker concept renders (Docs/BunkerCamp.md): materials, a model accumulator that glues shapes by
material, lamps that bring their own light, and the render setup. Concept quality: forms, silhouettes and light, not
game-ready meshes."""
import math
import os
import sys
from collections import defaultdict

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import shapes as s  # noqa: E402

# --------------------------------------------------------------------------- materials

MATS = {}


def _principled(m):
    return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def _set(bsdf, names, value):
    for n in names:
        if n in bsdf.inputs:
            bsdf.inputs[n].default_value = value
            return


def material(name, color, rough=0.5, metal=0.0, emit=None, strength=0.0, alpha=1.0, grime=0.18, scale=22.0,
             transmission=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = _principled(m)
    col = (*color, 1.0)
    _set(b, ["Base Color"], col)
    _set(b, ["Roughness"], rough)
    _set(b, ["Metallic"], metal)
    if transmission:
        _set(b, ["Transmission Weight", "Transmission"], transmission)
    if emit is not None:
        _set(b, ["Emission Color", "Emission"], (*emit, 1.0))
        _set(b, ["Emission Strength"], strength)
    if alpha < 1.0:
        _set(b, ["Alpha"], alpha)
        try:
            m.surface_render_method = "BLENDED"
        except Exception:
            pass
    if grime > 0 and emit is None:
        # dirt in the hollows: a noise mixes the colour toward a darker, rougher grime
        tc = nt.nodes.new("ShaderNodeTexCoord")
        nz = nt.nodes.new("ShaderNodeTexNoise")
        nz.inputs["Scale"].default_value = scale
        nz.inputs["Detail"].default_value = 8.0
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].position = 0.45
        ramp.color_ramp.elements[1].position = 0.75
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.inputs["A"].default_value = (color[0] * (1 - grime), color[1] * (1 - grime), color[2] * (1 - grime) * 0.9, 1)
        mix.inputs["B"].default_value = col
        nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
        nt.links.new(nz.outputs["Fac"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], mix.inputs["Factor"])
        nt.links.new(mix.outputs["Result"], b.inputs["Base Color"])
    MATS[name] = m
    return m


def _bricks():
    """Breeze-block walls: a brick texture with grey mortar."""
    m = bpy.data.materials.new("blocks")
    m.use_nodes = True
    nt = m.node_tree
    b = _principled(m)
    _set(b, ["Roughness"], 0.92)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.inputs["Color1"].default_value = (0.42, 0.41, 0.38, 1)
    br.inputs["Color2"].default_value = (0.36, 0.35, 0.33, 1)
    br.inputs["Mortar"].default_value = (0.25, 0.25, 0.24, 1)
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Mortar Size"].default_value = 0.012
    br.inputs["Brick Width"].default_value = 0.4
    br.inputs["Row Height"].default_value = 0.2
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
    nt.links.new(mp.outputs["Vector"], br.inputs["Vector"])
    # the texture runs on x/z for walls along x and y/z for walls along y: blend both by swapping axes
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    add = nt.nodes.new("ShaderNodeMath")
    add.operation = "ADD"
    nt.links.new(tc.outputs["Object"], sep.inputs[0])
    nt.links.new(sep.outputs[0], add.inputs[0])
    nt.links.new(sep.outputs[1], add.inputs[1])
    nt.links.new(add.outputs[0], comb.inputs[0])
    nt.links.new(sep.outputs[2], comb.inputs[1])
    nt.links.new(comb.outputs[0], br.inputs["Vector"])
    nt.links.new(br.outputs["Color"], b.inputs["Base Color"])
    MATS["blocks"] = m


def stripes(name, a, b, width=0.12, rough=0.55):
    """Hazard stripes painted diagonally across object space."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bs = _principled(m)
    _set(bs, ["Roughness"], rough)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    add = nt.nodes.new("ShaderNodeMath")
    add.operation = "ADD"
    add2 = nt.nodes.new("ShaderNodeMath")
    add2.operation = "ADD"
    div = nt.nodes.new("ShaderNodeMath")
    div.operation = "DIVIDE"
    div.inputs[1].default_value = width * 2
    fr = nt.nodes.new("ShaderNodeMath")
    fr.operation = "FRACT"
    gt = nt.nodes.new("ShaderNodeMath")
    gt.operation = "GREATER_THAN"
    gt.inputs[1].default_value = 0.5
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.inputs["A"].default_value = (*a, 1)
    mix.inputs["B"].default_value = (*b, 1)
    nt.links.new(tc.outputs["Object"], sep.inputs[0])
    nt.links.new(sep.outputs[0], add.inputs[0])
    nt.links.new(sep.outputs[2], add.inputs[1])
    nt.links.new(add.outputs[0], add2.inputs[0])
    nt.links.new(sep.outputs[1], add2.inputs[1])
    nt.links.new(add2.outputs[0], div.inputs[0])
    nt.links.new(div.outputs[0], fr.inputs[0])
    nt.links.new(fr.outputs[0], gt.inputs[0])
    nt.links.new(gt.outputs[0], mix.inputs["Factor"])
    nt.links.new(mix.outputs["Result"], bs.inputs["Base Color"])
    MATS[name] = m
    return m


def make_materials():
    MATS.clear()
    material("enamel", (0.78, 0.76, 0.68), 0.55, grime=0.2)          # the shelter's off-white enamel
    material("teal", (0.12, 0.42, 0.38), 0.5)                         # personnel band
    material("orange", (0.80, 0.38, 0.10), 0.5)                       # commissary band
    material("olive", (0.36, 0.38, 0.20), 0.6)                        # dormitory band
    material("black", (0.05, 0.05, 0.05), 0.5, grime=0.2)             # dispatcher band, rubber
    stripes("hazard", (0.85, 0.62, 0.05), (0.04, 0.04, 0.04))         # reactor and courier
    material("steel", (0.32, 0.33, 0.34), 0.42, 0.85, grime=0.3)
    material("darksteel", (0.12, 0.12, 0.13), 0.5, 0.7, grime=0.3)
    material("chrome", (0.75, 0.75, 0.76), 0.2, 1.0, grime=0.1)
    material("rubber", (0.03, 0.03, 0.03), 0.85, grime=0.1)
    material("brass", (0.62, 0.45, 0.18), 0.35, 1.0, grime=0.3)
    material("rust", (0.30, 0.14, 0.06), 0.8, 0.3)
    material("glass", (0.02, 0.03, 0.03), 0.06, grime=0.0)            # lenses, dark screens
    material("leadglass", (0.45, 0.32, 0.08), 0.05, alpha=0.45, grime=0.0)
    material("window", (0.7, 0.75, 0.75), 0.15, alpha=0.18, grime=0.0)
    material("frosted", (0.5, 0.5, 0.48), 0.6, grime=0.0)
    material("frost_lit", (0.9, 0.7, 0.45), 0.6, emit=(1.0, 0.62, 0.28), strength=4.0)
    material("green", (0.1, 1.0, 0.3), 0.3, emit=(0.15, 1.0, 0.35), strength=18.0)
    material("green_dim", (0.05, 0.2, 0.08), 0.3, emit=(0.1, 0.9, 0.3), strength=2.5)
    material("crt", (0.05, 0.2, 0.1), 0.15, emit=(0.25, 1.0, 0.45), strength=3.0)
    material("white_lamp", (1, 1, 1), 0.3, emit=(1.0, 0.97, 0.9), strength=25.0)
    material("tube_lamp", (1, 1, 1), 0.3, emit=(0.85, 0.95, 1.0), strength=12.0)
    material("amber", (1, 0.5, 0.1), 0.3, emit=(1.0, 0.45, 0.08), strength=14.0)
    material("heater", (1, 0.3, 0.05), 0.3, emit=(1.0, 0.32, 0.05), strength=10.0)
    material("core", (1, 0.92, 0.8), 0.2, emit=(1.0, 0.9, 0.72), strength=12.0)
    material("grow", (1, 0.8, 0.55), 0.3, emit=(1.0, 0.78, 0.5), strength=10.0)
    material("spark", (0.8, 0.9, 1), 0.3, emit=(0.8, 0.9, 1.0), strength=60.0)
    material("paper", (0.86, 0.84, 0.76), 0.8, grime=0.15)
    material("paper_lit", (0.95, 0.95, 0.9), 0.8, emit=(1.0, 0.98, 0.92), strength=2.0)
    material("ink", (0.08, 0.12, 0.35), 0.7, grime=0.0)
    material("sheet", (0.55, 0.53, 0.48), 0.95, grime=0.3, scale=8.0)  # dust sheets
    material("concrete", (0.38, 0.37, 0.35), 0.9, grime=0.22, scale=5.0)
    material("concrete_dark", (0.20, 0.20, 0.19), 0.9, grime=0.2, scale=5.0)
    material("floorpaint", (0.75, 0.6, 0.1), 0.8, grime=0.3, scale=6.0)
    material("wood", (0.36, 0.24, 0.13), 0.75, grime=0.4)
    material("cardboard", (0.55, 0.40, 0.24), 0.9, grime=0.3)
    material("tins", (0.55, 0.55, 0.52), 0.35, 0.8)
    material("label", (0.85, 0.85, 0.82), 0.6, grime=0.1)
    material("loot_grey", (0.5, 0.5, 0.5), 0.5)
    material("loot_green", (0.2, 0.6, 0.2), 0.5)
    material("loot_blue", (0.15, 0.3, 0.75), 0.5)
    material("loot_purple", (0.5, 0.2, 0.65), 0.5)
    material("loot_yellow", (0.85, 0.7, 0.1), 0.5)
    material("figure", (0.30, 0.30, 0.32), 0.8, grime=0.0)
    material("textlabel", (0.9, 0.88, 0.8), 0.6, emit=(0.9, 0.88, 0.8), strength=0.6, grime=0.0)
    material("flag", (0.15, 0.35, 0.3), 0.8)
    material("van", (0.32, 0.36, 0.30), 0.55, 0.3)
    material("plant", (0.15, 0.45, 0.12), 0.7)
    # the team's own: scrap and analogue parts
    material("plywood", (0.62, 0.48, 0.30), 0.7, grime=0.25, scale=10.0)
    material("rustsheet", (0.36, 0.22, 0.13), 0.75, 0.5, grime=0.45, scale=14.0)
    material("galv", (0.5, 0.52, 0.52), 0.45, 0.9, grime=0.3, scale=14.0)
    material("tape", (0.55, 0.56, 0.56), 0.6, grime=0.1)
    material("amber_screen", (0.2, 0.1, 0.0), 0.2, emit=(1.0, 0.42, 0.05), strength=1.6)
    material("amber_lamp", (1, 0.6, 0.1), 0.3, emit=(1.0, 0.55, 0.1), strength=16.0)
    material("bulb", (1, 0.85, 0.6), 0.3, emit=(1.0, 0.78, 0.5), strength=30.0)
    material("composite", (0.82, 0.82, 0.80), 0.35, grime=0.08)        # pre-war casings
    material("graphite", (0.10, 0.11, 0.12), 0.35, 0.2, grime=0.05)
    material("fabric", (0.22, 0.24, 0.27), 0.9, grime=0.25)
    material("blanket", (0.42, 0.18, 0.12), 0.95, grime=0.25)
    material("mattress", (0.62, 0.6, 0.52), 0.9, grime=0.35)
    material("jerry", (0.30, 0.34, 0.20), 0.6, 0.2)
    material("copper", (0.72, 0.42, 0.25), 0.3, 1.0, grime=0.25)
    material("poster", (0.75, 0.55, 0.35), 0.8, grime=0.2)
    material("tablet", (0.1, 0.2, 0.25), 0.2, emit=(1.0, 0.88, 0.7), strength=1.5)
    _bricks()


# --------------------------------------------------------------------------- model accumulator

LAMP_COLORS = {
    "green": (0.2, 1.0, 0.4), "white_lamp": (1.0, 0.95, 0.88), "tube_lamp": (0.85, 0.93, 1.0),
    "amber": (1.0, 0.5, 0.12), "heater": (1.0, 0.4, 0.1), "core": (1.0, 0.88, 0.7), "grow": (1.0, 0.75, 0.45),
    "spark": (0.8, 0.9, 1.0), "amber_screen": (1.0, 0.55, 0.15), "amber_lamp": (1.0, 0.55, 0.12), "bulb": (1.0, 0.75, 0.45), "tablet": (1.0, 0.85, 0.65), "green_dim": (0.2, 1.0, 0.4), "frost_lit": (1.0, 0.65, 0.3), "crt": (0.3, 1.0, 0.5),
}


class Model:
    """Shapes grouped by material, plus light sources; build() places them all with one transform."""

    def __init__(self):
        self.parts = defaultdict(list)
        self.lights = []          # (loc, colour key, energy, radius, kind, spot_dir)
        self.texts = []           # (body, loc, euler, size, material)

    def add(self, mat, bm):
        self.parts[mat].append(bm)
        return bm

    def light(self, loc, color="green", energy=8.0, radius=0.05, kind="POINT", direction=None, spot=1.2):
        self.lights.append((Vector(loc), color, energy, radius, kind, direction, spot))

    def build(self, loc=(0, 0, 0), yaw=0.0, name="m", scale=1.0):
        mat = Matrix.Translation(Vector(loc)) @ Euler((0, 0, yaw)).to_matrix().to_4x4() @ Matrix.Scale(scale, 4)
        objs = []
        for mname, bms in self.parts.items():
            if not bms:
                continue
            o = s.part(f"{name}_{mname}", bms)
            o.data.materials.append(MATS[mname])
            o.matrix_world = mat
            objs.append(o)
        for (body, p, eul, size, tmat) in self.texts:
            o = text(body, mat @ Vector(p), size=size, rot=eul, mat=tmat)
            o.rotation_euler = (mat.to_3x3() @ Euler(eul).to_matrix()).to_euler()
            objs.append(o)
        for (p, col, energy, radius, kind, direction, spot) in self.lights:
            ld = bpy.data.lights.new(f"{name}_l", kind)
            ld.color = LAMP_COLORS.get(col, (1, 1, 1))
            ld.energy = energy
            try:
                ld.shadow_soft_size = radius
            except Exception:
                pass
            if kind == "SPOT":
                ld.spot_size = spot
                ld.spot_blend = 0.6
            if energy < 12.0 and kind == "POINT":
                ld.use_shadow = False  # small status lamps: glow only
            lo = bpy.data.objects.new(f"{name}_l", ld)
            bpy.context.scene.collection.objects.link(lo)
            lo.location = mat @ p
            if direction is not None:
                d = (mat.to_3x3() @ Vector(direction)).normalized()
                lo.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
        return objs


# --------------------------------------------------------------------------- primitives into a model

def box(m, mat, size, loc, r=0.012, rot=(0, 0, 0), seg=2, taper=(1, 1)):
    return m.add(mat, s.rbox(size, loc, r=r, seg=seg, rot=rot, taper=taper))


def cyl(m, mat, radius, depth, loc, axis="Z", seg=24, r=0.006, radius2=None, rot=(0, 0, 0)):
    return m.add(mat, s.rcyl(radius, depth, loc, axis=axis, seg=seg, r=r, radius2=radius2, rot=rot))


def ball(m, mat, radius, loc, seg=16, scale=(1, 1, 1)):
    return m.add(mat, s.ball(radius, loc, seg=seg, scale=scale))


def rod(m, mat, a, b, r, seg=10):
    a, b = Vector(a), Vector(b)
    d = b - a
    if d.length < 1e-5:
        return None
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=d.length)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=q.to_matrix(), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(a + b) / 2, verts=bm.verts)
    return m.add(mat, bm)


def tube(m, mat, points, r, smooth=True):
    return m.add(mat, s.tube([Vector(p) for p in points], r, smooth=smooth))


def lathe(m, mat, profile, loc=(0, 0, 0), axis="Z", seg=24):
    return m.add(mat, s.lathe(profile, seg=seg, axis=axis, loc=loc))


def loft(m, mat, rings, loc=(0, 0, 0), axis="Z", seg=24, round_caps=0.0):
    return m.add(mat, s.loft(rings, seg=seg, axis=axis, loc=loc, round_caps=round_caps))


def ring(m, mat, radius, thick, loc, axis="Z", seg=32, minor=8):
    """A torus (s.lathe cannot close a ring)."""
    bm = bmesh.new()
    verts = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        row = []
        for j in range(minor):
            b = 2 * math.pi * j / minor
            rr = radius + thick * math.cos(b)
            row.append(bm.verts.new((rr * math.cos(a), rr * math.sin(a), thick * math.sin(b))))
        verts.append(row)
    for i in range(seg):
        for j in range(minor):
            bm.faces.new((verts[i][j], verts[(i + 1) % seg][j], verts[(i + 1) % seg][(j + 1) % minor],
                          verts[i][(j + 1) % minor]))
    s.place(bm, rot=s._axis_rot(axis))
    s.place(bm, loc)
    return m.add(mat, bm)


def lamp(m, loc, color="green", r=0.035, energy=3.0, cage=False, axis="Y"):
    """A status lamp: a lens in a bezel and its own light."""
    lx, ly, lz = loc
    off = {"Y": (0, 0.012, 0), "-Y": (0, -0.012, 0), "Z": (0, 0, -0.012), "X": (0.012, 0, 0)}[axis]
    cyl(m, "darksteel", r * 1.35, 0.03, (lx + off[0], ly + off[1], lz + off[2]), axis=axis if axis != "-Y" else "Y", seg=16)
    ball(m, color, r, loc, seg=12)
    if cage:
        for k in range(4):
            a = k * math.pi / 2
            rod(m, "darksteel", (lx + r * 1.3 * math.cos(a), ly, lz + r * 1.3 * math.sin(a)),
                (lx + r * 1.3 * math.cos(a), ly - r * 1.6, lz + r * 1.3 * math.sin(a)), 0.004, seg=6)
    m.light((lx, ly - 0.08, lz), color, energy, r)


def bolts_row(m, mat, a, b, n, r=0.012, axis="-Y"):
    a, b = Vector(a), Vector(b)
    for i in range(n):
        p = a.lerp(b, (i + 0.5) / n)
        cyl(m, mat, r, 0.012, tuple(p), axis=axis.strip("-"), seg=8, r=0.002)


def sheet(m, size, loc, sag=0.06, seed=1):
    """A dust sheet thrown over something: a soft lumpy blanket."""
    w, d, h = size
    bm = s.rbox((w, d, h), loc, r=min(w, d, h) * 0.35, seg=3)
    import random
    rnd = random.Random(seed)
    for v in bm.verts:
        v.co.z -= sag * rnd.random() * (1 if v.co.z > loc[2] else 0.3)
        v.co.x += (rnd.random() - 0.5) * 0.03
        v.co.y += (rnd.random() - 0.5) * 0.03
    # a skirt that flares onto the floor
    for v in bm.verts:
        if v.co.z < loc[2] - h * 0.3:
            k = 1.08
            v.co.x = loc[0] + (v.co.x - loc[0]) * k
            v.co.y = loc[1] + (v.co.y - loc[1]) * k
    return m.add("sheet", bm)


def figure(m, x=0.0, y=0.0):
    """A plain grey 1.75 m human silhouette for scale."""
    loft(m, "figure", [(0.0, 0.07, 0.1, 2.5), (0.08, 0.07, 0.1, 2.5)], loc=(x - 0.12, y, 0), seg=12)
    loft(m, "figure", [(0.0, 0.07, 0.1, 2.5), (0.08, 0.07, 0.1, 2.5)], loc=(x + 0.12, y, 0), seg=12)
    loft(m, "figure", [(0.05, 0.065, 0.07), (0.45, 0.06, 0.065), (0.9, 0.08, 0.08)], loc=(x - 0.11, y, 0), seg=12)
    loft(m, "figure", [(0.05, 0.065, 0.07), (0.45, 0.06, 0.065), (0.9, 0.08, 0.08)], loc=(x + 0.11, y, 0), seg=12)
    loft(m, "figure", [(0.88, 0.17, 0.11, 2.2), (1.05, 0.15, 0.1, 2.2), (1.3, 0.19, 0.11, 2.2), (1.45, 0.2, 0.11, 2.2),
                       (1.5, 0.08, 0.06)], loc=(x, y, 0), seg=16)
    for sx in (-1, 1):
        loft(m, "figure", [(1.44, 0.045, 0.045), (1.1, 0.04, 0.04), (0.8, 0.035, 0.035)], loc=(x + sx * 0.23, y, 0), seg=10)
    ball(m, "figure", 0.105, (x, y, 1.64), seg=16, scale=(0.85, 1, 1.12))


# --------------------------------------------------------------------------- scene

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    make_materials()


def world(color=(0.012, 0.013, 0.016), strength=1.0):
    w = bpy.data.worlds.new("w")
    bpy.context.scene.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (*color, 1)
    bg.inputs[1].default_value = strength


def text(body, loc, size=0.22, rot=(math.radians(90), 0, 0), mat="textlabel", align="CENTER"):
    cu = bpy.data.curves.new("t", "FONT")
    cu.body = body
    cu.size = size
    cu.align_x = align
    cu.extrude = 0.004
    o = bpy.data.objects.new("t", cu)
    o.location = loc
    o.rotation_euler = rot
    o.data.materials.append(MATS[mat])
    bpy.context.scene.collection.objects.link(o)
    return o


def add_light(kind, loc, energy, color=(1, 1, 1), size=1.0, target=None, spot=1.0):
    ld = bpy.data.lights.new("L", kind)
    ld.energy = energy
    ld.color = color
    if kind == "AREA":
        ld.size = size
    else:
        try:
            ld.shadow_soft_size = size
        except Exception:
            pass
    if kind == "SPOT":
        ld.spot_size = spot
        ld.spot_blend = 0.5
    o = bpy.data.objects.new("L", ld)
    o.location = loc
    bpy.context.scene.collection.objects.link(o)
    if target is not None:
        d = Vector(target) - Vector(loc)
        o.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    return o


def camera(loc, target, lens=50.0):
    cd = bpy.data.cameras.new("cam")
    cd.lens = lens
    cd.clip_end = 400
    o = bpy.data.objects.new("cam", cd)
    o.location = loc
    d = Vector(target) - Vector(loc)
    o.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)
    bpy.context.scene.camera = o
    return o


def render(path, w=1920, h=960, samples=48, exposure=0.0):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x = w
    sc.render.resolution_y = h
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.exposure = exposure
    try:
        sc.view_settings.look = "AgX - Medium High Contrast"
    except Exception:
        pass
    ee = sc.eevee
    for k, v in (("taa_render_samples", samples), ("use_raytracing", True), ("use_shadows", True),
                 ("shadow_ray_count", 2), ("shadow_step_count", 8), ("shadow_pool_size", "1024"), ("use_gtao", True), ("fast_gi_method", "GLOBAL_ILLUMINATION")):
        try:
            setattr(ee, k, v)
        except Exception:
            pass
    sc.render.filepath = path
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.render.render(write_still=True)
    print("RENDERED", path)
