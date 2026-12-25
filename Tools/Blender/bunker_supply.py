"""The supply room's dispenser (Docs/BunkerCamp.md §4.2): a pre-war vending machine the team gutted and rebuilt as the
starting-item station, and the add-ons each building level bolts onto it, plus the room's slotted-angle shelving.

The machine is 1.0 × 0.8 × 1.85 m (W × D × H) against the wall (its back at y = +0.4, the wall just behind). Its origin is on
the floor at the middle of its footprint. **The add-ons share the machine's origin**: the builder places
`bunker_dispenser_coffee` (its right side), `_tester` (its top) and `_press` (beside it on the right, its chute running
from the shelf on the left into the machine's top) at the same transform as `bunker_dispenser`. The press's chute
expects `bunker_supply_shelf` standing with its right edge 0.25 m left of the machine (shelf origin at x = -1.35).
`bunker_dispenser_down` (level 0) has its own origin at the middle of the fallen machine.

The machine: an off-white composite cabinet with big radii (pre-war), a graphite plinth and window frame; behind the glass
four shelves of steel spirals hold the stock; the right column's coin panel is gone, replaced by a riveted rusty plate
carrying the AI's amber screen and a keypad; the delivery hatch below the window.

Run:  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/bunker_supply.py -- <root> [names]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bunker_parts as bp  # noqa: E402
import shapes as s  # noqa: E402
from bunker_crew import angle, cable, cyl, pip, rb, run_cable  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

PI = math.pi
W, D, H = 1.0, 0.8, 1.85
YF = -0.4                       # the machine's front face
WX0, WX1 = -0.44, 0.17          # the window (and the cavity behind it) in x
WZ0, WZ1 = 0.44, 1.72           # ... in z
SHELVES = (0.5, 0.8, 1.1, 1.4)  # the spiral shelves' top faces
COLS = (-0.34, -0.135, 0.07)    # the spirals' x
XS = W / 2                      # the machine's right side, where the add-ons mount
RAILS = (0.95, 1.55)            # the two mounting rails bolted along the right side (their centre z)
RAIL_T = 0.045                  # ... their section (45 mm square); an add-on bolts on at x = XS + RAIL_T
HOLE = (XS, 0.25, 1.3)          # the grommeted hole cut in the right side for the add-ons' cables
LEAN = -0.008                   # the machine leans: its right end stands on shims (radians about Y, left foot as pivot)


def rivets(points, r=0.006, axis="-Y"):
    """Rivet or bolt heads: plain six-sided buttons (at 3-5 m a bevel is invisible)."""
    return [cyl(r, r * 0.8, p, axis=axis, seg=6, r=0.0) for p in points]


def lean(k, shims=True):
    """Tilt everything in the kit as the machine stands (its right end up on shims); an add-on gets the same tilt, so
    it stays on its mounts. shims: the two wooden wedges under the plinth's right end (the machine's own model)."""
    m = Matrix.Translation((-0.47, 0, 0)) @ Matrix.Rotation(LEAN, 4, "Y") @ Matrix.Translation((0.47, 0, 0))
    for bms in k.parts.values():
        for b in bms:
            b.transform(m)
    if shims:
        lift = -0.94 * math.sin(LEAN)
        for y, yaw in ((-0.24, 0.1), (0.26, -0.15)):
            k.add("Wood", rb((0.13, 0.07, lift + 0.002), (0.43, y, lift / 2), r=0.0, rot=(0, 0, yaw), taper=(0.6, 1.0)))


# --------------------------------------------------------------------------- the machine

def spiral(k, x, z_shelf, turns=2.5, r=0.045):
    """A vending spiral lying on its shelf front to back, its motor cup at the back."""
    pts = []
    n = int(turns * 4)
    for i in range(n + 1):
        a = i / n * turns * 2 * PI
        pts.append((x + r * math.sin(a), -0.31 + 0.6 * i / n, z_shelf + r + 0.002 - r * math.cos(a)))
    k.add("Metal", s.tube(pts, 0.003, res=0, smooth=False))
    k.add("Dark", cyl(0.03, 0.04, (x, 0.335, z_shelf + r), axis="Y", seg=6, r=0.0))   # against the cavity back


def flashlight(k, x, y, z):
    """A flashlight lying across a spiral: the knurled body, the wider head, the lens."""
    k.add("Rubber", cyl(0.018, 0.12, (x - 0.02, y, z), axis="X", seg=8, r=0.0))
    k.add("Metal", s.lathe([(0.018, 0.0), (0.027, 0.04), (0.027, 0.05), (0.0, 0.052)], seg=6, axis="X", loc=(x + 0.035, y, z)))


def medkit(k, x, y, z):
    """A medkit standing between the coils: a soft pouch, a white cross on its front."""
    k.add("Fabric", rb((0.13, 0.055, 0.1), (x, y, z + 0.05), r=0.012))
    k.add("Paper", rb((0.05, 0.004, 0.016), (x, y - 0.028, z + 0.055), r=0.0), rb((0.016, 0.004, 0.05), (x, y - 0.028, z + 0.055), r=0.0))


def vending(k, lit=True, stock=True, broken=False):
    """The machine upright at the origin (see the module docstring). broken: dead, its glass in cracked shards, its
    original coin panel gone (lying elsewhere), no AI parts."""
    c = "Composite"
    k.add("Graphite", rb((0.94, 0.72, 0.09), (0, 0.02, 0.045), r=0.012))                       # the plinth
    side = rb((0.06, D, 1.69), (-0.47, 0, 0.08 + 0.845), r=0.025, seg=2)                       # the left side
    k.add(c, side if broken else dented(side))
    k.add(c, rb((0.31, D, 1.69), (0.345, 0, 0.08 + 0.845), r=0.025, seg=2))                     # the control column
    k.add(c, rb((W + 0.012, D + 0.012, 0.14), (0, 0, H - 0.07), r=0.04, seg=2))                 # the top header, a cap over the sides
    k.add(c, rb((0.68, D - 0.012, 0.36), (-0.15, 0.006, 0.08 + 0.18), r=0.02))                  # the hatch section, set back 12 mm
    k.add("Dark", rb((0.66, 0.03, 1.34), (-0.135, 0.37, 1.09), r=0.0))                          # the cavity's back
    k.add("Graphite", rb((0.42, 0.012, 0.07), (-0.1, YF - 0.009, H - 0.07), r=0.006))          # the header's dark strip
    gy = YF + 0.012
    if broken:      # the original graphite window frame, its glass in shards
        fx0, fx1, fz0, fz1 = WX0 - 0.02, WX1 + 0.02, WZ0 - 0.02, WZ1 + 0.02
        for x in (fx0 + 0.015, fx1 - 0.015):
            k.add("Graphite", rb((0.03, 0.03, fz1 - fz0), (x, YF + 0.01, (fz0 + fz1) / 2), r=0.006))
        for z in (fz0 + 0.015, fz1 - 0.015):
            k.add("Graphite", rb((fx1 - fx0 - 0.02, 0.03, 0.03), ((fx0 + fx1) / 2, YF + 0.01, z), r=0.006))
        if not os.environ.get("BUNKER_NOGLASS"):
            k.add("Glass", rb((0.36, 0.006, 0.7), (WX0 + 0.19, gy, WZ0 + 0.36), r=0.002, rot=(0, 0.02, 0)))
            k.add("Glass", rb((0.22, 0.006, 0.55), (WX1 - 0.12, gy, WZ0 + 0.3), r=0.002, rot=(0.0, -0.015, 0)))
            k.add("Glass", rb((0.58, 0.006, 0.38), ((WX0 + WX1) / 2, gy, WZ1 - 0.2), r=0.002, rot=(0, 0.01, 0)))
    else:
        rebuilt_door(k)
    # the shelves, their price strips, the spirals and the stock
    for i, zs in enumerate(SHELVES):
        k.add("Metal", rb((WX1 - WX0 + 0.02, 0.68, 0.012), ((WX0 + WX1) / 2, 0.0, zs - 0.006), r=0.002))
        k.add("Graphite", rb((WX1 - WX0 + 0.02, 0.012, 0.035), ((WX0 + WX1) / 2, -0.345, zs - 0.012), r=0.003))
        for j, x in enumerate(COLS):
            if broken and (i + j) % 3 == 0:
                continue                                    # spirals pulled out for parts
            spiral(k, x, zs)
            if not stock:
                continue
            for n, y in enumerate((-0.21, -0.01)):
                if (i * 3 + j + n) % 7 == 3:
                    continue                                # an empty slot: someone took one
                if i % 2 == 0:
                    flashlight(k, x, y, zs + 0.03)
                else:
                    medkit(k, x, y, zs)
    # the delivery hatch
    hx, hz = -0.15, 0.25
    k.add("Dark", rb((0.5, 0.03, 0.2), (hx, YF + 0.005, hz), r=0.004))
    k.add("Graphite", rb((0.48, 0.014, 0.17), (hx, YF - 0.006, hz + 0.005), r=0.006, rot=(-0.12, 0, 0)))
    k.add("Graphite", rb((0.2, 0.025, 0.02), (hx, YF - 0.02, hz + 0.075), r=0.006))
    # the right column: lower grille, and the panel area
    for j in range(5):
        k.add("Graphite", rb((0.18, 0.012, 0.012), (0.345, YF - 0.002, 0.62 + j * 0.035), r=0.004))
    if broken:
        k.add("Dark", rb((0.24, 0.02, 0.5), (0.345, YF + 0.004, 1.25), r=0.004))                # the hole the panel left
        k.add("Rubber", cable([(0.3, YF + 0.0, 1.2), (0.32, YF - 0.06, 1.05), (0.37, YF - 0.03, 0.95)], 0.005))
        return
    # the team's panel: a riveted rusty plate, the AI's screen in a graphite bezel, a keypad, a card slot, the pip
    k.add("Rust", rb((0.25, 0.008, 0.54), (0.345, YF - 0.003, 1.25), r=0.003))
    k.add("Metal", rivets([(0.345 + sx * 0.11, YF - 0.009, 1.0 + j * 0.1) for sx in (-1, 1) for j in (0, 2, 3, 5)], 0.006))
    k.add("Graphite", rb((0.2, 0.03, 0.15), (0.345, YF - 0.018, 1.4), r=0.02))
    k.add("Screen" if lit else "Glass", rb((0.16, 0.01, 0.11), (0.345, YF - 0.031, 1.405), r=0.01))
    k.add("Graphite", rb((0.13, 0.02, 0.15), (0.345, YF - 0.014, 1.17), r=0.01))
    for r_ in range(4):
        for c_ in range(3):
            k.add("Composite", rb((0.028, 0.012, 0.024), (0.31 + c_ * 0.035, YF - 0.026, 1.22 - r_ * 0.032), r=0.0))
    k.add("Dark", rb((0.09, 0.012, 0.01), (0.345, YF - 0.012, 1.06), r=0.0))
    pip(k, (0.43, YF - 0.02, 1.47), 0.007)
    k.add("Rubber", cable([(0.25, YF - 0.008, 1.34), (0.23, YF - 0.012, 1.25), (0.25, YF - 0.008, 1.1)], 0.004))
    # tape on a cracked corner of the glass and over the side seam
    k.add("Tape", rb((0.2, 0.003, 0.045), (WX1 - 0.1, YF + 0.007, WZ1 - 0.12), r=0.001, rot=(0, 0.7, 0)))
    k.add("Tape", rb((0.16, 0.003, 0.045), (WX1 - 0.08, YF + 0.007, WZ1 - 0.14), r=0.001, rot=(0, -0.5, 0)))
    k.add("Tape", rb((0.003, 0.05, 0.5), (-0.5, -0.36, 0.95), r=0.001))
    replaced_panel(k)
    # the power cable down the back to a socket box on the wall
    k.add("Rubber", cable([(0.38, 0.39, 0.3), (0.42, 0.42, 0.24), (0.44, 0.44, 0.3), (0.44, 0.445, 0.38)], 0.007))
    k.add("Dark", rb((0.08, 0.035, 0.11), (0.44, 0.452, 0.42), r=0.006))
    rebuilt_body(k)


def dented(bm, p=(-0.5, -0.4, 0.3), radius=0.22, depth=0.05):
    """The machine's left side with a kicked-in dent at its front lower corner: extra edge loops around the corner, then
    the outer vertices pushed in (toward +X and +Y) with a smooth falloff."""
    p = Vector(p)
    for z in [0.13 + 0.06 * i for i in range(7)]:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, z), plane_no=(0, 0, 1))
    for y in [-0.37 + 0.05 * i for i in range(4)]:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, y, 0), plane_no=(0, 1, 0))
    push = Vector((0.75, 0.66, 0.0))
    for v in bm.verts:
        if v.co.x > -0.47:
            continue                                  # only the outer half of the panel's thickness moves
        d = (v.co - p).length
        if d < radius:
            f = (1 - d / radius) ** 2
            v.co += push * depth * f
    bm.normal_update()
    return bm


def replaced_panel(k):
    """The back two thirds of the left side, cut out and replaced by a 10 mm rusty steel sheet riveted over the hole:
    its front edge torch-cut and ragged, a row of rivets along every edge."""
    import random
    rnd = random.Random(7)
    x_out, t = -W / 2 - 0.002, 0.01
    y0, y1, z0, z1 = -0.16, 0.385, 0.12, 1.02
    pts = [(y1, z0), (y1, z1)]
    n = 8
    for i in range(n + 1):                             # the top edge, back to front, a little wavy
        pts.append((y1 - (y1 - y0) * i / n, z1 + rnd.uniform(-0.012, 0.012) if 0 < i < n else z1))
    for i in range(1, n):                              # the ragged front edge, top to bottom
        pts.append((y0 + rnd.uniform(-0.025, 0.025), z1 - (z1 - z0) * i / n))
    pts.append((y0, z0))
    bm = bmesh.new()
    vs = [bm.verts.new((x_out, y, z)) for y, z in pts]
    face = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[face])
    bmesh.ops.translate(bm, vec=(-t, 0, 0), verts=[e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)])
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    k.add("Rust", bm)
    xr = x_out - t - 0.002
    edge = [(y1 - 0.025, z0 + 0.03 + j * 0.17) for j in range(6)] + [(y1 - 0.09 - j * 0.14, z1 - 0.03) for j in range(3)] + \
           [(y0 + 0.045, z0 + 0.06 + j * 0.16) for j in range(6)] + [(y0 + 0.16, z0 + 0.03)]
    k.add("Metal", rivets([(xr, y, z) for y, z in edge], 0.007, axis="-X"))


def gusset(a, b, c, t=0.008):
    """A triangular steel gusset plate through three points, t thick (a welded corner brace)."""
    a, b, c = Vector(a), Vector(b), Vector(c)
    n = (b - a).cross(c - a).normalized() * (t / 2)
    bm = bmesh.new()
    lo = [bm.verts.new(p - n) for p in (a, b, c)]
    hi = [bm.verts.new(p + n) for p in (a, b, c)]
    bm.faces.new(lo)
    bm.faces.new(hi[::-1])
    for i in range(3):
        j = (i + 1) % 3
        bm.faces.new((lo[j], lo[i], hi[i], hi[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def mount_plate(k, x, y, z, w=0.12, h=0.12):
    """A heavy 10 mm plate bolted to a side rail with four bolts: how every add-on is fixed to the machine."""
    k.add("Metal", rb((0.01, w, h), (x + 0.005, y, z), r=0.0))
    k.add("Metal", rivets([(x + 0.012, y + sy * (w / 2 - 0.02), z + sz * (h / 2 - 0.02)) for sy in (-1, 1) for sz in (-1, 1)], 0.011, axis="X"))


def rebuilt_door(k):
    """The team's door in place of the lost glass one: scratched plexi held in a frame welded from 25 mm square tube
    (verticals full height, rails between them), a flat bar across the middle against kicks, three hinge knuckles
    welded to the left side, a hasp and a padlock at the right."""
    x0, x1, z0, z1 = WX0 - 0.03, WX1 + 0.03, WZ0 - 0.03, WZ1 + 0.03
    tb = 0.04                                                         # the tube's face width
    yd = YF - 0.0165
    for x in (x0 + tb / 2, x1 - tb / 2):
        k.add("Rust", rb((tb, 0.03, z1 - z0), (x, yd, (z0 + z1) / 2), r=0.003))
    for z in (z0 + tb / 2, z1 - tb / 2, (z0 + z1) / 2 + 0.08):
        k.add("Rust", rb((x1 - x0 - 2 * tb + 0.004, 0.026, tb - 0.004), ((x0 + x1) / 2, yd, z), r=0.0))
    if not os.environ.get("BUNKER_NOGLASS"):
        k.add("Glass", rb((x1 - x0 - 0.05, 0.005, z1 - z0 - 0.05), ((x0 + x1) / 2, yd + 0.008, (z0 + z1) / 2), r=0.0))
    for z in (z0 + 0.18, (z0 + z1) / 2, z1 - 0.18):                 # the hinges: a knuckle and a leaf onto the side
        k.add("Metal", cyl(0.011, 0.07, (x0 - 0.009, yd - 0.004, z), seg=8, r=0.0),
              rb((0.03, 0.004, 0.06), (x0 - 0.024, YF - 0.002, z), r=0.0))
    k.add("Metal", rb((0.05, 0.005, 0.09), (x1 + 0.018, YF - 0.003, 1.06), r=0.0))   # the hasp on the column
    k.add("Metal", rb((0.012, 0.03, 0.03), (x1 - 0.01, yd - 0.02, 1.06), r=0.0))     # ... its staple on the frame
    k.add("Metal", rb((0.04, 0.018, 0.045), (x1 + 0.005, yd - 0.04, 1.02), r=0.004))  # the padlock
    k.add("Metal", s.tube([(x1 - 0.008, yd - 0.04, 1.04), (x1 - 0.008, yd - 0.04, 1.07), (x1 + 0.018, yd - 0.04, 1.07),
                           (x1 + 0.018, yd - 0.04, 1.04)], 0.0035, res=0, smooth=False))


def rebuilt_body(k):
    """What the rebuild left on the cabinet: a riveted patch over the old logo on the header, tape down the seam between
    the window and the column, two mounting rails bolted along the right side and a hole cut in it with a rubber
    grommet for the add-ons' cables, a fan box bolted over a cut-out in the left side."""
    hy = -(D + 0.012) / 2
    k.add("Rust", rb((0.34, 0.006, 0.1), (0.31, hy - 0.003, H - 0.07), r=0.0, rot=(0, 0.02, 0)))
    k.add("Metal", rivets([(0.31 + sx * 0.15, hy - 0.007, H - 0.07 + sz * 0.035) for sx in (-1, -0.33, 0.33, 1) for sz in (-1, 1)], 0.005))
    k.add("Tape", rb((0.05, 0.003, 0.6), (WX1 + 0.05, YF - 0.0015, 0.65), r=0.0, rot=(0, 0.01, 0)))
    for z in RAILS:
        k.add("Metal", rb((RAIL_T, 0.72, RAIL_T), (XS + RAIL_T / 2, 0.0, z), r=0.003))
        k.add("Metal", rivets([(XS + RAIL_T + 0.003, y, z) for y in (-0.32, -0.1, 0.12, 0.32)], 0.012, axis="X"))
    hx, hy_, hz = HOLE
    k.add("Rubber", cyl(0.045, 0.012, (hx + 0.002, hy_, hz), axis="X", seg=10, r=0.0))
    k.add("Dark", cyl(0.03, 0.014, (hx + 0.004, hy_, hz), axis="X", seg=10, r=0.0))
    # the fan box on the left side: a cut-out with a pre-war fan behind a bar guard, bolted at the corners
    xl = -W / 2
    k.add("Graphite", rb((0.05, 0.26, 0.26), (xl - 0.022, 0.2, 1.2), r=0.01))
    for j in range(4):
        k.add("Metal", rb((0.012, 0.22, 0.012), (xl - 0.05, 0.2, 1.11 + j * 0.06), r=0.0))
    k.add("Metal", rivets([(xl - 0.05, 0.2 + sy * 0.11, 1.2 + sz * 0.11) for sy in (-1, 1) for sz in (-1, 1)], 0.008, axis="-X"))


