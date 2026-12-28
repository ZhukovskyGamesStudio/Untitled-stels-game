"""The dental clinic's laboratory modelled as the things it is made of (skill designed-model): the technicians' double
bench on the wall (dental_lab_bench), the plaster corner with its sink and model trimmer (plaster_unit) and the CAD/CAM
milling machine standing in its own cabinet (milling_unit). Brief: Logs/designed/specialty/brief.md.

The look (a clean modern dental lab): white laminate cabinetry, a hard light grey worktop, brushed steel, moulded
off-white plastic equipment with pale grey and satin black details, pale yellow-white plaster casts.

Colours are the game's, not this file's (the part rules in SurfacesBuilder): since 2026-12-22 the casework is off-white
carcasses with pigeon-blue door and drawer fronts, wood tops on the dry benches and grey tops where it is wet; the
words below still describe the first, all-white look.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_dental_lab.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=dental_lab_bench,plaster_unit,milling_unit bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity); wall pieces have their back at +Y. Object names are material roles:
Body (the main material), Accent… / Trim… (a part of another real material has a name of its own for
AssetBuilder.Surfaces.PartSurfaces). The bench's and the plaster unit's fronts open (Items.Storage): drawers
BodyDrawer{n} with their trays, the sink's doors BodyDoor{n}, over hollow carcasses; a pull rides on its part
(AccentHandleDrawer{n} / AccentHandleDoor{n}). The milling machine's cabinet panel stays shut.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital import hollow_box  # noqa: E402
from hospital_dental_cabinets import swan_tap  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_lab import pull  # noqa: E402
from hospital_pharmacy import bullnose_top  # noqa: E402
from hospital_ward import export  # noqa: E402
from rooms2_work import rod  # noqa: E402

DEG = math.pi / 180


def drawer_bank(P, x0, x1, yf, zb, zt, heights, back, handle=0.18, n=0):
    """Drawer fronts (22 mm slabs, 3 mm gaps) stacked from zt down to zb between x0 and x1, their faces at yf; the last
    height None fills the rest; a slim steel bar pull near the top of each. Each opens (Items.Storage): BodyDrawer{n},
    its front and a tray back to `back`, its pull riding on it (AccentHandleDrawer{n}). Returns the next part number."""
    z = zt
    for h in heights:
        h = h or (z - zb)
        P[f"BodyDrawer{n}"] = [s.rbox((x1 - x0 - 0.003, 0.022, h), ((x0 + x1) / 2, yf + 0.011, z - h / 2), r=0.003, seg=1)] \
            + s.tray(x0 + 0.022, x1 - 0.022, yf + 0.024, back, z - h + 0.012, h - 0.03, t=0.01, r=0.0)
        P[f"AccentHandleDrawer{n}"] = pull((x0 + x1) / 2, z - 0.035, yf, out=-1, length=handle, r=0.0045, stand=0.018)
        z -= h + 0.003
        n += 1
    return n


# --------------------------------------------------------------------------- the lab bench

def jaw_cast(P, name, x, y, z, flip=False, yaw=0.0):
    """A trimmed plaster model of a jaw standing on z (or hanging under it if flip): a horseshoe-ish trimmed base 25 mm
    tall and the arch of teeth on it, the arch's open end to the back (+Y) turned by yaw."""
    c, sn = math.cos(yaw), math.sin(yaw)
    k = -1 if flip else 1

    def at(dx, dy):
        return x + c * dx - sn * dy, y + sn * dx + c * dy

    base = s.rbox((0.066, 0.058, 0.022), (0, 0, 0), r=0.018, seg=1, vertical_only=True)
    s.place(base, (*at(0, 0), z + k * 0.0105), (0, 0, yaw))
    pts = []
    for t in range(7):
        a = math.pi * (0.08 + 0.84 * t / 6)                      # the arch: a U open to +Y
        dx, dy = 0.024 * math.cos(a), -0.026 * math.sin(a) + 0.012
        pts.append((*at(dx, dy), z + k * 0.024))
    add(P, name, base, s.tube(pts, 0.0075, res=0, segments_per=1))


