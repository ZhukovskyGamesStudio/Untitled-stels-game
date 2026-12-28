"""
Robot voice lines for USG (untitled stels game) (Windows only).

    python Tools/Audio/generate_voices.py [Assets/_Game/Art/Audio] [--sensor | --alarm | --ai | --chief=<key's start>] [--piper-ru=<voice>] [--piper-en=<voice>] [--kokoro-en=<voice>]
           [--chatterbox-ru=<reference.wav>] [--chatterbox-en=<reference.wav>] [--silero-ru=<ru_speaker>]

Speaks each line with the Russian Windows text-to-speech voice (System.Speech, «Microsoft Irina Desktop»; any ru-RU voice
works), then makes it sound like a security robot: lower and slower, ring modulation, a narrow radio band, a metallic comb,
a little bit crushing and a radio chirp in front. Writes 16-bit mono WAV files into <out>/Robots/voice_<name>.wav. The hostage's lines go to <out>/Voices/hostage_*.wav,
the camp chief's (every chief.* line of hud.csv, Russian and English) to <out>/Voices/chief_<line>_<ru|en>.wav
(--chief=chief.give.radio: only those whose key starts so), the ceiling
motion sensor's (every voice.motion.* line of robots.csv) to <out>/Robots/sensor_motion_<line>_<ru|en>.wav (--sensor: only those),
the alarm's announcements (ALARM_FLOORS) to <out>/Alarm/alarm_floor_<number|basement>_<ru|en>.wav (--alarm: only those; the game's
English ones: `--alarm --kokoro-en=af_heart`),
the Bunker's AI over the car's terminal (every car.ai.* line of hud.csv) to <out>/Voices/ai_<line>_<ru|en>.wav (--ai: only those; no
Russian ones yet, 2026-12-25: made on a computer without «Microsoft Pavel»).
The text-to-speech output is stable for the same voice, so re-running gives the same files.

The motion sensor's lines can come from Piper instead (a local neural text-to-speech, `pip install piper-tts`): --piper-ru /
--piper-en name a voice in Tools/Audio/cache/piper (`python -m piper_tts.download_voices --download-dir Tools/Audio/cache/piper
ru_RU-dmitri-medium en_US-joe-medium`). Each voice's licence is on its model card at huggingface.co/rhasspy/piper-voices — most
are non-commercial or research-only; dmitri and joe are CC0. Piper is run with its noise off, so its clips are stable too.
To compare voices without touching the game's clips, give another output folder:

    python Tools/Audio/generate_voices.py Logs/voices/piper --sensor --piper-ru=ru_RU-dmitri-medium --piper-en=en_US-joe-medium

English can come from Kokoro-82M (Apache-2.0 weights trained on permissive audio, `pip install kokoro soundfile`; the model
downloads itself on first use): --kokoro-en=<voice>, e.g. af_heart / af_bella (female), am_michael / am_fenrir (male), bf_emma,
bm_george (British) — the list and grades in huggingface.co/hexgrad/Kokoro-82M/blob/main/VOICES.md. No Russian.

Any language can come from Chatterbox Multilingual (Resemble AI, MIT code and weights; no longer maintained; its clips carry an
inaudible watermark) in the voice of a reference clip (5–10 s of clean speech you have the rights to): --chatterbox-ru=<wav>. It
lives in its own environment, as it pins its own torch:

    python -m venv Tools/Audio/cache/venv-chatterbox
    Tools/Audio/cache/venv-chatterbox/Scripts/python -m pip install chatterbox-tts

Chatterbox's Russian has a clear English accent whatever the reference (af_heart, or native Russian LibriVox readers): not
used for Russian. Russian comes from Silero's "V5 CIS Base" model (MIT, unlike Silero's other models, which are non-commercial):
29 built-in voices reading Russian (spell ё; mark a wrong stress with +, з+амок), --silero-ru=ru_<name> (female: ru_ekaterina, ru_oksana, ru_zinaida, ru_karina, ru_vika,
ru_zara, ru_saida, ru_aigul, ru_albina, ru_alfia, ru_alfia2, ru_kermen, ru_nurgul, ru_onaoy, ru_ramilia, ru_zhadyra, ru_zhazira).
Download the model (92 MB) to Tools/Audio/cache/silero/:
    https://models.silero.ai/models/tts/ru/v5_cis_base_nostress.pt

Silero's voices sounded accented too: the game has no Russian sensor lines for now (2026-12-14) and plays the English ones.
The sensor's English: `--sensor --kokoro-en=af_heart`. `--make-heart-ref` writes af_heart reading English, unfiltered
(Tools/Audio/cache/refs/af_heart_ref.wav), the reference tried for Chatterbox.
"""
import csv
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np
from scipy import signal

