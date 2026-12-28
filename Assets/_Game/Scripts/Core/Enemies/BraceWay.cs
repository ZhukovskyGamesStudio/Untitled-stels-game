using System;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>How a listener goes along its way: on the floor, propped sideways between the floor and the ceiling, or hung under the ceiling.</summary>
    public enum BraceLane : byte { Floor, Wall, Ceiling }

    /// <summary>
    /// Which way up the listener goes (pure; the server picks, <see cref="RobotTripodGait"/>): every few seconds of going it
    /// changes between the floor, the walls and the ceiling, comes down where that way is shut (a lintel, a lamp, a
    /// cupboard), and near its prey is not on its side (it strikes from the floor or from above).
    /// </summary>
    public sealed class BraceWay
    {
        /// <summary>The crown over the floor in each lane, metres (<see cref="Level.LevelMetrics.WallHeight"/> rooms).</summary>
        public static float Height(BraceLane lane) => lane switch
        {
            BraceLane.Floor => 1.06f,
            BraceLane.Wall => Level.LevelMetrics.WallHeight * 0.5f,
            _ => Level.LevelMetrics.WallHeight - 1.06f
        };

        /// <summary>
        /// The body's up with its crown so high: upright near the floor, on its side halfway, upside down under the ceiling.
        /// <paramref name="aside"/> — a level direction square to its way, the side its head then lies to.
        /// </summary>
        public static Vector3 Up(float height, Vector3 aside)
        {
            float low = Height(BraceLane.Floor) + 0.04f, mid = Height(BraceLane.Wall), high = Height(BraceLane.Ceiling) - 0.1f;
            float a = height < mid ? 90f * Mathf.InverseLerp(low, mid, height) : 90f + 90f * Mathf.InverseLerp(mid, high, height);
            return Vector3.up * Mathf.Cos(a * Mathf.Deg2Rad) + aside * Mathf.Sin(a * Mathf.Deg2Rad);
        }

        readonly System.Random m_Rng;
        float m_Until;

        public BraceLane Lane { get; private set; }
        /// <summary>To which side its head lies halfway up: 1 — right, −1 — left.</summary>
        public int Aside { get; private set; } = 1;

        public BraceWay(System.Random rng) => m_Rng = rng;

        /// <summary>
        /// One look ahead. <paramref name="goes"/>: it is on its way; <paramref name="near"/>: its prey is at hand;
        /// <paramref name="ceiling"/>: there is one of a room's height over it; <paramref name="wall"/>: the side a wall is
        /// near on (1 right, −1 left, 0 none); <paramref name="clear"/>: nothing is in the way of its body in a lane, its head to a side.
        /// </summary>
        public void Look(float now, bool goes, bool near, bool ceiling, int wall, Func<BraceLane, int, bool> clear, TripodSettings s)
        {
            if (!ceiling) { Lane = BraceLane.Floor; return; }
            if (!goes) return;                               // it listens as it hangs
            // (halfway up it lies with its feet to a wall: with none there it goes on over the ceiling)
            if (Lane != BraceLane.Floor && (!clear(Lane, Aside) || Lane == BraceLane.Wall && wall != -Aside))
            {
                Lane = Lane == BraceLane.Wall && clear(BraceLane.Ceiling, Aside) ? BraceLane.Ceiling : BraceLane.Floor;
                m_Until = now + s.LaneMin * 0.5f;
                return;
            }
            if (near)
            {
                if (Lane == BraceLane.Wall) Lane = clear(BraceLane.Ceiling, Aside) ? BraceLane.Ceiling : BraceLane.Floor;
                return;
            }
            if (now < m_Until) return;
            m_Until = now + Mathf.Lerp(s.LaneMin, s.LaneMax, (float)m_Rng.NextDouble());
            double roll = m_Rng.NextDouble();
            var to = roll < s.CeilingShare ? BraceLane.Ceiling : roll < s.CeilingShare + s.WallShare ? BraceLane.Wall : BraceLane.Floor;
            if (to == BraceLane.Wall && wall == 0) to = BraceLane.Ceiling;
            if (to == Lane && to == BraceLane.Ceiling && wall == 0) to = BraceLane.Floor;
            else if (to == Lane) to = Lane == BraceLane.Ceiling ? BraceLane.Wall : BraceLane.Ceiling;
            // its head lies away from the wall its feet are on; turned over only from the floor or the ceiling
            int aside = Lane == BraceLane.Wall ? Aside : wall != 0 ? -wall : m_Rng.Next(2) == 0 ? 1 : -1;
            if (to != BraceLane.Floor && !(clear(to, aside) && clear(BraceLane.Wall, aside)))
            {
                m_Until = now + 0.5f;                        // shut here: it looks again soon
                return;
            }
            (Lane, Aside) = (to, aside);
        }
    }
}
