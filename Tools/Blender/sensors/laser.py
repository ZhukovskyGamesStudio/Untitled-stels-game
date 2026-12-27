"""One side of the laser barrier: a floor lamp's stand, and the lamp that rides on it, turned into an emitter. It shines along -y,
metres; z = 0 is the floor, y = 0 the doorway's jamb: the stand is POLE_Y before it.

The game hangs a Lamp (with its Lens) on the stand at the height of every beam (LaserGate); a sliding beam takes its lamp along."""
from math import cos, pi, radians, sin

import numpy as np
from mathutils import Matrix as M, Vector as V

from guards.kit import AY, at, bind, bolts, box, lathe, pipe, wire
from nurses.stuff import bar, to
from workers.truck import _round, thin

POLE_Y, POLE_R, TOP = -.098, .0105, 1.80
STILL, LAMP = to("Body", "body"), to("Lamp", "lamp")
P = M.Translation((0, POLE_Y, 0))
LAMP_SCALE = 1.2
RIDES = (.25, 1.6)                              # the lowest and the highest beam (LaserGate.MovingHeight)


def stand():
    bind(STILL)
    dish = [(.0985, .000), (.1000, .006), (.0960, .016), (.080, .028), (.052, .037), (.030, .042), (.022, .052)]
    thin(lambda u, v: _round(dish, u, v), 96, 30, .003, "cast", P, grid=(36, [k / 6 for k in range(7)]), dn=.0012)
    bolts([(V((.066 * cos(a), .066 * sin(a), .035)), M()) for a in (.5, 2.2, 3.9, 5.4)], "rusty", P, .006, .006)
    lathe([(0, .046), (.0225, .046), (.0225, .062), (.016, .070), (.016, .084), (0, .084)], "chrome", P, 32)
    pipe((0, POLE_Y, .070), (0, POLE_Y, .915), POLE_R, "pole", 24)
    pipe((.0012, POLE_Y, .915), (.0030, POLE_Y - .002, TOP), POLE_R - .0012, "pole", 24)
    lathe([(0, .895), (.0150, .895), (.0165, .900), (.0165, .925), (.0135, .931), (0, .931)], "chrome", P, 28)
    lathe([(0, 0), (.0125, 0), (.0125, .010), (.0070, .014), (.0135, .024), (.0110, .037), (0, .041)], "chrome", P @ at(.003, -.002, TOP - .004), 28)
    # clamped to the jamb, so that nobody knocks it over
    for z in (.099, TOP - .030):                                     # (out of a sliding lamp's way: it goes from .25 to 1.6)
        bar((.022, .102, .003), "rusty", at(.0135, POLE_Y + .051, z), .0008)
        bolts([(V((.0165, POLE_Y - .004, z)), M.Rotation(pi / 2, 4, "Y"))], "steel", None, .005, .006)
        thin(lambda u, v, z=z: V((.0135 * cos(pi * (.0 - u)), .0135 * sin(pi * (.0 - u)), z - .011 + .022 * v)), 20, 2, .002, "rusty", P, grid=(8, 1))
    # its cord, from the foot to a socket box on the jamb
    wire([[P @ V(p) for p in ((.012, 0, .076), (.040, .000, .070), (.088, -.010, .030), (.150, .010, .010), (.140, .060, .060), (.118, .080, .150), (.112, .084, .215))]], "braid", .0032)
    box((.060, .030, .080), "knob", at(.112, -.012, .250), .008)
    bolts([(V((.112, -.029, .250)), AY)], "steel", None, .005, .004)


def lamp():
    """A tin shade with a spotlight's throat let into its side, and the frame it hangs in. z = 0 is the beam."""
    bind(LAMP)
    P = M.Translation((0, POLE_Y, 0)) @ M.Scale(LAMP_SCALE, 4)
    can = [(.0330, -.070), (.0360, -.066), (.0530, -.012), (.0550, -.006), (.0545, .020), (.0500, .060), (.0530, .066), (.0530, .072)]
    thin(lambda u, v: _round(can, u, v), 96, 40, .0016, "pot", P, grid=(28, [k / 7 for k in range(8)]), dn=.0014)
    lathe([(0, -.071), (.0335, -.071), (.0335, -.064), (0, -.064)], "tar", P, 32, lo=20)
    lathe([(0, .056), (.0480, .056), (.0490, .062), (0, .066)], "pot", P, 40, lo=24)
    for z, r, thick in ((-.009, .0560, .0026), (.0725, .0530, .0036)):       # (the upper one is the shade's rolled rim)
        wire([[P @ V((r * cos(a), r * sin(a), z)) for a in np.linspace(0, 2 * pi, 33)]], "chrome", thick, 3)
    # the frame: two wire bails to a collar above and one below
    for s in (-1, 1):
        wire([[P @ V((s * x, .006, z)) for x, z in ((.012, .098), (.034, .097), (.059, .080), (.0605, .040), (.0600, -.030), (.0440, -.078), (.012, -.096))]], "steel", .0030, 5)
    for z in (-.107, .088):
        lathe([(.0095, z), (.0185, z), (.0195, z + .004), (.0195, z + .015), (.0185, z + .019), (.0095, z + .019)], "cast", P, 28)
    lathe([(0, 0), (.0045, 0), (.0045, .014), (.010, .015), (.010, .022), (0, .022)], "knob", P @ at(.017, 0, .0975) @ M.Rotation(pi / 2, 4, "Y"), 20)
    # the throat, with its lens
    T = P @ AY
    lathe([(.0270, .036), (.0290, .036), (.0290, .066), (.0330, .068), (.0330, .078), (.0290, .079), (.0265, .074), (.0265, .060), (.0265, .036)], "cast", T, 44, lo=28)
    bolts([(V((.0312 * cos(a), .0312 * sin(a), .079)), M()) for a in (.5, 2.6, 4.7)], "steel", T, .0030, .003)
    lathe([(0, .060), (.0262, .060), (.0262, .062), (0, .062)], "tar", T, 32, lo=20)
    bind(to("Eye", "eye"))
    lathe([(0, .0625), (.0255, .0625), (.0240, .0670), (.0170, .0715), (.0080, .0740), (0, .0745)], "red", T, 40, lo=24)


def build():
    stand()
    lamp()
