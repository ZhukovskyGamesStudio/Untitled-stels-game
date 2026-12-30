"""Three specialists' rooms, modelled as the things they are made of (skill designed-model): the orthopaedist's teaching
skeleton on its stand (anatomy_skeleton), the plaster-cast trolley (plaster_trolley) and the physiotherapist's wooden
wall bars with a mat over a rung (wall_bars).

How they are made: the skeleton is cast in matt ivory plastic bone by bone, wired joint to joint and hung by an eyelet
in the crown from the hook of a swan-necked steel pole on a five-star castor base; its rib cartilages are cast in a paler,
softer plastic. The trolley is welded stainless tube and two pressed trays, a basin dropped into the top one. Wall bars
are lacquered beech: posts screwed to the wall by steel angles, oval rungs let through them, the top rung standing out.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_doctors_c.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=anatomy_skeleton,plaster_trolley,wall_bars bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (X is mirrored in Unity). Object names are material roles: Body (the main material), Accent… / Trim… (another
real material). Nothing in these models opens; what hangs or lies on them is fixed to them. No brands, no text.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_ward import export  # noqa: E402
from humanlib import build, sdf  # noqa: E402
from rooms2_work import prism, revolve, rod, rounded_rect  # noqa: E402

DEG = math.pi / 180


# --------------------------------------------------------------------------- bones: sculpted fields and light sweeps

def union(k, *fields):
    d = fields[0]
    for f in fields[1:]:
        d = sdf.smin(d, f, k)
    return d


def sculpt(f, lo, hi, h, tris, symmetric=False, keep=None):
    """A distance field as a game mesh: the dense net thinned to about `tris` triangles (both halves alike when
    symmetric; `keep`(points) 0..1 holds them where they matter), as a bmesh. The dense sculpt goes, a hair proud, into the maps (DENSE: shapebake.detail)."""
    obj = sdf.keep_biggest(sdf.mesh("_sculpt", f, lo, hi, h, mirror=symmetric), share=0.05)
    build.clean(obj)
    dense = bmesh.new()
    dense.from_mesh(obj.data)
    dense.normal_update()
    for v in dense.verts:
        v.co += v.normal * 0.0008
    DENSE.append(dense)
    mod = obj.modifiers.new("thin", "DECIMATE")
    mod.ratio = min(1.0, tris / sdf.tri_count(obj))
    mod.use_collapse_triangulate = True
    if keep is not None:
        group = obj.vertex_groups.new(name="keep")
        for i, w in enumerate(np.clip(keep(sdf.points_of(obj)), 0, 0.95)):
            if w > 0.01:
                group.add([i], float(w), "REPLACE")
        mod.vertex_group, mod.invert_vertex_group, mod.vertex_group_factor = "keep", True, 1.0
    if symmetric:
        mod.use_symmetry = True
        mod.symmetry_axis = "X"
    thin = s._evaluated(obj)
    tmp = s._temp_object(thin, "_thin")
    thin.free()
    build.clean(tmp)                                       # (a thin plate can pinch when thinned)
    out = s._evaluated(tmp)
    build.orient(out)
    return out


DENSE = []


def fine(pts, side=(0, 0, 1)):
    """The round version of a light bar, for the maps."""
    DENSE.append(sweep([(*p[:3], p[3] + 0.0006, (p[4] if len(p) > 4 else p[3]) + 0.0006) for p in pts], seg=10, side=side))




def sweep(pts, seg=4, side=(0, 0, 1), turn=0.5):
    """A light bar through pts (x, y, z, a, b): at every point a ring of `seg` corners, half-width a across the run and
    half-height b along `side`; both ends closed. turn: 0.5 puts flat sides, not corners, on the two axes."""
    bm = bmesh.new()
    P = [Vector(p[:3]) for p in pts]
    up0 = Vector(side).normalized()
    rings = []
    for i, p in enumerate(pts):
        t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        across = t.cross(up0)
        across = across.normalized() if across.length > 1e-4 else Vector((1, 0, 0))
        up = across.cross(t).normalized()
        a, b = p[3], p[4] if len(p) > 4 else p[3]
        k = 1.33 if seg == 3 else 1 / math.cos(math.pi / seg) if turn else 1.0        # (flats at the asked half-width)
        rings.append([bm.verts.new(P[i] + across * (a * k * math.cos(2 * math.pi * (j + turn) / seg))
                                   + up * (b * k * math.sin(2 * math.pi * (j + turn) / seg))) for j in range(seg)])
    for A, B in zip(rings, rings[1:]):
        for j in range(seg):
            bm.faces.new((A[j], A[(j + 1) % seg], B[(j + 1) % seg], B[j]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def sliced(f, axis, seg, reach=0.075):
    """A long bone's field skinned with level rings of `seg` corners about the axis points (x, y, z), top to bottom:
    clean straight shafts where thinning a net leaves them lumpy. Every level must be seen whole from its axis point.
    A finer copy of the same goes into the maps."""
    fan = np.linspace(0, 2 * math.pi, 96, endpoint=False)
    rays = np.stack([np.cos(fan), np.sin(fan), np.zeros(96)], 1)

    def skin(axis, seg, proud):
        rings = []
        for c in axis:
            c = np.asarray(c, float)
            steps = np.linspace(0.0, reach, 160)
            d = f((c + steps[:, None, None] * rays[None]).reshape(-1, 3)).reshape(160, 96)
            out = np.argmax(d > 0, axis=0)                     # the first step outside
            assert (out > 0).all(), f"the axis point {c} lies outside the bone"
            d0, d1 = d[out - 1, np.arange(96)], d[out, np.arange(96)]
            r = steps[out - 1] + (steps[out] - steps[out - 1]) * (d0 / (d0 - d1)) + proud
            pts = c + r[:, None] * rays
            run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.roll(pts, -1, 0) - pts, axis=1))])
            loop = np.concatenate([pts, pts[:1]])
            at = np.linspace(0, run[-1], seg, endpoint=False)
            rings.append(np.stack([np.interp(at, run, loop[:, k]) for k in range(3)], 1))
        bm = bmesh.new()
        loops = [[bm.verts.new(v) for v in r] for r in rings]
        for a, b in zip(loops, loops[1:]):
            for j in range(seg):
                bm.faces.new((a[j], b[j], b[(j + 1) % seg], a[(j + 1) % seg]))
        bm.faces.new(loops[0])
        bm.faces.new(loops[-1][::-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return bm
    A = np.asarray(axis, float)
    t = np.linspace(0, len(A) - 1, 6 * (len(A) - 1) + 1)
    DENSE.append(skin(np.stack([np.interp(t, np.arange(len(A)), A[:, k]) for k in range(3)], 1), 24, 0.0006))
    return skin(A, seg, 0.0)


def lerp_curve(keys, z):
    """Smooth value at z through (z, value) keys given from the top down."""
    ks = sorted(keys)
    zs = [k[0] for k in ks]
    return float(np.interp(z, zs, [k[1] for k in ks]))


def skull_field(p):
    """The cranium with its face: a braincase widest far back, brow, cheekbones and their arches, the eye sockets, the
    pear-shaped nose opening, the upper jaw. Vertex 1.61, the teeth's line 1.437."""
    x = np.abs(p[:, 0])
    q = np.stack([x, p[:, 1], p[:, 2]], 1)
    case = union(0.035, sdf.ell(q, (0, 0.026, 1.540), (0.071, 0.079, 0.070)),
                 sdf.ell(q, (0, -0.022, 1.546), (0.055, 0.056, 0.055)),
                 sdf.ell(q, (0, 0.045, 1.503), (0.056, 0.055, 0.038)))
    core = sdf.box(q, (0, -0.022, 1.492), (0.036, 0.042, 0.030), 0.014)
    d = union(0.014, case, core)
    d = union(0.010, d, sdf.cone(q, (0.0, -0.071, 1.5345), (0.043, -0.058, 1.5335), 0.0090, 0.0075))      # the brow
    maxilla = sdf.ell(q, (0, -0.046, 1.462), (0.031, 0.036, 0.034))
    maxilla = sdf.smax(maxilla, 1.4375 - q[:, 2], 0.003)
    d = union(0.010, d, maxilla)
    d = union(0.008, d, sdf.cone(q, (0.0, -0.074, 1.527), (0.0, -0.0850, 1.504), 0.0080, 0.0058))           # the nasal bones
    d = union(0.009, d, sdf.cone(q, (0.0465, -0.058, 1.535), (0.0530, -0.049, 1.500), 0.0075, 0.0088),          # the socket's outer rim
              sdf.cone(q, (0.024, -0.066, 1.487), (0.053, -0.049, 1.490), 0.008, 0.0105))                     # the cheekbone
    d = union(0.005, d, sdf.chain(q, [(0.054, -0.047, 1.489, 0.0082), (0.0670, -0.020, 1.490, 0.0056),
                                      (0.0660, 0.008, 1.492, 0.0062)], 0.004))                                # its arch to the ear
    d = union(0.010, d, sdf.cone(q, (0.055, 0.027, 1.487), (0.051, 0.024, 1.463), 0.012, 0.007))             # the mastoid
    # the temple hollow behind the brow and above the arch
    d = sdf.smax(d, -sdf.ell(q, (0.076, -0.027, 1.512), (0.0165, 0.024, 0.026)), 0.012)
    socket = sdf.ell(q, (0.0325, -0.080, 1.5120), (0.0190, 0.046, 0.0180), sdf.rot_z(0.28))
    d = sdf.smax(d, -socket, 0.004)
    # the nose: a pear standing on its broad end, driven straight back
    u = np.stack([q[:, 0], np.zeros(len(q)), q[:, 2]], 1)
    pear = union(0.004, sdf.cone(u, (0.0, 0, 1.4965), (0.0045, 0, 1.4785), 0.0050, 0.0088))
    d = sdf.smax(d, -np.maximum(pear, q[:, 1] + 0.045), 0.003)
    return d


