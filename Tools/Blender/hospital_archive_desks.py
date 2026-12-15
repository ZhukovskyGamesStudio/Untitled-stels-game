"""The hospital records archive's working pieces modelled as the things they are made of (skill designed-model): the
X-ray film envelope rack of the old basement archive (film_rack), the microfiche reader station (microfiche_desk) and
the archivist's standing sorting table (sorting_table). Brief: Logs/designed/archive/brief.md.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/hospital_archive_desks.py -- Assets/_Game/Art/Models [--only a,b]
      (every file lands in <root>/Props/<name>.fbx; SHAPEBAKE=film_rack,microfiche_desk,sorting_table bakes their maps)
Look: blender.exe -b --factory-startup --python Tools/Blender/review.py -- sheet.png <model.fbx> --floor --shading

Conventions (generate_models): metres, front faces Blender -Y (Unity +Z), z up, origin on the floor in the middle of the
footprint (Furnisher.Foot; X is mirrored in Unity). Object names are material roles: Body (the main material),
Accent… / Trim… (a part of another real material has a name of its own for AssetBuilder.Surfaces.PartSurfaces).
The microfiche desk's pedestal drawers open (Items.Storage: BodyDrawer{n}, what rides on one ends in Drawer{n}).
"""
import math
import os
import random
import sys

import bmesh
from mathutils import Euler, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_models as g  # noqa: E402,F401  (out_dir from the first argument after --)
import shapebake  # noqa: E402
import shapes as s  # noqa: E402
from hospital_icu_carts import add, centre_footprint, parts  # noqa: E402
from hospital_lab import pull  # noqa: E402
from hospital_ward import export  # noqa: E402
from rooms2_work import prism, rod  # noqa: E402

DEG = math.pi / 180


def settle(bm, z0, x0=None, y1=None):
    """Move bm so its lowest point is at z0, its least x at x0 (if given), its greatest y at y1 (if given)."""
    vs = [v.co for v in bm.verts]
    d = Vector((0.0 if x0 is None else x0 - min(v.x for v in vs),
                0.0 if y1 is None else y1 - max(v.y for v in vs),
                z0 - min(v.z for v in vs)))
    bmesh.ops.translate(bm, vec=d, verts=bm.verts)
    return bm


def lean_angle(t, h, room):
    """The angle a slab t thick and h tall leans at, standing on one bottom corner, to fill `room` (its own thickness
    plus the gap) across: t cos a + h sin a = room."""
    lo, hi = 0.0, math.pi / 2
    for _ in range(40):
        a = (lo + hi) / 2
        if t * math.cos(a) + h * math.sin(a) < room:
            lo = a
        else:
            hi = a
    return lo


# --------------------------------------------------------------------------- the film rack

ENVELOPES = ("AccentEnvelope", "AccentEnvelope", "AccentEnvelope", "AccentEnvelopeBrown", "AccentEnvelopeBrown")


