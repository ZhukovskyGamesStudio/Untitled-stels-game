"""The tops painted, each its own cloth and its own wear."""
import numpy as np

import patterns
from cloths import BADGE, BODY, COLLAR, CORDS, GREASE, LANYARD, NECK, SHIRT, TEE, Cloth, On, ribs, seam, thread, tshirt
from maths import bump, step
from texel import dots, hexed, noise, stitches


def fleece(s):
    """The hoodie: a washed-out blue black, pilled, its elbow under a patch of canvas."""
    k, hood, cords = s.piece == BODY, s.piece == NECK, s.piece == CORDS
    c = patterns.Hoodie(s.cut)
    u = np.where(hood, s.cut[:, 0] * 0.28, c.u)
    v = np.where(hood, s.cut[:, 1] * 0.36, c.v)
    flat = np.stack([u, v], 1) + np.where(hood, 3.0, np.where(c.sleeve, np.sign(c.x) + 5, 0))[:, None]
    at = s.co                                                              # (dirt goes by where the cloth hangs, not by where it was cut)
    inside, z_ = s.inner > 0.5, s.cut[:, 2]
    # the fleece: a washed-out blue black, heathered
    s.colour[:] = hexed("3f444f")
    s.smooth[:] = 0.14
    big = noise(at, 0.16, 1, 4)
    fade = 0.5 + 0.5 * noise(at + 5, 0.30, 2, 3)
    s.shade(1 + 0.16 * big)
    up = np.clip(s.n[:, 2], 0, 1)                                          # (the sun and the wash took the shoulders and the hood)
    worn = np.clip(s.crest / 0.0045, -1, 1)
    s.paint(np.clip(0.75 * up * fade + 0.50 * np.clip(worn, 0, 1) * (0.5 + fade), 0, 0.75), hexed("7c7e84"))
    s.shade(1 - 0.36 * np.clip(-worn, 0, 1))
    s.shade(1 - 0.28 * np.where(k, bump(np.where(c.sleeve, c.under, 0.06), 0.045) * step(0.34 - c.along, 0, 0.12) + ~c.sleeve * bump(c.side, 0.06) * step(z_, 1.08, 1.26), 0))      # (sweat and grime under the arms)
    lie = bump(s.N[:, 2], 0.55)                                            # (the pattern lies flat on a shoulder's slope: no streaks there)
    knit = noise(flat, (0.0011, 0.0034), 3, 2) * lie
    grain = noise(np.where(k[:, None], s.cut, at), 0.0013, 4, 3, 0.8)
    rib = np.where(k, np.maximum(step(c.cuff, -0.001, 0.001) * c.sleeve, step(c.band, -0.001, 0.001) * ~c.sleeve), 0)
    s.shade(1 + (0.05 * knit + 0.09 * grain) * (1 - 0.4 * rib))
    s.height += (0.00005 * knit + 0.00012 * grain) * (1 - rib)
    # pills where it rubs: the flanks, under the arms, the belly, the forearms
    rub = np.where(k, np.clip(bump(c.side, 0.07) * ~c.sleeve + bump(c.under, 0.05) * c.sleeve + bump(c.pocket, 0.03) + 0.5 * step(c.along, 0.30, 0.45) * c.sleeve, 0, 1), 0.35)
    rub = np.clip(rub + 0.25 * big, 0.08, 1)
    p, own = dots(flat, 0.0058, 0.0014, 5, 0.75)
    p = step(p, 0.15, 0.6) * (own < 0.55 * rub)
    s.height += 0.00028 * p
    s.shade(1 + 0.10 * p)
    # the ribs
    ribs(s, rib, np.where(c.sleeve, c.round * 0.034, c.u))
    s.shade(1 - 0.14 * rib)
    # seams with a twin needle beside them
    dark = hexed("2b2e37")
    lines = [(c.armhole, c.round * 0.09, k & (c.z > 1.27) & (np.abs(c.x) < 0.30), (-0.0025, -0.0085)),
             (c.side, c.z, k & ~c.sleeve & (np.abs(c.x) > 0.07), ()),
             (np.where(c.sleeve, c.under, 1.0), c.along, k & c.sleeve & (c.cuff < 0), ()),
             (np.where(c.sleeve, c.cuff, 1.0), c.round * 0.034, k & c.sleeve, (-0.0025, -0.0075)),
             (np.where(c.sleeve, 1.0, c.band), c.u, k & ~c.sleeve, (-0.0025, -0.0075)),
             (np.where(hood, s.cut[:, 0] * 0.28, 1.0), v, hood, (-0.003, 0.003)),
             (np.where(hood, v - 0.004, 1.0), u, hood, (0.006,)),
             (np.where(hood, 0.28 * (1 - np.abs(s.cut[:, 0])) - 0.024, 1.0), v, hood & ~inside, (0.0, 0.003))]
    for i, (d, run, on, rows) in enumerate(lines):
        on = (on & (np.abs(d) < 0.05)).astype(float)
        seam(s, d, run, on, seed=i)
        for r in rows:
            thread(s, on * stitches(d, run, r), dark if i < 5 else hexed("5d5f66"))
    # the kangaroo pocket: a second layer, its slanted mouths hemmed, sagging from the hands in it
    d = c.pocket
    on = k & ~inside & (np.abs(d) < 0.12)
    x, z = np.abs(c.x), c.z
    s.height += on * 0.0030 * (1 - step(d, -0.0006, 0.0010))
    mouth = on * bump((x - 0.150) * 0.936 + (z - 1.052) * 0.353, 0.010) * (z > 1.05) * (z < 1.192)
    s.shade(1 - 0.60 * on * step(d, 0.0, 0.0012) * (1 - step(d, 0.0016, 0.0050)))
    s.shade(1 - 0.35 * mouth * step(d, -0.002, 0.004))
    run = np.where(mouth > 0.3, z, np.where(np.abs(z - 1.19) < 0.012, c.x, z))
    for r in (-0.0035, -0.0095):
        thread(s, on * stitches(d, run, r), dark)
    s.paint(0.5 * on * bump(d + 0.022, 0.016) * step(z, 1.05, 1.07) * (0.5 + fade), GREASE, 0.24)                        # what hands left on its mouths
    # an elbow under a patch of canvas
    arm = k & c.sleeve & ~inside
    a, b = (c.round - np.where(c.x < 0, 1.25, 1.2)) * 0.058, c.along - (patterns.ARM1 + 0.005)
    d = patterns.polygon(a + 0.002 * np.sin(b * 60), b + 0.002 * np.sin(a * 70), ((-0.040, -0.052), (0.041, -0.049), (0.038, 0.055), (-0.042, 0.050)))
    on = (arm & (c.x < 0)).astype(float)
    patch = on * (1 - step(d, -0.0004, 0.0006))
    weave = noise(flat, (0.0012, 0.0045), 21, 2) + noise(flat, (0.0045, 0.0012), 22, 2)
    s.paint(patch, hexed("5b5440") * (1 + 0.10 * weave + 0.18 * big)[:, None], 0.16)
    s.height += patch * (0.0014 + 0.00012 * weave)
    s.shade(1 - 0.5 * on * step(d, 0, 0.0008) * (1 - step(d, 0.001, 0.004)))
    run = np.where(np.abs(np.abs(a) - 0.040) < np.abs(np.abs(b) - 0.052), b, a)
    thread(s, on * stitches(d, run, -0.004, 0.0052, 0.0034, 0.0010) * (0.5 + 0.5 * step(noise(flat, 0.02, 33), -0.9, -0.6)), hexed("b9ae97"), 0.0008)
    # the threadbare: elbows, the cuffs' and the hem's edges
    thin = np.where(k, np.where(c.sleeve, bump(c.along - patterns.ARM1, 0.055) * bump(np.abs(c.round) - 1.2, 0.8) * (c.x > 0) + step(c.cuff, 0.055, 0.068), step(c.band, 0.050, 0.062)), 0)
    thin = np.clip(thin * (0.7 + 0.6 * grain + 0.4 * big), 0, 1)
    s.paint(0.42 * thin, hexed("8d8b87"))
    # dirt: hands on the cuffs, dust off floors and walls, a spill, sweat round the neck
    s.paint(0.42 * step(c.cuff, -0.03, 0.05) * c.sleeve * k * (0.65 + 0.35 * big), hexed("2e2b28"), 0.2)
    fore = np.where(k & c.sleeve, step(c.along, 0.30, 0.42) * bump(np.abs(c.round) - np.pi, 1.4), 0)
    low = np.where(k & ~c.sleeve, step(1.16 - z, 0, 0.20), 0)
    speck = noise(at, 0.007, 42, 4, 0.8)
    dust = np.clip(0.45 + 0.55 * noise(at, 0.075, 41, 4, 0.6) + 0.45 * speck, 0, 1.2) * np.clip(0.05 + 0.75 * fore + 0.60 * low + 0.15 * up, 0, 1)
    s.paint(np.clip(dust * (0.55 + 0.45 * np.clip(worn, -1, 1)), 0, 0.42), hexed("77705f"), 0.1)
    spill = np.clip(1.15 - np.hypot(c.x - 0.052, (z - 1.245) * 0.72) / 0.040 + 0.55 * noise(at, 0.022, 43, 4, 0.65), 0, 1) * (k & (c.side < 0) & ~c.sleeve)
    s.shade(1 - 0.34 * step(spill, 0.0, 0.75) * (0.75 + 0.25 * noise(at, 0.012, 44, 3)))
    s.shade(1 - 0.25 * np.where(k, bump(z - 1.49, 0.04), hood * bump(v, 0.05)) * ~inside)
    # the hood's inside: a paler jersey
    lining = hood & inside
    s.paint(lining * 0.8, hexed("5d6068") * (1 + 0.10 * knit + 0.08 * grain)[:, None], 0.12)
    # eyelets the cords come out of
    ring = np.where(hood & ~inside, np.hypot((np.abs(s.cut[:, 0]) - 0.955) * 0.28, (s.cut[:, 1] - 0.10) * 0.36), 1.0)
    s.paint(1 - step(ring, 0.0062, 0.0068), hexed("8a8580"), 0.55, 1.0)
    s.height += 0.0012 * bump(ring - 0.0049, 0.0016)
    s.paint(1 - step(ring, 0.0030, 0.0036), hexed("0a0a0a"), 0.1, 0.0)
    # the cords: braided cotton, grey with hands; metal ends
    run, a = s.cut[:, 0], s.cut[:, 1]
    braid = np.abs(np.sin(run * 1100 + a * 2)) * np.abs(np.sin(run * 1100 - a * 2))
    s.paint(cords, hexed("a39c8c") * (0.72 + 0.35 * braid + 0.12 * noise(at, 0.02, 51))[:, None], 0.15)
    s.height += cords * 0.00015 * braid
    s.paint(cords * (1 - step(run, 0.0215, 0.022)), hexed("9a9286") * (0.85 + 0.2 * noise(at, 0.006, 52))[:, None], 0.52, 0.9)     # (`run`: metres to its end)
    s.paint(cords * 0.35 * (1 - step(run, 0.03, 0.10)) * (run > 0.022), hexed("4b443a"))
    tshirt(s)
    s.shade(np.where(inside & k, 0.55, 1.0))


