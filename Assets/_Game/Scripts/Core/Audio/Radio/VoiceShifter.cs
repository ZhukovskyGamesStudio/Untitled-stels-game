using System;

namespace Stealth.Audio
{
    /// <summary>
    /// Bends a voice as it plays: its pitch and its speed, each on its own. The voice is cut into short overlapping grains
    /// laid out at a steady pace; how far apart they are taken from the voice is the speed, how fast each is read is the
    /// pitch, and each grain is slid a little to where it best continues the last one (WSOLA), so there is no buzz at the
    /// seams. At pitch 1 and speed 1 the voice comes out as it went in. Main thread only.
    /// </summary>
    public sealed class VoiceShifter
    {
        /// <summary>Pitches beyond these are not played (<see cref="Latency"/> holds for the highest).</summary>
        public const float LowestPitch = 0.5f, HighestPitch = 2f;
        const float HopSeconds = 0.015f, SlideSeconds = 0.0065f, HoldSeconds = 8f;

        readonly int m_Rate, m_Hop, m_Slide;
        readonly float[] m_Window, m_Tail, m_Ready, m_In;
        int m_InCount, m_Said;     // samples held; how many of them are the voice (the rest is the silence after it)
        int m_ReadyAt;
        double m_Pos, m_Continues; // where the next grain is taken from; where the last one would go on
        bool m_Going;

        /// <param name="rate">Samples a second of what it is fed.</param>
        public VoiceShifter(int rate)
        {
            m_Rate = rate;
            m_Hop = (int)(rate * HopSeconds);
            m_Slide = (int)(rate * SlideSeconds);
            m_Window = new float[m_Hop];
            for (int i = 0; i < m_Hop; i++) m_Window[i] = 0.5f - 0.5f * (float)Math.Cos(Math.PI * i / m_Hop);
            m_Tail = new float[m_Hop];
            m_Ready = new float[m_Hop];
            m_ReadyAt = m_Hop;
            m_In = new float[(int)(rate * HoldSeconds)];
        }

        /// <summary>Seconds it has to hold back at most, to have a whole grain to read.</summary>
        public const float Latency = HopSeconds * 2f * HighestPitch + SlideSeconds;

        /// <summary>Seconds of the voice not played yet.</summary>
        public float Held => (float)Math.Max(0.0, (m_Said - m_Pos) / m_Rate);

        /// <summary>The voice's next samples (what does not fit is lost).</summary>
        public void Feed(float[] src, int offset, int count)
        {
            int n = Math.Min(count, m_In.Length - m_InCount);
            Array.Copy(src, offset, m_In, m_InCount, n);
            m_InCount += n;
            m_Said = m_InCount;
        }

        /// <summary>The speaker has stopped: silence follows, so that the last of what was said can be played.</summary>
        public void Rest()
        {
            if (Held <= 0f) return;
            int upTo = Math.Min(m_In.Length, m_Said + (int)(m_Rate * (Latency + SlideSeconds * 2f)));
            if (m_InCount >= upTo) return;
            Array.Clear(m_In, m_InCount, upTo - m_InCount);
            m_InCount = upTo;
        }

        /// <summary>The next samples of the bent voice; how many were given (fewer: it waits for more of the voice).</summary>
        public int Read(float[] dst, int offset, int count, float pitch, float tempo)
        {
            pitch = Math.Clamp(pitch, LowestPitch, HighestPitch);
            int given = 0;
            while (given < count)
            {
                if (m_ReadyAt == m_Hop && !Grain(pitch, tempo)) break;
                int n = Math.Min(count - given, m_Hop - m_ReadyAt);
                Array.Copy(m_Ready, m_ReadyAt, dst, offset + given, n);
                m_ReadyAt += n;
                given += n;
            }
            return given;
        }

        public void Clear()
        {
            m_InCount = m_Said = 0;
            m_Pos = m_Continues = 0.0;
            m_ReadyAt = m_Hop;
            m_Going = false;
            Array.Clear(m_Tail, 0, m_Hop);
        }

        bool Grain(float pitch, float tempo)
        {
            if (m_InCount == 0) return false;
            if (m_Pos >= m_Said) { Clear(); return false; } // all said: the next line starts afresh
            double need = Math.Max(m_Pos + m_Slide + 2 * m_Hop * (double)pitch, m_Continues + m_Hop * (double)pitch) + 2;
            if (need > m_InCount) return false;
            double start = m_Going ? Slide(pitch) : m_Pos;
            for (int i = 0; i < m_Hop; i++)
            {
                m_Ready[i] = m_Tail[i] + At(start + i * (double)pitch) * m_Window[i];
                m_Tail[i] = At(start + (m_Hop + i) * (double)pitch) * (1f - m_Window[i]);
            }
            m_ReadyAt = 0;
            m_Going = true;
            m_Continues = start + m_Hop * (double)pitch;
            m_Pos += m_Hop * (double)tempo;
            Forget();
            return true;
        }

        /// <summary>Where near its place the next grain goes on from the last one best.</summary>
        double Slide(float pitch)
        {
            const int coarse = 4;
            double best = m_Pos;
            float bestLike = float.NegativeInfinity;
            void Try(double at)
            {
                if (at < 0.0) return;
                float like = Alike(at, pitch);
                if (like <= bestLike) return;
                bestLike = like;
                best = at;
            }
            if (Math.Abs(m_Continues - m_Pos) <= m_Slide) Try(m_Continues); // (first: at speed 1 it is exact)
            for (int d = -m_Slide; d <= m_Slide; d += coarse) Try(m_Pos + d);
            double near = best;
            for (int d = 1 - coarse; d < coarse; d++) if (d != 0) Try(Math.Min(near + d, m_Pos + m_Slide));
            return best;
        }

        float Alike(double at, float pitch)
        {
            const int step = 8;
            float same = 0f, power = 1e-6f;
            for (int i = 0; i < m_Hop; i += step)
            {
                float a = m_In[(int)(at + i * pitch)], b = m_In[(int)(m_Continues + i * pitch)];
                same += a * b;
                power += a * a;
            }
            return same / (float)Math.Sqrt(power);
        }

        float At(double p)
        {
            int i = (int)p;
            float k = (float)(p - i);
            return m_In[i] + (m_In[i + 1] - m_In[i]) * k;
        }

        /// <summary>Drops what no grain can need any more, once there is enough of it to be worth the move.</summary>
        void Forget()
        {
            int gone = (int)Math.Min(m_Pos - m_Slide, m_Continues) - 1;
            if (gone < m_Rate / 4) return;
            gone = Math.Min(gone, m_InCount);
            Array.Copy(m_In, gone, m_In, 0, m_InCount - gone);
            m_InCount -= gone;
            m_Said -= gone;
            m_Pos -= gone;
            m_Continues -= gone;
        }
    }
}
