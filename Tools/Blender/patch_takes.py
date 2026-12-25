"""Puts changed takes (humanlib/anim.py) into the shared people's file without building the person again (a minute, not a quarter
of an hour, and the mesh, the shapes and the other takes stay byte for byte what they were).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/patch_takes.py -- <human_base.fbx> <out.fbx> CrouchWalk [Take ...]

The takes are baked on the bare skeleton with human.py's own export settings, and the named ones' curves replace those of the
same bone, property and axis in the file. The takes not named are the check: each must be the file's own already (within
TOLERANCE), or the skeleton is not the one the file was made with, or anim.py holds a change that was not asked for — then
nothing is written. A later full build (human.py base) gives the same takes.
"""
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Euler

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from humanlib import anim
from io_scene_fbx import encode_bin, parse_fbx

TOLERANCE = 0.02     # degrees (and the file's length units, centimetres)

src, out, *takes = sys.argv[sys.argv.index("--") + 1:]


def child(e, name):
    return next((c for c in e.elems if c is not None and c.id == name), None)


def curves(root):
    """(take, bone, property, axis) → the AnimationCurve element."""
    objects, name, kind = child(root, b"Objects"), {}, {}
    for o in objects.elems:
        name[o.props[0]] = o.props[1].split(b"\x00\x01")[0].decode()
        kind[o.props[0]] = o
    ups = {}
    for c in child(root, b"Connections").elems:
        ups.setdefault(c.props[1], []).append((c.props[2], c.props[3].decode() if len(c.props) > 3 else ""))
    found = {}
    for uid, o in kind.items():
        if o.id != b"AnimationCurve":
            continue
        for node, axis in ups.get(uid, ()):
            bone = prop = take = None
            for up, p in ups.get(node, ()):
                if kind[up].id == b"Model":
                    bone, prop = name[up], p
                elif kind[up].id == b"AnimationLayer":
                    take = name[ups[up][0][0]].split("|")[-1]
            if bone and take:
                found[(take, bone, prop, axis)] = o
    return found


def values(curve):
    return np.asarray(child(curve, b"KeyValueFloat").props[0], np.float64)


ADD = {"B": "add_bool", "C": "add_char", "Z": "add_int8", "Y": "add_int16", "I": "add_int32", "L": "add_int64", "F": "add_float32", "D": "add_float64",
       "R": "add_bytes", "S": "add_string", "i": "add_int32_array", "l": "add_int64_array", "f": "add_float32_array",
       "d": "add_float64_array", "b": "add_bool_array", "c": "add_byte_array"}


def encoded(e):
    n = encode_bin.FBXElem(e.id)
    for value, t in zip(e.props, e.props_type):
        t = chr(t)
        if t == "C" and not hasattr(n, "add_char"):
            t = "B"
        getattr(n, ADD[t])(value)
    n.elems = [encoded(c) for c in e.elems if c is not None]
    return n


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps = anim.FPS
anim.use_figure()            # (the game's human: human.py's assemble)
rig = anim.skeleton()
acts = anim.animate(rig)
rig.animation_data.action = None
for pb in rig.pose.bones:
    pb.matrix_basis.identity()
bpy.context.view_layer.update()
bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True)
baked = os.path.join(tempfile.mkdtemp(), "takes.fbx")
bpy.ops.export_scene.fbx(filepath=baked, use_selection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                         bake_space_transform=False, object_types={"ARMATURE"}, add_leaf_bones=False, use_armature_deform_only=True,
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)

root, version = parse_fbx.parse(src)
ours, theirs = curves(parse_fbx.parse(baked)[0]), curves(root)
theirs = {k: v for k, v in theirs.items() if k in ours or k[2].startswith("Lcl")}
missing = set(theirs) ^ set(ours)
print(f"PATCH curves: file {len(theirs)}, baked {len(ours)}, only in one {len(missing)} {sorted(missing)[:4]}")


def apart(found, take, bone, prop):
    """A bone's property over a take, a row a frame: rotations as quaternions (one turn has several sets of Euler angles)."""
    rows = np.stack([values(found[(take, bone, prop, axis)]) for axis in ("d|X", "d|Y", "d|Z")], 1)
    return np.array([Euler(np.radians(r), "XYZ").to_quaternion()[:] for r in rows]) if "Rotation" in prop else rows


worst = {}
for take, bone, prop in sorted({k[:3] for k in set(theirs) & set(ours)}):
    a, b = apart(theirs, take, bone, prop), apart(ours, take, bone, prop)
    if len(a) != len(b):
        d = np.inf
    elif "Rotation" in prop:
        d = float(np.degrees(2 * np.arcsin(np.clip(np.minimum(np.linalg.norm(a - b, axis=1), np.linalg.norm(a + b, axis=1)) / 2, 0, 1))).max())
    else:
        d = float(np.abs(a - b).max())
    worst[take] = max(worst.get(take, (-1.0, None)), (d, (bone, prop)))
for take in [a.name for a in acts]:
    print(f"PATCH {take:12s} {'replaced' if take in takes else 'kept    '} furthest apart {worst[take][0]:.4f} at {worst[take][1]}")
bad = [t for t, (d, _) in worst.items() if t not in takes and d > TOLERANCE]
if missing or bad or not set(takes) <= set(worst):
    sys.exit(f"PATCH refused: {'curves differ' if missing else bad or 'no such take'}")
n = 0
for k, curve in theirs.items():
    if k[0] in takes:
        to, new = child(curve, b"KeyValueFloat"), child(ours[k], b"KeyValueFloat")
        to.props[0] = new.props[0]
        to_default, new_default = child(curve, b"Default"), child(ours[k], b"Default")
        if to_default and new_default:
            to_default.props[0] = new_default.props[0]
        n += 1
encode_bin.write(out, encoded(root), version)
again = curves(parse_fbx.parse(out)[0])
wrong = [k for k in theirs if not np.array_equal(values(again[k]), values(theirs[k]))]
print(f"PATCH wrote {out}: {n} curves replaced, {len(wrong)} read back wrong, {os.path.getsize(src)} -> {os.path.getsize(out)} bytes")
if wrong:
    sys.exit(1)
