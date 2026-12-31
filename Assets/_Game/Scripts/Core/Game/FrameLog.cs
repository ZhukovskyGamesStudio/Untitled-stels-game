using System.Collections.Generic;

namespace Stealth.Game
{
    /// <summary>
    /// How even the frames were while something was done over many of them (pure): how long each took, so a playtest's log
    /// tells whether a house built on the drive was seen as a stutter.
    /// </summary>
    public sealed class FrameLog
    {
        /// <summary>A frame longer than this is counted as a stutter, ms.</summary>
        public const float Long = 33f;

        readonly List<float> m_Ms = new();

        public int Count => m_Ms.Count;

        public void Add(float ms) => m_Ms.Add(ms);

        /// <summary>The time <paramref name="share"/> (0…1) of the frames stayed within, ms.</summary>
        public float Within(float share)
        {
            if (m_Ms.Count == 0) return 0f;
            var sorted = new List<float>(m_Ms);
            sorted.Sort();
            return sorted[System.Math.Clamp((int)System.Math.Ceiling(share * sorted.Count) - 1, 0, sorted.Count - 1)];
        }

        /// <summary>Frames longer than <see cref="Long"/>.</summary>
        public int Stutters
        {
            get
            {
                int n = 0;
                foreach (float ms in m_Ms) if (ms > Long) n++;
                return n;
            }
        }

        public override string ToString() => $"{Count} frames, half within {Within(0.5f):0} ms, 95 % within {Within(0.95f):0} ms, the longest {Within(1f):0} ms, {Stutters} over {Long:0} ms";
    }
}
