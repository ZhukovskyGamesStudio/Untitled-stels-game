"""What every painted garment shares: seams, threads, knitted ribs, the wash, the wear of a fold's crest, dirt by where the cloth hangs."""
import numpy as np

from maths import bump, step
from texel import dots, hexed, noise, stitches

DUST, MUD, GREASE = hexed("8d7f6b"), hexed("5a4a38"), hexed("1d1a16")
# a mesh's pieces (as tailor.py numbers them)
BODY, NECK, CORDS, TEE, SHIRT, COLLAR, LANYARD, BADGE = range(8)
BELT, BUCKLE, CABLE = 1, 2, 3


def seam(s, d, run, on, groove=0.0010, wide=0.0016, pucker=0.0004, seed=0):
    """A seam along d = 0 where `on`: the groove, the allowance under the cloth beside it, the thread's pull."""
    near = on * bump(d, 0.012)
    s.height += on * (0.0005 * step(d, 0.0005, 0.002) * (1 - step(d, 0.008, 0.011)) - groove * bump(d, wide))
    s.height += pucker * near * noise(np.stack([run, d * 0.25], 1), 0.009, 900 + seed, 2)
    s.shade(1 - 0.45 * on * bump(d, wide * 0.8))


def thread(s, k, colour, high=0.0004):
    s.paint(k * 0.92, colour, 0.25)
    s.height += high * k


def ribs(s, on, across, pitch=0.0043, high=0.0008):
    """A knitted rib: rounded cords with narrow valleys."""
    t = np.abs(np.cos(np.pi * across / pitch))
    s.height += on * high * t ** 0.7
    s.shade(1 - 0.38 * on * (1 - step(t, 0.05, 0.55)))


