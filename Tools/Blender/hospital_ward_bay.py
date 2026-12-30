"""One bed's bay of a hospital ward (skill designed-model): the wall unit behind the bed (ward_headwall), the cubicle curtain
drawn and pushed back (bed_curtain, bed_curtain_open), the patient's TV on its arm (ward_tv) and the patient's wardrobe
(ward_wardrobe).

How they are made. The wall unit is two things one over the other: a wall-protection panel of wood laminate boards between
two aluminium rails, and the service trunking, an extruded aluminium section with two shadow grooves and a coloured
insert, everything the bed needs let into its lower face. The curtain hangs from small gliders in an aluminium channel: a
band of net at the top (the sprinkler has to reach over it), a woven cloth under it, a turned and sewn hem. The TV is a
thin plastic slab with a thicker back on a folded two-link steel arm, its cable in a small trunking up to the ceiling. The
wardrobe is a laminate carcass on a dark recessed plinth, its doors edged at the meeting stiles with the house's colour.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_ward_bay.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx;
      SHAPEBAKE=ward_headwall,bed_curtain,bed_curtain_open,ward_tv,ward_wardrobe bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint, X mirrored in Unity. The wall pieces keep their real height with a flat back at the footprint's +Y; ceiling
pieces end at CEIL. Object names are material roles; AccentHouse… is the hospital's own colour and holds nothing else.
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Euler, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital import CEIL, l_track, path_at, polyline  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_theatre import beam  # noqa: E402
from hospital_ward import export  # noqa: E402
from office_seating import rrect, sweep  # noqa: E402
from rooms2_work import prism, revolve, rod  # noqa: E402

DEG = math.pi / 180


# --------------------------------------------------------------------------- the wall unit

def model_ward_headwall():
    """A bed bay's wall unit, a module 2.40 wide (x -1.2 .. +1.2) that butts into the next one: square ends, no caps.
    The wall is the plane y = +0.18, the trunking's face at 0.08, the lamp's head reaches -0.17.

    The real thing: two boards of 40 mm wood laminate between aluminium rails, 0.30 .. 1.30 (45 mm: it hides the chair
    rail), a dark joint in the middle; an aluminium strip from it up to the trunking; the trunking 0.26 high: an extrusion
    with two shadow grooves, between them the coloured insert, under it the band of outlets — oxygen with a flowmeter and
    its humidifier jar, air, vacuum, the nurse call's socket, two pairs of mains sockets, a data plate; a diffuser along
    its top; a reading lamp on a two-link arm; the call handset in its clip at the bed's head.

    The bed's middle is at Blender x = +0.45 (Unity -0.45), the locker at Blender -0.65 .. -0.05 (Unity 0.05 .. 0.65):
    under 1.0 m nothing stands out more than the panel.

    What reads at 5 m: the long coloured line between two bright bands over a warm wood panel, the jar hanging at the bed."""
    P = parts("Body", "AccentPanel", "TrimFrame", "AccentHouseStrip", "AccentSocket", "AccentDark", "AccentYellow",
              "TrimChrome", "AccentFlow", "AccentCord", "AccentHandset", "AccentCall", "AccentLamp", "AccentDiffuser", "AccentDarkJoint")
    L, W, f = 1.2, 0.18, 0.08
    Li = L - 0.0015                                          # (what lies on another part ends a hair short: no shared end plane)
    # ---- the protection panel: two boards, a dark joint, an aluminium rail over each long edge
    for a, b in ((-L, -0.003), (0.003, L)):
        add(P, "AccentPanel", s.rbox((b - a, 0.04, 0.97), ((a + b) / 2, W - 0.02, 0.8), r=0.0))
    add(P, "AccentDarkJoint", s.rbox((0.02, 0.03, 0.965), (0, W - 0.0165, 0.8), r=0.0))
    y0, y1 = W - 0.045, W - 0.002
    add(P, "TrimFrame", prism([(y1, 0.30), (y0 + 0.012, 0.30), (y0, 0.311), (y0, 0.334), (y0 + 0.008, 0.336), (y1, 0.336)], "X", -Li, Li))
    add(P, "TrimFrame", prism([(y1, 1.264), (y0 + 0.008, 1.264), (y0, 1.266), (y0, 1.289), (y0 + 0.012, 1.30), (y1, 1.30)], "X", -Li, Li))
    # ---- the strip up to the trunking, set back: the shadow line between the two
    add(P, "TrimFrame", s.rbox((2 * Li, 0.014, 0.08), (0, W - 0.01, 1.33), r=0.0))
    # ---- the trunking's section: the outlets' band, a groove, the insert's land, a groove, the upper band, its shoulder
    sec = [(W, 1.36), (f + 0.010, 1.36), (f + 0.003, 1.363), (f, 1.370), (f, 1.472), (f + 0.014, 1.472), (f + 0.014, 1.482),
           (f + 0.004, 1.482), (f + 0.004, 1.542), (f + 0.014, 1.542), (f + 0.014, 1.552), (f, 1.552), (f, 1.594),
           (f + 0.004, 1.606), (f + 0.014, 1.615), (f + 0.027, 1.62), (W, 1.62)]
    add(P, "Body", prism(sec, "X", -L, L))
    add(P, "AccentHouseStrip", s.rbox((2 * Li, 0.009, 0.055), (0, f + 0.0045, 1.512), r=0.0))
    add(P, "AccentDiffuser", prism([(f + 0.036, 1.61), (f + 0.036, 1.626), (f + 0.044, 1.632), (f + 0.07, 1.632), (f + 0.078, 1.626),
                                 (f + 0.078, 1.61)], "X", -Li, Li))
    zc = 1.421                                               # the outlets' middle
    # ---- the gas outlets: a coloured collar, a chromed socket, its dark mouth (oxygen white, air dark, vacuum yellow)
    xo = -0.44
    for x, role in ((xo, "AccentSocket"), (-0.29, "AccentDark"), (-0.14, "AccentYellow")):
        add(P, "TrimChrome", s.rbox((0.088, 0.008, 0.088), (x, f - 0.002, zc), r=0.003, seg=1))
        add(P, role, s.lathe([(0.0, 0.0), (0.036, 0.0), (0.034, 0.016), (0.0, 0.016)], seg=14, axis="-Y", loc=(x, f - 0.004, zc)))
        add(P, "TrimChrome", s.lathe([(0.0, 0.0), (0.022, 0.0), (0.019, 0.026), (0.0, 0.026)], seg=12, axis="-Y", loc=(x, f - 0.006, zc)))
        if role != "AccentSocket":
            add(P, "AccentDark", rod((x, f - 0.03, zc), (x, f - 0.0335, zc), 0.010, seg=8))
    # ---- the oxygen flowmeter: a probe, the chromed valve block with its knob, the clear tube over it, the jar under it
    yo = f - 0.066
    add(P, "TrimChrome", rod((xo, f - 0.02, zc), (xo, yo, zc), 0.011, seg=8), s.rbox((0.036, 0.036, 0.042), (xo, yo, zc), r=0.006, seg=1))
    add(P, "AccentSocket", rod((xo + 0.012, yo, zc), (xo + 0.048, yo, zc), 0.016, seg=8))
    add(P, "AccentFlow", rod((xo, yo, zc + 0.016), (xo, yo, zc + 0.135), 0.0145, seg=10))
    add(P, "TrimChrome", rod((xo, yo, zc + 0.13), (xo, yo, zc + 0.146), 0.017, seg=10), rod((xo, yo, zc - 0.016), (xo, yo, zc - 0.05), 0.009, seg=8))
    add(P, "AccentCall", s.rcyl(0.0155, 0.008, (xo, yo, zc + 0.06), seg=10, r=0.0))
    add(P, "AccentSocket", s.rcyl(0.036, 0.024, (xo, yo, zc - 0.056), seg=14, r=0.005, bevel_seg=1))
    add(P, "AccentFlow", s.lathe([(0.0, -0.165), (0.026, -0.165), (0.032, -0.158), (0.033, -0.064), (0.0, -0.064)], seg=14, loc=(xo, yo, zc)))
    add(P, "AccentSocket", rod((xo, yo - 0.026, zc - 0.056), (xo, yo - 0.056, zc - 0.062), 0.007, seg=6))
    # ---- the mains sockets, two pairs of plates, and the data plate
    for x in (-0.93, 0.93):
        add(P, "AccentSocket", s.rbox((0.17, 0.014, 0.084), (x, f - 0.003, zc), r=0.004, seg=1))
        for sx in (-1, 1):
            add(P, "AccentDark", rod((x + sx * 0.04, f - 0.006, zc), (x + sx * 0.04, f - 0.0115, zc), 0.0215, seg=14))
            add(P, "AccentSocket", rod((x + sx * 0.04, f - 0.0075, zc), (x + sx * 0.04, f - 0.0135, zc), 0.0195, seg=14))
            for dx in (-0.0085, 0.0085):                     # (the two pins' holes)
                add(P, "AccentDark", rod((x + sx * 0.04 + dx, f - 0.011, zc), (x + sx * 0.04 + dx, f - 0.0148, zc), 0.0034, seg=6))
    add(P, "AccentSocket", s.rbox((0.086, 0.014, 0.084), (0.76, f - 0.003, zc), r=0.004, seg=1))
    for sx in (-1, 1):
        add(P, "AccentDark", s.rbox((0.018, 0.006, 0.016), (0.76 + sx * 0.018, f - 0.009, zc - 0.006), r=0.0))
    # ---- the nurse call: its socket, the cord in a loop, the handset in a clip on the panel's rail between locker and bed
    xn, hx = 0.02, -0.055
    add(P, "AccentSocket", s.rbox((0.086, 0.014, 0.084), (xn, f - 0.003, zc), r=0.004, seg=1))
    add(P, "AccentDark", rod((xn, f - 0.006, zc), (xn, f - 0.028, zc), 0.013, seg=8))
    hy, hz = W - 0.045 - 0.026, 1.185
    add(P, "AccentCord", s.tube([(xn, f - 0.024, zc), (xn + 0.022, f - 0.034, zc - 0.07), (xn + 0.034, hy + 0.004, 1.2), (xn + 0.012, hy - 0.002, 1.06),
                                 (hx + 0.022, hy - 0.002, 1.04), (hx, hy, 1.075), (hx, hy, 1.12)], 0.0042, res=0, segments_per=4))
    add(P, "AccentSocket", s.rbox((0.05, 0.022, 0.05), (hx, W - 0.053, hz + 0.02), r=0.005, seg=1))
    add(P, "AccentHandset", s.rbox((0.05, 0.028, 0.16), (hx, hy, hz), r=0.011, seg=2, taper=(1.12, 1.0)))
    add(P, "AccentCall", rod((hx, hy - 0.012, hz + 0.044), (hx, hy - 0.0175, hz + 0.044), 0.0155, seg=12))
    for dz in (0.008, -0.018):
        add(P, "AccentDark", s.rbox((0.022, 0.005, 0.014), (hx, hy - 0.013, hz + dz), r=0.0))
    # ---- the reading lamp: a foot on the trunking's shoulder, two links, a round shade over the pillow
    e0, e1, e2 = Vector((0.80, 0.105, 1.685)), Vector((0.66, 0.0, 1.80)), Vector((0.47, -0.075, 1.775))
    add(P, "AccentLamp", s.rbox((0.075, 0.05, 0.03), (e0.x, 0.13, 1.63), r=0.006, seg=1))
    add(P, "TrimChrome", rod((e0.x, 0.115, 1.635), tuple(e0), 0.010, seg=8))
    add(P, "AccentLamp", beam(e0, e1, 0.022, 0.026, r=0.006, seg=1), beam(e1, e2, 0.022, 0.026, r=0.006, seg=1))
    for q in (e0, e1, e2):
        add(P, "AccentDark", rod(tuple(q - Vector((0, 0.019, 0))), tuple(q + Vector((0, 0.019, 0))), 0.019, seg=10))
    shade = s.lathe([(0.0, 0.0), (0.082, 0.0), (0.084, 0.008), (0.066, 0.038), (0.034, 0.056), (0.0, 0.06)], seg=18)
    face = s.lathe([(0.0, -0.003), (0.071, -0.003), (0.071, 0.004), (0.0, 0.004)], seg=18)
    grip = rod((0.078, 0, 0.006), (0.112, 0, 0.0), 0.006, seg=6)
    for b, role in ((shade, "AccentLamp"), (face, "AccentDiffuser"), (grip, "AccentDark")):
        s.place(b, rot=(14 * DEG, 0, 200 * DEG))
        add(P, role, s.place(b, (0.445, -0.092, 1.71)))
    extra = shapebake.rivets([(sx * x, y0 + 0.0002, z) for sx in (-1, 1) for x in (0.12, 0.6, 1.08) for z in (0.323, 1.278)], "-Y", r=0.005, h=0.0009)
    shapebake.detail("ward_headwall", extra, waves=0.0, wavy=())
    return export("ward_headwall", P)


# --------------------------------------------------------------------------- the cubicle curtain

ZT = 2.57                                                    # the track's middle
HEM, NET, TOP = 0.30, 2.09, 2.54                             # the cloth's bottom, the net's bottom, the net's top


class Fold:
    """One fold of a hanging cloth: its stretch of the track, its depth at the hooks, half way and at the hem, how far
    its crest wanders sideways on the way down."""

    def __init__(self, rnd, a, b, small):
        self.a, self.b = a, b
        self.deep = [rnd.uniform(0.6, 0.9), rnd.uniform(0.6, 1.0), rnd.uniform(0.5, 1.0)]
        if small:                                            # a shallow one: it opens out below, its neighbours take the cloth
            self.deep = [0.55, 0.3, 0.16]
        self.drift = [0.0, rnd.uniform(-0.55, 0.55), rnd.uniform(-1, 1)]

    @staticmethod
    def at(three, h):
        """The value at height h (0 the hem, 1 the hooks), eased between the three."""
        k = (1 - h) * 2
        i = min(1, int(k))
        f = k - i
        return three[i] + (three[i + 1] - three[i]) * f * f * (3 - 2 * f)


def folds(rnd, length, period, spread, tight=0.0, small=4):
    """The folds along a drawn length, no two alike, every `small`-th a shallow one; `tight`: how much of the end is
    pushed together (the edge somebody pulled at)."""
    widths = []
    while sum(widths) < length:
        w = period * (1 + spread * rnd.uniform(-1, 1))
        if tight and sum(widths) > length - tight:
            w *= 0.62
        widths.append(w)
    k = length / sum(widths)
    out, t = [], 0.0
    for i, w in enumerate(widths):
        out.append(Fold(rnd, t, t + w * k, i % small == small - 2 and i < len(widths) - 1))
        t += w * k
    return out


def hung(path, t0, fold, rows, depth, bulge, drift, per, fan=0.0):
    """A hanging cloth as a closed sheet: its plan a row of omega folds along the track, flatter at the hooks, their
    depth and place changing on the way down. rows: (z, thickness) from the bottom up. fan: how much longer the bunch is
    at the hem than at the hooks."""
    bm = bmesh.new()
    grid = []
    length = fold[-1].b
    for z, thick in rows:
        h = (z - HEM) / (TOP - HEM)
        line, dip = [], []
        for i, fo in enumerate(fold):
            nxt = fold[min(i + 1, len(fold) - 1)]
            d0, d1, s0, s1 = Fold.at(fo.deep, h), Fold.at(nxt.deep, h), Fold.at(fo.drift, h), Fold.at(nxt.drift, h)
            for k in range(per + (1 if i == len(fold) - 1 else 0)):
                u = k / per
                m = d0 + (d1 - d0) * max(0.0, u - 0.5)        # one fold's depth runs over into the next
                t = fo.a + (fo.b - fo.a) * (u - bulge * math.sin(4 * math.pi * u)) + drift * (s0 + (s1 - s0) * u)
                t *= 1 - fan * h ** 0.7
                c, tan = path_at(path, max(0.004, t0 + max(0.0, min(length, t))))
                n = Vector((tan.y, -tan.x))
                w = math.sin(2 * math.pi * u) * m + 0.22 * (1 - h) * math.sin(2 * math.pi * t / (length * 0.43) + 2.1 * h)
                line.append(c + n * (max(-1.0, min(1.0, w)) * depth))
                dip.append(math.sin(math.pi * u) ** 2)
        fr, bk = [], []
        for i, p in enumerate(line):
            q = (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized()
            o = Vector((q.y, -q.x)) * (thick / 2)
            zz = z
            if z < HEM + 0.06:
                zz += 0.007 * math.sin(i * 0.61) + 0.004 * math.sin(i * 0.17)      # (the hem does not hang dead level)
            elif z == TOP:
                zz -= 0.022 * dip[i]                          # (between two hooks the edge sags)
            fr.append(bm.verts.new((p.x + o.x, p.y + o.y, zz)))
            bk.append(bm.verts.new((p.x - o.x, p.y - o.y, zz)))
        grid.append((fr, bk))
    n = len(grid[0][0])
    for (f0, b0), (f1, b1) in zip(grid, grid[1:]):
        for i in range(n - 1):
            bm.faces.new((f0[i], f0[i + 1], f1[i + 1], f1[i]))
            bm.faces.new((b0[i + 1], b0[i], b1[i], b1[i + 1]))
        for i in (0, n - 1):
            bm.faces.new((f0[i], f1[i], b1[i], b0[i]))
    for f, b in (grid[0], grid[-1]):
        for i in range(n - 1):
            bm.faces.new((f[i], b[i], b[i + 1], f[i + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def curtain(name, length, period, spread, tight, bulge, drift, per, seed, fan=0.0):
    """Track, rods, gliders and the cloth drawn `length` along the track from its head end."""
    P = parts("AccentHouseCurtain", "TrimMesh", "Trim", "AccentGlider")
    plan = l_track(0.6, 1.16, -1.15, -0.4, n=6)
    path = polyline(plan)
    total = path[-1][1]
    # ---- the track: an aluminium channel, a stop at each end, two drop rods with a saddle and a ceiling plate
    add(P, "Trim", sweep([Vector((x, y, ZT)) for x, y in plan], (0, 0, 1), rrect(0.026, 0.03, 0.005, n=1)))
    add(P, "Trim", s.rbox((0.042, 0.03, 0.038), (0.6, 1.165, ZT), r=0.004, seg=1), s.rbox((0.03, 0.042, 0.038), (-0.405, -1.15, ZT), r=0.004, seg=1))
    for t in (0.75, total - 0.45):
        c, d = path_at(path, t)
        along = abs(d.x) > 0.5
        add(P, "Trim", s.rbox((0.06, 0.038, 0.034) if along else (0.038, 0.06, 0.034), (c.x, c.y, ZT + 0.004), r=0.004, seg=1),
            rod((c.x, c.y, ZT + 0.015), (c.x, c.y, CEIL - 0.004), 0.008, seg=8),
            s.rcyl(0.05, 0.03, (c.x, c.y, CEIL - 0.015), seg=16, r=0.006, bevel_seg=1))
    # ---- the cloth, the net over it, a glider at every fold
    rnd = random.Random(seed)
    fold = folds(rnd, length, period, spread, tight)
    depth, t0 = 0.045, 0.012
    # (the hem: a band turned up and sewn, thicker than the cloth; the step over it is the seam)
    rows = [(HEM, 0.009), (HEM + 0.05, 0.009), (HEM + 0.054, 0.005), (0.9, 0.005), (1.5, 0.005), (NET + 0.012, 0.005)]
    add(P, "AccentHouseCurtain", hung(path, t0, fold, rows, depth, bulge, drift, per, fan))
    add(P, "TrimMesh", hung(path, t0, fold, [(NET, 0.0024), (TOP, 0.0024)], depth, bulge, drift, per, fan))
    ends = [fo.a * (1 - fan) for fo in fold] + [fold[-1].b * (1 - fan)]
    for t in ends:
        c, d = path_at(path, t0 + min(max(t, 0.012), length * (1 - fan) - 0.004))
        yaw = math.atan2(d.y, d.x)
        add(P, "AccentGlider", s.rbox((0.012, 0.011, 0.04), (c.x, c.y, ZT - 0.03), r=0.0, rot=(0, 0, yaw)))
    shapebake.detail(name, [], waves=0.0, wavy=())
    return export(name, P, soft=("AccentHouseCurtain", "TrimMesh"))


def model_bed_curtain():
    """Privacy curtain round a bed (moved here from hospital.py; the track, footprint and heights as they were): an
    L-shaped track, 2.3 m along the bed on +x, round the corner, 1.0 m across the foot, on two drop rods; the curtain
    drawn from the head along the bed and a little way round the corner. Origin: the middle of the bed area; the open
    side is -x.

    What reads at 5 m: the deep uneven folds from the ceiling to the knee, the pale band of net over the coloured cloth."""
    return curtain("bed_curtain", 2.74, 0.158, 0.42, 0.4, 0.07, 0.038, 8, 11)


def model_bed_curtain_open():
    """The same curtain pushed together at the bed's head: a bunch 0.45 m long of tight deep folds, every glider in it,
    the rest of the track empty."""
    return curtain("bed_curtain_open", 0.45, 0.05, 0.42, 0.0, 0.05, 0.013, 10, 5, fan=0.2)


# --------------------------------------------------------------------------- the patient's TV

def model_ward_tv():
    """A 32-inch patient TV hung high on the wall: the screen's middle at 1.95, tilted 8 degrees down, 0.72 wide.

    The real thing: a thin dark plastic slab with a narrow bezel and a thicker lower half of its back; a steel wall plate,
    a two-link arm folded flat behind it, a tilting head; its cable hangs in a loop to a box at the foot of a small white
    trunking that runs up into the ceiling.

    What reads at 5 m: the slab leaning out of the wall, the gap behind it, the white line up to the ceiling."""
    import bpy
    P = parts("Body", "TrimArm", "AccentJoint", "AccentCable", "AccentTrunk")
    W = 0.15                                                 # the wall (PropFootprints: 0.15 behind the origin)
    zc, tilt = 1.95, 8 * DEG
    at = Vector((0, W - 0.222, zc))                          # the glass's middle
    rot = Euler((tilt, 0, 0), "XYZ").to_matrix()

    def hung_on(bms):
        for b in bms:
            bmesh.ops.rotate(b, cent=Vector((0, 0, 0)), matrix=rot, verts=b.verts)
            s.place(b, at)
        return bms
    w, h = 0.72, 0.428
    add(P, "Body", *hung_on([s.rbox((w, 0.03, h), (0, 0.015, 0), r=0.006, seg=2),
                             s.rbox((0.5, 0.04, 0.26), (0, 0.042, -0.05), r=0.014, seg=2)]))
    add(P, "TrimArm", *hung_on([s.rbox((0.13, 0.012, 0.13), (0, 0.066, 0), r=0.003, seg=1)]))
    gw, gh, gz = w - 0.022, h - 0.034, 0.006
    glass = hung_on([s.rbox((gw, 0.004, gh), (0, 0.0005, gz), r=0.0)])
    screen = s.part("EyeScreen", glass)
    uv, inv = screen.data.uv_layers.active.data, rot.transposed()
    for loop in screen.data.loops:                           # the picture's own rectangle: 0..1 over the face
        q = inv @ (screen.data.vertices[loop.vertex_index].co - at)
        uv[loop.index].uv = (q.x / gw + 0.5, (q.z - gz) / gh + 0.5)
    bpy.context.view_layer.update()
    # ---- the arm: the wall plate, two links folded over each other, their pins, the head
    add(P, "TrimArm", s.rbox((0.11, 0.01, 0.24), (0, W - 0.005, zc), r=0.003, seg=1), s.rbox((0.05, 0.05, 0.09), (0, W - 0.03, zc), r=0.004, seg=1))
    a, b, c = Vector((0, W - 0.052, zc)), Vector((0.27, W - 0.068, zc)), Vector((0, W - 0.115, zc))
    add(P, "TrimArm", beam(a, b, 0.024, 0.05, r=0.005, seg=1), beam(b, c, 0.024, 0.04, r=0.005, seg=1))
    for q, k in ((a, 0.1), (b, 0.066), (c, 0.09)):
        add(P, "AccentJoint", rod((q.x, q.y, q.z - k / 2), (q.x, q.y, q.z + k / 2), 0.018, seg=10))
    add(P, "TrimArm", s.rbox((0.04, 0.05, 0.06), (0, W - 0.137, zc), r=0.004, seg=1))
    # ---- the cable and its trunking up to the ceiling
    tx = 0.24
    add(P, "AccentTrunk", s.rbox((0.038, 0.022, CEIL - 1.84), (tx, W - 0.011, (CEIL + 1.84) / 2), r=0.003, seg=1),
        s.rbox((0.08, 0.034, 0.08), (tx, W - 0.0175, 1.82), r=0.005, seg=1))
    back = at + rot @ Vector((0.1, 0.05, -0.17))
    add(P, "AccentCable", s.tube([tuple(back), (0.11, W - 0.105, 1.715), (0.17, W - 0.07, 1.675), (0.23, W - 0.03, 1.715), (tx, W - 0.02, 1.79)],
                                 0.005, res=0, segments_per=4))
    shapebake.detail("ward_tv", [], waves=0.0, wavy=())
    return export("ward_tv", P)


# --------------------------------------------------------------------------- the patient's wardrobe

def model_ward_wardrobe():
    """Patient's wardrobe 0.90 x 0.55, 1.95 high.

    The real thing: a carcass of 18 mm pale laminate under a 25 mm top, on a dark plinth set 5 cm back; two overlay doors
    BodyDoorL0 (hinged at Blender +X, the furniture's own left) and BodyDoorR1 (at -X), each edged at its meeting stile
    with a band of the house's colour that wraps the door's edge; a long steel pull on each band, a cam lock under the right
    one; inside a hat shelf at 1.64, a steel hanging rail under it, the floor clear (Items.Storage: loot stands there).

    The riders are named ...Door0 / ...Door1 without L or R: StorageMath.Follows reads a number right after "Door".

    What reads at 5 m: a pale upright block with one coloured stripe down its middle, two long bright pulls on it, the
    dark notch of the plinth."""
    P = parts("Body", "AccentKick", "AccentBack", "TrimRail", "AccentHinge", "BodyDoorL0", "BodyDoorR1", "AccentHouseDoor0", "AccentHouseDoor1",
              "AccentHandleDoor0", "AccentHandleDoor1")
    W, y0, y1, H, pl = 0.88, -0.22, 0.27, 1.95, 0.09
    t = 0.018
    # ---- the carcass, its back, the top board, the plinth
    box = s.cupboard(-W / 2, W / 2, y0, y1, pl, H - 0.02, t=t, shelves=(1.64,), r=0.002)
    add(P, "AccentBack", box.pop(4))                         # (cupboard: two sides, top, bottom, the back, the shelves)
    add(P, "Body", *box)
    add(P, "Body", s.rbox((0.9, 0.518, 0.025), (0, 0.016, H - 0.0125), r=0.005, seg=2))
    add(P, "AccentKick", s.rbox((W - 0.03, y1 - y0 - 0.06, pl + 0.006), (0, (y0 + y1) / 2 + 0.024, (pl + 0.006) / 2), r=0.003, seg=1))
    # ---- the hanging rail in its sockets
    xi = W / 2 - t
    add(P, "TrimRail", s.rcyl(0.0125, 2 * xi + 0.006, (0, 0.02, 1.56), axis="X", seg=12, r=0.0))
    for sx in (-1, 1):
        add(P, "TrimRail", s.rcyl(0.024, 0.014, (sx * (xi - 0.005), 0.02, 1.56), axis="X", seg=12, r=0.003, bevel_seg=1))
        for z in (0.3, 1.0, 1.78):                           # the hinges' plates on the carcass
            add(P, "AccentHinge", s.rbox((0.012, 0.05, 0.03), (sx * (xi - 0.004), y0 + 0.035, z), r=0.002, seg=1))
    # ---- the doors, 20 mm, over the carcass's edges; the band round the meeting edge; the pulls
    face, back = y0 - 0.0215, y0 - 0.0015
    z0, z1, band = pl + 0.004, H - 0.031, 0.085
    for name, n, sx in (("BodyDoorL0", 0, 1), ("BodyDoorR1", 1, -1)):
        xa, xb = 0.004, W / 2 - 0.001
        add(P, name, s.rbox((xb - xa, 0.02, z1 - z0), (sx * (xa + xb) / 2, (face + back) / 2, (z0 + z1) / 2), r=0.004, seg=2))
        add(P, f"AccentHouseDoor{n}", s.rbox((band, 0.0225, z1 - z0 + 0.002), (sx * (xa - 0.0012 + band / 2), (face + back) / 2, (z0 + z1) / 2), r=0.004, seg=2))
        hx, zh, ln, fy = sx * 0.05, 1.08, 0.52, face - 0.00125
        pull = [s.rbox((0.022, 0.012, ln), (hx, fy - 0.026, zh), r=0.005, seg=2)]
        pull += [rod((hx, fy + 0.003, zh + k * (ln / 2 - 0.05)), (hx, fy - 0.024, zh + k * (ln / 2 - 0.05)), 0.007, seg=8) for k in (-1, 1)]
        if n == 1:
            pull.append(s.rcyl(0.013, 0.007, (hx, fy - 0.002, 0.74), axis="Y", seg=14, r=0.002, bevel_seg=1))
        add(P, f"AccentHandleDoor{n}", *pull)
    extra = shapebake.rivets([(sx * (W / 2 - 0.045), back - 0.0002, z) for sx in (-1, 1) for z in (0.3, 1.0, 1.78)], "Y", r=0.0175, h=0.0015)
    centre_footprint(P, extra)
    shapebake.detail("ward_wardrobe", extra, waves=0.0002, wavy=("Body",))
    return export("ward_wardrobe", P)


MODELS = {
    "ward_headwall": model_ward_headwall,
    "bed_curtain": model_bed_curtain,
    "bed_curtain_open": model_bed_curtain_open,
    "ward_tv": model_ward_tv,
    "ward_wardrobe": model_ward_wardrobe,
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
