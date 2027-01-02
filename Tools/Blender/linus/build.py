"""Builds Linus for the game: Models/Raccoon/raccoon.fbx (the skeleton "Rig" with his takes; the meshes Body, Lids, Eyes, Tag, Whiskers, Fur0…Fur2) and his maps
Textures/Raccoon/raccoon_*.png.

  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/linus/build.py -- <Art root> [draft] [nobake] [notakes] [blend=<file>]

Body   his skin and what he always wears (kerchief, blanket, girths), one map; under the fur it has the coat's own colours
Lids   both eyes' lids on the head, with the shapes Half and Shut (a blink goes through both), Smile (the cheek pushes the lower lid up), Wide; a small map
       of their own, one piece round the eye: shut, the skin is drawn out over the ball to twice its height, and every seam in it would show
Eyes   the balls, each on its own bone, a small map of their own
Tag    the bottle cap on its ring, its origin where it hangs (it swings)
Fur0…2 the coat as cards at three distances; colours on its points, the strands from raccoon_fur.png (tufts.py)"""
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.dirname(HERE), HERE]
import body  # noqa: E402
import fur  # noqa: E402
import gear  # noqa: E402
import parts  # noqa: E402
import rig  # noqa: E402
import stuff  # noqa: E402
import tufts  # noqa: E402
from guards import bake, kit  # noqa: E402
from humanlib import build as hb, sdf  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

S = rig.S
SKIN, KERCHIEF = 8000, 620                                            # triangles


def sculpt(h):
    """The dense skin: finer by the eyes, the nose, the hands."""
    f = body.field(S)
    o = sdf.mesh("skin", f, S.lo, S.hi, h, mirror=S.even)
    me = o.data
    for lvl, rad in ((1, 0.034), (2, 0.026)):
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        X = np.array([q.co[:] for q in bm.verts])
        q = S.to_head(X)
        q[:, 0] = np.abs(q[:, 0])
        near = (np.linalg.norm(q - S.eye_at, axis=1) < rad) | (np.linalg.norm((q - body.NOSE) * (1, 0.55, 1), axis=1) < rad) | ((X[:, 2] < 0.030) & (lvl == 1))
        edges = [e for e in bm.edges if near[e.verts[0].index] and near[e.verts[1].index]]
        bmesh.ops.subdivide_edges(bm, edges=edges, cuts=1, use_grid_fill=True)
        bmesh.ops.triangulate(bm, faces=[p for p in bm.faces if len(p.verts) > 4])
        bm.verts.ensure_lookup_table()
        for a, b in zip(bm.verts, sdf.snap(f, np.array([q.co[:] for q in bm.verts]), h / 2 ** lvl)):
            a.co = b
        bm.to_mesh(me)
        bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.update()
    return o, f


def normals(me):
    n = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("normal", n)
    return n.reshape(-1, 3)


def painted(o):
    """The skin's colours: under the fur the coat's own, darker; bare places dark and leathery, the nose and the lids' rims wet."""
    me = o.data
    v, _ = parts.arrays(me)
    c = fur.Coat(S, v, normals(me))
    col = c.colour(np.random.default_rng(1)).mean(1)
    col = col[:, :3] * (0.20 * col[:, 3:] + (0.55 + 0.35 * np.clip((0.075 - c.nose) / 0.02, 0, 1))[:, None] * (1 - col[:, 3:]))
    bare = np.maximum(c.bare(), c.hand)[:, None]
    nose = np.clip((1.34 - c.pad) / 0.12, 0, 1)[:, None]
    col = col * (1 - bare) + (np.array((0.022, 0.018, 0.017)) * (1 - nose) + np.array((0.0085, 0.0075, 0.0080)) * nose) * bare
    me.color_attributes.new("Col", "FLOAT_COLOR", "POINT").data.foreach_set("color", np.c_[col, np.ones(len(col))].ravel())
    wet = np.clip((1.4 - c.slit) / 0.1, 0, 1) + nose[:, 0] * 0.80
    me.attributes.new("wet", "FLOAT", "POINT").data.foreach_set("value", wet.astype(np.float32))


