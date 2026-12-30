"""Things of any public building modelled as what they are made of (skill designed-model): the exit sign over a doorway,
the light switch beside it, the lobby's directory board and its sculpture, the storeroom's pallet rack.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/fittings.py -- Assets/_Game/Art/Models [--only a,b]
      (Props/<name>.fbx, the exit sign and the switch in Level/; SHAPEBAKE=directory_board,sculpture,storage_rack bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up. Furniture has its origin on the floor in the
middle of the footprint; the exit sign's is the middle of the wall it goes through, the switch's the middle of its plate on
the wall's face. Object names are material roles; a part of another real material has a name of its own (PartSurfaces).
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
from hospital_ward import export  # noqa: E402
from rooms2_work import prism, rod  # noqa: E402

DEG = math.pi / 180


def export_level(name, parts):
    """A piece of the building: no floor to stand on, nothing pulled about."""
    import bpy
    for part, bms in parts.items():
        s.part(part, bms)
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, snap=None, name=name)
    s.export_fbx(os.path.join(g.out_dir, "Level", name + ".fbx"), objs)
    s.clear_scene()


# --------------------------------------------------------------------------- the exit sign

WALL = 0.15          # half the wall it goes through (LevelMetrics.WallThickness)


def capsule(a, b, r0, r1, y0, y1, seg=6):
    """A flat stroke with round ends between two points of the sign's face (x, z), standing from y0 out to y1."""
    a, b = Vector(a), Vector(b)
    d = b - a
    ang = math.atan2(d.y, d.x)
    pts = [(b.x + r1 * math.cos(ang - math.pi / 2 + math.pi * k / seg), b.y + r1 * math.sin(ang - math.pi / 2 + math.pi * k / seg)) for k in range(seg + 1)]
    pts += [(a.x + r0 * math.cos(ang + math.pi / 2 + math.pi * k / seg), a.y + r0 * math.sin(ang + math.pi / 2 + math.pi * k / seg)) for k in range(seg + 1)]
    return prism(pts, "Y", min(y0, y1), max(y0, y1))


