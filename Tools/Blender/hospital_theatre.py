"""The operating theatre and imaging pieces of the hospital, modelled as the things they are (skill designed-model): the
operating table (PropKind.SurgicalTable), the twin ceiling surgical lights over it (SurgicalLights), the X-ray room
(XrayMachine) — and the server room's crash cart (CrashCart), the KVM cart wheeled up to a dead server.

How such equipment is made: white powder-coated or moulded covers over a steel structure, stainless rails and
cladding, dark rubber where it meets the floor, black vinyl pads; every cover meets the next at a dark seam, and the
pieces are telescopes, sleeves, carriages and arms riding on each other — that is what reads from across a room.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_theatre.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=surgical_table,surgical_lights,xray_machine,crash_cart
      bakes their own maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Ceiling pieces reach z 2.77: 2 cm into the 2.75 m ceiling (LevelMetrics.WallHeight; over it the ducts' void). Object names are
material roles: Body (the piece's main cover), Accent… (another real material: rubber, vinyl, dark plastic, glass, a
rail), Trim (bright steel), Eye (glows: a screen, a display, a lamp's face), Keys (keyboard.py). None of these pieces
has moving parts. The models used to be made by hospital.py (operating table, surgical lights, X-ray) and
rooms2_tech.py (crash cart); the contracts are kept: the table's top at 0.85 with its arm boards, the lights' heads where
they were (nothing under 1.86 m, no collider), the X-ray's ceiling column inside Furnisher.ToCeiling, the crash cart's
top tray floor at 0.81 with its middle clear (Furnisher's item lies there).
"""
import math
import os
import sys

import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from rooms2_work import revolve, rod, rounded_rect  # noqa: E402