SR = 44100

LINES = {
    "voice_spotted": "Обнаружен нарушитель.",
    "voice_chase": "Веду преследование.",
    "voice_lost": "Нарушитель потерян.",
    "voice_eliminated": "Нарушитель устранён.",
}

# The hostage in the cage calls to the players who see it (a person, not a robot: no robot effect, a small room around it).
HOSTAGE = {
    "hostage_help": "Эй! Я здесь! Помогите!",
    "hostage_key": "Ключ у охранника! Заберите ключ!",
    "hostage_out": "Вытащите меня отсюда, пожалуйста!",
    "hostage_quiet": "Тише... Они где-то рядом.",
    "hostage_hurry": "Быстрее, пока они не вернулись!",
}

SPEAK = r"""
Add-Type -AssemblyName System.Speech
$s = New-Object System.Speech.Synthesis.SpeechSynthesizer
$voice = $s.GetInstalledVoices() | Where-Object { if ($env:VOICE_NAME) { $_.VoiceInfo.Name -like "*$env:VOICE_NAME*" } else { $_.VoiceInfo.Culture.Name -eq 'ru-RU' } } | Select-Object -First 1
if ($voice -eq $null) { Write-Error 'No ru-RU text-to-speech voice installed'; exit 1 }
$s.SelectVoice($voice.VoiceInfo.Name)
$s.Rate = 2
$fmt = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo 44100, ([System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen), ([System.Speech.AudioFormat.AudioChannel]::Mono)
$s.SetOutputToWaveFile($env:VOICE_OUT, $fmt)
$s.Speak($env:VOICE_TEXT)
$s.Dispose()
"""


# The camp's chief (CampChief): his lines come from the string table (hud.csv, chief.*), in both languages — Russian with
# the male OneCore voice «Microsoft Pavel» (Windows.Media.SpeechSynthesis), English with «Microsoft Zira Desktop» (System.Speech) lowered and slowed.
STRINGS = os.path.join("Assets", "_Game", "Resources", "Strings", "hud.csv")

SPEAK_ONECORE = r"""
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media.SpeechSynthesis, ContentType = WindowsRuntime]
$null = [Windows.Storage.Streams.DataReader, Windows.Storage.Streams, ContentType = WindowsRuntime]
$asTask = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
function Await($op, [Type]$t) { $task = $asTask.MakeGenericMethod($t).Invoke($null, @($op)); $task.Wait(); $task.Result }
$s = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
$v = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices | Where-Object { $_.DisplayName -like "*$env:VOICE_NAME*" } | Select-Object -First 1
if ($v -eq $null) { Write-Error "No voice $env:VOICE_NAME"; exit 1 }
$s.Voice = $v
$stream = Await ($s.SynthesizeTextToStreamAsync($env:VOICE_TEXT)) ([Windows.Media.SpeechSynthesis.SpeechSynthesisStream])
$reader = New-Object Windows.Storage.Streams.DataReader($stream.GetInputStreamAt(0))
$size = [uint32]$stream.Size
$null = Await ($reader.LoadAsync($size)) ([UInt32])
$bytes = New-Object byte[] $size
$reader.ReadBytes($bytes)
[IO.File]::WriteAllBytes($env:VOICE_OUT, $bytes)
"""


