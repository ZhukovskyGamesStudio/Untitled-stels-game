"""Under the houses (Docs/BunkerCamp.md §4.7): the AI's courier cart by the reactor parts handed in (0, 1, 2), the stall
kiosk the AI runs remotely and the machines inside it — the map plotter (levels 1–3), the trader's sorting hopper with
its scale (levels 2–3) and the sealed pre-war crate (level 3).

Every level is a whole model (the builder swaps the model, it does not stack add-ons). The kiosk's machines share the
kiosk's origin: place a machine at the kiosk's own transform and it stands behind the counter, clear of the AI screen.

Run: blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_courier.py -- <root> [only,names]
"""
import math
import os
import random
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bunker_parts as bp  # noqa: E402
import shapes as s  # noqa: E402
from bunker_common import band, rb, rivets, torus  # noqa: E402

TAU = math.tau
rod, sheet = bp.rod, bp.sheet


# --------------------------------------------------------------------------- courier parts

def wheel(k, loc, side):
    """An industrial castor-type wheel Ø 0.26 × 0.085: a solid rubber tyre with a squarish section on a graphite
    pressed hub with five bolts and a cap; `side` = −1/+1, which way the hub's face looks (outward)."""
    x, y, z = loc
    k.add("Rubber", torus(0.098, 0.034, 0.043, (x, y, z), axis="X", seg=16, minor=6, n=3.0))
    k.add("Graphite", s.lathe([(0.0, -0.036), (0.072, -0.036), (0.08, -0.026), (0.08, 0.026), (0.072, 0.036), (0.03, 0.04), (0.0, 0.042)],
                              seg=16, axis="X" if side > 0 else "-X", loc=(x, y, z)))
    for i in range(4):
        a = TAU * i / 4 + 0.4
        k.add("Metal", s.rcyl(0.007, 0.012, (x + side * 0.038, y + 0.045 * math.cos(a), z + 0.045 * math.sin(a)), axis="X", seg=6, r=0.0))
    k.add("Metal", s.rcyl(0.022, 0.014, (x + side * 0.042, y, z), axis="X", seg=10, r=0.0))


def mast_camera(k, loc, yaw=0.0, mast=True):
    """The AI's eye on a stick: a pan-tilt head (graphite), a hooded composite camera body, a glass lens and an amber
    lamp beside it. loc is the top of the mast."""
    x, y, z = loc
    c, sn = math.cos(yaw), math.sin(yaw)

    def P(lx, ly, lz):
        return (x + lx * c - ly * sn, y + lx * sn + ly * c, z + lz)
    k.add("Graphite", s.rcyl(0.03, 0.04, P(0, 0, 0.02), seg=10, r=0.005, bevel_seg=1))             # the pan base
    k.add("Graphite", rb((0.075, 0.03, 0.06), P(0, 0, 0.06), r=0.008, rot=(0, 0, yaw)))           # the yoke
    k.add("Composite", rb((0.085, 0.19, 0.085), P(0, -0.03, 0.1), r=0.024, seg=2, rot=(0.12, 0, yaw)))
    k.add("Graphite", rb((0.1, 0.07, 0.012), P(0, -0.1, 0.152), r=0.004, rot=(0.12, 0, yaw)))      # the hood
    k.add("Graphite", s.rcyl(0.03, 0.03, P(0, -0.13, 0.095), axis="Y", seg=10, r=0.005, bevel_seg=1, rot=(0, 0, yaw)))
    k.add("Glass", s.rcyl(0.022, 0.008, P(0, -0.146, 0.095), axis="Y", seg=10, r=0.002, bevel_seg=1, rot=(0, 0, yaw)))
    k.add("Graphite", s.rcyl(0.012, 0.014, P(0.032, -0.118, 0.13), axis="Y", seg=10, r=0.003, bevel_seg=1, rot=(0, 0, yaw)))
    k.add("Amber", s.place(s.ball(0.009, seg=6, scale=(1, 0.6, 1)), P(0.032, -0.126, 0.13)))


