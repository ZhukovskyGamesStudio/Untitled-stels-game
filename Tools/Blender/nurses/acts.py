"""What the nurses do besides striking (blows.py): they stand (Idle; Needle — the syringe held up to the lens and flicked; Hip —
a hand on the hip), start at what they notice (Notice) and watch it (Alert), ride their rounds (Ride) and after you (Chase),
stand and ride with the mallet drawn (Fight, Rush), haul a patient (Drag) and are switched off (Off).

How she moves: smoothly, as one on ice, the wheel under her rolling a hand's breadth to and fro so that she does not fall; the
head apart from the body, in small stops, like a camera on its mount; the needle always steady. Nothing wasted: a professional
at her work, and you are the work."""
import math

from mathutils import Vector as V

from guards.rig import ease, keys, wave

from .rig import OPEN, Take, aim

BACK = V((-.35, .9, -.35))                                          # where the right elbow points
LBACK = V((.45, .9, -.25))                                          # and the left


def stand(P, p, stir=1.0, lean=0.0, knee=0.0, hips=(0, 0, 0), shift=(0, 0), roll=0.0, yaw=0.0, sink=0.0):
    """Balanced on the wheel: it rolls to and fro under her and she leans against it, so that her head stays where it is."""
    y = stir * (.017 * wave(p, 2, .1) + .008 * wave(p, 5, .37))
    P.carriage(at=(0, y), lean=lean + math.degrees(y / 1.15), roll=roll, yaw=yaw, sink=sink, knee=knee, hips=hips, shift=shift)


def beside(P, p, swing=0.0, out=0.0, up=0.0, open=(4, 2, 0)):
    """The left arm hanging at her side, swung forward by metres; the hand easy."""
    S = P.d["chest"]
    P.reach(1, S @ V((.262 + out, .012 - swing, .912 + up + .4 * swing * swing)), S.to_3x3() @ LBACK, open=open)


def needle(P, grip, yaw=-90.0, pitch=82.0, pole=BACK, flip=0.0, push=0.0):
    """The syringe held at a place of the chest's own space, pointing (its thumb's end) as yaw and pitch say there."""
    S = P.d["chest"]
    P.hold(-1, S @ V(grip), S.to_3x3() @ aim(yaw, pitch), S.to_3x3() @ pole, flip, push)


def mallet(P, grip, yaw, pitch, pole=LBACK):
    S = P.d["chest"]
    P.hold(1, S @ V(grip), S.to_3x3() @ aim(yaw, pitch), S.to_3x3() @ pole)


def stops(p, *points):
    """A look that goes from stop to stop: (when, degrees); each move is quick, then it holds."""
    at = points[0][1]
    for (_, a), (t1, b) in zip(points, points[1:]):
        at = a + (b - a) * ease((p - t1) / .035)
        if p < t1 + .035:
            return at
    return at


def idle(P, p):
    """On her ward: the weight over one hip, then the other, the needle up and ready; she looks round in small stops."""
    side = wave(p, 1, -.05)
    look = stops(p, (0, 0), (.10, 22), (.24, 14), (.40, -20), (.56, -28), (.72, -6), (.86, 0))
    stand(P, p, knee=3 + 2 * wave(p, 2, .2), hips=(0, -2.4 * side, .10 * look), shift=(.012 * side, 0), roll=.7 * side)
    P.trunk((0, 1.4 * side, .06 * look), (.6 * wave(p, 2), 1.4 * side, .12 * look))
    P.look(look, 3 + 1.5 * wave(p, 3, .2), -7 + 5 * wave(p, 1, .3))
    needle(P, (-.24 + .006 * side, -.27, 1.25 + .006 * wave(p, 2, .3)), -90, 82 - 3 * side)
    beside(P, p, .015 * wave(p, 1, .1), .01, open=(8 + 8 * wave(p, 1, .4), 6 + 6 * wave(p, 1, .4), 0))


