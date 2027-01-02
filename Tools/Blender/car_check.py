"""Look at a car model for faults instead of guessing from a picture: renders in rough game colours or one colour per
part, sections from inside, close-ups, and intersections found by geometry and painted red.

Run:  blender.exe -b --factory-startup --python Tools/Blender/car_check.py -- <out_dir> <model.fbx> [options]
  --extra a.fbx,b.fbx    more models in the same frame (the upgrades' FBX: car_upgrades.py, van_upgrades.py)
  --occupants file.obj   bodies to test against the car (Stealth/Car Occupants writes them: the seated people and Linus,
                         Blender's frame, one object each)
  --open                 the doors as the game opens them (VanBuilder's angles, CarOpening's slide)
  --colors game|parts    rough game colours (default) or a distinct colour per part (overlaps and contacts read)
  --views a,b,c          only these views (names below; default all)
  --hits                 intersections: every part's vertices inside another part (deeper than --tol, default 0.01 m) and
                         the occupants' inside the car; a report <out>/hits.txt, the parts' faces at the hits painted red
                         (the rest grey), a close-up of every hit cluster
  --ignore A:B,C:D       part-name prefixes whose pairs are meant to overlap (a post set into a sheet); '*' any
  --close x,y,z[,r]      one more close-up aimed at this point (Blender frame), r metres away (default 0.6)
  --from x,y,z/x,y,z     from which sides --close looks (default 1,-1,0.8/-1,1,0.8)
Views: front34 rear34 left right front rear top (roof off: the camera under the headliner) plan_low (the floor, from
1.3 m) section_left section_right (cut along the middle, looking at a side) cab (from the saloon) dash saloon (from the
rear doors) bonnet bay.
"""
import colorsys
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

args = sys.argv[sys.argv.index("--") + 1:]
OUT, MODEL = args[0], args[1]


def opt(name, default=None):
    if name in args:
        i = args.index(name)
        return args[i + 1] if i + 1 < len(args) and not args[i + 1].startswith("--") else True
    return default


os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)


def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before and o.type == "MESH"]


car_objs = import_fbx(MODEL)
INSIDES = {}                    # the parts of the van's baked sets (minibus/inside.py) -> their sheet
for extra in (opt("--extra") or "").split(","):
    if extra:
        more = import_fbx(extra)
        car_objs += more
        which = os.path.splitext(os.path.basename(extra))[0]
        if which in ("van_cab", "van_saloon"):
            INSIDES.update({o.name: which[4:] for o in more})
occupants = []
if opt("--occupants"):
    before = set(bpy.data.objects)
    bpy.ops.wm.obj_import(filepath=opt("--occupants"), forward_axis="Y", up_axis="Z", use_split_objects=True)
    occupants = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    for o in occupants:
        o.name = "Occ_" + o.name

# --------------------------------------------------------------------------- opening the doors

DOORS = {"DoorFront0": 70, "DoorFront1": 70, "DoorRearL": 100, "DoorRearR": 100, "DoorBonnet": 62, "DoorSlide": 0}


def door_of(name):
    return next((d for d in DOORS if name.endswith(d)), None)


def open_doors():
    """The doors as CarOpening shows them open: a side door swings its free edge outwards about z, the rear doors
    outwards about z, the bonnet lifts its front about x, the sliding door steps out 0.07 m and rolls back its length."""
    bpy.context.view_layer.update()
    leaves = {o.name: o for o in car_objs if o.name in DOORS}
    for name, leaf in leaves.items():
        pivot = leaf.matrix_world.translation.copy()
        lo, hi = bounds([leaf])
        centre = (lo + hi) / 2
        if name == "DoorSlide":
            side = 1 if centre.x > 0 else -1
            m = Matrix.Translation((side * 0.07, (hi.y - lo.y) * 0.96, 0))
        elif name == "DoorBonnet":
            m = Matrix.Translation(pivot) @ Matrix.Rotation(-math.radians(DOORS[name]), 4, "X") @ Matrix.Translation(-pivot)
        else:
            edge = centre - pivot
            outward = Vector((centre.x, centre.y, 0))
            # the sign that swings the free edge outwards (CarOpening.m_Sign)
            sign = 1 if Vector((0, 0, 1)).cross(Vector((edge.x, edge.y, 0))).dot(outward) >= 0 else -1
            m = Matrix.Translation(pivot) @ Matrix.Rotation(sign * math.radians(DOORS[name]), 4, "Z") @ Matrix.Translation(-pivot)
        for o in car_objs:
            if door_of(o.name) == name:
                o.matrix_world = m @ o.matrix_world


