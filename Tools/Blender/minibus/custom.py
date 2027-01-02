"""What the crew did to the minibus with their own hands: a push bar welded from water pipe with wire over the lamps, an air intake of orange sewer pipe up
the windscreen's pillar (the tunnels flood), a tin visor, bars and nets over the windows, a road sign riveted over a hole, a socket for the mains with its
cable on a hook, computer fans let into the workshop's wall, a striped awning rolled up over the door, planks of a road barrier on the tail, flaps cut
from a conveyor's belt, bridging boards, and a rack on the roof with what they never have room for. Its weld seams, the raccoon and the ticked-off houses
are paint: stuff.enamel (shell's SEAMS, PAINTED).

Laid out in van.py's square measures, bent with the body (bend.parts). Baked on a sheet of its own (inside.py -- <folder> custom art=…):
Models/Car/van_custom.fbx, Textures/Car/van/custom_*.png. Groups: Custom; Custom<Door> rides on that door (VanBuilder hangs it there).

What it must keep clear of: the sliding door steps out 7 cm and rolls back to y 1.49 along the door side (nothing there stands out over 2 cm); the
bonnet's lip swings up through y -2.78; the headlamps' beams start at y -2.95 (Unity z 2.95): the bar stands behind that, so it throws no shadow in them;
the roof's load ends under z 2.82: the signs in the tunnels hang at 2.93, the road lies 5 cm up and the body bounces (SewerKitTests). Nothing here may look like a thing one can take (ItemCatalog) or a lid that
should open."""
import math
import os
import random

import bmesh
from mathutils import Matrix as M, Vector as V, noise as N

from guards import kit
from guards.kit import at, box, group, lathe, put, surf, wire
from minibus import shell
from minibus.trim import X, Y, Z, along, circle, facing, plate, ring, rivet, screw, spaced, sweep
from van import BELT_Z, HALF_W as H, NOSE_Y, PANES, REAR_POST, REAR_Y, ROOF_Z, SCREEN_BASE, SCREEN_TOP, TAIL_Y, WIN_TOP, rounded

R = random.Random(41)
PRINTS = os.path.abspath(os.path.join("Logs", "van", "prints"))
# where the pictures lie: the materials' (stuff.custom()) and the shapes' one measure
SIGN = (3.10, 1.630), 0.300                  # the road sign: its middle (y, z), its radius
PLANK = 0.655, 0.168, (0.110, 0.925)         # the barrier's planks on the rear doors: their height's middle, how high, across
WARNING = (0.52, -2.36), 0.17                # the warning by the shredder, on the bonnet: its middle (x, y), its size
SOCKET = (2.40, 1.655), (0.250, 0.300)       # the mains' box: its middle (y, z), its size


def weld(p, way, r, m="bead", high=0.0055):
    """The bead round a pipe that meets something: scales, never quite round (baked only)."""
    F = facing(p, way)
    bm, n = bmesh.new(), 72
    rows = []
    for k in range(n):
        t = 2 * math.pi * k / n
        j = R.uniform(-0.0006, 0.0006) + 0.0006 * math.sin(k * 1.9)
        rows.append([bm.verts.new(F @ V(((r + o) * math.cos(t), (r + o) * math.sin(t), h))) for o, h in
                     ((-0.002, high + j), (0.0030 + j, high * 0.75), (0.0058 + j, 0.0015), (0.0062 + j, -0.002), (-0.002, -0.002))])
    for a, b in zip(rows, rows[1:] + rows[:1]):
        for k in range(5):
            bm.faces.new((a[k], a[(k + 1) % 5], b[(k + 1) % 5], b[k]))
    put(bm, m, None, 0.0)


def bead(p, q, out, m="bead", wide=0.0050):
    """A straight bead along an edge (baked only)."""
    p, q, out = V(p), V(q), V(out).normalized()
    d = (q - p)
    side = d.cross(out).normalized()
    n = max(4, int(d.length / 0.0035))
    bm, rows = bmesh.new(), []
    for k in range(n + 1):
        w = wide * (1 + 0.16 * math.sin(k * 1.7) + R.uniform(-0.10, 0.10))
        c = p + d * (k / n)
        rows.append([bm.verts.new(c + side * a * w + out * b * w) for a, b in ((-1, -0.3), (-0.7, 0.45), (0, 0.72), (0.7, 0.45), (1, -0.3))])
    for a, b in zip(rows, rows[1:]):
        for k in range(4):
            bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
    put(bm, m, None, 0.0)


def line(points, closed=False, step=0.10):
    return [p[:] for p in spaced(points, closed, step)]


def round_bend(points, radius, seg=6):
    """A pipe's line with its corners bent round."""
    pts = [V(p) for p in points]
    out = [pts[0]]
    for a, b, c in zip(pts, pts[1:], pts[2:]):
        u, w = (a - b).normalized(), (c - b).normalized()
        r = min(radius, (a - b).length * 0.45, (c - b).length * 0.45)
        for k in range(seg + 1):
            t = k / seg
            out.append((b + u * r).lerp(b, t).lerp(b.lerp(b + w * r, t), t))
    return out + [pts[-1]]


def rod(points, m, r, step=0.10, lo=True):
    return wire([line(points, step=step)], m, r, lo=lo)


# --------------------------------------------------------------------------- the nose

