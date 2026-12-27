using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// How a hand takes a round knob on an upright panel (pure): where on its rim the index fingertip lies and which way the hand comes
    /// to it, the other fingers and the thumb closing round the rest of the rim by the hand's shape.
    /// </summary>
    public readonly struct KnobHold
    {
        /// <summary>How far the fingers point up along the panel instead of straight into it, degrees: a knob one looks down at hides behind a hand put straight in, and behind its sleeve.</summary>
        internal readonly float Tilt;
        /// <summary>How far the hand comes from its own side instead of from right below, degrees.</summary>
        internal readonly float Lean;
        /// <summary>How far from the knob's top, towards the other side, the index fingertip lies on its rim, degrees: the rest of the fingers go on round it from there.</summary>
        internal readonly float Across;
        /// <summary>How far behind the knob's face the index fingertip's pad lies and how far off its rim (the flesh between them), metres.</summary>
        public readonly float Deep, Off;
        /// <summary>How far before the knob the hand swings on its way up to it and as it lets go, metres (a person of size 1): straight from under it, the turning hand's fingers went through it.</summary>
        public readonly float Before;
        /// <summary>How much less the thumb folds for a person a whole size taller: the knob does not grow with the hand, a big hand's thumb would hang under it and a small one's go into it.</summary>
        internal readonly float ThumbBySize;
        /// <summary>The hand on the knob (a person of size 1; anyone — <see cref="OnFor"/>), and opened for a new hold.</summary>
        public readonly HandShape On, Open;

        KnobHold(float tilt, float lean, float across, float deep, float off, float before, float thumbBySize, HandShape on, HandShape open)
            => (Tilt, Lean, Across, Deep, Off, Before, ThumbBySize, On, Open) = (tilt, lean, across, deep, off, before, thumbBySize, on, open);

        /// <summary>A safe's dial, low before one's knees: the fingers straight in over its top.</summary>
        public static readonly KnobHold Safe = new(12f, 0f, 0f, 0.012f, 0f, 0f, 0f, HandShape.Knob, HandShape.KnobOpen);

        /// <summary>A charging room's power dial, nearly ten centimetres across: the hand comes up to it from below, its back to the eyes, all the fingertips over the rim, the thumb under it.</summary>
        public static readonly KnobHold Power = new(57f, 25f, 45f, 0.02f, 0.008f, 0.1f, 0.6f, HandShape.BigKnob, HandShape.BigKnobOpen);

        /// <summary>The hand on the knob for a person of this size (1 — the model's own).</summary>
        public HandShape OnFor(float size)
        {
            var shape = On;
            shape.Thumb -= ThumbBySize * (size - 1f);
            return shape;
        }

        /// <summary>
        /// The hand on a knob facing <paramref name="outward"/>, turned about it by <paramref name="roll"/> degrees: from the knob's middle to
        /// the index fingertip (<paramref name="rim"/>, a unit), where the fingers point and the palm faces.
        /// </summary>
        public void Place(Vector3 outward, float roll, bool left, out Vector3 rim, out Vector3 finger, out Vector3 palm)
        {
            outward = outward.normalized;
            var up = Vector3.ProjectOnPlane(Vector3.up, outward);
            up = up.sqrMagnitude > 1e-4f ? up.normalized : Vector3.up;
            float side = left ? 1f : -1f, tilt = Tilt * Mathf.Deg2Rad;
            rim = Quaternion.AngleAxis(roll + side * Across, outward) * up;
            up = Quaternion.AngleAxis(roll + side * Lean, outward) * up;
            finger = up * Mathf.Sin(tilt) - outward * Mathf.Cos(tilt);
            palm = -up * Mathf.Cos(tilt) - outward * Mathf.Sin(tilt);
        }
    }
}