def pigeonhole(P, rng, extra, xa, xb, z0, y_back, kind):
    """Fill one pigeon-hole xa..xb (inside its dividers) standing on z0 with film envelopes, their backs near y_back:
    slabs of envelopes 6-40 mm thick (each slab a bundle of jackets of one colour), their tops and fronts a little
    uneven; kind 'full' packs it, 'part' leaves a gap that the last slab leans into, 'tall' puts a single bigger
    jacket sticking up among them, 'out' a single jacket pulled forward and leaning, 'few' only a slab or two lying
    against the divider."""
    width = xb - xa
    fill = {"full": rng.uniform(0.9, 0.97), "tall": rng.uniform(0.88, 0.95), "part": rng.uniform(0.5, 0.72),
            "out": rng.uniform(0.55, 0.7), "few": rng.uniform(0.18, 0.3)}[kind]
    used = width * fill
    x = xa
    n = 0
    lastcol = None
    while x < xa + used - 0.004:
        t = min(rng.uniform(0.008, 0.032), xa + used - x)
        if t < 0.004:
            break
        h = 0.47 + rng.choice((0.0, 0.006, -0.006, 0.014, -0.014, 0.026, -0.03))
        d = 0.37 + rng.uniform(-0.004, 0.004)
        col = rng.choice(ENVELOPES)
        if col == lastcol and rng.random() < 0.5:
            col = "AccentEnvelopeBrown" if col == "AccentEnvelope" else "AccentEnvelope"
        lastcol = col
        back = y_back - rng.uniform(0.0, 0.035) - 0.003 * (n % 2)
        sink = 0.001 + 0.0006 * (n % 2)
        b = settle(s.rbox((t, d, h), r=0.0), z0 - sink, x0=x + 0.0005 * (n % 2), y1=back)
        add(P, col, b)
        # baked: the jackets' edges down the slab's front (one every ~6 mm)
        k = int(t / 0.006)
        for i in range(1, k):
            extra.append(shapebake.plate((0.0012, h - 0.02), (x + t * i / k, back - d - 0.0002, z0 - sink + h / 2),
                                         "-Y", r=0.0005, proud=0.0004))
        x += t - 0.0008
        n += 1
    if kind == "tall":                                       # a bigger jacket (a long film) among the slabs
        xi = xa + rng.uniform(0.25, 0.7) * used
        b = settle(s.rbox((0.005, 0.39, 0.565), r=0.0), z0 - 0.0016, x0=xi, y1=y_back - 0.004)
        add(P, "AccentEnvelopeBrown", b)
    if kind in ("part", "few", "out"):                       # the last one leans into the gap
        gap = xb - x - 0.001
        t, h, d = (0.006, 0.48, 0.37) if kind == "out" else (rng.uniform(0.008, 0.016), 0.47, 0.37)
        a = lean_angle(t, h, gap + t)
        if kind == "out":
            a *= 0.85
        b = s.rbox((t, d, h), r=0.0, rot=(0, a, 0))
        pulled = 0.055 if kind == "out" else rng.uniform(0.0, 0.015)
        settle(b, z0 - 0.0013, x0=x + 0.0004, y1=y_back - 0.004 - pulled)
        add(P, "AccentEnvelope" if kind == "out" else rng.choice(ENVELOPES), b)


