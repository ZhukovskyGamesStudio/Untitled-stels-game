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

**The alarm is one siren, robots speak one at a time** (play of 2026-12-15: «a loud cacophony»). `AudioDirector.UpdateAlarmSound`: of what raised the alarm and the speakers of its floor only the loudest where the player stands sounds; it passes to another that is `AudioMix.SirenTakesOver` times louder by a `SirenCrossfade` between two sources in step in their loop (`AudioRules.SirenPasses`), and drops to `AlarmUnderSpeech` of its volume under a line (`SirenUnder`). The noise the robots hear from every speaker is separate and unchanged. Lines of all robots share `VoiceTurns` (Core, per peer, by loudness at this player's ears): one at a time; a second goes over it only when `LineLouder` times louder or of a higher `LineWeight` (a warning over a report, either over the nurse's murmurs); a phrase is not repeated by another within `LineRepeatGap`; a line waits `LineWait` at most, then it is dropped; a warning that has to wait is a «!» stinger at once. A hacked detector falls silent mid-word and frees its turn. A device's line (the motion sensor's) goes through `Sfx.Line`: always said, its own earlier line cut, the robots wait. Stingers of several detectors within half a second are one; while the siren sounds only the camera or sensor the player hears best beeps. World one-shots share `AudioDirector.Voices` (16 sources; every robot's step in the house takes one): with none free the quietest to the player gives way, never a spoken line (`AudioRules.PickVoice`) — a line that goes out on them passes `line: true` to `PlayAt`.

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
  **Heard backwards** (the nurse's sedative, `PlayerController.HearsBackwards` of the local player): `VoicePlayback` feeds
  the decoded voice of every other player into `VoiceReverser` (Core, pure) instead of the ring; a phrase is closed when the
  speaker pauses `Voice.BackwardsPause` (0.3 s) or has gone on `BackwardsPhrase` (2.5 s; 5 s is the buffer), and is then
  played from its end while the next one is collected — the listener hears everything, a phrase late. The robots' voice
  lines are heard backwards too (`AudioDirector.UpdateVoice` → `PlayAt(…, backwards)`: negative pitch from the clip's last
  sample; the voice clips are decompressed on load, which a reversed source needs).
  **The haunted ears** (another of the sedative's after-effects; rules `HauntRules`, playing `AudioDirector.UpdateHaunt`, numbers
  `Player → Ailments → Haunt*`): clips `Haunt/haunt_*` from `recorded.py` — a child's voice, giggles and laughs (CC0 OpenGameArt
  sets `children`, `giggling`, `laughter`: raised in pitch, put in a far soft room), a breath (`ghostbreath`), the murmur loop
  (`crowd`, dulled to 900 Hz), the ringing hiss loop (synthesized), and five whispered lines per language: spoken by the CC0
  Piper voices (`Tools/Audio/haunt_voices.py` → `cache/haunt_tts`, decoded like a download) and turned to breath by
  `recorded.whisperize` (the spectral envelope kept, the voicing replaced by noise). Make them: `haunt_voices.py`, `decode_cc0.py`
  in Blender, `import_cc0_sounds.py --only Haunt/`. The muffle is the `AudioLowPassFilter` on the player's head (beside the
  listener); the three haunt sources on the `AudioDirector` prefab bypass it. Decoding is paced by
  a count of what straight playback would still hold (`m_Paced`), not by the ring, so the jitter buffer works as usual.
  The lure relay's faked voice (no owner) is turned too, or it would give itself away.

## A robot's own voice lines (2026-12-15)

A robot whose sound set has `Lines` (`RobotLineSet`) speaks them instead of the guard's lines: `RobotLineRules.Line(was, now)` (Spotted, Chase, Lost, Downed, plus Dragging / Bedded when a body is taken up or let go, Foe when it goes after a servant robot; silent while hacked), and now and then a line of what she keeps doing (`RobotLineRules.Aside`): a murmur on a quiet round every `MurmurMin`–`MurmurMax` s (`Rounds`), a taunt through a chase (`Chase`) and a threat through a fight with a servant (`Foe`) every `TauntMin`–`TauntMax` s (6–12; the user asked for it on 2026-12-15), the wait counted from the end of her last line, never the same take twice in a row (`Pick`). `AudioDirector.UpdateLines`; the Backwards debuff reverses them too. The nurse's 44 takes are English only for now: `python Tools/Audio/nurse_voices.py` (Kokoro-82M af_bella, Apache-2.0: the user preferred it to Chatterbox on 2026-12-15; her timing is `say` — slow, each piece spoken alone, a longer hold after every "...", the line's end 4 % lower; brisker against robots; then an android treatment with a bit of machine in it, `robotic`/`ROBOTIC`) → `Art/Audio/Robots/Nurse/nurse_<line>_<n>.wav`; `DangerBuilder.NurseLines` fills `RobotNurseLines.asset` (a line empty or holding the first takes on disk gets them all — new takes join; a line tuned by hand stays). Tests — `RobotLineRulesTests`. **A robot's line comes from its mouth**: a robot made of parts has a `Mouth` child (`RobotMouth`, `AudioBuilder.AddRobotMouth`, `RobotController.Mouth`) — its own 3D source kept at the robot's head, the volume a real inverse-distance fade (`Data/Config/Audio → RobotVoice`, `RobotVoiceSettings.Gain`) and the house acting on it as on a player's voice: walls and slabs dull and quieten it, the room rings (`PlaceAcoustics`, shared with `VoicePlayback`); silent when hacked. The user, 2026-12-15: the shared one-shots' flat linear fade (1.5–24 m, ~60 % at 10 m) gave «no clear indication of distance and direction». A robot without a mouth (the guards) still plays its lines on the shared one-shots, moved with it while they play (`AudioDirector.FollowVoice`). **Her body sounds are her own, mechanical only** (`python Tools/Audio/nurse_sounds.py`, synthesised; the user, 2026-12-15: no hum at all — the generic motor, then a quiet hub-motor hum and a high cartoonish windup were all turned down): `motor_nurse` is her rolling (the rubber wheel, the axle's tick once a turn, gear ticks, loose parts knocking), heard **only while she moves** — `RobotSoundSet.MotorFullSpeed` > 0 makes `LoopSound.ByMotion` measure the robot's ground speed on every peer and set volume and pitch by `AudioRules.MovingLoop` (silent standing, full at `DangerBuilder.NurseRollFull` 3.2 m/s; `MovingLoopTests`); `nurse_windup` is her arm drawn back (a joint unlocking, the gearbox ratcheting, the arm locking) and `nurse_strike` the thrust (a ratchet burst, the joint clanking to its stop). `DangerBuilder.NurseSounds` puts them into `RobotNurseSounds.asset`; a sound set's `Windup`/`Strike` play only for the robot's own attack (`RobotTelegraph.OwnSounds`: her hammer at a robot keeps the common sounds).
