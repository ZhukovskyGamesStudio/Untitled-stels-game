"""The repair shop's working furniture modelled as the things they are (skill designed-model; the shop's language of
garage.py): the mechanic's roll cab with its hutch (PropKind.ToolChest), the tyre storage rack (PropKind.TireRack),
an engine on its rotating stand (PropKind.EngineStand) and the car upgrade station, the garage's point of interest
(PropKind.Workbench, prefab Props/Workbench; the pickup's own bench is car_bench.py, another model).

They used to be boxes in garage.py (tool_chest, tire_rack, engine_stand) and poi.py (workbench). What makes each read
across a shop floor is how it is made: the stacked drawer fronts of a roll cab with the bright line of an aluminium pull
over a dark slot on each, the orange step beams and blue frames of a rack with tyres standing tread-out on its rails,
a cast-iron block with its aluminium head, black covers and a rusty manifold bolted by four arms to a red stand.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/garage_shop.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=tool_chest,tire_rack,engine_stand,workbench bakes their
      maps with them — shapebake.py)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot, X mirrored on import). Object names are material roles; a part of another real material
has its own name (AccentBeam, TrimPull, AccentBlock…). Nothing here moves (no BodyDoor / BodyDrawer parts).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402  (out_dir from the first argument after --)
import meshfix  # noqa: E402
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from rooms2_work import prism, revolve, rod  # noqa: E402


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


def blk(x0, x1, y0, y1, z0, z1, r=0.002, seg=1):
    """A board, tube or block by its extents."""
    return s.rbox((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), r=r, seg=seg)


def add(parts, name, *bms):
    """Shapes (or lists of them) onto a part."""
    lst = parts.setdefault(name, [])
    for b in bms:
        if isinstance(b, (list, tuple)):
            lst.extend(b)
        else:
            lst.append(b)


def moved(bms, loc=(0, 0, 0), rot=(0, 0, 0), scale=None):
    for b in bms:
        s.place(b, loc, rot, scale)
    return bms


# --------------------------------------------------------------------------- shared pieces

def pull(x0, x1, yf, zt, depth=0.024, height=0.022, lip=0.007):
    """A roll cab's drawer pull along the drawer's top edge: an extruded aluminium L — a flat bar standing out of the
    face, its front lip turned down; the slot behind the lip is the dark line under the bright one."""
    pts = [(yf + 0.003, zt), (yf - depth, zt), (yf - depth, zt - height), (yf - depth + lip, zt - height),
           (yf - depth + lip, zt - 0.009), (yf + 0.003, zt - 0.009)]
    return prism(pts, "X", x0, x1, bevel=0.0012, seg=1)


def drawer_bank(x0, x1, yf, z0, heights, gap=0.005, pull_in=0.025):
    """Drawer fronts stacked from z0 (bottom first): folded steel fronts 20 mm thick with `gap` between them, each with
    its pull at the top. Returns (fronts, pulls, top z)."""
    fronts, pulls = [], []
    z = z0
    for h in heights:
        fronts.append(blk(x0, x1, yf, yf + 0.02, z + gap / 2, z + h - gap / 2, r=0.004, seg=1))
        pulls.append(pull(x0 + pull_in, x1 - pull_in, yf, z + h - gap / 2 - 0.005))
        z += h
    return fronts, pulls, z


def caster(x, y, z_top, r=0.055, w=0.04, trail=0.018):
    """A swivel caster under a plate at z_top: the top plate, the swivel race, the fork's two cheeks, the axle and the
    wheel (its hub proud of the tread). Returns (steel, wheel)."""
    zc = r
    # (the small blocks square: their edges are rounded in the baked normal map — shapebake.RADIUS)
    plate = s.rbox((r * 1.6, r * 1.3, 0.008), (x, y, z_top), r=0.0)
    race = s.rcyl(r * 0.55, 0.016, (x, y, z_top - 0.011), seg=8, r=0.002, bevel_seg=1)
    fork_top = z_top - 0.017
    cheeks = [blk(x + sx * (w / 2 + 0.002) - 0.003, x + sx * (w / 2 + 0.002) + 0.003, y + trail - r * 0.45, y + trail + r * 0.45,
                  zc - 0.012, fork_top + 0.004, r=0.0) for sx in (-1, 1)]
    bridge = blk(x - w / 2 - 0.006, x + w / 2 + 0.006, y + trail - r * 0.42, y + trail + r * 0.42, fork_top - 0.006, fork_top + 0.003, r=0.0)
    wheel = s.rcyl(r, w, (x, y + trail, zc), axis="X", seg=14, r=min(0.008, r * 0.2), bevel_seg=1)
    hub = s.rcyl(r * 0.45, w + 0.016, (x, y + trail, zc), axis="X", seg=8, r=0.002, bevel_seg=1)   # (the axle's boss)
    return [plate, race, *cheeks, bridge, hub], [wheel]


def tyre(loc, axis="X", R=0.31, w=0.205, seg=18):
    """A tyre without its wheel: the bead opening, the bulging sidewalls, the rounded shoulders and the flat tread.
    Returns (tyre, tread ribs for the bake)."""
    prof = [(R * 0.62, -w / 2 + 0.016), (R * 0.8, -w / 2), (R * 0.94, -w * 0.45), (R, -w * 0.28),
            (R, w * 0.28), (R * 0.94, w * 0.45), (R * 0.8, w / 2), (R * 0.62, w / 2 - 0.016)]
    rot = {"X": (0, math.pi / 2, 0), "Y": (math.pi / 2, 0, 0), "Z": (0, 0, 0)}[axis]
    bm = s.place(revolve(prof, seg=seg), (0, 0, 0), rot)
    s.place(bm, loc)
    ribs = []                                         # the tread blocks between four grooves, a hair proud (bake only)
    for z0, z1 in ((-w * 0.31, -w * 0.19), (-w * 0.15, -w * 0.03), (w * 0.03, w * 0.15), (w * 0.19, w * 0.31)):
        rb = revolve([(R - 0.004, z0), (R + 0.0012, z0), (R + 0.0012, z1), (R - 0.004, z1)], seg=seg * 3)
        ribs.append(s.place(s.place(rb, (0, 0, 0), rot), loc))
    return bm, ribs


def engine(parts, names, loc, rot_z=0.0):
    """An inline four on its own: the crank's axis along X, its rear face (the bellhousing flange) at x = 0, the front
    (pulleys, timing cover) towards -X, the crank at (y, z) = (0, 0); the exhaust on -Y, the intake on +Y. A cast-iron
    block in two steps (cylinders over a wider crankcase) with freeze plugs and mount bosses, the aluminium head, a
    black pressed valve cover with its oil cap, the black pan with its rail, the timing cover with the belt over the
    crank, water pump and alternator pulleys, a rusty cast manifold with four runners into a log, the intake's runners
    and plenum, the starter, the oil filter and the dipstick's loop, two lifting eyes on the head.
    names maps the roles (block, alloy, black, rust, filter, steel) to part names; placed at loc, turned rot_z."""
    P = {k: [] for k in ("block", "alloy", "black", "rust", "filter", "steel")}
    P["block"] += [blk(-0.03, 0.002, -0.2, 0.2, -0.16, 0.22, r=0.008, seg=2),          # the bellhousing flange
                   blk(-0.395, -0.02, -0.13, 0.13, 0.03, 0.225, r=0.012, seg=2),        # the cylinders
                   blk(-0.39, -0.02, -0.155, 0.155, -0.085, 0.06, r=0.012, seg=2)]      # the crankcase, a step wider
    for sy in (-1, 1):
        P["block"].append(blk(-0.25, -0.15, sy * 0.15 - 0.02, sy * 0.15 + 0.02, -0.04, 0.03, r=0.006))   # mount bosses
        for x in (-0.33, -0.21, -0.09):                                                                  # freeze plugs
            P["steel"].append(s.rcyl(0.022, 0.012, (x, sy * 0.13, 0.12), axis="Y", seg=8, r=0.002, bevel_seg=1))
    P["alloy"].append(blk(-0.41, -0.012, -0.135, 0.135, 0.218, 0.33, r=0.01, seg=2))                    # the head
    cover = s.rbox((0.37, 0.22, 0.085), (-0.215, 0.0, 0.365), r=0.026, seg=3)
    P["black"] += [cover, blk(-0.405, -0.025, -0.118, 0.118, 0.325, 0.342, r=0.004)]                   # valve cover, its rail
    P["black"] += [s.rbox((0.3, 0.025, 0.012), (-0.215, sy * 0.045, 0.408), r=0.005, seg=1) for sy in (-1, 1)]   # its ribs
    P["filter"].append(s.rcyl(0.028, 0.028, (-0.33, 0.04, 0.415), seg=14, r=0.005, bevel_seg=1))                # oil cap
    P["black"] += [s.rbox((0.33, 0.25, 0.14), (-0.21, 0.0, -0.15), r=0.02, seg=2, taper=(1.03, 1.08)),
                   blk(-0.38, -0.035, -0.152, 0.152, -0.096, -0.078, r=0.003)]                          # oil pan, its rail
    P["steel"].append(s.rcyl(0.012, 0.02, (-0.27, 0.0, -0.225), seg=8, r=0.002, bevel_seg=1))           # drain plug
    P["black"].append(s.rbox((0.04, 0.25, 0.38), (-0.405, 0.0, 0.09), r=0.03, seg=2))                  # timing cover
    # the front: crank pulley with its damper ring, water pump pulley, alternator (on +Y, low) and the belt round them
    P["steel"] += [s.rcyl(0.075, 0.03, (-0.44, 0.0, 0.0), axis="X", seg=16, r=0.004, bevel_seg=1),
                   s.rcyl(0.05, 0.05, (-0.43, 0.0, 0.0), axis="X", seg=12, r=0.004, bevel_seg=1),
                   s.rcyl(0.055, 0.025, (-0.437, 0.0, 0.17), axis="X", seg=14, r=0.004, bevel_seg=1),
                   s.rcyl(0.032, 0.03, (-0.437, 0.2, 0.08), axis="X", seg=12, r=0.003, bevel_seg=1)]
    P["alloy"] += [s.rcyl(0.065, 0.13, (-0.35, 0.2, 0.08), axis="X", seg=14, r=0.01, bevel_seg=1),
                   blk(-0.36, -0.33, 0.12, 0.2, 0.06, 0.1, r=0.004)]                                   # alternator, bracket
    belt = [(-0.44, 0.0, -0.08), (-0.44, -0.06, -0.05), (-0.44, -0.06, 0.18), (-0.44, 0.0, 0.228), (-0.44, 0.05, 0.2),
            (-0.44, 0.215, 0.11), (-0.44, 0.215, 0.05), (-0.44, 0.07, -0.05), (-0.44, 0.0, -0.08)]
    P["black"].append(s.tube(belt, 0.006, res=1, smooth=False))
    # the exhaust manifold: four runners out of the head's -Y side bending down into a log, the down pipe flange
    for k in range(4):
        x = -0.35 + k * 0.095
        P["rust"].append(s.rbox((0.06, 0.016, 0.05), (x, -0.139, 0.275), r=0.004, seg=1))                # port flange
        P["rust"].append(s.tube([(x, -0.135, 0.275), (x, -0.19, 0.27), (x * 0.8 - 0.04, -0.215, 0.215)], 0.021, res=1,
                                smooth=True, segments_per=2))
    P["rust"].append(s.rcyl(0.034, 0.36, (-0.205, -0.218, 0.2), axis="X", seg=12, r=0.008, bevel_seg=1))
    P["rust"].append(s.rcyl(0.045, 0.02, (-0.03, -0.218, 0.2), axis="X", seg=12, r=0.004, bevel_seg=1))
    # the intake: four runners up and out of the +Y side into the plenum, the throttle body at its front
    for k in range(4):
        x = -0.35 + k * 0.095
        P["alloy"].append(s.tube([(x, 0.13, 0.28), (x, 0.2, 0.29), (x, 0.24, 0.33)], 0.02, res=1, smooth=True, segments_per=2))
    P["alloy"] += [s.rcyl(0.045, 0.36, (-0.205, 0.245, 0.34), axis="X", seg=12, r=0.012, bevel_seg=1),
                   s.rcyl(0.036, 0.07, (-0.41, 0.245, 0.34), axis="X", seg=14, r=0.005, bevel_seg=1)]
    P["black"].append(s.rcyl(0.045, 0.15, (-0.07, 0.19, -0.03), axis="X", seg=14, r=0.008, bevel_seg=1))   # starter
    P["filter"].append(s.rcyl(0.045, 0.11, (-0.12, -0.205, -0.02), axis="Y", seg=12, r=0.008, bevel_seg=1))   # oil filter
    P["filter"].append(s.tube([(-0.3, -0.15, 0.0), (-0.3, -0.172, 0.1), (-0.3, -0.172, 0.24), (-0.3, -0.172, 0.27)],
                              0.005, res=1, smooth=False))                                                    # dipstick
    P["filter"].append(s.rcyl(0.018, 0.008, (-0.3, -0.172, 0.285), axis="Y", seg=10, r=0.002, bevel_seg=1))
    for x in (-0.39, -0.04):                                                                                   # lifting eyes
        P["steel"].append(blk(x - 0.006, x + 0.006, -0.03, 0.03, 0.31, 0.425, r=0.003))
    for k, bms in P.items():
        moved(bms, loc, (0, 0, rot_z))
        add(parts, names[k], bms)
    return [(x, 0.0, 0.425) for x in (-0.39, -0.04)]


# --------------------------------------------------------------------------- the roll cab

def model_tool_chest():
    """The mechanic's roll cab 1.06 x 0.5 with a hutch, 1.46 tall (footprint as before). A red powder-coated carcass on
    four 5-inch casters, seven full-width drawers (deep at the bottom, shallow at the top) with 5 mm dark gaps and an
    extruded aluminium pull along each one's top edge, a top rail with the maker's badge and the lock, a stainless work
    top at 1.06 (Furnisher leaves a thing on it at 1.06, in the middle), a shallow hutch of three drawers and a lid at
    its back, a tubular side handle on one end, a raised pressed panel on each side and the back, black corner bumpers.
    What reads at 3-5 m: the red block striped by bright pulls over dark slots, the steel top, the casters' shadow."""
    parts = {}
    W, yfr, yb = 0.53, -0.215, 0.245             # half width, the carcass's front and back
    z0, ztop = 0.15, 1.036
    body = [blk(-W, -W + 0.025, yfr, yb, z0, ztop, r=0.011, seg=3), blk(W - 0.025, W, yfr, yb, z0, ztop, r=0.011, seg=3),
            blk(-W + 0.02, W - 0.02, yfr + 0.002, yb - 0.003, z0 + 0.002, z0 + 0.028, r=0.003),   # the base pan
            blk(-W + 0.02, W - 0.02, yb - 0.017, yb - 0.003, z0 + 0.02, ztop - 0.004),            # the back
            blk(-W + 0.02, W - 0.02, yfr - 0.007, yb - 0.01, 1.008, ztop - 0.002, r=0.003)]       # the top rail
    fronts, pulls, ztop_d = drawer_bank(-0.502, 0.502, -0.222, 0.178, (0.215, 0.15, 0.11, 0.1, 0.085, 0.085, 0.085))
    body += fronts
    add(parts, "Accent", blk(-0.508, 0.508, -0.2, -0.188, 0.172, 1.012))                  # the dark slides behind the gaps
    add(parts, "TrimPull", pulls)
    for sx in (-1, 1):                                                                     # raised pressed side panels
        body.append(s.rbox((0.006, 0.37, 0.7), (sx * (W + 0.001), 0.015, 0.6), r=0.0028, seg=2))
    body.append(s.rbox((0.9, 0.006, 0.7), (0, yb + 0.001, 0.6), r=0.0028, seg=2))
    add(parts, "TrimBadge", s.rbox((0.16, 0.006, 0.018), (-0.18, yfr - 0.009, 1.022), r=0.002, seg=1),
        s.rcyl(0.011, 0.012, (0.44, yfr - 0.01, 1.022), axis="Y", seg=12, r=0.002, bevel_seg=1))
    # the work top: stainless sheet with turned-down edges
    add(parts, "TrimTop", blk(-0.545, 0.545, -0.24, 0.252, ztop - 0.003, 1.06, r=0.006, seg=2))
    # the hutch: a slim chest of three drawers and a lid at the back of the top
    hy0, hy1, hz0 = 0.09, 0.248, 1.057
    body += [blk(-0.52, -0.5, hy0, hy1, hz0, 1.4, r=0.003), blk(0.5, 0.52, hy0, hy1, hz0, 1.4, r=0.003),
             blk(-0.505, 0.505, hy1 - 0.014, hy1 - 0.003, hz0 + 0.007, 1.398), blk(-0.505, 0.505, hy0 + 0.003, hy1 - 0.003, hz0 + 0.002, hz0 + 0.012)]
    f2, p2, zt2 = drawer_bank(-0.497, 0.497, hy0 - 0.008, hz0 + 0.008, (0.115, 0.105, 0.105), pull_in=0.04)
    body += f2
    add(parts, "TrimPull", p2)
    add(parts, "Accent", blk(-0.503, 0.503, hy0 + 0.014, hy0 + 0.024, hz0 + 0.01, zt2))
    body.append(blk(-0.53, 0.53, hy0 - 0.014, hy1 + 0.004, 1.398, 1.442, r=0.008, seg=2))   # the lid
    add(parts, "TrimBadge", s.rbox((0.07, 0.01, 0.035), (0, hy0 - 0.016, 1.41), r=0.003, seg=1))   # its hasp
    # side handle on +X (Unity -X), black corner bumpers at the foot
    add(parts, "TrimHandle", s.tube([(W - 0.004, -0.15, 0.93), (W + 0.04, -0.13, 0.93), (W + 0.04, 0.13, 0.93),
                                     (W - 0.004, 0.15, 0.93)], 0.012, res=1, smooth=False),
        [s.rbox((0.02, 0.04, 0.05), (W + 0.006, sy * 0.14, 0.93), r=0.005, seg=1) for sy in (-1, 1)])
    add(parts, "AccentBumper", [s.rbox((0.036, 0.036, 0.09), (sx * (W - 0.012), sy, 0.2), r=0.008, seg=1)
                                for sx in (-1, 1) for sy in (yfr - 0.004, yb - 0.012)])
    for sx in (-1, 1):
        for sy in (-0.15, 0.17):
            steel, wheel = caster(sx * 0.44, sy, z0 + 0.002, r=0.055, w=0.04)
            add(parts, "TrimCaster", steel)
            add(parts, "Accent", wheel)
    parts["Body"] = body
    parts = {k: parts[k] for k in ["Body"] + [k for k in parts if k != "Body"]}
    # only in the baked maps: the pulls' screws, spot welds down the sides' front edges, the lid's piano hinge knuckles
    extra = []
    for z in (0.178 + sum((0.215, 0.15, 0.11, 0.1, 0.085, 0.085, 0.085)[:k + 1]) - 0.0135 for k in range(7)):
        extra += shapebake.rivets([(x, -0.246, z) for x in (-0.46, 0.46)], "-Y", r=0.0035, h=0.001)
    for sx, ax in ((-1, "-X"), (1, "X")):
        extra += shapebake.rivets([(sx * W, -0.2, 0.2 + i * 0.1) for i in range(9)], ax, r=0.003, h=0.0007)
    extra += [shapebake.plate((0.03, 0.012), (-0.45 + i * 0.075, hy1 + 0.004, 1.43), "Y", r=0.003, proud=0.001) for i in range(13)]
    shapebake.detail("tool_chest", extra, waves=0.0004, wavy=("Body",))
    return export("tool_chest", parts)