def model_film_rack():
    """X-ray film envelope storage rack 1.20 x 0.45 x 1.50, its back to the wall (+Y), open to the front (-Y).

    The real thing (a hospital radiology film archive): a grey powder-coated sheet-steel cabinet without doors — two
    boxed side panels, a top overhanging 5 mm all round, a back panel, a middle shelf and a bottom board each with a
    folded front fascia standing 5 mm over the shelf (it keeps the envelopes in) carrying a little card label holder
    for every pigeon-hole; two tiers of tall pigeon-holes, thin steel dividers every ~9.6 cm with a folded front
    flange; the cabinet on a dark recessed plinth. Packed with 14 x 17 inch film jackets standing on edge in
    manila and brown bundles, never perfectly: a few holes half empty with the last jacket leaning, a long-film
    jacket sticking up, one jacket pulled out and leaning.

    What reads at 3-5 m: the grey frame and the rhythm of thin divider lines, the band of buff and brown paper in
    each tier under a dark gap, the white label dots along the fascias, the dark plinth line.

    Loot: the top at z 1.500, flat and clear all over (x -0.60..0.60, y -0.22..0.22)."""
    rng = random.Random(7)
    P = parts("Body", "AccentKick", "AccentLabel", "AccentEnvelope", "AccentEnvelopeBrown")
    extra = []
    W, D, H = 1.2, 0.45, 1.5
    yf, yb = -D / 2, D / 2
    side = 0.025
    xi0, xi1 = -W / 2 + side, W / 2 - side                  # inside the sides
    z_bot, z_mid, z_top = 0.105, 0.785, 1.475               # the bottom board's top, the shelf's top, the top's underside
    # ---- the plinth and the carcass
    add(P, "AccentKick", s.rbox((W - 0.05, D - 0.055, 0.084), (0, 0.016, 0.042), r=0.004, seg=1))
    for sx in (-1, 1):
        add(P, "Body", s.rbox((side, D, z_top + 0.004 - 0.078), (sx * (W / 2 - side / 2), 0, (0.078 + z_top + 0.004) / 2),
                              r=0.004, seg=2))
    add(P, "Body", s.rbox((W + 0.01, D + 0.01, H - z_top), (0, 0.0, (z_top + H) / 2), r=0.005, seg=2))       # the top
    add(P, "Body", s.rbox((xi1 - xi0 + 0.008, 0.012, z_top - 0.08 + 0.004), (0, yb - 0.008, (0.08 + z_top + 0.004) / 2),
                          r=0.0))                                                                         # the back
    for zt in (z_bot, z_mid):                                 # the bottom board and the shelf, 25 mm, a fascia in front
        add(P, "Body", s.rbox((xi1 - xi0 + 0.008, D - 0.03, 0.025), (0, 0.003, zt - 0.0125), r=0.002, seg=1))
        add(P, "Body", s.rbox((xi1 - xi0 + 0.008, 0.02, 0.05), (0, yf + 0.012, zt - 0.02), r=0.003, seg=1))
    # ---- the dividers: 11 per tier, a folded flange at the front, a label holder for every hole on the fascia
    n_holes = 12
    pitch = (xi1 - xi0) / n_holes
    dt = 0.004
    kinds = ["full"] * 16 + ["part"] * 4 + ["tall"] * 2 + ["few"] * 1 + ["out"] * 1
    rng.shuffle(kinds)
    kinds[kinds.index("out")], kinds[17] = kinds[17], "out"   # the jacket pulled out: upper tier, right of the middle
    for tier, (za, zb) in enumerate(((z_bot, z_mid - 0.025), (z_mid, z_top))):
        for k in range(1, n_holes):
            x = xi0 + k * pitch
            add(P, "Body", s.rbox((dt, D - 0.032, zb - za + 0.004), (x, 0.0, (za + zb) / 2), r=0.0),
                s.rbox((0.012, 0.006, zb - za + 0.004), (x, yf + 0.019, (za + zb) / 2), r=0.0))
        zl = za - 0.02                                         # the fascia's middle
        for k in range(n_holes):
            xc = xi0 + (k + 0.5) * pitch
            add(P, "AccentLabel", s.rbox((0.046, 0.003, 0.022), (xc, yf + 0.0015, zl), r=0.0))
            extra.append(shapebake.plate((0.056, 0.03), (xc, yf + 0.002, zl), "-Y", r=0.002, proud=0.0007))  # its holder
            xa = xi0 + k * pitch + (dt / 2 if k else 0.0) + 0.0015
            xb = xi0 + (k + 1) * pitch - (dt / 2 if k < n_holes - 1 else 0.0) - 0.0015
            pigeonhole(P, rng, extra, xa, xb, za, yb - 0.015, kinds[tier * n_holes + k])
    # baked: the screws along the sides' front edges, the plinth's levelling-foot covers
    for sx in (-1, 1):
        extra += shapebake.rivets([(sx * (W / 2 - side / 2), yf - 0.0002, z) for z in (0.2, 0.6, 0.95, 1.35)], "-Y",
                                  r=0.004, h=0.001)
    centre_footprint(P, extra)
    shapebake.detail("film_rack", extra, waves=0.0003, wavy=("Body",))
    return export("film_rack", P)


# --------------------------------------------------------------------------- the microfiche desk

