using System;

namespace Stealth.Audio
{
    /// <summary>
    /// Finds the pitch of a voice frame by frame (normalised autocorrelation of the last 40 ms, thinned to about 8 kHz): for the
    /// musical radio, which has to know the note that was spoken to put it on the melody's.
    /// </summary>
    public sealed class PitchFinder
    {
        const float Lowest = 70f, Highest = 420f, Voiced = 0.55f, Quiet = 0.004f;

        readonly int m_Thin;
        readonly float m_Rate;
        readonly float[] m_Last, m_Like;
        float m_Sum;
        int m_Summed;

        public PitchFinder(int rate)
        {
            m_Thin = Math.Max(1, rate / 8000);
            m_Rate = rate / (float)m_Thin;
            m_Last = new float[(int)(m_Rate * 0.04f)];
            m_Like = new float[(int)(m_Rate / Lowest) + 2];
        }

        /// <summary>Takes the next samples; the pitch now in Hz, 0 if there is none (a hiss, a pause).</summary>
        public float Find(float[] src, int offset, int count)
        {
            int fresh = (m_Summed + count) / m_Thin;
            fresh = Math.Min(fresh, m_Last.Length);
            Array.Copy(m_Last, fresh, m_Last, 0, m_Last.Length - fresh);
            int w = m_Last.Length - fresh;
            for (int i = 0; i < count; i++)
            {
                m_Sum += src[offset + i];
                if (++m_Summed < m_Thin) continue;
                if (w < m_Last.Length) m_Last[w++] = m_Sum / m_Thin;
                m_Sum = 0f;
                m_Summed = 0;
            }
            int from = (int)(m_Rate / Highest), to = Math.Min(m_Like.Length - 1, (int)(m_Rate / Lowest) + 1);
            int span = m_Last.Length - to;
            float loud = 0f;
            for (int i = 0; i < m_Last.Length; i++) loud += m_Last[i] * m_Last[i];
            if (Math.Sqrt(loud / m_Last.Length) < Quiet) return 0f;
            float best = 0f;
            for (int lag = from - 1; lag <= to; lag++)
            {
                float same = 0f, a2 = 1e-9f, b2 = 1e-9f;
                for (int i = 0; i < span; i++)
                {
                    float a = m_Last[i], b = m_Last[i + lag];
                    same += a * b;
                    a2 += a * a;
                    b2 += b * b;
                }
                m_Like[lag] = same / (float)Math.Sqrt(a2 * b2);
                if (lag >= from) best = Math.Max(best, m_Like[lag]);
            }
            if (best < Voiced) return 0f;
            // the first peak nearly as good as the best: the best may be two or three periods long
            for (int lag = from; lag < to; lag++)
            {
                float y = m_Like[lag], l = m_Like[lag - 1], r = m_Like[lag + 1];
                if (y < best * 0.88f || y < l || y < r) continue;
                float bend = l - 2f * y + r;
                float shift = Math.Abs(bend) < 1e-9f ? 0f : 0.5f * (l - r) / bend;
                return m_Rate / (lag + Math.Clamp(shift, -0.5f, 0.5f));
            }
            return 0f;
        }
    }
}
