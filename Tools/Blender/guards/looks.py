"""What makes three guards out of the common body (guards/body.py), each a mesh of its own on the same skeleton. Every one of
them armed itself like a guard of the pictures it knew, out of what lay about; none has a point on its staff (the user:
they fight with them as with staffs).
KitA — a headset with an aerial, a mane of network cable, a collar of keyboard keys, a bin lid on
the shoulder, a drip stand for a staff.
KitB — a hood cut from a ward curtain, a sink strainer over the dead eye, a mail of key rings,
filing-cabinet steel on the shoulder, three reinforcing bars with a lump of concrete.
KitC — a ventilation grille for a visor, a fire hose round the neck, half a suitcase on the shoulder, a
broom handle with two keyboards lashed to it."""
import math
import random
from math import cos, pi, sin

import bmesh

from .body import (ELBOW, EY, EZ, FA, H, SHOULDER, SK, STAFF0, STAFF1, TC, WRIST, collar, head_bolts, on_head, skirt_weights)
from .kit import (AX, AY, M, N, R, V, at, bind, bind_between, bind_by, bolts, borrow, box, coil, frm, group, keycap, lathe, limb, motor, pipe, pipe_skin, prof, put,
                  spline, surf, wire)

ARM = frm(SHOULDER[-1], ELBOW[-1])                                          # the right upper arm
PAD = M.Translation(SHOULDER[-1] + V((-.035, -.012, .038))) @ M.Rotation(-.72, 4, "Y") @ M.Rotation(.12, 4, "X")   # on top of the right shoulder


def pick(r, options):
    return options[r.randrange(len(options))]


# ------------------------------------------------------------------ what all three have, each in its own colours

def mat_under_collar(reach=.006):
    """The rubber mat round the neck, torn at the edge, that the collar is strung over."""
    bind("chest", 1.2)

    def f(u, v):
        a, k = (u * 2 - 1) * pi, min(int(v * 3), 2)
        return collar(k, a).lerp(collar(k + 1, a), v * 3 - k) + V((0, 0, -.012 - .004 * sin(u * 60) * v))
    surf(f, 80, 15, .003, "rubber", None, lambda u, v: not (v > .9 and N.noise(V((u * 30, 0, 0))) > .25), .003).reach = reach


def slats(metals, seed):
    """The skirt of blind slats: bent, some missing, some snapped."""
    r = random.Random(seed)
    bind_by(skirt_weights)
    for i in range(34):
        a = 2 * pi * i / 34 + r.uniform(-.03, .03)
        deg = math.degrees((a + pi) % (2 * pi) - pi)
        length = .36 - .05 * cos(a) + r.uniform(-.035, .03)
        gone, short, turn, bend, m = r.random() < .14, r.random() < .12, r.uniform(-.25, .25), r.uniform(-.02, .03), pick(r, metals)
        if gone or -22 < deg < 9:
            continue
        length *= .5 if short else 1

        def slat(u, v, a=a, length=length, turn=turn, bend=bend, out=.012 + .008 * (i % 2)):
            x, q = (u - .5) * .027, turn * v
            n, t = V((sin(a), -cos(a), 0)), V((cos(a), sin(a), 0))
            c = V((.146 * sin(a), .01 - .116 * cos(a), 1.012 - length * v))
            return c + n * (.052 * v + bend * sin(v * pi) + out + .0035 * (1 - (2 * u - 1) ** 2) + x * sin(q)) + t * (x * cos(q))
        surf(slat, 4, 16, .0012, m, None, None, .0016, 0)
    bind("hips")
    wire([[V((.158 * sin(a), .01 - .128 * cos(a), .965)) for a in [2 * pi * k / 30 for k in range(30)]]], "steel", .0016, 4, True)


def grip(T):
    """The leather wound where the staff is held, a rag tied under it."""
    coil(T, .0185, 1.17, 1.29, 8, .02, "leather")
    r = random.Random(2)
    surf(lambda u, v: T @ V(((u - .5) * .035 + .03 * v * sin(v * 3), -.02 - .035 * v, 1.17 - .24 * v + .01 * sin(u * 9))), 6, 24, .0014, "gauze", None,
         lambda u, v: v < .93 - .2 * r.random() * (u > .5), .004, 0)


def mane(count, low_angle, spread, tail):
    """Dead network cables on the back of the head, some with their plugs, some snapped. `tail`: gathered in a tail behind,
    else hanging over the shoulders."""
    bind_between("head", "chest", H @ V((0, .05, .06)), TC @ V((0, .08, 1.52)), 1, .35)
    lines = {"cable": [], "cableb": [], "cableg": []}
    plugs = []
    for i in range(count):
        s = 1 if R.random() < .20 else -1
        t = R.random() ** .8
        a = pi * (low_angle + spread * t)
        ro, r1 = .078 + .014 * R.random(), .104 + .03 * R.random() + .02 * t
        top = H @ V((s * ro * sin(a) * .86, .016 - ro * cos(a) * .9, .172 + .014 * R.random() - .02 * (1 - t)))
        mid = H @ V((s * (.094 + .014 * R.random()) * sin(a) ** .6, .022 - .112 * cos(a), .075))
        low = TC @ V((s * (r1 + .04) * sin(a), -.045 - (r1 + .03) * cos(a), 1.60))
        z = 1.40 - .10 * R.random() - .05 * t if a > pi * .5 else 1.445 - .07 * R.random()
        end = TC @ V((s * (r1 + .066 + .02 * R.random()) * sin(a), -.035 - (r1 + .062) * cos(a) - .012, z)) - V((0, 0, .02))
        m = pick(R, ("cable",) * 5 + ("cableb",) * 3 + ("cableg",) * 3)
        if tail:
            low = TC @ V((.02 + .05 * R.random(), .17 + .02 * R.random(), 1.50))
            line = [top, top.lerp(mid, .6), low + V((0, .02, .10)), low, low + V((R.uniform(-.04, .04), .02, -R.uniform(.06, .17)))]
        elif s > 0:             # the side its headset wore bare: short stumps
            line = [top, top.lerp(mid, .5) + V((.010, .006, .004)), mid, mid.lerp(low, R.uniform(.1, .55)) + V((R.uniform(-.012, .02), R.uniform(-.02, .02), R.uniform(-.01, .02)))]
        else:
            line = [top, top.lerp(mid, .5) + V((s * .012, .004, .006)), mid, mid.lerp(low, .6) + V((R.uniform(-.01, .01), R.uniform(-.008, .008), 0)), low, end + V((0, 0, .05)), end]
            if i % 5 == 0:
                line = line[:4] + [mid.lerp(low, .85) + V((R.uniform(-.02, .02), R.uniform(-.02, .02), -.02))]
            elif R.random() < .35:
                plugs.append(end)
        lines[m].append(line)
    for m, paths in lines.items():
        wire(paths, m, .0043, 4, tol=.009)
    for p in plugs:
        box((.0115, .009, .021), "key", at(*(p - V((0, 0, .008))), R.uniform(-.2, .2), R.uniform(-.2, .2), R.uniform(0, 3)), .001)