def model_exit_sign():
    """An emergency luminaire on either face of the wall over a doorway, 0.38 x 0.16, 8 cm deep: a die-cast grey housing with
    rounded corners on a thinner back box, a rebated frame, the lit green panel sunk 4 mm in it, on it the white running
    figure at a doorway and the arrow down through the door; a clear lens in its underside (its lamp lights the floor of the
    way out), two screws, a test button. The panel glows evenly (Eye), the pictures on it brighter (Accent)."""
    P = {"Body": [], "BodyBack": [], "AccentLens": [], "Eye": [], "Accent": []}
    W, H = 0.38, 0.16
    for turn in (0.0, math.pi):
        own = {k: [] for k in P}
        own["BodyBack"].append(s.rbox((W - 0.03, 0.04, H - 0.03), (0, -(WALL + 0.012), 0), r=0.004, seg=1))
        face = -0.228
        shell = s.rbox((W, 0.05, H), (0, face + 0.025, 0), r=0.012, seg=3)
        # the opening: the front face set in, its rim 14 mm wide, 5 mm deep
        s.inset_faces(shell, s.facing((0, -1, 0), 0.01), thickness=0.004, depth=0.0)
        s.inset_faces(shell, s.facing((0, -1, 0), 0.01), thickness=0.0015, depth=-0.005)
        own["Body"].append(shell)
        panel = face + 0.003
        own["Eye"].append(s.rbox((W - 0.036, 0.004, H - 0.036), (0, panel + 0.002, 0), r=0.001, seg=1))

        def ink(bm_args, lift=0.0):
            own["Accent"].append(capsule(*bm_args, panel + 0.001, panel - 0.0008 - lift))
        # the figure runs to the right: head, body leaning in, arms and legs at full stride
        x = -0.062
        head = s.rcyl(0.0092, 0.0022, (x + 0.021, panel - 0.0003, 0.0445), axis="Y", seg=16, r=0.0003, bevel_seg=1)
        own["Accent"].append(head)
        for k, (a, b, r0, r1) in enumerate((
                ((x + 0.012, 0.026), (x - 0.006, -0.004), 0.0085, 0.0075),      # the trunk
                ((x + 0.013, 0.027), (x + 0.034, 0.016), 0.0045, 0.0042), ((x + 0.034, 0.016), (x + 0.045, 0.029), 0.0042, 0.0036),   # the arm ahead
                ((x + 0.009, 0.028), (x - 0.019, 0.025), 0.0045, 0.0042), ((x - 0.019, 0.025), (x - 0.029, 0.007), 0.0042, 0.0036),   # and behind
                ((x - 0.004, -0.005), (x + 0.018, -0.018), 0.0065, 0.0055), ((x + 0.018, -0.018), (x + 0.013, -0.046), 0.0055, 0.0045),  # the knee ahead
                ((x - 0.007, -0.005), (x - 0.016, -0.028), 0.0065, 0.0055), ((x - 0.016, -0.028), (x - 0.042, -0.036), 0.0055, 0.0045))):  # the leg behind
            ink((a, b, r0, r1), 0.00006 * (k + 1))
        # the doorway it runs to: a frame of three bars
        for k, (a, b) in enumerate((((0.012, -0.05), (0.012, 0.05)), ((0.012, 0.05), (0.062, 0.05)), ((0.062, 0.05), (0.062, -0.05)))):
            ink((a, b, 0.0028, 0.0028), 0.0001 * k)
        # the arrow: down, through this door
        ax = 0.12
        ink(((ax, 0.046), (ax, -0.026), 0.0075, 0.0075))
        ink(((ax, -0.042), (ax - 0.03, -0.012), 0.0075, 0.0075), 0.0001)
        ink(((ax, -0.042), (ax + 0.03, -0.012), 0.0075, 0.0075), 0.0002)
        own["AccentLens"].append(s.rbox((0.2, 0.022, 0.006), (0, -0.2, -H / 2 - 0.001), r=0.002, seg=1))
        for sx in (-1, 1):
            own["BodyBack"].append(s.rcyl(0.004, 0.004, (sx * (W / 2 + 0.0005), -0.2, 0.0), axis="X", seg=10, r=0.0008, bevel_seg=1))
        own["BodyBack"].append(s.rcyl(0.0045, 0.004, (0.14, -0.2, -H / 2 - 0.0005), axis="Z", seg=10, r=0.001, bevel_seg=1))
        for k, bms in own.items():
            for b in bms:
                b.transform(Matrix.Rotation(turn, 4, "Z"))
            P[k] += bms
    export_level("exit_sign", P)


# --------------------------------------------------------------------------- the light switch

def model_light_switch():
    """A flush rocker switch, plate 85 x 125 x 12 mm (DecorGeometry.SwitchHalf…): a moulded plate with soft corners and a
    dished rebate round the works, a frame in it, the rocker a paddle bent in the middle (Key: it tilts about its middle at the
    plate's face, FittingsBuilder), its lens, a screw above and below."""
    W, H, T = 0.085, 0.125, 0.012
    plate = s.rbox((W, T, H), (0, -T / 2, 0), r=0.004, seg=3)
    s.inset_faces(plate, s.facing((0, -1, 0), 0.002), thickness=0.0135, depth=0.0)
    s.inset_faces(plate, s.facing((0, -1, 0), 0.002), thickness=0.001, depth=-0.0025)      # (the works sit in a shallow well)
    parts = {"BodyPlate": [plate]}
    parts["BodyFrame"] = [s.rbox((0.043, 0.0055, 0.0032), (0, -T + 0.0005, sz * 0.0354), r=0.0009, seg=1) for sz in (-1, 1)]
    parts["BodyFrame"] += [s.rbox((0.0032, 0.0055, 0.0742), (sx * 0.0202, -T + 0.0006, 0), r=0.0009, seg=1) for sx in (-1, 1)]
    # the paddle, seen from its side (y, z): its face falls in to the middle and stands out at either end
    side = [(-T + 0.004, -0.032), (-T - 0.010, -0.032), (-T - 0.0104, -0.0305), (-T - 0.0068, -0.001), (-T - 0.0068, 0.001),
            (-T - 0.0104, 0.0305), (-T - 0.010, 0.032), (-T + 0.004, 0.032)]
    parts["BodyKey"] = [prism(side, "X", -0.018, 0.018, bevel=0.0009, seg=2)]
    parts["EyeLed"] = [s.rbox((0.009, 0.002, 0.004), (0, -T - 0.0091, -0.0225), r=0.0006, seg=1, rot=(-6.9 * DEG, 0, 0))]
    parts["AccentScrew"] = [s.rcyl(0.0032, 0.002, (0, -T - 0.0001, sz * 0.0525), axis="Y", seg=14, r=0.0006, bevel_seg=1) for sz in (-1, 1)]
    export_level("light_switch", parts)


