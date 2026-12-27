using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>What the floor's sensors are doing: resting, about to come on, sensing.</summary>
    public enum LiveFloorPhase : byte { Off, Warning, On }

    /// <summary>The beat of a floor of sensors (SensorFloorConfig).</summary>
    [System.Serializable]
    public class LiveFloorSettings
    {
        [Tooltip("The sensors rest this long, seconds: the time to climb down, run to the next piece of furniture and climb up.")]
        public float Off = 2.6f;
        [Tooltip("The last part of the rest: the floor blinks and ticks, it is about to come on, seconds.")]
        public float Warning = 0.8f;
        [Tooltip("The sensors are on this long, seconds: whoever stands on the floor raises the alarm.")]
        public float On = 4f;
        [Tooltip("Lit, but not sensing yet, seconds: a step up begun in time counts (and the network's delay is forgiven).")]
        [SerializeField] internal float Grace = 0.3f;
        [Tooltip("Feet this high over the floor are off it, metres.")]
        public float Height = 0.15f;

        public float Period => Off + On;
    }

    /// <summary>
    /// A floor of sensors (pure): it goes on and off by the house's shared clock, the same on every peer, and feels whoever
    /// stands on it while it is on — not one on the furniture.
    /// </summary>
    public static class LiveFloorRules
    {
        /// <summary>The phase at this moment, how far through it (0..1), and the seconds since it began.</summary>
        public static (LiveFloorPhase phase, float share, float since) At(double clock, LiveFloorSettings s)
        {
            float t = (float)(clock % s.Period);
            if (t < 0f) t += s.Period;
            float rest = s.Off - s.Warning;
            if (t < rest) return (LiveFloorPhase.Off, t / Mathf.Max(rest, 1e-3f), t);
            if (t < s.Off) return (LiveFloorPhase.Warning, (t - rest) / Mathf.Max(s.Warning, 1e-3f), t - rest);
            return (LiveFloorPhase.On, (t - s.Off) / Mathf.Max(s.On, 1e-3f), t - s.Off);
        }

        /// <summary>It feels a foot now.</summary>
        public static bool Feels(double clock, LiveFloorSettings s)
        {
            var (phase, _, since) = At(clock, s);
            return phase == LiveFloorPhase.On && since >= s.Grace;
        }

        /// <summary>Feet at this height stand on a floor at that one.</summary>
        public static bool Stands(float feet, float floor, LiveFloorSettings s) => feet - floor < s.Height && feet - floor > -0.3f;

        /// <summary>How brightly it shows (0 dark … 1 full): it leaps up as it comes on, throbs in the warning, dies away after.</summary>
        public static float Glow(double clock, LiveFloorSettings s)
        {
            var (phase, share, since) = At(clock, s);
            return phase switch
            {
                LiveFloorPhase.On => 1f,
                // three blinks, each brighter
                LiveFloorPhase.Warning => (0.15f + 0.45f * share) * (0.5f - 0.5f * Mathf.Cos(share * 3f * 2f * Mathf.PI)),
                _ => Mathf.Clamp01(1f - since / 0.35f),
            };
        }
    }
}
