"""The nurse (медсестра) — a ward android gone renegade in the abandoned hospital. She rides one wheel (a
self-balancing unicycle), and she comes in three looks built by this one script:

    robot_nurse.fbx         look "uniform": the first pass — a fitted bodice and a short bell of a dress, the thighs
                            pressed together into one shank over a stout white fork
    robot_nurse_corset.fbx  look "corset": the second pass, a pin-up — a wasp waist in a graphite cincher, bust cups,
                            a plunging V, a laced open back, a cocked trumpet skirt with a slit, the legs as one
                            "mermaid" column flaring into a white fairing over the wheel
    robot_nurse_micro       look "micro": the third (picked 2026-12-15 from Tools/Blender/nurse_experiments.py) — a
                            strapless white micro-mini dress: the bodice cut straight round under the shoulders, a
                            flared skirt in two tiers of scallops ending high on the hips, white lace stocking tops
                            and graphite garters under the hem, a graphite sash and a bow at the small of the back

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/nurse.py -- [<models_root>]
          [--only robot_nurse,robot_nurse_corset,robot_nurse_micro] [--no-hand-hammer] [--heels]
Writes <models_root>/Robots/<name>.fbx (<models_root> is Assets/_Game/Art/Models when omitted, a scratch folder while
iterating) and prints the joints the game needs (JOINT lines, Blender axes). --no-hand-hammer leaves AccentHammerHand
out (a preview of how she looks most of the time: the game shows one hammer of the two).
Then: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <A.fbx> <B.fbx> --shading

--heels builds the other lower body of each look instead — two long legs on stiletto heels, walked by
ProceduralLegs — as robot_nurse_heels.fbx and robot_nurse_corset_heels.fbx. The game uses the wheel versions only
(the heels were the alternative prototype and lost: she rides the wheel); the heels code stays so that work is not
lost and the two can be compared or the legs brought back. It needs a scratch <models_root> and never writes into
Assets.

What she is: a sleek feminine android, 1.85 m with cap, built like a shop-window mannequin — porcelain-white enamel
shells over dark graphite mechanics, a blank egg of a head under a folded nurse cap, no face: a dark glass plate with
one round camera lens. An original design: a nurse, not a dancer — no braids, no emblems but the cross. Alluring by
silhouette, pose and costume, never by anatomy, and plainly a machine (the lens, ball joints, panel seams).
  uniform  a fitted bodice with a soft breastplate and an arched back, a short bell of a hard-shell dress in four
           petal plates, round shoulders and upper arms; a ribbed wasp waist, shoulder sockets, long gloves and the
           legs ("stockings") in graphite. The mallet hip pushed up 4 degrees.
  corset   a ribcage tapering in a curve to a wasp waist, two teardrop bust cups with a crisp step under them, slim
           upper arms, a short trumpet skirt (a hollow shell under petal plates, cocked 10 degrees on the hips and
           pitched back, a bustle behind, an inverted-V slit over her left thigh). Graphite: the plunging V between
           the cups down to a concave waist cincher, a V of open back laced across in white, a choker, round hips
           under the skirt, and the legs with a raised stocking band and four garter straps running up under the hem
           (form only: a leg is one colour). Her left hand hangs in the slit — a closed flank there would swallow it.

What reads from 5 m (both): the hourglass (shoulders 0.40 m, a dark waist, the white skirt); white above and dark
below, down to one wheel; the winged cap with a dark cross and the single blue lens in a blank white head, cocked to
one side; the right arm bent up with a big syringe, green serum in the barrel, needle up and leaning out; the
mallet, an oversized reflex hammer slung in a loop on the belt at her right hip (or in the left hand).

Part contract (the game drives the model by object names; RobotAnimator, the asset builder) — the same for both looks:
  Blender axes: front -Y, up +Z, the wheel on z = 0, she stands at the origin; her OWN LEFT is +X.
  Body*  white enamel, Accent*  graphite, Eye  the lens (glows), SerumToolFore  the liquid in the syringe.
  Body / Accent            everything static: torso, head, cap, dress; neck, waist, belt, hammer loop, the ears,
                           the joined legs and the fork
  Eye                      the one round lens, centre EYE, facing -Y
  AccentCross              the cross on the cap (graphite)
  Bronze*                  small aged-bronze trim (the palette chosen 2026-12-15: white, grey, graphite, a little bronze):
                           the rims round the face plate, lens and ears, buttons, the fob watch, buckles, the vials' caps
                           and clips, the wheel's hub discs; BronzeArm*/BronzeTool* — the rings on the arms (shoulder,
                           elbow, cuff) and the syringe's fittings, moving with their arm (the builder takes any *ArmUpper,
                           *ArmFore, *ToolUpper, *ToolFore)
  Grey*                    grey composite: the fork's blades
  MetalToolFore            the needle (gunmetal; the hammers AccentHammer* are painted gunmetal too)
  SerumVials               three glass vials of serum strapped to the belt at her front left (the serum's material)
  The builder paints by these prefixes: DangerBuilder.NurseSurface.
  BodyArmUpper / AccentArmUpper, BodyArmFore / AccentArmFore
                           her LEFT arm (+X), hanging: SHOULDER_L -> ELBOW_L -> the hand, a loose hook round HAND_L
                           (it drags a body by the ankle and swings the hammer). Body*Upper is the white upper arm
                           (domed on the shoulder joint, radius 0.041 uniform / 0.036 corset), Accent*Upper the
                           elbow ball, Accent*Fore the glove and the hand, Body*Fore the glove's cuff
  BodyToolUpper / AccentToolUpper, BodyToolFore / AccentToolFore, SerumToolFore
                           her RIGHT arm (-X): SHOULDER_R -> ELBOW_R -> the fist at FIST_R with the syringe upright
  AccentHammerBelt         the mallet in the belt loop at the right hip
  AccentHammerHand         the same mallet gripped in the left hand at HAND_L (the game shows one of the two)
  AccentWheel0             centred on (0, 0, WHEEL_R), axle along X (it spins about its bounds' centre); 0.09 m wide
                           on the uniform, 0.08 m on the corset
  --heels only: AccentLeg0Upper / AccentLeg0Lower (her left, +X), AccentLeg1Upper / AccentLeg1Lower — cut at KNEE_Z;
     the game takes the knee from the top of Lower, the foot from its bottom, the hip from the far end of Upper;
     no AccentWheel0

The code: what both looks share is written once and takes the look's numbers — the mallet, the head and cap, the
arms, the hands, the syringe, the wheel; each look has its own torso, skirt and lower bodies (uniform_* / corset_*)
and its own tables (U_* / C_*). LOOKS ties them together.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import bmesh  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import meshfix  # noqa: E402
import shapes as s  # noqa: E402

V = Vector
R = math.radians

# ---- the joints the game is written against (Blender axes, metres)
SHOULDER_L, ELBOW_L, HAND_L = V((0.20, 0.00, 1.40)), V((0.235, 0.01, 1.12)), V((0.24, -0.04, 0.84))
SHOULDER_R, ELBOW_R, FIST_R = V((-0.20, 0.00, 1.40)), V((-0.25, -0.02, 1.13)), V((-0.24, -0.27, 1.25))
EYE = V((0.0, -0.11, 1.62))
HIP_X, HIP_Z, KNEE_Z = 0.09, 0.93, 0.50
WHEEL_R = 0.14

HAMMER_UP = math.radians(38)      # the hand hammer's handle above the horizontal, pointing forward
SYRINGE_LEAN = math.radians(-8.0) # about Y through the fist: the needle leans out, clear of the shoulder
HEAD_ROLL = math.radians(-6.0)    # about the lens axis: the head cocked towards the syringe

SHARP = 40.0                      # smooth-by-angle limit: ten-sided limbs stay smooth, 45° chamfers stay crisp
# parts the game moves: meshfix must leave them exactly where they are
MOVING = ("AccentLeg", "AccentWheel", "BodyArm", "AccentArm", "BodyTool", "AccentTool", "SerumTool", "AccentHammer",
          "BronzeArm", "BronzeTool", "MetalTool")


# --------------------------------------------------------------------------- shape helpers

def xform(bm, m):
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return bm


def turn(bms, pivot, axis, angle):
    """Rotate bmeshes about an axis ('X', 'Y', 'Z') through pivot."""
    m = Matrix.Translation(pivot) @ Matrix.Rotation(angle, 4, axis) @ Matrix.Translation(-V(pivot))
    for bm in bms:
        xform(bm, m)
    return bms


def sweep(path, seg=16, n=2.2, ref=(1, 0, 0), caps=(0.6, 0.6)):
    """A smooth limb through points: path = [(point, a, b[, n])] — a across along `ref` (made square to the path),
    b across the other way, superellipse exponent n. Rings stand square to the path; caps = dome depth at each end as
    a share of the end's smaller half-size (0 = flat)."""
    pts = [V(p[0]) for p in path]
    k = len(pts)
    bm = bmesh.new()

    def ring(c, t, a, b, e):
        r = V(ref)
        u = (r - r.dot(t) * t).normalized()
        w = t.cross(u)
        return [bm.verts.new(c + u * q.x + w * q.y) for q in s._ring(a, b, e, seg)]

    def dome(i, sign, depth):
        a, b = path[i][1], path[i][2]
        e = path[i][3] if len(path[i]) > 3 else n
        d = depth * min(a, b)
        out = []
        for th in (30, 60):
            c, sn = math.cos(math.radians(th)), math.sin(math.radians(th))
            out.append(ring(pts[i] + tans[i] * (sign * d * sn), tans[i], a * c, b * c, e))
        out.append([bm.verts.new(pts[i] + tans[i] * (sign * d))])
        return out

    tans = [(pts[min(i + 1, k - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(k)]
    loops = []
    if caps[0] > 0:
        loops += list(reversed(dome(0, -1, caps[0])))
    for i in range(k):
        loops.append(ring(pts[i], tans[i], path[i][1], path[i][2], path[i][3] if len(path[i]) > 3 else n))
    if caps[1] > 0:
        loops += dome(k - 1, 1, caps[1])
    for lo, up in zip(loops, loops[1:]):
        for j in range(seg):
            if len(lo) == 1:
                bm.faces.new((lo[0], up[j], up[(j + 1) % seg]))
            elif len(up) == 1:
                bm.faces.new((lo[j], lo[(j + 1) % seg], up[0]))
            else:
                bm.faces.new((lo[j], lo[(j + 1) % seg], up[(j + 1) % seg], up[j]))
    if len(loops[0]) > 1:
        bm.faces.new(list(reversed(loops[0])))
    if len(loops[-1]) > 1:
        bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def torus(R, r, seg=16, rseg=6):
    """A closed ring of radius R and thickness r round Z at the origin."""
    bm = bmesh.new()
    rings = []
    for i in range(seg):
        a = math.tau * i / seg
        rings.append([bm.verts.new(((R + r * math.cos(math.tau * j / rseg)) * math.cos(a),
                                    (R + r * math.cos(math.tau * j / rseg)) * math.sin(a),
                                    r * math.sin(math.tau * j / rseg))) for j in range(rseg)])
    for i in range(seg):
        lo, up = rings[i], rings[(i + 1) % seg]
        for j in range(rseg):
            bm.faces.new((lo[j], lo[(j + 1) % rseg], up[(j + 1) % rseg], up[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def at(table, z):
    """Section (a, b, n, x, y) of a ring table [(z, a, b, n, x, y)] (z falling) at height z, straight on past its ends."""
    for hi, lo in zip(table, table[1:]):
        if z >= lo[0] or lo is table[-1]:
            t = (z - lo[0]) / (hi[0] - lo[0])
            return [lo[k] + (hi[k] - lo[k]) * t for k in range(1, 6)]
    return list(table[-1][1:])


def on(table, z, phi, out=0.0):
    """A point of a lofted surface (ring table) at height z and superellipse angle phi (0 = +X, -90° = front),
    pushed `out` along the surface's outward direction."""
    a, b, n, x, y = at(table, z)
    c, sn = math.cos(phi), math.sin(phi)
    p = V((x + a * math.copysign(abs(c) ** (2 / n), c), y + b * math.copysign(abs(sn) ** (2 / n), sn), z))
    no = V((math.copysign(abs(c) ** (2 - 2 / n), c) / a, math.copysign(abs(sn) ** (2 - 2 / n), sn) / b, 0.0))
    return p + no.normalized() * out


def petal(table, phi0, phi1, z_top, z_bot, rise, out, thick, nu=10, nv=5, power=3.0, narrow=1.0, open0=0.0,
          open1=0.0, open_from=1.0):
    """A hard-shell plate lying on a lofted surface: from angle phi0 to phi1 (degrees), z_top down to z_bot in the
    middle, its lower corners `rise` higher (a petal); `out` proud of the surface, `thick` thick (it sinks into the
    surface by thick - out). narrow < 1 draws its sides together towards the bottom (a V); open0 / open1 (degrees)
    draw the phi0 / phi1 edge back below z = open_from (one side of a slit)."""
    bm = bmesh.new()
    grid = []
    for layer in (out, out - thick):
        rows = []
        for i in range(nu + 1):
            u = i / nu
            low = z_bot + rise * abs(2 * u - 1) ** power
            row = []
            for j in range(nv + 1):
                z = z_top + (low - z_top) * (j / nv)
                f = max(0.0, (open_from - z) / (open_from - z_bot))
                e0, e1 = phi0 + open0 * f, phi1 - open1 * f
                k = 1 + (narrow - 1) * j / nv
                phi = math.radians((e0 + e1) / 2 + (e1 - e0) * (u - .5) * k)
                row.append(bm.verts.new(on(table, z, phi, layer)))
            rows.append(row)
        grid.append(rows)
    o, inn = grid
    for i in range(nu):
        for j in range(nv):
            bm.faces.new((o[i][j], o[i + 1][j], o[i + 1][j + 1], o[i][j + 1]))
            bm.faces.new((inn[i][j], inn[i][j + 1], inn[i + 1][j + 1], inn[i + 1][j]))
    for i in range(nu):
        bm.faces.new((o[i][0], inn[i][0], inn[i + 1][0], o[i + 1][0]))
        bm.faces.new((o[i][nv], o[i + 1][nv], inn[i + 1][nv], inn[i][nv]))
    for j in range(nv):
        bm.faces.new((o[0][j], o[0][j + 1], inn[0][j + 1], inn[0][j]))
        bm.faces.new((o[nu][j], inn[nu][j], inn[nu][j + 1], o[nu][j + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return s.bevel_edges(bm, 0.003, seg=1, angle=50)


def wedge(table, corners, centre):
    """A cutter for a slit in a lofted shell: a wedge through the wall, a triangle of three (phi degrees, z) corners."""
    bm = bmesh.new()
    tri = []
    for phi, z in corners:
        pt = on(table, z, math.radians(phi))
        c = V((centre[0], centre[1], z))
        tri.append((bm.verts.new(c + (pt - c) * .6), bm.verts.new(c + (pt - c) * 1.5)))
    bm.faces.new([v[0] for v in tri])
    bm.faces.new([v[1] for v in reversed(tri)])
    for k in range(3):
        a, b = tri[k], tri[(k + 1) % 3]
        bm.faces.new((a[0], a[1], b[1], b[0]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


class Parts(dict):
    def add(self, role, bms):
        self.setdefault(role, []).extend(bms if isinstance(bms, (list, tuple)) else [bms])


# the small parts of other finishes the shared code and the looks make on the way (aged bronze trim, grey composite,
# gunmetal, the serum vials): upper() empties it first and hands it over with the rest
EXTRA = Parts()


def vials(table, belt, k, phis):
    """Glass serum vials strapped upright to the belt at angles phis (degrees): (glass, bronze) — each a glass tube with
    bronze caps top and bottom and a bronze clip round its middle on the belt."""
    glass, bronze = [], []
    za, zb = belt
    zm = (za + zb) / 2
    for phi in phis:
        c = on(table, zm, R(phi), k + .0105)
        glass.append(s.rcyl(.0092, .05, (c.x, c.y, c.z), seg=8, r=.003, bevel_seg=1))
        for dz, h in ((.026, .009), (-.026, .009)):
            bronze.append(s.rcyl(.0104, h, (c.x, c.y, c.z + dz), seg=8, r=.002, bevel_seg=1))
        bronze.append(s.rcyl(.0108, .007, (c.x, c.y, c.z), seg=8, r=.0015, bevel_seg=1))
    return glass, bronze


# --------------------------------------------------------------------------- what both looks share
# (the numbers that differ come in as arguments: see U_* and C_* below)

HAMMER_HEAD = V((0, 0, .205))   # the head's centre in the mallet's frame


def hammer(m, profile):
    """An oversized reflex mallet, about a third of a metre: a rubber grip with a pommel, a slim steel shaft, a fat
    double head waisted in the middle (`profile`: its lathe outline, radius and offset along the head's axis).
    Local frame: the handle along +Z, gripped at the origin, the head across it along Y."""
    handle = s.lathe([(0, -.075), (.014, -.072), (.017, -.058), (.0135, -.046), (.0135, .044), (.016, .051),
                      (.009, .059), (.009, .18), (.017, .186), (.017, .226)], seg=10)
    head = s.lathe(profile, seg=12, axis="Y", loc=HAMMER_HEAD)
    return [xform(bm, m) for bm in (handle, head)]


# the head: a smooth porcelain egg, its front on the lens  (z rising)
HEAD = [(1.508, 0, 0, 2, 0, -.024), (1.5125, .023, .028, 2.1, 0, -.023), (1.5237, .045, .053, 2.1, 0, -.018),
        (1.5438, .067, .079, 2.1, 0, -.010), (1.5685, .084, .097, 2.1, 0, -.003), (1.5954, .094, .108, 2.1, 0, .003),
        (1.62, .100, .114, 2.1, 0, .006), (1.648, .102, .118, 2.1, 0, .010), (1.6782, .101, .118, 2.1, 0, .012),
        (1.7074, .094, .111, 2.1, 0, .013), (1.732, .080, .096, 2.1, 0, .012), (1.7499, .058, .072, 2.1, 0, .009),
        (1.76, .032, .041, 2.1, 0, .005), (1.7634, 0, 0, 2, 0, .004)]


def head(cap):
    """A blank porcelain egg with a dark glass face plate and the one big lens in it, under the folded cap
    (`cap`: z of its base, its height, the cross's bar (width, thickness, length) and the cross's height on it)."""
    body, acc, cross = [], [], []
    egg = s.loft(HEAD, seg=20)
    s.groove(egg, "Y", .036, width=.0045, depth=.0022)                              # the shell's seam behind the ears
    body.append(egg)
    ears = []
    # the ears: graphite sound ports, a disc in a rim, each side of the egg under the cap's wings
    for sx in (-1, 1):
        acc.append(s.lathe([(0, -.007), (.0185, -.007), (.0185, .006), (.013, .008), (0, .008)],
                           seg=16, axis="X" if sx > 0 else "-X", loc=(sx * .094, .012, 1.636)))
        ears.append(s.lathe([(.017, -.004), (.026, -.004), (.028, .002), (.027, .009), (.022, .011), (.017, .009)],
                            seg=16, axis="X" if sx > 0 else "-X", loc=(sx * .094, .012, 1.636)))
    # the face plate: the head's own surface, 4 mm proud, inside an upright oval
    proud = s.loft([(z - (.004 if k == 0 else -.004 if k == len(HEAD) - 1 else 0), a + .004 if a else 0, b + .004 if b else 0, n, x, y)
                    for k, (z, a, b, n, x, y) in enumerate(HEAD)], seg=20)
    oval = s.place(s.place(s.rcyl(1.0, .26, seg=24, r=0, axis="Y"), scale=(.078, 1, .097)), (0, -.175, 1.625))
    acc.append(s.boolean(proud, oval, "INTERSECT"))
    # an aged bronze rim round the face plate: the head's surface 6 mm proud, between two ovals
    rim = s.loft([(z - (.006 if k == 0 else -.006 if k == len(HEAD) - 1 else 0), a + .006 if a else 0, b + .006 if b else 0, n, x, y)
                  for k, (z, a, b, n, x, y) in enumerate(HEAD)], seg=24)
    outer = s.place(s.place(s.rcyl(1.0, .26, seg=24, r=0, axis="Y"), scale=(.086, 1, .105)), (0, -.175, 1.625))
    inner = s.place(s.place(s.rcyl(1.0, .3, seg=24, r=0, axis="Y"), scale=(.075, 1, .094)), (0, -.175, 1.625))
    bronze = [s.boolean(s.boolean(rim, outer, "INTERSECT"), inner, "DIFFERENCE")]
    # the folded cap: a tall front with wide wings, falling away to a low back; a fat cross
    tip = Matrix.Translation((0, .004, cap["z"])) @ Matrix.Rotation(math.radians(-9), 4, "X")
    shell = s.loft([(0, .086, .072, 3.0), (.035, .108, .075, 3.0, 0, -.002), (cap["height"], .152, .07, 3.4, 0, -.012)],
                   seg=16, round_caps=.008)
    for v in shell.verts:
        v.co.z *= 1 - .45 * max(0.0, min(1.0, (v.co.y + .02) / .09))
    body.append(xform(shell, tip))
    w, t, l = cap["cross"]
    for size in ((w, t, l), (l, t, w)):                                                # the cap's cross (AccentCross, graphite)
        cross.append(xform(s.rbox(size, (0, -.08, cap["cross_z"]), r=.005, seg=1, rot=(math.radians(5.3), 0, 0)), tip))
    # the lens barrel, aged bronze
    bronze.append(s.lathe([(.046, 0), (.046, .02), (.041, .026), (.033, .026)], seg=16, axis="-Y", loc=(0, EYE.y + .02, EYE.z)))
    eye = s.lathe([(.036, 0), (.036, .012), (.03, .021), (.015, .027), (0, .028)], seg=16, axis="-Y",
                  loc=(0, EYE.y + .012, EYE.z))
    bronze += ears
    turn(body + acc + cross + bronze, EYE, "Y", HEAD_ROLL)
    EXTRA.add("Bronze", bronze)
    return body, acc, [eye], cross


def arm(P, sign, girth):
    """One arm; sign +1 = her left (the drag arm, hanging), -1 = her right (the tool arm with the syringe).
    White down to the elbow (a round shoulder and a tapering upper arm), then a ball elbow and a long graphite
    glove with a white cuff. `girth`: the radii along it — upper, elbow, glove, wrist, and the cuff's
    (distance from the elbow, radii)."""
    key = "Arm" if sign > 0 else "Tool"
    sh, el = (SHOULDER_L, ELBOW_L) if sign > 0 else (SHOULDER_R, ELBOW_R)
    grip = HAND_L if sign > 0 else FIST_R
    down = (el - sh).normalized()
    u = girth["upper"]
    P.add(f"Body{key}Upper", sweep([(sh, *u[0]), (sh + down * .035, *u[1]), (sh + down * .12, *u[2]),
                                    (el - down * .03, *u[3])], seg=12, caps=(1.0, .5)))
    P.add(f"Accent{key}Upper", s.ball(girth["elbow"], el, seg=10))
    # aged bronze: a collar where the upper arm leaves the shoulder, a ring round the elbow
    collar = xform(torus(u[1][0] + .001, .0055, seg=12, rseg=5),
                   Matrix.Translation(sh + down * .045) @ down.to_track_quat("Z", "X").to_matrix().to_4x4())
    P.add(f"Bronze{key}Upper", collar)
    if sign > 0:
        wrist = V((0.239, -0.024, 0.925))
    else:
        wrist = grip - (grip - el).normalized() * .058
    d = (wrist - el).normalized()
    ln = (wrist - el).length
    g = girth["glove"]
    P.add(f"Accent{key}Fore", sweep([(el + d * .006, *g[0]), (el + d * .05, *g[1]),
                                     (el + d * ln * .5, *g[2]), (wrist, *g[3])], seg=10, caps=(.4, .4)))
    P.add(f"Accent{key}Fore", s.ball(girth["wrist"], wrist, seg=10))
    P.add(f"Body{key}Fore", sweep([(el + d * at_, a, b) for at_, a, b in girth["cuff"]], seg=10, caps=(0, 0)))
    rot = d.to_track_quat("Z", "X").to_matrix().to_4x4()
    P.add(f"Bronze{key}Fore", xform(torus(g[1][0] + .0005, .0045, seg=12, rseg=5), Matrix.Translation(el + d * .03) @ rot))
    cuff_end = girth["cuff"][-2]
    P.add(f"Bronze{key}Fore", xform(torus(max(cuff_end[1], cuff_end[2]) - .001, .004, seg=12, rseg=5),
                                    Matrix.Translation(el + d * (cuff_end[0] + .002)) @ rot))
    return wrist


def left_hand(P, wrist, hand, mallet):
    """A loose hook of a hand round HAND_L: the palm outside, long fingers curled under and in, the thumb over the
    top — it holds the mallet's grip (and an ankle) and reads as a relaxed hand when empty. `hand`: the palm's and
    the fingers' (width, thickness) along the hook, the hook's radius, the thumb's (reach, radius)."""
    c, sn = math.cos(HAMMER_UP), math.sin(HAMMER_UP)
    e1, e2 = V((1, 0, 0)), V((0, -c, sn))        # out of the palm side; along the handle (forward and up)
    e3 = e2.cross(e1)                            # up and back, square to the handle

    def at_(a, b, along=0.0):
        return HAND_L + e1 * a + e3 * b + e2 * along

    def round_(deg, rho=.0265, along=0.0):
        return at_(rho * math.cos(math.radians(deg)), rho * math.sin(math.radians(deg)), along)

    w = wrist - HAND_L
    path = [(wrist, *hand["palm"][0]), (at_(.006, .056, w.dot(e2) * .45), *hand["palm"][1])]
    path += [(round_(deg, hand["rho"]), wd, th) for deg, wd, th in hand["fingers"]]
    P.add("AccentArmFore", sweep(path, seg=10, n=2.5, ref=tuple(e2), caps=(.5, .8)))
    thumb = [(round_(deg, rho, along), r, r) for (deg, rho), (along, r) in zip(((100, .034), (135, .033), (175, .031)),
                                                                              hand["thumb"])]
    P.add("AccentArmFore", sweep(thumb, seg=8, caps=(.6, .8)))
    m = Matrix.Translation(HAND_L) @ Matrix.Rotation(math.pi / 2 - HAMMER_UP, 4, "X")
    P.add("AccentHammerHand", hammer(m, mallet))


def right_hand(P, fist):
    """The fist round the syringe: a big cartoon syringe held up, needle up and leaning out — a fat green barrel
    between steel caps and two rails, a finger flange and a thumb ring on the plunger below the fist.
    `fist`: the fist block's (corner radius, bevel segments)."""
    f = FIST_R
    metal = [s.rbox((.084, .094, .092), f, r=fist[0], seg=fist[1]),
             sweep([(f + V((.038, .028, -.014)), .014, .014), (f + V((.049, -.006, .006)), .0135, .0135),
                    (f + V((.044, -.036, .024)), .0115, .0115)], seg=8, caps=(.6, .8))]

    def up(z0, z1, r, seg=12, r2=None, bevel=.004):
        return s.rcyl(r, z1 - z0, (f.x, f.y, f.z + (z0 + z1) / 2), seg=seg, r=bevel, radius2=r2, bevel_seg=1)

    serum = up(-.012, .212, .030, seg=14, bevel=.003)
    metal += [up(-.058, -.006, .036, seg=14),                                     # the barrel's base in the fist
              up(.206, .23, .036, seg=14), up(.226, .26, .018, seg=10, r2=.009, bevel=.002),   # top cap and hub
              s.lathe([(.0055, .252), (.0048, .32), (0, .36)], seg=6, loc=(f.x, f.y, f.z)),          # needle
              up(-.098, -.05, .009, seg=8, bevel=.002),                          # plunger rod
              s.rbox((.124, .044, .014), (f.x, f.y, f.z - .059), r=.005, seg=1)]  # finger flange
    for z in (.09, .15):
        metal.append(up(z - .005, z + .005, .0322, seg=12, bevel=.002))          # graduation bands
    for sx in (-1, 1):
        metal.append(s.rcyl(.005, .224, (f.x + sx * .0312, f.y, f.z + .1), seg=6, r=.001))   # rails
    metal.append(xform(torus(.021, .007, seg=10, rseg=5),
                       Matrix.Translation((f.x, f.y, f.z - .114)) @ Matrix.Rotation(math.pi / 2, 4, "X")))
    turn(metal + [serum], f, "Y", SYRINGE_LEAN)
    P.add("SerumToolFore", serum)
    P.add("AccentToolFore", metal[:2])                                            # the fist and its thumb
    P.add("MetalToolFore", metal[5])                                              # the needle, gunmetal
    P.add("BronzeToolFore", metal[2:5] + metal[6:])                               # caps, hub, plunger, flange, bands, rails, ring


def wheel(P, width, hub, spoke):
    """The wheel: a fat tyre with lugs round a web, six spokes and a hub — round about the axle, so the spin reads.
    `width` of the tyre, length of the `hub`, width of a `spoke`."""
    R, w = WHEEL_R, width / 2
    c = (0, 0, R)
    parts = [s.lathe([(R * .66, -.02), (R * .76, -w + .004), (R * .93, -w), (R - .004, -w * .6), (R - .004, w * .6),
                      (R * .93, w), (R * .76, w - .004), (R * .66, .02)], seg=20, axis="X", loc=c),
             s.rcyl(.036, hub, c, axis="X", seg=12, r=.006, bevel_seg=1)]
    for k in range(6):
        bar = s.rbox((spoke, .026, R * .5), (0, 0, R * .43), r=.006, seg=1)
        parts.append(s.place(s.place(bar, rot=(math.tau * k / 6, 0, 0)), c))
    for k in range(8):
        lug = s.rbox((width * .9, .03, .012), (0, 0, R - .006), r=.004, seg=1)
        parts.append(s.place(s.place(lug, rot=(math.tau * k / 8, 0, 0)), c))
    P.add("AccentWheel0", parts)


# --------------------------------------------------------------------------- look "uniform" (the first pass)

U_PELVIS_TILT = math.radians(4.0)   # about Y through the waist: her right hip (the mallet's) pushed up and out
U_WAIST = V((0.0, 0.0, 1.10))
U_WHEEL_W = 0.09
U_MALLET = [(0, -.068), (.026, -.066), (.039, -.055), (.04, -.023), (.028, -.014), (.028, .014), (.04, .023),
            (.039, .055), (.026, .066), (0, .068)]                                    # head radius 0.04, 0.32 m long
U_CAP = dict(z=1.729, height=.1, cross=(.03, .014, .074), cross_z=.061)
U_ARM = dict(upper=((.041, .041), (.039, .04), (.035, .036), (.0275, .029)), elbow=.03,
             glove=((.024, .025), (.031, .033), (.029, .031), (.02, .022)), wrist=.023,
             cuff=((.03, .026, .027), (.037, .039, .041), (.066, .0385, .0405), (.074, .028, .029)))
U_HAND = dict(palm=((.026, .016), (.038, .014)), rho=.028,
              fingers=((75, .043, .017), (30, .045, .0175), (-15, .045, .0175), (-60, .044, .017), (-105, .043, .016),
                       (-150, .041, .015), (-200, .037, .013)),
              thumb=((.032, .014), (.037, .013), (.04, .011)))
U_FIST = (.03, 2)

# the bodice: a wasp waist swelling into a soft breastplate, the back arched, sloped shoulders  (z, a, b, n, x, y)
U_CHEST = [(1.122, .070, .056, 2.2, .003, .000), (1.160, .078, .062, 2.2, .003, -.002), (1.200, .092, .074, 2.2, .002, -.008),
         (1.240, .112, .094, 2.3, 0, -.016), (1.275, .128, .112, 2.4, 0, -.024), (1.305, .136, .118, 2.4, 0, -.026),
         (1.335, .141, .114, 2.4, 0, -.022), (1.362, .146, .102, 2.3, 0, -.013), (1.386, .150, .088, 2.2, 0, -.005),
         (1.406, .143, .078, 2.1, 0, -.001), (1.426, .122, .068, 2.1, 0, .002), (1.445, .092, .06, 2.1, 0, .004),
         (1.462, .062, .054, 2.1, 0, .005)]
# the dress: a bell rounding out right under the waist, a bustle behind, down to a short hem (z falling); its
# flank stays inside the hanging left hand
U_DRESS = [(1.105, .074, .060, 2.4, 0, .004), (1.085, .098, .078, 2.4, 0, .010), (1.050, .140, .110, 2.4, 0, .020),
         (1.010, .172, .136, 2.4, 0, .028), (0.960, .198, .158, 2.4, 0, .033), (0.900, .215, .173, 2.4, 0, .034),
         (0.850, .222, .179, 2.4, 0, .032), (0.835, .223, .180, 2.4, 0, .032)]


def uniform_torso():
    body, acc = [], []
    body.append(side_seams(s.loft(U_CHEST, seg=24, round_caps=.01), .118))
    down = U_CHEST[::-1]
    # three graphite buttons down the front under the V
    for z in (1.282, 1.248, 1.214):
        EXTRA.add("Bronze", s.ball(.0085, on(down, z, R(-90), .0005), seg=8, scale=(1, .5, 1)))
    # a nurse's fob watch pinned over her left breast: a bar pin, the case on a short drop, a white dial
    pin = on(down, 1.372, R(-58), .002)
    EXTRA.add("Bronze", s.rbox((.026, .007, .006), (pin.x, pin.y, pin.z), r=.002, seg=1))
    case = on(down, 1.338, R(-56), .006)
    EXTRA.add("Bronze", s.rbox((.004, .004, .03), ((pin.x + case.x) / 2, (pin.y + case.y) / 2, (pin.z + case.z) / 2), r=.0015, seg=1))
    EXTRA.add("Bronze", s.ball(.0165, case, seg=10, scale=(1, .42, 1)))
    body.append(s.ball(.0122, case + V((0, -.0045, 0)), seg=10, scale=(1, .3, 1)))
    # the neckline: a graphite V from the collar down to the bust
    acc.append(petal(U_CHEST[::-1], -124, -56, 1.444, 1.300, 0, .003, .009, nu=6, nv=5, narrow=.04))
    body.append(s.lathe([(.058, 1.447), (.068, 1.452), (.069, 1.47), (.06, 1.475)], seg=16, loc=(0, .004, 0)))  # collar
    # the ribbed graphite waist and the spine sunk into the arched back
    acc.append(s.loft([(1.078, .070, .056, 2.3, .002, .003), (1.096, .066, .053, 2.3, .003, .002),
                       (1.110, .070, .056, 2.3, .003, .001), (1.124, .066, .053, 2.3, .003, 0),
                       (1.150, .072, .058, 2.3, .003, -.001)], seg=20))
    acc.append(sweep([((0, y, z), .011, .008) for y, z in ((.076, 1.39), (.084, 1.36), (.087, 1.31), (.076, 1.25),
                                                           (.064, 1.21))], seg=6, caps=(.6, .6)))
    for sx in (-1, 1):                                                                  # the shoulder sockets
        acc.append(s.ball(.04, (sx * .168, 0, 1.396), seg=10))
    # the neck: a stout tapered column leaning into the head, a ring under the jaw
    acc.append(sweep([((0, .004, 1.44), .052, .05), ((0, 0, 1.47), .044, .042), ((0, -.004, 1.497), .039, .038),
                      ((0, -.005, 1.503), .043, .042), ((0, -.006, 1.513), .043, .042), ((0, -.007, 1.519), .038, .037),
                      ((0, -.012, 1.555), .037, .036)], seg=12, ref=(1, 0, 0), caps=(0, 0)))
    return body, acc


def uniform_pelvis():
    """The dress shell with its petal plates, the belt, the hammer loop and the belt hammer — tilted as one."""
    body, acc, belt_hammer = [], [], []
    inside = [(0.827, .213, .171, 2.4, 0, .032), (0.855, .18, .14, 2.4, 0, .026), (0.900, .13, .10, 2.3, 0, .012)]  # the hollow under the hem
    body.append(s.loft(U_DRESS + inside, seg=24))
    body.append(petal(U_DRESS, -133, -47, 1.07, .816, .02, .007, .011, nu=6, nv=4))    # the apron
    body.append(petal(U_DRESS, 47, 133, 1.07, .816, .02, .007, .011, nu=6, nv=4))      # the back plate
    body.append(petal(U_DRESS, -43, 43, 1.07, .82, .018, .006, .010, nu=6, nv=4))     # her left hip
    body.append(petal(U_DRESS, 137, 223, 1.07, .82, .018, .006, .010, nu=6, nv=4))    # her right hip
    # a thin belt right under the waist, with a buckle
    za, zb = 1.060, 1.086
    a0, b0, n0, x0, y0 = at(U_DRESS, za)
    a1, b1, n1, x1, y1 = at(U_DRESS, zb)
    k = .014
    acc.append(s.loft([(za - .004, a0 + k - .005, b0 + k - .005, n0, x0, y0), (za, a0 + k, b0 + k, n0, x0, y0),
                       (zb, a1 + k, b1 + k, n1, x1, y1), (zb + .004, a1 + k - .005, b1 + k - .005, n1, x1, y1)], seg=24))
    mid = on(U_DRESS, (za + zb) / 2, math.radians(-90), k)
    bronze = [s.rbox((.044, .016, .036), (mid.x, mid.y - .002, mid.z), r=.006, seg=1)]
    glass, clips = vials(U_DRESS, (za, zb), k, (-66, -54, -42))
    bronze += clips
    # the mallet hangs head up in a loop on the right hip, its handle lying back along the bell of the dress;
    # the loop is a ring under the head on a strap from the belt
    hz = 1.0
    hip = on(U_DRESS, hz, math.radians(180))
    m = (Matrix.Translation((hip.x - .056, hip.y - .012, hz)) @ Matrix.Rotation(math.radians(38), 4, "X")
         @ Matrix.Rotation(math.radians(6), 4, "Y") @ Matrix.Translation(-HAMMER_HEAD))
    belt_hammer += hammer(m, U_MALLET)
    ring_z = HAMMER_HEAD.z - .043
    acc.append(xform(torus(.037, .0075, seg=14, rseg=6), m @ Matrix.Translation((0, 0, ring_z))))
    p0 = m @ V((.034, 0, ring_z))
    p1, p2 = on(U_DRESS, 1.035, math.radians(180), .011), on(U_DRESS, 1.076, math.radians(180), .009)
    p1.y = p2.y = p0.y
    acc.append(sweep([(p0, .017, .007), ((p0 + p1) / 2 + V((.004, 0, .004)), .017, .007), (p1, .017, .007), (p2, .017, .007)],
                     seg=8, n=3.0, ref=(0, 1, 0), caps=(.5, .5)))
    for group in (body, acc, belt_hammer, bronze, glass):
        turn(group, U_WAIST, "Y", U_PELVIS_TILT)
    EXTRA.add("Bronze", bronze)
    EXTRA.add("SerumVials", glass)
    return body, acc, belt_hammer


# ---- uniform, the lower bodies: the wheel (the game's) and the heels (--heels)

# the thigh both lower bodies share, hip to above the knee: (z, a, b, y)
U_THIGH = [(.925, .074, .08, 0), (.85, .088, .098, -.004), (.74, .078, .088, -.005), (.62, .06, .066, -.004)]
U_STOCKING = .78   # the stocking-top line, just under the hem


def uniform_stocking_top(x_at, y, seg=14):
    """A thin raised line round the thigh at U_STOCKING (x_at(z) = the thigh's centre there)."""
    hi, lo = U_THIGH[1], U_THIGH[2]
    k = (U_STOCKING - lo[0]) / (hi[0] - lo[0])
    a, b = lo[1] + (hi[1] - lo[1]) * k, lo[2] + (hi[2] - lo[2]) * k
    return sweep([((x_at(z), y, z), a + da, b + da) for z, da in ((U_STOCKING + .008, -.003), (U_STOCKING + .005, .0045),
                                                                 (U_STOCKING - .005, .0045), (U_STOCKING - .008, -.003))],
                 seg=seg, caps=(0, 0))


def uniform_leg(sign):
    """One long leg, all graphite (her stockings): a full thigh tapering to the knee (straight across the cut, a
    ball inside it closes the bend), a round calf, a thin ankle, a pointed pump on an 11 cm stiletto. Symmetric
    about its own x, so the game's bend hint points forward (the shoe)."""
    x = sign * HIP_X
    limb = sweep([((x, y, z), a, b) for z, a, b, y in U_THIGH] +
                 [((x, -.002, KNEE_Z + .03), .046, .05), ((x, -.002, KNEE_Z - .03), .046, .05),   # no ring in the cut itself
                  ((x, .008, .43), .05, .059), ((x, .015, .39), .053, .065), ((x, .016, .34), .049, .059),
                  ((x, .012, .28), .04, .046), ((x, .006, .2), .03, .034), ((x, .003, .155), .026, .029),
                  ((x, .002, .132), .025, .028)],
                 seg=14, caps=(.22, .4))
    knee = s.ball(.0425, (x, -.002, KNEE_Z + .004), seg=12)
    band = uniform_stocking_top(lambda z: x, -.004)
    foot = sweep([((x, .046, .122), .022, .018), ((x, .016, .116), .028, .032), ((x, -.034, .075), .031, .025),
                  ((x, -.088, .03), .035, .019), ((x, -.134, .01), .029, .013), ((x, -.165, .006), .013, .008)],
                 seg=12, n=2.4, caps=(.6, .9))
    heel = sweep([((x, .049, 0), .006, .006), ((x, .049, .006), .0072, .0072), ((x, .049, .012), .006, .006),
                  ((x, .0485, .018), .0066, .0066), ((x, .047, .06), .0085, .0085), ((x, .04, .1), .016, .016),
                  ((x, .03, .118), .015, .015)], seg=8, caps=(0, .5))
    for bm in (foot, heel):
        for v in bm.verts:
            v.co.z = max(v.co.z, 0.0)                                                # a flat sole on the floor
    obj = s.part("AccentLeg0" if sign > 0 else "AccentLeg1", [limb, knee, band, foot, heel], sharp_angle=SHARP)
    return s.split_at(obj, KNEE_Z)




def uniform_unicycle(P):
    """The thighs press together, knees forward, and run into one graphite shank (a mermaid line: a pinch at the
    knee, a calf, a thin ankle); under it a stout white fork with white hub discs straddles a single fat wheel."""
    lean = (.09, .086, .074, .058)
    for sx in (-1, 1):
        P.add("Accent", sweep([((sx * lx, y - (.925 - z) * .07, z), a, b) for (z, a, b, y), lx in zip(U_THIGH, lean)] +
                              [((sx * .05, -.028, .56), .046, .054), ((sx * .04, -.03, .52), .034, .045)],
                              seg=10, caps=(.22, .5)))
        P.add("Accent", uniform_stocking_top(lambda z, sx=sx: sx * .078, -.015, seg=10))
    # the web between the thighs, inside them above and taking over at the knee, then the shank
    P.add("Accent", s.loft([(.325, .054, .046, 2.4, 0, -.002), (.36, .064, .054, 2.4, 0, -.003), (.42, .08, .068, 2.4, 0, -.008),
                            (.50, .074, .058, 2.4, 0, -.03), (.56, .1, .056, 2.6, 0, -.028), (.62, .116, .06, 2.6, 0, -.025),
                            (.74, .148, .074, 2.6, 0, -.017), (.85, .168, .08, 2.6, 0, -.008), (.90, .15, .062, 2.6, 0, -.002)],
                           seg=16))
    # fork: a crown under the shank, two stout blades down to the axle, hub discs
    P.add("Body", s.loft([(.28, .078, .04, 3.0), (.29, .088, .05, 3.0), (.32, .09, .056, 2.8, 0, -.001),
                          (.37, .076, .057, 2.6, 0, -.003), (.405, .066, .052, 2.4, 0, -.006)], seg=16))
    for sx in (-1, 1):
        P.add("Grey", sweep([((sx * .07, -.001, .33), .021, .046, 3.0), ((sx * .072, 0, .24), .021, .04, 3.0),
                             ((sx * .072, 0, WHEEL_R - .012), .021, .042, 3.0)], seg=8, caps=(.4, 1.2)))
        P.add("Bronze", s.rcyl(.046, .016, (sx * .095, 0, WHEEL_R), axis="X", seg=14, r=.005, bevel_seg=1))
        P.add("Accent", s.rcyl(.019, .014, (sx * .106, 0, WHEEL_R), axis="X", seg=10, r=.004))
    P.add("Accent", s.rcyl(.011, .214, (0, 0, WHEEL_R), axis="X", seg=8, r=.002))                   # axle
    wheel(P, U_WHEEL_W, .084, .06)


# --------------------------------------------------------------------------- look "corset" (the second pass)

C_PELVIS_TILT = math.radians(10.0)  # about Y through the waist: her right hip (the mallet's) pushed up and out
C_PELVIS_PITCH = math.radians(5.0)  # about X through the waist: the rear pushed back and up, the back arched
C_WAIST = V((0.012, -0.018, 1.10))
C_PELVIS = (Matrix.Translation(C_WAIST) @ Matrix.Rotation(C_PELVIS_TILT, 4, "Y") @ Matrix.Rotation(C_PELVIS_PITCH, 4, "X")
          @ Matrix.Translation(-C_WAIST))   # the skirt and all on it, as one
C_WHEEL_W = 0.08
C_MALLET = [(0, -.076), (.03, -.074), (.045, -.062), (.046, -.026), (.031, -.015), (.031, .015), (.046, .026),
            (.045, .062), (.03, .074), (0, .076)]                                     # head radius 0.046, 0.33 m long
C_CAP = dict(z=1.725, height=.104, cross=(.036, .016, .086), cross_z=.06)
C_ARM = dict(upper=((.036, .036), (.034, .035), (.031, .032), (.025, .026)), elbow=.028,
             glove=((.023, .024), (.028, .03), (.026, .028), (.019, .021)), wrist=.022,
             cuff=((.03, .024, .025), (.037, .035, .037), (.062, .0345, .0365), (.07, .026, .027)))
C_HAND = dict(palm=((.024, .016), (.033, .014)), rho=.027,
              fingers=((75, .038, .016), (30, .04, .0165), (-15, .04, .0165), (-60, .039, .016), (-105, .038, .015),
                       (-150, .036, .014), (-200, .032, .012)),
              thumb=((.028, .013), (.033, .012), (.036, .01)))
C_FIST = (.026, 1)

# the bodice: a ribcage tapering in a curve to a wasp waist, pushed forward under an arched back and a little to her
# left over the cocked hip; sloped shoulders  (z, a, b, n, x, y)
C_CHEST = [(1.118, .056, .049, 2.2, .014, -.022), (1.150, .060, .052, 2.2, .013, -.023), (1.185, .069, .058, 2.2, .011, -.023),
         (1.220, .082, .067, 2.2, .009, -.023), (1.255, .098, .077, 2.3, .006, -.022), (1.290, .114, .086, 2.3, .003, -.020),
         (1.325, .127, .089, 2.3, 0, -.016), (1.360, .136, .086, 2.3, 0, -.009), (1.386, .141, .080, 2.2, 0, -.004),
         (1.406, .134, .072, 2.1, 0, -.001), (1.426, .112, .064, 2.1, 0, .001), (1.445, .08, .054, 2.1, 0, .003),
         (1.462, .05, .044, 2.1, 0, .004)]
# the bust: one teardrop cup (x mirrored) — a slope from the collar bone to the apex, a crisp step under it
C_CUP = [(1.243, .030, .018, 2.0, .066, -.087), (1.250, .052, .044, 2.2, .066, -.094), (1.268, .059, .058, 2.2, .066, -.094),
       (1.292, .060, .062, 2.2, .066, -.092), (1.320, .057, .054, 2.2, .066, -.088), (1.350, .049, .042, 2.2, .065, -.080),
       (1.378, .037, .026, 2.2, .063, -.072), (1.400, .020, .008, 2.0, .061, -.066)]
# the skirt: a short trumpet from the cinched waist — close over the hips, flaring at the hem, a bustle behind
# (z falling; in the pelvis' own frame, before C_PELVIS turns it)
C_DRESS = [(1.100, .056, .047, 2.4, .012, -.018), (1.085, .078, .064, 2.4, .010, -.014), (1.065, .108, .086, 2.4, .006, -.009),
         (1.040, .135, .110, 2.4, .004, -.003), (1.010, .155, .136, 2.4, .005, -.002), (0.975, .170, .160, 2.4, .010, -.003),
         (0.935, .188, .186, 2.4, .017, 0), (0.895, .215, .208, 2.4, .024, .004), (0.875, .232, .222, 2.4, .028, .012)]
# the slit over her left thigh: an inverted V, C_SLIT_HALF degrees to each side at the hem, closing at C_SLIT_TOP — the
# thigh and its garters show through, and the left hand hangs in it (a closed flank there would swallow the hand:
# 2 cm between the thigh and the fingers)
C_SLIT, C_SLIT_HALF, C_SLIT_TOP = -14.0, 25.0, 1.0


def corset_torso():
    body, acc = [], []
    down = C_CHEST[::-1]
    body.append(side_seams(s.loft(C_CHEST, seg=20, round_caps=.01), .104))
    for sx in (-1, 1):                                                                  # the bust
        body.append(s.loft([(z, a, b, n, sx * x, y) for z, a, b, n, x, y in C_CUP], seg=12))
    # the plunging neckline: a graphite V from the collar bones down between the cups to the corset
    acc.append(petal(down, -128, -52, 1.445, 1.195, 0, .003, .009, nu=4, nv=7, narrow=.5))
    # the open back: a graphite V from the shoulder blades to the corset, laced across in white
    acc.append(petal(down, 58, 122, 1.40, 1.20, 0, .003, .009, nu=4, nv=4, narrow=.2))
    for side in (-1, 1):
        lace = []
        for k in range(4):
            z = 1.362 - k * .045
            spread = 23.0 * (.2 + .8 * (z - 1.20) / (1.40 - 1.20)) * .8
            lace.append((on(down, z, math.radians(90 + side * spread * (1 if k % 2 == 0 else -1)), .003), .0045, .0075))
        body.append(sweep(lace, seg=6, n=2.6, ref=(0, 1, 0), caps=(0, 0)))
    # the corset: a graphite waist cincher, concave, flaring over the ribs above and the hips below
    acc.append(s.loft([(1.064, .062, .050, 2.3, .013, -.019), (1.072, .075, .061, 2.3, .013, -.019),
                       (1.090, .066, .056, 2.3, .014, -.021), (1.118, .061, .054, 2.2, .014, -.022),
                       (1.150, .065, .057, 2.2, .013, -.023), (1.185, .074, .063, 2.2, .011, -.023),
                       (1.212, .084, .071, 2.2, .009, -.023), (1.219, .074, .062, 2.2, .009, -.023)], seg=16))
    for sx in (-1, 1):                                                                  # the shoulder sockets
        acc.append(s.ball(.034, (sx * .17, 0, 1.397), seg=10))
    # the neck: a slim porcelain column leaning into the head, a graphite choker with a tag
    body.append(sweep([((0, .004, 1.44), .046, .044), ((0, 0, 1.47), .038, .037), ((0, -.006, 1.515), .034, .033),
                       ((0, -.012, 1.555), .034, .033)], seg=12, ref=(1, 0, 0), caps=(0, 0)))
    acc.append(sweep([((0, -.0035, 1.489), .031, .030), ((0, -.004, 1.493), .0395, .0385), ((0, -.006, 1.513), .0395, .0385),
                      ((0, -.0065, 1.517), .031, .030)], seg=12, ref=(1, 0, 0), caps=(0, 0)))
    EXTRA.add("Bronze", s.rbox((.015, .009, .022), (0, -.0455, 1.489), r=.003, seg=1))
    return body, acc


def corset_pelvis():
    """The skirt (a shell with its petal plates and the slit), the hips under it, the belt, the hammer loop and the
    belt hammer — turned as one by C_PELVIS."""
    body, acc, belt_hammer = [], [], []
    wall = .013
    inside = [(z, a - wall, b - wall, n, x, y) for z, a, b, n, x, y in (C_DRESS[8], C_DRESS[6], C_DRESS[4], C_DRESS[3])]
    inside[0] = (C_DRESS[-1][0] + .004,) + inside[0][1:]
    shell = s.loft(C_DRESS + inside + [(1.062, .06, .045, 2.4, .006, -.008)], seg=20)
    top, bot = 1.06, .862
    cut = wedge(C_DRESS, ((C_SLIT, C_SLIT_TOP), (C_SLIT - C_SLIT_HALF - 1, bot - .01), (C_SLIT + C_SLIT_HALF + 1, bot - .01)), (0, .01))
    body.append(s.boolean(shell, cut))
    body.append(petal(C_DRESS, -133, -47, top, bot, .02, .007, .011, nu=6, nv=4))        # the apron
    body.append(petal(C_DRESS, -45, C_SLIT - 1, top, bot + .004, .018, .009, .010, nu=3, nv=4, open1=C_SLIT_HALF,
                      open_from=C_SLIT_TOP))                                             # a gusset before the slit
    body.append(petal(C_DRESS, 47, 133, top, bot, .02, .007, .011, nu=6, nv=4))          # the back plate
    body.append(petal(C_DRESS, 137, 223, top, bot + .004, .018, .0075, .010, nu=6, nv=4))  # her right hip
    body.append(petal(C_DRESS, C_SLIT + 1, 43, top, bot + .004, .018, .0075, .010, nu=6, nv=4, open0=C_SLIT_HALF,
                      open_from=C_SLIT_TOP))                                             # her left hip, behind the slit
    # the hips under the skirt: plain graphite, round, seen in the slit and under the hem (its top in the shell's)
    acc.append(s.loft([(.848, .05, .035, 2.0, 0, .012), (.856, .10, .07, 2.0, 0, .014), (.876, .15, .105, 2.1, 0, .017),
                       (.908, .17, .125, 2.2, 0, .02), (.95, .16, .125, 2.2, 0, .018), (1.0, .14, .11, 2.3, 0, .01),
                       (1.04, .118, .094, 2.4, .003, 0), (1.056, .105, .08, 2.4, .005, -.006)], seg=14))
    acc.append(s.ball(.09, (0, .082, .925), seg=12, scale=(1.62, .92, .95)))           # the rear: one smooth bustle
    # a thin belt under the corset, with a buckle
    za, zb = 1.044, 1.062
    a0, b0, n0, x0, y0 = at(C_DRESS, za)
    a1, b1, n1, x1, y1 = at(C_DRESS, zb)
    k = .009
    acc.append(s.loft([(za - .004, a0 + k - .005, b0 + k - .005, n0, x0, y0), (za, a0 + k, b0 + k, n0, x0, y0),
                       (zb, a1 + k, b1 + k, n1, x1, y1), (zb + .004, a1 + k - .005, b1 + k - .005, n1, x1, y1)], seg=20))
    mid = on(C_DRESS, (za + zb) / 2, math.radians(-90), k)
    bronze = [s.rbox((.036, .016, .03), (mid.x, mid.y - .002, mid.z), r=.006, seg=1)]
    glass, clips = vials(C_DRESS, (za, zb), k, (-68, -56, -44))
    bronze += clips
    # the mallet hangs head up in a loop on the right hip, its handle lying back along the flare of the skirt;
    # the loop is a ring under the head on a strap from the belt
    hz = .995
    hip = on(C_DRESS, hz, math.radians(180))
    m = (Matrix.Translation((hip.x - .066, hip.y - .012, hz)) @ Matrix.Rotation(math.radians(20), 4, "X")
         @ Matrix.Rotation(math.radians(15), 4, "Y") @ Matrix.Translation(-HAMMER_HEAD))
    belt_hammer += hammer(m, C_MALLET)
    ring_z = HAMMER_HEAD.z - .05
    acc.append(xform(torus(.037, .0075, seg=14, rseg=6), m @ Matrix.Translation((0, 0, ring_z))))
    p0 = m @ V((.034, 0, ring_z))
    p1, p2 = on(C_DRESS, 1.02, math.radians(180), .009), on(C_DRESS, 1.055, math.radians(180), .007)
    p1.y = p2.y = p0.y
    acc.append(sweep([(p0, .017, .007), ((p0 + p1) / 2 + V((.004, 0, .004)), .017, .007), (p1, .017, .007), (p2, .017, .007)],
                     seg=8, n=3.0, ref=(0, 1, 0), caps=(.5, .5)))
    for group in (body, acc, belt_hammer, bronze, glass):
        for bm in group:
            xform(bm, C_PELVIS)
    EXTRA.add("Bronze", bronze)
    EXTRA.add("SerumVials", glass)
    return body, acc, belt_hammer


# ---- corset, the lower bodies: the wheel (the game's) and the heels (--heels)

C_STOCKING = .80   # the stocking-top band, high on the thigh under the hem
C_GARTER = .872    # the garter straps run up from the band to here (under the skirt; they are the leg's own)


def corset_stocking(table, x, phis, seg=14):
    """The top of a stocking on a limb lofted from `table` (z falling), centred on x: a raised band (a lace cuff)
    at C_STOCKING, and garter straps from it up to C_GARTER at the angles `phis` (degrees)."""
    out = []
    a, b, n, x0, y0 = at(table, C_STOCKING)
    out.append(s.loft([(C_STOCKING - .019, a - .004, b - .004, n), (C_STOCKING - .015, a + .011, b + .011, n),
                       (C_STOCKING - .002, a + .0135, b + .0135, n), (C_STOCKING + .011, a + .011, b + .011, n),
                       (C_STOCKING + .015, a - .004, b - .004, n)], seg=seg, loc=(x + x0, y0, 0)))
    for phi in phis:
        r = math.radians(phi)
        ref = (math.sin(r), -math.cos(r), 0)                       # along the surface, round the limb
        pts = [on(table, z, r, .004) + V((x, 0, 0)) for z in (C_STOCKING + .004, (C_STOCKING + C_GARTER) / 2, C_GARTER)]
        out.append(sweep([(pt, .01, .005) for pt in pts], seg=6, n=3.0, ref=ref, caps=(0, 0)))
    return out




# one leg from the hip down to the ankle, round its own axis: (z, a, b, n, x, y), z falling
C_LEG = [(.925, .066, .08, 2.2, 0, 0), (.86, .086, .102, 2.2, 0, -.004), (.76, .068, .086, 2.2, 0, -.006),
       (.63, .058, .064, 2.2, 0, -.004), (KNEE_Z + .03, .044, .048, 2.2, 0, -.002), (KNEE_Z - .03, .044, .048, 2.2, 0, -.002),
       (.445, .045, .052, 2.2, 0, .003), (.415, .049, .060, 2.2, 0, .011), (.385, .051, .064, 2.2, 0, .016),
       (.34, .047, .057, 2.2, 0, .016),
       (.28, .037, .043, 2.2, 0, .012), (.21, .027, .031, 2.2, 0, .007), (.17, .022, .025, 2.2, 0, .004),
       (.148, .021, .024, 2.2, 0, .003)]


def corset_leg(sign):
    """One long leg, all graphite (her stockings): a full thigh tapering to the knee (straight across the cut, no
    ring in it; a ball inside closes the bend), a round calf, a thin ankle, a pointed pump on a 13 cm stiletto
    and a small platform; high on the thigh the stocking band with four garters. Symmetric about its own
    x, so the game's bend hint points forward (the shoe)."""
    x = sign * HIP_X
    limb = sweep([((x, y, z), a, b) for z, a, b, n, _, y in C_LEG], seg=14, caps=(.22, .4))
    knee = s.ball(.041, (x, -.002, KNEE_Z + .004), seg=12)
    top = corset_stocking(C_LEG, x, (-125, -55, 55, 125))
    foot = sweep([((x, .044, .138), .02, .018), ((x, .014, .132), .026, .03), ((x, -.03, .092), .028, .024),
                  ((x, -.072, .054), .032, .019), ((x, -.112, .042), .03, .013), ((x, -.142, .037), .014, .009)],
                 seg=12, n=2.4, caps=(.6, .9))
    sole = s.rbox((.06, .07, .034), (x, -.096, .017), r=.012, seg=1)                   # the platform
    heel = sweep([((x, .05, 0), .0066, .0066), ((x, .0495, .024), .0064, .0064), ((x, .048, .07), .008, .008),
                  ((x, .042, .112), .018, .018), ((x, .032, .134), .018, .017)], seg=8, caps=(0, .5))
    obj = s.part("AccentLeg0" if sign > 0 else "AccentLeg1", [limb, knee, foot, sole, heel] + top, sharp_angle=SHARP)
    return s.split_at(obj, KNEE_Z)




# the joined legs: one sleek column from full hips to a thin ankle, the knee forward  (z, a, b, n, x, y), z falling
C_COLUMN = [(.94, .14, .08, 2.6, 0, 0), (.90, .17, .098, 2.6, 0, -.003), (.84, .172, .1, 2.6, 0, -.006),
          (.74, .15, .088, 2.6, 0, -.012), (.64, .114, .07, 2.5, 0, -.02), (.56, .078, .058, 2.4, 0, -.027),
          (.50, .058, .054, 2.3, 0, -.028), (.45, .071, .063, 2.3, 0, -.014), (.41, .073, .063, 2.3, 0, -.007),
          (.36, .056, .05, 2.3, 0, -.003), (.33, .048, .042, 2.3, 0, -.002), (.30, .046, .04, 2.3, 0, -.001)]


def corset_unicycle(P):
    """The legs as one graphite mermaid column (full hips, a pinch at the knee, a calf, a thin ankle) with the
    stocking band and four garters round it; a white fairing flares from the ankle over the top of a single fat
    wheel, held in a slim graphite fork with white hub discs."""
    P.add("Accent", s.loft(C_COLUMN[::-1], seg=16))
    P.add("Accent", corset_stocking(C_COLUMN, 0, (-122, -58, 58, 122), seg=16))
    # a white fairing flares from the ankle over the top of the wheel (the hem of the mermaid line); under it
    # a graphite fork, two blades down to the axle, white hub discs
    P.add("Body", s.loft([(.268, .084, .074, 2.6), (.276, .092, .082, 2.6), (.292, .088, .078, 2.6, 0, -.001),
                          (.318, .068, .06, 2.5, 0, -.001), (.342, .054, .048, 2.4, 0, -.002), (.357, .0505, .0445, 2.3, 0, -.003),
                          (.378, .043, .038, 2.3, 0, -.004)], seg=16))
    for sx in (-1, 1):
        P.add("Grey", sweep([((sx * .062, -.001, .30), .014, .034, 3.0), ((sx * .064, 0, .24), .014, .03, 3.0),
                               ((sx * .064, 0, WHEEL_R - .01), .014, .034, 3.0)], seg=8, caps=(.4, 1.2)))
        P.add("Bronze", s.rcyl(.042, .014, (sx * .082, 0, WHEEL_R), axis="X", seg=14, r=.005, bevel_seg=1))
        P.add("Accent", s.rcyl(.018, .012, (sx * .093, 0, WHEEL_R), axis="X", seg=10, r=.004))
    P.add("Accent", s.rcyl(.011, .19, (0, 0, WHEEL_R), axis="X", seg=8, r=.002))                    # axle
    wheel(P, C_WHEEL_W, .078, .054)


# --------------------------------------------------------------------------- what the micro look builds on (also the experiments')

DOWN = C_CHEST[::-1]       # the corset bodice, z falling (what on() and petal() read)

def row(table, z):
    return (z, *at(table, z))


def band(table, z, h, proud, seg=20):
    """A raised ring round a lofted surface (table z falling) at height z, h tall, `proud` out of it."""
    lo, hi = at(table, z - h / 2), at(table, z + h / 2)
    return s.loft([(z - h / 2 - .003, lo[0] + proud - .005, lo[1] + proud - .005, lo[2], lo[3], lo[4]),
                   (z - h / 2, lo[0] + proud, lo[1] + proud, lo[2], lo[3], lo[4]),
                   (z + h / 2, hi[0] + proud, hi[1] + proud, hi[2], hi[3], hi[4]),
                   (z + h / 2 + .003, hi[0] + proud - .005, hi[1] + proud - .005, hi[2], hi[3], hi[4])], seg=seg)


def stocking_tops(table, z_band, z_top, phis, seg=16):
    """A lace stocking band round the joined legs at z_band and garter straps up to z_top: (band, [garters])."""
    a, b, n, x0, y0 = at(table, z_band)
    lace = s.loft([(z_band - .022, a - .004, b - .004, n), (z_band - .018, a + .011, b + .011, n),
                   (z_band - .004, a + .015, b + .015, n), (z_band + .010, a + .011, b + .011, n),
                   (z_band + .014, a - .004, b - .004, n)], seg=seg, loc=(x0, y0, 0))
    garters = []
    for phi in phis:
        r = R(phi)
        ref = (math.sin(r), -math.cos(r), 0)
        pts = [on(table, z, r, .004) for z in (z_band + .004, (z_band + z_top) / 2, z_top)]
        garters.append(sweep([(pt, .011, .005) for pt in pts], seg=6, n=3.0, ref=ref, caps=(0, 0)))
    return lace, garters


def hammer_on_hip(table, belt, hz, mallet, dx=-.066, rx=20, ry=15, loop_drop=.05, bronze=None):
    """The belt (a band at belt=(za, zb), a buckle in front) and the mallet hung head up in a loop on her right hip,
    as on the corset: (acc, belt_hammer)."""
    acc, bh = [], []
    za, zb = belt
    k = .009
    acc.append(band(table, (za + zb) / 2, zb - za, k))
    mid = on(table, (za + zb) / 2, R(-90), k)
    (acc if bronze is None else bronze).append(s.rbox((.036, .016, .03), (mid.x, mid.y - .002, mid.z), r=.006, seg=1))
    hip = on(table, hz, R(180))
    m = (Matrix.Translation((hip.x + dx, hip.y - .012, hz)) @ Matrix.Rotation(R(rx), 4, "X")
         @ Matrix.Rotation(R(ry), 4, "Y") @ Matrix.Translation(-HAMMER_HEAD))
    bh += hammer(m, mallet)
    ring_z = HAMMER_HEAD.z - loop_drop
    acc.append(xform(torus(.037, .0075, seg=14, rseg=6), m @ Matrix.Translation((0, 0, ring_z))))
    p0 = m @ V((.034, 0, ring_z))
    p1, p2 = on(table, (za + zb) / 2 - .03, R(180), .009), on(table, (za + zb) / 2, R(180), .007)
    p1.y = p2.y = p0.y
    acc.append(sweep([(p0, .017, .007), ((p0 + p1) / 2 + V((.004, 0, .004)), .017, .007), (p1, .017, .007), (p2, .017, .007)],
                     seg=8, n=3.0, ref=(0, 1, 0), caps=(.5, .5)))
    return acc, bh


def fork_and_wheel(P, top=.30, fairing=True):
    """The corset's fork under the joined legs: a white fairing over the wheel (optional), two slim graphite
    blades, white hub discs, the axle and the wheel."""
    if fairing:
        P.add("Body", s.loft([(.268, .084, .074, 2.6), (.276, .092, .082, 2.6), (.292, .088, .078, 2.6, 0, -.001),
                              (.318, .068, .06, 2.5, 0, -.001), (.342, .054, .048, 2.4, 0, -.002),
                              (.357, .0505, .0445, 2.3, 0, -.003), (.378, .043, .038, 2.3, 0, -.004)], seg=16))
    else:
        P.add("Accent", s.loft([(top - .04, .07, .05, 2.6), (top, .075, .055, 2.6), (top + .05, .06, .05, 2.4)], seg=16))
    for sx in (-1, 1):
        P.add("Grey", sweep([((sx * .062, -.001, top), .014, .034, 3.0), ((sx * .064, 0, .24), .014, .03, 3.0),
                               ((sx * .064, 0, WHEEL_R - .01), .014, .034, 3.0)], seg=8, caps=(.4, 1.2)))
        P.add("Bronze", s.rcyl(.042, .014, (sx * .082, 0, WHEEL_R), axis="X", seg=14, r=.005, bevel_seg=1))
        P.add("Accent", s.rcyl(.018, .012, (sx * .093, 0, WHEEL_R), axis="X", seg=10, r=.004))
    P.add("Accent", s.rcyl(.011, .19, (0, 0, WHEEL_R), axis="X", seg=8, r=.002))
    wheel(P, C_WHEEL_W, .078, .054)


def turned(groups, m):
    for group in groups:
        for bm in group:
            xform(bm, m)


# the hips without a skirt over them (z falling, in the pelvis' own frame like the corset's skirt): from the corset's
# wasp waist out to round hips and into the top of the joined legs
HIPS = [(1.100, .056, .047, 2.3, .012, -.018), (1.075, .078, .062, 2.3, .009, -.012), (1.045, .108, .084, 2.3, .005, -.002),
        (1.000, .136, .104, 2.3, .002, .010), (0.950, .152, .112, 2.3, 0, .016), (0.900, .160, .108, 2.4, 0, .012),
        (0.860, .160, .100, 2.5, 0, .002), (0.820, .148, .092, 2.6, 0, -.006)]
# the joined legs under bare hips: the corset's column a little slimmer, so the thighs stay inside the hips' line
X_COLUMN = [(z, a * .92, b * .97, n, x, y) for z, a, b, n, x, y in C_COLUMN]


def side_seams(bm, x=.112):
    """The enamel shell's side seams: a panel line down each flank, where its front and back halves would meet."""
    for sx in (-1, 1):
        s.groove(bm, "X", sx * x, width=.0045, depth=.002)
    return bm


def hips():
    """Graphite round hips running smoothly into the joined legs (X_COLUMN)."""
    return [s.loft(HIPS, seg=20)]


# --------------------------------------------------------------------------- micro

def micro_torso():
    body, acc = [], []
    cut = 1.335                                                       # the strapless line, straight round under the shoulders
    lower = [r for r in C_CHEST if r[0] < cut] + [row(DOWN, cut + .004)]
    upper = [row(DOWN, cut - .004)] + [r for r in C_CHEST if r[0] > cut]
    body.append(side_seams(s.loft(lower, seg=20, round_caps=.01), .104))
    acc.append(s.loft(upper, seg=20, round_caps=.01))
    body += [s.loft([(z, a, b, n, sx * x, y) for z, a, b, n, x, y in C_CUP], seg=12) for sx in (-1, 1)]
    body.append(band(DOWN, cut + .002, .012, .005))                     # the neckline's rolled edge
    acc.append(sweep([((0, .004, 1.44), .046, .044), ((0, 0, 1.47), .038, .037), ((0, -.006, 1.515), .034, .033),
                      ((0, -.012, 1.555), .034, .033)], seg=12, ref=(1, 0, 0), caps=(0, 0)))
    body.append(sweep([((0, -.0035, 1.489), .036, .035), ((0, -.004, 1.493), .0425, .0415), ((0, -.006, 1.507), .0425, .0415),
                       ((0, -.0065, 1.511), .036, .035)], seg=12, ref=(1, 0, 0), caps=(0, 0)))   # a white ribbon choker
    EXTRA.add("Bronze", xform(s.rbox((.026, .006, .026), (0, 0, 0), r=.004, seg=1, rot=(0, R(45), 0)), Matrix.Translation((0, -.046, 1.5))))
    acc.append(s.loft([(1.064, .062, .050, 2.3, .013, -.019), (1.072, .075, .061, 2.3, .013, -.019),
                       (1.090, .066, .056, 2.3, .014, -.021), (1.118, .061, .054, 2.2, .014, -.022),
                       (1.150, .065, .057, 2.2, .013, -.023), (1.170, .07, .06, 2.2, .012, -.023),
                       (1.178, .062, .052, 2.2, .012, -.023)], seg=16))                  # a graphite sash
    for sx in (-1, 1):
        acc.append(s.ball(.034, (sx * .17, 0, 1.397), seg=10))
    # the bow at the small of the back: two loops, a knot, two tails
    knot = V((.013, .052, 1.125))
    for sx in (-1, 1):
        loop = [knot + V((sx * dx, dy, dz)) for dx, dy, dz in ((.012, 0, 0), (.05, .016, .03), (.085, .014, .012),
                                                             (.078, .01, -.022), (.04, .006, -.014), (.012, 0, 0))]
        acc.append(sweep([(p, .007, .02) for p in loop], seg=6, n=2.6, ref=(0, 1, 0), caps=(.3, .3)))
        acc.append(sweep([(knot + V((sx * .008, .004, -.01)), .005, .018), (knot + V((sx * .03, .018, -.09)), .005, .022),
                          (knot + V((sx * .042, .026, -.16)), .004, .026)], seg=6, n=2.6, ref=(0, 1, 0), caps=(.3, .3)))
    acc.append(s.ball(.019, knot + V((0, .006, 0)), seg=10, scale=(1.1, .8, 1)))
    return body, acc


# the micro skirt: flaring straight out of the waist, the hem high on the hips (z falling, pelvis frame)
M_SKIRT = [(1.100, .056, .047, 2.4, .012, -.018), (1.085, .080, .066, 2.4, .010, -.014), (1.065, .118, .094, 2.4, .006, -.008),
           (1.040, .158, .130, 2.4, .004, -.002), (1.012, .196, .166, 2.4, .006, .002), (0.990, .226, .196, 2.4, .010, .006),
           (0.978, .240, .210, 2.4, .012, .010)]


def micro_pelvis():
    body, acc, bh = [], [], []
    acc += hips()
    wall = .012
    inside = [(z, a - wall, b - wall, n, x, y) for z, a, b, n, x, y in (M_SKIRT[6], M_SKIRT[5], M_SKIRT[4])]
    inside[0] = (M_SKIRT[-1][0] + .004,) + inside[0][1:]
    body.append(s.loft(M_SKIRT + inside + [(1.03, .14, .11, 2.4, .004, 0)], seg=24))
    for p0 in range(-180, 180, 90):                                         # the upper tier
        body.append(petal(M_SKIRT, p0 + 2, p0 + 88, 1.07, 1.0, .015, .006, .010, nu=6, nv=4, open_from=1.2))
    for k in range(14):                                                     # the scalloped frill under it
        p0 = -180 + k * 360 / 14
        body.append(petal(M_SKIRT, p0, p0 + 360 / 14 + 2, 1.0, .968, .014, .012, .010, nu=4, nv=2, power=2.0))
    bronze = []
    a, b = hammer_on_hip(M_SKIRT, (1.052, 1.07), .995, C_MALLET, bronze=bronze)
    acc += a
    bh += b
    glass, clips = vials(M_SKIRT, (1.052, 1.07), .009, (-68, -56, -44))
    bronze += clips
    turned((body, acc, bh, bronze, glass), C_PELVIS)
    EXTRA.add("Bronze", bronze)
    EXTRA.add("SerumVials", glass)
    return body, acc, bh


def micro_unicycle(P):
    P.add("Accent", s.loft(X_COLUMN[::-1], seg=16))
    lace, garters = stocking_tops(X_COLUMN, .84, .965, (-124, -56, 56, 124))
    P.add("Body", lace)
    P.add("Accent", garters)
    fork_and_wheel(P)



# --------------------------------------------------------------------------- the looks, build, report, export

class Look:
    """One look of the nurse: its own torso, skirt and lower bodies, and its numbers for the parts both looks share."""

    def __init__(self, **kw):
        self.__dict__.update(kw)


LOOKS = {
    "uniform": Look(torso=uniform_torso, pelvis=uniform_pelvis, unicycle=uniform_unicycle, leg=uniform_leg,
                    mallet=U_MALLET, cap=U_CAP, arm=U_ARM, hand=U_HAND, fist=U_FIST),
    "corset": Look(torso=corset_torso, pelvis=corset_pelvis, unicycle=corset_unicycle, leg=corset_leg,
                   mallet=C_MALLET, cap=C_CAP, arm=C_ARM, hand=C_HAND, fist=C_FIST),
    "micro": Look(torso=micro_torso, pelvis=micro_pelvis, unicycle=micro_unicycle, leg=None,
                  mallet=C_MALLET, cap=C_CAP, arm=C_ARM, hand=C_HAND, fist=C_FIST),
}
# file name -> (look, lower body); the game uses the wheel pair, the heels pair is built only by --heels
MODELS = {"robot_nurse": ("uniform", "wheel"), "robot_nurse_corset": ("corset", "wheel"), "robot_nurse_micro": ("micro", "wheel"),
          "robot_nurse_heels": ("uniform", "heels"), "robot_nurse_corset_heels": ("corset", "heels")}
GAME_MODELS = ("robot_nurse", "robot_nurse_corset", "robot_nurse_micro")
HEELS_MODELS = ("robot_nurse_heels", "robot_nurse_corset_heels")


def upper(look):
    """Everything above the lower body: torso, head, skirt, both arms and hands, both hammers."""
    EXTRA.clear()
    P = Parts()
    body, acc = look.torso()
    hb, ha, eye, cross = head(look.cap)
    pb, pa, belt_hammer = look.pelvis()
    P.add("Body", body + hb + pb)
    P.add("Accent", acc + ha + pa)
    P.add("Eye", eye)
    P.add("AccentCross", cross)
    P.add("AccentHammerBelt", belt_hammer)
    left_hand(P, arm(P, 1, look.arm), look.hand, look.mallet)
    arm(P, -1, look.arm)
    right_hand(P, look.fist)
    for role, bms in EXTRA.items():
        P.add(role, bms)
    EXTRA.clear()
    return P


def game_verts(obj):
    """The object's vertices as the engine counts them (one per position + normal + uv), world space."""
    me = obj.data
    uv = me.uv_layers.active.data if me.uv_layers.active else None
    seen = {}
    for p in me.polygons:
        for li in p.loop_indices:
            vi = me.loops[li].vertex_index
            n = me.corner_normals[li].vector if p.use_smooth else p.normal
            key = (vi, round(n.x, 3), round(n.y, 3), round(n.z, 3)) + ((round(uv[li].uv.x, 4), round(uv[li].uv.y, 4)) if uv else ())
            seen[key] = obj.matrix_world @ me.vertices[vi].co
    return list(seen.values())


def extreme(verts, d):
    """ProceduralLegs.Extreme: the middle of the vertices within 2 cm of the furthest one along d."""
    top = max(v.dot(d) for v in verts)
    near = [v for v in verts if v.dot(d) >= top - 0.02]
    return sum(near, V((0, 0, 0))) / len(near)


def bounds(objs):
    ws = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    return V([min(w[i] for w in ws) for i in range(3)]), V([max(w[i] for w in ws) for i in range(3)])


def fmt(v):
    return "(" + ", ".join(f"{c:.3f}" for c in v) + ")"


def report(name, objs):
    by = {o.name: o for o in objs}
    lo, hi = bounds(objs)
    print(f"JOINT {name} bounds {fmt(lo)} .. {fmt(hi)}  height {hi.z - lo.z:.3f}  radius {max(math.hypot(w.x, w.y) for o in objs for w in (o.matrix_world @ v.co for v in o.data.vertices)):.3f}")
    static = [o for o in objs if o.name in ("Body", "Accent", "Eye") or o.name.startswith(("AccentLeg", "AccentWheel"))]
    print(f"JOINT {name} radius without the arms and hammers {max(math.hypot(w.x, w.y) for o in static for w in (o.matrix_world @ v.co for v in o.data.vertices)):.3f}")
    reach = {o.name: max(math.hypot(w.x, w.y) for w in (o.matrix_world @ v.co for v in o.data.vertices)) for o in objs}
    print(f"JOINT {name} parts past the 0.32 capsule: " + (", ".join(f"{k} {v:.3f}" for k, v in sorted(reach.items()) if v > 0.32) or "none"))
    elo, ehi = bounds([by["Eye"]])
    print(f"JOINT {name} Eye centre {fmt((elo + ehi) / 2)}  radius {(ehi.x - elo.x) / 2:.3f}")
    print(f"JOINT {name} left arm: shoulder {fmt(SHOULDER_L)} elbow {fmt(ELBOW_L)} hand {fmt(HAND_L)}")
    print(f"JOINT {name} right arm: shoulder {fmt(SHOULDER_R)} elbow {fmt(ELBOW_R)} fist {fmt(FIST_R)}")
    for k in (0, 1):
        up, low = by.get(f"AccentLeg{k}Upper"), by.get(f"AccentLeg{k}Lower")
        if up is None:
            continue
        lv, uv = game_verts(low), game_verts(up)
        knee, foot = extreme(lv, V((0, 0, 1))), extreme(lv, V((0, 0, -1)))
        centre = sum(uv, V((0, 0, 0))) / len(uv)
        hip = extreme(uv, (centre - knee).normalized())
        (llo, lhi), (ulo, uhi) = bounds([low]), bounds([up])
        bend = V(((llo.x + lhi.x - ulo.x - uhi.x) / 4, (llo.y + lhi.y - ulo.y - uhi.y) / 4, 0))
        print(f"JOINT {name} leg{k}: hip {fmt(hip)} knee {fmt(knee)} foot {fmt(foot)}  thigh {(hip - knee).length:.3f} "
              f"shin {(knee - foot).length:.3f}  bend hint (x, y) {fmt(bend.normalized())} ({bend.length * 100:.1f} cm; -y = forward)")
    wheel = by.get("AccentWheel0")
    if wheel is not None:
        wlo, whi = bounds([wheel])
        print(f"JOINT {name} wheel centre {fmt((wlo + whi) / 2)} radius {(whi.z - wlo.z) / 2:.3f} width {whi.x - wlo.x:.3f} bottom {wlo.z:.4f}")
    tris = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs}
    print(f"MODEL {name}: {sum(tris.values())} tris  " + "  ".join(f"{k} {v}" for k, v in sorted(tris.items())))


def build(name, hand_hammer=True):
    look_name, lower = MODELS[name]
    look = LOOKS[look_name]
    s.clear_scene()
    P = upper(look)
    if not hand_hammer:
        P.pop("AccentHammerHand")
    if lower == "wheel":
        look.unicycle(P)
    objs = [s.part(role, bms, sharp_angle=SHARP) for role, bms in P.items()]
    if lower == "heels":
        objs += look.leg(1) + look.leg(-1)
    for o in objs:
        o.data.name = o.name
    meshfix.fix_objects(objs, floor=False, name=name, pinned=lambda n: n.startswith(MOVING))
    report(name, objs)
    return objs


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    assets = os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models")
    root = argv[0] if argv and not argv[0].startswith("--") else assets
    only = argv[argv.index("--only") + 1].split(",") if "--only" in argv else list(HEELS_MODELS if "--heels" in argv else GAME_MODELS)
    for name in only:
        if name not in MODELS:
            sys.exit(f"nurse.py: no model {name!r}; there are {', '.join(MODELS)}")
        if MODELS[name][1] == "heels" and os.path.normcase(os.path.abspath(root)) == os.path.normcase(os.path.abspath(assets)):
            sys.exit(f"nurse.py: {name} is a heels prototype — the game uses the wheel versions; give a scratch <models_root>")
    for name in only:
        objs = build(name, hand_hammer="--no-hand-hammer" not in argv)
        s.export_fbx(os.path.join(root, "Robots", name + ".fbx"), objs)
    print("NURSE DONE")


if __name__ == "__main__":
    main()
