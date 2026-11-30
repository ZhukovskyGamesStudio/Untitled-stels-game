"""The nap room's and the lounge's rest pieces modelled as the things they are (skill designed-model): the nap pod
(PropKind.SleepPod), the steel bunk bed (BunkBed), the oak daybed (Daybed) and the high-back acoustic booth sofa
(SofaPod). They speak the house's language for soft goods (home_beds.py: pillows that puff between their seams, cloth
that wraps a mattress's edge and falls; upholstery.py: padded blocks crowned like foam under cloth, piping cords in
the seams) and for steel (hospital_ward.py: powder-coated tube, dark caps and glides).

What makes a bed or a seat read from across a room is the soft against the hard: a crowned mattress with its welt
line in a frame that lifts it off the floor (a band of shadow under it), a pale pillow, a blanket of another colour;
and the frame telling how it is made — welded steel tube with a ladder end, an oak frame of legs, aprons and spindles,
a moulded fibreglass shell with a rubber-lipped opening, panels upholstered over a frame on slim steel legs.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/rest_rooms.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=sleep_pod,bunk_bed,daybed,sofa_pod bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity — all four are symmetric in X but the pod's control panel). Object
names are material roles: Body (the main material), Accent… / Trim… (a part of another real material has a name of
its own for AssetBuilder.Surfaces.PartSurfaces), Eye (what glows: the pod's lights, GlowLamp hangs its lamp over
them). Nothing here moves. These models used to be made by rooms_fit.py (sleep pod), rooms2_body.py (bunk bed,
daybed) and rooms2_work.py (sofa pod).
"""
import math
import os
import sys

import bmesh
from mathutils import Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from home_beds import _wrap, drape, pillow  # noqa: E402
from upholstery import Soft, cord, stitches  # noqa: E402

DEG = math.pi / 180
# soft parts: smooth shading all over (a crease is a valley in the form, not a hard edge)
SOFT = ("AccentMattress", "AccentSheet", "AccentBlanket", "AccentCushion", "AccentBolster", "AccentThrow",
        "AccentInner", "AccentBlind")


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor), the bounding box in Unity
    terms, then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms, sharp_angle=89.0 if name.startswith(SOFT) else 35.0) for name, bms in parts.items() if bms]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    lo, hi, tris = Vector((1e9,) * 3), Vector((-1e9,) * 3), 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo, hi = Vector(map(min, lo, w)), Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: blender x {lo.x:.3f}..{hi.x:.3f} y {lo.y:.3f}..{hi.y:.3f} z {lo.z:.3f}..{hi.z:.3f}"
          f"  unity z {-hi.y:.3f}..{-lo.y:.3f}  tris~{tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- shared soft goods

def mattress(size, loc, r=0.04, crown=0.01, cuts=(3, 7, 1)):
    """A sprung mattress: a padded block crowned a little on top, its sides barely bowed, with a welt cord round
    its top and bottom edges (the line that reads as a mattress, not a slab). Returns [block, top welt, bottom welt]."""
    m = Soft(size, loc, r=r, puff={"+z": crown, "-z": 0.002, "+x": 0.004, "-x": 0.004, "+y": 0.004, "-y": 0.004},
             cuts=cuts, seg=2)
    return [m.bm, cord(m.welt("+z"), radius=0.005, sides=4), cord(m.welt("-z"), radius=0.005, sides=4)]


def light_pillow(size, loc, rot=(0, 0, 0), puff=0.04):
    """A pillow puffed between its seams, on fewer points than home_beds.pillow (a bunk carries two)."""
    return Soft(size, loc, r=0.022, puff={"+z": puff, "-z": puff * 0.6, "+x": 0.004, "-x": 0.004, "+y": 0.004,
                                          "-y": 0.004}, rot=rot, cuts=(3, 2, 1), seg=2).bm


def folded_blanket(size, loc, rot=(0, 0, 0)):
    """A blanket folded in a soft oblong: a padded block, its long edges rolled thick (the folds), the top crowned."""
    return Soft(size, loc, r=min(size[2] * 0.48, 0.03), puff={"+z": 0.012, "-y": 0.006, "+y": 0.006},
                rot=rot, cuts=(4, 2, 1), seg=2).bm


