using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A limb of two bones put where its end must be (pure, tested): the arm to a rung, a wheel, the thing it holds; the
    /// leg to a rung. <see cref="HumanRig"/> applies it after the animation, so the end is exactly at its target whatever
    /// the take, the person's size and the retargeting did.
    /// </summary>
    public static class LimbIK
    {
        /// <summary>
        /// Where the middle joint and the end go for the end to reach <paramref name="target"/>: the limb's root at
        /// <paramref name="root"/>, its bones <paramref name="upper"/> and <paramref name="lower"/> long, bent towards
        /// <paramref name="hint"/> (a point the middle joint leans to: an elbow down and out, a knee ahead). A target out
        /// of reach is reached as far as the limb goes (never quite straight: a locked joint pops), one too near is held
        /// off at the bones' difference.
        /// </summary>
        public static void Solve(Vector3 root, float upper, float lower, Vector3 target, Vector3 hint, out Vector3 mid, out Vector3 end)
        {
            var to = target - root;
            float far = Mathf.Max(1e-5f, (upper + lower) * MaxReach), near = Mathf.Abs(upper - lower) + 1e-4f;
            float d = Mathf.Clamp(to.magnitude, near, far);
            var dir = to.sqrMagnitude > 1e-10f ? to.normalized : Vector3.down;
            // the middle joint's place along the line to the target and off it (the law of cosines)
            float along = (upper * upper + d * d - lower * lower) / (2f * d);
            float off = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            var bend = Vector3.ProjectOnPlane(hint - root, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.forward, dir);
            mid = root + dir * along + bend.normalized * off;
            end = root + dir * d;
        }

        /// <summary>
        /// The part of a turn that is about an axis (the rest of it swings the axis itself: turn = swing · twist): how far
        /// a forearm is turned about its own length, whatever its elbow is bent to.
        /// </summary>
        public static Quaternion Twist(Quaternion turn, Vector3 axis)
        {
            if (axis.sqrMagnitude < 1e-12f) return Quaternion.identity;
            axis.Normalize();
            var along = Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), axis) * axis;
            float size = Mathf.Sqrt(along.sqrMagnitude + turn.w * turn.w);
            return size < 1e-6f ? Quaternion.identity : new Quaternion(along.x / size, along.y / size, along.z / size, turn.w / size);
        }

        /// <summary>
        /// A twist bone's turn in its parent's axes: `share` of the parent's own twist taken back (1: wholly — the skin
        /// there stays as if the parent had not turned about its length).
        /// </summary>
        public static Quaternion Untwist(Quaternion twist, float share) =>
            Quaternion.SlerpUnclamped(Quaternion.identity, Quaternion.Inverse(twist), share);

        /// <summary>
        /// A helper bone's turn in its parent's axes: `share` of the way a bone beside it (the same parent, lying the same
        /// way at rest) has turned from its rest — the shoulder's skin goes half of the arm's way round.
        /// </summary>
        public static Quaternion PartWay(Quaternion rest, Quaternion now, Quaternion helperRest, float share) =>
            helperRest * Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(rest) * now, share);

        /// <summary>The share of its full length a limb reaches to at most (straighter, the middle joint snaps from frame to frame).</summary>
        public const float MaxReach = 0.995f;

        /// <summary>
        /// How far the limb's root must move for its end to reach a target beyond its length (zero within reach): the
        /// shoulder goes after a hand that must be somewhere.
        /// </summary>
        /// <summary>
        /// Where the elbow goes so the hand holding a thing is not bent hard at the wrist (pure): a person does not like a
        /// wrist bent far back or aside — they lift the elbow and take it out until the forearm runs on in the hand's line.
        /// <paramref name="elbow"/> — the elbow as the pose would have it; <paramref name="along"/> — the forearm's direction
        /// (elbow to wrist) that leaves the wrist straight for the hand's turn; it moves <paramref name="share"/> of the way to
        /// the elbow on that line, and never higher than <paramref name="rise"/> over the shoulder (along <paramref name="up"/>).
        /// </summary>
        public static Vector3 EaseWrist(Vector3 elbow, Vector3 wrist, Vector3 along, float lower, Vector3 shoulder, Vector3 up, float share, float rise)
        {
            if (along.sqrMagnitude < 1e-8f) return elbow;
            var straight = wrist - along.normalized * lower;
            var e = Vector3.Lerp(elbow, straight, Mathf.Clamp01(share));
            float over = Vector3.Dot(e - shoulder, up.normalized) - rise;
            if (over > 0f) e -= up.normalized * over;
            return e;
        }

        public static Vector3 Short(Vector3 root, float upper, float lower, Vector3 target)
        {
            var to = target - root;
            float far = (upper + lower) * MaxReach, d = to.magnitude;
            return d > far ? to * ((d - far) / d) : Vector3.zero;
        }

        /// <summary>
        /// Turns the bones (world rotations) so the joints are where <see cref="Solve"/> put them: the upper bone swings
        /// its middle joint there, the lower one its end. <paramref name="weight"/> 0…1 blends from the pose as it is.
        /// </summary>
        public static void Reach(Transform upperBone, Transform lowerBone, Transform endBone, Vector3 target, Vector3 hint, float weight = 1f)
        {
            if (upperBone == null || lowerBone == null || endBone == null || weight <= 0f) return;
            Vector3 a = upperBone.position, b = lowerBone.position, c = endBone.position;
            if (weight < 1f) target = Vector3.Lerp(c, target, weight);
            Solve(a, (b - a).magnitude, (c - b).magnitude, target, hint, out var mid, out var end);
            upperBone.rotation = Quaternion.FromToRotation(b - a, mid - a) * upperBone.rotation;
            // (the lower bone moved with its parent: where its end is now)
            lowerBone.rotation = Quaternion.FromToRotation(endBone.position - lowerBone.position, end - lowerBone.position) * lowerBone.rotation;
        }
    }

    /// <summary>
    /// Hand over hand up a ladder (pure, tested): which rung each hand and foot holds for a height of the body, and where
    /// it is between two rungs. Every limb takes every second rung — the left hand and foot the odd ones, the right ones
    /// the even — and the hands hold two and a half steps over the feet, so a hand always moves with the opposite foot; a
    /// limb stays on its rung while the body passes and goes to the next one over <see cref="Travel"/> of its step. The same rule poses the Climb take
    /// (Tools/Blender/humanlib/anim.py, climb) and puts the hands and feet on the real rungs in the game.
    /// </summary>
    public static class ClimbRules
    {
        /// <summary>Rungs are this far apart, metres (the ladders' models: Tools/Blender/sewer.py).</summary>
        public const float RungSpacing = 0.3f;
        /// <summary>The share of a limb's step (two rungs of the body's climb) it spends between rungs.</summary>
        public const float Travel = 0.42f;
        /// <summary>How high over the feet the hands hold on average, and how high the feet stand, metres for a person of scale 1.</summary>
        public const float HandsOver = 1.7f, FeetOver = 0.2f;
        /// <summary>Half the distance between the hands on a rung and between the feet, metres.</summary>
        public const float HandsApart = 0.17f, FeetApart = 0.105f;
        /// <summary>How far a hand and a foot come off the rungs' line while they go from rung to rung, metres.</summary>
        public const float HandLift = 0.07f, FootLift = 0.09f;

        /// <summary>
        /// The parity of the rungs a limb takes: a side's hand and foot the same — they hold a whole number of steps and a
        /// half apart (<see cref="HandsOver"/> − <see cref="FeetOver"/> is five rungs), so they move in turn, and a hand
        /// goes with the other side's foot.
        /// </summary>
        public static int Parity(bool hand, bool left) => left ? 1 : 0;

        /// <summary>
        /// Where a limb is for the body's feet <paramref name="feet"/> metres over the ladder's rung zero: the height of the
        /// spot it holds over rung zero (<paramref name="height"/>: on a rung, or between two) and how far it is off the
        /// rungs (<paramref name="lift"/> 0 on a rung … 1 halfway). <paramref name="over"/>: how high over the feet this
        /// limb holds on average (<see cref="HandsOver"/>, <see cref="FeetOver"/> times the person's size).
        /// </summary>
        public static void Limb(float feet, float over, int parity, out float height, out float lift, float spacing = RungSpacing)
        {
            float u = ((feet + over) / spacing - parity) * 0.5f;      // in steps of two rungs
            float whole = Mathf.Floor(u), f = u - whole, at;
            float from = (1f - Travel) * 0.5f;
            if (f <= from) { at = 0f; lift = 0f; }
            else if (f >= from + Travel) { at = 1f; lift = 0f; }
            else
            {
                float t = (f - from) / Travel;
                at = t * t * (3f - 2f * t);
                lift = Mathf.Sin(t * Mathf.PI);
            }
            height = (2f * (whole + at) + parity) * spacing;
        }

        /// <summary>
        /// The limbs that came to rest on a rung while the body's feet went from one height to another (metres over rung
        /// zero, either way): feet and hands — what a climber sounds like.
        /// </summary>
        public static (int feet, int hands) Contacts(float from, float to, float size = 1f, float spacing = RungSpacing)
        {
            if (Mathf.Abs(to - from) > 2f * spacing) return (0, 0);       // a jump (another ladder): no drum roll
            return (Landings(from, to, FeetOver * size, spacing), Landings(from, to, HandsOver * size, spacing));
        }

        static int Landings(float from, float to, float over, float spacing)
        {
            // a limb lands when its step's share passes the end of its travel going up, the start of it going down; the
            // two limbs of a kind are a rung apart: one lands every rung
            float mark = to >= from ? (1f - Travel) * 0.5f + Travel : (1f - Travel) * 0.5f;
            float a = (Mathf.Min(from, to) + over) / spacing * 0.5f - mark, b = (Mathf.Max(from, to) + over) / spacing * 0.5f - mark;
            return Mathf.FloorToInt(b * 2f) - Mathf.FloorToInt(a * 2f);
        }
    }
}