# --------------------------------------------------------------------------- shared

def sleeve_grime(w, c, elbows=0.5):
    """Where a top gets dirty: the forearms, the flanks low down, a little on what faces up."""
    fore = np.where(c.sleeve, step(c.along, 0.30, 0.42) * bump(np.abs(c.round) - np.pi, 1.4), 0)
    low = np.where(~c.sleeve, step(1.16 - w.s.co[:, 2], 0, 0.24), 0)
    elbow = np.where(c.sleeve, bump(c.along - patterns.ARM1, 0.05) * bump(np.abs(c.round) - 1.2, 0.8), 0)
    return 0.05 + 0.75 * fore + 0.60 * low + 0.15 * w.up + elbows * elbow


def sweat(w, c, dark=0.26):
    under = np.where(c.sleeve, bump(c.under, 0.045) * step(0.34 - c.along, 0, 0.12), bump(c.side, 0.06) * step(c.z, 1.08, 1.26))
    w.s.shade(1 - dark * w.k * under)
    w.s.shade(1 - 0.22 * w.k * bump(w.s.co[:, 2] - 1.49, 0.04) * ~w.inside)


def set_in(w, c, colour, rows=(-0.0025, -0.0085), sides=(), under=(), thick=0.0010):
    """The seams every top with sleeves has: the armholes, the sides, under the arms."""
    if c.SLEEVES:
        w.sewn(c.armhole, c.round * 0.09, (c.z > 1.27) & (np.abs(c.x) < 0.30), rows, colour, thick=thick, seed=11)
        w.sewn(np.where(c.sleeve, c.under, 1.0), c.along, c.sleeve & (c.cuff < 0), under, colour, thick=thick, seed=12)
    w.sewn(np.where(c.sleeve, 1.0, c.side), c.z, ~c.sleeve & (np.abs(c.x) > 0.07), sides, colour, thick=thick, seed=13)


