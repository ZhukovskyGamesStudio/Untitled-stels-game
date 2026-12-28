"""The banshee: a woman's figure of street-pole hardware — a cluster of loudspeaker horns for a head, a black skirt of oilcloth and tarpaulin
down to the floor, arms of telescopic aerials. Front is -y, its left +x, metres; z = 0 is the hem's lowest point (the game lifts the model).

Blind: she hears, so her one lamp (Eye) is yellow. She floats on the big speaker that looks down under the skirt.
What the game moves (Scripts/Core/Enemies/BansheeWail.cs; its limits are those `check` tries, change them together): Head about NECK, and on it
Horn0..Horn7, each about HORN_AT[k], Horn8 from its cable's end HANG and the cables of her Hair about HAIR; the arms about SHOULDER, ELBOW, WRIST and
the fingers about KNUCKLE along ACROSS (index 0 her left, 1 her right); the skirt's four lengths Skirt* each about its own HINGE at the waist —
they meet in the hollows of the folds (PANELS), one tucked under the next. Body is what is left."""
import math
import random
from math import cos, pi, radians, sin

import bmesh
import numpy as np
from mathutils import Matrix as M, Vector as V, noise as N

from guards import kit
from guards.kit import AX, AY, MT, at, bind, bolts, box, flat, frm, group, lathe, mat, nd, pipe, principled, spline, surf, wire
from nurses.stuff import bar, bump, enamel, plate, prof, to
from spiders.spider import power, skin
from workers.truck import _round, loop, thin

NAME, SIZE = "Banshee", 1.0
HEAD = V((0, -.052, 1.750))                     # the middle of the horns' cluster: bowed forward of the mast
WAIST = V((0, .010, 1.150))
NECK = V((0, .012, 1.500))                      # she bows her head here
HAIR = HEAD + V((.02, .070, -.030))
UPPER, LOWER = .405, .375


def way(az, el):
    """A direction: az from the front to her left, el up, degrees."""
    a, e = radians(az), radians(el)
    return V((sin(a) * cos(e), -cos(a) * cos(e), sin(e)))


# (each horn: where it faces, its turn about itself, how far its mount is from HEAD, its mouth's radius, its length, its metal)
HORNS = (((0, -33), 90, .093, .115, .178, "hammer"),            # the open mouth
         ((30, 10), 20, .092, .101, .160, "hammer"),            # and the two that look at you
         ((-29, 13), -35, .092, .093, .172, "hammer2"),
         ((82, -13), 70, .098, .099, .190, "hammer2"),
         ((-84, -6), 100, .098, .105, .196, "hammer"),
         ((14, 66), 0, .098, .103, .176, "hammer"),
         ((136, 24), 30, .094, .097, .172, "hammer"),
         ((-131, 27), -20, .094, .090, .176, "burnt"),
         ((20, -78), 40, 0, .074, .134, "hammer2"))             # torn off its bracket, hanging by its cable
HORN_WAY = [way(*h[0]) for h in HORNS]
HORN_AT = [HEAD + d * h[2] for h, d in zip(HORNS, HORN_WAY)]
HORN_AT[8] = V((.082, -.190, 1.466))
HANG = V((.062, -.098, 1.628))                  # where its cable comes out

SHOULDER = [V((s * .176, .008, 1.392)) for s in (1, -1)]
ELBOW = [p + V(d).normalized() * UPPER for p, d in zip(SHOULDER, ((.44, .10, -1), (-.40, .16, -1)))]
WRIST = [p + V(d).normalized() * LOWER for p, d in zip(ELBOW, ((.12, -.26, -1), (-.10, -.44, -1)))]
AIM = [((WRIST[i] - ELBOW[i]).normalized() * .75 + V((0, -.10, -.55))).normalized() for i in (0, 1)]
PALM = [frm(WRIST[i], WRIST[i] + AIM[i], f) for i, f in enumerate(((-1, -1.6, 0), (1, -.75, 0)))]
ACROSS = [X.to_3x3() @ V((1, 0, 0)) for X in PALM]                  # the fingers close about it
KNUCKLE = [X @ V((0, -.001, .070)) for X in PALM]
FOLDS = 13
# (the skirt's lengths: from which hollow of the folds to which — a fold's back is a whole number, 0 behind her, 6.5 before her)
PANELS = {"SkirtRight": (1.5, 4.5), "SkirtFront": (4.5, 7.5), "SkirtLeft": (7.5, 10.5), "SkirtBack": (10.5, 14.5)}
R = random.Random(23)
STILL, SKULL = to("Body", "body"), to("Head", "head")


# --------------------------------------------------------------------------- materials

def hammered(m):
    """The dimples of hammer enamel under the material's own unevenness."""
    t = m.node_tree
    cells, dip = nd(t, "TexVoronoi", feature="SMOOTH_F1"), nd(t, "Bump")
    cells.inputs["Scale"].default_value = 210
    t.links.new(nd(t, "TexCoord").outputs["Object"], cells.inputs[0])
    dip.inputs["Strength"].default_value, dip.inputs["Distance"].default_value = .22, .0012
    t.links.new(cells.outputs[0], dip.inputs["Height"])
    own = principled(m).inputs["Normal"].links[0].from_node
    t.links.new(dip.outputs[0], own.inputs["Normal"])


def materials():
    kit.materials()
    MT["porcelain"] = enamel("porcelain", (.56, .55, .50), chips=.665, scale=2.2, dirt=1.1, rough=.13, seed=3)
    MT["shade"] = enamel("shade", (.030, .036, .034), chips=.615, scale=1.5, dirt=1.0, rough=.26, seed=6)
    own = dict(
        hammer=dict(base=(.200, .205, .204), rough=.38, metal=.60, under=(.50, .495, .48), edge=1.0, dirt=1.6, second=(.098, .094, .086), cover=.455, scale=1.5, rust=.22, bump=.30),
        burnt=dict(base=(.120, .098, .082), rough=.60, metal=.55, under=(.36, .34, .31), edge=.8, dirt=1.2, second=(.175, .165, .152), cover=.43, rust=.75, bump=.45),
        iron=dict(base=(.050, .049, .049), rough=.50, metal=.6, under=(.32, .31, .29), edge=1.0, dirt=1.3, second=(.056, .042, .033), cover=.45, rust=.55, bump=.5),
        chrome=dict(base=(.255, .250, .240), rough=.33, metal=.95, under=(.13, .10, .08), edge=.6, dirt=1.6, second=(.105, .092, .078), cover=.45, scale=1.6, rust=.50, bump=.2),
        claw=dict(base=(.205, .200, .192), rough=.36, metal=.92, under=(.50, .49, .47), edge=1.0, dirt=1.7, second=(.075, .060, .048), cover=.46, scale=2.2, rust=.45, bump=.4),
        brass=dict(base=(.30, .185, .072), rough=.40, metal=.9, under=(.52, .38, .19), edge=.8, dirt=1.2, rust=.06),
        copper=dict(base=(.34, .135, .060), rough=.42, metal=.9, under=(.5, .25, .13), edge=.5, dirt=1.1),
        oilcloth=dict(base=(.0125, .0125, .0140), rough=.36, under=(.075, .070, .062), bare=0, edge=.55, dirt=.55, second=(.023, .022, .021), cover=.45, bump=.22),
        tarp=dict(base=(.034, .033, .029), rough=.90, under=(.085, .078, .062), bare=0, edge=.6, dirt=1.0, second=(.052, .045, .034), cover=.46, bump=.6, weave=True),
        patch=dict(base=(.070, .062, .044), rough=.92, under=(.11, .10, .08), bare=0, edge=.5, dirt=1.2, second=(.045, .040, .030), cover=.47, bump=.6, weave=True),
        rope=dict(base=(.215, .150, .080), rough=.95, under=(.28, .21, .13), bare=0, edge=.4, dirt=1.2, second=(.115, .078, .044), cover=.46, scale=2, bump=.7),
        thread=dict(base=(.30, .27, .21), rough=.9, under=(.2, .18, .14), bare=0, edge=.2, dirt=.8, bump=.2),
        cone=dict(base=(.028, .026, .025), rough=.9, under=(.08, .07, .06), bare=0, edge=.4, dirt=1.0, bump=.5))
    for name, k in own.items():
        MT[name] = mat(name, **k)
    MT["hammer2"] = enamel("hammer2", (.150, .168, .164), chips=.612, scale=1.5, dirt=1.4, rough=.36, seed=11)
    for name in ("hammer", "hammer2"):
        hammered(MT[name])
    for name in ("oilcloth", "tarp", "patch"):                      # (a fold is shaded by the light, not dyed)
        next(n for n in MT[name].node_tree.nodes if n.type == "AMBIENT_OCCLUSION").inputs["Distance"].default_value = .012
    for name in ("tarp", "patch"):                                  # (a thread is finer than a picture's point: only hinted at)
        weave = next(n for n in MT[name].node_tree.nodes if n.type == "TEX_WAVE")
        weave.inputs["Scale"].default_value, weave.inputs["Distortion"].default_value = 125, .4
        weave.outputs[1].links[0].to_node.inputs[1].default_value = .06
    MT["valve"] = flat("valve", (.10, .105, .10), .07)
    MT["getter"] = flat("getter", (.34, .34, .33), .16, .9)
    lit = flat("lit", (.05, .035, .01), .12)
    b = principled(lit)
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (1, .47, .035, 1), 3.4
    MT["lit"] = lit


