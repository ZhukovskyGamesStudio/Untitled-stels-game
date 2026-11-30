"""Small standing things of offices and corridors, modelled as the things they are: an office waste bin and a bottled
water cooler.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/bins.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=trash_bin,water_cooler bakes their maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot). Object names are material roles: Body, Accent…, Eye (the cooler's bottle: the prefab's water).
"""
import math
import os
import random
import sys

import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor), then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms) for name, bms in parts.items()]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def revolve(profile, seg=40, wave=None):
    """A closed solid of revolution from a CLOSED profile loop [(r, z), …] (the last point joins the first): a hollow cup,
    a rolled rim, a ring — what shapes.lathe (an open profile capped by discs) cannot make. A point with r == 0 is a
    pole. wave(i, theta, r, z) -> (dr, dz) bends each point of the loop (folds of a bag, a sagging hem)."""
    bm = bmesh.new()
    rings = []
    for i, (r, z) in enumerate(profile):
        if r < 1e-6:
            rings.append([bm.verts.new((0.0, 0.0, z))])
            continue
        ring = []
        for k in range(seg):
            t = 2 * math.pi * k / seg
            dr, dz = wave(i, t, r, z) if wave else (0.0, 0.0)
            ring.append(bm.verts.new(((r + dr) * math.cos(t), (r + dr) * math.sin(t), z + dz)))
        rings.append(ring)
    n = len(rings)
    for i in range(n):
        lo, up = rings[i], rings[(i + 1) % n]
        if len(lo) == 1 and len(up) == 1:
            continue
        if len(lo) == 1:
            for k in range(seg):
                bm.faces.new((lo[0], up[k], up[(k + 1) % seg]))
        elif len(up) == 1:
            for k in range(seg):
                bm.faces.new((lo[k], lo[(k + 1) % seg], up[0]))
        else:
            for k in range(seg):
                bm.faces.new((lo[k], lo[(k + 1) % seg], up[(k + 1) % seg], up[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


# --------------------------------------------------------------------------- the waste bin

BIN_R0, BIN_R1, BIN_Z0, BIN_Z1 = 0.140, 0.172, 0.03, 0.43      # the shell's outside radius at its foot and at its rim
BIN_WALL = 0.006                                               # (the sheet is 0.6 mm; drawn thicker so the rim reads)
BEADS = (0.10, 0.29)                                           # the swaged stiffening beads round the shell
SEG = 32                                                       # (round the bin: the silhouette of a 0.35 m drum)
LINER_SEG = 48                                                 # (the bag: its creases need the finer ring)
STRETCH = 1.06                                                 # built 0.458 tall, stretched to 0.485 (a real 30 l office bin)


def bin_r(z):
    """The shell's outside radius at height z: a cone, wider at the top (the bins nest)."""
    return BIN_R0 + (BIN_R1 - BIN_R0) * (z - BIN_Z0) / (BIN_Z1 - BIN_Z0)


def model_trash_bin():
    """Office waste bin, 0.35 m across and 0.485 m tall (inside the footprint ±0.19, the old bin's size): a round shell
    of powder-coated sheet steel, tapered so the bins nest, with two swaged beads round it and a rolled rim; a black
    liner bag (a thin film) lines it and is folded down over the rim, its loose skirt gathered in uneven creases and
    drawn down to a point in two places where it is pulled tight; the
    shell stands in a black rubber foot ring that keeps it off the floor. What reads from across a room: the cone of
    the shell, the dark band of the bag at its top against the paint, the light lines of the beads, the dark foot."""
    # the shell: up the outside (the rolled foot, the beads), over the rolled rim, down the inside to its floor
    out = [(0.0, 0.012), (BIN_R0 - 0.016, 0.012), (BIN_R0 - 0.005, 0.015), (BIN_R0 - 0.0005, 0.024)]
    for z in (0.04, BEADS[0] - 0.009, BEADS[0], BEADS[0] + 0.009, BEADS[1] - 0.009, BEADS[1], BEADS[1] + 0.009, 0.425):
        bead = 0.004 if any(abs(z - b) < 0.001 for b in BEADS) else 0.0
        out.append((bin_r(z) + bead, z))
    rim = [(0.1775, 0.435), (0.1795, 0.443), (0.177, 0.4505), (0.1715, 0.4535), (0.1665, 0.4505), (0.1655, 0.442)]
    inside = [(bin_r(z) - BIN_WALL, z) for z in (0.43, 0.045)] + [(BIN_R0 - 0.02, 0.026), (0.0, 0.026)]
    body = [revolve(out + rim + inside, seg=SEG)]

    # the liner: a thin film, the two layers of its loop 1.2 mm apart (it only reads thin if its hem is). Its loop: up
    # the outside of the skirt, over the rim, down the inside of the shell to the bottom, then back up the bag's inner
    # face, over the rim and down the skirt's inner face
    hem, top = 0.376, 0.430
    skirt_out = [(bin_r(z) + 0.0078, z) for z in (hem, 0.392, 0.412, top)]
    # (the layer one sees — outside on the skirt, on top over the rim, innermost in the shell — first)
    over_out = [(0.1858, 0.439), (0.1862, 0.4500), (0.1765, 0.4575), (0.1625, 0.4548), (0.1585, 0.446)]
    down_out = [(bin_r(z) - BIN_WALL - 0.0045, z) for z in (0.43, 0.37, 0.08)] + [(BIN_R0 - 0.025, 0.0353), (0.0, 0.0353)]
    up_in = [(0.0, 0.034), (BIN_R0 - 0.025, 0.034)] + [(bin_r(z) - BIN_WALL - 0.0033, z) for z in (0.08, 0.37, 0.43)]
    # (the inner layer sits a hair into the rolled rim: the bag is pulled tight over it)
    over_in = [(0.1600, 0.4465), (0.1660, 0.4515), (0.1745, 0.4525), (0.1838, 0.4495), (0.1846, 0.439)]
    skirt_in = [(bin_r(z) + 0.0066, z) for z in (top, 0.412, 0.392, hem + 0.0008)]
    loop = skirt_out + over_out + down_out + up_in + over_in + skirt_in
    # which points of the loop hang loose: the skirt (outside the rim) and the top of the bag's inside
    n_skirt = len(skirt_out)
    first_in = len(skirt_out) + len(over_out) + len(down_out) + len(up_in) + len(over_in)

    # the folds of a bag gathered round a rim by hand: a dozen creases at uneven places, each its own width and depth,
    # and two points where the bag is pulled down tight (its corners, caught on the rim when it was put in)
    rnd = random.Random(31)
    creases = [(rnd.uniform(0, 2 * math.pi), rnd.uniform(0.35, 1.0), rnd.choice((8, 14, 24, 40))) for _ in range(13)]
    pulls = ((0.75, 0.030), (3.55, 0.022))                                       # (angle, how far down)

    def fold(t):
        """0…~1 round the bin: how far a crease stands out here."""
        return min(1.0, sum(a * max(0.0, math.cos(t - c)) ** p for c, a, p in creases))

    def pull(t):
        return sum(d * max(0.0, math.cos(t - c)) ** 36 for c, d in pulls)

    def wave(i, t, r, z):
        skirt = i < n_skirt or i >= first_in
        if skirt:
            loose = max(0.0, (top + 0.004 - z) / (top + 0.004 - hem))          # 0 at the rim, 1 at the hem
            p = pull(t)
            # a crease stands out and lifts the hem a little; at a pulled point the film is drawn down and flat
            dr = loose * (0.017 * fold(t) - 0.12 * p)
            dz = -loose ** 1.5 * (0.003 + 0.016 * (1.0 - fold(t + 0.13)) + p * 1.0) + loose * 0.005 * fold(t)
            return dr, dz
        if r < 0.17 and 0.30 < z < 0.448:                                       # the bag's inside, slack under the rim
            loose = min(1.0, (0.448 - z) / 0.06) * max(0.0, (z - 0.30) / 0.10)
            return -0.0055 * loose * fold(t + 1.7), 0.0
        return 0.0, 0.0

    liner = [revolve(loop, seg=LINER_SEG, wave=wave)]

    # the rubber foot ring the shell stands in: its lip wraps the rolled foot
    foot = [revolve([(BIN_R0 - 0.016, 0.0), (BIN_R0 + 0.001, 0.0), (BIN_R0 + 0.0035, 0.004), (BIN_R0 + 0.0035, 0.012),
                     (BIN_R0 + 0.0008, 0.0175), (BIN_R0 - 0.008, 0.026)], seg=SEG)]   # (its lip goes into the shell's rolled foot)
    for bm in body + liner + foot:
        s.place(bm, scale=(1.0, 1.0, STRETCH))

    # what only the baked maps show: the spot welds of the lap seam down the back, the screws of the maker's label
    welds = [(0.0, bin_r(z) + 0.0004, z * STRETCH) for z in [0.05 + 0.024 * k for k in range(13)] if not any(abs(z - b) < 0.012 for b in BEADS)]
    extra = shapebake.rivets(welds, "Y", r=0.0035, h=0.0007)
    extra.append(shapebake.plate((0.034, 0.05), (0.0, -bin_r(0.21) - 0.0002, 0.21 * STRETCH), axis="-Y", r=0.004, proud=0.0009))
    shapebake.detail("trash_bin", extra, waves=0.0004, wavy=("Body",))
    return export("trash_bin", {"Body": body, "AccentLiner": liner, "AccentFoot": foot})


# --------------------------------------------------------------------------- the water cooler

def model_water_cooler():
    """Bottled water cooler, a 19 l bottle on a cabinet 0.34 x 0.34 x 0.96 (inside the footprint: x ±0.18, front at
    -0.22, back at +0.18; the old cooler's height 1.46): a white ABS cabinet with soft vertical corners on a dark
    plinth set back 1.5 cm, a dispensing alcove moulded into the front with a red hot and a blue cold push tap, a dark
    drip tray with a grille that stands out of the alcove, a lower front panel standing a little proud, the bottle
    seat collar on the top; the blue polycarbonate bottle stands upside down in it, its neck in the collar, two
    stiffening ribs round it. What reads: the blue bottle over the white cabinet, the dark hollow of the alcove with two
    coloured taps in it, the tray's line under them, the dark plinth."""
    W, D, front = 0.34, 0.33, -0.170
    z0, z1 = 0.075, 0.96                                       # the cabinet over its plinth
    yc = front + D / 2
    cab = s.rbox((W, D, z1 - z0), (0, yc, (z0 + z1) / 2), r=0.032, seg=3)
    # the dispensing alcove: 0.22 wide, 0.27 tall, 9 cm deep, its corners rounded
    a0, a1, a_back = 0.585, 0.855, front + 0.09
    cut = s.rbox((0.22, 0.12, a1 - a0), (0, a_back - 0.06, (a0 + a1) / 2), r=0.03, seg=3)
    cab = s.boolean(cab, cut, "DIFFERENCE")
    s.bevel_edges(cab, 0.004, seg=1)
    body = [cab,
            s.rbox((0.27, 0.012, 0.40), (0, front - 0.003, 0.32), r=0.006, seg=2),        # the lower front panel (3 mm proud)
            s.rbox((0.29, 0.29, 0.018), (0, yc, z1 + 0.003), r=0.008, seg=3)]              # the moulded top deck, a step up (6 mm into the cabinet)
    # the taps on the alcove's back wall, each a round body, a paddle to push and a nozzle under it
    taps = {}
    for name, x in (("AccentTapHot", -0.055), ("AccentTapCold", 0.055)):
        y_tip = a_back - 0.05
        taps[name] = [s.rcyl(0.017, 0.055, (x, a_back - 0.0225, 0.775), axis="Y", seg=16, r=0.004, bevel_seg=1),
                      s.rbox((0.032, 0.012, 0.05), (x, y_tip - 0.004, 0.792), r=0.004, seg=2),            # the paddle
                      s.rcyl(0.007, 0.03, (x, y_tip + 0.014, 0.752), axis="Z", seg=10, r=0.002, bevel_seg=1)]  # the nozzle
    # the drip tray out of the alcove's floor, its grille of bars
    tray = [s.rbox((0.21, 0.10, 0.028), (0, front - 0.012, a0 + 0.008), r=0.006, seg=2)]
    tray += [s.rbox((0.182, 0.007, 0.008), (0, front - 0.052 + 0.0145 * k, a0 + 0.022), r=0.0025, seg=1) for k in range(6)]
    # the bottle seat on the top: a collar the neck goes into
    collar = [s.lathe([(0.088, z1 + 0.008), (0.088, z1 + 0.02), (0.08, z1 + 0.03), (0.045, z1 + 0.034), (0.045, z1 + 0.024)], seg=32,
                      loc=(0, yc, 0))]
    kick = [s.rbox((W - 0.06, D - 0.06, z0 + 0.006), (0, yc, (z0 + 0.006) / 2), r=0.02, seg=2)]          # (3 cm back: a toe-kick)
    # the bottle, upside down: the capped neck in the collar, the shoulder, the body with two ribs, the rounded base up
    # (0.29 m across and 0.49 m tall: a real 19 l bottle; the shoulder starts just over the collar)
    zb = z1 + 0.016
    prof = [(0.03, zb), (0.033, zb + 0.01), (0.03, zb + 0.022), (0.03, zb + 0.032), (0.062, zb + 0.048), (0.105, zb + 0.07),
            (0.135, zb + 0.10), (0.145, zb + 0.13), (0.145, zb + 0.20), (0.139, zb + 0.215), (0.145, zb + 0.23),
            (0.145, zb + 0.31), (0.139, zb + 0.325), (0.145, zb + 0.34), (0.145, zb + 0.42), (0.138, zb + 0.458),
            (0.115, zb + 0.48), (0.07, zb + 0.491), (0.0, zb + 0.494)]
    bottle = [s.lathe(prof, seg=32, loc=(0, yc, 0))]
    # what only the baked maps show: the four screws of the lower panel, the maker's label over the alcove
    extra = shapebake.rivets([(sx * 0.12, front - 0.0092, z) for sx in (-1, 1) for z in (0.14, 0.50)], "-Y", r=0.0045, h=0.001)
    extra.append(shapebake.plate((0.09, 0.028), (0, front - 0.0002, 0.905), axis="-Y", r=0.005, proud=0.001))
    shapebake.detail("water_cooler", extra, waves=0.0, wavy=("Body",))
    parts = {"Body": body, **taps, "AccentTray": tray, "AccentCollar": collar, "AccentKick": kick, "Eye": bottle}
    return export("water_cooler", parts)


MODELS = {
    "trash_bin": model_trash_bin,
    "water_cooler": model_water_cooler,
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