def leaf_edge(s, stand=(0.030, 0.024), fall=(0.046, 0.066)):
    """A folded collar's coordinates: metres from its leaf's edge, from its fold."""
    t = np.clip(np.abs(s.cut[:, 0]) / max(np.abs(s.cut[:, 0]).max(), 1e-6), 0, 1)
    tall, long_ = stand[0] + (stand[1] - stand[0]) * t ** 1.5, fall[0] + (fall[1] - fall[0]) * t ** 2.2
    v = s.cut[:, 1]
    end = (1 - t) * np.abs(s.cut[:, 0]).max() + 0.6 * np.maximum(tall - v, 0)
    return np.minimum(tall + long_ - v, end), v - tall


def rolled_cuff(w, c, colour):
    """A sleeve's end folded up twice: two soft edges, the cloth's paler wrong side."""
    s, on = w.s, w.out & c.sleeve
    d = c.cuff
    s.paint(on * step(d, -0.0008, 0.0008) * 0.75, hexed(colour), 0.12)
    for at, high in ((0.0, 0.0034), (0.030, 0.0022)):
        s.height += on * high * step(d - at + 0.004 * w.mid, -0.0006, 0.0014)
        s.shade(1 - 0.55 * on * step(at - d - 0.004 * w.mid, -0.0004, 0.0008) * (1 - step(at - d - 0.004 * w.mid, 0.0014, 0.0060)))


def buttoned(s, w, c, colour, button, cuffs=True):
    """A shirt's front: the placket and its buttons, a yoke, a chest pocket, the cuffs."""
    front = c.front < 0.4
    w.patch(c.placket, front & (c.z < c.OPENS + 0.01), 0.0009, (-0.0045,), c.z, colour, 0.35)
    for z in c.BUTTONS:
        w.button(c.front, c.z - z, button, on=front)
    w.patch(c.pocket, c.pocket < 0.03, 0.0010, (-0.0016, -0.0075), np.where(np.abs(c.x - 0.098) > 0.045, c.z, c.x), colour, 0.4)
    top_ = w.out & (c.pocket < 0) & (c.z > 1.285 + 0.047)
    s.height += 0.0006 * top_
    thread(s, top_ * stitches(c.z - 1.332, c.x, 0.0, 0.0028, 0.0010, 0.0007), colour, 0.0003)
    w.sewn(np.where(c.side > 0, c.yoke, 1.0), c.x, c.side > 0, (0.002,), colour, 0.0007, 0.0028, seed=14)
    if cuffs:
        w.patch(np.where(c.sleeve, -c.cuff, 0.5), c.sleeve, 0.0009, (-0.003,), c.round * 0.036, colour, 0.4)
        for sd in (-1, 1):
            w.button((c.round - 2.2) * 0.036, c.cuff - 0.029, button, 0.0048, on=c.sleeve & (c.x * sd > 0))
        slit = w.out & c.sleeve & (c.cuff < 0) & (c.cuff > -0.075)
        s.shade(1 - 0.6 * slit * bump((c.round - 2.0) * 0.036, 0.0012))


def collared(s, k, seed, paint, colour, stand=(0.030, 0.024), fall=(0.046, 0.066)):
    """A folded collar of the same cloth (`paint(w)` lays it), stitched along its edge, soiled where the neck rubs it."""
    w = Cloth(s, k, On(s.cut[:, 0], s.cut[:, 1]), seed=seed)
    paint(w)
    edge, fold = leaf_edge(s, stand, fall)
    leaf = k & (fold > 0.002)
    thread(s, leaf * ~w.inside * stitches(edge, s.cut[:, 0], 0.0050, 0.0028, 0.0010, 0.0007), hexed(colour), 0.0003)
    s.shade(1 + 0.18 * leaf * bump(edge - 0.0015, 0.0015))
    s.paint(k * 0.30 * bump(fold, 0.0025) * (0.6 + 0.6 * w.mid), hexed("c9c4b6"))                                         # (its fold worn through)
    s.paint(k * 0.45 * step(-fold, 0.004, 0.018) * (0.7 + 0.4 * w.mid), hexed("6d5a42"), 0.16)
    return w


def zipped(w, c, tab, colour, high=0.0010):
    """An open front's zip with the cloth folded back along it."""
    front = (c.front < 0.4) & (c.z < c.OPENS + 0.004)
    w.zip(c.front, front, tab=tab, z=c.z)
    d = np.abs(c.front) - 0.0150
    on = (w.out & front).astype(float)
    w.s.height += high * on * step(np.abs(c.front), 0.0085, 0.0105)
    thread(w.s, on * stitches(d, c.z, 0.0, 0.0030, 0.0010, 0.0008), colour, 0.0004)


# --------------------------------------------------------------------------- the shirt

