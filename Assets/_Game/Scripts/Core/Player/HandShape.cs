using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A hand's shape as numbers (pure, tested): how far each finger is curled (0 straight … 1 a whole fist), how much of
    /// the curl is in the knuckle or in the two outer joints (a hook: the knuckle straight, the fingers bent — a drawer's
    /// handle), how far the fingers fan out, how far the thumb is folded over to the palm. A shape is put on any hand's
    /// bones by the rig (<c>HumanRigFingers</c>); the shapes a person's hand takes most are the presets.
    /// </summary>
    [System.Serializable]
    public struct HandShape
    {
        /// <summary>The curl of the index, middle, ring and little fingers (0 straight … 1 a fist).</summary>
        internal float Index, Middle, Ring, Little;
        /// <summary>The thumb folded towards the palm (0 out in the palm's plane, as on a table … 1 over the fingers).</summary>
        internal float Thumb;
        /// <summary>How much of the curl is in the outer joints instead of the knuckle (0 a fist's share … 1 a hook: the knuckle straight).</summary>
        internal float Hook;
        /// <summary>The fingers fanned out (0 together … 1 spread wide).</summary>
        internal float Spread;
        /// <summary>How far the thumb's pad is laid on a finger (0 where its curl puts it … 1 on it).</summary>
        internal float Oppose;
        /// <summary>Which finger the thumb is laid on: 0 the index finger's pad (a pinch) … 1 the tucked middle finger's middle bone (a pointing hand, a fist).</summary>
        internal float OnMiddle;

        public HandShape(float index, float middle, float ring, float little, float thumb, float hook = 0f, float spread = 0f, float oppose = 0f, float onMiddle = 0f)
        {
            Index = index; Middle = middle; Ring = ring; Little = little; Thumb = thumb; Hook = hook; Spread = spread; Oppose = oppose; OnMiddle = onMiddle;
        }

        /// <summary>Which finger the thumb is laid on (0 the index's pad … 1 the middle finger's middle bone).</summary>
        public float ThumbOnMiddle => Mathf.Clamp01(OnMiddle);

        /// <summary>How far the thumb's pad is laid on the index finger's pad (0 … 1).</summary>
        public float Opposed => Mathf.Clamp01(Oppose);

        /// <summary>A finger's curl by its number (1 index … 4 little; 0 the thumb).</summary>
        public float Curl(int finger) => finger switch { 0 => Thumb, 1 => Index, 2 => Middle, 3 => Ring, _ => Little };

        /// <summary>
        /// A hand at rest, hanging or lying: each finger curled a little more than the one before it, from the index to the
        /// little finger (the cascade a loose hand always shows), the thumb loose by the index.
        /// </summary>
        public static readonly HandShape Relaxed = new(0.16f, 0.22f, 0.28f, 0.34f, 0.4f, 0.2f, 0.1f);
        /// <summary>The index finger out, the rest tucked, the thumb over the middle finger: pressing a key, a button.</summary>
        public static readonly HandShape Point = new(0.04f, 0.78f, 0.84f, 0.86f, 0.75f, 0f, 0f, 1f, 1f);
        /// <summary>The fingers straight and a little apart: a palm laid on a table, a wall, a door to push.</summary>
        public static readonly HandShape Flat = new(0f, 0f, 0f, 0.02f, 0f, 0f, 0.3f);
        /// <summary>The index finger's pad to the thumb's, the rest loosely in: a small knob, a dial, a key turned.</summary>
        public static readonly HandShape Pinch = new(0.42f, 0.56f, 0.62f, 0.66f, 0.5f, 0.3f, 0f, 1f);
        /// <summary>All the fingertips round a knob the size of a jar's lid, the thumb across from them: a safe's dial; and the same hand opened for a new hold.</summary>
        public static readonly HandShape Knob = new(0.36f, 0.38f, 0.42f, 0.48f, 0.5f, 0.4f, 0.5f), KnobOpen = new(0.22f, 0.24f, 0.28f, 0.34f, 0.3f, 0.3f, 0.7f);
        /// <summary>The same round a knob as big as the hand opens, the fingers nearly straight and coming along its panel from below (<see cref="KnobHold.Power"/>): a charging room's power dial.</summary>
        public static readonly HandShape BigKnob = new(0.2f, 0.205f, 0.205f, 0.385f, 0.473f, 0.44f, 0.03f), BigKnobOpen = new(0.06f, 0.08f, 0.09f, 0.3f, 0.58f, 0.4f, 0.3f);
        /// <summary>The knuckles straight, the fingers bent in a hook: a drawer's handle, a bag's strap, a rung pulled.</summary>
        public static readonly HandShape Hooked = new(0.55f, 0.58f, 0.6f, 0.62f, 0.3f, 1f);
        /// <summary>A whole fist, the thumb over the fingers.</summary>
        public static readonly HandShape Fist = new(1f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);

        /// <summary>A shape <paramref name="t"/> of the way from <paramref name="a"/> to <paramref name="b"/>.</summary>
        public static HandShape Lerp(HandShape a, HandShape b, float t)
        {
            t = Mathf.Clamp01(t);
            return new HandShape(Mathf.Lerp(a.Index, b.Index, t), Mathf.Lerp(a.Middle, b.Middle, t), Mathf.Lerp(a.Ring, b.Ring, t),
                Mathf.Lerp(a.Little, b.Little, t), Mathf.Lerp(a.Thumb, b.Thumb, t), Mathf.Lerp(a.Hook, b.Hook, t), Mathf.Lerp(a.Spread, b.Spread, t),
                Mathf.Lerp(a.Oppose, b.Oppose, t), Mathf.Lerp(a.OnMiddle, b.OnMiddle, t));
        }

        /// <summary>
        /// A whole fist's bend at each joint of a finger, degrees, from the knuckle out (the same as the grips' fist:
        /// Editor/HeldGripSolver) — the middle joint bends most, the last follows it (the two outer joints are tied by one tendon).
        /// </summary>
        public static readonly float[] FistJoints = { 84f, 100f, 62f };
        /// <summary>
        /// The thumb's three joints folded over the fingers, degrees, the first from the palm's plane (the grips' ThumbMost,
        /// with the first joint's rest hang to the palm's side), and how far it swings across the palm to the little finger.
        /// </summary>
        public static readonly float[] ThumbJoints = { 70f, 50f, 66f };
        public const float ThumbAcross = 35f;
        /// <summary>A hook's bend at the two outer joints, degrees (its knuckle stays straight).</summary>
        public static readonly float[] HookJoints = { 0f, 100f, 70f };
        /// <summary>How far the knuckle bends back on a straight finger (a flat hand's fingers lie a touch over straight), degrees.</summary>
        public const float KnuckleBack = 8f;
        /// <summary>How far a finger fans out from the middle one at a whole spread, degrees per finger.</summary>
        public const float SpreadStep = 7f;

        /// <summary>The bend of joint <paramref name="joint"/> (0 the knuckle … 2 the last) of finger <paramref name="finger"/> (0 the thumb … 4 the little), degrees.</summary>
        public float Bend(int finger, int joint)
        {
            float c = Mathf.Clamp01(Curl(finger));
            if (finger == 0) return ThumbJoints[joint] * c;
            float fist = FistJoints[joint] * c - (joint == 0 ? KnuckleBack * (1f - c) : 0f);
            float hook = HookJoints[joint] * c - (joint == 0 ? KnuckleBack * (1f - c) : 0f);
            return Mathf.Lerp(fist, hook, Mathf.Clamp01(Hook));
        }

        /// <summary>How far finger <paramref name="finger"/> (1 index … 4 little) fans away from the middle one, degrees (towards the thumb's side: positive); the thumb (0) swings across the palm as it folds.</summary>
        public float Fan(int finger) => finger <= 0 ? -ThumbAcross * Mathf.Clamp01(Thumb) : (2 - finger) * SpreadStep * Mathf.Clamp01(Spread);
    }
}
