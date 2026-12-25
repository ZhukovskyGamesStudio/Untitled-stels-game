"""The nurses' mallet out of the belt and back into it. It hangs on her right hip, the needle never leaves her right hand: the
free left one goes across her for it. Draw — she turns on a machine: the hip comes round to the hand, the hand takes the mallet
by its head, up out of the ring, lets it turn over once in the air and has it by the handle, in the stance of Fight. Stow — the
handle runs down through her fist to the head, into the ring; she lets it drop home, a pat on its head, and the hand is free for
an ankle.

The model has the mallet twice, on the belt and in the hand, and the game shows one of them. From the first frame of Draw to the
grab, and from the drop to the end of Stow, the one in the hand lies exactly where the other hangs: whenever in that time the
game changes them over, nothing jumps (NurseTakes in the game: TakenAt a little before TAKEN, HomeAt a little after HOME)."""
import math

from mathutils import Matrix as M, Quaternion, Vector as V

from guards.rig import about, ease

from .dress import hung
from .rig import FPS, IN_FIST, OPEN, RING, Pose, Take, aim, belted, square

DRAW_TIME, TAKEN = 1.3, .40                                         # seconds: the whole of Draw, and when the mallet leaves the belt
STOW_TIME = 1.2                                                     # the whole of Stow
GO, CATCH = .66, .97                                                # thrown, and caught
IN_RING, LET_GO = .42, .60                                          # its handle's end goes into the ring; the fist opens

HEAD, HEAVY = V((0, 0, .205)), V((0, 0, .170))                      # in the mallet's frame: the middle of its head, and where it balances
OUT_OF_RING = .240                                                  # how far it is drawn up until its handle is out of the ring
LEANT = 14                                                          # degrees: how far the ring lets it lean by then
CHOKED, HIGH = .112, .125                                           # how far up the handle the fist has it, close under the head; how far it still is from home as she lets it drop
ELBOW = (.60, -.60, .50)                                            # where the left one points, in the chest's space, while the hand is across her
FALL = V((0, 0, -9.81))
HOME = LET_GO + math.sqrt(-2 * HIGH / FALL.z)                       # when it hangs on the belt again: .76


def flow(t, points):
    """A value led through (time, value or values) points: smoothly, never past a point, at rest at both ends."""
    if isinstance(points[0][1], (tuple, V)):
        return V([flow(t, [(a, v[i]) for a, v in points]) for i in range(len(points[0][1]))])
    if t <= points[0][0]:
        return points[0][1]
    if t >= points[-1][0]:
        return points[-1][1]
    d = [(y1 - y0) / (t1 - t0) for (t0, y0), (t1, y1) in zip(points, points[1:])]
    m = [0.0] + [0.0 if a * b <= 0 else 3 / (1 / a + 1 / b + max(1 / a, 1 / b, key=abs)) for a, b in zip(d, d[1:])] + [0.0]
    i = max(k for k, (a, _) in enumerate(points) if a <= t)
    (t0, y0), (t1, y1) = points[i], points[i + 1]
    h = t1 - t0
    u = (t - t0) / h
    return y0 * (1 + 2 * u) * (1 - u) ** 2 + m[i] * h * u * (1 - u) ** 2 + y1 * u * u * (3 - 2 * u) + m[i + 1] * h * u * u * (u - 1)


def key(base, **now):
    return {**base, **now}


# the body, as in blows.py; the needle and its elbow in the chest's own space
WARY = dict(wheel=(0, .010), lean=7, roll=0, sink=.004, knee=15, hips=(3, 1, -8), shift=(0, 0), spine=(3, 0, -4), chest=(5, 1, -8), eyes=(0, 7, 14),
            grip=(-.300, -.225, 1.335), along=(-50, 86), elbow=(-.50, .55, -.80))
READY = dict(wheel=(0, .010), lean=9, roll=0, sink=.010, knee=27, hips=(4, 0, 12), shift=(0, 0), spine=(5, 0, 4), chest=(6, 0, 8), eyes=(0, 5, -4),
             grip=(-.335, -.100, 1.060), along=(-50, 76), elbow=(-.45, .90, -.20))