def inspect(P, p):
    """The needle checked: brought up before the lens, the bubbles flicked out of it with two fingers, a drop pressed out."""
    up = ease(p / .16) - ease((p - .82) / .16)
    near = ease((p - .20) / .12) - ease((p - .74) / .12)             # the left hand at the glass
    flick = sum(ease((p - t) / .010) - ease((p - t - .014) / .03) for t in (.40, .46, .55))
    cocked = sum(ease((p - t + .040) / .024) - ease((p - t) / .012) for t in (.40, .46, .55))             # (the hand drawn back for each)
    drop = ease((p - .62) / .05) - ease((p - .80) / .12)
    stand(P, p, .7, knee=4 * up, hips=(0, 2.5 * up, -6 * up), shift=(-.012 * up, 0))
    P.trunk((0, -1.5 * up, -2 * up), (1.5 * up, -2 * up, -4 * up))
    P.look(-30 * up + 2 * wave(p, 3) * (1 - up), 3 + 3 * up, -7 + 17 * up - 4 * (ease((p - .60) / .06) - ease((p - .80) / .08)), .4)
    rest, held = V((-.24, -.27, 1.25)), V((-.170, -.340, 1.420))
    needle(P, rest.lerp(held, up) + V((-.012, 0, -.003)) * flick, -90, 82 + 4 * up - 5 * flick, push=.012 * drop)
    S = P.d["chest"]
    low, glass = V((.262, .012, .912)), V((.010, -.345, 1.455))
    a = S @ (low.lerp(glass, near) + V((.05, -.10, 0)) * math.sin(math.pi * near) + V((-.026, 0, 0)) * flick + V((.055, -.010, .012)) * cocked)
    beside(P, p, open=(8, 6, 0))
    if near > 0:
        hung = S.to_3x3().transposed() @ P.d["hand.L"].to_3x3() @ OPEN[1].to_3x3()       # (its fingers and its palm, as it hangs)
        f, q = hung.col[0].lerp(V((-.80, -.25, .55)), near), hung.col[2].lerp(V((-.25, .15, -.95)), near)
        P.reach(1, a, S.to_3x3() @ LBACK.lerp(V((.9, .25, -.5)), near), S.to_3x3() @ f, S.to_3x3() @ q, open=(8 + 22 * near - 26 * near * (1 - flick), 6 + 40 * near * flick, 10 * near))


def hip(P, p):
    """A hand on the hip, the other with the needle dropped beside her: waiting for the next one, in no hurry."""
    side = wave(p, 1)
    look = stops(p, (0, -8), (.18, 16), (.52, 6), (.70, -18), (.90, -8))
    stand(P, p, .8, knee=5 + 2 * wave(p, 2), hips=(0, -6 - 1.5 * side, 5), shift=(.020 + .006 * side, 0), roll=1)
    P.trunk((0, 3.5 + side, -2), (-1, 4 + side, .10 * look))
    P.look(look, 4, 9 + 4 * wave(p, 1, .2))
    needle(P, (-.300, -.235, 1.130 + .005 * wave(p, 2)), -30, 62 + 5 * wave(p, 2, .1), V((-.6, .8, -.2)))
    h = P.d["pelvis"]
    P.reach(1, h @ V((.240, .030, 1.049)), V((1, .35, .1)), h.to_3x3() @ V((-.38, -.86, -.34)), h.to_3x3() @ V((-.90, .30, -.30)), open=(34, 22, 0))


def wary(P, p, start=0.0, hunch=1.0):
    """Drawn towards what she has seen, the head cocked at it, the needle up beside her shoulder, a thumb on the plunger, the
    free hand out: come here. start: taken aback; hunch: how far she has bent to it since."""
    q = stops(p, (0, 0), (.22, 1), (.30, -1), (.62, .6), (.68, 0))                           # the lens, not quite still
    stand(P, p, 1.2 * hunch, lean=9 * hunch - 7 * start, knee=(16 + wave(p, 2)) * hunch, hips=(3 * hunch - 4 * start, 1, -8 * hunch), roll=.4 * wave(p) * hunch, sink=.006 * hunch - .016 * start)
    P.trunk((3 * hunch - 6 * start, 0, -4 * hunch), (5 * hunch - 9 * start, 1, -8 * hunch + wave(p) * hunch))
    P.look(2.5 * q, 7 * hunch - 4 * start + 1.5 * abs(q), 15 * hunch + 2 * q, .3)
    needle(P, (-.300 - .070 * start, -.225 + .004 * wave(p, 2) * hunch, 1.335 + .050 * start), -50 - 25 * start, 86 - 4 * start + 2 * wave(p, 2, .3) * hunch, V((-.50, .55, -.80)),
           push=(.004 + .004 * wave(p, 2, .2)) * hunch)
    S = P.d["chest"]
    P.reach(1, S @ V((.300 + .080 * start, -.330 + .200 * start, 1.120 + .030 * start)), S.to_3x3() @ V((.8, .6, -.2)), S.to_3x3() @ V((-.10, -.95, .10 + .5 * start)), S.to_3x3() @ V((-.25, .05, -.95)),
            open=(38 + 6 * wave(p, 2) + 14 * start, 24 + 8 * wave(p, 2, .1) + 10 * start, 12 + 14 * start))


