"""Game-room pieces and the CT scanner modelled as the things they are (skill designed-model): the pool table
(PropKind.PoolTable), the foosball table (Foosball), the upright arcade cabinet (ArcadeMachine) and the imaging room's
CT scanner (CtScanner).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/game_room.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=pool_table,foosball,arcade_machine,ct_scanner bakes their
      own maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X — all four are symmetric across X). Object names are material roles: Body
(the piece's main wood, paint or cover), Accent… (another real material: felt, leather, rubber, dark plastic, carbon,
vinyl, steel), Trim… (bright steel, pearl, the players' plastic, the marquee's acrylic), Eye (glows: a screen, displays,
a status ring). None of them has moving parts. Attached pieces sink 2–5 mm into what carries them (no shared planes).
The models used to be made by rooms_fun.py (pool table, foosball), generate_models.py (arcade machine) and hospital.py
(CT scanner); the contracts are kept: the pool table's cloth at 0.80 (Furnisher's item lies at 0.81 over x ±0.8,
y ±0.3), the foosball's playfield at 0.765 (item at 0.77 along its middle), the arcade's one flat screen glass (Eye:
ScreenLooks dresses it as a TV), the CT's Eye displays (ScreenLooks shows its "scan" picture on them).
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital import annulus  # noqa: E402
from office_tables import raised_field, rounded_outline, slab  # noqa: E402
from rooms2_work import prism, revolve, rod  # noqa: E402
from rooms_wet import frame  # noqa: E402
from rooms_fun import cut_box, merge  # noqa: E402

DEG = math.pi / 180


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

def around_y(bm, loc):
    """A shape revolved around Z (its z the axis) turned so the axis runs along +Y, then moved to loc."""
    s.place(bm, rot=(-math.pi / 2, 0, 0))
    return s.place(bm, loc)


def jaw(bm, axis, inner, k=0.9):
    """Bevel a cushion's two ends into pocket jaws: the nose (away from the rail) is shorter than the back."""
    i = "XY".index(axis)                       # the axis the cushion runs along
    j = 1 - i
    vals = [v.co[i] for v in bm.verts]
    lo, hi = min(vals), max(vals)
    for v in bm.verts:
        d = max(0.0, inner - abs(v.co[j])) * k    # how far the vertex is out of the rail, towards the bed
        if abs(v.co[i] - lo) < 1e-5:
            v.co[i] += d
        elif abs(v.co[i] - hi) < 1e-5:
            v.co[i] -= d
    return bm


def octagon(hx, hy, c):
    """Plan outline of a hx x hy half-size rectangle with its corners cut by c at 45 degrees, counter-clockwise."""
    return [(hx - c, -hy), (hx, -hy + c), (hx, hy - c), (hx - c, hy), (-hx + c, hy), (-hx, hy - c), (-hx, -hy + c), (-hx + c, -hy)]


# --------------------------------------------------------------------------- the pool table

