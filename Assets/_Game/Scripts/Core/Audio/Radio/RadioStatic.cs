using System;

namespace Stealth.Audio
{
    /// <summary>
    /// The hiss and the crackle of a badly received radio, a sample at a time for the audio thread. It is heard only while
    /// somebody speaks (a radio's squelch opens with the carrier) and tails off right after them.
    /// </summary>
    public sealed class RadioStatic
    {
        readonly float m_Open, m_Close;
        uint m_State;
        float m_Low, m_Squelch, m_Pop;

        public RadioStatic(int rate, uint seed)
        {
            m_Open = 1f / (0.01f * rate);
            m_Close = 1f / (0.12f * rate);
            m_State = seed == 0 ? 0x9E3779B9u : seed;
        }

        /// <summary>The next sample of static about <paramref name="level"/> loud, while <paramref name="speaking"/>.</summary>
        public float Next(bool speaking, float level)
        {
            m_Squelch = speaking ? Math.Min(1f, m_Squelch + m_Open) : Math.Max(0f, m_Squelch - m_Close);
            if (m_Squelch <= 0f || level <= 0f) return 0f;
            float white = White();
            m_Low += (white - m_Low) * 0.12f;
            // a pop now and then, the worse the reception the more of them
            if (Math.Abs(white) > 0.9998f) m_Pop = white * 4f;
            m_Pop *= 0.985f;
            return (white - m_Low + m_Pop) * level * m_Squelch;
        }

        float White()
        {
            m_State ^= m_State << 13;
            m_State ^= m_State >> 17;
            m_State ^= m_State << 5;
            return m_State / 2147483648f - 1f;
        }
    }
}
