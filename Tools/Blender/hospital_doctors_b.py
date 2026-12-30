"""Two doctors' rooms' own pieces modelled as the things they are made of (skill designed-model): the ear-nose-throat
patient chair (ent_chair) and treatment unit (ent_unit), and the paediatrician's changing and weighing table (baby_scale).

How they are made. The ENT chair is an upright examination chair, not a recliner: a heavy round floor plate, a hydraulic
pump housing with a foot pedal and a chromed ram, a square seat and a channel-stitched upright back in wipeable
leatherette on a bent steel spine, two padded armrests, a round headrest cushion on two rods in a clamp, a chromed
footrest ring round the column. The ENT unit is a white steel cabinet on a recessed plinth: one screwed-on service panel
with a louvre (nothing opens), a stainless worktop, the hand-pieces and suction tubes in a holder rail along its front
edge with their hoses hanging in loops, a rack of steel cups and glass bottles let into it, a raised back panel with a
vacuum gauge, valves and a small screen, a jointed arm with a round mirror lamp. The changing table is a powder-coated
tube frame with an open lower shelf, a tray top with raised padded rims, a changing pad on one half and the baby scale
on the other (a curved white shell on a flat base with a display), a height rule with two stops along the back edge.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_doctors_b.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=ent_chair,ent_unit,baby_scale bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material: white paint
on steel), Accent…/Trim… (another real material), Eye… (a lamp's or a screen's face). Nothing in these models opens.
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_theatre import beam  # noqa: E402
from hospital_ward import export  # noqa: E402
from office_seating import circle, fillet, rrect, slab, sweep  # noqa: E402
from rooms2_work import revolve, rod  # noqa: E402

DEG = math.pi / 180


# --------------------------------------------------------------------------- helpers

def turned(bms, rot, loc):
    """Rotate shapes built about the origin (Euler XYZ) and move them to loc."""
    for b in bms:
        s.place(b, rot=rot)
        s.place(b, loc)
    return bms


def cut(bm, axis, values):
    """Cut a mesh by planes across an axis (more points to push about)."""
    no = Vector((0, 0, 0))
    no["XYZ".index(axis)] = 1.0
    for v in values:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=no * v, plane_no=no)
    return bm


def ring_tube(r, wire, loc, seg=28, sides=8, a0=0.0, a1=2 * math.pi):
    """A bent round tube: a whole ring or an arc of it, round a vertical axis at loc."""
    return revolve([(r + u, v) for u, v in circle(wire, sides)], seg=seg, a0=a0, a1=a1, loc=loc)


def coiled(path, radius, wire, pitch, per_turn=6, sides=3):
    """A coiled hose along a smooth curve through `path`: a helix of a `sides`-cornered wire (its shading is smooth, so
    three corners read as round at this size)."""
    curve = smooth_line(path, 12)
    dist = [0.0]
    for a, b in zip(curve, curve[1:]):
        dist.append(dist[-1] + (b - a).length)
    steps = int(dist[-1] / pitch * per_turn)
    side = (curve[-1] - curve[0]).cross(Vector((0, 0, 1)))
    side = side.normalized() if side.length > 1e-4 else Vector((1, 0, 0))
    centre, out = [], []
    j = 0
    for k in range(steps + 1):
        d = dist[-1] * k / steps
        while j < len(dist) - 2 and dist[j + 1] < d:
            j += 1
        f = (d - dist[j]) / max(1e-9, dist[j + 1] - dist[j])
        t = (curve[j + 1] - curve[j]).normalized()
        n = side - t * side.dot(t)
        n.normalize()
        th = 2 * math.pi * k / per_turn
        grow = min(1.0, k / per_turn, (steps - k) / per_turn)  # the first and last turn run in to the hose's middle
        out.append(n * math.cos(th) + t.cross(n) * math.sin(th))
        centre.append(curve[j].lerp(curve[j + 1], f) + out[-1] * radius * grow)
    bm = bmesh.new()
    rings = []
    for k, c in enumerate(centre):
        t = (centre[min(k + 1, steps)] - centre[max(k - 1, 0)]).normalized()
        u = (out[k] - t * out[k].dot(t)).normalized()          # (the wire's flat side always outward: an even ribbed hose)
        v = t.cross(u)
        rings.append([bm.verts.new(c + (u * a + v * b)) for a, b in circle(wire, sides)])
    for a, b in zip(rings, rings[1:]):
        for i in range(sides):
            bm.faces.new((a[i], a[(i + 1) % sides], b[(i + 1) % sides], b[i]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def smooth_line(points, per=8):
    """A Catmull-Rom curve through the points."""
    p = [Vector(q) for q in points]
    p = [p[0] * 2 - p[1]] + p + [p[-1] * 2 - p[-2]]
    out = []
    for a, b, c, d in zip(p, p[1:], p[2:], p[3:]):
        for k in range(per):
            t = k / per
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [p[-2]]


# --------------------------------------------------------------------------- the ENT chair

def model_ent_chair():
    """Ear-nose-throat patient chair 0.65 x 0.83, 1.35 to the headrest's top, the seat at 0.56.

    The real thing: a round floor plate 0.60 across with a rolled edge; on it the pump housing with its foot pedal at the
    side, a sleeve and a chromed ram 13 cm thick; a square seat cushion with a welt on a white pan; an upright back (6
    degrees) stitched in four channels on a white shell, carried by a bent steel spine from under the seat; a grab bar
    behind it for the doctor to turn the chair; armrest pads at 0.76 on bent chromed supports; a round headrest cushion
    on two chromed rods in a clamp with a knob; a chromed footrest ring round the column, its front in a ribbed rubber.

    What reads at 5 m: the disc of the headrest on its two rods over the upright back, the ring and the round plate
    under a square seat: a barber's chair for a doctor."""
    P = parts("Body", "AccentUpholstery", "AccentSteel", "AccentRubber")
    extra = []
    # ---- the floor plate, the pump housing, sleeve and ram
    add(P, "AccentRubber", s.lathe([(0.0, 0.0), (0.285, 0.0), (0.285, 0.012), (0.0, 0.012)], seg=16))
    add(P, "Body", s.lathe([(0.0, 0.007), (0.298, 0.007), (0.302, 0.018), (0.296, 0.033), (0.28, 0.04), (0.18, 0.052),
                            (0.15, 0.07), (0.136, 0.168), (0.122, 0.184), (0.104, 0.187), (0.101, 0.33),
                            (0.092, 0.338), (0.0, 0.338)], seg=24))
    add(P, "AccentSteel", s.rcyl(0.078, 0.16, (0, 0, 0.38), seg=18, r=0.003, bevel_seg=1))
    add(P, "AccentRubber", s.lathe([(0.0, 0.33), (0.087, 0.33), (0.087, 0.349), (0.0, 0.349)], seg=16))
    # the pump pedal: a bent steel lever out of the housing, a rubber pad on it
    pd = Vector((math.cos(200 * DEG), math.sin(200 * DEG), 0))
    add(P, "AccentSteel", beam(pd * 0.12 + Vector((0, 0, 0.115)), pd * 0.25 + Vector((0, 0, 0.095)), 0.03, 0.012, r=0.004, seg=1))
    add(P, "AccentRubber", s.place(s.rbox((0.09, 0.07, 0.022), (0, 0, 0), r=0.008, seg=1, rot=(0, 0, 200 * DEG)),
                                   pd * 0.265 + Vector((0, 0, 0.099))))
    # ---- the footrest ring clamped to a collar round the sleeve at its back, two spokes to its front
    rc = Vector((0, -0.155, 0.215))
    add(P, "AccentSteel", ring_tube(0.27, 0.014, tuple(rc), seg=26, sides=6))
    add(P, "AccentSteel", s.lathe([(0.0, 0.196), (0.112, 0.196), (0.117, 0.201), (0.117, 0.229), (0.112, 0.234), (0.0, 0.234)], seg=16))
    for a in (-150, -30):
        q = rc + Vector((math.cos(a * DEG), math.sin(a * DEG), 0)) * 0.27
        add(P, "AccentSteel", rod(tuple(Vector((q.x, q.y, 0)).normalized() * 0.09 + Vector((0, 0, 0.215))), tuple(q), 0.009, seg=8))
    add(P, "AccentRubber", ring_tube(0.27, 0.021, tuple(rc), seg=8, sides=8, a0=-128 * DEG, a1=-52 * DEG))
    # ---- under the seat: a carriage with the turn lock's lever; the white pan
    add(P, "Body", s.rbox((0.24, 0.26, 0.05), (0, 0.0, 0.43), r=0.014, seg=1, taper=(1.12, 1.1)))
    add(P, "AccentSteel", rod((0.09, -0.06, 0.43), (0.24, -0.1, 0.425), 0.007, seg=8))
    add(P, "AccentRubber", rod((0.225, -0.096, 0.4255), (0.262, -0.1055, 0.4245), 0.013, seg=8))
    add(P, "Body", s.rbox((0.47, 0.45, 0.032), (0, -0.02, 0.462), r=0.01, seg=1))
    # ---- the seat: a square cushion, crowned, its front edge falling away, a welt round its side

    def seat_shape(v):
        if v.z > 0:                                          # (by its height over the welt: the welt itself stays straight)
            k = v.z / 0.0475
            v.z += k * 0.012 * max(0.0, 1 - (v.x / 0.25) ** 2) * max(0.0, 1 - (v.y / 0.24) ** 2)
            v.z -= k * 0.018 * max(0.0, (-v.y - 0.12) / 0.12) ** 2
        return v
    seat = slab((0.5, 0.48, 0.095), (2, 3, 0), seat_shape, r=0.032, seg=2, seam=("Z", 0.006, 0.004))
    add(P, "AccentUpholstery", s.place(seat, (0, -0.025, 0.512)))
    # ---- the back: four stitched channels, upright, on its shell; the spine, the grab bar
    lean, pivot = (-6 * DEG, 0, 0), (0, 0.215, 0.57)
    H, W, n = 0.475, 0.45, 4
    back = s.rbox((W, 0.075, H), (0, 0, 0), r=0.03, seg=2)
    lim = H / 2 - 0.032
    step = 2 * lim / n
    seams = [-lim + step * k for k in range(1, n)]
    cut(back, "Z", [z + d for z in seams for d in (-0.012, 0.0, 0.012)] + [-lim + step * (k + 0.5) for k in range(n)])
    cut(back, "X", [0.0])
    for v in back.verts:
        c = v.co
        near = min(abs(c.z - z) for z in seams)
        if c.y < 0.0:
            c.y += 0.014 * max(0.0, 1 - near / 0.014)                        # the stitched valley
            c.y -= 0.008 * min(1.0, near / (step / 2))                       # the channel's swell
            c.y += 0.012 * max(0.0, 1 - (c.x / 0.2) ** 2)                    # hollow for the shoulders
        k = max(0.0, (c.z - 0.06) / 0.18)                                     # the shoulders draw in
        c.x *= 1 - 0.07 * k * k
    back.normal_update()
    s.place(back, (0, 0, H / 2))
    shell = s.rbox((0.41, 0.026, 0.42), (0, 0.045, 0.235), r=0.01, seg=1)
    add(P, "AccentUpholstery", *turned([back], lean, pivot))
    add(P, "Body", *turned([shell], lean, pivot))
    extra += turned(shapebake.rivets([(sx * 0.17, 0.0582, z) for sx in (-1, 1) for z in (0.07, 0.4)], "Y", r=0.007, h=0.001), lean, pivot)
    spine = fillet([Vector((0, 0.08, 0.452)), Vector((0, 0.292, 0.452)), Vector((0, 0.33, 0.8))], 0.06, n=4)
    add(P, "AccentSteel", sweep(spine, (1, 0, 0), rrect(0.09, 0.016, 0.005, n=1)))
    # (its ends run into the shell)
    bar = fillet([Vector((-0.15, 0.05, 0.31)), Vector((-0.15, 0.115, 0.31)), Vector((0.15, 0.115, 0.31)), Vector((0.15, 0.05, 0.31))],
                 0.035, n=2)
    add(P, "AccentSteel", *turned([sweep(bar, (0, 0, 1), circle(0.011, 6))], lean, pivot))
    # ---- the headrest: a clamp on the shell's top, two rods, a round cushion with a welt and a white back plate
    hz = 0.695
    clamp = s.rbox((0.17, 0.034, 0.055), (0, 0.062, 0.4), r=0.009, seg=1)
    knob = s.rcyl(0.02, 0.03, (0, 0.092, 0.4), axis="Y", seg=10, r=0.005, bevel_seg=1)
    rods = [rod((sx * 0.055, 0.062, 0.33), (sx * 0.055, 0.062, hz + 0.03), 0.0115, seg=8) for sx in (-1, 1)]
    carrier = s.rbox((0.14, 0.03, 0.05), (0, 0.06, hz), r=0.008, seg=1)
    cushion = s.lathe([(0.0, -0.028), (0.085, -0.028), (0.099, -0.02), (0.106, -0.003), (0.102, 0.0), (0.106, 0.003),
                       (0.103, 0.026), (0.09, 0.042), (0.06, 0.046), (0.0, 0.04)], seg=20, axis="-Y", loc=(0, 0.012, hz))
    plate = s.rcyl(0.085, 0.014, (0, 0.043, hz), axis="Y", seg=16, r=0.004, bevel_seg=1)
    add(P, "Body", *turned([clamp, carrier, plate], lean, pivot))
    add(P, "AccentRubber", *turned([knob], lean, pivot))
    add(P, "AccentSteel", *turned(rods, lean, pivot))
    add(P, "AccentUpholstery", *turned([cushion], lean, pivot))
    # ---- the armrests: a bent flat steel from under the seat out and up, a pad on it
    for sx in (-1, 1):
        sup = fillet([Vector((sx * 0.1, 0.05, 0.452)), Vector((sx * 0.283, 0.05, 0.452)), Vector((sx * 0.283, 0.05, 0.73))], 0.05, n=3)
        add(P, "AccentSteel", sweep(sup, (0, 1, 0), rrect(0.056, 0.022, 0.007, n=1)))
        add(P, "Body", s.rbox((0.06, 0.27, 0.014), (sx * 0.283, -0.0, 0.727), r=0.005, seg=1))
        pad = s.rbox((0.08, 0.34, 0.046), (sx * 0.283, -0.01, 0.752), r=0.019, seg=2)
        add(P, "AccentUpholstery", pad)
    extra += shapebake.rivets([(0.24 * math.cos(a * DEG), 0.24 * math.sin(a * DEG), 0.0418) for a in range(45, 360, 90)],
                              "Z", r=0.01, h=0.0015)
    centre_footprint(P, extra)
    shapebake.detail("ent_chair", extra, waves=0.0, wavy=())
    return export("ent_chair", P, soft=("AccentUpholstery",))


