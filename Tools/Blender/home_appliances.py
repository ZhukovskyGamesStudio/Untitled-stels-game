"""Home appliances modelled as the things they are, in the house language of the fridge and the stove (kitchen.py,
rooms_wet.py) and the copier (office_boards.py): the front-loading washing machine, the under-counter dishwasher, the
countertop microwave and the bean-to-cup coffee machine. A pale box with a dark square on it is what they were; what
reads as an appliance across a room is how it is made â€” a painted steel wrap with its seams, a moulded plastic fascia of
another colour, a chromed door ring, a dark glass window, a knob with its skirt, a dark plinth and the shadow under it.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/home_appliances.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=washing_machine,dishwasher,microwave,coffee_machine bakes
      their own maps with them â€” shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor (the microwave and
the coffee machine: on their own bottom, they stand on a worktop) in the middle of the footprint (Furnisher.Foot;
Unity mirrors X). Object names are material roles: Body (the painted / enamelled shell), Accentâ€¦ (a part of another
real material has a name of its own for AssetBuilder.Surfaces.PartSurfaces), Trim (the dishwasher's worktop), Eye (a
display: the game puts the machine's picture on it â€” ScreenLooks; every Eye is the old model's, unchanged). Only the
dishwasher, the washing machine and the microwave open: the dishwasher's front pulls out like a drawer (BodyDrawer0),
the other two swing their doors (BodyDoorR0); what rides on a moving part ends in its name (Drawer0, Door0).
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
from kitchen import bar_handle, door_panel  # noqa: E402
from rooms2_work import prism, revolve  # noqa: E402
from rooms_fun import merge  # noqa: E402

DEG = math.pi / 180


class Parts(dict):
    """name â†’ list of bmeshes, a list made on first use."""

    def add(self, name, *bms):
        self.setdefault(name, []).extend(bms)


def export(filename, parts, soft=()):
    """The parts as objects, meshfix (it stands on the floor; the drawer and what rides on it stay put), the box and
    triangles printed, then the FBX into <root>/Props/. soft: curved castings and glass (a dome, a ring, a knob, china)
    â€” plain smooth normals split at real creases: Weighted Normal on a curved shell favours its big faces (facets)."""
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
    print(f"MODEL {filename}: tris {tris}  x {lo.x:+.3f}..{hi.x:+.3f}  y {lo.y:+.3f}..{hi.y:+.3f}  z {lo.z:+.3f}..{hi.z:+.3f}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- helpers

def ring(profile, loc, seg=48):
    """A ring turned about the Y axis, facing -Y: profile is a closed (r, z) outline, z forward of loc (rooms2_work.revolve)."""
    bm = revolve(profile, seg=seg)
    s.place(bm, rot=(math.pi / 2, 0, 0))
    return s.place(bm, loc)


def flat_bar(x0, x1, z, y_face, height=0.028, thick=0.014, stand=0.02):
    """A horizontal flat pull from x0 to x1 on a face at y_face (looking -Y): the bar wide enough to read across a room,
    held off by two round standoffs that go 4 mm into the face."""
    y = y_face - stand - thick / 2 + 0.002
    bar = s.rbox((x1 - x0, thick, height), ((x0 + x1) / 2, y, z), r=0.006, seg=2)
    posts = [s.rcyl(0.009, stand + 0.006, (x, y_face - stand / 2 + 0.002, z), axis="Y", seg=12, r=0.002, bevel_seg=1)
             for x in (x0 + 0.04, x1 - 0.04)]
    return [bar] + posts


def bars(*boxes):
    """Thin wire bars, unbevelled (a 3â€“5 mm wire has no edge to catch): boxes of (size, centre)."""
    return [s.rbox(size, c, r=0.0) for size, c in boxes]


def wire_basket(x0, x1, y0, y1, z0, h, pitch=0.07, side_pitch=0.1, floor_pitch=0.065):
    """A dishwasher's basket of coated wire: a bottom frame and a top rim of 5 mm wire, 4 mm corner posts, 3 mm
    uprights round the sides and floor wires front to back. The wires cross by volume, never face to face: the rails
    along Y sit 3 mm over those along X, an upright ends in the middle of the rails it meets."""
    out = []
    for z in (z0, z0 + h):
        out += bars(((x1 - x0 + 0.005, 0.005, 0.005), ((x0 + x1) / 2, y0, z)),
                    ((x1 - x0 + 0.005, 0.005, 0.005), ((x0 + x1) / 2, y1, z)),
                    ((0.005, y1 - y0, 0.005), (x0, (y0 + y1) / 2, z + 0.003)),
                    ((0.005, y1 - y0, 0.005), (x1, (y0 + y1) / 2, z + 0.003)))
    out += bars(*[((0.004, 0.004, h), (x, y, z0 + h / 2)) for x in (x0, x1) for y in (y0, y1)])
    n = max(1, int((x1 - x0) / pitch))
    for k in range(1, n):
        x = x0 + (x1 - x0) * k / n
        out += bars(((0.003, 0.003, h), (x, y0, z0 + h / 2)), ((0.003, 0.003, h), (x, y1, z0 + h / 2)))
    n = max(1, int((y1 - y0) / side_pitch))
    for k in range(1, n):
        y = y0 + (y1 - y0) * k / n
        out += bars(((0.003, 0.003, h), (x0, y, z0 + h / 2 + 0.0015)), ((0.003, 0.003, h), (x1, y, z0 + h / 2 + 0.0015)))
    n = max(1, int((x1 - x0) / floor_pitch))
    for k in range(1, n):
        x = x0 + (x1 - x0) * k / n
        out += bars(((0.003, y1 - y0, 0.003), (x, (y0 + y1) / 2, z0 + 0.003)))
    return out


# --------------------------------------------------------------------------- washing machine

def model_washing_machine():
    """Front-loading washing machine 0.6 x 0.6 x 0.85 (the footprint as before). What it is: a white painted steel wrap
    on four rubber feet (a seam at the front corners where the front panel meets the sides, a plinth seam at 7 cm), a
    plastic worktop lid with a 2 mm overhang, a dark plastic control fascia standing 17 mm proud across the top of the
    front â€” the white detergent drawer at its left with a finger notch, three buttons under the display (Eye, the old
    one unchanged), the programme dial with a chromed skirt and a grip bar, the power button â€” and the round door: a
    chromed ring 47 cm across standing 4 cm off the front with its moulded grip lug, the dark glass porthole sunk 1 cm
    behind the ring's face. A filter flap low on the front over a dark reveal; the hose fittings and transport bolts on the
    back in shallow sockets with a grey plastic floor (AccentPlug); the sides one folded sheet with a seam near the back. What reads at 3â€“6 m: the big bright ring with the dark disc in it, the dark band of the fascia with the
    white drawer and the dial, the shadow under the machine."""
    p, det = Parts(), []
    F = -0.272                                    # the front panel's face
    cz = 0.43                                     # the door's centre
    shell = s.rbox((0.596, 0.57, 0.806), (0, F + 0.285, 0.025 + 0.403), r=0.014, seg=3)
    for x in (-0.28, 0.28):
        s.groove(shell, "X", x, 0.004, 0.0025)    # the front panel's seams at the corners
    s.groove(shell, "Z", 0.07, 0.004, 0.0025)     # the plinth seam
    s.groove(shell, "Y", F + 0.545, 0.004, 0.0025)  # the wrap's one fold seam, 2.5 cm in front of the back
    # the back's sockets: shallow recesses (8 mm) with a grey plastic floor — the hose inlet's, the outlet's, three
    # transport bolts' — not through-holes (black)
    back = F + 0.57
    sockets = [(0.22, 0.78, 0.019), (-0.22, 0.7, 0.023), (-0.2, 0.62, 0.02), (0.2, 0.62, 0.02), (0.0, 0.2, 0.02)]
    shell = s.boolean(shell, merge([s.rcyl(r, 0.02, (x, back, z), axis="Y", seg=16, r=0.0) for x, z, r in sockets]),
                      "DIFFERENCE")
    # the drum's mouth behind the door: a round hollow 15 cm in radius, 40 cm deep (lined by the drum below)
    shell = s.boolean(shell, s.rcyl(0.15, 0.42, (0, F + 0.2, cz), axis="Y", seg=40, r=0.0), "DIFFERENCE")
    p.add("Body", shell)
    # the hinge block on the front at the door's right edge seen from the front (Blender -X)
    p.add("Body", s.rbox((0.026, 0.026, 0.09), (-0.249, F - 0.01, cz), r=0.006, seg=2))
    # the drum: a stainless shell 12 mm thick, 4 mm into the hollow's wall, its back with the hub, three lifters
    # (none at the bottom: the loot stands there)
    drum = [ring([(0.142, -0.395), (0.154, -0.395), (0.154, -0.006), (0.142, -0.006)], (0, F, cz), seg=40),
            s.rcyl(0.154, 0.012, (0, F + 0.401, cz), axis="Y", seg=40, r=0.0),
            s.rcyl(0.035, 0.012, (0, F + 0.392, cz), axis="Y", seg=16, r=0.004, bevel_seg=1)]
    for a in (90, 210, 330):
        drum.append(s.rbox((0.03, 0.36, 0.024), (0.0, F + 0.2, cz + 0.136), r=0.008, seg=1))
        bm = drum[-1]
        bmesh.ops.rotate(bm, cent=Vector((0, F, cz)), verts=bm.verts,
                         matrix=Matrix.Rotation(math.radians(a - 90), 3, "Y"))
    p.add("AccentRingDrum", *drum)
    # the filter flap: a white flap 4 mm proud over a dark reveal, its finger slot
    p.add("AccentDark", s.rbox((0.15, 0.006, 0.09), (-0.205, F - 0.001, 0.13), r=0.002, seg=1))
    p.add("Body", s.rbox((0.142, 0.008, 0.082), (-0.205, F - 0.004, 0.13), r=0.004, seg=2))
    p.add("AccentDark", s.rbox((0.045, 0.004, 0.008), (-0.205, F - 0.0085, 0.158), r=0.0015, seg=1))
    p.add("AccentTop", s.rbox((0.6, 0.596, 0.026), (0, 0.004, 0.838), r=0.008, seg=2))
    # the fascia: dark plastic across the top of the front, 2 mm into the lid
    p.add("AccentDark", s.rbox((0.592, 0.03, 0.108), (0, -0.2745, 0.774), r=0.008, seg=2))
    fascia = -0.2895
    soap = s.rbox((0.175, 0.016, 0.072), (-0.19, fascia - 0.0055, 0.776), r=0.005, seg=2)     # 13.5 mm proud
    soap = s.boolean(soap, s.rbox((0.08, 0.03, 0.03), (-0.19, fascia - 0.004, 0.742), r=0.006, seg=2), "DIFFERENCE")
    s.bevel_edges(soap, 0.0015, 1, angle=50)
    p.add("AccentSoap", soap)
    for x in (0.03, 0.065, 0.1):
        p.add("AccentButton", s.rbox((0.026, 0.008, 0.013), (x, fascia - 0.002, 0.745), r=0.003, seg=1))
    p.add("AccentButton", s.rcyl(0.012, 0.008, (0.272, fascia - 0.002, 0.8), axis="Y", seg=16, r=0.002, bevel_seg=1))
    dx, dz = 0.19, 0.772                          # the programme dial
    p.add("AccentRing", s.rcyl(0.043, 0.006, (dx, fascia - 0.002, dz), axis="Y", seg=32, r=0.0015, bevel_seg=1))
    p.add("AccentKnob", s.lathe([(0.034, 0.0), (0.034, 0.012), (0.031, 0.017), (0.0, 0.018)], seg=24, axis="-Y",
                                loc=(dx, fascia - 0.003, dz)),
          s.rbox((0.014, 0.012, 0.056), (dx, fascia - 0.024, dz), r=0.005, seg=2))       # the grip bar across it
    p.add("Eye", s.rbox((0.09, 0.006, 0.035), (0.06, -0.291, 0.79), r=0.003, seg=1))     # (the old display, unchanged)
    # programme ticks round the dial and the maker's badge: baked into the fascia's face
    det += [shapebake.plate((0.004, 0.008), (dx + 0.048 * math.cos(a), fascia, dz + 0.048 * math.sin(a)), axis="-Y",
                            r=0.0015, proud=0.0007) for a in [k * 30 * DEG for k in range(12) if k != 9]]
    det.append(shapebake.plate((0.07, 0.012), (-0.2, F, 0.69), axis="-Y", r=0.003, proud=0.0008))
    # the door (Items.Storage: BodyDoorR0 — hinged at Blender -X, away from the grip lug, which a viewer facing the
    # front sees on the left, as on a real machine; Storage's "right" is transform.right, Unity +X): the door's inner ring of white plastic (the back of the door, seen when it is open) with
    # the hinge arm out to the hinge block — its front edge and outer end are the hinge — and riding on it the chromed
    # ring with its grip lug and the dark glass bowl sunk behind the ring's face
    p.add("BodyDoorR0", ring([(0.105, -0.004), (0.15, -0.004), (0.15, 0.003), (0.105, 0.003)], (0, F, cz), seg=40),
          s.rbox((0.115, 0.026, 0.05), (-0.1875, F - 0.017, cz), r=0.006, seg=2))
    p.add("AccentRingDoor0", ring([(0.165, -0.003), (0.236, -0.003), (0.236, 0.018), (0.233, 0.029), (0.225, 0.036),
                                   (0.198, 0.038), (0.183, 0.034), (0.172, 0.024), (0.165, 0.016)], (0, F, cz), seg=40),
          s.rbox((0.05, 0.03, 0.1), (0.228, F - 0.019, cz), r=0.012, seg=2))
    p.add("AccentGlassDoor0", s.lathe([(0.152, 0.004), (0.152, 0.009), (0.13, 0.012), (0.07, 0.0135), (0.0, 0.014)],
                                      seg=40, axis="-Y", loc=(0, F, cz)))
    # on the machine round the drum's mouth: the dark rubber seal
    p.add("AccentGasket", ring([(0.146, 0.001), (0.168, 0.001), (0.168, 0.02), (0.158, 0.022), (0.146, 0.014)], (0, F, cz), seg=40))
    # feet under the wrap; hose fittings and transport caps on the back
    p.add("AccentKick", *[s.rcyl(0.024, 0.03, (sx * 0.25, y, 0.015), seg=12, r=0.004, bevel_seg=1)
                          for sx in (-1, 1) for y in (-0.22, 0.24)])
    # in the sockets: a grey plastic floor 8 mm in (2 mm into the recess's wall), the inlet's threaded nipple standing
    # out of it, the outlet's spigot, the transport bolts' plugs with a slot
    plug = []
    for x, z, r in sockets:
        plug.append(s.rcyl(r + 0.002, 0.004, (x, back - 0.007, z), axis="Y", seg=16, r=0.0, bevel_seg=1))
    plug += [s.rcyl(0.011, 0.024, (0.22, back + 0.0, 0.78), axis="Y", seg=12, r=0.002, bevel_seg=1),
             s.rcyl(0.013, 0.02, (-0.22, back - 0.002, 0.7), axis="Y", seg=12, r=0.003, bevel_seg=1)]
    plug += [s.rcyl(0.012, 0.006, (x, back - 0.005, z), axis="Y", seg=12, r=0.0015, bevel_seg=1)
             for x, z, _ in sockets[2:]]
    p.add("AccentPlug", *plug)
    det += [shapebake.plate((0.016, 0.003), (x, back - 0.002, z), axis="Y", r=0.001, proud=0.0007) for x, z, _ in sockets[2:]]
    det += shapebake.rivets([(sx * 0.27, back, z) for sx in (-1, 1) for z in (0.1, 0.45, 0.78)], "Y", r=0.005, h=0.0012)
    # the sides: one folded sheet each — no stamped panel; the fold seam near the back is the groove above
    shapebake.detail("washing_machine", det, waves=0.0003, wavy=("Body",))
    return export("washing_machine", p, soft=("AccentGlassDoor0", "AccentRing", "AccentRingDoor0", "AccentRingDrum",
                                              "AccentKnob", "AccentGasket", "BodyDoorR0"))


# --------------------------------------------------------------------------- dishwasher

def model_dishwasher():
    """Under-counter dishwasher 0.6 x 0.62 under its own worktop at 0.92 (footprint, worktop and the moving front as
    before). What it is: a white enamelled steel carcass (hollow: the tub) on four feet behind a dark kick plate set
    5 cm back; a dark control fascia across the top with its programme display (Eye, the old one unchanged) and five
    buttons; a black rubber seal round the tub's mouth that shows as a dark line round the front; the front itself
    (BodyDrawer0: Items.Storage pulls drawers straight out, a drop-down door is not one of its motions) â€” a pressed
    steel panel with rolled edges and a slight crown, a parting line under the handle, a flat steel bar pull â€” and on
    it the two baskets of grey coated wire: plates on edge at the back of the lower one (its front middle is where the
    game lays its loot), cups upside down in the upper one with the spray arm under it. What reads at 3â€“6 m: the
    white front with the bright bar of the pull, the dark fascia band over it, the dark seal line, the shadow of the
    kick under it; opened â€” the wire baskets with their load."""
    p, det = Parts(), []
    front = -0.258                                 # the carcass's front edge
    carc = s.cupboard(-0.297, 0.297, front, 0.31, 0.08, 0.89, t=0.016)
    for side in carc[:2]:                          # the sides: one folded sheet each, its fold seam near the back
        s.groove(side, "Y", 0.285, 0.004, 0.002)
    p.add("Body", *carc)
    p.add("Trim", s.rbox((0.6, 0.62, 0.04), (0, 0, 0.9), r=0.008, seg=2))
    # the fascia over the front (2 mm into the worktop), its buttons; the display is the old one
    p.add("AccentDark", s.rbox((0.592, 0.022, 0.094), (0, -0.2655, 0.836), r=0.006, seg=2))
    fascia = -0.2765
    p.add("AccentButton", *[s.rbox((0.022, 0.007, 0.014), (x, fascia - 0.0015, 0.83), r=0.003, seg=1)
                            for x in (0.06, 0.1, 0.14, 0.18)])
    p.add("AccentButton", s.rcyl(0.012, 0.007, (0.245, fascia - 0.0015, 0.83), axis="Y", seg=12, r=0.002, bevel_seg=1))
    p.add("Eye", s.rbox((0.09, 0.008, 0.026), (-0.17, -0.276, 0.83), r=0.003, seg=1))     # (unchanged)
    det += [shapebake.plate((0.012, 0.003), (x, fascia, 0.85), axis="-Y", r=0.001, proud=0.0007) for x in (0.06, 0.1, 0.14, 0.18)]
    det.append(shapebake.plate((0.06, 0.012), (-0.05, fascia, 0.83), axis="-Y", r=0.003, proud=0.0007))   # the maker's badge
    # the tub's seal round its mouth (1 mm behind the front's back, 2.5 mm into the carcass's edge)
    gy, gd = front - 0.0005, 0.004
    p.add("AccentGasket", *[s.rbox((0.018, gd, 0.69), (sx * 0.286, gy, 0.445), r=0.002, seg=1) for sx in (-1, 1)],
          *[s.rbox((0.556, gd - 0.001, 0.016), (0, gy, z), r=0.002, seg=1) for z in (0.106, 0.786)])
    # the front: pressed steel, a parting line under the pull
    door = door_panel(0.584, -0.282, -0.262, 0.105, 0.785, r=0.01, crown=0.002, cuts=3)
    s.groove(door, "Z", 0.215, 0.004, 0.002)
    p.add("BodyDrawer0", door)
    p.add("AccentHandleDrawer0", *flat_bar(-0.23, 0.23, 0.737, -0.282, height=0.034, thick=0.014, stand=0.016))
    det.append(shapebake.plate((0.07, 0.01), (0.21, -0.282, 0.66), axis="-Y", r=0.003, proud=0.0007))
    # the baskets ride on the front (their front rails 1 mm into its back): lower one for plates, upper one for cups,
    # the spray arm under it
    y0, y1 = -0.26, 0.268
    rack = wire_basket(-0.26, 0.26, y0, y1, 0.13, 0.13) + wire_basket(-0.26, 0.26, y0, y1, 0.49, 0.09, pitch=0.08)
    rack += [s.rbox((0.42, 0.03, 0.01), (0, 0.0, 0.468), r=0.003, seg=1, rot=(0, 0, 20 * DEG)),
             s.rcyl(0.018, 0.03, (0, 0.0, 0.477), seg=12, r=0.003, bevel_seg=1)]
    p.add("AccentRackDrawer0", *rack)
    dish = [s.rcyl(0.088, 0.012, (x, 0.172, 0.1335 + 0.088), axis="X", seg=14, r=0.004, bevel_seg=1)
            for x in (-0.13, -0.065, 0.0, 0.065, 0.13)]                                   # plates on edge at the back, on the floor wires
    dish += [s.lathe([(0.04, 0.0), (0.04, 0.004), (0.034, 0.075), (0.03, 0.079), (0.0, 0.08)], seg=12, loc=(x, y, 0.4935))
             for x, y in ((-0.15, -0.09), (-0.05, -0.09), (0.05, 0.11), (0.15, 0.11))]   # cups upside down, rims on the wires
    p.add("AccentDishDrawer0", *dish)
    # the plinth: a dark kick plate 4 cm back (vents in it baked), the base behind it closing the sides
    p.add("AccentKick", s.rbox((0.584, 0.02, 0.104), (0, -0.215, 0.052), r=0.003, seg=1),
          s.rbox((0.57, 0.48, 0.09), (0, 0.03, 0.045), r=0.004, seg=1))
    det += [shapebake.plate((0.5, 0.004), (0, -0.225, 0.03 + k * 0.012), axis="-Y", r=0.0015, proud=0.0007) for k in range(5)]
    shapebake.detail("dishwasher", det, waves=0.0003, wavy=("Body",))
    return export("dishwasher", p, soft=("AccentDishDrawer0",))


# --------------------------------------------------------------------------- microwave

def model_microwave():
    """Countertop microwave 0.5 x 0.36 x 0.3, standing on its own bottom (the footprint as before). What it is: a
    white enamelled steel wrap with rounded top corners on a base pan (its seam all round 3.5 cm up), the back panel's
    seam, punched vent slots on the right side and over the back; the door â€” a dark plastic frame with the window's
    smoked glass sunk 4 mm into it (the perforated screen behind the glass baked as dots), a chromed pull bar at its
    free edge; a dark reveal between door and panel; the silver control panel with its display (Eye, the old one
    unchanged), eight membrane buttons and the timer dial with its skirt; four rubber feet. What reads at 3â€“6 m: the
    white box with the big dark door and the bright bar on it, the lighter strip of the panel with the dial.
    It opens as a real one (Items.Storage): the door swings on its left edge seen from the front (Blender -X: the
    panel and the pull are on the right, Blender +X), so it is BodyDoorR0 — Storage's "right" is its transform.right
    side, Unity +X = Blender -X, which a viewer facing the front sees on the left. The door part is its inner steel
    plate, the face that closes the chamber, whose front edge is the hinge; the dark frame, the glass and the pull ride
    on it (AccentFrameDoor0, AccentGlassDoor0, AccentHandleDoor0). Behind it the cooking chamber, a hollow in the case
    (the loot stands on its floor, level with the plate's bottom)."""
    p, det = Parts(), []
    F = -0.146                                     # the case's front
    case = s.rbox((0.5, 0.326, 0.28), (0, F + 0.163, 0.02 + 0.14), r=0.02, seg=3)
    s.groove(case, "Z", 0.055, 0.004, 0.002)       # the base pan's seam
    s.groove(case, "Y", 0.15, 0.004, 0.002)        # the back panel's seam
    # the door (2 mm into the case): its frame, the window sunk 4 mm, the glass in it, the pull bar
    dx0, dx1, dz0, dz1 = -0.242, 0.092, 0.03, 0.29
    dcx, dcz = (dx0 + dx1) / 2, (dz0 + dz1) / 2
    # the cooking chamber behind the door: inside the frame's border, 3.6 cm short of the back
    cz0 = 0.045
    case = s.boolean(case, s.rbox((dx1 - dx0 - 0.03, 0.31, 0.23), (dcx - 0.004, F - 0.02 + 0.155, cz0 + 0.115),
                                  r=0.006, seg=1), "DIFFERENCE")
    s.bevel_edges(case, 0.0015, 1, angle=50)
    p.add("Body", case)
    p.add("AccentKick", *[s.rcyl(0.016, 0.024, (sx * 0.2, y, 0.012), seg=12, r=0.003, bevel_seg=1)
                          for sx in (-1, 1) for y in (-0.1, 0.13)])
    door = s.rbox((dx1 - dx0, 0.024, dz1 - dz0), (dcx, F - 0.01, dcz), r=0.008, seg=2)
    wx, wz, ww, wh = dcx - 0.012, dcz + 0.004, 0.24, 0.17
    door = s.boolean(door, s.rbox((ww, 0.028, wh), (wx, F - 0.024, wz), r=0.01, seg=2, vertical_only=True), "DIFFERENCE")
    s.bevel_edges(door, 0.0015, 1, angle=50)
    p.add("AccentFrameDoor0", door)
    # the door's inner steel plate: the door's full width (its front edge is the hinge), 4 mm out of the frame's back
    # into the chamber's mouth; its bottom just over the chamber's floor (the loot stands 1 cm over it)
    p.add("BodyDoorR0", s.rbox((dx1 - dx0 - 0.002, 0.006, dz1 - cz0 - 0.012), (dcx, F + 0.003, (cz0 + 0.002 + dz1 - 0.01) / 2),
                               r=0.002, seg=1))
    p.add("AccentGlassDoor0", s.rbox((ww + 0.004, 0.004, wh + 0.004), (wx, F - 0.009, wz), r=0.002, seg=1))   # 1 mm proud of the recess's floor
    det += shapebake.rivets([(wx - ww / 2 + 0.012 + i * 0.018, F - 0.011, wz - wh / 2 + 0.012 + j * 0.018)
                             for i in range(13) for j in range(9)], "-Y", r=0.0035, h=0.0006, seg=8)
    p.add("AccentHandleDoor0", *bar_handle(0.07, F - 0.022, 0.07, 0.25, width=0.02, thick=0.012, stand=0.01))
    # the reveal between door and panel, the panel (1.5 mm into the case) with display, buttons, dial
    p.add("AccentDark", s.rbox((0.008, 0.004, 0.262), (0.096, F - 0.001, 0.16), r=0.001, seg=1))
    p.add("AccentPanel", s.rbox((0.148, 0.012, 0.26), (0.172, F - 0.0045, 0.16), r=0.006, seg=2))
    pf = F - 0.0105                                # the panel's face
    p.add("Eye", s.rbox((0.09, 0.008, 0.034), (0.172, -0.159, 0.25), r=0.003, seg=1))     # (unchanged)
    p.add("AccentButton", *[s.rbox((0.05, 0.006, 0.019), (x, pf - 0.0015, z), r=0.003, seg=1)
                            for x in (0.142, 0.202) for z in (0.205, 0.179, 0.153, 0.127)])
    p.add("AccentKnob", s.rcyl(0.032, 0.005, (0.172, pf - 0.0015, 0.07), axis="Y", seg=28, r=0.0015, bevel_seg=1),
          s.lathe([(0.025, 0.0), (0.025, 0.014), (0.022, 0.019), (0.0, 0.02)], seg=28, axis="-Y", loc=(0.172, pf - 0.003, 0.07)),
          s.rbox((0.006, 0.006, 0.02), (0.172, pf - 0.024, 0.082), r=0.002, seg=1))       # its pointer
    det += [shapebake.plate((0.0035, 0.007), (0.172 + 0.042 * math.cos(a), pf, 0.07 + 0.042 * math.sin(a)), axis="-Y",
                            r=0.0012, proud=0.0007) for a in [(-30 + 30 * k) * DEG for k in range(9)]]
    # vent slots: punched in the right side and over the back of the top
    p.add("AccentDark", *bars(*[((0.004, 0.075, 0.008), (0.2505, y, z)) for y in (-0.02, 0.085) for z in (0.13, 0.15, 0.17, 0.19, 0.21, 0.23)]))
    p.add("AccentDark", *bars(*[((0.075, 0.008, 0.004), (x, 0.08 + k * 0.016, 0.3005)) for x in (-0.12, 0.0) for k in range(3)]))
    p.add("AccentKick", s.rcyl(0.011, 0.01, (0.18, F + 0.326 + 0.002, 0.05), axis="Y", seg=10, r=0.002, bevel_seg=1))   # the cord's grommet
    det += shapebake.rivets([(sx * 0.23, F + 0.326, z) for sx in (-1, 1) for z in (0.05, 0.27)], "Y", r=0.004, h=0.001)
    # the back: a moulded cover 4 mm proud (its edge the seam), louvre slots punched through it, its screws
    yb = F + 0.326
    p.add("Body", s.rbox((0.4, 0.006, 0.2), (-0.02, yb + 0.001, 0.165), r=0.0028, seg=2))
    p.add("AccentDark", *bars(*[((0.075, 0.004, 0.008), (x, yb + 0.0045, 0.12 + k * 0.017)) for x in (-0.16, -0.07, 0.02)
                                for k in range(6)]))
    det += shapebake.rivets([(x, yb + 0.004, z) for x in (-0.205, 0.165) for z in (0.08, 0.25)], "Y", r=0.004, h=0.001)
    det.append(shapebake.plate((0.07, 0.035), (0.12, yb + 0.004, 0.2), axis="Y", r=0.003, proud=0.0008))   # the rating plate
    shapebake.detail("microwave", det, waves=0.0002, wavy=("Body",))
    return export("microwave", p, soft=("AccentKnob",))


# --------------------------------------------------------------------------- coffee machine

def model_coffee_machine():
    """Bean-to-cup coffee machine on a counter (0.93 m), 0.33 x 0.42 x 0.5, standing on its own bottom (the footprint
    as before). What it is: a graphite plastic body in one moulding â€” tall at the back, a hood over the open brewing
    bay at the front (side profile a C, every edge soft), a parting line down the sides and over the top; the hood's
    brushed steel front with the display in a dark bezel (Eye, the old one unchanged) and four buttons; in the bay a
    dark lining, the spout unit with its two steel spouts under the hood, the steel hot-water wand beside it; the
    drip tray at the bottom â€” dark, a steel front, an empty slatted steel grate; on top the smoked lid
    of the bean hopper and the water tank's lid at the back, a smoked water-level window down the right side.
    What reads at 3â€“6 m: the dark machine with the bright steel band of its hood and tray, the lit display, the dark
    mouth of the bay."""
    p, det = Parts(), []
    X = 0.165
    yb, yt, yh = 0.195, -0.075, -0.198          # the back, the bay's back wall, the hood's front
    zh = 0.355                                    # the hood's underside
    body = prism([(yb, 0.0), (yt, 0.0), (yt, zh), (yh, zh), (yh, 0.5), (yb, 0.5)], "X", -X, X, bevel=0.016, seg=3)
    s.groove(body, "Y", 0.06, 0.004, 0.002)       # the parting line of the side covers
    p.add("Body", body)
    # the hood's steel front, the display in its bezel, the buttons
    p.add("AccentFront", s.rbox((0.31, 0.006, 0.124), (0, yh - 0.002, 0.428), r=0.0025, seg=2))
    hf = yh - 0.005                               # the steel front's face
    p.add("AccentDark", s.rbox((0.134, 0.004, 0.058), (0.07, hf - 0.0015, 0.45), r=0.002, seg=1))
    p.add("Eye", s.rbox((0.12, 0.01, 0.045), (0.07, -0.204, 0.45), r=0.002, seg=1))       # (the old display, unchanged)
    p.add("AccentButton", *[s.rcyl(0.012, 0.006, (x, hf - 0.002, z), axis="Y", seg=16, r=0.002, bevel_seg=1)
                            for x in (-0.125, -0.08) for z in (0.465, 0.42)])
    det += shapebake.rivets([(x, hf - 0.005, z) for x in (-0.125, -0.08) for z in (0.465, 0.42)], "-Y", r=0.006, h=0.0008, seg=12)
    det.append(shapebake.plate((0.06, 0.01), (-0.1, hf, 0.385), axis="-Y", r=0.003, proud=0.0007))   # the maker's badge
    # the bay: dark lining on its back wall, the spout unit and spouts, the hot-water wand
    p.add("AccentDark", s.rbox((0.29, 0.006, 0.27), (0, yt - 0.0025, 0.2), r=0.002, seg=1))
    p.add("AccentDark", s.rbox((0.11, 0.07, 0.065), (0, -0.135, zh - 0.025), r=0.01, seg=2))
    p.add("AccentSpout", *[s.rcyl(0.0065, 0.03, (sx * 0.016, -0.145, zh - 0.065), seg=12, r=0.0015, bevel_seg=1) for sx in (-1, 1)])
    p.add("AccentSpout", s.tube([(0.115, -0.12, zh + 0.01), (0.115, -0.125, 0.3), (0.118, -0.14, 0.24)], 0.005, segments_per=6),
          s.rcyl(0.012, 0.022, (0.115, -0.12, zh - 0.006), seg=12, r=0.003, bevel_seg=1))   # its collar under the hood
    # the drip tray: dark, steel front, slatted steel grate (empty: a cup baked onto it looked like a thing to take)
    p.add("AccentDark", s.rbox((0.29, 0.163, 0.06), (0, -0.1465, 0.032), r=0.006, seg=2))
    p.add("AccentFront", s.rbox((0.3, 0.008, 0.066), (0, -0.231, 0.035), r=0.004, seg=2))
    grate = bars(*[((0.255, 0.008, 0.004), (0, -0.215 + k * 0.016, 0.063)) for k in range(9)])
    grate += [s.rbox((0.01, 0.145, 0.006), (sx * 0.132, -0.151, 0.0625), r=0.002, seg=1) for sx in (-1, 1)]
    p.add("AccentGrate", *grate)
    # on top: the bean hopper's lid and the water tank's lid (smoked), the water-level window down the right side
    p.add("AccentLid", s.lathe([(0.062, 0.495), (0.062, 0.505), (0.055, 0.512), (0.03, 0.517), (0.0, 0.518)], seg=32, loc=(-0.06, -0.06, 0)),
          s.rbox((0.13, 0.1, 0.012), (0.07, 0.125, 0.501), r=0.004, seg=2),
          s.rbox((0.006, 0.05, 0.26), (X + 0.0005, 0.13, 0.23), r=0.002, seg=1))
    # louvres low on the sides, screws on the back
    for sx in (-1, 1):
        det += [shapebake.plate((0.1, 0.004), (sx * X, 0.13, 0.05 + k * 0.012), axis="X" if sx > 0 else "-X", r=0.0015, proud=0.0007)
                for k in range(6)]
    # the back: a moulded service cover 3 mm proud (its edge the seam), a vent grille in it — steel-dark slats over a
    # dark opening — the mains socket under it, the cover's screws
    p.add("Body", s.rbox((0.25, 0.006, 0.34), (0, yb + 0.001, 0.26), r=0.0028, seg=2))
    p.add("AccentDark", s.rbox((0.17, 0.004, 0.1), (0, yb + 0.004, 0.33), r=0.0015, seg=1),
          s.rbox((0.034, 0.006, 0.024), (0.08, yb + 0.0045, 0.13), r=0.002, seg=1))
    p.add("Body", *[s.rbox((0.16, 0.005, 0.007), (0, yb + 0.0065, 0.29 + k * 0.016), r=0.002, seg=1) for k in range(6)])
    det += shapebake.rivets([(sx * 0.11, yb + 0.004, z) for sx in (-1, 1) for z in (0.11, 0.41)], "Y", r=0.004, h=0.001)
    shapebake.detail("coffee_machine", det, waves=0.0, wavy=("Body",))
    return export("coffee_machine", p, soft=("AccentLid",))


MODELS = {
    "washing_machine": model_washing_machine,
    "dishwasher": model_dishwasher,
    "microwave": model_microwave,
    "coffee_machine": model_coffee_machine,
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
