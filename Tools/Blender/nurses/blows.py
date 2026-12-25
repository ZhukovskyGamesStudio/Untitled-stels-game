"""The nurses' blows: three with the needle in the right hand — Jab (drawn back at the hip, then driven in from below with the
whole of her behind it), Plunge (the syringe turned over in the fist, raised, brought down), Hook (swung round from the side,
into the neck) — and three with the mallet in the left — Smash (down from over the head), Swing (round from the left), Scoop
(up from the floor). As with the guards (guards/blows.py) a take is played by hand, not by the clock: it is drawn back up to
HIT, the blow lands there, then it comes back (BlowRules.TakeAt in the game reads the same number)."""
from mathutils import Matrix as M, Vector as V

from guards.blows import FRAMES, HIT, at

from .rig import Take, aim

READY_TIME, BACK_TIME = {"needle": .80, "mallet": .60}, .59         # seconds in the game: the drawing back, the blow and the way back


# what a key says: the wheel (across, along the ground), her lean, roll and turn, the springs, the knees, the pelvis's turn;
# the trunk's bends; where she looks; the right hand: the syringe's grip, where the thumb's end of it points (yaw, pitch),
# turned over in the fist, the plunger pressed in, the elbow; the left hand: the mallet the same way, or (free) the wrist,
# where its fingers point and its palm looks, how far it is open
GUARD = dict(wheel=(0, 0), lean=3, roll=0, yaw=0, sink=0, knee=8, hips=(0, 0, 0), shift=(0, 0), spine=(1, 0, 0), chest=(1, 0, 0), eyes=(0, 5, -4),
             grip=(-.24, -.29, 1.22), along=(-60, 74), flip=0, push=0, elbow=(-.45, .85, -.3),
             wrist=(.290, -.120, .960), fingers=(-.05, -.85, -.45), palm=(-.95, 0, -.15), open=(20, 14, 6), lead=(.7, .7, -.2))


def key(base=GUARD, **now):
    return {**base, **now}


ARMED = key(GUARD, knee=14, hips=(0, 0, 10), spine=(2, 0, 3), chest=(2, 0, 6), grip=(-.300, -.170, 1.140), along=(-70, 74),
            mallet=(.310, -.290, 1.130), haft=(10, 62), lead=(.8, .7, -.3))


def strike(points, armed):
    def pose(P, p):
        k = at(points, p)
        P.carriage(k["wheel"], k["lean"], k["roll"], k["yaw"], k["sink"], k["knee"], k["hips"], k["shift"])
        P.trunk(k["spine"], k["chest"])
        P.look(*k["eyes"])
        S = P.d["chest"] if armed else M()                          # (the hand that does not strike keeps its place before her breast)
        P.hold(-1, S @ V(k["grip"]), S.to_3x3() @ aim(*k["along"]), S.to_3x3() @ V(k["elbow"]), k["flip"], k["push"])
        if armed:
            P.hold(1, V(k["mallet"]), aim(*k["haft"]), V(k["lead"]))
        else:
            P.reach(1, V(k["wrist"]), V(k["lead"]), V(k["fingers"]), V(k["palm"]), k["open"])
    return pose


# drawn back past the hip, the free hand out to take hold; then the hip, the shoulder and the wheel go in behind it
DRAWN = key(wheel=(0, .070), lean=1, knee=15, hips=(2, 0, -14), spine=(2, 0, -8), chest=(1, 0, -18), eyes=(0, 6, 8), grip=(-.340, .010, 1.075), along=(6, 48), elbow=(-.5, .85, .1),
            wrist=(.110, -.470, 1.270), fingers=(-.10, -.95, .25), palm=(-.35, -.10, -.93), open=(48, 32, 18), lead=(.9, .2, -.5))
DRIVEN = key(DRAWN, wheel=(0, -.120), lean=11, sink=.010, knee=17, hips=(3, 0, 12), spine=(4, 0, 8), chest=(4, 0, 20), eyes=(0, 6, 4), grip=(-.070, -.910, 1.255), along=(2, 34),
             elbow=(-.75, .3, -.6), wrist=(.370, -.130, 1.010), fingers=(-.1, -.9, -.2), palm=(-.6, 0, -.8), open=(6, 4, 0), lead=(.8, .7, .1))
jab = strike([(0, "ease", GUARD), (.32, "ease", DRAWN), (.46, "line", key(DRAWN, wheel=(0, .082), grip=(-.345, .030, 1.075))), (HIT, "go", DRIVEN),
              (.63, "stop", key(DRIVEN, wheel=(0, -.134), grip=(-.060, -.915, 1.290), along=(2, 38), push=.042)), (.72, "line", key(DRIVEN, wheel=(0, -.128), grip=(-.060, -.915, 1.287), along=(2, 38), push=.042)),
              (1, "ease", GUARD)], False)