def bunker_dispenser():
    """Level 1: the machine upright and lit — flashlights and medkits on the spirals behind the glass, the AI's amber
    screen and keypad on a riveted rusty plate where the coin panel was, a rusty patch riveted over a hole in its side,
    tape on a cracked corner, its cable to a socket on the wall. Reads from 3-5 m: an off-white box with a big dark
    window full of stock, the amber screen at the right, the dark hatch below."""
    k = bp.Kit()
    vending(k)
    lean(k)
    k.export("bunker_dispenser")


def drape(k, size, loc, seed=0):
    """A tarp thrown over a box-shaped thing: flat on top with slack, its sides falling in folds and flaring out on the
    floor (the shared tarp is a lumpy pillow, right for a heap, not for a machine under it)."""
    import random
    rnd = random.Random(seed)
    w, d, h = size
    bm = s.rbox((w, d, h), (0, 0, h / 2), r=0.05, seg=2)
    bm = s.smooth(bm, 2)
    ph = [rnd.random() * 6.28 for _ in range(6)]
    for v in bm.verts:
        x, y, z = v.co
        t = 1.0 - min(1.0, z / h)                     # 0 at the top, 1 at the floor
        flare = 1.0 + (0.08 + 0.06 * math.sin(x * 4 + y * 3 + ph[4])) * t * t
        fold = 0.035 * t * (math.sin(x * 17 + ph[0]) + 0.6 * math.sin(y * 13 + ph[1]))
        v.co.x = x * flare + (fold if abs(x) > w * 0.45 else 0.0)
        v.co.y = y * flare + (fold if abs(y) > d * 0.45 else 0.0)
        if z > h * 0.95:
            v.co.z = z + 0.02 * math.sin(x * 9 + ph[2]) * math.sin(y * 7 + ph[3]) - 0.03 * max(0.0, x / w)
        if z < 0.01:
            v.co.z = 0.0
        elif t > 0.85:                                # an uneven hem: here it lies on the floor, there it hangs short
            v.co.z = max(0.0, v.co.z + 0.04 * (1 + math.sin(x * 7 + y * 5 + ph[5])) * (t - 0.85) / 0.15)
    k.add("Canvas", s.place(bm, loc))


