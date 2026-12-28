"""The headphones painted (their shape: headphones.py)."""
import numpy as np

from cloths import DUST, thread
from maths import bump, step
from texel import hexed, noise, stitches


def gear(s):
    """The headphones: scuffed plastic, peeling pads, chipped steel, a belt's leather, a turn of the team's tape."""
    import headphones as h
    p, k = s.co, s.piece
    d, a, x = h.cup(p)
    da, t, y = h.arc(p)
    big, mid, fine = noise(p, 0.030, 101, 4), noise(p, 0.008, 102, 4, 0.65), noise(p, 0.0018, 103, 3, 0.75)
    edge = np.clip(s.crest / 0.0006, -1, 1)
    scratch = step(np.abs(noise(np.stack([p[:, 1] + 0.6 * p[:, 2], (p[:, 2] - 0.6 * p[:, 1]) * 0.08], 1), 0.0035, 104, 2)), 0.0, 0.05)
    scratch = 1 - scratch
    # the shell: black plastic gone grey, a dull metal plate, rubbed pale along its edges
    on = k == 0
    face = on * step(x, 0.1040, 0.1070)
    plate = face * (1 - step(d, -0.0112, -0.0105))
    s.paint(on, hexed("2c2c2e") * (1 + 0.12 * big + 0.06 * fine)[:, None], 0.38)
    brushed = noise(np.stack([p[:, 1], p[:, 2] * 0.06], 1), 0.0008, 105, 2)
    s.paint(plate, hexed("6c6963") * (1 + 0.10 * brushed + 0.10 * mid)[:, None], 0.48, 0.85)
    # (the plate: a groove round it, sound holes in rings, a screw in the middle)
    groove = face * bump(d + 0.0100, 0.0007)
    s.height -= 0.0007 * groove
    s.shade(1 - 0.8 * groove)
    ring = d + 0.040
    hole = np.zeros(len(d))
    for r, count in ((0.0085, 10), (0.0125, 15), (0.0165, 20), (0.0205, 25)):
        hole = np.maximum(hole, plate * (1 - step(np.hypot(ring - r, r * 1.05 * ((a * count / 2 / np.pi + 0.5) % 1 - 0.5) * 2 * np.pi / count), 0.0010, 0.0014)))
    s.paint(hole, hexed("0c0b0a"), 0.10, 0.0)
    s.height -= 0.0006 * hole
    screw = plate * (1 - step(ring, 0.0032, 0.0036))
    s.height += 0.0005 * screw - 0.0008 * screw * (np.abs(p[:, 1] - h.CUP[1] + 0.4 * (p[:, 2] - h.CUP[2])) < 0.0005)
    s.paint(on * np.clip(0.75 * np.clip(edge, 0, 1) * (0.55 + 0.6 * mid) + 0.55 * scratch * step(mid + big, -0.1, 0.6), 0, 0.85) * (1 - plate), hexed("77756f"), 0.25)
    s.paint(plate * scratch * 0.6, hexed("8f8b83"), 0.40, 0.85)
    s.paint(on * np.clip(np.clip(-edge, 0, 1) * 0.9 + 0.30 * step(big + 0.5 * mid, 0.0, 0.9), 0, 0.8), hexed("4d4336"), 0.15, 0.0)
    # the pads: leather over foam, cracked, its skin gone to the cloth where it has been gripped
    on = k == 1
    crack = np.abs(noise(p, 0.0028, 106, 3, 0.6))
    s.paint(on, hexed("26231f") * (1 + 0.15 * big + 0.10 * fine)[:, None], 0.40)
    s.height -= on * 0.00012 * (1 - step(crack, 0.0, 0.14))
    s.shade(1 - on * 0.35 * (1 - step(crack, 0.0, 0.10)))
    gone = on * step(0.75 * big + 0.55 * mid + 0.30 * np.clip(edge, 0, 1) - 0.25 * step(d, -0.02, -0.005), 0.30, 0.38)
    weave = noise(np.stack([a * 0.04, d], 1), 0.0010, 107, 2)
    s.paint(gone, hexed("7a6d58") * (1 + 0.15 * weave)[:, None], 0.10)
    s.height -= gone * 0.0004
    # steel: black paint, chipped to the metal at the edges, a little rust in the corners
    on = k == 2
    s.paint(on, hexed("2a2b2d") * (1 + 0.1 * mid)[:, None], 0.42)
    chip = on * step(0.75 * np.clip(edge, 0, 1) + 0.55 * mid + 0.25 * fine, 0.42, 0.50)
    s.paint(chip, hexed("9a9890"), 0.55, 1.0)
    s.height -= chip * 0.00008
    s.paint(on * np.clip(-edge, 0, 1) * 0.7, hexed("5d3b22"), 0.12, 0.0)
    # the band: a belt's brown leather, sewn along both sides, dark with sweat underneath
    on = k == 3
    up = np.sin(np.clip(t, 0, np.pi))
    half = 0.0100 + 0.0065 * h.step(up, 0.35, 0.75)
    run = t * 0.115
    grain = np.abs(noise(p, 0.0016, 108, 3, 0.6))
    s.paint(on, hexed("4a3526") * (1 + 0.20 * big + 0.12 * mid)[:, None], 0.38)
    s.height -= on * 0.00008 * (1 - step(grain, 0.0, 0.2))
    s.paint(on * np.clip(0.6 * np.clip(edge, 0, 1) + 0.45 * step(mid + 0.4 * big, 0.2, 1.0), 0, 0.7) * (da > 0), hexed("8a6c4d"), 0.28)
    s.paint(on * (da < 0) * 0.6, hexed("211a15"), 0.35)
    thread(s, on * stitches(half - np.abs(y), run, 0.0030, 0.0040, 0.0016, 0.0009), hexed("b3a88f"), 0.0003)
    # the tape: cloth, wound over the break, its edge lifting, grey with handling (neutral: the game lays the team's colour over it)
    at = run - 0.115 * 2.18 + 0.12 * y
    wind = (k == 4).astype(float)
    cloth = noise(np.stack([run, y], 1), (0.0009, 0.0030), 109, 2) + noise(np.stack([run, y], 1), (0.0030, 0.0009), 110, 2)
    s.paint(wind, hexed("b4b2ae") * (1 + 0.10 * cloth + 0.12 * mid)[:, None], 0.22, 0.0)
    s.height += wind * (0.0006 + 0.00010 * cloth + 0.0004 * step(at + 0.12 * y, 0.0020, 0.0024))
    s.shade(1 - 0.45 * on * bump(np.abs(at) - 0.0136, 0.0010) - 0.35 * wind * bump(at + 0.12 * y - 0.0020, 0.0006))
    s.paint(wind * np.clip(0.45 * step(mid + 0.5 * big, 0.0, 1.0) + 0.35 * step(np.abs(y), half * 0.7, half), 0, 0.7), hexed("57534c"), 0.25)
    s.paint(np.clip(0.22 + 0.35 * big + 0.25 * mid, 0, 0.45) * (s.N[:, 2] > 0.1), DUST * 0.8, 0.12, 0.0)