# turned over in the fist on its way up, held there a moment too long, then down through the collar
RAISED = key(wheel=(0, .060), lean=-1, knee=6, hips=(-3, 0, -10), spine=(-4, 0, -5), chest=(-6, 0, -14), eyes=(0, 9, 10), grip=(-.295, -.010, 1.835), along=(-190, 26), flip=180,
             elbow=(-.95, -.15, .1), wrist=(.155, -.390, 1.325), fingers=(-.15, -.93, .30), palm=(-.25, -.25, -.93), open=(52, 36, 18), lead=(.9, .2, -.5))
DOWN = key(RAISED, wheel=(0, -.110), lean=13, sink=.014, knee=20, hips=(5, 0, 10), spine=(6, 0, 7), chest=(9, 0, 17), eyes=(0, 12, 2), grip=(-.080, -.870, 1.420), along=(-182, 46),
           elbow=(-.9, .1, -.3), wrist=(.370, -.130, 1.010), fingers=(-.1, -.9, -.2), palm=(-.6, 0, -.8), open=(6, 4, 0), lead=(.8, .7, .1))
LIFTED = key(RAISED, wheel=(0, .030), lean=1, grip=(-.400, -.200, 1.500), along=(-120, 60), flip=80, elbow=(-.8, .45, -.4), wrist=(.225, -.290, 1.160))
plunge = strike([(0, "ease", GUARD), (.16, "go", LIFTED), (.32, "stop", RAISED), (.47, "line", key(RAISED, wheel=(0, .072), grip=(-.295, .010, 1.840), eyes=(0, 9, 14))), (HIT, "go", DOWN),
                 (.62, "stop", key(DOWN, lean=15, grip=(-.065, -.930, 1.230), along=(-182, 40), push=.042)), (.72, "line", key(DOWN, lean=15, grip=(-.065, -.920, 1.240), along=(-182, 41), push=.042)),
                 (1, "ease", key(GUARD, flip=360))], False)          # (on round in the fist, clear of the arm)

# out wide, almost idly, the eyes never leaving; then round, into the side of the neck
WIDE = key(wheel=(-.02, .030), lean=2, roll=-3, knee=12, hips=(0, -3, -20), spine=(1, -2, -10), chest=(1, -2, -20), eyes=(0, 5, -14), grip=(-.560, -.130, 1.340), along=(28, 26),
           elbow=(-.5, .8, .1), wrist=(.200, -.360, 1.120), fingers=(-.45, -.80, .20), palm=(-.40, .10, -.90), open=(40, 28, 14), lead=(.9, .3, -.4))
ROUND = key(WIDE, wheel=(.02, -.090), lean=9, roll=3, sink=.008, knee=16, hips=(2, 2, 12), spine=(2, 2, 10), chest=(3, 2, 20), eyes=(0, 6, 6), grip=(-.110, -.860, 1.420), along=(74, 8),
            elbow=(-.95, .1, .2), wrist=(.380, .020, 1.080), fingers=(.1, -.9, -.2), palm=(-.6, 0, -.8), open=(6, 4, 0), lead=(.8, .7, .1))
hook = strike([(0, "ease", GUARD), (.32, "ease", WIDE), (.46, "line", key(WIDE, grip=(-.575, -.105, 1.345), hips=(0, -3, -22))), (HIT, "go", ROUND),
               (.62, "stop", key(ROUND, chest=(3, 2, 28), grip=(.030, -.850, 1.415), along=(98, 5), push=.042)),
               (.72, "line", key(ROUND, chest=(3, 2, 28), grip=(.020, -.850, 1.415), along=(97, 5), push=.042)), (1, "ease", GUARD)], False)

# on the way back the mallet comes round in front of her, the needle drawn in at the hip until it has passed
BACK = key(ARMED, lean=5, knee=16, mallet=(.280, -.480, 1.180), haft=(8, 40), grip=(-.330, -.020, 1.090))

# (a pitch past 90 degrees is behind her: the mallet goes over the top) over the head, up on her springs, the mallet swung up past her shoulder, clear of the face; then all of it down, the wheel stopping dead under her
OVER = key(ARMED, wheel=(0, .060), lean=-3, knee=4, hips=(-3, 0, 14), spine=(-5, 0, 6), chest=(-8, 0, 14), eyes=(0, 9, -8), mallet=(.240, .010, 1.830), haft=(-8, 146), lead=(.95, -.15, .1),
           grip=(-.290, -.250, 1.200))