def articulator(P, x, y, z):
    """A small simple-hinge articulator standing on z at (x, y): a cast steel lower member with a post at the back, the
    upper member hinged on it, a pair of casts in occlusion between them, the incisal pin down at the front."""
    add(P, "AccentSteel", s.rbox((0.06, 0.085, 0.008), (x, y, z + 0.0035), r=0.002, seg=1, vertical_only=True),
        s.rbox((0.05, 0.012, 0.083), (x, y + 0.044, z + 0.0415), r=0.0),
        s.rbox((0.06, 0.085, 0.008), (x, y - 0.002, z + 0.073), r=0.002, seg=1, vertical_only=True),
        rod((x - 0.03, y + 0.046, z + 0.073), (x + 0.03, y + 0.046, z + 0.073), 0.006, seg=6),
        rod((x, y - 0.038, z + 0.077), (x, y - 0.038, z + 0.006), 0.0022, seg=6))
    jaw_cast(P, "AccentPlaster", x, y - 0.006, z + 0.007)
    jaw_cast(P, "AccentPlaster", x, y - 0.008, z + 0.0695, flip=True)


def workplace(P, extra, sx, top, yb):
    """One technician's place at the side sx of the bench (+1 / -1; mirrored): a recessed suction hole in the worktop
    with a round clear acrylic shield on a steel arm over it, an articulated task lamp at the outer end, the micromotor
    control box with its handpiece in a holder, a burner stub, a tray of plaster models and an articulator. Everything
    keeps out of the middle (|x| < 0.17 at the front half: the loot patch)."""
    hx, hy = sx * 0.43, -0.17                                 # the suction hole
    add(P, "AccentGrate", s.rcyl(0.05, 0.006, (hx, hy, top - 0.0155 + 0.003), seg=12, r=0.0))
    extra += [shapebake.plate((0.07, 0.006), (hx, hy + d, top - 0.0095), "Z", r=0.002, proud=0.0007)
              for d in (-0.024, -0.012, 0.0, 0.012, 0.024)]
    # the shield's arm: a post at the back (a flange on the worktop), an elbow, a reach forward, a clamp down to the disc
    px, py, pz = hx, 0.235, 1.30
    add(P, "AccentSteel", s.rcyl(0.03, 0.012, (px, py, top + 0.004), seg=10, r=0.0),
        rod((px, py, top), (px, py, pz), 0.012, seg=8),
        rod((px, py, pz - 0.012), (px, -0.05, pz - 0.012), 0.0095, seg=8),
        rod((px, -0.05, pz - 0.012), (px, -0.05, 1.212), 0.008, seg=6))
    add(P, "AccentJoint", s.rcyl(0.02, 0.04, (px, py, pz - 0.012), axis="X", seg=10, r=0.0),
        s.rcyl(0.017, 0.032, (px, -0.05, pz - 0.012), axis="X", seg=10, r=0.0),
        s.rbox((0.05, 0.022, 0.03), (px, -0.05, 1.212), r=0.006, seg=1, rot=(-35 * DEG, 0, 0)))
    # the shield: a 5 mm clear disc, its top leaning back 35 degrees, its bottom edge 9 cm over the hole
    add(P, "AccentGlass", s.rcyl(0.14, 0.005, (0, 0, 0), axis="Y", seg=24, r=0.0))
    s.place(P["AccentGlass"][-1], (hx, -0.13, 1.10), (-35 * DEG, 0, 0))
    # the task lamp at the outer end: a weighted foot, two arms, a sprung elbow, a conical head over the tray
    lx, ly = sx * 0.81, 0.24
    hdx, hdy, hdz = sx * 0.68, -0.07, 1.17
    ex, ey, ez = sx * 0.80, 0.08, 1.30
    add(P, "AccentLamp", s.rcyl(0.06, 0.022, (lx, ly, top + 0.009), seg=12, r=0.0),
        rod((lx, ly, top + 0.015), (ex, ey, ez), 0.0075, seg=6),
        rod((ex, ey, ez), (hdx, hdy, hdz + 0.035), 0.0065, seg=6),
        s.rcyl(0.046, 0.075, (hdx, hdy, hdz), seg=12, r=0.0, radius2=0.024))
    add(P, "AccentJoint", s.rcyl(0.015, 0.03, (ex, ey, ez), axis="X", seg=8, r=0.0),
        s.rcyl(0.014, 0.028, (lx, ly, top + 0.026), axis="X", seg=8, r=0.0))
    add(P, "AccentDisplay", s.rcyl(0.04, 0.004, (hdx, hdy, hdz - 0.037), seg=12, r=0.0))
    # the micromotor control box (off-white, a dark face with a speed knob) and the handpiece in its holder
    bx, by = sx * 0.30, 0.20
    add(P, "AccentDevice", s.rbox((0.13, 0.17, 0.068), (bx, by, top + 0.033), r=0.012, seg=1, taper=(0.96, 0.9)))
    add(P, "AccentDisplay", s.rbox((0.1, 0.008, 0.034), (bx, by - 0.081, top + 0.032), r=0.003, seg=1, rot=(-8 * DEG, 0, 0)))
    add(P, "AccentKnob", s.rcyl(0.014, 0.016, (bx + sx * 0.025, by - 0.09, top + 0.032), axis="Y", seg=10, r=0.0))
    extra += shapebake.rivets([(bx - sx * (0.02 + 0.014 * k), by - 0.0855, top + 0.032) for k in range(2)], "-Y",
                              r=0.004, h=0.0012)
    cx, cy = sx * 0.40, 0.06
    add(P, "AccentDevice", s.rbox((0.04, 0.045, 0.05), (cx, cy, top + 0.024), r=0.008, seg=1, vertical_only=True),
        s.rbox((0.04, 0.012, 0.045), (cx, cy + 0.02, top + 0.06), r=0.0))
    add(P, "AccentSteel", rod((cx, cy + 0.012, top + 0.035), (cx, cy - 0.03, top + 0.17), 0.009, seg=8),
        rod((cx, cy - 0.03, top + 0.168), (cx, cy - 0.036, top + 0.19), 0.004, seg=6))
    add(P, "AccentCable", s.tube([(cx, cy + 0.016, top + 0.03), (cx, cy + 0.03, top + 0.005), (bx + sx * 0.03, by - 0.09,
                                                                                               top + 0.004),
                                  (bx + sx * 0.03, by - 0.1, top + 0.012), (bx + sx * 0.03, by - 0.08, top + 0.015)],
                                 0.0035, res=0, segments_per=3))
    # the burner stub: a dark foot, a steel stem with its nozzle, the gas hose back to the panel
    ux, uy = sx * 0.64, 0.14
    add(P, "AccentKnob", s.rcyl(0.032, 0.02, (ux, uy, top + 0.009), seg=10, r=0.004, bevel_seg=1))
    add(P, "AccentSteel", s.rcyl(0.009, 0.1, (ux, uy, top + 0.065), seg=8, r=0.0),
        s.rcyl(0.012, 0.02, (ux, uy, top + 0.115), seg=8, r=0.0))
    add(P, "AccentCable", s.tube([(ux, uy + 0.025, top + 0.01), (ux, uy + 0.12, top + 0.006), (ux, yb + 0.003, top + 0.03)],
                                 0.004, res=0, segments_per=3))
    # a tray of plaster models (front, outer) and an articulator (front, inner)
    tx, ty = sx * 0.66, -0.20
    dish = s.boolean(s.rbox((0.2, 0.14, 0.02), (tx, ty, top + 0.009), r=0.006, seg=1),
                     s.rbox((0.194, 0.134, 0.02), (tx, ty, top + 0.009 + 0.003), r=0.0), "DIFFERENCE")
    add(P, "AccentTray", dish)
    jaw_cast(P, "AccentPlaster", tx - 0.048, ty - 0.005, top + 0.0015, yaw=8 * DEG)
    jaw_cast(P, "AccentPlaster", tx + 0.046, ty + 0.004, top + 0.0015, yaw=-12 * DEG)
    articulator(P, sx * 0.25, -0.12, top)


