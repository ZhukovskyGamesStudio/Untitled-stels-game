"""Architecture kit of the visual styles: trims, panels, columns, beams, pipes, light strips.

Run:  blender.exe -b --factory-startup --python Tools/Blender/style_kit.py -- Assets/_Game/Art/Models/StyleKit

Conventions (Unity side, after export): local X runs along the wall, +Z points out of the wall into the room, +Y is up.
The origin is on the wall face. Pieces that run along a wall are 1 m long (x from -0.5 to 0.5) and get stretched to the
wall: their profile does not change. Child meshes by role: Body (main trim colour), Accent (second colour), Eye (glow).
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import meshfix  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
base_dir = argv[0] if argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models", "StyleKit")
# no family: the plain kit in StyleKit/; with families: StyleKit/<Family>/ reshaped like the family's models
ONLY = [a[5:] for a in argv if a.startswith("only=")]      # only=pipes: just these pieces
FAMILIES = [a for a in argv[1:] if not a.startswith("only=")] or [None]
family = None
out_dir = base_dir

# Blender: -Y is the room side (Unity +Z). A depth d out of the wall is y = -d.


def clear():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for block in (bpy.data.meshes, bpy.data.objects):
        for item in list(block):
            block.remove(item)


def box(x0, x1, d0, d1, z0, z1):
    """Axis-aligned box: x along the wall, d = depth out of the wall (0 = wall face), z up."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector((x1 - x0, d1 - d0, z1 - z0)), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(((x0 + x1) / 2, -(d0 + d1) / 2, (z0 + z1) / 2)), verts=bm.verts)
    return bm


def cyl_x(r, d, z, x0=-0.5, x1=0.5, seg=12):
    """Cylinder along the wall at depth d and height z."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=x1 - x0)
    bmesh.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(((x0 + x1) / 2, -d, z)), verts=bm.verts)
    return bm


def cyl_z(r, d, x, z0, z1, seg=12):
    """Upright cylinder at depth d."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=z1 - z0)
    bmesh.ops.translate(bm, vec=Vector((x, -d, (z0 + z1) / 2)), verts=bm.verts)
    return bm


def elbow(r, d, z, turn, top=2.78, seg=12, steps=6):
    """A pipe along +x at depth d and height z, ending at x = 0: it turns up (radius `turn` at its middle) and runs to `top`."""
    path = [(-0.03, z, 0.0)]                                                     # x, z, how far turned up
    path += [(turn * math.sin(a), z + turn * (1 - math.cos(a)), a) for a in (math.pi / 2 * k / steps for k in range(steps + 1))]
    path.append((turn, top, math.pi / 2))
    bm = bmesh.new()
    rings = []
    for x, h, a in path:
        ring = []
        for k in range(seg):
            t = 2 * math.pi * k / seg
            out, side = r * math.cos(t), r * math.sin(t)                         # out: away from the bend's middle
            ring.append(bm.verts.new((x + out * math.sin(a), -d + side, h - out * math.cos(a))))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for k in range(seg):
            bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    return bm


