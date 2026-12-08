"""Every robot, device and sensor module of the game, designed from scratch against the shape language (lang.Lang).

A design is a function design(L) -> Parts. It keeps the CONTRACT of the original model (generate_models.py,
robots.py) because the game swaps meshes by name into prefabs built from the original:
  * exactly the original's part names (Body, Accent, Eye, AccentWheel0..3, AccentRotor0..3, AccentHead, AccentLidar,
    AccentLeg{n}Upper/Lower) — a missing part leaves the original mesh showing, an extra one is never shown;
  * the joints: wheels and rotors spin about the centre of their bounds, legs bend at the hip/knee/foot of the
    original, heads turn about the vertical axis through x = y = 0;
  * the sensor mounts (AssetBuilder.BuildSensorRig): the camera-eye module sits in front of the eye point, microphones
    beside it, ground probes on the floor in front — leave room for them.
Coordinates: metres, Blender x right, -y front (Unity +z), z up.
"""
import math

from mathutils import Vector

import shapes as s
from lang import align


class Parts(dict):
    """role -> list of bmeshes; split = {leg role: knee z} for legs cut into Upper/Lower after merging."""

    def __init__(self):
        super().__init__()
        self.split = {}

    def add(self, role, bms):
        self.setdefault(role, []).extend(bms)
        return self

    def eye(self, pair):
        acc, glow = pair
        return self.add("Accent", acc).add("Eye", glow)


def camera(L, at, pitch=0.0):
    """(accent, glow): the camera eye a robot is built with — a housing with a hood and a big glowing lens, seated
    at `at`, looking along -y, tipped down by `pitch` degrees. The same shapes as the old stuck-on sensor module
    (attach_eye), now part of the model itself (the drone, the guard)."""
    import bmesh
    from mathutils import Euler, Vector
    x, y, z = at
    acc = list(L.cyl(.1, .14, (x, y + .02, z), axis="Y")) + list(L.cyl(.115, .05, (x, y - .06, z), axis="Y"))   # housing, hood
    glow = list(L.cyl(.07, .03, (x, y - .075, z), axis="Y"))                                                    # the big lens
    if pitch:
        m = Euler((math.radians(pitch), 0, 0), "XYZ").to_matrix()
        for bm in acc + glow:
            bmesh.ops.rotate(bm, cent=Vector(at), matrix=m, verts=bm.verts)
    return acc, glow


def mx(points):
    """Mirror a list of (x, y, z) across x = 0 and keep both."""
    return list(points) + [(-x, y, z) for x, y, z in points]


# =========================================================================== walkers

GUARD_HIP_X, GUARD_HIP_Z, GUARD_KNEE = 0.22, 0.9, 0.45


def guard(L):
    """Security android, 2 m: a chest wider than the hips, heavy forearms, a helmet with one camera eye, armoured legs.
    Contract: legs AccentLeg0 (x -0.22) / AccentLeg1 (x +0.22) from the hip z 0.9, knee z 0.45, feet forward;
    head centre ~(0, 0, 1.84) with its face at y ~ -0.22 (the camera module mounts at y -0.38)."""
    P = Parts()
    # torso: chest -> waist -> pelvis as one column of lofts
    P.add("Body", L.loft([(1.22, .26, .2, 3.2), (1.42, .36, .24, 3.8, 0, -.02), (1.58, .35, .23, 3.8, 0, -.01),
                          (1.68, .24, .18, 3.0)], round_caps=.04))
    P.add("Body", L.loft([(.86, .21, .16, 3.0), (1.0, .23, .17, 3.2), (1.26, .25, .19, 3.2)], round_caps=.03))
    P.add("Accent", L.loft([(.95, .245, .18, 3.4), (1.03, .245, .18, 3.4)]))                    # belt
    P.add("Accent", L.plate((.4, .06, .24), (0, -.255, 1.44), rot=(math.radians(-10), 0, 0)))    # chest plate
    P.add("Body", L.hull((.42, .2, .46), (0, .25, 1.4)))                                          # back pack
    for sx in (-1, 1):
        sh = (sx * .43, 0, 1.56)
        P.add("Accent", L.plate((.22, .28, .1), (sx * .44, 0, 1.63), rot=(0, sx * math.radians(22), 0)))  # pauldron
        P.add("Accent", L.joint(.085, sh))
        P.add("Body", L.rod(sh, (sx * .47, -.01, 1.2), .07))
        P.add("Accent", L.joint(.07, (sx * .47, -.01, 1.18)))
        P.add("Body", L.loft([(.86, .085, .09, 3.2, sx * .48, -.02), (1.02, .11, .115, 3.6, sx * .48, -.03),
                              (1.17, .09, .095, 3.2, sx * .47, -.01)], round_caps=.025))      # forearm
        P.add("Accent", L.box((.13, .17, .17), (sx * .49, -.03, .78)))                       # fist
    # head: helmet with a brow, the eye in front, a beacon on top
    P.add("Body", L.cyl(.08, .14, (0, 0, 1.7)))                                                # neck
    P.add("Accent", L.loft([(1.7, .17, .15, 3.2), (1.8, .2, .17, 3.6, 0, -.01), (1.92, .19, .16, 3.6),
                            (1.99, .15, .13, 3.0)], round_caps=.04))
    P.add("Accent", L.box((.32, .1, .05), (0, -.15, 1.98), rot=(math.radians(12), 0, 0)))
    P.eye(L.eye(.085 * L.head_scale, (0, -.2, 1.84)))
    P.add("Eye", L.box((.05, .22, .03), (0, 0, 2.0), r=.01))
    for sx, leg in ((-1, "AccentLeg0"), (1, "AccentLeg1")):
        x = sx * GUARD_HIP_X
        P.add(leg, L.ball(.095, (x, 0, GUARD_HIP_Z)))
        P.add(leg, L.loft([(GUARD_KNEE + .02, .085, .09, 3.0, x, 0), (.66, .11, .12, 3.4, x, -.005),
                           (.9, .115, .12, 3.2, x, 0)], round_caps=.02))                      # thigh
        P.add(leg, L.cyl(.075, .19, (x, 0, GUARD_KNEE), axis="X"))                             # knee
        P.add(leg, L.plate((.15, .09, .15), (x, -.07, GUARD_KNEE + .01)))
        P.add(leg, L.loft([(.1, .07, .075, 3.0, x, 0), (.26, .095, .11, 3.4, x, .015),
                           (GUARD_KNEE - .01, .085, .09, 3.0, x, 0)], round_caps=.02))        # shin
        P.add(leg, L.box((.19, .36, .1), (x, -.08, .05), taper=(.85, .7)))                    # boot
    P.split = {"AccentLeg0": GUARD_KNEE, "AccentLeg1": GUARD_KNEE}
    return P


