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
        [Tooltip("The soft interference heard while a thumper smothers the player (2D, past the ears' muffle).")]
        [SerializeField] internal AudioSource SmotherStatic;

        /// <summary>One-shots played so far (autopilot checks).</summary>
        public int Played { get; private set; }
        /// <summary>Robot voice lines played so far (autopilot checks).</summary>
        public int VoiceLines { get; private set; }
        public MusicTrack Track => m_Track;

        AudioMix m_Mix;
        int m_NextVoice;
        VoiceUse[] m_Uses;  // what each of Voices is doing, gathered for a new sound
        bool[] m_VoiceLine; // a spoken line went out on it last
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

        class Walker
        {
            public Vector3 Pos; public bool InCar; public float NextStep; public float Climb; public bool Climbing; public readonly AirState Air = new(); public bool Downed; public float NextGas; public double CoughCheckedAt = double.NaN;
            // its speed and whether it walks on the floor now (its body's feet are heard: OnRigStep), when a foot was last heard
            public float Speed; public bool Walking; public float RigStep = float.NegativeInfinity;
        }
        readonly Dictionary<Stealth.Player.HumanRig, PlayerController> m_RigOf = new();
        float m_NextHostage;
        int m_HostageSaid, m_HostageLast = -1;
        class Watched
        {
            public int Level; public bool Hacked; public float Cooldown;
            public RobotState Robot; public float VoiceFree; public AudioClip Queued; public float QueuedAt; public LineWeight QueuedWeight; public bool QueuedHeld; public float NextBeep;
            public int FootFrame = -1;
            // a robot with lines of its own (RobotLineSet): what it did last frame, its next murmur, its last take of each line
            public RobotDoing Doing; public RobotLine Aside; public float NextAside; public int[] LastTake;
            // the source its line is playing on and the line (a voice taken by another sound since is let go)
            public AudioSource Speaking; public AudioClip Said; public float SaidVolume;
        }

        readonly Dictionary<PlayerController, Walker> m_Players = new();
        readonly Dictionary<Detector, Watched> m_Detectors = new();
        readonly List<Object> m_Gone = new();
        // whose turn it is to speak, and the devices' stingers (the robots an alarm calls all noticed it in one frame)
        VoiceTurns m_Turns, m_Stingers;
        /// <summary>Two detectors' stingers less than this apart are one, seconds.</summary>
        const float StingerGap = 0.5f;

        // which robot's line each voice is playing (a voice taken by any other sound is no one's)
        readonly Dictionary<AudioSource, Watched> m_Speaker = new();

        void Awake()
        {
            GameSettings.EnsureLoaded(); // the saved volumes from the very first frame of the menu, not after opening the settings
            Instance = this;
            m_Mix = Tuning.Audio.Mix;
            m_Turns = new VoiceTurns(m_Mix.LineRepeatGap, m_Mix.LineLouder);
            m_Stingers = new VoiceTurns(StingerGap, m_Mix.LineLouder);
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
            foreach (var s in new[] { HauntRing, HauntCrowd, SmotherStatic }) if (s != null) s.spatialBlend = 0f;
            // the alarm sounds in the world: on what raised it, or from the nearest speaker of its floor (UpdateAlarmSound)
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
            Detector.FootDown.Listen(OnFootDown);
            Stealth.Player.HumanRig.FootDown.Listen(OnRigStep);
        }

        void OnDestroy()
        {
            GameManager.BannerShown.Unlisten(OnBanner);
            Detector.FootDown.Unlisten(OnFootDown);
            Stealth.Player.HumanRig.FootDown.Unlisten(OnRigStep);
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
            PlayAt(clip, position, volume, group, pitch, false, false);

        /// <summary>Unity's own order when more sounds play than it mixes (0 first): speech before steps and motors.</summary>
        const int LinePriority = 32, SoundPriority = 128;

        /// <summary>The volume a one-shot of <paramref name="group"/> plays at from <paramref name="position"/> (its floors' muffling in).</summary>
        float Loudness(float volume, Sfx.Group group, Vector3 position) => Mathf.Clamp01(volume * GroupVolume(group) * Muffle(position));

        /// <summary>
        /// A one-shot in the world; <paramref name="backwards"/> plays it from its end (a negative pitch from the last sample:
        /// the clips are decompressed on load, so the source can run them the other way). A spoken <paramref name="line"/> keeps
        /// its voice to its end; null when there was none for the sound (<see cref="AudioRules.PickVoice"/>).
        /// </summary>
        AudioSource PlayAt(AudioClip clip, Vector3 position, float volume, Sfx.Group group, float pitch, bool backwards, bool line)
        {
            if (Voices.Length == 0) return null;
            m_Uses ??= new VoiceUse[Voices.Length];
            m_VoiceLine ??= new bool[Voices.Length];
            for (int i = 0; i < Voices.Length; i++)
            {
                var v = Voices[i];
                bool busy = v.isPlaying;
                float heard = busy ? AudioRules.Heard(v.volume, Vector3.Distance(m_Listener, v.transform.position), v.minDistance, v.maxDistance) : 0f;
                m_Uses[i] = new VoiceUse(busy, m_VoiceLine[i], heard);
            }
            int pick = AudioRules.PickVoice(m_Uses, m_NextVoice, line);
            if (pick < 0) return null; // (every voice is speaking)
            m_NextVoice = (pick + 1) % Voices.Length;
            m_VoiceLine[pick] = line;
            var voice = Voices[pick];
            voice.priority = line ? LinePriority : SoundPriority;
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
            m_InHouse ? AudioRules.FloorFactor(m_Listener.y, position.y, m_Mix.ThroughFloor) * SoundMufflers.Source(position) : 1f;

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
            var me = LocalPlayer;
            // deafened by a banshee: nothing of the game for a while, then it comes back (UpdateHaunt dulls it as it does)
            m_Hearing = me != null && InRun ? AilmentRules.Hearing(Session.ServerTime, me.DeafUntil, Tuning.Player.Ailments) : 1f;
            // standing in a thumper's field: next to nothing comes through (Muffle quietens what is made in one, for ears outside)
            m_Smothered = Mathf.MoveTowards(m_Smothered, me != null && InRun ? SoundMufflers.Depth(ListenerPosition(me)) : 0f, Time.deltaTime * 3f);
            AudioListener.volume = DevFlags.Mute ? 0f : GameSettings.MasterVolume * m_Hearing * Mathf.Lerp(1f, Tuning.Perception.Hearing.MuffleField, m_Smothered);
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
                m_Turns.Clear();
                m_Stingers.Clear();
                m_LastLevel = -1;
                return;
            }
            UpdateRun(gm);
            UpdateHostage(me);
            UpdateDetectors();
            UpdateBackpack(me);
        }

        // ------------------------------------------------------------------ the haunted ears

        float m_NextHaunt, m_Hearing = 1f, m_Smothered;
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
                // the haunt's dull world, or hearing coming back after a shriek: the duller of the two
                muffle.enabled = strength > 0f || m_Hearing < 1f || m_Smothered > 0f;
                float field = Mathf.Exp(Mathf.Lerp(Mathf.Log(HauntRules.Clear), Mathf.Log(SmotheredCutoff), m_Smothered)); // (a thumper's field)
                muffle.cutoffFrequency = Mathf.Min(Mathf.Min(HauntRules.Cutoff(strength, s), AilmentRules.HearingCutoff(m_Hearing, s)), field);
            }
            // smothered by a thumper: a soft interference over the dulled world, so the player knows why it went quiet (the
            // user 2026-12-18: «a sound of static, that you were smothered — not annoying»). The listener is turned down in
            // the field, so the source is turned up by as much: heard at its own level, never past the listener's.
            float down = Mathf.Lerp(1f, Tuning.Perception.Hearing.MuffleField, m_Smothered);
            Hold(SmotherStatic, Bank.SmotherStatic, m_Hearing <= 0f ? 0f : Mathf.Clamp01(m_Smothered * m_Mix.SmotherStatic / Mathf.Max(0.01f, down)));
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

        /// <summary>The low-pass at the ears deep in a thumper's field, Hz: what little comes through is a dull thud.</summary>
        const float SmotheredCutoff = 250f;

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
            float target = m_Mix.Music * GameSettings.MusicVolume * (track == MusicTrack.Explore ? m_Mix.ExploreMusic : track == MusicTrack.Chase ? m_Mix.ChaseMusic : 1f);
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

        /// <summary>Which siren sounds: none, what raised the alarm (its network id), or a speaker of its floor (its index).</summary>
        enum SirenFrom : byte { None, Raiser, Speaker }
        (SirenFrom from, ulong id) m_SirenOn;
        AudioSource m_SirenLead, m_SirenOld; // the one sounding and the one it passed from (a copy, in step with it)
        float m_SirenPassed = 1f, m_SirenDuck = 1f;

        /// <summary>
        /// The alarm in the world: one siren, heard from the nearest of what raised it and the speakers of its floor (floors
        /// muffle it; nobody hears an alarm two floors away), passing from one to the next as the player walks and dropping
        /// under the robots' lines. Every speaker used to sound at once, each a little apart in its loop: a din.
        /// </summary>
        void UpdateAlarmSound(IRunView gm)
        {
            m_SirenDuck = Mathf.MoveTowards(m_SirenDuck, AudioRules.SirenUnder(m_Turns.Loudest(Time.time), m_Mix), Time.deltaTime * 5f);
            float volume = m_Siren * m_Mix.Alarm * m_SirenDuck;
            if (volume <= 0f || gm == null)
            {
                AlarmSource.volume = 0f;
                if (m_SirenLead != null) m_SirenLead.volume = m_SirenOld.volume = 0f;
                m_SirenOn = default;
                return;
            }
            if (m_SirenLead == null)
            {
                m_SirenLead = AlarmSource;
                m_SirenOld = Instantiate(AlarmSource, transform);
                m_SirenOld.name = "AlarmSourcePassing";
                m_SirenOld.volume = 0f;
            }

            // the loudest here, and how loud the one sounding is (gone — another alarm, another floor — it counts as silent)
            var raiser = gm.AlarmBy != 0 ? AlarmRaiser(gm.AlarmBy) : null;
            var at = raiser != null ? raiser.transform.position : gm.AlarmAt;
            (SirenFrom from, ulong id) best = (SirenFrom.Raiser, gm.AlarmBy);
            float loudest = SirenHeard(at), sounding = -1f;
            Vector3 bestAt = at, leadAt = m_SirenLead.transform.position;
            if (m_SirenOn == best) (sounding, leadAt) = (loudest, at);
            var speakers = gm.AlarmSpeakers;
            int floor = gm.AlarmFloor;
            for (int i = 0; i < speakers.Count; i++)
            {
                if (speakers[i].Floor != floor) continue;
                (SirenFrom from, ulong id) on = (SirenFrom.Speaker, (ulong)i);
                float heard = SirenHeard(speakers[i].Position);
                if (on == m_SirenOn) (sounding, leadAt) = (heard, speakers[i].Position);
                if (heard > loudest) (loudest, best, bestAt) = (heard, on, speakers[i].Position);
            }

            if (m_SirenOn.from == SirenFrom.None)
            {
                m_SirenOn = best;
                m_SirenPassed = 1f;
                leadAt = bestAt;
            }
            else
            {
                m_SirenPassed = Mathf.MoveTowards(m_SirenPassed, 1f, Time.deltaTime / Mathf.Max(0.05f, m_Mix.SirenCrossfade));
                if (m_SirenPassed >= 1f && best != m_SirenOn && (sounding < 0f || AudioRules.SirenPasses(sounding, loudest, m_Mix)))
                {
                    (m_SirenLead, m_SirenOld) = (m_SirenOld, m_SirenLead);
                    m_SirenOn = best;
                    m_SirenPassed = 0f;
                    leadAt = bestAt;
                    if (!m_SirenLead.isPlaying) m_SirenLead.Play();
                    m_SirenLead.timeSamples = m_SirenOld.timeSamples; // (in step: one siren moving, not two)
                }
            }
            Place(m_SirenLead, leadAt, volume * m_SirenPassed);
            Place(m_SirenOld, m_SirenOld.transform.position, volume * (1f - m_SirenPassed));
        }

        float SirenHeard(Vector3 at) =>
            AudioRules.Heard(1f, Vector3.Distance(m_Listener, at), AlarmSource.minDistance, AlarmSource.maxDistance) * Muffle(at);

        void Place(AudioSource s, Vector3 at, float volume)
        {
            s.transform.position = at;
            s.volume = Mathf.Clamp01(volume * Muffle(at));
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
            if (Time.time >= m_BannerMuteUntil) Sfx.Ui(Bank.Banner, 0.5f); // (news, not a warning: under the steps of a robot near — mix_report.py)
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
                float volume = p == me ? m_Mix.OwnSteps : 1f; // your own steps quieter than the others'


                if (p.Downed != w.Downed)
                {
                    Sfx.At(p.Downed ? Bank.Downed : Bank.Revive, pos + Vector3.up, 1f, Sfx.Group.Items, p.Downed ? PeopleSounds.VoicePitch(p.Look, p.Person) : 1f);
                    w.Downed = p.Downed;
                }
                // hurt lungs: a cough now and then, at the moments the owner makes its noise (the same rule on every peer)
                double nowServer = Session.ServerTime;
                double coughFrom = double.IsNaN(w.CoughCheckedAt) ? nowServer : w.CoughCheckedAt;
                w.CoughCheckedAt = nowServer;
                if (!p.Downed && TraumaRules.Has(p.Traumas, Trauma.Lungs) && Bank.GasCough != null && Bank.GasCough.Length > 0
                    && TraumaRules.Coughs(p.CoughSeed, coughFrom, nowServer, p.TraumaTuning))
                    Sfx.At(Bank.GasCough[Bank.GasCough.Length - 1], pos + Vector3.up * 1.6f, volume, Sfx.Group.Footsteps, PeopleSounds.VoicePitch(p.Look, p.Person));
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
                w.Speed = speed;
                w.Walking = false;
                var rig = p.BodyView.Rig;
                if (rig != null) m_RigOf[rig] = p;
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
                w.Walking = true;

                // the body's own feet are heard while its take is played (OnRigStep); a body out of sight is not
                // animated (its animator culls), and then the steps go by its speed
                float interval = AudioRules.StepInterval(speed, m_Mix.StepLength);
                if (float.IsInfinity(interval)) { w.NextStep = Mathf.Max(w.NextStep, Time.time + 0.12f); continue; }
                if (Time.time - w.RigStep < Mathf.Max(RigStepsHold, interval * 1.6f)) { w.NextStep = Time.time + interval * 0.5f; continue; }
                if (Time.time < w.NextStep) continue;
                w.NextStep = Time.time + interval;
                PlayerStep(p, pos, speed, volume);
            }
            Prune(m_Players, PlayerController.All);
            if (m_RigOf.Count > PlayerController.All.Count * 2) m_RigOf.Clear(); // (rigs of players gone or of looks swapped)
        }

        /// <summary>The feet of a body seen walking are heard by its take's own steps; this long without one, by its speed (seconds).</summary>
        const float RigStepsHold = 0.9f;

        /// <summary>One step of a player: the surface under it, as loud as its pace.</summary>
        void PlayerStep(PlayerController p, Vector3 at, float speed, float volume)
        {
            var surface = StepSurfaces.At(at);
            Sfx.At(SoundBank.Any(Bank.Steps(surface)), at, volume * AudioRules.StepVolume(speed, p.Crouching, m_Mix) * AudioRules.SurfaceVolume(surface, m_Mix),
                Sfx.Group.Footsteps, Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio).Range(0.92f, 1.08f));
        }

        /// <summary>
        /// A foot of a player's body came down in its walking take (<see cref="Stealth.Player.HumanRig.FootDown"/>): the step
        /// is heard right then, where that foot is — not standing, seated, on a ladder or in the air.
        /// </summary>
        void OnRigStep(Stealth.Player.HumanRig rig, Vector3 foot)
        {
            if (!m_RigOf.TryGetValue(rig, out var p) || p == null || !m_Players.TryGetValue(p, out var w)) return;
            if (!w.Walking || p.Downed || w.Speed < AudioRules.StepMinSpeed) return;
            w.RigStep = Time.time;
            PlayerStep(p, foot, w.Speed, p == LocalPlayer ? 0.8f : 1f);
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
            var beeper = InRun && View.AlarmActive ? LoudestBeeper() : null;
            foreach (var d in Detector.All)
            {
                int level = d.IsHacked ? 0 : AudioRules.AlertLevel(d.Awareness, d.IsInvestigating, d.IsChasing);
                if (!m_Detectors.TryGetValue(d, out var w))
                {
                    m_Detectors[d] = new Watched
                    {
                        Level = level, Hacked = d.IsHacked,
                        Robot = d is RobotController rc ? rc.State : RobotState.Patrol,
                        // (what she is doing when first seen is the «was» of her first line: a client that joins during a
                        // chase hears no «Chase» for a chase it never saw begin)
                        Doing = d is RobotController seen
                            ? new RobotDoing { State = seen.State, Armed = seen.ArmedShown, Dragging = Drags(seen), Hacked = seen.IsHacked }
                            : default,
                    };
                    continue;
                }
                if (d.IsHacked && !w.Hacked) Sfx.At(Bank.Hacked, d.Position, AudioRules.HackedVolume);
                if (d.IsHacked && !w.Hacked) Hush(d, w); // (powered down mid-word)
                w.Hacked = d.IsHacked;
                var robot = d as RobotController;
                var cue = AudioRules.Cue(w.Level, level);
                if (cue != AlertCue.None) w.Level = level;
                if (cue == AlertCue.Alert && (robot != null || d is MotionSensor)) cue = AlertCue.None; // they say it instead
                // (the siren already says it: a device's «!» under it only hid the robots' steps — mix_report.py)
                if (cue == AlertCue.Alert && beeper != null) cue = AlertCue.None;
                if (robot != null) UpdateVoice(robot, w);
                if (Beeps(d) && (beeper == null || beeper == d)) UpdateCameraBeep(d, w, d is MotionSensor ? Bank.MotionBeep : Bank.CameraBeep);
                if (cue != AlertCue.None && Time.time >= w.Cooldown)
                {
                    Stinger(d, cue);
                    w.Cooldown = Time.time + 1.2f;
                }
            }
            Prune(m_Detectors, Detector.All);
        }

        /// <summary>
        /// A foot of a walking robot (or a tripod's leg) touched the surface: every foot it puts down is heard, one sound
        /// per robot per frame (a group landing together). Robots on wheels or in the air have no steps: their wheels
        /// or rotor are heard while they move (<see cref="LoopSound"/>).
        /// </summary>
        void OnFootDown(Detector d, Vector3 foot)
        {
            if (d == null || !m_InHouse || !m_Detectors.TryGetValue(d, out var w)) return;
            if (w.FootFrame == Time.frameCount) return;
            w.FootFrame = Time.frameCount;
            PlayStep(d, foot);
        }

        /// <summary>
        /// One step of a robot: the takes of its sound set's step family (a robot made of parts), else of its kind's
        /// (AudioRules.StepOf); the common robot step if that family has none.
        /// </summary>
        void PlayStep(Detector robot, Vector3 at)
        {
            var own = robot is RobotController rc ? rc.Sounds : null;
            var step = own != null ? own.Steps : AudioRules.StepOf(robot.Kind);
            var clip = SoundBank.Any(Bank.RobotSteps(step));
            if (clip == null) { clip = Bank.RobotStep; step = RobotStepSound.Walker; }
            float pitch = AudioRules.StepPitch(robot.Kind) * Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio).Range(1f - AudioRules.StepSpread, 1f + AudioRules.StepSpread);
            Sfx.At(clip, at, AudioRules.StepVolume(step), Sfx.Group.Robots, pitch);
        }

        /// <summary>
        /// A detector's stinger — one for all that notice, lose or find somebody in the same moment. A device notices with
        /// its own sound (<see cref="SoundBank.Notice"/>), a robot with the common «?»; the «!» is the same for all.
        /// </summary>
        void Stinger(Detector d, AlertCue cue)
        {
            var own = cue == AlertCue.Suspicious && d is SecurityDevice ? Bank.Notice(d.Kind) : null;
            var clip = cue == AlertCue.Alert ? Bank.Alert : cue == AlertCue.Suspicious ? own ?? Bank.Suspicious : Bank.Lost;
            float volume = cue == AlertCue.Alert ? AudioRules.StingerVolume : cue == AlertCue.Lost ? AudioRules.LostVolume
                : own != null ? AudioRules.NoticeVolume : AudioRules.StingerVolume;
            var weight = cue == AlertCue.Alert ? LineWeight.Warning : LineWeight.News;
            float heard = Heard(volume, d.Position);
            if (!m_Stingers.MayStart(Time.time, d, clip, heard, weight)) return;
            m_Stingers.Start(Time.time, d, clip, StingerGap, heard, weight);
            Sfx.At(clip, d.Position, volume);
        }

        static bool Beeps(Detector d) => d is SecurityCamera or MotionSensor;

        /// <summary>While the siren sounds only one device beeps over it: the one the player hears best.</summary>
        Detector LoudestBeeper()
        {
            Detector best = null;
            float loudest = -1f;
            foreach (var d in Detector.All)
            {
                if (!Beeps(d) || float.IsInfinity(AudioRules.CameraBeepInterval(BeepAwareness(d)))) continue;
                float heard = Heard(AudioRules.CameraBeepVolume, d.Position);
                if (heard > loudest) (loudest, best) = (heard, d);
            }
            return best;
        }

        static float BeepAwareness(Detector d) => AudioRules.BeepAwareness(d.Awareness, d.IsHacked, d.IsScanning);

        /// <summary>How loud a robots' one-shot of this volume from <paramref name="at"/> is at the player's ears.</summary>
        float Heard(float volume, Vector3 at) =>
            AudioRules.Heard(Loudness(volume, Sfx.Group.Robots, at), Vector3.Distance(m_Listener, at), m_Mix.MinDistance, m_Mix.MaxDistance);

        /// <summary>A camera or a motion sensor that is noticing someone beeps faster and faster until it raises the alarm (the sensor rattles).</summary>
        void UpdateCameraBeep(Detector camera, Watched w, AudioClip beep)
        {
            float a = BeepAwareness(camera);
            float interval = AudioRules.CameraBeepInterval(a);
            if (float.IsInfinity(interval)) { w.NextBeep = 0f; return; }
            if (Time.time < w.NextBeep) return;
            if (w.NextBeep > 0f || a > 0.05f)
                Sfx.At(beep, camera.Position, AudioRules.CameraBeepVolume, Sfx.Group.Robots, AudioRules.CameraBeepPitch(a));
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
            if (clip != null) Queue(w, clip, voice is RobotVoice.Spotted or RobotVoice.Chase ? LineWeight.Warning : LineWeight.News);
            if (w.Queued == null || Time.time < w.VoiceFree) return;
            float pitch = own != null ? own.VoicePitch : AudioRules.VoicePitch(robot.Kind);
            if (!TakesTurn(robot, w, Heard(1f, robot.Position), pitch)) return;
            // a player who woke in the nurse's bed hearing voices backwards hears the robots' too
            var me = LocalPlayer;
            Speak(w, PlayAt(w.Queued, robot.Position, 1f, Sfx.Group.Robots, pitch, me != null && me.HearsBackwards, true), 1f);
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
            bool isAside = false;
            if (aside != w.Aside) { w.Aside = aside; w.NextAside = 0f; }
            if (aside != RobotLine.None && line == RobotLine.None)
            {
                // (a line still waiting its turn first: the wait is counted from its end once it has played)
                if (w.NextAside <= 0f) { if (w.Queued == null) w.NextAside = Mathf.Max(Time.time, w.VoiceFree) + lines.NextAside(aside, rng.Value()); }
                else if (Time.time >= w.NextAside && w.Queued == null && Time.time >= w.VoiceFree)
                {
                    line = aside;
                    isAside = true;
                    w.NextAside = 0f; // (the next wait is counted from the end of this line)
                }
            }
            var takes = lines.Of(line);
            if (takes != null && takes.Length > 0)
            {
                w.LastTake ??= NoTakes();
                int k = RobotLineRules.Pick(takes.Length, w.LastTake[(int)line], rng.Value());
                w.LastTake[(int)line] = k;
                if (takes[k] != null) Queue(w, takes[k], isAside ? LineWeight.Aside : line is RobotLine.Spotted or RobotLine.Chase ? LineWeight.Warning : LineWeight.News);
            }
            if (w.Queued == null || Time.time < w.VoiceFree) return;
            float heard = robot.Mouth != null ? robot.Mouth.HeardAt(m_Mix.Robots) : Heard(1f, robot.Position);
            if (!TakesTurn(robot, w, heard, lines.Pitch)) return;
            var me = LocalPlayer;
            bool backwards = me != null && me.HearsBackwards;
            // from its own mouth, placed in the house (walls, room, a real fade); a robot without one — the shared one-shots
            if (robot.Mouth != null) robot.Mouth.Say(w.Queued, lines.Pitch, m_Mix.Robots, backwards);
            else Speak(w, PlayAt(w.Queued, robot.Position, 1f, Sfx.Group.Robots, lines.Pitch, backwards, true), 1f);
            VoiceLines++;
            w.VoiceFree = Time.time + w.Queued.length - 0.1f;
            w.Queued = null;
        }

        static void Queue(Watched w, AudioClip clip, LineWeight weight) => (w.Queued, w.QueuedAt, w.QueuedWeight, w.QueuedHeld) = (clip, Time.time, weight, false);

        /// <summary>
        /// The waiting line may be said now (<see cref="VoiceTurns"/>: one robot at a time, as this player hears them), and
        /// takes the turn; one that waited too long for it is dropped. A warning that has to wait is a «!» at once: a robot that
        /// has seen you is never silent.
        /// </summary>
        bool TakesTurn(RobotController robot, Watched w, float heard, float pitch)
        {
            if (m_Turns.MayStart(Time.time, robot, w.Queued, heard, w.QueuedWeight))
            {
                m_Turns.Start(Time.time, robot, w.Queued, w.Queued.length / Mathf.Max(0.1f, Mathf.Abs(pitch)), heard, w.QueuedWeight);
                return true;
            }
            if (!w.QueuedHeld && w.QueuedWeight == LineWeight.Warning) Stinger(robot, AlertCue.Alert);
            w.QueuedHeld = true;
            if (Time.time - Mathf.Max(w.QueuedAt, w.VoiceFree) > m_Mix.LineWait) w.Queued = null;
            return false;
        }

        /// <summary>
        /// A device's line (the motion sensor's): said at once, over anything — the player must hear a scan begin — its own
        /// earlier line cut; the robots wait for it.
        /// </summary>
        public void SayLine(Detector device, AudioClip clip)
        {
            m_Detectors.TryGetValue(device, out var w);
            if (w != null) Hush(device, w);
            m_Turns.Start(Time.time, device, clip, clip.length, Heard(1f, device.Position), LineWeight.News);
            var source = PlayAt(clip, device.Position, 1f, Sfx.Group.Robots, 1f, false, true);
            if (w != null) Speak(w, source, 1f);
        }

        /// <summary>Cuts the line it is saying.</summary>
        void Hush(Detector d, Watched w)
        {
            m_Turns.Stop(Time.time, d);
            if (Saying(w)) w.Speaking.Stop();
            w.Speaking = null;
            w.Said = null;
        }

        /// <summary>The source it spoke on still plays its line (not taken by another sound since).</summary>
        bool Saying(Watched w) =>
            w.Speaking != null && w.Speaking.isPlaying && w.Speaking.clip == w.Said && m_Speaker.TryGetValue(w.Speaking, out var speaker) && speaker == w;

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
            if (!Saying(w))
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
