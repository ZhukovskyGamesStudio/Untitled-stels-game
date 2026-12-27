using Stealth.Configs;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Audio
{
    public enum MusicTrack : byte { None, Menu, Explore, Chase }

    /// <summary>What a mobile robot says when its state changes.</summary>
    public enum RobotVoice : byte { None, Spotted, Chase, Lost, Eliminated }

    /// <summary>What a detector's change of alertness sounds like.</summary>
    public enum AlertCue : byte { None, Suspicious, Alert, Lost }

    /// <summary>
    /// How a robot's step sounds, by its size, weight and threat: the guard its own; the red ones heavy; the seismic a
    /// floor-shaking stomp; the green and the small ones light; the spider a claw's tick; the rest the common robot step.
    /// </summary>
    public enum RobotStepSound : byte { Walker, Guard, Heavy, Stomp, Light, Spider }

    /// <summary>What one of the shared world voices is doing as a new sound looks for one: and how loud it is to the player.</summary>
    public readonly struct VoiceUse
    {
        public readonly bool Busy;
        public readonly float Heard;
        public VoiceUse(bool busy, float heard) => (Busy, Heard) = (busy, heard);
    }

    /// <summary>Decisions of the sound director (pure, unit tested).</summary>
    public static class AudioRules
    {
        /// <summary>
        /// A motor loop that sounds only while its robot moves (the nurse's wheel and clanking parts): silent standing,
        /// louder and faster with speed — full volume and pitch <paramref name="fastPitch"/> at <paramref name="fullSpeed"/>
        /// m/s and over, pitch <paramref name="slowPitch"/> as it starts to roll.
        /// </summary>
        public static (float volume, float pitch) MovingLoop(float speed, float fullSpeed, float slowPitch = 0.75f, float fastPitch = 1.2f)
        {
            float k = fullSpeed > 0f ? Mathf.Clamp01(speed / fullSpeed) : 0f;
            return (k, Mathf.Lerp(slowPitch, fastPitch, k));
        }

        // Levels measured on the clips (loudest 20 % of 50 ms windows): the "?"/"!" stingers are ~-4 dB, the robot
        // voices ~-15 dB, steps ~-14 dB. The stingers are played lower so the voice phrase is what you hear.
        /// <summary>Volume of the "!" stinger of devices (an alarm raised: it must be heard over the rest).</summary>
        public const float StingerVolume = 0.35f;
        /// <summary>
        /// Volume of a device's own «noticing» cue (SoundBank.Notice). The cues are made equally loud by ear (-14 dBFS in
        /// their loudest fifth, generate_sounds.py to_level), so one volume for all: ~-18 dB at the source, between a
        /// camera's beep (-16) and the robots' steps (-20). The play of 2026-12-17: the old common «?» blip was -16 dB and
        /// the same for every device.
        /// </summary>
        public const float NoticeVolume = 0.6f;
        /// <summary>Volume of the «lost» stinger: news of nothing to do, played under the rest (the sound pass of 2026-12-18).</summary>
        public const float LostVolume = 0.22f;
        /// <summary>Volume of the power-down of a hacked robot / device.</summary>
        public const float HackedVolume = 0.45f;
        /// <summary>Volume of a camera's beeping while it notices someone.</summary>
        public const float CameraBeepVolume = 0.5f;


        /// <summary>
        /// The camp's chime (a building grew): in the camp, when the board has more «new» stickers than a moment ago — on
        /// coming (back) into the camp with something new, or when a level rises while there (on a client the host's camp
        /// arriving a moment late counts as that too). Nothing new, or out of the camp: silence.
        /// </summary>
        public static bool CampChime(bool wasInCamp, bool inCamp, int lastNew, int nowNew) => inCamp && nowNew > (wasInCamp ? lastNew : 0);

        /// <summary>Menu music outside a game; in a game — exploring, or the chase track while in danger and a bit after.</summary>
        public static MusicTrack ChooseMusic(bool inGame, float secondsSinceDanger, float chaseHold, bool levelMusic = true) =>
            !inGame ? MusicTrack.Menu : !levelMusic ? MusicTrack.None : secondsSinceDanger <= chaseHold ? MusicTrack.Chase : MusicTrack.Explore;

        /// <summary>The step a robot of this kind makes (play of P47: every walking robot sounded the same).</summary>
        public static RobotStepSound StepOf(Stealth.Level.RobotKind kind) => kind switch
        {
            Stealth.Level.RobotKind.Guard => RobotStepSound.Guard,
            Stealth.Level.RobotKind.Gunner or Stealth.Level.RobotKind.Maniac or Stealth.Level.RobotKind.Driller
                or Stealth.Level.RobotKind.Exterminator or Stealth.Level.RobotKind.Banshee => RobotStepSound.Heavy,
            Stealth.Level.RobotKind.Thumper => RobotStepSound.Stomp,
            Stealth.Level.RobotKind.Spider => RobotStepSound.Spider,
            Stealth.Level.RobotKind.Repairman or Stealth.Level.RobotKind.Mimic or Stealth.Level.RobotKind.Worker or Stealth.Level.RobotKind.Warden
                or Stealth.Level.RobotKind.Smoker or Stealth.Level.RobotKind.Polluter or Stealth.Level.RobotKind.Listener => RobotStepSound.Light,
            _ => RobotStepSound.Walker,
        };

        /// <summary>
        /// Each walking kind's own step: the pitch its family's takes play at (the play of 2026-12-17: one robot's steps
        /// could not be told from another's) — the tripod's thin tubes tap high, the gunner's weight lands low, the maniac
        /// a quick sharp heel; a little random spread on top of it (<see cref="StepSpread"/>).
        /// </summary>
        public static float StepPitch(Stealth.Level.RobotKind kind) => kind switch
        {
            Stealth.Level.RobotKind.Listener => 1.45f,
            Stealth.Level.RobotKind.Repairman => 1.2f,
            Stealth.Level.RobotKind.Mimic => 0.82f,
            Stealth.Level.RobotKind.Gunner => 0.8f,
            Stealth.Level.RobotKind.Maniac => 1.12f,
            Stealth.Level.RobotKind.Thumper => 0.9f,
            _ => 1f,
        };

        /// <summary>A step's pitch varies this much either side of its kind's (no two steps the same).</summary>
        public const float StepSpread = 0.05f;

        /// <summary>How loud a robot's step is played: the heavier and the more dangerous, the louder.</summary>
        public static float StepVolume(RobotStepSound step) => step switch
        {
            RobotStepSound.Stomp => 0.85f,
            RobotStepSound.Heavy => 0.75f,
            RobotStepSound.Guard => 0.7f, // (0.6 hid under a hum and a sweeper 4 m off — mix_report.py)
            RobotStepSound.Light => 0.42f,
            RobotStepSound.Spider => 0.35f,
            _ => 0.6f,
        };

        /// <summary>How loud one stitch of the spider's needle is at so many stitches a second: a tick as it crawls, a chatter as it rushes at someone.</summary>
        public static float StitchVolume(float rate) => Mathf.Lerp(0.22f, 0.6f, Mathf.InverseLerp(2f, 11f, rate));

        /// <summary>Rungs of a ladder are this far apart, metres: robots hear a noise on each (people hear the climber's own feet and hands: ClimbRules.Contacts).</summary>
        public const float RungSpacing = 0.3f;

        /// <summary>
        /// Rungs passed by a climb of <paramref name="dy"/> metres, up or down: the height carried over from before is
        /// added, what is left of a rung is kept for the next call (hanging still passes none).
        /// </summary>
        public static int Rungs(ref float carried, float dy, float spacing = RungSpacing)
        {
            carried += Mathf.Abs(dy);
            int n = Mathf.FloorToInt(carried / spacing);
            carried -= n * spacing;
            return Mathf.Min(n, 3); // (a teleport is no drum roll)
        }

        /// <summary>Seconds between footsteps at <paramref name="speed"/> m/s; infinity when standing.</summary>
        public static float StepInterval(float speed, float stepLength) =>
            speed < StepMinSpeed ? float.PositiveInfinity : Mathf.Clamp(stepLength / speed, 0.18f, 0.9f);

        /// <summary>Slower than this (m/s) a body is shifting on the spot: its feet are not heard.</summary>
        public const float StepMinSpeed = 0.6f;

        public static float StepVolume(float speed, bool crouching, AudioMix mix) =>
            crouching ? mix.CrouchStep : speed >= mix.RunSpeed ? mix.RunStep : mix.WalkStep;

        /// <summary>
        /// A step's loudness for what it lands on: the squelch of water (<see cref="AudioMix.WetStep"/>) and the ring of
        /// metal — a grating, a duct (<see cref="AudioMix.MetalStep"/>) — are quieter than the rest.
        /// </summary>
        public static float SurfaceVolume(StepSurface surface, AudioMix mix) => surface switch
        {
            StepSurface.Wet => mix.WetStep,
            StepSurface.Metal => mix.MetalStep,
            _ => 1f,
        };

        /// <summary>0 calm, 1 suspicious / investigating, 2 chasing / alarmed.</summary>
        public static int AlertLevel(float awareness, bool investigating, bool chasing) =>
            chasing || awareness >= 0.999f ? 2 : investigating || awareness >= 0.35f ? 1 : 0;

        /// <summary>
        /// «Обнаружен нарушитель» on noticing, «Веду преследование» when the chase starts, «Нарушитель потерян» when it gives up,
        /// «Нарушитель устранён» when it has knocked its target down.
        /// </summary>
        public static RobotVoice Voice(RobotState from, RobotState to) =>
            from == to ? RobotVoice.None
            : to == RobotState.Alerted ? RobotVoice.Spotted
            : to == RobotState.Chase ? RobotVoice.Chase
            : from == RobotState.Chase && to == RobotState.Investigate ? RobotVoice.Lost
            : from == RobotState.Chase && to == RobotState.Patrol ? RobotVoice.Eliminated // its target is lying on the floor
            : RobotVoice.None;

        /// <summary>
        /// A robot of this kind's voice line for a change of state: the guards' lines (<see cref="Voice(RobotState, RobotState)"/>)
        /// for every kind but the salesman — a renegade that talks its own talk never calls out «Обнаружен нарушитель» — and the
        /// listener, which only listens: it says nothing.
        /// </summary>
        public static RobotVoice Voice(Level.RobotKind kind, RobotState from, RobotState to) =>
            kind is Level.RobotKind.Salesman or Level.RobotKind.Listener ? RobotVoice.None : Voice(from, to);

        /// <summary>
        /// A camera noticing someone beeps: slow at first, faster and faster as its suspicion fills (a second apart
        /// at the start, a rapid trill just before the alarm). Infinity when it notices nobody.
        /// </summary>
        public static float CameraBeepInterval(float awareness) =>
            awareness < 0.05f || awareness >= 0.999f ? float.PositiveInfinity : Mathf.Lerp(0.9f, 0.07f, Mathf.Pow(awareness, 0.8f));

        /// <summary>The beep rises in pitch as it speeds up.</summary>
        public static float CameraBeepPitch(float awareness) => Mathf.Lerp(0.9f, 1.35f, Mathf.Clamp01(awareness));

        /// <summary>
        /// The share of a sound that gets through the floors between the source and the listener: 1 on the same floor,
        /// <paramref name="throughFloor"/> per slab in between (heights measured from the floor of the house).
        /// </summary>
        public static float FloorFactor(float listenerY, float sourceY, float throughFloor)
        {
            int a = Mathf.FloorToInt((listenerY + 0.2f) / Stealth.Level.LevelMetrics.FloorHeight);
            int b = Mathf.FloorToInt((sourceY + 0.2f) / Stealth.Level.LevelMetrics.FloorHeight);
            return Mathf.Pow(Mathf.Clamp01(throughFloor), Mathf.Abs(a - b));
        }

        /// <summary>Every kind of robot speaks in its own voice: the same phrases, pitched to its size.</summary>
        public static float VoicePitch(Stealth.Level.RobotKind kind) => kind switch
        {
            Stealth.Level.RobotKind.Thumper => 0.84f,
            Stealth.Level.RobotKind.Listener => 0.92f,
            Stealth.Level.RobotKind.Worker => 1.2f,
            Stealth.Level.RobotKind.Sweeper => 1.26f,
            Stealth.Level.RobotKind.Drone => 1.32f,
            _ => 1f,
        };

        /// <summary>How loud a world sound is at the listener: its volume by the sources' linear fade from <paramref name="min"/> to <paramref name="max"/> metres.</summary>
        public static float Heard(float volume, float distance, float min, float max) =>
            volume * (1f - Mathf.InverseLerp(min, Mathf.Max(min + 0.01f, max), distance));

        /// <summary>
        /// Which shared voice a new sound takes: a free one, the search starting at <paramref name="next"/>; with none free the
        /// quietest to the player gives way. (What is spoken does not play on them: every speaker has its own mouth.)
        /// </summary>
        public static int PickVoice(VoiceUse[] voices, int next)
        {
            int quietest = 0;
            for (int i = 0; i < voices.Length; i++)
            {
                int k = (next + i) % voices.Length;
                if (!voices[k].Busy) return k;
                if (i == 0 || voices[k].Heard < voices[quietest].Heard) quietest = k;
            }
            return quietest;
        }

        /// <summary>
        /// The announcement is one voice, not a choir: only the loudspeaker heard best where the player stands sounds.
        /// Another takes it over when clearly louder, so it does not flutter halfway between two.
        /// </summary>
        public static bool SpeakerPasses(float sounding, float other, AudioMix mix) => other > 0f && other >= sounding * mix.SpeakerTakesOver;

        /// <summary>
        /// How sure a device sounds for its beeping: a motion sensor that scans has made up its mind to look — its spoken
        /// line is the sound of that step, not the trill before an alarm.
        /// </summary>
        public static float BeepAwareness(float awareness, bool hacked, bool scanning) => hacked || scanning ? 0f : awareness;

        public static AlertCue Cue(int from, int to) =>
            to > from ? (to == 2 ? AlertCue.Alert : AlertCue.Suspicious) : to == 0 && from > 0 ? AlertCue.Lost : AlertCue.None;
    }

    /// <summary>The voices of people: a player in the laughing gas, the hostage (pure).</summary>
    public static class PeopleSounds
    {
        /// <summary>
        /// The recorded voice's pitch for a person (pure): one man's coughs and groans, higher for a woman — by the form of
        /// the look the player made, or, untouched, by the template person (higher for the tester and the designer).
        /// </summary>
        public static float VoicePitch(Stealth.Player.HumanLook look, Stealth.Player.Department who) =>
            look.Custom ? 0.96f + 0.26f * Stealth.Player.HumanLookRules.Get(look, Stealth.Player.HumanLookRules.Sex) : VoicePitch(who);

        /// <summary>
        /// The hostage's voice (pure): the one recorded voice pitched by the person it was made as — a woman's higher
        /// (1.16 … 1.30), a man's deeper (0.84 … 0.98), a little different each time by <paramref name="roll"/> 0 … 1.
        /// </summary>
        public static float HostagePitch(Stealth.Player.HumanLook look, float roll)
        {
            float woman = Stealth.Player.HumanLookRules.Get(look, Stealth.Player.HumanLookRules.Sex);
            float low = woman >= 0.5f ? 1.16f : 0.84f;
            return low + 0.14f * Mathf.Clamp01(roll);
        }

        /// <summary>The voice's pitch of a template person.</summary>
        public static float VoicePitch(Stealth.Player.Department who) => who switch
        {
            Stealth.Player.Department.Qa => 1.2f,
            Stealth.Player.Department.Sysadmin => 0.92f,
            Stealth.Player.Department.Designer => 1.24f,
            _ => 1f,
        };

        /// <summary>
        /// A player in the gas: <paramref name="share"/> of the way to passing out, coughing from <paramref name="laughAt"/>.
        /// First heavy breathing, then the coughing — a couple, hard ones, a fit — ever louder and more often.
        /// <c>clip</c> −2 silence, −1 a breath, 0..2 a cough; <c>gap</c> the pause after it (seconds).
        /// </summary>
        public static (int clip, float volume, float gap) Gas(float share, float laughAt)
        {
            if (share <= 0.04f) return (-2, 0f, 1f);
            laughAt = Mathf.Clamp(laughAt, 0.05f, 0.95f);
            if (share < laughAt)
            {
                float b = share / laughAt;
                return (-1, 0.3f + 0.45f * b, Mathf.Lerp(0.9f, 0.25f, b));
            }
            float t = Mathf.Clamp01((share - laughAt) / (1f - laughAt));
            int level = t < 0.34f ? 0 : t < 0.7f ? 1 : 2;
            return (level, 0.45f + 0.55f * t, Mathf.Lerp(1.6f, 0.2f, t));
        }

        /// <summary>How near the hostage must be (and in plain sight) to call to a player, metres.</summary>
        public const float HostageReach = 11f;

        /// <summary>The hostage speaks now: a player sees it close enough and its last line has had time to sink in.</summary>
        public static bool HostageSpeaks(float distance, bool inSight, float now, float next) => inSight && distance <= HostageReach && now >= next;

        /// <summary>
        /// Which line next (0 "help!", 1 "the guard has the key", 2 "get me out", 3 "quiet", 4 "hurry"): the call for help
        /// first; then the key while nobody carries it, the others at random, never the same twice in a row.
        /// </summary>
        public static int HostageLine(int said, int last, bool keyHeld, int roll)
        {
            if (said == 0) return 0;
            int[] pool = keyHeld ? new[] { 2, 3, 4 } : new[] { 1, 1, 2, 3, 4 };
            int k = Mathf.Abs(roll) % pool.Length;
            for (int step = 0; step < pool.Length; step++)
                if (pool[(k + step) % pool.Length] != last) return pool[(k + step) % pool.Length];
            return pool[k];
        }
    }

    /// <summary>What a body's vertical motion just did, for its jump and landing sounds.</summary>
    public enum AirEvent { None, Jump, Land }

    /// <summary>
    /// Jumps and landings from a body's height alone (pure; every peer sees only the replicated position): a jump is a
    /// climb that lasts, a fall is a drop that lasts, a landing ends a flight that lasted. A step up onto a desk or a
    /// stair (the controller lifts the body in one frame) and the jitter on a piece of furniture's edge are none of them —
    /// they sounded as a jump and a thud every time a player climbed on furniture or stepped off it. Nor is a run up or
    /// down a staircase: as steep as a jump, but the floor stays under the feet. Taken for a flight, it silenced the steps,
    /// and one that ended at the top, never coming down, silenced them until the next drop.
    /// </summary>
    public sealed class AirState
    {
        /// <summary>Climbing or dropping must last this long to count (a step-up is one or two frames).</summary>
        public const float Hold = 0.08f;
        /// <summary>A flight shorter than this lands without a sound.</summary>
        public const float MinFlight = 0.18f;
        const float Rise = 1.8f, Drop = -2.5f, Still = 0.6f;
        /// <summary>A flight ends on a floor this long under the feet (a jump up onto a desk passes over its edge quicker), or this long level with none found.</summary>
        const float Stood = 0.55f, Level = 0.3f;
        /// <summary>The floor must be gone from under the feet this long too (a gap between two stairs is not a flight).</summary>
        const float Gone = 0.05f;
        /// <summary>Feet no higher than this over a floor stand on it: a stair's step (a jump is past it before <see cref="Hold"/>).</summary>
        public const float NearFloor = Stealth.Level.LevelMetrics.FloorHeight / 2f / Stealth.Level.LevelMetrics.StepsPerFlight + 0.04f;

        public bool Airborne { get; private set; }
        float m_Rising, m_Dropping, m_FlightStart, m_Still, m_Stood, m_Off;
        bool m_Fell; // came down during this flight (the top of a jump is still too, but not a landing)

        /// <summary>
        /// One frame: <paramref name="vy"/> the vertical speed this frame (m/s), <paramref name="now"/> the time,
        /// <paramref name="onFloor"/> — a floor within <see cref="NearFloor"/> under the feet.
        /// </summary>
        public AirEvent Step(float vy, float dt, float now, bool onFloor = false)
        {
            m_Stood = onFloor ? m_Stood + dt : 0f;
            m_Off = onFloor ? 0f : m_Off + dt;
            m_Rising = vy > Rise ? m_Rising + dt : 0f;
            m_Dropping = vy < Drop ? m_Dropping + dt : 0f;
            if (!Airborne)
            {
                if (m_Off < Gone) return AirEvent.None;
                if (m_Rising >= Hold) { Airborne = true; m_Fell = false; m_FlightStart = now - m_Rising; m_Still = 0f; return AirEvent.Jump; }
                if (m_Dropping >= Hold) { Airborne = true; m_Fell = true; m_FlightStart = now - m_Dropping; m_Still = 0f; }
                return AirEvent.None;
            }
            if (vy < -1f) m_Fell = true;
            // down again: the height has stopped changing for a couple of frames after coming down
            m_Still = Mathf.Abs(vy) < Still ? m_Still + dt : 0f;
            if (!(m_Fell && m_Still >= 0.03f) && m_Stood < Stood && m_Still < Level) return AirEvent.None;
            Airborne = false;
            m_Rising = m_Dropping = 0f;
            return now - m_FlightStart >= MinFlight ? AirEvent.Land : AirEvent.None;
        }
    }
}
