"""Linus's skeleton, which bones move a point of his skin (`weights`), and his poses (`Pose`): how far each bone has moved from the stance he is
modelled in (body.STAND). The trunk and the head are turned, hands and feet are put where they stand, the limbs are solved to them.

The game finds by name: "pack" (what he carries hangs on it), "neck" and "head" (turned to a player), "eye.L/.R" (they look first), "ear.L/.R"."""
import math

import bpy
import numpy as np
from mathutils import Matrix as M, Quaternion, Vector as V

import body
from fur import step
from guards.rig import about, bend, ease, frame, keys, turn, wave  # noqa: F401 (the takes read them from here)

FPS = 30
S = body.Shape(**body.DEAR)
SIDE = {1: "L", -1: "R"}                                              # (+x is his left)


def _v(p, s=1):
    return V((float(p[0]) * s, float(p[1]), float(p[2])))


_fore, _palm = S.arms[1][1], S.arms[1][2]
_hind, _sole = S.hind, S.sole
SCAPULA, SHOULDER, ELBOW, WRIST, KNUCKLE, TIP = ({s: _v(p, s) for s in SIDE} for p in (
    (0.040, -0.128, 0.366), _fore[0], _fore[1], _fore[3], _palm + (0, -0.014, 0), _palm + (0, -0.050, -0.005)))
HIP, KNEE, HEEL, BALL, TOE = ({s: _v(p, s) for s in SIDE} for p in (_hind[0], _hind[1], _hind[3], _sole + (0, -0.014, 0), _sole + (0, -0.045, -0.004)))
NECK, NAPE, FACE = V((0, -0.165, 0.322)), _v(S.from_head((0, 0.022, -0.022))), _v(S.from_head((0, -0.100, -0.012)))
TAIL = [_v(p) for p in S.tail]
LINE = np.array([tuple(p) for p in TAIL])
TAIL5 = []
_share = np.concatenate([[0], np.linalg.norm(np.diff(LINE, axis=0), axis=1).cumsum()])
for _t in np.linspace(0, _share[-1], 6):
    TAIL5.append(V([float(np.interp(_t, _share, LINE[:, k])) for k in range(3)]))
RUMP = V((0, 0.165, 0.305))                                           # the hips' middle
BIB = V((0, -0.275, 0.305))                                           # what the kerchief's corner hangs from, under its roll

# name: (parent, head, tail)
BONES = {"root": (None, V((0, 0, 0)), V((0, 0, .1))), "pelvis": ("root", RUMP, V((0, 0.055, 0.335))), "spine": ("pelvis", V((0, 0.055, 0.335)), V((0, -0.065, 0.335))),
         "chest": ("spine", V((0, -0.065, 0.335)), NECK), "neck": ("chest", NECK, NAPE), "head": ("neck", NAPE, FACE),
         "pack": ("spine", V((0, 0.010, 0.455)), V((0, 0.010, 0.555))), "bib": ("chest", BIB, BIB + V((0, 0.02, -0.09)))}
for _i in range(5):
    BONES[f"tail{_i + 1}"] = (f"tail{_i}" if _i else "pelvis", TAIL5[_i], TAIL5[_i + 1])
for _s, _n in SIDE.items():
    BONES[f"ear.{_n}"] = ("head", _v(S.from_head(S.ear_at * (_s, 1, 1))), _v(S.from_head((S.ear_at + 2.5 * body.ear_middle(sum(S.ear_out) / 2)) * (_s, 1, 1))))
    _e = S.eye_at * (_s, 1, 1)
    BONES[f"eye.{_n}"] = ("head", _v(S.from_head(_e)), _v(S.from_head(_e + S.eye_way * (_s, 1, 1) * 0.02)))
    BONES[f"shoulder.{_n}"] = ("chest", SCAPULA[_s], SHOULDER[_s])
    BONES[f"upper_arm.{_n}"] = (f"shoulder.{_n}", SHOULDER[_s], ELBOW[_s])
    BONES[f"forearm.{_n}"] = (f"upper_arm.{_n}", ELBOW[_s], WRIST[_s])
    BONES[f"paw.{_n}"] = (f"forearm.{_n}", WRIST[_s], KNUCKLE[_s])
    BONES[f"fingers.{_n}"] = (f"paw.{_n}", KNUCKLE[_s], TIP[_s])
    BONES[f"thigh.{_n}"] = ("pelvis", HIP[_s], KNEE[_s])
    BONES[f"shin.{_n}"] = (f"thigh.{_n}", KNEE[_s], HEEL[_s])
    BONES[f"foot.{_n}"] = (f"shin.{_n}", HEEL[_s], BALL[_s])
    BONES[f"toes.{_n}"] = (f"foot.{_n}", BALL[_s], TOE[_s])