def dead_eye_wires():
    """What hangs out of the eye that is gone."""
    E = on_head(EY, EZ)
    bind("head", 1, 1.5)
    wire([[E @ V((0, 0, -.022)), E @ V((.004 * k - .004, -.002, .004)), E @ V((.008 * k - .010, .016, .012)), E @ V((.011 * k - .012, .034 + .010 * k, .006))] for k in range(3)], "cableg", .0022)
    wire([[E @ V((.004, 0, -.02)), E @ V((.004, .004, .010)), E @ V((-.008, .024, .012)), E @ V((-.006, .050, .004))]], "red", .0022)


# ------------------------------------------------------------------ the first look

def look_a():
    group("KitA")
    R.seed(11)
    mat_under_collar()
    bind("chest", 1, 1.3)
    for r in range(4):          # rows of keys strung on wire, gaps where keys are lost
        n = (34, 46, 57, 66)[r]
        wire([[collar(r, 2 * pi * i / 36) + V((0, 0, .006)) for i in range(36)]], "steel", .0014, 4, True)
        for i in range(n):
            a = 2 * pi * (i + .5 * (r % 2)) / n
            if R.random() < (.04, .07, .10, .16)[r]:
                continue
            p = collar(r, a)
            q = collar(r + 1, a) - p if r < 3 else p - collar(2, a)
            nrm = (V((sin(a), -cos(a), 0)) * max(.05, -q.z) + V((0, 0, q.length * .75))).normalized()
            X = M.Translation(p + nrm * .004) @ frm((0, 0, 0), nrm, (0, 0, 1)) @ at(R.uniform(-.002, .002), R.uniform(-.004, .004), 0, R.uniform(-.2, .2), R.uniform(-.2, .2), R.uniform(-.25, .25))
            m = pick(R, ("key", "keyd")) if R.random() < .14 else ("gold", "keyd", "key", "keyb")[r]
            keycap(m, X, wide=.95 if R.random() > .15 else 1.3)
    dead_eye_wires()
    bind("head", 1.4, 1.5)

    def brow(u, v):             # a scowl: a strip of scrap riveted over the good eye
        a = -58 + 50 * u
        return limb(SK, a, a, 0, 1, 2.25, .0036)(0, .1565 + .026 * v + .0015 * u)
    surf(brow, 40, 16, .0022, "rusty", H, lambda u, v: u + v * .55 > .10 and not (u > .90 and v > .7), .0012, .0006)
    head_bolts(((-51, .162), (-50, .178), (-13, .1625), (-16, .179)), .0065, "frame", .0036, .003)
    # the headset, never taken off: the band, the cups, the microphone; a router's aerial taped to a cup, the other snapped

    def band(w, h, half, wd, tall):
        def f(u, v):
            t = -half + 2 * half * u
            return (sin(t) * (w + .002 * sin(v * pi)), .012 + (v - .5) * wd, .112 + cos(t) * tall)
        return f
    surf(band(.0905, 0, pi * .5, .020, .122), 60, 4, .0035, "rubber", H, None, .0005, .001, lo=2.5)
    surf(band(.0935, 0, pi * .42, .011, .125), 50, 2, .002, "steel", H, None, .0005, .0006, lo=False)
    for s in (-1, 1):
        Y = H @ at(s * .077, .010, .106) @ M.Rotation(s * pi / 2, 4, "Y")
        lathe([(0, -.004), (.036, -.004), (.0385, .004), (.036, .011), (.028, .012), (.028, .015), (.034, .016), (.0345, .026), (.026, .031), (0, .031)], "rubber" if s < 0 else "frame", Y, 40, lo=14)
        lathe([(0, .030), (.015, .030), (.015, .0325), (0, .0325)], "steel", Y, 24, lo=False)
        Q = H @ at(s * .112, .026, .112, ry=s * (.16 if s < 0 else .30), rx=-.55 if s < 0 else -.30)
        end = [(.0074, .026), (.0062, .128), (.0035, .132), (0, .132)] if s < 0 else [(0, .024)]
        lathe([(0, -.022), (.008, -.022), (.008, .012), (.0066, .018), (.0066, .024)] + end, "rubber", Q @ M.Diagonal((1, 1.35, 1, 1)), 20, .0006)
        if s > 0:
            wire([[Q @ V((0, 0, .02)), Q @ V((.001, .002, .034)), Q @ V((.007, .004, .045)), Q @ V((.010, .002, .043))]], "steel", .0012)
        surf(lambda u, v: (.0098 * sin(u * 6 * pi), -.0125 * cos(u * 6 * pi), -.014 + .018 * u + .008 * (v - .5)), 60, 2, .0008, "gauze", Q, None, .0008, 0, lo=False)
    wire([[H @ V((-.108, .004, .104)), H @ V((-.108, -.045, .075)), H @ V((-.082, -.098, .046)), H @ V((-.046, -.114, .036))]], "steel", .0024)
    lathe([(0, -.011), (.0055, -.009), (.0088, 0), (.0055, .009), (0, .011)], "rubber", H @ at(-.043, -.115, .035) @ AX, 16)
    mane(104, .47, .51, False)
    bind("head", 1, 1)
    surf(limb([(0, .090, .108, 0, .004), (.009, .0905, .1085, 0, .004), (.018, .088, .106, 0, .004)], 96, 264, 0, .018, 2.1), 50, 3, .002, "gauze", H @ at(0, 0, .158), None, .0015)
    bind("upper_arm.R", 1.2)

    def lid(u, v):              # a galvanised bin lid, trodden in on one side, its handle still on
        r, a = .004 + .146 * v, u * 2 * pi
        x, y = r * sin(a), -r * cos(a)
        ribs = .006 if .30 < v < .36 or .58 < v < .64 else 0
        return (x, y, .034 * (1 - (r / .15) ** 2) + ribs - .03 * max(0, 1 - ((x + .10) ** 2 + (y - .07) ** 2) / .0045) - (.016 if v > .93 else 0))
    surf(lid, 64, 30, .0022, "rusty", PAD, None, .004, 0, lo=1.5)
    wire([[PAD @ V(p) for p in ((-.045, 0, .034), (-.045, 0, .06), (-.02, 0, .068), (.02, 0, .068), (.045, 0, .06), (.045, 0, .034))]], "steel", .0045)
    bolts([(V((x, y, .036)), M()) for x in (-.045, .045) for y in (-.012, .012)], "steel", PAD, .005)
    bind("forearm.L")
    for i in range(3):
        surf(limb(FA, 0, 360, .19 + .013 * i, .200 + .013 * i, 2, .004), 30, 2, .004, "gold", frm(ELBOW[1], WRIST[1]), None, .0006)
    slats(("slat", "slat", "gold", "steel"), 21)
    drip_stand()


