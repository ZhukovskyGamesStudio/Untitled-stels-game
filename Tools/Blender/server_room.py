"""The server and control rooms' equipment modelled as the things they are (skill designed-model), in the language of the
42U server rack (tech_units.py): a half-height glazed network cabinet, a floor-standing UPS, a two-frame tape library and
the control room's video wall.

How such equipment is made: black or anthracite powder-coated sheet steel — a welded frame of base, posts and top cover
carrying side panels set a few millimetres in (a dark seam all round), pressed fields and louvres in the panels,
perforated fronts where air goes in, moulded dark plastic where hands go (fascias, handles, bezels), bright zinc rails
inside, small green lamps. What reads from across a room: the dark frame round brighter gear, the seams, the rhythm of
units, a lit display, the shadow band of a plinth set in.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/server_room.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=network_cabinet,ups_unit,tape_library,monitor_wall bakes
      their own maps — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; Unity mirrors X). Object names are material roles: Body (the main steel or shell), Accent…
(another real material: its name says which), Trim (glass: the role's StairGlass), Eye (glows). None of these pieces
opens (no BodyDoor/BodyDrawer part; no part is named …Door/…Drawer). The models used to be made by rooms2_tech.py
(network_cabinet, ups_unit, tape_library) and rooms_paper.py (monitor_wall); their contracts are kept:
- every lamp is an Eye box under 12 mm on a side (ScreenFaces.DisplaySide: a plain glow); the UPS's LCD and the tape
  library's touch panel are Eye faces over 12 mm, under 1:5 — the appliance's own picture (ScreenLooks "power"/"server");
- the UPS's top is flat at 0.982 over its whole footprint (Furnisher.Walls puts an item on it at 0.985);
- the video wall's six screens are the old Eye boxes exactly (the game fits computer pictures to their faces).
"""
import math
import os
import sys

import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402

DEG = math.pi / 180
U = 0.04445                    # one rack unit


def export(filename, parts):
    """The parts (name → shapes) as objects, meshfix (furniture stands on the floor), the bounding box in Unity terms,
    then the FBX into <root>/Props/."""
    import bpy
    objs = [s.part(name, bms) for name, bms in parts.items() if bms]
    bpy.context.view_layer.update()
    meshfix.fix_objects(objs, floor=True, name=filename, pinned=meshfix.moving)
    lo, hi, tris = Vector((1e9,) * 3), Vector((-1e9,) * 3), 0
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo, hi = Vector(map(min, lo, w)), Vector(map(max, hi, w))
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print(f"BBOX {filename}: blender x {lo.x:.3f}..{hi.x:.3f} y {lo.y:.3f}..{hi.y:.3f} z {lo.z:.3f}..{hi.z:.3f}"
          f"  unity x {-hi.x:.3f}..{-lo.x:.3f} z {-hi.y:.3f}..{-lo.y:.3f}  tris~{tris}")
    path = os.path.join(g.out_dir, "Props", filename + ".fbx")
    s.export_fbx(path, objs)
    s.clear_scene()
    return path


def parts_of(*names):
    return {k: [] for k in names}


def led(P, x, y_face, z, w=0.008, h=0.008):
    """A light pipe 8 mm square standing 1 mm proud of the face at y_face (looking -Y), 23 mm into it: a plain glow (under
    ScreenFaces.DisplaySide). (Deep: review.py moves the model 50 m aside, and there the gate's float32 volume flips the
    sign of a smaller box.)"""
    P["Eye"].append(s.rbox((w, 0.024, h), (x, y_face + 0.011, z), r=0))


def louvres(P, part, x0, x1, z0, z1, y_face, n):
    """n slats of pressed steel tilted 30° across a recessed field whose face is at y_face (looking -Y), their backs in it."""
    pitch = (z1 - z0) / n
    for k in range(n):
        z = z0 + (k + 0.5) * pitch
        P[part].append(s.rbox((x1 - x0, 0.01, min(0.014, pitch * 0.7)), ((x0 + x1) / 2, y_face - 0.002, z), r=0,
                              rot=(-30 * DEG, 0, 0)))


def cut(bm, *cutters, bevel=0.003):
    """Holes through bm (one boolean per cutter), the cut edges softened."""
    for c in cutters:
        bm = s.boolean(bm, c, "DIFFERENCE")
    if bevel:
        s.bevel_edges(bm, bevel, 1, angle=50)
    return bm


def slots(det, x0, x1, z0, z1, y_face, pitch=0.01, h=0.0035, axis="-Y"):
    """Baked: the slots of a perforated or louvred field on the face at y_face (ribs a hair proud, centred on the face)."""
    n = max(1, int((z1 - z0) / pitch))
    for k in range(n):
        z = z0 + (k + 0.5) * (z1 - z0) / n
        det.append(shapebake.plate((x1 - x0, h), ((x0 + x1) / 2, y_face, z), axis=axis, r=0.0015, proud=0.0008))


def side_slots(det, x_face, y0, y1, z0, z1, pitch=0.012, axis="X"):
    """Baked louvre slots on a side face at x_face (each slot runs along Y)."""
    n = max(1, int((z1 - z0) / pitch))
    for k in range(n):
        z = z0 + (k + 0.5) * (z1 - z0) / n
        det.append(shapebake.plate((y1 - y0, 0.004), (x_face, (y0 + y1) / 2, z), axis=axis, r=0.0015, proud=0.0008))


# --------------------------------------------------------------------------- 19" gear (as in the server rack)