def bounds(objs):
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


if opt("--open"):
    open_doors()
bpy.context.view_layer.update()

# --------------------------------------------------------------------------- colours

GAME = {  # prefix -> (srgb, roughness, metallic, emission)
    "AccentWheel": ((0.09, 0.09, 0.095), 0.8, 0, 0), "AccentSteering": ((0.18, 0.18, 0.19), 0.6, 0, 0),
    "Accent": ((0.2, 0.21, 0.22), 0.5, 0, 0), "EyeTell": ((0.3, 0.5, 1.0), 0.3, 0, 3), "EyeDome": ((1, 0.9, 0.7), 0.3, 0, 4),
    "EyeHead": ((1, 0.96, 0.85), 0.3, 0, 2), "EyeTail": ((1, 0.15, 0.1), 0.3, 0, 2), "Eye": ((1, 0.85, 0.5), 0.3, 0, 2),
    "Glass": ((0.04, 0.05, 0.06), 0.1, 0, 0), "Seat": ((0.32, 0.22, 0.15), 0.6, 0, 0), "Dark": ((0.06, 0.06, 0.065), 0.8, 0, 0),
    "CabDash": ((0.2, 0.2, 0.21), 0.7, 0, 0), "CabPanel": ((0.5, 0.45, 0.37), 0.7, 0, 0),
    "CabWall": ((0.47, 0.5, 0.43), 0.8, 0, 0), "CabMirror": ((0.34, 0.37, 0.4), 0.1, 0, 0),
    "CabCarpet": ((0.24, 0.22, 0.2), 0.95, 0, 0), "CabFloor": ((0.2, 0.2, 0.2), 0.8, 0, 0),
    "CabSteel": ((0.55, 0.56, 0.58), 0.45, 1, 0), "CabChrome": ((0.82, 0.82, 0.84), 0.2, 1, 0),
    "CabLiner": ((0.68, 0.65, 0.58), 0.95, 0, 0), "CabWood": ((0.62, 0.45, 0.28), 0.7, 0, 0),
    "CabPaint": ((0.36, 0.42, 0.48), 0.5, 0, 0),
    "CabHazard": ((0.66, 0.52, 0.15), 0.5, 0, 0), "CabAmber": ((0.95, 0.55, 0.1), 0.3, 0, 0),
    # what stands in the minibus (van_interior.py)
    "EyeAmber": ((1.0, 0.55, 0.12), 0.3, 0, 5), "EyeGreen": ((0.25, 1.0, 0.45), 0.3, 0, 4),
    "CabTape": ((0.52, 0.53, 0.53), 0.45, 0, 0),
    "CabPly": ((0.62, 0.47, 0.30), 0.75, 0, 0), "CabRust": ((0.38, 0.25, 0.17), 0.8, 0, 0), "CabComposite": ((0.70, 0.68, 0.61), 0.45, 0, 0),
    "CabGraphite": ((0.13, 0.135, 0.14), 0.5, 0, 0), "CabScreen": ((0.03, 0.035, 0.035), 0.12, 0, 0), "CabHole": ((0.05, 0.05, 0.05), 0.9, 0, 0), "CabPaper": ((0.82, 0.78, 0.66), 0.85, 0, 0),
    "CabTin": ((0.58, 0.60, 0.60), 0.35, 1, 0), "CabSpeaker": ((0.42, 0.27, 0.15), 0.6, 0, 0), "CabStrap": ((0.55, 0.30, 0.12), 0.8, 0, 0), "CabCanvas": ((0.40, 0.39, 0.27), 0.95, 0, 0),
    "CabBlanket": ((0.45, 0.17, 0.14), 0.97, 0, 0), "CabBlue": ((0.18, 0.28, 0.45), 0.8, 0, 0), "CabRed": ((0.66, 0.10, 0.07), 0.4, 0, 0), "CabHandle": ((0.56, 0.29, 0.13), 0.5, 0, 0),
    "CabVice": ((0.17, 0.215, 0.235), 0.42, 0, 0), "CabBoard": ((0.42, 0.46, 0.44), 0.55, 0, 0), "CabBinRed": ((0.42, 0.15, 0.11), 0.6, 0, 0), "CabBinBlue": ((0.19, 0.25, 0.33), 0.6, 0, 0),
    "CabBinOchre": ((0.50, 0.33, 0.16), 0.6, 0, 0), "CabChequer": ((0.44, 0.45, 0.47), 0.42, 1, 0), "CabGalv": ((0.60, 0.61, 0.61), 0.5, 1, 0), "CabGrey": ((0.36, 0.365, 0.35), 0.55, 0, 0), "CabCopper": ((0.55, 0.30, 0.18), 0.45, 1, 0),
    "CabCircuit": ((0.10, 0.24, 0.15), 0.5, 0, 0), "CabEnamel": ((0.80, 0.78, 0.70), 0.4, 0, 0), "CabDial": ((0.07, 0.07, 0.072), 0.6, 0, 0),
    "Occ_": ((0.85, 0.6, 0.5), 0.6, 0, 0), "Shelf": ((0.55, 0.45, 0.3), 0.7, 0, 0), "Engine": ((0.4, 0.42, 0.45), 0.4, 1, 0),
    "Body": ((0.36, 0.47, 0.32), 0.45, 0, 0), "Door": ((0.36, 0.47, 0.32), 0.45, 0, 0),
}


