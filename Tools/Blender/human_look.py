"""A dressed character of the game as arrays: the files the game loads (human_base.fbx, the wardrobe's items, the
preset out of human_base.json), its shapes, weights and bones. What the stand (human_diag.py) measures, the scenes it
saves and its tests all take the figure from here.

The stand poses the figure by its own arithmetic (skin: the weighted sum of the bones' moves, what Blender's armature
and the game do), so the same geometry can be posed with other weights and back: an A/B of either alone. Every run
checks it against Blender's own evaluation (Figure.check_skin).
"""
import copy
import json
import os

import bpy
import numpy as np

from humanlib import anim, body, face, measure, morph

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
# the hairstyles with one file for every hat (<hair>@hat); the five in SLOTS have one for each
HAIRS = ("coils", "sweep", "curtains", "veil", "rolls", "cornrows", "loops", "chopped", "ringlets", "dreads", "topknot", "feathered", "shag", "frontbun", "curls", "short_afro",
         "undercut", "close", "tousled", "wavy", "quiff", "antennae", "neatbun", "loose", "fade", "flames", "bouffant", "highbun", "mohawk", "ringed", "sidepart", "layered",
         "flipped", "pineapple", "halves", "afro", "long", "forelock", "ponytail")
BROWS = {"backend": "Brows0", "qa": "Brows1", "sysadmin": "Brows2", "designer": "Brows3"}
HEIGHT_RANGE = 0.07                     # (HumanLookRules.HeightRange)
# open by construction: hair, brows and beards are strips of cards, each a sheet with a rim
CARDS = ("Hair", "Brows", "Outfit.hair", "Outfit.beard")


def slot_of(item):
    """The slot an item is worn in (afro, long@hat: hair)."""
    name = item.split("@")[0]
    if name not in SLOTS and name not in HAIRS:
        raise SystemExit(f"{item}: no such item")
    return SLOTS.get(name, "hair")


def outfit_of(who, changes=None):
    """A department's outfit with some slots changed: ["parka", "flares", …] each takes its own slot's place."""
    out = list(OUTFITS[who])
    for item in changes or []:
        out = [i for i in out if slot_of(i) != slot_of(item)] + [item]
    hat = next((i for i in out if i in HATS), None)
    plain = [i.split("@")[0] if slot_of(i) == "hair" else i for i in out]
    return [f"{i}@{hat if i in SLOTS else 'hat'}" if hat and slot_of(i) == "hair" else i for i in plain]


def _import(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def bones_only(action):
    """A take without the tracks of the rig itself: the exporter keys its place and scale too (at rest), and the first
    frame played would put the preset's height back to the base's."""
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                for f in [f for f in bag.fcurves if not f.data_path.startswith("pose.bones")]:
                    still = 1.0 if f.data_path == "scale" else 0.0
                    if any(abs(k.co[1] - still) > 1e-4 for k in f.keyframe_points):
                        raise SystemExit(f"{action.name}: the rig itself moves ({f.data_path}): the stand does not play that")
                    bag.fcurves.remove(f)


def dress(who, models, outfit=None):
    """Loads the base figure and the outfit's items as the game does. (rig, {part: object}, sidecar, preset, missing files)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    side = json.load(open(os.path.join(models, "human_base.json")))
    new = _import(os.path.join(models, "human_base.fbx"))
    rig = next(o for o in new if o.type == "ARMATURE")
    parts = {o.name: o for o in new if o.type == "MESH"}
    missing = []
    for item in outfit or outfit_of(who):
        slot = slot_of(item)
        path = os.path.join(models, f"human_base__{item}.fbx")
        if not os.path.exists(path):
            if item not in side.get("items", {}).values():             # (the base's own: inside human_base.fbx)
                missing.append(item)
            continue
        for n in [n for n in parts if n.endswith("." + slot)]:         # the base's own item of that slot goes
            bpy.data.objects.remove(parts.pop(n), do_unlink=True)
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
        else:
            bones_only(a)
    for o in parts.values():
        if o.data.shape_keys and o.data.shape_keys.animation_data:
            o.data.shape_keys.animation_data_clear()
        if o.name.startswith("Brows"):                         # one brow shown (HumanRig.ApplyLook: the preset's)
            o.hide_render = o.name != BROWS.get(who, "Brows0")
    preset = next((p for p in side["presets"] if p["who"] == who), None)
    if preset:
        rig.scale = (1.0 + preset["values"][1] * HEIGHT_RANGE,) * 3
    return rig, parts, side, preset, missing


# --------------------------------------------------------------------------- a look: sliders, shape keys, the Build

def sliders(side, values, extra=None):
    """{slider: −1…1} of a preset's values (the sidecar's order: sex, height, the parameters) with some set anew."""
    out = {"sex": 0.0}
    if values:
        out["sex"] = values[0]
        out.update(zip(side["params"], values[2:]))
    out.update(extra or {})
    return out


def keys_of(look):
    """The shape keys' values of a look ({slider: −1…1})."""
    w = {}
    for k, v in look.items():
        if k in ("sex", "sex_face"):
            w[k] = min(1.0, max(0.0, v))
        elif v:
            w[k + ("+" if v > 0 else "-")] = min(1.0, abs(v))
    return w


