"""The nurses' skeleton, one for all their looks, and how a pose of it is written. The takes are in acts.py (standing, riding,
hauling, switched off) and blows.py (the needle, the mallet).

As with the guards (guards/rig.py) the rest pose is the stance she is modelled in, and a pose says how far each bone has moved
from it, in the model's space. What differs: she has no feet. Her wheel stands under `root`; everything above it leans about
the axle (`carriage`), her shins stand fast in the fork, both knees give together and the pelvis is carried on the thighs. A
hand that holds something is put where the thing is (`hold`), the free one where it reaches (`reach`); the arms are solved.

What hangs — skirts, apron, the bow's tails, the veil — is not posed: `hang` lets it swing after the
body through a whole take (CHAINS), so that a looped take's cloth comes round to where it began."""
import math
from math import pi

import bpy
from mathutils import Matrix as M, Quaternion, Vector as V

from guards.rig import FPS, about, bend, frame, turn

from . import machine as mc
from .machine import AXLE, ELBOW, FIST, GRIP, HAMMER_UP, HEAD, HIP, KNEE, PALM, PELVIS, SHOULDER, SIDE, SYRINGE, WHEEL_R, WRIST

R = math.radians

HIPS = (HIP[1] + HIP[-1]) / 2
KNEES = (KNEE[1] + KNEE[-1]) / 2
WAIST = (PELVIS @ V((.010, -.014, 1.085)), V((.010, -.015, 1.132)))
NECK = V((0, .006, 1.452))
SKULL = HEAD @ V((0, -.004, 1.530))
NEEDLE = (SYRINGE.to_3x3() @ V((0, 0, 1))).normalized()             # along the syringe, to its point
RING = V((-.279, .083, .985))                                       # of the bracket on her belt that the mallet hangs in (dress.belt)
HANDLE = V((0, -math.cos(HAMMER_UP), math.sin(HAMMER_UP)))          # along the mallet in her hand, to its head
IN_FIST = M.Translation(GRIP[1]) @ M.Rotation(pi / 2 - HAMMER_UP, 4, "X")          # the mallet's own frame (machine.mallet) in her left hand
CURL = {1: 1.13, -1: .98}                                           # how far each fist is closed (machine.arm)


def _fist(s, k):
    """Where the fingers begin (k = 0), their second joints (1), the thumb (2): in the model."""
    X = PALM[s] @ M.Diagonal((*FIST, 1))
    if k == 2:
        return X @ V((-.040 * s, -.008, .018))
    return X @ (M.Translation((0, 0, .082)) @ M.Rotation(CURL[s] * .75, 4, "X") @ M.Translation((0, 0, .042 * k))).translation


# name: (parent, head, tail)
BONES = {"root": (None, V((0, 0, 0)), V((0, 0, .1))),
         "axle": ("root", AXLE, V((0, 0, .24))), "wheel": ("axle", AXLE, AXLE + V((0, -.09, 0))), "fork": ("axle", V((0, 0, .30)), V((0, 0, .44)))}
for _s, _n in SIDE.items():
    BONES[f"thigh.{_n}"] = ("fork", KNEE[_s], HIP[_s])
BONES |= {"pelvis": ("fork", PELVIS @ V((.010, .006, .960)), PELVIS @ V((.010, -.010, 1.060))), "spine": ("pelvis", *WAIST), "chest": ("spine", WAIST[1], V((0, 0, 1.40))),
          "neck": ("chest", NECK, SKULL), "head": ("neck", SKULL, HEAD @ V((0, .010, 1.76)))}
