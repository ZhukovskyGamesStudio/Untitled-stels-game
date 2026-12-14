"""One arm by its anatomy (humanlib/arm.py), looked at alone: the sculpt, the game mesh on the skeleton (with the
forearm's twist bones), and the game mesh in the poses that test every joint — each joint turned about its own axis:
fingers spread, closed, a fist, a grip, a pinch; the wrist bent both ways and to either side; the forearm turned palm
down and palm up; the elbow bent.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_arm.py -- <out folder> [draft]

Writes rows hand_<pose>.png (the hand from six sides) and arm_<pose>.png (the whole arm from four); a shell step pastes
them into sheets.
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
HAND_ONLY = "hand" in argv or "skin" in argv    # the hand alone, finer and in a minute (no arm rows)
SKIN_ONLY = "skin" in argv                      # the hand's skin lit and close (humanlib/handskin.py), no poses
from humanlib import anim, arm, body, build, handskin, sdf, view  # noqa: E402
from humanlib.body import HAND_D, HAND_N, HAND_T, J  # noqa: E402
from humanlib.build import Piece  # noqa: E402

RADIUS = {"upper_arm": 0.055, "forearm": 0.045, "hand": 0.040}
SKIN = (0.86, 0.66, 0.54, 1)

os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
anim.use_hand(arm.hand_chains())

t0 = time.time()
if HAND_ONLY:
    w = J["wrist"]
    hi = sdf.mesh("arm.L", arm.arm, tuple(w + (-0.12, -0.13, -0.21)), tuple(w + (0.15, 0.12, 0.10)), 0.0013)
else:
    hi = sdf.mesh("arm.L", arm.arm, (0.09, -0.16, 0.80), (0.70, 0.15, 1.56), 0.0028 if DRAFT else 0.0019)
sdf.keep_biggest(hi)
print(f"ARM sculpt: {len(hi.data.vertices)} verts, {time.time() - t0:.0f} s")
hi.color = SKIN
if SKIN_ONLY:
    # the skin: the relief finer than the sculpt and the paint (humanlib/handskin.py), lit, close — and nothing else
    parts = handskin.detail(hi, arm.arm, 0.0013)
    rgb, gloss = handskin.paint(sdf.points_of(hi), build.normals_of(hi), parts)
    build.paint(hi, rgb, gloss)
    handskin.preview(hi, SKIN[:3])
    print(f"ARM skin: {len(hi.data.vertices)} verts, {time.time() - t0:.0f} s")
    s = bpy.context.scene
    s.world = bpy.data.worlds.new("w")
    s.world.color = (0.30, 0.31, 0.33)
    for name, way, power in (("key", (-0.5, -1.0, 0.8), 3.0), ("fill", (0.8, 0.3, 0.2), 1.0), ("under", tuple(HAND_N), 1.4)):
        sun = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
        sun.data.energy = power
        sun.rotation_euler = (-Vector(way)).normalized().to_track_quat("-Z", "Y").to_euler()     # (shining along -way: lit from way)
        s.collection.objects.link(sun)
    c = arm.to_world(np.array((0.070, 0.004, 0.0)))
    tip = arm.to_world(arm.hand_chains_local()["middle"][3] + np.array((-0.012, 0.0, 0.0)))
    palm = arm.to_world(np.array((0.060, 0.000, 0.012)))
    shots = [("back", tuple(-HAND_N + 0.3 * HAND_D), tuple(c), 0.17), ("back 3/4", tuple(-HAND_N + 0.8 * HAND_T + 0.3 * HAND_D), tuple(c), 0.17),
             ("palm", tuple(HAND_N + 0.2 * HAND_D), tuple(c), 0.17), ("thumb edge", tuple(HAND_T - 0.4 * HAND_N), tuple(c), 0.17)]
    close = [("nails", tuple(-HAND_N + 0.9 * HAND_D), tuple(tip), 0.06), ("knuckles", tuple(-HAND_N + 0.2 * HAND_D), tuple(arm.to_world(np.array((0.105, 0.0, -0.01)))), 0.07),
             ("palm close", tuple(HAND_N), tuple(palm), 0.08), ("thumb nail", tuple(HAND_T - 0.6 * HAND_N + 0.3 * HAND_D), tuple(arm.to_world(arm.hand_chains_local()["thumb"][3])), 0.06)]
    view.sheet(os.path.join(OUT, "skin_1.png"), [hi], shots=shots, width=520, height=560, engine="BLENDER_EEVEE")
    view.sheet(os.path.join(OUT, "skin_2.png"), [hi], shots=close, width=520, height=520, engine="BLENDER_EEVEE")
    print(f"ARM DONE in {time.time() - t0:.0f} s, 0 errors")
    sys.exit(0)


def keep(pts):
    q = arm.hand_frame(pts)
    return np.clip(np.maximum((q[:, 0] - 0.070) / 0.02, (q[:, 1] - 0.028) / 0.012), 0, 1) * np.clip((q[:, 0] + 0.02) / 0.02, 0, 1) * 0.8


piece = Piece("arm.L", "AccentHead", "skin", hi, 3000 if HAND_ONLY else 2600 if DRAFT else 4600, [], keep=keep)
build.lowpoly(piece)
build.clean(piece.lo)
build.orient_like(piece.lo, piece.hi)
lo = piece.lo
lo.color = SKIN
print("ARM game mesh:", sdf.tri_count(lo), "tris")

rig = anim.skeleton()
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="OBJECT")                  # (the twist bones are the skeleton's own: humanlib.anim)
for pb in rig.pose.bones:
    pb.rotation_mode = "QUATERNION"
wts = arm.weights(sdf.points_of(lo), {b: (np.array(a), np.array(c)) for b, (a, c) in anim.bone_segments().items()}, RADIUS)
for name in [b.name for b in rig.data.bones]:
    lo.vertex_groups.new(name=name)
build.assign(lo, wts)
errors = build.audit(lo, "arm")
lo.parent = rig
lo.modifiers.new("Rig", "ARMATURE").object = rig


# --------------------------------------------------------------------------- joints, each about its own axis

def clear():
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion()


def turn(bone, axis, degrees):
    """A bone turned about an axis given in the rest pose's space (it rides with the bones above it)."""
    if not degrees:
        return
    pb = rig.pose.bones[bone]
    local = rig.data.bones[bone].matrix_local.to_3x3().inverted() @ Vector(axis)
    pb.rotation_quaternion = pb.rotation_quaternion @ Quaternion(local, math.radians(degrees))