def push_bar():
    """Two uprights of channel iron on the bumper, a hoop of water pipe round the lamps, a rail under it, wire over the lamps; a tow rope wound on its
    middle, blocks of tyre on the uprights, two lamps from other cars on its top (one taped across against stones, one yellow)."""
    group("Custom")
    kit.bind("-", 1.0, 1.15)
    y, lo, hi = -2.842, 0.722, 0.962
    for s in (-1, 1):
        x = s * 0.345
        box((0.052, 0.006, 0.395), "bar", at(x, y + 0.026, 0.838), 0.002)
        for k in (-1, 1):
            box((0.006, 0.040, 0.395), "bar", at(x + k * 0.023, y + 0.008, 0.838), 0.002)
        box((0.125, 0.105, 0.008), "bar", at(x, y + 0.010, 0.650), 0.002)                     # its foot on the bumper's top
        for dx in (-0.045, 0.045):
            screw((x + dx, y - 0.020, 0.654), (0, 0, 1), 0.0075)
            bead((x + dx * 0.6, y - 0.014, 0.655), (x + dx * 0.6, y + 0.030, 0.655), (dx, 0, 0.04))
        gusset = [(y + 0.030, 0.652), (y + 0.030, 0.760), (y + 0.060, 0.652)]
        plate(gusset, "X", x - 0.003, x + 0.003, "bar", 0.001)
        box((0.066, 0.026, 0.150), "strip", at(x, y - 0.030, 0.843), 0.006)                   # a piece of a tyre's tread on it, tied
        for k in range(6):
            box((0.068, 0.006, 0.009), "strip", at(x, y - 0.0435, 0.782 + 0.024 * k, ry=0.35 if k % 2 else -0.35), 0.002, lo=False)
        for dz in (-0.052, 0.052):
            wire([[(x - 0.036, y + 0.012, 0.843 + dz), (x - 0.036, y - 0.046, 0.843 + dz), (x + 0.036, y - 0.046, 0.843 + dz), (x + 0.036, y + 0.012, 0.843 + dz)]], "trim", 0.0022, lo=False)
    hoop = round_bend([(-0.50, y, hi), (-0.965, y, hi), (-0.965, y, lo), (0.965, y, lo), (0.965, y, hi), (0.50, y, hi),
                       (0.122, y, hi), (0.100, y, hi - 0.085), (-0.100, y, hi - 0.085), (-0.122, y, hi), (-0.50, y, hi)], 0.090)
    wire([line(hoop, step=0.07)], "bar", 0.0205)
    for s in (-1, 1):                                             # cut and let down in the middle: whoever lifts the bonnet reaches over it
        weld((s * 0.150, y, hi), (s, 0, 0), 0.0205)
        weld((s * 0.070, y, hi - 0.085), (s, 0, 0), 0.0205)
    for s in (-1, 1):
        for z in (lo, hi):
            weld((s * 0.345, y + 0.004, z), (s, 0, 0), 0.0205)
            weld((s * 0.345, y + 0.004, z), (-s, 0, 0), 0.0205)
        rod([(s * 0.958, y + 0.004, 0.800), (s * 1.010, y + 0.080, 0.790), (s * 1.020, NOSE_Y + 0.030, 0.780)], "bar", 0.0125, 0.06)      # the stays to the wings
        # the wire over the lamps
        for k in range(7):
            x = s * (0.600 + 0.053 * k)
            wire([[(x, y - 0.014, lo + 0.006), (x, y - 0.019, (lo + hi) / 2), (x, y - 0.014, hi - 0.006)]], "fence", 0.0032)
        for z in (0.800, 0.884):
            rod([(s * 0.580, y - 0.021, z), (s * 0.938, y - 0.021, z)], "fence", 0.0032, 0.09)
        for z in (lo, hi):
            for x in (0.600, 0.918):
                weld((s * x, y - 0.016, z + (0.014 if z == lo else -0.014)), (0, 0, 1), 0.0034, high=0.003)
    # the tow rope: three strands, wound any how
    def wound(t):
        a = 2 * math.pi * t
        x = -0.150 + 0.0158 * t + 0.0035 * math.sin(t * 2.3)
        r = 0.0285 + (0.011 if int(t) % 5 == 4 else 0.0) + 0.0015 * math.sin(t * 5.1)
        return V((x, y + r * math.cos(a), lo + r * math.sin(a)))
    n = 19 * 26
    path = [wound(k / 26) for k in range(n)]
    path += [path[-1] + V((0.004 * k, -0.002 * k + 0.0006 * k * k, -0.010 * k)) for k in range(1, 15)]
    kit.bind("-", 1.0, 1.0)
    rope(path, 0.0078, "rope", low=5)
    # the lamps
    for s, glass in ((-1, "fog"), (1, "clear")):
        F = facing((s * 0.205, y - 0.006, 1.052), (0, -1, 0.05 * s))
        lathe([(0, -0.060), (0.030, -0.058), (0.060, -0.040), (0.072, -0.012), (0.074, 0.006), (0.070, 0.012), (0.064, 0.012), (0.063, 0.004), (0, 0.003)], "trim" if s < 0 else "chrome", F, 48, lo=16)
        lathe([(0, 0.016), (0.022, 0.0152), (0.044, 0.0122), (0.060, 0.0060), (0.064, 0.003), (0, 0.003)], glass, F, 48, lo=14)
        for k in range(-5, 6):
            w = math.sqrt(0.058 ** 2 - (k * 0.0105) ** 2)
            box((0.0035, 2 * w, 0.0020), glass, F @ M.Translation((k * 0.0105, 0, 0.0150 - 0.0085 * (k / 5.6) ** 2)), 0.0008, lo=False)
        if s > 0:
            for a in (0.72, -0.80):
                wide = [(u, 0.0172 - 0.0098 * abs(u / 0.066) ** 2.2) for u in (-0.066, -0.045, -0.02, 0.0, 0.02, 0.045, 0.066)]
                T = F @ M.Rotation(a, 4, "Z")
                surf(lambda u, v: T @ V((_lerp(wide, u), (v - 0.5) * 0.024, _lerp(wide, u, 1) + (0.0006 if a > 0 else 0.0))), 24, 4, 0.0005, "tape", bevel=0, lo=False)
        rod([(s * 0.205, y + 0.014, 0.990), (s * 0.205, y + 0.006, 0.972)], "bar", 0.008, 0.05)
        box((0.030, 0.050, 0.005), "bar", at(s * 0.205, y, 0.984), 0.001)
        rod([(s * 0.205, y + 0.050, 1.046), (s * 0.240, y + 0.040, 1.000), (s * 0.290, y + 0.020, 0.985), (s * 0.325, y + 0.024, 0.940)], "trim", 0.0035, 0.05)


def band(section, m, X, seg=40, lo=12):
    """A ring: a closed section (r, z) turned about the local z, open in the middle (kit.lathe caps its ends). `lo`: the game's sides, False — baked only."""
    def turned(pts, n):
        bm = bmesh.new()
        rows = [[bm.verts.new((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), z)) for r, z in pts] for k in range(n)]
        for a, b in zip(rows, rows[1:] + rows[:1]):
            for k in range(len(pts)):
                bm.faces.new((a[k], a[(k + 1) % len(pts)], b[(k + 1) % len(pts)], b[k]))
        return bm
    low = None
    if lo:                                                        # (its outer face and its two ends: the inner one lies on what it goes round)
        (r0, r1), (z0, z1) = ((min(k), max(k)) for k in zip(*section))
        low = turned([(r0, z0), (r1 * 1.02, z0), (r1 * 1.02, z1), (r0, z1)], lo)
    return put(turned(section, seg), m, X, 0.0, lo=low)


def _lerp(pts, u, k=0):
    i = min(len(pts) - 2, int(u * (len(pts) - 1)))
    t = u * (len(pts) - 1) - i
    return pts[i][k] + (pts[i + 1][k] - pts[i][k]) * t


def rope(path, r, m, low=5, turn=0.045):
    """A laid rope: three strands twisted along a line; the game's is one tube."""
    strands, run = [[], [], []], 0.0
    u = None
    for k, p in enumerate(path):
        d = (path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]).normalized()
        u = d.orthogonal().normalized() if u is None else (u - d * u.dot(d)).normalized()
        w = d.cross(u)
        run += (p - path[k - 1]).length if k else 0.0
        for j in range(3):
            a = 2 * math.pi * (run / turn + j / 3)
            strands[j].append((p + (u * math.cos(a) + w * math.sin(a)) * r * 0.50)[:])
    laid = wire(strands, m, r * 0.56, res=2, lo=False)
    whole = wire([[p[:] for p in path[::3]]], m, r, res=2, tol=0.0045)
    kit.borrow(laid, whole, r * 0.9)


