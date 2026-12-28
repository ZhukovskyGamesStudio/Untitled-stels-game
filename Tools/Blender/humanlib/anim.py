"""The skeleton and the takes of the rigged human (in place: the game moves the body, the takes move the limbs).

The rest pose is the A-pose of humanlib.body. A pose is written in the figure's own axes — forward / outward / twist
in degrees for every bone, whatever way the bone lies — and the takes are built from a few shared pieces: a stance
(how the legs stand and the pelvis hangs), arms hanging, breathing, a gait.
"""
import math

import bpy
from mathutils import Matrix, Quaternion, Vector

from .body import J, side

FPS = 30


def _bones(chains=None):
    b = [("hips", J["hips"], J["spine"], None), ("spine", J["spine"], J["chest"], "hips"), ("chest", J["chest"], J["neck"] - (0, 0.005, 0.03), "spine"),
         ("neck", J["neck"], J["head"], "chest"), ("head", J["head"], J["crown"], "neck")]
    if chains is None:
        from . import clothes
        chains = clothes.hand_chains()                                 # every finger: knuckle, two joints, tip
    for s, sd in ((1, "L"), (-1, "R")):
        m = lambda p: side(p, s)
        b += [(f"shoulder.{sd}", m(J["clavicle"]), m(J["shoulder"]), "chest"),
              (f"upper_arm.{sd}", m(J["shoulder"]), m(J["elbow"]), f"shoulder.{sd}"),
              (f"forearm.{sd}", m(J["elbow"]), m(J["wrist"]), f"upper_arm.{sd}"),
              (f"hand.{sd}", m(J["wrist"]), m(J["knuckle"]), f"forearm.{sd}"),
              (f"thigh.{sd}", m(J["hip"]), m(J["knee"]), "hips"),
              (f"shin.{sd}", m(J["knee"]), m(J["ankle"]), f"thigh.{sd}"),
              (f"foot.{sd}", m(J["ankle"]), m(J["ball"]), f"shin.{sd}"),
              (f"toe.{sd}", m(J["ball"]), m(J["toe"]), f"foot.{sd}")]
        for finger in FINGERS:
            pts = chains[finger]
            for i in range(3):
                b.append((f"{finger}.{i + 1}.{sd}", m(pts[i]), m(pts[i + 1]), f"{finger}.{i}.{sd}" if i else f"hand.{sd}"))
        from . import arm
        for name, head, tail in arm.twist_bones():           # the forearm's skin held back from its twist (arm.TWISTS)
            b.append((f"{name}.{sd}", m(head), m(tail), f"forearm.{sd}"))
        from . import trunk
        name, head, tail = trunk.half_bone()                 # the shoulder's skin carried half of the arm's turn (trunk.HALF)
        b.append((f"{name}.{sd}", m(head), m(tail), f"shoulder.{sd}"))
    return b


GRIP_ALONG, GRIP_DEEP = 0.100, 0.030     # a bar in the closed fist: this far from the wrist along the hand and into the palm, metres
KNEEL_AHEAD, KNEE_ON = 0.235, 0.066     # on the knees: how far they are ahead of the hips, and a knee joint's height over the floor it rests on, metres
HEEL_BACK = 0.06                        # the heel's end of the sole lies this far behind the ankle, metres
# three bones a finger (1 from the knuckle … 3 the tip); a take bends "fingers" / "thumb" as a whole (Poser.bend)
FINGERS = ("thumb", "index", "middle", "ring", "little")
CURL = (0.85, 1.0, 0.6)                 # how a finger's curl is shared between its three joints
MANNEQUIN = _bones()                    # the tailor's mannequin's (body.J): what the clothes are weighed by
BONES = MANNEQUIN                       # the skeleton's: the figure's own joints once `use_figure` is called


def use_hand(chains):
    """The skeleton's finger bones on another hand's joints ({finger: [knuckle, joint, joint, tip]} of the left hand):
    a figure with its own hands calls it before `skeleton`."""
    global BONES, MANNEQUIN
    BONES = MANNEQUIN = _bones(chains)


def use_figure(on=True):
    """The skeleton on the figure's joints (humanlib/figure.py) — the same bones, names and parents — or back on the mannequin's."""
    global BONES
    from . import figure
    BONES = figure.bones() if on else MANNEQUIN


def skeleton():
    arm = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", arm)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    for o in bpy.context.scene.objects:
        o.select_set(o == rig)
    bpy.ops.object.mode_set(mode="EDIT")
    for name, h, t, parent in BONES:
        eb = arm.edit_bones.new(name)
        eb.head, eb.tail = Vector(h), Vector(t)
        eb.roll = 0.0
        if parent:
            eb.parent = arm.edit_bones[parent]
            eb.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return rig


def bone_segments():
    """Every bone's head and tail on the mannequin: what the clothes and the skin are weighed by (the skeleton itself may stand
    on the figure's joints: use_figure)."""
    return {name: (Vector(h), Vector(t)) for name, h, t, _ in MANNEQUIN}


# --------------------------------------------------------------------------- posing

SQUARE = 0.5                    # how far a finger's hinge in the takes is turned square to the finger (0: the anatomy's, 1: the humanoid's)