for _s, _n in SIDE.items():
    BONES |= {f"upper_arm.{_n}": ("chest", SHOULDER[_s], ELBOW[_s]), f"forearm.{_n}": (f"upper_arm.{_n}", ELBOW[_s], WRIST[_s]), f"hand.{_n}": (f"forearm.{_n}", WRIST[_s], _fist(_s, 0)),
              f"fingers.{_n}": (f"hand.{_n}", _fist(_s, 0), _fist(_s, 1)), f"tips.{_n}": (f"fingers.{_n}", _fist(_s, 1), GRIP[_s] + (GRIP[_s] - _fist(_s, 1)) * .4),
              f"thumb.{_n}": (f"hand.{_n}", _fist(_s, 2), _fist(_s, 2) + PALM[_s].to_3x3() @ V((0, -.03, .01)))}
BONES |= {"syringe": ("hand.R", GRIP[-1], SYRINGE @ V((0, 0, .10))), "plunger": ("syringe", SYRINGE @ V((0, 0, -.045)), SYRINGE @ V((0, 0, -.10))),
          "hammer": ("hand.L", GRIP[1], GRIP[1] + HANDLE * .2), "hammer_belt": ("pelvis", RING, RING - V((0, 0, .105)))}

# (the skirt before her turns about her hips and her knees themselves, a half with each leg: it lies on them, or swings out before them)
# what hangs: the first bone's name -> (parent, the joints from the top, which way is away from her, how stiffly it keeps
# its shape under its parent (the rest hangs straight down), how much of its parent's twist it takes)
CHAINS = {}
for _n, _out, _top, _mid, _low in (("FL", (0, -1, 0), HIP[1], KNEE[1], (.070, -.070, .340)), ("FR", (0, -1, 0), HIP[-1], KNEE[-1], (-.070, -.080, .360)), ("B", (0, 1, 0), (.012, .175, .945), (.008, .185, .760), (0, .180, .470)),
                                   ("L", (1, 0, 0), (.190, .020, .945), (.186, .008, .760), (.186, 0, .470)), ("R", (-1, 0, 0), (-.170, .020, .945), (-.172, .008, .760), (-.180, 0, .470))):
    CHAINS[f"skirt.{_n}"] = ("pelvis", (_top, _mid, _low), _out, .30, 1.0)
for _n, _x in (("L", 1), ("R", -1)):
    CHAINS[f"tail.{_n}"] = ("pelvis", ((.03 * _x, .172, .930), (.045 * _x, .212, .800), (.060 * _x, .218, .660)), (0, 1, 0), .30, 1.0)
CHAINS["veil."] = ("head", ((0, .130, 1.640), (0, .186, 1.470), (0, .180, 1.260)), (0, 1, 0), .35, .45)
for _n, (_parent, _joints, *_) in CHAINS.items():
    BONES[_n + "1"] = (_parent, V(_joints[0]), V(_joints[1]))
    BONES[_n + "2"] = (_n + "1", V(_joints[1]), V(_joints[2]))


def skeleton():
    arm = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", arm)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, head, tail) in BONES.items():
        b = arm.edit_bones.new(name)
        b.head, b.tail = head, tail
        if parent:
            b.parent = arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return rig


# --------------------------------------------------------------------------- poses

def square(along, near, at=V()):
    """The frame at `at` with its x along `along` and its z as near to `near` as it can be."""
    x = along.normalized()
    z = (near - x * near.dot(x)).normalized()
    y = z.cross(x)
    return M(((x.x, y.x, z.x, at.x), (x.y, y.y, z.y, at.y), (x.z, y.z, z.z, at.z), (0, 0, 0, 1)))


def aim(yaw, pitch):
    """A direction, degrees: yaw to her left of ahead, pitch up."""
    y, p = R(yaw), R(pitch)
    return V((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p)))


THING = {-1: ("syringe", NEEDLE), 1: ("hammer", HANDLE)}
HELD = {s: square(THING[s][1], WRIST[s] - ELBOW[s], GRIP[s]) for s in (1, -1)}
STEADY = .20                                                        # how much a hand that holds something keeps from turning about the forearm
OPEN = {s: square(PALM[s].to_3x3() @ V((0, 0, 1)), PALM[s].to_3x3() @ V((0, -1, 0)), WRIST[s]) for s in (1, -1)}     # x: along the fingers, z: out of the palm