def intake():
    """An air intake of sewer pipe: out of the wing through a rubber ring, up the windscreen's pillar in two lengths pushed into one another, its mouth a
    bend with a net over it; held by steel bands. On the passenger's side."""
    group("Custom")
    kit.bind("-", 1.0, 1.1)
    r, x = 0.036, H + 0.041                                       # (the mirror's head begins at H + 0.083, right behind it)
    base, top = V((x, -2.085, 1.090)), V((x, SCREEN_TOP[0] - 0.060, 2.030))
    rise = (top - base).normalized()
    head = V((x, top.y + 0.085, 2.640))
    wire([line(round_bend([(H - 0.020, -2.140, 0.985), (x, -2.135, 0.992), base, base + rise * 0.10], 0.060), step=0.03)], "sewer", r)
    band([(0.035, -0.006), (0.058, -0.006), (0.060, 0.004), (0.052, 0.012), (0.041, 0.013), (0.035, 0.010)], "strip", facing((H + 0.001, -2.140, 0.985), (1, 0, 0.05)), 40, lo=14)
    knee = round_bend([base + rise * 0.06, top, head], 0.16, 8)
    wire([line(knee, step=0.06)], "sewer", r)
    mouth = round_bend([head - Z * 0.02, head + Z * 0.090, head + V((0, -0.135, 0.100))], 0.085, 8)
    wire([line(mouth, step=0.03)], "sewer", r)
    def collar(p, way, long=0.062):                                # (the wide end of a length, with the ring of its seal)
        band([(r - 0.002, 0.0), (r + 0.0050, 0.0), (r + 0.0055, long * 0.52), (r + 0.0095, long * 0.58), (r + 0.0095, long * 0.84), (r + 0.0055, long * 0.92), (r + 0.0050, long), (r - 0.002, long)],
              "sewer", facing(p, way), 40, lo=12)
    collar(base + rise * 0.045, rise)
    collar(base.lerp(top, 0.55), rise)
    collar(head - Z * 0.050, Z)
    end = mouth[-1]
    way = (end - mouth[-2]).normalized()
    F = facing(end, way)
    band([(r - 0.004, -0.030), (r + 0.006, -0.030), (r + 0.006, 0.004), (r - 0.001, 0.004), (r - 0.004, 0.001)], "sewer", F, 40, lo=12)
    lathe([(0, 0.0), (r - 0.002, 0.0), (r - 0.002, -0.004), (0, -0.004)], "hole", F, 32, lo=10)
    for k in range(-3, 4):
        w = math.sqrt(0.0335 ** 2 - (k * 0.0095) ** 2)
        for turn in (0.3, 0.3 + math.pi / 2):
            G = F @ M.Rotation(turn, 4, "Z") @ M.Translation((k * 0.0095, 0, 0.003))
            wire([[(G @ V((0, -w, 0)))[:], (G @ V((0, w, 0)))[:]]], "zinc", 0.0009, lo=False)
    for p, d in ((base.lerp(top, 0.30), rise), (base.lerp(top, 0.84), rise), (top.lerp(head, 0.50), (head - top).normalized())):
        band([(r + 0.0005, -0.011), (r + 0.0024, -0.011), (r + 0.0024, 0.011), (r + 0.0005, 0.011)], "zinc", facing(p, d), 40, lo=False)
        box((0.014, 0.030, 0.026), "zinc", M.Translation(p + V((0.008, r + 0.005, 0))), 0.002, lo=False)
        box((0.050, 0.024, 0.005), "bar", M.Translation(p - X * 0.038), 0.001)
        screw(p + V((0.016, r + 0.005, 0.0)), (1, 0, 0), 0.005)


def visor():
    """A strip of roofing tin over the windscreen on three brackets, two ribs beaten into it, its lip folded down."""
    group("Custom")
    kit.bind("-", 1.0, 1.0)
    wide, y0, y1, z0, z1 = 0.915, SCREEN_TOP[0] + 0.012, SCREEN_TOP[0] - 0.262, WIN_TOP + 0.082, WIN_TOP + 0.020
    sect = [(0.030, 0.030), (0.0, 0.0), (0.16, 0.0), (0.24, 0.0), (0.31, 0.0068), (0.38, 0.0), (0.56, 0.0), (0.63, 0.0068), (0.70, 0.0), (0.94, 0.0), (0.985, -0.003), (1.0, -0.014), (0.995, -0.032)]
    sect[0] = (-0.012, 0.034)                                     # (its back edge turned up against the brow)

    def f(u, v):
        a, b = _lerp(sect, v), _lerp(sect, v, 1)
        x = -wide + 2 * wide * u
        end = min(1.0, (wide - abs(x)) / 0.10)
        if a < 0 or v < 1 / 48:
            b *= end
        sag = 0.006 * math.sin(x * 4.1 + 0.6) + 0.012 * math.exp(-((x - 0.52) / 0.10) ** 2) * v
        corner = 0.075 * (1 - math.sqrt(max(0.0, 1 - (1 - min(1.0, (wide - abs(x)) / 0.075)) ** 2)))
        return x, y0 + (y1 + corner - y0) * a, z0 + (z1 - z0) * a + b - sag * max(0.0, a)
    surf(f, 120, 48, 0.0016, "roofing", bevel=0, lo=0.9)
    for x in (-0.76, 0.02, 0.79):
        arm = [(x, y0 + 0.020, z0 - 0.062), (x, y0 - 0.060, z0 - 0.045), (x, y1 + 0.060, z1 - 0.006)]
        rod(arm, "bar", 0.0065, 0.06)
        for a in (0.10, 0.82):
            rivet((x + 0.016, y0 + (y1 - y0) * a, z0 + (z1 - z0) * a + 0.0005), (0, -0.2, 1), 0.006)
            rivet((x - 0.016, y0 + (y1 - y0) * a, z0 + (z1 - z0) * a + 0.0005), (0, -0.2, 1), 0.006)
    for k in range(13):
        rivet((-0.80 + 1.60 * k / 12, y0 + 0.004, z0 + 0.020), (0, -1, 0.1), 0.0055)


def louvres():
    """Slots for the heat in a plate riveted over the cut in the bonnet; by it the warning about what turns under it."""
    group("CustomDoorBonnet")
    kit.bind("-", 1.0, 1.2)
    top = _bonnet_top
    x0, x1, ya, yb = -0.76, -0.30, -2.47, -2.22
    n = V((0, top(ya) - top(yb), yb - ya)).normalized()
    lay = lambda x, y, h: (x, y + n.y * h, top(y) + n.z * h)
    surf(lambda u, v: lay(x0 + (x1 - x0) * u, ya + (yb - ya) * v, 0.0030 + 0.0006 * math.sin(u * 9)), 24, 14, 0.0045, "patch", bevel=0.0006, lo=0.7)
    for k in range(5):
        y = ya + 0.045 + 0.040 * k

        def slat(u, v, y=y):
            hump = math.sin(math.pi * min(1.0, max(0.0, v))) ** 0.7 * min(1.0, min(u, 1 - u) * 14)
            return lay(x0 + 0.045 + (x1 - x0 - 0.090) * u, y + 0.026 * v, 0.0030 + 0.0125 * hump * (0.35 + 0.65 * (1 - v)))
        surf(slat, 40, 10, 0.0012, "patch", bevel=0, lo=False)
        box((x1 - x0 - 0.100, 0.0045, 0.007), "hole", M.Translation(lay((x0 + x1) / 2, y - 0.0008, 0.0060)), 0.0, lo=False)
    for k in range(7):
        for y in (ya + 0.012, yb - 0.012):
            rivet(lay(x0 + 0.014 + (x1 - x0 - 0.028) * k / 6, y, 0.0030), n, 0.0055)
    for k in range(1, 3):
        for x in (x0 + 0.014, x1 - 0.014):
            rivet(lay(x, ya + (yb - ya) * k / 3, 0.0030), n, 0.0055)
    (cx, cy), size = WARNING
    tri = [(0.0, 0.50), (0.49, -0.44), (-0.49, -0.44)]
    small = rounded([(a * size, b * size) for a, b in tri], 0.010, 4)

    def flat(h0, h1, pts):
        bm = bmesh.new()
        lo_, hi_ = ([bm.verts.new(lay(cx + p[0], cy + p[1], h)) for p in pts] for h in (h0, h1))
        bm.faces.new(hi_)
        bm.faces.new(lo_[::-1])
        for k in range(len(pts)):
            bm.faces.new((lo_[k], lo_[(k + 1) % len(pts)], hi_[(k + 1) % len(pts)], hi_[k]))
        return bm
    put(flat(0.0002, 0.0030, small), "warning", None, 0.0005, lo=flat(0.0002, 0.0030, small[::2]))
    for a, b in ((0, 0.36), (0.38, -0.37), (-0.38, -0.37)):
        rivet(lay(cx + a * size, cy + b * size, 0.0030), n, 0.0045)