class Poser:
    """Poses the rig in the figure's axes: x to its left, -y its front, z up (degrees)."""

    def __init__(self, rig):
        self.rig = rig
        self.rest = {b.name: b.matrix_local.to_3x3() for b in rig.data.bones}
        self.q = {}
        self.loc = {}

    def clear(self):
        self.q = {name: Quaternion() for name in self.rest}
        self.loc = {}

    def turn(self, bone, axis, degrees):
        """A rotation about one of the figure's axes ((1,0,0) pitches, (0,1,0) rolls, (0,0,1) turns to its left)."""
        self.q[bone] = self.q[bone] @ Quaternion(Vector(axis), math.radians(degrees))

    def _dir(self, bone):
        b = self.rig.data.bones[bone]
        return (b.tail_local - b.head_local).normalized()

    def _towards(self, bone, where, fallback):
        """The axis about which a positive turn swings the bone's end towards `where` (whatever way the bone lies)."""
        d = self._dir(bone)
        a = d.cross(Vector(where))
        return a.normalized() if a.length > 0.25 else Vector(fallback)

    def bend(self, bone, fwd=0.0, out=0.0, twist=0.0):
        """A limb swung forward (its end towards the figure's front; a hand, fingers and a thumb: towards the palm),
        outward (away from the body) and twisted about its own length (outward for a positive angle). Degrees."""
        s = -1.0 if bone.endswith(".R") else 1.0
        base, sd = bone.split(".")[0], bone.split(".")[-1]
        from . import arm as A
        side_of = lambda v: Vector((v[0] * s, v[1], v[2]))            # (a left hand's axis on this side: its turn runs the other way)
        if bone == f"thumb.{sd}":
            # the whole thumb: its first bone swings across the palm (opposition) and closes a little, its two outer
            # joints — hinges — close it over the fingers
            k = side_of(A.way_world(A.thumb_hinge()))
            self.q[f"thumb.1.{sd}"] = (self.q[f"thumb.1.{sd}"] @ Quaternion(side_of(A.way_world((1, 0, 0))), math.radians(2.6 * fwd) * s)
                                       @ Quaternion(k, math.radians(-0.3 * fwd) * s))
            self.bend(f"thumb.2.{sd}", fwd=0.6 * fwd)
            self.bend(f"thumb.3.{sd}", fwd=1.3 * fwd)
            return
        if base == "fingers":
            # the whole hand's fingers: every joint takes its share of the curl; the little finger closes a little more
            # than the index, as a hand does (no more than this: the game's humanoid does not follow it further)
            for k, finger in enumerate(FINGERS[1:]):
                for i, share in enumerate(CURL):
                    self.bend(f"{finger}.{i + 1}.{sd}", fwd=fwd * share * (1.0 + 0.045 * k), out=out if i == 0 else 0.0, twist=twist if i == 0 else 0.0)
            return
        d = self._dir(bone)
        if base in FINGERS:
            # a finger's joint: a hinge about the finger's own axis (the three of a finger are parallel; the fingers'
            # are not: bent, they converge on the base of the thumb — humanlib/arm.py), spread about the palm's normal
            k = side_of(A.way_world(A.thumb_hinge() if base == "thumb" else A.finger_hinge(base)))
            if base != "thumb":
                # (part of the way to square with the finger: the game's humanoid bends it about that axis and nothing else)
                first = self._dir(f"{base}.1.{sd}")
                k = (k - first * (k.dot(first) * SQUARE)).normalized()
            q = Quaternion()
            if out:
                q = q @ Quaternion(side_of(A.way_world((0, 0, 1))), math.radians(out) * s)
            if fwd:
                q = q @ Quaternion(k, math.radians(fwd) * s)
            if twist:
                q = q @ Quaternion(d, math.radians(-twist * s))
            self.q[bone] = self.q[bone] @ q
            return
        if base in ("hand",) + FINGERS:
            from . import body as B
            palm = Vector((B.HAND_N[0] * s, B.HAND_N[1], B.HAND_N[2]))
            front = palm
            if base == "thumb":
                # a thumb closes across the palm, over the fingers: towards the little finger's side and into the palm
                across = Vector((-B.HAND_T[0] * s, -B.HAND_T[1], -B.HAND_T[2]))
                front = (across * 0.85 + palm * 0.5).normalized()
        else:
            front = Vector((0, -1, 0))
        q = Quaternion()
        if out:
            q = q @ Quaternion(self._towards(bone, (s, 0, 0), (0, -s, 0)), math.radians(out))
        if fwd:
            q = q @ Quaternion(self._towards(bone, front, (-1, 0, 0)), math.radians(fwd))
        if twist:
            q = q @ Quaternion(d, math.radians(-twist * s))
        self.q[bone] = self.q[bone] @ q

    def relax(self, sd, fwd=7.0, thumb=1.0):
        """A side's hand hanging loose (arm.RELAX): the fingers curled at the knuckles and last joints into a soft arc,
        each alike (the rest pose already curls them more from the index to the little), drawn together, the thumb
        lying along the index's side. `fwd`: a knuckle's curl in degrees past the rest pose; `thumb`: how much of the
        thumb's turn to the index (0 — as the rest pose has it, opposed)."""
        from . import arm as A
        for finger in FINGERS[1:]:
            for i, share in enumerate(A.RELAX):
                self.bend(f"{finger}.{i + 1}.{sd}", fwd=fwd * share, out=A.RELAX_IN[finger] if i == 0 else 0.0)
        s = -1.0 if sd == "R" else 1.0
        side_of = lambda v: Vector((v[0] * s, v[1], v[2]))
        for axis, degrees in A.RELAX_THUMB:
            self.q[f"thumb.1.{sd}"] = self.q[f"thumb.1.{sd}"] @ Quaternion(side_of(A.way_world(axis)), math.radians(degrees * thumb) * s)
        self.bend(f"thumb.2.{sd}", fwd=A.RELAX_THUMB_BENDS[0] * thumb)
        self.bend(f"thumb.3.{sd}", fwd=A.RELAX_THUMB_BENDS[1] * thumb)

    def lean(self, bone, fwd=0.0, side_=0.0, turn=0.0):
        """A bone of the spine: bowed forward, to the figure's left, turned to its left. Degrees."""
        q = Quaternion()
        if turn:
            q = q @ Quaternion(Vector((0, 0, 1)), math.radians(turn))
        if side_:
            q = q @ Quaternion(self._towards(bone, (1, 0, 0), (0, 1, 0)), math.radians(side_))
        if fwd:
            q = q @ Quaternion(self._towards(bone, (0, -1, 0), (1, 0, 0)), math.radians(fwd))
        self.q[bone] = self.q[bone] @ q

    def reach(self, sd, fwd=0.0, spread=0.0, twist=0.0, girdle=True, out=0.0):
        """The upper arm of a side ("L" / "R") by where it points, not by how far it is from the rest pose: hanging
        straight down, lifted `out` degrees away from the body to its side, raised `fwd` degrees to the front (90 level,
        180 overhead), then swung `spread` degrees away from the body about the vertical, twisted about itself (outward
        for a positive angle). A hanging arm is taken off the body by `out` — `spread` turns an arm that hangs straight
        down about its own length and moves it nowhere (the takes' arms hung plumb, inside the clothes' sides: a standing
        man's are 12–16 degrees off his body). The shoulder girdle goes with it (raise_arm); `girdle=False`: the arm's
        own joint alone."""
        if girdle:
            return self.raise_arm(sd, fwd, spread, twist, out)
        from .body import ARM_OUT
        s = -1.0 if sd == "R" else 1.0
        bone = f"upper_arm.{sd}"
        down = Quaternion(Vector((0, 1, 0)), (ARM_OUT - math.radians(out)) * s)     # (the rest pose holds the arm ARM_OUT off the body)
        q = Quaternion(Vector((0, 0, 1)), math.radians(spread) * s) @ Quaternion(Vector((1, 0, 0)), math.radians(-fwd)) @ down
        if twist:
            q = q @ Quaternion(self._dir(bone), math.radians(-twist * s))
        self.q[bone] = self.q[bone] @ q

    def raise_arm(self, sd, fwd=0.0, spread=0.0, twist=0.0, out=0.0):
        """`reach`, with the shoulder girdle going with the arm (humanlib/trunk.py: the scapulohumeral rhythm): past the
        first 30 degrees of raising it the collar bone's bone lifts the shoulder's point (whichever way the arm is
        raised: turned in the arm's own plane, it wrung the shoulder's skin about the collar bone for an arm raised
        ahead) and carries it a little forward with an arm ahead, back with an arm behind; the arm's own joint does the
        rest — the arm points where `reach` would point it."""
        from . import trunk
        from .body import ARM_OUT
        s = -1.0 if sd == "R" else 1.0
        down = Quaternion(Vector((0, 1, 0)), (ARM_OUT - math.radians(out)) * s)
        q = Quaternion(Vector((0, 0, 1)), math.radians(spread) * s) @ Quaternion(Vector((1, 0, 0)), math.radians(-fwd)) @ down
        way = q @ self._dir(f"upper_arm.{sd}")                         # where the arm points (the chest's axes)
        hang = Vector((0, 0, -1))
        lift = trunk.girdle_lift(math.degrees(hang.angle(way)))
        ahead = trunk.girdle_ahead(-way.y)
        g = Quaternion(Vector((0, 0, 1)), math.radians(-ahead) * s) @ Quaternion(Vector((0, 1, 0)), math.radians(-lift) * s)
        self.q[f"shoulder.{sd}"] = self.q[f"shoulder.{sd}"] @ g
        if twist:
            q = q @ Quaternion(self._dir(f"upper_arm.{sd}"), math.radians(-twist * s))
        self.q[f"upper_arm.{sd}"] = self.q[f"upper_arm.{sd}"] @ (g.inverted() @ q)

    def move(self, dx=0.0, dy=0.0, dz=0.0):
        """The pelvis moved in the figure's axes (metres)."""
        self.loc["hips"] = Vector(self.loc.get("hips", (0, 0, 0))) + Vector((dx, dy, dz))

    def world(self, bone):
        """Where the pose so far puts a bone: its turn from the rest pose and its head, in the figure's axes."""
        chain = []
        b = self.rig.data.bones[bone]
        while b is not None:
            chain.append(b)
            b = b.parent
        q, at = Quaternion(), Vector((0, 0, 0))
        for b in reversed(chain):
            if b.parent is None:
                at = b.head_local + Vector(self.loc.get(b.name, (0, 0, 0)))
            else:
                at = at + q @ (b.head_local - b.parent.head_local)
            q = q @ self.q.get(b.name, Quaternion())
        return q, at

    def soles(self, sd):
        """The heel, the ball and the tip of a side's sole as posed (the figure's axes; the floor is z = 0): the lowest
        of them is what the foot stands on."""
        foot, toe = self.rig.data.bones[f"foot.{sd}"], self.rig.data.bones[f"toe.{sd}"]
        qf, ankle = self.world(f"foot.{sd}")
        qt, ball = self.world(f"toe.{sd}")
        tip = toe.tail_local - toe.head_local
        return (ankle + qf @ Vector((0, HEEL_BACK, -foot.head_local.z)), ball + qf @ Vector((0, 0, -toe.head_local.z)),
                ball + qt @ Vector((tip.x, tip.y, -toe.head_local.z)))

    def low(self, sd):
        """How high a side's sole is over the floor (its lowest point; negative: under it)."""
        return min(p.z for p in self.soles(sd))

    def sole(self, sd, heel=0.0, out=0.0):
        """The foot of a side by where its sole lies, whatever the leg above it does: level with the floor, the toes
        turned `out` degrees from the pelvis's heading. `heel` degrees lifts the heel — the foot stands on its ball, the
        toes flat on the floor; a negative one lifts the toes (a heel about to strike). Call it after everything above
        the foot is posed: a leg's own angles (and a bowed pelvis) pitch the foot with them."""
        s = -1.0 if sd == "R" else 1.0
        shin, _ = self.world(f"shin.{sd}")
        left = self.world("hips")[0] @ Vector((1, 0, 0))
        yaw = math.atan2(left.y, left.x) + math.radians(out) * s
        want = Quaternion(Vector((0, 0, 1)), yaw) @ Quaternion(Vector((1, 0, 0)), math.radians(heel))
        self.q[f"foot.{sd}"] = shin.inverted() @ want
        self.q[f"toe.{sd}"] = Quaternion(Vector((1, 0, 0)), math.radians(-max(0.0, heel)))

    def step(self, sd, ball, heel=0.0, out=0.0, spread=0.0):
        """The leg of a side by where its foot goes: the ball of the sole at `ball` (the figure's axes; z over the
        floor), the heel lifted `heel` degrees (the foot turns about its ball; a negative one lifts the toes about the
        heel's end), the knee ahead. The thigh and the shin are bent by the two-bone rule in the plane the pelvis
        faces; the thigh is swung `spread` degrees out. Call it after the pelvis is posed."""
        foot, toe = self.rig.data.bones[f"foot.{sd}"], self.rig.data.bones[f"toe.{sd}"]
        left = self.world("hips")[0] @ Vector((1, 0, 0))
        facing = Quaternion(Vector((0, 0, 1)), math.atan2(left.y, left.x))
        turn = Quaternion(Vector((1, 0, 0)), math.radians(heel))
        ankle, sole_ball = foot.head_local, Vector((toe.head_local.x, toe.head_local.y, 0.0))
        if heel >= 0:                                       # about the ball
            to = Vector(ball) + facing @ (turn @ (ankle - sole_ball))
        else:                                               # about the heel's end, the ball lifted
            end = Vector((ankle.x, ankle.y + HEEL_BACK, 0.0))
            to = Vector(ball) + facing @ ((end - sole_ball) + turn @ (ankle - end))
        self._leg_to(sd, to, spread)
        self.sole(sd, heel=heel, out=out)

    def leg_to(self, sd, ankle, toes=0.0, out=0.0, spread=0.0):
        """The leg of a side by where its ankle goes (the figure's axes), off the floor: a kick. The toes lifted `toes`
        degrees over level (90: the sole looks ahead). Call it after the pelvis is posed."""
        self._leg_to(sd, Vector(ankle), spread)
        self.sole(sd, heel=-toes, out=out)

    def _leg_to(self, sd, to, spread):
        """The thigh and the shin by the two-bone rule, the ankle to `to`."""
        foot = self.rig.data.bones[f"foot.{sd}"]
        thigh, shin = self.rig.data.bones[f"thigh.{sd}"], self.rig.data.bones[f"shin.{sd}"]
        pelvis = self.world("hips")[0]
        _, hip = self.world(f"thigh.{sd}")
        d = pelvis.inverted() @ (to - hip)                  # in the pelvis's own frame: -y its front, z up
        a, b = (thigh.tail_local - thigh.head_local).length, (foot.head_local - shin.head_local).length
        c = max(abs(a - b) + 1e-4, min(a + b - 1e-4, math.hypot(d.y, d.z)))
        fold = math.pi - math.acos(max(-1.0, min(1.0, (a * a + b * b - c * c) / (2 * a * b))))
        ahead = math.atan2(-d.y, -d.z) + math.acos(max(-1.0, min(1.0, (a * a + c * c - b * b) / (2 * a * c))))
        # (the rest pose's own angles: the thigh is not quite plumb, the knee not quite straight)
        t0, s0 = self._dir(f"thigh.{sd}"), self._dir(f"shin.{sd}")
        rest_ahead, rest_shin = math.atan2(-t0.y, -t0.z), math.atan2(-s0.y, -s0.z)
        self.q[f"thigh.{sd}"] = Quaternion()
        self.bend(f"thigh.{sd}", fwd=math.degrees(ahead - rest_ahead), out=spread)
        self.rebend(f"shin.{sd}", fwd=-math.degrees(fold - (rest_ahead - rest_shin)))

    def plant(self, sd, ball, heel=0.0, out=0.0):
        """`step`, with the thigh swung out (or in) as far as puts the ball of the foot at `ball` sideways too: `step`
        solves the leg in the plane the pelvis faces, so a pelvis drifting sideways carried the feet with it. For a
        foot that stays where it stands while the body moves over it."""
        def miss(spread):
            self.step(sd, ball, heel=heel, out=out, spread=spread)
            return self.soles(sd)[1].x - ball[0]       # (the sole under the ball: what step puts at `ball`)
        self.solve(miss, -20.0, 20.0)

    def arm_to(self, sd, wrist, elbow=(0.0, 0.3, -1.0)):
        """The arm of a side by where its wrist goes (the figure's axes), by the two-bone rule; the elbow leans the way
        `elbow` points from the shoulder (x is given for the left arm: mirrored for the right). Call it after the spine
        and the shoulder are posed; `hand_face` then turns the hand."""
        s = -1.0 if sd == "R" else 1.0
        up, fo, hand = (self.rig.data.bones[f"{n}.{sd}"] for n in ("upper_arm", "forearm", "hand"))
        parent, _ = self.world(f"shoulder.{sd}")
        self.q[f"upper_arm.{sd}"] = Quaternion()
        _, root = self.world(f"upper_arm.{sd}")
        a, b = (fo.head_local - up.head_local).length, (hand.head_local - fo.head_local).length
        to = Vector(wrist) - root
        d = max(abs(a - b) + 1e-4, min((a + b) * 0.995, to.length))
        way = to.normalized()
        along = (a * a + d * d - b * b) / (2 * d)
        off = math.sqrt(max(0.0, a * a - along * along))
        lean = Vector((elbow[0] * s, elbow[1], elbow[2]))
        lean = lean - way * lean.dot(way)
        lean = lean.normalized() if lean.length > 1e-6 else Vector((0, 0, -1))
        mid = root + way * along + lean * off
        end = root + way * d
        u0 = (fo.head_local - up.head_local).normalized()
        f0 = (hand.head_local - fo.head_local).normalized()
        u1, f1 = (mid - root).normalized(), (end - mid).normalized()
        qu = u0.rotation_difference(u1)
        # the upper arm rolled about itself until the elbow bends about its own hinge (the axis the rest pose's slight
        # bend is about): swung there the shortest way, the elbow bent sideways through its skin — and the game's
        # humanoid, which knows the hinge, turned the upper arm by half a right angle from the take
        h0, h1 = u0.cross(f0), u1.cross(f1)
        if h0.length > 1e-4 and h1.length > 1e-4:
            now = (qu @ h0.normalized())
            now = (now - u1 * now.dot(u1)).normalized()
            want = h1.normalized()
            roll = math.atan2(now.cross(want).dot(u1), now.dot(want))
            qu = Quaternion(u1, roll) @ qu
        qf = (qu @ f0).rotation_difference(f1) @ qu
        self.q[f"upper_arm.{sd}"] = parent.inverted() @ qu
        self.q[f"forearm.{sd}"] = qu.inverted() @ qf
        return end

    def hand_face(self, sd, fingers, palm):
        """The hand of a side turned in the figure's axes: its fingers pointing along `fingers`, its palm looking along
        `palm` (x is given for the left hand: mirrored for the right). Call it after the arm is posed."""
        from . import body as B
        s = -1.0 if sd == "R" else 1.0
        d0 = Vector((B.HAND_D[0] * s, B.HAND_D[1], B.HAND_D[2]))
        n0 = Vector((B.HAND_N[0] * s, B.HAND_N[1], B.HAND_N[2]))
        d1 = Vector((fingers[0] * s, fingers[1], fingers[2])).normalized()
        n1 = Vector((palm[0] * s, palm[1], palm[2]))
        n1 = (n1 - d1 * n1.dot(d1)).normalized()
        q = d0.rotation_difference(d1)
        q = (q @ n0).rotation_difference(n1) @ q
        fore, _ = self.world(f"forearm.{sd}")
        # the hand's turn about the forearm's length is the forearm's own (its two bones cross: the wrist only bends) —
        # left in the wrist it wrung the skin there, and the game's humanoid moved it to the forearm anyway
        rel = fore.inverted() @ q
        b = self.rig.data.bones[f"forearm.{sd}"]
        axis = (b.tail_local - b.head_local).normalized()
        along = Vector((rel.x, rel.y, rel.z)).dot(axis)
        twist = Quaternion((rel.w, *(axis * along)))
        if twist.magnitude > 1e-6:
            twist.normalize()
            self.q[f"forearm.{sd}"] = self.q[f"forearm.{sd}"] @ twist
            fore = fore @ twist
        self.q[f"hand.{sd}"] = fore.inverted() @ q

    def swivel(self, sd, degrees):
        """The leg of a side turned about the line from its hip to its ankle (the knee out for a positive angle): the
        foot stays where it stands. Call `sole` again after it (the foot turned with the shin)."""
        s = -1.0 if sd == "R" else 1.0
        parent, _ = self.world("hips")
        _, hip = self.world(f"thigh.{sd}")
        _, ankle = self.world(f"foot.{sd}")
        axis = (ankle - hip).normalized()
        turn = Quaternion(axis, -math.radians(degrees) * s)        # (the axis looks down the leg: the knee, ahead of it, goes out)
        self.q[f"thigh.{sd}"] = parent.inverted() @ turn @ parent @ self.q[f"thigh.{sd}"]

    def stand(self, feet="LR"):
        """The pelvis moved up or down so the lower sole (of these feet) stands on the floor — the feet neither sink
        into it nor hang over it."""
        self.move(dz=-min(self.low(sd) for sd in feet))

    def solve(self, f, lo, hi, steps=22):
        """The value between lo and hi where f crosses zero (f poses the rig for its argument; bisection, f rising or
        falling through the range): the pose is left at it. With no crossing: the end nearer to zero."""
        a, b = f(lo), f(hi)
        if a * b > 0:
            x = lo if abs(a) < abs(b) else hi
            f(x)
            return x
        for _ in range(steps):
            mid = 0.5 * (lo + hi)
            m = f(mid)
            if (m > 0) == (a > 0):
                lo, a = mid, m
            else:
                hi = mid
        x = 0.5 * (lo + hi)
        f(x)
        return x

    def rebend(self, bone, **bend):
        """A limb's bend set anew (not added to what it had): see `bend`."""
        self.q[bone] = Quaternion()
        self.bend(bone, **bend)

    def untwist(self):
        """The forearms' twist bones set from each forearm's own turn about its length (arm.TWISTS): the skin at the
        elbow stays with the upper arm, the skin at the wrist goes with the hand."""
        from . import arm as A
        for sd in "LR":
            q = self.q.get(f"forearm.{sd}")
            if q is None or f"forearm_twist.1.{sd}" not in self.rest:
                continue
            b = self.rig.data.bones[f"forearm.{sd}"]
            a = (b.tail_local - b.head_local).normalized()
            tw = Quaternion((q.w, *(a * Vector((q.x, q.y, q.z)).dot(a))))
            if tw.magnitude < 1e-9:
                tw = Quaternion()
            tw.normalize()
            for i, (_, share) in enumerate(A.TWISTS):
                self.q[f"forearm_twist.{i + 1}.{sd}"] = Quaternion().slerp(tw.inverted(), -share)

    def halve(self):
        """The helper bones at the arms' joints: half of each upper arm's turn (trunk.HALF)."""
        from . import trunk
        for sd in "LR":
            q = self.q.get(f"upper_arm.{sd}")
            if q is not None and f"{trunk.HALF}.{sd}" in self.rest:
                self.q[f"{trunk.HALF}.{sd}"] = Quaternion().slerp(q, trunk.HALF_SHARE)

    def apply(self):
        self.untwist()
        self.halve()
        for pb in self.rig.pose.bones:
            r = self.rest[pb.name]
            q = self.q.get(pb.name, Quaternion())
            pb.rotation_quaternion = (r.inverted() @ q.to_matrix() @ r).to_quaternion()
            pb.location = (r.inverted() @ Vector(self.loc.get(pb.name, (0, 0, 0)))) if pb.name in self.loc else (0, 0, 0)


