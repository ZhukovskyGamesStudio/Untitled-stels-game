using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>Axes of a group: U along the wall (or across an island), N into the room; Yaw turns a model's front to N.</summary>
    internal readonly struct WallFrame
    {
        public readonly Vector3 O, U, N;
        public readonly float Yaw;
        public WallFrame(Vector3 o, Vector3 u, Vector3 n) { O = o; U = u; N = n; Yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg; }
        public Vector3 P(float u, float n, float y = 0f) => O + U * u + N * n + Vector3.up * y;
        public float Face => Yaw;
        public float Back => Yaw + 180f;
        public float AlongU => Mathf.Atan2(U.x, U.z) * Mathf.Rad2Deg;
        public float AgainstU => AlongU + 180f;
    }
}