def microfiche_reader(P, extra, rx, ry, z0):
    """A desktop microfiche reader standing on z0, its base centred at (rx, ry): a cream moulded base 0.40 x 0.46 x 0.10
    holding the optics, the fiche carrier (a steel tray with a glass flat and a front grip) sliding on its front over
    the lamp, the lens barrel pointing down at it out of a nose under the head; the head rising at the back with its
    big rear-projection screen on a front sloping back 17°, shaded by a dark hood (a brim over the top, a cheek either
    side, a lip under it); a focus knob on the right of the base, a rocker switch, vents in the head's back."""
    bw, bd, bh = 0.40, 0.46, 0.10
    add(P, "AccentReader", s.rbox((bw, bd, bh), (rx, ry, z0 - 0.001 + bh / 2), r=0.022, seg=2))
    zb = z0 + bh - 0.006                                      # the head stands 5 mm into the base
    yA, zA = ry - 0.135, zb + 0.07                            # the screen face's foot
    yB, zB = ry - 0.025, zb + 0.43                            # its top
    head = prism([(ry - 0.1, zb), (ry + 0.215, zb), (ry + 0.215, zB - 0.035), (ry + 0.18, zB), (yB, zB), (yA, zA),
                  (ry - 0.125, zb + 0.03)], "X", rx - 0.185, rx + 0.185, bevel=0.012, seg=2)
    add(P, "AccentReader", head)
    u = Vector((0, yB - yA, zB - zA)).normalized()
    n = Vector((0, -u.z, u.y))                                # out of the face: -Y and up
    rot = (-(math.pi / 2 - math.atan2(zB - zA, yB - yA)), 0, 0)
    A, B = Vector((rx, yA, zA)), Vector((rx, yB, zB))
    L = (B - A).length
    mid = (A + B) / 2
    add(P, "AccentScreen", s.rbox((0.31, 0.008, L - 0.07), tuple(mid + n * 0.001 + u * 0.005), r=0.003, seg=1, rot=rot))
    # the hood: a brim over the screen, a cheek down either side (deep at the top, shallow at the foot), a lip under it
    add(P, "AccentHood", s.rbox((0.39, 0.1, 0.014), tuple(B + n * 0.045 - u * 0.004), r=0.005, seg=1, rot=rot))
    for sx in (-1, 1):
        x = rx + sx * 0.188
        p0, p1 = A - n * 0.006, B - n * 0.006
        p2, p3 = B + n * 0.094, A + n * 0.035
        add(P, "AccentHood", prism([(p0.y, p0.z), (p1.y, p1.z), (p2.y, p2.z), (p3.y, p3.z)], "X", x - 0.008, x + 0.008,
                                   bevel=0.004))
    add(P, "AccentHood", s.rbox((0.39, 0.03, 0.022), tuple(A + n * 0.008 + u * 0.012), r=0.006, seg=1, rot=rot))
    # the nose under the head's chin and the lens barrel pointing down out of it
    ny = ry - 0.165
    add(P, "AccentReader", s.rbox((0.1, 0.1, 0.05), (rx, ny + 0.03, zb + 0.06), r=0.012, seg=2))
    add(P, "AccentLens", s.rcyl(0.026, 0.05, (rx, ny, zb + 0.022), seg=14, r=0.004, bevel_seg=1),
        s.rcyl(0.031, 0.012, (rx, ny, zb + 0.032), seg=14, r=0.003, bevel_seg=1))
    # the carrier: a steel tray on the base's front, a glass flat on it, a grip at its front
    ty = ry - bd / 2 + 0.07
    ty -= 0.03                                                # (pulled out: it sticks 6 cm out of the base)
    add(P, "AccentTray", s.rbox((0.3, 0.22, 0.012), (rx, ty, zb + 0.004), r=0.003, seg=1),
        s.rbox((0.1, 0.03, 0.018), (rx, ty - 0.12, zb + 0.004), r=0.006, seg=1))
    add(P, "AccentGlass", s.rbox((0.25, 0.17, 0.006), (rx, ty + 0.01, zb + 0.0115), r=0.002, seg=1))
    # the focus knob on the right side, the rocker switch on the base's front right
    add(P, "AccentKnob", s.rcyl(0.026, 0.024, (rx + bw / 2 + 0.01, ry - 0.08, z0 + 0.052), axis="X", seg=14, r=0.004,
                                bevel_seg=1),
        s.rcyl(0.012, 0.02, (rx + bw / 2 + 0.028, ry - 0.08, z0 + 0.052), axis="X", seg=10, r=0.002, bevel_seg=1),
        s.rbox((0.03, 0.012, 0.02), (rx + 0.14, ry - bd / 2 + 0.002, z0 + 0.05), r=0.003, seg=1, rot=(8 * DEG, 0, 0)))
    # baked: the vent slots in the head's back, the moulding's seam round the base, the screws of the hood's brim
    for k in range(7):
        extra.append(shapebake.plate((0.24, 0.008), (rx, ry + 0.215 + 0.0002, zb + 0.18 + k * 0.022), "Y", r=0.003,
                                     proud=0.0007))
    extra.append(shapebake.plate((0.3, 0.004), (rx, ry - bd / 2 + 0.0002, z0 + 0.075), "-Y", r=0.0015, proud=0.0006))
    return (rx + 0.14, ry + 0.2, zb + 0.05)                   # where the mains lead leaves the head


