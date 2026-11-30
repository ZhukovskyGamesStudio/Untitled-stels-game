"""The music studio's pieces modelled as the things they are (skill designed-model): the electric guitar on its floor
stand (PropKind.GuitarStand), the 73-key synth on an X-stand (SynthStand) and the isolation booth (VocalBooth). They
used to be made by rooms2_fun.py; the contracts are kept: the footprints (Furnisher.Foot — the guitar x ±0.22, Unity
z -0.19..0.18; the synth x ±0.65, z ±0.25; the booth x ±0.6, Unity z -0.6..0.63 with its door at the front), the synth's
one small display (Eye: ScreenLooks shows its "synth" picture), the booth's Eye glass and ON AIR lens. No loot lies on
any of them (Furnisher places none) and nothing opens.

The booth is a room in a room you look into, not one you enter, as before: its door is shut in its frame (the seal
fills the gap), the walls are closed, the prefab's mesh colliders stop players, and the Furnisher counts its whole
footprint as solid (EnsureWalkable walks round it).

House language (library.py, game_room.py, lobby_hall.py): each part of another real material its own name, dark gaps
4-6 mm round panels and doors, no big face left bare (frames, rails, seams, vents), hardware big enough to read at
3-5 m, backs and sides that face the room built as well as the front, fine detail (strings, frets, screws, labels) only
in the baked maps; dark finishes no darker than ~sRGB 50, light ones no lighter than ~225.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/studio2.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=guitar_stand,synth_stand,vocal_booth bakes their maps —
      shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Unity mirrors X: the guitar's long bass horn and its tuners are built at Blender -X so it reads right-handed
in the game). Object names are material roles: Body, Accent…, Trim…, Eye (glows). Attached pieces sink 2-5 mm into
what carries them (no shared planes, nothing floats).
"""
import math
import os
import sys

import bmesh
from mathutils import Euler, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from rooms2_work import flat_ring, frame, prism, rod  # noqa: E402
from rooms_fun import cut_box  # noqa: E402

DEG = math.pi / 180


def export(filename, parts, soft=()):
    """The parts (name → shapes) as objects, meshfix (it stands on the floor), the bounding box (Blender and Unity
    terms) and triangles printed, then the FBX into <root>/Props/. soft: lacquered or moulded shells — plain smooth
    normals split only at 60° creases (Weighted Normal facets a curved outline)."""
    import bpy
    for name, bms in parts.items():
        if bms:
            if name in soft:
                s.part(name, bms, sharp_angle=60.0, weighted=False)
            else:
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
          f"  unity x {-hi.x:.3f}..{-lo.x:.3f} z {-hi.y:.3f}..{-lo.y:.3f}  tris {tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- helpers

