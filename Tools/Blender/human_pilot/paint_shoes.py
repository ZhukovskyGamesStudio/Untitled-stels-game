"""The shoes painted, each its own make and its own wear (their shapes: shoes.py)."""
import numpy as np

import shoes
from cloths import thread
from maths import bump, step
from texel import hexed, noise, stitches

SOLE, UPPER, TONGUE, SOCK, LACES = range(5)


class Look:
    """A shoe's texels: its own coordinates and the noises its wear goes by."""

    def __init__(self, s, kind):
        self.s, self.make = s, shoes.KINDS[kind]()
        self.p, self.k = s.on_it, s.piece
        self.x, self.y, self.z = self.p.T
        self.m = self.x - self.make.middle(self.y)
        self.up = self.z - self.make.spring(self.y)
        self.big, self.mid, self.fine = noise(self.p, 0.05, 91, 4), noise(self.p, 0.012, 92, 4), noise(self.p, 0.0022, 93, 3, 0.7)
        self.crest = np.clip(s.crest / 0.0010, -1, 1)
        self.out = self.make.closed(self.p) > -0.0030                      # (the upper's outside)
        self.run = np.where(np.abs(s.N[:, 1]) > 0.6, self.x, self.y) + 0.5 * self.z

    def rubber(self, colour, dirt="6b5d49", edge=0.012, under="4a4238", smooth=0.34):
        """A sole: its side scuffed and dirty near the ground, its underside black with it."""
        s, sole, mid, big, up = self.s, self.k == SOLE, self.mid, self.big, self.up
        s.paint(sole, hexed(colour) * (1 + 0.07 * big + 0.05 * mid)[:, None], smooth, 0.0)
        side = sole & (s.N[:, 2] > -0.6)
        s.paint(side * np.clip(0.55 * step(edge - up, 0, 0.010) + 0.55 * step(mid + 0.6 * big, 0.15, 1.0), 0, 0.85), hexed(dirt), 0.2)
        s.paint(sole * step(noise(np.stack([self.x + self.y, self.z * 5], 1), (0.03, 0.006), 94, 3), 0.8, 1.1) * 0.6, hexed("3a332a"))
        s.paint(sole & (s.N[:, 2] <= -0.6), hexed(under) * (1 + 0.2 * mid)[:, None], 0.25)

    def hide(self, colour, smooth, grain=0.0016, cracks=0.0):
        """Leather over the whole upper: its pores, its creases dark, their ridges rubbed."""
        s, k = self.s, self.k == UPPER
        pores = np.abs(noise(self.p, grain, 111, 3, 0.6))
        s.paint(k, hexed(colour) * (1 + 0.14 * self.big + 0.10 * self.mid)[:, None], smooth, 0.0)
        s.height -= k * 0.00007 * (1 - step(pores, 0.0, 0.2))
        s.shade(1 - 0.10 * k * (1 - step(pores, 0.0, 0.16)))
        if cracks:
            c = np.abs(noise(self.p, 0.0045, 112, 3, 0.65))
            s.shade(1 - cracks * k * (1 - step(c, 0.0, 0.10)) * step(self.crest, -0.3, 0.6))
            s.height -= k * 0.00015 * (1 - step(c, 0.0, 0.12))

    def lined(self, colour):
        s = self.s
        s.paint((self.k == UPPER) & ~self.out, hexed(colour) * (1 + 0.1 * self.fine)[:, None], 0.12)

    def panel(self, d, colour=None, gloss=0.2, rows=(0.0021, 0.0044), tint="8f8a7e", nap=0.0, high=0.0):
        """A piece sewn over the upper (d > 0), its edge dark, its rows of stitches."""
        s, on = self.s, ((self.k == UPPER) & self.out).astype(float)
        s.shade(1 - 0.5 * on * bump(d + 0.0012, 0.0012))
        if colour:
            s.paint(on * step(d, -0.0004, 0.0003), hexed(colour) * (1 + nap * noise(self.p, 0.004, 95, 4, 0.7) + 0.06 * self.fine)[:, None], gloss)
        s.height += high * on * step(d, -0.0004, 0.0004)
        for r in rows:
            thread(s, on * stitches(d, self.run, r, 0.0024, 0.0008, 0.00055), hexed(tint), 0.0002)

    def worn(self, pale, dark="2f2820", mud="5b4d3a", scuffs="8b8375", much=1.0, low=0.050):
        """Creases dark with dirt, ridges rubbed bare, the toe scuffed, mud from the ground up."""
        s, on = self.s, (self.k == UPPER) & self.out
        s.paint(on * np.clip(-self.crest, 0, 1) * 0.75, hexed(dark), 0.2)
        s.paint(on * np.clip(self.crest, 0, 1) * 0.35, hexed(pale), 0.4)
        scuff = np.clip(noise(self.p, (0.02, 0.006, 0.006), 96, 4, 0.7) * 1.2 - 0.25, 0, 1) * (step(-self.y, 0.12, 0.18) + 0.45 * step(self.y, 0.05, 0.08) + 0.15)
        s.paint(on * np.clip(much * scuff, 0, 0.8), hexed(scuffs), 0.15)
        s.paint((on | (self.k == TONGUE)) * np.clip(step(low - self.z, 0, 0.028) * (0.55 + 0.6 * self.mid) + 0.35 * step(self.big, 0.1, 1.0), 0, 0.75) * min(much, 1.0), hexed(mud), 0.12)

    def laced(self, tongue, sock, lace, metal="77716a", ring=0.0040):
        """Eyelets, the tongue, the sock, the laces."""
        s, p, k, x, y, z, m, big, fine = self.s, self.p, self.k, self.x, self.y, self.z, self.m, self.big, self.fine
        for pair in self.make.eyelets():
            for e, n in pair:
                r = np.linalg.norm(p - e, axis=1)
                s.paint((k == UPPER) * (1 - step(r, ring, ring + 0.0006)), hexed(metal), 0.5, 1.0)
        knit = noise(np.stack([m, z + y], 1), (0.0012, 0.004), 97, 2)
        s.paint(k == 2, hexed(tongue) * (1 + 0.10 * knit + 0.08 * big)[:, None], 0.12)
        a = np.arctan2(m, -(y - 0.022))
        s.paint(k == 3, hexed(sock) * (1 + 0.10 * fine)[:, None], 0.1)
        s.height += (k == 3) * 0.0006 * np.abs(np.cos(a * 34))
        s.shade(np.where(k == 3, 0.75 + 0.35 * np.abs(np.cos(a * 34)), 1.0))
        weave = np.abs(np.sin((x + y + z) * 1900)) * np.abs(np.sin((x - y - z) * 1900))
        s.paint(k == 4, hexed(lace) * (0.70 + 0.30 * weave + 0.14 * noise(p, 0.012, 98))[:, None], 0.14)
        s.height += (k == 4) * 0.0002 * weave
        s.paint((k == 4) * np.clip(0.5 * noise(p, 0.02, 99, 3), 0, 0.5), hexed("574c3c"))


