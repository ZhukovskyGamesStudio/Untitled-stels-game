"""The character editor's sliders as blend shapes, made from the same parametric fields the person is sculpted from.

A slider's end is a change of the person's parameters (Build, Face). Its blend shape: every vertex of the game mesh
laid onto the surface of the same field with the changed parameters — the difference of the two projections is the
vertex's offset, so the shape follows the sculpt's own rules (a jaw widens as a jaw). The skin only; the rest takes
the offset of what it lies on:

  * every garment and what lies on it — the body's field under it (see source_of: own fields of thin layers fail);
  * hair, a beard, their cards and what sits on the head — the head's field;
  * an eyeball — moved whole, with the eye's centre.

Shape names (the game's HumanLook reads them): "<slider>+" / "<slider>-" for a two-sided slider, "sex" for the one
that runs from the person's own form to the other one. The joints stay where they are (Build moves no joint), so the
takes play on any shape; height is the model's scale in the game, not a shape.
"""
import numpy as np

from . import body as B
from . import face as F

FIELDS = {}                     # a sculpt's name -> its field (human.sculpt records them; a mirrored copy too)


def _scale(obj, name, k, lo=None, hi=None):
    v = getattr(obj, name) * k
    if lo is not None:
        v = max(lo, v)
    if hi is not None:
        v = min(hi, v)
    setattr(obj, name, v)


def sex(b, f, female_base):
    """A man's forms to a woman's (or back, from a woman's): narrower shoulders and rib cage, a narrower waist over
    broader hips, finer limbs and neck, a bust; a finer jaw and chin, next to no brow ridge, fuller lips, a slighter
    nose, an upright forehead."""
    k = (lambda x: 1.0 / x) if female_base else (lambda x: x)
    for name, m in (("shoulders", 0.90), ("chest", 0.92), ("waist", 0.84), ("hips", 1.08), ("limbs", 0.90), ("neck", 0.86)):
        _scale(b, name, k(m))
    b.bust = 0.0 if female_base else 0.008
    b.soft = b.soft if female_base else max(b.soft, 0.5)
    for name, m in (("jaw_w", 0.88), ("chin_w", 0.82), ("brow", 0.35), ("lips", 1.20), ("nose_w", 0.90), ("nose_len", 0.93),
                    ("eye_size", 1.05), ("neck", 0.86), ("skull_w", 0.97), ("face_len", 0.95), ("cheekbone", 1.05)):
        _scale(f, name, k(m))
    _scale(f, "jaw_sq", k(0.45), 0.0, 1.0)
    f.female = 0.0 if female_base else 1.0


# Every parameter a slider of the character editor: (name, Build or Face, its change at the slider's end, lowest, highest).
# The four people of face.PEOPLE / human.BUILDS are presets of these over the base (presets()); a slider's end is the
# base's value plus or minus the change. (The order is the game's: HumanLookRules.Params lists the same names.)
PARAMS = [
    ("shoulders", "b", 0.15, 0.6, 1.4), ("chest", "b", 0.15, 0.6, 1.4), ("waist", "b", 0.30, 0.6, 1.5), ("belly", "b", 0.07, 0.0, 0.1),
    ("hips", "b", 0.12, 0.7, 1.4), ("limbs", "b", 0.18, 0.6, 1.4), ("neck", "b", 0.15, 0.6, 1.4), ("soft", "b", 0.7, 0.0, 1.0),
    ("skull_w", "f", 0.08, 0.8, 1.2), ("face_w", "f", 0.15, 0.8, 1.2), ("face_len", "f", 0.15, 0.8, 1.2), ("jaw_w", "f", 0.22, 0.7, 1.3),
    ("jaw_sq", "f", 0.5, 0.0, 1.0), ("chin_w", "f", 0.35, 0.5, 1.4), ("chin_fwd", "f", 0.004, -0.004, 0.006), ("cheekbone", "f", 0.25, 0.7, 1.3),
    ("cheek", "f", 0.35, 0.6, 1.4), ("brow", "f", 0.7, 0.2, 1.8), ("forehead", "f", 0.004, -0.002, 0.005), ("eye_gap", "f", 0.07, 0.9, 1.1),
    ("eye_size", "f", 0.18, 0.78, 1.25), ("eye_open", "f", 0.32, 0.62, 1.35), ("eye_tilt", "f", 0.24, -0.12, 0.34), ("eye_deep", "f", 0.0025, -0.002, 0.003),
    ("eye_z", "f", 0.002, -0.003, 0.003), ("lid", "f", 1.0, 0.0, 1.0), ("nose_len", "f", 0.18, 0.75, 1.25), ("nose_w", "f", 0.3, 0.7, 1.35),
    ("nose_out", "f", 0.2, 0.75, 1.25), ("nose_hump", "f", 0.003, 0.0, 0.003), ("nose_up", "f", 0.004, -0.0015, 0.0045), ("mouth_w", "f", 0.1, 0.85, 1.15),
    ("lips", "f", 0.35, 0.6, 1.4), ("smile", "f", 0.0015, -0.001, 0.002), ("folds", "f", 0.3, 0.0, 0.6), ("ear", "f", 0.1, 0.85, 1.15),
]


