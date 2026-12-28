"""Where the seams, bands and pockets of the garments run, by where a point of the cloth was cut (metres, the rest pose): the same
lines cut the game mesh's islands (tailor.py) and are stitched, worn and soiled in the maps (paint.py). Plain numpy."""
import numpy as np

from maths import step

# joints of the figure's left side (figure.bones)
S, E, W = np.array((0.187, 0.022, 1.4464)), np.array((0.35, 0.0331, 1.2378)), np.array((0.4932, 0.0021, 1.0495))
ARM1, ARM2 = np.linalg.norm(E - S), np.linalg.norm(W - E)
HIP, KNEE, ANKLE = np.array((0.092, 0.004, 0.900)), np.array((0.0985, -0.010, 0.520)), np.array((0.1005, 0.018, 0.060))
WAIST, CROTCH = 1.015, 0.845                      # (one waist for all trousers: every top hangs over it, or is tucked into it)


def mirrored(p):
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    return q


def polygon(x, y, pts):
    """The signed distance from a polygon's outline (< 0 inside)."""
    pts = np.asarray(pts, float)
    d, inside = np.full(np.shape(x), 9.0), np.zeros(np.shape(x), bool)
    for a, b in zip(pts, np.roll(pts, -1, 0)):
        ab = b - a
        t = np.clip(((x - a[0]) * ab[0] + (y - a[1]) * ab[1]) / (ab @ ab), 0, 1)
        d = np.minimum(d, np.hypot(x - a[0] - t * ab[0], y - a[1] - t * ab[1]))
        with np.errstate(divide="ignore", invalid="ignore"):
            inside ^= ((a[1] > y) != (b[1] > y)) & (x < ab[0] * (y - a[1]) / ab[1] + a[0])
    return np.where(inside, -d, d)


def armhole_edge(p):
    """How far a point is from the hole a sleeveless top's arm goes through (< 0: cut away with the arm): the edge runs from the
    shoulder's end in round the front and the back of the joint and out again to the armpit; below that all that is out past the flank goes."""
    q = mirrored(p)
    edge = np.interp(q[..., 2], (0.90, 1.21, 1.252, 1.285, 1.33, 1.38, 1.43, 1.50), (0.262, 0.252, 0.226, 0.202, 0.182, 0.172, 0.171, 0.174))
    return edge - q[..., 0]


def neckline(P, p):
    """How far a point is from the edge of a top's hole for the neck (< 0: in it)."""
    r, back, fall, deep = P.NECK
    q = mirrored(p)
    dy = q[..., 1] - 0.036
    ry = np.where(dy < 0, deep * r, 0.085)
    oval = (np.sqrt((q[..., 0] / r) ** 2 + (dy / ry) ** 2) - 1.0) * r
    line = (back - fall * (0.095 - q[..., 1])) - q[..., 2]
    over = (back + 0.055 - 0.40 * (0.095 - q[..., 1])) - q[..., 2]                       # … and all that is over the neck's root
    return np.minimum(np.maximum(oval, line), np.where(q[..., 0] < 0.13, over, 1.0)) + 1.0 * (q[..., 2] < 1.38)


def pouch(d, deep, soft=0.007):
    """A patch pocket with something in it: `d` the distance from its outline; fullest under its middle."""
    return deep * (0.45 * step(-d, -0.001, soft) + 0.55 * step(-d, 0.0, 0.045))