def speak_onecore(text, voice, path):
    env = dict(os.environ, VOICE_OUT=path, VOICE_TEXT=text, VOICE_NAME=voice)
    subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", SPEAK_ONECORE], check=True, env=env, stderr=subprocess.DEVNULL)
    with wave.open(path, "rb") as w:
        sr, width, ch = w.getframerate(), w.getsampwidth(), w.getnchannels()
        raw = w.readframes(w.getnframes())
    data = np.frombuffer(raw, dtype=np.int16 if width == 2 else np.int32).astype(np.float64)
    data = data.reshape(-1, ch).mean(axis=1) / (32768.0 if width == 2 else 2147483648.0)
    return signal.resample(data, int(len(data) * SR / sr)) if sr != SR else data


# The ceiling motion sensor (MotionSensor): its two lines from the string table (robots.csv, voice.motion.*), in both languages —
# a flat machine announcement: Russian «Microsoft Irina Desktop», English «Microsoft Zira Desktop» (System.Speech), each made
# robotic more lightly than the guards (a monotone ring, a narrow band) after a two-tone chime.
ROBOT_STRINGS = os.path.join("Assets", "_Game", "Resources", "Strings", "robots.csv")


PIPER_DIR = os.path.join("Tools", "Audio", "cache", "piper")


def piper_model(voice):
    """The Piper voice's model file; stops the run if it is not downloaded."""
    model = os.path.join(PIPER_DIR, voice + ".onnx")
    if not os.path.exists(model) or not os.path.exists(model + ".json"):
        sys.exit(f"no Piper voice {model} (python -m piper_tts.download_voices --download-dir {PIPER_DIR} {voice})")
    return model


def speak_piper(text, voice, path):
    """Speaks text with a Piper voice (<PIPER_DIR>/<voice>.onnx), returned at SR as floats."""
    model = piper_model(voice)
    # (UTF-8 mode: on Windows Piper would read the text in the ANSI code page and spell out Cyrillic as garbage;
    # no noise: Piper's output is random otherwise and every run would change the game's clips)
    try:
        subprocess.run([sys.executable, "-X", "utf8", "-m", "piper_tts", "-m", model, "-f", path, "--noise-scale", "0",
                        "--noise-w-scale", "0"], input=text.encode("utf-8"), check=True, stdout=subprocess.DEVNULL)
    except subprocess.CalledProcessError as e:
        sys.exit(f"Piper failed on {voice} (is piper-tts installed, is {model}.json there?): {e}")
    with wave.open(path, "rb") as w:
        sr, width = w.getframerate(), w.getsampwidth()
        assert width == 2 and w.getnchannels() == 1
        data = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float64) / 32768.0
    return signal.resample(data, int(len(data) * SR / sr)) if sr != SR else data


s_kokoro = {}


def speak_kokoro(text, voice, speed=1.0):
    """Speaks English text with a Kokoro-82M voice (a…: American, b…: British) at `speed`, returned at SR as floats."""
    try:
        from kokoro import KPipeline
    except ImportError:
        sys.exit("Kokoro is not installed (pip install kokoro soundfile)")
    code = voice[0]
    if code not in ("a", "b"):
        sys.exit(f"Kokoro voice {voice}: only English voices (a…, b…) are used here")
    if code not in s_kokoro:
        s_kokoro[code] = KPipeline(lang_code=code, repo_id="hexgrad/Kokoro-82M", device="cpu")  # (CPU: the same clips on every machine)
    import torch
    torch.manual_seed(0)  # (the model draws noise as it speaks: seeded, a line comes out the same every run)
    parts = [np.asarray(audio, dtype=np.float64) for _, _, audio in s_kokoro[code](text, voice=voice, speed=speed) if audio is not None]
    if not parts:
        sys.exit(f"Kokoro gave no audio for {text!r} ({voice})")
    data = np.concatenate(parts)
    return signal.resample(data, int(len(data) * SR / 24000))


