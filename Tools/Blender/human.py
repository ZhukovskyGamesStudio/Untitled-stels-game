"""The players' rigged humans: four people of four departments (and the station scientist of the old S16 look).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human.py --
          <out: Assets/_Game/Art/Models/Humans> [backend|qa|sysadmin|designer] [preview=<file.png>] [static=<file.fbx>] [draft]

Writes <out>/human_<who>.fbx — one armature ("Rig") with skinned meshes and the takes Idle, Walk, Run, CrouchIdle,
CrouchWalk, Down, Sit, Climb, Terminal, Work — and its maps in <out>/../../Textures/Humans/: human_<who>_skin_*.png
(head, hands, eyes) and human_<who>_outfit_*.png (everything else), each a _base (albedo), a _normal (tangent space)
and a _mask (G occlusion, A smoothness). `static=` also writes the meshes alone in the rest pose (what
Tools/Blender/review.py looks at: an FBX with takes comes in posed); `preview=` writes contact sheets of the sculpt,
the game mesh and every take; `draft` sculpts coarser (a quick look at shapes).

How a figure is made (Tools/Blender/humanlib):
  * the body is anatomy as a distance field (body.py): pelvis, rib cage, shoulder girdle, the muscles of the limbs —
    one build per person (broad, slim, soft), the joints the same for all, so every figure plays the same takes;
  * the head is a skull, a jaw, a nose, lips and lids by the measurements of a real head, and a `Face` of proportions
    makes a person of it (face.py): four different faces, hair as a volume in combed locks, a beard;
  * tops are real cloth: cut round the body as one piece, hung on it by the cloth simulation, then what is sewn on
    raised and painted (cloth.py); trousers, hands and shoes are fields (clothes.py);
  * each piece is meshed dense (surface nets), painted on its vertices, cut to a triangle budget, unwrapped, and the
    dense sculpt is baked onto it: normals, colour, occlusion, smoothness (build.py);
  * the rest pose is an A-pose; the skin follows the bones by distance within each piece's own bones (anim.py holds
    the skeleton and the takes).

Parts (the game's renderers; PlayerLooks.PartColor tints by the name's start):
  BodyClothes  the department's garment (hoodie, shirt, vest, jumper)      — tinted the department's colour
  AccentHead   head, neck, hands                                           — tinted the player's skin tone
  AccentBand   lanyard / cable                                             — tinted the team colour
  EyeDetails   headphones, glasses, belt                                   — tinted dark
  Sclera       the eyes                                                    — its own colours
  Outfit       trousers, shoes, hair, beard, everything of its own colour  — its own colours
Blender: x the figure's left, -y its front, z up; Unity gets +Z forward (bake axis conversion on import).
"""
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from humanlib import arm, anim, body, build, cache, cards, clothes, cloth, face, figure as man, handskin, morph, sdf, shape, skin, skinning, trunk, view  # noqa: E402
from humanlib.body import Build, J  # noqa: E402
from humanlib.build import Piece  # noqa: E402
from humanlib.sdf import cone, ell, gauss, smax, smin, win  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
WHO = next((a for a in argv if a in face.PEOPLE), "scientist")
DRAFT = "draft" in argv
PREVIEW = next((os.path.abspath(a[8:]) for a in argv if a.startswith("preview=")), None)
STATIC = next((os.path.abspath(a[7:]) for a in argv if a.startswith("static=")), None)
ITEM_ARG = next((a[5:] for a in argv if a.startswith("item=")), None)     # item=hoodie,bob | item=all: wardrobe items made for this person
_pos = [a for a in argv if a not in face.PEOPLE and a != "draft" and "=" not in a]
OUT = os.path.abspath(_pos[0] if _pos else os.path.join(os.getcwd(), "Assets", "_Game", "Art", "Models", "Humans"))
TEXTURES = os.path.abspath(os.path.join(OUT, "..", "..", "Textures", "Humans"))
K = 1.6 if DRAFT else 1.0                       # the sculpt's cell size, times this

HEAD_C = np.array((0.0, -0.004, 1.660))         # the head's centre on the body
HEAD_S = 1.07                                   # the head on the body is this much bigger than face.py's (a real head is 1/7.5 of the height)


def H(p):
    """A point of the body in the head's own frame (face.py's metres)."""
    return (np.asarray(p, float) - HEAD_C) / HEAD_S

BUILDS = body.BUILDS                            # (the four departments' builds and the base: humanlib/body.py)
# what each outfit's trousers and shoes are like (colours are linear RGB; `sock`: what shows over a low shoe, dark grey by
# default); `tucked`: a belt comes with the trousers;
# the tops are cut of cloth: humanlib/cloth.py CUTS
OUTFITS = {
    "backend": dict(trousers=(0.10, 0.14, 0.24), taper=0.0, shoe="sneaker", shoe_colour=(0.78, 0.78, 0.76), sole=(0.85, 0.85, 0.83)),
    "qa": dict(tucked=True, trousers=(0.085, 0.085, 0.10), taper=0.014, trouser_stack=0.25, crease=1.0, trouser_style="slacks", shoe="flat",
               shoe_colour=(0.05, 0.045, 0.045), sole=(0.03, 0.03, 0.03)),
    "sysadmin": dict(tucked=True, shirt=(0.42, 0.47, 0.52), trousers=(0.17, 0.16, 0.12), taper=-0.006, cargo=True, trouser_ease=0.014, trouser_stack=0.6,
                     trouser_style="slacks", shoe="boot", shoe_colour=(0.16, 0.10, 0.06), sole=(0.04, 0.035, 0.03)),
    "designer": dict(trousers=(0.045, 0.045, 0.05), taper=-0.046, trouser_stack=0.0, trouser_hem=0.082, crease=1.0, trouser_style="slacks", shoe="sneaker",
                     shoe_colour=(0.60, 0.16, 0.14), sole=(0.88, 0.87, 0.84)),
    # the found trousers: grey joggers narrowing to the ankle, faded blue flares wide from the knee
    "joggers": dict(trousers=(0.30, 0.30, 0.31), taper=0.028, trouser_ease=0.013, trouser_stack=0.0, trouser_hem=0.11, trouser_style="plain", shoe="sneaker",
                    shoe_colour=(0.78, 0.78, 0.76), sole=(0.85, 0.85, 0.83)),
    "flares": dict(trousers=(0.22, 0.30, 0.45), taper=-0.040, flare=True, trouser_stack=0.0, trouser_hem=0.06, trouser_style="jeans", shoe="sneaker",
                   shoe_colour=(0.78, 0.78, 0.76), sole=(0.85, 0.85, 0.83)),
}

TORSO = ["hips", "spine", "chest"]
RADIUS = body.RADIUS