def build_of(side, values, extra=None):
    """The Build a look's sliders stand for: morph.presets read backwards — the base (made a woman's by `sex`), each
    body slider's change on it. What a rule that asks for the figure's build (human.FIGURE) must be given."""
    look = sliders(side, values, extra)
    b, b1, f = body.Build(), body.Build(), copy.deepcopy(face.PEOPLE["base"].face)
    morph.sex(b1, f, False)
    for k in vars(b):
        setattr(b, k, getattr(b, k) + (getattr(b1, k) - getattr(b, k)) * look["sex"])
    for name, part, step, lo, hi in morph.PARAMS:
        if part == "b" and look.get(name):
            setattr(b, name, float(np.clip(getattr(b, name) + look[name] * step, lo, hi)))
    return b


# --------------------------------------------------------------------------- the figure as arrays

def evaluated(obj):
    """World positions of an object's vertices as Blender poses them (shapes and skeleton)."""
    ev = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    me = ev.to_mesh()
    co = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", co)
    ev.to_mesh_clear()
    m = np.array(obj.matrix_world)
    return co.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]


def bone_moves(rig):
    """(bones, 4, 4): each bone's move from the rest pose to the world, in the rig's order of bones."""
    mw = np.array(rig.matrix_world)
    return np.stack([mw @ np.array(rig.pose.bones[b.name].matrix) @ np.linalg.inv(np.array(b.matrix_local)) for b in rig.data.bones])


def skin(co, W, moves):
    """Points carried by the weighted sum of the bones' moves."""
    M = np.tensordot(W, moves, (1, 0))
    return np.einsum("nij,nj->ni", M[:, :3, :3], co) + M[:, :3, 3]


class Part:
    def __init__(self, obj, bones):
        me = obj.data
        self.obj, self.name, n = obj, obj.name, len(me.vertices)
        keys = me.shape_keys
        co = np.empty(n * 3)
        (keys.key_blocks[0].data if keys else me.vertices).foreach_get("co", co)
        self.basis = co.reshape(-1, 3).copy()
        self.shapes = {}
        for kb in (keys.key_blocks[1:] if keys else []):
            kb.data.foreach_get("co", co)
            self.shapes[kb.name] = co.reshape(-1, 3) - self.basis
        me.calc_loop_triangles()
        t = np.empty(len(me.loop_triangles) * 3, np.int32)
        me.loop_triangles.foreach_get("vertices", t)
        self.tris = t.reshape(-1, 3).astype(int)
        self.polygon = np.empty(len(me.loop_triangles), np.int32)
        me.loop_triangles.foreach_get("polygon_index", self.polygon)
        self.links = measure.Links(self.tris, n)
        at = {b: i for i, b in enumerate(bones)}
        self.raw = np.zeros((n, len(bones)))
        group = [at.get(g.name, -1) for g in obj.vertex_groups]
        for v in me.vertices:
            for g in v.groups:
                if group[g.group] >= 0:
                    self.raw[v.index, group[g.group]] = g.weight
        self.W = self._unit(self.raw)
        self.built = self.W
        self.hidden = obj.hide_render
        self.cards = self.name.startswith(CARDS)
        self.kind = "skin" if self.name == "AccentHead" else "cloth"
        self.local = self.basis
        self.region = None

    @staticmethod
    def _unit(W):
        return W / np.maximum(W.sum(1, keepdims=True), 1e-12)          # (the armature divides by the sum: so does the game)

    def weigh(self, W):
        self.raw, self.W = W, self._unit(W)

    def components(self):
        """Connected pieces of the mesh, the biggest first: [vertex indices]."""
        out = [np.unique(self.tris[f]) for f in measure.clusters(np.arange(len(self.tris)), self.links)]
        return sorted(out, key=len, reverse=True)


