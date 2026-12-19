"""The skin the game shows — the figure's head with the neck, his hands with the forearms (human_skin.py cut them out of
human_body/figure.blend into skin.npz) — and his eyeballs, as pieces for human.assemble: game meshes with their own UVs on
the atlas human_skin_maps.py painted, already where they belong (`placed`: nothing of them is carried over)."""
import functools
import os

import bpy
import numpy as np
from mathutils import Vector

from . import arm, figure
from .build import Piece

KNUCKLE, ROUND = (-0.016, 0.004), (0.015, 0.023)  # where a finger's first bone takes over its skin: along the finger from the knuckle, out from the bone; metres
THUMB = (-0.022, 0.010)          # … and the thumb's first bone, along it from the wrist
ATLAS, EYE_PX, EYE_HALF = 2048, 320, 1.06        # the eyes' square in the atlas' bottom right corner (human_skin_maps.py), its half side in radii


@functools.lru_cache(None)
def _data():
    d = np.load(os.path.join(figure.DIR, "skin.npz"))
    return {k: d[k] for k in d.files}


def _object(name, x, faces, uv):
    me = bpy.data.meshes.new(name)
    me.from_pydata(x.tolist(), [], faces)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.asarray(uv, np.float32).ravel())
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def _piece(name, o, part, bones):
    """(`name` given, not the object's: Blender calls it "head.001" beside the mannequin's head, and the rules go by the name)"""
    p = Piece(name, part, "skin", o, 0, bones)
    p.lo, p.own_uv, p.placed = o, True, True
    return p


def pieces():
    d = _data()
    out = []
    for k, (name, bones) in enumerate((("head", ["chest", "neck", "head"]), ("hand.L", ["forearm.L", "hand.L"]), ("hand.R", ["forearm.R", "hand.R"]))):
        t = d["piece"] == k
        used, tri = np.unique(d["tri"][t], return_inverse=True)
        o = _object(name, d["x"][used], tri.reshape(-1, 3).tolist(), d["uv"][t])
        p = _piece(name, o, "AccentHead", bones)
        p.source = used
        out.append(p)
    for sd, s in (("L", 1), ("R", -1)):
        out.append(_eye(f"eye.{sd}", figure.FACE["eye"] * (s, 1, 1)))
    return out


def _eye(name, centre, seg=24, rings=14):
    """An eyeball, its poles to the front and the back, the iris' rings on its own circles; unwrapped from the front."""
    a = np.concatenate([[0.0], np.radians([11, 18, 25, 33, 43, 55, 68]), np.linspace(np.radians(82), np.pi, rings - 7)])
    grow = 1.0 / np.cos(np.pi / seg)
    R = figure.EYE_R * 1.004
    v, f = [(0.0, -R, 0.0)], []
    for r in a[1:-1]:
        for k in range(seg):
            b = 2 * np.pi * k / seg
            v.append((R * grow * np.sin(r) * np.cos(b), -R * np.cos(r), R * grow * np.sin(r) * np.sin(b)))
    v.append((0.0, R, 0.0))
    n = len(a) - 2
    at = lambda i, k: 1 + i * seg + k % seg
    for k in range(seg):
        f.append((0, at(0, k), at(0, k + 1)))
        f += [(at(i, k), at(i + 1, k), at(i + 1, k + 1), at(i, k + 1)) for i in range(n - 1)]
        f.append((len(v) - 1, at(n - 1, k + 1), at(n - 1, k)))
    v = np.array(v)
    side = EYE_PX / ATLAS
    flat = np.stack([v[:, 0], v[:, 2]], 1) / figure.EYE_R
    back = v[:, 1] > 0                                                    # (behind: out to the white's edge, never seen)
    r = np.maximum(np.linalg.norm(flat, axis=1, keepdims=True), 1e-9)
    flat = np.where(back[:, None], flat / r * 1.0, flat)
    uv = np.clip(flat / EYE_HALF, -0.99, 0.99) * 0.5 + 0.5
    uv = uv * side + (1 - side, 0)
    o = _object(name, v + centre, f, uv[np.concatenate([np.array(q) for q in f])])     # (wound outwards: the game draws one side only)
    p = _piece(name, o, "Sclera", ["head"])
    p.centre = np.array(centre, float)
    return p