def skin_low(o):
    """His game skin: triangles held at the face, the ears and the hands; less where the fur covers it."""
    def keep(p):
        q = S.to_head(p)
        q[:, 0] = np.abs(q[:, 0])
        d = body.parts(S, p)
        head = np.clip(1 - d["head"] / 0.01, 0, 1)
        face = head * np.clip((0.01 - q[:, 1]) / 0.03, 0, 1)
        eye = np.exp(-np.maximum(np.linalg.norm(q - S.eye_at, axis=1) - 0.014, 0) / 0.010)
        nose = np.exp(-np.maximum(np.linalg.norm(q - body.NOSE, axis=1) - 0.014, 0) / 0.010)
        hands = np.clip((0.045 - p[:, 2]) / 0.02, 0, 1)
        limbs = np.clip(1 - np.minimum(np.minimum(d["fore"], d["hind"]), d["tail"]) / 0.01, 0, 1)
        return np.maximum.reduce([np.full(len(p), 0.30), 0.40 * limbs, 0.42 * head, 0.50 * face, 0.74 * eye * head, 0.80 * nose * head, 0.66 * hands])
    piece = hb.Piece("skin", "Body", "body", o, SKIN, None, keep=keep)
    lo = hb.lowpoly(piece)
    hb.clean(lo)
    V, F = parts.arrays(lo.data)
    bpy.data.objects.remove(lo)
    return parts.back(V, o.data), F


def laid(V, F):
    """The skin's sheets on the map: the head open along its throat, the trunk along its belly, legs and tail along their inner and lower sides."""
    c = V[F].mean(1)
    d = body.parts(S, c)
    names = ("trunk", "neck", "head", "fore", "hind", "tail")
    label = np.argmin(np.stack([d[k] for k in names], 1), 1)
    label[label == 1] = 0
    h = S.to_head(c)
    h[:, 0] = np.abs(h[:, 0])
    left = c[:, 0] > 0
    small = (c[:, 2] < 0.046) & (label > 2)                             # (fingers and toes)
    e = body.in_ear(S, h)
    ears = (label == 2) & (np.linalg.norm(e * (1, 0.45, 1), axis=1) < 1.12) & (e[:, 2] > -0.45)
    sockets = (label == 2) & (np.linalg.norm(h - S.eye_at, axis=1) < (body.BALL + 0.0014) * S.eye)
    axis = np.array((S.from_head((0, 0.03, -0.012)), (0, -0.165, 0.318), (0, 0.19, 0.328)))
    cut = np.where(label == 0, np.where(c[:, 2] < np.interp(c[:, 1], axis[:, 1], axis[:, 2]), c[:, 0], 1), np.where(h[:, 2] < -0.010, c[:, 0], 1))
    for i, lines in ((3, (S.arms[1][1], S.arms[1][1])), (4, (S.hind, S.hind))):
        q = c * np.where(left, 1, -1)[:, None]
        line = np.array([a[:3] for a in lines[0]])
        x, y = np.interp(-q[:, 2], -line[:, 2], line[:, 0]), np.interp(-q[:, 2], -line[:, 2], line[:, 1])
        cut = np.where(label == i, np.where(q[:, 0] < x - 0.004, q[:, 1] - y + 1e-5, 1), cut)
    cut = np.where(label == 5, np.where(c[:, 2] < np.interp(c[:, 1], np.array(S.tail)[:, 1], np.array(S.tail)[:, 2]), c[:, 0], 1), cut)
    label = label * 2 + (left & (label > 2) & (label < 5))
    label = np.where(ears, 20 + left, np.where(sockets, 22 + left, label))
    return parts.flattened(V, F, np.where(small, 30, label), cut, small | ears | sockets)


def lid_points(rings, **how):
    P = [body.lids(S, rings=rings, **how)[k] for k in range(2)]
    n = len(P[0][0])
    return np.concatenate([P[0][0], P[1][0]]), np.concatenate([P[0][1], P[1][1] + n]), np.concatenate([P[0][2], P[1][2]])


LID_RINGS = 30
SHAPES = {"Half": dict(shut=0.5), "Shut": dict(shut=1.0), "Smile": dict(smile=1.0), "Wide": dict(smile=-1.0)}