class Top:
    """A top's cut in numbers (metres) and its coordinates: the numbers cut the cloth (tops.py), the coordinates place its islands
    (tailor.py) and everything painted on it (paint*.py)."""
    HEM, BAND = 0.930, 0.062                       # the hem's height, its rib's width (0: none)
    CUFF_AT, CUFF = 0.022, 0.068                   # the cuff's edge past the wrist's joint, its width
    END = None                                     # … or how far down the arm a rolled sleeve ends
    ARMHOLE = 0.212                                # the seam's place at the height of 1.30: a dropped shoulder's lies farther out
    OPENS = None                                   # opened down the front from the neck to this height
    # the body's section by height: half width, front, back
    Z = (0.88, 0.930, 0.990, 1.025, 1.10, 1.20, 1.28, 1.36, 1.44)
    WIDE = (0.182, 0.182, 0.184, 0.200, 0.198, 0.200, 0.205, 0.200, 0.17)
    FRONT = (-0.146, -0.146, -0.147, -0.160, -0.158, -0.154, -0.150, -0.140, -0.10)
    BACK = (0.118, 0.118, 0.119, 0.130, 0.120, 0.115, 0.118, 0.115, 0.10)
    ARM = (0.073, 0.060, 0.044, 0.036, 0.034)      # the sleeve's radius at the shoulder, the elbow, over the cuff, in it, at its edge
    OVER = 0.013                                   # how far off the shoulders and the chest it lies
    NECK = (0.088, 1.512, 0.46, 1.12)              # the neckline: half width, its height at the nape, its fall to the front, how deep the oval is in front
    # sewn: how much longer the sleeves and the body are than the wearer, how much wider, how uneven, the cuff's radius
    SEWN = dict(sleeve=1.11, length=1.09, wide=1.0, loose=1.05, uneven=0.009, cuff=0.030, drawn=0.14)
    CLOTH = dict(weight=0.38, bend=6e-6, ribbed=1.5)              # kg/m², N·m, how much stiffer the ribs are
    SLEEVES = True
    TUCKED, GRIPS, CELL = False, False, 0.005      # tucked into the trousers; its cuffs held where the wrist grips them; how fine the cloth is
    FACING = 0.018                                 # how deep its edges are turned in
    DRAWN_UP = 0.0                                 # how far its hung sleeves are drawn back off the hand
    HANGS = 0.4                                    # how freely it falls from a belly (1: straight down from its fullest line)
    PARTS = None                                   # a long coat's opening in front and behind: where across, up to which height (vents.py)
    SLIM, GAP = 0.45, 0.005                        # how much of the sleeve's air goes once the arm hangs; how far off the skin it stays

    def __init__(self, cut):
        q = mirrored(cut)
        x, y, z = q[..., 0], q[..., 1], q[..., 2]
        self.x, self.y, self.z = np.asarray(cut)[..., 0], y, z
        self.armhole = x - (self.ARMHOLE + 0.06 * (z - 1.30))              # > 0: the sleeve
        self.armhole = np.where((z < 1.22) & (x < 0.255), np.minimum(self.armhole, -0.05), self.armhole)              # (never the flank below it)
        if not self.SLEEVES:
            self.armhole = np.minimum(self.armhole, -0.001)
        self.sleeve = self.armhole > 0
        self.side = y - np.interp(z, (1.30, 1.45), (-0.012, 0.014))        # < 0: the front
        u1, u2 = (E - S) / ARM1, (W - E) / ARM2
        t = (q - E) @ (u1 + u2) > 0
        self.along = np.where(t, ARM1 + (q - E) @ u2, (q - S) @ u1)        # down the arm from the shoulder's joint
        off = q - np.where(t[..., None], E + u2 * ((q - E) @ u2)[..., None], S + u1 * ((q - S) @ u1)[..., None])
        up = off[..., 0] * 0.788 + off[..., 2] * 0.616
        self.round = np.arctan2(off[..., 1], up)                           # round the arm: 0 on its top, ±π along the underarm seam
        self.under = np.where(up < 0, off[..., 1], 0.05)
        self.thick = np.linalg.norm(off, axis=-1)
        self.cuff = self.along - (self.end() - self.CUFF)                  # > 0: the cuff
        self.band = self.HEM + self.BAND - z                               # > 0: the hem's rib
        self.u = np.where(self.sleeve, self.round * 0.055, np.arctan2(self.x, -(y + 0.015)) * 0.175)
        self.v = np.where(self.sleeve, -self.along, z)

    @classmethod
    def end(cls):
        return ARM1 + ARM2 + cls.CUFF_AT if cls.END is None else cls.END

    def high(self):
        """How far what is sewn on stands out of the cloth (bellows pockets, flaps), metres."""
        return np.zeros(np.shape(self.z))

    def panel(self):
        """Islands: front, back, a sleeve each side."""
        return np.where(self.sleeve, np.where(self.x > 0, 2, 3), np.where(self.side > 0, 1, 0))


