"""The hospital's door-and-a-half (prefab Level/ClinicDoor) made the way a game asset is made: every piece at its real
size in the game, the hardware part of the leaf it rides on, one unwrap for the whole door and one set of pictures
baked over it — laminate, beech lipping, stainless steel, powder-coated frame, rubber seal and the glass in ONE
material. The prefab builder places the pieces as they are (no stretching: AssetBuilder.BuildHingedDoor, DoorKind.Clinic).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/clinic_door.py -- Assets/_Game/Art/Models
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <root>/Level/clinic_door.fbx --shading

What the real thing is (an HPL-faced hospital door in a pressed-steel frame), and what reads from 3-5 m:
  - the leaf: 46 mm, high-pressure laminate faces in a pale washable blue-grey, solid beech lipping on its edges (a warm
    line when the door stands open), the edges rounded a few millimetres;
  - a tall vision panel in a stainless bead that lines the cut-out through the leaf, the glass set in its middle;
  - stainless kick plates 300 mm on both faces and a protection band at bed height (trolleys and beds bump the door),
    each screwed on (the screws are in the baked normals);
  - safety "return" levers on round roses (the lever's end turns back to the leaf: nothing catches a sleeve);
  - three stainless butt hinges whose knuckles stand out of the hinged edge;
  - the frame: pressed steel lining the opening, powder-coated, a stop behind the leaves and a dark rubber seal in it —
    the dark line round the shut leaves.

The pieces (one FBX, clinic_door.fbx; the builder takes them apart):
  Frame       the frame, the stop and the seal (origin: the door's on the floor in the middle of the wall)
  BodyDoor0   the main leaf with its levers and hinges     EyeDoor0  its glass (a part of its own: it casts no shadow)
  BodyDoor1   the narrow leaf with its hinges              EyeDoor1  its glass
Each leaf is modelled as it hangs on the -X jamb of Unity (Blender +X: the import mirrors X), its origin at its
bottom in the middle of its thickness; the builder mirrors the narrow one onto the other jamb.

Two unwraps: UV0 "Mat" for the materials' pictures (a leaf's two faces share their texels, mirrored: the same laminate
either side), UV1 "Shape" unique for the shape's maps (shared texels would flip their normals and double their shadows).
Pictures (2048):
  <root>/../Textures/Baked/clinic_door_albedo.png   colour (sRGB)
  <root>/../Textures/Baked/clinic_door_mask.png     R metal, G occlusion, A smoothness (Stealth/Surface's mask)
  <root>/../Textures/Baked/clinic_door_normal.png   the materials' own grain (tangent space of UV0, OpenGL)
  <root>/../Textures/Shapes/clinic_door_n.png, _m.png   the shape's maps (shapebake: rounded edges, screws,
                                                    occlusion, edges and cavities for the wear) over UV1
The materials are read from the game's own surfaces (Art/Textures/Surfaces) with their tints in the game (the same in every wear set):
the baked door shows what the separate materials showed.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODELS = os.path.abspath(argv[0] if argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models"))
SURFACES_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Textures", "Surfaces")
NAME = "clinic_door"
SIZE = int(os.environ.get("BAKE_SIZE", "2048"))

# --- the game's numbers (LevelMetrics, DoorRules, AssetBuilder.BuildHingedDoor): the door is made at its real size
CLEAR = 1.8 - 0.2            # LevelMetrics.ClearWidth(DoorWidth)
LINING = 0.05                # DoorRules.Lining
WALL = 0.3                   # LevelMetrics.WallThickness
HEIGHT = 2.3                 # LevelMetrics.DoorHeight
T = 0.046                    # DoorRules.Thickness(Clinic)
GAP = 0.003                  # the gap between a leaf and its jamb
SPAN = CLEAR - 2 * LINING
# DoorRules.Leaves in the game's float32 (1.5 * 0.63 * 100 there is 94.49999: the main leaf is 0.94, not 0.95)
_f = np.float32
MAIN = float(np.round(((_f(1.8) - _f(0.2)) - _f(2) * _f(LINING)) * _f(0.63) * _f(100))) / 100
SECOND = round(SPAN - MAIN, 4)
LEAF_H = HEIGHT - LINING - 0.012
HINGE_Z = WALL / 2 - 0.012   # the hinges' pivot, Unity z: the leaf from HINGE_Z - T to HINGE_Z
LEAF_Z = HINGE_Z - T / 2     # the leaf's middle, Unity z

# surface -> (the game's texture folder, metres its tile covers, the tint (every wear set's), gamma)
SURFACES = {
    "laminate": ("laminate", 0.8, (0.838, 0.953, 1.0)),
    "lipping": ("oak", 1.1, (0.86, 0.68, 0.48)),          # beech: paler and warmer than the oak doors' stain
    "steel": ("steel", 0.6, (0.642, 0.665, 0.700)),
    "powdercoat": ("powdercoat", 0.6, (1.0, 1.023, 1.023)),
    "rubber": ("rubber", 0.25, (0.100, 0.100, 0.112)),
    "glass": ("plastic", 0.9, (0.957, 0.994, 1.012)),
}
ORDER = list(SURFACES)
CORE = -1                    # a leaf's core: laminate on its faces, lipping on its edges (by the face's normal)



# --------------------------------------------------------------------------- the pieces


def screws(points, y, r=0.0035, h=0.0009):
    """Countersunk screw heads for the bake only, at (x, z) on both faces of a plate whose faces are at y = -y and +y."""
    return shapebake.rivets([(x, -y, z) for x, z in points], "-Y", r=r, h=h) + shapebake.rivets([(x, y, z) for x, z in points], "Y", r=r, h=h)


def mitre(bm, corner_x, corner_z):
    """Cuts a U round the opening at its two head corners on 45 degrees (as a pressed frame is mitred there): three straight
    pieces, each an island of its own in the unwrap (a U's island packs round an empty middle)."""
    for side in (-1, 1):
        res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(side * corner_x, 0, corner_z),
                                     plane_no=(1, 0, -side))
        cut = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
        bmesh.ops.split_edges(bm, edges=cut)
    return bm


