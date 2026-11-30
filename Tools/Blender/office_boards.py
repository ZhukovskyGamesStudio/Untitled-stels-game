"""Office fittings modelled as the things they are: the whiteboard on its two-post stand, the desk screen between
back-to-back desks, the coat stand, the compact floor-standing printer and the big copier with its finisher.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/office_boards.py -- Assets/_Game/Art/Models [--only whiteboard,printer]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=whiteboard,partition,coat_rack,printer,copier bakes their own
      maps with them — shapebake.py; copier is in shapebake.PILOT and bakes unless SHAPEBAKE=0)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Object names are material roles: Body, Accent… (a part of another real
material has a name of its own for AssetBuilder.Surfaces.PartSurfaces), Eye (a display's glass: the game puts the
machine's picture on it — ScreenLooks "printer"). None of them opens (no BodyDoor/BodyDrawer parts).

What the game does with them, and the models keep:
  * whiteboard — PropPictures puts the board's writing on every part whose name begins with "Body": Body is the
    writing sheet and nothing else (frame, tray, posts are Accent…).
  * printer, copier — their Eye is a display (ScreenFaces with Lying): the touch screen gets the "printer" picture;
    a glowing bit smaller than 12 mm (the lamp beside it) stays a plain glow.
  * coat_rack — the hooks' cradles stand where coat_stand_bare's are (Tools/Blender/variants_contract.json, holder
    coat_stand_bare: six arms at r 0.196 m, 1.677 m up, three hooks at r 0.11, 1.4136 m), so the game's garments
    (PropVariants) hang on these hooks unchanged. The model is bare: the coats come from the garments.
"""
import math
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402

DEG = math.pi / 180


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor), then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms) for name, bms in parts.items() if bms]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


class Parts(dict):
    """name → list of bmeshes, a list made on first use."""

    def add(self, name, *bms):
        self.setdefault(name, []).extend(bms)


# --------------------------------------------------------------------------- whiteboard

def model_whiteboard():
    """Whiteboard 1.8 x 1.0 on a two-post stand, 2.0 m tall, standing a few cm off the wall (Furnisher: 0.14 m out).
    A magnetic enamelled steel sheet (Body: the writing surface, the game draws its writing on it) in an anodised
    aluminium frame — a rounded 20 mm profile lipping 6 mm over the sheet — with grey plastic corner caps that hide
    the mitres; a galvanised steel back. Under it the full-width aluminium marker tray with grey end caps and three
    markers (red, blue, black caps) and a felt eraser in it. The board is bolted on two anthracite steel posts of
    40 x 30 tube with plastic top caps, each on a flat steel foot.
    What reads at 3–5 m: the white field in its bright thin frame, the dark corner caps, the shadow line of the tray
    with the coloured caps in it, the two dark posts carrying it down to the floor."""
    p = Parts()
    W, H, Z0 = 1.8, 1.0, 0.965                          # the frame's outside, its bottom
    zc = Z0 + H / 2
    fw = 0.02                                           # the frame profile's face width
    # writing sheet: 4 mm, its face at y -0.010; under the frame's lip all round
    p.add("Body", s.rbox((W - 0.022, 0.004, H - 0.022), (0, -0.008, zc), r=0.0015, seg=1))
    # the back: galvanised steel tray 14 mm deep behind the sheet (2 mm into it)
    p.add("AccentBack", s.rbox((W - 0.012, 0.016, H - 0.012), (0, 0.0035, zc), r=0.003, seg=1))
    # the frame: four rounded bars (y -0.017 … +0.009), ending under the corner caps
    frame = []
    for sz in (-1, 1):
        frame.append(s.rbox((W - 0.05, 0.026, fw), (0, -0.004, zc + sz * (H / 2 - fw / 2)), r=0.007, seg=2))
    for sx in (-1, 1):
        frame.append(s.rbox((fw, 0.026, H - 0.05), (sx * (W / 2 - fw / 2), -0.004, zc), r=0.007, seg=2))
    p.add("AccentFrame", *frame)
    # corner caps (moulded grey plastic, rounded outside corner, 2 mm proud of the frame all round)
    caps = [s.rbox((0.046, 0.03, 0.046), (sx * (W / 2 - 0.021), -0.004, zc + sz * (H / 2 - 0.021)), r=0.012, seg=2)
            for sx in (-1, 1) for sz in (-1, 1)]
    # the marker tray: an aluminium extrusion along the bottom — a back plate screwed to the frame, a floor 6 cm deep
    # and a front lip — with grey end caps
    tw, tz = 1.6, Z0 - 0.002                            # its length, the floor's top
    tray = [s.rbox((tw, 0.006, 0.05), (0, -0.019, tz + 0.012), r=0.002, seg=1),                     # back plate (into the frame)
            s.rbox((tw, 0.058, 0.006), (0, -0.045, tz - 0.003), r=0.002, seg=1),                    # floor
            s.rbox((tw, 0.006, 0.026), (0, -0.0715, tz + 0.007), r=0.0025, seg=1)]                  # front lip
    p.add("AccentFrame", *tray)
    caps += [s.rbox((0.014, 0.064, 0.056), (sx * (tw / 2 + 0.005), -0.0445, tz + 0.012), r=0.004, seg=2) for sx in (-1, 1)]
    # posts: anthracite 40 x 30 steel tube behind the board (2 mm into its back), feet and top caps
    posts, feet = [], []
    for sx in (-1, 1):
        x = sx * 0.72
        posts.append(s.rbox((0.04, 0.03, 1.975), (x, 0.0255, 0.0125 + 1.975 / 2), r=0.006, seg=2))
        feet.append(s.rbox((0.08, 0.155, 0.02), (x, 0.0, 0.01), r=0.006, seg=2))                  # flat steel foot
        caps.append(s.rbox((0.044, 0.034, 0.012), (x, 0.0255, 1.99), r=0.004, seg=2))               # top cap (into the post)
    # two stiffener channels across the back (galvanised, into the back tray)
    p.add("AccentBack", *[s.rbox((W - 0.1, 0.012, 0.05), (0, 0.016, z), r=0.003, seg=1) for z in (Z0 + 0.22, Z0 + H - 0.22)])
    p.add("AccentPost", *posts, *feet)
    p.add("AccentCap", *caps)
    # in the tray: three markers lying along it (white barrels, coloured caps) and an eraser
    mz = tz + 0.0085
    for k, (x, ink) in enumerate(((-0.52, "AccentInkRed"), (-0.37, "AccentInkBlue"), (0.42, "AccentInkBlack"))):
        y = -0.052 + 0.012 * (k % 2)
        p.add("AccentMarker", s.rcyl(0.0085, 0.105, (x, y, mz), axis="X", seg=10, r=0.003, bevel_seg=1))
        p.add(ink, s.rcyl(0.0095, 0.04, (x + 0.07, y, mz), axis="X", seg=10, r=0.003, bevel_seg=1))
    p.add("AccentEraser", s.rbox((0.13, 0.05, 0.03), (0.14, -0.046, tz + 0.015), r=0.008, seg=2, rot=(0, 0, 4 * DEG)))
    # baked: bolts through the posts into the board, the frame's screws under the caps
    det = shapebake.rivets([(sx * 0.72, 0.0405, z) for sx in (-1, 1) for z in (Z0 + 0.12, Z0 + H - 0.12)], "Y", r=0.006, h=0.0015)
    det += shapebake.rivets([(0, -0.0221, tz + 0.025), (-0.6, -0.0221, tz + 0.025), (0.6, -0.0221, tz + 0.025)], "-Y", r=0.004, h=0.001)
    shapebake.detail("whiteboard", det, waves=0.0002, wavy=("AccentBack",))
    return export("whiteboard", p)


