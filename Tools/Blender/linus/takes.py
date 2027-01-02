"""What Linus does: TAKES = {name: (frames, loops, pose(P, phase 0 … 1))}, 30 a second. The game plays the gaits by his speed over the take's own
(StorageBotRules.WalkTakeSpeed …), lifts him into a duct and drops him out of it itself (LeapCrouch, LeapTime, DropHang, DropTime), and adds the
face: blinks, glances, squeezed eyes.

-y is ahead, +x his left. A foot on the floor goes back as fast as he goes forward: `stepping` counts it from the speed."""
import math

from mathutils import Vector as V

import rig
from rig import BALL, KNUCKLE, RUMP, SIDE, ease, foot_at, hand_to, keys, paw_at, rot, wave

SPEED = dict(Walk=0.55, Run=2.4, Climb=1.0)                           # m/s (StorageBotRules: WalkTakeSpeed, RunTakeSpeed, ClimbTakeSpeed)
PALM_X, PALM_Y = KNUCKLE[1].x, KNUCKLE[1].y
SOLE_X, SOLE_Y = BALL[1].x, BALL[1].y
TAU = 2 * math.pi


def bell(p, at, wide):
    """1 at `at`, gone `wide` either side of it, round the loop."""
    d = (p - at + 0.5) % 1.0 - 0.5
    return ease(1 - abs(d) / wide) if abs(d) < wide else 0.0


def held(p, a, b, c, d):
    """0, up to 1 between a and b, down again between c and d."""
    return ease((p - a) / (b - a)) * (1 - ease((p - c) / (d - c)))


def ears(back=0.0, out=0.0, left=0.0, right=0.0):
    """Both ears laid back and out by degrees; `left`, `right`: that one flicked besides."""
    return (-back - left * 0.5, out + left, 0), (-back - right * 0.5, -out - right, 0)


def wagging(p, amp, turns=1, lag=0.11, lift=(0, 0, 0, 0, 0), side=0.0):
    """The tail's wave running down to its tip."""
    return [(lift[i], 0, side + amp * (0.45 + 0.22 * i) * math.sin(TAU * (p * turns - lag * i))) for i in range(5)]


def stepping(s, duty, travel, lift, roll, droop):
    """A foot at its phase s: how far behind its middle it is, its height, how its heel is rolled up, how the toes bend against it."""
    a = travel * duty / 2
    if s < duty:
        u = s / duty
        up = roll * ease((u - 0.62) / 0.38)
        return -a + 2 * a * u, 0.0, up, -up
    u = (s - duty) / (1 - duty)
    k = ease(u) * 0.75 + u * 0.25
    up = keys(u, (0, roll), (0.35, droop), (0.80, -6), (1.0, 0))
    return a - 2 * a * k, lift * math.sin(math.pi * u ** 0.85), up, keys(u, (0, -roll), (0.30, 16), (0.75, 8), (1, 0))


def planted(P, hands=(1, -1), feet=(1, -1)):
    for s in hands:
        P.arm(s, paw_at(s, s * PALM_X, PALM_Y))
    for s in feet:
        P.leg(s, foot_at(s, s * SOLE_X, SOLE_Y))


# --------------------------------------------------------------------------- on the floor