# --------------------------------------------------------------------------- the directory board

def model_directory_board():
    """A floor-standing directory 0.8 x 0.3 x 1.9 (the footprint as before): two round steel posts from a weighted plate foot
    to a cap rail, between them a panel in an aluminium frame with its corners mitred, the printed list behind (Print: one flat
    face 0.6 x 1.2 m, PropPictures lays the house's list on it), clamps that hold the panel to the posts, a second sheet on
    its back. What reads: the light frame round the printed sheet, the two posts, the air under it, the heavy dark foot."""
    P = {"Body": [], "AccentFoot": [], "TrimPost": [], "TrimFrame": [], "Print": [], "AccentClamp": []}
    details = []
    foot = s.rbox((0.8, 0.3, 0.018), (0, 0, 0.009), r=0.006, seg=2)
    P["AccentFoot"] += [foot, s.rbox((0.72, 0.09, 0.03), (0, 0, 0.03), r=0.006, seg=2)]
    PX, BOT, TOP = 0.365, 0.46, 1.78
    for sx in (-1, 1):
        x = sx * PX
        P["TrimPost"] += [s.rcyl(0.019, 1.84, (x, 0, 0.03 + 0.92), seg=20, r=0.003, bevel_seg=1)]
        P["AccentFoot"] += [s.rcyl(0.034, 0.02, (x, 0, 0.052), seg=20, r=0.005, bevel_seg=2)]                     # the flange on the foot
        P["AccentClamp"] += [s.rcyl(0.021, 0.012, (x, 0, 1.876), seg=20, r=0.004, bevel_seg=2)]                    # a cap
        for z in (BOT + 0.14, TOP - 0.14):                                                                    # split clamps, a bolt in each
            P["AccentClamp"] += [s.rcyl(0.027, 0.03, (x, 0, z), seg=20, r=0.003, bevel_seg=1),
                                 s.rbox((0.04, 0.022, 0.026), (sx * (PX - 0.03), 0, z), r=0.003, seg=1),
                                 s.rcyl(0.0055, 0.006, (x, -0.028, z), axis="Y", seg=6, r=0.001, bevel_seg=1)]
    w, h, zc = 0.65, TOP - BOT, (TOP + BOT) / 2
    P["Body"].append(s.rbox((w - 0.02, 0.022, h - 0.02), (0, 0, zc), r=0.002, seg=1))
    bar, d = 0.025, 0.032
    for sz in (-1, 1):                                                                                         # the frame, mitred
        z0, z1 = zc + sz * h / 2, zc + sz * (h / 2 - bar)
        P["TrimFrame"].append(prism([(-w / 2, z0), (w / 2, z0), (w / 2 - bar, z1), (-w / 2 + bar, z1)], "Y", -d / 2, d / 2, bevel=0.0025, seg=2))
    for sx in (-1, 1):
        x0, x1 = sx * w / 2, sx * (w / 2 - bar)
        P["TrimFrame"].append(prism([(x0, zc - h / 2), (x0, zc + h / 2), (x1, zc + h / 2 - bar), (x1, zc - h / 2 + bar)], "Y", -d / 2, d / 2, bevel=0.0025, seg=2))
    P["Print"].append(s.rbox((w - 2 * bar - 0.004, 0.003, h - 2 * bar - 0.004), (0, -0.0118, zc), r=0.0))
    details += shapebake.rivets([(sx * (w / 2 - bar / 2), -d / 2, zc + sz * (h / 2 - bar * 1.9)) for sx in (-1, 1) for sz in (-1, 1)], r=0.0035, h=0.001)
    details += [shapebake.plate((w - 0.1, h - 0.1), (0, 0.011, zc), axis="Y", r=0.01, proud=0.0008)]
    shapebake.detail("directory_board", details, waves=0.0003, wavy=("AccentFoot",))
    return export("directory_board", P)