HOUND_LEGS = [(.15, -.35), (-.15, -.35), (.15, .35), (-.15, .35)]
HOUND_HIP, HOUND_KNEE = .6, .3


def hound(L):
    """Sniffer dog, 1.1 m at the head: deep chest, tucked waist, a long snout ending in the glowing nose vents.
    Contract: legs AccentLeg0..3 at (±0.15, ∓0.35) from the hip z 0.6, knee z 0.3; nose module at (0, -1.02, 0.75)."""
    P = Parts()
    P.add("Body", L.loft([(.42, .16, .17, 2.6, 0, .02), (.12, .2, .2, 2.8, 0, .03), (-.2, .19, .2, 2.8, 0, .02),
                          (-.42, .15, .16, 2.6, 0, .01)], axis="-Y", loc=(0, 0, .82), round_caps=.06))     # chest -> hips
    P.add("Accent", L.plate((.3, .5, .05), (0, -.05, 1.03)))                                         # spine plate
    P.add("Body", L.rod((0, -.38, .9), (0, -.6, 1.02), .09))                                         # neck
    P.add("Accent", L.loft([(0, .12, .13, 3.0), (.16, .12, .12, 3.0), (.28, .08, .07, 2.6)], axis="-Y",
                           loc=(0, -.62, 1.0), round_caps=.03))                                       # skull
    P.add("Accent", L.loft([(0, .07, .06, 2.6), (.24, .045, .04, 2.4)], axis="-Y", loc=(0, -.86, .92)))  # snout
    P.add("Eye", L.box((.07, .03, .025), (0, -1.11, .92), r=.008))
    P.add("Eye", L.box((.03, .02, .02), (-.05, -.72, 1.06), r=.006) + L.box((.03, .02, .02), (.05, -.72, 1.06), r=.006))
    for sx in (-1, 1):
        P.add("Accent", L.box((.03, .1, .14), (sx * .09, -.6, 1.15), rot=(math.radians(-20), 0, sx * .2)))  # ears
    P.add("Body", L.rod((0, .42, .9), (0, .62, 1.12), .03))                                          # tail antenna
    P.add("Eye", L.ball(.03, (0, .63, 1.13)))
    for i, (x, y) in enumerate(HOUND_LEGS):
        P.add("Body", L.ball(.1, (x * .9, y, .68)))                                                       # hip socket
        leg = f"AccentLeg{i}"
        front = y < 0
        P.add(leg, L.ball(.075, (x, y, HOUND_HIP)))
        P.add(leg, L.loft([(HOUND_KNEE, .05, .055, 3.0, x, y), (.48, .07, .085, 3.2, x, y + (.0 if front else .02)),
                           (HOUND_HIP + .04, .075, .09, 3.0, x, y)], round_caps=.02))
        P.add(leg, L.joint(.05, (x, y, HOUND_KNEE)))
        P.add(leg, L.rod((x, y, HOUND_KNEE), (x, y, .05), .04))
        P.add(leg, L.box((.09, .14, .05), (x, y - .03, .025), taper=(.8, .7)))                    # paw
    P.split = {f"AccentLeg{i}": HOUND_KNEE for i in range(4)}
    return P


SPIDER_ANGLES = (52, 18, -14, -46)


def spider_leg(i):
    """Hip, knee and foot of leg i (the original's layout: 0-3 right side front to back, 4-7 left)."""
    side = 1 if i < 4 else -1
    a = math.radians(SPIDER_ANGLES[i % 4])
    d = Vector((side * math.cos(a), -math.sin(a), 0))
    c = Vector((0, -.02, 0))
    return c + d * .1 + Vector((0, 0, .16)), c + d * .36 + Vector((0, 0, .34)), c + d * .62 + Vector((0, 0, .02)), d


def spider(L):
    """Wall crawler: a flat armoured thorax and a bulbous abdomen hugging the surface, eight legs with high knees,
    a cluster of eyes in front. Contract: the original's hips/knees/feet (spider_leg), up = away from the wall."""
    P = Parts()
    P.add("Body", L.loft([(0, .14, .11, 2.6), (.16, .17, .13, 2.8), (.3, .12, .09, 2.6)], axis="-Y", loc=(0, .12, .16),
                         round_caps=.04))                                                          # thorax
    P.add("Body", L.loft([(0, .16, .15, 2.4), (.2, .2, .2, 2.2), (.38, .12, .13, 2.2)], axis="Y", loc=(0, .06, .2),
                         round_caps=.06))                                                          # abdomen
    P.add("Accent", L.plate((.2, .26, .04), (0, -.04, .28)))
    P.add("Accent", L.loft([(0, .1, .09, 2.6), (.08, .09, .08, 2.6)], axis="-Y", loc=(0, -.16, .17), round_caps=.02))  # head
    for dx, dz, r in ((-.045, .04, .03), (.045, .04, .03), (-.085, 0, .022), (.085, 0, .022), (0, -.02, .02)):
        P.add("Eye", L.ball(r, (dx, -.255, .17 + dz)))
    for i in range(8):
        hip, knee, foot, d = spider_leg(i)
        P.add(f"AccentLeg{i}Upper", L.rod(hip, knee, .028) + L.ball(.04, knee))
        P.add(f"AccentLeg{i}Lower", L.rod(knee + (foot - knee) * .02, foot, .022)
              + L.lathe([(0, 0), (.03, .02), (.02, .06), (0, .07)], loc=foot - Vector((0, 0, .02))))
    return P


# =========================================================================== wheeled and tracked

def wheels(P, L, centres, radius, width):
    for i, c in enumerate(centres):
        P.add(f"AccentWheel{i}", L.wheel(c, radius, width))


