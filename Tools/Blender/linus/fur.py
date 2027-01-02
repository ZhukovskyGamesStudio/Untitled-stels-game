"""Linus's fur: cards grown out of the skin (body.py), each a wisp of hairs drawn hair by hair (tufts.py's sheet). Where the hair lies, how long it is
and its colour are functions of the place on the skin.

  way      from the nose back over the skull, off the cheeks out and down, along the back to the tail, down the legs, along the tail
  long     4 mm on the hands, 8 by the nose, 45 on the back, 55 on the cheeks, 70 on the tail
  layers   the wool (short, dense, dark brown), the coat (guard hairs, loosely), what stands over it
  colour   on the cards' points, how light a pale hair is there; and how grizzled: 1 where the hairs have dark roots, pale bands and black tips of their own
           (the sheet's), 0 where they are of one colour — his white, his mask, the tail's rings. From afar the grizzled coat is brown, not grey"""
import numpy as np

import body
import tufts
from body import unit

POINTS = 4                                                             # along a card


def gradient(f, p, e=0.0012):
    return unit(np.stack([f(p + o) - f(p - o) for o in np.eye(3) * e], -1))


def step(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


class Coat:
    """What grows where, for points of the skin p with normals n."""

    def __init__(self, s, p, n):
        self.s, self.p, self.n = s, p, n
        d = body.parts(s, p)
        self.d = d
        names = ("trunk", "neck", "head", "fore", "hind", "tail")
        w = np.stack([np.exp(-np.maximum(d[k], 0) / 0.012) for k in names], 1)
        w = w / w.sum(1, keepdims=True)
        self.w = dict(zip(names, w.T))
        self.h = s.to_head(p)                                           # the head's own frame
        self.hx = np.abs(self.h[:, 0])
        q = p.copy()
        q[:, 0] = np.abs(q[:, 0])
        self.q = q
        self.pt, self.nt = s.to_trunk(p), n @ s.back                    # the trunk's own frame
        # which arm each point is nearer to, and where on it
        two = [(body.along(p * (a[0], 1, 1), a[1]), a) for a in s.arms]
        mine = (two[1][0][2] < two[0][0][2])
        pick = lambda u, v: np.where(mine.reshape(-1, *[1] * (u.ndim - 1)), v, u)
        self.fore, self.fore_way = (pick(two[0][0][k], two[1][0][k]) for k in (0, 1))
        near_, looks = (pick(*[np.broadcast_to(a[k] * (a[0], 1, 1), p.shape) for _, a in two]) for k in (2, 4))
        self.fore_way = self.fore_way.copy()
        self.fore_way[:, 0] *= np.where(mine, two[1][1][0], two[0][1][0])
        self.hind, self.hind_way, _ = body.along(q, s.hind)
        self.tail, self.tail_way, self.tail_off = body.along(p, s.tail)
        self.tail_long = np.linalg.norm(np.diff(np.array(s.tail)[:, :3], axis=0), axis=1).sum()
        self.hind_way[:, 0] *= np.sign(p[:, 0])
        e = body.in_ear(s, self.h)
        self.ear = step(np.linalg.norm(e * (1, 0.45, 1), axis=1), 1.30, 1.02) * step(e[:, 2], -0.62, -0.20)
        self.ear_rim = np.hypot(e[:, 0], e[:, 2])                       # (1 at its rim)
        eye = np.c_[self.hx, self.h[:, 1:]] - s.eye_at
        self.eye = np.linalg.norm(eye, axis=1) / s.eye
        self.slit = np.where((self.eye < 0.020) & (eye @ s.eye_way > 0), body.slit(s, eye), 9.0)
        to_nose = np.c_[self.h[:, 0], np.where(self.h[:, 1] < -0.045, -0.045 + (self.h[:, 1] + 0.045) / s.muzzle, self.h[:, 1]), self.h[:, 2]] - body.NOSE
        self.nose, self.pad = np.linalg.norm(to_nose, axis=1), np.linalg.norm(to_nose / s.pad, axis=1)    # (metres off its middle; 1 on its own skin)
        m = np.where(self.h[:, 1] < -0.045, -0.045 + (self.h[:, 1] + 0.045) / s.muzzle, self.h[:, 1])
        self.mouth = np.abs(body.lip_line(s, m, self.h[:, 2])) + np.maximum(m + 0.060, 0) + np.maximum(-0.118 - m, 0)
        arm = np.linalg.norm(np.diff(np.array(s.arms[0][1])[:, :3], axis=0), axis=1).sum()
        self.hand = np.maximum(step((1 - self.fore) * arm, 0.030, 0.012) * self.w["fore"], step(q[:, 1] - s.sole[1], 0.004, -0.016) * step(q[:, 2], 0.050, 0.040) * self.w["hind"])
        # (a hand's back has short hair as far as the knuckles; its palm and fingers none)
        back = step(-(self.n * looks).sum(1), 0.0, 0.5) * step(np.linalg.norm(p - near_, axis=1), 0.034, 0.024) * self.w["fore"]
        self.bald, self.looks = self.hand * (1 - 0.85 * back), looks

    def way(self):
        n, w, x = self.nt, self.w, np.sign(self.p[:, 0])
        side = np.abs(n[:, 0])
        trunk = np.stack([0 * x, 0 * x + 1, -0.75 * side - 0.2 * (n[:, 2] < 0)], 1)
        neck = np.stack([0.25 * x * side, 0 * x + 0.8, -0.75 - 0.2 * side], 1)
        top = step(n[:, 2], 0.2, 0.8)[:, None]
        neck = neck * (1 - top) + np.array((0, 1.0, -0.25)) * top
        trunk, neck, n = trunk @ self.s.back.T, neck @ self.s.back.T, self.n
        off = self.h - body.NOSE
        cheek = step(self.hx, 0.030, 0.050) * step(self.h[:, 2], 0.020, -0.010) * step(self.h[:, 1], -0.055, -0.020)
        head = unit(off) + np.stack([0.9 * cheek * np.sign(self.h[:, 0]), 0 * x, -0.55 * cheek], 1)
        lean = np.radians(sum(self.s.ear_out) / 2)
        ear = np.stack([np.sin(lean) * np.sign(self.h[:, 0]), 0 * x, 0 * x + np.cos(lean)], 1)
        head = self.s.way(head * (1 - self.ear[:, None]) + ear * self.ear[:, None])
        d = sum(v * self.w[k][:, None] for k, v in dict(trunk=trunk, neck=neck, head=head, fore=self.fore_way + (0, 0.35, 0), hind=self.hind_way + (0, 0.35, 0), tail=self.tail_way).items())
        return unit(d - n * (d * n).sum(1, keepdims=True))

    def long(self):
        """(length, how high its end stands: a share of the length)"""
        w, s = self.w, self.s
        trunk = 0.039 + 0.004 * step(self.pt[:, 2], 0.30, 0.38)
        face = np.interp(self.nose, (0.012, 0.030, 0.055, 0.090, 0.130, 0.165), (0.0052, 0.0072, 0.0095, 0.0130, 0.0200, 0.0280))
        cheek = step(self.hx, 0.032, 0.054) * step(self.h[:, 2], 0.026, -0.004) * step(self.h[:, 1], -0.056, -0.008)
        face = face * np.interp(self.slit, (1.2, 2.3), (0.42, 1.0))
        head = face * (1 - cheek) + 0.047 * cheek
        head = head * (1 - self.ear) + np.interp(self.ear_rim, (0.45, 1.0), (0.0065, 0.0110)) * self.ear
        fore = np.interp(self.fore, (0, 0.30, 0.60, 0.85, 1), (0.040, 0.032, 0.022, 0.0120, 0.0055))
        hind = np.interp(self.hind, (0, 0.35, 0.65, 0.9, 1), (0.044, 0.036, 0.024, 0.0120, 0.0065))
        tail = np.interp(self.tail, (0, 0.12, 0.9, 1), (0.044, 0.056, 0.060, 0.050))
        tail, trunk = tail * (1 + 0.18 * s.kit), trunk * (1 + 0.08 * s.kit)
        L = trunk * w["trunk"] + 0.042 * (1 + 0.25 * s.kit) * w["neck"] + head * s.head ** 0.7 * w["head"] + fore * w["fore"] + hind * w["hind"] + tail * w["tail"]
        L = L * (1 - self.hand) + 0.0045 * self.hand
        up = 0.25 * w["trunk"] + 0.27 * w["neck"] + (0.09 + 0.10 * step(self.nose, 0.050, 0.095) + 0.20 * cheek) * w["head"] + 0.20 * w["fore"] + 0.22 * w["hind"] + 0.46 * w["tail"]
        return L, up

    def bare(self):
        """1 where no fur grows: the nose, the eyes' lids, the palms, the claws."""
        s = self.s
        lids = step(self.slit, 1.34, 1.22)
        nose = np.maximum(step(self.pad, 1.28, 1.12), 0.8 * step(self.mouth, 0.0022, 0.0010))
        under = (self.p[:, 2] < 0.012) * (self.n[:, 2] < -0.3) + (self.fore > 0.97) * ((self.n * self.looks).sum(1) * self.w["fore"] > 0.4)
        return np.clip(np.maximum(lids, nose) * self.w["head"] + under, 0, 1)

    def colour(self, rng, reach=0.0, points=POINTS):
        """(N, points, 4) down each card from its root: how light a pale hair is there, linear, and how grizzled the coat (0 … 1); `reach`: how long each card is."""
        N = len(self.p)
        reach = np.broadcast_to(reach, N)
        h, hx, p = self.h, self.hx, self.p
        t = np.linspace(0, 1, points)
        body = self.w["trunk"] + self.w["neck"]
        # the coat: dark along the back, tan on the sides, buff below; darker and paler clouds over it as hair lies thicker or thinner
        cloud = np.sin(p @ np.array((41.0, 23, 34)) + 1.7 * np.sin(p @ np.array((-29.0, 37, 31)))) * 0.5 + np.sin(p @ np.array((77.0, -58, 66)) + 2 * np.sin(p @ np.array((49.0, 71, -43)))) * 0.5
        dark = np.clip(step(np.abs(p[:, 0]), 0.120, 0.030) * step(self.nt[:, 2], 0.0, 0.7) * body, 0, 1)
        breast = step(-self.pt[:, 1], 0.090, 0.170) * step(self.nt[:, 1], 0.05, -0.55) * step(self.nt[:, 2], 0.75, 0.25) * body
        under = np.clip(step(self.nt[:, 2], -0.10, -0.70) * body + 0.9 * breast + 0.55 * step(self.fore, 0.75, 0.30) * self.w["fore"], 0, 1)
        side, back, below = np.array((0.52, 0.370, 0.250)), np.array((0.27, 0.182, 0.124)), np.array((0.58, 0.480, 0.367))
        c = side + (back - side) * dark[:, None]
        c = (c + (below - c) * under[:, None]) * (1 + 0.09 * cloud)[:, None]
        c = np.repeat(c[:, None], points, 1)
        g = np.repeat((1 - 0.72 * under)[:, None], points, 1)

        def paint(rgb, how, grizzled=0.0):
            nonlocal c, g
            how = np.clip(how if how.ndim == 2 else how[:, None], 0, 1)
            c = c * (1 - how[..., None]) + np.asarray(rgb) * how[..., None]
            g = g * (1 - how) + grizzled * how
        wander = rng.normal(0, 1, N)
        # the face: a dark grizzled crown, white over the eyes and down the cheeks, the black patches, the muzzle's white with a dark line on it
        inhead, kit = self.w["head"], self.s.kit
        black, white = (0.0085, 0.0066, 0.0062), (0.70, 0.655, 0.588)
        z, y = h[:, 2] + 0.0012 * wander, h[:, 1]
        crown = step(z, 0.012, 0.034)
        paint((0.60, 0.470, 0.335), inhead * (1 - crown), 0.50)
        paint((0.33, 0.232, 0.168), inhead * crown, 1.0)
        brow = np.exp(-((z - (0.0295 + kit * (0.0065 * step(hx, 0.034, 0.012) - 0.0010) - 0.62 * np.maximum(hx - 0.030, 0))) / 0.0078) ** 2) * step(hx, 0.007, 0.015) * step(y, -0.008, -0.028)
        brow = np.maximum(brow, np.exp(-((z + 0.002 + 0.60 * (hx - 0.052)) / 0.012) ** 2) * step(hx, 0.047, 0.055) * step(y, 0.022, -0.006))
        paint(white, 1.15 * brow * inhead, 0.12)
        paint(white, step(self.nose, 0.066, 0.050) * step(z, 0.006, -0.004) * inhead)
        paint(white, step(hx, 0.027, 0.021) * step(z, -0.006, 0.002) * step(z, 0.036, 0.028) * step(y, -0.022, -0.036) * inhead)           # down both sides of the bridge
        paint((0.65, 0.569, 0.460), step(self.nose, 0.090, 0.066) * step(z, -0.002, -0.012) * inhead, 0.1)
        paint(white, 0.85 * step(z, -0.030, -0.038) * step(y, -0.030, -0.050) * inhead, 0.1)
        # (the mask: one drop from the eye out and down over the cheek)
        u = np.clip(((hx - 0.0290) * 0.0340 + (z - 0.0030) * -0.0270) / (0.0340 ** 2 + 0.0270 ** 2), 0, 1)
        patch = np.hypot(hx - 0.0290 - 0.0340 * u, z - 0.0030 + 0.0270 * u) / (0.0190 - 0.0035 * u) + 0.05 * wander
        patch = np.minimum(patch, self.eye / 0.0205)
        paint(black, step(patch, 1.10, 0.90) * step(y, 0.018, 0.004) * inhead)
        line = step(hx + 0.0006 * wander, 0.0085 + 0.010 * crown, 0.0050 + 0.003 * crown) * step(z, -0.016, -0.009) * step(z, 0.060, 0.030) * step(y, -0.006, -0.026)
        paint((0.0120, 0.0092, 0.0084), 0.97 * line * inhead, 0.25)
        paint((0.030, 0.022, 0.019), 0.9 * step(self.mouth + 0.0004 * wander, 0.0036, 0.0016) * inhead)
        # the ears: pale rims, dark behind and within
        paint((0.060, 0.045, 0.034), 0.9 * self.ear * inhead, 0.3)
        paint((0.65, 0.564, 0.433), self.ear * step(self.ear_rim + 0.05 * wander, 0.66, 0.86) * inhead, 0.1)
        # the legs darken down to the hands
        paint((0.085, 0.065, 0.050), 0.80 * step(self.fore, 0.55, 0.95) * self.w["fore"], 0.6)
        paint((0.085, 0.065, 0.050), 0.80 * step(self.hind, 0.70, 0.98) * self.w["hind"], 0.6)
        # the tail: dark rings, each with a soft side, and a dark tip
        intail = step(self.tail, 0.03, 0.10) * self.w["tail"]
        run = self.tail[:, None] + t[None] * (reach * 0.85 / self.tail_long)[:, None] + (0.010 * wander)[:, None]
        turn = (run * 5.2 + 0.02) % 1.0
        ring = np.maximum(step(np.abs(turn - 0.5), 0.29, 0.17), step(run, 0.90, 0.96))
        paint((0.52, 0.350, 0.200), 0.95 * intail, 0.45)
        paint((0.022, 0.0155, 0.012), 0.96 * intail[:, None] * ring, 0.0)
        # (hardly any wisp is darker than the one beside it: the coat's life is its hairs', wisps of different shades are a mess)
        own = np.exp(rng.normal(0, 1, N)[:, None] * (0.03 + 0.05 * g))
        return np.concatenate([c * np.clip(own, 0.75, 1.3)[..., None], g[..., None]], -1)


# the layers: how many cards deep each lies, a card's width by its length, how much of the coat's length it has, how high it stands, how far its hairs curl (radians)
LAYERS = (("wool", 1.5, 0.70, 0.46, 0.75, 0.10), ("coat", 3.9, 0.29, 0.98, 0.92, 0.10), ("over", 0.7, 0.26, 1.08, 1.30, 0.20))


def whiskers(s, seed=3):
    """Lines of (points, girth): the long ones off the whiskers' pads in rows, a few over each eye."""
    rng, out = np.random.default_rng(seed), []
    for sign in (1, -1):
        rows = [((0.0150, -0.108 + 0.0075 * i, -0.0215 - 0.0045 * j + 0.0012 * i), 0.050 + 0.011 * i + rng.uniform(-0.006, 0.006), (0.92, -0.50 + 0.24 * i, 0.20 - 0.24 * j)) for j in range(3) for i in range(4 if j < 2 else 3)]
        rows += [((0.0200 + 0.005 * i, -0.064 + 0.004 * i, 0.0270), 0.034, (0.34 + 0.2 * i, -0.50, 0.80)) for i in range(2)]
        for at, L, way in rows:
            at = np.array(at) * (1, 1, 1)
            if at[1] < -0.045:
                at[1] = -0.045 + (at[1] + 0.045) * s.muzzle
            w = unit(np.array(way) + rng.normal(0, 0.06, 3))
            t = np.linspace(0, 1, 9)[:, None]
            p = at + w * L * t + np.array((0.0, 0.30, -0.26)) * L * t ** 2
            out.append((s.from_head(p * (sign, 1, 1)), 0.00042 * (1 - 0.8 * t[:, 0])))
    return out


# how many cards against a full coat and how much wider each is, by the distance he is seen from: on the face, and on the rest (whose skin has the coat's colours)
LEVELS = (((0.90, 1.05), (0.62, 1.30)), ((0.45, 1.50), (0.40, 1.65)), ((0.13, 2.9), (0.11, 3.3)))
# how much light comes down to the roots of a layer's cards, and how much there is at the tips of all
LIT, TIPS = {"wool": 0.38, "coat": 0.72, "over": 0.84}, 0.86


def scattered(rng, v, f, n, many):
    """Points over triangles, `many(p, n)` a square metre."""
    a, b, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]
    area = 0.5 * np.linalg.norm(np.cross(b - a, c - a), axis=1)
    mid = (a + b + c) / 3
    count = rng.poisson(many(mid, unit(n[f].mean(1))) * area)
    i = np.repeat(np.arange(len(f)), count)
    r = np.sqrt(rng.random(len(i)))[:, None]
    s = rng.random(len(i))[:, None]
    p = a[i] * (1 - r) + b[i] * r * (1 - s) + c[i] * r * s
    q = unit(n[f[i, 0]] * (1 - r) + n[f[i, 1]] * r * (1 - s) + n[f[i, 2]] * r * s)
    return p, q