class Hoodie(Top):
    """Fleece: set-in sleeves off a dropped shoulder, side seams, a ribbed hem and cuffs, a kangaroo pocket, a hood."""
    POCKET = ((-0.150, 1.004), (0.150, 1.004), (0.150, 1.052), (0.098, 1.190), (-0.098, 1.190), (-0.150, 1.052))

    def __init__(self, cut):
        super().__init__(cut)
        self.pocket = np.where(self.sleeve | (self.side > 0), 0.05, polygon(self.x, self.z, self.POCKET))


class Shirt(Top):
    """A cotton shirt tucked into the trousers: a buttoned placket, a chest pocket, cuffs, a soft collar with its top button open."""
    HEM, BAND = 0.985, 0.0
    CUFF_AT, CUFF = 0.020, 0.058
    ARMHOLE = 0.203
    OPENS, SPREAD = 1.418, 0.20
    TUCKED, CELL, HANGS = True, 0.004, 0.0
    SLIM = 0.60
    WIDE = (0.176, 0.176, 0.178, 0.188, 0.188, 0.186, 0.194, 0.195, 0.17)
    FRONT = (-0.136, -0.136, -0.137, -0.150, -0.150, -0.148, -0.147, -0.139, -0.10)
    BACK = (0.114, 0.114, 0.115, 0.122, 0.112, 0.102, 0.108, 0.113, 0.10)
    ARM = (0.066, 0.053, 0.043, 0.037, 0.036)
    OVER = 0.009
    NECK = (0.071, 1.522, 0.42, 1.10)
    SEWN = dict(sleeve=1.07, length=1.030, wide=1.020, loose=1.05, uneven=0.009, cuff=0.034, drawn=0.0)
    CLOTH = dict(weight=0.16, bend=2.0e-6, ribbed=12.0)
    POCKET = ((-0.052, 0.062), (0.052, 0.062), (0.052, -0.044), (0.0, -0.062), (-0.052, -0.044))
    BUTTONS = (1.400, 1.318, 1.236, 1.154, 1.072)

    def __init__(self, cut):
        super().__init__(cut)
        self.front = np.where(self.sleeve | (self.side > 0), 0.5, self.x)
        self.placket = np.abs(self.front - 0.0) - 0.0165                   # < 0: the buttoned strip
        self.pocket = np.where(self.sleeve | (self.side > 0), 0.05, polygon(self.x - 0.098, self.z - 1.285, self.POCKET))       # (his left chest)
        self.yoke = np.where(self.sleeve | (self.side < 0), 0.05, self.z - 1.385)


class Rolled(Shirt):
    """The shirt under the vest, its sleeves rolled over the elbows."""
    END = ARM1 + 0.055
    CUFF, CELL = 0.062, 0.005
    ARM = (0.066, 0.056, 0.054, 0.055, 0.055)
    SEWN = dict(sleeve=1.04, length=1.05, wide=1.0, loose=1.06, uneven=0.006, cuff=0.053, drawn=0.0)


class Vest(Top):
    """A quilted work vest over the shirt: a zip, four pockets with flaps, bound armholes."""
    SLEEVES = False
    HEM, BAND = 0.975, 0.0
    OPENS = 1.330
    WIDE = (0.190, 0.191, 0.194, 0.202, 0.204, 0.207, 0.213, 0.208, 0.17)
    FRONT = (-0.160, -0.161, -0.163, -0.169, -0.170, -0.168, -0.164, -0.155, -0.11)
    BACK = (0.129, 0.130, 0.133, 0.139, 0.132, 0.127, 0.129, 0.131, 0.11)
    OVER = 0.020
    NECK = (0.090, 1.505, 0.50, 1.15)
    SEWN = dict(sleeve=1.0, length=1.02, wide=1.0, loose=1.0, uneven=0.005, cuff=0.03, drawn=0.0)
    HANGS = 0.8
    CLOTH = dict(weight=0.55, bend=6e-5, ribbed=1.0)
    CHEST = ((-0.050, 0.058), (0.050, 0.058), (0.050, -0.058), (-0.050, -0.058))
    LOW = ((-0.066, 0.070), (0.066, 0.070), (0.066, -0.070), (-0.066, -0.070))

    def __init__(self, cut):
        super().__init__(cut)
        ahead = self.side < 0
        x = np.abs(self.x)
        self.front = np.where(ahead, self.x, 0.5)
        self.chest = np.where(ahead, polygon(x - 0.100, self.z - 1.272, self.CHEST), 0.05)
        self.low = np.where(ahead, polygon(x - 0.103, self.z - 1.080, self.LOW), 0.05)
        self.flaps = np.maximum(np.where(self.chest < 0.002, self.z - (1.272 + 0.022), -1), np.where(self.low < 0.002, self.z - (1.080 + 0.030), -1))       # > 0: under a flap
        self.arm_edge, self.neck_edge, self.hem = armhole_edge(cut), neckline(type(self), cut), self.z - self.HEM

    def high(self):
        return pouch(self.chest, 0.0085) + pouch(self.low, 0.0110) + 0.0022 * step(self.flaps, -0.001, 0.002)