def throw(x0, x1, y_back, A, zc, R, hang, thick=0.012, n_x=10, seed=0.0):
    """A throw blanket lying across a mattress from y_back to its front edge and falling over it: the front edge is
    a circle round the X axis at y = -A, height zc (R: the cloth's outer radius over it); the hang flares out a little
    and its hem waves. Built as the outer surface, then thickened inwards (a closed shell)."""
    import bpy
    quarter = R * math.pi / 2
    top = [(y_back - (y_back + A) * k / 4, None) for k in range(5)]
    falls = [quarter * k / 3 for k in (1, 2, 3)] + [quarter + hang * k / 3 for k in (1, 2, 3)]
    bm = bmesh.new()
    grid = []
    for i in range(n_x + 1):
        x = x0 + (x1 - x0) * i / n_x
        col = []
        for y, _ in top:
            n = noise.noise(Vector((x * 3.1 + seed, y * 2.3, seed)))
            wx = min(1.0, (x - x0) / 0.06, (x1 - x) / 0.06)
            col.append(bm.verts.new((x, y, zc + R + 0.006 * wx * (0.6 + 0.4 * n))))
        for d in falls:
            out, down = _wrap(d, R, 0.12)
            fu = max(0.0, (d - quarter) / hang)
            yy = -A - out - 0.014 * fu * noise.noise(Vector((x * 5.0 + seed, seed, 0.3)))   # a hem that waves loosely
            col.append(bm.verts.new((x, yy, zc + R - down)))
        grid.append(col)
    m = len(grid[0])
    for i in range(n_x):                         # (wound so the outer surface faces up and out)
        for j in range(m - 1):
            bm.faces.new((grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j]))
    bm.normal_update()
    obj = s._temp_object(bm, "_throw")
    bm.free()
    mod = obj.modifiers.new("solid", "SOLIDIFY")
    mod.thickness = thick
    mod.offset = -1.0
    mod.use_even_offset = True
    mod.use_rim = True
    return s._evaluated(obj)


# --------------------------------------------------------------------------- the nap pod

def _pod_rings(a, b, front, back_rings):
    """Superellipse sections of the capsule along Y: a flat front end with a 1.5 cm rolled edge, then back_rings."""
    n = 3.2
    return [(front, a - 0.015, b - 0.015, n), (front + 0.006, a - 0.004, b - 0.004, n), (front + 0.02, a, b, n)] + \
        [(y, a * ka, b * kb, n) for y, ka, kb in back_rings]