def dressed(mats, skin, f):
    """Everything of the Body's map as parts: the skin, the lids, the harness, the kerchief, the cap. Returns press(p), under(p), where the cap hangs."""
    kit.group("Body")
    low = skin_low(skin)
    parts.part(skin, "skin", mats, low, rig.weights, 0.62, uv=laid(*low))
    kit.PARTS[-1].kind = "skin"
    V, F, wet = lid_points(96)
    o = gear.mesh_of("lids", V, F)
    o.data.attributes.new("wet", "FLOAT", "POINT").data.foreach_set("value", wet.astype(np.float32))
    V, F, _ = lid_points(LID_RINGS)
    parts.part(o, "lids", mats, (V, F), "head", 0.10, 0.0012)             # (their own map is made by lid_map: here next to no room)
    kit.PARTS[-1].kind = "lids"
    # the harness
    pad, straps, buckles, press, under = gear.harness(skin)
    worn = lambda p: rig.weights(p, only=("trunk", "neck"))             # (what he wears goes with the trunk, not with the arms; the hind girth and the blanket with his thighs too: as he sits it stays on his belly, and curled or climbing its corners lie on him)
    behind = lambda p: rig.weights(p, only=("trunk", "neck", "hind"))
    *lo, flat = parts.shell(pad, 300, 0.008, 1.0)
    m = pad.modifiers.new("thick", "SOLIDIFY")
    m.thickness, m.offset = 0.008, 1
    m = pad.modifiers.new("s", "SUBSURF")
    m.levels = m.render_levels = 1
    pad.data.polygons.foreach_set("use_smooth", [True] * len(pad.data.polygons))
    parts.part(pad, "wool", mats, lo, behind, 0.8, 0.010, flat)
    for g in straps:
        parts.strap(g, mats, behind if g.name == "girth1" else worn)
    for i, b in enumerate(buckles):
        parts.buckle(*b, mats, behind if i > 1 else worn)
    # the kerchief, hung on him without his arms
    ker, (cap, ring), hug = gear.kerchief(S, body.field(S, False))
    for o in ker:
        if o.name.startswith("Kerchief_roll"):
            P = np.array([v.co[:] for v in o.data.vertices]).reshape(-1, 40, 3)
            parts.wound(P, 34, 8, "red", mats, worn, o, 1.2)
            continue
        flat = None
        if o.name.startswith("Kerchief_knot"):
            lo, reach = parts.fewer(o.data, 220), 0.006
        else:
            o.modifiers.clear()
            gear.smoothed(o)
            o.data.polygons.foreach_set("use_smooth", [True] * len(o.data.polygons))
            (*lo, flat), reach = parts.shell(o, KERCHIEF if o.name == "Kerchief" else 70, 0.0024, 0.5), 0.005
            m = o.modifiers.new("thick", "SOLIDIFY")
            m.thickness, m.offset = 0.0016, 0
        parts.part(o, "red", mats, lo, rig.bib_weights if o.name == "Kerchief" else worn, 1.35, reach, flat)
    cloth = next(o for o in ker if o.name == "Kerchief")
    V = np.array([q.co[:] for q in cloth.data.vertices])
    at = V[np.argmin(V[:, 2])] * 0.42 + V.mean(0) * 0.58 + np.array((0.020, 0, 0.004))
    mend, stitches = gear.patch(cloth, at, body.unit(np.array((0.25, -1, 0.25))), (0.024, 0.020), 24, "Mend")
    parts.part(mend, "wool", mats)
    for o in stitches:
        parts.part(o, "thread", mats)
    # his treasure
    R = np.array([p.co[:3] for p in ring.data.splines[0].points])
    hang = R[np.argmax(R[:, 2])]
    bpy.data.objects.remove(ring)
    parts.rod(R, 0.0011, "steel", mats, "bib", 3, True, 0.0006)
    kit.PARTS[-1].kind = "tag"
    lo = parts.fewer(cap.data, 150)
    parts.part(cap, "tin", mats, lo, "bib", 2.2, 0.0012)
    kit.PARTS[-1].kind = "tag"
    both = lambda p: np.maximum(press(p), hug(p))
    v, tri = parts.arrays(skin.data)
    V, F, C = fur.plush(S, f, v, tri, normals(skin.data), under)
    o = gear.mesh_of("plush", V, F)
    o.data.color_attributes.new("Col", "FLOAT_COLOR", "POINT").data.foreach_set("color", np.c_[C, np.ones(len(C))].ravel())
    parts.part(o, "plush", mats)
    V, F, C = fur.plush(S, f, v, tri, normals(skin.data))              # (and the whole of it, for the skin on its own: `bare`)
    o = gear.mesh_of("whole", V, F)
    o.data.color_attributes.new("Col", "FLOAT_COLOR", "POINT").data.foreach_set("color", np.c_[C, np.ones(len(C))].ravel())
    o.data.materials.append(mats["plush"])
    o.hide_render = True
    print("PLUSH", len(F), "triangles")
    return both, under, hang