def merge(name, parts):
    result = bmesh.new()
    for part in parts:
        tmp = bpy.data.meshes.new("tmp")
        part.to_mesh(tmp)
        part.free()
        result.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    bmesh.ops.recalc_face_normals(result, faces=result.faces)
    meshfix.separate_coplanar(result)
    mesh = bpy.data.meshes.new(name)
    result.to_mesh(mesh)
    result.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def finish(obj, wall=()):
    """
    Reshape a finished piece like the models of the family (see style_families.py). Parts named in `wall` are part of the
    wall the piece stands in (an arch's spandrels, dressed in the wall's finish in Unity): no bevels on them — a chamfer
    along their edge shows as a line at the joint with the wall.
    """
    if family is None:
        return False
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    flat = obj.name.split(".")[0] in wall
    def bevel(offset, segments):
        if flat:
            return
        edges = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(30)]
        if edges:
            bmesh.ops.bevel(bm, geom=edges, offset=offset, offset_type="OFFSET", segments=segments, profile=0.5,
                            affect="EDGES", clamp_overlap=True)
    smooth = False
    if family == "lowpoly":
        for v in bm.verts:
            v.co.y *= 1.6  # chunkier: everything sticks out further from the wall
        bevel(0.025, 1)
    elif family == "toy":
        for v in bm.verts:
            v.co.y *= 1.4
        bevel(0.03, 4)
        smooth = True
    elif family == "lofi":
        for v in bm.verts:
            v.co = Vector(round(c / 0.02) * 0.02 for c in v.co)
    elif family == "clean":
        bevel(0.006, 1)
    elif family == "realistic":
        bevel(0.004, 2)
        smooth = True
    elif family == "derelict":
        # heavy industrial trims: deeper off the wall, hard bevel, slightly sagging along their length
        for v in bm.verts:
            v.co.y *= 1.25
            v.co.z -= 0.004 * math.sin(v.co.x * 3.1) ** 2
        bevel(0.006, 1)
        smooth = True
    meshfix.separate_coplanar(bm)
    bm.to_mesh(obj.data)
    bm.free()
    if True:
        # box-projected UVs for textured trims (1 unit = 1 m)
        bpy.context.view_layer.objects.active = obj
        for o in bpy.context.scene.objects:
            o.select_set(o == obj)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.cube_project(cube_size=1.0, correct_aspect=False, scale_to_bounds=False)
        bpy.ops.object.mode_set(mode="OBJECT")
    return smooth


def export(name, smooth=False, wall=(), sided=False):
    """`wall`: parts that are the wall itself (flat-shaded, never bevelled: see finish). `sided`: a piece whose two ends
    differ, written here with its far end towards +x: Unity's import turns x round, so it is mirrored first."""
    if sided:
        for obj in [o for o in bpy.context.scene.objects if o.type == "MESH"]:
            bm = bmesh.new()
            bm.from_mesh(obj.data)
            for v in bm.verts:
                v.co.x = -v.co.x
            bmesh.ops.reverse_faces(bm, faces=bm.faces)
            bm.to_mesh(obj.data)
            bm.free()
    bpy.ops.object.select_all(action="SELECT")
    for obj in list(bpy.context.scene.objects):
        if obj.type == "MESH":
            smooth = finish(obj, wall) or smooth
    # kit pieces may be separate on purpose (a hanger beside its tray): only part faces that share a plane
    meshfix.fix_objects([o for o in bpy.context.scene.objects if o.type == "MESH"], snap=None, name=name)
    bpy.ops.object.select_all(action="SELECT")
    for obj in bpy.context.selected_objects:
        for p in obj.data.polygons:
            p.use_smooth = smooth and obj.name.split(".")[0] not in wall
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z",
                             axis_up="Y", bake_space_transform=True, object_types={"MESH"}, use_mesh_modifiers=True,
                             mesh_smooth_type="FACE", add_leaf_bones=False)
    print("exported", path)
    clear()


# --------------------------------------------------------------------------- along the walls (1 m, stretched)

def baseboard():
    merge("Body", [box(-0.5, 0.5, 0, 0.018, 0, 0.12), box(-0.5, 0.5, 0, 0.026, 0.105, 0.135), box(-0.5, 0.5, 0, 0.012, 0.135, 0.15)])
    export("kit_baseboard")