# --------------------------------------------------------------------------- shared shapes

def curve(pts, n=80):
    """A smooth line through points, evenly read by a share of the way."""
    P = [V(p) for p in pts]
    k = len(P) - 1
    C = [spline(P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, k)], j / n) for i in range(k) for j in range(n)] + [P[-1]]
    far = np.concatenate([[0], np.cumsum([(b - a).length for a, b in zip(C, C[1:])])])
    return lambda t: V([np.interp(t * far[-1], far, [c[i] for c in C]) for i in range(3)])


def sweep(pts, rows, m, side, grid=(6, 9), wide=1.0, n=2.0, seg=16, long=70):
    """A forged bar along a curve that lies in the plane square to `side`; its radius read from rows of (share, radius); wide: how much
    wider it is along `side`; n: 2 round, more — squarer."""
    c = curve(pts)
    line = [c(k / 100) for k in range(101)]

    def f(u, v):
        k = v * 100
        i = min(99, int(k))
        z = (line[min(100, i + 1)] - line[max(0, i - 1)]).normalized().lerp((line[min(100, i + 2)] - line[i]).normalized(), k - i).normalized()
        x = (side - z * side.dot(z)).normalized()
        r, = prof(rows, v)
        a, b = power(2 * pi * u, n)
        return line[i].lerp(line[i + 1], k - i) + x * a * r * wide + z.cross(x) * b * r
    skin(f, seg, long, m, grid, 0, .003, None, .0001)
    return c


def closed(part):
    """Joins the two ends of a sheet that goes once round: without it they leave a crease."""
    bm = bmesh.new()
    bm.from_mesh(part.hi.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0004)
    many = {e for e in bm.edges if len(e.link_faces) > 2}
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if sum(e in many for e in f.edges) > 1], context="FACES")      # (the walls between the two ends)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(part.hi.data)
    bm.free()
    part.hi.data.set_sharp_from_angle(angle=radians(32))


def insulator(X, k=1.0, m="porcelain"):
    """A line insulator, .047 high: two petticoats and a groove for the wire."""
    lathe([(r * k, z * k) for r, z in ((0, 0), (.0165, 0), (.0190, .004), (.0325, .0065), (.0350, .0105), (.0335, .0140), (.0225, .0190), (.0205, .0235), (.0270, .0265),
                                       (.0285, .0305), (.0265, .0345), (.0180, .0385), (.0150, .0430), (.0140, .0470), (0, .0470))], m, X, 36, lo=9)


def stitches(line, m="thread", r=.0010, dash=.008, gap=.006, lean=0.0):
    """Thread along a line of points: a dash over, a gap under."""
    far = [0.0]
    for a, b in zip(line, line[1:]):
        far.append(far[-1] + (b - a).length)
    get = lambda s: V([np.interp(s, far, [p[i] for p in line]) for i in range(3)])
    out, s = [], .003
    while s + dash < far[-1]:
        k = dash * R.uniform(.8, 1.2)
        a, b = get(s), get(s + k)
        q = V((0, 0, lean * R.uniform(.7, 1.3)))
        out.append([a - q, (a + b) / 2, b + q])
        s += k + gap
    if out:
        wire(out, m, r, 2, lo=False)


# --------------------------------------------------------------------------- the horns

def bell(k, R0, L):
    """The outline of a bell from its throat to the rolled rim: (radius, height), and its radius at a height."""
    t0, n = .062, 26
    rows = []
    for i in range(n + 1):
        t = i / n
        rows.append((.0225 + (R0 - .0225) * (.30 * t + .70 * t ** 2.7), t0 + (L - t0) * t))
    rim = [(R0 + .0035, L + .0005), (R0 + .0058, L - .0022), (R0 + .0056, L - .0060), (R0 + .0026, L - .0078)]
    return rows + rim, lambda z: float(np.interp(z, [q[1] for q in rows], [q[0] for q in rows]))


# (each horn's dents: where round it, how far out (0 throat, 1 rim), how deep, how wide)
DENTS = {0: ((2.4, .92, .007, .65), (5.1, .60, .005, .30)), 1: ((-.7, .90, .008, .55), (2.0, .75, .006, .30)), 2: ((1.2, .95, .007, .70), (4.0, .7, .006, .25)), 3: ((3.6, .85, .010, .55),),
         4: ((.4, .95, .008, .60), (3.9, .7, .007, .30)), 5: ((-1.2, .95, .009, .60),), 6: ((1.9, .9, .008, .6), (5.0, .65, .006, .25)), 7: ((4.4, .92, .013, .50), (1.0, .8, .009, .35)), 8: ((.9, .9, .009, .6),)}


def horn(k):
    (_, roll, _, R0, L, m), p, d = HORNS[k], HORN_AT[k], HORN_WAY[k]
    bind(to(f"Horn{k}", f"horn{k}"))
    X = frm(p, p + d, (0, 0, 1) if abs(d.z) < .9 else (0, -1, 0)) @ M.Rotation(radians(roll), 4, "Z")
    rows, wall = bell(k, R0, L)
    last = len(rows) - 1

    def f(u, v):
        q = _round(rows, u, v)
        t = min(1, v * last / 26)
        a = 2 * pi * u
        for a0, t0, deep, w in DENTS[k]:
            e = (a - a0 + pi) % (2 * pi) - pi
            h = deep * bump(e, w) * bump(t - t0, .30)
            q = V((q.x * (1 - h / R0 * 1.6), q.y * (1 - h / R0 * 1.6), q.z - h * .35))
        return q + V((0, 0, .0022 * t * sin(2 * a + k)))
    grid = (24, [0, 9 / last, 16 / last, 22 / last, 26 / last, 28 / last, 1])
    if k in (3, 7):                                                 # a bite out of its rim
        a0, deep = (.62, .034) if k == 3 else (.18, .026)
        g = lambda u, v: (1 - v) + abs(u - a0) * 2.6 - deep * 5.0 * (1 + .35 * N.noise(V((u * 60, k, 0)))) if abs(u - a0) < .12 else 1.0
        plate(f, 120, 60, .0020, m, X, g=g, dn=.0005, bevel=.0005, tris=380, back=.8, reach=.005)
    else:
        thin(f, 96, last, .0020, m, X, grid=grid, dn=.0005, bevel=.0005)
    closed(kit.PARTS[-1])
    # the reflex cone inside, on three struts
    z = L - .052
    lathe([(0, .058), (.0125, .058), (.0170, .075), (.0265, z - .012), (.0285, z), (.0270, z + .010), (.0215, z + .021), (.0140, z + .027), (.0125, z + .031), (0, z + .031)], m, X, 40, lo=11)
    lathe([(0, z + .031), (.0062, z + .031), (.0062, z + .037), (.0030, z + .039), (0, z + .039)], "steel", X, 6)
    for i in range(3):
        w = wall(z - .004)
        bar((w - .024, .0032, .013), m, X @ M.Rotation(2 * pi * i / 3 + .4, 4, "Z") @ at((w + .024) / 2, 0, z - .006))
    # the driver behind: a ribbed cast pot, its flange with screws, a cap
    pot = [(0, .002), (.022, .002), (.028, .005), (.031, .010)]
    for i in range(5):
        pot += [(.0335, .0120 + .0068 * i), (.0335, .0150 + .0068 * i), (.0295, .0165 + .0068 * i), (.0295, .0180 + .0068 * i)]
    lathe(pot + [(.0350, .0470), (.0350, .0535), (.0270, .0560), (.0245, .0600), (.0245, .0680), (0, .0680)], "iron" if k in (1, 6) else m, X, 44, bevel=.0008, lo=11)
    bolts([(V((.0305 * cos(a), .0305 * sin(a), .0545)), M()) for a in [2 * pi * i / 6 for i in range(6)]], "rusty", X, .0032, .003)
    # its terminal box, a gland, and the cable that goes in among the others
    T = X @ at(0, .036, .030)
    box((.026, .016, .030), "iron", T, .002)
    bolts([(V((x, .0085, z_)), M.Rotation(-pi / 2, 4, "X")) for x, z_ in ((-.009, .011), (.009, -.011))], "steel", T, .0024, .002)
    lathe([(0, 0), (.0062, 0), (.0062, .006), (.0045, .009), (0, .009)], "steel", T @ at(0, .002, -.014) @ M.Rotation(pi, 4, "X"), 6)
    if k == 8:
        hung(X, T)
        return
    inner = X.inverted() @ (HEAD + V((.02 * sin(k * 2.1), .035, .02 * cos(k * 1.7))))
    wire([[T @ V((0, .002, -.018)), T @ V((0, .006, -.034)), X @ (V((0, .030, -.024)).lerp(inner, .35)), X @ inner]], ("cable", "cableg", "cable", "hose")[k % 4], .0036)
    # the U-shaped bracket it swings in
    U = [(-.0375, .078), (-.0385, .030), (-.0375, .004), (-.0310, -.0035), (0, -.0045), (.0310, -.0035), (.0375, .004), (.0385, .030), (.0375, .078)]
    c = curve([V((x, 0, z_)) for x, z_ in U], 12)
    thin(lambda u, v: c(u) + V((0, (.5 - v) * .017 * (1 - .4 * abs(2 * u - 1) ** 8), 0)), 60, 2, .0030, "iron", X, grid=(14, 1), bevel=.0008)
    for s in (-1, 1):
        Y = X @ at(s * .0385, 0, .068) @ (AX if s > 0 else M.Rotation(-pi / 2, 4, "Y"))
        pipe(X @ V((s * .020, 0, .068)), X @ V((s * .038, 0, .068)), .0042, "steel", 10, lo=False)
        lathe([(0, 0), (.0080, 0), (.0080, .0045), (0, .0045)], "rusty", Y, 6)
    if k in (1, 4):                                                 # a wire twisted round the bracket by somebody
        kit.coil(X @ at(.0385, 0, 0), .0095, .018, .042, 5, .0036, "copper")