# The skin's paint as sliders too (no shapes: the game lays baked masks by them, HumanLookRules): a person's own value of
# each (face.Person) — the beard counts as stubble at its edge.
PAINTS = ["stubble", "freckles", "lip_colour", "eye_shadow"]


def paints_of(person):
    return [max(person.stubble, 0.5 if person.beard else 0.0), person.freckles, person.lip_colour, min(1.0, person.eye_shadow / 0.45)]


def _param(b, f, name, part, value):
    setattr(b if part == "b" else f, name, value)


def shapes(c):
    """Every shape: (name, change of the person's Build and Face, what it moves — "b" the body, "f" the face, "bf" both).
    The base is a man: "sex" runs to a woman's forms; every parameter has its two ends."""
    out = [("sex", lambda b, f: sex(b, f, False), "bf")]
    for name, part, step, lo, hi in PARAMS:
        base = getattr(c.b if part == "b" else c.f, name)
        for sign, tag in ((1, "+"), (-1, "-")):
            v = min(hi, max(lo, base + sign * step))
            if abs(v - base) > 1e-9:
                out.append((name + tag, lambda b, f, name=name, part=part, v=v: _param(b, f, name, part, v), part))
    return out


def presets(base_b, base_f, people, builds, heights, height_range):
    """The four people as the editor's sliders over the base: each parameter's offset from the base in its change,
    -1 … 1 (a woman's over the base made a woman: her own traits on top of the "sex" shape's), the height, the hair."""
    import copy
    out = []
    for who, person in people.items():
        if who not in builds or who not in heights:
            continue
        b0, f0 = copy.deepcopy(base_b), copy.deepcopy(base_f)
        female = bool(person.face.female)
        if female:
            sex(b0, f0, False)
        values = {"sex": 1.0 if female else 0.0, "height": float(np.clip((heights[who] - 1.0) / height_range, -1, 1))}
        for name, part, step, lo, hi in PARAMS:
            mine = getattr(builds[who] if part == "b" else person.face, name)
            base = getattr(b0 if part == "b" else f0, name)
            values[name] = round(float(np.clip((mine - base) / step, -1, 1)), 3)
        # (a list in the game's order — the form, the height, then PARAMS —: JsonUtility reads lists, not maps)
        out.append(dict(who=who, hair=person.hair, hair_colour=list(person.hair_colour), iris=list(person.iris),
                        values=[values["sex"], values["height"]] + [values[p[0]] for p in PARAMS] + [round(float(v), 3) for v in paints_of(person)],
                        brow=who))
    return out


def _grad(field, q, h=2e-4):
    d0 = field(q)
    g = np.stack([(field(q + e) - d0) / h for e in np.eye(3) * h], -1)
    return d0, g


def project(field, pts, iters=4):
    """Points laid onto the field's surface along its gradient (near the surface: along the normal)."""
    q = np.array(pts, float)
    for _ in range(iters):
        d, g = _grad(field, q)
        n2 = np.maximum((g * g).sum(-1), 1e-8)
        step = (d / n2)[:, None] * g
        ln = np.linalg.norm(step, axis=1, keepdims=True)
        q -= step * np.minimum(1.0, 0.02 / np.maximum(ln, 1e-12))         # (no jump of more than 2 cm in one step)
    return q


# the parameters of the eye's slit: their shapes warp the lids round each eye (warp_eyes), not the field's projection
EYE_WARPS = {"eye_tilt", "eye_open", "eye_size", "lid"}


def keep_level(field, pts, level, way, iters=8):
    """Points moved along `way` (the field's gradient before the change: out of the surface) until the field reads
    `level` there again: each keeps its own distance from the surface under it. (What a layer lying over another
    follows: two layers on one line out of the body keep their order, so a garment over trousers stays over them for
    any build. The surface's own shift taken at a hem 4 cm off the belly was measured on another part of the belly
    than the trousers' under it, and a fuller belly pushed them through; moved along the new gradient the vertices
    slid sideways by centimetres, each its own way, and the shapes' smoothing then drew both layers into the body.)"""
    q = np.array(pts, float)
    for _ in range(iters):
        d, g = _grad(field, q)
        slope = np.maximum((g * way).sum(-1), 0.2)
        step = np.clip((d - level) / slope, -0.02, 0.02)
        q -= step[:, None] * way
    return q, np.abs(field(q) - level) < 0.002


