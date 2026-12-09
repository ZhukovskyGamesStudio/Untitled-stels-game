using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A knocked-out body dragged along the floor by one ankle (pure, unit tested): the robot's hand holds the ankle, the
    /// hips follow it as on a rope the leg's length, the chest follows the hips as on a rod, the hands trail the shoulders
    /// on ropes the arms' length. Nothing moves until its rope is taut — a heavy body on a floor has no swing of its own —
    /// so a turn of the robot swings the body round behind it and the arms end up stretched over the head. Every peer
    /// runs it by itself from the robot's place: the body is in the same place for everyone within a hand's width.
    /// </summary>
    public static class DragRules
    {
        /// <summary>How far the held ankle is from its hip, a share of the leg's length (the knee stays a little bent).</summary>
        public const float LegTaut = 0.94f;
        /// <summary>How far a trailing wrist is from its shoulder, a share of the arm's length.</summary>
        public const float ArmTaut = 0.92f;
        /// <summary>How high over the floor the lying body's hips, chest and wrists are, metres for a person of the model's height.</summary>
        public const float HipLift = 0.12f, ChestLift = 0.13f, HandLift = 0.05f;
        /// <summary>The body was picked up away from the hand: metres a second its rope shortens to the leg's length.</summary>
        public const float TakeUp = 1.6f;
        /// <summary>Seconds the limbs take to go from the lying take into the drag and back.</summary>
        public const float Ease = 0.35f;
        /// <summary>The hand went further than this in a frame (a robot set down elsewhere): the body is laid out behind it anew.</summary>
        public const float Jump = 3f;
        /// <summary>How far behind the robot's hand the hips lie when the body is laid out anew, metres.</summary>
        public const float Behind = 0.8f;
        /// <summary>The hips are never pulled closer under the hand than this share of the leg (a hand held high: the hips hang off the floor instead).</summary>
        public const float StandOff = 0.55f;
        /// <summary>Held back by a wall or a table's leg, a rope stretches to this many of its lengths — then the body comes through.</summary>
        public const float Give = 1.35f;
        /// <summary>The free leg lies between this far inwards and this far out to its own side of the way the body is dragged, degrees.</summary>
        public const float SplayIn = -8f, SplayOut = 78f;
        /// <summary>How high the free ankle and the back of the head lie over the floor, metres for a person of the model's height.</summary>
        public const float AnkleLift = 0.07f, HeadLift = 0.09f;
        /// <summary>How far behind the neck the head's weight trails, metres for a person of the model's height, and how far it rolls off the body's line, degrees.</summary>
        public const float HeadRope = 0.22f, HeadRoll = 55f;

        /// <summary>Where the robot's hand holds the ankle: <paramref name="offset"/> in the robot's own frame (RobotTraits.DragGrip).</summary>
        public static Vector3 Grip(Vector3 robot, Quaternion turn, Vector3 offset) => robot + turn * offset;

        /// <summary>
        /// A point on the floor pulled by <paramref name="lead"/> on a rope: where it is, unless that is further than
        /// <paramref name="rope"/> from the lead — then straight towards the lead until it is not. Its height stays (the
        /// floor's): only the level part of the rope is taken up. <paramref name="rod"/>: a rod, not a rope — pushed out
        /// to its length too (the chest behind the hips).
        /// </summary>
        public static Vector3 Trail(Vector3 point, Vector3 lead, float rope, bool rod = false)
        {
            float dy = point.y - lead.y;
            float level = Mathf.Sqrt(Mathf.Max(0f, rope * rope - dy * dy));
            var off = new Vector3(point.x - lead.x, 0f, point.z - lead.z);
            float d = off.magnitude;
            if (d <= level && !rod) return point;
            if (d < 1e-5f) return point; // (right under the lead: no way to go)
            off *= level / d;
            return new Vector3(lead.x + off.x, point.y, lead.z + off.z);
        }

        /// <summary>
        /// <see cref="Trail"/> over a floor that is not level: the point is put on the floor under it (<paramref name="floor"/>:
        /// the floor's height under a point, NaN where there is none — the height stays), <paramref name="lift"/> over it,
        /// pulled, and put on the floor where it came to.
        /// </summary>
        /// <param name="sweep">What is in the way: from a point towards another, where it gets to (null: nothing is). Held
        /// back until the rope is stretched to <see cref="Give"/>, then it comes through.</param>
        public static Vector3 Pull(Vector3 point, Vector3 lead, float rope, float lift, System.Func<Vector3, float> floor, bool rod = false,
                                   System.Func<Vector3, Vector3, Vector3> sweep = null)
        {
            point = OnFloor(point, lift, floor);
            var to = Trail(point, lead, rope, rod);
            if (sweep != null && to != point)
            {
                var got = sweep(point, to);
                float far = (got - lead).magnitude;
                // (a rod squeezed short against a wall gives the same way)
                to = far > rope * Give || (rod && far < rope / Give) ? to : got;
            }
            to = OnFloor(to, lift, floor);
            return sweep != null ? to : Trail(to, lead, rope, rod);
        }

        /// <summary>
        /// The hips behind the hand that holds the ankle: pulled like any point (<see cref="Pull"/>), but never closer under
        /// the hand than <see cref="StandOff"/> of the leg — a hand too high for the leg to reach the floor from (a short
        /// robot's arm) lifts the hips off it instead: the body hangs by the leg, its shoulders drag.
        /// </summary>
        public static Vector3 Hips(Vector3 hips, Vector3 grip, float rope, float leg, float lift, System.Func<Vector3, float> floor,
                                   System.Func<Vector3, Vector3, Vector3> sweep = null)
        {
            hips = OnFloor(hips, lift, floor);
            float dy = hips.y - grip.y;
            float level = Mathf.Max(Mathf.Sqrt(Mathf.Max(0f, rope * rope - dy * dy)), Mathf.Min(leg * StandOff, rope));
            // (the level part alone: a rope as long as that at the hand's own height)
            var to = Trail(new Vector3(hips.x, grip.y, hips.z), grip, level);
            to.y = hips.y;
            if (sweep != null && to != hips)
            {
                var got = sweep(hips, to);
                if (Flat(got, grip) <= level * Give) to = got;
            }
            to = OnFloor(to, lift, floor);
            float flat = Flat(to, grip);
            float hang = grip.y - Mathf.Sqrt(Mathf.Max(0f, rope * rope - flat * flat));
            if (flat <= rope && hang > to.y) to.y = hang;
            return to;
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>
        /// The free leg's ankle kept where a leg can lie: within <see cref="SplayIn"/>..<see cref="SplayOut"/> of the way
        /// the body is dragged (<paramref name="forward"/>, towards its feet), out to its own <paramref name="side"/> —
        /// trailing on the floor it would fold back along the trunk, which a hip does not do. Its distance from the hip
        /// stays, and is not less than <paramref name="least"/> (the knee is not jammed shut).
        /// </summary>
        public static Vector3 Splay(Vector3 ankle, Vector3 hip, Vector3 forward, Vector3 side, float least)
        {
            forward.y = 0f; side.y = 0f;
            if (forward.sqrMagnitude < 1e-8f || side.sqrMagnitude < 1e-8f) return ankle;
            forward.Normalize(); side.Normalize();
            var off = new Vector3(ankle.x - hip.x, 0f, ankle.z - hip.z);
            float d = Mathf.Max(off.magnitude, least);
            float angle = off.sqrMagnitude < 1e-8f ? 0f : Mathf.Atan2(Vector3.Dot(off, side), Vector3.Dot(off, forward)) * Mathf.Rad2Deg;
            angle = Mathf.Clamp(angle, SplayIn, SplayOut) * Mathf.Deg2Rad;
            var at = hip + (forward * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * d;
            return new Vector3(at.x, ankle.y, at.z);
        }

        /// <summary>
        /// How the limp head rolls: the turn that takes the body's line past the neck (<paramref name="along"/>, from the
        /// chest to the head) towards where the head's weight trails (<paramref name="to"/>, from the neck), no further
        /// than <see cref="HeadRoll"/>.
        /// </summary>
        public static Quaternion Loll(Vector3 along, Vector3 to)
        {
            if (along.sqrMagnitude < 1e-8f || to.sqrMagnitude < 1e-8f) return Quaternion.identity;
            var turn = Quaternion.FromToRotation(along, to);
            return Quaternion.RotateTowards(Quaternion.identity, turn, HeadRoll);
        }

        static Vector3 OnFloor(Vector3 point, float lift, System.Func<Vector3, float> floor)
        {
            float y = floor != null ? floor(point) : float.NaN;
            if (!float.IsNaN(y)) point.y = y + lift;
            return point;
        }

        /// <summary>
        /// How the body lies: on its back, the feet towards the hand that drags it — the model's forward runs from the chest
        /// to the hips (the lying take has the head to the rear), tipped with the floor on stairs. No length between the
        /// two: <paramref name="was"/>.
        /// </summary>
        public static Quaternion Lie(Vector3 hips, Vector3 chest, Quaternion was)
        {
            var along = hips - chest;
            var level = new Vector3(along.x, 0f, along.z);
            if (level.sqrMagnitude < 1e-6f) return was;
            return Quaternion.LookRotation(along, Vector3.up);
        }

        /// <summary>
        /// The rope between the hand and the hips this frame: the leg's taut length, and what is left of the slack the
        /// body was picked up with (<paramref name="slack"/>, taken up at <see cref="TakeUp"/>) — the body is not snatched
        /// to the hand in a frame.
        /// </summary>
        public static float Rope(float leg, ref float slack, float dt)
        {
            slack = Mathf.Max(0f, slack - TakeUp * dt);
            return leg * LegTaut + slack;
        }

        /// <summary>The slack a body is picked up with: how much further its hips lie from the hand than the taut leg reaches.</summary>
        public static float Slack(Vector3 hips, Vector3 grip, float leg) => Mathf.Max(0f, (hips - grip).magnitude - leg * LegTaut);

        /// <summary>Laid out anew behind the hand (the robot was set down elsewhere): the hips <see cref="Behind"/> it, the chest further on.</summary>
        public static void LayOut(Vector3 grip, Vector3 back, float trunk, out Vector3 hips, out Vector3 chest)
        {
            back.y = 0f;
            back = back.sqrMagnitude > 1e-6f ? back.normalized : Vector3.back;
            hips = grip + back * Behind;
            chest = hips + back * trunk;
        }
    }
}