class Gear:
    """Units of 19" gear hung on rails whose front face is at rail_y; bezels stand 15 mm in front of it. The same parts and
    proportions as tech_units.Rack, for a shallower cabinet."""

    def __init__(self, P, det, rail_y, depth):
        self.P, self.det, self.ry, self.depth = P, det, rail_y, depth
        self.fy = rail_y - 0.015       # a bezel's face
        self.n = 0

    def add(self, name, *bms):
        self.P[name].extend(bms)

    def chassis(self, zc, hh, depth=None):
        d = self.depth if depth is None else depth
        self.add("AccentServer", s.rbox((0.43, d, hh), (0, self.ry + d / 2, zc), r=0))

    def ears(self, zc, hh, part, handles):
        for sx in (-1, 1):
            self.add(part, s.rbox((0.03, 0.008, hh), (sx * 0.2285, self.ry - 0.002, zc), r=0))
            if handles:
                self.add("AccentHandle", s.rbox((0.014, 0.018, min(hh * 0.62, 0.075)), (sx * 0.2285, self.ry - 0.013, zc), r=0))
            dz = hh / 2 - 0.009
            self.det += shapebake.rivets([(sx * 0.2285, self.ry - 0.006, zc + k * dz) for k in (-1, 1)], "-Y", r=0.0035, h=0.0009)

    def bezel(self, zc, hh, part, width=0.44):
        self.add(part, s.rbox((width, 0.02, hh), (0, self.fy + 0.01, zc), r=0))

    def vents(self, x0, x1, zc, hh, pitch=0.009):
        slots(self.det, x0, x1, zc - hh / 2 + 0.006, zc + hh / 2 - 0.006, self.fy, pitch)

    def server2u(self, zc, hh):
        """A 2U server: black bezel, eight 2.5" caddies on end in a dark bay, a power button, two lamps, a vent."""
        self.n += 1
        self.chassis(zc, hh)
        self.bezel(zc, hh, "AccentServer")
        self.ears(zc, hh, "AccentServer", True)
        self.add("AccentServer", s.rbox((0.252, 0.006, hh - 0.014), (-0.07, self.fy - 0.0005, zc), r=0))
        for k in range(8):
            self.add("AccentSilver", s.rbox((0.027, 0.005, hh - 0.022), (-0.196 + 0.0315 * (k + 0.5), self.fy - 0.004, zc), r=0))
        self.add("AccentSilver", s.rbox((0.012, 0.008, 0.012), (0.165, self.fy - 0.002, zc - 0.012), r=0))
        led(self.P, 0.165, self.fy - 0.004, zc + 0.008)
        led(self.P, 0.165, self.fy - 0.004, zc + 0.022)
        self.vents(0.075, 0.14, zc, hh)

    def server1u(self, zc, hh):
        """A 1U server: silver bezel, four 2.5" caddies lying flat, two lamps, a vent."""
        self.n += 1
        self.chassis(zc, hh)
        self.bezel(zc, hh, "AccentSilver")
        self.ears(zc, hh, "AccentSilver", False)
        left = self.n % 2 == 0
        for k in range(4):
            x = -0.165 + k * 0.074 + (0.035 if left else 0.0)
            self.add("AccentServer", s.rbox((0.068, 0.005, hh - 0.016), (x, self.fy - 0.0015, zc), r=0))
        lx = -0.195 if left else 0.19
        led(self.P, lx, self.fy - 0.004, zc + 0.007)
        led(self.P, lx, self.fy - 0.004, zc - 0.007)
        self.vents(0.14 if not left else -0.2, 0.18 if not left else -0.16, zc, hh, pitch=0.008)

    def ups(self, zc, hh):
        """A 2U rack UPS at the bottom: black front, a silver panel with its small display and three buttons, a vent."""
        self.chassis(zc, hh)
        self.bezel(zc, hh, "AccentServer")
        self.ears(zc, hh, "AccentServer", True)
        self.add("AccentSilver", s.rbox((0.12, 0.006, 0.06), (0.1, self.fy - 0.002, zc), r=0.003, seg=1))
        self.add("Eye", s.rbox((0.05, 0.005, 0.02), (0.085, self.fy - 0.0045, zc + 0.01), r=0))
        for k in range(3):
            self.add("AccentServer", s.rbox((0.012, 0.008, 0.01), (0.07 + k * 0.022, self.fy - 0.005, zc - 0.016), r=0))
        self.vents(-0.19, 0.0, zc, hh, pitch=0.011)

    def blank(self, zc, hh):
        """A blanking plate across the 19" width, a pressed rib along it."""
        self.add("AccentBlank", s.rbox((0.482, 0.006, hh), (0, self.ry - 0.0015, zc), r=0))
        self.det.append(shapebake.plate((0.38, 0.008), (0, self.ry - 0.0045, zc), axis="-Y", r=0.003, proud=0.0009))

    def switch(self, zc, hh):
        """A 1U switch: light grey front, two rows of ports (dark strips), the port lamps."""
        self.chassis(zc, hh, depth=0.25)
        self.bezel(zc, hh, "AccentSilver")
        self.ears(zc, hh, "AccentSilver", False)
        for dz in (-0.0085, 0.0085):
            self.add("AccentServer", s.rbox((0.3, 0.005, 0.0125), (-0.045, self.fy - 0.0015, zc + dz), r=0))
        for k in range(4):
            for dz in (-0.008, 0.008):
                led(self.P, 0.14 + k * 0.016, self.fy - 0.004, zc + dz)

    def manager(self, zc, hh):
        """A 1U cable manager: a dark bar with five D-fingers."""
        self.add("AccentServer", s.rbox((0.482, 0.024, hh), (0, self.ry - 0.01, zc), r=0))
        for k in range(5):
            self.add("AccentServer", s.rbox((0.012, 0.024, hh * 0.8), (-0.2 + k * 0.1, self.ry - 0.03, zc), r=0))   # (clear of a door 4 cm out)

    def patch(self, zc, hh):
        """A 1U patch panel (flat plate, 24 sockets baked)."""
        self.add("AccentServer", s.rbox((0.482, 0.008, hh), (0, self.ry - 0.0025, zc), r=0))
        self.det += [shapebake.plate((0.011, 0.011), (-0.2 + k * 0.0175, self.ry - 0.0065, zc), axis="-Y", r=0.002, proud=0.0009)
                     for k in range(24)]

    def shelf(self, zc, hh):
        """A cantilever shelf (a steel tray on the front rails) with a small router standing on it, its lamps."""
        z0 = zc - hh / 2
        self.add("AccentServer", s.rbox((0.45, 0.3, 0.004), (0, self.ry + 0.14, z0 + 0.004), r=0))
        self.add("AccentServer", s.rbox((0.482, 0.006, 0.03), (0, self.ry - 0.0015, z0 + 0.016), r=0))   # its front lip
        self.add("AccentSilver", s.rbox((0.28, 0.2, 0.045), (-0.04, self.ry + 0.12, z0 + 0.0275), r=0.006, seg=1))
        for k in range(5):
            led(self.P, -0.15 + k * 0.022, self.ry + 0.02 - 0.003, z0 + 0.04)