def model_dental_lab_bench():
    """Dental technician's double workbench 1.80 x 0.75, the worktop at 0.90, a low back panel and jar shelf to 1.35
    (the shield arms reach 1.31), its back on the wall (+Y).

    The real thing (a dental lab's casework for two technicians): three white laminate drawer pedestals — at both ends
    and in the middle — with knee holes between them, each under an apron front; a dark recessed plinth; a hard light
    grey 30 mm worktop with a rounded front; at each place a recessed suction hole with a round clear acrylic shield
    leaning over it on a steel arm from a post at the back, a small articulated task lamp, the micromotor's control box
    with its handpiece in a holder, a burner stub on its gas hose, a tray of pale plaster jaw models and a little steel
    articulator holding a pair of casts; behind, a low white back panel with a shelf of small jars behind a steel rail.

    What reads at 3-5 m: the long white block of drawer fronts with handle strokes over two dark knee holes, the grey
    worktop band, the two clear discs on their bent arms, the lamp heads, the row of jars on the shelf.

    Loot: the worktop at z 0.900, clear for x -0.15..0.15, y -0.36..0.02 (between the two places, at the front)."""
    P = parts("Body", "TrimTop", "AccentKick", "AccentHandle", "AccentGrate", "AccentSteel", "AccentJoint", "AccentGlass",
              "AccentLamp", "AccentDisplay", "AccentDevice", "AccentKnob", "AccentCable", "AccentTray", "AccentPlaster",
              "AccentJar", "AccentLid")
    extra = []
    W, top, yb = 1.8, 0.90, 0.375
    zs = top - 0.03
    pb = 0.357                                                # the back panel's face
    # ---- the worktop: rounded front, the two recessed suction holes (15 mm deep, their edges eased)
    slab = bullnose_top(-0.375, pb + 0.005, zs, top, -W / 2, W / 2, front=-1)
    for sx in (-1, 1):
        slab = s.boolean(slab, s.rcyl(0.055, 0.03, (sx * 0.43, -0.17, top), seg=16, r=0.0, rot=(0, 0, math.pi / 16)),
                         "DIFFERENCE")
    s.bevel_edges(slab, 0.002, 1, angle=50)
    add(P, "TrimTop", slab)
    # ---- the pedestals (ends and middle), the knee holes' backs and aprons, the plinths
    yfc, yf = -0.334, -0.352                                  # the carcass front (fronts run 4 mm into it), the fronts
    peds = ((-0.9, -0.6), (-0.15, 0.15), (0.6, 0.9))
    n = 0
    for x0, x1 in peds:                                       # (hollow: their drawers open)
        add(P, "Body", *s.cupboard(x0, x1, yfc, pb, 0.1, zs + 0.004, t=0.016, r=0.003 if abs(x0 + x1) > 0.1 else 0.0))
        add(P, "AccentKick", s.rbox((x1 - x0 - 0.03, pb - 0.02 - (yfc + 0.05), 0.104),
                                    ((x0 + x1) / 2, (yfc + 0.05 + pb - 0.02) / 2, 0.052), r=0.003, seg=1))
        n = drawer_bank(P, x0, x1, yf, 0.104, zs - 0.006, (0.15, 0.24, None), back=pb - 0.03, n=n)
    for x0, x1 in ((-0.6, -0.15), (0.15, 0.6)):
        add(P, "Body", s.rbox((x1 - x0 + 0.008, 0.02, zs - 0.3), ((x0 + x1) / 2, pb - 0.012, (0.3 + zs + 0.002) / 2),
                              r=0.0))
        # the apron is a shallow drawer (it opens too) in a carcass up under the worktop: a bottom, a back, no sides
        # of its own (the pedestals')
        h = 0.075
        P[f"BodyDrawer{n}"] = [s.rbox((x1 - x0 - 0.003, 0.022, h), ((x0 + x1) / 2, yf + 0.011, zs - 0.006 - h / 2),
                                      r=0.003, seg=1)] \
            + s.tray(x0 + 0.01, x1 - 0.01, yf + 0.024, yfc + 0.43, zs - 0.006 - h + 0.008, h - 0.022, t=0.008, r=0.0)
        P[f"AccentHandleDrawer{n}"] = pull((x0 + x1) / 2, zs - 0.04, yf, out=-1, length=0.22, r=0.0045, stand=0.018)
        n += 1
        add(P, "Body", s.rbox((x1 - x0 + 0.008, 0.45, 0.012), ((x0 + x1) / 2, yfc + 0.225, zs - 0.006 - h - 0.004), r=0.0),
            s.rbox((x1 - x0 + 0.008, 0.012, h + 0.01), ((x0 + x1) / 2, yfc + 0.444, zs + 0.004 - (h + 0.01) / 2), r=0.0))
    # ---- the low back panel, its jar shelf and rail
    add(P, "Body", s.rbox((W, yb - pb, 1.35 - zs), (0, (pb + yb) / 2, (zs + 1.35) / 2), r=0.004, seg=2))
    shz = 1.19
    add(P, "Body", s.rbox((W - 0.06, 0.1, 0.018), (0, pb - 0.05 + 0.004, shz), r=0.004, seg=2))
    for sx in (-1, 1):
        add(P, "AccentSteel", s.rbox((0.012, 0.1, 0.07), (sx * (W / 2 - 0.036), pb - 0.05 + 0.004, shz + 0.03), r=0.0))
    add(P, "AccentSteel", rod((-W / 2 + 0.03, pb - 0.092, shz + 0.05), (W / 2 - 0.03, pb - 0.092, shz + 0.05), 0.005, seg=6))
    k = 0
    for sx in (-1, 1):
        for j in range(5):
            x = sx * (0.15 + 0.15 * j)
            r, h = (0.024, 0.06) if (j + k) % 3 else (0.03, 0.045)
            add(P, "AccentJar", s.rcyl(r, h, (x, pb - 0.05, shz + 0.008 + h / 2), seg=8, r=0.0))
            add(P, "AccentLid", s.rcyl(r + 0.002, 0.014, (x, pb - 0.05, shz + 0.009 + h + 0.004), seg=8, r=0.0))
            k += 1
    for sx in (-1, 1):
        workplace(P, extra, sx, top, pb)
    # baked: the laminate's edge banding lines on the pedestal sides
    for sx in (-1, 1):
        extra.append(shapebake.plate((pb - yfc - 0.02, 0.003), (sx * (W / 2 + 0.0002), (yfc + pb) / 2, 0.11),
                                     "X" if sx > 0 else "-X", r=0.001, proud=0.0006))
    centre_footprint(P, extra)
    shapebake.detail("dental_lab_bench", extra, waves=0.0002, wavy=("Body",))
    return export("dental_lab_bench", P)


