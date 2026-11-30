"""Storage furniture modelled as the things they are, not as boxes with a panel pressed in: the office drawer cabinet
(PropKind.Cabinet, the second most common piece in the game) and the bedside table (PropKind.NightTable).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/office_storage.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=cabinet,night_table bakes their maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot, X mirrored). Object names are material roles and moving parts: BodyDrawer{n} (a drawer:
Items.Storage slides it out; its box rides behind its front), Accent…Drawer{n} / PrintDrawer{n} (another material that
rides on drawer n — the number at the very end of the name). One model for every style (the cabinet opens: no family
versions). The cabinet used to be made by office_cabinet.py.
"""
import math
import os
import sys

import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import kitchen  # noqa: E402  (door_panel)
import machines as mc  # noqa: E402  (printed plates)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


def export(filename):
    """Every mesh in the scene, meshfix (furniture stands on the floor; a drawer and what rides on it are not pulled to
    the carcass), then the FBX into <root>/Props/."""
    import bpy
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def frame(size, loc, border, r=0.002):
    """A rectangular frame open along Y (a label holder): a rounded box with a hole through it."""
    outer = s.rbox(size, loc, r=r, seg=1)
    cut = s.rbox((size[0] - 2 * border, size[1] + 0.02, size[2] - 2 * border), loc, r=0)
    bm = s.boolean(outer, cut, "DIFFERENCE")
    s.bevel_edges(bm, min(r, border * 0.3), 1, angle=50)
    return bm


def flat_pull(x, z, y_face, length, height=0.026, thick=0.01, stand=0.015):
    """A horizontal flat bar pull: a bar `length` wide on two round standoffs that go 5 mm into the face (at y_face, the
    front looking -Y) — the bright line across each drawer that reads from across the room."""
    y = y_face - stand - thick / 2
    bar = s.rbox((length, thick, height), (x, y, z), r=0.0045, seg=2)
    posts = [s.rcyl(0.008, stand + 0.007, (x + dx * (length / 2 - 0.03), y_face - stand / 2 + 0.0025, z), axis="Y",
                    seg=12, r=0.002, bevel_seg=1) for dx in (-1, 1)]
    return [bar] + posts


# --------------------------------------------------------------------------- the office drawer cabinet