class Jumper(Top):
    """A thick hand-knitted jumper hanging over the hips: a ribbed crew neck, long ribs, darned at an elbow."""
    HEM, BAND = 0.900, 0.075
    CUFF_AT, CUFF = 0.030, 0.080
    ARMHOLE = 0.218
    WIDE = (0.186, 0.186, 0.188, 0.204, 0.203, 0.204, 0.209, 0.203, 0.17)
    FRONT = (-0.152, -0.152, -0.153, -0.164, -0.161, -0.157, -0.153, -0.142, -0.10)
    BACK = (0.122, 0.122, 0.123, 0.133, 0.124, 0.119, 0.121, 0.117, 0.10)
    ARM = (0.076, 0.063, 0.048, 0.037, 0.035)
    OVER = 0.014
    NECK = (0.080, 1.518, 0.42, 1.10)
    SEWN = dict(sleeve=1.07, length=1.07, wide=1.0, loose=1.03, uneven=0.010, cuff=0.032, drawn=0.12)
    CLOTH = dict(weight=0.55, bend=2.2e-5, ribbed=1.5)
    GRIPS = True


class Parka(Top):
    """A field parka down to the thighs: a storm flap over the zip, four pockets, a hood with a matted trim."""
    HEM, BAND = 0.745, 0.0
    DRAWN_UP = 0.042
    CUFF_AT, CUFF = 0.008, 0.050                   # (a wide stiff cuff slides down over the hand by all the length it is sewn: to the thumb's root, no farther)
    ARMHOLE = 0.216
    OPENS = 1.405
    Z = (0.66, 0.80, 0.930, 1.025, 1.10, 1.20, 1.28, 1.36, 1.44)
    WIDE = (0.212, 0.210, 0.208, 0.207, 0.206, 0.208, 0.213, 0.206, 0.17)
    FRONT = (-0.160, -0.163, -0.168, -0.170, -0.168, -0.164, -0.158, -0.146, -0.10)
    BACK = (0.134, 0.137, 0.140, 0.138, 0.130, 0.124, 0.125, 0.120, 0.10)
    ARM = (0.080, 0.067, 0.054, 0.047, 0.047)
    OVER = 0.018
    SEWN = dict(sleeve=1.040, length=1.03, wide=1.0, loose=1.05, uneven=0.010, cuff=0.043, drawn=0.0)
    HANGS = 0.85
    CLOTH = dict(weight=0.50, bend=2.2e-5, ribbed=8.0)
    CHEST = ((-0.056, 0.062), (0.056, 0.062), (0.056, -0.062), (-0.056, -0.062))
    LOW = ((-0.076, 0.090), (0.076, 0.090), (0.076, -0.090), (-0.076, -0.090))
    PARTS = ((0.034, 0.990), (0.004, 0.930))       # (its zip opens from below too, along the storm flap's edge)

    def __init__(self, cut):
        super().__init__(cut)
        ahead = (self.side < 0) & ~self.sleeve
        x = np.abs(self.x)
        self.front = np.where(ahead, self.x, 0.5)
        self.chest = np.where(ahead, polygon(x - 0.108, self.z - 1.262, self.CHEST), 0.05)
        self.low = np.where(ahead, polygon(x - 0.124, self.z - 0.935, self.LOW), 0.05)
        self.flaps = np.maximum(np.where(self.chest < 0.002, self.z - (1.262 + 0.024), -1), np.where(self.low < 0.002, self.z - (0.935 + 0.044), -1))

    def high(self):
        storm = 0.0032 * step(0.030 - np.abs(self.front - 0.004), 0.0, 0.004)                                 # (the flap over the zip)
        return pouch(self.chest, 0.0075) + pouch(self.low, 0.0120) + 0.0024 * step(self.flaps, -0.001, 0.002) + storm