def model_pool_table():
    """Eight-foot slate pool table 2.5 x 1.4 (a Brunswick, an Olhausen): a stained oak frame — rails 13 cm wide with a
    big rounded top edge at 0.85, mother-of-pearl diamond sights inlaid along them; the green cloth bed at 0.80 (as
    before: Furnisher's item lies at 0.81) and the cloth-covered cushions with their noses at ball height, cut into
    jaws at the six pockets; chrome corner and side caps round each pocket and a dark leather basket hanging under it
    (the corner ones out past the apron's cut-off corners); a 20 cm apron set 4 cm in under the rail with raised
    panels on it; four massive square legs with a collar and a plinth foot. On the cloth: a cue and a few balls.

    What reads at 3–5 m: the green field framed by the warm rail with its pale dots, the bright caps at the six
    pockets, the dark baskets under the corners, the heavy legs under the panelled apron."""
    P = {k: [] for k in ("Body", "Accent", "AccentPocket", "AccentCue", "AccentBall", "TrimIron", "TrimSight", "TrimBall")}
    z_bed, z_rail = 0.80, 0.85
    corners = [(sx * 1.135, sy * 0.585) for sx in (-1, 1) for sy in (-1, 1)]
    sides = [(0.0, sy * 0.605) for sy in (-1, 1)]
    pockets = corners + sides

    def cutters(r):
        return merge([s.rcyl(r, 0.5, (x, y, 0.8), seg=16, r=0) for x, y in pockets])

    # ---- the rails: one frame 2.5 x 1.4, its top edge rounded 3.5 cm, the bed's opening and the pockets cut out
    rails = s.rbox((2.5, 1.4, 0.125), (0, 0, z_rail - 0.0625), r=0.035, seg=3)
    rails = cut_box(rails, [s.rbox((2.24, 1.14, 0.4), (0, 0, 0.8), r=0), cutters(0.064)], bevel=0.004)
    P["Body"].append(rails)
    # ---- the apron under it: 4 cm in, its corners cut off (the corner baskets hang out there), a bead moulding at
    # its foot (a groove) and raised panels on its faces
    hx, hy, c = 1.21, 0.66, 0.24
    apron = slab(octagon(hx, hy, c), 0.555, 0.735, bevel=0.008, seg=2)
    s.groove(apron, "Z", 0.582, 0.008, 0.004)
    apron = cut_box(apron, [cutters(0.07)], bevel=0.003)
    P["Body"].append(apron)
    for sy in (-1, 1):
        for x in (-0.5, 0.5):
            P["Body"].append(raised_field((0.74, 0.11), (x, sy * hy, 0.665), axis="Y" if sy > 0 else "-Y", proud=0.006, r=0.005))
    for sx in (-1, 1):
        P["Body"].append(raised_field((0.66, 0.11), (sx * hx, 0, 0.665), axis="X" if sx > 0 else "-X", proud=0.006, r=0.005))
    # ---- the legs: square posts with a plinth foot, a waist, a collar under the apron
    for sx in (-1, 1):
        for sy in (-1, 1):
            # a heavy turned leg: plinth foot, a waist, the bulb, a ring under the collar that meets the apron
            leg = s.loft([(0.0, 0.115, 0.115, 8), (0.075, 0.115, 0.115, 8), (0.095, 0.088, 0.088, 6), (0.17, 0.08, 0.08, 4),
                          (0.29, 0.102, 0.102, 4), (0.39, 0.088, 0.088, 4), (0.43, 0.072, 0.072, 6), (0.455, 0.094, 0.094, 6),
                          (0.5, 0.094, 0.094, 6), (0.515, 0.08, 0.08, 6), (0.565, 0.08, 0.08, 6)],
                         seg=12, loc=(sx * 0.95, sy * 0.44, 0))
            P["Body"].append(leg)
    # ---- the bed: cloth over slate, the pockets cut through it
    P["Accent"].append(cut_box(s.rbox((2.26, 1.16, 0.045), (0, 0, z_bed - 0.0225), r=0.004, seg=1), [cutters(0.062)], bevel=0.003))
    # ---- the cushions: a nose 36 mm over the cloth, 4.5 cm out of the rail, cut into jaws at the pockets
    prof = [(0.58, z_bed - 0.003), (0.537, 0.812), (0.525, 0.825), (0.531, 0.837), (0.58, 0.846)]
    for sy in (-1, 1):
        for x0, x1 in ((-1.065, -0.072), (0.072, 1.065)):
            cush = prism([(sy * y, z) for y, z in prof], "X", x0, x1)
            P["Accent"].append(jaw(cush, "X", 0.58))
    profx = [(1.135, z_bed - 0.003), (1.092, 0.812), (1.08, 0.825), (1.086, 0.837), (1.135, 0.846)]
    for sx in (-1, 1):
        cush = prism([(sx * x, z) for x, z in profx], "Y", -0.505, 0.505)
        P["Accent"].append(jaw(cush, "Y", 1.135))
    # ---- the pocket caps on the rail top (chrome, 5 mm proud) and the leather baskets under the pockets
    for x, y in corners:
        sx, sy = math.copysign(1, x), math.copysign(1, y)
        cap = slab(rounded_outline(0.14, 0.14, 0.03, n=3), z_rail - 0.006, z_rail + 0.006, bevel=0.003)
        s.place(cap, (sx * 1.145, sy * 0.595, 0))                   # (on the rail's flat top: its rounding starts at 1.215)
        cap = cut_box(cap, [s.rcyl(0.066, 0.1, (x, y, z_rail), seg=16, r=0), s.rbox((0.2, 0.2, 0.1), (x - sx * 0.1, y - sy * 0.1, z_rail), r=0)], bevel=0.002)   # (a horseshoe round the pocket's back)
        P["TrimIron"].append(cap)
    for x, y in sides:
        sy = math.copysign(1, y)
        cap = slab(rounded_outline(0.19, 0.08, 0.025, n=3), z_rail - 0.006, z_rail + 0.006, bevel=0.003)
        s.place(cap, (0, sy * 0.62, 0))
        cap = cut_box(cap, [s.rcyl(0.066, 0.1, (x, y, z_rail), seg=16, r=0)], bevel=0.002)
        P["TrimIron"].append(cap)
    for x, y in pockets:
        # the basket: a leather cup whose top lies 2.5 cm under the cloth — through the pocket one sees its dark floor
        P["AccentPocket"].append(s.lathe([(0.0, 0.64), (0.045, 0.645), (0.068, 0.68), (0.074, 0.74), (0.072, 0.775), (0.0, 0.775)],
                                         seg=14, loc=(x, y, 0)))
    # ---- the sights: pearl diamonds on the rails' middle line, 2 mm proud
    for xs in (0.28, 0.56, 0.84):
        for sx in (-1, 1):
            for sy in (-1, 1):
                P["TrimSight"].append(s.rbox((0.017, 0.017, 0.006), (sx * xs, sy * 0.635, z_rail - 0.001), r=0.0, seg=1, rot=(0, 0, 45 * DEG)))
    for ys in (-0.28, 0.0, 0.28):
        for sx in (-1, 1):
            P["TrimSight"].append(s.rbox((0.017, 0.017, 0.006), (sx * 1.19, ys, z_rail - 0.001), r=0.0, seg=1, rot=(0, 0, 45 * DEG)))
    # ---- on the cloth: a cue lying across it, a game left half played
    p0, p1 = Vector((-0.98, -0.3, z_bed + 0.0145)), Vector((0.42, 0.16, z_bed + 0.0055))
    L = (p1 - p0).length
    cue = s.lathe([(0.0, 0.0), (0.0145, 0.0), (0.0145, 0.42), (0.011, 0.6), (0.0065, L - 0.025), (0.006, L - 0.004), (0.0, L)], seg=10)
    q = Vector((0, 0, 1)).rotation_difference((p1 - p0).normalized())
    bmesh.ops.rotate(cue, cent=Vector((0, 0, 0)), matrix=q.to_matrix(), verts=cue.verts)
    bmesh.ops.translate(cue, vec=p0 - Vector((0, 0, 0.001)), verts=cue.verts)
    P["AccentCue"].append(cue)
    r = 0.0285
    for x, y in ((0.55, 0.02), (0.6, -0.05), (0.62, 0.11), (-0.42, 0.2), (0.15, -0.36), (0.88, 0.32)):
        b = bmesh.new()
        bmesh.ops.create_icosphere(b, subdivisions=2, radius=r)
        P["AccentBall"].append(s.place(b, (x, y, z_bed + r - 0.002)))
    b = bmesh.new()
    bmesh.ops.create_icosphere(b, subdivisions=2, radius=r)
    P["TrimBall"].append(s.place(b, (-0.55, -0.05, z_bed + r - 0.002)))
    # baked only: the caps' screws, a maker's plate on the foot end's apron
    extra = []
    for x, y in corners:
        sx, sy = math.copysign(1, x), math.copysign(1, y)
        extra += shapebake.rivets([(sx * 1.235, sy * 0.53, z_rail + 0.008), (sx * 1.08, sy * 0.685, z_rail + 0.008)], "Z", r=0.004, h=0.001)
    extra.append(shapebake.plate((0.12, 0.04), (1.212, 0, 0.71), axis="X", r=0.004, proud=0.0009))
    shapebake.detail("pool_table", extra, waves=0.0)
    return export("pool_table", P)


