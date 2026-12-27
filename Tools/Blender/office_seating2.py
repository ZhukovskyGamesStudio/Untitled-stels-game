"""More seating modelled as the things they are: the swivel bar stool of a lounge, the conference-room chair (a sling
of padded leather stretched between two polished aluminium side ribs, the chair every boardroom has) and the 24/7
control-room operator chair (a heavy-duty chair for long shifts: thick moulded foam, a tall back on a full plastic
shell, an adjustable headrest on its own slider, big arm columns, 65 mm castors on a black nylon base).

The house language is that of office_seating.py (the task and the visitor's chair): what reads across a room is the
construction, not the cushions — the base against the floor, the dark gap between parts, the bright metal that holds
them, the welt seams round the upholstery.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/office_seating2.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=bar_stool,meeting_chair,operator_chair bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), the back at +Y, z up, origin on the floor in
the middle of the footprint. Object names are material roles: Body (the upholstery), Accent… (each other real material
its own part: AccentBase / AccentFrame metal, AccentShell plastic, AccentMech powder-coated steel, AccentCastor
plastic, AccentPad arm pads, AccentFoot rubber).
"""
import math
import os
import sys

import bmesh
from mathutils import Euler, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from office_seating import castor, circle, export, fillet, rrect, slab, smoothstep, sweep  # noqa: E402


# --------------------------------------------------------------------------- helpers

def resample(points, step=None, extra=()):
    """A polyline resampled every `step` metres (None: at its own points), plus the points at the arc lengths in
    `extra` (seams); returns (points, arc lengths)."""
    pts = [Vector(p) for p in points]
    acc = [0.0]
    for a, b in zip(pts, pts[1:]):
        acc.append(acc[-1] + (b - a).length)
    total = acc[-1]
    base = acc if step is None else [total * k / max(2, int(round(total / step))) for k in range(max(2, int(round(total / step))) + 1)]
    want = sorted(set([round(t, 5) for t in base] + [round(e, 5) for e in extra if 0 < e < total]))
    out, j = [], 0
    for t in want:
        while j < len(acc) - 2 and acc[j + 1] < t:
            j += 1
        f = (t - acc[j]) / max(1e-9, acc[j + 1] - acc[j])
        out.append(pts[j].lerp(pts[j + 1], f))
    return out, want


def at_z(points, z, side=(1, 0, 0)):
    """The point of a path (in a plane across `side`) at height z, and the path's normal there (the sweep's +v)."""
    pts = [Vector(p) for p in points]
    for a, b in zip(pts, pts[1:]):
        if (a.z - z) * (b.z - z) <= 0 and abs(b.z - a.z) > 1e-9:
            f = (z - a.z) / (b.z - a.z)
            t = (b - a).normalized()
            return a.lerp(b, f), Vector(side).cross(t).normalized()
    raise ValueError("no point at z %.3f" % z)


def at_y(points, y, side=(1, 0, 0)):
    pts = [Vector(p) for p in points]
    for a, b in zip(pts, pts[1:]):
        if (a.y - y) * (b.y - y) <= 0 and abs(b.y - a.y) > 1e-9:
            f = (y - a.y) / (b.y - a.y)
            t = (b - a).normalized()
            return a.lerp(b, f), Vector(side).cross(t).normalized()
    raise ValueError("no point at y %.3f" % y)


def sling_profile(w, t, sag, n=10, cap=3):
    """A sling's cross-section (u across, v through): a band w wide and t thick whose middle sags by `sag` towards -v
    (the leather gives between the ribs), its two edges rounded."""
    half, r = w / 2, t / 2
    edge = half - r

    def sg(u):
        return -sag * (1 - (u / half) ** 2)
    pts = [(edge - 2 * edge * k / n, r + sg(edge - 2 * edge * k / n)) for k in range(n + 1)]       # top, + to -
    for k in range(1, cap):
        a = math.pi / 2 + math.pi * k / cap
        pts.append((-edge + r * math.cos(a), sg(-edge) + r * math.sin(a)))
    pts += [(-edge + 2 * edge * k / n, -r + sg(-edge + 2 * edge * k / n)) for k in range(n + 1)]   # bottom, - to +
    for k in range(1, cap):
        a = -math.pi / 2 + math.pi * k / cap
        pts.append((edge + r * math.cos(a), sg(edge) + r * math.sin(a)))
    return pts