def notice(P, p):
    """The moment she sees it: up on her springs and back, every finger open; she holds it, then comes down over the needle into Alert."""
    start = keys(p, (0, .10), (.26, 1.12), (.38, 1), (.52, 1), (.86, -.08), (1, 0))
    wary(P, 0, start, keys(p, (0, 0), (.50, .10), (.88, 1.06), (1, 1)))


def alert(P, p):
    """She has seen something, and looks."""
    wary(P, p)


def ride(P, p):
    """The rounds: upright, only just leaning into it, the whole of her swinging into slow curves as a skater does."""
    side = wave(p)
    P.carriage(at=(.012 * side, 0), lean=5 + .5 * wave(p, 2), roll=2.0 * wave(p, 1, .10), yaw=2.5 * wave(p, 1, .30), sink=.002 * wave(p, 6), knee=9 + 2.5 * wave(p, 2, .15),
               hips=(1, -3.5 * side, 4 * wave(p, 1, .25)), shift=(.012 * side, 0))
    P.trunk((-1, 1.5 * side, -2 * wave(p, 1, .25)), (-3, 2.0 * side, -4 * wave(p, 1, .25)))
    P.look(5 * wave(p, 1, .55), 3, -5 + 3 * wave(p, 1, .4))
    needle(P, (-.245, -.265 + .008 * wave(p, 2), 1.225 + .008 * wave(p, 2, .2)), -80, 76 + 3 * wave(p, 2, .1))
    beside(P, p, -.105 - .035 * side, .035 + .012 * wave(p, 1, .2), .012, open=(16, 12, 4))


def chase(P, p):
    """After you: folded low over the wheel, the needle levelled at you beside her shoulder like a spear, the free hand out."""
    jolt = wave(p, 4)
    P.carriage(at=(.010 * wave(p), 0), lean=19 + .8 * wave(p, 2), roll=2.2 * wave(p, 1, .1), yaw=1.5 * wave(p, 1, .3), sink=.006 + .003 * jolt, knee=27 + 2 * wave(p, 2, .2),
               hips=(4, -2 * wave(p), -8), shift=(0, .003 * jolt))
    P.trunk((5, 0, -4), (5 + wave(p, 2), 1.5 * wave(p), -10))
    P.look(0, 4 + 1.2 * wave(p, 2, .1), 5 + 3 * wave(p, 1, .4))
    bob = wave(p, 2, .15)
    needle(P, (-.400 - .006 * bob, -.090 + .030 * wave(p, 2), 1.500 + .026 * bob + .006 * jolt), 176 + 3 * wave(p, 1, .2), -30 + 5 * wave(p, 2, .3), V((-.55, .25, -.80)), flip=180, push=.004)
    S = P.d["chest"]
    P.reach(1, S @ V((.200, -.435 + .015 * wave(p, 2, .2), 1.300)), S.to_3x3() @ V((.9, .2, -.5)), S.to_3x3() @ V((-.12, -.96, .22)), S.to_3x3() @ V((-.30, -.22, -.93)),
            open=(46 + 8 * wave(p, 2), 34 + 10 * wave(p, 2, .12), 18))


def fight(P, p):
    """The mallet drawn, for the machine that will not lie down: low over bent knees, its head up before her shoulder; she sways
    from side to side behind it and twice feints with it. The needle is kept out of it, back at the hip."""
    side = wave(p, 1)
    feint = sum(ease((p - t) / .05) - ease((p - t - .05) / .11) for t in (.40, .56))
    stand(P, p, 1.4, lean=9 + 3 * feint, knee=27 + 3 * wave(p, 2) + 4 * feint, hips=(4, 2.5 * side, 12 - 6 * feint), roll=1.6 * side, sink=.010 + .005 * feint, shift=(.010 * side, 0))
    P.trunk((5, -1.5 * side, 4 - 3 * feint), (6 + 2 * feint, -1.5 * side, 8 - 8 * feint))
    P.look(0, 5, -7 + 4 * wave(p, 1, .3))
    mallet(P, (.235, -.400 - .055 * feint, 1.400 + .008 * wave(p, 2) - .030 * feint), 8 - 6 * feint, 92 + 5 * wave(p, 2, .1) - 34 * feint, V((.75, .15, -.8)))
    needle(P, (-.335, -.100, 1.060), -50, 76, V((-.45, .9, -.2)))


