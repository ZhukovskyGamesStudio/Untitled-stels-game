"""The minibus's inside and its crew's own work outside, built, baked and put into the game: inside.py -- <folder> <set> [art=Assets/_Game/Art] [quick] [size=4096]
A set is a module of this package whose build() makes the kit's parts: "cab" (cab.py), "saloon" (saloon.py), "custom" (custom.py). Writes
<folder>/van_<set>_base/_normal/_mask.png, the rest of the van standing round it while it is baked; with art=: Models/Car/van_<set>.fbx, mirrored as van.py's own model is, and Textures/Car/van/<set>_*.png."""
import importlib
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import bpy
import numpy as np
from mathutils import Vector as V

import shapes as s
import van
from guards import bake, kit
from minibus import bend, build, custom, export, shell, stuff

MADE_OF = {"cab": stuff.cabin, "saloon": stuff.saloon, "custom": lambda: stuff.custom(custom.PRINTS)}
UPRIGHT = ("Seat", "AccentSteering", "CabCouch", "CabLuggage")         # what stands on the floor, hangs in the net or turns: not bent with the walls


def bent(parts):
    """The parts as van.form_all() bends what it makes: what rides on a door with the outside, the linings by the walls' lean only."""
    P = np.random.default_rng(1).uniform((-1.1, -2, 0.5), (1.1, 3.6, 2.6), (3000, 3))
    for outside in (True, False):
        assert max((van.form(V(p), outside) - V(q)).length for p, q in zip(P, bend.form(P, outside))) < 1e-4, "bend.form is not van.form any more"
    rides = lambda p: any(p.group.endswith(d) for d in van.DOORS)
    bend.parts([p for p in parts if rides(p)])
    bend.parts([p for p in parts if not rides(p)], UPRIGHT, outside=False)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    folder, name, opt = args[0], args[1], dict(a.split("=") for a in args[2:] if "=" in a)
    size = int(opt.get("size", 4096))
    os.makedirs(folder, exist_ok=True)
    if name == "custom":
        build.drawn()
    others = shell.build() if name == "custom" else van.build()
    kit.MT.update(MADE_OF[name]())
    bake.EVEN = True
    importlib.import_module("minibus." + name).build()
    bend.parts(kit.PARTS) if name == "custom" else bent(kit.PARTS)
    build.say(len(kit.PARTS), "parts")
    made = build.one_sheet(folder, "van_" + name, size, "quick" in args, others)
    for o in others:
        bpy.data.objects.remove(o)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(folder, name + ".blend"))
    if "art" in opt:
        s.export_fbx(os.path.join(opt["art"], "Models", "Car", f"van_{name}.fbx"), [export.mirrored(o) for o in made])
        for kind in ("base", "normal", "mask"):
            shutil.copyfile(os.path.join(folder, f"van_{name}_{kind}.png"), os.path.join(opt["art"], "Textures", "Car", "van", f"{name}_{kind}.png"))
    build.say("DONE")


if __name__ == "__main__":
    main()