def lin(c):
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def material(name, rgb, rough=0.6, metal=0.0, emit=0.0, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*lin(rgb), 1)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if emit:
        bsdf.inputs["Emission Color"].default_value = (*lin(rgb), 1)
        bsdf.inputs["Emission Strength"].default_value = emit
    if alpha < 1:
        bsdf.inputs["Alpha"].default_value = alpha
        m.surface_render_method = "BLENDED"
    return m


PAINT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Textures", "Car", "van")


def van_maps(name, colour, normal, mask, tile):
    """A material of the van's outside (minibus/export.py), as VanBuilder's VanBody and VanTrim wear it; `tile`: how many units of its UVs the sheet is."""
    m = material(name, (1, 1, 1), 0.5)
    nodes, links = m.node_tree.nodes, m.node_tree.links
    bsdf = nodes["Principled BSDF"]
    uv, scale = nodes.new("ShaderNodeTexCoord"), nodes.new("ShaderNodeMapping")
    scale.inputs["Scale"].default_value = (1 / tile, 1 / tile, 1)
    links.new(uv.outputs["UV"], scale.inputs["Vector"])

    def sheet(name, data):
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(os.path.join(PAINT, name))
        if data:
            tex.image.colorspace_settings.name = "Non-Color"
        links.new(scale.outputs["Vector"], tex.inputs["Vector"])
        return tex

    links.new(sheet(colour, False).outputs["Color"], bsdf.inputs["Base Color"])
    rough = nodes.new("ShaderNodeInvert")
    packed = sheet(mask, True)
    links.new(packed.outputs["Alpha"], rough.inputs["Color"])
    links.new(rough.outputs["Color"], bsdf.inputs["Roughness"])
    metal = nodes.new("ShaderNodeSeparateColor")
    links.new(packed.outputs["Color"], metal.inputs["Color"])
    links.new(metal.outputs["Red"], bsdf.inputs["Metallic"])
    bend = nodes.new("ShaderNodeNormalMap")
    links.new(sheet(normal, True).outputs["Color"], bend.inputs["Color"])
    links.new(bend.outputs["Normal"], bsdf.inputs["Normal"])
    return m


DIALS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Textures", "Covers", "car_dials.png")