def finer(o, ps, part_of):
    """The face's and the hands' share of the map: parts of their own for the unwrap, the same skin."""
    import copy
    v, _ = parts.arrays(o.data)
    i = next(k for k, p in enumerate(ps) if getattr(p, "kind", "") == "skin")
    q = S.to_head(v)
    face = (part_of == i) & (q[:, 1] < -0.020) & (body.head_field(S, v) < 0.012)
    hands = (part_of == i) & (v[:, 2] < 0.040) & ~face
    for mask, texel in ((face, 1.7), (hands, 1.25)):
        p = copy.copy(ps[i])
        p.texel = texel
        ps.append(p)
        part_of[mask] = len(ps) - 1


def cut(o, ps, part_of, kind, name):
    """The faces of some parts as an object of their own, their points in the same order, their place on the map kept; and whose part each point left is."""
    me = o.data
    chosen = np.array([getattr(p, "kind", "") == kind for p in ps])[part_of]
    V = np.array([v.co[:] for v in me.vertices])
    F = np.array([p.vertices[:] for p in me.polygons])
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers["UV"].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 3, 2)
    mine = chosen[F[:, 0]]
    ids = np.nonzero(chosen)[0]
    new = np.full(len(V), -1)
    new[ids] = np.arange(len(ids))
    n = bpy.data.meshes.new(name)
    n.from_pydata(V[ids].tolist(), [], new[F[mine]].tolist())
    n.uv_layers.new(name="UV").data.foreach_set("uv", uv[mine].ravel())
    n.polygons.foreach_set("use_smooth", [True] * len(n.polygons))
    n.set_sharp_from_angle(angle=math.radians(48))
    made = bpy.data.objects.new(name, n)
    bpy.context.scene.collection.objects.link(made)
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in ids], context="VERTS")
    bm.to_mesh(me)
    bm.free()
    return made, part_of[~chosen]


def bare():
    """The skin and its whole short coat as one dense object, nothing worn."""
    skin = next(p.hi for p in kit.PARTS if getattr(p, "kind", "") == "skin")
    o = skin.copy()
    o.data = skin.data.copy()
    bpy.context.scene.collection.objects.link(o)
    coat = bpy.data.objects["whole"]
    coat.hide_render = False
    bpy.ops.object.select_all(action="DESELECT")
    for x in (o, coat):
        x.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.join()
    o.name = "Bare"
    return o


