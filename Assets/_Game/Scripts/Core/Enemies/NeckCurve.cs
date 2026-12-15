using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A flexible cable between two ends (pure, unit tested): a cubic curve that leaves <c>p0</c> along <c>t0</c> and
    /// arrives at <c>p3</c> along <c>t3</c>, its handles a third of the span long — the ceiling motion sensor's necks from
    /// the hub to each head, so a head turning bends its neck like a snake's.
    /// </summary>
    public static class NeckCurve
    {
        public static Vector3 Point(Vector3 p0, Vector3 t0, Vector3 p3, Vector3 t3, float t)
        {
            Handles(p0, t0, p3, t3, out var p1, out var p2);
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }

        /// <summary>The cable's direction at <paramref name="t"/> (unit length).</summary>
        public static Vector3 Tangent(Vector3 p0, Vector3 t0, Vector3 p3, Vector3 t3, float t)
        {
            Handles(p0, t0, p3, t3, out var p1, out var p2);
            float u = 1f - t;
            var d = 3f * u * u * (p1 - p0) + 6f * u * t * (p2 - p1) + 3f * t * t * (p3 - p2);
            return d.sqrMagnitude > 1e-10f ? d.normalized : (p3 - p0).normalized;
        }

        static void Handles(Vector3 p0, Vector3 t0, Vector3 p3, Vector3 t3, out Vector3 p1, out Vector3 p2)
        {
            float reach = Vector3.Distance(p0, p3) / 3f;
            p1 = p0 + t0.normalized * reach;
            p2 = p3 - t3.normalized * reach;
        }
    }
}
