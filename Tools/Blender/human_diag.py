"""The humans' regression stand: the game's own files (human_base.fbx and the wardrobe's items, as the game dresses a
department), the department's preset from human_base.json, the diagnostic poses and the takes — rendered as fixed
close-ups and measured.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_diag.py -- <out folder>
          [who=backend,qa,sysadmin,designer,base] [poses=<names>|upper|hands|lower|trunk|takes|all] [models=<folder>]
          [shapes=<shape:value,…>|worst|pairs] [nosheets] [tile=360]

What it writes (into <out>/<who>/):
  <pose>.png        one row per region the pose bends (front, three quarters, side, back and an inside view), each
                    part of the figure its own colour (skin, top, trousers, shoes, hair…): a hole or a gap shows as the
                    background's or another part's colour
  metrics.json      per pose and part: the edges stretched or squeezed past what skin and cloth bear, triangles
                    collapsed, new folds; the layers (a vertex covered by the garment over it at rest and out of it in
                    the pose: skin through a sleeve, trousers through a top); the ankle's overlap of trousers and shoe
  audit.json        per part at rest: the topology (hard errors / warnings / metrics) and the weights (influences per
                    vertex, sums, unweighted, more than four, the other side's bones)
`shapes=worst`: the curated worst-case slider pairs (TZ 11.2) on top of the preset, at rest and in three poses;
`shapes=pairs`: every pair of the body's sliders at their ends, measured only. `models=` reads another folder of
models (a copy kept from before a change: the before/after sheets).
"""
import json
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from humanlib import anim, build, view  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv and "=" not in argv[0] else os.path.abspath("Logs/human_diag")
ARGS = {a.split("=", 1)[0]: a.split("=", 1)[1] for a in argv if "=" in a}
FLAGS = {a for a in argv if "=" not in a}
MODELS = os.path.abspath(ARGS.get("models", "Assets/_Game/Art/Models/Humans"))
WHO = ARGS.get("who", "backend,qa,sysadmin,designer").split(",")
TILE = int(ARGS.get("tile", "360"))
SHEETS = "nosheets" not in FLAGS

# what each department wears in the game (Styles.asset PlayerOutfits; a hairstyle under a hat is "<hair>@<hat>")
OUTFITS = {
    "base": ["hoodie", "jeans", "sneakers", "messy"],
    "backend": ["hoodie", "jeans", "sneakers", "messy", "headphones", "stubble"],
    "qa": ["shirt", "slacks", "flats", "bob", "glasses"],
    "sysadmin": ["vest", "cargo", "boots", "buzz", "beard", "torch"],
    "designer": ["jumper", "wide", "red_sneakers", "bun@beret", "beret"],
}
HATS = ("beret", "beanie", "cap")
SLOTS = {"hoodie": "top", "shirt": "top", "vest": "top", "jumper": "top", "parka": "top", "tracksuit": "top", "trench": "top",
         "jeans": "bottom", "slacks": "bottom", "cargo": "bottom", "wide": "bottom", "joggers": "bottom", "flares": "bottom",
         "sneakers": "feet", "flats": "feet", "boots": "feet", "red_sneakers": "feet",
         "messy": "hair", "crop": "hair", "bob": "hair", "buzz": "hair", "bun": "hair", "beard": "beard", "stubble": "beard",
         "headphones": "head", "torch": "head", "beret": "head", "beanie": "head", "cap": "head", "glasses": "eyes"}
# the parts' colours on the sheets (by the renderer's name: "<part>.<slot>" or the body's own)
COLOURS = [("AccentHead", (0.88, 0.66, 0.52)), ("Sclera", (0.95, 0.95, 0.92)), ("Brows", (0.25, 0.17, 0.10)),
           ("BodyClothes", (0.20, 0.42, 0.78)), ("AccentBand", (0.95, 0.55, 0.15)), ("EyeDetails", (0.10, 0.10, 0.12)),
           ("Outfit.top", (0.55, 0.30, 0.75)), ("Outfit.bottom", (0.30, 0.62, 0.30)), ("Outfit.feet", (0.85, 0.20, 0.20)),
           ("Hair", (0.42, 0.28, 0.12)), ("Outfit.hair", (0.42, 0.28, 0.12)), ("Outfit.beard", (0.30, 0.20, 0.10)),
           ("Outfit.head", (0.15, 0.55, 0.60)), ("Outfit.eyes", (0.12, 0.12, 0.14)), ("Outfit", (0.6, 0.6, 0.2))]


def colour_of(name):
    for start, c in COLOURS:
        if name.startswith(start):
            return c
    return (0.7, 0.7, 0.7)


# --------------------------------------------------------------------------- loading what the game loads