def bunker_dispenser_down():
    """Level 0: the dead machine lying on its back on the floor (its top toward -X), the glass in cracked shards, some
    spirals pulled out, the shelves empty; its original coin panel lies loose on the floor in front, a tarp half over
    the machine. ~1.85 × 1.0 × 0.8 m. Reads from 3-5 m: a long pale box on the floor, half under a lumpy tarp."""
    tmp = bp.Kit()
    vending(tmp, lit=False, stock=False, broken=True)
    k = bp.Kit()
    m = Matrix(((0, 0, -1, H / 2), (1, 0, 0, 0), (0, -1, 0, D / 2), (0, 0, 0, 1)))   # (x, y, z) -> (H/2 - z, x, D/2 - y)
    for name, bms in tmp.parts.items():
        for b in bms:
            b.transform(m)
        k.add(name, bms)
    tmp.parts = {}
    # the loose original coin panel on the floor in front
    k.add("Composite", rb((0.26, 0.56, 0.025), (0.45, -0.78, 0.0125), r=0.008, rot=(0, 0, 0.25)))
    k.add("Graphite", rb((0.14, 0.1, 0.01), (0.43, -0.7, 0.028), r=0.004, rot=(0, 0, 0.25)))
    k.add("Graphite", rb((0.03, 0.06, 0.01), (0.49, -0.88, 0.028), r=0.004, rot=(0, 0, 0.25)))
    drape(k, (0.95, 1.12, 0.84), (-0.52, 0.0, 0.0), seed=4)
    k.export("bunker_dispenser_down")