def fiche_box(P, rng, cx, cy, z0):
    """A grey steel card-index box of microfiche 0.17 x 0.36 x 0.07 open at the top on the desk at (cx, cy): the fiche
    in their paper sleeves stand in it in bundles, two coloured guide cards with tabs over them; a pull and a label
    holder on its front end."""
    w, d, h = 0.17, 0.36, 0.07
    t = 0.006
    x0, x1, y0, y1 = cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2
    add(P, "AccentIndexBox", *s.tray(x0, x1, y0, y1, z0 - 0.001, h, t=t, r=0.001),
        s.rbox((w - 0.004, t, h - 0.002), (cx, y0 + t / 2, z0 - 0.001 + h / 2 + 0.001), r=0.001, seg=1))
    add(P, "AccentHandle", *pull(cx, z0 + 0.05, y0, out=-1, length=0.06, r=0.004, stand=0.014))
    add(P, "AccentLabel", s.rbox((0.06, 0.003, 0.022), (cx, y0 - 0.0012, z0 + 0.025), r=0.0))
    y = y0 + t + 0.012
    k = 0
    while y < y1 - t - 0.02:
        L = min(rng.uniform(0.04, 0.08), y1 - t - 0.004 - y)
        hh = 0.105 + rng.uniform(-0.004, 0.003)
        add(P, "AccentFiche", s.rbox((0.15, L, hh), (cx + 0.0005 * (k % 2), y + L / 2, z0 + t - 0.001 - 0.0008 * (k % 2) + hh / 2),
                                     r=0.0, rot=(rng.uniform(-3, 3) * DEG if k else 6 * DEG, 0, 0)))
        if k in (1, 3):                                        # a guide card with its tab sticking up
            tx = cx + (0.035 if k == 1 else -0.03)
            add(P, "AccentFicheTab", s.rbox((0.15, 0.002, 0.11), (cx, y - 0.0015, z0 + t - 0.001 + 0.055), r=0.0),
                s.rbox((0.04, 0.002, 0.03), (tx, y - 0.0015, z0 + t - 0.001 + 0.11 + 0.012), r=0.0))
        y += L + 0.003
        k += 1


