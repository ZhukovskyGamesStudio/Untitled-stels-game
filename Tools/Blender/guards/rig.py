"""The guards' skeleton and their base takes: Idle, Walk, Run, Rest (at its charging station) and Off (switched off); the blows are in blows.py.
The rest pose is the stance the body is modelled in (guards/body.py). A pose is written as how far each bone has moved
from that stance, in the model's space (`Pose`): the pelvis, the trunk, where the feet and the staff are — the legs and the
arms are solved to them. The walking takes stand still on the spot: the ground runs under them at SPEED."""
import math
from math import cos, pi, sin

import bpy
from mathutils import Matrix as M, Quaternion, Vector as V

from .body import ANKLE, C, ELBOW, FOOT_YAW, HEAD, HIP, KNEE, NECK, PALM, SHOULDER, SIDE, STAFF0, STAFF1, WRIST

FPS = 30
SPEED = {"Walk": 1.8, "Run": 4.0}       # metres a second the ground runs under a take: the patrol's and the chase's speed
WAIST = V((0, .03, 1.02))
SPINE = V((0, .05, 1.12))
KNUCKLES = {s: PALM[s] @ V((0, 0, .082)) for s in (-1, 1)}
TOE = {s: V((ANKLE[s].x, ANKLE[s].y, 0)) + M.Rotation(FOOT_YAW[s], 3, "Z") @ V((0, -.11, .02)) for s in (-1, 1)}
CROWN = HEAD + (C.to_3x3() @ V((0, 0, .02))) + V((0, -.02, .24))

# name: (parent, head, tail)
BONES = {"root": (None, V((0, 0, 0)), V((0, 0, .2))), "hips": ("root", V((0, .01, .94)), V((0, .01, 1.02))),
         "spine": ("hips", WAIST, SPINE), "chest": ("spine", SPINE, NECK), "neck": ("chest", NECK, HEAD), "head": ("neck", HEAD, CROWN)}
for _s, _n in SIDE.items():
    BONES[f"upper_arm.{_n}"] = ("chest", SHOULDER[_s], ELBOW[_s])
    BONES[f"forearm.{_n}"] = (f"upper_arm.{_n}", ELBOW[_s], WRIST[_s])
    BONES[f"hand.{_n}"] = (f"forearm.{_n}", WRIST[_s], KNUCKLES[_s])
    BONES[f"fingers.{_n}"] = (f"hand.{_n}", KNUCKLES[_s], PALM[_s] @ V((0, -.03, .13)))
    BONES[f"thigh.{_n}"] = ("hips", HIP[_s], KNEE[_s])
    BONES[f"shin.{_n}"] = (f"thigh.{_n}", KNEE[_s], ANKLE[_s])
    BONES[f"foot.{_n}"] = (f"shin.{_n}", ANKLE[_s], TOE[_s])
    BONES[f"toe.{_n}"] = (f"foot.{_n}", TOE[_s], TOE[_s] + M.Rotation(FOOT_YAW[_s], 3, "Z") @ V((0, -.07, 0)))
BONES["staff"] = ("hand.L", V((.44, -.42, 1.17)), STAFF1)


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

def about(p, r):
    """A turn r (a matrix) about the point p."""
    return M.Translation(p) @ r.to_4x4() @ M.Translation(-V(p))


def turn(x=0, y=0, z=0):
    """Degrees: x nods forward (chin down), y leans to its left, z turns to its left."""
    return (M.Rotation(math.radians(z), 4, "Z") @ M.Rotation(math.radians(y), 4, "Y") @ M.Rotation(math.radians(x), 4, "X"))


def frame(along, side):
    z = along.normalized()
    x = (side - z * side.dot(z)).normalized()
    y = z.cross(x)
    return M(((x.x, y.x, z.x), (x.y, y.y, z.y), (x.z, y.z, z.z)))


