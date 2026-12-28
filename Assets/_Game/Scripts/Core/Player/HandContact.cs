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
        /// How a palm lies on a surface with the normal <paramref name="normal"/> that stands more or less upright, the arm coming the
        /// way <paramref name="approach"/>: degrees its fingers are turned from up along it to the left of who faces it (to their
        /// right: negative). At the shoulder's height up and a little in — to the person's other hand: away from their
        /// <paramref name="right"/>, a <paramref name="left"/> one to it —, at the waist's level inward, down to a low place: the wrist
        /// bends back no further than a wrist does; straight down along the arm's way at the waist it hung from it. On a leaf seen
        /// edge-on there is no inward: along the arm's way, a little up. NaN: the surface lies, the fingers go on along that way.
        /// </summary>
        public static float Slant(Vector3 normal, Vector3 approach, Vector3 up, Vector3 right, bool left)
        {
            normal = normal.normalized;
            var rise = Vector3.ProjectOnPlane(up.normalized, normal);
            float upright = rise.magnitude;
            if (upright < Lies) return float.NaN;
            rise /= upright;
            var inward = Vector3.Cross(rise, normal);
            float across = Vector3.Dot(inward, right.normalized) * (left ? 1f : -1f), side = across < 0f ? -1f : 1f;
            across *= side;
            var on = Vector3.ProjectOnPlane(approach.normalized, normal);
            float climbs = Vector3.Dot(on, rise);
            // (outward it leans with the arm only where the arm does not go down: there it swung round by the outer side)
            float most = SlantOut * Mathf.Clamp01(1f + 2f * climbs);
            float aside = SlantIn * upright * across + SlantOn * Mathf.Max(Vector3.Dot(on, inward) * side, Mathf.Lerp(-1f, -most, upright * across));
            return Mathf.Atan2(aside, SlantUp * upright + SlantOn * climbs) * Mathf.Rad2Deg * side;
        }

        // a surface rises by less than this for every metre of it: it lies; how much of the fingers' way is up and inward, and how
        // much the arm's (no more than so much of that outward: they never turn over that side)
        const float Lies = 0.05f, SlantUp = 0.9f, SlantIn = 0.5f, SlantOn = 1.6f, SlantOut = 0.25f;

        /// <summary>
        /// A palm laid on a surface with the normal <paramref name="normal"/>, the arm coming the way <paramref name="approach"/>:
        /// the palm on it, the fingers turned <paramref name="slant"/> degrees on it (<see cref="Slant"/>), or, NaN, on along the arm's way.
        /// </summary>
        public static void Flat(Vector3 normal, Vector3 approach, Vector3 up, float slant, out Vector3 finger, out Vector3 palm)
        {
            palm = -normal.normalized;
            var rise = Vector3.ProjectOnPlane(up.normalized, palm);
            if (!float.IsNaN(slant) && rise.sqrMagnitude >= Lies * Lies)
            {
                finger = Quaternion.AngleAxis(slant, palm) * rise.normalized;
                return;
            }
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

        /// <summary>How far off a surface the primary move aims, metres of a person of scale 1: a fingertip, a palm.</summary>
        public const float HoverTip = 0.03f, HoverPalm = 0.02f;

        /// <summary>The most a move lifts off a surface for its length: a key next to the one pressed is not reached over from high up.</summary>
        public const float HoverShare = 0.5f;

        /// <summary>How far off the surface a move of <paramref name="distance"/> metres aims (at most <paramref name="hover"/>).</summary>
        public static float Stand(float hover, float distance) => Mathf.Min(hover, distance * HoverShare);

        /// <summary>How far a pressing finger goes in (a key's, a button's travel), metres of a person of scale 1.</summary>
        public const float PressDepth = 0.004f;
        /// <summary>A tap's times: the finger in, held at the bottom, out, seconds.</summary>
        public const float TapIn = 0.07f, TapHold = 0.03f, TapOut = 0.1f;
        /// <summary>A whole tap's time, seconds.</summary>
        public const float TapTime = TapIn + TapHold + TapOut;

        /// <summary>How far in a tapping finger is (0 … 1 of <see cref="PressDepth"/>) <paramref name="t"/> seconds into its tap.</summary>
        public static float Tap(float t)
        {
            if (t <= 0f || t >= TapTime) return 0f;
            if (t < TapIn) return HandMotion.MinJerk(t / TapIn);
            if (t < TapIn + TapHold) return 1f;
            return 1f - HandMotion.MinJerk((t - TapIn - TapHold) / TapOut);
        }

        /// <summary>A finger's skin over its bones' line, metres of a person of scale 1 (no joint of it goes nearer a surface).</summary>
        public const float FingerSkin = 0.0095f;
        /// <summary>The most a finger's knuckle turns to keep it off a surface, degrees.</summary>
        public const float MostLift = 60f;

        /// <summary>
        /// The least turn about <paramref name="hinge"/> through <paramref name="chain"/>[0] (a finger's knuckle; positive:
        /// towards the palm) that keeps every other point of the chain <paramref name="radius"/> off the surface through
        /// <paramref name="surface"/> facing <paramref name="normal"/>, degrees; 0 if none is needed, the best one if none is
        /// enough (a finger laid on a table lifts off it, it does not sink in).
        /// </summary>
        public static float Lift(Vector3[] chain, Vector3 hinge, Vector3 surface, Vector3 normal, float radius)
        {
            float Clear(float a)
            {
                var q = Quaternion.AngleAxis(a, hinge);
                float least = float.MaxValue;
                for (int k = 1; k < chain.Length; k++)
                    least = Mathf.Min(least, Vector3.Dot(chain[0] + q * (chain[k] - chain[0]) - surface, normal) - radius);
                return least;
            }
            if (Clear(0f) >= 0f) return 0f;
            float best = 0f, bestClear = Clear(0f);
            for (float a = 1f; a <= MostLift; a += 1f)
                foreach (float x in new[] { a, -a })
                {
                    float c = Clear(x);
                    if (c >= 0f) return x;
                    if (c > bestClear) { best = x; bestClear = c; }
                }
            return best;
        }
    }
}