def _ease(t):
    return t * t * (3 - 2 * t)


RUN_AHEAD, RUN_BEHIND = 0.38, 0.55      # a run's planted foot: from this far ahead of the hips to this far behind, metres
RUN_PLANTED = 0.29                      # the share of the run's cycle a foot is planted (under a half: a flight)
CROUCH_STEP = 0.90                      # a crouched step's length on the floor, metres (long and slow: the crouch goes 1.8 m/s, short steps were a scurry)
CROUCH_PLANTED = 0.60                   # the share of the crouched walk's cycle a foot is planted
IDLE_STANCE = 0.135                     # standing: the balls of the feet this far either side of the middle, metres
IDLE_SWAY = 0.028                       # standing: the pelvis drifts this far over the leg that carries it, metres
IDLE_SOFT = 0.009                       # standing: the pelvis this much under the rest pose's height (soft knees: a centimetre and a half bent them by 25°), metres
IDLE_AHEAD = 0.022                      # standing: the left foot this far ahead of the right one's line (a stance, not a parade), metres
IDLE_HEEL = 8.0                         # standing: the free foot's heel lifts this many degrees off the floor


# The ladder (the game's LadderMath.ColumnToRungs, ClimbRules: keep them the same): the rungs' line this far ahead of
# the body, the rungs this far apart; a limb takes every second rung and spends CLIMB_TRAVEL of its step between rungs.
LADDER_AHEAD, RUNG_SPACING, RUNG_R = 0.40, 0.30, 0.018
CLIMB_TRAVEL = 0.42
CLIMB_HANDS, CLIMB_FEET = 1.70, 0.20     # how high over the body's feet the hands hold and the feet stand on average (five rungs apart)
CLIMB_HANDS_APART, CLIMB_FEET_APART = 0.17, 0.105
CLIMB_HAND_LIFT, CLIMB_FOOT_LIFT = 0.07, 0.09


def climb_limb(feet, over, parity):
    """ClimbRules.Limb: the height (over rung zero) of the spot a limb holds for the body's feet at `feet`, and how far
    it is off the rungs (0 on one … 1 halfway between two)."""
    u = ((feet + over) / RUNG_SPACING - parity) * 0.5
    whole = math.floor(u)
    f = u - whole
    start = (1 - CLIMB_TRAVEL) * 0.5
    if f <= start:
        at, lift = 0.0, 0.0
    elif f >= start + CLIMB_TRAVEL:
        at, lift = 1.0, 0.0
    else:
        t = (f - start) / CLIMB_TRAVEL
        at, lift = _ease(t), math.sin(t * math.pi)
    return (2 * (whole + at) + parity) * RUNG_SPACING, lift