def _step(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


# the hand's passes, metres along the finger from the joint: from the hand into a finger (the thumb), across its middle and
# its last joint (half the pass); how fast a finger's say falls at its neighbour's root, and where along it the sharing ends
KNUCKLE, THUMB_IN, MIDDLE, LAST = (-0.026, 0.022), (-0.019, 0.036), 0.011, 0.010
WEB, WEB_ENDS = 0.0036, (0.015, 0.030)


def hand_weights(points, sd):
    """Skin weights of a hand's points (side "L" / "R"): every finger follows its own three bones — a point belongs to
    the finger it is nearest to, its weight passes from bone to bone across each joint and from the hand to the finger
    across the knuckle — and the rest follows the hand and the forearm by distance. Fingers lie millimetres apart:
    weights by the distance to every bone would drag a finger after its neighbour. At their roots, where the skin goes
    over from one finger to the next (the web, the knuckles' row), two fingers share it by how near each is.
    (The passes' lengths, KNUCKLE … WEB, are fitted on ten poses of the hand: passes of 8–13 mm, as short as a joint's
    crease, drew the skin of a fist at the knuckles to twice its length and folded it through itself in the palm.)"""
    fine = "hand" in skinning.RULES
    p = np.array(points, float)
    if sd == "R":
        p[:, 0] *= -1
    chains = clothes.hand_chains()
    names = list(chains)
    n = len(p)
    near = np.full(n, 1e9)
    own = np.zeros(n, int)
    far = np.zeros((len(names), n))                                # … and how far it is
    along = np.zeros((len(names), n, 3))                           # for every finger: metres past the head of each of its bones
    for k, name in enumerate(names):
        pts = chains[name]
        best = np.full(n, 1e9)
        for i in range(3):
            d, _ = sdf.seg_dist(p, pts[i], pts[i + 1])
            ab = pts[i + 1] - pts[i]
            along[k, :, i] = ((p - pts[i]) @ ab) / np.linalg.norm(ab)
            best = np.minimum(best, d)
        own = np.where(best < near, k, own)
        near = np.minimum(near, best)
        far[k] = best
    web = np.exp(-(far - near) / WEB)
    web /= web.sum(0)
    seg = {b: (np.array(a), np.array(c)) for b, (a, c) in anim.bone_segments().items()}
    out = build.weights(np.array(points, float), seg, [f"forearm.{sd}", f"hand.{sd}"], RADIUS)
    for k, name in enumerate(names):
        mine = own == k
        a = along[k]
        if fine:
            root = 1 - _step(a[:, 0], *WEB_ENDS)
            mine = web[k] * root + mine * (1 - root)
        # into the finger across the knuckle (the thumb's first bone lies inside the palm: it takes the ball of the thumb,
        # as far as the thumb's own flesh reaches), then from bone to bone across each joint
        if name == "thumb":
            w_in = _step(a[:, 0], *(THUMB_IN if fine else (-0.004, 0.022))) * mine * _step(0.030 - near, 0.0, 0.012)
        else:
            w_in = _step(a[:, 0], *(KNUCKLE if fine else (-0.007, 0.006))) * mine
        middle, last = (MIDDLE, LAST) if fine else (0.005, 0.004)
        w23 = _step(a[:, 1], -middle, middle)
        w3 = _step(a[:, 2], -last, last)
        for b in list(out):
            out[b] = out[b] * (1 - w_in)
        for i, w in enumerate((w_in * (1 - w23), w_in * w23 * (1 - w3), w_in * w23 * w3)):
            out[f"{name}.{i + 1}.{sd}"] = w
    return out


def head_weights(points, own=None):
    """Skin weights of the head's piece (head, neck, the skin in the collar): the skull and the face — everything over
    the jaw's line and the nape — follow the head alone, the throat under the jaw passes to the neck, the neck's base to
    the chest. By the distance to the bones (the chest's reach is the widest) the face took half its weight from the
    chest: whenever the head bowed, lifted or turned, the nose and the chin stayed behind with the body and the face
    stretched out from under the hair, the glasses and the beard, which are rigid with the head. `own`: the same points on
    the figure — the skull's base is then read by his own head joint: it is 4 cm over the mannequin's, and the throat
    given to the head by the mannequin's swung through the collar, 16 mm in a crouch; the throat's pass to the chest
    stays the mannequin's, the one the collars are weighed by."""
    p = np.array(points, float)
    seg = anim.bone_segments()
    head, neck = np.array(seg["head"][0], float), np.array(seg["neck"][0], float)
    over = (p[:, 2] - head[2]) - 0.30 * (p[:, 1] - head[1])     # over the skull's base: a plane lower at the chin than at the nape
    skull = _step(over, -0.035, 0.0)
    if own is not None:
        own, at = np.asarray(own, float), dict((n, np.array(h, float)) for n, h, _, _ in man.bones())["head"]
        skull = _step((own[:, 2] - at[2]) - 0.42 * (own[:, 1] - at[1]), -0.035, 0.004)
    throat = _step(p[:, 2], neck[2] - 0.03, neck[2] + 0.03) if "neck" not in skinning.RULES else _step(p[:, 2], *skinning.THROAT)
    return {"head": skull, "neck": (1 - skull) * throat, "chest": (1 - skull) * (1 - throat)}


def _top(points, seg, bones, layered=False):
    return (skinning.top_weights(points, seg, FIGURE, bones, layered) if "tops" in skinning.RULES
            else trunk.weights(points, seg, RADIUS, FIGURE, bones=bones))


def cuff_weights(points, own, seg, sd):
    """A bare forearm under a rolled sleeve: up where a cuff sits its skin takes the weights a sleeve has there — the
    sleeves' own rule (every top is skinned by it) asked a cuff's thickness out from the skin — so it moves as the cuff
    round it does, and passes to its own weights (the forearm, the hand, the fingers) towards the wrist. A cuff hangs by
    the hip in the rest pose and takes a little of the torso's weight; skin that followed the forearm alone left the cuff
    by centimetres whenever the arm was raised. Any top may be worn over these arms, so no sleeve is copied: a long
    sleeve hides the forearm anyway. `own`: the hand's weights (hand_weights), `sd` its side."""
    at = np.array(points, float)
    elbow, wrist = seg[f"forearm.{sd}"]
    axis = wrist - elbow
    along = ((at - elbow) @ axis) / float(axis @ axis)
    cuff = 1 - _step(along, 0.46, 0.64)                                # 1 in the cuff … 0 towards the wrist
    # (the sleeve's rule read where a sleeve reads it: on the arm's surface — onto_body —, the skin's thinned end inside
    # it laid out onto it too)
    if "cuff" in skinning.RULES:
        under = skinning.onto_body(at, FIGURE)
    else:
        on_axis = elbow + along[:, None] * axis
        off = at - on_axis
        far = np.maximum(np.linalg.norm(off, axis=1, keepdims=True), 1e-6)
        under = on_axis + off / far * (far + CUFF_OFF)
    sleeve = _top(under, seg, TORSO + ["neck"] + both("shoulder", "upper_arm", "forearm"))
    bones = sorted(set(own) | set(sleeve))
    zero = np.zeros(len(at))
    w = np.stack([np.asarray(own.get(b, zero)) * (1 - cuff) + np.asarray(sleeve.get(b, zero)) * cuff for b in bones], axis=1)
    w = np.where(w >= np.sort(w, axis=1)[:, -4][:, None], w, 0.0)      # (the four strongest, as everywhere)
    w /= np.maximum(w.sum(1, keepdims=True), 1e-12)
    return {b: w[:, i] for i, b in enumerate(bones)}




CUFF_OFF = 0.02                         # a rolled cuff's cloth lies about this far out from the forearm's skin, metres


def both(*names):
    return [f"{n}.{s}" for n in names for s in ("L", "R")]


def mx(p):
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    return q


def mirrored(obj, name):
    o = obj.copy()
    o.data = obj.data.copy()
    o.name = name
    bpy.context.collection.objects.link(o)
    pts = sdf.points_of(o)
    pts[:, 0] *= -1
    sdf.set_points(o, pts)
    o.data.flip_normals()
    return o


def sculpt(name, f, lo, hi, h, mirror=False):
    t = time.time()

    def make():
        o = sdf.mesh(name, f, lo, hi, h * K, mirror=mirror)
        sdf.keep_biggest(o)
        return o
    # (from the disk cache when the field still answers as it did: humanlib/cache.py — a rebuild remakes what changed)
    o = cache.sculpt(f"{WHO}|{ITEM_ARG}|{name}|{tuple(lo)}|{tuple(hi)}|{h * K}|{mirror}", name, f, lo, hi, make)
    print(f"SCULPT {name}: {len(o.data.vertices)} verts, {time.time() - t:.1f} s")
    return o


# --------------------------------------------------------------------------- the figure

class Who:
    """A person the pieces are made for: their build, face and colours (an item made for one fits their body only)."""
    def __init__(self, who):
        self.who, self.person, self.b = who, face.PEOPLE[who], BUILDS[who]
        global FIGURE
        FIGURE = self.b                                                 # (assemble skins the shoulders by this build's forms)
        self.f = self.person.face
        f = self.f
        self.head_f = lambda p: face.head_with_ears(H(p), f) * HEAD_S
        style = self.person.hair
        self.hair_f = lambda p: face.hair(H(p), f, style) * HEAD_S             # their own hair (what a head torch's band lies on)

    HEAD_C, HEAD_S = HEAD_C, HEAD_S

    def eye_centre(self, s):
        """Where an eye's ball is on the body (s: +1 the left, -1 the right), by the face as it is now."""
        return HEAD_C + face.eye_at(self.f, s) * HEAD_S


# The wardrobe: every item a slot and the outfit (OUTFITS) whose cut and colours it has; made for any person's build.
# Things that lie on a garment come with it (a hood and its strings, a lanyard and badge; a belt and
# a cable coil with the trousers). Hair, a beard and what sits on the head are made on the wearer's own head.
ITEMS = {
    "hoodie": ("top", "backend"), "shirt": ("top", "qa"), "vest": ("top", "sysadmin"), "jumper": ("top", "designer"),
    "jeans": ("bottom", "backend"), "slacks": ("bottom", "qa"), "cargo": ("bottom", "sysadmin"), "wide": ("bottom", "designer"),
    "sneakers": ("feet", "backend"), "flats": ("feet", "qa"), "boots": ("feet", "sysadmin"), "red_sneakers": ("feet", "designer"),
    "messy": ("hair", None), "crop": ("hair", None), "bob": ("hair", None), "buzz": ("hair", None), "bun": ("hair", None),
    "beard": ("beard", None), "stubble": ("beard", None),
    "headphones": ("head", None), "torch": ("head", None), "beret": ("head", None),
    "beanie": ("head", None), "cap": ("head", None),             # (the camp's people wear them most: CampResidentRules)
    "glasses": ("eyes", None),
    # found in the run (the game's ClothesUnlocks): their own cut, made like the others
    "parka": ("top", "parka"), "tracksuit": ("top", "tracksuit"), "trench": ("top", "trench"),
    "joggers": ("bottom", "joggers"), "flares": ("bottom", "flares"),
}
# what each person wears out of the box (the game's HumanOutfits config says the same; the game can swap any of it)
DEFAULTS = {
    "backend": ["hoodie", "jeans", "sneakers", "messy", "headphones"],
    "qa": ["shirt", "slacks", "flats", "bob", "glasses"],
    "sysadmin": ["vest", "cargo", "boots", "buzz", "beard", "torch"],
    "designer": ["jumper", "wide", "red_sneakers", "bun", "beret"],
    "base": ["hoodie", "jeans", "sneakers", "messy"],              # (the one model of the game: each department dresses it, HumanWardrobe)
}
# how tall each of the four is, a share of the sculpt's 1.80 m: their presets' height slider (HumanLookRules.HeightRange)
HEIGHTS = {"backend": 1.015, "qa": 0.93, "sysadmin": 0.985, "designer": 0.955}
HEIGHT_RANGE = 0.07


def figure(who, items=None, body_too=True):
    """Sculpts and paints the pieces of a person: the body (head, hands with the forearms, eyes) and the items — their
    own outfit by default. [Piece], every item's pieces with its slot."""
    c = Who(who)
    items = DEFAULTS[who] if items is None else items
    pieces = body_pieces(c) if body_too else []
    for name in items:
        made = ITEM_MAKERS[name](c, items)
        for p in made:
            p.slot = ITEMS[name][0]
        pieces += made
    return pieces


def body_pieces(c):
    """The skin: the head with the neck, both hands with the forearms (bare under rolled sleeves, hidden in long ones),
    the eyes."""
    person, b, f = c.person, c.b, c.f
    pieces = []
    head_f = c.head_f

    def skin_f(p):
        d = smin(head_f(p), body.neck(mx(p), Build(neck=b.neck, soft=b.soft)), 0.014)
        d = smax(d, np.minimum(p[..., 1] - 0.050, 1.470 - p[..., 2]), 0.004)      # the neck's base stays inside the garment's back (it showed under a collar)
        return smax(d, 1.405 - p[..., 2], 0.004)
    hd = sculpt("head", skin_f, (-0.116, -0.15, 1.39), (0.116, 0.14, 1.82), 0.0013)      # (both halves: no face is its own mirror image — face.skew)
    rgb, gloss = paint_head(H(sdf.points_of(hd)), person)
    build.paint(hd, rgb, gloss)
    for name, m in zip(PAINTS, paint_head_masks(H(sdf.points_of(hd)), person)):
        build.paint_attribute(hd, name, m)                         # (the skin's paint masks: Stealth/Skin lays them per player)

    def keep_face(pts):
        p = H(pts)
        front = np.clip((-p[:, 1] - 0.035) / 0.03, 0, 1) * np.clip((0.065 - p[:, 2]) / 0.02, 0, 1) * np.clip((p[:, 2] + 0.115) / 0.02, 0, 1)
        q = mx(p)
        fine = sum(np.exp(-(np.linalg.norm((q - c_) / r, axis=1)) ** 2) for c_, r in (
            ((0, -0.095, face.mouth_z(f)), (0.032, 0.022, 0.016)), ((0.0315, -0.08, 0.008), (0.022, 0.022, 0.014)), ((0, -0.105, -0.034), (0.022, 0.022, 0.018))))
        ears = np.clip((q[:, 0] - 0.068) / 0.004, 0, 1) * (np.abs(p[:, 2]) < 0.04)
        neck = 0.50 * np.clip((-0.095 - p[:, 2]) / 0.02, 0, 1)                    # a round neck, not a prism
        return np.maximum(np.maximum(0.45 * front + 0.5 * np.clip(fine, 0, 1), 0.35 * ears), neck)
    # (6500 triangles, the eyes, the nose and the lips held hardest: with 4400 a lip was six segments wide and the game
    # mesh cut under the nose's wings — no bake makes that smooth)
    # (fine: a second pass of the bake looks for the sculpt only 4 mm off the game mesh — from 12 mm the upper lip found the
    # nose's underside first and baked it in: knobs under the nose, a cracked lip, a shadow round the nose's wings)
    if c.who == "base":                                     # (the game's human: the sculpted man's own skin and eyes; the mannequin's head only bears the brows)
        return skin.pieces() + brow_pieces(c, hd)
    pieces.append(Piece("head", "AccentHead", "skin", hd, 6500, ["chest", "neck", "head"], keep=keep_face, texel=1.6, fine=0.004, angle=45.0))   # (at 66° the ear folded onto itself in UV)

    # the hands always with the forearms: any top may roll its sleeves up (a long sleeve hides the forearm; it is hollow at the cuff)
    W = J["wrist"]
    hand_f = lambda p: clothes.forearm_skin(p, b, f.female, 0.36)   # noqa: E731
    hand = sculpt("hand.L", hand_f, W + (-0.21, -0.12, -0.20), W + (0.14, 0.12, 0.26), 0.0012)
    # (the relief finer than the sculpt — the nails, the knuckles' wrinkles, the palm's lines, the veins — and the paint:
    # humanlib/handskin.py)
    parts = handskin.detail(hand, hand_f, 0.0012 * K)
    build.paint(hand, *handskin.paint(sdf.points_of(hand), build.normals_of(hand), parts))
    for name in PAINTS:
        build.paint_attribute(hand, name, 0.0)
    hand_r = mirrored(hand, "hand.R")

    def keep_fingers(pts):
        q = clothes.hand_frame(mx(pts))                 # triangles go to the fingers and the thumb, not to the palm's flat
        return np.clip(np.maximum((q[:, 0] - 0.075) / 0.02, (q[:, 1] - 0.030) / 0.012), 0, 1) * 0.9
    for o, sd in ((hand, "L"), (hand_r, "R")):
        # (1500 triangles left every finger an octagon in a close-up: the fingers take the extra)
        pieces.append(Piece(o.name, "AccentHead", "skin", o, 3000, [f"forearm.{sd}", f"hand.{sd}"], keep=keep_fingers, texel=1.3, fine=(0.0035, 0.0015), angle=40.0))
        # (from 3.5 mm off a finger's side the ray starts inside the next finger — the gap is 2–3 mm — and bakes that one:
        # light blotches between the fingers; the 1.5 mm pass finds the finger's own skin, the game mesh is within 1 mm of it)

    pieces += brow_pieces(c, hd)
    e = face.eye_centre(f)
    for s, sd in ((1, "L"), (-1, "R")):
        cen = HEAD_C + face.eye_at(f, s) * HEAD_S
        eye = eyeball(f"eye.{sd}", cen, 48, 24)
        build.paint(eye, *paint_eye((sdf.points_of(eye) - cen) / HEAD_S, person))
        for name in PAINTS[:2]:
            build.paint_attribute(eye, name, 0.0)
        build.paint_attribute(eye, PAINTS[2], np.stack([np.zeros(len(eye.data.vertices))] * 2 + [iris_mask((sdf.points_of(eye) - cen) / HEAD_S)], 1))
        p = Piece(eye.name, "Sclera", "skin", eye, 0, ["head"], texel=2.2)
        p.ao_alone = True
        p.lo = eyeball(f"eye.{sd}_lo", cen, 20, 12, outside=True)
        pieces.append(p)
    return pieces


# --------------------------------------------------------------------------- the items

# hair cards of a style: length, segments, width, coverage (cards over a spot, all layers), how near the skin they stop,
# how far their tips stand off
CARDS = {
    "messy": (0.050, 6, 0.006, 7.0, 0.0010, 0.0025),          # (tips lifted 4 mm stood off the silhouette as needles)
    "crop": (0.030, 4, 0.0055, 7.0, 0.0010, 0.0020),
    "bob": (0.110, 8, 0.0075, 6.0, 0.0010, 0.0022),
    "bun": (0.080, 7, 0.007, 6.5, 0.0010, 0.0014),
    "buzz": (0.016, 2, 0.0095, 3.0, 0.0006, 0.0006),          # (cards lying flat: fewer and larger, the hairs on them short)
    "beard": (0.018, 3, 0.0038, 7.0, 0.0003, 0.0022),
    "stubble": (0.0060, 2, 0.0065, 3.0, 0.0002, 0.0002),      # (drawn blended: a few hairs a card, cards over one another)
}
# how a style's cards are cut and lit: the taper to the tip, how round across (cards.mesh) — short hair lies flat and
# ends in the texture's ragged tips (pointed and rounded, every card of a buzz cut and a beard was a tooth, a scale)
ROOT_LENGTH = 0.025        # the roots' cards are no longer (two segments each: a longer one cut across the skull's curve, and a long style combed back was thin for centimetres from its hairline)
ROOT_COVER = {"buzz": 5.5, "beard": 4.6}          # how many times over the roots' layer's strips cover the skin (a buzz cut, nothing over its roots, showed cracks of skin)
ROOT_COVER_ANY = 3.6               # … any other style (2.4 of pointed leaves: half the scalp showed between them — at 0.55 of a strip covering, under 1.0 over a spot)
# a roots' card: near a rectangle — the taper to the tip, the width at its root, over what share it widens, how round it is lit
# (pointed at both ends like a lock, a roots' card covered half its strip: the skin showed through in a net)
ROOT_SHAPE = (0.30, 0.75, 0.15, 0.30)
CARD_SHAPE = {"buzz": (0.25, 0.25), "beard": (0.45, 0.35), "stubble": (0.10, 0.0)}
LOCK_SHAPE = (0.65, 0.55)           # any other style's locks: tapering, lit flatter (round, every lock its own tube with its own highlight; tapered to 0.15 every tip was a needle on the silhouette)
# how many cards of a long style's lock layers draw together into one lock, how far apart their roots may be, how far
# their tips go to the lock's guide (cards.clump): each card its own way at its own slant was a hedgehog of needles
CLUMP = {"messy": (6, 0.012, 0.80), "crop": (6, 0.010, 0.70), "bob": (8, 0.014, 0.80), "bun": (8, 0.012, 0.70)}
# the layers of cards, from the scalp out (no sculpted mass under them: the cards are the hair): how deep in the hair's
# own thickness over the skin (0 its outer surface, 1 the skin), the cards' width, their kind (the texture's columns),
# their share of the coverage, of the tip's lift and of the length
LAYERS = [
    # the roots: short dense hairs flat on the skin over all the scalp — as real hair is densest at its roots (the long
    # cards part, fan out and stop at the hairline: the skin showed between them, and nothing may be painted there)
    ((0.97, 1.00), 1.7, "fuzz", 0.45, 0.0, 0.50),                # (narrow and long: short wide ones were scales; fuzz — ragged at the root too: the dense column's roots lined a hairline combed back with bricks)
    ((0.82, 0.97), 2.6, "dense", 0.50, 0.0, 1.0),               # (down at the skin, wide: nothing painted under the hair)
    ((0.40, 0.80), 1.2, "clump", 0.30, 0.15, 1.0),
    ((0.00, 0.30), 0.9, "clump", 0.31, 0.3, 1.05),              # (no stray "loose" layer on top: thin wires floating off every silhouette)
]
SHORT = [((0.97, 1.0), 1.0, "fuzz", 1.0, 0.3, 1.0)]     # a buzz cut: one roots' layer of short hairs (the fine column thinned to crumbs in the game, the dense one's pointed cards were scales)
# a beard: fuzz at the skin, fuzz over it, fine wisps on top and past its outline
# (wider and denser at the skin: narrow cards side by side all combed one way were vertical strips with skin between)
BEARD = [((0.97, 1.0), 2.2, "fuzz", 0.45, 0.0, 0.7), ((0.30, 0.80), 1.6, "fuzz", 0.55, 0.3, 1.0), ((0.00, 0.20), 0.8, "fine", 0.20, 0.6, 1.0)]
# triangles a style's cards may take at most (the layers' cards are cut down in proportion to fit)
CARD_BUDGET = {"beard": 14000, "stubble": 8000}
HAIR_BUDGET = 26000


def hair_cards(name, style, volume, skin, base, cut=None, seed=0, layers=None, press=None):
    """The cards of a style (`base`, the style's sculpted volume, only says where the roots are — it is not shown): layer
    by layer from the scalp out (LAYERS), each card at its own depth in the hair's thickness there; a Piece of the part
    "Hair" with its own UVs on the strand texture (not baked)."""
    # `press(spines) → (spines, hidden)`: a hat on the finished hair — where it presses the cards to and which of them
    # are wholly under it (not made)
    length, segments, width, coverage, stop, tip = CARDS[style]
    layers = layers or (SHORT if style == "buzz" else LAYERS)
    rng = np.random.default_rng(1234 + seed)
    keep = lambda pts, nrm: (skin(pts) > stop * 0.5) & (np.ones(len(pts), bool) if cut is None else cut(pts) > 0.002)
    _, _, area = cards.roots_on(base, keep, 1, rng)
    wanted = [share * coverage * area / (width * wk * length * lk * 0.8) for (_, wk, _, share, _, lk) in layers]
    # the roots' layer is not cut to fit: it is what keeps the skin from showing (each over the skin ~2.4 times — a card
    # tapers and its hairs thin out to the tip, about 0.55 of its strip covers), two segments each; the rest share what is left
    rooted = [(lo >= 0.97) for ((lo, _), *_r) in layers]
    root_len = lambda lk: min(length * lk, ROOT_LENGTH)
    root_cover = ROOT_COVER.get(style, ROOT_COVER_ANY)
    wanted = [root_cover * area / (width * wk * root_len(lk) * 0.8) if r else w for r, w, (_, wk, _, _, _, lk) in zip(rooted, wanted, layers)]
    root_tris = sum(4 * w for r, w in zip(rooted, wanted) if r)
    fit = min(1.0, max(0.0, CARD_BUDGET.get(style, HAIR_BUDGET) - root_tris) / max(1.0, 2 * segments * sum(w for r, w in zip(rooted, wanted) if not r)))
    parts = []
    only = os.environ.get("HAIR_LAYERS")          # (the stand: HAIR_LAYERS=0,1 — only these layers, to see what each covers)
    for li, (((lo, hi), wk, kind, share, tk, lk), want) in enumerate(zip(layers, wanted)):
        count = int(want if lo >= 0.97 else want * fit)
        if count < 1 or (only and str(li) not in only.split(",")):
            continue
        if lo >= 0.97 or style == "stubble":
            # (the roots' layer: spread evenly — at random they bunched and the skin showed between the bunches)
            cand, _, _ = cards.roots_on(base, keep, count * 5, rng)
            roots = cards.even(cand, count, area, rng)
        else:
            roots, _, _ = cards.roots_on(base, keep, count, rng)
        thick = np.maximum(skin(roots) - 0.0006, 0.0)                  # the hair's thickness over the skin at each root
        frac = rng.uniform(lo, hi, len(roots))
        hold = cut
        if lo >= 0.6:
            # the layers next to the scalp lie at a height over the skin itself (deep in the hair's volume its field is
            # rough: laid on it, the inner cards stopped half way and the scalp showed)
            guide, layer = skin, -np.maximum((1 - frac) * thick, stop + 0.0004)    # (over the stop, or a card dies at once)
            # ...but only where there is hair: led by the skin they went on past the hairline, wide flat strips over the
            # forehead and the cheeks
            # (not the roots' layer: short, it does not reach past the hairline, and so held the crown went bare)
            if lo < 0.97:
                hold = (lambda q: 0.0012 - volume(q)) if cut is None else (lambda q: np.minimum(cut(q), 0.0012 - volume(q)))
        else:
            guide, layer = volume, frac * thick
        flow = cards.flow_of(style, H)
        # over the face the hair is combed: no strays at odds, tips down on it (at random there they read as sticks)
        q = H(roots)
        front = np.clip((-q[:, 1] - 0.02) / 0.05, 0, 1) * np.clip((0.115 - q[:, 2]) / 0.05, 0, 1)
        calm = 1.0 - 0.8 * front
        if lo >= 0.97:
            # (each root's card moved half its length back against the combing, so it lies over its root: out of a whorl
            # the cards only fanned away, and its centre stayed bare)
            # (but not out of the hair: at the hairline of a style combed back the roots' cards started on the bare
            # forehead — a row of bricks along the hairline)
            inside = (lambda q: 0.0008 - volume(q)) if hold is None else (lambda q: np.minimum(hold(q), 0.0008 - volume(q)))
            sp, _, cn, _ = cards.grow(guide, skin, roots, lambda p: -flow(p), root_len(lk) * 0.5, 1, width, 0.0, rng,
                                      stop=stop, cut=inside, layer=layer, jitter=0.3)
            roots = sp[np.arange(len(roots)), cn - 1]
        jitter = 0.3 if lo >= 0.97 else (0.55 if style in ("messy", "crop") else 0.4) if lo >= 0.6 else 0.3   # (the under layer a little at odds: no bare star where the combing parts; at 0.9 the needles went every way — a hedgehog)
        spine, normals, n, widths = cards.grow(guide, skin, roots, flow, root_len(lk) if lo >= 0.97 else length * lk, 2 if lo >= 0.97 else segments, width * wk, 0.0, rng,
                                               stop=stop, cut=hold, layer=layer, jitter=jitter * calm)
        if spine.shape[1] < segments + 1:                               # (the roots' two segments: padded, `n` says how many count)
            pad = segments + 1 - spine.shape[1]
            spine = np.concatenate([spine, np.repeat(spine[:, -1:], pad, 1)], 1)
            normals = np.concatenate([normals, np.repeat(normals[:, -1:], pad, 1)], 1)
        if style != "stubble" and (lo < 0.97 or style == "buzz"):
            # (not the roots' layer of a long style: it is what covers the skin up to the hairline)
            # finer towards the hairline, where the hair is thin: a wide lock ending on the temple or the cheek was a leaf
            widths = widths * np.clip(thick / (0.002 if style == "buzz" else 0.004), 0.6, 1.0)
        cols = rng.choice(cards.KINDS[kind], len(roots))
        outer = np.full(len(roots), 1.0 - 0.5 * (lo + hi))        # (how far out of the hair's depth: lit, or in its shade)
        taper, lit_round = CARD_SHAPE.get(style, LOCK_SHAPE)
        # (a buzz cut's card wide from its root: pointed, they left skin between; a long style's half as wide there — pointed at
        # both ends, every card at a hairline combed back was a stroke of its own: a ragged fringe under a beret)
        lock = (taper, 0.6 if style == "stubble" else 0.7 if style == "buzz" else 0.5, 0.15 if style in ("stubble", "buzz") else 0.3, lit_round)
        shapes = np.repeat(np.array(lock, float)[None, :], len(roots), 0)
        if style not in CARD_SHAPE:
            shapes[:, 0] += 0.2 * front                                # (a fringe over the face to points: blunter, its edge was a row of bricks)
        if lo >= 0.97 and style not in ("buzz", "stubble"):
            # the roots' cards near rectangles where the hair is thick, pointed and narrower as it thins to the hairline
            # (rectangles all the way out lined the forehead and the nape with a row of dark bricks)
            # (a beard is thin everywhere — 2–3 mm over the lip: measured as a scalp's hair, the whole moustache was "near
            # its edge" and its cards narrow points hanging over the lip)
            e0, e1 = (0.0004, 0.0015) if style == "beard" else (0.0015, 0.004)
            e = np.clip((thick - e0) / e1, 0, 1)[:, None]
            shapes = shapes * (1 - e) + np.array(ROOT_SHAPE, float)[None, :] * e
            widths = widths * (0.9 + 0.1 * e[:, 0])
        parts.append((spine, normals, n, widths, cols, tip * tk * (1.0 - 0.7 * front), np.clip(outer, 0, 1), shapes, np.full(len(roots), lo < 0.97)))
        print(f"CARDS {name} {kind} {lo:.2f}-{hi:.2f}: {len(roots)} cards, {np.mean((n - 1) / (2 if lo >= 0.97 else segments)) * 100:.0f} % of their length on average")
    cat = lambda k: np.concatenate([q[k] for q in parts], 0)
    spine, normals, tips = cat(0), cat(1), cat(5)
    if style in CLUMP and os.environ.get("HAIR_CLUMP", "1") != "0":
        # the lock layers drawn together into locks, across their depths (a lock is hair from the scalp out)
        per, reach, pull = CLUMP[style]
        locks = np.flatnonzero(cat(8))
        spine[locks] = cards.clump(spine[locks], cat(2)[locks], spine[locks, 0], rng, per=per, reach=reach, pull=pull)
    if style != "stubble" and os.environ.get("HAIR_SETTLE", "1") != "0":
        # laid down together, all the layers: rooted on the scalp, each card resting on those under it (cards.settle);
        # their tips stand off less — they lie on the hair under them, not over a gap
        t = time.time()
        spine, normals = cards.settle(spine, cat(2), cat(3), skin, volume)
        tips = tips * 0.35
        print(f"CARDS {name}: settled in {time.time() - t:.1f} s")
    counts = cat(2)
    if press is not None:
        spine, hidden = press(spine)
        normals = cards._grad(skin, spine)[0]
        counts = np.where(hidden, 1, counts)
        tips = tips * 0.5
        print(f"CARDS {name}: pressed under the hat, {int(hidden.sum())} of {len(hidden)} cards wholly under it")
    shapes = cat(7)
    # lit by the hairdo's smooth outer surface (its field's slope over 5 mm, past the locks' grooves), not each strip's own
    shade = (lambda q: cards.smooth_normal(volume, q)) if style != "stubble" else None
    obj = cards.mesh(name, spine, normals, counts, cat(3), rng, cols=cat(4), tips=tips, outer=cat(6), flyaways=0.0,   # (no flyaways: wires off the silhouette)
                     taper=shapes[:, 0], root=shapes[:, 1], root_over=shapes[:, 2], round=shapes[:, 3], shade=shade,
                     cover=cards.cover(spine, counts, normals) if style != "stubble" else None)   # (pointed locks: a blunt end over the forehead read as a cut strip)
    p = Piece(name, "Hair", "outfit", obj, 0, ["head"])
    p.lo, p.own_uv = obj, True
    print(f"CARDS {name}: {len(obj.data.polygons)} triangles in {len(parts)} layers")
    return p


def item_hair(style):
    def make(c, worn):
        hair_f = lambda p: face.hair(H(p), c.f, style) * HEAD_S
        press = None
        hat = next((h for h in HATS if h in worn), None)
        if hat is not None:
            # A beret does not cut hair away, it presses it: the whole style is grown as on a bare head, then every card
            # under the beret is pushed down to the scalp under its lining, and comes out from under the band as the
            # style goes on — thicker the further below the band. (Cut away where the beret is, only the hair rooted
            # below the band was left: a fringe, the sides and the back grow from under the hat — the hair "vanished",
            # a bare forehead and a few sticks.)
            below, solid = HATS[hat]                                             # metres under the band's lower edge; the hat

            def press(x):
                d = below(x)
                room = (BERET_IN - 0.0004) + 0.9 * np.maximum(d - 0.002, 0.0)        # how high over the skin hair may stand there
                g, h = cards._grad(c.head_f, x)
                # (squeezed, not clipped: the layers keep their order under the lining instead of all lying at one height)
                squeezed = room * (1.0 - np.exp(-np.maximum(h, 0.0) / room))
                x = x - g * np.maximum(h - np.maximum(squeezed, 0.0004), 0.0)[..., None]
                for _ in range(4):                                                   # and out of the crown slouching down over the band
                    s = solid(x, c)
                    g, h = cards._grad(c.head_f, x)
                    move = np.where(d > 0.0, np.clip(0.0010 - s, 0.0, 0.004), 0.0)
                    x = x - g * np.minimum(move, np.maximum(h - 0.0004, 0.0))[..., None]
                return x, np.all(below(x) < -0.006, axis=-1)                         # (a card wholly over the band's edge is never seen)
        # the style's volume, sculpted only to spread the cards' roots over (no mass under the cards: they are the hair)
        hair = sculpt("hair", hair_f, (-0.125, -0.15, 1.49), (0.125, 0.17, 1.85), 0.0016)
        piece = hair_cards("cards", style, hair_f, c.head_f, hair, press=press)
        bpy.data.objects.remove(hair, do_unlink=True)
        return [piece]
    return make


def item_beard(c, worn):
    beard_f = lambda p: face.beard(H(p), c.f) * HEAD_S
    bd = sculpt("beard", beard_f, (-0.116, -0.15, 1.50), (0.116, 0.07, 1.70), 0.0013)      # (on a crooked jaw; only where the roots are)
    piece = hair_cards("beard_cards", "beard", beard_f, c.head_f, bd, seed=7, layers=BEARD)
    bpy.data.objects.remove(bd, do_unlink=True)
    return [piece]


def item_stubble(c, worn):
    """Two days of stubble: very short fine hairs over where a beard grows, lying on the skin (no shadow painted on it)."""
    zone_f = lambda p: face.beard(H(p), c.f) * HEAD_S
    bd = sculpt("stubble", zone_f, (-0.116, -0.15, 1.50), (0.116, 0.07, 1.70), 0.0013)
    on_skin = lambda p: c.head_f(p) - 0.0003
    piece = hair_cards("stubble_cards", "stubble", on_skin, c.head_f, bd, seed=11,
                       layers=[((0.0, 0.0), 1.0, "stub", 1.0, 1.0, 1.0)])
    bpy.data.objects.remove(bd, do_unlink=True)
    return [piece]


def trousers_of(c, o, loops=None):
    """An outfit's trousers on this body: their field and the waistband's height. With a belt (`tucked`) the belt loops
    stand over it; `loops=0`: without them — what the belt itself lies on."""
    waist = 1.040
    loops = (0.0080 if o.get("tucked") else 0.0030) if loops is None else loops
    return legs_apart(lambda p: clothes.trousers(p, c.b, ease=o.get("trouser_ease", 0.009), hem=o.get("trouser_hem", 0.075 if o["shoe"] != "boot" else 0.10), stack=o.get("trouser_stack", 1.0), crease=o.get("crease", 0.0),
                                       waist=waist, taper=o["taper"], cargo=o.get("cargo", False), style=o.get("trouser_style", "jeans"), loops=loops,
                                       flare=o.get("flare", False))), waist


LEGS_GAP = 0.005        # trousers: half the gap between the legs under the crotch's seam (skinning.CROTCH), metres


def legs_apart(field):
    """Trousers' field with the legs parted under the crotch's seam. The thighs of a standing figure touch, and the two
    legs' forms melted into one down to 10–20 cm under the crotch: a web between them, torn by every step."""
    def f(p):
        # (the slit closes upwards into the seam over 2.5 cm: over it the cut is inside the body, where it changes nothing)
        return smax(field(p), LEGS_GAP - 0.025 * _step(p[..., 2], skinning.CROTCH, skinning.CROTCH + 0.025) - np.abs(p[..., 0]), 0.003)
    return f


def worn_on_body(p):
    """Whether a piece lies on the body under the clothes (a garment, what is sewn or hung on it, trousers, a belt):
    its weights are read on the body's surface under it (onto_body). Not the skin itself, the eyes, what the head
    carries, the hair, nor the trousers and shoes (their own rules)."""
    return (p.part in ("BodyClothes", "Outfit", "AccentBand", "EyeDetails") and list(p.bones) != ["head"]
            and not p.name.startswith(("shoe.", "hair", "beard", "stubble", "Hair", "brows", "trousers", "belt", "cable")))


def item_bottom(origin):
    def make(c, worn):
        o, b = OUTFITS[origin], c.b
        tr_f, waist = trousers_of(c, o)
        tr = sculpt("trousers", tr_f, (-0.30, -0.22, 0.05), (0.30, 0.22, 1.08), 0.0032)       # (both halves: the folds of the two legs differ)
        build.paint(tr, *paint_trousers(sdf.points_of(tr), build.normals_of(tr), o["trousers"], o.get("trouser_style", "jeans"), b.hips))
        pieces = [Piece("trousers", "Outfit", "outfit", tr, 2000, ["hips", "spine"] + both("thigh", "shin"))]
        if o.get("tucked"):
            # a belt where the shirt goes into the trousers, with a buckle
            under_f = trousers_of(c, o, loops=0.0)[0]                          # (the loops go over the belt: they belong to the trousers)

            def belt_f(p):
                d = under_f(p)
                band = smax(smax(d - 0.0045, -(d + 0.004), 0.001), np.abs(p[..., 2] - (waist - 0.022)) - 0.017, 0.002)
                return smin(band, sdf.box(p, (0, -0.118 - 0.9 * b.belly - (0.02 if b.waist > 1.1 else 0.0), waist - 0.022), (0.022, 0.012, 0.016), 0.003), 0.002)
            belt = sculpt("belt", belt_f, (-0.22, -0.24, waist - 0.06), (0.22, 0.2, waist + 0.02), 0.0018)
            bp = sdf.points_of(belt)
            buckle = (np.abs(bp[:, 0]) < 0.024) & (bp[:, 1] < -0.09) & (np.abs(bp[:, 2] - (waist - 0.022)) < 0.018)
            build.paint(belt, np.where(buckle[:, None], 6.0, 1.0) * np.ones((len(bp), 3)), np.where(buckle, 0.75, 0.4))
            pieces.append(Piece("belt", "EyeDetails", "outfit", belt, 420, ["hips", "spine"]))
        if origin == "sysadmin":
            def cable_f(p):                                                      # a coil of cable at the hip, on its strap
                cc = np.array((0.172 * b.hips + 0.012, 0.0, 0.955))
                r = np.hypot(p[..., 1] - cc[1], p[..., 2] - cc[2])
                d = None
                for k in range(3):
                    t = np.hypot(r - (0.072 - 0.004 * k), p[..., 0] - (cc[0] + 0.009 * k)) - 0.0065
                    d = t if d is None else smin(d, t, 0.002)
                return smin(d, cone(p, (cc[0] - 0.02, 0.0, cc[2] + 0.07), (cc[0] + 0.02, 0.0, cc[2] + 0.075), 0.007), 0.004)
            cb = sculpt("cable", cable_f, (0.12, -0.10, 0.86), (0.24, 0.10, 1.06), 0.0015)
            build.paint(cb, 1.0, 0.45)
            pieces.append(Piece("cable", "AccentBand", "outfit", cb, 420, ["hips", "thigh.L"]))
        return pieces
    return make


def item_feet(origin):
    def make(c, worn):
        o = OUTFITS[origin]
        shoe = sculpt("shoe.L", lambda p: clothes.shoe(p, o["shoe"]), (0.03, -0.21, -0.004), (0.175, 0.12, 0.22), 0.0018)
        build.paint(shoe, *paint_shoe(sdf.points_of(shoe), o))
        return [Piece(s.name, "Outfit", "outfit", s, 900, [f"shin.{sd}", f"foot.{sd}", f"toe.{sd}"]) for s, sd in ((shoe, "L"), (mirrored(shoe, "shoe.R"), "R"))]
    return make


CLOTH_PARTS = {"hoodie": ["top", "hood", "strings"], "jumper": ["top", "band"], "shirt": ["top", "collar", "lanyard", "badge"],
               "shirt_rolled": ["top", "collar"], "vest": ["top"], "parka": ["top", "hood"], "tracksuit": ["top"], "trench": ["top", "collar"]}


def hung(c, kind, over=None, tint=(1.0, 1.0, 1.0)):
    """A garment of real cloth hung on this body by simulation (humanlib/cloth.py) and what lies on it, by name.
    (Cached by the body under it and the cloth's code: the simulation is the slowest step after the sculpts.)"""
    import hashlib
    probe_at = np.random.default_rng(7).random((4000, 3)) * (0.7, 0.5, 0.9) + (-0.35, -0.25, 0.75)
    key = f"{kind}|{K}|{tint}|{cache.sources_hash(cloth, clothes, body, trunk)}|{hashlib.sha1(body.body(probe_at, c.b).tobytes()).hexdigest()}"
    return cache.objects("cloth", key, CLOTH_PARTS[kind], lambda: cloth.garment(c.b, kind, K, over=over, tint=tint))


# a collar bakes from close: its leaf lies millimetres over its stand and the cloth, and from the usual 12 mm the stand's
# rays found the leaf first and the leaf's its own other side — a row of dark dots along it, read as stitching
COLLAR_RAY = (0.004, 0.0015)


def over_belly(pts):
    """… a short jacket, its hem at the waist: the front only (its gathered hem cut fine came out in rags)."""
    p = np.asarray(pts, float)
    return keep_belly(pts) * ((p[:, 1] < 0) & (np.abs(p[:, 0]) < 0.20))


def keep_belly(pts):
    """Where a top's game mesh keeps its triangles: the front of the trunk from the hips to the ribs. Hanging flat at
    rest it was cut to 12 cm triangles, and the belly and waist shapes bulge it there: the flat faces between the
    vertices sank 2 cm under them, through the trousers' waistband and loops under it. And all round the hips, where a
    bent leg and a wide waist did the same at the sides and the seat."""
    p = np.asarray(pts, float)
    band = np.clip((p[:, 2] - 0.90) / 0.05, 0, 1) * np.clip((1.26 - p[:, 2]) / 0.06, 0, 1)
    front = np.clip(-p[:, 1] / 0.05, 0, 1) * np.clip((0.20 - np.abs(p[:, 0])) / 0.05, 0, 1)
    hips = np.clip((p[:, 2] - 0.88) / 0.03, 0, 1) * np.clip((1.12 - p[:, 2]) / 0.04, 0, 1) * np.clip((0.30 - np.abs(p[:, 0])) / 0.04, 0, 1)
    return BELLY_KEEP * np.maximum(band * front, hips)


BELLY_KEEP = 0.8
TOP_TRIS = 4200                # a top's triangles: at 3400 the hips' kept ones left the shoulders and the neckline too few


def item_top(origin):
    """A top of an outfit made for this body: every one is cut of cloth and hung (humanlib/cloth.py); a collar, a
    hood, drawstrings, a lanyard and a badge come laid on it."""
    def make(c, worn):
        arms = both("shoulder", "upper_arm", "forearm")
        on_chest = ["chest", "neck", "spine"]
        if origin in ("parka", "tracksuit", "trench"):                   # the found tops: one garment and what lies on it
            m = hung(c, origin)
            laid = [Piece(n, "BodyClothes", "outfit", m[n], 520 if n == "hood" else 800, on_chest, **({} if n == "hood" else dict(ray=COLLAR_RAY[0], fine=COLLAR_RAY[1])))
                    for n in CLOTH_PARTS[origin] if n != "top"]
            return [Piece("top", "BodyClothes", "outfit", m["top"], TOP_TRIS, TORSO + ["neck"] + arms + (both("thigh") if origin != "tracksuit" else []),
                          keep=over_belly if origin == "tracksuit" else keep_belly)] + laid
        o = OUTFITS[origin]
        if origin == "backend":
            m = hung(c, "hoodie")
            return [Piece("top", "BodyClothes", "outfit", m["top"], TOP_TRIS, TORSO + ["neck"] + arms, keep=keep_belly),
                    Piece("hood", "BodyClothes", "outfit", m["hood"], 520, on_chest),
                    Piece("strings", "Outfit", "outfit", m["strings"], 160, ["chest", "spine"])]
        if origin == "designer":
            m = hung(c, "jumper")
            return [Piece("top", "BodyClothes", "outfit", m["top"], TOP_TRIS, TORSO + ["neck"] + arms, keep=keep_belly),
                    Piece("band", "BodyClothes", "outfit", m["band"], 700, on_chest, ray=COLLAR_RAY[0], fine=COLLAR_RAY[1])]
        if origin == "sysadmin":
            # under a vest: a shirt of its own colour, its sleeves rolled; the vest is the department's garment
            s = hung(c, "shirt_rolled", tint=tuple(o["shirt"]))
            v = hung(c, "vest", over=s["top"])
            return [Piece("shirt", "Outfit", "outfit", s["top"], 2400, TORSO + ["neck"] + arms),
                    Piece("collar", "Outfit", "outfit", s["collar"], 800, on_chest, ray=COLLAR_RAY[0], fine=COLLAR_RAY[1]),
                    Piece("vest", "BodyClothes", "outfit", v["top"], 2800, TORSO + both("shoulder"), keep=keep_belly)]
        m = hung(c, "shirt")
        return [Piece("top", "BodyClothes", "outfit", m["top"], TOP_TRIS, TORSO + ["neck"] + arms, keep=keep_belly),
                Piece("collar", "BodyClothes", "outfit", m["collar"], 800, on_chest, ray=COLLAR_RAY[0], fine=COLLAR_RAY[1]),
                Piece("lanyard", "AccentBand", "outfit", m["lanyard"], 260, on_chest),
                Piece("badge", "Outfit", "outfit", m["badge"], 120, ["chest", "spine"])]
    return make


def probe(fn, o, d, reach=0.25, step=0.001):
    """Where a ray from o (outside) along d first meets the surface of a field fn (the body's space)."""
    o, d = np.asarray(o, float), np.asarray(d, float) / np.linalg.norm(d)
    t = np.arange(0.0, reach, step)
    v = fn(o + t[:, None] * d)
    i = int(np.argmax(v < 0))
    assert v[i] < 0 and i > 0, ("probe missed", o, d)
    lo, hi = t[i - 1], t[i]
    for _ in range(24):
        m = 0.5 * (lo + hi)
        lo, hi = (m, hi) if fn((o + m * d)[None])[0] > 0 else (lo, m)
    return o + hi * d


def fit(name, obj, field, rests=None, deep=0.0012, touch=0.0008, where=None):
    """The gate of a thing worn on the head (a head's shape changes; a number of the old one sinks a band into the skin
    or holds glasses off the nose): none of it deeper than `deep` in the field it lies on, and where it rests (the
    points `rests` picks) it touches that field. Fails the build otherwise."""
    pts = sdf.points_of(obj)
    v = field(pts)
    if where is not None:                           # (only these points lie on this field: a cushion round an ear is not in it)
        v = np.where(where(pts), v, 1.0)
    sunk = -float(v.min())
    gap = float(np.abs(v[rests(pts)]).min()) if rests is not None else 0.0
    print(f"FIT {name}: deepest {sunk * 1000:.1f} mm in at {((pts[int(np.argmin(v))] - HEAD_C) / HEAD_S).round(4)} (the head's space), resting gap {gap * 1000:.1f} mm")
    assert sunk <= deep, f"{name} goes {sunk * 1000:.1f} mm into what it lies on"
    assert gap <= touch, f"{name} hangs {gap * 1000:.1f} mm off what it rests on"


def lift_out(field, q, gap):
    """A point pushed out along the surface's normal until it is `gap` off the surface of `field` (over an ear's top,
    not sideways through it; onto a nose's side whatever the nose)."""
    for _ in range(80):
        v = field(q[None])[0]
        if v >= gap:
            break
        g = np.array([field((q + e)[None])[0] - field((q - e)[None])[0] for e in np.eye(3) * 0.0002])
        q = q + min(0.0004, gap - v + 0.00005) * g / (np.linalg.norm(g) + 1e-12)
    return q


def ride(field, path, gap, step=0.002):
    """A rod's path laid every `step` and pushed out until all of it — the halfway points too — is `gap` off the
    surface: it rides over whatever the head has there (an ear's root and rim, a bulge of the skull), never through."""
    dense = [path[0]]
    for p0, p1 in zip(path, path[1:]):
        n = max(1, int(np.ceil(np.linalg.norm(p1 - p0) / step)))
        dense += [p0 + (p1 - p0) * (k / n) for k in range(1, n + 1)]
    dense = [lift_out(field, q, gap) for q in dense]
    for _ in range(6):
        mids = [(k, 0.5 * (a + b)) for k, (a, b) in enumerate(zip(dense, dense[1:])) if field((0.5 * (a + b))[None])[0] < gap - 0.0001]
        for k, m in reversed(mids):
            dense.insert(k + 1, lift_out(field, m, gap))
        if not mids:
            break
    return dense


def skull_of(c):
    """The wearer's head without the ears (what the cushions of headphones and the temples of glasses press against)."""
    return lambda p: face.head(face.skew(H(p), c.f), c.f, straight=True) * HEAD_S


def ear_of(c, s):
    """Where an ear is on the body (s: +1 the left, -1 the right)."""
    return HEAD_C + face.EAR_AT * np.array((s * c.f.skull_w, 1, 1)) * HEAD_S


def outer_of(c):
    """The head's outside: the skin or the hair over it, whichever is further out."""
    return lambda p: np.minimum(c.head_f(p), c.hair_f(p))


PHONES = (0.036, 0.047, 0.041)     # a cup's half breadth and half height, and the mean radius its oval measures by


def _cup_local(p, s, x0, ear):
    """A headphone cup's own coordinates: u out from the head, the oval's normalised radius r, v forward-back, w up."""
    u = s * (p[..., 0] - x0)
    v, w = p[..., 1] - ear[1], p[..., 2] - ear[2]
    return u, np.hypot(v / PHONES[0], w / PHONES[1]), v, w


def item_headphones(c, worn):
    # big over-ear headphones: the cushions round the ears pressed to the head, the cups on a yoke, sliders up to a
    # padded band lying on the hair over the crown — every part found on this person's own head
    skull, outer = skull_of(c), outer_of(c)
    side = lambda p: np.minimum(skull(p), c.hair_f(p))
    cups = []
    for s in (1, -1):
        ear = ear_of(c, s)
        # the cushion's ring comes in until it touches the head anywhere round it, and presses a millimetre further
        ring = [(0.74 * PHONES[0] * np.cos(a), 0.74 * PHONES[1] * np.sin(a)) for a in np.linspace(0, 2 * np.pi, 24, endpoint=False)]
        far = max(abs(probe(side, ear + (s * 0.15, dy, dz), (-s, 0, 0))[0]) for dy, dz in ring)
        x0 = s * (far - 0.0008)
        top = ear + (0, 0, 0.105)
        xb = probe(outer, (s * 0.16, top[1], top[2]), (-s, 0, 0))[0]
        cups.append((s, x0, ear, np.array((xb + s * 0.0075, top[1], top[2]))))
    yb, zt = cups[0][2][1], cups[0][2][2] + 0.095
    k = PHONES[2]

    def phones_f(p):
        depth = outer(p)
        # the band's padding on the hair (pressing it half a millimetre), the spring steel band on the padding
        band = smax(smax(np.abs(depth - 0.0078) - 0.0030, np.abs(p[..., 1] - yb) - 0.0150, 0.002), zt - p[..., 2], 0.004)
        pad = smax(smax(np.abs(depth - 0.0025) - 0.0030, np.abs(p[..., 1] - yb) - 0.0120, 0.002), zt + 0.012 - p[..., 2], 0.006)
        d = smin(band, pad, 0.003)
        for s, x0, ear, end in cups:
            u, r, v, w = _cup_local(p, s, x0, ear)
            uvw = np.stack((u, v, w), -1)
            cushion = np.hypot((r - 0.74) * k, u - 0.0105) - 0.0108                       # a ring of leather round the ear
            qx, qy = (r - 1.0) * k + 0.006, np.abs(u - 0.029) - 0.0065
            cup = np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - 0.006
            cup = smax(cup, -(np.hypot((r - 0.80) * k, u - 0.0415) - 0.0017), 0.001)      # a groove round its face
            cup = smin(cup, ell(uvw, (0.0405, 0, 0), (0.0035, 0.013, 0.013)), 0.002)     # the badge
            yoke = smax(np.hypot((r - 1.13) * k, u - 0.026) - 0.0036, -(w + 0.004), 0.002)  # a fork round the cup
            hinge = np.minimum(ell(uvw, (0.026, 1.13 * PHONES[0], 0), (0.006, 0.004, 0.006)),
                               ell(uvw, (0.026, -1.13 * PHONES[0], 0), (0.006, 0.004, 0.006)))
            stem = np.array((x0 + s * 0.026, ear[1], ear[2] + 1.13 * PHONES[1] - 0.002))
            slider = cone(p, stem, end, 0.0042, 0.0038)
            slider = smin(slider, cone(p, stem, stem + (0, 0, 0.014), 0.0060), 0.003)    # the slider's collar
            d = np.minimum(d, smin(smin(smin(cushion, cup, 0.002), smin(yoke, hinge, 0.002), 0.002), slider, 0.004))
        return d
    ph = sculpt("headphones", phones_f, (-0.145, -0.07, 1.57), (0.145, 0.09, 1.88), 0.0012)
    pp = sdf.points_of(ph)
    col, gloss = np.ones((len(pp), 3)), np.full(len(pp), 0.35)
    for s, x0, ear, end in cups:
        u, r, v, w = _cup_local(pp, s, x0, ear)
        mine = (s * pp[:, 0] > 0) & (pp[:, 2] < ear[2] + 0.06)
        leather = mine & (u < 0.022) & (r < 1.05)
        metal = mine & (r > 1.06)
        badge = mine & (u > 0.039) & (r < 0.40)
        col[leather], gloss[leather] = 0.45, 0.25
        col[metal], gloss[metal] = 2.2, 0.75
        col[badge], gloss[badge] = 3.0, 0.6
    padded = (outer(pp) < 0.0074) & (pp[:, 2] > zt)
    col[padded], gloss[padded] = 0.45, 0.25
    build.paint(ph, col, gloss)
    fit("headphones' band", ph, outer, lambda q: q[:, 2] > zt + 0.03, where=lambda q: q[:, 2] > zt)
    fit("headphones' cushions", ph, side, lambda q: (q[:, 2] < cups[0][2][2] + 0.04) & (np.abs(q[:, 1] - yb) < 0.03), deep=0.0025,   # (soft, on the hair)
        where=lambda q: q[:, 2] < zt)
    return [Piece("headphones", "EyeDetails", "outfit", ph, 1400, ["head"])]


STRAP_DOWN = 0.035               # how far up from the band a head torch's strap comes down to the skull, metres


def item_torch(c, worn):
    # a head torch: an elastic band round the head over the forehead's skin and the hair, a strap over the crown, the
    # lamp on a plate at the forehead, a buckle at the back
    outer = outer_of(c)
    zf, zb = HEAD_C[2] + 0.062 * HEAD_S, HEAD_C[2] + 0.028 * HEAD_S
    zp = lambda y: zf + (zb - zf) * np.clip((y + 0.10) / 0.20, 0, 1)            # the band's line: low at the back
    F = probe(outer, (0, -0.25, zp(-0.10)), (0, 1, 0))
    F = probe(outer, (0, -0.25, zp(F[1])), (0, 1, 0))
    Bk = probe(outer, (0, 0.25, zp(0.10)), (0, -1, 0))
    L = F + np.array((0, -0.0215, -0.001))                                       # the lamp's centre

    def torch_f(p):
        depth = outer(p)
        band = smax(np.abs(depth - 0.0040) - 0.0021, np.abs(p[..., 2] - zp(p[..., 1])) - 0.0115, 0.002)
        over = _step(p[..., 2] - zp(p[..., 1]), 0.0, STRAP_DOWN)
        tight = depth * (1 - over) + (c.head_f(p) - 0.002) * over           # (drawn tight to the skull, thick hair falls over it: on top of the thickest it hung 2 cm over a shaved head)
        strap = smax(smax(np.abs(tight - 0.0032) - 0.0017, np.abs(p[..., 1] - 0.004) - 0.0095, 0.002), zp(p[..., 1]) - p[..., 2], 0.003)
        plate = smax(np.abs(depth - 0.0055) - 0.0035, sdf.box(p, F, (0.024, 0.03, 0.0105), 0.003), 0.001)   # (a layer on the forehead, the band's height: taller, it showed under the band)
        lamp = sdf.box(p, L, (0.021, 0.0125, 0.0155), 0.0055)
        lamp = smax(lamp, -sdf.box(p, L + (0, 0.0, 0.0155), (0.012, 0.009, 0.0016), 0.001), 0.001)   # a slot along its top
        lens = cone(p, L + (0, -0.010, 0), L + (0, -0.0155, 0), 0.0115, 0.0110)
        lens = smax(lens, -ell(p, L + (0, -0.0175, 0), (0.0085, 0.003, 0.0085)), 0.001)           # dished in its bezel
        knob = cone(p, L + (0.021, 0, 0.004), L + (0.026, 0, 0.004), 0.0045)                        # the tilt knob
        button = cone(p, L + (0, 0.002, 0.0145), L + (0, 0.002, 0.0185), 0.0040)
        buckle = smax(np.abs(depth - 0.0055) - 0.0030, sdf.box(p, Bk, (0.016, 0.03, 0.0110), 0.002), 0.001)   # (a layer on the back of the head)
        d = smin(band, strap, 0.004)
        d = smin(d, smin(plate, lamp, 0.002), 0.003)
        return np.minimum(np.minimum(smin(d, buckle, 0.002), lens), np.minimum(knob, button))
    tc = sculpt("torch", torch_f, (-0.12, -0.17, 1.66), (0.12, 0.15, 1.88), 0.0011)
    tp = sdf.points_of(tc)
    lens = (tp[:, 1] < L[1] - 0.0095) & (np.hypot(tp[:, 0] - L[0], tp[:, 2] - L[2]) < 0.0105)
    lampbox = (tp[:, 1] < F[1] - 0.0095) & (np.abs(tp[:, 0]) < 0.030)          # (the lamp alone: its plate is a fitting)
    fittings = ((tp[:, 1] < F[1] + 0.002) & (np.abs(tp[:, 0]) < 0.026)) | (np.linalg.norm(tp - Bk, axis=1) < 0.022)
    col = np.where(lens[:, None], (0.85, 0.88, 0.8), np.where(lampbox[:, None], (0.75, 0.42, 0.05),
                   np.where(fittings[:, None], (0.12, 0.12, 0.13), (0.06, 0.06, 0.065))))
    build.paint(tc, col, np.where(lens, 0.85, np.where(lampbox, 0.5, np.where(fittings, 0.45, 0.2))))
    low = lambda q: q[:, 2] - zp(q[:, 1]) < 0.012
    fit("head torch", tc, outer, lambda q: (np.abs(q[:, 2] - zp(q[:, 1])) < 0.008) & (np.abs(q[:, 0]) > 0.04), where=low)
    fit("head torch's strap", tc, c.head_f, lambda q: q[:, 2] > zp(q[:, 1]) + STRAP_DOWN, touch=0.0040)
    return [Piece("torch", "Outfit", "outfit", tc, 900, ["head"])]


BERET_IN = 0.0025   # how far out from the skin a beret's inside lies (the hair under it pressed flat)


def item_beret(c, worn):
    inner = lambda p: c.head_f(p) - BERET_IN

    def beret_f(p):
        return smax(beret_solid(p, c), -inner(p), 0.003)                  # hollow where the head is (the hair under it is cut away: item_hair)
    br = sculpt("beret", beret_f, (-0.14, -0.14, 1.66), (0.16, 0.16, 1.88), 0.0016)
    build.paint(br, np.array((0.32, 0.035, 0.05)) * (0.9 + 0.2 * build.noise(sdf.points_of(br), 400)[:, None]), 0.12)
    fit("beret", br, inner, lambda q: np.ones(len(q), bool))
    return [Piece("beret", "Outfit", "outfit", br, 900, ["head"])]


def _hat_line(front, back):
    """A hat's lower edge as a height of the head's frame: `front` over the forehead, `back` at the nape (in between it
    runs straight past the ears). Returns metres under that edge (positive below it)."""
    def below(p):
        q = H(p)
        z = front + (back - front) * np.clip((q[..., 1] + 0.10) / 0.20, 0.0, 1.0)
        return -(q[..., 2] - z) * HEAD_S
    return below


BEANIE_BELOW = _hat_line(0.054, 0.014)      # down to two fingers over the brows, just over the tops of the ears, low at the nape
CAP_BELOW = _hat_line(0.064, 0.030)         # a cap sits higher: at the hairline in front, over the occiput at the back


def beanie_solid(p, c):
    """A knitted beanie as a solid: the knit hugging the head 5 mm out above its edge, a folded cuff twice as thick round
    the bottom, and a little slack gathered at the back of the crown (a pot hugging the skull read as a swim cap)."""
    q = H(p)
    inner = skull_of(c)(p) - BERET_IN                                                 # (over the skull: wrapped round the ears' tops it bulged there)
    above = -BEANIE_BELOW(p)
    knit = smax(inner - 0.0055, -above, 0.002)
    cuff = smax(smax(inner - 0.0098, -above, 0.002), above - 0.036, 0.003)
    slack = smax(ell(q, (0.0, 0.030, 0.104), (0.068, 0.068, 0.040)) * HEAD_S, -above - 0.03, 0.01)   # (round: wide, it was a pot)
    return smin(smin(knit, cuff, 0.003), slack, 0.018)


def item_beanie(c, worn):
    inner = lambda p: c.head_f(p) - BERET_IN
    bn = sculpt("beanie", lambda p: smax(beanie_solid(p, c), -inner(p), 0.003), (-0.14, -0.15, 1.64), (0.14, 0.16, 1.86), 0.0015)
    pts = sdf.points_of(bn)
    q = H(pts)
    rib = 0.5 + 0.5 * np.cos(np.arctan2(q[:, 0], q[:, 1]) * 64)                       # the knit's ribs, round the head
    cuff = -BEANIE_BELOW(pts) < 0.036
    shade = (0.82 + 0.18 * rib) * np.where(cuff, 0.92, 1.0) * (0.94 + 0.12 * build.noise(pts, 300))
    build.paint(bn, np.array((0.17, 0.18, 0.17)) * shade[:, None], 0.08)
    fit("beanie", bn, inner, lambda q: -BEANIE_BELOW(q) > 0.04)
    return [Piece("beanie", "Outfit", "outfit", bn, 1000, ["head"])]


def _visor(c):
    """Where a cap's visor starts (the forehead at the band's height, the body's space) and its frame."""
    z = HEAD_C[2] + 0.068 * HEAD_S
    return probe(c.head_f, (0, -0.25, z), (0, 1, 0))


def cap_solid(p, c):
    """A baseball cap as a solid: six-panel crown 4 mm out over the head above its edge, a firmer band round the bottom,
    a curved visor out of the front (tipped down 12°, bent down at its sides), a button on top."""
    inner = c.head_f(p) - BERET_IN
    above = -CAP_BELOW(p)
    crown = smax(inner - 0.0040, -above, 0.0015)
    band = smax(smax(inner - 0.0056, -above, 0.0015), above - 0.011, 0.002)
    d = smin(crown, band, 0.002)
    F = _visor(c)
    v = (np.asarray(p, float) - F) @ sdf.rot_x(0.21)                                  # x across, y back (−: out in front), z up
    u = -v[..., 1]                                                                    # out in front of the forehead
    w = v[..., 2] + 0.0008 + 2.6 * v[..., 0] ** 2                                     # the bill bent down to its sides
    rim = np.hypot(v[..., 0] / 0.094, np.maximum(u + 0.012, 0.0) / 0.074) - 1.0
    visor = smax(smax(rim * 0.07, np.abs(w) - 0.0023, 0.001), -(u + 0.012), 0.002)
    d = smin(d, visor, 0.003)
    top = probe(c.head_f, (0, 0.01, 2.0), (0, 0, -1))
    return np.minimum(d, cone(p, top + (0, 0, 0.0035), top + (0, 0, 0.0085), 0.0058, 0.0050))


def item_cap(c, worn):
    inner = lambda p: c.head_f(p) - BERET_IN
    cp = sculpt("cap", lambda p: smax(cap_solid(p, c), -inner(p), 0.003), (-0.14, -0.23, 1.66), (0.14, 0.15, 1.88), 0.0013)
    pts = sdf.points_of(cp)
    q = H(pts)
    F = _visor(c)
    a = np.arctan2(q[:, 0], q[:, 1])
    seam = np.abs(((a / (np.pi / 3.0)) % 1.0) - 0.5) > 0.488                        # six panels' seams
    visor = pts[:, 1] < F[1] - 0.004
    col = np.array((0.36, 0.34, 0.25)) * (0.9 + 0.2 * build.noise(pts, 250))[:, None]   # faded olive
    col[seam & ~visor] *= 0.6
    col[visor] *= 0.88
    build.paint(cp, col, 0.15)
    fit("cap", cp, inner, lambda q: (-CAP_BELOW(q) > 0.03) & (q[:, 1] > F[1] + 0.01))
    return [Piece("cap", "Outfit", "outfit", cp, 1100, ["head"])]


def item_glasses(c, worn):
    # round glasses standing in front of the eyes, clear of the brows, the cheeks and the nose's sides, the bridge
    # over the nose, pads on its sides, the temples along the head over the ears and hooked behind them
    f, skull = c.f, skull_of(c)
    R, T, tilt = 0.0200 * HEAD_S, 0.0017 * HEAD_S, math.radians(10)          # (tilted: the rims' tops forward, as glasses sit)
    eyes = {s: HEAD_C + face.eye_at(f, s) * HEAD_S for s in (1, -1)}
    # the rims a little wide of the eyes' middles (round on the eyes, their inner edges stood over the nose's back and
    # held the glasses two centimetres off the face), a little below them (under the brows), 11 mm before the eyes
    C = {s: e + np.array((s * 0.003, 0, -0.002)) for s, e in eyes.items()}
    rim_at = lambda s, a, y: C[s] + np.array((s * R * np.cos(a), y - C[s][1] - R * np.sin(a) * np.sin(tilt), R * np.sin(a) * np.cos(tilt)))
    # the frame comes back towards the face until something of it touches: the rims stop short of the brows, the cheeks
    # and the nose's sides; the bridge comes down onto the nose's back behind the rims (a keyhole bridge) wherever the
    # rims stopped; the pads lie on the nose's sides; the temples run along the skull and lie on the tops of the ears
    yr = min(eyes[s][1] - face.EYE_R * HEAD_S - 0.009 for s in (1, -1))
    for s in C:
        for a in np.linspace(0, 2 * np.pi, 24, endpoint=False):
            o = rim_at(s, a, yr) + np.array((s * T * np.cos(a), -0.25, T * np.sin(a)))
            yr = min(yr, probe(c.head_f, o, (0, 1, 0), reach=0.45)[1] - 0.0008 + R * np.sin(a) * np.sin(tilt))
    C = {s: np.array((cc[0], yr, cc[2])) for s, cc in C.items()}
    zc = 0.5 * (C[1][2] + C[-1][2])
    nose = probe(c.head_f, (0, -0.25, zc + 0.006), (0, 1, 0))
    mid = lift_out(c.head_f, nose, 0.0015 + 0.0002)                                # (on the nose's back)
    parts, pads = [], []
    for s, cc in C.items():
        inner = rim_at(s, np.radians(150), yr)
        dip = np.array((s * 0.0045, 0.5 * (inner[1] + mid[1]), mid[2] + 0.0015))
        bridge = ride(c.head_f, [inner, dip, mid], 0.0015 + 0.0002)
        parts += [("bridge", a, b) for a, b in zip(bridge, bridge[1:])]
        pad = lift_out(c.head_f, probe(c.head_f, (s * 0.030, nose[1] + 0.007, zc - 0.012), (-s, 0, 0)), 0.0014)   # (pressing 0.2 mm)
        pads.append(pad)
        parts.append(("pad", pad, rim_at(s, np.radians(205), yr)))
        ear = ear_of(c, s)
        hinge = rim_at(s, np.radians(8), yr) + np.array((s * 0.002, 0.002, 0))
        along = lambda y, z: probe(skull, (s * 0.16, y, z), (-s, 0, 0)) + np.array((s * 0.0022, 0, 0))
        root = along(ear[1] - 0.004, ear[2] + 0.030 * HEAD_S)
        ys = np.arange(hinge[1] + 0.010, root[1] - 0.004, 0.008)
        side_pts = [along(y, hinge[2] + (root[2] - hinge[2]) * (y - hinge[1]) / (root[1] - hinge[1])) for y in ys]
        # (straight back from the hinge until the head comes out to it: probed in front of the ears, the face's side
        # drew it in across the lens)
        side_pts = [np.array((s * max(abs(q[0]), abs(hinge[0])), q[1], q[2])) for q in side_pts]
        top = probe(c.head_f, root + (s * 0.0025, 0, 0.05), (0, 0, -1)) + np.array((0, 0, T * 1.1))   # on the ear's top
        # then down the groove between the ear's back and the skull
        # (ending a little behind the ear, not down at its lobe: pushed out of the lobe and the jaw there, the tip stood off
        # the head behind the ear — a black stick out of the hair)
        groove = [along(ear[1] + dy, ear[2] + dz * HEAD_S) for dy, dz in ((0.010, 0.024), (0.017, 0.013), (0.021, 0.004))]
        temple = [hinge] + ride(c.head_f, [hinge] + side_pts + [top] + groove, 0.0015 + 0.0008)[1:]
        parts += [("temple", a, b) for a, b in zip(temple, temple[1:])]
        parts.append(("hinge", hinge + np.array((-s * 0.002, 0, 0)), hinge + np.array((s * 0.002, 0.004, 0))))
        print(f"GLASSES {s:+d}: rims {(nose[1] - yr) * 1000:.1f} mm before the nose's back, ear top {top.round(4)}")

    def glasses_f(p):
        d = None
        for s, cc in C.items():
            dy, dz = p[..., 1] - cc[1], p[..., 2] - cc[2]
            along, off = dz * np.cos(tilt) - dy * np.sin(tilt), dy * np.cos(tilt) + dz * np.sin(tilt)
            rim = np.hypot(np.hypot(p[..., 0] - cc[0], along) - R, off * 0.75) - T
            d = rim if d is None else np.minimum(d, rim)
        for kind, a, b in parts:
            r = {"bridge": 0.0015, "pad": 0.0011, "temple": 0.0015, "hinge": 0.0022}[kind]
            d = smin(d, cone(p, a, b, r), 0.0015)
            if kind == "pad":
                d = smin(d, ell(p, a, (0.0016, 0.0045, 0.0060)), 0.001)
        return d
    gl = sculpt("glasses", glasses_f, (-0.11, -0.13, 1.61), (0.11, 0.06, 1.72), 0.0006)
    build.paint(gl, 1.0, 0.7)
    fit("glasses on the nose", gl, c.head_f, lambda q: (np.abs(q[:, 0]) < 0.004) & (q[:, 1] < nose[1] + 0.004))
    fit("glasses' pads", gl, c.head_f, lambda q: np.min([np.linalg.norm(q - pd, axis=1) for pd in pads], axis=0) < 0.004)
    for sd in (1, -1):
        fit("glasses on the ear", gl, c.head_f, lambda q: (sd * q[:, 0] > 0.05) & (q[:, 1] > ear_of(c, sd)[1] - 0.012) & (q[:, 1] < ear_of(c, sd)[1] + 0.004), touch=0.0012)
    return [Piece("glasses", "EyeDetails", "outfit", gl, 700, ["head"], texel=0.6)]


ITEM_MAKERS = {
    **{n: item_top(o) for n, (s, o) in ITEMS.items() if s == "top"},
    **{n: item_bottom(o) for n, (s, o) in ITEMS.items() if s == "bottom"},
    **{n: item_feet(o) for n, (s, o) in ITEMS.items() if s == "feet"},
    **{n: item_hair(n) for n, (s, o) in ITEMS.items() if s == "hair"},
    "beard": item_beard, "stubble": item_stubble, "headphones": item_headphones, "torch": item_torch, "beret": item_beret, "glasses": item_glasses,
    "beanie": item_beanie, "cap": item_cap,
}


def beret_solid(p, c):
    """The designer's beret as a solid (the body's space): its band hugging this head all round, level, at the hairline
    (rolled to one side, it sat crooked), its crown wider than the band slouching back and a little to one side."""
    # (its band at the hairline, the forehead clear: down to the brows it was a pot; the crown wider than the band all
    # round and slouching over it)
    q = (H(p) - np.array((0.0, 0.010, 0.100))) @ sdf.rot_x(-0.11)
    inner = c.head_f(p) - BERET_IN
    cap = smax(inner - 0.0050, -(q[..., 2] + 0.026) * HEAD_S, 0.003)                    # the head let out, above the band's edge
    cap = smin(cap, smax(inner - 0.0068, np.abs(q[..., 2] + 0.023) * HEAD_S - 0.0030, 0.002), 0.002)   # the band's welt
    # (a soft dome running down into the band: a flat disc on a band read as a sailor's cap)
    crown = ell(q, (0.010, 0.016, 0.010), (0.118, 0.122, 0.034)) * HEAD_S
    d = smin(cap, crown, 0.024)
    return smin(d, cone(q, (0.008, 0.014, 0.040), (0.009, 0.014, 0.052), 0.0045, 0.0035) * HEAD_S, 0.004)   # the stalk


# the hats hair goes under (item_hair presses it: "<hair>@<hat>"): the metres under each one's lower edge, and its solid
HATS = {
    "beret": (lambda p: -(((H(p) - np.array((0.0, 0.010, 0.100))) @ sdf.rot_x(-0.11))[..., 2] + 0.026) * HEAD_S, beret_solid),
    "beanie": (BEANIE_BELOW, beanie_solid),
    "cap": (CAP_BELOW, cap_solid),
}


def along_path(p, pts):
    """Distance to a polyline."""
    d = None
    for a, c in zip(pts, pts[1:]):
        x, _ = sdf.seg_dist(p, a, c)
        d = x if d is None else np.minimum(d, x)
    return d


def eyeball(name, c, seg, rings, outside=False):
    """An eyeball. outside: its faces round the true sphere, not inside it (a game's coarse ball: its flat faces cut
    inside the round lids' pocket and the skin showed through)."""
    bm = bmesh.new()
    grow = 1.0 / (math.cos(math.pi / seg) * math.cos(math.pi / (2 * rings))) if outside else 1.0
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=face.EYE_R * HEAD_S * grow)
    bmesh.ops.rotate(bm, cent=Vector(), matrix=sdf_rot_x90(), verts=bm.verts)     # the poles to the front and the back
    bmesh.ops.translate(bm, vec=Vector(c), verts=bm.verts)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    return o


