"""The machines of the 2026-12 rework: the worker — a little truck with a manipulator arm; the listener — a studio
microphone on a tripod; the polluter — a floor washer gone wrong; the battery on the guard's back.

Concepts: Logs/comfy/robots5/{truck,tripod,polluter,battery}_*.png (ComfyUI, 2026-12-01); the microphone is the user's
reference: a black condenser microphone in a spider shock mount on a pantograph boom, a round pop filter on a gooseneck.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/service_bots.py -- <models_root> [--preview]
Writes <models_root>/Robots/{worker_truck,worker_arm,listener_tripod,robot_polluter,guard_battery}.fbx
(<models_root> = Assets/_Game/Art/Models for the game, a scratch folder while iterating). --preview also writes
<models_root>/Preview/*.fbx: the same models as they stand in the game (the arm at rest and reaching, the tripod with
its legs spread and folded, the battery on a stand-in back) — for review.py sheets only, never for the game.

The game's contracts (keep the numbers equal to the C# they are named after; Unity (x, y, z) = Blender (x, z, -y)):
  worker_truck  Body*, Accent*, AccentWheel0..3 (they roll: RobotAnimator); the bed's floor and the arm's post where
                CargoMotion.BedSpot / Shoulder say; the cab's roof and nose at CargoMotion.CabTop / CabFront.
  worker_arm    modelled straight up from CargoMotion.Shoulder: AccentArmUpper (UpperLength), BodyArmFore (ForeLength)
                on top of it, AccentArmHand at the wrist with BodyArmFingerL/R hanging GripHeight below it.
  listener_tripod  legs straight down under the head (TripodGait.Crown, HingeRadius, LegLength): BodyLeg{n} + AccentFoot{n};
                BodyCrown / AccentColumn (the head); AccentHolder (the swivel at TripodGait.BoomJoint); Body/Accent/Eye
                Boom*, Mic*, Pop* (what swings on it).
  robot_polluter  Body*, Accent*, AccentWheel0/1, Goo* (painted with the puddles' material).
  guard_battery   origin = the middle of its mounting face, the pack reaches back (+Y here): BodyBatteryCase,
                AccentBattery*, EyeBatteryFill (the bar: scaled from its lower edge by BatteryGauge).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import shapes as s  # noqa: E402

R = math.radians

# ---- CargoMotion (Unity) in Blender axes
SHOULDER = (0.0, -0.02, 0.80)
UPPER = FORE = 0.62
BED_FLOOR = 0.36          # BedSpot.y - 2 cm
BED_Y = 0.30              # -BedSpot.z
GRIP = 0.14
CAB_TOP, CAB_FRONT = 0.74, 0.55
REST = (0.0, 0.30, 0.92)

# ---- TripodGait
LEG = 1.0
HINGE_R = 0.05
CROWN_Z = LEG
BOOM_Z = LEG + 0.42


def _part(name, items):
    """shapes.part for a list that may hold lists (grille and bolts return several shapes)."""
    flat = []
    for it in items if isinstance(items, (list, tuple)) else [items]:
        flat += it if isinstance(it, (list, tuple)) else [it]
    return s.part(name, flat)


# =========================================================================== the worker: a little truck
def truck():
    """A knee-high flatbed truck: a boxy cab with a visor and a dark windscreen band, an open bed with low drop sides
    behind it, the arm's post between them, chunky wheels under arched guards, a bumper bar."""
    body, accent = [], []
    # chassis rail under everything, and the floor pan
    body.append(s.rbox((.50, 1.08, .10), (0, .03, .215), r=.02, seg=2))
    # the cab: wider at the belt than at the roof, its face raked back
    body.append(s.loft([(.25, .29, .27, 5.0, 0, -.275), (.50, .30, .275, 5.0, 0, -.275), (.62, .285, .255, 4.5, 0, -.26),
                        (CAB_TOP, .25, .21, 4.0, 0, -.235)], seg=28, round_caps=.03))
    # the roof's visor over the windscreen and the dark glass band round the front
    accent.append(s.rbox((.50, .10, .03), (0, -.485, .705), r=.012, seg=2, rot=(R(-12), 0, 0)))
    accent.append(s.rbox((.47, .03, .14), (0, -.531, .585), r=.012, seg=2, rot=(R(-9), 0, 0)))
    for sx in (-1, 1):
        accent.append(s.rbox((.03, .22, .12), (sx * .283, -.33, .59), r=.01, seg=2))          # side windows
        accent.append(s.rcyl(.035, .03, (sx * .19, -.552, .40), axis="-Y", seg=16, r=.006))  # headlamps (dark: it only sees)
    accent.append(s.rbox((.56, .06, .07), (0, -.565, .27), r=.02, seg=2))                      # bumper
    accent += s.bolts([(-.2, -.598, .27), (.2, -.598, .27)], .014, .01)
    body.append(s.grille((0, -.553, .34), .2, .07, n=3, bar=.008, proud=.008))
    # the bed: a floor, two drop sides, a tailgate, a headboard against the cab; open on top
    body.append(s.rbox((.55, .55, .04), (0, .31, BED_FLOOR - .02), r=.008, seg=1))
    body.append(s.rbox((.40, .50, .10), (0, .31, .295), r=.01, seg=1))                          # the bed's sub-frame on the rail
    for sx in (-1, 1):
        body.append(s.rbox((.028, .53, .16), (sx * .268, .31, BED_FLOOR + .07), r=.008, seg=1))
        accent.append(s.rbox((.012, .50, .03), (sx * .285, .31, BED_FLOOR + .075), r=.004, seg=1))   # the side's rib
    body.append(s.rbox((.57, .028, .145), (0, .577, BED_FLOOR + .0625), r=.008, seg=1))
    body.append(s.rbox((.57, .03, .22), (0, .045, BED_FLOOR + .10), r=.008, seg=1))
    for sx in (-1, 1):
        accent += s.bolts([(sx * .22, .593, BED_FLOOR + .10)], .016, .012, axis="Y")               # tailgate latches
        accent.append(s.rbox((.05, .04, .05), (sx * .2, .575, .225), r=.008, seg=1))                  # tail lamps
    # wheel guards: arches over each wheel
    for sx in (-1, 1):
        for y in (-.33, .38):
            body.append(s.rbox((.10, .34, .05), (sx * .30, y, .285), r=.02, seg=2))
    # the arm's post on the cab's back edge: a turret ring and a stub up to the shoulder
    body.append(s.lathe([(.085, CAB_TOP - .05), (.085, CAB_TOP + .012), (.06, CAB_TOP + .03), (.05, SHOULDER[2] - .03)], seg=20,
                        loc=(0, SHOULDER[1], 0)))
    accent.append(s.rcyl(.092, .018, (0, SHOULDER[1], CAB_TOP + .002), seg=20, r=.004))
    # a beacon stub on the cab roof's front corner (no glow: nothing here senses by it)
    accent.append(s.lathe([(.03, CAB_TOP - .01), (.03, CAB_TOP + .03), (.022, CAB_TOP + .05), (0, CAB_TOP + .055)], seg=14,
                          loc=(.15, -.33, 0)))
    # what it sees with: a camera in the middle of its face, between the headlamps — a barrel with a lip, a lit lens
    accent.append(s.lathe([(.062, 0), (.068, .008), (.068, .034), (.056, .046), (0, .046)], seg=20, axis="-Y", loc=(0, -.535, .45)))
    eye = [s.lathe([(.048, 0), (.048, .004), (.04, .014), (.024, .021), (0, .024)], seg=20, axis="-Y", loc=(0, -.577, .45))]
    objs = [_part("Body", body), _part("Accent", accent), _part("Eye", eye)]
    k = 0
    for y in (-.33, .38):
        for sx in (-1, 1):
            tyre = s.lathe([(.0, -.05), (.115, -.05), (.13, -.03), (.13, .03), (.115, .05), (.0, .05)], seg=20, axis="X",
                           loc=(sx * .30, y, .13))
            hub = s.rcyl(.06, .115, (sx * .30, y, .13), axis="X", seg=12, r=.008)
            objs.append(_part(f"AccentWheel{k}", [tyre, hub]))
            k += 1
    return objs