def paint_game():
    van = any(o.name.startswith("Trim") for o in car_objs)
    paint = van_maps("VanPaint", "albedo.jpg", "normal.png", "mask.png", 7.1) if van else None        # (minibus/shell.py SHEET)
    trim = van_maps("VanTrim", "trim_base.png", "trim_normal.png", "trim_mask.png", 1) if van else None
    for o in car_objs + occupants:
        if o.name in INSIDES:
            sheet = INSIDES[o.name]
            o.data.materials.clear()
            o.data.materials.append(bpy.data.materials.get("Van_" + sheet) or van_maps("Van_" + sheet, f"{sheet}_base.png", f"{sheet}_normal.png", f"{sheet}_mask.png", 1))
            continue
        if van and (o.name == "Body" or o.name in DOORS or o.name.startswith(("Trim", "AccentWheel", "EyeTail"))):
            o.data.materials.clear()
            o.data.materials.append(paint if o.name == "Body" or o.name in DOORS else trim)
            continue
        if o.name.startswith("PrintGauges") and os.path.exists(DIALS):
            m = material(o.name, (1, 1, 1), 0.4)
            tex = m.node_tree.nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(DIALS)
            bsdf = m.node_tree.nodes["Principled BSDF"]
            m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 0.6
            o.data.materials.clear()
            o.data.materials.append(m)
            continue
        else:
            key = max((k for k in GAME if o.name.startswith(k)), key=len, default="Body")
            rgb, rough, metal, emit = GAME[key]
        alpha = 0.35 if o.name.startswith("Glass") else 1.0
        o.data.materials.clear()
        o.data.materials.append(material(o.name, rgb, rough, metal, emit, alpha))


def paint_parts():
    """A colour of its own for every part, spread round the hue circle (the golden angle), the legend in parts.txt."""
    lines = []
    for k, o in enumerate(sorted(car_objs + occupants, key=lambda o: o.name)):
        h = (k * 0.618034) % 1.0
        rgb = colorsys.hsv_to_rgb(h, 0.75, 0.9 if k % 2 else 0.65)
        alpha = 0.3 if o.name.startswith("Glass") else 1.0
        o.data.materials.clear()
        o.data.materials.append(material(o.name, rgb, 0.6, 0, 0, alpha))
        lines.append(f"{o.name:32s} #{int(rgb[0] * 255):02x}{int(rgb[1] * 255):02x}{int(rgb[2] * 255):02x}")
    with open(os.path.join(OUT, "parts.txt"), "w") as f:
        f.write("\n".join(lines))


# --------------------------------------------------------------------------- intersections

def world_bm(o):
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.transform(o.matrix_world)
    bm.normal_update()
    return bm


RAYS = (Vector((0.31, 0.27, 0.91)).normalized(), Vector((-0.83, 0.42, 0.37)).normalized(), Vector((0.12, -0.95, -0.29)).normalized())


def crossings(tree, p, d):
    """How many times a ray from p along d crosses the part's surface."""
    n, origin = 0, p.copy()
    while n < 64:
        loc, normal, idx, dist = tree.ray_cast(origin, d)
        if loc is None:
            return n
        n += 1
        origin = loc + d * 1e-4
    return n


def inside(tree, p):
    """Inside a closed part: most of three skew rays cross its surface an odd number of times (the nearest face's normal
    alone is fooled at edges and by open shells)."""
    return sum(crossings(tree, p, d) % 2 for d in RAYS) >= 2


def glob(prefix, name):
    return prefix == "*" or name.startswith(prefix)


def ignored(a, b, pairs):
    return any((glob(p, a) and glob(q, b)) or (glob(p, b) and glob(q, a)) for p, q in pairs)


def find_hits(tol, pairs):
    """For every pair of parts whose boxes meet: the vertices of one inside the other, deeper than tol (the nearest
    surface's normal points away from them). Returns {(a, b): [(point, depth)]} and per part the faces to paint."""
    objs = [o for o in car_objs + occupants if not o.name.startswith(("Glass", "Eye", "PrintGauges"))]
    data = {}
    for o in objs:
        bm = world_bm(o)
        data[o.name] = (bm, BVHTree.FromBMesh(bm), bounds([o]))
    hits, faces = {}, {}
    names = list(data)
    for i, a in enumerate(names):
        for b in names[i + 1:]:
            if ignored(a, b, pairs):
                continue
            if a.startswith("Occ_") and b.startswith("Occ_") and a.split("_")[1] == b.split("_")[1]:
                continue                      # (one body's own skin and clothes)
            (la, ha), (lb, hb) = data[a][2], data[b][2]
            if any(ha[k] < lb[k] - tol or hb[k] < la[k] - tol for k in range(3)):
                continue
            found = []
            for src, dst in ((a, b), (b, a)):
                bm, tree = data[src][0], data[dst][1]
                lo, hi = data[dst][2]
                for v in bm.verts:
                    p = v.co
                    if any(p[k] < lo[k] or p[k] > hi[k] for k in range(3)):
                        continue
                    loc, normal, idx, dist = tree.find_nearest(p)
                    if loc is None or dist < tol or (p - loc).dot(normal) >= 0 or not inside(tree, p):
                        continue
                    found.append((p.copy(), dist))
                    faces.setdefault(src, set()).update(f.index for f in v.link_faces)
            if found:
                hits[(a, b)] = found
    return hits, faces