def spline(ctrl, per=3):
    """A closed Catmull-Rom curve through the (u, v) control points, per samples a span."""
    n, out = len(ctrl), []
    for i in range(n):
        p0, p1, p2, p3 = ctrl[i - 1], ctrl[i], ctrl[(i + 1) % n], ctrl[(i + 2) % n]
        for k in range(per):
            t = k / per
            t2, t3 = t * t, t * t * t
            out.append(tuple(0.5 * (2 * p1[j] + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t2
                                    + (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t3) for j in range(2)))
    return out


def outline_slab(pts, axis, lo, hi, bevel, seg=2):
    """A slab of any (concave) outline: prism + rounded rim, its two caps cut into triangles here (a concave n-gon is
    not left to the importer)."""
    bm = prism(pts, axis, lo, hi, bevel=bevel, seg=seg)
    big = [f for f in bm.faces if len(f.verts) > 4]
    if big:
        bmesh.ops.triangulate(bm, faces=big, quad_method="BEAUTY", ngon_method="EAR_CLIP")
    return bm


def wedge_tile(w, h, depth, n, loc, facing):
    """Acoustic wedge foam: a tile w x h with n wedges running up it, `depth` deep, its back on the plane at loc,
    facing ('-Y', 'X', '-X') into the room."""
    pts = [(-w / 2, 0.0)]
    for k in range(n):
        x0 = -w / 2 + k * w / n
        pts += [(x0 + w / (2 * n), -depth), (x0 + w / n, -0.25 * depth)]
    pts[-1] = (w / 2, 0.0)
    bm = outline_slab(pts, "Z", -h / 2, h / 2, bevel=0.0)              # (u, depth) in X-Y, extruded up
    rot = {"-Y": (0, 0, 0), "Y": (0, 0, math.pi), "X": (0, 0, math.pi / 2), "-X": (0, 0, -math.pi / 2)}[facing]
    return s.place(bm, loc, rot)


# --------------------------------------------------------------------------- the guitar on its stand

GUITAR_LEAN = 15 * DEG
G_LOC = (0.0, -0.08, 0.085)        # where the guitar's bottom end (its local origin) sits

# the body's outline (x across, z along the guitar from its bottom end); the long bass horn at -x
GUITAR_BODY = [(0.0, 0.0), (0.1, 0.012), (0.148, 0.05), (0.162, 0.12), (0.152, 0.19), (0.13, 0.245), (0.133, 0.29),
               (0.146, 0.33), (0.144, 0.372), (0.128, 0.408), (0.108, 0.418), (0.09, 0.403), (0.074, 0.372),
               (0.056, 0.354), (0.0, 0.353), (-0.044, 0.356), (-0.06, 0.382), (-0.073, 0.428), (-0.088, 0.472),
               (-0.106, 0.496), (-0.127, 0.492), (-0.142, 0.46), (-0.15, 0.41), (-0.148, 0.355), (-0.137, 0.305),
               (-0.132, 0.265), (-0.148, 0.215), (-0.162, 0.14), (-0.156, 0.07), (-0.115, 0.02)]
GUARD = [(0.03, 0.352), (0.042, 0.342), (0.052, 0.3), (0.062, 0.262), (0.08, 0.235), (0.105, 0.2), (0.124, 0.15),
         (0.128, 0.1), (0.115, 0.068), (0.09, 0.062), (0.068, 0.08), (0.054, 0.12), (0.049, 0.165), (0.042, 0.196),
         (0.0, 0.199), (-0.045, 0.197), (-0.075, 0.206), (-0.098, 0.235), (-0.104, 0.28), (-0.092, 0.318),
         (-0.062, 0.343)]   # a Strat's scratchplate: round the pickups and down the treble side to the knobs, the bridge
                            # on the bare body below it
HEADSTOCK = [(0.021, 0.8), (0.023, 0.83), (0.027, 0.87), (0.025, 0.92), (0.016, 0.952), (0.024, 0.976), (0.019, 0.996),
             (0.0, 1.002), (-0.03, 0.992), (-0.055, 0.966), (-0.07, 0.925), (-0.075, 0.88), (-0.068, 0.85),
             (-0.048, 0.828), (-0.028, 0.81), (-0.021, 0.8)]
BODY_T = 0.0225          # half the body's thickness (local y: its face at -0.0225)
NECK_FLAT = -0.026       # the neck's flat front under the fretboard
BOARD_FACE = -0.0318     # the fretboard's playing face


def _lean(bm):
    """A shape built in the guitar's own frame (standing upright, face to -y) leant back onto the stand."""
    return s.place(bm, G_LOC, (-GUITAR_LEAN, 0, 0))


def _g(p):
    """A point of the guitar's frame in the world."""
    return Euler((-GUITAR_LEAN, 0, 0), "XYZ").to_matrix() @ Vector(p) + Vector(G_LOC)


def _neck_half(z):
    """Half the neck's width at z (56 mm at the heel, 42 at the nut)."""
    return 0.028 + (0.021 - 0.028) * (z - 0.34) / (0.8 - 0.34)


def _bass_edge(z):
    """x of the headstock's bass edge at z (its outline, interpolated)."""
    edge = sorted([(pz, px) for px, pz in HEADSTOCK if px < -0.03])
    for (z0, x0), (z1, x1) in zip(edge, edge[1:]):
        if z0 <= z <= z1:
            return x0 + (x1 - x0) * (z - z0) / (z1 - z0)
    return edge[0][1] if z < edge[0][0] else edge[-1][1]


def model_guitar_stand():
    """Electric guitar on a tubular floor stand 0.44 x 0.39 x 1.05 (a Stratocaster-type solid body on a Hercules /
    K&M-type tripod stand). The guitar: a 45 mm alder body in gloss blue, cut from a real double-cutaway outline with
    the long bass horn and its rim rounded 9 mm; a white three-ply pickguard 2.5 mm proud, Strat-sized (round the
    pickups and down the treble side to the knobs; the bridge on the bare body); three black single-coil
    pickups (the bridge one slanted); a chrome tremolo bridge with six saddles; three cream knobs, the switch tip and the
    chrome jack cup; a bolt-on maple neck with a D section, 56 mm at the heel to 42 at the nut, a rosewood fretboard
    and the bone nut; the flat paddle headstock with six chrome tuners in line, their keys standing out past the bass
    edge. On its back: the chrome neck plate and the white tremolo cover. Frets, dots, strings and screws are baked.
    The stand: a 22 mm black post leaning with the guitar from a cast hub up to a rubber-sleeved neck yoke; three
    legs with rubber feet; a bent cradle tube whose rubber-sleeved arms carry the guitar's bottom edge and turn up in
    front of it.

    What reads at 3-5 m: the guitar's silhouette (horns, waist, the long neck and the paddle headstock), the blue body
    with the white guard and its three dark pickups, the pale maple neck with its dark board, the dark stand's thin
    post, yoke and tripod under it."""
    P = {k: [] for k in ("Body", "AccentGuard", "AccentPickup", "AccentChrome", "TrimNeck", "TrimBoard",
                         "AccentStand", "AccentPad", "AccentHub")}
    G = []                                  # the guitar's pieces, built upright, leant at the end
    guitar = {k: [] for k in ("Body", "AccentGuard", "AccentPickup", "AccentChrome", "TrimNeck", "TrimBoard")}
    body = outline_slab(spline(GUITAR_BODY, 2), "Y", -BODY_T, BODY_T, bevel=0.009, seg=2)
    guitar["Body"].append(body)
    # ---- the front: pickguard, pickups, bridge, knobs, switch, jack
    face = -BODY_T
    guitar["AccentGuard"].append(outline_slab(spline(GUARD, 2), "Y", face - 0.0025, face + 0.001, bevel=0.0009, seg=1))
    gface = face - 0.0025
    for z, tilt in ((0.305, 0.0), (0.262, 0.0), (0.218, -10 * DEG)):
        guitar["AccentPickup"].append(s.rbox((0.083, 0.008, 0.018), (0.0, gface - 0.003, z), r=0.0035, seg=2,
                                             rot=(0, tilt, 0)))
    # the tremolo bridge plate screwed to the body itself (1 mm into it), its saddles stepped as they are set
    guitar["AccentChrome"].append(s.rbox((0.074, 0.005, 0.046), (0.0, face - 0.0015, 0.169), r=0.0015, seg=1))
    for k in range(6):
        guitar["AccentChrome"].append(s.rbox((0.008, 0.005, 0.014), (-0.026 + k * 0.0105, face - 0.0045,
                                                                       0.18 + (k % 3) * 0.0015), r=0.0))
    for x, z in ((0.07, 0.17), (0.09, 0.128), (0.108, 0.088)):
        guitar["AccentGuard"].append(s.lathe([(0.0, 0.0), (0.0125, 0.0), (0.0125, 0.004), (0.011, 0.016),
                                              (0.008, 0.019), (0.0, 0.019)], seg=10, axis="-Y", loc=(x, gface + 0.001, z)))
    guitar["AccentGuard"].append(s.rbox((0.008, 0.016, 0.012), (0.083, gface - 0.007, 0.226), r=0.003, seg=1,
                                        rot=(0, 30 * DEG, 0)))
    guitar["AccentChrome"].append(s.rcyl(0.016, 0.008, (0.124, face, 0.048), axis="-Y", seg=10, r=0.003,
                                         bevel_seg=1, rot=(0, 0, 0)))
    # ---- the back: neck plate, tremolo cover; strap buttons at the bottom and on the bass horn
    guitar["AccentChrome"].append(s.rbox((0.05, 0.004, 0.046), (0.0, BODY_T + 0.001, 0.322), r=0.006, seg=1))
    guitar["AccentGuard"].append(s.rbox((0.09, 0.004, 0.14), (0.0, BODY_T + 0.001, 0.19), r=0.01, seg=1))
    guitar["AccentChrome"].append(s.lathe([(0.0, 0.0), (0.006, 0.0), (0.006, 0.006), (0.004, 0.009), (0.0075, 0.012),
                                           (0.0, 0.0135)], seg=8, axis="-Z", loc=(0.0, 0.0, 0.004)))
    guitar["AccentChrome"].append(s.lathe([(0.0, 0.0), (0.006, 0.0), (0.006, 0.006), (0.004, 0.009), (0.0075, 0.012),
                                           (0.0, 0.0135)], seg=8, axis="Z", loc=(-0.112, 0.0, 0.488)))
    # ---- the neck: a D-section loft, its front flat under the board; the fretboard; the nut; the headstock
    rings = []
    for z in (0.31, 0.36, 0.5, 0.65, 0.8, 0.818):
        a = _neck_half(min(z, 0.8))
        b = 0.0245 + (0.0215 - 0.0245) * (min(z, 0.8) - 0.34) / 0.46
        rings.append((z, a, b, 2.2, 0.0, -0.022))
    neck = s.loft(rings, seg=20)
    for v in neck.verts:
        v.co.y = max(v.co.y, NECK_FLAT)
    guitar["TrimNeck"].append(neck)
    board = s.loft([(0.343, _neck_half(0.343) - 0.0005, 0.0032, 8, 0.0, NECK_FLAT - 0.0026),
                    (0.8, _neck_half(0.8) - 0.0005, 0.0032, 8, 0.0, NECK_FLAT - 0.0026)], seg=16)
    guitar["TrimBoard"].append(board)
    guitar["AccentGuard"].append(s.rbox((0.043, 0.0075, 0.005), (0.0, NECK_FLAT - 0.0037, 0.8), r=0.0015, seg=1))
    head = outline_slab(spline(HEADSTOCK, 2), "Y", -0.0245, -0.011, bevel=0.003, seg=1)
    guitar["TrimNeck"].append(head)
    for k in range(6):
        z, x = 0.835 + k * 0.025, -0.034
        guitar["AccentChrome"].append(s.rcyl(0.0045, 0.013, (x, -0.031, z), axis="-Y", seg=8, r=0.0))
        ex = _bass_edge(z)
        guitar["AccentChrome"].append(s.rbox((0.018, 0.011, 0.016), (x - 0.004, -0.0075, z), r=0.0))
        guitar["AccentChrome"].append(rod((x - 0.012, -0.006, z), (ex - 0.01, -0.006, z), 0.0022, seg=6))
        guitar["AccentChrome"].append(s.rbox((0.017, 0.006, 0.019), (ex - 0.015, -0.006, z), r=0.0028, seg=1))
    for name, bms in guitar.items():
        P[name] += [_lean(b) for b in bms]

    # ---- the stand
    hub = Vector((0.0, 0.045, 0.19))
    yoke_back = _g((0.0, 0.016, 0.62))
    P["AccentStand"].append(rod(hub, yoke_back, 0.011, seg=10))
    P["AccentHub"].append(s.lathe([(0.0, -0.04), (0.019, -0.04), (0.022, -0.03), (0.022, 0.025), (0.016, 0.035),
                                   (0.0, 0.035)], seg=14, loc=tuple(hub)))
    for foot in ((-0.19, -0.11), (0.19, -0.11), (0.0, 0.17)):
        f = Vector((foot[0], foot[1], 0.012))
        start = hub + (f - hub).normalized() * 0.012
        P["AccentStand"].append(rod(start, f + (f - hub).normalized() * 0.004, 0.0085, seg=10))
        P["AccentPad"].append(s.rcyl(0.017, 0.018, (f.x, f.y, 0.009), seg=10, r=0.005, bevel_seg=1))
    # the cradle: one bent tube from the hub, its arms under the guitar's bottom edge, turning up in front of it
    for sx in (-1, 1):
        pts = [tuple(hub + Vector((0, 0, -0.015))), (sx * 0.05, 0.03, 0.14), (sx * 0.1, -0.015, 0.09),
               (sx * 0.1, -0.08, 0.081), (sx * 0.1, -0.12, 0.092), (sx * 0.1, -0.127, 0.135)]
        P["AccentStand"].append(s.tube(pts, 0.007, res=1, segments_per=3))
        P["AccentPad"].append(s.tube([(sx * 0.1, -0.03, 0.083), (sx * 0.1, -0.08, 0.081), (sx * 0.1, -0.118, 0.092),
                                      (sx * 0.1, -0.126, 0.13)], 0.0125, res=1, segments_per=3))
    # the neck yoke: a U round the neck (built in the guitar's frame), rubber sleeved, on a cast block on the post
    y_back = 0.0052                           # the U's back bar just touching the neck's back
    half = _neck_half(0.62) + 0.009
    u = [(-half, -0.03, 0.62), (-half, y_back - 0.004, 0.62), (-half * 0.6, y_back + 0.002, 0.62),
         (half * 0.6, y_back + 0.002, 0.62), (half, y_back - 0.004, 0.62), (half, -0.03, 0.62)]
    P["AccentPad"].append(_lean(s.tube(u, 0.0085, res=1, segments_per=3)))
    P["AccentHub"].append(_lean(s.rbox((0.036, 0.026, 0.04), (0.0, y_back + 0.016, 0.62), r=0.006, seg=1)))

    # baked only: frets, dots and strings on the board, the guard's and plates' screws, pickup poles, string tree
    extra = []
    for k in range(1, 22):
        zf = 0.8 - 0.648 * (1 - 2 ** (-k / 12))               # fret k from the nut, scale 648 mm
        if zf < 0.345:
            break
        extra.append(shapebake.plate((2 * _neck_half(zf) - 0.003, 0.0022), (0.0, BOARD_FACE, zf), axis="-Y",
                                     r=0.0008, proud=0.0008))
        if k in (3, 5, 7, 9, 15, 17, 19):
            extra += shapebake.rivets([(0.0, BOARD_FACE, zf + 0.012)], "-Y", r=0.003, h=0.0008)
        if k == 12:
            extra += shapebake.rivets([(dx, BOARD_FACE, zf + 0.012) for dx in (-0.01, 0.01)], "-Y", r=0.003, h=0.0008)
    for j in range(6):
        x0, x1 = -0.018 + j * 0.0072, -0.026 + j * 0.0105
        top, bot = Vector((x0, BOARD_FACE, 0.797)), Vector(((x0 + x1) / 2, BOARD_FACE, 0.36))
        mid, ln = (top + bot) / 2, (top - bot).length
        bm = shapebake.plate((0.0012, ln), (0, 0, 0), axis="-Y", r=0.0004, proud=0.0007)
        s.place(bm, tuple(mid), (0, math.atan2(top.x - bot.x, top.z - bot.z), 0))
        extra.append(bm)
    guard_screws = [(0.035, 0.335), (0.058, 0.262), (0.11, 0.18), (0.117, 0.085), (0.062, 0.1), (0.0, 0.205),
                    (-0.08, 0.215), (-0.096, 0.29), (-0.05, 0.335)]
    extra += shapebake.rivets([(x, gface, z) for x, z in guard_screws], "-Y", r=0.003, h=0.0008)
    for z, tilt in ((0.305, 0.0), (0.262, 0.0), (0.218, -10 * DEG)):
        extra += shapebake.rivets([(-0.026 + j * 0.0104, gface - 0.007, z + math.tan(-tilt) * (-0.026 + j * 0.0104))
                                   for j in range(6)], "-Y", r=0.0026, h=0.0008)
    extra += shapebake.rivets([(sx * 0.016, BODY_T + 0.003, 0.322 + sz * 0.015) for sx in (-1, 1) for sz in (-1, 1)],
                              "Y", r=0.0035, h=0.0008)
    extra += shapebake.rivets([(x, BODY_T + 0.003, z) for x in (-0.035, 0.035) for z in (0.13, 0.25)], "Y", r=0.003,
                              h=0.0008)
    extra += shapebake.rivets([(-0.012, -0.0245, 0.885)], "-Y", r=0.004, h=0.0012)
    extra = [_lean(b) for b in extra]
    shapebake.detail("guitar_stand", extra, waves=0.0001, wavy=("Body",))
    return export("guitar_stand", P, soft=("Body", "TrimNeck", "AccentGuard"))


# --------------------------------------------------------------------------- the synth on its X-stand

WHITE = (0, 2, 4, 5, 7, 9, 11)  # semitones of the white keys in an octave from C
KEY_W, KEYS = 0.0235, 43        # 73 keys: 43 white from E to E


def model_synth_stand():
    """Stage synth on a double X-stand 1.24 x 0.5 x 0.93 (a 73-key Nord / Roland stage keyboard on an On-Stage /
    Quik-Lok X-stand). The synth: a red powder-coated steel case 1.18 x 0.34 on walnut end cheeks rounded at the front;
    73 keys (white keys 23.5 mm, black ones tapered, dark gaps between and a dark keybed under them) running under the
    panel's front lip and a red felt strip; in the left block the pitch and mod wheels in their wells; the control
    panel behind: three dark section plates in the red case — oscillator knobs on the left, the display and its
    buttons in the middle, sliders and effect knobs on the right; at the back a row of jacks, the power inlet and a
    vent. The stand: two U-frames of 28 mm black tube crossed in an X about a pivot bolt with a big pull knob, foot
    bars with rubber caps, top arms with rubber sleeves the synth lies on.

    What reads at 3-5 m: the long keyboard with its black-and-white teeth, the red case with wooden ends, the dark
    panel plates with rows of knobs, the black X under it."""
    P = {k: [] for k in ("Body", "AccentCheek", "AccentPanel", "AccentKnob", "AccentButton", "AccentWheel",
                         "AccentBlackKey", "AccentFelt", "AccentJack", "TrimKey", "AccentStand", "AccentPad", "AccentHub",
                         "Eye")}
    z0 = 0.8                                     # the stand's arms' top: the case's underside
    # ---- the stand: frame A (feet at -x, arms at +x), frame B the other way, nested inside it
    for sign, yt in ((1, 0.168), (-1, 0.128)):
        xf, xa = -0.33 * sign, 0.33 * sign
        for yy in (-yt, yt):
            P["AccentStand"].append(rod((xf, yy, 0.022), (xa, yy, z0 - 0.022), 0.014, seg=10))
        P["AccentStand"].append(s.rcyl(0.016, 0.44, (xf, 0, 0.021), axis="Y", seg=10, r=0.004, bevel_seg=1))
        P["AccentPad"] += [s.lathe([(0.0, 0.0), (0.019, 0.0), (0.021, 0.006), (0.021, 0.032), (0.0, 0.034)], seg=10,
                                   axis="Y" if sy > 0 else "-Y", loc=(xf, sy * 0.212, 0.021)) for sy in (-1, 1)]
        P["AccentStand"].append(s.rcyl(0.014, 0.46, (xa, 0, z0 - 0.02), axis="Y", seg=10, r=0.004, bevel_seg=1))
        P["AccentPad"].append(s.rcyl(0.021, 0.42, (xa, 0, z0 - 0.02), axis="Y", seg=10, r=0.006, bevel_seg=1))
        P["AccentPad"] += [s.lathe([(0.0, 0.0), (0.017, 0.0), (0.018, 0.012), (0.0, 0.016)], seg=10,
                                   axis="Y" if sy > 0 else "-Y", loc=(xa, sy * 0.228, z0 - 0.02)) for sy in (-1, 1)]
    zc = (0.022 + z0 - 0.022) / 2
    P["AccentStand"].append(s.rcyl(0.007, 0.39, (0, 0.005, zc), axis="Y", seg=10, r=0.002, bevel_seg=1))
    P["AccentHub"] += [s.rcyl(0.02, 0.012, (0, sy * 0.148, zc), axis="Y", seg=10, r=0.003, bevel_seg=1) for sy in (-1, 1)]
    P["AccentHub"].append(s.lathe([(0.0, 0.0), (0.012, 0.0), (0.012, 0.02), (0.03, 0.026), (0.032, 0.05), (0.026, 0.06),
                                   (0.0, 0.062)], seg=12, axis="-Y", loc=(0, -0.18, zc)))
    # ---- the case: a tub under the keys, the panel housing behind them, walnut cheeks at the ends
    X0, X1 = -0.575, 0.575                       # inside the cheeks
    tub = s.rbox((X1 - X0 + 0.01, 0.34, 0.062), (0, 0.0, z0 + 0.031 - 0.003), r=0.01, seg=2)
    s.groove(tub, "Z", z0 + 0.012, 0.004, 0.002)                      # the bottom pan's joint
    P["Body"].append(tub)
    housing = s.rbox((X1 - X0 + 0.01, 0.185, 0.07), (0, 0.075, z0 + 0.088), r=0.01, seg=2)   # z 0.853..0.923, y -0.0175..
    P["Body"].append(housing)
    for sx in (-1, 1):
        prof = [(-0.175, 0.0), (0.172, 0.0), (0.172, 0.1), (0.166, 0.12), (0.148, 0.13), (0.06, 0.13), (-0.08, 0.118), (-0.14, 0.098),
                (-0.168, 0.07), (-0.175, 0.04)]
        lo, hi = (X1 - 0.004, X1 + 0.03) if sx > 0 else (X0 - 0.03, X0 + 0.004)
        cheek = outline_slab([(y, z0 - 0.002 + z) for y, z in prof], "X", lo, hi, bevel=0.006, seg=2)
        P["AccentCheek"].append(cheek)
    # the keybed: dark felt strip behind the keys, the keys
    keys_x1 = X1 - 0.008
    keys_x0 = keys_x1 - KEYS * KEY_W
    yk0, yk1, zk = -0.168, -0.008, z0 + 0.06
    P["AccentFelt"].append(s.rbox((keys_x1 - keys_x0 + 0.004, 0.012, 0.012), ((keys_x0 + keys_x1) / 2, -0.016, z0 + 0.078),
                                  r=0.002, seg=1))
    for i in range(KEYS):
        x = keys_x0 + KEY_W * (i + 0.5)
        P["TrimKey"].append(s.rbox((KEY_W - 0.0022, yk1 - yk0, 0.022), (x, (yk0 + yk1) / 2, zk + 0.011 - 0.004), r=0.0))
    for i in range(KEYS - 1):
        semi = WHITE[(i + 2) % 7]                   # the first white key is an E
        if semi in (4, 11):
            continue                                # no black key after E and B
        x = keys_x0 + KEY_W * (i + 1)
        P["AccentBlackKey"].append(s.rbox((0.0125, 0.095, 0.013), (x, yk1 - 0.0475 - 0.002, zk + 0.016 + 0.0065),
                                          r=0.0, taper=(0.8, 0.93)))
    # the wheel block: two wells and the wheels
    for x in (-0.54, -0.5):
        P["AccentPanel"].append(s.rbox((0.03, 0.1, 0.008), (x, -0.09, zk + 0.004), r=0.003, seg=1))
        P["AccentWheel"].append(s.rcyl(0.032, 0.018, (x, -0.09, zk - 0.01), axis="X", seg=16, r=0.004, bevel_seg=1))
    P["AccentPanel"].append(s.rbox((0.09, 0.04, 0.006), (-0.52, -0.02, zk + 0.002), r=0.002, seg=1))
    # ---- the panel: three dark section plates 2 mm proud of the housing's top (z 0.923)
    ztop = z0 + 0.123
    plates = [(-0.37, 0.4), (0.06, 0.32), (0.39, 0.3)]
    for xc, w in plates:
        P["AccentPanel"].append(s.rbox((w, 0.13, 0.006), (xc, 0.078, ztop + 0.001), r=0.003, seg=1))
    zp = ztop + 0.004
    for r_, row in ((0.012, 0.11), (0.012, 0.055)):            # oscillator / filter knobs, two rows of six
        for k in range(6):
            P["AccentKnob"].append(s.lathe([(0.0, 0.0), (r_ + 0.002, 0.0), (r_, 0.006), (r_ - 0.002, 0.018), (0.0, 0.018)],
                                           seg=10, loc=(-0.53 + k * 0.064, row, zp - 0.003)))
    P["AccentPanel"].append(s.rbox((0.132, 0.058, 0.006), (0.06, 0.1, zp + 0.001), r=0.003, seg=1))   # display bezel
    P["Eye"].append(s.rbox((0.12, 0.05, 0.004), (0.06, 0.1, zp + 0.003), r=0.0015, seg=1))
    for k in range(6):                                              # program buttons under the display
        P["AccentButton"].append(s.rbox((0.022, 0.014, 0.008), (-0.03 + k * 0.036, 0.042, zp + 0.002), r=0.0))
    P["AccentKnob"].append(s.lathe([(0.0, 0.0), (0.024, 0.0), (0.024, 0.004), (0.021, 0.022), (0.0, 0.024)], seg=14,
                                   loc=(0.18, 0.085, zp - 0.003)))   # the big value dial
    for k in range(5):                                              # sliders right
        x = 0.27 + k * 0.03
        P["AccentFelt"].append(s.rbox((0.006, 0.085, 0.004), (x, 0.078, zp + 0.0005), r=0.0015, seg=1))
        P["AccentButton"].append(s.rbox((0.016, 0.011, 0.012), (x, 0.05 + (k * 13 % 5) * 0.012, zp + 0.006), r=0.0))
    for k in range(3):                                              # effect knobs
        P["AccentKnob"].append(s.lathe([(0.0, 0.0), (0.014, 0.0), (0.012, 0.006), (0.01, 0.018), (0.0, 0.018)],
                                       seg=10, loc=(0.45 + (k % 2) * 0.05, 0.11 - k * 0.025, zp - 0.003)))
    # ---- the back: jacks, the power inlet, a vent, (screws and labels baked)
    yb = 0.075 + 0.0925
    P["AccentPanel"].append(s.rbox((0.4, 0.008, 0.042), (0.06, yb + 0.001, z0 + 0.09), r=0.003, seg=1))   # jack strip
    for k in range(8):
        x = -0.1 + k * 0.045
        P["AccentJack"].append(s.rcyl(0.009, 0.008, (x, yb + 0.005, z0 + 0.09), axis="Y", seg=8, r=0.002, bevel_seg=1))
    P["AccentPanel"].append(s.rbox((0.05, 0.01, 0.032), (0.47, yb + 0.002, z0 + 0.09), r=0.004, seg=1))
    P["AccentPanel"].append(s.rbox((0.16, 0.01, 0.034), (-0.4, yb + 0.002, z0 + 0.09), r=0.003, seg=1))
    P["AccentPanel"] += [s.rbox((0.15, 0.008, 0.004), (-0.4, yb + 0.006, z0 + 0.078 + k * 0.008), r=0.0)
                         for k in range(4)]
    # baked only: the panel's screws, the back's screws and label, the keys' front lip, the plates' section lines
    extra = shapebake.rivets([(x, -0.0175 + 0.0, z0 + 0.105) for x in (-0.5, -0.1, 0.3, 0.52)], "-Y", r=0.0035, h=0.0008)
    extra += shapebake.rivets([(x, yb, z0 + 0.06) for x in (-0.55, -0.25, 0.05, 0.35, 0.55)], "Y", r=0.0035, h=0.0008)
    extra.append(shapebake.plate((0.09, 0.025), (0.25, yb, z0 + 0.06), axis="Y", r=0.003, proud=0.0007))
    for xc, w in plates:
        extra.append(shapebake.plate((w - 0.03, 0.0025), (xc, 0.135, ztop + 0.004), axis="Z", r=0.001, proud=0.0006))
    shapebake.detail("synth_stand", extra, waves=0.00015, wavy=("Body",))
    return export("synth_stand", P, soft=("AccentCheek",))


# --------------------------------------------------------------------------- the vocal booth

def model_vocal_booth():
    """Sound isolation booth 1.2 x 1.23 x 2.2 (a WhisperRoom / StudioBricks 4 x 4 ft booth). How it is made: wall
    panels of laminate-faced sound-insulated sandwich in a grid of anodised aluminium extrusions (corner posts, a mid
    mullion and a waist rail on every wall, top and bottom rails), on a dark plinth set 3 cm in; the front holds a heavy
    door in its own frame — the leaf 5 cm thick, 1 cm proud, a dark rubber seal all round, a double-glazed window with
    rounded corners in a rubber gasket, three barrel hinges, a lever handle on its rose and a compression latch; an ON
    AIR light box over the door. On the roof the ventilation silencer with its grilles and a duct sleeve. The sides
    are not alike: on the right the cable port plate (XLR sockets, a cable gland), a sign plate high up, steel kick
    plates over the lower panels; on the left a small round-cornered window in the front bay and the silencer's flat
    louvred intake on the rear bay. The panels are an even acoustic cloth stretched flat (no baked waves on them). Inside, seen through the window: wedge foam on the back and side walls, a dark carpet,
    a mic on its stand with a pop filter, a music stand.

    It is closed (as before): the leaf is shut in its frame and the walls are whole — nobody walks in (the prefab's
    mesh colliders); the Furnisher keeps its footprint solid.

    What reads at 3-5 m: the pale panelled cube with its silver grid, the door with its dark seal and round-cornered
    window, the red lamp over it, the dark interior with foam and a mic through the glass, the box on the roof."""
    P = {k: [] for k in ("Body", "AccentFrame", "AccentKick", "AccentLeaf", "AccentSeal", "AccentHandle", "AccentSign",
                         "AccentVent", "AccentPort", "AccentPlate", "AccentMic", "AccentCarpet", "TrimFoam", "Eye")}
    W, D = 1.2, 1.2
    yc = 0.01                                     # the cube's centre (its frame's front at -0.59, the lever's at -0.635)
    yf = yc - D / 2                               # the frame's front face
    zb, zt = 0.06, 2.14                           # the cube on the plinth, its top
    wx, ww, wz0, wz1 = -0.12, 0.72, zb + 0.065, 2.0     # the door opening
    # ---- the shell: walls 7 cm, 2.5 cm in from the frame's faces; the door's opening through the front
    shell = s.rbox((W - 0.05, D - 0.05, zt - 0.005 - zb), (0, yc, (zb + zt - 0.005) / 2), r=0.006, seg=1)   # 0.06..2.135
    hollow = s.rbox((W - 0.19, D - 0.19, zt - zb - 0.16), (0, yc, (zb + zt) / 2), r=0.0)
    opening = s.rbox((ww, 0.3, wz1 - wz0), (wx, yf + 0.05, (wz0 + wz1) / 2), r=0.0)
    # the small side window in the left (-x) wall's upper front bay: through the panel and the wall
    sw_y, sw_z, sw_w, sw_h = yc - 0.28, 1.55, 0.28, 0.38
    def side_cut():
        return s.rbox((sw_w, sw_h, 0.3), (-0.55, sw_y, sw_z), r=0.05, seg=3, vertical_only=True, rot=(math.pi / 2, 0, math.pi / 2))
    body = [cut_box(shell, [hollow, opening, side_cut()], bevel=0.0)]
    P["AccentKick"].append(s.rbox((W - 0.06, D - 0.06, zb + 0.004), (0, yc, (zb + 0.004) / 2), r=0.008, seg=1))
    # ---- the aluminium grid: corner posts, rails, mullions and waist rails on each wall (5 cm wide, 3.5 cm deep:
    # the panels sit 1.5 cm behind its faces)
    bt, pw = 0.035, 0.05
    xo, yo = W / 2, D / 2
    for sx in (-1, 1):
        for sy in (-1, 1):
            P["AccentFrame"].append(s.rbox((0.06, 0.06, zt - zb + 0.005), (sx * (xo - 0.03), yc + sy * (yo - 0.03), (zb + zt - 0.005) / 2),
                                           r=0.008, seg=1))
    for z, h in ((zb + 0.032, 0.06), (zt - 0.03, 0.06), (1.12, pw)):
        for sy in (-1, 1):
            if z == 1.12 and sy < 0:
                continue                           # the front's waist rail is only right of the door (below)
            P["AccentFrame"].append(s.rbox((W - 0.1, bt, h), (0, yc + sy * (yo - bt / 2), z), r=0.003, seg=1))
        for sx in (-1, 1):
            P["AccentFrame"].append(s.rbox((bt, D - 0.1, h), (sx * (xo - bt / 2), yc, z), r=0.003, seg=1))
    for sx in (-1, 1):                              # the side walls' mullions
        P["AccentFrame"].append(s.rbox((bt, pw, zt - zb - 0.1), (sx * (xo - bt / 2), yc, (zb + zt) / 2), r=0.003, seg=1))
    P["AccentFrame"].append(s.rbox((pw, bt, zt - zb - 0.1), (0, yc + yo - bt / 2, (zb + zt) / 2), r=0.003, seg=1))
    # the roof: a mullion each way, rail to rail
    P["AccentFrame"].append(s.rbox((W - 0.06, pw, 0.03), (0, yc, zt - 0.005), r=0.004, seg=1))
    P["AccentFrame"].append(s.rbox((pw, D - 0.06, 0.03), (0, yc, zt - 0.005), r=0.004, seg=1))
    # the door's frame (jambs, head) and the panel right of it, with its waist rail
    fy = yf + bt / 2
    for x in (wx - ww / 2 - 0.025, wx + ww / 2 + 0.025):
        P["AccentFrame"].append(s.rbox((0.05, bt, zt - zb - 0.1), (x, fy, (zb + zt) / 2), r=0.003, seg=1))
    P["AccentFrame"].append(s.rbox((ww + 0.1, bt, 0.05), (wx, fy, wz1 + 0.025), r=0.003, seg=1))
    xr0, xr1 = wx + ww / 2 + 0.05, xo - 0.06
    P["AccentFrame"].append(s.rbox((xr1 - xr0 + 0.01, bt, pw), ((xr0 + xr1) / 2, fy, 1.12), r=0.003, seg=1))
    # the panels' faces: an acoustic sandwich panel in each bay, its laminate face pillowed 1 cm out of the shell with
    # an 8 mm chamfer round it, 6 mm short of the bars (the dark joint)
    zcells = [(zb + 0.068, 1.089), (1.151, zt - 0.066)]
    half = [(-yo + 0.066, -0.031), (0.031, yo - 0.066)]
    sf = W / 2 - 0.025                               # the shell's faces off the middle
    for z0, z1 in zcells:
        for u0, u1 in half:
            for sx in (-1, 1):                       # the sides
                pan = s.rbox((0.02, u1 - u0, z1 - z0), (sx * sf, yc + (u0 + u1) / 2, (z0 + z1) / 2), r=0.008, seg=1)
                if sx < 0 and z0 > 1.0 and u1 < 0:
                    pan = cut_box(pan, [side_cut()], bevel=0.002)
                body.append(pan)
            body.append(s.rbox((u1 - u0, 0.02, z1 - z0), ((u0 + u1) / 2, yc + sf, (z0 + z1) / 2), r=0.008, seg=1))
        body.append(s.rbox((xr1 - xr0 - 0.012, 0.02, z1 - z0), ((xr0 + xr1) / 2, yc - sf, (z0 + z1) / 2), r=0.008, seg=1))
    P["Body"] += body
    # ---- the door: seal, leaf with its window, gasket, glass, hinges, handle, latch
    face = yf - 0.005                               # the leaf's front (2 cm proud of the panels, 0.5 of the frame)
    P["AccentSeal"].append(frame((ww + 0.012, 0.03, wz1 - wz0 + 0.012), (wx, yf + 0.012, (wz0 + wz1) / 2), 0.014,
                                 r=0.003, seg=1))
    leaf = s.rbox((ww - 0.012, 0.05, wz1 - wz0 - 0.012), (wx, face + 0.025, (wz0 + wz1) / 2), r=0.008, seg=2)
    win_w, win_h, win_z = 0.42, 0.6, 1.42
    cutter = s.rbox((win_w, win_h, 0.3), (wx, face, win_z), r=0.06, seg=3, vertical_only=True, rot=(math.pi / 2, 0, 0))
    leaf = cut_box(leaf, [cutter], bevel=0.003)
    s.groove(leaf, "Z", 0.62, 0.005, 0.003)        # the leaf's kick plate joint
    P["AccentLeaf"].append(leaf)
    # the window: a rubber gasket ring proud of the leaf, the double glazing 3.5 cm back in the leaf's reveal
    gasket = s.rbox((win_w + 0.04, win_h + 0.04, 0.02), (wx, face + 0.003, win_z), r=0.075, seg=3, vertical_only=True,
                    rot=(math.pi / 2, 0, 0))
    gasket = cut_box(gasket, [s.rbox((win_w - 0.016, win_h - 0.016, 0.3), (wx, face, win_z), r=0.052, seg=3,
                                     vertical_only=True, rot=(math.pi / 2, 0, 0))], bevel=0.003)
    P["AccentSeal"].append(gasket)
    liner = s.rbox((win_w + 0.004, win_h + 0.004, 0.012), (wx, face + 0.035, win_z), r=0.062, seg=3, vertical_only=True,
                   rot=(math.pi / 2, 0, 0))
    liner = cut_box(liner, [s.rbox((win_w - 0.03, win_h - 0.03, 0.3), (wx, face, win_z), r=0.045, seg=3,
                                   vertical_only=True, rot=(math.pi / 2, 0, 0))], bevel=0.002)
    P["AccentSeal"].append(liner)
    P["Eye"].append(s.rbox((win_w - 0.02, win_h - 0.02, 0.008), (wx, face + 0.035, win_z), r=0.05, seg=3,
                           vertical_only=True, rot=(math.pi / 2, 0, 0)))
    hx = wx - ww / 2 - 0.004
    for z in (0.35, 1.05, 1.75):                    # heavy lift-off hinges
        P["AccentHandle"].append(s.rcyl(0.015, 0.14, (hx, face - 0.006, z), seg=8, r=0.004, bevel_seg=1))
        P["AccentHandle"].append(s.rbox((0.04, 0.008, 0.12), (hx + 0.022, face - 0.002, z), r=0.002, seg=1))
    lx = wx + ww / 2 - 0.08
    P["AccentHandle"].append(s.rbox((0.05, 0.012, 0.2), (lx, face - 0.004, 1.03), r=0.008, seg=2))
    P["AccentHandle"].append(s.rcyl(0.016, 0.022, (lx, face - 0.016, 1.08), axis="Y", seg=12, r=0.004, bevel_seg=1))
    P["AccentHandle"].append(s.rbox((0.17, 0.02, 0.028), (lx - 0.075, face - 0.029, 1.08), r=0.009, seg=2))
    for z in (0.45, 1.6):                           # compression latches
        P["AccentHandle"].append(s.rbox((0.045, 0.02, 0.08), (lx, face - 0.008, z), r=0.006, seg=1))
    P["AccentHandle"].append(s.rbox((0.6, 0.004, 0.2), (wx, face - 0.0005, 0.2), r=0.002, seg=1))   # kick plate
    # ---- the ON AIR light over the door (on the frame's head and the panel above it)
    P["AccentSign"].append(s.rbox((0.24, 0.04, 0.075), (wx, yf - 0.015, wz1 + 0.07), r=0.01, seg=2))
    P["Eye"].append(s.rbox((0.18, 0.008, 0.045), (wx, yf - 0.036, wz1 + 0.07), r=0.004, seg=1))
    # ---- the roof: the ventilation silencer on the mullions' cross, louvres on its long faces, its duct into the roof
    vb = (0.0, yc, zt + 0.0335)                     # 2.136..2.211 — on the mullions (top 2.15)
    P["AccentVent"].append(s.rbox((0.56, 0.34, 0.075), vb, r=0.012, seg=2))
    for sy in (-1, 1):
        P["AccentVent"] += [s.rbox((0.42, 0.012, 0.008), (vb[0], vb[1] + sy * 0.171, vb[2] - 0.02 + k * 0.018), r=0.0)
                            for k in range(3)]
    P["AccentVent"].append(s.tube([(-0.26, yc - 0.08, vb[2]), (-0.36, yc - 0.08, vb[2]), (-0.4, yc - 0.08, zt + 0.01),
                                   (-0.4, yc - 0.08, zt - 0.01)], 0.03, res=1, segments_per=3))
    # ---- the sides are not alike. Right (+x): the cable port plate (four XLR sockets and a cable gland), a stencilled
    # sign plate up high, steel kick plates over the lower panels. Left (-x): the small window in the front bay, and
    # the ventilation silencer's intake — a flat louvred box on the rear upper panel
    px = sf + 0.01
    P["AccentPort"].append(s.rbox((0.012, 0.26, 0.17), (px + 0.002, yc - 0.28, 0.45), r=0.005, seg=1))
    for k in range(4):
        P["AccentPort"].append(s.rcyl(0.013, 0.014, (px + 0.009, yc - 0.37 + k * 0.05, 0.47), axis="X", seg=10, r=0.003,
                                      bevel_seg=1))
    P["AccentSeal"].append(s.rcyl(0.018, 0.024, (px + 0.012, yc - 0.2, 0.405), axis="X", seg=10, r=0.004, bevel_seg=1))   # the gland
    P["AccentSign"].append(s.rbox((0.012, 0.32, 0.11), (px + 0.002, yc - 0.28, 1.78), r=0.006, seg=1))
    for u0, u1 in half:                              # kick plates on the lower panels
        P["AccentPlate"].append(s.rbox((0.004, u1 - u0 - 0.02, 0.19), (px + 0.0005, yc + (u0 + u1) / 2, zb + 0.068 + 0.1),
                                       r=0.0015, seg=1))
    vy, vz = yc + 0.28, 1.62                         # the silencer's intake on the left
    P["AccentVent"].append(s.rbox((0.035, 0.4, 0.52), (-(px + 0.0145), vy, vz), r=0.01, seg=2))
    for k in range(8):
        P["AccentVent"].append(s.rbox((0.01, 0.33, 0.016), (-(px + 0.034), vy, vz - 0.19 + k * 0.054), r=0.003, seg=1))
    # the side window: a rubber gasket proud of the panel, the glass in the wall
    gk = s.rbox((sw_w + 0.04, sw_h + 0.04, 0.02), (-(px + 0.001), sw_y, sw_z), r=0.07, seg=3, vertical_only=True,
                rot=(math.pi / 2, 0, math.pi / 2))
    gk = cut_box(gk, [s.rbox((sw_w - 0.016, sw_h - 0.016, 0.3), (-(px + 0.001), sw_y, sw_z), r=0.042, seg=3, vertical_only=True,
                             rot=(math.pi / 2, 0, math.pi / 2))], bevel=0.003)
    P["AccentSeal"].append(gk)
    P["Eye"].append(s.rbox((sw_w + 0.01, sw_h + 0.01, 0.008), (-(sf - 0.03), sw_y, sw_z), r=0.055, seg=3, vertical_only=True,
                           rot=(math.pi / 2, 0, math.pi / 2)))
    # ---- inside: carpet, foam on the back and sides, a mic with its pop filter, a music stand
    zi = zb + 0.08                                  # the hollow's floor
    yi0, yi1, xi = yc - D / 2 + 0.095, yc + D / 2 - 0.095, W / 2 - 0.095
    P["AccentCarpet"].append(s.rbox((2 * xi - 0.01, yi1 - yi0 - 0.01, 0.012), (0, yc, zi + 0.004), r=0.003, seg=1))
    for k in range(2):
        for j in range(3):
            P["TrimFoam"].append(wedge_tile(0.49, 0.58, 0.045, 4, (-0.25 + k * 0.5, yi1 + 0.003, 0.5 + j * 0.6), "-Y"))
            for sx in (-1, 1):
                if sx < 0 and k == 0 and j > 0:
                    continue                         # (the side window looks in here)
                P["TrimFoam"].append(wedge_tile(0.49, 0.58, 0.045, 4, (sx * (xi + 0.003), yc + 0.02 + (k - 0.5) * 0.5,
                                                                       0.5 + j * 0.6), "-X" if sx > 0 else "X"))
    mx, my = wx, yc + 0.12
    P["AccentMic"] += [s.rcyl(0.13, 0.016, (mx, my, zi + 0.016), seg=12, r=0.005, bevel_seg=1),
                       s.rcyl(0.011, 1.3, (mx, my, zi + 0.66), seg=10, r=0.0, bevel_seg=1),
                       rod((mx, my, 1.3), (mx, my - 0.17, 1.42), 0.008, seg=8),
                       s.lathe([(0.0, -0.06), (0.022, -0.06), (0.026, 0.0), (0.03, 0.06), (0.026, 0.085), (0.0, 0.09)],
                               seg=12, loc=(mx, my - 0.19, 1.43)),
                       rod((mx, my - 0.17, 1.42), (mx, my - 0.2, 1.47), 0.004, seg=6)]
    P["AccentMic"].append(flat_ring(0.075, 0.064, 0.008, (mx, my - 0.28, 1.47), seg=16))
    P["AccentMic"].append(rod((mx, my - 0.2, 1.47), (mx, my - 0.28, 1.401), 0.003, seg=6))
    P["AccentMic"] += [rod((0.25, yc + 0.12, zi + 0.02), (0.25, yc + 0.12, 1.15), 0.008, seg=8),
                       s.rbox((0.4, 0.012, 0.28), (0.25, yc + 0.12, 1.2), r=0.004, seg=1, rot=(-20 * DEG, 0, 0))]
    P["AccentMic"] += [rod((0.25, yc + 0.12, zi + 0.2), (0.25 + 0.17 * math.cos(a), yc + 0.12 + 0.17 * math.sin(a), zi + 0.005),
                           0.006, seg=6) for a in (0.5, 2.6, 4.7)]
    # baked only: the extrusions' screws, the panels' laminate seams, a maker's plate, the door's rating plate
    extra = []
    for sy in (-1, 1):
        extra += shapebake.rivets([(x, yc + sy * yo, z) for x in (-0.45, 0.45) for z in (zb + 0.03, zt - 0.03)],
                                  "Y" if sy > 0 else "-Y", r=0.0045, h=0.0009)
    extra.append(shapebake.plate((0.1, 0.04), (wx, face, 0.75), axis="-Y", r=0.003, proud=0.0008))
    extra.append(shapebake.plate((0.12, 0.03), (0.42, yf, 0.18), axis="-Y", r=0.003, proud=0.0008))
    # the sign's stencil (raised letters' strip), the silencer's screws
    extra.append(shapebake.plate((0.22, 0.03), (px + 0.008, yc - 0.28, 1.785), axis="X", r=0.003, proud=0.0008))
    extra += shapebake.rivets([(-(px + 0.032), vy + dy, vz + dz) for dy in (-0.18, 0.18) for dz in (-0.24, 0.24)], "-X",
                              r=0.005, h=0.001)
    # (only the door's leaf waves: the panels are an even acoustic cloth stretched flat)
    shapebake.detail("vocal_booth", extra, waves=0.0002, wavy=("AccentLeaf",))
    return export("vocal_booth", P)


MODELS = {
    "guitar_stand": model_guitar_stand,
    "synth_stand": model_synth_stand,
    "vocal_booth": model_vocal_booth,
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
