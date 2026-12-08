"""The security terminals (SecurityTerminal): the robots' control console (hacking robots from afar, the cameras) and the
storage door's access station — two looks that must never be mistaken for each other.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/terminals.py -- Assets/_Game/Art/Models
      (writes Props/terminal_console.fbx and Props/terminal_access.fbx)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z: the operator's side), z up, origin on the floor
in the middle of the footprint (a desk's: 1.6 x 0.8 — both replace a desk of the plan). Parts: Body (the furniture),
Accent (keys, stands, trims), Eye (the buttons and lamps: SecurityTerminal tints them by the terminal's kind), EyeScreen
(the monitors' screens, each UV-mapped 0..1 on its own: SecurityTerminal shows the kind's picture on them). The console's
monitors are parts of their own — BodyMonitors (the cases), AccentMonitors (feet and necks): with the screens they are
what a player's body goes through (PassableForPlayers: they stood in the way into the duct over the desk).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rooms2_special as rs  # noqa: E402  (export(), torus())
import keyboard  # noqa: E402
import kitchen  # noqa: E402  (door_panel, gasket)
import shapebake  # noqa: E402
import rooms_fun as rf  # noqa: E402  (cut_box)
import shapes as s  # noqa: E402

DESK_TOP = 0.76


def screen_uvs(obj, frames):
    """Each screen's own 0..1 UVs: a vertex takes the frame (centre, right, up, width, height) of the nearest screen."""
    from mathutils import Vector
    me = obj.data
    uv = me.uv_layers.active.data
    for loop in me.loops:
        p = obj.matrix_world @ me.vertices[loop.vertex_index].co
        c, r, u, w, h = min(frames, key=lambda f: (p - Vector(f[0])).length)
        d = p - Vector(c)
        uv[loop.index].uv = (d.dot(Vector(r)) / w + 0.5, d.dot(Vector(u)) / h + 0.5)


def _monitor(cx, cy, yaw, body, accent, eye, w=0.54, h=0.33, frames=None):
    """A flat monitor on a stand, its screen to -Y turned by yaw (degrees, about z) round its own stand."""
    a = math.radians(yaw)
    fx, fy = math.sin(a), -math.cos(a)              # the screen's facing in plan
    z = DESK_TOP + 0.13 + h / 2
    rot = (math.radians(-6), 0, a)                  # tipped back a little
    accent.append(s.rbox((0.22, 0.16, 0.012), (cx, cy, DESK_TOP + 0.006), r=0.006, seg=1, rot=(0, 0, a)))   # foot
    accent.append(s.rcyl(0.018, 0.13, (cx, cy, DESK_TOP + 0.075), seg=10, r=0.004))                           # neck
    body.append(s.rbox((w, 0.035, h), (cx, cy, z), r=0.008, seg=2, rot=rot))                                    # the case
    # the screen: 4 mm proud of the case's front, inside its bezel
    centre = (cx + fx * 0.0195, cy + fy * 0.0195, z)
    eye.append(s.rbox((w - 0.04, 0.004, h - 0.04), centre, r=0.002, seg=1, rot=rot))
    if frames is not None:
        frames.append((centre, (-fy, fx, 0.0), (0.0, 0.0, 1.0), w - 0.04, h - 0.04))  # right: the viewer's, looking at it


