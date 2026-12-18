using System;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// What a player's body carries from house to house until it is healed (replicated as one byte: append only). Hurt legs
    /// come from a fall from too high without boots, hurt lungs from passing out in the gas without a gas mask.
    /// </summary>
    [Flags]
    public enum Trauma : byte
    {
        None = 0,
        /// <summary>A fall from too high: slower on foot.</summary>
        Legs = 1,
        /// <summary>Too much gas: a cough now and then that robots hear.</summary>
        Lungs = 2,
    }

    /// <summary>How a cure works on traumas: all of them (the med table, the first-aid kit) or one (a bandage).</summary>
    public enum Cure : byte { All, One }

    /// <summary>Tuning of traumas (PlayerConfig → Traumas).</summary>
    [Serializable]
    public class TraumaSettings
    {
        [Tooltip("Walking and running speed with hurt legs (× the usual). Jumping stays.")]
        [Range(0.3f, 1f)] [SerializeField] internal float LegSpeed = 0.8f;
        [Tooltip("Seconds from one cough to the next with hurt lungs, on average.")]
        [SerializeField] internal float CoughEvery = 15f;
        [Tooltip("Each cough comes up to this many seconds earlier or later than the average (at most 0.45 × the average).")]
        [SerializeField] internal float CoughJitter = 5f;
        [Tooltip("Noise radius of a cough, metres (robots hear it).")]
        public float CoughNoise = 7f;
    }

    /// <summary>
    /// The rules of traumas (pure, unit tested): what gives one, what a cure takes off, what one does to the body. The server
    /// decides them; every peer reads the replicated byte.
    /// </summary>
    public static class TraumaRules
    {
        /// <summary>Every trauma in the order a one-trauma cure takes them off and the HUD lists them.</summary>
        public static readonly Trauma[] All = { Trauma.Legs, Trauma.Lungs };

        public static bool Has(Trauma set, Trauma t) => (set & t) != 0;

        public static int Count(Trauma set)
        {
            int n = 0;
            foreach (var t in All)
                if (Has(set, t)) n++;
            return n;
        }

        /// <summary>A fall that would hurt (<see cref="Stealth.Items.GearRules.Landing"/>): the legs, unless boots are worn.</summary>
        public static Trauma AfterFall(Trauma had, bool boots) => boots ? had : had | Trauma.Legs;

        /// <summary>Passing out in the gas: the lungs, unless a gas mask is worn.</summary>
        public static Trauma AfterGas(Trauma had, bool mask) => mask ? had : had | Trauma.Lungs;

        /// <summary>What is left after a cure: <see cref="Cure.All"/> — nothing, <see cref="Cure.One"/> — all but the first in <see cref="All"/>.</summary>
        public static Trauma Heal(Trauma had, Cure cure)
        {
            if (cure == Cure.All) return Trauma.None;
            foreach (var t in All)
                if (Has(had, t)) return had & ~t;
            return had;
        }

        /// <summary>The share of the usual speed on foot.</summary>
        public static float SpeedScale(Trauma set, TraumaSettings s) => Has(set, Trauma.Legs) ? s.LegSpeed : 1f;

        /// <summary>
        /// Whether a player with hurt lungs coughs in the server time (<paramref name="from"/>, <paramref name="to"/>]: cough k
        /// comes at k × <see cref="TraumaSettings.CoughEvery"/> ± the jitter, the same on every peer for the same
        /// <paramref name="seed"/> (the player's number) — the owner makes the noise, everyone hears the sound.
        /// </summary>
        public static bool Coughs(int seed, double from, double to, TraumaSettings s)
        {
            float every = Mathf.Max(1f, s.CoughEvery);
            float jitter = Mathf.Clamp(s.CoughJitter, 0f, every * 0.45f);
            if (to <= from) return false;
            from = Math.Max(from, to - every); // a long gap (the first frame, a hitch) is one cough at most
            long first = (long)Math.Floor((from - jitter) / every), last = (long)Math.Ceiling((to + jitter) / every);
            for (long k = first; k <= last; k++)
            {
                double at = k * (double)every + CoughShift(seed, k) * jitter;
                if (at > from && at <= to) return true;
            }
            return false;
        }

        /// <summary>Cough <paramref name="k"/>'s shift off the average, −1..1.</summary>
        static float CoughShift(int seed, long k) => (LevelRandom.Mix(seed, Salt.Cough, (int)k) & 0xFFFF) / 32767.5f - 1f;
    }
}
