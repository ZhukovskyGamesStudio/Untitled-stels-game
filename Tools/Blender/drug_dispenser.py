"""The hospital pharmacy's automated medicine dispenser (drug_dispenser): a tall brushed-stainless machine set into the
pharmacy's shelf wall, its lower cabinet locked behind a code keypad (the game reuses the safe's lock, Items.SafeBox).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/drug_dispenser.py -- Assets/_Game/Art/Models
      (lands in <root>/Props/drug_dispenser.fbx; SHAPEBAKE=drug_dispenser bakes its maps — the export into Assets must)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <root>/Props/drug_dispenser.fbx --shading

The real thing (a pharmacy dispensing robot / automated medicine cabinet, the kind built into a white pharmacy's shelf
wall): a tall carcass of brushed stainless sheet with rounded upright corners; in its upper half a big glazed window
onto the store inside — steel racks crowded with medicine packs standing face out, mostly white cartons with blue and
a few green and orange ones; beside it a column with the touch screen at eye height in a black bezel and, under it, the
small delivery hatch a pack drops into; across the top a blue accent band under a stainless cap; at the bottom a dark
kick plinth set back. The lower cabinet is a locked store (controlled drugs): an overlay stainless door with a rolled
edge and a slightly crowned face, barrel hinges on one side, a flush pocket pull on the other, the code keypad with its
status lamp and three code lamps over it. A seam rings the carcass where the store cabinet meets the machine.

Sizes: 1.0 wide x 0.8 deep x 2.1 tall (Blender x -0.5..0.5, y -0.42..0.38, the back to the wall at +Y); the carcass's
front at y -0.341, the door's face at -0.372 (the game's keypad plate and buttons, ~37 mm, stay inside -0.42); the door
0.75 x 0.9 (z 0.05..0.95); the store behind it 0.68 wide x 0.60 deep, its floor at z 0.13, a shelf whose top is at
0.565, its ceiling at 0.935; the touch screen 0.30 x 0.40 centred at z 1.50; the window 0.46 x 0.82 (z 1.06..1.88).

What reads at 3-5 m: the tall bright steel slab and the blue line across its top, the big dark window full of white and
blue packs, the black screen at eye height, the dark kick line lifting it off the floor, the door's dark gap, its hinge
barrels and the red / green lamp over the keypad spot.

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint; Unity mirrors X (Blender +X is the left seen from the front). Parts — the safe's contract (Tools/Blender/safe.py,
Items.SafeBox), names are material roles (AssetBuilder.Surfaces.PartSurfaces "DrugDispenser/<name>"):
  BodyShell            the carcass: hollow store behind the door (floor 0.13, shelf top 0.565), the window's cavity above
  BodyDoor0            the store's door, hinged at Blender +X (Items.Storage swings it about its own front edge there)
  BodyDialDoor0        a small round knob where the keypad goes (the game hides it and puts its keypad plate there)
  AccentHandleDoor0    the flush pocket pull at the latch edge (-X);  AccentHingeDoor0 the barrel hinges (+X)
  EyeLampDoor0         the status lamp beside the keypad (red locked, green open)
  EyeDigitADoor0 … EyeDigitCDoor0   three code lamps over the keypad, left to right seen from the front
  AccentGlass, AccentGasket   the window's pane and its rubber glazing bead
  AccentRack, AccentInterior  the steel racks behind the glass, the white back of the store
  AccentPackWhite / Blue / Green / Orange   the medicine packs (boxes merged by colour)
  AccentScreen, AccentBezel   the touch screen's glass, the black bezel round it and the hatch
  AccentHatch          the delivery hatch's flap;  AccentBand the blue band;  AccentKick the dark plinth
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_morgue import crowned_door, frame_ring  # noqa: E402
from hospital_ward import export  # noqa: E402

DEG = 3.141592653589793 / 180

# the carcass
W, H = 1.0, 2.1
FRONT, BACK = -0.341, 0.38          # the carcass's front face, its back (to the wall)
BASE = 0.045                        # the carcass's bottom (the plinth under it)
# the store (the lock's compartment) and its door
STORE_X = 0.34                      # the opening's half width (0.68)
STORE_BACK = 0.26                   # its back wall's face: 0.60 deep from the front
FLOOR, SHELF_TOP, CEILING = 0.13, 0.565, 0.935
DOOR_W, DOOR_Z0, DOOR_Z1 = 0.75, 0.05, 0.95
DOOR_BACK, DOOR_FACE = -0.343, -0.372   # the door's back (2 mm off the carcass), its face's highest point (crowned)
# the keypad spot (Items.SafeBox: the plate spans 0.2 wide, 0.195 below .. 0.12 above the knob's middle)
DIAL = (-0.16, 0.62)                # x, z: off the middle, away from the hinge (+X)
# the machine above
WIN = (-0.04, 0.42, 1.06, 1.88)     # the window: x0, x1, z0, z1
SCREEN = (-0.27, 1.50, 0.30, 0.40)  # the touch screen: x, z (middle), width, height
HATCH = (-0.27, 1.135, 0.26, 0.15)  # the delivery hatch: x, z (middle), width, height
BAND = (1.92, 2.05)                 # the blue band's bottom and top: it wraps the carcass, 3 mm in, under the cap
REVEAL = 0.06                       # the window's reveal (the front wall's thickness there)
CONSOLE = (-0.455, -0.085, 1.0, 1.80)   # the console panel set back round the screen and hatch: x0, x1, z0, z1
CONSOLE_D = 0.07                    # how far it is set back (the screen's hood fills it, sloping back)
HOOD = (1.23, 1.805, -0.03)          # the hood's foot and head (z) and how far its foot stands out of the front


def door_face_y(x, z):
    """Where the crowned door's face is at x, z (crowned_door: the middle of the face at DOOR_FACE, the rim 4 mm back)."""
    r = 0.016
    u = x / (DOOR_W / 2 - r)
    w = (z - (DOOR_Z0 + DOOR_Z1) / 2) / ((DOOR_Z1 - DOOR_Z0) / 2 - r)
    crown = 0.004 * (1.0 - (1.0 - min(1.0, u * u)) * (1.0 - min(1.0, w * w)))
    return DOOR_FACE + crown