def cords(P, ry, fy, zp, zm, zw, runs):
    """Patch cords from a patch panel's sockets, in a soft loop in front of the manager, into the switch's ports."""
    for xa, xb, sag in runs:
        P["AccentCable"].append(s.tube([(xa, ry - 0.004, zp), (xa, ry - 0.028, zp - 0.012), (xa, ry - sag, zm),
                                        (xb, ry - 0.03, zw + 0.004), (xb, fy + 0.001, zw + 0.0085)], 0.0035, res=0, segments_per=2))


# --------------------------------------------------------------------------- network cabinet

def model_network_cabinet():
    """Half-height 19" network cabinet 0.6 x 0.6 x 1.2, 22U (a Rittal or APC NetShelter floor cabinet): a black powder-
    coated steel frame — base frame on four zinc levelling feet, four corner posts, a top cover with a vent panel and a
    brush cable entry — carrying side panels set 3 mm in (the seam reads as a dark line) with a pressed field and
    louvres, a rear panel, and a front door of toughened glass in a steel frame: hinges at +X, a black swing-handle lock
    at -X, a perforated band across the frame's top. Behind the glass, zinc 19" rails carry a stack: a rack UPS at the
    bottom, 2U and 1U servers, an empty slot, a shelf with a router, two switches under their patch panels with blue
    cords looping over cable managers, blanking plates. Green lamps glow behind the glass (Eye, all under 12 mm).
    What reads from 3-5 m: the black frame round the window, the gear's rhythm of silver and black faces and dark
    lines, the blue cords, the scatter of green lamps, the handle, the shadow under the base on its feet."""
    P = parts_of("Body", "AccentFoot", "AccentHandle", "AccentRail", "AccentServer", "AccentSilver", "AccentBlank",
                 "AccentCable", "AccentKick", "Trim", "Eye")
    det = []
    W, YF, YB = 0.6, -0.27, 0.295        # width, the frame's front (posts' front face), its back
    yc, d = (YF + YB) / 2, YB - YF
    # --- frame (Body: powder-coated steel)
    top = s.rbox((W, d, 0.045), (0, yc, 1.1775), r=0.012, seg=2)                               # top cover 1.155 … 1.2
    s.inset_faces(top, s.facing((0, 0, 1), min_area=0.2, tol=0.95), thickness=0.06, depth=-0.004)   # its pressed field
    P["Body"] += [s.rbox((W, d, 0.05), (0, yc, 0.075), r=0.006, seg=2), top]                   # base frame 0.05 … 0.10
    P["Body"] += [s.rbox((0.04, 0.04, 1.065), (sx * (W / 2 - 0.02), y, 0.6275), r=0.004, seg=1)
                  for sx in (-1, 1) for y in (YF + 0.02, YB - 0.02)]                          # posts 0.095 … 1.16
    for sx in (-1, 1):
        side = s.rbox((0.016, d - 0.07, 1.06), (sx * (W / 2 - 0.011), yc, 0.6275), r=0.005, seg=2)
        s.inset_faces(side, s.facing((sx, 0, 0), min_area=0.3, tol=0.95), thickness=0.05, depth=-0.004)
        P["Body"].append(side)
        side_slots(det, sx * (W / 2 - 0.007), -0.15, 0.17, 0.96, 1.08, axis="X" if sx > 0 else "-X")
        det += shapebake.rivets([(sx * (W / 2 - 0.003), y, z) for y in (-0.2, 0.23) for z in (0.12, 1.13)],
                                "X" if sx > 0 else "-X", r=0.004, h=0.001)
    # the back: a split rear door (two leaves, a seam down the middle), each with its pressed field and a flush handle
    rear = s.rbox((W - 0.07, 0.016, 1.06), (0, YB - 0.012, 0.6275), r=0.005, seg=1)
    s.groove(rear, "X", 0.0, 0.006, 0.003)
    s.inset_faces(rear, s.facing((0, 1, 0), min_area=0.1, tol=0.95), thickness=0.04, depth=-0.004)
    P["Body"].append(rear)
    for sx in (-1, 1):
        P["AccentHandle"].append(s.rbox((0.026, 0.01, 0.12), (sx * 0.035, YB - 0.003, 0.68), r=0.004, seg=1))
    # the roof: louvred vent slots in its pressed field (baked), the brush cable entry sunk into it at the back
    det += [shapebake.plate((0.3, 0.006), (0, -0.14 + k * 0.02, 1.196), axis="Z", r=0.002, proud=0.0008) for k in range(14)]
    P["AccentKick"].append(s.rbox((0.3, 0.05, 0.008), (0, 0.17, 1.196), r=0.003, seg=1))       # brush cable entry
    # --- levelling feet: a zinc hex nut and stem under the base frame, a dark rubber pad
    for sx in (-1, 1):
        for y in (YF + 0.04, YB - 0.04):
            x = sx * (W / 2 - 0.04)
            P["AccentFoot"] += [s.rcyl(0.009, 0.045, (x, y, 0.035), seg=8, r=0),
                                s.rcyl(0.016, 0.012, (x, y, 0.03), seg=6, r=0.0015, bevel_seg=1)]
            P["AccentKick"].append(s.rcyl(0.024, 0.014, (x, y, 0.007), seg=12, r=0.003, bevel_seg=1))
    # --- the front door: a steel frame round toughened glass (2 mm into the posts' front)
    dz0, dz1 = 0.1, 1.155
    zd = (dz0 + dz1) / 2
    door = s.rbox((W - 0.006, 0.02, dz1 - dz0), (0, YF - 0.008, zd), r=0.006, seg=2)
    hole = s.rbox((W - 0.12, 0.1, dz1 - dz0 - 0.17), (0, YF - 0.008, zd - 0.025), r=0.01, seg=1, vertical_only=True)
    door = cut(door, hole, bevel=0.003)
    P["Body"].append(door)
    P["Trim"].append(s.rbox((W - 0.11, 0.006, dz1 - dz0 - 0.16), (0, YF - 0.006, zd - 0.025), r=0.002, seg=1))
    slots(det, -0.2, 0.2, dz1 - 0.07, dz1 - 0.02, YF - 0.018, pitch=0.008)               # the perforated band on top
    for z in (dz0 + 0.12, dz1 - 0.12):                                                    # hinge knuckles at +X
        P["AccentHandle"].append(s.rcyl(0.008, 0.06, (W / 2 - 0.004, YF - 0.012, z), seg=8, r=0))
    # swing-handle lock: a black housing on the stile, the lever lying in it, a zinc key cylinder
    hx = -W / 2 + 0.032
    P["AccentHandle"] += [s.rbox((0.036, 0.012, 0.17), (hx, YF - 0.021, 0.68), r=0.005, seg=1),
                          s.rbox((0.022, 0.014, 0.12), (hx, YF - 0.031, 0.665), r=0.006, seg=1)]
    P["AccentSilver"].append(s.rcyl(0.008, 0.008, (hx, YF - 0.029, 0.745), axis="Y", seg=12, r=0.002, bevel_seg=1))
    # --- the 19" rails (zinc), 5 mm into the base frame and the top cover
    RY = -0.225
    for sx in (-1, 1):
        P["AccentRail"].append(s.rbox((0.02, 0.03, 1.065), (sx * 0.236, RY + 0.015, 0.6275), r=0.002, seg=1))
    # --- the gear, bottom up
    gear = Gear(P, det, RY, 0.38)
    stack = [("ups", 2), ("blank", 1), ("server2u", 2), ("server1u", 1), (None, 1), ("server1u", 1), ("shelf", 3),
             ("blank", 1), ("switch", 1), ("manager", 1), ("patch", 1), ("blank", 1), ("switch", 1), ("manager", 1),
             ("patch", 1), ("blank", 1), ("server1u", 1), ("blank", 2)]
    z, at = 0.108, []
    for kind, n in stack:
        h = n * U
        if kind:
            getattr(gear, kind)(z + h / 2, h - 0.004)
            at.append((kind, z + h / 2))
        z += h
    sw = [zz for k, zz in at if k == "switch"]
    mg = [zz for k, zz in at if k == "manager"]
    pp = [zz for k, zz in at if k == "patch"]
    for i in range(2):
        cords(P, RY, gear.fy, pp[i], mg[i], sw[i],
              ((-0.175, -0.165, 0.034), (-0.12, -0.11, 0.03), (-0.06, -0.05, 0.035), (0.0, -0.005, 0.031), (0.05, 0.04, 0.033))[i:5 - i])
    det.append(shapebake.plate((0.09, 0.022), (0, YF - 0.018, dz0 + 0.04), axis="-Y", r=0.003, proud=0.0009))   # maker's plate
    shapebake.detail("network_cabinet", det, waves=0.0003, wavy=("Body",))
    return export("network_cabinet", P)


