using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How a gun arm aims (pure; the gunner, the user 2026-12-18: «the laser always forward along the arm, the robot aims the
    /// arm itself by inverse kinematics»): two links, the shoulder and the elbow, and the gun's bore fixed in the forearm. The
    /// shoulder takes <see cref="ShoulderShare"/> of the turn, the elbow then lays the bore exactly on the target. Everything in
    /// the model's space: the joints and a point on the bore as modelled (at rest), the bore's rest direction.
    /// </summary>
    public static class GunArmMath
    {
        /// <summary>The share of the turn the shoulder takes; the elbow does the rest.</summary>
        public const float ShoulderShare = 0.45f;

        /// <summary>The bore turns no further than this from its rest direction, degrees (it never aims back through the body).</summary>
        public const float MaxTurn = 75f;

        /// <summary>
        /// The arm's pose aiming the bore at <paramref name="target"/>: the upper arm's turn about <paramref name="shoulder"/>,
        /// where the elbow then is, and the forearm's whole turn (both turns from the rest pose, in the model's space).
        /// </summary>
        public static (Quaternion upper, Vector3 elbowAt, Quaternion fore) Aim(Vector3 shoulder, Vector3 elbow, Vector3 bore, Vector3 boreDir, Vector3 target)
        {
            boreDir.Normalize();
            var turn = Quaternion.FromToRotation(boreDir, Clamp(boreDir, target - bore));
            var upper = Quaternion.Slerp(Quaternion.identity, turn, ShoulderShare);
            var e = shoulder + upper * (elbow - shoulder);
            var fore = upper; // (the forearm rides the upper arm, then turns at the elbow)
            for (int i = 0; i < 6; i++)
            {
                var b = e + fore * (bore - elbow);
                var d = fore * boreDir;
                fore = Quaternion.FromToRotation(d, Clamp(boreDir, target - b)) * fore;
            }
            return (upper, e, fore);
        }

        /// <summary>Where the bore is and points for a pose (the model's space).</summary>
        public static (Vector3 at, Vector3 dir) Bore(Vector3 elbow, Vector3 bore, Vector3 boreDir, Vector3 elbowAt, Quaternion fore)
            => (elbowAt + fore * (bore - elbow), (fore * boreDir).normalized);

        /// <summary>A direction no further than <see cref="MaxTurn"/> from the rest direction.</summary>
        static Vector3 Clamp(Vector3 rest, Vector3 want)
        {
            if (want.sqrMagnitude < 1e-8f) return rest;
            want.Normalize();
            float angle = Vector3.Angle(rest, want);
            return angle <= MaxTurn ? want : Vector3.Slerp(rest, want, MaxTurn / angle).normalized;
        }
    }
}