def extrude(profile):
    """A profile (depth out of the wall, height) drawn once round, run 1 m along the wall."""
    bm = bmesh.new()
    a = [bm.verts.new((-0.5, -d, z)) for d, z in profile]
    b = [bm.verts.new((0.5, -d, z)) for d, z in profile]
    n = len(profile)
    for i in range(n):
        bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(a)
    bm.faces.new(list(reversed(b)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def ceiling_edge():
    """The wall angle of a suspended ceiling: the painted steel strip the tiles' edge rests on, 22 mm of it in sight
    under the ceiling all round the room. The origin is its top edge (it hangs down): a room's tiles hang 14 mm under
    the slab (CeilingGrid.TileDrop) and the strip's underside 8 mm under them - at 12 mm it was above the tiles."""
    # a shadow-line trim: the flange stands 10 mm off the wall, and the gap between them is a dark reveal (Accent) -
    # white on a pale ceiling with nothing dark beside it was a line nobody saw
    # (wall finishes stand 6 mm off the wall - FinishLift: 16 mm leaves 10 mm of reveal in sight; the reveal is shorter
    # and laps under the flange, or meshfix pushes its touching faces out past the flange's ends)
    merge("Body", [box(-0.5, 0.5, 0.016, 0.040, -0.022, 0)])
    merge("Accent", [box(-0.498, 0.498, 0, 0.018, -0.017, -0.001)])
    export("kit_ceiling_edge")


def cove():
    """A coved skirting of sheet vinyl, 100 mm: the floor's sheet turned up the wall over a cove former and capped -
    what a hospital has instead of a wooden skirting (nothing for dirt to sit in)."""
    arc = [(0.035 + 0.030 * math.cos(t), 0.035 + 0.030 * math.sin(t)) for t in (math.radians(180 + 90 * k / 6) for k in range(7))]
    merge("Body", [extrude([(0, 0.1), (0.007, 0.1), (0.007, 0.094), (0.005, 0.094)] + arc + [(0.035, 0), (0, 0)])])
    export("kit_cove")


def crown():
    """Stepped cornice under the ceiling: the origin is the top edge (it hangs down)."""
    merge("Body", [box(-0.5, 0.5, 0, 0.03, -0.2, 0), box(-0.5, 0.5, 0.03, 0.08, -0.12, 0), box(-0.5, 0.5, 0.08, 0.14, -0.05, 0),
                   box(-0.5, 0.5, 0, 0.045, -0.23, -0.2)])
    export("kit_crown")


def rail():
    """Chair rail: the origin is its centre line."""
    merge("Body", [box(-0.5, 0.5, 0, 0.022, -0.035, 0.035), box(-0.5, 0.5, 0, 0.032, -0.012, 0.012)])
    export("kit_rail")


def corner_guard():
    """A guard over an outside corner of a wall, 1.22 m tall: an angle of rigid vinyl (or steel) 5 cm wide each way, its
    nose rounded, a cap closing its top. The origin is the corner of the two walls at the guard's foot; it lies along +x
    on the wall and turns back round the corner (wall finishes stand 6 mm off the wall: it is 9 mm deep)."""
    t, leg, top = 0.009, 0.05, 1.22

    def angle(t, leg, z0, z1, r):
        pts = [(leg, 0.0), (leg, t * 0.55), (leg - 0.004, t)]                               # (x, d): a chamfered edge
        pts += [(-t + r - r * math.sin(a), t - r + r * math.cos(a)) for a in (math.pi / 2 * k / 5 for k in range(6))]
        pts += [(-t, -leg + 0.004), (-t * 0.55, -leg), (0.0, -leg), (0.0, 0.0)]
        bm = bmesh.new()
        rings = [[bm.verts.new((x, -d, z)) for x, d in pts] for z in (z0, z1)]
        n = len(pts)
        for i in range(n):
            bm.faces.new((rings[0][i], rings[0][(i + 1) % n], rings[1][(i + 1) % n], rings[1][i]))
        bm.faces.new(rings[0])
        bm.faces.new(list(reversed(rings[1])))
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return bm

    merge("Body", [angle(t, leg, 0.0, top - 0.018, 0.006), angle(t + 0.0015, leg + 0.0015, top - 0.02, top, 0.007)])
    export("kit_corner_guard", sided=True)


def _rail_profile():
    """A handrail's section (depth out of the wall, height): a flat board of rigid vinyl, its front edges rounded, 22 mm
    off the wall for the fingers - and no deeper than the furniture's gap behind it (6 cm), so nothing stands in it."""
    d0, d1, h, r, b = 0.022, 0.058, 0.06, 0.016, 0.005
    pts = []
    for cx, cz, rr, a0 in ((d1 - r, h - r, r, 90), (d1 - r, -h + r, r, 0), (d0 + b, -h + b, b, -90), (d0 + b, h - b, b, -180)):
        pts += [(cx + rr * math.cos(math.radians(a0 - 90 * k / 4)), cz + rr * math.sin(math.radians(a0 - 90 * k / 4))) for k in range(5)]
    return pts


def handrail():
    """A corridor's handrail and wall guard, the origin its centre line: the vinyl board (Body) on the aluminium
    retainer it clips to (Accent), and the end that turns back to the wall (a run finishes towards +x)."""
    merge("Body", [extrude(_rail_profile())])
    merge("Accent", [box(-0.5, 0.5, 0, 0.026, -0.022, 0.022)])
    export("kit_handrail")
    bm = bmesh.new()
    steps, rings = 6, []
    for k in range(steps + 1):
        a = math.pi / 2 * k / steps
        rings.append([bm.verts.new((d * math.sin(a), -d * math.cos(a), z)) for d, z in _rail_profile()])
    n = len(rings[0])
    for p, q in zip(rings, rings[1:]):
        for i in range(n):
            bm.faces.new((p[i], p[(i + 1) % n], q[(i + 1) % n], q[i]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    merge("Body", [bm])
    export("kit_handrail_end", sided=True)


def frame():
    """A pressed-steel door frame: a 5 cm face 14 mm proud of the wall, plain - the jamb of a 2.3 m doorway (origin: its
    middle at the floor) and the head, 1 m, stretched over both jambs (origin: the opening's bottom centre)."""
    h = 2.3
    merge("Body", [box(-0.025, 0.025, 0, 0.014, 0, h)])
    export("kit_frame_jamb")
    merge("Body", [box(-0.5, 0.5, 0, 0.014, h, h + 0.05)])
    export("kit_frame_head")


def wainscot():
    """One 1 m wide, 1 m high panel: a board with a raised frame (Accent) and a cap (Body)."""
    w, h = 1.0, 1.0
    merge("Accent", [box(-0.5, 0.5, 0, 0.012, 0, h)])
    frame = [box(-0.5, -0.42, 0.012, 0.03, 0.12, h - 0.05), box(0.42, 0.5, 0.012, 0.03, 0.12, h - 0.05),
             box(-0.42, 0.42, 0.012, 0.03, 0.12, 0.2), box(-0.42, 0.42, 0.012, 0.03, h - 0.13, h - 0.05),
             box(-0.34, 0.34, 0.012, 0.022, 0.28, h - 0.21)]  # the raised field
    frame += [box(-0.5, 0.5, 0, 0.04, h - 0.05, h), box(-0.5, 0.5, 0, 0.022, 0, 0.12)]  # cap and skirting
    merge("Body", frame)
    export("kit_wainscot")


def pipes():
    """Two pipes along the wall at 2.65 m (origin at the floor on the wall face) and their clamps every metre."""
    merge("Body", [cyl_x(0.06, 0.12, 2.62), cyl_x(0.035, 0.26, 2.7)])
    export("kit_pipes")
    merge("Accent", [box(-0.03, 0.03, 0, 0.3, 2.55, 2.58), box(-0.03, 0.03, 0.09, 0.15, 2.55, 2.69), box(-0.025, 0.025, 0.23, 0.29, 2.66, 2.74)])
    export("kit_pipe_clamp")
    # where a run ends (it comes from -x): both pipes turn up into the ceiling (2.75 m), a collar where each goes through it
    merge("Body", [elbow(0.06, 0.12, 2.62, 0.09), elbow(0.035, 0.26, 2.7, 0.045)])
    merge("Accent", [cyl_z(0.085, 0.12, 0.09, 2.735, 2.76), cyl_z(0.055, 0.26, 0.045, 2.735, 2.76)])
    export("kit_pipe_bend", sided=True)


def strip():
    """A glowing slit in the wall, 1 m tall unit (stretched to the wall height): a recess frame and the light."""
    merge("Body", [box(-0.07, -0.05, 0, 0.03, 0, 1), box(0.05, 0.07, 0, 0.03, 0, 1)])
    merge("Eye", [box(-0.05, 0.05, 0, 0.012, 0, 1)])
    export("kit_strip")


# --------------------------------------------------------------------------- single pieces

def pilaster():
    """A flat column against the wall, full wall height (3 m): base, fluted shaft, capital."""
    H = 3.0
    shaft = [box(-0.15, 0.15, 0, 0.05, 0.25, H - 0.25)]
    flutes = [box(x - 0.012, x + 0.012, 0.05, 0.058, 0.32, H - 0.32) for x in (-0.1, -0.05, 0.0, 0.05, 0.1)]
    merge("Body", shaft)
    merge("Accent", flutes + [box(-0.22, 0.22, 0, 0.09, 0, 0.18), box(-0.19, 0.19, 0, 0.07, 0.18, 0.25),
                              box(-0.19, 0.19, 0, 0.07, H - 0.25, H - 0.17), box(-0.23, 0.23, 0, 0.1, H - 0.17, H - 0.08),
                              box(-0.2, 0.2, 0, 0.06, H - 0.08, H)])
    export("kit_pilaster")


def casing():
    """Door casing around a 1.6 x 2.3 m opening: two jambs and a head with a small cornice (origin: the opening's bottom centre)."""
    w, h = 1.6, 2.3
    merge("Body", [box(-w / 2 - 0.12, -w / 2, 0, 0.025, 0, h), box(w / 2, w / 2 + 0.12, 0, 0.025, 0, h),
                   box(-w / 2 - 0.12, w / 2 + 0.12, 0, 0.025, h, h + 0.12)])
    merge("Accent", [box(-w / 2 - 0.16, w / 2 + 0.16, 0, 0.05, h + 0.12, h + 0.17), box(-0.1, 0.1, 0, 0.04, h - 0.02, h + 0.12)])
    export("kit_casing")


def band(inner, outer, d0, d1):
    """A solid strip between two polylines of (x, z) points (same count), from depth d0 to d1 out of the wall."""
    bm = bmesh.new()
    n = len(inner)
    fi = [bm.verts.new((x, -d1, z)) for x, z in inner]
    fo = [bm.verts.new((x, -d1, z)) for x, z in outer]
    bi = [bm.verts.new((x, -d0, z)) for x, z in inner]
    bo = [bm.verts.new((x, -d0, z)) for x, z in outer]
    for i in range(n - 1):
        bm.faces.new((fi[i], fi[i + 1], fo[i + 1], fo[i]))   # front
        bm.faces.new((bo[i], bo[i + 1], bi[i + 1], bi[i]))   # back (on the wall)
        bm.faces.new((bi[i], bi[i + 1], fi[i + 1], fi[i]))   # inner edge
        bm.faces.new((fo[i], fo[i + 1], bo[i + 1], bo[i]))   # outer edge
    for i in (0, n - 1):
        bm.faces.new((fi[i], fo[i], bo[i], bi[i]))           # end caps
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def arch():
    """
    A flattened (elliptic) arch inside a 1.6 x 2.3 m opening: two smooth spandrels fill its top corners, a moulding
    follows the curve and runs down the jambs. One continuous curve, no stepped blocks.
    """
    w, top, spring = 1.6, 2.3, 1.75
    r, rz = w / 2, 0.47          # half width, rise of the arch (crown at 2.22 m: under the head of the opening)
    seg = 40
    curve, normal = [], []
    for i in range(seg + 1):
        a = math.pi * i / seg
        curve.append((-r * math.cos(a), spring + rz * math.sin(a)))
        nx, nz = -rz * math.cos(a), r * math.sin(a)       # outward normal of the ellipse
        ln = math.hypot(nx, nz)
        normal.append((nx / ln, nz / ln))
    # the spandrels reach half the wall's thickness in (Unity puts a piece on each face): the two meet inside the opening,
    # so under the curve there is no flat head and no square corners to see. Their front is flush with the wall face:
    # only the moulding stands out, nothing square around the curve
    spandrels = band(curve, [(x, top) for x, _ in curve], -0.1, 0.0)
    mould = 0.1
    ring = band(curve, [(x + nx * mould, z + nz * mould) for (x, z), (nx, nz) in zip(curve, normal)], 0.0, 0.04)
    legs = [box(-r - mould, -r, 0.0, 0.04, 0, spring), box(r, r + mould, 0.0, 0.04, 0, spring)]
    merge("Body", [spandrels])
    merge("Accent", [ring] + legs)  # no keystone: the exit sign hangs right above the doorway
    export("kit_arch", wall=("Body",))


def beam():
    """Timber ceiling beam, 1 m (stretched), 20 x 22 cm, origin on the ceiling at its centre line."""
    merge("Body", [box(-0.5, 0.5, -0.1, 0.1, -0.22, 0)])
    merge("Accent", [box(-0.5, 0.5, -0.11, 0.11, -0.03, 0)])
    export("kit_beam")


def ibeam():
    """Steel I-beam, 1 m (stretched), 25 cm deep."""
    merge("Body", [box(-0.5, 0.5, -0.09, 0.09, -0.025, 0), box(-0.5, 0.5, -0.012, 0.012, -0.225, -0.025),
                   box(-0.5, 0.5, -0.09, 0.09, -0.25, -0.225)])
    merge("Accent", [box(x - 0.008, x + 0.008, -0.1, 0.1, -0.25, 0) for x in (-0.25, 0.25)])
    export("kit_ibeam")


def coffer():
    """Coffered-ceiling rib with a stepped edge, 1 m (stretched)."""
    merge("Body", [box(-0.5, 0.5, -0.12, 0.12, -0.18, 0)])
    merge("Accent", [box(-0.5, 0.5, -0.16, 0.16, -0.05, 0), box(-0.5, 0.5, -0.08, 0.08, -0.21, -0.18)])
    export("kit_coffer")


def tray():
    """Cable tray hung under the ceiling, 1 m (stretched): a U channel (Body) with cables (Accent)."""
    merge("Body", [box(-0.5, 0.5, -0.16, 0.16, -0.32, -0.3), box(-0.5, 0.5, -0.16, -0.145, -0.32, -0.24),
                   box(-0.5, 0.5, 0.145, 0.16, -0.32, -0.24)])
    merge("Accent", [cyl_x(0.025, d, -0.27) for d in (-0.1, -0.04, 0.03, 0.09)])
    export("kit_tray")
    merge("Body", [box(-0.01, 0.01, -0.17, -0.15, -0.32, 0), box(-0.01, 0.01, 0.15, 0.17, -0.32, 0)])
    export("kit_tray_hanger")


if __name__ == "__main__":
    for family in FAMILIES:
        out_dir = base_dir if family is None else os.path.join(base_dir, family.capitalize())
        clear()
        for fn in (baseboard, ceiling_edge, cove, crown, rail, handrail, corner_guard, frame, wainscot, pipes, strip, pilaster, casing, arch, beam, ibeam, coffer, tray):
            if not ONLY or fn.__name__ in ONLY:
                fn()
    print("DONE")