# --------------------------------------------------------------------------- the tyre rack

RACK_LEVELS = (0.10, 0.73, 1.36)        # the step beams' tops; the rails lie on the cross bars at these heights
RAIL_Y = 0.085                          # the tyre rails' offset from the middle (front / back)


def model_tire_rack():
    """Tyre storage rack 2.0 x 0.62 x 2.0 (footprint as before). Two blue end frames of roll-formed uprights (C
    section, 60 x 45 mm) on base plates, braced by horizontal and diagonal struts; at three levels a pair of orange box
    step beams front and back, galvanised cross bars between them and two round rails close together on saddles, the
    tyres standing on them tread down, 2 cm over the beams and 8 cm clear of the end frames. Fifteen tyres: seven low, five in the middle, three at the top, from the left end.
    What reads at 3-5 m: the black wall of tyres in three rows, the strong orange beam lines, the blue frames at the ends."""
    parts = {}
    X, Y = 0.97, 0.265                    # the uprights' centres
    body, beams, trim, tyres, ribs = [], [], [], [], []
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * X, sy * Y
            # a C section: web towards the outside of the rack, flanges inwards (front / back)
            prof = [(-0.03, -0.0225), (0.03, -0.0225), (0.03, 0.0225), (-0.03, 0.0225), (-0.03, 0.0165), (0.024, 0.0165),
                    (0.024, -0.0165), (-0.03, -0.0165)]
            prof = [(x + px * sx, y + py) for px, py in prof]
            body.append(prism(prof, "Z", 0.008, 2.0, bevel=0.0012))
            trim.append(blk(x - 0.05, x + 0.05, y - 0.045, y + 0.045, 0.0, 0.009, r=0.002))         # base plate
        # the end frame's bracing: horizontals and diagonals between front and back uprights (on the web's inside)
        xb = sx * (X - 0.012)
        for z in (0.2, 1.05, 1.9):
            body.append(blk(xb - 0.012, xb + 0.012, -Y + 0.012, Y - 0.012, z - 0.015, z + 0.015, r=0.003))
        for z0, z1, d in ((0.2, 1.05, 1), (1.05, 1.9, -1)):
            body.append(rod((xb, -d * (Y - 0.02), z0 + 0.02), (xb, d * (Y - 0.02), z1 - 0.02), 0.011, seg=8))
    for zt in RACK_LEVELS:
        for sy in (-1, 1):                # step beams on the uprights' flanges, outside them
            y = sy * (Y + 0.0225 + 0.018)
            beams.append(blk(-X - 0.035, X + 0.035, y - 0.02, y + 0.02, zt - 0.08, zt, r=0.004, seg=1))
            for sx in (-1, 1):            # the beam's end connector plates, on the upright's face
                beams.append(blk(sx * X - 0.032, sx * X + 0.032, y - sy * 0.002 - 0.004, y - sy * 0.002 + 0.004, max(0.012, zt - 0.12), zt + 0.01, r=0.002))
        for x in (-0.9, -0.3, 0.3, 0.9):  # cross bars from beam to beam, their tops level with the beams'
            trim.append(blk(x - 0.02, x + 0.02, -Y - 0.03, Y + 0.03, zt - 0.03, zt, r=0.0))
        for y in (-RAIL_Y, RAIL_Y):       # the rails the tyres stand on, close together: a tyre rides on top of them
            trim.append(s.rcyl(0.017, 2 * X - 0.02, (0, y, zt + 0.015), axis="X", seg=10, r=0.003, bevel_seg=1))
        for x in (-0.9, -0.3, 0.3, 0.9):  # saddles where a rail crosses a cross bar (the rail is welded down on them)
            for y in (-RAIL_Y, RAIL_Y):
                trim.append(blk(x - 0.024, x + 0.024, y - 0.02, y + 0.02, zt - 0.002, zt + 0.008, r=0.002))
    # 185/70 R13 tyres (0.57 m): standing on the two rails, their bottoms 2 cm over the beams, clear of the end frames
    R, w, pitch = 0.285, 0.185, 0.215
    lift = math.sqrt((R + 0.017) ** 2 - RAIL_Y ** 2) - 0.002        # the tyre's centre over its rails (2 mm sunk)
    x_first = -X + 0.03 + 0.085 + w / 2                              # 8.5 cm from the upright's inner face
    rows = [(0, list(range(7))), (1, list(range(5))), (2, [0, 1, 2])]
    for lvl, ks in rows:
        zc = RACK_LEVELS[lvl] + 0.015 + lift
        for k in ks:
            t, rb = tyre((x_first + k * pitch, 0.0, zc), "X", R, w, seg=18)
            tyres.append(t)
            ribs += rb
    parts["Body"] = body
    parts["AccentBeam"] = beams
    parts["Accent"] = tyres
    parts["Trim"] = trim
    extra = list(ribs)
    for sx in (-1, 1):                    # anchor bolts in the base plates, connector rivets on the beams' ends
        for sy in (-1, 1):
            extra += shapebake.rivets([(sx * X + dx, sy * Y + dy, 0.009) for dx in (-0.035, 0.035) for dy in (-0.03, 0.03)], "Z", r=0.006, h=0.002)
    shapebake.detail("tire_rack", extra, waves=0.0002, wavy=("Body",))
    return export("tire_rack", parts)