def bunker_dispenser_coffee():
    """Level 2 add-on on the machine's right side (shares the machine's origin): a hand-built coffee contraption. A
    pair of flat-bar uprights bolted to the machine's two side rails carries an angle-iron bracket shelf; on it a riveted copper boiler (Ø 0.17 m)
    with a pressure gauge, a safety valve and a feed pipe from the machine, a copper delivery pipe arching over to a drip
    head above a glass jug on a hot plate; a mug; the AI's relay box with its pip. Reads from 3-5 m: the copper cylinder
    and its pipes at chest height on the machine's flank."""
    k = bp.Kit()
    xs = XS + RAIL_T                                 # the rails' outer face: everything here bolts on from it
    zsh = 0.99
    for sy in (-0.17, 0.17):
        for z in RAILS:
            mount_plate(k, xs, sy, z)
        k.add("Rust", rb((0.04, 0.04, 0.76), (xs + 0.03, sy, 1.24), r=0.003))                  # the square-tube upright
        k.add("Metal", angle((xs + 0.05, sy, zsh - 0.02), (xs + 0.32, sy, zsh - 0.02), 0.04, flip=-PI / 2))
        k.add("Metal", angle((xs + 0.05, sy, 0.9), (xs + 0.25, sy, zsh - 0.035), 0.03, flip=-PI / 2))
        k.add("Metal", gusset((xs + 0.05, sy, zsh - 0.04), (xs + 0.2, sy, zsh - 0.04), (xs + 0.05, sy, zsh - 0.19)))
    k.add("Galv", rb((0.28, 0.4, 0.006), (xs + 0.19, 0.0, zsh + 0.003), r=0.002))
    top = zsh + 0.006
    # the hot plate and the jug
    jx, jy = xs + 0.17, -0.1
    k.add("Metal", cyl(0.09, 0.035, (jx, jy, top + 0.0175), seg=16, r=0.005))
    k.add("Copper", cyl(0.07, 0.006, (jx, jy, top + 0.036), seg=16, r=0.002))
    k.add("Graphite", cyl(0.012, 0.02, (jx + 0.06, jy - 0.07, top + 0.018), axis="Y", seg=8, r=0.003))
    k.add("Glass", s.lathe([(0.0, 0.0), (0.06, 0.004), (0.068, 0.06), (0.06, 0.13), (0.045, 0.16), (0.048, 0.175), (0.0, 0.176)], seg=16,
                           loc=(jx, jy, top + 0.038)))
    k.add("Composite", cyl(0.05, 0.025, (jx, jy, top + 0.215), seg=16, r=0.008))
    k.add("Graphite", s.tube([(jx - 0.055, jy, top + 0.17), (jx - 0.11, jy, top + 0.15), (jx - 0.1, jy, top + 0.07), (jx - 0.06, jy, top + 0.07)],
                             0.009, res=1, smooth=True, segments_per=3))
    # the boiler
    bx, by = xs + 0.16, 0.1
    k.add("Copper", s.lathe([(0.0, 0.0), (0.082, 0.0), (0.085, 0.012), (0.085, 0.27), (0.07, 0.31), (0.03, 0.33), (0.0, 0.332)], seg=20,
                            loc=(bx, by, top)))
    for zb in (0.03, 0.25):
        k.add("Copper", cyl(0.089, 0.018, (bx, by, top + zb), seg=20, r=0.004))
    k.add("Metal", rivets([(bx + 0.088 * math.cos(a), by + 0.088 * math.sin(a), top + 0.14) for a in [i * PI / 4 for i in range(8)]], 0.006, axis="Z"))
    k.add("Metal", cyl(0.012, 0.05, (bx, by, top + 0.35), seg=8, r=0.003))
    k.add("Metal", cyl(0.02, 0.015, (bx, by, top + 0.375), seg=10, r=0.004))
    gx, gy, gz = bx + 0.115, by - 0.03, top + 0.22          # the gauge on a stub, facing out (+X) past the jug
    k.add("Copper", bp.rod((bx + 0.07, gy, gz), (gx - 0.01, gy, gz), 0.007, 8))
    k.add("Metal", cyl(0.042, 0.024, (gx, gy, gz), axis="X", seg=16, r=0.005))
    k.add("Enamel", cyl(0.036, 0.004, (gx + 0.012, gy, gz), axis="X", seg=16, r=0.001))
    k.add("Glass", cyl(0.035, 0.004, (gx + 0.016, gy, gz), axis="X", seg=16, r=0.001))
    k.add("Dark", rb((0.002, 0.004, 0.03), (gx + 0.0145, gy - 0.006, gz + 0.008), r=0.0, rot=(0.6, 0, 0)))
    # pipes: the feed from the machine, the delivery arch to the drip head, a valve wheel
    fy, fz = 0.08, 1.42                                     # the feed: a flanged union bolted to the machine above the rails' bolts
    k.add("Copper", cyl(0.03, 0.01, (XS + 0.005, fy, fz), axis="X", seg=10, r=0.0))
    k.add("Metal", rivets([(XS + 0.011, fy + 0.02 * math.cos(a), fz + 0.02 * math.sin(a)) for a in (0.5, 2.6, 4.7)], 0.005, axis="X"))
    k.add("Copper", s.tube([(XS + 0.01, fy, fz), (XS + 0.08, fy, fz), (bx, by + 0.04, top + 0.42), (bx, by, top + 0.36)],
                           0.008, res=1, smooth=True, segments_per=4))
    k.add("Copper", s.tube([(bx + 0.03, by, top + 0.31), (bx + 0.06, by - 0.02, top + 0.38), (jx + 0.02, jy + 0.06, top + 0.36),
                            (jx, jy, top + 0.3)], 0.008, res=1, smooth=True, segments_per=4))
    k.add("Copper", cyl(0.018, 0.04, (jx, jy, top + 0.29), seg=10, r=0.004))
    k.add("Metal", cyl(0.025, 0.008, (jx + 0.035, jy + 0.07, top + 0.37), seg=10, r=0.002))
    # a mug, the AI's relay box with its pip and a cable into the machine
    k.add("Enamel", s.lathe([(0.0, 0.0), (0.036, 0.0), (0.04, 0.09), (0.0, 0.091)], seg=12, loc=(xs + 0.28, -0.12, top)))
    k.add("Enamel", s.tube([(xs + 0.316, -0.12, top + 0.07), (xs + 0.345, -0.12, top + 0.05), (xs + 0.316, -0.12, top + 0.02)], 0.006,
                           res=1, smooth=True, segments_per=3))
    # the AI's relay box clamped to the back upright, a cable from it into the grommeted hole, one down to the hot plate
    ry = 0.17
    k.add("Composite", rb((0.06, 0.09, 0.1), (xs + 0.08, ry, 1.33), r=0.015))
    k.add("Metal", rb((0.07, 0.1, 0.012), (xs + 0.08, ry, 1.39), r=0.0))
    pip(k, (xs + 0.111, ry - 0.02, 1.35), 0.006, axis="X")
    hx, hy, hz = HOLE
    run_cable(k, [(xs + 0.07, ry + 0.04, 1.3), (xs + 0.07, hy, 1.27), (hx + 0.06, hy, hz - 0.01), (hx, hy, hz)], 0.005)
    run_cable(k, [(xs + 0.07, ry - 0.04, 1.29), (xs + 0.08, 0.08, 1.15), (xs + 0.07, -0.04, top + 0.06), (jx + 0.06, jy - 0.07, top + 0.018)], 0.004)
    lean(k, shims=False)
    k.export("bunker_dispenser_coffee", snap=0)