def model_microfiche_desk():
    """Microfiche reader station: a desk 1.20 x 0.70 x 0.74 with the reader on it (to ~1.28 m), the user at -Y.

    The real thing (a records-room reader desk): a light grey laminate top 25 mm with rounded edges; under its left
    end a grey steel pedestal of three drawers (a shallow one, a middle one, a deep filing one; they open: BodyDrawer0..2) with bar pulls,
    on a dark recessed plinth; under its right end a steel frame of two square legs on glides joined by a rail under
    the top and a foot rail; a steel modesty panel at the back between them. On it a cream desktop microfiche reader
    (screen hood dark, carrier tray in front, focus knob), its lead dropping through a grommet, and a steel card-index
    box of fiche at the left.

    What reads at 3-5 m: the pale top and the grey pedestal block, the tall cream reader with the big dark hooded
    screen looking at the user, the little box of white cards with coloured tabs.

    Loot: the top at z 0.740, clear for x -0.30..-0.03, y -0.33..0.33 and x -0.58..-0.03, y -0.33..-0.13 (the index
    box stands at x -0.49..-0.32, y -0.11..0.25; the reader at x -0.02..0.41, y -0.33..0.29)."""
    rng = random.Random(11)
    P = parts("Body", "TrimTop", "AccentPedestal", "AccentKick", "AccentHandle", "AccentFoot", "AccentReader",
              "AccentHood", "AccentScreen", "AccentLens", "AccentTray", "AccentGlass", "AccentKnob", "AccentCable",
              "AccentGrommet", "AccentIndexBox", "AccentFiche", "AccentFicheTab", "AccentLabel")
    extra = []
    W, D, top = 1.2, 0.7, 0.74
    zu = top - 0.025
    add(P, "TrimTop", s.rbox((W, D, 0.025), (0, 0, top - 0.0125), r=0.006, seg=2))
    # ---- the pedestal under the left end: a steel box, three drawers with 4 mm gaps, a recessed plinth
    px0, px1, py0, py1 = -0.585, -0.185, -0.305, 0.33
    pc = (px0 + px1) / 2
    # (hollow: its three fronts are drawers, Items.Storage — BodyDrawer0..2 the front and its tray, the pull and the
    # label riding on it as AccentHandleDrawer{n})
    add(P, "AccentPedestal", *s.cupboard(px0, px1, py0 + 0.003, py1, 0.04, zu + 0.002, t=0.016, r=0.003))
    add(P, "AccentKick", s.rbox((px1 - px0 - 0.03, py1 - py0 - 0.06, 0.044), (pc, (py0 + py1) / 2 + 0.02, 0.022), r=0.003,
                                seg=1))
    z = zu - 0.006
    face = py0 - 0.016
    for n, h in enumerate((0.13, 0.17, z - 0.045 - 0.13 - 0.17 - 0.008)):
        P[f"BodyDrawer{n}"] = [s.rbox((px1 - px0 - 0.006, 0.018, h), (pc, face + 0.009, z - h / 2), r=0.003, seg=1)]
        P[f"BodyDrawer{n}"] += s.tray(px0 + 0.02, px1 - 0.02, py0 + 0.004, py1 - 0.03, z - h + 0.012, h - 0.03, t=0.01, r=0.0)
        P[f"AccentHandleDrawer{n}"] = pull(pc, z - 0.035, face, out=-1, length=0.2, r=0.005, stand=0.022)
        extra.append(shapebake.plate((0.07, 0.025), (pc, face - 0.0002, z - 0.075), "-Y", r=0.002, proud=0.0006))  # label card
        z -= h + 0.004
    # ---- the frame under the right end: two legs on glides, a rail under the top, a foot rail; the modesty panel
    lx = W / 2 - 0.045
    for y in (-0.3, 0.3):
        add(P, "Body", s.rbox((0.04, 0.04, zu + 0.003 - 0.02), (lx, y, (0.02 + zu + 0.003) / 2), r=0.004, seg=1))
        add(P, "AccentFoot", s.rcyl(0.017, 0.024, (lx, y, 0.012), seg=10, r=0.003, bevel_seg=1))
    add(P, "Body", s.rbox((0.03, 0.6, 0.06), (lx, 0.0, zu - 0.028), r=0.003, seg=1),
        s.rbox((0.03, 0.6, 0.035), (lx, 0.0, 0.085), r=0.003, seg=1),
        s.rbox((lx - px1 + 0.01, 0.012, 0.34), ((lx + px1) / 2, 0.305, zu - 0.168), r=0.002, seg=1))
    # ---- the reader, its lead to the grommet at the back; the index box at the left
    lead = microfiche_reader(P, extra, 0.195, -0.02, top)
    gx, gy = 0.06, 0.29
    add(P, "AccentGrommet", s.rcyl(0.032, 0.008, (gx, gy, top + 0.002), seg=14, r=0.002, bevel_seg=1))
    add(P, "AccentCable", s.tube([lead, (lead[0] + 0.01, lead[1] + 0.05, top + 0.03), (lead[0] - 0.04, gy + 0.01, top + 0.012),
                                  (gx + 0.01, gy, top + 0.006), (gx, gy, top - 0.004)], 0.0045, res=1, segments_per=3))
    fiche_box(P, rng, -0.405, 0.07, top)
    centre_footprint(P, extra)
    shapebake.detail("microfiche_desk", extra, waves=0.0002, wavy=("Body", "AccentPedestal"))
    return export("microfiche_desk", P)


# --------------------------------------------------------------------------- the sorting table

FOLDERS = ("AccentFolder", "AccentFolder", "AccentFolder", "AccentFolderRed", "AccentFolderBlue", "AccentFolderGreen")
_piles = 0


