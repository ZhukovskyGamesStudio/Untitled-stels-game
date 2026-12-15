using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>A thing the haunted ears hear that is not there.</summary>
    public enum HauntKind : byte { Child, Giggle, Laugh, Whisper, Breath }

    /// <summary>
    /// The haunted ears, one of the nurse's sedative's after-effects (pure): for a while the player hears a ringing hiss
    /// and a murmur of people never quite heard, now and then a child's voice, a giggle, a laugh, a whisper or a breath
    /// from somewhere round them, while the real world goes dull. Only the haunted player's own peer hears any of it.
    /// </summary>
    public static class HauntRules
    {
        /// <summary>The low-pass at the ears when nothing is wrong, Hz.</summary>
        public const float Clear = 22000f;

        /// <summary>
        /// How haunted now, 0..1: it comes on over <see cref="AilmentSettings.HauntFade"/> seconds from the spell's start
        /// (<paramref name="until"/> − <see cref="AilmentSettings.HauntTime"/>) and goes over the last two fades.
        /// </summary>
        public static float Strength(double now, double until, AilmentSettings s)
        {
            if (until <= now) return 0f;
            float fade = Mathf.Max(0.01f, s.HauntFade);
            float left = (float)(until - now), gone = s.HauntTime - left;
            return Mathf.Clamp01(Mathf.Min(gone / fade, left / (2f * fade)));
        }

        /// <summary>The low-pass at the ears for this much haunting: from clear down to the muffle, evenly to the ear (in octaves).</summary>
        public static float Cutoff(float strength, AilmentSettings s) =>
            Mathf.Exp(Mathf.Lerp(Mathf.Log(Clear), Mathf.Log(Mathf.Clamp(s.HauntMuffle, 20f, Clear)), Mathf.Clamp01(strength)));

        /// <summary>Seconds to the next thing heard.</summary>
        public static float NextDelay(System.Random rng, AilmentSettings s) => rng.Range(s.HauntEveryMin, Mathf.Max(s.HauntEveryMin, s.HauntEveryMax));

        // how often each comes: whispers most, a breath least
        static readonly int[] Weights = { 3, 3, 2, 4, 1 };

        /// <summary>What is heard next: by weight, never the same kind twice running.</summary>
        public static HauntKind Pick(System.Random rng, HauntKind last)
        {
            int total = 0;
            for (int i = 0; i < Weights.Length; i++) if (i != (int)last) total += Weights[i];
            int roll = rng.Next(total);
            for (int i = 0; i < Weights.Length; i++)
            {
                if (i == (int)last) continue;
                if (roll < Weights[i]) return (HauntKind)i;
                roll -= Weights[i];
            }
            return HauntKind.Whisper;
        }

        /// <summary>Where it seems to come from, off the ears: any way round, between near and far, about head height (a whisper is always near).</summary>
        public static Vector3 Offset(System.Random rng, HauntKind kind, AilmentSettings s)
        {
            float angle = rng.Range(0f, 2f * Mathf.PI);
            float far = kind is HauntKind.Whisper or HauntKind.Breath ? Mathf.Min(s.HauntFar, s.HauntNear + 0.5f) : s.HauntFar;
            float d = rng.Range(Mathf.Min(s.HauntNear, far), far);
            return new Vector3(Mathf.Cos(angle) * d, rng.Range(-0.4f, 0.3f), Mathf.Sin(angle) * d);
        }
    }
}
