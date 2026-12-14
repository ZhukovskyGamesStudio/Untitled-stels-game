"""The hand's skin: the relief finer than its sculpt and its paint. The sculpt (humanlib/arm.py) is a field sampled every
1.2 mm — the big forms; what a hand seen from a few centimetres is read by is finer: the nails sunk in their folds, the
wrinkles over the knuckles, the palm's lines and the joints' creases, the veins on the back. Those are laid on the dense
mesh itself (subdivided once over the hand: 0.6 mm), as heights along its normals, and the bake carries them into the
game's normal map; the paint gives the hand its colours by region (humanlib/build.paint → the skin atlas).

All in the left hand's frame (arm.hand_frame: along the hand from the wrist's joint, towards the thumb, out of the
palm), on the figure's rest pose; the right hand is its mirror image.

What the numbers are (an adult man's hand):
  THE NAIL  the plate covers the distal half of the last bone (an index's 11 mm long, 11–12 broad), its proximal edge
    an arc (the cuticle), its sides sunk in folds of skin a millimetre deep, the free edge 1–2 mm of white past the
    pink bed; the lunula, a paler crescent 2–3 mm, shows on the thumb and the index, hardly on the others.
  THE KNUCKLES' BACKS  over the middle joint an oval of loose skin 9–12 mm across in 4–6 transverse wrinkles, over the
    last joint a smaller one, over the knuckle a few faint ones; all redder than the skin round them.
  THE PALM'S LINES  the distal transverse crease (from the little finger's edge to between the index and the middle),
    the proximal one (from the thumb's web across), the thenar crease round the ball of the thumb to the wrist; the
    finger's flexion creases: a pair at the middle joint, one at the last, one at the finger's base a third of the way
    down the first bone (the web's level); two at the wrist.
  THE VEINS  the dorsal venous network: from the webs up the back of the hand into an arch, the cephalic vein up the
    thumb's side, the basilic up the little finger's; 2–3 mm thick, standing out half a millimetre.
"""
import numpy as np

from . import arm, build, sdf
from .body import HAND_D, HAND_N, HAND_T

DETAIL_FROM = -0.030          # the hand's frame: the mesh is subdivided from here down the hand (the forearm keeps its sculpt)


def _frame(p, normals=None):
    q = arm.hand_frame(np.asarray(p, float))
    if normals is None:
        return q
    m = np.stack([HAND_D, HAND_T, HAND_N], 1)
    return q, np.asarray(normals, float) @ m


def _smooth(pts, rounds=3):
    """A broken line rounded (Chaikin's corner cutting, the ends kept): a line or a vein with corners reads as drawn."""
    pts = np.asarray(pts, float)
    for _ in range(rounds):
        a, b = pts[:-1], pts[1:]
        mid = np.empty((2 * len(a), 2))
        mid[0::2], mid[1::2] = 0.75 * a + 0.25 * b, 0.25 * a + 0.75 * b
        pts = np.vstack([pts[:1], mid, pts[-1:]])
    return pts


def _seg2(q, pts):
    """The distance in the hand's plane (along, across) from points to a line (rounded), and the share along it (0…1)."""
    xy = q[:, :2]
    best, share = np.full(len(q), np.inf), np.zeros(len(q))
    pts = _smooth(pts)
    lens = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    total, run = lens.sum(), 0.0
    for a, b, ln in zip(pts[:-1], pts[1:], lens):
        ab = b - a
        t = np.clip(((xy - a) @ ab) / (ab @ ab), 0, 1)
        d = np.linalg.norm(xy - a - t[:, None] * ab, axis=1)
        closer = d < best
        best = np.where(closer, d, best)
        share = np.where(closer, (run + t * ln) / total, share)
        run += ln
    return best, share


def _window(x, lo, hi, soft):
    return np.clip((x - lo) / soft, 0, 1) * np.clip((hi - x) / soft, 0, 1)