def track(t, *keys):
    """A value over a take: `keys` are (when, what[, how]) in order, `what` a number or a tuple of them (then a Vector).
    `how` it comes to that key: "s" slow at both ends (the default), "hit" faster and faster — a blow lands at full
    speed —, "out" fast at once and slowing down — what springs back from one."""
    vec = isinstance(keys[0][1], (tuple, Vector))
    val = (lambda v: Vector(v)) if vec else float
    if t <= keys[0][0]:
        return val(keys[0][1])
    for (t0, a, *_), (t1, b, *how) in zip(keys, keys[1:]):
        if t < t1:
            u = (t - t0) / (t1 - t0)
            u = {"s": _ease(u), "hit": u ** 2.6, "out": 1 - (1 - u) ** 2.6}[how[0] if how else "s"]
            return val(a) * (1 - u) + val(b) * u
    return val(keys[-1][1])


def shake(t, a, b, times, amount=1.0):
    """A shaking from `a` to `b` of the take, dying away: `times` there and back."""
    if not a < t < b:
        return 0.0
    u = (t - a) / (b - a)
    return amount * math.sin(u * times * 2 * math.pi) * (1 - u) ** 0.8 * min(1.0, u * 8)


# The blows that knock furniture open (the game's HitRules: keep them the same): the blow lands at HIT of its take, the
# body's middle this far before the piece's front (HitRules.Before); the take is for a piece of a middling height, the game
# puts the fist, the sole or the palm on the very spot (HumanRigStrike).
HIT = 0.5
HIT_BEFORE = {"Fist": 0.50, "Kick": 0.78, "Hip": 0.36, "Head": 0.46, "Slap": 0.50}


# A step's phase: the leg is furthest ahead at 90° and furthest behind at 270° — planted on the way back, in the air on
# the way forward. The knee's fold is a half-wave centred this far before the leg passes under the body (radians): it
# begins as the leg pushes off behind and is over before the heel strikes ahead.
LIFT_LEAD = 0.35