CHATTERBOX = os.path.join("Tools", "Audio", "cache", "venv-chatterbox", "Scripts", "python.exe")
HEART_REF = os.path.join("Tools", "Audio", "cache", "refs", "af_heart_ref.wav")
HEART_REF_TEXT = ("Security check in progress. Please remain where you are. All doors on this floor are now locked, and the "
                  "system is recording every movement in the corridor.")


SILERO = os.path.join("Tools", "Audio", "cache", "silero", "v5_cis_base_nostress.pt")
SILERO_SR = 48000
s_silero = None


def silero_ready(speaker):
    """Stops the run unless the Silero model is there and has the speaker."""
    if not os.path.exists(SILERO):
        sys.exit(f"no Silero model {SILERO} (download link in this script's notes)")
    if not speaker.startswith("ru_") or speaker not in silero_model().speakers:  # (the prefix picks the model's language)
        sys.exit(f"no Russian Silero speaker {speaker}; Russian ones: "
                 + ", ".join(s for s in silero_model().speakers if s.startswith("ru_")))


def silero_model():
    global s_silero
    if s_silero is None:
        import torch
        s_silero = torch.package.PackageImporter(SILERO).load_pickle("tts_models", "model")
    return s_silero


def speak_silero(text, speaker):
    """Speaks text with a Silero CIS Base voice, returned at SR as floats. The nostress model has no accentor: the network
    guesses stress, the text must spell ё, and a wrong stress is fixed with + before the vowel (з+амок)."""
    import torch
    torch.manual_seed(0)
    audio = silero_model().apply_tts(text=text, speaker=speaker, sample_rate=SILERO_SR).numpy().astype(np.float64)
    return signal.resample(audio, int(len(audio) * SR / SILERO_SR))


def chatterbox_ready(reference):
    """Stops the run unless Chatterbox's environment and the reference clip are there."""
    if not os.path.exists(CHATTERBOX):
        sys.exit(f"no Chatterbox environment {CHATTERBOX} (see this script's notes)")
    if not os.path.exists(reference):
        sys.exit(f"no reference clip {reference}" + (" (make it with --make-heart-ref)"
                                                     if os.path.normpath(reference) == os.path.normpath(HEART_REF) else ""))


def read16(path):
    """A 16-bit mono WAV at SR as floats."""
    with wave.open(path, "rb") as w:
        sr = w.getframerate()
        assert w.getsampwidth() == 2 and w.getnchannels() == 1
        data = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float64) / 32768.0
    return signal.resample(data, int(len(data) * SR / sr)) if sr != SR else data


def one_phrase(x, sr, hop=0.05, gap=0.35):
    """A take of one sentence cut after its speech if it is one phrase (no pause longer than gap inside it), else None:
    Chatterbox sometimes adds syllables after a pause (used by chatterbox_say.py)."""
    n = int(hop * sr)
    rms = np.array([np.sqrt(np.mean(x[i:i + n] ** 2)) for i in range(0, len(x) - n, n)])
    if len(rms) == 0 or rms.max() <= 0:
        return None
    voiced = np.where(rms > 0.12 * rms.max())[0]
    if np.any(np.diff(voiced) - 1 > round(gap / hop)):  # (silent frames between voiced ones)
        return None
    return x[: min(len(x), (voiced[-1] + 3) * n)]


def speak_chatterbox(text, language, reference, path):
    """Speaks text with Chatterbox Multilingual in the voice of the reference clip (chatterbox_say.py: a clean seeded take
    per sentence, the same every run), returned at SR as floats."""
    try:
        subprocess.run([CHATTERBOX, os.path.join("Tools", "Audio", "chatterbox_say.py"), language, reference, path],
                       input=text.encode("utf-8"), check=True, stdout=subprocess.DEVNULL, env=dict(os.environ, PYTHONUTF8="1"))
    except subprocess.CalledProcessError as e:
        sys.exit(f"Chatterbox failed on a {language} line: {e}")
    return read16(path)