def jaw_field(p):
    """The lower jaw: a deep curved body, the chin, the broad upright branch with its two points under the arch."""
    x = np.abs(p[:, 0])
    q = np.stack([x, p[:, 1], p[:, 2]], 1)
    low = sdf.chain(q, [(0.0, -0.0765, 1.4070, 0.0115), (0.018, -0.0725, 1.4060, 0.0098), (0.036, -0.040, 1.411, 0.0086),
                        (0.0465, -0.005, 1.4235, 0.0078)], 0.004)
    top = sdf.chain(q, [(0.0, -0.0745, 1.421, 0.0060), (0.018, -0.068, 1.421, 0.0060), (0.031, -0.040, 1.425, 0.0068),
                        (0.041, -0.018, 1.434, 0.0068)], 0.004)
    branch = union(0.016, sdf.cone(q, (0.047, -0.004, 1.426), (0.0525, 0.002, 1.482), 0.0085, 0.0062),
                   sdf.cone(q, (0.043, -0.022, 1.432), (0.0485, -0.024, 1.478), 0.0078, 0.0045))
    plate = sdf.cone(q, (0.0450, -0.013, 1.432), (0.0500, -0.012, 1.464), 0.0125, 0.0105, flat=(0, 0.45))
    return union(0.008, low, top, branch, plate)


TEETH_Y = -0.0455    # the middle of the teeth's arch