def _link(length, w0, w1, d0, d1, joint_r, joint_w):
    """An arm's link built up +Z from its joint at the origin: a boxy beam tapering to its end, a joint drum across X."""
    beam = s.loft([(0.0, w0, d0, 4.5), (length * .5, (w0 + w1) / 2, (d0 + d1) / 2, 4.5), (length, w1, d1, 4.5)], seg=16,
                  round_caps=.012)
    drum = s.rcyl(joint_r, joint_w, (0, 0, 0), axis="X", seg=18, r=.008)
    return [beam, drum]


def arm(shoulder=SHOULDER, elbow=None, wrist=None):
    """The manipulator: two beams with drum joints and a gripper of two flat fingers under a wrist block. Bind pose
    (elbow / wrist None): straight up from the shoulder, the gripper hanging at the wrist. Posed (preview): the links
    from joint to joint, the gripper level under the wrist."""
    elbow = elbow or (shoulder[0], shoulder[1], shoulder[2] + UPPER)
    wrist = wrist or (elbow[0], elbow[1], elbow[2] + FORE)

    def pitch(a, b):  # the rotation about X that takes +Z to the direction a -> b (both in the x = 0 plane)
        return -math.atan2(b[1] - a[1], b[2] - a[2])

    up = [s.place(b, shoulder, (pitch(shoulder, elbow), 0, 0)) for b in _link(UPPER, .042, .034, .036, .03, .058, .13)]
    fore = [s.place(b, elbow, (pitch(elbow, wrist), 0, 0)) for b in _link(FORE, .034, .026, .03, .024, .048, .11)]
    # a hydraulic ram along the upper link's back
    ram = s.rcyl(.014, UPPER * .55, (0, .05, UPPER * .42), seg=10, r=.004)
    up.append(s.place(ram, shoulder, (pitch(shoulder, elbow), 0, 0)))
    hand = [s.rbox((.17, .075, .05), (wrist[0], wrist[1], wrist[2] - .02), r=.012, seg=2),
            s.rcyl(.03, .09, wrist, axis="X", seg=14, r=.006)]
    fingers = []
    for sx, name in ((-1, "BodyArmFingerL"), (1, "BodyArmFingerR")):
        plate = s.rbox((.02, .07, GRIP - .02), (wrist[0] + sx * .072, wrist[1], wrist[2] - .02 - (GRIP - .02) / 2), r=.006, seg=1)
        pad = s.rbox((.016, .06, .03), (wrist[0] + sx * .062, wrist[1], wrist[2] - GRIP + .012), r=.005, seg=1)
        fingers.append(_part(name, [plate, pad]))
    return [_part("AccentArmUpper", up), _part("BodyArmFore", fore), _part("AccentArmHand", hand), *fingers]


