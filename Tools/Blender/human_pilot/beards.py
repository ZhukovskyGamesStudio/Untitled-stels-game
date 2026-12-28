"""The beard and its moustache (how hair is laid of its hairs: grown.py; it is made by cuts.py, as every hairstyle)."""
import numpy as np

import hair
from grown import Mane, patches
from maths import step


def beard(head):
    """A full beard a few months old, trimmed with scissors: short on the cheeks, two fingers long at the chin; a moustache combed aside over the lip."""
    chin = lambda p: step(-p[:, 1], 0.045, 0.095) * step(1.600 - p[:, 2], 0.0, 0.025)                    # noqa: E731
    lip = lambda p: step(p[:, 2], 1.6055, 1.6085) * step(0.038 - np.abs(p[:, 0]), 0, 0.010) * step(1.6235 - 0.10 * np.abs(p[:, 0]) - 0.0045 * np.exp(-(p[:, 0] / 0.011) ** 2) - p[:, 2], 0, 0.004) * (p[:, 1] < -0.07)              # noqa: E731
    over = lambda p: step(p[:, 2], 1.603, 1.606) * step(0.036 - np.abs(p[:, 0]), 0, 0.006) * (p[:, 1] < -0.07)                             # (the moustache's own ground)      # noqa: E731
    jaw = lambda p: step(p[:, 2] - 1.538 - 0.42 * np.clip(p[:, 1] + 0.045, 0, 1), 0, 0.014)               # (its lower edge goes up to the ear with the jaw)      # noqa: E731
    all_ = lambda p: step(hair.bearded(p), 0.10, 0.75) * jaw(p) * (1 - over(p))                           # noqa: E731
    ground = lambda lo, hi: (lambda q: step(all_(q), lo, hi))             # noqa: E731
    def flow(p, n):
        side = np.sign(p[:, 0] + 1e-6)
        return np.stack([side * (0.10 - 0.55 * chin(p) * step(np.abs(p[:, 0]), 0.0, 0.03)), -0.45 + 0 * side, -1.0 + 0 * side], 1)
    def aside(p, n):
        return np.stack([np.tanh(p[:, 0] / 0.006) * 0.80, 0 * p[:, 0] - 0.10, 0 * p[:, 0] - 1.0], 1)
    long_ = lambda p: 0.015 + 0.019 * chin(p)                            # noqa: E731
    high = lambda p: 0.0036 + 0.0060 * chin(p)                           # noqa: E731
    leaves = lambda q, n: n[:, 2] < -0.35                                # (off the jaw's edge it hangs: it does not go round under the chin)      # noqa: E731
    m = Mane.combed(head, 230, ground(0.15, 0.5), flow, long_, high, 11, stray=0.28, sink=0.15, leaves=leaves)
    down = lambda p, n: np.array((0, -0.2, -1.0)) + 0 * p                # noqa: E731
    parts = [patches(head, 110, ground(0.02, 0.6), down, 21, wide=0.025, off=(0.0003, 0.0010), names=("stub0", "stub1", "stub2"), across=3, along=3),
             patches(head, 200, ground(0.5, 0.95), down, 22, wide=0.024, off=(0.0008, 0.0018), names=("stub0", "stub1"), across=3, along=3),
             m.cards(560, ground(0.30, 0.8), "beard", "full", (0.0100, 0.0135), 31, gather=0.25, share=(0.55, 0.85), points=3, own=0.05, out=-0.0006, roll=0.2),
             m.cards(480, ground(0.25, 0.7), "beard", "half", (0.0080, 0.0105), 32, gather=0.45, bulge=0.0012, points=4, own=0.08, roll=0.25),
             m.cards(560, ground(0.20, 0.6), "beard", "thin", (0.0060, 0.0085), 33, gather=0.50, out=0.0006, bulge=0.0016, share=(0.65, 1.0), points=5, own=0.12, roll=0.4),
             m.cards(300, ground(0.02, 0.4), "beard", "few", (0.0042, 0.0062), 34, gather=0.10, out=0.0010, share=(0.55, 1.0), points=5, own=0.20, roll=0.6, free=0.5, low=0.0005)]
    k = Mane.combed(head, 60, lip, aside, lambda p: np.clip((p[:, 2] - 1.6035) * 1.35, 0.007, 0.021) + 0.007 * step(np.abs(p[:, 0]), 0.004, 0.026), lambda p: 0.0042 + 0 * p[:, 0], 15, stray=0.14)
    parts += [patches(head, 34, lip, aside, 23, wide=0.016, off=(0.0003, 0.0009), names=("stub1", "stub2"), across=3, along=3),
              k.cards(120, lip, "beard", "full", (0.0065, 0.0085), 41, gather=0.3, points=4, own=0.05, out=-0.0010),
              k.cards(170, lip, "beard", "half", (0.0050, 0.0070), 42, gather=0.5, points=5, own=0.07, bulge=0.0010, roll=0.25),
              k.cards(110, lip, "beard", "thin", (0.0045, 0.0060), 43, gather=0.4, points=5, own=0.10, out=0.0010, roll=0.4)]
    return parts
