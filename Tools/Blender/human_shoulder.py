"""The shoulder's experiment (TZ 5.1): the bare trunk and arms of one build, its joints, its bones and the skin's weights
round the shoulder, at rest and with the arm raised — for `shoulders` 0.6, 1.0 and 1.4, the geometry's joint as the
figures have it (`new`: the skeleton's own joint, body.shoulder_at) or as it was (`old`: moved out with the build).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_shoulder.py -- <out folder> <shoulders> <old|new>

Writes shoulder_<old|new>_<shoulders>.png — rows: the weights (red the upper arm, green the collar bone's bone, blue the
helper at the joint, grey the trunk) with the joints as dots (yellow the arm's joint, magenta the collar bone's root),
then the skin posed: arms down, to the side, ahead, overhead — and prints SHOULDER lines: how far the arm's own axis
at its root is from the bone's joint, and how many edges the poses stretch past 1.6×.
"""
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
argv = sys.argv[sys.argv.index("--") + 1:]
OUT, SH, MODE = os.path.abspath(argv[0]), float(argv[1]), argv[2]
from humanlib import anim, arm, body, build, sdf, trunk, view  # noqa: E402
from humanlib.body import Build, J  # noqa: E402
from humanlib.build import Piece  # noqa: E402

if MODE == "old":
    body.shoulder_at = lambda b=None: np.array((J["shoulder"][0] * (b.shoulders if b else 1.0), J["shoulder"][1], J["shoulder"][2]))
b = Build(shoulders=SH)
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)


def field(p):
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    d = trunk.body(q, b)
    d = sdf.smax(d, 0.80 - q[..., 2], 0.01)
    return sdf.smax(d, q[..., 2] - 1.60, 0.004)


hi = sdf.mesh("trunk", field, (0.0, -0.22, 0.78), (0.62, 0.22, 1.64), 0.0045, mirror=True)
sdf.keep_biggest(hi)
piece = Piece("trunk", "AccentHead", "skin", hi, 7000, [])
build.lowpoly(piece)
build.clean(piece.lo)
lo = piece.lo
rig = anim.skeleton()
seg = {n: (np.array(a), np.array(c)) for n, (a, c) in anim.bone_segments().items()}
pts = sdf.points_of(lo)
w = trunk.weights(pts, seg, body.RADIUS, b)
for sd in "LR":
    w = arm.twist_split(w, pts, sd)
for name in [x.name for x in rig.data.bones]:
    lo.vertex_groups.new(name=name)
build.assign(lo, w)
lo.parent = rig
lo.modifiers.new("Rig", "ARMATURE").object = rig
# the weights as colours
n = len(pts)
col = np.full((n, 3), 0.55)
red = sum(w.get(f"{k}.{s}", 0) for k in ("upper_arm", "forearm", "hand") for s in "LR")
grn = sum(w.get(f"shoulder.{s}", 0) for s in "LR")
blu = sum(w.get(f"{trunk.HALF}.{s}", 0) for s in "LR")
col = col * (1 - np.clip(red + grn + blu, 0, 1))[:, None] + np.stack([red, grn, blu], 1)
build.paint(lo, np.clip(col, 0, 1), np.zeros(n))
# the joints
dots = []
for name, at, c in (("joint", body.shoulder_at(b), (1, 0.9, 0)), ("bone", J["shoulder"], (1, 0.5, 0)), ("clav", J["clavicle"], (1, 0, 1))):
    for s in (1, -1):
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.008, location=(at[0] * s, at[1], at[2]))
        o = bpy.context.active_object
        o.color = (*c, 1)
        o.show_in_front = True
        dots.append(o)
# the arm's own axis at its root vs the joint: the deltoid's centre over the joint (the field's deepest point near it)
g = np.array(J["shoulder"], float)
probe = g + np.stack(np.meshgrid(np.linspace(-0.05, 0.08, 27), np.linspace(-0.05, 0.05, 21), np.linspace(-0.05, 0.03, 17)), -1).reshape(-1, 3)
d = arm.upper_arm(probe, True, b.limbs, 0.0, body.shoulder_at(b), b.shoulders)
P = anim.Poser(rig)
at = (0.20, 0.0, 1.38)
shots = [("front", (0, -1, 0.05), at, 0.55), ("back", (0, 1, 0.1), at, 0.55), ("side", (1, -0.1, 0.1), at, 0.55), ("armpit", (0.75, -0.35, -0.55), at, 0.55)]
rows = []
rest_co = sdf.points_of(lo)
edges = np.empty(len(lo.data.edges) * 2, int)
lo.data.edges.foreach_get("vertices", edges)
edges = edges.reshape(-1, 2)
l0 = np.linalg.norm(rest_co[edges[:, 0]] - rest_co[edges[:, 1]], axis=1)
report = []
for name, fn in (("rest", lambda: None), ("side_90", lambda: [P.reach(s, fwd=0, out=90) for s in "LR"]),
                 ("ahead_90", lambda: [P.reach(s, fwd=90) for s in "LR"]), ("overhead", lambda: [P.reach(s, fwd=170, out=8) for s in "LR"])):
    P.clear()
    fn()
    P.apply()
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = lo.evaluated_get(dg).to_mesh()
    co = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", co)
    lo.evaluated_get(dg).to_mesh_clear()
    co = co.reshape(-1, 3)
    l1 = np.linalg.norm(co[edges[:, 0]] - co[edges[:, 1]], axis=1)
    r = l1 / np.maximum(l0, 1e-9)
    report.append(f"{name} stretched {(r > 1.6).sum()} squeezed {(r < 0.45).sum()} worst {r.max():.2f}")
    path = os.path.join(OUT, f"_row_{MODE}_{SH}_{name}.png")
    view.sheet(path, [lo] + dots, shots=shots, width=300, height=300, color="VERTEX" if name == "rest" else "OBJECT")
    rows.append(path)
print(f"SHOULDER {MODE} {SH}: geometry joint x {body.shoulder_at(b)[0]:.3f} vs bone {J['shoulder'][0]:.3f} (off {100 * (body.shoulder_at(b)[0] - J['shoulder'][0]):+.1f} cm) | "
      + " | ".join(report))
