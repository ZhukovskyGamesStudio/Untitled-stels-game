using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// How the whole body helps a hand reach a point (pure, tested): the shoulder girdle goes with a raised arm, the trunk
    /// leans towards what is out of the arm's reach, the knees bend for what is low. One rule for every hand that goes to
    /// a place in the world (<c>HumanRigReach</c>, a held thing's grip, a ladder's rung).
    /// </summary>
    public static class ReachRules
    {
        /// <summary>
        /// The scapulohumeral rhythm — the same numbers as the takes (Tools/Blender/humanlib/trunk.py, girdle_lift): the first
        /// <see cref="GirdleFree"/> degrees of raising an arm are its own joint's, then the collar bone lifts the shoulder's
        /// point <see cref="GirdleShare"/> of every degree more, up to <see cref="GirdleMost"/>.
        /// </summary>
        public const float GirdleFree = 30f, GirdleShare = 0.28f, GirdleMost = 38f;
        /// <summary>How far the collar bone swings forward after an arm pointing ahead, and back after one pointing behind, degrees (trunk.py, girdle_ahead).</summary>
        public const float GirdleAhead = 16f, GirdleBack = 10f;

        /// <summary>How far the collar bone lifts the shoulder's point (degrees) for an arm raised <paramref name="raised"/> degrees from hanging.</summary>
        public static float GirdleLift(float raised) => Mathf.Clamp((raised - GirdleFree) * GirdleShare, 0f, GirdleMost);

        /// <summary>How far the collar bone swings forward (degrees; back: negative) for an arm whose direction is <paramref name="ahead"/> (−1…1) to the body's front.</summary>
        public static float GirdleSwing(float ahead) => Mathf.Clamp01(ahead) * GirdleAhead + Mathf.Clamp(ahead, -1f, 0f) * GirdleBack;

        /// <summary>The collar bone's length, from the breastbone's notch to the shoulder's point, metres for a person of scale 1.</summary>
        public const float Clavicle = 0.15f;

        /// <summary>
        /// How far the shoulder girdle carries the shoulder's joint for an arm pointing from <paramref name="shoulder"/> at
        /// <paramref name="target"/> (<see cref="GirdleLift"/> up, <see cref="GirdleSwing"/> along the way to it): a raised arm's
        /// shoulder comes up to meet the thing, so the trunk need not bow for it.
        /// </summary>
        public static Vector3 GirdleCarry(Vector3 shoulder, Vector3 target, Vector3 up, float size)
        {
            var to = target - shoulder;
            if (to.sqrMagnitude < 1e-8f) return Vector3.zero;
            var dir = to.normalized;
            var level = Vector3.ProjectOnPlane(dir, up);
            float lift = GirdleLift(Vector3.Angle(-up, dir)) * Mathf.Deg2Rad, swing = GirdleSwing(level.magnitude) * Mathf.Deg2Rad;
            float bone = Clavicle * size;
            return up * (bone * Mathf.Sin(lift)) + (level.sqrMagnitude > 1e-8f ? level.normalized * (bone * Mathf.Sin(swing)) : Vector3.zero);
        }

        /// <summary>The most the shoulder is put forward after a hand that does not get to what it holds, degrees of the collar bone; the arm is then straight but for this share.</summary>
        public const float StretchMost = 24f, StretchArm = 0.985f;

        /// <summary>
        /// How far the collar bone turns the shoulder's point towards <paramref name="target"/> (degrees), no more than it takes
        /// for an <paramref name="arm"/> of this length to get there, nor than <see cref="StretchMost"/>: a driver of short arms
        /// puts the shoulder forward to the far side of the wheel.
        /// </summary>
        /// <param name="collar">The collar bone's root.</param>
        public static float Stretch(Vector3 collar, Vector3 shoulder, Vector3 target, float arm)
        {
            float reach = arm * StretchArm;
            if ((target - shoulder).magnitude <= reach) return 0f;
            float lo = 0f, hi = StretchMost;
            for (int i = 0; i < 10; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if ((target - Stretched(collar, shoulder, target, mid)).magnitude > reach) lo = mid;
                else hi = mid;
            }
            return hi;
        }

        /// <summary>
        /// How much of <see cref="Stretch"/> a shoulder gives a held thing, by the way to its hand from the shoulder: all of it to
        /// a hand out before it or over it, none to one going down to the pocket (the shoulder went to the hip with it).
        /// </summary>
        public static float Raised(Vector3 toHand, Vector3 up, Vector3 ahead)
        {
            var way = toHand.normalized;
            float over = Mathf.Max(0f, Vector3.Dot(way, up)), before = Mathf.Max(0f, Vector3.Dot(way, ahead));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.77f, 0.96f, Mathf.Sqrt(over * over + before * before))); // (50° and 74° up from hanging)
        }

        /// <summary>Where the shoulder's point is with the collar bone turned <paramref name="degrees"/> towards <paramref name="target"/>.</summary>
        public static Vector3 Stretched(Vector3 collar, Vector3 shoulder, Vector3 target, float degrees) =>
            collar + Vector3.RotateTowards(shoulder - collar, target - collar, degrees * Mathf.Deg2Rad, 0f);

        /// <summary>
        /// How far from the shoulder a hand is held without effort, a share of the arm's length: a straight, locked arm is
        /// not how a person reaches — past this the body comes along.
        /// </summary>
        public const float Comfort = 0.92f;
        /// <summary>The most the trunk leans towards a thing, degrees (bent at the hips and the loins).</summary>
        public const float MostLean = 75f;
        /// <summary>
        /// Under this height over the floor a thing is reached by bending the knees too, metres for a person of scale 1; for
        /// every metre lower the hips go <see cref="DropShare"/> of it down, at most <see cref="MostDrop"/>.
        /// </summary>
        public const float KneeHigh = 0.75f, DropShare = 0.8f, MostDrop = 0.5f;

        /// <summary>What the body does for a hand: the hips down by <see cref="Drop"/> metres, the trunk leant <see cref="Lean"/> degrees about <see cref="Axis"/> (through the hips).</summary>
        public readonly struct Help
        {
            public readonly float Drop, Lean;
            public readonly Vector3 Axis;
            public Help(float drop, float lean, Vector3 axis) { Drop = drop; Lean = lean; Axis = axis; }
            public static readonly Help None = new(0f, 0f, Vector3.right);
        }

        /// <summary>
        /// What the body does so a hand reaches <paramref name="target"/>: its shoulder at <paramref name="shoulder"/>, the
        /// arm <paramref name="arm"/> long, the hips at <paramref name="hips"/>, the floor at <paramref name="floor"/>
        /// (height), <paramref name="up"/> the body's up, <paramref name="size"/> its scale. A low thing: the knees bend first;
        /// then the trunk leans towards the thing, the least that brings the shoulder within <see cref="Comfort"/> of it, but
        /// no further than <paramref name="most"/> degrees: for a low thing the knees bend deeper then. The hips go down no
        /// further than <paramref name="deepest"/> metres (0: down on its knees already) — the trunk leans the more for it.
        /// </summary>
        public static Help For(Vector3 shoulder, float arm, Vector3 hips, float floor, Vector3 up, float size, Vector3 target,
            float most = MostLean, float deepest = float.PositiveInfinity)
        {
            up = up.normalized;
            var axis = Vector3.right;
            float Lean(float drop) => LeanFor(shoulder - up * drop, arm, hips - up * drop, up, size, target, out axis);
            float low = KneeHigh * size - (Vector3.Dot(target, up) - floor), limit = Mathf.Min(MostDrop * size, deepest);
            float drop = Mathf.Clamp(low * DropShare, 0f, limit);
            float lean = Lean(drop);
            if (low > 0f && lean > most && drop < limit)
            {
                float lo = drop, hi = limit;
                if (Lean(limit) <= most)
                    for (int i = 0; i < 10; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (Lean(mid) > most) lo = mid;
                        else hi = mid;
                    }
                drop = hi;
                lean = Lean(drop);
            }
            return new Help(drop, Mathf.Min(lean, most), axis);
        }

        /// <summary>
        /// How far the trunk leans (degrees, about <paramref name="axis"/> through the hips — level, across the way from the
        /// shoulder to the thing) so a hand reaches <paramref name="target"/>: the least lean that brings the shoulder within
        /// <see cref="Comfort"/> of the arm's length; if none does, the lean that brings it closest — none at all where
        /// leaning does not help (a thing high overhead: bowing only takes the shoulder from it).
        /// </summary>
        public static float LeanFor(Vector3 shoulder, float arm, Vector3 hips, Vector3 up, float size, Vector3 target, out Vector3 axis)
        {
            up = up.normalized;
            axis = Vector3.right;
            float reach = arm * Comfort;
            if ((target - shoulder - GirdleCarry(shoulder, target, up, size)).magnitude <= reach) return 0f;
            // the way from the reaching arm's shoulder, not from the hips: a thing a little to the side of the middle is reached
            // by bowing ahead, the arm going to the side — the trunk leans aside only for a thing well out to the side
            var way = Vector3.ProjectOnPlane(target - shoulder, up);
            if (way.sqrMagnitude < 1e-8f) way = Vector3.ProjectOnPlane(shoulder - hips, up);
            if (way.sqrMagnitude < 1e-8f) return 0f;
            axis = Vector3.Cross(up, way.normalized);
            var ax = axis;
            float Gap(float degrees)
            {
                var s = Leant(shoulder, hips, ax, up, degrees, size);
                return (target - s - GirdleCarry(s, target, up, size)).magnitude;
            }
            // the first lean that is close enough, in steps; then halved down to it
            float best = 0f, bestGap = Gap(0f);
            for (float l = LeanStep; l <= MostLean + 1e-3f; l += LeanStep)
            {
                float g = Gap(l);
                if (g <= reach)
                {
                    float lo = l - LeanStep, hi = l;
                    for (int i = 0; i < 12; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (Gap(mid) > reach) lo = mid;
                        else hi = mid;
                    }
                    return hi;
                }
                if (g < bestGap) { best = l; bestGap = g; }
            }
            return Gap(0f) - bestGap > LeanWorth * size ? best : 0f;
        }

        /// <summary>The steps a lean is tried in, degrees, and the least it must bring the hand closer to be worth it, metres.</summary>
        const float LeanStep = 5f, LeanWorth = 0.02f;

        /// <summary>
        /// How far the hips go back as the trunk bows forward, metres at a full bow for a person of scale 1 — the body's
        /// weight kept over the feet (a person bowing to the floor pushes the seat back, he does not tip over his toes).
        /// </summary>
        public const float HipsBack = 0.2f;

        /// <summary>Where the hips go for a lean of <paramref name="degrees"/> about <paramref name="axis"/>: back, away from the way the trunk leans.</summary>
        public static Vector3 HipsShift(Vector3 axis, Vector3 up, float degrees, float size) =>
            -Vector3.Cross(axis, up).normalized * (HipsBack * size * Mathf.Sin(degrees * Mathf.Deg2Rad));

        /// <summary>Where a point of the trunk goes when it leans <paramref name="degrees"/> about <paramref name="axis"/> through the hips (the hips going back: <see cref="HipsShift"/>).</summary>
        public static Vector3 Leant(Vector3 point, Vector3 hips, Vector3 axis, Vector3 up, float degrees, float size) =>
            hips + HipsShift(axis, up, degrees, size) + Quaternion.AngleAxis(degrees, axis) * (point - hips);

        /// <summary>
        /// Which way an elbow points off the line from the shoulder to the wrist: down, out and a little back — in the body's
        /// axes, not the wrist's (an elbow placed off the wrist sat under a hand held up before the chest, and over it — bent
        /// backwards — once the hand went down to the hip).
        /// </summary>
        public const float ElbowDown = 1f, ElbowOut = 0.6f, ElbowBack = 0.4f;

        /// <summary>
        /// A point the elbow leans to for a wrist at <paramref name="wrist"/>, the shoulder at <paramref name="shoulder"/>
        /// (<paramref name="up"/>, <paramref name="ahead"/> the body's axes, <paramref name="outward"/> away from it on the
        /// arm's side): off the middle of the line between them, <paramref name="reach"/> metres. An arm hanging by the side
        /// bends its elbow back (the hand comes forward), one held ahead bends it down and out, one raised bends it out.
        /// </summary>
        public static Vector3 ElbowPole(Vector3 shoulder, Vector3 wrist, Vector3 up, Vector3 ahead, Vector3 outward, float reach)
        {
            var line = wrist - shoulder;
            var lean = -up.normalized * ElbowDown + outward.normalized * ElbowOut - ahead.normalized * ElbowBack;
            var off = line.sqrMagnitude > 1e-10f ? Vector3.ProjectOnPlane(lean, line.normalized) : lean;
            if (off.sqrMagnitude < 1e-8f) off = outward;
            return (shoulder + wrist) * 0.5f + off.normalized * reach;
        }

        /// <summary>How a lean is shared along the trunk: the pelvis (at the hips), the loins, the chest.</summary>
        public const float PelvisShare = 0.55f, LoinsShare = 0.3f, ChestShare = 0.15f;
    }
}