def sdf_rot_x90():
    from mathutils import Matrix
    return Matrix.Rotation(math.pi / 2, 3, "X")


# --------------------------------------------------------------------------- painting

def paint_head(p, person):
    """The skin of the head as a multiplier of the player's skin tone: warm cheeks, nose and ears, the lips, shadows
    round the eyes, lash lines, eyebrows, stubble, freckles."""
    f = person.face
    p = face.skew(p, f)                                             # (painted where the features are on this crooked face)
    q = mx(p)
    n = len(p)
    rgb = np.ones((n, 3)) * (0.965 + 0.035 * build.noise(p, 900)[:, None])
    near = lambda c, w: np.exp(-(np.linalg.norm(q - np.array(c), axis=1) / w) ** 2)
    # a living face is not one colour (one tone all over read as plasticine): the cheeks, the nose, the ears and the chin
    # redder (blood under thin skin), the forehead a little yellower, round the eyes a little darker
    red = np.clip(1.0 * near((0.042, -0.072, -0.022), 0.026) + 0.9 * near((0, -0.117, -0.031), 0.014) + 0.5 * near((0.012, -0.104, -0.036), 0.010)
                  + 1.0 * near((0.080, 0.014, -0.004), 0.024) + 0.5 * near((0, -0.094, -0.096), 0.018), 0, 1)
    rgb *= 1 - red[:, None] * np.array([0.00, 0.13, 0.13])
    brow_band = near((0.0, -0.090, 0.060), 0.040)
    rgb *= 1 - brow_band[:, None] * np.array([0.0, 0.01, 0.05])
    lip, line = lip_of(p, q, f)
    k = person.lip_colour
    # (only a little redder than the skin, with a clear upper border: a dark pink-brown smear read as a bruise)
    rgb *= 1 - lip[:, None] * np.array([0.03 + 0.04 * k, 0.12 + 0.12 * k, 0.10 + 0.10 * k])
    rgb *= 1 - line[:, None] * np.array([0.42, 0.48, 0.46])                              # the lips' parting (at 0.22–0.26 the mouth read sealed: one beige swelling)
    e = face.eye_centre(f)
    socket = near((e[0], e[1] - 0.012, e[2] - 0.004), 0.021)
    rgb *= 1 - socket[:, None] * (0.12 + person.eye_shadow) * np.array([0.34, 0.40, 0.34])
    rgb *= 1 - near((e[0], e[1] - 0.010, e[2] + 0.002), 0.017)[:, None] * np.array([0.04, 0.08, 0.06])   # the lids a shade darker and warmer
    # the lash line: a dark rim just outside the almond, on the lids only (the almond is flat: measured by depth too, it
    # drew its outline again wherever the brow stood as far forward as the lids)
    slit = face._slit(q, f, flat=True)
    lids = (p[:, 1] < e[1] - 0.004) & (np.abs(q[:, 2] - e[2]) < 0.011) & (np.abs(q[:, 0] - e[0]) < 0.021) & (p[:, 1] > e[1] - 0.022)
    lash = np.clip(1 - np.abs(slit - 0.0008) / 0.0016, 0, 1) ** 0.6 * np.where(q[:, 2] > e[2] - 0.0017, 1.0 if f.female else 0.8, 0.35) * lids
    rgb *= 1 - lash[:, None]
    # the pockets in the corners of the almond: the pink caruncle at the inner one, a darker pink at the outer
    pocket = (slit < 0.0004) * (p[:, 1] > e[1] - 0.0080) * (p[:, 1] < e[1] + 0.010) * np.clip(      # (… in the eye, not through the head to its back)
        (np.abs(q[:, 0] - e[0]) - 0.0085) / 0.002, 0, 1)
    rgb *= 1 - pocket[:, None] * np.where(q[:, 0] < e[0], 1.0, 0.6)[:, None] * np.array([0.02, 0.15, 0.13])   # (half as pink: the eyes looked red)
    # eyebrows: an arc of hair on the brow ridge, thicker towards the nose
    brow = brow_of(p, q, f, person) if person.brow_thick > 0 else np.zeros(n)
    dark = np.array(person.brow_colour or person.hair_colour) * 0.55
    rgb = rgb * (1 - brow[:, None]) + np.clip(dark / np.array((0.8, 0.6, 0.5)), 0, 1)[None, :] * brow[:, None] * 0.32
    if person.stubble or person.beard:
        # the shadow of shaved hair (or of the beard's thin edge): where a beard would grow, fading out past its outline
        zone = np.maximum(face.beard_zone(q, f), face.moustache_zone(q, f))
        amount = np.clip((zone + 0.010) / 0.012, 0, 1) * (1 - lip) * (0.6 + 0.4 * build.speckle(p, 2200, 0.55))
        rgb *= 1 - amount[:, None] * max(person.stubble, 0.5 if person.beard else 0.0) * np.array([0.42, 0.38, 0.33])
    if person.freckles:
        zone = np.clip(near((0.030, -0.075, -0.018), 0.030) + near((0, -0.105, -0.015), 0.018), 0, 1)
        rgb *= 1 - (zone * build.speckle(p, 1500, 0.16, 3) * person.freckles)[:, None] * np.array([0.10, 0.22, 0.30])
    gloss = 0.36 + 0.16 * near((0, -0.105, -0.020), 0.03) + 0.10 * near((0, -0.085, 0.05), 0.04) + 0.12 * lip
    return rgb, gloss