def _bonnet_top(y):
    """The bonnet's face, the van standing square."""
    return next(z0 + (z1 - z0) * (y - y0) / (y1 - y0) for (y0, z0), (y1, z1) in zip(shell.BONNET, shell.BONNET[1:]) if y <= y1) + 0.003


# --------------------------------------------------------------------------- the driver's side

def window_bars():
    """The couch's windows barred: two frames of angle iron with ribbed rods, the third netted with fence wire. In red lead, never painted over."""
    a, b = shell.HOLE_Z
    for n, (y0, y1) in enumerate(PANES[-1]):
        group("Custom")
        kit.bind("-", 1.0, 1.0)
        guard("X", -H, -1, y0 + 0.006, y1 - 0.006, a + 0.006, b - 0.006, "net" if n == 2 else "rods", 4 if n == 0 else 3)


def guard(axis, face, way, a0, a1, z0, z1, kind, many, upright=False):
    """A window's guard standing 4 cm off the sheet on four feet."""
    off = 0.040
    P = (lambda u, z, h: V((face + way * h, u, z))) if axis == "X" else (lambda u, z, h: V((u, face + way * h, z)))
    out = X * way if axis == "X" else Y * way
    a0, a1, z0, z1 = a0 - 0.030, a1 + 0.030, z0 - 0.022, z1 + 0.020
    corners = [(a0, z0), (a1, z0), (a1, z1), (a0, z1)]
    mid = V(((a0 + a1) / 2, (z0 + z1) / 2))
    for (u0, w0), (u1, w1) in zip(corners, corners[1:] + corners[:1]):      # the frame: angle iron, mitred
        d = V((u1 - u0, w1 - w0)).normalized()
        inn = V((-d.y, d.x))
        inn = inn if inn.dot(mid - V((u0, w0))) > 0 else -inn
        up = (Y if axis == "X" else X) * inn.x + Z * inn.y
        sweep([(off - 0.022, 0.0), (off, 0.0), (off, 0.022), (off - 0.0035, 0.022), (off - 0.0035, 0.0035), (off - 0.022, 0.0035)],
              [(P(u0 + d.x * t + inn.x * 0, w0 + d.y * t, 0.0), out, up) for t in _steps(0.0, math.dist((u0, w0), (u1, w1)), 0.10)], "redlead", bevel=0.0006, sunk=False, fine=0.002)
    for u, w in ((a0 + 0.010, z0 + 0.10), (a1 - 0.010, z0 + 0.10), (a0 + 0.010, z1 - 0.10), (a1 - 0.010, z1 - 0.10)):      # its feet
        s = -1 if u < mid.x else 1
        foot = P(u + s * 0.018, w, 0.0025)
        size = (0.005, 0.052, 0.034) if axis == "X" else (0.052, 0.005, 0.034)
        box(size, "redlead", M.Translation(foot), 0.001)
        leg = (off - 0.004, 0.005, 0.030) if axis == "X" else (0.005, off - 0.004, 0.030)
        box(leg, "redlead", M.Translation(P(u - s * 0.004, w, off / 2)), 0.001)
        screw(P(u + s * 0.030, w, 0.005), out, 0.0062)
    h = off - 0.010
    if kind == "rods":
        for k in range(many):
            t = (k + 1) / (many + 1)
            tilt = R.uniform(-0.010, 0.010)
            if upright:
                u = a0 + (a1 - a0) * t
                pts = [P(u + tilt * (v - 0.5), z0 + 0.004 + (z1 - z0 - 0.008) * v, h) for v in (0, 0.25, 0.5, 0.75, 1)]
            else:
                w = z0 + (z1 - z0) * t
                pts = [P(a0 + 0.004 + (a1 - a0 - 0.008) * v, w + tilt * (v - 0.5), h) for v in [j / 8 for j in range(9)]]
            wire([[p[:] for p in pts]], "redlead", 0.0070)
            d = (pts[-1] - pts[0]).normalized()
            long = (pts[-1] - pts[0]).length
            for j in range(int(long / 0.011)):                      # (the rolled ribs of the rod)
                p = pts[0] + d * (0.011 * (j + 0.5)) + V((0, 0, 0))
                lathe([(0.0066, -0.0012), (0.0082, -0.0006), (0.0082, 0.0006), (0.0066, 0.0012)], "redlead", facing(p, (d + out * 0.35 * (1 if j % 2 else -1)).normalized()), 10, 0.0, lo=False)
            for p, e in ((pts[0], d), (pts[-1], -d)):
                weld(p + e * 0.004, e, 0.0072, high=0.005)
    else:
        step = 0.058
        wires = []
        for way_ in (-1, 1):                                       # a fence's net: two slants of crimped wire
            c = -(z1 - z0)
            while c < (a1 - a0) + (z1 - z0):
                lo_, hi_ = max(0.0, -c if way_ > 0 else c - (a1 - a0)), min(z1 - z0, (a1 - a0) - c if way_ > 0 else c)
                if hi_ - lo_ > 0.02:
                    u = lambda v: a0 + (c + v if way_ > 0 else c - v)
                    nodes = [lo_ + (hi_ - lo_) * j / 10 for j in range(11)]
                    wires.append([P(u(v), z0 + v, h + 0.0022 * way_)[:] for v in nodes])
                c += step
        wire(wires, "fence", 0.0024, res=1)


def _steps(a, b, step):
    n = max(1, math.ceil((b - a) / step))
    return [a + (b - a) * k / n for k in range(n + 1)]