# --------------------------------------------------------------------------- the sculpture

def model_sculpture():
    """A twisted loop on a stone plinth, 0.6 x 0.6 x 1.7 (the footprint as before): one band of cast bronze, wide below and
    narrow above, closed on itself with a full turn in it, so that its one side — polished to gold (AccentInside) — comes to
    the eye and goes again while the other is brown with age (Accent); it stands on a short steel pin over a block of
    honed limestone with eased edges, a shadow gap and a wider foot under the block, an engraved plate on its front.
    What reads: the open loop, the bright side against the dark one, the line of light along the band's edge."""
    P = {"Body": [s.rbox((0.42, 0.42, 0.86), (0, 0, 0.51), r=0.007, seg=2)],
         "BodyBase": [s.rbox((0.6, 0.6, 0.05), (0, 0, 0.025), r=0.006, seg=2)],
         "AccentGap": [s.rbox((0.36, 0.36, 0.05), (0, 0, 0.065), r=0.0)],
         "TrimPin": [s.rcyl(0.016, 0.175, (-0.03, 0, 1.0275), seg=16, r=0.002, bevel_seg=1), s.rcyl(0.05, 0.008, (-0.03, 0, 0.943), seg=24, r=0.002, bevel_seg=1)],
         "TrimPlate": [s.rbox((0.17, 0.006, 0.075), (0, -0.2115, 0.72), r=0.0015, seg=1)]}
    details = [shapebake.plate((w, 0.007), (x, -0.2145, 0.72 + z), axis="-Y", r=0.002, proud=0.0007) for w, x, z in ((0.11, -0.015, 0.02), (0.13, -0.005, 0.0), (0.07, -0.035, -0.02))]
    details += shapebake.rivets([(sx * 0.077, -0.2145, 0.72 + sz * 0.03) for sx in (-1, 1) for sz in (-1, 1)], r=0.003, h=0.0008)
    N, HALF = 112, 5                                       # sections round the loop, points across half of one side

    def middle(a):                                         # the loop's middle line, a from its lowest point: an egg, leaning
        z = -math.cos(a)
        return Vector((0.185 * math.sin(a) * (1 - 0.16 * z) + 0.03 * z, 0.0, 1.385 + 0.27 * z))
    rings = []
    for i in range(N):
        a = 2 * math.pi * i / N
        c = middle(a)
        along = (middle(a + 0.01) - middle(a - 0.01)).normalized()
        out = along.cross(Vector((0, 1, 0))).normalized()
        turn = a + 0.5 * math.sin(a)                        # one full turn, quicker below
        flat = Vector((0, 1, 0)) * math.cos(turn) + out * math.sin(turn)      # across the band
        up = along.cross(flat).normalized()                  # out of its first side
        wide = 0.092 + 0.022 * math.cos(a)                    # half its width: more below
        thick = 0.013 + 0.004 * math.cos(a)
        ring = []
        for side in (1, -1):
            for k in range(-HALF, HALF + 1):
                u = side * k / HALF
                h = thick * (1 - 0.55 * abs(u) ** 3) if abs(u) < 1 else thick * 0.36
                ring.append(c + flat * (wide * u * (1.0 if abs(u) < 1 else 1.0)) + up * (side * h))
        rings.append(ring)
    bright, dark = bmesh.new(), bmesh.new()
    m = 2 * HALF + 1
    for bm, spans in ((bright, [(k, k + 1) for k in range(m - 1)]), (dark, [(k, (k + 1) % (2 * m)) for k in range(m - 1, 2 * m)])):
        used = sorted({k for ab in spans for k in ab})
        vs = [{k: bm.verts.new(ring[k]) for k in used} for ring in rings]
        for i in range(N):
            A, B = vs[i], vs[(i + 1) % N]
            for x, y in spans:
                bm.faces.new((A[x], A[y], B[y], B[x]))
    P["Accent"], P["AccentInside"] = [dark], [bright]
    shapebake.detail("sculpture", details, waves=0.0, wavy=())
    return export("sculpture", P, soft=("AccentInside",))