def shirt(s):
    """Office cotton, washed thin and never ironed: faint stripes, a pen's ink in the pocket, a yellowed collar; a pass on a lanyard."""
    c = patterns.Shirt(s.cut)
    line = hexed("56687c")

    def cotton(w, base="8092a2"):
        w.wash(base, "a9b4ba", 0.18, 0.45, 0.45, 0.30)
        t = np.abs((w.flat[:, 0] / 0.0085) % 1 - 0.5) * 0.0085             # (pinstripes nearly washed out)
        s.paint(w.k * 0.30 * bump(t, 0.0007) * (0.7 + 0.4 * w.mid), line)
        w.weave(0.0010, 0.0024, 0.055, 0.00005)
        w.creases(0.0007)
    w = Cloth(s, s.piece == BODY, c, seed=200)
    cotton(w)
    set_in(w, c, hexed("66727c"), (-0.0022, -0.0075), (0.003,), (0.003,), 0.0009)
    buttoned(s, w, c, hexed("66727c"), "bcb6a6")
    collared(s, s.piece == NECK, 230, cotton, "66727c")
    sweat(w, c, 0.20)
    s.paint(w.out * 0.30 * bump(np.where(c.sleeve, c.under, 1.0), 0.040) * step(0.30 - c.along, 0, 0.10) + w.out * 0.26 * ~c.sleeve * bump(c.side, 0.045) * step(c.z, 1.16, 1.27), hexed("7d7050"))
    ink = 1.1 - np.hypot(c.x - 0.122, c.z - 1.236) / 0.013 + 0.6 * noise(w.at, 0.008, 251, 4, 0.65)
    s.paint(w.out * (c.side < 0) * ~c.sleeve * 0.85 * step(ink, 0, 0.35), hexed("1f2b4e"))
    w.dirt(sleeve_grime(w, c) * 0.75, "6d6250", 0.40)
    s.paint(0.38 * w.k * c.sleeve * step(c.cuff, 0.030, 0.058) * (0.65 + 0.35 * w.mid), hexed("51483b"), 0.2)
    w.spill(c.x + 0.045, (c.z - 1.150) * 0.8, 0.026, 0.30, on=(c.side < 0) & ~c.sleeve)
    s.shade(np.where(w.inside & w.k, 0.6, 1.0))
    # the lanyard: a printed ribbon (neutral: the game lays the team's colour over it)
    k = s.piece == LANYARD
    cord = noise(np.stack([s.cut[:, 0], s.cut[:, 1] * 0.006], 1), (0.0008, 0.004), 252, 2)
    s.paint(k, hexed("b7b4ad") * (1 + 0.12 * cord + 0.10 * noise(s.co, 0.03, 253, 4))[:, None], 0.22, 0.0)
    s.shade(1 - 0.35 * k * bump(np.abs(s.cut[:, 1]) - 0.80, 0.08))
    s.height += k * (0.00012 * cord + 0.0003 * bump(np.abs(s.cut[:, 1]) - 0.92, 0.08))
    # the pass: scratched plastic over a photograph gone pale, bars where print was; a steel clip
    k = s.piece == BADGE
    x, y, clip = s.cut[:, 0], s.cut[:, 1], s.cut[:, 2] > 0.5
    card = k & ~clip
    mid = noise(s.co, 0.010, 254, 4)
    s.paint(card, hexed("b9b6ac") * (1 + 0.06 * mid)[:, None], 0.62, 0.0)
    s.paint(card * (np.abs(x) < 0.0255) * step(y, 0.0245, 0.0250), hexed("3b4a5a"), 0.60)
    px, py = x + 0.0115, y - 0.004
    photo = card * (np.abs(px) < 0.0125) * (np.abs(py) < 0.0155)
    s.paint(photo, hexed("8f979b"), 0.6)
    s.paint(photo * np.maximum(1 - step(np.hypot(px / 0.0052, (py - 0.0025) / 0.0068), 0.92, 1.05), (py < -0.0055) * (1 - step(np.hypot(px / 0.0105, (py + 0.0160) / 0.0100), 0.95, 1.05))), hexed("5d5148"), 0.6)
    for i, (yy, long_) in enumerate(((0.0150, 0.017), (0.0095, 0.013), (0.0040, 0.015), (-0.0015, 0.010), (-0.0195, 0.040), (-0.0255, 0.034), (-0.0330, 0.026))):
        x0 = 0.0065 if yy > -0.015 else -0.0235
        s.paint(card * (x > x0) * (x < x0 + long_) * (np.abs(y - yy) < 0.0011), hexed("4a4a4a"), 0.6)
    scratch = 1 - step(np.abs(noise(np.stack([x + 0.7 * y, (y - 0.7 * x) * 0.08], 1), 0.003, 255, 2)), 0.0, 0.05)
    s.paint(card * (0.35 * scratch + 0.30 * step(mid, 0.2, 1.0)), hexed("8d8573"), 0.3)
    s.paint(k & clip, hexed("8b8880") * (1 + 0.1 * mid)[:, None], 0.55, 1.0)
    tshirt(s)


# --------------------------------------------------------------------------- the vest over a flannel shirt

def plaid(s, w, warp=0.052):
    """Brushed flannel in a big check: brick red, black, a thin cream line."""
    w.wash("6d2f29", "8c5a50", 0.12, 0.35, 0.35, 0.30)
    u, v = w.flat[:, 0], w.flat[:, 1]
    for p in (u, v):
        t = np.abs((p / warp) % 1 - 0.5) * 2
        s.paint(w.k * 0.50 * (1 - step(t, 0.42, 0.46)), hexed("15161a"))
        s.paint(w.k * 0.55 * bump((t - 0.74) * warp / 2, 0.0009), hexed("b7a888"))
    w.weave(0.0011, 0.0030, 0.08, 0.00007)
    w.pills(0.4 + 0.3 * w.big, 0.35)


