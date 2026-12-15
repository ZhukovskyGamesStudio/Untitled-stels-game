using System;

namespace Stealth.Audio
{
    /// <summary>
    /// Turns a voice round for a listener who hears backwards (the nurse's sedative): what the speaker says is held
    /// until they pause, or have gone on for a whole phrase, and is then given out from its end to its start. One phrase
    /// plays while the next is collected, so a listener hears everything, a phrase late and the wrong way round. The ends
    /// of a phrase fade, so a cut in the middle of a word makes no click. Main thread only.
    /// </summary>
    public sealed class VoiceReverser
    {
        /// <summary>Seconds of one phrase it can hold (a longer one is cut there).</summary>
        public const float MaxSeconds = 5f;
        /// <summary>The ends of a phrase fade over this long, seconds.</summary>
        const float FadeSeconds = 0.008f;

        readonly int m_Rate;
        float[] m_Held, m_Out;
        int m_HeldCount, m_OutLeft;
        float m_Quiet;
        bool m_Fed;

        /// <param name="rate">Samples a second of what it is fed.</param>
        public VoiceReverser(int rate)
        {
            m_Rate = Math.Max(1, rate);
            int capacity = (int)(m_Rate * MaxSeconds);
            m_Held = new float[capacity];
            m_Out = new float[capacity];
        }

        /// <summary>Samples of the phrase being collected.</summary>
        public int Held => m_HeldCount;
        /// <summary>Samples of the turned phrase not yet given out.</summary>
        public int Pending => m_OutLeft;

        /// <summary>The speaker's next samples, in the order they were said (what does not fit is lost).</summary>
        public void Feed(float[] src, int offset, int count)
        {
            if (count <= 0) return;
            m_Fed = true;
            int n = Math.Min(count, m_Held.Length - m_HeldCount);
            Array.Copy(src, offset, m_Held, m_HeldCount, n);
            m_HeldCount += n;
        }

        /// <summary>
        /// Once a frame, after feeding: the phrase collected so far is turned round when the last one has played out and
        /// the speaker has been quiet for <paramref name="pause"/> seconds or has said <paramref name="phrase"/> seconds.
        /// </summary>
        public void Tick(float dt, float phrase, float pause)
        {
            m_Quiet = m_Fed ? 0f : m_Quiet + dt;
            m_Fed = false;
            if (m_OutLeft > 0 || m_HeldCount == 0) return;
            int full = Math.Min(m_Held.Length, (int)(Math.Max(0.1f, phrase) * m_Rate));
            if (m_Quiet < pause && m_HeldCount < full) return;
            (m_Held, m_Out) = (m_Out, m_Held);
            m_OutLeft = m_HeldCount;
            m_HeldCount = 0;
            int fade = Math.Min((int)(FadeSeconds * m_Rate), m_OutLeft / 2);
            for (int i = 0; i < fade; i++)
            {
                float k = (i + 1f) / (fade + 1f);
                m_Out[i] *= k;
                m_Out[m_OutLeft - 1 - i] *= k;
            }
        }

        /// <summary>The next samples of the turned phrase, its end first; how many were given.</summary>
        public int Read(float[] dst, int offset, int count)
        {
            int n = Math.Min(count, m_OutLeft);
            for (int i = 0; i < n; i++) dst[offset + i] = m_Out[--m_OutLeft];
            return n;
        }

        /// <summary>Forgets what it holds (the listener hears straight again, or began to hear backwards).</summary>
        public void Clear()
        {
            m_HeldCount = m_OutLeft = 0;
            m_Quiet = 0f;
            m_Fed = false;
        }
    }
}
