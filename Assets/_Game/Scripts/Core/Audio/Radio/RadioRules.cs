using System;
using Stealth.Configs;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>How a radio is received at some distance: loudness, the highest frequency left, and how much static there is (0..1).</summary>
    public readonly struct RadioReception
    {
        public readonly float Gain, Cutoff, Static;
        public RadioReception(float gain, float cutoff, float noise) { Gain = gain; Cutoff = cutoff; Static = noise; }
    }

    /// <summary>
    /// The rules of the players' radios (pure): which are open at a level of the radio station, how one is received at a
    /// distance, how the drifting one wanders, where the echoing one is heard from as well.
    /// </summary>
    public static class RadioRules
    {
        public const int Count = 5;

        /// <summary>How many radios are open at this level of the station: the first always, one more with each level.</summary>
        public static int OpenAt(int level) => Mathf.Clamp(1 + level, 1, Count);

        /// <summary>The radio a request may really have: an unknown or a closed one becomes <paramref name="now"/>.</summary>
        public static RadioKind Allowed(int asked, RadioKind now, int level) =>
            asked >= 0 && asked < OpenAt(level) ? (RadioKind)asked : now;

        public static string NameKey(RadioKind kind) => "radio." + kind.ToString().ToLowerInvariant();
        /// <summary>What is wrong with it, in a sentence.</summary>
        public static string EffectKey(RadioKind kind) => NameKey(kind) + ".effect";

        /// <summary>The radio changes how the voice itself sounds: its playback goes through a <see cref="VoiceShifter"/>.</summary>
        public static bool Bends(RadioKind kind) => kind is RadioKind.Drift or RadioKind.Music;

        /// <summary>A voice over the radio from this far: heard at any distance, quieter, duller and noisier the further.</summary>
        public static RadioReception Receive(float distance, RadioSettings s)
        {
            float q = Mathf.Max(0f, distance) / Mathf.Max(0.1f, s.NearDistance);
            float gain = Mathf.Max(s.Quietest, s.Loudest * Mathf.Pow(1f + q * q, -0.5f * s.Rolloff));
            float noise = Mathf.InverseLerp(s.StaticFrom, s.StaticFull, distance);
            noise = Mathf.Sqrt(noise); // (it is heard growing at once, not only at the far end)
            float cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(s.ClearCutoff), Mathf.Log(s.WorstCutoff), noise));
            return new RadioReception(gain, cutoff, noise);
        }

        /// <summary>
        /// What reaches the ears: the voice itself through the air (its gain and muffling), or the radio where that is louder;
        /// the clearer of the two bands, and static only as far as the radio is what is heard.
        /// </summary>
        public static RadioReception Mix(float airGain, float airCutoff, RadioReception radio)
        {
            float share = radio.Gain <= 0f ? 0f : Mathf.Clamp01(2f - airGain / radio.Gain); // the air twice as loud: no static at all
            return new RadioReception(Mathf.Max(airGain, radio.Gain), Mathf.Max(airCutoff, radio.Cutoff), radio.Static * share);
        }

        /// <summary>
        /// The drifting radio at this moment of the shared time: pitch and speed as ratios. Two slow waves, so it does not
        /// repeat itself; each player's radio is at its own place of them.
        /// </summary>
        public static (float pitch, float tempo) Drift(double time, ulong player, RadioSettings s)
        {
            double phase = player % 97 * 1.7, turn = 2.0 * Math.PI * time / Math.Max(1f, s.DriftPeriod);
            float Wave(double at)
            {
                float x = (float)(0.7 * Math.Sin(at) + 0.3 * Math.Sin(at * 2.37 + 1.0));
                return Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.7f); // it lingers at the ends: the middle is a healthy radio
            }
            float pitch = Mathf.Pow(2f, s.DriftSemitones * Wave(turn + phase) / 12f);
            float tempo = Mathf.Pow(1f + s.DriftSpeed, Wave(turn * 0.77 + phase + 2.0));
            return (pitch, tempo);
        }

        /// <summary>
        /// The speed really played with <paramref name="held"/> seconds of the voice waiting: it cannot be hurried when
        /// nothing waits, and is not slowed any more when it has fallen behind enough.
        /// </summary>
        public static float Pace(float tempo, float held, RadioSettings s)
        {
            if (tempo > 1f && held < 0.05f) return 1f;
            if (tempo < 1f && held > s.DriftBehind) return 1f;
            return tempo;
        }

        /// <summary>Which of a house's rooms the echoing radio is heard from as well: one for the whole house, the same on every peer.</summary>
        public static int EchoRoom(int houseSeed, ulong player, int rooms) =>
            rooms <= 0 ? -1 : (Stealth.Level.LevelRandom.Mix(houseSeed, Stealth.Level.Salt.RadioEcho, (int)(player % 9973)) & int.MaxValue) % rooms;
    }
}
