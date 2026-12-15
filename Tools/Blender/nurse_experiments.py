"""Experiments for a third look of the nurse (Tools/Blender/nurse.py) — more provocative than the corset, still a
mannequin-like machine: alluring by silhouette, costume and pose, never by anatomy (no nipples, no genitals, no
nudity: graphite is her under-suit and mechanics, white enamel her costume). Same head, cap, arms, hands, syringe,
mallets and wheel as the two game looks, the same part contract (see nurse.py), so whichever is picked drops into
the game as another look (DangerBuilder: one more RobotLookAsset). The micro dress won (2026-12-15) and is the
game's third look, built by nurse.py; these three stay for comparison.

    robot_nurse_x_showgirl  a white high-cut leotard under the corset bodice, a hard-shell tail fan of plumes
                            behind, white thigh-high boots over graphite thighs with garters
    robot_nurse_x_harness   fetish fashion, dark: a graphite catsuit under white straps — a high collar, a halter to
                            a sternum O-ring, an under-bust band, an X across the back, a white laced cincher, a hip
                            belt with garters to a thigh band, a short open peplum behind, white knee boots
    robot_nurse_x_gown      a femme fatale: a long white mermaid gown to the wheel, slit on her left to the hip,
                            a plunging V and an open back to the waist, fishtail flounces at the hem

Run (scratch only — these are experiments, never written into Assets):
    blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/nurse_experiments.py -- <root> [--only a,b]
writes <root>/Robots/<name>.fbx; look at them with review.py.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

from mathutils import Matrix, Vector  # noqa: E402

import meshfix  # noqa: E402
import nurse as N  # noqa: E402
import shapes as s  # noqa: E402

V = Vector
R = math.radians
sweep, petal, on, at, torus, xform, wedge = N.sweep, N.petal, N.on, N.at, N.torus, N.xform, N.wedge
DOWN = N.C_CHEST[::-1]       # the corset bodice, z falling (what on() and petal() read)


# --------------------------------------------------------------------------- helpers

# (row, band, stocking_tops, hammer_on_hip, fork_and_wheel, turned, HIPS, X_COLUMN, hips: in nurse.py)
row, band, stocking_tops, hammer_on_hip, fork_and_wheel, turned = N.row, N.band, N.stocking_tops, N.hammer_on_hip, N.fork_and_wheel, N.turned
HIPS, X_COLUMN, hips = N.HIPS, N.X_COLUMN, N.hips

def strap(table, pts, width, thick=.005, out=.002, seg=6, shift=(0, 0, 0)):
    """A flat strap lying on a lofted surface through (z, phi degrees) points."""
    p = [on(table, z, R(phi), out + thick / 2) + V(shift) for z, phi in pts]
    zm, phim = pts[len(pts) // 2]
    a, b, n, x, y = at(table, zm)
    normal = (on(table, zm, R(phim)) - V((x, y, zm)))
    normal.z = 0
    return sweep([(q, thick, width) for q in p], seg=seg, n=3.0, ref=tuple(normal.normalized()), caps=(.4, .4))


def free_strap(pts, width, thick, ref, seg=6):
    return sweep([(V(q), thick, width) for q in pts], seg=seg, n=3.0, ref=ref, caps=(.4, .4))


def boot(table, z0, z1, proud=.006, cuff=.012, seg=16):
    """A white boot shaft over the joined legs from z0 up to z1, with a rolled cuff at the top."""
    rows = []
    z = z0
    while z < z1 - .001:
        rows.append(z)
        z += .04
    rows.append(z1)
    shaft = s.loft([(z, a + proud, b + proud, n, x, y) for z in rows for a, b, n, x, y in [at(table, z)]], seg=seg)
    return [shaft, band(table, z1, .022, proud + cuff - .004, seg=seg)]


def corset_bodice(white_chest=True, lace=True, cincher="Accent", back=(58, 122, 1.40, 1.20, .2), plunge=(1.195, .5),
                  choker=True):
    """The corset look's bodice with switches: (body, acc). Chest, cups and neck white or graphite; the plunging
    V (to plunge[0], narrowing to plunge[1]); the open back V (phi0, phi1, z_top, z_bot, narrow), laced or not; the
    cincher's colour (None = none)."""
    body, acc = [], []
    chest = [s.loft(N.C_CHEST, seg=20, round_caps=.01)]
    chest += [s.loft([(z, a, b, n, sx * x, y) for z, a, b, n, x, y in N.C_CUP], seg=12) for sx in (-1, 1)]
    neck = sweep([((0, .004, 1.44), .046, .044), ((0, 0, 1.47), .038, .037), ((0, -.006, 1.515), .034, .033),
                  ((0, -.012, 1.555), .034, .033)], seg=12, ref=(1, 0, 0), caps=(0, 0))
    (body if white_chest else acc).extend(chest + [neck])
    dark, light = (acc, body) if white_chest else (body, acc)
    if plunge:
        dark.append(petal(DOWN, -128, -52, 1.445, plunge[0], 0, .003, .009, nu=4, nv=7, narrow=plunge[1]))
    if back:
        p0, p1, zt, zb, nr = back
        dark.append(petal(DOWN, p0, p1, zt, zb, 0, .003, .009, nu=5, nv=5, narrow=nr))
        if lace:
            for side in (-1, 1):
                pts = []
                for k in range(4):
                    z = 1.362 - k * .045
                    spread = 23.0 * (.2 + .8 * (z - 1.20) / (1.40 - 1.20)) * .8
                    pts.append((on(DOWN, z, R(90 + side * spread * (1 if k % 2 == 0 else -1)), .003), .0045, .0075))
                light.append(sweep(pts, seg=6, n=2.6, ref=(0, 1, 0), caps=(0, 0)))
    if cincher:
        (body if cincher == "Body" else acc).append(
            s.loft([(1.064, .062, .050, 2.3, .013, -.019), (1.072, .075, .061, 2.3, .013, -.019),
                    (1.090, .066, .056, 2.3, .014, -.021), (1.118, .061, .054, 2.2, .014, -.022),
                    (1.150, .065, .057, 2.2, .013, -.023), (1.185, .074, .063, 2.2, .011, -.023),
                    (1.212, .084, .071, 2.2, .009, -.023), (1.219, .074, .062, 2.2, .009, -.023)], seg=16))
    for sx in (-1, 1):
        acc.append(s.ball(.034, (sx * .17, 0, 1.397), seg=10))
    if choker:
        acc.append(sweep([((0, -.0035, 1.489), .031, .030), ((0, -.004, 1.493), .0395, .0385),
                          ((0, -.006, 1.513), .0395, .0385), ((0, -.0065, 1.517), .031, .030)], seg=12, ref=(1, 0, 0),
                         caps=(0, 0)))
        acc.append(s.rbox((.015, .009, .022), (0, -.0455, 1.489), r=.003, seg=1))
    return body, acc


