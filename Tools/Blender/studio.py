"""The office's music studio modelled as the things they are (skill designed-model): the production desk with its
mixing console (PropKind.MixingDesk), the drum kit (DrumKit), the boom microphone stand (MicStand) and the guitar
combo amp (AmpCabinet).

How studio gear is made: a production desk is a laminated carcass (a work top with a padded armrest, an end panel and
a rack pedestal, a raised monitor bridge at the back) carrying a console of folded powder-coated steel between solid
wooden cheeks, channel strips of knobs and faders on its slanted face, 19" outboard in the pedestal, a pair of
studio monitors on foam pads. A drum kit is lacquered plywood shells closed by coated heads under chrome hoops,
tube lugs and claws, on chrome tripod stands with rubber feet; cymbals are spun bronze. A boom stand is black
steel tube on a tripod with plastic clutches; a large-diaphragm condenser hangs in an elastic shock mount behind a
pop screen. A combo amp is a plywood box covered in vinyl tolex, a recessed baffle in grille cloth framed by piping,
a chrome control plate, metal corners; its back is open on the speakers' magnets and the valves.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/studio.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=mixing_desk,drum_kit,mic_stand,amp_cabinet bakes their
      own maps — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Object names are material roles: Body (the piece's main laminate, lacquer,
steel or tolex), Accent… (another real material: its name says which), Trim… (bright steel, plastic caps, bronze,
fabric), Eye (glows: the desk's monitor glass, meters and lamps; the amp's pilot jewel). None of the four has moving
parts. Attached pieces sink 2–5 mm into what carries them (no shared planes). The models used to be made by
rooms_fun.py (mixing desk, mic stand, drum kit) and rooms2_fun.py (amp cabinet); the contracts kept:
- the desk's work top is flat at 0.75 in front of the console (Furnisher.Walls puts loot at 0.76, 0.25 in front of the
  middle, x within ±0.6) and its monitor glass is one Eye face over ScreenLooks.SmallScreen (a computer's picture);
- the amp's top is flat at 0.672 round its middle (loot at 0.675 over its centre): its handles are on its sides.
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import poi  # noqa: E402  (ring)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from control_desks import flat_monitor, placed, prism  # noqa: E402
from rooms_fun import cut_box, rod  # noqa: E402

DEG = math.pi / 180


def export(filename, parts):
    """The parts (name -> shapes) as objects, meshfix (furniture stands on the floor), the bounding box in Unity terms,
    then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms) for name, bms in parts.items() if bms]
    bpy.context.view_layer.update()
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


def parts_of(*names):
    return {k: [] for k in names}


# --------------------------------------------------------------------------- the production desk

TOP = 0.75                                  # the work top (Furnisher's loot lies at 0.76 in front of the console)
MIX_F, MIX_B = (-0.095, 0.788), (0.195, 0.868)   # the console's slanted face, its front and back edge (y, z)


def on_mixer(t, x, size, lift=0.0):
    """(loc, rot) for a box of `size` lying on the console's face at fraction t (0 front, 1 back), sunk 2 mm in."""
    (y0, z0), (y1, z1) = MIX_F, MIX_B
    a = math.atan2(z1 - z0, y1 - y0)
    off = size[2] / 2 - 0.002 + lift
    return (x, y0 + (y1 - y0) * t - math.sin(a) * off, z0 + (z1 - z0) * t + math.cos(a) * off), (a, 0, 0)