def led_shift(field, pts, level, way, projected):
    """A body-led piece's shift for one shape: kept level (keep_level) where the line out of the body finds it again,
    the surface's own shift (`projected`) where it does not — where the line runs along the surface (a fold, the neck's
    hollow) it slid on by centimetres, a spike."""
    q, found = keep_level(field, pts, level, way)
    # (and where it finds it far off, past what the surface itself moved: between the thighs the line out of one leg
    # ran into the other and found the level on it — the crotch's vertices flew to the other thigh, shards)
    found &= np.linalg.norm(q - pts, axis=-1) <= 1.5 * np.linalg.norm(projected, axis=-1) + 0.005
    return np.where(found[:, None], q - pts, projected)


def warp_eyes(pts, c, name, new, old):
    """Offsets of a head's vertices (the body's space) for an eye parameter going from `old` to `new`: the lids round
    each eye turned (tilt), stretched up and down (open), scaled (size) or the upper one lowered (lid), fading out over
    the socket — the almond keeps its own vertices, they slide."""
    hs, hc = c.HEAD_S, c.HEAD_C
    q = (pts - hc) / hs
    off = np.zeros_like(q)
    for s in (1, -1):
        e = F.eye_centre(c.f) * np.array((s, 1, 1))
        d = q - e
        # (fading over the face round the eye, not by depth: the lids' edge stands 12 mm before the eye's centre, and a
        # fall by depth gave it a third of the change — the four's slits came out alike)
        fall = np.clip(1 - np.sqrt((d[:, 0] / 0.036) ** 2 + (d[:, 2] / 0.026) ** 2), 0, 1) ** 0.8   # (wide: the slit's corners too)
        fall *= np.clip((0.006 - d[:, 1]) / 0.006, 0, 1) * np.clip((d[:, 1] + 0.032) / 0.006, 0, 1)   # (in front of the ball's middle only)
        x, z = d[:, 0] * s, d[:, 2]                                          # x out from the nose on either side
        if name == "eye_tilt":
            a = new - old
            ca, sa = np.cos(a), np.sin(a)
            nx, nz = x * ca - z * sa, x * sa + z * ca
            off[:, 0] += s * (nx - x) * fall
            off[:, 2] += (nz - z) * fall
        elif name == "eye_open":
            off[:, 2] += z * (new / old - 1) * fall
        elif name == "eye_size":
            k = new / old - 1
            off[:, 0] += s * x * k * fall
            off[:, 2] += z * k * fall
        elif name == "lid":
            upper = np.clip(z / 0.004, 0, 1) * np.clip(1 - z / 0.016, 0, 1) * np.clip(1 - np.abs(x) / 0.019, 0, 1)
            off[:, 2] -= 0.0045 * (new - old) * upper * fall
    # (a lid slides over the ball: what lies near the eyeball keeps its distance from the eye's centre — moved in the
    # face's plane alone, the lids' inner walls came out in front of the ball, skin over the white)
    for s in (1, -1):
        e = F.eye_centre(c.f) * np.array((s, 1, 1))
        d = q - e
        r0 = np.linalg.norm(d, axis=1)
        moved = d + off
        r1 = np.maximum(np.linalg.norm(moved, axis=1), 1e-9)
        near = np.clip((F.EYE_R + 0.006 - r0) / 0.003, 0, 1)
        off += (moved * (r0 / r1)[:, None] - moved) * near[:, None]
    return off * hs


def source_of(p, c):
    """What a piece's vertices follow: ("field", fn) or ("rigid", centre_fn). Only the skin lies on its own field: a
    thin layer laid onto its own changed field from centimetres off finds the wrong sheet (a lanyard sank into the
    shirt, a belt into a crumpled waist), while a layer moved as what it lies on moves keeps its distance to its
    neighbours. So: the head's skin and the hands — their own field; whatever hangs on the head alone (hair, beard,
    cards, headwear) — the head's; everything else — the body's under it."""
    if p.name.startswith("eye."):
        s = 1 if p.name.endswith("L") else -1
        return "rigid", lambda: c.eye_centre(s)
    if p.name.startswith("shoe."):
        # a shoe keeps its last whatever the build (no shapes): the body field ends at the ankle, and its vertices laid
        # onto it from 20 cm off never arrived — every shape dragged the toe up to 8 cm towards the ankle
        return "rigid", lambda: np.zeros(3)
    if p.name == "head" or p.name.startswith("hand."):
        return "field", FIELDS[p.hi.name]
    if list(p.bones) == ["head"]:
        return "field", c.head_f
    return "field", lambda q: B.body(q, c.b)