# --------------------------------------------------------------------------- showgirl

def showgirl_torso():
    return corset_bodice()


def showgirl_pelvis():
    body, acc, bh = [], [], []
    acc += hips()
    # the high-cut leotard: a front panel narrowing to a V, a back panel, thin bands over the hip bones
    body.append(s.loft([(z, a + .006, b + .006, n, x, y) for z in (1.002, 1.02, 1.045, 1.066)
                        for a, b, n, x, y in [at(HIPS, z)]], seg=24))
    body.append(petal(HIPS, -150, -30, 1.01, .862, .12, .006, .010, nu=10, nv=6, narrow=.34, power=1.6))
    body.append(petal(HIPS, 30, 150, 1.01, .87, .11, .006, .010, nu=10, nv=6, narrow=.5, power=1.6))
    a, b = hammer_on_hip(HIPS, (1.036, 1.05), .99, N.C_MALLET, dx=-.05)
    acc += a
    bh += b
    # the tail fan: hard-shell plumes from the small of the back, a graphite rosette at their root
    root = V((0, .095, 1.05))
    for k in range(7):
        ang = R(-54 + 18 * k)
        d = V((math.sin(ang) * .8, .32, math.cos(ang))).normalized()
        L = .46 - .12 * abs(math.sin(ang))
        side = V((math.cos(ang), 0, -math.sin(ang)))
        bend = V((0, .05, 0))
        pts = [(root + d * .02, .008, .012), (root + d * L * .35 + bend * .4, .006, .046),
               (root + d * L * .7 + bend, .006, .05), (root + d * L + bend * 1.6, .004, .016)]
        body.append(sweep(pts, seg=8, n=2.2, ref=tuple(d.cross(side).normalized()), caps=(.5, .6)))
        acc.append(sweep([(root + d * .02, .004, .004), (root + d * L * .85 + bend * 1.3, .003, .003)], seg=5,
                         caps=(.5, .5)))
    acc.append(s.ball(.04, (root.x, root.y + .01, root.z), seg=12, scale=(1.2, .7, 1.2)))
    turned((body, acc, bh), N.C_PELVIS)
    return body, acc, bh


