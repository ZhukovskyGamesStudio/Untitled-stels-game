"""The minibus's cab, everything the people in front sit on, hold and look at: two sewn vinyl seats on their steel frames, the moulded dash with its
gauge hood, centre stack, glovebox and vents, the steering wheel and its column, the gear lever and the handbrake, the belts on the door posts, the
doors' padded cards. Dense shapes with worn materials beside game meshes of few triangles (guards/kit.py), laid out square in van.py's measures (the
driver at -x); inside.py bends them with the linings and bakes them onto one sheet. A group is an object of the game: what ends in a door's name
rides on that door, AccentSteering turns."""
import math
import random

import bmesh
import numpy as np
from mathutils import Matrix as M, Vector as V

import car
import shapes as s
import van
from guards import kit
from guards.kit import at, box, group, lathe, put, wire
from van import (BACK_FOOT, BELT_Z, BRAKE_ROOT, CONSOLE, CUSHION_Z, DRIVER_X, FLOOR_Z, FRONT_DOOR, GEAR_KNOB, GEAR_ROOT, IN_X, LEAN, POD, RADIO_SHIFT,
                 REAR_POST, SEATS, SKIN, SLIDE, STEER_HUB, TAIL_Y)

from .soft import Skin, band, bell, cushion, folds, noise, smooth, step
from .trim import along, circle, facing, plate, rounded, sweep

R = random.Random(5)
X, Y, Z = V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1))
POST_X = 1.098                             # the door posts' lining, where the belts hang


def block(size, loc, r, m, rot=(0, 0, 0), taper=(1, 1), lo=True, holes=(), X_=None, bevel=0.0):
    """A moulded box with round edges; the holes are in the dense one and in the game's."""
    hi, low = s.rbox(size, loc, r=r, seg=5, rot=rot, taper=taper), s.rbox(size, loc, r=r, seg=1, rot=rot, taper=taper)
    for h in holes:
        hi, low = s.boolean(hi, h()), s.boolean(low, h())
    if holes:
        s.bevel_edges(hi, 0.0022, 2, angle=50)
    return put(hi, m, X_, bevel, lo=low if lo else None)