def grown(s, f, v, tri, n, seed=7, level=0, press=None, under=None):
    """The whole coat at one of LEVELS: (points, faces, uv, colours, normals, roots, cards). `f`: the skin's field; `press(p)`: how flat it lies (0 … 1) under a strap;
    `under(p)`: where it grows not at all. `cards`: for the game's shader (Stealth/Hair), which side of its card a point is on (-1 … 1, the way its picture
    runs) and how much of the light reaches it (LIT at the roots, TIPS at the ends)."""
    near, far = LEVELS[level]
    rng = np.random.default_rng(seed)
    out = []
    for layer, deep, wide_, share, lift, curl in LAYERS:
        wool = layer == "wool"
        points = POINTS - 1 if wool or level else POINTS               # (what lies under the rest bends less finely)

        def by_face(c):
            face = np.maximum(step(c.nose, 0.190, 0.120) * c.w["head"], 0.7 * step(c.nose, 0.190, 0.130) * c.w["neck"])
            return [b + (a - b) * face for a, b in zip(near, far)]

        def breadth(L):
            return np.clip(L * wide_ * np.interp(L, (0.012, 0.040), (1.30, 1.0)), 0.0016, 0.0165 if wool else 0.0130)

        def density(p, q):
            c = Coat(s, p, q)
            L = c.long()[0] * share
            many, wider = by_face(c)
            return many * deep / (breadth(L) * wider * L * 0.62) * (1 - c.bare()) * (1 - 0.94 * c.bald) * (0.25 + 0.75 * step(L, 0.003, 0.007))
        p, q = scattered(rng, v, tri, n, density)
        if under is not None:
            keep = ~under(p)
            p, q = p[keep], q[keep]
        if press is not None:                                         # (no loose hair through a strap or the kerchief: right under it only the wool, beside it the coat, both flat)
            keep = press(p) < (9 if wool else 0.80 if layer == "coat" else 0.35)
            p, q = p[keep], q[keep]
        c = Coat(s, p, q)
        N = len(p)
        L, up = c.long()
        L = L * share * rng.uniform(0.86, 1.12, N)
        w = breadth(L) * by_face(c)[1] * rng.uniform(0.80, 1.20, N)
        way = c.way()
        turn = (0.10 * np.sin(p @ np.array((38.0, 27, 21)) + 1.5 * np.sin(p @ np.array((-23.0, 31, 35)))) + rng.normal(0, 0.055, N))[:, None]
        way = unit(way * np.cos(turn) + np.cross(q, way) * np.sin(turn))
        down = press(p)[:, None] if press is not None else 0.0
        H = (up * lift * rng.uniform(0.80, 1.20, N))[:, None] * (1 - 0.93 * down)
        # each step goes along the skin and settles at its own height over it: a hair does not enter the next fold
        X = [p - q * 0.0006]
        at, m, d, bend = p, q, way, (rng.normal(0, curl, N) / (points - 1))[:, None]
        for k in range(1, points):
            t = k / (points - 1)
            d = unit(d * np.cos(bend) + np.cross(m, d) * np.sin(bend))
            go = at + d * (L / (points - 1))[:, None]
            m2 = gradient(f, go)
            high = L[:, None] * H * (1 - (1 - t) ** 1.7) + 0.0006
            go = go + m2 * np.clip(high - f(go)[:, None], -0.006, 0.014)
            d = unit(go - at)
            at, m = go, m2
            X.append(go)
        X = np.stack(X, 1)
        colour = c.colour(rng, L, points)
        along = unit(np.gradient(X, axis=1))
        out_ = np.stack([q] * points, 1)
        out_ = unit(out_ - along * (out_ * along).sum(-1, keepdims=True))
        side = np.cross(along, out_)
        roll = rng.normal(0, 0.14, N)[:, None, None]
        side = side * np.cos(roll) + out_ * np.sin(roll)
        half = (w / 2)[:, None, None]
        V = np.stack([X - side * half, X + side * half], 2).reshape(-1, 3)
        # the drawing nearest in size: its hairs stay as thick as a raccoon's
        kind = np.where(L < 0.0185, "face", np.where(L < 0.033, "mid", "body")) if not wool else np.full(N, "wool")
        names = {k: tufts.names(k, layer == "over") for k in ("face", "mid", "body", "wool")}
        area = np.array([tufts.AREAS[names[k][rng.integers(len(names[k]))]] for k in kind])
        flip = rng.random(N) < 0.5
        u0, u1 = np.where(flip, area[:, 2], area[:, 0]), np.where(flip, area[:, 0], area[:, 2])
        t = np.linspace(0, 1, points)[None]
        y = area[:, 1:2] + (area[:, 3:] - area[:, 1:2]) * t
        U = np.stack([np.stack([np.repeat(u0[:, None], points, 1), y], -1), np.stack([np.repeat(u1[:, None], points, 1), y], -1)], 2).reshape(-1, 2)
        C = np.repeat(colour, 2, axis=1).reshape(-1, 4)
        # (lit as the coat's round, not as a card of its own: every card with a way of its own to the light is a scale)
        M = np.repeat(unit(np.stack([q] * points, 1) + 0.30 * along * np.linspace(0, 1, points)[None, :, None]), 2, axis=1).reshape(-1, 3)
        i = (np.arange(N)[:, None] * points + np.arange(points - 1)[None]).ravel() * 2
        F = np.stack([i, i + 1, i + 3, i + 2], 1)
        across = np.where(flip, 1.0, -1.0)[:, None, None] * np.array((1.0, -1.0))[None, None]
        lit = TIPS * (LIT[layer] + (1 - LIT[layer]) * np.linspace(0, 1, points))[None, :, None]
        K = np.stack(np.broadcast_arrays(across, lit), -1)
        K = np.broadcast_to(K, (N, points, 2, 2)).reshape(-1, 2)
        out.append((V, F, U, C, M, np.repeat(p, points * 2, axis=0), K))
        print(f"FUR {layer} {N} cards {len(F) * 2} triangles")
    base = np.cumsum([0] + [len(o[0]) for o in out])
    return [np.concatenate([o[k] + (base[j] if k == 1 else 0) for j, o in enumerate(out)]) for k in range(7)]


