"""The specialists' own machines, one per doctor's room, modelled as the things they are made of (skill designed-model):
the cardiologist's ECG recorder on its trolley (ecg_cart), the ultrasound scanner (ultrasound_machine) and the
dermatologist's magnifying lamp (magnifier_lamp). Each has to say whose room it is from the door.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_doctors_a.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=ecg_cart,ultrasound_machine,magnifier_lamp bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material), Accent… /
Trim… (another real material), Eye… (a screen, a lamp). Nothing in these models opens, nothing can be taken; no text.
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
from hospital_eye_exam import turned  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_theatre import beam  # noqa: E402
from hospital_ward import export  # noqa: E402
from office_seating import fillet, rrect, sweep  # noqa: E402
from rooms2_work import prism, revolve, rod  # noqa: E402

DEG = math.pi / 180


def wheel(P, x, y, r, z_top, heading=0.0, w=0.022):
    """A twin-wheel equipment castor under a leg whose underside is at z_top: two dark tyres with pale hubs either side of
    a moulded hood, the swivel stem up into the leg. heading: which way it trails (radians about z, 0 = toward +Y)."""
    tyre, hub, hood = [], [], []
    for sx in (-1, 1):
        tyre.append(rod((sx * w * 0.32, r * 0.35, r), (sx * w * 1.12, r * 0.35, r), r, seg=12))
    hub.append(rod((-w * 1.24, r * 0.35, r), (w * 1.24, r * 0.35, r), r * 0.58, seg=8))
    hood.append(s.rbox((w * 0.9, r * 1.7, r * 0.9), (0, r * 0.2, r * 1.62), r=0.0, taper=(0.85, 0.7)))
    stem0 = r * 1.9
    if z_top - stem0 > 0.002:
        hood.append(rod((0, 0, stem0), (0, 0, z_top + 0.006), 0.011, seg=6))
    for name, bms in (("AccentRubber", tyre), ("AccentHub", hub), ("AccentPlastic", hood)):
        add(P, name, *turned(bms, (0, 0, heading), (x, y, 0)))


def bent(points, radius, n=4):
    """Points of a path with its corners rounded (for a tube with smooth=False: a bent bar)."""
    return [tuple(p) for p in fillet([Vector(p) for p in points], radius, n=n)]


def bar(points, r, bend=0.03, n=3, res=1):
    """A bent round bar (a handle, a pole)."""
    return s.tube(bent(points, bend, n), r, res=res, smooth=False)


# --------------------------------------------------------------------------- the ECG cart

def along(path, d):
    """The point at arc length d of a polyline and its outward normal (the side the paper's printed face looks to)."""
    for a, b in zip(path, path[1:]):
        step = (b - a).length
        if d <= step:
            t = (b - a) / step
            return a + t * d, Vector((0, t.z, -t.y))
        d -= step
    t = (path[-1] - path[-2]).normalized()
    return path[-1], Vector((0, t.z, -t.y))


def trace(path, x0, beats, start, step, amp, w=0.0013):
    """One lead's printed line along the paper: `beats` heartbeats (a small P bump, the tall QRS spike, a round T wave)
    as a thin ribbon lying in the sheet's outer face."""
    beat = ((0.0, 0.0), (0.2, 0.12), (0.3, 0.0), (0.38, -0.08), (0.43, 1.0), (0.48, -0.28), (0.54, 0.0), (0.74, 0.24),
            (0.86, 0.0))
    pts = [(start + (k + t) * step, x0 + a * amp) for k in range(beats) for t, a in beat]
    pts.append((start + beats * step, x0))
    bm = bmesh.new()
    rings = []
    for i, (d, x) in enumerate(pts):
        a, b = pts[max(i - 1, 0)], pts[min(i + 1, len(pts) - 1)]
        dd, dx = b[0] - a[0], b[1] - a[1]
        m = math.hypot(dd, dx)
        sd, sx = -dx / m * w, dd / m * w                       # across the line, in the sheet
        ring = []
        for sign, lift in ((1, 0.0017), (-1, 0.0017), (0, 0.0001)):
            p, nrm = along(path, d + sign * sd)
            ring.append(bm.verts.new(p + nrm * lift + Vector((x + sign * sx, 0, 0))))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for k in range(3):
            bm.faces.new((a[k], a[(k + 1) % 3], b[(k + 1) % 3], b[k]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def wire_basket(P, name, y0, y1, w, z0, h, wire=0.0032):
    """An open wire basket (w wide, y0..y1 deep, its floor at z0): a thicker rim, one belt, uprights bent into the floor
    wires, round-cornered."""
    r = wire * 1.5
    cy, d = (y0 + y1) / 2, y1 - y0
    for z, k, rr in ((z0 + h, 1.0, r), (z0 + h * 0.48, 0.95, wire)):
        ring = [Vector((u, cy + v, z)) for u, v in rrect(w * k, d * k, 0.03, n=1)]
        add(P, name, sweep(ring, (0, 0, 1), [(rr * math.cos(a * math.pi / 2), rr * math.sin(a * math.pi / 2)) for a in range(4)],
                           closed=True))
    for i in range(5):                                     # front-to-back wires: up the front, along the floor, up the back
        x = (i - 2) * w * 0.2
        add(P, name, s.tube(bent([(x * 1.04, y0, z0 + h), (x, y0 + d * 0.06, z0), (x, y1 - d * 0.06, z0), (x * 1.04, y1, z0 + h)],
                                 0.02, 1), wire, res=0, smooth=False))
    for i in range(2):                                     # side-to-side wires
        y = cy + (i - 0.5) * d * 0.36
        add(P, name, s.tube(bent([(-w / 2, y, z0 + h), (-w * 0.44, y, z0 + 0.003), (w * 0.44, y, z0 + 0.003), (w / 2, y, z0 + h)],
                                 0.02, 1), wire, res=0, smooth=False))


def model_ecg_cart():
    """Resting ECG recorder on its trolley, 0.49 x 0.49, the lead arm to 1.34 m.

    The real thing: an aluminium extrusion for a column on a low H-shaped foot with four twin-wheel castors; a moulded
    tray with a raised lip carries the recorder — a white ABS wedge, its face sloping to the user with a grey keypad
    (rows of keys and one green start key), a small colour screen hinged up at its back edge, the thermal printer's slot
    in its front. A strip of pink-tinted chart paper with the traces hangs out of the slot. From the column's side a
    slim pole bends over the recorder and ends in a comb from which the ten electrode leads hang in a bunch, each with a
    coloured clip; the trunk cable goes from the comb back into the recorder. Under the tray a steel wire basket.

    What reads at 3-5 m: the pale wedge with the screen up, the pink strip with its black spikes hanging in front, the
    bunch of leads with coloured ends on the crane beside it, the thin column with a basket on a wide low foot.

    Nothing opens. No free top (the recorder fills the tray); the basket is empty: its floor at 0.42, about 0.28 x 0.18."""
    P = parts("Body", "TrimColumn", "TrimSteel", "AccentBase", "AccentRubber", "AccentHub", "AccentPlastic", "AccentPanel", "AccentKeys",
              "AccentBlack", "EyeScreen", "AccentPaper", "AccentTrace", "AccentCable", "AccentRed", "AccentYellow", "AccentGreen")
    extra = []
    # ---- the foot: two bowed side legs and a cross moulding, castors at the four ends
    cy = 0.08                                              # the column's line
    for sx in (-1, 1):
        leg = [Vector((sx * 0.2, -0.215, 0.092)), Vector((sx * 0.2, -0.08, 0.112)), Vector((sx * 0.2, 0.08, 0.112)),
               Vector((sx * 0.2, 0.2, 0.092))]
        add(P, "AccentBase", sweep(leg, (1, 0, 0), rrect(0.05, 0.03, 0.01, n=1)))
        for sy, y in ((-1, -0.19), (1, 0.175)):
            wheel(P, sx * 0.2, y, 0.0375, 0.082, heading=0.5 * sx * sy + (0 if sy < 0 else math.pi))
    add(P, "AccentBase", s.rbox((0.4, 0.075, 0.036), (0, cy, 0.112), r=0.01, seg=1),
        s.rbox((0.13, 0.12, 0.05), (0, cy, 0.14), r=0.012, seg=1, taper=(0.86, 0.86)))
    # ---- the column: an extrusion with a slot down its front
    col = s.rbox((0.08, 0.055, 0.7), (0, cy, 0.5), r=0.012, seg=2, vertical_only=True)
    col = s.boolean(col, s.rbox((0.016, 0.02, 0.8), (0, cy - 0.0275, 0.5), r=0.0), "DIFFERENCE")
    add(P, "TrimColumn", col)
    # ---- the tray: a moulded slab with a raised lip, its bracket on the column
    tz = 0.86
    add(P, "AccentBase", s.rbox((0.15, 0.16, 0.05), (0, cy - 0.02, 0.825), r=0.012, seg=1, taper=(1.3, 1.3)))
    add(P, "AccentBase", s.rbox((0.42, 0.36, 0.022), (0, -0.015, tz - 0.009), r=0.008, seg=1))
    lip = [Vector((u, v - 0.015, tz + 0.004)) for u, v in rrect(0.408, 0.348, 0.025, n=1)]
    add(P, "AccentBase", sweep(lip, (0, 0, 1), rrect(0.02, 0.012, 0.004, n=1), closed=True))
    # a push handle behind the tray
    add(P, "TrimSteel", bar([(-0.15, 0.15, tz - 0.01), (-0.15, 0.232, tz + 0.02), (0.15, 0.232, tz + 0.02), (0.15, 0.15, tz - 0.01)],
                          0.011, 0.03, 2))
    # ---- the recorder: a wedge
    hw, yf, yb, hf, hb, ledge = 0.185, -0.175, 0.125, 0.052, 0.14, 0.06
    z0 = tz - 0.002
    body = prism([(yf + 0.012, z0), (yb, z0), (yb, z0 + hb), (yb - ledge, z0 + hb), (yf, z0 + hf), (yf, z0 + 0.02)], "X", -hw, hw,
                 bevel=0.009, seg=2)
    add(P, "Body", body)
    run, rise = yb - ledge - yf, hb - hf
    ang = math.atan2(rise, run)
    slope = math.hypot(run, rise)

    def on_face(bms, x, d):                                  # shapes built flat (z up) onto the slope, d up from its foot
        return turned(bms, (ang, 0, 0), (x, yf + d * math.cos(ang), z0 + hf + d * math.sin(ang)))

    # the keypad: a grey membrane field with a letter block, a row of function keys, the green start key
    add(P, "AccentPanel", *on_face([s.rbox((0.335, 0.165, 0.005), (0, 0, 0.0008), r=0.002, seg=1)], 0, 0.108))
    keys = [s.rbox((0.0225, 0.0185, 0.007), ((i - 3.5) * 0.029 - 0.043 + (j % 2) * 0.004, (j - 1) * 0.0245 - 0.034, 0.005), r=0.0,
                   taper=(0.8, 0.8)) for j in range(3) for i in range(8)]
    keys += [s.rbox((0.032, 0.014, 0.006), ((i - 2.5) * 0.04 - 0.04, 0.054, 0.005), r=0.0, taper=(0.9, 0.8)) for i in range(6)]
    keys += [s.rbox((0.022, 0.018, 0.007), (0.118 + dx, -0.05 + dy, 0.005), r=0.0, taper=(0.8, 0.8))
             for dx, dy in ((0.0, 0.0), (0.027, 0.0), (0.0, 0.024), (0.027, 0.024))]
    add(P, "AccentKeys", *on_face(keys, 0, 0.108))
    add(P, "AccentGreen", *on_face([rod((0.1315, 0.012, 0.0), (0.1315, 0.012, 0.0105), 0.0145, seg=12)], 0, 0.108))
    # the connector plate low in its back
    add(P, "AccentBlack", s.rbox((0.16, 0.006, 0.036), (-0.06, yb, z0 + 0.045), r=0.0))
    # ---- the small screen, hinged up at the back edge and leaning back, off the middle: the leads hang beside it
    mx = -0.055
    add(P, "AccentBlack", rod((mx - 0.07, yb - 0.03, z0 + hb + 0.006), (mx + 0.07, yb - 0.03, z0 + hb + 0.006), 0.012, seg=8))
    case = [s.rbox((0.235, 0.024, 0.165), (0, 0.004, 0.092), r=0.009, seg=2)]
    front = [s.rbox((0.223, 0.006, 0.153), (0, -0.0085, 0.092), r=0.0025, seg=1)]
    glass = [s.rbox((0.186, 0.004, 0.118), (0, -0.0105, 0.096), r=0.0, seg=1)]
    for name, bms in (("Body", case), ("AccentBlack", front), ("EyeScreen", glass)):
        add(P, name, *turned(bms, (-20 * DEG, 0, 0), (mx, yb - 0.03, z0 + hb + 0.004)))
    # ---- the paper: out of the slot in the front, over the tray's lip, hanging with a curl
    px, pw, slot = -0.055, 0.2, z0 + 0.036
    add(P, "AccentBlack", s.rbox((pw + 0.026, 0.008, 0.02), (px, yf - 0.0015, slot), r=0.0))
    path = fillet([Vector((0, yf + 0.01, slot)), Vector((0, yf - 0.045, slot + 0.004)), Vector((0, yf - 0.052, 0.7)),
                   Vector((0, yf - 0.032, 0.565)), Vector((0, yf - 0.075, 0.53)), Vector((0, yf - 0.07, 0.572))], 0.035, n=2)
    add(P, "AccentPaper", s.place(sweep(path, (1, 0, 0), [(pw / 2, 0.001), (-pw / 2, 0.001), (-pw / 2, -0.001), (pw / 2, -0.001)]),
                                  (px, 0, 0)))
    for k in range(3):
        add(P, "AccentTrace", trace(path, px - 0.066 + 0.056 * k, 3, 0.078, 0.084, 0.036))
    # ---- the lead arm: a pole up from the tray's bracket at the back corner, bending in over the recorder; a comb across
    # its end, turned to the front so the bunch fans out for whoever stands there
    ax, ay, top = 0.19, 0.185, 1.335
    end = Vector((0.15, -0.045, top))
    fan = 25 * DEG
    add(P, "AccentBase", s.rbox((0.05, 0.06, 0.035), (ax - 0.01, ay - 0.022, tz - 0.01), r=0.008, seg=1))
    add(P, "TrimSteel", bar([(ax, ay, tz - 0.03), (ax, ay, top), tuple(end)], 0.0095, 0.09, 4))
    add(P, "AccentPlastic", rod((ax, ay, tz + 0.004), (ax, ay, tz + 0.036), 0.016, seg=8),
        s.rbox((0.15, 0.042, 0.022), (end.x, end.y, top - 0.006), r=0.006, seg=1, rot=(0, 0, fan)))
    colours = ("AccentRed", "AccentYellow", "AccentGreen", "AccentBlack", "AccentYellow", "AccentRed",
               "AccentBlack", "AccentGreen", "AccentRed", "AccentYellow")
    u, v = Vector((math.cos(fan), math.sin(fan), 0)), Vector((-math.sin(fan), math.cos(fan), 0))
    for i, clip in enumerate(colours):
        row, k = i % 2, i // 2
        a0 = end + u * (-0.06 + 0.03 * k + 0.012 * row) + v * ((row - 0.5) * 0.024)
        a1 = a0 + u * (0.006 * ((i * 3) % 3 - 1)) + v * ((row - 0.5) * 0.03)
        drop = 0.15 + 0.03 * ((i * 7) % 5)
        zb = top - 0.02 - drop
        mid = a0.lerp(a1, 1.4)
        add(P, "AccentCable", s.tube([(a0.x, a0.y, top - 0.012), (mid.x, mid.y, top - 0.02 - drop * 0.5), (a1.x, a1.y, zb)],
                                     0.0034, res=0, segments_per=2))
        # the clip: a flat peg, its jaws below
        peg = [s.rbox((0.024, 0.013, 0.044), (0, 0, -0.018), r=0.0, taper=(0.8, 0.8)),
               s.rbox((0.036, 0.009, 0.018), (0, 0, -0.046), r=0.0, taper=(0.7, 1.0))]
        add(P, clip, *turned(peg, (0, 0, fan + 0.4 * ((i * 11) % 5 - 2)), (a1.x, a1.y, zb)))
    # the trunk cable: from the comb's outer end, sagging, into the recorder's side
    o = end + u * 0.068
    add(P, "AccentCable", s.tube([(o.x, o.y, top - 0.006), (o.x + 0.022, o.y + 0.02, top - 0.1), (0.228, 0.05, 1.1), (0.226, 0.05, 0.96),
                                  (hw - 0.006, 0.05, z0 + 0.06)], 0.0068, res=0, segments_per=3))
    add(P, "AccentPlastic", s.rbox((0.022, 0.034, 0.024), (hw + 0.004, 0.05, z0 + 0.06), r=0.0))
    # ---- the wire basket under the tray, on a bracket on the column's front
    wire_basket(P, "TrimSteel", -0.18, cy - 0.034, 0.33, 0.42, 0.13)
    add(P, "AccentBase", s.rbox((0.12, 0.02, 0.05), (0, cy - 0.034, 0.535), r=0.0))
    # baked: the recorder's side vents, screws of the bracket
    for sx in (-1, 1):
        extra += [shapebake.plate((0.07, 0.004), (sx * hw, 0.03, z0 + 0.03 + 0.011 * k), "X" if sx > 0 else "-X", r=0.002, proud=0.0006)
                  for k in range(3)]
    extra += shapebake.rivets([(sx * 0.045, cy - 0.044, 0.535) for sx in (-1, 1)], "-Y", r=0.005, h=0.0009)
    centre_footprint(P, extra)
    shapebake.detail("ecg_cart", extra, waves=0.0, wavy=())
    return export("ecg_cart", P)


# --------------------------------------------------------------------------- the ultrasound scanner

def deck_outline(a, back, mid, reach, n=3.2, seg=14):
    """The control panel's plan: straight sides from y = back to y = mid, then a rounded bow out to y = mid - reach."""
    pts = [(a, back), ]
    for k in range(seg + 1):
        t = math.pi * k / seg
        c, si = math.cos(t), math.sin(t)
        pts.append((a * math.copysign(abs(c) ** (2 / n), c), mid - reach * abs(si) ** (2 / n)))
    pts.append((-a, back))
    return pts


def bezier(p0, p1, p2, p3, n):
    """n + 1 points of a cubic curve (a hanging cable's run)."""
    p0, p1, p2, p3 = (Vector(p) for p in (p0, p1, p2, p3))
    return [tuple(p0 * (1 - t) ** 3 + p1 * (3 * t * (1 - t) ** 2) + p2 * (3 * t * t * (1 - t)) + p3 * t ** 3)
            for t in (k / n for k in range(n + 1))]


def probe(P, x, y, z, k):
    """A transducer standing head up in its cup: a pale handle narrowing to the waist, the dark acoustic face on top (a
    curved one, a flat linear one, a small sector one), the strain relief and cable below."""
    wide = (0.031, 0.026, 0.017)[k]
    add(P, "Body", s.loft([(-0.035, 0.0105, 0.0105, 2.0), (0.0, 0.0135, 0.0125, 2.4), (0.045, 0.0135, 0.0125, 2.6),
                           (0.092, 0.0125, wide, 3.2)], seg=8, loc=(x, y, z)))
    face = ((0.088, 0.0115, wide * 0.94, 3.0), (0.107, 0.007, wide * 0.6, 2.4))
    add(P, "AccentPlastic", s.loft(face, seg=8, loc=(x, y, z)))
    add(P, "AccentRubber", rod((x, y, z - 0.075), (x, y, z - 0.03), 0.0085, seg=6))


def model_ultrasound_machine():
    """Ultrasound scanner on castors, 0.53 x 0.76, the monitor to 1.49 m.

    The real thing: a low moulded base with four big twin-wheel castors and a foot rail in front; a tall narrow tower
    (the electronics) with a vent low in its front, a black strip where the probes plug in and the picture printer's slot
    above it; on top, reaching out over the user's knees, the control panel — a D-shaped deck tilted to the user with a
    dark field: a trackball in a ring in the middle, rotary knobs round it, two arcs of keys, the slide controls at the
    right — a touch panel rising behind it, a flat monitor on a jointed arm over all. At the deck's side three probes
    stand in their cups, their cables hanging in loops and running back to the sockets. A grab handle behind.

    What reads at 3-5 m: the big dark screen over the tilted bowed desk on a narrow body, the loops of cable at its side,
    the wide feet.

    Nothing opens. No free top."""
    P = parts("Body", "TrimSteel", "AccentBase", "AccentRubber", "AccentHub", "AccentPlastic", "AccentBlack", "AccentPanel", "AccentKeys",
              "AccentBlue", "AccentPaper", "EyeScreen", "EyePanel")
    extra = []
    # ---- the base: a low moulded shoe, a foot rail in front, four castors at its corners
    add(P, "AccentBase", s.loft([(0.105, 0.2, 0.29, 5, 0, 0.03), (0.12, 0.215, 0.305, 5, 0, 0.03), (0.165, 0.21, 0.3, 5, 0, 0.03),
                                 (0.2, 0.18, 0.25, 5, 0, 0.055)], seg=16))
    for sx in (-1, 1):
        for sy, y in ((-1, -0.265), (1, 0.29)):
            wheel(P, sx * 0.195, y, 0.055, 0.115, heading=(0.35 * sx if sy < 0 else math.pi - 0.3 * sx), w=0.03)
            add(P, "AccentBase", rod((sx * 0.195, y, 0.11), (sx * 0.195, y, 0.158), 0.045, seg=10))
    add(P, "TrimSteel", bar([(-0.13, -0.2, 0.15), (-0.13, -0.335, 0.15), (0.13, -0.335, 0.15), (0.13, -0.2, 0.15)], 0.011, 0.03, 1))
    # ---- the tower: one loft, leaning in at the waist and out under the deck
    ty = 0.12
    tower = s.loft([(0.185, 0.165, 0.225, 6, 0, ty), (0.6, 0.16, 0.205, 6, 0, ty + 0.01),
                    (0.74, 0.155, 0.19, 6, 0, ty + 0.005), (0.835, 0.17, 0.215, 6, 0, ty - 0.02)], seg=16)
    s.groove(tower, "Z", 0.36, 0.006, 0.004)
    add(P, "Body", tower)
    fy = ty - 0.222                                        # the tower's front about z 0.4
    # the vent low in the front
    add(P, "AccentBlack", s.rbox((0.22, 0.012, 0.085), (0, ty - 0.2275, 0.29), r=0.0))
    add(P, "Body", *[s.rbox((0.215, 0.008, 0.007), (0, ty - 0.2345, 0.264 + 0.0175 * k), r=0.0) for k in range(4)])
    # the strip of probe sockets
    add(P, "AccentBlack", s.rbox((0.27, 0.02, 0.1), (0, fy + 0.004, 0.435), r=0.0))
    # the picture printer: a dark face with a slot and a picture's edge in it
    add(P, "AccentBlack", s.rbox((0.24, 0.03, 0.105), (0, fy + 0.021, 0.62), r=0.006, seg=1))
    add(P, "AccentPanel", s.rbox((0.225, 0.006, 0.05), (0, fy + 0.0045, 0.637), r=0.0))
    add(P, "AccentPaper", s.rbox((0.12, 0.05, 0.0016), (-0.03, fy - 0.012, 0.596), r=0.0, rot=(14 * DEG, 0, 0)))
    # ---- the deck, built flat with its top at z 0 and tilted to the user
    a = 0.225
    deck = [prism(deck_outline(a, 0.1, -0.13, 0.215), "Z", -0.05, 0.0, bevel=0.012, seg=1)]
    under = [prism(deck_outline(a * 0.86, 0.09, -0.1, 0.18), "Z", -0.085, -0.045)]
    field = [prism(deck_outline(a - 0.022, 0.085, -0.13, 0.17), "Z", -0.006, 0.0025)]
    stripe = [prism(deck_outline(a + 0.0025, 0.08, -0.13, 0.2175), "Z", -0.031, -0.021)]
    c = Vector((0.0, -0.205, 0))                             # the trackball
    ring = [revolve([(0.026, 0.0), (0.041, 0.0), (0.038, 0.008), (0.029, 0.008)], seg=12, loc=(c.x, c.y, 0.001))]
    ballp = [s.ball(0.0275, (c.x, c.y, 0.002), seg=8)]
    keys, knobs = [], []
    for r_, n_, a0, a1, sz in ((0.066, 5, 205, 335, 0.022), (0.08, 7, 22, 158, 0.023)):
        for k in range(n_):                                 # arcs of keys round the ball
            t = (a0 + (a1 - a0) * k / (n_ - 1)) * DEG
            keys.append(s.rbox((sz, sz * 0.72, 0.008), (c.x + r_ * math.cos(t), c.y + r_ * math.sin(t), 0.005), r=0.0,
                               rot=(0, 0, t + math.pi / 2), taper=(0.85, 0.8)))
    for j in range(2):                                      # the letter rows behind
        for i in range(8):
            keys.append(s.rbox((0.0245, 0.0155, 0.007), ((i - 3.5) * 0.0298, 0.0 - j * 0.0195, 0.005), r=0.0, taper=(0.82, 0.8)))
    for x, y, r_ in ((-0.155, -0.235, 0.019), (-0.155, -0.18, 0.015), (0.155, -0.235, 0.019), (-0.155, -0.13, 0.015),
                     (-0.105, -0.27, 0.013), (0.105, -0.27, 0.013)):
        knobs.append(rod((x, y, 0.0), (x, y, 0.023), r_, seg=8))
    caps = [s.rbox((0.011, 0.0085, 0.011), (0.163 + 0.013 * math.sin(k * 0.9), -0.175 + 0.0215 * k, 0.007), r=0.0, taper=(0.8, 0.6))
            for k in range(6)]
    tilt, at = (10 * DEG, 0, 0), (0, -0.035, 0.9)
    for name, bms in (("Body", deck), ("AccentBase", under), ("AccentPanel", field), ("AccentBlue", stripe), ("AccentBlack", ring),
                      ("AccentBlue", ballp), ("AccentKeys", keys + caps), ("AccentBlack", knobs)):
        add(P, name, *turned(bms, tilt, at))
    # ---- behind the deck: the shoulder the touch panel and the monitor's arm stand on
    add(P, "Body", s.rbox((0.3, 0.2, 0.09), (0, 0.155, 0.87), r=0.018, seg=1, taper=(0.88, 0.85)))
    tp = [s.rbox((0.27, 0.022, 0.17), (0, 0.004, 0.08), r=0.007, seg=1)]
    tg = [s.rbox((0.238, 0.004, 0.135), (0, -0.0075, 0.082), r=0.0)]
    for name, bms in (("AccentBlack", tp), ("EyePanel", tg)):
        add(P, name, *turned(bms, (-36 * DEG, 0, 0), (0, 0.072, 0.905)))
    # ---- the monitor's arm: a post, a link up and back, a link forward to the monitor's joint
    j0, j1, j2 = Vector((0, 0.2, 0.93)), Vector((0, 0.25, 1.13)), Vector((0, 0.1, 1.29))
    add(P, "AccentBase", rod((0, 0.2, 0.9), (0, 0.2, 0.947), 0.035, seg=12),
        *[rod((j.x - 0.0375, j.y, j.z), (j.x + 0.0375, j.y, j.z), 0.028, seg=8) for j in (j0, j1, j2)])
    add(P, "Body", beam(j0, j1, 0.05, 0.042, r=0.012, seg=1), beam(j1, j2, 0.05, 0.04, r=0.012, seg=1))
    mon = [s.rbox((0.47, 0.026, 0.31), (0, 0, 0), r=0.009, seg=1), s.rbox((0.28, 0.03, 0.19), (0, 0.022, -0.005), r=0.0, taper=(0.98, 0.98))]
    bez = [s.rbox((0.458, 0.006, 0.298), (0, -0.0125, 0), r=0.0025, seg=1)]
    scr = [s.rbox((0.43, 0.004, 0.258), (0, -0.0145, 0.008), r=0.0)]
    for name, bms in (("Body", mon), ("AccentBlack", bez), ("EyeScreen", scr)):
        add(P, name, *turned(bms, (-6 * DEG, 0, 0), (0, 0.052, 1.332)))
    # ---- three probes in cups at the deck's +X side, each cable down in a loop and back to its socket
    for k, y in enumerate((-0.2, -0.115, -0.03)):
        z = 0.872 + 0.176 * (y + 0.035)
        x = a + 0.036
        add(P, "AccentPlastic", revolve([(0.0155, -0.026), (0.021, -0.026), (0.029, 0.026), (0.024, 0.026)], seg=8, loc=(x, y, z)),
            s.rbox((0.035, 0.026, 0.02), (a + 0.004, y, z - 0.008), r=0.0))
        probe(P, x, y, z, k)
        sx = 0.085 - 0.085 * k                              # its socket on the strip
        plug = (sx, fy - 0.035, 0.44)
        if k == 1:                                          # the middle one hangs in one plain bight
            pts = bezier((x, y, z - 0.07), (x + 0.02, y + 0.02, 0.22), (sx + 0.13, fy - 0.17, 0.2), plug, 8)
        else:                                               # down from the cup, once round a hanging loop, under the deck
            low, r_ = 0.32 + 0.03 * k, 0.062
            loop = [(x + 0.004 - 0.001 * i, y + 0.03 + r_ * math.cos(-i * 30 * DEG) - r_, low + r_ + r_ * math.sin(-i * 30 * DEG))
                    for i in range(16)]
            e = Vector(loop[-1])
            pts = [(x, y, z - 0.07), (x + 0.003, y + 0.018, z - 0.2), *loop,
                   *bezier(e, e + Vector((-0.012, -0.05, 0.0)), (sx + 0.09, fy - 0.14, low + 0.02), plug, 5)[1:]]
        add(P, "AccentRubber", s.tube(pts, 0.0064, res=0, smooth=False))
        add(P, "AccentPlastic", s.rbox((0.06, 0.05, 0.075), (sx, fy - 0.02, 0.437), r=0.0, taper=(0.9, 0.9)))
    # ---- behind: the air outlet high in the tower's back, the mains inlet low in it
    add(P, "AccentBlack", s.rbox((0.22, 0.016, 0.13), (0, ty + 0.2125, 0.55), r=0.0, rot=(4.5 * DEG, 0, 0)),
        s.rbox((0.12, 0.012, 0.05), (-0.07, ty + 0.2255, 0.27), r=0.0))
    # ---- the grab handle behind
    add(P, "TrimSteel", bar([(-0.14, 0.23, 0.86), (-0.14, 0.375, 0.9), (0.14, 0.375, 0.9), (0.14, 0.23, 0.86)], 0.013, 0.04, 2))
    # baked: louvres low in the tower's sides, slats across the air outlet, the screws of the back cover
    for k in range(7):
        extra += [shapebake.plate((0.16, 0.006), (sx * 0.1655, ty + 0.01, 0.42 + 0.018 * k), "X" if sx > 0 else "-X", r=0.003, proud=0.0012)
                  for sx in (-1, 1)]
        z = 0.5 + 0.0165 * k
        extra.append(shapebake.plate((0.205, 0.007), (0, ty + 0.2205 - (z - 0.55) * math.tan(4.5 * DEG), z), "Y", r=0.003, proud=0.0012))
    slots = [shapebake.plate((0.052, 0.004), (0.163, -0.175 + 0.0215 * k, 0.0025), "Z", r=0.002, proud=0.0008) for k in range(6)]
    extra += turned(slots, tilt, at)                         # the slide controls' tracks
    extra += shapebake.rivets([(sx * 0.12, ty + 0.2235, 0.39) for sx in (-1, 1)], "Y", r=0.005, h=0.0015)
    centre_footprint(P, extra)
    shapebake.detail("ultrasound_machine", extra, waves=0.0, wavy=())
    return export("ultrasound_machine", P)


# --------------------------------------------------------------------------- the magnifying lamp

def spring(p0, p1, r, wire, turns, seg=8):
    """A coil spring between two points (square wire: it costs little and reads as round)."""
    p0, p1 = Vector(p0), Vector(p1)
    axis = (p1 - p0).normalized()
    u = Vector((1, 0, 0))
    v = axis.cross(u).normalized()
    pts = []
    for i in range(turns * seg + 1):
        t = i / (turns * seg)
        a = 2 * math.pi * i / seg
        pts.append(tuple(p0 + (p1 - p0) * t + (u * math.cos(a) + v * math.sin(a)) * r))
    return s.tube(pts, wire, res=0, smooth=False)


def model_magnifier_lamp():
    """Dermatologist's magnifying lamp on a five-star castor base, 0.54 x 0.65, the elbow at 1.49 m.

    The real thing: a die-cast five-star foot with small twin castors, a slim chromed column, a spring-balanced arm of
    two links — each a pair of thin square tubes with a pull spring between them — with black knuckles at the shoulder,
    the elbow and the wrist; a round white head, a thick ring round a 13 cm glass lens, a ring lamp behind a diffuser on
    the ring's underside (turned to the front here, as the lamp is left between patients), a grip and a switch at the
    rim. Its cord runs along the arm and down the column.

    What reads at 3-5 m: the round white ring with clear glass in it on the end of a thin bent arm, the star foot.

    Nothing opens. No free top."""
    P = parts("Body", "TrimSteel", "AccentBase", "AccentRubber", "AccentHub", "AccentPlastic", "AccentLens", "EyeRing")
    extra = []
    by = 0.1
    # ---- the star: five tapering legs from a hub, castors under their ends
    add(P, "AccentBase", s.lathe([(0.0, 0.075), (0.045, 0.075), (0.052, 0.085), (0.05, 0.115), (0.032, 0.135), (0.026, 0.165), (0.0, 0.165)],
                                 seg=14, loc=(0, by, 0)))
    for k in range(5):
        t = (-90 + 72 * k) * DEG
        d = Vector((math.cos(t), math.sin(t), 0))
        o = Vector((0, by, 0))
        leg = [o + d * 0.02 + Vector((0, 0, 0.102)), o + d * 0.13 + Vector((0, 0, 0.096)), o + d * 0.262 + Vector((0, 0, 0.074))]
        add(P, "AccentBase", sweep(leg, d.cross(Vector((0, 0, 1))), rrect(0.044, 0.034, 0.011, n=1), scales=[(1.15, 1.1), (1, 1), (0.72, 0.68)]))
        e = o + d * 0.25
        wheel(P, e.x, e.y, 0.027, 0.066, heading=t + 1.1 + 0.9 * k, w=0.018)
    # ---- the column, its collar
    zc = 0.8
    add(P, "TrimSteel", rod((0, by, 0.15), (0, by, zc), 0.0145, seg=12))
    add(P, "AccentPlastic", rod((0, by, zc - 0.037), (0, by, zc + 0.013), 0.022, seg=12))
    # ---- the arm: shoulder, elbow, wrist
    A, B, C = Vector((0, by, zc + 0.045)), Vector((0, by + 0.17, 1.465)), Vector((0, -0.285, 1.395))
    add(P, "AccentPlastic", s.rbox((0.03, 0.045, 0.06), (0, by, zc + 0.03), r=0.007, seg=1))
    for j, r_ in ((A, 0.024), (B, 0.027), (C, 0.022)):
        add(P, "AccentPlastic", s.rcyl(r_, 0.062, tuple(j), axis="X", seg=12, r=0.004, bevel_seg=1))
        add(P, "TrimSteel", rod(tuple(j - Vector((0.038, 0, 0))), tuple(j + Vector((0.038, 0, 0))), r_ * 0.55, seg=8))
    for p0, p1, at0, at1 in ((A, B, 0.07, 0.46), (B, C, 0.06, 0.5)):
        for sx in (-1, 1):
            off = Vector((sx * 0.018, 0, 0))
            add(P, "Body", beam(p0 + off, p1 + off, 0.011, 0.016, r=0.0))
        d = (p1 - p0).normalized()
        L = (p1 - p0).length
        q0, q1 = p0 + d * at0, p0 + d * L * at1
        add(P, "TrimSteel", spring(q0, q1, 0.0088, 0.0022, 9, 6), rod(tuple(p0 + d * 0.015), tuple(q0 + d * 0.01), 0.003, seg=4),
            rod(tuple(q1 - d * 0.01), tuple(q1 + d * 0.03), 0.003, seg=4))
        add(P, "AccentPlastic", s.rbox((0.046, 0.022, 0.012), tuple(q1 + d * 0.03), r=0.0))
    # ---- the head: a ring about its own z axis, the lamp on its underside, tilted so that side looks to the front
    ro, ri = 0.122, 0.071
    head = [revolve([(ri, -0.014), (ro - 0.012, -0.016), (ro, -0.006), (ro, 0.008), (ro - 0.014, 0.022), (ri, 0.022)],
                    seg=28)]
    lampr = [revolve([(ri + 0.008, -0.021), (ro - 0.018, -0.021), (ro - 0.014, -0.013), (ri + 0.004, -0.013)], seg=28)]
    lens = [s.lathe([(0.0, -0.012), (0.04, -0.008), (ri + 0.002, 0.0), (0.04, 0.008), (0.0, 0.012)], seg=20)]
    bezel = [revolve([(ri - 0.004, -0.017), (ri + 0.007, -0.0175), (ri + 0.006, 0.025), (ri - 0.004, 0.0245)], seg=28)]
    grip = [s.rbox((0.026, 0.06, 0.02), (0, ro + 0.02, 0.002), r=0.008, seg=1)]
    neck = [s.rbox((0.034, 0.05, 0.026), (0, -ro - 0.012, 0.004), r=0.007, seg=1)]
    lean = -66 * DEG
    # the wrist is at the ring's upper edge: its middle is half a ring below and a little behind it
    hub = Vector((0, -ro - 0.035, 0.004))
    hub = Vector((0, hub.y * math.cos(lean) - hub.z * math.sin(lean), hub.y * math.sin(lean) + hub.z * math.cos(lean)))
    at = tuple(C - hub)
    for name, bms in (("Body", head), ("EyeRing", lampr), ("AccentLens", lens), ("AccentPlastic", bezel + grip), ("AccentPlastic", neck)):
        add(P, name, *turned(bms, (lean, 0, 0), at))
    # ---- the cord: along the upper link, a slack loop at the elbow, down the lower link and the column to a small box
    add(P, "AccentRubber", s.tube([(0.022, C.y + 0.02, C.z + 0.006), (0.03, 0.0, 1.41), (0.03, B.y - 0.03, B.z + 0.008), (0.034, B.y + 0.045, B.z - 0.03),
                                  (0.03, B.y - 0.02, B.z - 0.12), (0.028, by + 0.075, 1.08), (0.028, by + 0.035, 0.88), (0.02, by + 0.03, 0.74),
                                  (0.016, by + 0.01, 0.6)], 0.0035, res=0, segments_per=4))
    add(P, "AccentPlastic", s.rbox((0.05, 0.046, 0.09), (0.006, by, 0.57), r=0.008, seg=1))
    centre_footprint(P, extra)
    shapebake.detail("magnifier_lamp", extra, waves=0.0, wavy=())
    return export("magnifier_lamp", P)


MODELS = {
    "ecg_cart": model_ecg_cart,
    "ultrasound_machine": model_ultrasound_machine,
    "magnifier_lamp": model_magnifier_lamp,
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