def frame():
    """The frame, its stop and seal, as [(bmesh, surface)] in the door's space (Blender: x mirrored, -y the +Z face)."""
    depth = WALL + 0.01
    out = []
    # the lining: one pressed U round the opening (no two boxes meeting face to face at the head's corners)
    shell = s.rbox((CLEAR, depth, HEIGHT), (0, 0, HEIGHT / 2), r=0.004, seg=2)
    top = HEIGHT - LINING
    shell = s.boolean(shell, s.rbox((CLEAR - 2 * LINING, depth * 2, top + 0.1), (0, 0, top / 2 - 0.05), r=0.0, seg=1))
    # (its faces against the wall's ends, the lintel and the floor are never seen: no texels for them)
    gone = [f for f in shell.faces if (abs(f.normal.x) > 0.9 and abs(abs(f.calc_center_median().x) - CLEAR / 2) < 1e-3)
            or (f.normal.z > 0.9 and abs(f.calc_center_median().z - HEIGHT) < 1e-3) or (f.normal.z < -0.9 and f.calc_center_median().z < 1e-3)]
    bmesh.ops.delete(shell, geom=gone, context="FACES")
    out.append((mitre(shell, CLEAR / 2 - LINING, HEIGHT - LINING), "powdercoat"))
    # the stop behind the shut leaves, all round the opening (Unity z from 0.058 to 0.084): 15 mm into it
    z0, z1 = HINGE_Z - T - 0.034, HINGE_Z - T - 0.008
    inner_w, inner_h = CLEAR - 2 * LINING, HEIGHT - LINING
    stop_y = -(z0 + z1) / 2
    stop = s.rbox((inner_w + 0.01, z1 - z0, inner_h + 0.005), (0, stop_y, (inner_h + 0.005) / 2), r=0.003, seg=1)
    stop = s.boolean(stop, s.rbox((inner_w - 0.03, 0.1, inner_h - 0.015 + 0.1), (0, stop_y, (inner_h - 0.015) / 2 - 0.05), r=0.0, seg=1))
    out.append((mitre(stop, CLEAR / 2 - LINING, HEIGHT - LINING), "powdercoat"))
    # the seal: a dark rubber bead in the corner of the stop and the lining, standing 5 mm towards the leaf
    seal_y = -(z1 + 0.0035)
    seal = s.rbox((inner_w + 0.004, 0.008, inner_h + 0.002), (0, seal_y, (inner_h + 0.002) / 2), r=0.002, seg=1)
    seal = s.boolean(seal, s.rbox((inner_w - 0.016, 0.1, inner_h - 0.008 + 0.1), (0, seal_y, (inner_h - 0.008) / 2 - 0.05), r=0.0, seg=1))
    out.append((mitre(seal, CLEAR / 2 - LINING, HEIGHT - LINING), "rubber"))
    return out