def _links():
    """Every finger's links: (finger, link index, start, end, unit along, hinge, palm side, half breadth)."""
    chains = arm.hand_chains_local()
    out = []
    for name, pts in chains.items():
        if name == "thumb":
            k, wide = arm.thumb_hinge(), 0.0118 * 1.14
        else:
            k, wide = arm.finger_hinge(name), arm.FINGERS[name][3]
        for i in range(3):
            a, b = pts[i], pts[i + 1]
            u = (b - a) / np.linalg.norm(b - a)
            out.append((name, i, a, b, u, k, np.cross(k, u), wide))
    return out


def _local(q, a, u, k, palm):
    r = q - a
    return r @ u, r @ k, r @ palm


# --------------------------------------------------------------------------- the relief

# (along the nail's link as a share of it, from … to; its half breadth as a share of the finger's)
NAIL_ALONG = (0.36, 1.12)
NAIL_BROAD = 0.70
NAIL_FOLD = 0.00025           # how deep the folds round the plate are
NAIL_RISE = 0.00012           # how far the plate stands over the skin by it
CREASE = 0.00018              # a palm line's depth
WRINKLE = 0.00028             # a knuckle wrinkle's depth
VEIN = 0.00060                # how far a vein stands out

# the palm's lines, in the hand's plane (along, across), metres
PALM_LINES = (
    ((0.070, -0.042), (0.074, -0.022), (0.078, -0.004), (0.083, 0.012), (0.089, 0.021)),     # distal transverse
    ((0.062, 0.035), (0.059, 0.020), (0.055, 0.002), (0.051, -0.018), (0.048, -0.033)),       # proximal transverse
    ((0.063, 0.035), (0.055, 0.020), (0.045, 0.008), (0.032, 0.003), (0.018, 0.005), (0.006, 0.010)),   # thenar: round the ball's edge
)
WRIST_LINES = (-0.003, -0.011)
# the veins on the back, in the hand's plane
VEINS = (
    ((0.077, 0.021), (0.066, 0.022), (0.054, 0.024), (0.040, 0.026), (0.026, 0.028), (0.010, 0.029), (-0.010, 0.029), (-0.030, 0.027)),   # from the index's web up the thumb's side
    ((0.080, 0.001), (0.070, -0.003), (0.060, -0.004), (0.050, 0.000), (0.042, 0.008), (0.036, 0.017), (0.030, 0.024)),                  # from the middle's web into it
    ((0.072, -0.030), (0.062, -0.028), (0.050, -0.026), (0.038, -0.023), (0.022, -0.021), (0.004, -0.020), (-0.030, -0.021)),           # the basilic up the little finger's side
    ((0.052, -0.026), (0.056, -0.018), (0.056, -0.009), (0.053, -0.001)),                                                               # the arch between them
)


def nails(q, nq):
    """The nail of every finger and the thumb: (inside the plate 0…1, the fold round it 0…1, share along the plate)."""
    plate, fold, along = np.zeros(len(q)), np.zeros(len(q)), np.zeros(len(q))
    for name, i, a, b, u, k, palm, wide in _links():
        if i != 2:
            continue
        L = np.linalg.norm(b - a)
        x, y, z = _local(q, a, u, k, palm)
        up = np.clip((-(nq @ palm) - 0.25) / 0.25, 0, 1) * (z < 0)            # on the finger's back
        x0, x1 = NAIL_ALONG[0] * L, NAIL_ALONG[1] * L
        xc, hx = (x0 + x1) / 2, (x1 - x0) / 2
        hy = NAIL_BROAD * wide * (1.12 if name == "thumb" else 1.0)
        ex, ey = (x - xc) / hx, y / hy
        p = np.where(ex < 0, 2.4, 5.0)                                         # (the proximal edge an arc, the free edge square-ish)
        rho = (np.abs(ex) ** p + np.abs(ey) ** p) ** (1 / p)
        inside = np.clip((1 - rho) * hy / 0.0004, 0, 1) * up
        groove = np.exp(-(((rho - 1) * hy) / 0.0007) ** 2) * up * (1 - np.clip((ex - 0.55) / 0.25, 0, 1))
        plate = np.maximum(plate, inside)
        fold = np.maximum(fold, groove)
        along = np.where(inside > 0, (ex + 1) / 2, along)
    return plate, fold, along


