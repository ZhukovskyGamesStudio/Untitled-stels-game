"""The guards' staff blows, after the staff fighting of the East: the long thrust of the bojutsu (Thrust, tsuki), the split from
over the head (Chop, the Shaolin "pi gun"), the wide sweep that comes round from over the head (Sweep, "yun gun" into "sao
gun") and the scoop from below (Rise, "liao gun"). Both hands on the staff. A take is played by hand, not by the clock:
it is drawn back up to HIT, the blow lands there, then it comes back (BlowRules.TakeAt in the game reads the same number)."""
import math
from math import cos, sin

from mathutils import Matrix as M, Vector as V

from .body import PALM, SHOULDER, STAFF0, STAFF1, WRIST
from .rig import WAIST, about, step, trunk, turn

HIT = .55                                                       # the share of a take at which the blow lands
FRAMES = 60

ALONG = (STAFF1 - STAFF0).normalized()                          # the staff at rest, from its foot to its top
IN_FIST = V((0, -.05, .10))                                     # where a fist holds it, in the palm's frame
HELD = (PALM[1] @ IN_FIST - STAFF0).dot(ALONG)                  # the left fist at rest: so far up from the foot


def square(x, z, at):
    """The frame at `at` with its x along x and its z as near to z as it can be."""
    x = x.normalized()
    z = (z - x * z.dot(x)).normalized()
    y = z.cross(x)
    return M(((x.x, y.x, z.x, at.x), (x.y, y.y, z.y, at.y), (x.z, y.z, z.z, at.z), (0, 0, 0, 1)))


def aim(yaw, pitch):
    """Where the staff's top points, degrees: yaw to its left of ahead, pitch up."""
    y, p = math.radians(yaw), math.radians(pitch)
    return V((sin(y) * cos(p), -cos(y) * cos(p), sin(p)))


REST = {1: square(ALONG, PALM[1].to_3x3() @ V((0, 0, 1)), STAFF0 + ALONG * HELD),
        -1: square(PALM[-1].to_3x3() @ V((1, 0, 0)), PALM[-1].to_3x3() @ V((0, 0, 1)), PALM[-1] @ IN_FIST)}


def wield(P, at, a, left, right, lead, rear):
    """The staff through the point `at` (the left fist) along a (foot to top), the fists `left` and `right` metres from its foot;
    lead, rear: where the two elbows point. Out of an arm's reach, the staff is brought nearer until both fists are on it."""
    for _ in range(40):
        short, hands = V(), {}
        for s, up, pole in ((1, left, lead), (-1, right, rear)):
            g = at + a * (up - left)
            shoulder = P.d["chest"] @ SHOULDER[s]
            m = square(a, (g - shoulder) - pole * .25, g) @ REST[s].inverted()
            hands[s] = m
            off = P.arm(s, m @ WRIST[s], pole) - m @ WRIST[s]
            short = off if off.length > short.length else short
        P.gap = short.length
        if P.gap < .002:
            break
        at = at + short * .8
    curl = about(PALM[-1] @ V((0, 0, .082)), M.Rotation(math.radians(42), 3, PALM[-1].to_3x3() @ V((1, 0, 0))))
    P.put("hand.L", hands[1])
    P.put("fingers.L", hands[1])
    P.put("staff", M.Translation(a * (HELD - left)) @ hands[1])
    P.put("hand.R", hands[-1])
    P.put("fingers.R", hands[-1] @ curl)


# what a key says: hips — moved by, turned by; the trunk's bends; the feet (x, y, z, pitch, out); the staff — the left fist's
# place, yaw, pitch; the fists up from the foot
GUARD = dict(hips=(0, .02, -.10), turned=(2, 0, -24), spine=(1, 0, -5), chest=(-3, 0, -8), neck=(-2, 0, 14), head=(-4, 0, 20),
             right=(-.20, .24, 0, 0, 42), left=(.10, -.22, 0, 0, 4), fist=(.03, -.50, 1.16), yaw=-3, pitch=17, hold=1.02, rear=.44,
             lead=(.7, .3, -.7), back=(-.6, .7, -.35))