def sneakers(s):
    """Old trainers: once white leather, grey suede over the toe, the heel and the stays, yellowed rubber."""
    w = Look(s, "sneakers")
    p, k, big, mid, fine, up, make = w.p, w.k, w.big, w.mid, w.fine, w.up, w.make
    w.rubber("b5a98c")
    s.paint((k == SOLE) * step(up, 0.0055, 0.006) * bump(up - 0.0187, 0.0011) * 0.8, hexed("6d3b33"), 0.3)
    s.paint((k == SOLE) * bump(up - 0.0062, 0.0012) * 0.8, hexed("2c251d"))
    s.paint(k == UPPER, hexed("a8a295") * (1 + 0.05 * big + 0.06 * mid + 0.03 * fine)[:, None], 0.36)
    s.height += (k == UPPER) * (0.00010 * fine + 0.00008 * mid)
    stay, toe, heel, stripe = make.panels(p)
    for d, colour, gloss, rows in ((stay, "4c4a49", 0.14, (0.0021, 0.0044)), (toe, "4c4a49", 0.14, (0.0021, 0.0044)), (heel, "4c4a49", 0.14, (0.0021, 0.0044)), (stripe, "39465c", 0.30, (0.0021,))):
        w.panel(d, colour, gloss, rows, nap=0.16)
    w.lined("4d4a45")
    w.worn("b9b3a6")
    w.laced("6d6a64", "2e2f33", "a89f8b")