def listener(L):
    """Blind listener, 1.2 m: a low rover with fenders over four big wheels, a telescopic mast carrying two parabolic
    ear dishes (glowing receivers) and a grilled front microphone. Contract: wheels r 0.22, width 0.12 at
    (±0.43, ∓0.3, 0.22); the mast top ~1.2, microphones mount at (±0.41, 0.1, 1.25)."""
    P = Parts()
    wheels(P, L, [(-.43, -.3, .22), (.43, -.3, .22), (-.43, .3, .22), (.43, .3, .22)], .22, .12)
    P.add("Body", L.hull((.66, .96, .3), (0, 0, .44), taper=(.9, .92)))
    for x, y in ((-.43, -.3), (.43, -.3), (-.43, .3), (.43, .3)):
        P.add("Accent", L.rod((x * .5, y, .22), (x, y, .22), .045))                                   # axles
        P.add("Body", L.box((.12, .14, .16), (x * .66, y, .3)))                                        # axle boxes
    for sx in (-1, 1):
        for sy in (-1, 1):
            P.add("Body", L.loft([(0, .08, .17, 2.8), (.12, .08, .16, 2.8)], axis="X",
                                 loc=(sx * .34, sy * .3, .4), round_caps=.02))                         # fender
    P.add("Accent", L.box((.5, .3, .08), (0, .12, .62)))
    P.add("Body", L.cyl(.09, .26, (0, .12, .76)))                                                     # mast sleeve
    P.add("Accent", L.cyl(.055, .36, (0, .12, 1.0)))                                                  # mast
    P.add("Accent", L.rod((-.32, .12, 1.18), (.32, .12, 1.18), .035))                                 # yoke
    for sx in (-1, 1):
        x = sx * .33
        P.add("Body", L.lathe([(0, 0), (.08, .005), (.19, .05), (.25, .11), (.24, .12), (.18, .07), (.07, .03), (0, .03)],
                              axis="X" if sx > 0 else "-X", loc=(x, .12, 1.18)))                     # dish shell
        P.add("Eye", L.lathe([(.035, 0), (.035, .08), (.05, .1), (0, .12)], axis="X" if sx > 0 else "-X",
                             loc=(x, .12, 1.18)))                                                    # receiver horn
    P.add("Accent", L.box((.3, .08, .14), (0, -.5, .5)))
    P.add("Eye", L.ball(.06, (0, -.56, .5)))
    for k in range(3):
        P.add("Accent", L.box((.22, .02, .012), (0, -.545, .46 + k * .04), r=.004))
    return P


# --------------------------------------------------------------------------- the worker and its lift
# The worker carries loot on a fork tray that two booms swing from its dock on top of the mast (at rest) forward and
# down to the floor (CargoMotion, Tools/Blender/worker_lift.py). The body is laid out around that motion, so every
# style keeps the same plan and changes the forms:
#   deck    the drive base: z < 0.34, |x| <= 0.35 in front of y = -0.1 (the booms swing past at |x| 0.37..0.43)
#   pod     the sensor head in front, |x| <= 0.25, y -0.42..-0.06, z <= 0.7: the camera module seats on its face at
#           z 0.5 (SensorRig), the booms' shoulders (WORKER_HINGE) sit on its flanks
#   mast    at the back, y >= 0.07 (it may be wider than the deck: nothing swings behind the hinge), z <= ~1.36
#   dock    what the tray rests on: under the tray's resting place keep below worker_clear_z(y)
#   beacon  on the mast's cap; keep (+-0.17, 0.25) on the cap free (a place for the microphones)
# Nothing else may enter the space above the pod and in front of the mast: the tray and the loot pass there.
WORKER_WHEELS = [(.31, .25, .12), (-.31, .25, .12), (.31, -.25, .12), (-.31, -.25, .12)]
WORKER_HINGE = (-.15, .562)                  # (y, z) of the booms' hinge (CargoMotion.Hinge)
LIFT_ARM_X, LIFT_PIN, LIFT_TRAY_W, LIFT_TRAY_D = .40, 1.405, .70, .40


def worker_clear_z(y, margin=.02):
    """The highest z the body may reach at y under the tray's resting place: the arc the tray's back edge sweeps."""
    return .547 + math.sqrt(max(0.0, .843 ** 2 - (y - .05) ** 2)) - margin


def worker_deck(L, P):
    P.add("Body", L.hull((.5, .74, .16), (0, 0, .21)))
    P.add("Body", L.box((.7, .8, .07), (0, 0, .29)))                                                  # deck over the wheels
    for x, y, _ in WORKER_WHEELS:
        P.add("Accent", L.cyl(.035, .12, (x * .78, y, .12), axis="X"))                                # axles
    for y in (-.41, .41):
        P.add("Accent", L.box((.7, .07, .11), (0, y, .21)))                                           # rubber bumpers


def worker_shoulders(L, P, inner=.225, r=.085, role="Accent", cap="Body"):
    """The booms' shoulder drums from the pod's flank (|x| = inner, keep it inside the pod) out to |x| 0.305, where the
    booms' axles go in, with a cap."""
    hy, hz = WORKER_HINGE
    for sx in (-1, 1):
        P.add(role, L.cyl(r, .305 - inner, (sx * (inner + .305) / 2, hy, hz), axis="X"))
        P.add(cap, L.cyl(r * .6, .02, (sx * .31, hy, hz), axis="X"))


def worker_pod(L, P):
    P.add("Body", L.hull((.48, .34, .32), (0, -.23, .47), taper=(.94, .92)))
    P.add("Accent", L.box((.42, .03, .2), (0, -.405, .47)))                                           # dark face
    P.add("Eye", L.box((.08, .02, .035), (-.15, -.425, .385)) + L.box((.08, .02, .035), (.15, -.425, .385)))  # headlights
    P.add("Body", L.box((.4, .2, .12), (0, 0, .37)))                                                  # fairing to the mast
    worker_shoulders(L, P)


def worker_mast(L, P):
    P.add("Body", L.hull((.6, .32, .48), (0, .23, .54)))                                              # battery block
    P.add("Body", L.hull((.44, .26, .54), (0, .2, 1.04), taper=(.94, 1.0)))                           # electronics tower
    P.add("Accent", L.box((.62, .34, .05), (0, .23, .78)))                                            # band
    P.add("Body", L.box((.48, .3, .05), (0, .2, 1.315)))                                              # cap
    worker_chain(L, P, (0, .06), .43, 1.27)


def worker_chain(L, P, xy, z0, z1, w=.1, role="Accent"):
    """A cable chain up the mast's front: links with gaps between them."""
    n = max(3, int((z1 - z0) / .115))
    step = (z1 - z0) / n
    for k in range(n):
        P.add(role, [s.rbox((w, .035, step * .8), (xy[0], xy[1], z0 + (k + .5) * step), r=0 if L.flat else .005,
                            seg=1)])