# --------------------------------------------------------------------------- UPS

def model_ups_unit():
    """Floor-standing UPS 0.5 x 0.8 x 0.98 (a 10-20 kVA tower like an Eaton 9155 or Riello Sentinel Tower): an anthracite
    powder-coated steel cabinet on a dark plinth with four castors; its side panels split by a seam, each with a pressed
    field and a louvre band at the front; at the front a moulded dark fascia across the top with the LCD (Eye: the game
    shows "power" on it), a keypad and three status lamps, the brand's silver badge; below it the battery bay's
    perforated front panel in a pressed frame, a black quarter-turn lock; at the back two fan grilles and the terminal
    cover. The top is flat to the edge (an item can lie on it).
    What reads from 3-5 m: the dark tower's rounded edges, the band of the fascia with the lit display, the big
    perforated panel with its frame, the seams of the sides, the shadow band of the plinth set in."""
    P = parts_of("Body", "AccentFascia", "AccentGrille", "AccentKey", "AccentHandle", "AccentSilver", "AccentKick",
                 "AccentWheel", "AccentFan", "Eye")
    det = []
    W, YF, YB, TOP = 0.5, -0.36, 0.392, 0.982
    yc = (YF + YB) / 2
    # --- cabinet (Body: powder-coated steel)
    cab = s.rbox((W, YB - YF, TOP - 0.08), (0, yc, (TOP + 0.08) / 2), r=0.012, seg=3)
    for sx in (-1, 1):
        s.inset_faces(cab, s.facing((sx, 0, 0), min_area=0.15, tol=0.95), thickness=0.045, depth=-0.004)
    P["Body"].append(cab)
    for sx in (-1, 1):
        side_slots(det, sx * (W / 2 - 0.004), -0.3, -0.06, 0.16, 0.42, pitch=0.014, axis="X" if sx > 0 else "-X")
        det += shapebake.rivets([(sx * (W / 2), y, z) for y in (-0.33, 0.36) for z in (0.12, 0.94)], "X" if sx > 0 else "-X", r=0.004, h=0.001)
    # --- plinth set 3 cm in, castors under it
    P["AccentKick"].append(s.rbox((W - 0.06, YB - YF - 0.06, 0.06), (0, yc, 0.054), r=0.006, seg=1))   # 0.024 … 0.084
    for sx in (-1, 1):
        for y in (YF + 0.08, YB - 0.08):
            x = sx * (W / 2 - 0.075)
            P["AccentWheel"].append(s.rcyl(0.02, 0.016, (x, y, 0.02), axis="X", seg=12, r=0.004, bevel_seg=1))
            P["AccentKick"].append(s.rbox((0.026, 0.03, 0.012), (x, y - 0.004, 0.034), r=0.003, seg=1))   # the fork's top
    # --- fascia across the top of the front: moulded dark plastic, its face 4 cm proud of the cabinet's front edge
    fz0, fz1 = 0.73, 0.972
    fy0 = YF - 0.035
    fascia = s.rbox((W - 0.012, 0.04, fz1 - fz0), (0, fy0 + 0.02, (fz0 + fz1) / 2), r=0.016, seg=3)
    P["AccentFascia"].append(fascia)
    # the display in its recessed black window, the keypad, the lamps, the badge
    P["AccentKey"].append(s.rbox((0.15, 0.006, 0.08), (-0.05, fy0 - 0.001, 0.885), r=0.004, seg=1))   # display frame
    P["Eye"].append(s.rbox((0.11, 0.006, 0.05), (-0.05, fy0 - 0.003, 0.887), r=0))                    # LCD (picture)
    for k in range(4):
        P["AccentKey"].append(s.rbox((0.022, 0.01, 0.016), (-0.095 + k * 0.03, fy0 - 0.002, 0.815), r=0.004, seg=1))
    for k in range(3):
        led(P, 0.09 + k * 0.025, fy0 - 0.001, 0.9)
    P["AccentSilver"].append(s.rbox((0.1, 0.004, 0.022), (0.115, fy0 - 0.0005, 0.78), r=0.002, seg=1))
    # --- the battery bay's front: a perforated panel in a pressed frame, 5 mm under the fascia (a dark line)
    gz0, gz1 = 0.095, fz0 - 0.006
    panel = s.rbox((W - 0.012, 0.03, gz1 - gz0), (0, YF - 0.013, (gz0 + gz1) / 2), r=0.008, seg=2)
    s.inset_faces(panel, s.facing((0, -1, 0), min_area=0.1, tol=0.95), thickness=0.04, depth=-0.008)
    P["AccentGrille"].append(panel)
    louvres(P, "AccentGrille", -0.198, 0.198, gz0 + 0.05, gz1 - 0.05, YF - 0.02, 16)
    P["AccentHandle"] += [s.rbox((0.03, 0.01, 0.09), (-W / 2 + 0.03, YF - 0.03, 0.5), r=0.004, seg=1),
                          s.rcyl(0.009, 0.01, (-W / 2 + 0.03, YF - 0.035, 0.5), axis="Y", seg=12, r=0.002, bevel_seg=1)]
    # --- the back: the input breakers in a strip and the terminal cover up top, two fans low, a vent grid between
    P["AccentSilver"].append(s.rbox((0.36, 0.012, 0.2), (0, YB + 0.002, 0.74), r=0.006, seg=1))       # terminal cover
    det += shapebake.rivets([(sx * 0.165, YB + 0.008, z) for sx in (-1, 1) for z in (0.66, 0.82)], "Y", r=0.005, h=0.001)
    P["AccentFan"].append(s.rbox((0.3, 0.014, 0.05), (0, YB + 0.003, 0.9), r=0.004, seg=1))            # breaker strip
    P["AccentKey"] += [s.rbox((0.022, 0.012, 0.034), (-0.1 + k * 0.04, YB + 0.01, 0.9), r=0.003, seg=1) for k in range(6)]
    for x in (-0.12, 0.12):
        P["AccentFan"].append(s.rcyl(0.07, 0.012, (x, YB + 0.002, 0.2), axis="Y", seg=20, r=0.003, bevel_seg=1))
        P["AccentFan"].append(s.rcyl(0.025, 0.02, (x, YB + 0.004, 0.2), axis="Y", seg=12, r=0.003, bevel_seg=1))   # its hub
        det += [shapebake.plate((0.12, 0.004), (x, YB + 0.008, 0.2 + dz), axis="Y", r=0.0015, proud=0.0008)
                for dz in (-0.05, -0.035, 0.035, 0.05)]
    slots(det, -0.17, 0.17, 0.33, 0.58, YB, pitch=0.012, axis="Y")
    shapebake.detail("ups_unit", det, waves=0.0003, wavy=("Body",))
    return export("ups_unit", P)


