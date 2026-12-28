using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The robot zoo of the cheat panel (pure): a platform beside and above the standing house with one of every kind of
    /// robot and security device, each in a walled pen of its own, pens in rows with walks between them. A pen has a
    /// doorway onto the walk for the players; the robots never leave their pens — the navmesh lies only on the pens'
    /// own floors, the walks are not part of it — and walk their rounds inside (<see cref="PatrolSpot"/>).
    /// </summary>
    public static class RobotZoo
    {
        /// <summary>A pen's inner side and the walk between two pens, metres.</summary>
        public const float Pen = 8f, Walk = 2.5f;
        /// <summary>From one pen to the next.</summary>
        public const float Step = Pen + Walk;
        /// <summary>The doorway in a pen's front wall.</summary>
        public const float Door = 1.6f;
        /// <summary>The platform stands this far from the house's near side (the other side from the furniture showroom) and this many storeys over its roof.</summary>
        public const float Aside = 40f;
        public const int StoreysAbove = 15;
        /// <summary>A lamp this high over each pen's middle.</summary>
        public const float LampHeight = 6f;

        /// <summary>Every kind that is shown, in the order of the pens (the enum's: the same on every peer).</summary>
        public static List<RobotKind> Kinds() => new(RobotRoster.Kinds);

        public static int Columns(int count) => Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max(count, 1))));
        public static int Rows(int count) => Mathf.Max(1, Mathf.CeilToInt(count / (float)Columns(count)));

        /// <summary>The platform's size for <paramref name="count"/> pens (x, z): a walk all round and between.</summary>
        public static Vector2 Size(int count) => new(Columns(count) * Step + Walk, Rows(count) * Step + Walk);

        /// <summary>
        /// The platform's corner (its top: least x and z) by a house of so many floors: on a storey's own level (what a
        /// wall crawler and a ceiling rider take for their floor), on the house's −x side.
        /// </summary>
        public static Vector3 Origin(int floors, int count) =>
            new(-Aside - Size(count).x, LevelLayout.FloorY(Mathf.Max(floors, 1) + StoreysAbove), 0f);

        /// <summary>The platform's top as a rectangle of the ground plane (x, z).</summary>
        public static Rect Area(Vector3 origin, int count)
        {
            var size = Size(count);
            return new Rect(origin.x, origin.z, size.x, size.y);
        }

        /// <summary>The inside of the <paramref name="index"/>-th pen (x, z).</summary>
        public static Rect PenOf(Vector3 origin, int index, int count)
        {
            int columns = Columns(count);
            return new Rect(origin.x + Walk + index % columns * Step, origin.z + Walk + index / columns * Step, Pen, Pen);
        }

        /// <summary>
        /// The walls round a pen (centre and size of each, on the floor at height 0): the back and the two sides whole, the
        /// front (its −z side, on the walk) in two pieces with the doorway between them.
        /// </summary>
        public static List<(Vector3 centre, Vector3 size)> Walls(Rect pen, float height, float thickness)
        {
            float t = thickness, h = height;
            var c = pen.center;
            float piece = (pen.width - Door) / 2f;
            return new List<(Vector3, Vector3)>
            {
                (new Vector3(c.x, h / 2f, pen.yMax + t / 2f), new Vector3(pen.width + 2f * t, h, t)),                       // back
                (new Vector3(pen.xMin - t / 2f, h / 2f, c.y), new Vector3(t, h, pen.height)),                              // sides
                (new Vector3(pen.xMax + t / 2f, h / 2f, c.y), new Vector3(t, h, pen.height)),
                (new Vector3(pen.xMin - t + (piece + t) / 2f, h / 2f, pen.yMin - t / 2f), new Vector3(piece + t, h, t)),   // front, left of the doorway
                (new Vector3(pen.xMax + t - (piece + t) / 2f, h / 2f, pen.yMin - t / 2f), new Vector3(piece + t, h, t)),   // and right of it
            };
        }

        /// <summary>
        /// Where a robot of <paramref name="kind"/> is put in its pen (on the floor at height 0 unless it hangs) and which
        /// way it faces: the middle, looking at the doorway; a motion sensor in the middle of the ceiling, a live floor's box on the back wall, a camera
        /// high on the back wall.
        /// </summary>
        public static Pose Spot(RobotKind kind, Rect pen)
        {
            var c = pen.center;
            switch (kind)
            {
                case RobotKind.MotionSensor:
                    return new Pose(new Vector3(c.x, LevelMetrics.WallHeight, c.y), Quaternion.identity);
                case RobotKind.LiveFloor:
                    return new Pose(new Vector3(c.x, LiveFloorPlan.BoxHeight, pen.yMax - 0.1f), Quaternion.LookRotation(Vector3.back));
                case RobotKind.Camera:
                    return new Pose(new Vector3(c.x, LevelMetrics.WallHeight - 0.3f, pen.yMax - 0.45f), Quaternion.LookRotation(Vector3.back));
                default:
                    return new Pose(new Vector3(c.x, 0f, c.y), Quaternion.LookRotation(Vector3.back));
            }
        }

        /// <summary>Where a pen's name sign stands: on the walk, right of its doorway.</summary>
        public static Vector3 SignSpot(Rect pen, float y) => new(pen.center.x + Door / 2f + 0.55f, y, pen.yMin - 0.7f);

        /// <summary>Where the <paramref name="player"/>-th player arrives: on the front walk, before the first pens' doorways.</summary>
        public static Vector3 Arrival(Vector3 origin, int player, int count)
        {
            int columns = Columns(count);
            return origin + new Vector3(Walk + Pen / 2f + Mathf.Abs(player) % columns * Step + 1.2f, 0.05f, Walk / 2f);
        }

        /// <summary>The pen a point is in (−1: none).</summary>
        public static int PenAt(IReadOnlyList<Rect> pens, Vector3 p)
        {
            for (int i = 0; i < pens.Count; i++)
                if (pens[i].Contains(new Vector2(p.x, p.z))) return i;
            return -1;
        }

        /// <summary>A stop of a robot's round inside its pen: anywhere in it, <paramref name="margin"/> off its walls.</summary>
        public static Vector3 PatrolSpot(Rect pen, float y, System.Random rng, float margin = 1.2f)
        {
            float x = Mathf.Lerp(pen.xMin + margin, pen.xMax - margin, (float)rng.NextDouble());
            float z = Mathf.Lerp(pen.yMin + margin, pen.yMax - margin, (float)rng.NextDouble());
            return new Vector3(x, y, z);
        }
    }
}