def showgirl_unicycle(P):
    P.add("Accent", s.loft(X_COLUMN[::-1], seg=16))
    lace, garters = stocking_tops(X_COLUMN, .80, .872, (-122, -58, 58, 122))
    P.add("Accent", [lace] + garters)
    P.add("Body", boot(X_COLUMN, .30, .66))
    fork_and_wheel(P)


# --------------------------------------------------------------------------- harness

def harness_torso():
    body, acc = corset_bodice(white_chest=False, lace=False, cincher="Body", back=None, plunge=None, choker=False)
    # a high white collar with a ring at the throat
    body.append(sweep([((0, -.002, 1.468), .040, .039), ((0, -.003, 1.474), .047, .046), ((0, -.006, 1.522), .044, .043),
                       ((0, -.007, 1.528), .036, .035)], seg=14, ref=(1, 0, 0), caps=(0, 0)))
    body.append(xform(torus(.014, .0038, seg=12, rseg=5), Matrix.Translation((0, -.054, 1.47)) @ Matrix.Rotation(R(90), 4, "X")))
    # the halter: two straps from the collar down to an O-ring high on the sternum, one strap on to the under-bust band
    ring = V((0, -.094, 1.388))
    body.append(xform(torus(.017, .0045, seg=14, rseg=5), Matrix.Translation(ring) @ Matrix.Rotation(R(84), 4, "X")))
    for sx in (-1, 1):
        body.append(free_strap([(sx * .014, -.093, 1.402), (sx * .026, -.074, 1.438), (sx * .034, -.046, 1.47)],
                               .013, .005, ref=(0, -1, .5)))
    body.append(strap(DOWN, [(1.372, -90), (1.33, -90), (1.28, -90), (1.24, -90)], .013, shift=(-.0035, -.004, 0)))
    body.append(band(DOWN, 1.234, .016, .006))                                         # the under-bust band
    # the X across the back, collar to the cincher
    for sx in (-1, 1):
        pts = [(1.43 - .038 * k, 90 + sx * (38 - 19 * k)) for k in range(6)]
        body.append(strap(DOWN, pts, .016))
    # graphite lacing up the front of the white cincher
    lace = []
    for k in range(6):
        z = 1.08 + k * .022
        lace.append((on(N.C_CHEST[::-1], max(z, 1.12), R(-90 + (9 if k % 2 else -9)), .012) if z >= 1.12 else
                     V((.013 + (.009 if k % 2 else -.009), -.071, z)), .0035, .006))
    acc.append(sweep(lace, seg=6, n=2.6, ref=(0, -1, 0), caps=(0, 0)))
    return body, acc


def harness_pelvis():
    body, acc, bh = [], [], []
    acc += hips()
    # the hip belt with an O-ring in front, the mallet on her right hip
    a, b = hammer_on_hip(HIPS, (1.018, 1.04), .985, N.C_MALLET, dx=-.05)
    body += a[:2]
    acc += a[2:]
    bh += b
    fr = on(HIPS, 1.029, R(-90), .016)
    body.append(xform(torus(.019, .005, seg=14, rseg=5), Matrix.Translation((fr.x, fr.y - .006, fr.z - .02))
                      @ Matrix.Rotation(R(90), 4, "X")))
    # a short open peplum behind: three hard plates fanning off the belt
    for p0, p1 in ((32, 82), (82, 132), (132, 182)):
        body.append(petal(HIPS, p0, p1, 1.03, .915, .03, .016, .010, nu=5, nv=4))
    turned((body, acc, bh), N.C_PELVIS)
    return body, acc, bh


def harness_unicycle(P):
    P.add("Accent", s.loft(X_COLUMN[::-1], seg=16))
    lace, garters = stocking_tops(X_COLUMN, .79, .93, (-120, -62, 62, 120))
    P.add("Body", [lace] + garters)
    for z in (.62,):                                                                    # a strap above the knee
        P.add("Body", band(X_COLUMN, z, .016, .006, seg=16))
    P.add("Body", boot(X_COLUMN, .30, .50, cuff=.008))
    fork_and_wheel(P)


# (the micro look became the game's third look: nurse.py)

# --------------------------------------------------------------------------- gown

# the gown: a mermaid line hugging the hips and thighs, in at the knee, flaring to a fishtail over the wheel; the
# legs inside it are a slimmer column (z falling)
G_GOWN = [(1.120, .058, .050, 2.3, .012, -.020), (1.090, .084, .066, 2.3, .010, -.014), (1.050, .124, .096, 2.3, .006, -.004),
          (1.000, .152, .116, 2.3, .003, .004), (0.950, .164, .124, 2.3, 0, .010), (0.900, .164, .122, 2.3, 0, .010),
          (0.820, .150, .112, 2.3, 0, .006), (0.720, .128, .098, 2.3, 0, .002), (0.620, .108, .086, 2.3, 0, -.002),
          (0.530, .096, .078, 2.3, 0, -.004), (0.450, .100, .082, 2.3, 0, -.004), (0.390, .124, .102, 2.3, 0, -.002),
          (0.340, .162, .136, 2.3, 0, 0), (0.300, .192, .164, 2.3, 0, .004)]