def hung(X, T):
    """The torn one: the cable it hangs by, knotted under its pot, and what is left of the bracket."""
    up = [V((0, 0, .004)), V((.003, .004, -.020)), V((-.002, .010, -.048))]
    top = [HORN_AT[8] + V((-.002, .034, .078)), HANG, V((.040, -.060, 1.690))]
    wire([[X @ p for p in up] + top], "cable", .0046)
    loop([X @ V((.0085 * cos(a), .0085 * sin(a) + .003, -.012 + .004 * sin(2 * a))) for a in [2 * pi * i / 14 for i in range(14)]], "cable", .0042)
    wire([[T @ V((0, .002, -.018)), T @ V((.002, .004, -.036)), X @ V((.004, .014, -.040)), X @ V((0, .010, -.050))]], "cable", .0036)
    s = [(.0375, .078), (.0385, .030), (.0400, .006), (.0520, -.010), (.0600, -.030)]
    c = curve([V((x, 0, z)) for x, z in s], 12)
    thin(lambda u, v: c(u) + V((0, (.5 - v) * .017 * (1 - .55 * u ** 6), 0)), 40, 2, .0030, "rusty", X, grid=(8, 1), bevel=.0008)
    lathe([(0, 0), (.0080, 0), (.0080, .0045), (0, .0045)], "rusty", X @ at(.0385, 0, .068) @ AX, 6)
    pipe(X @ V((.020, 0, .068)), X @ V((.038, 0, .068)), .0042, "steel", 10, lo=False)


def head():
    """What the horns are bolted to: a cast pole clamp, a stub to each, their wires in a nest."""
    bind(SKULL, texel=.8)
    lathe([(0, -.075), (.024, -.075), (.030, -.066), (.030, -.040), (.042, -.034), (.042, .030), (.034, .040), (.026, .062), (0, .066)], "iron", M.Translation(HEAD), 32, lo=12)
    for k in range(8):
        d, p = HORN_WAY[k], HORN_AT[k]
        pipe(HEAD + d * .030, p - d * .004, .0100, "rusty" if k % 3 == 0 else "iron", 14)
        lathe([(0, -.0165), (.0135, -.0165), (.0135, -.0075), (0, -.0075)], "steel", frm(p, p + d, (0, 0, 1) if abs(d.z) < .9 else (0, -1, 0)), 6)
    # the empty bracket's place, low on her left: a stub, bent, a bolt without its nut
    e = HEAD + way(46, -58) * .034
    wire([[e, e + way(46, -58) * .050, e + way(60, -66) * .085 + V((.010, 0, 0))]], "rusty", .0085)
    # the nest behind: wires and twigs wound to a bowl between the two back horns
    c = HEAD + V((.004, .128, .050))
    Y = M.Translation(c) @ M.Rotation(radians(-24), 4, "X")

    def nest(u, v):
        a, b = 2 * pi * u, 2 * pi * v
        q = .017 + .004 * N.noise(V((cos(a) * 3, sin(a) * 3, v * 5)))
        return Y @ V(((.052 + q * cos(b)) * cos(a), (.052 + q * cos(b)) * sin(a), .8 * q * sin(b)))
    skin(nest, 40, 14, "cone", (12, 5), .002, .006)
    lathe([(0, -.012), (.050, -.010), (.050, -.006), (0, -.007)], "cone", Y, 20, lo=10)
    rounds = []
    for i in range(46):
        a0, q, tilt, h = R.uniform(0, 6.3), R.uniform(.040, .070), R.uniform(-.25, .25), R.uniform(-.010, .013)
        rounds.append([Y @ V(((q + R.uniform(-.007, .007)) * cos(a0 + t), (q + R.uniform(-.007, .007)) * sin(a0 + t), h + tilt * q * sin(t + a0) + R.uniform(-.004, .004))) for t in np.linspace(0, R.uniform(2.2, 5.5), 9)])
    for i, (m, r) in enumerate((("cable", .0024), ("copper", .0014), ("hose", .0022), ("wood", .0024), ("cableg", .0016), ("steel", .0012))):
        wire(rounds[i::6], m, r, 3, lo=i in (0, 3), tol=.008)
    out = []
    for i in range(9):                                              # ends that stick out of it
        a = R.uniform(-.6, 3.7)
        q = V((cos(a), sin(a), R.uniform(-.1, .5)))
        out.append([Y @ (q * .050), Y @ (q * .085 + V((0, 0, R.uniform(-.01, .02)))), Y @ (q * R.uniform(.10, .135) + V((R.uniform(-.02, .02), 0, R.uniform(-.03, .03))))])
    wire(out[::2], "cable", .0023)
    wire(out[1::2], "wood", .0023)
    # wires slung from horn to horn
    for i, (a, b) in enumerate(((0, 3), (1, 5), (2, 4), (2, 5), (3, 6), (0, 4), (7, 5))):
        p, q = (HORN_AT[k] + HORN_WAY[k] * .040 for k in (a, b))
        mid = (p + q) / 2
        mid = HEAD + (mid - HEAD).normalized() * ((mid - HEAD).length + .030) + V((0, 0, -.012))
        wire([[HEAD.lerp(p, .8), p.lerp(mid, .5) + V((0, 0, .008)), mid, q.lerp(mid, .5), HEAD.lerp(q, .8)]], ("cable", "cableg", "hose")[i % 3], .0032)
    # her lamp: a signal lamp in its wire cage, over the two that look
    d = way(-1, 34)
    X = frm(HEAD + d * .165, HEAD + d * .30, (0, 0, 1)) @ M.Scale(1.4, 4)
    wire([[HEAD + d * .030, HEAD + d * .100 + V((.006, 0, .004)), X @ V((0, 0, .004))]], "iron", .0060)
    lathe([(0, 0), (.0110, 0), (.0150, .006), (.0150, .024), (.0185, .026), (.0185, .034), (.0150, .036), (0, .036)], "iron", X, 32, lo=12)
    for i in range(3):
        a = 2 * pi * i / 6 + .3
        e = V((cos(a), sin(a), 0))
        wire([[X @ (e * .0170 + V((0, 0, .032))), X @ (e * .0185 + V((0, 0, .052))), X @ (e * .012 + V((0, 0, .066))), X @ V((0, 0, .069)), X @ (e * -.012 + V((0, 0, .066))),
               X @ (e * -.0185 + V((0, 0, .052))), X @ (e * -.0170 + V((0, 0, .032)))]], "steel", .0022)
    bind(to("Eye", "eye"))
    lathe([(0, .034), (.0135, .034), (.0140, .040), (.0140, .049), (.0110, .057), (.0060, .0615), (0, .0630)], "lit", X, 28, lo=14)


# --------------------------------------------------------------------------- the body

SPINE = curve([(0, .062, 1.120), (0, .066, 1.200), (0, .064, 1.300), (0, .048, 1.400), (0, .020, 1.480), (0, -.018, 1.570), (0, -.046, 1.660)])
# (the ribcage: height, half width, half depth, where its middle is)
CHEST = ((1.120, .088, .078, 0, .004), (1.165, .089, .078, 0, .002), (1.215, .097, .083, 0, -.002), (1.290, .117, .095, 0, -.008), (1.345, .126, .100, 0, -.010), (1.395, .118, .084, 0, -.002),
         (1.430, .096, .062, 0, .004))


def chest(a, z, off=0.0):
    """A point of the ribcage's skin: a in degrees from the front to her left."""
    w, d, cx, cy = prof(CHEST, z)
    s, c = power(radians(a), 2.25)[::-1]
    return V((cx + (w + off) * s, cy - (d + off) * c, z))


