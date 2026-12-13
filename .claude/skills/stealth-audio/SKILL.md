---
name: stealth-audio
description: "USG audio: where the sounds come from (CC0 recordings, recorded.py, generate_sounds.py), AudioDirector and the Sfx facade, robot sound (motors, voice, footsteps on foot contact, muffling through floors), sounds of working with hands, furniture and terminals, footsteps on surfaces, the ladder, human sounds (gas, hostage, jumps), voice chat (StealthVoice.dll, VoiceCapture/VoicePlayback/VoiceHub, radio). Use before changing sounds, music or voice."
---

# stealth-audio

Details of the subsystem, moved out of CLAUDE.md. General code rules are in the `stealth-code` skill, verification is in `stealth-verify`.

## Where the sounds come from

Sounds come from CC0 recordings, realistically: `python -I Tools/Audio/cc0_sources.py` (download the OpenGameArt sets into `Tools/Audio/cache`),
`Tools/Audio/decode_cc0.py` (in Blender: its `aud` reads ogg/mp3/flac), `python Tools/Audio/import_cc0_sounds.py` (clip recipes are in `recorded.py`,
the motor and the car horn; the list is in `Art/Audio/CREDITS.md`; `--recorded` runs only the recipes); the rest (music, interface, part of the robots) comes from
`python Tools/Audio/generate_sounds.py` (deterministic, seeded; it does not write the names from `recorded.REPLACED`), to listen to everything use `python Tools/Audio/sound_board.py`,
the robot voice is `python Tools/Audio/generate_voices.py` (Windows, ru-RU voice). Sets that are not CC0 (`cc0_sources.LICENCES`, currently a real raccoon, CC-BY) are credited in CREDITS.md with the author and the licence. To download only the sets you need, use `cc0_sources.py <set> …`; to cut only your own recipes, use `import_cc0_sounds.py --only Mule/` (CREDITS.md is merged, the other sets are not needed). Linus's sounds are in `stealth-robots`.

## Robot sound

**Robot sound**: every kind has its own motor (`ActorsBuilder.MotorFor`) and voice pitch (`AudioRules.VoicePitch`); the guard's lines ("Intruder detected", "Pursuing"…) come from `AudioRules.Voice(kind, was, became)`: the salesman (`Salesman`) has none at all (`AudioTests.TheSalesmanNeverCallsOutAnIntruder`); the footsteps of walkers play on
foot contact (`ProceduralLegs.FootDown` → `AudioDirector.OnFootDown`; without legs, but on the floor, on a timer): a step has its own class by size, weight and threat — `AudioRules.StepOf` (guard; the red ones are heavy; the seismic one is a stomp with a rumble; the green and small ones are light; the spider is a claw click; the rest share `RobotStep`), loudness is `AudioRules.StepVolume` (heavier and more dangerous is louder), with four takes each from `SoundBank.GuardSteps/HeavySteps/StompSteps/LightSteps/SpiderSteps` made by `recorded.py *_step` (OpenGameArt recordings: CC-BY robot steps by Lee Barkovich, a CC0 mech stomp, metal, cast iron, clicks — `cc0_sources.py`)); everything that sounds through
floors is muffled (`AudioDirector.Muffle` → `AudioRules.FloorFactor`, `AudioMix.ThroughFloor`; `LoopSound` loops too).
There are no steps for someone sitting in the car or on the ladder. Short sounds are preloaded with the scene (`AudioBuilder`: otherwise the player did not create the FMOD sound). The volume from the settings applies at once (the crossfade weight is separate from the volume), the exploration background is quiet (`AudioMix.ExploreMusic`),
doors use `AudioMix.Doors`.

**Camp sound**: `camp_level` (`generate_sounds.py camp_level`, `SoundBank.CampLevel`) is a warm G-major arpeggio over a low pad, played when the team enters the camp with something new on the board or when a building level rises while the team is there (`AudioRules.CampChime` by `MetaRules.NewCount`, `AudioDirector.UpdateCamp`; it works in a camp without a house too, outside `inGame`).

## Sounds of working with hands

**Sounds of working with hands** play while E is held: key taps when hacking, lockpick ticks at a lock, the screwdriver ratchet at a grille (`PlayerController.UseActions.WorkSounds`, `work_*` clips as sets, `SoundBank.Any`; recipes are in `recorded.py`); they sound only while the hold progress is growing (`PlayerController.m_WorkWas`: progress is kept when E is released and is visible on hover — that is not work); a lock taken off a door clicks on every peer (`AutoDoor`); the padlock of a door that stands open (a robot opened it) is hidden rather than hanging in the doorway (`AutoDoor.ShowLock`).
**Furniture sounds** — `Storage.Sound` (wood / steel — `StorageMath.Steel`), a chest searched, a grille removed, switches — from the replicated state on every peer; what only the server knows (the workbench, healing, coffee, the jammer) goes through `GameManager.Features.SoundServer(GameSound)` → `IGameLink.BroadcastSound`. The clips of working with hands are sets (`SoundBank.Any`).
**Work at a terminal ends with a sound** (on every peer, from the replicated state, not at the first glance): the warehouse door terminal gives "access granted" at the terminal and bolts at the door itself (`SecurityTerminal.Sound`, `terminal_granted`), the hacking terminal gives a confirmation for every spent charge (`terminal_hack_done`), a vault console gives a latch (`console_solved`), and the last of the three gives three bolts at the safe door (`vault_unlocked`, `VaultConsole`).

