"""
Robot voice lines for USG (untitled stels game) (Windows only).

    python Tools/Audio/generate_voices.py [Assets/_Game/Art/Audio]

Speaks each line with the Russian Windows text-to-speech voice (System.Speech, «Microsoft Irina Desktop»; any ru-RU voice
works), then makes it sound like a security robot: lower and slower, ring modulation, a narrow radio band, a metallic comb,
a little bit crushing and a radio chirp in front. Writes 16-bit mono WAV files into <out>/Robots/voice_<name>.wav. The hostage's lines go to <out>/Voices/hostage_*.wav,
the camp chief's (every chief.* line of hud.csv, Russian and English) to <out>/Voices/chief_<line>_<ru|en>.wav.
The text-to-speech output is stable for the same voice, so re-running gives the same files.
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
    subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", SPEAK_ONECORE], check=True, env=env)
    with wave.open(path, "rb") as w:
        sr, width, ch = w.getframerate(), w.getsampwidth(), w.getnchannels()
        raw = w.readframes(w.getnframes())
    data = np.frombuffer(raw, dtype=np.int16 if width == 2 else np.int32).astype(np.float64)
    data = data.reshape(-1, ch).mean(axis=1) / (32768.0 if width == 2 else 2147483648.0)
    return signal.resample(data, int(len(data) * SR / sr)) if sr != SR else data


def chief_lines():
    """(key, ru, en) of every chief.* line in the string table."""
    with open(STRINGS, encoding="utf-8-sig", newline="") as f:
        return [(r[0], r[1], r[2]) for r in csv.reader(f) if r and r[0].startswith("chief.")]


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


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "_Game", "Art", "Audio")
    with tempfile.TemporaryDirectory() as tmp:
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
        for key, ru, en in chief_lines():
            for lang, text in (("ru", ru), ("en", en)):
                wav = os.path.join(tmp, f"{key}.{lang}.wav")
                x = trim(speak_onecore(text, "Pavel", wav) if lang == "ru" else speak(text, wav, "Zira"))
                if lang == "en":
                    x = signal.resample(x, int(len(x) * 1.16))  # (a woman's voice played lower and slower: an older man)
                name = "chief_" + key[len("chief."):].replace(".", "_") + "_" + lang
                write(os.path.join(out, "Voices", name + ".wav"), np.concatenate([campfire(x), np.zeros(int(0.08 * SR))]), 0.85)


if __name__ == "__main__":
    main()
