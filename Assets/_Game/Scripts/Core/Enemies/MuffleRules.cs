using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The thumper's muffling field (pure, the user 2026-12-17): a cylinder round the robot from its floor to the ceiling in
    /// which sound dies. What is made inside is not heard outside, what is made outside is not heard inside, a player standing
    /// in it hears next to nothing; it grows <see cref="RobotSenses.MuffleAlertScale"/> times once the robot has noticed someone.
    /// </summary>
    public static class MuffleRules
    {
        /// <summary>How high the field reaches over the robot's feet: a storey (a floor above or below is outside it).</summary>
        public const float Height = 2.9f;

        /// <summary>It reaches this far under the feet (a step, a slope).</summary>
        public const float Below = 0.4f;

        /// <summary>The field's soft edge for the ears, metres: stepping in, the world goes dull over this much.</summary>
        public const float Edge = 0.6f;

        /// <summary>The field's radius now: calm, or <paramref name="scale"/> times that once it has noticed someone.</summary>
        public static float Radius(float calm, float scale, bool alerted) => calm <= 0f ? 0f : alerted ? calm * Mathf.Max(1f, scale) : calm;

        /// <summary>Whether a point is in the field of this centre (the robot's feet) and radius.</summary>
        public static bool Inside(Vector3 point, Vector3 centre, float radius)
        {
            if (radius <= 0f) return false;
            float up = point.y - centre.y;
            if (up < -Below || up > Height) return false;
            float x = point.x - centre.x, z = point.z - centre.z;
            return x * x + z * z <= radius * radius;
        }

        /// <summary>
        /// The share of a sound from <paramref name="source"/> that reaches <paramref name="ears"/> past this field:
        /// <paramref name="through"/> if either end is in it (both in it too: standing next to it you hear nothing), else all.
        /// </summary>
        public static float Through(Vector3 source, Vector3 ears, Vector3 centre, float radius, float through) =>
            Inside(source, centre, radius) || Inside(ears, centre, radius) ? Mathf.Clamp01(through) : 1f;

        /// <summary>How deep in the field the ears are, 0 (outside) .. 1 (an <see cref="Edge"/> or more inside): the dullness at the ears.</summary>
        public static float Depth(Vector3 ears, Vector3 centre, float radius)
        {
            if (radius <= 0f) return 0f;
            float up = ears.y - centre.y;
            if (up < -Below || up > Height) return 0f;
            float x = ears.x - centre.x, z = ears.z - centre.z;
            return Mathf.Clamp01((radius - Mathf.Sqrt(x * x + z * z)) / Edge);
        }
    }
}