# her right hip brought round and up to the hand, the shoulders turned the other way, the needle's arm lifted clear
COILED = key(WARY, wheel=(0, .035), lean=5, roll=-1, sink=.012, knee=22, hips=(3, 10, 30), spine=(6, -8, -26), chest=(6, -5, -32), eyes=(0, 7, -12),
             grip=(-.440, -.270, 1.330), along=(-70, 66), elbow=(-.95, .35, -.10))
UNCOILED = key(COILED, wheel=(0, -.010), lean=4, roll=0, sink=0, knee=8, hips=(0, 3, 14), spine=(1, -1, 0), chest=(-1, 0, 2), eyes=(0, 6, 4),
               grip=(-.400, -.210, 1.230), along=(-60, 72), elbow=(-.80, .60, -.20))
CAUGHT = key(READY, wheel=(0, .015), lean=8, sink=.014, knee=25, hips=(3, 1, 13), spine=(3, 0, 4), chest=(3, 0, 6), eyes=(0, 6, 8), grip=(-.350, -.130, 1.120))
EASY = dict(wheel=(0, 0), lean=5, roll=0, sink=0, knee=9, hips=(1, 0, 0), shift=(0, 0), spine=(-1, 0, 0), chest=(-2, 0, 0), eyes=(0, 4, -5),
            grip=(-.245, -.265, 1.225), along=(-82, 78), elbow=(-.35, .90, -.35))


def body(P, t, keys):
    k = {name: flow(t, [(at, v[name]) for at, v in keys]) for name in WARY}
    P.carriage(k["wheel"], k["lean"], k["roll"], 0, k["sink"], k["knee"], k["hips"], k["shift"])
    P.trunk(k["spine"], k["chest"])
    P.look(*k["eyes"])
    S = P.d["chest"]
    P.hold(-1, S @ k["grip"], S.to_3x3() @ aim(*k["along"]), S.to_3x3() @ k["elbow"])


# ------------------------------------------------------------------ the left hand: a frame at its wrist, x along the fingers, z out of the palm

def over_head(dip, up=0.0, turned=0.0):
    """The hand laid over the mallet's head from her left, in the mallet's frame: dip — how far round it, up — above it, metres."""
    X = M.Rotation(math.radians(turned), 3, "Z")
    c, s = math.cos(math.radians(dip)), math.sin(math.radians(dip))
    f, n = X @ V((-c, 0, -s)), X @ V((s, 0, -c))
    return square(f, n, HEAD - f * .056 - n * (.058 + up))


def between(a, b, t, over=V()):
    """From one frame to another, by way of `over`."""
    q = a.to_quaternion().slerp(b.to_quaternion(), t)
    return M.Translation(a.translation.lerp(b.translation, t) + over * math.sin(math.pi * t)) @ q.to_matrix().to_4x4()


def put(P, hand, pole, open):
    P.reach(1, hand.translation, V(pole), hand.to_3x3() @ V((1, 0, 0)), hand.to_3x3() @ V((0, 0, 1)), tuple(open))


def hand_of(P):
    """The left hand's frame as the pose has it."""
    return P.d["hand.L"] @ OPEN[1]


def on_belt(P, up=0.0):
    """The mallet where the belt has it, drawn up along its handle: the further, the more it leans in the ring, away from her."""
    leant = about(RING, M.Rotation(math.radians(-LEANT * ease(up / OUT_OF_RING)), 3, "Y"))
    return belted(P) @ leant @ hung() @ M.Translation((0, 0, up))   # (hung: not kept, build.shapes sets by what profile it is cut)


# ------------------------------------------------------------------ Draw