def lip_of(p, q, f):
    """The lips' red (0 … 1) and their parting line: the vermilion's upper border clear (fading over 0.7 mm), the lower
    one softer, the red ending short of the corners; the line soft, over the middle of the mouth, a little darker at the
    corners' tuck (p: the straight head's space, q: mirrored)."""
    up, lo = face.lips(q, f, apart=True)
    d = np.minimum(up, lo)
    mz = face.mouth_z(f)
    t = np.clip(q[:, 0] / (0.0228 * f.mouth_w), 0, 1.3)
    z_line = mz - 0.0002 + (f.smile - 0.0003) * t * t                                   # (the mouth's line, as _mouth_path lays it)
    front = p[:, 1] < -0.070
    # (the skin lies up to 1.5 mm over the lower lip's own volume where the lips' blend swells it — face.head)
    lip = np.maximum(np.clip(1 - (up - 0.0004) / 0.0007, 0, 1) * (q[:, 2] > z_line - 0.001),
                     np.clip(1 - (lo - 0.0013) / 0.0012, 0, 1) * (q[:, 2] < z_line + 0.001))
    # (… and the lips' inner roll either side of the line, where the blend fills in between them: by the distance alone
    # a band of bare skin could run between the red and the line)
    roll = 0.0030 * np.sqrt(np.clip(1 - (q[:, 0] / (0.0290 * f.mouth_w)) ** 2, 0, 1))
    lip = np.maximum(lip, np.clip((roll - np.abs(q[:, 2] - z_line)) / 0.0010, 0, 1)) * front
    lip *= np.clip((0.0290 * f.mouth_w - q[:, 0]) / 0.005, 0, 1) ** 0.6
    line = np.exp(-((q[:, 2] - z_line) / 0.0009) ** 2) * np.clip((0.0275 * f.mouth_w - q[:, 0]) / 0.004, 0, 1) * front
    line *= np.clip((0.0025 - d) / 0.0010, 0, 1)                                          # (in the lips' valley, not on the cheek)
    return lip, line