# --------------------------------------------------------------------------- partition

def model_partition():
    """Desk screen 1.62 x 0.06 x 1.25 standing between back-to-back desks: an anodised aluminium frame — two oval
    uprights, a rounded top rail, a transom at the desks' top (0.92) and a bottom rail — holding two fabric-covered
    acoustic panel above the desks (30 mm, soft puffed edges where the cloth wraps the board) and a pale melamine board
    below them (AccentLower), on dark levelling feet.
    What reads at 3–5 m: the fabric field above the desks with its bright thin frame, the transom line where the desks
    meet it, the frame's ends standing past the panels, the dark feet."""
    p = Parts()
    X = 0.79                                            # the uprights' middles (outside 0.81: the footprint)
    up_w, up_d = 0.04, 0.05
    frame = [s.rbox((up_w, up_d, 1.215), (sx * X, 0, 0.0275 + 1.215 / 2), r=0.012, seg=3) for sx in (-1, 1)]
    # top rail: a half-round cap over the panels' top, its ends into the uprights
    frame.append(s.rbox((2 * X, 0.044, 0.036), (0, 0, 1.229), r=0.016, seg=3))
    frame.append(s.rbox((2 * X, 0.036, 0.026), (0, 0, 0.918), r=0.008, seg=2))                       # transom at the desks' top
    frame.append(s.rbox((2 * X, 0.036, 0.03), (0, 0, 0.07), r=0.008, seg=2))                         # bottom rail
    p.add("AccentFrame", *frame)
    # the fabric panels between them: 30 mm board in cloth, puffed edges, 3 mm into the rails and the uprights
    pw = 2 * X - up_w + 0.006
    p.add("Body", s.rbox((pw, 0.03, 1.214 - 0.928), (0, 0, (0.928 + 1.214) / 2), r=0.009, seg=3))
    # below the desks' top a melamine board (what is hidden behind the desks needs no cloth), flat and crisp-edged
    p.add("AccentLower", s.rbox((pw, 0.022, 0.908 - 0.082), (0, 0, (0.082 + 0.908) / 2), r=0.002, seg=1))
    # levelling feet under the uprights (dark plastic, a threaded glide), 2 mm into them
    p.add("AccentGlide", *[s.rbox((0.046, 0.056, 0.03), (sx * X, 0, 0.015), r=0.006, seg=2) for sx in (-1, 1)])
    # baked: the frame's connector screws on the uprights' faces, the end caps of the rails
    det = []
    for sx in (-1, 1):
        for z in (0.07, 0.918, 1.229):
            det += shapebake.rivets([(sx * X, -0.0247, z)], "-Y", r=0.0035, h=0.0009)
            det += shapebake.rivets([(sx * X, 0.0247, z)], "Y", r=0.0035, h=0.0009)
    shapebake.detail("partition", det, waves=0.0006, wavy=("Body",))
    return export("partition", p)