DRAW = [(0, WARY), (.32, COILED), (.42, key(COILED, knee=24, hips=(3, 11, 31))), (GO, UNCOILED), (.80, key(UNCOILED, eyes=(0, 5, 10))), (CATCH, CAUGHT), (DRAW_TIME, READY)]
OPENED, TAKES_HOLD = (44, 30, 26), (22, 38, 14)
THROWN = square(V((.40, .90, .06)), V((-.05, .02, 1)), V((.115, -.440, 1.150)))         # the mallet as it leaves the hand: before her, its handle straight down


def wielded(P, t):
    """From the catch on, into the stance of Fight."""
    S = P.d["chest"]                                               # (it is moving as she has it: down, its head on over to her left)
    grip = flow(t, [(CATCH - .06, (.247, -.436, 1.325)), (CATCH, (.255, -.430, 1.285)), (CATCH + .09, (.268, -.420, 1.225)), (DRAW_TIME, (.235, -.400, 1.406))])
    yaw, pitch = flow(t, [(CATCH - .04, (0, 94)), (CATCH, (12, 82)), (CATCH + .08, (52, 60)), (DRAW_TIME, (8, 95))])
    P.hold(1, S @ grip, S.to_3x3() @ aim(yaw, pitch), S.to_3x3() @ flow(t, [(CATCH, (.80, .35, -.70)), (DRAW_TIME, (.75, .15, -.80))]))


def drawn_body(t):
    P = Pose()
    body(P, t, DRAW)
    return P


def _flight():
    """Where the mallet and the hand are as it is thrown and as it is caught."""
    P = drawn_body(CATCH)
    wielded(P, CATCH)
    return P.d["hammer"] @ IN_FIST, hand_of(P)


END, HAND = _flight()
AIR = CATCH - GO
SPIN = 2 * math.pi / AIR                                            # radians a second, about her line of sight
FLUNG = (END @ HEAVY - THROWN @ HEAVY) / AIR - FALL * AIR / 2       # metres a second


def draw(P, p):
    t = p * DRAW_TIME
    body(P, t, DRAW)
    S = P.d["chest"]
    if t >= CATCH:
        wielded(P, t)
        shut = ease((t - CATCH) / .05)
        P._hand(1, P.d["hand.L"], [a * (1 - shut) for a in (30, 24, 16)])
        return
    held, take = over_head(24), over_head(4, .055)
    if t < .30:                                                     # across her, round before her waist, down over it
        near = ease(t / .30)
        first = square(S.to_3x3() @ V((-.10, -.95, .10)), S.to_3x3() @ V((-.25, .05, -.95)), S @ V((.300, -.330, 1.120)))
        hand = between(first, on_belt(P) @ take, near, V((.02, -.10, .03)))
    elif t < TAKEN:
        hand = on_belt(P) @ between(take, held, ease((t - .30) / .08))
    if t < TAKEN:
        X, open = on_belt(P), flow(t, [(0, (38, 24, 12)), (.20, OPENED), (.31, OPENED), (.38, TAKES_HOLD)])
    elif t < GO:                                                    # out of the ring, then round before her
        rise = (t - TAKEN) / (GO - TAKEN)
        way = max(0, (rise - .34) / .66)
        X = between(on_belt(P, OUT_OF_RING * ease(rise / .68)), THROWN, ease(way), V((0, -.060, 0)))
        swung = way * way * (way - 1) * .66 * (GO - TAKEN)          # drawn back a little, then already flying as it leaves the hand
        X = M.Translation(FLUNG * swung) @ about(X @ HEAVY, M.Rotation(SPIN * swung, 3, "Y")) @ X
        hand, open = X @ held, TAKES_HOLD
    else:                                                           # over it goes
        u = (t - GO) / AIR
        at = THROWN @ HEAVY + FLUNG * (t - GO) + FALL * ((t - GO) ** 2 / 2)
        q = Quaternion((0, 1, 0), SPIN * (t - GO)) @ THROWN.to_quaternion().slerp(END.to_quaternion(), u)
        X = M.Translation(at) @ q.to_matrix().to_4x4() @ M.Translation(-HEAVY)
        hand = between(THROWN @ held, HAND, ease(u / .80), V((.055, .045, -.030)))
        open = flow(u, [(0, TAKES_HOLD), (.16, OPENED), (.80, OPENED), (1, (30, 24, 16))])
    pole = S.to_3x3() @ flow(t, [(0, (.80, .60, -.20)), (.26, ELBOW), (TAKEN, ELBOW), (GO, (.95, .10, .10)), (CATCH, (.80, .35, -.70))])
    put(P, hand, pole, open)
    P.lay(X)


