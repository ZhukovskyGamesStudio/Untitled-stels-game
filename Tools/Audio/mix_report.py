"""The mix in game situations, heard as the player hears it: the real clips, at the volumes the game plays them
(group mix from Data/Config/Audio.asset × the call's own volume × the linear fade with distance, AudioRules.Heard),
put together the way a moment of play puts them, and measured — which sound stands out, which one is lost.

    python Tools/Audio/mix_report.py            # → Logs/sound_mix.txt (+ Logs/sound_mix/<situation>.wav to listen to)

For each situation: every sound's level in the mix (dBFS, the loudest fifth of its 50 ms windows) and, for the sounds
that matter (marked !), how far it rises over everything else in the time and frequency cells where it is loudest
(«clear by»): under 3 dB it is lost, over 25 dB it may be too loud. A sound that does not matter (no !) louder than
the loudest one that matters is flagged too. The volumes below are copied from the code and the configs: a change
there is a change here (the names say where each comes from).

The sound pass of 2026-12-18 (the play of 2026-12-17: «some unimportant sounds are too loud and pull the attention from
the important ones»).
"""
import os
import re
import wave

import numpy as np
from scipy import signal

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
AUDIO = os.path.join(ROOT, "Assets", "_Game", "Art", "Audio")
SR = 44100


def mix_config():
    """Group volumes and distances of Data/Config/Audio.asset (Mix) — the code's defaults for what it does not hold."""
    mix = {"Music": 0.35, "Ambience": 0.22, "Alarm": 0.6, "Ui": 0.5, "Footsteps": 0.6, "Robots": 0.8, "Items": 0.6,
           "Loops": 0.3, "MinDistance": 1.5, "MaxDistance": 24.0, "LoopMaxDistance": 11.0, "AlarmMaxDistance": 30.0,
           "Doors": 0.35, "ExploreMusic": 0.45, "WalkStep": 0.65, "RunStep": 1.0, "CrouchStep": 0.3, "MetalStep": 0.5,
           "WetStep": 0.5, "OwnSteps": 0.55, "ChaseMusic": 0.7}
    text = open(os.path.join(ROOT, "Assets", "_Game", "Data", "Config", "Audio.asset"), encoding="utf-8").read()
    block = text.split("  Mix:", 1)[1]
    for line in block.splitlines()[1:]:
        m = re.match(r"^    (\w+): ([-\d.]+)$", line)
        if not m:
            if not line.startswith("    "):
                break
            continue
        mix[m.group(1)] = float(m.group(2))
    return mix


def rules():
    """Constants of AudioRules the director plays with."""
    text = open(os.path.join(ROOT, "Assets", "_Game", "Scripts", "Core", "Audio", "AudioRules.cs"), encoding="utf-8").read()
    out = {}
    for name in ("StingerVolume", "NoticeVolume", "LostVolume", "HackedVolume", "CameraBeepVolume"):
        m = re.search(name + r" = ([\d.]+)f;", text)
        out[name] = float(m.group(1))
    return out


def load(name):
    with wave.open(os.path.join(AUDIO, name + ".wav")) as w:
        x = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float64) / 32767
        if w.getnchannels() == 2:
            x = x.reshape(-1, 2).mean(1)
    return x


def fade(distance, mix, far="MaxDistance"):
    """AudioRules.Heard: full to MinDistance, linear to nothing at the far distance."""
    lo, hi = mix["MinDistance"], mix[far]
    return 1.0 - min(1.0, max(0.0, (distance - lo) / (hi - lo)))


