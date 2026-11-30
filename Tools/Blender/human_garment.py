"""A garment of real cloth, on the stand: cut as ONE piece of single-layer cloth (body and sleeves in one surface, open
at the neck, the hem and the cuffs), hung on the person by Blender's cloth simulation — it rests on the shoulders by
its own weight, the body and the trousers stop it, the hem's and the cuffs' bands are elastic (they draw in, the cloth
blouses over them) — then looked at with every element in its own colour.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_garment.py -- <out.png> [who] [frames] [cell]

How games make clothes (patterns → simulation → detail → bake); this is the first two steps for the hoodie.
"""
import os
import sys
import time
from dataclasses import replace

import bmesh
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0])
WHO = argv[1] if len(argv) > 1 else "backend"
FRAMES = int(argv[2]) if len(argv) > 2 else 70
CELL = float(argv[3]) if len(argv) > 3 else 0.011
from humanlib import arm as A, body as B, build, clothes, sdf, trunk, view  # noqa: E402
from humanlib.body import Build, J  # noqa: E402
from humanlib.sdf import ell, smax, smin  # noqa: E402

BUILDS = {
    "backend": Build(shoulders=0.97, chest=0.95, waist=0.93, limbs=0.92),
    "qa": Build(shoulders=0.88, chest=0.88, waist=0.80, hips=1.10, limbs=0.86, neck=0.84, bust=0.008, soft=0.6),
    "sysadmin": Build(shoulders=1.08, chest=1.10, waist=1.28, belly=0.065, hips=1.10, limbs=1.14, neck=1.12, soft=0.7),
    "designer": Build(shoulders=0.87, chest=0.86, waist=0.76, hips=1.05, limbs=0.80, neck=0.82, bust=0.006, soft=0.5),
}
b = BUILDS[WHO]
under = replace(b, soft=1.0)                    # (cloth is cut for the body's masses, not for its muscles)
S = np.array((J["shoulder"][0] * b.shoulders, J["shoulder"][1], J["shoulder"][2]))
E, W = J["elbow"], J["wrist"]
SKIN, TROUSERS, CLOTH, RIB = (0.86, 0.66, 0.54), (0.20, 0.28, 0.55), (0.55, 0.58, 0.62), (0.90, 0.45, 0.10)
HOOD, POCKET, STRING = (0.25, 0.62, 0.35), (0.55, 0.30, 0.70), (0.95, 0.95, 0.92)
THICK = 0.004                                   # fleece
# the hoodie's cut (metres): how far the cloth stands off the body, where it ends
EASE_BODY, EASE_SLEEVE, EASE_SHOULDER = 0.030, 0.020, 0.011
# the hem's height as cut (elastic: it rides up to the hips); the neckline at the sides — on the neck's column, over the
# shoulders' slope (cut level with the shoulders' points it was as wide as the shoulders, and the whole garment slid off them)
HEM, NECK = 0.935, 1.540
CUFF = 0.99                                     # along the forearm
BAND = 0.055                                    # the elastic bands' width (hem, cuffs)

bpy.ops.wm.read_factory_settings(use_empty=True)
t0 = time.time()


def mx(p):
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    return q


def body_f(p):
    d = trunk.body(mx(p), b)
    return smax(smax(d, 0.60 - p[..., 2], 0.01), p[..., 2] - 1.62, 0.01)


def trousers_f(p):
    return clothes.trousers(p, b, ease=0.009, hem=0.60, waist=1.040)


def cut_f(p):
    """The hoodie as cut, a solid whose skin is the cloth: the trunk and the neck let out, a column so that it hangs
    from the chest and the shoulder blades and not into the waist, the sleeves let out — longer than it will be at
    every end (the ends are cut off with planes: open edges)."""
    q = mx(p)
    # (close on the shoulders and round the neck, loose from the chest down: one ease all over made a blouse — a wide
    # neck, cloth to spare over the shoulders)
    t = np.clip((1.43 - q[..., 2]) / 0.13, 0, 1)
    d = np.minimum(trunk.trunk(q, under), trunk.neck(q, under)) - (EASE_SHOULDER + (EASE_BODY - EASE_SHOULDER) * t * t * (3 - 2 * t))
    column = ell(q, (0, 0.004, 1.12), (0.150 * b.chest + EASE_BODY, 0.108 * b.chest + EASE_BODY + 0.5 * b.belly, 0.34))
    d = smin(d, column + 0.006, 0.05)
    sleeve = A.sleeve(q, girth=b.limbs, shoulder=S, broad=b.shoulders) - EASE_SLEEVE
    return smin(d, sleeve, 0.020)                                   # (a set-in sleeve: melted wide into the body it was a bat's wing)