G_SLIT, G_SLIT_HALF, G_SLIT_TOP = -14.0, 21.0, 1.0
G_LEGS = [(z, a * .74, b * .86, n, x, y) for z, a, b, n, x, y in N.C_COLUMN]


def gown_torso():
    body, acc = corset_bodice(lace=False, cincher=None, back=(40, 140, 1.42, 1.15, .25), plunge=(1.16, .35))
    return body, acc


def gown_pelvis():
    body, acc, bh = [], [], []
    wall = .011
    inside = [(z, a - wall, b - wall, n, x, y) for z, a, b, n, x, y in (G_GOWN[13], G_GOWN[12], G_GOWN[10], G_GOWN[8],
                                                                         G_GOWN[6], G_GOWN[4], G_GOWN[3])]
    inside[0] = (G_GOWN[-1][0] + .004,) + inside[0][1:]
    shell = s.loft(G_GOWN + inside + [(1.06, .1, .075, 2.3, .005, -.006)], seg=24)
    cut = wedge(G_GOWN, ((G_SLIT, G_SLIT_TOP), (G_SLIT - G_SLIT_HALF - 1, .29), (G_SLIT + G_SLIT_HALF + 1, .29)), (0, .0))
    body.append(s.boolean(shell, cut))
    # fishtail flounces round the hem, leaving the slit open
    for p0, p1 in ((G_SLIT + G_SLIT_HALF + 3, 90), (90, 180), (180, 270), (270, 360 + G_SLIT - G_SLIT_HALF - 3)):
        body.append(petal(G_GOWN, p0, p1, .43, .30, .02, .008, .009, nu=6, nv=4))
    acc.append(band(G_GOWN, .303, .008, .006, seg=24))                    # a graphite edge at the hem
    a, b = hammer_on_hip(G_GOWN, (1.084, 1.1), 1.0, N.C_MALLET, dx=-.07)
    acc += a
    bh += b
    return body, acc, bh


def gown_unicycle(P):
    P.add("Accent", s.loft(G_LEGS[::-1], seg=16))
    lace, garters = stocking_tops(G_LEGS, .78, .90, (-100, -40, 40, 100), seg=16)
    P.add("Accent", [lace] + garters)
    fork_and_wheel(P, top=.32, fairing=False)


# --------------------------------------------------------------------------- build

def look(torso, pelvis, unicycle):
    return N.Look(torso=torso, pelvis=pelvis, unicycle=unicycle, leg=None, mallet=N.C_MALLET, cap=N.C_CAP, arm=N.C_ARM,
                  hand=N.C_HAND, fist=N.C_FIST)


LOOKS = {
    "robot_nurse_x_showgirl": look(showgirl_torso, showgirl_pelvis, showgirl_unicycle),
    "robot_nurse_x_harness": look(harness_torso, harness_pelvis, harness_unicycle),
    "robot_nurse_x_gown": look(gown_torso, gown_pelvis, gown_unicycle),
}


def build(name, hand_hammer=False):
    s.clear_scene()
    lk = LOOKS[name]
    P = N.upper(lk)
    if not hand_hammer:
        P.pop("AccentHammerHand")
    lk.unicycle(P)
    objs = [s.part(role, bms, sharp_angle=N.SHARP) for role, bms in P.items()]
    for o in objs:
        o.data.name = o.name
    meshfix.fix_objects(objs, floor=False, name=name, pinned=lambda n: n.startswith(N.MOVING))
    N.report(name, objs)
    return objs


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not argv or argv[0].startswith("--"):
        sys.exit("nurse_experiments.py: give a scratch <root> (these never go into Assets)")
    root = argv[0]
    if "Assets" in os.path.normpath(os.path.abspath(root)).split(os.sep):
        sys.exit("nurse_experiments.py: scratch only")
    only = argv[argv.index("--only") + 1].split(",") if "--only" in argv else list(LOOKS)
    for name in only:
        objs = build(name, hand_hammer="--hand-hammer" in argv)
        s.export_fbx(os.path.join(root, "Robots", name + ".fbx"), objs)
    print("NURSE EXPERIMENTS DONE")


if __name__ == "__main__":
    main()