def drip_stand():
    """The first look's staff: a drip stand, its hooks up, its lines wound round, two of its five castors gone."""
    bind("staff")
    T = frm(STAFF0, STAFF1)
    d = (STAFF1 - STAFF0).normalized()
    tall = (STAFF1 - STAFF0).length
    pipe(STAFF0, STAFF0 + d * 1.05, .0135, "steel")
    pipe(STAFF0 + d * 1.0, STAFF1, .0105, "steel")
    lathe([(.0135, 0), (.02, .002), (.02, .045), (.0135, .048)], "frame", T @ at(0, 0, 1.02), 20)
    box((.02, .045, .018), "frame", T @ at(0, -.028, 1.045), .004)
    lathe([(0, -.02), (.036, -.02), (.04, -.01), (.034, .02), (.018, .045), (.0135, .09)], "frame", T, 28)
    for i in range(5):
        a = .5 + 2 * pi * i / 5
        u = V((cos(a), sin(a), 0))
        c0 = V((STAFF0.x, STAFF0.y, .082))
        if i in (1, 3):         # a leg torn off
            stump = .07 if i == 1 else .035
            surf(lambda p, v: c0 + u * (.03 + (stump + .008 * sin(p * 19)) * v) + V((-u.y, u.x, 0)) * (.026 * (p - .5)) + V((0, 0, .004 * sin(v * 3))), 8, 8, .012, "steel", None, None, .003)
            continue
        e = c0 + u * .215 + V((0, 0, -.022))
        pipe(c0 + u * .02, e, .0115, "steel", 16, .002)
        pipe(e + V((0, 0, .012)), e + V((0, 0, -.022)), .006, "frame")
        Y = M.Translation(e + V((0, 0, -.034)) + u * .008) @ M.Rotation(a + 1.1 * i, 4, "Z") @ AY
        for s in (-1, 1):
            lathe([(0, -.007), (.019, -.007), (.0235, -.004), (.0235, .004), (.019, .007), (0, .007)], "rubber", Y @ M.Translation((0, 0, s * .0095)), 26)
        box((.022, .036, .02), "frame", M.Translation(e + V((0, 0, -.02))) @ M.Rotation(a + 1.1 * i, 4, "Z"), .004)
    for ph, r, m in ((0, .0062, "rubber"), (pi, .0062, "rubber"), (1.7, .003, "cableg")):
        def line(k, ph=ph, z0=1.22 if m != "cableg" else 1.0):
            out = .018 + .006 * sin(k * .37 + ph) + .004 * sin(k * 1.3)
            q = k * (.40 + .10 * sin(ph + 1)) + ph + .9 * sin(k * .21 + ph)
            return T @ V((out * cos(q), out * sin(q), z0 + .0098 * k))
        wire([[line(k) for k in range(54)]], m, r, 3, tol=.007)
    for s in (-1, 1):
        wire([[T @ V((0, 0, 1.80)), T @ V((s * .03, 0, 1.835)), T @ V((s * .085, 0, 1.83)), T @ V((s * .10, 0, 1.775)), T @ V((s * .075, 0, 1.745)), T @ V((s * .055, 0, 1.765 + .02 * (s > 0)))]], "steel", .0046, tol=.0016)
    lathe([(.0105, tall - .05), (.0145, tall - .05), (.0155, tall - .03), (.0155, tall + .004), (.011, tall + .012), (0, tall + .013)], "rubber", T, 24)
    B = M.Translation(T @ V((-.072, -.02, 1.665))) @ M.Rotation(.25, 4, "Z")

    def bag(u, v):
        w = .046 * (1 - .18 * v) * min(1, v * 9 + .12) * min(1, (1 - v) * 7 + .15)
        th = .017 * sin(min(1, v * 1.3 + .12) * pi) ** .6 + .0015
        return (w * sin(2 * pi * u), -th * cos(2 * pi * u), .085 - .19 * v + .004 * sin(u * 25 + v * 9))
    surf(bag, 40, 26, .0009, "bag", B, None, .004, 0)
    wire([[B @ V((0, 0, -.10)), B @ V((.0, -.0, -.16)), B @ V((.03, -.03, -.26)), T @ V((-.045, -.03, 1.36)), T @ V((-.024, -.026, 1.25)), T @ V((-.006, -.022, 1.17)), T @ V((0, -.018, 1.13))]], "cableg", .0028)
    coil(T, .0275, 1.700, 1.730, 4, .014, "gauze", .0012)
    grip(T)