def level(x):
    n = int(0.05 * SR)
    if len(x) < n:
        return 20 * np.log10(np.sqrt(np.mean(x ** 2)) + 1e-9)
    e = np.sqrt(np.convolve(x ** 2, np.ones(n) / n, "valid"))
    e = np.sort(e[e > e.max() * 0.05])[::-1]           # (only while it sounds: a short clip is not averaged with silence)
    return 20 * np.log10(e[:max(1, len(e) // 5)].mean() + 1e-9)


def place(x, at, every, total):
    """The clip at `at` s, again every `every` s (0: once), cut to the situation's length."""
    out = np.zeros(int(total * SR))
    t = at
    while t < total:
        i = int(t * SR)
        m = min(len(x), len(out) - i)
        out[i:i + m] += x[:m]
        if not every:
            break
        t += every
    return out


def clear_by(target, rest):
    """How many dB the target rises over the rest in its own loudest time-frequency cells: of the frames where it
    sounds, its top fifth of cells — where the ear would pick it out."""
    f, t, a = signal.stft(target, SR, nperseg=1024)
    _, _, b = signal.stft(rest, SR, nperseg=1024)
    ea, eb = np.abs(a) ** 2, np.abs(b) ** 2
    frames = ea.sum(0) > ea.sum(0).max() * 0.03
    ea, eb = ea[:, frames], eb[:, frames]
    cells = ea > np.quantile(ea, 0.8)
    return 10 * np.log10((ea[cells].sum() + 1e-12) / (eb[cells].sum() + 1e-12))


def situations(mix, r):
    """(name, length s, [(label, clip, volume, at, every, matters)]). The volume is what the game passes × its group."""
    R, I, F, U = mix["Robots"], mix["Items"], mix["Footsteps"], mix["Ui"]
    d = lambda m: fade(m, mix)
    music = mix["Music"] * mix["ExploreMusic"]
    own_walk = F * mix["WalkStep"] * mix["OwnSteps"]
    own_run = F * mix["RunStep"] * mix["OwnSteps"]
    return [
        ("sneaking past a guard", 8.0, [
            ("explore music", "Music/music_explore", music, 0, 0, False),
            ("office hum (loop, 4 m)", "Environment/office_hum", mix["Ambience"] * fade(4, mix, "LoopMaxDistance"), 0, 0, False),
            ("own steps, walking", "Player/step_concrete_0", own_walk, 0.2, 0.55, False),
            ("guard steps, 6 m", "Robots/guard_step_0", R * 0.7 * d(6), 0.1, 0.45, True),
            ("sweeper wheels (loop, 4 m)", "Robots/robot_wheels", mix["Loops"] * fade(4, mix, "LoopMaxDistance"), 0, 2.0, False),
            ("camera notices, 8 m", "Robots/notice_camera", R * r["NoticeVolume"] * d(8), 3.0, 0, True),
            ("camera beeps, 8 m", "Robots/camera_beep", R * r["CameraBeepVolume"] * d(8), 3.6, 0.5, True),
        ]),
        ("spotted by a guard", 6.0, [
            ("explore music", "Music/music_explore", music, 0, 0, False),
            ("guard: «intruder detected», 7 m", "Robots/voice_spotted", R * 1.0 * d(7), 1.0, 0, True),
            ("guard steps, 7 m", "Robots/guard_step_1", R * 0.7 * d(7), 0.3, 0.45, True),
            ("own steps, running", "Player/step_tile_0", own_run, 0.1, 0.33, False),
            ("door opening, 2 m", "Environment/door_open", I * mix["Doors"] * d(2), 2.2, 0, False),
            ("teammate picks up loot (2D)", "Items/pickup", I * 0.6, 3.5, 0, False),
        ]),
        ("alarm and a chase", 8.0, [
            ("chase music", "Music/music_chase", mix["Music"] * mix["ChaseMusic"], 0, 0, False),
            ("alarm announced, 10 m", "Alarm/alarm_floor_2_en", mix["Alarm"] * fade(10, mix, "AlarmMaxDistance"), 0, 0, False),
            ("own steps, running", "Player/step_concrete_1", own_run, 0.1, 0.33, False),
            ("heavy robot steps, 5 m", "Robots/heavy_step_0", R * 0.75 * d(5), 0.2, 0.4, True),
            ("motion sensor: «motion detected», 8 m", "Robots/sensor_motion_scan_en", R * 1.0 * d(8), 2.0, 0, True),
            ("teammate's ping (2D)", "UI/ping", U * 1.0, 5.0, 0, True),
        ]),
        ("searching a crate", 6.0, [
            ("explore music", "Music/music_explore", music, 0, 0, False),
            ("crate search, 1 m", "Items/crate_search", I * 0.8, 0.2, 0, False),
            ("listener steps, 5 m", "Robots/light_step_0", R * 0.42 * d(5), 0.5, 0.6, True),
            ("lidar post notices, 7 m", "Robots/notice_lidar", R * r["NoticeVolume"] * d(7), 2.5, 0, True),
            ("banner (2D)", "UI/banner", U * 0.5, 4.0, 0, False),
            ("device «lost», 7 m", "Robots/robot_lost", R * r["LostVolume"] * d(7), 5.0, 0, False),
            ("«!» of a device, 9 m (no siren yet)", "Robots/robot_alert", R * r["StingerVolume"] * d(9), 5.5, 0, True),
        ]),
        ("a quiet house", 6.0, [
            ("explore music", "Music/music_explore", music, 0, 0, False),
            ("office hum (loop, 2 m)", "Environment/office_hum", mix["Ambience"] * fade(2, mix, "LoopMaxDistance"), 0, 0, False),
            ("spider chitters, 6 m", "Robots/notice_spider", R * r["NoticeVolume"] * d(6), 1.0, 0, True),
            ("pressure plate clacks, 3 m", "Robots/notice_plate", R * r["NoticeVolume"] * d(3), 3.0, 0, True),
            ("motion sensor rattles, 6 m", "Robots/motion_beep", R * r["CameraBeepVolume"] * d(6), 4.0, 0.4, True),
        ]),
    ]


def main():
    mix, r = mix_config(), rules()
    os.makedirs(os.path.join(ROOT, "Logs", "sound_mix"), exist_ok=True)
    lines = ["The mix in game situations (Tools/Audio/mix_report.py): level in the mix, dBFS; ! = matters, "
             "clear = how far it rises over the rest where it is loudest; over noise = over only what does not matter "
             "(music, hums, own steps, news). LOST under noise is a level to fix; lost only among what matters is a "
             "moment where several warnings come at once.", ""]
    for name, total, parts in situations(mix, r):
        tracks = []
        for label, clip, vol, at, every, matters in parts:
            x = place(load(clip), at, every, total) * vol
            tracks.append((label, x, matters))
        whole = sum(x for _, x, _ in tracks)
        noise = sum((x for _, x, m in tracks if not m), np.zeros_like(whole))
        lines.append(f"== {name} (peak {20 * np.log10(np.abs(whole).max() + 1e-9):+.1f} dBFS)")
        loudest_matter = max((level(x) for _, x, m in tracks if m), default=-99)
        for label, x, matters in tracks:
            lv = level(x)
            note = ""
            if matters:
                c, n = clear_by(x, whole - x), clear_by(x, noise)
                note = f"clear {c:+5.1f} dB, over noise {n:+5.1f} dB" + ("  LOST under noise" if n < 3 else "  (among the others)" if c < 3 else "")
            elif lv > loudest_matter:
                note = "STANDS OUT over what matters"
            lines.append(f"  {'!' if matters else ' '} {label:<40} {lv:6.1f}  {note}")
        lines.append("")
        out = whole / max(1.0, np.abs(whole).max())
        with wave.open(os.path.join(ROOT, "Logs", "sound_mix", name.replace(" ", "_") + ".wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes((out * 32767).astype(np.int16).tobytes())
    path = os.path.join(ROOT, "Logs", "sound_mix.txt")
    open(path, "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
