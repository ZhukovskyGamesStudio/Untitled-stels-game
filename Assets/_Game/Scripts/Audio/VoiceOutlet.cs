using Stealth.Configs;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// One place a player's voice is heard from: a 3D source playing a flat clip, the ring of samples the audio thread
    /// multiplies into it, and how it reaches this player's ears — through the air (<see cref="VoiceAcoustics"/>: distance,
    /// walls, the room's ring) or over the radio everybody carries (<see cref="RadioRules.Receive"/>: from any distance, with
    /// static). <see cref="VoicePlayback"/> has one at the mouth, <see cref="VoiceTwin"/> one more for the echoing radio.
    /// </summary>
    public sealed class VoiceOutlet
    {
        readonly AudioSource m_Source;
        readonly AudioLowPassFilter m_LowPass;
        readonly PlaceAcoustics m_Place; // the walls and the room's ring
        readonly VoiceRing m_Ring;
        readonly RadioStatic m_Static;
        float m_NextAcoustics;
        // what the acoustics last measured, and the gain and muffling gliding towards it (VoiceSettings.Smoothing)
        float m_TargetGain, m_TargetCutoff = 22000f, m_SmoothGain, m_SmoothCutoff = 22000f;
        volatile float m_Gain, m_Noise;
        float m_GainNow; // audio thread

        internal VoiceOutlet(AudioSource source, AudioLowPassFilter lowPass, AudioEchoFilter echo, AudioReverbFilter reverb, int rate)
        {
            m_Source = source;
            m_LowPass = lowPass;
            m_Place = new PlaceAcoustics(echo, reverb);
            m_Ring = new VoiceRing(rate / 2);
            m_Static = new RadioStatic(rate, (uint)source.GetHashCode());
        }

        /// <summary>Samples waiting to be played.</summary>
        internal int Count => m_Ring.Count;

        internal void Write(float[] src, int count) => m_Ring.Write(src, 0, count);

        internal void Play()
        {
            m_Source.enabled = true;
            if (!m_Source.isPlaying) m_Source.Play();
        }

        internal void Stop()
        {
            m_Source.enabled = false; // without the filter that multiplies the voice in, the flat clip would play as is
        }

        /// <summary>Once a frame: how the voice from <paramref name="mouth"/> reaches the ears now.</summary>
        internal void Step(Vector3 mouth, VoiceSettings s, RadioSettings radio, float dt)
        {
            if (Time.unscaledTime >= m_NextAcoustics)
            {
                m_NextAcoustics = Time.unscaledTime + s.AcousticsEvery;
                var ears = AudioDirector.Ears;
                float distance = Vector3.Distance(mouth, ears);
                PlaceAcoustics.Through(mouth, ears, s, out float blocked, out float cutoff);
                var heard = RadioRules.Mix(VoiceAcoustics.DistanceGain(distance, s) * blocked, cutoff, RadioRules.Receive(distance, radio));
                m_TargetGain = heard.Gain * s.Volume * VoicePrefs.Volume;
                m_TargetCutoff = Mathf.Clamp(heard.Cutoff, 10f, 22000f);
                m_Noise = heard.Static * radio.StaticLevel;
                m_Place.Ring(mouth, s);
            }
            // glide to what was measured: stepping behind a wall dulls and quietens the voice smoothly (the cutoff in
            // octaves, as the ear hears it)
            m_SmoothGain = VoiceAcoustics.Follow(m_SmoothGain, m_TargetGain, dt, s.Smoothing);
            m_SmoothCutoff = Mathf.Exp(VoiceAcoustics.Follow(Mathf.Log(m_SmoothCutoff), Mathf.Log(m_TargetCutoff), dt, s.Smoothing));
            m_Gain = m_SmoothGain;
            if (m_LowPass != null) m_LowPass.cutoffFrequency = m_SmoothCutoff;
        }

        /// <summary>
        /// The audio thread: the source plays a constant 1, already panned and spread by Unity; multiplying it by the voice
        /// gives the voice where the speaker stands. Runs before the filters below it on the object.
        /// </summary>
        internal void Fill(float[] data, int channels)
        {
            float target = m_Gain, noise = m_Noise, g = m_GainNow;
            for (int i = 0; i < data.Length; i += channels)
            {
                bool speaking = m_Ring.Read(out float v);
                g += (target - g) * 0.002f; // ~10 ms glide: no clicks when a door closes between us
                v = (v + m_Static.Next(speaking, noise)) * g;
                for (int c = 0; c < channels; c++) data[i + c] *= v;
            }
            m_GainNow = g;
        }
    }
}
