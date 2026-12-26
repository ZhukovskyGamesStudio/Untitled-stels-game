"""The character editor's sliders as the mannequin's parameters: their names, their order and limits (PARAMS — the game's
HumanLookRules.Params), and the four departments' people written as slider values over the base (presets → human_base.json).

What a slider does to the game's model is humanlib/shape.py: a warp of the figure's space, read by the skin and by
everything worn. `project` lays points on a field's surface (skinning.onto_body).
"""
import numpy as np

from . import body as B
from . import face as F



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


def presets(base_b, base_f, people, builds, heights, height_range, faces=None):
    """The four people as the editor's sliders over the base: each parameter's offset from the base in its change,
    -1 … 1 (a woman's over the base made a woman: her own traits on top of the "sex" shape's), the height, the hair.
    `faces`: {who: {slider: value}} of those whose face is given by the sliders themselves (shape.FACES)."""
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
            if part == "f" and who in (faces or {}):
                values[name] = faces[who].get(name, 0.0)
        # (a list in the game's order — the form, the height, then PARAMS —: JsonUtility reads lists, not maps)
        out.append(dict(who=who, hair=person.hair, hair_colour=list(person.hair_colour), iris=list(person.iris),
                        values=[values["sex"], values["height"]] + [values[p[0]] for p in PARAMS] + [round(float(v), 3) for v in paints_of(person)] + [values["sex"]],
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