def ring_path(radius, z, seg):
    return [Vector((radius * math.cos(2 * math.pi * k / seg), radius * math.sin(2 * math.pi * k / seg), z)) for k in range(seg)]


def star_base(r_tip, hub_r, hub_h, z_hub, arm_prof, z_tip, socket_r):
    """A five-star base, one arm pointing forward: a hub, five swept arms tapering to their tips, a castor socket at each
    tip. Returns (meshes, angles)."""
    out = [s.rcyl(hub_r, hub_h, (0, 0, z_hub), seg=20, r=0.008, bevel_seg=2, radius2=hub_r * 0.78)]
    angles = []
    for k in range(5):
        a = -math.pi / 2 + k * 2 * math.pi / 5
        d = Vector((math.cos(a), math.sin(a), 0))
        path = [d * 0.02 + Vector((0, 0, z_hub + 0.003)), d * (r_tip * 0.52) + Vector((0, 0, z_hub - 0.001)),
                d * (r_tip - 0.004) + Vector((0, 0, z_tip))]
        out.append(sweep(path, Vector((0, 0, 1)).cross(d), arm_prof, scales=[(1, 1), (0.86, 0.86), (0.68, 0.74)]))
        out.append(s.rcyl(socket_r, 0.042, (d.x * r_tip, d.y * r_tip, z_tip - 0.004), seg=12, r=0.006, bevel_seg=1))
        angles.append(a)
    return out, angles


def big_castor(angle, r_tip, wheel_r=0.032):
    """A heavy twin-wheel castor (65 mm): the hood over two wheels on one axle, the stem up into the socket, trailing
    outwards — the castors of a chair that is sat in round the clock."""
    zs = 2 * wheel_r
    hood = [s.rbox((0.068, 0.052, 0.02), (0, 0.01, zs + 0.004), r=0.007, seg=1),
            s.rcyl(0.008, 0.034, (0, 0, zs + 0.022), seg=8, r=0.002, bevel_seg=1)]
    pair = s.rcyl(wheel_r, 0.062, (0, 0, 0), axis="X", seg=10, r=0.006, bevel_seg=1)
    s.groove(pair, "X", 0.0, 0.007, 0.01)
    wheels = [s.place(pair, (0, 0.014, wheel_r * math.cos(math.pi / 10)))]
    out = []
    rot = Euler((0, 0, angle - math.pi / 2), "XYZ")
    for bm in hood + wheels:
        bmesh.ops.rotate(bm, cent=Vector((0, 0, 0)), matrix=rot.to_matrix(), verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector((r_tip * math.cos(angle), r_tip * math.sin(angle), 0)), verts=bm.verts)
        out.append(bm)
    return out


# --------------------------------------------------------------------------- the bar stool