def _elbow(hand, shoulder=SHOULDER):
    """CargoMotion.ElbowFor in Blender axes (the arm's plane is x = 0; up is +Z, front is -Y)."""
    dy, dz = hand[1] - shoulder[1], hand[2] - shoulder[2]
    m = max(math.hypot(dy, dz), 1e-4)
    a = (UPPER * UPPER - FORE * FORE + m * m) / (2 * m)
    h = math.sqrt(max(0.0, UPPER * UPPER - a * a))
    ay, az = dy / m, dz / m
    sy, sz = -az, ay          # a normal to the reach in the plane
    if sz < 0:
        sy, sz = -sy, -sz
    return (0.0, shoulder[1] + ay * a + sy * h, shoulder[2] + az * a + sz * h)


# =========================================================================== the listener: a microphone on a tripod
def _leg(i, spread=0.0):
    """One telescopic leg hanging from its hinge: an upper tube, a clamp collar, a thinner lower tube, a rubber foot.
    spread: metres its foot stands out from the head's axis (0: straight down, the model's bind pose)."""
    a = R(i * 120.0)
    out = (math.sin(a), -math.cos(a))               # Unity (sin, cos) on (x, z) = Blender (x, -y)
    reach = max(spread - HINGE_R, 0.0)
    tilt = math.asin(min(reach / LEG, 0.98))
    crown = math.sqrt(LEG * LEG - reach * reach)
    hinge = (out[0] * HINGE_R, out[1] * HINGE_R, crown)
    body = [s.rcyl(.026, .50, (0, 0, -.25), seg=12, r=.004), s.rcyl(.019, .52, (0, 0, -.70), seg=10, r=.003),
            s.rbox((.05, .034, .045), (0, 0, -.015), r=.008, seg=1),                    # the yoke at the hinge
            s.rcyl(.036, .06, (0, 0, -.49), seg=12, r=.006),                             # the clamp collar
            s.rbox((.02, .05, .022), (0, -.03, -.49), r=.005, seg=1)]                    # its lever
    foot = [s.lathe([(.0, -LEG), (.038, -LEG), (.044, -LEG + .025), (.026, -LEG + .075), (.0, -LEG + .075)], seg=12)]
    # tilt outwards (about X the foot swings to -Y), then turn about Z to its place round the head
    def pose(bm):
        s.place(bm, rot=(-tilt, 0, 0))
        s.place(bm, rot=(0, 0, a))
        return s.place(bm, hinge)

    return _part(f"BodyLeg{i}", [pose(b) for b in body]), _part(f"AccentFoot{i}", [pose(b) for b in foot]), crown