def lever(x, z, side):
    """A return lever on its rose at (x, z) of the face on `side` (-1 the -Y face, Unity +Z), pointing +X."""
    f = T / 2
    rose = s.rcyl(0.026, 0.011, (x, side * (f + 0.0045), z), axis="Y", seg=24, r=0.003, bevel_seg=2)
    neck = s.rcyl(0.0105, 0.04, (x, side * (f + 0.025), z), axis="Y", seg=14, r=0.002, bevel_seg=1)
    pts = [(x, side * (f + 0.03), z), (x, side * (f + 0.056), z), (x + 0.022, side * (f + 0.066), z - 0.001),
           (x + 0.112, side * (f + 0.066), z - 0.004), (x + 0.132, side * (f + 0.054), z - 0.005), (x + 0.136, side * (f + 0.034), z - 0.005)]
    bar = s.tube(pts, 0.0095, res=3, segments_per=6)
    return [(rose, "steel"), (neck, "steel"), (bar, "steel")]


def hinge(x, z):
    """A butt hinge's knuckle at the leaf's hinged edge (x), its middle at z, on the -Y face's corner: one turned piece
    with its pin caps (where its three knuckles meet: in the bake — hinge_lines)."""
    y = -T / 2
    profile = [(0.0, -0.058), (0.0045, -0.0575), (0.0062, -0.0555), (0.0062, -0.0505), (0.0085, -0.05), (0.0085, 0.05),
               (0.0062, 0.0505), (0.0062, 0.0555), (0.0045, 0.0575), (0.0, 0.058)]
    knuckle = s.lathe(profile, seg=16, axis="Z", loc=(x, y, z))
    return [(knuckle, "steel")]


def hinge_lines(x, z):
    """The joints between a hinge's knuckles, for the bake only: two thin rings a hair proud of the knuckle."""
    return [s.rcyl(0.0087, 0.0014, (x, -T / 2, z + dz), axis="Z", seg=16, r=0.0003, bevel_seg=1) for dz in (-0.0167, 0.0167)]


def leaf(w, hardware):
    """A leaf w wide as it hangs (the gaps off), at its own origin: ([(bmesh, surface)] of the body, of the glass, the
    screws for the bake)."""
    W, Hh = w - 2 * GAP, LEAF_H
    body, glass, detail = [], [], []
    sw, sh, sz = (0.18 if hardware else 0.12), 0.62, 1.5 * Hh / 2.24
    bead = 0.025
    core = s.rbox((W, T, Hh), (0, 0, Hh / 2), r=0.004, seg=3)
    # (the core is cut a little wider than the bead's opening: its cut faces stay hidden inside the bead)
    core = s.boolean(core, s.rbox((sw + 0.012, T * 3, sh + 0.012), (0, 0, sz), r=0.0, seg=1))
    body.append((core, CORE))
    # the bead: one stainless frame through the leaf, lining the cut and lapping both faces
    rim = s.rbox((sw + 2 * bead, T + 0.008, sh + 2 * bead), (0, 0, sz), r=0.003, seg=2)
    rim = s.boolean(rim, s.rbox((sw, T * 3, sh), (0, 0, sz), r=0.0, seg=1))
    s.bevel_edges(rim, 0.0015, seg=1, angle=50)
    body.append((rim, "steel"))
    glass.append((s.rbox((sw + 0.012, 0.0064, sh + 0.012), (0, 0, sz), r=0.001, seg=1), "glass"))
    # the kick plates and the band at bed height, sheet a few millimetres proud of both faces, screwed on
    for side in (-1, 1):
        y = side * (T / 2 + 0.0014)
        body.append((s.rbox((W - 0.04, 0.0036, 0.3), (0, y, 0.165), r=0.0016, seg=1), "steel"))
        body.append((s.rbox((W - 0.04, 0.0036, 0.07), (0, y, 0.72), r=0.0016, seg=1), "steel"))
    xs = [-(W / 2 - 0.035), 0.0, W / 2 - 0.035]
    detail += screws([(x, z) for x in xs for z in (0.035, 0.295)], T / 2 + 0.0032)
    detail += screws([(x, 0.72) for x in (xs[0], xs[2])], T / 2 + 0.0032)
    if hardware:
        lx = -(W / 2 - 0.075) - GAP                     # the handle's spindle, 75 mm in from the free edge (Blender -X)
        lz = 1.0 - 0.008                                 # 1 m off the floor (the leaf hangs 8 mm up)
        for side in (-1, 1):
            body += lever(lx, lz, side)
        detail += screws([(lx + dx, lz + dz) for dx, dz in ((0, 0.017), (0, -0.017))], T / 2 + 0.009, r=0.0025, h=0.0007)
    hx = W / 2 + GAP                                     # the knuckles' axis: on the jamb's face, just past the leaf
    for z in (0.242, Hh / 2, Hh - 0.258):
        body += hinge(hx, z)
        detail += hinge_lines(hx, z)
    return body, glass, detail