def brow_line(q, f, person):
    """A brow's frame at points (q: the mirrored straight head): t — 0 at its head by the nose … 1 at its tail, the
    height of its middle line there, its half-height and the line's slope (metres up per metre out)."""
    t = np.clip((q[:, 0] - 0.008) / (0.040 * person.brow_len), 0, 1)
    female = bool(person.face.female)
    # the arc: rising from the head to the peak (above the iris' outer edge), easing down to the tail — but the tail no
    # lower than the head. (Drooping 3.5 mm by t² and with a falling slant, the tail sat under the head on every man:
    # every face looked worried, sad; a straight brow is still a little arched, as brows are.)
    peak = np.clip(person.brow_peak, 0.35, 0.75) + 0.10
    up = np.clip(t / peak, 0, 1)
    down = np.clip((t - peak) / (1.0 - peak + 1e-6), 0, 1)
    bump = up * up * (3 - 2 * up) - 0.55 * down * down
    rise = (0.0026 + 0.0028 * person.brow_arch) * (1.0 + (0.25 if female else 0.0))
    slant = max(person.brow_slant, -0.0004)
    arc = 0.0248 + f.eye_z + rise * bump + slant * t + (0.0012 if female else 0.0)
    span = 0.040 * person.brow_len
    slope = (rise * (6 * up * (1 - up) / peak - 1.1 * down / (1.0 - peak + 1e-6)) + slant) / span
    # thick at its head, thinning to a fine tail (a third of the head's height), a woman's slighter
    half = (0.0060 - 0.0040 * t ** 1.2) * person.brow_thick * (0.78 if female else 1.0)
    return t, arc, half, slope


def brow_of(p, q, f, person):
    """How much brow a point of the head has (0 … 1): an arc of hair on the brow ridge, thicker towards the nose, by the
    person's brow (its arch, peak, slant, length, thickness) on this face (p: the straight head's space, q: mirrored)."""
    t, arc, half, _ = brow_line(q, f, person)
    female = bool(person.face.female)
    # (a soft mass, denser at the lower edge and at the head of the brow, thinning out along its tail)
    hairs = (0.82 + 0.18 * build.noise(p, 260, 5)) * (1.0 - 0.35 * t * t)
    edge = (q[:, 2] - arc) / np.maximum(half, 1e-6)
    brow = np.clip(1.25 * (1 - np.abs(edge) ** 1.6) * (1.0 - 0.15 * np.clip(edge, 0, 1)), 0, 1) * hairs
    brow *= np.clip((q[:, 0] - 0.006) / 0.004, 0, 1) * np.clip((0.011 + 0.040 * person.brow_len - q[:, 0]) / 0.006, 0, 1) * (p[:, 1] < -0.06)
    return brow * (0.80 if not female else 1.0)                    # (a man's broad brow at full strength was a dark patch)


BROWS = ["backend", "qa", "sysadmin", "designer"]     # the editor's four brows: these people's (HumanLookRules.BrowStyles)
BROW_HAIR = (0.0048, 0.0019, 2)       # a brow hair card: length, width, segments (5.5 × 2.4 mm in a thin layer of 900 stood off the skin: a caterpillar)
BROW_COVER = 6.0                      # cards over a spot at the brow's head (thinning to a third of it at the tail)


def brow_pieces(c, head):
    """The four brows (BROWS' people's shapes on this face) as hair: many fine short cards lying flat on the skin where
    the brow grows, denser and wider at its head, sparse and fine at its tail, the edge feathered (roots thinning out
    past the brow's outline, not a hard rim of cards). The hairs grow as a brow's do: up and out at its head, out along
    the arc in its body — the lower row a little up, the upper a little down, closing on the middle line (a flat,
    combed brow) — and out and down at the tail. Parts Brows0 … Brows3: the game shows the look's one, tinted the
    brow's colour."""
    f = c.f
    out = []
    length, width, segs = BROW_HAIR
    for k, who in enumerate(BROWS):
        person = face.PEOPLE[who]
        rng = np.random.default_rng(77 + k)

        def frame(p, person=person):
            q = face.skew(H(p), f)
            return q, mx(q)

        def density(p, person=person):
            q, m = frame(p)
            t, _, _, _ = brow_line(m, f, person)
            return np.clip(brow_of(q, m, f, person) / 0.75, 0, 1) ** 0.8 * (1.0 - 0.62 * t)

        keep = lambda p, nrm: density(p) > 0.02
        _, _, area = cards.roots_on(head, keep, 1, rng)
        count = int(min(420, BROW_COVER * area / (width * length * 0.8)))      # (~1700 triangles a brow: four of them ride in the base)
        cand, _, _ = cards.roots_on(head, keep, max(count * 3, 3), rng)
        # (feathered: kept by the brow's density — no rim of cards at its outline, thinning towards the tail)
        roots = cand[rng.random(len(cand)) < density(cand)][:count]
        if len(roots) < 1:
            roots = cand[:1]

        def inside(p, person=person):                              # (a hair ends a little past where the brow does)
            q, m = frame(p)
            return brow_of(q, m, f, person) - 0.05

        on_skin = lambda p: c.head_f(p) - 0.0005      # (half a millimetre over the skin: lying on it, the face sliders do not bury them)

        def flow(p, person=person):
            q, m = frame(p)
            t, arc, half, slope = brow_line(m, f, person)
            side = np.sign(H(p)[..., 0])
            edge = np.clip((m[:, 2] - arc) / np.maximum(half, 1e-6), -1.5, 1.5)
            head_ = np.clip(1.0 - t / 0.18, 0, 1)                   # its head: the hairs stand up and out
            vert = slope - 0.35 * edge - 0.25 * t * t                 # along the arc, closing on its middle line, down at the tail
            vert = vert * (1 - head_) + 1.6 * head_
            return np.stack([side, np.zeros_like(t), vert], -1)

        spine, normals, n, widths = cards.grow(on_skin, lambda p: np.ones(len(p)), roots, flow, length, segs, width, 0.0, rng,
                                               stop=-1.0, jitter=0.18, layer=np.zeros(len(roots)), cut=inside)
        # finer and shorter towards the tail
        q, m = frame(roots)
        t, _, _, _ = brow_line(m, f, person)
        widths = widths * (1.0 - 0.45 * t)
        obj = cards.mesh(f"brows{k}", spine, normals, n, widths, rng, lift=0.0001, tip_lift=0.0002, taper=0.5, min_points=2, flyaways=0.0, round=0.0,
                         root=0.5, root_over=0.25, cols=rng.choice(cards.KINDS["brow"], len(roots)),   # (the fine column was a faint smudge in the game: cut by alpha in the mips)
                         shade=lambda x: cards.smooth_normal(c.head_f, x, 0.004))
        p = Piece(obj.name, f"Brows{k}", "outfit", obj, 0, ["head"])
        p.lo, p.own_uv = obj, True
        print(f"BROWS {who}: {len(roots)} hairs, {len(obj.data.polygons)} triangles")
        out.append(p)
    return out


def paint_head_masks(p, person):
    """The skin's paint that the game lays over the one model's skin per player (the Stealth/Skin shader): three RGB
    masks — 1: stubble (unused: stubble is cards), freckles, lips; 2: the shadow round the eyes; 3: blue — the iris (on
    the eyes, iris_mask). No hair is painted on the skin — brows, stubble and the scalp are cards (the user's rule): the
    other channels stay black."""
    f = person.face
    p = face.skew(p, f)
    q = mx(p)
    near = lambda c, w: np.exp(-(np.linalg.norm(q - np.array(c), axis=1) / w) ** 2)
    lip, _ = lip_of(p, q, f)
    zone = np.maximum(face.beard_zone(q, f), face.moustache_zone(q, f))
    stubble = np.clip((zone + 0.010) / 0.012, 0, 1) * (1 - lip) * (0.6 + 0.4 * build.speckle(p, 2200, 0.55))
    freckles = np.clip(near((0.030, -0.075, -0.018), 0.030) + near((0, -0.105, -0.015), 0.018), 0, 1) * build.speckle(p, 1500, 0.16, 3)
    e = face.eye_centre(f)
    shadow = near((e[0], e[1] - 0.012, e[2] - 0.004), 0.021)
    none = np.zeros(len(p))
    return (np.stack([stubble, freckles, lip], 1), np.stack([shadow, none, none], 1), np.stack([none, none, none], 1))


IRIS_R, PUPIL_R = 0.0050, 0.0023


def iris_mask(p):
    """Where an eyeball's iris is (the game tints it the player's eye colour: Stealth/Skin, Paint3 blue)."""
    r = np.hypot(p[:, 0], p[:, 2])
    return np.clip((IRIS_R + 0.0002 - r) / 0.0004, 0, 1) * (p[:, 1] < 0) * np.clip((r - PUPIL_R) / 0.0003, 0, 1)


def paint_eye(p, person):
    """An eyeball looking forward (-y): the iris with its fibres and dark rim, the pupil, a white with red corners."""
    r = np.hypot(p[:, 0], p[:, 2])
    front = p[:, 1] < 0
    a = np.arctan2(p[:, 2], p[:, 0])
    # (a stylised eye reads by its white: an iris a little under the real 11.7 mm — at life size it filled the whole
    # slit —, the pupil 45 % of it: a 2 mm pupil in a big iris made a dark, staring eye)
    iris_r, pupil_r = IRIS_R, PUPIL_R
    # (an off-white, greying to the corners: a pure white ring round the iris was a stare)
    white = np.array((0.84, 0.82, 0.79))[None, :] * (1 - 0.14 * np.clip((r - 0.007) / 0.005, 0, 1))[:, None] * np.array((1.0, 0.96, 0.95))[None, :] ** np.clip((r - 0.007) / 0.004, 0, 1)[:, None]
    fibres = 0.75 + 0.25 * np.sin(a * 36 + 3 * np.sin(a * 7))
    ring = np.clip((r - iris_r * 0.8) / (iris_r * 0.2), 0, 1)
    iris = np.array((0.62, 0.62, 0.62))[None, :] * (fibres * (1.15 - 0.5 * ring) * (0.6 + 0.6 * np.clip((r - pupil_r) / (iris_r - pupil_r), 0, 1)))[:, None]
    rgb = np.where(((r < iris_r) & front)[:, None], iris, white)
    rgb = np.where(((r < pupil_r) & front)[:, None], 0.01, rgb)
    # the upper lid's shadow on the ball (its occlusion is the ball's own — Piece.ao_alone — and the eye does not turn in
    # the head, so the shade is painted): the top of the iris and the white under the lid darker
    rgb = rgb * (1 - 0.38 * np.clip((p[:, 2] - 0.0005) / 0.0045, 0, 1))[:, None]
    return rgb, np.where(front, 0.92, 0.6)


def paint_hair(p, person, shade):
    locks = face._strands(p)
    # the grain follows the locks only a little; lighter and darker locks come and go along their length (a lock-for-lock
    # stripe as dark as a groove read as the segments of a pumpkin from the crown down)
    streak = 0.86 + 0.13 * locks + 0.16 * (build.noise(p, 170, 2) - 0.5) + 0.10 * (build.noise(p * (4, 1, 1), 420) - 0.5)
    rgb = np.array(person.hair_colour)[None, :] * (streak * shade)[:, None]
    return rgb, 0.20 + 0.12 * locks


def paint_beard(p, person):
    """Short dense hairs: the hair's colour a shade darker, mottled finely, a little lighter and thinner where it fades
    into the cheek; matte."""
    q = mx(p)
    inside = np.maximum(face.beard_zone(q, person.face), face.moustache_zone(q, person.face))
    dense = np.clip(inside / 0.010, 0.25, 1.0)
    grain = 0.78 + 0.30 * build.speckle(p, 2600, 0.5, 5) + 0.12 * (build.noise(p, 700) - 0.5)
    rgb = np.array(person.hair_colour)[None, :] * (0.86 * grain * (0.75 + 0.25 * dense))[:, None]
    return rgb, 0.18 + 0.08 * build.noise(p, 900)


def paint_cloth(p, colour, gloss, weave=0.05, wear=None):
    """Cloth of one colour: mottled a little, darker in the weave's direction."""
    k = 1 - weave + 2 * weave * build.noise(p, 260)
    if wear is not None:
        k = k * (1 + wear)
    return np.array(colour)[None, :] * k[:, None], gloss