def worker_dock(L, P):
    z = worker_clear_z(-.08) - .02
    P.add("Accent", L.box((.4, .2, .04), (0, .02, z)))
    for sx in (-1, 1):
        P.add("Accent", L.box((.04, .16, .12), (sx * .17, .04, z - .07)))
    P.add("Accent", L.box((.12, .24, .12), (0, .12, z - .06)))                                        # spine into the mast
    worker_cradle(L, P)


def worker_cradle(L, P, role="Accent"):
    """Two posts behind the tray with pads its backrest docks against at rest (the tray only ever swings forward)."""
    dy = getattr(L, "voxel", 0.0) * .6   # cubes grow a part by up to half a cube: keep the pads off the tray
    for sx in (-1, 1):
        P.add(role, L.box((.045, .045, .22), (sx * .2, .0875 + dy, 1.37)))
        P.add(role, L.box((.07, .03, .07), (sx * .2, .072 + dy, 1.45)))


def worker_beacon(L, P, loc=(0, .26, 1.34)):
    x, y, z = loc
    P.add("Accent", L.cyl(.075, .035, (x, y, z + .015)))
    P.add("Eye", L.cyl(.055, .075, (x, y, z + .07), radius2=.045))


def warehouse_icon(w=.17, bar=.02, proud=.008):
    """The loot hauler's pictogram (a box standing on a pallet), centred on the origin in the x-z plane, facing -y,
    `proud` deep: the box as an outline with a tape line down its top half, the pallet a deck board on three feet.
    w is its width; it is w * 0.9 tall. Returns bmeshes."""
    k = w / .17
    out = []

    def bx(u, v, du, dv):
        out.append(s.rbox((du * k, proud, dv * k), (u * k, -proud / 2, v * k), r=min(.003, bar * .2), seg=1))
    b = bar / k
    # the box: an outline .12 x .085, its tape line
    bx(0, .062, .12, b)
    bx(0, -.012, .12, b)
    for su in (-1, 1):
        bx(su * (.06 - b / 2), .025, b, .085)
    bx(0, .04, b * .8, .044)
    # the pallet: a deck board wider than the box, three feet under it
    bx(0, -.04, .17, b * 1.1)
    for u in (-.07, 0, .07):
        bx(u, -.062, .03, .024)
    return out


def worker_plaque(L, P, loc=(0, -.445, .25), w=.24, h=.15, tilt=32, plate="Accent", icon="Eye", frame=None,
                  frame_role=None):
    """The worker's warehouse plaque — players read it as the loot hauler: a plate on the front of the deck like a
    number plate, tipped back by `tilt` degrees towards the camera above, the pictogram glowing on it (Eye). loc is the
    plate's back face centre. Why there: the pod's face carries the camera module (0, -0.48, 0.5), the tray at rest
    hides the mast and the pod's top from above; in front of the deck the lift never comes lower than z 1.18 above
    y -0.5 (it lands at y -0.6 and beyond) and the ground probes stand at x +-0.34. frame(w, h, d) -> extra pieces in
    the plate's frame (a style's rim, in frame_role or the plate's)."""
    rot = (math.radians(-tilt), 0, 0)
    d = .022
    pieces = [s.rbox((w, d, h), (0, -d / 2, 0), r=0 if L.flat else .006, seg=1)]
    rim = frame(w, h, d) if frame else []
    glyph = warehouse_icon(min(w * .72, h * 1.0), bar=max(.016, h * .12), proud=.008)
    for bm in glyph:
        bmesh_shift(bm, (0, -d, 0))
    for bm in pieces + glyph + rim:
        s.place(bm, loc, rot)
    P.add(plate, pieces).add(icon, glyph)
    if rim:
        P.add(frame_role or plate, rim)


def bmesh_shift(bm, v):
    for vert in bm.verts:
        vert.co += Vector(v)
    return bm


def worker(L, deck=worker_deck, pod=worker_pod, mast=worker_mast, dock=worker_dock, beacon=worker_beacon, wheel=None,
           extra=None):
    """Warehouse runner, 1.4 m: a drive deck on four small wheels with bumpers, a sensor pod in front carrying the
    booms' shoulders, a mast at the back with a cable chain, the tray's dock and a beacon on its cap (the booms and
    the fork tray are worker_lift). Contract: wheels r 0.12, width 0.1 at (+-0.31, +-0.25, 0.12) - 0: (+,+), 1: (-,+),
    2: (+,-), 3: (-,-); the camera seats on the pod's face at (0, -0.4, 0.5). A style passes its own pieces."""
    P = Parts()
    for i, c in enumerate(WORKER_WHEELS):
        P.add(f"AccentWheel{i}", (wheel or L.wheel)(c, .12, .1))
    for piece in (deck, pod, mast, dock, beacon, extra):
        if piece:
            piece(L, P)
    return P


def worker_lift(L, boom=None, tray=None):
    """The worker's lift in this style (the game swaps it onto Robots/worker_lift by mesh name): AccentLiftArm - both
    booms with their knuckles and the axles into the shoulder drums; BodyLiftTray - the fork tray. The numbers are
    CargoMotion's: hinge (0, -0.15, 0.562), pin (0, -0.15, 1.405) at rest, the tray's bottom 0.015 under the pin, the
    loot's seat 0.023 over it (the tines' tops); the booms at x +-0.4."""
    P = Parts()
    (boom or lift_booms)(L, P)
    (tray or lift_tray)(L, P)
    return P


def lift_booms(L, P, radius=.034):
    hy, hz = WORKER_HINGE
    for sx in (-1, 1):
        x = sx * LIFT_ARM_X
        P.add("AccentLiftArm", L.rod((x, hy, hz + .03), (x, hy, LIFT_PIN - .02), radius))
        P.add("AccentLiftArm", L.cyl(.056, .06, (x, hy, hz), axis="X"))                                # shoulder knuckle
        P.add("AccentLiftArm", L.cyl(.026, .12, (sx * .345, hy, hz), axis="X"))                        # axle into the drum
        P.add("AccentLiftArm", L.cyl(.025, .05, (x, hy, LIFT_PIN), axis="X"))                          # end knuckle
        P.add("AccentLiftArm", L.box((.05, .04, .18), (x, hy + .045, hz + .14)))                       # gusset