def tripod(spread=0.0, boom_pitch=0.0):
    """A camera tripod with a studio microphone on it: three telescopic legs on a hub, a centre column with a locking
    collar, a swivel holder, a pantograph boom (two parallel rods, a spring, a counterweight behind) carrying a fat
    condenser microphone in a spider shock mount with a round pop filter in front of it on a gooseneck."""
    objs = []
    crown = CROWN_Z
    for i in range(3):
        leg, foot, crown = _leg(i, spread)
        objs += [leg, foot]
    drop = crown - CROWN_Z                           # the head sinks as the legs spread
    z = lambda v: v + drop                           # noqa: E731

    hub = [s.lathe([(.0, z(CROWN_Z - .06)), (.06, z(CROWN_Z - .06)), (.078, z(CROWN_Z - .035)), (.078, z(CROWN_Z + .02)),
                    (.05, z(CROWN_Z + .045)), (.0, z(CROWN_Z + .045))], seg=20)]
    objs.append(_part("BodyCrown", hub))
    column = [s.rcyl(.019, BOOM_Z - CROWN_Z, (0, 0, z((BOOM_Z + CROWN_Z) / 2)), seg=14, r=.004),
              s.rcyl(.034, .05, (0, 0, z(CROWN_Z + .06)), seg=14, r=.008),                 # the locking collar
              s.rbox((.016, .07, .02), (0, .045, z(CROWN_Z + .06)), r=.005, seg=1)]        # its wing nut
    objs.append(_part("AccentColumn", column))
    holder = [s.rbox((.07, .07, .08), (0, 0, z(BOOM_Z)), r=.014, seg=2),
              s.rcyl(.022, .13, (0, 0, z(BOOM_Z)), axis="X", seg=14, r=.006),               # the tilt pin's knobs
              s.rcyl(.036, .02, (.07, 0, z(BOOM_Z)), axis="X", seg=14, r=.006)]
    objs.append(_part("AccentHolder", holder))

    # ---- what swings on the holder: built with the joint at the origin, front = -Y, then pitched and lifted
    joint = (0, 0, z(BOOM_Z))

    def on(bm):
        s.place(bm, rot=(boom_pitch, 0, 0))
        return s.place(bm, joint)

    tip = (0, -.44, .20)                             # the boom's far end (in front, above)
    tail = (0, .20, -.09)                            # the counterweight's end (behind, below)
    rods = []
    for dz in (-.022, .022):                         # the pantograph: two parallel rods
        rods.append(s.tube([(0, tail[1], tail[2] + dz), (0, tip[1], tip[2] + dz)], .0075, res=2, smooth=False))
    for t in (.0, .5, 1.0):                          # their links
        y = tail[1] + (tip[1] - tail[1]) * (.32 + t * .68)
        zz = tail[2] + (tip[2] - tail[2]) * (.32 + t * .68)
        rods.append(s.rbox((.022, .03, .075), (0, y, zz), r=.006, seg=1))
    rods.append(s.tube([(0, -.02, .0), (0, -.15, .012), (0, -.27, .09)], .011, res=2))       # the balance spring
    rods.append(s.rcyl(.04, .09, tail, axis="Y", seg=16, r=.01))                             # the counterweight
    objs.append(_part("BodyBoomArm", [on(b) for b in rods]))

    # the microphone hangs under the boom's end, a little tilted towards whoever it listens to
    mc = (0, tip[1], tip[2] - .17)                   # its middle
    mic = [s.lathe([(.0, -.105), (.026, -.105), (.031, -.09), (.031, .0), (.0, .0)], seg=20, loc=mc),      # the body
           s.rcyl(.014, .05, (mc[0], mc[1], mc[2] - .125), seg=10, r=.004),                            # the XLR plug
           s.tube([(0, mc[1], mc[2] - .15), (0, mc[1] + .06, mc[2] - .2), (0, -.2, .02), (0, -.02, -.02)], .0055, res=1)]
    objs.append(_part("BodyMic", [on(b) for b in mic]))
    head = [s.lathe([(.031, .0), (.034, .008), (.034, .085), (.026, .105), (.0, .11)], seg=20, loc=mc)]   # the grille head
    for k in range(3):                                # its hoops
        head.append(s.rcyl(.0355, .006, (mc[0], mc[1], mc[2] + .02 + k * .03), seg=20, r=.002))
    objs.append(_part("AccentMicGrille", [on(b) for b in head]))
    objs.append(_part("EyeMicRing", [on(s.rcyl(.0335, .012, (mc[0], mc[1], mc[2] - .012), seg=20, r=.003))]))
    # the spider: two hoops round the body held by a yoke from the boom's end, elastic cords between them
    shock = []
    for dz in (-.07, -.012):
        ring = [(mc[0] + .058 * math.cos(R(a)), mc[1] + .058 * math.sin(R(a)), mc[2] + dz) for a in range(0, 361, 30)]
        shock.append(s.tube(ring, .006, res=1, smooth=False, caps=False))
    for a in range(0, 360, 60):                       # the cords zigzag between the hoops and the body
        c, sn = math.cos(R(a)), math.sin(R(a))
        shock.append(s.tube([(mc[0] + .058 * c, mc[1] + .058 * sn, mc[2] - .07), (mc[0] + .029 * c, mc[1] + .029 * sn, mc[2] - .04),
                             (mc[0] + .058 * c, mc[1] + .058 * sn, mc[2] - .012)], .003, res=1, smooth=False))
    shock.append(s.tube([(0, tip[1], tip[2]), (0, tip[1] + .075, tip[2] - .06), (0, tip[1] + .06, mc[2] - .04)], .008, res=2))
    shock.append(s.rbox((.03, .04, .04), tip, r=.008, seg=1))
    objs.append(_part("AccentMicShock", [on(b) for b in shock]))
    # the pop filter: a hoop with a taut mesh in front of the microphone, on a gooseneck clamped to the boom
    pc = (0, mc[1] - .13, mc[2] + .045)
    hoop = [(pc[0] + .088 * math.cos(R(a)), pc[1], pc[2] + .088 * math.sin(R(a))) for a in range(0, 361, 20)]
    pop = [s.tube(hoop, .007, res=1, smooth=False, caps=False), s.rcyl(.087, .004, pc, axis="Y", seg=24, r=.001)]
    objs.append(_part("BodyPopFilter", [on(b) for b in pop]))
    neck = [s.tube([(0, pc[1], pc[2] - .088), (0, pc[1] - .03, pc[2] - .17), (0, -.34, -.02), (0, -.3, .1)], .0075, res=2),
            s.rbox((.03, .035, .035), (0, -.3, .105), r=.007, seg=1)]
    objs.append(_part("AccentPopNeck", [on(b) for b in neck]))
    return objs