def under_clothes(o, ps, part_of, own, size, path, draft):
    """The skin's share of the maps baked again with nothing worn: from the worn one a ray to the skin under a strap met the strap's dark inside, and as he
    sat down it came out beside it. Shaded by both: half by what he wears."""
    worn = {k: pixels(os.path.join(path, f"raccoon_{k}.png")) for k in ("base", "normal", "mask")}
    bake.bake(o, ps, part_of, own, size, path, "raccoon_bare", draft)
    skin = np.array([getattr(ps[part_of[p.vertices[0]]], "kind", "") == "skin" for p in o.data.polygons])
    face = bake._drawn(o, size)
    mine, known = (face >= 0) & skin[face], face >= 0
    for _ in range(12):                                                 # (and the margin round its islands)
        for shift, axis in ((1, 0), (-1, 0), (1, 1), (-1, 1)):
            new = ~known & np.roll(known, shift, axis)
            mine = np.where(new, np.roll(mine, shift, axis), mine)
            known |= new
    for k, a in worn.items():
        file = os.path.join(path, f"raccoon_bare_{k}.png")
        b = pixels(file)
        os.remove(file)
        if k == "mask":
            b[..., 1] = 0.5 * (a[..., 1] + b[..., 1])
        img = bpy.data.images.new(f"worn_{k}", size, size, alpha=k == "mask")
        img.colorspace_settings.name, img.alpha_mode = "Non-Color", "CHANNEL_PACKED"
        img.pixels.foreach_set(np.where(mine[..., None], b, a).astype(np.float32).ravel())
        img.filepath_raw, img.file_format = os.path.join(path, f"raccoon_{k}.png"), "PNG"
        img.save()


def pixels(file):
    img = bpy.data.images.load(file, check_existing=False)
    img.colorspace_settings.name, img.alpha_mode = "Non-Color", "CHANNEL_PACKED"
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32)
    img.pixels.foreach_get(a)
    a = a.reshape(img.size[1], img.size[0], 4)
    bpy.data.images.remove(img)
    return a


def eyes(path, size=512):
    """Both balls as far back as the lids hide, their picture laid round where they look; (the object, the picture)."""
    far, rows, seg = math.radians(118), 11, 22
    V, F, U, who = [], [], [], []
    for c, r, l in body.eyes(S):
        up = body.unit(np.array((0, 0, 1.0)) - l * l[2])
        side = np.cross(up, l)
        k0 = len(V)
        V.append(c + l * r)
        U.append((0.5, 0.5))
        for i in range(1, rows + 1):
            a = far * (i / rows) ** 0.9
            for j in range(seg):
                b = 2 * math.pi * j / seg
                d = side * math.cos(b) + up * math.sin(b)
                V.append(c + (l * math.cos(a) + d * math.sin(a)) * r)
                U.append((0.5 + 0.49 * a / far * math.cos(b), 0.5 + 0.49 * a / far * math.sin(b)))
        ring = lambda i, j: k0 + 1 + (i - 1) * seg + j % seg
        F += [(k0, ring(1, j), ring(1, j + 1)) for j in range(seg)]
        F += [t for i in range(1, rows) for j in range(seg) for t in ((ring(i, j), ring(i + 1, j), ring(i + 1, j + 1)), (ring(i, j), ring(i + 1, j + 1), ring(i, j + 1)))]
        who += [len(V) - k0]
    V = np.array(V)
    f = F[0]
    if np.cross(V[f[1]] - V[f[0]], V[f[2]] - V[f[0]]) @ body.eyes(S)[0][2] < 0:
        F = [t[::-1] for t in F]
    o = gear.mesh_of("Eyes", V, F)
    L = np.array([l.vertex_index for l in o.data.loops])
    o.data.uv_layers.new(name="UV").data.foreach_set("uv", np.array(U)[L].ravel())
    o["first"] = who[0]
    y, x = np.mgrid[0:size, 0:size]
    x, y = (x + 0.5) / size - 0.5, (y + 0.5) / size - 0.5
    an, az = np.degrees(np.hypot(x, y) / 0.49 * far), np.arctan2(x, y)
    st = fur.step
    low = -np.sin(np.radians(np.minimum(an, 90))) * np.cos(az) / 0.62
    fib = 0.82 + 0.18 * np.sin(az * 37 + np.sin(az * 5) * 2) * np.sin(az * 23 + 1)
    iris = np.array((0.125, 0.0490, 0.0190)) * (0.34 + 1.15 * st(low, -0.7, 0.8))[..., None] * fib[..., None]
    col = iris * (st(an, 25, 39) * (1 - st(an, 48, 56)))[..., None] + np.array((0.0035, 0.0022, 0.0018))
    white = st(an, 58, 65)[..., None]
    col = col * (1 - white) + np.array((0.045, 0.032, 0.026)) * white
    saved("raccoon_eyes_glow", col[::2, ::2], path)        # (what they give back in the dark: the brown, never the glint)
    # the glint that makes them alive, painted: a lamp's own on a ball this wet is half a millimetre, less than a pixel from a step away
    glint = lambda a, z, r: 1 - st(np.hypot(np.degrees(x / 0.49 * far) - a, np.degrees(y / 0.49 * far) - z), 0.55 * r, r)
    col += (glint(-9, 19, 8.5)[..., None] * 0.62 + glint(13, -20, 6.5)[..., None] * 0.07) * np.array((1.0, 0.97, 0.92))
    saved("raccoon_eyes_base", col, path)
    return o