# --------------------------------------------------------------------------- the plaster unit

def model_trimmer(P, extra, cx, cy, z0):
    """A wet model trimmer standing on z0 at (cx, cy) ~0.30 x 0.35 x 0.35: a grey moulded motor housing on rubber feet,
    the abrasive wheel facing front (-Y) in a round chamber, a clear guard over the wheel's top half, a steel work
    table in front of the wheel, the water hose in at its side and the switch on the housing's flank."""
    w, d = 0.30, 0.34
    add(P, "AccentMachine", s.rbox((w, d - 0.08, 0.2), (cx, cy + 0.04, z0 + 0.012 + 0.1), r=0.03, seg=2, taper=(0.94, 0.95)))
    add(P, "AccentMachine", s.lathe([(0.0, 0.0), (0.145, 0.0), (0.15, 0.02), (0.15, 0.1), (0.13, 0.12), (0.0, 0.122)],
                                    seg=24, axis="-Y", loc=(cx, cy - 0.06, z0 + 0.19)))
    for sx in (-1, 1):
        for sy in (-1, 1):
            add(P, "AccentKnob", s.rcyl(0.016, 0.016, (cx + sx * (w / 2 - 0.04), cy + 0.04 + sy * 0.1, z0 + 0.007), seg=8,
                                        r=0.0))
    # the wheel (dark abrasive disc on a steel hub) in the chamber's face, the clear guard over its top half
    add(P, "AccentWheel", s.rcyl(0.116, 0.012, (cx, cy - 0.187, z0 + 0.19), axis="Y", seg=24, r=0.002, bevel_seg=1))
    add(P, "AccentSteel", s.rcyl(0.03, 0.02, (cx, cy - 0.196, z0 + 0.19), axis="Y", seg=12, r=0.004, bevel_seg=1))
    guard = s.rcyl(0.132, 0.05, (0, -0.025, 0), axis="Y", seg=24, r=0.004, bevel_seg=1)      # a hood shell: front at -0.05
    guard = s.boolean(guard, s.rcyl(0.125, 0.05, (0, -0.019, 0), axis="Y", seg=24, r=0.0, rot=(0, math.pi / 24, 0)),
                      "DIFFERENCE")
    guard = s.boolean(guard, s.rbox((0.4, 0.2, 0.2), (0, 0, -0.1 + 0.004), r=0.0), "DIFFERENCE")
    s.place(guard, (cx, cy - 0.172, z0 + 0.19))
    add(P, "AccentGlass", guard)
    # the work table: a steel plate on a bracket in front of the wheel's lower half
    add(P, "AccentSteel", s.rbox((0.2, 0.1, 0.008), (cx, cy - 0.2, z0 + 0.105), r=0.003, seg=1, rot=(4 * DEG, 0, 0)),
        s.rbox((0.04, 0.08, 0.06), (cx, cy - 0.15, z0 + 0.075), r=0.006, seg=1))
    # the hose in at the -X flank, the switch on the +X flank
    add(P, "AccentCable", s.tube([(cx - w / 2 + 0.01, cy - 0.02, z0 + 0.25), (cx - w / 2 - 0.014, cy + 0.02, z0 + 0.24),
                                  (cx - w / 2 - 0.01, cy + 0.14, z0 + 0.06), (cx - w / 2 + 0.03, cy + 0.17, z0 + 0.005)],
                                 0.006, res=1, segments_per=3))
    add(P, "AccentKnob", s.rbox((0.012, 0.03, 0.02), (cx + w / 2 * 0.94 + 0.002, cy + 0.03, z0 + 0.14), r=0.003, seg=1))
    extra += [shapebake.plate((0.12, 0.005), (cx - w / 2 * 0.96, cy + 0.06, z0 + 0.06 + 0.016 * k), "-X", r=0.002,
                              proud=0.0007) for k in range(4)]
    return z0 + 0.35