def knuckle_wrinkles(q, nq):
    """The loose skin over every joint's back: 0…1 where its wrinkles are, and their pattern (−1 a wrinkle's bottom)."""
    chains = arm.hand_chains_local()
    patch, pattern = np.zeros(len(q)), np.zeros(len(q))
    for name, pts in chains.items():
        thumb = name == "thumb"
        k = arm.thumb_hinge() if thumb else arm.finger_hinge(name)
        joints = (1, 2) if thumb else (0, 1, 2)
        for j in joints:
            nxt, prv = pts[min(j + 1, 3)], pts[max(j - 1, 0)]
            u = (nxt - prv) / np.linalg.norm(nxt - prv)
            palm = np.cross(k, u)
            x, y, z = _local(q, pts[j], u, k, palm)
            sx, sy, lines = {0: (0.0035, 0.0060, 0.35), 1: (0.0048, 0.0058, 1.0), 2: (0.0030, 0.0048, 0.7)}[j]
            if thumb:
                sx, sy, lines = sx * 1.1, sy * 1.15, lines * 0.8
            back = np.clip((-(nq @ palm) - 0.2) / 0.3, 0, 1) * (z < 0)
            w = np.exp(-(x / sx) ** 2 - (y / sy) ** 2) * back * lines
            # wrinkles across the finger, bowed a little and broken: the skin folds where the joint unbends
            # (an even comb of ridges read as an accordion: the spacing wanders, the lines break and fade)
            xx = x + 0.0006 * (y / sy) ** 2 + 0.00035 * np.sin(y * 1300.0 + j * 1.7) + 0.0004 * np.sin(x * 900.0 + y * 400.0 + j)
            wave = np.cos(2 * np.pi * xx / (0.0016 + 0.0003 * np.sin(y * 700.0 + j * 2.3)))
            wave = wave * (0.75 + 0.25 * np.sin(y * 1600.0 + x * 1100.0 + j * 0.9))
            patch = np.maximum(patch, w)
            pattern = np.where(w > 0.05, wave, pattern)
    return patch, pattern


def flexion_creases(q, nq):
    """The fingers' and the thumb's creases on the palm's side: 0…1 on the line."""
    out = np.zeros(len(q))
    chains = arm.hand_chains_local()
    for name, pts in chains.items():
        thumb = name == "thumb"
        k = arm.thumb_hinge() if thumb else arm.finger_hinge(name)
        wide = 0.0118 * 1.14 if thumb else arm.FINGERS[name][3]
        # (where along the finger, from its knuckle: the base crease at the web's level, a pair at the middle joint, one at the last)
        at = [(0, 0.34), (1, -0.07), (1, 0.05), (2, 0.0)] if not thumb else [(1, -0.12), (1, 0.0), (2, 0.0)]
        for j, share in at:
            u = (pts[j + 1] - pts[j]) / np.linalg.norm(pts[j + 1] - pts[j])
            palm = np.cross(k, u)
            link = np.linalg.norm(pts[j + 1] - pts[j])
            c = pts[j] + u * (share * link if j == 0 else share * 0.012)
            x, y, z = _local(q, c, u, k, palm)
            front = np.clip(((nq @ palm) - 0.15) / 0.3, 0, 1) * (z > 0)
            line = np.exp(-(x / 0.0008) ** 2) * (0.55 if j == 0 else 1.0) * np.clip((wide * 0.95 - np.abs(y)) / 0.002, 0, 1) * front
            out = np.maximum(out, line)
    return out


