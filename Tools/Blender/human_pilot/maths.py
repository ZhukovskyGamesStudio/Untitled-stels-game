"""The small sums every script here uses. Plain numpy: read in Blender and outside it."""
import numpy as np


def step(x, lo, hi):
    """0 at `lo`, 1 at `hi`, smooth between (`lo` may be the larger)."""
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def bump(x, w):
    """1 at 0, gone about two `w` away."""
    return np.exp(-(x / w) ** 2)


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9)


def around(p, at, r):
    """1 at a place, gone about two `r` away (a number or one per axis)."""
    return np.exp(-(((p - np.asarray(at)) / r) ** 2).sum(-1))