def _grime(s, k=1.0):
    big, mid = noise(s.co, 0.045, 131, 4), noise(s.co, 0.011, 132, 4, 0.6)
    s.paint(k * np.clip(0.12 + 0.30 * big + 0.22 * mid, 0, 0.5) * (0.6 + 0.4 * step(s.N[:, 2], -0.2, 0.6)), DUST, 0.08)


def beanie(s):
    """Thick grey-green wool: stitches in the ribs, felted and pilled, one hole darned in another yarn, a cloth label on the cuff."""
    import hats as h
    p, cuff = s.co, s.piece == 1
    a, up = h.round_(p), -h.BELOW["beanie"](p)
    big, mid, fine = noise(p, 0.040, 121, 4), noise(p, 0.009, 122, 4, 0.6), noise(p, 0.0016, 123, 3, 0.7)
    s.colour[:] = hexed("4b5046") * (1 + 0.10 * big + 0.08 * mid)[:, None]
    s.smooth[:] = 0.08
    # stitches: v's one over another down every rib
    round_, tall = a * h.RIBS / (2 * np.pi) * 2, up / 0.0042
    across = (round_ + 0.5) % 1 - 0.5
    v = np.abs(((tall + 0.9 * np.abs(across) * 2) + 0.5) % 1 - 0.5) * 2
    top = 1 - step(p[:, 2], 1.790, 1.812)
    knit = (1 - v ** 2) * (1 - 0.5 * (2 * np.abs(across)) ** 4)
    s.height += (0.00045 * knit - 0.0003) * (0.35 + 0.65 * top)
    ridge = np.cos(a * h.RIBS) * top
    s.shade(0.80 + 0.13 * knit + 0.11 * ridge)
    s.height += 0.00010 * fine
    pill = step(noise(p, 0.0035, 124, 2), 0.95, 1.25)
    s.height += 0.0004 * pill
    s.paint(0.35 * pill, hexed("7c8072"))
    # (the cuff's free edge, turned over: a chain of stitches, dark under it)
    lip = cuff * bump(up - h.FOLD + 0.0012, 0.0016)
    s.paint(0.4 * lip, hexed("666a5c"))
    s.shade(1 - 0.45 * (1 - cuff) * (1 - step(up, h.FOLD, h.FOLD + 0.007)))
    # a darn: long stitches of rust yarn, woven over and under
    q = np.stack([(a - 0.62) * 0.088, p[:, 2] - 1.774], 1)
    on = (1 - cuff) * (1 - step(np.hypot(q[:, 0] / 0.0115, q[:, 1] / 0.0095) + 0.16 * noise(q, 0.004, 125, 2), 0.86, 1.02))
    warp, weft = np.abs((q / 0.0019 + 0.5) % 1 - 0.5).T * 2
    over = (np.floor(q[:, 0] / 0.0019 + 0.5) + np.floor(q[:, 1] / 0.0019 + 0.5)) % 2
    yarn = np.where(over > 0, 1 - warp ** 2, 1 - weft ** 2)
    s.paint(on, hexed("8a4a2c") * (0.55 + 0.6 * yarn)[:, None], 0.1)
    s.height += on * (0.0005 * yarn + 0.0002)
    # the label: a strip of tape sewn on by its corners, its print long gone
    q = np.stack([(a + 0.42) * 0.094, up - 0.019], 1)
    tag = cuff * (1 - step(np.maximum(np.abs(q[:, 0]) - 0.0145, np.abs(q[:, 1]) - 0.0070), 0, 0.0004))
    s.paint(tag, hexed("a79f8a") * (1 + 0.10 * mid + 0.06 * noise(q, (0.0006, 0.004), 126, 2))[:, None], 0.15)
    s.height += tag * 0.0006
    thread(s, tag * stitches(np.maximum(np.abs(q[:, 0]) - 0.0145, np.abs(q[:, 1]) - 0.0070) + 0.0016, q[:, 0] + q[:, 1], 0.0024, 0.0016, 0.0005), hexed("3c3a34"), 0.0002)
    _grime(s, 0.8)


