"""The fixtures of a suspended ceiling's grid (CeilingGrid.Fixture, prefabs Level/Troffer*): what really hangs in an
office or a hospital, each at its real size. Origin: the ceiling's surface, in the middle of the fixture; it goes down
(-Z). The long ones lie along X.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/ceiling_fixtures.py -- Assets/_Game/Art/Models
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <root>/Level/ceiling_*.fbx --lineup 4 --no-check

  ceiling_panel   a 600 x 600 LED panel laid into the grid in place of a tile: a slim aluminium frame, an opal
                  diffuser a few millimetres back from it;
  ceiling_louvre  a 1200 x 600 fluorescent fitting with a mirror louvre (the hospital corridor's and the old office's):
                  a white steel tray, three tubes on a reflector, two blades along and a row across them;
  ceiling_disc    a round surface fitting (wet rooms, stores, closets): a white base ring, a shallow opal dome;
  ceiling_batten  a bare 1200 batten (plant and service rooms): a narrow steel body, lampholders, one tube.

Parts (the game paints by name): Body — the housing, Accent — the louvre's blades and the lampholders, Eye — what
glows with the lamp (the diffuser, the tubes, the reflector behind them).
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import meshfix  # noqa: E402
import shapes as s  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
MODELS = os.path.abspath(argv[0] if argv else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models"))
os.environ["SHAPEBAKE"] = "0"   # (plain fixtures: no shape maps of their own)


def export(name, parts):
    objs = [s.part(part, bms) for part, bms in parts.items()]
    import bpy
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=False, name=name)
    s.export_fbx(os.path.join(MODELS, "Level", name + ".fbx"), objs)
    s.clear_scene()


def ring(outer, inner, depth, z, r=0.003):
    """A rectangular frame: outer and inner sizes (x, y), its depth, its middle height."""
    frame = s.rbox((outer[0], outer[1], depth), (0, 0, z), r=r, seg=2)
    hole = s.rbox((inner[0], inner[1], depth * 3), (0, 0, z), r=0)
    bm = s.boolean(frame, hole)
    s.bevel_edges(bm, 0.0015, 1, angle=60)
    return bm


def model_panel():
    frame = ring((0.596, 0.596), (0.552, 0.552), 0.012, -0.006)
    diffuser = s.rbox((0.566, 0.566, 0.006), (0, 0, -0.005), r=0.001, seg=1)   # (4 mm back from the frame's face)
    export("ceiling_panel", {"Body": [frame], "Eye": [diffuser]})


def model_louvre():
    depth = 0.078
    tray = s.rbox((1.196, 0.596, depth), (0, 0, -depth / 2), r=0.005, seg=2)
    cavity = s.rbox((1.152, 0.552, depth), (0, 0, -depth / 2 - 0.012), r=0)   # (open below, a 12 mm back)
    body = s.boolean(tray, cavity)
    s.bevel_edges(body, 0.0015, 1, angle=60)
    # the reflector behind the tubes and the tubes themselves glow; the louvre hangs under them
    reflector = s.rbox((1.156, 0.556, 0.006), (0, 0, -0.013), r=0)
    tubes = [s.rcyl(0.013, 1.12, (0, y, -0.034), axis="X", seg=10, r=0.002, bevel_seg=1) for y in (-0.184, 0.0, 0.184)]
    blade_z, blade_h = -depth + 0.019, 0.034                                   # (their lower edge 2 mm up in the tray)
    blades = [s.rbox((1.156, 0.006, blade_h), (0, y, blade_z), r=0) for y in (-0.092, 0.092)]
    n = 15
    blades += [s.rbox((0.005, 0.556, blade_h - 0.002), (-0.576 + 1.152 * (i + 0.5) / n, 0, blade_z + 0.001), r=0) for i in range(n)]
    holders = [s.rbox((0.014, 0.03, 0.03), (x, y, -0.03), r=0.002, seg=1) for x in (-0.566, 0.566) for y in (-0.184, 0.0, 0.184)]
    export("ceiling_louvre", {"Body": [body], "Accent": blades + holders, "Eye": [reflector] + tubes})


def model_disc():
    base = s.lathe([(0.168, 0.0), (0.172, -0.004), (0.172, -0.024), (0.166, -0.030), (0.150, -0.030), (0.150, 0.0)], seg=32)
    dome = s.lathe([(0.0, -0.066), (0.05, -0.065), (0.095, -0.060), (0.130, -0.050), (0.150, -0.036), (0.154, -0.026), (0.154, -0.012)], seg=32)
    export("ceiling_disc", {"Body": [base], "Eye": [dome]})


def model_batten():
    body = s.rbox((1.22, 0.062, 0.046), (0, 0, -0.023), r=0.006, seg=2, taper=(1.0, 1.0))
    holders = [s.rbox((0.022, 0.044, 0.05), (x, 0, -0.058), r=0.004, seg=1) for x in (-0.595, 0.595)]
    tube = s.rcyl(0.013, 1.17, (0, 0, -0.066), axis="X", seg=12, r=0.002, bevel_seg=1)
    export("ceiling_batten", {"Body": [body], "Accent": holders, "Eye": [tube]})


if __name__ == "__main__":
    s.clear_scene()
    model_panel()
    model_louvre()
    model_disc()
    model_batten()
