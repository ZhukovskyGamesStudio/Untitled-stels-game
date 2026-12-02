"""Control-room and work-floor desks modelled as the things they are, not as slabs on boxes: the supervisor's
sit-stand station and the operators' console of the control room, the copy room's / workshop's work bench and the
lobby's information kiosk.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/control_desks.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=supervisor_desk,console_desk,work_table,info_kiosk bakes
      their own maps with them — shapebake.py; info_kiosk is in shapebake.PILOT and bakes anyway)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Object names are material roles: Body (the piece's laminate or main
shell), Accent… (steel, plastic, rubber, glass, cardboard: a part of another material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces), Trim… (bright steel, paper), Eye (a screen's glass and lamps: ScreenFaces fits a
picture on each screen-sized face), Keys… (keyboard.py). None of the four has moving parts (no BodyDoor / BodyDrawer:
the console's bay fronts are fixed panels). The models used to be made by rooms2_tech.py (supervisor desk, work table),
rooms_paper.py (console desk) and rooms2_work.py (info kiosk); the heights Furnisher puts loot on are kept.
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import keyboard  # noqa: E402
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


def export(filename, parts):
    """The parts (name -> shapes) as objects, with whatever else is in the scene (keyboards), meshfix (furniture
    stands on the floor), then the FBX into <root>/Props/."""
    import bpy
    for name, bms in parts.items():
        if bms:
            s.part(name, bms)
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- helpers

def prism(profile, x0, x1, r=0.01, seg=2):
    """A solid of the (y, z) profile polygon (counter-clockwise seen from +X) extruded from x0 to x1, edges rounded."""
    bm = bmesh.new()
    a = [bm.verts.new((x0, y, z)) for y, z in profile]
    b = [bm.verts.new((x1, y, z)) for y, z in profile]
    n = len(profile)
    for k in range(n):
        bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bm.faces.new(a[::-1])
    bm.faces.new(b)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if r:
        s.bevel_edges(bm, r, seg, angle=30)
    return bm


def flat_monitor(w, h, depth=0.03, chin=0.022, neck=0.06):
    """A flat monitor round its own glass centre (the glass faces -Y at y 0): a thin housing with a narrow bezel and a
    deeper chin, a rounded hump on its back and a VESA block behind the hump (`neck` long: an arm or a pole takes it).
    Returns (housing parts, glass); place both with s.place."""
    housing = [s.rbox((w, depth, h), (0, depth / 2, 0), r=0.006, seg=1),
               s.rbox((w * 0.6, 0.03, h * 0.55), (0, depth + 0.01, 0.0), r=0.012, seg=1),
               s.rbox((0.075, neck, 0.075), (0, depth + 0.02 + neck / 2, 0.0), r=0.008, seg=1)]
    gw, gh = w - 0.022, h - 0.011 - chin
    glass = s.rbox((gw, 0.004, gh), (0, -0.001, (chin - 0.011) / 2), r=0.0008, seg=1)
    return housing, glass


def placed(bms, loc, rot):
    for b in bms:
        s.place(b, loc, rot)
    return bms


def desk_phone(x, y, z0, yaw=0.0):
    """A desk phone on the top z0: a wedge body, the handset in its cradle, a key field (dark) and a small display."""
    body = [s.rbox((0.2, 0.19, 0.05), (0, 0, 0.022), r=0.012, seg=2, taper=(1.0, 0.7)),
            s.rbox((0.055, 0.2, 0.034), (-0.06, -0.004, 0.058), r=0.015, seg=2)]
    display = s.rbox((0.06, 0.03, 0.006), (0.045, 0.045, 0.045), r=0.002, seg=1, rot=(math.radians(-16), 0, 0))
    placed(body, (x, y, z0), (0, 0, yaw))
    s.place(display, (x, y, z0), (0, 0, yaw))
    return body, display


def ream(x, y, z, yaw=0.0, h=0.048):
    """A ream of A4 in its wrapper: 210 x 297, soft corners."""
    return s.rbox((0.21, 0.297, h - 0.002), (x, y, z + h / 2), r=0.006, seg=1, rot=(0, 0, yaw))


def slats(cx, y_face, cz, w, h, n, part, back_part, facing=-1):
    """A louvred vent on a face looking along facing * Y at y_face: n slats leaning 30° in a dark recess (back_part)."""
    back_part.append(s.rbox((w + 0.004, 0.006, h + 0.004), (cx, y_face - facing * 0.002, cz), r=0.0015, seg=1))
    pitch = h / n
    for k in range(n):
        z = cz - h / 2 + pitch * (k + 0.5)
        part.append(s.rbox((w, 0.006, pitch * 0.62), (cx, y_face + facing * 0.002, z), r=0.0, rot=(facing * math.radians(30), 0, 0)))


# --------------------------------------------------------------------------- the supervisor desk

def loose_mouse(name, x, y, z):
    """A loose mouse's spot (PropSpots: the game takes it off the model and now and then puts a real thing there): the
    body of keyboard.py's mouse, its middle at x, y on the desk top z, as a part of its own."""
    body = s.loft([(0.0, 0.029, 0.054, 2.6), (0.012, 0.031, 0.056, 2.5), (0.026, 0.027, 0.047, 2.3, 0, 0.004),
                   (0.034, 0.016, 0.03, 2.2, 0, 0.008), (0.0365, 0.0, 0.0, 2, 0, 0.01)], seg=24)
    s.groove(body, "X", 0.0, 0.0012, 0.0014)
    s.place(body, (x, y, z))
    return s.part(name, [body])


