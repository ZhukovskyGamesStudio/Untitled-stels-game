"""The eye clinic's optician displays modelled as the things they are made of (skill designed-model): the wall display of
spectacle frames (frame_display_wall) and the free-standing four-sided frame tower (frame_display_tower). Brief:
Logs/designed/eye/brief.md.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_eye_frames.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=frame_display_wall,frame_display_tower bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material: light
ash), Accent… / Trim… (a part of another real material has a name of its own for AssetBuilder.Surfaces.PartSurfaces).
Nothing in these models opens: the wall unit's base panels are static, push-latch fronts.

The frames on show are one cheap shape repeated (~76 triangles a pair): the frame front as one 3 mm plate cut to the
spectacles' outline (two rims joined by a bridge, end pieces, a chamfered lower corner, a cat-eye lift on some), and two
lens slabs standing 1 mm proud of it on both faces inside the rims — so the rim reads as a coloured outline round a
pale glint. Temples are folded behind the front and hidden by it on the rail; they are not modelled.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_dental_reception import flat_caps  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_ward import export  # noqa: E402
from rooms2_work import prism, rod  # noqa: E402

DEG = math.pi / 180

# the frames' colours (each its own part, for its own material) and how often they are on show
FRAMES = (("AccentFrameBlack", 30), ("AccentFrameTortoise", 24), ("AccentFrameGold", 12), ("AccentFrameSteel", 12),
          ("AccentFrameRed", 8), ("AccentFrameBlue", 8), ("AccentFrameClear", 6))
METAL = ("AccentFrameGold", "AccentFrameSteel")

# frame shapes: lens width, lens height, rim, bridge, cat-eye lift of the outer top corner (metres)
SHAPES = {
    "rect": (0.050, 0.032, 0.0045, 0.018, 0.0),
    "deep": (0.046, 0.039, 0.005, 0.017, 0.0),
    "cat": (0.051, 0.033, 0.005, 0.018, 0.006),
    "wide": (0.055, 0.028, 0.004, 0.016, 0.0),
    "metal": (0.049, 0.035, 0.0026, 0.020, 0.0),
}


def pick_frame(rng):
    total = sum(w for _, w in FRAMES)
    t = rng.uniform(0, total)
    for name, w in FRAMES:
        t -= w
        if t <= 0:
            return name
    return FRAMES[0][0]


def spectacles(rng, colour):
    """One pair's frame front and lenses in its own frame: centred on x = 0, z = 0, its back face on y = 0, its front
    toward -Y. Returns (frame plate, [two lens slabs]) and the pair's half width."""
    kind = "metal" if colour in METAL else rng.choice(("rect", "rect", "deep", "cat", "wide"))
    lw, lh, rim, bridge, cat = SHAPES[kind]
    h, hb = lh / 2, bridge / 2
    L = hb + lw                                       # the lens's outer edge
    c = 1.6 * rim                                     # the lower corners' chamfer (the lens corner stays inside the rim)
    xi = hb - rim                                     # the rims' inner edges at the bridge
    right = [(L - 0.004, h + rim + cat * 0.7),        # the top, toward the end piece
             (L + rim, h + rim * 0.4 + cat),          # the end piece (raised on a cat-eye)
             (L + rim, -h - rim + c),
             (L + rim - c, -h - rim),
             (xi + c, -h - rim),
             (xi, -h - rim + c),                      # up the nose side
             (xi, h - 0.0045)]                        # the bridge's underside
    pts = right + [(-x, z) for x, z in reversed(right)]
    plate = flat_caps(prism(pts, "Y", -0.003, 0.0))
    lenses = [s.rbox((lw, 0.005, 2 * h), (sx * (hb + lw / 2), -0.0015, 0.0), r=0.0) for sx in (-1, 1)]
    return plate, lenses, L + rim


def hang(P, rng, centre, yaw, colour=None):
    """A pair hung by its bridge at centre (the back face of its front there), turned by yaw from facing -Y, a little
    out of true (a hand put it there)."""
    colour = colour or pick_frame(rng)
    plate, lenses, _ = spectacles(rng, colour)
    rot = (0.0, rng.uniform(-2.5, 2.5) * DEG, yaw + rng.uniform(-2.0, 2.0) * DEG)
    add(P, colour, s.place(plate, centre, rot))
    add(P, "AccentLens", *[s.place(b, centre, rot) for b in lenses])


# --------------------------------------------------------------------------- the wall display