LID_ROWS = np.r_[0, 0.1, 0.2, 0.3 + 0.7 * (np.array((0.035, 0.10, 0.20, 0.30, 0.40, 0.60, 0.85, 1.10)) - 0.035) / 1.065]    # (where on their map: the rim's three, then the skin by its breadth — body.lids' steps)


def lids_laid(o):
    """The lids on their own map: round the eye along it, from the rim out up it. No edge of them is hard: the open lid's fold would stay a crack in the shut one."""
    me, n = o.data, len(LID_ROWS)
    me.set_sharp_from_angle(angle=math.pi)
    ids = np.empty(len(me.loops), int)
    me.loops.foreach_get("vertex_index", ids)
    ids = ids.reshape(-1, 3)
    u = ids // n % LID_RINGS / LID_RINGS
    u = u + ((u.max(1, keepdims=True) > 0.5) & (u == 0))                # (the last piece closes the ring)
    me.uv_layers["UV"].data.foreach_set("uv", np.stack([u, LID_ROWS[ids % n]], -1).ravel())


LID_LINE, LID_LIGHT = 0.39, np.array((0.030, 0.024, 0.020))         # the light plush along the upper lid's edge: where on the map (just under the fur of an open eye), its colour


def lid_map(path, w=512, h=128):
    """The lids' pictures: a wet dark rim, then short plush. What an open eye keeps under the fur lies over the ball once it is shut: smooth, turned up to the lamp
    and with the shine every surface has, it was a grey button in the black mask, so it is darker and shines less, until in the game it is near the fur's
    shade and never lighter (much darker, it is an open black eye); along the edge of the upper lid the plush is lighter, the line of a sleeping eye."""
    v, st, g = (np.arange(h) + 0.5)[:, None] / h, fur.step, np.random.default_rng(7)
    f = np.hypot(np.fft.fftfreq(w)[None] * 0.5, np.fft.fftfreq(h)[:, None] * 6)
    hairs = np.fft.ifft2(np.fft.fft2(g.normal(size=(h, w))) * np.exp(-2 * (math.pi * f) ** 2)).real
    hairs *= st(v, 0.30, 0.42) / hairs.std()
    skin = np.array((0.0078, 0.0062, 0.0055)) * (1 - st(v, 0.55, 0.95))[..., None] + np.array((0.0066, 0.0052, 0.0047)) * st(v, 0.55, 0.95)[..., None]
    skin = skin * np.clip(1 + 0.12 * hairs, 0.35, 1.9)[..., None]
    over, arc = st(v, 0.38, 0.47)[..., None], np.sin(2 * math.pi * (np.arange(w) + 0.5) / w).clip(0)[None]
    edge = (np.exp(-((v - LID_LINE) / 0.040) ** 2) * arc * np.clip(1 + 0.15 * hairs, 0.2, 1.8))[..., None]
    skin = skin * (1 - 0.40 * over) * np.clip(1 + 0.35 * hairs, 0.3, 2)[..., None] ** over + LID_LIGHT * edge
    rim = (1 - st(v, 0.31, 0.38))[..., None]
    saved("raccoon_lids_base", skin * (1 - rim) + np.array((0.0060, 0.0048, 0.0043)) * rim, path)
    d = np.stack([-(np.roll(hairs, -1, 1) - np.roll(hairs, 1, 1)), -np.gradient(hairs, axis=0), np.full((h, w), 20.0)], -1)
    saved("raccoon_lids_normal", d / np.linalg.norm(d, axis=-1, keepdims=True) * 0.5 + 0.5, path, data=True)
    smooth = np.broadcast_to(0.02 + 0.70 * rim, (h, w, 1))      # (plush has no shine: on a skin this dark the least is greyer than the skin)
    dull = np.broadcast_to(over * (1 - edge.clip(0, 1)), (h, w, 1))     # (partly a metal of its own dark colour: less shine than a plain surface; and less of the room's light)
    saved("raccoon_lids_mask", np.concatenate([0.42 * dull, 1 - 0.2 * dull, np.zeros((h, w, 1)), smooth], -1), path, data=True)


