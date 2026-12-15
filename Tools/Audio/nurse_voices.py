"""The renegade nurse's voice lines (English only for now: 2026-12-15).

    python Tools/Audio/nurse_voices.py [<Art/Audio root>] [--voice=af_bella] [--speed=<all lines>]

Speaks every line below with a Kokoro-82M voice (Apache-2.0, generate_voices.speak_kokoro: seeded, the same clips every
run) in her timing (say: slow, a pause at every "...", the end dropped lower) and makes it sound like a sweet-voiced ward
android: a faint chorus, a soft ring under the voice, a bit of machine (robotic: a metal ring, digital grit, a faint buzz — the user asked for "a bit robotic" on 2026-12-15), a small tiled room. Writes 16-bit mono WAV files <root>/Robots/Nurse/nurse_<line>_<n>.wav; the asset builder puts each
line's takes into the nurse's line set (RobotNurseLines.asset, DangerBuilder.NurseLines) and the sound director picks one
when the line comes up (RobotLineRules).
"""
import os
import re
import sys

import numpy as np
from scipy import signal

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import generate_voices as gv  # noqa: E402

SR = gv.SR

# line -> takes; a line is what she says when (RobotLineRules.Line): she notices a patient, goes after one, loses one,
# puts one to sleep, drags one away, lays one in a bed, turns on a servant robot, and murmurs on her rounds
# (the dots are her pauses: each piece is spoken alone and a "..." holds a beat longer — the teasing timing the user chose
# on 2026-12-15 over Chatterbox: Kokoro af_bella, slower, the line's end dropped lower)
LINES = {
    "spotted": ["Patient detected.", "Oh... a new patient.", "There you are... sweetheart.", "Mmm. Hold still, patient.",
                "I see you... darling."],
    "chase": ["You need treatment, darling.", "Don't run from your nurse...", "Time for your injection.",
              "Shh... This won't hurt a bit.", "Come back to bed... sweetie.", "Doctor's orders, darling.",
              # said again now and then while the chase goes on (RobotLineRules.Aside, 2026-12-15)
              "Where are you going... sweetie?", "Running only raises your pulse...", "Be a good patient... and stop.",
              "I'll be gentle... I promise."],
    "lost": ["Missed your appointment... darling.", "Hide all you like... I'll find you.", "Patient escaped. How naughty...",
             "You'll be back... They always come back."],
    "downed": ["Medical care is in process.", "There, there... Sleep now.", "Shh... Nurse is here.", "Sweet dreams... patient."],
    "dragging": ["Medical care is in process.", "Back to bed with you...", "Almost there, darling.", "Visiting hours are over."],
    "bedded": ["Lie still... The doctor will see you soon.", "All tucked in.", "Rest now, darling... Doctor's orders."],
    "foe": ["You're not on my list.", "Hands off my patient!", "Out of my ward!", "Unauthorised personnel.",
            "This patient... is mine.", "Step aside... tin can.", "Nobody touches my patients.", "Back to your station!"],
    "rounds": ["Rounds... rounds... rounds.", "Mmm... Who's next on my list?", "Lights out, everyone...",
               "Is anyone feeling unwell?", "Time for your medicine...", "So many patients... So little time."],
}
# how fast she speaks a line: slow and teasing with a patient, brisk with a robot in her way
SPEED = {"foe": 0.95}
SLOW = 0.84
PAUSE, HOLD = 0.22, 0.38     # seconds after a sentence, after a "..."


def say(text, voice, speed):
    """A line piece by piece (split after . ! ? and after every "..."), with her pauses between, then the whole of it
    4 % lower and slower — the drop at the end of a purr."""
    out = []
    for part in [p for p in re.split(r"(?<=[.!?])\s+|(?<=\.\.\.)\s*", text) if p.strip()]:
        out += [gv.trim(gv.speak_kokoro(part, voice, speed)), np.zeros(int((HOLD if part.endswith("...") else PAUSE) * SR))]
    x = np.concatenate(out[:-1])
    return signal.resample(x, int(len(x) * 1.04))


ROBOTIC = 1.0   # how much of the machine is heard in her voice (the user, 2026-12-15: "a bit robotic"); 0 = none


def robotic(x, amount=None):
    """A bit of machine in the voice, the words kept clear: a short metal ring (a comb at ~470 Hz, the speaker in her
    head), a layer of the voice sampled coarsely (12 kHz, 10 bits: digital grit) and a faint buzz riding its loudness."""
    a = ROBOTIC if amount is None else amount
    if a <= 0:
        return x
    d = int(0.0021 * SR)
    den = np.zeros(d + 1)
    den[0], den[-1] = 1.0, -0.38
    ring = signal.lfilter([1.0], den, x) * 0.62
    hold = int(SR / 12000)
    grit = np.repeat(x[::hold], hold)[:len(x)]
    grit = np.round(grit * 512) / 512
    t = np.arange(len(x)) / SR
    level = signal.lfilter([0.002], [1, -0.998], np.abs(x)) * 3
    buzz = signal.square(2 * np.pi * 190 * t, 0.3) * level * 0.05
    wet = 0.55 * ring + 0.45 * grit + buzz
    return (1 - 0.45 * a) * x + 0.45 * a * wet


def android(x):
    """A sweet voice through a little speaker in a porcelain head: a touch slower, a faint chorus, a soft ring, a tiled room."""
    x = signal.resample(x, int(len(x) / 0.97))
    t = np.arange(len(x)) / SR
    x = 0.9 * x + 0.12 * x * np.sin(2 * np.pi * 95 * t)
    x = robotic(x)
    y = x.copy()
    d = int(0.007 * SR)
    y[d:] += 0.28 * x[:-d]
    for delay, gain in ((0.019, 0.16), (0.034, 0.09)):
        k = int(delay * SR)
        y[k:] += gain * x[:-k]
    return gv.bandpass(y, 140, 9000, 2)


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    out = args[0] if args else os.path.join("Assets", "_Game", "Art", "Audio")
    voice, speed = "af_bella", None
    for a in sys.argv[1:]:
        if a.startswith("--voice="):
            voice = a.split("=", 1)[1]
        elif a.startswith("--speed="):
            speed = float(a.split("=", 1)[1])
    for line, takes in LINES.items():
        for n, text in enumerate(takes):
            x = android(say(text, voice, speed or SPEED.get(line, SLOW)))
            gv.write(os.path.join(out, "Robots", "Nurse", f"nurse_{line}_{n}.wav"), np.concatenate([x, np.zeros(int(0.08 * SR))]))


if __name__ == "__main__":
    main()