def bend(a, b, l0, l1, pole):
    """The middle joint of a two-part limb from a to b, bent towards `pole`; and where its end gets."""
    d = b - a
    L = min(d.length, (l0 + l1) * .9995)
    d.normalize()
    k = (l0 * l0 - l1 * l1 + L * L) / (2 * L)
    out = (pole - d * pole.dot(d)).normalized()
    return a + d * k + out * math.sqrt(max(0, l0 * l0 - k * k)), a + d * L


class Pose:
    """How far each bone has moved from the rest stance: matrices in the model's space."""
    def __init__(self):
        self.d = {"root": M()}

    def put(self, bone, m):
        self.d[bone] = m

    def follow(self, bone, r=None):
        """The bone goes with its parent, turned by r about its joint."""
        parent, head, _ = BONES[bone]
        self.d[bone] = self.d[parent] @ (about(head, r) if r else M())

    def limb(self, upper, lower, target, pole, side0, side1):
        """The two bones solved so that the lower one's end is at the target; side0/side1: the joint's axis at rest and now."""
        parent, a, b = BONES[upper]
        c = BONES[lower][2]
        root = self.d[parent] @ a
        mid, end = bend(root, target, (b - a).length, (c - b).length, pole)
        for bone, p0, p1, q0, q1 in ((upper, a, b, root, mid), (lower, b, c, mid, end)):
            r = frame(q1 - q0, side1) @ frame(p1 - p0, side0).transposed()
            self.d[bone] = M.Translation(q0) @ r.to_4x4() @ M.Translation(-p0)
        return end

    def leg(self, s, foot, toe=0.0, out=0.0):
        """The leg to a foot put where the matrix says; the toes bent up by `toe` degrees; the knee turned out."""
        n = SIDE[s]
        self.put("foot." + n, foot)
        turned = self.d["hips"].to_3x3() @ V((1, 0, 0)) * .4 + foot.to_3x3() @ (M.Rotation(FOOT_YAW[s], 3, "Z") @ V((1, 0, 0))) * .6
        turned.z = 0
        turned = M.Rotation(math.radians(out) * s, 3, "Z") @ turned.normalized()
        end = self.limb("thigh." + n, "shin." + n, foot @ ANKLE[s], M.Rotation(-pi / 2, 3, "Z") @ turned, V((1, 0, 0)), turned)
        self.d["foot." + n] = M.Translation(end - foot @ ANKLE[s]) @ foot
        axis = M.Rotation(FOOT_YAW[s], 3, "Z") @ V((1, 0, 0))
        self.follow("toe." + n, M.Rotation(math.radians(toe), 4, axis))

    def arm(self, s, target, pole):
        """The arm to a wrist's place."""
        n = SIDE[s]
        rest = (ELBOW[s] - SHOULDER[s]).cross(WRIST[s] - ELBOW[s])
        root = self.d["chest"] @ SHOULDER[s]
        side = pole.cross(target - root)
        return self.limb("upper_arm." + n, "forearm." + n, target, pole, rest, side)

    def staff(self, m, pole=V((.55, .8, -.35))):
        """The staff put where the matrix says, the hand that holds it with it, the arm after them."""
        end = self.arm(1, m @ WRIST[1], pole)
        m = M.Translation(end - m @ WRIST[1]) @ m               # (out of reach: the staff comes along)
        for b in ("hand.L", "fingers.L", "staff"):
            self.put(b, m)

    def apply(self, rig):
        now = {}
        for name, (parent, _, _) in BONES.items():
            pb = rig.pose.bones[name]
            now[name] = self.d[name] @ pb.bone.matrix_local
            basis = now[name] if not parent else (rig.pose.bones[parent].bone.matrix_local.inverted() @ pb.bone.matrix_local).inverted() @ now[parent].inverted() @ now[name]
            if not parent:
                basis = pb.bone.matrix_local.inverted() @ now[name]
            q = basis.to_quaternion()
            if q.dot(pb.rotation_quaternion) < 0:
                q.negate()
            pb.rotation_quaternion = q
            pb.location = basis.to_translation()