def vest(s):
    """A quilted work vest: waxed canvas gone pale along every edge, solder burns, tools' bulges in its pockets; the flannel shirt under it."""
    c = patterns.Vest(s.cut)
    w = Cloth(s, s.piece == BODY, c, seed=300)
    w.wash("4d4c33", "7a765b", 0.24, 0.55, 0.60, 0.40)
    w.weave(0.0012, 0.0030, 0.07, 0.00007)
    sand = hexed("8b8262")
    free = (np.minimum(c.chest, c.low) > 0.004) & (c.front > -0.6) & (np.abs(c.front) > 0.020) & (c.neck_edge > 0.014) & (c.arm_edge > 0.014)
    # quilted: rows of stitches a hand apart, the filling standing between them
    q = (c.z - 0.985) / 0.043
    d = (np.abs(q - np.round(q))) * 0.043
    on = (w.out & free & (c.z > 0.99)).astype(float)
    s.height += on * 0.0030 * np.sqrt(np.clip(d / 0.0215, 0, 1))
    s.shade(1 - 0.42 * on * bump(d, 0.0016))
    s.height += on * 0.0006 * bump(d, 0.007) * noise(np.stack([c.u, d], 1), 0.010, 301, 2)
    thread(s, on * stitches(d, c.u, 0.0, 0.0034, 0.0012, 0.0008), sand, 0.0002)
    set_in(w, c, sand, sides=(-0.003, 0.003))
    zipped(w, c, 1.318, sand)
    # pockets and their flaps, a snap on each
    for d, z0, lid, half in ((c.chest, 1.272, 0.022, 0.050), (c.low, 1.080, 0.030, 0.066)):
        x = np.abs(c.x) - (0.100 if half < 0.06 else 0.103)
        run = np.where(np.abs(np.abs(x) - half) < 0.012, c.z, c.x)
        w.patch(d, d < 0.03, 0.0008, (-0.0022, -0.0075), run, sand, 0.55)
        e = np.where(d < 0.002, z0 + lid - c.z, 0.05)                     # > 0: under the flap's edge
        near = (w.out & (d < 0.002)).astype(float)
        s.shade(1 - 0.60 * near * step(e, 0, 0.0008) * (1 - step(e, 0.0015, 0.0065)))
        s.shade(1 + 0.30 * near * bump(e + 0.0010, 0.0010))
        thread(s, near * stitches(-e, c.x, 0.0050, 0.0034, 0.0012, 0.0008), sand)
        w.button(x, c.z - z0 - lid - 0.011, "77736a", 0.0052, 0, 0.9, 0.5, on=d < 0)
        s.paint(near * 0.35 * bump(e + 0.004, 0.007) * (0.6 + 0.5 * w.mid), GREASE, 0.3)
    # edges bound in tape
    for d in (c.arm_edge, c.neck_edge, c.hem):
        on = (w.k & (d < 0.012)).astype(float)
        s.paint(on * (1 - step(d, 0.0095, 0.0100)), hexed("2f3029") * (1 + 0.15 * w.mid)[:, None], 0.18)
        s.height += 0.0008 * on * (1 - step(d, 0.0095, 0.0105))
        thread(s, on * stitches(d, c.u + c.z, 0.0080, 0.0030, 0.0012, 0.0008), sand, 0.0003)
        s.paint(0.5 * on * (1 - step(d, 0.0, 0.0022)) * (0.4 + 0.6 * w.mid), hexed("8b8672"))
    # solder spat on the belly: small burnt holes with a melted rim
    p, own = dots(w.flat, 0.030, 0.0030, 305, 0.5)
    burn = w.out * (c.side < 0) * (own < 0.5) * step(p, 0.1, 0.4)
    s.paint(burn, hexed("16130f"), 0.35)
    s.height -= 0.0006 * burn
    w.dirt(0.12 + 0.55 * step(1.18 - c.z, 0, 0.20) + 0.3 * w.up, "7d745e", 0.45)
    w.spill(c.x + 0.085, (c.z - 1.150) * 0.7, 0.030, 0.42, on=c.side < 0)
    s.shade(np.where(w.inside & w.k, 0.5, 1.0))
    # the shirt
    f = patterns.Rolled(s.cut)
    w = Cloth(s, s.piece == SHIRT, f, seed=350)
    plaid(s, w)
    dark = hexed("3b1c1a")
    set_in(w, f, dark, (-0.0022, -0.0075), (), (0.003,))
    buttoned(s, w, f, dark, "2a2523", cuffs=False)
    rolled_cuff(w, f, "7d4a42")
    w.dirt(sleeve_grime(w, f, 0.3) * 0.7, "6d6250", 0.36)
    s.shade(np.where(w.inside & w.k, 0.6, 1.0))
    collared(s, s.piece == COLLAR, 380, lambda w_: plaid(s, w_), "3b1c1a")
    tshirt(s)


# --------------------------------------------------------------------------- the jumper

def knit(s, w, wide=0.0072, tall=0.0058, high=0.0011):
    """Stocking stitch in thick wool: columns of V's."""
    u, v = w.flat[:, 0] / wide, w.flat[:, 1] / tall
    x = u % 1 - 0.5
    slant = v + np.abs(x) * 1.15
    leg = np.abs((slant % 1) - 0.5) * 2                                  # 0: a V's middle, 1: between two
    body_ = (1 - step(leg, 0.35, 1.0)) * np.clip(1 - (np.abs(np.abs(x) - 0.25) / 0.25) ** 2.4, 0, 1)
    s.height += w.k * high * body_
    s.shade(1 - w.k * 0.26 * (1 - body_) - w.k * 0.14 * bump(np.abs(x) - 0.5, 0.12))
    own = np.sin(np.floor(slant) * 12.9898 + np.floor(u) * 78.233) * 43758.5453 % 1
    s.shade(1 + w.k * 0.10 * (own - 0.5))
    return body_


def cable(s, w, x, on, wide=0.036, turn=0.066, high=0.0042):
    """A cable: two ropes of wool crossing over one another down the front, purl beside them."""
    on = (w.out & on & (np.abs(x) < wide * 0.75)).astype(float)
    t = w.flat[:, 1] / turn * np.pi
    a = np.sin(t) * wide * 0.24
    r = wide * 0.25
    ahead = 0.5 + 0.5 * np.cos(t)                                        # (whose turn it is to lie on top)
    one, two = (np.sqrt(np.clip(1 - ((x - c) / r) ** 2, 0, 1)) for c in (a, -a))
    rope = np.maximum(one * (0.55 + 0.45 * ahead), two * (1.0 - 0.45 * ahead)) ** 1.35      # (it sinks softly into the knit: no black lines down it)
    strand = np.abs(np.sin((w.flat[:, 1] + 0.7 * np.abs(x - np.where(one > two, a, -a))) * np.pi / 0.0058))
    s.height += on * (high * rope * (0.85 + 0.15 * strand) - 0.0008 * (1 - step(rope, 0.0, 0.3)))
    s.shade(1 - 0.13 * on * (1 - step(rope, 0.0, 0.75)) * (1 - step(np.abs(x), wide * 0.45, wide * 0.75)))


