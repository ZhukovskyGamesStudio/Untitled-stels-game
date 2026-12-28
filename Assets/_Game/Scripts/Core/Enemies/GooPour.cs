using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// One pour of the washing machine, by the seconds since it began (pure): the tub swells to its rim, the goo creeps down the
    /// front in streaks and gushes out of the drum, lands in front of it — and when it is over runs off the machine from
    /// above, until nothing of it is left on it.
    /// </summary>
    public readonly struct GooPour
    {
        /// <summary>How long the sheets it runs down are, metres (Tools/Blender/polluters/washer.py liquid(): GooFilm, GooStream).</summary>
        public const float FilmLength = 0.60f, StreamLength = 0.418f;
        /// <summary>Metres a second it creeps down the front, runs off it again, falls out of the drum.</summary>
        const float Creep = 0.42f, RunOff = 0.30f, Fall = 1.1f;
        const float Swell = 0.6f, FilmFrom = 0.35f, StreamFrom = 0.5f, LandsFrom = StreamFrom + StreamLength / Fall, Sink = 2.6f;
        /// <summary>Seconds the slowest streak takes to be gone after the pour.</summary>
        const float LeavesFor = 3.4f;

        readonly float m_Since, m_Lasts;

        public GooPour(float since, float lasts)
        {
            m_Since = since;
            m_Lasts = lasts;
        }

        /// <summary>Something of it is still on the machine.</summary>
        public bool Shows => m_Since >= 0f && m_Since < m_Lasts + LeavesFor;
        /// <summary>0..1: how hard it works at it.</summary>
        public float Strength => m_Since < 0f ? 0f : Mathf.Clamp01(m_Since / 0.4f) * Mathf.Clamp01((m_Lasts + 0.7f - m_Since) / 0.7f);
        /// <summary>0..1: the tub's goo, from where it stands at rest to its rim.</summary>
        public float Level => Mathf.SmoothStep(0f, 1f, m_Since / Swell) * (1f - Mathf.SmoothStep(0f, 1f, (m_Since - m_Lasts) / Sink));
        /// <summary>The film on the front and the stream out of the drum: how far it has run, and from where on it still runs, metres.</summary>
        public float FilmHead => Mathf.Max(0f, m_Since - FilmFrom) * Creep;
        public float FilmTail => Mathf.Max(0f, m_Since - m_Lasts) * RunOff;
        public float StreamHead => Mathf.Max(0f, m_Since - StreamFrom) * Fall;
        public float StreamTail => Mathf.Max(0f, m_Since - StreamFrom - m_Lasts) * Fall;
        /// <summary>The share of the pour that has come down on the floor.</summary>
        public float Landed => Mathf.Clamp01((m_Since - LandsFrom) / Mathf.Max(m_Lasts, 0.1f));
    }
}