def model_bar_stool():
    """Swivel bar stool 0.4 across, seat at 0.76 (the footprint as before: 0.4 x 0.4), what stands along a bar
    counter. Real construction: a chromed steel base disc 0.39 across, dished up to the hub, on a black rubber ring;
    the gas-lift housing (a 60 mm chrome tube) and the gas spring's piston above it; a chrome foot ring 0.33 across
    (21 mm tube) clamped to the housing by a collar on three flat spokes; under the seat a steel swivel plate with the
    lift lever on the right; the seat — a round leatherette cushion 0.38 across, 9 cm thick, crowned, its top panel
    sewn to the border by a welt seam, a button in the middle — on a dark plastic pan. Reads from 4 m: the bright disc
    and ring against the floor, the thin bright column, the dark band of the pan under the fat red seat."""
    parts = {}
    metal = []
    # base disc (chrome): flat underside, a rolled rim, dished up to the hub
    metal.append(s.lathe([(0.0, 0.007), (0.188, 0.007), (0.195, 0.011), (0.197, 0.02), (0.193, 0.027), (0.17, 0.034),
                          (0.11, 0.045), (0.06, 0.056), (0.044, 0.064), (0.0, 0.064)], seg=28))
    parts["AccentFoot"] = [sweep(ring_path(0.17, 0.0055, 28), (0, 0, 1), rrect(0.012, 0.028, 0.004, n=1), closed=True)]
    # gas-lift housing with a lip at its top, the piston, the foot ring's clamp collar
    metal.append(s.rcyl(0.03, 0.46, (0, 0, 0.27), seg=16, r=0.003, bevel_seg=1))
    metal.append(s.rcyl(0.034, 0.018, (0, 0, 0.494), seg=16, r=0.004, bevel_seg=1))
    metal.append(s.rcyl(0.0145, 0.15, (0, 0, 0.57), seg=12, r=0.002, bevel_seg=1))
    metal.append(s.rcyl(0.04, 0.044, (0, 0, 0.33), seg=16, r=0.006, bevel_seg=1))
    # foot ring and its three flat spokes (one to the back, two to the front corners: feet rest at the front)
    metal.append(sweep(ring_path(0.165, 0.334, 28), (0, 0, 1), circle(0.0125, 8), closed=True))
    for k in range(3):
        a = math.pi / 2 + 2 * math.pi * k / 3
        metal.append(s.rbox((0.13, 0.022, 0.012), (0.1 * math.cos(a), 0.1 * math.sin(a), 0.332), r=0.003, seg=1, rot=(0, 0, a)))
    parts["AccentBase"] = metal

    # swivel plate (powder-coated steel), lever rod; its knob, the pan (dark plastic)
    mech = [s.rbox((0.16, 0.16, 0.014), (0, 0, 0.651), r=0.004, seg=1),
            s.rcyl(0.03, 0.03, (0, 0, 0.635), seg=16, r=0.004, bevel_seg=1),
            s.rbox((0.08, 0.01, 0.008), (0.105, -0.04, 0.648), r=0.003, seg=1)]
    parts["AccentMech"] = mech
    shell = [s.lathe([(0.0, 0.655), (0.168, 0.655), (0.176, 0.659), (0.179, 0.666), (0.179, 0.676), (0.0, 0.676)], seg=32),
             s.ball(0.012, (0.15, -0.04, 0.648), seg=10)]
    parts["AccentShell"] = shell

    # the seat cushion: border, welt seam at the top edge, crowned top panel
    seat = s.lathe([(0.0, 0.670), (0.165, 0.670), (0.18, 0.675), (0.189, 0.688), (0.191, 0.705), (0.19, 0.724),
                    (0.186, 0.737), (0.174, 0.748), (0.15, 0.758), (0.09, 0.766), (0.0, 0.768)], seg=32)
    s.groove(seat, "Z", 0.735, 0.0035, 0.0022)
    parts["Body"] = [seat]

    # baked detail: the button in the middle, the top panel's top-stitching, the swivel plate's screws
    det = shapebake.rivets([(0, 0, 0.7675)], axis="Z", r=0.012, h=0.002)
    det += shapebake.rivets([(0.165 * math.cos(2 * math.pi * k / 72), 0.165 * math.sin(2 * math.pi * k / 72), 0.7565)
                             for k in range(72)], axis="Z", r=0.0016, h=0.0006, seg=6)
    det += shapebake.rivets([(sx * 0.06, sy * 0.06, 0.644) for sx in (-1, 1) for sy in (-1, 1)], axis="-Z", r=0.005)
    shapebake.detail("bar_stool", det, waves=0.0)
    return export("bar_stool", parts)


# --------------------------------------------------------------------------- the conference-room chair

