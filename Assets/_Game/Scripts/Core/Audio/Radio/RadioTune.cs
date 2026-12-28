using System;
using Stealth.Configs;

namespace Stealth.Audio
{
    /// <summary>
    /// The musical radio: puts whatever pitch is spoken on the next note of a tune. The tune is laid round the speaker's own usual
    /// pitch, moves on only while they speak, and is followed by the next one. The tunes are old enough to be nobody's.
    /// </summary>
    public sealed class RadioTune
    {
        /// <summary>A tune's notes: semitones and beats.</summary>
        static readonly (int note, float beats)[][] Tunes =
        {
            // Korobeiniki (a Russian folk song)
            new[] { (7, 2f), (2, 1f), (3, 1f), (5, 2f), (3, 1f), (2, 1f), (0, 2f), (0, 1f), (3, 1f), (7, 2f), (5, 1f), (3, 1f), (2, 3f), (3, 1f), (5, 2f), (7, 2f), (3, 2f), (0, 2f), (0, 3f) },
            // In the Hall of the Mountain King (Grieg)
            new[] { (0, 1f), (2, 1f), (3, 1f), (5, 1f), (7, 1f), (3, 1f), (7, 2f), (6, 1f), (2, 1f), (6, 2f), (5, 1f), (1, 1f), (5, 2f),
                    (0, 1f), (2, 1f), (3, 1f), (5, 1f), (7, 1f), (3, 1f), (7, 1f), (12, 1f), (10, 1f), (7, 1f), (3, 1f), (7, 1f), (10, 3f) },
            // Ode to Joy (Beethoven)
            new[] { (4, 1f), (4, 1f), (5, 1f), (7, 1f), (7, 1f), (5, 1f), (4, 1f), (2, 1f), (0, 1f), (0, 1f), (2, 1f), (4, 1f), (4, 1.5f), (2, 0.5f), (2, 2f) },
        };

        static readonly float[] s_Middle = Array.ConvertAll(Tunes, MiddleOf); // each tune's middle note, by time

        int m_Tune, m_Note;
        float m_Played;   // beats of the note already sung
        float m_Usual;    // the speaker's usual pitch, log2 Hz (0: not heard yet)

        /// <summary>How many times higher the voice is to be played now.</summary>
        public float Pitch { get; private set; } = 1f;
        /// <summary>The note sung now, semitones over the tune's own middle.</summary>
        public float Note => Tunes[m_Tune][m_Note].note - s_Middle[m_Tune];

        /// <summary><paramref name="seconds"/> of voice at <paramref name="hz"/> (0: no pitch to put anywhere, the last ratio stays).</summary>
        public void Step(float hz, float seconds, RadioSettings s)
        {
            if (hz <= 0f) return;
            float spoken = (float)Math.Log(hz, 2.0);
            m_Usual = m_Usual == 0f ? spoken : m_Usual + (spoken - m_Usual) * Math.Min(1f, seconds / 3f);
            m_Played += seconds / Math.Max(0.05f, s.BeatSeconds);
            while (m_Played >= Tunes[m_Tune][m_Note].beats)
            {
                m_Played -= Tunes[m_Tune][m_Note].beats;
                if (++m_Note < Tunes[m_Tune].Length) continue;
                m_Note = 0;
                m_Tune = (m_Tune + 1) % Tunes.Length;
            }
            float ratio = (float)Math.Pow(2.0, m_Usual + Note / 12f - spoken);
            Pitch = Math.Clamp(ratio, VoiceShifter.LowestPitch, VoiceShifter.HighestPitch);
        }

        public void Clear()
        {
            m_Tune = m_Note = 0;
            m_Played = m_Usual = 0f;
            Pitch = 1f;
        }

        static float MiddleOf((int note, float beats)[] tune)
        {
            float sum = 0f, beats = 0f;
            foreach (var n in tune) { sum += n.note * n.beats; beats += n.beats; }
            return (float)Math.Round(sum / beats);
        }
    }
}