def sensor_lines():
    """(key, ru, en) of every voice.motion.* line in the string table."""
    with open(ROBOT_STRINGS, encoding="utf-8-sig", newline="") as f:
        return [(r[0], r[1], r[2]) for r in csv.reader(f) if r and r[0].startswith("voice.motion.")]


def announce(x):
    """A neutral machine voice: a little slower, a soft ring at a steady tone, a speaker's narrow band."""
    x = signal.resample(x, int(len(x) / 0.94))
    t = np.arange(len(x)) / SR
    x = 0.75 * x + 0.35 * x * np.sin(2 * np.pi * 110 * t)
    d = int(0.004 * SR)
    y = x.copy()
    y[d:] += 0.25 * x[:-d]
    return bandpass(y, 260, 5200, 3)


def chime():
    """Two short tones, high then low, before the line."""
    def tone(f, dur):
        t = np.arange(int(dur * SR)) / SR
        return np.sin(2 * np.pi * f * t) * np.minimum(1, np.minimum(t / 0.005, (dur - t) / 0.03)) * 0.35
    return np.concatenate([tone(1320, 0.09), np.zeros(int(0.02 * SR)), tone(990, 0.12), np.zeros(int(0.08 * SR))])


def write_sensor_lines(out, tmp, piper=None, kokoro=None, chatterbox=None, silero=None):
    """piper: {"ru": voice, "en": voice}, kokoro: {"en": voice}, chatterbox: {"ru"/"en": reference clip} — a language named
    there is spoken by that voice, the rest by Windows."""
    piper = piper or {}
    kokoro = kokoro or {}
    chatterbox = chatterbox or {}
    silero = silero or {}
    for key, ru, en in sensor_lines():
        for lang, text in (("ru", ru), ("en", en)):
            wav = os.path.join(tmp, f"{key}.{lang}.wav")
            try:
                if lang in silero:
                    x = announce(trim(speak_silero(text, silero[lang])))
                elif lang in chatterbox:
                    x = announce(trim(speak_chatterbox(text, lang, chatterbox[lang], wav)))
                elif lang in kokoro:
                    x = announce(trim(speak_kokoro(text, kokoro[lang])))
                elif lang in piper:
                    x = announce(trim(speak_piper(text, piper[lang], wav)))
                else:
                    x = announce(trim(speak(text, wav, None if lang == "ru" else "Zira")))
            except subprocess.CalledProcessError:
                print(f"SKIPPED {key} ({lang}): no {piper.get(lang) or ('ru-RU' if lang == 'ru' else 'Zira')} text-to-speech voice")
                continue
            name = "sensor_" + key[len("voice."):].replace(".", "_") + "_" + lang
            x = np.concatenate([chime(), x / max(np.max(np.abs(x)), 1e-9), np.zeros(int(0.06 * SR))])
            write(os.path.join(out, "Robots", name + ".wav"), x)


# The house's loudspeakers when an alarm is raised (AlarmSpeakers.ClipName): the floor by its number for the player.
ALARM_FLOORS = {
    "basement": ("в подвале", "in the basement"), "1": ("на первом этаже", "on floor one"), "2": ("на втором этаже", "on floor two"),
    "3": ("на третьем этаже", "on floor three"), "4": ("на четвёртом этаже", "on floor four"), "5": ("на пятом этаже", "on floor five"),
    "6": ("на шестом этаже", "on floor six"), "7": ("на седьмом этаже", "on floor seven"), "8": ("на восьмом этаже", "on floor eight"),
    "9": ("на девятом этаже", "on floor nine"),
}


def alarm_horn(x):
    """A steel horn in a long corridor: the machine voice, harder in the middle, and the building answering twice."""
    y = np.tanh(announce(x) / max(np.max(np.abs(x)), 1e-9) * 2.2)
    y = np.concatenate([y, np.zeros(int(0.35 * SR))])
    dry = y.copy()
    for delay, gain in ((0.06, 0.22), (0.13, 0.15), (0.24, 0.08)):
        d = int(delay * SR)
        y[d:] += gain * dry[:-d]
    return bandpass(y, 320, 4200, 2)