class Tracksuit(Top):
    """A tracksuit's jacket: a zip up to a stand collar, stripes down the sleeves, ribs."""
    HEM, BAND = 0.935, 0.050
    CUFF_AT, CUFF = 0.018, 0.055
    ARMHOLE = 0.207
    OPENS = 1.355
    ARM = (0.069, 0.056, 0.043, 0.036, 0.034)
    OVER = 0.011
    NECK = (0.080, 1.516, 0.42, 1.12)
    SEWN = dict(sleeve=1.09, length=1.08, wide=1.0, loose=1.05, uneven=0.007, cuff=0.031, drawn=0.12)
    CLOTH = dict(weight=0.24, bend=4e-6, ribbed=2.0)
    POCKET = 0.135

    def __init__(self, cut):
        super().__init__(cut)
        ahead = (self.side < 0) & ~self.sleeve
        self.front = np.where(ahead, self.x, 0.5)
        self.pocket = np.where(ahead & (self.z > 1.03) & (self.z < 1.17), np.abs(self.x) - self.POCKET + 0.25 * (self.z - 1.10), 0.5)


class Trench(Top):
    """A trench coat to the knees: lapels, two rows of buttons, a belt, storm flap, straps on the shoulders and cuffs."""
    HEM, BAND = 0.600, 0.0
    FACING = 0.045                                 # (it stands open: from above one looks in past its edge)
    DRAWN_UP = 0.042
    CUFF_AT, CUFF = 0.008, 0.055
    ARMHOLE = 0.210
    OPENS = 1.285
    Z = (0.50, 0.70, 0.95, 1.080, 1.165, 1.22, 1.28, 1.36, 1.44)
    WIDE = (0.236, 0.224, 0.208, 0.197, 0.189, 0.198, 0.208, 0.203, 0.17)
    FRONT = (-0.184, -0.177, -0.168, -0.161, -0.156, -0.159, -0.156, -0.144, -0.10)
    BACK = (0.166, 0.156, 0.142, 0.124, 0.112, 0.112, 0.118, 0.118, 0.10)
    ARM = (0.076, 0.063, 0.052, 0.047, 0.047)
    OVER = 0.015
    NECK = (0.082, 1.515, 0.44, 1.12)
    SEWN = dict(sleeve=1.040, length=1.03, wide=1.0, loose=1.05, uneven=0.010, cuff=0.045, drawn=0.0)
    HANGS = 0.85
    CLOTH = dict(weight=0.42, bend=1.6e-5, ribbed=6.0)
    PARTS = ((0.030, 1.125), (0.004, 0.920))
    BELT = (1.140, 1.187)                          # (as cut: hung, it sags a hand lower, to his waist; on the hips it bent with his thighs)

    def __init__(self, cut):
        super().__init__(cut)
        ahead = (self.side < 0) & ~self.sleeve
        self.front = np.where(ahead, self.x, 0.5)
        self.belt = np.where(self.sleeve, 0.05, np.abs(self.z - sum(self.BELT) / 2) - (self.BELT[1] - self.BELT[0]) / 2)

    def high(self):
        return -0.005 * np.exp(-(np.maximum(self.belt, 0) / 0.012) ** 2) * (self.belt < 0.045)           # (drawn in by its belt)