# =========================================================================== the polluter: a floor washer gone wrong
def polluter():
    """A ride-behind floor scrubber left to rot: a boxy tank with a staved-in flank and its lid sprung open, a brush
    deck hanging askew under its nose, a squeegee bar dragging by one arm, a hose bent out of its clip and dripping,
    goo running down its side and off the hose."""
    body, accent, goo = [], [], []
    # the tank: a tall rounded box, narrower at the top; one flank staved in
    tank = s.loft([(.10, .27, .36, 4.5, 0, .03), (.30, .29, .38, 4.5, 0, .03), (.52, .27, .35, 4.0, 0, .03), (.60, .23, .30, 3.5, 0, .04)],
                  seg=28, round_caps=.03)
    tank = s.boolean(tank, s.ball(.22, (.44, .12, .36), seg=20, scale=(1, 1.2, 1)))
    body.append(tank)
    body.append(s.rbox((.50, .70, .06), (0, .03, .09), r=.02, seg=2))                               # the chassis pan
    # the lid sprung open on its back hinge; the filler neck under it
    body.append(s.rbox((.40, .46, .03), (0, .10, .665), r=.012, seg=2, rot=(R(24), 0, R(4))))
    accent.append(s.rcyl(.07, .05, (0, -.08, .605), seg=16, r=.008))
    # the brush deck: a wide round skirt under the nose, hanging lower on one side, bristles under it
    accent.append(s.rcyl(.30, .07, (.015, -.33, .075), seg=28, r=.015, rot=(0, R(5), 0)))
    accent.append(s.rcyl(.26, .05, (.015, -.33, .03), seg=24, r=.004, rot=(0, R(5), 0)))
    body.append(s.rbox((.16, .16, .10), (0, -.33, .15), r=.02, seg=2))                              # the brush motor
    # the control column with a dead screen and the push bar
    body.append(s.rbox((.26, .07, .22), (0, .37, .64), r=.02, seg=2, rot=(R(-18), 0, 0)))
    accent.append(s.rbox((.18, .012, .10), (0, .335, .67), r=.004, seg=1, rot=(R(-18), 0, 0)))
    accent.append(s.tube([(-.1, .385, .62), (-.2, .46, .76), (.2, .46, .76), (.1, .385, .62)], .014, res=2, smooth=False))
    # the squeegee: a curved bar behind the wheels, torn off one arm and dragging
    accent.append(s.tube([(-.34, .40, .035), (-.2, .50, .03), (.05, .53, .05), (.3, .46, .11)], .022, res=2))
    accent.append(s.tube([(-.2, .30, .11), (-.2, .50, .035)], .014, res=1, smooth=False))
    # the hose: out of its clip, looping over the flank and hanging to the floor
    accent.append(s.tube([(.12, .18, .62), (.24, .2, .70), (.36, .16, .58), (.40, .10, .34), (.37, .02, .16), (.34, -.04, .09)], .024, res=2))
    accent.append(s.rbox((.05, .04, .05), (.12, .18, .61), r=.01, seg=1))
    # what leaks: a run down the staved-in flank, a drip off the hose's end, a blob under the lid
    goo.append(s.loft([(.07, .012, .012, 2.0, .34, -.05), (.10, .03, .028, 2.0, .34, -.05), (.115, .022, .02, 2.0, .34, -.045)], seg=10, round_caps=.004))
    goo.append(s.tube([(-.02, -.30, .60), (-.12, -.31, .52), (-.2, -.325, .36), (-.23, -.335, .22)], .018, res=1, radii=[1.4, 1.0, .8, .5]))
    goo.append(s.ball(.045, (-.02, -.26, .60), seg=12, scale=(1.3, 1, .5)))
    goo.append(s.ball(.05, (.1, .0, .625), seg=12, scale=(1.5, 1.2, .35)))
    objs = [_part("Body", body), _part("Accent", accent), _part("Goo", goo)]
    for k, sx in enumerate((-1, 1)):
        tyre = s.lathe([(.0, -.04), (.085, -.04), (.10, -.02), (.10, .02), (.085, .04), (.0, .04)], seg=18, axis="X", loc=(sx * .30, .22, .10))
        objs.append(_part(f"AccentWheel{k}", [tyre, s.rcyl(.045, .09, (sx * .30, .22, .10), axis="X", seg=10, r=.006)]))
    return objs