def model_meeting_chair():
    """Conference-room chair 0.56 x 0.56 x 1.02 (footprint 0.56 x 0.56, Blender y -0.27 … 0.29), the chair round every
    boardroom table. Real construction (the classic aluminium-rib chair): two polished cast-aluminium side ribs follow
    the profile of seat and back; between them one continuous sling of leather, 47 cm wide, stretched so it gives a
    little in the middle, padded in horizontal ribs welded across (the dark seams every 8 cm); a bent aluminium
    stretcher under the seat and a straight one behind the back join the ribs; the tilt-swivel housing under the seat
    stretcher; a polished five-star base on castors and a gas column; aluminium arms rising from the ribs with black
    pads. Reads from 4 m: the bright rib each side drawing the chair's profile, the dark ribbed sling, the bright star,
    the thin arms standing apart from the seat."""
    parts = {}
    # --- the sling's line (y, z) in the chair's middle plane: waterfall front, seat, the curve up into the back
    line = fillet([Vector((0, y, z)) for y, z in ((-0.236, 0.392), (-0.236, 0.452), (-0.17, 0.468), (0.075, 0.448),
                                                  (0.165, 0.468), (0.19, 0.6), (0.205, 0.72), (0.238, 0.88), (0.256, 0.995))],
                  0.07, n=4)
    acc = [0.0]
    for a, b in zip(line, line[1:]):
        acc.append(acc[-1] + (b - a).length)
    total = acc[-1]
    # seams every ~8 cm on the back and the seat (none in the front roll and in the bend into the back)
    seams = [0.13, 0.21, 0.29] + [total - 0.06 - 0.09 * k for k in range(5)]
    extra = []
    for sm in seams:
        extra += [sm - 0.006, sm, sm + 0.006]
    path, ts = resample(line, None, extra)

    def kv(t):
        if any(abs(t - sm) < 1e-4 for sm in seams):
            return 0.42
        if any(abs(t - sm) < 0.0065 for sm in seams):
            return 0.82
        return 1.04
    sw, st = 0.47, 0.03
    sling = sweep(path, (1, 0, 0), sling_profile(sw, st, 0.018, n=4, cap=2), scales=[(1.0, kv(t)) for t in ts])
    parts["Body"] = [sling]

    # --- the ribs: polished aluminium bars along both edges, standing proud of the sling, a little longer at the ends
    rib_line = [line[0] + (line[0] - line[1]).normalized() * 0.01] + line + [line[-1] + (line[-1] - line[-2]).normalized() * 0.012]
    rib_path = rib_line
    frame = []
    xr = 0.24
    rib_prof = [(u, v - 0.006) for u, v in rrect(0.022, 0.056, 0.007, n=1)]
    zr = [p.z for p in rib_path]
    taper = [(1.0, 1.0 - 0.3 * smoothstep(0.5, 1.0, z)) for z in zr]   # a flat extrusion, deepest at the seat
    for sx in (-1, 1):
        frame.append(sweep([p + Vector((sx * xr, 0, 0)) for p in rib_path], (1, 0, 0), rib_prof, scales=taper))
    # seat stretcher: a flat bar bent down between the ribs; back stretcher behind the back
    yc = 0.03
    cross = fillet([Vector((x, yc, z)) for x, z in ((-0.245, 0.43), (-0.17, 0.409), (0.17, 0.409), (0.245, 0.43))], 0.05, n=4)
    frame.append(sweep(cross, (0, 1, 0), rrect(0.05, 0.02, 0.006, n=2)))
    p, nrm = at_z(rib_path, 0.64)
    bc = p - nrm * 0.034
    frame.append(s.rbox((0.49, 0.02, 0.034), (0, bc.y, bc.z), r=0.007, seg=2))

    # --- arms: flat aluminium bars from the ribs' outside up and forward under black pads
    pads = []
    xa = 0.259
    for sx in (-1, 1):
        x = sx * xa
        pr, _ = at_y(rib_path, 0.05)
        arm = fillet([Vector((x, 0.05, pr.z - 0.01)), Vector((x, 0.065, 0.638)), Vector((x, -0.17, 0.642))], 0.05, n=5)
        frame.append(sweep(arm, (1, 0, 0), rrect(0.022, 0.016, 0.006, n=2)))
        pads.append(s.rbox((0.05, 0.25, 0.028), (x, -0.055, 0.658), r=0.012, seg=3))
    parts["AccentFrame"] = frame
    parts["AccentPad"] = pads

    # --- base: polished aluminium star, chrome column; castors; the tilt housing and the column's shroud (plastic)
    r_tip = 0.232
    base, angles = star_base(r_tip, 0.044, 0.058, 0.092, rrect(0.044, 0.032, 0.011, n=2), 0.075, 0.017)
    base.append(s.rcyl(0.0145, 0.1, (0, 0, 0.34), seg=20, r=0.002, bevel_seg=1))
    parts["AccentBase"] = base
    parts["AccentCastor"] = [b for a in angles for b in castor(a, r_tip)]
    shell = [s.lathe([(0.03, 0.115), (0.03, 0.19), (0.027, 0.194), (0.027, 0.25), (0.024, 0.254), (0.024, 0.3),
                      (0.017, 0.304)], seg=18),
             s.rbox((0.16, 0.2, 0.05), (0, 0.02, 0.379), r=0.012, seg=2),
             s.rbox((0.07, 0.012, 0.012), (0.11, -0.04, 0.372), r=0.004, seg=1),
             s.rbox((0.04, 0.028, 0.008), (0.155, -0.04, 0.368), r=0.003, seg=1, rot=(0, math.radians(-12), 0))]
    parts["AccentShell"] = shell

    # baked detail: the screws holding each rib to its stretchers, the arm's fixing to the rib
    det = []
    for sx, axis in ((-1, "-X"), (1, "X")):
        det += shapebake.rivets([(sx * (xr + 0.012), yc, 0.43), (sx * (xr + 0.012), bc.y, bc.z)], axis=axis, r=0.0045)
    shapebake.detail("meeting_chair", det, waves=0.0)
    return export("meeting_chair", parts)