# ------------------------------------------------------------------ the second look

def look_b():
    group("KitB")
    R.seed(12)
    mat_under_collar(.024)      # (the mail is baked on it)
    bind("chest", 1, 1.3)

    def on_mat(t, a):
        k = min(int(t), 2)
        return collar(k, a).lerp(collar(k + 1, a), t - k)

    def axes(t, a):             # on the mat: down it, along it, out of it
        down = (on_mat(min(t + .1, 3), a) - on_mat(min(t + .1, 3) - .1, a)).normalized()
        along = (on_mat(t, a + .02) - on_mat(t, a - .02)).normalized()
        return down, along, along.cross(down)
    # a mail of split key rings laid over the mat in rows
    rows, rings, old = 11, [], []
    for r in range(rows):
        t = .35 + 2.65 * r / (rows - 1)
        n = int(44 + 34 * r / (rows - 1))
        for i in range(n):
            a = 2 * pi * (i + .5 * (r % 2)) / n
            if r > rows - 4 and N.noise(V((a * 2.2, r * .5, 3))) > .26 or R.random() < .03:
                continue
            down, along, out = axes(t, a)
            out = out if out.z > 0 or out.dot(V((sin(a), -cos(a), 0))) > 0 else -out
            tilt = R.uniform(-.25, .25) + (.5 if r % 2 else -.35)
            rad = .0112 * R.uniform(.92, 1.12)
            w = along * cos(tilt) + out * sin(tilt)
            (rings if R.random() < .8 else old).append([on_mat(t, a) + out * .007 + w * rad * cos(2 * pi * k / 8) + down * rad * 1.1 * sin(2 * pi * k / 8) for k in range(8)])
    wire(rings, "steel", .0019, 3, True)
    wire(old, "rusty", .0021, 3, True)

    def hang(t, a, off=.02):
        down, along, out = axes(t, a)
        out = out if out.dot(V((sin(a), -cos(a), .3))) > 0 else -out
        p = on_mat(t, a) + out * off
        return frm(p, p - (down + V((0, 0, -.5))).normalized(), out) @ M.Rotation(R.uniform(-.35, .35), 4, "Y")
    for t, a in ((.75, -.62), (.95, .25), (1.2, -.15), (1.35, .75), (1.5, -.85), (1.65, .42), (1.8, -.38), (1.95, .05), (2.05, 1.0), (2.15, -1.1), (2.3, .62), (2.4, -.62), (2.5, .28), (2.55, -.12)):
        K = hang(t, a)
        m = pick(R, ("steel", "gold", "steel", "rusty"))
        k = R.uniform(1.05, 1.35)
        K = K @ M.Diagonal((k, 1.3, k, 1))
        lathe([(.0045, -.0012), (.0125, -.0012), (.0125, .0012), (.0045, .0012)], m, K @ at(0, 0, -.012) @ AY, 20, .0004, lo=7)
        box((.0095, .0024, .036), m, K @ at(.001, 0, -.040), .0005)
    for t, a, m in ((1.05, -.40, "paper"), (1.45, .12, "tagr"), (1.75, .85, "tagb"), (2.2, -.88, "paper"), (2.35, .45, "paper")):
        K = hang(t, a, .022)
        box((.022, .003, .040), m, K @ at(0, 0, -.026), .003)
        lathe([(0, -.002), (.004, -.002), (.004, .002), (0, .002)], "frame", K @ at(0, 0, -.011) @ AY, 12, .0002, lo=False)
    hood()
    filing_cabinet_shoulder()
    slats(("cab", "cab", "steel", "rusty"), 22)
    rebar_staff()


