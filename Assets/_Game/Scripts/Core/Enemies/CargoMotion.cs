using System.Collections.Generic;
using Stealth.Items;
using UnityEngine;
using Stealth.Game;

namespace Stealth.Enemies
{
    /// <summary>
    /// What the worker's arm does: takes a thing from the floor (<see cref="Pickup"/>) or off a table, a counter, a shelf
    /// (<see cref="Lift"/>: the surface's height comes with it) into its bed, or takes it out of the bed and sets it on the
    /// floor (<see cref="PutDown"/>) or on the bottom board of a storage shelf (<see cref="Shelve"/>).
    /// </summary>
    public enum SwingKind : byte { Pickup, PutDown, Shelve, Lift }

    /// <summary>
    /// The worker's manipulator (pure: poses over time, no engine state). The worker is a little truck: a cab in front, an
    /// open bed behind it, and on a post between them an arm of two links with a gripper. At rest the gripper hovers over
    /// the bed. To take a thing the truck stops with it <see cref="Ahead"/> in front; the arm swings over the cab, comes
    /// down on the thing, grips it (<see cref="TouchAt"/>: the server swaps the world item for the cargo), carries it back
    /// over the cab and lets it go in the bed. To leave a thing it does the same the other way: down into the bed, grip,
    /// over the cab, onto the floor or into the shelf (level, from its front), let go (<see cref="TouchAt"/>), back to rest.
    /// The truck stands still all the while. Robot-local space (+Z forward); the geometry is the model's
    /// (Tools/Blender/workers/truck.py): keep them equal.
    /// </summary>
    public static class CargoMotion
    {
        /// <summary>The arm's shoulder, on top of its post between the cab and the bed.</summary>
        public static readonly Vector3 Shoulder = new(0f, 0.80f, 0.02f);
        /// <summary>The two links: shoulder to elbow, elbow to wrist.</summary>
        public const float UpperLength = 0.62f, ForeLength = 0.62f;
        /// <summary>Where a carried thing lies in the bed (its pivot, on the bed's floor).</summary>
        public static readonly Vector3 BedSpot = new(0f, 0.38f, -0.30f);
        /// <summary>The wrist is this high over the pivot of the thing the gripper holds.</summary>
        public const float GripHeight = 0.14f;
        /// <summary>The wrist at rest: over the bed.</summary>
        public static readonly Vector3 Rest = new(0f, 0.92f, -0.30f);
        /// <summary>The cab's roof (the arm and what it carries pass over it) and its nose.</summary>
        public const float CabTop = 0.74f, CabFront = 0.55f;
        /// <summary>How far over the higher end of a swing its arc is pulled (the Bezier's control point), metres.</summary>
        public const float ArcLift = 1.6f;
        /// <summary>The loot's pivot height on the floor (items spawn 2 cm up).</summary>
        public const float FloorHeight = 0.02f;
        /// <summary>The bottom board of a storage shelf (the furnisher's lowest shelf level), where a worker shelves loot.</summary>
        public const float ShelfTop = 0.47f;
        /// <summary>Loot on a shelf lies this far in from the shelf's front (half its 0.6 m depth).</summary>
        public const float ShelfDepth = 0.3f;
        /// <summary>Into a shelf the gripper goes level from this far before the spot (clear of the shelf's front and the board above).</summary>
        public const float ShelfApproach = 0.42f;
        /// <summary>Shelving and lifting off a table take this much longer than the floor (a longer, more careful reach).</summary>
        public const float ShelfTime = 1.5f;

        /// <summary>Taking: the gripper is on the thing by this fraction of the motion; leaving: over the place for it…</summary>
        public const float DownAt = 0.32f;
        /// <summary>…half way through its stay there the thing changes hands (the server swaps item and cargo)…</summary>
        public const float TouchAt = (DownAt + UpFrom) / 2f;
        /// <summary>…and here it starts back.</summary>
        public const float UpFrom = 0.62f;
        /// <summary>Leaving a thing: the gripper is down in the bed and closes on it here.</summary>
        public const float GrabAt = 0.12f;
        /// <summary>Taking a thing: the gripper is back over the bed and lets it go here.</summary>
        public const float StowAt = 0.86f;
        /// <summary>The truck dips on its springs under the reach, degrees.</summary>
        public const float BowAngle = 2f;

