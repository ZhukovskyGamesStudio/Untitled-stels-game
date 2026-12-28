using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A muddled head, one of the nurse's sedative's after-effects (replicated: append only): the controls lie. The others
    /// are times, not kinds: the room swims round (<see cref="AilmentRules.Spin"/>) and voices are heard backwards
    /// (<see cref="Stealth.Audio.VoiceReverser"/>).
    /// </summary>
    public enum Muddle : byte { None, Inverted, Mirrored }

    /// <summary>The one after-effect a sleeper wakes from the nurse's bed with (<see cref="AilmentRules.WakeWith"/>).</summary>
    public enum Sedation : byte { Muddle, Dizzy, Backwards, Haunted, Colours }

    /// <summary>Tuning of what robots do to a player short of knocking them out (PlayerConfig → Ailments).</summary>
    [System.Serializable]
    public class AilmentSettings
    {
        [Tooltip("Seconds the muddled head lasts after waking in the hospital bed.")]
        public float MuddleTime = 40f;
        [Tooltip("Seconds the room swims round the player after waking in the hospital bed (the view turns by itself).")]
        public float DizzyTime = 30f;
        [Tooltip("How fast the view turns at the height of a wave, degrees per second.")]
        [SerializeField] internal float DizzySpin = 40f;
        [Tooltip("Share of that speed left between two waves (0 — the room stops for a moment, 1 — a steady turn).")]
        [Range(0f, 1f)] [SerializeField] internal float DizzyLull = 0.25f;
        [Tooltip("Seconds from one wave of the spin to the next.")]
        [SerializeField] internal float DizzyWave = 4f;
        [Tooltip("The view leans this far to each side as the room swims, degrees.")]
        [SerializeField] internal float DizzyTilt = 9f;
        [Tooltip("The dizziness dies away over its last seconds.")]
        [SerializeField] internal float DizzyFade = 6f;
        [Tooltip("Seconds voices are heard backwards after waking in the hospital bed — teammates' (how a phrase is cut — Audio → Voice) and the robots' lines.")]
        public float BackwardsTime = 45f;
        [Tooltip("Seconds of the haunted ears after waking in the hospital bed: a ringing hiss, voices, a child's laugh and whispers that are not there, the real world dull (Stealth.Audio.HauntRules).")]
        public float HauntTime = 45f;
        [Tooltip("The haunted ears come on over this many seconds and go over the last this-many-times-two.")]
        [SerializeField] internal float HauntFade = 3f;
        [Tooltip("How dull the world sounds at the height of the haunting: the low-pass at the ears, Hz (22000 — not at all).")]
        [SerializeField] internal float HauntMuffle = 750f;
        [Tooltip("Seconds between two things heard that are not there: the least and the most.")]
        [SerializeField] internal float HauntEveryMin = 2.5f, HauntEveryMax = 7f;
        [Tooltip("How far round the player they seem to be, metres: the least and the most.")]
        [SerializeField] internal float HauntNear = 1.5f, HauntFar = 7f;
        [Tooltip("Loudness of the ears' ringing hiss and of the murmur of people never quite heard, at the height of the haunting.")]
        [Range(0f, 1f)] public float HauntRing = 0.3f, HauntCrowd = 0.35f;
        [Tooltip("Loudness of each voice, laugh or whisper that is not there.")]
        [Range(0f, 1f)] public float HauntVoice = 0.8f;
        [Tooltip("Seconds of the colour-mad eyes after waking in the hospital bed: the house in loud wrong colours, robots looking harmless and teammates like robots in a chase (Stealth.Level.HauntedSight; only on the sleeper's own screen).")]
        public float ColoursTime = 40f;
        [Tooltip("The colour-mad eyes come on over this many seconds and go over the last this-many-times-two.")]
        [SerializeField] internal float ColoursFade = 3f;
        [Tooltip("Seconds of E to tear out of a drone's net.")]
        public float NetHoldTime = 3f;
        [Tooltip("The net falls off by itself after this long, seconds.")]
        public float NetTimeout = 25f;
        [Tooltip("Share of the walking speed left in the polluter's sticky goo.")]
        [Range(0.1f, 1f)] [SerializeField] internal float GooSpeed = 0.45f;
        [Tooltip("How thick the smoke of a smoke machine is to the eye (fog density inside the cloud).")]
        public float SmokeDensity = 0.55f;
        [Tooltip("Seconds a banshee's shriek leaves a player hearing nothing of the game at all: the world, the robots, the team's voices.")]
        public float DeafTime = 5f;
        [Tooltip("Seconds over which hearing then comes back: from a dull far murmur to clear.")]
        [SerializeField] internal float DeafReturn = 7f;
        [Tooltip("How dull the world is as hearing starts to come back (low-pass at the ears, Hz); it opens up to clear over the return.")]
        [SerializeField] internal float DeafMuffle = 300f;
    }

    /// <summary>The rules of a player's ailments (pure, unit tested).</summary>
    public static class AilmentRules
    {
        /// <summary>What the legs do with the keys: inverted — everything backwards; mirrored — left is right.</summary>
        public static Vector2 Move(Vector2 move, Muddle muddle) => muddle switch
        {
            Muddle.Inverted => -move,
            Muddle.Mirrored => new Vector2(-move.x, move.y),
            _ => move,
        };

        /// <summary>The mouse lies too when everything is inverted.</summary>
        public static Vector2 Look(Vector2 look, Muddle muddle) => muddle == Muddle.Inverted ? new Vector2(look.x, -look.y) : look;

        /// <summary>How many after-effects a sleeper can wake with.</summary>
        public const int Sedations = 5;

        /// <summary>
        /// Which one after-effect the <paramref name="wake"/>-th waking of a player (0, 1, 2… in the run) brings: every
        /// round of <see cref="Sedations"/> wakings brings each once, in its own seeded order, and a round never begins with
        /// the one the last ended on — so no two wakings in a row are alike, and a few naps show them all.
        /// </summary>
        public static Sedation WakeWith(int seed, int wake)
        {
            wake = Mathf.Max(0, wake);
            int round = wake / Sedations;
            var order = Round(seed, round);
            if (round > 0 && order[0] == Round(seed, round - 1)[Sedations - 1]) (order[0], order[1]) = (order[1], order[0]);
            return (Sedation)order[wake % Sedations];
        }

        static int[] Round(int seed, int round)
        {
            var order = new int[Sedations];
            for (int i = 0; i < Sedations; i++) order[i] = i;
            var rng = new System.Random(Stealth.Level.LevelRandom.Mix(seed, round, Sedations));
            for (int i = Sedations - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

        /// <summary>Which muddle a sleeper wakes with (by a seeded number).</summary>
        public static Muddle Pick(int seed) => (seed & 1) == 0 ? Muddle.Inverted : Muddle.Mirrored;

        /// <summary>How dizzy now, 0..1: all of it, then dying away over the last <see cref="AilmentSettings.DizzyFade"/> seconds.</summary>
        public static float Dizziness(double now, double until, AilmentSettings s) =>
            until <= now ? 0f : Mathf.Clamp01((float)(until - now) / Mathf.Max(0.01f, s.DizzyFade));

        /// <summary>
        /// How colour-mad the eyes are now, 0..1: coming on over <see cref="AilmentSettings.ColoursFade"/> seconds from the
        /// waking, going over the last twice that (the shaders blend the house's wrong colours in by it).
        /// </summary>
        public static float Colours(double now, double until, AilmentSettings s)
        {
            if (until <= now) return 0f;
            float fade = Mathf.Max(0.01f, s.ColoursFade);
            float left = (float)(until - now), gone = s.ColoursTime - left;
            return Mathf.Clamp01(Mathf.Min(gone / fade, left / (2f * fade)));
        }

        /// <summary>
        /// The room swims round the player: the turn of the view by itself, degrees per second at full dizziness. One way
        /// for the whole spell (which — by the second it ends on), never steady: it surges and nearly stops in waves, so
        /// no steady hand on the mouse cancels it.
        /// </summary>
        public static float Spin(double now, double until, AilmentSettings s)
        {
            float way = ((long)System.Math.Floor(until) & 1) == 0 ? 1f : -1f;
            float wave = 0.5f + 0.5f * Mathf.Sin(Phase(now, s.DizzyWave));
            return way * s.DizzySpin * Mathf.Lerp(s.DizzyLull, 1f, wave);
        }

        /// <summary>The lean of the view to a side as the room swims, degrees at full dizziness (slower than the waves of the spin, out of step with them).</summary>
        public static float Tilt(double now, AilmentSettings s) => s.DizzyTilt * Mathf.Sin(Phase(now, s.DizzyWave * TiltWave));

        /// <summary>The lean's wave is this many of the spin's.</summary>
        const float TiltWave = 1.7f;

        /// <summary>Where in a wave of this many seconds the clock is, radians (the clock is the server's: taken in double).</summary>
        static float Phase(double now, float seconds)
        {
            double wave = System.Math.Max(0.1, seconds);
            return (float)(now % wave / wave * 2.0 * System.Math.PI);
        }

        /// <summary>Share of the speed left: none in a net, a part of it in the goo.</summary>
        public static float Speed(bool goo, bool netted, AilmentSettings s) => netted ? 0f : goo ? s.GooSpeed : 1f;

        /// <summary>
        /// How much of the game a deafened player hears, 0..1 (a banshee's shriek, the user 2026-12-17: «5 seconds he hears
        /// nothing at all, then hearing comes back bit by bit»): nothing until <paramref name="deafUntil"/>, then back over
        /// <see cref="AilmentSettings.DeafReturn"/> — slowly at first, the last of it quicker. A <paramref name="deafUntil"/>
        /// of 0 or less is "never deafened" (the field's start): the server's time begins at 0 when a session is hosted, and
        /// read as a deafness ending then every player came into the camp deaf, hearing coming back over the first seconds.
        /// </summary>
        public static float Hearing(double now, double deafUntil, AilmentSettings s)
        {
            if (deafUntil <= 0.0 || now >= deafUntil + s.DeafReturn) return 1f;
            if (now < deafUntil) return 0f;
            float t = Mathf.Clamp01((float)(now - deafUntil) / Mathf.Max(0.01f, s.DeafReturn));
            return t * t * (3f - 2f * t);
        }

        /// <summary>The low-pass at the ears while hearing comes back: from <see cref="AilmentSettings.DeafMuffle"/> to clear, evenly in octaves.</summary>
        public static float HearingCutoff(float hearing, AilmentSettings s) =>
            Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Clamp(s.DeafMuffle, 20f, Stealth.Audio.HauntRules.Clear)), Mathf.Log(Stealth.Audio.HauntRules.Clear), Mathf.Clamp01(hearing)));
    }

    /// <summary>What hangs in the air where robots left it (saved in prefabs: numbers stay).</summary>
    public enum HazardKind : byte { Smoke = 1, Gas = 2 }

    /// <summary>
    /// The clouds robots leave (pure; the goo is a liquid of its own, <see cref="Stealth.Enemies.GooFlow"/>): the smoke machine's smoke, the exterminator's
    /// laughing gas. Every peer keeps the same list (the server announces each one with its end on the shared clock);
    /// a player asks it what they stand in.
    /// </summary>
    public static class Hazards
    {
        public struct Patch
        {
            public HazardKind Kind { get; init; }
            public Vector3 Position { get; init; }
            public float Radius { get; init; }
            /// <summary>Server time it is gone at.</summary>
            public double Until { get; init; }
        }

        static readonly List<Patch> s_All = new();
        public static readonly Registry<Patch> All = new(s_All);

        /// <summary>How far above or below a patch still counts as in it (one storey apart is out), metres.</summary>
        public const float Height = 2f;

        public static void Add(HazardKind kind, Vector3 position, float radius, double until) =>
            s_All.Add(new Patch { Kind = kind, Position = position, Radius = radius, Until = until });

        public static void Expire(double now)
        {
            // (asked every frame: a loop, not RemoveAll with a lambda that captures the time)
            for (int i = s_All.Count - 1; i >= 0; i--)
                if (s_All[i].Until <= now) s_All.RemoveAt(i);
        }

        public static void Clear() => s_All.Clear();

        /// <summary>A point is in a patch of this kind now.</summary>
        public static bool At(HazardKind kind, Vector3 point, double now)
        {
            foreach (var p in All)
            {
                if (p.Kind != kind || p.Until <= now || Mathf.Abs(point.y - p.Position.y) > Height) continue;
                float dx = point.x - p.Position.x, dz = point.z - p.Position.z;
                if (dx * dx + dz * dz <= p.Radius * p.Radius) return true;
            }
            return false;
        }
    }
}
