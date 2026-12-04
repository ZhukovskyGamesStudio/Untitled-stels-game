"""Desks modelled as the things they are, not as a slab on two boards: the office desk (a laminate top with dark edge
banding on a powder-coated steel frame) and the clinic's consulting desk (a soft-formed top over a drawer pedestal).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/office_desks.py -- Assets/_Game/Art/Models [--only desk,doctor_desk]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=desk,doctor_desk bakes their own maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Object names are material roles: Body (the laminate), Accent… (steel, plastic,
rubber: a part of another material has a name of its own for AssetBuilder.Surfaces.PartSurfaces), Trim (bright steel),
Eye (a screen's glass: ScreenFaces fits the picture on it), Keys (keyboard.py). The office desk's pedestal drawers open
(BodyDrawer0..2, Items.Storage; AccentPullDrawer{n} rides on drawer n); so do the consulting desk's (TrimPullDrawer{n}),
and the things lying on it are spots (Loose<Item>{n}: Items.PropSpots), not geometry the desk keeps.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import keyboard  # noqa: E402
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


def export(filename):
    """meshfix (furniture stands on the floor), then the FBX into <root>/Props/."""
    import bpy
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def monitor(x, y_face, z0, w, h, foot_y, chin=0.024, depth=0.032):
    """A flat monitor facing -Y: a thin housing with a narrow bezel and a deeper chin, a rounded hump on its back, a
    neck down to an oval-ish foot standing on the desk at foot_y (z0 the desk's top). Returns (housing parts, glass)."""
    zc = z0 + 0.19 + h / 2                                          # (the housing's bottom 19 cm over the desk)
    yc = y_face + depth / 2
    housing = [s.rbox((w, depth, h), (x, yc, zc), r=0.006, seg=2),
               s.rbox((w * 0.62, 0.05, h * 0.6), (x, y_face + depth + 0.012, zc + 0.01), r=0.018, seg=2),   # the hump (into the back)
               s.rbox((0.07, 0.03, 0.32), (x, y_face + depth + 0.042, z0 + 0.165), r=0.012, seg=2),          # the neck, into the hump
               s.rbox((0.24, 0.17, 0.012), (x, foot_y, z0 + 0.0045), r=0.006, seg=2)]                     # the foot (1.5 mm into the top)
    # the glass: 4 mm thick, 1 mm proud of the housing's face, the bezel 12 mm and the chin wider
    gw, gh = w - 0.024, h - 0.012 - chin
    glass = s.rbox((gw, 0.004, gh), (x, y_face + 0.001, zc + (chin - 0.012) / 2), r=0.0008, seg=1)
    return housing, glass


def d_pull(x, z, y_face, length=0.128, r=0.006, stand=0.022):
    """A steel D pull on two stand-offs, their backs 3 mm into the face at y_face (front = -Y)."""
    y_bar = y_face - stand
    out = [s.rcyl(r, length, (x, y_bar, z), axis="X", seg=8, r=r * 0.4, bevel_seg=1)]
    out += [s.rcyl(r * 0.8, stand + 0.003, (x + d * (length / 2 - 0.012), y_face - stand / 2 + 0.0015, z), axis="Y", seg=6,
                   r=0.0015, bevel_seg=1) for d in (-1, 1)]
    return out


def model_desk():
    """Office desk 1.6 x 0.8, its top at 0.918 (LevelMetrics.DeskTop: a jump up), the kind every open-plan office has:
    a 25 mm laminate top with a dark ABS edge band round it (the thin dark line that draws the top's edge from across a
    room), 30 mm, standing on two closed steel 'O' frames of rectangular tube (posts, foot rail on levelling glides, top rail
    under the top), a three-drawer laminate pedestal on a dark plinth at one end (the desk's block of mass; its drawers
    open: a hollow carcass, a box behind each front), a beam from the far frame to it, a steel modesty panel bolted to the
    back posts, a round cable grommet in the top that the monitor's cable runs into. On it: a big flat monitor, nothing
    else (a keyboard and a mouse baked into the top looked like things to take: the top stays clear for Furnisher's loot).
    What reads at 3–5 m: the dark band under the pale top, the dark frames with the light through them, the pale
    pedestal with its gaps and pulls, the panel shadow at the back of the knee space, the monitor's dark housing."""
    top_z, t = 0.918, 0.03
    parts = {"Body": [s.rbox((1.592, 0.792, t), (0, 0, top_z - t / 2), r=0.003, seg=2)]}
    # the edge band: 4 mm strips, 0.5 mm proud of the top's surface, 2 mm into its edge; the side strips 0.5 mm lower
    # (no two top faces in one plane where they cross at the corners)
    bh = t + 0.0005
    band = [s.rbox((1.6, 0.006, bh), (0, sy * 0.397, top_z + 0.0005 - bh / 2), r=0.0015, seg=1) for sy in (-1, 1)]
    band += [s.rbox((0.006, 0.79, bh - 0.0005), (sx * 0.797, 0, top_z - bh / 2), r=0.0015, seg=1) for sx in (-1, 1)]
    parts["AccentEdge"] = band
    # the frames: rectangular tube, the foot rail on glides, the top rail 3 mm into the top's underside
    frame, glides = [], []
    for sx in (-1, 1):
        x = sx * 0.735
        frame.append(s.rbox((0.05, 0.74, 0.04), (x, 0, 0.034), r=0.008, seg=1))                  # foot rail 14..54 mm
        frame.append(s.rbox((0.05, 0.72, 0.034), (x, 0, top_z - t - 0.014), r=0.006, seg=1))     # top rail
        for y in (-0.29, 0.29):
            frame.append(s.rbox((0.046, 0.07, 0.84), (x, y, 0.457), r=0.007, seg=1))             # posts, into both rails
        glides += [s.rcyl(0.017, 0.02, (x, y, 0.01), seg=8, r=0.003, bevel_seg=1) for y in (-0.33, 0.33)]
    frame.append(s.rbox((0.995, 0.05, 0.04), (-0.2175, 0.10, top_z - t - 0.019), r=0.006, seg=2))   # the beam: frame to pedestal
    parts["AccentFrame"] = frame
    # the pedestal at Blender +X (Unity mirrors X: on the left seen from the front, under the sitter's right hand) —
    # a hollow laminate carcass screwed under the top, a file, a box and a pencil drawer (BodyDrawer0 bottom .. 2 top: a
    # box behind each 18 mm front, 3 mm shadow gaps), a lip pull each, on a dark plinth set 4.5 cm back
    qx, qw, q_front = 0.48, 0.42, -0.31
    parts["BodyPedestal"] = s.cupboard(qx - qw / 2, qx + qw / 2, q_front, q_front + 0.59, 0.05, top_z - t + 0.002, t=0.018, r=0.003)
    q_fronts = [(0.055, 0.40, 0.29), (0.403, 0.70, 0.21), (0.703, top_z - t - 0.004, 0.13)]
    for k, (z0, z1, h) in enumerate(q_fronts):
        front = s.rbox((qw - 0.006, 0.02, z1 - z0), (qx, q_front - 0.008, (z0 + z1) / 2), r=0.003, seg=2)
        tray = s.tray(qx - qw / 2 + 0.024, qx + qw / 2 - 0.024, q_front - 0.0, q_front + 0.54, z0 + 0.016, h, t=0.012, r=0.0)
        parts[f"BodyDrawer{k}"] = [front] + tray
        # an aluminium lip pull along the front's top edge (a modern pedestal's: one bright line per drawer, 1.4 cm proud)
        parts[f"AccentPullDrawer{k}"] = [s.rbox((0.22, 0.03, 0.012), (qx, q_front - 0.018 - 0.012 + 0.003, z1 - 0.008), r=0.003, seg=1)]
    parts["AccentKick"] = [s.rbox((qw - 0.03, 0.55, 0.054), (qx, 0.01, 0.027), r=0.003, seg=1)]
    parts["AccentGlide"] = glides
    # the modesty panel: folded sheet steel between the back posts (its ends inside them)
    parts["AccentPanel"] = [s.rbox((1.43, 0.012, 0.34), (0, 0.30, 0.70), r=0.005, seg=2)]
    # the cable grommet behind the monitor: a plastic cup in a hole, its flange crossing the top's surface
    gx, gy = 0.2, 0.31
    grommet = [s.lathe([(0.0, top_z - 0.012), (0.029, top_z - 0.012), (0.029, top_z - 0.0005), (0.035, top_z - 0.0005),
                        (0.035, top_z + 0.0012), (0.032, top_z + 0.0024), (0.0, top_z + 0.0018)], seg=16, loc=(gx, gy, 0))]
    parts["AccentGrommet"] = grommet
    housing, glass = monitor(0.0, 0.155, top_z, 0.68, 0.41, 0.2)
    parts["AccentMonitor"] = housing
    parts["Eye"] = [glass]
    # the monitor's cable: out of the hump, down into the grommet
    cable = [s.tube([(0.03, 0.228, top_z + 0.28), (0.07, 0.27, top_z + 0.12), (0.15, 0.30, top_z + 0.02), (gx, gy, top_z + 0.002)],
                    0.0035, res=1, segments_per=5)]
    parts["AccentCable"] = cable
    for name, bms in parts.items():
        s.part(name, bms)
    # baked only: the four bolts holding the panel to each frame's posts
    extra = shapebake.rivets([(sx * 0.695, 0.2938, z) for sx in (-1, 1) for z in (0.58, 0.82)], "-Y", r=0.006, h=0.0015)
    shapebake.detail("desk", extra, waves=0.0003, wavy=("AccentPanel",))
    return export("desk")


def model_doctor_desk():
    """Doctor's consulting desk 1.4 x 0.7, top at 0.76 (the footprint as before): a beech laminate top with a soft-formed
    front edge, overhanging its frame 6 cm at the front and the ends, on two 25 mm beech end panels (each on two feet
    with a notch between them, on glides) — the desk's two-tone frame; between the left panel and the knee space a pale
    grey three-drawer pedestal (a pencil drawer, a box drawer, a deep file drawer: slab fronts with 5 mm gaps over a
    dark hollow carcass, a steel D pull each, a lock on the top one) on a recessed dark plinth; a dark 12 mm shadow gap
    between the frame and the top (rails set 2 cm in); a grey modesty panel at the back. On it: a monitor; a light
    keyboard and mouse and a stethoscope coiled in the back left corner are spots, not geometry the desk keeps
    (LooseGamekeyboard0, LooseMouse0, LooseStethoscope0: Items.PropSpots — the game takes them off and now and then lays
    the real thing there; the front left stays clear for Furnisher's loot). The drawers open (BodyDrawer0 bottom .. 2
    top, a box behind each front in a hollow carcass; TrimPullDrawer{n} — the pull, and the lock on the top one — rides
    on drawer n). What reads: the beech top and ends framing the pale pedestal, the top's shadow line over everything,
    the dark gaps between the fronts and their bright pulls."""
    top_z, t = 0.76, 0.028
    under = top_z - t                                                   # 0.732
    gap = 0.012                                                         # the dark shadow gap between top and carcass
    # the beech top over two beech end panels (25 mm, floor to the shadow gap: the desk's two-tone frame), each panel
    # standing on two feet — a 4 cm notch cut out of its foot between them — 6 cm in from the top's ends and front
    pe0, pe1 = -0.29, 0.31                                              # the end panels' front and back edges
    pz1 = under - gap
    ends = []
    for xc in (-0.6275, 0.6275):
        panel = s.rbox((0.025, pe1 - pe0, pz1 - 0.008), (xc, (pe0 + pe1) / 2, (pz1 + 0.008) / 2), r=0.004, seg=2)   # (on glides)
        notch = s.rbox((0.05, pe1 - pe0 - 0.16, 0.08), (xc, (pe0 + pe1) / 2, 0.0), r=0.0, seg=1)
        panel = s.boolean(panel, notch, "DIFFERENCE")
        s.bevel_edges(panel, 0.003, 1, angle=50)
        ends.append(panel)
    parts = {"Body": [s.rbox((1.4, 0.7, t), (0, 0, top_z - t / 2), r=0.009, seg=3)] + ends}
    x0, x1 = -0.616, -0.21                                              # the pedestal, between the left panel and the knee space
    px, pw = (x0 + x1) / 2, x1 - x0
    front = -0.265                                                      # its carcass's front (the fronts' faces 3 mm behind the panels')
    base = 0.048                                                        # over the plinth
    # the carcass: hollow, open at the front (its sides' edges hide behind the fronts), standing on the plinth
    case = s.cupboard(x0, x1, front, front + 0.565, base, pz1, t=0.018, r=0.003)
    # three drawer fronts, 18 mm slabs with 5 mm gaps over the carcass's front, each with its box behind it: what
    # shows through the gaps is the dark inside of the carcass (the drawers' shadow)
    fronts = [(0.052, 0.33), (0.335, 0.545), (0.55, pz1 - 0.004)]
    face = front - 0.004 - 0.018
    for k, (z0, z1) in enumerate(fronts):
        slab = s.rbox((pw - 0.008, 0.018, z1 - z0), (px, front - 0.004 - 0.009 + 0.001, (z0 + z1) / 2), r=0.003, seg=2)
        box = s.tray(x0 + 0.024, x1 - 0.024, front - 0.004, front + 0.5, z0 + 0.016, min(z1 - z0 - 0.04, 0.24), t=0.012, r=0.0)
        parts[f"BodyDrawer{k}"] = [slab] + box
        parts[f"TrimPullDrawer{k}"] = d_pull(px, z1 - 0.06 if z1 - z0 > 0.25 else (z0 + z1) / 2, face)
    parts["TrimPullDrawer2"].append(s.rcyl(0.009, 0.01, (px + 0.14, face - 0.003, 0.69), axis="Y", seg=12, r=0.002, bevel_seg=1))  # lock
    m0, m1 = x1 - 0.004, 0.6275 - 0.0125 + 0.002                       # (its ends 4 / 2 mm into the pedestal and the panel)
    case.append(s.rbox((m1 - m0, 0.018, 0.44), ((m0 + m1) / 2, 0.27, pz1 - 0.22 + 0.003), r=0.004, seg=2))   # modesty panel
    parts["BodyCase"] = case
    kick = [s.rbox((pw - 0.03, 0.52, base + 0.004), (px, front + 0.04 + 0.26, base / 2 + 0.002), r=0.003, seg=1)]    # plinth, 4 cm back
    # the shadow gap: dark rails set 2 cm in, from the carcass's and the panels' tops 3 mm into the top's underside
    kick.append(s.rbox((pw - 0.04, 0.52, gap + 0.006), (px, front + 0.2825, under - gap / 2), r=0.002, seg=1))
    for xc in (-0.6275, 0.6275):
        kick.append(s.rbox((0.013, pe1 - pe0 - 0.04, gap + 0.006), (xc, (pe0 + pe1) / 2, under - gap / 2), r=0.002, seg=1))
        # levelling glides under the panels' feet (2 mm into them)
        kick += [s.rcyl(0.014, 0.01, (xc, y, 0.004), seg=10, r=0.002, bevel_seg=1) for y in (pe0 + 0.04, pe1 - 0.04)]
    parts["AccentKick"] = kick
    housing, glass = monitor(0.12, 0.15, top_z, 0.54, 0.32, 0.19, depth=0.028)
    parts["AccentMonitor"] = housing
    parts["Eye"] = [glass]
    # the spots (only their bounds matter: the game takes them off). The stethoscope coiled in the back left corner:
    # tubing from the chest piece round to the Y, steel ear tubes — one object
    zs = top_z + 0.007
    chest = (-0.33, 0.06)
    steth = [s.tube([(chest[0] - 0.02, chest[1], zs), (-0.42, 0.0, zs), (-0.56, 0.03, zs), (-0.6, 0.15, zs),
                     (-0.53, 0.22, zs), (-0.46, 0.2, zs)], 0.008, res=1, segments_per=4)]
    steth.append(s.rcyl(0.024, 0.012, (chest[0], chest[1], top_z + 0.006), seg=16, r=0.003, bevel_seg=1))              # diaphragm
    steth.append(s.rcyl(0.004, 0.03, (chest[0] - 0.025, chest[1], zs + 0.001), axis="X", seg=8, r=0.001, bevel_seg=1))  # its stem
    steth.append(s.rcyl(0.011, 0.024, (-0.46, 0.2, zs), axis="X", seg=10, r=0.002, bevel_seg=1))                        # the Y
    for end in ((-0.33, 0.25), (-0.34, 0.16)):
        steth.append(s.tube([(-0.452, 0.2, zs), ((-0.452 + end[0]) / 2, (0.2 + end[1]) / 2 + 0.01, zs), (end[0], end[1], zs)],
                            0.0045, res=1, segments_per=3))
        steth.append(s.ball(0.01, (end[0], end[1], zs + 0.002), seg=6))                                               # ear tips
    parts["LooseStethoscope0"] = steth
    # the mouse 33 cm right of the keyboard's middle (keyboard.py's mouse body, on its own)
    mx, my = 0.08 + 0.33, -0.14 - 0.012
    parts["LooseMouse0"] = [s.loft([(0.0, 0.029, 0.054, 2.6), (0.012, 0.031, 0.056, 2.5), (0.026, 0.027, 0.047, 2.3, 0, 0.004),
                                    (0.034, 0.016, 0.03, 2.2, 0, 0.008), (0.0365, 0.0, 0.0, 2, 0, 0.01)], seg=24, loc=(mx, my, top_z))]
    for name, bms in parts.items():
        s.part(name, bms)
    keyboard.add("LooseGamekeyboard0", (0.08, -0.14, top_z), light=True, mouse=0)
    shapebake.detail("doctor_desk", [], waves=0.0)
    return export("doctor_desk")


MODELS = {
    "desk": model_desk,
    "doctor_desk": model_doctor_desk,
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