# --------------------------------------------------------------------------- the engine stand

ENGINE_NAMES = {"block": "AccentBlock", "alloy": "TrimAlloy", "black": "AccentBlack", "rust": "AccentManifold",
                "filter": "AccentFilter", "steel": "Trim"}


def model_engine_stand():
    """An engine on a rotating stand (footprint Blender x -0.44..0.34, y +-0.46: as before). The stand: red square
    tube — a cross member under the post, a spine forward under the engine and a shorter front cross member, four
    3-inch casters, the post with its gussets, the sleeve at the top, the head tube with its round mounting plate, four
    flat arms out to the engine's rear face on bolts and spacers, the turning lever and the locking pin. The engine
    (engine()): an inline four bolted by its bellhousing face, the crank at 0.70, the valve cover's top at 1.10 (the
    furnisher leaves a thing on it at 1.14).
    What reads at 3-5 m: the dark iron block under its pale head and black cover, the rusty manifold across the front,
    the pulleys at its end, the red T of the stand on its casters and the post holding the engine out in the air."""
    parts = {}
    body, steel = [], []
    zc = 0.70
    body += [blk(0.22, 0.28, -0.43, 0.43, 0.1, 0.16, r=0.004, seg=2),          # the cross member under the post
             blk(-0.4, 0.27, -0.03, 0.03, 0.1, 0.16, r=0.004, seg=2),          # the spine
             blk(-0.4, -0.34, -0.3, 0.3, 0.1, 0.16, r=0.004, seg=2),           # the front cross member
             blk(0.215, 0.285, -0.035, 0.035, 0.155, zc + 0.05, r=0.004, seg=2)]   # the post
    body.append(prism([(0.218, 0.155), (0.218, 0.36), (0.03, 0.155)], "Y", -0.006, 0.006, bevel=0.001))   # gussets
    for sy in (-1, 1):
        body.append(prism([(sy * 0.032, 0.155), (sy * 0.032, 0.33), (sy * 0.2, 0.155)], "X", 0.244, 0.256, bevel=0.001))
    add(parts, "Accent", [blk(x0, x1, y0, y1, 0.104, 0.156, r=0.004) for x0, x1, y0, y1 in
                          ((0.218, 0.282, -0.44, -0.425), (0.218, 0.282, 0.425, 0.44), (-0.406, -0.392, -0.026, 0.026),
                           (-0.396, -0.344, -0.307, -0.293), (-0.396, -0.344, 0.293, 0.307))])            # tube end plugs
    body.append(s.rcyl(0.046, 0.1, (0.25, 0.0, zc), axis="X", seg=16, r=0.006, bevel_seg=1))              # the sleeve
    body.append(s.rcyl(0.033, 0.25, (0.195, 0.0, zc), axis="X", seg=14, r=0.004, bevel_seg=1))            # the head tube
    body.append(s.rcyl(0.085, 0.014, (0.076, 0.0, zc), axis="X", seg=20, r=0.003, bevel_seg=1))           # mounting plate
    for dy, dz in ((-0.15, -0.12), (0.15, -0.12), (-0.14, 0.16), (0.14, 0.16)):
        L = math.hypot(dy, dz)
        a = math.atan2(dz, dy)
        body.append(s.rbox((0.019, L + 0.02, 0.04), (0.06, dy / 2, zc + dz / 2), r=0.004, seg=1, rot=(a, 0, 0)))
        steel.append(s.rcyl(0.013, 0.05, (0.036, dy, zc + dz), axis="X", seg=8, r=0.0))                   # spacer and bolt
        steel.append(s.rcyl(0.016, 0.01, (0.073, dy, zc + dz), axis="X", seg=6, r=0.0))                   # bolt head
    body.append(rod((0.31, 0.0, zc - 0.03), (0.31, 0.0, zc + 0.2), 0.012, seg=10))                         # turning lever
    body.append(blk(0.29, 0.325, -0.02, 0.02, zc - 0.035, zc + 0.035, r=0.004))
    add(parts, "Accent", s.rcyl(0.017, 0.09, (0.31, 0.0, zc + 0.24), seg=12, r=0.006, bevel_seg=2))       # its grip
    steel += [s.rcyl(0.007, 0.08, (0.25, 0.0, zc + 0.08), seg=8, r=0.002, bevel_seg=1),                    # locking pin
              s.rcyl(0.007, 0.07, (0.25, 0.0, zc + 0.12), axis="Y", seg=8, r=0.002, bevel_seg=1)]
    for x, y in ((0.25, -0.395), (0.25, 0.395), (-0.37, -0.265), (-0.37, 0.265)):
        st, wh = caster(x, y, 0.1 - 0.004, r=0.038, w=0.03, trail=0.012)
        steel += st
        add(parts, "Accent", wh)
    parts["Body"] = body
    add(parts, "Trim", steel)
    engine(parts, ENGINE_NAMES, (0.02, 0.0, zc))
    parts = {k: parts[k] for k in ["Body"] + [k for k in parts if k != "Body"]}
    extra = shapebake.rivets([(-0.215 + 0.02 + dx, sy * 0.105, zc + 0.334) for dx in (-0.16, -0.05, 0.05, 0.16) for sy in (-1, 1)],
                             "Z", r=0.006, h=0.002)                                                       # cover bolts
    extra += [shapebake.plate((0.012, 0.16), (-0.215 + 0.02 + dx, sy * 0.1305, zc + 0.12), "-Y" if sy < 0 else "Y", r=0.004,
                              proud=0.001) for dx in (-0.15, 0.0, 0.15) for sy in (-1, 1)]               # cast ribs
    shapebake.detail("engine_stand", extra, waves=0.0003, wavy=("AccentBlock",))
    return export("engine_stand", parts)