def lift_tray(L, P):
    hy, pin = WORKER_HINGE[0], LIFT_PIN
    bottom, seat = pin - .015, pin + .023
    w, d = LIFT_TRAY_W, LIFT_TRAY_D
    back = hy + d / 2
    T = "BodyLiftTray"

    def bx(size, loc, r=.006, taper=(1.0, 1.0)):  # thin plates: one chamfer (the style's roundness would cost thousands)
        return [s.rbox(size, loc, r=0.0 if L.flat else r, seg=1, taper=taper)]
    P.add(T, bx((w - .04, d - .04, .022), (0, hy + .02, bottom + .011)))                                 # deck
    P.add(T, bx((w - .04, .07, .018), (0, hy - d / 2 + .04, bottom + .009), r=.005, taper=(1.0, .45)))  # front lip
    for sx in (-1, 1):
        P.add(T, bx((.12, d + .03, seat - bottom), (sx * .17, hy - .02, (seat + bottom) / 2), r=.01, taper=(.86, 1.0)))  # tines
        P.add(T, bx((.025, d - .03, .045), (sx * (w / 2 - .0125), hy + .005, bottom + .0225), r=.008))  # side rails
        P.add(T, L.cyl(.025, .05, (sx * (w / 2 + .02), hy, pin), axis="X", seg=12))                    # pin bosses
    y = back - .0125
    P.add(T, bx((w, .04, .03), (0, y - .005, bottom + .015)))                                            # backrest sill
    P.add(T, bx((w - .08, .019, .1), (0, y, bottom + .065)))                                             # backrest plate
    P.add(T, L.cyl(.016, w, (0, y, bottom + .12), axis="X", seg=10))                                     # its rolled top


def sweeper(L):
    """Floor cleaner, 0.75 m: a domed puck on three small wheels, side brushes on the floor in front, the lidar
    puck spinning under its belly. Contract: wheels r 0.08, width 0.06 at (-0.28, 0.18), (0.28, 0.18), (0, -0.3),
    z 0.08; AccentLidar centred on x = y = 0 at z 0.22 (it turns about the vertical axis)."""
    P = Parts()
    wheels(P, L, [(-.28, .18, .08), (.28, .18, .08), (0, -.3, .08)], .08, .06)
    for x, y in ((-.28, .18), (.28, .18), (0, -.3)):
        P.add("Accent", L.box((.14, .12, .18), (x, y, .26)))                                            # wheel housings
        for sx in (-1, 1):
            P.add("Accent", L.box((.03, .06, .12), (x + sx * .045, y, .13), r=.008))                    # forks
    P.add("Body", L.loft([(.32, .37, .37, 2.0), (.46, .39, .39, 2.0), (.56, .34, .34, 2.0), (.66, .22, .22, 2.0),
                          (.72, .0, .0)], seg=L.rings(32)))                                            # dome
    P.add("Accent", L.loft([(.42, .395, .395, 2.0), (.48, .395, .395, 2.0)], seg=L.rings(32)))       # bumper ring
    P.add("Accent", L.cyl(.05, .14, (0, 0, .3)))
    P.add("AccentLidar", L.cyl(.12, .07, (0, 0, .22)) + L.box((.06, .06, .04), (0, -.12, .22)))
    for sx in (-1, 1):
        c = (sx * .27, -.25, .015)
        P.add("Accent", L.cyl(.13, .02, c))
        for k in range(6):
            a = k / 6 * math.tau
            P.add("Accent", L.box((.02, .14, .012), (c[0] + math.cos(a) * .07, c[1] + math.sin(a) * .07, .028),
                                  rot=(0, 0, a + math.pi / 2), r=.004))
        P.add("Accent", L.rod((sx * .27, -.25, .02), (sx * .27, -.25, .36), .015))
    P.add("Eye", L.box((.26, .03, .05), (0, -.385, .5), r=.012))
    P.add("Eye", L.ball(.03, (0, -.15, .22)))
    P.add("Eye", L.ball(.035, (0, 0, .72)))
    return P


def thumper(L):
    """Seismic thumper: a heavy tracked base, a hunched hull with a hydraulic stamp frame in front pressing two
    sensor pads onto the floor. Contract: tracks (Accent) at x ±0.56, 1.4 long, 0.56 high; the pads (Eye) on the
    floor at (±0.3, -0.85); ground probes mount at (±0.53, -0.8, 0)."""
    P = Parts()
    for sx in (-1, 1):
        P.add("Accent", L.track((.24, 1.36, .54), (sx * .56, 0, .28)))
    P.add("Body", L.hull((.92, 1.1, .5), (0, .02, .72), taper=(.9, .86)))
    P.add("Body", L.hull((.62, .62, .34), (0, .14, 1.12), taper=(.82, .85)))
    P.add("Accent", L.plate((.5, .06, .3), (0, -.5, .8), rot=(math.radians(-15), 0, 0)))
    P.add("Accent", L.box((.8, .2, .1), (0, .5, 1.0)))                                              # exhaust rack
    for sx in (-1, 1):
        P.add("Accent", L.cyl(.05, .3, (sx * .3, .52, 1.17)))
    for sx in (-1, 1):
        x = sx * .3
        P.add("Body", L.rod((x, -.42, .7), (x, -.8, .55), .06))                                       # arm
        P.add("Accent", L.rod((x, -.82, .58), (x, -.85, .1), .05, kind="piston"))                  # stamp piston
        P.add("Eye", L.cyl(.18, .04, (x, -.85, .02)))
        P.add("Accent", L.cyl(.13, .06, (x, -.85, .07)))
    P.add("Body", L.rod((-.3, -.82, .55), (.3, -.82, .55), .05))
    P.add("Eye", L.box((.3, .03, .06), (0, -.47, .98), r=.012))
    return P


# =========================================================================== tall

def sorter(L):
    """Colour sorter, 1.45 m: a weighted base, a slender column with a cable, a big round scanner face (iris rings
    around a coloured lens). Contract: base disc (Accent) r 0.3; the lens (Eye) at (0, -0.2, 1.25)."""
    P = Parts()
    P.add("Accent", L.lathe([(0, 0), (.3, 0), (.3, .04), (.24, .09), (0, .09)]))
    P.add("Body", L.loft([(.08, .12, .1, 2.6), (.6, .08, .07, 2.4), (1.0, .07, .06, 2.4)]))
    P.add("Body", L.hull((.26, .2, .22), (0, 0, 1.0)))
    P.add("Body", L.lathe([(0, 0), (.23, 0), (.25, .05), (.25, .16), (.2, .2), (0, .2)], axis="-Y", loc=(0, .12, 1.25)))
    P.add("Accent", L.lathe([(.25, 0), (.27, .02), (.26, .05), (.21, .05), (0, .05)], axis="-Y", loc=(0, -.08, 1.25)))
    P.add("Eye", L.lathe([(.2, 0), (.2, .01), (.1, .03), (0, .035)], axis="-Y", loc=(0, -.11, 1.25)))
    P.add("Accent", [s.tube([(.06, .1, .1), (.12, .12, .5), (.08, .1, .95)], .015, res=1)])          # cable
    return P