def jumper(s):
    """A thick hand-knitted jumper: dull mustard wool with cables, one elbow darned in red, pulled threads, a stretched neck."""
    c = patterns.Jumper(s.cut)
    w = Cloth(s, s.piece == BODY, c, seed=400)
    rib = np.maximum(step(c.cuff, -0.001, 0.001) * c.sleeve, step(c.band, -0.001, 0.001) * ~c.sleeve)
    w.wash("7f6536", "a08a60", 0.10, 0.50, 0.40, 0.36)
    h0, c0 = s.height.copy(), s.colour.copy()
    knit(s, w)
    cable(s, w, np.abs(c.x) - 0.062, ~c.sleeve & (rib < 0.5))
    cable(s, w, c.round * 0.055, c.sleeve & (rib < 0.5) & (np.abs(c.round) < 0.6))
    s.height, s.colour = np.where(rib > 0.5, h0, s.height), np.where((rib > 0.5)[:, None], c0, s.colour)
    ribs(s, w.k * rib, np.where(c.sleeve, c.round * 0.034, c.u), 0.0074, 0.0022)
    dark = hexed("5d4522")
    set_in(w, c, dark, ())
    fuzz = w.noise((0.0009, 0.0016), 410, 3, 0.8)
    s.shade(1 + 0.12 * w.k * fuzz)
    s.height += 0.00012 * w.k * fuzz
    w.pills(np.clip(bump(c.side, 0.07) * ~c.sleeve + bump(c.under, 0.05) * c.sleeve + 0.3 + 0.3 * w.big, 0, 1), 0.6)
    # his left elbow: darned across and back in red wool
    a, b = (c.round - 1.2) * 0.060, c.along - (patterns.ARM1 + 0.010)
    d = np.hypot(a / 0.034, b / 0.042) - 1 + 0.10 * w.mid
    on = w.out * c.sleeve * (c.x > 0) * (1 - step(d, -0.02, 0.04))
    over = np.sign(np.sin(a / 0.0042 * np.pi) * np.sin(b / 0.0042 * np.pi))
    across, along = np.abs(np.sin(b / 0.0042 * np.pi)), np.abs(np.sin(a / 0.0042 * np.pi))
    yarn = np.where(over > 0, across, along)
    s.height = np.where(on > 0.5, 0.0004 + 0.0011 * yarn, s.height)
    s.paint(on, hexed("7c2b26") * (0.55 + 0.55 * yarn + 0.10 * fuzz)[:, None], 0.10)
    sweat(w, c, 0.20)
    w.dirt(sleeve_grime(w, c) * 0.9, "6e6248", 0.42)
    s.paint(0.35 * w.k * c.sleeve * step(c.cuff, 0.02, 0.075) * (0.65 + 0.35 * w.mid), hexed("3d3222"), 0.14)
    s.shade(np.where(w.inside & w.k, 0.55, 1.0))
    # the ribbed neck
    k = s.piece == NECK
    n = Cloth(s, k, On(s.cut[:, 0], s.cut[:, 1]), seed=430)
    n.wash("7f6536", "a08a60", 0.10, 0.3, 0.3, 0.3)
    round_ = s.round[NECK]
    ribs(s, k, s.cut[:, 0], round_ / round(round_ / 0.0066), 0.0020)      # (whole ribs round it: no seam at the nape)
    s.paint(k * 0.35 * (0.6 + 0.5 * n.mid), hexed("5a4626"), 0.12)
    s.shade(np.where(k & n.inside, 0.7, 1.0))
    tshirt(s)


# --------------------------------------------------------------------------- coats and the track top

def parka(s):
    """A field parka: olive cotton faded unevenly, a storm flap with snaps, bellows pockets, a hood edged with matted fur."""
    c = patterns.Parka(s.cut)
    sand = hexed("7b7757")
    w = Cloth(s, s.piece == BODY, c, seed=500)
    w.wash("474c36", "777858", 0.20, 0.60, 0.60, 0.40)
    w.weave(0.0011, 0.0028, 0.07, 0.00007)
    set_in(w, c, sand, (-0.0025, -0.0090), (0.003, 0.009), (0.003,))
    storm = np.where(c.front < 0.4, np.abs(c.front - 0.004) - 0.030, 0.5)
    w.patch(storm, c.z < c.OPENS + 0.01, 0.0012, (-0.0025, -0.0090), c.z, sand, 0.6)
    for z in (1.36, 1.24, 1.12, 1.00, 0.88, 0.79):
        w.button(c.front - 0.018, c.z - z, "4b4a42", 0.0066, 0, 0.8, 0.45, on=c.front < 0.4)
    for d, x0, z0, lid, half in ((c.chest, 0.108, 1.262, 0.024, 0.056), (c.low, 0.124, 0.935, 0.044, 0.076)):
        x = np.abs(c.x) - x0
        w.patch(d, d < 0.03, 0.0008, (-0.0022, -0.0080), np.where(np.abs(np.abs(x) - half) < 0.012, c.z, c.x), sand, 0.55)
        e = np.where(d < 0.002, z0 + lid - c.z, 0.05)
        near = (w.out & (d < 0.002)).astype(float)
        s.shade(1 - 0.60 * near * step(e, 0, 0.0008) * (1 - step(e, 0.0015, 0.0070)))
        thread(s, near * stitches(-e, c.x, 0.0050, 0.0034, 0.0012, 0.0008), sand)
        for a in (-0.6, 0.6):
            w.button(x - a * half, c.z - z0 - lid - 0.011, "4b4a42", 0.0055, 0, 0.8, 0.45, on=d < 0)
    w.patch(np.where(c.sleeve, -c.cuff, 0.5), c.sleeve, 0.0010, (-0.003, -0.009), c.round * 0.047, sand, 0.45)
    cord = np.where(c.sleeve, 1.0, c.z - 1.055)                          # (the waist's drawcord in its channel)
    w.sewn(cord, c.u, np.abs(storm) > 0, (-0.007, 0.007), sand, 0.0004, seed=15)
    s.height += 0.0010 * w.out * ~c.sleeve * bump(cord, 0.0045)
    w.sewn(np.where(c.sleeve, 1.0, c.z - c.HEM - 0.022), c.u, ~c.sleeve, (0.0, 0.004), sand, 0.0005, seed=16)
    sweat(w, c, 0.15)
    w.dirt(sleeve_grime(w, c) + 0.5 * step(0.95 - c.z, 0, 0.18), "7d745e", 0.50)
    w.spill(c.x - 0.10, (c.z - 1.12) * 0.6, 0.040, 0.36, on=(c.side < 0) & ~c.sleeve)
    s.shade(np.where(w.inside & w.k, 0.5, 1.0))
    # the hood: the same cloth, quilted grey inside, fur round its edge
    k = s.piece == NECK
    n = Cloth(s, k, On(s.cut[:, 0] * 0.28, s.cut[:, 1] * 0.36), seed=530)
    n.wash("474c36", "777858", 0.20, 0.60, 0.60, 0.40)
    n.weave(0.0011, 0.0028, 0.06, 0.00006)
    n.sewn(s.cut[:, 0] * 0.28, n.flat[:, 1], ~n.inside, (-0.003, 0.003), sand, seed=17)
    s.paint(k & n.inside, hexed("4a4844") * (1 + 0.12 * n.mid)[:, None], 0.2)
    edge = 0.28 * (1 - np.abs(s.cut[:, 0]))
    hair = noise(np.stack([edge * 0.35, n.flat[:, 1]], 1), 0.0016, 531, 3, 0.75)
    clump = noise(np.stack([edge * 0.5, n.flat[:, 1]], 1), 0.009, 532, 3)
    fur = k * (1 - step(edge + 0.005 * clump, 0.030, 0.036))
    s.paint(fur, hexed("6a5a45") * (1 + 0.45 * hair + 0.30 * clump)[:, None], 0.12)
    s.height += fur * (0.0040 + 0.0016 * hair + 0.0018 * clump)
    n.dirt(0.35 * k, "7d745e", 0.35)
    tshirt(s)