def teeth():
    """Both rows of teeth as one curved strip: a groove between every two teeth and one where the rows meet (separate pegs
    a millimetre apart baked each other's sides into the maps, black)."""
    n = 8
    bm = bmesh.new()
    cols = []
    for k in range(2 * n + 1):
        a = (-1 + k / n) * 76 * DEG
        r = 1.0 if k % 2 else 0.925                         # (odd: a tooth's middle; even: the groove beside it)
        out = Vector((math.sin(a), -math.cos(a) * 1.30, 0))
        at = lambda reach, z: out * (0.0268 * r * reach) + Vector((0, TEETH_Y, z))
        cols.append([bm.verts.new(v) for v in (at(0.975, 1.4460), at(1.0, 1.4365), at(0.945, 1.4318), at(0.985, 1.4270), at(0.93, 1.4180),
                                               at(0.72, 1.4180), at(0.72, 1.4460))])
    for A, B in zip(cols, cols[1:]):
        for j in range(7):
            bm.faces.new((A[j], A[(j + 1) % 7], B[(j + 1) % 7], B[j]))
    bm.faces.new(cols[0])
    bm.faces.new(cols[-1][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return [bm]


# --------------------------------------------------------------------------- the trunk

# (height, y) of the middle of the spine, crown to coccyx: the neck bows forward, the chest back, the loins forward
SPINE = ((1.475, 0.012), (1.44, 0.006), (1.405, 0.002), (1.365, 0.010), (1.33, 0.022), (1.27, 0.037), (1.20, 0.044),
         (1.13, 0.037), (1.07, 0.022), (1.01, 0.006), (0.95, 0.0), (0.905, 0.008), (0.885, 0.018))


def vertebrae():
    """24 of them, top down: (name, z of the middle, height with its disc, half-width, half-depth)."""
    heights = [0.0155] * 7 + [0.0195 + 0.0009 * i for i in range(12)] + [0.0315, 0.0325, 0.033, 0.033, 0.032]
    scale = (1.472 - 0.888) / sum(heights)
    z, out = 1.472, []
    for i, h in enumerate(heights):
        h *= scale
        z -= h / 2
        kind = "C" if i < 7 else "T" if i < 19 else "L"
        w = 0.0125 + 0.0003 * i if kind == "C" else 0.0135 + 0.00055 * (i - 7) if kind == "T" else 0.0215 + 0.0006 * (i - 19)
        d = 0.0085 if kind == "C" else 0.0115 + 0.0004 * (i - 7) if kind == "T" else 0.0165
        out.append((kind, z, h, w, d))
        z -= h / 2
    return out


def spine():
    """The column: one light skin whose rings waist every vertebra and nip in at every disc, and on each vertebra its
    rear spike (level in the neck, steeply down in the chest, a deep blade in the loins) and its two side wings."""
    rings, procs = [], []
    y_at = lambda z: lerp_curve(SPINE, z)
    for kind, z, h, w, d in vertebrae():
        y = y_at(z)
        for dz, k in ((0.5, 0.74), (0.33, 1.05), (-0.33, 1.05)):
            rings.append((z + dz * h, w * k, d * k, 2.3, 0.0, y_at(z + dz * h)))
        back = y + d * 0.7
        if kind == "C":
            tip, th, tw, wing, wd = Vector((0, back + 0.024, z - 0.006)), 0.0042, 0.0045, 0.020, 0.004
        elif kind == "T":
            tip, th, tw, wing, wd = Vector((0, back + 0.034, z - 0.026)), 0.0050, 0.0036, 0.030, 0.012
        else:
            tip, th, tw, wing, wd = Vector((0, back + 0.040, z - 0.006)), 0.0110, 0.0040, 0.042, 0.006
        procs.append(sweep([(0, back - 0.002, z + 0.001, tw * 1.5, th * 1.15), (*tip, tw * 0.8, th * 0.85)], seg=4))
        if kind != "T":                                    # (in the chest the ribs' heads hide them)
            yb = y + d + 0.004 + wd * 0.5
            procs.append(sweep([(-wing, yb, z + 0.002, 0.0045, 0.0045), (wing, yb, z + 0.002, 0.0045, 0.0045)], seg=4))
    return [s.loft(rings[::-1], seg=6)] + procs


# rib: (half-width of the hoop, y of its front end, how far its bony front end drops, half x of the front end)
RIBS = ((0.054, -0.052, 0.036, 0.030), (0.083, -0.076, 0.058, 0.036), (0.103, -0.091, 0.078, 0.044), (0.116, -0.101, 0.094, 0.051),
        (0.125, -0.108, 0.106, 0.058), (0.131, -0.112, 0.116, 0.067), (0.135, -0.111, 0.124, 0.079), (0.136, -0.103, 0.128, 0.093),
        (0.133, -0.088, 0.126, 0.106), (0.127, -0.066, 0.116, 0.115), (0.116, -0.022, 0.090, 0.113), (0.098, 0.024, 0.056, 0.097))
STERNUM = ((1.315, -0.066), (1.273, -0.082), (1.205, -0.100), (1.150, -0.108), (1.118, -0.106))    # (z, y)


def rib(i, z, y):
    """One right rib of the pair: from beside its vertebra out and back over the angle, round the side, down to its
    bony front end; returns the bar and that end."""
    w, yf, drop, xf = RIBS[i]
    head = (0.012, y + 0.004, z + 0.004)
    yb = y + (0.034 if 1 < i < 10 else 0.026 if i <= 1 else 0.026)              # the angle, the furthest back
    mid = (yb + yf) / 2
    pts = [head]
    n = 6 if i < 10 else 4
    for k in range(n + 1):
        t = k / n
        # round the hoop: from the angle (nearly at the back) to the front end
        th = math.radians(64) - t * (math.radians(64) + math.acos(min(1, xf / w)))
        x = w * math.cos(th)
        yy = mid + (yb - mid) * math.sin(th) / math.sin(math.radians(64)) if th > 0 else \
            mid + (yf - mid) * math.sin(-th) / math.sin(max(0.2, math.acos(min(1, xf / w))))
        pts.append((x, yy, z - drop * (0.03 + 0.97 * t ** 1.15)))
    wide = 0.0062 if i else 0.0070
    bar = [(*p, 0.0030, wide * (0.75 if k == 0 else 1.0)) for k, p in enumerate(pts)]
    return bar, pts[-1]


def ribcage():
    """Twelve pairs with open gaps between them, the breastbone, and the cartilages (their own softer plastic): ribs 1-7
    each to the breastbone, 8-10 up onto the one above — the arch under the chest."""
    bones, gristle = [], []
    thoracic = [v for v in vertebrae() if v[0] == "T"]
    st_y = lambda z: lerp_curve(STERNUM, z)
    ends = []
    for i, (_, z, h, w, d) in enumerate(thoracic):
        bar, end = rib(i, z, lerp_curve(SPINE, z) + d * 0.5)
        ends.append(end)
        for sx in (1, -1):
            bones.append(sweep([(sx * p[0], *p[1:]) for p in bar], seg=3, turn=0.5 if sx < 0 else 0.0))
            fine([(sx * p[0], *p[1:]) for p in bar])
    into = (1.300, 1.272, 1.245, 1.218, 1.193, 1.172, 1.156)
    joints = []
    for i in range(10):
        e = Vector(ends[i])
        if i < 7:
            t = Vector((0.011 if i else 0.016, st_y(into[i]) + 0.001, into[i]))
            sag = 0.004 * max(0, i - 2)
            m = e.lerp(t, 0.45) + Vector((0, -0.004, -sag))
        else:
            t = Vector(joints[i - 1]) + Vector((0.004, 0.0, -0.001))
            m = e.lerp(t, 0.5) + Vector((0, -0.004, -0.004))
        joints.append(tuple(m))
        back = Vector(ends[i]) + Vector((0.004, 0.003, 0.003))
        for sx in (1, -1):
            gristle.append(sweep([(sx * p[0], p[1], p[2], 0.0036, 0.0060) for p in (back, m, t)], seg=3, turn=0.5 if sx < 0 else 0.0))
    # the breastbone: a shield, a long blade, a small tip
    rings = [(z, w, 0.0055, 3.0, 0.0, st_y(z)) for z, w in
             ((1.112, 0.004), (1.140, 0.007), (1.150, 0.014), (1.190, 0.0165), (1.250, 0.0115), (1.271, 0.0135), (1.300, 0.0245), (1.316, 0.0200))]
    bones.append(s.loft(rings, seg=8))
    return bones, gristle


def pelvis_field(p):
    """The basin: two flaring wings with a thick rolled crest, the hip sockets, the pubic arch with its two windows, the
    wedge of the sacrum between them behind."""
    x = np.abs(p[:, 0])
    y, z = p[:, 1], p[:, 2]
    q = np.stack([x, y, z], 1)
    a = np.interp(z, (0.84, 0.88, 0.915, 0.94, 0.957), (0.078, 0.101, 0.124, 0.130, 0.126))
    r = np.clip((y + 0.012) / 0.081, -0.985, 0.985)
    sheet = a * np.sqrt(1 - r * r) + np.clip(-0.012 - y, 0, 1) * 0.22
    steep = 1 / np.sqrt(1.55 + (a * r / (0.081 * np.sqrt(1 - r * r))) ** 2)      # (across the sheet, not along x: even thickness)
    outline = union(0.02, sdf.ell(q * (0, 1, 1), (0, 0.004, 0.897), (1, 0.072, 0.056), sdf.rot_x(20 * DEG)), sdf.ell(q * (0, 1, 1), (0, -0.004, 0.855), (1, 0.036, 0.035)))
    rim = np.clip(1 + outline / 0.016, 0, 1) * np.clip((z - 0.885) / 0.03, 0, 1)
    wing = sdf.smax(np.abs(x - sheet) * steep - (0.0036 + 0.0040 * rim ** 2), outline * 0.8, 0.004)
    d = union(0.010, wing, sdf.ell(q, (0.085, -0.008, 0.845), (0.031, 0.031, 0.032)))
    arch = sdf.chain(q, [(0.078, -0.022, 0.852, 0.0125), (0.046, -0.054, 0.842, 0.0080), (0.012, -0.066, 0.828, 0.0095)], 0.006)
    low = sdf.chain(q, [(0.010, -0.064, 0.812, 0.0095), (0.032, -0.044, 0.786, 0.0070), (0.052, -0.006, 0.766, 0.0120),
                        (0.069, 0.014, 0.800, 0.0135), (0.078, 0.004, 0.832, 0.0150)], 0.005)
    d = union(0.009, d, arch, low, sdf.box(q, (0, -0.064, 0.821), (0.008, 0.008, 0.017), 0.004))
    t = np.clip((0.892 - z) / 0.125, 0, 1)                         # down the sacrum
    cy = 0.022 + 0.052 * np.sin(np.clip(t * 1.15, 0, 1.3) * 1.75)
    half = 0.054 * (1 - t) ** 0.8 + 0.006
    slab = np.maximum(np.maximum(x - half, np.abs(y - cy) - (0.017 - 0.011 * t)), np.maximum(z - 0.893 + 0.55 * np.clip(x - 0.020, 0, 1), 0.768 - z)) * 0.75
    d = union(0.010, d, slab)
    return sdf.smax(d, -sdf.ell(q, (0.108, -0.010, 0.840), (0.0265, 0.0265, 0.0265)), 0.003)


# --------------------------------------------------------------------------- shoulders and limbs (one side, x > 0)

def tri_dist(p, a, b, c):
    """Distance to a flat triangle in space."""
    a, b, c = (np.asarray(v, float) for v in (a, b, c))
    n = np.cross(b - a, c - a)
    n /= np.linalg.norm(n)
    inside = np.ones(len(p), bool)
    edges = np.full(len(p), 1e9)
    for u, v in ((a, b), (b, c), (c, a)):
        inside &= ((p - u) @ np.cross(n, v - u)) >= 0
        edges = np.minimum(edges, sdf.seg_dist(p, u, v)[0])
    return np.where(inside, np.abs((p - a) @ n), edges)


def scapula_field(p):
    """The shoulder blade: a thin triangle over ribs 2-7, its long edge thickened, the ridge across it running out into
    the roof over the shoulder, the hooked beak in front."""
    A, B, C = (0.064, 0.083, 1.322), (0.074, 0.094, 1.180), (0.146, 0.034, 1.300)
    d = union(0.006, tri_dist(p, A, B, C) - 0.0030, sdf.cone(p, B, C, 0.0050, 0.0068), sdf.cone(p, A, B, 0.0038, 0.0042),
              sdf.ell(p, (0.150, 0.030, 1.302), (0.009, 0.014, 0.017)))
    d = union(0.005, d, sdf.chain(p, [(0.068, 0.088, 1.296, 0.0040), (0.110, 0.081, 1.318, 0.0050), (0.150, 0.056, 1.334, 0.0062),
                                      (0.174, 0.026, 1.337, 0.0075)], 0.004), tri_dist(p, (0.075, 0.082, 1.298), (0.148, 0.040, 1.310), (0.148, 0.057, 1.336)) - 0.0028)
    return union(0.005, d, sdf.chain(p, [(0.142, 0.032, 1.320, 0.0065), (0.136, 0.008, 1.331, 0.0055), (0.148, -0.008, 1.322, 0.0050)], 0.004))


def humerus_field(p):
    d = union(0.012, sdf.ell(p, (0.171, 0.018, 1.302), (0.022, 0.022, 0.022)), sdf.ell(p, (0.187, 0.012, 1.298), (0.013, 0.015, 0.019)),
              sdf.chain(p, [(0.182, 0.015, 1.285, 0.0150), (0.187, 0.013, 1.225, 0.0105), (0.194, 0.012, 1.12, 0.0098), (0.200, 0.012, 1.035, 0.0108)], 0.01))
    d = union(0.020, d, sdf.cone(p, (0.184, 0.013, 1.013), (0.219, 0.013, 1.014), 0.0085, 0.0075))
    return union(0.004, d, sdf.cone(p, (0.189, 0.007, 1.001), (0.215, 0.005, 1.002), 0.0105, 0.0100))


def bars(*bones, side=(1, 0, 0)):
    out = []
    for pts in bones:
        out.append(sweep(pts, seg=5, side=side))
        fine(pts, side=side)
    return out


def forearm():
    """The two bones of the forearm with the open slit between them, meeting at the elbow and the wrist."""
    return bars([(0.197, 0.027, 1.022, 0.0070), (0.197, 0.022, 1.008, 0.0112), (0.199, 0.014, 0.980, 0.0100), (0.205, 0.011, 0.93, 0.0070),
                 (0.212, 0.008, 0.85, 0.0060), (0.218, 0.006, 0.785, 0.0058), (0.219, 0.005, 0.764, 0.0080)],
                [(0.2145, 0.005, 0.999, 0.0100), (0.215, 0.004, 0.986, 0.0108), (0.2165, 0.003, 0.970, 0.0068), (0.227, 0.001, 0.92, 0.0070),
                 (0.236, 0.000, 0.86, 0.0070), (0.240, 0.001, 0.795, 0.0088), (0.240, 0.002, 0.768, 0.0132), (0.239, 0.002, 0.759, 0.0100)])


WRIST = Vector((0.231, 0.004, 0.768))


def hand():
    """The hand hanging half turned, the thumb forward: the wrist's cobble of small bones, five rays of slim bones
    swollen at every joint, a little curled."""
    c, sn = math.cos(-38 * DEG), math.sin(-38 * DEG)

    def at(u, v, w):                                       # u towards the thumb, v towards the palm (forward), w up
        return WRIST + Vector((u * c + v * sn, u * sn - v * c, w))
    out = [sculpt(lambda p: union(0.003, *[sdf.ell(p, at(*q), r) for q, r in (
        ((0.011, 0.0, -0.006), (0.0100, 0.0095, 0.0100)), ((-0.008, 0.0, -0.007), (0.0105, 0.0095, 0.0095)),
        ((0.015, 0.002, -0.021), (0.0095, 0.0090, 0.0090)), ((0.001, -0.001, -0.021), (0.0095, 0.0090, 0.0100)),
        ((-0.013, 0.001, -0.020), (0.0095, 0.0090, 0.0090)))]), WRIST - Vector((0.05, 0.05, 0.05)), WRIST + Vector((0.05, 0.05, 0.03)), 0.0016, 64)]
    # ray: (u at the wrist, u per metre down, lengths, base radius, curl at each joint in degrees)
    rays = ((0.0135, 0.20, (0.062, 0.038, 0.023, 0.017), 0.0056, (4, 14, 26, 34)),
            (0.0040, 0.05, (0.060, 0.042, 0.027, 0.018), 0.0058, (4, 17, 30, 38)),
            (-0.0055, -0.10, (0.054, 0.039, 0.026, 0.018), 0.0053, (4, 20, 34, 42)),
            (-0.0145, -0.24, (0.050, 0.031, 0.019, 0.016), 0.0048, (4, 22, 36, 44)))
    for u, k, lens, r, curl in rays:
        w, v, pts = -0.024, 0.0, []
        for j, (ln, a) in enumerate(zip(lens, curl)):
            du, dv, dw = k * 0.9, math.sin(a * DEG), -math.cos(a * DEG)
            rj = r * (1.0 - 0.12 * j)
            pts += [(u, v, w, rj), (u + du * ln * 0.5, v + dv * ln * 0.5, w + dw * ln * 0.5, rj * 0.62)]
            u, v, w = u + du * ln, v + dv * ln, w + dw * ln
        pts.append((u, v, w, r * 0.42))
        ray = [(*at(*q[:3]), q[3]) for q in pts]
        out.append(sweep(ray, seg=3, side=at(0, 1, 0) - at(0, 0, 0)))
        fine(ray, side=at(0, 1, 0) - at(0, 0, 0))
    thumb = [(0.018, 0.003, -0.019, 0.0062), (0.033, 0.010, -0.038, 0.0040), (0.046, 0.017, -0.056, 0.0060),
             (0.053, 0.021, -0.070, 0.0038), (0.059, 0.024, -0.084, 0.0052), (0.063, 0.027, -0.107, 0.0026)]
    ray = [(*at(*q[:3]), q[3]) for q in thumb]
    out.append(sweep(ray, seg=3, side=at(0, 1, 0) - at(0, 0, 0)))
    fine(ray, side=at(0, 1, 0) - at(0, 0, 0))
    return out


def femur_field(p):
    d = union(0.010, sdf.cone(p, (0.100, -0.007, 0.842), (0.136, 0.002, 0.812), 0.0125, 0.0140),
              sdf.chain(p, [(0.143, 0.006, 0.826, 0.0150), (0.140, 0.004, 0.785, 0.0160), (0.127, -0.004, 0.70, 0.0128), (0.113, -0.008, 0.60, 0.0125),
                            (0.100, -0.005, 0.51, 0.0140), (0.093, 0.0, 0.462, 0.0190)], 0.012))
    d = union(0.004, d, sdf.ell(p, (0.092, -0.008, 0.844), (0.0228, 0.0228, 0.0228)))
    knee = union(0.006, sdf.ell(p, (0.0715, 0.008, 0.440), (0.0165, 0.027, 0.0220)), sdf.ell(p, (0.1035, 0.008, 0.4405), (0.0165, 0.027, 0.0215)))
    knee = union(0.004, knee, sdf.cone(p, (0.0755, 0.006, 0.4365), (0.0995, 0.006, 0.4365), 0.0175))
    return union(0.014, d, knee)


def tibia_field(p):
    tibia = union(0.012, sdf.ell(p, (0.0725, 0.004, 0.409), (0.0195, 0.023, 0.0135)), sdf.ell(p, (0.1005, 0.004, 0.409), (0.0190, 0.022, 0.0135)),
                  sdf.chain(p, [(0.087, 0.000, 0.392, 0.0190), (0.087, -0.006, 0.355, 0.0145), (0.085, -0.003, 0.27, 0.0115), (0.083, 0.003, 0.17, 0.0100),
                                (0.082, 0.005, 0.105, 0.0125), (0.081, 0.004, 0.083, 0.0165)], 0.010))
    return union(0.006, tibia, sdf.cone(p, (0.066, 0.002, 0.085), (0.0635, 0.000, 0.064), 0.0085, 0.0065))


FIBULA = [(0.1165, 0.018, 0.402, 0.0060), (0.1165, 0.018, 0.391, 0.0098), (0.1165, 0.017, 0.362, 0.0058), (0.1140, 0.016, 0.25, 0.0056),
          (0.1060, 0.011, 0.12, 0.0062), (0.1015, 0.006, 0.074, 0.0090), (0.1005, 0.005, 0.053, 0.0055)]


def foot():
    """The foot turned a little out: the ankle and the heel, the arch, five rays to the toes."""
    ax = Vector((0.083, 0.004, 0))
    c, sn = math.cos(7 * DEG), math.sin(7 * DEG)

    def at(x, y, z):                                       # (x outwards from the ankle, y back)
        return ax + Vector((x * c - y * sn, x * sn + y * c, z))
    f = lambda p: union(0.006, sdf.ell(p, at(0, -0.006, 0.054), (0.0170, 0.0270, 0.0150)),
                        sdf.chain(p, [(*at(0.003, 0.000, 0.034), 0.0140), (*at(0.004, 0.040, 0.0225), 0.0180), (*at(0.003, 0.050, 0.020), 0.0175)], 0.006),
                        sdf.ell(p, at(-0.006, -0.040, 0.044), (0.0170, 0.0150, 0.0125)), sdf.ell(p, at(0.016, -0.036, 0.029), (0.0130, 0.0200, 0.0115)),
                        sdf.ell(p, at(-0.008, -0.058, 0.040), (0.0175, 0.0110, 0.0110)))
    out = [sculpt(f, ax + Vector((-0.06, -0.11, 0.0)), ax + Vector((0.07, 0.10, 0.09)), 0.0024, 130)]
    #        x at the arch, z, x at the ball, y at the ball, the toe's length, thickness
    for x0, z0, x1, y1, toe, r in ((-0.016, 0.037, -0.026, -0.128, 0.050, 0.0094), (-0.007, 0.039, -0.009, -0.132, 0.046, 0.0064),
                                   (0.002, 0.036, 0.005, -0.126, 0.041, 0.0060), (0.011, 0.031, 0.018, -0.117, 0.036, 0.0058),
                                   (0.020, 0.025, 0.030, -0.105, 0.030, 0.0058)):
        y0 = -0.058 if x0 < 0.005 else -0.048
        zb = r + 0.0010
        pts = [(x0, y0, z0, r), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + zb) / 2 + 0.004, r * 0.60), (x1, y1, zb + 0.001, r * 1.05),
               (x1 * 1.02, y1 - toe * 0.33, zb + 0.004, r * 0.62), (x1 * 1.02, y1 - toe * 0.60, zb, r * 0.84), (x1, y1 - toe, zb - r * 0.42, r * 0.5)]
        ray = [(*at(*q[:3]), q[3]) for q in pts]
        out.append(sweep(ray, seg=4))
        fine(ray)
    return out