def saved(name, col, path, data=False):
    """A picture of linear colours (`data`: of numbers, as they are; with a fourth of them, its alpha)."""
    h, w, n = col.shape
    if not data:
        col = np.where(col <= 0.0031308, col * 12.92, 1.055 * np.maximum(col, 1e-6) ** (1 / 2.4) - 0.055)
    img = bpy.data.images.new(name, w, h, alpha=n == 4)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    img.pixels.foreach_set((col if n == 4 else np.concatenate([col, np.ones((h, w, 1))], -1)).astype(np.float32).ravel())
    img.filepath_raw, img.file_format = os.path.join(path, name + ".png"), "PNG"
    os.makedirs(path, exist_ok=True)
    img.save()
    return img


def carded(name, V, F, U, K, N):
    """A mesh of cards for the game's hair shader: their pictures' place, what each point is of its card, its normal."""
    o = gear.mesh_of(name, V, F)
    me = o.data
    L = np.empty(len(me.loops), int)
    me.loops.foreach_get("vertex_index", L)
    me.uv_layers.new(name="UV").data.foreach_set("uv", U[L].ravel())
    me.uv_layers.new(name="Card").data.foreach_set("uv", K[L].ravel())
    me.normals_split_custom_set_from_vertices(N.tolist())
    print(f"MESH {name} {len(F) * 2} triangles {len(V)} points")
    return o


def coat(f, skin, press, under, level):
    """One distance's fur: (its mesh, each point's root on the skin); it is bound once the game's skin is made (`lying`)."""
    v, tri = parts.arrays(skin.data)
    V, F, U, C, M, root, K = fur.grown(S, f, v, tri, normals(skin.data), press=press, under=under, level=level)
    o = carded(f"Fur{level}", V, F, U, K, M)
    o.data.color_attributes.new("Col", "FLOAT_COLOR", "POINT").data.foreach_set("color", C.astype(np.float32).ravel())
    return o, root


APART = 0.25                                                           # how far from its root's binding a lock's points may go (a share of the weights)


def lying(x, root, o, skin):
    """{bone: (N,)} for the points of a coat `x`: each goes as the place of the game's own skin under it does (`skin`: which points of the body `o` are the skin's),
    but not far from the way its root goes. Bound by the root alone a lock stays straight while the skin bends under it: it sank into a bent knee and only its dark
    tip came out; by the skin alone it is drawn out with it, as he leaps into a grate to several times its length."""
    V = np.array([v.co[:] for v in o.data.vertices])
    F = np.array([p.vertices[:] for p in o.data.polygons])
    F = F[skin[F[:, 0]]]
    W = np.zeros((len(V), len(o.vertex_groups)))
    for v in o.data.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    top = BVHTree.FromPolygons(V.tolist(), F.tolist())

    def at(points):
        found = [top.find_nearest(Vector(p)) for p in points]
        q, face = np.array([h[0][:] for h in found]), F[[h[2] for h in found]]
        a, b, c = (V[face[:, k]] for k in range(3))
        n = np.cross(b - a, c - a)
        share = np.stack([(np.cross(d - e, q - e) * n).sum(1) for d, e in ((c, b), (a, c), (b, a))], 1)
        share = np.clip(share / (n * n).sum(1, keepdims=True), 0, 1)
        return (W[face] * (share / share.sum(1, keepdims=True))[..., None]).sum(1)
    w, its = at([v.co for v in x.data.vertices]), at(root)
    apart = 0.5 * np.abs(w - its).sum(1, keepdims=True)
    w = its + (w - its) * np.minimum(1, APART / np.maximum(apart, 1e-6))
    w = np.where(w >= np.sort(w, 1)[:, -4:-3], w, 0)                   # (the four strongest of each point)
    w /= w.sum(1, keepdims=True)
    return {g.name: w[:, g.index] for g in o.vertex_groups}