# --------------------------------------------------------------------------- objects


def make(name, items, offset=(0, 0, 0)):
    """One object of the pieces, each face knowing its surface (face attribute "surf": an index into ORDER)."""
    objs = []
    for bm, surf in items:
        # (a tube or a boolean leaves its rings unwelded: every face an island of its own in the unwrap)
        if surf not in ("powdercoat", "rubber"):        # (the frame's mitres are cut apart on purpose)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        objs.append((s.part("_p", [bm]), surf))
    # apply the modifiers (Weighted Normal) and tag the faces
    dg = bpy.context.evaluated_depsgraph_get()
    finals = []
    for o, surf in objs:
        me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
        old = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.meshes.remove(old)
        att = me.attributes.new("surf", "INT", "FACE")
        vals = []
        for p in me.polygons:
            if surf == CORE:
                vals.append(ORDER.index("laminate") if abs(p.normal.y) > 0.7 else ORDER.index("lipping"))
            else:
                vals.append(ORDER.index(surf))
        att.data.foreach_set("value", vals)
        ob = bpy.data.objects.new("_p", me)
        bpy.context.scene.collection.objects.link(ob)
        finals.append(ob)
    bpy.ops.object.select_all(action="DESELECT")
    for o in finals:
        o.select_set(True)
    bpy.context.view_layer.objects.active = finals[0]
    if len(finals) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    ob.data.name = name
    ob.location = offset
    ob.data.uv_layers[0].name = "UVMap"                  # (the metres set the surfaces tile by)
    bpy.context.view_layer.update()
    return ob


def build():
    s.clear_scene()
    fr = frame()
    main_body, main_glass, main_detail = leaf(MAIN, True)
    second_body, second_glass, second_detail = leaf(SECOND, False)
    # (each piece alone first: meshfix pulls loose bits to their own piece, never a leaf's to the frame)
    groups = [("Frame", fr, (0, 0, 0)), ("BodyDoor0", main_body, (3, 0, 0)), ("EyeDoor0", main_glass, (3, 0, 0)),
              ("BodyDoor1", second_body, (5, 0, 0)), ("EyeDoor1", second_glass, (5, 0, 0))]
    objs = []
    for name, items, off in groups:
        o = make(name, items, off)
        objs.append(o)
    for pair in (["Frame"], ["BodyDoor0", "EyeDoor0"], ["BodyDoor1", "EyeDoor1"]):
        meshfix.fix_objects([o for o in objs if o.name in pair], floor=False, name=NAME + "/" + pair[0])
    # the screws, in the leaves' places for the bake (the detailed version is one mesh for the whole model)
    det = []
    for bms, off in ((main_detail, 3), (second_detail, 5)):
        for b in bms:
            bmesh.ops.translate(b, vec=(off, 0, 0), verts=b.verts)
            det.append(b)
    shapebake.detail(NAME, det, waves=0.0)
    return objs


# --------------------------------------------------------------------------- the unwrap

UNWRAP_ANGLE = float(os.environ.get("UNWRAP_ANGLE", "75"))


def islands_of(objs, layer, faces=None):
    """The UV islands of the objects' set `layer` (faces joined where they share an edge's UVs): [(object, [loop indices])].
    faces: per object name, the faces to take (all if None)."""
    out = []
    for o in objs:
        me = o.data
        uv = np.empty(len(me.loops) * 2, np.float32)
        me.uv_layers[layer].data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        parent = list(range(len(me.loops)))

        def find(i):
            while parent[i] != i:
                parent[i] = parent[parent[i]]
                i = parent[i]
            return i

        seen = {}
        take = faces.get(o.name) if faces else None
        for p in me.polygons:
            if take is not None and p.index not in take:
                continue
            li = list(p.loop_indices)
            for a in li[1:]:
                parent[find(a)] = find(li[0])
            for a in li:
                k = (me.loops[a].vertex_index, round(float(uv[a, 0]), 5), round(float(uv[a, 1]), 5))
                if k in seen:
                    parent[find(a)] = find(seen[k])
                else:
                    seen[k] = a
        groups = {}
        for p in me.polygons:
            if take is not None and p.index not in take:
                continue
            for a in p.loop_indices:
                groups.setdefault(find(a), []).append(a)
        out += [(o, g) for g in groups.values()]
    return out


