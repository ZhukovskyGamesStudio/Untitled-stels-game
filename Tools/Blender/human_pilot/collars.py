"""What is worn round the neck, for hair that hangs over it: how far out the outermost cloth of all the tops stands, by direction.

One hairstyle is worn with every top, so long hair lies over the highest collar of the wardrobe (a little off the lower ones);
into a hood lying on the back it falls.

Run by hand when a top's neck has changed (build.sh does not), then build every hairstyle of falls.py and groom.py again:
  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/collars.py -- <trial folder>
Reads <trial>/items/<top>.blend, writes human_hair/_collars.npz (r: metres from CENTRE; on: is there any cloth, 0 … 1)."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
FILE = os.path.join(os.path.dirname(HERE), "human_hair", "_collars.npz")
CENTRE = np.array((0.0, 0.012, 1.40))   # inside him, under the neck: every collar is seen from there once
TURN, UP = np.radians(np.arange(-180, 180, 5.0)), np.radians(np.arange(-10, 90, 2.5))              # (0: ahead; 90: straight up)
HOODS = ("hoodie", "parka")


def way(turn, up):
    return np.stack([np.sin(turn) * np.cos(up), -np.cos(turn) * np.cos(up), np.sin(up)], -1)


def over(p, gap=0.003, soft=0.014):
    """Points of hair moved out from under the cloth, in their order: what was within `soft` of it or under it lies in the `soft` over it."""
    global _map
    if "_map" not in globals():
        d = np.load(FILE)
        _map = d["r"].astype(float), d["on"].astype(float)
    d = p - CENTRE
    far = np.maximum(np.linalg.norm(d, axis=1), 1e-6)
    a = (np.arctan2(d[:, 0], -d[:, 1]) - TURN[0]) / (TURN[1] - TURN[0])
    b = np.clip((np.arcsin(np.clip(d[:, 2] / far, -1, 1)) - UP[0]) / (UP[1] - UP[0]), 0, len(UP) - 1.001)
    i, j = np.floor(a).astype(int), np.floor(b).astype(int)
    a, b, m = a - i, b - j, len(TURN)
    r, on = (q[i % m, j] * (1 - a) * (1 - b) + q[(i + 1) % m, j] * a * (1 - b) + q[i % m, j + 1] * (1 - a) * b + q[(i + 1) % m, j + 1] * a * b for q in _map)
    h = far - r - gap
    move = np.where(h < soft, soft * np.exp(np.minimum(h / soft, 1) - 1) - h, 0) * on
    return p + d / far[:, None] * move[:, None]


def main():
    import bpy
    from mathutils import Vector

    import patterns
    import seams
    folder = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    r = np.zeros((len(TURN), len(UP)))
    for top in patterns.TOPS:
        with bpy.data.libraries.load(os.path.join(folder, "items", top + ".blend")) as (there, here):
            here.objects = list(there.objects)
        for o in (o for o in here.objects if o and o.type == "MESH"):
            tree = seams.tree_of(o)
            for i, t in enumerate(TURN):
                if top in HOODS and abs(t) > np.radians(105):              # (at 140 its edge gathered the hair behind the ear into a knot)
                    continue
                for j, u in enumerate(UP):
                    d = way(t, u)
                    at = tree.ray_cast(Vector(CENTRE + d * 0.45), Vector(-d), 0.45)[3]
                    r[i, j] = max(r[i, j], 0.45 - at if at else 0)
    r = np.maximum(r, np.roll(r[::-1], 1, 0))                            # (alike on both sides)
    on = (r > 0.02).astype(float)
    ring = lambda q, k: np.stack([np.roll(q, s, 0) for s in range(-k, k + 1)])                              # noqa: E731
    line = lambda q, k: np.stack([np.pad(q, ((0, 0), (k, k)), mode="edge")[:, s:s + q.shape[1]] for s in range(2 * k + 1)])        # noqa: E731
    r = line(ring(r, 1).max(0), 1).max(0)                                # (a collar's point wholly under it)
    even = lambda q: line(ring(q, 2).mean(0), 2).mean(0)                  # noqa: E731
    k = even((r > 0).astype(float))
    np.savez_compressed(FILE, r=(even(r) / np.maximum(k, 1e-6)).astype(np.float32), on=np.minimum(even(on) * 1.4, 1).astype(np.float32))
    print("COLLARS", " ".join(f"{int(np.degrees(t)):4}:{1000 * r[i, np.abs(UP - np.radians(40)).argmin()]:.0f}" for i, t in enumerate(TURN) if i % 6 == 0), "mm at 40 degrees up")


if __name__ == "__main__":
    main()
