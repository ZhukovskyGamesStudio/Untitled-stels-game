"""The humans' regression stand: the game's own files (human_base.fbx and the wardrobe's items, as the game dresses a
department), the department's preset, the diagnostic poses, every frame of the takes, sweeps of each joint — measured.
Pictures are for a person to look at: no verdict here is taken from one.

Run (all of it, the tests first, the people side by side: Tools/human_quality.sh):
  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_diag.py -- <run folder>
      [who=backend,qa,sysadmin,designer,base] [models=<folder>] [outfit=<item>,…: these in place of the department's own]
      [poses=<names>|upper|hands|lower|trunk|takes|<take>|sweeps|combos|all] [frames=all|key: every frame of a take or the few of KEY_FRAMES]
      [shapes=worst|single|pairs|random:<count>|<slider>:<value>;…] [seed=<n>]
      [reweight=preset|base]   the weights by human.py's rules of now (HUMAN_WEIGHTS picks the rules): on the character's
                               own Build and shape, or on the base's — what a rebuild would ship (human_look.reweight)
      [sheets] [tile=360]      the fixed close-ups of the diagnostic poses (debug/sheets)
  … human_diag.py -- <run folder> repro=<failure id>,…|top:<count>
      each failure brought back: the figure, its sliders, the pose; measured again (the number must be the same), saved
      as debug/<id>.blend with the place marked, and pictured from fixed cameras

Writes <run folder>/people/<who>.json (and weights/, poses/, shapes/); human_diag_summary.py <run folder> joins them.
What is measured and how: humanlib/measure.py; its proofs: human_diag_test.py; what is not measured: Docs/HumanQuality.md.
"""
import hashlib
import json
import math
import os
import subprocess
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import human_look  # noqa: E402
from human_diag_summary import METRICS  # noqa: E402
from humanlib import anim, body, build, measure, morph, view  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv and "=" not in argv[0] else os.path.abspath("Logs/human_quality/run")
ARGS = {a.split("=", 1)[0]: a.split("=", 1)[1] for a in argv if "=" in a}
FLAGS = {a for a in argv if "=" not in a}
MODELS = os.path.abspath(ARGS.get("models", "Assets/_Game/Art/Models/Humans"))
WHO = ARGS.get("who", "backend,qa,sysadmin,designer").split(",")
TILE = int(ARGS.get("tile", "360"))
SEED = int(ARGS.get("seed", "1"))
SHEETS = "sheets" in FLAGS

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


# --------------------------------------------------------------------------- the poses

def _arms(P, fwd=0, spread=0, out=11, elbow=14, twist=-8, sides="LR"):
    for s in sides:
        P.reach(s, fwd=fwd, spread=spread, twist=twist, out=out)
        P.bend(f"forearm.{s}", fwd=elbow)
        P.relax(s, fwd=7)


def _legs(P, thigh=0, knee=0, out=0, which="LR", flat=True):
    for s in which:
        P.bend(f"thigh.{s}", fwd=thigh, out=out)
        P.bend(f"shin.{s}", fwd=-knee)
        if flat:                                                        # (the sole on the floor; not: the foot straight on its shin)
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
    "leg_raise": lambda P: (_arms(P), _legs(P, thigh=85, knee=20, which="L", flat=False), P.stand("R")),
    "legs_together": lambda P: (_arms(P), _legs(P, thigh=0, out=-6), P.stand()),
    "wide_stance": lambda P: (_arms(P), _legs(P, thigh=0, out=22), P.stand()),
}
TRUNK = {
    "bow": lambda P: (_arms(P, fwd=20), P.lean("hips", fwd=15), P.lean("spine", fwd=25), P.lean("chest", fwd=20), P.stand()),
    "side_bend": lambda P: (_arms(P), P.lean("spine", side_=15), P.lean("chest", side_=15), P.stand()),
    "twist": lambda P: (_arms(P), P.lean("spine", turn=14), P.lean("chest", turn=26), P.stand()),
    "crunch": lambda P: (_arms(P, fwd=30, elbow=60), P.lean("spine", fwd=30), P.lean("chest", fwd=25), P.lean("neck", fwd=15), P.stand()),
}
# the takes' frames worth a picture (the start, the quarters: the middle of a step, a hand on its rung…); measured: all
KEY_FRAMES = {"Idle": (1, 61, 121, 181), "Walk": (1, 9, 17, 25), "Run": (1, 6, 12, 17), "CrouchIdle": (1, 46), "CrouchWalk": (1, 8, 16, 23),
         "Down": (1,), "Sit": (1, 46), "Climb": (1, 13, 25, 37), "Terminal": (1, 31, 61, 91), "Work": (1, 23, 46, 68)}
GROUPS = {"upper": UPPER, "hands": HANDS, "lower": LOWER, "trunk": TRUNK}
REGIONS = {"upper": ["shoulder", "elbow", "neck"], "hands": ["hand", "cuff"], "lower": ["knee", "crotch", "ankle"], "trunk": ["torso", "crotch"],
           "takes": ["full", "shoulder", "neck", "elbow", "knee", "ankle"]}

# each joint through its range alone (degrees; None: as far as the takes go, measured off them), STEP by STEP, then degree
# by degree where a defect comes in
STEP = 5
SWEEPS = {
    "shoulder_fwd": ((-90, 150), lambda P, a: _arms(P, fwd=a, out=11 * max(0.0, 1 - abs(a) / 30))),
    "shoulder_side": ((0, 150), lambda P, a: _arms(P, fwd=0, out=a, twist=0)),
    "elbow": ((0, 140), lambda P, a: _arms(P, fwd=15, elbow=a, twist=-20)),
    "forearm_twist": (None, lambda P, a: (_arms(P, fwd=10, elbow=90, twist=-20), P.bend("forearm.L", twist=a), P.bend("forearm.R", twist=a))),
    "hip": ((-30, 115), lambda P, a: (_arms(P), _legs(P, thigh=a, which="L", flat=False), P.stand("R"))),
    "knee": ((0, 140), lambda P, a: (_arms(P), _legs(P, thigh=0.5 * a, knee=a, which="L", flat=False), P.stand("R"))),
    "ankle": (None, lambda P, a: (_arms(P), P.bend("foot.L", fwd=a), P.bend("foot.R", fwd=a))),
}
COMBOS = {f"arm_{f}_elbow_{e}": (lambda P, f=f, e=e: _arms(P, fwd=f, out=0, elbow=e)) for f in (0, 45, 90, 135) for e in (0, 70, 140)}
COMBOS.update({f"hip_{h}_knee_{k}": (lambda P, h=h, k=k: (_arms(P, fwd=20), _legs(P, thigh=h, knee=k, out=6, flat=False), P.stand())) for h in (0, 60, 115) for k in (0, 70, 140)})
GROUPS["combos"] = COMBOS