PALM = arm.way_world((0, 0, 1))
ALONG = arm.way_world((1, 0, 0))


def finger(name, knuckle, middle, last, spread=0.0):
    k = arm.way_world(arm.finger_hinge(name))
    turn(f"{name}.1.L", PALM, spread)
    turn(f"{name}.1.L", k, knuckle)
    turn(f"{name}.2.L", k, middle)
    turn(f"{name}.3.L", k, last)


def fingers(knuckle, middle, last, more=0.0):
    """All four closed alike, each next one `more` degrees further (the little finger closes most)."""
    for i, name in enumerate(arm.FINGERS):
        finger(name, knuckle + more * i, middle + more * i, last + 0.5 * more * i)


def thumb(across=0.0, close=0.0, knuckle=0.0, last=0.0):
    """Its first bone swung across the palm (opposition) and closed, its two outer joints bent."""
    k = arm.way_world(arm.thumb_hinge())
    turn("thumb.1.L", ALONG, across)
    turn("thumb.1.L", k, close)
    turn("thumb.2.L", k, knuckle)
    turn("thumb.3.L", k, last)


def wrist(bend=0.0, to_thumb=0.0, twist=0.0):
    """The hand bent to the palm (+) or the back (−), tilted to the thumb's side (+) or the little finger's (−); the
    forearm turned palm down (+: pronation) or up (−) — the twist bones take their shares, the hand the whole."""
    u, _, _ = arm.forearm_frame()
    turn("forearm.L", u, twist)                         # (the forearm bone turns whole, as the takes and the game have it …)
    for i, (_, share) in enumerate(arm.TWISTS):
        turn(f"forearm_twist.{i + 1}.L", u, twist * share)   # (… and its twist bones turn back: wholly at the elbow)
    turn("hand.L", HAND_N, to_thumb)
    turn("hand.L", np.cross(HAND_D, HAND_N), bend)