def animate(rig):
    """All takes as actions (and NLA strips, so the exporter writes a take per action). Returns the actions."""
    P = Poser(rig)
    rig.animation_data_create()
    two_pi = 2 * math.pi

    def key(name, frames, pose):
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        rig.animation_data.action = act
        for f in range(frames + 1):
            P.clear()
            pose(f / frames)
            P.apply()
            for pb in rig.pose.bones:
                pb.keyframe_insert("rotation_quaternion", frame=f + 1)
                pb.keyframe_insert("location", frame=f + 1)
        return act

    # ---- shared pieces

    def arms(fwd=2.0, spread=6.0, elbow=14.0, sway=0.0, hand=7.0, out=11.0):
        """Arms hanging at the sides, `out` degrees off the body (over the hips and what is worn on them), elbows a
        little bent, the hands loose (Poser.relax: `hand` — how far the knuckles curl them)."""
        for s, sg in (("L", 1.0), ("R", -1.0)):
            P.reach(s, fwd=fwd + sway * sg, spread=spread, twist=-8, out=out)
            P.bend(f"forearm.{s}", fwd=elbow)
            P.bend(f"hand.{s}", fwd=4)
            P.relax(s, fwd=hand)

    def breathe(t, amount=1.0, rate=1.0):
        b = math.sin(t * two_pi * rate)
        P.lean("chest", fwd=-0.9 * b * amount)
        P.lean("spine", fwd=0.4 * b * amount)
        for s in ("L", "R"):
            P.bend(f"shoulder.{s}", out=1.2 * b * amount)
        return b

    def legs(thigh, knee, foot=None, out=0.0, toe=0.0, which="LR"):
        for s in which:
            P.bend(f"thigh.{s}", fwd=thigh, out=out)
            P.bend(f"shin.{s}", fwd=-knee)
            if foot is None:
                P.sole(s, out=out)                  # by default the sole lies level (whatever the pelvis above the leg does)
            else:
                P.bend(f"foot.{s}", fwd=foot)
            if toe:
                P.bend(f"toe.{s}", fwd=toe)

    # ---- standing

    def idle(t):
        """Standing at ease: the weight drifts from one leg to the other and back, the chest breathes twice, the head
        glances aside once — slow enough to loop unnoticed (8 s). The balls of the feet stay where they stand
        (Poser.step, IDLE_STANCE): the pelvis sways over them, the free leg's knee softens and its heel lifts — a figure
        bending its legs over planted feet, not legs swinging under a pinned body (the feet used to skate 7 cm)."""
        shift = math.sin(t * two_pi)                       # + on the left leg
        b = breathe(t, 1.0, 3.0)
        # (a little under the rest pose's height: the knees are never locked, so the legs reach the floor all the time)
        P.move(dx=IDLE_SWAY * shift, dz=-IDLE_SOFT - 0.002 * abs(shift))
        P.lean("hips", side_=-1.6 * shift)                 # (no turn: a turning pelvis swings the heels about the balls)
        # (the trunk a little forward over the feet and the head back over the trunk: it stood leaning back with the
        # head pushed ahead — 2 degrees back and 10 forward against a library's 2 forward and 3)
        P.lean("spine", fwd=2.2, side_=1.4 * shift)
        P.lean("chest", fwd=2.2, side_=0.9 * shift, turn=-1.2 * shift)
        glance = math.sin(_ease(max(0.0, min(1.0, (t - 0.55) / 0.3))) * math.pi)
        P.lean("neck", fwd=-4.0 - 0.6 * b)
        P.lean("head", turn=14 * glance - 2.0 * shift, fwd=-2.5 - 0.8 * b, side_=-0.8 * shift)
        ball = rig.data.bones["toe.L"].head_local.y
        for s, sg in (("L", 1.0), ("R", -1.0)):
            w = max(0.0, -shift * sg)                      # this leg is the free one
            P.plant(s, (IDLE_STANCE * sg, ball - IDLE_AHEAD * sg, 0.0), heel=IDLE_HEEL * w, out=9)
        # (the arms off the body, the elbows a little behind it and bent: the hands hang beside the thighs, not before them)
        arms(fwd=-5, spread=0, elbow=22 + 1.5 * b, sway=1.5 * shift, hand=7, out=13)

    def gait(t, stride, knee, arm, elbow, lean, bob, sway, crouch=0.0, toe_off=18.0, twist=7.0, fist=0.0, flight=None, out=10.0, soft=0.0, back=0.0):
        """One cycle of both legs: the heel strikes ahead, the body rides over the planted leg, the foot rolls off its
        toes, the knee folds through the swing; the pelvis drops on the passing side and turns with the stride, the
        chest and the arms counter it. `flight` — a run: (metres the planted foot lands ahead of the hips, leaves the
        floor behind them, the share of the cycle it is planted — under a half: the body flies between its steps —,
        how high the heel kicks up): the feet are put where they step (Poser.step), back under the body at one speed.
        `out`: the arms this far off the body; `soft`: the carrying knee bends this much as the body passes over it
        (straight there, the hips rose 8 cm every step: a walking man's rise 3–4); `back`: the arms' swing is this much
        more behind the body than ahead of it (the bent elbow carries the hand ahead)."""
        ph = t * two_pi
        # (a walk is lowest with the legs apart; a run lowest over the planted leg and highest in its flight)
        P.move(dz=-crouch - bob * (0.5 + (0.5 if flight else -0.5) * math.cos(2 * ph)), dx=sway * math.sin(ph))
        P.lean("hips", fwd=lean * 0.25, turn=twist * math.sin(ph), side_=3.0 * math.sin(ph + math.pi / 2))
        P.lean("spine", fwd=lean * 0.4, turn=-0.9 * twist * math.sin(ph), side_=-1.5 * math.sin(ph + math.pi / 2))
        P.lean("chest", fwd=lean * 0.35, turn=-1.3 * twist * math.sin(ph), side_=-2.0 * math.sin(ph + math.pi / 2))
        P.lean("neck", fwd=-lean * 0.3 - 3.0)                # (… and the head over the trunk, not ahead of it)
        P.lean("head", fwd=-lean * 0.45 - 1.5, turn=4 * math.sin(ph))
        hips = P.world("hips")[1]
        for s, sg in (("L", 1.0), ("R", -1.0)):
            p = ph + (0 if sg > 0 else math.pi)
            swing = math.sin(p)                            # + the leg is ahead; it goes back from 90° to 270° (planted)
            if flight:
                ahead, behind, share, kick = flight
                u = (p / two_pi - 0.5 + share / 2) % 1.0   # the step: 0 the strike, the leg under the body at 180°
                if u < share:
                    v = u / share
                    y, up = -ahead + (ahead + behind) * v, 0.0
                    heel = 2 * toe_off * _ease(max(0.0, (v - 0.45) / 0.55)) - 10 * max(0.0, 1 - v / 0.12)
                else:
                    v = (u - share) / (1 - share)
                    y = behind - (ahead + behind) * _ease(v)
                    up = kick * 1.6 * math.sin(math.pi * v) * (1 - v) ** 0.6
                    heel = 2 * toe_off * (1 - v) ** 2 - 10 * v ** 4
                P.step(s, (0.085 * sg, hips.y + y, up), heel=heel, out=3)
            else:
                lift = max(0.0, math.cos(p + LIFT_LEAD))   # in the air: from toe-off, through the pass, to before the strike
                push = max(0.0, -math.sin(p + 0.35)) ** 2  # the planted leg behind the body: pushing off
                over = max(0.0, -math.cos(p)) ** 2 * (0.0 if lift > 0 else 1.0)     # planted, the body passing over it
                P.bend(f"thigh.{s}", fwd=stride * swing + 6 + knee * 0.28 * lift + 0.5 * soft * over)
                P.bend(f"shin.{s}", fwd=-(5 + knee * lift + 8 * push + soft * over))
                # the sole: flat while it carries the body, the heel rising as the leg pushes off behind (the toes stay
                # on the floor), the toes up as the heel comes to strike ahead
                heel = (0.7 * stride + toe_off) * push - 0.6 * stride * max(0.0, swing) ** 3 * (1.0 if lift > 0 else max(0.0, swing))
                P.sole(s, heel=heel, out=4)
            a = -swing                                     # the arm swings against its leg
            P.reach(s, fwd=arm * a + 3 - back, spread=6 + 2 * max(0.0, -a), twist=-8, out=out)
            P.bend(f"forearm.{s}", fwd=elbow + 0.5 * arm * max(0.0, a))
            P.bend(f"hand.{s}", fwd=4)
            if fist:                                       # a run's loose fist
                P.bend(f"fingers.{s}", fwd=fist)
                P.bend(f"thumb.{s}", fwd=fist * 0.4)
            else:                                          # a walk's hands hang loose
                P.relax(s)
            P.bend(f"shoulder.{s}", fwd=3.0 * a)
        if not flight:
            P.stand()                                      # a walk: the body rides on the planted foot
        else:                                              # a run: the body flies between its steps — it is only
            P.move(dz=max(0.0, -min(P.low("L"), P.low("R"))))   # lifted clear of the floor where a foot would sink

    def walk(t):
        # (by a library's walk — Tools/human_reference.sh: a step of 64 cm, not 77; the hips level within 3–4 cm; the
        # trunk 5 degrees forward; the arms 14 off the body, swinging 20 behind and 10 ahead with the elbow bent 30–40)
        gait(t, stride=21, knee=62, arm=17, elbow=28, lean=11, bob=0.0, sway=0.012, twist=7, out=14, soft=24, back=6)

    def run(t):
        gait(t, stride=42, knee=112, arm=44, elbow=84, lean=19, bob=0.045, sway=0.006, crouch=0.075, toe_off=30, twist=11, fist=62,
             flight=(RUN_AHEAD, RUN_BEHIND, RUN_PLANTED, 0.30))

    # ---- crouching

    def crouched(t, breathe_amount=1.0):
        """Low and coiled: the back bowed over the knees, the head up, watching."""
        P.move(dz=-0.36, dy=-0.04)
        P.lean("hips", fwd=30)
        P.lean("spine", fwd=16)
        P.lean("chest", fwd=10)
        P.lean("neck", fwd=-22)
        P.lean("head", fwd=-26)
        breathe(t, breathe_amount, 2.0)

    def crouch_idle(t):
        """Sneaking, stopped: one foot ahead flat on the floor, the other back on its ball, the weight between them;
        the left hand low in front for balance, the right drawn back by the hip."""
        crouched(t)
        sh = math.sin(t * two_pi)
        P.lean("hips", turn=-8)
        P.lean("chest", turn=10 + 2 * sh)
        P.bend("thigh.L", fwd=96, out=10)                 # the leading leg: its foot flat on the floor
        P.bend("shin.L", fwd=-104)
        P.sole("L", out=6)
        P.bend("thigh.R", fwd=44, out=8)                  # the trailing leg, on the ball of the foot: its knee bends
        P.stand("L")                                      # as far as brings the ball down to the floor the other stands on

        def trailing(knee):
            P.rebend("shin.R", fwd=-knee)
            P.sole("R", heel=48, out=4)
            return P.low("R") - P.low("L")
        P.solve(trailing, 40, 150)
        # the stance found, the pelvis sways over it: the feet stay where it put them (they used to slide with it)
        feet = {s: P.soles(s)[1] for s in "LR"}
        P.move(dx=0.008 * sh)
        P.plant("L", (feet["L"].x, feet["L"].y, 0.0), out=6)
        P.plant("R", (feet["R"].x, feet["R"].y, 0.0), heel=48, out=4)
        P.reach("L", fwd=52, spread=10, twist=-10)
        P.bend("forearm.L", fwd=38)
        P.relax("L", fwd=9)
        P.reach("R", fwd=8, spread=14, twist=-14)
        P.bend("forearm.R", fwd=84)
        P.relax("R", fwd=12)

    def crouch_walk(t):
        """Sneaking: low steps, heel to toe, the body level; the arms out a little for balance, countering the legs.
        The feet are put where they step (Poser.step): a planted foot goes back under the body at one speed
        (CROUCH_STEP in CROUCH_PLANTED of the cycle — the speed the game plays the take for), rolls off its ball and
        swings ahead in an arc."""
        crouched(t, 0.5)
        ph = t * two_pi
        P.move(dx=0.014 * math.sin(ph))
        P.lean("hips", turn=7 * math.sin(ph), side_=2 * math.sin(ph + math.pi / 2))
        P.lean("chest", turn=-10 * math.sin(ph))
        hips = P.world("hips")[1]
        for s, sg in (("L", 1.0), ("R", -1.0)):
            u = (t + (0.25 if sg > 0 else 0.75)) % 1.0     # the step: planted first, then the swing (the left leg is
            if u < CROUCH_PLANTED:                         # furthest ahead at a quarter of the cycle, as in the gait)
                v = u / CROUCH_PLANTED
                y = (v - 0.5) * CROUCH_STEP                # (-y is the front: from ahead to behind)
                up = 0.0
                heel = 26 * _ease(max(0.0, (v - 0.72) / 0.28)) - 7 * max(0.0, 1 - v / 0.14)
            else:
                v = (u - CROUCH_PLANTED) / (1 - CROUCH_PLANTED)
                y = (0.5 - _ease(v)) * CROUCH_STEP
                up = 0.075 * math.sin(v * math.pi)
                heel = 26 * (1 - v) ** 2 - 7 * v ** 3
            swing = -y / (0.5 * CROUCH_STEP)               # + the leg is ahead
            P.step(s, (0.10 * sg, hips.y - 0.10 + y, up), heel=heel, out=6, spread=7)
            a = -swing
            P.reach(s, fwd=30 + 20 * a, spread=14, twist=-12)
            P.bend(f"forearm.{s}", fwd=58 + 12 * max(0.0, a))
            P.relax(s, fwd=10)
        P.stand()

    # ---- down, seated

    def down(t):
        """Lying on the back, knocked out: limbs loose, the chest barely breathing."""
        b = math.sin(t * two_pi)
        P.turn("hips", (1, 0, 0), -88)                     # the whole body tipped onto its back (the head to the rear)
        P.move(dz=-0.82, dy=0.05)
        P.lean("chest", fwd=-1.0 * b)
        P.lean("head", turn=24, fwd=-6)
        # (the body lies on its back: "forward" is up off the floor now, so the limbs are laid out sideways and back)
        P.reach("L", fwd=-6, spread=48, twist=40)
        P.bend("forearm.L", fwd=16)
        P.reach("R", fwd=-4, spread=22, twist=30)
        P.bend("forearm.R", fwd=30)
        for s, sg in (("L", 1.0), ("R", -1.0)):
            P.relax(s, fwd=11)
            P.bend(f"thigh.{s}", fwd=4 if sg > 0 else 14, out=12 if sg > 0 else 18)
            P.bend(f"shin.{s}", fwd=-(8 if sg > 0 else 30))
            P.bend(f"foot.{s}", fwd=-26, out=16)

    def sit(t):
        """In a seat (the car's, a barrel by the fire, a bench): settled back, the knees apart and the shins out ahead
        of them, the hands resting on the thighs, palms down — not a toy's right angles at the hips, knees and elbows
        with the fists held up before the chest. The driver's hands go to the wheel from here (HumanRig.GripTheRim),
        a held thing's hand to its grip (HoldInView)."""
        b = breathe(t, 0.8)
        P.move(dz=-0.02)
        P.lean("hips", fwd=-12)
        P.lean("spine", fwd=9, turn=2)
        P.lean("chest", fwd=4)
        P.lean("neck", fwd=6)
        P.lean("head", fwd=1 - 0.5 * b, turn=-3)
        # (a seated man's legs are never a pair of right angles: each knee out its own way, the shins ahead of them)
        legs(thigh=82, knee=74, out=10, which="L")
        legs(thigh=78, knee=84, out=6, which="R")
        for s in ("L", "R"):
            P.swivel(s, 4)
            P.sole(s, out=9)
        for s, along, inward in (("L", 0.50, 0.020), ("R", 0.62, 0.010)):
            sg = 1.0 if s == "L" else -1.0
            _, hip = P.world(f"thigh.{s}")
            _, knee = P.world(f"shin.{s}")
            # the wrist over the thigh's top, part way to the knee (12 cm over its bone: the figure's thighs are strong): the palm lies on the thigh, the fingers on its far side
            on = hip + (knee - hip) * along
            P.arm_to(s, (on.x - inward * sg, on.y, on.z + 0.125 + 0.002 * b), elbow=(0.55, 0.55, -0.6))
            way = (knee - hip).normalized()
            P.hand_face(s, (way.x * sg - 0.25, way.y, way.z - 0.45), (0.15, 0.0, -1.0))
            P.bend(f"fingers.{s}", fwd=22)
            P.bend(f"thumb.{s}", fwd=12)

    # ---- the new takes: a ladder, a terminal, work with the hands

    def climb(t):
        """On a ladder, hand over hand, on its real rungs (LADDER_AHEAD before the body, RUNG_SPACING apart): the take
        is one step of each limb — the body's feet two rungs higher at its end than at its start (the game plays it by
        the body's height on the ladder, not by time: HumanRig) — and every hand and foot is where `climb_limb` says:
        on its rung while the body passes, then off it, up to the next but one and on again; a hand goes with the
        opposite foot. The hips hang back from the rungs, the trunk leans in, and the body sways over the foot that carries it."""
        ph = t * two_pi
        feet = t * 2 * RUNG_SPACING                         # the body's feet over rung zero
        sway = math.sin(ph + 0.5)
        # (the hips hang back from the ladder, the trunk leans in to the hands: with the hips under the shoulders the
        # raised knee went through the rungs and the arms were folded up by the face)
        P.move(dy=0.09, dz=-0.04 + 0.010 * math.sin(2 * ph), dx=0.012 * sway)
        P.lean("hips", fwd=10, turn=3 * sway, side_=-2.5 * sway)
        P.lean("spine", fwd=8, side_=2.0 * sway)
        P.lean("chest", fwd=6, turn=-3 * sway)
        P.lean("neck", fwd=-11)
        P.lean("head", fwd=-12)
        for s, sg in (("L", 1.0), ("R", -1.0)):
            # the foot: the ball of its sole on the rung's top, the heel hanging a little; between rungs it comes back
            # off the ladder and its toes drop
            h, lift = climb_limb(feet, CLIMB_FEET, 1 if sg > 0 else 0)
            P.plant(s, (CLIMB_FEET_APART * sg, -LADDER_AHEAD + 0.015 + CLIMB_FOOT_LIFT * lift, h - feet + RUNG_R), heel=24 * lift, out=4)
            P.swivel(s, 9)                                  # the knees a little out (no further: the game's humanoid does not roll a raised thigh after it — 17 was 24° off with the hips hung back)
            P.sole(s, heel=24 * lift, out=14)
            # the hand: the rung in the fist's hollow — the fingers over it, the palm to the ladder
            h, lift = climb_limb(feet, CLIMB_HANDS, 1 if sg > 0 else 0)
            fingers, palm = Vector((0.10, -0.30, 0.95)).normalized(), Vector((-0.05, -0.95, -0.30))
            rung = Vector((CLIMB_HANDS_APART * sg, -LADDER_AHEAD + CLIMB_HAND_LIFT * lift, h - feet))
            fs = Vector((fingers.x * sg, fingers.y, fingers.z))
            pn = Vector((palm.x * sg, palm.y, palm.z)).normalized()
            P.bend(f"shoulder.{s}", fwd=10, out=9)        # the shoulder goes up after the hand
            P.arm_to(s, rung - fs * GRIP_ALONG - pn * GRIP_DEEP, elbow=(0.55, 0.3, -1.0))
            P.hand_face(s, fingers, palm)
            grip = 1.0 - 0.75 * lift                        # the hand opens while it travels
            P.bend(f"fingers.{s}", fwd=78 * grip + 8)
            P.bend(f"thumb.{s}", fwd=30 * grip)

    def terminal(t):
        """At a terminal's keyboard: standing bent over it, forearms level, the hands typing in bursts — fingers drumming,
        wrists hopping from key to key — the eyes going from the keys up to the screen and back."""
        b = breathe(t, 0.6, 2.0)
        P.move(dz=-0.03, dy=0.02)
        P.lean("hips", fwd=10)
        P.lean("spine", fwd=8)
        P.lean("chest", fwd=6)
        look = math.sin(_ease(0.5 + 0.5 * math.sin(t * two_pi * 2)) * math.pi * 0.5)       # 0 at the keys … 1 at the screen
        P.lean("neck", fwd=12 - 14 * look)
        P.lean("head", fwd=12 - 20 * look, turn=3 * math.sin(t * two_pi))
        legs(thigh=10, knee=14, out=3)
        P.stand()
        for s, sg in (("L", 1.0), ("R", -1.0)):
            tap = math.sin(t * two_pi * 12 + (0 if sg > 0 else 1.9))                         # the fingers
            hop = math.sin(t * two_pi * 3 + (0 if sg > 0 else 2.4))                          # the hand moves along the keys
            burst = 0.35 + 0.65 * (0.5 + 0.5 * math.sin(t * two_pi * 2 + (0.6 if sg > 0 else 2.2)))
            P.reach(s, fwd=26 + 2 * hop, spread=10 + 3 * hop, twist=-28)
            P.bend(f"forearm.{s}", fwd=70 + 2.5 * hop * burst)
            P.bend(f"hand.{s}", fwd=-14 + 5 * tap * burst)
            P.bend(f"fingers.{s}", fwd=30 + 16 * tap * burst)
            P.bend(f"thumb.{s}", fwd=10 + 6 * math.sin(t * two_pi * 6 + sg))

    def work(t):
        """Hands on a lock, a panel, a robot's hatch: leaning in, one hand steadying, the other turning and prying."""
        b = breathe(t, 0.6, 2.0)
        ph = t * two_pi
        P.move(dz=-0.05, dy=-0.01)
        P.lean("hips", fwd=14)
        P.lean("spine", fwd=10, turn=3 * math.sin(ph))
        P.lean("chest", fwd=8, turn=-4)
        P.lean("neck", fwd=12)
        P.lean("head", fwd=9 + 2 * math.sin(2 * ph), turn=4)
        legs(thigh=14, knee=22, out=4)
        P.stand()
        # the left hand holds the thing still
        P.reach("L", fwd=50, spread=4, twist=-24)
        P.bend("forearm.L", fwd=52 + 1.5 * math.sin(2 * ph))
        P.bend("hand.L", fwd=-8)
        P.bend("fingers.L", fwd=48)
        P.bend("thumb.L", fwd=18)
        # the right hand works: small turns of the wrist, a push now and then
        turn = math.sin(ph * 4)
        push = max(0.0, math.sin(ph * 2 - 0.6)) ** 2
        P.reach("R", fwd=56 + 6 * push, spread=2, twist=-22)
        P.bend("forearm.R", fwd=46 - 8 * push + 2 * turn, twist=22 * turn)
        P.bend("hand.R", fwd=-6 + 8 * turn)
        P.bend("fingers.R", fwd=58)
        P.bend("thumb.R", fwd=22)

    def kneel(t):
        """On both knees before low work (a grille's lower screws, a lock by the floor): half sat back, the shins on the
        floor behind, the toes tucked under, the trunk a little ahead over the knees — nothing far out in front: the
        wall is an arm's bend away. The arms as at work; in the game they go to their places by IK."""
        breathe(t, 0.6, 2.0)
        ph = t * two_pi
        P.lean("hips", fwd=9, side_=1.5 * math.sin(ph))
        P.lean("spine", fwd=6, turn=2 * math.sin(ph))
        P.lean("chest", fwd=4, turn=-3)
        P.lean("neck", fwd=4)
        P.lean("head", fwd=4 + 1.5 * math.sin(2 * ph), turn=3)
        for s, ahead, out in (("L", KNEEL_AHEAD, 8), ("R", KNEEL_AHEAD - 0.03, 10)):
            def thigh(fwd):
                P.rebend(f"thigh.{s}", fwd=fwd, out=out)
                return (P.world(f"thigh.{s}")[1].y - P.world(f"shin.{s}")[1].y) - ahead
            P.solve(thigh, 5, 85)
        P.move(dz=KNEE_ON - min(P.world(f"shin.{s}")[1].z for s in "LR"))
        for s in "LR":
            def shin(knee):
                P.rebend(f"shin.{s}", fwd=-knee)
                P.sole(s, heel=68, out=4)
                return P.low(s)
            P.solve(shin, 60, 150)
        P.reach("L", fwd=52, spread=6, twist=-22)
        P.bend("forearm.L", fwd=50)
        P.bend("hand.L", fwd=-8)
        P.bend("fingers.L", fwd=40)
        P.bend("thumb.L", fwd=16)
        turn = math.sin(ph * 4)
        P.reach("R", fwd=54, spread=2, twist=-22)
        P.bend("forearm.R", fwd=48 + 2 * turn, twist=22 * turn)
        P.bend("hand.R", fwd=-6 + 8 * turn)
        P.bend("fingers.R", fwd=58)
        P.bend("thumb.R", fwd=22)

    # ---- knocking furniture open (right-handed: the game mirrors them); played by phase: up to HIT the key is held, after
    # it the body gets over the blow. Drawn larger than life: a long wind-up, a blow at full speed, and then it hurts.

    def stance(dx=0.0, dy=0.0, dz=0.0, left=(0, 0, 0), right=(0, 0, 0), heel=(0.0, 0.0), out=9):
        """The pelvis moved and the feet where they stand (IDLE_STANCE), each moved by its own (x out, y, z up). After the
        hips are leaned: planted before it, the feet swing with the pelvis."""
        P.move(dx=dx, dy=dy, dz=-IDLE_SOFT + dz)
        ball = rig.data.bones["toe.L"].head_local.y
        for s, sg, off, lift in (("L", 1.0, left, heel[0]), ("R", -1.0, right, heel[1])):
            P.plant(s, ((IDLE_STANCE + off[0]) * sg, ball - IDLE_AHEAD * sg + off[1], off[2]), heel=lift, out=out)

    def spine(fwd=0.0, side_=0.0, turn=0.0, neck=0.0, head=0.0, look=0.0, tilt=0.0):
        """The trunk bowed, tipped and turned as a whole (the loins and the chest their shares), the neck and the head on it."""
        P.lean("spine", fwd=2.2 + 0.5 * fwd, side_=0.5 * side_, turn=0.4 * turn)
        P.lean("chest", fwd=2.2 + 0.5 * fwd, side_=0.5 * side_, turn=0.6 * turn)
        P.lean("neck", fwd=-4.0 + neck, turn=0.4 * look)
        P.lean("head", fwd=-2.5 + head, turn=0.6 * look, side_=tilt)

    def hanging(s):
        """Where a loose arm's wrist hangs (Idle's), for a take to start from and end at."""
        q = {n: P.q[f"{n}.{s}"].copy() for n in ("shoulder", "upper_arm", "forearm")}
        P.reach(s, fwd=-5, spread=0, twist=-8, out=13)
        P.bend(f"forearm.{s}", fwd=22)
        at = P.world(f"hand.{s}")[1]
        for n, v in q.items():
            P.q[f"{n}.{s}"] = v
        return Vector((abs(at.x), at.y, at.z))

    def hand(s, t, at, elbow, fingers, palm, fist, thumb=0.4):
        """An arm by its wrist's way (`at`: keys of `track`, x out to its own side; None: where a loose arm hangs), the
        elbow's lean, the hand's turn and how far it is closed (degrees), each over the take."""
        hang = hanging(s)
        keys = [(k[0], hang if k[1] is None else k[1], *k[2:]) for k in at]
        w = track(t, *keys)
        sg = 1.0 if s == "L" else -1.0
        P.arm_to(s, (w.x * sg, w.y, w.z), elbow=tuple(track(t, *elbow)))
        P.hand_face(s, tuple(track(t, *fingers)), tuple(track(t, *palm)))
        c = track(t, *fist)
        if c > 12:
            P.bend(f"fingers.{s}", fwd=c)
            P.bend(f"thumb.{s}", fwd=c * thumb)
        else:
            P.relax(s, fwd=max(4.0, c))

    LOOSE, IN = (0.0, -0.12, -1.0), (-1.0, -0.15, 0.0)      # a hanging hand: its fingers down, its palm to the thigh
    BACK = (0.35, 0.8, -0.6)                                # an elbow behind the body

    def hit_fist(t):
        """The fist comes down on the top: up on the toes with the fist high over the head, the other arm out for
        balance, then all the weight behind it — and the hand hurts: it is shaken, held in the other one, blown on."""
        y = -(HIT_BEFORE["Fist"] + 0.10) + 0.07             # (the wrist: the fist's middle is 7 cm before it)
        rise = track(t, (0.10, 0), (0.36, 1), (0.42, 1), (HIT, 0, "hit"))
        drop = track(t, (0.42, 0), (HIT, 1, "hit"), (0.58, 0.8), (0.72, 0))
        ouch = track(t, (0.56, 0), (0.66, 1), (0.90, 1), (1, 0))
        P.lean("hips", fwd=-4 * rise + 12 * drop + 5 * ouch, turn=-10 * rise + 8 * drop)
        stance(dy=0.03 * rise - 0.05 * drop, dz=0.045 * rise - 0.07 * drop, heel=(26 * rise, 26 * rise), left=(0.02 * drop, 0, 0), right=(0.02 * drop, 0.03, 0))
        spine(fwd=-12 * rise + 26 * drop + 14 * ouch, side_=6 * rise, turn=-16 * rise + 16 * drop, neck=8 * rise + 2 * drop + 10 * ouch,
              head=6 * rise + 4 * drop + 8 * ouch + shake(t, 0.52, 0.62, 2, 5), look=10 * rise, tilt=8 * ouch * math.sin(t * 40) * 0.5)
        jit = shake(t, 0.60, 0.86, 7)
        hand("R", t, [(0.06, None), (0.24, (0.24, -0.12, 1.42)), (0.36, (0.20, -0.02, 1.94)), (0.42, (0.20, 0.0, 1.96)), (HIT, (0.10, y, 0.95), "hit"),
                      (0.53, (0.10, y, 0.95)), (0.60, (0.10, -0.38, 1.20), "out"), (0.66, (0.02 + 0.03 * jit, -0.32, 1.24)), (0.90, (0.02, -0.30, 1.26)), (1, None)],
             [(0.1, BACK), (0.36, (0.9, 0.1, 0.1)), (0.42, (0.9, 0.1, 0.1)), (HIT, (0.7, 0.4, -0.3)), (0.66, (0.6, 0.2, -1.0)), (1, BACK)],
             [(0.08, LOOSE), (0.24, (-0.2, -0.3, 1.0)), (0.42, (-0.15, 0.25, 1.0)), (HIT, (-0.1, -1.0, -0.12), "hit"), (0.55, (-0.1, -1.0, -0.12)),
              (0.64, (-0.3 + 0.5 * jit, -0.5, 0.8)), (0.90, (-0.35, -0.45, 0.85)), (1, LOOSE)],
             [(0.08, IN), (0.24, (-0.5, -1.0, 0.0)), (0.42, (-0.8, -0.8, 0.1)), (HIT, (-1.0, 0.1, 0.0)), (0.64, (-0.5, 0.8, 0.1)), (0.90, (-0.5, 0.8, 0.1)), (1, IN)],
             [(0.08, 7), (0.22, 84), (0.55, 84), (0.64, 20), (0.90, 26), (1, 7)])
        hand("L", t, [(0.08, None), (0.36, (0.52, -0.22, 1.18)), (0.42, (0.54, -0.20, 1.20)), (HIT, (0.40, 0.12, 0.98), "hit"), (0.60, (0.30, -0.18, 1.05)),
                      (0.70, (-0.02, -0.31, 1.16)), (0.90, (-0.02, -0.29, 1.18)), (1, None)],
             [(0.1, BACK), (0.42, (0.5, 0.6, -0.8)), (0.7, (0.7, 0.2, -1.0)), (1, BACK)],
             [(0.08, LOOSE), (0.36, (0.5, -0.9, 0.2)), (HIT, (0.4, 0.2, -0.9)), (0.70, (-0.7, -0.5, 0.55)), (0.90, (-0.7, -0.5, 0.55)), (1, LOOSE)],
             [(0.08, IN), (0.36, (0.0, 0.0, -1.0)), (HIT, (-0.9, 0.2, 0.0)), (0.70, (-0.2, 0.9, 0.5)), (0.90, (-0.2, 0.9, 0.5)), (1, IN)],
             [(0.08, 7), (0.36, 10), (0.62, 14), (0.70, 52), (0.90, 52), (1, 7)])

    def hit_kick(t):
        """The sole of a boot into the front: a knee drawn up to the chest, fists up, a yell's worth of leaning back —
        the kick, and a hop back on one leg, the arms rowing for balance, the foot shaken before it is put down."""
        y = -HIT_BEFORE["Kick"]
        up = track(t, (0.10, 0), (0.34, 1), (0.42, 1), (HIT, 0.75, "hit"), (0.62, 0.8), (0.90, 0))
        out_ = track(t, (0.42, 0), (HIT, 1, "hit"), (0.54, 1), (0.64, 0.25, "out"), (0.8, 0))
        hop = abs(math.sin(max(0.0, min(1.0, (t - 0.58) / 0.30)) * 2 * math.pi)) * 0.05 * (1 if t < 0.88 else 0)
        off = track(t, (HIT + 0.03, 0), (0.88, 0.07), (1, 0))           # (hopped back)
        P.move(dx=0.075 * up, dy=0.02 * up - 0.10 * out_ + off, dz=-IDLE_SOFT - 0.03 * up + hop)
        P.lean("hips", fwd=-10 * up - 10 * out_, side_=4 * up, turn=6 * up)
        row = shake(t, 0.56, 0.92, 2.5)
        spine(fwd=2 * up - 14 * out_ + 12 * row, side_=5 * up - 8 * row, turn=-8 * up + 14 * out_, neck=8 * up + 10 * out_, head=4 * up + 6 * out_, look=-4 * row)
        ball = rig.data.bones["toe.L"].head_local.y
        P.plant("L", (IDLE_STANCE - 0.05 * up, ball - IDLE_AHEAD + off, hop), heel=14 * up * (hop > 0.004), out=14)
        ankle0 = Vector((-IDLE_STANCE, rig.data.bones["foot.R"].head_local.y + IDLE_AHEAD, rig.data.bones["foot.R"].head_local.z))
        a = track(t, (0.06, ankle0), (0.20, (-0.12, 0.06, 0.24)), (0.34, (-0.10, -0.24, 0.66)), (0.42, (-0.10, -0.20, 0.68)), (HIT, (-0.09, y + 0.10, 0.46), "hit"),
                  (0.54, (-0.09, y + 0.10, 0.46)), (0.66, (-0.10, -0.26, 0.42), "out"), (0.82, (-0.12, -0.16, 0.30)), (0.94, ankle0), (1, ankle0))
        toes = track(t, (0.08, 0), (0.20, -30), (0.34, 25), (0.42, 40), (HIT, 80, "hit"), (0.54, 80), (0.66, 20), (0.82, 5), (0.94, 0)) + shake(t, 0.64, 0.88, 4, 26)
        P.leg_to("R", a, toes=toes, out=6, spread=2 + 4 * up)
        guard = [(0.08, 7), (0.26, 84), (0.54, 84), (0.64, 14), (0.9, 10), (1, 7)]
        hand("R", t, [(0.06, None), (0.34, (0.16, -0.30, 1.36)), (0.42, (0.16, -0.28, 1.36)), (HIT, (0.34, 0.16, 1.06), "hit"), (0.62, (0.56, -0.06, 1.34 + 0.12 * row)),
                      (0.78, (0.52, -0.12, 1.20 - 0.14 * row)), (1, None)],
             [(0.1, BACK), (0.34, (0.6, 0.2, -1.0)), (HIT, (0.5, 0.8, -0.4)), (0.7, (0.3, 0.5, -1.0)), (1, BACK)],
             [(0.08, LOOSE), (0.34, (-0.1, -0.5, 0.9)), (0.42, (-0.1, -0.5, 0.9)), (HIT, (0.0, -0.9, 0.3)), (0.64, (0.9, -0.3, 0.2)), (0.8, (0.7, -0.4, -0.3)), (1, LOOSE)],
             [(0.08, IN), (0.34, (-0.9, 0.3, 0.0)), (HIT, (-1.0, 0.0, 0.1)), (0.64, (0.0, -0.2, -1.0)), (0.8, (0.0, -0.2, -1.0)), (1, IN)], guard)
        hand("L", t, [(0.06, None), (0.34, (0.12, -0.40, 1.30)), (0.42, (0.12, -0.42, 1.30)), (HIT, (0.42, -0.24, 1.18), "hit"), (0.62, (0.60, -0.10, 1.26 - 0.14 * row)),
                      (0.78, (0.54, -0.10, 1.22 + 0.12 * row)), (1, None)],
             [(0.1, BACK), (0.34, (0.6, 0.2, -1.0)), (HIT, (0.6, 0.5, -0.8)), (0.7, (0.3, 0.5, -1.0)), (1, BACK)],
             [(0.08, LOOSE), (0.34, (-0.1, -0.5, 0.9)), (0.42, (-0.1, -0.5, 0.9)), (HIT, (0.3, -0.8, 0.3)), (0.64, (0.9, -0.3, 0.2)), (0.8, (0.7, -0.4, -0.3)), (1, LOOSE)],
             [(0.08, IN), (0.34, (-0.9, 0.3, 0.0)), (HIT, (-0.7, 0.0, -0.6)), (0.64, (0.0, -0.2, -1.0)), (0.8, (0.0, -0.2, -1.0)), (1, IN)], guard)

    def hit_hip(t):
        """The backside bumps it: turned side-on with the hands up out of the way, the hips swung far out and slammed
        into the front — then a wiggle, pleased with itself, and round again."""
        side_on = track(t, (0.06, 0), (0.28, 1), (0.78, 1), (0.98, 0))
        away = track(t, (0.18, 0), (0.38, 1), (0.42, 1), (HIT, 0, "hit"))
        bump = track(t, (0.42, 0), (HIT, 1, "hit"), (0.54, 1), (0.62, 0.35, "out"), (0.8, 0))
        wig = shake(t, 0.58, 0.84, 2)
        turn = 74 * side_on
        dy = 0.15 * away - 0.145 * bump + 0.05 * wig
        lift = 0.05 * (math.sin(math.pi * max(0.0, min(1.0, (t - 0.06) / 0.20))) + math.sin(math.pi * max(0.0, min(1.0, (t - 0.80) / 0.17))))
        P.move(dy=dy, dx=0.03 * side_on, dz=-IDLE_SOFT - 0.05 * away - 0.035 * bump - 0.012 * abs(wig))
        P.lean("hips", turn=turn)
        # (side-on its left is ahead of it: what tips it to a side tips it to the piece or away from it)
        P.lean("hips", side_=9 * away - 11 * bump + 9 * wig)
        spine(fwd=3 * side_on, side_=-14 * away + 16 * bump - 12 * wig, turn=-14 * side_on, neck=2 * side_on, look=-52 * track(t, (0.10, 0), (0.30, 1), (0.62, 1), (0.86, 0)))
        ball = rig.data.bones["toe.L"].head_local.y
        for s, sg in (("L", 1.0), ("R", -1.0)):
            a0 = Vector((IDLE_STANCE * sg, ball - IDLE_AHEAD * sg, 0.0))
            a1 = Vector((0.12, 0.16, 0.0)) if sg > 0 else Vector((0.10, -0.10, 0.0))      # (side-on: one foot by the piece, one away from it)
            p = a0 * (1 - side_on) + a1 * side_on
            up = lift if sg > 0 else lift * 0.7
            P.plant(s, (p.x, p.y, up), heel=(18 * away if sg < 0 else 14 * bump) + 60 * up, out=10)
        fists = [(0.08, 7), (0.28, 40), (0.8, 40), (1, 7)]
        c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))

        def held(x, ahead, z):
            """A place by the turned body: x to its left, `ahead` of it."""
            return Vector((x * c + ahead * d, dy + x * d - ahead * c, z))
        for s, sg in (("L", 1.0), ("R", -1.0)):
            hang = hanging(s)
            w = side_on
            up_at = held(sg * (0.20 + 0.03 * bump), 0.24, 1.30 + 0.05 * bump + 0.03 * wig * sg)
            hang_at = Vector((hang.x * sg, hang.y, hang.z))
            at = hang_at * (1 - w) + up_at * w
            P.arm_to(s, at, elbow=tuple(Vector(BACK) * (1 - w) + Vector((0.8, 0.0, -0.8)) * w))
            f = Vector((LOOSE[0] * sg, LOOSE[1], LOOSE[2])) * (1 - w) + (held(-0.25 * sg, 0.5, 0.8) - Vector((0, dy, 0))) * w
            n = Vector((IN[0] * sg, IN[1], IN[2])) * (1 - w) + (held(-0.7 * sg, 0.7, 0.0) - Vector((0, dy, 0))) * w
            P.hand_face(s, (f.x * sg, f.y, f.z), (n.x * sg, n.y, n.z))
            k = track(t, *fists)
            if k > 12:
                P.bend(f"fingers.{s}", fwd=k)
                P.bend(f"thumb.{s}", fwd=k * 0.4)
            else:
                P.relax(s)

    def hit_head(t):
        """The forehead against a tall door: it is looked at, the hands taken to its sides, the head drawn far back —
        bang; and then the knees are soft, the head goes round and a hand rubs it."""
        y = -HIT_BEFORE["Head"]
        back = track(t, (0.10, 0), (0.36, 1), (0.42, 1), (HIT, 0, "hit"))
        butt = track(t, (0.42, 0), (HIT, 1, "hit"), (0.53, 1), (0.60, 0, "out"))
        daze = track(t, (0.53, 0), (0.62, 1), (0.84, 0.8), (1, 0))
        ph = (t - 0.53) * 2 * math.pi * 3.2
        P.lean("hips", fwd=-6 * back + 11 * butt - 3 * daze, side_=3 * daze * math.sin(ph + 0.6))
        stance(dx=0.03 * daze * math.sin(ph), dy=0.06 * back - 0.09 * butt + 0.05 * daze + 0.015 * daze * math.cos(ph), dz=-0.02 * back - 0.03 * butt - 0.05 * daze,
               left=(0, -0.04 * butt, 0), right=(0.01, 0.05, 0), heel=(0, 10 * butt))
        spine(fwd=-22 * back + 31 * butt - 6 * daze + 4 * daze * math.cos(ph), side_=7 * daze * math.sin(ph), neck=-10 * back + 14 * butt + 4 * daze,
              head=-12 * back + 17 * butt + 10 * daze * math.cos(ph + 0.8), look=14 * daze * math.sin(ph), tilt=12 * daze * math.sin(ph + 0.8))
        hand("R", t, [(0.08, None), (0.34, (0.27, y + 0.09, 1.34)), (0.53, (0.27, y + 0.09, 1.34)), (0.66, (0.07, -0.10, 1.63)), (0.88, (0.07, -0.11, 1.63)), (1, None)],
             [(0.1, BACK), (0.34, (0.7, 0.2, -1.0)), (0.66, (0.8, -0.3, -0.6)), (0.88, (0.8, -0.3, -0.6)), (1, BACK)],
             [(0.08, LOOSE), (0.34, (0.05, -0.35, 1.0)), (0.53, (0.05, -0.35, 1.0)), (0.66, (-0.85, 0.0, 0.5)), (0.88, (-0.85, 0.0, 0.5)), (1, LOOSE)],
             [(0.08, IN), (0.34, (-0.2, -1.0, -0.2)), (0.53, (-0.2, -1.0, -0.2)), (0.66, (0.0, 1.0, 0.0)), (0.88, (0.0, 1.0, 0.0)), (1, IN)],
             [(0.08, 7), (0.34, 12), (0.88, 14), (1, 7)])
        hand("L", t, [(0.08, None), (0.34, (0.27, y + 0.09, 1.34)), (0.53, (0.27, y + 0.09, 1.34)), (0.66, (0.44, -0.22, 1.02)), (0.86, (0.42, -0.18, 0.98)), (1, None)],
             [(0.1, BACK), (0.34, (0.7, 0.2, -1.0)), (0.66, (0.4, 0.6, -0.8)), (1, BACK)],
             [(0.08, LOOSE), (0.34, (0.05, -0.35, 1.0)), (0.53, (0.05, -0.35, 1.0)), (0.66, (0.6, -0.8, 0.0)), (0.86, (0.6, -0.8, -0.1)), (1, LOOSE)],
             [(0.08, IN), (0.34, (-0.2, -1.0, -0.2)), (0.53, (-0.2, -1.0, -0.2)), (0.66, (0.0, 0.0, -1.0)), (0.86, (0.0, 0.0, -1.0)), (1, IN)],
             [(0.08, 7), (0.34, 12), (0.88, 10), (1, 7)])

    def hit_slap(t):
        """The flat hand against something hung on a wall: a big swing from behind the shoulder, the other hand on the
        hip — a slap, a shake of the hand, and the palms are dusted off."""
        y = -HIT_BEFORE["Slap"]
        wind = track(t, (0.08, 0), (0.36, 1), (0.42, 1), (HIT, 0, "hit"))
        land = track(t, (0.42, 0), (HIT, 1, "hit"), (0.54, 1), (0.70, 0))
        dust = track(t, (0.66, 0), (0.74, 1), (0.90, 1), (1, 0))
        P.lean("hips", turn=-14 * wind + 10 * land)
        stance(dx=-0.03 * wind + 0.03 * land, dy=0.03 * wind - 0.05 * land, dz=-0.015 * wind, right=(0, 0.05 * track(t, (0.05, 0), (0.25, 1), (0.8, 1), (1, 0)), 0), heel=(0, 16 * land))
        spine(fwd=-3 * wind + 6 * land + 6 * dust, side_=-5 * wind, turn=-30 * wind + 26 * land, neck=0, head=10 * dust, look=26 * wind - 16 * land)
        jit = shake(t, 0.55, 0.68, 4)
        clap = 0.035 * abs(math.sin(max(0.0, t - 0.74) * 2 * math.pi * 11)) * dust
        brush = 0.05 * math.sin(max(0.0, t - 0.74) * 2 * math.pi * 11) * dust
        hand("R", t, [(0.06, None), (0.24, (0.42, 0.02, 1.28)), (0.36, (0.52, 0.20, 1.52)), (0.42, (0.52, 0.22, 1.54)), (HIT, (0.10, y + 0.035, 1.37), "hit"), (0.54, (0.10, y + 0.035, 1.37)),
                      (0.62, (0.16 + 0.03 * jit, -0.32, 1.26), "out"), (0.74, (0.045 + clap, -0.33, 1.15 + brush)), (0.90, (0.045 + clap, -0.33, 1.15 + brush)), (1, None)],
             [(0.1, BACK), (0.36, (0.7, 0.3, -0.9)), (HIT, (0.9, 0.1, -0.7)), (0.74, (0.8, 0.1, -0.9)), (1, BACK)],
             [(0.08, LOOSE), (0.36, (0.35, 0.1, 1.0)), (0.42, (0.35, 0.15, 1.0)), (HIT, (-0.12, -0.05, 1.0)), (0.54, (-0.12, -0.05, 1.0)), (0.62, (-0.2 + 0.6 * jit, -0.6, 0.6)),
              (0.74, (-0.1, -0.9, 0.35)), (0.90, (-0.1, -0.9, 0.35)), (1, LOOSE)],
             [(0.08, IN), (0.36, (-0.3, -1.0, 0.1)), (0.42, (-0.3, -1.0, 0.1)), (HIT, (0.0, -1.0, -0.05)), (0.54, (0.0, -1.0, -0.05)), (0.62, (-0.4, -0.6, -0.5)), (0.74, (-1.0, 0.0, 0.0)),
              (0.90, (-1.0, 0.0, 0.0)), (1, IN)],
             [(0.08, 7), (0.30, 5), (0.90, 5), (1, 7)])
        hand("L", t, [(0.06, None), (0.28, (0.235, -0.07, 1.02)), (0.60, (0.235, -0.07, 1.02)), (0.74, (0.045 + clap, -0.33, 1.15 - brush)), (0.90, (0.045 + clap, -0.33, 1.15 - brush)), (1, None)],
             [(0.1, BACK), (0.28, (1.0, 0.5, -0.1)), (0.60, (1.0, 0.5, -0.1)), (0.74, (0.8, 0.1, -0.9)), (1, BACK)],
             [(0.08, LOOSE), (0.28, (-0.5, -0.7, -0.5)), (0.60, (-0.5, -0.7, -0.5)), (0.74, (-0.1, -0.9, 0.35)), (0.90, (-0.1, -0.9, 0.35)), (1, LOOSE)],
             [(0.08, IN), (0.28, (-0.8, 0.4, -0.2)), (0.60, (-0.8, 0.4, -0.2)), (0.74, (-1.0, 0.0, 0.0)), (0.90, (-1.0, 0.0, 0.0)), (1, IN)],
             [(0.08, 7), (0.28, 30), (0.60, 30), (0.74, 6), (1, 7)])

    acts = [key("Idle", 240, idle), key("Walk", 32, walk), key("Run", 22, run), key("CrouchIdle", 90, crouch_idle),
            key("CrouchWalk", 30, crouch_walk), key("Down", 120, down), key("Sit", 90, sit),
            key("Climb", 48, climb), key("Terminal", 120, terminal), key("Work", 90, work),
            key("Kneel", 90, kneel), key("HitFist", 57, hit_fist), key("HitKick", 57, hit_kick), key("HitHip", 57, hit_hip),
            key("HitHead", 57, hit_head), key("HitSlap", 57, hit_slap)]
    rig.animation_data.action = None
    P.clear()
    P.apply()
    for a in acts:
        tr = rig.animation_data.nla_tracks.new()
        tr.name = a.name
        tr.strips.new(a.name, 1, a)
        tr.mute = True
    return acts
