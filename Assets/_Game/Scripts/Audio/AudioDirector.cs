using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// The game's sound (prefab Audio/AudioDirector, in the scene): music with crossfades (menu, exploring, chase),
    /// ambience (office hum inside, gas wind outside), the alarm siren, a pool of 3D voices for one-shots and a 2D
    /// voice for the interface. Watches the replicated game state and voices it on every peer — footsteps and jumps of
    /// all players, robots noticing / losing someone, hacks, knockouts, the quota filling up, banners, run end.
    /// One-shots from game code go through <see cref="Sfx"/>. Volumes: Data/Config/Audio + the menu sliders.
    /// </summary>
    public class AudioDirector : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static MetaProgress Camp => Run.Camp;
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        public static AudioDirector Instance { get; private set; }

        [SerializeField] internal SoundBank Bank;
        [SerializeField] internal AudioSource MusicA, MusicB;
        [SerializeField] internal AudioSource AmbienceInside, AmbienceOutside;
        [SerializeField] internal AudioSource AlarmSource;
        [SerializeField] internal AudioSource Flat;
        [Tooltip("Pooled 3D voices for one-shots in the world.")]
        [SerializeField] internal AudioSource[] Voices;
        [Tooltip("The haunted ears (UpdateHaunt): the voice that is not there, the ringing hiss, the murmur — past the ears' muffle.")]
        [SerializeField] internal AudioSource HauntVoice, HauntRing, HauntCrowd;

        /// <summary>One-shots played so far (autopilot checks).</summary>
        public int Played { get; private set; }
        /// <summary>Robot voice lines played so far (autopilot checks).</summary>
        public int VoiceLines { get; private set; }
        public MusicTrack Track => m_Track;

        AudioMix m_Mix;
        int m_NextVoice;
        AudioSource m_Music; // the one fading in
        // Crossfade weights (0..1): the settings' volume multiplies them, so a slider acts at once.
        float m_WeightA, m_WeightB, m_Inside, m_Outside, m_Siren;
        Vector3 m_Listener;
        bool m_InHouse;
        MusicTrack m_Track;
        float m_LastDanger = float.NegativeInfinity;

        int m_LastCollected = -1, m_LastLevel = -1;
        bool m_WasInCamp;
        int m_LastCampNew;
        RunPhase m_LastPhase = RunPhase.Playing;
        float m_BannerMuteUntil;
        bool m_WasCursor;

        class Walker { public Vector3 Pos; public bool InCar; public float NextStep; public float Climb; public bool Climbing; public readonly AirState Air = new(); public bool Downed; public float NextGas; }
        float m_NextHostage;
        int m_HostageSaid, m_HostageLast = -1;
        class Watched
        {
            public int Level; public bool Hacked; public float Cooldown; public Vector3 Pos; public float NextStep;
            public RobotState Robot; public float VoiceFree; public AudioClip Queued; public float NextBeep;
            public bool Legs; public int FootFrame = -1;
            // a robot with lines of its own (RobotLineSet): what it did last frame, its next murmur, its last take of each line
            public RobotDoing Doing; public RobotLine Aside; public float NextAside; public int[] LastTake;
            // the source its line is playing on and the line (a voice taken by another sound since is let go)
            public AudioSource Speaking; public AudioClip Said; public float SaidVolume;
        }

        readonly Dictionary<PlayerController, Walker> m_Players = new();
        readonly Dictionary<Detector, Watched> m_Detectors = new();
        readonly List<Object> m_Gone = new();
        // which robot's line each voice is playing (a voice taken by any other sound is no one's)
        readonly Dictionary<AudioSource, Watched> m_Speaker = new();

        void Awake()
        {
            GameSettings.EnsureLoaded(); // the saved volumes from the very first frame of the menu, not after opening the settings
            Instance = this;
            m_Mix = Tuning.Audio.Mix;
            foreach (var v in Voices)
            {
                v.spatialBlend = 1f;
                v.rolloffMode = AudioRolloffMode.Linear;
                v.minDistance = m_Mix.MinDistance;
                v.maxDistance = m_Mix.MaxDistance;
                v.dopplerLevel = 0f;
                v.playOnAwake = false;
            }
            foreach (var s in new[] { MusicA, MusicB, AmbienceInside, AmbienceOutside, Flat })
            {
                s.spatialBlend = 0f;
                s.playOnAwake = false;
            }
            // the haunted ears: a voice somewhere round the player (3D, close), the ringing and the murmur inside the head (2D)
            if (HauntVoice != null)
            {
                HauntVoice.spatialBlend = 1f;
                HauntVoice.rolloffMode = AudioRolloffMode.Linear;
                HauntVoice.minDistance = 1f;
                HauntVoice.maxDistance = 20f;
                HauntVoice.dopplerLevel = 0f;
            }
            foreach (var s in new[] { HauntRing, HauntCrowd }) if (s != null) s.spatialBlend = 0f;
            // the alarm sounds in the world: on what raised it, and from the speakers of its floor (copies of this one)
            AlarmSource.spatialBlend = 1f;
            AlarmSource.rolloffMode = AudioRolloffMode.Linear;
            AlarmSource.minDistance = 2f;
            AlarmSource.maxDistance = m_Mix.AlarmMaxDistance;
            AlarmSource.dopplerLevel = 0f;
            AlarmSource.playOnAwake = false;
            Loop(MusicA, null);
            Loop(MusicB, null);
            Loop(AmbienceInside, Bank.OfficeHum);
            Loop(AmbienceOutside, Bank.GasWind);
            Loop(AlarmSource, Bank.Alarm);
            GameManager.BannerShown.Listen(OnBanner);
            ProceduralLegs.FootDown.Listen(OnFootDown);
        }

        void OnDestroy()
        {
            GameManager.BannerShown.Unlisten(OnBanner);
            ProceduralLegs.FootDown.Unlisten(OnFootDown);
            if (Instance == this) Instance = null;
        }

        static void Loop(AudioSource s, AudioClip clip)
        {
            s.loop = true;
            s.volume = 0f;
            s.clip = clip;
            if (clip != null) s.Play();
        }

        // ------------------------------------------------------------------ one-shots

        public void PlayAt(AudioClip clip, Vector3 position, float volume, Sfx.Group group, float pitch) =>
            PlayAt(clip, position, volume, group, pitch, false);

        /// <summary>The volume a one-shot of <paramref name="group"/> plays at from <paramref name="position"/> (its floors' muffling in).</summary>
        float Loudness(float volume, Sfx.Group group, Vector3 position) => Mathf.Clamp01(volume * GroupVolume(group) * Muffle(position));

        /// <summary>
        /// A one-shot in the world; <paramref name="backwards"/> plays it from its end (a negative pitch from the last sample:
        /// the clips are decompressed on load, so the source can run them the other way).
        /// </summary>
        public AudioSource PlayAt(AudioClip clip, Vector3 position, float volume, Sfx.Group group, float pitch, bool backwards)
        {
            if (Voices.Length == 0) return null;
            // Round robin, skipping voices still busy if a free one is near.
            AudioSource voice = Voices[m_NextVoice];
            for (int i = 0; i < Voices.Length; i++)
            {
                var v = Voices[(m_NextVoice + i) % Voices.Length];
                if (!v.isPlaying) { voice = v; m_NextVoice = (m_NextVoice + i) % Voices.Length; break; }
            }
            m_NextVoice = (m_NextVoice + 1) % Voices.Length;
            m_Speaker.Remove(voice);
            voice.transform.position = position;
            voice.pitch = backwards ? -Mathf.Abs(pitch) : Mathf.Abs(pitch);
            voice.clip = clip;
            voice.timeSamples = backwards ? Mathf.Max(0, clip.samples - 1) : 0;
            voice.volume = Loudness(volume, group, position);
            voice.Play();
            Played++;
            return voice;
        }

        public void PlayFlat(AudioClip clip, float volume, Sfx.Group group)
        {
            Flat.PlayOneShot(clip, Mathf.Clamp01(volume * GroupVolume(group)));
            Played++;
        }

        /// <summary>
        /// How much of a sound at <paramref name="position"/> reaches the listener through the floors of the house
        /// (1 on the same floor; slabs between them swallow most of it). Robots above or below you are muffled, not loud.
        /// </summary>
        public float Muffle(Vector3 position) =>
            m_InHouse ? AudioRules.FloorFactor(m_Listener.y, position.y, m_Mix.ThroughFloor) : 1f;

        float GroupVolume(Sfx.Group g) => g switch
        {
            Sfx.Group.Items => m_Mix.Items,
            Sfx.Group.Footsteps => m_Mix.Footsteps,
            Sfx.Group.Ui => m_Mix.Ui,
            _ => m_Mix.Robots,
        };

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            AudioListener.volume = DevFlags.Mute ? 0f : GameSettings.MasterVolume;
            var me = LocalPlayer;
            var gm = View;
            bool inGame = me != null && InRun && ActiveLevel.Layout != null;
            m_InHouse = inGame && View.Phase == RunPhase.Playing;
            m_Listener = ListenerPosition(me);

            UpdateMusic(me, gm, me != null && InRun); // the sewer is part of the game too (not the menu track)
            UpdateAmbience(me, gm, inGame);
            // people are heard wherever they are: in the sewer too, where no house stands yet (or any more)
            if (me != null && InRun) UpdatePlayers(me);
            else m_Players.Clear();
            UpdateCamp(me != null ? gm : null);
            UpdateHaunt(me != null && InRun ? me : null); // (out of a run: the ears clear)
            if (!inGame)
            {
                m_Detectors.Clear();
                m_Speaker.Clear();
                m_LastLevel = -1;
                return;
            }
            UpdateRun(gm);
            UpdateHostage(me);
            UpdateDetectors();
            UpdateBackpack(me);
        }

        // ------------------------------------------------------------------ the haunted ears

        float m_NextHaunt;
        HauntKind m_LastHaunt = HauntKind.Breath;
        AudioLowPassFilter m_Muffled;

        /// <summary>
        /// The local player's haunted ears (<see cref="HauntRules"/>, after the nurse's bed): the world dulled through the
        /// low-pass at their ears, a ringing hiss and a murmur under it, now and then a voice from somewhere round them —
        /// its own sources skip the ears' muffle. Nobody else hears any of it.
        /// </summary>
        void UpdateHaunt(PlayerController me)
        {
            var s = Tuning.Player.Ailments;
            float strength = me != null ? HauntRules.Strength(Session.ServerTime, me.HauntedUntil, s) : 0f;
            var muffle = me != null && me.Listener != null && me.Listener.isActiveAndEnabled ? me.ListenerMuffle : null;
            if (m_Muffled != null && m_Muffled != muffle) m_Muffled.enabled = false; // (another head now: the old one clears)
            m_Muffled = muffle;
            if (muffle != null)
            {
                muffle.enabled = strength > 0f;
                muffle.cutoffFrequency = HauntRules.Cutoff(strength, s);
            }
            float master = m_Mix.Robots;
            Hold(HauntRing, Bank.HauntRing, strength * s.HauntRing * master);
            Hold(HauntCrowd, Bank.HauntCrowd, strength * s.HauntCrowd * master);
            if (strength <= 0f || HauntVoice == null) { m_NextHaunt = 0f; return; }
            var rng = Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio);
            if (m_NextHaunt <= 0f) m_NextHaunt = Time.time + HauntRules.NextDelay(rng, s);
            if (Time.time < m_NextHaunt || strength < 0.5f) return;
            m_NextHaunt = Time.time + HauntRules.NextDelay(rng, s);
            var kind = HauntRules.Pick(rng, m_LastHaunt);
            m_LastHaunt = kind;
            var clip = kind switch
            {
                HauntKind.Child => SoundBank.Any(Bank.HauntChild),
                HauntKind.Giggle => SoundBank.Any(Bank.HauntGiggle),
                HauntKind.Laugh => SoundBank.Any(Bank.HauntLaugh),
                HauntKind.Whisper => SoundBank.Any(Loc.Language == Language.Ru ? Bank.HauntWhisperRu : Bank.HauntWhisperEn),
                _ => Bank.HauntBreath,
            };
            if (clip == null) return;
            HauntVoice.transform.position = m_Listener + HauntRules.Offset(rng, kind, s);
            HauntVoice.clip = clip;
            HauntVoice.pitch = 1f;
            HauntVoice.volume = Mathf.Clamp01(s.HauntVoice * master);
            HauntVoice.Play();
        }

        /// <summary>A loop at this loudness: started when it is first wanted, stopped when not.</summary>
        static void Hold(AudioSource source, AudioClip clip, float volume)
        {
            if (source == null) return;
            if (volume <= 0.001f || clip == null)
            {
                if (source.isPlaying) source.Stop();
                return;
            }
            if (source.clip != clip) source.clip = clip;
            source.loop = true;
            source.volume = volume;
            if (!source.isPlaying) source.Play();
        }

        void UpdateMusic(PlayerController me, IRunView gm, bool inGame)
        {
            if (inGame && (gm.AlarmAround(me.transform.position) || InDanger(me))) m_LastDanger = Time.time;
            var track = AudioRules.ChooseMusic(inGame, Time.time - m_LastDanger, m_Mix.ChaseHold,
                m_Mix.LevelMusic && (Stealth.Level.ActiveLevel.Layout == null || Stealth.Level.HouseKinds.HasMusic(Stealth.Level.ActiveLevel.Layout.Kind)));
            if (track != m_Track)
            {
                m_Track = track;
                var next = m_Music == MusicA ? MusicB : MusicA;
                next.clip = track switch { MusicTrack.Menu => Bank.MenuMusic, MusicTrack.Chase => Bank.ChaseMusic, MusicTrack.Explore => Bank.ExploreMusic, _ => null };
                if (next.clip != null) { next.time = 0f; next.Play(); }
                m_Music = next;
            }
            // Only the change of track fades; the volume from the settings applies immediately.
            float target = m_Mix.Music * GameSettings.MusicVolume * (track == MusicTrack.Explore ? m_Mix.ExploreMusic : 1f);
            if (Game.UiFocus.Splash) target = 0f; // the studio's splash has its own sound
            float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, m_Mix.Crossfade);
            m_WeightA = Mathf.MoveTowards(m_WeightA, m_Music == MusicA ? 1f : 0f, step);
            m_WeightB = Mathf.MoveTowards(m_WeightB, m_Music == MusicB ? 1f : 0f, step);
            MusicA.volume = m_WeightA * target;
            MusicB.volume = m_WeightB * target;
            if (m_Music != MusicA && m_WeightA <= 0f && MusicA.isPlaying) MusicA.Stop();
            if (m_Music != MusicB && m_WeightB <= 0f && MusicB.isPlaying) MusicB.Stop();
        }

        /// <summary>Where this peer's ears are now (voice chat measures walls and distance from here).</summary>
        public static Vector3 Ears => Instance != null ? Instance.m_Listener : ListenerPosition(LocalPlayer);

        /// <summary>Where the ears are: the local player's head (or the teammate they watch), else the menu camera.</summary>
        static Vector3 ListenerPosition(PlayerController me)
        {
            if (me != null && me.Listener != null && me.Listener.isActiveAndEnabled) return me.Listener.transform.position;
            var cam = SceneQuery.ViewCamera();
            return cam != null ? cam.transform.position : Vector3.zero;
        }

        static bool InDanger(PlayerController me)
        {
            foreach (var d in Detector.All)
                if (!d.IsHacked && d.FocusClient == me.ClientId && (d.IsChasing || d.Awareness >= 0.999f)) return true;
            return false;
        }

        void UpdateAmbience(PlayerController me, IRunView gm, bool inGame)
        {
            bool house = inGame && gm.Phase == RunPhase.Playing;
            bool inside = house && ActiveLevel.Layout.IsInside(me.transform.position);
            float step = Time.deltaTime * 0.5f;
            m_Inside = Mathf.MoveTowards(m_Inside, inside ? 1f : 0f, step);
            m_Outside = Mathf.MoveTowards(m_Outside, house && !inside ? 1f : 0f, step);
            m_Siren = Mathf.MoveTowards(m_Siren, house && gm.AlarmActive ? 1f : 0f, Time.deltaTime * 2f);
            AmbienceInside.volume = m_Inside * m_Mix.Ambience;
            AmbienceOutside.volume = m_Outside * m_Mix.Ambience;
            UpdateAlarmSound(gm);
        }

        readonly List<AudioSource> m_Speakers = new();

        /// <summary>
        /// The alarm in the world (<see cref="AudioRules"/> of the floors muffle it): the siren rides on what raised it, and every
        /// speaker of its floor sounds where it hangs — nobody hears an alarm two floors away.
        /// </summary>
        void UpdateAlarmSound(IRunView gm)
        {
            float volume = m_Siren * m_Mix.Alarm;
            if (volume <= 0f || gm == null)
            {
                AlarmSource.volume = 0f;
                foreach (var s in m_Speakers) s.volume = 0f;
                return;
            }
            var siren = gm.AlarmBy != 0 ? AlarmRaiser(gm.AlarmBy) : null;
            Place(AlarmSource, siren != null ? siren.transform.position : gm.AlarmAt, volume);
            int floor = gm.AlarmFloor, used = 0;
            foreach (var speaker in gm.AlarmSpeakers)
            {
                if (speaker.Floor != floor) continue;
                if (used == m_Speakers.Count) m_Speakers.Add(NewSpeaker(m_Speakers.Count));
                Place(m_Speakers[used++], speaker.Position, volume);
            }
            for (int i = used; i < m_Speakers.Count; i++) m_Speakers[i].volume = 0f;
        }

        void Place(AudioSource s, Vector3 at, float volume)
        {
            s.transform.position = at;
            s.volume = Mathf.Clamp01(volume * Muffle(at));
        }

        /// <summary>A speaker's voice: a copy of the siren's, a little apart in its loop (not one phasing sound).</summary>
        AudioSource NewSpeaker(int index)
        {
            var s = Instantiate(AlarmSource, transform);
            s.name = "AlarmSpeaker" + index;
            if (s.clip != null) { s.Play(); s.time = Mathf.Repeat(index * 0.37f, s.clip.length); }
            return s;
        }

        Detector m_Raiser;

        /// <summary>The detector that raised the alarm (by its network id; kept until another one does).</summary>
        Detector AlarmRaiser(ulong id)
        {
            if (m_Raiser != null && m_Raiser.NetId == id) return m_Raiser;
            m_Raiser = null;
            foreach (var d in Detector.All)
                if (d != null && d.NetId == id) { m_Raiser = d; break; }
            return m_Raiser;
        }

        void UpdateRun(IRunView gm)
        {
            // (fuel taken: CarShredder's 3D gulp at its mouth, piece by piece — no till rung in every ear across the house,
            // play of P46, 2026-12-05)
            if (m_LastLevel >= 0 && gm.Level.Index > m_LastLevel) { Sfx.Ui(Bank.LevelDone); m_BannerMuteUntil = Time.time + 1f; }
            if (m_LastLevel >= 0 && gm.Level.Index == 0 && m_LastLevel > 0) m_BannerMuteUntil = Time.time + 1f; // new run
            m_LastLevel = gm.Level.Index;
            if (gm.Phase == RunPhase.Failed && m_LastPhase != RunPhase.Failed) { Sfx.Ui(Bank.RunFailed); m_BannerMuteUntil = Time.time + 1f; }
            m_LastPhase = gm.Phase;
        }

        /// <summary>The camp's chime when the team comes into the camp with something new on its board (<see cref="AudioRules.CampChime"/>).</summary>
        void UpdateCamp(IRunView gm)
        {
            bool inCamp = gm != null && gm.InCamp;
            int fresh = inCamp ? MetaRules.NewCount(Camp, GameManager.CampRules) : 0;
            if (AudioRules.CampChime(m_WasInCamp, inCamp, m_LastCampNew, fresh)) Sfx.Ui(Bank.CampLevel, 0.9f);
            m_WasInCamp = inCamp;
            m_LastCampNew = fresh;
        }

        void OnBanner(string text)
        {
            if (Time.time >= m_BannerMuteUntil) Sfx.Ui(Bank.Banner, 0.8f);
        }

        /// <summary>Footsteps, jumps, landings, knockouts and revives of every player, from their replicated motion.</summary>
        void UpdatePlayers(PlayerController me)
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            foreach (var p in PlayerController.All)
            {
                var pos = p.transform.position;
                if (!m_Players.TryGetValue(p, out var w))
                {
                    m_Players[p] = new Walker { Pos = p.StepsAt, InCar = p.InCar, Downed = p.Downed, NextStep = Time.time + 0.3f };
                    continue;
                }
                // (in the car: his own steps in it, not its road)
                var at = p.StepsAt;
                var delta = at - w.Pos;
                w.Pos = at;
                if (w.InCar != p.InCar) { w.InCar = p.InCar; continue; }
                if (delta.magnitude > 3f) continue; // teleported
                float vy = delta.y / dt;
                delta.y = 0f;
                float speed = delta.magnitude / dt;
                float volume = p == me ? 0.8f : 1f; // your own steps a touch quieter

                if (p.Downed != w.Downed)
                {
                    Sfx.At(p.Downed ? Bank.Downed : Bank.Revive, pos + Vector3.up, 1f, Sfx.Group.Items, p.Downed ? PeopleSounds.VoicePitch(p.Look, p.Person) : 1f);
                    w.Downed = p.Downed;
                }
                if (p.Downed) continue;

                // the gas: heavy breathing, then coughing ever harder (everyone hears it, from the replicated share)
                var (gasClip, gasVolume, gasGap) = PeopleSounds.Gas(p.GasShare, p.GasLaughShare);
                if (gasClip > -2 && Time.time >= w.NextGas)
                {
                    var clip = gasClip < 0 ? Bank.GasBreath : Bank.GasCough != null && gasClip < Bank.GasCough.Length ? Bank.GasCough[gasClip] : null;
                    if (clip != null)
                    {
                        float voice = PeopleSounds.VoicePitch(p.Look, p.Person);
                        Sfx.At(clip, pos + Vector3.up * 1.6f, volume * gasVolume, Sfx.Group.Footsteps, voice);
                        w.NextGas = Time.time + clip.length / voice + gasGap;
                    }
                }
                // riding in the car (or on a ladder) the body moves without its feet: no steps, no jumps
                if (p.Pose == Stealth.Player.BodyPose.Ladder)
                {
                    // on a ladder: a boot on the rung as the climber's foot gets there, the soft pat of a hand as it
                    // closes on its own — by where the body's limbs are on the rungs (softer on the way down)
                    float phase = p.ClimbFeet;
                    if (!w.Climbing) { w.Climb = phase; w.Climbing = true; }
                    var (feet, hands) = Stealth.Player.ClimbRules.Contacts(w.Climb, phase, p.BodySize);
                    float way = phase < w.Climb ? m_Mix.LadderDown : 1f;
                    w.Climb = phase;
                    for (; feet > 0; feet--)
                        Sfx.At(SoundBank.Any(Bank.LadderFoot), pos + Vector3.up * 0.25f, volume * m_Mix.LadderFeet * way, Sfx.Group.Footsteps,
                            0.95f + 0.1f * ((Time.frameCount + feet) % 3) / 2f);
                    for (; hands > 0; hands--)
                        Sfx.At(SoundBank.Any(Bank.LadderHand), pos + Vector3.up * 1.7f, volume * m_Mix.LadderHands * way, Sfx.Group.Footsteps,
                            0.95f + 0.1f * ((Time.frameCount + hands + 1) % 3) / 2f);
                }
                else w.Climbing = false;
                if (p.SeatIndex >= 0 || p.Pose == Stealth.Player.BodyPose.Ladder) { w.NextStep = Time.time + 0.3f; continue; }
                switch (w.Air.Step(vy, dt, Time.time))
                {
                    case AirEvent.Jump: Sfx.At(Bank.Jump, pos, volume * 0.8f, Sfx.Group.Footsteps); break;
                    case AirEvent.Land:
                        Sfx.At(Bank.Land, pos, volume, Sfx.Group.Footsteps);
                        var landedOn = StepSurfaces.At(pos);
                        Sfx.At(SoundBank.Any(Bank.Steps(landedOn)), pos, volume * 0.8f * AudioRules.SurfaceVolume(landedOn, m_Mix), Sfx.Group.Footsteps, 0.86f); // on what they came down
                        w.NextStep = Time.time + 0.25f;
                        break;
                }
                if (w.Air.Airborne) continue;

                float interval = AudioRules.StepInterval(speed, m_Mix.StepLength);
                if (float.IsInfinity(interval)) { w.NextStep = Mathf.Max(w.NextStep, Time.time + 0.12f); continue; }
                if (Time.time < w.NextStep) continue;
                w.NextStep = Time.time + interval;
                var surface = StepSurfaces.At(pos);
                Sfx.At(SoundBank.Any(Bank.Steps(surface)), pos, volume * AudioRules.StepVolume(speed, p.Crouching, m_Mix) * AudioRules.SurfaceVolume(surface, m_Mix), Sfx.Group.Footsteps, Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio).Range(0.92f, 1.08f));
            }
            Prune(m_Players, PlayerController.All);
        }

        /// <summary>The hostage calls to this player while it sees the cage close by (every peer for its own player).</summary>
        void UpdateHostage(PlayerController me)
        {
            if (me == null || Bank.HostageVoice == null || Bank.HostageVoice.Length == 0) return;
            // the hostage sees a player who came up to the cage — not one looking at it through a camera from a terminal
            if (me.UsingTerminal != null || me.Watching != null || me.Downed) return;
            foreach (var i in Interactable.All)
            {
                if (i is not Cage cage || cage.Freed || cage.Hostage == null || !cage.Hostage.activeInHierarchy) continue;
                var head = cage.transform.position + Vector3.up * 1.0f;
                var eye = me.Head != null ? me.Head.position : me.transform.position + Vector3.up * 1.6f; // the body's eyes, wherever the camera is
                float dist = Vector3.Distance(eye, head);
                bool sight = dist <= PeopleSounds.HostageReach && Stealth.Enemies.Perception.ReachClear(eye, head, cage.transform);
                if (!PeopleSounds.HostageSpeaks(dist, sight, Time.time, m_NextHostage)) continue;
                var rng = Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio);
                bool keyHeld = InRun && View.ObjectiveStage.KeyHeld;
                int line = Mathf.Clamp(PeopleSounds.HostageLine(m_HostageSaid, m_HostageLast, keyHeld, rng.Next(1000)), 0, Bank.HostageVoice.Length - 1);
                var clip = Bank.HostageVoice[line];
                if (clip == null) continue;
                Sfx.At(clip, head + Vector3.up * 0.3f, 1f, Sfx.Group.Items, cage.VoicePitch);
                m_HostageSaid++;
                m_HostageLast = line;
                m_NextHostage = Time.time + clip.length / Mathf.Max(0.5f, cage.VoicePitch) + rng.Range(6f, 11f);
                return;
            }
        }

        /// <summary>Robots and devices: beeps when they notice / lose someone, a glitch when hacked, steps of legged robots.</summary>
        void UpdateDetectors()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            foreach (var d in Detector.All)
            {
                int level = d.IsHacked ? 0 : AudioRules.AlertLevel(d.Awareness, d.IsInvestigating, d.IsChasing);
                if (!m_Detectors.TryGetValue(d, out var w))
                {
                    m_Detectors[d] = new Watched
                    {
                        Level = level, Hacked = d.IsHacked, Pos = d.transform.position,
                        Robot = d is RobotController rc ? rc.State : RobotState.Patrol,
                        Legs = d.GetComponentInChildren<ProceduralLegs>(true) != null,
                        // (what she is doing when first seen is the «was» of her first line: a client that joins during a
                        // chase hears no «Chase» for a chase it never saw begin)
                        Doing = d is RobotController seen
                            ? new RobotDoing { State = seen.State, Armed = seen.ArmedShown, Dragging = Drags(seen), Hacked = seen.IsHacked }
                            : default,
                    };
                    continue;
                }
                if (d.IsHacked && !w.Hacked) Sfx.At(Bank.Hacked, d.Position, AudioRules.HackedVolume);
                w.Hacked = d.IsHacked;
                var robot = d as RobotController;
                var cue = AudioRules.Cue(w.Level, level);
                if (cue != AlertCue.None) w.Level = level;
                if (robot != null && cue == AlertCue.Alert) cue = AlertCue.None; // robots say it instead
                if (robot != null) UpdateVoice(robot, w);
                if (d is SecurityCamera or MotionSensor) UpdateCameraBeep(d, w, d is MotionSensor ? AudioRules.MotionBeepPitch : 1f);
                if (cue != AlertCue.None && Time.time >= w.Cooldown)
                {
                    Sfx.At(cue == AlertCue.Alert ? Bank.Alert : cue == AlertCue.Suspicious ? Bank.Suspicious : Bank.Lost, d.Position, AudioRules.StingerVolume);
                    w.Cooldown = Time.time + 1.2f;
                }

                // Robots with walking legs sound each foot as it lands (OnFootDown); the rest step on a timer.
                if (!w.Legs && d is RobotController r && r.Profile != null && r.Traits.CanUseStairs && r.Traits.HoverHeight <= 0f)
                {
                    var pos = r.transform.position;
                    var delta = pos - w.Pos;
                    w.Pos = pos;
                    delta.y = 0f;
                    float speed = delta.magnitude / dt;
                    float interval = AudioRules.StepInterval(speed, m_Mix.StepLength * 1.2f);
                    if (!float.IsInfinity(interval) && Time.time >= w.NextStep && speed < 15f)
                    {
                        w.NextStep = Time.time + interval;
                        PlayStep(r, pos, 0.9f, 1.1f);
                    }
                }
            }
            Prune(m_Detectors, Detector.All);
        }

        /// <summary>A foot of a walking robot touched the surface: one step sound per robot per frame (a group lands together).</summary>
        void OnFootDown(ProceduralLegs legs, Vector3 foot)
        {
            var d = legs.Detector;
            if (d == null || !m_InHouse || !m_Detectors.TryGetValue(d, out var w)) return;
            if (w.FootFrame == Time.frameCount) return;
            w.FootFrame = Time.frameCount;
            PlayStep(d, foot, 0.92f, 1.08f);
        }

        /// <summary>
        /// One step of a robot: the takes of its sound set's step family (a robot made of parts), else of its kind's
        /// (AudioRules.StepOf); the common robot step if that family has none.
        /// </summary>
        void PlayStep(Detector robot, Vector3 at, float pitchLow, float pitchHigh)
        {
            var own = robot is RobotController rc ? rc.Sounds : null;
            var step = own != null ? own.Steps : AudioRules.StepOf(robot.Kind);
            var clip = SoundBank.Any(Bank.RobotSteps(step));
            if (clip == null) { clip = Bank.RobotStep; step = RobotStepSound.Walker; }
            Sfx.At(clip, at, AudioRules.StepVolume(step), Sfx.Group.Robots, Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio).Range(pitchLow, pitchHigh));
        }

        /// <summary>A camera or a motion sensor that is noticing someone beeps faster and faster until it raises the alarm (the sensor lower).</summary>
        void UpdateCameraBeep(Detector camera, Watched w, float pitch)
        {
            float a = camera.IsHacked ? 0f : camera.Awareness;
            float interval = AudioRules.CameraBeepInterval(a);
            if (float.IsInfinity(interval)) { w.NextBeep = 0f; return; }
            if (Time.time < w.NextBeep) return;
            if (w.NextBeep > 0f || a > 0.05f)
                Sfx.At(Bank.CameraBeep, camera.Position, AudioRules.CameraBeepVolume, Sfx.Group.Robots, pitch * AudioRules.CameraBeepPitch(a));
            w.NextBeep = Time.time + interval;
        }

        /// <summary>A robot's voice lines; one line at a time per robot (the next one waits for the current to finish).</summary>
        void UpdateVoice(RobotController robot, Watched w)
        {
            FollowVoice(robot, w);
            var lines = robot.Sounds != null ? robot.Sounds.Lines : null;
            if (lines != null) { UpdateLines(robot, w, lines); return; }
            if (robot.IsHacked)
            {
                // Hacked mid-chase: silence, not «устранён».
                w.Robot = RobotState.Patrol;
                w.Queued = null;
                return;
            }
            var state = robot.State;
            var own = robot.Sounds; // (a robot made of parts: whether it speaks and how high is its sound set's)
            var voice = own != null ? (own.Speaks ? AudioRules.Voice(w.Robot, state) : RobotVoice.None) : AudioRules.Voice(robot.Kind, w.Robot, state);
            w.Robot = state;
            var clip = voice switch
            {
                RobotVoice.Spotted => Bank.VoiceSpotted,
                RobotVoice.Chase => Bank.VoiceChase,
                RobotVoice.Lost => Bank.VoiceLost,
                RobotVoice.Eliminated => Bank.VoiceEliminated,
                _ => null,
            };
            if (voice == RobotVoice.Spotted) w.Queued = null; // a new warning replaces anything still waiting
            if (clip != null) w.Queued = clip;
            if (w.Queued == null || Time.time < w.VoiceFree) return;
            // a player who woke in the nurse's bed hearing voices backwards hears the robots' too
            var me = LocalPlayer;
            Speak(w, PlayAt(w.Queued, robot.Position, 1f, Sfx.Group.Robots, own != null ? own.VoicePitch : AudioRules.VoicePitch(robot.Kind), me != null && me.HearsBackwards), 1f);
            VoiceLines++;
            w.VoiceFree = Time.time + w.Queued.length - 0.1f;
            w.Queued = null;
        }

        /// <summary>
        /// A robot with lines of its own (the nurse): a take of the line its change of doing calls for
        /// (<see cref="RobotLineRules"/>), now and then a murmur on a quiet round; one line at a time, a new warning
        /// replacing one still waiting.
        /// </summary>
        void UpdateLines(RobotController robot, Watched w, RobotLineSet lines)
        {
            var now = new RobotDoing { State = robot.State, Armed = robot.ArmedShown, Dragging = Drags(robot), Hacked = robot.IsHacked };
            var line = RobotLineRules.Line(w.Doing, now);
            w.Doing = now;
            w.Robot = now.State;
            if (now.Hacked) { w.Queued = null; w.Aside = RobotLine.None; return; }
            var rng = LevelRandom.Shared(RandomChannel.Audio);
            // now and then a line of what it keeps doing (a murmur on its rounds, a taunt in a chase, a threat in a fight),
            // counted from when it began doing it or last spoke
            var aside = RobotLineRules.Aside(now);
            if (aside != w.Aside) { w.Aside = aside; w.NextAside = 0f; }
            if (aside != RobotLine.None && line == RobotLine.None)
            {
                // (a line still waiting its turn first: the wait is counted from its end once it has played)
                if (w.NextAside <= 0f) { if (w.Queued == null) w.NextAside = Mathf.Max(Time.time, w.VoiceFree) + lines.NextAside(aside, rng.Value()); }
                else if (Time.time >= w.NextAside && w.Queued == null && Time.time >= w.VoiceFree)
                {
                    line = aside;
                    w.NextAside = 0f; // (the next wait is counted from the end of this line)
                }
            }
            var takes = lines.Of(line);
            if (takes != null && takes.Length > 0)
            {
                w.LastTake ??= NoTakes();
                int k = RobotLineRules.Pick(takes.Length, w.LastTake[(int)line], rng.Value());
                w.LastTake[(int)line] = k;
                if (takes[k] != null) w.Queued = takes[k];
            }
            if (w.Queued == null || Time.time < w.VoiceFree) return;
            var me = LocalPlayer;
            bool backwards = me != null && me.HearsBackwards;
            // from its own mouth, placed in the house (walls, room, a real fade); a robot without one — the shared one-shots
            if (robot.Mouth != null) robot.Mouth.Say(w.Queued, lines.Pitch, m_Mix.Robots, backwards);
            else Speak(w, PlayAt(w.Queued, robot.Position, 1f, Sfx.Group.Robots, lines.Pitch, backwards), 1f);
            VoiceLines++;
            w.VoiceFree = Time.time + w.Queued.length - 0.1f;
            w.Queued = null;
        }

        /// <summary>Remembers the source a robot's line went out on, so the line can go where the robot goes.</summary>
        void Speak(Watched w, AudioSource source, float volume)
        {
            if (source != null) m_Speaker[source] = w;
            w.Speaking = source;
            w.Said = source != null ? source.clip : null;
            w.SaidVolume = volume;
        }

        /// <summary>
        /// A robot's line keeps coming from its mouth while it moves (a line is seconds long: a nurse in a chase covers
        /// metres in it, and a line left where it began was heard from behind her), its floors' muffling kept up too.
        /// </summary>
        void FollowVoice(RobotController robot, Watched w)
        {
            var source = w.Speaking;
            if (source == null) return;
            if (!source.isPlaying || source.clip != w.Said || !m_Speaker.TryGetValue(source, out var speaker) || speaker != w)
            {
                w.Speaking = null;
                w.Said = null;
                return;
            }
            var at = robot.Position;
            source.transform.position = at;
            source.volume = Loudness(w.SaidVolume, Sfx.Group.Robots, at);
        }

        static int[] NoTakes()
        {
            var takes = new int[RobotLineRules.LineCount];
            for (int i = 0; i < takes.Length; i++) takes[i] = -1;
            return takes;
        }

        /// <summary>A knocked-out player is in this robot's hand (every peer: the captives' replicated captor).</summary>
        static bool Drags(RobotController robot)
        {
            foreach (var p in PlayerController.All)
                if (p != null && p.Captive == CaptiveKind.Carried && p.Dragger == robot) return true;
            return false;
        }

        void UpdateBackpack(PlayerController me)
        {
            // Tab: the backpack opens with a zip (not while an item is held from the world).
            bool cursor = me.CursorMode && !PlayerController.HoldCursor;
            if (cursor && !m_WasCursor) Sfx.Ui(Bank.BackpackOpen, 0.6f);
            m_WasCursor = cursor;
        }

        void Prune<TKey, TValue>(Dictionary<TKey, TValue> map, Registry<TKey> alive) where TKey : Object
        {
            if (map.Count == alive.Count) return;
            m_Gone.Clear();
            foreach (var k in map.Keys) if (k == null || !alive.Contains(k)) m_Gone.Add(k);
            foreach (var k in m_Gone) map.Remove((TKey)k);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = default;
        }
    }
}