class Pose:
    """How far each bone has moved from the rest stance: matrices in the model's space. `off`: what could not be done (metres
    out of an arm's reach, degrees a wrist is bent), for the check."""
    def __init__(self):
        self.d, self.off = {"root": M()}, {}

    def follow(self, bone, r=None):
        """The bone goes with its parent, turned by r about its joint."""
        parent, head, _ = BONES[bone]
        self.d[bone] = self.d[parent] @ (about(head, r) if r else M())

    def carriage(self, at=(0, 0), lean=0.0, roll=0.0, yaw=0.0, sink=0.0, knee=0.0, hips=(0, 0, 0), shift=(0, 0)):
        """The wheel at (x, y), having rolled there; all above it leant forward about the axle, rolled to its left and turned
        about the ground; the springs in by `sink`; the knees bent by `knee` degrees, the pelvis level over them but for its
        own turn `hips` and its `shift` (sideways, up)."""
        base = M.Translation((at[0], at[1], 0)) @ turn(0, roll, yaw)
        self.d["axle"] = base @ about(AXLE, turn(lean))
        self.d["wheel"] = base @ about(AXLE, turn(math.degrees(-at[1] / WHEEL_R)))
        self.d["fork"] = self.d["axle"] @ M.Translation((0, 0, -sink))
        self.d["pelvis"] = self.d["fork"] @ about(KNEES, turn(-knee)) @ M.Translation((shift[0], 0, shift[1])) @ about(HIPS, turn(hips[0] + knee, hips[1], hips[2]))
        side = self.d["pelvis"].to_3x3() @ V((1, 0, 0))
        for s, n in SIDE.items():
            k, h = self.d["fork"] @ KNEE[s], self.d["pelvis"] @ HIP[s]
            r = frame(h - k, side) @ frame(HIP[s] - KNEE[s], V((1, 0, 0))).transposed()
            self.d["thigh." + n] = M.Translation(k) @ r.to_4x4() @ M.Translation(-KNEE[s])
            self.off["hip"] = max(self.off.get("hip", 0), abs((h - k).length - (HIP[s] - KNEE[s]).length))

    def trunk(self, spine=(0, 0, 0), chest=(0, 0, 0), neck=(0, 0, 0), head=(0, 0, 0)):
        for b, r in (("spine", spine), ("chest", chest), ("neck", neck), ("head", head)):
            self.follow(b, turn(*r))

    def look(self, yaw, pitch=0.0, tilt=0.0, share=.35):
        """The head turned so that she looks `yaw` degrees to her left of ahead and `pitch` down in the model's space, whatever
        the body does, `share` of it done by the neck."""
        to = turn(pitch, tilt, yaw)
        there = self.d["chest"].to_quaternion()
        turned = there.inverted() @ to.to_quaternion()
        self.follow("neck", Quaternion().slerp(turned, share).to_matrix().to_4x4())
        self.follow("head", (Quaternion().slerp(turned, share).inverted() @ turned).to_matrix().to_4x4())

    def arm(self, s, wrist, pole):
        """The arm solved to a wrist's place, its elbow towards `pole`. Returns where the wrist gets."""
        n = SIDE[s]
        upper, lower = "upper_arm." + n, "forearm." + n
        a, b, c = SHOULDER[s], ELBOW[s], WRIST[s]
        root = self.d["chest"] @ a
        mid, end = bend(root, wrist, (b - a).length, (c - b).length, pole)
        rest, side = (V((-1, 0, 0)) if s > 0 else (b - a).cross(c - b)), pole.cross(wrist - root)
        for bone, p0, p1, q0, q1 in ((upper, a, b, root, mid), (lower, b, c, mid, end)):
            r = frame(q1 - q0, side) @ frame(p1 - p0, rest).transposed()
            self.d[bone] = M.Translation(q0) @ r.to_4x4() @ M.Translation(-p0)
        return end

    def _hand(self, s, m, fingers=(0, 0, 0)):
        n = SIDE[s]
        self.d["hand." + n] = m
        x = PALM[s].to_3x3() @ V((1, 0, 0))
        for b, a in zip(("fingers.", "tips.", "thumb."), fingers):
            self.follow(b + n, M.Rotation(R(-a), 4, x))

    def hold(self, s, grip, along, pole, flip=0.0, push=0.0):
        """The right hand (-1) with the syringe, the left (1) with the mallet: its grip at `grip`, the thumb's side of the fist
        along `along`, the back of the hand in line with the forearm as well as it goes. flip: the syringe turned over in the
        hand, degrees; push: its plunger pressed in, metres."""
        near, along = (grip - self.d["chest"] @ SHOULDER[s] - pole * .25).normalized(), along.normalized()
        for _ in range(14):
            m = square(along, near, grip) @ HELD[s].inverted()
            end = self.arm(s, m @ WRIST[s], pole)
            arm = self.d["forearm." + SIDE[s]]
            fore = (end - arm @ ELBOW[s]).normalized()
            held = arm.to_3x3() @ HELD[s].to_3x3()                  # how it would lie in a hand that does not turn at the wrist
            steady = held.col[0].rotation_difference(along) @ held.col[2]
            # (where the tool runs along the forearm, "in line with it" says nothing of how the hand is turned: it would spin)
            near = near * .4 + (fore - along * fore.dot(along) + steady * STEADY).normalized() * .6
        miss = end - m @ WRIST[s]
        self.off["arm." + SIDE[s]] = miss.length
        self.off["wrist." + SIDE[s]] = math.degrees(math.asin(max(-1, min(1, fore.normalized().dot(along.normalized())))))
        self._hand(s, M.Translation(miss) @ m)
        thing, axis = THING[s]
        if s > 0:
            self.follow(thing)
        else:
            self.follow(thing, M.Rotation(R(flip), 4, PALM[s].to_3x3() @ V((0, 1, 0))))
            self.d["plunger"] = self.d["syringe"] @ M.Translation(axis * push)

    def reach(self, s, wrist, pole, fingers=None, palm=None, open=(0, 0, 0), bent=(0, 0, 0)):
        """A free hand: the wrist's place; the fingers along `fingers`, the palm facing `palm` (else in line with the forearm,
        turned by `bent`); how far the fist is opened: its fingers, their tips, the thumb, degrees."""
        n = SIDE[s]
        end = self.arm(s, wrist, pole)
        self.off["arm." + n] = (end - wrist).length
        if fingers is None:
            self.follow("hand." + n, turn(*bent))
            m = self.d["hand." + n]
        else:
            m = square(fingers, palm, end) @ OPEN[s].inverted()
        self._hand(s, m, open)
        self.follow("hammer")

    def lay(self, m):
        """The mallet of her left hand laid where the frame m says, whatever the hand does: in the air, or back on her belt."""
        self.d["hammer"] = m @ IN_FIST.inverted()

    def finish(self):
        """What was not posed goes with its parent."""
        for b, (parent, _, _) in BONES.items():
            if b not in self.d:
                self.d[b] = self.d[parent].copy()

    def apply(self, rig):
        for name, (parent, _, _) in BONES.items():
            pb = rig.pose.bones[name]
            rest = pb.bone.matrix_local
            basis = rest.inverted() @ (self.d[parent].inverted() if parent else M()) @ self.d[name] @ rest
            q = basis.to_quaternion()
            if q.dot(pb.rotation_quaternion) < 0:
                q.negate()
            pb.rotation_quaternion = q
            pb.location = basis.to_translation()