def cap(s):
    """Olive cotton twill washed pale: six panels sewn together, eyelets, a peak with its rows of stitching, white at the edge
    where the cloth has worn through, a tide of dried sweat over the band."""
    import hats as h
    p = s.co
    crown, bill, knob = (s.piece == k for k in range(3))
    a, up = h.round_(p), -h.BELOW["cap"](p)
    big, mid, fine = noise(p, 0.040, 141, 4), noise(p, 0.009, 142, 4, 0.6), noise(p, 0.0014, 143, 3, 0.7)
    s.colour[:] = hexed("5d5a45") * (1 + 0.12 * big + 0.08 * mid)[:, None]
    s.smooth[:] = 0.12
    x, out, over, rim = h.peak(p)
    flat = np.where(bill[:, None], np.stack([x, out], 1), np.stack([a * 0.085, up], 1))
    twill = np.sin((flat[:, 0] + flat[:, 1]) * 2 * np.pi / 0.0016)
    s.height += 0.00005 * twill + 0.00005 * fine
    s.shade(1 + 0.05 * twill)
    r = np.hypot(p[:, 0], p[:, 1] - 0.004)
    k = a / (np.pi / 3)
    side = (k - np.round(k)) * (np.pi / 3) * r
    on = crown * (r > 0.008)
    s.shade(1 - 0.55 * on * bump(side, 0.0007))
    s.paint(on * 0.40 * bump(np.abs(side) - 0.0014, 0.0008) * step(mid + 0.5 * big, -0.5, 0.6), hexed("a19b80"))
    thread(s, on * stitches(np.abs(side) - 0.0042, p[:, 2], 0.0026, 0.0010, 0.0006), hexed("8a8468"), 0.0002)
    # (eyelets: one in the middle of each panel, whipped round with thread)
    hole = np.hypot(((k + 0.5) - np.round(k + 0.5)) * (np.pi / 3) * r, r - 0.056)
    s.paint(on * (1 - step(hole, 0.0044, 0.0050)), hexed("6f6a50"), 0.2)
    s.height += on * 0.0005 * bump(hole - 0.0032, 0.0011)
    s.paint(on * (1 - step(hole, 0.0016, 0.0021)), hexed("14130f"), 0.05)
    # the band and the sweat over it
    thread(s, crown * stitches(np.abs(up - 0.0150) - 0.0, a * 0.085, 0.0026, 0.0010, 0.0006), hexed("8a8468"), 0.0002)
    tide = up - 0.026 - 0.006 * noise(np.stack([a * 0.085, 0 * a], 1), 0.030, 144, 3)
    s.shade(1 - 0.28 * crown * (1 - step(tide, -0.002, 0.002)) * (1 - 0.3 * mid))
    s.paint(0.38 * crown * bump(tide - 0.0012, 0.0016) * step(mid + big, -0.6, 0.8), hexed("b5ae99"))
    # the peak: rows of stitching, its edge worn to the white of the board
    for row in range(1, 7):
        thread(s, bill * stitches(rim + 0.0068 * row, np.arctan2(x, out + 0.02) * 0.08, 0.0028, 0.0011, 0.0006), hexed("847e63"), 0.00025)
        s.height -= bill * 0.00012 * bump(rim + 0.0068 * row, 0.0012)
    worn = bill * step(rim + 0.0022 * mid + 0.0010 * fine, -0.0026, -0.0002)
    s.paint(0.75 * worn, hexed("a8a18b"), 0.05)
    s.paint(bill * step(rim + 0.003 * mid, -0.0010, 0.0008) * step(noise(p, 0.012, 145, 3), 0.2, 0.7), hexed("c4bda8"), 0.05)
    s.height += worn * 0.0002 * fine
    s.shade(1 - 0.35 * bill * step(-s.N[:, 2], 0.1, 0.6))
    s.paint(0.30 * bill * step(noise(p, 0.022, 146, 3), 0.35, 0.9), hexed("35301f"))                 # (a thumb's dark mark where it is pulled down)
    s.shade(1 - 0.10 * knob)
    _grime(s, 0.9)