def rush(P, p):
    """Riding at it with the mallet: held back and low on her left, the shoulder ahead."""
    jolt = wave(p, 4)
    P.carriage(at=(.010 * wave(p), 0), lean=17 + .8 * wave(p, 2), roll=2.0 * wave(p, 1, .1), sink=.006 + .003 * jolt, knee=25 + 2 * wave(p, 2, .2), hips=(4, -2 * wave(p), 12), shift=(0, .003 * jolt))
    P.trunk((4, 0, 6), (4 + wave(p, 2), 1.5 * wave(p), 14))
    P.look(0, 4 + wave(p, 2, .1), -4 + 3 * wave(p, 1, .4))
    mallet(P, (.470, .140 + .012 * wave(p, 2), 1.120), 120, 38 + 4 * wave(p, 2, .1), V((.5, .8, .2)))
    needle(P, (-.250, -.260, 1.180), -60, 74, V((-.7, .8, -.2)))


def drag(P, p):
    """Hauling a patient by the ankle: her whole weight thrown forward off the wheel, the left arm drawn out behind, the pull
    coming in heaves; now and then she looks back at them. The shoulder comes down to the arm: DragGrip is just in its reach. (In the game the arm is put on the ankle: RobotTakes.)"""
    heave = math.sin(2 * math.pi * 2 * p - .9 * math.sin(2 * math.pi * 2 * p))           # a quick pull, a slow give
    back = keys(p, (0, 0), (.46, 0), (.58, 1), (.76, 1), (.88, 0), (1, 0))
    P.carriage(at=(0, -.020 * heave), lean=17 + 2 * heave, roll=-3.5, yaw=6, sink=.010 + .004 * heave, knee=28 + 3 * heave, hips=(4, 3, 24), shift=(-.012, 0))
    P.trunk((9 + 1.5 * heave, 4, 10), (13 + 2 * heave, 6, 22 + 5 * back))
    P.look(6 + 84 * back, 8 + 14 * back, -6 + 10 * back, .42)
    needle(P, (-.260, -.300 + .012 * heave, 1.200), -70, 74 - 3 * heave, V((-.7, .8, -.2)))
    P.reach(1, V((.292, .285, .985)), V((.8, .5, .35)), V((.10, .70, -.71)), V((-.95, 0, -.2)), open=(0, 0, 0))


def off(P, p):
    """Switched off: the wheel locks, the knees go, she folds over it, the head and the arms last, and hangs there swaying out."""
    fall = keys(p, (0, 0), (.36, 1.14), (.50, .92), (.64, 1.04), (.80, 1), (1, 1))
    late = keys(p, (.08, 0), (.48, 1.18), (.64, .90), (.80, 1.03), (1, 1))
    last = keys(p, (.14, 0), (.58, 1.24), (.74, .86), (.88, 1.05), (1, 1))
    P.carriage(at=(0, .02 * fall), lean=17 * fall, roll=-3.5 * fall, yaw=-4 * fall, sink=.015 * fall, knee=44 * fall, hips=(-2 * fall, 3 * fall, -4 * fall))
    P.trunk((15 * late, 3 * late, 2 * late), (20 * late, 4 * late, 5 * late), (14 * last, 2 * last, 0), (24 * last, 12 * last, -10 * last))
    hung = ease(p / .5)
    root = P.d["chest"] @ V((-.20, 0, 1.40))                       # (both arms hang from the shoulders, plumb)
    grip = (P.d["chest"] @ V((-.24, -.27, 1.25))).lerp(root + V((-.085, -.085 - .03 * (last - 1), -.450)), hung)
    P.hold(-1, grip, aim(-90, 82).lerp(aim(-12, 8 + 30 * (1 - last)), hung), BACK.lerp(V((-.5, .85, 0)), hung))
    root = P.d["chest"] @ V((.20, 0, 1.40))
    P.reach(1, (P.d["chest"] @ V((.262, .012, .912))).lerp(root + V((.040, -.03 - .04 * (last - 1), -.485)), hung) + V((.110, -.030, 0)) * math.sin(math.pi * hung), LBACK, open=(14 * last, 10 * last, 6 * last))


TAKES = {"Idle": Take(240, True, idle), "Needle": Take(210, False, inspect), "Hip": Take(240, True, hip), "Notice": Take(24, False, notice), "Alert": Take(90, True, alert), "Ride": Take(120, True, ride, speed=1.6),
         "Chase": Take(60, True, chase, speed=3.6), "Fight": Take(150, True, fight), "Rush": Take(60, True, rush, speed=3.6), "Drag": Take(80, True, drag, speed=1.0), "Off": Take(48, False, off)}