def paint_trousers(p, normals, colour, style="jeans", hips=1.0):
    """Trousers' cloth: faded on the thighs and the knees, darker along what is sewn (clothes.trousers' own measures:
    the side seams, the fly, the pockets, the yoke, the waistband)."""
    q = mx(p)
    x, y, z = q[:, 0], q[:, 1], q[:, 2]
    band = 1.040 - 0.038
    front = np.clip(-normals[:, 1], 0, 1)
    behind = np.clip(normals[:, 1], 0, 1)
    wear = 0.22 * front * gauss(z - 0.72, 0.16) + 0.14 * front * gauss(z - 0.5, 0.05)
    seam = gauss(np.abs(normals[:, 0]) - 1.0, 0.18) * gauss(y - 0.012, 0.004) * (z < band)
    fly = gauss(x - 0.028, 0.0022) * front * win(z, 0.895, band, 0.006)
    stitch = seam + fly
    if style == "jeans":
        arc = np.hypot(x - 0.172 * hips, z - band) - 0.088
        stitch = stitch + gauss(arc + 0.005, 0.0020) * front * (z < band) * (x < 0.172 * hips)
        stitch = stitch + gauss(z - (band - 0.030 - 0.22 * x), 0.002) * behind * (z > 0.90)
        cx, top_z, half, deep = 0.086 * hips, band - 0.062, 0.062, 0.135
        inside = np.minimum(np.minimum(half - np.abs(x - cx), top_z - z), z - (top_z - deep) - 0.30 * np.abs(x - cx) + 0.018)
        stitch = stitch + gauss(inside - 0.005, 0.0018) * behind
    elif style == "slacks":
        stitch = stitch + 0.6 * gauss((x - 0.105 * hips) - 0.42 * (band - z), 0.002) * front * win(z, band - 0.15, band, 0.006) * (x > 0.06)
    rgb, gloss = paint_cloth(p, colour, 0.14, 0.06, wear)
    rgb = rgb * (1 - 0.35 * np.clip(stitch, 0, 1)[:, None])
    rgb = np.where((z > band)[:, None], rgb * 0.86, rgb)
    rgb *= (1 - 0.3 * gauss(x, 0.0025) * win(z, 0.80, 0.99, 0.01))[:, None]            # the seam between the legs
    return rgb, gloss


def paint_shoe(p, fit):
    """A shoe's colours by clothes.shoe_parts' own pieces and measures: each point is the piece it lies on — the sole
    (a sneaker's outsole a shade under its midsole, the bumper the sole's), the upper (the toe cap, the heel counter and
    the eyestays a shade apart, punched or hooked eyelets, the collar's lining at its edge), the laces where the sculpt
    raises them, the tongue, the sock (`sock` colour) or a boot's shaft."""
    kind = fit["shoe"]
    k = clothes.SHOE_KINDS[kind]
    m = clothes.shoe_parts(p, kind)
    s, dx, zz, z, y = m["s"], m["dx"], m["zz"], p[:, 2], p[:, 1]
    parts = np.stack([m["sole"], m["upper"], m["sock"], m["tongue"]], 1)
    own = np.argmin(parts, 1)                                   # 0 sole, 1 upper, 2 sock, 3 tongue
    upper = np.array(fit["shoe_colour"])[None, :] * (0.93 + 0.14 * build.noise(p, 300))[:, None]
    sole = np.array(fit["sole"])[None, :] * (0.95 + 0.05 * build.noise(p, 500))[:, None]
    if kind == "sneaker":
        sole = sole * np.where(z < m["zb"] + 0.005, 0.70, 1.0)[:, None]              # the outsole under the midsole
    sock = np.array(fit.get("sock", (0.05, 0.05, 0.055)))[None, :] * (0.92 + 0.16 * build.noise(p, 900))[:, None]
    if kind == "boot":
        sock = upper                                            # (a boot's shaft is its upper)
    rgb = np.where((own == 0)[:, None], sole, np.where((own == 2)[:, None], sock, upper))
    on_upper = (own == 1) | (own == 3)
    shade = np.ones(len(p))
    shade = np.where(on_upper & (s > 0.80), 1.08 if kind == "sneaker" else 0.88, shade)                      # the toe cap
    if k["tab"] is not None:
        shade = np.where(on_upper & (s < 0.15) & (zz > 0.004) & (zz < m["collar"] - 0.012), 0.86, shade)      # the heel counter
        lining = on_upper & (zz > m["collar"] - 0.006) & (s < 0.33)
        shade = np.where(lining, 0.55, shade)                                                                # the collar's lining
    stays = on_upper & (np.abs(np.abs(dx) - 0.0155) < 0.006) & (zz > 0.55 * m["h"]) & (s > k["laces"][0] - 0.03) & (s < k["laces"][-1] + 0.04)
    shade = np.where(stays, 0.90 if kind != "flat" else 0.80, shade)
    rgb = np.clip(rgb * shade[:, None], 0, 1)
    # the laces and their eyelets, where clothes.shoe raises them
    xs = [clothes.SHOE_X + 0.004 * sk for sk in k["laces"]]
    ys = [clothes.SHOE_BACK - sk * clothes.SHOE_LEN for sk in k["laces"]]
    flat2 = p.copy()
    flat2[:, 2] = 0
    lace = np.zeros(len(p))
    for i in range(len(ys) - 1):
        for a, b in (((xs[i] - 0.015, ys[i], 0), (xs[i + 1] + 0.015, ys[i + 1], 0)), ((xs[i] + 0.015, ys[i], 0), (xs[i + 1] - 0.015, ys[i + 1], 0))):
            lace = np.maximum(lace, gauss(sdf.seg_dist(flat2, np.array(a), np.array(b))[0], 0.0024))
    lace = np.maximum(lace, gauss(sdf.seg_dist(flat2, np.array((xs[0] - 0.015, ys[0], 0)), np.array((xs[0] + 0.015, ys[0], 0)))[0], 0.0026))
    eyelet = np.zeros(len(p), bool)
    for xk, yk in zip(xs, ys):
        for sg in (-1, 1):
            eyelet |= np.hypot(p[:, 0] - (xk + sg * 0.0165), y - yk) < 0.0028
    top = np.clip((zz - 0.55 * m["h"]) / 0.010, 0, 1)
    if kind == "boot":                                          # up the shaft's front, hook to hook
        front = np.clip(-y / 0.02, 0, 1) * (own == 2)
        for hz in (0.104, 0.124, 0.144, 0.164):
            lace = np.maximum(lace, gauss(z - hz, 0.0026) * gauss(dx, 0.016) * front)
            for sg in (-1, 1):
                eyelet |= (np.abs(z - hz) < 0.004) & (np.abs(np.abs(dx) - 0.019) < 0.004) & (front > 0.5)
        top = np.maximum(top, (own == 2).astype(float))
    lace = np.clip(lace * top * on_upper.astype(float) + lace * (own == 2) * (kind == "boot"), 0, 1) > 0.45
    lace_rgb = {"sneaker": np.clip(rgb * 0.25 + 0.65, 0, 1), "boot": np.array((0.10, 0.07, 0.04))[None, :] * np.ones_like(rgb),
                "flat": rgb * 0.6}[kind]
    rgb = np.where(lace[:, None], lace_rgb, rgb)
    eyelet &= ~lace & (on_upper | (own == 2))
    rgb = np.where(eyelet[:, None], (np.array((0.55, 0.55, 0.57))[None, :] * np.ones_like(rgb)) if kind == "boot" else rgb * 0.45, rgb)
    gloss = np.select([own == 0, own == 2], [0.25, 0.08 if kind != "boot" else 0.45], {"sneaker": 0.28, "boot": 0.45, "flat": 0.62}[kind])
    gloss = np.where(eyelet & (kind == "boot"), 0.8, gloss)
    return rgb, gloss


# --------------------------------------------------------------------------- assembling the game model

FIGURE = None                                   # the build of the person being made (Who)


PAINTS = ("Paint1", "Paint2", "Paint3")    # the skin's paint masks (paint_head_masks), baked as human_<who>_skin_paint1..3


SLEEVE_EASE = 0.0035            # how much looser a sleeve sits on the figure than on the mannequin, metres
NECK_AXIS = (0.0, 0.018, 0.0)    # the neck's middle over the shoulders, metres
COLLAR_EASE = 0.0025            # … and a collar round the neck: with the head thrown back in a crouch the throat came 2 mm through its edge
HEAD_EASE = 0.0016              # … and what lies on the skull: the game's scalp stands that much over the surface it is levelled to


LAYERS_ROUND = 0.018                  # cloth moves onto the figure alike within so much, metres …
HOOD_ROUND = 0.045                    # … and a hood, 26 mm thick: alike within less, its back went through its front
SUNK = 0.006                          # a turned-in edge's inner side goes so much deeper than it was sewn, metres


def layers_together(before, worn):
    """The garment's layers carried as one: levelled each point by itself, a lining and its outside, millimetres apart, went
    over by different amounts and changed places (the vest's lining came out on his shoulder blades). Each point takes the
    mean move of the cloth round it on the mannequin, all pieces and layers alike. `before`: the points there, by piece."""
    if not worn:
        return
    old = np.concatenate([before[p.name] for p in worn])
    move = np.concatenate([sdf.points_of(p.lo) for p in worn]) - old
    wide = np.concatenate([np.full(len(before[p.name]), HOOD_ROUND if p.name in ("hood", "collar", "band") else LAYERS_ROUND) for p in worn])
    even = np.empty_like(move)
    for i in range(0, len(old), 500):
        w = np.exp(-(np.linalg.norm(old[i:i + 500, None] - old[None], axis=2) / wide[i:i + 500, None]) ** 2)
        even[i:i + 500] = (w @ move) / w.sum(1, keepdims=True)
    k = 0
    for p in worn:
        m = len(p.lo.data.vertices)
        sdf.set_points(p.lo, (old + even)[k:k + m])
        k += m


LAID = ("collar", "band", "hood", "vest", "strings", "badge")      # what lies on the cloth of a top
EDGE_ROUND, EDGE_IN = 0.20, 0.003            # a band's edge let into the cloth: evened out over so much of the way round, radians; so deep, metres
SUNK, SUNK_FRONT, SUNK_BACK = 0.010, (1.445, 1.485), (1.475, 1.505)     # how far the skin goes in under the necklines, wholly below the first height and not at all over the second, metres
LAID_OVER, LAID_MOST, LAID_ROUND, PRESSED_MOST, PRESSED_BACK = 0.0010, 0.015, 0.030, 0.010, 0.006     # … over it by so much at least; lifted at most; alike within so much; the cloth pressed under it at most, and under a collar, whose leaf is lifted too, metres


def heights(v, g, under):
    """How high points stand over a cloth's outer side along the ways `g` out of the skin (negative: under it; nan: none there)."""
    out = np.full(len(v), np.nan)
    for i, (a, d) in enumerate(zip(v, g)):
        hit, _, _, far = under.ray_cast((a + d * 0.05).tolist(), (-d).tolist(), 0.10)
        if hit is not None:
            out[i] = 0.05 - far
    return out


def cloth_tree(p, v):
    return BVHTree.FromPolygons(v.tolist(), [list(f.vertices) for f in p.lo.data.polygons])


def lay_on(p, high, under, rounds=6):
    """A laid piece lifted, its form kept, until what was sewn over the cloth under it (`high`: heights on the mannequin) is
    over it again: his neck runs into the shoulders otherwise, and the cloth lay over half the collar's leaf."""
    start = v = sdf.points_of(p.lo)
    tree = cloth_tree(under, sdf.points_of(under.lo))
    over = np.nan_to_num(high, nan=-1) > 0.0005
    w = np.exp(-((v[:, None] - v[None]) ** 2).sum(2) / LAID_ROUND ** 2)
    w /= w.sum(1, keepdims=True)
    for _ in range(rounds):
        _, g = man.distance(v)
        g = w @ g
        g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)
        lack = np.where(over, np.nan_to_num(LAID_OVER - heights(v, g, tree)), 0).clip(0, 0.02)
        v = v + g * (w @ lack)[:, None]
    off = v - start
    v = start + off * np.minimum(1, LAID_MOST / np.maximum(np.linalg.norm(off, axis=1, keepdims=True), 1e-9))
    sdf.set_points(p.lo, v)
    print(f"LAID the {p.name}: moved {np.linalg.norm(v - start, axis=1).mean() * 1000:.1f} mm on the average, {np.linalg.norm(v - start, axis=1).max() * 1000:.1f} at most")


def edge_down(p, under):
    """A band's lower edge let down into the cloth under it all the way round: his neck runs wider into the shoulders, the edge
    stood 1 cm off at the nape, and a bowed head opened a slit there with the neck's skin in it."""
    v = sdf.points_of(p.lo)
    tree = cloth_tree(under, sdf.points_of(under.lo))
    out = v * (1, 1, 0) - NECK_AXIS
    angle, down = np.arctan2(out[:, 1], out[:, 0]), np.linalg.norm(out, axis=1) * 0.5 - v[:, 2]
    apart = np.abs((angle[:, None] - angle[None] + np.pi) % (2 * np.pi) - np.pi)
    by = np.where(apart < EDGE_ROUND, down[None], np.nan)
    low = (down - np.nanmin(by, axis=1)) / np.maximum(np.nanmax(by, axis=1) - np.nanmin(by, axis=1), 1e-6)     # (0 the upper edge … 1 the lower)
    edge = np.nonzero(low > 0.8)[0]
    want = np.zeros((len(edge), 3))
    for i, k in enumerate(edge):
        at, n, _, _ = tree.find_nearest(v[k].tolist())
        if (v[k] - np.array(at)) @ np.array(n) > -EDGE_IN:
            want[i] = np.array(at) - np.array(n) * EDGE_IN - v[k]
    w = np.exp(-(apart[:, edge] / EDGE_ROUND) ** 2)
    move = (w @ want) / np.maximum(w.sum(1, keepdims=True), 1e-9) * _step(low, 0.15, 0.85)[:, None]
    sdf.set_points(p.lo, v + move)
    print(f"EDGE of the {p.name} let down into the cloth: {np.linalg.norm(move[edge], axis=1).mean() * 1000:.1f} mm on the average, {np.linalg.norm(move, axis=1).max() * 1000:.1f} at most")


def sink_skin(pieces):
    """The skin under every neckline of the wardrobe drawn in: nobody sees it, and in a bow it came through the cloth."""
    for p in pieces:
        if p.name != "head":
            continue
        v = sdf.points_of(p.lo)
        n = np.array([x.vector[:] for x in p.lo.data.vertex_normals])
        front = 1 - _step(v[:, 1], -0.02, 0.05)
        deep = front * (1 - _step(v[:, 2], *SUNK_FRONT)) + (1 - front) * (1 - _step(v[:, 2], *SUNK_BACK))
        sdf.set_points(p.lo, v - n * (SUNK * deep)[:, None])
        print(f"SUNK the skin under the necklines: {int((deep > 0.5).sum())} points")


def spots(v, tri, some, step):
    """Places all over some triangles, `step` apart: (their triangles, their shares of its corners)."""
    face, share = [], []
    for k in np.nonzero(some)[0]:
        a = v[tri[k]]
        m = int(np.clip(np.ceil(np.linalg.norm(a - np.roll(a, 1, 0), axis=1).max() / step), 1, 10))
        for i in range(m + 1):
            for j in range(m + 1 - i):
                face.append(k)
                share.append(np.array([i, j, m - i - j]) / m * 0.94 + 0.02)         # (not on the edges: there the sides meet)
    return np.array(face, int), np.array(share).reshape(-1, 3)


def triangles(p):
    return np.array([(f.vertices[0], f.vertices[i], f.vertices[i + 1]) for f in p.lo.data.polygons for i in range(1, len(f.vertices) - 1)])


def press_under(p, over, some, only=None, most=PRESSED_MOST):
    """The cloth pressed under a piece laid on it wherever it still stands through: looked at from places all over `some`
    of the piece's triangles, its wide faces and the cloth's alike. The skin has sunk there (human_skin.py TUCK). `only`: these
    triangles of the cloth alone are looked for and pressed."""
    v, tri = sdf.points_of(p.lo), triangles(p)
    tri = tri if only is None else tri[only]
    u, t2 = sdf.points_of(over.lo), triangles(over)
    face, share = spots(u, t2, some, 0.008)
    if not len(face):
        return
    _, g = man.distance((u[t2[face]] * share[:, :, None]).sum(1))
    bodies = [(shaped(v, body) - v, (shaped(u, body)[t2[face]] * share[:, :, None]).sum(1)) for body in clear_bodies()]
    start, left = v.copy(), []
    for _ in range(6):
        short = 0.0
        for off, at in bodies:                                                 # (on every build in turn)
            now = v + off
            tree = BVHTree.FromPolygons(now.tolist(), tri.tolist())
            push, weight, some_ = np.zeros_like(v), np.zeros(len(v)), False
            for a, d in zip(at, g):
                way = Vector(d.tolist())
                hit, n, k, far = tree.ray_cast((a - d * LAID_OVER).tolist(), way, 0.02)
                if hit is None or n.dot(way) < 0.2:
                    continue
                some_ = True
                short += far
                b = now[tri[k]]
                sh = np.linalg.lstsq(np.vstack([b.T, np.ones(3)]), np.append(np.array(hit), 1.0), rcond=None)[0].clip(0, 1)
                push[tri[k]] -= d * far * (sh ** 2)[:, None] / max((sh ** 2).sum(), 1e-6)
                weight[tri[k]] += sh
            if some_:
                v = v + push / np.maximum(weight, 1.0)[:, None]
                off_ = v - start
                v = start + off_ * np.minimum(1, most / np.maximum(np.linalg.norm(off_, axis=1, keepdims=True), 1e-9))
        left.append(short * 1000)
        if short == 0:
            break
    sdf.set_points(p.lo, v)
    print(f"PRESSED the {p.name} under the {over.name}, mm in all by round:", " ".join(f"{x:.0f}" for x in left))


def folds(p, v):
    """A folded piece's triangles that face outwards, its points at `v` (on the mannequin, where the folds lie in order):
    (those with nothing over them, those another fold lies over — a collar's stand under its leaf)."""
    tri = triangles(p)
    tree = BVHTree.FromPolygons(v.tolist(), tri.tolist())
    c = v[tri]
    n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    c = c.mean(1)
    g = np.stack([man.mannequin_distance(c + k) - man.mannequin_distance(c - k) for k in np.eye(3) * 0.002], 1)
    out = (n * g).sum(1) > 0.2 * np.linalg.norm(g, axis=1)
    under = np.array([tree.ray_cast((a + b * 0.0003).tolist(), b.tolist(), 0.030)[0] is not None for a, b in zip(c, n)])
    return out & ~under, out & under


def lift_over(p, under, some):
    """A laid piece lifted where the cloth, put back over his skin, still stands through `some` of its triangles: looked at
    from places all over them, for a leaf's faces are wide and its corners may all be clear; each place takes the piece
    round it along, on every build in turn."""
    v, tri = sdf.points_of(p.lo), triangles(p)
    u, t2 = sdf.points_of(under.lo), triangles(under)
    face, share = spots(v, tri, some, 0.008)
    if not len(face):
        return
    places = lambda x: (x[tri[face]] * share[:, :, None]).sum(1)
    _, g = man.distance(places(v))
    bodies = [(shaped(v, body) - v, BVHTree.FromPolygons(shaped(u, body).tolist(), t2.tolist())) for body in clear_bodies()]
    start, left = v, []
    for _ in range(6):
        short = 0.0
        for off, tree in bodies:
            at = places(v + off)
            far = np.zeros(len(at))
            for i, (a, d) in enumerate(zip(at, g)):
                way = Vector(d.tolist())
                hit, n, _, f = tree.ray_cast((a - d * LAID_OVER).tolist(), way, 0.02)
                if hit is not None and n.dot(way) > 0.2:
                    far[i] = f
            on = far > 0
            if not on.any():
                continue
            short += far.sum()
            q = np.concatenate([at[on], at[on] * (-1, 1, 1)])                  # (both sides alike: a collar lifted on one is crooked)
            push = np.concatenate([g[on], g[on] * (-1, 1, 1)]) * np.tile(far[on], 2)[:, None]
            near = np.exp(-(np.linalg.norm((v + off)[:, None] - q[None], axis=2) / LAID_ROUND) ** 2)
            v = v + (near @ push) / np.maximum(near.sum(1, keepdims=True), 1e-9) * near.max(1, keepdims=True)
            way = v - start
            v = start + way * np.minimum(1, LAID_MOST / np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9))
        left.append(short * 1000)
        if short == 0:
            break
    sdf.set_points(p.lo, v)
    print(f"LIFTED the {p.name} over the {under.name}, mm in all by round:", " ".join(f"{x:.0f}" for x in left),
          f"| moved {np.linalg.norm(v - start, axis=1).max() * 1000:.1f} mm at most")