# --------------------------------------------------------------------------- tape library

def model_tape_library():
    """Tape library 1.2 x 0.8 x 1.9, two frames side by side (a Quantum Scalar i6000 or IBM TS4500 base and expansion
    frame): a black powder-coated steel cabinet on a dark plinth, split at the middle where the frames meet; two
    full-height front doors with a dark gap between them, each with a perforated vent field at the bottom and a black
    lever lock at the meeting stiles. The left door has a tall window of tinted glass onto the library: tiers of
    magazines on the back wall full of LTO cartridges standing on end (dark shells, white barcode labels — the look of
    a tape library), a few slots empty, and the robot: a zinc gantry rail across the bay and a grey picker hanging from
    it. The right door carries the operator panel (a touch screen in a tilted black bezel: Eye — the game shows "server"
    on it), the I/O station (a silver mail-slot magazine with its pull), status lamps; the maker's plate up top.
    Behind and at the sides: lift-off panels hung on the frame over dark shadow gaps, screwed round their edges, with
    bolted-on perforated vent fields, pulls and latches; on the base frame the power inlets, the maker's plate, an earth
    stud and two cable glands in the roof.
    What reads from 3-5 m: two tall black doors, the bright window with its stripes of labels, the lit panel, the vent
    fields and the dark plinth band."""
    P = parts_of("Body", "AccentMag", "AccentTape", "AccentLabel", "AccentRobot", "AccentVent", "AccentHandle",
                 "AccentBezel", "AccentSilver", "AccentKick", "Trim", "Eye")
    det = []
    W, YF, YB, TOP = 1.2, -0.36, 0.4, 1.895
    yc = (YF + YB) / 2
    # --- the window's bay inside the left frame (x -0.52 … -0.08, z 0.56 … 1.66, back wall at y -0.04)
    bx0, bx1, bz0, bz1, bay = -0.53, -0.07, 0.55, 1.67, -0.04
    cab = s.rbox((W, YB - YF, TOP - 0.075), (0, yc, (TOP + 0.075) / 2), r=0.014, seg=2)
    s.groove(cab, "X", 0.0, 0.008, 0.004)                         # where the two frames meet
    s.groove(cab, "Z", TOP - 0.03, 0.008, 0.004)                  # the top cap's seam (a cornice all round)
    cab = cut(cab, s.rbox((bx1 - bx0, 0.4, bz1 - bz0), ((bx0 + bx1) / 2, YF - 0.2 + (bay - YF) + 0.0, (bz0 + bz1) / 2), r=0),
              bevel=0.002)
    P["Body"].append(cab)
    P["AccentKick"].append(s.rbox((W - 0.06, YB - YF - 0.05, 0.08), (0, yc + 0.01, 0.038), r=0.006, seg=1))   # plinth -0.002 … 0.078
    det += [shapebake.plate((0.44, 0.008), (sx * 0.3, -0.25 + k * 0.03, TOP), axis="Z", r=0.003, proud=0.0008)
            for sx in (-1, 1) for k in range(16)]                                           # roof vent slots
    # --- doors: two slabs with a 6 mm dark gap, 2 mm into the cabinet's front, a vent field cut low in each
    dz0, dz1 = 0.09, 1.87
    y0, y1 = YF - 0.03, YF + 0.002
    for sx in (-1, 1):
        xc = sx * 0.3
        door = s.rbox((0.594, y1 - y0, dz1 - dz0), (xc, (y0 + y1) / 2, (dz0 + dz1) / 2), r=0.01, seg=2)
        holes = [s.rbox((0.46, 0.1, 0.3), (xc, y0, 0.29), r=0.012, seg=1, vertical_only=True)]
        if sx < 0:
            holes.append(s.rbox((bx1 - bx0 - 0.02, 0.1, bz1 - bz0 - 0.02), ((bx0 + bx1) / 2, y0, (bz0 + bz1) / 2), r=0.016, seg=1, vertical_only=True))
        P["Body"].append(cut(door, *holes, bevel=0.004))
        P["AccentVent"].append(s.rbox((0.47, 0.012, 0.31), (xc, y0 + 0.016, 0.29), r=0.003, seg=1))   # perforated steel behind
        louvres(P, "AccentVent", xc - 0.22, xc + 0.22, 0.15, 0.43, y0 + 0.01, 8)
        # lever lock at the meeting stile: a black housing, its lever; a zinc key
        hx = sx * 0.045
        P["AccentHandle"] += [s.rbox((0.034, 0.012, 0.2), (hx, y0 - 0.004, 1.0), r=0.005, seg=1),
                              s.rbox((0.022, 0.016, 0.15), (hx, y0 - 0.014, 0.985), r=0.007, seg=1)]
        P["AccentSilver"].append(s.rcyl(0.008, 0.008, (hx, y0 - 0.012, 1.085), axis="Y", seg=12, r=0.002, bevel_seg=1))
    # the window's rubber surround on the door face (a lip that gives the window its depth)
    wx0, wx1, wz0, wz1 = bx0 + 0.01, bx1 - 0.01, bz0 + 0.01, bz1 - 0.01
    lip = 0.018
    P["AccentBezel"] += [s.rbox((lip, 0.008, wz1 - wz0 + 2 * lip), (x, y0 + 0.001, (wz0 + wz1) / 2), r=0.003, seg=1) for x in (wx0 - lip / 2 + 0.003, wx1 + lip / 2 - 0.003)]
    P["AccentBezel"] += [s.rbox((wx1 - wx0 + 0.006, 0.0075, lip), ((wx0 + wx1) / 2, y0 + 0.001, z), r=0.003, seg=1) for z in (wz0 - lip / 2 + 0.003, wz1 + lip / 2 - 0.003)]
    # the status light bar across the top of the right door (a strip: under 12 mm high, so a plain glow)
    P["Eye"].append(s.rbox((0.5, 0.012, 0.008), (0.3, y0 + 0.003, TOP - 0.06), r=0))
    # the window's glass, in the door's thickness
    P["Trim"].append(s.rbox((bx1 - bx0, 0.006, bz1 - bz0), ((bx0 + bx1) / 2, YF - 0.016, (bz0 + bz1) / 2), r=0.002, seg=1))
    # --- behind the window: magazine tiers on the back wall, cartridges standing in them with their labels
    pitch, n_slot, cw, step = 0.19, 15, 0.0215, 0.028
    for row in range(5):
        zb = bz0 + 0.06 + row * pitch
        P["AccentMag"].append(s.rbox((bx1 - bx0 + 0.006, 0.12, 0.014), ((bx0 + bx1) / 2, bay - 0.055, zb), r=0))
        P["AccentMag"].append(s.rbox((bx1 - bx0 + 0.006, 0.006, 0.03), ((bx0 + bx1) / 2, bay - 0.113, zb + 0.006), r=0))
        for i in range(n_slot):
            if (row * 5 + i * 3) % 13 == 0:          # an empty slot here and there
                continue
            x = bx0 + 0.034 + i * step
            P["AccentTape"].append(s.rbox((cw, 0.1, 0.102), (x, bay - 0.055, zb + 0.005 + 0.051), r=0))
            P["AccentLabel"].append(s.rbox((0.016, 0.004, 0.072), (x, bay - 0.105, zb + 0.054), r=0))
    # the robot: a zinc gantry rail across the bay (into the side walls), a picker hanging from it, a lamp on it
    zg = bz0 + 0.06 + 3 * pitch - 0.025
    P["AccentRobot"].append(s.rbox((bx1 - bx0 + 0.01, 0.03, 0.03), ((bx0 + bx1) / 2, bay - 0.27, zg), r=0.004, seg=1))
    P["AccentRobot"].append(s.rbox((bx1 - bx0 + 0.01, 0.012, 0.012), ((bx0 + bx1) / 2, bay - 0.27, bz1 - 0.008), r=0.002, seg=1))
    px = bx0 + 0.15
    P["AccentRobot"].append(s.rbox((0.03, 0.012, bz1 - zg), (px, bay - 0.27, (zg + bz1) / 2), r=0.003, seg=1))   # its mast to the top rail
    P["AccentSilver"].append(s.rbox((0.12, 0.13, 0.11), (px, bay - 0.2, zg - 0.068), r=0.01, seg=2))   # picker body
    P["AccentRobot"].append(s.rbox((0.08, 0.045, 0.03), (px, bay - 0.1375, zg - 0.09), r=0.004, seg=1))   # gripper toward the tapes
    led(P, px + 0.04, bay - 0.265, zg - 0.05)
    # --- the right door: operator panel in a tilted bezel, the I/O station, lamps, the maker's plate
    ox, oz = 0.3, 1.47
    tilt = (-6 * DEG, 0, 0)                                   # (its face turned up a little to whoever stands at it)
    bez = s.rbox((0.25, 0.035, 0.18), (0, 0, 0), r=0.01, seg=2)
    s.inset_faces(bez, s.facing((0, -1, 0), min_area=0.02, tol=0.95), thickness=0.02, depth=-0.004)
    scr = s.rbox((0.19, 0.006, 0.125), (0, -0.0165, 0.008), r=0)
    for bm in (bez, scr):
        s.place(bm, (ox, -0.38, oz), tilt)
    P["AccentBezel"].append(bez)
    P["Eye"].append(scr)
    io = s.rbox((0.2, 0.022, 0.36), (ox, y0 - 0.004, 0.97), r=0.007, seg=1)
    s.groove(io, "Z", 0.97 - 0.09, 0.005, 0.0025)
    s.groove(io, "Z", 0.97 + 0.09, 0.005, 0.0025)
    P["AccentSilver"].append(io)
    P["AccentHandle"].append(s.rbox((0.12, 0.012, 0.02), (ox, y0 - 0.019, 0.97 + 0.15), r=0.005, seg=2))
    for k in range(3):
        led(P, ox + 0.07, y0 - 0.015, 0.97 - 0.12 + k * 0.09)
    for k in range(3):
        led(P, 0.13 + k * 0.03, y0, 1.66)
    P["AccentSilver"].append(s.rbox((0.16, 0.004, 0.035), (-0.3, y0, 1.775), r=0.002, seg=1))
    # --- the back and the sides: lift-off panels hung on the frame, each its own folded sheet over a dark shadow gap
    # (AccentKick behind them), screwed round the edge; perforated vent fields bolted on, pulls, latches; the base frame
    # (+X: the viewer's right from the front) carries the power inlets, the maker's plate, an earth stud, cable glands
    pz0, pz1 = 0.101, 1.829
    pzc, ph = (pz0 + pz1) / 2, pz1 - pz0
    P["AccentKick"].append(s.rbox((W - 0.036, 0.006, ph + 0.012), (0, YB + 0.001, pzc), r=0.002, seg=1))
    yp = YB + 0.009                                               # a back panel's middle (0.402 … 0.416)
    for sx in (-1, 1):
        xc = sx * 0.29
        P["Body"].append(s.rbox((0.572, 0.014, ph), (xc, yp, pzc), r=0.006, seg=2))
        for zc, hh in ((1.5, 0.42), (0.36, 0.3)):                # the vent fields: perforated plates 4 mm proud
            P["AccentVent"].append(s.rbox((0.44, 0.008, hh), (xc, yp + 0.008, zc), r=0.004, seg=1))
            slots(det, xc - 0.2, xc + 0.2, zc - hh / 2 + 0.02, zc + hh / 2 - 0.02, yp + 0.012, pitch=0.012, axis="Y")
        P["AccentHandle"].append(s.rbox((0.13, 0.016, 0.032), (xc, yp + 0.012, 1.0), r=0.008, seg=2))       # the pull
        for z in (0.2, 1.75):                                     # quarter-turn latches at the meeting stiles
            P["AccentSilver"].append(s.rcyl(0.011, 0.008, (sx * 0.045, yp + 0.009, z), axis="Y", seg=12, r=0.002, bevel_seg=1))
        det += shapebake.rivets([(xc + dx, yp + 0.007 + 0.0002, z) for dx in (-0.26, 0.26)
                                 for z in (0.13, 0.5, 0.9, 1.3, 1.8)], "Y", r=0.0045, h=0.0009)
    # the base frame's back: a power inlet box with two inlets (and its cords' sockets dark), the maker's plate
    P["AccentBezel"].append(s.rbox((0.17, 0.022, 0.12), (0.43, yp + 0.016, 0.72), r=0.006, seg=2))
    for dx in (-0.04, 0.04):
        P["AccentKick"].append(s.rbox((0.045, 0.006, 0.032), (0.43 + dx, yp + 0.0265, 0.72), r=0.003, seg=1))
    P["AccentSilver"].append(s.rbox((0.12, 0.004, 0.07), (0.2, yp + 0.0075, 1.2), r=0.002, seg=1))
    det += shapebake.rivets([(0.2 + dx, yp + 0.0095 + 0.0002, 1.2 + dz) for dx in (-0.05, 0.05) for dz in (-0.025, 0.025)],
                            "Y", r=0.003, h=0.0006)
    # the roof's cable glands at the back of the base frame, a cut cable stub up out of each
    for x in (0.22, 0.38):
        P["AccentHandle"].append(s.lathe([(0.0, TOP - 0.004), (0.022, TOP - 0.004), (0.022, TOP + 0.008), (0.016, TOP + 0.013),
                                          (0.016, TOP + 0.028), (0.011, TOP + 0.032), (0.0, TOP + 0.032)], seg=12, loc=(x, 0.33, 0)))
        P["AccentHandle"].append(s.rcyl(0.009, 0.022, (x, 0.33, TOP + 0.04), seg=10, r=0.003, bevel_seg=1))
    for sx in (-1, 1):                                            # the side panels
        xs = sx * 0.6
        P["AccentKick"].append(s.rbox((0.006, YB - YF - 0.08, ph + 0.012), (xs + sx * 0.0005, yc + 0.02, pzc), r=0.002, seg=1))
        P["Body"].append(s.rbox((0.012, YB - YF - 0.096, ph), (xs + sx * 0.004, yc + 0.02, pzc), r=0.006, seg=2))
        xo = xs + sx * 0.01                                       # a side panel's face
        P["AccentVent"].append(s.rbox((0.008, 0.5, 0.34), (xo, yc + 0.02, 1.48), r=0.004, seg=1))       # upper vent field
        side_slots(det, xo + sx * 0.004, yc + 0.02 - 0.23, yc + 0.02 + 0.23, 1.33, 1.63, axis="X" if sx > 0 else "-X")
        P["AccentHandle"].append(s.rbox((0.016, 0.13, 0.032), (xo + sx * 0.002, yc + 0.02, 1.0), r=0.008, seg=2))   # lift grip
        det += shapebake.rivets([(xo + sx * 0.0002, yc + 0.02 + dy, z) for dy in (-0.31, 0.31)
                                 for z in (0.13, 0.5, 0.9, 1.3, 1.8)], "X" if sx > 0 else "-X", r=0.0045, h=0.0009)
    # the base frame's side: the earth stud and a dark rating label low by the back
    P["AccentSilver"].append(s.rcyl(0.009, 0.02, (0.61 + 0.006, 0.3, 0.25), axis="X", seg=10, r=0.002, bevel_seg=1))
    P["AccentSilver"].append(s.rbox((0.004, 0.1, 0.06), (0.611, 0.15, 0.25), r=0.002, seg=1))
    shapebake.detail("tape_library", det, waves=0.0002, wavy=("Body",))
    return export("tape_library", P)