# --------------------------------------------------------------------------- the operator chair

def model_operator_chair():
    """24/7 control-room operator chair 0.68 x 0.67 x 1.2 (footprint 0.68 x 0.67, Blender y -0.32 … 0.35), the chair a
    duty officer sits in through a twelve-hour shift. Real construction (intensive-use chair): a heavy black nylon
    five-star base 0.56 across on 65 mm twin-wheel castors; a gas column in a three-step shroud; a big synchro
    mechanism with two paddles on the right and a tension crank under the front; a deep moulded-foam seat 52 x 52 cm,
    10 cm thick, top at 0.505, with bolsters and a waterfall front, on its pan; a tall contoured back (52 x 48 cm, lumbar
    bulge, wings) set into a full plastic outer shell; a headrest cushion on its own shell carried by a flat steel bar
    sliding in a sleeve on the back of the shell; a broad steel spine; arm columns (an L of steel from under the pan in a
    plastic cover with the height button) under wide soft pads. Reads from 4 m: the tall dark back with the separate
    headrest over it, the big black star and castors, the arm columns, the welt seams round seat, back and headrest.
    Drawn below with the gas column up (seat top 0.56), then let down LOWERED on it to the height one types at: at a
    0.75 m console the sitter's thighs go under the top (0.71) and the arm pads with them."""
    LOWERED = 0.055
    parts = {}
    # --- base (black nylon), chrome column, castors
    r_tip = 0.278
    base, angles = star_base(r_tip, 0.056, 0.07, 0.11, rrect(0.06, 0.044, 0.014, n=2), 0.09, 0.023)
    parts["AccentBase"] = base
    parts["AccentCastor"] = [b for a in angles for b in big_castor(a, r_tip)]
    chrome = [s.rcyl(0.016, 0.1, (0, 0, 0.37), seg=20, r=0.002, bevel_seg=1)]

    shell = [s.lathe([(0.034, 0.135), (0.034, 0.215), (0.031, 0.219), (0.031, 0.275), (0.028, 0.279), (0.028, 0.325),
                      (0.02, 0.329)], seg=18)]
    # --- mechanism (powder-coated steel), two paddles, the tension crank
    mech = [s.rbox((0.24, 0.3, 0.065), (0, 0.01, 0.41), r=0.012, seg=2)]
    for y in (-0.06, 0.06):
        mech.append(s.rbox((0.1, 0.012, 0.012), (0.16, y, 0.405), r=0.004, seg=1))
        shell.append(s.rbox((0.05, 0.034, 0.01), (0.225, y, 0.4), r=0.004, seg=1, rot=(0, math.radians(-12), 0)))
    shell.append(s.rcyl(0.032, 0.045, (0, -0.155, 0.405), axis="Y", seg=20, r=0.008, bevel_seg=2))

    # --- seat: cushion on its pan
    sw, sd, st = 0.52, 0.52, 0.1
    sy, sz = -0.035, 0.51

    def seat_shape(co):
        u, v, top = co.x / (sw / 2), co.y / (sd / 2), (co.z + st / 2) / st
        dz = -0.012 * (1 - min(1, u * u)) * (1 - min(1, v * v)) * top          # dished where one sits
        dz += 0.016 * smoothstep(0.55, 0.95, abs(u)) * top                     # side bolsters
        dz -= 0.038 * smoothstep(-0.4, -1.0, v) * top                          # the waterfall front
        dz += 0.006 * smoothstep(0.5, 1.0, v) * top
        return Vector((co.x, co.y, co.z + dz)) + Vector((0, sy, sz))
    body = [slab((sw, sd, st), (4, 4, 0), seat_shape, r=0.034, seg=2, seam=("Z", 0.009, 0.0045))]
    shell.append(s.rbox((0.48, 0.47, 0.024), (0, sy + 0.005, 0.45), r=0.01, seg=2))

    # --- back: cushion in its outer shell, reclined 8°
    bw, bt, bh = 0.52, 0.075, 0.46
    recline = Euler((math.radians(-8), 0, 0), "XYZ").to_matrix()
    bc = Vector((0, 0.232, 0.825))

    def curve(co):
        dy = -0.05 * (co.x / 0.26) ** 2 - 0.032 * math.exp(-((co.z + 0.12) / 0.11) ** 2)
        return Vector((co.x * (1 - 0.07 * smoothstep(0.0, bh / 2, co.z)), co.y + dy, co.z))

    def to_world(co):
        return recline @ curve(co) + bc

    def back_shape(co):
        front = smoothstep(0.0, -bt / 2, co.y)
        pillow = 0.009 * (1 - min(1, (co.x / (bw / 2)) ** 2)) * (1 - min(1, (co.z / (bh / 2)) ** 2)) * front
        return to_world(Vector((co.x, co.y - pillow, co.z)))
    body.append(slab((bw, bt, bh), (3, 0, 4), back_shape, r=0.032, seg=2, seam=("Y", 0.009, 0.0045)))
    sh_y, sh_t = 0.045, 0.04

    def shell_shape(co):
        roll = 0.02 * smoothstep(0.75, 1.0, abs(co.x) / ((bw + 0.02) / 2)) * smoothstep(0.0, -sh_t / 2, co.y)
        bow = 0.012 * (co.x / (bw / 2)) ** 2                                     # the shell's back bows round
        return to_world(Vector((co.x, co.y + sh_y - roll + bow * smoothstep(0.0, sh_t / 2, co.y), co.z)))
    shell.append(slab((bw + 0.02, sh_t, bh + 0.02), (5, 0, 3), shell_shape, r=0.016, seg=2))

    # --- headrest: a cushion on its own small shell, 3 cm over the back, on a flat bar in a sleeve
    hw, ht, hh = 0.3, 0.075, 0.12
    hz = bh / 2 + 0.022 + hh / 2

    def head_shape(co):
        front = smoothstep(0.0, -ht / 2, co.y)
        pillow = 0.008 * (1 - min(1, (co.x / (hw / 2)) ** 2)) * (1 - min(1, (co.z / (hh / 2)) ** 2)) * front
        return to_world(Vector((co.x, co.y - pillow, co.z + hz)))
    body.append(slab((hw, ht, hh), (3, 0, 2), head_shape, r=0.03, seg=2, seam=("Y", 0.008, 0.004)))

    def head_shell(co):
        return to_world(Vector((co.x, co.y + 0.05, co.z + hz)))
    shell.append(slab((hw + 0.012, 0.03, hh + 0.012), (1, 0, 1), head_shell, r=0.012, seg=2))
    parts["Body"] = body

    y_bar = sh_y + sh_t / 2 + 0.007 - 0.003                  # the bar's centre: just behind the back shell, 3 mm into it
    bar = [to_world(Vector((0, y_bar, z))) for z in (bh / 2 - 0.13, bh / 2 - 0.02, hz)]
    mech.append(sweep(bar, (1, 0, 0), rrect(0.05, 0.014, 0.005, n=1)))
    sl = to_world(Vector((0, y_bar + 0.008, bh / 2 - 0.08)))
    shell.append(s.rbox((0.09, 0.032, 0.12), (sl.x, sl.y, sl.z), r=0.01, seg=2, rot=(math.radians(-8), 0, 0)))

    # the spine: a broad flat bar 80 x 14 mm from inside the mechanism, back under the seat, up behind the shell
    y_on = sh_y + sh_t / 2 + 0.007 - 0.003
    up = [to_world(Vector((0, y_on, z))) for z in (-0.3, -0.24, -0.18, -0.12, -0.07)]
    spine = fillet([Vector((0, 0.04, 0.415)), Vector((0, up[0].y - 0.01, 0.413))] + up, 0.05, n=4)
    mech.append(sweep(spine, (1, 0, 0), rrect(0.08, 0.014, 0.005, n=1)))

    # --- arms: an L of steel from under the pan, a plastic cover on its upright (with the height button), a wide pad
    pads = []
    xa = 0.295
    for sx in (-1, 1):
        x = sx * xa
        path = fillet([Vector((sx * 0.17, 0.0, 0.44)), Vector((x, 0.0, 0.44)), Vector((x, 0.0, 0.705))], 0.045, n=4)
        mech.append(sweep(path, (0, 1, 0), rrect(0.05, 0.022, 0.007, n=2)))
        shell.append(s.rbox((0.064, 0.08, 0.17), (x + sx * 0.004, 0.0, 0.6), r=0.016, seg=2))      # the column's cover
        shell.append(s.rbox((0.026, 0.016, 0.03), (x + sx * 0.004, -0.041, 0.655), r=0.005, seg=1))             # the height button
        shell.append(s.rbox((0.07, 0.19, 0.016), (x, -0.015, 0.71), r=0.006, seg=1))               # the pad's plate
        pads.append(s.rbox((0.09, 0.27, 0.036), (x, -0.02, 0.73), r=0.015, seg=3))
    parts["AccentMech"] = mech
    parts["AccentShell"] = shell
    parts["AccentPad"] = pads
    parts["AccentFrame"] = chrome

    # baked detail: screws holding the shell to the spine, the headrest sleeve's screws, the mechanism's bolts
    det = shapebake.rivets([to_world(Vector((sx * 0.025, y_on + 0.0072, z))) for sx in (-1, 1) for z in (-0.2, -0.12)],
                           axis="Y", r=0.0048)
    det += shapebake.rivets([to_world(Vector((sx * 0.032, y_bar + 0.0245, bh / 2 - 0.08))) for sx in (-1, 1)], axis="Y", r=0.004)
    for sx, axis in ((-1, "-X"), (1, "X")):
        det += shapebake.rivets([(sx * 0.1205, y, 0.41) for y in (-0.08, 0.1)], axis=axis, r=0.0055)
    for bm in det + [b for name, bms in parts.items() if name not in ("AccentBase", "AccentCastor") for b in bms]:
        bmesh.ops.translate(bm, vec=(0, 0, -LOWERED), verts=bm.verts)
    shapebake.detail("operator_chair", det, waves=0.0)
    return export("operator_chair", parts)


MODELS = {
    "bar_stool": model_bar_stool,
    "meeting_chair": model_meeting_chair,
    "operator_chair": model_operator_chair,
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
