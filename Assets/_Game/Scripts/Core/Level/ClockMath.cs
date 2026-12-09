using UnityEngine;

namespace Stealth.Level
{
    /// <summary>The wall clocks' time (pure, unit tested).</summary>
    public static class ClockMath
    {
        /// <summary>The hands' angles for a time of day in seconds, degrees clockwise from twelve: hour, minute, second.</summary>
        public static (float hour, float minute, float second) Angles(long seconds)
        {
            long day = ((seconds % 43200) + 43200) % 43200;   // twelve hours on the dial
            float s = day % 60, m = day / 60 % 60, h = day / 3600f;
            return (h * 30f, (m + s / 60f) * 6f, s * 6f);
        }

        /// <summary>Where a clock starts, seconds of the day (from its seed): somewhere in the working day, each clock its own.</summary>
        public static float StartOf(int seed)
        {
            uint x = (uint)seed * 2654435761u;
            x ^= x >> 15;
            return 8 * 3600 + x % (10 * 3600);
        }
    }
}
