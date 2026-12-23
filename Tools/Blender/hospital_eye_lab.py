"""The eye clinic's optical (glazing) lab modelled as the things it is made of (skill designed-model): the optician's
glazing workbench (glazing_bench), the lens edging machine on its cabinet (lens_edger) and the wall rack of job trays
(lens_tray_rack). Brief: Logs/designed/specialty/brief.md, section 3.

Colours are the game's, not this file's (the part rules in SurfacesBuilder): since 2026-12-22 the casework is off-white
carcasses with pigeon-blue door and drawer fronts, wood tops on the dry benches and grey tops where it is wet; the
words below still describe the first, all-white look.

How they are made (the eye clinic's look: white and cool pale grey cabinetry, satin black and brushed steel on the
instruments; medical equipment is moulded off-white plastic with pale grey and satin black details):
- the glazing bench is two white laminate drawer pedestals with a knee space between them under a 30 mm pale grey
  laminate worktop with a rounded front; on it the glazing instruments in a row along the wall — an automated
  lensmeter (a base, a column, a tilted screen head, the black lens rest cone with the presser arm over it and the
  lens table bar), a frame tracer (a grey box with a frame clamped flat in its jaws), a lens blocker (a base with a
  round lens stage, a tower with a tilted screen, the blocking arm reaching over the stage), a frame heater (a low
  white box, a black hot-air grille and a slot on its top) — and in front a tool tray of pliers and screwdrivers and
  plastic job trays (blue, red, grey) holding lens pairs and frames.
- the lens edger is a rounded pale grey machine on a white cabinet: a broad base block, the taller hood over the
  grinding chamber with an off-white lid framing a dark tinted window, the touchscreen leaning back on the hood's
  front; the cabinet below holds the water tank, its two hoses (supply and drain) running down its side into rubber
  grommets.
- the job tray rack is a white sheet steel frame (two end panels, a middle panel, a top, a back sheet and a plinth)
  with steel runners carrying twelve rows of shallow job trays in two columns, mixed blue, red, grey and a few yellow,
  some pulled a little out, each with a blank label strip on its lip and a lens pair, a frame or a lens envelope in it.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_eye_lab.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=glazing_bench,lens_edger,lens_tray_rack bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity); wall pieces have their back at +Y. Object names are material roles:
Body (the main material: white laminate / white powdercoat), Accent… / Trim… (a part of another real material has a
name of its own for AssetBuilder.Surfaces.PartSurfaces). The pedestals' and the edger cabinet's fronts open
(Items.Storage, `pedestal`): drawers BodyDrawer{n} with their trays, cupboard doors BodyDoor{n}, over hollow carcasses;
a pull rides on its part (AccentHandleDrawer{n} / AccentHandleDoor{n}). The edger's lid stays shut (AccentLid).
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_eye_frames import spectacles  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_lab import pull  # noqa: E402
from hospital_pharmacy import bullnose_top  # noqa: E402
from hospital_ward import export  # noqa: E402
from rooms2_work import prism, rod  # noqa: E402

DEG = math.pi / 180


# --------------------------------------------------------------------------- shared small things

def posed(bms, loc, rot=(0.0, 0.0, 0.0)):
    """Turn shapes built about the origin by rot (Euler XYZ) and move them to loc."""
    for b in bms:
        s.place(b, loc, rot)
    return bms


def pedestal(P, x0, x1, yf, yb, top_under, fronts, kick_back=0.06, n=0):
    """A white laminate base pedestal x0..x1 whose 18 mm fronts stand at yf (their face) and whose back is at yb, up to
    the worktop's underside top_under: a hollow carcass, the fronts (heights from the top, the last one fills down to
    the plinth) with 3 mm shadow gaps and a slim steel bar pull each, a dark plinth recessed kick_back. The fronts open
    (Items.Storage): a drawer BodyDrawer{n} (its front and a tray), a cupboard front taller than 0.3 a door BodyDoor{n}
    hinged at +X (its pull at -X), with a shelf between it and the drawer over it; a pull rides on its part
    (AccentHandleDrawer{n} / AccentHandleDoor{n}). Returns the next free part number."""
    zb, zt = 0.104, top_under - 0.006
    cf = yf + 0.016                                           # the carcass's front (the fronts run 2 mm into it)
    heights, z = [], zt
    for h in fronts:
        h = h if h else z - zb
        heights.append((z, h))
        z -= h + 0.003
    shelves = [z_ - h - 0.0015 for (z_, h), (_, below) in zip(heights, heights[1:]) if below > 0.3]   # over a cupboard
    add(P, "Body", *s.cupboard(x0, x1, cf, yb, 0.1, top_under + 0.004, t=0.016, shelves=shelves, r=0.003))
    add(P, "AccentKick", s.rbox((x1 - x0 - 0.03, yb - yf - kick_back - 0.01, 0.106),
                                ((x0 + x1) / 2, (yf + kick_back + yb - 0.01) / 2, 0.053), r=0.003, seg=1))
    for z, h in heights:
        front = s.rbox((x1 - x0 - 0.006, 0.018, h), ((x0 + x1) / 2, yf + 0.009, z - h / 2), r=0.003, seg=1)
        if h > 0.3:                                           # a cupboard front: an upright pull at its free side
            P[f"BodyDoor{n}"] = [front]
            P[f"AccentHandleDoor{n}"] = pull(x0 + 0.045, z - 0.13, yf, out=-1, length=0.16, vertical=True, r=0.006,
                                             stand=0.018)
        else:
            P[f"BodyDrawer{n}"] = [front] + s.tray(x0 + 0.02, x1 - 0.02, yf + 0.02, yb - 0.03, z - h + 0.012, h - 0.03,
                                                   t=0.01, r=0.0)
            P[f"AccentHandleDrawer{n}"] = pull((x0 + x1) / 2, z - min(0.04, h / 2), yf, out=-1, length=0.22, r=0.006,
                                               stand=0.018)
        n += 1
    return n


def job_tray(P, colour, x, y, z, w=0.2, d=0.27, h=0.05, label=True):
    """A shallow moulded job tray standing on z, centred at (x, y): a thin bottom, low walls, the front lip a little
    taller with a blank label strip on it (cheap: flat boxes, the moulding's radii in the bake). Returns the tray's
    inside floor height."""
    t = 0.004
    zw = z + 0.001                                            # the walls stand 1 mm up in the bottom (no shared planes)
    add(P, colour, s.rbox((w, d, t), (x, y, z + t / 2), r=0.0),
        s.rbox((t, d - 0.002, h), (x - w / 2 + t / 2 + 0.0005, y, zw + h / 2), r=0.0),
        s.rbox((t, d - 0.002, h), (x + w / 2 - t / 2 - 0.0005, y, zw + h / 2), r=0.0),
        s.rbox((w - 0.002, t, h - 0.002), (x, y + d / 2 - t / 2 - 0.0005, zw + (h - 0.002) / 2), r=0.0),
        s.rbox((w + 0.002, 0.007, h + 0.008), (x, y - d / 2 + 0.0025, zw + (h + 0.008) / 2), r=0.0))
    if label:
        add(P, "AccentLabel", s.rbox((w * 0.5, 0.003, 0.02), (x, y - d / 2 - 0.002, z + h - 0.012), r=0.0))
    return z + t


def lens_pair(P, x, y, z, r=0.033, gap=0.004, yaw=0.0, seg=12):
    """Two uncut lens blanks (round, 65 mm) lying side by side on z, the second resting a little up on the first."""
    c, sn = math.cos(yaw), math.sin(yaw)
    for k, side in enumerate((-1, 1)):
        dx = side * (r + gap / 2)
        add(P, "AccentLens", s.rcyl(r, 0.006, (x + dx * c, y + dx * sn, z + 0.003 + 0.0015 * k), seg=seg, r=0.0,
                                     rot=(0, 3 * DEG * k, 0)))


def frame_flat(P, colour, rng, x, y, z, yaw=0.0, lean=0.0):
    """A spectacle frame (with its demo lenses) lying face down on z at (x, y), turned by yaw; lean tilts it up off
    the surface by its front edge (resting against a tray wall)."""
    plate, lenses, _ = spectacles(rng, colour)
    rot = (-(math.pi / 2 - lean), 0.0, yaw)
    zz = z + 0.0005 + 0.02 * math.sin(lean)
    add(P, colour, s.place(plate, (x, y, zz), rot))
    add(P, "AccentLens", *[s.place(b, (x, y, zz), rot) for b in lenses])


# --------------------------------------------------------------------------- the glazing bench: the instruments

def lensmeter(P, extra, x, y, z0):
    """An automated lensmeter (focimeter) standing on z0 at (x, y): an off-white base with a sloped front carrying its
    buttons, a column at the back rising to a head with a 5-inch screen leaning back toward the optician; the black
    lens rest cone on a grey arm off the column's front with the presser arm over it, and the grey lens table bar the
    frame's lower rims rest against."""
    add(P, "AccentDevice", s.rbox((0.17, 0.22, 0.05), (x, y, z0 + 0.024), r=0.014, seg=2, taper=(0.96, 0.9)))
    add(P, "AccentDevice", s.rbox((0.11, 0.085, 0.3), (x, y + 0.055, z0 + 0.19), r=0.02, seg=2, taper=(0.92, 0.9)))
    # the head: a rounded box leaning back 22 degrees, its screen on the face
    head = [s.rbox((0.17, 0.11, 0.13), (0, 0, 0), r=0.02, seg=2)]
    screen = [s.rbox((0.13, 0.006, 0.085), (0, -0.056, 0.005), r=0.003, seg=1)]
    posed(head, (x, y + 0.04, z0 + 0.375), (-22 * DEG, 0, 0))
    posed(screen, (x, y + 0.04, z0 + 0.375), (-22 * DEG, 0, 0))
    add(P, "AccentDevice", *head)
    add(P, "AccentScreen", *screen)
    # the lens rest: a grey arm forward from the column, a black cone up on its end
    yc = y + 0.0125                                           # the column's front face
    add(P, "AccentDeviceGrey", s.rbox((0.034, 0.075, 0.026), (x, yc - 0.033, z0 + 0.135), r=0.006, seg=1))
    add(P, "AccentBlack", s.lathe([(0.0, 0.0), (0.016, 0.0), (0.014, 0.012), (0.006, 0.028), (0.0, 0.03)], seg=12,
                                  loc=(x, yc - 0.06, z0 + 0.146)))
    # the presser arm over it: a grey arm, a black pin pointing down at the cone
    add(P, "AccentDeviceGrey", s.rbox((0.026, 0.08, 0.022), (x, yc - 0.035, z0 + 0.235), r=0.006, seg=1))
    add(P, "AccentBlack", rod((x, yc - 0.064, z0 + 0.226), (x, yc - 0.064, z0 + 0.19), 0.004, seg=6))
    # the lens table bar: a grey bar across, on a block off the column, below the rest
    add(P, "AccentDeviceGrey", s.rbox((0.02, 0.05, 0.02), (x - 0.045, yc - 0.022, z0 + 0.095), r=0.004, seg=1),
        s.rbox((0.15, 0.018, 0.012), (x, yc - 0.05, z0 + 0.095), r=0.004, seg=1))
    # baked: the buttons on the sloped base front, the column's seam
    extra.extend(shapebake.rivets([(x - 0.045 + 0.03 * k, y - 0.104, z0 + 0.03) for k in range(4)], "-Y",
                                  r=0.007, h=0.001))


def frame_tracer(P, extra, rng, x, y, z0):
    """A frame tracer on z0 at (x, y): a pale grey box with soft corners and a sloped front panel (a small screen and
    buttons), on its top the black frame clamp — two jaws on a recessed plate — with a frame held flat between them."""
    w, d, h = 0.22, 0.26, 0.11
    add(P, "AccentDeviceGrey", s.rbox((w, d, h), (x, y, z0 + h / 2 - 0.001), r=0.02, seg=2))
    # the front panel leaning back over the front edge
    panel = [s.rbox((w - 0.03, 0.05, 0.012), (0, 0, 0), r=0.004, seg=1)]
    scr = [s.rbox((0.07, 0.03, 0.004), (-0.04, 0.0, 0.007), r=0.002, seg=1)]
    posed(panel, (x, y - d / 2 + 0.03, z0 + h + 0.003), (-15 * DEG, 0, 0))
    posed(scr, (x, y - d / 2 + 0.03, z0 + h + 0.003), (-15 * DEG, 0, 0))
    add(P, "AccentDevice", *panel)
    add(P, "AccentScreen", *scr)
    extra.extend(shapebake.rivets([(x + 0.035 + 0.025 * k, y - d / 2 + 0.03, z0 + h + 0.0095) for k in range(3)], "Z",
                                  r=0.006, h=0.001))
    # the clamp: a dark plate on the top, two jaws gripping the frame's rims from front and back
    cy = y + 0.035
    add(P, "AccentBlack", s.rbox((0.18, 0.15, 0.01), (x, cy, z0 + h + 0.002), r=0.003, seg=1))
    for sy in (-1, 1):
        add(P, "AccentBlack", s.rbox((0.15, 0.016, 0.024), (x, cy + sy * 0.035, z0 + h + 0.017), r=0.004, seg=1))
    frame_flat(P, "AccentFrameBlack", rng, x, cy, z0 + h + 0.006)


def lens_blocker(P, extra, x, y, z0):
    """A lens blocker (centring device) on z0 at (x, y): an off-white base with a round black lens stage on its front
    half, a tower at the back with a screen leaning toward the optician, and the blocking arm reaching forward from
    the tower over the stage, its black pin pointing down."""
    w, d = 0.24, 0.3
    add(P, "AccentDevice", s.rbox((w, d, 0.08), (x, y, z0 + 0.039), r=0.016, seg=2))
    add(P, "AccentBlack", s.rcyl(0.055, 0.012, (x - 0.02, y - 0.05, z0 + 0.082), seg=16, r=0.003, bevel_seg=1))
    add(P, "AccentDeviceGrey", s.rcyl(0.032, 0.008, (x - 0.02, y - 0.05, z0 + 0.09), seg=12, r=0.002, bevel_seg=1))
    # the tower and its screen
    add(P, "AccentDevice", s.rbox((0.2, 0.09, 0.2), (x, y + 0.095, z0 + 0.17), r=0.02, seg=2, taper=(0.95, 0.9)))
    scr = [s.rbox((0.16, 0.008, 0.11), (0, 0, 0), r=0.003, seg=1)]
    bez = [s.rbox((0.18, 0.02, 0.13), (0, 0.008, 0), r=0.008, seg=1)]
    posed(scr, (x, y + 0.042, z0 + 0.2), (-18 * DEG, 0, 0))
    posed(bez, (x, y + 0.042, z0 + 0.2), (-18 * DEG, 0, 0))
    add(P, "AccentScreen", *scr)
    add(P, "AccentBlack", *bez)
    # the blocking arm off the tower's side, over the stage
    # the blocking arm: a block on the tower's top, an arm forward over the screen, a short cross arm to the pin
    add(P, "AccentDeviceGrey", s.rbox((0.03, 0.06, 0.03), (x - 0.06, y + 0.09, z0 + 0.275), r=0.006, seg=1),
        s.rbox((0.03, 0.17, 0.024), (x - 0.06, y, z0 + 0.29), r=0.006, seg=1),
        s.rbox((0.06, 0.03, 0.024), (x - 0.04, y - 0.06, z0 + 0.29), r=0.006, seg=1))
    add(P, "AccentBlack", rod((x - 0.02, y - 0.05, z0 + 0.282), (x - 0.02, y - 0.05, z0 + 0.17), 0.006, seg=8))
    extra.extend(shapebake.rivets([(x + 0.08, y - 0.12 + 0.025 * k, z0 + 0.0795) for k in range(3)], "Z", r=0.007,
                                  h=0.001))


def frame_heater(P, extra, x, y, z0):
    """A frame heater on z0 at (x, y): a low white case 0.30 x 0.20 x 0.10 with soft corners, a black hot-air grille
    set in the back of its top (the slots baked), a long slot in front of it for a temple, a dial and a switch on its
    front face."""
    W, D, H = 0.3, 0.2, 0.1
    add(P, "AccentHeater", s.rbox((W, D, H), (x, y, z0 + H / 2 - 0.001), r=0.02, seg=2, taper=(0.97, 0.95)))
    add(P, "AccentGrille", s.rbox((0.22, 0.1, 0.008), (x, y + 0.035, z0 + H - 0.003), r=0.004, seg=1),
        s.rbox((0.2, 0.014, 0.008), (x, y - 0.05, z0 + H - 0.003), r=0.004, seg=1))
    for i in range(6):
        extra.append(shapebake.plate((0.2, 0.006), (x, y + 0.035 - 0.035 + 0.014 * i, z0 + H + 0.001), "Z", r=0.0025,
                                     proud=0.0006))
    fy = y - D / 2 * 0.975
    add(P, "AccentGrille", s.rcyl(0.015, 0.014, (x - 0.09, fy - 0.004, z0 + 0.048), axis="Y", seg=10, r=0.003,
                                  bevel_seg=1),
        s.rbox((0.024, 0.01, 0.016), (x + 0.1, fy - 0.002, z0 + 0.048), r=0.003, seg=1))


def tool_tray(P, x, y, z0):
    """A grey plastic tool tray on z0 at (x, y) with two pairs of pliers (steel jaws, red and blue dipped grips) and
    two screwdrivers lying in it."""
    fl = job_tray(P, "AccentToolTray", x, y, z0, w=0.26, d=0.15, h=0.026, label=False)
    for k, (grip, yy, turn) in enumerate((("AccentGripRed", y - 0.035, 4 * DEG), ("AccentGripBlue", y + 0.01, -3 * DEG))):
        c, sn = math.cos(turn), math.sin(turn)
        ax, ay = x - 0.07, yy                                 # the jaws' end
        for side in (-1, 1):
            tip = (ax, ay + side * 0.004, fl + 0.0045)
            hinge = (ax + 0.05 * c, ay + 0.05 * sn, fl + 0.0045)
            end = (ax + 0.16 * c - side * 0.012 * sn, ay + 0.16 * sn + side * 0.014, fl + 0.006)
            add(P, "AccentSteel", rod(tip, hinge, 0.004, seg=6))
            add(P, grip, rod((hinge[0] + 0.012 * c, hinge[1] + 0.012 * sn + side * 0.003, hinge[2]), end, 0.0055, seg=6))
        add(P, "AccentSteel", s.rcyl(0.008, 0.01, (ax + 0.05 * c, ay + 0.05 * sn, fl + 0.006), seg=8, r=0.0))
    for k, yy in enumerate((y + 0.045, y + 0.058)):
        x0 = x - 0.1 + 0.02 * k
        add(P, "AccentGripRed" if k else "AccentGripBlue", rod((x0, yy, fl + 0.007), (x0 + 0.075, yy, fl + 0.007), 0.007,
                                                               seg=6))
        add(P, "AccentSteel", rod((x0 + 0.074, yy, fl + 0.007), (x0 + 0.17 - 0.03 * k, yy, fl + 0.007), 0.0022, seg=5))


# --------------------------------------------------------------------------- the glazing bench

def model_glazing_bench():
    """Optician's glazing workbench 1.80 x 0.70, the worktop at 0.90, its back on the wall (+Y).

    The real thing (the glazing lab of an optician's): two white laminate pedestals — four drawers on the left, a
    drawer over a cupboard on the right — with slim steel bar pulls and 3 mm shadow gaps, a knee space between them
    closed by a modesty panel at the back, a dark plinth recessed 6 cm; a 30 mm pale grey laminate worktop with a
    rounded front and a short upstand at the wall. On it, along the wall: an automated lensmeter (off-white, its
    screen head leaning back, the black lens rest cone), a frame tracer (a grey box, a frame clamped flat on top), a
    stack of two job trays (blue and red) with lenses and a frame, a lens blocker (a base with a round black lens
    stage, a tower with a screen, the blocking arm), a frame heater (a low white box, a black grille); in front, a
    grey job tray with a lens pair and a grey tool tray with pliers and screwdrivers.

    What reads at 3-5 m: the white block of the two pedestals with the dark knee space between, the handle strokes,
    the pale grey worktop band, the row of off-white and grey instrument boxes with their dark screens and black
    details, the blue and red trays.

    Loot: the worktop at z 0.900, clear for x -0.36..-0.02, y -0.34..-0.03 (front middle-left, in front of the trays)."""
    P = parts("Body", "TrimTop", "AccentKick", "AccentHandle", "AccentDevice", "AccentDeviceGrey", "AccentBlack",
              "AccentScreen", "AccentHeater", "AccentGrille", "AccentTrayBlue", "AccentTrayRed", "AccentTrayGrey",
              "AccentLabel", "AccentLens", "AccentFrameBlack", "AccentFrameTortoise", "AccentToolTray",
              "AccentGripRed", "AccentGripBlue", "AccentSteel")
    extra = []
    rng = random.Random(311)
    W, D, top = 1.8, 0.7, 0.90
    yf, yb = -0.325, 0.35                                     # the fronts' face, the wall
    zs = top - 0.03                                           # the worktop's underside
    # ---- the worktop: 30 mm, a rounded front, a coved upstand at the wall
    add(P, "TrimTop", bullnose_top(-D / 2, yb, zs, top, -W / 2, W / 2, front=-1),
        s.rbox((W, 0.014, 0.06), (0, yb - 0.015, top + 0.027), r=0.004, seg=2))
    # ---- the pedestals and the knee space's modesty panel
    n = pedestal(P, -W / 2 + 0.005, -0.43, yf, yb - 0.004, zs, (0.15, 0.18, 0.2, None))
    pedestal(P, 0.43, W / 2 - 0.005, yf, yb - 0.004, zs, (0.15, None), n=n)
    add(P, "Body", s.rbox((0.87, 0.018, zs + 0.004 - 0.3), (0, yb - 0.025, (0.3 + zs + 0.004) / 2), r=0.003, seg=1),
        s.rbox((0.87, 0.05, 0.04), (0, yf + 0.04, zs - 0.018), r=0.003, seg=1))       # the rail under the top's front
    # ---- the instruments along the wall
    lensmeter(P, extra, -0.72, 0.17, top)
    frame_tracer(P, extra, rng, -0.43, 0.18, top)
    lens_blocker(P, extra, 0.23, 0.15, top)
    frame_heater(P, extra, 0.62, 0.2, top)
    # ---- the job trays: a blue one with a red one stacked on it at the back, a grey one in front
    tx, ty = -0.15, 0.17
    job_tray(P, "AccentTrayBlue", tx, ty, top - 0.001)
    fl = job_tray(P, "AccentTrayRed", tx + 0.004, ty - 0.003, top + 0.05 - 0.003)
    lens_pair(P, tx - 0.03, ty + 0.05, fl, yaw=8 * DEG)
    frame_flat(P, "AccentFrameTortoise", rng, tx + 0.01, ty - 0.055, fl, yaw=-6 * DEG)
    fl = job_tray(P, "AccentTrayGrey", 0.2, -0.17, top - 0.001)
    lens_pair(P, 0.2, -0.16, fl, yaw=-10 * DEG)
    # ---- the tool tray in front of the heater
    tool_tray(P, 0.6, -0.17, top - 0.001)
    # baked: the pedestals' top-rail joints are in the mesh; the screws of the pulls are too small; the worktop's
    # laminate edge band along the front
    centre_footprint(P, extra)
    shapebake.detail("glazing_bench", extra, waves=0.0002, wavy=("Body",))
    return export("glazing_bench", P)


# --------------------------------------------------------------------------- the lens edger

def model_lens_edger():
    """Lens edging machine on its cabinet 0.65 x 0.60, 1.33 tall, its back to a wall (+Y).

    The real thing (a modern patternless edger): a rounded pale grey moulded machine 0.55 x 0.50 x 0.45 — a broad
    base block, the taller hood over the grinding chamber with an off-white lid framing a dark tinted window, a hinge
    at its back and a black finger lip at its front, a touchscreen in a black bezel leaning back on the hood's front
    — standing on a white laminate cabinet 0.65 x 0.60 x 0.85 with a pale grey top, a small upper front and a tall
    ventilated lower front (a drawer and a door that open, slim steel pulls) over a recessed dark plinth; the water tank inside feeds the
    machine through two hoses (a grey supply, a black drain) that leave the machine's side and run down the cabinet's
    side into rubber grommets.

    What reads at 3-5 m: the white cabinet with its handle strokes, the rounded grey machine on it, the dark window on
    the hood's top and the dark screen on its front, the two dark hoses down the side.

    Loot: none (the cabinet top is all machine; the hood is not flat)."""
    P = parts("Body", "TrimTop", "AccentKick", "AccentHandle", "AccentMachine", "AccentLid", "AccentGlass",
              "AccentBlack", "AccentScreen", "AccentHose", "AccentHoseDrain", "AccentRubber")
    extra = []
    W, D, H = 0.65, 0.6, 0.85
    yf, yb = -0.3, 0.296
    cx = W / 2 - 0.004                                        # the carcass's sides (4 mm inside the top's)
    zs = H - 0.022                                            # the cabinet top's underside
    # ---- the cabinet: a hollow carcass, a drawer over a door, a 22 mm pale grey top
    pedestal(P, -cx, cx, yf, yb, zs, (0.15, None))
    add(P, "TrimTop", s.rbox((W, D, 0.022), (0, 0, H - 0.011), r=0.004, seg=2))
    # the lower front's ventilation louvres (baked) and the tank's level window
    for i in range(8):
        extra.append(shapebake.plate((0.4, 0.008), (0, yf - 0.0002, 0.2 + 0.022 * i), "-Y", r=0.003, proud=0.0007))
    # ---- the machine
    z0 = H
    # one moulded shell: its side profile rises from a low front apron up a sloped console to the flat top over the
    # grinding chamber and drops square at the back; every edge rounded 3 cm
    shell = prism([(-0.25, 0.0), (0.25, 0.0), (0.25, 0.4), (0.21, 0.44), (-0.08, 0.44), (-0.12, 0.38), (-0.25, 0.16)],
                  "X", -0.275, 0.275)
    s.bevel_edges(shell, 0.03, 3, angle=20)
    add(P, "AccentMachine", posed([shell], (0, 0, z0 - 0.001))[0])
    add(P, "AccentBlack", s.rbox((0.56, 0.51, 0.022), (0, 0.0, z0 + 0.009), r=0.006, seg=1))   # the dark foot band
    # the lid on the flat top: an off-white frame round the tinted window, a hinge at the back, a lip at the front
    lz, ly = z0 + 0.443, 0.065
    add(P, "AccentLid", s.rbox((0.38, 0.22, 0.03), (-0.04, ly, lz), r=0.012, seg=2))
    add(P, "AccentGlass", s.rbox((0.3, 0.15, 0.008), (-0.04, ly - 0.004, lz + 0.014), r=0.004, seg=1))
    add(P, "AccentBlack", s.rcyl(0.01, 0.3, (-0.04, ly + 0.11, lz - 0.002), axis="X", seg=10, r=0.003, bevel_seg=1),
        s.rbox((0.1, 0.02, 0.012), (-0.04, ly - 0.115, lz - 0.002), r=0.005, seg=1))
    # the touchscreen on the sloped console, right of the middle
    slope = math.atan2(0.13, 0.22)
    scr = [s.rbox((0.17, 0.006, 0.12), (0, -0.012, 0), r=0.003, seg=1)]
    bez = [s.rbox((0.2, 0.03, 0.15), (0, 0.004, 0), r=0.008, seg=1)]
    posed(scr, (0.09, -0.185, z0 + 0.27), (-slope, 0, 0))
    posed(bez, (0.09, -0.185, z0 + 0.27), (-slope, 0, 0))
    add(P, "AccentScreen", *scr)
    add(P, "AccentBlack", *bez)
    # baked: the side vents, the base block's moulding seam, the power switch and the chuck's buttons
    for sx in (-1, 1):
        for i in range(5):
            extra.append(shapebake.plate((0.18, 0.007), (sx * 0.275, 0.1, z0 + 0.05 + 0.02 * i), "X" if sx > 0 else "-X",
                                         r=0.003, proud=0.0007))
    extra.extend(shapebake.rivets([(-0.2 + 0.03 * k, -0.25, z0 + 0.12) for k in range(3)], "-Y", r=0.008, h=0.001))
    # ---- the hoses: out of the machine's +X side at the back, down the cabinet's side into grommets
    for name, yy, r, zg in (("AccentHose", 0.17, 0.011, 0.55), ("AccentHoseDrain", 0.22, 0.015, 0.42)):
        add(P, "AccentRubber", s.rcyl(r + 0.008, 0.02, (0.272, yy, z0 + 0.07), axis="X", seg=10, r=0.003, bevel_seg=1),
            s.rcyl(r + 0.008, 0.014, (cx + 0.002, yy, zg), axis="X", seg=10, r=0.003, bevel_seg=1))
        add(P, name, s.tube([(0.275, yy, z0 + 0.07), (0.31, yy, z0 + 0.07), (W / 2 + r + 0.004, yy, z0 - 0.04),
                             (cx + r + 0.002, yy, zg + 0.12), (cx + r, yy, zg + 0.03), (cx - 0.004, yy, zg)],
                            r, res=1, segments_per=3))
        # a moulded clip holding the hose to the cabinet's side, part way down
        add(P, "AccentRubber", s.rbox((2 * r + 0.008, 2 * r + 0.012, 0.03), (cx + r + 0.001, yy, z0 - 0.2), r=0.004, seg=1))
    centre_footprint(P, extra)
    shapebake.detail("lens_edger", extra, waves=0.0002, wavy=("Body",))
    return export("lens_edger", P)


# --------------------------------------------------------------------------- the job tray rack

TRAYS = ("AccentTrayBlue", "AccentTrayRed", "AccentTrayGrey", "AccentTrayYellow")


def model_lens_tray_rack():
    """Wall rack of job trays 1.20 x 0.35 x 1.90, its back on the wall (+Y), the trays pulling out to -Y.

    The real thing (the glazing lab's job storage: every order's lenses and frame travel in their own tray): a white
    powder-coated sheet steel frame — two end panels with folded front edges, a middle panel, a top, a back sheet, a
    bottom shelf over a dark recessed plinth — with brushed steel runners on the panels carrying twelve rows of
    shallow moulded job trays in two columns, mixed blue, red, grey and a few yellow, some pulled a few centimetres
    out of line; each tray has a blank light label strip on its lip and holds an uncut lens pair, a frame leaning on
    its back wall or a white lens envelope.

    What reads at 3-5 m: the tall white frame, the dense ladder of coloured tray lips, the light label dashes, the
    ragged line where trays stick out.

    Loot: none (the top is at 1.90 m)."""
    P = parts("Body", "AccentKick", "AccentRunner", *TRAYS, "AccentLabel", "AccentLens", "AccentFrameBlack",
              "AccentFrameTortoise", "AccentEnvelope")
    extra = []
    rng = random.Random(1907)
    W, D, H = 1.2, 0.35, 1.9
    y0, y1 = -D / 2, D / 2
    t = 0.025                                                 # the panels' thickness (folded sheet)
    # ---- the frame
    for x in (-W / 2 + t / 2, W / 2 - t / 2):
        add(P, "Body", s.rbox((t, D, H - 0.022), (x, 0, (H - 0.022) / 2), r=0.004, seg=1))
    add(P, "Body", s.rbox((0.02, D - 0.008, H - 0.03), (0, -0.004, (H - 0.03) / 2), r=0.003, seg=1))
    add(P, "Body", s.rbox((W + 0.004, D + 0.004, 0.026), (0, 0, H - 0.013), r=0.004, seg=1))  # the top
    add(P, "Body", s.rbox((W - 2 * t + 0.008, 0.008, H - 0.04), (0, y1 - 0.006 - 0.002, H / 2), r=0.002, seg=1))  # back
    add(P, "Body", s.rbox((W - 2 * t + 0.008, D - 0.02, 0.02), (0, -0.002, 0.09), r=0.003, seg=1))       # bottom shelf
    add(P, "AccentKick", s.rbox((W - 2 * t + 0.006, 0.02, 0.082), (0, y0 + 0.04, 0.041), r=0.002, seg=1))
    # ---- the rows: runners on both sides of each bay, a tray on them
    bays = ((-W / 2 + t, -0.01), (0.01, W / 2 - t))
    td = 0.29
    for row in range(12):
        z = 0.14 + row * 0.138
        for bi, (bx0, bx1) in enumerate(bays):
            for xr in (bx0 + 0.006 - 0.002, bx1 - 0.006 + 0.002):
                add(P, "AccentRunner", s.rbox((0.012, D - 0.03, 0.016), (xr, -0.005, z - 0.006), r=0.0))
            colour = rng.choices(TRAYS, weights=(5, 4, 4, 1.5))[0]
            out = rng.choice((0.0, 0.0, 0.0, 0.008, 0.016, 0.024))      # some pulled out of line
            tx, ty = (bx0 + bx1) / 2, y0 + td / 2 + 0.026 - out          # (flush trays 26 mm behind the frame's face)
            fl = job_tray(P, colour, tx, ty, z, w=bx1 - bx0 - 0.018, d=td, h=0.045)
            what = rng.choice(("lens", "lens", "frame", "envelope", "frame", None))
            if what == "lens":
                lens_pair(P, tx + rng.uniform(-0.12, 0.12), ty + rng.uniform(-0.04, 0.06), fl, yaw=rng.uniform(-0.3, 0.3),
                          seg=8)
            elif what == "frame":
                frame_flat(P, rng.choice(("AccentFrameBlack", "AccentFrameTortoise")), rng, tx + rng.uniform(-0.1, 0.1),
                           ty + td / 2 - 0.022, fl, yaw=rng.uniform(-0.1, 0.1), lean=55 * DEG)
            elif what == "envelope":
                add(P, "AccentEnvelope", s.rbox((0.12, 0.17, 0.006), (tx + rng.uniform(-0.12, 0.12), ty + 0.02, fl + 0.003),
                                                r=0.0, rot=(0, 0, rng.uniform(-0.2, 0.2))))
    # baked: the panels' fixing screws and the runners' rivets on the end panels' inner faces
    for x, ax in ((-W / 2 + t, "X"), (W / 2 - t, "-X")):
        extra.extend(shapebake.rivets([(x, -0.1, 0.14 + 0.138 * row - 0.008) for row in range(12)], ax, r=0.004, h=0.001))
    centre_footprint(P, extra)
    shapebake.detail("lens_tray_rack", extra, waves=0.0002, wavy=("Body",))
    return export("lens_tray_rack", P)


MODELS = {
    "glazing_bench": model_glazing_bench,
    "lens_edger": model_lens_edger,
    "lens_tray_rack": model_lens_tray_rack,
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