def courier(level):
    """A pre-war sidewalk delivery robot the AI drives through the sewers, rebuilt as the reactor parts come in. The
    base: an off-white composite shell (0.62 × 0.92, 0.42 high) with big radii, a dark sensor band, a graphite skirt,
    industrial wheels Ø 0.26 in graphite arches, a speaker grille in the nose, a whip antenna on a spring.
    Level 0 — the bare scavenged chassis: one wooden crate strapped straight onto the deck with two ratchet straps, a
    short galvanised mast (1.0 m) with the AI's camera.
    Level 1 — a welded cargo cage of 27 mm tube rising 0.5 m over the deck, the crate inside with a padded cradle on
    it for a reactor part, canvas panniers hung on both sides, the mast raised to 1.55 m with a caged work lamp, a
    second camera low at the front.
    Level 2 — the heavy hauler: six wheels, rusty armour plates bolted along both sides over the wheels, a riveted
    steel lid closed on the cage with an amber latch lamp, a folded manipulator arm lying on the lid, a dish antenna
    on the mast, a car headlamp as a work light.
    From 6 m: 0 a low white cart with a box; 1 a tall open cage with bags on its flanks and a taller mast; 2 a long,
    armoured, six-wheeled box with an arm on its back and a dish."""
    k = bp.Kit()
    shell = s.loft([(0.13, 0.29, 0.44, 5, 0, 0.0), (0.2, 0.31, 0.46, 5, 0, 0.0), (0.36, 0.3, 0.45, 5, 0, 0.01),
                    (0.42, 0.27, 0.41, 4.5, 0, 0.03)], seg=32, round_caps=0.03)
    k.add("Composite", shell)
    k.add("Graphite", s.loft([(0.1, 0.3, 0.45, 5), (0.17, 0.315, 0.465, 5)], seg=32))
    k.add("Graphite", s.loft([(0.255, 0.3, 0.455, 5), (0.3, 0.306, 0.46, 5)], seg=32))                  # the sensor band
    k.add("Glass", rb((0.3, 0.02, 0.03), (0, -0.461, 0.278), r=0.008))
    wys = (-0.34, 0.0, 0.34) if level >= 2 else (-0.3, 0.3)
    for sx in (-1, 1):
        for wy in wys:
            wheel(k, (sx * 0.345, wy, 0.13), sx)
            k.add("Metal", s.rcyl(0.016, 0.06, (sx * 0.31, wy, 0.13), axis="X", seg=8, r=0.0))
            g = band(0.16, 0.16, -0.045, 0.045, -1.35, 1.35, seg=10, t=0.008)
            s.place(g, rot=(0, math.pi / 2, 0))
            s.place(g, rot=(-math.pi / 2, 0, 0))
            k.add("Graphite", s.place(g, (sx * 0.345, wy, 0.13)))
        k.add("Graphite", rb((0.06, 0.8 if level >= 2 else 0.68, 0.05), (sx * 0.29, 0.0, 0.15), r=0.012))     # the side beam
    k.add("Graphite", s.rcyl(0.06, 0.016, (-0.17, -0.452, 0.215), axis="Y", seg=18, r=0.004, bevel_seg=1, rot=(-0.05, 0, 0)))
    for r in (0.022, 0.04):
        k.add("Dark", torus(r, 0.004, 0.003, (-0.17, -0.462, 0.215), axis="Y", seg=16, minor=4))
    k.add("Metal", torus(0.022, 0.007, 0.007, (0, -0.47, 0.13), axis="X", seg=12, minor=6))
    k.add("Metal", rb((0.05, 0.04, 0.03), (0, -0.45, 0.13), r=0.006))
    ax, ay = -0.2, 0.38
    k.add("Graphite", s.rcyl(0.022, 0.05, (ax, ay, 0.41), seg=12, r=0.006, bevel_seg=1))
    k.add("Metal", s.rcyl(0.012, 0.06, (ax, ay, 0.465), seg=10, r=0.002, bevel_seg=1))
    k.add("Metal", rod((ax, ay, 0.49), (ax + 0.01, ay + 0.03, 1.62), 0.0028, 6))
    k.add("Graphite", s.ball(0.01, (ax + 0.01, ay + 0.03, 1.625), seg=8))
    bp.tape(k, (0.17, -0.355, 0.36), w=0.05, l=0.16, rot=(0.6, 0.0, 0.5))
    zd = 0.418
    if level == 0:
        # the crate straight on the deck, two straps hooked under the shell's lip
        CW, CD, CH = 0.44, 0.5, 0.27
        zc = zd - 0.004
        bp.crate(k, (0, -0.02, zc), size=(CW, CD, CH))
        for sx in (-0.1, 0.11):
            k.add("Canvas", rb((0.045, CD + 0.03, 0.006), (sx, -0.02, zc + CH + 0.002), r=0.002))
            for sy in (-1, 1):
                k.add("Canvas", s.tube([(sx, -0.02 + sy * (CD / 2 + 0.01), zc + CH), (sx, -0.02 + sy * (CD / 2 + 0.03), zc + 0.1),
                                        (sx, -0.02 + sy * 0.4, 0.37)], 0.01, res=1, segments_per=3, smooth=False))
            k.add("Metal", rb((0.06, 0.02, 0.07), (sx, -0.02 - CD / 2 - 0.022, zc + CH * 0.55), r=0.006))
        mtop = 1.0
    else:
        # the welded cargo cage: four uprights, top and bottom rings of tube, a cross bar each side
        CW, CD, CH = 0.5, 0.56, 0.3
        zc = zd + 0.02
        cx, cy = CW / 2 + 0.03, CD / 2 + 0.03
        top = zd + 0.52
        TR = 0.0135
        for sx in (-1, 1):
            for sy in (-1, 1):
                k.add("Galv", rod((sx * cx, sy * cy, zd - 0.02), (sx * cx, sy * cy, top), TR, 10))
        for z in (zd + 0.01, top):
            for sy in (-1, 1):
                k.add("Galv", rod((-cx - TR, sy * cy, z), (cx + TR, sy * cy, z), TR, 10))
            for sx in (-1, 1):
                k.add("Galv", rod((sx * cx, -cy - TR, z), (sx * cx, cy + TR, z), TR, 10))
        for sx in (-1, 1):
            k.add("Galv", rod((sx * cx, -cy, zd + 0.02), (sx * cx, cy, top - 0.02), TR * 0.8, 8))
        k.add("Wood", rb((CW, CD, CH), (0, 0, zc + CH / 2), r=0.006))
        for sx in (-1, 1):
            k.add("Wood", rb((0.035, CD + 0.012, CH + 0.004), (sx * (CW / 2 - 0.02), 0, zc + CH / 2), r=0.004))
        for j in (1, 2):
            k.add("Dark", rb((CW - 0.08, CD + 0.004, 0.006), (0, 0, zc + j * CH / 3), r=0.0))
        k.add("Paper", sheet((0.16, 0.002, 0.1), (0.09, -CD / 2 - 0.0005, zc + CH * 0.62)))
        # the cradle on the crate
        zt = zc + CH
        k.add("Plywood", rb((CW - 0.02, CD - 0.02, 0.016), (0, 0, zt + 0.008), r=0.003))
        for sy in (-1, 1):
            bol = s.loft([(-0.22, 0.0, 0.0, 2), (-0.2, 0.05, 0.05, 2), (0.2, 0.05, 0.05, 2), (0.22, 0.0, 0.0, 2)], seg=12, axis="X")
            k.add("Fabric", s.place(bol, (0, sy * 0.16, zt + 0.06)))
        pad = s.rbox((0.42, 0.26, 0.05), (0, 0, 0), r=0.02, seg=1)
        k.add("Fabric", s.place(s.smooth(pad, 1), (0, 0, zt + 0.04)))
        # panniers hung on the cage's flanks
        for sx in (-1, 1):
            bag = s.rbox((0.16, 0.44, 0.3), (0, 0, 0), r=0.05, seg=1)
            rnd2 = random.Random(7 + sx)
            for v in bag.verts:
                v.co.x *= 1 + 0.15 * rnd2.random()
                if v.co.z < 0:
                    v.co.x *= 1.12
            k.add("Canvas", s.place(s.smooth(bag, 1), (sx * (cx + 0.1), 0.0, zd + 0.2)))
            for sy in (-0.12, 0.12):
                k.add("Canvas", rb((0.03, 0.006, 0.24), (sx * (cx + 0.07), sy, top - 0.1), r=0.002, rot=(0, -sx * 0.35, 0)))
        # the second camera low at the front
        k.add("Metal", rb((0.06, 0.1, 0.01), (-cx, -cy - 0.05, zd + 0.24), r=0.003))
        mast_camera(k, (-cx, -cy - 0.07, zd + 0.24), yaw=0.15)
        mtop = 1.55
    # the mast
    mx, my = 0.22, 0.4
    k.add("Galv", rod((mx, my, 0.3), (mx, my, mtop), 0.016, 12))
    k.add("Metal", rb((0.08, 0.05, 0.1), (mx, my - 0.01, 0.36), r=0.006))
    for z in (0.62, mtop - 0.2):
        k.add("Metal", s.rcyl(0.024, 0.03, (mx, my, z), seg=10, r=0.004, bevel_seg=1))
    mast_camera(k, (mx, my, mtop))
    k.add("Rubber", s.tube([(mx - 0.02, my, mtop - 0.05), (mx - 0.02, my + 0.01, 0.7), (mx - 0.03, my, 0.4), (mx - 0.08, my - 0.04, 0.41)], 0.008, res=1, segments_per=5))
    if level >= 1:     # the caged work lamp on the mast
        lz = mtop - 0.32
        k.add("Metal", rod((mx, my, lz), (mx - 0.12, my - 0.05, lz), 0.008, 6))
        k.add("Graphite", s.rcyl(0.035, 0.05, (mx - 0.14, my - 0.05, lz - 0.02), seg=10, r=0.006, bevel_seg=1))
        k.add("Glow", s.ball(0.035, (mx - 0.14, my - 0.05, lz - 0.075), seg=10))
        for i in range(4):
            a = TAU * i / 4
            k.add("Metal", s.tube([(mx - 0.14 + 0.03 * math.cos(a), my - 0.05 + 0.03 * math.sin(a), lz - 0.04),
                                   (mx - 0.14 + 0.05 * math.cos(a), my - 0.05 + 0.05 * math.sin(a), lz - 0.08),
                                   (mx - 0.14, my - 0.05, lz - 0.125)], 0.003, res=1, segments_per=3, caps=False))
    if level >= 2:
        # armour plates along both sides over the wheels, bolted to the side beams
        for sx in (-1, 1):
            k.add("Rust", rb((0.008, 1.0, 0.2), (sx * 0.405, 0.0, 0.26), r=0.003, rot=(0, sx * 0.08, 0)))
            k.add("Rust", rb((0.008, 0.3, 0.12), (sx * 0.411, -0.22, 0.2), r=0.003, rot=(0.04, sx * 0.08, 0)))      # a patch
            k.add("Metal", rivets([(sx * 0.4145, y, z) for y in (-0.45, -0.15, 0.15, 0.45) for z in (0.33,)], 0.007,
                                  axis="X" if sx > 0 else "-X"))
            for y in (-0.34, 0.34):
                k.add("Metal", rb((0.07, 0.03, 0.03), (sx * 0.37, y, 0.33), r=0.004))
        # the lid on the cage
        zl = top + 0.004
        k.add("Rust", rb((2 * cx + 0.06, 2 * cy + 0.06, 0.008), (0, 0, zl), r=0.003))
        for sy in (-1, 1):
            k.add("Metal", bp.angle_iron((-cx - 0.03, sy * (cy + 0.025), zl - 0.004), (cx + 0.03, sy * (cy + 0.025), zl - 0.004), 0.03,
                                         flip=(0 if sy > 0 else math.pi / 2)))
        k.add("Metal", rivets([(x, y, zl + 0.004) for x in (-0.24, 0.0, 0.24) for y in (-0.26, 0.26)], 0.006, axis="Z"))
        k.add("Graphite", rb((0.08, 0.03, 0.06), (-0.08, -cy - 0.04, zl - 0.04), r=0.01))
        bp.amber_pip(k, (-0.08, -cy - 0.056, zl - 0.04), 0.011)
        # the folded manipulator arm lying on the lid: a turret, an upper arm back, the forearm folded forward, a gripper
        k.add("Graphite", s.rcyl(0.075, 0.06, (0.0, 0.18, zl + 0.034), seg=16, r=0.01, bevel_seg=1))
        k.add("Composite", rb((0.1, 0.11, 0.1), (0.0, 0.18, zl + 0.1), r=0.025, seg=2))
        k.add("Composite", s.loft([(0, 0.045, 0.04, 3), (0.42, 0.035, 0.032, 3)], seg=14, axis="-Y", loc=(0.06, 0.2, zl + 0.12)))
        k.add("Graphite", s.rcyl(0.045, 0.1, (0.06, -0.22, zl + 0.12), axis="X", seg=14, r=0.006, bevel_seg=1))
        k.add("Composite", s.loft([(0, 0.035, 0.03, 3), (0.34, 0.03, 0.025, 3)], seg=12, axis="Y", loc=(-0.02, -0.22, zl + 0.065)))
        k.add("Graphite", rb((0.07, 0.06, 0.05), (-0.02, 0.14, zl + 0.06), r=0.01))
        for sx in (-1, 1):
            k.add("Metal", rb((0.012, 0.08, 0.02), (-0.02 + sx * 0.025, 0.2, zl + 0.05), r=0.004, rot=(0, 0, sx * 0.2)))
        k.add("Rubber", s.tube([(0.0, 0.25, zl + 0.08), (0.12, 0.3, zl + 0.05), (0.18, 0.36, zl + 0.03)], 0.008, res=1, segments_per=4))
        # the dish on the mast
        k.add("Metal", rod((mx, my, mtop - 0.12), (mx + 0.1, my + 0.02, mtop - 0.12), 0.008, 6))
        k.add("Galv", s.lathe([(0.0, 0.0), (0.06, 0.01), (0.12, 0.035), (0.13, 0.04), (0.125, 0.044), (0.0, 0.012)], seg=14, axis="X",
                              loc=(mx + 0.1, my + 0.02, mtop - 0.12)))
        k.add("Metal", rod((mx + 0.11, my + 0.02, mtop - 0.12), (mx + 0.2, my + 0.02, mtop - 0.12), 0.004, 6))
        # the work light
        k.add("Metal", bp.angle_iron((cx, -cy, top - 0.1), (cx, -cy - 0.08, top - 0.1), 0.035))
        bp.headlamp(k, (cx, -cy - 0.17, top - 0.02))
    k.export(f"bunker_courier{level}")