DEG = math.pi / 180
CEIL = 2.77   # ceiling-mounted parts end 2 cm into the 2.75 m ceiling (over it: the ducts' void)


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor), the bounding box in Unity terms,
    then the FBX into <root>/Props/."""
    import bpy
    for name, bms in parts.items():
        if bms:
            s.part(name, bms)
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    lo, hi, tris = Vector((1e9,) * 3), Vector((-1e9,) * 3), 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo, hi = Vector(map(min, lo, w)), Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: blender x {lo.x:.3f}..{hi.x:.3f} y {lo.y:.3f}..{hi.y:.3f} z {lo.z:.3f}..{hi.z:.3f}"
          f"  unity x {-hi.x:.3f}..{-lo.x:.3f} z {-hi.y:.3f}..{-lo.y:.3f}  tris~{tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- helpers

def frame_of(f):
    """A right-handed frame whose X runs along f, Y lies level, Z is up-ish (a vertical f: X, Y, Z → f, X, -Y…)."""
    f = f.normalized()
    side = Vector((0, 0, 1)).cross(f)
    if side.length < 1e-6:
        side = Vector((0, 1, 0)).cross(f)
    side.normalize()
    up = f.cross(side)
    return Matrix(((f.x, side.x, up.x), (f.y, side.y, up.y), (f.z, side.z, up.z)))


def beam(p0, p1, w, h, r=0.01, seg=2, seams=()):
    """A rounded box (w wide, h high) from p0 to p1, kept level across: an arm, a rail. seams: distances from p0 where a
    cover seam runs round it."""
    p0, p1 = Vector(p0), Vector(p1)
    length = (p1 - p0).length
    bm = s.rbox((length, w, h), (length / 2, 0, 0), r=r, seg=seg)
    for d in seams:
        s.groove(bm, "X", d, 0.005, 0.0025)
    bmesh.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=frame_of(p1 - p0), verts=bm.verts)
    bmesh.ops.translate(bm, vec=p0, verts=bm.verts)
    return bm


# --------------------------------------------------------------------------- the operating table

def model_surgical_table():
    """Operating table (a pedestal OR table like a Maquet or a Steris): a low stainless base shroud on a dark rubber
    skirt with two floor-lock pedals at the foot; a telescopic column of two white sleeves, the upper riding in the lower
    with a black seal between them and a seam down the front; a white transfer box under the top; the top in sections
    — head (narrow), back, seat and two split leg plates — each a stainless frame plate under a 76 mm black vinyl pad
    with deep rounded edges, hinge knuckles at the joints, stainless accessory rails along the sides on standoffs; two
    arm boards out at the shoulders on rail clamps; the control handset hooked on the +x rail, its cord to the column.
    2.0 x 0.55 (1.78 with the arm boards), the pads' top at 0.85. Head at +y.

    What reads at 3–5 m: the black pads in a row with dark gaps between them over the pale steel and white column, the
    T of the arm boards, the bright rails catching the lamp along the edge, the stepped column on its low steel base."""
    P = {k: [] for k in ("Body", "Trim", "AccentPad", "AccentKick", "AccentHandset", "Eye")}
    yb, yc = -0.12, -0.05                       # the base's middle, the column's
    z_plate, z_top = 0.765, 0.852               # frame plates' middle, the pads' top
    # ---- the base: a stainless shroud with sloping sides, a seam across it, on a dark skirt set 2 cm in
    P["AccentKick"].append(s.rbox((0.52, 0.91, 0.03), (0, yb, 0.015), r=0.01, seg=1))
    shroud = s.loft([(0.022, 0.28, 0.475, 5), (0.07, 0.272, 0.467, 5), (0.101, 0.252, 0.447, 5), (0.112, 0.236, 0.431, 5)],
                    seg=24, loc=(0, yb, 0))
    s.groove(shroud, "Y", yb + 0.21, 0.005, 0.003)
    P["Trim"].append(shroud)
    for sx in (-1, 1):                          # the floor-lock pedals at the foot end
        P["AccentKick"].append(s.rbox((0.11, 0.08, 0.026), (sx * 0.12, yb - 0.49, 0.045), r=0.009, seg=1, rot=(-10 * DEG, 0, 0)))
    # ---- the column: two sleeves, a seal where the upper leaves the lower, a seam down front and back
    lower = s.loft([(0.09, 0.15, 0.19, 4), (0.45, 0.142, 0.182, 4)], seg=20, loc=(0, yc, 0))
    s.groove(lower, "X", 0.0, 0.005, 0.003)
    upper = s.loft([(0.43, 0.124, 0.164, 4), (0.69, 0.124, 0.164, 4)], seg=20, loc=(0, yc, 0))
    P["Body"] += [lower, upper]
    P["AccentKick"].append(s.loft([(0.445, 0.131, 0.171, 4), (0.47, 0.131, 0.171, 4)], seg=20, loc=(0, yc, 0)))
    # ---- the transfer box under the top (into the plates by 4 mm), seams across it
    box = s.rbox((0.4, 0.62, 0.085), (0, yc, 0.7125), r=0.02, seg=2)
    for y in (yc - 0.16, yc + 0.16):
        s.groove(box, "Y", y, 0.005, 0.003)
    P["Body"].append(box)
    # ---- the top: sections (y0, y1, half-width); the leg section is two plates side by side
    sections = [(-0.99, -0.375, None), (-0.365, 0.07, 0.25), (0.08, 0.70, 0.25)]
    plates = []
    for y0, y1, hw in sections:
        if hw is None:
            plates += [(y0, y1, -0.25, -0.006), (y0, y1, 0.006, 0.25)]
        else:
            plates.append((y0, y1, -hw, hw))
    for y0, y1, x0, x1 in plates:
        P["Trim"].append(s.rbox((x1 - x0, y1 - y0, 0.028), ((x0 + x1) / 2, (y0 + y1) / 2, z_plate), r=0.006, seg=1))
        # the pad: 1 cm over the plate's outer edge, 8 mm short of its ends (a dark gap between sections), 2 mm into it
        px0 = x0 - 0.01 if x0 < -0.1 else x0
        px1 = x1 + 0.01 if x1 > 0.1 else x1
        P["AccentPad"].append(s.rbox((px1 - px0, y1 - y0 - 0.016, z_top - (z_plate + 0.012)),
                                     ((px0 + px1) / 2, (y0 + y1) / 2, (z_top + z_plate + 0.012) / 2), r=0.03, seg=2))
    # the head section: a narrow plate on two hinge bars from the back section, its pad
    P["Trim"].append(s.rbox((0.26, 0.25, 0.028), (0, 0.86, z_plate), r=0.006, seg=1))
    P["AccentPad"].append(s.rbox((0.3, 0.235, z_top - (z_plate + 0.012)), (0, 0.8625, (z_top + z_plate + 0.012) / 2), r=0.035, seg=2))
    for sx in (-1, 1):
        P["Trim"].append(rod((sx * 0.09, 0.66, z_plate - 0.004), (sx * 0.09, 0.77, z_plate - 0.004), 0.012, seg=8))
    # hinge knuckles where sections meet, under the rails
    for y in (-0.37, 0.075):
        for sx in (-1, 1):
            P["Trim"].append(s.rcyl(0.017, 0.04, (sx * 0.232, y, z_plate - 0.002), axis="X", seg=8, r=0.003, bevel_seg=1))
    # side rails (10 x 30 mm flat bar) on two standoffs each, a run per section
    for ya, yz in ((-0.95, -0.41), (-0.335, 0.04), (0.11, 0.67)):
        for sx in (-1, 1):
            P["Trim"].append(s.rbox((0.011, yz - ya, 0.03), (sx * 0.2865, (ya + yz) / 2, z_plate), r=0.004, seg=1))
            for y in (ya + 0.06, yz - 0.06):
                P["Trim"].append(s.rbox((0.04, 0.026, 0.018), (sx * 0.264, y, z_plate), r=0))      # (rounded in the bake)
    # ---- arm boards at the shoulders: a clamp round the rail with its black knob, the board's bar, the pad
    # (a rail clamp: a stainless jaw block round the flat bar, a lip hooked under it, a black T-knob screwing in from
    # the outside; on the jaw a hinge barrel the board's steel under-bar swings on, its pad flush with the table's)
    ya = 0.42
    for sx in (-1, 1):
        P["Trim"].append(s.rbox((0.05, 0.09, 0.066), (sx * 0.305, ya, z_plate + 0.001), r=0.007, seg=1))       # the jaw block
        P["Trim"].append(s.rbox((0.034, 0.09, 0.012), (sx * 0.29, ya, z_plate - 0.036), r=0.004, seg=1))       # its lip under
        P["AccentKick"].append(s.rcyl(0.007, 0.03, (sx * 0.343, ya, z_plate - 0.012), axis="X", seg=8, r=0.0015, bevel_seg=1))
        P["AccentKick"].append(s.rcyl(0.019, 0.022, (sx * 0.365, ya, z_plate - 0.012), axis="X", seg=12, r=0.005, bevel_seg=1))
        P["AccentKick"].append(s.rbox((0.016, 0.08, 0.016), (sx * 0.378, ya, z_plate - 0.012), r=0.006, seg=1))   # the T
        P["Trim"].append(s.rcyl(0.015, 0.1, (sx * 0.318, ya, 0.792), axis="Y", seg=12, r=0.003, bevel_seg=1))  # hinge barrel
        P["Trim"].append(s.rbox((0.5, 0.06, 0.018), (sx * 0.57, ya, 0.792), r=0.005, seg=1))                 # the under-bar
        P["AccentPad"].append(s.rbox((0.565, 0.15, 0.05), (sx * 0.5875, ya, 0.824), r=0.022, seg=2))
    # ---- the handset on the +x rail of the seat: a hook over the rail, the handset hanging, its display, the cord
    yh = -0.2
    P["Trim"].append(s.rbox((0.034, 0.03, 0.01), (0.298, yh, 0.783), r=0.003, seg=1))
    P["Trim"].append(s.rbox((0.009, 0.03, 0.055), (0.311, yh, 0.76), r=0.003, seg=1))
    P["AccentHandset"].append(s.rbox((0.034, 0.078, 0.19), (0.327, yh, 0.652), r=0.013, seg=2, taper=(0.9, 0.85)))
    P["AccentHandset"].append(s.tube([(0.327, yh, 0.565), (0.34, yh + 0.03, 0.43), (0.24, -0.1, 0.33), (0.13, -0.06, 0.37)],
                                     0.005, res=1, segments_per=5))
    P["Eye"].append(s.rbox((0.005, 0.048, 0.052), (0.3425, yh, 0.69), r=0.002, seg=1))
    # baked only: the standoffs' screws, the column's rating plate, the handset's buttons
    extra = []
    for ya_, yz_ in ((-0.95, -0.41), (-0.335, 0.04), (0.11, 0.67)):
        for sx in (-1, 1):
            extra += shapebake.rivets([(sx * 0.2922, y, z_plate) for y in (ya_ + 0.06, yz_ - 0.06)], "X" if sx > 0 else "-X", r=0.004, h=0.001)
    extra.append(shapebake.plate((0.08, 0.05), (0, yc - 0.182, 0.33), axis="-Y", r=0.004, proud=0.0009))
    extra += shapebake.rivets([(0.3445, yh + dy, z) for dy in (-0.015, 0.015) for z in (0.61, 0.635)], "X", r=0.006, h=0.0015)
    shapebake.detail("surgical_table", extra, waves=0.0002, wavy=("Body",))
    return export("surgical_table", P)


# --------------------------------------------------------------------------- the surgical lights

def lamp_head(P, loc, tilt, az):
    """An LED surgical light head 0.6 m: a white domed housing with a grey cap round the pivot, a dark glass face
    with six LED modules glowing in a ring, a light grey handle rim on three spokes all round it and the sterile
    handle hanging from the middle; tilted by `tilt` about the axis at azimuth az. Returns its top (world)."""
    local = {"Body": [], "AccentGlass": [], "AccentHandle": [], "AccentJoint": [], "Eye": []}
    local["Body"].append(s.lathe([(0.0, 0.018), (0.262, 0.018), (0.272, 0.035), (0.27, 0.075), (0.235, 0.11), (0.15, 0.14), (0.0, 0.152)], seg=28))
    local["AccentJoint"].append(s.lathe([(0.0, 0.128), (0.105, 0.128), (0.1, 0.15), (0.0, 0.158)], seg=16))
    local["AccentJoint"].append(s.lathe([(0.0, 0.15), (0.045, 0.15), (0.045, 0.19), (0.036, 0.2), (0.0, 0.2)], seg=12))
    local["AccentGlass"].append(s.lathe([(0.0, 0.0), (0.252, 0.0), (0.258, 0.008), (0.258, 0.024), (0.0, 0.024)], seg=28))
    for k in range(6):
        a = k * math.pi / 3 + math.pi / 6
        local["Eye"].append(s.lathe([(0.0, -0.004), (0.056, -0.004), (0.058, 0.004), (0.0, 0.004)], seg=10,
                                    loc=(0.158 * math.cos(a), 0.158 * math.sin(a), 0)))
    r0, r1, z0, z1, c = 0.276, 0.298, 0.028, 0.056, 0.007
    local["AccentHandle"].append(revolve([(r0, (z0 + z1) / 2), (r0 + c, z0), (r1 - c, z0), (r1, (z0 + z1) / 2), (r1 - c, z1), (r0 + c, z1)], seg=24))
    for k in range(3):
        a = k * 2 * math.pi / 3
        local["AccentHandle"].append(s.rbox((0.03, 0.026, 0.018), (0.274 * math.cos(a), 0.274 * math.sin(a), 0.042), r=0, rot=(0, 0, a)))
    # the face sunk 3 cm in a white bezel lip (the rim's depth), two raised grey rings on the glass — round the
    # middle and outside the modules — and the sterile handle: a wide cup on the glass, a grip with a ridged knob end
    local["Body"].append(revolve([(0.244, -0.022), (0.254, -0.03), (0.27, -0.03), (0.277, -0.021), (0.277, 0.03),
                                  (0.244, 0.03)], seg=28))
    for ra, rb in ((0.078, 0.09), (0.222, 0.232)):
        local["AccentJoint"].append(revolve([(ra, -0.004), (rb, -0.004), (rb, 0.002), (ra, 0.002)], seg=24))
    local["AccentHandle"].append(s.lathe([(0.0, -0.125), (0.027, -0.125), (0.034, -0.118), (0.034, -0.103), (0.024, -0.095),
                                          (0.021, -0.05), (0.03, -0.036), (0.05, -0.022), (0.056, -0.008), (0.056, 0.004),
                                          (0.0, 0.004)], seg=16))
    for role, bms in local.items():
        for b in bms:
            s.place(b, rot=(tilt, 0, 0))
            s.place(b, rot=(0, 0, az))
            s.place(b, loc)
            P[role].append(b)
    top = Matrix.Rotation(az, 3, "Z") @ Matrix.Rotation(tilt, 3, "X") @ Vector((0, 0, 0.19))
    return Vector(loc) + top


def model_surgical_lights():
    """Twin LED surgical lights hung from the ceiling over the table (a Maquet Volista, a Steris Harmony): a round
    canopy on the ceiling with a stepped rim, the central axis with two grey hub joints, each light's white extension
    arm (rounded box section, a cover seam near its end) out to an elbow joint, the spring arm sloping down from it to
    a knuckle, the cardan stem down into the pivot on top of the head, and the head (lamp_head). Heads 0.6 m facing
    down at 2.0 and 2.05 m, each tilted a little, where they were; nothing below 1.86 m. Origin under the ceiling mount.

    What reads at 3–5 m: two white saucers with dark faces and a ring of glowing modules, the light rims round them, the
    white arms bending down from the ceiling with grey joints."""
    P = {k: [] for k in ("Body", "AccentGlass", "AccentHandle", "AccentJoint", "Eye")}
    c = CEIL - 3.02  # (modelled under a 3.0 m ceiling: the canopy, axis and hubs keep their shape under the room's)
    P["Body"].append(s.lathe([(0.0, 2.925 + c), (0.19, 2.925 + c), (0.208, 2.94 + c), (0.21, 2.955 + c), (0.23, 2.962 + c), (0.232, CEIL),
                              (0.0, CEIL)], seg=28))
    P["Body"].append(s.rcyl(0.055, 0.29, (0, 0, 2.785 + c), seg=16, r=0.008, bevel_seg=1))
    P["AccentJoint"].append(s.lathe([(0.0, 2.908 + c), (0.088, 2.908 + c), (0.09, 2.928 + c), (0.0, 2.928 + c)], seg=20))
    # the heads stay where they were (nothing under 1.86 m): the hubs nearer them, the spring arms shorter
    for hub_z, az, lamp_z, tilt in ((2.87 + c, 205 * DEG, 2.0, 12 * DEG), (2.77 + c, 20 * DEG, 2.05, -15 * DEG)):
        P["AccentJoint"].append(s.rcyl(0.082, 0.075, (0, 0, hub_z), seg=16, r=0.012, bevel_seg=1))
        da = Vector((math.cos(az - 0.6), math.sin(az - 0.6), 0))
        elbow = da * 0.55 + Vector((0, 0, hub_z))
        lamp = Vector((math.cos(az) * 0.78, math.sin(az) * 0.78, lamp_z))
        drop = Vector((lamp.x, lamp.y, hub_z - 0.2))
        P["Body"].append(beam(da * 0.04 + Vector((0, 0, hub_z)), elbow, 0.068, 0.085, r=0.022, seg=2))
        P["Body"].append(s.rcyl(0.056, 0.13, tuple(elbow - Vector((0, 0, 0.02))), seg=16, r=0.012, bevel_seg=1))
        P["AccentJoint"].append(s.lathe([(0.0, -0.01), (0.059, -0.01), (0.059, 0.01), (0.0, 0.01)], seg=16, loc=tuple(elbow - Vector((0, 0, 0.075)))))
        e2 = elbow - Vector((0, 0, 0.05))
        P["Body"].append(beam(e2, drop, 0.08, 0.1, r=0.024, seg=2))
        P["AccentJoint"].append(s.rcyl(0.058, 0.11, tuple(drop), seg=14, r=0.012, bevel_seg=1))
        top = lamp_head(P, tuple(lamp), tilt, az + math.pi / 2)
        # the cardan stem from the knuckle down into the head's pivot, a grey collar where it meets it
        P["Body"].append(rod(tuple(drop - Vector((0, 0, 0.03))), tuple(top - Vector((0, 0, 0.01))), 0.024, seg=12))
    shapebake.detail("surgical_lights", [], waves=0.0)
    return export("surgical_lights", P)


# --------------------------------------------------------------------------- the X-ray room

def model_xray_machine():
    """X-ray room (a Siemens Multix-like radiography room): a table 2.2 x 0.8 — a dark carbon top with a pale framed
    field, stainless accessory rails on standoffs, a white under-body with the bucky tray's dark front and handle, on an
    elevating pedestal with seams round it and a foot switch bar along each side; beside it (+x) a floor-to-ceiling
    column tube stand riding an aluminium floor rail and a ceiling rail, its carriage with a dark control panel and a
    display, a white arm out over the table to the tube housing (cream, steel end bands, two thick black HV cables
    arcing back to the carriage) with the dark collimator under it (handles, knobs, the light window glowing); at the
    head end (+y) the wall stand: a column with a slot, the detector holder with a light grey framed front, the
    centring cross glowing, hand grips both sides. The column above 2.6 m stays inside Furnisher.ToCeiling.

    What reads at 3–5 m: the long dark table top over a white base, the tall white column with the arm reaching over
    the table and the cream tube under it, the black cables, the square detector at the end."""
    P = {k: [] for k in ("Body", "Trim", "AccentTop", "AccentRail", "AccentPanel", "AccentKick", "AccentCable",
                         "AccentDetector", "Eye")}
    xt, yt = -0.26, -0.35                          # the table's middle
    xc, ycol = 0.545, -0.35                        # the column's middle (Unity x -0.545: Furnisher.ToCeiling)
    # ---- the table
    P["AccentKick"].append(s.rbox((0.5, 0.86, 0.03), (xt, yt, 0.015), r=0.01, seg=1))
    ped = s.loft([(0.02, 0.25, 0.42, 4), (0.12, 0.215, 0.39, 4), (0.56, 0.19, 0.36, 4), (0.625, 0.2, 0.37, 4)], seg=16,
                 loc=(xt, yt, 0))
    s.groove(ped, "Z", 0.45, 0.006, 0.003)
    s.groove(ped, "Z", 0.16, 0.006, 0.003)          # the cover's lower seam over the plinth
    s.groove(ped, "X", xt, 0.006, 0.003)            # the two half-shells meet down the ends
    for y in (yt - 0.15, yt + 0.15):                # the side covers in three
        s.groove(ped, "Y", y, 0.006, 0.003)
    P["Body"].append(ped)
    lean = math.atan2(0.215 - 0.19, 0.56 - 0.12)     # the shell's sides lean in this much
    for sx in (-1, 1):                               # a screwed access cover on each side's middle field
        hx = 0.215 - (0.31 - 0.12) * math.tan(lean)
        P["Body"].append(s.rbox((0.012, 0.24, 0.2), (xt + sx * (hx + 0.003), yt, 0.31), r=0.004, seg=1,
                                rot=(0, -sx * lean, 0)))
        P["AccentPanel"].append(s.rbox((0.012, 0.12, 0.05), (xt + sx * (hx + 0.006), yt, 0.355), r=0.003, seg=1,
                                       rot=(0, -sx * lean, 0)))    # its dark vent grille
    for sx in (-1, 1):                               # the foot switch bars
        P["Trim"].append(rod((xt + sx * 0.3, yt - 0.4, 0.06), (xt + sx * 0.3, yt + 0.4, 0.06), 0.014, seg=8))
        for sy in (-1, 1):
            P["Trim"].append(rod((xt + sx * 0.3, yt + sy * 0.38, 0.06), (xt + sx * 0.2, yt + sy * 0.38, 0.06), 0.012, seg=6))
    under = s.rbox((0.72, 1.7, 0.1), (xt, yt, 0.66), r=0.02, seg=2)
    s.groove(under, "Y", yt - 0.55, 0.005, 0.003)
    P["Body"].append(under)
    P["AccentPanel"].append(s.rbox((0.014, 0.52, 0.07), (xt - 0.362, yt + 0.12, 0.662), r=0.004, seg=1))   # the bucky tray's front
    P["Trim"].append(s.rbox((0.02, 0.17, 0.02), (xt - 0.374, yt + 0.12, 0.662), r=0.006, seg=1))
    top = s.rbox((0.8, 2.2, 0.04), (xt, yt, 0.725), r=0.015, seg=2)
    s.inset_faces(top, s.facing((0, 0, 1), min_area=0.5), thickness=0.035, depth=-0.0025)
    P["AccentTop"].append(top)
    for sx in (-1, 1):
        P["Trim"].append(s.rbox((0.01, 1.7, 0.03), (xt + sx * 0.4155, yt, 0.712), r=0.004, seg=1))
        for y in (-0.75, 0.0, 0.75):
            P["Trim"].append(s.rbox((0.04, 0.03, 0.02), (xt + sx * 0.395, yt + y, 0.712), r=0))      # (rounded in the bake)
    # ---- the tube stand: floor rail, carriage, column, ceiling carriage and rail
    rail_y, rail_len = -0.27, 2.44
    fr = s.rbox((0.2, rail_len, 0.025), (xc, rail_y, 0.0125), r=0.006, seg=1)
    s.groove(fr, "X", xc, 0.008, 0.004)
    P["AccentRail"].append(fr)
    cr = s.rbox((0.2, rail_len, 0.04), (xc, rail_y, CEIL - 0.02), r=0.006, seg=1)
    s.groove(cr, "X", xc, 0.008, 0.004)
    P["AccentRail"].append(cr)
    for dy in (-1.1, 0.3, 1.1):                  # the ceiling rail's mount plates: wider than it, bolted up
        P["AccentRail"].append(s.rbox((0.27, 0.12, 0.035), (xc, rail_y + dy, CEIL - 0.0175), r=0.005, seg=1))
        P["AccentKick"].append(s.rbox((0.23, 0.08, 0.012), (xc, rail_y + dy, CEIL - 0.041), r=0.003, seg=1))   # its clamp
    for sy in (-1, 1):                               # the ceiling rail's end caps
        P["AccentKick"].append(s.rbox((0.21, 0.02, 0.045), (xc, rail_y + sy * (rail_len / 2 + 0.005), CEIL - 0.0225), r=0.006, seg=1))
    for sy in (-1, 1):                               # end stops on the floor rail
        P["AccentKick"].append(s.rbox((0.21, 0.04, 0.05), (xc, rail_y + sy * (rail_len / 2 - 0.03), 0.025), r=0.008, seg=1))
    floor_car = s.rbox((0.32, 0.4, 0.12), (xc, ycol, 0.08), r=0.025, seg=2)
    s.groove(floor_car, "Z", 0.1, 0.005, 0.003)
    P["Body"].append(floor_car)
    P["Body"].append(s.rbox((0.21, 0.23, 0.03), (xc, ycol, 0.15), r=0.01, seg=2))          # the column's foot collar
    col = s.rbox((0.17, 0.19, CEIL - 0.05 - 0.1), (xc, ycol, 0.1 + (CEIL - 0.15) / 2), r=0.025, seg=2, vertical_only=True)
    s.groove(col, "Y", ycol, 0.008, 0.004)
    for z in (0.62, 1.42, CEIL - 0.57):              # the column's cover sections
        s.groove(col, "Z", z, 0.006, 0.003)
    P["Body"].append(col)
    # a grey cable-channel cover down the column's front, two screwed access covers on its outer (+x) side
    P["AccentPanel"].append(s.rbox((0.07, 0.012, CEIL - 0.42), (xc, ycol - 0.095, 0.2 + (CEIL - 0.42) / 2), r=0.004, seg=1))
    for z0, z1 in ((0.7, 1.34), (CEIL - 0.49, CEIL - 0.19)):
        P["Body"].append(s.rbox((0.012, 0.13, z1 - z0), (xc + 0.087, ycol, (z0 + z1) / 2), r=0.004, seg=1))
    top_car = s.rbox((0.3, 0.34, 0.12), (xc, ycol, CEIL - 0.095), r=0.02, seg=2)
    s.groove(top_car, "Z", CEIL - 0.12, 0.005, 0.003)
    P["Body"].append(top_car)
    # the arm carriage on the column: a dark control panel with a display and two knobs on its front
    zc = 1.95
    cbox = s.rbox((0.26, 0.28, 0.44), (xc - 0.02, ycol, zc), r=0.03, seg=2)
    s.groove(cbox, "Z", zc - 0.13, 0.005, 0.003)
    P["Body"].append(cbox)
    P["AccentPanel"].append(s.rbox((0.2, 0.012, 0.17), (xc - 0.02, ycol - 0.143, zc + 0.06), r=0.006, seg=1))
    P["Eye"].append(s.rbox((0.13, 0.006, 0.07), (xc - 0.02, ycol - 0.15, zc + 0.08), r=0.002, seg=1))
    for dx in (-0.05, 0.05):
        P["Trim"].append(s.rcyl(0.015, 0.02, (xc - 0.02 + dx, ycol - 0.152, zc + 0.008), axis="Y", seg=12, r=0.004, bevel_seg=1))
    # the arm out over the table, the yoke down to the tube
    P["Body"].append(beam((xc - 0.1, ycol, 1.98), (xt - 0.07, ycol, 1.98), 0.16, 0.14, r=0.03, seg=2, seams=(0.12,)))
    P["Body"].append(s.rbox((0.12, 0.15, 0.13), (xt, ycol, 1.865), r=0.02, seg=2))
    # the tube housing (cream), steel bands near its ends, dark end caps
    tz = 1.68
    housing = s.loft([(-0.3, 0.14, 0.14), (-0.272, 0.16, 0.16), (0.272, 0.16, 0.16), (0.3, 0.14, 0.14)], seg=20, axis="Y",
                     loc=(xt, ycol, tz))
    P["Body"].append(housing)
    for sy in (-1, 1):
        P["Trim"].append(s.rcyl(0.167, 0.032, (xt, ycol + sy * 0.23, tz), axis="Y", seg=16, r=0.006, bevel_seg=1))
        P["AccentPanel"].append(s.rcyl(0.12, 0.03, (xt, ycol + sy * 0.302, tz), axis="Y", seg=16, r=0.01, bevel_seg=1))
        # the HV cable from the end cap, slung in a loop under the arm back to the carriage
        P["AccentCable"].append(s.tube([(xt, ycol + sy * 0.3, tz + 0.03), (xt + 0.03, ycol + sy * 0.38, tz - 0.08),
                                        (xt + 0.36, ycol + sy * 0.28, tz - 0.2), (xc - 0.12, ycol + sy * 0.1, 1.78)], 0.022, res=1, segments_per=5))
    # the collimator: a collar from the tube's port, the box (a little narrower at its top), handles, knobs, the window
    P["Body"].append(s.rcyl(0.085, 0.07, (xt, ycol, tz - 0.16), seg=16, r=0.01, bevel_seg=1))
    coll = s.rbox((0.3, 0.27, 0.19), (xt, ycol, 1.43), r=0.02, seg=2, taper=(0.86, 0.86))
    s.groove(coll, "Z", 1.39, 0.005, 0.003)
    P["AccentPanel"].append(coll)
    for sx in (-1, 1):
        P["Trim"].append(s.tube([(xt + sx * 0.135, ycol - 0.09, 1.43), (xt + sx * 0.19, ycol - 0.09, 1.43),
                                 (xt + sx * 0.19, ycol + 0.09, 1.43), (xt + sx * 0.135, ycol + 0.09, 1.43)], 0.012, res=1, smooth=False))
    for dx in (-0.06, 0.06):
        P["Trim"].append(s.rcyl(0.02, 0.024, (xt + dx, ycol - 0.135, 1.45), axis="Y", seg=12, r=0.005, bevel_seg=1))
    P["Eye"].append(s.rbox((0.18, 0.18, 0.008), (xt, ycol, 1.336), r=0.003, seg=1))
    # ---- the wall stand at the head end, facing the table
    xw, yw = xt, 1.44
    P["AccentKick"].append(s.rbox((0.5, 0.15, 0.03), (xw, yw, 0.015), r=0.01, seg=1))
    wcol = s.rbox((0.22, 0.14, 2.2), (xw, yw, 1.115), r=0.025, seg=2, vertical_only=True)
    s.groove(wcol, "X", xw, 0.008, 0.004)
    for z in (0.42, 1.92):                           # its cover sections
        s.groove(wcol, "Z", z, 0.006, 0.003)
    P["Body"].append(wcol)
    # a moulded cap on top, a wider plinth cover at the foot, the counterweight's access cover on the back with a
    # dark vent, the wall bracket at the top of the back
    P["Body"].append(s.rbox((0.25, 0.17, 0.05), (xw, yw, 2.225), r=0.02, seg=2))
    foot = s.rbox((0.27, 0.18, 0.14), (xw, yw, 0.1), r=0.02, seg=2)
    s.groove(foot, "Z", 0.1, 0.005, 0.003)
    P["Body"].append(foot)
    P["Body"].append(s.rbox((0.16, 0.012, 0.9), (xw, yw + 0.072, 1.0), r=0.005, seg=1))
    P["AccentPanel"].append(s.rbox((0.1, 0.012, 0.08), (xw, yw + 0.076, 0.68), r=0.003, seg=1))
    P["AccentRail"].append(s.rbox((0.14, 0.012, 0.2), (xw, yw + 0.074, 2.05), r=0.004, seg=1))
    hold = s.rbox((0.64, 0.14, 0.64), (xw, yw - 0.135, 1.35), r=0.03, seg=2)
    P["Body"].append(hold)
    det = s.rbox((0.52, 0.012, 0.52), (xw, yw - 0.204, 1.35), r=0.008, seg=2)
    s.inset_faces(det, s.facing((0, -1, 0), min_area=0.1), thickness=0.045, depth=-0.003)
    P["AccentDetector"].append(det)
    yf = yw - 0.209
    P["Eye"].append(s.rbox((0.3, 0.008, 0.006), (xw, yf, 1.35), r=0.001, seg=1))
    P["Eye"].append(s.rbox((0.006, 0.008, 0.3), (xw, yf, 1.35), r=0.001, seg=1))
    for sx in (-1, 1):
        P["Trim"].append(s.tube([(xw + sx * 0.31, yw - 0.135, 1.12), (xw + sx * 0.37, yw - 0.135, 1.12),
                                 (xw + sx * 0.37, yw - 0.135, 1.58), (xw + sx * 0.31, yw - 0.135, 1.58)], 0.013, res=1, smooth=False))
    # floor cable covers (grey rubber ramps) from the table's base to the wall stand and to the tube stand's rail: the
    # room's three units are wired together under them
    P["AccentKick"].append(s.rbox((0.12, 1.32, 0.012), (xt, (yt + 0.43 + yw - 0.09) / 2, 0.006), r=0.004, seg=1))
    P["AccentKick"].append(s.rbox((xc - 0.1 - (xt + 0.25) + 0.04, 0.12, 0.012), ((xt + 0.25 + xc - 0.1) / 2, yt + 0.2, 0.006),
                                  r=0.004, seg=1))
    # baked only: the rails' screws, a rating plate on the column, the detector's corner screws
    extra = shapebake.rivets([(xc + dx, rail_y + y, 0.025) for dx in (-0.07, 0.07) for y in (-1.0, -0.5, 0.0, 0.5, 1.0)], "Z", r=0.006, h=0.0012)
    extra.append(shapebake.plate((0.07, 0.045), (xc + 0.0851, ycol, 0.6), axis="X", r=0.004, proud=0.0009))
    extra += shapebake.rivets([(xw + dx, yw - 0.2045, 1.35 + dz) for dx in (-0.235, 0.235) for dz in (-0.235, 0.235)], "-Y", r=0.005, h=0.0012)
    for z0, z1 in ((0.7, 1.34), (CEIL - 0.49, CEIL - 0.19)):   # the column's access covers' screws
        extra += shapebake.rivets([(xc + 0.093, ycol + dy, z) for dy in (-0.05, 0.05) for z in (z0 + 0.025, z1 - 0.025)], "X",
                                  r=0.005, h=0.0012)
    extra += shapebake.rivets([(xw + dx, yw + 0.078, z) for dx in (-0.06, 0.06) for z in (0.58, 1.42)], "Y", r=0.005, h=0.0012)
    extra += shapebake.rivets([(xc + dx, rail_y + dy, CEIL - 0.035) for dx in (-0.115, 0.115) for dy in (-1.1, 0.3, 1.1)], "-Z",
                              r=0.007, h=0.002)       # the mount plates' bolts
    shapebake.detail("xray_machine", extra, waves=0.0002, wavy=("Body",))
    return export("xray_machine", P)


# --------------------------------------------------------------------------- the crash cart

def moulded_shelf(zb, h=0.06):
    """A moulded plastic cart shelf 0.6 x 0.46: a deep tray with rounded lips 25 mm wide, a recessed label panel in
    the front lip, bosses at the corners where the posts go through and two ribs under its floor."""
    outer = s.rbox((0.6, 0.46, h), (0, 0, zb + h / 2), r=0.02, seg=2)
    cut = s.rbox((0.55, 0.41, h), (0, 0, zb + 0.014 + h / 2), r=0.03, seg=1, vertical_only=True)
    bm = s.boolean(outer, cut, "DIFFERENCE")
    s.bevel_edges(bm, 0.003, 1, angle=50)
    out = [bm]
    out.append(s.rbox((0.34, 0.006, h * 0.5), (0, -0.2305, zb + h * 0.52), r=0))   # the label panel's rim (rounded in the bake)
    for sx in (-1, 1):
        for sy in (-1, 1):
            out.append(s.lathe([(0.0, zb - 0.004), (0.028, zb - 0.004), (0.028, zb + h - 0.011), (0.022, zb + h - 0.005), (0.0, zb + h - 0.005)],
                               seg=8, loc=(sx * 0.262, sy * 0.192, 0)))
    for y in (-0.1, 0.1):
        out.append(s.rbox((0.54, 0.014, 0.024), (0, y, zb - 0.008), r=0))
    return out


def model_crash_cart():
    """Server-room crash cart (the KVM cart wheeled up to a dead server): a utility cart of three moulded grey plastic
    shelves with deep rounded lips and corner bosses on four steel posts, 100 mm black castors, a steel push handle
    at the back; a 19" monitor on a VESA pole clamped at the back of the top shelf, a keyboard and a mouse in front of
    it, a power strip under the top shelf, a coil of KVM cable on the middle shelf, a small UPS on the bottom one.
    0.6 x 0.46, 1.1 to the monitor's top; the top shelf's floor at 0.81 with its middle clear (Furnisher's item).
    The keyboard and the mouse are spots, not geometry the cart keeps (LooseGamekeyboard0, LooseMouse0:
    Items.PropSpots — the game takes them off and now and then lays the real thing there); no drawers, no doors.

    What reads at 3–5 m: the three pale shelves stacked on thin bright posts, the black monitor on its pole, the black
    wheels and the dark things on the shelves."""
    P = {k: [] for k in ("Body", "AccentPost", "AccentCaster", "AccentDevice", "AccentCable", "Eye")}
    zs = (0.115, 0.45, 0.796)                       # the shelves' bottoms (the top one's floor at 0.81)
    for zb in zs:
        P["Body"] += moulded_shelf(zb)
    # the posts through the corner bosses, black caps on the front two, the push handle on the back two
    for sx in (-1, 1):
        for sy in (-1, 1):
            P["AccentPost"].append(s.rcyl(0.016, 0.77, (sx * 0.262, sy * 0.192, 0.105 + 0.385), seg=10, r=0.003, bevel_seg=1))
        P["AccentCaster"].append(s.rcyl(0.019, 0.025, (sx * 0.262, -0.192, 0.885), seg=10, r=0.006, bevel_seg=1))
    P["AccentPost"].append(s.tube([(-0.262, 0.192, 0.865), (-0.262, 0.226, 0.935), (0.262, 0.226, 0.935), (0.262, 0.192, 0.865)],
                                  0.013, res=1, smooth=False))
    # castors: a wheel with its hub, a fork, a swivel plate up into the bottom shelf's boss
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 0.255, sy * 0.172
            P["AccentCaster"].append(s.rcyl(0.05, 0.032, (x, y, 0.05), axis="X", seg=12, r=0.008, bevel_seg=1))
            P["AccentCaster"].append(s.rbox((0.046, 0.05, 0.06), (x, y + 0.012, 0.085), r=0.01, seg=1))
            P["AccentPost"].append(s.lathe([(0.0, 0.112), (0.03, 0.112), (0.03, 0.124), (0.0, 0.124)], seg=10, loc=(x, y + 0.012, 0)))
    # the monitor on its pole at the back of the top shelf
    zf = 0.81
    P["AccentDevice"].append(s.rbox((0.12, 0.09, 0.014), (0, 0.16, zf + 0.005), r=0.005, seg=1))
    P["AccentPost"].append(s.rcyl(0.018, 0.2, (0, 0.165, zf + 0.1), seg=10, r=0.003, bevel_seg=1))
    mon = s.rbox((0.43, 0.044, 0.275), (0, 0.132, 0.962), r=0.01, seg=2)
    P["AccentDevice"].append(mon)
    P["AccentDevice"].append(s.rbox((0.24, 0.05, 0.18), (0, 0.163, 0.962), r=0.02, seg=2))
    P["Eye"].append(s.rbox((0.405, 0.004, 0.235), (0, 0.1105, 0.968), r=0.001, seg=1))
    # the keyboard and the mouse in front (spots: only their bounds matter); the middle stays clear
    kx, ky, kw, kd = -0.035, -0.14, 0.44, 0.14
    kb = s.rbox((kw, kd, 0.022), (kx, ky, zf + 0.009), r=0.006, seg=1)
    s.inset_faces(kb, s.facing((0, 0, 1), min_area=0.02), thickness=0.012, depth=-0.006)
    P["LooseGamekeyboard0"] = [kb]
    P["LooseMouse0"] = [s.loft([(0.0, 0.03, 0.05, 2.6), (0.018, 0.031, 0.052, 2.5), (0.03, 0.016, 0.03, 2.2), (0.036, 0.0, 0.0)],
                               seg=12, loc=(kx + kw / 2 + 0.06, ky + 0.01, zf - 0.002))]
    # the power strip under the top shelf, the cable coil on the middle shelf with its tail, the UPS at the bottom
    P["AccentDevice"].append(s.rbox((0.34, 0.05, 0.042), (0, 0.17, zs[2] - 0.016), r=0.008, seg=1))
    P["AccentCable"].append(revolve([(0.055, 0.0), (0.063, -0.016), (0.087, -0.016), (0.095, 0.0), (0.087, 0.016), (0.063, 0.016)], seg=20,
                                    loc=(0.15, 0.03, zs[1] + 0.014 + 0.014)))
    P["AccentCable"].append(s.tube([(0.2, -0.03, zs[1] + 0.024), (0.21, -0.12, zs[1] + 0.02), (0.23, -0.2, zs[1] + 0.06),
                                    (0.23, -0.22, zs[1] + 0.02)], 0.006, res=1, segments_per=4))
    ups = s.rbox((0.17, 0.3, 0.2), (-0.13, 0.02, zs[0] + 0.012 + 0.1), r=0.012, seg=2)
    s.groove(ups, "Y", -0.105, 0.005, 0.003)
    P["AccentDevice"].append(ups)
    # baked only: the asset tag on the front lip, the UPS's buttons, the monitor's buttons
    extra = [shapebake.plate((0.08, 0.025), (0, -0.2335, zs[1] + 0.03), axis="-Y", r=0.003, proud=0.0009)]
    extra += shapebake.rivets([(x, 0.1095, 0.836) for x in (0.12, 0.14, 0.16)], "-Y", r=0.004, h=0.0012)
    shapebake.detail("crash_cart", extra, waves=0.0003, wavy=("Body",))
    return export("crash_cart", P)


MODELS = {
    "surgical_table": model_surgical_table,
    "surgical_lights": model_surgical_lights,
    "xray_machine": model_xray_machine,
    "crash_cart": model_crash_cart,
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
