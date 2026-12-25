"""The containers' look-alikes (Level/Furnishing/PropLooks.cs): whole furniture that stands where a cupboard, a desk or a
cart of drawers could stand and has nothing to open — a table without a pedestal, an open rack, a shelf trolley, a wash basin
on its foot. They make rooms differ from one another without making them look broken or offering one more empty drawer.

    blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/plain_furniture.py -- <root> [name,name]

<root> = Assets/_Game/Art/Models (or a scratch folder): reads the game's Props, writes <root>/Props/Looks/<name>_plain<k>.fbx.

The rules: the kind's own footprint and the height of its top (the furnisher places the kind and does not know which model
stands there); what is on top of the kind's own model stays (the monitor, the sterilizer, the sink); no door, drawer or lid,
open on the side a player comes from, so one look says there is nothing to search; empty: a stand-in on a shelf reads as loot.
Parts kept from the kind's model keep their names (and materials and maps); new ones are named by their material
(LooksBuilder.NewParts): Frame*, Chrome, Steel, White, Board, Oak, Castor, Bin, Bag, Linen, Tower.
"""
import math
import os
import sys
from collections import defaultdict

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import shapes as S  # noqa: E402
import broken_furniture as F  # noqa: E402
import meshfix  # noqa: E402


class Plain(F.Wreck):
    """The kind's model with its boxes taken away, and what is built in their place."""

    def __init__(self, name, k):
        super().__init__(name, k)
        self.new = defaultdict(list)

    # ------------------------------------------------------------------ what stays of the kind's own model

    def clear(self, *but):
        """Only these parts of the kind's model stay (by the start of the name)."""
        self.remove([o for o in self.objs() if not (but and o.name.startswith(but) and not F.MOVES.search(o.name))])

    def cut(self, name, test):
        """Out of this part go the loose pieces whose box (lo, hi) passes the test."""
        for o in [o for o in self.objs() if o.name == name]:
            def work(bm):
                for p in F.islands(bm):
                    lo = Vector(min(v.co[k] for v in p) for k in range(3))
                    hi = Vector(max(v.co[k] for v in p) for k in range(3))
                    if test(lo, hi):
                        bmesh.ops.delete(bm, geom=p, context="VERTS")
            F.edit(o, work)
            if not o.data.vertices:
                self.remove([o])

    # ------------------------------------------------------------------ what is built

    def box(self, part, x0, x1, y0, y1, z0, z1, r=0.003, seg=1, rot=None):
        b = S.rbox((x1 - x0, y1 - y0, z1 - z0), (0, 0, 0), r=r, seg=seg)
        c = Matrix.Translation(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
        b.transform(c @ rot if rot else c)
        self.new[part].append(b)
        return b

    def bar(self, part, p, q, w=0.03, d=None, r=0.003):
        """A square tube from p to q (w across, d deep)."""
        p, q = Vector(p), Vector(q)
        b = S.rbox((w, d or w, (q - p).length), (0, 0, 0), r=r, seg=1)
        way = (q - p).normalized()
        turn = Matrix.Identity(4) if abs(way.z) > 0.999 else way.to_track_quat("Z", "Y").to_matrix().to_4x4()
        b.transform(Matrix.Translation((p + q) / 2) @ turn)
        self.new[part].append(b)

    def rod(self, part, p, q, r=0.006, seg=8):
        """A round bar or tube from p to q."""
        p, q = Vector(p), Vector(q)
        b = bmesh.new()
        bmesh.ops.create_cone(b, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=(q - p).length)
        b.transform(Matrix.Translation((p + q) / 2) @ (q - p).normalized().to_track_quat("Z", "Y").to_matrix().to_4x4())
        self.new[part].append(b)

    def tube(self, part, points, r=0.0125, smooth=False, res=2):
        self.new[part].append(S.tube([Vector(p) for p in points], r, res=res, smooth=smooth))

    def tray(self, part, x0, x1, y0, y1, z, lip=0.03, up=False):
        """A folded steel shelf: the sheet at height z, its edges turned down (or up: a tray's rim)."""
        t = 0.004
        self.box(part, x0, x1, y0, y1, z - t, z, r=0.001)
        a, b = (z - t, z + lip) if up else (z - lip, z)
        e = 0.0007  # (no two faces of the folded sheet in one plane)
        for u0, u1, w0, w1, q in ((x0 - e, x1 + e, y0 - e, y0 + t, e), (x0 - e, x1 + e, y1 - t, y1 + e, e), (x0 - 2 * e, x0 + t, y0 + e, y1 - e, 2 * e), (x1 - t, x1 + 2 * e, y0 + e, y1 - e, 2 * e)):
            self.box(part, u0, u1, w0, w1, a - q, b - q, r=0.001)
        if up:  # (the rim's bead: a hand does not meet a sharp edge)
            for p, q in (((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))):
                self.rod(part, (*p, b), (*q, b), r=0.004, seg=6)

    def slats(self, part, x0, x1, y0, y1, z, n, gap=0.018, thick=0.018, along="x", tilt=0.0):
        """A shelf of slats with gaps between them, on two bearers."""
        if along == "x":
            w = (y1 - y0 - gap * (n - 1)) / n
            for i in range(n):
                y = y0 + i * (w + gap)
                lift = math.tan(math.radians(tilt)) * (y - y0)
                self.box(part, x0, x1, y, y + w, z - thick + lift, z + lift, r=0.004)
        else:
            w = (x1 - x0 - gap * (n - 1)) / n
            for i in range(n):
                x = x0 + i * (w + gap)
                self.box(part, x, x + w, y0, y1, z - thick, z, r=0.004)

    def wire(self, part, x0, x1, y0, y1, z, step=0.05):
        """A wire shelf: a double rim with a zigzag between, wires across."""
        for zz in (z - 0.004, z - 0.034):
            for p, q in (((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))):
                self.rod(part, (*p, zz), (*q, zz), r=0.0045, seg=6)
        n = max(2, round((x1 - x0) / step))
        for i in range(1, n):
            x = x0 + (x1 - x0) * i / n
            self.rod(part, (x, y0, z), (x, y1, z), r=0.0028, seg=5)
        for f in (0.33, 0.67):
            self.rod(part, (x0, y0 + (y1 - y0) * f, z - 0.006), (x1, y0 + (y1 - y0) * f, z - 0.006), r=0.0035, seg=5)
        m = max(4, round((x1 - x0) / 0.075))
        for y in (y0, y1):
            for i in range(m):
                a, b = x0 + (x1 - x0) * i / m, x0 + (x1 - x0) * (i + 1) / m
                self.rod(part, (a, y, z - (0.005 if i % 2 else 0.033)), (b, y, z - (0.033 if i % 2 else 0.005)), r=0.0025, seg=5)

    def angle(self, part, sx, x, y0, y1, w, z0, z1):
        """The two slotted-angle posts of one side of a rack: an L each, its corner outwards."""
        t = 0.004
        for y, s in ((y0, 1), (y1, -1)):
            a, b = sorted((sx * x, sx * (x - w)))
            self.box(part, a, b, *sorted((y, y + s * t)), z0, z1, r=0.001)
            a, b = sorted((sx * (x - 0.0006), sx * (x - 0.0006 - t)))
            self.box(part, a, b, *sorted((y + s * (t - 0.001), y + s * w)), z0 + 0.0006, z1 - 0.0006, r=0.001)

    def castor(self, x, y, h=0.1, brake=False):
        r = h * 0.42
        w = S.rcyl(r, 0.024, (x, y + 0.012, r), axis="X", seg=16, r=0.004, bevel_seg=1)
        self.new["Castor"].append(w)
        self.box("Steel", x - 0.021, x - 0.016, y - 0.012, y + 0.03, r, h - 0.006, r=0.001)
        self.box("Steel", x + 0.016, x + 0.021, y - 0.012, y + 0.03, r, h - 0.006, r=0.001)
        self.box("Steel", x - 0.022, x + 0.022, y - 0.02, y + 0.03, h - 0.012, h, r=0.002)
        if brake:
            self.box("Castor", x - 0.012, x + 0.012, y - 0.045, y - 0.015, r + 0.012, r + 0.022, r=0.002)

    def feet(self, xs, ys, r=0.016, h=0.02):
        for x in xs:
            for y in ys:
                self.new["Castor"].append(S.rcyl(r, h, (x, y, h / 2), seg=12, r=0.003, bevel_seg=1))

    def cross(self, part, x0, x1, y, z0, z1, w=0.022):
        """Two flat bars crossed behind an open frame, a washer where they meet."""
        for i, (a, b) in enumerate((((x0, z0), (x1, z1)), ((x0, z1), (x1, z0)))):
            p, q = Vector((a[0], y + i * 0.004, a[1])), Vector((b[0], y + i * 0.004, b[1]))
            self.bar(part, p, q, w=w, d=0.003, r=0.0008)
        self.new[part].append(S.rcyl(0.014, 0.012, ((x0 + x1) / 2, y + 0.002, (z0 + z1) / 2), axis="Y", seg=10, r=0.002, bevel_seg=1))

    def tower(self, x, y0, y1):
        """A desktop computer on the floor: part of the desk (it is not in the catalogue of things to take)."""
        w, h = 0.19, 0.42
        self.box("Tower", x - w / 2, x + w / 2, y0, y1, 0.012, h, r=0.006, seg=2)
        for i in range(9):
            self.box("Tower", x - w * 0.36, x + w * 0.36, y0 - 0.0025, y0 + 0.004, 0.06 + i * 0.018, 0.067 + i * 0.018, r=0.001)
        self.box("Steel", x - w * 0.36, x + w * 0.36, y0 - 0.0015, y0 + 0.004, 0.345, 0.349, r=0.0005)
        self.new["Steel"].append(S.rcyl(0.009, 0.006, (x + w * 0.27, y0 - 0.001, 0.385), axis="Y", seg=12, r=0.0015, bevel_seg=1))
        self.feet((x - w * 0.36, x + w * 0.36), (y0 + 0.05, y1 - 0.05), r=0.013, h=0.014)

    # ------------------------------------------------------------------ out

    def export(self, root):
        for name, bms in self.new.items():
            S.part(name, bms)
        self.remove([o for o in self.objs() if not o.data.vertices])
        meshfix.fix_objects([o for o in self.objs() if o.name in self.new], floor=self.lo.z < 0.05)
        lo, hi = F.bounds(self.objs())
        for k in (0, 1):
            if lo[k] < self.lo[k] - 0.012 or hi[k] > self.hi[k] + 0.012:  # (a bolt's head may stand out)
                print(f"Error: {self.name}_plain{self.k} is out of its footprint: {[round(v, 3) for v in (*lo, *hi)]} of {[round(v, 3) for v in (*self.lo, *self.hi)]}")
                sys.exit(1)
        path = os.path.join(root, "Props", "Looks", f"{self.name}_plain{self.k}.fbx")
        S.export_fbx(path, self.objs())
        tris = sum(len(p.vertices) - 2 for o in self.objs() for p in o.data.polygons)
        print(f"LOOK {self.name}_plain{self.k} tris {tris} z {lo.z:.2f}..{hi.z:.2f} (own z {self.lo.z:.2f}..{self.hi.z:.2f})")


# --------------------------------------------------------------------------- tables

def desk(w, k):
    if k == 1:    # the same table with no pedestal under it: the computer on the floor instead
        w.remove(w.named("BodyPedestal", "AccentKick") + [o for n in list(w.panels) for o in w.moving(n)])
        w.box("Frame", 0.27, 0.72, 0.08, 0.13, 0.85, 0.89)
        w.tray("Frame", -0.45, 0.45, 0.15, 0.28, 0.76, lip=0.04, up=True)
        for x in (-0.4, 0.4):
            w.box("Frame", x - 0.012, x + 0.012, 0.15, 0.154, 0.76, 0.89, r=0.001)
        w.tower(0.55, -0.16, 0.27)
        return
    # a desk that stands up: two telescopic columns on long feet, the drive's box under the top
    w.clear("Body", "AccentEdge", "AccentMonitor", "AccentGrommet", "Eye", "AccentCable")
    w.remove(w.named("BodyPedestal"))
    for x in (-0.56, 0.56):
        w.box("Frame", x - 0.04, x + 0.04, -0.33, 0.37, 0.014, 0.05, r=0.012, seg=2)
        w.box("Frame", x - 0.045, x + 0.045, -0.02, 0.06, 0.045, 0.5, r=0.006, seg=2)
        w.box("Steel", x - 0.037, x + 0.037, -0.013, 0.053, 0.49, 0.86, r=0.005)
        w.box("Frame", x - 0.035, x + 0.035, -0.3, 0.32, 0.865, 0.892, r=0.004)
        w.feet((x,), (-0.29, 0.33), r=0.022, h=0.016)
    w.box("Frame", -0.56, 0.56, -0.02, 0.06, 0.845, 0.888, r=0.004)
    w.box("Tower", -0.22, 0.12, 0.09, 0.2, 0.85, 0.89, r=0.005, seg=2)
    w.box("Tower", 0.44, 0.58, -0.39, -0.33, 0.868, 0.89, r=0.004)
    for i in range(4):
        w.box("Steel", 0.455 + i * 0.03, 0.475 + i * 0.03, -0.3925, -0.388, 0.873, 0.885, r=0.001)
    w.tube("Tower", [(-0.2, 0.15, 0.86), (-0.3, 0.2, 0.7), (-0.32, 0.24, 0.3), (-0.4, 0.3, 0.02)], r=0.012, smooth=True)


def doctor_desk(w, k):
    w.remove([o for n in list(w.panels) for o in w.moving(n)])
    w.cut("BodyCase", lambda lo, hi: lo.x < -0.2 and hi.x < 0)
    w.cut("AccentKick", lambda lo, hi: hi.x - lo.x > 0.2)
    w.box("Board", -0.62, -0.19, 0.262, 0.278, 0.28, 0.72)
    w.tower(-0.47, -0.14, 0.25)
    w.box("Board", 0.36, 0.62, -0.2, 0.26, 0.4, 0.418)          # a little shelf by the knees for papers
    w.box("Board", 0.345, 0.361, -0.2, 0.26, 0.4, 0.72)


def executive_desk(w, k):
    """A writing table: the same top, leather and lamp on tapered legs with a moulded apron."""
    w.clear("Body", "Trim", "AccentLamp", "AccentShade", "Eye")
    w.cut("Body", lambda lo, hi: not (hi.x - lo.x > 1.7 and lo.z > 0.7))
    for sx in (-1, 1):
        for sy in (-1, 1):
            leg = S.rbox((0.075, 0.075, 0.62), (0, 0, 0), r=0.006, seg=2, taper=(1.0, 1.0))
            for v in leg.verts:
                if v.co.z < 0:
                    v.co.x *= 0.56
                    v.co.y *= 0.56
            leg.transform(Matrix.Translation((sx * 0.8, sy * 0.35, 0.41)))
            w.new["BodyLegs"].append(leg)
            w.box("BodyLegs", sx * 0.8 - 0.045, sx * 0.8 + 0.045, sy * 0.35 - 0.045, sy * 0.35 + 0.045, 0.56, 0.73, r=0.006, seg=2)
            w.new["Brass"].append(S.rcyl(0.024, 0.1, (sx * 0.8, sy * 0.35, 0.05), seg=16, r=0.004, bevel_seg=1, radius2=0.027))
    for sy in (-1, 1):
        w.box("BodyLegs", -0.77, 0.77, sy * 0.36 - 0.012, sy * 0.36 + 0.012, 0.61, 0.725)
        w.box("BodyLegs", -0.755, 0.755, sy * 0.374 - 0.006, sy * 0.374 + 0.006, 0.61, 0.624)
        w.box("BodyLegs", -0.62, 0.62, sy * 0.374 - 0.004, sy * 0.374 + 0.004, 0.645, 0.70, r=0.002)
    for sx in (-1, 1):
        w.box("BodyLegs", sx * 0.81 - 0.012, sx * 0.81 + 0.012, -0.32, 0.32, 0.61, 0.725)
        w.bar("BodyLegs", (sx * 0.8, -0.35, 0.2), (sx * 0.8, 0.35, 0.2), w=0.03)
    w.bar("BodyLegs", (-0.8, 0.0, 0.2), (0.8, 0.0, 0.2), w=0.035, d=0.03)


def night_table(w, k):
    """The same oak top and lamp on four long legs, a shelf low between them."""
    w.clear("TrimTop", "Accent", "Eye")
    w.remove([o for o in w.objs() if o.name.startswith("AccentLeg")])
    for sx in (-1, 1):
        for sy in (-1, 1):
            leg = S.lathe([(0.011, 0), (0.0125, 0.01), (0.02, 0.34), (0.02, 0.372)], seg=14)
            m = Matrix.Identity(4)
            m[0][2], m[1][2] = -sx * 0.06, -sy * 0.06  # (splayed out)
            leg.transform(Matrix.Translation((sx * 0.2, sy * 0.165, 0)) @ m)
            w.new["TrimTopLegs"].append(leg)
    w.box("TrimTopLegs", -0.185, 0.185, -0.15, 0.15, 0.325, 0.355)
    w.box("TrimTopLegs", -0.2, 0.2, -0.165, 0.165, 0.128, 0.143, r=0.006, seg=2)


def tv_stand(w, k):
    """The television on a low steel table with one open shelf."""
    w.clear("Accent", "Eye")
    w.box("Oak", -0.7, 0.7, -0.2, 0.2, 0.468, 0.5, r=0.004, seg=2)
    w.box("Oak", -0.64, 0.64, -0.16, 0.17, 0.17, 0.192, r=0.003)
    for x in (-0.655, 0.0, 0.655):
        for y in (-0.165, 0.175):
            w.bar("Frame", (x, y, 0.0), (x, y, 0.47), w=0.025)
        w.bar("Frame", (x, -0.165, 0.158), (x, 0.175, 0.158), w=0.025)
        w.bar("Frame", (x, -0.165, 0.455), (x, 0.175, 0.455), w=0.025)
    for z in (0.158, 0.455):
        w.bar("Frame", (-0.655, 0.175, z), (0.655, 0.175, z), w=0.022)


# --------------------------------------------------------------------------- sideboards and counters

def credenza(w, k):
    """The same top on two steel loops, one open shelf."""
    w.clear("TrimTop")
    for x in (-0.72, 0.72):
        for y in (-0.19, 0.19):
            w.bar("Frame", (x, y, 0.0), (x, y, 0.72), w=0.035)
        for z in (0.0175, 0.7):
            w.bar("Frame", (x, -0.19, z), (x, 0.19, z), w=0.035)
    w.box("Frame", -0.72, 0.72, 0.175, 0.2, 0.69, 0.72)
    w.box("Board", -0.7, 0.7, -0.2, 0.2, 0.235, 0.26, r=0.003, seg=2)
    w.box("Frame", -0.72, 0.72, 0.18, 0.2, 0.21, 0.235)
    w.box("Frame", -0.72, 0.72, -0.19, -0.17, 0.21, 0.235)
    w.box("Board", -0.012, 0.012, -0.19, 0.19, 0.26, 0.7, r=0.003)
    w.box("Board", -0.7, 0.7, 0.19, 0.2, 0.26, 0.46, r=0.002)


def av_credenza(w, k):
    """The conference room's set on an open steel frame: the receivers on a shelf between two empty bays."""
    w.clear("Accent", "Eye", "Trim")
    w.cut("Accent", lambda lo, hi: hi.z < 0.1)
    for x in (-0.765, -0.28, 0.28, 0.765):
        for y in (-0.2, 0.2):
            w.bar("Frame", (x, y, 0.0), (x, y, 0.72), w=0.03)
        w.bar("Frame", (x, -0.2, 0.145), (x, 0.2, 0.145), w=0.03)
        w.bar("Frame", (x, -0.2, 0.705), (x, 0.2, 0.705), w=0.03)
    for y in (-0.2, 0.2):
        for z in (0.145, 0.705):
            w.bar("Frame", (-0.765, y, z), (0.765, y, z), w=0.028)
    w.box("Board", -0.77, 0.77, -0.205, 0.205, 0.155, 0.172, r=0.002)
    for s in (-1, 1):
        w.box("Board", min(s * 0.28, s * 0.765), max(s * 0.28, s * 0.765), -0.2, 0.2, 0.43, 0.447, r=0.002)
    w.cross("Frame", -0.27, 0.27, 0.205, 0.17, 0.69)


def kitchen_counter(w, k):
    """A caterer's bench: the same worktop on steel legs, a steel shelf under it."""
    w.clear("Accent")
    w.remove(w.named("AccentKick"))
    for x in (-1.14, 0.0, 1.14):
        for y in (-0.28, 0.28):
            w.bar("Steel", (x, y, 0.03), (x, y, 0.88), w=0.04)
        w.bar("Steel", (x, -0.28, 0.85), (x, 0.28, 0.85), w=0.04)
    w.feet((-1.14, 0.0, 1.14), (-0.28, 0.28), r=0.022, h=0.035)
    for y in (-0.28, 0.28):
        w.bar("Steel", (-1.14, y, 0.85), (1.14, y, 0.85), w=0.04)
    w.tray("Steel", -1.15, 1.15, -0.29, 0.29, 0.24, lip=0.04)
    w.box("Steel", -1.15, 1.15, 0.285, 0.29, 0.24, 0.3, r=0.001)


def kitchen_sink(w, k):
    """The same worktop, sink and tap on an open frame: the trap and the pipes to be seen."""
    w.clear("Accent", "Trim")
    w.remove(w.named("AccentKick"))
    for x in (-0.55, 0.55):
        for y in (-0.26, 0.26):
            w.bar("White", (x, y, 0.02), (x, y, 0.88), w=0.045)
        w.bar("White", (x, -0.26, 0.85), (x, 0.26, 0.85), w=0.045)
        w.bar("White", (x, -0.26, 0.2), (x, 0.26, 0.2), w=0.03)
    w.feet((-0.55, 0.55), (-0.26, 0.26), r=0.02, h=0.025)
    for y in (-0.26, 0.26):
        w.bar("White", (-0.55, y, 0.85), (0.55, y, 0.85), w=0.045)
    w.slats("Oak", -0.57, 0.57, -0.27, 0.27, 0.235, 6)
    for x in (0.02, 0.09):  # the two feeds up from the wall, each with its valve
        w.tube("Chrome", [(x, 0.295, 0.5), (x, 0.25, 0.5), (x, 0.25, 0.72)], r=0.008)
        w.new["Chrome"].append(S.rcyl(0.014, 0.03, (x, 0.27, 0.5), axis="Y", seg=10, r=0.002, bevel_seg=1))


def dental_counter(w, k):
    """The surgery's run with nothing to open: the worktop on a steel frame, two shelves on the wall for the cupboards."""
    w.remove([o for n in list(w.panels) for o in w.moving(n)])
    w.remove([o for o in w.objs() if o.name.startswith(("Body", "AccentKick", "AccentBox", "AccentFrame", "AccentGlass")) or F.MOVES.search(o.name)])
    for x in (-0.86, 0.0, 0.86):
        for y in (-0.24, 0.26):
            w.bar("Steel", (x, y, 0.02), (x, y, 0.87), w=0.04)
        w.bar("Steel", (x, -0.24, 0.84), (x, 0.26, 0.84), w=0.04)
    w.feet((-0.86, 0.0, 0.86), (-0.24, 0.26), r=0.02, h=0.025)
    for y in (-0.24, 0.26):
        w.bar("Steel", (-0.86, y, 0.84), (0.86, y, 0.84), w=0.04)
    w.tray("White", -0.87, 0.87, -0.25, 0.27, 0.24, lip=0.035)
    w.tube("Chrome", [(0.452, 0.021, 0.708), (0.45, 0.02, 0.56), (0.45, 0.06, 0.52), (0.45, 0.1, 0.56), (0.45, 0.13, 0.6), (0.45, 0.29, 0.6)], r=0.0165, smooth=True)
    for z in (1.56, 1.9):
        w.box("White", -0.88, 0.88, 0.05, 0.3, z, z + 0.025, r=0.004, seg=2)
        for x in (-0.66, 0.0, 0.66):
            w.box("Steel", x - 0.012, x + 0.012, 0.09, 0.298, z - 0.016, z, r=0.002)
            w.box("Steel", x - 0.012, x + 0.012, 0.288, 0.298, z - 0.13, z, r=0.002)
            w.bar("Steel", (x, 0.12, z - 0.012), (x, 0.292, z - 0.12), w=0.01, d=0.018, r=0.002)
    for x in (-0.86, -0.43, 0.0, 0.43, 0.86):  # (a guard rail along the front of the upper shelf, on posts standing on it)
        w.rod("Steel", (x, 0.07, 1.915), (x, 0.07, 1.975), r=0.007)
    w.rod("Steel", (-0.868, 0.07, 1.972), (0.868, 0.07, 1.972), r=0.007)


def dental_lab_bench(w, k):
    """The technicians' bench on legs: all that is on it as before, no pedestals of drawers."""
    w.remove([o for n in list(w.panels) for o in w.moving(n)])
    w.remove(w.named("AccentKick"))
    w.cut("Body", lambda lo, hi: hi.z < 0.9)
    for x in (-0.85, 0.0, 0.85):
        for y in (-0.31, 0.33):
            w.bar("White", (x, y, 0.02), (x, y, 0.87), w=0.045)
        w.bar("White", (x, -0.31, 0.845), (x, 0.33, 0.845), w=0.045)
    w.feet((-0.85, 0.0, 0.85), (-0.31, 0.33), r=0.022, h=0.025)
    for y in (-0.31, 0.33):
        w.bar("White", (-0.85, y, 0.845), (0.85, y, 0.845), w=0.045)
    w.bar("White", (-0.85, 0.33, 0.2), (0.85, 0.33, 0.2), w=0.035)
    w.bar("Steel", (-0.85, 0.02, 0.14), (0.85, 0.02, 0.14), w=0.03)      # the foot rail
    for x in (-0.85, 0.0, 0.85):
        w.bar("White", (x, -0.31, 0.14), (x, 0.33, 0.14), w=0.03)
    w.box("White", -0.83, 0.83, 0.2, 0.34, 0.5, 0.518, r=0.003)           # a narrow shelf behind the knees


def mirror_sink(w, k):
    """A basin on a pedestal: the same bowl, tap and mirror, no cupboard under it."""
    w.remove([o for n in list(w.panels) for o in w.moving(n)])
    w.remove(w.named("BodyCarcass", "AccentKick"))
    w.new["BodyFoot"].append(S.loft([(0.0, 0.13, 0.12, 2.6, 0, 0.06), (0.03, 0.128, 0.118, 2.6, 0, 0.06), (0.08, 0.1, 0.095, 2.5, 0, 0.07),
                                     (0.35, 0.082, 0.08, 2.4, 0, 0.08), (0.6, 0.095, 0.09, 2.4, 0, 0.07), (0.72, 0.15, 0.13, 2.5, 0, 0.04)], seg=28))


# --------------------------------------------------------------------------- shelving

def cabinet(w, k):
    x, y0, y1, top = 0.45, -0.25, 0.25, 1.19
    if k == 1:   # slotted angle and steel shelves
        for sx in (-1, 1):
            w.angle("Frame", sx, x, y0, y1, 0.036, 0.01, top)
        w.feet((-x + 0.02, x - 0.02), (y0 + 0.02, y1 - 0.02), r=0.022, h=0.012)
        for z in (0.12, 0.47, 0.82, 1.17):
            w.tray("Body", -x + 0.006, x - 0.006, y0 + 0.006, y1 - 0.006, z, lip=0.035)
            for sx in (-1, 1):
                for y in (y0 + 0.002, y1 - 0.002):
                    w.new["Steel"].append(S.rcyl(0.006, 0.008, (sx * (x - 0.02), y, z - 0.018), axis="Y", seg=6, r=0.001, bevel_seg=1))
        w.cross("Frame", -x + 0.02, x - 0.02, y1 - 0.004, 0.13, 1.14)
        return
    # pigeonholes: six open squares in laminate
    t = 0.022
    for sx in (-1, 1):
        w.box("Board", min(sx * x, sx * (x - t)), max(sx * x, sx * (x - t)), y0, y1, 0.0, top - 0.028, r=0.002)
    w.box("Board", -x, x, y0 - 0.006, y1, top - 0.028, top, r=0.003, seg=2)
    w.box("Board", -t / 2, t / 2, y0 + 0.006, y1 - 0.01, 0.08, top - 0.028, r=0.002)
    for i in range(3):
        z = 0.07 + i * (top - 0.098) / 3
        w.box("Board", -x + t - 0.002, x - t + 0.002, y0 + 0.004, y1 - 0.01, z, z + t, r=0.002)
    w.box("Board", -x + 0.01, x - 0.01, y1 - 0.012, y1 - 0.004, 0.06, top - 0.02, r=0.001)
    w.box("Frame", -x + t, x - t, y0 + 0.05, y0 + 0.065, 0.0, 0.075, r=0.001)


def file_pedestal(w, k):
    """A printer's stand on castors: three small shelves in a steel frame."""
    x, y0, y1, top = 0.19, -0.24, 0.27, 0.62
    for sx in (-1, 1):
        for y in (y0 + 0.02, y1 - 0.02):
            w.bar("Frame", (sx * (x - 0.012), y, 0.06), (sx * (x - 0.012), y, top - 0.02), w=0.024)
            w.castor(sx * (x - 0.03), y, h=0.065)
        for z in (0.08, 0.32):
            w.bar("Frame", (sx * (x - 0.012), y0 + 0.02, z), (sx * (x - 0.012), y1 - 0.02, z), w=0.02)
    w.box("Board", -x - 0.008, x + 0.008, y0 - 0.005, y1 + 0.005, top - 0.022, top, r=0.004, seg=2)
    for z in (0.09, 0.33):
        w.box("Board", -x + 0.004, x - 0.004, y0 + 0.01, y1 - 0.01, z, z + 0.016, r=0.002)
    w.box("Frame", -x + 0.02, x - 0.02, y1 - 0.03, y1 - 0.026, 0.106, 0.2, r=0.001)


def filing_cabinet(w, k):
    """A tower of steel trays for post and forms."""
    x, y0, y1, top = 0.225, -0.25, 0.29, 1.3
    for sx in (-1, 1):
        for y in (y0 + 0.012, y1 - 0.012):
            w.bar("Frame", (sx * (x - 0.012), y, 0.015), (sx * (x - 0.012), y, top - 0.01), w=0.024)
        w.bar("Frame", (sx * (x - 0.012), y0 + 0.012, top - 0.012), (sx * (x - 0.012), y1 - 0.012, top - 0.012), w=0.024)
    w.feet((-x + 0.012, x - 0.012), (y0 + 0.012, y1 - 0.012), r=0.015, h=0.02)
    w.box("Frame", -x, x, y0, y1, top - 0.012, top, r=0.003)
    for i in range(6):
        z = 0.12 + i * 0.195
        w.tray("Body", -x + 0.026, x - 0.026, y0 + 0.006, y1 - 0.004, z, lip=0.025, up=True)
        for sx in (-1, 1):
            w.box("Frame", min(sx * (x - 0.03), sx * (x - 0.02)), max(sx * (x - 0.03), sx * (x - 0.02)), y0 + 0.02, y1 - 0.02, z - 0.02, z - 0.004, r=0.001)


def parts_cabinet(w, k):
    x, y0, y1, top = 0.45, -0.23, 0.23, 1.4
    if k == 2:   # rivet shelving: painted beams, chipboard on them
        for sx in (-1, 1):
            w.angle("FrameBlue", sx, x, y0, y1, 0.04, 0.01, top)
        w.feet((-x + 0.02, x - 0.02), (y0 + 0.02, y1 - 0.02), r=0.024, h=0.012)
        for z in (0.16, 0.56, 0.96, 1.36):
            for y in (y0 + 0.012, y1 - 0.012):
                w.box("FrameRed", -x + 0.006, x - 0.006, y - 0.006, y + 0.006, z - 0.055, z, r=0.002)
            for sx in (-1, 1):
                w.box("FrameRed", min(sx * (x - 0.018), sx * (x - 0.006)), max(sx * (x - 0.018), sx * (x - 0.006)), y0 + 0.02, y1 - 0.02, z - 0.055, z, r=0.002)
            w.box("Oak", -x + 0.02, x - 0.02, y0 + 0.02, y1 - 0.02, z - 0.012, z + 0.004, r=0.001)
        return
    # a rack of small plastic bins hooked on a louvred panel, two steel shelves under it
    for sx in (-1, 1):
        w.bar("Frame", (sx * (x - 0.015), y1 - 0.02, 0.0), (sx * (x - 0.015), y1 - 0.02, top), w=0.03)
        w.bar("Frame", (sx * (x - 0.015), y0 + 0.02, 0.0), (sx * (x - 0.015), y0 + 0.02, 0.62), w=0.03)
        w.bar("Frame", (sx * (x - 0.015), y0 + 0.02, 0.605), (sx * (x - 0.015), y1 - 0.02, 0.605), w=0.03)
    for z in (0.15, 0.62):
        w.tray("Body", -x + 0.004, x - 0.004, y0, y1 - 0.004, z, lip=0.035)
    w.box("Body", -x + 0.03, x - 0.03, y1 - 0.026, y1 - 0.022, 0.66, top - 0.01, r=0.001)
    for i in range(9):
        z = 0.7 + i * 0.076
        w.box("Body", -x + 0.05, x - 0.05, y1 - 0.034, y1 - 0.024, z, z + 0.012, r=0.002)
    for row in range(4):
        for i in range(5):
            bx, z, bw, bd, bh = -0.33 + i * 0.165, 0.69 + row * 0.172, 0.072, 0.17, 0.09
            b = "BinBlue" if row in (0, 3) else "Bin"
            back = y1 - 0.034
            w.box(b, bx - bw + 0.001, bx + bw - 0.001, back - bd + 0.001, back - 0.001, z + 0.001, z + 0.005, r=0.0)
            w.box(b, bx - bw + 0.002, bx + bw - 0.002, back - 0.005, back - 0.001, z + 0.002, z + bh - 0.002, r=0.0)
            w.box(b, bx - bw + 0.002, bx + bw - 0.002, back - bd + 0.001, back - bd + 0.005, z + 0.002, z + 0.039, r=0.0)
            for s in (-1, 1):
                side = w.box(b, min(bx + s * bw, bx + s * (bw - 0.004)), max(bx + s * bw, bx + s * (bw - 0.004)), back - bd, back, z, z + bh, r=0.0)
                for v in side.verts:  # (the side falls to the low front)
                    if v.co.z > z + 0.05 and v.co.y < back - bd / 2:
                        v.co.z = z + 0.04


def lockers(w, k):
    """A team's open bays: a bench to sit on, hooks, a shelf overhead, no doors."""
    x, y0, y1, top = 0.5, -0.25, 0.25, 2.05
    for sx in (-1, 0, 1):
        c = sx * (x - 0.011)
        w.box("Body", c - 0.011, c + 0.011, y0 + (0.0 if sx else 0.02), y1, 0.08, top - 0.02, r=0.002)
    w.box("Body", -x, x, y0, y1, top - 0.022, top, r=0.003)
    w.box("Body", -x + 0.02, x - 0.02, y1 - 0.006, y1, 0.09, top - 0.02, r=0.001)
    w.box("Frame", -x + 0.02, x - 0.02, y0 + 0.05, y1 - 0.02, 0.0, 0.085, r=0.002)
    for z in (0.08, 1.72):
        w.tray("Body", -x + 0.02, x - 0.02, y0 + 0.01, y1 - 0.004, z + 0.022, lip=0.022)
    w.slats("Oak", -x + 0.004, x - 0.004, y0 - 0.02, y1 - 0.06, 0.46, 4, gap=0.012, thick=0.026)
    for s in (-1, 1):
        a, b = min(s * 0.02, s * 0.478), max(s * 0.02, s * 0.478)
        w.box("Steel", a + 0.02, b - 0.02, y1 - 0.012, y1 - 0.006, 1.5, 1.54, r=0.001)
        for i in range(3):
            hx = a + 0.1 + i * 0.13
            w.tube("Steel", [(hx, y1 - 0.01, 1.53), (hx, y1 - 0.07, 1.52), (hx, y1 - 0.08, 1.56)], r=0.005, smooth=True, res=1)
            w.tube("Steel", [(hx, y1 - 0.01, 1.51), (hx, y1 - 0.045, 1.485), (hx, y1 - 0.055, 1.515)], r=0.005, smooth=True, res=1)
        w.new["Steel"].append(S.rbox((0.07, 0.003, 0.03), ((a + b) / 2, y0 + 0.0085, top - 0.012 - 0.32), r=0.001, seg=1))


def medicine_cabinet(w, k):
    """Chrome wire shelving, as in any treatment room's store."""
    x, y0, y1, top = 0.44, -0.18, 0.19, 1.8
    for sx in (-1, 1):
        for y in (y0, y1):
            w.rod("Chrome", (sx * x * 0.985, y, 0.02), (sx * x * 0.985, y, top), r=0.0125, seg=12)
            w.new["Chrome"].append(S.rcyl(0.0145, 0.012, (sx * x * 0.985, y, top), seg=12, r=0.003, bevel_seg=1))
    w.feet((-x * 0.985, x * 0.985), (y0, y1), r=0.017, h=0.025)
    for z in (0.16, 0.56, 0.96, 1.36, 1.74):
        w.wire("Chrome", -x, x, y0, y1, z)
        for sx in (-1, 1):
            for y in (y0, y1):
                w.new["Castor"].append(S.rcyl(0.018, 0.04, (sx * x * 0.985, y, z - 0.018), seg=12, r=0.003, bevel_seg=1, radius2=0.0155))


def louvred_cupboard(w, k):
    """The linen room's open rack: white ladders and slatted shelves."""
    x, y0, y1, top = 0.59, -0.26, 0.28, 2.2
    for px in (-x + 0.02, 0.0, x - 0.02):
        for y in (y0 + 0.018, y1 - 0.018):
            w.bar("White", (px, y, 0.012), (px, y, top), w=0.036)
        for z in (0.24, 0.69, 1.14, 1.59, 2.04):
            w.bar("White", (px, y0 + 0.018, z - 0.035), (px, y1 - 0.018, z - 0.035), w=0.03)
    w.feet((-x + 0.02, 0.0, x - 0.02), (y0 + 0.018, y1 - 0.018), r=0.02, h=0.016)
    for z in (0.24, 0.69, 1.14, 1.59, 2.04):
        w.slats("Board", -x + 0.002, x - 0.002, y0 + 0.04, y1 - 0.04, z, 5, gap=0.022)
    w.cross("White", -x + 0.03, -0.02, y1 - 0.004, 0.24, 1.14)
    w.cross("White", 0.02, x - 0.03, y1 - 0.004, 1.14, 2.04)


def pantry_cabinet(w, k):
    """A baker's rack: dark steel, slatted oak, a rail along the back of every shelf."""
    x, y0, y1, top = 0.44, -0.27, 0.29, 2.0
    for sx in (-1, 1):
        for y in (y0 + 0.015, y1 - 0.015):
            w.bar("Frame", (sx * (x - 0.015), y, 0.012), (sx * (x - 0.015), y, top), w=0.03)
        w.bar("Frame", (sx * (x - 0.015), y0 + 0.015, top - 0.015), (sx * (x - 0.015), y1 - 0.015, top - 0.015), w=0.028)
    w.feet((-x + 0.015, x - 0.015), (y0 + 0.015, y1 - 0.015), r=0.018, h=0.016)
    for i, z in enumerate((0.2, 0.62, 1.04, 1.46, 1.86)):
        w.slats("Oak", -x + 0.03, x - 0.03, y0 + 0.012, y1 - 0.012, z, 5, gap=0.02, thick=0.02)
        for y in (y0 + 0.015, y1 - 0.015):
            w.bar("Frame", (-x + 0.015, y, z - 0.032), (x - 0.015, y, z - 0.032), w=0.022)
        for sx in (-1, 1):
            w.bar("Frame", (sx * (x - 0.015), y0 + 0.015, z - 0.032), (sx * (x - 0.015), y1 - 0.015, z - 0.032), w=0.022)
        w.rod("Frame", (-x + 0.015, y1 - 0.015, z + 0.07), (x - 0.015, y1 - 0.015, z + 0.07), r=0.006)


def dresser(w, k):
    """A low open shelf in the dresser's own wood: two wide places over two."""
    w.clear("TrimTop", "AccentBack", "AccentKick")
    x, y0, y1, top, t = 0.49, -0.24, 0.24, 0.82, 0.022
    for sx in (-1, 1):
        w.box("BodyCase", min(sx * x, sx * (x - t)), max(sx * x, sx * (x - t)), y0, y1 + 0.001, 0.0, top, r=0.002)
    for z in (0.06, 0.43):
        w.box("BodyCase", -x + t - 0.002, x - t + 0.002, y0 + 0.006, y1 - 0.01, z, z + t, r=0.002)
    w.box("BodyCase", -0.14, -0.14 + t, y0 + 0.01, y1 - 0.01, 0.45, top, r=0.002)
    w.box("BodyCase", 0.17, 0.17 + t, y0 + 0.01, y1 - 0.01, 0.08, 0.432, r=0.002)
    w.box("BodyCase", -x + t - 0.002, x - t + 0.002, y0 + 0.004, y0 + 0.022, 0.79, top, r=0.002)


def wardrobe(w, k):
    """A clothes rail between two wooden ladders: a hat shelf over it, slats for shoes below, a few empty hangers."""
    x, y0, y1, top = 0.59, -0.27, 0.27, 2.08
    for sx in (-1, 1):
        for y in (y0 + 0.022, y1 - 0.022):
            w.bar("BodyFrame", (sx * (x - 0.022), y, 0.0), (sx * (x - 0.022), y, top), w=0.044, r=0.005)
        for z in (0.17, 0.95, 1.8, 2.03):
            w.bar("BodyFrame", (sx * (x - 0.022), y0 + 0.022, z), (sx * (x - 0.022), y1 - 0.022, z), w=0.034, r=0.004)
    for y in (y0 + 0.022, y1 - 0.022):
        w.bar("BodyFrame", (-x + 0.022, y, 0.17), (x - 0.022, y, 0.17), w=0.034, r=0.004)
        w.bar("BodyFrame", (-x + 0.022, y, 1.8), (x - 0.022, y, 1.8), w=0.034, r=0.004)
    w.slats("BodyFrame", -x + 0.03, x - 0.03, y0 + 0.02, y1 - 0.02, 0.21, 5, gap=0.03)
    w.slats("BodyFrame", -x + 0.03, x - 0.03, y0 + 0.02, y1 - 0.02, 1.84, 5, gap=0.03)
    w.rod("Chrome", (-x + 0.02, 0.0, 1.7), (x - 0.02, 0.0, 1.7), r=0.0125, seg=14)
    for hx, turn in ((-0.4, 5), (-0.355, -3), (-0.31, 8), (-0.265, 2)):
        t = Matrix.Translation((hx, 0, 1.7)) @ Matrix.Rotation(math.radians(turn), 4, "Z")
        w.tube("Steel", [t @ Vector(p) for p in ((0, -0.012, 0.012), (0, 0.004, 0.0165), (0, 0.0165, 0.0), (0, 0.003, -0.02), (0, 0, -0.05))], r=0.002, smooth=True, res=1)
        arm = S.loft([(-0.2, 0.004, 0.007, 2, 0, -0.045), (-0.12, 0.006, 0.011, 2, 0, -0.018), (0, 0.007, 0.014, 2, 0, 0), (0.12, 0.006, 0.011, 2, 0, -0.018), (0.2, 0.004, 0.007, 2, 0, -0.045)], seg=8, axis="Y")
        lo = min(v.co.z for v in arm.verts)
        for v in arm.verts:  # (shoulders falling to the ends)
            v.co.z = v.co.z if lo < -0.03 else v.co.z - (abs(v.co.y) / 0.2) ** 1.6 * 0.05
        arm.transform(t @ Matrix.Translation((0, 0, -0.06)))
        w.new["Oak"].append(arm)


def shoe_cabinet(w, k):
    """An open shoe rack: four tilted tiers of slats between two frames."""
    x, y0, y1, top = 0.44, -0.16, 0.15, 0.95
    for sx in (-1, 1):
        for y in (y0 + 0.015, y1 - 0.015):
            w.bar("BodyFrame", (sx * (x - 0.013), y, 0.0), (sx * (x - 0.013), y, top - 0.02), w=0.03, r=0.004)
        for z in (0.12, 0.35, 0.58):
            w.bar("BodyFrame", (sx * (x - 0.013), y0 + 0.015, z - 0.02), (sx * (x - 0.013), y1 - 0.015, z + 0.04), w=0.022, r=0.003)
        w.bar("BodyFrame", (sx * (x - 0.013), y0 + 0.015, top - 0.04), (sx * (x - 0.013), y1 - 0.015, top - 0.04), w=0.028, r=0.003)
    for z in (0.12, 0.35, 0.58):
        w.slats("BodyFrame", -x + 0.02, x - 0.02, y0 + 0.02, y1 - 0.02, z, 4, gap=0.028, thick=0.016, tilt=11)
    w.box("TrimTop", -x - 0.008, x + 0.008, y0 - 0.005, y1 + 0.005, top - 0.024, top, r=0.004, seg=2)


def wall_cabinet(w, k):
    """Two boards on the wall instead of the cupboard: slotted uprights and steel brackets."""
    y1 = 0.18
    for x in (-0.42, 0.0, 0.42):
        w.box("Steel", x - 0.013, x + 0.013, y1 - 0.012, y1, 1.45, 2.14, r=0.002)
        w.box("Frame", x - 0.004, x + 0.004, y1 - 0.0128, y1 - 0.01, 1.47, 2.12, r=0.0)
        for z in (1.6, 1.95):
            b = S.rbox((0.004, 0.25, 0.05), (0, 0, 0), r=0.0, seg=1)
            for v in b.verts:  # (deep at the wall, thin in front)
                if v.co.y < 0 and v.co.z < 0:
                    v.co.z = 0.012
            b.transform(Matrix.Translation((x, y1 - 0.012 - 0.125, z - 0.025)))
            w.new["Steel"].append(b)
    for z in (1.6, 1.95):
        w.box("Oak", -0.6, 0.6, y1 - 0.275, y1 - 0.013, z, z + 0.024, r=0.004, seg=2)


# --------------------------------------------------------------------------- trolleys

def shelf_trolley(w, x, y0, y1, levels, h, tray="Steel", post="Chrome", handle=0):
    for sx in (-1, 1):
        for y in (y0, y1):
            w.rod(post, (sx * x, y, h), (sx * x, y, levels[-1] + 0.05), r=0.0125, seg=12)
            w.new[post].append(S.rcyl(0.0135, 0.01, (sx * x, y, levels[-1] + 0.052), seg=12, r=0.003, bevel_seg=1))
            w.castor(sx * x, y, h=h, brake=y == y0)
            w.new["Castor"].append(S.rcyl(0.03, 0.022, (sx * x, y, h + 0.012), seg=14, r=0.005, bevel_seg=2))
    for z in levels:
        w.tray(tray, -x + 0.012, x - 0.012, y0 + 0.004, y1 - 0.004, z, lip=0.028, up=True)
    if handle:
        z = levels[-1] + 0.02
        a = handle * x
        w.tube(post, [(a, y0, z), (a + handle * 0.055, y0 + 0.02, z), (a + handle * 0.065, y0 + 0.06, z), (a + handle * 0.065, y1 - 0.06, z), (a + handle * 0.055, y1 - 0.02, z), (a, y1, z)], r=0.0115, smooth=True)


def medication_cart(w, k):
    if k == 1:   # a stainless trolley of three open trays
        w.clear()
        shelf_trolley(w, 0.38, -0.23, 0.23, (0.2, 0.6, 1.0), 0.12, handle=1)
        return
    # the ward's linen hampers: two bags on a frame, open and full of washing
    w.clear()
    for sx in (-1, 1):
        for y in (-0.22, 0.22):
            w.rod("White", (sx * 0.43, y, 0.1), (sx * 0.43, y, 0.93), r=0.013, seg=12)
            w.castor(sx * 0.43, y, h=0.1, brake=y < 0)
    for y in (-0.22, 0.22):
        w.rod("White", (-0.43, y, 0.13), (0.43, y, 0.13), r=0.013, seg=12)
        w.rod("White", (-0.43, y, 0.93), (0.43, y, 0.93), r=0.013, seg=12)
    for x in (-0.43, 0.0, 0.43):
        w.rod("White", (x, -0.22, 0.13), (x, 0.22, 0.13), r=0.011, seg=12)
        w.rod("White", (x, -0.22, 0.93), (x, 0.22, 0.93), r=0.013, seg=12)
    for s, part in ((-1, "BagBlue"), (1, "Bag")):
        c = s * 0.215
        rings = []
        for i in range(21):
            f = i / 20
            drop = 1 - f
            half = 0.193 - 0.02 * drop - 0.03 * max(0.0, drop - 0.8) ** 1.4 * 9  # (hanging straight, drawn in at the bottom)
            rings.append((0.17 + 0.775 * f, half + 0.007 * math.sin(math.pi * drop), half + 0.011, 5.5 - 2.4 * drop, c + 0.005 * math.sin(f * 6 + s), 0.0))
        bag = S.loft(rings, seg=64)
        for v in bag.verts:  # folds from the rim down, deeper as the cloth hangs free, no two alike
            a, f = math.atan2(v.co.y, v.co.x - c), (v.co.z - 0.17) / 0.775
            deep = 0.004 + 0.012 * math.sin(math.pi * min(1.0, (1 - f) * 1.15)) if 0 < f < 1 else 0.0
            fold = deep * (abs(math.sin(a * 5.5 + s + 0.6 * math.sin(f * 3))) ** 0.6 - 0.55) + 0.003 * math.sin(a * 17 + f * 5)
            v.co.x += math.cos(a) * fold
            v.co.y += math.sin(a) * fold
        w.new[part].append(bag)
        # its rim turned over the frame, soft washing heaped in it (open: nothing to lift, nothing under it)
        w.new[part].append(S.loft([(0.875, 0.199, 0.207, 5.5, c), (0.885, 0.204, 0.212, 5.5, c), (0.945, 0.205, 0.213, 5.5, c), (0.955, 0.198, 0.206, 5.5, c)], seg=48))
        heap = S.loft([(0.94, 0.185, 0.195, 4.0, c), (0.965, 0.175, 0.18, 3.4, c), (0.99, 0.13, 0.14, 2.6, c + 0.01), (1.003, 0.06, 0.07, 2.2, c + 0.015), (1.006, 0.0, 0.0, 2, c + 0.015)], seg=48)
        for v in heap.verts:
            if v.co.z > 0.95:
                a = math.atan2(v.co.y, v.co.x - c)
                v.co.z += 0.010 * math.sin(v.co.x * 41 + s) * math.cos(v.co.y * 33) + 0.006 * math.sin(a * 5)
        w.new["Linen"].append(heap)
    w.tube("White", [(0.43, -0.2, 0.93), (0.455, -0.17, 0.96), (0.462, -0.1, 0.97), (0.462, 0.1, 0.97), (0.455, 0.17, 0.96), (0.43, 0.2, 0.93)], r=0.011, smooth=True)


def dental_cart(w, k):
    """The operator's cart with shelves in place of its drawers."""
    w.remove([o for n in list(w.panels) for o in w.moving(n)])
    w.remove([o for o in w.objs() if o.name.startswith(("Body", "AccentFront")) or F.MOVES.search(o.name)])
    for x in (-0.215, 0.165):
        for y in (-0.205, 0.225):
            w.bar("Steel", (x, y, 0.14), (x, y, 0.775), w=0.022)
    for z in (0.18, 0.46):
        w.tray("Steel", -0.215, 0.165, -0.205, 0.225, z, lip=0.025, up=True)
    w.box("Steel", -0.215, 0.165, -0.205, 0.225, 0.755, 0.775, r=0.002)


def icu_crash_cart(w, k):
    """The defibrillator's own trolley: everything that hung on the crash cart, on three open shelves."""
    w.remove([o for n in list(w.panels) for o in w.moving(n)])
    w.remove([o for o in w.objs() if o.name.startswith(("Body", "AccentHasp", "AccentSeal")) or F.MOVES.search(o.name)])
    for x in (-0.295, 0.275):
        for y in (-0.205, 0.21):
            w.bar("Steel", (x, y, 0.15), (x, y, 0.955), w=0.024)
    for z in (0.2, 0.46, 0.72):
        w.tray("White", -0.3, 0.28, -0.21, 0.215, z, lip=0.03, up=True)
    for z in (0.33, 0.93):
        w.box("Steel", -0.3, 0.28, 0.205, 0.22, z - 0.012, z + 0.012, r=0.002)


RECIPES = {
    "desk": (desk, 2), "cabinet": (cabinet, 2), "file_pedestal": (file_pedestal, 1), "filing_cabinet": (filing_cabinet, 1), "credenza": (credenza, 1),
    "av_credenza": (av_credenza, 1), "executive_desk": (executive_desk, 1), "parts_cabinet": (parts_cabinet, 2), "lockers": (lockers, 1),
    "medication_cart": (medication_cart, 2), "dental_cart": (dental_cart, 1), "icu_crash_cart": (icu_crash_cart, 1), "doctor_desk": (doctor_desk, 1),
    "medicine_cabinet": (medicine_cabinet, 1), "louvred_cupboard": (louvred_cupboard, 1), "dental_counter": (dental_counter, 1),
    "dental_lab_bench": (dental_lab_bench, 1), "night_table": (night_table, 1), "dresser": (dresser, 1), "wardrobe": (wardrobe, 1),
    "shoe_cabinet": (shoe_cabinet, 1), "tv_stand": (tv_stand, 1), "kitchen_counter": (kitchen_counter, 1), "kitchen_sink": (kitchen_sink, 1),
    "wall_cabinet": (wall_cabinet, 1), "pantry_cabinet": (pantry_cabinet, 1), "mirror_sink": (mirror_sink, 1),
}
# built from nothing: none of the kind's own model stays
ANEW = {"cabinet", "file_pedestal", "filing_cabinet", "parts_cabinet", "lockers", "medicine_cabinet", "louvred_cupboard", "pantry_cabinet",
        "wardrobe", "shoe_cabinet", "wall_cabinet"}


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    for name in args[1].split(",") if len(args) > 1 else sorted(RECIPES):
        recipe, count = RECIPES[name]
        for k in range(1, count + 1):
            w = Plain(name, k)
            if name in ANEW:
                w.clear()
            recipe(w, k)
            w.export(args[0])


if __name__ == "__main__":
    main()