def model_sleep_pod():
    """Nap pod 1.06 x 2.0 x 1.16 (the footprint as before: Furnisher rows them side by side, 1.15 m apart, their open
    ends to the room). How such a pod is made (a capsule-hotel unit): two moulded fibreglass halves joined along a
    seam at mid height — a rounded-rectangle tube domed shut at the head end (+Y), a flat front wall 5 cm thick with a
    big rounded opening (0.87 x 0.71: an adult crawls in over the deck) lined by a black rubber lip; the mouldings'
    joints as dark grooves round the shell (front frame, mid seam, domed head cap, skirt) so the long matte shell has
    breaks to wear along; inside a flat deck carrying a 14 cm mattress in a blue-grey cover, a big pillow at the head, a
    blanket over the foot half; a roller blind in its cassette over the opening, rolled nearly up; an LED strip along
    the ceiling and a cove strip along each upper side wall, a reading light by the pillow and a small control panel
    with a lit screen on the wall (Eye — GlowLamp lights the pod from them, the lit inside reads from 4 m); the shell
    on a dark plinth whose kick is set back, a soft glow under it.

    What reads at 3–5 m: the pale capsule and its domed end, the dark rubber-lipped opening with the lit inside and the
    blind over it, the seam line round the shell, the dark plinth band with the glow under it."""
    parts = {k: [] for k in ("Body", "AccentPlinth", "AccentRim", "AccentPanel", "AccentBlind", "AccentMattress",
                             "AccentSheet", "AccentBlanket", "Eye")}
    zc, A, B, D = 0.645, 0.53, 0.46, 0.06         # the shell's axis height, outer half-width and half-height, its roof's dome
    wall = 0.04

    def dome(bm, b):
        """Raise the roof into a dome: the top's middle D higher, fading to the sides and down to the axis."""
        for v in bm.verts:
            if v.co.z > zc:
                v.co.z += D * max(0.0, 1 - (v.co.x / A) ** 2) * min(1.0, (v.co.z - zc) / b)
        return bm
    back = [(-0.6, 1.0, 1.0), (0.4, 1.0, 1.0), (0.66, 0.975, 0.965), (0.82, 0.92, 0.89), (0.92, 0.8, 0.76),
            (0.97, 0.62, 0.58), (0.993, 0.4, 0.37), (1.0, 0.2, 0.18)]
    shell = dome(s.loft(_pod_rings(A, B, -0.95, back), seg=32, axis="Y", loc=(0, 0, zc)), B)
    # the mouldings' joints, dark 5 mm gaps that read at 4 m and break the long shell: the two halves at mid height,
    # the front frame, the domed end cap, and the skirt over the plinth
    s.groove(shell, "Z", zc + 0.02, 0.012, 0.005)           # the seam where the two moulded halves meet
    s.groove(shell, "Y", -0.835, 0.012, 0.005)              # the front frame moulding
    s.groove(shell, "Y", 0.42, 0.012, 0.005)                # the domed head cap
    s.groove(shell, "Z", zc - 0.33, 0.01, 0.004)            # the skirt
    ai, bi = A - wall, B - wall
    inner = dome(s.loft([(-0.905, ai, bi, 3.2), (0.4, ai, bi, 3.2), (0.62, ai * 0.97, bi * 0.96, 3.2),
                         (0.78, ai * 0.88, bi * 0.85, 3.2), (0.88, ai * 0.68, bi * 0.64, 3.2),
                         (0.935, ai * 0.38, bi * 0.35, 3.2), (0.95, 0.0001, 0.0001, 2.0)],
                        seg=32, axis="Y", loc=(0, 0, zc)), bi)
    shell = s.boolean(shell, inner, "DIFFERENCE")
    oa, ob, oz = 0.435, 0.355, zc + 0.02                  # the opening: 0.87 x 0.71, an adult crawls in over the deck
    opening = s.loft([(-1.05, oa, ob, 3.0), (-0.85, oa, ob, 3.0)], seg=32, axis="Y", loc=(0, 0, oz))
    shell = s.boolean(shell, opening, "DIFFERENCE")
    s.bevel_edges(shell, 0.006, 2, angle=50)
    parts["Body"].append(shell)
    # the deck inside: flat, its long edges into the curved walls
    parts["Body"].append(s.rbox((0.78, 1.54, 0.03), (0.0, -0.15, 0.285), r=0.008, seg=1))
    # the rubber lip round the opening, half into the front wall's face
    loop = []
    for k in range(32):
        t = 2 * math.pi * (k + 0.5) / 32
        c, sn = math.cos(t), math.sin(t)
        x = (oa + 0.004) * math.copysign(abs(c) ** (2 / 3.0), c)
        z = (ob + 0.004) * math.copysign(abs(sn) ** (2 / 3.0), sn)
        loop.append(Vector((x, -0.95 + 0.004, oz + z)))
    parts["AccentRim"].append(cord((loop, Vector((0, -1, 0))), radius=0.016, sides=5))
    # the plinth: a dark band under the shell (1 cm into it), the kick set 5 cm back
    parts["AccentPlinth"].append(s.rbox((0.92, 1.78, 0.085), (0.0, 0.0, 0.1525), r=0.02, seg=2))
    parts["AccentPlinth"].append(s.rbox((0.82, 1.68, 0.115), (0.0, 0.0, 0.0575), r=0.01, seg=1))
    parts["Eye"].append(s.rbox((0.84, 1.7, 0.01), (0.0, 0.0, 0.111), r=0.004, seg=1))        # the glow under the band
    # the roller blind: a cassette over the opening, the fabric rolled nearly up (a hand's width down: the lit inside
    # shows), a weighted bar at its hem
    top_o = oz + ob
    bw, drop = 0.7, 0.1
    parts["AccentPanel"].append(s.rbox((bw + 0.04, 0.045, 0.07), (0.0, -0.955, top_o + 0.04), r=0.018, seg=2))   # (2.5 cm into the wall)
    blind = s.rbox((bw, 0.006, drop + 0.02), (0.0, -0.976, top_o + 0.03 - drop / 2 - 0.01), r=0.002, seg=1)
    for k in range(1, 12):
        co = Vector((-bw / 2 + bw * k / 12, 0, 0))
        bmesh.ops.bisect_plane(blind, geom=blind.verts[:] + blind.edges[:] + blind.faces[:], plane_co=co,
                               plane_no=Vector((1, 0, 0)))
    for v in blind.verts:                                    # soft ripples, the most at the hem
        v.co.y -= 0.003 * math.sin(v.co.x * 23.0) * (top_o + 0.03 - v.co.z) / (drop + 0.02)
    parts["AccentBlind"].append(blind)
    parts["AccentPanel"].append(s.rcyl(0.011, bw + 0.02, (0.0, -0.982, top_o + 0.03 - drop - 0.005), axis="X", seg=10,
                                       r=0.003, bevel_seg=1))
    parts["AccentPanel"].append(s.rbox((0.06, 0.012, 0.035), (0.0, -0.992, top_o + 0.03 - drop - 0.02), r=0.005, seg=1))  # the pull
    # inside: the mattress, a pillow at the head, a blanket folded at the foot
    # a real 14 cm mattress (its front edge and welt seen through the opening), a big pillow at the head, a blanket
    # over the foot half falling over the mattress's sides
    mh = 0.14
    parts["AccentMattress"] += mattress((0.76, 1.66, mh), (0.0, -0.08, 0.3 + mh / 2 - 0.004), r=0.04, crown=0.01,
                                        cuts=(2, 4, 1))
    m_top = 0.3 + mh - 0.004
    parts["AccentSheet"].append(pillow((0.6, 0.38, 0.06), (0.0, 0.5, m_top + 0.045), (10 * DEG, 0, 0), puff=0.05,
                                       dent=0.014))
    r_m = 0.04
    parts["AccentBlanket"].append(drape(0.38 - r_m, m_top - r_m, r_m + 0.004 + 0.012, -0.85, -0.05, hang=0.05,
                                        hang_foot=None, thick=0.012, puff=0.02, flat=(6, 6), bend=3, fall=2, flare=0.1,
                                        pleat=0.008, wrinkle=0.004, seed=0.4))
    # the lights: an LED strip along the ceiling and a cove strip along each upper side wall (the inside lit, it reads
    # from the room), a reading light by the pillow, the control panel's screen
    ceil = zc + bi + D
    parts["Eye"].append(s.rbox((0.09, 1.35, 0.016), (0.0, -0.17, ceil - 0.004), r=0.006, seg=1))
    for sx in (-1, 1):
        zs = zc + 0.26
        xs = ai * (1 - (0.26 / bi) ** 3.2) ** (1 / 3.2)              # the side wall at the cove's height
        parts["AccentPanel"].append(s.rbox((0.05, 1.3, 0.035), (sx * (xs - 0.005), -0.2, zs), r=0.008, seg=1))
        parts["Eye"].append(s.rbox((0.012, 1.26, 0.02), (sx * (xs - 0.029), -0.2, zs - 0.004), r=0.003, seg=1))
    xl = -0.24
    zl = zc + bi * (1 - (abs(xl) / ai) ** 3.2) ** (1 / 3.2)
    zl += D * (1 - (xl / A) ** 2) * min(1.0, (zl - zc) / bi)
    parts["AccentPanel"].append(s.rcyl(0.045, 0.03, (xl, 0.62, zl - 0.005), seg=16, r=0.008, bevel_seg=1))
    parts["Eye"].append(s.rcyl(0.032, 0.01, (xl, 0.62, zl - 0.022), seg=16, r=0.003, bevel_seg=1))
    xp = ai * (1 - (0.12 / bi) ** 3.2) ** (1 / 3.2)          # the side wall at the panel's height
    parts["AccentPanel"].append(s.rbox((0.04, 0.26, 0.16), (xp - 0.008, 0.36, zc + 0.12), r=0.01, seg=2))
    parts["Eye"].append(s.rbox((0.012, 0.15, 0.085), (xp - 0.03, 0.33, zc + 0.13), r=0.003, seg=1))
    # baked only: the vents' louvres on both outer sides by the head, the panel's screws, the deck's screws
    extra = []
    for sx in (-1, 1):
        for k in range(6):
            extra.append(shapebake.plate((0.24, 0.014), (sx * (A - 0.0005), 0.55, zc - 0.08 + 0.03 * k), axis="X" if sx > 0 else "-X",
                                         r=0.004, proud=0.0012))
    extra += shapebake.rivets([(xp - 0.03, 0.36 + dy, zc + 0.12 + dz) for dy in (-0.11, 0.11) for dz in (-0.06, 0.06)],
                              "-X", r=0.004, h=0.001)
    shapebake.detail("sleep_pod", extra, waves=0.0002, wavy=("Body",))
    return export("sleep_pod", parts)


