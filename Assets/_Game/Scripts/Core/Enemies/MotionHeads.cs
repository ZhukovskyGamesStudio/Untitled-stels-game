using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>How far a head of the ceiling motion sensor may turn on its neck (pure, unit tested).</summary>
    public static class MotionHeads
    {
        /// <summary>
        /// The direction a head looks to see <paramref name="want"/>: as asked, its turn about the vertical from its rest look
        /// <paramref name="rest"/> held to ±<paramref name="maxTurn"/> degrees (the downward angle kept).
        /// </summary>
        public static Vector3 WithinReach(Vector3 rest, Vector3 want, float maxTurn)
        {
            var flatRest = new Vector3(rest.x, 0f, rest.z);
            var flatWant = new Vector3(want.x, 0f, want.z);
            if (flatRest.sqrMagnitude < 1e-8f || flatWant.sqrMagnitude < 1e-8f) return want;
            float yaw = Vector3.SignedAngle(flatRest, flatWant, Vector3.up);
            if (Mathf.Abs(yaw) <= maxTurn) return want;
            float down = Mathf.Atan2(-want.y, flatWant.magnitude) * Mathf.Rad2Deg;
            var turned = Quaternion.AngleAxis(Mathf.Sign(yaw) * maxTurn, Vector3.up) * flatRest.normalized;
            return Quaternion.AngleAxis(down, Vector3.Cross(Vector3.up, turned)) * turned * want.magnitude;
        }
    }
}