def own_weights(p, sd):
    """The figure's own weights of a hand's piece (the rig's, warmed through the body: figure.blend) by bone, the forearm's
    twist bones' share given back to the forearm (the caller splits it as a sleeve's: arm.twist_split)."""
    d = _data()
    w = d["w"][p.source].astype(float)
    names = [str(n) for n in d["bones"]]
    out = {n: w[:, i].copy() for i, n in enumerate(names) if n.endswith("." + sd) and w[:, i].any()}
    for t, _, _ in arm.twist_bones():
        back = out.pop(f"{t}.{sd}", None)
        if back is not None:
            out[f"forearm.{sd}"] = out[f"forearm.{sd}"] + back
    # a finger's first bone moves the finger, not the palm behind its knuckle nor the web beside it (warmed through the
    # flesh, the index finger's had skin 41 mm off: every fist drew the palm's edge into what it held)
    seg = {n: (np.array(h, float), np.array(t, float)) for n, h, t, _ in figure.bones()}
    x = d["x"][p.source].astype(float)
    for finger in ("index", "middle", "ring", "little"):
        name = f"{finger}.1.{sd}"
        if name not in out:
            continue
        a, b = seg[name]
        way = (b - a) / np.linalg.norm(b - a)
        along = (x - a) @ way
        far = np.linalg.norm(x - a - np.clip(along, 0, None)[:, None] * way, axis=1)
        keep = _step(along, *KNUCKLE) * (1 - _step(far, *ROUND))
        out[f"hand.{sd}"] = out[f"hand.{sd}"] + out[name] * (1 - keep)
        out[name] = out[name] * keep
    # … nor the thumb's the wrist: its skin there was pulled out of the cuff after the thumb, and turned over in a fist
    a, b = seg[f"thumb.1.{sd}"]
    keep = _step((x - a) @ ((b - a) / np.linalg.norm(b - a)), *THUMB)
    out[f"hand.{sd}"] = out[f"hand.{sd}"] + out[f"thumb.1.{sd}"] * (1 - keep)
    out[f"thumb.1.{sd}"] = out[f"thumb.1.{sd}"] * keep
    total = np.maximum(sum(out.values()), 1e-9)
    return {n: v / total for n, v in out.items()}


def _step(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


SIDES = 0.030                    # how near the covered skin round a spot that came through is looked for, metres


def came_through(cloth, at, n, clear=0.0, deep=0.008):
    """Where the skin (points, normals) came through the cloth, and the push that puts the cloth (a BVH tree) back over it by `clear`."""
    over = np.array([cloth.ray_cast((a + b * 1e-5).tolist(), b.tolist(), 0.30)[0] is not None for a, b in zip(at, n)])
    q, push = [], []
    for a, b in zip(at[~over], n[~over]):
        behind = cloth.ray_cast((a - b * 1e-5).tolist(), (-b).tolist(), deep)
        if behind[0] is None or behind[1].dot(Vector(b)) < 0.3:            # (the face side of the cloth: not a hood's or a lip's inside)
            continue
        by = at[over] - a                                                 # (covered skin near it, by eight ways round it)
        by = by[np.linalg.norm(by, axis=1) < SIDES]
        u = np.cross(b, (1.0, 0, 0) if abs(b[0]) < 0.9 else (0, 1.0, 0))
        u /= np.linalg.norm(u)
        if len(np.unique(np.floor(np.arctan2(by @ np.cross(b, u), by @ u) / (np.pi / 4)))) == 8:
            q.append(a)
            push.append(b * (behind[3] + clear))
    return q, push