def model_supervisor_desk():
    """Control-room supervisor station 1.8 x 0.8, its top at standing height 1.10 (as before: Furnisher's loot lies at
    1.105, 0.2 in front of the middle): an electric sit-stand desk of the technical-furniture kind. A 25 mm pale
    laminate top with a dark soft-PU comfort edge along the front (the armrest of a 12-hour shift: the dark line that
    draws the desk from across the room), a satin-aluminium infrastructure rail along the back with flip lids, a dark
    shadow gap between the two; under it a graphite steel frame — two three-stage telescoping columns (each stage
    slimmer: the steps read as a lift desk) on long feet with glides, side brackets and a crossbeam, the motor
    controller and the up/down paddle under the front edge; a perforated steel modesty panel hung at the back; a cable
    tray under the top and a cable spine down to the floor. On it: two monitors on a beam of a pole clamped to the
    rail (toed in), a loose keyboard and mouse (LooseGamekeyboard0, LooseMouse0), a desk phone, a gooseneck paging
    microphone. What reads at 3-6 m: the dark front edge under the pale top, the stepped columns on their feet, the monitors floating on the beam, the
    microphone's curve, the perforated panel's shade at the back."""
    top_z, t = 1.10, 0.025
    p = {k: [] for k in ("Body", "AccentEdge", "TrimRail", "AccentKick", "AccentFrame", "AccentGlide", "AccentPanel",
                         "AccentTray", "AccentCable", "AccentMonitor", "AccentPhone", "AccentMic", "Eye")}
    det = []
    # --- the top: the laminate (y -0.378 .. 0.285), its comfort edge at the front, the rail at the back
    p["Body"].append(s.rbox((1.792, 0.663, t), (0, (-0.378 + 0.285) / 2, top_z - t / 2), r=0.004, seg=2))
    p["AccentEdge"].append(s.rbox((1.8, 0.03, 0.036), (0, -0.385, top_z + 0.001 - 0.018), r=0.013, seg=3))   # (into the top 7 mm)
    p["AccentEdge"] += [s.rbox((0.006, 0.66, t + 0.0004), (sx * 0.897, -0.045, top_z - t / 2 - 0.0002), r=0.0015, seg=1) for sx in (-1, 1)]
    rail = s.rbox((1.8, 0.105, 0.02), (0, 0.3475, top_z - 0.01), r=0.004, seg=1)
    for x in (-0.6, 0.0, 0.6):                                      # the flip lids' seams
        s.groove(rail, "X", x, 0.005, 0.003)
    p["TrimRail"].append(rail)
    p["AccentKick"].append(s.rbox((1.79, 0.016, 0.012), (0, 0.29, top_z - 0.014), r=0.002, seg=1))   # dark under the gap
    det += [shapebake.plate((0.05, 0.012), (x, 0.315, top_z), axis="Z", r=0.004, proud=0.0007) for x in (-0.3, 0.3, -0.9 + 0.3, 0.9 - 0.3)]
    # --- the frame: feet, three-stage columns, side brackets, crossbeam
    under = top_z - t
    for sx in (-1, 1):
        x = sx * 0.72
        p["AccentFrame"].append(s.rbox((0.07, 0.74, 0.042), (x, 0, 0.0305), r=0.012, seg=1))                      # foot 9.5 .. 51.5 mm
        p["AccentFrame"].append(s.rbox((0.085, 0.22, 0.03), (x, 0.03, 0.058), r=0.01, seg=1))                     # its boss at the column
        p["AccentGlide"] += [s.rcyl(0.02, 0.013, (x, y, 0.0065), seg=10, r=0.003, bevel_seg=1) for y in (-0.33, 0.33)]
        for (w, d, z0, z1) in ((0.095, 0.07, 0.06, 0.53), (0.083, 0.06, 0.51, 0.81), (0.072, 0.05, 0.79, under - 0.03)):
            p["AccentFrame"].append(s.rbox((w, d, z1 - z0), (x, 0.03, (z0 + z1) / 2), r=0.008, seg=1))
        p["AccentFrame"].append(s.rbox((0.06, 0.66, 0.035), (x, -0.02, under - 0.0155), r=0.006, seg=1))        # bracket, 2 mm into the top
        det += shapebake.rivets([(x, -0.0201 - 0.33, under - 0.0155)], "-Y", r=0.006, h=0.0015)
        det += shapebake.rivets([(x + d * 0.022, yy, 0.0726) for d in (-1, 1) for yy in (-0.06, 0.12)], "Z", r=0.005, h=0.0012)
    p["AccentFrame"].append(s.rbox((1.5, 0.05, 0.04), (0, 0.06, under - 0.035), r=0.006, seg=2))                   # crossbeam
    p["AccentFrame"].append(s.rcyl(0.019, 1.36, (0, 0.0, 0.24), axis="X", seg=12, r=0.004, bevel_seg=1))          # the foot rail (a standing desk's)
    p["AccentGlide"].append(s.rcyl(0.024, 0.5, (0, 0.0, 0.24), axis="X", seg=12, r=0.005, bevel_seg=1))         # its rubber sleeve
    # the motor controller under the top, the paddle under the front edge (its front 5 mm behind the comfort edge's)
    p["AccentKick"].append(s.rbox((0.24, 0.12, 0.048), (0.28, 0.13, under - 0.022), r=0.008, seg=2))
    p["AccentKick"].append(s.rbox((0.13, 0.06, 0.024), (0.62, -0.345, under - 0.009), r=0.008, seg=2))
    det += [shapebake.plate((0.028, 0.02), (0.62 + d * 0.03, -0.345, under - 0.021), axis="-Z", r=0.006, proud=0.0012) for d in (-1, 1)]
    # --- the modesty panel: perforated sheet steel hung from the top's underside, a folded rib along it
    panel = s.rbox((1.36, 0.012, 0.32), (0, 0.31, under - 0.16 + 0.002), r=0.004, seg=2)
    s.groove(panel, "Z", under - 0.27, 0.006, 0.0025)
    p["AccentPanel"].append(panel)
    for col in range(22):
        for row in range(4):
            det.append(shapebake.plate((0.03, 0.01), (-0.6 + col * (1.2 / 21), 0.304, under - 0.07 - row * 0.042), axis="-Y", r=0.004, proud=0.0009))
    # --- the cable tray (steel, open top) on two hangers, the spine out of it down to the floor
    p["AccentTray"] += s.tray(-0.55, 0.45, 0.13, 0.28, under - 0.105, 0.09, t=0.004, r=0.0)
    p["AccentTray"] += [s.rbox((0.025, 0.005, 0.034), (x, 0.2815, under - 0.015), r=0.001, seg=1) for x in (-0.45, 0.35)]
    p["AccentCable"].append(s.tube([(0.4, 0.21, under - 0.09), (0.58, 0.14, under - 0.2), (0.635, 0.115, under - 0.32),
                                    (0.64, 0.115, 0.3), (0.64, 0.115, 0.012)], 0.022, res=1, segments_per=4, smooth=False))
    det += [shapebake.plate((0.05, 0.05), (0.64, 0.115, 0.012), axis="Z", r=0.01, proud=0.001)]
    # --- the monitors: a pole clamped through the rail, a beam, two screens toed in 8°
    p["AccentMonitor"].append(s.rbox((0.075, 0.075, 0.03), (0, 0.35, top_z + 0.013), r=0.008, seg=2))
    p["AccentMonitor"].append(s.rcyl(0.018, 0.37, (0, 0.35, top_z + 0.185), seg=16, r=0.004, bevel_seg=1))
    p["AccentMonitor"].append(s.rbox((0.76, 0.04, 0.04), (0, 0.318, 1.37), r=0.008, seg=2))
    p["AccentMonitor"].append(s.rcyl(0.024, 0.02, (0, 0.35, top_z + 0.375), seg=16, r=0.006, bevel_seg=2))      # the pole's cap
    for sx in (-1, 1):
        housing, glass = flat_monitor(0.55, 0.33, neck=0.065)
        rot = (0, 0, -sx * math.radians(8))
        p["AccentMonitor"] += placed(housing, (sx * 0.3, 0.2, 1.37), rot)
        p["Eye"].append(s.place(glass, (sx * 0.3, 0.2, 1.37), rot))
    # --- a desk phone at the back right, a gooseneck microphone at the back left
    body, display = desk_phone(0.64, 0.12, top_z, yaw=math.radians(-12))
    p["AccentPhone"] += body
    p["Eye"].append(display)
    mx, my = -0.64, 0.16
    p["AccentMic"].append(s.lathe([(0.0, top_z - 0.002), (0.06, top_z - 0.002), (0.062, top_z + 0.01), (0.05, top_z + 0.028),
                                   (0.02, top_z + 0.036), (0.012, top_z + 0.05), (0.0, top_z + 0.05)], seg=16, loc=(mx, my, 0)))
    neck = [(mx, my, top_z + 0.04), (mx, my - 0.005, top_z + 0.2), (mx + 0.01, my - 0.05, top_z + 0.32), (mx + 0.02, my - 0.13, top_z + 0.35)]
    p["AccentMic"].append(s.tube(neck, 0.0075, res=1, segments_per=4))
    p["AccentMic"].append(s.rcyl(0.013, 0.075, (mx + 0.022, my - 0.16, top_z + 0.345), axis="Y", seg=14, r=0.004, bevel_seg=1,
                                 rot=(math.radians(-12), 0, 0)))
    p["Eye"].append(s.rbox((0.01, 0.012, 0.006), (mx + 0.03, my + 0.02, top_z + 0.022), r=0.0, rot=(math.radians(-30), 0, 0)))  # its talk lamp
    # a loose desk keyboard and mouse: loose things of the game (PropSpots takes them off and now and then puts a real
    # keyboard there): parts of their own, and the top is baked as if they were not there
    keyboard.add("LooseGamekeyboard0", (-0.08, -0.03, top_z), light=False, mouse=0.0)
    loose_mouse("LooseMouse0", -0.08 + 0.31, -0.03 - 0.012, top_z)
    shapebake.SWAPPED["supervisor_desk"] = ("Loose",)
    shapebake.detail("supervisor_desk", det, waves=0.0003, wavy=("AccentPanel",))
    return export("supervisor_desk", p)


