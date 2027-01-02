using UnityEngine;

namespace Stealth.Player
{
    /// <summary>What E does for the hands at a way up now (<see cref="PullUp"/>).</summary>
    public enum PullUpOffer
    {
        None,
        /// <summary>Right under it, too low yet: a jump brings the hands there.</summary>
        Jump,
        /// <summary>The hands reach its edge: E takes hold and pulls up.</summary>
        Grab,
    }

    /// <summary>
    /// Up by the arms (pure, tested): through an open grate in the ceiling, into a crawl way up in a wall. The player jumps
    /// under it, presses E while the hands are at its edge, and the body pulls itself in — no furniture to climb.
    /// </summary>
    public static class PullUp
    {
        /// <summary>The fingers of a raised arm this far over a standing head, metres.</summary>
        public const float HandsOver = 0.33f;
        /// <summary>The body this far outside the hole's own square still gets its hands on the edge, metres.</summary>
        public const float Beside = 0.3f;
        /// <summary>E pressed this long before the hands are there still counts, seconds.</summary>
        public const float Early = 0.3f;

        /// <summary>
        /// What E would do for feet at <paramref name="feet"/>, a body <paramref name="height"/> tall, at an edge at
        /// <paramref name="rim"/> (the middle of the hole, on the floor one gets to), <paramref name="half"/> the hole's half width.
        /// </summary>
        public static PullUpOffer Offer(Vector3 feet, float height, Vector3 rim, float half)
        {
            if (Mathf.Abs(feet.x - rim.x) > half + Beside || Mathf.Abs(feet.z - rim.z) > half + Beside) return PullUpOffer.None;
            float up = rim.y - feet.y;
            if (up < 0.35f || up > height + 2f) return PullUpOffer.None; // (in it already; another storey's)
            return up <= height + HandsOver ? PullUpOffer.Grab : PullUpOffer.Jump;
        }

        /// <summary>The share of the way the body hangs by its hands before it heaves itself up, and by which the feet are over the edge.</summary>
        public const float Hangs = 0.16f, Over = 0.74f;
        /// <summary>How far it sinks as the arms take its weight, metres.</summary>
        internal const float Sags = 0.07f;

        /// <summary>The eyes' height on the way (<paramref name="t"/> 0…1): a little down as the arms take the weight, then up in one heave.</summary>
        public static float Eyes(float from, float to, float t)
        {
            if (t < Hangs) return from - Sags * Mathf.SmoothStep(0f, 1f, t / Hangs);
            return Mathf.Lerp(from - Sags, to, HandMotion.MinJerk(Mathf.Clamp01((t - Hangs) / (Over - Hangs))));
        }

        /// <summary>
        /// The body's place over the floor: under the hole's middle as it rises, then from there aside onto the floor of the way
        /// (<paramref name="into"/>) — never through the edge.
        /// </summary>
        public static Vector2 Place(Vector2 from, Vector2 hole, Vector2 into, float t)
        {
            var at = Vector2.Lerp(from, hole, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.4f)));
            return Vector2.Lerp(at, into, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - Over) / (1f - Over))));
        }

        /// <summary>The hands hold the edge; after that they let go, the body on its knees in the way.</summary>
        public static bool HandsHold(float t) => t < Over + 0.06f;
        /// <summary>The body draws its knees up: from here on it is crouched.</summary>
        public static bool Crouched(float t) => t > 0.45f;
    }
}