def shelf_pack(objs, layer, margin, faces=None):
    """Packs the islands of the set into the square by rows (tallest first, each laid on its long side), at the biggest
    scale that fits — Blender's packer left a third of the square empty round these long thin strips."""
    isl = []
    for o, loops in islands_of(objs, layer, faces):
        uv = o.data.uv_layers[layer].data
        pts = np.array([uv[i].uv[:] for i in loops], np.float64)
        lo, hi = pts.min(0), pts.max(0)
        w, h = hi - lo
        isl.append([o, loops, pts, lo, w, h, h > w])

    def place(scale):
        """Skyline packing: each island, biggest first, where its top comes lowest (either way round)."""
        sky = [[0.0, 0.0, 1.0]]                          # segments [x, y, width] along the bottom-up skyline
        at = []
        for it in sorted(isl, key=lambda i: -max(i[4], i[5])):
            best = None
            for turn in (False, True):
                w, h = (it[5], it[4]) if turn else (it[4], it[5])
                w, h = w * scale + 2 * margin, h * scale + 2 * margin
                for k in range(len(sky)):
                    x = sky[k][0]
                    if x + w > 1.0 + 1e-9:
                        break
                    y, j, cover = 0.0, k, 0.0
                    while cover < w - 1e-12 and j < len(sky):
                        y = max(y, sky[j][1])
                        cover += sky[j][2] if j > k else sky[j][2]
                        j += 1
                    if cover < w - 1e-12 or y + h > 1.0 + 1e-9:
                        continue
                    if best is None or (y + h, x) < (best[0], best[1]):
                        best = (y + h, x, y, w, h, turn)
            if best is None:
                return None
            top, x, y, w, h, turn = best
            at.append((it, x + margin, y + margin, turn))
            new = []
            for sx, sy, sw in sky:                       # the skyline under the new island rises to its top
                if sx + sw <= x + 1e-12 or sx >= x + w - 1e-12:
                    new.append([sx, sy, sw])
                    continue
                if sx < x:
                    new.append([sx, sy, x - sx])
                if sx + sw > x + w:
                    new.append([x + w, sy, sx + sw - x - w])
            new.append([x, top, w])
            new.sort()
            merged = []
            for sgm in new:
                if merged and abs(merged[-1][1] - sgm[1]) < 1e-12:
                    merged[-1][2] += sgm[2]
                else:
                    merged.append(sgm)
            sky = merged
        return at

    lo_s, hi_s = 0.0, 10.0
    best = None
    for _ in range(40):
        mid = (lo_s + hi_s) / 2
        at = place(mid)
        if at is None:
            hi_s = mid
        else:
            lo_s, best = mid, at
    for it, x, y, rot in best:
        o, loops, pts, lo, w, h, _ = it
        q = pts - lo
        if rot:                                          # (laid on its long side: a quarter turn)
            q = np.stack([q[:, 1], w - q[:, 0]], 1)
        q = q * lo_s + (x, y)
        uv = o.data.uv_layers[layer].data
        for i, li in enumerate(loops):
            uv[li].uv = q[i]
    print(f"PACK {layer}: {len(isl)} islands, scale {lo_s:.4f}")
    return lo_s


def unwrap(objs, size, floor=True):
    """The one unwrap (in place of shapebake's, which cut every rounded edge and every knuckle into islands of a face or
    two — hundreds of them, each with its margin, left the leaves' faces a few per cent of the square): islands by a coarse
    projection (a rounded edge stays with its face), their seams relaxed by an angle-based unwrap, one texel density,
    packed. Same contract as shapebake.unwrap: the Shape set, the hidden faces' flags, the seen area."""
    margin = float(shapebake.MARGIN) / size
    for o in objs:
        me = o.data
        while len(me.uv_layers) > 1:
            me.uv_layers.remove(me.uv_layers[len(me.uv_layers) - 1])
        layer = me.uv_layers.new(name=shapebake.LAYER)
        me.uv_layers.active = layer
        layer.active_render = True

    def edit(fn):
        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        fn()
        bpy.ops.object.mode_set(mode="OBJECT")

    def islands():
        bpy.ops.uv.smart_project(angle_limit=math.radians(UNWRAP_ANGLE), island_margin=margin, area_weight=0.0,
                                 correct_aspect=True, scale_to_bounds=False)
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.seams_from_islands(mark_seams=True)
        bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=margin)
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.average_islands_scale()
    edit(islands)
    shelf_pack(objs, shapebake.LAYER, margin)
    shapebake._last_hidden = shapebake._hidden(objs, floor)
    seen = 0.0
    for o, flags in zip(objs, shapebake._last_hidden):
        seen += sum(p.area for p, h in zip(o.data.polygons, flags) if not h)
    for o in objs:
        for e in o.data.edges:
            e.use_seam = False
    return seen