def bunker_courier0():
    courier(0)


def bunker_courier1():
    courier(1)


def bunker_courier2():
    courier(2)



# --------------------------------------------------------------------------- the stall kiosk and its machines

KX, KY0, KY1, KH = 1.1, -0.95, 0.8, 2.3       # the kiosk's posts (x = ±KX, front y0, back y1), their height
CY, CZ = -0.95, 1.0                            # the counter's line and top


def clamp(loc, axis):
    """A cheap scaffold clamp (a plain sleeve with a bolt stub): bp.coupler costs ~300 triangles."""
    x, y, z = loc
    return [s.rcyl(bp.TUBE + 0.01, 0.06, loc, axis=axis, seg=10, r=0.0),
            s.rcyl(0.009, 0.03, (x, y, z - bp.TUBE - 0.015), seg=6, r=0.0)]


def bunker_kiosk():
    """A stall the team built under a house for the AI to trade through: four scaffold posts on base plates (2.2 ×
    1.75, 2.3 high) with ledgers and couplers, a corrugated roof sloping to the back on two purlins, a counter of 25 mm
    plywood (2.3 × 0.4 at 1.0 m) over a front of riveted rusty sheet on an angle-iron frame, a bare bulb on its flex
    under the roof, and the AI's little amber screen in a graphite box at the counter's right end, its cable taped up a
    post. The machine inside is a separate model with the same origin. From 3–5 m: the rusty counter with the pale top,
    the thin posts and the wavy roof, the warm bulb and the amber screen."""
    k = bp.Kit()
    bp.scaffold(k, [-KX, KX], KY0, KY1, KH, [1.95], couplers=False)
    for x in (-KX, KX):              # cheap clamps where bp.scaffold's couplers would be
        for y in (KY0, KY1):
            k.add("Metal", clamp((x, y, 1.95), "Z"))
    # the roof: two purlins across, corrugated sheet laid with its ribs running front to back, sloping back
    for y, z in ((KY0 - 0.05, KH + 0.06), (KY1 + 0.05, KH - 0.02)):
        k.add("Galv", rod((-KX - 0.15, y, z), (KX + 0.15, y, z), bp.TUBE, 12))
        for x in (-KX, KX):
            k.add("Metal", clamp((x, y, z), "Y"))
    for x in (-KX, KX):
        k.add("Galv", rod((x, KY0 - 0.05, KH + 0.06), (x, KY0 - 0.05, KH - 0.3), bp.TUBE, 12))
        k.add("Galv", rod((x, KY1 + 0.05, KH - 0.02), (x, KY1 + 0.05, KH - 0.3), bp.TUBE, 12))
    roof = bp.corrugated(2.5, 2.15, (0, 0, 0), pitch=0.15, depth=0.026)
    slope = math.atan2(0.08, KY1 - KY0 + 0.1)
    s.place(roof, rot=(math.pi / 2 + slope, 0, 0))
    k.add("Rust", s.place(roof, (0, (KY0 + KY1) / 2, KH + 0.035 + 0.035)))
    for x in (-1.0, -0.33, 0.33, 1.0):
        for y, z in ((KY0 - 0.05, KH + 0.105), (KY1 + 0.05, KH + 0.025)):
            k.add("Metal", s.rcyl(0.01, 0.01, (x, y, z), seg=6, r=0.0))
    # the counter: an angle-iron frame, the rusty sheet front, the plywood top
    for x in (-KX + 0.06, 0.0, KX - 0.06):
        k.add("Metal", bp.angle_iron((x, CY + 0.02, 0.0), (x, CY + 0.02, CZ - 0.03), 0.04))
        k.add("Metal", bp.angle_iron((x, CY + 0.32, 0.0), (x, CY + 0.32, CZ + 0.005), 0.04))   # up into the plywood top
    for z in (0.12, CZ - 0.05):
        k.add("Metal", bp.angle_iron((-KX + 0.04, CY + 0.02, z), (KX - 0.04, CY + 0.02, z), 0.035))
    a, b = -KX + 0.03, -0.01      # the left bay: a flat rusty sheet, riveted; the right bay: corrugated iron, ribs upright
    k.add("Rust", rb((b - a, 0.004, CZ - 0.12), ((a + b) / 2, CY - 0.002, CZ / 2 + 0.01), r=0.002, rot=(0, 0, 0.003)))
    k.add("Metal", rivets([(x, CY - 0.006, z) for x in (a + 0.04, (a + b) / 2, b - 0.04) for z in (0.12, CZ - 0.06)], 0.007))
    cor = bp.corrugated(KX - 0.03, CZ - 0.2, (0, 0, 0), pitch=0.12, depth=0.022)
    k.add("Rust", s.place(cor, ((KX - 0.02) / 2 + 0.005, CY - 0.014, CZ / 2 + 0.04), (0.02, 0, 0)))
    k.add("Metal", rivets([(x, CY - 0.026, z) for x in (0.06, 0.55, KX - 0.07) for z in (0.22, CZ - 0.08)], 0.007))
    k.add("Wood", rb((2.2, 0.028, 0.15), (0, CY - 0.03, 0.075), r=0.004, rot=(0, 0.004, 0)))                    # a kick board
    k.add("Rust", rb((0.3, 0.005, 0.22), (-0.55, CY - 0.006, 0.4), r=0.002, rot=(0, 0.06, 0)))              # a patch plate
    k.add("Metal", rivets([(-0.55 + dx, CY - 0.0095, 0.4 + dz) for dx in (-0.13, 0.13) for dz in (-0.09, 0.09)], 0.006))
    k.add("Plywood", rb((2.3, 0.42, 0.025), (0, CY + 0.17, CZ + 0.0125), r=0.004, seg=2))
    bp.tape(k, (-0.25, CY - 0.0045, 0.72), w=0.05, l=0.3, rot=(0, 0.2, 0))
    # the AI's screen in its graphite box on the counter, the cable taped up the right back post
    ax = 0.82
    k.add("Graphite", rb((0.3, 0.22, 0.22), (ax, CY + 0.18, CZ + 0.025 + 0.11), r=0.025, seg=2, rot=(0.12, 0, -0.15)))
    k.add("Graphite", rb((0.26, 0.02, 0.18), (ax - 0.016, CY + 0.07, CZ + 0.155), r=0.02, rot=(0.12, 0, -0.15)))
    k.add("Screen", rb((0.2, 0.012, 0.12), (ax - 0.018, CY + 0.064, CZ + 0.155), r=0.012, rot=(0.12, 0, -0.15)))
    bp.amber_pip(k, (ax + 0.11, CY + 0.07, CZ + 0.07), 0.007)
    k.add("Rubber", s.tube([(ax + 0.05, CY + 0.29, CZ + 0.1), (ax + 0.18, CY + 0.38, CZ + 0.05), (KX - 0.03, KY1 - 0.04, 1.2),
                            (KX - 0.03, KY1 - 0.04, 2.2)], 0.01, res=1, segments_per=5))
    for z in (1.4, 1.75, 2.1):
        k.add("Tape", s.rcyl(bp.TUBE + 0.006, 0.04, (KX, KY1, z), seg=12, r=0.002, bevel_seg=1))
    # the bulb under the roof on a flex from the front purlin
    bp.bulb(k, 0.0, -0.45, 1.95, top=KH + 0.04)
    k.add("Rubber", s.tube([(0.0, -0.45, KH + 0.04), (0.0, -0.7, KH + 0.07), (0.0, KY0 - 0.05, KH + 0.06)], 0.0035, res=1, segments_per=4))
    # the left side closed to half height with a sheet of corrugated iron, a diagonal brace across the back
    side = bp.corrugated(1.7, 1.1, (0, 0, 0), pitch=0.15, depth=0.024)
    s.place(side, rot=(0, 0, math.pi / 2))
    k.add("Rust", s.place(side, (-KX - 0.035, (KY0 + KY1) / 2, 0.62), (0.0, 0.03, 0)))
    for z in (0.15, 1.1):
        k.add("Galv", rod((-KX, KY0, z), (-KX, KY1, z), bp.TUBE * 0.8, 10))
    k.add("Galv", rod((-KX + 0.05, KY1, 0.2), (KX - 0.05, KY1, 1.9), bp.TUBE, 12))
    for x, z in ((-KX, 0.2), (KX, 1.9)):
        k.add("Metal", clamp((x + (0.05 if x < 0 else -0.05), KY1, z), "X"))
    k.export("bunker_kiosk")