# --------------------------------------------------------------------------- the console desk

TOP = 0.918                                   # the work top (LevelMetrics.DeskTop)
SLOPE = ((0.03, 0.94), (0.37, 1.10))          # the control strip, front-low and back-high (y, z)


def on_slope(t, x, size, lift=0.0):
    """(loc, rot) for a box of `size` lying on the slanted control strip at fraction t, sunk 3 mm into it."""
    (y0, z0), (y1, z1) = SLOPE
    a = math.atan2(z1 - z0, y1 - y0)
    ny, nz = -math.sin(a), math.cos(a)
    off = size[2] / 2 - 0.003 + lift
    return (x, y0 + (y1 - y0) * t + ny * off, z0 + (z1 - z0) * t + nz * off), (a, 0, 0)


def model_console_desk():
    """Control-room operator console 2.4 x 0.9 for two operators at the front (-Y), its work top at 0.918 (the office
    desks' height: LevelMetrics.DeskTop). Built like the technical consoles of real control rooms: two 25 mm graphite
    steel end frames cut to the console's section (the work top, the slanted control strip, the cap — the console's
    profile reads from the side), a pale laminate work top between them with a dark soft-PU armrest edge along the
    front, behind it a turret: the slanted control strip with three dark instrument panels (button rows and lamps) and a
    cap carrying three monitors on poles (the outer ones turned in); a dark cable trough where the work top meets the
    turret; under the top a closed equipment bay at each end — a graphite front panel with a louvred vent and a lock
    over a dark reveal (fixed: the console has no moving parts), a dark plinth set back; a closed back with a kick strip
    shuts the knee space. On it two keyboards and mice and a desk phone. What reads at 3-6 m: the dark frames and
    armrest framing the pale top, the lit strip of panels under the three screens, the dark bays with their vents."""
    p = {k: [] for k in ("Body", "AccentEnd", "AccentEdge", "AccentBay", "AccentKick", "AccentPanel", "AccentMonitor",
                         "AccentPhone", "TrimLock", "Eye")}
    det = []
    xi = 1.175                                                     # the end frames' inner faces
    (y0, z0), (y1, z1) = SLOPE
    # --- the end frames: the console's section, standing 8 mm proud of what they frame
    prof = [(-0.39, 0.002), (0.447, 0.002), (0.447, z1 + 0.008), (y1, z1 + 0.008), (y0, z0 + 0.008), (0.0, z0 + 0.008),
            (0.0, TOP + 0.008), (-0.447, TOP + 0.008), (-0.447, TOP - 0.07)]
    for sx in (-1, 1):
        a, b = (xi, 1.198) if sx > 0 else (-1.198, -xi)
        p["AccentEnd"].append(prism(prof, a, b, r=0.007, seg=2))
        det += shapebake.rivets([(sx * 1.2, y, z) for y, z in ((-0.3, 0.85), (0.35, 0.85), (0.35, 0.12), (-0.3, 0.12))],
                                "X" if sx > 0 else "-X", r=0.006, h=0.0012)
    # --- the work top, the armrest edge, the turret with its strip and cap, the trough between top and turret
    p["Body"].append(s.rbox((2 * xi + 0.004, 0.432, 0.03), (0, -0.2, TOP - 0.015), r=0.004, seg=2))           # y -0.416 .. 0.016
    p["AccentEdge"].append(s.rbox((2 * xi + 0.004, 0.042, 0.042), (0, -0.429, TOP - 0.014), r=0.016, seg=3))
    turret = prism([(0.0, TOP - 0.025), (0.44, TOP - 0.025), (0.44, z1), (y1, z1), (y0, z0), (0.0, z0)], -xi - 0.002, xi + 0.002,
                   r=0.006, seg=2)
    p["Body"].append(turret)
    p["AccentKick"].append(s.rbox((2 * xi, 0.022, 0.012), (0, 0.004, TOP - 0.0045), r=0.002, seg=1))      # the trough (2 mm into both)
    # the back: a panel from the kick to the turret's underside, a kick strip; a seam halfway (two sheets)
    back = s.rbox((2 * xi + 0.004, 0.02, TOP - 0.025 - 0.1 + 0.008), (0, 0.425, 0.1 + (TOP - 0.025 - 0.1) / 2 + 0.002), r=0.003, seg=1)
    s.groove(back, "X", 0.0, 0.005, 0.003)
    p["Body"].append(back)
    p["AccentKick"].append(s.rbox((2 * xi + 0.004, 0.03, 0.104), (0, 0.418, 0.052), r=0.003, seg=1))
    # two service panels on the back (the side a console in the middle of the room shows): a vent, a cable gland, screws
    for x in (-0.5, 0.5):
        p["AccentBay"].append(s.rbox((0.7, 0.012, 0.56), (x, 0.439, 0.5), r=0.004, seg=1))
        slats(x, 0.445, 0.68, 0.5, 0.12, 5, p["AccentBay"], p["AccentKick"], facing=1)
        p["AccentKick"].append(s.rcyl(0.035, 0.014, (x + 0.22, 0.446, 0.3), axis="Y", seg=14, r=0.004, bevel_seg=1))
        det += shapebake.rivets([(x + dx * 0.33, 0.445, z) for dx in (-1, 1) for z in (0.25, 0.75)], "Y", r=0.005, h=0.0012)
    # the control strip: three dark instrument panels, button rows and lamps (Eye), a steel rail along its top
    for x in (-0.68, 0.0, 0.68):
        size = (0.56, 0.26, 0.012)
        loc, rot = on_slope(0.47, x, size)
        p["AccentPanel"].append(s.rbox(size, loc, r=0.004, seg=1, rot=rot))
        for row, tt in enumerate((0.32, 0.47, 0.62)):
            for k in range(4):
                bsize = (0.05, 0.03, 0.012) if row else (0.034, 0.02, 0.012)
                bl, br = on_slope(tt, x - 0.18 + k * 0.12, bsize, lift=0.009)
                p["Eye"].append(s.rbox(bsize, bl, r=0.0, rot=br))
    loc, rot = on_slope(0.08, 0.0, (2 * xi - 0.1, 0.02, 0.008))
    p["Eye"].append(s.rbox((2 * xi - 0.1, 0.02, 0.008), loc, r=0.002, seg=1, rot=rot))                     # the status strip
    # --- the equipment bays at the ends: a carcass, a dark reveal, a graphite front with a vent and a lock, a plinth
    for sx in (-1, 1):
        x = sx * (xi - 0.17)
        p["Body"].append(s.rbox((0.34, 0.815, TOP - 0.03 - 0.094 + 0.006), (x, 0.01, 0.094 + (TOP - 0.03 - 0.094) / 2 + 0.002), r=0.004, seg=1))
        p["AccentKick"].append(s.rbox((0.334, 0.006, 0.79), (x, -0.4, 0.1 + 0.395), r=0.0015, seg=1))     # the reveal
        p["AccentKick"].append(s.rbox((0.3, 0.74, 0.096), (x, 0.03, 0.048), r=0.003, seg=1))                 # plinth, 4 cm back
        face = -0.425
        p["AccentBay"].append(s.rbox((0.322, 0.024, 0.762), (x, face + 0.012, 0.105 + 0.381), r=0.005, seg=2))
        slats(x, face, 0.72, 0.24, 0.15, 6, p["AccentBay"], p["AccentKick"])
        slats(x, face, 0.27, 0.24, 0.15, 6, p["AccentBay"], p["AccentKick"])
        p["TrimLock"].append(s.rcyl(0.011, 0.012, (x - sx * 0.12, face - 0.003, 0.5), axis="Y", seg=10, r=0.002, bevel_seg=1))
        det += shapebake.rivets([(x + dx * 0.14, face, z) for dx in (-1, 1) for z in (0.13, 0.84)], "-Y", r=0.005, h=0.0012)
        det.append(shapebake.plate((0.08, 0.025), (x, face, 0.5), axis="-Y", r=0.004, proud=0.001))       # the bay's label
    # --- three monitors on poles from the cap, the outer ones turned in 18°
    for cx, yaw in ((-0.64, math.radians(18)), (0.0, 0.0), (0.64, math.radians(-18))):
        housing, glass = flat_monitor(0.56, 0.33, depth=0.03, neck=0.05)
        tilt = (math.radians(-5), 0, 0)
        for b in housing + [glass]:
            s.place(b, rot=tilt)
        pole = s.rcyl(0.017, 0.19, (0, 0.093, -0.085), seg=12, r=0.003, bevel_seg=1)
        foot = s.rbox((0.1, 0.07, 0.016), (0, 0.093, -0.17), r=0.006, seg=2)
        rot = (0, 0, yaw)
        p["AccentMonitor"] += placed(housing + [pole, foot], (cx, 0.305, 1.265), rot)
        p["Eye"].append(s.place(glass, (cx, 0.305, 1.265), rot))
    # --- the phone at the right end, two keyboards
    body, display = desk_phone(0.95, -0.15, TOP, yaw=math.radians(10))
    p["AccentPhone"] += body
    p["Eye"].append(display)
    for k, x in enumerate((-0.44, 0.36)):
        keyboard.add(f"Keys{k}", (x, -0.11, TOP), light=False, mouse=0.3)
    shapebake.detail("console_desk", det, waves=0.0002, wavy=("AccentBay",))
    return export("console_desk", p)


