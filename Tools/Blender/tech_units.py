"""Technical fittings modelled as the things they are: the server room's 42U rack cabinet and the washroom's hand dryer.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/tech_units.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=server_rack,hand_dryer bakes their own maps — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot). Object names are material roles: Body, Accent* (a part of its own material: its name says
which), Eye* (glows). Neither piece opens (no BodyDoor/BodyDrawer parts).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402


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


# --------------------------------------------------------------------------- server rack

U = 0.04445                    # one rack unit
RAIL_Y = -0.47                 # the 19" rails' front face (the gear hangs on it, set back 3 cm behind the frame)
FACE_Y = -0.486                # a server's bezel face
EAR_X = 0.2285                 # the middle of a rack ear (the 19" panel is 0.483 wide)


class Rack:
    """What a unit of gear puts in the rack, by part."""

    def __init__(self):
        self.p = {k: [] for k in ("Body", "AccentRail", "AccentHandle", "AccentServer", "AccentSilver", "AccentBlank",
                                  "AccentCable", "AccentBundle", "AccentKick", "Eye")}
        self.detail = []       # baked only: screws, vent slots
        self.n = 0             # units so far (their lamps and caddies vary by it)

    def add(self, name, *bms):
        self.p[name].extend(bms)

    def led(self, x, z, y=FACE_Y - 0.0045, w=0.006, h=0.006):
        # a light pipe 6 mm square, 3 mm into whatever it sits on (smaller ones flip sign in the gate's float32 volume)
        self.add("Eye", s.rbox((w, 0.008, h), (x, y + 0.001, z), r=0))

    def chassis(self, zc, hh, depth=0.66):
        """The steel box behind a bezel: what an empty slot next to it shows."""
        self.add("AccentServer", s.rbox((0.43, depth, hh), (0, RAIL_Y + depth / 2, zc), r=0))

    def ears(self, zc, hh, part, handles):
        """The rack ears screwed to the rails (2 mm into them); on 2U and up a pull handle on each."""
        for sx in (-1, 1):
            self.add(part, s.rbox((0.03, 0.008, hh), (sx * EAR_X, RAIL_Y - 0.002, zc), r=0))
            if handles:   # (square: the baked maps round the small parts' edges)
                self.add("AccentHandle", s.rbox((0.014, 0.018, min(hh * 0.62, 0.075)), (sx * EAR_X, RAIL_Y - 0.013, zc), r=0))
            dz = hh / 2 - 0.009
            self.detail += shapebake.rivets([(sx * EAR_X, RAIL_Y - 0.0062, zc + k * dz) for k in (-1, 1)], "-Y", r=0.0035, h=0.0009)

    def bezel(self, zc, hh, part, width=0.44):
        self.add(part, s.rbox((width, 0.02, hh), (0, FACE_Y + 0.01, zc), r=0))

    def vents(self, x0, x1, zc, hh, pitch=0.009):
        """Baked: the slots of a perforated vent panel (ribs standing a hair proud)."""
        n = max(1, int((hh - 0.012) / pitch))
        for k in range(n):
            z = zc - (n - 1) * pitch / 2 + k * pitch
            self.detail.append(shapebake.plate((x1 - x0, 0.0035), ((x0 + x1) / 2, FACE_Y - 0.0004, z), axis="-Y", r=0.0015, proud=0.0008))

    # ---- kinds of gear (zc: middle, hh: height less the 4 mm gap that draws the dark line between units)

    def server2u(self, zc, hh, face="AccentServer"):
        """A 2U server: black bezel (one silver), eight 2.5" drive caddies standing on end in a dark bay, a vent, power
        button; its lamps at one of a few places (not every unit alike)."""
        self.n += 1
        self.chassis(zc, hh)
        self.bezel(zc, hh, face)
        self.ears(zc, hh, face, True)
        self.add("AccentServer", s.rbox((0.252, 0.006, hh - 0.014), (-0.07, FACE_Y - 0.0005, zc), r=0))
        for k in range(8):
            x = -0.07 - 0.252 / 2 + 0.0315 * (k + 0.5)
            self.add("AccentSilver", s.rbox((0.027, 0.005, hh - 0.022), (x, FACE_Y - 0.004, zc), r=0))
        lx = (0.165, 0.19, 0.08)[self.n % 3]
        self.add("AccentSilver", s.rbox((0.012, 0.008, 0.012), (lx, FACE_Y - 0.002, zc - 0.012), r=0))   # power button
        self.led(lx, zc + 0.008)
        if self.n % 2:
            self.led(lx, zc + 0.022)
        self.vents(0.1 if lx == 0.08 else 0.075, 0.14 if lx != 0.19 else 0.17, zc, hh)

    def server2u_silver(self, zc, hh):
        self.server2u(zc, hh, "AccentSilver")

    def server1u(self, zc, hh):
        """A 1U server: black bezel, four 2.5" caddies lying flat, a status lamp, a vent."""
        self.chassis(zc, hh)
        self.bezel(zc, hh, "AccentServer")
        self.ears(zc, hh, "AccentServer", False)
        self.n += 1
        left = self.n % 2 == 0                          # the lamps at the left on every other one, the caddies moved over
        for k in range(4):
            x = -0.165 + k * 0.074 + (0.035 if left else 0.0)
            self.add("AccentSilver", s.rbox((0.068, 0.005, hh - 0.016), (x, FACE_Y - 0.0015, zc), r=0))
        lx = -0.195 if left else 0.19
        self.led(lx, zc + 0.007)
        self.led(lx, zc - 0.007)
        self.vents(0.14, 0.18, zc, hh, pitch=0.008)

    def storage(self, zc, hh):
        """A 4U disk shelf: twelve 3.5" caddies in three rows, each with its lamp; pull handles."""
        self.chassis(zc, hh)
        self.bezel(zc, hh, "AccentServer")
        self.ears(zc, hh, "AccentServer", True)
        rows = 3
        ch = (hh - 0.024) / rows
        for r in range(rows):
            z = zc - hh / 2 + 0.012 + ch * (r + 0.5)
            for k in range(4):
                x = -0.162 + k * 0.108
                self.add("AccentSilver", s.rbox((0.1, 0.006, ch - 0.007), (x, FACE_Y - 0.002, z), r=0))
                self.led(x + 0.04, z, y=FACE_Y - 0.0055)
        # (the screws of each caddy's lever, baked)
        self.detail += shapebake.rivets([(-0.162 + k * 0.108 - 0.04, FACE_Y - 0.005, zc - hh / 2 + 0.012 + ch * (r + 0.5))
                                         for r in range(rows) for k in range(4)], "-Y", r=0.0025, h=0.0007)

    def ups(self, zc, hh):
        """A 3U UPS at the bottom (the heavy thing): black front, a silver panel with its green display and buttons, vents."""
        self.chassis(zc, hh, depth=0.6)
        self.bezel(zc, hh, "AccentServer")
        self.ears(zc, hh, "AccentServer", True)
        self.add("AccentSilver", s.rbox((0.13, 0.006, 0.07), (0.1, FACE_Y - 0.002, zc + 0.01), r=0.003, seg=1))
        self.add("Eye", s.rbox((0.07, 0.005, 0.026), (0.085, FACE_Y - 0.0045, zc + 0.02), r=0))
        for k in range(3):
            self.add("AccentServer", s.rbox((0.012, 0.008, 0.01), (0.075 + k * 0.025, FACE_Y - 0.005, zc - 0.014), r=0))
        self.vents(-0.19, 0.0, zc, hh, pitch=0.011)

    def blank(self, zc, hh):
        """A blanking plate across the whole 19" width (3 mm into the rails), a pressed rib along it."""
        self.add("AccentBlank", s.rbox((0.482, 0.006, hh), (0, RAIL_Y - 0.0015, zc), r=0))
        self.detail.append(shapebake.plate((0.38, 0.008), (0, RAIL_Y - 0.0047, zc), axis="-Y", r=0.003, proud=0.0009))
        for sx in (-1, 1):
            self.detail += shapebake.rivets([(sx * EAR_X, RAIL_Y - 0.0047, zc)], "-Y", r=0.0035, h=0.0009)

    def switch(self, zc, hh):
        """A 1U network switch: light-grey front, two rows of ports (dark strips), port and status lamps on the right."""
        self.chassis(zc, hh, depth=0.3)
        self.bezel(zc, hh, "AccentSilver")
        self.ears(zc, hh, "AccentSilver", False)
        for dz in (-0.0085, 0.0085):
            self.add("AccentServer", s.rbox((0.3, 0.005, 0.0125), (-0.045, FACE_Y - 0.0015, zc + dz), r=0))
        for k in range(4):
            for dz in (-0.008, 0.008):
                self.led(0.14 + k * 0.016, zc + dz)

    def manager(self, zc, hh):
        """A 1U horizontal cable manager: a dark bar with five D-fingers the patch cords pass between."""
        self.add("AccentServer", s.rbox((0.482, 0.024, hh), (0, RAIL_Y - 0.01, zc), r=0))
        for k in range(5):
            self.add("AccentServer", s.rbox((0.012, 0.03, hh * 0.8), (-0.2 + k * 0.1, RAIL_Y - 0.033, zc), r=0))

    def patch(self, zc, hh):
        """A 1U patch panel (flat plate, 24 sockets baked)."""
        self.add("AccentServer", s.rbox((0.482, 0.008, hh), (0, RAIL_Y - 0.0025, zc), r=0))
        self.detail += [shapebake.plate((0.011, 0.011), (-0.2 + k * 0.0175, RAIL_Y - 0.0068, zc), axis="-Y", r=0.002, proud=0.0009)
                        for k in range(24)]