def idle(P, p):
    """Waiting on his feet: he breathes, looks about, shifts his weight, and once lifts a hand to sniff at something."""
    b = wave(p, 3)
    sway = wave(p, 1, 0.1)
    sniff = held(p, 0.50, 0.58, 0.74, 0.82)
    twitch = wave(p, 26) * sniff
    P.trunk((0.010 * sway - 0.006 * sniff, 0.004 * sniff, 0.0022 * b + 0.004 * sniff), rot(-2.5 * sniff - 0.5 * b, 1.4 * sway, 1.2 * sway), (0.7 * b, 0, 0), (-1.1 * b - 2 * sniff, -1.0 * sway, 0))
    yaw = keys(p, (0, 0), (0.06, 0), (0.14, 24), (0.27, 26), (0.38, -20), (0.48, -17), (0.57, 5), (0.80, 4), (0.90, 0), (1, 0))
    tilt = keys(p, (0, 0), (0.14, 0), (0.20, 7), (0.30, 6), (0.40, -4), (0.52, 0), (1, 0))
    P.look(rot(1.0 * b * 0.5 - 15 * sniff + 1.6 * twitch, tilt, yaw), 0.5, ears(-4 * sniff, 0, 26 * bell(p, 0.24, 0.035), 26 * max(bell(p, 0.44, 0.03), bell(p, 0.93, 0.03))), dip=(1.5 * b - 5 * sniff, 0, 0))
    P.tail(*wagging(p, 7, 2, lift=(4, 1, 0, 2, 3)))
    planted(P, hands=(-1,))
    lift = held(p, 0.52, 0.60, 0.72, 0.80)
    P.arm(1, paw_at(1, PALM_X - 0.014 * lift, PALM_Y - 0.010 * lift, 0.066 * lift, 62 * lift), curl=30 * lift)


def walk(P, p):
    """A raccoon's roll: the hips and the breast swing over the foot that stands, hand after foot on each side; the head stays level."""
    duty, travel = 0.64, SPEED["Walk"] * 0.8
    hip, rib = math.cos(TAU * (p - 0.32)), math.cos(TAU * (p - 0.57))
    bob = 0.0055 * math.cos(2 * TAU * (p - 0.32))
    yaw0, yaw1 = -5.0 * math.cos(TAU * p), -5.0 * math.cos(TAU * (p - 0.25))
    P.trunk((0.013 * hip, 0, bob - 0.004), rot(math.degrees(2 * bob / 0.33) * 0.9, -4.5 * hip, yaw0), (0, 2.2 * hip - 1.0 * rib, (yaw1 - yaw0) * 0.5), (0, 2.2 * hip - 1.6 * rib, (yaw1 - yaw0) * 0.5))
    nod = math.cos(2 * TAU * (p - 0.10))
    P.look(rot(3 + 2.4 * nod, 1.5 * rib, 1.2 * rib), 0.5, ears(3 + 5 * math.cos(2 * TAU * (p - 0.17)), 2), dip=(9 + 2.6 * nod, 0, 0))
    P.bib(-2 + 4 * math.cos(2 * TAU * (p - 0.20)))
    P.tail(*wagging(p + 0.32, 11, 1, lift=(2, 2, 4, 4, 4)))
    for s, off in ((1, 0.25), (-1, 0.75)):
        y, z, up, toes = stepping((p - off) % 1, duty, travel, 0.042, 34, 58)
        P.arm(s, paw_at(s, s * (PALM_X - 0.014), PALM_Y + 0.010 + y, z, up), blade=(y / 0.14 * 13, 0, 0), curl=toes)
    for s, off in ((1, 0.0), (-1, 0.5)):
        y, z, up, toes = stepping((p - off) % 1, duty, travel, 0.036, 40, 46)
        P.leg(s, foot_at(s, s * (SOLE_X - 0.010), SOLE_Y + 0.030 + y, z, up, 7), toes)