# --------------------------------------------------------------------------- the car upgrade station

ST_W = 4.7                     # the station's width: x -2.35..2.35 (Furnisher.Foot +-2.45 x +-0.76)
ST_TOP = 0.95                  # the worktop
ST_BENCH = (-1.75, 1.6)        # the bench's ends along x
ST_BOARD_Y = 0.625             # the tool wall's face
ST_BEAM_Z = 2.36               # the gantry beam's underside (its top 2.66: under the 2.75 m ceiling)


def spanner(x, ztop, length, size, yf):
    """A combination spanner lying on the tool wall (yf: the wall's face), hung by its ring end at the top."""
    t = 0.007
    y = yf - t / 2 + 0.001
    shaft = s.rbox((size * 0.5, t, length), (x, y, ztop - length / 2), r=0.002, seg=1)
    ring = s.rcyl(size * 0.8, t + 0.001, (x, y, ztop), axis="Y", seg=8, r=0.002, bevel_seg=1)
    jaw = s.rbox((size * 1.5, t, size * 1.2), (x, y, ztop - length), r=0.003, seg=1)
    return [shaft, ring, jaw]


def model_workbench():
    """The car upgrade station of the repair shop, 4.7 x 1.5 m and 2.66 tall (the rooms' ceiling at 2.75; footprint as
    before). A blue steel gantry — two box posts on base plates with warning bands, knee braces and a real I-beam (two
    flanges and a web) with its load plate — carrying a trolley and a yellow chain block that holds an engine on two
    chains over the bench. The bench: a beech butcher-block top 45 mm thick on three graphite drawer cabinets (the roll
    cab's drawers and pulls) on black plinths, a shop stool and a jerry can in the knee spaces. Behind it a pale pegboard
    in a steel frame (its posts are the bench's back legs), a shelf with cans and a strip light under it, spanners on a
    rail, screwdrivers, a hammer and a coiled air hose on the board; a vice, a toolbox and a coil-over strut on the top. On
    the right a diagnostic cart with its screen on a pole and its keyboard, a push handle; on the left a stack of
    tyres by the post.
    Parts: Body the butcher block (and the hammer's handle), Accent bare steel, AccentCabinet graphite paint, AccentKick
    black plastic, AccentBoard the pegboard, BluePaint the gantry and the vice, Hazard warning yellow, Dark black rubber
    and paint, TrimChrome bright steel and aluminium, TrimHandle red, AccentBlock / TrimAlloy / AccentManifold the engine,
    EyeLamp / EyeScreen glow.
    What reads at 3-5 m: the blue frame over everything, the yellow hoist and the engine hanging under it, the long warm
    worktop over dark drawer stacks striped by bright pulls, the tools on the pale wall."""
    parts = {}
    x0, x1 = ST_BENCH
    bx = (x0 + x1) / 2
    by0, by1 = -0.16, ST_BOARD_Y - 0.003
    # ---- the bench: butcher block on three drawer cabinets
    add(parts, "Body", blk(x0, x1, by0, by1, ST_TOP - 0.045, ST_TOP, r=0.006, seg=2))
    cab_y0 = by0 + 0.035
    for cx in (x0 + 0.42, bx, x1 - 0.42):
        add(parts, "AccentCabinet",
            blk(cx - 0.39, cx - 0.37, cab_y0, 0.6, 0.1, ST_TOP - 0.043, r=0.003), blk(cx + 0.37, cx + 0.39, cab_y0, 0.6, 0.1, ST_TOP - 0.043, r=0.003),
            blk(cx - 0.374, cx + 0.374, 0.58, 0.597, 0.108, ST_TOP - 0.046), blk(cx - 0.374, cx + 0.374, cab_y0 + 0.003, 0.597, 0.102, 0.12),
            blk(cx - 0.374, cx + 0.374, cab_y0 - 0.006, 0.58, ST_TOP - 0.07, ST_TOP - 0.046, r=0.002))
        fr, pl, _ = drawer_bank(cx - 0.367, cx + 0.367, cab_y0 - 0.008, 0.122, (0.23, 0.18, 0.14, 0.11, 0.105))
        add(parts, "AccentCabinet", fr)
        add(parts, "TrimChrome", pl)
        add(parts, "Dark", blk(cx - 0.373, cx + 0.373, cab_y0 + 0.014, cab_y0 + 0.024, 0.118, ST_TOP - 0.068))
        add(parts, "AccentKick", blk(cx - 0.36, cx + 0.36, cab_y0 + 0.05, 0.57, 0.0, 0.104, r=0.004))
        # the cabinet's back: a raised pressed panel with a louvre of four pressed vents near its top
        add(parts, "AccentCabinet", s.rbox((0.66, 0.008, 0.6), (cx, 0.6, 0.5), r=0.003, seg=2),
            [s.rbox((0.22, 0.012, 0.014), (cx + 0.18, 0.605, z), r=0.004, seg=1) for z in (0.68, 0.71, 0.74, 0.77)])
    # the back stretcher between the frame's legs, under the top (the bench's back rail)
    add(parts, "Accent", blk(x0 + 0.035, x1 - 0.035, 0.6, 0.63, 0.845, 0.885, r=0.003))
    # in the knee spaces: a shop stool and a red jerry can
    sx_ = x0 + 0.42 + 0.39 + 0.165                          # (its seat against the cabinet's side)
    add(parts, "Dark", s.rcyl(0.17, 0.05, (sx_, 0.1, 0.62), seg=20, r=0.018, bevel_seg=2))
    add(parts, "Accent", [rod((sx_, 0.1, 0.6), (sx_ + 0.2 * math.cos(a), 0.1 + 0.2 * math.sin(a), 0.012), 0.012, seg=8)
                          for a in (0.5, 2.6, 4.7)],
        s.rcyl(0.15, 0.012, (sx_, 0.1, 0.22), seg=16, r=0.004, bevel_seg=1))
    jx = x1 - 0.42 - 0.39 - 0.082                            # (against the cabinet's side)
    add(parts, "TrimHandle", s.rbox((0.17, 0.35, 0.47), (jx, 0.25, 0.235), r=0.02, seg=2),
        [s.rbox((0.03, 0.12, 0.03), (jx, 0.2 + k * 0.05, 0.47), r=0.01, seg=1) for k in (0, 1)])
    add(parts, "Dark", s.rcyl(0.02, 0.05, (jx, 0.12, 0.47), seg=10, r=0.004, bevel_seg=1, rot=(-0.6, 0, 0)))
    # ---- the tool wall: a pegboard in a steel frame whose posts are the bench's back legs
    zb0, zb1 = ST_TOP + 0.002, 2.3
    # three 1.1 m sheets with 6 mm gaps over steel mullions; behind them two stiffener rails, the mullions, a conduit
    # with its junction box and the hoist's feed cable up along an arm to the beam (what the back of the wall shows)
    joints = (-0.6, 0.5)
    edges = [x0 + 0.02, *[v for j in joints for v in (j - 0.003, j + 0.003)], x1 - 0.02]
    add(parts, "AccentBoard", [blk(edges[2 * i], edges[2 * i + 1], ST_BOARD_Y, ST_BOARD_Y + 0.006, zb0, zb1) for i in range(3)])
    yk = ST_BOARD_Y + 0.006                                   # the board's back face
    add(parts, "Accent", [blk(j - 0.025, j + 0.025, yk - 0.002, yk + 0.025, zb0, zb1, r=0.003) for j in joints],
        [blk(x0 + 0.04, x1 - 0.04, yk - 0.002, yk + 0.025, z - 0.022, z + 0.022, r=0.003) for z in (1.35, 1.85)])
    yc_ = yk + 0.025 + 0.012                                  # the conduit's axis, on the upper stiffener's face
    jb0, jb1 = 0.12, 0.28
    add(parts, "Accent", rod((x0 + 0.2, yc_, 1.85), (jb0 + 0.002, yc_, 1.85), 0.012, seg=10),
        rod((jb1 - 0.002, yc_, 1.85), (x1 - 0.15, yc_, 1.85), 0.012, seg=10),
        rod((0.2, yc_, 1.928), (0.2, yc_, 2.37), 0.012, seg=10),
        [s.rcyl(0.016, 0.03, (x, yc_, 1.85), axis="X", seg=10, r=0.003, bevel_seg=1) for x in (x0 + 0.215, x1 - 0.165)])
    add(parts, "AccentCabinet", blk(jb0, jb1, yk + 0.023, yk + 0.085, 1.77, 1.93, r=0.006, seg=2))
    add(parts, "Dark", s.tube([(0.2, yc_, 2.35), (0.2, yc_ - 0.004, 2.39), (0.2, yc_ - 0.06, 2.377), (0.2, 0.15, 2.377)],
                              0.008, res=1, smooth=True, segments_per=3))
    add(parts, "Accent", blk(x0 - 0.01, x0 + 0.04, 0.6, 0.66, 0.0, zb1 + 0.04, r=0.004), blk(x1 - 0.04, x1 + 0.01, 0.6, 0.66, 0.0, zb1 + 0.04, r=0.004),
        blk(x0 + 0.02, x1 - 0.02, 0.604, 0.656, zb1 - 0.01, zb1 + 0.034, r=0.004), blk(x0 + 0.02, x1 - 0.02, ST_BOARD_Y - 0.002, 0.654, ST_TOP - 0.004, ST_TOP + 0.04, r=0.003),
        # arms from the frame's top to the gantry beam: the wall is braced on it
        [blk(x - 0.025, x + 0.025, 0.13, 0.62, zb1 + 0.028, ST_BEAM_Z + 0.012, r=0.004) for x in (-1.2, 0.2, 1.2)])
    # the shelf with cans, the strip light under it
    zs = 2.02
    add(parts, "Accent", blk(x0 + 0.1, x1 - 0.1, 0.4, ST_BOARD_Y + 0.003, zs - 0.02, zs, r=0.003),
        blk(x0 + 0.1, x1 - 0.1, 0.395, 0.405, zs - 0.035, zs + 0.03, r=0.003),
        [prism([(0.41, zs - 0.018), (ST_BOARD_Y + 0.001, zs - 0.018), (ST_BOARD_Y + 0.001, zs - 0.2)], "X", x - 0.004, x + 0.004)
         for x in (x0 + 0.4, bx, x1 - 0.4)])
    for k, x in enumerate((x0 + 0.3, x0 + 0.42, x0 + 0.54, bx + 0.5, bx + 0.64, x1 - 0.55, x1 - 0.42)):
        role = ("TrimHandle", "Hazard", "BluePaint")[k % 3]
        h = 0.16 + 0.05 * (k % 2)
        add(parts, role, s.rcyl(0.045, h, (x, 0.5, zs + h / 2 - 0.002), seg=14, r=0.006, bevel_seg=1))
        add(parts, "TrimChrome", s.rcyl(0.02, 0.025, (x, 0.5, zs + h + 0.01), seg=10, r=0.004, bevel_seg=1))
    add(parts, "Accent", blk(bx - 1.3, bx + 1.3, 0.47, 0.56, zs - 0.06, zs - 0.019, r=0.006))
    add(parts, "EyeLamp", blk(bx - 1.27, bx + 1.27, 0.48, 0.55, zs - 0.07, zs - 0.055, r=0.004))
    # spanners on a rail, screwdrivers, a hammer, pliers, the coiled hose
    yf = ST_BOARD_Y
    add(parts, "Accent", blk(x0 + 0.22, x0 + 1.12, yf - 0.012, yf + 0.001, 1.79, 1.81, r=0.004))
    for k in range(9):
        add(parts, "TrimChrome", spanner(x0 + 0.27 + k * 0.1, 1.77, 0.3 - k * 0.02, 0.022 - k * 0.0012, yf))
    for k in range(5):
        x = x0 + 1.3 + k * 0.07
        add(parts, "TrimHandle", s.rbox((0.034, 0.03, 0.11), (x, yf - 0.014, 1.62), r=0.012, seg=2))
        add(parts, "TrimChrome", s.rcyl(0.004, 0.14 + 0.02 * (k % 2), (x, yf - 0.014, 1.495 - 0.01 * (k % 2)), seg=8, r=0.001, bevel_seg=1))
        add(parts, "Accent", blk(x - 0.03, x + 0.03, yf - 0.03, yf + 0.001, 1.675, 1.685, r=0.002))
    hx = bx + 0.55
    add(parts, "Body", s.rbox((0.032, 0.026, 0.32), (hx, yf - 0.012, 1.45), r=0.01, seg=2))
    add(parts, "TrimChrome", s.rbox((0.15, 0.032, 0.04), (hx + 0.02, yf - 0.015, 1.625), r=0.008, seg=1))
    add(parts, "Accent", [rod((hx + dx, yf + 0.002, 1.585), (hx + dx, yf - 0.035, 1.59), 0.004, seg=6) for dx in (-0.04, 0.04)])
    add(parts, "Dark", s.tube([(bx + 1.05 + 0.13 * math.cos(a), yf - 0.012 - 0.0015 * a, 1.5 + 0.13 * math.sin(a))
                               for a in [k * 0.7 for k in range(20)]], 0.01, res=1, smooth=False))
    add(parts, "Accent", rod((bx + 1.05, yf + 0.002, 1.63), (bx + 1.05, yf - 0.05, 1.64), 0.006, seg=8))
    # on the top: a vice at the right end, a toolbox, a coil-over strut
    vx, vy = x1 - 0.3, by0 + 0.12
    add(parts, "BluePaint", blk(vx - 0.1, vx + 0.1, vy - 0.06, vy + 0.08, ST_TOP - 0.002, ST_TOP + 0.03, r=0.008, seg=2),
        s.rbox((0.12, 0.22, 0.1), (vx, vy, ST_TOP + 0.08), r=0.015, seg=2),
        s.rbox((0.14, 0.05, 0.08), (vx, vy - 0.12, ST_TOP + 0.095), r=0.012, seg=2))
    add(parts, "TrimChrome", blk(vx - 0.075, vx + 0.075, vy - 0.1, vy - 0.08, ST_TOP + 0.09, ST_TOP + 0.14, r=0.002),
        blk(vx - 0.075, vx + 0.075, vy - 0.075, vy - 0.055, ST_TOP + 0.09, ST_TOP + 0.14, r=0.002),
        s.rcyl(0.012, 0.1, (vx, vy - 0.18, ST_TOP + 0.09), axis="Y", seg=10, r=0.003, bevel_seg=1),
        s.rcyl(0.007, 0.24, (vx, vy - 0.235, ST_TOP + 0.09), axis="X", seg=8, r=0.002, bevel_seg=1))
    tx, ty, tt = bx + 0.45, 0.3, ST_TOP - 0.003
    box = s.rbox((0.48, 0.22, 0.2), (tx, ty, tt + 0.1), r=0.015, seg=2)
    s.groove(box, "Z", tt + 0.145, 0.008, 0.004)
    add(parts, "TrimHandle", box)
    add(parts, "TrimChrome", s.tube([(tx - 0.14, ty, tt + 0.195), (tx - 0.12, ty, tt + 0.25), (tx + 0.12, ty, tt + 0.25),
                                     (tx + 0.14, ty, tt + 0.195)], 0.01, res=1, smooth=False),
        [s.rbox((0.035, 0.012, 0.045), (tx + sx * 0.15, ty - 0.113, tt + 0.145), r=0.004, seg=1) for sx in (-1, 1)])
    stx, sty = x0 + 0.35, by0 + 0.25
    add(parts, "Dark", s.rcyl(0.028, 0.3, (stx, sty, ST_TOP + 0.15), seg=14, r=0.006, bevel_seg=1))
    add(parts, "TrimChrome", s.rcyl(0.011, 0.14, (stx, sty, ST_TOP + 0.36), seg=10, r=0.003, bevel_seg=1),
        s.rcyl(0.06, 0.012, (stx, sty, ST_TOP + 0.43), seg=18, r=0.003, bevel_seg=1))
    add(parts, "TrimHandle", s.tube([(stx + 0.055 * math.cos(a), sty + 0.055 * math.sin(a), ST_TOP + 0.04 + a * 0.0105)
                                     for a in [k * 1.2 for k in range(31)]], 0.009, res=1, smooth=False),
        s.rcyl(0.06, 0.012, (stx, sty, ST_TOP + 0.03), seg=18, r=0.003, bevel_seg=1))
    # ---- the gantry: box posts on base plates, warning bands, knee braces, an I-beam with its load plate
    py = 0.05
    for sx in (-1, 1):
        px = sx * (ST_W / 2 - 0.1)
        add(parts, "BluePaint", blk(px - 0.08, px + 0.08, py - 0.08, py + 0.08, 0.02, ST_BEAM_Z + 0.002, r=0.008, seg=2),
            blk(px - 0.09, px + 0.09, py - 0.09, py + 0.09, ST_BEAM_Z - 0.02, ST_BEAM_Z + 0.001, r=0.003),
            rod((px, py, ST_BEAM_Z - 0.55), (px - sx * 0.55, py, ST_BEAM_Z + 0.005), 0.035, seg=10))
        add(parts, "Accent", blk(px - 0.17, px + 0.17, py - 0.17, py + 0.17, 0.0, 0.026, r=0.004))
        for k in range(4):
            add(parts, "Hazard" if k % 2 == 0 else "Dark", blk(px - 0.082, px + 0.082, py - 0.082, py + 0.082, 0.1 + k * 0.1, 0.2 + k * 0.1 - 0.001, r=0.006))
    add(parts, "BluePaint", blk(-ST_W / 2, ST_W / 2, py - 0.1, py + 0.1, ST_BEAM_Z, ST_BEAM_Z + 0.03, r=0.006, seg=2),
        blk(-ST_W / 2, ST_W / 2, py - 0.1, py + 0.1, ST_BEAM_Z + 0.27, ST_BEAM_Z + 0.3, r=0.006, seg=2),
        blk(-ST_W / 2 + 0.005, ST_W / 2 - 0.005, py - 0.014, py + 0.014, ST_BEAM_Z + 0.025, ST_BEAM_Z + 0.275, r=0.003),
        [blk(x - 0.006, x + 0.006, py - 0.095, py + 0.095, ST_BEAM_Z + 0.028, ST_BEAM_Z + 0.272) for x in (-1.6, -0.8, 0.8, 1.6)])
    add(parts, "Hazard", blk(0.15, 0.55, py - 0.02, py - 0.012, ST_BEAM_Z + 0.08, ST_BEAM_Z + 0.22, r=0.003))
    # ---- the trolley, the chain block, the engine on two chains
    hx_ = -0.43
    zcr = 1.36                                                    # the engine's crank
    add(parts, "Accent", [blk(hx_ - 0.12, hx_ + 0.12, y0, y1, ST_BEAM_Z - 0.09, ST_BEAM_Z + 0.09, r=0.004)
                          for y0, y1 in ((py - 0.114, py - 0.102), (py + 0.102, py + 0.114))],
        [s.rcyl(0.03, 0.04, (hx_ + dx, py + sy * 0.083, ST_BEAM_Z + 0.06), axis="Y", seg=12, r=0.004, bevel_seg=1)
         for dx in (-0.07, 0.07) for sy in (-1, 1)],
        blk(hx_ - 0.05, hx_ + 0.05, py - 0.11, py + 0.11, ST_BEAM_Z - 0.12, ST_BEAM_Z - 0.085, r=0.004))
    zh = ST_BEAM_Z - 0.19
    add(parts, "Hazard", s.rcyl(0.11, 0.13, (hx_, py, zh), axis="Y", seg=20, r=0.02, bevel_seg=2),
        s.rcyl(0.125, 0.025, (hx_, py - 0.07, zh), axis="Y", seg=20, r=0.006, bevel_seg=1),
        s.rbox((0.06, 0.08, 0.06), (hx_, py, zh + 0.12), r=0.01, seg=1))
    add(parts, "Accent", rod((hx_, py, zh + 0.14), (hx_, py, ST_BEAM_Z - 0.1), 0.012, seg=8))
    zhook = zh - 0.17
    add(parts, "Accent", rod((hx_, py, zh - 0.1), (hx_, py, zhook + 0.05), 0.008, seg=6),
        s.tube([(hx_, py, zhook + 0.06), (hx_ + 0.035, py, zhook + 0.02), (hx_ + 0.03, py, zhook - 0.03), (hx_, py, zhook - 0.045),
                (hx_ - 0.025, py, zhook - 0.02)], 0.011, res=1, smooth=True, segments_per=2))
    add(parts, "Dark", s.tube([(hx_ - 0.1, py - 0.08, zh - 0.02), (hx_ - 0.11, py - 0.08, zh - 0.25), (hx_ - 0.06, py - 0.08, zh - 0.31),
                               (hx_ - 0.02, py - 0.08, zh - 0.25), (hx_ - 0.03, py - 0.08, zh - 0.05)], 0.006, res=1, smooth=True, segments_per=2))
    eyes = engine(parts, {"block": "AccentBlock", "alloy": "TrimAlloy", "black": "Dark", "rust": "AccentManifold",
                          "filter": "TrimHandle", "steel": "TrimChrome"}, (hx_ + 0.215, py, zcr))
    for ex, ey, ez in eyes:
        add(parts, "Accent", rod((hx_, py, zhook - 0.03), (hx_ + 0.215 + ex, py + ey, zcr + ez - 0.01), 0.007, seg=6))
    # ---- the diagnostic cart on the right
    cx, cy = 1.93, -0.22
    add(parts, "AccentCabinet", blk(cx - 0.21, cx + 0.21, cy - 0.2, cy + 0.2, 0.11, 0.9, r=0.012, seg=2),
        blk(cx - 0.22, cx + 0.22, cy - 0.21, cy + 0.21, 0.9, 0.93, r=0.008, seg=2))
    fr, pl, _ = drawer_bank(cx - 0.19, cx + 0.19, cy - 0.215, 0.13, (0.16, 0.16, 0.12))
    add(parts, "AccentCabinet", fr)
    add(parts, "TrimChrome", pl)
    for dx in (-0.15, 0.15):
        for dy in (-0.13, 0.13):
            st, wh = caster(cx + dx, cy + dy, 0.11, r=0.04, w=0.03, trail=0.01)
            add(parts, "Accent", st)
            add(parts, "Dark", wh)
    add(parts, "Dark", blk(cx - 0.2, cx + 0.2, cy - 0.19, cy + 0.02, 0.928, 0.955, r=0.006))
    add(parts, "Accent", s.rcyl(0.02, 0.62, (cx, cy + 0.15, 1.24), seg=10, r=0.003, bevel_seg=1))
    add(parts, "Dark", s.rbox((0.5, 0.05, 0.34), (cx, cy + 0.12, 1.66), r=0.015, seg=2, rot=(math.radians(-8), 0, 0)))
    add(parts, "EyeScreen", s.rbox((0.44, 0.01, 0.28), (cx, cy + 0.093, 1.663), r=0.004, seg=1, rot=(math.radians(-8), 0, 0)))
    add(parts, "TrimChrome", s.tube([(cx + 0.2, cy - 0.14, 0.86), (cx + 0.25, cy - 0.12, 0.86), (cx + 0.25, cy + 0.12, 0.86),
                                     (cx + 0.2, cy + 0.14, 0.86)], 0.011, res=1, smooth=False))          # its push handle
    # ---- tyres stacked by the left post
    for k, (dx, dy) in enumerate(((0.0, 0.0), (0.02, -0.015), (-0.015, 0.01))):
        t, _r = tyre((-2.0 + dx, -0.27 + dy, 0.1025 + k * 0.205), "Z", 0.3, 0.205, seg=20)
        add(parts, "Dark", t)
    order = ["Body", "Accent", "AccentCabinet", "AccentKick", "AccentBoard", "BluePaint", "Hazard", "Dark", "TrimChrome",
             "TrimHandle", "AccentBlock", "TrimAlloy", "AccentManifold", "EyeLamp", "EyeScreen"]
    parts = {k: parts[k] for k in order if k in parts}
    extra = []
    for sx in (-1, 1):                    # the posts' anchor bolts, the beam's bolted end plates
        px = sx * (ST_W / 2 - 0.1)
        extra += shapebake.rivets([(px + dx, py + dy, 0.026) for dx in (-0.13, 0.13) for dy in (-0.13, 0.13)], "Z", r=0.009, h=0.003)
    yk2 = ST_BOARD_Y + 0.031                  # the back stiffeners' faces: the bolts through the sheets into them
    extra += shapebake.rivets([(x, yk2, z) for z in (1.35,) for x in [x0 + 0.1 + 0.3 * i for i in range(11)]], "Y", r=0.007, h=0.002)
    extra += shapebake.rivets([(j, yk2, z) for j in (-0.6, 0.5) for z in (1.1, 1.6, 2.1)], "Y", r=0.007, h=0.002)
    shapebake.detail("workbench", extra, waves=0.0003, wavy=("Body", "AccentCabinet"))
    return export("workbench", parts)


MODELS = {
    "tool_chest": model_tool_chest,
    "tire_rack": model_tire_rack,
    "engine_stand": model_engine_stand,
    "workbench": model_workbench,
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
