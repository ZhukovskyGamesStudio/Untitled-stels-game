"""The trunk with its shoulders, looked at alone and bare (what the clothes hang on): the sculpt, the game mesh on the
skeleton, and the game mesh in the poses that test it — an arm raised ahead, to the side, overhead, reached across;
the shoulders shrugged; the trunk bowed, arched, bent to a side, twisted.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_trunk.py -- <out folder>
          [who: backend|qa|sysadmin|designer] [draft] [old] [poses=01,04]

Writes rows trunk_<pose>.png (front, three quarters, side, back); Tools/human_trunk.sh pastes them into a sheet.
"""
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0])
DRAFT = "draft" in argv
WHO = next((a for a in argv[1:] if a not in ("draft", "old", "half") and "=" not in a), "backend")
ONLY = next((a[6:].split(",") for a in argv[1:] if a.startswith("poses=")), None)      # poses=01,04: only these rows
OLD = "old" in argv                             # the trunk as the figures have it now (humanlib.body), for comparison
from humanlib import anim, arm, body, build, sdf, trunk, view  # noqa: E402
from humanlib.body import Build, J  # noqa: E402
from humanlib.build import Piece  # noqa: E402

# (the figures' builds: Tools/Blender/human.py BUILDS — read there without importing the whole generator)
BUILDS = {
    "backend": Build(shoulders=0.97, chest=0.95, waist=0.93, limbs=0.92),
    "qa": Build(shoulders=0.88, chest=0.88, waist=0.80, hips=1.10, limbs=0.86, neck=0.84, bust=0.008, soft=0.6),
    "sysadmin": Build(shoulders=1.08, chest=1.10, waist=1.22, belly=0.045, hips=1.08, limbs=1.14, neck=1.12, soft=0.7),
    "designer": Build(shoulders=0.87, chest=0.86, waist=0.76, hips=1.05, limbs=0.80, neck=0.82, bust=0.006, soft=0.5),
}
RADIUS = {"hips": 0.17, "spine": 0.15, "chest": 0.17, "neck": 0.06, "head": 0.10, "shoulder": 0.085, "upper_arm": 0.055, "forearm": 0.045,
          "hand": 0.040, "thigh": 0.085, "shin": 0.06}
SKIN = (0.86, 0.66, 0.54, 1)
b = BUILDS[WHO]

os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)


def field(p):
    """The bare trunk: pelvis to the neck's top, the arms to the wrists, the thighs' tops."""
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    d = body.body(q, b) if OLD else trunk.body(q, b)
    d = sdf.smax(d, 0.74 - q[..., 2], 0.01)                     # cut through the thighs
    d = sdf.smax(d, q[..., 2] - 1.60, 0.004)                    # … and under the jaw (inside the neck's column: its rounded end was a collar)
    return d


t0 = time.time()
hi = sdf.mesh("trunk", field, (0.0, -0.22, 0.72), (0.60, 0.22, 1.64), 0.0045 if DRAFT else 0.0030, mirror=True)
sdf.keep_biggest(hi)
hi.color = SKIN
print(f"TRUNK sculpt: {len(hi.data.vertices)} verts, {time.time() - t0:.0f} s")
piece = Piece("trunk", "AccentHead", "skin", hi, 5000 if DRAFT else 9000, [])
build.lowpoly(piece)
build.clean(piece.lo)
build.orient_like(piece.lo, piece.hi)
lo = piece.lo
lo.color = SKIN

rig = anim.skeleton()
for pb in rig.pose.bones:
    pb.rotation_mode = "QUATERNION"
seg = {n: (np.array(a), np.array(c)) for n, (a, c) in anim.bone_segments().items()}
bones = ["hips", "spine", "chest", "neck", "head"] + [f"{n}.{s}" for n in ("shoulder", "upper_arm", "forearm", "thigh") for s in "LR"]
pts = sdf.points_of(lo)
w = build.weights(pts, seg, bones, RADIUS) if OLD else trunk.weights(pts, seg, RADIUS, b)     # (old: by the distance to the bones, as the clothes are)
for sd in "LR":
    w = arm.twist_split(w, pts, sd)
for name in [x.name for x in rig.data.bones]:
    lo.vertex_groups.new(name=name)
build.assign(lo, w)
errors = build.audit(lo, "trunk")
lo.parent = rig
lo.modifiers.new("Rig", "ARMATURE").object = rig

P = anim.Poser(rig)


def arms(fwd, spread, twist=0.0, elbow=8.0, both=True, shrug=0.0):
    for s in ("L", "R") if both else ("L",):
        if OLD:
            P.reach(s, fwd=fwd, spread=spread, twist=twist, girdle=False)
        else:
            P.raise_arm(s, fwd=fwd, spread=spread, twist=twist)          # (the shoulder girdle goes with the arm)
        P.bend(f"forearm.{s}", fwd=elbow)
        if shrug:
            P.bend(f"shoulder.{s}", out=shrug)
    if not both:
        P.reach("R", fwd=0, spread=8)
        P.bend("forearm.R", fwd=8)


POSES = {
    "01_down": lambda: arms(0, 8),
    "02_arm_ahead_90": lambda: arms(90, 0, both=False),
    "03_arms_side_90": lambda: arms(90, 90),
    "04_arms_overhead_165": lambda: arms(165, 10),
    "05_reach_across": lambda: (P.reach("L", fwd=80, spread=-35, girdle=not OLD), P.bend("forearm.L", fwd=30), P.reach("R", fwd=0, spread=8)),
    "06_arms_back_40": lambda: arms(-40, 10),
    "07_shrug": lambda: arms(0, 8, shrug=18),
    "08_bow_60": lambda: (arms(10, 8), P.lean("hips", fwd=15), P.lean("spine", fwd=25), P.lean("chest", fwd=20)),
    "09_arch_25": lambda: (arms(0, 8), P.lean("spine", fwd=-13), P.lean("chest", fwd=-12)),
    "10_side_30": lambda: (arms(0, 8), P.lean("spine", side_=15), P.lean("chest", side_=15)),
    "11_twist_40": lambda: (arms(0, 8), P.lean("spine", turn=14), P.lean("chest", turn=26)),
}
at = (0.0, 0.0, 1.20)
shots = [("front", (0, -1, 0.05), at, 1.15), ("3/4", (0.7, -0.7, 0.15), at, 1.15), ("side", (1, 0, 0.05), at, 1.15), ("back", (0, 1, 0.05), at, 1.15),
         ("back 3/4", (-0.7, 0.7, 0.3), at, 1.15)]
view.sheet(os.path.join(OUT, "trunk_00_sculpt.png"), [hi], shots=shots, width=420, height=440)
hi.hide_render = True
for name, pose in POSES.items():
    if ONLY and name[:2] not in ONLY:
        continue
    P.clear()
    pose()
    P.apply()
    bpy.context.view_layer.update()
    view.sheet(os.path.join(OUT, f"trunk_{name}.png"), [lo], shots=shots, width=420, height=440)
print(f"TRUNK DONE {WHO} in {time.time() - t0:.0f} s, {errors} errors")