def run(P, p):
    """A bound: he lands on his hands, one just before the other, gathers, pushes off with both feet and flies, long as a ferret."""
    duty, travel = 0.25, SPEED["Run"] * 14 / 30
    c = math.cos(TAU * (p - 0.04))
    fly = math.cos(2 * TAU * (p - 0.43))
    P.trunk((0, 0.012 * c, 0.016 * fly + 0.002), rot(15 * c, 0, 2.0 * math.sin(TAU * p)), (-11 * c, 0, 0), (-9 * c, 0, -1.5 * math.sin(TAU * p)))
    P.look(rot(4 - 4 * math.cos(TAU * (p - 0.16)), 0, 0), 0.55, ears(26 + 14 * math.cos(2 * TAU * (p - 0.50)), 10), dip=(6 - 6 * c, 0, 0))
    P.bib(-9 + 14 * math.cos(TAU * (p - 0.42)))
    P.tail(*wagging(p, 3, 1, lift=(16 + 13 * math.cos(TAU * (p - 0.30)), 6 + 9 * math.cos(TAU * (p - 0.42)), 7 * math.cos(TAU * (p - 0.54)), 7 * math.cos(TAU * (p - 0.66)), 6 * math.cos(TAU * (p - 0.76)))))
    for s, off in ((1, 0.0), (-1, 0.09)):
        y, z, up, toes = stepping((p - off) % 1, duty, travel, 0.085, 48, 86)
        P.arm(s, paw_at(s, s * (PALM_X - 0.022), PALM_Y - 0.008 + y, z, up), blade=(y / 0.14 * 17, 0, 0), curl=toes)
    for s, off in ((1, 0.50), (-1, 0.57)):
        y, z, up, toes = stepping((p - off) % 1, duty, travel, 0.075, 52, 66)
        P.leg(s, foot_at(s, s * (SOLE_X + 0.004), SOLE_Y + 0.004 + y, z, up, 5), toes)


# --------------------------------------------------------------------------- up and down

RUNG = 0.12                                                           # the rungs are this far behind his middle (StorageBotRules.ClimbGrip)


def climb(P, p):
    """Up the rungs, twice round in a take: a hand and the other side's foot reach together, the pack hanging off his back."""
    q = (p * 2) % 1.0
    duty, travel = 0.56, SPEED["Climb"] * 0.4
    side = math.cos(TAU * (q - 0.28))
    heave = math.cos(2 * TAU * (q - 0.25))
    at = V((-0.012 * side, 0.285, 0.262 + 0.006 * heave)) - RUMP
    P.trunk(at, rot(-80, 0, 0) @ rot(0, 0, 5 * side), (4, 0, -4 * side), (5, 0, -6 * side))
    P.look(rot(-34 + 3 * heave, 0, -4 * side), 0.45, ears(12, 6))
    P.bib(46 + 3 * heave)
    P.tail(*[(x, 0, z) for (_, _, z), x in zip(wagging(q, 9), (28, 14, 10, 8, 8))])
    for s, off in ((1, 0.0), (-1, 0.5)):
        y, z, _, _ = stepping((q - off) % 1, duty, travel, 0.030, 0, 0)
        reach = z / 0.030
        P.arm(s, hand_to(s, (s * 0.098, RUNG + 0.016 + z, 0.640 - y), (0, -0.25 - 0.5 * (1 - reach) * (y > 0), 1), (0, -1, -0.15)), blade=(y / 0.12 * 14, 0, 0), pole=V((1.7 * s, 0.5, -0.7)), curl=58 - 48 * reach)
    for s, off in ((-1, 0.04), (1, 0.54)):
        y, z, _, _ = stepping((q - off) % 1, duty, travel, 0.032, 0, 0)
        P.leg(s, foot_at(s, s * 0.084, RUNG + 0.012 + z, 0.118 - y, 14 + 90 * y * (y > 0), 14), 20, pole=V((1.0 * s, -0.7, 0.35)))