def rack_unit(P, det, x0, x1, z0, units, y_face, kind):
    """A 19" unit between rails at x0..x1 (front face at y_face, looking -Y), from z0 up, `units` high: its face plate
    (a steel ear each side with two screws), what is on it by kind, and its lamps."""
    U = 0.04445
    h = units * U - 0.0015
    zc = z0 + units * U / 2
    xc, w = (x0 + x1) / 2, x1 - x0
    face = "TrimGear" if kind in ("comp", "pre") else "AccentRack"
    P[face].append(s.rbox((w, 0.012, h), (xc, y_face + 0.006, zc), r=0.0015, seg=1))
    det.extend(shapebake.rivets([(xc + sx * (w / 2 - 0.012), y_face, zc + sz * (h / 2 - 0.009))
                                 for sx in (-1, 1) for sz in ((-1, 1) if units > 1 else (0,))], "-Y", r=0.0035, h=0.0009))
    if kind == "amp":            # a power amp: two rack handles, a vent field, the meter lamps
        for sx in (-1, 1):
            P["AccentHandle"].append(s.rbox((0.014, 0.03, h * 0.8), (xc + sx * (w / 2 - 0.03), y_face - 0.012, zc), r=0.005, seg=1))
        for k in range(9):
            det.append(shapebake.plate((0.24, 0.004), (xc - 0.03, y_face, zc - h / 2 + 0.012 + k * (h - 0.024) / 8), axis="-Y",
                                       r=0.0015, proud=0.0008))
        for k in range(4):
            P["Eye"].append(s.rbox((0.008, 0.02, 0.008), (xc + 0.13 + (k % 2) * 0.018, y_face + 0.008, zc + (k // 2 - 0.5) * 0.02), r=0))
    elif kind in ("comp", "pre"):  # a compressor or a preamp: a row of knobs, a meter window, a lamp
        n = 4 if kind == "comp" else 3
        for k in range(n):
            P["AccentKnob"].append(s.rcyl(0.011, 0.018, (xc - 0.17 + k * 0.06, y_face - 0.006, zc), axis="-Y", seg=8, r=0)) 
        P["Eye"].append(s.rbox((0.06, 0.02, 0.022), (xc + 0.12, y_face + 0.006, zc), r=0))
        P["Eye"].append(s.rbox((0.008, 0.02, 0.008), (xc + 0.19, y_face + 0.006, zc), r=0))


def model_mixing_desk():
    """Studio production desk 1.6 x 0.8, its work top at 0.75 (a home-studio desk of the Argosy / Output kind, with a
    16-channel analogue console set into it). A walnut-laminate carcass: a 30 mm work top with a padded leather armrest
    along its front, a plain end panel at one side and a rack pedestal at the other (a 2U power amp with its handles, a
    silver compressor and preamp, a vent blank; under it an open shelf with a small PC, louvres in its back), an open
    louvred modesty screen; at the back a raised monitor bridge on four uprights, open behind. The console stands on the top behind a clear writing
    strip (the loot's place): folded graphite steel between solid oak cheeks, twelve channel strips of three knobs, a
    mute key, a fader in its slot and a meter on its slanted face. On the bridge the computer monitor and two studio
    monitors on foam pads, toed in to the chair: a moulded front baffle rounded all round, the woofer's pale cone and
    dust cap in its well behind a black surround, the tweeter in its waveguide, the port at the back. What reads at 3-6 m: the console's slope of dotted
    knobs and pale faders between the warm cheeks, the dark armrest under the pale strip, the monitors on the bridge,
    the lit gear in the pedestal."""
    p = parts_of("Body", "AccentArm", "AccentKick", "AccentMixer", "AccentCheek", "AccentKnob", "TrimFader", "AccentRack",
                 "TrimGear", "AccentHandle", "AccentPc", "AccentMonitor", "AccentSpeaker", "AccentCone", "AccentPad", "Eye")
    det = []
    t = 0.03
    under = TOP - t
    # --- the work top and its armrest
    p["Body"].append(s.rbox((1.59, 0.75, t), (0, 0.0175, TOP - t / 2), r=0.004, seg=2))           # y -0.3575 .. 0.3925
    p["AccentArm"].append(s.rbox((1.592, 0.056, 0.052), (0, -0.37, TOP - 0.019), r=0.022, seg=3))  # top at 0.757
    det += [shapebake.plate((1.55, 0.003), (0, -0.37, TOP + 0.007), axis="Z", r=0.001, proud=0.0006)]   # its stitched seam
    # --- the end panel at -X: a reveal near its foot, two glides under it
    end = s.rbox((0.03, 0.72, under - 0.004), (-0.78, 0.01, 0.008 + (under - 0.004) / 2), r=0.004, seg=2)   # on its glides
    s.groove(end, "Z", 0.1, 0.006, 0.003)
    s.inset_faces(end, s.facing((-1, 0, 0), min_area=0.1, tol=0.95), thickness=0.06, depth=-0.006)   # a framed panel, both sides
    s.inset_faces(end, s.facing((1, 0, 0), min_area=0.1, tol=0.95), thickness=0.06, depth=-0.006)
    p["Body"].append(end)
    p["AccentKick"] += [s.rcyl(0.018, 0.012, (-0.78, y, 0.006), seg=8, r=0.002, bevel_seg=1) for y in (-0.3, 0.32)]
    det += shapebake.rivets([(-0.795, y, z) for y in (-0.25, 0.27) for z in (0.62, 0.2)], "-X", r=0.006, h=0.0012)
    # --- the rack pedestal at +X: sides, a plinth set back, a back, the shelf; 19" gear above, a small PC below
    for x in (0.285, 0.785):
        side = s.rbox((0.02, 0.72, under - 0.08 + 0.004), (x, 0.01, 0.08 + (under - 0.08) / 2 + 0.002), r=0.003, seg=1)
        s.groove(side, "Z", 0.405, 0.006, 0.003)                        # the shelf's line (its dowels)
        p["Body"].append(side)
    det += shapebake.rivets([(0.795, y, z) for y in (-0.25, 0.27) for z in (0.62, 0.2)], "X", r=0.006, h=0.0012)
    p["AccentKick"].append(s.rbox((0.5, 0.66, 0.082), (0.535, 0.03, 0.0435), r=0.003, seg=1))
    p["Body"].append(s.rbox((0.484, 0.66, 0.02), (0.535, 0.02, 0.09), r=0.002, seg=1))               # bottom
    p["Body"].append(s.rbox((0.484, 0.64, 0.018), (0.535, 0.03, 0.405), r=0.002, seg=1))             # the shelf
    # the back: a solid board over the gear (its cable hole), louvres below it that let the PC breathe (dark gaps)
    p["Body"].append(s.rbox((0.484, 0.015, under - 0.42), (0.535, 0.36, 0.42 + (under - 0.42) / 2), r=0.002, seg=1))
    for k in range(6):
        p["Body"].append(s.rbox((0.484, 0.012, 0.036), (0.535, 0.358, 0.115 + k * 0.054), r=0.002, seg=1, rot=(-25 * DEG, 0, 0)))
    for x in (0.3, 0.77):                                                                          # the rails
        p["AccentRack"].append(s.rbox((0.016, 0.02, under - 0.414), (x, -0.315, 0.414 + (under - 0.414) / 2), r=0.001, seg=1))
    yf = -0.335
    z = under - 2 * 0.04445 - 0.004
    rack_unit(p, det, 0.296, 0.774, z, 2, yf, "amp")
    z -= 0.04445
    rack_unit(p, det, 0.296, 0.774, z, 1, yf, "comp")
    z -= 0.04445
    rack_unit(p, det, 0.296, 0.774, z, 1, yf, "pre")
    z -= 2 * 0.04445
    rack_unit(p, det, 0.296, 0.774, z, 2, yf, "blank")
    for k in range(7):
        det.append(shapebake.plate((0.36, 0.004), (0.535, yf, z + 0.012 + k * 0.011), axis="-Y", r=0.0015, proud=0.0008))
    p["AccentPc"].append(s.rbox((0.19, 0.38, 0.27), (0.44, 0.02, 0.1 + 0.135), r=0.006, seg=1))
    p["Eye"].append(s.rbox((0.008, 0.02, 0.008), (0.5, -0.165, 0.33), r=0))
    for k in range(12):
        det.append(shapebake.plate((0.12, 0.004), (0.43, -0.17, 0.14 + k * 0.012), axis="-Y", r=0.0015, proud=0.0008))
    # --- the modesty panel across the knee space: an open louvred screen (a top rail, a bottom rail, six slats canted
    # down to the floor with dark gaps between them — the amps behind it stay cool), its cable grommet on the top
    xm0, xm1 = -0.775, 0.285
    zm0, zm1 = under - 0.42, under
    for z, h in ((zm1 - 0.027, 0.06), (zm0 + 0.025, 0.05)):
        p["Body"].append(s.rbox((xm1 - xm0, 0.02, h), ((xm0 + xm1) / 2, 0.37, z), r=0.003, seg=1))
    for k in range(6):
        p["Body"].append(s.rbox((xm1 - xm0, 0.012, 0.034), ((xm0 + xm1) / 2, 0.37, zm0 + 0.085 + k * 0.05), r=0.002, seg=1,
                                rot=(-25 * DEG, 0, 0)))
    p["Body"].append(s.rbox((0.04, 0.022, zm1 - zm0 - 0.02), (-0.24, 0.37, (zm0 + zm1) / 2), r=0.003, seg=1))   # the middle stile
    det += shapebake.rivets([(x, 0.3805, z) for x in (-0.7, 0.2) for z in (zm0 + 0.025, zm1 - 0.03)], "Y", r=0.005, h=0.0012)
    # the pedestal's back: a cable hole, its screws
    p["AccentKick"].append(s.rcyl(0.03, 0.012, (0.66, 0.37, 0.55), axis="Y", seg=12, r=0.002, bevel_seg=1))
    det += shapebake.rivets([(x, 0.3675, z) for x in (0.31, 0.76) for z in (0.45, 0.69)], "Y", r=0.005, h=0.0012)
    p["AccentKick"].append(s.rcyl(0.032, 0.008, (-0.63, 0.1, TOP + 0.001), seg=12, r=0.002, bevel_seg=1))   # the cable grommet
    # --- the monitor bridge: four uprights and its shelf, open at the back (the cables go through it)
    for x in (-0.785, -0.5, 0.5, 0.785):
        p["Body"].append(s.rbox((0.02, 0.2, 0.17), (x, 0.29, TOP + 0.085 - 0.003), r=0.003, seg=1))
    p["Body"].append(s.rbox((1.59, 0.225, 0.025), (0, 0.2825, 0.9175), r=0.004, seg=2))             # top at 0.93
    # an audio interface in the left bay, a headphone amp in the right
    p["TrimGear"].append(s.rbox((0.22, 0.16, 0.045), (-0.64, 0.29, TOP + 0.0225 - 0.002), r=0.006, seg=1))
    p["AccentKnob"] += [s.rcyl(0.012, 0.016, (-0.69 + k * 0.05, 0.206, TOP + 0.024), axis="-Y", seg=10, r=0.002, bevel_seg=1)
                        for k in range(2)]
    p["Eye"].append(s.rbox((0.05, 0.02, 0.012), (-0.6, 0.212, TOP + 0.026), r=0))
    p["AccentRack"].append(s.rbox((0.2, 0.15, 0.05), (0.64, 0.29, TOP + 0.025 - 0.002), r=0.006, seg=1))
    p["Eye"] += [s.rbox((0.008, 0.02, 0.008), (0.58 + k * 0.02, 0.217, TOP + 0.03), r=0) for k in range(4)]
    # --- the console: steel between oak cheeks, on the top behind the writing strip
    prof = [(-0.11, TOP - 0.004), (0.215, TOP - 0.004), (0.215, 0.855), (0.195, 0.868), (-0.095, 0.788), (-0.11, 0.774)]
    mixer = prism(prof, -0.462, 0.462, r=0.006, seg=2)
    p["AccentMixer"].append(mixer)
    # the meter bridge: a raised hood across the console's back, its face leaning back 20°, the meters in a dark window
    p["AccentMixer"].append(prism([(0.1, 0.835), (0.212, 0.835), (0.212, 0.884), (0.12, 0.889)], -0.462, 0.462, r=0.005, seg=2))
    lean = (-20 * DEG, 0, 0)
    p["AccentRack"].append(s.rbox((0.86, 0.006, 0.034), (0, 0.1095, 0.8625), r=0.002, seg=1, rot=lean))
    cheek = [(-0.119, TOP - 0.004), (0.224, TOP - 0.004), (0.224, 0.893), (0.118, 0.898), (0.096, 0.852), (-0.098, 0.799),
             (-0.119, 0.784)]
    for sx in (-1, 1):
        a, b = (0.458, 0.492) if sx > 0 else (-0.492, -0.458)
        p["AccentCheek"].append(prism(cheek, a, b, r=0.008, seg=2))
    a = math.atan2(MIX_B[1] - MIX_F[1], MIX_B[0] - MIX_F[0])
    for k in range(12):
        x = -0.374 + k * 0.068
        tf = 0.05 + 0.24 * (0.5 + 0.5 * math.sin(k * 1.9 + 0.4))            # the faders stand where they were left
        loc, rot = on_mixer(0.185, x, (0.005, 0.11, 0.0016))
        det.append(s.rbox((0.005, 0.11, 0.0016), loc, r=0.0007, seg=1, rot=rot))   # the fader's slot
        loc, rot = on_mixer(tf, x, (0.024, 0.014, 0.018))
        p["TrimFader"].append(s.rbox((0.024, 0.014, 0.018), loc, r=0, rot=rot))
        loc, rot = on_mixer(0.39, x, (0.02, 0.013, 0.008))
        p["TrimFader"].append(s.rbox((0.02, 0.013, 0.008), loc, r=0, rot=rot))   # the mute key
        for tt in (0.45, 0.53, 0.61):
            loc, rot = on_mixer(tt, x, (0.02, 0.02, 0.016))
            p["AccentKnob"].append(s.rcyl(0.009, 0.016, loc, seg=6, r=0, rot=rot))
        p["Eye"].append(s.rbox((0.008, 0.006, 0.026), (x, 0.1082, 0.8625), r=0, rot=lean))     # the channel's meter
        if k:
            loc, rot = on_mixer(0.34, x - 0.034, (0.0015, 0.19, 0.0012))
            det.append(s.rbox((0.0015, 0.19, 0.0012), loc, r=0.0005, seg=1, rot=rot))   # the strips' joints
    det += shapebake.rivets([(sx * 0.44, y, z) for sx in (-1, 1) for y, z in ((-0.08, 0.796), (0.18, 0.866))], "Z", r=0.004, h=0.001)
    # --- the computer monitor on its stand, the studio monitors on their pads
    housing, glass = flat_monitor(0.6, 0.35, depth=0.03, neck=0.04)
    zc = 1.13
    p["AccentMonitor"] += placed(housing, (0, 0.23, zc), (0, 0, 0))
    p["Eye"].append(s.place(glass, (0, 0.23, zc), (0, 0, 0)))
    p["AccentMonitor"].append(s.rcyl(0.018, zc - 0.93, (0, 0.33, 0.93 + (zc - 0.93) / 2 - 0.002), seg=12, r=0.003, bevel_seg=1))
    p["AccentMonitor"].append(s.rbox((0.22, 0.12, 0.012), (0, 0.31, 0.935), r=0.005, seg=1))
    for sx in (-1, 1):
        yaw = (0, 0, -sx * 22 * DEG)
        base = (sx * 0.655, 0.27, 0.93)
        p["AccentPad"].append(s.place(s.rbox((0.175, 0.19, 0.03), (0, 0, 0.013), r=0.006, seg=1), base, yaw))
        # the cabinet, and its front baffle: a moulded front with a big round-over all round (it reads as a monitor,
        # not a box), the drivers in it
        cab = s.rbox((0.16, 0.17, 0.27), (0, 0.012, 0.025 + 0.14), r=0.012, seg=2)
        p["AccentSpeaker"].append(s.place(cab, base, yaw))
        front, zw = -0.1, 0.025 + 0.1                   # the baffle's face; the woofer's centre
        baffle = s.rbox((0.168, 0.05, 0.285), (0, -0.075, 0.025 + 0.1425), r=0.024, seg=3)
        baffle = s.boolean(baffle, s.rcyl(0.06, 0.04, (0, front, zw), axis="Y", seg=16, r=0, rot=(0, math.pi / 16, 0)),
                           "DIFFERENCE")                # the woofer's well, 2 cm deep
        s.bevel_edges(baffle, 0.003, 1, angle=50)
        p["AccentSpeaker"].append(s.place(baffle, base, yaw))
        # the woofer: a pale cone falling from its rim to the dust cap at the well's floor, a dark rubber surround
        cone = s.lathe([(0.0, 0.014), (0.016, 0.012), (0.03, 0.007), (0.056, 0.002), (0.056, 0.02), (0.0, 0.02)], seg=16,
                       axis="Y", loc=(0, front + 0.002, zw))
        cap = s.ball(0.019, (0, front + 0.016, zw), seg=12, scale=(1, 0.45, 1))
        surround = poi.ring(0.07, 0.054, 0.012, (0, front + 0.001, zw), axis="Y", seg=16, r=0)
        tweeter = s.lathe([(0.026, 0.0), (0.026, 0.006), (0.014, 0.008), (0.0, 0.016)], seg=12, axis="-Y",
                          loc=(0, front + 0.004, 0.025 + 0.225))
        p["AccentKick"].append(s.place(poi.ring(0.042, 0.024, 0.01, (0, front + 0.003, 0.025 + 0.225), axis="Y", seg=16,
                                                r=0), base, yaw))   # the tweeter's waveguide
        port = s.rbox((0.07, 0.012, 0.022), (0, 0.097, 0.025 + 0.06), r=0.006, seg=1)   # the bass port, at the back
        p["AccentCone"] += [s.place(cone, base, yaw), s.place(cap, base, yaw)]
        p["AccentKick"] += [s.place(surround, base, yaw), s.place(port, base, yaw)]
        p["AccentCone"].append(s.place(tweeter, base, yaw))
        p["Eye"].append(s.place(s.rbox((0.008, 0.012, 0.008), (0.06, front + 0.004, 0.025 + 0.255), r=0), base, yaw))
    shapebake.detail("mixing_desk", det, waves=0.0002, wavy=("AccentMixer",))
    return export("mixing_desk", p)


# --------------------------------------------------------------------------- the guitar combo amp

def model_amp_cabinet():
    """Guitar combo amp 0.7 x 0.38 x 0.66 on rubber feet (a 2x12 of the Fender Twin / Blues Deluxe kind). An open-back
    box of 20 mm ply covered in black vinyl tolex with rounded edges and chrome corner protectors; in front a baffle set
    back 2 cm, covered in silver-grey grille cloth and framed by pale piping, a chrome logo plate on it; above it a
    front board with the brushed-steel control plate — two input jacks, six skirted knobs, the red jewel pilot lamp and
    the power switch. Its carrying handles are recessed chrome dishes in its sides, so its top stays flat (the loot's
    place at 0.675). The back is open between a top and a bottom back panel: through it the two speakers' baskets and
    magnets on the baffle and the valves hanging from the chassis under the top. What reads at 3-6 m: the dark box
    with its bright corners, the pale grille field in its piping, the chrome strip of knobs and the red lamp; from
    behind, the dark cavity with the round magnets."""
    p = parts_of("Body", "AccentInside", "AccentGrille", "TrimPiping", "TrimPanel", "TrimLogo", "AccentKnob", "AccentJack",
                 "AccentCorner", "AccentHandle", "AccentFoot", "AccentMagnet", "AccentCone", "AccentChassis", "AccentTube", "Eye")
    det = []
    W, D, H, z0 = 0.70, 0.38, 0.66, 0.012
    zc, top = z0 + H / 2, z0 + H                                   # top 0.672
    shell = s.rbox((W, D, H), (0, 0, zc), r=0.012, seg=2)
    shell = cut_box(shell, [s.rbox((W - 0.04, D + 0.1, H - 0.04), (0, 0, zc), r=0)], bevel=0.003)
    p["Body"].append(shell)
    xi, zb, zt = W / 2 - 0.018, z0 + 0.02 - 0.002, top - 0.02 + 0.002   # the inner faces, 2 mm into the shell
    # --- the front: the baffle (grille cloth on a black board), the piping, the control board and plate
    p["AccentGrille"].append(s.rbox((2 * xi, 0.012, 0.505 - zb), (0, -0.165, (zb + 0.505) / 2), r=0.002, seg=1))
    for k in range(58):                                                 # the cloth's woven ribs (baked)
        det.append(shapebake.plate((0.63, 0.0025), (0, -0.171, 0.05 + k * 0.0077), axis="-Y", r=0.001, proud=0.0005))
    p["AccentInside"].append(s.rbox((2 * xi, 0.014, 0.505 - zb), (0, -0.153, (zb + 0.505) / 2), r=0.0, seg=1))
    yp = -0.171
    for a, b in (((-0.322, yp, 0.04), (0.322, yp, 0.04)), ((-0.322, yp, 0.5), (0.322, yp, 0.5)),
                 ((-0.322, yp, 0.04), (-0.322, yp, 0.5)), ((0.322, yp, 0.04), (0.322, yp, 0.5))):
        p["TrimPiping"].append(rod(Vector(a) - (Vector(b) - Vector(a)).normalized() * 0.004,
                                   Vector(b) + (Vector(b) - Vector(a)).normalized() * 0.004, 0.0045, seg=8))
    p["TrimLogo"].append(s.rbox((0.13, 0.006, 0.032), (-0.2, -0.1725, 0.45), r=0.003, seg=1))
    p["Body"].append(s.rbox((2 * xi, 0.02, zt - 0.5), (0, -0.168, (0.5 + zt) / 2), r=0.003, seg=1))     # the control board
    p["TrimPanel"].append(s.rbox((0.62, 0.008, 0.095), (0, -0.181, 0.575), r=0.004, seg=1))
    det += shapebake.rivets([(sx * 0.3, -0.185, z) for sx in (-1, 1) for z in (0.54, 0.61)], "-Y", r=0.004, h=0.001)
    for k in range(6):
        x = -0.17 + k * 0.07
        p["AccentKnob"].append(s.lathe([(0.021, 0.0), (0.021, 0.005), (0.014, 0.009), (0.012, 0.026), (0.0, 0.028)], seg=8,
                                       axis="-Y", loc=(x, -0.184, 0.57)))
        det.append(shapebake.plate((0.002, 0.012), (x, -0.185, 0.6), axis="-Y", r=0.0008, proud=0.0006))   # its scale mark
    for z in (0.592, 0.552):
        p["AccentJack"].append(s.rcyl(0.011, 0.008, (-0.275, -0.186, z), axis="-Y", seg=6, r=0.0015, bevel_seg=1))
        p["AccentInside"].append(s.rcyl(0.0045, 0.004, (-0.275, -0.1905, z), axis="-Y", seg=8, r=0))
    p["TrimPanel"].append(poi.ring(0.016, 0.009, 0.01, (0.27, -0.186, 0.575), axis="Y", seg=14, r=0.002))
    p["Eye"].append(s.ball(0.011, (0.27, -0.188, 0.575), seg=12))
    p["AccentKnob"].append(s.rbox((0.016, 0.02, 0.026), (0.225, -0.188, 0.575), r=0.004, seg=1))            # the power switch
    # --- the corners, the side handles, the feet
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z in (z0 + 0.0225, top - 0.0225):
                p["AccentCorner"].append(s.rbox((0.055, 0.055, 0.055), (sx * 0.3275, sy * 0.1675, z), r=0.014, seg=1))
        p["AccentHandle"].append(s.rbox((0.01, 0.15, 0.085), (sx * 0.349, 0, 0.5), r=0.006, seg=1))           # the dish
        p["AccentInside"].append(s.rbox((0.008, 0.12, 0.05), (sx * 0.354, 0, 0.505), r=0.006, seg=1))           # its well
        p["AccentHandle"].append(s.rbox((0.014, 0.11, 0.014), (sx * 0.352, 0, 0.482), r=0.006, seg=1))         # its grip
        det += shapebake.rivets([(sx * 0.356, y, z) for y in (-0.065, 0.065) for z in (0.465, 0.535)], "X" if sx > 0 else "-X",
                                r=0.003, h=0.0008)
    p["AccentFoot"] += [s.rcyl(0.022, 0.014, (x, y, 0.007), seg=8, r=0.003, bevel_seg=1) for x in (-0.28, 0.28) for y in (-0.13, 0.13)]
    # --- the open back: a top and a bottom back panel with their screws, the speakers' backs, the chassis and valves
    p["Body"].append(s.rbox((2 * xi, 0.016, zt - 0.545), (0, 0.168, (0.545 + zt) / 2), r=0.003, seg=1))
    p["Body"].append(s.rbox((2 * xi, 0.016, 0.135 - zb), (0, 0.168, (zb + 0.135) / 2), r=0.003, seg=1))
    det += shapebake.rivets([(x, 0.176, z) for x in (-0.3, 0.0, 0.3) for z in (0.6, 0.08)], "Y", r=0.004, h=0.001)
    for sx in (-1, 1):
        cx, cz = sx * 0.16, 0.28                                       # a 12" speaker from behind: basket, cone, magnet
        p["AccentMagnet"].append(poi.ring(0.143, 0.124, 0.012, (cx, -0.142, cz), axis="Y", seg=18, r=0))
        p["AccentCone"].append(s.lathe([(0.128, 0.0), (0.06, 0.07), (0.0, 0.074)], seg=16, axis="Y", loc=(cx, -0.146, cz)))
        p["AccentMagnet"].append(s.lathe([(0.0, 0.066), (0.05, 0.066), (0.058, 0.072), (0.058, 0.11), (0.03, 0.114), (0.0, 0.114)],
                                         seg=14, axis="Y", loc=(cx, -0.146, cz)))
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            p["AccentMagnet"].append(rod((cx + 0.132 * math.cos(a), -0.142, cz + 0.132 * math.sin(a)),
                                         (cx + 0.05 * math.cos(a), -0.078, cz + 0.05 * math.sin(a)), 0.007, seg=6))
    p["AccentChassis"].append(s.rbox((0.6, 0.13, 0.06), (0, 0.07, zt - 0.028), r=0.003, seg=1))
    for x, r, h in ((-0.2, 0.016, 0.1), (-0.15, 0.016, 0.1), (0.05, 0.011, 0.055), (0.1, 0.011, 0.055), (0.15, 0.011, 0.055)):
        zt0 = zt - 0.056
        p["AccentTube"].append(s.lathe([(0.0, 0.0), (r * 0.9, 0.0), (r, 0.012), (r, h - 0.015), (r * 0.6, h), (0.0, h + 0.004)], seg=8,
                                       axis="-Z", loc=(x, 0.1, zt0 + 0.004)))
    shapebake.detail("amp_cabinet", det, waves=0.0003, wavy=("Body",))
    return export("amp_cabinet", p)


# --------------------------------------------------------------------------- the drum kit

def drum(P, det, c, r, depth, rot, lugs, seg=20, front="AccentHead", wood=False):
    """A drum round its own centre (axis Z, then turned by rot and moved to c): a lacquered shell, a head at each end
    (the batter at -z, `front` at +z), a hoop over each (chrome, or the shell's lacquer for a bass drum's wooden
    hoops) and `lugs` tube lugs round the shell; their tension rods' heads baked on the hoops."""
    bms = {"Body": [], "AccentHead": [], front: [], "TrimHoop": []}
    bms["Body"].append(s.rcyl(r, depth - 0.006, (0, 0, 0), seg=seg, r=0))
    for side in (-1, 1):
        bms["AccentHead" if side < 0 else front].append(s.rcyl(r - 0.002, 0.004, (0, 0, side * (depth / 2 - 0.003)), seg=seg, r=0))
        hoop = poi.ring(r + 0.012, r - 0.005, 0.028, (0, 0, side * (depth / 2 - 0.002)), axis="Z", seg=seg, r=0)
        bms["Body" if wood else "TrimHoop"].append(hoop)
    for k in range(lugs):
        a = 2 * math.pi * (k + 0.5) / lugs
        ca, sa = math.cos(a), math.sin(a)
        bms["TrimHoop"].append(s.rbox((0.022, 0.024, depth * 0.42), (ca * (r + 0.007), sa * (r + 0.007), 0), r=0, taper=(0.75, 0.85),
                                      rot=(0, 0, a)))
    out = {}
    for name, lst in bms.items():
        for b in lst:
            s.place(b, rot=rot)
            s.place(b, c)
        P[name] += lst
    # the tension rods' heads on the hoops and the badge (baked): placed by the same turn
    from mathutils import Euler
    m = Euler(rot, "XYZ").to_matrix()
    for k in range(lugs):
        a = 2 * math.pi * (k + 0.5) / lugs
        for side in (-1, 1):
            q = m @ Vector((math.cos(a) * (r + 0.002), math.sin(a) * (r + 0.002), side * (depth / 2 + 0.009))) + Vector(c)
            det.append(s.place(s.rcyl(0.004, 0.003, (0, 0, 0), seg=8, r=0.001, bevel_seg=1), q, rot))
    return out


def tripod(P, x, y, z_top, spread, z_hub, start=0.0, post=0.012):
    """A double-braced stand base: a post from below the hub up to z_top, a collar at the hub, three legs out to rubber
    feet on the floor and a brace from a lower collar to each leg's middle."""
    P["AccentStand"].append(rod((x, y, z_hub * 0.45), (x, y, z_top), post, seg=10))
    P["AccentStand"].append(s.rcyl(post + 0.008, 0.04, (x, y, z_hub), seg=8, r=0))
    P["AccentStand"].append(s.rcyl(post + 0.006, 0.03, (x, y, z_hub * 0.5), seg=8, r=0))
    for k in range(3):
        a = start + 2 * math.pi * k / 3
        fx, fy = x + spread * math.cos(a), y + spread * math.sin(a)
        P["AccentStand"].append(rod((x, y, z_hub), (fx, fy, 0.02), 0.008, seg=6))
        mid = (x + 0.55 * (fx - x), y + 0.55 * (fy - y), z_hub * 0.45 + 0.012 * 0.55)
        P["AccentStand"].append(rod((x, y, z_hub * 0.5), mid, 0.006, seg=6))
        P["AccentFoot"].append(s.rcyl(0.014, 0.024, (fx, fy, 0.012), seg=6, r=0))


def cymbal(P, center, r, tilt=(0.0, 0.0), flip=False):
    """A spun bronze cymbal: a domed bell and a bow falling to a thin edge, on a felt and a wing nut."""
    k = r / 0.2
    prof = [(0.0, -0.003), (0.062, -0.004), (r, -0.029 * k), (r, -0.025 * k), (0.064, 0.0), (0.056, 0.022), (0.036, 0.031),
            (0.0, 0.033)]
    bm = s.lathe(prof, seg=20)
    nut = s.rcyl(0.012, 0.016, (0, 0, 0.038), seg=8, r=0.003, bevel_seg=1)
    if flip:
        s.place(bm, rot=(math.pi, 0, 0))
        s.place(nut, rot=(math.pi, 0, 0))
    P["TrimCymbal"].append(s.place(bm, center, (tilt[0], tilt[1], 0)))
    if not flip:
        P["AccentStand"].append(s.place(nut, center, (tilt[0], tilt[1], 0)))
    else:
        nut.free()


def model_drum_kit():
    """Five-piece drum kit 1.6 x 1.3, 1.2 high (a Pearl Export / Tama Imperialstar kind, its bass drum to the room,
    +Z): wine-red lacquered shells closed by white coated batter heads and a light matte front head with its port
    (a black grommet round a dark hole), chrome hoops (the bass drum's are wooden, lacquered like the shells), tube
    lugs; a 22" bass drum on two spurs with the pedal and its felt beater, shallow 10 x 6.5" and 13 x 7.5" toms hung
    by brackets on their shells' inner sides from L-arms out of a mount block on it, a 14" snare on its basket stand,
    a deep 16 x 16" floor tom on three legs, the hi-hat on its pedal stand, a crash on a boom stand, a padded throne behind; all the
    stands chrome, double-braced, on rubber feet; spun bronze cymbals. What reads at 3-6 m: the round red shells with
    their bright hoops, the pale heads, the gold discs of the cymbals over them, the thin chrome tripods."""
    p = parts_of("Body", "AccentHead", "AccentFront", "AccentPort", "TrimHoop", "AccentStand", "AccentFoot", "TrimCymbal",
                 "AccentSeat", "AccentPedal", "AccentBeater")
    det = []
    # --- the bass drum (axis along Y: its front head to -Y), spurs, the tom mount on its shell
    bc, br, bd = (0, -0.37, 0.282), 0.27, 0.44
    drum(p, det, bc, br, bd, (math.pi / 2, 0, 0), 8, seg=22, front="AccentFront", wood=True)
    # the port: a 4" hole in the (light, matte) front head, read as its dark inside and a black rubber grommet ring
    p["AccentPort"].append(s.place(s.rcyl(0.052, 0.003, (0, 0, 0), seg=16, r=0), (0.1, bc[1] - bd / 2 - 0.0015, 0.2), (math.pi / 2, 0, 0)))
    p["AccentPort"].append(poi.ring(0.062, 0.05, 0.006, (0.1, bc[1] - bd / 2 - 0.002, 0.2), axis="Y", seg=16, r=0.0015))
    det.append(s.place(s.rcyl(0.1, 0.0012, (0, 0, 0), seg=20, r=0.0005, bevel_seg=1), (-0.05, bc[1] - bd / 2 - 0.0012, 0.33), (math.pi / 2, 0, 0)))
    for sx in (-1, 1):
        p["AccentStand"].append(rod((sx * 0.2, -0.48, 0.12), (sx * 0.33, -0.6, 0.02), 0.009, seg=6))
        p["AccentStand"].append(s.rbox((0.04, 0.04, 0.05), (sx * 0.195, -0.47, 0.13), r=0.008, seg=1, rot=(0, -sx * 0.6, 0)))
        p["AccentFoot"].append(s.rcyl(0.014, 0.024, (sx * 0.33, -0.6, 0.012), seg=6, r=0))
    p["AccentStand"].append(s.rbox((0.08, 0.1, 0.045), (0, -0.36, bc[2] + br - 0.002), r=0.01, seg=1))      # the tom mount's block
    # --- rack toms, shallow (10 x 6.5" and 13 x 7.5"), tilted to the player, each hung by a bracket bolted to its
    # shell's inner side on an L-arm: a post up out of the mount block on the bass drum, a memory-lock collar at its
    # elbow, the short arm into the bracket
    from mathutils import Euler
    trot = (-0.38, 0, 0)
    tm = Euler(trot, "XYZ").to_matrix()
    for x, z, r, d in ((-0.165, 0.71, 0.127, 0.165), (0.19, 0.73, 0.165, 0.19)):
        c = Vector((x, -0.31, z))
        drum(p, det, tuple(c), r, d, trot, 6, seg=18)
        dirx = -math.copysign(1.0, x)                     # the shell's side toward the kit's middle
        p["AccentStand"].append(s.place(s.rbox((0.024, 0.04, 0.07), (dirx * (r + 0.008), 0, 0), r=0.005, seg=1), tuple(c), trot))
        B = tm @ Vector((dirx * (r + 0.012), 0, 0)) + c   # the arm's end, inside the bracket
        sx = math.copysign(1.0, x)
        E = Vector((sx * 0.018, -0.36, B.z - 0.05))       # the elbow over the mount block
        p["AccentStand"].append(rod((E.x, E.y, bc[2] + br - 0.01), E, 0.0095, seg=10))
        p["AccentStand"].append(s.rcyl(0.016, 0.026, tuple(E), seg=10, r=0.003, bevel_seg=1))
        p["AccentStand"].append(rod(E, B, 0.0085, seg=10))
    # --- the snare on its basket stand
    sc = (-0.32, 0.05, 0.62)
    drum(p, det, sc, 0.178, 0.14, (-0.12, 0, 0), 10, seg=18)
    tripod(p, sc[0], sc[1], sc[2] - 0.1, 0.22, 0.2, start=0.5)
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.5
        p["AccentStand"].append(rod((sc[0], sc[1], sc[2] - 0.11), (sc[0] + 0.14 * math.cos(a), sc[1] + 0.14 * math.sin(a), sc[2] - 0.075),
                                    0.006, seg=6))
    # --- the floor tom on three legs from brackets on its shell
    fc, fr, fd = (0.43, 0.1, 0.47), 0.203, 0.4
    drum(p, det, fc, fr, fd, (0, 0, 0), 6, seg=20)
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.9
        ca, sa = math.cos(a), math.sin(a)
        top = (fc[0] + ca * (fr + 0.02), fc[1] + sa * (fr + 0.02), fc[2] + 0.1)
        foot = (fc[0] + ca * (fr + 0.08), fc[1] + sa * (fr + 0.08), 0.012)
        p["AccentStand"].append(s.rbox((0.035, 0.03, 0.05), (fc[0] + ca * (fr + 0.008), fc[1] + sa * (fr + 0.008), fc[2] + 0.1),
                                       r=0.006, seg=1, rot=(0, 0, a)))
        p["AccentStand"].append(rod(top, (foot[0], foot[1], 0.02), 0.0075, seg=6))
        p["AccentFoot"].append(s.rcyl(0.013, 0.022, (foot[0], foot[1], 0.011), seg=6, r=0))
    # --- the bass pedal and its beater on the batter head
    p["AccentPedal"].append(s.rbox((0.09, 0.27, 0.016), (0, -0.02, 0.026), r=0.004, seg=1, rot=(-0.12, 0, 0)))
    p["AccentPedal"].append(s.rbox((0.1, 0.06, 0.014), (0, 0.12, 0.007), r=0.004, seg=1))                  # the heel plate
    p["AccentPedal"].append(s.rbox((0.14, 0.05, 0.02), (0, -0.145, 0.01), r=0.004, seg=1))
    for sx in (-1, 1):
        p["AccentStand"].append(s.rbox((0.018, 0.03, 0.2), (sx * 0.06, -0.145, 0.11), r=0.005, seg=1))
    p["AccentStand"].append(s.rcyl(0.008, 0.14, (0, -0.145, 0.205), axis="X", seg=8, r=0.002, bevel_seg=1))
    p["AccentStand"].append(rod((0, -0.145, 0.205), (0, -0.135, 0.3), 0.004, seg=6))
    p["AccentBeater"].append(s.ball(0.028, (0, -0.122, 0.31), seg=8, scale=(1, 0.8, 1)))
    # --- the hi-hat: its stand, its pedal, the pair of cymbals
    hx, hy = -0.625, -0.08
    tripod(p, hx, hy, 0.86, 0.2, 0.22, start=0.2)
    p["AccentPedal"].append(s.rbox((0.08, 0.24, 0.016), (hx, hy + 0.17, 0.022), r=0.004, seg=1, rot=(-0.1, 0, 0)))
    p["AccentStand"].append(rod((hx, hy + 0.05, 0.014), (hx, hy, 0.12), 0.006, seg=6))
    p["AccentStand"].append(rod((hx, hy, 0.85), (hx, hy, 0.93), 0.005, seg=6))
    cymbal(p, (hx, hy, 0.86), 0.17)
    cymbal(p, (hx, hy, 0.89), 0.17, flip=True)
    # --- the crash on a boom stand
    cx, cy = 0.56, -0.32
    tripod(p, cx, cy, 0.98, 0.22, 0.24, start=1.0)
    p["AccentStand"].append(s.rcyl(0.022, 0.05, (cx, cy, 0.97), seg=10, r=0.004, bevel_seg=1))
    p["AccentStand"].append(rod((cx, cy - 0.04, 0.9), (cx + 0.03, cy - 0.11, 1.15), 0.008, seg=8))
    cymbal(p, (cx + 0.03, cy - 0.11, 1.16), 0.2, tilt=(-0.3, 0.15))
    # --- the throne: a padded round seat on a chrome base
    p["AccentSeat"].append(s.lathe([(0.0, 0.5), (0.15, 0.5), (0.166, 0.515), (0.166, 0.54), (0.15, 0.57), (0.1, 0.58), (0.0, 0.582)],
                                   seg=20, loc=(0, 0.47, 0)))
    p["AccentStand"].append(s.rcyl(0.11, 0.02, (0, 0.47, 0.495), seg=16, r=0.004, bevel_seg=1))
    tripod(p, 0, 0.47, 0.49, 0.17, 0.14, start=math.pi / 2, post=0.016)
    shapebake.detail("drum_kit", det, waves=0.0002, wavy=("AccentStand",))
    return export("drum_kit", p)


# --------------------------------------------------------------------------- the microphone stand

def model_mic_stand():
    """Studio boom microphone stand 1.6 high (a K&M 210 kind): a tripod of black steel legs hinged to a plastic hub,
    struts to a sliding collar below it, the lower tube with its clutch and the upper tube, a boom on a T-knob joint
    with a counterweight at its back; at its front a large-diaphragm condenser (a nickel body under a domed mesh head)
    hanging in an elastic shock mount, a round pop screen on a gooseneck clamped to the boom, the black XLR cable
    from the mic along the boom and down the stand, leaving it above the hub in a loose curve to the floor between
    two legs. What reads at 3-6 m: the spread tripod, the long
    tilted boom with its weight, the pale mic with the dark disc in front of it."""
    p = parts_of("Body", "AccentHub", "AccentFoot", "AccentMic", "AccentGrille", "AccentMount", "AccentElastic", "TrimPop",
                 "AccentCable")
    det = []
    hub, collar = 0.42, 0.24
    p["AccentHub"].append(s.rcyl(0.03, 0.07, (0, 0, hub), seg=16, r=0.008, bevel_seg=2))
    p["AccentHub"].append(s.rcyl(0.024, 0.04, (0, 0, collar), seg=16, r=0.006, bevel_seg=1))
    for k in range(3):
        a = math.pi / 2 + 2 * math.pi * k / 3                           # one leg straight back, two forward
        ca, sa = math.cos(a), math.sin(a)
        foot = (0.215 * ca, 0.215 * sa, 0.02)
        p["Body"].append(rod((0.026 * ca, 0.026 * sa, hub - 0.01), foot, 0.011, seg=8))
        mid = (0.55 * foot[0], 0.55 * foot[1], hub + (0.012 - hub) * 0.55)
        p["Body"].append(rod((0.02 * ca, 0.02 * sa, collar), mid, 0.006, seg=6))
        p["AccentFoot"].append(s.rcyl(0.016, 0.026, (foot[0], foot[1], 0.013), seg=8, r=0.004, bevel_seg=1))
    p["Body"].append(rod((0, 0, collar - 0.03), (0, 0, 1.0), 0.016, seg=12))
    p["AccentHub"].append(s.rcyl(0.025, 0.06, (0, 0, 1.0), seg=14, r=0.005, bevel_seg=1))       # the height clutch
    p["AccentHub"].append(s.rbox((0.05, 0.014, 0.018), (0.035, 0, 1.0), r=0.006, seg=1))         # its wing
    p["Body"].append(rod((0, 0, 0.98), (0, 0, 1.31), 0.0125, seg=12))
    J = Vector((0, 0, 1.33))
    p["AccentHub"].append(s.rcyl(0.026, 0.05, J, axis="X", seg=14, r=0.006, bevel_seg=1))       # the boom joint
    p["AccentHub"].append(s.rcyl(0.018, 0.025, J + Vector((0.035, 0, 0)), axis="X", seg=12, r=0.004, bevel_seg=1))
    p["AccentHub"].append(s.rbox((0.012, 0.06, 0.016), J + Vector((0.05, 0, 0)), r=0.005, seg=1))  # the T-knob
    d = Vector((0, -0.15, 0.12)).normalized()
    back, front = J - d * 0.22, J + d * 0.2
    p["Body"].append(rod(back, front, 0.011, seg=10))
    p["Body"].append(rod(back - d * 0.012, back + d * 0.075, 0.03, seg=14, bevel=0.007))         # the counterweight
    # --- the shock mount and the mic: body z 1.43 .. 1.53, head over it
    mx, my = 0.0, -0.17
    p["AccentMount"].append(s.rbox((0.026, 0.03, 0.04), front + d * 0.01, r=0.006, seg=1))
    p["AccentMount"].append(rod(front + d * 0.01, (mx, my + 0.05, 1.43), 0.006, seg=8))
    p["AccentMount"].append(rod((mx, my + 0.05, 1.425), (mx, my + 0.05, 1.545), 0.006, seg=8))
    for z in (1.435, 1.535):
        p["AccentMount"].append(poi.ring(0.052, 0.044, 0.01, (mx, my, z), axis="Z", seg=22, r=0))
    for z in (1.435, 1.535):                                         # the elastic cords, ring to mic (crossed)
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            p["AccentElastic"].append(s.rbox((0.022, 0.01, 0.01), (mx + 0.036 * math.cos(a), my + 0.036 * math.sin(a), z), r=0,
                                             rot=(0, 0, a)))
    p["AccentMic"].append(s.lathe([(0.0, 1.405), (0.016, 1.405), (0.022, 1.415), (0.027, 1.432), (0.027, 1.53), (0.0, 1.53)],
                                  seg=18, loc=(mx, my, 0)))
    grille = s.lathe([(0.0, 1.526), (0.029, 1.526), (0.031, 1.545), (0.032, 1.57), (0.029, 1.592), (0.019, 1.606), (0.0, 1.61)],
                     seg=18, loc=(mx, my, 0))
    s.groove(grille, "Z", 1.568, 0.004, 0.0015)
    p["AccentGrille"].append(grille)
    det.append(shapebake.plate((0.012, 0.02), (mx, my - 0.027, 1.495), axis="-Y", r=0.003, proud=0.0007))   # its badge
    # --- the pop screen on a gooseneck clamped to the boom
    pc = Vector((mx, -0.234, 1.535))
    p["AccentHub"].append(poi.ring(0.072, 0.064, 0.012, tuple(pc), axis="Y", seg=20, r=0))
    p["TrimPop"].append(s.rcyl(0.066, 0.003, tuple(pc), axis="Y", seg=20, r=0))
    clamp = J + d * 0.1
    p["AccentHub"].append(s.rbox((0.03, 0.035, 0.035), clamp, r=0.006, seg=1))
    p["AccentHub"].append(s.tube([tuple(clamp + Vector((0.012, 0, 0))), (0.035, -0.12, 1.4), (0.02, -0.21, 1.44),
                                  (0.0, pc.y, pc.z - 0.068)], 0.005, res=1, segments_per=8))
    # --- the cable: out of the mic, along the boom, down the stand, onto the floor
    # (it leaves the stand above the hub and hangs in a loose curve to the floor between the back and the right leg,
    # clear of the tripod; down the side away from the clutch's wing, 3 cm off the tube — it ran through both)
    p["AccentCable"].append(s.tube([(mx, my, 1.41), (mx + 0.008, my + 0.02, 1.38), tuple(front + Vector((0.016, 0.03, -0.02))),
                                    tuple(J + Vector((0.02, 0.0, -0.03))), (-0.03, 0.03, 1.15), (-0.03, 0.03, 0.75), (0.0, 0.035, 0.6),
                                    (0.06, 0.035, 0.5), (0.12, 0.075, 0.33), (0.17, 0.105, 0.14), (0.195, 0.125, 0.03),
                                    (0.215, 0.14, 0.009), (0.23, 0.17, 0.009)], 0.0035, res=0, segments_per=3))
    shapebake.detail("mic_stand", det, waves=0.0002, wavy=("Body",))
    return export("mic_stand", p)


MODELS = {
    "mixing_desk": model_mixing_desk,
    "drum_kit": model_drum_kit,
    "mic_stand": model_mic_stand,
    "amp_cabinet": model_amp_cabinet,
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