# --------------------------------------------------------------------------- the foosball table

def figure(x, y):
    """A foosball man moulded on his rod (z 0.865): wedge feet 1 cm over the field, legs, hips, chest round the rod,
    neck, head — facing along X, 3.5 cm across the shoulders."""
    return s.loft([(0.776, 0.016, 0.009, 3), (0.80, 0.009, 0.011, 2.5), (0.835, 0.012, 0.016, 3), (0.868, 0.013, 0.019, 3),
                   (0.886, 0.007, 0.008, 2), (0.894, 0.011, 0.011, 2), (0.906, 0.009, 0.009, 2), (0.913, 0.0, 0.0)],
                  seg=6, loc=(x, y, 0))


def model_foosball():
    """Foosball table (a Garlando, a Tornado) 1.4 x 0.75 with its handles: a beech-laminate cabinet 1.4 x 0.56 with
    walls 25 cm high, a seam round it under the rods, a goal mouth in each end wall and ramps in the field's corners; the
    green playfield at 0.765 (as before: Furnisher's item lies at 0.77) with its white lines; eight chrome rods on black
    bushings, each team's handles on its own side (black grips) and a rubber bumper on the other end; the men moulded
    red and blue, 1-2-5-3 for each team in the standard order; score beads on rods over the end walls; four square
    black steel legs on levelling feet with stretchers.

    What reads at 3–5 m: the light wooden box on its dark legs, the row of rods with black grips sticking out alternately,
    the red and blue men over the green field, the white centre line and circle."""
    P = {k: [] for k in ("Body", "AccentField", "AccentLeg", "AccentHandle", "TrimRod", "TrimLine", "TrimTeamA", "TrimTeamB", "TrimBall")}
    hw, z0, z1, zf = 0.25, 0.68, 0.93, 0.765
    zr = 0.865
    box = s.rbox((1.4, 2 * hw, z1 - z0), (0, 0, (z0 + z1) / 2), r=0.012, seg=2)
    box = cut_box(box, [s.rbox((1.32, 2 * hw - 0.06, 0.4), (0, 0, 0.75 + 0.2), r=0.006, seg=1)], bevel=0.0)
    for sx in (-1, 1):                                    # the goal mouths: 3 cm into each end wall
        box = s.boolean(box, s.rbox((0.06, 0.2, 0.085), (sx * 0.66, 0, zf + 0.0425 - 0.002), r=0.0), "DIFFERENCE")
    s.bevel_edges(box, 0.003, 1, angle=50)
    P["Body"].append(box)
    for sx in (-1, 1):                                    # the corner ramps
        for sy in (-1, 1):
            ramp = prism([(sx * 0.615, zf - 0.004), (sx * 0.663, zf - 0.004), (sx * 0.663, zf + 0.04)], "Y", sy * 0.17, sy * 0.229)
            P["Body"].append(ramp)
    P["AccentField"].append(s.rbox((1.325, 2 * hw - 0.055, 0.02), (0, 0, zf - 0.01), r=0.003, seg=1))
    for sx in (-1, 1):                                    # the dark back of each goal mouth
        P["AccentField"].append(s.rbox((0.012, 0.21, 0.09), (sx * 0.689, 0, zf + 0.042), r=0.002, seg=1))
    # the field's lines: centre line, centre circle, the goal areas
    lz = zf + 0.0005
    P["TrimLine"].append(s.rbox((0.012, 2 * hw - 0.07, 0.003), (0, 0, lz), r=0.001, seg=1))
    P["TrimLine"].append(revolve([(0.074, -0.0015), (0.086, -0.0015), (0.086, 0.0015), (0.074, 0.0015)], seg=24, loc=(0, 0, lz + 0.0004)))
    for sx in (-1, 1):
        P["TrimLine"].append(s.rbox((0.012, 0.3, 0.003), (sx * 0.56, 0, lz), r=0.001, seg=1))
        for sy in (-1, 1):
            P["TrimLine"].append(s.rbox((0.1, 0.012, 0.003), (sx * 0.61, sy * 0.144, lz + 0.0004), r=0.001, seg=1))
    # ---- legs, levelling feet, stretchers
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 0.6, sy * 0.19
            P["AccentLeg"].append(s.rbox((0.085, 0.085, z0 + 0.012 - 0.03), (x, y, 0.03 + (z0 + 0.012 - 0.03) / 2), r=0.008, seg=2))
            P["AccentHandle"].append(s.rcyl(0.032, 0.034, (x, y, 0.017), seg=10, r=0.006, bevel_seg=1))
        P["AccentLeg"].append(s.rbox((0.045, 0.32, 0.05), (sx * 0.6, 0, 0.16), r=0.006, seg=1))
    for sy in (-1, 1):
        P["AccentLeg"].append(s.rbox((1.16, 0.04, 0.05), (0, sy * 0.19, 0.16), r=0.006, seg=1))
    # ---- the rods: x, men, handle side (-1: Blender -Y), team (A red: goal at -X)
    layout = [(-0.525, 1, -1, "A"), (-0.375, 2, -1, "A"), (-0.225, 3, 1, "B"), (-0.075, 5, -1, "A"),
              (0.075, 5, 1, "B"), (0.225, 3, -1, "A"), (0.375, 2, 1, "B"), (0.525, 1, 1, "B")]
    spread = {1: [0.0], 2: [-0.1, 0.1], 3: [-0.14, 0.0, 0.14], 5: [-0.17, -0.085, 0.0, 0.085, 0.17]}
    for x, n, side, team in layout:
        P["TrimRod"].append(rod((x, -side * 0.283, zr), (x, side * 0.285, zr), 0.008, seg=10))
        for sy in (-1, 1):                                # the bushings on both walls
            P["AccentHandle"].append(s.rcyl(0.028, 0.016, (x, sy * (hw + 0.005), zr), axis="Y", seg=10, r=0.0, bevel_seg=1))
        # the grip, built along +Z, turned to run outward along side * Y from just outside the wall
        grip = s.lathe([(0.0, 0.0), (0.014, 0.0), (0.02, 0.01), (0.02, 0.082), (0.024, 0.09), (0.022, 0.099), (0.0, 0.101)], seg=8)
        s.place(grip, rot=(-side * math.pi / 2, 0, 0))
        P["AccentHandle"].append(s.place(grip, (x, side * 0.27, zr)))
        P["AccentHandle"].append(s.rcyl(0.017, 0.022, (x, -side * 0.27, zr), axis="Y", seg=8, r=0.004, bevel_seg=1))   # bumper
        for y in spread[n]:
            P["TrimTeamA" if team == "A" else "TrimTeamB"].append(figure(x, y))
    # ---- score beads over the end walls, a ball on the field
    for sx, team in ((-1, "A"), (1, "B")):
        x = sx * 0.68
        P["TrimRod"].append(rod((x, -0.15, 0.955), (x, 0.15, 0.955), 0.004, seg=8))
        for sy in (-1, 1):
            P["TrimRod"].append(s.rbox((0.014, 0.012, 0.03), (x, sy * 0.15, 0.94), r=0.003, seg=1))
        for k in range(5):
            P["TrimTeamA" if team == "A" else "TrimTeamB"].append(s.rcyl(0.011, 0.014, (x, -0.11 + k * 0.016 + (0.12 if k > 2 else 0), 0.955), axis="Y", seg=8, r=0.004, bevel_seg=1))
    b = bmesh.new()
    bmesh.ops.create_icosphere(b, subdivisions=2, radius=0.0175)
    P["TrimBall"].append(s.place(b, (0.03, 0.09, zf + 0.0172)))
    # baked only: the bushings' screws, a maker's plate on each side, the legs' bolts
    extra = []
    for x, *_ in layout:
        for sy in (-1, 1):
            extra += shapebake.rivets([(x + dx, sy * (hw + 0.0002), zr - 0.03) for dx in (-0.012, 0.012)], "Y" if sy > 0 else "-Y", r=0.003, h=0.0008)
    for sy in (-1, 1):
        extra.append(shapebake.plate((0.14, 0.03), (0, sy * hw, 0.73), axis="Y" if sy > 0 else "-Y", r=0.004, proud=0.0009))
    shapebake.detail("foosball", extra, waves=0.0)
    return export("foosball", P)