# --------------------------------------------------------------------------- what hangs

SWING, CALM = 2 * pi * 1.25, .72                                    # how fast cloth swings to where it hangs (radians a second), how soon it comes to rest
CARRIED = .62                                                       # the share of her own movement that heavy cloth simply goes along with
MOST = {"skirt": .50, "tail": .95, "veil": .60}                     # how far out it can swing: the tangent of its angle to the plumb line


def _legs():
    """What the skirts must clear: points down both legs, the bone each moves with, how thick the leg is there."""
    out = []
    for s, n in SIDE.items():
        out += [("thigh." + n, HIP[s].lerp(KNEE[s], t), r) for t, r in ((.35, .092), (.70, .078))]
        out += [("fork", KNEE[s] + V((0, -.012, .006)), .078), ("fork", KNEE[s].lerp(mc.ANKLE[s], .45), .056)]
    return out


LEGS = _legs()


def _arc(a, b):
    return a.rotation_difference(b)


def hang(poses, seconds, loops, wind=0.0):
    """Lets what hangs swing through a take: `poses` its frames, `seconds` how long it lasts in the game, wind: how fast the
    air runs back past her, metres a second. A looped take is run three times over."""
    dt = seconds / (len(poses) - 1)
    steps = max(1, math.ceil(dt / .008))
    h = dt / steps
    for name, (parent, joints, out, stiff, twist) in CHAINS.items():
        J, out = [V(j) for j in joints], V(out)
        L = [(b - a).length for a, b in zip(J, J[1:])]
        P, speed = None, [V(), V()]
        for turn_ in range(3 if loops else 1):
            for i, pose in enumerate(poses):
                D = pose.d[parent]
                over = pose.d["chest"] if parent == "head" else D
                q = Quaternion().slerp(D.to_quaternion(), 1) if twist >= 1 else over.to_quaternion().slerp(D.to_quaternion(), twist)
                away = (over.to_3x3() @ out).normalized()
                top = D @ J[0]
                aims = []
                for k in (0, 1):                                    # where each half would hang if it had come to rest
                    rest = J[k + 1] - J[k]
                    kept = q @ rest
                    d = (kept.normalized() * stiff + rest.normalized() * (1 - stiff)).normalized()
                    d += (V((0, 1, 0)) * .028 * wind * (1 if k else .6))
                    aims.append(d.normalized())
                if P is None:                                       # it begins at rest, lying on what it lies on
                    P = [_clear(name, pose, top, top + aims[0] * L[0], L[0], away, 0)]
                    P.append(_clear(name, pose, P[0], P[0] + aims[1] * L[1], L[1], away, 1))
                if i:                                               # (a looped take's first frame is its last one)
                    before = last
                    for j in (0, 1):
                        P[j] = P[j] + (top - before) * CARRIED
                    before = top - (top - before) * (1 - CARRIED)
                    for n in range(steps):
                        at = before.lerp(top, (n + 1) / steps)
                        for k in (0, 1):
                            goal = at + aims[k] * L[k]
                            speed[k] += ((goal - P[k]) * SWING ** 2 - speed[k] * 2 * CALM * SWING) * h
                            new = P[k] + speed[k] * h
                            d = (new - at).normalized()
                            speed[k] -= d * speed[k].dot(d)
                            free = at + d * L[k]
                            new = _clear(name, pose, at, free, L[k], away, k)
                            if (new - free).length > 1e-6:          # it lies against something: it does not bounce off
                                push = (new - free).normalized()
                                speed[k] -= push * min(0, speed[k].dot(push))
                            P[k] = new
                            at = new
                last = top.copy()
                at = top
                for k, b in enumerate((name + "1", name + "2")):
                    rest = J[k + 1] - J[k]
                    r = _arc(q @ rest, P[k] - at) @ q
                    pose.d[b] = M.Translation(at) @ r.to_matrix().to_4x4() @ M.Translation(-J[k])
                    at = P[k].copy()
    for pose in poses:
        pose.d["hammer_belt"] = belted(pose)