class Figure:
    def __init__(self, who, models, outfit=None, extra=None):
        self.who, self.models = who, models
        self.outfit = outfit or outfit_of(who)
        self.rig, self.objects, self.side, self.preset, self.missing = dress(who, models, self.outfit)
        self.values = self.preset["values"] if self.preset else None
        self.bones = [b.name for b in self.rig.data.bones]
        bpy.context.view_layer.update()
        self.parts = {n: Part(o, self.bones) for n, o in self.objects.items()}
        self.scale = np.array(self.rig.matrix_world)
        self.chains = None
        self.look(extra)

    def look(self, extra=None):
        """The shapes of the preset with some sliders set anew: on the arrays and on the objects' shape keys."""
        from humanlib import clothes
        self.extra = dict(extra or {})
        self.sliders = sliders(self.side, self.values, self.extra)
        w = keys_of(self.sliders)
        self.chains = self.chains or clothes.hand_chains()
        for p in self.parts.values():
            p.local = p.basis + sum((w[k] * d for k, d in p.shapes.items() if w.get(k)), np.zeros(3))
            p.region = measure.regions(p.local, body.J, self.chains)
            for kb in (p.obj.data.shape_keys.key_blocks[1:] if p.obj.data.shape_keys else []):
                kb.slider_min, kb.slider_max, kb.value = 0.0, 1.0, float(w.get(kb.name, 0.0))
        self.build = build_of(self.side, self.values, self.extra)

    def rest(self, name):
        m = self.scale
        return self.parts[name].local @ m[:3, :3].T + m[:3, 3]

    def posed(self, name, moves):
        return skin(self.parts[name].local, self.parts[name].W, moves)

    def carried(self, name, moves):
        """Each face's rest normal turned as the bones of its corners turn."""
        p = self.parts[name]
        _, n0 = measure.face_normals(p.local, p.tris)
        A = np.tensordot(p.W[p.tris].mean(1), moves[:, :3, :3], (1, 0))
        # (a normal goes by the cofactors: right for a blend of turns that shrinks, too)
        cof = np.stack([np.cross(A[:, 1], A[:, 2]), np.cross(A[:, 2], A[:, 0]), np.cross(A[:, 0], A[:, 1])], 1)
        return measure.unit(np.einsum("nij,nj->ni", cof, n0))

    def check_skin(self, moves):
        """The farthest any vertex is from where Blender's own armature puts it, mm."""
        return max(float(np.linalg.norm(self.posed(n, moves) - evaluated(p.obj), axis=1).max()) for n, p in self.parts.items() if len(p.basis)) * 1e3

    def to_objects(self):
        """The arrays' weights written onto the objects (a saved scene shows what was measured)."""
        for p in self.parts.values():
            if p.W is p.built:
                continue
            p.obj.vertex_groups.clear()
            for j, b in enumerate(self.bones):
                g = p.obj.vertex_groups.new(name=b)
                for i in np.nonzero(p.W[:, j] > 0)[0]:
                    g.add([int(i)], float(p.W[i, j]), "REPLACE")


# --------------------------------------------------------------------------- the weights by the rules of now

class _Noting:
    """numpy for a module of the weight rules, writing down every table of weights the moment it is cut to the four
    strongest (they all ask for the fourth largest by np.sort / np.argsort along the bones): what the cut takes away is
    seen without a copy of the rules here."""

    def __init__(self, stage, notes):
        self._stage, self._notes = stage, notes

    def __getattr__(self, k):
        return getattr(np, k)

    def _note(self, m, kw):
        if getattr(m, "ndim", 0) == 2 and m.shape[1] > 4 and kw.get("axis") == 1:
            self._notes.append((self._stage, np.array(m)))

    def sort(self, m, **kw):
        self._note(m, kw)
        return np.sort(m, **kw)

    def argsort(self, m, **kw):
        self._note(m, kw)
        return np.argsort(m, **kw)


def _pieces(p):
    """The pieces human.py skinned a part as: [(its piece's name, vertices)]. A part joins several (a hood with its
    hoodie), each skinned by its own bones: told apart as the mesh's connected pieces."""
    groups = p.components()
    part, _, slot = p.name.partition(".")
    side = lambda v: "L" if p.basis[v, 0].mean() > 0 else "R"
    if p.name == "AccentHead":
        return [("head" if p.basis[v, 2].max() > 1.7 else f"hand.{side(v)}", v) for v in groups]
    if slot == "feet":
        return [(f"shoe.{side(v)}", v) for v in groups]
    if slot == "bottom":
        return [({"Outfit": "trousers", "EyeDetails": "belt", "AccentBand": "cable"}[part], v) for v in groups]
    return [("top" if k == 0 else f"laid.{k}", v) for k, v in enumerate(groups)]