def carcass():
    """The carcass: a stainless box with crisp rounded upright corners up to the band, the store, the window's deep
    reveal and cavity, the console's recess and the hatch's pocket cut out of it; the cap over the band, the store's
    shelf (a folded steel board with a front lip) and the ledge under the hatch are separate pieces run into it."""
    depth = BACK - FRONT
    b0, b1 = BAND
    top = b0 + 0.003
    shell = s.rbox((W, depth, top - BASE), (0, (FRONT + BACK) / 2, (BASE + top) / 2), r=0.012, seg=3, vertical_only=True)
    s.bevel_edges(shell, 0.005, seg=2, angle=60)
    # the store: open at the front, its floor at FLOOR, its ceiling at CEILING
    store = s.rbox((2 * STORE_X, STORE_BACK - FRONT + 0.03, CEILING - FLOOR), (0, (FRONT - 0.03 + STORE_BACK) / 2,
                                                                                (FLOOR + CEILING) / 2), r=0.0, seg=1)
    shell = s.boolean(shell, store, "DIFFERENCE")
    # the window: a deep reveal through the front, a bigger cavity behind (the store of packs)
    x0, x1, z0, z1 = WIN
    throat = s.rbox((x1 - x0, REVEAL + 0.03, z1 - z0), ((x0 + x1) / 2, FRONT + (REVEAL - 0.03) / 2, (z0 + z1) / 2),
                    r=0.008, seg=1)
    shell = s.boolean(shell, throat, "DIFFERENCE")
    cy0 = FRONT + REVEAL - 0.002
    cav = s.rbox((x1 - x0 + 0.05, 0.30 - cy0, z1 - z0 + 0.05), ((x0 + x1) / 2, (cy0 + 0.30) / 2, (z0 + z1) / 2), r=0.0, seg=1)
    shell = s.boolean(shell, cav, "DIFFERENCE")
    # the console: the screen and the hatch in one panel set back CONSOLE_D
    cx0, cx1, cz0, cz1 = CONSOLE
    console = s.rbox((cx1 - cx0, 0.03 + CONSOLE_D, cz1 - cz0), ((cx0 + cx1) / 2, FRONT + (CONSOLE_D - 0.03) / 2,
                                                                 (cz0 + cz1) / 2), r=0.006, seg=1)
    shell = s.boolean(shell, console, "DIFFERENCE")
    # the hatch's pocket: 14 cm deep behind the console, a pack drops into it
    hx, hz, hw, hh = HATCH
    pocket = s.rbox((hw - 0.03, 0.16, hh - 0.03), (hx, FRONT + CONSOLE_D - 0.02 + 0.08, hz), r=0.01, seg=1)
    shell = s.boolean(shell, pocket, "DIFFERENCE")
    # recessed side panels, 8 mm deep (a side stands in the open where the machine ends a run of shelving)
    for ex in (-1, 1):
        panel = s.rbox((0.04, BACK - FRONT - 0.12, b0 - 0.2), (ex * (W / 2 + 0.012), (FRONT + BACK) / 2, 0.1 + (b0 - 0.2) / 2 + 0.02),
                       r=0.008, seg=1)
        shell = s.boolean(shell, panel, "DIFFERENCE")
    s.bevel_edges(shell, 0.003, seg=1, angle=60)
    out = [shell]
    # the cap over the band
    cap = s.rbox((W, depth, H - (b1 - 0.003)), (0, (FRONT + BACK) / 2, (b1 - 0.003 + H) / 2), r=0.012, seg=3,
                 vertical_only=True)
    s.bevel_edges(cap, 0.005, seg=2, angle=60)
    out.append(cap)
    # the catch tray under the hatch (a pack is taken off it): a steel pan out of the console's back, 4 cm proud of
    # the front, a raised lip along its front and cheeks at its ends
    ty0, ty1, tz = FRONT - 0.04, FRONT + CONSOLE_D + 0.005, hz - hh / 2 - 0.03
    out.append(s.rbox((hw + 0.04, ty1 - ty0, 0.012), (hx, (ty0 + ty1) / 2, tz), r=0.003, seg=1))
    # (lip and cheeks stand 2 mm inside the pan's edges and 2 mm over its bottom: no face shared with it)
    out.append(s.rbox((hw + 0.036, 0.012, 0.04), (hx, ty0 + 0.008, tz + 0.016), r=0.004, seg=1))
    for ex in (-1, 1):
        out.append(s.rbox((0.012, ty1 - ty0 - 0.004, 0.034), (hx + ex * (hw / 2 + 0.012), (ty0 + ty1) / 2, tz + 0.013), r=0.003,
                          seg=1))
    # the store's shelf: a 2 cm board, its top at SHELF_TOP, a folded lip at the front, run 4 mm into the walls
    sy0, sy1 = FRONT + 0.012, STORE_BACK + 0.004
    out.append(s.rbox((2 * STORE_X + 0.008, sy1 - sy0, 0.02), (0, (sy0 + sy1) / 2, SHELF_TOP - 0.01), r=0.003, seg=1))
    # (the lip stands 3 mm in front of the board and 3 mm over it: no face shared with the board)
    out.append(s.rbox((2 * STORE_X + 0.008, 0.012, 0.048), (0, sy0 + 0.003, SHELF_TOP + 0.003 - 0.024), r=0.003, seg=1))
    return out