def palm_lines(q, nq):
    front = np.clip((nq[:, 2] - 0.3) / 0.3, 0, 1) * (q[:, 2] > 0)
    out = np.zeros(len(q))
    for line in PALM_LINES:
        d, s = _seg2(q, line)
        # (deepest in its middle, running out at its ends: a line cut to its full depth end to end reads as a scratch)
        out = np.maximum(out, np.exp(-(d / 0.0009) ** 2) * np.sin(np.pi * np.clip(s, 0, 1)) ** 0.6 * front)
    for at in WRIST_LINES:
        out = np.maximum(out, 0.7 * np.exp(-((q[:, 0] - at) / 0.0005) ** 2) * np.clip((0.020 - np.abs(q[:, 1])) / 0.004, 0, 1) * front)
    return out


def veins(q, nq):
    back = np.clip((-nq[:, 2] - 0.2) / 0.3, 0, 1) * (q[:, 2] < 0)
    out = np.zeros(len(q))
    for i, line in enumerate(VEINS):
        d, s = _seg2(q, line)
        swell = 0.75 + 0.25 * np.sin(s * 11.0 + i * 2.1)                     # (a vein is fuller here and there)
        out = np.maximum(out, (1 - np.clip(d / 0.0034, 0, 1) ** 2) ** 1.5 * swell * _window(s, 0.0, 1.0, 0.10))
    return out * back * np.clip((0.084 - q[:, 0]) / 0.008, 0, 1)


def relief(q, nq):
    """Heights over the sculpt (metres, out of the skin), and the parts it is made of (for the paint)."""
    plate, fold, along = nails(q, nq)
    patch, pattern = knuckle_wrinkles(q, nq)
    flex, lines, vein = flexion_creases(q, nq), palm_lines(q, nq), veins(q, nq)
    h = NAIL_RISE * plate - NAIL_FOLD * fold
    h += WRINKLE * patch * np.minimum(pattern, 0.4) * (1 - plate)
    h -= CREASE * np.maximum(flex, lines)
    h += VEIN * vein * (1 - patch)
    parts = dict(plate=plate, fold=fold, along=along, patch=patch, pattern=pattern, crease=np.maximum(flex, lines), vein=vein)
    return h, parts