STACK = [("ups", 3), ("blank", 1), ("storage", 4), ("server2u", 2), ("server2u_silver", 2), ("server1u", 1), ("server1u", 1),
         ("blank", 2), ("server2u", 2), (None, 2), ("server1u", 1), ("server1u", 1), ("storage", 4), ("blank", 1),
         ("server2u", 2), ("server1u", 1), ("blank", 4), ("switch", 1), ("manager", 1), ("patch", 1), ("blank", 2)]


def model_server_rack():
    """42U server rack cabinet 0.7 x 1.0 x 2.0 (the footprint as before: Furnisher knows it), front door taken off as
    in most server rooms. A black powder-coated steel cabinet: base frame, four corner posts, side panels set 3 mm in
    (the seam reads as a dark line) with a pressed field and a flush latch, a rear door with its handle, a top cover and a
    front header with the maker's plate; a dark plinth 3 cm in. Inside, two bright zinc 19" rails set 3 cm behind the
    frame carry a stack of gear of different heights — a UPS at the bottom, disk shelves with grids of 3.5" caddies, 2U
    servers with silver bezels and 2.5" caddies, 1U servers, blanking plates, two empty slots, a switch, a cable manager
    and a patch panel at the top with blue patch cords looping down to the switch; a cable bundle runs down each side
    channel. Many small green lamps (Eye: the game makes them glow — RackLights).
    What reads from 3-5 m: the dark cabinet framing the brighter gear, the rhythm of unit heights with dark lines
    between, silver vs black faces, the caddy grids, the scatter of green lamps, the blue cords and the side bundles,
    the shadow band of the plinth."""
    R = Rack()
    W, BACK = 0.70, 0.50
    # --- cabinet (Body: powder-coated steel)
    body = [s.rbox((W, 1.0, 0.05), (0, 0, 0.095), r=0.006, seg=2),                       # base frame 0.07 … 0.12
            s.rbox((W, 1.0, 0.045), (0, 0, 1.9775), r=0.012, seg=2)]                     # top cover 1.955 … 2.0
    body += [s.rbox((0.045, 0.045, 1.845), (sx * (W / 2 - 0.0225), sy * (BACK - 0.0225), 1.0375), r=0.004, seg=1)
             for sx in (-1, 1) for sy in (-1, 1)]                                         # corner posts (5 mm into both)
    for sx in (-1, 1):
        side = s.rbox((0.018, 0.92, 1.82), (sx * (W / 2 - 0.012), 0, 1.0375), r=0.006, seg=2)   # 3 mm in from the posts
        s.inset_faces(side, s.facing((sx, 0, 0), min_area=0.5, tol=0.95), thickness=0.07, depth=-0.004)
        body.append(side)
        R.add("AccentHandle", s.rbox((0.008, 0.028, 0.13), (sx * (W / 2 - 0.0035), -0.36, 1.05), r=0.003, seg=1))   # flush latch
        R.add("AccentServer", s.rbox((0.006, 0.05, 0.18), (sx * (W / 2 - 0.0055), -0.36, 1.05), r=0.003, seg=1))   # in its black cup
    body.append(s.rbox((0.616, 0.06, 0.08), (0, -BACK + 0.03, 1.915), r=0.006, seg=2))   # front header 1.875 … 1.955
    rear = s.rbox((0.616, 0.022, 1.82), (0, BACK - 0.014, 1.0375), r=0.006, seg=1)        # rear door between the posts
    s.inset_faces(rear, s.facing((0, 1, 0), min_area=0.5, tol=0.95), thickness=0.06, depth=-0.005)
    body.append(rear)
    R.add("AccentHandle", s.rbox((0.03, 0.012, 0.16), (-0.25, BACK - 0.004, 1.05), r=0.004, seg=1))  # rear swing handle (flush: the back meets a wall)
    R.add("AccentSilver", s.rbox((0.11, 0.006, 0.028), (0, -BACK - 0.001, 1.915), r=0.002, seg=1))  # maker's plate
    body.append(s.rbox((0.42, 0.6, 0.014), (0, -0.05, 1.999), r=0.004, seg=1))         # raised vent panel on the roof
    R.add("Body", *body)
    # --- plinth and the cable entry on top (AccentKick: dark plastic / brush)
    R.add("AccentKick", s.rbox((W - 0.06, 0.94, 0.074), (0, 0, 0.036), r=0.004, seg=1),
          s.rbox((0.4, 0.08, 0.008), (0, 0.36, 1.998), r=0.003, seg=1))                    # (2 mm into the cover's top)
    # --- 19" rails (zinc steel), 2 cm into the base and the header
    for sx in (-1, 1):
        R.add("AccentRail", s.rbox((0.02, 0.03, 1.775), (sx * 0.236, RAIL_Y + 0.015, 1.0075), r=0.002, seg=1))
    # --- the gear
    z = 0.125
    zs = {}
    for kind, n in STACK:
        h = n * U
        if kind:
            getattr(R, kind)(z + h / 2, h - 0.004)
            zs[kind] = z + h / 2
        z += h
    # --- patch cords: from the patch panel's sockets, out over the manager, down into the switch's ports
    zp, zm, zw = zs["patch"], zs["manager"], zs["switch"]
    # (each hangs in a soft loop in front of the manager, between two of its fingers, and turns back into its port)
    for xa, xb, sag in ((-0.175, -0.165, 0.05), (-0.13, -0.12, 0.042), (-0.075, -0.06, 0.05), (-0.03, -0.02, 0.044),
                        (0.025, 0.01, 0.048), (0.07, 0.05, 0.04)):
        R.add("AccentCable", s.tube([(xa, RAIL_Y - 0.004, zp), (xa, RAIL_Y - 0.03, zp - 0.012), (xa, RAIL_Y - sag, zm),
                                     (xb, RAIL_Y - 0.032, zw + 0.004), (xb, FACE_Y + 0.001, zw + 0.0085)],
                                    0.0035, res=1, segments_per=2))
    # --- bundles down the side channels (between the rails and the side panels), into the floor at the back
    # (a thick one down the left to the floor, a short one on the right that turns back into the rack at 1.2 m)
    for sx, rad, path in ((-1, 0.021, ((-0.42, 1.87), (-0.432, 1.45), (-0.426, 0.9), (-0.432, 0.5), (-0.36, 0.17), (-0.2, 0.125))),
                          (1, 0.014, ((-0.42, 1.87), (-0.43, 1.5), (-0.4, 1.25), (-0.25, 1.17)))):
        x = sx * 0.274
        R.add("AccentBundle", s.tube([(x, y, zz) for y, zz in path], rad, res=1, segments_per=2))
        # hook-and-loop ties round the bundle, every 40 cm (black)
        R.add("AccentServer", *[s.rbox((rad * 2 + 0.006, rad * 2 + 0.006, 0.012), (x, -0.43, zt), r=0) for zt in (0.6, 1.0, 1.4) if zt > path[-1][1] + 0.2])
    # baked only: screws of the side panels and the rear door, louvres in the header
    for sx, axis in ((-1, "-X"), (1, "X")):
        R.detail += shapebake.rivets([(sx * (W / 2 - 0.003), y, zz) for y in (-0.42, 0.42) for zz in (0.18, 1.0, 1.9)], axis, r=0.004, h=0.001)
    R.detail += [shapebake.plate((0.3, 0.005), (0, -BACK - 0.0004, 1.885 + k * 0.012), axis="-Y", r=0.002, proud=0.0009) for k in range(3)]
    R.detail += [shapebake.plate((0.36, 0.008), (0, -0.3 + k * 0.025, 2.0064), axis="Z", r=0.003, proud=0.0008) for k in range(21)]   # roof vent slots
    shapebake.detail("server_rack", R.detail, waves=0.0004, wavy=("Body",))
    return export("server_rack", R.p)