# --------------------------------------------------------------------------- the bunk bed

def model_bunk_bed():
    """Steel bunk bed 1.0 x 2.0 x 1.8 (the footprint as before; long along Blender Y, its head at +Y; Furnisher lays
    it along a wall and puts a thing on the lower mattress at 0.505 in its middle — the lower mattress's top is 0.5).
    How such a bed is made (a hostel or barracks bunk): four 50 mm square steel posts in anthracite powder coat with
    black plastic caps and glides; two decks of rectangular side and end rails welded to the posts, wooden slats on
    the rails' inner ledges; the head end closed by two laminate head panels between rails, the foot end a ladder of
    round rungs welded between the posts; round guard rails along both sides of the top bunk; 16 cm mattresses in a
    grey ticking with welted edges; below a pillow and a lighter, warmer wool blanket (AccentBlanketLow) over the
    foot third, above a blanket laid over the mattress and falling over its sides, and a pillow. The top deck is
    slatted, so the lower bunk's pale bedding is what keeps it from a black hole under a ceiling lamp.

    What reads at 3–5 m: the dark welded frame and its ladder end, the two pale mattresses with their welt lines
    stacked in it, the warm head panels, the green-grey blankets, the shadow under the lower deck."""
    parts = {k: [] for k in ("Body", "AccentCap", "AccentHead", "AccentSlat", "AccentMattress", "AccentSheet",
                             "AccentBlanket", "AccentBlanketLow")}
    body = parts["Body"]
    P, px, py, H = 0.05, 0.475, 0.975, 1.78
    for sx in (-1, 1):
        for sy in (-1, 1):
            body.append(s.rbox((P, P, H - 0.01), (sx * px, sy * py, 0.01 + (H - 0.01) / 2), r=0.006, seg=1))
            parts["AccentCap"].append(s.rbox((P + 0.004, P + 0.004, 0.025), (sx * px, sy * py, H + 0.006), r=0.01, seg=1))
            parts["AccentCap"].append(s.rbox((P + 0.002, P + 0.002, 0.016), (sx * px, sy * py, 0.008), r=0.004, seg=1))
    decks = (0.372, 1.22)                          # the rails' tops (the mattresses sit 3.5 cm down in them)
    for top in decks:
        for sx in (-1, 1):                         # side rails 30 x 100 mm, 1 cm into the posts
            body.append(s.rbox((0.03, 2 * py - P + 0.02, 0.1), (sx * (px - 0.005), 0.0, top - 0.05), r=0.004, seg=1))
            body.append(s.rbox((0.03, 2 * py - P, 0.02), (sx * (px - 0.025), 0.0, top - 0.062), r=0.0, seg=0))  # ledge
        for sy in (-1, 1):                         # end rails
            body.append(s.rbox((2 * px - P + 0.02, 0.03, 0.1), (0.0, sy * py, top - 0.05), r=0.004, seg=1))
        for k in range(9):                         # slats on the ledges
            y = -0.86 + 1.72 * k / 8
            parts["AccentSlat"].append(s.rbox((0.87, 0.07, 0.018), (0.0, y, top - 0.043), r=0.0, seg=0))
    # the head end: a top rail, two laminate head panels in rails over each deck
    for z0, z1 in ((decks[0] + 0.03, 0.72), (decks[1] + 0.03, 1.6)):
        body.append(s.rbox((2 * px - P + 0.02, 0.035, 0.035), (0.0, py, z1 + 0.0175), r=0.008, seg=2))
        panel = s.rbox((2 * px - P + 0.01, 0.018, z1 - z0 + 0.01), (0.0, py, (z0 + z1) / 2), r=0.004, seg=2)
        s.groove(panel, "Z", (z0 + z1) / 2, 0.01, 0.003)
        parts["AccentHead"].append(panel)
    body.append(s.rbox((2 * px - P + 0.02, 0.035, 0.035), (0.0, py, H - 0.03), r=0.008, seg=2))
    # the foot end: a guard rung between the posts over the top bunk, a top rail; the ladder welded into the end
    # frame — two stiles from the floor up past the top deck's rail, flat treads between them
    body.append(s.rcyl(0.014, 2 * px - P + 0.02, (0.0, -py, 1.5), axis="X", seg=10, r=0.003, bevel_seg=1))
    for sx in (-1, 1):
        body.append(s.rbox((0.032, 0.028, decks[1] + 0.06), (sx * 0.2, -py - 0.008, (decks[1] + 0.06) / 2), r=0.006,
                           seg=1))
    for z in (0.66, 0.95):
        body.append(s.rbox((0.42, 0.048, 0.022), (0.0, -py - 0.002, z), r=0.006, seg=1))
    body.append(s.rbox((2 * px - P + 0.02, 0.035, 0.035), (0.0, -py, H - 0.03), r=0.008, seg=2))
    # the top bunk's guard rails along both sides, into the posts
    for sx in (-1, 1):
        for z in (1.5, H - 0.03):
            body.append(s.rcyl(0.016, 2 * py - P + 0.02, (sx * px, 0.0, z), axis="Y", seg=10, r=0.003, bevel_seg=1))
        body.append(s.rcyl(0.012, H - 0.03 - decks[1], (sx * px, 0.0, (decks[1] + H - 0.03) / 2), seg=10, r=0.003,
                           bevel_seg=1))          # the middle stile
    # mattresses: 16 cm on the slats (the lower one's top at 0.5: a thing lies on it)
    for top in decks:
        bot = top - 0.034
        parts["AccentMattress"] += mattress((0.88, 1.89, 0.16), (0.0, 0.0, bot + 0.08 - 0.003), r=0.04, crown=0.008,
                                             cuts=(2, 4, 1))
    lo_top, hi_top = decks[0] - 0.037 + 0.16, decks[1] - 0.037 + 0.16
    # below: a pillow at the head, a blanket of a lighter, warmer wool than the top one laid over the foot third and
    # falling over the sides (the middle stays clear: a thing lies there at 0.505) — under the top bunk's shadow the
    # pale mattress, the pale pillow and this blanket are what keeps the lower bunk from a black hole
    parts["AccentSheet"].append(light_pillow((0.6, 0.38, 0.05), (0.0, 0.7, lo_top + 0.03), (0, 0, 0.03)))
    A_lo, r_lo = 0.44 - 0.04, 0.04
    parts["AccentBlanketLow"].append(drape(A_lo, lo_top - r_lo, r_lo + 0.004 + 0.012, -0.9, -0.3, hang=0.07,
                                           hang_foot=None, thick=0.012, puff=0.016, flat=(6, 5), bend=3, fall=2,
                                           flare=0.1, pleat=0.01, wrinkle=0.005, seed=0.3))
    # above: a blanket over the mattress falling over its sides, a pillow
    A, r_m = 0.44 - 0.04, 0.04
    zc = hi_top - r_m
    parts["AccentBlanket"].append(drape(A, zc, r_m + 0.004 + 0.012, -0.9, 0.42, hang=0.07, hang_foot=None,
                                        thick=0.012, puff=0.018, flat=(6, 6), bend=3, fall=2, flare=0.1,
                                        pleat=0.01, wrinkle=0.005, seed=0.8))
    parts["AccentSheet"].append(light_pillow((0.6, 0.38, 0.05), (0.0, 0.7, hi_top + 0.03), (0, 0, -0.04)))
    # baked only: weld beads where the rails meet the posts
    extra = []
    for top in decks:
        for sx in (-1, 1):
            for sy in (-1, 1):
                extra += shapebake.rivets([(sx * px, sy * (py - P / 2 - 0.0005), top - 0.05 + dz) for dz in (-0.03, 0.0, 0.03)],
                                          "-Y" if sy > 0 else "Y", r=0.004, h=0.0008)
    shapebake.detail("bunk_bed", extra, waves=0.00025, wavy=("AccentBlanket", "AccentSheet"))
    return export("bunk_bed", parts)