def seat(pieces):
    """Every piece made on the mannequin put on the figure (humanlib/figure.py): carried by the one map of space, each point
    as far from his skin as it was from the mannequin's. Shoes keep their last: moved under his ankles as they are; a
    trouser leg goes over to them above its hem."""
    t = time.time()
    a, b = man.mannequin_joints(), man.joints()
    worn = [p for p in pieces if not getattr(p, "placed", False) and worn_on_body(p)]
    before = {p.name: sdf.points_of(p.lo) for p in worn}
    for p in worn:
        if p.name in ("top", "shirt", "vest", "lanyard"):
            p.lining = lining_of(p.lo)                                     # (told on the mannequin, where the layers lie in order)
    cloth_ = next((p for p in worn if p.name in ("top", "shirt")), None)
    high = {}
    for p in worn:
        if cloth_ is not None and p.name in LAID:                             # (how high each lies over the cloth, as sewn)
            e = np.eye(3) * 0.002
            g = np.stack([man.mannequin_distance(before[p.name] + k) - man.mannequin_distance(before[p.name] - k) for k in e], 1)
            g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)
            high[p.name] = heights(before[p.name], g, cloth_tree(cloth_, before[cloth_.name]))
    for p in pieces:
        if getattr(p, "placed", False):
            continue
        me = p.lo.data
        pts = sdf.points_of(p.lo)
        step_ = (b["foot.L"] - a["foot.L"]) * (1, 1, 0)                   # (level: the sole stays on the floor)
        under = np.where(pts[:, :1] < 0, -1, 1) * step_ * (1, 0, 0) + step_ * (0, 1, 0)
        if p.name.startswith("shoe."):
            sdf.set_points(p.lo, pts + under)
            continue
        cards_ = me.has_custom_normals
        normals = None
        if cards_:                                                       # (hair cards: lit by the head's round, not by their own flat)
            corner = np.array([n.vector for n in me.corner_normals])
            at = np.empty(len(me.loops), int)
            me.loops.foreach_get("vertex_index", at)
            normals = np.zeros_like(pts)
            normals[at] = corner
        got = man.carry(pts, normals)
        new, normals = got if cards_ else (got, None)
        gap = man.mannequin_distance(pts)
        if worn_on_body(p) and any(n.startswith("shoulder.") for n in p.bones):      # (a sleeve: his wrists fill the cuffs, half a millimetre through them)
            gap = gap + SLEEVE_EASE * _step(np.abs(pts[:, 0]), 0.30, 0.38)
        if worn_on_body(p):                                                            # (round the neck: a top, its collar, a band, a hood)
            gap = gap + COLLAR_EASE * _step(pts[:, 2], 1.48, 1.52) * (1 - _step(np.abs(pts[:, 0]), 0.09, 0.13))
        if list(p.bones) == ["head"] and pts[:, 2].max() > 1.70:                      # (hair, a hat, a band round the skull)
            gap = gap + HEAD_EASE * _step(pts[:, 2], 1.60, 1.68)
        new = man.level(new, gap)
        low = 1 - _step(pts[:, 2:], 0.07, 0.24)
        new = new * (1 - low) + (pts + under) * low
        sdf.set_points(p.lo, new)
        if cards_:
            me.normals_split_custom_set_from_vertices([tuple(v) for v in normals])
    for p in pieces:
        if not getattr(p, "placed", False) and p.lo.data.has_custom_normals and p.name not in ("beard", "stubble"):
            clear_scalp(p)
    layers_together(before, worn)
    tuck_under(pieces)
    clear_skin(worn)
    for p in worn:
        if p.name in high and p.name != "vest":
            lay_on(p, high[p.name], cloth_)
            if p.name in ("collar", "band", "hood"):
                over = (np.nan_to_num(high[p.name], nan=-1)[triangles(p)] > 0.0005).all(1)
                press_under(cloth_, p, over, most=PRESSED_BACK if p.name == "collar" else PRESSED_MOST)
                clear_skin([cloth_], PRESSED_BACK + CLEAR)            # (pressed too deep in front: the skin, the cloth, the collar in this order)
                if p.name == "collar":
                    leaf, stand = folds(p, before[p.name])
                    lift_over(p, cloth_, leaf & (np.nan_to_num(high[p.name], nan=-1)[triangles(p)] > 0.0005).any(1))
                    press_under(p, p, leaf, stand)                          # (its own stand under the leaf)
                else:
                    lay_on(p, high[p.name], cloth_, 1)                       # (a band, a hood: raised more, his neck shows under them)
                    if p.name == "band":
                        edge_down(p, cloth_)
                for q in worn:
                    if q.name == "lanyard":                                    # (it runs in the fold under the leaf)
                        press_under(q, p, over)
    for p in worn:
        if p.name == "hood":
            open_hood(p)
        if hasattr(p, "lining"):
            if p.name in ("top", "shirt", "vest"):
                sink_lining(p)
            untangle(p)
    for p in worn:
        if p.name == "vest":
            press_under(cloth_, p, np.array([not p.lining[0][f.index] for f in p.lo.data.polygons for _ in range(1, len(f.vertices) - 1)]))
    sink_skin(pieces)
    print(f"SEATED {sum(not getattr(p, 'placed', False) for p in pieces)} pieces on the figure, {time.time() - t:.1f} s")


CLEAR, CLEAR_ROUND, CLEAR_MOST = 0.002, 0.022, 0.005      # cloth is put this far over skin that came through it, the push fading out over so much round the place, and never more than that in all, metres


TUCKED = {"band": (0.022, 0.009), "hood": (0.040, 0.016)}     # a neckline's cloth goes up under what is laid on it: from how near, how far at most, metres


def tuck_under(pieces):
    """The edge of a neckline drawn up under the band or the hood laid on it: between them the neck showed as through a slit."""
    top = next((p for p in pieces if p.name == "top"), None)
    for p in pieces:
        if top is None or p.name not in TUCKED:
            continue
        reach, most = TUCKED[p.name]
        over = BVHTree.FromPolygons(sdf.points_of(p.lo).tolist(), [list(f.vertices) for f in p.lo.data.polygons])
        v = sdf.points_of(top.lo)
        for i, a in enumerate(v):
            at, _, _, far = over.find_nearest(a.tolist(), reach)
            if at is not None and far > 1e-6:
                v[i] = a + (np.array(at) - a) / far * min(far, most) * (1 - _step(far, 0.5 * reach, reach))
        sdf.set_points(top.lo, v)


def clear_bodies():
    """The bodies the cloth is cleared on, {shape: weight} each: his own, a woman's, the departments', and either end of what
    moves the skin under a collar most."""
    out = [{}, {"sex": 1.0, "sex_face": 1.0}]
    for one in morph.presets(BUILDS["base"], face.PEOPLE["base"].face, face.PEOPLE, BUILDS, HEIGHTS, HEIGHT_RANGE, shape.FACES):
        v = dict(zip([q[0] for q in morph.PARAMS], one["values"][2:]))
        out.append({"sex": one["values"][0], "sex_face": one["values"][-1], **{n + ("+" if k > 0 else "-"): abs(k) for n, k in v.items() if k}})
    return out + [{"sex": f, n + end: 1.0} for f in (0.0, 1.0) for n in ("shoulders", "chest", "neck") for end in "+-"]


def shaped(points, body):
    if not body:
        return points
    offs = shape.offsets(points)
    return points + sum(offs[n] * k for n, k in body.items() if n in offs)


SCALP = (0.010, 0.0015, 0.015)   # the hair over a skull that came through: at most, by so much over it, fading out over, metres


def clear_skin(worn, most=CLEAR_MOST):
    """The skin out from under the collars: a garment's faces are flat and wide, and where he stands out between their
    corners (the collar bones' heads) the skin came through, 5 mm in the jumper. Where a skin's face has the cloth behind it
    and none in front, with covered skin on every side of it (an open collar is open to one side), the cloth round it —
    every layer alike — is moved out over it, on every one of clear_bodies() in turn."""
    if not worn:
        return
    d = skin._data()
    x, tri = d["x"].astype(float), d["tri"][d["piece"] == 0]
    tri = tri[x[tri].mean(1)[:, 2] < 1.60]                                  # (the neck)
    bodies = []
    for body in clear_bodies():
        c = shaped(x, body)[tri]
        at = np.concatenate([c.mean(1)] + [c[:, k] * 0.6 + (c[:, (k + 1) % 3] + c[:, (k + 2) % 3]) * 0.2 for k in range(3)])
        n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
        n = np.tile(n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12), (4, 1))
        away = at * (1, 1, 0) - NECK_AXIS                                   # (his skin under a neckline turns in, its faces to the neck's middle: never seen)
        seen = (away * n).sum(1) > 0.2 * np.linalg.norm(away, axis=1)
        bodies.append((body, at[seen], n[seen]))
    faces, k = [], 0
    for p in worn:
        faces += [[i + k for i in f.vertices] for f in p.lo.data.polygons]
        k += len(p.lo.data.vertices)
    start = np.concatenate([sdf.points_of(p.lo) for p in worn])
    best = cleared(start, faces, bodies, most)
    k = 0
    for p in worn:
        m = len(p.lo.data.vertices)
        sdf.set_points(p.lo, best[k:k + m])
        k += m


def clear_scalp(p):
    """The hair out over his skull: the crown behind is rounder on him than on the mannequin and came through between the
    cards' corners as bald patches. The ears stay out."""
    me = p.lo.data
    d = skin._data()
    x, tri = d["x"].astype(float), d["tri"][d["piece"] == 0]
    m = x[tri].mean(1)
    tri = tri[(m[:, 2] > 1.64) & ~((np.abs(m[:, 0]) > 0.060) & (m[:, 2] < 1.72))]
    bodies = []
    for body in clear_bodies():
        c = shaped(x, body)[tri]
        n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
        at = np.concatenate([c.mean(1)] + [c[:, k] * 0.6 + (c[:, (k + 1) % 3] + c[:, (k + 2) % 3]) * 0.2 for k in range(3)])
        bodies.append((body, at, np.tile(n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12), (4, 1))))
    normals = [tuple(n.vector) for n in me.corner_normals]
    sdf.set_points(p.lo, cleared(sdf.points_of(p.lo), [list(f.vertices) for f in me.polygons], bodies, *SCALP))
    me.normals_split_custom_set(normals)


def cleared(start, faces, bodies, most, clear=CLEAR, round_=CLEAR_ROUND):
    """The cloth's points moved out over the skin that came through on any of the bodies: the best of a few rounds."""
    pts = start
    worst, best, least = [], pts, np.inf
    for _ in range(8):
        total, now = 0.0, pts
        for body, at, n in bodies:
            v = shaped(pts, body)
            q, push = skin.came_through(BVHTree.FromPolygons(v.tolist(), faces), at, n, clear)
            if not q:
                continue
            q, push = np.array(q), np.array(push)
            total += (np.linalg.norm(push, axis=1) - clear).sum()
            q, push = np.concatenate([q, q * (-1, 1, 1)]), np.concatenate([push, push * (-1, 1, 1)])     # (both sides alike: a collar pushed on one is crooked)
            near = np.exp(-(np.linalg.norm(v[:, None] - q[None], axis=2) / round_) ** 2)
            pts = pts + (near @ push) / np.maximum(near.sum(1, keepdims=True), 1e-9) * near.max(1, keepdims=True)
            off = pts - start
            pts = start + off * np.minimum(1, most / np.maximum(np.linalg.norm(off, axis=1, keepdims=True), 1e-9))
        worst.append(total)
        if total < least:
            least, best = total, now
        if not total:
            break
    print(f"CLEARED the skin that came through on {len(bodies)} bodies, mm in all by round:", " ".join(f"{v * 1000:.0f}" for v in worst),
          f"| moved {1000 * np.linalg.norm(best - start, axis=1).max():.1f} mm at most")
    return best


LINING = 0.030                  # how deep a doubled garment's inner layer goes in from its edges, metres
IN_VIEW = (0.17, 1.12)          # … and whole on the chest, so far aside and from this height up: its wearer looks down behind the neckline (human_own.py), metres
HIDDEN = 0.040                  # how far from the nearest bare point of the shirt it is cut out under the vest, metres


def without(lo, gone):
    """The mesh's faces marked taken out of it."""
    bm = bmesh.new()
    bm.from_mesh(lo.data)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.where(gone)[0]], context="FACES")
    bm.to_mesh(lo.data)
    bm.free()


def lining_of(lo):
    """What of a garment on the mannequin is its inner side, a doubled garment's inner layer or a turned-in edge: (which
    faces face the skin with the cloth's other side close behind them, which points lie on no outward face)."""
    me = lo.data
    faces = [list(f.vertices) for f in me.polygons]
    tree = BVHTree.FromPolygons(sdf.points_of(lo).tolist(), faces)
    c, n = np.array([f.center[:] for f in me.polygons]), np.array([f.normal[:] for f in me.polygons])
    out = (man.mannequin_distance(c + n * 0.003) - man.mannequin_distance(c - n * 0.003)) / 0.006      # (1: straight out of the skin, -1: at it)
    inner = np.array([o < -0.33 and tree.ray_cast((a - b * 0.0003).tolist(), (-b).tolist(), 0.02)[0] is not None for o, a, b in zip(out, c, n)])
    deep = np.ones(len(me.vertices), bool)
    for f, o in zip(faces, out):
        if o > 0.33:
            deep[f] = False
    return inner, deep


def sink_lining(p):
    """The inner side drawn SUNK deeper, the edge kept: a hair under the outer faces, wide and flat, it came out through
    them wherever his body curves otherwise than the mannequin's. What it sinks into is under the cloth anyway."""
    deep = p.lining[1]
    v = sdf.points_of(p.lo)
    _, g = man.distance(v[deep])
    v[deep] -= g * SUNK
    sdf.set_points(p.lo, v)
    print(f"SUNK {deep.sum()} points of the inner side of the {p.name}")


APART, APART_MOST, APART_STEP = 0.0015, 0.016, 0.012      # a garment's inner side under its outer, how far either is moved for it at most, between the places looked at, metres


def untangle(p):
    """The cloth's inner side put back behind its outer where they changed places: a blouse hanging over its ribbing, a
    collar's leaf folded on its stand lie in layers millimetres apart, and pressed on his hips and neck the fold's
    underside lay on top. Looked at in places all over the inner faces: with no cloth before one and an outer face close
    behind it, the two are drawn past each other, each half the way."""
    v = sdf.points_of(p.lo)
    tri = triangles(p)
    inner = np.array([p.lining[0][f.index] for f in p.lo.data.polygons for _ in range(1, len(f.vertices) - 1)])
    face, share = spots(v, tri, inner, APART_STEP)
    if not len(face):
        return
    _, g = man.distance((v[tri[face]] * share[:, :, None]).sum(1))
    start, left = v.copy(), []
    for _ in range(12):
        tree = BVHTree.FromPolygons(v.tolist(), tri.tolist())
        at = (v[tri[face]] * share[:, :, None]).sum(1)
        push, weight, short = np.zeros_like(v), np.zeros(len(v)), 0.0
        for k, w, a, d in zip(face, share, at, g):
            way = Vector(d.tolist())
            hit, n, over, far = tree.ray_cast((a + d * 1e-4).tolist(), way, 0.03)
            if hit is not None:
                need = APART - far if n.dot(way) > 0.2 else 0.0
            else:
                hit, n, over, far = tree.ray_cast((a - d * 1e-4).tolist(), -way, 0.012)
                need = APART + far if hit is not None and n.dot(way) > 0.2 else 0.0
            if need <= 0 or over == k:
                continue
            short += need
            b = v[tri[over]]
            u = np.linalg.lstsq(np.vstack([b.T, np.ones(3)]), np.append(np.array(hit), 1.0), rcond=None)[0].clip(0, 1)
            for ids, sh, sign in ((tri[k], w, -0.5), (tri[over], u, 0.5)):
                push[ids] += d * (need * sign) * (sh ** 2)[:, None] / max((sh ** 2).sum(), 1e-6)
                weight[ids] += sh
        left.append(short * 1000)
        if short == 0:
            break
        v = v + push / np.maximum(weight, 1.0)[:, None]
        off = v - start
        far = np.linalg.norm(off, axis=1, keepdims=True)
        v = start + off * np.minimum(1, APART_MOST / np.maximum(far, 1e-9))
    sdf.set_points(p.lo, v)
    print(f"UNTANGLED the {p.name}, mm in all by round:", " ".join(f"{x:.0f}" for x in left), f"| moved {np.linalg.norm(v - start, axis=1).max() * 1000:.1f} mm at most")


FLAP = 1.490                    # a hood's flap down the back hangs under this height, metres


def open_hood(p):
    """The underside of a hood's flap cut out: it lies on the back, nobody sees it, and its few wide faces came out
    through the flap wherever a shape bends his back (a woman's)."""
    at = sdf.points_of(p.lo)
    _, g = man.distance(at)
    out = np.array([np.dot(np.array(f.normal), g[list(f.vertices)].mean(0)) for f in p.lo.data.polygons])
    faces = [list(f.vertices) for f in p.lo.data.polygons]
    c = np.array([at[f].mean(0) for f in faces])
    gone = (out < -0.3) & (c[:, 1] > 0.05) & (c[:, 2] < FLAP) & np.array([at[f][:, 2].max() < FLAP + 0.02 for f in faces])
    without(p.lo, gone)
    p.cut = True
    print(f"CUT {gone.sum()} of {len(gone)} faces of the hood, its underside")


def cut_lining(p):
    """A doubled garment's inner layer kept only round its openings: deeper in nobody sees it, and its flat faces, 5 mm
    under the outer ones, came out through them wherever his back curves otherwise than the mannequin's."""
    lo, at = p.lo, sdf.points_of(p.lo)
    faces = [list(f.vertices) for f in lo.data.polygons]
    inner, deep_in = p.lining
    on_inner = np.zeros(len(at), bool)
    on_inner[[i for f, k in zip(faces, inner) if k for i in f]] = True
    rim = at[on_inner & ~deep_in]
    front = (np.abs(at[:, 0]) < IN_VIEW[0]) & (at[:, 1] < 0) & (at[:, 2] > IN_VIEW[1])
    deep = (np.linalg.norm(at[:, None] - rim[None], axis=2).min(1) > LINING) & ~front
    gone = np.array([i and deep[f].any() for f, i in zip(faces, inner)])
    without(lo, gone)
    p.cut = True
    print(f"CUT {gone.sum()} of {inner.sum()} faces of the lining of the {p.name}")


TOGETHER = 0.010                # how far in from a vest's edge the shirt under it has taken on the vest's weights, metres


def weights_of(lo):
    """(vertices, groups) of an object's weights."""
    w = np.zeros((len(lo.data.vertices), len(lo.vertex_groups)))
    for v in lo.data.vertices:
        for g in v.groups:
            w[v.index, g.group] = g.weight
    return w


def weights_under(points, lo, w):
    """The weights `w` of a mesh at its nearest places to some points."""
    v, me = sdf.points_of(lo), lo.data
    me.calc_loop_triangles()
    tri = np.array([t.vertices[:] for t in me.loop_triangles])
    tree = BVHTree.FromPolygons(v.tolist(), tri.tolist())
    out = np.zeros((len(points), w.shape[1]))
    for i, a in enumerate(points):
        at, _, k, _ = tree.find_nearest(a.tolist())
        share = np.linalg.lstsq(np.vstack([v[tri[k]].T, np.ones(3)]), np.append(np.array(at), 1.0), rcond=None)[0].clip(0, 1)
        out[i] = share @ w[tri[k]] / max(share.sum(), 1e-9)
    return out


def move_as_one(pieces):
    """The shirt under the vest takes the weights of the vest's face over it: a vest's faces are wide, the shirt's under them
    finer, and bent each its own way the shirt came through at the shoulder of every lowered arm."""
    by = {p.name: p for p in pieces}
    if "vest" not in by or "shirt" not in by:
        return
    vest, shirt = by["vest"].lo, by["shirt"].lo
    names = [g.name for g in vest.vertex_groups]
    if names != [g.name for g in shirt.vertex_groups]:
        raise SystemExit("the vest's bones are not the shirt's")
    a, b = sdf.points_of(shirt), sdf.points_of(vest)
    n = np.array([x.vector[:] for x in shirt.data.vertex_normals])
    tree = BVHTree.FromPolygons(b.tolist(), [list(f.vertices) for f in vest.data.polygons])
    bare = np.array([tree.ray_cast((p - d * 0.006).tolist(), d.tolist(), 0.05)[0] is None for p, d in zip(a, n)])
    deep = _step(np.linalg.norm(a[:, None] - a[bare][None], axis=2).min(1), 0.0, TOGETHER)[:, None]
    deep = deep * ~bare[:, None]
    w = weights_of(shirt) * (1 - deep) + weights_under(a, vest, weights_of(vest)) * deep
    np.put_along_axis(w, np.argsort(w, axis=1)[:, :-4], 0.0, axis=1)          # (four bones a vertex)
    w /= np.maximum(w.sum(1, keepdims=True), 1e-12)
    every = list(range(len(w)))
    for g in shirt.vertex_groups:
        g.remove(every)
    build.assign(shirt, {k: w[:, i] for i, k in enumerate(names)})
    print(f"TOGETHER: {int((deep > 0.5).sum())} of {len(a)} points of the shirt move with the vest")