def hood():
    """Cut from a ward curtain, its rings still on the edge; a sink strainer riveted over the dead eye."""
    bind_between("head", "chest", H @ V((0, .02, .0)), TC @ V((0, .0, 1.545)), 1.5, 1.2)
    skull = [(0, .066, .076, 0, .004), (.06, .086, .104, 0, .006), (.13, .094, .116, 0, .010), (.18, .086, .108, 0, .014), (.215, .058, .080, 0, .020), (.243, .004, .010, 0, .026)]

    def f(u, v):
        if v < .6:
            z = .243 - .243 * (v / .6)
            q = max(0, min(1, (z - .150) / .062))
            open_ = 64 * (1 - q * q * (3 - 2 * q)) + 2
            a = open_ + (360 - 2 * open_) * u
            w, d, cx, cy = prof(skull, z)
            t = math.radians(a)
            k = .006 * sin(a * .085 + z * 38) + .011 * N.noise(V((a * .022, z * 13, 2))) + .003 * N.noise(V((a * .09, z * 45, 5)))
            return H @ V((cx + (w + k) * sin(t), cy - (d + k) * cos(t), z))
        t = (v - .6) / .4
        open_ = 64 - 30 * min(1, t * 1.5)
        a = open_ + (360 - 2 * open_) * u
        th = math.radians(a)
        top = H @ V((.066 * sin(th), .004 - .076 * cos(th), 0))
        lo = collar(1, th) + V((sin(th) * .006, -cos(th) * .006, .022))
        k = .010 * sin(a * .16 + t * 3) * t + .006 * N.noise(V((a * .04, t * 4, 6)))
        return top.lerp(lo, t) + V((sin(th) * k, -cos(th) * k, -.028 * sin(t * pi) + .35 * k))

    def whole(u, v):
        hem = .93 - .10 * abs(N.noise(V((u * 30, 1, 1)))) - .10 * (N.noise(V((u * 7, 5, 1))) > .25)
        slit = abs(u - .80) < .022 and abs(v - .34) < .05 * abs(N.noise(V((u * 60, 2, 2)))) + .02
        return not v > hem and not slit
    surf(f, 110, 90, .0028, "cloth", None, whole, .003, 0)
    wire([[f(u, .004 + .592 * k / 16) for k in range(17)] for u in (.012, .988)], "cableg", .0022)
    wire([[f(.80 + .026 * s, .31 + .012 * k), f(.80, .31 + .012 * k) + V((.004, -.004, .002)), f(.80 - .026 * s, .316 + .012 * k)] for k, s in enumerate((1, -1, 1, -1, 1))], "red", .0011)
    for u, v in ((.014, .12), (.014, .25), (.014, .39), (.014, .52), (.986, .16), (.986, .44)):
        p = f(u, v)
        c = frm(p, p + (f(u, v + .02) - p).normalized(), H.to_3x3() @ V((0, -1, 0)))
        wire([[c @ V((.0095 * cos(2 * pi * k / 8), -.004 + .0095 * sin(2 * pi * k / 8), 0)) for k in range(8)]], "steel", .0022, 4, True)
    bind("head", 1, 1.7)
    E = on_head(EY, EZ, .0015)

    def strainer(u, v):
        q, a = .001 + .034 * v, 2 * pi * u
        return (q * cos(a), q * sin(a), .012 * (1 - (q / .034) ** 2) + (.003 if q > .030 else 0))
    surf(strainer, 72, 20, .0016, "steel", E, lambda u, v: not (.12 < v < .82 and int(v * 20) % 4 < 3 and (u * (6 if v < .3 else 12 if v < .55 else 18)) % 1 < .52), .0008, .0004, lo=False)
    dome = lathe([(0, .012), (.017, .009), (.0305, .0025), (.035, .003), (.035, -.004)], "frame", E @ at(0, 0, -.0022), 24, lo=14)
    dome.reach = .006
    bolts([(V((.0315 * cos(q), .0315 * sin(q), .005)), M()) for q in (.5, 2.6, 4.5)], "frame", E, .0036, .003)


def filing_cabinet_shoulder():
    """Strips cut from a filing cabinet round the arm, the front of a drawer on top, its handle and label still on."""
    bind("upper_arm.R", 1.2)
    sleeve = [(-.100, .045, .050, -.012, 0), (-.075, .072, .078, -.008, 0), (-.035, .088, .094, -.002, 0), (.02, .093, .098, 0, 0), (.13, .082, .086, 0, 0)]
    for i, (z0, z1, off) in enumerate(((-.022, .075, .004), (.055, .138, -.004))):
        cut = (lambda u, v: not (u < .06 and v > .4)) if i == 0 else (lambda u, v: not (v > .80 - .5 * (u - .72) and u > .72))
        surf(limb(sleeve, -6 + 4 * i, 186 - 4 * i, z0, z1, 3.2, off), 44, 14, .0024, "cab", ARM, cut, .0016, .0010)
        bolts([(V(limb(sleeve, a, a, 0, 1, 3.2, off + .001)(0, z1 - .014)), M.Rotation(math.radians(a), 4, "Z") @ AY) for a in (28, 95, 150)], "steel", ARM, .005)
    D = PAD @ at(-.012, 0, .012)

    def front(u, v):
        x, y = (2 * u - 1) * .128, (2 * v - 1) * .098
        return (x, y, .034 - 2.1 * x * x - .9 * abs(y) ** 1.6 - .012 * max(0, u - .8) * 5 * sin(v * 4) - .020 * max(0, 1 - ((x - .06) ** 2 + (y - .05) ** 2) / .0022))
    surf(front, 56, 44, .0026, "cab", D, lambda u, v: not (u > .86 and v > .84 + .05 * N.noise(V((u * 20, 2, 2)))), .0012, .0011)
    for edge in ((lambda u, v: V(front(u, 0)) + V((0, .002 * v, -.016 * v))), (lambda u, v: V(front(u, 1)) + V((0, -.002 * v, -.016 * v))), (lambda u, v: V(front(0, u)) + V((.004 * v, 0, -.018 * v)))):
        surf(edge, 40, 3, .0024, "cab", D, None, .0006, .0008)

    def on(x, y, o=0):
        return V(front(x / .256 + .5, y / .196 + .5)) + V((0, 0, o))
    wire([[D @ on(-.022, -.045), D @ on(-.022, -.045, .020), D @ on(-.022, -.032, .026), D @ on(-.022, .032, .026), D @ on(-.022, .045, .020), D @ on(-.022, .045)]], "steel", .0052)
    bolts([(on(-.022, y, .002), M()) for y in (-.045, .045)], "steel", D, .009, .004)
    L = D @ M.Translation(on(-.070, 0, .003)) @ M.Rotation(-.29, 4, "Y")
    box((.036, .078, .005), "steel", L, .0018)
    box((.024, .066, .0062), "paper", L, .0005, lo=False)
    for x, q, y in ((.005, .045, -.004), (-.003, .030, -.011)):
        box((.0022, q, .0070), "keyd", L @ at(x, y, 0), .0002, lo=False)
    bolts([(on(x, y, .001), M()) for x in (-.108, .05) for y in (-.075, .075)], "frame", D, .0055, .004)