def take_of(name):
    return next(a for a in bpy.data.actions if a.name.endswith("|" + name))


def wanted():
    """[(pose name, group)] of the diagnostic poses and the takes' frames asked for."""
    want = set(ARGS.get("poses", "all").split(","))
    out = [("rest", "rest")]
    for gname, g in GROUPS.items():
        out += [(name, gname) for name in g if {"all", gname, name} & want]
    for take, key in KEY_FRAMES.items():
        if {"all", "takes", take} & want:
            last = int(take_of(take).frame_range[1])
            out += [(f"{take}_{f:03d}", "takes") for f in (key if ARGS.get("frames") == "key" else range(1, last + 1))]
    return out


def pose(fig, P, name):
    """The figure in a pose by its name (a diagnostic one, "<take>_<frame>", "sweep_<joint>_<angle>", "rest"):
    (the bones' moves, {take, frame, time} or {sweep, angle})."""
    rig = fig.rig
    rig.animation_data_create()
    rig.animation_data.action = None                                    # (a pose is its own: nothing left of the one before it)
    for b in rig.pose.bones:
        b.matrix_basis = Matrix()
    stem, _, tail = name.rpartition("_")
    info = {}
    if stem in KEY_FRAMES:
        rig.animation_data.action = take_of(stem)
        bpy.context.scene.frame_set(int(tail))
        info = dict(take=stem, frame=int(tail), time=round((int(tail) - 1) / anim.FPS, 3))
    else:
        P.clear()
        if name.startswith("sweep_"):
            SWEEPS[stem[6:]][1](P, int(tail))
            info = dict(sweep=stem[6:], angle=int(tail))
        elif name != "rest":
            next(g[name] for g in GROUPS.values() if name in g)(P)
        P.apply()
    bpy.context.view_layer.update()
    return human_look.bone_moves(rig), info


JOINTS = ("spine", "chest", "neck", "head", "shoulder", "upper_arm", "forearm", "hand", "thigh", "shin", "foot")


def angles(fig, moves):
    """Each main joint's turn against its parent, degrees as a turn vector in the figure's axes: [fwd (bent to the
    front), side, turn]; a forearm's own twist beside it."""
    out = {}
    for b in fig.rig.data.bones:
        if b.name.split(".")[0] not in JOINTS or not b.parent:
            continue
        m = lambda n: Matrix(moves[fig.bones.index(n)][:3, :3].tolist())
        q = (m(b.parent.name).inverted() @ m(b.name)).to_quaternion()
        q = -q if q.w < 0 else q
        axis, a = q.to_axis_angle()
        v = axis * math.degrees(a)
        out[b.name] = [round(-v.x, 1), round(v.y, 1), round(v.z, 1)]
        if b.name.startswith("forearm"):
            d = (b.tail_local - b.head_local).normalized()
            out[b.name + " twist"] = round(-v.dot(d) * (1 if b.name.endswith("L") else -1), 1)
    return out


# --------------------------------------------------------------------------- what lies over what

def garments(fig):
    """The tops that cover (they go over the shoulders), not what is hung on them (strings, a badge, a lanyard)."""
    at = [i for i, b in enumerate(fig.bones) if b.startswith("shoulder.")]
    return [n for n in ("BodyClothes.top", "Outfit.top") if n in fig.parts and fig.parts[n].built[:, at].sum() > 1]


def under(inner, outer):
    """(samples of the inner surface, their cover(), which of them lie under the outer)."""
    smp = measure.Samples(inner.co, inner.tris)
    c = measure.cover(*smp.place(inner), outer)
    return smp, c, c["state"] == measure.COVERED


def layer_pairs(fig, rest):
    """[(inner part, [parts over it])]: the skin under every top at once (a shirt under a vest is cover enough), the
    trousers and the belt under the tops that hang over them, a top tucked into the trousers under those, a shirt under
    its vest, the shoes' shafts. Which of a top and the trousers is over the other is measured at rest."""
    tops, low = garments(fig), "Outfit.bottom"
    tucked = []
    for t in tops if low in fig.parts else ():
        a, b = (float(smp.area[on].sum()) for smp, _, on in (under(rest[t], rest[low]), under(rest[low], rest[t])))
        if a > b:
            tucked.append(t)
    hung = [t for t in tops if t not in tucked]
    pairs = [("AccentHead", tops), (low, hung), ("EyeDetails.bottom", hung)] + [(t, [low]) for t in tucked]
    if len(tops) == 2:
        pairs.append(("Outfit.top", ["BodyClothes.top"]))
    pairs.append(("Outfit.feet", [low]))
    return [(i, [o for o in over if o in fig.parts]) for i, over in pairs if i in fig.parts and any(o in fig.parts for o in over)]


ISLAND_MM2 = 2000.0     # a patch smaller than this, bare at rest amid covered faces, is a hole in the layer over it, not an opening