def red_sneakers(s):
    """Red canvas plimsolls: the canvas faded and frayed at the toe's bend, cream rubber gone brown, a cracked toe cap."""
    w = Look(s, "red_sneakers")
    p, k, big, mid, fine, up = w.p, w.k, w.big, w.mid, w.fine, w.up
    w.rubber("bdb294", "75654c")
    s.paint((k == SOLE) * bump(up - 0.0205, 0.0010) * 0.85, hexed("7a2d27"), 0.3)
    s.paint((k == SOLE) * bump(up - 0.0040, 0.0010) * 0.8, hexed("2c251d"))
    weave = noise(np.stack([w.run, w.z], 1), (0.0010, 0.0030), 121, 2) + noise(np.stack([w.run, w.z], 1), (0.0030, 0.0010), 122, 2)
    s.paint(k == UPPER, hexed("85302a") * (1 + 0.14 * big + 0.10 * mid + 0.10 * weave)[:, None], 0.14)
    s.height += (k == UPPER) * 0.00012 * weave
    stay, toe, heel, lip = w.make.panels(p)
    w.panel(stay, None, rows=(0.0021, 0.0050), tint="b0a58c", high=0.0002)
    w.panel(heel, None, rows=(0.0021, 0.0050), tint="b0a58c", high=0.0002)
    w.panel(lip, None, rows=(-0.0010,), tint="b0a58c")
    w.lined("a59c86")
    s.paint((k == UPPER) * w.out * np.clip(0.5 * w.crest + 0.35 * step(0.6 * big + mid, 0.3, 1.1), 0, 0.6), hexed("a8685c"))                       # (sun and wear on the canvas)
    w.worn("b07a6c", "2f1b17", much=0.9)
    w.panel(toe, "bdb294", 0.36, rows=())
    crack = np.abs(noise(p, 0.0060, 123, 3, 0.65))
    cap = (k == UPPER) * w.out * step(toe, -0.0004, 0.0003)
    s.paint(cap * np.clip(0.75 * (1 - step(crack, 0.0, 0.06)) + 0.55 * step(mid + 0.5 * big, 0.1, 1.0), 0, 0.8), hexed("6b5a43"), 0.2)
    w.laced("85302a", "3b3c3a", "b3aa94")