def whiskers():
    V, F, U, K, D, root = fur.whisker_cards(S)
    return carded("Whiskers", V, F, U, K, D), root                     # (its normals are the way each runs: the shader turns them to the eye by it)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    root, t, draft = args[0], time.time(), "draft" in args
    say = lambda what: print(f"{what} {time.time() - t:.0f} s", flush=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    textures = os.path.join(root, "Textures", "Raccoon")
    mats = stuff.all_()
    tufts.save(textures)
    skin, f = sculpt(0.0060 if draft else 0.0045)
    painted(skin)
    say("SCULPT")
    press, under, hang = dressed(mats, skin, f)
    say("DRESSED")
    r = rig.skeleton()
    furs = [coat(f, skin, press, under, k) for k in range(1 if draft else 3)] + [whiskers()]
    say("FUR")
    for o, _ in furs:
        o.hide_render = True
    o, ps, part_of, uvs = bake.join("Body")
    own = bare()
    dense = bake.dense("Body")
    size = 1024 if draft else 2048
    finer(o, ps, part_of)
    bake.unwrap(o, ps, part_of, uvs, size, [])
    say("UNWRAPPED")
    if "nobake" not in args:
        own.hide_render = True
        bake.bake(o, ps, part_of, dense, size, textures, "raccoon", draft)
        own.hide_render, dense.hide_render = False, True
        under_clothes(o, ps, part_of, own, size, textures, draft)
        say("BAKED")
    bpy.data.objects.remove(dense)
    bpy.data.objects.remove(own)
    bake.weigh(o, ps, part_of)
    lids, part_of = cut(o, ps, part_of, "lids", "Lids")
    lids_laid(lids)
    lid_map(textures)
    tag, part_of = cut(o, ps, part_of, "tag", "Tag")
    lids.shape_key_add(name="Basis")
    for name, how in SHAPES.items():
        P = lid_points(LID_RINGS, **how)[0]
        k = lids.shape_key_add(name=name)
        k.data.foreach_set("co", P.ravel())
    g = lids.vertex_groups.new(name="head")
    g.add(range(len(lids.data.vertices)), 1.0, "REPLACE")
    tag.data.transform(Matrix.Translation(tuple(-hang)))
    tag.location = tuple(hang)
    balls = eyes(textures)
    for n, ids in (("L", range(balls["first"])), ("R", range(balls["first"], len(balls.data.vertices)))):
        balls.vertex_groups.new(name=f"eye.{n}").add(ids, 1.0, "REPLACE")
    for x in (o, lids, balls):
        x.parent = r
        x.modifiers.new("Rig", "ARMATURE").object = r
        print("MESH", x.name, sum(len(p.vertices) - 2 for p in x.data.polygons), "triangles", len(x.data.vertices), "points")
    skin = np.array([getattr(p, "kind", "") == "skin" for p in ps])[part_of]
    for x, roots in furs:
        rig.bound(x, rig.weights(roots) if x.name == "Whiskers" else lying(x, roots, o, skin), r)
        x.hide_render = False
    print("MESH Tag", len(tag.data.polygons), "triangles")
    say("BOUND")
    if "notakes" not in args:
        import takes
        rig.animate(r, takes.TAKES)
    blend = next((a[6:] for a in args if a.startswith("blend=")), None)
    if blend:
        bpy.ops.wm.save_as_mainfile(filepath=blend)
    export(os.path.join(root, "Models", "Raccoon", "raccoon.fbx"), [r, o, lids, balls, tag, *[x for x, _ in furs]])
    say("DONE")


def export(path, objects):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.hide_render = False
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=False, add_leaf_bones=False,
                             use_armature_deform_only=False, colors_type="SRGB", bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    print("exported", path)


if __name__ == "__main__":
    main()
