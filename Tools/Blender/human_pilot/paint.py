"""The maps of everything worn, from what tailor.py, headphones.py and hats.py wrote.

Run:  python Tools/Blender/human_pilot/paint.py <trial folder> <maps folder> [item …]"""
import os
import sys
from types import ModuleType

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
for m in ("bpy", "bmesh", "mathutils", "openvdb"):      # (empty: shoes.py, headphones.py and hats.py are read here, outside Blender, for their plain fields)
    sys.modules.setdefault(m, ModuleType(m))
import paint_bottoms as bottoms  # noqa: E402
import paint_gear as gear  # noqa: E402
import paint_shoes as feet  # noqa: E402
import paint_tops as tops  # noqa: E402
from texel import Sheet  # noqa: E402

GARMENTS = dict(hoodie=(tops.fleece, 2048), shirt=(tops.shirt, 2048), vest=(tops.vest, 2048), jumper=(tops.jumper, 2048), parka=(tops.parka, 2048),
                tracksuit=(tops.tracksuit, 2048), trench=(tops.trench, 2048),
                jeans=(bottoms.jeans, 2048), slacks=(bottoms.slacks, 2048), cargo=(bottoms.cargo, 2048), wide=(bottoms.wide, 2048), joggers=(bottoms.joggers, 2048),
                flares=(bottoms.flares, 2048),
                sneakers=(feet.sneakers, 1024), red_sneakers=(feet.red_sneakers, 1024), boots=(feet.boots, 1024), flats=(feet.flats, 1024),
                headphones=(gear.gear, 1024), beanie=(gear.beanie, 1024), cap=(gear.cap, 1024), beret=(gear.beret, 1024), torch=(gear.torch, 1024), glasses=(gear.glasses, 512))


def half(path):
    """The mask at half the size: shade and shine change slowly, and a player's textures are most of his memory."""
    a = np.asarray(Image.open(path)).astype(np.uint16)
    Image.fromarray(((a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2] + 2) // 4).astype(np.uint8)).save(path)


def main():
    src, out = sys.argv[1:3]
    for name in sys.argv[3:] or GARMENTS:
        f, size = GARMENTS[name]
        s = Sheet(os.path.join(src, name + ".npz"), size)
        f(s)
        s.colour = np.clip(s.colour, 0.004, 0.9)
        s.save(out, name)
        half(os.path.join(out, name + "_mask.png"))


if __name__ == "__main__":
    main()