def model_frame_display_wall():
    """Optician's wall display 1.80 wide x 0.35 deep x 2.10 tall, its back on the wall (+Y), frames to the shop (-Y).

    The real thing (the frame wall of a modern optician's): two 25 mm light-ash gables standing full height and full
    depth, an ash header box 14 cm deep on them with an opal light strip set in its face and an LED line under its front
    edge washing down over the frames; between the gables a satin-white back panel in two bays split by an ash mullion;
    in each bay five brushed-steel rails 35 mm off the back, eight pairs of frames a row hanging on them by their
    bridges (black and tortoise acetate, thin gold and steel metal, a few red, blue and clear); under it a closed base
    cabinet 0.80 high — three white push-latch panels with dark 4 mm joints over a navy plinth recessed 5 cm, an ash top
    30 mm thick.

    What reads at 3-5 m: the warm ash frame round the white field, the lit header, the rows of small dark outlines on
    the bright back, the white base with the navy shadow line at the floor.

    Loot: the base top at z 0.800, clear for x -0.86..0.86 over y -0.17..0.15 (the frames hang from z 0.95 up)."""
    rng = random.Random(31)
    P = parts("Body", "TrimTop", "AccentBack", "AccentPanel", "AccentGap", "AccentKick", "AccentSteel", "AccentLight",
              "AccentLens", *(n for n, _ in FRAMES))
    extra = []
    W, D, H = 1.80, 0.35, 2.10
    yf, yb = -D / 2, D / 2
    gt = 0.025                                        # the gables' thickness
    xg = W / 2 - gt                                   # their inner faces
    xi = xg + 0.002                                   # what spans between them goes 2 mm into them
    hz0 = 1.96                                        # the header's underside
    top_z = 0.80
    # ---- the ash carcass: gables, header box, mullion
    for sx in (-1, 1):
        add(P, "Body", s.rbox((gt, D, hz0 + 0.004), (sx * (W / 2 - gt / 2), 0, (hz0 + 0.004) / 2), r=0.004, seg=2))
    add(P, "Body", s.rbox((W, D, H - hz0), (0, 0, (hz0 + H) / 2), r=0.006, seg=2))
    add(P, "AccentLight", s.rbox((W - 0.2, 0.006, 0.032), (0, yf + 0.0015, (hz0 + H) / 2), r=0.002, seg=1),   # the opal strip
        s.rbox((W - 0.1, 0.022, 0.008), (0, yf + 0.05, hz0 - 0.002), r=0.002, seg=1))                    # the LED line
    back_y = yb - 0.012                               # the back panel's face
    add(P, "AccentBack", s.rbox((2 * xi, 0.012, hz0 - top_z + 0.004), (0, back_y + 0.006, (top_z + hz0) / 2), r=0.002,
                                seg=1))
    mull = (0.032, 0.066)
    add(P, "Body", s.rbox((mull[0], mull[1], hz0 - top_z + 0.004), (0, back_y - mull[1] / 2 + 0.002, (top_z + hz0) / 2),
                          r=0.004, seg=2))
    # ---- the base cabinet: navy plinth, the dark carcass behind the joints, three white panels, the ash top
    add(P, "AccentKick", s.rbox((2 * xi, D - 0.07, 0.103), (0, yf + 0.05 + (D - 0.07) / 2, 0.0515), r=0.003, seg=1))
    add(P, "AccentGap", s.rbox((2 * xi, D - 0.03, top_z - 0.03 - 0.09 + 0.004), (0, yf + 0.02 + (D - 0.03) / 2,
                                                                                 0.09 + (top_z - 0.12) / 2), r=0.0))
    pz0, pz1 = 0.103, top_z - 0.03 - 0.004
    pw = (2 * xg - 2 * 0.004) / 3
    for i in range(3):
        x = -xg + pw / 2 + i * (pw + 0.004)
        add(P, "AccentPanel", s.rbox((pw - 0.002, 0.019, pz1 - pz0), (x, yf + 0.003 + 0.0095, (pz0 + pz1) / 2), r=0.003,
                                     seg=1))
        extra.append(shapebake.plate((0.03, 0.03), (x, yf + 0.003 - 0.0002, pz1 - 0.06), "-Y", r=0.012, proud=0.0006))
    add(P, "TrimTop", s.rbox((2 * xi, D, 0.03), (0, 0, top_z - 0.015), r=0.004, seg=2))
    # ---- the rails and the frames on them: two bays, five rows, four pairs a bay
    ry = back_y - 0.035                               # the rails' axis
    rr = 0.005
    bays = ((-xg - 0.0025, -mull[0] / 2 + 0.003), (mull[0] / 2 - 0.003, xg + 0.0025))
    rows = (0.99, 1.18, 1.37, 1.56, 1.75)
    for z in rows:
        for x0, x1 in bays:
            add(P, "AccentSteel", rod((x0, ry, z), (x1, ry, z), rr, seg=6))
            extra += shapebake.rivets([(x, back_y - 0.0002, z) for x in (x0 + 0.03, x1 - 0.03)], "-Y", r=0.006, h=0.0008)
            span = x1 - x0
            for i in range(4):
                x = x0 + span * (i + 0.5) / 4 + rng.uniform(-0.012, 0.012)
                hang(P, rng, (x, ry - rr + 0.0012, z - 0.006), 0.0)
    for x in (-xg / 2, xg / 2):                       # the back panel's joints (two sheets a bay)
        extra.append(shapebake.plate((0.003, hz0 - top_z - 0.02), (x, back_y - 0.0002, (top_z + hz0) / 2), "-Y",
                                     r=0.001, proud=0.0006))
    centre_footprint(P, extra)
    shapebake.detail("frame_display_wall", extra, waves=0.0)
    return export("frame_display_wall", P)