class Stand:
    """One dressed figure's standing facts (what ought to be covered, what is joined at rest), then pose by pose."""

    def __init__(self, fig):
        self.fig = fig
        self.parts = [n for n, p in fig.parts.items() if not p.hidden and not p.cards and n != "Sclera"]
        rest = {n: self.surface(n, fig.rest(n)) for n in self.parts}
        middle = {n: fig.parts[n].local[fig.parts[n].tris].mean(1) for n in self.parts}
        self.face_region = {n: measure.regions(m, body.J, fig.chains) for n, m in middle.items()}
        self.face_side = {n: np.where(m[:, 0] > 0.02, "L", np.where(m[:, 0] < -0.02, "R", "mid")) for n, m in middle.items()}
        self.pairs, self.out_links = [], {}
        self.outside = {}
        for inner, over in layer_pairs(fig, rest):
            s = rest[inner]
            outer = measure.merged([rest[o] for o in over])
            smp, c, on = under(s, outer)
            self.out_links[inner, tuple(over)] = outer.links
            shut = np.zeros(len(s.tris), bool)
            shut[smp.face[on & (smp.area > 0)]] = True
            holes = measure.islands(np.nonzero(~shut)[0], s.links, ISLAND_MM2, s.area) if shut.any() else np.zeros(0, int)
            hole = ~on & np.isin(smp.face, holes)
            at, way, _ = smp.place(s)
            hole[hole] = measure.seen(at[hole], way[hole], list(rest.values()), off=45)   # (not an end cap, seen from nowhere, nor what an eye finds down a neckline)
            ought = on | hole
            # (a broad part of it out of the layer at rest by a little: a poke of the rest shape itself or the layer's
            # end — the stand cannot tell, and says so)
            out = (c["state"] == measure.PENETRATING) & ~ought & (c["distance"] > measure.POKE) & (c["distance"] < 0.01)
            self.outside[f"{inner}>{'+'.join(over)}"] = round(float(smp.area[out].sum()), 1)
            free = np.ones(len(s.tris), bool)
            free[smp.face[ought & (smp.area > 0)]] = False
            if smp.area[ought].sum() > 500:
                # (the faces along an opening: what is bared there may be the opening itself sliding on)
                nb = s.links.neighbours()
                edge = np.zeros(len(free), bool)
                edge[nb[free[nb[:, 1]], 0]] = True
                edge[nb[free[nb[:, 0]], 1]] = True
                self.pairs.append((inner, over, smp.keep(ought), free | edge))
        self.joined, self.own = {}, {}
        for inner, over, _, _ in self.pairs:
            for o in over:
                x = measure.crossings(rest[inner], rest[o])
                self.joined[inner, o] = (self.ring(inner, x["pairs"][:, 0], 1), self.ring(o, x["pairs"][:, 1], 2))
        for n in self.cut_parts():
            self.own[n] = set(map(tuple, measure.crossings(rest[n])["pairs"].tolist()))
        # each leg's cloth and shoe, told apart at rest (in a crossed step the world's sides lie); of the shoe the shaft
        # only, what the trouser leg covers at rest: a toe lifted to the height of the hem is not a shaft out of it
        shaft = {i: np.unique(smp.face[smp.area > 0]) for i, _, smp, _ in self.pairs}.get("Outfit.feet")
        self.legs = {}
        if shaft is not None:
            for sd, s in (("L", 1), ("R", -1)):
                def pick(n, low, faces=slice(None)):
                    t = fig.parts[n].tris[faces]
                    at = fig.parts[n].local[t]
                    return t[(at[:, :, 0].mean(1) * s > 0) & (at[:, :, 2].max(1) < low)]
                self.legs[sd] = (pick("Outfit.bottom", 0.62), pick("Outfit.feet", 9.0, shaft))

    def surface(self, n, co):
        return measure.Surface(co, self.fig.parts[n].tris, self.fig.parts[n].links)

    def ring(self, n, faces, times):
        """Faces and their neighbours by a corner, `times` over (a mask)."""
        t = self.fig.parts[n].tris
        mark = np.zeros(len(t), bool)
        mark[np.asarray(faces, int)] = True
        for _ in range(times):
            v = np.zeros(len(self.fig.parts[n].basis), bool)
            v[t[mark].ravel()] = True
            mark = v[t].any(1)
        return mark

    def cut_parts(self):
        return [n for n in self.parts if n == "AccentHead" or n.endswith((".top", ".bottom"))]

    def measure(self, moves, rest=None, shape=False):
        """Everything of one pose: (rows — one a pair or part —, patches — one a connected defect —, the posed points).
        `rest`: {part: the shape the stretch is measured against} (the figure's own at rest); `shape`: that is another
        look's: no turning by bones to allow for."""
        fig = self.fig
        co = {n: fig.posed(n, moves) for n in self.parts}
        surf = {n: self.surface(n, co[n]) for n in self.parts}
        rows, patches = [], []
        eyes = sorted(surf.values(), key=lambda s: -len(s.tris))
        for inner, over, smp, free in self.pairs:
            s = surf[inner]
            if len(over) == 1:
                outer = surf[over[0]]
            else:
                at = np.cumsum([0] + [len(co[o]) for o in over])
                outer = measure.Surface(np.concatenate([co[o] for o in over]), np.concatenate([surf[o].tris + a for o, a in zip(over, at)]), self.out_links[inner, tuple(over)])
            c = measure.cover(*smp.place(s), outer)
            # bare, but shut in by the clothes from every side (the trousers' end cap under a hoodie): nobody sees it
            at, way, _ = smp.place(s)
            shut = measure.open_to_eye(c)
            shut[shut] = ~measure.seen(at[shut], way[shut], eyes)
            stats, found = measure.coverage(smp, c, s.links, shut)
            name = f"{inner}>{'+'.join(over)}"
            rows.append(dict(part=name, kind="layers", **stats))
            for r in found:
                if r["area_mm2"] < 1 and r["max_depth_mm"] <= measure.POKE * 1e3:
                    continue
                edge = bool(free[r["faces"]].any())
                kind = "poke" if r["penetrating_share"] >= 0.5 else ("opening" if edge else "gap")
                i = r["deepest"]
                patches.append(dict(metric="exposed_area_mm2", part=inner, over=over, name=name, faces=r["faces"], value=r["area_mm2"], kind=kind, at_edge=edge, depth=r["max_depth_mm"],
                                    distance=r["max_distance_mm"], total=stats["domain_area_mm2"], at=smp.keep(np.array([i])).place(s)[0][0], near=c["near"][i], samples=(smp, r["samples"], c)))
            for o in over:
                x = measure.crossings(s, surf[o])
                a, b = self.joined[inner, o]
                rows.append(dict(part=f"{inner}×{o}", kind="crossings", **self.cuts(x, ~(a[x["pairs"][:, 0]] | b[x["pairs"][:, 1]]), "intersection_length_mm", inner, o, patches)))
        for n in self.cut_parts():
            x = measure.crossings(surf[n], skip=self.own[n])
            rows.append(dict(part=f"{n}×itself", kind="crossings", **self.cuts(x, np.ones(len(x["pairs"]), bool), "self_intersection_length_mm", n, n, patches)))
        for sd, (leg, shoe) in self.legs.items():
            b = fig.bones.index(f"shin.{sd}")
            at = lambda j: moves[b][:3, :3] @ (body.J[j] * (1 if sd == "L" else -1, 1, 1)) + moves[b][:3, 3]
            f = measure.ankle_fit(measure.Surface(co["Outfit.bottom"], leg), measure.Surface(co["Outfit.feet"], shoe), at("knee"), at("ankle"))
            f["ankle_open_area_mm2"], f["ankle_shoe_out_mm2"] = f.pop("open_area_mm2"), f.pop("shoe_out_area_mm2")
            rows.append(dict(part=f"ankle.{sd}", kind="ankle", **f))
            for m, deep in (("ankle_open_area_mm2", -(f["axial_overlap_min_mm"] or 0)), ("ankle_shoe_out_mm2", f["shoe_out_max_mm"])):
                if f[m] > 1:
                    t = fig.parts["Outfit.bottom"].tris
                    low = fig.parts["Outfit.bottom"].local[t].mean(1)
                    faces = np.nonzero((low[:, 2] < 0.20) & (low[:, 0] * (1 if sd == "L" else -1) > 0))[0]
                    patches.append(dict(metric=m, part="Outfit.bottom", over=["Outfit.feet"], name=f"ankle.{sd}", faces=faces, value=f[m], kind="gap" if "open" in m else "poke", depth=deep,
                                        total=None, at=at("ankle"), near=None, region="ankle", side=sd))
        for n in self.parts:
            p = fig.parts[n]
            base = fig.rest(n) if rest is None else rest[n]
            d, faces, _, _ = measure.deformation(base, co[n], p.links, "skin" if shape else p.kind, None if shape else fig.carried(n, moves))
            for m in faces:
                d[f"{m}_area_percent"] = round(100 * d[f"{m}_area_mm2"] / max(d["surface_area_mm2"], 1e-9), 3)
            rows.append(dict(part=n, kind="deformation", **d))
            a0, _ = measure.face_normals(base, p.tris)
            for m, hurt in faces.items():
                for g in measure.clusters(hurt, p.links):
                    patches.append(dict(metric=f"{m}_area_mm2", part=n, over=[], name=n, faces=g, value=float(a0[g].sum() * 1e6), kind=m, depth=None, total=d["surface_area_mm2"],
                                        at=co[n][p.tris[g]].mean((0, 1)), near=None))
        return rows, patches, co

    def cuts(self, x, new, metric, a, b, patches):
        stats = measure.crossing_stats(dict(x, length_mm=x["length_mm"][new], depth_mm=x["depth_mm"][new]))
        stats[metric] = stats.pop("intersection_length_mm")
        stats["joined_cuts"] = int((~new).sum())
        real = new & (x["depth_mm"] > measure.CONTACT_MM)
        for g in measure.clusters(np.unique(x["pairs"][real, 0]), self.fig.parts[a].links):
            m = real & np.isin(x["pairs"][:, 0], g)
            ln = float(x["length_mm"][m].sum())
            if ln > 1:
                patches.append(dict(metric=metric, part=a, over=[b], name=f"{a}×{b if a != b else 'itself'}", faces=g, other_faces=np.unique(x["pairs"][m, 1]), value=ln, kind="cut",
                                    depth=float(x["depth_mm"][m].max()), total=None, at=x["points"][m].mean((0, 1)), near=None))
        return stats