def road_sign():
    """A road sign's plate over a hole in the side: riveted round, beaten a little to lie on the wall."""
    group("Custom")
    kit.bind("-", 1.0, 1.35)
    (cy, cz), r = SIGN

    def f(u, v):
        t, k = 2 * math.pi * u, v
        y, z = r * k * math.cos(t), r * k * math.sin(t)
        h = 0.0045 + 0.004 * max(0.0, N.noise(V((y * 7, z * 7, 2.0)))) + 0.010 * max(0.0, k - 0.90) / 0.10 * max(0.0, math.cos(t - 2.4)) ** 6
        return -(H + h), cy + y, cz + z
    bm, low = bmesh.new(), bmesh.new()
    for b, nu, nv in ((bm, 120, 30), (low, 28, 3)):
        rows = [[b.verts.new(f(i / nu, j / nv)) for i in range(nu)] for j in range(1, nv + 1)]
        mid = b.verts.new(f(0, 0))
        back = [b.verts.new(V(f(i / nu, 1.0)) + X * 0.010) for i in range(nu)]
        for i in range(nu):
            k = (i + 1) % nu
            b.faces.new((mid, rows[0][i], rows[0][k]))
            for a_, c_ in zip(rows, rows[1:]):
                b.faces.new((a_[i], c_[i], c_[k], a_[k]))
            b.faces.new((rows[-1][i], back[i], back[k], rows[-1][k]))
        b.faces.new(back)
    put(bm, "sign", None, 0.0, lo=low)
    for k in range(14):
        t = 2 * math.pi * (k + 0.3 + R.uniform(-0.12, 0.12)) / 14
        rivet((-(H + 0.0055), cy + (r - 0.022) * math.cos(t), cz + (r - 0.022) * math.sin(t)), (-1, 0, 0), 0.0062)


def mains():
    """A steel box for the mains: its socket under a sprung flap, a gland, a pipe for the wire up over the roof; the cable coiled on two hooks below."""
    group("Custom")
    kit.bind("-", 1.0, 1.25)
    (cy, cz), (wide, high) = SOCKET
    x = -(H + 0.032)
    box((0.070, wide, high), "cabinet", at(x, cy, cz), 0.006, 3)
    box((0.006, wide - 0.020, high - 0.020), "cabinet", at(x - 0.0365, cy, cz), 0.003, 3)
    for s in (-1, 1):
        for w in (-1, 1):
            screw((x - 0.039, cy + s * (wide / 2 - 0.024), cz + w * (high / 2 - 0.024)), (-1, 0, 0), 0.0050)
        box((0.005, 0.030, 0.034), "zinc", at(-(H + 0.002), cy + s * (wide / 2 + 0.010), cz + 0.08), 0.001)
        screw((-(H + 0.005), cy + s * (wide / 2 + 0.014), cz + 0.08), (-1, 0, 0), 0.0050)
    F = facing((x - 0.039, cy - 0.020, cz - 0.045), (-1, 0, 0.18))
    lathe([(0.022, -0.012), (0.044, -0.012), (0.045, 0.010), (0.041, 0.020), (0.030, 0.021), (0.022, 0.018)], "sockets", F, 48, lo=14)
    lathe([(0, 0.026), (0.030, 0.026), (0.037, 0.024), (0.038, 0.020), (0, 0.019)], "sockets", F @ M.Rotation(0.10, 4, "X"), 48, lo=12)
    box((0.030, 0.014, 0.012), "sockets", F @ M.Translation((0, 0.043, 0.017)), 0.003)
    # the pipe for the wire: up, over the gutter, in under the roof's rack
    y = cy + 0.070
    up = round_bend([(x + 0.005, y, cz + high / 2 - 0.004), (x + 0.005, y, WIN_TOP - 0.035), (-(H + 0.036), y, WIN_TOP + 0.030), (-(H + 0.030), y, 2.500), (-(H - 0.060), y, ROOF_Z + 0.040), (-(H - 0.260), y, ROOF_Z + 0.050)], 0.055)
    wire([line(up, step=0.06)], "conduit", 0.0105)
    lathe([(0.008, 0), (0.0185, 0), (0.0185, 0.012), (0.0150, 0.016), (0.0145, 0.026), (0.0105, 0.030)], "trim", facing((x + 0.005, y, cz + high / 2), (0, 0, 1)), 24, lo=8)
    for z in (1.930, 2.200, 2.430):
        box((0.026, 0.040, 0.016), "zinc", at(-(H + 0.014 + (0.016 if z < 2 else 0.006)), y, z), 0.003)
    # the cable on its hooks
    kit.bind("-", 1.0, 0.9)
    hang = V((-(H + 0.030), cy - 0.01, 1.205))
    for dy in (-0.045, 0.045):
        wire([[(-(H - 0.004), hang.y + dy, hang.z + 0.012), (-(H + 0.030), hang.y + dy, hang.z + 0.010), (-(H + 0.062), hang.y + dy, hang.z + 0.014), (-(H + 0.068), hang.y + dy, hang.z + 0.040)]], "steel", 0.0055)
        box((0.005, 0.030, 0.050), "steel", at(-(H + 0.002), hang.y + dy, hang.z + 0.020), 0.001)
    path, loops = [], 6
    for k in range(loops * 24 + 1):
        t = 2 * math.pi * k / 24
        n = k / 24
        a, b = 0.128 + 0.007 * math.sin(n * 2.9), 0.170 + 0.010 * math.sin(n * 1.7 + 1)
        drop = b * (1 - math.cos(t)) * 0.97
        side = a * math.sin(t) * (0.62 + 0.38 * min(1.0, drop / 0.10))
        path.append((-(H + 0.016 + 0.0072 * n + 0.004 * math.sin(t * 2 + n)), hang.y + side + 0.004 * math.sin(n * 4.0), hang.z + 0.018 - drop + 0.0025 * math.cos(n * 3.1)))
    end = V(path[-1]) + V((-0.012, 0.020, -0.045))                # (its free end hangs inside the coil, the plug on it)
    path += [(V(path[-1]) + V((-0.008, 0.014, -0.010)))[:], end[:]]
    wire([path], "orange", 0.0062, res=3, tol=0.006)
    tie = V((-(H + 0.040), hang.y + 0.006, hang.z - 0.300))
    band([(0.030, -0.012), (0.034, -0.012), (0.034, 0.012), (0.030, 0.012)], "trim", M.Translation(tie) @ M.Rotation(math.pi / 2, 4, "Y") @ M.Scale(0.62, 4, X), 24, lo=False)
    lathe([(0, 0), (0.016, 0.001), (0.0195, 0.008), (0.0195, 0.046), (0.0150, 0.060), (0.0085, 0.074), (0, 0.075)], "sockets", facing(end - V((0, -0.010, 0.070)), (0.0, -0.15, 1)), 28, lo=9)


# --------------------------------------------------------------------------- the door side

