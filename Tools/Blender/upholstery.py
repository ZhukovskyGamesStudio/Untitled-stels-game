"""Upholstered seating modelled as the things it is, not as stacked boxes: a lounge armchair and a reception sofa.
An upholsterer's piece is a timber frame padded with foam and wrapped in cloth: nothing on it is flat. What reads as
upholstery from across a room is the softness of its forms — seat cushions that crown up in the middle and sag a
little where people sit, the boxing of a cushion puffing out between its two welts, the piping cord in the seams
(a thin line that catches the lamp and casts a hairline of shadow), the rounded front edge of the seat, a raked
inside back, and the frame lifted off the floor on tapered wooden legs (a band of shadow under the whole piece).
Stitching (the French seam along each arm's top, the topstitch round the outside back) is smaller than 3 cm: it is
baked into the maps (shapebake.detail), not modelled.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/upholstery.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=armchair,sofa bakes their own maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot: symmetric for both, so the mirrored X does not matter). Object names are material roles:
Body (the cover cloth over frame and cushions), AccentPiping (the welt cord in the seams, a cloth of its own colour),
AccentLeg (the wooden legs).
"""
import math
import os
import sys

import bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402

WELT = 0.006         # the piping cord's radius (a 12 mm welt: thinner read as a drawn outline, not a cord)
BASE = 0.14          # the frame's underside: the legs lift it 14 cm (a band of shadow under the piece)
SEAT = (0.30, 0.465) # a seat cushion's bottom and top (16.5 cm of foam over a low deck)
WELT_SIDES = 5       # (smooth-shaded: a five-sided cord reads round at any distance the game shows it)


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor), then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms, sharp_angle=80.0 if name == "AccentPiping" else 35.0) for name, bms in parts.items()]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


# --------------------------------------------------------------------------- soft forms

class Soft:
    """A padded block: a rounded box whose faces are pushed out (or in) like foam under cloth. Built at the origin,
    deformed, then sheared, rotated and moved; the same deformation is applied to its welts, so the cords lie in its
    seams whatever it is made to do.
      size, r     the block and the radius of its rolled edges (the welt runs along the middle of each roll)
      puff        {"+z": metres, "-y": …}: how far the middle of that face stands out (a crown); the roll stays put —
                  where the puffed face meets the roll is the seam, so the welt sits in a slight valley, as on a cushion
      sag         (amount, x, y, sx, sy): a dip in the top where people sit (local coordinates, a gaussian)
      shear       how far the top of the front (-Y) face leans back, metres (a raked inside back): front moves, rear stays
      cuts        grid lines across each axis (the crown needs points to bend)
      seg         segments of each roll (2: the welt lies along the roll's middle row of points)"""

    def __init__(self, size, loc, r, puff=None, sag=None, shear=0.0, rot=(0.0, 0.0, 0.0), cuts=(4, 4, 2), seg=2):
        self.h = Vector(size) / 2
        self.r = min(r, 0.49 * min(size))
        self.puff = puff or {}
        self.sag = sag
        self.shear = shear
        self.rot = rot
        self.loc = Vector(loc)
        bm = s.rbox(size, (0, 0, 0), r=self.r, seg=seg)
        for axis in range(3):
            flat = self.h[axis] - self.r
            for k in range(1, cuts[axis] + 1):
                co, no = Vector((0, 0, 0)), Vector((0, 0, 0))
                co[axis] = -flat + 2 * flat * k / (cuts[axis] + 1)
                no[axis] = 1.0
                bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
        for v in bm.verts:
            v.co = self.at(v.co)
        bm.normal_update()
        self.bm = bm

    def at(self, p):
        """Where a point of the undeformed block (local) ends up in the world."""
        p = Vector(p)
        h, r = self.h, self.r
        c = [min(1.0, abs(p[k]) / max(1e-6, h[k] - r)) for k in range(3)]
        d = Vector((0, 0, 0))
        for key, amount in self.puff.items():
            sign, k = (1 if key[0] == "+" else -1), "xyz".index(key[1])
            if sign * p[k] <= 0:
                continue
            i, j = [a for a in range(3) if a != k]
            d[k] += sign * amount * (1 - c[i] ** 2) * (1 - c[j] ** 2)   # (0 on the rolls and every other face)
        if self.sag and p.z > 0:
            amount, sx, sy, wx, wy = self.sag
            flat = (1 - c[0] ** 2) * (1 - c[1] ** 2)
            d.z -= amount * flat * math.exp(-((p.x - sx) / wx) ** 2 - ((p.y - sy) / wy) ** 2)
        q = p + d
        if self.shear:
            q.y += self.shear * (p.z + h.z) / (2 * h.z) * (h.y - p.y) / (2 * h.y)
        q.rotate(_euler(self.rot))
        return q + self.loc

    def welt(self, face, inset=0.0):
        """The piping cord round one face ("-y", "+z"…): along the middle of the rolled edges that frame it. inset > 0
        draws the same loop that far inside the face instead (a stitch line), lying on the face."""
        sign, k = (1 if face[0] == "+" else -1), "xyz".index(face[1])
        i, j = [a for a in range(3) if a != k]
        h, r = self.h, self.r
        rho = (r + WELT * 0.35) * math.sqrt(0.5)
        if inset:
            pts = _rounded_rect(h[i] - inset, h[j] - inset, max(0.01, r - inset * 0.5), corner_pts=4, step=0.012)
            depth = h[k]
        else:
            pts = _rounded_rect(h[i] - r + rho, h[j] - r + rho, rho, corner_pts=2, step=10.0)   # (the rolls do not move: straight runs need no points)
            depth = h[k] - r + rho
        out = []
        for a, b in pts:
            p = Vector((0, 0, 0))
            p[i], p[j], p[k] = a, b, sign * depth
            out.append(self.at(p))
        normal = Vector((0, 0, 0))
        normal[k] = sign
        normal.rotate(_euler(self.rot))
        return out, normal