STILL = ("root", "pack")                                              # (they move no skin)


def skeleton():
    arm = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", arm)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, head, tail) in BONES.items():
        b = arm.edit_bones.new(name)
        b.head, b.tail, b.use_deform = head, tail, name not in STILL
        if parent:
            b.parent = arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return rig


# --------------------------------------------------------------------------- what moves with what

def _down(p, line, joints, soft):
    """Shares of the bones along a limb: `line` its points, `joints` the indices where one bone ends and the next begins, each over `soft` metres."""
    line = np.array([tuple(q) for q in line])
    lens = np.linalg.norm(np.diff(line, axis=0), axis=1)
    at = np.concatenate([[0], lens.cumsum()])
    share, _, _ = body.along(p, line)
    t = share * at[-1]
    past = [step(t, at[j] - w, at[j] + w) for j, w in zip(joints, soft)]
    return [(1 if i == 0 else past[i - 1]) - (past[i] if i < len(past) else 0) for i in range(len(past) + 1)]


def weights(p, near=0.010, only=None):
    """{bone: (N,)} for points of the skin as he stands; `only`: the parts it may hang on (a strap goes with the trunk, not with the leg beside it)."""
    d = {k: v if only is None or k in only else np.full(len(p), 1.0) for k, v in body.parts(S, p).items()}
    least = np.min(np.stack(list(d.values())), 0)
    w = {k: np.exp(-(v - np.minimum(least, 9)) / near) * (v < 1.0) for k, v in d.items()}
    total = sum(w.values())
    w = {k: v / total for k, v in w.items()}
    out = {}

    def add(bone, share):
        out[bone] = out.get(bone, 0) + share
    y = p[:, 1]
    hip, rib = step(y, 0.005, 0.115), step(y, -0.005, -0.130)
    left = step(p[:, 0], -0.012, 0.012)
    blade = np.exp(-((np.abs(p[:, 0]) - 0.060) / 0.034) ** 2 - ((y + 0.145) / 0.060) ** 2) * step(p[:, 2], 0.215, 0.285) * 0.65 * w["trunk"]
    add("shoulder.L", blade * left)
    add("shoulder.R", blade * (1 - left))
    t = w["trunk"] - blade
    add("pelvis", t * hip)
    add("chest", t * rib)
    add("spine", t * (1 - hip) * (1 - rib))
    a, b = np.array(tuple(NECK)), np.array(tuple(NAPE))
    u = ((p - a) @ (b - a)) / ((b - a) @ (b - a))
    add("chest", w["neck"] * step(u, 0.45, -0.10))
    add("head", w["neck"] * step(u, 0.55, 1.10))
    add("neck", w["neck"] * (1 - step(u, 0.45, -0.10) - step(u, 0.55, 1.10)))
    h = S.to_head(p)
    e = body.in_ear(S, h)
    ear = step(np.linalg.norm(e * (1, 0.45, 1), axis=1), 1.35, 1.05) * step(e[:, 2], -0.55, -0.10) * w["head"]
    add("ear.L", ear * (h[:, 0] > 0))
    add("ear.R", ear * (h[:, 0] <= 0))
    add("head", w["head"] - ear)
    for s, n in SIDE.items():
        mine = left if s > 0 else 1 - left
        for bones, line, joints, soft, part in (
                (("upper_arm", "forearm", "paw", "fingers"), (SHOULDER[s], ELBOW[s], WRIST[s], KNUCKLE[s], TIP[s]), (1, 2, 3), (0.026, 0.014, 0.007), "fore"),
                (("thigh", "shin", "foot", "toes"), (HIP[s], KNEE[s], HEEL[s], BALL[s], TOE[s]), (1, 2, 3), (0.034, 0.018, 0.009), "hind")):
            for bone, k in zip(bones, _down(p, line, joints, soft)):
                add(f"{bone}.{n}", k * w[part] * mine)
    for i, k in enumerate(_down(p, TAIL5, (1, 2, 3, 4), (0.034,) * 4)):
        add(f"tail{i + 1}", k * w["tail"])
    names = list(out)
    W = np.stack([out[k] for k in names], 1)
    low = np.sort(W, 1)[:, -4:-3]                                      # (the four strongest of each point)
    W = np.where(W >= np.maximum(low, 0.01), W, 0)
    W /= W.sum(1, keepdims=True)
    return dict(zip(names, W.T))