# --------------------------------------------------------------------------- the arcade cabinet

SIDE = [(-0.36, 0.0), (-0.36, 0.79), (-0.535, 0.86), (-0.535, 0.96), (-0.3, 1.04), (-0.265, 1.055), (-0.125, 1.515),
        (-0.315, 1.55), (-0.315, 1.79), (0.285, 1.79), (0.385, 1.675), (0.385, 0.0)]     # (y, z) of a side panel


def model_arcade_machine():
    """Upright arcade cabinet (a Street Fighter II or Pac-Man dedicated cabinet) 0.7 x 0.93 x 1.8: two 18 mm painted
    side panels cut to the classic profile — the control panel jutting out, the screen leaning back, the hood over it —
    edged with a yellow T-moulding, the side art a raised vinyl swoosh with a yellow pinstripe and a
    roundel; between them the carcass set 1.5 cm back, so the sides read as a frame. On its
    front: a black kick at the floor, the steel coin door (two coin slots with red reject buttons) over a cash door with
    its lock, the black control panel for two players (a ball-top stick and three buttons each, two start buttons), the
    screen glass sunk 2 cm in a black bezel with a gloss-black tube mask (AccentBezel), the speaker board under the hood, the backlit marquee — a bevelled light box in black
    stiles between two steel retainers, its title on a raised plate. Back: an access door and a vent. The screen glass is one flat face (Eye: ScreenLooks dresses it).

    What reads at 3–5 m: the profile of the sides with their bright edge, the black panel with the red sticks, the
    dark screen in its bezel, the pale lit marquee on top, the steel coin door."""
    P = {k: [] for k in ("Body", "AccentMolding", "AccentPanel", "AccentBezel", "AccentCoinDoor", "TrimStick", "TrimMarquee",
                         "TrimSideArt", "Eye")}
    xo = 0.341                                          # the side panels' middle plane
    for sx in (-1, 1):
        P["Body"].append(prism(SIDE, "X", sx * xo - 0.009, sx * xo + 0.009, bevel=0.003))
        P["AccentMolding"].append(s.tube([(sx * xo, y, max(z, 0.012)) for y, z in SIDE], 0.0105, res=1, smooth=False, caps=True))   # (its ends 1 mm over the floor)
        # the side art: a broad swoosh rising from the front foot to the back under the hood, a pinstripe of the
        # moulding's yellow over it, and the game's roundel on the blue between them — vinyl 2.5 mm thick (its edge
        # catches the light), not a flat print
        lay = (sx * (xo + 0.008), sx * (xo + 0.0115))
        swoosh = [(-0.335, 0.06), (-0.235, 0.06), (-0.235, 0.48), (-0.15, 0.62), (0.355, 1.27), (0.355, 1.5),
                  (-0.1, 0.93), (-0.335, 0.63)]
        P["TrimSideArt"].append(prism(swoosh, "X", *lay, bevel=0.001))
        pin = [(-0.335, 0.69), (-0.09, 0.99), (0.355, 1.555), (0.355, 1.58), (-0.1, 1.015), (-0.335, 0.72)]
        P["AccentMolding"].append(prism(pin, "X", *lay, bevel=0.0008))
        disc = revolve([(0.0, -0.00175), (0.085, -0.00175), (0.085, 0.00175), (0.0, 0.00175)], seg=28)
        s.place(disc, rot=(0, math.pi / 2, 0))
        P["TrimSideArt"].append(s.place(disc, (sx * (xo + 0.00975), 0.17, 0.62)))
        ring = revolve([(0.1, -0.0015), (0.112, -0.0015), (0.112, 0.0015), (0.1, 0.0015)], seg=28)
        s.place(ring, rot=(0, math.pi / 2, 0))
        P["AccentMolding"].append(s.place(ring, (sx * (xo + 0.0098), 0.17, 0.62)))
    # ---- the carcass between them (3 mm into each side)
    inner = [(-0.345, 0.06), (-0.345, 0.79), (-0.3, 0.81), (-0.3, 1.03), (-0.255, 1.06), (-0.115, 1.52), (-0.3, 1.552),
             (-0.3, 1.78), (0.275, 1.78), (0.37, 1.67), (0.37, 0.06)]
    P["Body"].append(prism(inner, "X", -0.335, 0.335, bevel=0.003))
    # ---- the kick and the coin door
    P["AccentPanel"].append(s.rbox((0.67, 0.03, 0.065), (0, -0.325, 0.0325), r=0.004, seg=1))
    door = s.rbox((0.3, 0.012, 0.29), (0, -0.348, 0.47), r=0.006, seg=2)
    s.inset_faces(door, s.facing((0, -1, 0), min_area=0.05), thickness=0.022, depth=-0.003)
    P["AccentCoinDoor"].append(door)
    P["AccentCoinDoor"].append(s.rbox((0.3, 0.012, 0.18), (0, -0.348, 0.2), r=0.006, seg=2))
    P["AccentCoinDoor"].append(s.rcyl(0.012, 0.012, (0.1, -0.355, 0.24), axis="Y", seg=12, r=0.003, bevel_seg=1))   # the cash door's lock
    for x in (-0.06, 0.06):
        P["TrimStick"].append(s.rbox((0.036, 0.012, 0.056), (x, -0.355, 0.525), r=0.004, seg=1))     # the reject button
        P["AccentPanel"].append(s.rbox((0.006, 0.006, 0.03), (x, -0.36, 0.525), r=0.001, seg=1))      # its coin slot
    # ---- the control panel: a black box between the sides, its deck sloping up to the screen
    deck0, deck1 = Vector((0, -0.535, 0.955)), Vector((0, -0.295, 1.035))
    P["AccentPanel"].append(prism([(-0.35, 0.785), (-0.535, 0.858), (-0.535, 0.955), (-0.295, 1.035), (-0.295, 0.785)], "X", -0.334, 0.334, bevel=0.006))
    u = (deck1 - deck0).normalized()
    n = Vector((0, -u.z, u.y))
    tilt = math.atan2(u.z, u.y)

    def on_deck(x, t, h):
        return deck0 + Vector((x, 0, 0)) + u * t + n * h

    for px in (-0.18, 0.15):                           # each player: a stick and three buttons
        c = on_deck(px - 0.06, 0.12, 0.0)
        P["AccentPanel"].append(s.place(s.rcyl(0.03, 0.006, (0, 0, 0.001), seg=16, r=0.002, bevel_seg=1), tuple(c), (tilt, 0, 0)))  # dust washer
        P["AccentCoinDoor"].append(s.place(s.rcyl(0.0055, 0.07, (0, 0, 0.035), seg=8, r=0.0), tuple(c), (tilt, 0, 0)))
        P["TrimStick"].append(s.place(s.ball(0.021, (0, 0, 0.082), seg=10), tuple(c), (tilt, 0, 0)))
        for k, (dx, dt) in enumerate(((0.04, 0.1), (0.082, 0.112), (0.124, 0.11))):
            c = on_deck(px + dx, dt, 0.0)
            P["TrimStick"].append(s.place(s.rcyl(0.0165, 0.016, (0, 0, 0.004), seg=10, r=0.004, bevel_seg=1), tuple(c), (tilt, 0, 0)))
    for px in (-0.03, 0.03):                            # the start buttons
        c = on_deck(px, 0.2, 0.0)
        P["TrimStick"].append(s.place(s.rcyl(0.009, 0.012, (0, 0, 0.003), seg=10, r=0.003, bevel_seg=1), tuple(c), (tilt, 0, 0)))
    # ---- the screen: a black bezel board in the leaning plane, its window, the glass 2 cm behind its face
    a, b = Vector((0, -0.255, 1.06)), Vector((0, -0.115, 1.52))
    lean = math.atan2(b.y - a.y, b.z - a.z)
    up = (b - a).normalized()
    sn = Vector((0, -up.z, up.y))
    mid = (a + b) / 2
    bez_c = mid + sn * 0.012
    bezel = s.rbox((0.668, 0.03, 0.47), tuple(bez_c), r=0.004, seg=1, rot=(-lean, 0, 0))
    bezel = s.boolean(bezel, s.rbox((0.5, 0.1, 0.37), tuple(bez_c + up * 0.01), r=0.0, rot=(-lean, 0, 0)), "DIFFERENCE")
    s.bevel_edges(bezel, 0.004, 1, angle=50)
    P["AccentPanel"].append(bezel)
    P["Eye"].append(s.rbox((0.52, 0.006, 0.39), tuple(mid + up * 0.01 + sn * 0.005), r=0.0015, seg=1, rot=(-lean, 0, 0)))
    # the tube's bezel: a gloss-black mask round the picture in the window, its inner edge chamfered toward the glass
    # (0.5 mm off the glass's face, 4 mm into the window's walls)
    mask = frame((0.508, 0.008, 0.378), (0, 0, 0), 0.036, r=0.004, seg=1)
    s.place(mask, rot=(-lean, 0, 0))
    P["AccentBezel"].append(s.place(mask, tuple(mid + up * 0.01 + sn * 0.0125)))
    # ---- under the hood: the speaker board; the marquee and its retainers
    hood_a, hood_b = Vector((0, -0.115, 1.52)), Vector((0, -0.3, 1.552))
    hl = (hood_b - hood_a).length
    hang = math.atan2(hood_b.z - hood_a.z, hood_b.y - hood_a.y)     # turns the board's Y onto the hood's underside
    spk = s.rbox((0.668, hl, 0.012), (0, 0, 0), r=0.003, seg=1, rot=(hang, 0, 0))
    P["AccentPanel"].append(s.place(spk, tuple((hood_a + hood_b) / 2 - Vector((0, 0, 0.003)))))
    # the marquee: a light box — its acrylic face bevelled round the edge, set 8 mm back in a black frame (stiles
    # here, the steel retainers top and bottom), the title on a raised plate of the side art's colour
    P["TrimMarquee"].append(s.rbox((0.62, 0.014, 0.186), (0, -0.3, 1.668), r=0.006, seg=2))
    for sx in (-1, 1):
        P["AccentBezel"].append(s.rbox((0.026, 0.02, 0.21), (sx * 0.321, -0.307, 1.668), r=0.004, seg=1))
    for z in (1.566, 1.77):
        P["AccentCoinDoor"].append(s.rbox((0.668, 0.018, 0.024), (0, -0.31, z), r=0.004, seg=1))
    P["TrimSideArt"].append(s.rbox((0.4, 0.006, 0.085), (0, -0.307, 1.668), r=0.0028, seg=2))
    P["AccentMolding"].append(frame((0.43, 0.006, 0.112), (0, -0.306, 1.668), 0.008, r=0.002, seg=1))
    # ---- the back: an access door and a vent
    P["Body"].append(s.rbox((0.5, 0.012, 0.9), (0, 0.371, 0.75), r=0.004, seg=1))
    P["AccentPanel"].append(s.rbox((0.3, 0.012, 0.1), (0, 0.375, 1.35), r=0.004, seg=1))
    for k in range(4):
        P["AccentPanel"].append(s.rbox((0.26, 0.008, 0.008), (0, 0.381, 1.32 + k * 0.02), r=0.002, seg=1))
    # baked only: the coin door's screws, the back door's lock and screws, the speakers' holes
    extra = shapebake.rivets([(x, -0.3545, z) for x in (-0.135, 0.135) for z in (0.34, 0.6)], "-Y", r=0.004, h=0.001)
    extra += shapebake.rivets([(x, 0.3772, z) for x in (-0.23, 0.23) for z in (0.33, 1.17)], "Y", r=0.004, h=0.001)
    shapebake.detail("arcade_machine", extra, waves=0.0002, wavy=("Body",))
    return export("arcade_machine", P)


