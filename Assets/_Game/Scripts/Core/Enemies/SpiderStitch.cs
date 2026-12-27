using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>What the spider does this frame, as its sewing machine needs to know it.</summary>
    public struct StitchMotion
    {
        /// <summary>How fast it goes over its wall, m/s.</summary>
        public float Speed;
        /// <summary>Gathered for its leap; in the air; switched off.</summary>
        public bool Coiled, Leaps, Off;
    }

    /// <summary>
    /// How the spider, a sewing machine on needles, runs (pure: a state stepped by time). Its needle goes as it goes: slowly as
    /// it crawls, faster and faster as it rushes, the handwheel and the reel turning with it. Before a leap the needle stops
    /// drawn all the way up — the sign to get out of its way — and in the leap it stabs down. Standing it finishes its stitch
    /// and waits; switched off it runs down. The limits are those <c>Tools/Blender/spiders/build.py</c> checks
    /// (spider.py NEEDLE and LEVER, times its SIZE): change them together.
    /// </summary>
    public sealed class SpiderStitch
    {
        /// <summary>How far the needle and the thread's lever go from where they are modelled, metres.</summary>
        public const float Low = -0.023f, High = 0.0253f, LeverLow = -0.0138f, LeverHigh = 0.0138f;
        /// <summary>The most the body shakes, metres and degrees.</summary>
        public const float MaxShift = 0.004f, MaxTip = 0.8f;

        /// <summary>Stitches a metre: crawling and rushing (at these speeds, m/s).</summary>
        const float Crawling = 1.4f, Rushing = 2.4f, CrawlSpeed = 1.5f, FullSpeed = 5f;
        /// <summary>How quickly it picks up, stops and runs down, stitches a second in a second.</summary>
        const float PickUp = 11f, Brake = 45f, RunDown = 5f;
        /// <summary>The wheel's turns a second at most (faster, its spokes would seem to stand); the reel's degrees a metre.</summary>
        const float WheelMost = 3f, Unwinds = 95f;
        const float DrawUp = 0.09f, StabTime = 0.05f, LongestStep = 1f / 120f;

        float m_Phase, m_Rate, m_Held, m_Stab, m_Clock;

        /// <summary>Metres from where they are modelled, up the head: the needle and the lever.</summary>
        public float Needle { get; private set; } = High;
        public float Lever { get; private set; }
        /// <summary>Degrees turned (within a turn): the handwheel and the reel.</summary>
        public float Wheel { get; private set; }
        public float Yarn { get; private set; }
        /// <summary>The body on its legs: metres up, degrees nose down.</summary>
        public float Shift { get; private set; }
        public float Tip { get; private set; }
        /// <summary>Stitches a second now.</summary>
        public float Rate => m_Rate;

        /// <summary>Stitches a second at this speed over the wall.</summary>
        public static float RateAt(float speed) =>
            speed < 0.05f ? 0f : speed * Mathf.Lerp(Crawling, Rushing, Mathf.InverseLerp(CrawlSpeed, FullSpeed, speed));

        /// <summary>One frame; how many times the needle went down in it.</summary>
        public int Step(in StitchMotion m, float dt)
        {
            int stitches = 0;
            for (float left = dt; left > 1e-6f; left -= LongestStep) stitches += Run(m, Mathf.Min(left, LongestStep)) ? 1 : 0;
            return stitches;
        }

        bool Run(in StitchMotion m, float dt)
        {
            bool still = m.Coiled || m.Leaps;
            float want = m.Off || still ? 0f : RateAt(m.Speed);
            m_Rate = Mathf.MoveTowards(m_Rate, want, (m.Off ? RunDown : want > m_Rate ? PickUp : Brake) * dt);
            bool waits = want <= 0f && !m.Off;
            // (standing it goes on to the top of its stitch: the needle waits drawn up)
            float rate = waits && m_Phase > 0f ? Mathf.Max(m_Rate, 0.9f) : m_Rate;
            float was = m_Phase;
            m_Phase += rate * dt;
            bool down = was < 0.5f && m_Phase >= 0.5f && !still;
            if (m_Phase >= 1f) m_Phase = waits ? 0f : m_Phase - 1f;

            m_Held = Mathf.MoveTowards(m_Held, m.Coiled && !m.Off ? 1f : 0f, dt / DrawUp);
            m_Stab = Mathf.MoveTowards(m_Stab, m.Leaps && !m.Off ? 1f : 0f, dt / StabTime);
            if (m_Held >= 1f) m_Phase = 0f;
            float up = 0.5f + 0.5f * Mathf.Cos(m_Phase * 2f * Mathf.PI);
            up = Mathf.Lerp(Mathf.Lerp(up, 1f, m_Held), 0f, m_Stab);
            Needle = Mathf.Lerp(Low, High, up);
            // the lever gives the needle its thread and pulls the stitch tight behind it
            float pull = 0.5f + 0.5f * Mathf.Cos((m_Phase - 0.17f) * 2f * Mathf.PI);
            Lever = Mathf.Lerp(LeverLow, LeverHigh, Mathf.Lerp(Mathf.Lerp(pull, 1f, m_Held), 0f, m_Stab));

            Wheel = Mathf.Repeat(Wheel + Mathf.Min(rate, WheelMost) * 360f * dt, 360f);
            Yarn = Mathf.Repeat(Yarn + (m.Off ? 0f : m.Speed) * Unwinds * dt, 360f);

            // shaken by its own stitches; gathered, it trembles
            m_Clock = Mathf.Repeat(m_Clock + dt, 100f);
            float hard = Mathf.InverseLerp(3f, 13f, m_Rate);
            float tremble = m.Coiled && !m.Off ? 0.35f * m_Held * Mathf.Sin(m_Clock * 2f * Mathf.PI * 21f) : 0f;
            Shift = MaxShift * Mathf.Clamp(hard * -Mathf.Cos(m_Phase * 2f * Mathf.PI) + tremble, -1f, 1f);
            Tip = MaxTip * Mathf.Clamp(hard * Mathf.Sin(m_Phase * 2f * Mathf.PI) + tremble, -1f, 1f);
            return down;
        }
    }
}