## Steps and the ladder

**Footsteps on surfaces** — `StepSurfaces` (concrete, tile, wood, soft — linoleum and rubber, carpet, metal, wet — sewer): a ray down; on the house floor it is the room finish (`StyleDecor.FloorMaterial`), on the ladder its construction, in ducts metal; four clips per surface, all at the same loudness; the surface does not matter to robots (`FootstepNoise`).
**The ladder sounds by the body**: a boot on a rung at the moment the climber's foot lands on it, a soft slap of the palm when the hand closes on its own (`ClimbRules.Contacts` by the body height on the ladder: a limb sounds at the moment the "hand over hand" rule puts it on the rung — up and down); two clip sets `SoundBank.LadderFoot/LadderHand` (`ladder_foot_0..3`, `ladder_hand_0..3` from `recorded.py`), loudness is `AudioMix.LadderFeet/LadderHands/LadderDown`; standing still is silent; robots hear the noise on every rung (`AudioRules.Rungs`, `NoiseSettings.LadderRadius`, the owner sends the noise from `UpdateBodyPose`).

## Human sounds

**Human sounds** — `PeopleSounds`: in gas first heavy breathing, then coughing that grows louder and more frequent (`PlayerController.GasShare`, replicated by `PlayerNet`,
clips `gas_breath`/`gas_cough_0..2`; the voice pitch is by department, `PeopleSounds.VoicePitch`); the hostage calls out to a player who came up on their own and sees the cage (with the body's eyes, not through a terminal camera) (lines `Voices/hostage_*` from

**The camp chief speaks aloud** (`CampChief`, no text on the screen): the lines `Voices/chief_<line>_<ru|en>.wav` are made by `Tools/Audio/generate_voices.py` from the `chief.*` lines in `hud.csv` — Russian in the male OneCore voice "Microsoft Pavel" (WinRT `Windows.Media.SpeechSynthesis` through Windows PowerShell), English in "Microsoft Zira Desktop" (System.Speech), slowed and lowered by 16 %; with a light hall echo. The builder puts all `chief_*` into `SoundBank.ChiefVoice`, and `Sfx.At` plays them at his mouth (the Items group). If you change a phrase in `hud.csv`, rerun the script (it writes the robots and the hostage the same, byte for byte).
`generate_voices.py`); jumps and landings are `AirState` (climbing onto furniture and trembling at an edge are not a jump).

## Voice chat

- Voice chat is done, with its own stack ([Docs/VoiceChat.md](Docs/VoiceChat.md), which also has the research and the roadmap, including buying Dissonance):
  the plugin `Plugins/x86_64/StealthVoice.dll` (Opus + RNNoise from Xiph, `Tools/Voice/build_native.sh`), the pure rules `Scripts/Audio/Voice/*`
  (`VoiceGate`, `VoiceGain`, `VoiceJitter`, `VoiceAcoustics`, `VoiceNoise`, `VoicePacket`), the microphone is `VoiceCapture` on the AudioDirector prefab,
  voice in the world is `VoicePlayback` (a child `Voice` of the player prefab: a flat clip × the voice in `OnAudioFilterRead`, then Low-pass/Echo/Reverb),
  the route is `VoiceHub` (the server makes the noise `NoiseSystem.EmitServer` from the raw level and forwards it), the network is `Net/VoiceNet` (named messages, Unreliable);
  the settings are `Data/Config/Audio` → `Voice`, the player's choice is `VoicePrefs` (the second column of the settings page), the button is `GameAction.PushToTalk` (CapsLock).
- Voice behind walls (`VoiceAcoustics.Blocked`): counted in walls — behind one wall the cutoff is `VoiceSettings.WallCutoff` (3 kHz, words
  are intelligible) and the volume is `WallVolume` (0.6), each next wall halves the cutoff and multiplies the volume again, down to a mumble (`BlockedCutoff`/`BlockedVolume`);
  a closed door counts for about half a wall; furniture does not muffle voice (`Perception.SoundTransmission(..., furniture: false)`). A single wall would give ~950 Hz,
  and a partner in the next room would be lost. The path of sound through openings is not done (a straight line).
- The relay (`LureRelay`) plays the players' real words: while there is a relay in the house (`VoiceHub.RememberServer`), the server
  keeps the last seconds of each player's speech in memory (`VoiceMemory`, frames as they arrived; cleared at the start of a house), on a call it takes 0.8–2.5 s
  of speech of the player farther than `GameManager.LureNear` (the ping is in his name), sends it to everyone in one reliable message `stealth.voice.lure`
  (`VoicePacket.WriteLure`), and every peer plays it in the relay's `VoicePlayback` (no owner, + high-pass and distortion — a "speaker").
  If nobody spoke, the synthetic `LureCall` plays. The numbers are `RelayProfile` (SnippetMin/Max, RememberSeconds, ForgetAfter).