# --------------------------------------------------------------------------- the daybed

def model_daybed():
    """Daybed 2.0 x 0.89 (the footprint as before; its back to the wall at +Y), the mattress at 0.46: a solid oak
    frame — four square legs, the front ones up to the arms, the back ones up to the back's top rail; aprons all
    round with the mattress sunk 2 cm inside them; each end an arm rail over four flat spindles; the back a top rail
    over nine slats; a 17 cm mattress in a blue-grey woven cover welted top and bottom; three loose back cushions
    leaning on the slats, two round bolsters at the arms, a rust wool throw lying over the mattress's right end and
    falling over its front.

    What reads at 3–5 m: the warm oak frame drawn in lines (legs, rails, spindles: light through it), the long
    mattress with its welt in it, the row of cushions against the slatted back, the rust throw, the shadow under it."""
    parts = {k: [] for k in ("Body", "AccentMattress", "AccentCushion", "AccentBolster", "AccentThrow")}
    body = parts["Body"]
    L, lx, yf, yb = 0.062, 0.965, -0.415, 0.405
    arm, back_top = 0.64, 0.8
    for sx in (-1, 1):
        # (legs taper to 48 mm at the floor)
        body.append(s.rbox((L, L, arm - 0.03), (sx * lx, yf, (arm - 0.03) / 2), r=0.006, seg=2, rot=(math.pi, 0, 0),
                           taper=(0.78, 0.78)))
        body.append(s.rbox((L, L, back_top), (sx * lx, yb, back_top / 2), r=0.006, seg=2, rot=(math.pi, 0, 0),
                           taper=(0.78, 0.78)))
        # the arm: a rail with a rounded top over the front leg, into the back leg
        body.append(s.rbox((0.07, yb - yf + 0.03, 0.045), (sx * lx, (yf + yb) / 2 - 0.02, arm - 0.0225), r=0.016, seg=3))
        body.append(s.rbox((0.032, yb - yf - L + 0.02, 0.16), (sx * lx, (yf + yb) / 2, 0.235), r=0.005, seg=1))
        for k in range(4):                         # flat spindles between the end apron and the arm
            y = yf + 0.15 + k * (yb - yf - 0.3) / 3
            body.append(s.rbox((0.028, 0.045, arm - 0.04 - 0.3), (sx * lx, y, (0.3 + arm - 0.04) / 2 + 0.005), r=0.006, seg=1))
    inner = 2 * lx - L + 0.02
    for y in (yf, yb):                             # front and back aprons
        body.append(s.rbox((inner, 0.032, 0.16), (0.0, y, 0.235), r=0.005, seg=1))
    body.append(s.rbox((inner, 0.042, 0.065), (0.0, yb, back_top - 0.0375), r=0.014, seg=2))   # the back's top rail
    for k in range(9):                             # back slats
        x = -0.84 + 1.68 * k / 8
        body.append(s.rbox((0.05, 0.022, back_top - 0.07 - 0.3), (x, yb, (0.3 + back_top - 0.065) / 2 + 0.004), r=0.006, seg=1))
    body.append(s.rbox((1.86, 0.8, 0.015), (0.0, (yf + yb) / 2, 0.282), r=0.003, seg=1))           # the deck
    # the mattress, 2 cm down inside the aprons
    m_top = 0.46
    parts["AccentMattress"] += mattress((1.85, 0.78, 0.172), (0.0, -0.005, m_top - 0.086), r=0.045, crown=0.012,
                                        cuts=(5, 2, 1))
    # three back cushions leaning back 12 degrees, the bottom on the mattress, the top on the slats
    rake = 10 * DEG
    for x in (-0.6, 0.0, 0.6):
        c = Soft((0.585, 0.14, 0.28), (x, 0.31, m_top + 0.14), r=0.05,
                 puff={"-y": 0.04, "+y": 0.01, "+z": 0.01, "+x": 0.008, "-x": 0.008},
                 rot=(-rake, 0, 0), cuts=(2, 1, 2))
        parts["AccentCushion"].append(c.bm)
    # bolsters at the arms, sunk a little into the mattress
    for sx in (-1, 1):
        parts["AccentBolster"].append(s.rcyl(0.085, 0.56, (sx * 0.83, -0.06, m_top + 0.072), axis="Y", seg=18,
                                             r=0.035, bevel_seg=3))
    # the throw over the right end (Blender +X), falling over the front
    r_m = 0.045
    parts["AccentThrow"].append(throw(0.28, 0.78, 0.22, 0.4 - r_m - 0.005, m_top + 0.012 - r_m, r_m + 0.012 + 0.01,
                                      0.1, thick=0.01, seed=0.7))
    # baked only: the bolsters' buttons, the dowels through the legs
    extra = []
    for sx in (-1, 1):
        extra += shapebake.rivets([(sx * 0.83, -0.06 - 0.28 - 0.0003, m_top + 0.072)], "-Y", r=0.012, h=0.002)
        extra += shapebake.rivets([(sx * lx, yf - L / 2 - 0.0003, z) for z in (0.2, 0.28)], "-Y", r=0.005, h=0.001)
    shapebake.detail("daybed", extra, waves=0.0008, wavy=("AccentMattress", "AccentCushion", "AccentThrow"))
    return export("daybed", parts)


