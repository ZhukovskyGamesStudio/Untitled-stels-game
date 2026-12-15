"""The words a player hears whispered after the nurse's sedative (the haunted ears, recorded.py haunt_whisper_*): each line
spoken by a CC0 Piper voice (ru_RU-dmitri-medium, en_US-joe-medium: their model cards say CC0) into
Tools/Audio/cache/haunt_tts/<lang>_<n>.wav, where decode_cc0.py picks it up like a downloaded recording; recorded.py turns
the speech into a whisper (its voicing replaced by breath).

    python Tools/Audio/haunt_voices.py
    blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Audio/decode_cc0.py
    python Tools/Audio/import_cc0_sounds.py --only Haunt/

Piper is run without its noise, so the same lines give the same files.
"""
import os
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
PIPER = os.path.join(ROOT, "Tools", "Audio", "cache", "piper")
OUT = os.path.join(ROOT, "Tools", "Audio", "cache", "haunt_tts")

# the same five lines in both languages (n is the clip's number in either)
LINES = {
    "ru": ["обернись", "я тебя вижу", "ты не один", "иди к нам", "не спи"],
    "en": ["turn around", "I can see you", "you are not alone", "come to us", "don't sleep"],
}
VOICES = {"ru": "ru_RU-dmitri-medium", "en": "en_US-joe-medium"}


def main():
    os.makedirs(OUT, exist_ok=True)
    for lang, lines in LINES.items():
        model = os.path.join(PIPER, VOICES[lang] + ".onnx")
        if not os.path.exists(model):
            sys.exit(f"no Piper voice {model} (python -m piper_tts.download_voices --download-dir {PIPER} {VOICES[lang]})")
        for n, text in enumerate(lines):
            path = os.path.join(OUT, f"{lang}_{n}.wav")
            # (UTF-8 mode: Piper would read Cyrillic in the ANSI code page otherwise)
            subprocess.run([sys.executable, "-X", "utf8", "-m", "piper_tts", "-m", model, "-f", path, "--noise-scale", "0",
                            "--noise-w-scale", "0", "--length-scale", "1.25"], input=text.encode("utf-8"), check=True,
                           stdout=subprocess.DEVNULL)
            print("spoke", lang, n)


if __name__ == "__main__":
    main()