DEEP = 0.72                                                            # how light the short coat is where long hair lies over it, against one in the open


def plush(s, f, v, tri, n, under=None, seed=11, wide=0.0010):
    """The short coat baked onto his skin: small flat locks, each a pointed blade of three triangles lying on it: (points, triangles, colours)."""
    rng = np.random.default_rng(seed)
    def density(p, q):
        c = Coat(s, p, q)
        return 2.4 / (wide * np.clip(c.long()[0], 0.004, 0.019) * 0.7) * (1 - c.bare()) * (1 - np.clip(c.bald * 1.1, 0, 1))
    p, q = scattered(rng, v, tri, n, density)
    if under is not None:
        keep = ~under(p)
        p, q = p[keep], q[keep]
    c = Coat(s, p, q)
    N = len(p)
    L = np.clip(c.long()[0], 0.004, 0.019) * rng.uniform(0.7, 1.3, N)
    way = c.way()
    # where long hair lies over it, it is that hair's own shade between the locks: combed as they are, plain, a little darker (sharp and pale, each gap in the coat was a spot)
    long = step(c.long()[0], 0.016, 0.026)
    # locks lean together: the turn is a wander over the skin with a little of each one's own
    turn = ((0.30 - 0.20 * long) * np.sin(p @ np.array((95.0, 61, 40)) + 2 * np.sin(p @ np.array((-50.0, 83, 71)))) + rng.normal(0, 1, N) * (0.20 - 0.13 * long))[:, None]
    way = unit(way * np.cos(turn) + np.cross(q, way) * np.sin(turn))
    high = rng.uniform(0.0003, 0.0022, N)[:, None] * (1 - 0.45 * long[:, None])
    roll = rng.normal(0, 0.45, N)[:, None] * (1 - 0.6 * long[:, None])
    side = np.cross(way, q)
    side = side * np.cos(roll) + q * np.sin(roll)
    half = (wide * rng.uniform(0.6, 1.5, N) / 2)[:, None]
    a, b = p + way * (L * 0.45)[:, None], p + way * L[:, None]
    a, b = a + gradient(f, a) * (high - f(a)[:, None]), b + gradient(f, b) * (high * 0.9 + 0.0003 - f(b)[:, None])
    V = np.stack([p + q * high * 0.25 - side * half, p + q * high * 0.25 + side * half, a - side * half, a + side * half, b], 1)
    C = c.colour(rng, L, 3)
    # (grizzled, a lock has a light of its own down its length, as the sheet's hairs)
    own = np.stack([tufts.band(rng, np.array((0.15, 0.55, 0.92))) for _ in range(N)]) * 0.8
    light = own * C[..., 3] + np.array((0.7, 0.85, 1.0)) * (1 - C[..., 3])
    plain = light.mean() * DEEP
    C = C[..., :3] * (light + (plain + 0.35 * (light - light.mean()) - light) * long[:, None])[..., None]
    C = C[:, (0, 0, 1, 1, 2)]
    i = np.arange(N)[:, None] * 5
    F = np.concatenate([i + np.array(t) for t in ((0, 1, 3), (0, 3, 2), (2, 3, 4))])
    return V.reshape(-1, 3), F, C.reshape(-1, 3)