def key(base=GUARD, **now):
    return {**base, **now}


def mix(a, b, t):
    return {k: tuple(x + (y - x) * t for x, y in zip(a[k], b[k])) if isinstance(a[k], tuple) else a[k] + (b[k] - a[k]) * t for k in a}


def at(points, p):
    """The pose at p through (when, how it gets there, key): "ease" — starts and stops, "go" — gathers speed, "stop" — runs out."""
    if p <= points[0][0]:
        return points[0][2]
    for (t0, _, a), (t1, how, b) in zip(points, points[1:]):
        if p <= t1:
            t = (p - t0) / (t1 - t0)
            t = {"ease": t * t * (3 - 2 * t), "go": t ** 1.7, "stop": 1 - (1 - t) ** 2.2, "line": t}[how]
            return mix(a, b, t)
    return points[-1][2]


def strike(points):
    def pose(P, p):
        k = at(points, p)
        trunk(P, M.Translation(k["hips"]) @ about(WAIST, turn(*k["turned"])), k["spine"], k["chest"], k["neck"], k["head"])
        P.leg(-1, step(-1, *k["right"]))
        P.leg(1, step(1, *k["left"]))
        wield(P, V(k["fist"]), aim(k["yaw"], k["pitch"]), k["hold"], k["rear"], V(k["lead"]), V(k["back"]))
    return pose


# tsuki: drawn back along its own line, the weight on the rear leg; then the whole body goes in behind it, the staff slides
# through the leading fist
DRAWN = key(hips=(-.03, .13, -.15), turned=(0, 0, -42), chest=(-4, 0, -14), neck=(0, 0, 22), head=(0, 0, 32), fist=(-.04, -.30, 1.20), yaw=0, pitch=4,
            left=(.10, -.16, 0, -6, 4), hold=1.22, rear=.50)
DRIVEN = key(hips=(0, -.20, -.20), turned=(10, 0, 12), spine=(4, 0, 4), chest=(2, 0, 8), neck=(-6, 0, -6), head=(-10, 0, -10), fist=(.02, -.80, 1.24), yaw=-1, pitch=3,
             right=(-.20, .30, 0, 34, 30), left=(.10, -.58, 0, 0, 4), hold=.86, rear=.34)
thrust = strike([(0, "ease", GUARD), (.30, "ease", DRAWN), (.46, "line", mix(DRAWN, key(DRAWN, hips=(-.03, .15, -.17)), 1)), (HIT, "go", DRIVEN),
                 (.66, "stop", key(DRIVEN, hips=(0, -.22, -.21))), (1, "ease", GUARD)])

# pi gun: raised over the head, the body stretched up and back; then split straight down with a stamp of the leading foot
RAISED = key(hips=(0, .06, -.03), turned=(-8, 0, -10), spine=(-6, 0, 0), chest=(-10, 0, -4), neck=(8, 0, 6), head=(10, 0, 8), fist=(.06, -.36, 1.86), yaw=0, pitch=128,
             left=(.10, -.10, .16, 6, 4), right=(-.18, .16, 0, 0, 36), hold=.86, rear=.52, lead=(.9, -.2, .1), back=(-.9, -.2, .1))
LEVEL = key(hips=(0, -.12, -.18), turned=(12, 0, 0), spine=(4, 0, 0), chest=(2, 0, 0), neck=(-6, 0, 0), head=(-12, 0, 0), fist=(.05, -.72, 1.36), yaw=0, pitch=14,
            left=(.12, -.44, 0, 0, 6), right=(-.18, .24, 0, 24, 32), hold=.94, rear=.46)
SPLIT = key(LEVEL, hips=(0, -.16, -.27), turned=(20, 0, 2), chest=(8, 0, 0), head=(-20, 0, 0), fist=(.05, -.68, .98), pitch=-18)
chop = strike([(0, "ease", GUARD), (.32, "ease", RAISED), (.47, "line", key(RAISED, pitch=136, hips=(0, .08, -.02))), (HIT, "go", LEVEL), (.61, "stop", SPLIT),
               (.72, "line", SPLIT), (1, "ease", GUARD)])