def boots(s):
    """Work boots: oiled tan leather gone dark, the toe scraped raw to the cap, a black lugged sole, red-flecked laces."""
    w = Look(s, "boots")
    p, k, big, mid, fine, up = w.p, w.k, w.big, w.mid, w.fine, w.up
    w.rubber("2b2926", "6a5d49", 0.016, "2c2823", 0.3)
    s.paint((k == SOLE) * step(up, 0.0268, 0.0274), hexed("5b4630") * (1 + 0.15 * mid)[:, None], 0.3)                                  # (the welt, sewn)
    thread(s, (k == SOLE) * (s.N[:, 2] > 0.5) * stitches(w.make.flat(p), w.run, 0.0030, 0.0040, 0.0016, 0.0008), hexed("a5966f"), 0.0004)
    w.hide("66482d", 0.32, cracks=0.45)
    stay, toe, heel, back = w.make.panels(p)
    for d, colour in ((stay, "5b3f28"), (toe, "5f432a"), (heel, "5b3f28"), (back, "553a25")):
        w.panel(d, colour, 0.33, (0.0021, 0.0050), "a5966f", nap=0.10)
    pad = (k == UPPER) & w.out & (w.make.collar(p) > -0.036) & (w.y > -0.022)
    s.paint(pad * step(w.make.collar(p), -0.036, -0.034), hexed("3a2f28") * (1 + 0.12 * mid)[:, None], 0.30)
    w.lined("4a4038")
    w.worn("9a7850", "20160f", "5d4f3c", "a08a6b", 1.25, 0.070)
    raw = np.clip(step(-w.y, 0.180, 0.215) * step(noise(p, 0.012, 131, 4, 0.7) + 0.6 * step(w.z, 0.04, 0.06), 0.35, 0.9), 0, 0.75)
    s.paint((k == UPPER) * w.out * raw, hexed("8d8a84"), 0.45)                                                                                   # (the steel shows where the leather is gone)
    w.laced("4d3823", "46423a", "6e6248", "8a7f63", 0.0036)
    s.paint((k == LACES) * step(np.sin((w.x - w.y + w.z) * 900), 0.80, 0.95) * 0.7, hexed("7a2d27"))


def flats(s):
    """City loafers walked to death: ox-blood leather dull and cracked, the polish left only in the seams; mustard socks."""
    w = Look(s, "flats")
    p, k, big, mid, fine, up = w.p, w.k, w.big, w.mid, w.fine, w.up
    w.rubber("33261c", "6a5d49", 0.010, "4b3a2a", 0.36)
    s.paint((k == SOLE) * step(up, 0.0168, 0.0174) * (s.N[:, 2] > 0.3) * 0.7, hexed("6a4f36"), 0.25)
    w.hide("4a221d", 0.46, cracks=0.40)
    ridge = w.make.flat(p) + 0.0205
    on = (k == UPPER) & w.out & (w.y < -0.036) & (w.z > 0.036)
    s.shade(1 - 0.45 * on * bump(np.abs(ridge) - 0.0024, 0.0010))
    thread(s, on * stitches(ridge, np.arctan2(w.m, -(w.y + 0.10)) * 0.045, 0.0, 0.0030, 0.0022, 0.0016), hexed("2b1512"), 0.0004)
    collar = w.make.collar(p)
    s.shade(1 - 0.4 * (k == UPPER) * w.out * bump(collar + 0.0052, 0.0009))
    thread(s, (k == UPPER) * w.out * stitches(collar, w.run, -0.0066, 0.0024, 0.0008, 0.0006), hexed("2b1512"), 0.0002)
    w.lined("7a6248")
    w.worn("8b5a4a", "1c0f0c", "5d4f3c", "7b6455", 1.05, 0.045)
    # the strap (its piece is the tongue's number)
    d = np.abs(w.y + 0.080 - 0.05 * np.abs(w.m)) - 0.0115 - 0.003 * step(np.abs(w.m), 0.02, 0.05)
    s.paint(k == TONGUE, hexed("47201b") * (1 + 0.12 * big + 0.12 * mid)[:, None], 0.46)
    thread(s, (k == TONGUE) * stitches(d, w.x, -0.0024, 0.0026, 0.0009, 0.0006), hexed("2b1512"), 0.0002)
    s.paint((k == TONGUE) * np.clip(0.6 * step(d, -0.0012, 0.0004) + 0.4 * step(mid + big, 0.4, 1.2), 0, 0.7), hexed("8b5a4a"), 0.3)
    # the sock: ribbed cotton, slipped down a little
    a = np.arctan2(w.m, -(w.y - 0.022))
    rib = np.abs(np.cos(a * 34))
    s.paint(k == SOCK, hexed("7d6530") * (0.72 + 0.36 * rib + 0.10 * fine + 0.10 * mid)[:, None], 0.1)
    s.height += (k == SOCK) * 0.0007 * rib