SPLIT = key(ARMED, wheel=(0, -.100), lean=12, sink=.012, knee=20, hips=(5, 0, -8), spine=(7, 0, -6), chest=(10, 0, -14), eyes=(0, 13, -4), mallet=(.090, -.820, 1.330), haft=(-2, 24), lead=(.8, .2, -.6),
            grip=(-.320, -.120, 1.110))
UP = key(ARMED, wheel=(0, .035), lean=0, knee=9, hips=(-1, 0, 14), spine=(-1, 0, 6), chest=(-3, 0, 14), mallet=(.480, -.110, 1.480), haft=(-80, 122), lead=(.8, .4, -.5), grip=(-.295, -.210, 1.170))
smash = strike([(0, "ease", ARMED), (.17, "go", UP), (.34, "stop", OVER), (.47, "line", key(OVER, wheel=(0, .075), haft=(-4, 156))), (HIT, "go", SPLIT),
                (.63, "stop", key(SPLIT, lean=15, sink=.015, knee=26, chest=(14, 0, -16), eyes=(0, 18, -4), mallet=(.080, -.840, 1.090), haft=(-2, -18))),
                (.72, "line", key(SPLIT, lean=15, sink=.014, knee=26, chest=(14, 0, -16), eyes=(0, 18, -4), mallet=(.080, -.830, 1.100), haft=(-2, -14))), (.87, "ease", BACK), (1, "ease", ARMED)], True)

# wound round to the left; then across at the height of a head and past it
WOUND = key(ARMED, wheel=(.02, .040), lean=2, roll=3, knee=16, hips=(0, 3, 26), spine=(1, 2, 14), chest=(0, 2, 28), eyes=(0, 6, 6), mallet=(.500, .240, 1.360), haft=(134, 24), lead=(.4, .5, -.8),
            grip=(-.260, -.260, 1.200))
ACROSS = key(ARMED, wheel=(-.01, -.080), lean=9, sink=.008, knee=18, hips=(2, 0, -4), spine=(2, 0, -4), chest=(3, 0, -10), eyes=(0, 7, 0), mallet=(.150, -.620, 1.380), haft=(30, 12), lead=(.95, .3, -.1),
             grip=(-.335, -.150, 1.155))
PAST = key(ACROSS, roll=-3, hips=(2, -2, -20), spine=(2, -2, -12), chest=(3, -2, -26), eyes=(0, 7, -4), mallet=(-.140, -.560, 1.320), haft=(-36, 10), lead=(.9, -.3, -.1), grip=(-.350, -.130, 1.150))
swing = strike([(0, "ease", ARMED), (.32, "ease", WOUND), (.46, "line", key(WOUND, chest=(0, 2, 31))), (HIT, "go", ACROSS), (.65, "stop", PAST), (.73, "line", PAST), (.88, "ease", BACK), (1, "ease", ARMED)], True)

# dropped low behind her, the knees deep; then up under the chin
LOW = key(ARMED, wheel=(0, .050), lean=8, roll=2, sink=.014, knee=30, hips=(6, 3, 20), spine=(5, 2, 10), chest=(6, 3, 20), eyes=(0, 4, 4), mallet=(.420, .190, .990), haft=(24, -72), lead=(.6, .7, .3),
          grip=(-.280, -.240, 1.160))
UNDER = key(ARMED, wheel=(0, -.090), lean=7, knee=14, hips=(-2, 0, -4), spine=(-2, 0, -4), chest=(-2, 0, -8), eyes=(0, 3, 0), mallet=(.090, -.660, 1.230), haft=(-2, 34), lead=(.8, .4, -.5),
            grip=(-.320, -.140, 1.120))
CHIN = key(UNDER, lean=3, knee=4, hips=(-5, 0, -10), spine=(-4, 0, -6), chest=(-8, 0, -14), eyes=(0, 0, -4), mallet=(.070, -.500, 1.600), haft=(-6, 92), lead=(.9, .2, -.3))
DIP = key(LOW, wheel=(0, -.020), hips=(2, 1, 8), chest=(3, 1, 8), mallet=(.290, -.300, .930), haft=(12, -22), lead=(.7, .6, -.1))
scoop = strike([(0, "ease", ARMED), (.32, "ease", LOW), (.45, "line", key(LOW, knee=33, sink=.015, mallet=(.405, .225, .970))), (.505, "go", DIP), (HIT, "line", UNDER), (.64, "stop", CHIN),
                (.71, "line", CHIN), (1, "ease", ARMED)], True)


def _take(pose, tool):
    return Take(FRAMES, False, pose, READY_TIME[tool] + BACK_TIME)


TAKES = {"Jab": _take(jab, "needle"), "Plunge": _take(plunge, "needle"), "Hook": _take(hook, "needle"),
         "Smash": _take(smash, "mallet"), "Swing": _take(swing, "mallet"), "Scoop": _take(scoop, "mallet")}