def folder_pile(P, rng, x, y, z, n, turn=0.12):
    """A pile of n patient folders put down at (x, y) on z: manila mostly, now and then a coloured one, each a little
    turned and shifted off the one under it, papers sticking out of some. Returns the top's height."""
    global _piles
    _piles += 1
    zz = z - 0.0005 - 0.0003 * (_piles % 3)
    yaw = rng.uniform(-turn, turn)
    for k in range(n):
        t = rng.uniform(0.006, 0.022)
        col = rng.choice(FOLDERS)
        cx, cy = x + rng.uniform(-0.012, 0.012), y + rng.uniform(-0.012, 0.012)
        add(P, col, s.place(s.rbox((0.32, 0.24, t), r=0.0), (cx, cy, zz + t / 2), (0, 0, yaw)))
        if rng.random() < 0.45:                               # papers sticking out of it
            # squarely in the folder, sticking 7-17 mm out of its long edge (no side of it in the plane of the folder's)
            off = Vector((rng.uniform(-0.006, 0.006), rng.choice((-1, 1)) * rng.uniform(0.022, 0.032), 0))
            off.rotate(Euler((0, 0, yaw)))
            add(P, "AccentPaper", s.place(s.rbox((0.297, 0.21, min(0.004, t * 0.5)), r=0.0),
                                          (cx + off.x, cy + off.y, zz + t * 0.5 + 0.0003), (0, 0, yaw)))
        zz += t - 0.0006
        yaw += rng.choice((-1, 1)) * rng.uniform(0.03, 0.12)
        yaw = max(-turn * 1.6, min(turn * 1.6, yaw))
    return zz


def archive_box(P, extra, x, y, z, yaw=0.0, w=0.27, d=0.39, h=0.26):
    """A lidded cardboard archive box standing on z, its end (w wide) looking to -Y: the box, a lid 35 mm deep over
    its top a little wider, a white label on the front end; the hand holes baked."""
    def at(bm):
        return s.place(bm, (x, y, z), (0, 0, yaw))
    add(P, "AccentBox", at(s.rbox((w, d, h - 0.02), (0, 0, (h - 0.02) / 2 - 0.001), r=0.003, seg=1)),
        at(s.rbox((w + 0.008, d + 0.008, 0.038), (0, 0, h - 0.019), r=0.003, seg=1)))
    add(P, "AccentLabel", at(s.rbox((0.15, 0.004, 0.08), (0, -d / 2 - 0.0005, h * 0.45), r=0.0)))
    for sy in (-1, 1):
        extra.append(at(shapebake.plate((0.09, 0.028), (0, sy * (d / 2 + 0.0002), h - 0.07), "Y" if sy > 0 else "-Y",
                                        r=0.006, proud=0.0007)))