def evened(p):
    """Whether a piece's shapes are evened along its edges (smooth): what is laid onto a field's surface — the skin, what
    the head carries — jumps in a hollow (a nostril); what the body leads keeps its level along fixed lines (keep_level)
    and is smooth already — evened, a garment's shift on a fuller belly lost 3 cm against the trousers' under it, which
    came through it."""
    return p.name == "head" or p.name.startswith(("hand.", "brows", "eye.")) or list(p.bones) == ["head"]


def smooth(off, edges, rounds=4, k=0.5):
    """Offsets evened out along the mesh's edges: each pulled half way to its neighbours' mean, a few times."""
    if len(edges) == 0:
        return off
    n = len(off)
    deg = np.bincount(edges.ravel(), minlength=n).astype(float)
    for _ in range(rounds):
        acc = np.zeros_like(off)
        np.add.at(acc, edges[:, 0], off[edges[:, 1]])
        np.add.at(acc, edges[:, 1], off[edges[:, 0]])
        mean = acc / np.maximum(deg, 1)[:, None]
        off = off + k * (mean - off) * (deg > 0)[:, None]
    return off


def offsets(pieces, c, points_of):
    """{piece name: {shape name: (n, 3) offsets of its game mesh's vertices}}."""
    import copy
    sources = {p.name: source_of(p, c) for p in pieces}
    base_pts = {p.name: points_of(p.lo) for p in pieces}
    base_proj, base_level = {}, {}
    led = lambda p: sources[p.name][0] == "field" and p.name != "head" and not p.name.startswith("hand.") and list(p.bones) != ["head"]
    for p in pieces:
        kind, fn = sources[p.name]
        # (the base's projection converges: from 4 steps hair hanging centimetres off the head never reached the surface,
        # and every shape carried the unfinished path on — the bob's ends were pulled 25 cm through the neck to the chin)
        base_proj[p.name] = project(fn, base_pts[p.name], iters=24) if kind == "field" else fn()
        if led(p):                                                           # (what the body leads keeps its distance from it: keep_level)
            d0, g0 = _grad(fn, base_pts[p.name])
            base_level[p.name] = (d0, g0 / np.maximum(np.linalg.norm(g0, axis=-1, keepdims=True), 1e-9))
    out = {p.name: {} for p in pieces}
    b0, f0 = copy.deepcopy(c.b), copy.deepcopy(c.f)
    for shape, change, moves in shapes(c):
        name = shape.rstrip("+-")
        if name in EYE_WARPS:
            old = getattr(c.f, name)
            change(c.b, c.f)
            new = getattr(c.f, name)
            for a in vars(f0):
                setattr(c.f, a, getattr(f0, a))
            for p in pieces:
                # (the brows of hairs too: lying on the skin the warp moves, they sank into it or hung where it was)
                if p.name == "head" or p.name.startswith("brows"):
                    off = warp_eyes(base_pts[p.name], c, name, new, old)
                    if p.name == "head" or np.abs(off).max() >= 2e-5:
                        out[p.name][shape] = off
            continue
        change(c.b, c.f)                                                     # (in place: every closure of the sculpt sees it)
        try:
            for p in pieces:
                kind, fn = sources[p.name]
                body_led = kind == "field" and p.name != "head" and not p.name.startswith("hand.") and list(p.bones) != ["head"]
                head_led = kind == "rigid" or list(p.bones) == ["head"]
                if (moves == "f" and body_led) or (moves == "b" and head_led):
                    continue                                                 # (a face's parameter moves no garment; a body's, no hair)
                if p.name in base_level:
                    off = led_shift(fn, base_pts[p.name], *base_level[p.name], project(fn, base_proj[p.name]) - base_proj[p.name])
                elif kind == "field":
                    off = project(fn, base_proj[p.name]) - base_proj[p.name]
                else:
                    off = np.tile(fn() - base_proj[p.name], (len(base_pts[p.name]), 1))
                if np.abs(off).max() < 2e-5:
                    continue                                                 # (an empty shape: none on this piece)
                out[p.name][shape] = off
        finally:
            for name in vars(b0):
                setattr(c.b, name, getattr(b0, name))
            for name in vars(f0):
                setattr(c.f, name, getattr(f0, name))
    return out
