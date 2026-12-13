# Voice chat

Player voices sound in the world: from the speaker's mouth, quieter with distance, muffled behind walls and floors, with the room's echo,
and robots hear them — the same way they hear footsteps.

## How others do it (research, November 2026)

| Game / solution | What is inside | Pros | Cons |
| --- | --- | --- | --- |
| Lethal Company | Dissonance (Unity), proximity voice, the walkie-talkie is a separate item with a "compressed" sound | proven by millions of players | paid, closed |
| Dissonance (Asset Store, ~$100–110, NGO integration is free) | Opus with FEC, WebRTC preprocessing (noise suppression, AGC, VAD), RNNoise background removal, echo cancellation (AEC/AECM), ducking while you speak | everything is ready, support | money, less control |
| Steam Voice (`SteamUser.GetVoice`) | Steam compression and noise suppression; transport and 3D are our own | free | Steam only (not UDP), noise suppression cannot be tuned |
| Vivox / ODIN / Discord Social SDK | cloud services, positional channels | no server needed | external service, latency, accounts |
| Discord | Krisp (neural noise suppression), Opus | the quality reference | closed; the nearest open ones are RNNoise, DeepFilterNet |

Sources: Lethal Company discussions on Steam and the Thunderstore wiki, Dissonance documentation (readthedocs: Voice Settings,
Acoustic Echo Cancellation), Steamworks Voice, Steam Audio, xiph/rnnoise, DeepFilterNet (arXiv 2305.08227), UniVoice.

## Decision: our own stack (for now)

```
Microphone (UnityEngine.Microphone, 10 ms blocks) → resampling to 48 kHz (VoiceResampler)
 → RNNoise (VoiceDenoiser: noise suppression + speech probability)
 → gate (VoiceGate: by voice with a close delay / by button / off)
 → AGC + soft limiter (VoiceGain: a quiet voice is pulled up, but a whisper stays quieter than a shout)
 → Opus 20 ms, VoIP, 32 kbit/s, in-band FEC (VoiceEncoder)
 → VoicePacket [version, number, raw level, Opus] → VoiceHub.SendLocal
 → network: VoiceNet — NGO named messages, Unreliable (Steam and UDP), client → server → the others
 → server: noise for robots (NoiseSystem.EmitServer, radius — VoiceNoise.Radius from the raw level, once per 0.25 s)
 → at the listener: VoiceJitter (order, a cushion of 60 ms or more on a bad network — VoiceCushion, FEC/loss concealment, catch-up) → VoiceDecoder
 → VoiceRing → audio stream: flat clip × voice (Unity pans it in 3D) → Low-pass → Echo → Reverb (VoicePlayback)
```

- **Plugin** `Assets/_Game/Plugins/x86_64/StealthVoice.dll` — Opus 1.5.2 and RNNoise 0.2 from Xiph (BSD), built by
  `Tools/Voice/build_native.sh` (CMake + MSVC, static CRT, sha256 check), licenses — `Tools/Voice/LICENSES.md`.
  Without the plugin (another platform) voice is off and the game works as before (`VoiceNative.Available`).
- **Jitter buffer**: only what the audio stream will play before the next frame is decoded, the rest of the cushion waits in
  `VoiceJitter`; a frame that has not arrived is counted lost (FEC/concealment) only when the sound is about to run out — before this,
  a packet late by milliseconds was concealed and then dropped, and ordinary network jitter turned into constant small
  gaps (a "lagging" voice). Late packets grow the cushion (`VoiceCushion`: +1 frame for each, up to `JitterGrow`, −1 after
  `JitterCalm` seconds without late packets; it takes effect from the start of the next phrase).
- **Sound physics** (`VoiceAcoustics`, once per 0.1 s): distance is one smooth curve with no kinks: full volume at the mouth, then
  ≈ (`MinDistance` / d) ^ `Rolloff` (0.55 — audible far away), from `FadeFrom` (45 %) a soft S down to zero at `MaxDistance` (120 m; `MinDistance` 3 m — the whole curve is twice as wide as before);
  volume and muffling do not jump but drift over ~`Smoothing` (0.12 s) when a wall comes between you; walls, doors,
  floors — the same `Perception.SoundTransmission` as for robots (volume and high-frequency cut); the speaker's room is its
  type (`VoiceSpace`: soft, normal, tile, hall, metal, tunnel) and size (area × height) → reverb time and levels;
  in the sewer and basement there is also a reflected echo; outdoors it is dry.
- **Robots** hear a voice as a footstep of the same loudness: a whisper is 2 m, speech is 8 m, a shout is 20 m (`VoiceSettings`), through walls by the
  usual hearing rules; they do not hear players who are down or invisible. The player sees their own voice on the noise icon in the HUD.
  **Devices with a microphone** (`DeviceProfile.Hearing`: camera 0.8, turret 0.6, motion sensor 0.5; lidar, plate, vacuum,
  spider, laser — deaf) hear only voices (`NoiseSystem.OnVoice`, not footsteps): each heard noise frame adds
  suspicion `NoiseSuspicion` × loudness — a conversation near a camera raises the alarm.
- **Player settings** (pause → Settings, second column, `VoicePrefs`): mode (by voice / by button `CapsLock` — action
  `PushToTalk`, rebindable / off), device, sensitivity with a live level indicator (green — you are heard),
  noise suppression, voice volume.
- **Numbers** — `Data/Config/Audio` → `Voice` (`VoiceSettings`): bitrate, gate, AGC, buffer, distances, walls, reverb, noise for robots.
- Tests — `VoiceTests` (packets, gate, AGC, buffer, ring, resampler, acoustics, Opus and RNNoise through the plugin).

## Roadmap

1. **Done:** the stack above.
2. **Check in the game with two players** (Steam and UDP): latency, intelligibility, volume behind walls, room reverb.
3. **A "who is speaking" indicator** over an ally / in the HUD (`VoicePlayback.Level`, `VoiceHub.SilentFor`).
4. **Echo cancellation** for players without headphones (WebRTC AEC3 in the same plugin) — for now headphones are assumed.
5. **Walkie-talkie** (item): voice to the whole team through a "compressed" filter and clicks, as in Lethal Company; robots hear the radio too.
6. **Downed players** talk only with downed players (like the dead in Lethal Company) — to be decided by game design.
7. **Steam Audio** for exact occlusion and reverb from geometry (instead of room types) — if our model is not enough.
8. **Consider buying Dissonance** (~$100–110 + free NGO integration): if our own stack runs into echo cancellation,
   mobile platforms, ducking while you speak or support. `VoiceHub`/`VoicePlayback` are separated from the transport and
   the codec — they can be replaced without touching the noise for robots and the acoustics.
9. Noise suppression stronger than RNNoise (DeepFilterNet) — if players complain about noise; it is heavier (≈0.2 RTF per core).