def write_alarm_lines(out, tmp, kokoro):
    """Three rising tones and the line, for every floor in both languages."""
    def tone(f, dur):
        t = np.arange(int(dur * SR)) / SR
        return np.sin(2 * np.pi * f * t) * np.minimum(1, np.minimum(t / 0.008, (dur - t) / 0.05)) * 0.5
    tones = np.concatenate([tone(520, 0.2), tone(660, 0.2), tone(830, 0.32), np.zeros(int(0.12 * SR))])
    for floor, (ru, en) in ALARM_FLOORS.items():
        for lang, text in (("ru", f"Внимание. Обнаружен нарушитель {ru}."), ("en", f"Attention. Intruder detected {en}.")):
            wav = os.path.join(tmp, f"alarm.{floor}.{lang}.wav")
            try:
                x = trim(speak_kokoro(text, kokoro["en"]) if lang == "en" and "en" in kokoro else speak(text, wav, None if lang == "ru" else "Zira"))
            except subprocess.CalledProcessError:
                print(f"SKIPPED alarm floor {floor} ({lang}): no {'ru-RU' if lang == 'ru' else 'Zira'} text-to-speech voice")
                continue
            x = alarm_horn(x)
            write(os.path.join(out, "Alarm", f"alarm_floor_{floor}_{lang}.wav"), np.concatenate([tones, x / max(np.max(np.abs(x)), 1e-9)]))


def chief_lines():
    """(key, ru, en) of every chief.* line in the string table."""
    with open(STRINGS, encoding="utf-8-sig", newline="") as f:
        return [(r[0], r[1], r[2]) for r in csv.reader(f) if r and r[0].startswith("chief.")]


# The Bunker's AI over the car's terminal (CarTerminal, CarAiRules): its lines from the same table (car.ai.*), one calm machine
# in both languages — Russian «Microsoft Pavel», English «Microsoft Zira Desktop» lowered to him — through a small loudspeaker.
def ai_lines():
    """(key, ru, en) of every car.ai.* line in the string table."""
    with open(STRINGS, encoding="utf-8-sig", newline="") as f:
        return [(r[0], r[1], r[2]) for r in csv.reader(f) if r and r[0].startswith("car.ai.")]


def terminal_speaker(x):
    """A machine's voice from a tin loudspeaker on a long line: evened out, a faint ring and a short comb, the cone's narrow
    band; a relay lets the line in and out, and it hisses while it is open."""
    x = signal.resample(x, int(len(x) / 0.96))
    x = x / max(np.max(np.abs(x)), 1e-9)
    t = np.arange(len(x)) / SR
    y = 0.82 * x + 0.3 * x * np.sin(2 * np.pi * 58 * t)
    d = int(0.0034 * SR)
    comb = y.copy()
    comb[d:] += 0.4 * y[:-d]
    y = np.tanh(1.8 * comb) / np.tanh(1.8)
    lead, tail = int(0.16 * SR), int(0.14 * SR)
    y = np.concatenate([np.zeros(lead), y, np.zeros(tail)])
    rng = np.random.default_rng(7)
    y += rng.normal(0, 0.012, len(y))
    for at, loud in ((0, 0.5), (len(y) - int(0.03 * SR), 0.35)):   # the relay
        n = int(0.02 * SR)
        k = np.arange(n) / SR
        y[at:at + n] += loud * np.exp(-k * 320) * (np.sin(2 * np.pi * 1900 * k) + 0.6 * rng.normal(0, 1, n))
    return bandpass(y, 320, 3900, 3)


