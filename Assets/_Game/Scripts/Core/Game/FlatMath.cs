using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// Measures on the floor plane (x, z), height left out: the one home of the small helpers rules kept copying for
    /// themselves. Squared ones for comparing, plain ones for distances in metres.
    /// </summary>
    public static class FlatMath
    {
        /// <summary>How far apart on the floor, in metres.</summary>
        public static float Distance(Vector3 a, Vector3 b) => Length(a - b);

        /// <summary>The length of a vector on the floor, in metres.</summary>
        public static float Length(Vector3 d) => Mathf.Sqrt(SqrLength(d));

        /// <summary>The squared distance on the floor: for comparing, no root taken.</summary>
        public static float SqrDistance(Vector3 a, Vector3 b) => SqrLength(a - b);

        /// <summary>The squared length on the floor: for comparing, no root taken.</summary>
        public static float SqrLength(Vector3 d) => d.x * d.x + d.z * d.z;

        /// <summary>The yaw in degrees (Unity's: 0 along +Z, 90 along +X) of a direction on the floor.</summary>
        public static float Yaw(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        /// <summary>The same yaw for a direction of a plan (x, y of the plan are x, z of the world).</summary>
        public static float Yaw(Vector2 forward) => Mathf.Atan2(forward.x, forward.y) * Mathf.Rad2Deg;
    }
}
