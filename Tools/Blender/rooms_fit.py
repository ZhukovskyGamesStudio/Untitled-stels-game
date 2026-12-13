"""Furniture of the fitness, medical and rest rooms: treadmill, exercise bike, weight bench with a rack, dumbbell rack,
free-standing punching bag, hospital bed, glass medicine cabinet, folding privacy screen, nap pod, hammock on a stand.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/rooms_fit.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> [--focus x,y,z,r] [--shading]

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), back at Blender +Y (Unity z min), z up,
origin on the floor in the middle of the footprint. Object names are material roles: Body, Accent, Trim, Eye (glows).
Forms come from shapes.py and are finished by shapes.part; export() goes through meshfix (floor=True) like poi.export.
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapes as s  # noqa: E402


def export(filename):
    """meshfix (floor support), then the FBX into <root>/Props/; prints the bounding box in Unity terms."""
    import bpy
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename)
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    tris = 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: x {lo.x:.3f}..{hi.x:.3f}  z(unity) {-hi.y:.3f}..{-lo.y:.3f}  y {lo.z:.3f}..{hi.z:.3f}"
          f"  size {hi.x - lo.x:.3f} x {hi.y - lo.y:.3f} x {hi.z - lo.z:.3f}  tris~{tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def bar(a, b, radius, seg=12):
    """Straight round bar between two points (chamfered ends)."""
    a, b = Vector(a), Vector(b)
    d = b - a
    bm = s.rcyl(radius, d.length, (0, 0, 0), seg=seg, r=radius * 0.3, bevel_seg=1)
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    bm.transform(rot)
    return s.place(bm, (a + b) / 2)


def place_on(bms, loc=(0, 0, 0), rot=(0, 0, 0)):
    for b in bms:
        s.place(b, loc, rot)
    return bms


# --------------------------------------------------------------------------- treadmill


# --------------------------------------------------------------------------- exercise bike


# --------------------------------------------------------------------------- weight bench

def plate(radius, thick, x, y, z):
    """Weight plate around the X axis: raised rim, recessed face, a hub boss."""
    t = thick / 2
    prof = [(0.0, -t - 0.004), (0.045, -t - 0.004), (0.05, -t + 0.006), (radius * 0.8, -t), (radius, -t + 0.008),
            (radius, t - 0.008), (radius * 0.8, t), (0.05, t - 0.006), (0.045, t + 0.004), (0.0, t + 0.004)]
    return [s.lathe(prof, seg=16, axis="X", loc=(x, y, z))]


# --------------------------------------------------------------------------- dumbbell rack

def dumbbell(x, y, z_floor, r, head, gap):
    """Hex dumbbell along Y lying on a flat at z_floor: two hex heads (a flat face down), a handle."""
    zc = z_floor + r * math.cos(math.pi / 6)
    heads = [s.rcyl(r, head, (x, y + d * (gap + head) / 2, zc), axis="Y", seg=6, r=0.008, bevel_seg=1) for d in (-1, 1)]
    handle = s.rcyl(0.017, gap + 0.02, (x, y, zc), axis="Y", seg=8, r=0.003, bevel_seg=1)
    return heads, handle


# --------------------------------------------------------------------------- punching bag

def model_punching_bag():
    """Free-standing bag: a domed weighted base with a fill cap, a sprung steel stem and collar, a tall bag with
    stitched bands and a vertical seam, a strap cap on top."""
    base = s.lathe([(0.0, 0.0), (0.29, 0.0), (0.3, 0.012), (0.3, 0.14), (0.285, 0.19), (0.2, 0.26), (0.11, 0.3),
                    (0.06, 0.31), (0.0, 0.31)], seg=28)
    s.groove(base, "Z", 0.1, 0.012, 0.006)
    cap = s.rcyl(0.06, 0.04, (0.17, 0.0, 0.245), seg=16, r=0.01, rot=(0, 0.7, 0))
    s.part("Body", [base, cap])

    bag = s.lathe([(0.12, 0.54), (0.165, 0.56), (0.178, 0.62), (0.178, 1.48), (0.17, 1.54), (0.14, 1.58),
                   (0.08, 1.597), (0.0, 1.6)], seg=24)
    for z in (0.75, 1.32):
        s.groove(bag, "Z", z, 0.014, 0.006)
    s.groove(bag, "X", 0.0, 0.008, 0.004)
    s.part("Accent", [bag])

    stem = s.rcyl(0.035, 0.26, (0, 0, 0.42), seg=12, r=0.006, bevel_seg=1)
    coil = []
    for k in range(19):
        a = k / 18 * 3 * 2 * math.pi
        coil.append((0.05 * math.cos(a), 0.05 * math.sin(a), 0.32 + 0.17 * k / 18))
    spring = s.tube(coil, 0.011, res=1, segments_per=2)
    collar = s.lathe([(0.0, 0.48), (0.07, 0.48), (0.08, 0.49), (0.08, 0.53), (0.15, 0.545), (0.155, 0.575),
                      (0.0, 0.575)], seg=20)
    top = s.rcyl(0.07, 0.03, (0, 0, 1.603), seg=16, r=0.008, bevel_seg=1)
    flange = s.rcyl(0.08, 0.03, (0, 0, 0.31), seg=16, r=0.008, bevel_seg=1)
    s.part("Trim", [stem, spring, collar, top, flange])
    return export("punching_bag")


# --------------------------------------------------------------------------- hospital bed


# --------------------------------------------------------------------------- medicine cabinet

def bottle(x, y, z, r, h, cap=True):
    """Small medicine bottle standing at z: body, shoulder, neck, cap."""
    pts = [(0.0, z), (r, z), (r, z + h * 0.72), (r * 0.5, z + h * 0.84), (r * 0.55, z + h * 0.86),
           (r * 0.55, z + h), (0.0, z + h)]
    return [s.lathe(pts, seg=8, loc=(x, y, 0))]


# --------------------------------------------------------------------------- privacy screen

def model_privacy_screen():
    """Folding three-panel screen standing in a zig-zag: tube posts with ball finials and round feet, top and bottom
    rails, hinge clips, fabric panels between the posts."""
    pts = [(-0.75, -0.08), (-0.25, 0.08), (0.25, -0.08), (0.75, 0.08)]
    frame, fabric = [], []
    for x, y in pts:
        frame.append(s.rcyl(0.016, 1.62, (x, y, 0.85), seg=10, r=0.004, bevel_seg=1))
        frame.append(s.ball(0.024, (x, y, 1.668), seg=10))
        frame.append(s.rcyl(0.05, 0.03, (x, y, 0.015), seg=14, r=0.008, bevel_seg=1))
        frame.append(s.rcyl(0.022, 0.06, (x, y, 0.05), seg=10, r=0.006, bevel_seg=1))
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        for z in (0.3, 1.6):
            frame.append(bar((x0, y0, z), (x1, y1, z), 0.012, seg=8))
        a = math.atan2(y1 - y0, x1 - x0)
        ln = math.hypot(x1 - x0, y1 - y0)
        fabric.append(s.rbox((ln - 0.02, 0.012, 1.29), ((x0 + x1) / 2, (y0 + y1) / 2, 0.95), r=0.004, seg=1,
                             rot=(0, 0, a)))
    for x, y in pts[1:3]:
        for z in (0.65, 1.25):
            frame.append(s.rcyl(0.026, 0.05, (x, y, z), seg=10, r=0.005, bevel_seg=1))
    s.part("Body", frame)
    s.part("Accent", fabric)
    return export("privacy_screen")


# --------------------------------------------------------------------------- sleep pod


# --------------------------------------------------------------------------- hammock

def model_hammock():
    """Hammock along X on its own stand: two arched steel arms joined by floor feet and top hook bars, a fabric bed
    sagging between two spreader bars, short chains from the bars to the hooks."""
    arc = [(-1.24, 1.13), (-1.14, 0.9), (-0.96, 0.38), (-0.6, 0.09), (0.0, 0.06), (0.6, 0.09), (0.96, 0.38),
           (1.14, 0.9), (1.24, 1.13)]
    stand = []
    for y in (-0.3, 0.3):
        stand.append(s.tube([(x, y, z) for x, z in arc], 0.03, res=2, segments_per=3))
    for x in (-0.55, 0.55):
        stand.append(s.rbox((0.08, 0.9, 0.06), (x, 0, 0.03), r=0.02, seg=2))
    stand.append(s.rbox((0.06, 0.64, 0.05), (0, 0, 0.06), r=0.015, seg=2))
    for x in (-1, 1):
        stand.append(bar((x * 1.24, -0.33, 1.13), (x * 1.24, 0.33, 1.13), 0.028))
        stand.append(s.rcyl(0.035, 0.05, (x * 1.24, 0, 1.11), seg=12, r=0.008))
        stand.append(s.tube([(x * 1.24, 0, 1.1), (x * 1.18, 0, 1.03), (x * 1.08, 0, 0.95)], 0.009, res=1,
                            segments_per=3))
    for x in (-1, 1):
        stand.append(bar((x * 1.02, -0.36, 0.93), (x * 1.02, 0.36, 0.93), 0.02))
    s.part("Body", stand)

    rings = []
    for k in range(13):
        t = -1.0 + 2 * k / 12
        x = t * 1.0
        z = 0.48 + 0.45 * t * t
        w = 0.36 - 0.06 * t * t
        rings.append((x, 0.018, w, 2.2, -z, 0.0))
    bed = s.loft(rings, seg=20, axis="X")
    pillow = s.rbox((0.22, 0.42, 0.08), (-0.74, 0, 0.77), r=0.035, seg=3, rot=(0, 0.6, 0))
    s.part("Accent", [bed, pillow])
    return export("hammock")


MODELS = {
    "punching_bag": model_punching_bag,
    "privacy_screen": model_privacy_screen,
    "hammock": model_hammock,
}


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = None
    if "--only" in args:
        only = set(args[args.index("--only") + 1].split(","))
    s.clear_scene()
    for name, fn in MODELS.items():
        if only is None or name in only:
            fn()
    print("DONE")