# yun gun into sao gun: up over the head and round behind it, the body wound up; then all the way across at the height of a head
OVER = key(hips=(0, .04, -.08), turned=(-4, 0, -30), chest=(-6, 0, -10), neck=(2, 0, 16), head=(4, 0, 22), fist=(.02, -.38, 1.80), yaw=-70, pitch=24,
           hold=.88, rear=.60, lead=(.9, -.1, .2), back=(-.9, .1, .1))
WOUND = key(hips=(-.05, .10, -.17), turned=(4, 0, -58), spine=(2, 0, -14), chest=(0, 0, -20), neck=(0, 0, 34), head=(-2, 0, 48), fist=(-.24, -.32, 1.48), yaw=-140, pitch=14,
            hold=.88, rear=.62, lead=(.3, -.5, -.8), back=(-.7, .6, -.2))
ACROSS = key(hips=(.02, -.10, -.20), turned=(8, 0, 4), spine=(3, 0, 6), chest=(2, 0, 8), neck=(-4, 0, -6), head=(-8, 0, -6), fist=(.06, -.62, 1.46), yaw=6, pitch=4,
             left=(.16, -.40, 0, 0, 12), right=(-.18, .22, 0, 30, 20), hold=.84, rear=.42, lead=(.7, .2, -.6), back=(-.8, .1, -.5))
PAST = key(ACROSS, hips=(.05, -.10, -.20), turned=(8, 0, 44), spine=(3, 0, 12), chest=(2, 0, 18), neck=(-2, 0, -26), head=(-6, 0, -34), fist=(.36, -.42, 1.40), yaw=104, pitch=2,
           lead=(.8, .5, -.4), back=(-.5, -.5, -.6))
sweep = strike([(0, "ease", GUARD), (.20, "ease", OVER), (.36, "ease", WOUND), (.45, "line", key(WOUND, turned=(4, 0, -62), yaw=-146)), (HIT, "go", ACROSS), (.65, "stop", PAST),
                (.74, "line", PAST), (1, "ease", GUARD)])

# liao gun: the top dropped low behind it on its right; then scooped up from the floor to the chin
LOW = key(hips=(-.05, .08, -.24), turned=(16, 0, -46), spine=(6, 0, -8), chest=(4, 0, -10), neck=(-10, 0, 26), head=(-18, 0, 36), fist=(-.22, -.36, .98), yaw=-118, pitch=-22,
          hold=.98, rear=.70, lead=(.4, -.3, -.9), back=(-.7, .5, .3))
SCOOP = key(hips=(0, -.12, -.16), turned=(4, 0, 0), chest=(-4, 0, 4), neck=(-2, 0, -2), head=(-6, 0, -2), fist=(.02, -.68, 1.24), yaw=-4, pitch=10,
            left=(.12, -.40, 0, 0, 6), right=(-.18, .24, 0, 28, 28), hold=.94, rear=.48, lead=(.7, .1, -.7), back=(-.7, .3, -.6))
UPPER = key(SCOOP, hips=(.01, -.13, -.09), turned=(-6, 0, 12), chest=(-10, 0, 10), head=(2, 0, -12), fist=(.08, -.58, 1.56), yaw=14, pitch=62, back=(-.8, .0, -.6))
DIP = mix(LOW, SCOOP, .5)
DIP = key(DIP, yaw=-50, pitch=-34, fist=(-.10, -.56, 1.04))
rise = strike([(0, "ease", GUARD), (.32, "ease", LOW), (.45, "line", key(LOW, yaw=-124, hips=(-.05, .10, -.26))), (.50, "go", DIP), (HIT, "line", SCOOP), (.64, "stop", UPPER),
               (.70, "line", UPPER), (1, "ease", GUARD)])

# name: (frames, loops, the pose at a phase 0..1), like rig.TAKES
TAKES = {"Thrust": (FRAMES, False, thrust), "Chop": (FRAMES, False, chop), "Sweep": (FRAMES, False, sweep), "Rise": (FRAMES, False, rise)}