class Trousers:
    """Trousers' cut in numbers and their coordinates. The waist and the seat are everybody's: only the legs differ."""
    LEG_END, SLOPE = 0.082, 0.10                   # the hem's height, longer at the back by this much a metre
    LEG = (0.086, 0.067, 0.056)                    # the leg's radius at the hip, the knee, the hem
    DEEP = 1.25                                    # how much deeper than wide it is at the hem
    CUFF = 0.0                                     # a rib round the ankle
    SEWN = dict(length=0.97, loose=1.02, uneven=0.007, cuff=0.040)
    SETTLED = (0.0042, 0.0040)                     # how deep the folds over the ankles and behind the knees are
    BELTED = False
    CLOTH = dict(weight=0.45, bend=1.2e-5, hemmed=14.0)

    def __init__(self, cut):
        q = mirrored(cut)
        x, y, z = q[..., 0], q[..., 1], q[..., 2]
        self.x, self.y, self.z = np.asarray(cut)[..., 0], y, z
        axis = np.stack([np.interp(z, (0.06, 0.52, 0.90), (ANKLE[k], KNEE[k], HIP[k])) for k in (0, 1)], -1)
        self.side = y - (axis[..., 1] - 0.004)                             # < 0: the front
        self.outer = x > axis[..., 0]
        self.out_seam = np.where(self.outer, self.side, 0.05)
        self.in_seam = np.where(~self.outer & (z < CROTCH), self.side, 0.05)
        self.rise = np.where(z > CROTCH - 0.01, x, 0.05)
        self.waist = z - (WAIST - 0.040)                                   # > 0: the waistband
        self.hem = z - self.SLOPE * (0.02 - y) - self.LEG_END              # the height over the hem's edge
        self.round = np.arctan2(x - axis[..., 0], -(y - axis[..., 1]))     # 0 the leg's front, + outwards
        self.u, self.v = self.round * 0.082 * np.sign(self.x), z

    def high(self):
        return np.zeros(np.shape(self.z))

    def panel(self):
        return np.where(self.x > 0, 0, 2) + (self.side > 0)


class Jeans(Trousers):
    """Five pockets, felled seams, a hem; mended at one knee, torn at the other."""
    BACK_POCKET = ((-0.066, 0.075), (0.066, 0.075), (0.060, -0.058), (0.0, -0.078), (-0.060, -0.058))

    def __init__(self, cut):
        super().__init__(cut)
        x, z = np.abs(self.x), self.z
        self.back_pocket = np.where(self.side > 0, polygon(x - 0.088, z - 0.895, self.BACK_POCKET), 0.05)
        self.front_pocket = np.where(self.side < 0, np.hypot((x - 0.168) / 0.066, (z - 0.985) / 0.062) * 0.064 - 0.064, 0.05)


class Slacks(Trousers):
    """Wool office trousers: slanted pockets, buttoned welts behind, what is left of a crease."""
    LEG_END = 0.076
    LEG = (0.088, 0.069, 0.058)
    SETTLED = (0.0030, 0.0030)
    BELTED = True
    SEWN = dict(length=0.99, loose=1.03, uneven=0.005, cuff=0.04)
    CLOTH = dict(weight=0.27, bend=6e-6, hemmed=6.0)

    def __init__(self, cut):
        super().__init__(cut)
        x, z = np.abs(self.x), self.z
        self.slant = np.where((self.side < 0) & (z > 0.835) & (z < WAIST - 0.040), x - 0.128 - 0.28 * (WAIST - 0.040 - z), 0.05)
        self.welt = np.where(self.side > 0, polygon(x - 0.088, z - 0.915, ((-0.062, 0.006), (0.062, 0.006), (0.062, -0.006), (-0.062, -0.006))), 0.05)
        self.crease = np.where(z < 0.80, np.abs(self.round) * 0.075, 0.05)


class Cargo(Trousers):
    """Ripstop work trousers: bellows pockets on the thighs, doubled knees, a cord in the hem."""
    LEG = (0.092, 0.077, 0.066)
    BELTED = True
    DEEP = 1.15
    SEWN = dict(length=1.02, loose=1.03, uneven=0.008, cuff=0.048)
    CLOTH = dict(weight=0.33, bend=1.0e-5, hemmed=2.0)
    CUFF = 0.022
    THIGH = ((-0.074, 0.092), (0.074, 0.092), (0.074, -0.092), (-0.074, -0.092))

    def __init__(self, cut):
        super().__init__(cut)
        x, z = np.abs(self.x), self.z
        self.thigh = np.where(self.outer, polygon((self.round - 1.62) * 0.082, z - 0.640, self.THIGH), 0.05)
        self.knee = np.where(self.side < 0, polygon(self.round * 0.075, z - 0.505, ((-0.075, 0.105), (0.075, 0.105), (0.085, 0.0), (0.075, -0.115), (-0.075, -0.115), (-0.085, 0.0))), 0.05)
        self.slant = np.where((self.side < 0) & (z > 0.835) & (z < WAIST - 0.040), x - 0.128 - 0.28 * (WAIST - 0.040 - z), 0.05)
        self.back_pocket = np.where(self.side > 0, polygon(x - 0.088, z - 0.895, ((-0.064, 0.068), (0.064, 0.068), (0.064, -0.070), (-0.064, -0.070))), 0.05)
        self.flaps = np.where(self.thigh < 0.002, z - (0.640 + 0.044), -1)

    def high(self):
        return pouch(self.thigh, 0.0130) + 0.0024 * step(self.flaps, -0.001, 0.002)