def whisker_cards(s):
    """The whiskers as ribbons of a mesh of their own, `(points, faces, uv, cards, the way each runs, where each rides)`: lines with next to no breadth, which the game's shader widens to the
    whisker's own (0.5 mm across at the root), or to a pixel, paler by as much (Stealth/Hair, _Thin) — thinner than a pixel, a ribbon is drawn as a row of dots.
    `cards`: the side (-1, 1) and the half-width in millimetres; the mesh's normals are the way it runs, by which the shader turns it to the eye."""
    u0, v0, u1, v1 = tufts.AREAS["line"]
    out = []
    for pts, girth in whiskers(s):
        t = np.linspace(0, 1, len(pts))
        d = unit(np.gradient(pts, axis=0))
        side = unit(np.cross(d, (0.1, 0.2, 1.0))) * 1e-5                   # (not none: an importer may drop such faces)
        V = np.stack([pts - side, pts + side], 1).reshape(-1, 3)
        U = np.stack([np.c_[u0 + (u1 - u0) * t, np.full(len(t), v0)], np.c_[u0 + (u1 - u0) * t, np.full(len(t), v1)]], 1).reshape(-1, 2)
        K = np.stack([np.c_[np.full(len(t), -1.0), girth * 600], np.c_[np.full(len(t), 1.0), girth * 600]], 1).reshape(-1, 2)
        i = np.arange(len(pts) - 1) * 2
        out.append((V, np.stack([i, i + 1, i + 3, i + 2], 1), U, K, np.repeat(d, 2, axis=0), np.repeat(pts[:1], len(V), 0)))
    base = np.cumsum([0] + [len(o[0]) for o in out])
    return [np.concatenate([o[k] + (base[j] if k == 1 else 0) for j, o in enumerate(out)]) for k in range(6)]
