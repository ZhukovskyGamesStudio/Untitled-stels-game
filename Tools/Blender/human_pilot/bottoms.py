"""Trousers cut by their numbers (patterns.py) and hung on the wearer with his shoes on. The waist and the seat are the same for all."""
import numpy as np

import field
import sew
from humanlib import sdf
from maths import step
from patterns import ANKLE, HIP, KNEE, WAIST, mirrored


def shape(P):
    soft = field.body().blurred(0.012)
    r0, r1, r2 = P.LEG

    def f(p):
        q = mirrored(p)
        z = q[..., 2]
        skin = np.maximum(soft(q) - np.interp(z, (0.75, 0.90, 1.0), (0.012, 0.010, 0.006)), 0.12 - z)
        skin = np.maximum(skin, q[..., 0] - 0.20)
        hand = np.linalg.norm(q - (0.27, -0.01, 0.95), axis=-1) - 0.09                  # (not the hands beside the hips)
        skin = np.maximum(skin, -hand)
        deep = 1 + (P.DEEP - 1) * step(z, 0.45, 0.10)                                     # the leg's end: deeper than wide, over the instep and the heel
        r = q * np.stack([np.ones_like(z), 1 / deep, np.ones_like(z)], -1)
        leg = sdf.smin(sdf.cone(q, HIP, KNEE, r0, r1), sdf.cone(r, KNEE, ANKLE + (0, 0, -0.06), r1, r2), 0.03)
        # (the hips are everybody's: every top was hung over them)
        leg = sdf.smax(leg, z - 0.92, 0.04)
        return sdf.smin(skin, leg, 0.02)
    return f


def pattern(P, cut, length, loose, uneven, cuff):
    p = cut.copy()
    z = cut[:, 2]
    q = mirrored(cut)
    down = np.clip(0.84 - z, 0, 1)
    p[:, 2] -= (length - 1) * down * (0.45 + 0.75 * step(z, 0.62, 0.20))
    t = np.clip((HIP[2] - z) / (HIP[2] - ANKLE[2]), 0, 1)
    axis = HIP + (ANKLE - HIP) * t[:, None]
    grow = (loose - 1) * step(z, 0.86, 0.76)
    off = (q - axis) * grow[:, None]
    if P.CUFF:                                                           # gathered at the ankle: a rib, or a cord drawn through the hem
        rib = 1 - step(z, P.LEG_END + P.CUFF - 0.004, P.LEG_END + P.CUFF + 0.006)
        away = q - axis
        off += rib[:, None] * (away / np.maximum(np.linalg.norm(away[:, :2], axis=1), 1e-6)[:, None] * cuff - away)
    p[:, 0] += off[:, 0] * np.sign(cut[:, 0])
    p[:, 1] += off[:, 1]
    band = step(z, WAIST - 0.045, WAIST - 0.036)
    p[:, :2] *= (1 - 0.02 * band)[:, None]
    return p + (sew.wander(cut, uneven, 0.25, 11) + sew.wander(cut, 0.5 * uneven, 0.09, 12)) * step(0.98 - z, 0, 0.08)[:, None], band


def make(P, name, body, cell=0.005, seconds=2.0, log=print):
    """`body`: the wearer with his shoes on."""
    slope = lambda p: P.SLOPE * (0.02 - p[..., 1])
    o = sew.cloth(name, shape(P), (0.0, -0.24, 0.02), (0.21, 0.22, 1.05), cell, (lambda p: WAIST - p[..., 2], lambda p: p[..., 2] - P.LEG_END - slope(p)))
    cut = sew.points(o)
    rest, band = pattern(P, cut, **P.SEWN)
    wide = P.CUFF or 0.015
    hemmed = 1 - step(cut[:, 2] - slope(cut), P.LEG_END + wide - 0.003, P.LEG_END + wide + 0.003)
    sew.drape(o, body, rest, seconds, held=cut[:, 2] > WAIST - 0.03, weight=P.CLOTH["weight"], bend=P.CLOTH["bend"], stiffer=1 + 4 * band + P.CLOTH["hemmed"] * hemmed,
              thick=min(0.005, cell * 0.8), log=log)
    return o