        public struct Pose
        {
            /// <summary>The wrist.</summary>
            public Vector3 Hand;
            /// <summary>The elbow (the two links meet here, bent upwards).</summary>
            public Vector3 Elbow;
            /// <summary>The gripper: 0 open … 1 closed on the thing.</summary>
            public float Grip { get; init; }
            /// <summary>The thing is in the gripper (else: in the bed, or not the robot's).</summary>
            public bool Holding { get; init; }
            /// <summary>How far the body leans, 0..1 (× <see cref="BowAngle"/>).</summary>
            public float Bow { get; init; }
            /// <summary>The body sinks a little, metres.</summary>
            public float Dip { get; init; }
        }

        /// <summary>The surface the thing lies on or goes onto: the floor, or the shelf's bottom board (a lift: its own).</summary>
        public static float Surface(SwingKind k) => k == SwingKind.Shelve ? ShelfTop : 0f;
        /// <summary>The highest surface a worker takes loot from (its arm reaches up to here).</summary>
        public const float LiftMax = 1.3f;
        static bool Careful(SwingKind k) => k is SwingKind.Shelve or SwingKind.Lift;
        /// <summary>The thing comes to the robot (else: it leaves it).</summary>
        public static bool Taking(SwingKind k) => k is SwingKind.Pickup or SwingKind.Lift;

        /// <summary>How far in front of the truck's centre the thing lies (or the place for it is) when the arm works.</summary>
        public static float Ahead(SwingKind k) => k == SwingKind.Shelve ? 1.15f : 0.9f;

        public static float TimeOf(SwingKind k, float handleTime) => handleTime * (Careful(k) ? ShelfTime : 1f);

        /// <summary>Where a loot it sets down on the floor ends up, from where the robot stands.</summary>
        public static Vector3 FloorSpot => new(0f, FloorHeight, Ahead(SwingKind.PutDown));

        /// <summary>It stops with the thing (or the place for it) this far in front of its centre.</summary>
        public static float StandOff(SwingKind k) => Ahead(k);

        /// <summary>For picking up from the floor (what the errands use most).</summary>
        public static float StandOff() => StandOff(SwingKind.Pickup);

        /// <summary>The thing's pivot where the arm takes it or leaves it, on a surface this high.</summary>
        public static Vector3 Target(SwingKind k, float surface) => new(0f, surface + FloorHeight, Ahead(k));

        /// <summary>The wrist when the gripper holds a thing whose pivot is at <paramref name="thing"/>.</summary>
        public static Vector3 Over(Vector3 thing) => thing + Vector3.up * GripHeight;

        /// <summary>Where the carried thing's pivot is in this pose: in the gripper, or in the bed.</summary>
        public static Vector3 CargoSpot(in Pose pose) => pose.Holding ? pose.Hand - Vector3.up * GripHeight : BedSpot;

        /// <summary>The arm at rest.</summary>
        public static Pose AtRest => Make(Rest, 0f, false, 0f);

        /// <summary>The arm with its wrist at <paramref name="hand"/> and nothing in the gripper, closed by <paramref name="grip"/> (0..1).</summary>
        public static Pose Empty(Vector3 hand, float grip) => Make(hand, Mathf.Clamp01(grip), false, 0f);

        /// <summary>The pose at <paramref name="t"/> (0..1) of a pick-up from the floor.</summary>
        public static Pose At(float t) => At(t, SwingKind.Pickup);

        /// <summary>The pose at <paramref name="t"/> (0..1) of one motion of this kind.</summary>
        public static Pose At(float t, SwingKind k) => At(t, k, Surface(k));