# --------------------------------------------------------------------------- video wall

def model_monitor_wall():
    """Video wall 2.4 wide, 2.4 high: six 32" professional displays (3 x 2) from 1.0 to 2.4 m on a freestanding mobile
    stand (a Chief or Peerless video-wall floor stand). Each display: a narrow black bezel frame round its glass (the
    screen — Eye, kept exactly as before: the game puts pictures on it), the slim rear housing tapering back to a VESA
    boss, a steel mounting plate with two vertical straps hooked over the stand's rail. The stand: two black powder-
    coated steel uprights on long channel feet with rubber levelling pads, two horizontal rails, a cross bar low down, a
    cable tray under the bottom row with the video controller box on it, black cables running from the displays down
    into the tray. Screens face Blender -Y; the stand stays within 15 cm either side.
    What reads from 3-5 m: six dark glass panes with thin bezels and dark seams between, the tapered shells in profile,
    the uprights and feet under the wall, the tray and controller."""
    P = parts_of("Body", "AccentFrame", "AccentMount", "AccentFoot", "AccentCable", "AccentBox", "Eye")
    det = []
    screens = []
    for zc in (1.35, 2.05):
        for xc in (-0.8, 0.0, 0.8):
            # the bezel frame round the glass (y -0.03 … -0.01), its field 6 mm in where the glass sits
            bezel = s.rbox((0.795, 0.02, 0.695), (xc, -0.02, zc), r=0.004, seg=2)
            s.inset_faces(bezel, s.facing((0, -1, 0), min_area=0.2, tol=0.95), thickness=0.018, depth=-0.006)
            # the rear housing: a shell tapering from the frame back to the VESA boss
            # the rear: a flat steel back the frame's size, then the electronics' hump stepped back from it, chamfered
            shell = s.rbox((0.78, 0.02, 0.68), (xc, -0.004, zc), r=0.006, seg=1)
            hump = s.rbox((0.6, 0.5, 0.036), (xc, 0.019, zc - 0.02), r=0.014, seg=1, rot=(-math.pi / 2, 0, 0), taper=(0.88, 0.86))
            boss = s.rbox((0.24, 0.014, 0.24), (xc, 0.042, zc), r=0.006, seg=1)
            P["Body"].append(hump)
            P["Body"] += [bezel, shell, boss]
            screens.append(s.rbox((0.74, 0.008, 0.64), (xc, -0.023, zc), r=0.002, seg=1))   # (as before: keep)
            det += shapebake.rivets([(xc + dx, 0.049, zc + dz) for dx in (-0.1, 0.1) for dz in (-0.1, 0.1)], "Y", r=0.006, h=0.0012)
            det.append(shapebake.plate((0.06, 0.03), (xc + 0.18, 0.037, zc - 0.18), axis="Y", r=0.003, proud=0.0009))   # rating label
            # mounting plate and straps down over the rail (steel)
            for dx in (-0.1, 0.1):
                P["AccentMount"].append(s.rbox((0.045, 0.012, 0.42), (xc + dx, 0.053, zc + 0.02), r=0.003, seg=1))
                P["AccentMount"].append(s.rbox((0.045, 0.03, 0.02), (xc + dx, 0.066, zc + 0.045), r=0))   # the hook over the rail
    P["Eye"] = screens
    # the stand: rails behind each row, two uprights, feet, cross bar, the tray
    for zc in (1.35, 2.05):
        P["AccentFrame"].append(s.rbox((2.0, 0.03, 0.08), (0, 0.068, zc), r=0.006, seg=1))
    for x in (-0.8, 0.8):
        up = s.rbox((0.08, 0.05, 2.33), (x, 0.105, 1.205), r=0.008, seg=1)                       # 0.04 … 2.37
        s.groove(up, "X", x, 0.006, 0.003)                                                         # the channel's slot
        P["AccentFrame"].append(up)
        foot = s.rbox((0.1, 0.28, 0.05), (x, 0.0, 0.045), r=0.01, seg=1)                           # 0.02 … 0.07
        P["AccentFrame"].append(foot)
        P["AccentFoot"] += [s.rcyl(0.022, 0.024, (x, y, 0.012), seg=10, r=0.003, bevel_seg=1) for y in (-0.11, 0.11)]
        det += shapebake.rivets([(x + dx, 0.0 + dy, 0.07) for dx in (-0.025, 0.025) for dy in (0.06, 0.1)], "Z", r=0.006, h=0.0015)
    P["AccentFrame"].append(s.rbox((1.62, 0.04, 0.06), (0, 0.105, 0.3), r=0.008, seg=1))          # cross bar (into the uprights)
    tray = s.rbox((1.56, 0.12, 0.05), (0, 0.075, 0.92), r=0.004, seg=1)
    tray = s.boolean(tray, s.rbox((1.5, 0.1, 0.057), (0, 0.075, 0.9315), r=0), "DIFFERENCE")
    s.bevel_edges(tray, 0.002, 1, angle=50)
    P["AccentFrame"].append(tray)
    P["AccentFrame"] += [s.rbox((0.06, 0.07, 0.04), (sx * 0.765, 0.1, 0.92), r=0.003, seg=1) for sx in (-1, 1)]   # its brackets
    P["AccentBox"].append(s.rbox((0.3, 0.09, 0.05), (-0.35, 0.07, 0.926), r=0.006, seg=1))             # controller in the tray
    for k in range(3):
        led(P, -0.47 + k * 0.012, 0.025, 0.93)
    # cables: from the bottom row's backs down into the tray, and from the tray down an upright to the floor
    for x in (-0.62, -0.1, 0.62):
        P["AccentCable"].append(s.tube([(x, 0.03, 1.12), (x + 0.02, 0.045, 1.0), (x + 0.03, 0.06, 0.945)], 0.007, res=1, segments_per=4))
    P["AccentCable"].append(s.tube([(0.7, 0.09, 0.925), (0.82, 0.1, 0.9), (0.848, 0.105, 0.82), (0.848, 0.105, 0.075)], 0.008, res=1, segments_per=4))
    shapebake.detail("monitor_wall", det, waves=0.0002, wavy=("AccentFrame",))
    return export("monitor_wall", P)


MODELS = {
    "network_cabinet": model_network_cabinet,
    "ups_unit": model_ups_unit,
    "tape_library": model_tape_library,
    "monitor_wall": model_monitor_wall,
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