def belted(pose):
    """The mallet on her belt hangs by its ring: half of what tips her does not tip it."""
    D = pose.d["pelvis"]
    up = D.to_3x3() @ V((0, 0, 1))
    return about(D @ RING, Quaternion().slerp(_arc(up, V((0, 0, 1))), .5).to_matrix().to_4x4()) @ D


def _clear(name, pose, at, p, length, away, k):
    """p, a joint of a chain that hangs from `at`, moved out of what it hangs against — her legs, her back for the veil — and
    back if it has swung out further than such a cloth can (MOST)."""
    d = (p - at).normalized()
    if name.startswith("skirt.F"):                                  # never behind the leg it lies on, nor far to the side of it
        s = 1 if name[-1] == "L" else -1
        lies = (pose.d["fork"] @ KNEE[s] - pose.d["pelvis"] @ HIP[s] if k == 0 else pose.d["fork"].to_3x3() @ (V(CHAINS[name][1][2]) - KNEE[s])).normalized()
        fore = V((away.x, away.y, 0)).normalized()
        side = V((-fore.y, fore.x, 0))
        a, least = math.atan2(d.dot(fore), -d.z), math.atan2(lies.dot(fore), -lies.z) + R(3)
        a = min(max(a, least), least + math.atan(MOST["skirt"]))
        s = min(max(d.dot(side), lies.dot(side) - .05), lies.dot(side) + .05)
        c = math.sqrt(1 - s * s)
        return at + (side * s + fore * (math.sin(a) * c) - V((0, 0, math.cos(a) * c))) * length
    if name.startswith("skirt"):
        away = V((away.x, away.y, 0)).normalized()
        need = -.05 if k == 0 else -.16
        for bone, q, r in LEGS:
            w = pose.d[bone] @ q
            drop = at.z - w.z
            if .03 < drop < length + .05:
                need = max(need, ((w - at).dot(away) + r) / max(drop, .07))
    elif name.startswith("tail"):
        need = -.02
    else:                                                           # the veil lies on her back
        w = pose.d["chest"] @ V((0, .128, 1.36))
        need = -.12 if k or at.z - w.z < .05 else max(-.1, ((w - at).dot(away) + .012) / max(.10, at.z - w.z))
    out = d.dot(away)
    down = math.sqrt(max(1e-6, 1 - out * out))
    most = max(MOST[name.split(".")[0]], need)
    slope = min(max(out / down, need), most)
    if d.z > -.05 or abs(slope - out / down) > 1e-9:
        flat = d - away * out
        flat.z = min(flat.z, -.3)                                   # (never upwards)
        t = math.atan(slope)
        d = flat.normalized() * math.cos(t) + away * math.sin(t)
        d.normalize()
        return at + d * length
    return p


