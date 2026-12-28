"""The live floor's control box on the wall: a steel switch cabinet with a door, a white clock dial whose hand goes round once
in a beat, a big lamp on its brow, a knife switch at its side and the conduit down into the floor.

Origin: the middle of its back, on the wall (y = 0), 1.4 m over the floor; it looks to -Y.

"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/sensors/floorbox.py -- <out.fbx>
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import shapes as s  # noqa: E402

DIAL = (-.055, .055)        # its middle, x and z
FRONT = -.128               # the door's face


def build():
    s.clear_scene()
    dx, dz = DIAL
    body = [
        s.rbox((.40, .11, .46), (0, -.055, 0), r=.012, seg=2),                       # the cabinet
        s.rbox((.37, .024, .43), (0, -.118, 0), r=.008, seg=2),                      # its door
        s.rbox((.43, .125, .02), (0, -.062, .235), r=.006, seg=2),                   # the drip roof
        s.tube([(.10, -.03, -.205), (.10, -.03, -1.40)], .014, res=1, smooth=False),  # the conduit into the floor
        s.tube([(.145, -.024, -.195), (.145, -.024, -1.40)], .009, res=1, smooth=False),
        s.rbox((.075, .045, .03), (.10, -.03, -.235), r=.005),                       # its gland
        s.rbox((.12, .05, .035), (.12, -.026, -1.385), r=.006),                      # and foot
    ]
    for z in (-.55, -.95):
        body.append(s.rbox((.085, .03, .018), (.12, -.022, z), r=.004))              # clamps
    for z in (-.14, .14):
        body.append(s.lathe([(.009, -.035), (.009, .035)], seg=12, loc=(-.19, -.122, z)))  # hinges
    accent = [
        s.lathe([(.098, 0), (.104, .006), (.104, .016), (.092, .022), (.088, .012), (.088, 0)], seg=40, axis="-Y", loc=(dx, FRONT, dz)),
        s.rbox((.022, .03, .06), (.158, -.136, 0), r=.005),                          # the door's handle
        s.lathe([(.052, 0), (.054, .008), (.046, .018), (.044, .02)], seg=28, axis="Z", loc=(.0, -.07, .243)),     # the lamp's ring
        s.rbox((.03, .05, .12), (.212, -.06, -.04), r=.006),                         # the switch's housing
        s.tube([(.232, -.06, -.04), (.262, -.075, .03), (.264, -.078, .07)], .008, res=1),
        s.ball(.017, (.264, -.078, .078), seg=12),
    ]
    accent += s.bolts([(x, FRONT, z) for x in (-.165, .165) for z in (-.195, .195)], .008, .006)
    # warning stripes under the dial, raised plates
    for k in range(4):
        accent.append(s.rbox((.022, .005, .075), (-.105 + k * .052, FRONT - .001, -.125), r=.001, seg=1, rot=(0, math.radians(35), 0)))
    dial = [s.lathe([(.090, 0), (.090, .014), (0, .014)], seg=40, axis="-Y", loc=(dx, FRONT + .004, dz))]
    hand = [s.rbox((.008, .004, .085), (dx, FRONT - .015, dz + .03), r=.001, seg=1),
            s.lathe([(.011, -.003), (.011, .008), (.006, .012), (0, .012)], seg=16, axis="-Y", loc=(dx, FRONT - .010, dz))]
    # the arc of the dial the hand crosses while the floor is on is the lamp's colour too
    eye = [s.lathe([(.043, 0), (.043, .035), (.036, .062), (.018, .076), (0, .079)], seg=28, axis="Z", loc=(0, -.07, .25))]
    for k in range(18):
        a = 2 * math.pi * (k / 18) * (4.0 / 6.6)
        eye.append(s.rbox((.012, .004, .016), (dx + math.sin(a) * .073, FRONT - .011, dz + math.cos(a) * .073), r=.001, seg=1, rot=(0, a, 0)))
    return [s.part("Body", body), s.part("Accent", accent), s.part("Dial", dial), s.part("Hand", hand), s.part("Eye", eye)]




if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1]
    s.export_fbx(out, build())