def model_plaster_unit():
    """Dental lab plaster corner 1.20 x 0.60, the worktop at 0.90, its back on the wall (+Y).

    The real thing (the dirty end of a dental lab): a white laminate base unit of two cupboard fronts and a drawer
    (they open) on a dark plinth; a hard light grey worktop with a short upstand; at its +X end a deep steel sink set into
    the top with a tall swan-neck tap; at the -X end a wet model trimmer (grey housing, the abrasive wheel facing front
    under a clear guard, a steel work table); at the back between them a small vibrator plate with a rubber mixing bowl
    standing on it, a paper sack of dental stone slumped against the wall and a lidded plaster tub.

    What reads at 3-5 m: the white block with handle strokes, the grey worktop band, the grey trimmer with its dark
    wheel at one end, the tap's arch over the steel sink at the other, the coloured bowl on the vibrator between.

    Loot: the worktop at z 0.900, clear for x -0.24..0.06, y -0.28..0.02 (between the trimmer and the sink)."""
    P = parts("Body", "TrimTop", "AccentKick", "AccentHandle", "AccentSink", "TrimTap", "AccentMachine", "AccentWheel",
              "AccentSteel", "AccentGlass", "AccentKnob", "AccentCable", "AccentVibrator", "AccentRubber", "AccentBowl",
              "AccentSack", "AccentTub", "AccentLid")
    extra = []
    W, top, yb = 1.2, 0.90, 0.30
    zs = top - 0.03
    sx_, sy_ = 0.33, -0.02                                    # the sink's middle
    slab = bullnose_top(-0.30, yb, zs, top, -W / 2, W / 2, front=-1)
    slab = s.boolean(slab, s.rbox((0.38, 0.36, 0.1), (sx_, sy_, top - 0.015), r=0.025, seg=3, vertical_only=True),
                     "DIFFERENCE")
    s.bevel_edges(slab, 0.002, 1, angle=50)
    add(P, "TrimTop", slab, s.rbox((W, 0.014, 0.08), (0, yb - 0.007 - 0.002, top + 0.037), r=0.004, seg=2))
    # ---- the base unit: carcass, plinth, the fronts (two drawers at -X, the sink's pair of doors), all opening
    yfc, yf = -0.26, -0.278
    bz0 = zs + 0.003 - 0.26                                   # the sink bowl's bottom
    zc = (0.1 + zs + 0.004) / 2
    # (hollow: the drawers' carcass -0.6..0.018, its +X side the sink cupboard's -X side; the sink cupboard a bottom
    # board, the bowl hanging into it from the top)
    add(P, "Body", *s.cupboard(-0.6, 0.018, yfc, yb, 0.1, zs + 0.004, t=0.018, r=0.003),
        s.rbox((0.574, yb - yfc - 0.016, 0.018), (0.305, (yfc + yb - 0.013) / 2, 0.109), r=0.0),
        s.rbox((0.018, yb - yfc, zs + 0.004 - 0.1), (0.591, (yfc + yb) / 2, zc), r=0.003, seg=1),
        s.rbox((0.574, 0.016, zs - 0.1), (0.305, yb - 0.009, zc - 0.001), r=0.0),
        s.rbox((0.574, 0.04, 0.05), (0.305, yfc + 0.021, zs - 0.022), r=0.0))
    add(P, "AccentKick", s.rbox((W - 0.04, 0.46, 0.104), (0, 0.03, 0.052), r=0.003, seg=1))
    zb, zt = 0.104, zs - 0.006
    n = drawer_bank(P, -0.6, -0.0, yf, zb, zt, (0.16, None), back=yb - 0.03, handle=0.24)
    for x0, x1, hx in ((0.0, 0.3, 0.26), (0.3, 0.6, 0.34)):   # (the sink's pair: they open from the middle)
        P[f"BodyDoor{n}"] = [s.rbox((x1 - x0 - 0.003, 0.022, zt - zb), ((x0 + x1) / 2, yf + 0.011, (zb + zt) / 2), r=0.003, seg=1)]
        P[f"AccentHandleDoor{n}"] = pull(hx, zt - 0.12, yf, out=-1, length=0.16, vertical=True, r=0.0045, stand=0.018)
        n += 1
    # ---- the sink: a deep steel bowl under the top (its rim 3 mm up into the slab), a waste, the swan-neck tap
    add(P, "AccentSink", hollow_box((0.42, 0.40, 0.26), (sx_, sy_, bz0 + 0.13), 0.012, r=0.03))
    add(P, "AccentSink", s.rcyl(0.035, 0.006, (sx_, sy_ + 0.06, bz0 + 0.014), seg=16, r=0.002, bevel_seg=1))
    swan_tap(P, sx_, 0.235, top, rise=0.3, reach=0.2)
    # ---- the model trimmer at the -X end
    model_trimmer(P, extra, -0.415, 0.06, top)
    # ---- the vibrator plate with the mixing bowl, the plaster sack against the wall, the tub
    vx, vy = -0.17, 0.17
    add(P, "AccentVibrator", s.rbox((0.17, 0.17, 0.075), (vx, vy, top + 0.036), r=0.014, seg=2, taper=(0.94, 0.94)))
    add(P, "AccentRubber", s.rbox((0.15, 0.15, 0.012), (vx, vy, top + 0.077), r=0.004, seg=1))
    add(P, "AccentKnob", s.rcyl(0.012, 0.012, (vx + 0.04, vy - 0.087, top + 0.035), axis="Y", seg=10, r=0.002, bevel_seg=1))
    add(P, "AccentBowl", s.lathe([(0.0, 0.0), (0.045, 0.0), (0.065, 0.025), (0.072, 0.06), (0.074, 0.075), (0.066, 0.076),
                                  (0.062, 0.062), (0.04, 0.012), (0.0, 0.01)], seg=16, loc=(vx, vy - 0.005, top + 0.081)))
    add(P, "AccentSack", s.rbox((0.2, 0.09, 0.3), (0.02, yb - 0.07, top + 0.14), r=0.035, seg=2, taper=(0.86, 0.7),
                                rot=(-7 * DEG, 0, 4 * DEG)))
    extra.append(shapebake.plate((0.18, 0.012), (0.022, yb - 0.12, top + 0.27), "-Y", r=0.004, proud=0.0008))
    add(P, "AccentTub", s.lathe([(0.0, 0.0), (0.056, 0.0), (0.064, 0.13), (0.0, 0.13)], seg=16, loc=(0.205, 0.225, top - 0.002)))
    add(P, "AccentLid", s.rcyl(0.069, 0.016, (0.205, 0.225, top + 0.132), seg=16, r=0.004, bevel_seg=1))
    centre_footprint(P, extra)
    shapebake.detail("plaster_unit", extra, waves=0.0002, wavy=("Body",))
    return export("plaster_unit", P)