def rebar_staff():
    """The second look's staff: three reinforcing bars bound with wire, a lump of the broken concrete still on them."""
    bind("staff")
    s0 = STAFF0 - (STAFF1 - STAFF0).normalized() * .0715
    T, tall = frm(s0, STAFF1), (STAFF1 - s0).length

    def bar(p, q, r):
        L = (q - p).length
        ribs = [(0, 0)]
        for i in range(int(L / .0125)):
            z = .0125 * i
            ribs += [(r, z + .0005), (r, z + .0078), (r * 1.17, z + .0092), (r * 1.17, z + .0112)]
        part = lathe(ribs + [(r, L), (0, L)], "rusty", frm(p, q), 12, 0, lo=False)
        borrow(part, pipe(p, q, r * 1.12, "rusty", 5))          # (the game's bar is smooth: the ribs are baked)
    for i, (a, length, turn) in enumerate(((0, tall - .03, .0), (2.1, tall - .10, .25), (4.2, tall - .02, -.2))):
        bar(T @ V((.0105 * cos(a), .0105 * sin(a), .004 + .012 * i)), T @ V((.0105 * cos(a + turn), .0105 * sin(a + turn), length)), .0092)
    r = random.Random(12)
    planes = [(V((.18, -.10, 1)).normalized(), .70), (V((-.25, .2, -1)).normalized(), .80)]
    for q in [2 * pi * k / 13 + r.uniform(-.2, .2) for k in range(13)]:
        planes.append((V((cos(q), sin(q), r.uniform(-.55, .55))).normalized(), r.uniform(.84, 1.10)))
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=6, radius=1)
    for v in bm.verts:
        u = v.co.normalized()
        c = u * min(h / max(1e-3, u.dot(n)) for n, h in planes)
        c *= 1 + .05 * N.noise(c * 2.6) + .045 * N.noise(c * 7) + .030 * N.noise(c * 19)
        v.co = V((c.x * .066, c.y * .060, c.z * .088))
    put(bm, "conc", T @ at(.004, -.004, tall - .085, .05, .10, .4), 0, ang=50, lo=300)
    for a, L, b in ((.7, .035, .6), (2.9, .05, -.9), (4.6, .03, .4)):
        x, y, q = .03 * cos(a), .03 * sin(a), a + b
        wire([[T @ V((x * .67, y * .67, tall - .03)), T @ V((x, y, tall + .012)), T @ V((x + L * cos(q), y + L * sin(q), tall + .022)), T @ V((x + L * 1.3 * cos(q), y + L * 1.3 * sin(q), tall - .004))]], "rusty", .0050)
    for z, n in ((.32, 7), (.78, 9), (1.42, 11), (1.56, 6)):
        wire([[T @ V(((.0225 + .0015 * sin(k)) * cos(k * .9), (.0225 + .0015 * sin(k * 1.7)) * sin(k * .9), z + .0032 * k * .55 + .004 * sin(k * .4))) for k in range(n * 7)]], "steel", .0016, 4)
    coil(T, .0245, .004, .074, 5, .016, "rubber", .0018)
    lathe([(0, -.004), (.0245, -.004), (.026, .004), (.0245, .012), (0, .012)], "rubber", T, 24)
    grip(T)


# ------------------------------------------------------------------ the third look

def look_c():
    group("KitC")
    R.seed(13)
    mat_under_collar()
    bind("chest", 1, 1.2)
    fire_hose()
    dead_eye_wires()
    visor()
    mane(64, .74, .25, True)
    suitcase_shoulder()
    slats(("case", "sheet", "case", "steel"), 23)
    keyboard_staff()