# --------------------------------------------------------------------------- the CT scanner

def model_ct_scanner():
    """CT scanner (a Siemens Somatom, a GE Revolution): the gantry — a white moulded front cover 1.9 m with rounded
    edges and a light grey trumpet flaring into the 0.75 m bore, a pale grey waist band set 1.5 cm in (the seam that
    makes it a machine of covers), the white back cover with two vents; the bore's grey liner; a blue LED ring round
    the bore's mouth, two touch panels on dark pods either side of it and a small display over it (Eye) — on a dark
    plinth set 15 cm in. In front (-y) the patient couch: a dark floor plate with two foot pedals, a white lifting
    pedestal with cover seams, the long white cradle with handrails, the black carbon tabletop running into the bore,
    a thin dark vinyl mattress and the head cradle at the gantry's end.

    What reads at 3–5 m: the big white ring with its grey band and the dark bore, the blue ring round the mouth,
    the long table on its white pedestal running into it, the dark base under both."""
    P = {k: [] for k in ("Body", "AccentBand", "AccentKick", "AccentTop", "AccentPad", "AccentPanel", "TrimBore", "Trim", "Eye")}
    zc = 1.0
    # ---- the gantry: front cover, band, back cover (superellipse 0.94, n 5), a plinth under them
    front = annulus(0.94, 0.94, 5.0, 0.44, [(0.44, 0.972), (0.45, 0.992), (0.468, 1.0), (0.68, 1.0)], seg=40)
    P["Body"].append(s.place(front, (0, 0, zc)))
    band = annulus(0.94, 0.94, 5.0, 0.40, [(0.67, 0.984), (1.105, 0.984)], seg=40)
    P["AccentBand"].append(s.place(band, (0, 0, zc)))
    back = annulus(0.94, 0.94, 5.0, 0.40, [(1.095, 1.0), (1.3, 1.0), (1.355, 0.975), (1.378, 0.93)], seg=40)
    P["Body"].append(s.place(back, (0, 0, zc)))
    P["AccentKick"].append(s.rbox((1.5, 0.8, 0.11), (0, 0.91, 0.055), r=0.02, seg=1))
    # the bore's liner and the trumpet into it
    P["TrimBore"].append(around_y(revolve([(0.375, 0.52), (0.41, 0.52), (0.41, 1.36), (0.375, 1.36)], seg=40), (0, 0, zc)))
    trumpet = [(0.378, 0.62), (0.378, 0.52), (0.392, 0.462), (0.43, 0.425), (0.5, 0.41), (0.54, 0.418), (0.548, 0.62)]
    P["TrimBore"].append(around_y(revolve(trumpet, seg=40), (0, 0, zc)))
    P["TrimBore"].append(around_y(revolve([(0.378, 1.35), (0.452, 1.37), (0.452, 1.386), (0.378, 1.392)], seg=40), (0, 0, zc)))
    # the LED ring on the trumpet's face, the display over the bore, the touch panels on their pods
    ring = revolve([(0.472, -0.004), (0.49, -0.004), (0.49, 0.004), (0.472, 0.004)], seg=40)
    P["Eye"].append(around_y(ring, (0, 0.413, zc)))
    for sx in (-1, 1):
        pod = s.rbox((0.22, 0.05, 0.17), (sx * 0.68, 0.432, 1.08), r=0.012, seg=2, rot=(-12 * DEG, 0, 0))
        P["AccentPanel"].append(pod)
        P["Eye"].append(s.rbox((0.16, 0.006, 0.105), (sx * 0.68, 0.4075, 1.09), r=0.002, seg=1, rot=(-12 * DEG, 0, 0)))
        pn, pu = Vector((0, -math.cos(12 * DEG), math.sin(12 * DEG))), Vector((0, math.sin(12 * DEG), math.cos(12 * DEG)))
        face = Vector((sx * 0.68, 0.432, 1.08)) + pn * 0.025
        for k in range(3):                              # three keys under the display (tilt, move, stop)
            at = face + pu * -0.06 + pn * 0.002 + Vector(((k - 1) * 0.03, 0, 0))
            P["Trim"].append(s.rcyl(0.009, 0.012, tuple(at), axis="-Y", seg=10, r=0.003, bevel_seg=1, rot=(-12 * DEG, 0, 0)))
    P["AccentPanel"].append(s.rbox((0.22, 0.02, 0.075), (0, 0.437, 1.6), r=0.008, seg=1))
    P["Eye"].append(s.rbox((0.17, 0.006, 0.05), (0, 0.4265, 1.6), r=0.002, seg=1))
    for sx in (-1, 1):                                  # the vents on the back cover
        P["AccentPanel"].append(s.rbox((0.3, 0.012, 0.22), (sx * 0.6, 1.376, 0.6), r=0.004, seg=1))
        P["AccentPanel"] += [s.rbox((0.27, 0.01, 0.014), (sx * 0.6, 1.384, 0.52 + k * 0.04), r=0.0) for k in range(5)]
    # ---- the couch
    P["AccentKick"].append(s.rbox((0.62, 1.12, 0.03), (0, -0.78, 0.015), r=0.01, seg=1))
    for sx in (-1, 1):
        P["AccentKick"].append(s.rbox((0.12, 0.09, 0.03), (sx * 0.16, -1.29, 0.035), r=0.008, seg=1, rot=(-8 * DEG, 0, 0)))
    ped = s.loft([(0.02, 0.26, 0.48, 5), (0.09, 0.245, 0.465, 5), (0.5, 0.205, 0.39, 5), (0.585, 0.215, 0.41, 5)], seg=24, loc=(0, -0.76, 0))
    s.groove(ped, "Z", 0.13, 0.007, 0.0035)
    s.groove(ped, "Z", 0.47, 0.007, 0.0035)
    s.groove(ped, "X", 0.0, 0.007, 0.0035)
    P["Body"].append(ped)
    cradle = s.rbox((0.5, 1.65, 0.13), (0, -0.525, 0.633), r=0.04, seg=3)
    for y in (-0.95, -0.15):
        s.groove(cradle, "Y", y, 0.007, 0.0035)
    P["Body"].append(cradle)
    for sx in (-1, 1):                                  # hand rails on standoffs, the couch's own keypads
        P["Trim"].append(rod((sx * 0.272, -1.2, 0.645), (sx * 0.272, -0.2, 0.645), 0.011, seg=10))
        for y in (-1.15, -0.25):
            P["Trim"].append(rod((sx * 0.24, y, 0.645), (sx * 0.278, y, 0.645), 0.009, seg=8))
        P["AccentPanel"].append(s.rbox((0.02, 0.17, 0.07), (sx * 0.251, 0.12, 0.635), r=0.005, seg=1))
    P["AccentTop"].append(s.rbox((0.44, 2.28, 0.035), (0, -0.24, 0.7125), r=0.012, seg=2))
    P["AccentPad"].append(s.rbox((0.4, 1.86, 0.05), (0, -0.4, 0.752), r=0.022, seg=2))
    head = s.rbox((0.27, 0.3, 0.07), (0, 0.72, 0.762), r=0.03, seg=2)
    s.inset_faces(head, s.facing((0, 0, 1), min_area=0.02), thickness=0.04, depth=-0.022)
    P["AccentPad"].append(head)
    # baked only: the back covers' screws, the rating plate on the back, the maker's plate over the display
    extra = shapebake.rivets([(sx * x, 1.379, z) for sx in (-1, 1) for x in (0.3, 0.8) for z in (0.35, 1.65)], "Y", r=0.005, h=0.0012)
    extra.append(shapebake.plate((0.12, 0.06), (0.0, 1.378, 0.35), axis="Y", r=0.004, proud=0.0009))
    extra.append(shapebake.plate((0.3, 0.04), (0.0, 0.44, 1.74), axis="-Y", r=0.004, proud=0.0009))
    shapebake.detail("ct_scanner", extra, waves=0.0002, wavy=("Body",))
    return export("ct_scanner", P)


MODELS = {
    "pool_table": model_pool_table,
    "foosball": model_foosball,
    "arcade_machine": model_arcade_machine,
    "ct_scanner": model_ct_scanner,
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