# =========================================================================== the guard's battery
BAT_W, BAT_H, BAT_T = 0.34, 0.46, 0.08


def battery():
    """A flat traction battery pack half the guard's back in size: a ribbed case in a strap frame, two terminals with a
    fat cable going into the back, and one tall window with a bar that shows the charge. Nothing written on it."""
    case = [s.rbox((BAT_W, BAT_T, BAT_H), (0, BAT_T / 2 - .004, 0), r=.022, seg=3)]
    for sx in (-1, 1):                               # cooling ribs down both flanks
        for k in range(5):
            case.append(s.rbox((.014, BAT_T * .7, .05), (sx * (BAT_W / 2), BAT_T / 2, -.16 + k * .08), r=.004, seg=1))
    case.append(s.rbox((BAT_W * .8, .05, .05), (0, -.015, 0), r=.01, seg=1))                 # the mount into the back
    accent = []
    for dz in (-.185, .185):                         # two straps over the case with their buckles
        accent.append(s.rbox((BAT_W + .012, BAT_T + .008, .034), (0, BAT_T / 2 - .004, dz), r=.008, seg=1))
        accent += s.bolts([(-.135, BAT_T + .0005, dz), (.135, BAT_T + .0005, dz)], .011, .008, axis="Y")
    # the gauge: a raised frame with a dark window; the bar stands in it
    accent.append(s.boolean(s.rbox((.134, .016, .322), (0, BAT_T + .003, 0), r=.006, seg=1),
                            s.rbox((.104, .05, .292), (0, BAT_T + .012, 0), r=.004, seg=1)))
    accent.append(s.rbox((.108, .006, .296), (0, BAT_T - .001, 0), r=.002, seg=1))            # the window's dark back
    for sx in (-1, 1):                               # terminals on the top and the cable down into the back
        accent.append(s.rcyl(.02, .035, (sx * .08, BAT_T / 2, BAT_H / 2 + .012), seg=12, r=.005))
    accent.append(s.tube([(.08, BAT_T / 2, BAT_H / 2 + .02), (.08, BAT_T / 2, BAT_H / 2 + .07), (.05, .0, BAT_H / 2 + .09),
                          (.03, -.04, BAT_H / 2 + .05)], .013, res=2))
    accent.append(s.tube([(-.08, BAT_T / 2, BAT_H / 2 + .02), (-.08, BAT_T / 2, BAT_H / 2 + .07), (-.05, .0, BAT_H / 2 + .09),
                          (-.03, -.04, BAT_H / 2 + .05)], .013, res=2))
    bar = s.rbox((.09, .006, .278), (0, BAT_T + .004, 0), r=.002, seg=1)
    return [_part("BodyBatteryCase", case), _part("AccentBattery", accent), _part("EyeBatteryFill", bar)]


