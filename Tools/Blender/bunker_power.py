"""The bunker's generator room (Docs/BunkerCamp.md §4.4): the diesel generator set the bunker starts on, the same set
under a dust tarp once the reactor takes over, and the reactor the team assembles beside it — a scaffold frame on a
concrete pad with three padded cradles for the reactor parts, busbars to a switchboard of rusty sheet, a cooling loop
from a car radiator (level 2) and a hood with a work light over the core housing (level 3).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_power.py -- <root> [only,names]
      (FBX into <root>/Sewer/Bunker/; bunker_parts.py holds the shared kit and the part-name contract)

Orientation: origin on the floor in the middle of the piece, front at Blender -Y, the wall behind at +Y. The reactor's
add-ons (bunker_reactor_cooling, bunker_reactor_hood) share bunker_reactor_frame's origin: place them on the same spot.
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_parts as bp  # noqa: E402
import shapes as s  # noqa: E402

TUBE = bp.TUBE
TAU = 2 * math.pi
CEILING = 3.2


# --------------------------------------------------------------------------- helpers of this room

def spline(points, step):
    """A Catmull-Rom curve through the points, resampled every `step` metres."""
    P = [Vector(p) for p in points]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    dense = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(20):
            t = k / 20
            dense.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                                + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    dense.append(P[-2])
    out, acc = [dense[0]], 0.0
    for a, b in zip(dense, dense[1:]):
        acc += (b - a).length
        if acc >= step:
            out.append(b)
            acc = 0.0
    if (out[-1] - dense[-1]).length > step * 0.3:
        out.append(dense[-1])
    else:
        out[-1] = dense[-1]
    return out


def sweep(points, radii, seg=8, caps=True):
    """A ring of `seg` vertices swept along the points (parallel transport), radius per point: ribbed hoses."""
    bm = bmesh.new()
    n = len(points)
    tans = [(points[min(i + 1, n - 1)] - points[max(i - 1, 0)]).normalized() for i in range(n)]
    ref = Vector((0, 0, 1)) if abs(tans[0].z) < 0.9 else Vector((1, 0, 0))
    u = tans[0].cross(ref).normalized()
    rings = []
    for i, (p, t) in enumerate(zip(points, tans)):
        if i:
            u = (u - t * u.dot(t)).normalized()
        v = t.cross(u)
        r = radii[i]
        rings.append([bm.verts.new(p + (u * math.cos(TAU * j / seg) + v * math.sin(TAU * j / seg)) * r) for j in range(seg)])
    for a, b in zip(rings, rings[1:]):
        for j in range(seg):
            bm.faces.new((a[j], a[(j + 1) % seg], b[(j + 1) % seg], b[j]))
    if caps:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def flex_hose(points, r, pitch=0.044, seg=7):
    """A corrugated flexible steel exhaust hose through the points: ribs every `pitch`."""
    pts = spline(points, pitch / 2)
    radii = [r if i % 2 else r * 0.86 for i in range(len(pts))]
    return sweep(pts, radii, seg)


def gauge(k, loc, r=0.04, face="Paper", bezel="Metal", angle=0.6, axis="-Y"):
    """A round dial gauge on a -Y face: a bezel ring, its face, a needle."""
    x, y, z = loc
    k.add(bezel, s.rcyl(r, 0.03, (x, y + 0.01, z), axis="Y", seg=12, r=0.0))
    k.add(face, s.rcyl(r * 0.82, 0.006, (x, y - 0.006, z), axis="Y", seg=10, r=0.0))
    k.add("Dark", s.rbox((r * 0.7, 0.004, 0.005), (x + r * 0.3 * math.cos(angle), y - 0.01, z + r * 0.3 * math.sin(angle)), r=0.0, seg=1,
                         rot=(0, -angle, 0)))


def coupler(loc, axis="Z", bolt="-Y"):
    """A scaffold swivel coupler: the clamp sleeve round the tube and its T-bolt."""
    x, y, z = loc
    off = {"-Y": (0, -TUBE - 0.018, 0), "-X": (-TUBE - 0.018, 0, 0), "Z": (0, 0, TUBE + 0.018)}[bolt]
    return [s.rcyl(TUBE + 0.01, 0.065, loc, axis=axis, seg=8, r=0.004, bevel_seg=1),
            s.rcyl(0.009, 0.04, (x + off[0], y + off[1], z + off[2]), axis={"-Y": "Y", "-X": "X", "Z": "Z"}[bolt], seg=6, r=0.0)]


PAL = 0.144                  # the pallet's deck height (bp.pallet)
TANK = (1.12, 0.58, 0.2)     # the base fuel tank the set stands on


def genset(k, covered=False):
    """The generator set on its pallet (see bunker_diesel). covered: only what shows round the tarp — the base, the
    radiator end under the hem, the engine's plain masses under the open flap, the alternator and the panel, the
    exhaust."""
    bp.pallet(k, (0, 0, 0), w=1.2, d=1.0)
    z0 = PAL
    tw, td, th = TANK
    # the base frame is its fuel tank: a welded box with a seam flange, the skid rails along its sides
    tank = s.rbox((tw, td, th), (0, 0, z0 + th / 2), r=0.02, seg=1)
    s.groove(tank, "Z", z0 + th - 0.03, width=0.008, depth=0.004)
    k.add("Enamel", tank)
    for sy in (-1, 1):
        k.add("Enamel", s.rbox((tw + 0.04, 0.05, 0.09), (0, sy * (td / 2 + 0.02), z0 + 0.05), r=0.006, seg=1))
        for sx in (-1, 1):   # the lifting / fork pockets' corner gussets
            k.add("Enamel", s.rbox((0.06, 0.03, 0.12), (sx * (tw / 2 - 0.05), sy * (td / 2 + 0.035), z0 + 0.06), r=0.0, seg=1))
    k.add("Dark", s.rcyl(0.032, 0.06, (-0.42, -0.2, z0 + th + 0.02), seg=12, r=0.0))     # the filler cap
    k.add("Glass", s.rcyl(0.026, 0.012, (-0.25, -td / 2 - 0.004, z0 + th / 2), axis="Y", seg=12, r=0.0))  # the sight gauge
    k.add("Metal", s.rcyl(0.034, 0.02, (-0.25, -td / 2 + 0.004, z0 + th / 2), axis="Y", seg=12, r=0.0))
    zt = z0 + th
    # the radiator end (+X): shroud, the core seen through a guard grille, top tank and its cap
    rx = 0.47
    k.add("Enamel", s.rbox((0.12, 0.56, 0.66), (rx, 0, zt + 0.32), r=0.012, seg=1))     # standing in the tank's top
    k.add("Dark", s.rbox((0.07, 0.48, 0.52), (rx + 0.03, 0, zt + 0.32), r=0.004, seg=1))
    for i in range(9):
        k.add("Metal", s.rbox((0.012, 0.5, 0.016), (rx + 0.066, 0, zt + 0.08 + i * 0.06), r=0.0, seg=1))
    for y in (-0.2, 0.0, 0.2):
        k.add("Metal", s.rbox((0.014, 0.014, 0.54), (rx + 0.07, y, zt + 0.32), r=0.0, seg=1))
    k.add("Metal", s.rcyl(0.025, 0.04, (rx - 0.02, 0.12, zt + 0.67), seg=12, r=0.0))
    # the engine on rubber mounts: sump, block, head, rocker cover with its filler, three injectors
    ex = 0.08
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.add("Rubber", s.rcyl(0.035, 0.04, (ex + sx * 0.17, sy * 0.15, zt + 0.02), seg=8, r=0.0))
    k.add("Metal", s.rbox((0.46, 0.26, 0.13), (ex, 0, zt + 0.1), r=0.02 if not covered else 0.0, seg=1, taper=(1.05, 1.18)))      # the sump
    block = s.rbox((0.5, 0.32, 0.3), (ex, 0, zt + 0.31), r=0.02, seg=1)
    for i in range(2):
        s.groove(block, "X", ex - 0.075 + i * 0.15, width=0.01, depth=0.006)
    k.add("Metal", block)
    k.add("Metal", s.rbox((0.48, 0.28, 0.1), (ex, 0, zt + 0.5), r=0.012, seg=1))                          # the head
    if not covered:
        engine_details(k, ex, rx, zt)
    exhaust(k, ex, zt)     # (whole even under the tarp: the outlet that pokes through stands on its silencer)
    alternator_and_panel(k, zt)


def engine_details(k, ex, rx, zt):
    """What only shows on the bare engine: the rocker cover and its ribs, injectors, fuel line, fan, belt, air filter,
    the battery."""
    cover = s.rbox((0.44, 0.22, 0.07), (ex, 0, zt + 0.585), r=0.03, seg=2)
    k.add("Enamel", cover)
    for i in range(4):
        k.add("Enamel", s.rbox((0.012, 0.2, 0.02), (ex - 0.15 + i * 0.1, 0, zt + 0.62), r=0.0, seg=1))
    k.add("Dark", s.rcyl(0.025, 0.03, (ex + 0.12, -0.05, zt + 0.63), seg=10, r=0.0))
    for i in range(3):
        x = ex - 0.15 + i * 0.15
        k.add("Metal", s.rcyl(0.012, 0.08, (x, -0.13, zt + 0.55), axis="Y", seg=8, r=0.0, rot=(0.5, 0, 0)))
    k.add("Metal", s.tube([(ex - 0.15, -0.16, zt + 0.57), (ex - 0.05, -0.2, zt + 0.47), (ex + 0.2, -0.19, zt + 0.42), (ex + 0.24, -0.17, zt + 0.35)],
                          0.005, res=1, segments_per=2))   # the fuel line
    # the fan behind the radiator, in its guard ring; the belt
    k.add("Dark", s.rcyl(0.21, 0.05, (rx - 0.083, 0, zt + 0.33), axis="X", seg=16, r=0.0))   # its ring bolted to the shroud
    k.add("Rubber", s.loft([(0.0, 0.03, 0.15, 6), (0.025, 0.03, 0.15, 6)], seg=12, axis="X", loc=(ex + 0.245, 0, zt + 0.2)))
    # the air filter on the front and its intake hose
    k.add("Dark", s.rcyl(0.075, 0.22, (ex - 0.05, -0.25, zt + 0.55), axis="X", seg=12, r=0.015, bevel_seg=1))
    k.add("Rubber", s.tube([(ex + 0.06, -0.25, zt + 0.55), (ex + 0.12, -0.22, zt + 0.55), (ex + 0.15, -0.15, zt + 0.52)], 0.03, res=1, segments_per=4))
    k.add("Metal", s.rcyl(0.03, 0.018, (ex + 0.06, -0.25, zt + 0.55), axis="X", seg=12, r=0.0))
    # a battery on the skid
    k.add("Dark", s.rbox((0.26, 0.17, 0.2), (0.0, -0.2, zt + 0.1), r=0.01, seg=1))
    k.add("Metal", [s.rcyl(0.012, 0.02, (x, -0.24, zt + 0.21), seg=8, r=0.0) for x in (-0.08, 0.08)])
    k.add("Rubber", s.tube([(0.08, -0.24, zt + 0.22), (0.12, -0.2, zt + 0.3), (ex - 0.1, -0.17, zt + 0.25)], 0.007, res=1, segments_per=4))


def exhaust(k, ex, zt):
    """The exhaust manifold on the back, the silencer on top, its outlet and the flexible hose up to the ceiling."""
    k.add("Rust", s.tube([(ex - 0.15, 0.16, zt + 0.47), (ex - 0.05, 0.2, zt + 0.45), (ex + 0.15, 0.2, zt + 0.45), (ex + 0.2, 0.2, zt + 0.6),
                          (ex + 0.18, 0.22, zt + 0.72)], 0.03, res=1, segments_per=3))
    for i in range(3):
        k.add("Rust", s.rbox((0.05, 0.05, 0.06), (ex - 0.15 + i * 0.15, 0.17, zt + 0.47), r=0.0, seg=1))
    k.add("Rust", s.rcyl(0.085, 0.42, (ex + 0.0, 0.22, zt + 0.8), axis="X", seg=12, r=0.02, bevel_seg=1))
    for x in (ex - 0.14, ex + 0.14):
        k.add("Metal", s.rcyl(0.09, 0.02, (x, 0.22, zt + 0.8), axis="X", seg=12, r=0.0))   # its straps
    k.add("Rust", s.tube([(ex - 0.2, 0.22, zt + 0.8), (ex - 0.25, 0.25, zt + 0.84), (ex - 0.26, 0.28, zt + 0.92)], 0.03, res=1, segments_per=3))
    top = zt + 0.92
    k.add("Galv", flex_hose([(ex - 0.26, 0.28, top - 0.02), (ex - 0.27, 0.32, top + 0.35), (ex - 0.2, 0.4, top + 1.0),
                             (ex - 0.12, 0.42, CEILING - 0.6), (ex - 0.1, 0.42, CEILING - 0.02)], 0.045, pitch=0.08, seg=6))
    for z in (top + 0.02, CEILING - 0.07):
        p = Vector((ex - 0.26, 0.28, z)) if z < 2 else Vector((ex - 0.1, 0.42, z))
        k.add("Metal", s.rcyl(0.054, 0.03, p, seg=10, r=0.0))          # hose clamps
    k.add("Metal", s.rbox((0.24, 0.24, 0.012), (ex - 0.1, 0.42, CEILING - 0.006), r=0.003, seg=1))   # the ceiling flange
    k.add("Metal", bp.rod((ex - 0.1, 0.42, CEILING - 0.006), (ex - 0.1, 0.42, CEILING - 0.11), 0.05, 10))


def alternator_and_panel(k, zt):
    """The alternator (-X end) and the control panel on its bracket over it."""
    # the alternator (-X): a ribbed drum with its end bell, the terminal box and the main cable to the wall
    ax = -0.34
    drum = s.rcyl(0.185, 0.34, (ax, 0, zt + 0.25), axis="X", seg=14, r=0.02, bevel_seg=1)
    s.groove(drum, "X", ax, width=0.012, depth=0.008)
    k.add("Enamel", drum)
    k.add("Enamel", s.lathe([(0.17, 0.0), (0.15, 0.04), (0.08, 0.07), (0.0, 0.075)], seg=14, axis="-X", loc=(ax - 0.17, 0, zt + 0.25)))
    k.add("Dark", [s.rbox((0.012, 0.16, 0.012), (ax - 0.172, 0, zt + 0.21 + i * 0.03), r=0.0, seg=1) for i in range(3)])   # vent slots
    k.add("Enamel", s.rbox((0.2, 0.18, 0.06), (ax + 0.02, 0, zt + 0.1), r=0.01, seg=1))                # its foot
    k.add("Enamel", s.rbox((0.16, 0.16, 0.1), (ax + 0.04, 0.0, zt + 0.46), r=0.012, seg=2))           # the terminal box
    k.add("Dark", s.rcyl(0.022, 0.03, (ax + 0.04, 0.09, zt + 0.46), axis="Y", seg=10, r=0.0))
    k.add("Rubber", s.tube([(ax + 0.04, 0.09, zt + 0.46), (ax + 0.02, 0.3, zt + 0.42), (ax - 0.05, 0.5, zt + 0.12), (ax - 0.1, 0.6, 0.09), (ax - 0.12, 0.68, 0.04)],
                           0.016, res=1, segments_per=3))
    # the control panel on its bracket over the alternator: gauges, key, switches; the AI's relay taped to its side
    px, pz = -0.34, zt + 0.68
    k.add("Enamel", [bp.angle_iron((px + sx * 0.12, -0.02, zt + 0.5), (px + sx * 0.12, -0.02, pz - 0.1), 0.035) for sx in (-1, 1)])
    k.add("Dark", s.rbox((0.38, 0.14, 0.24), (px, -0.03, pz), r=0.012, seg=1))
    k.add("Metal", s.rbox((0.34, 0.012, 0.2), (px, -0.101, pz), r=0.006, seg=1))
    for i, x in enumerate((px - 0.11, px, px + 0.11)):
        gauge(k, (x, -0.11, pz + 0.04), r=0.036, angle=0.4 + 0.5 * i)
    for i in range(3):
        k.add("Dark", s.rcyl(0.008, 0.02, (px - 0.08 + i * 0.05, -0.115, pz - 0.06), axis="Y", seg=8, r=0.0))
        k.add("Metal", bp.rod((px - 0.08 + i * 0.05, -0.12, pz - 0.06), (px - 0.08 + i * 0.05, -0.14, pz - 0.045), 0.003, 6))
    k.add("Metal", s.rcyl(0.016, 0.02, (px + 0.11, -0.115, pz - 0.06), axis="Y", seg=10, r=0.0))   # the key switch
    k.add("Composite", s.rbox((0.1, 0.07, 0.13), (px - 0.24, -0.04, pz - 0.01), r=0.02, seg=2))
    bp.amber_pip(k, (px - 0.24, -0.078, pz + 0.03), 0.007)
    k.add("Graphite", s.rbox((0.104, 0.074, 0.02), (px - 0.24, -0.04, pz - 0.06), r=0.005, seg=1))
    k.add("Tape", s.rbox((0.115, 0.085, 0.03), (px - 0.24, -0.04, pz + 0.01), r=0.004, seg=1))      # taped on
    k.add("Rubber", s.tube([(px - 0.24, -0.04, pz - 0.075), (px - 0.22, 0.0, pz - 0.15), (px - 0.12, 0.05, pz - 0.12)], 0.005, res=1, segments_per=4))


def jerrycans(k, fallen=False):
    """Two 20 l jerrycans beside the set (left of the pallet); by an idle set one stands, the other lies on its side (built by the caller)."""
    bp.jerrycan(k, (-0.82, -0.28, 0.0), yaw=0.1, name="Rust")
    if not fallen:
        bp.jerrycan(k, (-1.04, -0.12, 0.0), yaw=0.3, name="Rust")


def bunker_diesel():
    """The diesel generator set the bunker starts on (generator room, parts 0–2).

    The real thing: an open-frame 15 kVA set, 1.15 x 0.6 x 0.95 m — a three-cylinder diesel on rubber mounts (sump,
    ribbed block, head, rocker cover, injectors, the fuel line), the radiator at one end behind a guard grille with the
    fan in its ring, the alternator drum with its end bell and terminal box at the other, all on a base frame that is its
    fuel tank (filler cap, sight gauge); the control panel on a bracket over the alternator (three gauges, switches, the
    key) with the AI's relay box taped to its side; the exhaust manifold, the silencer on top and a corrugated steel
    hose up to a flange in the ceiling (3.2 m). On a pallet; three jerrycans beside it, the main cable away to the wall.
    Reads from 3–5 m: the painted block on its pallet, the grille end, the round drum, the hose rising to the ceiling,
    the gauges and the amber pip on the panel, the cans.
    """
    k = bp.Kit()
    genset(k)
    jerrycans(k)
    k.export("bunker_diesel")


# --------------------------------------------------------------------------- 8. the covered generator

def _drape_heights(x, y, boxes, fall=2.2):
    """The tarp's height at (x, y) and whether it rests on a mass there: cloth laid over the generator's masses falls
    away from each one's top edge at a steep slope (`fall` m per m), so it tents between them instead of following
    their walls."""
    h, on = 0.0, False
    for (x0, x1, y0, y1, top) in boxes:
        d = math.hypot(max(x0 - x, 0.0, x - x1), max(y0 - y, 0.0, y - y1))
        h = max(h, top - fall * d)
        on = on or d == 0.0
    return h, on


def bunker_diesel_covered():
    """The generator set stopped and under a dust tarp (generator room, parts 3: the reactor took over).

    The real thing: a canvas tarp thrown over the set and strapped down. It hangs from the hard points — the radiator
    shroud's top corners, the head's edge, the silencer — and falls between them in folds that radiate from those
    corners; the tank's corners catch the hem and lift it. The exhaust outlet pokes up through a hole cut in it, the
    cloth gathered and taped round the pipe, the hose still rising to the ceiling. At the panel end the tarp has been
    folded back over itself in a diagonal flap, showing the alternator, the control panel (the AI's relay still taped on)
    and the engine block's end; at the radiator end it is pulled up short so the grille shows. A ratchet strap across
    the middle, hooked under the skid rails. One jerrycan stands, one lies knocked over.
    Reads from 3–5 m: the set's own outline in pale canvas — the square radiator end, the silencer ridge with the pipe
    out of it, the folded-back flap with the dark panel and dials under it, the strap.
    """
    k = bp.Kit()
    genset(k, covered=True)
    zt = PAL + TANK[2]
    ex = 0.08
    boxes = [(-TANK[0] / 2, TANK[0] / 2, -TANK[1] / 2, TANK[1] / 2, zt + 0.01),
             (-0.17, 0.33, -0.14, 0.14, zt + 0.56),            # the head
             (ex - 0.21, ex + 0.21, 0.14, 0.3, zt + 0.89),      # the silencer
             (0.41, 0.53, -0.28, 0.28, zt + 0.66),              # the radiator shroud
             (0.41, 0.45, -0.28, -0.24, zt + 0.69), (0.41, 0.45, 0.24, 0.28, zt + 0.69),   # its top corners poke up
             (ex - 0.3, ex - 0.22, 0.24, 0.32, zt + 0.95)]      # the outlet
    corners = [(0.43, -0.26), (0.43, 0.26), (ex - 0.21, 0.22), (ex + 0.21, 0.22), (0.33, -0.14), (-0.17, -0.14)]
    rnd = random.Random(5)
    ph = [rnd.uniform(0, 6.3) for _ in range(6)]
    nx, ny = 22, 12
    X1, Y0, Y1 = 0.64, -0.44, 0.44

    def flap_x(y):
        """The fold line of the flap: diagonal across the engine's -X end."""
        return -0.2 + 0.16 * (y - Y0) / (Y1 - Y0)

    def at(i, j):
        y = Y0 + (Y1 - Y0) * j / ny
        x0 = flap_x(y)
        return x0 + (X1 - x0) * i / nx, y

    H = [[0.0] * (ny + 1) for _ in range(nx + 1)]
    raw = [[0.0] * (ny + 1) for _ in range(nx + 1)]
    for i in range(nx + 1):
        for j in range(ny + 1):
            x, y = at(i, j)
            h, on = _drape_heights(x, y, boxes, fall=3.0)
            H[i][j] = h
            raw[i][j] = h if on else 0.0
    for _ in range(4):   # soften the creases, never below a mass it rests on
        B = [row[:] for row in H]
        for i in range(1, nx):
            for j in range(1, ny):
                B[i][j] = (H[i][j] * 4 + H[i - 1][j] + H[i + 1][j] + H[i][j - 1] + H[i][j + 1]) / 8
        H = [[max(B[i][j], raw[i][j] + 0.01) for j in range(ny + 1)] for i in range(nx + 1)]

    def surface(i, j):
        x, y = at(i, j)
        edge = min(i, nx - i, j, ny - j)
        z = H[i][j]
        # the hem: a hand's width above the pallet, caught up by the tank's corners, pulled up at the radiator end
        lift = 0.16 * math.exp(-((abs(x) - TANK[0] / 2) ** 2 + (abs(y) - TANK[1] / 2) ** 2) / 0.012)
        hem = PAL + 0.06 + lift + 0.03 * (0.5 + 0.5 * math.sin(9 * x + 5 * y + ph[0])) + (0.42 if i == nx else 0.0)
        if edge == 0 and i != 0:
            z = hem
        elif i != 0:
            z = max(z, hem + 0.03 * (3 - min(edge, 3)))
        if raw[i][j] == 0.0 and edge:   # folds radiating from the nearest hard corner, deeper away from it
            cx, cy = min(corners, key=lambda c: (c[0] - x) ** 2 + (c[1] - y) ** 2)
            d = math.hypot(x - cx, y - cy)
            z -= 0.03 * (0.5 + 0.5 * math.sin(9 * math.atan2(y - cy, x - cx) + ph[1])) * min(1.0, d / 0.2)
        return Vector((x, y, z))

    bm = bmesh.new()
    grid = [[bm.verts.new(surface(i, j)) for j in range(ny + 1)] for i in range(nx + 1)]
    for i in range(nx):
        for j in range(ny):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    for f in bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    # the flap folded back over the top: the first columns mirrored across the fold line, lying on the tarp
    nf = 4
    flap = [[None] * (ny + 1) for _ in range(nf + 1)]
    for q in range(nf + 1):
        for j in range(ny + 1):
            src = grid[q][j].co
            w = 1.0 - 0.25 * (j / ny)                        # wider at the front corner, narrow at the back
            p = grid[min(nx, int(round(q * 0.9 * w)))][j].co
            flap[q][j] = bm.verts.new((p.x, p.y, max(p.z, src.z) + 0.016 + 0.004 * q))
    for j in range(ny + 1):
        flap[0][j] = grid[0][j]
        grid[0][j].co.z += 0.012
    for q in range(nf):
        for j in range(ny):
            bm.faces.new((flap[q][j], flap[q][j + 1], flap[q + 1][j + 1], flap[q + 1][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    bm.normal_update()
    xs_ = 0.2      # where the strap goes over, along the tarp's surface normals so it never lies in the cloth
    jx = int(round((xs_ - flap_x(0.0)) / (X1 - flap_x(0.0)) * nx))
    strap = [Vector((grid[jx][0].co.x, -TANK[1] / 2 - 0.05, PAL + 0.02))]
    strap += [grid[jx][j].co + grid[jx][j].normal * 0.012 for j in range(1, ny)]
    strap.append(Vector((grid[jx][ny].co.x, TANK[1] / 2 + 0.05, PAL + 0.02)))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=-0.008)
    k.add("Canvas", bm)
    # the rolled fold along the flap's edge
    roll = [tuple(grid[0][j].co + Vector((0.0, 0.0, 0.006))) for j in range(0, ny + 1, 2)]
    k.add("Canvas", s.tube(roll, 0.02, res=1, segments_per=2))
    # the cloth gathered round the outlet and taped
    ox, oy = ex - 0.26, 0.28
    k.add("Canvas", s.rcyl(0.05, 0.05, (ox, oy, zt + 0.9), seg=10, r=0.012, bevel_seg=1))
    k.add("Tape", s.rcyl(0.042, 0.03, (ox, oy, zt + 0.935), seg=10, r=0.0))
    # a ratchet strap over the middle, its hooks under the skid rails, the ratchet on the front
    sb = bmesh.new()
    rows = []
    side = Vector((0.025, 0, 0))   # the strap (50 mm webbing) runs across Y, its width along X
    for a in strap:
        rows.append((sb.verts.new(a - side), sb.verts.new(a + side)))
    for (a0, a1), (b0, b1) in zip(rows, rows[1:]):
        sb.faces.new((a0, a1, b1, b0))
    bmesh.ops.recalc_face_normals(sb, faces=sb.faces)
    bmesh.ops.solidify(sb, geom=sb.faces[:], thickness=0.003)
    k.add("Fabric", sb)
    mid = strap[2]
    k.add("Metal", s.rbox((0.06, 0.08, 0.03), (mid.x, mid.y - 0.01, mid.z + 0.01), r=0.004, seg=1, rot=(math.atan2(strap[3].z - strap[1].z, strap[3].y - strap[1].y), 0, 0)))
    for p in (strap[0], strap[-1]):
        k.add("Metal", s.rbox((0.038, 0.03, 0.05), (p.x, p.y, p.z + 0.02), r=0.004, seg=1))
    jerrycans(k, fallen=True)
    # the other can knocked over on its side
    c = bp.Kit()
    bp.jerrycan(c, (0, 0, 0), name="Rust")
    for name, bms in c.parts.items():
        for b in bms:
            bmesh.ops.rotate(b, cent=Vector(), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"), verts=b.verts)
            bmesh.ops.rotate(b, cent=Vector(), matrix=Matrix.Rotation(0.5, 3, "Z"), verts=b.verts)
            bmesh.ops.translate(b, vec=(-1.0, -0.62, 0.0905), verts=b.verts)
            k.add(name, b)
    k.export("bunker_diesel_covered")


# --------------------------------------------------------------------------- 9. the reactor frame

PAD = (2.4, 1.25, 0.1)        # the concrete pad
FX, FY, FH = 1.05, 0.56, 2.3   # the frame's uprights at x ±FX, y ±FY, their height above the pad
CRADLES = (-0.6, 0.0, 0.6)
CY = -0.27                     # the cradles' row, in front of the vessel
SEAT = 0.40                    # where a reactor part rests in its cradle
VY, VZ, VR, VL = 0.2, 0.95, 0.3, 0.65   # the vessel: axis along X at (VY, VZ), radius, half-length of its shell
MANWAY = -0.45                 # the manway's x on top of the vessel (the hood's core module bolts onto it)
NOZZLE_X = -VL - 0.27          # the cooling nozzles' flange faces on the left end (the cooling add-on bolts on here)
NOZZLE_Z = (VZ + 0.13, VZ - 0.13)
BOARD = (0.33, FY - 0.18, 1.5, 2.04)   # the switchboard: x centre, face y, bottom, top
LEDGER_TOP = PAD[2] + FH - 0.08        # the top ledgers' height (the hood sits on them)


def flange(k, loc, r, axis, bolts=8, name="Metal", t=0.035):
    """A pipe flange: a thick ring face and a circle of hex bolt heads."""
    k.add(name, s.rcyl(r, t, loc, axis=axis, seg=max(10, bolts * 2), r=0.0))
    c = Vector(loc)
    u, v = {"X": (Vector((0, 1, 0)), Vector((0, 0, 1))), "Y": (Vector((1, 0, 0)), Vector((0, 0, 1))),
            "Z": (Vector((1, 0, 0)), Vector((0, 1, 0)))}[axis.strip("-")]
    n = {"X": Vector((1, 0, 0)), "Y": Vector((0, 1, 0)), "Z": Vector((0, 0, 1))}[axis.strip("-")] * (-1 if axis.startswith("-") else 1)
    k.add("Dark", [s.rcyl(0.011, t + 0.012, c + (u * math.cos(TAU * i / bolts) + v * math.sin(TAU * i / bolts)) * (r - 0.018) + n * 0.003,
                          axis=axis.strip("-"), seg=6, r=0.0) for i in range(bolts)])


def cradle(k, x):
    """A padded cradle for one reactor part: four angle-iron legs on the pad, a square angle-iron ring, four leather
    pads round a 0.32 m opening, the seat plate with a pre-war contact socket."""
    zp = PAD[2]
    h = 0.17
    y = CY
    for sx in (-1, 1):   # a welded stand of 40 mm square tube: four legs, a ring under the seat
        for sy in (-1, 1):
            k.add("Metal", s.rbox((0.04, 0.04, SEAT - zp - 0.012), (x + sx * h, y + sy * h, (SEAT + zp) / 2 - 0.006), r=0.0, seg=1))
        k.add("Metal", s.rbox((0.04, 2 * h + 0.04, 0.04), (x + sx * h, y, SEAT - 0.032), r=0.0, seg=1))
        k.add("Metal", s.rbox((2 * h - 0.04, 0.04, 0.04), (x, y + sx * h, SEAT - 0.032), r=0.0, seg=1))
        k.add("Metal", s.rbox((0.04, 2 * h + 0.04, 0.012), (x + sx * h, y, zp + 0.1), r=0.0, seg=1))   # a strap low down between the legs
    k.add("Metal", s.rbox((0.36, 0.36, 0.012), (x, y, SEAT - 0.006), r=0.0, seg=1))                       # the seat plate
    for sx in (-1, 1):   # the leather pads either side (the part is slid in from the front)
        k.add("Leather", s.rbox((0.06, 0.28, 0.1), (x + sx * 0.155, y, SEAT + 0.05), r=0.022, seg=1))
    k.add("Graphite", s.rcyl(0.09, 0.016, (x, y, SEAT + 0.006), seg=12, r=0.0))              # the socket
    k.add("Copper", [s.rcyl(0.009, 0.014, (x + 0.05 * math.cos(a), y + 0.05 * math.sin(a), SEAT + 0.016), seg=6, r=0.0)
                     for a in (0.5, 0.5 + TAU / 3, 0.5 + 2 * TAU / 3)])


def knife_switch(k, x, z):
    """A big knife switch on the board (its face at BOARD y): a slate base, two copper jaws at the top, the hinge at the
    bottom, a twin copper blade closed into the jaws, a crossbar with its insulated handle."""
    y = BOARD[1]
    k.add("Dark", s.rbox((0.13, 0.02, 0.28), (x, y - 0.008, z), r=0.006, seg=1))
    for sx in (-1, 1):
        bx = x + sx * 0.03
        k.add("Copper", s.rbox((0.012, 0.05, 0.04), (bx, y - 0.04, z + 0.09), r=0.0, seg=1))      # the jaw
        k.add("Copper", s.rbox((0.014, 0.05, 0.03), (bx, y - 0.04, z - 0.1), r=0.0, seg=1))       # the hinge clip
        k.add("Copper", s.rbox((0.006, 0.012, 0.22), (bx, y - 0.05, z), r=0.0, seg=1))            # the blade
    k.add("Composite", s.rbox((0.1, 0.02, 0.02), (x, y - 0.06, z + 0.04), r=0.006, seg=1))         # the crossbar
    k.add("Rubber", s.rcyl(0.016, 0.1, (x, y - 0.11, z + 0.04), axis="Y", seg=8, r=0.0))   # the handle
    k.add("Copper", s.rbox((0.012, 0.012, 0.06), (x, y - 0.02, z - 0.15), r=0.0, seg=1))          # the busbar stub below


def vessel(k):
    """The reactor's body: a horizontal pressure vessel on two saddles — rolled shell with a girth seam, dished ends
    behind bolted flanges, a manway with a bolted lid on top, a relief valve, two gauges, three feed nozzles toward the
    cradles, the cooling nozzles on its left end, terminal posts on its back."""
    shell = s.rcyl(VR, 2 * VL, (0, VY, VZ), axis="X", seg=24, r=0.0)
    s.groove(shell, "X", 0.0, width=0.01, depth=0.004)          # the girth weld between two rolled courses
    k.add("Enamel", shell)
    for sx in (-1, 1):
        flange(k, (sx * (VL + 0.015), VY, VZ), VR + 0.045, "X", bolts=6, name="Metal", t=0.05)
        head = s.lathe([(VR - 0.01, 0.0), (VR - 0.03, 0.05), (VR * 0.72, 0.105), (0.0, 0.145)], seg=24,
                       axis="X" if sx > 0 else "-X", loc=(sx * (VL + 0.035), VY, VZ))
        k.add("Enamel", head)
    # the saddles: square-tube legs on base plates, a curved cradle plate (a strap under the shell), a timber pad
    for x in (-0.42, 0.42):
        for sy in (-1, 1):
            y = VY + sy * 0.2
            k.add("Metal", s.rbox((0.06, 0.06, VZ - VR - PAD[2] + 0.04), (x, y, (PAD[2] + VZ - VR) / 2 + 0.01), r=0.004, seg=1))
            k.add("Metal", s.rbox((0.12, 0.12, 0.01), (x, y, PAD[2] + 0.005), r=0.003, seg=1))
        k.add("Metal", s.rbox((0.08, 0.5, 0.05), (x, VY, VZ - VR - 0.01), r=0.004, seg=1))
        k.add("Wood", s.rbox((0.1, 0.34, 0.04), (x, VY, VZ - VR + 0.006), r=0.004, seg=1))
        k.add("Metal", bp.angle_iron((x, VY - 0.2, PAD[2] + 0.06), (x, VY + 0.2, VZ - VR - 0.1), 0.035))       # a brace
    # the manway on top: neck, flange and lid with bolts, a lifting lug
    zt = VZ + VR - 0.02
    k.add("Enamel", s.rcyl(0.16, 0.12, (MANWAY, VY, zt + 0.06), seg=20, r=0.0))
    flange(k, (MANWAY, VY, zt + 0.13), 0.2, "Z", bolts=8, t=0.035)
    k.add("Metal", s.rcyl(0.2, 0.025, (MANWAY, VY, zt + 0.16), seg=24, r=0.006, bevel_seg=1))
    k.add("Metal", s.tube([(MANWAY - 0.05, VY, zt + 0.17), (MANWAY - 0.03, VY, zt + 0.22), (MANWAY + 0.03, VY, zt + 0.22), (MANWAY + 0.05, VY, zt + 0.17)],
                          0.01, res=1, segments_per=2))
    # the relief valve and its vent pipe; two gauges on stalks, facing the room
    k.add("Metal", s.lathe([(0.03, 0.0), (0.035, 0.04), (0.05, 0.06), (0.05, 0.12), (0.03, 0.14), (0.015, 0.2), (0.0, 0.2)], seg=12, loc=(0.05, VY, zt)))
    k.add("Rust", s.tube([(0.05, VY, zt + 0.19), (0.05, VY + 0.02, zt + 0.35), (0.1, VY + 0.12, zt + 0.42)], 0.016, res=1, segments_per=3))
    for x, ang in ((-0.15, 0.7), (0.25, 0.3)):
        base = Vector((x, VY - VR * 0.6, VZ + VR * 0.8))
        top = base + Vector((0, -0.09, 0.08))
        k.add("Metal", bp.rod(base - Vector((0, -0.02, 0.02)), top, 0.01, 8))
        gauge(k, (x, top.y - 0.012, top.z + 0.05), r=0.06, face="Amber", bezel="Graphite", angle=ang)
    # three feed nozzles on the front, low: a flanged pipe from each cradle's back up into the shell
    for x in CRADLES:
        n = Vector((0, -0.6, -0.8))
        p0 = Vector((x, VY, VZ)) + n * (VR - 0.02)
        p1 = Vector((x, VY, VZ)) + n * (VR + 0.06)
        k.add("Metal", bp.rod(p0, p1, 0.045, 12))
        k.add("Metal", s.place(s.rcyl(0.07, 0.03, (0, 0, 0), seg=12, r=0.0), p1, (math.atan2(0.6, 0.8), 0, 0)))
        pts = spline([p1 + n * 0.01, p1 + n * 0.1 + Vector((0, 0, -0.04)), (x, CY + 0.13, SEAT + 0.24), (x, CY + 0.13, SEAT + 0.04)], 0.07)
        k.add("Metal", sweep(pts, [0.038] * len(pts), seg=8))
        k.add("Metal", s.rcyl(0.06, 0.03, (x, CY + 0.13, SEAT + 0.1), seg=12, r=0.0))
    # the cooling nozzles on the left end, their flange faces where the cooling loop bolts on
    for z in NOZZLE_Z:
        k.add("Metal", bp.rod((-VL - 0.1, VY, z), (NOZZLE_X + 0.02, VY, z), 0.03, 10))
        flange(k, (NOZZLE_X + 0.017, VY, z), 0.06, "X", bolts=4, t=0.03)
    # terminal posts on the back: insulators with busbars up to the switches
    for i, x in enumerate((0.13, 0.33, 0.53)):
        a = Vector((x, VY + VR * 0.55, VZ + VR * 0.84))
        k.add("Composite", s.lathe([(0.03, 0.0), (0.04, 0.02), (0.025, 0.04), (0.038, 0.06), (0.0, 0.085)], seg=8, loc=tuple(a - Vector((0, 0, 0.01)))))
        sw = Vector((BOARD[0] + (-0.25, 0.0, 0.25)[i], BOARD[1] - 0.02, BOARD[2] + 0.24 - 0.18))
        k.add("Copper", s.tube([tuple(a + Vector((0, 0, 0.07))), (a.x, a.y, sw.z - 0.12), (sw.x, sw.y + 0.01, sw.z - 0.06), tuple(sw)], 0.009, res=0, smooth=False))


def bunker_reactor_frame():
    """The reactor (generator room, parts 0–3): a pressure vessel the team mounted in a scaffold frame, fed by three
    padded cradles for the reactor parts.

    The real thing: a cast concrete pad 2.4 x 1.25 x 0.1 m; a scaffold frame of 48 mm tube on it (uprights 2.3 m,
    ledgers, transoms, couplers, base plates). The hero is a salvaged horizontal pressure vessel (0.6 m bore, 1.6 m with
    its dished ends) on two square-tube saddles with timber pads: girth weld, bolted end flanges, a manway with a bolted
    lid on top (the core module bolts on there at level 3), a relief valve with its vent, two amber pressure gauges on
    stalks, three flanged feed pipes running down to the cradles, two cooling nozzles on its left end (the cooling loop
    bolts on at level 2), insulated terminal posts on its back with copper busbars up to the switchboard — rusty sheet on
    the back ledgers carrying three knife switches (closed) and three amber meters. The three cradles stand in a row in
    front (centres at x -0.6, 0, 0.6, y -0.27; a part rests on the seat plate at 0.4 m between leather pads).
    Reads from 3–5 m: the big drum lying in the tube cage, its flanges and manway, the three pipes dropping to the dark
    cradles, the rusty board with copper blades above it, the amber dials.
    """
    k = bp.Kit()
    pw, pd, ph = PAD
    k.add("Concrete", s.rbox((pw, pd, ph), (0, 0, ph / 2), r=0.025, seg=1))
    zp = ph
    for x in (-FX, FX):
        for y in (-FY, FY):
            k.add("Galv", bp.rod((x, y, zp + 0.01), (x, y, zp + FH), TUBE, 8))
            k.add("Metal", s.rbox((0.15, 0.15, 0.008), (x, y, zp + 0.004), r=0.0, seg=1))
            k.add("Dark", s.rcyl(TUBE + 0.003, 0.016, (x, y, zp + FH - 0.004), seg=8, r=0.0))
    ledgers = {-FY: (0.12, FH - 0.08), FY: (0.12, BOARD[2] - zp - 0.04, BOARD[3] - zp - 0.06, FH - 0.08)}
    for y, zs in ledgers.items():
        for z in zs:
            if y < 0 and z == 0.12:   # the front bottom rail: salvaged 50 mm square tube on bolted plate clamps
                k.add("Metal", s.rbox((2 * FX + 0.14, 0.05, 0.05), (0, y - TUBE - 0.025, zp + z), r=0.0, seg=1))
                for x in (-FX, FX):
                    k.add("Metal", s.rbox((0.07, 0.11, 0.08), (x, y - 0.03, zp + z), r=0.004, seg=1))
                continue
            thin = y > 0 and 0.12 < z < FH - 0.08                          # the board's rails: lighter 34 mm tube
            r_ = TUBE * 0.7 if thin else TUBE
            tilt = 0.007 if (y > 0 and z == ledgers[FY][1]) else 0.0     # (one ledger clamped a little off level)
            k.add("Galv" if not thin else "Metal", bp.rod((-FX - 0.07, y, zp + z - tilt), (FX + 0.07, y, zp + z + tilt), r_, 8))
            for x in (-FX, FX):
                k.add("Metal", s.rcyl(TUBE + 0.01, 0.065, (x, y, zp + z), seg=8, r=0.0))
                if y < 0:   # the coupler's T-bolt toward the room
                    k.add("Metal", s.rcyl(0.009, 0.04, (x, y - TUBE - 0.018, zp + z), axis="Y", seg=6, r=0.0))
    for sx in (-1, 1):   # plywood gussets screwed across the front top corners against racking
        k.add("Plywood", s.rbox((0.26, 0.018, 0.1), (sx * (FX - 0.11), -FY - TUBE - 0.005, zp + FH - 0.19), r=0.0, seg=1, rot=(0, sx * 0.785, 0)))
    for x in (-FX, FX):   # the end transoms at the bottom: angle iron bolted across
        k.add("Metal", bp.angle_iron((x, -FY - 0.07, zp + 0.12 + TUBE + 0.002), (x, FY + 0.07, zp + 0.12 + TUBE + 0.002), 0.05, t=0.005))
        k.add("Metal", s.rbox((0.04, 2 * FY + 0.14, 0.04), (x, 0, LEDGER_TOP + TUBE + 0.018), r=0.003, seg=1))   # square-tube top rails
    # a timber batten screwed across the +X end from the bottom of one upright to the top of the other, against racking
    bz0, bz1 = zp + 0.25, zp + FH - 0.15
    k.add("Wood", s.rbox((0.03, 0.07, math.hypot(2 * FY, bz1 - bz0)), (FX + TUBE + 0.013, 0.0, (bz0 + bz1) / 2), r=0.004, seg=1,
                         rot=(math.atan2(2 * FY, bz1 - bz0), 0, 0)))
    for x in CRADLES:
        cradle(k, x)
    vessel(k)
    # the switchboard: a backboard of rusty sheet hung on the back ledgers by brackets, its drip roof, rivets
    bx, by, bz0, bz1 = BOARD
    bw = 0.84
    k.add("Rust", s.rbox((bw, 0.012, bz1 - bz0), (bx, by + 0.006, (bz0 + bz1) / 2), r=0.004, seg=1))
    for sx in (-1, 1):
        k.add("Rust", s.rbox((0.012, 0.06, bz1 - bz0), (bx + sx * bw / 2, by + 0.03, (bz0 + bz1) / 2), r=0.003, seg=1))
        for z in (bz0 - 0.04, bz1 - 0.06):
            k.add("Metal", s.rbox((0.04, FY - by + 0.02, 0.03), (bx + sx * 0.32, (by + FY) / 2 + 0.01, z), r=0.004, seg=1))
    k.add("Rust", s.rbox((bw + 0.04, 0.08, 0.014), (bx, by + 0.03, bz1 + 0.004), r=0.003, seg=1, rot=(-0.15, 0, 0)))
    k.add("Dark", [s.rcyl(0.008, 0.006, (bx + sx * (bw / 2 - 0.025), by - 0.002, z), axis="Y", seg=6, r=0.0) for sx in (-1, 1) for z in (bz0 + 0.04, bz1 - 0.04)])
    for i, dx in enumerate((-0.25, 0.0, 0.25)):
        knife_switch(k, bx + dx, bz0 + 0.24)
        gauge(k, (bx + dx, by - 0.012, bz1 - 0.12), r=0.05, face="Amber", bezel="Graphite", angle=0.9 - 0.3 * i)
    bp.amber_pip(k, (bx + 0.36, by - 0.004, bz1 - 0.05), 0.009)
    # the main cable out of the board's top to the ceiling
    k.add("Rubber", s.tube([(bx + 0.3, by + 0.02, bz1 - 0.04), (FX - 0.1, FY + 0.05, bz1 + 0.1), (FX + 0.05, FY + 0.1, FH), (FX + 0.25, FY + 0.05, CEILING - 0.05)],
                           0.02, res=1, segments_per=3))
    k.add("Metal", s.rbox((0.12, 0.12, 0.01), (FX + 0.25, FY + 0.05, CEILING - 0.005), r=0.0, seg=1))   # the ceiling gland plate
    k.add("Dark", s.rcyl(0.03, 0.06, (FX + 0.25, FY + 0.05, CEILING - 0.04), seg=8, r=0.0))
    k.export("bunker_reactor_frame")


# --------------------------------------------------------------------------- 10. the cooling loop (level 2)

def pipe_run(points, r, bend=0.06):
    """A rigid pipe through the corner points with tight rounded bends (radius ~`bend`): straight runs, not loops."""
    P = [Vector(p) for p in points]
    path = [P[0]]
    for a, b, c in zip(P, P[1:], P[2:]):
        path += [b + (a - b).normalized() * min(bend, (a - b).length / 2), b + (c - b).normalized() * min(bend, (c - b).length / 2)]
    path.append(P[-1])
    pts = spline(path, 0.03)      # through the bend pairs: straight between them, a short arc inside each
    return sweep(pts, [r] * len(pts), seg=8)


def bunker_reactor_cooling():
    """An add-on for bunker_reactor_frame (parts 2): a cooling loop made from a car radiator and its fan, piped to the
    vessel's two nozzles on its left end.

    The real thing: a car's crossflow radiator (core 0.6 x 0.4 m, 40 mm deep, plastic end tanks, filler cap) bolted
    upright on an angle-iron stand left of the frame, its electric fan in a plastic shroud on the back; a pre-war pump
    module on the stand's shelf; 28 mm copper pipe in clamped straight runs with tight bends — the hot line from the
    vessel's upper nozzle over to the radiator's top tank, the cold line from the bottom tank through the pump back to
    the lower nozzle — flanges bolted to the vessel's nozzle flanges, rubber hose sleeves with clamps at the radiator,
    a pipe stand with U-clamps on the pad. Same origin as the frame.
    Reads from 3–5 m: the dark finned panel standing beside the frame with the round fan behind it, two copper lines
    running level into the drum's end.
    """
    k = bp.Kit()
    rx, ry, rw, rh = -1.62, VY, 0.62, 0.42       # the radiator's centre x, y, core width, core height
    zc = VZ                                     # core centre height (the nozzles are at VZ ± 0.13)
    zs = zc - rh / 2 - 0.03                     # the stand's top
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.add("Metal", bp.angle_iron((rx + sx * 0.28, ry + sy * 0.16, 0.0), (rx + sx * 0.28, ry + sy * 0.16, zs), 0.04,
                                         flip=math.atan2(sy, sx) - math.pi * 0.75))
    for z in (0.18, zs - 0.02):
        for sy in (-1, 1):
            k.add("Metal", bp.angle_iron((rx - 0.3, ry + sy * 0.16, z), (rx + 0.3, ry + sy * 0.16, z), 0.04))
    k.add("Plywood", s.rbox((0.58, 0.34, 0.018), (rx, ry, 0.2), r=0.003, seg=1))
    # the brackets the radiator stands in: they touch the side tanks and the stand's top rails
    for sx in (-1, 1):
        k.add("Metal", s.rbox((0.08, 0.36, 0.03), (rx + sx * (rw / 2 + 0.03), ry, zs), r=0.004, seg=1))
    k.add("Dark", s.rbox((rw, 0.04, rh), (rx, ry - 0.04, zc), r=0.004, seg=1))
    for i in range(12):
        k.add("Metal", s.rbox((rw - 0.01, 0.006, 0.006), (rx, ry - 0.062, zc - rh / 2 + 0.02 + i * (rh - 0.04) / 11), r=0.0, seg=1))
    for sx in (-1, 1):
        k.add("Graphite", s.rbox((0.06, 0.07, rh + 0.06), (rx + sx * (rw / 2 + 0.028), ry - 0.04, zc), r=0.014, seg=2))
    k.add("Metal", s.rcyl(0.022, 0.03, (rx + rw / 2 + 0.028, ry - 0.04, zc + rh / 2 + 0.04), seg=12, r=0.004, bevel_seg=1))
    k.add("Graphite", s.rbox((rw - 0.02, 0.05, rh - 0.01), (rx, ry + 0.005, zc), r=0.02, seg=2))
    k.add("Graphite", s.rcyl(0.18, 0.06, (rx, ry + 0.05, zc), axis="Y", seg=20, r=0.01, bevel_seg=1))
    k.add("Dark", s.rcyl(0.06, 0.08, (rx, ry + 0.09, zc), axis="Y", seg=14, r=0.01, bevel_seg=1))
    for a in range(4):   # the motor's struts (a cross of four, 45° apart)
        k.add("Graphite", s.rbox((0.012, 0.012, 0.34), (rx, ry + 0.085, zc), r=0.003, seg=1, rot=(0, a * math.pi / 4 + 0.4, 0)))
    # the pump on the shelf
    px = rx + 0.1
    k.add("Composite", s.rbox((0.18, 0.14, 0.14), (px, ry, 0.28), r=0.03, seg=2))
    k.add("Graphite", s.rcyl(0.05, 0.08, (px - 0.13, ry, 0.28), axis="X", seg=14, r=0.008, bevel_seg=1))
    bp.amber_pip(k, (px + 0.03, ry - 0.072, 0.3), 0.006)
    # the necks on the right tank, and the two copper lines with tight bends
    xt = rx + rw / 2 + 0.058
    hot, cold = NOZZLE_Z
    neck_top, neck_bot = (xt + 0.05, ry - 0.04, zc + 0.13), (xt + 0.05, ry - 0.04, zc - 0.13)
    for p in (neck_top, neck_bot):
        k.add("Graphite", bp.rod((xt - 0.01, p[1], p[2]), (p[0], p[1], p[2]), 0.018, 10))
        k.add("Rubber", s.rcyl(0.022, 0.08, (p[0] + 0.03, p[1], p[2]), axis="X", seg=10, r=0.004, bevel_seg=1))
        k.add("Metal", s.rcyl(0.025, 0.012, (p[0] + 0.05, p[1], p[2]), axis="X", seg=10, r=0.0))
    xn = NOZZLE_X - 0.015
    xr = neck_top[0] + 0.05
    k.add("Copper", pipe_run([(xr - 0.02, ry - 0.04, hot), (xr + 0.12, ry - 0.04, hot), (xr + 0.12, ry - 0.04, hot + 0.3),
                              (xn - 0.2, VY, hot + 0.3), (xn - 0.2, VY, hot), (xn + 0.01, VY, hot)], 0.014))
    k.add("Copper", pipe_run([(xn + 0.01, VY, cold), (xn - 0.15, VY, cold), (xn - 0.15, VY - 0.2, cold), (xn - 0.15, VY - 0.2, 0.28),
                              (px + 0.2, VY - 0.2, 0.28), (px + 0.2, ry, 0.28), (px + 0.09, ry, 0.28)], 0.014))
    k.add("Copper", pipe_run([(px - 0.17, ry, 0.28), (px - 0.24, ry, 0.28), (px - 0.24, ry - 0.12, 0.28), (xr + 0.06, ry - 0.12, 0.28),
                              (xr + 0.06, ry - 0.04, cold), (xr - 0.02, ry - 0.04, cold)], 0.014))
    for z in (hot, cold):   # the loop's flanges bolted to the vessel's nozzle flanges
        flange(k, (xn - 0.005, VY, z), 0.06, "X", bolts=4, t=0.02)
    # a pipe stand on the pad carrying the cold line, U-clamps
    sxp = -FX - 0.02
    k.add("Metal", bp.angle_iron((sxp, VY - 0.2, PAD[2]), (sxp, VY - 0.2, 0.26), 0.035))
    k.add("Metal", s.rbox((0.1, 0.1, 0.008), (sxp, VY - 0.2, PAD[2] + 0.004), r=0.003, seg=1))
    k.add("Metal", s.rcyl(0.022, 0.03, (sxp, VY - 0.2, 0.28), axis="X", seg=10, r=0.0))
    k.export("bunker_reactor_cooling", snap=0)


# --------------------------------------------------------------------------- 11. the hood and the core module (level 3)

def sheet_quad(corners, t=0.01):
    """A flat sheet through four corners (in order), solidified: a bent-sheet panel of any slope."""
    bm = bmesh.new()
    vs = [bm.verts.new(c) for c in corners]
    bm.faces.new(vs)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=t)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)   # a lone face's winding is arbitrary: point the shell outward
    return bm


def bunker_reactor_hood():
    """An add-on for bunker_reactor_frame (parts 3): the core module bolted onto the vessel's manway, an extraction
    hood over the frame piped to it, and a work-light bar.

    The real thing: the core module — a pre-war sealed unit (off-white composite drum with big radii, graphite bands
    and heat-sink ribs, an amber window onto the core, status pips) bolted onto the manway lid on its own flange ring;
    from its top a vent stack rises into the hood. The hood is bent from galvanised sheet — two lapped sheets sloping up
    to the wall on the frame's top ledgers, a lip bent down at the front, side cheeks, rivets — with a sheet plenum over
    the stack and a corrugated flex duct to the ceiling; a work-light bar (steel channel, warm bulbs in cages) chained
    under the lip. Cables from the module to the switchboard. Same origin as the frame.
    Reads from 3–5 m: the sheet roof closing the cage, the pale drum standing on the vessel with its amber slot and
    the stack up into the hood, the warm light bar.
    """
    k = bp.Kit()
    zr = LEDGER_TOP + TUBE                    # the top ledgers' top
    ztop = PAD[2] + FH + 0.012                # the uprights' caps: the hood clears them
    yf, yb, zf, zb_ = -FY - 0.1, FY + 0.08, ztop + 0.006, ztop + 0.24
    T = 0.006                                 # 6 mm sheet (a cut-down container roof panel)
    for x0, x1, dz in ((-1.2, 0.03, 0.0), (-0.03, 1.2, T + 0.001)):   # two sheets, the right one lapped over the left
        k.add("Galv", sheet_quad([(x0, yf, zf + dz), (x1, yf, zf + dz), (x1, yb, zb_ + dz), (x0, yb, zb_ + dz)], T))
    k.add("Galv", sheet_quad([(-1.2, yf, zf + 0.002), (1.2, yf, zf + 0.002), (1.2, yf - 0.06, zf - 0.16), (-1.2, yf - 0.06, zf - 0.16)], T))
    for sx in (-1, 1):
        x = sx * 1.2
        k.add("Galv", sheet_quad([(x, yf, zf - 0.005), (x, yb, zb_ - 0.005), (x, yb, zf - 0.06), (x, yf, zf - 0.1)], T))
    # folded edges: a hemmed bead along the lip's bottom, a turned-up back edge, beads down the cheeks' fronts
    k.add("Galv", s.rbox((2.42, 0.03, 0.03), (0, yf - 0.06, zf - 0.165), r=0.008, seg=1))
    k.add("Galv", s.rbox((2.42, 0.03, 0.06), (0, yb + 0.012, zb_ + 0.02), r=0.006, seg=1))
    k.add("Galv", sheet_quad([(-1.2, yb + 0.004, zb_ + 0.01), (1.2, yb + 0.004, zb_ + 0.01), (1.2, yb + 0.02, zb_ - 0.2), (-1.2, yb + 0.02, zb_ - 0.2)], T))   # the back apron
    for sx in (-1, 1):
        k.add("Galv", s.rbox((0.025, 0.03, 0.12), (sx * 1.2, yf - 0.01, zf - 0.05), r=0.006, seg=1))
    k.add("Metal", bp.rivets([(x, yf - 0.035, zf - 0.09) for x in (-1.0, -0.6, -0.2, 0.2, 0.6, 1.0)], 0.007))
    # welded brackets: at each upright an angle-iron post clamped beside it up to the sheet, a gusset plate welded under
    for sx in (-1, 1):
        for y in (-FY, FY):
            zu = zf + (y - yf) / (yb - yf) * (zb_ - zf)
            x = sx * (FX - TUBE - 0.025)
            k.add("Metal", bp.angle_iron((x, y, zr - 0.25), (x, y, zu), 0.05, t=0.006, flip=math.pi / 2 if sx > 0 else 0.0))
            k.add("Metal", s.rbox((0.05, 0.08, 0.07), (x, y, zr - 0.2), r=0.004, seg=1))      # the clamp to the ledger
            k.add("Metal", s.rbox((0.006, 0.16, 0.16), (x - sx * 0.01, y, zu - 0.06), r=0.0, seg=1, rot=(0.785, 0, 0)))   # the gusset
            k.add("Metal", s.rbox((0.1, 0.12, 0.01), (x, y, zu - 0.005), r=0.0, seg=1))     # the welded seat plate
    # the core module on the manway: its flange ring, the drum, bands, ribs, window, pips
    zm = VZ + VR - 0.02 + 0.16 + 0.0125        # the manway lid's top
    k.add("Metal", s.rcyl(0.21, 0.03, (MANWAY, VY, zm + 0.013), seg=24, r=0.004, bevel_seg=1))
    k.add("Dark", [s.rcyl(0.011, 0.05, (MANWAY + 0.185 * math.cos(TAU * i / 8), VY + 0.185 * math.sin(TAU * i / 8), zm + 0.025), seg=6, r=0.0) for i in range(8)])
    H_ = 0.5
    drum = s.loft([(0.0, 0.17, 0.17, 2.3), (0.04, 0.19, 0.19, 2.3), (H_ - 0.05, 0.19, 0.19, 2.3), (H_, 0.15, 0.15, 2.3)], seg=24, loc=(MANWAY, VY, zm + 0.025))
    s.groove(drum, "Z", zm + 0.025 + H_ * 0.5, width=0.012, depth=0.006)
    k.add("Composite", drum)
    for z in (zm + 0.07, zm + H_ - 0.03):
        k.add("Graphite", s.rcyl(0.197, 0.05, (MANWAY, VY, z), seg=24, r=0.006, bevel_seg=1))
    for i in range(8):   # heat-sink ribs round its back half
        a = math.pi * (0.15 + 0.7 * i / 7)
        k.add("Graphite", s.rbox((0.03, 0.012, 0.28), (MANWAY + 0.195 * math.cos(a), VY + 0.195 * math.sin(a), zm + 0.29), r=0.003, seg=1, rot=(0, 0, a + math.pi / 2)))
    k.add("Graphite", s.rbox((0.13, 0.04, 0.32), (MANWAY, VY - 0.18, zm + 0.29), r=0.03, seg=2))
    k.add("Screen", s.rbox((0.09, 0.03, 0.18), (MANWAY, VY - 0.195, zm + 0.33), r=0.025, seg=2))
    for i in range(3):   # the status pips in a row under the window
        bp.amber_pip(k, (MANWAY - 0.03 + i * 0.03, VY - 0.2, zm + 0.18), 0.006)
    # the vent stack from the module's top into the plenum, the plenum, the flex duct
    ztop = zm + 0.025 + H_
    zp = zf + (VY - yf) / (yb - yf) * (zb_ - zf)      # the hood's underside over the stack
    k.add("Metal", bp.rod((MANWAY, VY, ztop - 0.02), (MANWAY, VY, zp + 0.05), 0.07, 14))
    k.add("Metal", s.rcyl(0.085, 0.03, (MANWAY, VY, ztop + 0.01), seg=14, r=0.004, bevel_seg=1))
    k.add("Galv", s.rbox((0.42, 0.34, 0.18), (MANWAY, VY, zp + 0.1), r=0.01, seg=1))
    k.add("Galv", flex_hose([(MANWAY, VY, zp + 0.18), (MANWAY + 0.02, VY + 0.08, zp + 0.4), (MANWAY + 0.08, VY + 0.18, CEILING - 0.2), (MANWAY + 0.1, VY + 0.2, CEILING - 0.02)],
                            0.1, pitch=0.06, seg=10))
    k.add("Metal", s.rbox((0.3, 0.3, 0.012), (MANWAY + 0.1, VY + 0.2, CEILING - 0.006), r=0.003, seg=1))
    # cables from the module to the switchboard's side
    for i in range(2):
        k.add("Rubber", s.tube([(MANWAY + 0.15, VY + 0.12, zm + 0.12 + 0.05 * i), (MANWAY + 0.4, VY + 0.25, zm + 0.1), (BOARD[0] - 0.44, BOARD[1] + 0.03, BOARD[2] + 0.1 + 0.05 * i)],
                               0.012, res=1, segments_per=3))
    # the work-light bar chained under the front lip
    zb = zr - 0.32
    k.add("Metal", s.rbox((1.4, 0.06, 0.05), (0, -FY - 0.04, zb), r=0.006, seg=1))
    for x in (-0.6, -0.3, 0.0, 0.3, 0.6):
        k.add("Glow", s.ball(0.03, (x, -FY - 0.04, zb - 0.05), seg=8))
        k.add("Metal", [bp.rod((x + 0.027 * math.cos(a), -FY - 0.04 + 0.027 * math.sin(a), zb - 0.02), (x + 0.027 * math.cos(a), -FY - 0.04 + 0.027 * math.sin(a), zb - 0.09), 0.002, 4)
                        for a in (0.0, TAU / 3, 2 * TAU / 3)])
    for x in (-0.65, 0.65):
        k.add("Metal", [s.rcyl(0.012, 0.004, (x, -FY - 0.04, zb + 0.04 + 0.022 * q), axis="X" if q % 2 else "Y", seg=6, r=0.0) for q in range(13)])
        zh = zf + (0.06 / (yb - yf)) * (zb_ - zf)          # the hood's underside over the chain
        k.add("Metal", s.rbox((0.03, 0.03, zh - zb - 0.3 + 0.01), (x, -FY - 0.04, (zh + zb + 0.3) / 2), r=0.0, seg=1))   # the eye bolt it hangs on
    k.add("Rubber", s.tube([(0.7, -FY - 0.04, zb), (0.85, -FY - 0.02, zb + 0.15), (FX, -FY, zr - 0.08)], 0.006, res=1, segments_per=3))
    k.export("bunker_reactor_hood", snap=0)


if __name__ == "__main__":
    bp.run([bunker_diesel, bunker_diesel_covered, bunker_reactor_frame, bunker_reactor_cooling, bunker_reactor_hood])