def bunker_dispenser_tester():
    """Level 3 add-on on the machine's top (shares the machine's origin): the finder test rig. A plywood board strapped
    down; on it a pre-war analyser (a graphite case with off-white bezel, an amber scope screen, knobs and toggles,
    steel carry handles), a meter box with two big round meters and a stubby whip on the board's back corner, test
    leads from the analyser's jacks down through a grommet in the board, the probes clipped to its edge; the board held
    by bent straps bolted over the header. Reads from 3-5 m: two boxes on top of the machine, the amber scope glow."""
    k = bp.Kit()
    z0 = H
    k.add("Plywood", rb((0.6, 0.5, 0.018), (0.08, 0.0, z0 + 0.009), r=0.004))
    zb = z0 + 0.018
    # the board is held by two bent straps over the header's front edge, bolted through the board and the header
    hy = -(D + 0.012) / 2
    for x in (-0.16, 0.32):
        ya, yb_ = hy - 0.004, -0.25
        k.add("Metal", rb((0.04, yb_ - ya, 0.004), (x, (ya + yb_) / 2, z0 + 0.002), r=0.0))         # over the header
        k.add("Metal", rb((0.04, 0.004, 0.024), (x, yb_ - 0.0015, z0 + 0.012), r=0.0))               # up the board's edge
        k.add("Metal", rb((0.04, 0.004, 0.09), (x, ya - 0.002, z0 - 0.042), r=0.0))                 # down the header's face
        k.add("Metal", rivets([(x, ya - 0.005, z0 - 0.06)], 0.007) + rivets([(x, (ya + yb_) / 2, z0 + 0.006)], 0.007, axis="Z"))
    ax, ay = 0.0, 0.02
    k.add("Graphite", rb((0.36, 0.28, 0.2), (ax, ay, zb + 0.1), r=0.03, seg=2))
    k.add("Composite", rb((0.37, 0.03, 0.21), (ax, ay - 0.13, zb + 0.105), r=0.03, seg=2))
    k.add("Graphite", rb((0.18, 0.012, 0.13), (ax - 0.07, ay - 0.147, zb + 0.11), r=0.012))
    k.add("Screen", rb((0.15, 0.006, 0.1), (ax - 0.07, ay - 0.153, zb + 0.112), r=0.014))
    for kx, kz in ((0.07, 0.15), (0.13, 0.15), (0.07, 0.07), (0.13, 0.07)):
        k.add("Graphite", cyl(0.016, 0.02, (ax + kx, ay - 0.155, zb + kz), axis="Y", seg=10, r=0.004))
    for j in range(3):
        k.add("Metal", bp.rod((ax - 0.13 + j * 0.03, ay - 0.15, zb + 0.03), (ax - 0.13 + j * 0.03, ay - 0.17, zb + 0.04), 0.0025, 6))
    for sx in (-1, 1):
        k.add("Metal", s.tube([(ax + sx * 0.17, ay - 0.08, zb + 0.15), (ax + sx * 0.21, ay - 0.06, zb + 0.15), (ax + sx * 0.21, ay + 0.06, zb + 0.15),
                               (ax + sx * 0.17, ay + 0.08, zb + 0.15)], 0.007, res=1, smooth=False))
    pip(k, (ax + 0.15, ay - 0.15, zb + 0.185), 0.006)
    # the strap over the analyser
    k.add("Fabric", rb((0.05, 0.3, 0.005), (ax + 0.05, ay, zb + 0.202), r=0.001))
    for sy in (-1, 1):
        k.add("Fabric", rb((0.05, 0.005, 0.2), (ax + 0.05, ay + sy * 0.15, zb + 0.1), r=0.001))
    # the meter box at the board's back corner: a graphite steel box on its own feet, two big round meters and a
    # signal bar on its face, a stubby whip antenna on a spring base, bolted to the board
    mx, my, mw, md, mh = 0.3, 0.12, 0.16, 0.16, 0.24
    k.add("Graphite", rb((mw, md, mh), (mx, my, zb + 0.012 + mh / 2), r=0.012))
    for sx in (-1, 1):
        k.add("Metal", rb((0.03, md + 0.02, 0.012), (mx + sx * (mw / 2 - 0.02), my, zb + 0.006), r=0.0))
        k.add("Metal", rivets([(mx + sx * (mw / 2 - 0.02), my + sy * (md / 2 + 0.002), zb + 0.013) for sy in (-1, 1)], 0.006, axis="Z"))
    fy = my - md / 2
    for i, z in enumerate((zb + 0.17, zb + 0.08)):
        k.add("Metal", cyl(0.045, 0.012, (mx - 0.02, fy - 0.005, z), axis="Y", seg=14, r=0.003))
        k.add("Enamel", cyl(0.039, 0.004, (mx - 0.02, fy - 0.012, z), axis="Y", seg=14, r=0.0))
        k.add("Dark", rb((0.003, 0.002, 0.034), (mx - 0.02, fy - 0.0145, z + 0.012), r=0.0, rot=(0, 0.5 - i, 0)))
    k.add("Screen", rb((0.022, 0.004, 0.14), (mx + 0.052, fy - 0.002, zb + 0.13), r=0.002))
    k.add("Metal", cyl(0.014, 0.03, (mx + 0.05, my + 0.03, zb + 0.012 + mh + 0.015), seg=8, r=0.0))
    k.add("Metal", bp.rod((mx + 0.05, my + 0.03, zb + 0.012 + mh + 0.03), (mx + 0.07, my + 0.05, zb + mh + 0.45), 0.004, 5))
    run_cable(k, [(mx - 0.08, my + 0.02, zb + 0.1), (mx - 0.13, my + 0.04, zb + 0.05), (ax + 0.18, ay + 0.05, zb + 0.1)], 0.005)
    # test leads from the jacks down through a grommet in the board into the machine (the finder's sensor run), the
    # probes clipped to the board's edge
    gx, gy = ax + 0.24, -0.17
    k.add("Rubber", cyl(0.028, 0.006, (gx, gy, zb + 0.003), seg=10, r=0.0))
    k.add("Dark", cyl(0.017, 0.008, (gx, gy, zb + 0.004), seg=10, r=0.0))
    for sx, r_ in ((-0.02, 0.004), (0.02, 0.0035)):
        x = ax + 0.1 + sx
        k.add("Rubber", cable([(x, ay - 0.16, zb + 0.03), (x + 0.01, ay - 0.22, zb + 0.02), (gx - 0.05 + sx, gy - 0.02, zb + 0.012),
                               (gx + sx * 0.3, gy, zb - 0.01)], r_))
    for i, px in enumerate((-0.12, -0.06)):
        k.add("Graphite", s.lathe([(0.006, 0.0), (0.008, 0.02), (0.006, 0.07), (0.0015, 0.09), (0.0, 0.1)], seg=8, axis="X",
                                  loc=(px, -0.235, zb + 0.008)))
        k.add("Metal", rb((0.02, 0.03, 0.02), (px + 0.03, -0.245, zb + 0.004), r=0.0))
    lean(k, shims=False)
    k.export("bunker_dispenser_tester", snap=0)


