"""What is seen in the hand all game long, modelled for it: the hacker's keyboard, the technician's screwdriver, the boots one finds to wear.

Run:  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/items/tools.py -- <root, e.g. Assets/_Game/Art/Models> [keyboard,screwdriver,boots,jumpboots]
      then items/bake.py with the same ids: a rewritten model has lost its worn maps' coordinates.

items_more.py's conventions: metres, the long side along X, lying on z = 0, centred; the names are material roles; the outer sizes are ItemCatalog's and the
baked grips', so they stay (keyboard 0.455 x 0.158 x 0.029, screwdriver 0.230 x 0.035 x 0.033, boots 0.30 x 0.25 x 0.22, on springs 0.31 x 0.26 x 0.29).

- The keyboard is an office board from the nineties: a wedge of thick plastic with wells its keys stand in, caps in rows of their own height and lean with dished tops, pale letters and
  greyer commands. Years on: one key gone (its switch shows), one borrowed from a black board, tape round a cracked corner.
- The screwdriver: a fluted handle with a hammer's steel cap in its butt, an anti-roll collar, a hexagon under it for a spanner, a flat blade ground many times.
- The boots are the very pair the people wear (Humans/human_base__boots, its maps read by looks.py's `mapped`), without the socks in them, their shafts a little taller; the crafted
  ones stand on springs between two painted plates."""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import items_more as m                                           # noqa: E402
import shapes as s                                               # noqa: E402
from items.keys import KEYBOARDS, U                              # noqa: E402

# --------------------------------------------------------------------------- the keyboard

CASE = [(-0.0715, 0.0030), (-0.0730, 0.0048), (-0.0730, 0.0120), (-0.0718, 0.0158), (-0.0690, 0.0182), (-0.0650, 0.0193),      # (y, z): the front lip,
        (0.0580, 0.0230), (0.0605, 0.0240), (0.0630, 0.0266), (0.0665, 0.0281), (0.0785, 0.0281), (0.0825, 0.0266), (0.0850, 0.0230),  # the deck, the back's hump,
        (0.0850, 0.0060), (0.0835, 0.0036), (0.0815, 0.0030)]                                                                     # the back, the floor
LONG = 0.2275                                                    # half its length
WELL = 0.0026                                                    # how deep the keys' wells are
MISSING, BORROWED = ("Pause", 0), ("N", 0)
GREY = {"Esc", "Tab", "Caps", "Shift", "Ctrl", "❖", "Alt", "Fn", "≡", "Enter", "←", "→", "↑", "↓", "Num", "/", "*", "–", "+", "PrtSc", "ScrLk", "Pause", "Ins", "Home", "PgUp", "Del",
        "End", "PgDn", "F5", "F6", "F7", "F8"}


def deck(y):
    return 0.0193 + (y + 0.065) / 0.123 * 0.0037


def prism(profile, xs):
    """A (y, z) outline drawn along X through (x, how far it is drawn in there)."""
    bm = bmesh.new()
    cy, cz = (sum(p[k] for p in profile) / len(profile) for k in (0, 1))
    half = [max(abs(p[k] - c) for p in profile) for k, c in ((0, cy), (1, cz))]
    rings = [[bm.verts.new((x, cy + (y - cy) * (1 - d / half[0]), cz + (z - cz) * (1 - d / half[1]))) for y, z in profile] for x, d in xs]
    n = len(profile)
    for a, b in zip(rings, rings[1:]):
        for k in range(n):
            bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def cap(x, y, w, d, foot, top, lean):
    """A keycap: a hollow pyramid's outside, `lean` its top's slope towards the back, the top dished along the finger."""
    bm = bmesh.new()

    def ring(a, b, r, z):
        pts = [(a, -b + r), (a, b - r), (a - r, b), (-a + r, b), (-a, b - r), (-a, -b + r), (-a + r, -b), (a - r, -b)]
        return [bm.verts.new((x + p, y + q, z(p, q))) for p, q in pts]
    a, b = w / 2 - 0.0009, d / 2 - 0.0009
    ta, tb = a - 0.0024, b - 0.0022
    face = lambda p, q: top + q * lean - 0.0006 * (1 - min(1.0, abs(p) / ta) ** 2)  # noqa: E731
    rings = [ring(a, b, 0.0008, lambda p, q: foot), ring(ta, tb, 0.0014, face), ring(ta * 0.62 if w < 0.03 else ta - 0.004, tb * 0.62, 0.0012, face)]
    for lo, up in zip(rings, rings[1:]):
        for k in range(8):
            bm.faces.new((lo[k], lo[(k + 1) % 8], up[(k + 1) % 8], up[k]))
    bm.faces.new(rings[-1])
    return bm