def knurled(r, h, m, X_, teeth=18, deep=0.0008, lo=10, cap=0.0025):
    """A turned knob with a ribbed side."""
    bm = bmesh.new()
    n = teeth * 8
    rows = []
    for k, (rr, z) in enumerate(((r, 0), (r, h - cap), (r - cap * 0.3, h - cap * 0.3), (r - cap, h), (r * 0.45, h + 0.0004))):
        rows.append([bm.verts.new(((rr - (deep * (0.5 + 0.5 * math.cos(teeth * 2 * math.pi * i / n)) if k < 3 else 0)) * math.cos(2 * math.pi * i / n),
                                   (rr - (deep * (0.5 + 0.5 * math.cos(teeth * 2 * math.pi * i / n)) if k < 3 else 0)) * math.sin(2 * math.pi * i / n), z)) for i in range(n)])
    for a, b in zip(rows, rows[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(rows[-1])
    bm.faces.new(rows[0][::-1])
    low = None
    if lo:
        low = bmesh.new()
        q = [[low.verts.new((rr * math.cos(2 * math.pi * i / lo), rr * math.sin(2 * math.pi * i / lo), z)) for i in range(lo)] for rr, z in ((r, 0), (r, h - cap * 0.6), (r - cap * 0.8, h))]
        for a, b in zip(q, q[1:]):
            for i in range(lo):
                low.faces.new((a[i], a[(i + 1) % lo], b[(i + 1) % lo], b[i]))
        low.faces.new(q[-1])
    return put(bm, m, X_, 0.0, lo=low)


def hoop(pr, m, X_, seg=64, lo=20, few=None):
    """A turned ring with a hole through it: the closed profile (r, z) about the local z (kit.lathe closes its ends with discs). `few`: the game's profile."""
    return put(car.revolve(pr, seg), m, X_, 0.0, lo=car.revolve(few or pr, lo) if lo else None)


def phillips(p, way, r=0.0045, m="screw"):
    """A cross-headed screw, baked only."""
    F = facing(p, way)
    lathe([(0, r * 0.5), (r * 0.55, r * 0.42), (r, r * 0.08), (r, -0.001), (0, -0.001)], m, F, 24, 0.0, lo=False)
    a = R.random() * 1.5
    for k in (0, 1):
        box((r * 1.1, r * 0.22, r * 0.2), "hole", F @ M.Translation((0, 0, r * 0.47)) @ M.Rotation(a + k * math.pi / 2, 4, "Z"), 0.0, lo=False)


# --------------------------------------------------------------------------- the seats

def quilted(wide, pleat, at_, high=0.0085, ends=(-9, 9), bulge=0.013, seed=0, half=0.23):
    """A sewn face: pleats across its middle between two seams, a full roll beyond each."""
    def relief(p, n):
        x, y, ax = p[:, 0], p[:, 1], np.abs(p[:, 0])
        top = step(0.30, 0.80, n[:, 2])
        mid = step(wide + 0.0015, wide - 0.0015, ax) * step(ends[0] - 0.002, ends[0] + 0.002, y) * step(ends[1] + 0.002, ends[1] - 0.002, y)
        q = (y - at_) / pleat
        q = q - np.floor(q)
        near = np.minimum(q, 1 - q) * pleat
        hump = high * (1 - np.abs(2 * q - 1) ** 2.4) * (1 - 0.5 * (ax / wide) ** 6) - 0.0032 * bell(near, 0.0017)
        seam = bell(ax - wide, 0.0030)
        out = mid * hump - 0.0085 * seam * step(ends[0] - 0.01, ends[0], y) * step(ends[1] + 0.01, ends[1], y)
        for e in ends:
            out -= 0.0075 * bell(y - e, 0.0030) * step(wide + 0.004, wide, ax)
        out += (1 - mid) * bulge * np.clip(1 - ((ax - (wide + half) / 2) / ((half - wide) / 2 + 0.012)) ** 2, 0, 1)
        out *= top
        # the cloth gathered along its seams, and the slack where people bend it
        puck = noise(p * (62, 9, 9), seed + 1) * bell(near, 0.010) * mid + noise(p * (11, 70, 11), seed + 2) * bell(ax - wide, 0.016)
        out += top * 0.0016 * puck
        out += 0.0022 * noise(p * 7, seed + 3) + 0.0008 * noise(p * 21, seed + 4)
        out -= (1 - mid) * 0.0034 * (1 - folds(p * (5, 19, 13), seed + 5)) * step(0.05, 0.4, np.abs(n[:, 2]) + 0.4 * np.abs(n[:, 0]))
        return out
    return relief


def corded(skin, X_, a, b, h, r, narrow, cord=0.0042):
    """The cord sewn round a cushion's upper edge: a round-cornered loop in the cushion's own axes, let down onto its cloth half-way round the edge."""
    loop = spaced2(rounded([(-a + r * 0.3, -b + r * 0.3), (a - r * 0.3, -b + r * 0.3), (a - r * 0.3, b - r * 0.3), (-a + r * 0.3, b - r * 0.3)], r * 0.9, 9), 0.012)
    turn, pts = X_.to_3x3(), []
    for k, (u, v) in enumerate(loop):
        d = V((loop[(k + 1) % len(loop)][0] - loop[k - 1][0], loop[(k + 1) % len(loop)][1] - loop[k - 1][1], 0)).normalized()
        out = V((d.y, -d.x, 0))
        out = out if out.x * u + out.y * v > 0 else -out
        at_, n = skin.drop(X_ @ (V((u * narrow(v), v, h - r * 0.3)) + (out + Z) * 0.05), turn @ (-out - Z))
        pts.append(at_ + n * cord * 0.5)
    wire([smooth(pts, True, 2)], "piping", cord, res=3, cyc=True, tol=0.0025)


def seat(k, x, y, w):
    """One seat: a deep cushion, a back leaning off it, a headrest on two posts, a pressed frame on slides; a lever to move it, a wheel to lean it."""
    wide, half, name = w * 0.30, w / 2 - 0.006, "Seat"
    group(name)
    kit.bind("-", 1.0, 1.25)
    door = -1 if x < 0 else 1
    sat = (0.019, 0.013)[k]
    quilt = quilted(wide, 0.058, 0.004, ends=(-0.176, 0.175), seed=11 * k, half=half)

    def rub(p, n):
        return 0.95 * bell(np.hypot(p[:, 0], p[:, 1] - 0.01), 0.17) * step(0.2, 0.8, n[:, 2]) + 0.9 * step(0.15, 0.21, p[:, 0] * door) * bell(p[:, 1] + 0.05, 0.17) + 0.7 * bell(p[:, 1] + 0.235, 0.03) * bell(p[:, 0], 0.16)

    def pressed(p, n):
        out = quilt(p, n) - sat * bell(np.hypot(p[:, 0], (p[:, 1] - 0.035) * 0.9), 0.14) * step(0.2, 0.9, n[:, 2])
        return out - 0.008 * step(0.12, 0.20, p[:, 0] * door) * bell(p[:, 1] + 0.02, 0.14) * step(0.1, 0.7, n[:, 2])
    base = cushion((w - 0.012, 0.490, 0.135), 0.046, "vinyl", at(x, y - 0.005, CUSHION_Z - 0.0665), pressed, 1500, 0.0032, use=rub,
                   shape=lambda p: p * np.stack([1 - 0.05 * step(0.0, 0.245, p[:, 1]), np.ones(len(p)), np.ones(len(p))], 1))
    skin = Skin(base)
    kit.bind("-", 0.8, 1.0)
    corded(skin, at(x, y - 0.005, CUSHION_Z - 0.0665), w / 2 - 0.006, 0.245, 0.0675, 0.046, lambda v: 1 - 0.05 * step(0.0, 0.245, v))
    # the back: its face forward, leaning
    lean = M.Translation((x, y + 0.27, BACK_FOOT)) @ M.Rotation(-LEAN, 4, "X")
    F = lean @ M.Translation((0, 0, 0.292)) @ M((((1, 0, 0, 0)), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))      # (x across, y up the back, z out of its face)
    kit.bind("-", 1.0, 1.15)
    quilt2 = quilted(wide * 0.98, 0.058, 0.012, ends=(-0.220, 0.215), seed=11 * k + 5, half=half)

    def behind(p, n):
        """The back's own back: a stretched panel sewn round, a slack pocket on it."""
        b = step(-0.30, -0.85, n[:, 2])
        px, py = np.abs(p[:, 0]), p[:, 1]
        edge = np.minimum(w / 2 - 0.040 - px, 0.262 - np.abs(py))
        out = -0.0045 * bell(edge, 0.0028) + 0.003 * step(0.0, 0.05, edge)
        pocket = step(0.160, 0.156, px) * step(-0.185, -0.181, py) * step(0.045, 0.041, py)
        sag = bell(px, 0.10) * bell(py - 0.03, 0.07)
        out += pocket * (0.0035 + 0.013 * sag + 0.0022 * noise(p * (26, 5, 1), 7 * k + 2) * step(-0.05, 0.04, py)) + 0.0022 * bell(py - 0.036, 0.004) * step(0.160, 0.156, px)
        return b * out

    def leant(p, n):
        out = quilt2(p, n) + behind(p, n)
        return out - 0.010 * bell(p[:, 0], 0.15) * bell(p[:, 1] - 0.10, 0.13) * step(0.2, 0.9, n[:, 2]) + 0.008 * bell(p[:, 0], 0.16) * bell(p[:, 1] + 0.13, 0.07) * step(0.2, 0.9, n[:, 2])

    def rub2(p, n):
        face = step(0.2, 0.8, n[:, 2])
        return 0.85 * face * bell(np.hypot(p[:, 0], (p[:, 1] - 0.09) * 0.7), 0.15) + 0.9 * step(0.13, 0.21, p[:, 0] * door) * bell(p[:, 1] + 0.10, 0.18) + 0.5 * bell(p[:, 1] - 0.285, 0.03)
    back = cushion((w - 0.012, 0.600, 0.130), 0.050, "vinyl", F, leant, 1700, 0.0034, use=rub2,
                   shape=lambda p: p * np.stack([1 - 0.13 * step(0.02, 0.32, p[:, 1]), np.ones(len(p)), 1 - 0.20 * step(-0.1, 0.32, p[:, 1])], 1))
    skin = Skin(back)
    kit.bind("-", 0.8, 1.0)
    corded(skin, F, w / 2 - 0.006, 0.300, 0.065, 0.050, lambda v: 1 - 0.13 * step(0.02, 0.32, v))
    # the headrest
    top = van.back_top(x, y)
    H = M.Translation(top + V((0, 0.012, 0.128))) @ M.Rotation(-LEAN, 4, "X") @ M((((1, 0, 0, 0)), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    kit.bind("-", 1.0, 1.1)
    hw = min(0.27, w - 0.1)
    cushion((hw, 0.155, 0.088), 0.040, "vinyl", H, lambda p, n: 0.0018 * noise(p * 9, k + 40) - 0.006 * bell(np.abs(p[:, 0]) - hw * 0.30, 0.003) * step(0.1, 0.7, n[:, 2])
            + 0.004 * step(hw * 0.30, hw * 0.28, np.abs(p[:, 0])) * step(0.1, 0.7, n[:, 2]) - 0.0045 * bell(p[:, 2] + 0.012, 0.0025) + 0.0015 * noise(p * (60, 9, 9), k + 41) * bell(np.abs(p[:, 0]) - hw * 0.30, 0.012),
            420, 0.0032, use=lambda p, n: 0.7 * step(0.3, 0.9, n[:, 2]) * bell(np.hypot(p[:, 0], p[:, 1]), 0.07))
    kit.bind("-", 0.8, 0.9)
    for dx in (-0.07, 0.07):
        a = top + V((dx, -0.012, -0.04))
        kit.pipe(a, a + V((0, 0.018, 0.135)), 0.0062, "chrome", 20, 0.0004)
        lathe([(0.0064, 0), (0.014, 0), (0.014, 0.004), (0.010, 0.009), (0.0064, 0.010)], "plastic", M.Translation(top + V((dx, -0.004, 0.0035))) @ M.Rotation(-LEAN, 4, "X"), 28, lo=8)
    # its frame: a pressed tray under the cushion on a riser, two slides on the floor, hinge plates at the back's foot
    kit.bind("-", 0.8, 0.75)
    tray = [(-0.215, 0.868), (-0.222, 0.905), (0.235, 0.905), (0.235, 0.858), (0.20, 0.848), (-0.19, 0.848)]
    put(car.prism([(y + a, b) for a, b in tray], "X", x - w / 2 + 0.028, x + w / 2 - 0.028, r=0.010, seg=3), "frame", None, 0.0, lo=car.prism([(y + a, b) for a, b in tray], "X", x - w / 2 + 0.028, x + w / 2 - 0.028, r=0.0))
    hx = (w - 0.13) / 2
    for sx in (-1, 1):
        side = [(y - 0.175, FLOOR_Z + 0.036), (y + 0.165, FLOOR_Z + 0.036), (y + 0.150, 0.852), (y - 0.160, 0.852)]
        hole = rounded([(y - 0.110, FLOOR_Z + 0.090), (y + 0.100, FLOOR_Z + 0.090), (y + 0.090, 0.800), (y - 0.100, 0.800)], 0.035, 7)
        plate(rounded(side, 0.018, 4), "X", x + sx * hx - 0.003, x + sx * hx + 0.003, "frame", 0.0012, [hole], fine=True)
        sweep([(0.004, 0.0), (0.004, 0.010), (-0.004, 0.010), (-0.004, 0.0)], [(V((x + sx * hx, a, b)), X * sx, V((0, a - y, b - 0.70)).normalized()) for a, b in hole], "frame", True, 0.001, lo=False)
        kit.bind("-", 0.8, 0.7)
        box((0.040, 0.420, 0.016), "zinc", at(x + sx * hx, y - 0.005, FLOOR_Z + 0.012), 0.002)
        box((0.022, 0.360, 0.018), "zinc", at(x + sx * hx, y - 0.005, FLOOR_Z + 0.028), 0.002)
        for dy in (-0.185, 0.175):
            kit.bolts([((x + sx * hx, y + dy, FLOOR_Z + 0.022), M.Rotation(R.random(), 4, "Z"))], "screw", M.Identity(4), 0.0075, 0.005)
        # the hinge's plate and its cover
        sd = x + sx * (w / 2 - 0.004)
        o = rounded([(y + 0.10, 0.868), (y + 0.265, 0.868), (y + 0.350, BACK_FOOT + 0.11), (y + 0.352, BACK_FOOT + 0.20), (y + 0.305, BACK_FOOT + 0.20), (y + 0.255, BACK_FOOT + 0.085), (y + 0.10, 0.915)], 0.012, 4)
        plate(o, "X", *sorted((sd - sx * 0.004, sd + sx * 0.003)), "frame", 0.001, fine=True)
        C = facing((sd + sx * 0.003, y + 0.262, BACK_FOOT + 0.020), (sx, 0, 0))
        lathe([(0, 0.011), (0.020, 0.0105), (0.031, 0.007), (0.034, 0.0), (0, 0)], "plastic", C, 44, lo=14)
        kit.bolts([((sd + sx * 0.0045, y + a, b), M.Rotation(math.pi / 2, 4, "Y")) for a, b in ((0.135, 0.892), (0.330, BACK_FOOT + 0.165))], "screw", M.Identity(4), 0.006, 0.004)
    kit.bind("-", 0.8, 0.75)
    out = x + door * (w / 2 + 0.006)
    knurled(0.030, 0.022, "plastic", facing((out + door * 0.002, y + 0.262, BACK_FOOT + 0.020), (door, 0, 0)), 14, 0.0022, lo=12)      # the wheel that leans the back
    wire([[(x - 0.12, y - 0.20, FLOOR_Z + 0.055), (x - 0.12, y - 0.262, FLOOR_Z + 0.060), (x - 0.105, y - 0.275, FLOOR_Z + 0.061), (x + 0.105, y - 0.275, FLOOR_Z + 0.061), (x + 0.12, y - 0.262, FLOOR_Z + 0.060),
           (x + 0.12, y - 0.20, FLOOR_Z + 0.055)]], "zinc", 0.0052)                 # the bar that lets the slides go
    # the buckle on its stalk, by the walkway
    inner = -door
    bx = x + inner * (w / 2 + 0.012)
    wire([[(bx, y + 0.165, 0.865), (bx, y + 0.15, 0.92), (bx + inner * 0.004, y + 0.135, 0.985)]], "webbing", 0.0075)
    block((0.020, 0.042, 0.070), (bx + inner * 0.005, y + 0.126, 1.018), 0.006, "plastic", rot=(0.20, 0, 0))
    block((0.014, 0.030, 0.012), (bx + inner * 0.005, y + 0.119, 1.052), 0.003, "button", rot=(0.20, 0, 0), lo=False)
    return base, back, F


def belt(sign):
    """A lap-and-shoulder belt on the door post: its guide up there, the webbing hanging slack to the reel by the floor, the tongue on it."""
    group("CabDash")                                              # (it leans with the walls)
    kit.bind("-", 0.8, 0.9)
    x, y = sign * POST_X, -0.742
    o = rounded([(y - 0.028, 1.795), (y + 0.028, 1.795), (y + 0.021, 1.872), (y - 0.021, 1.872)], 0.011, 5)
    plate(o, "X", *sorted((x, x - sign * 0.010)), "plastic", 0.002, fine=True)
    lathe([(0, 0.014), (0.010, 0.013), (0.0125, 0.009), (0.0125, 0), (0, 0)], "chrome", facing((x - sign * 0.010, y, 1.852), (-sign, 0, 0)), 30, lo=9)
    sway = [(0.014, 1.803), (0.022, 1.70), (0.030, 1.50), (0.033, 1.30), (0.030, 1.10), (0.022, 0.92), (0.016, 0.80), (0.014, 0.720)]
    pts = [V((x - sign * a, y + 0.004 * math.sin(b * 9), b)) for a, b in sway]
    line = [V(kit.spline(pts[max(k - 1, 0)], pts[k], pts[k + 1], pts[min(k + 2, len(pts) - 1)], t)) for k in range(len(pts) - 1) for t in (0, 0.25, 0.5, 0.75)] + [pts[-1]]

    def web(u, v):
        t = u * (len(line) - 1)
        k = min(int(t), len(line) - 2)
        p = line[k].lerp(line[k + 1], t - k)
        twist = 0.34 * math.sin(u * 4.2) ** 3
        w = 0.046 * (v - 0.5)
        return p + V((-sign * (w * math.sin(twist) + 0.0015 * math.sin(v * math.pi)), w * math.cos(twist), 0))
    kit.surf(web if sign > 0 else (lambda u, v: web(u, 1 - v)), 90, 10, 0.0016, "webbing", bevel=0.0, lo=0.7)
    t = V((x - sign * 0.033, y, 1.245))                           # (the tongue, slid down to a stop)
    plate([(y + a, t.z + b) for a, b in rounded([(-0.031, -0.020), (0.031, -0.020), (0.031, 0.012), (0.012, 0.018), (0.012, 0.050), (-0.012, 0.050), (-0.012, 0.018), (-0.031, 0.012)], 0.005, 4)], "X",
          t.x - 0.0016, t.x + 0.0016, "chrome", 0.0006, [rounded([(y - 0.006, t.z + 0.030), (y + 0.006, t.z + 0.030), (y + 0.006, t.z + 0.040), (y - 0.006, t.z + 0.040)], 0.002, 2)], fine=True)
    block((0.011, 0.064, 0.026), (t.x, y, t.z - 0.014), 0.004, "plastic")
    block((0.050, 0.092, 0.140), (sign * (POST_X - 0.022), y, 0.655), 0.010, "plastic", taper=(0.9, 0.92))           # the reel's cover
    block((0.012, 0.052, 0.006), (sign * (POST_X - 0.016), y, 0.726), 0.002, "hole", lo=False)


def seats():
    for k, (x, y, w) in enumerate(SEATS):
        base, back, F = seat(k, x, y, w)
        if k:
            continue
        # the driver's: its edge by the door worn through and taped
        skin = Skin(base)
        kit.bind("-", 0.8, 1.0)
        for c, a, wide in ((-0.120, 0.10, 0.050), (-0.070, -0.16, 0.050), (-0.020, 0.05, 0.048)):
            line = [(x - w / 2 + 0.085 - 0.02 * q, y + c + a * 0.06 * q, CUSHION_Z + 0.05 - 0.012 * q) for q in np.linspace(0, 1, 6)]
            band(skin, line, wide, (0.45, 0, -1), "tape", tear=0.006, seed=int(c * 100) + 40, ripple=0.0006, lo=1.0)
        down = [(x - w / 2 - 0.05, y + c, CUSHION_Z - 0.022 - 0.045 * q) for c in (-0.07,) for q in np.linspace(0, 1, 6)]
        band(skin, down, 0.145, (1, 0, -0.15), "tape", tear=0.008, seed=77, ripple=0.0008, lo=1.0)
    for sign in (-1, 1):
        belt(sign)


# --------------------------------------------------------------------------- the dash

PAD = [(-1.895, 1.172), (-1.862, 1.196), (-1.815, 1.212), (-1.770, 1.222), (-1.730, 1.229), (-1.700, 1.2325), (-1.676, 1.2290), (-1.657, 1.2175), (-1.648, 1.2010), (-1.650, 1.1860), (-1.659, 1.1770), (-1.676, 1.1735)]
DASH_X, FACE = van.DASH_X, van.FACE_Y
TOP, LOW = 1.1740, 0.9650                 # the face panel, up and down
VENTS, BOXED = (-1.0, 1.0), (0.66, 1.04)
SWITCHES = (-0.915, -0.867, -0.819), 1.105


def dash():
    """The dash: a padded vinyl top gone hard in the sun, folded over the panel's edge; the moulded panel with its round vents, switches, glovebox and the
    crew's own toggles; the knee roll along its foot."""
    group("CabDash")
    kit.bind("-", 1.0, 0.95)
    long = [0.0]
    for a, b in zip(PAD, PAD[1:]):
        long.append(long[-1] + math.dist(a, b))

    def rail(t):
        d = t * long[-1]
        k = next((i for i in range(len(long) - 2) if d <= long[i + 1]), len(long) - 2)
        q = (d - long[k]) / (long[k + 1] - long[k])
        g = lambda i: V((0, *PAD[min(max(i, 0), len(PAD) - 1)]))
        return V(kit.spline(g(k - 1), g(k), g(k + 1), g(k + 2), q))
    nu, nv = 560, 78
    cols, rows = np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1)
    base = [rail(t) for t in rows]
    tang = [(base[min(j + 1, nv)] - base[max(j - 1, 0)]).normalized() for j in range(nv + 1)]
    nrm = [V((0, -t.z, t.y)) for t in tang]
    xs = -DASH_X + 2 * DASH_X * cols
    pts = np.array([[(x, b.y, b.z) for b in base] for x in xs]).reshape(-1, 3)
    along_ = np.tile(rows * long[-1], nu + 1)
    x = pts[:, 0]
    h = 0.0016 * noise(pts * (3, 9, 9), 3) + 0.0007 * noise(pts * (16, 30, 30), 4)
    lip = long[-1] - 0.105
    h -= 0.0034 * bell(along_ - lip, 0.0022)                      # a seam along the lip, its two rows of stitches
    for off in (-0.007, 0.007):
        h -= 0.0009 * bell(along_ - lip - off, 0.0013) * step(-0.15, 0.25, np.cos(x * 2 * math.pi / 0.0075))
    for xx in (-0.335, 0.335):
        h -= 0.0030 * bell(x - xx, 0.0022)
        for off in (-0.007, 0.007):
            h -= 0.0008 * bell(x - xx - off, 0.0013) * step(-0.15, 0.25, np.cos(along_ * 2 * math.pi / 0.0075))
    # the sun split it: from the windscreen in, the edges curled up
    for xx, far, bend, seed in ((0.18, 0.115, 0.03, 1), (-0.18, 0.06, -0.02, 2), (0.47, 0.075, -0.03, 3), (0.93, 0.13, 0.05, 5)):
        path = xx + bend * (along_ / 0.1) ** 1.5 + 0.008 * noise(np.stack([along_ * 34, along_ * 0, along_ * 0], 1), seed)
        open_ = step(far, far * 0.55, along_)
        d = np.abs(x - path)
        h += open_ * (-0.0060 * bell(d, 0.0016 + 0.0016 * open_) + 0.0030 * bell(d - 0.0065, 0.0050))
    pos = pts + np.tile(np.array([n[:] for n in nrm]), (nu + 1, 1)) * h[:, None]
    pos = pos.reshape(nu + 1, nv + 1, 3)
    top = kit.surf(lambda u, v: pos[int(round(u * nu)), int(round(v * nv))], nu, nv, 0.006, "dashvinyl", bevel=0.0, lo=1.3)
    top.reach = 0.010
    # the demister's slots under the glass
    for a, b in ((-0.86, -0.22), (0.22, 0.86)):
        o = rounded([(a, -1.838), (b, -1.838), (b, -1.812), (a, -1.812)], 0.010, 5)
        z0 = 1.2095
        sweep([(0, 0), (0.0045, 0.001), (0.0045, 0.004), (0, 0.004)], [(V((p[0], p[1], z0 + (p[1] + 1.825) * 0.30)), V((0, 0, 1)), V((p[0] - (a + b) / 2, (p[1] + 1.825) * 22, 0)).normalized()) for p in spaced2(o, 0.05)], "plastic", True, 0.0005, lo=False)
        box((b - a - 0.006, 0.022, 0.002), "hole", at((a + b) / 2, -1.825, z0 + 0.0016, rx=0.29), 0.0, lo=False)
        n = int((b - a) / 0.014)
        for k in range(1, n):
            box((0.0035, 0.022, 0.004), "plastic", at(a + (b - a) * k / n, -1.825, z0 + 0.003, rx=0.29), 0.0005, lo=False)
    # the panel
    kit.bind("-", 1.0, 1.1)
    (gx, gz), gw, gh = BOXED, 0.204, 0.067
    lid = rounded([(gx - gw, gz - gh), (gx + gw, gz - gh), (gx + gw, gz + gh), (gx - gw, gz + gh)], 0.016, 6)
    bank = rounded([(SWITCHES[0][0] - 0.027, SWITCHES[1] - 0.026), (SWITCHES[0][-1] + 0.027, SWITCHES[1] - 0.026), (SWITCHES[0][-1] + 0.027, SWITCHES[1] + 0.026), (SWITCHES[0][0] - 0.027, SWITCHES[1] + 0.026)], 0.007, 4)
    holes = [circle(v, 1.10, 0.043, 40) for v in VENTS] + [lid, bank]
    panel = [(-DASH_X, LOW), (DASH_X, LOW), (DASH_X, TOP), (-DASH_X, TOP)]
    plate(panel, "Y", FACE - 0.030, FACE, "dash", 0.0035, holes, fine=True)
    box((2 * DASH_X, 0.004, TOP - LOW), "hole", at(0, FACE - 0.031, (TOP + LOW) / 2), 0.0)
    sweep([(-0.002, -0.002), (0.0016, -0.002), (0.0024, 0), (0.0016, 0.002), (-0.002, 0.002)], along((-DASH_X + 0.01, FACE, 1.150), (-0.80, FACE, 1.150), (0, 1, 0), (0, 0, 1)), "dash", lo=False)
    sweep([(-0.002, -0.002), (0.0016, -0.002), (0.0024, 0), (0.0016, 0.002), (-0.002, 0.002)], along((0.20, FACE, 1.150), (DASH_X - 0.01, FACE, 1.150), (0, 1, 0), (0, 0, 1)), "dash", lo=False)
    for xx in (-1.10, -0.945, 0.22, 0.41, 0.92, 1.10):
        phillips((xx, FACE + 0.0005, 0.985), (0, 1, 0))
    # its glovebox: a lid sitting a hair proud, sprung at one corner, a sunk latch
    block((2 * gw - 0.006, 0.018, 2 * gh - 0.006), (gx, FACE - 0.001, gz), 0.0060, "dash", rot=(0.018, 0.010, 0.006))
    o = rounded([(gx - 0.050, gz + 0.030), (gx + 0.050, gz + 0.030), (gx + 0.050, gz + 0.054), (gx - 0.050, gz + 0.054)], 0.007, 5)
    sweep([(-0.002, -0.002), (0.0035, -0.001), (0.0035, 0.003), (-0.002, 0.004)], [(V((p[0], FACE + 0.0078, p[1])), Y, V((p[0] - gx, 0, (p[1] - gz - 0.042) * 4)).normalized()) for p in spaced2(o, 0.02)], "chrome", True, 0.0005, lo=False)
    box((0.096, 0.0015, 0.020), "hole", at(gx, FACE + 0.0085, gz + 0.042), 0.0, lo=False)
    block((0.050, 0.012, 0.014), (gx, FACE + 0.012, gz + 0.041), 0.004, "chrome")
    lathe([(0, 0.003), (0.0075, 0.003), (0.0085, 0.001), (0.0085, 0), (0, 0)], "chrome", facing((gx + 0.085, FACE + 0.008, gz + 0.042), (0, 1, 0)), 28, 0.0002, lo=False)
    # the round vents: a ring, five blades on their rod, one turned the other way by hand
    for v in VENTS:
        F = facing((v, FACE, 1.10), (0, 1, 0))
        hoop([(0.0335, -0.016), (0.0415, -0.016), (0.0485, 0.0), (0.0485, 0.0035), (0.0455, 0.0075), (0.0385, 0.0075), (0.0345, 0.001)], "plastic", F, 72, 20,
             [(0.0335, -0.016), (0.0495, 0.0), (0.0480, 0.0075), (0.0375, 0.0080)])
        box((0.084, 0.002, 0.084), "hole", at(v, FACE - 0.020, 1.10), 0.0)
        turn = F @ M.Rotation(0.30 if v < 0 else -0.85, 4, "Z")
        for k in range(-2, 3):
            half_ = math.sqrt(0.0335 ** 2 - (k * 0.0125) ** 2)
            block((2 * half_, 0.0022, 0.016), (0, 0, 0), 0.001, "plastic", X_=turn @ M.Translation((0, k * 0.0125, -0.006)) @ M.Rotation(0.55, 4, "X"))
        box((0.0035, 0.056, 0.003), "plastic", turn @ M.Translation((0, 0, 0.001)), 0.001, lo=False)
        knurled(0.005, 0.006, "plastic", turn @ M.Translation((0, 0, 0.002)), 10, 0.0006, lo=0)
    # the bank of rockers by the door, each with its mark; the crew's own toggles on a bit of sheet
    xs, z = SWITCHES
    block((0.150, 0.012, 0.052), ((xs[0] + xs[-1]) / 2, FACE - 0.008, z), 0.004, "plastic")
    for k, xx in enumerate(xs):
        block((0.040, 0.014, 0.040), (xx, FACE - 0.002, z), 0.0035, "plastic", rot=((0.16, -0.16, 0.16)[k], 0, 0))
        box((0.030, 0.0012, 0.0016), "hole", at(xx, FACE + 0.0055, z), 0.0, lo=False)
        dy = FACE + 0.0052 + (0.0022 if k != 1 else -0.0003)
        for m_ in ((((-0.006, 0.010), (0.006, 0.010)), ((-0.006, 0.013), (0.006, 0.013))), (((-0.005, 0.008), (0.005, 0.014)), ((-0.005, 0.014), (0.005, 0.008))), (((0, 0.007), (0, 0.015)), ((-0.004, 0.011), (0.004, 0.011))))[k]:
            (a, b), (c, d) = m_
            wire([[(xx + a, dy, z + b), (xx + c, dy, z + d)]], "ink_pale", 0.0007, lo=False)
    px, pz = -0.318, 1.125
    plate([(px + a, pz + b) for a, b in rounded([(-0.060, -0.024), (0.060, -0.022), (0.061, 0.024), (-0.059, 0.023)], 0.003, 2)], "Y", FACE, FACE + 0.0022, "alu", 0.0005)
    for k, xx in enumerate((-0.036, 0.0, 0.036)):
        F = facing((px + xx, FACE + 0.0022, pz), (0, 1, 0))
        lathe([(0, 0.0055), (0.0050, 0.0055), (0.0062, 0.004), (0.0062, 0), (0, 0)], "screw", F, 6, 0.0003, lo=False)
        tilt = F @ M.Rotation((-0.45, 0.45, -0.45)[k], 4, "X")
        lathe([(0.0016, 0.003), (0.0019, 0.012), (0.0030, 0.019), (0.0026, 0.0215), (0, 0.0225)], "chrome", tilt, 16, 0.0, lo=5)
        box((0.022, 0.0005, 0.007), "paper", at(px + xx, FACE + 0.0026, pz - 0.0155, ry=R.uniform(-0.06, 0.06)), 0.0, lo=False)
        wire([[(px + xx - 0.007 + 0.0035 * j, FACE + 0.0031, pz - 0.0155 + 0.0012 * (-1) ** j) for j in range(5)]], "ink", 0.0005, lo=False)
    for a, b in ((-0.054, -0.018), (0.055, 0.018)):
        phillips((px + a, FACE + 0.0024, pz + b), (0, 1, 0), 0.0036)
    # the knee roll: a fat cord of foam along the foot, its vinyl wrinkled; the panel's turned-in lip under it
    kit.bind("-", 1.0, 0.9)

    def roll(p, n):
        out = 0.0024 * noise(p * (4, 12, 12), 8) - 0.0042 * (1 - folds(p * (17, 7, 7), 9)) * step(-0.2, 0.5, noise(p * (2.6, 1, 1), 10)) - 0.0040 * sum(bell(p[:, 0] - c, 0.0026) for c in (-0.335, 0.335))
        return out
    cushion((2 * DASH_X - 0.004, 0.058, 0.054), 0.0265, "dashvinyl", at(0, FACE - 0.005, 0.948), roll, 620, 0.0042, use=lambda p, n: 0.8 * bell(p[:, 0] - DRIVER_X, 0.22) * step(-0.2, 0.5, n[:, 1]))
    box((2 * DASH_X - 0.006, 0.100, 0.006), "dash", at(0, FACE - 0.060, 0.924, rx=-0.36), 0.002)


def spaced2(o, step_):
    from .trim import spaced
    return [(p.x, p.y) for p in spaced([(a, b, 0) for a, b in o], True, step_)]


def hood():
    """The gauges' hood: a padded shell round the printed dials, its brow over them, on a plinth over the column; chrome rings round the dials."""
    group("CabDash")
    kit.bind("-", 1.0, 1.2)
    T = M.Translation(POD) @ M.Rotation(car.POD_TILT, 4, "X")       # (y out of the dials, z up their face)
    need = (T.to_3x3() @ Y - car.POD_N).length
    assert need < 1e-4, need

    def shell(r, seg, hole):
        bm = s.rbox((0.506, 0.178, 0.176), (0, -0.031, 0.006), r=r, seg=seg, taper=(0.965, 0.90))
        for v in bm.verts:                                        # the brow comes forward in the middle, the cheeks fall back
            u, top_ = v.co.x / 0.253, max(0.0, (v.co.z - 0.03) / 0.064)
            if v.co.y > 0:
                v.co.y += 0.020 * (1 - u * u) * top_ - 0.010 * max(0.0, -v.co.z / 0.08)
        return s.boolean(bm, hole)
    hole = lambda r, seg: s.rbox((0.452, 0.24, 0.126), (0, 0.118, -0.002), r=r, seg=seg)
    hi = shell(0.030, 8, hole(0.018, 5))
    s.bevel_edges(hi, 0.0045, 3, angle=50)
    low = shell(0.030, 2, hole(0.018, 1))
    put(hi, "dashvinyl", T, 0.0, lo=low)
    # its seam, corded
    ring_ = rounded([(-0.2395, -0.078), (0.2395, -0.078), (0.2315, 0.0855), (-0.2315, 0.0855)], 0.028, 7)
    wire([[T @ V((a, -0.004, b + 0.0015)) for a, b in spaced2(ring_, 0.02)]], "piping", 0.0030, cyc=True, lo=False)
    for dx, r in car.DIALS:
        F = facing(van.pod(dx, 0.001, 0), car.POD_N)
        hoop([(r - 0.0005, 0), (r + 0.0075, 0), (r + 0.0080, 0.0030), (r + 0.0050, 0.0062), (r + 0.0010, 0.0055), (r - 0.0005, 0.0025)], "chrome", F, 72, 24,
             [(r - 0.0005, 0), (r + 0.0082, 0), (r + 0.0070, 0.0060), (r + 0.0002, 0.0055)])
    for a, b in ((-0.212, 0.048), (0.212, 0.048), (-0.212, -0.050), (0.212, -0.050)):
        phillips(T @ V((a, 0.002, b)), car.POD_N, 0.004)
    block((0.345, 0.150, 0.215), (DRIVER_X, -1.645, 1.310), 0.030, "dashvinyl", taper=(0.86, 0.76))
    wire([[(DRIVER_X + 0.345 / 2 * sx * (1 - 0.14 * q), -1.645 + 0.0745 * (1 - 0.24 * q), 1.205 + 0.20 * q) for q in np.linspace(0.05, 0.95, 8)] for sx in (-0.72, 0.72)], "dashvinyl", 0.0032, lo=False)


def stack():
    """The centre stack: vents with their blades, the radio's pocket, three heater knobs on printed scales, the lighter, an ashtray, a row of switches."""
    group("CabDash")
    kit.bind("-", 1.0, 1.2)
    d = RADIO_SHIFT
    pocket = lambda: s.rbox((0.306, 0.1, 0.102), V((0, -0.525, 1.046)) + d, r=0.0, seg=1)
    vents = [lambda sx=sx: s.rbox((0.120, 0.050, 0.046), V((sx * 0.075, -0.535, 1.1350)) + d, r=0.0, seg=1) for sx in (-1, 1)]
    block((0.352, 0.092, 0.312), V((0, -0.58, 1.012)) + d, 0.014, "dash", taper=(1.0, 0.86), holes=[pocket, *vents])
    back = -0.5585
    box((0.300, 0.004, 0.100), "hole", at(*(V((0, -0.5725, 1.046)) + d)), 0.0)
    for sx in (-1, 1):
        box((0.118, 0.004, 0.044), "hole", at(*(V((sx * 0.075, back, 1.135)) + d)), 0.0)
        for k in range(4):
            block((0.117, 0.0026, 0.0125), (0, 0, 0), 0.0011, "plastic", X_=at(*(V((sx * 0.075, -0.5425, 1.1185 + 0.0112 * k)) + d), rx=(0.55, 0.55, 0.20, 0.55)[k] if sx > 0 else 0.35))
        for k in (-1, 0, 1):
            box((0.0022, 0.008, 0.042), "plastic", at(*(V((sx * 0.075 + 0.030 * k, -0.5510, 1.135)) + d)), 0.0005, lo=False)
        block((0.011, 0.006, 0.007), V((sx * 0.075 + 0.012, -0.5365, 1.1300)) + d, 0.002, "plastic")
    face = V((0, -0.5355, 0)) + d
    for k, xx in enumerate((-0.09, 0.0, 0.09)):
        F = facing((xx, face.y, 0.955 + d.z), (0, 1, 0))
        for j in range(11):                                       # the printed scale: a wedge growing round it
            a = math.radians(215 - 25 * j)
            box((0.0011 + 0.00012 * j, 0.0038, 0.0005), "ink_blue" if j < 5 else "ink_red", F @ M.Translation((0.0265 * math.cos(a), 0.0265 * math.sin(a), 0.0008)) @ M.Rotation(a - math.pi / 2, 4, "Z"), 0.0, lo=False)
        K = F @ M.Rotation((0.7, -0.9, 0.2)[k], 4, "Z")
        lathe([(0, 0.004), (0.0205, 0.004), (0.0215, 0.002), (0.0215, 0), (0, 0)], "plastic", F, 48, lo=14)
        knurled(0.0165, 0.021, "plastic", K, 20, 0.0009, lo=12)
        box((0.0024, 0.0135, 0.0012), "ink_pale", K @ M.Translation((0, 0.0085, 0.0212)), 0.0003, lo=False)
    z = 0.895 + d.z
    lathe([(0, 0.010), (0.0065, 0.010), (0.0095, 0.0075), (0.0125, 0.0070), (0.0150, 0.0035), (0.0150, 0), (0, 0)], "chrome", facing((0, face.y + 0.001, z), (0, 1, 0)), 40, lo=14)
    for k, xx in enumerate((-0.113, -0.073, 0.073, 0.113)):
        o = rounded([(xx - 0.0165, z - 0.011), (xx + 0.0165, z - 0.011), (xx + 0.0165, z + 0.011), (xx - 0.0165, z + 0.011)], 0.003, 3)
        sweep([(0, 0), (0.0022, 0), (0.0022, 0.0018), (0, 0.0026)], [(V((p[0], face.y + 0.0005, p[1])), Y, V((p[0] - xx, 0, p[1] - z)).normalized()) for p in spaced2(o, 0.01)], "plastic", True, 0.0004, lo=False)
        block((0.0300, 0.010, 0.0190), (xx, face.y + 0.0015, z), 0.0028, "plastic", rot=((0.20, -0.20, 0.20, 0.20)[k], 0, 0))
        box((0.006, 0.0008, 0.0022), ("ink_pale", "ink_amber", "ink_pale", "ink_red")[k], at(xx, face.y + 0.0072, z + 0.0050), 0.0, lo=False)
    for sx in (-1, 1):
        for zz in (1.0735, 1.149):
            phillips(V((sx * 0.163, -0.5345, zz - 0.004)) + d, (0, 1, 0), 0.0038)


def column():
    """The steering column's shroud, two shells screwed together, the stalks with their ribbed ends; the column into the firewall."""
    group("CabDash")
    kit.bind("-", 1.0, 1.1)
    axis = car.STEER_AXIS
    q = Z.rotation_difference(axis).to_matrix().to_4x4()
    T = M.Translation(STEER_HUB) @ q
    hi, low = (s.loft([(-0.300, 0.060, 0.066, 3), (-0.160, 0.055, 0.058, 3), (-0.070, 0.046, 0.047, 3)], seg=n, round_caps=0.010) for n in (72, 14))
    s.groove(hi, "Y", 0.004, 0.0022, 0.0018)
    put(hi, "plastic", T, 0.0, lo=low)
    kit.bind("-", 0.8, 0.6)
    kit.pipe(T @ V((0, 0, -0.325)), T @ V((0, 0, -0.024)), 0.026, "frame", 32)
    kit.bind("-", 1.0, 1.1)
    for a, b in ((-0.02, -0.115), (0.02, -0.225)):
        phillips(T @ V((a, 0.0560, b)), T.to_3x3() @ Y, 0.0045)
    at_ = STEER_HUB - axis * 0.100
    for sx in (-1, 1):
        pts = [at_ + V((sx * 0.030, 0, 0)), at_ + V((sx * 0.070, 0, -0.003)), at_ + V((sx * 0.100, 0, -0.012)), at_ + V((sx * 0.150, 0.010, -0.030))]
        wire([pts], "plastic", 0.0052)
        way = (pts[-1] - pts[-2]).normalized()
        F = facing(pts[-1] - way * 0.008, way)
        knurled(0.0105, 0.042, "plastic", F, 12, 0.0007, lo=8)
        for k in range(3):
            box((0.007, 0.0008, 0.0014), "ink_pale", F @ M.Translation((0, 0.0106, 0.014 + 0.006 * k)), 0.0, lo=False)
        box((0.030, 0.014, 0.034), "hole", T @ at(sx * 0.0475, 0, -0.100), 0.002, lo=False)


def wheel():
    """The steering wheel: a hard rubber rim with finger waves behind, its top wound with tape, three ribbed steel spokes sunk in it, a horn pad with a
    worn badge. Built flat (+z to the driver, +y down the wheel) and stood on the column."""
    group("AccentSteering")
    kit.bind("-", 1.0, 1.35)
    q = Z.rotation_difference(car.STEER_AXIS).to_matrix().to_4x4()
    T = M.Translation(STEER_HUB) @ q
    (a, b), big = car.CAB_RIM_HALF, car.CAB_RIM

    def rim(n, k, wave, grow=1.0, t0=0.0, t1=1.0, ripple=0.0):
        bm = bmesh.new()
        whole = t1 - t0 > 0.999
        rings = []
        for i in range(n + (0 if whole else 1)):
            t = 2 * math.pi * (t0 + (t1 - t0) * i / n)
            row = []
            for j in range(k):
                u = 2 * math.pi * j / k
                back = max(0.0, -math.sin(u)) * max(0.0, 0.7 - 0.5 * math.cos(u))
                g = grow + ripple * math.sin(t * 46 + 0.8 * math.sin(u)) - wave * back * (0.5 + 0.5 * math.cos(t * 44))
                r_ = big + a * g * math.cos(u)
                row.append(bm.verts.new((r_ * math.cos(t), r_ * math.sin(t), b * g * math.sin(u))))
            rings.append(row)
        pairs = list(zip(rings, rings[1:] + (rings[:1] if whole else [])))
        for r0, r1 in pairs:
            for j in range(k):
                bm.faces.new((r0[j], r1[j], r1[(j + 1) % k], r0[(j + 1) % k]))
        if not whole:
            bm.faces.new(rings[0])
            bm.faces.new(rings[-1])
        return bm
    put(rim(704, 32, 0.20), "wheel", T, 0.0, lo=rim(44, 8, 0.0))
    kit.bind("-", 1.0, 1.2)
    put(rim(260, 32, 0.10, 1.045, 0.62, 0.79, 0.022), "tape_black", T, 0.0, lo=rim(9, 8, 0.0, 1.06, 0.62, 0.79))      # (up the wheel is -y: three quarters round)
    # the spokes: a pressed channel each, the two level ones broad
    for t, w0, w1 in ((math.pi / 2, 0.020, 0.016), (math.radians(20), 0.024, 0.019), (math.radians(160), 0.024, 0.019)):
        D = T @ M.Rotation(t, 4, "Z")
        o = lambda g: [(0.045, -w0 + g), (0.110, -w1 + g), (0.166, -w1 * 1.05 + g), (0.166, w1 * 1.05 - g), (0.110, w1 - g), (0.045, w0 - g)]
        hi = car.prism(o(0), "Z", -0.0105, -0.0030, r=0.0022, seg=3)
        put(hi, "spoke", D, 0.0, lo=car.prism(o(0), "Z", -0.0105, -0.0030, r=0.0))
        for k in range(3):                                        # three slots punched through it, dark
            x_ = 0.083 + 0.024 * k
            put(car.prism(rounded([(x_ - 0.0085, -0.006), (x_ + 0.0085, -0.006), (x_ + 0.0085, 0.006), (x_ - 0.0085, 0.006)], 0.0055, 5), "Z", -0.0034, -0.0022, r=0.0), "hole", D, 0.0)
            sweep([(0, 0), (0.0009, 0.0006), (0.0009, 0.0022), (0, 0.003)], [(D @ V((p[0], p[1], -0.0028)), D.to_3x3() @ Z, D.to_3x3() @ V((p[0] - x_, p[1], 0)).normalized()) for p in spaced2(rounded([(x_ - 0.009, -0.0065), (x_ + 0.009, -0.0065), (x_ + 0.009, 0.0065), (x_ - 0.009, 0.0065)], 0.006, 4), 0.01)], "spoke", True, 0.0, lo=False)
        rod = [V((0.150, 0, -0.004)), V((0.172, 0, -0.002))]
        put(s.loft([(0.0, w1 * 1.12, 0.0085, 3), (0.020, w1 * 1.45, 0.0125, 2.6)], seg=28, round_caps=0.002), "wheel", D @ M.Translation(rod[0]) @ M.Rotation(math.pi / 2, 4, "Y") @ M.Rotation(math.pi / 2, 4, "Z"), 0.0, lo=None)
    # the horn's pad: a soft three-cornered boss, dished round its badge
    kit.bind("-", 1.0, 1.4)

    def pad(n, rows):
        bm = bmesh.new()
        rings = []
        for rr, z in rows:
            ring_ = []
            for i in range(n):
                t = 2 * math.pi * i / n
                g = 1 + 0.085 * math.cos(3 * (t - math.pi / 2)) * (1 if rr > 0.02 else rr / 0.02) - 0.02 * math.sin(t)
                ring_.append(bm.verts.new((rr * g * math.cos(t), rr * g * math.sin(t) + 0.004, z)))
            rings.append(ring_)
        for r0, r1 in zip(rings, rings[1:]):
            for i in range(n):
                bm.faces.new((r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]))
        bm.faces.new(rings[-1])
        bm.faces.new(rings[0][::-1])
        return bm
    full = [(0.054, -0.030), (0.066, -0.030), (0.0705, -0.024), (0.0715, -0.012), (0.0715, 0.004), (0.0700, 0.012), (0.0660, 0.0185), (0.0600, 0.0225), (0.0520, 0.0245), (0.0400, 0.0250), (0.0335, 0.0238), (0.0305, 0.0205), (0.0285, 0.0196), (0.0100, 0.0200)]
    put(pad(120, full), "pad", T, 0.0, lo=pad(18, [full[i] for i in (1, 3, 5, 7, 9, 11, 13)]))
    lathe([(0, 0.0228), (0.012, 0.0226), (0.0245, 0.0215), (0.0262, 0.0205), (0.0262, 0.019), (0, 0.019)], "chrome", T @ M.Translation((0, 0.004, 0)), 64, 0.0002, lo=False)
    lathe([(0, 0.0236), (0.0200, 0.0230), (0.0205, 0.0215), (0, 0.0215)], "badge", T @ M.Translation((0, 0.004, 0)), 56, 0.0, lo=False)
    for a_ in (-0.55, 0.55):                                      # the badge's sign, as on the grille
        box((0.0034, 0.027, 0.0016), "chrome", T @ M.Translation((0.0065 * math.copysign(1, a_), 0.004, 0.0240)) @ M.Rotation(a_, 4, "Z"), 0.0004, lo=False)


def levers():
    """The gear lever in its pleated boot, its knob with the gears' pattern; the handbrake with its grip and its button; their plate on the console."""
    group("CabDash")
    kit.bind("-", 1.0, 1.0)
    way = (GEAR_KNOB - GEAR_ROOT).normalized()
    F = facing(GEAR_ROOT + way * 0.012, way)
    fold = lambda u: (0.046 - 0.031 * u ** 0.8) * (1 + 0.16 * math.cos(u * 2 * math.pi * 5) * (1 - 0.5 * u))
    lathe([(0, -0.004)] + [(fold(u), 0.086 * u) for u in np.linspace(0, 1, 90)] + [(0.011, 0.090), (0, 0.090)], "boot", F, 72, 0.0, lo=12)
    o = rounded([(GEAR_ROOT.x - 0.066, GEAR_ROOT.y - 0.076), (GEAR_ROOT.x + 0.066, GEAR_ROOT.y - 0.076), (GEAR_ROOT.x + 0.066, GEAR_ROOT.y + 0.076), (GEAR_ROOT.x - 0.066, GEAR_ROOT.y + 0.076)], 0.018, 6)
    plate(o, "Z", CONSOLE[2] - 0.004, CONSOLE[2] + 0.010, "plastic", 0.003, [circle(GEAR_ROOT.x, GEAR_ROOT.y, 0.050, 40)], fine=True)
    for sx in (-1, 1):
        for sy in (-1, 1):
            phillips((GEAR_ROOT.x + sx * 0.056, GEAR_ROOT.y + sy * 0.066, CONSOLE[2] + 0.0102), (0, 0, 1))
    wire([[GEAR_ROOT, GEAR_ROOT + way * 0.16 + V((0, -0.012, 0)), GEAR_KNOB - way * 0.02]], "steel_rod", 0.0085)
    K = facing(GEAR_KNOB - way * 0.020, way)
    prof = [(0.0085, -0.006), (0.0125, -0.005), (0.0165, 0.004), (0.0255, 0.018), (0.0290, 0.031), (0.0270, 0.042), (0.0205, 0.0485), (0.0150, 0.0498), (0, 0.0502)]
    lathe(prof, "pad", K, 56, 0.0, lo=14)
    for a, b in (((-0.007, 0.006), (-0.007, -0.006)), ((0, 0.006), (0, -0.006)), ((0.007, 0.006), (0.007, -0.006)), ((-0.007, 0), (0.007, 0))):
        wire([[K @ V((*a, 0.0502)), K @ V((*b, 0.0502))]], "ink_pale", 0.0006, lo=False)
    wire([[BRAKE_ROOT + V((0, -0.010, 0.012)), BRAKE_ROOT + V((0, 0.040, 0.022)), BRAKE_ROOT + V((0, 0.100, 0.040))]], "steel_rod", 0.0095)
    block((0.052, 0.165, 0.030), BRAKE_ROOT + V((0, 0.040, 0.005)), 0.012, "plastic")
    box((0.016, 0.110, 0.004), "hole", at(*(BRAKE_ROOT + V((0, 0.035, 0.0195)))), 0.001, lo=False)
    a, b = BRAKE_ROOT + V((0, 0.088, 0.0355)), BRAKE_ROOT + V((0, 0.202, 0.0725))
    F = facing(a, b - a)
    long = (b - a).length
    lathe([(0, 0), (0.0125, 0)] + [(0.0152 + 0.0011 * math.cos(u * 2 * math.pi * 8), 0.004 + (long - 0.012) * u) for u in np.linspace(0, 1, 110)] + [(0.0130, long - 0.003), (0.0095, long), (0, long)], "boot", F, 40, 0.0, lo=10)
    lathe([(0, 0.010), (0.0045, 0.009), (0.0058, 0.006), (0.0058, -0.004), (0, -0.004)], "chrome", facing(b, b - a), 24, 0.0, lo=6)


def mirror():
    """The inside mirror's case on its stalk, over the windscreen (its glass is van.py's CabMirror)."""
    group("CabDash")
    kit.bind("-", 0.9, 1.0)
    p = V((0, van.SCREEN_TOP[0] + 0.07, van.WIN_TOP - 0.06))
    wire([[p + V((0, -0.010, 0.060)), p + V((0, 0.005, 0.0)), p + V((0, 0.020, -0.030))]], "steel_rod", 0.0075)
    block((0.250, 0.035, 0.070), p + V((0, 0.030, -0.065)), 0.014, "plastic", taper=(0.96, 0.80))


# --------------------------------------------------------------------------- the doors' cards

def card(outline, axis, a, way, thick, high, m="card", step_=0.005, tris=500, use=None):
    """A door's card: an outline of padded board `thick` metres off the door's sheet (at `a`), its face pushed about by high(u, w)."""
    us, ws = np.array([p[0] for p in outline]), np.array([p[1] for p in outline])
    lo_, hi_ = (us.min(), ws.min()), (us.max(), ws.max())
    nu, nw = int((hi_[0] - lo_[0]) / step_), int((hi_[1] - lo_[1]) / step_)
    U, W = np.meshgrid(np.linspace(lo_[0], hi_[0], nu + 1), np.linspace(lo_[1], hi_[1], nw + 1), indexing="ij")
    p = np.stack([U.ravel(), W.ravel()], 1)
    # how far inside the outline every point is (negative: outside), and the outline's nearest point
    far, near = np.full(len(p), 1e9), p.copy()
    inside = np.zeros(len(p), bool)
    for (x0, y0), (x1, y1) in zip(outline, outline[1:] + outline[:1]):
        d = np.array((x1 - x0, y1 - y0))
        t = np.clip(((p - (x0, y0)) @ d) / max(d @ d, 1e-12), 0, 1)
        q = np.array((x0, y0)) + t[:, None] * d
        e = np.linalg.norm(p - q, axis=1)
        near = np.where((e < far)[:, None], q, near)
        far = np.minimum(far, e)
        inside ^= ((y0 > p[:, 1]) != (y1 > p[:, 1])) & (p[:, 0] < (x1 - x0) * (p[:, 1] - y0) / (y1 - y0 + 1e-12) + x0)
    deep = np.where(inside, far, 0.0)
    keep = inside | (far < step_ * 0.75)
    flat = np.where(inside[:, None], p, near)                     # (the rim's points drawn onto the outline)
    r = 0.010
    edge = np.sqrt(np.clip(1 - (1 - np.clip(deep / r, 0, 1)) ** 2, 0, 1))
    h = np.minimum(thick - r, 0.5 * thick) + np.maximum(r, 0.5 * thick) * edge + high(flat[:, 0], flat[:, 1], deep) * edge
    bm = bmesh.new()
    layer = bm.verts.layers.float.new("use")
    rub = np.clip(use(flat[:, 0], flat[:, 1]), 0, 1) if use else np.zeros(len(p))
    spot = lambda u, w, off: V((a + way * off, u, w)) if axis == "X" else V((u, a + way * off, w))
    verts = {}
    for k in np.nonzero(keep)[0]:
        v = verts[k] = bm.verts.new(spot(*flat[k], h[k]))
        v[layer] = rub[k]
    idx = np.arange(len(p)).reshape(nu + 1, nw + 1)
    for i in range(nu):
        for j in range(nw):
            q = [idx[i, j], idx[i + 1, j], idx[i + 1, j + 1], idx[i, j + 1]]
            if all(k in verts for k in q):
                f = [verts[k] for k in q]
                if len({v.co.to_tuple(6) for v in f}) == 4:
                    bm.faces.new(f)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    rim = [e for e in bm.edges if e.is_boundary]                  # the edge down to the door
    new = bmesh.ops.extrude_edge_only(bm, edges=rim)["geom"]
    for v in new:
        if isinstance(v, bmesh.types.BMVert):
            if axis == "X":
                v.co.x = a - way * 0.002
            else:
                v.co.y = a - way * 0.002
    part = put(bm, m, None, 0.0, lo=int(tris * kit.STATE.detail))
    part.reach = 0.010
    return part


def front_card(sign):
    """A cab door's: pale vinyl over board, a darker insert sewn in, an armrest, a pocket on the foot, the handle, the window's crank, the sill's cap."""
    n = "DoorFront0" if sign < 0 else "DoorFront1"
    group("CabPanel" + n)
    kit.bind("-", 1.0, 1.0)
    y1, face = FRONT_DOOR[1] - 0.046, sign * IN_X
    arc = [(van.FRONT_Y + 0.515 * math.cos(t), van.WHEEL_R + 0.515 * math.sin(t)) for t in np.radians(np.linspace(13, 84, 16))]
    o = rounded([(y1, 0.470), (y1, 1.228), (-1.600, 1.228), (-1.600, arc[-1][1])], 0.022, 5)
    o = [p for p in o if p[1] > 0.0]
    o = [(y1 - 0.02, 0.462)] + [p for p in o] + arc[::-1]
    o = [p for k, p in enumerate(o) if k == 0 or math.dist(p, o[k - 1]) > 1e-4]
    ins = (-1.545, y1 - 0.055, 0.985, 1.185)

    def sd(u, w, q):
        """A rounded rectangle's edge: how far from it."""
        cu, cw, hu, hw = (q[0] + q[1]) / 2, (q[2] + q[3]) / 2, (q[1] - q[0]) / 2 - 0.02, (q[3] - q[2]) / 2 - 0.02
        du, dw = np.abs(u - cu) - hu, np.abs(w - cw) - hw
        return np.hypot(np.maximum(du, 0), np.maximum(dw, 0)) + np.minimum(np.maximum(du, dw), 0) - 0.02

    def high(u, w, deep):
        d = sd(u, w, ins)
        p3 = np.stack([u, w, u * 0 + sign], 1)
        out = -0.0042 * bell(d, 0.0026) + 0.0055 * step(0.0, -0.030, d) + 0.0016 * noise(p3 * 8, 5) + 0.0006 * noise(p3 * 26, 6)
        q = (u - ins[0]) / 0.062
        q = np.abs(q - np.round(q)) * 0.062
        out -= step(0.0, -0.01, d) * 0.0042 * bell(q, 0.0040)
        out -= 0.0036 * bell(w - 0.872 - 0.010 * np.sin(u * 4), 0.0028) * step(-1.52, -1.48, u)
        return out + 0.0014 * noise(p3 * (70, 9, 1), 7) * bell(d, 0.012)
    c = card(o, "X", face, -sign, 0.021, high, "card", 0.0048, 620, lambda u, w: 0.9 * bell(np.hypot(u + 1.17, w - 1.03), 0.10) + 0.9 * step(0.60, 0.48, w) + 0.5 * bell(w - 1.22, 0.02))
    skin = Skin(c)
    face_x = lambda u, w: skin.drop((face - sign * 0.2, u, w), (sign, 0, 0))[0].x
    # the armrest: a stitched pad on a bracket, grown hollow under the elbow
    x = face - sign * 0.020
    if sign < 0:
        cushion((0.072, 0.335, 0.056), 0.024, "card_dark", at(x - sign * 0.033, -1.18, 1.052), lambda p, n: 0.0014 * noise(p * 11, 3) - 0.004 * bell(p[:, 2] + 0.006, 0.0022) - 0.006 * step(0.2, 0.9, n[:, 2]) * bell(p[:, 1] - 0.06, 0.07), 300, 0.0035,
                use=lambda p, n: step(0.0, 0.8, n[:, 2]))
    else:
        block((0.040, 0.215, 0.040), (x - sign * 0.022, -1.19, 1.060), 0.014, "card_dark", holes=[lambda: s.rbox((0.034, 0.150, 0.05), (x - sign * 0.012, -1.19, 1.072), r=0.008, seg=1)])
    # the pocket: a board bulging off the foot, its lip bound
    kit.bind("-", 0.9, 0.9)
    pk = [(-1.118, 0.560), (y1 - 0.030, 0.560), (y1 - 0.030, 0.680), (-1.118, 0.680)]
    block((0.030, 0.255 if y1 - 0.030 + 1.118 > 0.25 else y1 - 0.030 + 1.118, 0.115), (x - sign * 0.014, (pk[0][0] + pk[1][0]) / 2, 0.612), 0.010, "card_dark", taper=(1, 1))
    wire([[(x - sign * 0.030, pk[0][0] + 0.012 + (pk[1][0] - pk[0][0] - 0.024) * q, 0.6705 + 0.004 * math.sin(q * 3.1)) for q in np.linspace(0, 1, 8)]], "piping", 0.0036)
    box((0.020, pk[1][0] - pk[0][0] - 0.03, 0.002), "hole", at(x - sign * 0.014, (pk[0][0] + pk[1][0]) / 2, 0.6685), 0.0, lo=False)
    # the handle in its dish, the crank, the lock's knob
    kit.bind("-", 1.0, 1.2)
    hx = face_x(-1.45, 1.130)
    o2 = rounded([(-1.512, 1.105), (-1.388, 1.105), (-1.388, 1.155), (-1.512, 1.155)], 0.012, 5)
    sweep([(-0.001, 0), (0.0055, 0.0015), (0.0055, 0.006), (-0.001, 0.0085)], [(V((hx, p[0], p[1])), X * -sign, V((0, p[0] + 1.45, (p[1] - 1.13) * 2.4)).normalized()) for p in spaced2(o2, 0.025)], "plastic", True, 0.0006, fine=0.0015)
    box((0.0015, 0.120, 0.046), "hole", at(hx - sign * 0.0008, -1.45, 1.130), 0.0, lo=False)
    block((0.011, 0.094, 0.021), (hx - sign * 0.010, -1.446, 1.130), 0.005, "chrome", rot=(0, 0, 0.04 * sign))
    lathe([(0, 0.006), (0.008, 0.006), (0.010, 0.003), (0.010, 0), (0, 0)], "chrome", facing((hx - sign * 0.006, -1.494, 1.130), (-sign, 0, 0)), 24, lo=False)
    cx = face_x(-1.22, 0.930)
    F = facing((cx, -1.22, 0.930), (-sign, 0, 0))
    lathe([(0, 0.010), (0.010, 0.0098), (0.019, 0.0070), (0.0245, 0.002), (0.0245, 0), (0, 0)], "plastic", F, 48, lo=14)
    o3 = [(-0.010, 0.006), (-0.0085, -0.075), (-0.004, -0.084), (0.004, -0.084), (0.0085, -0.075), (0.010, 0.006), (0.006, 0.011), (-0.006, 0.011)]
    K = F @ M.Rotation(0.5, 4, "Z") @ M.Translation((0, 0, 0.014)) @ M.Rotation(-0.10, 4, "X")
    put(car.prism(rounded(o3, 0.003, 3), "Z", -0.003, 0.003, r=0.0015, seg=2), "chrome", K, 0.0, lo=car.prism(o3, "Z", -0.003, 0.003, r=0.0))
    knurled(0.0115, 0.028, "plastic", K @ M.Translation((0, -0.073, 0.003)), 10, 0.0006, lo=9)
    lathe([(0, 0.0165), (0.007, 0.0160), (0.0085, 0.013), (0.0085, 0), (0, 0)], "chrome", F @ M.Translation((0, 0, 0.004)), 28, lo=False)
    # the sill's cap under the glass, the lock's knob on it
    kit.bind("-", 0.9, 0.9)
    yc, long = (y1 - 0.014 - 1.600) / 2, y1 - 0.014 + 1.600
    block((0.052, long, 0.030), (sign * (IN_X - 0.021), yc, BELT_Z - 0.006), 0.011, "dash")
    lathe([(0.0035, 0), (0.0035, 0.018), (0.0062, 0.022), (0.0070, 0.036), (0.0055, 0.0405), (0, 0.0415)], "plastic", at(sign * (IN_X - 0.020), -0.920, BELT_Z + 0.008), 24, 0.0, lo=7)
    for u, w in ((-1.575, 1.20), (-1.575, 0.94), (y1 - 0.024, 1.20), (y1 - 0.024, 0.80), (y1 - 0.024, 0.495), (-1.140, 0.500)):
        phillips((face_x(u, w) - sign * 0.0004, u, w), (-sign, 0, 0), 0.0052)


def slide_card():
    """The sliding door's: thin board with two pressed fields, a strap handle; scuffed by every pair of boots that came in."""
    group("CabPanelDoorSlide")
    kit.bind("-", 1.0, 0.8)
    y0, y1 = SLIDE[0] + 0.060, SLIDE[1] - 0.060
    board([(y0, 0.560), (y1, 0.560), (y1, 1.150), (y0, 1.150)], "X", IN_X, -1, 0.019, 0.855, "card", 11)
    x = IN_X - 0.020
    for z in (0.890, 1.070):
        block((0.008, 0.034, 0.026), (x - 0.002, SLIDE[0] + 0.160, z), 0.003, "plastic")
        phillips((x - 0.0062, SLIDE[0] + 0.160, z), (-1, 0, 0))
    kit.surf(lambda u, v: V((x - 0.005 - 0.0085 * math.sin(math.pi * u) ** 0.8, SLIDE[0] + 0.160 + 0.026 * (v - 0.5), 0.890 + 0.180 * u)), 40, 8, 0.0022, "webbing", bevel=0.0, lo=0.8)


def board(o, axis, a, way, thick, split, m, seed, pull=None):
    """A plain card with two pressed fields, one over the other, its screws round the edge."""
    u0, u1, w0, w1 = min(p[0] for p in o), max(p[0] for p in o), min(p[1] for p in o), max(p[1] for p in o)

    def high(u, w, deep):
        p3 = np.stack([u, w, u * 0 + seed], 1)
        out = 0.0018 * noise(p3 * 5, seed) + 0.0006 * noise(p3 * 21, seed + 1)
        for a0, a1 in ((w0 + 0.040, split - 0.016), (split + 0.016, w1 - 0.040)):
            d = np.maximum(np.maximum(u0 + 0.045 - u, u - u1 + 0.045), np.maximum(a0 - w, w - a1))
            out += -0.0030 * bell(d, 0.0035) + 0.0022 * step(0.002, -0.006, d)
        return out
    c = card(rounded(o, 0.016, 5), axis, a, way, thick, high, m, 0.0055, 420, lambda u, w: 0.9 * step(w0 + 0.22, w0 + 0.02, w))
    skin = Skin(c)
    for u in (u0 + 0.020, (u0 + u1) / 2, u1 - 0.020):
        for w in (w0 + 0.020, split, w1 - 0.020):
            if w == split and u == (u0 + u1) / 2:
                continue
            p = skin.drop((a + way * 0.2, u, w) if axis == "X" else (u, a + way * 0.2, w), (-way, 0, 0) if axis == "X" else (0, -way, 0))[0]
            phillips(p, (way, 0, 0) if axis == "X" else (0, way, 0), 0.0055)
    return c


def rear_card(sign):
    """A rear leaf's: the same board, a steel pull."""
    n = "DoorRearL" if sign < 0 else "DoorRearR"
    group("CabPanel" + n)
    kit.bind("-", 1.0, 0.8)
    w, face = REAR_POST - 0.005, TAIL_Y - SKIN
    x0, x1 = sorted((sign * 0.051, sign * (w - 0.049)))
    board([(x0, 0.580), (x1, 0.580), (x1, 1.250), (x0, 1.250)], "Y", face, -1, 0.023, 0.955, "card", 21 + sign)
    y = face - 0.024
    for z in (1.022, 1.222):
        lathe([(0, 0.007), (0.012, 0.0065), (0.0165, 0.004), (0.0165, 0), (0, 0)], "zinc", facing((sign * 0.20, y + 0.001, z), (0, -1, 0)), 30, lo=10)
    wire([[(sign * 0.20, y, 1.022), (sign * 0.20, y - 0.028, 1.030), (sign * 0.20, y - 0.037, 1.050), (sign * 0.20, y - 0.037, 1.194), (sign * 0.20, y - 0.028, 1.214), (sign * 0.20, y, 1.222)]], "steel_rod", 0.0095)


def build():
    seats()
    dash()
    hood()
    stack()
    column()
    wheel()
    levers()
    mirror()
    for sign in (-1, 1):
        front_card(sign)
        rear_card(sign)
    slide_card()
