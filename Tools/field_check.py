"""Measures the pictures of Tools/field_shots.sh (Logs/fields): how much brighter the zone's fill makes a dark
picture (0..255 on screen), and how well a robot's light matches its zone — the share of the light that falls outside
the zone, and the share of the zone near the robot the light does not reach."""
import glob
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Logs", "fields")


def load(name, shot):
    return np.asarray(Image.open(os.path.join(ROOT, f"{name}_{shot}.png")).convert("RGB")).astype(float)


def main():
    names = sorted(os.path.basename(p)[: -len("_base.png")] for p in glob.glob(os.path.join(ROOT, "*_base.png")))
    only = [a.lower() for a in sys.argv[1:]]
    for n in names:
        if only and n not in only:
            continue
        base, beam, zone, litbase, lit = (load(n, s) for s in ("base", "beam", "zone", "litbase", "lit"))
        both = (load(n, "both") - base).max(axis=2)
        z = (zone - base).max(axis=2)
        b = (beam - base).max(axis=2)
        inside = z > 2
        light = b > 4
        fill = np.median(z[inside]) if inside.any() else 0
        l = np.abs(lit - litbase).max(axis=2)
        spill = (light & ~inside).sum() / max(1, light.sum())
        dark = (inside & ~light).sum() / max(1, inside.sum())
        near = np.percentile(both[inside], (50, 90, 99)) if inside.any() else (0, 0, 0)
        print(f"{n:15s} both +{near[0]:3.0f} / +{near[1]:3.0f} / +{near[2]:3.0f} (50/90/99 %) | dark room: base {np.median(base[inside]) if inside.any() else 0:3.0f} fill +{fill:3.0f} | lit room: fill {np.median(l[inside]) if inside.any() else 0:3.0f} | light outside the zone {spill:4.0%}, zone without light {dark:4.0%}, light peak +{np.percentile(b[light], 99) if light.any() else 0:3.0f} median +{np.median(b[light]) if light.any() else 0:3.0f}")


if __name__ == "__main__":
    main()