def write_ai_lines(out, tmp, piper=None):
    """piper: {"ru": voice, "en": voice} — a language named there is spoken by that voice, the rest by Windows. A language this
    computer has no voice for is left out (the game plays the English line then)."""
    piper = piper or {}
    for key, ru, en in ai_lines():
        for lang, text in (("ru", ru), ("en", en)):
            wav = os.path.join(tmp, f"{key}.{lang}.wav")
            try:
                x = trim(speak_piper(text, piper[lang], wav) if lang in piper else speak_onecore(text, "Pavel", wav) if lang == "ru" else speak(text, wav, "Zira"))
            except subprocess.CalledProcessError:
                print(f"SKIPPED {key} ({lang}): no {piper.get(lang) or ('Pavel' if lang == 'ru' else 'Zira')} text-to-speech voice")
                continue
            if lang == "en" and lang not in piper:
                x = signal.resample(x, int(len(x) * 1.1))
            write(os.path.join(out, "Voices", "ai_" + key[len("car.ai."):].replace(".", "_") + "_" + lang + ".wav"), terminal_speaker(x), 0.85)


def campfire(x):
    """A man standing in a big brick hall: a slightly warm band and a soft early reflection."""
    y = x.copy()
    for delay, gain in ((0.031, 0.18), (0.057, 0.10)):
        d = int(delay * SR)
        y[d:] += gain * x[:-d]
    return bandpass(y, 90, 7500, 2)


def speak(text, path, voice=None):
    env = dict(os.environ, VOICE_OUT=path, VOICE_TEXT=text)
    env.pop("VOICE_NAME", None)
    if voice:
        env["VOICE_NAME"] = voice
    subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", SPEAK], check=True, env=env)
    with wave.open(path, "rb") as w:
        assert w.getframerate() == SR and w.getsampwidth() == 2 and w.getnchannels() == 1
        data = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float64) / 32768.0
    return data


def trim(x, threshold=0.01):
    idx = np.where(np.abs(x) > threshold)[0]
    return x if len(idx) == 0 else x[max(0, idx[0] - 200): idx[-1] + 2000]


def bandpass(x, lo, hi, order=3):
    b, a = signal.butter(order, [lo / (SR / 2), hi / (SR / 2)], "band")
    return signal.lfilter(b, a, x)


def chirp(f0, f1, dur):
    t = np.arange(int(dur * SR)) / SR
    f = np.linspace(f0, f1, len(t))
    x = np.sign(np.sin(2 * np.pi * np.cumsum(f) / SR)) * 0.25
    return x * np.minimum(1, np.minimum(t / 0.004, (dur - t) / 0.01))


def robotize(x):
    # Lower and slower: play 10% slower.
    x = signal.resample(x, int(len(x) / 0.9))
    t = np.arange(len(x)) / SR
    # Ring modulation with a low tone + the dry voice: the classic robot timbre, still intelligible.
    x = 0.55 * x + 0.75 * x * np.sin(2 * np.pi * 70 * t)
    # Metallic comb (a short resonant delay).
    d = int(0.006 * SR)
    y = x.copy()
    for i in range(d, len(y)):
        y[i] += 0.45 * y[i - d]
    # Radio band and a little bit crushing.
    y = bandpass(y, 280, 3600)
    y = np.round(y / np.max(np.abs(y)) * 48) / 48
    y = bandpass(y, 250, 4200, 2)
    return y


def roomify(x):
    """A frightened person in a concrete room: a touch higher and quicker, a narrow-ish band, two short echoes."""
    x = signal.resample(x, int(len(x) / 1.04))
    y = x.copy()
    for delay, gain in ((0.023, 0.28), (0.041, 0.16)):
        d = int(delay * SR)
        y[d:] += gain * x[:-d]
    return bandpass(y, 140, 6500, 2)


def write(path, x, peak=0.9):
    x = x / max(np.max(np.abs(x)), 1e-9) * peak
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print("wrote", path, f"{len(data) / SR:.2f}s")