def limbs():
    """One side's shoulder blade, collar bone, arm and leg; the other side is their mirror image."""
    whole = {id(d) for d in DENSE}                         # (the trunk's fine shapes are both halves already)
    out = [sculpt(scapula_field, (0.045, -0.03, 1.16), (0.195, 0.115, 1.365), 0.0018, 170)]
    out += bars([(0.014, -0.066, 1.316, 0.0080), (0.045, -0.072, 1.325, 0.0062), (0.085, -0.050, 1.331, 0.0056),
                 (0.125, -0.008, 1.335, 0.0056), (0.150, 0.010, 1.339, 0.0062), (0.161, 0.015, 1.339, 0.0045)], side=(0, 0, 1)) + bars(FIBULA)
    out += [sliced(humerus_field, [(0.172, 0.018, 1.321), (0.174, 0.017, 1.314), (0.176, 0.016, 1.298), (0.179, 0.015, 1.280), (0.1845, 0.0142, 1.255),
                                   (0.189, 0.0127, 1.19), (0.194, 0.012, 1.12), (0.200, 0.012, 1.045), (0.2005, 0.012, 1.022), (0.2015, 0.010, 1.010),
                                   (0.202, 0.008, 0.997), (0.202, 0.007, 0.9925)], 7),
            sliced(femur_field, [(0.092, -0.008, 0.8655), (0.093, -0.008, 0.860), (0.107, -0.005, 0.846), (0.118, -0.003, 0.832), (0.130, 0.001, 0.813),
                                 (0.138, 0.004, 0.785), (0.127, -0.004, 0.70), (0.113, -0.008, 0.60), (0.101, -0.005, 0.515), (0.094, 0.0, 0.472),
                                 (0.0885, 0.006, 0.448), (0.0880, 0.008, 0.430), (0.0875, 0.007, 0.4200)], 8),
            sliced(tibia_field, [(0.0865, 0.004, 0.4205), (0.0865, 0.004, 0.413), (0.0865, 0.002, 0.398), (0.087, -0.002, 0.375), (0.087, -0.005, 0.345),
                                 (0.085, -0.003, 0.26), (0.083, 0.003, 0.17), (0.082, 0.005, 0.105), (0.079, 0.004, 0.083), (0.077, 0.004, 0.068)], 7),
            s.place(s.lathe([(0.0, -0.011), (0.0135, -0.007), (0.0185, 0.001), (0.0110, 0.009), (0.0, 0.011)], seg=7, axis="Y"), (0.0865, -0.0245, 0.440), scale=(1, 1, 1.1))]
    out += forearm() + hand() + foot()
    both = []
    for b in out:
        both += s.mirror_x(b)
    for d in DENSE[:]:
        if id(d) not in whole:
            DENSE.append(s.mirror_x(d, keep=False)[0])
    return both