def reweight(fig, mode="preset"):
    """The parts weighed anew by human.py's rules of now, every vertex keeping its index.

    mode "preset": on the geometry of the character as dressed (its shapes on), the rules given that character's own
    Build. mode "base": on the base's own geometry with the base's Build — what a rebuild would put into the files: the
    game has one mesh and one set of weights for all its people, so a rule's effect in the game is this one's.

    Returns {build, geometry, parts: {name: {changed, farthest change}}, cuts: {stage: {region: loss}}}."""
    import human as H
    from humanlib import arm, build, skinning, trunk
    build_now = fig.build if mode == "preset" else copy.deepcopy(body.BUILDS["base"])
    notes, cuts, report = [], {}, {}
    seg = {n: (np.array(a), np.array(b)) for n, (a, b) in anim.bone_segments().items()}
    was = H.FIGURE
    H.FIGURE = build_now
    mods = {H: "part_weights", build: "build.weights", trunk: "trunk.weights", arm: "arm", skinning: "skinning"}
    for m, stage in mods.items():
        m.np = _Noting(stage, notes)
    try:
        for p in fig.parts.values():
            if p.cards or p.name in ("Sclera",) or p.name.endswith((".head", ".eyes")):
                continue                                               # (on the head's bone alone)
            geo = p.local if mode == "preset" else p.basis
            W = np.zeros_like(p.built)
            for name, v in _pieces(p):
                had = [fig.bones[j] for j in np.nonzero((p.built[v] > 1e-4).any(0))[0]]
                q = type("Piece", (), {})()
                q.name, q.part = name, p.name.split(".")[0]
                if name == "top":                                      # (the vest and the shirt under it have a name of their own there)
                    sleeves = any(b.startswith(("upper_arm", "forearm")) for b in had)
                    q.name = "shirt" if q.part == "Outfit" and sleeves else "vest" if q.part == "BodyClothes" and not sleeves else name
                # (the helper bones are given by the rules themselves; a rolled sleeve may be left with nothing else of its forearm)
                q.bones = sorted({f"forearm.{b[-1]}" if b.startswith("forearm_twist") else b for b in had if not b.startswith(trunk.HALF)})
                notes.clear()
                w = H.part_weights(q, geo[v], seg)
                for b, x in w.items():
                    W[v, fig.bones.index(b)] = x
                for stage, m in notes:
                    if len(m) == len(v):
                        kept = np.where(m >= np.partition(m, -4, axis=1)[:, -4][:, None], m, 0)
                        kept = kept / np.maximum(kept.sum(1, keepdims=True), 1e-12)
                        _, lost = measure.cut_loss(m, kept)
                        full = m / np.maximum(m.sum(1, keepdims=True), 1e-12)
                        for r in np.unique(p.region[v]):
                            k = p.region[v] == r
                            s, _ = measure.cut_loss(full[k], kept[k])
                            at = cuts.setdefault(stage, {}).setdefault(f"{p.name}:{r}", dict(vertices=0, cut=0, lost_max=0.0, lost_sum=0.0, dominant_changed=0,
                                                                                            dominant_weight_change_max=0.0, helper_weight_change_max=0.0))
                            at["vertices"] += s["vertices"]
                            at["cut"] += s["cut"]
                            at["lost_sum"] = round(at["lost_sum"] + float(lost[k].sum()), 4)
                            at["dominant_changed"] += s["dominant_changed"]
                            for f in ("lost_max", "dominant_weight_change_max", "helper_weight_change_max"):
                                at[f] = max(at[f], s[f])
            d = np.abs(W - p.built).max(1)
            report[p.name] = dict(vertices=len(d), changed_over_0_05=int((d > 0.05).sum()), farthest=round(float(d.max()), 4), median=round(float(np.median(d)), 5))
            p.weigh(W)
    finally:
        for m in mods:
            m.np = np
        H.FIGURE = was
    return dict(mode=mode, rules=sorted(H.skinning.RULES), build={k: round(float(v), 4) for k, v in vars(build_now).items()},
                geometry="the preset's shapes" if mode == "preset" else "the base's, no shapes", parts=report, cuts=cuts)


def field_check(fig):
    """Whether the Build restored from the sliders is the one the shapes were made for: how far each garment vertex's
    distance from the body's field has moved from what it was on the base, mm — asked of the restored Build and, beside
    it, of the base's (what a check on the wrong build would have read)."""
    from humanlib import trunk
    out = {}
    for name, p in fig.parts.items():
        if name.split(".")[-1] not in ("top", "bottom"):
            continue
        was = trunk.body(p.basis, body.BUILDS["base"])
        near = np.abs(was) < 0.05
        if not near.any():
            continue
        d = lambda b: np.abs(trunk.body(p.local[near], b) - was[near]) * 1e3
        own, base = d(fig.build), d(body.BUILDS["base"])
        out[name] = dict(own_median_mm=round(float(np.median(own)), 2), own_p95_mm=round(float(np.percentile(own, 95)), 2),
                         base_median_mm=round(float(np.median(base)), 2), base_p95_mm=round(float(np.percentile(base, 95)), 2))
    return out
