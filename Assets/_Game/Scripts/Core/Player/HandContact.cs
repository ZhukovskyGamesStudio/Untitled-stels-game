using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// How a hand meets a surface (pure, tested): a fingertip pressing a point — the finger into the surface, tilted along
    /// the way the arm comes, the palm down — or a palm laid on it — the palm on the surface, the fingers on along the way
    /// the arm comes (up a wall). Gives the hand's turn from its own axes and where its wrist goes so the fingertip's pad
    /// or the palm's middle is on the point.
    /// </summary>
    public static class HandContact
    {
        /// <summary>How much of a pressing finger's direction is the way the arm comes, the rest straight into the surface.</summary>
        public const float TipTilt = 0.4f;

        /// <summary>
        /// A fingertip on a surface with the normal <paramref name="normal"/>, the arm coming the way <paramref name="approach"/>
        /// (from the shoulder): which way the finger points and which way the palm faces, world (<paramref name="up"/> the body's up).
        /// </summary>
        public static void Tip(Vector3 normal, Vector3 approach, Vector3 up, out Vector3 finger, out Vector3 palm)
        {
            normal.Normalize();
            finger = (-normal * (1f - TipTilt) + approach.normalized * TipTilt).normalized;
            if (Vector3.Dot(finger, normal) > -0.2f) finger = -normal;            // (an arm coming from behind the surface: straight in)
            palm = Vector3.ProjectOnPlane(-up, finger);
            if (palm.sqrMagnitude < 1e-4f) palm = Vector3.ProjectOnPlane(-approach, finger);   // (pressing straight down: the palm to the body)
            palm.Normalize();
        }

        /// <summary>
        /// A palm laid on a surface with the normal <paramref name="normal"/>, the arm coming the way <paramref name="approach"/>:
        /// the fingers on along that way (up, on a wall the arm reaches straight at), the palm on the surface.
        /// </summary>
        public static void Flat(Vector3 normal, Vector3 approach, Vector3 up, out Vector3 finger, out Vector3 palm)
        {
            palm = -normal.normalized;
            finger = Vector3.ProjectOnPlane(approach, palm);
            if (finger.sqrMagnitude < 0.04f * approach.sqrMagnitude) finger = Vector3.ProjectOnPlane(up, palm);
            if (finger.sqrMagnitude < 1e-6f) finger = Vector3.ProjectOnPlane(Vector3.forward, palm);
            finger.Normalize();
        }

        /// <summary>
        /// The hand bone's turn that points its own <paramref name="fingerLocal"/> (wrist to knuckles) along <paramref name="finger"/>
        /// and its own <paramref name="palmLocal"/> (out of the palm) along <paramref name="palm"/>.
        /// </summary>
        public static Quaternion Turn(Vector3 fingerLocal, Vector3 palmLocal, Vector3 finger, Vector3 palm)
        {
            palm = Vector3.ProjectOnPlane(palm, finger);
            palmLocal = Vector3.ProjectOnPlane(palmLocal, fingerLocal);
            return Quaternion.LookRotation(finger, palm) * Quaternion.Inverse(Quaternion.LookRotation(fingerLocal, palmLocal));
        }

        /// <summary>Where the wrist goes for the hand turned <paramref name="turn"/> to have its point <paramref name="contact"/> (in the hand bone's frame, world-sized) on <paramref name="point"/>.</summary>
        public static Vector3 Wrist(Vector3 point, Quaternion turn, Vector3 contact) => point - turn * contact;
    }
}
