using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The goo a robot pours, as a liquid (pure: a state stepped by time): how deep it stands on every spot of a
    /// <see cref="GooGround"/>. It runs to where it stands lower — over the floor, through doorways, down the stairs — until
    /// only a film as deep as <see cref="Stick"/> is left, which holds where it is; and it dries as it lies. A robot's numbers
    /// are its puddle's: <see cref="Volume"/> of goo covers about a circle of that radius on a bare floor and is gone after
    /// about that long.
    /// </summary>
    public sealed class GooFlow
    {
        /// <summary>Seconds of a step: the same however the frames fall, so every peer sees nearly the same puddle.</summary>
        public const float Step = 0.1f;
        /// <summary>How deep goo lies that no longer runs, metres; on the edge of a step, where it hangs over, less.</summary>
        public const float Stick = 0.005f, StickOnEdge = 0.0028f;
        /// <summary>Shallower than this it is not there: neither seen nor felt, metres.</summary>
        public const float Film = 0.0012f;

        /// <summary>The share of what can run that goes over a whole open side in a step; under a shut door — of that.</summary>
        const float Run = 0.16f, UnderDoor = 0.12f;
        /// <summary>Of the goo that would cover the puddle as deep as its film: more, for some dries while it still spreads.</summary>
        const float Settled = 1.25f;

        readonly GooGround m_Ground;
        readonly List<float> m_Depth = new(), m_Before = new(), m_Change = new(), m_Drying = new();
        readonly List<bool> m_IsWet = new();                 // (by spot: is it in the list below)
        List<int> m_Wet = new(), m_WetNext = new();

        public GooFlow(GooGround ground) => m_Ground = ground;

        public GooGround Ground => m_Ground;
        /// <summary>The spots goo lies on now.</summary>
        public IReadOnlyList<int> Wet => m_Wet;
        /// <summary>Changes with every step that changed something: what draws it asks this.</summary>
        public int Version { get; private set; }

        /// <summary>How deep it is on a spot now, and a step ago, metres.</summary>
        public float Depth(int spot) => spot >= 0 && spot < m_Depth.Count ? m_Depth[spot] : 0f;
        public float DepthBefore(int spot) => spot >= 0 && spot < m_Before.Count ? m_Before[spot] : 0f;

        /// <summary>How much goo makes a puddle of this radius on a bare floor, m³.</summary>
        public static float Volume(float radius) => Mathf.PI * radius * radius * Stick * Settled;

        /// <summary>All there is, m³.</summary>
        public float Total
        {
            get
            {
                double sum = 0;
                foreach (int s in m_Wet) sum += (m_Depth[s] + m_Change[s]) * m_Ground[s].Size;
                return (float)sum;
            }
        }

        /// <summary>There is goo under a foot at this point.</summary>
        public bool At(Vector3 point)
        {
            if (m_Wet.Count == 0) return false;
            int spot = m_Ground.Known(point);
            return Depth(spot) >= Film && Mathf.Abs(m_Ground[spot].Y - point.y) < 0.6f;
        }

        /// <summary>
        /// Goo comes down at <paramref name="at"/> — or, when that lies past a wall from the robot's own <paramref name="feet"/>,
        /// there. It will be dry <paramref name="lasts"/> seconds after it has spread.
        /// </summary>
        public void Pour(Vector3 feet, Vector3 at, float volume, float lasts)
        {
            int spot = m_Ground.SameRoom(feet, at) ? m_Ground.At(at) : -1;
            if (spot < 0) spot = m_Ground.At(feet);
            if (spot < 0 || volume <= 0f) return;
            Fit();
            Take(spot);
            m_Change[spot] += volume / m_Ground[spot].Size; // (it is there with the next step: what is drawn glides, it never jumps)
            m_Drying[spot] = Stick / Mathf.Max(lasts, 1f);
        }

        /// <summary>The house's walls and floors may have been broken through (<see cref="GooGround.Follow"/>): what lay over a new hole drops.</summary>
        public void Follow(IReadOnlyList<(Rect hole, int floor)> holes) => m_Ground.Follow(holes, m_Drop ??= Drop);

        Action<int, int> m_Drop;

        void Drop(int spot, int below)
        {
            Fit();
            float deep = m_Depth[spot];
            if (deep <= 0f) return;
            m_Change[spot] -= deep;
            if (below < 0) return;
            Take(below);
            m_Change[below] += deep * m_Ground[spot].Size / m_Ground[below].Size;
            m_Drying[below] = m_Drying[spot];
        }

        /// <summary>One <see cref="Step"/>: <paramref name="open"/> says of a door (its index) whether it stands open.</summary>
        public void Advance(Func<int, bool> open)
        {
            if (m_Wet.Count == 0) return;
            Version++;
            foreach (int s in m_Wet) m_Before[s] = m_Depth[s];
            m_WetNext.Clear();
            for (int n = 0, all = m_Wet.Count; n < all; n++)
            {
                int s = m_Wet[n];
                var from = m_Ground[s];
                float depth = m_Depth[s], runs = depth - Stick, hangs = depth - StickOnEdge;
                if (hangs <= 0f) continue;
                var ways = m_Ground.Ways(s);
                Fit();
                float side = Mathf.Sqrt(from.Size);
                foreach (var way in ways)
                {
                    var to = m_Ground[way.To];
                    float drop = from.Y + depth - to.Y - m_Before[way.To];
                    float can = Mathf.Min(from.Y - to.Y > GooGround.Level ? hangs : runs, drop * 0.5f);
                    if (can <= 0f) continue;
                    float goes = can * Run * Mathf.Min(way.Width / side, 1.5f) * from.Size;
                    if (way.Door >= 0 && !open(way.Door)) goes *= UnderDoor;
                    m_Change[s] -= goes / from.Size;
                    m_Change[way.To] += goes / to.Size;
                    // (it dries where it comes to as fast as where it came from)
                    if (m_Depth[way.To] <= 0f && m_Before[way.To] <= 0f) m_Drying[way.To] = m_Drying[s];
                    Take(way.To);
                }
            }
            foreach (int s in m_Wet)
            {
                float depth = m_Depth[s] + m_Change[s] - m_Drying[s] * Step;
                m_Change[s] = 0f;
                m_Depth[s] = depth > 0f ? depth : 0f;
                if (depth > 0f || m_Before[s] > 0f) m_WetNext.Add(s);   // (kept a step longer: it is still seen going)
                else m_IsWet[s] = false;
            }
            (m_Wet, m_WetNext) = (m_WetNext, m_Wet);
        }

        /// <summary>Goo has come to a spot.</summary>
        void Take(int spot)
        {
            if (m_IsWet[spot]) return;
            m_IsWet[spot] = true;
            m_Wet.Add(spot);
        }

        void Fit()
        {
            while (m_Depth.Count < m_Ground.Count)
            {
                m_Depth.Add(0f);
                m_Before.Add(0f);
                m_Change.Add(0f);
                m_Drying.Add(0f);
                m_IsWet.Add(false);
            }
        }
    }
}