def hunter(L):
    """The hunter, 2.3 m, arrives after alarms: it glides — a hunched armoured torso on a tapering spine over a
    thruster ring, long arms with blades held forward, a long head with a wide visor. No legs: the prefab has no
    walking parts, so it hovers. Contract: eye point (0, -0.3, 1.9)."""
    P = Parts()
    P.add("Body", L.loft([(1.25, .2, .15, 3.0, 0, .02), (1.5, .32, .22, 3.4, 0, -.02), (1.78, .38, .24, 3.6, 0, -.04),
                          (1.92, .28, .2, 3.0, 0, -.02)], round_caps=.05))                       # chest
    P.add("Body", L.loft([(.3, .06, .06, 2.4), (.8, .1, .09, 2.6, 0, .02), (1.3, .17, .13, 2.8, 0, .02)]))  # spine
    P.add("Accent", L.lathe([(0, 0), (.24, .02), (.3, .08), (.26, .14), (.1, .18), (0, .18)], loc=(0, 0, .2)))  # thruster
    P.add("Eye", L.loft([(.17, .25, .25, 2.0), (.2, .2, .2, 2.0)]))
    for k in range(3):
        P.add("Accent", L.box((.08, .3, .04), (0, .1 + k * .02, 1.4 - k * .14), rot=(math.radians(20), 0, 0)))  # vertebrae
    for sx in (-1, 1):
        sh = (sx * .42, -.02, 1.78)
        P.add("Accent", L.plate((.24, .32, .1), (sx * .43, -.02, 1.86), rot=(0, sx * math.radians(25), 0)))
        P.add("Accent", L.joint(.08, sh))
        P.add("Body", L.rod(sh, (sx * .5, -.12, 1.32), .06))
        P.add("Accent", L.joint(.065, (sx * .5, -.12, 1.32)))
        P.add("Body", L.rod((sx * .5, -.12, 1.32), (sx * .44, -.5, 1.02), .055))
        P.add("Accent", L.box((.13, .16, .14), (sx * .44, -.5, 1.02)))                             # wrist
        P.add("Accent", L.box((.05, .5, .1), (sx * .44, -.76, .94), rot=(math.radians(-20), 0, 0)))  # blade
        P.add("Eye", L.box((.015, .42, .02), (sx * .41, -.78, .92), rot=(math.radians(-20), 0, 0), r=.004))
    P.add("Body", L.cyl(.07, .14, (0, -.08, 1.98)))
    P.add("Accent", L.loft([(0, .14, .11, 3.0), (.22, .15, .1, 3.2), (.4, .08, .06, 2.6)], axis="-Y", loc=(0, .06, 2.06),
                           round_caps=.03))                                                        # long head
    P.add("Eye", L.box((.3, .04, .05), (0, -.22, 2.04), r=.012))
    P.add("Accent", L.box((.04, .2, .12), (0, .02, 2.2), rot=(math.radians(25), 0, 0)))            # crest
    return P


# =========================================================================== devices

def drone(L):
    """Quadcopter, 0.9 m across, hovering at head height: a streamlined body, four arms to ducted rotors, a camera
    gimbal under the nose. Contract: rotors AccentRotor0..3 at (+.42,+.42), (-.42,+.42), (+.42,-.42), (-.42,-.42),
    z ~0.065, span 0.36; body within z ±0.09; eye point (0, -0.25, -0.1)."""
    P = Parts()
    rot = [(.42, .42), (-.42, .42), (.42, -.42), (-.42, -.42)]
    P.add("Body", L.loft([(.26, 0, 0), (.2, .11, .06, 2.4), (0, .16, .085, 2.6), (-.18, .13, .07, 2.4), (-.26, .05, .04, 2.0)],
                         axis="Y", loc=(0, 0, 0)))                                                   # body, nose at -y
    P.add("Accent", L.plate((.18, .3, .03), (0, .02, .085)))
    for i, (x, y) in enumerate(rot):
        P.add("Body", L.rod((x * .2, y * .2, 0), (x, y, .02), .03))
        P.add("Body", L.lathe([(.2, 0), (.21, .01), (.21, .05), (.19, .06), (.17, .06), (.17, .01), (0, .01), (0, 0)],
                              loc=(x, y, 0)))                                                       # duct
        P.add(f"AccentRotor{i}", L.rotor((x, y, .065), .32))
    P.add("Accent", L.cyl(.05, .06, (0, -.2, -.06)))
    P.eye(L.eye(.06 * L.head_scale, (0, -.24, -.12), depth=.07))
    P.add("Eye", L.box((.12, .02, .02), (0, .26, .02), r=.006))
    return P


def turret(L):
    """Sentry turret: a tripod, a mount with a glowing status collar (it does not turn), a head with a twin barrel
    that turns. Contract: AccentHead within z ~1.17..1.45 turning about x = y = 0; the Eye stays still, so it is the
    collar and the feet, not a lens on the head."""
    P = Parts()
    for k in range(3):
        a = .5 + k * math.tau / 3
        foot = (math.cos(a) * .34, math.sin(a) * .34, .03)
        P.add("Body", L.rod((math.cos(a) * .08, math.sin(a) * .08, .98), foot, .035))
        P.add("Body", L.cyl(.06, .04, foot))
        P.add("Eye", L.ball(.022, (foot[0], foot[1], .07)))
    P.add("Body", L.lathe([(0, 0), (.14, 0), (.15, .04), (.11, .2), (.09, .22), (0, .22)], loc=(0, 0, .9)))
    P.add("Eye", L.loft([(1.1, .125, .125, 2.0), (1.14, .125, .125, 2.0)]))
    P.add("AccentHead", L.hull((.34, .4, .22), (0, .02, 1.28), taper=(.85, .9)))
    P.add("AccentHead", L.cyl(.09, .1, (0, 0, 1.15)))
    for sx in (-1, 1):
        P.add("AccentHead", L.cyl(.04, .4, (sx * .09, -.32, 1.27), axis="Y") + L.cyl(.052, .06, (sx * .09, -.5, 1.27), axis="Y"))
    P.add("AccentHead", L.box((.14, .06, .08), (0, -.18, 1.38)))
    return P