def packs(rng, x0, x1, z, y_front, P):
    """One shelf's row of medicine packs standing face out from x0 to x1 on a shelf whose top is at z, their fronts a
    little behind y_front: cartons 5-11 cm wide and 6-14 cm tall, now and then two stacked, mostly white."""
    colours = ["AccentPackWhite"] * 5 + ["AccentPackBlue"] * 3 + ["AccentPackGreen", "AccentPackOrange"]
    x = x0 + 0.004
    while True:
        w = rng.uniform(0.04, 0.095)
        if x + w > x1 - 0.004:
            break
        h, d = rng.uniform(0.06, 0.13), rng.uniform(0.12, 0.22)
        yf = y_front + rng.uniform(0.0, 0.025)
        P[rng.choice(colours)].append(s.rbox((w, d, h), (x + w / 2, yf + d / 2, z + h / 2 - 0.002), r=0.0, seg=1))
        if h < 0.085 and rng.random() < 0.5:                  # a second, smaller pack on top
            h2 = rng.uniform(0.04, 0.06)
            P[rng.choice(colours)].append(s.rbox((w * 0.9, d * 0.8, h2), (x + w / 2, yf + 0.01 + d * 0.4,
                                                                           z + h - 0.003 + h2 / 2), r=0.0, seg=1))
        x += w + rng.uniform(0.004, 0.012)


