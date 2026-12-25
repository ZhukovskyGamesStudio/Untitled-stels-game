"""A crouched player's steps: the same foot on the same floor, let down with care — on each of the seven surfaces.

    python Tools/Audio/crouch_steps.py

Each is one walked step already in Art/Audio/Player (step_<surface>_0..3, cut from CC0 recordings: CREDITS.md) made quiet the
way a careful foot makes it: one soft knock and its short tail. The knock's click is rounded off (a slower onset, its peak
pressed down), the top is taken away, the grit after it dies sooner, and the heel's low weight stays. Nothing is laid over it:
a first version laid grains of the rub over one another for a rolled foot, and read as snow, sand and paper (the user,
2026-12-24). Deterministic. Writes Player/crouch_<surface>_0..3.
"""
import os
import wave

import numpy as np
from scipy import signal

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Art", "Audio", "Player")

# surface: (the top is taken away over this, Hz; what is left of it over that, share; the tail halves in, s; loudness by its loudest 50 ms)
SURFACES = {
    "concrete": (750, 0.10, 0.030, 0.150),
    "tile": (1000, 0.12, 0.028, 0.145),
    "wood": (650, 0.08, 0.040, 0.155),
    "soft": (600, 0.06, 0.030, 0.145),
    "carpet": (450, 0.05, 0.030, 0.115),
    "metal": (900, 0.10, 0.045, 0.150),
    "wet": (1300, 0.10, 0.045, 0.145),
}
BEFORE, ONSET = 0.030, 0.014     # what is kept before the knock, and how long the foot takes to come down, seconds
LENGTH = 0.26


def load(name):
    with wave.open(os.path.join(OUT, name + ".wav"), "rb") as w:
        assert (w.getnchannels(), w.getsampwidth(), w.getframerate()) == (1, 2, SR), name
        return np.frombuffer(w.readframes(w.getnframes()), np.int16) / 32768.0


def save(name, x):
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype(np.int16).tobytes())


def loudness(x, seconds):
    k = int(seconds * SR)
    return np.sqrt(np.convolve(x ** 2, np.ones(k) / k, "same"))


def crouch(surface, i):
    top, left, half, loud = SURFACES[surface]
    x = load(f"step_{surface}_{i}")
    knock = int(loudness(x, 0.005).argmax())
    x = np.concatenate([np.zeros(int(BEFORE * SR)), x, np.zeros(int(LENGTH * SR))])[knock:knock + int(LENGTH * SR)]
    low = signal.sosfilt(signal.butter(2, top, "low", fs=SR, output="sos"), x)
    x = low + left * (x - low)
    x = signal.sosfiltfilt(signal.butter(2, 3500, "low", fs=SR, output="sos"), x)
    x = signal.sosfiltfilt(signal.butter(2, 45, "high", fs=SR, output="sos"), x)
    t = np.arange(len(x)) / SR - BEFORE
    # the foot comes down over ONSET, and what follows the knock dies away
    x = x * np.where(t < 0, np.exp(-(t / ONSET) ** 2), 0.5 ** (np.maximum(t - 0.02, 0) / half))
    env = loudness(x, 0.004)
    x = x / np.sqrt(env / env.max() + 0.12)          # the knock's peak pressed towards its body
    x = x / loudness(x, 0.05).max() * loud
    fade = int(0.02 * SR)
    x[:fade // 4] *= np.linspace(0, 1, fade // 4)
    x[-fade:] *= np.linspace(1, 0, fade)
    return np.tanh(x)


if __name__ == "__main__":
    for surface in SURFACES:
        for i in range(4):
            save(f"crouch_{surface}_{i}", crouch(surface, i))
    print("wrote", 4 * len(SURFACES), "clips")
