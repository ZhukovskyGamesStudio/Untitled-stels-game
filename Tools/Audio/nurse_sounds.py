"""The renegade nurse's own body sounds — only mechanical (the user, 2026-12-15: no hum at all; her movement a wheel
turning and her parts clanking, her attack only a robot arm moving; the first takes were "generic", "cartoonish", then
"too noisy and loud").

    python Tools/Audio/nurse_sounds.py [<Art/Audio root>]

Synthesised, deterministic (seeded), written beside her voice lines in <root>/Robots/Nurse/:
- motor_nurse.wav   a seamless 6 s loop of her rolling, at a middle speed: the rubber wheel turning on vinyl, its axle's
                    tick once a turn, a light gear tick, now and then a loose part of her knocking. Played only while she
                    moves (RobotSoundSet.MotorFullSpeed → LoopSound.ByMotion: louder and faster with her speed, silent
                    standing; "motor_" keeps it PCM: AudioBuilder.ShortLoop)
- nurse_windup.wav  her syringe arm drawn back (0.8 s, her windup): a joint unlocking, the gearbox ratcheting, the arm
                    locking cocked
- nurse_strike.wav  the thrust: the gearbox's quick burst and the joint clanking to its stop

The asset builder gives them to her sound set (DangerBuilder.NurseSounds).
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

from generate_sounds import SR, at, bandpass, env, fade, lowpass, mix, t_axis  # noqa: E402

rng = np.random.default_rng(4207)


def noise(dur):
    return rng.uniform(-1, 1, int(dur * SR))


def seamless(render, length, xfade=0.3):
    """Renders length + xfade and crossfades the overrun into the start: the end runs on into the start without a
    step, and the start is not doubled (generate_sounds.loop adds the tail on top: twice as loud there, a click after)."""
    x = render(length)
    n, m = int(length * SR), int(xfade * SR)
    out = x[:n].copy()
    k = np.linspace(0.0, 1.0, m)
    out[:m] = x[:m] * k + x[n:n + m] * (1 - k)
    return out


def clank(base, dur=0.12, bright=1.0):
    """A small metal part knocking: a few inharmonic partials dying fast (higher ones faster) over a dull hit."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    x = np.zeros(n)
    for ratio, amp, decay in ((1.0, 1.0, 0.045), (1.52, 0.55, 0.032), (2.27, 0.3 * bright, 0.022), (3.1, 0.15 * bright, 0.015)):
        x += amp * np.sin(2 * np.pi * base * ratio * t + rng.uniform(0, 6.28)) * np.exp(-t / decay)
    hit = lowpass(noise(dur), 1200) * np.exp(-t / 0.006) * 0.8
    return (x * 0.5 + hit) * env(n, 0.0005, dur)


def tick(lo=500, hi=2200, dur=0.008):
    return bandpass(noise(dur), lo, hi) * env(int(dur * SR), 0.0003, dur * 0.4)


def ratchet(dur, rate, lo=600, hi=2400, level=0.4):
    """A gearbox turning: a train of tooth ticks, <rate> per second (a function of 0..1 through the move)."""
    out = np.zeros(int(dur * SR) + 1)
    tt = 0.0
    while tt < dur:
        k = tt / dur
        c = tick(lo, hi) * level * rng.uniform(0.6, 1.0)
        i = int(tt * SR)
        out[i:i + len(c)] += c[:len(out) - i]
        tt += 1.0 / max(rate(k), 1.0)
    return out[:int(dur * SR)]


def motor(length=6.0):
    """Loop: her rolling, mechanical only — no tone of a motor anywhere."""
    def render(L):
        d = L + 0.3
        n = int(d * SR)
        t = t_axis(d)
        turn = 2.5  # wheel turns a second at this middle speed (15 in the loop: whole)
        # the rubber wheel on vinyl, breathing once a turn
        roll = lowpass(noise(d), 320) * 0.22 * (0.65 + 0.35 * np.sin(2 * np.pi * turn * t) ** 2)
        x = roll
        # the axle: a soft tick once a turn, a fainter one half a turn later
        for i in range(int(d * turn) + 1):
            for off, lvl in ((0.0, 0.35), (0.5, 0.15)):
                at_s = (i + off) / turn
                c = tick(400, 1600, 0.01) * lvl
                j = int(at_s * SR)
                if j < n:
                    x[j:j + len(c)] += c[:n - j]
        # the gear train to the wheel: light ticks, 6 a turn
        x += ratchet(d, lambda k: turn * 6, 700, 2000, 0.06)[:n]
        # loose parts of her knocking: the vials, the clamp, the tool arm — a few, at uneven times
        for at_s, base, lvl in ((0.42, 610, 0.5), (1.37, 880, 0.3), (2.05, 520, 0.6), (3.18, 760, 0.35), (3.9, 610, 0.25),
                                (4.71, 940, 0.3), (5.36, 540, 0.45)):
            c = clank(base, 0.1, 0.6) * lvl * 0.35
            j = int(at_s * SR)
            x[j:j + len(c)] += c[:n - j]
        return x
    return seamless(render, length)


def windup(d=0.8):
    """The syringe arm drawn back: a joint unlocking, the gearbox ratcheting up and easing off, the arm locked cocked."""
    unlock = clank(430, 0.12, 0.5) * 0.5
    gears = ratchet(0.6, lambda k: 18 + 34 * np.sin(np.pi * k), 500, 1800, 0.45)
    # the gearbox's housing under the ticks: a dull rumble that follows them (noise, no tone)
    body = lowpass(noise(0.6), 500) * np.sin(np.pi * np.linspace(0, 1, int(0.6 * SR))) * 0.12
    lock = clank(560, 0.14, 0.7) * 0.7
    return fade(mix(at(unlock, 0.0, d), at(gears + body, 0.07, d), at(lock, d - 0.13, d)), 0.002, 0.02)


def strike(d=0.4):
    """The thrust: the gearbox's quick burst and the joint clanking to its stop, a rattle after."""
    burst = ratchet(0.11, lambda k: 70, 500, 2000, 0.5)
    body = lowpass(noise(0.11), 600) * 0.18
    stop = clank(380, 0.2, 0.6) * 1.0
    rattle = clank(820, 0.08, 0.4) * 0.25
    return fade(mix(at(burst + body, 0.0, d), at(stop, 0.1, d), at(rattle, 0.19, d)), 0.002, 0.04)


def write(path, x, peak):
    import wave
    x = x / max(np.max(np.abs(x)), 1e-9) * peak
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print("wrote", path, f"{len(data) / SR:.2f}s")


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    out = os.path.join(args[0] if args else os.path.join("Assets", "_Game", "Art", "Audio"), "Robots", "Nurse")
    write(os.path.join(out, "motor_nurse.wav"), motor(), 0.5)
    write(os.path.join(out, "nurse_windup.wav"), windup(), 0.45)
    write(os.path.join(out, "nurse_strike.wav"), strike(), 0.6)


if __name__ == "__main__":
    main()