# --------------------------------------------------------------------------- the takes

class Take:
    """frames: its length at FPS; loops; pose(P, phase 0..1) writes a pose; seconds: how long it lasts in the game (a blow is
    played by hand, not by the clock); speed: how fast she rides in it, metres a second."""
    def __init__(self, frames, loops, pose, seconds=None, speed=0.0):
        self.frames, self.loops, self.pose, self.speed = frames, loops, pose, speed
        self.seconds = seconds or frames / FPS

    def poses(self):
        out = []
        for f in range(self.frames + 1):
            P = Pose()
            self.pose(P, f / self.frames)
            P.finish()
            out.append(P)
        hang(out, self.seconds, self.loops, self.speed)
        return out


def animate(rig, takes):
    """Every take baked, frame by frame, into an action of its name."""
    bpy.context.scene.render.fps = FPS
    rig.animation_data_create()
    for name, take in takes.items():
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        rig.animation_data.action = act
        for f, P in enumerate(take.poses()):
            P.apply(rig)
            for pb in rig.pose.bones:
                pb.keyframe_insert("rotation_quaternion", frame=f + 1)
                pb.keyframe_insert("location", frame=f + 1)
    rig.animation_data.action = None
    for pb in rig.pose.bones:                                       # (the file's own pose: the rest pose)
        pb.rotation_quaternion = Quaternion()
        pb.location = V()