        /// <summary>The pose at <paramref name="t"/> (0..1) of one motion of this kind onto (or off) a surface this high.</summary>
        public static Pose At(float t, SwingKind k, float surface)
        {
            t = Mathf.Clamp01(t);
            var bed = Over(BedSpot);
            var target = Over(Target(k, surface));
            bool level = k == SwingKind.Shelve; // into the shelf from its front, not from above
            float reach = t < DownAt ? Mathf.SmoothStep(0f, 1f, t / DownAt) : t <= UpFrom ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - UpFrom) / (1f - UpFrom));
            Vector3 hand;
            float grip;
            bool holding;
            if (Taking(k))
            {
                if (t < DownAt) hand = Way(Rest, target, Mathf.SmoothStep(0f, 1f, t / DownAt), level);
                else if (t <= UpFrom) hand = target;
                else if (t < StowAt) hand = Way(target, bed, Mathf.SmoothStep(0f, 1f, (t - UpFrom) / (StowAt - UpFrom)), level, true);
                else hand = Vector3.Lerp(bed, Rest, Mathf.SmoothStep(0f, 1f, (t - StowAt) / (1f - StowAt)));
                holding = t >= TouchAt && t < StowAt;
                grip = t < DownAt ? 0f : t < TouchAt ? Mathf.InverseLerp(DownAt, TouchAt, t) : t < StowAt ? 1f : 1f - Mathf.InverseLerp(StowAt, 1f, t) * 2f;
            }
            else
            {
                if (t < GrabAt) hand = Vector3.Lerp(Rest, bed, Mathf.SmoothStep(0f, 1f, t / GrabAt));
                else if (t < DownAt) hand = Way(bed, target, Mathf.SmoothStep(0f, 1f, (t - GrabAt) / (DownAt - GrabAt)), level);
                else if (t <= UpFrom) hand = target;
                else hand = Way(target, Rest, Mathf.SmoothStep(0f, 1f, (t - UpFrom) / (1f - UpFrom)), level, true);
                holding = t >= GrabAt && t < TouchAt;
                grip = t < GrabAt ? Mathf.InverseLerp(0f, GrabAt, t) : t < TouchAt ? 1f : 1f - Mathf.InverseLerp(TouchAt, UpFrom, t);
            }
            // the gripper settles on the thing: the springs take the weight
            float pressed = t >= DownAt && t <= UpFrom ? Mathf.Sin((t - DownAt) / (UpFrom - DownAt) * Mathf.PI) : 0f;
            return Make(hand, Mathf.Clamp01(grip), holding, reach * reach, pressed * 0.012f);
        }

        static Pose Make(Vector3 hand, float grip, bool holding, float bow, float dip = 0f)
        {
            hand = Reachable(hand);
            return new Pose { Hand = hand, Elbow = ElbowFor(hand), Grip = grip, Holding = holding, Bow = bow, Dip = dip };
        }

        /// <summary>
        /// The wrist's way from <paramref name="a"/> to <paramref name="b"/>, <paramref name="u"/> 0..1: an arc over the cab.
        /// <paramref name="level"/> (a shelf): the end in front of the truck is reached level, the last stretch straight in
        /// (<paramref name="back"/>: <paramref name="a"/> is that end).
        /// </summary>
        static Vector3 Way(Vector3 a, Vector3 b, float u, bool level, bool back = false)
        {
            if (!level) return Arc(a, b, u);
            if (back) return Way(b, a, 1f - u, true);
            const float turn = 0.7f; // of the way: at the shelf's front, level with the board
            var front = b - Vector3.forward * ShelfApproach + Vector3.up * 0.05f;
            return u < turn ? Arc(a, front, u / turn) : Vector3.Lerp(front, b, (u - turn) / (1f - turn));
        }

        /// <summary>A quadratic Bezier pulled up over the higher of its ends.</summary>
        static Vector3 Arc(Vector3 a, Vector3 b, float u)
        {
            var c = (a + b) / 2f;
            c.y = Mathf.Max(a.y, b.y) + ArcLift;
            float v = 1f - u;
            return v * v * a + 2f * v * u * c + u * u * b;
        }

        /// <summary>The wrist pulled in to what the arm reaches (it never stretches past its two links).</summary>
        public static Vector3 Reachable(Vector3 hand)
        {
            var d = hand - Shoulder;
            float max = UpperLength + ForeLength - 0.01f, min = Mathf.Abs(UpperLength - ForeLength) + 0.05f;
            float m = d.magnitude;
            if (m > max) return Shoulder + d * (max / m);
            if (m < min) return Shoulder + (m > 1e-4f ? d / m : Vector3.up) * min;
            return hand;
        }

        /// <summary>The elbow for a wrist at <paramref name="hand"/>: the two links' joint, bent to the upper side (in the arm's plane: x = 0).</summary>
        public static Vector3 ElbowFor(Vector3 hand)
        {
            var d = hand - Shoulder;
            float m = Mathf.Max(d.magnitude, 1e-4f);
            float a = (UpperLength * UpperLength - ForeLength * ForeLength + m * m) / (2f * m);
            float h = Mathf.Sqrt(Mathf.Max(0f, UpperLength * UpperLength - a * a));
            var along = d / m;
            // the normal to the reach in the arm's plane that points up (reaching straight up or down: back, over the bed)
            var side = new Vector3(0f, along.z, -along.y);
            if (side.y < -1e-4f || Mathf.Abs(side.y) <= 1e-4f && side.z > 0f) side = -side;
            return Shoulder + along * a + side * h;
        }

        /// <summary>The motion crossed the moment the thing changes hands (from <paramref name="before"/> to <paramref name="now"/>).</summary>
        public static bool Touched(float before, float now) => before < TouchAt && now >= TouchAt;
    }

    /// <summary>What a worker may pick up and where it stands to do it (pure).</summary>
    public static class LootErrands
    {
        /// <summary>Loot lying on the floor counts if its pivot is this close to the robot's floor (higher: on a desk or a shelf).</summary>
        public const float FloorTolerance = 0.25f;

        /// <summary>The surface an item lies on, from its pivot's height over the robot's floor: the floor, or a table's top.</summary>
        public static float SurfaceOf(float height) => height <= FloorTolerance ? 0f : Mathf.Max(0f, height - 0.01f);

        /// <summary>How it takes an item lying this high: from the floor, or off a surface its arm reaches over.</summary>
        public static SwingKind TakeKind(float height) => height <= FloorTolerance ? SwingKind.Pickup : SwingKind.Lift;

        /// <summary>Workers move loot, never the team's tools (keys, stunners, speakers, the cage key).</summary>
        public static bool CanTake(int shape) => ItemCatalog.IsLoot(shape) && !ItemCatalog.IsTool(shape);

        /// <summary>
        /// A worker believes it is loaded: it has its cargo, or it was <paramref name="robbed"/> on the way — a player took
        /// the thing out of its bed and it has not looked yet: it drives on to where it was taking it.
        /// </summary>
        public static bool BelievesLoaded(short cargo, bool robbed) => cargo >= 0 || robbed;

        /// <summary>It finds out it was robbed when it reaches into its bed to leave the thing: at the storage, or wherever it stopped to put it down.</summary>
        public static bool NoticesTheft(short cargo, bool robbed) => robbed && cargo < 0;

        /// <summary>The nearest candidate on the robot's floor within <paramref name="radius"/> (on it, or on a surface it reaches), or -1.</summary>
        public static int Nearest(Vector3 robot, IReadOnlyList<Vector3> items, float radius)
        {
            int best = -1;
            float bestD = radius * radius;
            for (int i = 0; i < items.Count; i++)
            {
                var d = items[i] - robot;
                if (d.y < -FloorTolerance || d.y > CargoMotion.LiftMax + 0.02f) continue;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq <= bestD) { bestD = sq; best = i; }
            }
            return best;
        }

        /// <summary>Where to stop so the item lies the arm's reach in front of the robot, coming from <paramref name="robot"/>.</summary>
        public static Vector3 Approach(Vector3 robot, Vector3 item)
        {
            var d = item - robot;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) d = Vector3.forward;
            return new Vector3(item.x, robot.y, item.z) - d.normalized * CargoMotion.StandOff();
        }
    }
}
