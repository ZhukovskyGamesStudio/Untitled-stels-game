using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The way a carrier set out on, to a body or with one to its place, and how far along it the robot has come (pure). How
    /// far is left is measured along the way: a long way that first leads away from the goal is progress all the same (the
    /// user, 2026-12-24: a guard let its body go half way to a far prison, though it was walking there).
    /// </summary>
    public sealed class HaulRoute
    {
        /// <summary>Further than this from its way, metres: it goes another way now.</summary>
        public const float Off = 3f;
        /// <summary>It is looked for on the way only this far ahead of and behind where it was, metres: a way passes close by itself behind a wall.</summary>
        const float Window = 4f;

        readonly List<Vector3> m_Points = new();
        float m_Length, m_Along;

        /// <summary>No way yet.</summary>
        public bool Empty => m_Points.Count < 2;

        public void Clear() => m_Points.Clear();

        /// <summary>A new way, by its corners; the robot stands at the first.</summary>
        public void Take(IReadOnlyList<Vector3> corners)
        {
            m_Points.Clear();
            m_Points.AddRange(corners);
            m_Along = m_Length = 0f;
            for (int i = 1; i < m_Points.Count; i++) m_Length += Vector3.Distance(m_Points[i - 1], m_Points[i]);
        }

        /// <summary>The robot is at <paramref name="at"/>: how much of the way is <paramref name="left"/>, metres; false — it is off the way (or has none).</summary>
        public bool Follow(Vector3 at, out float left)
        {
            left = 0f;
            if (Empty) return false;
            float best = float.MaxValue, along = m_Along, start = 0f;
            for (int i = 1; i < m_Points.Count; i++)
            {
                var from = m_Points[i - 1];
                var way = m_Points[i] - from;
                float length = way.magnitude;
                float low = Mathf.Max(0f, m_Along - Window - start), high = Mathf.Min(length, m_Along + Window - start);
                if (length > 1e-4f && low <= high)
                {
                    float t = Mathf.Clamp(Vector3.Dot(at - from, way) / length, low, high);
                    float off = Vector3.Distance(at, from + way * (t / length));
                    if (off < best) (best, along) = (off, start + t);
                }
                start += length;
            }
            if (best > Off) return false;
            m_Along = along;
            left = m_Length - along;
            return true;
        }
    }
}