# --------------------------------------------------------------------------- the work table

def model_work_table():
    """Work bench 1.6 x 0.8 of the copy room, the lab and the workshop, its top at 0.918 (LevelMetrics.DeskTop: the
    spot Furnisher puts loot on, and a jump up — it is a climbing piece). An industrial bench: a 38 mm maple
    butcher-block top of glued strips (the glue lines run its length), on a welded frame of 50 mm square steel tube in
    blue-grey powder coat — four legs on levelling feet, an apron rail all round under the top, a lower shelf of folded
    sheet (a tray with its rim) 17 cm off the floor; on the shelf two cardboard archive boxes and a stack of reams; on the
    top a rotary paper trimmer at the left end, a pile of reams at the right, a power strip along the back edge with its
    cord down the back. The middle of the top stays clear for loot. What reads at 3-6 m: the warm top's thickness
    over the dark apron, the four legs and the shelf rim, the boxes under it, the paper and the trimmer at the ends."""
    top_z, t = 0.918, 0.038
    p = {k: [] for k in ("Body", "AccentFrame", "AccentGlide", "AccentBox", "TrimPaper", "AccentTrimmer", "TrimRail",
                         "AccentKick")}
    det = []
    # --- the butcher block: glue lines every 4.4 cm along its length, on the top and both long edges (baked)
    p["Body"].append(s.rbox((1.6, 0.8, t), (0, 0, top_z - t / 2), r=0.006, seg=2))
    for k in range(1, 18):
        y = -0.4 + k * (0.8 / 18)
        det.append(shapebake.plate((1.585, 0.0025), (0, y, top_z), axis="Z", r=0.001, proud=0.0005))
    for sx in (-1, 1):
        det += [shapebake.plate((0.0025, t - 0.01), (sx * 0.8, -0.4 + k * (0.8 / 18), top_z - t / 2), axis="X" if sx > 0 else "-X",
                                r=0.001, proud=0.0005) for k in range(1, 18)]
    under = top_z - t
    # --- the frame: legs, apron, shelf
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 0.745, sy * 0.345
            p["AccentFrame"].append(s.rbox((0.05, 0.05, under - 0.02 + 0.003), (x, y, 0.02 + (under - 0.02) / 2 + 0.0015), r=0.005, seg=1))
            p["AccentGlide"].append(s.rcyl(0.026, 0.012, (x, y, 0.006), seg=10, r=0.003, bevel_seg=1))       # the levelling foot's pad
            p["AccentGlide"].append(s.rcyl(0.008, 0.016, (x, y, 0.018), seg=6, r=0.001, bevel_seg=1))        # its screw, into the leg
    for sy in (-1, 1):                                               # the long apron rails (C channel: a lip at the bottom)
        p["AccentFrame"].append(s.rbox((1.47, 0.03, 0.075), (0, sy * 0.345, under - 0.0375 + 0.002), r=0.004, seg=1))
        p["AccentFrame"].append(s.rbox((1.47, 0.012, 0.012), (0, sy * 0.345 - sy * 0.018, under - 0.069), r=0.003, seg=1))
    for sx in (-1, 1):
        p["AccentFrame"].append(s.rbox((0.03, 0.66, 0.075), (sx * 0.745, 0, under - 0.0375 + 0.001), r=0.004, seg=1))
    shelf = s.rbox((1.52, 0.72, 0.025), (0, 0, 0.1725), r=0.004, seg=2)
    s.inset_faces(shelf, s.facing((0, 0, 1), min_area=0.5, tol=0.95), thickness=0.025, depth=-0.012)
    p["AccentFrame"].append(shelf)
    for sx in (-1, 1):                                               # the shelf's side rails, leg to leg
        p["AccentFrame"].append(s.rbox((0.03, 0.66, 0.04), (sx * 0.745, 0, 0.16), r=0.004, seg=1))
    shelf_top = 0.185 - 0.012
    # --- on the shelf: two archive boxes (a lid with its rim, a hand hole), a stack of reams
    for x, yaw in ((-0.44, 0.03), (0.06, -0.04)):
        box = s.rbox((0.4, 0.32, 0.25), (x, 0.03, shelf_top + 0.125 - 0.002), r=0.006, seg=1, rot=(0, 0, yaw))
        lid = s.rbox((0.41, 0.33, 0.045), (x, 0.03, shelf_top + 0.25 - 0.018), r=0.006, seg=1, rot=(0, 0, yaw))
        p["AccentBox"] += [box, lid]
        p["AccentKick"].append(s.rbox((0.09, 0.012, 0.03), (x - math.sin(yaw) * 0.0, 0.03 - 0.16 - 0.002, shelf_top + 0.16), r=0.008, seg=1,
                                      rot=(0, 0, yaw)))
    z = shelf_top - 0.002
    for k, yaw in enumerate((0.0, 0.05, -0.04)):
        p["TrimPaper"].append(ream(0.5, -0.02, z, yaw + math.pi / 2))
        z += 0.048 - 0.001
    # --- on the top: the rotary trimmer at -X, a pile of reams at +X, the power strip at the back
    tx = -0.69
    base = s.rbox((0.17, 0.46, 0.018), (tx, -0.02, top_z + 0.009 - 0.002), r=0.006, seg=2)
    s.groove(base, "X", tx - 0.03, 0.004, 0.002)                    # the cutting strip
    p["AccentTrimmer"].append(base)
    p["TrimRail"].append(s.rbox((0.03, 0.46, 0.022), (tx + 0.055, -0.02, top_z + 0.016 + 0.011 - 0.004), r=0.005, seg=2))
    p["AccentKick"].append(s.rbox((0.05, 0.085, 0.045), (tx + 0.05, -0.1, top_z + 0.025 + 0.022 - 0.004), r=0.012, seg=2))   # the cutter head
    for y in (-0.24, 0.2):
        p["AccentKick"].append(s.rbox((0.05, 0.03, 0.035), (tx + 0.055, y, top_z + 0.016), r=0.008, seg=1))    # rail ends
    det += [shapebake.plate((0.004, 0.012 if k % 5 else 0.022), (tx - 0.065 + (0.004 if k % 5 else 0.009), -0.24 + k * 0.02, top_z + 0.016),
                            axis="Z", r=0.001, proud=0.0006) for k in range(22)]           # the scale along its edge
    z = top_z - 0.001
    for k, yaw in enumerate((0.04, -0.06, 0.02, 0.09)):
        p["TrimPaper"].append(ream(0.665, 0.02 + (k % 2) * 0.01, z, yaw))
        z += 0.048 - 0.001
    strip = s.rbox((0.42, 0.05, 0.038), (0.1, 0.345, top_z + 0.019 - 0.002), r=0.01, seg=2)
    p["AccentKick"].append(strip)
    det += [shapebake.plate((0.04, 0.032), (-0.06 + k * 0.065, 0.345, top_z + 0.036), axis="Z", r=0.008, proud=0.0008) for k in range(5)]
    shapebake.detail("work_table", det, waves=0.0002, wavy=("AccentFrame",))
    return export("work_table", p)