def vent_up(P, p):
    """Under the grate: he gathers, shakes his rump as a cat does, springs; his hands take the edge, his feet kick after him into the duct."""
    crouch = held(p, 0.0, 0.17, 0.32, 0.40)
    leap = ease((p - 0.33) / 0.13) * (1 - ease((p - 0.70) / 0.26))
    pull = held(p, 0.56, 0.70, 0.90, 1.0)
    wig = math.sin(TAU * (p - 0.10) / 0.105) * held(p, 0.08, 0.14, 0.27, 0.32)
    P.trunk((0.016 * wig, 0.026 * crouch - 0.05 * leap, -0.108 * crouch + 0.03 * leap), rot(-10 * crouch - 66 * leap, 4 * wig, 4 * wig), (5 * crouch - 6 * leap + 14 * pull, 0, -3 * wig), (-4 * crouch - 6 * leap + 8 * pull, 0, -2 * wig))
    P.look(rot(-38 * crouch - 46 * leap * (1 - 0.5 * pull), 0, 0), 0.45, ears(-6 * crouch + 24 * leap, 8 * leap), dip=(-6 * crouch, 0, 0))
    P.bib(46 * leap)
    P.tail(*[(14 * crouch + x * leap, 0, z * (1 + crouch)) for (_, _, z), x in zip(wagging(p, 6, 3), (-14, 10, 12, 10, 8))])
    up = P.d["chest"]
    for s in (1, -1):
        floor = paw_at(s, s * PALM_X, PALM_Y)
        sh = up @ rig.SHOULDER[s]
        high = hand_to(s, sh + V((0.016 * s, -0.045 - 0.030 * pull, 0.226 - 0.11 * pull)), (0, -0.35, 1 - 0.4 * pull), (0, -1, -0.2 - 0.6 * pull))
        P.arm(s, floor.lerp(high, leap), blade=(-20 * leap, 0, 0), pole=V((0.5 * s, 1, -0.2)), curl=-10 * crouch + 34 * pull)
        hip = P.d["pelvis"] @ rig.HIP[s]
        kick = 0.050 * math.sin(TAU * (p - 0.5) * 4 + (s > 0) * math.pi) * held(p, 0.52, 0.62, 0.84, 0.95)
        down = foot_at(s, s * (SOLE_X + 0.008 * crouch), SOLE_Y + 0.02 * crouch, 0, 0, 6)
        trail = foot_at(s, hip.x * 1.15, hip.y + 0.045 - 0.05 * pull + kick, max(hip.z - 0.325 + 0.13 * pull + kick, 0.0), 62 - 30 * pull, 4)
        P.leg(s, down.lerp(trail, leap), 20 * leap)


def vent_down(P, p):
    """Out of the grate head first, hands out for the floor; he lands on them, his rump comes after, he gives in the knees and looks up."""
    dive = 1 - ease((p - 0.50) / 0.22)
    fall = held(p, 0.22, 0.34, 0.55, 0.63)
    land = held(p, 0.615, 0.72, 0.76, 0.96)
    look = held(p, 0.0, 0.05, 0.14, 0.22)
    done = ease((p - 0.74) / 0.16)
    P.trunk((0, 0.02 * dive, 0.055 * dive - 0.092 * land), rot(44 * dive - 3 * land, 0, 0), (-8 * dive + 9 * land, 0, 0), (-6 * dive + 4 * land, 0, 0))
    P.look(rot(20 * dive - 12 * done * (1 - ease((p - 0.92) / 0.08)), 0, 16 * math.sin(TAU * p / 0.2) * look), 0.5, ears(14 * dive + 16 * fall - 4 * done, 12 * fall), dip=(-8 * dive + 8 * land, 0, 0))
    P.bib(-34 * dive * (1 - 0.6 * fall) + 10 * land)
    P.tail(*[(x * dive + 8 * land, 0, z) for (_, _, z), x in zip(wagging(p, 9, 2), (34, 12, 6, 4, 2))])
    for s in (1, -1):
        floor = paw_at(s, s * PALM_X, PALM_Y)
        sh = P.d["chest"] @ rig.SHOULDER[s]
        air = ease((0.625 - p) / 0.10)
        out = hand_to(s, sh + V((0.006 * s, -0.075 + 0.03 * fall, -0.165)), (0, -1, -0.35), (0, -0.2, -1))
        P.arm(s, floor.lerp(out, air), blade=(-10 * air, 0, 0), curl=-14 * air)
        hip = P.d["pelvis"] @ rig.HIP[s]
        air = ease((0.745 - p) / 0.13)
        trail = foot_at(s, hip.x * 1.3, hip.y + 0.075, hip.z - 0.215, 62, 6)
        P.leg(s, foot_at(s, s * (SOLE_X + 0.010 * land), SOLE_Y, 0, 0, 6).lerp(trail, air), 24 * air)