# --------------------------------------------------------------------------- the milling machine

def model_milling_unit():
    """CAD/CAM dental milling machine in its own cabinet 0.60 x 0.70 x 1.65, standing free (its back may meet a wall).

    The real thing (a chairside / lab 5-axis mill on its stand): a white moulded machine body over a matching cabinet,
    the two parted by a dark shadow seam at 0.86; in the machine's upper half a big satin-black tinted window in a pale
    grey bezel over the milling chamber (the tinted glass reads as a dark pane); under the window a
    pale grey control strip with a small tilted touchscreen at the right and a round start button; the body's top
    edges well rounded; the cabinet below a single flush panel with a finger groove, on a recessed dark plinth;
    vents along the flanks and the service screws baked.

    What reads at 3-5 m: a tall plain white box with a big dark window high up, the thin grey bezel, the seam line,
    the small dark screen, the dark plinth line at the floor.

    Loot: none (the top at 1.65 is not a loot surface)."""
    P = parts("Body", "AccentKick", "AccentSeam", "AccentBezel", "AccentGlass", "AccentScreen", "AccentButton")
    extra = []
    W, D, H = 0.60, 0.70, 1.65
    zp, zm = 0.08, 0.86                                       # the plinth's top, the seam
    yf = -D / 2
    # ---- the cabinet and the machine body, a dark seam between them, the plinth
    add(P, "AccentKick", s.rbox((W - 0.06, D - 0.08, zp + 0.004), (0, 0.01, (zp + 0.004) / 2), r=0.004, seg=1))
    add(P, "Body", s.rbox((W, D, zm - 0.004 - zp), (0, 0, (zp + zm - 0.004) / 2), r=0.035, seg=2, vertical_only=True))
    add(P, "AccentSeam", s.rbox((W - 0.02, D - 0.02, 0.016), (0, 0, zm), r=0.004, seg=1))
    add(P, "Body", s.rbox((W, D, H - zm - 0.004), (0, 0, (zm + 0.004 + H) / 2), r=0.035, seg=3))
    # the cabinet's flush panel: a finger groove under its top edge, its outline baked
    extra.append(shapebake.plate((W - 0.06, zm - zp - 0.07), (0, yf - 0.0002, (zp + zm) / 2 - 0.01), "-Y", r=0.006,
                                 proud=0.0007))
    add(P, "AccentSeam", s.rbox((W - 0.16, 0.012, 0.014), (0, yf + 0.003, zm - 0.06), r=0.004, seg=1))
    # ---- the window: a pale grey bezel proud of the face, the dark tinted glass in it, the chamber behind
    wz0, wz1, ww = 1.16, 1.56, 0.46
    bez = s.rbox((ww + 0.05, 0.024, wz1 - wz0 + 0.05), (0, yf + 0.004, (wz0 + wz1) / 2), r=0.012, seg=2)
    bez = s.boolean(bez, s.rbox((ww, 0.2, wz1 - wz0), (0, yf, (wz0 + wz1) / 2), r=0.014, seg=2, rot=(0, 0, 0)),
                    "DIFFERENCE")
    s.bevel_edges(bez, 0.002, 1, angle=50)
    add(P, "AccentBezel", bez)
    add(P, "AccentGlass", s.rbox((ww + 0.006, 0.006, wz1 - wz0 + 0.006), (0, yf - 0.002, (wz0 + wz1) / 2), r=0.012, seg=2))
    # ---- the control strip under the window: a pale grey band, the tilted touchscreen, the start button
    add(P, "AccentBezel", s.rbox((ww + 0.05, 0.03, 0.17), (0, yf + 0.004, 1.03), r=0.012, seg=2))
    scr = s.rbox((0.15, 0.03, 0.1), (0, 0, 0), r=0.008, seg=2)
    s.place(scr, (0.12, yf - 0.014, 1.04), (-14 * DEG, 0, 0))
    add(P, "AccentBezel", scr)
    add(P, "AccentScreen", s.rbox((0.13, 0.004, 0.08), (0, 0, 0), r=0.003, seg=1))
    s.place(P["AccentScreen"][-1], (0.12, yf - 0.0295, 1.04 - 0.0035), (-14 * DEG, 0, 0))
    add(P, "AccentButton", s.rcyl(0.018, 0.016, (-0.15, yf - 0.012, 1.04), axis="Y", seg=14, r=0.003, bevel_seg=1))
    extra += shapebake.rivets([(-0.08 + 0.025 * k, yf - 0.0112, 1.04) for k in range(3)], "-Y", r=0.005, h=0.001)
    # ---- the vents on both flanks, the service screws
    for sx in (-1, 1):
        for k in range(8):
            extra.append(shapebake.plate((0.26, 0.007), (sx * (W / 2 + 0.0002), 0.08, 1.2 + 0.03 * k),
                                         "X" if sx > 0 else "-X", r=0.003, proud=0.0007))
        extra += shapebake.rivets([(sx * (W / 2 + 0.0002), y, z) for y in (-0.3, 0.3) for z in (0.95, 1.55)],
                                  "X" if sx > 0 else "-X", r=0.004, h=0.001)
    centre_footprint(P, extra)
    shapebake.detail("milling_unit", extra, waves=0.0002, wavy=("Body",))
    return export("milling_unit", P)


MODELS = {
    "dental_lab_bench": model_dental_lab_bench,
    "plaster_unit": model_plaster_unit,
    "milling_unit": model_milling_unit,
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
