"""The office safe that is cracked for real: a heavy hollow body that opens, its door on the left (seen from the front),
the combination dial turning on the door itself — everyone sees it turn while a player listens to it.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/safe.py -- Assets/_Game/Art/Models
      (lands in <root>/Props/safe.fbx)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <root>/Props/safe.fbx --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot: x ±0.4, Unity z −0.35 … 0.41 — Blender y −0.41 … 0.35; something lies on its top at 1.02;
Unity mirrors X: Blender +X is the left seen from the front). Parts (AssetBuilder: Body* the safe's paint, Accent* bare
steel, Eye* the lamp that glows red / green):
  BodyShell            the carcass: thick walls, open front, a shelf inside (loot lies on its floor and on the shelf)
  BodyDoor0            the door (Items.Storage swings it once the safe is cracked)
  BodyDialDoor0        the dial's knob, dark like the door; AccentDialLineDoor0 the bright line on it — both turn
                       about the knob's axis (Items.SafeBox: the dial's number is the tick the line points at)
  AccentTicksDoor0     the fixed ring of ticks round the dial: one per number (40), every fifth longer
  AccentHandleDoor0    the T-lever, AccentHingeDoor0 the barrel hinges, EyeLampDoor0 the lamp (red locked, green open)
  EyeDigitADoor0 … EyeDigitCDoor0   three small lamps over the dial, left to right seen from the front: a number of the
                       code found each (Items.SafeBox.Digits), everyone sees how far the one at the dial has got
None of the names is the old model's (Body / Accent / Eye): no family or style variant of it matches this one.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapes as s  # noqa: E402

# the dial: where its axis meets the door's face (Blender), its knob, its ring of ticks (Items.SafeSettings.DialSize)
DIAL = (-0.04, 0.64)            # x, z
TICKS, MAJOR = 40, 5
FACE = -0.342                   # the door's front face (y): the lever stays inside the footprint (-0.41)


def export(filename):
    import bpy
    bpy.context.view_layer.update()
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def model_safe():
    """Office safe 0.8 x 0.76, 1.0 high on four cast feet: a carcass of 7 cm steel walls, open at the front, with a shelf
    halfway up; an overlay door 6 cm thick over the whole front, a raised plate on its face; barrel hinges on its left
    edge (seen from the front); the combination dial in its upper middle — a dark fluted knob with a bright line, in a
    ring of 40 ticks — a T-lever under it, a small lamp at the free edge. What reads from 3 m: the dark block on its
    feet, the bright tick ring and line, the lever, the lamp."""
    parts = {}
    z0, z1, t = 0.06, 1.0, 0.07
    shell = s.cupboard(-0.4, 0.4, -0.282, 0.35, z0, z1, t=t, back_t=t, shelves=(0.53,), r=0.012)
    for sx in (-1, 1):                                          # cast feet under the corners
        for sy in (-1, 1):
            shell.append(s.rbox((0.1, 0.1, z0 + 0.004), (sx * 0.31, sy * 0.26, (z0 + 0.004) / 2), r=0.012, seg=2,
                                taper=(0.8, 0.8)))
    parts["BodyShell"] = shell

    # the door: a slab over the whole front (2 mm off the carcass's front edge), its face plate 8 mm proud
    dz0, dz1, dw = 0.068, 0.992, 0.79
    back = -0.284
    door = [s.rbox((dw, back - FACE, dz1 - dz0), (0, (FACE + back) / 2, (dz0 + dz1) / 2), r=0.014, seg=2),
            s.rbox((dw - 0.11, 0.012, dz1 - dz0 - 0.11), (0, FACE - 0.004, (dz0 + dz1) / 2), r=0.008, seg=2)]
    parts["BodyDoor0"] = door
    face = FACE - 0.01                                          # the plate's face

    # the dial: a fluted knob on a short collar, its line from the middle to the rim at the top (angle 0: number 0)
    dx, dzc = DIAL
    knob = [s.lathe([(0.0, 0.0), (0.066, 0.0), (0.07, 0.006), (0.07, 0.03), (0.062, 0.036), (0.0, 0.038)], seg=40, axis="-Y",
                    loc=(dx, face + 0.002, dzc))]
    # (the lathe turns about -Y: its profile's second value is the distance out of the door)
    for k in range(20):                                         # flutes round the knob's side
        a = k / 20 * math.tau
        knob.append(s.rbox((0.012, 0.026, 0.008), (dx + math.cos(a) * 0.069, face - 0.017, dzc + math.sin(a) * 0.069),
                           r=0.003, seg=1, rot=(0, -a, 0)))
    parts["BodyDialDoor0"] = knob
    parts["AccentDialLineDoor0"] = [s.rbox((0.009, 0.004, 0.052), (dx, face - 0.0385, dzc + 0.036), r=0.002, seg=1)]
    ticks = []
    for n in range(TICKS):
        a = n / TICKS * math.tau                               # clockwise from the top seen from the front
        major = n % MAJOR == 0
        r0, r1 = (0.082, 0.112) if major else (0.088, 0.104)
        rm = (r0 + r1) / 2
        # seen from the front (-Y) Blender +X is on the left: clockwise from the top runs towards -X
        x, z = dx - math.sin(a) * rm, dzc + math.cos(a) * rm
        ticks.append(s.rbox((0.007 if major else 0.004, 0.003, r1 - r0), (x, face - 0.001, z), r=0.001, seg=1, rot=(0, -a, 0)))
    parts["AccentTicksDoor0"] = ticks

    # the T-lever under the dial: a hub and a bar
    hz = 0.37
    parts["AccentHandleDoor0"] = [s.rcyl(0.032, 0.036, (dx, face - 0.017, hz), axis="Y", seg=16, r=0.006, bevel_seg=1),
                                  s.rbox((0.26, 0.03, 0.034), (dx, face - 0.036, hz), r=0.012, seg=2)]
    # the barrel hinges on the door's left edge (Blender +X), their knuckles proud of the face
    parts["AccentHingeDoor0"] = [s.rcyl(0.022, 0.15, (dw / 2 - 0.004, FACE + 0.012, z), seg=12, r=0.005, bevel_seg=1)
                                 for z in (0.26, 0.8)]
    # the lamp at the free edge, level with the dial
    parts["EyeLampDoor0"] = [s.rbox((0.034, 0.008, 0.05), (-0.29, face - 0.002, dzc), r=0.004, seg=1)]
    # the three digit lamps over the ring of ticks, left to right seen from the front (Blender +X is the left)
    for k, letter in enumerate("ABC"):
        x = dx + (1 - k) * 0.05
        parts[f"EyeDigit{letter}Door0"] = [s.rcyl(0.011, 0.008, (x, face - 0.002, dzc + 0.16), axis="Y", seg=16, r=0.002, bevel_seg=1)]
    for name, bms in parts.items():
        s.part(name, bms)
    return export("safe")


MODELS = {"safe": model_safe}


if __name__ == "__main__":
    s.clear_scene()
    for fn in MODELS.values():
        fn()
    print("DONE")