def plotter(level):
    """The map plotter in a kiosk: a pre-war upright drafting plotter — a composite drawing board (1.2 × 0.85) tilted
    back 20° on a graphite A-frame stand, a sheet of paper clamped on it, steel rails top and bottom, the gantry bridge
    and its pen carriage with an amber pip, the controller box at its foot with a ribbon cable; the team's part:
    angle-iron feet bolted to the floor, a sandbag on one, a cable loom in tape. Level 2: a paper roll feeder on
    brackets over the board with its guide bar. Level 3: a second pen carriage on the bridge and a pre-war tape cabinet
    with two reels behind glass. From 3–5 m: the big pale tilted board with its dark bridge, the paper, then the roll
    (2) and the tall cabinet (3)."""
    k = bp.Kit()
    cx, cy = -0.25, 0.05
    tilt = math.radians(20)
    W, H, B0 = 1.2, 0.85, 1.02
    # the stand: two graphite A-frames on angle-iron feet, a cross tube
    for sx in (-1, 1):
        x = cx + sx * 0.58
        k.add("Graphite", rod((x, cy - 0.25, 0.04), (x, cy + 0.05, 1.5), 0.024, 10))
        k.add("Graphite", rod((x, cy + 0.42, 0.04), (x, cy + 0.08, 1.5), 0.024, 10))
        k.add("Metal", bp.angle_iron((x, cy - 0.32, 0.02), (x, cy + 0.5, 0.02), 0.05, flip=math.pi / 2 * (1 if sx > 0 else 0)))
        k.add("Metal", bp.bolts_hex([(x + 0.02 * sx, cy - 0.28, 0.04), (x + 0.02 * sx, cy + 0.46, 0.04)], 0.009, 0.008, axis="Z"))
    k.add("Graphite", rod((cx - 0.58, cy + 0.27, 0.55), (cx + 0.58, cy + 0.27, 0.55), 0.018, 10))
    k.add("Blocks", rb((0.2, 0.39, 0.19), (cx + 0.58, cy - 0.12, 0.122), r=0.006, rot=(0, 0, 0.06)))          # a breeze block on a foot
    # the controller box at its foot
    k.add("Composite", rb((0.46, 0.32, 0.36), (cx, cy + 0.22, 0.2), r=0.035, seg=2))
    k.add("Graphite", rb((0.47, 0.33, 0.04), (cx, cy + 0.22, 0.38), r=0.01))
    k.add("Graphite", rb((0.2, 0.01, 0.08), (cx - 0.08, cy + 0.055, 0.26), r=0.004))
    bp.amber_pip(k, (cx + 0.14, cy + 0.058, 0.26), 0.008)
    k.add("Rubber", s.tube([(cx - 0.15, cy + 0.22, 0.4), (cx - 0.45, cy + 0.1, 0.8), (cx - 0.56, cy + 0.04, 1.1)], 0.012, res=1, segments_per=5))
    # the board, built upright about its bottom edge and tilted back
    board = []
    zc = B0 + H / 2

    def B(part, bm):
        board.append((part, bm))
    B("Composite", rb((W + 0.12, 0.06, H + 0.12), (0, 0.03, zc), r=0.03, seg=2))
    B("Graphite", rb((W + 0.13, 0.065, 0.045), (0, 0.03, B0 - 0.04), r=0.008))
    B("Paper", sheet((W - 0.08, 0.004, H - 0.1), (0, -0.0015, zc + 0.01)))
    for z in (B0 - 0.03, B0 + H + 0.03):
        B("Metal", rb((W + 0.1, 0.04, 0.035), (0, -0.02, z), r=0.006))
    carriages = [0.18] + ([-0.25] if level >= 3 else [])
    bx = 0.18
    B("Graphite", rb((0.08, 0.06, H + 0.12), (bx, -0.06, zc), r=0.015))
    for z in (B0 - 0.03, B0 + H + 0.03):
        B("Graphite", rb((0.12, 0.08, 0.08), (bx, -0.05, z), r=0.014))
    for i, hz in enumerate(carriages):
        z = B0 + 0.62 + hz * 0.4
        B("Composite", rb((0.13, 0.1, 0.12), (bx, -0.12, z), r=0.022, seg=2))
        B("Metal", rod((bx, -0.08, z - 0.035), (bx, -0.004, z - 0.035), 0.005, 6))
        B("Graphite", rb((0.14, 0.02, 0.03), (bx, -0.17, z + 0.03), r=0.006))
        if i == 0:
            B("Amber", s.place(s.ball(0.009, seg=8, scale=(1, 0.6, 1)), (bx + 0.045, -0.172, z + 0.03)))
    for j in range(6):         # the drawing so far: ink lines lying on the paper (strips 1 mm proud)
        B("Dark", sheet((0.36 - 0.06 * (j % 3), 0.003, 0.006), (-0.3 + 0.05 * (j % 2), -0.003, B0 + 0.15 + j * 0.1)))
    B("Dark", sheet((0.006, 0.003, 0.5), (0.0, -0.003, zc - 0.05)))
    for part, bm in board:
        s.place(bm, (0, 0, -B0))
        s.place(bm, rot=(-tilt, 0, 0))
        k.add(part, s.place(bm, (cx, cy + 0.02, B0)))
    if level >= 2:             # the roll feeder gantry: two posts behind the board, a beam, a big roll, the printed web
        gy, gz = 0.68, 2.12
        for sx in (-1, 1):
            k.add("Galv", rod((cx + sx * 0.7, gy, 0.01), (cx + sx * 0.7, gy, gz + 0.04), bp.TUBE, 12))
            k.add("Galv", bp.base_plate(cx + sx * 0.7, gy))
            k.add("Metal", clamp((cx + sx * 0.7, gy, gz), "X"))
            k.add("Graphite", rb((0.03, 0.1, 0.2), (cx + sx * 0.66, gy - 0.12, gz - 0.11), r=0.006))          # roll brackets
            k.add("Metal", rod((cx + sx * 0.7, gy, gz - 0.02), (cx + sx * 0.66, gy - 0.08, gz - 0.02), 0.01, 6))
        k.add("Galv", rod((cx - 0.8, gy, gz), (cx + 0.8, gy, gz), bp.TUBE, 12))
        k.add("Paper", s.rcyl(0.11, 1.26, (cx, gy - 0.14, gz - 0.16), axis="X", seg=18, r=0.01, bevel_seg=1))
        k.add("Graphite", s.rcyl(0.03, 1.32, (cx, gy - 0.14, gz - 0.16), axis="X", seg=10, r=0.004, bevel_seg=1))
        k.add("Graphite", rb((0.12, 0.1, 0.12), (cx + 0.7, gy - 0.14, gz - 0.16), r=0.015))                     # the feed motor
        bp.amber_pip(k, (cx + 0.7, gy - 0.195, gz - 0.16), 0.007)
        # the web: from the roll's front down onto the board's head, and the printed maps spilling down its back
        k.add("Paper", _ribbon([(gy - 0.25, gz - 0.17), (gy - 0.3, gz - 0.24), (0.36, 1.9)], 1.16))
        k.add("Paper", _ribbon([(gy - 0.03, gz - 0.17), (gy + 0.0, 1.6), (gy - 0.02, 0.9), (gy - 0.05, 0.35), (gy - 0.14, 0.12),
                               (gy - 0.3, 0.03), (gy - 0.45, 0.02)], 1.16))
        # the cable chain riding the beam to the bridge, a work lamp clamped on the beam
        for i in range(12):
            k.add("Graphite", rb((0.06, 0.05, 0.04), (cx - 0.65 + i * 0.065, gy - 0.02, gz + 0.045), r=0.008))
        bp.clamp_lamp(k, (cx - 0.45, gy - 0.03, gz - 0.01), (cx - 0.35, gy - 0.35, gz - 0.12))
    if level >= 3:             # the tape cabinet: a tall pre-war unit, two reels behind glass, on a pallet of bricks
        tx, ty = 0.62, 0.42
        k.add("Blocks", rb((0.42, 0.22, 0.1), (tx, ty, 0.05), r=0.006))
        k.add("Composite", rb((0.46, 0.4, 1.3), (tx, ty, 0.1 + 0.65), r=0.04, seg=2))
        k.add("Graphite", rb((0.4, 0.02, 0.5), (tx, ty - 0.2, 1.08), r=0.02))
        for z in (1.2, 0.96):
            k.add("Graphite", s.rcyl(0.09, 0.02, (tx, ty - 0.21, z), axis="Y", seg=18, r=0.004, bevel_seg=1))
            k.add("Metal", s.rcyl(0.025, 0.03, (tx, ty - 0.215, z), axis="Y", seg=10, r=0.003, bevel_seg=1))
        k.add("Glass", rb((0.36, 0.01, 0.46), (tx, ty - 0.222, 1.08), r=0.015))
        k.add("Graphite", rb((0.4, 0.02, 0.16), (tx, ty - 0.2, 0.5), r=0.01))
        bp.amber_pip(k, (tx + 0.12, ty - 0.212, 0.5), 0.008)
        k.add("Dark", s.rcyl(0.1, 0.004, (tx, ty - 0.2, 0.72), axis="Y", seg=6, r=0.0))
        k.add("Rubber", s.tube([(tx - 0.2, ty, 0.3), (tx - 0.5, ty - 0.1, 0.15), (cx + 0.2, cy + 0.3, 0.25)], 0.012, res=1, segments_per=5))
    k.export(f"bunker_kiosk_plotter{level}")