# --------------------------------------------------------------------------- with the team

def petted(P, p, rub, lean):
    """The head under a hand: pushed up into it and rubbed along it, the ears out of its way."""
    P.look(rot(-15 * lean + 4 * abs(rub), 11 * lean + 13 * rub, 9 * rub), 0.55, ears(24 * lean, 38 * lean), dip=(-10 * lean, 4 * lean + 5 * rub, 0))


def pet(P, p):
    """A pat on the head while he stands: he gives in the knees, leans into the hand, treads with his hands, his tail sweeping."""
    lean = held(p, 0.05, 0.20, 0.78, 0.96)
    rub = math.sin(TAU * (p - 0.14) * 3) * lean
    give = held(p, 0.04, 0.20, 0.80, 1.0)
    P.trunk((0.012 * rub, 0.008 * give, -0.024 * give + 0.002 * wave(p, 6) * lean), rot(-7 * give, 3 * rub, 3 * rub), (2 * give, -2 * rub, 0), (-5 * give, -3 * rub, 0))
    petted(P, p, rub, lean)
    P.tail(*[(7 * lean, 0, z) for _, _, z in wagging(p, 7 + 17 * lean, 4, 0.10)])
    for s in (1, -1):
        tread = max(0.0, math.sin(TAU * (p * 6 + (s > 0) * 0.5))) * lean
        P.arm(s, paw_at(s, s * PALM_X, PALM_Y, 0.016 * tread, 20 * tread), curl=-12 * tread)
        P.leg(s, foot_at(s, s * (SOLE_X + 0.006 * give), SOLE_Y, 0, 0, 5 * give))


SEAT = V((0, 0.012, -0.188))                                          # the rump on the floor
SAT_X, SAT_Y = 0.056, -0.174                                          # his palms before him


def seated(P, b, side=0.0, up=0.0):
    """Sat as a cat does: on his rump, the back sloping, the hands on the floor close before him, the feet flat beside his belly, the tail round his
    right side. (From a player's eyes he is seen from above: a back any flatter reads as lying, hands that hold nothing as falling.) `up`: the breast raised."""
    P.trunk(SEAT + V((0.010 * side, 0, 0)), rot(-49 - 0.5 * b - 2 * up, 2.6 * side, 0), (6 + 0.6 * b, 1.4 * side, 0), (8 - 1.5 * b - 3 * up, 1.0 * side, 0))
    P.bib(14)
    for s in (1, -1):
        P.leg(s, foot_at(s, s * 0.128, -0.004, 0.0, 0, 20), pole=V((0.75 * s, -0.8, 0.9)))


def tail_round(P, tip=0.0):
    P.tail_along((-0.020, 0.300, 0.058), (-0.095, 0.352, 0.044), (-0.185, 0.338, 0.040), (-0.258, 0.270, 0.042 + 0.3 * abs(tip)), (-0.292 - 0.6 * tip, 0.180 + 0.2 * tip, 0.046 + 0.7 * abs(tip)))


def propped(P, s, floor, up=0.0, curl=0.0, reach=0.0):
    """A hand he leans on; `up`: 0 on the floor … 1 drawn up before his breast, held out a little (hanging from its wrist, from above it is a stump);
    `reach`: the shoulder blade let down after the floor as the breast rises (0 … 1)."""
    c = P.d["chest"] @ V((0.068 * s, -0.294, 0.126))
    drawn = hand_to(s, c, (-0.16 * s, -0.90, -0.34), (0, -0.34, -0.94))
    P.arm(s, floor.lerp(drawn, up) if up else floor, blade=(15 - 9 * up + 16 * reach, 0, 0), pole=P.d["chest"].to_3x3() @ V((0.30 * s, 1, 0.1)), curl=curl)