# --------------------------------------------------------------------------- the tower

def model_frame_display_tower():
    """Free-standing optician's display tower 0.55 x 0.55 x 1.80, frames on all four faces, a mirror on one (+X).

    The real thing (the rotating-tower kind, here fixed): a navy plinth recessed under a 0.55 ash base board; a
    satin-white core 0.40 square rising to 1.75, its four corners covered by rounded ash posts; an ash cap 5 cm thick
    overhanging the core like the base; on each face three brushed-steel rods on stand-off brackets, 35 mm off the
    core, three pairs of frames hanging on each; on the +X face only the two lower rows, and above them a small mirror
    in an ash surround at eye height for trying frames on.

    What reads at 3-5 m: a slim white column banded by rows of dark frame outlines, the ash cap and base, the bright
    mirror on one side, the navy shadow at the floor.

    Loot: none planned (the cap at z 1.800 is clear over its whole 0.55 square but out of easy reach)."""
    rng = random.Random(47)
    P = parts("Body", "AccentBack", "AccentKick", "AccentSteel", "AccentMirror", "AccentLens", *(n for n, _ in FRAMES))
    extra = []
    S, H = 0.55, 1.80
    core = 0.40
    cz0, cz1 = 0.118, 1.752
    # ---- the plinth, the base board, the core, its corner posts, the cap
    add(P, "AccentKick", s.rbox((0.47, 0.47, 0.082), (0, 0, 0.041), r=0.004, seg=1))
    add(P, "Body", s.rbox((S, S, 0.04), (0, 0, 0.08 + 0.02), r=0.006, seg=2),
        s.rbox((S, S, 0.05), (0, 0, H - 0.025), r=0.008, seg=2))
    add(P, "AccentBack", s.rbox((core, core, cz1 - cz0), (0, 0, (cz0 + cz1) / 2), r=0.002, seg=1))
    pc = core / 2 - 0.01
    for sx in (-1, 1):
        for sy in (-1, 1):
            add(P, "Body", s.rbox((0.045, 0.045, cz1 - cz0), (sx * pc, sy * pc, (cz0 + cz1) / 2), r=0.012, seg=2,
                                  vertical_only=True))
    # ---- each face: rods on brackets, three pairs a rod
    rr, off = 0.005, 0.035
    rows = (0.90, 1.17, 1.44)
    for k, yaw in enumerate((0.0, 90 * DEG, 180 * DEG, -90 * DEG)):
        # the face's outward normal n and its tangent t (local +X after the turn)
        n = (math.sin(yaw), -math.cos(yaw))
        t = (math.cos(yaw), math.sin(yaw))

        def at(u, r, z):
            return (t[0] * u + n[0] * r, t[1] * u + n[1] * r, z)

        mirror = k == 1                               # the +X face
        for z in (rows[:2] if mirror else rows):
            ra = core / 2 + off                       # the rod's axis off the middle
            add(P, "AccentSteel", rod(at(-0.212, ra, z), at(0.212, ra, z), rr, seg=6))
            for u in (-0.15, 0.15):                   # its stand-off brackets
                add(P, "AccentSteel", rod(at(u, core / 2 - 0.003, z), at(u, ra + 0.002, z), 0.0065, seg=4))
            for u in (-0.137, 0.0, 0.137):            # (tight, as on a real tower: no room to jitter)
                c = at(u, ra + rr - 0.0012, z - 0.006)
                hang(P, rng, c, yaw)
        if mirror:                                    # the mirror at eye height in its ash surround
            zc, mw, mh = 1.43, 0.24, 0.36
            surround = s.rbox((mw + 0.04, 0.03, mh + 0.04), (0, -0.015 + 0.002, 0), r=0.008, seg=2)
            glass = s.rbox((mw, 0.006, mh), (0, -0.029, 0), r=0.002, seg=1)
            for name, b in (("Body", surround), ("AccentMirror", glass)):
                add(P, name, s.place(b, at(0, core / 2, zc), (0, 0, yaw)))
    centre_footprint(P, extra)
    shapebake.detail("frame_display_tower", extra, waves=0.0)
    return export("frame_display_tower", P)


MODELS = {
    "frame_display_wall": model_frame_display_wall,
    "frame_display_tower": model_frame_display_tower,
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