# --------------------------------------------------------------------------- defects: one place of one mesh over all poses

def mm(p):
    return None if p is None else [round(float(x) * 1e3, 1) for x in p]


def rounded(v):
    return round(float(v), 3)


class Defects:
    def __init__(self, stand):
        self.stand, self.found, self.tested = stand, {}, {}

    def add(self, pose_name, info, rows, patches, co, moves, sliders=None):
        kinds = {r["kind"] for r in rows}
        for m, (kind, _, _) in METRICS.items():
            self.tested[m] = self.tested.get(m, 0) + (kind in kinds)
        here = {}
        for q in patches:
            region, side = q.get("region"), q.get("side")
            if region is None:
                region, side = (self.most(table[q["part"]][q["faces"]]) for table in (self.stand.face_region, self.stand.face_side))
            here.setdefault((q["metric"], q["name"], region, side), []).append(q)
        for key, qs in here.items():
            value = sum(q["value"] for q in qs)
            d = self.found.setdefault(key, dict(poses={}, value=-1.0))
            d["poses"][pose_name] = round(value, 1)
            if value > d["value"]:
                d.update(self.detail(qs, value, co, moves), worst=pose_name, info=info, sliders=sliders)
        return [dict(metric=k[0], what=k[1], region=k[2], side=k[3], value=round(q["value"], 1), kind=q["kind"], depth_mm=None if q["depth"] is None else round(q["depth"], 2),
                     centre_mm=mm(q["at"]), faces=len(q["faces"])) for k, qs in here.items() for q in qs]

    @staticmethod
    def most(names):
        names, n = np.unique(names.astype(str), return_counts=True)
        return str(names[n.argmax()])

    def detail(self, qs, value, co, moves):
        fig = self.stand.fig
        big = max(qs, key=lambda q: q["value"])
        p = fig.parts[big["part"]]
        faces = np.unique(np.concatenate([q["faces"] for q in qs]))
        v = np.unique(p.tris[faces])
        mean = p.W[v].mean(0)
        order = [j for j in np.argsort(-mean) if mean[j] > 0.005][:6]
        seg = {b.name: (np.array(b.head_local), np.array(b.tail_local)) for b in fig.rig.data.bones}
        mid = p.local[p.tris[big["faces"]]].mean((0, 1))
        far = {n: float(np.linalg.norm(mid - (a + np.clip((mid - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1) * (b - a)))) for n, (a, b) in seg.items()}
        carry = lambda n, q: mm(moves[fig.bones.index(n)][:3, :3] @ q + moves[fig.bones.index(n)][:3, 3])
        # what its edges and triangles do there (whatever the metric: a poke is often a stretch next door)
        ring = self.stand.ring(big["part"], faces, 1)
        e = p.links.edges[np.unique(p.links.face_edges[ring])]
        r0, r1 = fig.rest(big["part"]), co[big["part"]]
        ln = lambda c: np.linalg.norm(c[e[:, 0]] - c[e[:, 1]], axis=1)
        ratio = ln(r1) / np.maximum(ln(r0), 1e-9)
        area = measure.face_normals(r1, p.tris[ring])[0] / np.maximum(measure.face_normals(r0, p.tris[ring])[0], 1e-12)
        return dict(value=value, kind=big["kind"], at_edge=big.get("at_edge"), largest=big["value"], patches=len(qs), total=big["total"], faces=faces, vertices=v,
                    over=big["over"], part=big["part"], centre=mm(big["at"]), centre_rest=mm(mid), nearest_point=mm(big["near"]),
                    depth=max((q["depth"] for q in qs if q["depth"] is not None), default=None), distance=max((q.get("distance") or 0 for q in qs), default=0),
                    other_faces=np.unique(np.concatenate([q["other_faces"] for q in qs])).tolist() if "other_faces" in big else [],
                    weights={fig.bones[j]: dict(mean=rounded(mean[j]), min=rounded(p.W[v, j].min()), max=rounded(p.W[v, j].max())) for j in order},
                    nearest_bones=[dict(bone=n, distance_mm=round(far[n] * 1e3, 1), radius_mm=round(body.RADIUS.get(n.split(".")[0], 0.08) * 1e3, 1), head_mm=carry(n, seg[n][0]), tail_mm=carry(n, seg[n][1]))
                                   for n in sorted(far, key=far.get)[:3]],
                    around=dict(edge_min=rounded(ratio.min()), edge_p95=rounded(np.percentile(ratio, 95)), edge_max=rounded(ratio.max()), area_min=rounded(area.min()), area_max=rounded(area.max()),
                                weight_jump_max=rounded(np.abs(p.W[e[:, 0]] - p.W[e[:, 1]]).max())))

    def failures(self, who):
        out, count = [], {}
        run = os.path.relpath(OUT).replace(os.sep, "/")
        for (metric, name, region, side), d in sorted(self.found.items(), key=lambda kv: -kv[1]["value"]):
            short = metric.replace("_area_mm2", "").replace("_length_mm", "").replace("_mm2", "")
            stem = f"{who}_{region}_{side}_{short}_{name.split('>')[0].split('×')[0].replace('.', '-')}"
            count[stem] = count.get(stem, 0) + 1
            fid = f"{stem}_{count[stem]:02d}"
            out.append(dict(id=fid, preset=who, outfit=self.stand.fig.outfit, sliders=d["sliders"], pose=d["worst"], **d["info"], part=name, inner_mesh=d["part"], outer_mesh="+".join(d["over"]) or None,
                            metric=metric, value=round(d["value"], 1), at_rest=d["poses"].get(d["worst"].split("|")[0] + "|rest" if "|" in d["worst"] else "rest", 0.0), threshold=METRICS[metric][1], share_percent=round(100 * d["value"] / d["total"], 3) if d["total"] else None, how=METRICS[metric][2],
                            kind=d["kind"], at_edge=d["at_edge"], max_depth_mm=None if d["depth"] is None else round(d["depth"], 2), max_distance_mm=round(d["distance"], 2), largest_cluster=round(d["largest"], 1),
                            clusters=d["patches"], region=region, side=side, centre_mm=d["centre"], centre_rest_mm=d["centre_rest"], nearest_outer_point_mm=d["nearest_point"],
                            dominant_bones=list(d["weights"]), weights=d["weights"], nearest_bones=d["nearest_bones"], around=d["around"], poses_hit=len(d["poses"]), poses_tested=self.tested[metric],
                            poses=dict(sorted(d["poses"].items(), key=lambda kv: -kv[1])[:40]), onset=onsets(d["poses"]), vertices=d["vertices"].tolist(), faces=d["faces"].tolist(),
                            outer_faces=d["other_faces"], status="FAIL", reproduce=f"Tools/human_quality.sh repro {run} {fid}"))
        return out


def onsets(poses):
    """{joint: the angles nearest to straight, either way, the defect is there at} of the sweeps."""
    at = {}
    for name in poses:
        if name.startswith("sweep_"):
            j, a = name[6:].rsplit("_", 1)
            at.setdefault(j, []).append(int(a))
    return {j: dict(up=min((a for a in v if a >= 0), default=None), down=max((a for a in v if a < 0), default=None)) for j, v in at.items()}


# --------------------------------------------------------------------------- the pictures (for a person)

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


# --------------------------------------------------------------------------- the curated worst cases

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


FORMS = ["sex", "sex_face"]                                             # (the body's and the face's: 0 a man … 1 a woman)


def cases_of(mode, side):
    """{name: {slider: value}} of a shapes run."""
    part = {n: w for n, w, *_ in morph.PARAMS}
    params = [p for p in side["params"] if p in part]
    if mode == "worst":
        return WORST
    if mode == "single":                                                # (the ends, the quarters and the middle of every slider)
        return {f"{n}{v:+.2f}": {n: v} for n in params + FORMS for v in ((0.0, 0.25, 0.5, 0.75, 1.0) if n in FORMS else (-1.0, -0.5, 0.0, 0.5, 1.0))}
    if mode == "pairs":                                                 # (of sliders that move the same: the body's with each other, the face's)
        groups = [[n for n in params if part[n] == "b"] + ["sex"], [n for n in params if part[n] == "f"] + ["sex_face"]]
        return {f"{a}{sa:+d}{b}{sb:+d}": {a: sa, b: sb} for g in groups for i, a in enumerate(g) for b in g[i + 1:] for sa in (-1, 1) for sb in (-1, 1) if not (b in FORMS and sb < 0)}
    if mode.startswith("random:"):
        rng = np.random.default_rng(SEED)
        out = {}
        for k in range(int(mode[7:])):
            pick = rng.choice(params + FORMS, int(rng.integers(3, 9)), replace=False)
            out[f"random_{SEED}_{k:03d}"] = {str(n): round(float(rng.uniform(0 if n in FORMS else -1, 1)), 3) for n in pick}
        return out
    return {"custom": {kv.split(":")[0]: float(kv.split(":")[1]) for kv in mode.split(";")}}


SHAPE_POSES = ("arms_overhead", "arms_fwd_90", "arms_side_90", "elbow_130", "deep_squat", "crunch", "Walk_009", "Climb_025")


# --------------------------------------------------------------------------- the run

def sha(path):
    with open(path, "rb") as f:
        return hashlib.sha1(f.read()).hexdigest()[:16]


def run_facts():
    git = lambda *a: subprocess.run(["git", *a], capture_output=True, text=True, cwd=HERE).stdout.strip()
    tests = os.path.join(OUT, "tests.json")
    t = json.load(open(tests)) if os.path.exists(tests) else None
    stand = hashlib.sha1()
    for n in ("human_diag.py", "human_look.py", "human_diag_summary.py", "human_diag_test.py", "humanlib/measure.py"):
        with open(os.path.join(HERE, n), "rb") as f:
            stand.update(f.read())
    with open(os.path.join(HERE, "..", "..", "ProjectSettings", "ProjectVersion.txt")) as f:
        unity = f.readline().split(":")[1].strip()
    from humanlib import skinning                                       # (its rules are read off HUMAN_WEIGHTS once: not before repro has set it)
    named = ",".join(sorted(skinning.RULES))
    rules = "as built into the files" if "reweight" not in ARGS else f"human.py's rules [{named}] on the {ARGS['reweight']}'s build and shape"
    return dict(id=os.path.basename(OUT), commit=git("rev-parse", "HEAD"), dirty=git("status", "--porcelain", "--", ".", "../../Assets/_Game/Art/Models/Humans").splitlines(),
                blender=bpy.app.version_string, unity=unity, stand=stand.hexdigest()[:12], seed=SEED, weights=rules, human_weights=named, args=argv[1:], models=os.path.relpath(MODELS, os.path.join(HERE, "..", "..")).replace(os.sep, "/"),
                started=time.strftime("%Y-%m-%d %H:%M:%S"), tests="not run" if t is None else f"{t['checks'] - t['failed']} of {t['checks']} passed",
                thresholds=dict(poke_mm=measure.POKE * 1e3, reach_mm=measure.REACH * 1e3, stretch=measure.STRETCH, squeeze=measure.SQUEEZE, collapse=measure.COLLAPSE, contact_mm=measure.CONTACT_MM))


def hide(fig, on):
    """The meshes out of Blender's own posing (the stand poses them itself: a frame takes a fraction of the time)."""
    for p in fig.parts.values():
        p.obj.hide_viewport = on


CARDS_WHY = "cards: strips with a rim by construction"


class Run:
    """One person through all that was asked for."""

    def __init__(self, who):
        self.who, self.t0 = who, time.time()
        self.fig = fig = human_look.Figure(who, MODELS, human_look.outfit_of(who, [i for i in ARGS.get("outfit", "").split(",") if i]))
        self.P = anim.Poser(fig.rig)
        pose(fig, self.P, "rest")
        self.audit = {n: dict(build.audit_report(p.obj, open_ok=p.cards), open_why=CARDS_WHY if p.cards else "") for n, p in fig.parts.items() if not p.hidden}
        # the stand's own arithmetic against Blender's, in three poses far from rest
        self.off = max(fig.check_skin(pose(fig, self.P, name)[0]) for name in ("arms_overhead", "deep_squat", "Run_012"))
        if self.off > 0.01:
            raise SystemExit(f"DIAG {who}: the stand's posing is {self.off:.3f} mm off Blender's")
        # the rules of now on the base: the very weights in the files, or the rules have changed since (and what their
        # cut to four bones a vertex took away)
        self.rebuild = human_look.reweight(fig, "base")
        for p in fig.parts.values():
            p.weigh(p.built)
        self.redone = human_look.reweight(fig, ARGS["reweight"]) if "reweight" in ARGS else None
        if SHEETS:
            fig.to_objects()
        else:
            hide(fig, True)
        self.stand = Stand(fig)
        self.defects = Defects(self.stand)
        self.rows, self.poses, self.span, self.swept = [], {}, {}, {}
        self.unknown = {f"{n} out of its layer at rest, mm2": a for n, a in self.stand.outside.items() if a}

    def take(self, name, group, sliders=None, **kw):
        m, info = pose(self.fig, self.P, name.split("|")[-1])
        rows, patches, co = self.stand.measure(m, **kw)
        for q in rows:
            for k in ("unknown_area_mm2", "unknown_cells"):
                if q.get(k):
                    at = f"{q['part']} {k}"
                    self.unknown[at] = max(self.unknown.get(at, 0), q[k])
        self.rows += [dict(who=self.who, pose=name, group=group, frame=info.get("frame"), **q) for q in rows]
        turned = angles(self.fig, m)
        if group == "takes":
            for j, v in turned.items():
                v = v if isinstance(v, float) else v[0]
                lo, hi = self.span.get(j, (v, v))
                self.span[j] = (min(v, lo), max(v, hi))
        self.poses[name] = dict(group=group, **info, sliders=sliders, angles=turned, defects=self.defects.add(name, info, rows, patches, co, m, sliders))

    def sweep(self, joint):
        """A joint through its range by STEP, then by one degree between two steps where a defect comes or goes."""
        ends = SWEEPS[joint][0]
        if ends is None:
            bone = {"forearm_twist": "forearm.{} twist", "ankle": "foot.{}"}[joint]
            got = [self.span[bone.format(s)] for s in "LR" if bone.format(s) in self.span]
            if not got:
                return                                                  # (the takes were not measured: their range is not known)
            ends = (math.floor(min(g[0] for g in got)), math.ceil(max(g[1] for g in got)))
        self.swept[joint] = dict(range=ends, source="the takes" if SWEEPS[joint][0] is None else "set")
        at = sorted({*ends, *range(math.ceil(ends[0] / STEP) * STEP, ends[1] + 1, STEP)})
        seen = []
        for a in at:
            self.take(f"sweep_{joint}_{a}", "sweeps")
            seen.append({(d["metric"], d["what"], d["region"], d["side"]) for d in self.poses[f"sweep_{joint}_{a}"]["defects"]
                         if d["metric"] in ("exposed_area_mm2", "collapsed_area_mm2", "inverted_area_mm2", "ankle_open_area_mm2")})
        for k in range(len(at) - 1):
            if seen[k] != seen[k + 1]:
                for x in range(at[k] + 1, at[k + 1]):
                    self.take(f"sweep_{joint}_{x}", "sweeps")

    def poses_all(self):
        for name, group in wanted():
            self.take(name, group)
            if SHEETS and (group != "takes" or self.poses[name]["frame"] in KEY_FRAMES[self.poses[name]["take"]]):
                sheets(self.fig, name, REGIONS.get(group, ["full", "head"]))
        for joint in SWEEPS:
            if {"all", "sweeps", f"sweep_{joint}"} & set(ARGS.get("poses", "all").split(",")):
                self.sweep(joint)

    def shapes_all(self, mode):
        own = {n: self.fig.rest(n) for n in self.stand.parts}
        posed = mode == "worst" or mode.startswith("random:") or ":" in mode
        for cname, case in cases_of(mode, self.fig.side).items():
            self.fig.look(case)
            self.take(f"{cname}|rest", "shape", case, rest=own, shape=True)   # (what the sliders themselves do, against the preset's own shape)
            for p in SHAPE_POSES if posed else ():
                self.take(f"{cname}|{p}", "shape pose", case)
        self.fig.look()

    def weights(self):
        """Every part's numbers, and each vertex's weights, sum, strongest, count and neighbours in weights/<who>.npz."""
        out, keep = {}, {}
        for n, p in self.fig.parts.items():
            if p.hidden:
                continue
            out[n], bad, jump = measure.weight_stats(p.raw, self.fig.bones, p.local, p.links)
            v, b = np.nonzero(p.raw > 1e-4)
            most = np.zeros(len(p.raw))
            np.maximum.at(most, p.links.edges.ravel(), np.repeat(jump, 2))
            keep.update({f"{n}/vertex": v.astype(np.int32), f"{n}/bone": b.astype(np.int16), f"{n}/weight": p.raw[v, b].astype(np.float32), f"{n}/sum": p.raw.sum(1).astype(np.float32),
                         f"{n}/max": p.raw.max(1).astype(np.float32), f"{n}/influences": (p.raw > 1e-4).sum(1).astype(np.int8), f"{n}/rest": p.local.astype(np.float32),
                         f"{n}/edges": p.links.edges.astype(np.int32), f"{n}/jump": most.astype(np.float32), f"{n}/region": p.region.astype("U10")})
            out[n].update({f"{k}_vertices": v.tolist()[:500] for k, v in bad.items() if len(v)})
        os.makedirs(os.path.join(OUT, "weights"), exist_ok=True)
        np.savez_compressed(os.path.join(OUT, "weights", f"{self.who}.npz"), bones=np.array(self.fig.bones), **keep)
        return out

    def write(self):
        fig, mode = self.fig, ARGS.get("shapes")
        folder = os.path.join(OUT, "shapes" if mode else "poses", self.who)
        os.makedirs(folder, exist_ok=True)
        files = {}
        for k, v in self.poses.items():
            files.setdefault(k.split("|")[0] if mode else (v.get("take") or v["group"]), {})[k] = v
        for stem, mine in files.items():
            with open(os.path.join(folder, f"{stem}.json"), "w", encoding="utf-8") as f:
                json.dump(mine, f)
        used = ["human_base.fbx", "human_base.json"] + [f"human_base__{i}.fbx" for i in fig.outfit]
        person = dict(outfit=fig.outfit, missing=fig.missing, height=rounded(fig.scale[0, 0]), sliders=fig.sliders, build={k: round(float(v), 4) for k, v in vars(fig.build).items()}, poses=len(self.poses),
                      files={n: sha(os.path.join(MODELS, n)) for n in used if os.path.exists(os.path.join(MODELS, n))}, skinning_off_mm=round(self.off, 5), sweeps=self.swept,
                      covered=[dict(inner=i, outer=o, area_mm2=round(float(s.area.sum()))) for i, o, s, _ in self.stand.pairs], seconds=round(time.time() - self.t0))
        failures = self.defects.failures(self.who)
        os.makedirs(os.path.join(OUT, "people"), exist_ok=True)
        with open(os.path.join(OUT, "people", f"{self.who}.json"), "w", encoding="utf-8") as f:
            json.dump(dict(run=run_facts(), who=self.who, person=person, audit=self.audit, weights=self.weights(), reweight=self.redone, rebuild=self.rebuild, field_check=human_look.field_check(fig),
                           tested=self.defects.tested, unknown=self.unknown, rows=self.rows, failures=failures), f)
        print(f"DIAG {self.who}: {len(self.poses)} poses, {len(failures)} defects, {time.time() - self.t0:.0f} s")


def sheets(fig, name, regions):
    folder = os.path.join(OUT, "debug", "sheets", fig.who)
    os.makedirs(folder, exist_ok=True)
    for p in fig.parts.values():
        p.obj.color = (*colour_of(p.name), 1.0)
    render(os.path.join(folder, f"{name}.png"), [p.obj for p in fig.parts.values() if not p.hidden], fig.rig, regions)


# --------------------------------------------------------------------------- a failure brought back

def repro(which):
    with open(os.path.join(OUT, "failures.json"), encoding="utf-8") as f:
        failures = json.load(f)
    by = {f["id"]: f for f in failures}
    # the same models, weights and rules the run was measured with
    with open(os.path.join(OUT, "run.json"), encoding="utf-8") as f:
        was = json.load(f)
    os.environ["HUMAN_WEIGHTS"] = was["human_weights"]
    models = os.path.join(HERE, "..", "..", was["models"])
    mode = next((a.split("=")[1] for a in was["args"] if a.startswith("reweight=")), None)
    if which.startswith("top:"):                                        # (of every metric and preset, the largest)
        seen, ids = {}, []
        for f in failures:
            k = (f["preset"], f["metric"])
            seen[k] = seen.get(k, 0) + 1
            if f["preset"] in WHO and seen[k] <= int(which[4:]):
                ids.append(f["id"])
    else:
        ids = which.split(",")
    folder = os.path.join(OUT, "debug")
    os.makedirs(folder, exist_ok=True)
    made = []
    for fid in ids:
        f = by[fid]
        fig = human_look.Figure(f["preset"], models, f["outfit"])
        if mode:
            human_look.reweight(fig, mode)
            fig.to_objects()
        stand = Stand(fig)
        kw = {}
        if f["sliders"] is not None:
            own = {n: fig.rest(n) for n in stand.parts}
            fig.look(f["sliders"])
            if f["pose"].endswith("|rest"):
                kw = dict(rest=own, shape=True)
        moves, info = pose(fig, anim.Poser(fig.rig), f["pose"].split("|")[-1])
        rows, patches, co = stand.measure(moves, **kw)
        again = Defects(stand)
        again.add(f["pose"], info, rows, patches, co, moves, f["sliders"])
        now = again.found.get((f["metric"], f["part"], f["region"], f["side"]))
        same = now is not None and abs(now["value"] - f["value"]) < 0.11 and now["faces"].tolist() == f["faces"]
        seen = scene(fig, stand, f, co, patches, os.path.join(folder, fid))
        made.append(dict(id=fid, value=f["value"], again=None if now is None else round(now["value"], 1), same=same, marked_pixels=seen))
        print(f"REPRO {fid}: {f['value']} again {made[-1]['again']}: {'same' if same else 'NOT THE SAME'}; marked pixels in the pictures {seen}")
    with open(os.path.join(folder, f"reproduced_{'_'.join(WHO)}.json"), "w") as f:
        json.dump(made, f, indent=1)
    bad = [m["id"] for m in made if not m["same"]]
    if bad:
        raise SystemExit(f"REPRO: {len(bad)} of {len(made)} did not come back the same: {', '.join(bad)}")


MARK, CUTTER = (1.0, 0.0, 0.6, 1.0), (1.0, 0.85, 0.0, 1.0)


def material(name, rgba):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = rgba
    return m


def scene(fig, stand, f, co, patches, stem):
    """The figure in the failure's pose: the meshes concerned plain, the rest pale and see-through, the hurt faces in a
    material of their own and selected, the points joined to what they are nearest to, the weights of the place as
    colours, four cameras, the whole record as a text. Returns how many pixels of the pictures show the marked faces."""
    hide(fig, False)
    inner, over = f["inner_mesh"], (f["outer_mesh"] or "").split("+")
    for n, p in fig.parts.items():
        o = p.obj
        if p.cards or p.hidden:
            bpy.data.objects.remove(o, do_unlink=True)
            continue
        keys = o.data.shape_keys
        for kb in [k for k in (keys.key_blocks[1:] if keys else []) if not k.value]:
            o.shape_key_remove(kb)                                      # (the sliders at zero: their values are in the text and on the rig)
        o.data.materials.clear()
        o.data.materials.append(material(f"part {n}", (*colour_of(n), 1.0 if n == inner else (0.45 if n in over else 0.08))))
        faces = f["faces"] if n == inner else (f["outer_faces"] if n in over else [])
        if n == inner and n in over:
            faces = sorted(set(f["faces"]) | set(f["outer_faces"]))
        if faces:
            o.data.materials.append(material("DIAG defect", MARK) if n == inner else material("DIAG what cuts it", CUTTER))
            poly = np.zeros(len(o.data.polygons), np.int32)
            poly[p.polygon[faces]] = 1
            o.data.polygons.foreach_set("material_index", poly)
            o.data.polygons.foreach_set("select", poly.astype(bool))
        if n == inner:
            for b in f["dominant_bones"][:4]:
                w = p.W[:, fig.bones.index(b)]
                a = o.data.color_attributes.new(f"DIAG weight {b}", "FLOAT_COLOR", "POINT")
                a.data.foreach_set("color", np.stack([w, np.zeros_like(w), 1 - w, np.ones_like(w)], 1).ravel())
    put = bpy.context.scene.collection.objects.link
    lines = []
    for q in patches:
        if q["metric"] == f["metric"] and q["name"] == f["part"] and "samples" in q and set(q["faces"].tolist()) <= set(f["faces"]):
            smp, at, c = q["samples"]
            lines += [(a, b) for a, b in zip(smp.keep(at).place(stand.surface(inner, co[inner]))[0], c["near"][at]) if np.isfinite(b).all()]
    if lines:
        me = bpy.data.meshes.new("DIAG nearest surface")
        me.from_pydata([tuple(map(float, p)) for ab in lines for p in ab], [(2 * i, 2 * i + 1) for i in range(len(lines))], [])
        put(bpy.data.objects.new("DIAG nearest surface", me))
    centre = Vector(f["centre_mm"]) * 1e-3
    e = bpy.data.objects.new("DIAG centre", None)
    e.location, e.empty_display_size = centre, 0.02
    put(e)
    bpy.data.texts.new("DIAG failure").write(json.dumps(f, indent=1))
    bpy.data.texts.new("DIAG sliders").write(json.dumps(fig.sliders, indent=1))
    fig.rig["sliders"] = json.dumps(fig.sliders)
    # the cameras: straight on to the place (along its faces' mean normal), from either side, from above
    _, n = measure.face_normals(co[inner], fig.parts[inner].tris[f["faces"]])
    d = measure.unit(n.mean(0)) if np.linalg.norm(n.mean(0)) > 0.2 else measure.unit(np.array((0.3, -1.0, 0.2)))
    side = measure.unit(np.cross(d, (0.01, 0.0, 1.0)))
    wide = float(np.clip(np.linalg.norm(co[inner][f["vertices"]] - np.array(centre), axis=1).max() * 2.6, 0.12, 0.6))
    shots = [(w, tuple(map(float, v)), tuple(centre), wide) for w, v in (("straight on", d), ("left", d * 0.5 + side), ("right", d * 0.5 - side), ("above", d * 0.5 + np.cross(side, d)))]
    # … and once more with every mesh see-through: a place shut in a fold or under cloth shows there
    plain = {m: m.diffuse_color[3] for m in bpy.data.materials if m.name.startswith("part ")}
    seen = 0
    for name in (stem + ".png", stem + "_through.png"):
        view.sheet(name, [o for o in bpy.context.scene.objects if o.type == "MESH"], shots=shots, width=TILE, height=TILE, color="MATERIAL")
        img = bpy.data.images.load(name)
        px = np.array(img.pixels[:], np.float32).reshape(-1, 4)
        bpy.data.images.remove(img)
        seen = max(seen, int(((px[:, 0] > 1.6 * px[:, 1]) & (px[:, 2] > 1.2 * px[:, 1]) & (px[:, 0] > 0.25)).sum()))
        for m in plain:
            m.diffuse_color[3] = 0.12
    for m, a in plain.items():
        m.diffuse_color[3] = a
    for w, v, at, span in shots:
        cam = bpy.data.objects.new(f"DIAG {w}", bpy.data.cameras.new(w))
        cam.data.type, cam.data.ortho_scale = "ORTHO", span
        cam.location = Vector(at) + Vector(v).normalized() * 3
        cam.rotation_euler = (-Vector(v)).to_track_quat("-Z", "Y").to_euler()
        put(cam)
    for a in list(bpy.data.actions):
        if fig.rig.animation_data.action != a:
            bpy.data.actions.remove(a)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=stem + ".blend", copy=True, compress=True)
    return seen


if __name__ == "__main__":
    if "repro" in ARGS:
        repro(ARGS["repro"])
    else:
        for w in WHO:
            r = Run(w)
            r.shapes_all(ARGS["shapes"]) if "shapes" in ARGS else r.poses_all()
            r.write()