def model_cabinet():
    """Office drawer cabinet 0.9 x 0.5 x 1.19 (the footprint, height and drawers as before: Furnisher puts things on its
    top at 1.2, Items.Storage slides the drawers): powder-coated sheet steel. A carcass of two full-height sides, a back,
    runner shelves and a bottom over a dark plinth set 4 cm back; a top with a rolled edge that stands a little proud of
    the fronts; three drawers (BodyDrawer0 bottom .. 2 top: a box behind each front), each front a pressed panel with
    rolled edges and an 8 mm dark gap to its neighbours — the main lines of the drawing. On each front a satin-steel bar
    pull on standoffs and a label holder above it with its printed card (AccentDrawer{k}, PrintDrawer{k}); a lock in
    the top drawer. Spot welds along the sides and screws in the label holders only in the baked maps.

    What reads at 3–5 m: the three dark gap lines, the bright bars of the pulls, the rolled edges of the fronts and the
    top catching the lamp, the shadow band of the recessed plinth."""
    W, D, H = 0.9, 0.5, 1.19
    front = -0.236                                    # the carcass's front edge
    face = -0.258                                     # the drawer fronts' faces
    top_z = 1.165                                     # the top slab's underside
    plinth = 0.064
    pitch, gap = 0.362, 0.01
    body = s.cupboard(-W / 2, W / 2, front, D / 2, 0.0, top_z + 0.004, t=0.02, top=False, bottom=False,
                      shelves=(0.075 + pitch - gap / 2 - 0.009, 0.075 + 2 * pitch - gap / 2 - 0.009), r=0.003)
    body.append(s.rbox((W - 2 * 0.02 + 0.008, D - 0.01, 0.018), (0, front + 0.003 + (D / 2 - front - 0.003) / 2, plinth + 0.009),
                       r=0.002, seg=1))                                                    # the bottom over the plinth
    # the top: a pressed slab with a rolled front edge, 4 mm over the fronts' faces' line, 4 mm into the sides
    body.append(s.rbox((W, D / 2 - face + 0.004, 0.026), (0, (D / 2 + face - 0.004) / 2, top_z + 0.013), r=0.009, seg=3))
    parts = {"Body": body}
    pulls, labels = {}, []
    for k in range(3):
        z0 = 0.075 + k * pitch
        z1 = z0 + pitch - gap
        mid = (z0 + z1) / 2
        drawer = [kitchen.door_panel(W - 0.016, face, front + 0.002, z0, z1, r=0.016, crown=0.002, cuts=1)]
        drawer += s.tray(-0.40, 0.40, front + 0.004, 0.178, z0 + 0.02, 0.19, t=0.012)
        parts[f"BodyDrawer{k}"] = drawer
        pz = mid + 0.035
        acc = flat_pull(0, pz, face, 0.32, height=0.032)
        acc.append(frame((0.13, 0.008, 0.058), (0, face - 0.002, pz + 0.075), 0.009))   # label holder (2 mm into the face)
        if k == 2:
            acc.append(s.rcyl(0.013, 0.02, (0.36, face - 0.006, z1 - 0.05), axis="Y", seg=14, r=0.003, bevel_seg=1))
        pulls[k] = acc
        labels.append((k, pz + 0.075))
    # (the plinth ends 4 mm into the back panel: from behind the carcass goes down to the floor)
    kb = D / 2 - 0.008
    parts["AccentKick"] = [s.rbox((W - 2 * 0.02 + 0.008, kb - front - 0.04, plinth + 0.004),
                                  (0, (kb + front + 0.04) / 2, plinth / 2 + 0.002), r=0.003, seg=1)]
    for name, bms in parts.items():
        s.part(name, bms)
    for k, bms in pulls.items():
        s.part(f"AccentDrawer{k}", bms)
    for k, lz in labels:
        mc.plates(f"PrintDrawer{k}", [mc.Plate("boxlabel" if k % 2 else "boxlabel2", (0, face - 0.0005, lz), 0.112, 0.04,
                                               thick=0.004, rest="white")])
    # only in the baked maps: spot welds along the sides' front and back edges and over the plinth, screws in the
    # label holders, the sheet a little uneven
    extra = []
    for sx, axis in ((-1, "-X"), (1, "X")):
        extra += shapebake.rivets([(sx * W / 2, front + 0.02, 0.12 + i * 0.105) for i in range(10)], axis, r=0.003, h=0.0007)
        extra += shapebake.rivets([(sx * W / 2, D / 2 - 0.02, 0.12 + i * 0.105) for i in range(10)], axis, r=0.003, h=0.0007)
    for k, lz in labels:
        extra += shapebake.rivets([(x, face - 0.0062, lz) for x in (-0.0605, 0.0605)], "-Y", r=0.0026, h=0.0008)
    shapebake.detail("cabinet", extra, waves=0.0005, wavy=("Body",))
    return export("cabinet")


# --------------------------------------------------------------------------- the bedside table