class Cloth:
    """One cloth of a garment (`k`: where it is) with the coordinates its paint goes by."""

    def __init__(self, s, k, c, u=None, v=None, seed=0):
        self.s, self.k, self.c, self.seed = s, np.asarray(k), c, seed
        self.at = s.co                                                     # (dirt goes by where the cloth hangs, not by where it was cut)
        self.inside = s.inner > 0.5
        self.out = self.k & ~self.inside
        u, v = c.u if u is None else u, c.v if v is None else v
        part = c.panel() * 0.7 if hasattr(c, "panel") else 0
        self.flat = np.stack([u, v], 1) + np.asarray(part * 1.0)[..., None]
        self.big, self.mid = noise(self.at, 0.16, seed + 1, 4), noise(self.at, 0.035, seed + 2, 4)
        self.crest = np.clip(s.crest / 0.0045, -1, 1)
        self.up = np.clip(s.n[:, 2], 0, 1)
        self.lie = bump(s.N[:, 2], 0.55)                                   # (a pattern that runs down the cloth lies flat on a shoulder: no streaks there)

    def noise(self, size, seed, octaves=3, rough=0.6):
        return noise(self.flat, size, self.seed + seed, octaves, rough)

    def wash(self, base, pale, smooth=0.15, fade=0.75, crests=0.5, valleys=0.34):
        """The colour, paler where sun and wash took it (what lies flat, the folds' crests), darker in the folds."""
        s, k = self.s, self.k
        f = 0.5 + 0.5 * noise(self.at + 5, 0.30, self.seed + 3, 3)
        s.paint(k, hexed(base) * (1 + 0.15 * self.big)[:, None], smooth, 0.0)
        s.paint(k * np.clip(fade * self.up * f + crests * np.clip(self.crest, 0, 1) * (0.5 + f), 0, 0.75), hexed(pale))
        s.shade(1 - valleys * k * np.clip(-self.crest, 0, 1))

    def weave(self, wide=0.0011, long=0.0034, shade=0.07, high=0.00008, seed=4):
        """Threads both ways."""
        a = (self.noise((wide, long), seed, 2) + self.noise((long, wide), seed + 1, 2)) * self.lie
        self.s.shade(1 + self.k * shade * a)
        self.s.height += self.k * high * a
        return a

    def creases(self, high, where=1.0, size=0.034, seed=15):
        """What drying and sitting pressed into thin cloth: short sharp ridges every way, their crests rubbed pale."""
        s, out_ = self.s, 0
        p = self.at + 0.010 * np.stack([noise(self.at, 0.05, self.seed + seed + 9 + i, 2) for i in range(3)], 1)
        for i, (wide, amount) in enumerate(((size, 1.0), (size * 0.5, 0.45))):
            r = np.abs(noise(p, (wide, wide, wide * 0.6), self.seed + seed + i, 2, 0.45))
            out_ = out_ + amount * (1 - step(r, 0.0, 0.42)) ** 2 * np.clip(0.35 + 0.8 * noise(self.at, 0.09, self.seed + seed + 5 + i, 2), 0, 1)
        k = self.k * where * out_
        s.height += high * k
        s.shade(1 + 0.10 * k)

    def sewn(self, d, run, on, rows=(), colour=None, groove=0.0010, long=0.0034, thick=0.0010, high=0.0005, seed=0):
        """A seam where d = 0 with rows of stitches beside it."""
        on = (self.k & on & (np.abs(d) < 0.05)).astype(float)
        seam(self.s, d, run, on, groove, seed=self.seed + seed)
        for r in rows:
            thread(self.s, on * stitches(d, run, r, long, thick, 0.0008), colour, high)

    def patch(self, d, on, high=0.0011, rows=(-0.0020, -0.0075), run=None, colour=None, dark=0.5, long=0.0034):
        """What is sewn on (d < 0): its edge standing `high` out of the cloth, stitched down."""
        s, on = self.s, (self.out & on & (np.abs(d) < 0.12)).astype(float)
        s.height += on * high * (1 - step(d, -0.0006, 0.0008))
        s.shade(1 - dark * on * step(d, 0, 0.0008) * (1 - step(d, 0.0012, 0.0042)))
        s.shade(1 + 0.25 * on * bump(d + 0.0008, 0.0010))
        for r in rows:
            thread(s, on * stitches(d, run, r, long, 0.0010, 0.0008), colour, 0.0004)

    def button(self, x, z, colour, r=0.0055, holes=4, metal=0.0, gloss=0.45, on=True, pull=0.12):
        """A button sewn on at x = z = 0."""
        s, on = self.s, self.out & on
        d = np.hypot(x, z)
        lid = on * (1 - step(d, r - 0.0004, r + 0.0004))
        s.shade(1 - 0.55 * on * step(d, r - 0.0002, r + 0.0004) * (1 - step(d, r + 0.0006, r + 0.0034)))
        s.paint(lid, hexed(colour) * (1 + 0.10 * self.mid)[:, None], gloss, metal)
        s.height += 0.0016 * lid + 0.0005 * on * bump(d - r * 0.86, 0.0007)
        if holes:
            a = np.arctan2(z, x)
            e = np.hypot(d - r * 0.30, d * ((a / (2 * np.pi) * holes + 0.5) % 1 - 0.5) * 2 * np.pi / holes)
            s.paint(lid * (1 - step(e, r * 0.10, r * 0.17)), hexed("15120f"), 0.2, 0.0)
        s.height += pull * 0.004 * on * bump(d, 0.018) * np.sin(np.arctan2(z, x) * 7 + 1) * (d > r)

    def zip(self, x, on, teeth="77736a", tape="1c1c1e", tab=None, z=None):
        """A zip along x = 0: its teeth, the tapes, the pull `tab` along z."""
        s, on = self.s, (self.out & on).astype(float)
        s.paint(on * (1 - step(np.abs(x), 0.0075, 0.0080)), hexed(tape), 0.2)
        s.height -= 0.0008 * on * (1 - step(np.abs(x), 0.0070, 0.0095))
        s.shade(1 - 0.45 * on * bump(np.abs(x) - 0.0088, 0.0012))
        t = np.abs(((z + np.where(x > 0, 0.0016, 0)) / 0.0032) % 1 - 0.5) * 2
        tooth = on * (1 - step(np.abs(x), 0.0026, 0.0032)) * step(t, 0.25, 0.5)
        s.paint(tooth, hexed(teeth), 0.5, 0.9)
        s.height += 0.0010 * tooth
        if tab is not None:
            pull = on * (np.abs(x + 0.10 * (z - tab)) < 0.0040) * step(tab - z, -0.0005, 0.0005) * (1 - step(tab - z, 0.0265, 0.0275))
            s.paint(pull, hexed("8b877d"), 0.52, 1.0)
            s.height += 0.0022 * pull

    def pills(self, where, much=0.55, seed=20):
        p, own = dots(self.flat, 0.0058, 0.0014, self.seed + seed, 0.75)
        p = self.k * step(p, 0.15, 0.6) * (own < much * np.clip(where, 0.08, 1))
        self.s.height += 0.00028 * p
        self.s.shade(1 + 0.10 * p)

    def dirt(self, where, colour="77705f", most=0.42, seed=30):
        """Dust and grime, thicker on the folds' crests: `where` 0–1."""
        speck = noise(self.at, 0.007, self.seed + seed, 4, 0.8)
        a = np.clip(0.45 + 0.55 * noise(self.at, 0.075, self.seed + seed + 1, 4, 0.6) + 0.45 * speck, 0, 1.2) * np.clip(where, 0, 1)
        self.s.paint(self.k * np.clip(a * (0.55 + 0.45 * self.crest), 0, most), hexed(colour), 0.1)

    def spill(self, x, z, r, dark=0.34, seed=40, on=True):
        """A stain that dried: darker, darkest along its edge."""
        d = 1.15 - np.hypot(x, z) / r + 0.55 * noise(self.at, r * 0.55, self.seed + seed, 4, 0.65)
        self.s.shade(1 - dark * self.out * on * (step(d, 0.0, 0.5) * 0.7 + 0.5 * bump(d - 0.12, 0.10)))


class On:
    """Plain coordinates where a piece is not cut by a pattern (a collar, a belt): metres along, metres across."""

    def __init__(self, u, v):
        self.u, self.v = u, v


def tshirt(s):
    """What shows of the T-shirt at the neck: grey-white cotton, sweated yellow at its rib."""
    shirt, down, at = s.piece == TEE, s.cut[:, 1], s.co
    s.paint(shirt, hexed("a59d8c") * (1 + 0.10 * noise(at, 0.03, 53, 4) + 0.05 * noise(at, 0.0013, 4, 3, 0.8))[:, None], 0.14, 0.0)
    ribs(s, shirt * (1 - step(down, 0.0165, 0.0180)), s.cut[:, 0], 0.0024, 0.0004)
    s.shade(1 - 0.40 * shirt * bump(down - 0.0180, 0.0010))
    s.paint(shirt * np.clip(0.50 * step(0.022 - down, 0, 0.022) + 0.25 * noise(at, 0.02, 54, 4), 0, 0.6), hexed("6d5d45"), 0.16)
