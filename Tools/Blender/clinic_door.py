"""The hospital's door-and-a-half (prefab Level/ClinicDoor) and its swing doors (Level/ClinicSwingDoor): every piece at its real size in the game, the hardware part of
the leaf it rides on - few pieces, each ONE mesh, a submesh a material (laminate, beech lipping, stainless steel; the frame:
powder coat, rubber seal). The materials are the game's own tiled surfaces, laid by the metres of the first UV set, so the
door is as sharp as the furniture beside it. (Until 2026-12-30 all of it was baked into one 2048 picture: 300 pixels a metre
over the whole door, soft and blotchy from two steps away.) The prefab builder places the pieces as they are (no
stretching: DoorBuilder.BuildHingedDoor, DoorKind.Clinic and ClinicSwing).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/clinic_door.py -- Assets/_Game/Art/Models
      (ONLY=clinic_swing_door: one of the two)   then: python Tools/Art/shape_story.py clinic_door clinic_swing_door
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <root>/Level/clinic_door.fbx --shading

What the real thing is (an HPL-faced hospital door in a pressed-steel frame), and what reads from 3-5 m:
  - the leaf: 46 mm, high-pressure laminate faces in a pale washable blue-grey, solid beech lipping on its edges (a warm
    line when the door stands open), the edges rounded a few millimetres;
  - a tall vision panel in a stainless bead that lines the cut-out through the leaf, the glass set in its middle;
  - stainless kick plates 300 mm on both faces and a protection band at bed height (trolleys and beds bump the door),
    each screwed on (the screws are in the baked normals);
  - safety "return" levers on round roses (the lever's end turns back to the leaf: nothing catches a sleeve);
  - three stainless butt hinges whose knuckles stand out of the hinged edge;
  - the frame: pressed steel folded round the wall's end, powder-coated: a broad soffit stands out of the lining (the
    double rebate that stiffens it), its one step is the leaves' stop, a dark rubber seal in it - the dark line round the
    shut leaves.

The pieces (one FBX, clinic_door.fbx; the builder takes them apart):
  Frame       the frame, the stop and the seal (origin: the door's on the floor in the middle of the wall)
  BodyDoor0   the main leaf with its levers and hinges     EyeDoor0  its glass (a part of its own: it casts no shadow)
  BodyDoor1   the narrow leaf with its hinges              EyeDoor1  its glass
Each leaf is modelled as it hangs on the -X jamb of Unity (Blender +X: the import mirrors X), its origin at its
bottom in the middle of its thickness; the builder mirrors the narrow one onto the other jamb.

The swing doors (clinic_swing_door.fbx: Frame, BodyDoor0, EyeDoor0 - both leaves are the one, the builder mirrors it):
  - each leaf turns about a pivot in its own thickness: its heel is a half round that runs in a rubber-lined pocket of the
    jamb, so no slit shows at the jamb however it stands; the frame falls back 10 mm on both sides of the pocket, clear of
    the plates of an open leaf;
  - a round porthole in a deep steel ring with screws, a push plate on both faces (there is no lever), a taller kick plate,
    a steel shoe on the floor pivot; rubber seals where the two leaves meet: a dark line down the middle.

Two UV sets: UV0 metres (the surfaces tile by it), UV1 "Shape", unique, for the shape's own maps:
  <root>/../Textures/Shapes/<model>_n.png, _m.png   (shapebake: rounded edges, screws, occlusion, edges and cavities)
The submeshes come in the order of ORDER, those a piece has (DoorBuilder.ClinicDoorPaint gives them their materials).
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
DOOR, SWING = "clinic_door", "clinic_swing_door"
ONLY = [n for n in os.environ.get("ONLY", "").split(",") if n] or [DOOR, SWING]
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
SWING_W = SPAN / 2           # DoorRules.Leaves of the double door: a leaf's share of the span

# the surfaces, in the order of a piece's submeshes (DoorBuilder.ClinicDoorPaint)
ORDER = ["laminate", "lipping", "steel", "powdercoat", "rubber", "glass"]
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
    # the soffit, all round the opening, 15 mm into it: from the leaves' stop (Unity z 0.084) to the same rebate on the
    # other side of the wall
    z1 = HINGE_Z - T - 0.008
    z0 = -z1
    inner_w, inner_h = CLEAR - 2 * LINING, HEIGHT - LINING
    stop_y = -(z0 + z1) / 2
    stop = s.rbox((inner_w + 0.01, z1 - z0, inner_h + 0.005), (0, stop_y, (inner_h + 0.005) / 2), r=0.004, seg=2)
    stop = s.boolean(stop, s.rbox((inner_w - 0.03, WALL * 2, inner_h - 0.015 + 0.1), (0, stop_y, (inner_h - 0.015) / 2 - 0.05), r=0.0, seg=1))
    out.append((mitre(stop, CLEAR / 2 - LINING, HEIGHT - LINING), "powdercoat"))
    # the seal: a dark rubber bead in the corner of the stop and the lining, standing 5 mm towards the leaf
    seal_y = -(z1 + 0.0035)
    seal = s.rbox((inner_w + 0.004, 0.008, inner_h + 0.002), (0, seal_y, (inner_h + 0.002) / 2), r=0.002, seg=1)
    seal = s.boolean(seal, s.rbox((inner_w - 0.016, 0.1, inner_h - 0.008 + 0.1), (0, seal_y, (inner_h - 0.008) / 2 - 0.05), r=0.0, seg=1))
    out.append((mitre(seal, CLEAR / 2 - LINING, HEIGHT - LINING), "rubber"))
    return out


def swing_frame():
    """The swing doors' frame: no stop (they swing both ways), a pocket in each jamb for the leaves' round heels."""
    depth = WALL + 0.01
    top = HEIGHT - LINING
    nose, back = 0.042, 0.010                            # the raised middle's half width, how far the rest falls back
    shell = s.rbox((CLEAR, depth, HEIGHT), (0, 0, HEIGHT / 2), r=0.004, seg=2)
    shell = s.boolean(shell, s.rbox((SPAN, depth * 2, top + 0.1), (0, 0, top / 2 - 0.05), r=0.0, seg=1))
    for side in (-1, 1):
        d = depth / 2 - nose + 0.05
        shell = s.boolean(shell, s.rbox((SPAN + 2 * back, d, top + back + 0.1), (0, side * (nose + d / 2), (top + back) / 2 - 0.05), r=0.0, seg=1))
    # the pockets, 7 mm deep between two lips
    shell = s.boolean(shell, s.rbox((SPAN + 0.014, 0.064, top + 0.1), (0, 0, top / 2 - 0.0501), r=0.0, seg=1))
    s.bevel_edges(shell, 0.0025, seg=2, angle=50)
    gone = [f for f in shell.faces if (abs(f.normal.x) > 0.9 and abs(abs(f.calc_center_median().x) - CLEAR / 2) < 1e-3)
            or (f.normal.z > 0.9 and abs(f.calc_center_median().z - HEIGHT) < 1e-3) or (f.normal.z < -0.9 and f.calc_center_median().z < 4e-3)]
    bmesh.ops.delete(shell, geom=gone, context="FACES")
    out = [(mitre(shell, CLEAR / 2 - LINING, HEIGHT - LINING), "powdercoat")]
    for side in (-1, 1):
        out.append((s.rbox((0.006, 0.054, top - 0.002), (side * (SPAN / 2 + 0.0062), 0, (top - 0.002) / 2), r=0.0015, seg=1), "rubber"))
        # (its bead, out to half a millimetre from the heel: nothing is seen between the heel and the jamb)
        out.append((s.rbox((0.010, 0.012, top - 0.004), (side * (SPAN / 2 + 0.0025), 0, (top - 0.004) / 2), r=0.002, seg=2), "rubber"))
    return out


def swing_leaf():
    """A swing leaf at its own origin, its free edge at Blender -X, its round heel at +X (the pivot T / 2 in from it)."""
    W, Hh = SWING_W - 2 * GAP, LEAF_H
    body, glass, detail = [], [], []
    free, pivot = -W / 2, W / 2 - T / 2
    # the core: its section drawn round (the heel a half circle about the pivot), pulled up
    line = [(pivot + T / 2 * math.cos(a), T / 2 * math.sin(a)) for a in (math.pi * (k / 14 - 0.5) for k in range(15))]
    r = 0.004
    for cy, a0 in ((T / 2 - r, math.pi / 2), (-T / 2 + r, math.pi)):
        line += [(free + r + r * math.cos(a0 + k * math.pi / 6), cy + r * math.sin(a0 + k * math.pi / 6)) for k in range(4)]
    core = bmesh.new()
    rings = [[core.verts.new((x, y, z)) for x, y in line] for z in (0.0, Hh)]
    core.faces.new(rings[0][::-1])
    core.faces.new(rings[1])
    for i in range(len(line)):
        j = (i + 1) % len(line)
        core.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
    bmesh.ops.recalc_face_normals(core, faces=core.faces[:])
    zc, rad, seg = 1.60, 0.17, 48
    turn = (0, math.pi / seg, 0)
    core = s.boolean(core, s.rcyl(rad + 0.006, T * 3, (0, 0, zc), axis="Y", seg=seg, r=0.0, rot=turn))
    body.append((core, CORE))
    # the porthole: one steel ring through the leaf, lapping both faces, its glass in the middle
    ring = s.rcyl(rad + 0.03, T + 0.012, (0, 0, zc), axis="Y", seg=seg, r=0.004, bevel_seg=2)
    ring = s.boolean(ring, s.rcyl(rad, T * 3, (0, 0, zc), axis="Y", seg=seg, r=0.0, rot=turn))
    s.bevel_edges(ring, 0.002, seg=1, angle=50)
    body.append((ring, "steel"))
    glass.append((s.rcyl(rad + 0.004, 0.0064, (0, 0, zc), axis="Y", seg=seg, r=0.001, bevel_seg=1), "glass"))
    detail += screws([((rad + 0.016) * math.cos(a), zc + (rad + 0.016) * math.sin(a)) for a in (math.pi * (k + 0.5) / 4 for k in range(8))], T / 2 + 0.006)
    # the plates of both faces; they begin 55 mm from the pivot, clear of the jamb's raised middle when the leaf stands open
    x0, x1 = free + 0.03, pivot - 0.055
    mid, wide = (x0 + x1) / 2, x1 - x0
    push = free + 0.127                                  # (DoorBuilder.PushIn, PushY: the push plate's middle, where the palm goes)
    for side in (-1, 1):
        y = side * (T / 2 + 0.0014)
        body.append((s.rbox((wide, 0.0036, 0.34), (mid, y, 0.22), r=0.0016, seg=1), "steel"))
        body.append((s.rbox((wide, 0.0036, 0.07), (mid, y, 0.72), r=0.0016, seg=1), "steel"))
        body.append((s.rbox((0.16, 0.0036, 0.32), (push, y, 1.262), r=0.0016, seg=1), "steel"))
        body.append((s.rbox((0.17, 0.0034, 0.036), (x1 - 0.085, y, 0.021), r=0.0014, seg=1), "steel"))
    detail += screws([(x, z) for x in (x0 + 0.018, mid, x1 - 0.018) for z in (0.068, 0.372)], T / 2 + 0.0032)
    detail += screws([(x, 0.72) for x in (x0 + 0.018, x1 - 0.018)], T / 2 + 0.0032)
    detail += screws([(push + dx, 1.262 + dz) for dx in (-0.064, 0.064) for dz in (-0.144, 0.144)], T / 2 + 0.0032, r=0.0028)
    detail += screws([(x1 - 0.085 + dx, 0.021) for dx in (-0.065, 0.065)], T / 2 + 0.0031, r=0.0025)
    # the meeting seal: a rubber bead let into the free edge
    body.append((s.rbox((0.008, 0.016, Hh - 0.004), (free + 0.0011, 0, Hh / 2), r=0.002, seg=1), "rubber"))
    return body, glass, detail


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
            # the lock under it: a rose, its cylinder and the turn a finger takes
            f = side * T / 2
            body.append((s.rcyl(0.024, 0.009, (lx, f + side * 0.0035, lz - 0.085), axis="Y", seg=24, r=0.0025, bevel_seg=2), "steel"))
            body.append((s.rcyl(0.0095, 0.012, (lx, f + side * 0.01, lz - 0.085), axis="Y", seg=16, r=0.0015, bevel_seg=1), "steel"))
            body.append((s.rbox((0.006, 0.016, 0.026), (lx, f + side * 0.019, lz - 0.085), r=0.0018, seg=2), "steel"))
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


def build_swing():
    s.clear_scene()
    body, glass, detail = swing_leaf()
    objs = [make("Frame", swing_frame()), make("BodyDoor0", body, (3, 0, 0)), make("EyeDoor0", glass, (3, 0, 0))]
    meshfix.fix_objects(objs[:1], floor=False, name=SWING + "/Frame")
    meshfix.fix_objects(objs[1:], floor=False, name=SWING + "/BodyDoor0")
    for b in detail:
        bmesh.ops.translate(b, vec=(3, 0, 0), verts=b.verts)
    shapebake.detail(SWING, detail, waves=0.0)
    return objs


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
        meshfix.fix_objects([o for o in objs if o.name in pair], floor=False, name=DOOR + "/" + pair[0])
    # the screws, in the leaves' places for the bake (the detailed version is one mesh for the whole model)
    det = []
    for bms, off in ((main_detail, 3), (second_detail, 5)):
        for b in bms:
            bmesh.ops.translate(b, vec=(off, 0, 0), verts=b.verts)
            det.append(b)
    shapebake.detail(DOOR, det, waves=0.0)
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


def submeshes(objs):
    """A material slot a surface the piece has, in ORDER, and the faces sorted by it: Unity makes a submesh of each in the
    order the FACES first come to it, not the slots' (the leaves' faces came out in beech, their edges in laminate)."""
    for o in objs:
        me = o.data
        vals = np.empty(len(me.polygons), np.int32)
        me.attributes["surf"].data.foreach_get("value", vals)
        has = sorted(set(vals.tolist()))
        me.materials.clear()
        for k in has:
            me.materials.append(bpy.data.materials.get(ORDER[k]) or bpy.data.materials.new(ORDER[k]))
        me.polygons.foreach_set("material_index", np.searchsorted(has, vals).astype(np.int32))
        me.attributes.remove(me.attributes["surf"])
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_mode(type="FACE")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.sort_elements(type="MATERIAL", elements={"FACE"})
        bpy.ops.object.mode_set(mode="OBJECT")
        order = [p.material_index for p in me.polygons]
        assert order == sorted(order), o.name
        assert [l.name for l in me.uv_layers] == ["UVMap", shapebake.LAYER], [l.name for l in me.uv_layers]
        me.uv_layers.active = me.uv_layers[0]
        me.uv_layers[0].active_render = True
        print(f"PIECE {o.name}: {[ORDER[k] for k in has]}, {sum(len(p.vertices) - 2 for p in me.polygons)} tris")


def main():
    root_tex = os.path.join(os.path.dirname(MODELS), "Textures")
    edge = CLEAR / 2 - LINING
    for name in ONLY:
        objs = {DOOR: build, SWING: build_swing}[name]()
        shapebake.bake(objs, name, os.path.join(root_tex, "Shapes"), size=SIZE, floor=True)
        submeshes(objs)
        # shut in the frame, as they hang (the builder sets its own places; this is for looking at the model): the main
        # leaf on the -X jamb of Unity (Blender +X), the narrow one mirrored onto the other
        for o in objs:
            o.location = (0, 0, 0)
            if o.name.endswith("Door0"):
                o.location = (edge - MAIN / 2, -LEAF_Z, 0.008) if name == DOOR else (SWING_W / 2, 0, 0.008)
            elif o.name.endswith("Door1"):
                o.location = (-(edge - SECOND / 2), -LEAF_Z, 0.008)   # (unmirrored: the builder mirrors it on its hinge)
        os.environ["SHAPEBAKE"] = "0"                    # (the shape's maps are made above: export only writes)
        s.export_fbx(os.path.join(MODELS, "Level", name + ".fbx"), objs)
        print(f"DOOR {name}: main {MAIN if name == DOOR else SWING_W} second {SECOND if name == DOOR else SWING_W} leaf height {LEAF_H:.3f}")


main()