def cut_hidden(pieces):
    """The shirt of the vest's item cut out where the vest lies over it: nobody sees it there, and its finer faces came
    through the vest's wider ones in every bend. Kept for HIDDEN round all that shows — the neck, the hem —, and whole at
    the shoulders, where a raised arm draws the vest off it."""
    by = {p.name: p for p in pieces}
    if "vest" not in by or "shirt" not in by:
        return
    lo = by["shirt"].lo
    v = sdf.points_of(by["vest"].lo)
    vest = BVHTree.FromPolygons(v.tolist(), [list(f.vertices) for f in by["vest"].lo.data.polygons])
    at, n = sdf.points_of(lo), np.array([x.vector[:] for x in lo.data.vertex_normals])
    faces = [list(f.vertices) for f in lo.data.polygons]
    under = np.array([vest.ray_cast((a - b * 0.006).tolist(), b.tolist(), 0.05)[0] is not None for a, b in zip(at, n)])
    deep = np.linalg.norm(at[:, None] - at[~under][None], axis=2).min(1) > HIDDEN
    deep &= (np.abs(at[:, 0]) < 0.15) & (at[:, 2] > 1.08) & (at[:, 2] < 1.36)
    gone = np.array([deep[f].all() for f in faces])
    without(lo, gone)
    by["shirt"].cut = True
    print(f"CUT {gone.sum()} of {len(gone)} faces of the shirt under the vest")
    cut_lining(by["vest"])


LEAST = 0.0001                  # a shape that moves nothing on a piece further than this is not made, metres


def add_shapes(pieces):
    """The character editor's sliders as shape keys on every game mesh: the warps of humanlib/shape.py read at its vertices.
    Joining the parts keeps them by name."""
    t = time.time()
    for p in pieces:
        if p.name.startswith("shoe."):
            continue                                                        # (a shoe keeps its last whatever the build)
        base = sdf.points_of(p.lo)
        if hasattr(p, "centre"):                                            # an eyeball: moved whole, with its socket
            offs = {n: np.tile(o, (len(base), 1)) for n, o in shape.offsets(p.centre[None]).items()}
        else:
            offs = shape.offsets(base)
        p.lo.shape_key_add(name="Basis", from_mix=False)
        for name, off in offs.items():
            if np.linalg.norm(off, axis=1).max() < LEAST:
                continue
            p.lo.shape_key_add(name=name, from_mix=False).data.foreach_set("co", (base + off).astype(np.float32).ravel())
    print(f"SHAPES on {len(pieces)} pieces, {time.time() - t:.1f} s")


def part_weights(p, pts, seg):
    """A piece's skin weights at its points (rest pose), four bones a vertex at most: the rule by what the piece is."""
    own_pts = None
    if getattr(p, "placed", False):                     # (his own skin: the rules' points are the mannequin's under it)
        own_pts, pts = pts, man.uncarry(pts)
    at = np.asarray(pts, float)
    if worn_on_body(p) and "body" in skinning.RULES:    # (a garment weighs as the body under it)
        pts = skinning.onto_body(pts, FIGURE)
    if p.name.startswith("hand."):                      # (every finger its own bones; the forearm as a rolled cuff round it)
        own = skin.own_weights(p, p.name[-1]) if getattr(p, "placed", False) else hand_weights(pts, p.name[-1])
        w = cuff_weights(pts, own, seg, p.name[-1])
    elif p.name == "head":                              # (the face with the head alone)
        w = head_weights(pts, own_pts)
    elif p.name == "trousers":                          # (each leg under the crotch its own)
        w = skinning.legs_weights(at, seg) if "legs" in skinning.RULES else skinning.trousers_weights(pts, seg, p.bones)
    elif p.name == "belt" and "legs" in skinning.RULES:                # (as the trousers under it)
        w = skinning.legs_weights(at, seg, trousers=False)
    elif any(n.startswith("shoulder.") for n in p.bones):              # (what lies on the shoulders: by the forms, humanlib/trunk.py)
        w = _top(pts, seg, p.bones, layered=p.name in ("shirt", "vest"))
        if worn_on_body(p) and "hem" in skinning.RULES:                # (its hem goes with the trousers)
            band = skinning.TUCKED_BAND if p.name == "shirt" else skinning.BAND
            low, hem = skinning.hem_share(at), skinning.legs_weights(at, seg, trousers=False, band=band)
            w = {b: np.asarray(w.get(b, 0.0)) * (1 - low) + np.asarray(hem.get(b, 0.0)) * low for b in {*w, *hem}}
    else:
        w = build.weights(pts, seg, p.bones, RADIUS)
    if worn_on_body(p) and p.name not in ("trousers", "belt") and "neck" in skinning.RULES:
        w = skinning.neckline(at, w)
    for sd in "LR":                                     # (skin, a sleeve, a cuff: the forearm's share goes down its twist bones)
        w = arm.twist_split(w, pts, sd)
    # (four bones a vertex, counted: "the four strongest" by a threshold keeps a fifth where two weights tie)
    names = sorted(w)
    m = np.stack([np.asarray(w[n], float) for n in names], 1)
    if m.shape[1] > 4:
        drop = np.argsort(m, axis=1)[:, :-4]
        np.put_along_axis(m, drop, 0.0, axis=1)
        m /= np.maximum(m.sum(1, keepdims=True), 1e-12)
    return {n: m[:, i] for i, n in enumerate(names)}


def assemble(pieces, stem, atlases=(("skin", 2048), ("outfit", 2048)), shapes=False):
    """Cuts every piece to its budget, unwraps and packs the atlases, bakes, skins and joins the parts. Returns the rig
    and the game's part objects. `shapes`: for the game's human — everything put on the figure (`seat`), on his skeleton,
    with the character editor's sliders."""
    t = time.time()
    for p in pieces:
        if p.lo is None:
            build.lowpoly(p)
            build.clean(p.lo)
            build.orient_like(p.lo, p.hi)
        if not p.own_uv:
            build.unwrap(p)
    print(f"LOWPOLY {sum(sdf.tri_count(p.lo) for p in pieces)} tris in {len(pieces)} pieces, {time.time() - t:.1f} s")
    for atlas, size in atlases:                                        # (the skin at 2048: the face is what a close-up looks at)
        group = [p for p in pieces if p.atlas == atlas and not p.own_uv]
        if not group:
            continue
        build.pack(group, size if not DRAFT else size // 2)
        t = time.time()
        build.bake(group, size if not DRAFT else size // 2, TEXTURES, f"human_{stem}_{atlas}", ao_samples=64 if not DRAFT else 16,
                   extra=PAINTS if atlas == "skin" else ())   # (24 samples baked a grain of sand into every skin)
        print(f"BAKED {atlas}: {len(group)} pieces, {time.time() - t:.1f} s")
    anim.use_figure(shapes)                             # (the game's human stands on the figure's joints: humanlib/figure.py)
    rig = anim.skeleton()
    bones = anim.bone_segments()
    seg = {n: (np.array(a), np.array(b)) for n, (a, b) in bones.items()}
    parts = {}
    for p in pieces:
        p.lo.vertex_groups.clear()                      # (a sculpt's own groups — the cloth's elastic bands — are not bones: a fifth weight)
        for name in bones:
            p.lo.vertex_groups.new(name=name)
        w = part_weights(p, sdf.points_of(p.lo), seg)
        build.assign(p.lo, w)
        parts.setdefault(p.part if p.slot is None else f"{p.part}.{p.slot}", []).append(p.lo)     # (an item's: "<part>.<slot>", the wardrobe's handle)
    if shapes:
        seat(pieces)
        move_as_one(pieces)
        cut_hidden(pieces)
        add_shapes(pieces)
    cut = {p.lo.name for p in pieces if getattr(p, "cut", False)}
    out = []
    errors = 0
    for part, objs in parts.items():
        names = {o.name for o in objs}
        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        if len(objs) > 1:
            bpy.ops.object.join()
        obj = bpy.context.view_layer.objects.active
        is_cut = not cut.isdisjoint(names)
        obj.name = obj.data.name = part
        obj.data.uv_layers.active.name = "UVMap"
        errors += build.audit(obj, open_ok=part.startswith(("Hair", "Brows")) or (shapes and part == "AccentHead") or is_cut)     # (cards are open strips; the figure's skin ends inside the clothes, the shirt under a vest)
        obj.parent = rig
        mod = obj.modifiers.new("Rig", "ARMATURE")
        mod.object = rig
        out.append(obj)
    print(f"TOPO total: {sum(sdf.tri_count(o) for o in out)} tris, {errors} errors")
    return rig, out, errors


def hide_sculpts(pieces):
    for p in pieces:
        for h in (p.hi if isinstance(p.hi, (list, tuple)) else [p.hi]):
            if h is p.lo:
                continue                                                  # (hair cards: the game mesh is its own sculpt)
            h.hide_render = True
            h.hide_viewport = True


def preview_material(obj, who, tint):
    """Principled with the baked maps (what the game's Lit material does with them), tinted like PlayerLooks would."""
    atlas = "skin" if obj.name in ("AccentHead", "Sclera") else "outfit"
    mat = bpy.data.materials.new("preview_" + obj.name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

    def tex(suffix, data):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(TEXTURES, f"human_{who}_{atlas}_{suffix}.png"), check_existing=True)
        if data:
            n.image.colorspace_settings.name = "Non-Color"
        return n
    base, nrm, mask = tex("base", False), tex("normal", True), tex("mask", True)
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = 1.0
    nt.links.new(base.outputs["Color"], mix.inputs[6])
    mix.inputs[7].default_value = (*tint, 1)
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nrm.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    inv = nt.nodes.new("ShaderNodeInvert")
    nt.links.new(mask.outputs["Alpha"], inv.inputs["Color"])
    nt.links.new(inv.outputs["Color"], bsdf.inputs["Roughness"])
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    obj.color = (*tint, 1)


TINTS = {"backend": (0.22, 0.24, 0.30), "qa": (0.85, 0.87, 0.90), "sysadmin": (0.45, 0.43, 0.32), "designer": (0.62, 0.52, 0.46), "scientist": (0.8, 0.8, 0.78), "base": (0.22, 0.24, 0.30)}
SKIN = {"backend": (0.93, 0.76, 0.62), "qa": (0.96, 0.82, 0.70), "sysadmin": (0.78, 0.58, 0.44), "designer": (0.55, 0.38, 0.28), "scientist": (0.93, 0.76, 0.62), "base": (0.93, 0.76, 0.62)}
TEAM = {"backend": (0.95, 0.55, 0.2), "qa": (0.6, 0.9, 0.3), "sysadmin": (0.3, 0.7, 0.95), "designer": (0.9, 0.4, 0.8), "scientist": (0.95, 0.55, 0.2), "base": (0.95, 0.55, 0.2)}


def previews(rig, parts, acts, who, path):
    """Contact sheets: the lit game model (EEVEE, the baked maps), its face and hands, and every take."""
    s = bpy.context.scene
    for o in parts:
        tint = SKIN[who] if o.name == "AccentHead" else TINTS[who] if o.name.startswith("Body") else TEAM[who] if o.name.startswith("Accent") \
            else (0.06, 0.06, 0.07) if o.name.startswith("Eye") else (1, 1, 1)
        preview_material(o, who, tint)
    for name, loc, energy in (("key", (2.0, -3.0, 3.2), 230), ("fill", (-2.5, -2.0, 1.6), 60), ("rim", (0.5, 3.0, 2.6), 140)):
        light = bpy.data.objects.new(name, bpy.data.lights.new(name, "AREA"))
        light.data.energy = energy
        light.data.size = 2.0
        light.location = loc
        light.rotation_euler = (Vector((0, 0, 1.2)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        s.collection.objects.link(light)
    base, ext = os.path.splitext(path)
    try:
        view.sheet(base + "_lit" + ext, parts, shots=view.FULL, engine="BLENDER_EEVEE")
        view.sheet(base + "_lit_face" + ext, parts, shots=view.FACE + view.BUST[:1], width=460, engine="BLENDER_EEVEE")
    except Exception as ex:                                                  # (no GPU in this session: the Workbench sheets remain)
        print("PREVIEW eevee failed:", ex)
    view.sheet(base + "_mesh" + ext, parts, shots=view.FULL, color="TEXTURE")
    view.sheet(base + "_face" + ext, parts, shots=view.FACE + view.HANDS, width=400, color="TEXTURE")
    tiles = []
    for a in acts:
        rig.animation_data.action = a
        n = int(a.frame_range[1])
        for share in (0.0, 0.25, 0.5):
            s.frame_set(1 + int((n - 1) * share))
            tmp = f"{base}_take_{a.name}_{int(share * 100)}{ext}"
            view.sheet(tmp, parts, shots=[("3/4", (0.75, -0.66, 0.15), (0, 0, 0.9), 2.0)], width=300, height=560, color="TEXTURE")
            tiles.append(tmp)
    rig.animation_data.action = None
    s.frame_set(1)
    rows = []
    for i in range(0, len(tiles), 6):
        imgs = [bpy.data.images.load(t) for t in tiles[i:i + 6]]
        px = [np.array(im.pixels[:], np.float32).reshape(im.size[1], im.size[0], 4) for im in imgs]
        rows.append(np.concatenate(px, 1))
        for im in imgs:
            bpy.data.images.remove(im)
    w = max(r.shape[1] for r in rows)
    sheet = np.concatenate([np.pad(r, ((0, 0), (0, w - r.shape[1]), (0, 0)), constant_values=0.2) for r in rows[::-1]], 0)
    out = bpy.data.images.new("_takes", sheet.shape[1], sheet.shape[0], alpha=False)
    out.pixels.foreach_set(sheet.ravel())
    out.filepath_raw = base + "_takes" + ext
    out.file_format = "PNG"
    out.save()
    for t in tiles:
        os.remove(t)


def sidecar(path, **data):
    """What the game reads beside a file (AssetBuilder.SidecarOf): the slot and name of an item, a person's own items, the hair's colour."""
    import json
    with open(os.path.splitext(path)[0] + ".json", "w", encoding="utf-8") as f:
        json.dump(data, f, indent=1)


def export_item(rig, parts, who, item, **more):
    """An item's file: the skeleton (no takes: it is worn on a person's) and its meshes, and its sidecar."""
    os.makedirs(OUT, exist_ok=True)
    for o in parts:
        o.data.materials.clear()
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    for o in parts:
        o.select_set(True)
    path = os.path.join(OUT, f"human_{who}__{item}.fbx")
    for attempt in range(5):                             # (Windows holds a file just read by something else: a moment later it lets go)
        try:
            bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                                     bake_space_transform=False, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                                     use_tspace=False, add_leaf_bones=False, use_armature_deform_only=True, bake_anim=False)
            break
        except RuntimeError:
            if attempt == 4:
                raise
            time.sleep(1)
    sidecar(path, who=who, item=item, slot=ITEMS[item.split("@")[0]][0], **more)


def make_item(who, item):
    """Sculpts, bakes and exports one wardrobe item made for a person's build (its own maps: human_<who>__<item>_outfit_*).
    "<hair>@<hat>": the hairstyle as it is under that hat (cut away where the hat is: item_hair) — the wardrobe wears it
    while the hat is on (HumanWardrobe.WearHair)."""
    t0 = time.time()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = anim.FPS
    names = item.split("@")
    pieces = figure(who, names, body_too=False)
    if len(names) > 1:
        for p in pieces:
            if p.slot != ITEMS[names[0]][0]:
                for h in (p.hi if isinstance(p.hi, (list, tuple)) else [p.hi]):
                    bpy.data.objects.remove(h, do_unlink=True)
        pieces = [p for p in pieces if p.slot == ITEMS[names[0]][0]]
    size = 1024 if ITEMS[names[0]][0] in ("top", "bottom") else 512
    rig, parts, errors = assemble(pieces, f"{who}__{item}", (("outfit", size),), shapes=who == "base")   # (the base's items follow its sliders)
    hide_sculpts(pieces)
    export_item(rig, parts, who, item)
    write_report(f"{who}__{item}")
    print(f"ITEM {who} {item}: {time.time() - t0:.1f} s" + (f" WITH {errors} TOPOLOGY ERRORS" if errors else ""))
    return errors


def export(rig, parts, who):
    os.makedirs(OUT, exist_ok=True)
    # the skeleton at rest while exporting (the takes are baked from their actions all the same): a mesh with shape keys
    # gets its bind pose from the skeleton's pose of the moment — in a take's frame the game's T-pose came out of that
    # frame, the knees crossed
    if rig.animation_data:
        rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.view_layer.update()
    for o in parts:
        o.data.materials.clear()
    if STATIC:
        bpy.ops.object.select_all(action="DESELECT")
        for o in parts:
            o.select_set(True)
        bpy.ops.export_scene.fbx(filepath=STATIC, use_selection=True, axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                                 object_types={"MESH"}, use_mesh_modifiers=False, bake_anim=False, apply_scale_options="FBX_SCALE_ALL",
                                 mesh_smooth_type="FACE")
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    for o in parts:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"human_{who}.fbx"), use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=False, object_types={"ARMATURE", "MESH"},
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=False, add_leaf_bones=False,
                             use_armature_deform_only=True, bake_anim=True, bake_anim_use_all_actions=True,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    sidecar(os.path.join(OUT, f"human_{who}.fbx"), who=who, items={ITEMS[n][0]: n for n in DEFAULTS.get(who, [])},
            hair_colour=list(face.PEOPLE[who].hair_colour) if who in face.PEOPLE else [0.1, 0.08, 0.06],
            female=float(face.PEOPLE[who].face.female) if who in face.PEOPLE else 0.0,     # (where the editor's "sex" shape starts from)
            **({} if who != "base" else dict(
                params=[p[0] for p in morph.PARAMS] + morph.PAINTS + ["sex_face"],
                presets=morph.presets(BUILDS["base"], face.PEOPLE["base"].face, face.PEOPLE, BUILDS, HEIGHTS, HEIGHT_RANGE, shape.FACES))))


def write_report(stem):
    """The build's quality report (TZ 12): every part's audit — hard errors, warnings, metrics — and every clean()'s
    before/after, in Logs/human_build/<stem>.json (the build's log prints the same lines: TOPO, CLEAN)."""
    import json
    folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Logs", "human_build")
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, f"{stem}.json"), "w", encoding="utf-8") as f:
        json.dump({"audits": build.AUDITS, "cleans": build.CLEANS}, f, indent=1, default=float)
    build.AUDITS.clear()
    build.CLEANS.clear()


if __name__ == "__main__" and ITEM_ARG:
    # wardrobe items for this person: item=all — every item that is not their own (theirs are in their model)
    names = [n for n in ITEMS if n not in DEFAULTS.get(WHO, [])] if ITEM_ARG == "all" else ITEM_ARG.split(",")
    bad = sum(make_item(WHO, n) for n in names)
    print(f"DONE {WHO} items {','.join(names)}" + (f" WITH {bad} TOPOLOGY ERRORS" if bad else ""))
elif __name__ == "__main__":
    t0 = time.time()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = anim.FPS
    pieces = figure(WHO)
    print(f"SCULPTED {WHO} in {time.time() - t0:.1f} s")
    if PREVIEW:
        cols = {"AccentHead": SKIN[WHO], "BodyClothes": TINTS[WHO], "AccentBand": TEAM[WHO], "EyeDetails": (0.06, 0.06, 0.07), "Sclera": (0.9, 0.9, 0.88)}
        for p in pieces:
            p.hi.color = (*cols.get(p.part, (0.5, 0.5, 0.52)), 1)
        base, ext = os.path.splitext(PREVIEW)
        view.sheet(base + "_sculpt" + ext, [p.hi for p in pieces], shots=view.FULL)
        view.sheet(base + "_sculpt_face" + ext, [p.hi for p in pieces], shots=view.FACE + view.BUST[:1], width=460)
    rig, parts, errors = assemble(pieces, WHO, shapes=WHO == "base")   # (the person's maps: human_<who>_skin_*, human_<who>_outfit_*)
    hide_sculpts(pieces)
    acts = anim.animate(rig)
    if PREVIEW:
        previews(rig, parts, acts, WHO, PREVIEW)
    export(rig, parts, WHO)
    write_report(WHO)
    print(f"DONE {WHO} in {time.time() - t0:.1f} s" + (f" WITH {errors} TOPOLOGY ERRORS" if errors else ""))