def colour(obj, rgb):
    build.paint(obj, rgb, 0.2)
    obj.data.color_attributes.active_color = obj.data.color_attributes["Col"]


def collider(obj, friction=15.0):
    obj.modifiers.new("Collision", "COLLISION")
    obj.collision.thickness_outer = 0.003
    obj.collision.cloth_friction = friction


# ---- what the cloth lies on: the body, the trousers
skin = sdf.mesh("skin", body_f, (0.0, -0.24, 0.58), (0.62, 0.24, 1.64), 0.006, mirror=True)
sdf.keep_biggest(skin)
colour(skin, SKIN)
collider(skin)
legs = sdf.mesh("trousers", lambda p: smax(trousers_f(p), 0.60 - p[..., 2], 0.004), (0.0, -0.24, 0.58), (0.30, 0.24, 1.06), 0.006, mirror=True)
colour(legs, TROUSERS)
collider(legs)

# ---- the cut: one surface, its ends cut open
cloth = sdf.mesh("hoodie", cut_f, (0.0, -0.30, 0.86), (0.66, 0.30, 1.60), CELL, mirror=True)
sdf.keep_biggest(cloth)
bm = bmesh.new()
bm.from_mesh(cloth.data)
axis = (W - E) / np.linalg.norm(W - E)
cuff_at = E + (W - E) * CUFF


def cut(co, no):
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_outer=True, dist=1e-6)


cut((0, 0, HEM), (0, 0, -1))                                        # the hem
cut((0, 0.02, NECK), (0, -0.28, 1))                                 # the neckline: lower in front
for sg in (1.0, -1.0):                                              # the cuffs
    cut((cuff_at[0] * sg, cuff_at[1], cuff_at[2]), (axis[0] * sg, axis[1], axis[2]))
bm.to_mesh(cloth.data)
bm.free()
pts = sdf.points_of(cloth)
q = mx(pts)
along = ((q - E) @ axis) / np.linalg.norm(W - E)                    # along the forearm, 0 the elbow … 1 the wrist
off_arm = np.linalg.norm((q - E) - np.outer((q - E) @ axis, axis), axis=1)
band = np.clip((HEM + BAND - pts[:, 2]) / 0.012, 0, 1)             # the hem's band
band = np.maximum(band, np.clip((along - (CUFF - BAND / np.linalg.norm(W - E))) / 0.04, 0, 1) * (off_arm < 0.12) * (q[:, 0] > 0.30))
# … and the neckline's band (unbound, the cloth's edge stretched and the opening fell wide over the shoulders)
to_neck = ((NECK - pts[:, 2]) + 0.28 * (pts[:, 1] - 0.02)) / np.hypot(1.0, 0.28)      # under the neckline's plane
neck_band = np.clip((0.028 - to_neck) / 0.010, 0, 1) * (pts[:, 2] > 1.40)
ribbed = np.maximum(band, neck_band)                               # where the cloth is a ribbed band
band = np.maximum(band, 0.30 * neck_band)                          # (the neck's draws in less: drawn as the hem's it pleated the whole chest)
rib = cloth.vertex_groups.new(name="rib")
for i in np.nonzero(band > 0)[0]:
    rib.add([int(i)], float(band[i]), "REPLACE")
colour(cloth, np.where(ribbed[:, None] > 0.5, RIB, CLOTH))
for poly in cloth.data.polygons:
    poly.use_smooth = True
print(f"GARMENT cut: {len(pts)} verts, {time.time() - t0:.0f} s")

at = (0.0, 0.0, 1.18)
shots = [("front", (0, -1, 0.05), at, 1.2), ("3/4", (0.7, -0.7, 0.15), at, 1.2), ("side", (1, 0, 0.05), at, 1.2), ("back 3/4", (-0.7, 0.7, 0.2), at, 1.2), ("back", (0, 1, 0.05), at, 1.2)]
base, ext = os.path.splitext(OUT)
view.sheet(base + "_cut" + ext, [skin, legs, cloth], shots=shots, width=440, height=480, color="VERTEX")