# --------------------------------------------------------------------------- the skeleton on its stand

def model_anatomy_skeleton():
    """Orthopaedist's teaching skeleton: bones of a 1.65 m person hung in a five-star stand, 0.6 x 0.6, 1.81 high.

    The real thing: a cast PVC skeleton, matt ivory, every joint wired; an eyelet screwed into the crown hangs on the hook
    of a swan-necked steel pole that rises behind the back from a five-armed steel base on 50 mm castors. The rib
    cartilages are a paler, softer plastic.

    What reads at 3-5 m: the round skull with two dark sockets and a jaw, the cage of open ribs, the bowl of the
    pelvis, the long bones with their knuckled ends, a thin bright pole over it, the dark castors.

    No free top: nothing lies on it."""
    DENSE.clear()
    P = parts("TrimCartilage", "TrimTeeth", "AccentPole", "AccentBase", "AccentCastor", "AccentHook")
    body = [sculpt(skull_field, (-0.09, -0.11, 1.42), (0.09, 0.12, 1.625), 0.0022, 1050, True,
                   keep=lambda p: 0.42 * sdf.win(p[:, 1], -1, -0.035, 0.02) * sdf.win(p[:, 2], 1.43, 1.54, 0.015)),
            sculpt(jaw_field, (-0.07, -0.10, 1.385), (0.07, 0.02, 1.50), 0.0018, 320, True),
            sculpt(pelvis_field, (-0.16, -0.10, 0.74), (0.16, 0.11, 0.97), 0.0020, 620, True)]
    add(P, "TrimTeeth", *teeth())
    ribs, gristle = ribcage()
    body += spine() + ribs + limbs()
    add(P, "TrimCartilage", *gristle)
    lift = 0.088
    for b in body + P["TrimTeeth"] + P["TrimCartilage"] + DENSE:
        s.place(b, (0, 0, lift))
    # ---- the stand: hub and pole behind the back, the swan neck over the crown
    py, top = 0.135, 1.61 + lift
    hy = 0.012                                             # over the crown
    r = (py - hy) / 2
    zc = 1.812 - 0.0105 - r
    neck = [(0, py - r + r * math.cos(a * DEG), zc + r * math.sin(a * DEG)) for a in (0, 36, 72, 108, 144, 180)]
    add(P, "AccentPole", sweep([(0, py, 0.07, 0.0105), (0, py, 0.93, 0.0105)] + [(*p, 0.0105) for p in neck] + [(0, hy, zc - 0.012, 0.0105)],
                               seg=8, side=(1, 0, 0)))
    add(P, "AccentHook", s.lathe([(0.0, 0.915), (0.0165, 0.915), (0.0165, 0.955), (0.0, 0.955)], seg=8, loc=(0, py, 0)),
        sweep([(0, hy, zc - 0.008, 0.0032), (0, hy, top + 0.026, 0.0032), (0, hy + 0.008, top + 0.013, 0.0032), (0, hy, top + 0.0075, 0.0032),
               (0, hy - 0.008, top + 0.013, 0.0032), (0, hy - 0.0085, top + 0.020, 0.0032)], seg=4, side=(1, 0, 0)))
    eye = revolve([(0.0055, -0.0015), (0.0085, -0.0015), (0.0085, 0.0015), (0.0055, 0.0015)], seg=8)
    add(P, "AccentHook", s.place(eye, (0, hy, top + 0.006), (90 * DEG, 0, 0)), rod((0, hy, top - 0.012), (0, hy, top + 0.0005), 0.0032, seg=6))
    # ---- the base: a turned hub and five flat arms running down to the castors
    add(P, "AccentBase", s.lathe([(0.0, 0.052), (0.034, 0.052), (0.036, 0.082), (0.0165, 0.098), (0.0165, 0.135), (0.0, 0.135)],
                                 seg=10, loc=(0, py, 0)))
    R = 0.275
    for k in range(5):
        a = (-90 + 72 * k) * DEG
        dx, dy = math.cos(a), math.sin(a)
        at = lambda d, z: (dx * d, py + dy * d, z)
        add(P, "AccentBase", sweep([(*at(0.022, 0.071), 0.0150, 0.0110), (*at(0.15, 0.069), 0.0130, 0.0085), (*at(R, 0.063), 0.0110, 0.0065),
                                    (*at(R + 0.014, 0.061), 0.0070, 0.0050)], seg=4))
        t = Vector((-dy, dx, 0))
        w = Vector(at(R + 0.0, 0.024)) + t * 0.012
        n = Vector((dx, dy, 0))                            # (each wheel trails sideways: they never line up)
        add(P, "AccentCastor", rod(tuple(w - n * 0.010), tuple(w + n * 0.010), 0.024, seg=10))
        add(P, "AccentCastor", rod(at(R, 0.036), at(R, 0.066), 0.0085, seg=4),
            s.rbox((0.030, 0.034, 0.016), tuple(w - t * 0.004 + Vector((0, 0, 0.017))), r=0.0, rot=(0, 0, a)))
    centre = centre_footprint({**P, "Body": body}, DENSE)
    # the bones are one soft-shaded cast: made here with their own crease angle (export() makes the rest)
    cast = s.part("Body", body, sharp_angle=130.0)
    whole = bmesh.new()
    whole.from_mesh(cast.data)
    build.orient(whole)                                    # (part()'s recalculation turns a few faces of the thin plates in)
    whole.to_mesh(cast.data)
    whole.free()
    row = s.part("TrimTeeth", P.pop("TrimTeeth"), sharp_angle=130.0)
    creased = bmesh.new()
    creased.from_mesh(row.data)
    for e in creased.edges:                                # (a crease in every groove, the crowns round)
        ends = [Vector((v.co.x - centre[0], v.co.y - TEETH_Y - centre[1], 0)) for v in e.verts]
        reach = [math.hypot(v.x, v.y / 1.30) / 0.0268 for v in ends]
        e.smooth = not (max(reach) < 0.95 and min(reach) > 0.8)
    creased.to_mesh(row.data)
    creased.free()
    s.part("TrimCartilage", P.pop("TrimCartilage"), sharp_angle=130.0)
    s.part("AccentPole", P.pop("AccentPole"), sharp_angle=80.0)
    shapebake.detail("anatomy_skeleton", DENSE, waves=0.0, wavy=())
    return export("anatomy_skeleton", P, soft=("AccentCastor", "AccentHook", "AccentBase"))