def paint_hits(faces):
    grey = material("grey", (0.62, 0.62, 0.62), 0.8)
    red = material("hit", (1.0, 0.05, 0.02), 0.5, 0, 1.5)
    clear = material("clear", (0.6, 0.65, 0.7), 0.2, 0, 0, 0.3)
    for o in car_objs + occupants:
        o.data.materials.clear()
        o.data.materials.append(clear if o.name.startswith("Glass") else grey)
        o.data.materials.append(red)
        mark = faces.get(o.name, set())
        for poly in o.data.polygons:
            poly.material_index = 1 if poly.index in mark else 0


def clusters(points, radius=0.15):
    """Group hit points lying within radius of a group's first point."""
    groups = []
    for p in points:
        for g in groups:
            if (g[0] - p).length < radius:
                g.append(p)
                break
        else:
            groups.append([p])
    return groups


# --------------------------------------------------------------------------- the stage

sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y = 1280, 800
sc.view_settings.view_transform = "Standard"
world = bpy.data.worlds.new("w")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.32, 0.34, 0.37, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 1.0
sc.world = world
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
sun.data.energy = 2.5
sun.rotation_euler = (math.radians(50), math.radians(15), math.radians(-35))
sc.collection.objects.link(sun)
for loc in ((0, -0.4, 2.0), (0, 1.6, 2.0), (0, 2.9, 2.0)):
    lamp = bpy.data.objects.new("lamp", bpy.data.lights.new("lamp", "POINT"))
    lamp.data.energy = 60
    lamp.data.shadow_soft_size = 0.3
    lamp.location = loc
    sc.collection.objects.link(lamp)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
sc.collection.objects.link(cam)
sc.camera = cam
CAB_SIDE = 1 if any(o.name.startswith("PrintGauges") and (o.matrix_world @ Vector(o.bound_box[0])).x > 0 for o in car_objs) else -1

LO, HI = bounds([o for o in car_objs if o.name == "Body"] or car_objs)
MID, LONG, HIGH = (LO.y + HI.y) / 2, HI.y - LO.y + 0.9, HI.z      # the body's middle along, the frame it fits, its height
VIEWS = {  # name: (eye, target, lens or ortho scale, ortho, clip start)
    "front34": ((-5.5, -7.0, 3.2), (0, MID - 0.3, 1.0), 36, False, 0.1),
    "rear34": ((5.5, MID + 7.4, 3.4), (0, MID + 0.3, 1.1), 36, False, 0.1),
    "left": ((9.0, MID, 1.3), (0, MID, 1.3), LONG, True, 0.1),
    "right": ((-9.0, MID, 1.3), (0, MID, 1.3), LONG, True, 0.1),
    "front": ((0, -9, HIGH / 2), (0, 0, HIGH / 2), 1.75 * HIGH, True, 0.1),
    "rear": ((0, 9, HIGH / 2), (0, 0, HIGH / 2), 1.75 * HIGH, True, 0.1),
    "top": ((0, MID, HIGH - 0.14), (0, MID, 0), LONG, True, 0.001),
    "plan_low": ((0, MID, 1.30), (0, MID, 0), LONG, True, 0.001),
    "section_left": ((-0.02, MID, 1.3), (5, MID, 1.3), LONG, True, 0.001),
    "section_right": ((0.02, MID, 1.3), (-5, MID, 1.3), LONG, True, 0.001),
    "cab": ((0.0, 0.6, 1.75), (0, -1.6, 1.15), 22, False, 0.05),
    "dash": ((CAB_SIDE * 0.45, -0.85, 1.80), (CAB_SIDE * 0.35, -1.65, 1.25), 24, False, 0.05),
    "saloon": ((0.0, MID + 2.65, 1.95), (0, MID - 0.4, 1.2), 18, False, 0.05),
    "bonnet": ((0.0, -4.2, 2.2), (0, -2.35, 0.85), 35, False, 0.1),
    "bay": ((0.0, -2.35, 1.6), (0, -2.40, 0.6), 18, False, 0.05),
    "bay34": ((-CAB_SIDE * 0.9, -3.2, 1.5), (0, -2.40, 0.75), 24, False, 0.05),
    "wall": ((-CAB_SIDE * 0.55, 0.6, 1.55), (CAB_SIDE * 0.95, 1.95, 1.35), 16, False, 0.05),
    "panic": ((-CAB_SIDE * 0.35, -1.20, 1.65), (-CAB_SIDE * 0.55, -1.75, 1.33), 30, False, 0.02),
}