def elbow(degrees):
    turn("forearm.L", arm.elbow_frame()[0], degrees)


HAND_POSES = {
    "1_rest": lambda: None,
    "2_open_spread": lambda: ([finger(n, -c, -c * 1.2, -8, s) for n, c, s in (("index", 18, 14), ("middle", 20, 3), ("ring", 22, -9), ("little", 25, -20))], thumb(across=-12, close=-18, knuckle=-10, last=-8)),
    "3_half": lambda: (fingers(38, 45, 28, 3), thumb(across=14, close=6, knuckle=18, last=14)),
    "4_fist": lambda: (fingers(80, 98, 58, 2), thumb(across=36, close=16, knuckle=40, last=50)),
    "5_grip": lambda: (fingers(52, 62, 38, 3), thumb(across=40, close=4, knuckle=22, last=30)),
    "6_pinch": lambda: (finger("index", 56, 52, 34), finger("middle", 26, 32, 18), finger("ring", 34, 44, 24), finger("little", 40, 52, 28), thumb(across=50, close=24, knuckle=30, last=30)),
}
ARM_POSES = {
    "1_rest": lambda: None,
    "2_wrist_to_palm_70": lambda: wrist(bend=70),
    "3_wrist_back_60": lambda: wrist(bend=-60),
    "4_wrist_to_little_30": lambda: wrist(to_thumb=-30),
    "5_palm_down_80": lambda: wrist(twist=80),
    "6_palm_up_80": lambda: wrist(twist=-80),
    "7_elbow_90": lambda: (elbow(90), fingers(30, 36, 22, 3), thumb(across=12, knuckle=14, last=10)),
    "8_elbow_140_fist": lambda: (elbow(140), fingers(72, 84, 52, 3), thumb(across=34, close=14, knuckle=38, last=48)),
}

c = arm.to_world(np.array((0.082, 0.004, 0.004)))
hand_shots = [("back", tuple(-HAND_N), tuple(c), 0.25), ("palm", tuple(HAND_N), tuple(c), 0.25), ("thumb edge", tuple(HAND_T), tuple(c), 0.25),
              ("little edge", tuple(-HAND_T), tuple(c), 0.25), ("tips", tuple(HAND_D + 0.25 * HAND_N), tuple(c), 0.25),
              ("3/4", tuple(HAND_N + 0.7 * HAND_T + 0.5 * HAND_D), tuple(c), 0.25)]
m = (J["shoulder"] + J["wrist"]) * 0.5 + (0.03, -0.04, -0.06)
arm_shots = [("front", (0, -1, 0), tuple(m), 0.92), ("outer side", (1, -0.15, 0.25), tuple(m), 0.92), ("back", (0, 1, 0), tuple(m), 0.92),
             ("inner 3/4", (-0.75, -0.65, 0.05), tuple(m), 0.92)]

view.sheet(os.path.join(OUT, "hand_0_sculpt.png"), [hi], shots=hand_shots, width=400, height=400)
if not HAND_ONLY:
    view.sheet(os.path.join(OUT, "arm_0_sculpt.png"), [hi], shots=arm_shots, width=440, height=600)
hi.hide_render = True
for prefix, poses, shots, size in (("hand", HAND_POSES, hand_shots, (400, 400)),) + ((("arm", ARM_POSES, arm_shots, (440, 600)),) if not HAND_ONLY else ()):
    for name, pose in poses.items():
        clear()
        pose()
        bpy.context.view_layer.update()
        view.sheet(os.path.join(OUT, f"{prefix}_{name}.png"), [lo], shots=shots, width=size[0], height=size[1])
print(f"ARM DONE in {time.time() - t0:.0f} s, {errors} errors")
