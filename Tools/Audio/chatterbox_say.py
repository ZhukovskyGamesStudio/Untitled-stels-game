"""
Speaks one line with Chatterbox Multilingual (Resemble AI, MIT; its own environment Tools/Audio/cache/venv-chatterbox, as
`pip install chatterbox-tts` pins its own torch) in the voice of a reference clip, for generate_voices.py:

    <venv python> Tools/Audio/chatterbox_say.py <language> <reference.wav> <out.wav> [cfg_weight] [exaggeration] < text

The text is UTF-8 on stdin. Each sentence is spoken on its own: seeds 0, 1, 2… until a take is one phrase
(generate_voices.one_phrase — Chatterbox sometimes adds syllables after a pause), then the sentences are joined with a fixed
pause. Seeded, so a line comes out the same every run on the same device. The output (16-bit) carries Resemble's inaudible
PerTh watermark.
"""
import os
import re
import sys

import numpy as np
import soundfile as sf
import torch
from chatterbox.mtl_tts import ChatterboxMultilingualTTS

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from generate_voices import one_phrase  # noqa: E402

SEEDS = 8
PAUSE = 0.35  # between sentences, s


def main():
    language, reference, out = sys.argv[1:4]
    cfg = float(sys.argv[4]) if len(sys.argv) > 4 else 0.5
    exaggeration = float(sys.argv[5]) if len(sys.argv) > 5 else 0.4
    text = sys.stdin.buffer.read().decode("utf-8").strip()
    model = ChatterboxMultilingualTTS.from_pretrained(device="cuda" if torch.cuda.is_available() else "cpu")
    sr = model.sr
    parts = []
    for sentence in (s for s in re.split(r"(?<=[.!?])\s+", text) if s):
        for seed in range(SEEDS):
            torch.manual_seed(seed)
            # (the reference must be a native speaker of the language: an English reference gave Russian a clear English accent)
            wav = model.generate(sentence, language_id=language, audio_prompt_path=reference, exaggeration=exaggeration, cfg_weight=cfg)
            take = one_phrase(wav.squeeze().cpu().numpy().astype(np.float64), sr)
            if take is not None:
                print(f"chatterbox: sentence {len(parts) + 1}, take {seed}", file=sys.stderr)
                parts.append(take)
                break
        else:
            sys.exit(f"chatterbox: no clean take of sentence {len(parts) + 1} in {SEEDS} seeds")
    gap = np.zeros(int(PAUSE * sr))
    x = np.concatenate([p for part in parts for p in (part, gap)][:-1])
    x = x / max(1.0, np.max(np.abs(x)))  # (never clip)
    sf.write(out, x, sr, subtype="PCM_16")


if __name__ == "__main__":
    main()