def tracksuit(s):
    """A tracksuit's jacket: shiny polyester, petrol blue, two cream stripes down each sleeve, snagged."""
    c = patterns.Tracksuit(s.cut)
    w = Cloth(s, s.piece == BODY, c, seed=600)
    dark = hexed("16252c")
    w.wash("234049", "50707a", 0.36, 0.40, 0.45, 0.36)
    w.weave(0.0009, 0.0022, 0.05, 0.00004)
    rib = np.maximum(step(c.cuff, -0.001, 0.001) * c.sleeve, step(c.band, -0.001, 0.001) * ~c.sleeve)
    for a in (-0.16, 0.16):
        d = np.abs((c.round - a) * 0.060) - 0.0052
        on = w.out * (c.sleeve | (np.abs(c.x) > 0.12)) * (c.z < 1.60) * (rib < 0.5) * np.where(c.sleeve, 1.0, 0.0)
        s.paint(on * (1 - step(d, -0.0004, 0.0004)) * (0.80 + 0.15 * w.mid), hexed("b4ab96"), 0.28)
        s.height += 0.0005 * on * (1 - step(d, -0.0004, 0.0004))
        thread(s, on * stitches(d, c.along, -0.0012, 0.0028, 0.0009, 0.0006), hexed("8d8570"), 0.0002)
    yoke = np.where(c.sleeve, 1.0, c.z - (1.350 - 0.35 * np.clip(np.abs(c.x) - 0.02, 0, 0.2)))
    s.paint(w.out * step(yoke, -0.0004, 0.0004) * ~c.sleeve * 0.9, hexed("1a2a31"), 0.34)
    w.sewn(yoke, c.x, ~c.sleeve, (0.003,), dark, seed=18)
    ribs(s, w.k * rib, np.where(c.sleeve, c.round * 0.034, c.u), 0.0040, 0.0008)
    s.shade(1 - 0.25 * w.k * rib)
    set_in(w, c, dark, (-0.0025,), (), ())
    w.sewn(np.where(c.sleeve, c.cuff, 1.0), c.round * 0.034, c.sleeve, (-0.0025,), dark, seed=19)
    w.sewn(np.where(c.sleeve, 1.0, c.band), c.u, ~c.sleeve, (-0.0025,), dark, seed=20)
    zipped(w, c, 1.345, dark, 0.0005)
    w.zip(np.where(c.pocket < 0.4, c.pocket, 0.5), c.pocket < 0.4, z=c.z)
    # snags: pulled loops, paler
    pull = step(np.abs(noise(np.stack([w.flat[:, 0] * 0.12, w.flat[:, 1]], 1), 0.0022, 611, 2)), 0.0, 0.05)
    s.paint(w.out * (1 - pull) * step(w.mid + 0.5 * w.big, 0.7, 1.0) * 0.6, hexed("6f8a92"))
    sweat(w, c, 0.18)
    w.dirt(sleeve_grime(w, c), "77705f", 0.40)
    s.shade(np.where(w.inside & w.k, 0.55, 1.0))
    k = s.piece == NECK
    n = Cloth(s, k, On(s.cut[:, 0], s.cut[:, 1]), seed=630)
    n.wash("1a2a31", "4a6068", 0.30, 0.3, 0.4, 0.3)
    ribs(s, k, s.cut[:, 0], 0.0040, 0.0007)
    n.sewn(s.cut[:, 1] - 0.029, s.cut[:, 0], ~n.inside, (0.002,), dark, seed=21)
    edge = np.abs(s.cut[:, 0]).max() - np.abs(s.cut[:, 0])
    n.zip(np.maximum(edge - 0.004, 0), edge < 0.010, z=s.cut[:, 1])
    s.paint(k * 0.35 * n.inside, hexed("4b4335"), 0.2)
    tshirt(s)