def step(s, x, y, z=0.0, pitch=0.0, yaw=0.0):
    """A foot put at (x, y), `yaw` degrees out: rolled by `pitch` degrees — over the ball when positive (the heel up), over the
    heel when negative (the toes up) — and lifted by z. x, y: the ankle's place with the foot flat."""
    a = ANKLE[s]
    flat = M.Rotation(math.radians(yaw) * s - FOOT_YAW[s], 4, "Z")
    ahead = flat.to_3x3() @ (M.Rotation(FOOT_YAW[s], 3, "Z") @ V((0, -1, 0)))
    side = V((-ahead.y, ahead.x, 0))
    base = V((x, y, 0))
    pivot = base + ahead * (.115 if pitch > 0 else -.10)
    return M.Translation(V((0, 0, z))) @ about(pivot, M.Rotation(math.radians(pitch), 4, side)) @ M.Translation(base) @ flat @ M.Translation((-a.x, -a.y, 0))


def ease(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def keys(t, *points):
    """An eased value through (time, value) points."""
    if t <= points[0][0]:
        return points[0][1]
    for (a, x), (b, y) in zip(points, points[1:]):
        if t <= b:
            return x + (y - x) * ease((t - a) / (b - a))
    return points[-1][1]


def wave(p, turns=1, shift=0.0):
    return sin(2 * pi * (p * turns + shift))


# --------------------------------------------------------------------------- the takes

HANG = V((-.1, .9, -.25))                                       # the free arm's elbow points back


def planted(tilt_x=0.0, tilt_y=0.0, twist=0.0, at=V()):
    """The staff standing on the floor on its foot, tilted a little (degrees: x — its top forward, y — to the left)."""
    return M.Translation(at) @ about(V((STAFF0.x, STAFF0.y, 0)), turn(tilt_x, tilt_y, twist))


def trunk(P, hips, spine=(0, 0, 0), chest=(0, 0, 0), neck=(0, 0, 0), head=(0, 0, 0)):
    P.put("hips", hips)
    for b, r in (("spine", spine), ("chest", chest), ("neck", neck), ("head", head)):
        P.follow(b, turn(*r))


def hanging(P, swing, inward=0.0, bend_=0.0, curl=0.0, stiff=.35):
    """The free (right) arm: swung forward by degrees from its rest, the elbow bent more."""
    P.follow("upper_arm.R", turn(-swing, inward, 0))
    P.follow("forearm.R", turn(-bend_, 0, 0))
    P.follow("hand.R", turn(swing * stiff * .4, 0, 0))
    P.follow("fingers.R", M.Rotation(math.radians(curl), 4, PALM[-1].to_3x3() @ V((1, 0, 0))))


def idle(P, p):
    """On post: leaning on its staff, the weight drifting from leg to leg, the head turning in small stops like a camera's."""
    sway, breath = wave(p), wave(p, 2, -.1)
    look = keys(p, (0, -6), (.10, -6), (.16, 13), (.40, 13), (.45, 6), (.58, 6), (.66, -22), (.88, -22), (.95, -6), (1, -6))
    tick = 1.2 * wave(p, 5) * (.5 + .5 * wave(p, 1, .3))
    hips = M.Translation((.016 * sway, .006 * wave(p, 1, .2), -.014 + .004 * breath)) @ about(WAIST, turn(0, -1.4 * sway, 1.2 * wave(p, 1, .15)))
    trunk(P, hips, (.8 * breath, .8 * sway, 0), (1.1 * breath, .8 * sway, .12 * look), (0, 0, .25 * look), (-.8 * breath + .10 * abs(look), tick * .4, .63 * look + tick * .3))
    P.leg(-1, step(-1, ANKLE[-1].x, ANKLE[-1].y, yaw=12))
    P.leg(1, step(1, ANKLE[1].x, ANKLE[1].y, yaw=21))
    P.staff(planted(.5 * breath, .7 * sway))
    hanging(P, 1.5 * wave(p, 1, -.12), .8 * sway, 2 + 1.5 * breath, 4 * wave(p, 2, .3))


def foot_at(p, speed, period, stance, x, lift, strike, off, yaw, ahead, s):
    """A walking foot at the phase p (0: it lands): on the ground it runs back with it, then swings forward over it."""
    p %= 1.0
    way = speed * period
    y0, y1 = ahead, ahead + way * stance
    if p < stance:
        t = p / stance
        pitch = -strike * (1 - ease(t / .22)) if t < .22 else off * ease((t - .52) / .48) ** 1.4
        return step(s, x, y0 + (y1 - y0) * t, 0, pitch, yaw), -max(0, pitch) * .85
    t = (p - stance) / (1 - stance)
    v = way * (1 - stance)                                      # the ground's speed: the foot leaves and lands without a jerk
    h00, h10, h01, h11 = 2 * t ** 3 - 3 * t * t + 1, t ** 3 - 2 * t * t + t, -2 * t ** 3 + 3 * t * t, t ** 3 - t * t
    y = h00 * y1 + h10 * v * .8 + h01 * y0 + h11 * v * .5
    pitch = keys(t, (0, off), (.45, off * .35), (.85, -strike), (1, -strike))
    toe = -max(0, off * (1 - ease(t / .35))) * .85
    tips = .115 * sin(math.radians(max(0, pitch + toe)))        # the toes straighten while the foot still points down: clear of the floor
    return step(s, x, y, max(lift * sin(pi * t ** .85) ** 1.3, tips), pitch, yaw), toe


WALK, RUN = 27 / FPS, 19 / FPS                                  # a cycle's length: two steps


def walk(P, p):
    """The rounds: a heavy hunched stride, the staff set down with every step of the right leg and leaned on."""
    two = cos(4 * pi * (p - .06))                               # lowest just after each foot lands
    side = sin(2 * pi * (p - .05))                              # + while the right leg (it lands at 0) carries
    twist = cos(2 * pi * p)                                     # + the right leg ahead
    hips = M.Translation((-.026 * side, -.01, -.074 - .016 * two)) @ about(WAIST, turn(3, 2.6 * side, 6.5 * twist))
    trunk(P, hips, (1.5 + .8 * two, -1.8 * side, -4 * twist), (.5 + 1.2 * two, -1.6 * side, -7.5 * twist), (-1.5, 0, 2.5 * twist), (-2.5 - 1.4 * two, 1.2 * side, 2.8 * twist))
    for s in (-1, 1):
        f, toe = foot_at(p + (0 if s < 0 else .5), SPEED["Walk"], WALK, .60, s * .112, .085, 15, 40, 9, -.50, s)
        P.leg(s, f, toe)
    # the staff: on the ground from 0 to .52 of the cycle, running back with it, then carried forward
    q = (p + .03) % 1.0
    way = SPEED["Walk"] * WALK
    hold = .50
    if q < hold:
        y, z = -.36 + way * q, 0
    else:
        t = (q - hold) / (1 - hold)
        v = way * (1 - hold)
        h = (2 * t ** 3 - 3 * t * t + 1, t ** 3 - 2 * t * t + t, -2 * t ** 3 + 3 * t * t, t ** 3 - t * t)
        y, z = h[0] * (-.36 + way * hold) + h[1] * v * .7 + h[2] * -.36 + h[3] * v * .6, .10 * sin(pi * t) ** 1.2
    grip = -.02 - .075 * cos(2 * pi * (q - .06))                # how far the hand swings: the staff's tilt follows from it
    tilt = math.degrees(math.atan2(y - grip, 1.17))
    P.staff(M.Translation((-.03, y, z)) @ planted(tilt, 1.5))
    hanging(P, -4 - 20 * twist, 2 * side, 12 - 9 * twist, 6)


def run(P, p):
    """The chase: thrown forward, long steps, the staff trailed at its side, its top ahead."""
    two = cos(4 * pi * (p - .10))
    side = sin(2 * pi * (p - .04))
    twist = cos(2 * pi * p)
    hips = M.Translation((-.018 * side, -.03, -.085 - .034 * two)) @ about(WAIST, turn(11, 2.5 * side, 9 * twist))
    trunk(P, hips, (4 + 2 * two, -1.5 * side, -6 * twist), (3 + 2 * two, -1.5 * side, -11 * twist), (-7, 0, 4 * twist), (-11 - 2 * two, 0, 4.5 * twist))
    for s in (-1, 1):
        f, toe = foot_at(p + (0 if s < 0 else .5), SPEED["Run"], RUN, .33, s * .095, .24, 8, 52, 5, -.42, s)
        P.leg(s, f, toe)
    grip = V((.415, -.41, 1.17))                                # where the staff is held: trailed low at its side, its top ahead
    held = P.d["chest"] @ V((.40, -.10 + .03 * twist, .93))
    P.staff(M.Translation(held - grip) @ about(grip, turn(58 + 3 * two, 4, -5 + 2 * twist)), V((.5, .85, .1)))
    hanging(P, 2 - 44 * twist, 4 * side, 46 - 16 * twist, 34)


def rest(P, p):
    """At its charging station: upright against it, the head down, both hands low, a slow swell of its drives."""
    breath = wave(p)
    hips = M.Translation((.004 * breath, .015, -.012 + .003 * breath)) @ about(WAIST, turn(-6, 0, 0))
    trunk(P, hips, (-7 + .4 * breath, 0, 0), (-9 + .7 * breath, 0, 0), (7, 0, 3), (17 + .6 * breath, 2, 9))
    P.leg(-1, step(-1, -.135, .0, yaw=10))
    P.leg(1, step(1, .14, .02, yaw=12))
    P.staff(planted(-1.5, -1.5, 0, V((-.02, .10, 0))))
    hanging(P, -7 + .5 * breath, 0, -12, -6)


def off(P, p):
    """Switched off: the knees give, it hangs on its planted staff, the chin on the chest, the free arm dead."""
    fall = keys(p, (0, 0), (.42, 1.08), (.55, .96), (.68, 1.02), (1, 1))
    late = keys(p, (.06, 0), (.55, 1.12), (.72, .94), (.88, 1.0), (1, 1))
    hips = M.Translation((.03 * fall, -.015 * fall, -.014 - .165 * fall)) @ about(WAIST, turn(9 * fall, 4 * fall, -5 * fall))
    trunk(P, hips, (9 * fall, 2 * fall, 0), (13 * late, 5 * late, 5 * late), (10 * late, 3 * late, 0), (24 * late, 8 * late, -6 * (1 - late)))
    P.leg(-1, step(-1, ANKLE[-1].x, ANKLE[-1].y, yaw=12), 0, 4 * fall)
    P.leg(1, step(1, ANKLE[1].x, ANKLE[1].y, yaw=21), 0, 8 * fall)
    P.staff(planted(-5 * late, 2 * late), V((.8, .5, .3 - .5 * (1 - fall))))
    hanging(P, 22 * late, 3 * late, -14 * late, -8 * late)


# name: (frames, loops, the pose at a phase 0..1)
TAKES = {"Idle": (180, True, idle), "Walk": (round(WALK * FPS), True, walk), "Run": (round(RUN * FPS), True, run), "Rest": (120, True, rest), "Off": (36, False, off)}


def animate(rig):
    bpy.context.scene.render.fps = FPS
    rig.animation_data_create()
    for name, (frames, _, pose) in TAKES.items():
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
    for pb in rig.pose.bones:                                   # (the file's own pose: the rest pose)
        pb.rotation_quaternion = Quaternion()
        pb.location = V()


def show(rig, take, phase):
    """Puts the rig into a take's pose (pictures)."""
    P = Pose()
    TAKES[take][2](P, phase)
    P.apply(rig)
    return P