# --------------------------------------------------------------------------- the booth sofa

def _dense(pts, step):
    """A closed loop of points with its long straight runs cut every `step` metres (so a deformation bends them)."""
    out = []
    for a, b in zip(pts, pts[1:] + pts[:1]):
        n = max(1, int((b - a).length / step))
        out += [a.lerp(b, k / n) for k in range(n)]
    return out


def _rake(p, z0, z1, y_knee, y_front, z_front):
    """The wings' raked front: the top falls from z1 behind y_knee to z_front at y_front along an easy curve;
    everything between z0 and the top is scaled with it."""
    t = min(1.0, max(0.0, (y_knee - p.y) / (y_knee - y_front)))
    top = z1 - (z1 - z_front) * (t * t * (3 - 2 * t)) ** 0.85
    p = Vector(p)
    p.z = z0 + (p.z - z0) * (top - z0) / (z1 - z0)
    return p


def model_sofa_pod():
    """High-back acoustic booth sofa 1.8 x 0.9 x 1.4 (the footprint as before; its back to the wall at +Y). How such
    a booth is made (an office 'alcove' sofa): padded panels upholstered in a dark wool felt over a frame — a high back
    and two high wings whose front edge falls in a long curve to arm height, their edges rolled into bullnoses, each
    panel piped round its faces and along the back's top, the outside back two cloths sewn down the middle — lifted
    12 cm off the floor on a black steel plinth set 6 cm in (a dark reveal) with four slim legs; inside, in a lighter woven fabric, the
    back channel-quilted in six padded rolls leaning back, two loose crowned seat cushions on an upholstered base.

    What reads at 3–5 m: the dark high shell with its curved wing fronts and their welt lines, the light inside framed
    by it, the stack of channel rolls, the two seat cushions, the shadow band under it."""
    parts = {k: [] for k in ("Body", "AccentPiping", "AccentInner", "AccentLeg")}
    z0, z1 = 0.12, 1.4
    hx, hy = 0.892, 0.445
    wt = 0.09                                     # the wings' and back's padded thickness
    for sx in (-1, 1):
        # (the edges rolled round: a 4.4 cm roll on a 9 cm panel is a full bullnose)
        w = Soft((wt, 2 * hy, z1 - z0), (sx * (hx - wt / 2), 0.0, (z0 + z1) / 2), r=0.044,
                 puff={"+x": 0.008, "-x": 0.008, "-y": 0.004}, cuts=(1, 8, 4), seg=3)
        for v in w.bm.verts:
            v.co = _rake(v.co, z0, z1, 0.05, -hy, 0.86)
        s.groove(w.bm, "Z", 0.62, 0.012, 0.006)    # the same seam round the wing
        parts["Body"].append(w.bm)
        for face in ("+x", "-x"):                  # the piping round each face, along the raked top too
            pts, n = w.welt(face)
            pts = [_rake(p, z0, z1, 0.05, -hy, 0.86) for p in _dense(pts, 0.06)]
            parts["AccentPiping"].append(cord((pts, n), radius=0.006, sides=4))
    bk = Soft((2 * (hx - wt) + 0.04, 0.12, z1 - z0 - 0.01), (0.0, hy - 0.06, (z0 + z1) / 2 - 0.005), r=0.05,
              puff={"+y": 0.008, "+z": 0.004}, cuts=(5, 1, 4), seg=3)
    s.groove(bk.bm, "Z", 0.62, 0.012, 0.006)       # the outside back is two upholstered panels: the seam between them
    s.groove(bk.bm, "X", 0.0, 0.012, 0.006)        # and two cloths side by side, sewn down the middle
    parts["Body"].append(bk.bm)
    parts["AccentPiping"].append(cord(bk.welt("+y"), radius=0.006, sides=4))
    # piping along the back's top front edge too (its ends buried in the wings), so the top reads as a rolled lip
    lo_b, hi_b = bk.at(Vector((-bk.h.x + 0.01, -bk.h.y + bk.r * 0.3, bk.h.z - bk.r * 0.3))),         bk.at(Vector((bk.h.x - 0.01, -bk.h.y + bk.r * 0.3, bk.h.z - bk.r * 0.3)))
    parts["AccentPiping"].append(s.tube([tuple(lo_b), tuple(hi_b)], 0.006, res=0, segments_per=1))
    seam = [Vector((sx * 0.016, hy + 0.02, z)) for sx in (-1, 1) for z in (z0 + 0.05, z1 - 0.06)]
    # the seat base, upholstered in the inside's fabric, between the wings, into the back
    xi = hx - wt
    base = Soft((2 * xi + 0.02, 0.82, 0.18), (0.0, -0.03, z0 + 0.09), r=0.03, puff={"-y": 0.01}, cuts=(2, 1, 1), seg=2)
    parts["AccentInner"].append(base.bm)
    # two loose seat cushions: 13 cm, crowned, a welt round the top
    for k in (-1, 1):
        x0, x1 = (-xi - 0.003, 0.003) if k < 0 else (-0.003, xi + 0.003)
        c = Soft((x1 - x0, 0.64, 0.13), ((x0 + x1) / 2, -0.11, 0.3 + 0.065 - 0.005), r=0.035,
                 puff={"+z": 0.022, "-y": 0.026, "+x": 0.005, "-x": 0.005},
                 sag=(0.008, 0.0, -0.06, 0.25, 0.2), cuts=(4, 4, 1), seg=2)
        parts["AccentInner"].append(c.bm)
        parts["AccentPiping"].append(cord(c.welt("+z"), radius=0.006, sides=4))
    # the channel-quilted inside back: six padded rolls leaning back 9 degrees, each 1 cm into the next
    rake = 9 * DEG
    y_back = hy - 0.12                             # the back panel's front
    n, zb, zt = 5, 0.43, 1.33
    h = (zt - zb) / n + 0.012
    for k in range(n):
        zc = zb + (k + 0.5) * (zt - zb) / n
        yc = y_back - 0.045 + 0.006 - (zt - zc) * math.tan(rake)
        roll = Soft((2 * xi + 0.02, 0.09, h), (0.0, yc, zc), r=0.045, puff={"-y": 0.032, "+z": 0.004, "-z": 0.004},
                    rot=(-rake, 0, 0), cuts=(3, 0, 0), seg=2)
        parts["AccentInner"].append(roll.bm)
    # the base: a black steel plinth set 6 cm in under the shell (a dark reveal under the upholstery), on four slim
    # tapered legs with glides at its corners
    leg = parts["AccentLeg"]
    zp = 0.075
    leg.append(s.rbox((1.66, 0.76, z0 - zp + 0.005), (0.0, 0.0, (zp + z0 + 0.005) / 2), r=0.006, seg=2))
    for x in (-0.77, 0.77):
        for y in (-0.33, 0.33):
            leg.append(s.rcyl(0.014, zp - 0.004, (x, y, (zp - 0.004) / 2 + 0.006), seg=10, r=0.003, bevel_seg=1,
                              radius2=0.021))
            leg.append(s.rcyl(0.016, 0.008, (x, y, 0.004), seg=10, r=0.002, bevel_seg=1))
    # baked only: the back's centre seam stitched each side; the legs' welds under the plinth
    extra = stitches(bk.bm, [seam[0], seam[1]], Vector((0, -1, 0)), spacing=0.012, length=0.007, width=0.0016,
                     proud=0.0009)
    extra += stitches(bk.bm, [seam[2], seam[3]], Vector((0, -1, 0)), spacing=0.012, length=0.007, width=0.0016,
                      proud=0.0009)
    for x in (-0.77, 0.77):
        for y in (-0.33, 0.33):
            extra += shapebake.rivets([(x, y - 0.0215, zp - 0.006)], "-Y", r=0.005, h=0.0008)
    # (only the inside's cloth waves: the outside felt is pulled taut over its panels)
    shapebake.detail("sofa_pod", extra, waves=0.0006, wavy=("AccentInner",))
    return export("sofa_pod", parts)


MODELS = {
    "sleep_pod": model_sleep_pod,
    "bunk_bed": model_bunk_bed,
    "daybed": model_daybed,
    "sofa_pod": model_sofa_pod,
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