def trench(s):
    """A trench coat: sand gabardine stained by rain and rust, two rows of buttons, a belt, a storm flap, straps."""
    c = patterns.Trench(s.cut)
    line = hexed("5f523c")

    def gabardine(w):
        w.wash("7b6c51", "9d9074", 0.22, 0.50, 0.55, 0.42)
        slant = np.sin((w.flat[:, 0] * 0.8 + w.flat[:, 1]) * 2 * np.pi / 0.0026)
        s.shade(1 + w.k * 0.03 * slant * w.lie)
        w.weave(0.0011, 0.0030, 0.06, 0.00006)
    w = Cloth(s, s.piece == BODY, c, seed=700)
    gabardine(w)
    set_in(w, c, line, (-0.0025, -0.0085), (0.003,), (0.003,))
    front = c.front < 0.4
    # he buttons it over: the left front lies on the right one
    over = np.where(front, c.front - np.where(c.z > sum(c.BELT) / 2, 0.088, c.PARTS[0][0]), 0.5)          # (under the belt it falls open: vents.py)
    w.patch(over, front & (c.z < c.OPENS + 0.03) & (c.front > 0.0), 0.0016, (-0.0030, -0.0090), c.z, line, 0.65)
    for x in (-0.062, 0.062):
        for z in (1.238, 1.080, 0.960, 0.840):
            if x < 0 or z > c.BELT[1]:
                w.button(c.front - x, c.z - z, "3a2a1e", 0.0105, 4, 0.0, 0.5, on=front)
    flap = np.where(front | (c.side < 0), patterns.polygon(c.x + 0.105, c.z - 1.360, ((-0.075, 0.09), (0.055, 0.09), (0.045, -0.045), (-0.075, -0.075))), 0.05)
    w.patch(np.where(c.sleeve, 0.05, flap), flap < 0.03, 0.0014, (-0.0030, -0.0090), c.x + c.z, line, 0.55)
    yoke = np.where((c.side > 0) & ~c.sleeve, 1.315 - c.z + 0.12 * np.abs(c.x), 0.05)
    w.patch(yoke, c.side > 0, 0.0014, (-0.0030, -0.0090), c.x, line, 0.55)
    vent = np.where((c.side > 0) & (c.z < c.PARTS[1][1]), c.x - c.PARTS[1][0], 0.05)
    w.sewn(vent, c.z, np.abs(vent) < 0.02, (-0.007,), line, 0.0004, seed=704)
    pocket = np.where(front, patterns.polygon(np.abs(c.x) - 0.128 - 0.22 * (c.z - 1.01), c.z - 1.01, ((-0.017, 0.080), (0.017, 0.080), (0.017, -0.080), (-0.017, -0.080))), 0.05)
    w.patch(pocket, pocket < 0.03, 0.0014, (-0.0030,), c.z, line, 0.6)
    # straps: on the shoulders, round the cuffs, the belt
    strap = np.where(c.sleeve | (np.abs(c.x) > 0.08), np.abs(c.y - np.interp(np.abs(c.x), (0.08, 0.21), (0.030, 0.018))) - 0.019, 0.05)
    strap = np.where((c.z > 1.42) & (np.abs(c.x) < 0.208), np.maximum(strap, 0.092 - np.abs(c.x)), 0.05)
    w.patch(strap, strap < 0.02, 0.0018, (-0.0030,), c.x, line, 0.55)
    w.button(np.abs(c.x) - 0.104, c.y - 0.028, "3a2a1e", 0.0075, on=(c.z > 1.42) & ~c.sleeve)
    band = np.where(c.sleeve, np.abs(c.cuff + 0.006) - 0.0125, 0.05)
    w.patch(band, c.sleeve, 0.0016, (-0.0025,), c.round * 0.047, line, 0.5)
    # his own belt over it: the same cloth, stitched along both edges, eyelets in its end; a leather-covered buckle, its loops
    k = s.piece == LANYARD
    girth = Cloth(s, k, On(s.cut[:, 0] + s.cut[:, 2], s.cut[:, 1] * 0.0195), seed=740)
    gabardine(girth)
    for e in (0.78, 0.55):
        thread(s, k * ~girth.inside * stitches((e - np.abs(s.cut[:, 1])) * 0.0195, s.cut[:, 0], 0.0, 0.0030, 0.0010, 0.0008), line, 0.0004)
    hole = np.hypot((s.cut[:, 0] - 0.05) % 0.035 - 0.0175, s.cut[:, 1] * 0.0195)
    eye = k * (s.cut[:, 2] > 0.5) * (s.cut[:, 0] > 0.05) * (s.cut[:, 0] < 0.19)
    s.paint(eye * (1 - step(hole, 0.0040, 0.0044)), hexed("8a8070"), 0.5, 0.9)
    s.paint(eye * (1 - step(hole, 0.0020, 0.0024)), hexed("17130f"), 0.1, 0.0)
    girth.dirt(0.35 + 0.4 * girth.mid, "5d5140", 0.45)
    k = s.piece == BADGE
    mid = noise(s.co, 0.012, 741, 4)
    s.paint(k, np.where((s.cut[:, 2] < 1.5)[:, None], hexed("3d2c1f"), hexed("7d7056")) * (1 + 0.18 * mid)[:, None], 0.42, 0.0)
    s.paint(k * (s.cut[:, 2] < 1.5) * 0.6 * step(mid, 0.25, 0.8), hexed("7a6650"), 0.35)
    # the lapels: the same cloth turned back, pressed and stitched along its edge
    k = s.piece == COLLAR
    flat = Cloth(s, k, On(s.cut[:, 0], s.cut[:, 1]), seed=750)
    gabardine(flat)
    for e in (0.0035, 0.0100):
        thread(s, k * ~flat.inside * (s.cut[:, 2] < 0.05) * stitches(s.cut[:, 2], s.cut[:, 0] + s.cut[:, 1], e, 0.0034, 0.0010, 0.0008), line, 0.0004)
    s.shade(1 + 0.16 * k * bump(s.cut[:, 2], 0.0016))
    flat.dirt(0.25 + 0.5 * flat.mid, "5d5140", 0.35)
    hem = np.where(c.sleeve, 1.0, c.z - c.HEM - 0.030)
    w.sewn(hem, c.u, ~c.sleeve, (0.0,), line, 0.0004, seed=22)
    # rain marks: tidelines low on the skirts; rust under the buttons
    tide = np.abs(noise(w.at, 0.10, 720, 4, 0.55) - 0.15)
    s.shade(1 - 0.22 * w.out * bump(tide, 0.05) * step(1.0 - c.z, 0, 0.25))
    sweat(w, c, 0.18)
    w.dirt(sleeve_grime(w, c) + 0.75 * step(0.80 - c.z, 0, 0.24), "5d5140", 0.58)
    w.spill(c.x + 0.09, (c.z - 0.80) * 0.6, 0.050, 0.34, on=c.side < 0)
    s.shade(np.where(w.inside & w.k, 0.5, 1.0))
    collared(s, s.piece == NECK, 730, gabardine, "5f523c", (0.034, 0.028), (0.060, 0.082))
    tshirt(s)