# --------------------------------------------------------------------------- hand dryer

def model_hand_dryer():
    """Wall-mounted hand dryer, 0.28 x 0.18 x 0.29, hung at 1.1 … 1.4 (as before: the use point is 1.2 m up, 12 cm out).
    A white enamelled steel cover pressed in one piece: full depth across its round top, then its front slopes back
    some 15° towards the bottom (the wedge of a dryer seen from the side), a parting line 4 cm over its bottom edge
    where the cover meets its base ring. It sits on a dark ABS back plate a few mm bigger all round with the same
    rounded corners (the dark line against the tiles). Under the belly a chrome air nozzle on a collar points down,
    the smoked lens of the hand sensor beside it, the intake grille behind it; a green lamp on the front (Eye: lit
    while it runs — HandDryer.Led); tamper screws on the sides and the maker's badge are baked. What reads: the soft
    white wedge catching the lamp along its top, the dark rim, the bright nozzle with its shadow below."""
    back = 0.082                                                           # the cover's back face (4 mm into the plate)
    parts = {}
    # the back plate: a rounded rectangle in the wall's plane (y 0.079 … 0.099), corners like the cover's
    plate = s.loft([(-0.01, 0.149, 0.156, 4.0), (0.01, 0.149, 0.156, 4.0)], seg=32)
    s.bevel_edges(plate, 0.004, 1, angle=40)
    s.place(plate, (0, 0.089, 1.251), (math.pi / 2, 0, 0))
    parts["AccentBack"] = [plate]
    # (z, half width, half depth, roundness, x, y): the front at y - b, the back past the plate
    rings = [(1.108, 0.112, 0.06, 3.2, 0, 0.03), (1.13, 0.128, 0.065, 3.2, 0, 0.02), (1.2, 0.136, 0.075, 3.2, 0, 0.01),
             (1.27, 0.139, 0.086, 3.2, 0, 0.003), (1.33, 0.139, 0.09, 3.2, 0, 0.002), (1.375, 0.134, 0.088, 3.2, 0, 0.006),
             (1.395, 0.124, 0.07, 3.2, 0, 0.014)]
    shell = s.loft(rings, seg=36, round_caps=0.012)
    s.groove(shell, "Z", 1.148, 0.005, 0.003)                               # the parting line
    shell = s.boolean(shell, s.rbox((0.4, 0.3, 0.5), (0, back - 0.15, 1.25), r=0), "INTERSECT")   # flat back on the plate
    s.bevel_edges(shell, 0.004, 2, angle=40)
    parts["Body"] = [shell]
    # the nozzle under the belly, on a collar, pointing down (chrome)
    # (2026-12-14: forward and bigger — under the belly at r 3 cm the critic saw nothing of it from 2–4 m; now its front
    # stands 3 cm ahead of the cover's bottom edge, the bright ring a dryer is known by)
    nz_y = -0.02
    parts["AccentNozzle"] = [s.lathe([(0.0, 1.114), (0.043, 1.114), (0.044, 1.108), (0.04, 1.103), (0.036, 1.098),
                                      (0.033, 1.072), (0.0335, 1.058), (0.036, 1.053), (0.036, 1.042), (0.0, 1.042)],
                                     seg=24, loc=(0, nz_y, 0))]
    # the sensor lens beside the nozzle, the intake grille behind it (dark)
    parts["AccentGlass"] = [s.rbox((0.036, 0.024, 0.008), (0.07, 0.012, 1.111), r=0.004, seg=1),   # (inside the belly's rounded edge: at x 0.102 it stuck out - review)
                            s.rbox((0.15, 0.036, 0.008), (0, 0.057, 1.111), r=0.003, seg=1),
                            # the maker's badge, a dark moulded plate on the front (it was baked only: gone at 2 m)
                            s.rbox((0.09, 0.008, 0.024), (-0.02, -0.088, 1.3), r=0.003, seg=1)]
    parts["Eye"] = [s.rbox((0.014, 0.01, 0.008), (0.075, -0.081, 1.3), r=0.002, seg=1)]      # (a slot lamp: a tiny round one flips in the gate)
    # baked only: tamper screws on the sides, the intake's slots, the maker's badge
    det = []
    for sx, axis in ((-1, "-X"), (1, "X")):
        det += shapebake.rivets([(sx * 0.1355, 0.035, 1.19), (sx * 0.1388, 0.035, 1.33)], axis, r=0.0045, h=0.001)
    det += [shapebake.plate((0.13, 0.004), (0, 0.045 + k * 0.008, 1.1072), axis="-Z", r=0.0015, proud=0.0008) for k in range(4)]
    shapebake.detail("hand_dryer", det, waves=0.0002, wavy=("Body",))
    return export("hand_dryer", parts)


MODELS = {
    "server_rack": model_server_rack,
    "hand_dryer": model_hand_dryer,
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