def sit(P, p):
    """Sat down where he was called, waiting for the next word: he breathes, leans from hand to hand, tilts his head, once draws a hand up and sniffs; the
    tail's tip taps. (The game turns his head to the nearest player over this.)"""
    b = wave(p, 3)
    raised = held(p, 0.50, 0.56, 0.69, 0.75)
    sniff = held(p, 0.52, 0.57, 0.64, 0.69)
    side = 0.55 * wave(p, 1, 0.15) * (1 - raised) - 1.1 * raised
    seated(P, b, side, 0.3 * raised)
    P.look(rot(-2 - 6 * sniff + 1.4 * wave(p, 52) * sniff + 0.7 * b, 8 * held(p, 0.12, 0.17, 0.30, 0.35) - 6 * held(p, 0.80, 0.84, 0.92, 0.97), 2 * side), 0.5,
           ears(-4 * sniff, 0, 26 * bell(p, 0.42, 0.018), 26 * max(bell(p, 0.20, 0.016), bell(p, 0.78, 0.016))), dip=(0.8 * b, 0, 0))
    propped(P, 1, paw_at(1, SAT_X, SAT_Y), raised, 20 * raised + 12 * wave(p, 16) * sniff)
    propped(P, -1, paw_at(-1, -SAT_X, SAT_Y))
    tail_round(P, 0.06 * max(0.0, wave(p, 8)) * held(p, 0.24, 0.30, 0.46, 0.52))


def pet_sat(P, p):
    """A pat on the head while he sits: he stretches up into the hand and rubs along it, treading with his hands as a cat does."""
    lean = held(p, 0.05, 0.18, 0.80, 0.97)
    rub = math.sin(TAU * (p - 0.12) * 3) * lean
    seated(P, wave(p, 2), 0.7 * rub, 0.6 * lean)
    petted(P, p, rub, lean)
    for s in (1, -1):
        tread = max(0.0, math.sin(TAU * (p * 6 + (s > 0) * 0.5))) * lean
        propped(P, s, paw_at(s, s * SAT_X, SAT_Y, 0.018 * tread, 22 * tread), curl=-12 * tread, reach=lean)
    tail_round(P, 0.075 * max(0.0, wave(p, 5)) * lean)


def curl(P, p):
    """Asleep: on his belly, curled round to his left, the chin on his hands, the tail over his nose; slow breath, an ear that dreams."""
    b = wave(p, 1)
    P.trunk((-0.050, -0.030, -0.112 + 0.0016 * b), rot(0, 0, 26), (5 - 1.0 * b, 0, 40), (11 + 1.2 * b, 0, 42))
    chest = P.d["chest"]
    neck = chest @ rig.NECK
    P.crane(neck + V((0.055, 0.070, -0.046)), rot(6, 12, 166), ears(14, 16, 0, 16 * bell(p, 0.62, 0.03)))
    chin = P.d["head"] @ rig.FACE
    for s in (1, -1):
        P.arm(s, hand_to(s, (chin.x + 0.030 * s, chin.y - 0.035, 0.046), (0.15, 1, -0.05), (0, 0, -1)), pole=V((0.4, -1, 0.2)), curl=12)
        pel = P.d["pelvis"]
        at = pel @ V((s * 0.118, 0.045, 0.0))
        foot = pel.to_3x3()
        m = rig.placed(BALL[s], (at.x, at.y, BALL[s].z), foot @ rot(0, 0, 10 * s))
        P.leg(s, m, 0, pole=foot @ V((1.0 * s, -1, 0.45)))
    P.tail_along((0.020, 0.330, 0.060), (0.130, 0.370, 0.050), (0.230, 0.340, 0.048), (0.290, 0.260, 0.050), (0.290, 0.170, 0.058))


TAKES = {
    "Idle": (120, True, idle), "Walk": (24, True, walk), "Run": (14, True, run), "Climb": (24, True, climb),
    "VentUp": (27, False, vent_up), "VentDown": (36, False, vent_down), "Pet": (66, False, pet), "PetSat": (66, False, pet_sat),
    "Curl": (90, True, curl), "Sit": (240, True, sit),
}