def keyboard():
    wide, y0, blocks = KEYBOARDS["keyboard"]
    x0 = -wide * U / 2
    case = prism(CASE, [(-LONG, 0.0034), (-LONG + 0.0010, 0.0012), (-LONG + 0.0034, 0.0), (LONG - 0.0034, 0.0), (LONG - 0.0010, 0.0012), (LONG, 0.0034)])
    height = {5.3: (0.0048, 0.16), 4: (0.0060, 0.15), 3: (0.0062, 0.09), 2: (0.0062, 0.03), 1: (0.0066, -0.03), 0: (0.0070, -0.07), 2.5: (0.0062, 0.05), 0.5: (0.0068, -0.05)}
    pale, grey, odd, wells = [], [], [], []
    for start, rows in blocks:
        for row, keys in rows.items():
            x, run = x0 + start * U, None
            y = y0 + row * U
            tall = 2.0 if row in (2.5, 0.5) else 1.0
            up, lean = height[row]
            for words, span in [*keys, (None, 0)]:
                if words is None:                                # a gap: the well before it is done
                    if run is not None:
                        wells.append((run, x, y - tall * U / 2, y + tall * U / 2))
                    run, x = None, x + span * U
                    continue
                run = x if run is None else run
                mid, foot, top = x + span * U / 2, deck(y) - WELL + 0.0008, min(deck(y) + up, 0.0282 - abs(lean) * 0.006)
                x += span * U
                if words == MISSING[0]:                          # its switch: a box with a cross on it
                    odd += [s.rbox((0.0125, 0.0125, 0.0030), (mid, y, deck(y) - WELL + 0.0013), r=0.0006, seg=1, taper=(0.86, 0.86)),
                            s.rbox((0.0040, 0.0013, 0.0040), (mid, y, deck(y) + 0.0010), r=0.0002, seg=1), s.rbox((0.0013, 0.0040, 0.0038), (mid, y, deck(y) + 0.0009), r=0.0002, seg=1)]
                    continue
                c = cap(mid, y, span * U, tall * U, foot, top, lean)
                (odd if words == BORROWED[0] else grey if words in GREY else pale).append(c)
    for a, b, lo, up in wells:                                   # each block's well, cut along the deck's slope
        e = 0.0004
        cut = prism([(lo - e, deck(lo) - WELL), (up + e, deck(up) - WELL), (up + e, 0.034), (lo - e, 0.034)], [(a - e, 0), (b + e, 0)])
        case = s.boolean(case, cut)
    feet = [s.rbox((0.040, 0.012, 0.0045), (x, 0.070, 0.00225), r=0.0015, seg=1) for x in (-0.18, 0.18)]
    feet += [s.rbox((0.022, 0.008, 0.0030), (x, -0.062, 0.0016), r=0.0008, seg=1) for x in (-0.18, 0.18)]
    vents = [s.rbox((0.0022, 0.0100, 0.0012), (-0.06 + k * 0.006, 0.0725, 0.0280), r=0.0004, seg=1) for k in range(12)]
    for v in vents:
        case = s.boolean(case, v)
    s.part("Body", [case, *feet])
    s.part("Accent", pale)
    s.part("Trim", grey)
    s.part("TrimOdd", odd)
    # the tape over the cracked corner: round the hump and under
    over = [(0.0560, 0.0229), (0.0605, 0.0240), (0.0630, 0.0266), (0.0665, 0.0281), (0.0785, 0.0281), (0.0825, 0.0266), (0.0850, 0.0230), (0.0850, 0.0060), (0.0835, 0.0036), (0.0780, 0.0030)]
    out = []
    for k, (y, z) in enumerate(over):                            # (0.45 mm off the case)
        a, b = over[max(0, k - 1)], over[min(len(over) - 1, k + 1)]
        t = math.hypot(b[0] - a[0], b[1] - a[1])
        out.append((y - (b[1] - a[1]) / t * 0.00045, z + (b[0] - a[0]) / t * 0.00045))
    inner = [(y + (y - p) * 0.9, z + (z - q) * 0.9) for (y, z), (p, q) in zip(over, out)]
    s.part("TrimTape", [prism(out + inner[::-1], [(-0.2120, 0), (-0.1680, 0)])])
    leds = [s.rcyl(0.0017, 0.0022, (x0 + (20 + k * 1.2) * U, y0 + 5.3 * U, deck(y0 + 5.3 * U) + 0.0003), seg=10, r=0.0005) for k in range(3)]
    s.part("EyeLed", leds)
    return m.export("item_keyboard_model")


# --------------------------------------------------------------------------- the screwdriver