def model_sorting_table():
    """Archivist's standing sorting table 1.80 x 0.90 x 0.90, worked from its long side at -Y.

    The real thing (a records-room packing / sorting bench): a light laminate top 25 mm with rounded edges on a grey
    powder-coated steel frame — four 40 mm square legs on levelling feet, aprons under the top all round, a lower
    shelf 0.20 off the floor of seven steel slats on rails; on the shelf lidded cardboard archive boxes, three side by
    side and two on them, and a bundle of folders; on the top a pile of patient folders (manila and colour-coded,
    papers sticking out) and a few loose sheets at the left end, a lever-arch box file with two folders on it and a
    second pile at the right end, the middle clear to sort on.

    What reads at 3-5 m: the pale slab on its thin grey frame, the brown boxes with white labels under it, the heaps of
    buff and coloured folders at both ends.

    Loot: the top at z 0.900, clear for x -0.16..0.42, y -0.42..0.42."""
    rng = random.Random(5)
    P = parts("Body", "TrimTop", "AccentFoot", "AccentBox", "AccentLabel", "AccentBoxFile", "AccentPaper", *FOLDERS)
    extra = []
    W, D, top = 1.8, 0.9, 0.9
    zu = top - 0.025
    add(P, "TrimTop", s.rbox((W, D, 0.025), (0, 0, top - 0.0125), r=0.006, seg=2))
    lx, ly = W / 2 - 0.05, D / 2 - 0.05
    for sx in (-1, 1):
        for sy in (-1, 1):
            add(P, "Body", s.rbox((0.04, 0.04, zu + 0.003 - 0.022), (sx * lx, sy * ly, (0.022 + zu + 0.003) / 2), r=0.004,
                                  seg=1))
            add(P, "AccentFoot", s.rcyl(0.018, 0.026, (sx * lx, sy * ly, 0.013), seg=10, r=0.003, bevel_seg=1))
    # aprons (set in 5 mm from the legs' faces), the shelf's rails and its slats
    for sy in (-1, 1):
        add(P, "Body", s.rbox((2 * lx, 0.025, 0.07), (0, sy * (ly - 0.004), zu - 0.034), r=0.003, seg=1),
            s.rbox((2 * lx, 0.03, 0.03), (0, sy * (ly - 0.004), 0.17), r=0.003, seg=1))
    for sx in (-1, 1):
        add(P, "Body", s.rbox((0.025, 2 * ly, 0.07), (sx * (lx - 0.004), 0, zu - 0.034), r=0.003, seg=1),
            s.rbox((0.03, 2 * ly, 0.03), (sx * (lx - 0.004), 0, 0.17), r=0.003, seg=1))
    n, sw = 7, 0.085
    gap = (2 * ly - 0.03 - n * sw) / (n - 1)
    for k in range(n):
        y = -ly + 0.015 + sw / 2 + k * (sw + gap)
        add(P, "Body", s.rbox((2 * lx - 0.01, sw, 0.012), (0, y, 0.19), r=0.003, seg=1))
    zs = 0.196                                                  # the slats' top
    # rivets where the aprons meet the legs
    for sx in (-1, 1):
        extra += shapebake.rivets([(sx * (lx - 0.045), -ly - 0.0085, zu - 0.034 + dz) for dz in (-0.02, 0.02)], "-Y",
                                  r=0.004, h=0.001)
    # ---- the boxes on the shelf: three side by side, two on them; a bundle of folders at the right
    for k, x in enumerate((-0.66, -0.375, -0.09)):
        archive_box(P, extra, x, -0.12 + 0.01 * (k % 2), zs, yaw=(0.0, 1.5, -1.0)[k] * DEG)
    for k, x in enumerate((-0.53, -0.235)):
        archive_box(P, extra, x, -0.13 - 0.012 * k, zs + 0.26 - 0.002 + 0.0005 * k, yaw=(3.0, -4.0)[k] * DEG)
    folder_pile(P, rng, 0.45, -0.1, zs, 5, turn=0.08)
    archive_box(P, extra, 0.5, 0.2, zs, yaw=-88 * DEG)           # one turned, its long side out, at the back
    # ---- on the top: the left end's pile and loose sheets, the box file and the right pile
    folder_pile(P, rng, -0.66, -0.17, top, 16)
    folder_pile(P, rng, -0.62, 0.2, top, 10)
    for k in range(3):
        add(P, "AccentPaper", s.place(s.rbox((0.21, 0.297, 0.0016), r=0.0),
                                      (-0.36 + 0.025 * k, -0.25 + 0.03 * k, top - 0.00015 + 0.0012 * k), (0, 0, (8 - 9 * k) * DEG)))
    bx, by = 0.67, 0.2
    bfrot = (0, 0, -5 * DEG)
    add(P, "AccentBoxFile", s.place(s.rbox((0.36, 0.29, 0.075), (0, 0, 0.0375), r=0.004, seg=1), (bx, by, top - 0.001),
                                    bfrot))
    add(P, "AccentLabel", s.place(s.rbox((0.12, 0.004, 0.04), (-0.03, -0.1455, 0.0375), r=0.0), (bx, by, top - 0.001),
                                  bfrot))
    folder_pile(P, rng, bx + 0.01, by + 0.005, top + 0.074, 3, turn=0.06)
    extra.append(s.place(shapebake.rivets([(0.1, -0.1452, 0.0375)], "-Y", r=0.012, h=0.0012)[0], (bx, by, top - 0.001),
                         bfrot))                                # its finger ring
    folder_pile(P, rng, 0.68, -0.2, top, 8)
    centre_footprint(P, extra)
    shapebake.detail("sorting_table", extra, waves=0.0002, wavy=("Body",))
    return export("sorting_table", P)


MODELS = {
    "film_rack": model_film_rack,
    "microfiche_desk": model_microfiche_desk,
    "sorting_table": model_sorting_table,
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