# --------------------------------------------------------------------------- the info kiosk

def model_info_kiosk():
    """Lobby information kiosk 0.6 x 0.5, 1.5 tall (as before): a freestanding wayfinding totem with a 24" touch screen
    leaning back 27°. A dark steel base plate bolted to the floor; a pedestal of folded white powder-coated sheet (a
    rounded rectangle, flaring at its foot) with a brushed-steel inlay down its front and a service hatch with a lock
    at the back; on it the head — a white housing with moulded graphite end caps, its sloped face one sheet of black
    glass with the screen (Eye) in its upper part and a camera dot over it, its back a service panel over a dark seam
    with a louvred vent in its top and four screws; under the head a card reader / ticket
    printer block with its slots. What reads at 3-6 m: the white totem on its dark plate, the black glass face with the
    lit screen, the graphite caps framing the head, the steel stripe down the front."""
    p = {k: [] for k in ("Body", "AccentBase", "AccentFront", "AccentCap", "AccentGlass", "AccentSlot", "AccentKick",
                         "TrimLock", "AccentLed", "Eye")}
    det = []
    # --- the base plate and the pedestal
    p["AccentBase"].append(s.rbox((0.56, 0.46, 0.02), (0, 0, 0.01), r=0.006, seg=2))
    det += shapebake.rivets([(sx * 0.24, sy * 0.19, 0.02) for sx in (-1, 1) for sy in (-1, 1)], "Z", r=0.011, h=0.004)
    py = 0.03                                                          # the pedestal's middle
    # the column's side is one sweep: its front runs straight up, then curves forward into the head's underside
    ped = prism([(-0.08, 0.016), (0.14, 0.016), (0.14, 0.95), (0.145, 1.0), (0.15, 1.072), (-0.15, 1.072), (-0.135, 1.03),
                 (-0.11, 0.99), (-0.09, 0.95), (-0.08, 0.9)], -0.15, 0.15, r=0.02, seg=3)
    p["Body"].append(ped)
    p["Body"].append(s.loft([(0.016, 0.19, 0.145, 4.0, 0, py), (0.05, 0.165, 0.122, 4.0, 0, py), (0.09, 0.152, 0.112, 4.0, 0, py)],
                            seg=32))                                     # the flared foot
    p["AccentFront"].append(s.rbox((0.15, 0.016, 0.7), (0, py - 0.11 - 0.002, 0.47), r=0.004, seg=2))     # the steel inlay
    p["AccentKick"].append(s.rbox((0.25, 0.012, 0.72), (0, py + 0.11 + 0.001, 0.5), r=0.004, seg=2))   # the hatch's dark seam
    p["Body"].append(s.rbox((0.24, 0.016, 0.71), (0, py + 0.11 + 0.004, 0.5), r=0.004, seg=2))           # the hatch
    p["TrimLock"].append(s.rcyl(0.011, 0.012, (0.08, py + 0.11 + 0.014, 0.78), axis="Y", seg=14, r=0.002, bevel_seg=1))
    det += shapebake.rivets([(sx * 0.1, py + 0.1222, z) for sx in (-1, 1) for z in (0.17, 0.83)], "Y", r=0.005, h=0.0012)
    # --- the head: a white housing with graphite end caps, its face leaning back (from (y -0.16, z 1.06) to (0.06, 1.5))
    prof = [(-0.16, 1.06), (0.16, 1.06), (0.17, 1.44), (0.13, 1.5), (0.06, 1.5)]
    p["Body"].append(prism(prof, -0.27, 0.27, r=0.012, seg=2))
    cy, cz = 0.03, 1.28
    big = [(cy + (y - cy) * 1.02, cz + (z - cz) * 1.015) for y, z in prof]
    for sx in (-1, 1):
        a, b = (0.262, 0.29) if sx > 0 else (-0.29, -0.262)
        p["AccentCap"].append(prism(big, a, b, r=0.011, seg=3))
    d = Vector((0, 0.22, 0.44)).normalized()
    n = Vector((0, -d.z, d.y))
    tilt = -math.atan2(d.y, d.z)
    mid = Vector((0, -0.05, 1.28))
    p["AccentGlass"].append(s.rbox((0.51, 0.012, 0.45), tuple(mid + n * 0.004), r=0.006, seg=2, rot=(tilt, 0, 0)))
    p["Eye"].append(s.rbox((0.46, 0.004, 0.3), tuple(mid + n * 0.0105 + d * 0.045), r=0.002, seg=1, rot=(tilt, 0, 0)))
    p["AccentKick"].append(s.rcyl(0.007, 0.006, tuple(mid + n * 0.0095 + d * 0.21), axis="Y", seg=12, r=0.0015, bevel_seg=1,
                                  rot=(tilt, 0, 0)))                      # the camera dot
    # the head's back: a service panel (the screen's and the PC's way in) over a dark seam, a louvred vent in its top
    # for the PC's air, four screws; the panel leans with the housing's back (1.5°)
    def back_y(z):
        return 0.16 + (z - 1.06) / 0.38 * 0.01                          # the housing's back face at height z
    lean = (-math.atan2(0.01, 0.38), 0, 0)
    p["AccentKick"].append(s.rbox((0.41, 0.006, 0.27), (0, back_y(1.25), 1.25), r=0.002, seg=1, rot=lean))
    p["Body"].append(s.rbox((0.4, 0.008, 0.26), (0, back_y(1.25) + 0.002, 1.25), r=0.003, seg=1, rot=lean))
    slats(0, back_y(1.33) + 0.006, 1.33, 0.3, 0.06, 5, p["Body"], p["AccentKick"], facing=1)
    det += shapebake.rivets([(sx * 0.185, back_y(z) + 0.0062, z) for sx in (-1, 1) for z in (1.135, 1.365)], "Y", r=0.005,
                            h=0.0008)
    # --- the card reader / printer block under the head
    blk = s.rbox((0.24, 0.085, 0.07), (0, py - 0.11 - 0.035, 0.86), r=0.012, seg=2)
    s.groove(blk, "Z", 0.875, 0.004, 0.003)                             # the printer's slot
    p["AccentSlot"].append(blk)
    # the reader's lamp: a part of its own — in the screen's part it took the screen picture's mapping and showed another
    # picture's colour round the screen (MachineTests.TheEdgesOfADisplaysGlassAreNoBrightRim)
    p["AccentLed"].append(s.rbox((0.03, 0.008, 0.008), (0.08, py - 0.11 - 0.078, 0.845), r=0.0))
    det.append(shapebake.plate((0.09, 0.01), (-0.05, py - 0.11 - 0.0775, 0.845), axis="-Y", r=0.003, proud=0.001))  # card slot
    shapebake.detail("info_kiosk", det, waves=0.0003, wavy=("Body",))
    return export("info_kiosk", p)


MODELS = {
    "supervisor_desk": model_supervisor_desk,
    "console_desk": model_console_desk,
    "work_table": model_work_table,
    "info_kiosk": model_info_kiosk,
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