def channel(a, b, w=0.1, flange=0.045, t=0.006, up=(0, 0, 1)):
    """A channel steel bar (a U section: the web and two flanges) from a to b, its open side turned toward `up`."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    L = (b - a).length
    parts = [s.rbox((w - t, t, L), (0, -flange / 2 + t / 2, 0), r=0.0),
             s.rbox((t, flange - t / 2, L), (-w / 2 + t / 2, t / 4, 0), r=0.0),
             s.rbox((t, flange - t / 2, L), (w / 2 - t / 2, t / 4, 0), r=0.0)]
    m = Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
    ly = (m @ Vector((0, 1, 0, 0))).to_3d()
    upv = Vector(up)
    tgt = upv - upv.dot(d) * d
    if tgt.length > 1e-6:
        ang = ly.angle(tgt.normalized())
        if ly.cross(tgt).dot(d) < 0:
            ang = -ang
        m = Matrix.Rotation(ang, 4, d) @ m
    for bm in parts:
        bm.transform(m)
        bm.transform(Matrix.Translation((a + b) / 2))
    return parts


def bunker_dispenser_press():
    """Level 4 add-on beside the machine on its right (shares the machine's origin): a boot lever press welded from
    rusty channel steel — two feet on the floor, two uprights, a top beam, a long lever with a rubber grip pivoting on it,
    a link down to the ram over a cast boot last on its post; a pre-war servo (an off-white motor, a graphite gearbox, an
    amber pip) bolted to the upright drives the lever through a push rod. Plus a sheet-steel chute on a prop from the
    shelf top on the machine's left down into a hopper on the machine's top. Reads from 3-5 m: the tall dark press with
    its raised lever at the machine's right, the chute slanting over to the shelf on its left."""
    pk = bp.Kit()                                   # the press, built with its uprights at y = 0.18, then moved back
    k = pk
    x0, x1 = 0.95, 1.35
    for x in (x0, x1):
        k.add("Rust", channel((x, -0.42, 0.025), (x, 0.2, 0.025), 0.1, 0.05, up=(0, 0, 1)))
        k.add("Rust", channel((x, 0.18, 0.03), (x, 0.18, 1.25 if x == x1 else 1.6), 0.1, 0.05, up=(1 if x == x0 else -1, 0, 0)))
        k.add("Metal", rb((0.12, 0.14, 0.008), (x, 0.18, 0.054), r=0.002))
    k.add("Rust", channel((x0 - 0.05, 0.18, 1.28), (x1 + 0.05, 0.18, 1.28), 0.1, 0.05, up=(0, 1, 0)))
    k.add("Rust", channel((x0 + 0.04, 0.18, 0.7), (x1 - 0.04, 0.18, 0.7), 0.08, 0.04, up=(0, 1, 0)))
    # the worktop over the lower beam, a crate of boot soles at the foot
    lx = (x0 + x1) / 2
    k.add("Metal", rb((0.46, 0.44, 0.012), (lx, -0.02, 0.746), r=0.004))
    for sy in (-0.2, 0.16):
        k.add("Metal", angle((x0 + 0.04, sy, 0.72), (x1 - 0.04, sy, 0.72), 0.035, flip=PI))
    for i in range(3):                              # a stack of boot soles on the worktop's front corner
        k.add("Rubber", rb((0.1, 0.27, 0.022), (lx + 0.15, -0.09, 0.763 + i * 0.022), r=0.008, rot=(0, 0, 0.12 * (i - 1))))
    # the last on its post with a sole on it, the ram above it
    k.add("Metal", bp.rod((lx, 0.18, 0.7), (lx, 0.02, 0.86), 0.02, 10))
    last = s.loft([(0.0, 0.035, 0.05, 2.5), (0.08, 0.045, 0.06, 2.5), (0.17, 0.04, 0.052, 2.5), (0.24, 0.035, 0.045, 2.5), (0.27, 0.0, 0.0)],
                  seg=14, axis="-Y")
    k.add("Metal", s.place(last, (lx, 0.08, 0.9)))
    k.add("Rubber", rb((0.11, 0.29, 0.02), (lx, -0.055, 0.952), r=0.01))
    k.add("Metal", cyl(0.035, 0.06, (lx, 0.03, 0.87), seg=12, r=0.006))
    k.add("Metal", rb((0.13, 0.3, 0.03), (lx, -0.06, 1.07), r=0.006))                            # the ram's plate
    k.add("Galv", bp.rod((lx, -0.06, 1.08), (lx, 0.05, 1.27), 0.018, 10))                         # the ram rod
    k.add("Rust", rb((0.12, 0.14, 0.1), (lx, 0.09, 1.27), r=0.008))                               # its guide on the beam
    # the lever: pivot on a bracket over the beam, rising forward to the grip
    pv = Vector((x0 + 0.05, 0.12, 1.36))
    grip = Vector((x1 + 0.08, 0.0, 1.52))            # short and folded back over the beam: nothing sticks out
    dl = (grip - pv).normalized()
    k.add("Rust", rb((0.05, 0.08, 0.1), (pv.x, pv.y, pv.z - 0.04), r=0.006))
    k.add("Metal", cyl(0.016, 0.1, tuple(pv), axis="Y", seg=10, r=0.003))
    k.add("Rust", channel(tuple(pv), tuple(grip), 0.05, 0.03, up=(0, 0, -1)))
    k.add("Rubber", bp.rod(tuple(grip - dl * 0.05), tuple(grip + dl * 0.12), 0.019, 10))
    k.add("Metal", bp.rod(tuple(pv + (grip - pv) * 0.22), (lx, 0.08, 1.3), 0.01, 8))
    # the pre-war servo on the right upright, its push rod to the lever
    sx, sy, sz = x1 + 0.1, 0.16, 1.0
    k.add("Metal", rb((0.06, 0.18, 0.18), (x1 + 0.05, sy, sz), r=0.003))
    k.add("Graphite", rb((0.1, 0.16, 0.14), (sx + 0.02, sy, sz), r=0.02, seg=2))
    k.add("Composite", s.lathe([(0.0, 0.0), (0.05, 0.004), (0.055, 0.03), (0.055, 0.15), (0.045, 0.17), (0.0, 0.172)], seg=16, axis="-Y",
                               loc=(sx + 0.02, sy - 0.07, sz)))
    pip(k, (sx + 0.02, sy - 0.245, sz + 0.03), 0.006)
    k.add("Galv", bp.rod((sx + 0.02, sy, sz + 0.07), tuple(pv + (grip - pv) * 0.55 + Vector((0, 0, -0.02))), 0.009, 8))
    k = bp.Kit()
    for name, bms in pk.parts.items():
        for b_ in bms:
            b_.transform(Matrix.Translation((0, 0.12, 0)))
        k.add(name, bms)
    pk.parts = {}
    # two tie arms of channel from the press's left upright to the machine's side rails, bolted through end plates
    yt = 0.3
    for z in RAILS:
        mount_plate(k, XS + RAIL_T, yt, z, 0.12, 0.14)
        k.add("Rust", channel((XS + RAIL_T + 0.01, yt, z), (x0 - 0.015, yt, z), 0.1, 0.05, up=(0, -1, 0)))
        k.add("Metal", gusset((x0 - 0.02, yt, z - 0.05), (x0 - 0.18, yt, z - 0.05), (x0 - 0.02, yt, z - 0.2)),
              gusset((XS + RAIL_T + 0.01, yt, z - 0.05), (XS + RAIL_T + 0.13, yt, z - 0.05), (XS + RAIL_T + 0.01, yt, z - 0.07 - 0.0)))
    # the servo's cable along the lower arm into the machine's grommeted hole
    hx, hy, hz = HOLE
    run_cable(k, [(sx + 0.04, sy + 0.2, sz - 0.05), (x1 - 0.05, yt + 0.06, RAILS[0] + 0.03), (x0 - 0.06, yt - 0.035, RAILS[0] + 0.035),
                  (XS + 0.08, yt - 0.04, RAILS[0] + 0.035), (hx + 0.05, hy, hz - 0.05), (hx, hy, hz)], 0.006)
    # the chute: from over the shelf top on the left, down into a hopper on the machine's top
    a, b = Vector((-1.1, 0.12, 2.06)), Vector((-0.32, 0.12, 1.98))
    dv = b - a
    ang = math.atan2(dv.z, dv.x)
    L = dv.length
    cx = (a + b) / 2
    for bm in (s.rbox((L, 0.24, 0.004), (0, 0, 0), r=0.0), s.rbox((L, 0.004, 0.08), (0, -0.12, 0.04), r=0.0), s.rbox((L, 0.004, 0.08), (0, 0.12, 0.04), r=0.0)):
        k.add("Galv", s.place(bm, tuple(cx), (0, -ang, 0)))
    k.add("Metal", rb((0.26, 0.3, 0.006), (-0.3, 0.12, H + 0.003), r=0.0))                        # the hopper's flange
    k.add("Metal", rivets([(-0.3 + sx * 0.11, 0.12 + sy * 0.13, H + 0.007) for sx in (-1, 1) for sy in (-1, 1)], 0.008, axis="Z"))
    k.add("Galv", rb((0.2, 0.26, 0.13), (-0.3, 0.12, H + 0.071), r=0.01, taper=(1.3, 1.15)))      # the hopper
    k.add("Dark", rb((0.16, 0.2, 0.01), (-0.3, 0.12, H + 0.136), r=0.0))
    # the chute's prop: an angle post beside the machine's left side, tied to it by two angle arms bolted to the side
    px, py = -0.64, 0.12
    zc = a.z + (px - a.x) / (b.x - a.x) * (b.z - a.z) - 0.004
    k.add("Metal", angle((px, py, 0.0), (px, py, zc - 0.02), 0.04))
    k.add("Metal", angle((px, py - 0.13, zc - 0.012), (px, py + 0.13, zc - 0.012), 0.03, flip=PI / 2))   # the saddle under the chute
    k.add("Metal", rb((0.07, 0.07, 0.008), (px, py, 0.004), r=0.0))
    for z in (0.3, 1.3):
        k.add("Metal", angle((px - 0.019, py + 0.01, z), (-W / 2 - 0.004, py + 0.01, z), 0.03, flip=PI))
        k.add("Metal", rb((0.006, 0.07, 0.06), (-W / 2 - 0.003, py + 0.01, z), r=0.0))
        k.add("Metal", rivets([(-W / 2 - 0.007, py + 0.01 + sy * 0.022, z) for sy in (-1, 1)], 0.007, axis="-X"))
    k.export("bunker_dispenser_press", snap=0)


def bunker_supply_shelf():
    """The supply room's shelving, put together from what was found: a 1.2 × 0.5 × 1.9 m unit with slotted steel angle
    posts at the front and rusty 40 mm square tube at the back, four galvanised sheet shelves with turned-down lips and
    one of plywood on two timber bearers wired to the posts, a flat steel X behind, a timber plank brace on the left side;
    the whole unit leans back a little on shims under its front feet. Loaded with stock — cardboard boxes, stacks of tins, two
    jerrycans on the bottom, a first-aid case, a coil of rope, folded tarps. Its origin is the floor under its middle;
    front -Y, the wall behind. Reads from 3-5 m: a grey steel frame packed with brown boxes and tins."""
    k = bp.Kit()
    hx, hy = 0.58, 0.23
    for x in (-hx, hx):
        flip = 0.0 if x < 0 else PI / 2
        k.add("Galv", angle((x, -hy, 0.0), (x, -hy, 1.9), 0.04, 0.003, flip=flip))            # front: slotted angle
        k.add("Rust", rb((0.04, 0.04, 1.9), (x, hy, 0.95), r=0.003))                            # back: square tube
        k.add("Metal", rb((0.07, 0.07, 0.006), (x, hy, 0.003), r=0.0))
    for z in (0.1, 0.55, 1.45, 1.88):
        k.add("Galv", rb((1.2, 0.5, 0.004), (0, 0, z), r=0.0))
        for y in (-0.252, 0.252):
            k.add("Galv", rb((1.2, 0.004, 0.04), (0, y, z - 0.018), r=0.0))
    # the plywood shelf on two timber bearers, each wired round the posts at its ends
    k.add("Plywood", rb((1.2, 0.5, 0.018), (0, 0, 1.0 - 0.007), r=0.002))
    for y in (-hy + 0.04, hy - 0.04):
        k.add("Wood", rb((1.22, 0.045, 0.07), (0, y, 1.0 - 0.016 - 0.035), r=0.004))
        for x in (-hx, hx):
            k.add("Metal", rb((0.06, 0.09, 0.012), (x, (y + math.copysign(hy, y)) / 2, 0.95), r=0.0))   # binding wire
    # a timber plank brace across the left side, screwed to both posts
    a_, b_ = Vector((-hx - 0.031, -hy, 0.15)), Vector((-hx - 0.031, hy, 1.75))
    d = b_ - a_
    k.add("Wood", s.place(rb((0.022, 0.09, d.length + 0.1), (0, 0, 0), r=0.003), tuple((a_ + b_) / 2), (-math.atan2(d.y, d.z), 0, 0)))
    k.add("Metal", rivets([(-hx - 0.043, -hy + 0.02, 0.2), (-hx - 0.043, hy - 0.02, 1.7)], 0.008, axis="-X"))
    k.add("Dark", [rb((0.008, 0.004, 0.022), (x + sx * 0.012, -hy - 0.021, 0.08 + j * 0.09), r=0.0)
                   for x, sx in ((-hx, 1), (hx, -1)) for j in range(20) if abs(0.08 + j * 0.09 - 0.96) > 0.06])
    for sgn in (-1, 1):
        k.add("Metal", s.place(s.rbox((2.0, 0.003, 0.03), (0, 0, 0), r=0.0), (0, hy + 0.022 + 0.0015 * (sgn + 1), 0.98), (0, sgn * math.atan2(1.7, 1.12), 0)))
    k.add("Metal", rivets([(0.0, hy + 0.025, 0.98)], 0.01, axis="Y"))
    t = 0.002
    # bottom shelf: two jerrycans, a box
    bp.jerrycan(k, (-0.4, -0.02, 0.1 + t), 0.0)
    bp.jerrycan(k, (-0.18, -0.02, 0.1 + t), 0.08)
    k.add("Box", rb((0.4, 0.38, 0.3), (0.3, 0.0, 0.1 + t + 0.15), r=0.008))
    k.add("Tape", rb((0.41, 0.06, 0.004), (0.3, 0.0, 0.1 + t + 0.3), r=0.001))
    # second shelf: tins in stacks, a first-aid case
    z = 0.55 + t
    for i in range(6):
        for j in range(2):
            for h in range(2 if (i + j) % 3 else 1):
                k.add("Cans", cyl(0.042, 0.11, (-0.5 + i * 0.09, -0.12 + j * 0.1, z + 0.055 + h * 0.112), seg=8, r=0.0))
    k.add("Enamel", rb((0.36, 0.14, 0.24), (0.32, 0.02, z + 0.12), r=0.02, seg=2))
    k.add("Paper", rb((0.06, 0.004, 0.02), (0.32, -0.052, z + 0.14), r=0.0), rb((0.02, 0.003, 0.06), (0.32, -0.052, z + 0.14), r=0.0))
    k.add("Metal", rb((0.1, 0.03, 0.02), (0.32, 0.02, z + 0.25), r=0.008))
    # third shelf: boxes of different sizes
    z = 1.0 + t
    for x, w_, d_, h_ in ((-0.4, 0.34, 0.4, 0.28), (-0.06, 0.3, 0.36, 0.22), (0.25, 0.26, 0.3, 0.32), (0.45, 0.16, 0.3, 0.16)):
        k.add("Box", rb((w_, d_, h_), (x, 0.0, z + h_ / 2), r=0.006))
    k.add("Tape", rb((0.35, 0.05, 0.004), (-0.4, 0.0, z + 0.282), r=0.001))
    # fourth shelf: a rope coil, folded tarps, more tins
    z = 1.45 + t
    ring = [(-0.35 + 0.13 * math.cos(a), 0.13 * math.sin(a), z + 0.025 + 0.012 * (i % 2)) for i, a in enumerate([j * PI / 6 for j in range(13)])]
    k.add("Rope", s.tube(ring, 0.022, res=1, smooth=True, segments_per=2))
    k.add("Canvas", rb((0.4, 0.34, 0.14), (0.12, 0.0, z + 0.07), r=0.04, seg=2))
    k.add("Canvas", rb((0.36, 0.3, 0.1), (0.13, 0.0, z + 0.19), r=0.035, seg=2))
    for i in range(3):
        k.add("Cans", cyl(0.042, 0.11, (0.44, -0.1 + i * 0.1, z + 0.055), seg=8, r=0.0))
    # top: two boxes
    z = 1.88 + t
    k.add("Box", rb((0.5, 0.4, 0.2), (-0.3, 0.0, z + 0.1), r=0.006))
    k.add("Box", rb((0.3, 0.3, 0.14), (0.3, 0.02, z + 0.07), r=0.006))
    # the lean: the unit tips back about its back feet, two wedges under the front ones
    m = Matrix.Translation((0, hy, 0)) @ Matrix.Rotation(-0.01, 4, "X") @ Matrix.Translation((0, -hy, 0))
    for bms in k.parts.values():
        for b in bms:
            b.transform(m)
    lift = 2 * hy * math.sin(0.01)
    for x in (-hx, hx):
        k.add("Wood", rb((0.08, 0.1, lift + 0.002), (x + (0.01 if x < 0 else -0.01), -hy - 0.01, lift / 2), r=0.0))
    k.export("bunker_supply_shelf")


if __name__ == "__main__":
    bp.run([bunker_dispenser_down, bunker_dispenser, bunker_dispenser_coffee, bunker_dispenser_tester, bunker_dispenser_press,
            bunker_supply_shelf])