def flat_hose(points, w, h):
    P = [V(p) for p in points]

    def f(u, v):
        x = v * (len(P) - 1)
        i = min(int(x), len(P) - 2)
        p = P[i].lerp(P[i + 1], x - i)
        d = (P[min(i + 2, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        o = p - TC @ V((0, .0, 1.50))
        o = (o - d * o.dot(d)).normalized()
        th = 2 * pi * u
        k = 1 + .05 * sin(x * 2.3) + .10 * N.noise(p * 14)
        return p + o * (cos(th) * h * k) + d.cross(o) * (sin(th) * w * k)
    part = surf(f, 20, len(P) * 4, .002, "hose", None, None, .002, 0, lo=False)
    pipe_skin(part, f, 8, int(len(P) * .62), 2 * pi * (w + h) / 2, .006)


def fire_hose():
    """A fire hose coiled round the neck, its brass nozzle on the chest, luggage tags tied along it."""
    def on(t):
        a, k, lap = t * 2 * pi + .9, t % 1, min(int(t), 2)
        q = (.35, .95, 1.6)[lap] * (1 - k) + (.95, 1.6, 1.75)[lap] * k
        j = min(int(q), 2)
        return collar(j, a).lerp(collar(j + 1, a), q - j) + V((.006 * sin(a * 3 + int(t)), 0, .018 + .010 * (int(t) == 2) + .006 * sin(a * 2 + int(t) * 2)))
    flat_hose([on(i / 26) for i in range(int(26 * 2.62))], .0235, .0165)
    end = [on(2.48), on(2.55), on(2.60), collar(2, .62) + V((.0, -.030, .008)), collar(3, .55) + V((.0, -.040, -.012)), collar(3, .50) + V((0, -.036, -.075))]
    flat_hose([spline(end[max(i - 1, 0)], end[i], end[i + 1], end[min(i + 2, 5)], k / 6) for i in range(1, 5) for k in range(6)] + [end[5]], .0215, .016)
    tip = end[5]
    lathe([(0, -.004), (.026, -.004), (.028, .0), (.028, .022), (.0225, .026), (.0205, .040), (.025, .042), (.025, .050), (.019, .054), (.0125, .125), (.0165, .127), (.0165, .138), (.011, .139), (.010, .130), (0, .130)],
          "gold", frm(tip + V((0, 0, .012)), tip + V((-.012, -.02, -.12))), 32, lo=12)
    for a, t, m in ((-.80, 1.75, "paper"), (-.46, 1.95, "tagr"), (-.14, 2.0, "paper"), (.16, 1.9, "tagb")):
        j = min(int(t), 2)
        p = collar(j, a).lerp(collar(j + 1, a), t - j) + V((sin(a) * .012, -cos(a) * .020, .004))
        X = frm(p, p + V((0, .22, 1)), (sin(a), -cos(a), .2)) @ M.Rotation(R.uniform(-.3, .3), 4, "Y")
        k = R.uniform(.9, 1.2)
        surf(lambda u, v: ((u - .5) * .034 * min(1, .45 + (1 - v) * 4), -.004 * sin(v * 4), -.068 * k * (1 - v)), 6, 14, .0014, m, X, None, .0012, .0003)
        wire([[X @ V((0, -.002, -.006)), X @ V((.004, .003, .014)), X @ V((0, .012, .028))]], "cableg", .0012)
        if m == "paper":
            for w, z in ((.022, .030), (.018, .040), (.024, .050)):
                box((w, .0022, .0028), "keyd", X @ at(0, -.004, -z * k), .0002, lo=False)


def visor():
    """A ventilation grille beaten into a visor, turning on two drives over the ears, cut open round the good eye."""
    bind("head", 1.5, 1.6)
    shape = [(.085, .0755, .095, 0, -.003), (.130, .078, .098, 0, -.003), (.178, .074, .092, 0, .002), (.206, .060, .074, 0, .006)]

    def height(u, v):
        return .0935 + .1035 * v - .016 * (1 - abs(2 * u - 1)) * (1 - v)

    def skin(o):
        def f(u, v):
            a = -96 + 192 * u
            return limb(shape, a, a, 0, 1, 2.3, o + .010 * (1 - abs(2 * u - 1)) ** 2)(0, height(u, v))
        return f

    def near_eye(u, z, r):
        return (math.radians(-96 + 192 * u + EY) * .088) ** 2 + (z - EZ) ** 2 < r ** 2

    def whole(u, v):
        if near_eye(u, height(u, v), .0275) or u > .56 and v < .10 + .10 * N.noise(V((u * 14, 3, 1))):
            return False
        slot = int(v * 44) % 6 < 3
        return not (.10 < abs(u - .5) < .40 and .14 < v < .80 and slot) and not (abs(u - .5) < .06 and .60 < v < .80 and slot)

    def solid(u, v):            # (the game's visor has no slots: they are baked, dark between the louvres)
        return not near_eye(u, height(u, v), .0275) and not (u > .56 and v < .10 + .10 * N.noise(V((u * 14, 3, 1))))
    plate = surf(skin(.013), 132, 66, .0024, "sheet", H, whole, .0028, .0006, lo=False)
    borrow(plate, surf(skin(.013), 132, 66, .0024, "sheet", H, solid, 0, 0, lo=1.6), .014)
    surf(skin(.0095), 60, 30, .001, "rubber", H, solid, 0, 0, lo=False)
    surf(skin(.0175), 132, 66, .0045, "rusty", H, lambda u, v: whole(u, v) and (v > .885 or v < .085 or u < .035 or u > .965), .0016, .0009, lo=False)
    for k in range(1, 6):
        for u0, u1 in ((.095, .405), (.595, .905)):
            def louvre(u, v, k=k, u0=u0, u1=u1):
                x = u0 + (u1 - u0) * u
                a = -96 + 192 * x
                return limb(shape, a, a, 0, 1, 2.3, .0135 + .0085 * (1 - v) + .010 * (1 - abs(2 * x - 1)) ** 2)(0, height(x, (6 * k - .6 + 3.6 * v) / 44))

            def there(u, v, k=k, u0=u0, u1=u1):
                x = u0 + (u1 - u0) * u
                return not near_eye(x, height(x, (6 * k + 1) / 44), .030) and not (u0 > .5 and k == 3 and u > .55)
            surf(louvre, 44, 3, .0013, "sheet", H, there, .0012, .0004, lo=.7)
    head_bolts(((-60, .194), (-22, .194), (22, .194), (60, .194)), .0165, "steel", .0042, .004)
    for s in (-1, 1):
        motor(H @ at(s * .094, .008, .136) @ AX, .030, .022)
        bolts([(V((0, 0, s * .013)), M())], "steel", H @ at(s * .094, .008, .136) @ AX, .010, .006)

    def belt(u, v):             # a luggage strap under the jaw and over the skull
        t = 2 * pi * u
        return (sin(t) * (.0805 + .004 * abs(cos(t))), .024 + (v - .5) * .026, .105 + cos(t) * (.127 if cos(t) > 0 else .116))
    surf(belt, 80, 4, .0022, "leather", H, None, .0015, .0006)
    box((.012, .036, .028), "steel", H @ at(-.084, .024, .070), .003)


def suitcase_shoulder():
    """Half a hard suitcase, its handle and one wheel still on."""
    bind("upper_arm.R", 1.3)

    def shell(u, v):
        x, y = 2 * u - 1, 2 * v - 1
        e = max(0, (1 - abs(x) ** 7) * (1 - abs(y) ** 7)) ** .45
        return (x * .135, y * .112, -.035 + .078 * e + (.0045 if (v * 9) % 1 < .45 and .08 < v < .92 else 0) * e - .020 * x * x)
    surf(shell, 72, 60, .0032, "case", PAD, lambda u, v: not (u > .80 and v > .62 + .12 * N.noise(V((u * 20, 1, 4))) - .9 * (u - .86)), .0045, .0008)
    for y in (-.103, .103):
        box((.040, .036, .050), "steel", PAD @ at(-.126, y, -.016), .012, 3)
    wire([[PAD @ V(p) for p in ((-.045, -.02, .040), (-.045, -.02, .064), (-.030, -.02, .072), (.030, -.02, .072), (.045, -.02, .064), (.045, -.02, .040))]], "rubber", .0065)
    for x in (-.045, .045):
        box((.026, .024, .010), "frame", PAD @ at(x, -.02, .041), .003)
    Y = PAD @ at(-.150, -.070, -.012) @ AY
    box((.030, .030, .026), "frame", PAD @ at(-.137, -.070, -.012), .004)
    lathe([(0, -.010), (.021, -.010), (.025, -.006), (.025, .006), (.021, .010), (0, .010)], "rubber", Y, 28)
    lathe([(0, -.0115), (.010, -.0115), (.010, .0115), (0, .0115)], "steel", Y, 18, lo=False)


def keyboard(X, body, missing, seed, length=.430, w=.142, columns=18):
    r = random.Random(seed)
    box((w, .017, length), body, X, .005, 3).reach = .016
    box((w - .010, .005, length - .012), "frame", X @ at(0, -.0085, 0), .002, lo=False)
    for i in range(6):
        for j in range(columns):
            if r.random() < missing or (i == 0 and 5 < j < 11 and j != 8) or (j == 13 and i in (3, 4)):
                continue
            x, z = (i - 2.5) * .0215 + (.004 if i == 5 else 0), (j - (columns - 1) / 2) * .0228
            m = ("keyd" if body == "keyd" else "key") if r.random() < .93 else pick(r, ("keyb", "gold", "red"))
            keycap(m, X @ at(x, -.0145, z) @ at(0, 0, 0, r.uniform(-.08, .08), r.uniform(-.08, .08), 0) @ AY, 5.2 if (i == 0 and j == 8) else 1, .0138, .0105, .0085)


def keyboard_staff():
    """The third look's staff: a broom handle, two dead keyboards lashed to its end back to back."""
    bind("staff")
    s0 = STAFF0 - (STAFF1 - STAFF0).normalized() * .0715
    T, tall = frm(s0, STAFF1), (STAFF1 - s0).length
    lathe([(0, 0), (.0155, 0), (.0162, .01), (.0155, .6), (.0160, 1.2), (.0150, tall - .01), (.012, tall), (0, tall)], "wood", T, 28)
    lathe([(0, -.006), (.019, -.006), (.021, .004), (.020, .050), (.0165, .055)], "rubber", T, 24)
    K = T @ at(.004, -.0265, tall - .235, rx=.0, ry=.05, rz=.18)
    keyboard(K @ at(0, 0, .078), "key", .12, 4, .274, columns=11)          # snapped in two
    keyboard(K @ at(.006, -.002, -.146, .06, .085), "key", .24, 8, .158, columns=6)
    wire([[K @ V((x, .004, -.052)), K @ V((x + .004, -.012, -.062)), K @ V((x + .003, .002, -.074))] for x in (-.04, -.034, -.028, .03)], "cableg", .0022)
    keyboard(T @ at(-.004, .0265, tall - .275, ry=-.07, rz=pi + .18), "keyd", .18, 9)
    for z, turns, m in ((tall - .355, 4, "gauze"), (tall - .13, 3, "leather")):
        def band(u, v, z=z, turns=turns):
            a = u * turns * 2 * pi
            return (.082 * math.copysign(abs(sin(a)) ** .35, sin(a)), -.0465 * math.copysign(abs(cos(a)) ** .45, cos(a)), z + .030 * u + .022 * (v - .5) + .006 * sin(a + 1))
        part = surf(band, turns * 48, 3, .0016, m, T @ M.Rotation(.18, 4, "Z"), None, .0018, 0, lo=False)

        def whole(u, v):        # (one wide band in the game)
            p = band(u / turns, .5)
            return (p[0] * 1.02, p[1] * 1.04, z - .010 + .052 * v + .006 * sin(u * 2 * pi + 1))
        borrow(part, surf(whole, 32, 1, .002, m, T @ M.Rotation(.18, 4, "Z"), None, 0, 0), .008)
    wire([[T @ V(((.021 + .004 * sin(k * .6)) * cos(k * .55), (.021 + .004 * sin(k * .6)) * sin(k * .55), tall - .47 - .0062 * k)) for k in range(44)]], "cableg", .0030, 3, tol=.007)
    wire([[T @ V((.06, -.02, tall - .03)), T @ V((.10, -.03, tall)), T @ V((.118, -.035, tall - .10)), T @ V((.100, -.030, tall - .26)), T @ V((.112, -.034, tall - .38))]], "cable", .0030)
    box((.013, .009, .030), "steel", T @ at(.112, -.034, tall - .395), .002)
    grip(T)


LOOKS = {"KitA": look_a, "KitB": look_b, "KitC": look_c}