# --------------------------------------------------------------------------- the pallet rack

DECKS = (0.47, 1.07, 1.67)   # deck tops: Furnisher.ShelfLevels


def model_storage_rack():
    """An empty pallet rack 2.0 x 0.6 x 2.0, its three decks at the furnisher's shelf levels with 0.55 m clear over each:
    rolled omega uprights (a groove down the face, two rows of slots punched at 50 mm), C-channel braces bolted between them,
    foot plates with anchor bolts, orange box beams with a step for the decks, hung on the uprights by hooked end plates with a
    locking pin, galvanised deck planks with turned-down edges, a yellow guard round each front foot."""
    W, D, H = 2.0, 0.6, 2.0
    P = {"Body": [], "BodySlots": [], "Accent": [], "Trim": [], "AccentGuard": [], "TrimBolt": []}
    details = []
    PW, PD = 0.08, 0.065
    y_front = D / 2 - 0.012
    for sx in (-1, 1):
        x = sx * (W / 2 - PW / 2)
        for sy in (-1, 1):                                                 # sy -1: the front pair; the face looks away from the rack
            f = sy * y_front
            into = -sy
            pts = [(x - PW / 2, f), (x - 0.013, f), (x - 0.009, f + into * 0.009), (x + 0.009, f + into * 0.009), (x + 0.013, f), (x + PW / 2, f),
                   (x + PW / 2, f + into * PD), (x - PW / 2, f + into * PD)]
            P["Body"].append(prism(pts, "Z", 0.006, H, bevel=0.0022, seg=1))
            for k in range(37 if sy < 0 else 0):                              # (the back pair's face is against the wall)
                z = 0.13 + k * 0.05
                for dx in (-0.026, 0.026):
                    if any(top - 0.13 < z < top + 0.02 for top in DECKS) and dx * sx < 0:
                        continue                                              # under a beam's end plate
                    slot = [(x + dx - 0.005, z - 0.009), (x + dx + 0.005, z - 0.009), (x + dx + 0.007, z + 0.006), (x + dx, z + 0.011), (x + dx - 0.007, z + 0.006)]
                    P["BodySlots"].append(prism(slot, "Y", min(f, f + sy * 0.0006), max(f, f + sy * 0.0006)))
            P["Body"].append(s.rbox((0.098, 0.1, 0.008), (sx * (W / 2 - 0.05), sy * (D / 2 - 0.051), 0.004), r=0.0015, seg=1))
            P["TrimBolt"].append(s.rcyl(0.009, 0.012, (sx * (W / 2 - 0.05), sy * (D / 2 - 0.09), 0.013), seg=6, r=0.0015, bevel_seg=1))
        # the braces: channels between the pair, their open side in, a bolt at each end
        inner = 2 * (y_front - PD)
        zs = [0.16, 0.6, 1.04, 1.48, 1.9]

        def channel(a, b):
            length = (Vector(b) - Vector(a)).length
            c = prism([(-0.012, -0.019), (0.012, -0.019), (0.012, -0.0165), (-0.0095, -0.0165), (-0.0095, 0.0165), (0.012, 0.0165), (0.012, 0.019), (-0.012, 0.019)], "Y", -length / 2, length / 2)
            ang = math.atan2(b[2] - a[2], b[1] - a[1])
            return s.place(c, ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2), (ang, 0, 0))
        reach = inner / 2 + 0.022
        for z in (zs[0], zs[-1]):
            P["Body"].append(channel((x, -reach, z), (x, reach, z)))
        for k in range(len(zs) - 1):
            sgn = 1 if k % 2 == 0 else -1
            P["Body"].append(channel((x + sx * 0.0005 * (k + 1), -sgn * reach, zs[k] + 0.035), (x + sx * 0.0005 * (k + 1), sgn * reach, zs[k + 1] - 0.035)))
        # the yellow guard round the front foot: a folded plate with a rounded nose
        gx0, gx1 = x - PW / 2, x + PW / 2
        yb, yo = -y_front + 0.03, -D / 2 + 0.0005
        guard = [(gx0, yb), (gx0, yo + 0.012), (gx0 + 0.012, yo), (gx1 - 0.012, yo), (gx1, yo + 0.012), (gx1, yb),
                 (gx1 - 0.004, yb), (gx1 - 0.004, yo + 0.0125), (gx1 - 0.013, yo + 0.004), (gx0 + 0.013, yo + 0.004), (gx0 + 0.004, yo + 0.0125), (gx0 + 0.004, yb)]
        P["AccentGuard"].append(prism([(px - sx * 0.0015, py) for px, py in guard], "Z", 0.009, 0.36))
    span = W - 2 * PW
    for top in DECKS:
        for sy in (-1, 1):
            f = sy * (y_front - 0.004)
            into = -sy
            # a box beam with a step along its inner top edge the planks lie in
            pts = [(f, top - 0.1), (f, top + 0.004), (f + into * 0.022, top + 0.004), (f + into * 0.022, top - 0.022), (f + into * 0.045, top - 0.022), (f + into * 0.045, top - 0.1)]
            P["Accent"].append(prism(pts, "X", -span / 2 + 0.001, span / 2 - 0.001, bevel=0.003, seg=1))
            for sx in (-1, 1):                                               # the end plate over the upright's inner row, its lip, the locking pin
                px = sx * (span / 2 + 0.019)
                P["Accent"].append(s.rbox((0.042, 0.004, 0.15), (px, sy * (y_front + 0.0021), top - 0.055), r=0.001, seg=1))
                P["Accent"].append(s.rbox((0.004, 0.05, 0.15), (sx * (span / 2 - 0.0025), sy * (y_front - 0.021), top - 0.055), r=0.001, seg=1))
                P["TrimBolt"].append(s.rcyl(0.006, 0.005, (px + sx * 0.006, sy * (y_front + 0.005), top + 0.004), axis="Y", seg=10, r=0.001, bevel_seg=1))
                P["TrimBolt"].append(rod((px - sx * 0.012, sy * (y_front + 0.0065), top - 0.112), (px + sx * 0.012, sy * (y_front + 0.0065), top - 0.112), 0.0025, seg=6))
        # five planks across, front to back, with turned-down edges and a hair of dark between them
        n = 6
        pitch = span / n
        for k in range(n):
            cx = -span / 2 + pitch * (k + 0.5)
            P["Trim"].append(s.rbox((pitch - 0.007, 2 * (y_front - 0.028), 0.021), (cx, 0, top - 0.0105), r=0.003, seg=1))
            for dx in (-0.08, 0.0, 0.08):                                    # pressed ribs along the plank
                details.append(shapebake.plate((0.018, 2 * (y_front - 0.028) - 0.09), (cx + dx, 0, top), axis="Z", r=0.006, proud=0.0016))
    shapebake.detail("storage_rack", details, waves=0.0004, wavy=("Trim", "Body"))
    return export("storage_rack", P)


MODELS = {
    "exit_sign": model_exit_sign,
    "light_switch": model_light_switch,
    "directory_board": model_directory_board,
    "sculpture": model_sculpture,
    "storage_rack": model_storage_rack,
}


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = set(args[args.index("--only") + 1].split(",")) if "--only" in args else None
    s.clear_scene()
    for name, fn in MODELS.items():
        if only is None or name in only:
            fn()
    print("DONE")