def model_terminal_console():
    """The robots' control console: a steel desk on two pedestals of open shelf niches (no doors or drawers: nothing in
    it opens, and one sees at once the niches are empty), three monitors in an arc at its back, a keyboard (part of the
    console, not a loose one), a console panel of chunky buttons and a joystick to the right, a cable trunk at the back;
    screens in one Eye part."""
    body, accent, eye, screens, frames = [], [], [], [], []
    cases, stands = [], []                          # the monitors: parts of their own (a player's body goes through them)
    body.append(s.rbox((1.6, 0.8, 0.04), (0, 0, DESK_TOP - 0.02), r=0.01, seg=2))                  # top
    z0, z1 = 0.01, DESK_TOP - 0.05                  # the pedestals (as they were: meshfix seats the top on them)
    for x in (-0.58, 0.58):
        pedestal = s.rbox((0.42, 0.72, z1 - z0), (x, 0.02, (z0 + z1) / 2), r=0.012, seg=2)
        # two open niches each, one over the other: 30 mm sides, a 40 mm shelf between them, a 30 mm back
        niches = [s.rbox((0.36, 0.75, zt - zb), (x, -0.025, (zb + zt) / 2), r=0.0) for zb, zt in ((0.06, 0.345), (0.385, 0.675))]
        body.append(rf.cut_box(pedestal, niches, bevel=0.004))
    body.append(s.rbox((0.74, 0.02, 0.4), (0, 0.36, 0.42), r=0.004, seg=1))                         # modesty panel
    for x, y, yaw in ((-0.5, 0.18, -22), (0.0, 0.24, 0), (0.5, 0.18, 22)):
        _monitor(x, y, yaw, cases, stands, screens, frames=frames)
    keyboard.add("Keys", (-0.1, -0.2, DESK_TOP - 0.0005), mouse=0.0)
    # the console panel: a sloped box with buttons and a joystick
    body.append(s.rbox((0.3, 0.22, 0.06), (0.5, -0.2, DESK_TOP + 0.03), r=0.01, seg=2, rot=(math.radians(12), 0, 0)))
    for k in range(3):
        for j in range(2):
            eye.append(s.rcyl(0.018, 0.012, (0.42 + k * 0.06, -0.24 + j * 0.06, DESK_TOP + 0.066 + j * 0.012), seg=10, r=0.003))
    accent.append(s.rcyl(0.025, 0.02, (0.6, -0.17, DESK_TOP + 0.075), seg=12, r=0.005))
    accent.append(s.rcyl(0.008, 0.07, (0.6, -0.17, DESK_TOP + 0.11), seg=8, r=0.002))
    accent.append(s.ball(0.02, (0.6, -0.17, DESK_TOP + 0.15), seg=10))
    accent.append(s.rbox((1.2, 0.06, 0.06), (0, 0.37, DESK_TOP - 0.09), r=0.01, seg=1))           # cable trunk under the top
    s.part("Body", body)
    s.part("Accent", accent)
    s.part("Eye", eye)
    s.part("BodyMonitors", cases)
    s.part("AccentMonitors", stands)
    screen_uvs(s.part("EyeScreen", screens), frames)
    return rs.export("terminal_console")


def model_terminal_access():
    """The storage door's access station: a steel kiosk on a broad foot — a column, a broad angled head that is nearly
    all screen (it shows what the station is for: the storeroom's door, locked or open — Tools/Art/generate_screens.py;
    the screen has the picture's own 16:10, so nothing is stretched), a card reader under it, a striped warning collar
    and a beacon on top; the reader's light and the beacon in one Eye part (red locked, green open)."""
    body, accent, eye = [], [], []
    body.append(s.rbox((0.62, 0.5, 0.06), (0, 0.05, 0.03), r=0.02, seg=2))                         # foot
    body.append(s.rbox((0.3, 0.24, 1.0), (0, 0.08, 0.56), r=0.03, seg=3, taper=(0.85, 0.85)))      # column
    accent.append(s.rbox((0.32, 0.26, 0.06), (0, 0.08, 0.2), r=0.01, seg=1))                       # collar (the stripes are its material)
    tilt = (math.radians(-35), 0, 0)
    head_z = 1.14
    body.append(s.rbox((0.58, 0.12, 0.48), (0, 0.0, head_z), r=0.03, seg=3, rot=tilt))             # the head
    # its face looks up and to the operator: a thing at (dx, dz) on the face (dz up its slope), d thick, stands proud of it
    th = math.radians(-35)

    def face(dz, w, h, d, dx=0.0, sink=0.0):
        y, z = -0.06 - d / 2 + sink, dz                              # in the head's own frame (front face at y = -0.06)
        yy, zz = y * math.cos(th) - z * math.sin(th), y * math.sin(th) + z * math.cos(th)
        return s.rbox((w, d, h), (dx, yy, head_z + zz), r=0.004, seg=1, rot=tilt)
    sw, sh, sz = 0.496, 0.31, 0.05                                                                  # the screen: 16:10
    accent.append(face(sz, sw + 0.03, sh + 0.03, 0.012, sink=0.006))                                # its bezel (sunk: no face shares a plane)
    screen = face(sz, sw, sh, 0.012, sink=0.002)
    y0, z0 = -0.06 - 0.004, sz
    frame = ((0.0, y0 * math.cos(th) - z0 * math.sin(th), head_z + y0 * math.sin(th) + z0 * math.cos(th)),
             (1.0, 0.0, 0.0), (0.0, -math.sin(th), math.cos(th)), sw, sh)
    accent.append(face(-0.175, 0.2, 0.05, 0.024, sink=0.004))                                       # card reader, under the screen
    eye.append(face(-0.175, 0.13, 0.008, 0.03, sink=0.003))                                         # its slot light
    accent.append(s.rcyl(0.055, 0.05, (0, 0.1, head_z + 0.27), seg=16, r=0.008))                   # beacon base
    eye.append(s.ball(0.065, (0, 0.1, head_z + 0.335), seg=16, scale=(1, 1, 0.9)))                 # beacon
    s.part("Body", body)
    s.part("Accent", accent)
    s.part("Eye", eye)
    screen_uvs(s.part("EyeScreen", [screen]), [frame])
    return rs.export("terminal_access")