def fans():
    """Three fans out of computers in a tin box on the workshop's wall, each behind its wire guard, a tin hood over them against the drips."""
    group("Custom")
    kit.bind("-", 1.0, 1.35)
    cy, cz, pitch = 3.010, 1.600, 0.136
    w, h, face = 1.5 * pitch + 0.030, 0.098, H + 0.040
    holes = [circle(cy + k * pitch, cz, 0.0575, 40) for k in (-1, 0, 1)]
    o = rounded([(cy - w, cz - h), (cy + w, cz - h), (cy + w, cz + h), (cy - w, cz + h)], 0.010, 3)
    plate(o, "X", face - 0.0025, face, "patch", 0.0006, holes)
    for s in (-1, 1):
        box((0.040, 0.003, 2 * h - 0.012), "patch", at(H + 0.019, cy + s * (w - 0.0015), cz), 0.0008)
        box((0.040, 2 * w - 0.012, 0.003), "patch", at(H + 0.019, cy, cz + s * (h - 0.0015)), 0.0008)
        for z in (-0.055, 0.055):                                 # (its ears on the wall)
            box((0.003, 0.030, 0.030), "patch", at(H + 0.0015, cy + s * (w + 0.013), cz + z), 0.0008)
            screw((H + 0.003, cy + s * (w + 0.015), cz + z), (1, 0, 0), 0.0050)
    for k in (-1, 0, 1):
        y = cy + k * pitch
        F = facing((face, y, cz), (1, 0, 0))
        box((0.130, 0.130, 0.004), "hole", F @ M.Translation((0, 0, -0.036)), 0.0)
        band([(0.0570, -0.034), (0.0610, -0.034), (0.0610, -0.0026), (0.0570, -0.0026)], "trim", F, 40, lo=False)
        lathe([(0, -0.006), (0.019, -0.006), (0.0205, -0.009), (0.0205, -0.030), (0, -0.030)], "trim", F, 32, lo=10)
        for j in range(7):                                        # the blades
            a = 2 * math.pi * j / 7 + k

            def blade(u, v, a=a):
                r_ = 0.019 + 0.036 * u
                t = a + 0.55 * u + (v - 0.5) * (0.62 + 0.10 * u)
                return F @ V((r_ * math.cos(t), r_ * math.sin(t), -0.019 + 0.017 * (v - 0.5)))
            surf(blade, 8, 6, 0.0014, "blade" if k else "bladeold", bevel=0, lo=False)
        for r_ in (0.014, 0.027, 0.040, 0.053):                   # the guard
            wire([[(F @ V((r_ * math.cos(2 * math.pi * j / 32), r_ * math.sin(2 * math.pi * j / 32), 0.0055)))[:] for j in range(32)]], "chrome", 0.0011, res=2, cyc=True, lo=False)
        for j in range(4):
            a = math.pi / 4 + math.pi / 2 * j
            wire([[(F @ V((r_ * math.cos(a), r_ * math.sin(a), 0.0038)))[:] for r_ in (0.012, 0.055, 0.0745)]], "chrome", 0.0012, lo=False)
            screw(F @ V((0.0745 * math.cos(a), 0.0745 * math.sin(a), 0.0)), (1, 0, 0), 0.0032)
    for s in (-1, 1):
        for z in (-1, 1):
            screw((face, cy + s * (w - 0.014), cz + z * (h - 0.014)), (1, 0, 0), 0.0050)
        screw((face, cy + s * pitch / 2, cz + h - 0.014), (1, 0, 0), 0.0050)
    # the hood
    zt = cz + h + 0.020
    prof_ = [(0.0, 0.030), (0.001, 0.004), (0.030, -0.006), (0.108, -0.034), (0.113, -0.046)]
    surf(lambda u, v: (H + 0.003 + _lerp(prof_, v), cy + (w + 0.016) * (2 * u - 1), zt + _lerp(prof_, v, 1) - 0.004 * math.sin(u * 8)), 40, 24, 0.0015, "roofing", bevel=0, lo=0.8)
    for k in range(6):
        rivet((H + 0.0045, cy + w * (2 * (k + 0.5) / 6 - 1), zt + 0.019), (1, 0, 0), 0.0050)
    wire([[(H + 0.020, cy - w + 0.030, cz - h + 0.004), (H + 0.020, cy - w + 0.028, cz - h - 0.030), (H + 0.012, cy - w - 0.03, cz - h - 0.08), (H + 0.010, cy - w - 0.055, cz - h - 0.13), (H + 0.008, cy - w - 0.06, 1.225), (H - 0.010, cy - w - 0.055, 1.205)]], "trim", 0.0045)