def _euler(rot):
    from mathutils import Euler
    return Euler(rot, "XYZ")


def _rounded_rect(a, b, rc, corner_pts=3, step=0.25):
    """A closed loop round a rectangle of half-sides a, b with corners of radius rc, counter-clockwise; straight runs
    cut every `step` metres."""
    pts = []
    corners = ((a - rc, b - rc, 0.0), (-a + rc, b - rc, 0.5), (-a + rc, -b + rc, 1.0), (a - rc, -b + rc, 1.5))
    for n, (cx, cy, start) in enumerate(corners):
        for m in range(corner_pts + 1):
            th = (start + 0.5 * m / corner_pts) * math.pi
            pts.append((cx + rc * math.cos(th), cy + rc * math.sin(th)))
        nx, ny, _ = corners[(n + 1) % 4]
        nxt = (nx + rc * math.cos((start + 0.5) * math.pi), ny + rc * math.sin((start + 0.5) * math.pi))
        end = pts[-1]
        length = math.hypot(nxt[0] - end[0], nxt[1] - end[1])
        runs = max(1, int(length / step))
        for q in range(1, runs):
            t = q / runs
            pts.append((end[0] + (nxt[0] - end[0]) * t, end[1] + (nxt[1] - end[1]) * t))
    return pts


def cord(loop, radius=WELT, sides=WELT_SIDES):
    """A closed tube through the points (a piping cord): rings across the loop's direction, no caps (a torus)."""
    pts, normal = loop
    bm = bmesh.new()
    rings = []
    n = len(pts)
    for i, p in enumerate(pts):
        t = (pts[(i + 1) % n] - pts[i - 1]).normalized()
        o = t.cross(normal).normalized()
        up = o.cross(t).normalized()
        rings.append([bm.verts.new(p + radius * (math.cos(a) * o + math.sin(a) * up))
                      for a in (2 * math.pi * q / sides for q in range(sides))])
    for i in range(n):
        lo, hi = rings[i], rings[(i + 1) % n]
        for q in range(sides):
            bm.faces.new((lo[q], lo[(q + 1) % sides], hi[(q + 1) % sides], hi[q]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def stitches(target, path, look, spacing=0.009, length=0.0055, width=0.0013, proud=0.0009, closed=False):
    """Dashes of thread along a path on a part's surface (only for the bake): each point is cast onto `target` (a
    bmesh) along `look`, and a small block is laid there along the path."""
    tree = BVHTree.FromBMesh(target)
    pts = list(path) + ([path[0]] if closed else [])
    out = []
    for a, b in zip(pts, pts[1:]):
        seg_len = (b - a).length
        if seg_len < 1e-6:
            continue
        t = (b - a) / seg_len
        for q in range(max(1, int(seg_len / spacing))):
            p = a + t * (q * spacing + spacing / 2)
            hit, nrm, _, _ = tree.ray_cast(p - look * 0.08, look, 0.2)
            if hit is None:
                continue
            side = nrm.cross(t).normalized()
            along = side.cross(nrm).normalized()
            m = Matrix((along, side, nrm)).transposed()
            dash = bmesh.new()
            bmesh.ops.create_cube(dash, size=1.0)
            bmesh.ops.scale(dash, vec=Vector((length, width, proud * 2)), verts=dash.verts)
            for v in dash.verts:
                v.co = m @ v.co + hit
            out.append(dash)
    return out


def leg(x, y, top, height=0.15):
    """A tapered turned leg from the floor to `top` (1 cm into the frame): 28 mm under the frame, 19 mm at the floor,
    a small chamfer at the foot."""
    return s.rcyl(0.019, height, (x, y, top - height / 2), axis="Z", seg=12, r=0.003, bevel_seg=1, radius2=0.028)


# --------------------------------------------------------------------------- the pieces

def frame(hx, hy, arm_w, back_top, back_seat_y, rake, parts, details, back_cuts=(6, 2, 5)):
    """The upholstered frame of a seat (into parts["Body"], its welts into parts["AccentPiping"]):
      two track arms the full depth (a front panel framed by a welt, the outside puffed, a crowned top with a French
      seam), the outside back between them (its rear panel framed by a welt and topstitched), its inside face raked
      by `rake` (front face y at seat height = back_seat_y), and the deck under the seat cushions with a rolled front
      rail. Returns the back's Soft (the inside back)."""
    body, welts = parts["Body"], parts["AccentPiping"]
    base, arm_top = BASE, 0.625
    for sx in (-1, 1):
        w = arm_w - 0.012 - 0.004
        arm = Soft((w, 2 * hy - 0.012, arm_top - base), (sx * (hx - 0.012 - w / 2), 0.0, (base + arm_top) / 2), r=0.045,
                   puff={"+z": 0.012, "-y": 0.006, "+y": 0.004, ("+x" if sx > 0 else "-x"): 0.012, ("-x" if sx > 0 else "+x"): 0.006},
                   cuts=(1, 6, 4), seg=3)   # (the arm's roll is the biggest curve on the piece: three segments)
        welts.append(cord(arm.welt("-y")))
        # the French seam along the arm's top: two rows of stitches either side of the seam's middle
        xc = sx * (hx - 0.012 - w / 2)
        for dx in (-0.006, 0.006):
            path = [Vector((xc + dx, -hy + 0.06 + k * (2 * hy - 0.12) / 12, 1.0)) for k in range(13)]
            details += stitches(arm.bm, path, Vector((0, 0, -1)))
        body.append(arm.bm)
    inner = hx - arm_w
    # the back: from the frame's bottom to back_top, the rear 12 mm in from the arms' rear, between the arms (3 cm into
    # each); its front face leans back by `rake` (radians from vertical) through back_seat_y at seat height
    rear = hy - 0.018
    height = back_top - base
    slope = math.tan(rake)
    seat_z = 0.40
    front_bottom = back_seat_y - (seat_z - base) * slope
    shear = height * slope
    depth = rear - front_bottom
    back = Soft((2 * inner + 0.06, depth, height), (0.0, (rear + front_bottom) / 2, base + height / 2), r=0.05,
                puff={"+z": 0.01, "+y": 0.012, "-y": 0.032}, shear=shear, cuts=back_cuts)
    welts.append(cord(back.welt("+y")))
    welts.append(cord(back.welt("-y")))
    # topstitch round the outside back's panel, 3 cm inside its welt
    loop, _ = back.welt("+y", inset=0.045)
    details += stitches(back.bm, loop, Vector((0, -1, 0)), closed=True)
    body.append(back.bm)
    # the deck: under the seat cushions, 2 cm into each arm and into the back; its front rail rolled
    deck_front = -hy + 0.03          # (1.5 cm behind the cushion's bull-nose: the rail stays in its shadow)
    deck = Soft((2 * inner + 0.04, back_seat_y - deck_front + 0.02, SEAT[0] + 0.005 - base), (0.0, (back_seat_y + 0.02 + deck_front) / 2, (base + SEAT[0] + 0.005) / 2),
                r=0.04, puff={"-y": 0.006}, cuts=(4, 1, 1))
    body.append(deck.bm)
    return back


def seat_cushion(x0, x1, y0, y1, sag, parts, cuts=(5, 5, 1)):
    """A loose boxed seat cushion from x0 to x1 (3 mm into its neighbours), front y0, back y1, on the deck: 13 cm of
    foam, the top crowned 2 cm, the front boxing puffed into a bull-nose over the deck, a dip where people sit, a welt round
    the top and the bottom."""
    z0, z1 = SEAT
    w, d = x1 - x0, y1 - y0
    c = Soft((w, d, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), r=0.035,
             puff={"+z": 0.02, "-y": 0.018, "+x": 0.006, "-x": 0.006},
             sag=(sag, 0.0, -d * 0.12, w * 0.3, d * 0.3), cuts=cuts)
    parts["AccentPiping"] += [cord(c.welt("+z")), cord(c.welt("-z"))]
    parts["Body"].append(c.bm)


def back_cushion(x0, x1, back, z0, height, thick, parts, cuts=(3, 1, 3)):
    """A loose back cushion leaning on the raked inside back: its rear 6 mm into the back's front, its bottom on the
    seat cushion; the front panel pillowed 4.5 cm and framed by a welt, the top a little crowned."""
    rake = math.atan2(back.shear, 2 * back.h.z)
    w = x1 - x0
    # the back's front face at height z (undeformed by its puff): y = front_bottom + (z - bottom) * slope
    slope = math.tan(rake)
    bottom = back.loc.z - back.h.z
    front_bottom = back.loc.y - back.h.y
    # the cushion's rear-bottom edge (local (·, +h, -h)) goes to the back's front at z0, 6 mm in
    c0 = Soft((w, thick, height), (0, 0, 0), r=0.06, puff={"-y": 0.045, "+z": 0.012, "+x": 0.008, "-x": 0.008}, rot=(-rake, 0, 0), cuts=cuts)
    corner = c0.at(Vector((0, thick / 2, -height / 2)))
    target = Vector(((x0 + x1) / 2, front_bottom + (z0 - bottom) * slope + 0.006, z0))
    c0.bm.free()
    c = Soft((w, thick, height), target - corner, r=0.06, puff={"-y": 0.045, "+z": 0.012, "+x": 0.008, "-x": 0.008}, rot=(-rake, 0, 0), cuts=cuts)
    parts["AccentPiping"].append(cord(c.welt("-y")))
    parts["Body"].append(c.bm)


def model_armchair():
    """Lounge / reception armchair 0.88 x 0.76 x 0.84 (the footprint as before: Furnisher knows it): a tight-back club
    chair — track arms the full depth with welted front panels and a French seam along the top, a raked, pillowed
    inside back (no loose back cushion: the depth is short), one loose crowned seat cushion with a welt round its top
    and bottom and a sag where people sit, on a deck with a rolled front rail, the frame lifted 14 cm on four tapered
    oak legs. What reads: the crown and sag of the seat, the welt lines, the soft roll of the arms, the shadow under it."""
    hx, hy, arm_w = 0.44, 0.38, 0.15
    parts = {"Body": [], "AccentPiping": [], "AccentLeg": []}
    details = []
    back = frame(hx, hy, arm_w, 0.845, 0.17, math.radians(12), parts, details)
    inner = hx - arm_w
    seat_cushion(-inner - 0.003, inner + 0.003, -hy + 0.018, 0.185, 0.012, parts)
    parts["AccentLeg"] = [leg(sx * (hx - 0.07), sy * (hy - 0.07), BASE + 0.01) for sx in (-1, 1) for sy in (-1, 1)]
    shapebake.detail("armchair", details, waves=0.0008, wavy=("Body",))
    return export("armchair", parts)


def model_sofa():
    """Reception sofa 2.2 x 0.86 x 0.86 (the footprint as before: Furnisher knows it): three seats — track arms the
    full depth with welted front panels and a French seam along the top, a raked outside back welted round its rear
    panel, three loose crowned seat cushions (welts top and bottom, each sat in a little differently) and three loose
    back cushions pillowed forward and leaning on the raked back, on a deck with a rolled front rail, lifted 14 cm on
    six tapered oak legs (the middle pair set back under the frame). What reads: the three seats, the welt lines, the
    pillowed backs, the soft roll of the arms, the band of shadow under it."""
    hx, hy, arm_w = 1.1, 0.43, 0.17
    parts = {"Body": [], "AccentPiping": [], "AccentLeg": []}
    details = []
    back = frame(hx, hy, arm_w, 0.86, 0.21, math.radians(12), parts, details, back_cuts=(5, 1, 3))   # (the cushions hide its front)
    inner = hx - arm_w
    n = 3
    pitch = 2 * inner / n
    for k, sag in enumerate((0.010, 0.014, 0.008)):
        x0, x1 = -inner + k * pitch, -inner + (k + 1) * pitch
        seat_cushion(x0 - 0.003, x1 + 0.003, -hy + 0.018, 0.225, sag, parts, cuts=(3, 4, 1))
        back_cushion(x0 + 0.002, x1 - 0.002, back, 0.45, 0.34, 0.15, parts)
    parts["AccentLeg"] = ([leg(sx * (hx - 0.075), sy * (hy - 0.075), BASE + 0.01) for sx in (-1, 1) for sy in (-1, 1)]
                          + [leg(0.0, sy * (hy - 0.12), BASE + 0.01) for sy in (-1, 1)])
    shapebake.detail("sofa", details, waves=0.0008, wavy=("Body",))
    return export("sofa", parts)


MODELS = {
    "armchair": model_armchair,
    "sofa": model_sofa,
}


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = None
    if "--only" in args:
        only = set(args[args.index("--only") + 1].split(","))
    s.clear_scene()
    for name, fn in MODELS.items():
        if only is None or name in only:
            fn()
    print("DONE")