# ------------------------------------------------------------------ Stow

OVER = key(COILED, lean=6, knee=18, hips=(3, 9, 28), spine=(6, -7, -25), chest=(6, -4, -31), eyes=(-26, 16, -8))
STOW = [(0, READY), (.40, OVER), (.60, key(OVER, eyes=(-30, 20, -8))), (.80, key(OVER, knee=20, hips=(3, 10, 29), eyes=(-12, 10, -8))), (STOW_TIME, EASY)]


def stow(P, p):
    t = p * STOW_TIME
    body(P, t, STOW)
    S = P.d["chest"]
    pat = over_head(8, .004)
    if t < LET_GO:
        run = CHOKED * ease((t - .06) / .24)                        # the handle runs down through the fist
        rest = OUT_OF_RING + .012 - (OUT_OF_RING + .012 - HIGH) * ease((t - IN_RING) / (LET_GO - IN_RING))            # what is still above home
        ring = on_belt(P, rest)
        w = ease(t / IN_RING)
        free = S @ V((.235, -.400, 1.406)), S.to_3x3() @ aim(8, 95)
        along = free[1].lerp(ring.to_3x3() @ V((0, 0, 1)), w).normalized()
        grip = free[0].lerp(ring @ V((0, 0, CHOKED)), w) + V((.02, -.17, .05)) * math.sin(math.pi * w)
        P.hold(1, grip, along, S.to_3x3() @ flow(t, [(0, (.75, .15, -.80)), (IN_RING - .10, ELBOW), (LET_GO, ELBOW)]))
        X = P.d["hand.L"] @ IN_FIST @ M.Translation((0, 0, -run))
        x, to = X.to_3x3().col[0], ring.to_3x3()                    # and round in it, until it lies as it will hang
        roll = math.atan2(x.cross(to.col[0]).dot(along), x.dot(to.col[0]))
        P.lay(X @ M.Rotation(roll * ease((t - .04) / (IN_RING - .04)), 4, "Z"))
        return
    drop = max(0.0, HIGH + FALL.z / 2 * (t - LET_GO) ** 2)
    if t < .86:                                                     # let go, up over its head, a pat on it
        Q = Pose()
        stow(Q, (LET_GO - 1e-6) / STOW_TIME)
        start = on_belt(Q).inverted() @ hand_of(Q)
        hand = on_belt(P) @ between(start, pat, ease((t - LET_GO) / .16), V((.050, .040, .055)))
        open = flow(t, [(LET_GO, (0, 0, 0)), (LET_GO + .05, OPENED), (.76, (40, 34, 20)), (.86, (40, 34, 20))])
    else:                                                           # and away, to her side
        away = ease((t - .86) / (STOW_TIME - .86))
        P.reach(1, S @ V((.312, .100, .926)), S.to_3x3() @ V((.45, .90, -.25)))
        hand = between(on_belt(P) @ pat, hand_of(P), away, V((.06, -.20, .05)))
        open = flow(t, [(.86, (40, 34, 20)), (1.02, OPENED), (STOW_TIME, (16, 12, 4))])
    put(P, hand, S.to_3x3() @ flow(t, [(LET_GO, ELBOW), (.86, ELBOW), (1.0, (.85, .20, -.30)), (STOW_TIME, (.45, .90, -.25))]), open)
    P.lay(on_belt(P, drop))


TAKES = {"Draw": Take(round(DRAW_TIME * FPS), False, draw), "Stow": Take(round(STOW_TIME * FPS), False, stow)}