def beret(s):
    """Wine-red wool felt gone brown along the folds, moth holes, lint; a band of old leather with its stitches."""
    import hats as h
    p = s.co
    felt, band, stalk = (s.piece == k for k in range(3))
    a, up = h.round_(p), -h.BELOW["beret"](p)
    big, mid, fine = noise(p, 0.045, 151, 4), noise(p, 0.010, 152, 4, 0.65), noise(p, 0.0013, 153, 3, 0.75)
    s.colour[:] = hexed("5c2026") * (1 + 0.14 * big + 0.12 * mid + 0.10 * fine)[:, None]
    s.smooth[:] = 0.07
    s.height += 0.00022 * fine + 0.00025 * mid
    edge = np.clip(s.crest / 0.0010, -1, 1)
    s.paint(0.26 * np.clip(edge, 0, 1) * step(mid + big, -0.6, 0.8), hexed("7a453f"))
    s.shade(1 - 0.30 * np.clip(-edge, 0, 1))
    fibre = step(np.abs(noise(p, (0.0010, 0.0060, 0.0040), 154, 2)), 0.05, 0.0) * step(noise(p, 0.02, 155, 2), 0.1, 0.8)
    s.paint(0.5 * felt * fibre, hexed("a5988a"))
    s.height += felt * 0.00012 * fibre
    moth = felt * step(noise(p, 0.0085, 156, 2), 1.22, 1.30) * (up > 0.022)
    s.paint(moth, hexed("1d0f0e"), 0.05)
    s.height -= 0.0008 * moth
    s.paint(0.3 * felt * step(noise(p, 0.030, 157, 4), 0.55, 1.05), hexed("4a372c"))
    grain = np.abs(noise(p, 0.0016, 158, 3, 0.6))
    s.paint(band, hexed("2c2019") * (1 + 0.2 * mid)[:, None], 0.36)
    s.height -= band * 0.0001 * (1 - step(grain, 0, 0.2))
    s.paint(band * np.clip(0.7 * np.clip(edge, 0, 1) + 0.4 * step(mid, 0.3, 1.0), 0, 0.8), hexed("7b5b41"), 0.25)
    thread(s, band * stitches(up - 0.0092, a * 0.085, 0.0032, 0.0018, 0.0006), hexed("a28f73"), 0.0002)
    _grime(s, 0.9)