# =========================================================================== build
def export(root, folder, name, objs):
    return s.export_fbx(os.path.join(root, folder, name + ".fbx"), objs)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    root = args[0] if args and not args[0].startswith("--") else os.path.join(os.getcwd(), "Models")
    preview = "--preview" in args
    only = None
    if "--only" in args:
        only = set(args[args.index("--only") + 1].split(","))

    def want(name):
        return only is None or name in only

    if want("worker_truck"):
        s.clear_scene(); export(root, "Robots", "worker_truck", truck())
    if want("worker_arm"):
        s.clear_scene(); export(root, "Robots", "worker_arm", arm())
    if want("listener_tripod"):
        s.clear_scene(); export(root, "Robots", "listener_tripod", tripod())
    if want("robot_polluter"):
        s.clear_scene(); export(root, "Robots", "robot_polluter", polluter())
    if want("guard_battery"):
        s.clear_scene(); export(root, "Robots", "guard_battery", battery())
    if not preview:
        return
    # as they stand in the game (sheets only)
    for name, hand in (("worker_rest", REST), ("worker_reach", (0.0, -0.90, 0.02 + GRIP))):
        s.clear_scene()
        export(root, "Preview", name, truck() + arm(SHOULDER, _elbow(hand), hand))
    s.clear_scene(); export(root, "Preview", "tripod_standing", tripod(spread=0.55))
    s.clear_scene(); export(root, "Preview", "tripod_folded", tripod(spread=0.10))
    s.clear_scene(); export(root, "Preview", "tripod_strike", tripod(spread=0.55, boom_pitch=R(55)))
    s.clear_scene()
    back = _part("Body", [s.rbox((.46, .2, .9), (0, -.1, .0), r=.06, seg=3)])     # a stand-in for the guard's back
    export(root, "Preview", "battery_on_back", [back] + battery())

if __name__ == "__main__":
    main()