def _ribbon(pts, w):
    """A paper web: a strip w wide (along X, centred on the plotter) through (y, z) points, 3 mm thick."""
    import bmesh
    bm = bmesh.new()
    rows = []
    for y, z in pts:
        rows.append((bm.verts.new((-0.25 - w / 2, y, z)), bm.verts.new((-0.25 + w / 2, y, z))))
    for a, b in zip(rows, rows[1:]):
        bm.faces.new((a[0], a[1], b[1], b[0]))
    bm.normal_update()
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.003)
    return bm


def bunker_kiosk_plotter1():
    plotter(1)


def bunker_kiosk_plotter2():
    plotter(2)


def bunker_kiosk_plotter3():
    plotter(3)


def hopper(k, x, y, top=1.7):
    """A sorting hopper: a galvanised funnel (0.6 square mouth to a 0.12 throat) on an angle-iron stand, a gate at
    its throat with a lever."""
    k.add("Galv", s.loft([(top - 0.55, 0.06, 0.06, 4), (top - 0.35, 0.18, 0.17, 4), (top - 0.05, 0.3, 0.27, 4.5), (top, 0.305, 0.275, 4.5)],
                         seg=24, loc=(x, y, 0)))
    k.add("Galv", s.rcyl(0.05, 0.08, (x, y, top - 0.59), seg=12, r=0.005, bevel_seg=1))
    k.add("Metal", rb((0.12, 0.02, 0.1), (x, y - 0.06, top - 0.6), r=0.004))
    k.add("Metal", rod((x + 0.06, y - 0.07, top - 0.6), (x + 0.2, y - 0.1, top - 0.52), 0.008, 6))
    k.add("Rubber", s.ball(0.016, (x + 0.2, y - 0.1, top - 0.52), seg=8))
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.add("Metal", bp.angle_iron((x + sx * 0.33, y + sy * 0.3, 0.0), (x + sx * 0.33, y + sy * 0.3, top), 0.04,
                                         flip=math.atan2(sy, sx) + math.pi * 1.25))
    for z in (top - 0.03, 0.15):
        for sy in (-1, 1):
            k.add("Metal", bp.angle_iron((x - 0.35, y + sy * 0.3, z), (x + 0.35, y + sy * 0.3, z), 0.035))
        for sx in (-1, 1):
            k.add("Metal", bp.angle_iron((x + sx * 0.33, y - 0.32, z - 0.03), (x + sx * 0.33, y + 0.32, z - 0.03), 0.035))


