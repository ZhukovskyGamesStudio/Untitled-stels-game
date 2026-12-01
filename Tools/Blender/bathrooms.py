"""Bathroom and washroom pieces modelled as the things they are (skill designed-model): the flat's enamel bath in its
tiled screen and the close-coupled toilet, the office washroom's wall-hung urinal, toilet cubicle and two-basin vanity
counter. Glazed ceramic and enamel stay at or under sRGB ~225 (white glaze over 225 burns out under a lamp); every joint
that draws the thing — grout, the gap under a cistern lid, the door's gap in a cubicle — is a few millimetres of real
depth or a dark part of its own, so it reads from 3–6 m.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/bathrooms.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=bathtub,home_toilet,urinal,toilet_stall,wash_basin bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), the back on the wall at Blender +Y, z up,
origin on the floor in the middle of the footprint (Furnisher.Foot; Unity mirrors X). Object names are material roles:
Body*, Accent*, Trim*, Eye* (on the wash basin the Eye is its mirror: the prefab gives that role the Mirror material and
PropPictures its reflection). None of these pieces opens, so nothing here is a BodyDoor/BodyDrawer.
These models replace model_bathtub / model_home_toilet in apartments.py, model_urinal in rooms_wet.py and
model_toilet_stall / model_wash_basin in generate_models.py.
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import rooms_wet as wet  # noqa: E402  (frame: the mirror's frame)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402

DEG = math.pi / 180


def export(filename, parts, soft=()):
    """The parts (name → shapes) as objects, meshfix (it stands on the floor), the bounding box and triangles printed,
    then the FBX into <root>/Props/. soft: parts that are one smooth casting (a urinal's body) — plain smooth normals
    split only at real creases (60°): Weighted Normal on a dense curved loft favours its bigger faces and showed facets."""
    import bpy
    objs = [s.part(name, bms, sharp_angle=60.0, weighted=False) if name in soft else s.part(name, bms)
            for name, bms in parts.items() if bms]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    lo, hi, tris = Vector((1e9,) * 3), Vector((-1e9,) * 3), 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo, hi = Vector(map(min, lo, w)), Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: x {lo.x:.3f}..{hi.x:.3f}  y {lo.y:.3f}..{hi.y:.3f}  z {lo.z:.3f}..{hi.z:.3f}  tris {tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- helpers

def tidy(bm):
    """After a boolean and a bevel: dissolve the zero-area slivers the bevel leaves where three rounded edges meet
    (they came out of the FBX as open edges)."""
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges[:])
    return bm


def oval(a, b, z0, z1, x=0.0, y=0.0, seg=32, n=2.0):
    """An upright elliptic (superelliptic) prism from z0 to z1: a cutter for oval holes, a pad, a disc."""
    return s.loft([(z0, a, b, n, x, y), (z1, a, b, n, x, y)], seg=seg)


def prism(points_yz, x0, x1):
    """A flat plate x0..x1 thick whose outline in the YZ plane is the polygon points_yz [(y, z), …] (a gusset)."""
    bm = bmesh.new()
    vs = [bm.verts.new((x0, y, z)) for y, z in points_yz]
    f = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, vec=Vector((x1 - x0, 0, 0)), verts=[v for v in ext["geom"] if isinstance(v, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def profile(keys, step):
    """Rings along a smooth (Catmull-Rom) profile through key rings (z, v1, v2, …), about one every `step` metres."""
    out = []
    for i in range(len(keys) - 1):
        p0, p1, p2, p3 = keys[max(i - 1, 0)], keys[i], keys[i + 1], keys[min(i + 2, len(keys) - 1)]
        n = max(1, round((p2[0] - p1[0]) / step))
        for k in range(n + (1 if i == len(keys) - 2 else 0)):
            u = k / n
            out.append(tuple(0.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3)
                             for a, b, c, d in zip(p0, p1, p2, p3)))
    return out


def tiles(axis, plane, depth, u0, u1, z0, z1, n, rows, grout=0.004, skip=()):
    """Glazed wall tiles laid on a plane (axis "Y": the plane y = plane, the tiles' faces looking -Y; axis "X": the
    plane x = plane, faces looking +X when plane > 0, else -X), u along the plane from u0 to u1 in n columns with grout
    joints between them, rows (z bottom, z top) each. The tiles are plain slabs (the bake rounds their edges); the joints
    show the dark grout bed behind them. skip: (column, row) left out (a hatch goes there)."""
    out = []
    pitch = (u1 - u0 + grout) / n
    w = pitch - grout
    for r, (za, zb) in enumerate(rows):
        for c in range(n):
            if (c, r) in skip:
                continue
            u = u0 + w / 2 + c * pitch
            z = (za + zb) / 2
            if axis == "Y":
                out.append(s.rbox((w, depth, zb - za), (u, plane + depth / 2, z), r=0))
            else:
                sx = 1 if plane > 0 else -1
                out.append(s.rbox((depth, w, zb - za), (plane - sx * depth / 2, u, z), r=0))
    return out


def tile_rows(z_top, size=0.15, grout=0.004, z0=0.002):
    """Rows of square tiles from the floor up, the last one cut to end at z_top."""
    rows, z = [], z0
    while z < z_top - 0.02:
        rows.append((z, min(z + size, z_top)))
        z += size + grout
    return rows


def angle_valve(x, z, y_wall, out=0.045, turn=0.0):
    """A chrome angle stop valve on the wall (x, z): rosette on the wall, a short body coming out, a small oval handle;
    returns (meshes, the outlet's point) — a flexible hose goes on from there."""
    body_y = y_wall - out
    parts = [s.rcyl(0.024, 0.008, (x, y_wall - 0.003, z), axis="Y", seg=12, r=0.002, bevel_seg=1),
             s.rcyl(0.011, out + 0.004, (x, y_wall - out / 2, z), axis="Y", seg=10, r=0.002, bevel_seg=1),
             s.rcyl(0.014, 0.03, (x, body_y, z), axis="Z", seg=12, r=0.003, bevel_seg=1),
             s.rbox((0.012, 0.036, 0.008), (x, body_y - 0.02, z - 0.004), r=0.003, seg=1, rot=(0, 0, turn))]
    return parts, (x, body_y, z + 0.018)


# --------------------------------------------------------------------------- the flat's bathroom

def model_bathtub():
    """Enamelled cast-iron bath 1.7 x 0.75 in a Soviet panel flat, rim at 0.58, its back to the wall. What it is: one
    casting with a heavy rolled lip (6 cm along the sides, 9 cm at the ends) round a deep basin whose head end slopes
    for the back and whose foot end carries the drain and the overflow; the sides walled in with a tiled screen
    (150 mm glazed tiles, pale blue-green, on a dark cement grout bed) set 2 cm back under the lip, with a little
    plastic louvred hatch at the drain end to reach the trap; a wall mixer over the foot end (two cross-head valves on a
    horizontal body, a long swivel spout over the water, a diverter) and a hand shower on a steel hose lying over the
    rim, up to its wall holder. What reads from 4 m: the bright thick lip over the dark shadow line along the tiles, the
    tile grid, the hatch, the chrome mixer and the loop of hose."""
    rim_z = 0.58
    A, B = 0.8475, 0.3725                                    # the lip's outer half-sizes (the footprint less 2.5 mm)
    outer = s.loft([(0.12, 0.79, 0.3, 3.5), (0.42, 0.815, 0.335, 5), (0.503, 0.825, 0.35, 6),
                    (0.509, A - 0.01, B - 0.01, 6), (0.517, A, B, 6), (0.566, A, B, 6), (0.574, A - 0.003, B - 0.003, 6),
                    (0.579, A - 0.008, B - 0.008, 6), (rim_z, A - 0.014, B - 0.014, 6)], seg=32)   # the lip rolled over
    inner = s.loft([(0.17, 0.55, 0.2, 2.6, 0.09, 0), (0.22, 0.66, 0.255, 3.0, 0.06, 0), (0.4, 0.74, 0.295, 3.6, 0.02, 0),
                    (0.66, 0.765, 0.314, 3.8, 0.0, 0)], seg=32)
    tub = s.boolean(outer, inner, "DIFFERENCE")
    tidy(s.bevel_edges(tub, 0.012, 2, angle=40))
    parts = {"Body": [tub]}

    # the tiled screen: a grout bed 2 cm thick (its top 1 cm up into the tub's wall), tiles on it
    face_y, face_x, t = -(B - 0.02), A - 0.02, 0.009           # the tiles' faces
    bed_y, bed_x = face_y + t - 0.001, face_x - t + 0.001       # the bed's faces (1 mm into the tiles)
    bed = [s.rbox((2 * bed_x, 0.02, 0.545), (0, bed_y + 0.01, 0.2725), r=0.002, seg=1)]
    bed += [s.rbox((0.02, B + 0.0 - (bed_y + 0.004), 0.545), (sx * (bed_x - 0.01), (bed_y + 0.004 + B) / 2, 0.2725), r=0.002, seg=1)
            for sx in (-1, 1)]
    # the back: the screen closed along the wall too (the tiler's return: grout bed and tiles), so the ends never show a
    # bare bed edge when the bath stands free of a wall or is seen past its end
    back_face = B - 0.001
    bed.append(s.rbox((2 * (bed_x - 0.002), 0.02, 0.545), (0, back_face - t - 0.01 + 0.001, 0.2725), r=0.002, seg=1))
    parts["AccentGrout"] = bed
    rows = tile_rows(0.5)
    n_front = 11
    u0, u1 = -(face_x + 0.0015), face_x + 0.0015              # the front tiles lap the ends' tiles by 1.5 mm
    pitch = (u1 - u0 + 0.004) / n_front
    hatch_cols = (8, 9)
    tl = tiles("Y", face_y, t, u0, u1, 0, 0, n_front, rows, skip={(c, 1) for c in hatch_cols})
    for sx in (-1, 1):
        tl += tiles("X", sx * face_x, t, face_y + 0.007, B - 0.001, 0, 0, 5, rows)
    tl += tiles("Y", back_face - t, t, -(face_x - t) + 0.0005, face_x - t - 0.0005, 0, 0, 10, rows)   # (a slab: its +Y face shows)
    parts["AccentTile"] = tl
    # the hatch over the trap: a frame proud of the tiles, louvres in it
    hx0 = u0 + hatch_cols[0] * pitch
    hx1 = u0 + (hatch_cols[-1] + 1) * pitch - 0.004
    hz0, hz1 = rows[1]
    hcx, hcz, hw, hh = (hx0 + hx1) / 2, (hz0 + hz1) / 2, hx1 - hx0, hz1 - hz0
    hatch = [wet.frame((hw + 0.012, 0.016, hh + 0.012), (hcx, face_y + 0.001, hcz), 0.018, r=0.003, seg=1)]   # 7 mm proud, 1 mm into the bed
    hatch += [s.rbox((hw - 0.03, 0.006, 0.012), (hcx, face_y + 0.002, hcz - hh / 2 + 0.03 + k * 0.024), r=0,
                     rot=(-30 * DEG, 0, 0)) for k in range(int((hh - 0.04) / 0.024) + 1)]
    parts["AccentHatch"] = hatch

    # the mixer on the wall over the foot end, its hose and hand shower
    tx, tz, wall = 0.52, 0.79, B + 0.0025                    # the body's centre; the wall's plane
    ty = wall - 0.075
    chrome = [s.rcyl(0.021, 0.2, (tx, ty, tz), axis="X", seg=12, r=0.006, bevel_seg=1)]
    for dx in (-0.075, 0.075):
        chrome.append(s.rcyl(0.011, wall - ty + 0.004, (tx + dx, (ty + wall) / 2, tz), axis="Y", seg=10, r=0.002, bevel_seg=1))  # eccentrics
        chrome.append(s.lathe([(0.0, -0.005), (0.031, -0.005), (0.031, 0.004), (0.022, 0.012), (0.0, 0.013)], seg=12, axis="-Y",
                              loc=(tx + dx, wall, tz)))                                         # cone rosettes on the wall
    for sx in (-1, 1):
        hx = tx + sx * 0.085
        chrome.append(s.lathe([(0.0, tz), (0.016, tz), (0.017, tz + 0.03), (0.012, tz + 0.034), (0.012, tz + 0.05), (0.0, tz + 0.052)],
                              seg=10, loc=(hx, ty, 0)))                                                # the valve bonnet
        for a in (0, 90):                                                                              # the cross head
            chrome.append(s.rbox((0.07, 0.014, 0.012), (hx, ty, tz + 0.056), r=0.005, seg=1, rot=(0, 0, a * DEG + 45 * DEG)))
        chrome.append(s.ball(0.014, (hx, ty, tz + 0.058), seg=10, scale=(1, 1, 0.7)))
    chrome.append(s.rcyl(0.017, 0.035, (tx, ty, tz - 0.035), axis="Z", seg=12, r=0.003, bevel_seg=1))  # the spout's swivel
    chrome.append(s.tube([(tx, ty, tz - 0.045), (tx, ty - 0.05, tz - 0.052), (tx, ty - 0.2, tz - 0.062), (tx, ty - 0.3, tz - 0.068)],
                         0.0105, res=1, segments_per=4))                                              # the long spout
    chrome.append(s.rcyl(0.013, 0.022, (tx, ty - 0.305, tz - 0.075), axis="Z", seg=12, r=0.003, bevel_seg=1))   # the aerator
    chrome.append(s.rcyl(0.009, 0.03, (tx - 0.035, ty, tz + 0.03), axis="Z", seg=10, r=0.002, bevel_seg=1))     # the diverter knob
    chrome.append(s.rcyl(0.012, 0.03, (tx + 0.115, ty, tz - 0.01), axis="X", seg=10, r=0.002, bevel_seg=1))     # the hose's outlet
    hx, hz = 0.22, 1.42                                                                                 # the hand shower in its holder
    chrome.append(s.tube([(tx + 0.125, ty, tz - 0.01), (tx + 0.17, ty + 0.01, tz - 0.08), (0.66, 0.335, 0.59), (0.48, 0.34, 0.586),
                          (0.34, 0.345, 0.62), (0.26, 0.35, 0.86), (hx, 0.352, hz - 0.13)], 0.008, res=1, segments_per=4))
    chrome.append(s.tube([(hx, 0.352, hz - 0.14), (hx, 0.346, hz + 0.05)], 0.015, smooth=False, res=2))    # the grip
    chrome.append(s.lathe([(0.0, -0.012), (0.034, -0.012), (0.042, 0.0), (0.04, 0.014), (0.0, 0.016)], seg=12, axis="-Y",
                          loc=(hx, 0.33, hz + 0.08)))                                                   # the head, its face forward
    chrome.append(s.rcyl(0.016, 0.03, (hx, 0.343, hz + 0.065), axis="Z", seg=10, r=0.003, bevel_seg=1))   # its neck
    chrome.append(s.rbox((0.05, 0.034, 0.04), (hx, wall - 0.012, hz - 0.02), r=0.008, seg=1))           # the wall holder
    chrome.append(s.rcyl(0.03, 0.006, (0.6, 0.0, 0.172), seg=12, r=0.002, bevel_seg=1))                  # the drain
    chrome.append(s.rcyl(0.028, 0.012, (0.758, 0.0, 0.48), axis="X", seg=12, r=0.003, bevel_seg=1))     # the overflow
    parts["Trim"] = chrome

    extra = shapebake.rivets([(hcx + sx * (hw / 2 - 0.004), face_y - 0.007, hcz) for sx in (-1, 1)], "-Y", r=0.004, h=0.001)
    extra += [s.rcyl(0.022, 0.003, (0.6, 0.0, 0.176), seg=12, r=0.001)]                                  # the drain's grid ring
    shapebake.detail("bathtub", extra, waves=0.0003, wavy=("Body",))
    return export("bathtub", parts)


def model_home_toilet():
    """Close-coupled toilet ("компакт") 0.38 x 0.68 in the flat's bathroom. One vitreous china casting: a pedestal that
    flares a little at the floor with two bolt caps, the bowl with a 4 cm rolled rim at 0.40 and a hollow basin, and the
    rear shelf the cistern sits on; the cistern 0.36 x 0.17 x 0.36 on a rubber gasket (a dark line), its lid 7 mm proud
    all round (a shadow line), a chrome push-button on top. A white plastic seat on rubber buffers (the gap under it),
    its lid raised against the cistern on two hinges; a chrome angle valve on the wall with a braided hose up to the
    cistern, and the grey plastic outlet sleeve from the bowl's back into the wall. What reads from 3–5 m: the glossy
    white egg of the bowl under the off-white seat, the raised lid, the cistern's box with its lid line, the chrome
    dots of button and valve."""
    bowl = s.loft([(0.0, 0.118, 0.165, 2.6, 0, 0.03), (0.025, 0.11, 0.155, 2.6, 0, 0.03), (0.15, 0.094, 0.138, 2.5, 0, 0.02),
                   (0.27, 0.14, 0.208, 2.3, 0, -0.06), (0.36, 0.175, 0.248, 2.3, 0, -0.085), (0.398, 0.18, 0.253, 2.3, 0, -0.085)],
                  seg=28, round_caps=0.012)
    basin = s.loft([(0.19, 0.045, 0.055, 2, 0, -0.11), (0.29, 0.112, 0.15, 2.2, 0, -0.1), (0.46, 0.14, 0.194, 2.2, 0, -0.095)], seg=28)
    # the rear shelf the cistern sits on: part of the same casting, its back rising out of the pedestal's back in one
    # sweep (no separate block, no step) to a flat top at the rim's height
    shelf = s.loft([(0.06, 0.085, 0.07, 2.4, 0, 0.1), (0.2, 0.11, 0.1, 3.0, 0, 0.17), (0.3, 0.14, 0.105, 3.6, 0, 0.225),
                    (0.36, 0.152, 0.104, 4.0, 0, 0.236), (0.398, 0.155, 0.103, 4.0, 0, 0.237)], seg=28, round_caps=0.008)
    bowl = s.boolean(bowl, shelf, "UNION")
    bowl = s.boolean(bowl, basin, "DIFFERENCE")
    tidy(s.bevel_edges(bowl, 0.008, 2, angle=40))
    tz0 = 0.404                                                                  # the cistern's foot: 6 mm over the shelf, on its gasket
    tank = s.rbox((0.36, 0.17, 0.355), (0, 0.252, tz0 + 0.1775), r=0.022, seg=3)   # 0.404 … 0.759
    tank_lid = s.rbox((0.374, 0.184, 0.028), (0, 0.25, tz0 + 0.368), r=0.01, seg=2)   # 7 mm over the tank all round
    parts = {"Body": [bowl, tank, tank_lid]}
    parts["AccentGasket"] = [s.rbox((0.27, 0.15, 0.012), (0, 0.247, 0.401), r=0.004, seg=1)]   # between shelf and tank: a dark line

    # the seat on four buffers, the lid raised against the tank, two hinges
    sy = -0.088
    seat = s.loft([(0.405, 0.177, 0.25, 2.3, 0, sy), (0.424, 0.177, 0.25, 2.3, 0, sy)], seg=28)
    seat = s.boolean(seat, oval(0.118, 0.163, 0.38, 0.45, y=-0.103, seg=28, n=2.2), "DIFFERENCE")
    tidy(s.bevel_edges(seat, 0.0065, 2, angle=40))
    buffers = [s.rcyl(0.012, 0.012, (sx * 0.135, sy + dy, 0.401), seg=8, r=0.003, bevel_seg=1)
               for sx in (-1, 1) for dy in (-0.13, 0.08)]
    lid = s.loft([(0.0, 0.176, 0.232, 2.3), (0.012, 0.176, 0.232, 2.3), (0.022, 0.162, 0.218, 2.3)], seg=28)
    tidy(s.bevel_edges(lid, 0.005, 1, angle=40))
    s.place(lid, (0, 0.0, 0.0), (-94 * DEG, 0, 0))                              # up, leaning back 4°: its top face to the room
    s.place(lid, (0, 0.132, 0.43 + 0.232))                         # its back 2 mm off the tank at the top
    caps = [s.ball(0.016, (sx * 0.103, 0.06, 0.045), seg=10, scale=(1, 1, 0.8)) for sx in (-1, 1)]   # the floor bolts' caps
    parts["AccentSeat"] = [seat, *buffers, lid, *caps]

    chrome = [s.rcyl(0.014, 0.034, (sx * 0.08, 0.15, 0.418), axis="X", seg=12, r=0.003, bevel_seg=1) for sx in (-1, 1)]   # hinges
    chrome += [s.rbox((0.03, 0.05, 0.012), (sx * 0.08, 0.17, 0.404), r=0.004, seg=1) for sx in (-1, 1)]                   # their plates
    bz = tz0 + 0.382                                                                                    # the lid's top
    chrome.append(s.lathe([(0.0, bz - 0.002), (0.028, bz - 0.002), (0.028, bz + 0.005), (0.022, bz + 0.009), (0.022, bz + 0.015), (0.0, bz + 0.017)],
                          seg=20, loc=(0, 0.25, 0)))                                                     # the push-button
    # the supply: a chrome riser out of the floor under the cistern's left end, the angle stop on it, a braided hose
    # up into the inlet under the cistern
    vx, vy = -0.158, 0.29
    chrome.append(s.lathe([(0.0, -0.002), (0.026, -0.002), (0.026, 0.004), (0.016, 0.01), (0.0, 0.011)], seg=14, loc=(vx, vy, 0.0)))   # floor rosette
    chrome.append(s.rcyl(0.0085, 0.16, (vx, vy, 0.08), seg=10, r=0.002, bevel_seg=1))                   # the riser
    chrome.append(s.rcyl(0.014, 0.04, (vx, vy, 0.175), seg=12, r=0.003, bevel_seg=1))                   # the valve body
    chrome.append(s.rcyl(0.01, 0.03, (vx, vy - 0.02, 0.17), axis="Y", seg=10, r=0.002, bevel_seg=1))   # its spindle, forward
    chrome.append(s.rbox((0.036, 0.008, 0.014), (vx, vy - 0.038, 0.17), r=0.003, seg=1))               # its handle
    chrome.append(s.tube([(vx, vy, 0.19), (vx, vy, 0.24), (vx + 0.006, vy - 0.02, 0.32), (vx + 0.006, vy - 0.03, tz0 - 0.02)],
                         0.0065, res=1, segments_per=6))                                                  # the braided hose
    chrome.append(s.rcyl(0.013, 0.022, (vx + 0.006, vy - 0.03, tz0 - 0.009), seg=12, r=0.003, bevel_seg=1))   # its nut on the inlet
    parts["Trim"] = chrome
    # the outlet: a grey plastic bend from the bowl's back down into the floor's soil pipe, a collar at the floor
    parts["AccentOutlet"] = [s.tube([(0, 0.13, 0.17), (0, 0.2, 0.16), (0, 0.265, 0.12), (0, 0.27, 0.0)], 0.04, res=1, segments_per=6),
                             s.rcyl(0.052, 0.022, (0, 0.27, 0.011), seg=16, r=0.006, bevel_seg=1)]

    extra = [s.rbox((0.21, 0.003, 0.004), (0, 0.167 - 0.0005, 0.62), r=0.001, seg=1)]   # the tank's casting line
    shapebake.detail("home_toilet", extra, waves=0.0)
    return export("home_toilet", parts)


# --------------------------------------------------------------------------- the office washroom

def model_urinal():
    """Wall-hung vitreous china urinal 0.36 x 0.35, 0.38..1.08 on the wall, its lip at 0.48. One casting: a rounded
    body flat at the back, a tall scooped opening with a thick rolled edge, a deep bowl with a strainer and a coloured
    plastic screen over it, a hood over the top with the spud the water comes in by. Over it an exposed chrome
    flushometer: the flush tube up from the spud, the valve body with its domed cap and the handle forward, its supply
    straight back into the wall through an escutcheon; under it the waste elbow into the wall. What reads from 4 m: the
    white shield of the body with the dark mouth and its bright rolled rim, the vertical chrome valve over it, the dot
    of colour in the bowl."""
    back = 0.175
    # (every ring the same shape, only scaled — rings of other proportions are sampled differently and the skin twists —
    # and many of them along a smooth profile: six rings joined straight showed as dents and shoulders)
    keys = ((0.38, 0.115, 0.05), (0.45, 0.17, -0.003), (0.58, 0.182, -0.007), (0.8, 0.172, 0.01), (1.0, 0.15, 0.04), (1.08, 0.13, 0.05))
    rings = [(z, a, a * 0.96, 2.4, 0, y) for z, a, y in profile(keys, 0.025)]
    rings = [rings[0]] + [r for r in rings[1:-1] if keys[0][0] + 0.04 < r[0] < keys[-1][0] - 0.04] + [rings[-1]]   # (clear of the end fillets, round_caps)
    body = s.loft(rings, seg=56, round_caps=0.035)
    body = s.boolean(body, s.rbox((0.5, 0.4, 0.8), (0, back - 0.2 - 0.0015, 0.76), r=0), "INTERSECT")     # flat on the wall
    cav_c, cav_s = (0, -0.11, 0.72), (0.125, 0.18, 0.25)        # (its front well out through the face: a clean, steep mouth edge)
    body = s.boolean(body, s.ball(1.0, cav_c, seg=40, scale=cav_s), "DIFFERENCE")
    tidy(s.bevel_edges(body, 0.009, 2, angle=55))   # the mouth's edge and the back's rim only: the body's own rings stay smooth
    parts = {"Body": [body]}

    # the screen over the strainer: the bowl's floor 5 mm thick, a disc of it
    inner = s.ball(1.0, cav_c, seg=32, scale=tuple(v - 0.006 for v in cav_s))
    mat = s.boolean(oval(0.055, 0.065, 0.44, 0.53, y=-0.1, seg=20), inner, "DIFFERENCE")
    parts["AccentMat"] = [mat]

    py, vz = 0.085, 1.25                                                      # the flush tube's line, the valve's height
    chrome = [s.rcyl(0.026, 0.022, (0, py, 1.085), seg=12, r=0.004, bevel_seg=1)]                     # spud nut on the hood
    chrome.append(s.rcyl(0.0135, vz - 1.09, (0, py, (vz + 1.09) / 2), seg=12, r=0.002, bevel_seg=1))  # flush tube
    chrome.append(s.rcyl(0.02, 0.03, (0, py, 1.16), seg=12, r=0.004, bevel_seg=1))                    # vacuum breaker coupling
    chrome.append(s.lathe([(0.0, vz - 0.03), (0.033, vz - 0.028), (0.036, vz - 0.01), (0.036, vz + 0.04), (0.031, vz + 0.055),
                           (0.018, vz + 0.068), (0.0, vz + 0.07)], seg=12, loc=(0, py, 0)))          # valve body, domed cap
    chrome.append(s.rcyl(0.017, 0.035, (0, py - 0.045, vz - 0.005), axis="Y", seg=12, r=0.003, bevel_seg=1))   # handle coupling
    chrome.append(s.rbox((0.016, 0.11, 0.016), (0, py - 0.105, vz - 0.02), r=0.006, seg=1, rot=(-12 * DEG, 0, 0)))  # handle
    chrome.append(s.rcyl(0.0125, back - py, (0, (py + back) / 2, vz), axis="Y", seg=12, r=0.002, bevel_seg=1))   # the supply, from the wall
    chrome.append(s.lathe([(0.0, -0.004), (0.036, -0.004), (0.036, 0.004), (0.022, 0.012), (0.0, 0.013)], seg=12, axis="-Y",
                          loc=(0, back - 0.002, vz)))                                           # escutcheon on the wall
    chrome.append(s.tube([(0, 0.07, 0.41), (0, 0.075, 0.35), (0, 0.12, 0.335), (0, back - 0.005, 0.335)], 0.022, res=1, segments_per=6))
    chrome.append(s.lathe([(0.0, -0.004), (0.045, -0.004), (0.045, 0.004), (0.03, 0.01), (0.0, 0.011)], seg=12, axis="-Y",
                          loc=(0, back - 0.002, 0.335)))                                           # its escutcheon
    parts["Accent"] = chrome

    shapebake.detail("urinal", [], waves=0.0)
    return export("urinal", parts, soft=("Body",))


def slab(axis, c, t, u0, u1, z0, z1, bands=(), e=0.006):
    """A laminate partition panel t thick, its plane across `axis` ("Y": the panel along X at y = c; "X": along Y at
    x = c), u0..u1 along it, z0..z1 up: a core with eased corners and, on the edges named in bands ("u0", "u1", "top",
    "bot"), a rounded edge band e wide over the full thickness (the darker post-formed/ABS edge of a real cubicle panel).
    Returns (core, [bands])."""
    cu0 = u0 + (e if "u0" in bands else 0)
    cu1 = u1 - (e if "u1" in bands else 0)
    cz0 = z0 + (e if "bot" in bands else 0)
    cz1 = z1 - (e if "top" in bands else 0)

    def box(a0, a1, b0, b1, thick, r, seg):
        if axis == "Y":
            return s.rbox((a1 - a0, thick, b1 - b0), ((a0 + a1) / 2, c, (b0 + b1) / 2), r=r, seg=seg)
        return s.rbox((thick, a1 - a0, b1 - b0), (c, (a0 + a1) / 2, (b0 + b1) / 2), r=r, seg=seg)

    core = box(cu0, cu1, cz0, cz1, t, 0.0015, 1)
    out = []
    tb = t + 0.0016                                            # (the band 0.8 mm proud of both faces: it reads as a bead)
    if "u0" in bands:
        out.append(box(u0, u0 + e + 0.001, z0, z1, tb, 0.0042, 2))
    if "u1" in bands:
        out.append(box(u1 - e - 0.001, u1, z0, z1, tb, 0.0042, 2))
    for key, za, zb in (("top", z1 - e - 0.001, z1), ("bot", z0, z0 + e + 0.001)):
        if key in bands:
            out.append(box(cu0 - (0.001 if "u0" in bands else 0), cu1 + (0.001 if "u1" in bands else 0), za, zb, tb, 0.0042, 2))
    return core, out


def model_toilet_stall():
    """Office WC cubicle 1.06 x 1.53, 2.0 high: 28 mm compact-laminate partitions with eased corners and a darker
    rounded edge band, raised 15 cm off the floor (cleaning), a front of two pilasters standing in stainless shoes and
    the door between them — 61 cm, hung on a full-height continuous hinge on the right pilaster, shut (BodyDoor0: Items.Storage
    swings it open; what rides on it is AccentEdgeDoor0, TrimDoor0, AccentIndicatorDoor0) —
    an anti-grip aluminium headrail over the front clamped onto the pilasters' tops by brackets, aluminium angle brackets
    where the panels meet. On the door: the occupancy indicator outside (a green window: vacant), the slide bolt inside
    with its keep on the left pilaster, a double coat hook. Inside: a duct panel to 1.1 hiding the cistern with the chrome
    flush plate on it, a wall-hung china pan with a white seat and its lid up, an empty roll holder on the left wall (the
    paper is a real item the house sometimes leaves on the duct's top: PropDressing).
    What reads from 4 m: the coloured slabs lifted off the floor (the dark band under them) with their edge beads, the
    vertical gaps either side of the door, the hinge line, the bright headrail and shoes, the white pan inside."""
    H0, H1 = 0.15, 1.95                                       # the panels' bottom and top
    front = -0.745                                            # the pilasters' faces
    xo = 0.525                                                # the side panels' outer faces
    t = 0.028
    cores, bands = [], []

    def add(core_bands):
        cores.append(core_bands[0])
        bands.extend(core_bands[1])

    back_y = 0.775 - t / 2                                    # the back panel's centre (0.747 … 0.775)
    for sx in (-1, 1):                                        # side panels (8 mm into the pilasters' backs, 13 mm into the back)
        add(slab("X", sx * (xo - t / 2), t, front + t - 0.008, back_y, H0, H1, ("top", "bot")))
    add(slab("Y", back_y, t, -(xo - t) - 0.005, xo - t + 0.005, H0, H1, ("top", "bot")))
    dl, dr = -0.31, 0.30                                       # the door opening
    gap = 0.006
    pil_l = (-xo, dl - gap)
    pil_r = (dr + gap, xo)
    pz0 = 0.06
    add(slab("Y", front + t / 2, t, pil_l[0], pil_l[1], pz0, H1, ("top", "u1")))
    add(slab("Y", front + t / 2, t, pil_r[0], pil_r[1], pz0, H1, ("top", "u0")))

    # the door, built shut in its own frame (hinge axis at the origin, the leaf along -X, its inner face 5 mm in front
    # of the axis), then moved onto the continuous hinge on the inner side of the right pilaster's edge, shut
    hinge = Vector((dr + 0.003, front + t + 0.005, 0))
    leaf_w = dr - dl - 0.002
    dz0, dz1 = H0, H1 - 0.03
    yo, yi = -t - 0.005, -0.005                               # the door's outer and inner faces in its frame
    door_core, door_bands = slab("Y", (yo + yi) / 2, t, -leaf_w, 0.0, dz0, dz1, ("u0", "u1", "top", "bot"))
    door_steel = [s.rbox((0.034, 0.002, dz1 - dz0 - 0.02), (-0.017, yi + 0.001, (dz0 + dz1) / 2), r=0.0008, seg=1)]   # hinge leaf
    lx = -leaf_w + 0.055                                       # the lock's line, 55 mm in from the free edge
    door_steel.append(s.rbox((0.08, 0.006, 0.05), (lx, yo - 0.003, 1.0), r=0.003, seg=2))                     # indicator plate
    door_steel.append(s.rbox((0.012, 0.004, 0.022), (lx - 0.025, yo - 0.0065, 1.0), r=0.0015, seg=1))        # emergency release
    door_ind = [s.rbox((0.032, 0.003, 0.016), (lx + 0.012, yo - 0.0055, 1.0), r=0.0015, seg=1)]             # the green window
    door_steel.append(s.rbox((0.08, 0.006, 0.05), (lx, yi + 0.003, 1.0), r=0.003, seg=2))                     # bolt plate inside
    door_steel.append(s.rcyl(0.007, 0.07, (lx - 0.012, yi + 0.012, 1.0), axis="X", seg=10, r=0.002, bevel_seg=1))   # the bolt
    door_steel.append(s.rbox((0.012, 0.024, 0.012), (lx + 0.008, yi + 0.02, 1.0), r=0.004, seg=1))            # its knob
    hx, hz = -leaf_w / 2, 1.62                                                                                # the coat hook
    door_steel.append(s.rcyl(0.017, 0.008, (hx, yi + 0.004, hz), axis="Y", seg=12, r=0.003, bevel_seg=1))
    door_steel.append(s.tube([(hx, yi + 0.006, hz), (hx, yi + 0.04, hz - 0.005), (hx, yi + 0.058, hz + 0.012), (hx, yi + 0.058, hz + 0.034)],
                             0.0055, res=1, segments_per=4))                                                  # upper prong (hat)
    door_steel.append(s.tube([(hx, yi + 0.006, hz - 0.006), (hx, yi + 0.03, hz - 0.03), (hx, yi + 0.05, hz - 0.08),
                              (hx, yi + 0.07, hz - 0.085), (hx, yi + 0.078, hz - 0.07)], 0.005, res=1, segments_per=4))   # lower (coat)
    door_steel.append(s.rbox((0.03, 0.012, 0.03), (hx, yi + 0.006, 0.45), r=0.008, seg=2))                    # rubber-faced door stop pad
    for bm in [door_core, *door_bands, *door_steel, *door_ind]:
        s.place(bm, tuple(hinge))

    # the duct panel over the cistern, its top cap
    duct_y = 0.56
    cores.append(s.rbox((2 * (xo - t) + 0.008, back_y - t / 2 - duct_y + 0.004, 1.1), (0, (duct_y + back_y - t / 2 + 0.004) / 2, 0.55), r=0.006, seg=2))
    cores.append(s.rbox((2 * (xo - t) + 0.008, back_y - t / 2 - duct_y + 0.03, 0.02), (0, (duct_y - 0.026 + back_y - t / 2) / 2, 1.105), r=0.006, seg=2))
    parts = {"Body": cores, "AccentEdge": bands, "BodyDoor0": [door_core], "AccentEdgeDoor0": door_bands}

    # the wall-hung pan: an egg seen from above, flat at the back on the duct
    pan = s.loft([(0.27, 0.085, 0.15, 2.3, 0, 0.4), (0.32, 0.15, 0.235, 2.3, 0, 0.33), (0.37, 0.175, 0.262, 2.3, 0, 0.305),
                  (0.4, 0.178, 0.265, 2.3, 0, 0.3)], seg=28, round_caps=0.012)
    pan = s.boolean(pan, s.rbox((0.5, 0.6, 0.4), (0, duct_y + 0.004 - 0.3, 0.3), r=0), "INTERSECT")
    pan = s.boolean(pan, s.loft([(0.29, 0.045, 0.06, 2, 0, 0.29), (0.34, 0.118, 0.165, 2.2, 0, 0.275),
                                 (0.46, 0.138, 0.2, 2.2, 0, 0.272)], seg=28), "DIFFERENCE")
    tidy(s.bevel_edges(pan, 0.008, 2, angle=40))
    parts["Accent"] = [pan]
    seat = s.loft([(0.407, 0.175, 0.258, 2.3, 0, 0.302), (0.425, 0.175, 0.258, 2.3, 0, 0.302)], seg=28)
    seat = s.boolean(seat, oval(0.118, 0.165, 0.38, 0.45, y=0.285, seg=28, n=2.2), "DIFFERENCE")
    tidy(s.bevel_edges(seat, 0.0065, 2, angle=40))
    buffers = [s.rcyl(0.012, 0.01, (sx * 0.13, 0.302 + dy, 0.403), seg=8, r=0.003, bevel_seg=1) for sx in (-1, 1) for dy in (-0.14, 0.1)]
    lid = s.loft([(0.0, 0.176, 0.235, 2.3), (0.012, 0.176, 0.235, 2.3), (0.022, 0.162, 0.221, 2.3)], seg=28)
    tidy(s.bevel_edges(lid, 0.005, 1, angle=40))
    s.place(lid, (0, 0, 0), (-92 * DEG, 0, 0))
    s.place(lid, (0, duct_y - 0.03, 0.43 + 0.235))
    parts["AccentSeat"] = [seat, *buffers, lid]
    roll_c = (-xo + 0.025 + 0.075, 0.12, 0.72)              # (where the roll would hang: the holder stays empty)

    steel = []
    # the headrail: an anti-grip aluminium bar on the pilasters' tops, a bracket clamping it onto each pilaster
    ry = front + t / 2
    steel.append(s.rbox((2 * xo - 0.004, 0.036, 0.03), (0, ry, H1 + 0.0145), r=0.011, seg=3))
    for x0, x1 in (pil_l, pil_r):
        bx = (x0 + x1) / 2
        for side in (-1, 1):                                  # its two cheeks on the pilaster's faces, up round the bar
            steel.append(s.rbox((0.06, 0.003, 0.085), (bx, ry + side * (t / 2 + 0.0023), H1 - 0.0125), r=0.001, seg=1))
        steel.append(s.rbox((0.06, t + 0.0076, 0.004), (bx, ry, H1 + 0.031), r=0.0015, seg=1))   # its strap over the bar
    for sx in (-1, 1):                                        # the bar's end caps
        steel.append(s.rbox((0.006, 0.038, 0.032), (sx * (xo - 0.005), ry, H1 + 0.0145), r=0.003, seg=2))
    # the shoes: stainless sleeves round the pilasters' feet, a chamfered collar at their top
    for x0, x1 in (pil_l, pil_r):
        w, cx = x1 - x0 + 0.008, (x0 + x1) / 2
        steel.append(s.rbox((w, t + 0.008, 0.088), (cx, ry, 0.044), r=0.002, seg=1))
        steel.append(s.rbox((w, t + 0.008, 0.012), (cx, ry, 0.094), r=0.0008, seg=1, taper=((w - 0.007) / w, (t + 0.001) / (t + 0.008))))
    # angle brackets (aluminium, 30 x 30 mm): side panel to pilaster and to the back panel
    zs = (0.35, 1.0, 1.65)
    xi = xo - t                                               # the side panels' inner faces
    for sx in (-1, 1):
        for z in zs:
            for yf, sy in ((front + t, 1), (back_y - t / 2, -1)):       # (one L each: two plates welded, not crossing)
                steel.append(s.boolean(s.rbox((0.03, 0.003, 0.045), (sx * (xi - 0.015), yf + sy * 0.0015, z), r=0),
                                       s.rbox((0.003, 0.03, 0.045), (sx * (xi - 0.0015), yf + sy * 0.015, z), r=0), "UNION"))
    # the continuous hinge: its knuckle the door's full height on the axis, the fixed leaf on the pilaster's inner face
    steel.append(s.rcyl(0.0065, dz1 - dz0 - 0.02, (hinge.x, hinge.y, (dz0 + dz1) / 2), seg=10, r=0.002, bevel_seg=1))
    steel.append(s.rbox((0.034, 0.002, dz1 - dz0 - 0.02), (hinge.x + 0.017, front + t + 0.001, (dz0 + dz1) / 2), r=0.0008, seg=1))
    # the keep for the bolt, on the left pilaster's inner face at its edge
    steel.append(s.rbox((0.03, 0.016, 0.04), (dl - gap - 0.015, front + t + 0.008, 1.0), r=0.003, seg=1))
    # the flush plate on the duct, the roll holder on the left panel
    steel.append(s.rbox((0.245, 0.012, 0.165), (0, duct_y - 0.004, 1.0), r=0.005, seg=1))
    for dx in (-0.045, 0.06):
        steel.append(s.rbox((0.07 if dx < 0 else 0.1, 0.01, 0.11), (dx, duct_y - 0.0105, 1.0), r=0.004, seg=1))
    steel.append(s.rbox((0.012, 0.11, 0.09), (-0.495, roll_c[1], roll_c[2] + 0.035), r=0.004, seg=1))   # holder plate
    steel.append(s.rcyl(0.008, 0.13, (-0.43, roll_c[1], roll_c[2]), axis="X", seg=10, r=0.002, bevel_seg=1))  # its spindle
    steel.append(s.rbox((0.13, 0.11, 0.008), (roll_c[0] - 0.01, roll_c[1], roll_c[2] + 0.07), r=0.003, seg=1))   # the flap over the roll
    parts["Trim"] = steel
    parts["TrimDoor0"] = door_steel
    parts["AccentIndicatorDoor0"] = door_ind

    extra = []
    for sx in (-1, 1):                                        # the brackets' screws
        for z in zs:
            extra += shapebake.rivets([(sx * (xi - 0.018), front + t + 0.003, z)], "Y", r=0.004, h=0.001)
            extra += shapebake.rivets([(sx * (xi - 0.003), front + t + 0.018, z)], "-X" if sx > 0 else "X", r=0.004, h=0.001)
    shapebake.detail("toilet_stall", extra, waves=0.0)
    return export("toilet_stall", parts)


def model_wash_basin():
    """Office washroom counter 1.6 x 0.5: a 30 mm quartz slab at 0.85 with an eased, rounded nosing, cantilevered off
    the wall on two welded steel gusset brackets (open triangles on wall plates, hidden behind the apron), a 15 cm apron
    slab of its own set 8 mm back under the nosing (a shadow line between them), a 10 cm upstand at the wall; two white
    china bowls mounted under oval cut-outs, a chrome sensor tap behind each with its dark sensor window, a pump
    dispenser between them; under it, open: chrome bottle traps to the wall; above, standing on the upstand, a
    1.5 x 0.96 mirror: 6 mm glass (the Eye part: one flat panel, the prefab's Mirror — the game bakes no shape maps on
    an Eye, ShapeMaps.Takes) in a two-step aluminium frame, a 32 mm profile with a rounded front and an inner slip. What
    reads from 4 m: the big bright mirror and its frame, the dark slab with its nosing over the apron and the shadow
    under it, the two white bowls, the chrome taps and traps."""
    wall = 0.255
    top_z, slab = 0.85, 0.03
    y0 = -0.25
    cx = (-0.4, 0.4)
    by = -0.03                                                 # the bowls' centre
    top = s.rbox((1.6, wall - y0, slab), (0, (y0 + wall) / 2, top_z - slab / 2), r=0, seg=1)
    top = s.boolean(top, s.rbox((1.6, 0.02, 0.1), (0, wall - 0.01, top_z - 0.003 + 0.05), r=0), "UNION")           # the upstand
    for x in cx:
        top = s.boolean(top, oval(0.205, 0.145, top_z - 0.1, top_z + 0.1, x=x, y=by, seg=28), "DIFFERENCE")
    tidy(s.bevel_edges(top, 0.006, 3, angle=50))                                                                    # an eased, rounded nosing
    # the apron: a slab of its own under the top, set 8 mm back from the nosing and 5 mm in from the ends (the shadow
    # line under the nosing tells the two pieces apart), its lower front edge rounded
    ap_h = 0.15
    apron = s.rbox((1.59, 0.025, ap_h), (0, y0 + 0.008 + 0.0125, top_z - slab - ap_h / 2 + 0.001), r=0.006, seg=3)
    parts = {"TrimTop": [top, apron]}

    bowls = []
    for x in cx:
        shell = s.ball(1.0, (x, by, top_z - slab + 0.004), seg=24, scale=(0.235, 0.172, 0.17))
        shell = s.boolean(shell, s.rbox((0.6, 0.5, 0.3), (x, by, top_z - slab + 0.004 - 0.15), r=0), "INTERSECT")
        shell = s.boolean(shell, s.ball(1.0, (x, by, top_z), seg=24, scale=(0.203, 0.143, 0.15)), "DIFFERENCE")
        tidy(s.bevel_edges(shell, 0.004, 1, angle=50))
        bowls.append(shell)
    parts["Body"] = bowls

    chrome, dark = [], []
    for x in cx:
        chrome.append(s.rcyl(0.022, 0.006, (x, by, top_z - 0.148), seg=12, r=0.002, bevel_seg=1))       # the drain
        tx, ty = x, 0.16
        chrome.append(s.rcyl(0.028, 0.008, (tx, ty, top_z + 0.003), seg=12, r=0.002, bevel_seg=1))     # the deck ring
        chrome.append(s.lathe([(0.0, top_z + 0.002), (0.024, top_z + 0.002), (0.021, top_z + 0.09), (0.02, top_z + 0.12), (0.0, top_z + 0.125)],
                              seg=12, loc=(tx, ty, 0)))
        chrome.append(s.tube([(tx, ty, top_z + 0.11), (tx, ty - 0.04, top_z + 0.135), (tx, ty - 0.11, top_z + 0.13),
                              (tx, ty - 0.15, top_z + 0.105)], 0.012, res=1, segments_per=4))          # the spout
        chrome.append(s.rcyl(0.014, 0.018, (tx, ty - 0.152, top_z + 0.095), seg=12, r=0.003, bevel_seg=1))
        dark.append(s.rbox((0.014, 0.008, 0.024), (tx, ty - 0.021, top_z + 0.075), r=0.003, seg=1))   # the sensor window
        # under the counter: tail, bottle trap, waste to the wall
        chrome.append(s.rcyl(0.016, 0.1, (x, by, top_z - 0.2), seg=12, r=0.002, bevel_seg=1))
        chrome.append(s.rcyl(0.032, 0.11, (x, by, top_z - 0.29), seg=12, r=0.008, bevel_seg=1))
        chrome.append(s.rcyl(0.016, wall - by - 0.004, (x, (by + wall) / 2, top_z - 0.28), axis="Y", seg=10, r=0.002, bevel_seg=1))
        chrome.append(s.lathe([(0.0, -0.004), (0.035, -0.004), (0.035, 0.004), (0.025, 0.01), (0.0, 0.011)], seg=12, axis="-Y",
                              loc=(x, wall - 0.002, top_z - 0.28)))
    chrome.append(s.rcyl(0.03, 0.008, (0, 0.16, top_z + 0.003), seg=12, r=0.002, bevel_seg=1))         # the soap pump
    chrome.append(s.lathe([(0.0, top_z + 0.004), (0.022, top_z + 0.004), (0.02, top_z + 0.06), (0.012, top_z + 0.075), (0.0, top_z + 0.078)],
                          seg=12, loc=(0, 0.16, 0)))
    chrome.append(s.tube([(0, 0.16, top_z + 0.07), (0, 0.13, top_z + 0.078), (0, 0.105, top_z + 0.068)], 0.007, res=1, segments_per=4))
    parts["Accent"] = chrome
    parts["AccentSensor"] = dark
    # the brackets: welded steel gussets (an open right triangle of 40 mm bar, 10 mm thick) on a wall plate each
    brk = []
    by0 = top_z - slab                                         # the slab's underside
    for x in (-0.66, 0.66):
        # (as deep as the arm is long and only 0.17 tall at the wall: it ends behind the apron's foot — a taller one
        # showed under the apron as a pair of legs)
        outer = prism([(wall - 0.006, by0), (wall - 0.42, by0), (wall - 0.42, by0 - 0.028), (wall - 0.006, by0 - 0.17)], x - 0.005, x + 0.005)
        inner = prism([(wall - 0.042, by0 - 0.036), (wall - 0.3, by0 - 0.036), (wall - 0.042, by0 - 0.125)], x - 0.02, x + 0.02)
        g_bm = s.boolean(outer, inner, "DIFFERENCE")
        tidy(s.bevel_edges(g_bm, 0.0025, 1, angle=40))
        brk.append(g_bm)
        brk.append(s.rbox((0.06, 0.006, 0.2), (x, wall - 0.003, by0 - 0.095), r=0.003, seg=1))                    # the wall plate
    parts["AccentBracket"] = brk

    # the mirror: a silvered 6 mm glass panel (the Eye: one flat slab, nothing baked on it) in an aluminium frame of
    # two steps — a 32 mm outer profile with a rounded front, an 8 mm inner slip 4 mm lower — the glass 4 mm under that
    mz0, mz1, mw = 0.944, 1.9, 1.5                      # (standing on the upstand, 3 mm into it)
    mh, mzc = mz1 - mz0, (mz0 + mz1) / 2
    parts["AccentFrame"] = [wet.frame((mw, 0.03, mh), (0, wall - 0.015, mzc), 0.032, r=0.009, seg=3),
                            wet.frame((mw - 0.056, 0.02, mh - 0.056), (0, wall - 0.016, mzc), 0.012, r=0.003, seg=2)]
    parts["Eye"] = [s.rbox((mw - 0.072, 0.006, mh - 0.072), (0, wall - 0.019, mzc), r=0, seg=1)]

    extra = []
    for x in cx:                                                                                   # the bowls' overflow slots
        extra.append(s.rbox((0.04, 0.004, 0.012), (x, by - 0.1595, top_z - 0.06), r=0.002, seg=1))
    shapebake.detail("wash_basin", extra, waves=0.0)
    return export("wash_basin", parts)


MODELS = {
    "bathtub": model_bathtub,
    "home_toilet": model_home_toilet,
    "urinal": model_urinal,
    "toilet_stall": model_toilet_stall,
    "wash_basin": model_wash_basin,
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
