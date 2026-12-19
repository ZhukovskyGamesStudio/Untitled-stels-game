using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The gunner's rotary gun (pure; the user, 2026-12-18): once its aim stops it fires a burst of
    /// <see cref="RobotTraits.BurstTime"/> seconds at <see cref="RobotTraits.BurstRate"/> rounds a second into the point it
    /// began on, each round somewhere in a disc of <see cref="RobotTraits.BurstSpread"/> across round it; a round hits a body it
    /// passes through. Then its ammunition is spent and it goes to a charging dock to reload (<see cref="RobotBrain.Spend"/>).
    /// </summary>
    public static class MinigunRules
    {
        /// <summary>How many rounds have left the gun <paramref name="t"/> seconds into a burst (the first at once).</summary>
        public static int ShotsBy(float t, float rate) => t < 0f ? 0 : Mathf.FloorToInt(t * Mathf.Max(rate, 0.01f)) + 1;

        /// <summary>
        /// Where round <paramref name="shot"/> of a burst goes off its aim, metres in the plane across the line of fire (x, y): a
        /// point of the disc <paramref name="spread"/> across, spread evenly over it, the same on every peer for the same seed.
        /// </summary>
        public static Vector2 Offset(int seed, int shot, float spread)
        {
            int h = LevelRandom.Mix(seed, Salt.GunSpread, shot);
            float u = (h & 0xFFFF) / 65535f, v = ((h >> 16) & 0xFFFF) / 65535f;
            float r = spread / 2f * Mathf.Sqrt(u), a = v * Mathf.PI * 2f;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        /// <summary>The point round <paramref name="shot"/> goes to: <paramref name="aim"/> moved by its offset across the line from <paramref name="from"/>.</summary>
        public static Vector3 PointOf(Vector3 from, Vector3 aim, int seed, int shot, float spread)
        {
            var along = aim - from;
            if (along.sqrMagnitude < 1e-6f) return aim;
            along.Normalize();
            var side = Vector3.Cross(Vector3.up, along);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
            side.Normalize();
            var up = Vector3.Cross(along, side);
            var o = Offset(seed, shot, spread);
            return aim + side * o.x + up * o.y;
        }

        /// <summary>
        /// Whether a round flying from <paramref name="from"/> through <paramref name="to"/> (and on, <paramref name="beyond"/> metres)
        /// passes through a body: a capsule from <paramref name="bottom"/> to <paramref name="top"/> of <paramref name="radius"/>.
        /// </summary>
        public static bool Hits(Vector3 from, Vector3 to, float beyond, Vector3 bottom, Vector3 top, float radius, out Vector3 at)
        {
            var dir = to - from;
            float len = dir.magnitude;
            at = to;
            if (len < 1e-4f) return false;
            dir /= len;
            var end = to + dir * beyond;
            var (p, q) = Closest(from, end, bottom, top);
            at = p;
            return (p - q).sqrMagnitude <= radius * radius;
        }

        /// <summary>The closest points of two segments (a0–a1, b0–b1).</summary>
        static (Vector3, Vector3) Closest(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            var d1 = a1 - a0; var d2 = b1 - b0; var r = a0 - b0;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-8f && e <= 1e-8f) return (a0, b0);
            if (a <= 1e-8f) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-8f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                    s = denom > 1e-8f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return (a0 + d1 * s, b0 + d2 * t);
        }
    }
}