def screwdriver():
    h, x0 = 0.0175, -0.115
    rings = [(0.0, 0.0), (0.0074, 0.0), (0.0100, 0.0005), (0.0128, 0.0020), (0.0148, 0.0042), (0.0164, 0.0080), (0.0172, 0.0120), (0.0175, 0.0165), (0.0174, 0.0230), (0.0171, 0.0310),
             (0.0168, 0.0400), (0.0166, 0.0490), (0.0168, 0.0580), (0.0170, 0.0650), (0.0168, 0.0700), (0.0160, 0.0740), (0.0144, 0.0775), (0.0128, 0.0800), (0.0120, 0.0830), (0.0124, 0.0855),
             (0.0146, 0.0872), (0.0152, 0.0885), (0.0152, 0.0925), (0.0146, 0.0938), (0.0118, 0.0952), (0.0102, 0.0980), (0.0096, 0.1030), (0.0090, 0.1042), (0.0, 0.1042)]
    handle = s.lathe(rings, seg=48, axis="X", loc=(x0, 0, h))
    for v in handle.verts:
        t, ang = v.co.x - x0, math.atan2(v.co.z - h, v.co.y)
        if 0.006 < t < 0.078:                                    # six flutes with round floors and firm lands between
            deep = max(0.0, math.cos(6 * ang + math.pi)) ** 0.8 * math.sin(math.pi * min(1.0, max(0.0, (t - 0.006) / 0.072))) ** 0.45
            k = 1 - 0.15 * deep
        elif 0.0868 < t < 0.0942:                                # the collar that keeps it from rolling: a hexagon
            k = math.cos(math.pi / 6) / math.cos((ang + math.pi / 6) % (math.pi / 3) - math.pi / 6) * 1.06
            k = min(1.0, k)
        else:
            continue
        v.co.y *= k
        v.co.z = h + (v.co.z - h) * k
    s.part("Body", [handle])
    strike = s.lathe([(0.0, -0.0004), (0.0062, -0.0004), (0.0070, 0.0002), (0.0070, 0.0030), (0.0, 0.0030)], seg=24, axis="X", loc=(x0 + 0.0004, 0, h))
    ferrule = s.lathe([(0.0, 0.1020), (0.0084, 0.1020), (0.0086, 0.1032), (0.0086, 0.1085), (0.0074, 0.1100), (0.0, 0.1100)], seg=28, axis="X", loc=(x0, 0, h))
    spanner = s.loft([(0.1090, 0.0052, 0.0052, 2.0), (0.1096, 0.0060, 0.0060, 2.0), (0.1168, 0.0060, 0.0060, 2.0), (0.1182, 0.0046, 0.0046, 2.0)], seg=6, axis="X", loc=(x0, 0, h))
    shaft = s.lathe([(0.0, 0.1170), (0.0034, 0.1170), (0.0034, 0.2115), (0.0036, 0.2135), (0.0, 0.2135)], seg=18, axis="X", loc=(x0, 0, h))
    tip = s.loft([(0.2130, 0.0035, 0.0035, 2.0), (0.2165, 0.0029, 0.0037, 2.6), (0.2215, 0.0016, 0.0038, 3.5), (0.2270, 0.0007, 0.0036, 5.0), (0.2285, 0.0005, 0.0035, 6.0)], seg=16, axis="X", loc=(x0, 0, h))
    s.part("Accent", [strike, ferrule, spanner, shaft, tip])
    return m.export("item_screwdriver_model")


# --------------------------------------------------------------------------- the boots

WORN = os.path.abspath(os.path.join("Assets", "_Game", "Art", "Models", "Humans", "human_base__boots.fbx"))
SOCK = 104                                                       # (triangles: how the sock is told from the boot in the joined file)