def torch(s):
    """Elastic gone slack and grey, a lamp of scuffed amber plastic, a dull steel plate, clouded lens, the battery's black box."""
    import hats as h
    p = s.co
    band, strap, plate, case, lens, pack, cable, slides = (s.piece == k for k in range(8))
    big, mid, fine = noise(p, 0.030, 161, 4), noise(p, 0.007, 162, 4, 0.65), noise(p, 0.0016, 163, 3, 0.75)
    edge = np.clip(s.crest / 0.0005, -1, 1)
    scratch = 1 - step(np.abs(noise(np.stack([p[:, 0] + 0.5 * p[:, 2], (p[:, 2] - 0.5 * p[:, 0]) * 0.08], 1), 0.0035, 164, 2)), 0.0, 0.05)
    web = band | strap
    a = h.round_(p)
    high = np.where(band, -h.TORCH(p), p[:, 0])
    run = np.where(band, a * 0.088, np.arctan2(p[:, 1], p[:, 2] - 1.70) * 0.095)
    s.paint(web, hexed("2b2c2f") * (1 + 0.10 * big + 0.08 * mid)[:, None], 0.12)
    s.paint(web * bump(np.abs(high) - 0.0052, 0.0011), hexed("8c8a80"), 0.12)
    cord = np.cos(run * 2 * np.pi / 0.0015) * np.cos(high * 2 * np.pi / 0.0022)
    s.height += web * (0.00016 * cord + 0.0002 * np.cos(high * 2 * np.pi / 0.0044))
    s.shade(1 + web * 0.12 * cord)
    s.paint(web * 0.5 * step(np.abs(high), 0.0085, 0.0125) * step(mid, -0.3, 0.6), hexed("6e6a60"))
    s.paint(plate, hexed("37383a") * (1 + 0.1 * mid)[:, None], 0.42, 0.0)
    s.paint(plate * step(0.8 * np.clip(edge, 0, 1) + 0.5 * mid, 0.45, 0.6), hexed("97948a"), 0.5, 1.0)
    s.paint(case, hexed("a8701f") * (1 + 0.08 * big + 0.05 * fine)[:, None], 0.40)
    s.paint(pack | slides, hexed("29292b") * (1 + 0.08 * big + 0.05 * fine)[:, None], 0.38)
    s.paint(cable, hexed("1c1c1e"), 0.42)
    hard = case | pack | slides
    s.paint(hard * np.clip(0.75 * np.clip(edge, 0, 1) * (0.5 + 0.6 * mid) + 0.5 * scratch * step(mid + big, -0.1, 0.6), 0, 0.8), np.where(case[:, None], hexed("d0aa66"), hexed("74726c")), 0.24)
    s.paint(hard * np.clip(np.clip(-edge, 0, 1) * 0.85 + 0.30 * step(big + 0.5 * mid, 0.1, 0.9), 0, 0.8), hexed("3b3226"), 0.15)
    s.height -= hard * 0.00005 * scratch
    # the lens: a pale dish behind clouded plastic, three lamps in it
    F = p[lens].mean(0) if lens.any() else np.zeros(3)
    r = np.hypot(p[:, 0] - F[0], p[:, 2] - F[2])
    t = np.arctan2(p[:, 2] - F[2], p[:, 0] - F[0])
    s.paint(lens, hexed("8f9390") * (1 - 0.35 * step(r, 0.004, 0.0105))[:, None], 0.72)
    lamp = np.hypot(r - 0.0050, 0.0050 * (((t - np.pi / 2) / (2 * np.pi / 3) + 0.5) % 1 - 0.5) * 2 * np.pi / 3)
    s.paint(lens * (1 - step(lamp, 0.0024, 0.0029)), hexed("5a5d5a"), 0.75)
    s.paint(lens * (1 - step(lamp, 0.0013, 0.0018)), hexed("cfc79a"), 0.8)
    s.paint(lens * 0.5 * scratch, hexed("b9bab4"), 0.45)
    _grime(s, 0.55)


def glasses(s):
    """Steel wire, its lacquer gone at the touch, tips of brown plastic, one hinge bound with grey tape."""
    p = s.co
    rim, hinge, temple, tip, arm, pad, bridge = (s.piece == k for k in range(7))
    mid, fine = noise(p, 0.006, 172, 4, 0.65), noise(p, 0.0012, 173, 3, 0.75)
    s.paint(np.ones(len(p)), hexed("87847d") * (1 + 0.08 * mid)[:, None], 0.62, 1.0)
    s.paint((rim | temple | bridge) * step(mid + 0.3 * fine, 0.25, 0.05), hexed("3a3633"), 0.52, 0.35)
    s.paint(np.clip(0.4 * step(-mid, 0.5, 1.0) + 0.8 * hinge * step(mid, 0, 0.6), 0, 0.8), hexed("4c3a27"), 0.2, 0.2)
    s.paint(tip, hexed("4a3021") * (1 + 0.25 * mid)[:, None], 0.5, 0.0)
    s.paint(pad, hexed("a59f88"), 0.55, 0.0)
    bound = (np.hypot(p[:, 0] - 0.0600, (p[:, 1] + 0.1050) * 0.8) < 0.0085) & (p[:, 0] > 0.0520)
    s.paint(bound, hexed("9a968c") * (0.85 + 0.2 * np.cos(p[:, 1] * 2 * np.pi / 0.0021) + 0.1 * mid)[:, None], 0.18, 0.0)