# --------------------------------------------------------------------------- the ENT treatment unit

def steel_cup(x, y, z, r, h, seg=12):
    """An open steel instrument cup let into a rack at z (its foot is never seen): a turned wall, a hollow."""
    return revolve([(r * 0.88, 0.0), (r, h), (r - 0.005, h), (0.004, 0.035)],
                   seg=seg, loc=(x, y, z))


def model_ent_unit():
    """ENT treatment unit 1.0 x 0.55, the worktop at 0.86, the raised back panel to 1.22, the lamp's arm to 1.5; its back (+Y)
    to a wall or free.

    The real thing: a white painted steel cabinet on a dark plinth set 6 cm in; its front one service panel held by
    eight screws, a louvre low in it (the vacuum pump's air); a stainless worktop with a raised lip; along the front edge
    the holder rail with five instruments: three hand-pieces (air and water on coiled hoses, the light handle on a smooth one) and two bent
    steel suction tubes on smooth hoses, all hanging in loops before the panel; on the top a stepped steel rack with a
    row of cups and a row of glass bottles with steel lids let into it at the -X half; at the +X half the raised back
    panel (half the width: across the whole top it made the thing a cooker) with the vacuum gauge, two valves and the
    small screen; on its end a post with a two-link arm and the round mirror lamp (a polished dish, the
    lamp in its middle).

    What reads at 5 m: the row of loops hanging before a white block, the glitter of cups and bottles on the steel, the
    round mirror on its arm.

    Loot: the worktop's free end (+X), the top at 0.86, a clear 0.36 x 0.26 patch before the console."""
    P = parts("Body", "TrimTop", "AccentKick", "AccentLouvre", "AccentSteel", "AccentHolder", "AccentHandpiece", "AccentHose",
              "AccentGlass", "AccentAmber", "AccentDial", "AccentMark", "AccentJoint", "EyeScreen", "EyeLamp")
    extra = []
    W, top = 0.98, 0.86
    yf, yb = -0.175, 0.275                                   # the cabinet's front and back
    # ---- the cabinet, its plinth, the service panel with its screws and louvre
    add(P, "AccentKick", s.rbox((W - 0.1, yb - yf - 0.08, 0.1), (0, (yf + yb) / 2 + 0.01, 0.05), r=0.0, seg=1))
    add(P, "Body", s.rbox((W, yb - yf, top - 0.03 - 0.09), (0, (yf + yb) / 2, (0.09 + top - 0.03) / 2), r=0.016, seg=1))
    pw, pz0, pz1 = W - 0.09, 0.135, 0.755
    add(P, "Body", s.rbox((pw, 0.012, pz1 - pz0), (0, yf - 0.003, (pz0 + pz1) / 2), r=0.005, seg=1))
    screws = [(x, z) for x in (-pw / 2 + 0.032, 0.0, pw / 2 - 0.032) for z in (pz0 + 0.032, pz1 - 0.032)]
    screws += [(x, (pz0 + pz1) / 2) for x in (-pw / 2 + 0.032, pw / 2 - 0.032)]
    for x, z in screws:                                      # (hexagon heads)
        add(P, "AccentSteel", rod((x, yf - 0.005, z), (x, yf - 0.017, z), 0.0125, seg=6))
    lw, lz0 = 0.5, 0.2
    add(P, "AccentLouvre", s.rbox((lw, 0.004, 0.13), (0, yf - 0.0092, lz0 + 0.065), r=0.0, seg=1))
    for k in range(4):
        add(P, "Body", s.rbox((lw - 0.012, 0.018, 0.016), (0, yf - 0.013, lz0 + 0.02 + 0.03 * k), r=0.0, seg=1, rot=(-28 * DEG, 0, 0)))
    # ---- the worktop: 30 mm stainless with a rounded front
    ty0, ty1 = yf - 0.022, yb
    add(P, "TrimTop", s.rbox((1.0, ty1 - ty0, 0.032), (0, (ty0 + ty1) / 2, top - 0.016), r=0.007, seg=1))
    # ---- the console at the +X half: a raised white panel box, its shoulders rounded; the gauge, valves and screen
    ph, cw, ccx = 0.36, 0.47, 0.235
    py = 0.215
    add(P, "Body", s.rbox((cw, 0.1, ph), (ccx, py, top + ph / 2 - 0.004), r=0.026, seg=2))
    face = py - 0.05
    gx, gz = 0.365, top + 0.235
    add(P, "AccentSteel", s.lathe([(0.0, 0.0), (0.073, 0.0), (0.071, 0.028), (0.064, 0.034), (0.0, 0.034)], seg=18, axis="-Y", loc=(gx, face + 0.004, gz)))
    add(P, "AccentDial", rod((gx, face - 0.026, gz), (gx, face - 0.032, gz), 0.059, seg=18))
    for k in range(5):                                       # the dial's marks and its hand
        a = (225 - 67.5 * k) * DEG
        add(P, "AccentMark", s.rbox((0.014, 0.002, 0.005), (gx + 0.045 * math.cos(a), face - 0.0322, gz + 0.045 * math.sin(a)),
                                    r=0.0, rot=(0, -a, 0)))
    a = 150 * DEG
    add(P, "AccentMark", s.rbox((0.054, 0.002, 0.006), (gx + 0.015 * math.cos(a), face - 0.0335, gz + 0.015 * math.sin(a)), r=0.0, rot=(0, -a, 0)))
    for x in (0.325, 0.405):                                 # the two valves under the gauge
        add(P, "AccentHolder", rod((x, face + 0.004, top + 0.09), (x, face - 0.032, top + 0.09), 0.021, seg=8))
    sx0, sz0 = 0.145, top + 0.225                            # the screen in its dark bezel
    add(P, "AccentHolder", s.rbox((0.2, 0.022, 0.155), (sx0, face - 0.007, sz0), r=0.008, seg=1))
    add(P, "EyeScreen", s.rbox((0.166, 0.004, 0.12), (sx0, face - 0.0185, sz0), r=0.0, seg=1))
    # ---- the rack at the -X half: two steps of folded steel, cups in the back one, bottles in the front one
    rx0, rx1 = -0.465, -0.035
    rw, rc = rx1 - rx0, (rx0 + rx1) / 2
    add(P, "AccentSteel", s.rbox((rw, 0.11, 0.105), (rc, 0.2, top + 0.049), r=0.0),
        s.rbox((rw, 0.105, 0.065), (rc, 0.096, top + 0.029), r=0.005, seg=1))
    for k in range(5):
        add(P, "AccentSteel", steel_cup(rx0 + 0.047 + 0.084 * k, 0.2, top + 0.075, 0.036, 0.095, seg=8))
    for k in range(4):
        x, y, z = rx0 + 0.057 + 0.105 * k, 0.096, top + 0.03
        add(P, "AccentAmber" if k % 2 else "AccentGlass",
            s.lathe([(0.0, 0.0), (0.038, 0.0), (0.038, 0.08), (0.018, 0.104), (0.0, 0.104)], seg=9, loc=(x, y, z)))
        add(P, "AccentSteel", rod((x, y, z + 0.098), (x, y, z + 0.126), 0.023, seg=6))
    # ---- the holder rail along the front edge, five instruments, their hoses
    hy = ty0 - 0.014
    add(P, "AccentHolder", s.rbox((0.88, 0.034, 0.032), (0, hy + 0.002, top - 0.018), r=0.007, seg=1))
    d = Vector((0, -0.1, 0.995)).normalized()                # the instruments lean out a little
    tilt = Vector((0, 0, 1)).rotation_difference(d).to_matrix()
    for k, x in enumerate((-0.37, -0.195, -0.02, 0.155, 0.33)):
        suction = k in (1, 3)
        foot = Vector((x, hy - 0.012, top - 0.05))
        add(P, "AccentHolder", rod(tuple(foot + d * 0.016), tuple(foot + d * 0.052), 0.023, seg=8))
        if suction:                                          # a steel tube bent at its end, on a grip
            add(P, "AccentHandpiece", rod(tuple(foot - d * 0.012), tuple(foot + d * 0.1), 0.0135, seg=8))
            q = foot + d * 0.09
            add(P, "AccentSteel", s.tube([tuple(q), tuple(q + Vector((0, -0.006, 0.075))), tuple(q + Vector((0, -0.034, 0.13)))],
                                         0.006, res=0, segments_per=3))
        else:                                                # a hand-piece: a pale barrel, a steel nozzle bent forward
            b = s.lathe([(0.0, -0.012), (0.013, -0.012), (0.0165, 0.1), (0.021, 0.118), (0.017, 0.14), (0.0, 0.14)], seg=8)
            bmesh.ops.rotate(b, cent=Vector((0, 0, 0)), matrix=tilt, verts=b.verts)
            add(P, "AccentHandpiece", s.place(b, foot))
            q = foot + d * 0.132
            add(P, "AccentSteel", s.tube([tuple(q), tuple(q + d * 0.03), tuple(q + d * 0.034 + Vector((0, -0.036, 0.004)))], 0.0075,
                                         res=0, segments_per=2))
        # the hose: from the instrument's foot down in a loop and up to its outlet under the worktop; the two hand-pieces
        # of air and water on coiled ones, the rest smooth
        ex = x + 0.088
        sag = 0.155 if k in (0, 2) else 0.26
        end = Vector((ex, yf - 0.02, top - 0.066))
        path = [foot, foot + Vector((0.003, 0.0, -sag * 0.6)), Vector(((x + ex) / 2, foot.y + 0.006, top - 0.05 - sag)),
                Vector((ex - 0.003, foot.y + 0.012, top - 0.06 - sag * 0.6)), end]
        if k in (0, 2):
            add(P, "AccentHose", coiled(path, 0.0115, 0.007, 0.0215, per_turn=5, sides=3))
        else:
            add(P, "AccentHose", s.tube([tuple(q) for q in path], 0.0095, res=0, segments_per=3))
        add(P, "AccentHolder", rod((ex, yf + 0.003, top - 0.064), (ex, yf - 0.032, top - 0.064), 0.015, seg=6))
    # ---- the lamp: a post on the console's end, two links, the mirror dish with the lamp in its middle
    px, zj = 0.425, 1.36
    add(P, "AccentSteel", rod((px, py, top + ph - 0.02), (px, py, zj), 0.015, seg=8))
    add(P, "AccentJoint", rod((px, py, top + ph - 0.01), (px, py, top + ph + 0.016), 0.03, seg=8))
    e0, e1, e2 = Vector((px, py, zj)), Vector((0.4, 0.0, 1.475)), Vector((0.2, -0.085, 1.41))
    add(P, "Body", beam(e0, e1, 0.034, 0.026, r=0.008, seg=1), beam(e1, e2, 0.03, 0.024, r=0.008, seg=1))
    for q in (e0, e1, e2):
        add(P, "AccentJoint", rod(tuple(q - Vector((0.026, 0, 0))), tuple(q + Vector((0.026, 0, 0))), 0.026, seg=10))
    dish = revolve([(0.016, 0.0), (0.064, 0.011), (0.114, 0.036), (0.066, -0.002)], seg=20)
    s.place(dish, rot=(90 * DEG, 0, 0))                     # its hollow faces -Y
    lamp = s.lathe([(0.0, -0.004), (0.028, -0.004), (0.027, 0.016), (0.014, 0.028), (0.0, 0.028)], seg=10, axis="-Y")
    hood = s.lathe([(0.0, 0.0), (0.036, 0.0), (0.028, 0.05), (0.0, 0.05)], seg=10, axis="Y")
    neck = rod((0, 0.03, 0), (0, 0.075, 0.015), 0.01, seg=6)
    aim = (28 * DEG, 0, -14 * DEG)
    at = e2 + Vector((-0.02, -0.07, -0.03))
    add(P, "AccentSteel", *turned([dish, neck], aim, at))
    add(P, "EyeLamp", *turned([lamp], aim, at))
    add(P, "AccentJoint", *turned([hood], aim, at))

    centre_footprint(P, extra)
    shapebake.detail("ent_unit", extra, waves=0.0003, wavy=("Body",))
    return export("ent_unit", P, soft=("AccentHose",))