# ---- hang it
cm = cloth.modifiers.new("Cloth", "CLOTH")
cs = cm.settings
cs.quality = 10
cs.mass = 0.30
cs.tension_stiffness, cs.compression_stiffness = 14.0, 3.0      # (it resists stretching, hardly being pushed together: folds, not crumples)
cs.shear_stiffness = 5.0
cs.bending_stiffness = 9.0                                          # (sweatshirt fleece: thick, soft)
cs.tension_damping = cs.compression_damping = 8.0
cs.bending_damping = 0.5
cs.air_damping = 2.0
cs.vertex_group_shrink = "rib"                                      # the elastic bands draw in
cs.shrink_min, cs.shrink_max = 0.0, 0.15
cc = cm.collision_settings
cc.use_collision = True
cc.distance_min = 0.004
cc.collision_quality = 3
cc.use_self_collision = False                                      # (a minute against eight; the sleeve does not reach the body's side in this pose)
cc.self_distance_min = 0.004
scene = bpy.context.scene
scene.frame_start, scene.frame_end = 1, FRAMES
cm.point_cache.frame_start, cm.point_cache.frame_end = 1, FRAMES
for f in range(1, FRAMES + 1):
    scene.frame_set(f)
print(f"GARMENT hung: {FRAMES} frames, {time.time() - t0:.0f} s")

# ---- the hung cloth as a thing of its own: evened, its bands proud, thick
from mathutils import Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

dg = bpy.context.evaluated_depsgraph_get()
hung = bpy.data.objects.new("hoodie_hung", bpy.data.meshes.new_from_object(cloth.evaluated_get(dg)))
scene.collection.objects.link(hung)
bpy.data.objects.remove(cloth)
bm = bmesh.new()
bm.from_mesh(hung.data)
for _ in range(2):                                                  # (the grid's own ripple, not the folds)
    bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
# (the yoke — the shoulders and the chest's top — lies flat on a hoodie: the fine pleats the drawn-in neckline throws
# down it are a blouse's; evened out there, fading down to the chest where the cloth's own folds begin)
yoke = [v for v in bm.verts if v.co.z > 1.345 and abs(v.co.x) < 0.24]
for k in range(14):
    part = [v for v in yoke if v.co.z > 1.345 + 0.006 * k] if k < 8 else yoke
    bmesh.ops.smooth_vert(bm, verts=part, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
bm.normal_update()
bm.verts.ensure_lookup_table()
for v in bm.verts:                                                  # the ribbed bands stand a little proud
    v.co += v.normal * (0.0015 * float(ribbed[v.index]))
bm.to_mesh(hung.data)
bm.free()
colour(hung, np.array(CLOTH) + (np.array(RIB) - np.array(CLOTH)) * np.clip(ribbed[:, None] * 1.6 - 0.3, 0, 1))
for poly in hung.data.polygons:
    poly.use_smooth = True
hp = sdf.points_of(hung)


def thick(obj, t=THICK):
    m = obj.modifiers.new("Thick", "SOLIDIFY")
    m.thickness, m.offset, m.use_rim = t, -1.0, True


# ---- the pocket: a patch of the front over the belly, its sides slanting in to the top (a kangaroo pocket's openings)
low = float(hp[:, 2].min()) + BAND + 0.025
top = low + 0.135
bm = bmesh.new()
bm.from_mesh(hung.data)
keep = set(f for f in bm.faces if f.normal.y < -0.2 and low - 0.03 < f.calc_center_median().z < top + 0.03 and abs(f.calc_center_median().x) < 0.16)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in keep], context="FACES")
slant = 0.36                                                        # its sides lean in to the top: the hands' openings
for co, no in (((0, 0, top), (0, 0, 1)), ((0, 0, low), (0, 0, -1)), ((0.070, 0, top), (1, 0, slant)), ((-0.070, 0, top), (-1, 0, slant))):
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_outer=True, dist=1e-6)
bm.normal_update()
for v in bm.verts:
    v.co += v.normal * 0.0045
pocket = bpy.data.objects.new("pocket", bpy.data.meshes.new("pocket"))
bm.to_mesh(pocket.data)
bm.free()
scene.collection.objects.link(pocket)
colour(pocket, POCKET)
thick(pocket, 0.003)
for poly in pocket.data.polygons:
    poly.use_smooth = True