def trough(k, a, b, w=0.16, h=0.06, t=0.006, name="Galv"):
    """A sheet-metal chute (a U-channel) from a down to b: a floor and two sides, built along the segment."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    x = d.cross(Vector((0, 0, 1))).normalized()
    z = x.cross(d)
    L = (b - a).length
    m = Matrix((x, d, z)).transposed().to_4x4()
    m.translation = (a + b) / 2
    for size, loc in (((w, L, t), (0, 0, 0)), ((t, L, h), (-w / 2, 0, h / 2 - t / 2)), ((t, L, h), (w / 2, 0, h / 2 - t / 2))):
        bm = rb(size, loc, r=0.002)
        bm.transform(m)
        k.add(name, bm)


def trader(level):
    """The trader's machine: a sorting hopper on an angle-iron stand drops loot down a sheet-metal chute onto a pre-war
    platform scale (composite body, an amber readout, a steel pan), two plastic bins under the hopper for what the AI
    keeps, a crate of sorted scrap behind. Level 3: a second hopper beside the first and a roller conveyor from its
    throat to the first one's chute. From 3–5 m: the grey funnel high on its frame, the white scale with its amber
    readout; then the twin funnels and the roller bed (3)."""
    k = bp.Kit()
    hx, hy = -0.35, 0.2
    hopper(k, hx, hy)
    scx, scy = 0.1, -0.35
    trough(k, (hx, hy - 0.02, 1.06), (scx - 0.02, scy + 0.04, 0.8))
    # the scale: a composite body, a steel pan, an amber readout
    k.add("Composite", rb((0.46, 0.4, 0.62), (scx, scy, 0.31), r=0.04, seg=2))
    k.add("Graphite", rb((0.47, 0.41, 0.04), (scx, scy, 0.62), r=0.01))
    k.add("Metal", s.rcyl(0.04, 0.08, (scx, scy, 0.68), seg=12, r=0.006, bevel_seg=1))
    k.add("Metal", s.lathe([(0.0, 0.0), (0.2, 0.0), (0.22, 0.03), (0.225, 0.045)], seg=24, loc=(scx, scy, 0.72)))
    k.add("Graphite", rb((0.26, 0.02, 0.12), (scx, scy - 0.2, 0.47), r=0.01))
    k.add("Screen", rb((0.2, 0.01, 0.07), (scx, scy - 0.21, 0.47), r=0.008))
    bp.amber_pip(k, (scx + 0.17, scy - 0.205, 0.47), 0.008)
    # the chute's prop: a flat bar from the scale's top to the chute's middle
    k.add("Metal", rod((scx - 0.17, scy + 0.15, 0.64), ((hx + scx) / 2 - 0.01, (hy + scy) / 2 + 0.0, 0.9), 0.008, 6))
    # two bins under the hopper
    for i, bx in enumerate((hx - 0.15, hx + 0.17)):
        k.add("Graphite", rb((0.28, 0.36, 0.28), (bx, hy, 0.16), r=0.02, taper=(1.08, 1.08)))
        k.add("Dark", rb((0.26, 0.34, 0.02), (bx, hy, 0.3), r=0.004))
    # a crate of sorted scrap behind, a cable
    bp.crate(k, (0.62, 0.45, 0.0), size=(0.6, 0.45, 0.36))
    for i in range(4):
        k.add("Metal" if i % 2 else "Rust", rb((0.18, 0.12, 0.08), (0.48 + i * 0.1, 0.42 + 0.04 * (i % 2), 0.37), r=0.01, rot=(0.2 * i, 0.1, 0.5 * i)))
    k.add("Rubber", s.tube([(scx + 0.2, scy + 0.1, 0.3), (0.45, 0.0, 0.035), (0.9, -0.1, 0.03)], 0.01, res=1, segments_per=5, smooth=False))
    if level >= 3:
        h2 = hx + 0.72
        hopper(k, h2, hy, top=1.75)
        # the roller bed: two rails from under the second throat to over the chute's head, rollers, two legs
        z0, z1 = 1.12, 1.09
        for sy in (-1, 1):
            k.add("Metal", rod((h2 + 0.05, hy + sy * 0.12, z0), (hx + 0.08, hy + sy * 0.12, z1), 0.012, 8))
        for i in range(8):
            f = i / 7
            x = h2 + 0.02 - f * (h2 - hx - 0.12)
            k.add("Metal", s.rcyl(0.022, 0.22, (x, hy, z0 + (z1 - z0) * f + 0.01), axis="Y", seg=10, r=0.0))
        for x in (h2 - 0.2, hx + 0.32):
            for sy in (-1, 1):
                k.add("Metal", rod((x, hy + sy * 0.12, 1.1), (x, hy + sy * 0.12, 0.15), 0.01, 6))
    k.export(f"bunker_kiosk_trader{level}")


def bunker_kiosk_trader2():
    trader(2)


def bunker_kiosk_trader3():
    trader(3)


def bunker_kiosk_sealed3():
    """The sealed crate (the stranger, a stub): a pre-war hard transport case in graphite composite (0.95 × 0.7 × 0.6)
    with deep ribs, rounded corners, four over-centre latches and two carry handles, its amber lock pad glowing at the
    front, on a EUR pallet, bound to it with a ratchet strap; one AI camera on a short post watching it. From 3–5 m: the
    dark rounded case on the pale pallet, the amber pad."""
    k = bp.Kit()
    cx, cy = -0.2, 0.15
    bp.pallet(k, (cx, cy, 0.0), w=1.2, d=0.8)
    zb = 0.144
    k.add("Graphite", rb((0.95, 0.7, 0.42), (cx, cy, zb + 0.21), r=0.022, seg=2))
    k.add("Graphite", rb((0.97, 0.72, 0.2), (cx, cy, zb + 0.52), r=0.025, seg=2))      # the lid, a little proud
    for sx in (-1, 1):                                                                  # steel corner guards
        for sy in (-1, 1):
            for z in (zb + 0.04, zb + 0.6):
                k.add("Metal", rb((0.09, 0.09, 0.09), (cx + sx * 0.445, cy + sy * 0.32, z), r=0.012))
    k.add("Dark", rb((0.955, 0.705, 0.02), (cx, cy, zb + 0.42), r=0.006))              # the parting line
    for sx in (-0.33, 0.0, 0.33):                                                       # ribs down the front and back
        for sy in (-1, 1):
            k.add("Graphite", rb((0.04, 0.03, 0.36), (cx + sx, cy + sy * 0.355, zb + 0.2), r=0.01))
    for sx in (-0.38, 0.38):                                                            # the latches
        k.add("Metal", rb((0.07, 0.025, 0.12), (cx + sx, cy - 0.36, zb + 0.42), r=0.008))
        k.add("Metal", rod((cx + sx - 0.03, cy - 0.375, zb + 0.38), (cx + sx + 0.03, cy - 0.375, zb + 0.38), 0.006, 6))
    for sx in (-1, 1):                                                                  # the carry handles on the ends
        k.add("Graphite", s.tube([(cx + sx * 0.475, cy - 0.12, zb + 0.32), (cx + sx * 0.52, cy - 0.1, zb + 0.28), (cx + sx * 0.52, cy + 0.1, zb + 0.28),
                                  (cx + sx * 0.475, cy + 0.12, zb + 0.32)], 0.014, res=1, segments_per=4))
    # the lock pad: a graphite bezel with an amber keypad face
    k.add("Composite", rb((0.2, 0.03, 0.14), (cx + 0.05, cy - 0.37, zb + 0.25), r=0.015))
    k.add("Amber", rb((0.15, 0.01, 0.08), (cx + 0.05, cy - 0.385, zb + 0.255), r=0.008))
    # the strap
    k.add("Canvas", rb((0.05, 0.74, 0.006), (cx - 0.15, cy, zb + 0.623), r=0.002))
    for sy in (-1, 1):
        k.add("Canvas", rb((0.05, 0.006, 0.5), (cx - 0.15, cy + sy * 0.372, zb + 0.37), r=0.002))
    k.add("Metal", rb((0.07, 0.03, 0.08), (cx - 0.15, cy - 0.385, zb + 0.5), r=0.006))
    # the camera on a short post at the back right
    px, py = 0.55, 0.45
    k.add("Galv", rod((px, py, 0.01), (px, py, 1.4), bp.TUBE, 12))
    k.add("Galv", bp.base_plate(px, py))
    mast_camera(k, (px, py, 1.4), yaw=0.55)
    k.export("bunker_kiosk_sealed3")


MODELS = [bunker_courier0, bunker_courier1, bunker_courier2, bunker_kiosk, bunker_kiosk_plotter1, bunker_kiosk_plotter2,
          bunker_kiosk_plotter3, bunker_kiosk_trader2, bunker_kiosk_trader3, bunker_kiosk_sealed3]

if __name__ == "__main__":
    bp.run(MODELS)