def vacuum(L):
    """Ceiling vacuum (the game turns it upside down): a flat puck with a bumper, a scanner dome and slot on the
    face that looks into the room (-z here). Contract: r 0.36, z -0.05..0.12."""
    P = Parts()
    P.add("Body", L.lathe([(0, 0), (.34, 0), (.36, .02), (.36, .07), (.33, .1), (0, .1)], seg=L.rings(40)))
    P.add("Accent", L.loft([(.03, .37, .37, 2.0), (.07, .37, .37, 2.0)], seg=L.rings(40)))
    P.add("Accent", L.lathe([(0, 0), (.24, 0), (.26, .015), (0, .022)], loc=(0, 0, .1)))
    P.add("Accent", L.cyl(.09, .03, (0, 0, -.005)))
    P.add("Eye", L.lathe([(.07, 0), (.06, .02), (0, .035)], axis="-Z", loc=(0, 0, -.015)))
    P.add("Eye", L.box((.22, .04, .02), (0, -.25, -.002), r=.008))
    return P


def lidar(L):
    """Floor lidar post: a weighted base, a pole, a glowing ring (still), the scanning drum on top (turns).
    Contract: AccentHead z 0.39..0.52 about x = y = 0."""
    P = Parts()
    P.add("Body", L.lathe([(0, 0), (.18, 0), (.18, .03), (.12, .07), (.05, .1), (0, .1)]))
    P.add("Body", L.cyl(.045, .32, (0, 0, .25)))
    P.add("Eye", L.loft([(.38, .07, .07, 2.0), (.4, .07, .07, 2.0)]))
    P.add("AccentHead", L.lathe([(0, 0), (.08, 0), (.1, .02), (.1, .1), (.08, .12), (0, .12)], loc=(0, 0, .395)))
    P.add("AccentHead", L.box((.07, .05, .05), (0, -.1, .455)))
    return P


def pir(L):
    """Wall motion sensor: a mounting plate on the wall (+y) and a faceted fresnel dome looking along -y."""
    P = Parts()
    P.add("Body", L.box((.16, .06, .16), (0, .04, 0)))
    P.add("Eye", L.lathe([(.06, 0), (.058, .02), (.045, .045), (.025, .06), (0, .066)], axis="-Y", loc=(0, .01, 0), seg=10))
    return P


def plate(L):
    """Pressure plate in a doorway, flush with the floor: a steel slab, a glowing border, four studs."""
    P = Parts()
    S, h = 1.1, .012
    P.add("Body", L.box((S - .07, S - .07, h), (0, 0, h / 2), r=.004))
    k = S / 2 - .06
    P.add("Accent", sum([L.box((.07, .07, h + .006), (x * k, y * k, (h + .006) / 2), r=.006) for x in (-1, 1) for y in (-1, 1)], []))
    b, e = .035, h + .004
    P.add("Eye", L.box((S, b, e), (0, S / 2 - b / 2, e / 2), r=.003) + L.box((S, b, e), (0, -S / 2 + b / 2, e / 2), r=.003)
          + L.box((b, S - 2 * b, e), (S / 2 - b / 2, 0, e / 2), r=.003) + L.box((b, S - 2 * b, e), (-S / 2 + b / 2, 0, e / 2), r=.003))
    return P


def security_camera(L):
    """Wall camera: a plate on the wall (+y), an arm, a housing with a sun hood, the lens at y -0.24."""
    P = Parts()
    P.add("Body", L.box((.16, .06, .22), (0, .27, 0)))
    P.add("Accent", L.rod((0, .26, 0), (0, .08, -.02), .025))
    P.add("Accent", L.box((.16, .3, .14), (0, -.05, -.02)))
    P.add("Accent", L.box((.19, .12, .02), (0, -.17, .06), r=.006))
    P.add("Eye", L.lens(.055, (0, -.2, -.02)))
    return P


def laser_emitter(L):
    """Laser gate post, 1.6 m: a square post with a glowing emitter strip on its -y face."""
    P = Parts()
    P.add("Body", L.box((.12, .12, 1.6), (0, 0, .8)))
    P.add("Eye", L.box((.06, .04, 1.4), (0, -.065, .85), r=.008))
    return P


# =========================================================================== sensor modules (origin = mount point)

def attach_eye(L):
    P = Parts()
    P.eye(L.eye(.07, (0, -.04, 0), depth=.12))
    top = .045 if L.eye_kind in ("visor", "slit") else .09                       # the housing's top: the brow sits on it
    P.add("Accent", L.box((.2, .04, .03), (0, -.08, top), r=.008))
    return P


def attach_mic(L):
    """A microphone on a stalk: a grille head banded like the robot's body, only a small status diode glows (the head
    itself no longer lights up like a bulb: it read as a foreign object on every style)."""
    P = Parts()
    P.add("Accent", L.cyl(.045, .02, (0, 0, .01)) + L.rod((0, 0, .01), (0, 0, .27), .014))
    P.add("Accent", L.ball(.06, (0, 0, .32)))
    P.add("Body", sum([L.cyl(.066, .012, (0, 0, .32 + d)) for d in (-.03, 0, .03)], []))
    P.add("Eye", L.ball(.016, (0, -.062, .32)))
    return P


def attach_seismic(L):
    """A ground probe: a metal spike pressed to the floor, a thin glowing ring where it meets the rod."""
    P = Parts()
    P.add("Accent", L.cyl(.08, .03, (0, 0, .3)) + L.rod((0, 0, .3), (0, 0, .09), .02))
    P.add("Body", L.lathe([(0, 0), (.035, .03), (.04, .1), (0, .1)]))
    P.add("Eye", L.cyl(.046, .014, (0, 0, .1)))
    return P


def attach_nose(L):
    P = Parts()
    P.add("Accent", L.loft([(0, .09, .085, 2.4), (.2, .06, .055, 2.4), (.26, .05, .045, 2.4)], axis="-Y"))
    P.add("Eye", L.box((.025, .02, .02), (-.02, -.265, .005), r=.005) + L.box((.025, .02, .02), (.02, -.265, .005), r=.005)
          + L.box((.06, .02, .012), (0, -.265, -.025), r=.004))
    return P