def body():
    bind(STILL, texel=.8)
    # the spine: line insulators threaded on the mast, a clamp under each
    low, line = STILL, [SPINE(k / 40) for k in range(41)]
    wire([[p for p in line if p.z < NECK.z + .012][::3]], "iron", .0100)
    bind(SKULL, texel=.8)
    wire([[p for p in line if p.z > NECK.z - .012][::3] + [line[-1]]], "iron", .0100)
    for k in range(11):
        p, q = SPINE(.02 + .083 * k), SPINE(.02 + .083 * (k + 1))
        bind(SKULL if p.z > NECK.z - .010 else low, texel=.8)
        insulator(frm(p, q), (.86, .86, .84, .84, .86, .86, .90, 1.0, 1.0, .98, .94)[k] * min(1.0, (q - p).length / .046))
    bind(STILL, texel=.8)
    # ribs: hoops of flat strip, sagging to the front, each clamped to the spine
    for k, z in enumerate((1.205, 1.250, 1.297, 1.342, 1.384)):
        gap = 24 if k == 3 else 0                                   # (one is broken at her right)

        def rib(u, v):
            a = -180 + 360 * u
            if gap:
                a = -62 + (360 - gap) * u
            zz = z - .016 * cos(radians(a)) + (.5 - v) * -.0125
            return chest(a, zz, -.0075) + V((0, 0, .010 * bump((1 - u), .05) if gap else 0))
        thin(rib, 72, 2, .0028, "rusty" if k in (1, 3) else "iron", grid=(18, 1), bevel=.0006)
        b = chest(180, z + .016, -.010)
        box((.030, .012, .017), "steel", M.Translation(b), .002)
        bolts([(b + V((s * .010, .007, 0)), M.Rotation(-pi / 2, 4, "X")) for s in (-1, 1)], "rusty", None, .0036, .004)
    amplifier()
    # the shoulders: a street lamp's tin shade hammered to an oval, over a pole's cross-arm
    rows = [(.026, 1.4900), (.030, 1.4820), (.044, 1.4730), (.068, 1.4640), (.098, 1.4520), (.128, 1.4360), (.150, 1.4190), (.162, 1.4050), (.1655, 1.3990), (.1640, 1.3950)]

    def shade(u, v):
        p = _round(rows, -u, v)
        t = min(1, math.hypot(p.x, p.y) / .165)
        k = 1 - .36 * t
        return V((p.x, .012 + p.y * k, p.z - .010 * t * abs(p.y / .165) - .010 * bump((p - V((-.10, -.05, 1.45))).length, .035) + .003 * sin(3 * 2 * pi * u) * t ** 3))
    thin(shade, 120, 45, .0020, "shade", grid=(28, [0, .15, .35, .55, .75, .90, 1]), dn=.0006)
    closed(kit.PARTS[-1])
    lathe([(0, 1.484), (.027, 1.484), (.031, 1.488), (.031, 1.500), (.024, 1.505), (0, 1.505)], "rusty", at(0, .010, 0), 28)
    bolts([(shade((k + .5) / 6, .30) + V((0, 0, .001)), M()) for k in range(6)], "rusty", None, .0050, .005)
    for s, w in ((1, 0), (-1, pi)):
        box((.300, .005, .030), "iron", at(0, .012 + s * .016, 1.385), .001) if s > 0 else box((.300, .034, .005), "rusty", at(0, .012, 1.401), .001)
    for i, p in enumerate(SHOULDER):                                # the ends of the cross-arm take the arms
        s = 1 if i == 0 else -1
        for y in (-.0185, .0185):
            box((.052, .0050, .034), "iron", M.Translation(p + V((-s * .014, y, .001))), .0016)
        lathe([(0, -.026), (.0068, -.026), (.0068, .026), (0, .026)], "steel", M.Translation(p) @ AY, 6)
        lathe([(0, -.029), (.0125, -.029), (.0125, -.0215), (0, -.0215)], "rusty", M.Translation(p) @ AY, 6)
    bodice()
    hair()
    # the waist's ring
    bind(STILL, texel=.5)
    loop([chest(5 * k, 1.150, .004) for k in range(72)], "iron", .0052)
    # under the skirt: the mast, and the big speaker she floats on
    pipe((0, .040, 1.135), (0, .030, .390), .0130, "iron", 18)
    wire([[V((.014, .040, 1.12)), V((.028, .030, .90)), V((.012, .040, .66)), V((.030, .050, .43))]], "cable", .0045)
    S = at(-.005, .030, .100) @ M.Diagonal((.70, .70, .70, 1))
    lathe([(0, .425), (.040, .425), (.046, .415), (.046, .372), (.052, .366), (.062, .366), (.128, .315), (.146, .311), (.146, .303), (0, .303)], "frame", S, 48, lo=14)
    thin(lambda u, v: _round([(.030, .362), (.070, .345), (.112, .314), (.120, .3015), (.128, .2985), (.136, .3015), (.140, .3020)], u, v), 72, 24, .0015, "cone", S, grid=(14, 3))
    lathe([(0, .335), (.034, .345), (.036, .352), (0, .356)], "hammer2", S, 28, lo=12)
    bolts([(V((.1425 * cos(a), .1425 * sin(a), .301)), M()) for a in [2 * pi * i / 8 for i in range(8)]], "rusty", S, .0050, .005)


def amplifier():
    """What roars in her chest: a valve amplifier off its chassis."""
    box((.118, .088, .010), "sheet", at(.004, -.022, 1.192), .002)
    box((.050, .042, .046), "rusty", at(-.034, -.028, 1.222), .002)          # the transformer: its iron, its coil
    for k in range(6):
        box((.0506, .0012, .0466), "tar", at(-.034, -.045 + .0068 * k, 1.222), .0003, lo=False)
    lathe([(0, -.030), (.0170, -.030), (.0190, -.026), (.0190, .026), (.0170, .030), (0, .030)], "paper", at(-.034, -.028, 1.222) @ AY @ M.Diagonal((.9, 1, 1, 1)), 24)
    for k, (x, y, h, r) in enumerate(((.036, -.056, .078, .0150), (.052, -.018, .070, .0140), (.014, -.066, .060, .0110))):
        Y = at(x, y, 1.197)
        lathe([(0, 0), (r + .001, 0), (r + .001, .014), (r - .002, .017), (0, .017)], "iron", Y, 24)
        lathe([(0, .016), (r - .002, .016), (r, .024), (r, h - .016), (r * .72, h - .006), (r * .25, h), (0, h + .002)], "valve" if k != 1 else "getter", Y, 28)
        lathe([(0, h - .012), (r * .86, h - .014), (r * .74, h - .0052), (r * .26, h + .0008), (0, h + .0028)], "getter", Y, 24, lo=False)
    for k, (x, y) in enumerate(((-.002, .008), (.024, .012), (-.040, .012))):
        lathe([(0, 0), (.0085, 0), (.0085, .034), (.0060, .037), (0, .037)], ("steel", "cableb", "brass")[k], at(x, y, 1.197), 20)
    for a, b in (((-.034, -.046, 1.246), (.010, .040, 1.330)), ((.030, -.010, 1.200), (-.008, .040, 1.360)), ((.050, -.018, 1.265), (.010, .030, 1.390))):
        a, b = V(a), V(b)
        wire([[a, a + V((0, -.012, .030)), a.lerp(b, .6) + V((.016, -.014, 0)), b, b + V((0, 0, .040))]], "cable", .0034)


OPEN = 128                                      # the bodice is open behind from this angle on, laced across


def bodice():
    """Oilcloth drawn over the ribs and laced behind; torn on her left, so that the ribs and the valves show."""
    bind(STILL)
    top = lambda a: 1.408 - .030 * bump(a + 95, 26) - .012 * bump(a - 20, 30)

    def f(u, v):
        a = -OPEN + 2 * OPEN * u
        z = 1.128 + (top(a) - 1.128) * v
        pull = 1 - .75 * bump(z - 1.300, .085)                      # (smooth over the breast, gathered at the waist)
        o = .0045 + pull * (.0020 * cos(radians(a) * 11 + 1.2 * sin(z * 30)) + .0012 * cos(radians(a) * 23 + 1))
        o += .0016 * sin(z * 95 + 3 * sin(radians(a) * 2)) * bump(a - 60, 30) + .0022 * (bump(a - 37, 1.4) + bump(a + 37, 1.4))
        return chest(a, z, o)

    def g(u, v):
        a, z = -OPEN + 2 * OPEN * u, 1.128 + 1.0 * (1.40 - 1.128) * v
        n = N.noise(V((a * .055, z * 26, 3))) * .30 + N.noise(V((a * .16, z * 70, 8))) * .14
        hole = math.hypot((a - 64 - (z - 1.29) * 170) / 25, (z - 1.287) / .058) - 1 + n
        slit = math.hypot((a + 30 - (z - 1.24) * 260) / 5.5, (z - 1.245) / .030) - 1 + n
        ragged = (1 - v) * 9 + .35 * N.noise(V((a * .10, 1, 1))) - .10 if a < -40 else 1.0
        return min(hole, slit, ragged)
    plate(f, 200, 70, .0022, "oilcloth", g=g, dn=.0009, bevel=.0006, tris=780, back=.5)
    for a in (-37, 37):                                             # its two seams
        for d in (-2.6, 2.6):
            z1 = 1.385
            stitches([f((a + d + OPEN) / (2 * OPEN), v) + V((sin(radians(a)), -cos(radians(a)), 0)) * .0012 for v in np.linspace(.06, .92, 30)])
    # the tear somebody began to sew up and gave up
    P = [chest(a, z, .0065) for a, z in ((-36, 1.216), (-31, 1.236), (-26, 1.258), (-21, 1.280))]
    for p, q in zip(P, P[1:]):
        for t in (.2, .7):
            c = p.lerp(q, t)
            wire([[c + V((-.012, .002, .004)), c + V((0, -.002, 0)), c + V((.012, -.001, -.005))]], "thread", .0015, lo=False)
    # laced behind, over the porcelain
    zs = np.linspace(1.180, 1.375, 7)
    side = [[chest(s * (OPEN - 5), z, .0060) for z in zs] for s in (-1, 1)]
    for row, s in zip(side, (-1, 1)):
        n = V((s * sin(radians(OPEN - 5)), -cos(radians(OPEN - 5)), 0))
        for p in row:
            lathe([(.0028, 0), (.0062, 0), (.0062, .0014), (.0028, .0020)], "brass", frm(p, p + n, (0, 0, 1)), 18, lo=False)
    n = V((0, .008, 0))
    for i in range(6):
        for a, b in ((side[0][i], side[1][i + 1]), (side[1][i], side[0][i + 1])):
            mid = (a + b) / 2
            if i == 3 and a is side[1][i]:                          # (one is broken)
                wire([[a, a + n, a.lerp(mid, .5) + V((0, .012, -.012)), a.lerp(mid, .6) + V((0, .010, -.045))]], "thread", .0024)
                continue
            wire([[a, a + n * .6, V((mid.x, .112, mid.z)), b + n * .6, b]], "thread", .0024)