def bib_weights(p):
    """The kerchief: its roll goes with the neck's root, its corner hangs on a bone of its own."""
    w = weights(p, only=("trunk", "neck"))
    k = step(BIB.z - p[:, 2], 0.004, 0.055) * step(-p[:, 1], 0.200, 0.250)
    return {**{b: v * (1 - k) for b, v in w.items()}, "bib": k}


def bound(o, w, rig):
    """The object's points given their bones."""
    for bone, share in w.items():
        g = o.vertex_groups.new(name=bone)
        for i in np.nonzero(share > 0.002)[0]:
            g.add([int(i)], float(share[i]), "REPLACE")
    o.parent = rig
    m = o.modifiers.new("Rig", "ARMATURE")
    m.object = rig


# --------------------------------------------------------------------------- poses

def rot(x=0, y=0, z=0):
    """Degrees, as `turn`: x nods down, y leans to his left, z turns to his left."""
    return turn(x, y, z).to_3x3()


class Pose:
    """How far each bone has moved from the stance: matrices in the model's space."""
    def __init__(self):
        self.d = {"root": M()}

    def go(self, bone, p):
        return self.d[bone] @ p

    def follow(self, bone, r=None):
        """The bone goes with its parent, turned by r about its joint."""
        parent, head, _ = BONES[bone]
        self.d[bone] = self.d[parent] @ (about(head, r) if r else M())

    def face(self, bone, r):
        """The bone at its joint, looking its own way whatever its parent does."""
        parent, head, _ = BONES[bone]
        self.d[bone] = M.Translation(self.d[parent] @ head) @ r.to_4x4() @ M.Translation(-head)

    def trunk(self, at, r, spine=(0, 0, 0), chest=(0, 0, 0)):
        """The rump moved by `at` and turned by r (about the hips), the back bent after it."""
        self.d["pelvis"] = M.Translation(V(at)) @ about(RUMP, r)
        self.follow("spine", turn(*spine))
        self.follow("chest", turn(*chest))
        self.follow("pack")

    def look(self, r, neck=0.5, ears=((0, 0, 0), (0, 0, 0)), eyes=(0, 0), dip=(0, 0, 0)):
        """The head turned so in the world (3 × 3), the neck `neck` of the way from the breast and `dip` more (degrees: it carries the head, its look
        stays); ears (left, right) turned on it, eyes (right, up) degrees."""
        q0, q1 = self.d["chest"].to_quaternion(), r.to_quaternion()
        self.face("neck", q0.slerp(q1, neck).to_matrix() @ rot(*dip))
        self.gaze(r, ears, eyes)

    def crane(self, at, r, ears=((0, 0, 0), (0, 0, 0))):
        """The neck stretched towards a place in the world, the head on it turned so."""
        c = self.d["chest"]
        self.face("neck", (c.to_3x3() @ (NAPE - NECK)).rotation_difference(V(at) - c @ NECK).to_matrix() @ c.to_3x3())
        self.gaze(r, ears)

    def gaze(self, r, ears, eyes=(0, 0)):
        self.face("head", r)
        for s, e in zip((1, -1), ears):
            self.follow(f"ear.{SIDE[s]}", turn(*e))
            self.follow(f"eye.{SIDE[s]}", turn(-eyes[1], 0, -eyes[0]))

    def bib(self, back):
        """The kerchief's corner swung back against his breast by degrees (forward: below 0), as it hangs when he stands up."""
        self.follow("bib", turn(back, 0, 0))

    def tail(self, *turns):
        for i, r in enumerate(turns):
            self.follow(f"tail{i + 1}", turn(*r))

    def tail_along(self, *points):
        """The tail laid along a line in the world: each bone aimed at the next of five points from where it is, twisting no more than it must."""
        for i, p in enumerate(points):
            name = f"tail{i + 1}"
            parent, a, b = BONES[name]
            r = self.d[parent].to_3x3()
            at = self.d[parent] @ a
            self.face(name, (r @ (b - a)).rotation_difference(V(p) - at).to_matrix() @ r)

    def _limb(self, upper, lower, target, pole):
        parent, a, b = BONES[upper]
        c = BONES[lower][2]
        root = self.d[parent] @ a
        mid, end = bend(root, target, (b - a).length, (c - b).length, pole)
        rest, now = (b - a).cross(c - b), (mid - root).cross(end - mid)
        for bone, p0, p1, q0, q1 in ((upper, a, b, root, mid), (lower, b, c, mid, end)):
            r = frame(q1 - q0, now) @ frame(p1 - p0, rest).transposed()
            self.d[bone] = M.Translation(q0) @ r.to_4x4() @ M.Translation(-p0)
        return end

    def arm(self, s, hand, blade=(0, 0, 0), pole=None, curl=0.0):
        """A hand put where the matrix says (it moves the hand as it stands), the shoulder blade turned, the fingers curled by degrees."""
        n = SIDE[s]
        self.follow(f"shoulder.{n}", turn(*blade))
        pole = pole or self.d["chest"].to_3x3() @ V((0.25 * s, 1, 0.1))
        end = self._limb(f"upper_arm.{n}", f"forearm.{n}", hand @ WRIST[s], pole)
        self.d[f"paw.{n}"] = M.Translation(end - hand @ WRIST[s]) @ hand
        self.follow(f"fingers.{n}", turn(curl, 0, 0))

    def leg(self, s, foot, toes=0.0, pole=None):
        n = SIDE[s]
        pole = pole or self.d["pelvis"].to_3x3() @ V((0.35 * s, -1, 0.1))
        end = self._limb(f"thigh.{n}", f"shin.{n}", foot @ HEEL[s], pole)
        self.d[f"foot.{n}"] = M.Translation(end - foot @ HEEL[s]) @ foot
        self.follow(f"toes.{n}", turn(toes, 0, 0))

    def apply(self, rig):
        now = {}
        if "bib" not in self.d:
            self.follow("bib")
        for name, (parent, _, _) in BONES.items():
            pb = rig.pose.bones[name]
            now[name] = self.d[name] @ pb.bone.matrix_local
            if parent:
                basis = (rig.pose.bones[parent].bone.matrix_local.inverted() @ pb.bone.matrix_local).inverted() @ now[parent].inverted() @ now[name]
            else:
                basis = pb.bone.matrix_local.inverted() @ now[name]
            q = basis.to_quaternion()
            if q.dot(pb.rotation_quaternion) < 0:
                q.negate()
            pb.rotation_quaternion = q
            pb.location = basis.to_translation()