def model_night_table():
    """Bedside table 0.5 x 0.44, its top at 0.40 (the footprint and the top as before: Furnisher puts a thing on it at
    0.405): a painted carcass (sides, back, a bottom and a shelf between the drawer and an open niche) on four tapered,
    slightly splayed oak legs that run into it; a solid oak top with a softly rounded edge, overhanging the carcass;
    one drawer (BodyDrawer0: a box behind its painted front, a turned brass knob on it — AccentKnobDrawer0) sitting
    in front of the carcass with a dark shadow gap; the lamp on the top at a real bedside lamp's size, 0.45 tall
    (Accent: a 13 cm turned ceramic base, a stem and a finial; Eye: the glowing 25 cm drum shade — GlowLamp hangs
    its light over it).

    What reads at 3–5 m: the warm oak top and legs against the pale carcass, the dark mouth of the niche, the drawer's
    shadow line and the bright knob, the lamp."""
    cx0, cx1, cy0, cy1 = -0.23, 0.23, -0.17, 0.19          # the carcass
    cz0, cz1 = 0.15, 0.378                                 # its bottom and top (2 mm into the oak top)
    t = 0.018
    body = s.cupboard(cx0, cx1, cy0, cy1, cz0, cz1, t=t, shelves=(0.255,), r=0.004)
    parts = {"Body": body}
    parts["TrimTop"] = [s.rbox((0.5, 0.44, 0.03), (0, 0.0, 0.385), r=0.011, seg=3)]   # a 30 mm oak slab
    legs = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 0.17, (cy0 + 0.05 if sy < 0 else cy1 - 0.05)
            # a tapered round leg, its foot 1.5 cm further out than its top (the splay of a mid-century table)
            bm = s.rcyl(0.017, 0.165, (0, 0, 0), seg=16, r=0.003, bevel_seg=1, radius2=0.024)
            s.place(bm, rot=(sy * math.radians(4.5), -sx * math.radians(4.5), 0))
            legs.append(s.place(bm, (x - sx * 0.0005, y - sy * 0.0005, 0.0825 + 0.002)))
            legs.append(s.rbox((0.06, 0.06, 0.012), (x, y, cz0 - 0.004), r=0.003, seg=1))   # the mounting plate under the bottom
    parts["AccentLeg"] = legs
    # the drawer: a slab front with a softly rounded edge, 3 mm in front of the carcass's edge, the box behind it
    dz0, dz1 = 0.264, 0.366
    front = s.rbox((0.42, 0.025, dz1 - dz0), (0, cy0 + 0.002 - 0.0125, (dz0 + dz1) / 2), r=0.006, seg=2)   # (2 mm into the carcass's edge)
    parts["BodyDrawer0"] = [front] + s.tray(-0.185, 0.185, cy0 + 0.002, 0.15, dz0 + 0.01, 0.08, t=0.01)
    yk = cy0 - 0.025                                        # the front's face
    # a turned brass knob 45 mm across, 36 mm out: a waisted neck and a domed cap (what catches the light on the front)
    knob = s.lathe([(0.0, 0.0), (0.012, 0.0), (0.009, 0.006), (0.0075, 0.014), (0.017, 0.021), (0.0225, 0.028),
                    (0.021, 0.033), (0.013, 0.0365), (0.0, 0.0375)], seg=18, axis="Z")
    s.place(knob, rot=(math.radians(90), 0, 0))             # (its foot at the face, its cap towards -Y)
    parts["AccentKnobDrawer0"] = [s.place(knob, (0, yk + 0.003, (dz0 + dz1) / 2))]
    # the lamp (GlowLamp hangs its light over the shade, wherever the shade is): a real bedside lamp 0.44 tall —
    # a 13 cm turned ceramic base (a foot, a round belly, a waisted neck), a brass collar and stem up into a 25 cm
    # drum shade that tapers a little, a brass finial on the harp over it
    lx, ly = 0.1, 0.065
    parts["Accent"] = [s.lathe([(0.0, 0.398), (0.056, 0.398), (0.06, 0.402), (0.058, 0.409), (0.05, 0.413), (0.058, 0.43),
                                (0.066, 0.46), (0.066, 0.49), (0.057, 0.52), (0.036, 0.548), (0.022, 0.566), (0.024, 0.574),
                                (0.015, 0.58), (0.0, 0.581)], seg=28, loc=(lx, ly, 0)),
                       s.rcyl(0.014, 0.016, (lx, ly, 0.586), seg=16, r=0.003, bevel_seg=1),          # the brass collar (into the neck)
                       s.rcyl(0.0055, 0.06, (lx, ly, 0.62), seg=10, r=0.002, bevel_seg=1),           # the stem, up into the shade
                       s.lathe([(0.0, 0.8335), (0.008, 0.8335), (0.0095, 0.841), (0.006, 0.848), (0.0, 0.85)],
                               seg=12, loc=(lx, ly, 0))]                                             # the finial on the shade's top
    # the shade: 25 cm across at the bottom, 20 cm at the top, 21 cm tall, a rolled hem at both rims
    parts["Eye"] = [s.lathe([(0.0, 0.625), (0.121, 0.625), (0.125, 0.629), (0.124, 0.636), (0.102, 0.826), (0.1, 0.834),
                             (0.096, 0.836), (0.0, 0.836)], seg=32, loc=(lx, ly, 0))]
    for name, bms in parts.items():
        s.part(name, bms)
    shapebake.detail("night_table", [], waves=0.0)
    return export("night_table")


MODELS = {
    "cabinet": model_cabinet,
    "night_table": model_night_table,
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