shapebake.unwrap = unwrap


MAT = "Mat"                  # the materials' set (UV0 in the game): the two faces of a leaf share their texels
MAT_MARGIN = int(os.environ.get("MAT_MARGIN", "8"))


def _key(co, flip):
    return (round(co.x, 4), round(-co.y if flip else co.y, 4), round(co.z, 4))


def material_unwrap(objs):
    """The materials' set: the Shape set's islands, but a face on the -Y side (Unity +Z) whose mirror through the leaf's
    middle is there (the other face of the leaf, its kick plates, its lever and rose) lies on its mirror's texels — the
    materials are the same on both faces, so the leaves get almost twice the texels. The shape's maps keep their own
    set: their normals and occlusion are not the same on both faces (the hinges' knuckles) and their tangent frame is
    found without the mesh's tangents (a mirrored island would turn every rounded edge inside out)."""
    margin = float(MAT_MARGIN) / SIZE
    partners = {}
    for o in objs:
        me = o.data
        me.uv_layers.active = me.uv_layers[shapebake.LAYER]
        layer = me.uv_layers.new(name=MAT, do_init=True)
        me.uv_layers.active = layer
        front = {}
        for p in me.polygons:
            if p.center.y > 1e-4:
                front[frozenset(_key(me.vertices[v].co, False) for v in p.vertices)] = p.index
        pairs = {}
        for p in me.polygons:
            if p.center.y < -1e-4:
                q = front.get(frozenset(_key(me.vertices[v].co, True) for v in p.vertices))
                if q is not None:
                    pairs[p.index] = q
        partners[o.name] = pairs
        for p in me.polygons:
            p.select = p.index not in pairs
        print(f"MAT {o.name}: {len(pairs)} of {len(me.polygons)} faces on their mirror's texels")
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.context.scene.tool_settings.use_uv_select_sync = False
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    shelf_pack(objs, MAT, margin, {o.name: {p.index for p in o.data.polygons if p.index not in partners[o.name]} for o in objs})
    for o in objs:
        me = o.data
        uv = me.uv_layers[MAT].data
        for pi, qi in partners[o.name].items():
            p, q = me.polygons[pi], me.polygons[qi]
            at = {_key(me.vertices[me.loops[li].vertex_index].co, False): uv[li].uv.copy() for li in q.loop_indices}
            for li in p.loop_indices:
                uv[li].uv = at[_key(me.vertices[me.loops[li].vertex_index].co, True)]
        for p in me.polygons:
            p.select = True


# --------------------------------------------------------------------------- the materials' bake


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def linear_to_srgb(a):
    a = np.clip(a, 0, 1)
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * np.power(a, 1 / 2.4) - 0.055)


SUPER = int(os.environ.get("BAKE_SUPER", "2"))   # the bake at SUPER x SIZE, averaged down: no grain finer than a texel
_density = [0.0]                                 # the atlas's pixels per metre of the door (bake_materials sets it)
_filtered = {}