class Wide(Trousers):
    """Wide corduroys, their hems trodden down."""
    LEG_END = 0.060
    LEG = (0.092, 0.088, 0.084)
    DEEP = 1.42
    SEWN = dict(length=0.99, loose=1.04, uneven=0.007, cuff=0.04)
    CLOTH = dict(weight=0.36, bend=1.1e-5, hemmed=6.0)

    def __init__(self, cut):
        super().__init__(cut)
        x, z = np.abs(self.x), self.z
        self.slant = np.where((self.side < 0) & (z > 0.835) & (z < WAIST - 0.040), x - 0.128 - 0.28 * (WAIST - 0.040 - z), 0.05)
        self.back_pocket = np.where(self.side > 0, polygon(x - 0.088, z - 0.895, Jeans.BACK_POCKET), 0.05)


class Joggers(Trousers):
    """Fleece joggers gathered into ribs at the ankles, a drawstring at the waist."""
    LEG_END, SLOPE = 0.098, 0.0
    LEG = (0.089, 0.073, 0.050)
    DEEP = 1.0
    CUFF = 0.060
    SEWN = dict(length=1.03, loose=1.04, uneven=0.009, cuff=0.040)
    CLOTH = dict(weight=0.34, bend=6e-6, hemmed=1.5)

    def __init__(self, cut):
        super().__init__(cut)
        x, z = np.abs(self.x), self.z
        self.slant = np.where((self.side < 0) & (z > 0.835) & (z < WAIST - 0.040), x - 0.135 - 0.20 * (WAIST - 0.040 - z), 0.05)


class Flares(Trousers):
    """Jeans cut close to the knee and wide from there on."""
    LEG_END = 0.056
    LEG = (0.082, 0.062, 0.078)
    DEEP = 1.42
    SEWN = dict(length=0.98, loose=1.02, uneven=0.006, cuff=0.04)
    CLOTH = dict(weight=0.42, bend=1.2e-5, hemmed=8.0)

    def __init__(self, cut):
        super().__init__(cut)
        x, z = np.abs(self.x), self.z
        self.back_pocket = np.where(self.side > 0, polygon(x - 0.088, z - 0.895, Jeans.BACK_POCKET), 0.05)
        self.front_pocket = np.where(self.side < 0, np.hypot((x - 0.168) / 0.066, (z - 0.985) / 0.062) * 0.064 - 0.064, 0.05)


TOPS = dict(hoodie=Hoodie, shirt=Shirt, vest=Vest, jumper=Jumper, parka=Parka, tracksuit=Tracksuit, trench=Trench)
BOTTOMS = dict(jeans=Jeans, slacks=Slacks, cargo=Cargo, wide=Wide, joggers=Joggers, flares=Flares)


def under_jaw(p):
    """How near points of a head are to the crease between his jaw and his throat (1 on it): the sculpt drew it as a line."""
    line = np.array(((0.0600, -0.004, 1.6300), (0.0525, -0.014, 1.5970), (0.0420, -0.033, 1.5775), (0.0349, -0.0455, 1.5700), (0.0280, -0.0560, 1.5630), (0.0215, -0.0510, 1.5520)))
    q = mirrored(p)
    near = np.full(len(q), 1.0)
    for a, b in zip(line, line[1:]):
        t = np.clip((q - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)[:, None]
        near = np.minimum(near, np.linalg.norm(q - a - (b - a) * t, axis=1))
    return np.exp(-(near / 0.0085) ** 2)