def shoot(name, eye, target, lens, ortho, clip, out=None):
    cam.location = eye
    d = Vector(target) - Vector(eye)
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler() if abs(d.normalized().z) < 0.99 else (0, 0, math.pi / 2)
    cam.data.type = "ORTHO" if ortho else "PERSP"
    if ortho:
        cam.data.ortho_scale = lens
    else:
        cam.data.lens = lens
    cam.data.clip_start = clip
    cam.data.clip_end = 60
    sc.render.filepath = os.path.join(OUT, (out or name) + ".png")
    bpy.ops.render.render(write_still=True)


def shoot_views():
    only = opt("--views")
    for name, v in VIEWS.items():
        if only and name not in only.split(","):
            continue
        shoot(name, *v)
    close = opt("--close")
    if close:
        c = [float(t) for t in close.split(",")]
        p, r = Vector(c[:3]), (c[3] if len(c) > 3 else 0.6)
        eyes = opt("--from")
        eyes = [Vector([float(t) for t in e.split(",")]) for e in eyes.split("/")] if eyes else (Vector((1, -1, 0.8)), Vector((-1, 1, 0.8)))
        for k, d in enumerate(eyes):
            shoot(f"close{k}", p + d.normalized() * r, p, 35, False, 0.01)


if opt("--hits"):
    tol = float(opt("--tol", 0.01))
    pairs = [tuple(p.split(":")) for p in (opt("--ignore") or "").split(",") if ":" in p]
    hits, faces = find_hits(tol, pairs)
    lines = []
    allp = []
    for (a, b), found in sorted(hits.items(), key=lambda kv: -max(d for _, d in kv[1])):
        deep = max(d for _, d in found)
        c = sum((p for p, _ in found), Vector()) / len(found)
        lines.append(f"{a} x {b}: {len(found)} vertices, deepest {deep * 100:.1f} cm, around ({c.x:.2f}, {c.y:.2f}, {c.z:.2f})")
        allp += [p for p, _ in found]
    with open(os.path.join(OUT, "hits.txt"), "w") as f:
        f.write("\n".join(lines) or "no hits")
    print("\n".join(lines) or "no hits")
    paint_hits(faces)
    shoot_views()
    # a close-up of each pair's hits from two sides, the pair in its own colours: the first part blue, the second yellow
    blue, yellow = material("first", (0.15, 0.35, 1.0), 0.6), material("second", (1.0, 0.85, 0.1), 0.6)
    ghost = material("ghost", (0.62, 0.62, 0.62), 0.8, 0, 0, 0.12)   # the rest see-through round the pair
    by_name = {o.name: o for o in car_objs + occupants}
    for o in by_name.values():
        o.data.materials[0] = ghost
    shots = 0
    for (a, b), found in sorted(hits.items(), key=lambda kv: -max(d for _, d in kv[1])):
        if shots >= int(opt("--shots", 40)):
            break
        keep = {n: by_name[n].data.materials[0] for n in (a, b)}
        by_name[a].data.materials[0], by_name[b].data.materials[0] = blue, yellow
        g = max(clusters([p for p, _ in found]), key=len)
        c = sum(g, Vector()) / len(g)
        for k, d in enumerate((Vector((0.5, -0.5, 0.4)), Vector((-0.5, 0.5, 0.3)))):
            shoot("", c + d * 0.9, c, 30, False, 0.01, out=f"hit_{shots:02d}_{a}_{b}_{k}")
        shots += 1
        for n in keep:
            by_name[n].data.materials[0] = ghost
else:
    paint_parts() if opt("--colors") == "parts" else paint_game()
    shoot_views()
