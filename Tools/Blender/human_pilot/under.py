"""Hair under a hat: pressed flat beneath the lining, let out from its edge down, left out where no one can see it."""
import numpy as np

import hats

LINING, HIDDEN = 0.0021, 0.008          # the room under a hat for hair, how far in from its edge nothing is seen, metres


class Hat:
    """One hat, or several one mesh of hair must go under (most styles have one file for all of them)."""

    def __init__(self, names, head):
        self.lines, self.head = [hats.BELOW[n] for n in names], head

    def __call__(self, x):
        """Points pressed under the lining: by the hat that comes down farthest there."""
        flat = x.reshape(-1, 3)
        _, n, h = self.head.near(flat)
        below = np.min([f(flat) for f in self.lines], axis=0)
        room = LINING + 0.9 * np.maximum(below - 0.002, 0)
        low = np.maximum(room * (1 - np.exp(-np.maximum(h, 0) / room)), 0.0005)     # (squeezed, not cut off: the layers keep their order)
        return (flat - n * np.maximum(h - low, 0)[:, None]).reshape(x.shape)

    def shows(self, x):
        """Which points come out from under it, or near enough: under any of the hats."""
        return np.max([f(x) for f in self.lines], axis=0) > -HIDDEN


def pressed(hat, arrays, hangs=False):
    """(points, faces, uvs, cards, normals) under a hat. `hangs`: a tail, that comes out from under the edge as it hangs without a hat."""
    v, f, u, c, n = arrays
    v, f = np.asarray(v, float) if hangs else hat(np.asarray(v, float)), [tuple(int(i) for i in q) for q in f]
    show = hat.shows(v)
    was = np.asarray(arrays[0], float)
    torn = lambda q: any(np.linalg.norm(v[a] - v[b]) > max(2 * np.linalg.norm(was[a] - was[b]), 0.020) for a, b in zip(q, q[1:] + q[:1]))      # (half of it held, half let out: a puff of frizz was drawn out to 7 cm)      # noqa: E731
    f = [q for q in f if any(show[i] for i in q) and not torn(q)]
    used = np.unique(np.concatenate([np.array(q) for q in f])) if f else np.zeros(0, int)
    at = np.full(len(v), -1)
    at[used] = np.arange(len(used))
    return v[used], [tuple(int(at[i]) for i in q) for q in f], np.asarray(u)[used], np.asarray(c)[used], np.asarray(n)[used]