def write_chief_lines(out, tmp, prefix="chief."):
    """The camp chief's lines whose key starts with prefix, in both languages."""
    for key, ru, en in chief_lines():
        if not key.startswith(prefix):
            continue
        for lang, text in (("ru", ru), ("en", en)):
            wav = os.path.join(tmp, f"{key}.{lang}.wav")
            x = trim(speak_onecore(text, "Pavel", wav) if lang == "ru" else speak(text, wav, "Zira"))
            if lang == "en":
                x = signal.resample(x, int(len(x) * 1.16))  # (a woman's voice played lower and slower: an older man)
            name = "chief_" + key[len("chief."):].replace(".", "_") + "_" + lang
            write(os.path.join(out, "Voices", name + ".wav"), np.concatenate([campfire(x), np.zeros(int(0.08 * SR))]), 0.85)


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    piper, kokoro, chatterbox, silero = {}, {}, {}, {}
    for a in sys.argv[1:]:
        if not a.startswith("--") or a.startswith("--chief=") or a in ("--sensor", "--alarm", "--ai", "--make-heart-ref"):
            continue
        engine, _, rest = a[2:].partition("-")
        key, _, voice = rest.partition("=")
        if not voice or (engine, key) not in (("piper", "ru"), ("piper", "en"), ("kokoro", "en"), ("chatterbox", "ru"), ("chatterbox", "en"), ("silero", "ru")):
            sys.exit(f"unknown option {a}\n{__doc__}")
        {"piper": piper, "kokoro": kokoro, "chatterbox": chatterbox, "silero": silero}[engine][key] = voice
    if "--make-heart-ref" in sys.argv:  # (the reference for af_heart's voice in other languages: her, reading English, unfiltered)
        write(HEART_REF, trim(speak_kokoro(HEART_REF_TEXT, "af_heart")))
        return
    if len(args) > 1:
        sys.exit(f"one output folder at most, got {args}\n{__doc__}")
    for voice in piper.values():
        piper_model(voice)  # (every voice asked for is there before anything is written)
    for reference in chatterbox.values():
        chatterbox_ready(reference)
    for speaker in silero.values():
        silero_ready(speaker)
    out = args[0] if args else os.path.join("Assets", "_Game", "Art", "Audio")
    with tempfile.TemporaryDirectory() as tmp:
        if "--alarm" in sys.argv:  # only the alarm's announcements
            write_alarm_lines(out, tmp, kokoro)
            return
        chief = [a.split("=", 1)[1] for a in sys.argv if a.startswith("--chief=")]
        if chief:  # only the chief's lines whose key starts so
            write_chief_lines(out, tmp, chief[0])
            return
        if "--ai" in sys.argv:  # only the AI's lines over the car's terminal
            write_ai_lines(out, tmp, piper)
            return
        write_sensor_lines(out, tmp, piper, kokoro, chatterbox, silero)
        if "--sensor" in sys.argv:  # only the motion sensor's lines
            return
        write_alarm_lines(out, tmp, kokoro)
        for name, text in LINES.items():
            voice = robotize(trim(speak(text, os.path.join(tmp, name + ".wav"))))
            # Radio chirp in front (up for alarms, down for "lost"), then the line.
            up = name not in ("voice_lost", "voice_eliminated")
            pre = np.concatenate([chirp(900, 1500, 0.07) if up else chirp(1500, 900, 0.07), np.zeros(int(0.05 * SR))])
            x = np.concatenate([pre * 0.6, voice / max(np.max(np.abs(voice)), 1e-9), np.zeros(int(0.05 * SR))])
            write(os.path.join(out, "Robots", name + ".wav"), x)
        for name, text in HOSTAGE.items():
            voice = roomify(trim(speak(text, os.path.join(tmp, name + ".wav"))))
            write(os.path.join(out, "Voices", name + ".wav"), np.concatenate([voice, np.zeros(int(0.08 * SR))]), 0.85)
        write_chief_lines(out, tmp)
        write_ai_lines(out, tmp, piper)


if __name__ == "__main__":
    main()