def _clip(poly, x0, x1, z0, z1):
    """A polygon (x, z) cut to a rectangle (Sutherland–Hodgman)."""
    def cut(pts, inside, cross):
        out = []
        for k, p in enumerate(pts):
            q = pts[k - 1]
            if inside(p):
                if not inside(q):
                    out.append(cross(q, p))
                out.append(p)
            elif inside(q):
                out.append(cross(q, p))
        return out

    def at_x(x):
        return lambda a, b: (x, a[1] + (b[1] - a[1]) * (x - a[0]) / (b[0] - a[0]))

    def at_z(z):
        return lambda a, b: (a[0] + (b[0] - a[0]) * (z - a[1]) / (b[1] - a[1]), z)
    for inside, cross in ((lambda p: p[0] >= x0, at_x(x0)), (lambda p: p[0] <= x1, at_x(x1)),
                          (lambda p: p[1] >= z0, at_z(z0)), (lambda p: p[1] <= z1, at_z(z1))):
        poly = cut(poly, inside, cross) if poly else poly
    return poly


def _face_plate(outline, y_back, thick):
    """A flat plate on a front face (looking -Y): the outline in (x, z), counter-clockwise as seen from the front,
    its back at y_back, `thick` proud of it."""
    bm = rs.prism([(x, z) for x, z in outline], 0.0, thick)          # in XY, up +Z
    # +90° about X: (x, y, z) → (x, -z, y) — the outline stands up, the plate grows toward the front (-Y)
    return s.place(bm, (0, y_back, 0), (math.pi / 2, 0, 0))