# ---- the hood: its form laid on the hung cloth's back (dropped as cloth from a dome it was a crumpled roll standing
# off the neck; a hood lying down is a flat pouch with its rim rolled round the neck)
collider(hung)
dg = bpy.context.evaluated_depsgraph_get()
tree = BVHTree.FromObject(hung, dg)
hit = tree.ray_cast(Vector((0.0, 1.0, 1.44)), Vector((0, -1, 0)))[0]
back_y = hit.y if hit is not None else 0.11
# the hung back's line down the middle (where the hood's flap lies)
BACK_Z = np.linspace(NECK - 0.26, NECK, 14)
BACK_Y = np.array([(tree.ray_cast(Vector((0.0, 1.0, float(zz))), Vector((0, -1, 0)))[0] or Vector((0, back_y, 0))).y for zz in BACK_Z])


def hood_f(q):
    """A hood lying down, as it is seen from behind: a cowl — the hood's mouth fallen back, a roll of cloth round the
    back of the neck running forward over the shoulders to the drawstrings — and under it a flat flap of doubled cloth
    hanging down the back, broad at the shoulders and narrowing to the hood's point between the shoulder blades, the
    hood's middle seam down it. (A pouch with an open mouth and a rim read as a basket; a smooth bag as a pillow.)"""
    q = np.asarray(q, float)
    x, y, z = np.abs(q[..., 0]), q[..., 1], q[..., 2]
    top, low = NECK - 0.012, NECK - 0.245
    t = np.clip((top - z) / (top - low), 0, 1)
    half = 0.128 - 0.098 * t ** 1.5                                 # the flap's half breadth, down to its point
    lie = np.interp(z, BACK_Z, BACK_Y) + 0.013                      # it lies on the back as the hung cloth runs (plumb, it stood off the hollow under the shoulders)
    flap = smax(smax(x - half, np.abs(y - lie) - 0.013, 0.012), np.maximum(z - top, low - z), 0.02)
    flap = flap + 0.0030 * sdf.gauss(x, 0.007) * (y > lie)          # the middle seam
    cowl = np.hypot(np.hypot(x, y - 0.020) - 0.090, z - (NECK - 0.004)) - 0.021
    cowl = smax(cowl, -(y - 0.012), 0.035)                          # round the back and the sides, running out before the neck's front (cut short they ended in two balls)
    return smin(flap, cowl, 0.028)


hood = sdf.mesh("hood", hood_f, (-0.18, -0.04, 1.26), (0.18, 0.30, 1.62), 0.005)
sdf.keep_biggest(hood)
colour(hood, HOOD)
for poly in hood.data.polygons:
    poly.use_smooth = True
print(f"GARMENT hood laid, {time.time() - t0:.0f} s")

# ---- the drawstrings: two cords from the neck's front down the chest, lying on the cloth
front_top = float(hp[(np.abs(hp[:, 0]) < 0.03) & (hp[:, 1] < 0), 2].max())
strings = []
for sg in (1.0, -1.0):
    cu = bpy.data.curves.new("string", "CURVE")
    cu.dimensions, cu.bevel_depth, cu.bevel_resolution = "3D", 0.0028, 3
    sp = cu.splines.new("POLY")
    path = []
    for k in range(15):
        hit = tree.ray_cast(Vector((0.022 * sg + 0.004 * sg * k / 14, -1.0, front_top - 0.012 - 0.011 * k)), Vector((0, 1, 0)))[0]
        if hit is not None:
            path.append((hit.x, hit.y - 0.0045, hit.z, 1.0))
    sp.points.add(len(path) - 1)
    for pt, co in zip(sp.points, path):
        pt.co = co
    tmp = bpy.data.objects.new("string", cu)
    scene.collection.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get()
    ob = bpy.data.objects.new("string." + ("L" if sg > 0 else "R"), bpy.data.meshes.new_from_object(tmp.evaluated_get(dg)))
    bpy.data.objects.remove(tmp)
    scene.collection.objects.link(ob)
    colour(ob, STRING)
    strings.append(ob)

thick(hung)
view.sheet(OUT, [skin, legs, hung, pocket, hood] + strings, shots=shots, width=440, height=480, color="VERTEX")
close = (0.0, 0.0, 1.36)
view.sheet(base + "_close" + ext, [skin, legs, hung, pocket, hood] + strings, width=520, height=520, color="VERTEX",
           shots=[("front", (0, -1, 0.1), close, 0.62), ("3/4", (0.7, -0.7, 0.2), close, 0.62), ("back 3/4", (-0.6, 0.8, 0.3), close, 0.62), ("back", (0, 1, 0.15), close, 0.62)])
print(f"GARMENT DONE {WHO} in {time.time() - t0:.0f} s")