def prefiltered(path, colour, tile):
    """The surface's texture as the bake should read it: its own mip level for the atlas's density (a 2048 picture of
    0.6 m of brushed steel is 3400 px/m; read point by point into 556 px/m its grain aliases into coarse streaks). Halved
    by 2x2 averages, as a GPU's mips are, down to the bake's density (SUPER x the atlas's), never below it."""
    key = (path, colour)
    if key in _filtered:
        return _filtered[key]
    src = bpy.data.images.load(path, check_existing=False)
    src.colorspace_settings.name = "sRGB" if colour else "Non-Color"
    w, h = src.size
    a = np.empty(w * h * 4, np.float32)
    src.pixels.foreach_get(a)                     # (an 8-bit picture's pixels come as stored: gamma-encoded)
    a = a.reshape(h, w, 4)
    if colour:                                    # averaged in light, not in gamma
        a[..., :3] = np.where(a[..., :3] <= 0.04045, a[..., :3] / 12.92, ((a[..., :3] + 0.055) / 1.055) ** 2.4)
    want = tile * _density[0] * SUPER             # pixels the bake gives one repeat of the tile
    while a.shape[0] >= 2 * want and a.shape[0] >= 8:
        a = a.reshape(a.shape[0] // 2, 2, a.shape[1] // 2, 2, 4).mean(axis=(1, 3))
    bpy.data.images.remove(src)
    img = bpy.data.images.new("_f_" + os.path.basename(os.path.dirname(path)) + "_" + os.path.basename(path),
                              a.shape[1], a.shape[0], alpha=True, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"    # (the values are linear already)
    img.pixels.foreach_set(a.ravel())
    print(f"FILTER {os.path.basename(os.path.dirname(path))}/{os.path.basename(path)}: {w} -> {a.shape[1]} px a tile")
    _filtered[key] = img
    return img


def surface_material(surf, pass_kind, target):
    """The surface as one bake pass reads it: its tiled textures over the metres UVs (UVMap), into the target image."""
    folder, tile, tint = SURFACES[surf]
    mat = bpy.data.materials.new(f"_{surf}_{pass_kind}")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (1 / tile, 1 / tile, 1)
    nt.links.new(uv.outputs["UV"], mapping.inputs["Vector"])

    def tex(file, colour):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = prefiltered(os.path.join(SURFACES_DIR, folder, file), colour, tile)
        n.interpolation = "Linear"
        nt.links.new(mapping.outputs["Vector"], n.inputs["Vector"])
        return n

    if pass_kind == "normal":
        bsdf = nt.nodes.new("ShaderNodeBsdfDiffuse")
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.uv_map = "UVMap"
        nt.links.new(tex("normal.jpg", False).outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    else:
        emit = nt.nodes.new("ShaderNodeEmission")
        if pass_kind == "albedo":
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = "RGBA"
            mix.blend_type = "MULTIPLY"
            mix.inputs["Factor"].default_value = 1.0
            nt.links.new(tex("albedo.jpg", True).outputs["Color"], mix.inputs["A"])
            mix.inputs["B"].default_value = (*[srgb_to_linear(c) for c in tint], 1.0)
            nt.links.new(mix.outputs["Result"], emit.inputs["Color"])
        elif pass_kind == "mask":
            nt.links.new(tex("mask.png", False).outputs["Color"], emit.inputs["Color"])
        else:                                            # smoothness: the mask's alpha
            nt.links.new(tex("mask.png", False).outputs["Alpha"], emit.inputs["Color"])
        nt.links.new(emit.outputs["Emission"], out.inputs["Surface"])
    node = nt.nodes.new("ShaderNodeTexImage")
    node.image = target
    nt.nodes.active = node
    return mat


def bake_materials(objs, out_dir):
    """The surfaces' colour, mask and grain over the one unwrap (the Shape UV set shapebake made)."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 1
    sc.cycles.use_denoising = False
    bk = sc.render.bake
    bk.use_selected_to_active = False
    bk.margin = MAT_MARGIN * SUPER
    bk.margin_type = "EXTEND"
    bk.use_clear = False
    bk.normal_space = "TANGENT"
    area3 = area_uv = 0.0
    for o in objs:
        o.data.uv_layers.active = o.data.uv_layers[MAT]               # (the bake writes where this set says)
        uvs = np.empty(len(o.data.loops) * 2, np.float32)
        o.data.uv_layers[MAT].data.foreach_get("uv", uvs)
        uvs = uvs.reshape(-1, 2)
        for poly in o.data.polygons:
            area3 += poly.area
            loop = list(poly.loop_indices)
            pts = uvs[loop]
            area_uv += abs(np.dot(pts[:, 0], np.roll(pts[:, 1], -1)) - np.dot(pts[:, 1], np.roll(pts[:, 0], -1))) / 2
    _density[0] = SIZE * math.sqrt(area_uv / area3)
    print(f"BAKE {SIZE} x {SUPER}: {_density[0]:.0f} px per metre")
    big = SIZE * SUPER
    results = {}
    for kind, bake_type, fill in (("albedo", "EMIT", (0.5, 0.5, 0.5, 1)), ("mask", "EMIT", (0, 1, 0, 1)),
                                  ("smooth", "EMIT", (0.5, 0.5, 0.5, 1)), ("normal", "NORMAL", (0.5, 0.5, 1, 1))):
        img = bpy.data.images.new(f"_bake_{kind}", big, big, alpha=False, float_buffer=True)
        img.colorspace_settings.name = "Non-Color"
        img.generated_color = fill
        mats = {surf: surface_material(surf, kind, img) for surf in ORDER}
        for o in objs:
            me = o.data
            me.materials.clear()
            for surf in ORDER:
                me.materials.append(mats[surf])
            vals = np.empty(len(me.polygons), np.int32)
            me.attributes["surf"].data.foreach_get("value", vals)
            me.polygons.foreach_set("material_index", vals)
        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.bake(type=bake_type)
        a = np.empty(big * big * 4, np.float32)
        img.pixels.foreach_get(a)
        a = a.reshape(SIZE, SUPER, SIZE, SUPER, 4).mean(axis=(1, 3))
        if kind == "normal":                      # (the average of unit vectors, made unit again)
            v = a[..., :3] * 2 - 1
            v /= np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-6)
            a[..., :3] = v * 0.5 + 0.5
        results[kind] = a
        bpy.data.images.remove(img)
        for m in mats.values():
            bpy.data.materials.remove(m)
    for o in objs:
        o.data.materials.clear()

    os.makedirs(out_dir, exist_ok=True)

    def save(file, rgba):
        img = bpy.data.images.new("_out", SIZE, SIZE, alpha=True)
        img.colorspace_settings.name = "Non-Color"
        img.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel())
        img.filepath_raw = os.path.join(out_dir, file)
        img.file_format = "PNG"
        img.save()
        bpy.data.images.remove(img)
        print("baked", os.path.join(out_dir, file))

    albedo = results["albedo"].copy()
    albedo[..., :3] = linear_to_srgb(albedo[..., :3])
    albedo[..., 3] = 1
    save(NAME + "_albedo.png", albedo)
    mask = results["mask"].copy()
    mask[..., 2] = 0
    mask[..., 3] = results["smooth"][..., 0]
    save(NAME + "_mask.png", mask)
    nrm = results["normal"].copy()
    nrm[..., 3] = 1
    save(NAME + "_normal.png", nrm)


def finish_uvs(objs):
    """The game's sets: UV0 the materials' (Mat), UV1 the shape's maps' (Shape: ShapeLibrary finds them on the last set)."""
    for o in objs:
        me = o.data
        n = len(me.loops)
        data = {}
        for name in (MAT, shapebake.LAYER):
            a = np.empty(n * 2, np.float32)
            me.uv_layers[name].data.foreach_get("uv", a)
            data[name] = a
        while len(me.uv_layers):
            me.uv_layers.remove(me.uv_layers[0])
        for name in (MAT, shapebake.LAYER):
            layer = me.uv_layers.new(name=name, do_init=False)
            layer.data.foreach_set("uv", data[name])
        me.uv_layers.active = me.uv_layers[0]
        me.uv_layers[0].active_render = True
        if "surf" in me.attributes:
            me.attributes.remove(me.attributes["surf"])
        area3d = sum(p.area for p in me.polygons)
        for name in (MAT, shapebake.LAYER):
            uv = me.uv_layers[name].data
            area_uv = 0.0
            for p in me.polygons:
                pts = [uv[i].uv for i in p.loop_indices]
                area_uv += abs(sum(pts[i].x * pts[i - 1].y - pts[i - 1].x * pts[i].y for i in range(len(pts)))) / 2
            print(f"UV {o.name} {name}: {len(me.polygons)} faces, {sum(len(p.vertices) - 2 for p in me.polygons)} tris, "
                  f"{area3d:.3f} m2, {SIZE * math.sqrt(area_uv / max(area3d, 1e-9)):.0f} px per metre")


def main():
    objs = build()
    root_tex = os.path.join(os.path.dirname(MODELS), "Textures")
    shapebake.bake(objs, NAME, os.path.join(root_tex, "Shapes"), size=SIZE, floor=True)
    material_unwrap(objs)
    bake_materials(objs, os.path.join(root_tex, "Baked"))
    finish_uvs(objs)
    # shut in the frame, as they hang (the builder sets its own places; this is for looking at the model): the main
    # leaf on the -X jamb of Unity (Blender +X), the narrow one mirrored onto the other
    edge = CLEAR / 2 - LINING
    for o in objs:
        o.location = (0, 0, 0)
        if o.name.endswith("Door0"):
            o.location = (edge - MAIN / 2, -LEAF_Z, 0.008)
        elif o.name.endswith("Door1"):
            o.location = (-(edge - SECOND / 2), -LEAF_Z, 0.008)   # (unmirrored: the builder mirrors it on its hinge)
    path = os.path.join(MODELS, "Level", NAME + ".fbx")
    os.environ["SHAPEBAKE"] = "0"                        # (the shape's maps are made above: export only writes)
    s.export_fbx(path, objs)
    print(f"DOOR main {MAIN} second {SECOND} leaf height {LEAF_H:.3f}")


main()