def model_drug_dispenser():
    """The dispenser (module docstring): the carcass, the store's door with the safe's lock parts, the window onto
    the racks of packs, the screen and hatch, the band, the plinth."""
    P = {k: [] for k in ("BodyShell", "BodyDoor0", "BodyDialDoor0", "AccentHandleDoor0", "AccentHingeDoor0",
                         "EyeLampDoor0", "EyeDigitADoor0", "EyeDigitBDoor0", "EyeDigitCDoor0", "AccentGlass",
                         "AccentGasket", "AccentRack", "AccentInterior", "AccentPackWhite", "AccentPackBlue",
                         "AccentPackGreen", "AccentPackOrange", "AccentPanelDoor0", "AccentScreen", "AccentBezel", "AccentHatch", "AccentBand",
                         "AccentKick")}
    P["BodyShell"] += carcass()

    # ---- the plinth: dark, 6 cm back from the front, 5 mm into the carcass's bottom
    P["AccentKick"].append(s.rbox((W - 0.04, BACK - FRONT - 0.08, BASE + 0.005), (0, (FRONT + 0.06 + BACK - 0.02) / 2,
                                                                                 (BASE + 0.005) / 2), r=0.005, seg=1))

    # ---- the store's door: an overlay slab with a rolled edge and a crowned face; the pocket pull cut into its
    # latch edge (Blender -X), a steel cup in the pocket, its flange 2 mm proud
    door = crowned_door(DOOR_W, DOOR_FACE, DOOR_BACK, DOOR_Z0, DOOR_Z1, 0.0)
    px, pz0, pz1 = -0.33, 0.40, 0.70
    door = s.boolean(door, s.rbox((0.036, 0.04, pz1 - pz0), (px, DOOR_FACE - 0.004, (pz0 + pz1) / 2), r=0.004, seg=1),
                     "DIFFERENCE")
    P["BodyDoor0"].append(door)
    yf = door_face_y(px, 0.55)
    cup = s.rbox((0.046, 0.022, pz1 - pz0 + 0.01), (px, yf - 0.0015 + 0.011, (pz0 + pz1) / 2), r=0.004, seg=1)
    s.inset_faces(cup, s.facing((0, -1, 0), min_area=0.005, tol=0.95), thickness=0.005, depth=-0.016)
    P["AccentHandleDoor0"].append(cup)
    # the barrel hinges on the door's +X edge (the game turns the door about this edge)
    hx = DOOR_W / 2 - 0.004
    for z in (DOOR_Z0 + 0.16, DOOR_Z1 - 0.16):
        P["AccentHingeDoor0"].append(s.rcyl(0.011, 0.12, (hx, DOOR_BACK - 0.011, z), seg=12, r=0.003, bevel_seg=1))
        P["AccentHingeDoor0"].append(s.rcyl(0.0055, 0.135, (hx, DOOR_BACK - 0.011, z), seg=8, r=0.002, bevel_seg=1))
    # the keypad spot: a small round knob (the game hides it and mounts its keypad plate here)
    dx, dz = DIAL
    yk = door_face_y(dx, dz)
    P["BodyDialDoor0"].append(s.lathe([(0.0, 0.0), (0.024, 0.0), (0.026, 0.004), (0.026, 0.009), (0.02, 0.013),
                                       (0.0, 0.0135)], seg=20, axis="-Y", loc=(dx, yk + 0.002, dz)))
    # the status lamp beside it (hinge side), three code lamps in a row over it
    P["EyeLampDoor0"].append(s.rbox((0.02, 0.008, 0.032), (-0.03, door_face_y(-0.03, dz) - 0.002, dz), r=0.003, seg=1))
    for k, letter in enumerate("ABC"):                        # left to right seen from the front (Blender +X is left)
        x = dx + (1 - k) * 0.05
        P[f"EyeDigit{letter}Door0"].append(s.rcyl(0.009, 0.008, (x, door_face_y(x, 0.79) - 0.002, 0.79), axis="Y", seg=14,
                                                  r=0.002, bevel_seg=1))
    # a dark strip behind the code lamps (they read as one group over the keypad), 3 mm thin, 1 mm into the door
    P["AccentPanelDoor0"].append(s.rbox((0.17, 0.004, 0.042), (dx, door_face_y(dx, 0.79) - 0.001, 0.79), r=0.0015, seg=1))

    # ---- the window: the pane in the throat's rebate (bigger than the opening, run into the wall), the rubber bead
    x0, x1, z0, z1 = WIN
    P["AccentGlass"].append(s.rbox((x1 - x0 + 0.016, 0.006, z1 - z0 + 0.016), ((x0 + x1) / 2, FRONT + 0.012, (z0 + z1) / 2),
                                   r=0.002, seg=1))
    P["AccentGasket"].append(frame_ring(x0 - 0.025, x1 + 0.025, z0 - 0.025, z1 + 0.025, FRONT - 0.006, FRONT + 0.004, 0.03))
    # behind it the racks: steel shelves with a front lip across the cavity, a white back wall, packs on each
    cx0, cx1 = x0 - 0.025, x1 + 0.025                        # the cavity's sides
    cy0, cy1 = FRONT + REVEAL - 0.002, 0.30
    P["AccentInterior"].append(s.rbox((cx1 - cx0 + 0.008, 0.012, z1 - z0 + 0.058), ((cx0 + cx1) / 2, cy1 - 0.004,
                                                                                     (z0 + z1) / 2), r=0.0, seg=1))
    rng = random.Random(5)
    levels = [z0 + 0.02 + k * 0.163 for k in range(5)]
    for zs in levels:
        P["AccentRack"].append(s.rbox((cx1 - cx0 + 0.008, cy1 - cy0 - 0.01, 0.012), ((cx0 + cx1) / 2, (cy0 + cy1) / 2 + 0.004,
                                                                                    zs - 0.006), r=0.002, seg=1))
        P["AccentRack"].append(s.rbox((cx1 - cx0 + 0.008, 0.006, 0.03), ((cx0 + cx1) / 2, cy0 + 0.022, zs + 0.006),
                                      r=0.002, seg=1))
        packs(rng, cx0 + 0.004, cx1 - 0.004, zs, cy0 + 0.03, P)

    # ---- the touch screen in its black bezel, the hatch under it in the same bezel
    # the screen's hood: a black wedge filling the console from over the hatch to its head, its face sloping back
    # (~10 degrees: foot 3 cm out of the front, head at the console's back), the screen glass set in its face
    sx, sz, sw, sh = SCREEN
    yc = FRONT + CONSOLE_D
    cx0, cx1 = CONSOLE[0], CONSOLE[1]
    hz0, hz1, foot = HOOD
    yb = yc + 0.012                                           # the hood's back, in the console's back wall
    yf0, yf1 = FRONT + foot, yc - 0.003                       # its face at the foot and at the head
    hood = s.rbox((cx1 - cx0 + 0.01, yb - yf0, hz1 - hz0), ((cx0 + cx1) / 2, (yf0 + yb) / 2, (hz0 + hz1) / 2), r=0.006,
                  seg=1)
    for v in hood.verts:                                      # slope the face: the front verts go back with height
        if v.co.y < (yf0 + yb) / 2:
            v.co.y += (v.co.z - hz0) / (hz1 - hz0) * (yf1 - yf0)
    P["AccentBezel"].append(hood)
    slope = math.atan2(yf1 - yf0, hz1 - hz0)
    glass = s.rbox((sw, 0.006, sh), (0, 0, 0), r=0.002, seg=1)
    bmesh.ops.rotate(glass, cent=Vector((0, 0, 0)), matrix=Matrix.Rotation(-slope, 3, "X"), verts=glass.verts)
    bmesh.ops.translate(glass, vec=Vector((sx, yf0 + (sz - hz0) / (hz1 - hz0) * (yf1 - yf0) - 0.0015, sz)),
                        verts=glass.verts)
    P["AccentScreen"].append(glass)
    hx_, hz, hw, hh = HATCH
    P["AccentBezel"].append(frame_ring(hx_ - hw / 2, hx_ + hw / 2, hz - hh / 2, hz + hh / 2, yc - 0.012, yc + 0.004, 0.018))
    # the flap: hung from the top of the opening, pushed in a little at the bottom
    # (2 mm wider than the pocket each side: its ends run into the pocket's walls)
    flap = s.rbox((hw - 0.026, 0.008, hh - 0.04), (0, 0, -(hh - 0.04) / 2), r=0.002, seg=1)
    bmesh.ops.rotate(flap, cent=Vector((0, 0, 0)), matrix=Matrix.Rotation(8 * DEG, 3, "X"), verts=flap.verts)
    bmesh.ops.translate(flap, vec=Vector((hx_, yc + 0.016, hz + (hh - 0.04) / 2)), verts=flap.verts)
    P["AccentHatch"].append(flap)

    # ---- the blue band: a header wrapping the front and both sides, 3 mm in from the carcass and the cap, 3 mm into each
    b0, b1 = BAND
    P["AccentBand"].append(s.rbox((W - 0.006, BACK - FRONT - 0.006, b1 - b0), (0, (FRONT + BACK) / 2, (b0 + b1) / 2),
                                  r=0.009, seg=2, vertical_only=True))

    # baked only: the plinth's vent slots, a pressed label plate under the window, screws down the front's edges
    extra = []
    extra += [shapebake.plate((0.12, 0.006), (x, FRONT + 0.06, 0.025), "-Y", r=0.002, proud=0.0006)
              for x in (-0.3, -0.15, 0.0, 0.15, 0.3)]
    extra += [shapebake.plate((0.22, 0.05), ((x0 + x1) / 2, FRONT, z0 - 0.055), "-Y", r=0.004, proud=0.0006)]
    for x in (-0.474, 0.474):
        extra += shapebake.rivets([(x, FRONT, z) for z in (1.06, 1.5, 1.88)], "-Y", r=0.003, h=0.0007)
    shapebake.detail("drug_dispenser", extra, waves=0.0004, wavy=("BodyShell", "BodyDoor0"))
    return export("drug_dispenser", P)


MODELS = {"drug_dispenser": model_drug_dispenser}


if __name__ == "__main__":
    s.clear_scene()
    for fn in MODELS.values():
        fn()
    print("DONE")