def _import(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def dress(who):
    """The base figure in a department's outfit and its preset's shapes. Returns (rig, {part name: object}, preset)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    side = json.load(open(os.path.join(MODELS, "human_base.json")))
    new = _import(os.path.join(MODELS, "human_base.fbx"))
    rig = next(o for o in new if o.type == "ARMATURE")
    parts = {o.name: o for o in new if o.type == "MESH"}
    outfit = OUTFITS[who]
    hat = next((i for i in outfit if i in HATS), None)
    for item in outfit:
        slot = SLOTS[item.split("@")[0]]
        name = f"{item}@{hat}" if slot == "hair" and hat and "@" not in item else item
        path = os.path.join(MODELS, f"human_base__{name}.fbx")
        if not os.path.exists(path):
            if item in side.get("items", {}).values():
                continue                                       # (the base's own: inside human_base.fbx)
            print(f"DIAG missing {path}")
            continue
        for o in [o for o in parts.values() if o.name.endswith("." + slot)]:   # the base's own item of that slot goes
            bpy.data.objects.remove(o, do_unlink=True)
        parts = {n: o for n, o in parts.items() if n in bpy.data.objects}
        got = _import(path)
        for o in got:
            if o.type == "MESH":
                o.parent = rig
                for m in o.modifiers:
                    if m.type == "ARMATURE":
                        m.object = rig
                o.name = f"{o.name.split('.')[0]}.{slot}" if "." in o.name else o.name
                parts[o.name] = o
        for o in got:
            if o.type == "ARMATURE":
                bpy.data.objects.remove(o, do_unlink=True)
    for a in list(bpy.data.actions):                           # (the shapes' tracks of the takes: the game strips them)
        if not a.name.startswith("Rig|"):
            bpy.data.actions.remove(a)
    for o in parts.values():
        if o.data.shape_keys and o.data.shape_keys.animation_data:
            o.data.shape_keys.animation_data_clear()
    for name in [n for n in parts if n.startswith("Brows")]:  # one brow shown (HumanRig.ApplyLook: the preset's)
        keep = {"backend": "Brows0", "qa": "Brows1", "sysadmin": "Brows2", "designer": "Brows3"}.get(who, "Brows0")
        if name != keep:
            parts[name].hide_render = True
    preset = next((p for p in side["presets"] if p["who"] == who), None)
    set_look(parts, side, preset["values"] if preset else None)
    if preset:
        rig.scale = (1.0 + preset["values"][1] * 0.07,) * 3      # (the height: the rig's scale, HumanLookRules)
    for o in parts.values():
        o.color = (*colour_of(o.name), 1.0)
    return rig, parts, preset


def set_look(parts, side, values, extra=None):
    """The shape keys of a look: values in the sidecar's order (sex, height, the parameters…), then `extra` on top."""
    w = {}
    if values:
        w["sex"] = values[0]
        for name, v in zip(side["params"], values[2:]):
            if v > 0:
                w[name + "+"] = v
            elif v < 0:
                w[name + "-"] = -v
    for k, v in (extra or {}).items():
        base = k.rstrip("+-")
        w.pop(base + "+", None)
        w.pop(base + "-", None)
        if k == "sex":
            w["sex"] = v
        elif k.endswith(("+", "-")):                    # (a shape's end by its name: to_extra's)
            w[k] = abs(v)
        elif v > 0:
            w[base + "+"] = v
        elif v < 0:
            w[base + "-"] = -v
    for o in parts.values():
        keys = o.data.shape_keys
        if not keys:
            continue
        for kb in keys.key_blocks[1:]:
            kb.slider_min, kb.slider_max = 0.0, 1.0
            kb.value = float(min(1.0, max(0.0, w.get(kb.name, 0.0))))


# --------------------------------------------------------------------------- the poses (TZ 13)

def _arms(P, fwd=0, spread=0, out=11, elbow=14, twist=-8, sides="LR"):
    for s in sides:
        P.reach(s, fwd=fwd, spread=spread, twist=twist, out=out)
        P.bend(f"forearm.{s}", fwd=elbow)
        P.relax(s, fwd=7)


def _legs(P, thigh=0, knee=0, out=0, which="LR"):
    for s in which:
        P.bend(f"thigh.{s}", fwd=thigh, out=out)
        P.bend(f"shin.{s}", fwd=-knee)
        P.sole(s, out=out)


def _hand(P, s, curl=0, thumb=0, spread=0, point=False, pinch=False):
    if point:
        for f, c in (("index", 0), ("middle", curl), ("ring", curl), ("little", curl)):
            for i, sh in enumerate(anim.CURL):
                P.bend(f"{f}.{i + 1}.{s}", fwd=c * sh)
    elif pinch:
        for i, sh in enumerate(anim.CURL):
            P.bend(f"index.{i + 1}.{s}", fwd=48 * sh)
        for f in ("middle", "ring", "little"):
            for i, sh in enumerate(anim.CURL):
                P.bend(f"{f}.{i + 1}.{s}", fwd=25 * sh)
    else:
        P.bend(f"fingers.{s}", fwd=curl, out=spread)
    P.bend(f"thumb.{s}", fwd=thumb)


UPPER = {
    "arms_down": lambda P: _arms(P),
    "arms_fwd_45": lambda P: _arms(P, fwd=45, out=0),
    "arms_fwd_90": lambda P: _arms(P, fwd=90, out=0),
    "arms_fwd_135": lambda P: _arms(P, fwd=135, out=0),
    "arms_side_90": lambda P: _arms(P, fwd=0, out=90, twist=0),
    "arms_overhead": lambda P: _arms(P, fwd=170, out=8),
    "hand_behind_head": lambda P: (_arms(P, sides="R"), P.reach("L", fwd=150, spread=55, twist=30), P.bend("forearm.L", fwd=135), P.relax("L")),
    "arm_across_chest": lambda P: (_arms(P, sides="R"), P.reach("L", fwd=85, spread=-45, girdle=True), P.bend("forearm.L", fwd=40), P.relax("L")),
    "shrug": lambda P: (_arms(P), P.bend("shoulder.L", out=18), P.bend("shoulder.R", out=18)),
    "shoulders_down": lambda P: (_arms(P), P.bend("shoulder.L", out=-8), P.bend("shoulder.R", out=-8)),
    "elbow_90": lambda P: _arms(P, fwd=10, elbow=90, twist=-20),
    "elbow_130": lambda P: _arms(P, fwd=20, elbow=130, twist=-20),
    "forearm_twist": lambda P: (_arms(P, fwd=10, elbow=90, twist=-20), P.bend("forearm.L", twist=-75), P.bend("forearm.R", twist=75)),
}
HANDS = {
    "hand_open": lambda P: (_arms(P, fwd=40, elbow=60), _hand(P, "L", curl=-5, spread=4), _hand(P, "R", curl=-5, spread=4)),
    "hand_fist": lambda P: (_arms(P, fwd=40, elbow=60), _hand(P, "L", curl=95, thumb=45), _hand(P, "R", curl=95, thumb=45)),
    "hand_pinch": lambda P: (_arms(P, fwd=40, elbow=60), _hand(P, "L", pinch=True, thumb=30), _hand(P, "R", pinch=True, thumb=30)),
    "hand_point": lambda P: (_arms(P, fwd=40, elbow=60), _hand(P, "L", point=True, curl=95, thumb=40), _hand(P, "R", point=True, curl=95, thumb=40)),
    "hand_grip": lambda P: (_arms(P, fwd=40, elbow=60), _hand(P, "L", curl=70, thumb=30), _hand(P, "R", curl=70, thumb=30)),
}
LOWER = {
    "stand": lambda P: (_arms(P), P.stand()),
    "step": lambda P: (_arms(P), _legs(P, thigh=28, knee=10, which="L"), _legs(P, thigh=-16, knee=8, which="R"), P.stand()),
    "wide_step": lambda P: (_arms(P), _legs(P, thigh=42, knee=18, which="L"), _legs(P, thigh=-26, knee=6, which="R"), P.stand()),
    "knee_90": lambda P: (_arms(P), _legs(P, thigh=60, knee=90, which="L"), P.stand("R")),
    "deep_squat": lambda P: (_arms(P, fwd=40, elbow=30), P.lean("hips", fwd=30), P.lean("spine", fwd=10), _legs(P, thigh=115, knee=140, out=14), P.stand()),
    "sit_90": lambda P: (_arms(P, fwd=30, elbow=50), _legs(P, thigh=90, knee=90, out=6), P.stand()),
    "leg_raise": lambda P: (_arms(P), _legs(P, thigh=85, knee=20, which="L"), P.stand("R")),
    "legs_together": lambda P: (_arms(P), _legs(P, thigh=0, out=-6), P.stand()),
    "wide_stance": lambda P: (_arms(P), _legs(P, thigh=0, out=22), P.stand()),
}
TRUNK = {
    "bow": lambda P: (_arms(P, fwd=20), P.lean("hips", fwd=15), P.lean("spine", fwd=25), P.lean("chest", fwd=20), P.stand()),
    "side_bend": lambda P: (_arms(P), P.lean("spine", side_=15), P.lean("chest", side_=15), P.stand()),
    "twist": lambda P: (_arms(P), P.lean("spine", turn=14), P.lean("chest", turn=26), P.stand()),
    "crunch": lambda P: (_arms(P, fwd=30, elbow=60), P.lean("spine", fwd=30), P.lean("chest", fwd=25), P.lean("neck", fwd=15), P.stand()),
}
# the takes, by frames worth looking at (the start, the quarters: the middle of a step, a hand on its rung…)
TAKES = {"Idle": (1, 61, 121, 181), "Walk": (1, 9, 17, 25), "Run": (1, 6, 12, 17), "CrouchIdle": (1, 46), "CrouchWalk": (1, 8, 16, 23),
         "Down": (1,), "Sit": (1, 46), "Climb": (1, 13, 25, 37), "Terminal": (1, 31, 61, 91), "Work": (1, 23, 46, 68)}
GROUPS = {"upper": UPPER, "hands": HANDS, "lower": LOWER, "trunk": TRUNK}
REGIONS = {"upper": ["shoulder", "elbow", "neck"], "hands": ["hand", "cuff"], "lower": ["knee", "crotch", "ankle"], "trunk": ["torso", "crotch"],
           "takes": ["full", "shoulder", "neck", "elbow", "knee", "ankle"]}


def poses_wanted():
    want = ARGS.get("poses", "all").split(",")
    out = []
    for gname, g in GROUPS.items():
        for name, fn in g.items():
            if "all" in want or gname in want or name in want:
                out.append((name, gname, fn, None))
    for take, frames in TAKES.items():
        if "all" in want or "takes" in want or take in want:
            for f in frames:
                out.append((f"{take}_{f:03d}", "takes", take, f))
    return out


def pose(rig, P, fn, take, frame):
    if take is None or callable(fn):
        rig.animation_data_create()
        rig.animation_data.action = None
        P.clear()
        fn(P)
        P.apply()
    else:
        act = next(a for a in bpy.data.actions if a.name.endswith("|" + fn))
        rig.animation_data_create()
        rig.animation_data.action = act
        bpy.context.scene.frame_set(frame)
    bpy.context.view_layer.update()


def rest(rig, P):
    rig.animation_data_create()
    rig.animation_data.action = None
    P.clear()
    P.apply()
    bpy.context.view_layer.update()


# --------------------------------------------------------------------------- measures

def posed(obj):
    """World positions of a part's vertices as deformed (shapes and skeleton)."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(dg)
    me = ev.to_mesh()
    co = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", co)
    ev.to_mesh_clear()
    co = co.reshape(-1, 3)
    m = np.array(obj.matrix_world)
    return co @ m[:3, :3].T + m[:3, 3]


def topology(obj):
    edges = np.empty(len(obj.data.edges) * 2, int)
    obj.data.edges.foreach_get("vertices", edges)
    tris = [tuple(p.vertices) for p in obj.data.polygons if len(p.vertices) == 3]
    return edges.reshape(-1, 2), np.array(tris, int).reshape(-1, 3)


def _areas(co, tris):
    a, b, c = co[tris[:, 0]], co[tris[:, 1]], co[tris[:, 2]]
    n = np.cross(b - a, c - a)
    return 0.5 * np.linalg.norm(n, axis=1), n


def deformation(rest_co, co, edges, tris, cloth=False):
    """How a part's mesh bore the pose against its own rest (with the same shapes): edges stretched past 1.6× (skin)
    or 1.35× (cloth, which barely stretches) or squeezed under 0.45×, triangles collapsed under 15 % of their area or
    turned over (their normal more than 120° off the rest one carried by the skin's turn is not measurable alone: a
    collapse is), the worst edge."""
    l0 = np.linalg.norm(rest_co[edges[:, 0]] - rest_co[edges[:, 1]], axis=1)
    l1 = np.linalg.norm(co[edges[:, 0]] - co[edges[:, 1]], axis=1)
    ok = l0 > 1e-6
    r = np.where(ok, l1 / np.maximum(l0, 1e-9), 1.0)
    over = 1.35 if cloth else 1.6
    a0, n0 = _areas(rest_co, tris) if len(tris) else (np.zeros(0), None)
    a1, n1 = _areas(co, tris) if len(tris) else (np.zeros(0), None)
    collapsed = int(((a1 < 0.15 * a0) & (a0 > 1e-8)).sum()) if len(tris) else 0
    return dict(stretched=int((r > over).sum()), squeezed=int((r < 0.45).sum()), worst=round(float(r.max()), 2) if len(r) else 1.0,
                least=round(float(r.min()), 2) if len(r) else 1.0, collapsed=collapsed,
                bad_verts=np.unique(edges[(r > over) | (r < 0.45)].ravel()).tolist()[:4000])


def bvh_of(co, tris):
    return BVHTree.FromPolygons([tuple(map(float, v)) for v in co], [tuple(map(int, t)) for t in tris], epsilon=0.0)


def inside(bvh, pts, reach=0.04, margin=0.0005):
    """Whether each point is under the surface of a garment (behind its nearest face, within `reach`; `margin`: how
    far out of it a point may stand and still count as under it — a visible poke is more than a millimetre and a half)."""
    out = np.zeros(len(pts), bool)
    for i, p in enumerate(pts):
        hit = bvh.find_nearest(Vector(p), reach)
        if hit[0] is not None:
            out[i] = (Vector(p) - hit[0]).dot(hit[1]) < margin
        else:
            out[i] = reach > 0.05                                   # (far from every face: lost, counted as out only at rest)
    return out


POKE = 0.0015           # a vertex of an inner layer this far out of the outer one shows through it


# which layers lie under which: (inner part, outer part, where on the inner one — a test on its rest positions)
LAYERS = [("AccentHead", "BodyClothes.top", lambda p: p[:, 2] < 1.52),                 # the neck in the collar, the forearms in the sleeves
          ("Outfit.bottom", "BodyClothes.top", lambda p: p[:, 2] > 0.80),              # the waistband under a top
          ("Outfit.bottom", "Outfit.top", lambda p: p[:, 2] > 0.80),
          ("Outfit.feet", "Outfit.bottom", lambda p: p[:, 2] > 0.06)]                  # a boot's shaft in the trousers


def layers(parts, rest_cos, cos, tris_of, covered):
    """Vertices of an inner layer covered by the outer one at rest and out of it in the pose (or with the shapes)."""
    out = {}
    for inner, outer, where in LAYERS:
        if inner not in parts or outer not in parts:
            continue
        key = f"{inner}>{outer}"
        if key not in covered:
            r = rest_cos[inner]
            sel = np.nonzero(where(r))[0]
            ins = inside(bvh_of(rest_cos[outer], tris_of[outer]), r[sel])
            covered[key] = sel[ins]
        idx = covered[key]
        if len(idx) == 0:
            continue
        now = inside(bvh_of(cos[outer], tris_of[outer]), cos[inner][idx], reach=0.06, margin=POKE)
        # a layer between the two hides it still (the skin out of a vest's V but in the shirt's collar under it), where
        # it covered the vertex at rest too (not a hoodie's drawstrings lying on the outside)
        for mid in (m for m in parts if m.split(".")[1:] == outer.split(".")[1:] and m not in (inner, outer)):
            if f"{inner}>{mid}@" not in covered:
                covered[f"{inner}>{mid}@"] = inside(bvh_of(rest_cos[mid], tris_of[mid]), rest_cos[inner][idx])
            was = covered[f"{inner}>{mid}@"]
            check = ~now & was
            if check.any():
                hid = inside(bvh_of(cos[mid], tris_of[mid]), cos[inner][idx][check], reach=0.06, margin=POKE)
                now[np.nonzero(check)[0][hid]] = True
        out[key] = dict(covered=int(len(idx)), out=int((~now).sum()), verts=idx[~now].tolist()[:2000])
    return out


def ankle(parts, cos, rig):
    """How far the trousers' hem reaches down over the shoe along the shin, each leg (negative: a gap of bare air)."""
    if "Outfit.bottom" not in parts or "Outfit.feet" not in parts:
        return {}
    res = {}
    for sd, s in (("L", 1), ("R", -1)):
        pb = rig.pose.bones[f"shin.{sd}"]
        a = np.array(rig.matrix_world @ pb.head)
        b = np.array(rig.matrix_world @ pb.tail)
        u = (b - a) / np.linalg.norm(b - a)                      # down the shin
        t = cos["Outfit.bottom"]
        f = cos["Outfit.feet"]
        mine_t = t[(t[:, 0] * s > 0)]
        mine_f = f[(f[:, 0] * s > 0)]
        if not len(mine_t) or not len(mine_f):
            continue
        hem = float(((mine_t - a) @ u).max())                    # the trousers' lowest along the shin
        top = float(((mine_f - a) @ u).min())                    # the shoe's highest
        res[sd] = round((hem - top) * 1000, 1)                   # mm of overlap
    return res


DOMINANT = {}


def dominant(obj):
    """Each vertex's strongest bone's name (cached per part)."""
    if obj.name not in DOMINANT:
        names = [g.name for g in obj.vertex_groups]
        out = []
        for v in obj.data.vertices:
            g = max(v.groups, key=lambda g: g.weight, default=None)
            out.append(names[g.group] if g is not None else "-")
        DOMINANT[obj.name] = out
    return DOMINANT[obj.name]


def where(obj, verts, top=3):
    """The bones most of these vertices follow: 'bone:count, …'."""
    if not len(verts):
        return ""
    dom = dominant(obj)
    count = {}
    for i in verts:
        count[dom[i]] = count.get(dom[i], 0) + 1
    return ", ".join(f"{k}:{v}" for k, v in sorted(count.items(), key=lambda kv: -kv[1])[:top])


def weights_audit(obj):
    me = obj.data
    names = [g.name for g in obj.vertex_groups]
    n = len(me.vertices)
    counts = np.zeros(n, int)
    sums = np.zeros(n)
    wmax = np.zeros(n)
    wrong_side = 0
    co = np.empty(n * 3)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    for v in me.vertices:
        for g in v.groups:
            if g.weight > 1e-4:
                counts[v.index] += 1
                sums[v.index] += g.weight
                wmax[v.index] = max(wmax[v.index], g.weight)
                nm = names[g.group]
                if (nm.endswith(".L") and co[v.index, 0] < -0.02) or (nm.endswith(".R") and co[v.index, 0] > 0.02):
                    if g.weight > 0.01:
                        wrong_side += 1
    hist = {str(k): int((counts == k).sum()) for k in range(0, 6)}
    hist["5+"] = int((counts >= 5).sum())
    # neighbours' weight jumps: the largest change of any bone's weight across an edge (a seam where it is not a part's edge)
    edges = np.empty(len(me.edges) * 2, int)
    me.edges.foreach_get("vertices", edges)
    edges = edges.reshape(-1, 2)
    W = np.zeros((n, len(names)))
    for v in me.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    jump = np.abs(W[edges[:, 0]] - W[edges[:, 1]]).max(1) if len(edges) else np.zeros(0)
    return dict(influences=hist, unweighted=int((counts == 0).sum()), over_four=int((counts > 4).sum()),
                sum_min=round(float(sums[counts > 0].min()) if (counts > 0).any() else 0, 4),
                sum_max=round(float(sums.max()), 4), off_one=int((np.abs(sums - 1) > 0.01).sum()),
                max_weight_min=round(float(wmax[counts > 0].min()) if (counts > 0).any() else 0, 3),
                other_side=wrong_side, jumps_over_0_5=int((jump > 0.5).sum()), jumps_over_0_8=int((jump > 0.8).sum()))


# --------------------------------------------------------------------------- the pictures

def region(rig, name):
    """(target, span, views) of a region as the pose has put it: views are directions to the camera."""
    def at(bone, t=0.0):
        pb = rig.pose.bones[bone]
        h, tl = rig.matrix_world @ pb.head, rig.matrix_world @ pb.tail
        return h + (tl - h) * t
    if name == "full":
        return at("hips") * 0 + Vector((0, 0, 0.9 * rig.scale.z)), 2.0, [("front", (0, -1, 0.05)), ("3/4", (0.7, -0.7, 0.15)), ("side", (1, 0, 0.05)), ("back", (0, 1, 0.05))]
    if name == "shoulder":
        return at("upper_arm.L", 0.05), 0.42, [("front", (0.2, -1, 0.1)), ("side", (1, -0.1, 0.1)), ("back", (0.2, 1, 0.15)),
                                                ("top", (0.3, 0.1, 1)), ("armpit", (0.75, -0.35, -0.55))]
    if name == "elbow":
        return at("forearm.L"), 0.30, [("front", (0.2, -1, 0.0)), ("out", (1, 0, 0.1)), ("back", (0.2, 1, 0.1)), ("in", (-0.4, -0.6, -0.5))]
    if name == "neck":
        return at("neck", 0.1), 0.34, [("front", (0, -1, 0.1)), ("3/4", (0.7, -0.7, 0.2)), ("side", (1, 0, 0.1)), ("back", (0.2, 1, 0.2))]
    if name == "hand":
        return at("hand.L", 0.9), 0.26, [("back", (0.9, -0.2, 0.2)), ("palm", (-0.9, -0.2, -0.2)), ("thumb", (0, -1, 0.1)), ("tips", (0.3, -0.4, -0.9))]
    if name == "cuff":
        return at("hand.L", 0.0), 0.20, [("front", (0.2, -1, 0.0)), ("out", (1, 0, 0.1)), ("back", (0.2, 1, 0.1)), ("in", (-0.6, -0.4, -0.3))]
    if name == "knee":
        return at("shin.L"), 0.40, [("front", (0, -1, 0.1)), ("out", (1, 0, 0.1)), ("back", (0, 1, 0.1)), ("in", (-1, -0.3, 0.1))]
    if name == "crotch":
        return at("thigh.L", 0.15) * 0.5 + at("thigh.R", 0.15) * 0.5, 0.48, [("front", (0, -1, 0.0)), ("below", (0, -0.6, -0.8)), ("back", (0, 1, 0.0)), ("side", (1, 0, 0))]
    if name == "ankle":
        return at("foot.L"), 0.30, [("front", (0.1, -1, 0.15)), ("out", (1, 0, 0.15)), ("back", (0, 1, 0.2)), ("in", (-1, -0.2, 0.15))]
    if name == "torso":
        return at("chest", 0.2), 0.85, [("front", (0, -1, 0.05)), ("3/4", (0.7, -0.7, 0.15)), ("side", (1, 0, 0.05)), ("back", (0, 1, 0.05))]
    if name == "head":
        return at("head", 0.4), 0.32, [("front", (0, -1, 0.0)), ("3/4", (0.65, -0.75, 0.05)), ("profile", (1, 0, 0)), ("below", (0.2, -0.6, -0.7))]
    raise KeyError(name)


def shots_of(rig, names):
    out = []
    for name in names:
        target, span, views = region(rig, name)
        out += [(f"{name} {v}", d, tuple(target), span) for v, d in views]
    return out


def render(path, objs, rig, regions):
    """One row per region: <path stem>__<region>.png."""
    stem, ext = os.path.splitext(path)
    for name in regions:
        view.sheet(f"{stem}__{name}{ext}", objs, shots=shots_of(rig, [name]), width=TILE, height=TILE if name != "full" else int(TILE * 1.6))


# --------------------------------------------------------------------------- the curated worst cases (TZ 11.2)

WORST = {
    "shoulders+limbs+": {"shoulders": 1, "limbs": 1}, "shoulders-limbs-": {"shoulders": -1, "limbs": -1},
    "neck-shoulders+": {"neck": -1, "shoulders": 1}, "neck-shoulders-": {"neck": -1, "shoulders": -1},
    "waist-belly+": {"waist": -1, "belly": 1}, "waist+belly+": {"waist": 1, "belly": 1},
    "chest+waist-": {"chest": 1, "waist": -1}, "hips+limbs-": {"hips": 1, "limbs": -1}, "hips-limbs+": {"hips": -1, "limbs": 1},
    "face_len+chin_fwd+": {"face_len": 1, "chin_fwd": 1}, "face_len-chin_fwd-": {"face_len": -1, "chin_fwd": -1},
    "face_len+nose_len+": {"face_len": 1, "nose_len": 1}, "face_len-nose_len-": {"face_len": -1, "nose_len": -1},
    "jaw_w+chin_w-": {"jaw_w": 1, "chin_w": -1}, "jaw_w-chin_w+": {"jaw_w": -1, "chin_w": 1},
    "eye_size+eye_open+": {"eye_size": 1, "eye_open": 1}, "eye_size-eye_open-": {"eye_size": -1, "eye_open": -1},
    "eye_size+eye_deep-": {"eye_size": 1, "eye_deep": -1}, "eye_size-eye_deep+": {"eye_size": -1, "eye_deep": 1},
    "eye_tilt+eye_z+": {"eye_tilt": 1, "eye_z": 1}, "eye_tilt-eye_z-": {"eye_tilt": -1, "eye_z": -1},
    "mouth_w+lips+": {"mouth_w": 1, "lips": 1}, "mouth_w-lips-": {"mouth_w": -1, "lips": -1},
    "sex_full": {"sex": 1, "shoulders": 1, "hips": 1, "waist": -1}, "sex_soft": {"sex": 1, "soft": 1, "belly": 1},
}
BODY = ["shoulders", "chest", "waist", "belly", "hips", "limbs", "neck", "soft", "sex"]


def to_extra(d):
    return {(k if k == "sex" else (k + ("+" if v > 0 else "-"))): (abs(v) if k != "sex" else v) for k, v in d.items()}


# --------------------------------------------------------------------------- the weights anew (A/B without a rebuild)

def reweight(parts):
    """The parts' weights recomputed by human.py's rules of now on the game meshes as they are (the base's shape, at
    rest): the same geometry with the old weights (as built) and the new ones — the weights' A/B (TZ 10.3)."""
    import human as H
    from humanlib import arm, trunk
    from humanlib.body import Build
    H.FIGURE = Build()
    seg = {n: (np.array(a), np.array(b)) for n, (a, b) in anim.bone_segments().items()}
    for name, o in parts.items():
        if name.startswith(("Hair", "Brows", "Sclera", "Outfit.hair", "Outfit.beard", "Outfit.head", "Outfit.eyes", "EyeDetails.head", "EyeDetails.eyes")):
            continue
        keys = o.data.shape_keys
        co = np.empty(len(o.data.vertices) * 3)
        (keys.key_blocks[0].data if keys else o.data.vertices).foreach_get("co", co)
        pts = co.reshape(-1, 3)
        had = sorted({o.vertex_groups[g.group].name for v in o.data.vertices for g in v.groups if g.weight > 1e-4})
        bones = [b for b in had if not b.startswith(("forearm_twist", "upper_arm_half"))]
        if name == "AccentHead":
            head = (np.abs(pts[:, 0]) < 0.16) & (pts[:, 2] > 1.38)
            w = {k: np.zeros(len(pts)) for k in seg}
            hw = H.head_weights(pts[head])
            for k, v in hw.items():
                w[k][head] = v
            for sd, sg in (("L", 1), ("R", -1)):
                mine = ~head & (pts[:, 0] * sg > 0)
                hw = H.cuff_weights(pts[mine], H.hand_weights(pts[mine], sd), seg, sd)
                for k, v in hw.items():
                    w[k][mine] = v
            w = {k: v for k, v in w.items() if v.any()}
            for sd in "LR":
                w = arm.twist_split(w, pts, sd)
        else:
            class _P:
                pass
            pc = _P()
            pc.part, pc.bones = name.split(".")[0], bones
            pc.name = "trousers" if name == "Outfit.bottom" else ("shoe.L" if name == "Outfit.feet" else name)
            w = H.part_weights(pc, pts, seg)
        for g in list(o.vertex_groups):
            o.vertex_groups.remove(g)
        for b in rig_bones:
            o.vertex_groups.new(name=b)
        build.assign(o, w)
        print(f"DIAG reweighted {name}")


rig_bones = []


# --------------------------------------------------------------------------- the run

def run_who(who):
    t0 = time.time()
    rig, parts, preset = dress(who)
    rig_bones[:] = [b.name for b in rig.data.bones]
    if "reweight" in FLAGS:
        reweight(parts)
    side = json.load(open(os.path.join(MODELS, "human_base.json")))
    P = anim.Poser(rig)
    folder = os.path.join(OUT, who)
    os.makedirs(folder, exist_ok=True)
    shown = [o for o in parts.values() if not o.hide_render]
    report = {"who": who, "models": MODELS, "preset": preset["values"] if preset else None, "audit": {}, "poses": {}, "shapes": {}}
    rest(rig, P)
    for o in parts.values():
        if o.hide_render:
            continue
        r = build.audit_report(o, open_ok=o.name.startswith(("Hair", "Brows", "Outfit.hair", "Outfit.beard")))
        r["weights"] = weights_audit(o)
        report["audit"][o.name] = r
    topo = {n: topology(o) for n, o in parts.items()}
    tris_of = {n: t[1] for n, t in topo.items()}
    rest_cos = {n: posed(o) for n, o in parts.items() if not o.hide_render}
    covered = {}
    if SHEETS and "shapes" not in ARGS:
        render(os.path.join(folder, "00_rest.png"), shown, rig, ["full", "head", "shoulder", "ankle"])
    measured = [n for n in rest_cos if not n.startswith(("Hair", "Brows", "Outfit.hair", "Outfit.beard", "Sclera"))]
    if "shapes" not in ARGS:
        for name, group, fn, frame in poses_wanted():
            pose(rig, P, fn, group if group == "takes" else None, frame)
            cos = {n: posed(parts[n]) for n in rest_cos}
            m = {"parts": {}, "layers": layers(parts, rest_cos, cos, tris_of, covered), "ankle": ankle(parts, cos, rig)}
            for n in measured:
                m["parts"][n] = deformation(rest_cos[n], cos[n], topo[n][0], tris_of[n], cloth=n.startswith(("BodyClothes", "Outfit")))
                m["parts"][n]["where"] = where(parts[n], m["parts"][n]["bad_verts"])
            for k, v in m["layers"].items():
                v["where"] = where(parts[k.split(">")[0]], v["verts"])
                v.pop("verts", None)
            report["poses"][name] = m
            if SHEETS:
                render(os.path.join(folder, f"{name}.png"), shown, rig, REGIONS[group])
            print(f"DIAG {who} {name}: " + ", ".join(f"{k} {v['out']}/{v['covered']}" for k, v in m["layers"].items())
                  + f" | ankle {m['ankle']} | stretched " + ", ".join(f"{n}:{d['stretched']}/{d['worst']}" for n, d in m["parts"].items() if d["stretched"] or d["collapsed"]))
    else:
        mode = ARGS["shapes"]
        if mode == "worst":
            cases = WORST
        elif mode == "pairs":
            cases = {}
            for i, a in enumerate(BODY):
                for b in BODY[i + 1:]:
                    for sa in (-1, 1):
                        for sb in (-1, 1):
                            if (a == "sex" and sa < 0) or (b == "sex" and sb < 0):
                                continue
                            cases[f"{a}{'+' if sa > 0 else '-'}{b}{'+' if sb > 0 else '-'}"] = {a: sa, b: sb}
        else:
            cases = {"custom": {kv.split(":")[0]: float(kv.split(":")[1]) for kv in mode.split(";")}}
        poses = [("rest", None), ("arms_overhead", UPPER["arms_overhead"]), ("elbow_130", UPPER["elbow_130"]), ("deep_squat", LOWER["deep_squat"])]
        for cname, case in cases.items():
            set_look(parts, side, preset["values"] if preset else None, to_extra(case))
            rest(rig, P)
            base_cos = {n: posed(parts[n]) for n in rest_cos}
            # the shapes against the preset's rest: what the sliders themselves tear (a spike, a squeezed band)
            res = {"shape": {n: deformation(rest_cos[n], base_cos[n], topo[n][0], tris_of[n], cloth=False) for n in measured},
                   "layers": layers(parts, rest_cos, base_cos, tris_of, covered), "ankle": ankle(parts, base_cos, rig), "poses": {}}
            for pname, fn in poses[1:]:
                pose(rig, P, fn, None, None)
                cos = {n: posed(parts[n]) for n in rest_cos}
                res["poses"][pname] = {"layers": layers(parts, rest_cos, cos, tris_of, covered), "ankle": ankle(parts, cos, rig),
                                       "parts": {n: deformation(base_cos[n], cos[n], topo[n][0], tris_of[n], cloth=n.startswith(("BodyClothes", "Outfit")))
                                                 for n in measured}}
                if SHEETS and mode != "pairs":
                    render(os.path.join(folder, f"shape_{cname}_{pname}.png"), shown, rig, ["full"] if pname != "elbow_130" else ["shoulder", "elbow"])
            if SHEETS and mode != "pairs":
                rest(rig, P)
                face = any(k in case for k in ("face_len", "chin_fwd", "nose_len", "jaw_w", "chin_w", "eye_size", "eye_open", "eye_deep", "eye_tilt", "eye_z", "mouth_w", "lips"))
                render(os.path.join(folder, f"shape_{cname}_rest.png"), shown, rig, ["head"] if face else ["full", "shoulder"])
            report["shapes"][cname] = res
            worst = max((d["worst"] for d in res["shape"].values()), default=1)
            print(f"DIAG {who} shape {cname}: worst stretch {worst}, layers " + ", ".join(
                f"{k} {v['out']}" for k, v in res["layers"].items()) + " | " + " ".join(
                f"{p}:" + ",".join(f"{k} {v['out']}" for k, v in r["layers"].items()) for p, r in res["poses"].items()))
    for p in report["poses"].values():                          # (the lists of vertices: kept for the overlay, not the summary)
        for d in p["parts"].values():
            d.pop("bad_verts", None)
    with open(os.path.join(folder, "metrics.json" if "shapes" not in ARGS else f"shapes_{ARGS['shapes'] if ARGS['shapes'] in ('worst', 'pairs') else 'custom'}.json"), "w") as f:
        json.dump(report, f, indent=1)
    print(f"DIAG {who} done in {time.time() - t0:.0f} s")


for w in WHO:
    run_who(w)