def placed(rest, at, r=None):
    """What takes the point `rest` to `at`, turned by r about it."""
    return M.Translation(V(at)) @ (r.to_4x4() if r is not None else M()) @ M.Translation(-rest)


def hand_to(s, at, way, down):
    """The hand with its wrist at `at`, pointing `way`, its palm looking `down`."""
    way = V(way).normalized()
    down = (V(down) - way * V(down).dot(way)).normalized()
    r0 = frame(V((0, -1, 0)), V((0, 0, -1)))
    return placed(WRIST[s], at, frame(way, down) @ r0.transposed())


def paw_at(s, x, y, z=0.0, pitch=0.0):
    """A forepaw on the floor: the palm's middle at (x, y), lifted by z, rolled over its knuckles by `pitch` degrees (the wrist up)."""
    k = KNUCKLE[s]
    return M.Translation(V((x - k.x, y - k.y, z))) @ about(V((k.x, k.y, 0.004)), turn(pitch, 0, 0))


def foot_at(s, x, y, z=0.0, pitch=0.0, out=0.0):
    """A hind foot with its ball at (x, y), lifted by z, the heel rolled up by `pitch` degrees over the ball, the toes `out` degrees to its side."""
    b = BALL[s]
    return M.Translation(V((x - b.x, y - b.y, z))) @ about(V((b.x, b.y, 0.006)), turn(pitch, 0, out * s))


def animate(rig, takes):
    """Every take as an action of its name: {name: (frames, loops, pose(P, phase))}."""
    bpy.context.scene.render.fps = FPS
    rig.animation_data_create()
    for name, (frames, _, pose) in takes.items():
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        rig.animation_data.action = act
        for f in range(frames + 1):
            P = Pose()
            pose(P, f / frames)
            P.apply(rig)
            for pb in rig.pose.bones:
                pb.keyframe_insert("rotation_quaternion", frame=f + 1)
                pb.keyframe_insert("location", frame=f + 1)
    rig.animation_data.action = None
    for pb in rig.pose.bones:                                          # (the file's own pose: as he stands)
        pb.rotation_quaternion = Quaternion()
        pb.location = V()
