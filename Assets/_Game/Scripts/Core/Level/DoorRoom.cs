using Stealth.Game;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>A door as it swings, in its own places (x across it, z out of it): <see cref="DoorRoom"/>.</summary>
    public readonly struct DoorSwing
    {
        /// <summary>How wide it is, metres.</summary>
        public readonly float Width;
        /// <summary>The side its leaves swing out to, ±1; 0: they slide.</summary>
        public readonly float Side;
        /// <summary>Each leaf's hinge, and how long it is, metres (0: no such leaf, or one that stays shut for people).</summary>
        internal readonly Vector3 HingeA, HingeB;
        internal readonly float LeafA, LeafB;

        public DoorSwing(float width, float side, Vector3 hingeA = default, float leafA = 0f, Vector3 hingeB = default, float leafB = 0f)
        {
            (Width, Side) = (width, side);
            (HingeA, LeafA) = (hingeA, leafA);
            (HingeB, LeafB) = (hingeB, leafB);
        }
    }

    /// <summary>
    /// Who is in a doorway (pure, tested): a door does not shut on them — and where whoever shuts it steps to be out of its
    /// way. Places are the door's own: x across it, z out of it.
    /// </summary>
    public static class DoorRoom
    {
        /// <summary>The doorway reaches this far out of the door's plane, metres: for a robot on both sides, for a person where the leaves swing.</summary>
        const float Deep = 0.5f;
        /// <summary>...for a person on the side the leaves do not come to: as far as a body is wide — one opens a door from right before it, looks in and shuts it.</summary>
        const float DeepBehind = 0.3f;
        /// <summary>...and this much past the frame's sides; a floor over or under does not count.</summary>
        const float Aside = 0.1f, High = 1.6f;
        /// <summary>A step up to a door ends this far before the doorway, metres.</summary>
        const float Before = 0.06f;

        /// <summary>Somebody at <paramref name="at"/> is in the way of a door <paramref name="width"/> metres wide.</summary>
        public static bool Has(Vector3 at, float width) => Within(at, width, Deep);

        /// <summary>A person is in its way, whose leaves swing out to <paramref name="leaves"/> (±1: to that side of the door; 0: they slide).</summary>
        public static bool HasPerson(Vector3 at, float width, float leaves) => Within(at, width, DeepOn(at.z, leaves));

        static bool Within(Vector3 at, float width, float deep) => Mathf.Abs(at.y) < High && Mathf.Abs(at.x) < width / 2f + Aside && Mathf.Abs(at.z) < deep;

        static float DeepOn(float z, float leaves) => z * leaves > 0f ? Deep : DeepBehind;

        /// <summary>The share (0…1) of a person's step from <paramref name="from"/> to <paramref name="to"/> that ends short of the doorway; 0 for one who stands in it.</summary>
        public static float StepShare(Vector3 from, Vector3 to, float width, float leaves)
        {
            float half = width / 2f + Aside + Before, enters = 0f, leavesIt = 1f;
            bool Slab(float a, float b, float lo, float hi)
            {
                if (Mathf.Abs(b - a) < 1e-6f) return a > lo && a < hi;
                float t0 = (lo - a) / (b - a), t1 = (hi - a) / (b - a);
                enters = Mathf.Max(enters, Mathf.Min(t0, t1));
                leavesIt = Mathf.Min(leavesIt, Mathf.Max(t0, t1));
                return enters < leavesIt;
            }
            bool through = Slab(from.x, to.x, -half, half) && Slab(from.z, to.z, -DeepOn(-1f, leaves) - Before, DeepOn(1f, leaves) + Before);
            return through ? enters : 1f;
        }

        /// <summary>A body's half width and a hand's breadth: a leaf that comes round passes this far before it, metres.</summary>
        const float Body = 0.3f;
        /// <summary>A leaf only passes through who stands where it comes round: they step out of its way no farther than this, metres.</summary>
        const float OutMost = 1f;

        /// <summary>
        /// The step (over the floor) of who shuts a door standing open from <paramref name="at"/>, wanting to come
        /// <paramref name="step"/> nearer to its handle: out of its way, if they stand in it (<see cref="StepOut"/>) — else as
        /// much of the step as keeps them out of it.
        /// </summary>
        public static Vector3 ShutStep(Vector3 at, Vector3 step, in DoorSwing door)
        {
            var aside = StepOut(at, door);
            if (aside != Vector3.zero) return aside;
            const int parts = 8;
            for (int i = parts; i > 0; i--)
            {
                var some = step * (i / (float)parts);
                if (StepOut(at + some, door) == Vector3.zero) return some;
            }
            return Vector3.zero;
        }

        /// <summary>
        /// The step out of a door's way for a person at <paramref name="at"/>: back out of the doorway on the side its leaves do not
        /// come to, or on ahead until they pass before them — whichever is nearer; none for one who is clear of it.
        /// </summary>
        public static Vector3 StepOut(Vector3 at, in DoorSwing door)
        {
            bool within = HasPerson(at, door.Width, door.Side);
            if (!within && !Swept(at, door.HingeA, door.LeafA, door.Side) && !Swept(at, door.HingeB, door.LeafB, door.Side)) return Vector3.zero;
            float behind = door.Side != 0f ? -door.Side : at.z > 0f ? 1f : -1f;
            var back = new Vector3(0f, 0f, behind * (DeepBehind + Before) - at.z);
            if (door.Side == 0f) return back;
            var ahead = at;
            for (int i = 0; i < 4; i++)
            {
                ahead = Past(Past(ahead, door.HingeA, door.LeafA, door.Side), door.HingeB, door.LeafB, door.Side);
                if (HasPerson(ahead, door.Width, door.Side)) ahead.z = door.Side * (Deep + Before);
            }
            ahead -= at;
            if (!within) return Vector3.ClampMagnitude(ahead, OutMost);
            return back.sqrMagnitude <= ahead.sqrMagnitude ? back : ahead;
        }

        /// <summary>A leaf comes round through a body at <paramref name="at"/> as it shuts (one who stands behind the open leaf is not in its way).</summary>
        static bool Swept(Vector3 at, Vector3 hinge, float leaf, float side)
        {
            if (leaf <= 0f || side == 0f || Mathf.Abs(at.y) >= High) return false;
            Vector3 off = at - hinge;
            return off.x * hinge.x < 0f && off.z * side > 0f && FlatMath.Length(off) < leaf + Body;
        }

        /// <summary>
        /// The place nearest to <paramref name="at"/> where a leaf pulled open passes before a person: straight away from its
        /// <paramref name="hinge"/>, <paramref name="most"/> metres at most (a car's door: whoever pulls it steps back with it).
        /// </summary>
        public static Vector3 OutOfArc(Vector3 at, Vector3 hinge, float leaf, float most)
        {
            var off = at - hinge;
            off.y = 0f;
            float near = off.magnitude, clear = leaf + Body + 0.01f;
            return near >= clear || near < 1e-3f ? at : at + off * (Mathf.Min(clear - near, most) / near);
        }

        /// <summary>That place, moved straight away from the hinge until the leaf passes before it.</summary>
        static Vector3 Past(Vector3 at, Vector3 hinge, float leaf, float side)
        {
            if (!Swept(at, hinge, leaf, side)) return at;
            var off = at - hinge;
            off.y = 0f;
            var clear = hinge + off.normalized * (leaf + Body + 0.01f);
            clear.y = at.y;
            return clear;
        }
    }
}
