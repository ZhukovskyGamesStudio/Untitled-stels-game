"""A trial of real cloth for the people's clothes: a garment cut as tubes of single-layer cloth round the body (a body
and two sleeves, each a grid let out from the body by an ease), then hung on the body by Blender's cloth simulation
(gravity, collision with the body, the neck's and the sleeves' top rings pinned) — the way garments are made for games
(patterns → simulation → detail → bake), instead of a body's distance field let out by an offset.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_cloth_trial.py -- <out.png> [who] [frames]

Each element in its own colour: the skin, the garment's body, its sleeves — what lies on what shows at once.
"""
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0])
WHO = argv[1] if len(argv) > 1 else "backend"
FRAMES = int(argv[2]) if len(argv) > 2 else 60
from humanlib import arm as A, sdf, trunk, view  # noqa: E402
from humanlib.body import Build, J  # noqa: E402

BUILDS = {
    "backend": Build(shoulders=0.97, chest=0.95, waist=0.93, limbs=0.92),
    "qa": Build(shoulders=0.88, chest=0.88, waist=0.80, hips=1.10, limbs=0.86, neck=0.84, bust=0.008, soft=0.6),
    "sysadmin": Build(shoulders=1.08, chest=1.10, waist=1.28, belly=0.065, hips=1.10, limbs=1.14, neck=1.12, soft=0.7),
    "designer": Build(shoulders=0.87, chest=0.86, waist=0.76, hips=1.05, limbs=0.80, neck=0.82, bust=0.006, soft=0.5),
}
b = BUILDS[WHO]
bpy.ops.wm.read_factory_settings(use_empty=True)
t0 = time.time()


def body_f(p):
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    d = trunk.body(q, b)
    d = sdf.smax(d, 0.70 - q[..., 2], 0.01)
    return sdf.smax(d, q[..., 2] - 1.62, 0.01)


def trunk_f(p):
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    return np.minimum(trunk.trunk(q, b), trunk.neck(q, b))


S = np.array((J["shoulder"][0] * b.shoulders, J["shoulder"][1], J["shoulder"][2]))
E, W = J["elbow"], J["wrist"]


def arm_f(p):
    return A.sleeve(np.array(p, float), girth=b.limbs, shoulder=S, broad=b.shoulders)


def out_to(field, origin, way, ease, far=0.45):
    """Along rays from `origin` (n×3) by `way` (n×3, unit): where the field reaches `ease` coming in from outside."""
    lo, hi = np.zeros(len(origin)), np.full(len(origin), far)
    for _ in range(26):
        mid = (lo + hi) / 2
        inside = field(origin + way * mid[:, None]) < ease
        lo, hi = np.where(inside, mid, lo), np.where(inside, hi, mid)
    return origin + way * hi[:, None]


def tube(name, rings, colour, pin_rings=(0,), closed=True):
    """A grid of cloth: rings (each n×3) joined into quads; the vertices of `pin_rings` are pinned."""
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in ring] for ring in rings]
    n = len(rings[0])
    for i in range(len(rings) - 1):
        for k in range(n if closed else n - 1):
            bm.faces.new((vs[i][k], vs[i][(k + 1) % n], vs[i + 1][(k + 1) % n], vs[i + 1][k]))
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.color = colour
    pin = ob.vertex_groups.new(name="pin")
    for r in pin_rings:
        pin.add([r % len(rings) * n + k for k in range(n)], 1.0, "REPLACE")
    for poly in me.polygons:
        poly.use_smooth = True
    return ob


# ---- the body (what the cloth lies on)
body = sdf.mesh("body", body_f, (0.0, -0.24, 0.68), (0.62, 0.24, 1.64), 0.006, mirror=True)
sdf.keep_biggest(body)
body.color = (0.86, 0.66, 0.54, 1)
col = body.modifiers.new("Collision", "COLLISION")
body.collision.thickness_outer = 0.004
body.collision.cloth_friction = 12.0

# ---- the garment's body: rings round the trunk from the neck down to under the belt, 3.5 cm of ease
n = 72
ang = np.linspace(0, 2 * math.pi, n, endpoint=False)
rings = []
for z in np.linspace(1.515, 0.93, 58):
    origin = np.tile((0.0, 0.01, z), (n, 1))
    way = np.stack([np.cos(ang), np.sin(ang), np.zeros(n)], 1)
    ease = 0.012 + 0.026 * min(1.0, (1.515 - z) / 0.12)             # close at the neck, loose below the shoulders
    rings.append(out_to(trunk_f, origin, way, ease))
shirt = tube("garment", rings, (0.20, 0.42, 0.80, 1))

# ---- the sleeves: rings round each arm from the shoulder's point to the wrist, 2.5 cm of ease
sleeves = []
for sgn, name in ((1.0, "sleeve.L"), (-1.0, "sleeve.R")):
    m = 40
    a2 = np.linspace(0, 2 * math.pi, m, endpoint=False)
    rs = []
    chain = [(S + (E - S) * t) for t in np.linspace(-0.06, 1.0, 22)] + [(E + (W - E) * t) for t in np.linspace(0.05, 0.97, 20)]
    for k, c in enumerate(chain):
        axis = (E - S) if k < 22 else (W - E)
        axis = axis / np.linalg.norm(axis)
        u = np.cross(axis, (0.0, 1.0, 0.0))
        u /= np.linalg.norm(u)
        v = np.cross(axis, u)
        way = np.cos(a2)[:, None] * u + np.sin(a2)[:, None] * v
        ring = out_to(arm_f, np.tile(c, (m, 1)), way, 0.026 if k > 1 else 0.034, far=0.2)
        ring[:, 0] *= sgn
        rs.append(ring if sgn > 0 else ring[::-1])
    sleeves.append(tube(name, rs, (0.95, 0.55, 0.15, 1)))

# ---- hang it: cloth with gravity on the body
for ob in [shirt] + sleeves:
    cm = ob.modifiers.new("Cloth", "CLOTH")
    cs = cm.settings
    cs.quality = 10
    cs.mass = 0.25
    cs.tension_stiffness = cs.compression_stiffness = 12.0
    cs.shear_stiffness = 4.0
    cs.bending_stiffness = 0.35
    cs.tension_damping = cs.compression_damping = 6.0
    cs.vertex_group_mass = "pin"
    cc = cm.collision_settings
    cc.use_collision = True
    cc.distance_min = 0.005
    cc.use_self_collision = False
    cm.point_cache.frame_start, cm.point_cache.frame_end = 1, FRAMES
scene = bpy.context.scene
scene.frame_start, scene.frame_end = 1, FRAMES
at = (0.0, 0.0, 1.20)
shots = [("front", (0, -1, 0.05), at, 1.15), ("3/4", (0.7, -0.7, 0.15), at, 1.15), ("side", (1, 0, 0.05), at, 1.15), ("back 3/4", (-0.7, 0.7, 0.2), at, 1.15)]
base, ext = os.path.splitext(OUT)
scene.frame_set(1)
view.sheet(base + "_cut" + ext, [body, shirt] + sleeves, shots=shots, width=440, height=460)
for f in range(1, FRAMES + 1):
    scene.frame_set(f)
print(f"CLOTH simulated {FRAMES} frames, {time.time() - t0:.0f} s")
view.sheet(OUT, [body, shirt] + sleeves, shots=shots, width=440, height=460)
print(f"CLOTH DONE {WHO} in {time.time() - t0:.0f} s")