def worn_boot(side, turn, at, lift=0.0, length=0.300):
    """One of the people's boots (side 1 their left), its toe at +X, its middle at `at`, its sole `lift` over the floor: a mesh with the boots' own map coordinates."""
    bpy.ops.import_scene.fbx(filepath=WORN)
    new = [o for o in bpy.context.selected_objects]
    o = next(o for o in new if o.type == "MESH")
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.transform(o.matrix_world)
    for x in new:
        bpy.data.objects.remove(x)
    bm.verts.ensure_lookup_table()
    for v in bm.verts:
        v.tag = False
    drop = []
    at_once = {}                                                  # (split along the map's seams: what stands at one place is one piece)
    for v in bm.verts:
        at_once.setdefault(tuple(round(c, 5) for c in v.co), []).append(v)
    for v in bm.verts:
        if v.tag:
            continue
        piece, todo = [], [v]
        v.tag = True
        while todo:
            a = todo.pop()
            piece.append(a)
            for b in [e.other_vert(a) for e in a.link_edges] + at_once[tuple(round(c, 5) for c in a.co)]:
                if not b.tag:
                    b.tag = True
                    todo.append(b)
        if piece[0].co.x * side < 0 or len({f for a in piece for f in a.link_faces}) == SOCK:
            drop += piece
    bmesh.ops.delete(bm, geom=drop, context="VERTS")
    lo, hi = [Vector(f(v.co[k] for v in bm.verts) for k in range(3)) for f in (min, max)]
    k, tall = length / (hi.y - lo.y), (0.2195 - 0.055) / ((hi.z - lo.z) * length / (hi.y - lo.y) - 0.055)
    for v in bm.verts:                                            # (-y is forward there; the shaft over the foot drawn up to the height the game knows the boots by)
        x, y, z = v.co.x - (lo.x + hi.x) / 2, v.co.y - (lo.y + hi.y) / 2, (v.co.z - lo.z) * k
        v.co = (-y * k, x * k, z if z < 0.055 else 0.055 + (z - 0.055) * tall)
    bm.transform(Matrix.Translation((at[0], at[1], lift)) @ Matrix.Rotation(turn, 4, "Z"))
    return bm


def kept(name, bms):
    """Meshes joined as a part with the map coordinates and the shading they came with (shapes.part would lay new ones)."""
    whole = bmesh.new()
    for b in bms:
        me = bpy.data.meshes.new("t")
        b.to_mesh(me)
        whole.from_mesh(me)
        bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new(name)
    whole.to_mesh(me)
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


PAIR = ((1, math.radians(5), (0.0, -0.057)), (-1, math.radians(-7), (-0.004, 0.057)))   # (side, turn, middle): stood side by side, one a little askew


def unmended(filename):
    """items_more.export, the boots themselves left out of meshfix: cut along their map's seams they would be pulled apart there."""
    objs = m.bpy_objects()
    m._settle(objs)
    bpy.context.view_layer.update()
    rest = [o for o in objs if o.name != "Body"]
    if rest:
        m.meshfix.fix_objects(rest, floor=True, name=filename)
    s.export_fbx(os.path.join(m.g.out_dir, m.g.category(filename), filename + ".fbx"), objs)
    s.clear_scene()


def boots():
    kept("Body", [worn_boot(*b, length=0.292) for b in PAIR])
    unmended("item_boots_model")


def jumpboots():
    lift, upper, rubber, plates, springs = 0.068, [], [], [], []
    for side, turn, at in PAIR:
        upper.append(worn_boot(side, turn, at, lift, 0.292))
        def put(bms):
            for b in bms:
                b.transform(Matrix.Translation((at[0], at[1], 0)) @ Matrix.Rotation(turn, 4, "Z"))
            return bms
        plate = lambda z, n, grow=0.0: m.xloft([(-0.142 - grow, n, 0.040 + grow, 4.0, z), (-0.03, n, 0.044 + grow, 4.0, z), (0.06, n, 0.053 + grow, 4.0, z), (0.140 + grow, n, 0.036 + grow, 4.0, z)], seg=20, round_caps=0.010)
        plates += put([plate(0.0650, 0.0035), plate(0.0170, 0.0030)])
        rubber += put([plate(0.0085, 0.0060, 0.002)] + [s.rbox((0.012, 0.082, 0.006), (x, 0, 0.003), r=0.002, seg=1) for x in (-0.11, -0.075, 0.03, 0.065, 0.10)])
        for x in (-0.085, 0.072):
            springs += put([s.tube(m._helix(x, 0, 0.033, 0.0185, lift - 0.006, 3.5, 8), 0.0042, res=1, smooth=False), s.rcyl(0.0100, 0.046, (x, 0, 0.041), seg=16, r=0.0015, bevel_seg=1),
                            s.rcyl(0.0165, 0.007, (x, 0, 0.0585), seg=18, r=0.0015, bevel_seg=1), s.rcyl(0.0165, 0.007, (x, 0, 0.0225), seg=18, r=0.0015, bevel_seg=1)])
        plates += put([s.rbox((0.022, 0.098, 0.003), (-0.085, 0, lift + 0.001), r=0.001, seg=1)])
    kept("Body", upper)
    s.part("Accent", plates)
    s.part("AccentRubber", rubber)
    s.part("TrimSpring", springs)
    unmended("item_jumpboots_model")


TOOLS = dict(keyboard=keyboard, screwdriver=screwdriver, boots=boots, jumpboots=jumpboots)

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    m.g.out_dir = os.path.abspath(args[0])
    for tool in args[1].split(",") if len(args) > 1 else TOOLS:
        s.clear_scene()
        TOOLS[tool]()