# =========================================================================== the danger-zone robots (contract only)
# Their base models are Tools/Blender/danger_bots_a/b/c.py (not designs of this file): DESIGNS maps them to None, so
# build_bestiary builds one only for a style that has its own design (DESIGNS["robot_warden"] = fn in the style file),
# and the style without one shows the base model. The numbers below are the base models' (Blender axes; Unity =
# (-x, z, -y)); build_bestiary checks them (part names, wheel centres, legs, ANCHORS there).
DANGER = ("robot_warden", "robot_repairman", "robot_smoker", "robot_relay", "robot_nurse", "robot_mimic",
          "robot_salesman", "robot_gunner", "robot_driller", "robot_exterminator", "robot_banshee", "robot_maniac")

# wheels: [(x, y, z) centres in AccentWheel0.. order], radius, width (they spin about X round their bounds' centre)
WARDEN_WHEELS, WARDEN_WHEEL = [(-.22, -.17, .085), (.22, -.17, .085), (-.22, .17, .085), (.22, .17, .085)], (.085, .07)
SMOKER_WHEELS, SMOKER_WHEEL = [(-.27, -.2, .1), (.27, -.2, .1), (-.27, .2, .1), (.27, .2, .1)], (.1, .07)
NURSE_WHEELS, NURSE_WHEEL = [(0, -.17, .05), (-.15, .085, .05), (.15, .085, .05)], (.05, .04)          # casters
SALESMAN_WHEELS, SALESMAN_WHEEL = [(-.25, -.2, .09), (.25, -.2, .09), (-.25, .2, .09), (.25, .2, .09)], (.09, .07)
EXTERMINATOR_WHEELS, EXTERMINATOR_WHEEL = [(-.36, -.24, .14), (.36, -.24, .14), (-.36, .24, .14), (.36, .24, .14)], (.14, .1)

# the base models' camera lenses (AssetBuilder.Danger puts the sensor origin by them): keep an Eye lens there, facing -y
# (the salesman's Eye is its screen face, the banshee's the throats of the two forward horns at x ~+-0.08)
DANGER_EYES = {"robot_warden": (0, -.27, 1.2), "robot_repairman": (-.15, -.22, .58), "robot_nurse": (0, -.25, 1.53),
               "robot_mimic": (0, -.28, .49), "robot_salesman": (0, -.17, 1.33), "robot_gunner": (0, -.27, 1.84),
               "robot_driller": (0, -.2, 1.15), "robot_exterminator": (0, -.25, 1.04), "robot_banshee": (0, -.2, 1.8),
               "robot_maniac": (0, -.37, 1.735)}
# (the smoker has no Eye part: it senses nothing; the relay's Eye is its speakers and lamps)


def repairman_leg(i):
    """Hip, knee, ankle and foot (on the floor) of the repairman's leg i — 0: (-x, front), 1: (+x, front),
    2: (-x, back), 3: (+x, back). The knee rises above the box's lid (AccentLeg{i}Upper = hip to knee, Lower = knee
    to foot, built as two parts: the knee is higher than the hip)."""
    sx, sy = (-1, 1, -1, 1)[i], (-1, -1, 1, 1)[i]
    return (Vector((sx * .25, sy * .11, .27)), Vector((sx * .3, sy * .16, .5)), Vector((sx * .32, sy * .19, .22)),
            Vector((sx * .29, sy * .2, 0)))


# the mimic: the searchable crate's double, 0.8 x 0.6 x 0.6 (poi.model_crate), the lid AccentLid with its origin on the
# hinge line (the build gives it the original's origin), four corner-bracket legs (order as the repairman's) split at
# MIMIC_KNEE: hip under the lid z 0.462, foot = the corner cap on the floor; the seam with the eye at z ~0.49 in front
MIMIC_BOX, MIMIC_HINGE, MIMIC_KNEE = (.8, .6, .6), (0, .3, .5), .25
MIMIC_CORNERS = [(-.372, -.272), (.372, -.272), (-.372, .272), (.372, .272)]

# the gunner: the guard's legs, heavier — hips (-+0.24, 0, 0.92), AccentLeg0 at -x, knee cut 0.46, feet forward on the
# floor; the rotary gun replaces the robot's right forearm (Blender -x), its muzzle at GUNNER_MUZZLE (the game's Muzzle
# child shoots from there: nothing in front of it)
GUNNER_HIP_X, GUNNER_HIP_Z, GUNNER_KNEE = .24, .92, .46
GUNNER_MUZZLE = (-.5, -.99, 1.1)

# the driller: tracks BodyTracks at x +-0.4 (0.22 wide, 1.0 long from y -0.4 to 0.6, 0.42 high), the drill AccentDrill
# along -y on the axis x 0, z 0.62 (the integrator may spin it about that axis: keep it round), base y -0.39, tip -0.9,
# radius 0.295
DRILL_AXIS_Z, DRILL_BASE_Y, DRILL_TIP_Y, DRILL_R = .62, -.39, -.9, .295

# the banshee hovers 0.3 m up (the game lifts it): the bottom of its hover skirt is the pivot, z 0; ~2.0 m tall
# the maniac: hips (-+0.15, 0.02, 1.04), knee cut 0.52, feet on the floor; the cradle on its back holds a carried
# player across it (along x) at MANIAC_SEAT: keep the box MANIAC_CLEAR free of geometry, bars round it
MANIAC_HIP_X, MANIAC_HIP_Z, MANIAC_KNEE = .15, 1.04, .52
MANIAC_SEAT, MANIAC_CLEAR = (0, .15, 1.72), ((-.2, .07, 1.73), (.2, .22, 1.86))
# the relay is a static device (no moving parts), 1.8 m on a weighted base r ~0.34; the warden, smoker, salesman and
# exterminator roll, the nurse glides on three casters under its skirt

# name of the original model -> design
DESIGNS = {
    "robot_guard": guard, "robot_spider": spider, "robot_listener": listener,
    "robot_worker": lambda L: worker(L, extra=worker_plaque), "robot_sweeper": sweeper, "robot_thumper": thumper, "robot_sorter": sorter,
    "robot_drone": drone, "robot_turret": turret, "robot_vacuum": vacuum,
    "sensor_lidar": lidar, "sensor_pir": pir, "sensor_plate": plate, "security_camera": security_camera,
    "laser_emitter": laser_emitter, "attach_eye": attach_eye, "attach_mic": attach_mic,
    "attach_seismic": attach_seismic, "attach_nose": attach_nose, "worker_lift": worker_lift,
}
DESIGNS.update({name: None for name in DANGER})   # no shared design: built only where a style has its own