def detail(obj, field, h=0.0012):
    """Subdivides the hand's part of a dense sculpt once, puts the new points on the field's surface and lays the
    relief on it. Returns the parts of the relief per vertex (for paint)."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    q = _frame(np.array([v.co[:] for v in bm.verts]))
    inside = q[:, 0] > DETAIL_FROM
    edges = [e for e in bm.edges if inside[e.verts[0].index] and inside[e.verts[1].index]]
    n0 = len(bm.verts)
    bmesh.ops.subdivide_edges(bm, edges=edges, cuts=1, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.verts.ensure_lookup_table()
    pts = np.array([v.co[:] for v in bm.verts])
    pts[n0:] = sdf.snap(field, pts[n0:], h * 0.5)           # (the new points lie on the old flat faces: onto the surface)
    for v, co in zip(bm.verts, pts):
        v.co = co
    bm.normal_update()
    nrm = np.array([v.normal[:] for v in bm.verts])
    q, nq = _frame(pts, nrm)
    height, parts = relief(q, nq)
    pts = pts + nrm * height[:, None]
    for v, co in zip(bm.verts, pts):
        v.co = co
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return parts


# --------------------------------------------------------------------------- the paint

def _gauss(x, s):
    return np.exp(-(x / s) ** 2)


def paint(p, normals, parts=None):
    """Albedo (a multiplier of the player's skin colour: Stealth/Skin tints it) and smoothness per vertex."""
    q, nq = _frame(p, normals)
    if parts is None:
        _, parts = relief(q, nq)
    a = q[:, 0]
    n = len(q)
    back = np.clip(-nq[:, 2], 0, 1)
    palm = np.clip(nq[:, 2], 0, 1)
    rgb = np.ones((n, 3)) * (0.965 + 0.035 * build.noise(p, 900)[:, None])
    rgb *= 1 - 0.035 * build.noise(p, 260, 3)[:, None] * np.array([0.0, 0.6, 1.0])      # (blotches of warmer and cooler skin)

    def tint(mask, mul):
        nonlocal rgb
        rgb = rgb * (1 - mask[:, None] * (1 - np.asarray(mul)))
    # the back a touch olive, the palm pinker (the tone comes on over centimetres up the inner wrist: at the joint it
    # drew a line round it), the fingertips and the knuckles redder
    tint(back * np.clip((a + 0.03) / 0.03, 0, 1), (0.97, 0.95, 0.90))
    tint(palm * np.clip((a + 0.08) / 0.105, 0, 1), (1.03, 0.97, 0.93))
    chains = arm.hand_chains_local()
    for name, pts in chains.items():
        tip = np.linalg.norm(q - pts[3], axis=1)
        tint(np.clip((0.012 - tip) / 0.007, 0, 1), (1.0, 0.83, 0.80))
        for j in ((1, 2) if name == "thumb" else (0, 1, 2)):
            near = _gauss(np.linalg.norm(q - pts[j], axis=1), 0.007 if j else 0.009) * back
            tint(near * (0.8 if j == 0 else 1.0), (1.0, 0.84, 0.80))
    # the wrinkles and the creases darker and redder; the veins' blue-green through the skin
    tint(parts["patch"] * np.clip(-parts["pattern"], 0, 1), (0.88, 0.76, 0.74))
    tint(parts["crease"] * 0.8, (0.90, 0.80, 0.78))
    tint(parts["vein"] * 0.9, (0.86, 0.92, 1.0))
    # the nail: the pink bed, the paler lunula at its root (the thumb's and the index's show), the white free edge, the
    # fold round it a little redder
    plate, along = parts["plate"], parts["along"]
    rgb = rgb * (1 - plate[:, None]) + plate[:, None] * np.array([1.02, 0.86, 0.85])
    thumb_or_index = np.zeros(n)
    for name in ("thumb", "index"):
        thumb_or_index = np.maximum(thumb_or_index, (np.linalg.norm(q - chains[name][3], axis=1) < 0.014).astype(float))
    lunula = plate * np.clip((0.24 - along) / 0.06, 0, 1) * (0.35 + 0.65 * thumb_or_index)
    rgb = rgb * (1 - lunula[:, None]) + lunula[:, None] * np.array([1.04, 0.98, 0.96])
    free = plate * np.clip((along - 0.86) / 0.05, 0, 1)
    rgb = rgb * (1 - free[:, None]) + free[:, None] * np.array([1.05, 1.02, 0.97])
    tint(parts["fold"] * 0.4, (1.0, 0.90, 0.88))
    # matte skin with a soft sheen (the palm the roughest), the nails glossy
    gloss = 0.26 + 0.05 * back - 0.03 * palm - 0.06 * parts["crease"]
    gloss = gloss * (1 - plate) + 0.50 * plate
    return rgb, gloss


def preview(obj, tint=(0.86, 0.64, 0.52)):
    """A Principled material on the dense mesh's paint (Col, Gloss) for the stand: what the bake will carry."""
    import bpy
    mat = bpy.data.materials.new("handskin_preview")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(nd for nd in nt.nodes if nd.type == "BSDF_PRINCIPLED")
    col, gl = nt.nodes.new("ShaderNodeAttribute"), nt.nodes.new("ShaderNodeAttribute")
    col.attribute_name, gl.attribute_name = "Col", "Gloss"
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
    mix.inputs[0].default_value = 1.0
    nt.links.new(col.outputs["Color"], mix.inputs[6])
    mix.inputs[7].default_value = (*tint, 1)
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    inv = nt.nodes.new("ShaderNodeInvert")
    nt.links.new(gl.outputs["Fac"], inv.inputs["Color"])
    nt.links.new(inv.outputs["Color"], bsdf.inputs["Roughness"])
    bsdf.inputs["Subsurface Weight"].default_value = 0.25
    bsdf.inputs["Subsurface Radius"].default_value = (0.006, 0.0025, 0.0015)
    obj.data.materials.clear()
    obj.data.materials.append(mat)