def overload_terminal_parts():
    """A charging room's overload terminal (TerminalKind.Overload): the room's charge controller — a computer on a steel
    pedestal whose screen looks into the charging room (SecurityTerminal shows its live picture there) and, on the
    pedestal's control panel under it, one big power dial: 0 % to 200 % (Level.ChargePower), 100 % straight up.

    What the real thing is: an industrial control station — a powder-coated pedestal on a dark plinth, a steel-framed
    monitor on a short column, a recessed control panel with a large black knob on a skirt, a printed scale round it
    (here: ticks every 10 %, green to 100 %, amber to 180 %, red to 200 %), pilot lamps and a yellow charging badge with
    a bolt. What reads from 3-5 m:
      - the lit screen over the pedestal (a picture of robots on docks: what the terminal is for);
      - the black knob with its white pointer on the dark panel, and the green-amber-red arc round it;
      - the yellow bolt badge and the lamps (glowing in the terminal's colour);
      - the black conduit from its back into the floor.

    Game contract: stands in a kiosk's place (0.6 x 0.6 about its origin: LevelLayout.KioskTerminals), front to Blender
    -Y (Unity +Z), origin on the floor in the middle; the panel is upright, so the dial turns about the terminal's
    forward axis. Parts: BodyConsole (pedestal, monitor case), Accent*/Trim* by material (AssetBuilder.Surfaces
    PartSurfaces "Terminal/…"), BodyDialKnob + AccentDialLine (the dial: every part named …Dial… turns about the knob's
    middle — SecurityTerminal.PoseDial; modelled at 100 %), Eye (lamps: SecurityTerminal tints them), EyeScreen (the
    screen, UVs 0..1: the room's picture). Made the way baked_props.py expects (one asset later): returns
    ({part: [bmesh]}, the bake's detail)."""
    parts = {k: [] for k in ("BodyConsole", "AccentPlinth", "AccentPanel", "AccentBezel", "BodyDialKnob", "AccentDialLine",
                             "AccentTicks", "AccentScaleGreen", "AccentScaleAmber", "AccentScaleRed", "AccentBolt",
                             "AccentMark", "AccentCable", "TrimSteel", "Eye", "EyeScreen")}
    det, frames = [], []
    W, D, TOP = 0.54, 0.42, 0.95
    FRONT = -D / 2 + 0.03                                       # the pedestal's front (it stands 3 cm back)
    parts["AccentPlinth"].append(s.rbox((W - 0.05, D - 0.05, 0.075), (0, 0.03, 0.0375), r=0.006, seg=1))
    parts["BodyConsole"].append(s.rbox((W, D, TOP - 0.07), (0, 0.03, 0.07 + (TOP - 0.07) / 2), r=0.012, seg=2))
    # side vents, low
    for sx in (-1, 1):
        parts["AccentBezel"].append(s.rbox((0.006, 0.20, 0.12), (sx * (W / 2 - 0.0015), 0.03, 0.30), r=0.002, seg=1))
        parts["BodyConsole"] += s.grille((sx * (W / 2 + 0.003), 0.03, 0.30), 0.22, 0.14, n=4, bar=0.014, proud=0.010,
                                         axis="X" if sx > 0 else "-X", frame=0.016)

    # the control panel: a dark plate on the pedestal's face
    face = FRONT - 0.016
    PZ0, PZ1 = 0.55, 0.92
    parts["AccentPanel"].append(s.rbox((W - 0.08, 0.02, PZ1 - PZ0), (0, FRONT - 0.006, (PZ0 + PZ1) / 2), r=0.006, seg=2))
    # the dial: a skirt and a ribless knob, a white pointer on its face and one on the skirt; at 100 %: pointing up
    DZ = 0.725
    parts["BodyDialKnob"].append(s.rcyl(0.068, 0.014, (0, face - 0.006, DZ), axis="Y", seg=32, r=0.004))
    parts["BodyDialKnob"].append(s.rcyl(0.048, 0.042, (0, face - 0.012 - 0.021, DZ), axis="Y", seg=32, r=0.009))
    knob_front = face - 0.054
    parts["AccentDialLine"].append(s.rbox((0.009, 0.006, 0.036), (0, knob_front + 0.001, DZ + 0.022), r=0.002, seg=1))
    parts["AccentDialLine"].append(s.rbox((0.007, 0.006, 0.014), (0, face - 0.0125, DZ + 0.058), r=0.0015, seg=1))
    # the scale: ticks every 10 % (longer every 50 %) and an arc of coloured bars between them
    for k in range(21):
        a = math.radians((k - 10) / 10 * 135)
        major = k % 5 == 0
        r = 0.090 if major else 0.094
        ln = 0.020 if major else 0.011
        parts["AccentTicks"].append(s.rbox((0.0045 if major else 0.003, 0.004, ln),
                                           (r * math.sin(a) + 0.0, face - 0.0012, DZ + r * math.cos(a)), r=0.0, rot=(0, a, 0)))
    for k in range(20):
        a = math.radians((k + 0.5 - 10) / 10 * 135)
        part = "AccentScaleGreen" if k < 10 else "AccentScaleAmber" if k < 18 else "AccentScaleRed"
        r = 0.120
        parts[part].append(s.rbox((0.0255, 0.004, 0.012), (r * math.sin(a), face - 0.0012, DZ + r * math.cos(a)), r=0.0, rot=(0, a, 0)))
    # the badge (top left) and the lamps (top right, and low in both corners)
    BX, BZ = -0.165, 0.855
    parts["AccentBolt"].append(s.rcyl(0.036, 0.005, (BX, face - 0.0015, BZ), axis="Y", seg=28, r=0.0015, bevel_seg=1))
    bolt = [(0.006, 0.030), (-0.016, -0.002), (-0.002, -0.002), (-0.008, -0.030), (0.016, 0.004), (0.002, 0.004)]
    bolt = [(BX + x, BZ + z) for x, z in bolt]
    parts["AccentMark"].append(_face_plate(list(reversed(bolt)) if _area(bolt) < 0 else bolt, face - 0.0035, 0.0015))
    for lx, lz, lr in ((0.165, 0.855, 0.019), (-0.175, 0.595, 0.013), (0.175, 0.595, 0.013)):
        parts["TrimSteel"].append(s.rcyl(lr + 0.006, 0.012, (lx, face - 0.004, lz), axis="Y", seg=16, r=0.002))
        parts["Eye"].append(s.ball(lr, (lx, face - 0.0105, lz), seg=16, scale=(1, 0.6, 1)))

    # the monitor on a short column, tipped back 10°: a case, its dark bezel, the screen (16:10)
    parts["TrimSteel"].append(s.rcyl(0.032, 0.30, (0, 0.075, TOP + 0.15), seg=16, r=0.004))     # up into the case's back
    parts["TrimSteel"].append(s.rbox((0.20, 0.12, 0.012), (0, 0.06, TOP + 0.004), r=0.004, seg=1))
    th = math.radians(-10)
    MZ, MY = TOP + 0.30, 0.04
    rot = (th, 0, 0)

    def on_case(dy):
        """A point dy in front of the case's middle (the case's own -Y), tipped with it."""
        y = -dy
        return (0.0, MY + y * math.cos(th), MZ + y * math.sin(th))
    parts["BodyConsole"].append(s.rbox((0.52, 0.055, 0.35), (0, MY, MZ), r=0.012, seg=2, rot=rot))
    parts["AccentBezel"].append(s.rbox((0.49, 0.006, 0.32), on_case(0.0265), r=0.004, seg=1, rot=rot))
    sw, sh = 0.44, 0.275
    centre = on_case(0.0305)
    parts["EyeScreen"].append(s.rbox((sw, 0.004, sh), centre, r=0.002, seg=1, rot=rot))
    frames.append((centre, (1.0, 0.0, 0.0), (0.0, -math.sin(th), math.cos(th)), sw, sh))

    # the supply: a conduit out of its back down into the floor, a gland where it enters
    parts["AccentPlinth"].append(s.rbox((0.14, 0.035, 0.08), (0.08, D / 2 + 0.03 + 0.012, 0.30), r=0.006, seg=2))
    parts["AccentCable"].append(s.tube([(0.08, D / 2 + 0.03 + 0.04, 0.0), (0.08, D / 2 + 0.03 + 0.043, 0.14), (0.08, D / 2 + 0.03 + 0.035, 0.27)],
                                       0.017, res=2, segments_per=8))
    parts["TrimSteel"].append(s.rcyl(0.023, 0.018, (0.08, D / 2 + 0.03 + 0.033, 0.262), seg=16, r=0.003))

    # screws for the bake: the panel's corners
    det += shapebake.rivets([(sx * (W / 2 - 0.06), face + 0.0005, z) for sx in (-1, 1) for z in (PZ0 + 0.02, PZ1 - 0.02)], r=0.005)
    return parts, det, frames


def _area(poly):
    return sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(poly, poly[1:] + poly[:1])) / 2


def model_terminal_overload():
    """The overload terminal (overload_terminal_parts) as its own parts, each its material by name."""
    parts, det, frames = overload_terminal_parts()
    shapebake.detail("terminal_overload", det, waves=0.0003, wavy=("BodyConsole",))
    for name, bms in parts.items():
        if not bms:
            continue
        obj = s.part(name, bms)
        if name == "EyeScreen":
            screen_uvs(obj, frames)
    return rs.export("terminal_overload")


MODELS = {"terminal_console": model_terminal_console, "terminal_access": model_terminal_access,
          "terminal_overload": model_terminal_overload}

if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = set(args[args.index("--only") + 1].split(",")) if "--only" in args else None
    s.clear_scene()
    for name, fn in MODELS.items():
        if only and name not in only:
            continue
        print("exported", fn())
    print("DONE")
