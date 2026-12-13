"""A code lock bolted on the conspiracy theorist's hatch lid (FittingsBuilder.BuildSealedRoom, two per lid, HatchLock): a
steel housing on a flange plate with four bolts, its top a slope rising away from the lid's free edge (the keypad lies on
it, read by someone standing beyond that edge), a status lamp at the slope's high end, and a hasp strap from the
housing's front over the lid's edge and down it, riveted.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hatch_code_lock.py -- Assets/_Game/Art/Models

Its front (the low end of the slope, towards the lid's free edge) faces -Y (Unity +Z), its bottom on z = 0 (the lid's top),
x centred. The slope: from (y -0.10, z 0.045) to (y 0.17, z 0.19) — FittingsBuilder.HatchLockSlope* hold the same.
Parts: Body (steel housing, flange, bolts), Accent (the hasp and its rivets), Eye (the lamp).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import meshfix  # noqa: E402
import shapes as s  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT = os.path.abspath(argv[0] if argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models"))
W = 0.20                                  # the housing's width
FRONT, BACK = -0.10, 0.17                 # its front and back (y)
LOW, HIGH = 0.045, 0.19                   # the slope's height at the front and the back
SLOPE = math.atan2(HIGH - LOW, BACK - FRONT)


def on_slope(t, lift=0.0):
    """A point of the slope's middle line, `t` metres up it from the front edge, `lift` off it (y, z)."""
    c, sn = math.cos(SLOPE), math.sin(SLOPE)
    return FRONT + t * c - lift * sn, LOW + t * sn + lift * c


def build():
    import bpy
    s.clear_scene()
    body = []
    # the flange on the lid and its four bolts
    body.append(s.rbox((W + 0.06, BACK - FRONT + 0.05, 0.012), (0, (FRONT + BACK) / 2, 0.006), r=0.004, seg=2))
    for x in (-1, 1):
        for y in (FRONT - 0.008, BACK + 0.008):
            body.append(s.rcyl(0.010, 0.010, (x * (W / 2 + 0.017), y, 0.014), axis="Z", seg=6, r=0.002))
    # the housing: a box cut by the slope's plane
    case = s.rbox((W, BACK - FRONT, HIGH + 0.02), (0, (FRONT + BACK) / 2, (HIGH + 0.02) / 2), r=0.012, seg=2)
    mid = on_slope((BACK - FRONT) / math.cos(SLOPE) / 2, 0.2)
    cutter = s.rbox((W + 0.2, 0.8, 0.4), (0, mid[0], mid[1]), r=0.0, rot=(SLOPE, 0, 0))
    case = s.boolean(case, cutter, "DIFFERENCE")
    s.bevel_edges(case, 0.004, 2, angle=30)
    body.append(case)
    # a lip round the slope's top edge and a cap over the lamp
    length = (BACK - FRONT) / math.cos(SLOPE)
    y, z = on_slope(length - 0.012, 0.004)
    body.append(s.rbox((W - 0.02, 0.014, 0.008), (0, y, z), r=0.003, seg=1, rot=(SLOPE, 0, 0)))
    s.part("Body", body)

    accent = []
    # the hasp: out of the housing's front, over the lid's edge and down it
    strap = [(0, FRONT + 0.01, 0.022), (0, FRONT - 0.05, 0.022), (0, FRONT - 0.068, 0.012), (0, FRONT - 0.070, -0.010),
             (0, FRONT - 0.070, -0.045)]
    for k in range(len(strap) - 1):
        (_, y0, z0), (_, y1, z1) = strap[k], strap[k + 1]
        ln = math.hypot(y1 - y0, z1 - z0)
        ang = math.atan2(z1 - z0, y1 - y0)
        accent.append(s.rbox((0.05, ln + 0.006, 0.006), (0, (y0 + y1) / 2, (z0 + z1) / 2), r=0.002, seg=1, rot=(ang, 0, 0)))
    for z in (-0.016, -0.036):
        accent.append(s.rcyl(0.006, 0.006, (0, FRONT - 0.074, z), axis="Y", seg=8, r=0.0015))
    accent.append(s.rcyl(0.006, 0.006, (0, FRONT - 0.03, 0.026), axis="Z", seg=8, r=0.0015))
    s.part("Accent", accent)

    y, z = on_slope(length - 0.034, 0.003)
    s.part("Eye", [s.rbox((0.05, 0.022, 0.008), (0, y, z), r=0.003, seg=1, rot=(SLOPE, 0, 0))])
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=False, name="hatch_code_lock")
    s.export_fbx(os.path.join(ROOT, "Props", "hatch_code_lock.fbx"), objs)
    print("exported hatch_code_lock")


build()