def hair():
    """The cables of the poles she was taken from, cut and hanging down her back."""
    bind(to("Hair", "hair"), texel=.8)
    for i in range(17):
        s = 1 if i < 10 else -1
        k = i if i < 10 else i - 10
        x = s * (.030 + .0105 * k) + R.uniform(-.006, .006)
        low = R.uniform(.90, 1.12) if i % 4 else R.uniform(1.14, 1.24)
        out = .022 * (k % 3) + R.uniform(0, .010)
        sway = lambda: R.uniform(-.012, .012)
        P = [HEAD + V((x * .5, .040, -.010 + .02 * sin(i))), HEAD + V((x * .9, .105 + out * .6, -.045)), V((x * 1.15, .118 + out, 1.560)), V((x * 1.28 + sway(), .128 + out, 1.440)),
             V((x * 1.25 + sway(), .140 + out, 1.330)), V((x * 1.1 + sway(), .144 + out + R.uniform(0, .01), 1.230)), V((x * 1.05 + sway(), .158 + out, (1.230 + low) / 2)), V((x * 1.1 + sway() * 2, .168 + out + .008, low))]
        if i < 8:                                                   # these are tied together
            q = V((.092 + .011 * (k % 3) + .004 * (k // 3), .158 + .011 * (k // 3), 1.345))
            P[3:6] = [q + V((.35 * (P[3].x - q.x), .35 * (P[3].y - q.y), .075)), q, q + V((.3 * (P[5].x - q.x), .010, -.090))]
        r = (.0038, .0052, .0030, .0044)[i % 4]
        m = ("cable", "cable", "rubber", "cable", "cableg", "cable", "hose")[i % 7]
        wire([P], m, r, tol=.0020)
        kit.PARTS[-1].reach = .0045
        d = (P[-1] - P[-2]).normalized()
        if i % 5 == 1:                                              # its cores bared
            wire([[P[-1] - d * .004, P[-1] + d * .012 + V((q * .003, 0, 0)), P[-1] + d * .026 + V((q * .009, .003 * q, 0))] for q in (-1, 0, 1)], "copper", .0013, lo=False)
        elif i % 5 == 3:                                            # a plug still on it
            lathe([(0, 0), (.0062, 0), (.0085, .010), (.0085, .028), (.0060, .034), (0, .034)], "iron", frm(P[-1] - d * .004, P[-1] + d, (0, -1, 0)), 20)
    # insulating tape round them
    tail = lambda u, v, h=.0012: V(((.108 + (.0215 + h * ((3 * v + u) % 1)) * cos(2 * pi * u)), .169 + (.0195 + h * ((3 * v + u) % 1)) * sin(2 * pi * u), 1.328 + .036 * v + .006 * cos(2 * pi * u)))
    skin(tail, 40, 30, "cableb", (12, 2), .0012, .004, lambda u, v: tail(u, v, 0))


# --------------------------------------------------------------------------- the skirt

FLARE = ((0, .312), (.10, .300), (.30, .264), (.50, .224), (.70, .186), (.85, .158), (.97, .133), (1.06, .113), (1.125, .1005), (1.150, .0985), (1.168, .1015), (1.195, .1130))
_A = np.linspace(0, 2 * pi, 721)
_W = _A + .17 * np.sin(2 * _A + .7) + .07 * np.sin(5 * _A + 2)
_W -= _W[0]


def drape(w, z, off=0.0):
    """The cloth at w (0..1 round her from behind by her left, even from fold to fold) and the height z. Folds run from the waist to the
    hem and do not cross; a layer lies `off` over the other."""
    a = float(np.interp((w % 1) * 2 * pi, _W, _A))
    k = min(1, max(0, (1.150 - z) / 1.150))
    ph = FOLDS * pi * w + .30 * sin(4.2 * z + 2 * pi * w)
    c = math.sqrt(cos(ph) ** 2 * .985 + .015)
    m = c ** .72 * 2 - 1                                            # (broad backs, sharp hollows)
    big = .0042 + .036 * k ** .85 * (.72 + .55 * sin(2 * a + 1.1) * .5 + .35 * sin(3 * a + 4))
    r, = prof(FLARE, z)
    r += big * (m - .25) + .0022 * cos(3 * FOLDS * 2 * pi * w) * math.exp(-7 * k) + .006 * k * sin(9 * z + 5 * a) * c
    r += off + .030 * max(0, 1 - z / .20) ** 2 * N.noise(V((8 * cos(2 * pi * w), 8 * sin(2 * pi * w), 1)))      # (the strips of the hem stand apart)
    return V((r * sin(a) * -1, .008 + .045 * k * k + r * .90 * cos(a), z))


def crest(k, z):
    """The w of the fold k (a whole number: its back, a half more: the hollow after it) at the height z."""
    return k / FOLDS - .30 / (FOLDS * pi) * sin(4.2 * z + 2 * pi * k / FOLDS)


def tatters(w, notches, seed, fray=.022):
    """How high the hem is at w: worn unevenly, frayed, and torn up between the folds, each tear leaning its own way."""
    h = .045 * N.noise(V((w * 9, seed, 0))) + fray * abs(N.noise(V((w * 70, seed, 5)))) + .034 * abs(N.noise(V((w * 27, seed, 2))))
    for w0, wide, high in notches:
        d = (w - w0 + .5) % 1 - .5
        lean = .45 * sin(w0 * 97)
        t = max(0, 1 - abs(d) / (wide * (1 + (lean if d > 0 else -lean))))
        h += high * t ** 1.25 * (1 + .30 * N.noise(V((w * 160, seed, 7))))
    return h


LONG = ((.020, .006, .10), (.052, .010, .24), (.112, .008, .13), (.160, .012, .34), (.215, .006, .10), (.268, .009, .20), (.300, .010, .42), (.362, .007, .15), (.410, .013, .22), (.462, .008, .36), (.520, .007, .12),
        (.560, .011, .25), (.612, .008, .40), (.668, .008, .16), (.706, .011, .30), (.765, .007, .12), (.812, .012, .38), (.868, .008, .18), (.925, .012, .29), (.968, .007, .15))
SHORT = ((.045, .008, .12), (.10, .012, .30), (.175, .009, .16), (.235, .011, .36), (.30, .008, .14), (.365, .013, .26), (.66, .010, .18), (.715, .009, .34), (.79, .012, .22), (.86, .008, .40), (.93, .010, .16))
_LOW = min(tatters(k / 1040, LONG, 3) for k in range(1040))


def hem(w):
    return tatters(w, LONG, 3) - _LOW


def over_hem(w):
    return .330 + .150 * sin(2 * pi * w + .9) + tatters(w, SHORT, 9)


def parted(z):
    """How far from the hollow at 7.5, before her left thigh, each edge of the upper cloth hangs, in folds."""
    return .95 * max(0, (1.13 - z) / .8) ** .8


TUCK = .34                                      # a length goes on so far under the next one, in folds


def length(name, upper):
    """A length of the skirt as f(u, v), and how many folds wide it is."""
    a, b = PANELS[name]
    opens = upper and name in ("SkirtFront", "SkirtLeft")
    end = b if upper and name == "SkirtFront" else b + TUCK

    def f(u, v):
        q = a + (end - a) * u
        low = (over_hem if upper else hem)(q % FOLDS / FOLDS)
        z = low + ((1.192 if upper else 1.186) - low) * v
        off = .0085 if upper else 0
        if q > b:
            off -= .0042 * min(1, (q - b) / .12)
        if opens:
            off += .0045 * bump(u if name == "SkirtLeft" else 1 - u, .02)
            e = parted(z)
            q = q - e * u if name == "SkirtFront" else q + e * max(0, 1 - u * (end - a) / (b - a))
        return drape(crest(q, z), z, off)
    return f, end - a


def out(p, h=.0014):
    return p + V((p.x, p.y - .03, 0)).normalized() * h


def skirt():
    owner = lambda q: next(n for n, (a, b) in PANELS.items() if a <= (q if q > 1.5 else q + FOLDS) < b)
    cloth = lambda q: bind(to(owner(q), owner(q).lower()))
    for name in PANELS:
        for upper in (False, True):
            f, wide = length(name, upper)
            bind(to(name, name.lower()))
            thin(f, round(wide * 26), 120 if not upper else 110, .0025, "oilcloth" if upper else "tarp", dn=.0010, bevel=.0008,
                 grid=(round(wide * 7), [0, .14, .33, .54, .75, .92, 1] if upper else [0, .10, .25, .42, .60, .78, .93, 1]))
    on = lambda q, z, off, h=.0014: out(drape(crest(q, z), z, off), h)
    # seams: the cloths' lengths sewn together, doubled at the edges of the opening
    for name, u in (("SkirtLeft", .030), ("SkirtFront", .962)):
        bind(to(name, name.lower()))
        f, _ = length(name, True)
        stitches([out(f(u, v)) for v in np.linspace(.03, .96, 70)])
    for q, m in ((2.56, "thread"), (2.66, "thread"), (9.42, "thread"), (9.52, "thread"), (12.35, "copper")):
        cloth(q)
        stitches([on(q, z, .0085) for z in np.linspace(over_hem(q / FOLDS) + .015, 1.17, 90)], m, .0009)
    for q in (14.3, 4.2, 6.1, 8.35, 11.2):
        cloth(q)
        stitches([on(q, z, 0) for z in np.linspace(hem(q % FOLDS / FOLDS) + .012, .64, 60)], r=.0009)
    # where the canvas was pieced out with another length, seen in the opening
    for z in (.655, .667):
        for a, b in ((6.1, 7.45), (7.58, 9.0)):
            cloth(a)
            stitches([on(q, z + .006 * sin(1.5 * q), 0) for q in np.linspace(a, b, 40)], r=.0011)
    # long tears closed with big stitches, each along the back of a fold, over the end of a slit
    for k, off, z0, z1, n in ((8, 0, .440, .610, 8), (10, .0085, .740, .960, 11), (3, .0085, .815, .980, 8)):
        cloth(k)
        zs, du = np.linspace(z0, z1, n), .0075
        way_ = lambda a, z, h: out(drape(crest(k, z) + a, z, off), h)
        wire([[way_(.0015 * sin(40 * z), z, .0008) for z in zs]], "tar", .0016, 3, lo=False)
        wire([[way_(a, z + b, h) for a, b, h in ((-du, .004, 0), (-du * .9, .004, .0022), (0, 0, .0030), (du * .9, -.004, .0022), (du, -.004, 0))] for z in zs + .006], "thread", .0014, 2, lo=False)
    # a tent's eyelets: down one edge of the opening, and round the hem where the canvas ended
    f, _ = length("SkirtLeft", True)
    bind(to("SkirtLeft", "skirtleft"))
    for v in np.linspace(.08, .92, 9):
        eyelet(f, .110, v)
    for u in (.07, .125, .19, .245, .32, .372, .435, .52, .565, .645, .74, .775, .845, .885, .965):
        q = u * FOLDS
        cloth(q)
        eyelet(lambda a, v: drape(crest(a * FOLDS, hem(u) + v), hem(u) + v), u, .035 + .02 * (u * 7 % 1))
    # a cord pulled out of all of them but three
    bind(to("SkirtLeft", "skirtleft"))
    P = [f(.110, v) for v in np.linspace(.92, .71, 3)]
    wire([[P[0], out(P[0], .007), out(P[0].lerp(P[1], .5), .012) + V((.012, 0, 0)), out(P[1], .008), P[1]], [P[1], out(P[1], .007), out(P[1].lerp(P[2], .5), .012) + V((-.010, 0, 0)), out(P[2], .008), P[2]],
          [P[2], out(P[2], .008), out(P[2], .016) + V((.004, 0, -.050)), out(f(.110, .60), .012), out(f(.110, .55), .012) + V((.006, 0, 0))]], "rope", .0026)
    # patches, sewn by hand
    for k, off, z0, dw, dz, m, tilt in ((5, .0085, .860, .046, .130, "patch", .012), (2, .0085, .930, .042, .095, "tarp", -.016), (11, .0085, .900, .046, .110, "patch", .010), (7, 0, .470, .042, .100, "patch", .012)):
        cloth(k)

        def g(u, v, h=.0030):
            z = z0 + dz * (v - .5) + tilt * (2 * u - 1)
            return out(drape(crest(k, z) + dw * (u - .5) * (1 + .12 * (v - .5)), z, off), h + .0010 * N.noise(V((u * 5, v * 5, k))))
        thin(g, 26, 30, .0018, m, grid=(6, 3), dn=.0006)
        ring = [(t, .06) for t in np.linspace(.06, .94, 9)] + [(.94, t) for t in np.linspace(.06, .94, 9)] + [(t, .94) for t in np.linspace(.94, .06, 9)] + [(.06, t) for t in np.linspace(.94, .06, 9)]
        stitches([g(a, b, .0042) for a, b in ring], r=.0013, dash=.010, gap=.008, lean=.0035)
    # threads hanging from the torn edge
    P = {n: [] for n in PANELS}
    for k in range(44):
        u = (k * .618) % 1
        p = on(u * FOLDS, hem(u) + .004, 0, 0)
        L = R.uniform(.015, .05)
        if p.z - L > .002:
            P[owner(u * FOLDS)].append([p, p + V((R.uniform(-.006, .006), R.uniform(-.006, .006), -L * .5)), p + V((R.uniform(-.014, .014), R.uniform(-.014, .014), -L))])
    for name, lines in P.items():
        bind(to(name, name.lower()))
        wire(lines, "tarp", .0010, 2, lo=False)
    belt()


def eyelet(f, u, v):
    p = f(u, v)
    n = (f(u + .002, v) - f(u - .002, v)).cross(f(u, v + .01) - f(u, v - .01)).normalized()
    n = n if n.dot(V((p.x, p.y - .03, 0))) > 0 else -n
    X = frm(p, p + n, (0, 0, 1))
    lathe([(.0042, .0004), (.0092, .0004), (.0092, .0018), (.0066, .0030), (.0042, .0022)], "brass", X, 22, lo=False)
    lathe([(0, .0003), (.0044, .0003), (.0044, .0024), (0, .0024)], "tar", X, 14, lo=False)


def rope(pts, r, long, m="rope"):
    """A laid rope along a curve: three strands round a core; the core is its game mesh."""
    c = curve(pts, 20)
    n = max(12, int(long / .006))
    line = [c(k / n) for k in range(n + 1)]
    wire([line[::3] + ([line[-1]] if n % 3 else [])], m, r * .80, 3)
    kit.PARTS[-1].reach = .005
    strands = []
    for s in range(3):
        P = []
        for k, p in enumerate(line):
            d = (line[min(k + 1, n)] - line[max(k - 1, 0)]).normalized()
            x = d.cross(V((0, 0, 1)) if abs(d.z) < .8 else V((0, -1, 0))).normalized()
            a = 2 * pi * (s / 3 + k * long / n / .042)
            P.append(p + (x * cos(a) + d.cross(x) * sin(a)) * r * .46)
        strands.append(P)
    wire(strands, m, r * .56, 2, lo=False)


def belt():
    """A clothes-line, three times round the waist, knotted before her left hip, its ends hanging."""
    bind(STILL)
    for k, z in enumerate((1.136, 1.150, 1.163)):
        T = [drape(i / 40, z, .0225) for i in range(41)]          # (clear of the cloth's gathers, the opening's edge too)
        rope([V((p.x, p.y, z + .005 * sin(2 * pi * i / 40 + k))) for i, p in enumerate(T)], .0068, .66)
    p = drape(.545, 1.150, .032)
    for s, e in ((-1, .004), (1, -.004)):
        rope([p + V((s * .018, .006, .010)), p + V((s * .006, -.008, .010 + e)), p + V((-s * .010, -.010, -.004)), p + V((-s * .014, -.002, -.018))], .0072, .06)
    bind(to("SkirtFront", "skirtfront"))
    for w, low, dx in ((.532, .800, .010), (.553, .905, -.006)):
        q = [drape(w + .004 * i, 1.13 - (1.13 - low) * i / 5, .034) for i in range(1, 6)]
        rope([p + V((dx * .4, -.004, -.008))] + q, .0062, 1.13 - low)
        e = q[-1]
        lathe([(0, -.008), (.0085, -.006), (.0095, 0), (.0085, .006), (0, .008)], "rope", M.Translation(e), 14)
        wire([[e, e + V((x, y, -.022)), e + V((x * 2.2, y * 2, -.046))] for x, y in ((.003, 0), (-.003, .002), (0, -.004), (.004, -.003), (-.004, -.002))], "rope", .0017, lo=False)


# --------------------------------------------------------------------------- the arms

def aerial(p, q, radii, ferrule="chrome"):
    """A telescopic aerial from p to q: each section goes into the one before it."""
    n = len(radii)
    for k, r in enumerate(radii):
        a, b = p.lerp(q, k / n), p.lerp(q, (k + 1) / n)
        pipe(a, b, r, ferrule, 20)
        if k < n - 1:
            lathe([(r * .7, -.012), (r * 1.10, -.012), (r * 1.22, -.009), (r * 1.22, -.002), (r * .95, .001), (r * .7, .001)], "steel", frm(b, q), 22, lo=False)


def brake(P, bare=.0):
    """A bicycle's brake cable in its ribbed housing, a ferrule at each end."""
    wire([P], "cable", .0034, tol=.0016)
    kit.PARTS[-1].reach = .0040
    for a, b in ((P[0], P[1]), (P[-1], P[-2])):
        lathe([(0, 0), (.0048, 0), (.0048, .013), (.0038, .015), (0, .015)], "brass", frm(a, b, (0, -1, .1)), 14, lo=False)


def arm(i):
    s = 1 if i == 0 else -1
    S, E, W = SHOULDER[i], ELBOW[i], WRIST[i]
    side = V((0, 1, 0))
    n = "L" if i == 0 else "R"
    d, e = (E - S).normalized(), (W - E).normalized()
    back = lambda z: (side - z * side.dot(z)).normalized()
    bind(to(f"Arm{n}Upper", f"upper{n}"), texel=1.2)
    X = frm(S, E)
    lathe([(0, -.0125), (.0165, -.0125), (.0185, -.009), (.0185, .009), (.0165, .0125), (0, .0125)], "rusty", M.Translation(S) @ AY, 28)
    lathe([(0, .010), (.0120, .010), (.0135, .016), (.0135, .040), (.0110, .046), (0, .046)], "iron", X, 24)
    aerial(S + d * .036, E - d * .030, (.0105, .0086, .0070), "chrome")
    insulator(X @ at(0, 0, .052), .56)                                       # a small insulator between the shoulder and the bone
    for z in (.150, .285):                                          # clamps that hold the cable off it
        box((.0085, .026, .012), "rusty", X @ at(0, .010, z), .002)
    brake([X @ V(q) for q in ((.004, .012, .046), (.006, .030, .090), (0, .018, .150), (.004, .028, .220), (0, .018, .285), (.002, .022, .345), (0, .020, .380))])
    wire([[X @ V(q) for q in ((-.008, -.010, .100), (-.011, -.014, .200), (-.007, -.012, .300), (-.004, -.018, UPPER - .012))]], "steel", .0022, tol=.0014)
    kit.PARTS[-1].reach = .0032
    for y in (-.0145, .0145):                                       # the elbow's fork
        box((.021, .0045, .054), "iron", M.Translation(E + V((0, y, 0))) @ X.to_3x3().to_4x4() @ at(0, 0, -.012), .0015)
    lathe([(0, -.0230), (.0075, -.0230), (.0075, .0205), (.0050, .0225), (0, .0225)], "steel", M.Translation(E) @ AY, 6)

    bind(to(f"Arm{n}Lower", f"lower{n}"), texel=1.2)
    F = frm(E, W)
    # the elbow turns on a cycle's chain wheel
    lathe([(0, -.0100), (.0110, -.0100), (.0110, -.0040), (.0240, -.0030), (.0215, 0), (.0240, .0030), (.0110, .0040), (.0110, .0100), (0, .0100)], "rusty" if i else "steel", M.Translation(E) @ AY, 32, lo=14)
    for k in range(5):
        a = 2 * pi * k / 5
        lathe([(0, -.0046), (.0030, -.0046), (.0030, .0046), (0, .0046)], "tar", M.Translation(E) @ AY @ at(.0165 * cos(a), .0165 * sin(a), 0), 12, lo=False)
    lathe([(0, .010), (.0095, .010), (.0105, .014), (.0105, .038), (.0085, .043), (0, .043)], "iron", F, 24)
    aerial(E + e * .032, W - e * .010, (.0082, .0066, .0054), "chrome")
    for z in (.120, .250):
        box((.0075, .022, .010), "rusty", F @ at(0, .008, z), .0016)
    brake([F @ V(q) for q in ((0, .020, .030), (.004, .026, .070), (0, .014, .120), (.003, .024, .190), (0, .014, .250), (0, .018, .310), (0, .014, LOWER - .020))])
    if i == 0:                                                      # broken and splinted with a spoon's handle and insulating tape
        for z in (.150, .205):
            kit.coil(F, .0098, z, z + .022, 5, .006, "cableb")
        box((.0100, .0030, .100), "steel", F @ at(0, -.0098, .190), .001)
    else:                                                           # and a spring that pulls the hand up
        P = [F @ V((.0045 * cos(a), -.016 + .0045 * sin(a), .165 + .055 * a / (2 * pi * 13))) for a in np.linspace(0, 2 * pi * 13, 13 * 8)]
        wire([P], "steel", .0011, 2, lo=False)
        wire([[F @ V((0, -.006, .110)), F @ V((0, -.016, .135)), F @ V((0, -.016, .165)), F @ V((0, -.016, .220)), F @ V((0, -.016, .270)), F @ V((0, -.006, .345))]], "steel", .0022, tol=.0014)
        kit.PARTS[-1].reach = .0040
    hand(i, s, W, e)


def hand(i, s, W, e):
    """Fingers of an electrician's climbing irons and of bent wire on a palm that was a cycle's brake."""
    n = "L" if i == 0 else "R"
    bind(to(f"Hand{n}", f"hand{n}"), texel=1.5)
    X = PALM[i]                                                     # (its -y is the palm: towards her and forward)
    lathe([(0, -.0125), (.0070, -.0110), (.0120, -.0040), (.0125, 0), (.0120, .0040), (.0070, .0110), (0, .0125)], "steel", M.Translation(W), 24)
    lathe([(0, .008), (.0085, .008), (.0100, .012), (.0100, .024), (.0080, .028), (0, .028)], "iron", X, 24)
    palm = lambda u, v: V(((.012 + .021 * v ** .7) * (2 * u - 1), .003 * cos(pi * (u - .5)) * 1.5 - .004, .022 + .050 * v + .005 * (1 - (2 * u - 1) ** 2) * v))
    thin(palm, 20, 16, .0050, "rusty" if i else "iron", X, grid=(4, 3), bevel=.0012, dn=.0008)
    lathe([(0, 0), (.0062, 0), (.0062, .006), (0, .006)], "steel", X @ at(0, .001, .046) @ M.Rotation(-pi / 2, 4, "X"), 6)
    across = ACROSS[i]
    bind(to(f"Fingers{n}", f"fingers{n}"), texel=1.5)
    # (each finger: across the palm, how it leans aside, its links' lengths, how far each bends, its kind)
    rows = (((-.029, -.17, (.052, .050, .046), (.16, .34, .62), "claw"), (-.010, -.05, (.060, .058, .052), (.10, .30, .60), "iron"), (.010, .06, (.058, .054, .048), (.14, .38, .70), "claw"), (.029, .19, (.048, .044, .040), (.20, .42, .60), "claw")) if i == 0 else
            ((-.028, -.24, (.056, .054, .050), (.05, .26, .60), "iron"), (-.007, -.03, (.062, .058, .054), (.02, .24, .55), "claw"), (.018, .15, (.054, .052, .044), (.10, .30, .66), "rusty")))
    for k, (x, lean, links, bends, m) in enumerate(rows):
        Y = X @ at(x, -.001, .068 + .004 * (1 - (x / .03) ** 2)) @ M.Rotation(lean, 4, "Y")
        lathe([(0, -.0072), (.0068, -.0072), (.0068, .0072), (0, .0072)], "claw", Y @ AX, 16, .0008, lo=8)
        P, big = [Y @ V((0, 0, 0))], (i == 0 and k == 1) or (i == 1 and k == 0)
        for L, b in zip(links, bends):
            Y = Y @ M.Rotation(b * .5, 4, "X")
            P.append(Y @ V((0, 0, L * .5)))
            Y = Y @ M.Translation((0, 0, L)) @ M.Rotation(b * .5, 4, "X")
            P.append(Y @ V((0, 0, 0)))
        if big:                                                     # a climbing iron's sickle, flat and square, with its teeth
            c = sweep(P, ((0, .0062), (.30, .0058), (.70, .0050), (.93, .0032), (1, .0005)), "iron", across, (8, 9), .62, 5.0)
            for t in (.40, .50, .60, .70):
                a, b = c(t), c(t + .02)
                q = across.cross(b - a).normalized()
                q = q if q.dot(X.to_3x3() @ V((0, -1, 0))) > 0 else -q
                lathe([(0, .003), (.0034, .003), (.0004, .0118), (0, .0118)], "steel", frm(a, a + q, across), 4, .0003, lo=4)
        else:
            c = sweep(P, ((0, .0044), (.32, .0040), (.335, .0050), (.36, .0050), (.375, .0036), (.66, .0031), (.85, .0022), (1, .0003)), m, across)
            j = P[2]
            lathe([(0, -.0052), (.0062, -.0052), (.0062, .0052), (0, .0052)], "brass" if k == 2 else "claw", M.Translation(j) @ X.to_3x3().to_4x4() @ AX, 14, .0006, lo=8)
        # the tendon on its back
        b = X.to_3x3() @ V((0, 1, 0))
        wire([[X @ V((x * .25, .007, .028)), X @ V((x * .8, .012, .058)), c(.16) + b * .009, c(.33) + b * .0055]], "cable", .0022)
    # the thumb, bent in
    bind(to(f"Hand{n}", f"hand{n}"), texel=1.5)
    T = X @ at(-s * .021, -.004, .036) @ M.Rotation(-s * .85, 4, "Y") @ M.Rotation(.45, 4, "X")
    P = [T @ V(q) for q in ((0, 0, 0), (0, -.002, .024), (s * .004, -.010, .050), (s * .013, -.026, .074), (s * .024, -.044, .088))]
    q = (P[2] - P[0]).cross(P[4] - P[2]).normalized()
    sweep(P, ((0, .0048), (.45, .0040), (.8, .0026), (1, .0003)), "claw" if i else "rusty", q)
    lathe([(0, -.0072), (.0072, -.0072), (.0072, .0072), (0, .0072)], "steel", T @ AY, 14, .0008, lo=8)


# --------------------------------------------------------------------------- all of it

def baked_with(p):
    """What moves over something is not baked with it; what is far apart may go together."""
    r = str(p.bind)
    if r.startswith("Horn"):
        return "horns" + "012012012"[int(r[4])]
    if r.startswith("Skirt"):
        return "cloth0" if r in ("SkirtFront", "SkirtBack") else "cloth1"
    return {"Body": "still", "Head": "skull", "Hair": "hair", "HandL": "hands", "HandR": "hands", "FingersL": "upper", "FingersR": "upper"}.get(r, "upper" if r.endswith("Upper") else "lower")


HINGE = {n: V((p.x * .96, p.y * .96, p.z)) for n, (a, b) in PANELS.items() for p in (drape(crest((a + b) / 2, 1.150), 1.150),)}

# What BansheeWail.cs may do, degrees and metres (change them together). The head: nose down (back: below 0), to a side; a horn at rest turned aside, all
# of them drawn in and turned to the front (each its own share), how they shake then
HEAD_PITCH, HEAD_ROLL, TWITCH, SHAKE, DRAWN, THRUST = (-12, 13), 6, 6, 1.6, .006, .008
FRONT = (1.0, 2.5, 2.5, 7, 7, 7, 7, 7)
# the skirt's lengths: in, out, to a side; the hair and the hanging horn: towards her, away, to a side
CLOTH_IN, CLOTH_OUT, CLOTH_SIDE, HAIR_SWING, HUNG_SWING = 4, 11, 6, (0, 18, 5), (3, 11, 4)
# the arms: (forward of how they hang, spread, the elbow's bend out, the forearm forward of the upper arm) — how far they stray hanging, and as she gets ready and screams
STRAY, ARM_READY, ARM_SCREAM, CURL = (18, 6, 8, 10), (12, 48, 100, 0), (-38, 30, 12, -10), (-24, 16)


def turned(at_, x=0.0, y=0.0, z=0.0):
    """Unity's Quaternion.Euler(x, y, z) about a point, in this script's axes."""
    d = math.radians
    return M.Translation(at_) @ M.Rotation(-d(y), 4, "Z") @ M.Rotation(d(x), 4, "X") @ M.Rotation(d(z), 4, "Y") @ M.Translation(-V(at_))


def hung_by(at_, dx, dy):
    """What hangs from a point, its lower end moved aside by so many degrees along x and y."""
    return M.Translation(at_) @ (M.Rotation(math.radians(math.hypot(dx, dy)), 4, V((dy, -dx, 0)).normalized()) if dx or dy else M()) @ M.Translation(-V(at_))


def hair_near(pitch):
    """How far her hair must hang away from the plumb as the head bows: it lies over her shoulders."""
    return max(HAIR_SWING[0], .7 * pitch)


def hung_near(pitch):
    """How far the torn horn may swing towards her: the head tipped back brings it to her breast."""
    return -HUNG_SWING[0] * min(1, max(0, (pitch + 12) / 8))


def hung_far(pitch):
    """How far it may swing away: the horn above comes down on it as the head bows."""
    return HUNG_SWING[1] - .8 * max(0, pitch)


def horn_moved(k, toward, degrees_, shift=0.0):
    d = HORN_WAY[k]
    t = toward - d * toward.dot(d)
    if t.length < 1e-6:
        return M.Translation(d * shift)
    return M.Translation(HORN_AT[k] + d * shift) @ M.Rotation(math.radians(degrees_), 4, d.cross(t).normalized()) @ M.Translation(-HORN_AT[k])


def arm_moved(i, pose, wrist=0.0, curl=0.0):
    """The arm's parts: forward, spread, elbow — as BansheeBody turns them."""
    s, n = (1, "L") if i == 0 else (-1, "R")
    ahead, spread, bend, fore = pose
    A = turned(SHOULDER[i], -ahead, 0, -s * spread)
    B = A @ turned(ELBOW[i], -fore, 0, -s * bend)
    C = B @ turned(WRIST[i], -wrist)
    D = C @ M.Translation(KNUCKLE[i]) @ M.Rotation(math.radians(curl), 4, ACROSS[i]) @ M.Translation(-KNUCKLE[i])
    return {f"Arm{n}Upper": A, f"Arm{n}Lower": B, f"Hand{n}": C, f"Fingers{n}": D}


def check(c):
    """Every motion to its limits. What lies in its neighbour at rest (joints, cables that end in the works, cloth on cloth) is held there;
    so are the horns' drivers in the tangle round the clamp and the skirt's gathers under the rope at the waist: nobody sees in there."""
    rest = {}
    horns = [f"Horn{k}" for k in range(8)]
    head = [*horns, "Horn8", "Hair", "Head", "Eye"]

    def cut(what, part, X, others):
        others = others if isinstance(others, dict) else dict.fromkeys(others)
        for b, Y in others.items():
            if (part, b) not in rest:
                rest[part, b] = [c.middle[b][j] for _, j in c.still[part].overlap(c.still[b])]
            seat = rest[part, b]
            c.cut(what, part, X, {b: Y}, lambda q: (part in head and (q - HEAD).length < .130) or (part in PANELS and q.z > 1.13) or any((q - p).length < .030 for p in seat))
    round_ = [V((cos(a), 0, sin(a))) for a in np.linspace(0, 2 * pi, 9)[:-1]] + [V((0, 1, 0)), V((0, -1, 0))]
    for k, n in enumerate(horns):
        for t in round_:
            cut("twitches", n, horn_moved(k, t, TWITCH), [m for m in head if m != n])
        for j in range(k + 1, 8):
            away = (HORN_AT[j] - HORN_AT[k]).normalized()
            cut("twitch together", n, horn_moved(k, away, TWITCH), {horns[j]: horn_moved(j, -away, TWITCH)})
    ahead = V((0, -1, 0))
    for what, shift, extra in (("attend", 0, 0), ("drawn in", -DRAWN, 0), ("screams", THRUST, SHAKE)):
        for seed in range(6 if extra else 1):
            rr = random.Random(seed)
            X = {n: horn_moved(k, V([rr.uniform(-1, 1) for _ in range(3)]), extra) @ horn_moved(k, ahead, FRONT[k], shift) for k, n in enumerate(horns)}
            for k, n in enumerate(horns):
                cut(what, n, X[n], {**{m: X[m] for m in horns[k + 1:]}, "Head": None, "Eye": None, "Horn8": None, "Hair": None})
    for pitch in (*HEAD_PITCH, 0):
        for roll in (-HEAD_ROLL, 0, HEAD_ROLL):
            H = turned(NECK, pitch, 0, roll)
            for n in (*horns, "Head"):
                cut("nods", n, H, ["Body"])
            # (what hangs from the head hangs plumb, whichever way the head bows)
            for part, at_, near, far, side, away in (("Hair", HAIR, hair_near(pitch), *HAIR_SWING[1:], 1), ("Horn8", HANG, hung_near(pitch), hung_far(pitch), HUNG_SWING[2], -1)):
                for a in (near, (near + far) / 2, far):
                    for b in (-side, 0, side):
                        cut(f"swings, the head {pitch}", part, M.Translation(H @ at_ - at_) @ hung_by(at_, b, a * away), {"Body": None, "SkirtBack" if part == "Hair" else "SkirtFront": None, **{n: H for n in horns}})
    swung = {}
    for n in PANELS:
        o = V((HINGE[n].x, HINGE[n].y, 0)).normalized()
        t = V((-o.y, o.x, 0))
        for a in (-CLOTH_IN, CLOTH_OUT):
            for b in (-CLOTH_SIDE, 0, CLOTH_SIDE):
                d = o * a + t * b
                swung[n, a, b] = hung_by(HINGE[n], d.x, d.y)
                cut("swings", n, swung[n, a, b], ["Body"])
    for i in (0, 1):
        cloth = "SkirtLeft" if i == 0 else "SkirtRight"
        for f in (-STRAY[0], 0, STRAY[0]):
            for sp in (-1, STRAY[1]):
                for el, fo in ((-2, -STRAY[3]), (-2, STRAY[3]), (STRAY[2], -STRAY[3]), (STRAY[2], STRAY[3])):
                    for n, X in arm_moved(i, (f, sp, el, fo), 8, CURL[1]).items():
                        cut("strays", n, X, ["Body", "Hair", "Horn8", *horns, cloth])
        hang = (0, 0, 0, 0)
        for what, a, b in (("ready", hang, ARM_READY), ("screams", ARM_READY, ARM_SCREAM), ("settles", ARM_SCREAM, hang)):
            for t in (.2, .4, .6, .8, 1):
                for n, X in arm_moved(i, tuple(p + (q - p) * t for p, q in zip(a, b)), 0, CURL[0]).items():
                    cut(what, n, X, ["Body", "Hair", "Horn8", *horns, *PANELS])


def build():
    kit.PARTS.clear()
    materials()
    group("Banshee")
    head()
    for k in range(len(HORNS)):
        horn(k)
    body()
    skirt()
    for i in (0, 1):
        arm(i)
