using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The nurse's ward of the cheat panel (pure): a small platform beside and above the standing house with one walled
    /// room — a hospital bed in it and a nurse who keeps it — and a walk before its doorway. Made to try what she does to
    /// a player by hand: step in, be put to sleep and laid on the bed, wake with the sedative's after-effects, step out.
    /// Like a pen of the <see cref="RobotZoo"/>, the room's own floor is the only navmesh up there: she never leaves it,
    /// so the walk is where a player is out of her reach (not out of her sight: before the doorway she sees him and
    /// waits at it; a body that falls within a step of the doorway she cannot fetch).
    /// </summary>
    public static class NurseWard
    {
        /// <summary>The room's inner sides (x, z), metres.</summary>
        public const float Width = 9f, Depth = 8f;
        /// <summary>The walk before the room's doorway (its −z side), and the platform's edge round the room.</summary>
        public const float Walk = 6f, Edge = 1.5f;
        /// <summary>How far the platform stands from the robot zoo's corner, on the far side from the house.</summary>
        public const float Aside = 12f;

        /// <summary>The furniture the room needs loaded besides the house's own (a themed piece: not every house has it).</summary>
        public static readonly IReadOnlyList<PropKind> Furniture = new[] { PropKind.HospitalBed };

        /// <summary>The platform's size (x, z).</summary>
        public static Vector2 Size => new(Width + 2f * Edge, Walk + Depth + Edge);

        /// <summary>
        /// The platform's corner (its top: least x and z) by a house of so many floors: on the zoo's level and on its side
        /// of the house (−x), before the zoo's front (−z of it), so the two never touch.
        /// </summary>
        public static Vector3 Origin(int floors) =>
            new(-RobotZoo.Aside - Size.x, LevelLayout.FloorY(Mathf.Max(floors, 1) + RobotZoo.StoreysAbove), -Aside - Size.y);

        /// <summary>The platform's top as a rectangle of the ground plane (x, z).</summary>
        public static Rect Area(Vector3 origin) => new(origin.x, origin.z, Size.x, Size.y);

        /// <summary>The inside of the room (x, z): behind the walk, its doorway in the wall on the walk.</summary>
        public static Rect Room(Vector3 origin) => new(origin.x + Edge, origin.z + Walk, Width, Depth);

        /// <summary>Where the bed stands (its middle on the floor): in the back corner, its long side along the side wall.</summary>
        public static Vector3 Bed(Rect room, float y) => new(room.xMax - 1.2f, y, room.yMax - 1.5f);

        /// <summary>Where the nurse is put and which way she faces: the middle of the room, looking at the doorway.</summary>
        public static Pose Nurse(Rect room, float y) => new(new Vector3(room.center.x - 1f, y, room.center.y), Quaternion.LookRotation(Vector3.back));

        /// <summary>
        /// Where the <paramref name="player"/>-th player arrives: on the walk, side by side to one side of the doorway —
        /// behind the front wall from the nurse, who looks out of the doorway (the room's lamp reaches over the wall).
        /// </summary>
        public static Vector3 Arrival(Vector3 origin, int player) =>
            origin + new Vector3(Size.x / 2f - RobotZoo.Door / 2f - 1f - (Mathf.Abs(player) % 4) * 1f, 0.05f, Walk / 2f);

        /// <summary>A lamp over the middle of the room (the nurse sees by it; it lights the walk over the wall too) and a weak one over the walk.</summary>
        public static Vector3 RoomLamp(Rect room, float y) => new(room.center.x, y + RobotZoo.LampHeight, room.center.y);
        public static Vector3 WalkLamp(Vector3 origin) => origin + new Vector3(Size.x / 2f, RobotZoo.LampHeight, Walk / 2f);
    }
}