# --------------------------------------------------------------------------- the changing and weighing table

def shell_tray(a, b, lift, thick, nu=12, nv=8):
    """The scale's tray: a rounded oblong shell 2a x 2b (long in x), hollow like a cradle: its long sides swept up by
    `lift`, its ends by less, `thick` through; its lowest point at z = 0."""
    bm = bmesh.new()
    lo, up = [], []
    for i in range(nu + 1):
        cl, cu = [], []
        for j in range(nv + 1):
            u, v = math.sin((2 * i / nu - 1) * math.pi / 2), math.sin((2 * j / nv - 1) * math.pi / 2)
            x = a * u * math.sqrt(1 - 0.24 * v * v)          # (the square's corners drawn in: a rounded outline)
            y = b * v * math.sqrt(1 - 0.42 * u * u)
            z = lift * (abs(v) ** 2.3 * (1 - 0.5 * u ** 4) + 0.6 * u ** 4)
            cl.append(bm.verts.new((x, y, z)))
            cu.append(bm.verts.new((x * (1 - thick * 0.6 / a), y * (1 - thick * 0.6 / b), z + thick)))
        lo.append(cl)
        up.append(cu)
    for i in range(nu):
        for j in range(nv):
            bm.faces.new((lo[i][j], lo[i][j + 1], lo[i + 1][j + 1], lo[i + 1][j]))
            bm.faces.new((up[i][j], up[i + 1][j], up[i + 1][j + 1], up[i][j + 1]))
    rim = [(i, 0) for i in range(nu)] + [(nu, j) for j in range(nv)] + [(i, nv) for i in range(nu, 0, -1)] + [(0, j) for j in range(nv, 0, -1)]
    for (i0, j0), (i1, j1) in zip(rim, rim[1:] + rim[:1]):
        bm.faces.new((lo[i0][j0], lo[i1][j1], up[i1][j1], up[i0][j0]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def folded(w, d, h, loc, yaw=0.0):
    """A folded cloth: two soft layers with the crease between them open at the sides, its edges not quite straight."""
    bm = s.rbox((w, d, h), (0, 0, 0), r=h * 0.32, seg=1)
    s.groove(bm, "Z", 0.0, 0.006, 0.007)
    cut(bm, "X", [w * 0.04])
    for v in bm.verts:
        c = v.co
        c.y += 0.007 * math.sin(c.x * 19 + loc[2] * 90) * (1 if c.z > 0 else -0.7)
        c.x += 0.005 * math.sin(c.y * 17 + loc[2] * 60) * (1 if c.z > 0 else -0.6)
        if c.z > h * 0.3:
            c.z += 0.006 * max(0.0, 1 - (c.x / (w * 0.5)) ** 2)
    bm.normal_update()
    return s.place(bm, loc, (0, 0, yaw))


def model_baby_scale():
    """Paediatrician's changing and weighing table 1.0 x 0.65, the pad's top at 0.9, the rule's stops to ~1.1.

    The real thing: a frame of white powder-coated square tube 35 mm on rubber feet, rails under the top, an open lower
    shelf at 0.3 with a turned-up edge, folded cloths on it; the top a tray with raised padded rims at the back and both
    ends (a low one at the front), a wipeable changing pad on its -X half, a hard laminate deck on its +X half with the
    baby scale: a flat base with a tilted display on its front, a post, the curved white shell 0.54 long; along the back
    edge a height rule: an aluminium rail with marks, a fixed head stop and a sliding foot stop.

    What reads at 5 m: the white cradle of the scale on a padded table, the soft stacks of cloth on the open shelf under
    it, the rule with its two stops behind.

    Loot: the changing pad (top at ~0.9), a clear 0.36 x 0.4 patch at the -X end."""
    P = parts("Body", "AccentPad", "TrimDeck", "AccentScale", "AccentScaleBase", "EyeDisplay", "AccentRule", "AccentMark",
              "AccentStop", "AccentRubber", "AccentCloth", "AccentClothBlue")
    extra = []
    W, D = 1.0, 0.64
    lx, ly = W / 2 - 0.045, D / 2 - 0.045
    zt = 0.82                                                # the frame's top, the tray's underside
    # ---- the frame
    for sx in (-1, 1):
        for sy in (-1, 1):
            add(P, "Body", s.rbox((0.036, 0.036, zt - 0.02), (sx * lx, sy * ly, (zt + 0.03) / 2), r=0.008, seg=1, vertical_only=True))
            add(P, "AccentRubber", s.rcyl(0.026, 0.034, (sx * lx, sy * ly, 0.017), seg=8, r=0.005, bevel_seg=1))
        add(P, "Body", s.rbox((0.026, 2 * ly, 0.036), (sx * lx, 0, 0.27), r=0.006, seg=1),
            s.rbox((0.026, 2 * ly, 0.05), (sx * lx, 0, zt - 0.03), r=0.006, seg=1))
    for sy in (-1, 1):
        add(P, "Body", s.rbox((2 * lx, 0.026, 0.05), (0, sy * ly, zt - 0.03), r=0.006, seg=1),
            s.rbox((2 * lx, 0.026, 0.036), (0, sy * ly, 0.27), r=0.006, seg=1))
    # ---- the lower shelf: a sheet with its edge turned up, the cloths on it
    zs = 0.288
    add(P, "Body", s.rbox((2 * lx - 0.02, 2 * ly - 0.02, 0.014), (0, 0, zs - 0.007), r=0.004, seg=1))
    z = zs - 0.002
    for k, (h, yaw, name) in enumerate(((0.05, 0.02, "AccentCloth"), (0.046, -0.03, "AccentClothBlue"), (0.048, 0.01, "AccentCloth"),
                                        (0.042, 0.04, "AccentCloth"))):
        add(P, name, folded(0.34 - 0.01 * k, 0.38 - 0.012 * k, h, (-0.24, -0.02, z + h / 2), yaw))
        z += h - 0.004
    z = zs - 0.002
    for k, (h, yaw, name) in enumerate(((0.052, -0.02, "AccentClothBlue"), (0.05, 0.03, "AccentCloth"))):
        add(P, name, folded(0.36 - 0.02 * k, 0.4, h, (0.21, -0.01, z + h / 2), yaw))
        z += h - 0.004
    # ---- the top: a tray board, padded rims (back and ends high, front low), the pad and the deck
    add(P, "Body", s.rbox((W, D, 0.03), (0, 0, zt + 0.005), r=0.01, seg=2))
    zb = zt + 0.017
    rim_h, rim_t = 0.115, 0.05
    U = fillet([Vector((-W / 2 + rim_t / 2 + 0.002, -D / 2 + 0.03, 0)), Vector((-W / 2 + rim_t / 2 + 0.002, D / 2 - rim_t / 2 - 0.002, 0)),
                Vector((W / 2 - rim_t / 2 - 0.002, D / 2 - rim_t / 2 - 0.002, 0)), Vector((W / 2 - rim_t / 2 - 0.002, -D / 2 + 0.03, 0))],
               0.07, n=4)
    rim = sweep([p + Vector((0, 0, zb + rim_h / 2)) for p in U], (0, 0, 1), rrect(rim_h, rim_t, 0.022, n=2))
    add(P, "AccentPad", rim)
    add(P, "AccentPad", s.rbox((W - 0.02, 0.04, 0.075), (0, -D / 2 + 0.024, zb + 0.034), r=0.018, seg=2))
    split = -0.03
    ix, iy0, iy1 = W / 2 - rim_t, -D / 2 + 0.046, D / 2 - rim_t

    def soft_top(v):
        if v.z > 0:
            v.z += 0.01 * max(0.0, 1 - (v.x / 0.2) ** 2) * max(0.0, 1 - (v.y / 0.26) ** 2)
        return v
    pad = slab((split + ix, iy1 - iy0, 0.058), (2, 2, 0), soft_top, r=0.02, seg=2, seam=("Z", 0.005, 0.003))
    add(P, "AccentPad", s.place(pad, ((split - ix) / 2, (iy0 + iy1) / 2, zb + 0.027)))
    add(P, "TrimDeck", s.rbox((ix - split + 0.004, iy1 - iy0 + 0.004, 0.03), ((split + ix) / 2, (iy0 + iy1) / 2, zb + 0.012), r=0.005, seg=1))
    zd = zb + 0.027
    # ---- the baby scale: a flat base, its display on the front, the neck, the cradle
    cx, cy = 0.215, -0.02
    add(P, "AccentScaleBase", s.rbox((0.36, 0.3, 0.062), (cx, cy, zd + 0.036), r=0.018, seg=2, taper=(0.95, 0.94)))
    add(P, "AccentRubber", s.rbox((0.31, 0.25, 0.012), (cx, cy, zd + 0.003), r=0.0))   # its feet, as one dark line under it
    con = [s.rbox((0.2, 0.05, 0.06), (0, 0, 0), r=0.012, seg=2)]
    dis = [s.rbox((0.115, 0.004, 0.034), (-0.025, -0.0255, 0.003), r=0.0015, seg=1)]
    keys = [rod((0.055 + 0.024 * k, -0.023, 0.003), (0.055 + 0.024 * k, -0.029, 0.003), 0.009, seg=8) for k in range(2)]
    tilt, at = (-32 * DEG, 0, 0), (cx, cy - 0.15, zd + 0.042)
    add(P, "AccentScaleBase", *turned(con, tilt, at))
    add(P, "EyeDisplay", *turned(dis, tilt, at))
    add(P, "AccentStop", *turned(keys, tilt, at))
    add(P, "AccentScaleBase", s.rbox((0.16, 0.12, 0.035), (cx, cy, zd + 0.077), r=0.01, seg=1))
    tray = shell_tray(0.275, 0.155, 0.075, 0.009, nu=14, nv=8)
    add(P, "AccentScale", s.place(tray, (cx, cy, zd + 0.088)))
    # ---- the height rule along the back edge: a rail on two brackets, marks, the head stop and the sliding foot stop
    ry, rz = D / 2 - 0.016, zb + rim_h + 0.03
    add(P, "AccentRule", s.rbox((W - 0.04, 0.012, 0.055), (0, ry, rz), r=0.003, seg=1))
    for x in (-0.36, 0.36):
        add(P, "Body", s.rbox((0.04, 0.014, 0.14), (x, ry + 0.01, rz - 0.045), r=0.004, seg=1))
    for k in range(25):
        x = -0.456 + 0.038 * k
        big = k % 5 == 0
        add(P, "AccentMark", s.rbox((0.0035 if not big else 0.005, 0.002, 0.034 if big else 0.02),
                                    (x, ry - 0.0062, rz + 0.026 - (0.018 if big else 0.011)), r=0.0))
    for x in (-0.47, 0.02):
        add(P, "AccentStop", s.rbox((0.02, 0.1, 0.12), (x, ry - 0.04, rz + 0.035), r=0.006, seg=1))
    centre_footprint(P, extra)
    shapebake.detail("baby_scale", extra, waves=0.0, wavy=())
    return export("baby_scale", P, soft=("AccentPad", "AccentCloth", "AccentClothBlue", "AccentScale"))


MODELS = {
    "ent_chair": model_ent_chair,
    "ent_unit": model_ent_unit,
    "baby_scale": model_baby_scale,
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