# --------------------------------------------------------------------------- the plaster trolley

def splash(x, y, z, r, seed, seg=9):
    """A dried splash of plaster on a flat top: a low uneven pat, thin at its edge."""
    rnd = np.random.default_rng(seed)
    bm = bmesh.new()
    k = 0.72 + 0.5 * rnd.random(seg)
    low = [bm.verts.new((x + r * k[j] * math.cos(2 * math.pi * j / seg), y + r * k[j] * math.sin(2 * math.pi * j / seg), z - 0.002)) for j in range(seg)]
    top = [bm.verts.new((x + r * k[j] * 0.62 * math.cos(2 * math.pi * j / seg), y + r * k[j] * 0.62 * math.sin(2 * math.pi * j / seg), z + 0.0028)) for j in range(seg)]
    for j in range(seg):
        bm.faces.new((low[j], low[(j + 1) % seg], top[(j + 1) % seg], top[j]))
    bm.faces.new(top)
    bm.faces.new(low[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def run_down(x, y, z, length, w, out=(0, -1)):
    """A run of plaster dried on an upright face whose outside looks along `out`: a tongue with a fat drop at its foot."""
    n = Vector((*out, 0))
    pts = [(x, y, z, w * 0.75, 0.0030), (x + w * 0.1, y, z - length * 0.55, w * 0.42, 0.0026), (x, y, z - length * 0.88, w * 0.62, 0.0046),
           (x, y, z - length, w * 0.25, 0.0020)]
    return sweep(pts, seg=5, side=n)


def tray_rim(x0, x1, y0, y1, z, h, t=0.012):
    """The turned-up edge round a pressed tray: four rolled bars, mitred by overlap."""
    out = [s.rbox((x1 - x0, t, h), ((x0 + x1) / 2, y, z + h / 2), r=0.004, seg=1) for y in (y0 + t / 2, y1 - t / 2)]
    return out + [s.rbox((t - 0.001, y1 - y0 - t, h - 0.0015), (x, (y0 + y1) / 2, z + h / 2), r=0.004, seg=1) for x in (x0 + t / 2, x1 - t / 2)]


def model_plaster_trolley():
    """The plaster room's trolley 0.80 x 0.50, its top at 0.88, the bandage rack to 1.14.

    The real thing: a welded frame of 25 mm stainless tube on four 100 mm castors (two braked), two pressed stainless
    trays with turned-up edges, a push handle at the -X end; a deep round basin 0.32 across dropped into the top tray, its
    rolled lip standing on it, a skin of set plaster in its bottom and dried white runs down its lip and the
    tray's front, splashes on both trays; at the back of the other half a rack of two steel end plates and two rods, six plaster bandages 10 cm wide
    threaded on them; at the +X end a hook rail with an oscillating cast cutter hung by its handle loop and a foam-padded
    aluminium arm splint.

    What reads at 3-5 m: the round basin with its white crust, the rack of fat white rolls, the round saw blade at the end.

    Free tops (the exported model's frame, Blender axes): the top tray in front of the rack, x 0.07..0.28, y -0.19..0.05
    at 0.88; the lower tray, x -0.33..0.29, y -0.20..0.21 at 0.30."""
    P = parts("Body", "AccentFrame", "AccentCastor", "AccentBrake", "AccentBasin", "AccentRack", "TrimPlaster", "TrimBandage", "TrimCore",
              "AccentCutter", "AccentCutterGrip", "AccentBlade", "AccentCable", "AccentSplint", "TrimSplintPad", "AccentGrip")
    X, Y, top = 0.330, 0.225, 0.88
    lx, ly = X - 0.018, Y - 0.018
    # ---- the frame: four legs, castors, the end rails, the push handle
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * lx, sy * ly
            add(P, "AccentFrame", rod((x, y, 0.118), (x, y, top - 0.012), 0.0125, seg=8))
            wy = y - sy * 0.022                            # (the wheels trail inwards, under the trays)
            add(P, "AccentCastor", rod((x - 0.013, wy, 0.05), (x + 0.013, wy, 0.05), 0.05, seg=14))
            add(P, "AccentFrame", s.rbox((0.040, 0.050, 0.014), (x, y - sy * 0.008, 0.110), r=0.0),
                *[s.rbox((0.0035, 0.034, 0.070), (x + k * 0.0185, y - sy * 0.017, 0.075), r=0.0) for k in (-1, 1)],
                rod((x - 0.022, wy, 0.05), (x + 0.022, wy, 0.05), 0.0075, seg=4))
            if sy < 0:
                add(P, "AccentBrake", s.rbox((0.026, 0.040, 0.010), (x, y - 0.026, 0.098), r=0.0, rot=(-14 * DEG, 0, 0)))
    for sx in (-1, 1):
        add(P, "AccentFrame", rod((sx * lx, -ly, 0.60), (sx * lx, ly, 0.60), 0.008, seg=8))
    hx = -lx - 0.050
    add(P, "AccentFrame", s.tube([(-lx, -0.15, 0.82), (hx + 0.02, -0.15, 0.835), (hx, -0.13, 0.84), (hx, 0.13, 0.84), (hx + 0.02, 0.15, 0.835), (-lx, 0.15, 0.82)],
                                 0.011, res=1, segments_per=2))
    add(P, "AccentFrame", *[rod((-lx, -ly, 0.82), (-lx, ly, 0.82), 0.008, seg=8)])
    add(P, "AccentGrip", rod((hx, -0.105, 0.84), (hx, 0.105, 0.84), 0.0145, seg=10))
    # ---- the two trays; the basin's hole cut through the top one
    bx, by, br = -0.145, 0.0, 0.158
    plate = s.rbox((2 * X - 0.004, 2 * Y - 0.004, 0.016), (0, 0, top - 0.008), r=0.0)
    plate = s.boolean(plate, s.rcyl(br - 0.006, 0.1, (bx, by, top), seg=24, r=0.0), "DIFFERENCE")
    add(P, "Body", plate, *tray_rim(-X, X, -Y, Y, top - 0.010, 0.030))
    add(P, "Body", s.rbox((2 * X - 0.008, 2 * Y - 0.008, 0.014), (0, 0, 0.293), r=0.0), *tray_rim(-X + 0.002, X - 0.002, -Y + 0.002, Y - 0.002, 0.288, 0.042))
    # ---- the basin: a spun bowl with a wall and a rolled lip, set plaster in its foot
    prof = [(0.0, top - 0.150), (0.090, top - 0.149), (0.128, top - 0.132), (0.146, top - 0.095), (0.154, top + 0.004), (0.170, top + 0.004),
            (0.172, top + 0.012), (0.158, top + 0.015), (0.1475, top + 0.004), (0.1395, top - 0.093), (0.122, top - 0.128), (0.0, top - 0.145)]
    add(P, "AccentBasin", s.lathe(prof, seg=22, loc=(bx, by, 0)))
    add(P, "TrimPlaster", s.lathe([(0.0, top - 0.147), (0.120, top - 0.134), (0.1375, top - 0.108), (0.126, top - 0.107), (0.0, top - 0.114)],
                                  seg=14, loc=(bx, by, 0)))
    # crust on the lip, runs inside the bowl, down the tray's front and down a leg, splashes on the steel
    for a0, a1, wide in ((-138, -55, 0.015), (15, 66, 0.012)):
        arc = [(bx + 0.168 * math.cos(a * DEG), by + 0.168 * math.sin(a * DEG), top + 0.011, wide * f, 0.0062) for a, f in
               zip(np.linspace(a0, a1, 6), (0.45, 1.0, 0.75, 1.1, 0.9, 0.4))]
        add(P, "TrimPlaster", sweep(arc, seg=4))
    for a, ln in ((-100, 0.075), (-72, 0.045), (62, 0.070), (150, 0.050)):
        c, sn = math.cos(a * DEG), math.sin(a * DEG)
        run = [(0.1505, 0.010, 0.010), (0.1455, -ln * 0.55, 0.0055), (0.1455 - 0.082 * ln, -ln * 0.88, 0.0080), (0.1450 - 0.082 * ln, -ln, 0.0030)]
        add(P, "TrimPlaster", sweep([(bx + r * c, by + r * sn, top + dz, w, 0.0035) for r, dz, w in run], seg=4, side=(-c, -sn, 0)))
    for x, ln, w in ((-0.215, 0.034, 0.012), (-0.172, 0.024, 0.008), (-0.085, 0.031, 0.011)):
        add(P, "TrimPlaster", run_down(x, -Y, top + 0.017, ln, w))
    add(P, "TrimPlaster", splash(0.005, -0.165, top, 0.026, 3), splash(0.062, -0.185, top, 0.011, 4, 7), splash(-0.290, -0.180, top, 0.018, 5),
        splash(-0.20, -0.08, 0.300, 0.036, 6), splash(-0.13, -0.13, 0.300, 0.014, 7, 7))
    # ---- the rack: two end plates on the tray, two rods of four bandages each
    rx0, rx1, ry = 0.020, 0.310, 0.130
    for x in (rx0, rx1):
        side = prism([(ry - 0.056, top - 0.003), (ry + 0.010, top - 0.003), (ry + 0.044, 1.118), (ry + 0.040, 1.132), (ry + 0.028, 1.140),
                      (ry + 0.012, 1.138), (ry + 0.002, 1.126)], "X", x - 0.0025, x + 0.0025)
        add(P, "AccentRack", side, s.rbox((0.026, 0.066, 0.004), (x + (0.011 if x == rx0 else -0.011), ry - 0.023, top + 0.001), r=0.0))
    n, pitch = 3, 0.0940
    for z, y in ((0.968, ry - 0.0135), (1.096, ry + 0.019)):
        add(P, "AccentRack", rod((rx0 - 0.012, y, z), (rx1 + 0.012, y, z), 0.0055, seg=6))
        for k in range(n):
            x = (rx0 + rx1) / 2 + (k - (n - 1) / 2) * pitch
            r = (0.047, 0.043, 0.046)[(k + (z > 1)) % 3]
            # a roll: soft edges, its cut end wound round a plastic core
            add(P, "TrimBandage", s.lathe([(0.0, -0.041), (r - 0.007, -0.0435), (r, -0.038), (r, 0.038), (r - 0.007, 0.0435), (0.0, 0.041)], seg=10, axis="X", loc=(x, y, z)),
                # the tail of the roll lying on it
                s.rbox((0.078, 0.024, 0.0022), (x, y - r * 0.695, z - r * 0.695), r=0.0, rot=(135 * DEG, 0, 0)))
            add(P, "TrimCore", rod((x - 0.0465, y, z), (x + 0.0465, y, z), 0.0130, seg=6))
    # ---- the hook rail at the +X end with the cutter and the splint
    ex = X + 0.022
    add(P, "AccentRack", rod((ex, -0.185, 0.80), (ex, 0.185, 0.80), 0.006, seg=8),
        *[rod((lx, y, 0.80), (ex, y, 0.80), 0.006, seg=6) for y in (-0.165, 0.165)], rod((lx, -ly, 0.80), (lx, ly, 0.80), 0.006, seg=6))
    cy = -0.095

    def hook(y):
        return sweep([(ex - 0.008, y, 0.800, 0.0032), (ex, y, 0.809, 0.0032), (ex + 0.009, y, 0.800, 0.0032), (ex + 0.011, y, 0.770, 0.0032),
                      (ex + 0.020, y, 0.758, 0.0032), (ex + 0.030, y, 0.764, 0.0032), (ex + 0.031, y, 0.776, 0.0032)], seg=4, side=(0, 1, 0))
    # the cast cutter: hung by its end loop, a grey grip, a pale gear head, the round toothed blade standing off it
    ux = ex + 0.022
    add(P, "AccentRack", hook(cy), hook(0.105))
    add(P, "AccentCutter", s.place(revolve([(0.0095, -0.003), (0.0145, -0.003), (0.0145, 0.003), (0.0095, 0.003)], seg=7), (ux, cy, 0.7495), (90 * DEG, 0, 0)))
    add(P, "AccentCutterGrip", s.loft([(0.575, 0.0220, 0.0220), (0.600, 0.0245, 0.0245), (0.650, 0.0225, 0.0225), (0.700, 0.0245, 0.0245), (0.722, 0.0235, 0.0235),
                                       (0.734, 0.0150, 0.0150)], seg=12, loc=(ux, cy, 0)))
    add(P, "AccentCutter", s.loft([(0.508, 0.0160, 0.0180, 3.0), (0.516, 0.0205, 0.0230, 3.0), (0.555, 0.0225, 0.0245, 2.6), (0.580, 0.0235, 0.0235, 2.0)], seg=12, loc=(ux, cy, 0)),
        rod((ux, cy, 0.731), (ux, cy, 0.7385), 0.0125, seg=10),
        s.rbox((0.014, 0.010, 0.030), (ux + 0.021, cy, 0.655), r=0.003, seg=1))
    teeth_n = 11
    disc = [(cy + (0.034 if j % 2 else 0.0305) * math.sin(math.pi * j / teeth_n), 0.505 + (0.034 if j % 2 else 0.0305) * math.cos(math.pi * j / teeth_n)) for j in range(2 * teeth_n)]
    add(P, "AccentBlade", prism(disc, "X", ux + 0.0215, ux + 0.0232), rod((ux + 0.010, cy, 0.522), (ux + 0.0275, cy, 0.522), 0.0085, seg=8))
    add(P, "AccentCable", s.tube([(ux - 0.012, cy, 0.735), (ux - 0.020, cy + 0.030, 0.742), (ux - 0.014, cy + 0.060, 0.690), (ux - 0.014, cy + 0.066, 0.570), (ux - 0.014, cy + 0.090, 0.520),
                                  (ux - 0.014, cy + 0.112, 0.570), (ux - 0.014, cy + 0.098, 0.700), (ex, cy + 0.090, 0.797)], 0.0035, res=0, segments_per=2))
    # the splint: a padded aluminium trough, its hole over the other hook
    sy0, w = 0.105, 0.040
    for part_, off, tk, zlo, zhi in (("AccentSplint", 0.0, 0.0022, 0.405, 0.775), ("TrimSplintPad", 0.0045, 0.0075, 0.412, 0.752)):
        bend = lambda z: 0.030 * max(0.0, (0.47 - z) / 0.065) ** 2      # (the hand's end curls out)
        add(P, part_, *[sweep([(ux + 0.0035 + off + bend(z) + 0.010 * (abs(k) == 1), sy0 + k * w * 0.62, z, tk, w * 0.34) for z in (zhi, 0.47, 0.44, zlo)],
                              seg=4, side=(0.28 * k, 1, 0)) for k in (-1, 0, 1)])
    extra = shapebake.rivets([(x, -Y - 0.0004, top + 0.004) for x in (-0.33, 0.33)], "-Y", r=0.005, h=0.0012)
    centre_footprint(P, extra)
    shapebake.detail("plaster_trolley", extra, waves=0.0002, wavy=("Body",))
    # (round bars of 6-10 sides: smooth round, their ends still sharp)
    return export("plaster_trolley", P, soft=[n for n in P if n not in ("Body", "AccentBrake", "AccentBlade")])


# --------------------------------------------------------------------------- the wall bars

def model_wall_bars():
    """The physiotherapist's wall bars, two bays 1.60 wide, 2.40 high, 0.18 deep; the back flat at the wall (Blender +Y).

    The real thing: three lacquered beech posts 40 x 100 mm, their edges rounded, screwed to the wall by steel angles at
    head and foot; fourteen oval beech rungs 40 x 30 mm let through them every 15 cm; the top rung stands 9 cm further out
    on shaped post heads, for hanging. An exercise mat of blue closed-cell foam, 30 mm thick, hangs doubled over the
    tenth rung of the right-hand bay.

    What reads at 3-5 m: the ladder of pale rungs between three posts, the top one standing out, the blue mat.

    No free top (nothing lies on a rung)."""
    P = parts("Body", "TrimRung", "AccentBracket", "AccentScrew", "AccentMat")
    yb, W, H, tk = 0.10, 0.80, 2.40, 0.042
    post_f = 0.0                                           # the posts' front edge
    xs = (-W + tk / 2, 0.0, W - tk / 2)
    for x in xs:
        # a post with its head swept forward to carry the top rung
        side = [(yb, 0.0), (yb, H), (-0.040, H), (-0.066, H - 0.014), (-0.080, H - 0.045), (-0.080, H - 0.092), (-0.066, H - 0.125), (-0.034, H - 0.165),
                (-0.010, H - 0.215), (post_f, H - 0.27), (post_f, 0.0)]
        add(P, "Body", prism(side, "X", x - tk / 2, x + tk / 2, bevel=0.005, seg=2))
    pitch, z0 = 0.157, 0.155
    rungs = [(z0 + pitch * k, 0.040) for k in range(13)] + [(H - 0.068, -0.040)]

    def rung(y, z):
        ends = W - 0.004
        rr = [(-ends, 0.0165, 0.0120), (-ends + 0.005, 0.0205, 0.0155), (ends - 0.005, 0.0205, 0.0155), (ends, 0.0165, 0.0120)]
        b = s.loft([(t, b_, a_, 2.0) for t, a_, b_ in rr], seg=12, axis="X")
        return s.place(b, (0, y, z))
    add(P, "TrimRung", *[rung(y, z) for z, y in rungs])
    # ---- the angles: one leaf on the post's side, one on the wall, a screw head in each
    for x in xs:
        for z in (0.39, 1.175, 2.185):
            for sd in ((1,) if x < -0.1 else (-1,) if x > 0.1 else (-1, 1)):
                fx = x + sd * tk / 2
                add(P, "AccentBracket", s.rbox((0.005, 0.052, 0.050), (fx + sd * 0.0015, yb - 0.026, z), r=0.0),
                    s.rbox((0.050, 0.005, 0.050), (fx + sd * 0.0245, yb - 0.0025, z), r=0.0))
                add(P, "AccentScrew", rod((fx + sd * 0.003, yb - 0.034, z), (fx + sd * 0.0070, yb - 0.034, z), 0.0065, seg=6),
                    rod((fx + sd * 0.031, yb - 0.004, z), (fx + sd * 0.031, yb - 0.0085, z), 0.0065, seg=6))
    # ---- the mat: a thick sheet over rung 8, its front flap longer than the back one, both hanging by their weight
    zr, yr, th = z0 + pitch * 9, 0.040, 0.030
    ri = 0.0185                                            # its inside over the rung
    line = [(yr + ri + 0.003, zr - 0.62), (yr + ri + 0.004, zr - 0.32), (yr + ri + 0.002, zr - 0.05)]
    line += [(yr + ri * math.cos(a * DEG), zr + 0.004 + (ri + 0.0) * math.sin(a * DEG)) for a in (0, 36, 72, 108, 144, 180)]
    line += [(yr - ri - 0.007, zr - 0.06), (yr - ri - 0.012, zr - 0.22), (yr - ri - 0.010, zr - 0.48), (yr - ri - 0.006, zr - 0.78)]
    P2 = [Vector((0, y, z)) for y, z in line]
    nrm = []
    for i in range(len(P2)):
        d = (P2[min(i + 1, len(P2) - 1)] - P2[max(i - 1, 0)]).normalized()
        nrm.append(Vector((0, d.z, -d.y)))
    xm, half, cols = 0.392, 0.29, 6
    bm = bmesh.new()
    grid = []
    for face, off in ((0, 0.0), (1, th)):
        rows = []
        for i, (p, n) in enumerate(zip(P2, nrm)):
            row = []
            for c in range(cols + 1):
                u = -1 + 2 * c / cols
                hang = 0.0
                if i < 3 or i > 8:                          # the flaps' corners curl and wave a little
                    f = (3 - i) / 3 if i < 3 else (i - 8) / 4
                    hang = (0.010 * u * u - 0.004 * math.cos(3.1 * u + 0.6)) * f * (1 if i > 8 else 0.15)
                q = p + n * off + Vector((xm + u * half, -hang if i > 8 else hang, 0.0))
                if i in (0, len(P2) - 1):
                    q.z += 0.006 * u
                row.append(bm.verts.new(q))
            rows.append(row)
        grid.append(rows)
    A, B = grid
    m = len(P2)
    for i in range(m - 1):
        for c in range(cols):
            bm.faces.new((A[i][c], A[i][c + 1], A[i + 1][c + 1], A[i + 1][c]))
            bm.faces.new((B[i][c], B[i + 1][c], B[i + 1][c + 1], B[i][c + 1]))
        for c in (0, cols):
            bm.faces.new((A[i][c], A[i + 1][c], B[i + 1][c], B[i][c]))
    for i in (0, m - 1):
        for c in range(cols):
            bm.faces.new((A[i][c], A[i][c + 1], B[i][c + 1], B[i][c]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    s.bevel_edges(bm, 0.006, 2, angle=60)
    add(P, "AccentMat", bm)
    centre_footprint(P, [])
    shapebake.detail("wall_bars", [], waves=0.0, wavy=())
    return export("wall_bars", P, soft=("AccentMat", "AccentScrew"))


MODELS = {
    "anatomy_skeleton": model_anatomy_skeleton,
    "plaster_trolley": model_plaster_trolley,
    "wall_bars": model_wall_bars,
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
