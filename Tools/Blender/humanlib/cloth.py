"""Garments of real cloth: cut as one piece of single-layer cloth round the body, hung on it by Blender's cloth
simulation (it rests on the shoulders by its own weight; the body and the trousers stop it; ribbed bands are elastic),
then made a sculpt the figure's pipeline takes — evened, its bands proud, its pocket raised, its open ends turned in and
closed, painted — with what lies on it laid on the hung cloth (a hood, drawstrings, the team's armband).

This is how games make clothes (patterns → simulation → detail → bake); a body's field let out by an offset
(clothes.top) has no silhouette of its own, does not hang and does not fold. Tools/Blender/human_garment.py is the
stand the hoodie was worked out on (every element in its own colour).
"""
from dataclasses import replace

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from . import arm as A
from . import build, clothes, sdf, trunk
from .body import Build, J
from .sdf import ell, gauss, smax, smin


def _mx(p):
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    return q


def _collider(obj, friction=15.0):
    obj.modifiers.new("Collision", "COLLISION")
    obj.collision.thickness_outer = 0.003
    obj.collision.cloth_friction = friction


def _bisect(bm, co, no):
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_outer=True, dist=1e-6)


def _close(bm, depth=0.022):
    """Every open end turned in by `depth` and closed: a hem, a cuff and a neckline with an inside to look into, and a
    solid the baking and the decimation take (a wrist, a neck, the trousers go into it)."""
    centre = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
    edges = [e for e in bm.edges if e.is_boundary]
    seen, loops = set(), []
    for e in edges:
        if e in seen:
            continue
        loop, stack = [], [e]
        while stack:
            x = stack.pop()
            if x in seen:
                continue
            seen.add(x)
            loop.append(x)
            for v in x.verts:
                stack += [y for y in v.link_edges if y.is_boundary and y not in seen]
        loops.append(loop)
    for loop in loops:
        verts = list({v for e in loop for v in e.verts})
        c = sum((v.co for v in verts), Vector()) / len(verts)
        inward = (centre - c).normalized()
        made = bmesh.ops.extrude_edge_only(bm, edges=loop)["geom"]
        new = [g for g in made if isinstance(g, bmesh.types.BMVert)]
        for v in new:
            v.co += inward * depth + (c - v.co) * 0.14
        bmesh.ops.holes_fill(bm, edges=[g for g in made if isinstance(g, bmesh.types.BMEdge) and g.is_boundary], sides=0)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def hoodie(b: Build, k=1.0, frames=60, log=print):
    """A hoodie hung on a body of this build. {"top": the garment's sculpt (painted: white for the game to tint, its
    bands and its pocket's edge a shade darker), "hood", "strings", "armband": sculpts lying on it}. `k`: the cells'
    size, times this (a draft)."""
    under = replace(b, soft=1.0)                # (cloth is cut for the body's masses, not for its muscles)
    S = np.array((J["shoulder"][0] * b.shoulders, J["shoulder"][1], J["shoulder"][2]))
    E, W = J["elbow"], J["wrist"]
    ease_body, ease_sleeve, ease_shoulder = 0.030, 0.020, 0.011      # loose from the chest down, close on the shoulders and the neck
    hem, neck, cuff, band_w, thick = 0.935, 1.540, 0.99, 0.055, 0.004
    scene = bpy.context.scene

    def body_f(p):
        d = trunk.body(_mx(p), b)
        return smax(smax(d, 0.60 - p[..., 2], 0.01), p[..., 2] - 1.62, 0.01)

    def cut_f(p):
        q = _mx(p)
        t = np.clip((1.43 - q[..., 2]) / 0.13, 0, 1)
        d = np.minimum(trunk.trunk(q, under), trunk.neck(q, under)) - (ease_shoulder + (ease_body - ease_shoulder) * t * t * (3 - 2 * t))
        column = ell(q, (0, 0.004, 1.12), (0.150 * b.chest + ease_body, 0.108 * b.chest + ease_body + 0.5 * b.belly, 0.34))
        d = smin(d, column + 0.006, 0.05)                           # it hangs from the chest and the shoulder blades, not into the waist
        return smin(d, A.sleeve(q, girth=b.limbs, shoulder=S, broad=b.shoulders) - ease_sleeve, 0.020)

    # ---- what the cloth lies on
    skin = sdf.mesh("cloth.skin", body_f, (0.0, -0.24, 0.58), (0.62, 0.24, 1.64), 0.006 * k, mirror=True)
    sdf.keep_biggest(skin)
    _collider(skin)
    legs = sdf.mesh("cloth.trousers", lambda p: smax(clothes.trousers(p, b, ease=0.009, hem=0.60, waist=1.040), 0.60 - p[..., 2], 0.004),
                    (0.0, -0.24, 0.58), (0.30, 0.24, 1.06), 0.006 * k, mirror=True)
    _collider(legs)

    # ---- the cut: one surface, its ends cut open
    cloth = sdf.mesh("cloth.cut", cut_f, (0.0, -0.30, 0.86), (0.66, 0.30, 1.60), 0.011 * k, mirror=True)
    sdf.keep_biggest(cloth)
    axis = (W - E) / np.linalg.norm(W - E)
    cuff_at = E + (W - E) * cuff
    bm = bmesh.new()
    bm.from_mesh(cloth.data)
    _bisect(bm, (0, 0, hem), (0, 0, -1))
    _bisect(bm, (0, 0.02, neck), (0, -0.28, 1))                     # the neckline, on the neck's column: lower in front
    for sg in (1.0, -1.0):
        _bisect(bm, (cuff_at[0] * sg, cuff_at[1], cuff_at[2]), (axis[0] * sg, axis[1], axis[2]))
    bm.to_mesh(cloth.data)
    bm.free()
    pts = sdf.points_of(cloth)
    q = _mx(pts)
    along = ((q - E) @ axis) / np.linalg.norm(W - E)
    off_arm = np.linalg.norm((q - E) - np.outer((q - E) @ axis, axis), axis=1)
    hem_band = np.clip((hem + band_w - pts[:, 2]) / 0.012, 0, 1)
    cuff_band = np.clip((along - (cuff - band_w / np.linalg.norm(W - E))) / 0.04, 0, 1) * (off_arm < 0.12) * (q[:, 0] > 0.30)
    to_neck = ((neck - pts[:, 2]) + 0.28 * (pts[:, 1] - 0.02)) / np.hypot(1.0, 0.28)
    neck_band = np.clip((0.028 - to_neck) / 0.010, 0, 1) * (pts[:, 2] > 1.40)
    ribbed = np.maximum(np.maximum(hem_band, cuff_band), neck_band)
    draw = np.maximum(np.maximum(hem_band, cuff_band), 0.30 * neck_band)       # how much each band draws in
    rib = cloth.vertex_groups.new(name="rib")
    for i in np.nonzero(draw > 0)[0]:
        rib.add([int(i)], float(draw[i]), "REPLACE")
    up_arm = ((q - S) @ ((E - S) / np.linalg.norm(E - S)))          # along the upper arm from the joint (the armband's place)
    off_up = np.linalg.norm((q - S) - np.outer(up_arm, (E - S) / np.linalg.norm(E - S)), axis=1)
    on_band = (np.abs(up_arm - 0.150) < 0.070) & (off_up < 0.11) & (pts[:, 0] > 0.12)       # (roughly; its edges are cut with planes)

    # ---- hang it
    cm = cloth.modifiers.new("Cloth", "CLOTH")
    cs = cm.settings
    cs.quality, cs.mass = 10, 0.30
    cs.tension_stiffness, cs.compression_stiffness = 14.0, 3.0      # (it resists stretching, hardly being pushed together: folds, not crumples)
    cs.shear_stiffness, cs.bending_stiffness = 5.0, 9.0             # (sweatshirt fleece: thick, soft)
    cs.tension_damping = cs.compression_damping = 8.0
    cs.bending_damping, cs.air_damping = 0.5, 2.0
    cs.vertex_group_shrink = "rib"
    cs.shrink_min, cs.shrink_max = 0.0, 0.15
    cc = cm.collision_settings
    cc.use_collision, cc.distance_min, cc.collision_quality, cc.use_self_collision = True, 0.004, 3, False
    scene.frame_start, scene.frame_end = 1, frames
    cm.point_cache.frame_start, cm.point_cache.frame_end = 1, frames
    for f in range(1, frames + 1):
        scene.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    top = bpy.data.objects.new("top", bpy.data.meshes.new_from_object(cloth.evaluated_get(dg)))
    scene.collection.objects.link(top)
    bpy.data.objects.remove(cloth)
    log(f"CLOTH hoodie hung: {len(pts)} verts, {frames} frames")

    # ---- evened; the yoke flat; the bands proud; the pocket raised
    bm = bmesh.new()
    bm.from_mesh(top.data)
    for _ in range(2):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    yoke = [v for v in bm.verts if v.co.z > 1.345 and abs(v.co.x) < 0.24]
    for n in range(14):
        part = [v for v in yoke if v.co.z > 1.345 + 0.006 * n] if n < 8 else yoke
        bmesh.ops.smooth_vert(bm, verts=part, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    bm.verts.ensure_lookup_table()
    low = min(v.co.z for v in bm.verts) + band_w + 0.025
    high = low + 0.135
    pocket = np.zeros(len(bm.verts))
    for v in bm.verts:
        if v.normal.y < -0.2 and low - 0.01 < v.co.z < high + 0.01:
            inside = min(v.co.z - low, high - v.co.z, 0.070 + 0.36 * (high - v.co.z) - abs(v.co.x))
            pocket[v.index] = float(np.clip(inside / 0.008 + 0.5, 0, 1))
    for v in bm.verts:
        v.co += v.normal * (0.0015 * float(ribbed[v.index]) + 0.0040 * pocket[v.index])
    bm.to_mesh(top.data)
    bm.free()
    hp = sdf.points_of(top)
    n_cloth = len(hp)

    # ---- what lies on it: found on the hung cloth before its ends are closed
    _collider(top)
    dg = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(top, dg)

    def back_at(z):
        hit = tree.ray_cast(Vector((0.0, 1.0, float(z))), Vector((0, -1, 0)))[0]
        return hit.y if hit is not None else 0.11
    back_z = np.linspace(neck - 0.26, neck, 14)
    back_y = np.array([back_at(z) for z in back_z])

    def hood_f(p):
        """A hood lying down: a roll of cloth round the back of the neck (its mouth fallen back), running out before the
        neck's front, and under it a flat flap of doubled cloth down the back, narrowing to the hood's point, its middle
        seam down it."""
        p = np.asarray(p, float)
        x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
        a, c = neck - 0.012, neck - 0.245
        t = np.clip((a - z) / (a - c), 0, 1)
        lie = np.interp(z, back_z, back_y) + 0.013
        flap = smax(smax(x - (0.128 - 0.098 * t ** 1.5), np.abs(y - lie) - 0.013, 0.012), np.maximum(z - a, c - z), 0.02)
        flap = flap + 0.0030 * gauss(x, 0.007) * (y > lie)
        cowl = np.hypot(np.hypot(x, y - 0.020) - 0.090, z - (neck - 0.004)) - 0.021
        return smin(flap, smax(cowl, -(y - 0.012), 0.035), 0.028)

    hood = sdf.mesh("hood", hood_f, (-0.18, -0.04, 1.26), (0.18, 0.30, 1.62), 0.005 * k)
    sdf.keep_biggest(hood)
    build.paint(hood, 0.97, 0.10)

    front = hp[(np.abs(hp[:, 0]) < 0.03) & (hp[:, 1] < 0), 2].max()
    bs = bmesh.new()
    for sg in (1.0, -1.0):                                          # the drawstrings: two cords down the chest, on the cloth
        path = []
        for n in range(15):
            hit = tree.ray_cast(Vector((0.022 * sg + 0.004 * sg * n / 14, -1.0, float(front) - 0.012 - 0.011 * n)), Vector((0, 1, 0)))[0]
            if hit is not None:
                path.append(Vector((hit.x, hit.y - 0.0045, hit.z)))
        rings = []
        for i, c in enumerate(path):
            way = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            u = way.cross(Vector((0, 1, 0))).normalized()
            v = way.cross(u)
            rings.append([bs.verts.new(c + (u * np.cos(t) + v * np.sin(t)) * 0.0030) for t in np.linspace(0, 2 * np.pi, 8, endpoint=False)])
        for r0, r1 in zip(rings, rings[1:]):
            for i in range(8):
                bs.faces.new((r0[i], r0[(i + 1) % 8], r1[(i + 1) % 8], r1[i]))
        bs.faces.new(rings[0][::-1])
        bs.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bs, faces=bs.faces)
    strings = bpy.data.objects.new("strings", bpy.data.meshes.new("strings"))
    bs.to_mesh(strings.data)
    bs.free()
    scene.collection.objects.link(strings)
    build.paint(strings, 0.86, 0.2)

    ba = bmesh.new()                                                # the armband: the sleeve's own cloth there, let out
    ba.from_mesh(top.data)
    ba.verts.ensure_lookup_table()
    bmesh.ops.delete(ba, geom=[f for f in ba.faces if not all(on_band[v.index] for v in f.verts)], context="FACES")
    way = Vector((E - S) / np.linalg.norm(E - S))
    for at, no in ((0.176, way), (0.124, -way)):                    # straight edges (by whole faces they were a saw)
        _bisect(ba, Vector(S) + way * at, no)
    ba.normal_update()
    for v in ba.verts:
        v.co += v.normal * 0.0065
    bmesh.ops.solidify(ba, geom=ba.faces[:], thickness=-0.0035)
    bmesh.ops.recalc_face_normals(ba, faces=ba.faces)
    armband = bpy.data.objects.new("armband", bpy.data.meshes.new("armband"))
    ba.to_mesh(armband.data)
    ba.free()
    scene.collection.objects.link(armband)
    build.paint(armband, 1.0, 0.22)

    # ---- the cloth's ends turned in and closed; painted
    top.modifiers.clear()
    top.vertex_groups.clear()                                       # (the elastic bands' group was the simulation's)
    bm = bmesh.new()
    bm.from_mesh(top.data)
    _close(bm)
    bm.to_mesh(top.data)
    bm.free()
    tp = sdf.points_of(top)

    def spread(values):                                             # (the closing's new vertices: the inside, a shade darker)
        out = np.zeros(len(tp))
        out[:n_cloth] = values
        return out
    shade = np.ones(len(tp)) * 0.55
    ribs = 0.86 + 0.07 * np.sin(np.arctan2(tp[:, 1], tp[:, 0]) * 150)
    arm_ribs = 0.86 + 0.07 * np.sin((_mx(tp) @ np.cross(axis, (0, 1.0, 0))) * 900)
    r, pk = spread(ribbed), spread(pocket)
    cuffs = spread(cuff_band)
    shade[:n_cloth] = 1.0
    shade = np.where(r > 0.5, np.where(cuffs > 0.5, arm_ribs, ribs), shade)
    shade = np.where((pk > 0.15) & (pk < 0.85), 0.66, shade)        # the pocket's stitched edge
    shade = shade * (0.97 + 0.06 * build.noise(tp, 240))
    build.paint(top, np.repeat(np.clip(shade, 0, 1)[:, None], 3, 1), 0.10)
    for obj in (top, hood, strings, armband):
        for poly in obj.data.polygons:
            poly.use_smooth = True
    bpy.data.objects.remove(skin)
    bpy.data.objects.remove(legs)
    scene.frame_set(1)
    return {"top": top, "hood": hood, "strings": strings, "armband": armband}