def awning():
    """The awning rolled up over the wall: striped canvas on a pole, three straps round it, its two legs under it, held by brackets on the high roof."""
    group("Custom")
    kit.bind("-", 1.0, 1.0)
    y0, y1, z, x = 1.56, 3.42, 2.118, H + 0.066
    straps = (1.74, 2.50, 3.24)

    def f(u, v):
        y = y0 + (y1 - y0) * v
        t = 2 * math.pi * u
        squeeze = sum(math.exp(-((y - s) / 0.050) ** 2) for s in straps)
        r = 0.060 - 0.0085 * squeeze + 0.0060 * N.noise(V((math.cos(t) * 1.6, math.sin(t) * 1.6, y * 5.0))) + 0.0030 * N.noise(V((math.cos(t) * 5, math.sin(t) * 5, y * 16)))
        r += 0.0022 * math.sin(t * 9 + y * 14) * (0.3 + squeeze)
        seam = max(0.0, 1 - abs(u - 0.62) / 0.018)                 # (the free edge lying along the roll)
        return x + (r + 0.0045 * seam) * math.cos(t), y, z - 0.004 * math.sin((y - y0) * 2.2) + (r + 0.0045 * seam) * math.sin(t) * 0.94
    bm, n, m = bmesh.new(), 96, 300
    rows = [[bm.verts.new(f(i / n, j / m)) for i in range(n)] for j in range(m + 1)]
    for a, b in zip(rows, rows[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    part = put(bm, "awning", None, 0.0)
    kit.pipe_skin(part, f, 12, 18, 2 * math.pi * 0.060, 0.016)
    for y, way in ((y0, -1), (y1, 1)):                            # its ends: the turns of the roll
        F = facing((x, y, z), (0, way, 0))
        lathe([(0, 0.016), (0.011, 0.016), (0.011, 0.002), (0.016, 0.000), (0.020, 0.003), (0.026, 0.000), (0.030, 0.003), (0.037, 0.000), (0.041, 0.003), (0.048, 0.000), (0.052, 0.003), (0.058, -0.002), (0, -0.006)],
              "awning", F, 40, 0.0, lo=12)
    for y in straps:
        g = lambda u, v, y=y: (x + 0.0575 * math.cos(2 * math.pi * u) * 1.02, y + (v - 0.5) * 0.026, z - 0.004 * math.sin((y - y0) * 2.2) + 0.0575 * math.sin(2 * math.pi * u) * 0.97)
        surf(g, 60, 4, 0.0012, "belt", bevel=0, lo=False)
        box((0.006, 0.036, 0.024), "zinc", at(x + 0.060, y, z + 0.004), 0.002, lo=False)
        # the bracket: a flat bar out from the wall under it
        plate([(H - 0.030, z - 0.110), (H + 0.018, z - 0.085), (H + 0.072, z - 0.078), (H + 0.110, z - 0.055), (H + 0.110, z - 0.049), (H + 0.072, z - 0.070), (H + 0.012, z - 0.076), (H - 0.030, z - 0.030)], "Y", y - 0.050, y - 0.045, "bar", 0.0008)
        box((0.005, 0.050, 0.085), "bar", at(H - 0.002, y - 0.048, z - 0.055), 0.001, lo=False)
    for dx, dz in ((0.030, -0.066), (0.058, -0.060)):            # the legs
        rod([(H + dx, y0 + 0.05, z + dz), (H + dx, y1 - 0.10, z + dz)], "alu", 0.0095, 0.20)


def boards():
    """Two bridging boards of pierced steel for the holes in the road, clamped to the tail's quarter, one on the other: through their holes the black
    behind them."""
    group("Custom")
    kit.bind("-", 1.0, 1.15)
    y0, y1, z0, z1 = 2.650, 3.455, 0.500, 0.775
    for n, (dy, dz) in enumerate(((0.005, 0.003), (0.0, 0.0))):
        x = H + 0.012 + 0.026 * n
        o = rounded([(y0 + dy, z0 + dz), (y1 + dy, z0 + dz), (y1 + dy, z1 + dz), (y0 + dy, z1 + dz)], 0.018, 3)
        holes = [circle(y0 + dy + 0.062 + 0.0755 * i, z0 + dz + 0.060 + 0.0775 * j, 0.0215, 24) for i in range(10) for j in range(3)]
        board = plate(o, "X", x - 0.002, x + 0.0025, "pierced", 0.0008, holes, lo=False)
        # (the game's: the outer one pierced too, the one behind it whole, black where its holes are)
        kit.borrow(board, plate(o, "X", x - 0.002, x + 0.0025, "pierced", 0.0, [h[::3] for h in holes] if n else []), 0.016 if n else 0.045)
        for h in holes if n else []:
            c = V((x + 0.0025, sum(p[0] for p in h) / len(h), sum(p[1] for p in h) / len(h)))
            band([(0.0210, -0.004), (0.0285, -0.0005), (0.0265, 0.0035), (0.0225, 0.0045), (0.0205, 0.0025)], "pierced", facing(c, (1, 0, 0)), 28, lo=False)
        for w in (z0 + dz, z1 + dz):                              # its long edges rolled over
            rod([(x - 0.004, y0 + dy + 0.012, w), (x - 0.004, y1 + dy - 0.012, w)], "pierced", 0.0062, 0.20)
    box((0.004, y1 - y0 - 0.030, z1 - z0 - 0.030), "hole", at(H + 0.003, (y0 + y1) / 2 + 0.010, (z0 + z1) / 2), 0.0, lo=False)
    for y in (y0 + 0.200, y1 - 0.200):                            # the clamps
        box((0.008, 0.044, z1 - z0 + 0.100), "bar", at(H + 0.0490, y, (z0 + z1) / 2), 0.002)
        for s in (-1, 1):
            z = (z0 + z1) / 2 + s * ((z1 - z0) / 2 + 0.034)
            box((0.050, 0.036, 0.008), "bar", at(H + 0.024, y, z), 0.002)
            box((0.006, 0.044, 0.050), "bar", at(H + 0.002, y, z + s * 0.020), 0.001)
            screw((H + 0.005, y, z + s * 0.030), (1, 0, 0), 0.0060)
        F = facing((H + 0.053, y, (z0 + z1) / 2), (1, 0, 0))      # the wing nut
        lathe([(0, 0.020), (0.0055, 0.020), (0.0055, 0.014), (0.011, 0.012), (0.012, 0.0), (0, 0)], "zinc", F, 20, lo=8)
        for s in (-1, 1):
            box((0.030, 0.006, 0.018), "zinc", F @ M.Translation((s * 0.022, 0, 0.013)) @ M.Rotation(-s * 0.5, 4, "Y"), 0.003)


# --------------------------------------------------------------------------- the tail, below

def tail():
    """The rear windows barred, a road barrier's plank bolted across each door's foot."""
    z, high, (a, b) = PLANK
    for s, name in ((-1, "CustomDoorRearL"), (1, "CustomDoorRearR")):
        group(name)
        kit.bind("-", 1.0, 1.0)
        w = REAR_POST - 0.005
        x0, x1 = sorted((s * 0.095, s * (w - 0.095)))
        guard("Y", TAIL_Y, 1, x0, x1, 1.338, WIN_TOP - 0.106, "rods" if s < 0 else "net", 7, upright=True)
        kit.bind("-", 1.0, 1.2)
        x0, x1 = sorted((s * a, s * b))
        cut = R.uniform(-0.010, 0.010)
        o = [(x0, z - high / 2), (x1, z - high / 2 + cut), (x1 - 0.006, z + high / 2), (x0 + 0.004, z + high / 2 + cut)]
        plate(o, "Y", TAIL_Y - 0.004, TAIL_Y + 0.019, "barrier", 0.003)
        for x in (x0 + 0.045, (x0 + x1) / 2 + 0.03, x1 - 0.050):
            for dz in (-0.045, 0.045):
                lathe([(0, 0.0055), (0.006, 0.0050), (0.0125, 0.0015), (0.0130, 0.0), (0, 0)], "zinc", facing((x, TAIL_Y + 0.019, z + dz), (0, 1, 0)), 20, 0.0, lo=False)


def flaps():
    """Mud flaps cut from a conveyor's belt behind the wheels, a bar across their heads."""
    group("Custom")
    for s in (-1, 1):
        for y, top, foot, wide in ((REAR_Y + 0.465, 0.470, 0.130, 0.270), (-1.150, 0.415, 0.145, 0.250)):
            kit.bind("-", 1.0, 0.9)
            x0 = s * (H - 0.150)
            lean = R.uniform(-0.012, 0.012)

            def f(u, v):
                z = top + (foot - top) * v
                return x0 + (u - 0.5) * wide + lean * v, y + 0.050 * v ** 1.8 + 0.010 * math.sin(u * 5 + y) * v, z + 0.006 * math.sin(u * 7 + s) * v
            surf(f, 20, 24, 0.0080, "belting", bevel=0.001, lo=0.6)
            box((wide, 0.008, 0.032), "steel", at(x0, y + 0.006, top - 0.020), 0.0015)
            for k in (-1, 0, 1):
                screw((x0 + k * wide * 0.36, y + 0.010, top - 0.020), (0, 1, 0), 0.0055)


# --------------------------------------------------------------------------- the roof

def rack():
    """The roof's rack: two rails of water pipe on feet, cross bars; on it planks, a folded ladder, a tarpaulin rolled and tied, the crew's aerials: a
    fishbone one laid on its side and one made of a tin."""
    group("Custom")
    kit.bind("-", 1.0, 0.8)
    rx, z, y0, y1 = 0.800, ROOF_Z + 0.056, -0.42, 3.22
    for s in (-1, 1):
        rail = round_bend([(s * rx, y0, ROOF_Z + 0.012), (s * rx, y0 + 0.02, z), (s * rx, y1 - 0.02, z), (s * rx, y1, ROOF_Z + 0.012)], 0.034)
        wire([line(rail, step=0.20)], "bar", 0.0155)
        for k in range(4):
            y = y0 + 0.62 + (y1 - y0 - 1.24) * k / 3
            rod([(s * rx, y, ROOF_Z - 0.006), (s * rx, y, z)], "bar", 0.0115, 0.05)
            box((0.085, 0.060, 0.006), "bar", at(s * rx, y, ROOF_Z + 0.004), 0.001)
            weld((s * rx, y, ROOF_Z + 0.008), (0, 0, 1), 0.0115)
            for dx in (-0.030, 0.030):
                screw((s * rx + dx, y, ROOF_Z + 0.007), (0, 0, 1), 0.0050)
    for y in (0.30, 1.28, 2.14, 3.00):
        rod([(-rx, y, z - 0.034), (rx, y, z - 0.034)], "bar", 0.0115, 0.16)
        for s in (-1, 1):
            weld((s * (rx - 0.012), y, z - 0.034), (-s, 0, 0), 0.0118)
    bed = z - 0.022
    # planks
    for n, (x, dy, long, tilt) in enumerate(((0.655, 0.00, 2.72, 0.004), (0.455, 0.10, 2.50, -0.010), (0.560, -0.06, 2.62, 0.012))):
        up = bed + 0.018 + (0.036 if n == 2 else 0.0)
        bm = bmesh.new()
        rows = []
        for j in range(15):
            v = j / 14
            y = 0.18 + dy + long * v
            sag = 0.006 * math.sin(v * 7 + n * 2)
            c = V((x + tilt * (v - 0.5) * 6, y, up + sag))
            rows.append([c + V((a * 0.092, 0, b * 0.016)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        low = bmesh.new()
        for b, rs in ((bm, rows), (low, rows[::7])):
            vs = [[b.verts.new(p) for p in r_] for r_ in rs]
            for r0, r1 in zip(vs, vs[1:]):
                for k in range(4):
                    b.faces.new((r0[k], r0[(k + 1) % 4], r1[(k + 1) % 4], r1[k]))
            b.faces.new(vs[0])
            b.faces.new(vs[-1])
        put(bm, "plank", None, 0.003, lo=low)
    # the ladder, folded
    for lay, up in ((0.0, bed + 0.014), (0.030, bed + 0.046)):
        for s in (-1, 1):
            box((0.024, 1.86, 0.028), "alu", at(0.115 + s * (0.165 - lay * 0.4), 2.235 + lay, up), 0.003)
        for k in range(7):
            rod([(0.115 - 0.150, 1.44 + 0.262 * k + lay, up), (0.115 + 0.150, 1.44 + 0.262 * k + lay, up)], "alu", 0.0115, 0.30)
    # the tarpaulin
    ties = (0.62, 1.55, 2.42)
    a0, a1, tx, tz = 0.28, 2.78, -0.590, bed + 0.031               # (it has sagged flat: what stands up hits the tunnels' signs)

    def f(u, v):
        y, t = a0 + (a1 - a0) * v, 2 * math.pi * u
        tight = sum(math.exp(-((y - s) / 0.07) ** 2) for s in ties)
        r_ = 0.060 - 0.010 * tight + 0.012 * N.noise(V((math.cos(t) * 1.3, math.sin(t) * 1.3, y * 3.6))) + 0.005 * N.noise(V((math.cos(t) * 4, math.sin(t) * 4, y * 11)))
        r_ += 0.004 * math.sin(t * 7 + y * 9) * tight
        return tx + 1.32 * r_ * math.cos(t) + 0.018 * math.sin(y * 2.4), y, tz + 0.56 * r_ * math.sin(t)
    bm, n, m = bmesh.new(), 84, 260
    rows = [[bm.verts.new(f(i / n, j / m)) for i in range(n)] for j in range(m + 1)]
    for a, b in zip(rows, rows[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    part = put(bm, "tarp", None, 0.0)
    kit.pipe_skin(part, f, 11, 20, 2 * math.pi * 0.060, 0.022)
    for v, way in ((0.0, -1), (1.0, 1)):
        y = a0 + (a1 - a0) * v
        mid = sum((V(f(i / 8, v)) for i in range(8)), V()) / 8
        lathe([(0, 0.004), (0.014, 0.000), (0.022, 0.006), (0.034, 0.000), (0.044, 0.006), (0.056, 0.000), (0.068, 0.003), (0.072, -0.004), (0, -0.010)], "tarp", M.Translation(mid) @ M.Scale(0.48, 4, Z) @ facing((0, 0, 0), (0, way, 0)), 36, 0.0, lo=11)
    kit.bind("-", 1.0, 0.9)
    for y in ties:
        mid = sum((V(f(i / 8, (y - a0) / (a1 - a0))) for i in range(8)), V()) / 8
        rope([mid + V((0.073 * math.cos(a), 0.010 * math.sin(a * 0.5), 0.034 * math.sin(a))) for a in [2 * math.pi * k / 60 for k in range(125)]], 0.0050, "rope", turn=0.03)
    # the fishbone aerial, on its side along the driver's rail
    kit.bind("-", 1.0, 0.8)
    ax, az = -0.935, z + 0.021
    rod([(ax, 1.05, az), (ax, 2.30, az)], "alu", 0.0085, 0.30)
    for k, half in enumerate((0.150, 0.140, 0.118, 0.110, 0.104, 0.099, 0.095, 0.092)):
        y = 1.10 + (0.0 if k == 0 else 0.16 + 0.148 * (k - 1))
        rod([(ax - half * 0.55, y, az - half * 0.55), (ax + half * 0.25, y, az + half * 0.25)], "alu", 0.0042, 0.40)
    for y in (1.36, 2.02):
        box((0.150, 0.026, 0.006), "bar", at(ax + 0.066, y, az - 0.010), 0.001)
    rod([(ax + 0.01, 1.27, az), (ax + 0.04, 1.40, az - 0.030), (-rx - 0.016, 1.62, z - 0.020), (-rx - 0.014, 2.10, z - 0.022), (-rx - 0.030, 2.42, ROOF_Z + 0.030)], "trim", 0.0042, 0.12)
    # and the tin one, looking ahead
    F = facing((-0.905, -0.235, z + 0.005), (0, -1, 0.06)) @ M.Rotation(math.radians(-62), 4, "Z")      # (its plug to the rail: on top it would be the highest thing there)
    lathe([(0, -0.090), (0.046, -0.090), (0.049, -0.088), (0.049, -0.086), (0.0465, -0.083), (0.0465, -0.040), (0.0475, -0.036), (0.0465, -0.032), (0.0465, 0.000), (0.0475, 0.004), (0.0465, 0.008), (0.0465, 0.086), (0.049, 0.089), (0.049, 0.091),
           (0.0455, 0.091), (0.0455, -0.080), (0, -0.080)], "tin", F, 40, lo=12)
    rod([F @ V((0, 0.056, -0.030)), F @ V((0, -0.006, -0.030))], "chrome", 0.0030, 0.05, lo=False)
    lathe([(0, 0), (0.008, 0), (0.008, 0.016), (0.0055, 0.018), (0.0055, 0.030), (0, 0.030)], "chrome", facing(F @ V((0, 0.045, -0.030)), F.to_3x3() @ Y), 18, lo=6)
    for d in (-0.050, 0.045):
        band([(0.0470, -0.006), (0.0492, -0.006), (0.0492, 0.006), (0.0470, 0.006)], "zinc", F @ M.Translation((0, 0, d)), 40, lo=False)
    box((0.072, 0.030, 0.006), "bar", at(-0.828, -0.250, z - 0.012), 0.001)
    rod([F @ V((0, 0.073, -0.030)), F @ V((0.03, 0.090, -0.060)), (-rx - 0.020, 0.00, z + 0.004), (-rx - 0.017, 0.50, z + 0.010), (-rx - 0.018, 1.10, z + 0.004)], "trim", 0.0042, 0.12)


def build():
    push_bar()
    intake()
    visor()
    louvres()
    window_bars()
    road_sign()
    mains()
    fans()
    awning()
    boards()
    tail()
    flaps()
    rack()