# --------------------------------------------------------------------------- coat stand

def catmull(ctrl, per=6):
    """Points along a Catmull-Rom spline through ctrl (per samples between two control points; variants.catmull)."""
    pts = [Vector(c) for c in ctrl]
    ext = [pts[0] + (pts[0] - pts[1])] + pts + [pts[-1] + (pts[-1] - pts[-2])]
    out = []
    for i in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[i - 1], ext[i], ext[i + 1], ext[i + 2]
        for k in range(per):
            t = k / per
            out.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                              + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    out.append(pts[-1])
    return out


def hook_path(prof, ang, cradle_r, cradle_z, rad):
    """A hook's rod from the pole out and down to its cradle and up to its tip, in the plane at angle ang; the profile
    (r, z) is shifted so that the top of the rod at its lowest point is at (cradle_r, cradle_z) — the contract's hook
    point. Returns (points along the rod, its tip, the cradle found)."""
    def along(dr, dz):
        d = Vector((math.cos(ang), math.sin(ang), 0))
        ctrl = [d * (r + dr) + Vector((0, 0, z + dz)) for r, z in prof]
        fine = catmull(ctrl, 24)
        low = min(fine[len(fine) // 4:], key=lambda q: q.z)
        return ctrl, low + Vector((0, 0, rad))
    dr, dz = 0.0, 0.0
    for _ in range(6):                                  # (shifting the profile moves the low point with it)
        _, cradle = along(dr, dz)
        dr += cradle_r - Vector((cradle.x, cradle.y, 0)).length
        dz += cradle_z - cradle.z
    ctrl, cradle = along(dr, dz)
    return catmull(ctrl, 2), ctrl[-1], cradle


def torus(R, r, z, n=32, m=6):
    """A closed ring of round rod (radius r) at radius R, height z."""
    import bmesh
    bm = bmesh.new()
    rings = []
    for i in range(n):
        a = 2 * math.pi * i / n
        d = Vector((math.cos(a), math.sin(a), 0))
        rings.append([bm.verts.new(d * (R + r * math.cos(2 * math.pi * j / m)) + Vector((0, 0, z + r * math.sin(2 * math.pi * j / m))))
                      for j in range(m)])
    for i in range(n):
        a, b = rings[i], rings[(i + 1) % n]
        for j in range(m):
            bm.faces.new((a[j], b[j], b[(j + 1) % m], a[(j + 1) % m]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def knob(r, c, seg=10):
    """A wooden ball tip: a lathed sphere of a few rings (cheaper than a UV sphere, as round at its size)."""
    prof = [(r * math.sin(a * math.pi / 6), -r * math.cos(a * math.pi / 6)) for a in range(7)]
    return s.lathe([(max(0.0, x), z) for x, z in prof], seg=seg, loc=tuple(c))


def model_coat_rack():
    """Office coat stand 1.83 m: a cast-iron base 0.44 across, domed and stepped (black powder coat) on a rubber ring;
    a 50 mm black steel tube for a pole; an umbrella ring on three spokes at 0.5 m; at the top a hub with six bent
    18 mm rod arms curving out and down to their cradles and up to beech ball tips, lower down a collar with three
    short hooks; a beech ball on top. The hooks' cradles are coat_stand_bare's (the garments' contract).
    What reads at 3–5 m: the thin dark upright on its heavy round foot, the crown of arms with pale wooden tips, the
    umbrella ring halfway down; with the game's coats on it, the arms under them."""
    p = Parts()
    p.add("AccentBase", s.lathe([(0.0, 0.006), (0.214, 0.006), (0.22, 0.011), (0.22, 0.03), (0.21, 0.04), (0.16, 0.05),
                                 (0.09, 0.062), (0.055, 0.07), (0.045, 0.08), (0.042, 0.095), (0.0, 0.095)], seg=28))
    p.add("AccentFoot", s.lathe([(0.0, 0.0), (0.205, 0.0), (0.208, 0.004), (0.205, 0.008), (0.0, 0.008)], seg=28))
    body = [s.rcyl(0.025, 1.72, (0, 0, 0.06 + 0.86), seg=16, r=0.002, bevel_seg=1)]                 # the pole 0.06 … 1.78
    body.append(s.rcyl(0.036, 0.06, (0, 0, 1.737), seg=20, r=0.007, bevel_seg=2))                    # top hub
    body.append(s.rcyl(0.033, 0.045, (0, 0, 1.427), seg=20, r=0.006, bevel_seg=2))                  # lower collar
    body.append(s.rcyl(0.032, 0.035, (0, 0, 0.5), seg=20, r=0.005, bevel_seg=2))                     # umbrella collar
    wood = [s.ball(0.038, (0, 0, 1.8), seg=14, scale=(1, 1, 0.9))]                                  # top ball (into the hub)
    rad = 0.009
    upper = [(0.025, 1.748), (0.08, 1.74), (0.15, 1.705), (0.2, 1.672), (0.222, 1.69), (0.228, 1.722)]
    lower = [(0.025, 1.432), (0.06, 1.425), (0.1, 1.41), (0.122, 1.418), (0.128, 1.44)]
    for prof, count, phase, cr, cz, tip_r in ((upper, 6, 0.0, 0.196, 1.677, 0.019), (lower, 3, 30.0, 0.11, 1.4136, 0.016)):
        for k in range(count):
            ang = (phase + 360.0 * k / count) * DEG
            path, tip, cradle = hook_path(prof, ang, cr, cz, rad)
            body.append(s.tube([tuple(q) for q in path], rad, res=1, smooth=False))
            d = Vector((math.cos(ang), math.sin(ang), 0))
            wood.append(knob(tip_r, tip + d * 0.002 + Vector((0, 0, tip_r * 0.55))))
            print(f"HOOK coat_rack r {Vector((cradle.x, cradle.y, 0)).length:.4f} z {cradle.z:.4f} (want {cr}, {cz})")
    # the umbrella ring: a 10 mm rod ring at r 0.16 on three spokes from its collar
    ring = [torus(0.16, 0.0055, 0.5)]
    for k in range(3):
        a = (90 + 120 * k) * DEG
        ring.append(s.tube([(0.02 * math.cos(a), 0.02 * math.sin(a), 0.5), (0.162 * math.cos(a), 0.162 * math.sin(a), 0.5)],
                           0.0045, res=1, smooth=False))
    body += ring
    p.add("Body", *body)
    p.add("AccentWood", *wood)
    det = shapebake.rivets([(0.0, -0.0306, 1.737)], "-Y", r=0.004, h=0.001)                        # the hub's grub screw
    shapebake.detail("coat_rack", det, waves=0.0)
    return export("coat_rack", p)


# --------------------------------------------------------------------------- printer and copier (one language)

class Mfp:
    """A floor-standing multifunction copier, part by part: off-white ABS shell (Body), dark grey plastic (AccentDark:
    reveals behind the fronts, grips, the document feeder, the panel's housing, the inside of the output bay),
    copies (AccentPaper), the plinth (AccentKick), the touch screen (Eye)."""

    def __init__(self):
        self.p = Parts()
        self.det = []

    def stack(self, x0, x1, yf, y1, z0, fronts, grip_w=0.2):
        """A carcass x0..x1 from its front yf back to y1, z0 up to the last front's top, fronts (za, zb) on a dark
        reveal: 18 mm slabs with 4 mm dark gaps, each with a dark finger grip along its top edge."""
        z1 = fronts[-1][1]
        cx, w = (x0 + x1) / 2, x1 - x0
        self.p.add("Body", s.rbox((w, y1 - yf, z1 - z0), (cx, (yf + y1) / 2, (z0 + z1) / 2), r=0.012, seg=2, vertical_only=True))
        self.p.add("AccentDark", s.rbox((w - 0.006, 0.006, z1 - z0 - 0.004), (cx, yf - 0.001, (z0 + z1) / 2), r=0.001, seg=1))
        for za, zb in fronts:
            self.p.add("Body", s.rbox((w - 0.004, 0.02, zb - za - 0.004), (cx, yf - 0.013, (za + zb) / 2), r=0.006, seg=2))
            tall = zb - za > 0.15
            if tall:      # a cover: its grip is a dark recess down its side
                self.p.add("AccentDark", s.rbox((0.022, 0.006, 0.09), (x0 + 0.04, yf - 0.0225, zb - 0.06), r=0.002, seg=1))
            else:         # a paper cassette: the grip under its top edge, the paper gauge beside it
                self.p.add("AccentDark", s.rbox((grip_w, 0.007, 0.018), (cx, yf - 0.0225, zb - 0.022), r=0.003, seg=1))
                self.det.append(shapebake.plate((0.03, 0.012), (x1 - 0.055, yf - 0.023, zb - 0.022), axis="-Y", r=0.002, proud=0.0009))
        return z1

    def bay(self, x0, x1, yf, y1, z0, z1, col_x, copies=(0.21, 0.297)):
        """The open output bay under the scanner: a column at col_x..x1 carries the scanner, a back wall; inside dark,
        with a stack of copies lying in its tray."""
        cx = (col_x + x1) / 2
        back = 0.14
        self.p.add("Body", s.rbox((x1 - x0, back, z1 - z0 + 0.01), ((x0 + x1) / 2, y1 - back / 2, (z0 + z1) / 2), r=0.01, seg=2, vertical_only=True))
        cy1 = y1 - back + 0.02                                  # (the column ends 2 cm into the back wall: no seam on the back)
        self.p.add("Body", s.rbox((x1 - col_x, cy1 - yf, z1 - z0 + 0.01), (cx, (yf + cy1) / 2, (z0 + z1) / 2), r=0.01, seg=2, vertical_only=True))
        # the dark lining: on the back wall's face, the column's inner face, the tray
        self.p.add("AccentDark", s.rbox((col_x - x0 - 0.008, 0.006, z1 - z0 - 0.004), ((x0 + col_x) / 2, y1 - back - 0.001, (z0 + z1) / 2), r=0.001, seg=1))
        self.p.add("AccentDark", s.rbox((0.006, y1 - yf - back - 0.01, z1 - z0 - 0.004), (col_x - 0.001, (yf + y1 - back) / 2, (z0 + z1) / 2), r=0.001, seg=1))
        tray_y0, tray_y1 = yf + 0.02, y1 - back + 0.003
        self.p.add("AccentDark", s.rbox((col_x - x0 - 0.02, tray_y1 - tray_y0, 0.012), ((x0 + col_x) / 2, (tray_y0 + tray_y1) / 2, z0 + 0.004),
                                        r=0.003, seg=1))
        # copies, landscape, a little skewed, sunk 1 mm in the tray
        pw, pd = copies[1], copies[0]
        self.p.add("AccentPaper", s.rbox((pw, pd, 0.014), ((x0 + col_x) / 2 + 0.01, (tray_y0 + tray_y1) / 2 + 0.01, z0 + 0.016),
                                         r=0.002, seg=1, rot=(0, 0, 3 * DEG)))

    def scanner(self, x0, x1, yf, y1, z0, z1):
        """The scanner block: a shell with its parting line; the platen under the feeder."""
        bm = s.rbox((x1 - x0, y1 - yf, z1 - z0), ((x0 + x1) / 2, (yf + y1) / 2, (z0 + z1) / 2), r=0.014, seg=2)
        s.groove(bm, "Z", z0 + 0.03, 0.006, 0.0025)
        self.p.add("Body", bm)

    def feeder(self, x0, x1, yf, y1, z0, hump_w=0.15):
        """The document feeder (dark grey): a lid on the platen, the feed mechanism's rounded hump at the left end, the
        input tray sloping up to the right with its paper guides and a few sheets on it, the exit slot under the tray."""
        cx = (x0 + x1) / 2
        lid_h = 0.034
        self.p.add("AccentDark", s.rbox((x1 - x0, y1 - yf, lid_h), (cx, (yf + y1) / 2, z0 + lid_h / 2 - 0.002), r=0.01, seg=2))
        self.p.add("AccentDark", s.rbox((hump_w, y1 - yf - 0.02, 0.1), (x0 + hump_w / 2, (yf + y1) / 2 + 0.005, z0 + 0.048), r=0.035, seg=3))
        # the input tray: a slab from the hump's top rising gently to the right (its left end into the hump)
        t0, t1 = x0 + hump_w - 0.02, x1 - 0.02
        tz = z0 + 0.07
        tray = s.rbox((t1 - t0, y1 - yf - 0.08, 0.012), ((t0 + t1) / 2, (yf + y1) / 2 + 0.01, tz), r=0.004, seg=1, rot=(0, -4 * DEG, 0))
        self.p.add("AccentDark", tray)
        # its legs down onto the lid (hidden under it, the tray floats otherwise)
        self.p.add("AccentDark", s.rbox((0.02, y1 - yf - 0.12, tz - z0 - 0.01), (t1 - 0.04, (yf + y1) / 2 + 0.01, (tz + z0) / 2 + 0.006), r=0.004, seg=1))
        for sy in (-1, 1):   # paper guides
            self.p.add("AccentDark", s.rbox((0.09, 0.01, 0.025), (t0 + 0.1, (yf + y1) / 2 + 0.01 + sy * 0.15, tz + 0.012), r=0.003, seg=1))
        self.p.add("AccentPaper", s.rbox((min(0.21, t1 - t0 - 0.05), 0.297, 0.006), (t0 + 0.12, (yf + y1) / 2 + 0.01, tz + 0.009),
                                         r=0.0015, seg=1, rot=(0, -4 * DEG, 0)))
        return tz + 0.02

    def panel(self, x, y, z, w, h, tilt=28):
        """The operation panel on its neck: a dark housing tilted up to whoever stands in front, the touch screen (Eye)
        set in it, a small lamp beside it (under 12 mm: stays a plain glow), a start button."""
        rot = (tilt * DEG, 0, 0)
        n = Vector((0, -math.sin(tilt * DEG), math.cos(tilt * DEG)))
        up = Vector((0, math.cos(tilt * DEG), math.sin(tilt * DEG)))           # along the panel, towards the back
        c = Vector((x, y, z))
        self.p.add("AccentDark", s.rbox((w, h, 0.03), tuple(c), r=0.01, seg=2, rot=rot))
        self.p.add("AccentDark", s.rbox((w * 0.5, 0.1, 0.07), (x, y + 0.06, z - 0.03), r=0.012, seg=2))   # neck into the shell
        sw, sh = w * 0.66, h * 0.74
        sc = c + n * 0.015 + Vector((-(w - sw) / 2 + 0.012, 0, 0))
        self.p.add("Eye", s.rbox((sw, sh, 0.004), tuple(sc), r=0.0008, seg=1, rot=rot))
        bx = x + w / 2 - (w - sw) / 2 + 0.002
        self.p.add("Eye", s.rbox((0.011, 0.009, 0.007), tuple(Vector((bx, 0, 0)) + Vector((0, c.y, c.z)) + n * 0.015 + up * 0.03), r=0, rot=rot))
        self.p.add("AccentButton", s.rcyl(0.012, 0.008, tuple(Vector((bx, 0, 0)) + Vector((0, c.y, c.z)) + n * 0.016 - up * 0.02),
                                          seg=14, r=0.002, bevel_seg=1, rot=rot))

    def plinth(self, x0, x1, yf, y1, z1=0.06):
        """The dark skirt the machine stands on, 3 cm in from its faces (casters behind it)."""
        self.p.add("AccentKick", s.rbox((x1 - x0 - 0.06, y1 - yf - 0.06, z1 + 0.004), ((x0 + x1) / 2, (yf + y1) / 2, (z1 + 0.004) / 2),
                                        r=0.004, seg=1))

    def vents(self, x, y0, y1, z0, z1, axis):
        """Baked: louvre slots on a side."""
        n = int((z1 - z0) / 0.012)
        self.det += [shapebake.plate((y1 - y0, 0.004), (x, (y0 + y1) / 2, z0 + k * 0.012), axis=axis, r=0.0015, proud=0.0009)
                     for k in range(n)]


def model_printer():
    """The office corner's printer: a compact A4 multifunction printer 0.5 x 0.48 x 0.5 on its own stand cabinet
    (Furnisher's Printer, 0.6 x 0.6 with room for the panel in front; 1.1 m tall as before). The stand: a grey
    melamine carcass 0.56 x 0.52 x 0.6, open at the front with a shelf, on four castors; reams of copy paper on the
    shelf, a box of paper below; its back split at the shelf, framed by two proud rails, a cable cut-out at the top.
    The machine on it: one paper cassette with its dark grip, the front cover over it,
    the open output bay under the scanner (dark inside, copies in it), the scanner with its parting line, the dark
    document feeder on top (hump, sloping input tray, guides, a few sheets), the tilted panel with its touch screen
    (Eye) on the front right. A rear access door with a latch recess on the right side, a louvre grille on the left.
    What reads at 3-5 m: a pale machine sitting on a darker open cabinet - the cabinet's dark mouth with white reams
    in it, the machine's dark bay and feeder, the panel sticking out with its lit screen. (The copier is the big
    floor machine with five fronts and a finisher.)"""
    m = Mfp()
    # --- the stand: open melamine carcass on castors
    S0, S1, SF, SB, ZS0, ZS1 = -0.28, 0.28, -0.25, 0.27, 0.06, 0.6
    stand = s.cupboard(S0, S1, SF, SB, ZS0, ZS1, t=0.02, shelves=(0.33,), r=0.004)
    # its back (what the room sees when the stand is out from the wall): the panel split into a lower and an upper
    # board at the shelf, a frame round them (the carcass edges proud 4 mm), the cable cut-out at the top
    back = stand[4]
    s.groove(back, "Z", 0.33, 0.008, 0.003)
    m.p.add("AccentStand", *stand)
    m.p.add("AccentStand", *[s.rbox((S1 - S0 - 0.03, 0.008, 0.03), (0.0, SB - 0.003, z), r=0.003, seg=1)
                             for z in (ZS0 + 0.045, ZS1 - 0.045)])         # the back's top and bottom rails, proud
    m.p.add("AccentDark", s.rbox((0.14, 0.006, 0.04), (0.0, SB - 0.001, ZS1 - 0.1), r=0.018, seg=2))   # cable cut-out
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 0.23, sy * 0.2
            m.p.add("AccentKick", s.rbox((0.03, 0.03, 0.03), (x, y, ZS0 - 0.012), r=0.004, seg=1),            # castor fork (into the bottom)
                    s.rcyl(0.025, 0.022, (x, y + 0.012, 0.025), axis="X", seg=12, r=0.004, bevel_seg=1))       # its wheel
    # reams on the shelf (wrapped, white), a box of paper on the bottom
    for x, n in ((-0.12, 3), (0.12, 2)):
        for j in range(n):
            m.p.add("AccentPaper", s.rbox((0.21, 0.297, 0.05), (x + 0.004 * (j % 2), -0.02 + 0.006 * j, 0.338 + 0.009 + 0.0485 * j + 0.025),
                                          r=0.004, seg=1, rot=(0, 0, (1.5 - 2.5 * j) * DEG)))
    m.p.add("AccentBox", s.rbox((0.43, 0.29, 0.21), (0.0, 0.0, ZS0 + 0.018 + 0.105), r=0.006, seg=1, rot=(0, 0, 2 * DEG)))
    # --- the machine on it (2 mm into the stand's top)
    X0, X1, YF, Y1 = -0.25, 0.25, -0.22, 0.26
    z = m.stack(X0, X1, YF, Y1, ZS1 - 0.002, [(0.605, 0.715), (0.715, 0.87)], grip_w=0.18)
    m.bay(X0, X1, YF, Y1, z, 0.93, col_x=0.12)
    m.scanner(X0, X1, YF - 0.005, Y1, 0.925, 1.0)
    m.feeder(X0 + 0.01, X1 - 0.01, YF + 0.005, Y1 - 0.01, 0.998, hump_w=0.13)
    m.panel(0.12, YF - 0.075, 0.99, 0.22, 0.13)
    # the rear access door on the right side (its panel proud over a dark reveal, a latch recess), louvres left
    m.p.add("AccentDark", s.rbox((0.006, 0.3, 0.2), (X1 + 0.001, 0.05, 0.75), r=0.002, seg=1))
    m.p.add("Body", s.rbox((0.01, 0.292, 0.192), (X1 + 0.004, 0.05, 0.75), r=0.004, seg=2))
    m.p.add("AccentDark", s.rbox((0.006, 0.07, 0.016), (X1 + 0.009, -0.05, 0.82), r=0.003, seg=1))
    m.p.add("Body", *s.grille((X0 - 0.003, 0.04, 0.74), 0.2, 0.14, n=5, bar=0.01, proud=0.008, axis="-X"))
    m.det.append(shapebake.plate((0.08, 0.016), (-0.14, YF - 0.0235, 0.84), axis="-Y", r=0.003, proud=0.0009))   # maker's badge
    shapebake.detail("printer", m.det, waves=0.0002, wavy=("Body",))
    return export("printer", m.p)


def model_copier():
    """Office multifunction copier with its finisher 0.95 x 0.62 x 1.13 (the copy room's big machine). The main unit:
    a dark plinth, four paper cassettes and the toner cover with their dark gaps and grips, the open output bay under
    the scanner (dark inside, copies in it), the scanner, the big dark document feeder, the wide tilted touch panel at
    the front right. The finisher tower on its left: a front door with its grip, two output trays sticking out of
    its side with copies on them, the stapler's slot; its covers split by parting lines, louvres and a latch recess on
    its back. Louvres on the right side; on the back a service panel, the fuser's exhaust grille, the power
    inlet and two hand-hold recesses.
    What reads at 3–5 m: the two pale blocks (machine and tower) with the dark bay, feeder and tray slots between them,
    the stack of cassettes, the lit screen on the panel."""
    m = Mfp()
    X0, X1, YF, Y1 = -0.15, 0.465, -0.245, 0.3
    m.plinth(X0, X1, YF, Y1)
    z = m.stack(X0, X1, YF, Y1, 0.058, [(0.06, 0.2), (0.2, 0.34), (0.34, 0.48), (0.48, 0.62), (0.62, 0.765)], grip_w=0.24)
    m.bay(X0, X1, YF, Y1, z, 0.925, col_x=0.32)
    m.scanner(X0, X1, YF - 0.005, Y1, 0.92, 1.02)
    m.feeder(X0 + 0.01, X1 - 0.01, YF + 0.005, Y1 - 0.01, 1.018, hump_w=0.17)
    m.panel(0.3, YF - 0.03, 1.0, 0.3, 0.12, tilt=35)
    # the finisher tower on the left (2 mm into the main unit's side), its plinth, door and output trays
    F0, F1 = -0.42, -0.148
    m.p.add("AccentKick", s.rbox((F1 - F0 - 0.05, 0.5, 0.064), ((F0 + F1) / 2, 0.01, 0.032), r=0.004, seg=1))
    tower = s.rbox((F1 - F0, 0.54, 0.96), ((F0 + F1) / 2, 0.02, 0.06 + 0.48), r=0.018, seg=2)
    s.groove(tower, "Z", 0.9, 0.006, 0.0025)
    s.groove(tower, "Z", 0.3, 0.006, 0.0025)              # the lower cover's parting line
    s.groove(tower, "Y", 0.245, 0.006, 0.0025)            # the side split into the main cover and a rear strip
    m.p.add("Body", tower)
    # the tower's back: baked louvres high up, a dark latch recess under them
    m.det += [shapebake.plate((0.16, 0.004), ((F0 + F1) / 2, 0.29, 0.72 + k * 0.012), axis="Y", r=0.0015, proud=0.0009)
              for k in range(9)]
    m.p.add("AccentDark", s.rbox((0.07, 0.006, 0.016), ((F0 + F1) / 2, 0.29 + 0.001, 0.58), r=0.003, seg=1))
    m.vents(F0 - 0.0002, -0.2, 0.12, 0.12, 0.27, "-X")                  # baked louvres low on its outer side
    fy = 0.02 - 0.27                                      # its front face
    m.p.add("AccentDark", s.rbox((F1 - F0 - 0.04, 0.004, 0.66), ((F0 + F1) / 2, fy - 0.001, 0.46), r=0.001, seg=1))
    m.p.add("Body", s.rbox((F1 - F0 - 0.044, 0.016, 0.656), ((F0 + F1) / 2, fy - 0.007, 0.46), r=0.006, seg=2))   # its door
    m.p.add("AccentDark", s.rbox((0.02, 0.006, 0.1), (F1 - 0.05, fy - 0.0155, 0.66), r=0.002, seg=1))           # door grip
    for zt in (0.58, 0.84):
        # the exit slot (dark), the tray rising outward from it, copies on it
        m.p.add("AccentDark", s.rbox((0.006, 0.38, 0.03), (F0 - 0.001, 0.03, zt + 0.02), r=0.002, seg=1))
        m.p.add("AccentDark", s.rbox((0.07, 0.36, 0.02), (F0 - 0.022, 0.03, zt), r=0.005, seg=1, rot=(0, 14 * DEG, 0)))
        m.p.add("AccentDark", s.rbox((0.014, 0.32, 0.06), (F0 - 0.052, 0.03, zt + 0.02), r=0.004, seg=1))      # its end stop
        m.p.add("AccentPaper", s.rbox((0.05, 0.297, 0.01), (F0 - 0.02, 0.03, zt + 0.01), r=0.0015, seg=1, rot=(0, 14 * DEG, 0)))
    m.p.add("Body", *s.grille((X1 + 0.003, 0.02, 0.55), 0.26, 0.18, n=6, bar=0.01, proud=0.008, axis="X"))
    m.p.add("AccentDark", s.rbox((0.006, 0.3, 0.2), (X1 + 0.001, 0.02, 0.24), r=0.002, seg=1))           # access panel lower right
    m.p.add("Body", s.rbox((0.01, 0.292, 0.192), (X1 + 0.004, 0.02, 0.24), r=0.004, seg=2))
    # the back: a service panel over a dark reveal, its screws baked; over it the fuser's exhaust grille on the bay's
    # back wall, beside it the power inlet and the network ports in a dark well, two hand-hold recesses up the sides
    m.p.add("AccentDark", s.rbox((0.4, 0.006, 0.5), ((X0 + X1) / 2, Y1 + 0.001, 0.45), r=0.002, seg=1))
    m.p.add("Body", s.rbox((0.392, 0.01, 0.492), ((X0 + X1) / 2, Y1 + 0.004, 0.45), r=0.004, seg=2))
    m.p.add("Body", *s.grille(((X0 + X1) / 2, Y1 + 0.003, 0.85), 0.34, 0.1, n=5, bar=0.01, proud=0.008, axis="Y"))
    m.p.add("AccentDark", s.rbox((0.07, 0.006, 0.1), (X1 - 0.055, Y1 + 0.001, 0.3), r=0.004, seg=1))
    m.p.add("AccentDark", s.rbox((0.05, 0.007, 0.03), (X1 - 0.055, Y1 + 0.0015, 0.3), r=0.003, seg=1))
    for x in (X0 + 0.03, X1 - 0.03):
        m.p.add("AccentDark", s.rbox((0.022, 0.006, 0.12), (x, Y1 + 0.001, 0.62), r=0.003, seg=1))
    m.det += shapebake.rivets([((X0 + X1) / 2 + dx, Y1 + 0.0092, z) for dx in (-0.18, 0.18) for z in (0.23, 0.67)], "Y", r=0.004, h=0.001)
    m.det.append(shapebake.plate((0.1, 0.02), (0.0, YF - 0.0235, 0.74), axis="-Y", r=0.003, proud=0.0009))
    shapebake.detail("copier", m.det, waves=0.0002, wavy=("Body",))
    return export("copier", m.p)


MODELS = {
    "whiteboard": model_whiteboard,
    "partition": model_partition,
    "coat_rack": model_coat_rack,
    "printer": model_printer,
    "copier": model_copier,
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
