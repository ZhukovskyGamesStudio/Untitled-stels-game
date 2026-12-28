using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The furniture showroom of the cheat panel (pure): a flat platform beside and above the standing house with one of
    /// every piece of furniture the game has, on a square grid at equal steps. No rooms, no walls, no robots, no loot — the
    /// pieces only, each as usable as in a house: they are appended to the house's own list of props (every peer in the same
    /// order), so a drawer, a cupboard or a dryer there has an index and keys like any other.
    /// </summary>
    public static class FurnitureShowroom
    {
        /// <summary>From one piece to the next, metres (the largest pieces — a car on a lift, a monitor wall — fit a cell).</summary>
        public const float Step = 5f;
        /// <summary>The platform reaches this far past the outermost pieces, metres.</summary>
        public const float Border = 4f;
        /// <summary>The platform stands this far past the house's far side (beyond its yard) and this high over its roof, metres.</summary>
        public const float Aside = 40f, Above = 60f;
        /// <summary>The platform's thickness, metres.</summary>
        public const float Thickness = 0.4f;
        /// <summary>A lamp over every second crossing of the grid, this high over the platform, metres.</summary>
        public const float LampStep = 2f * Step, LampHeight = 6f;

        /// <summary>A piece's name sign stands this far from it: at the front left corner of its cell, by the aisle.</summary>
        public static readonly Vector3 SignOffset = new(-1.7f, 0f, -2.2f);

        /// <summary>What is not furniture: the hatches are the house's ways in and out, the cage is its main job.</summary>
        public static bool IsFurniture(PropKind kind) => kind is not (PropKind.Hatch or PropKind.ShaftHatch or PropKind.Cage);

        /// <summary>Every kind of furniture, in the order it stands (the enum's: the same on every peer).</summary>
        public static List<PropKind> Kinds()
        {
            var list = new List<PropKind>();
            foreach (PropKind kind in System.Enum.GetValues(typeof(PropKind)))
                if (IsFurniture(kind)) list.Add(kind);
            return list;
        }

        /// <summary>Every broken model and look-alike of the containers (<see cref="PropLooks"/>).</summary>
        public static List<(PropKind kind, byte look)> Looks()
        {
            var list = new List<(PropKind, byte)>();
            foreach (var kind in PropLooks.Kinds())
                foreach (byte look in PropLooks.Of(kind)) list.Add((kind, look));
            return list;
        }

        /// <summary>What stands on the platform: every kind, then the containers' other models, a kind's together.</summary>
        public static List<(PropKind kind, byte look)> Pieces()
        {
            var list = new List<(PropKind, byte)>();
            foreach (var kind in Kinds()) list.Add((kind, PropLooks.Works));
            list.AddRange(Looks());
            return list;
        }

        /// <summary>Pieces in a row of a grid of <paramref name="count"/>: as square as it gets.</summary>
        public static int Columns(int count) => Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max(count, 1))));

        /// <summary>Rows of the grid.</summary>
        public static int Rows(int count) => Mathf.Max(1, Mathf.CeilToInt(count / (float)Columns(count)));

        /// <summary>The platform's size for <paramref name="count"/> pieces (x, z), metres.</summary>
        public static Vector2 Size(int count) =>
            new((Columns(count) - 1) * Step + 2f * Border, (Rows(count) - 1) * Step + 2f * Border);

        /// <summary>The platform's corner (its top surface: least x and z) by a house of this size.</summary>
        public static Vector3 Origin(float houseX, int floors) => new(houseX + Aside, LevelLayout.FloorY(Mathf.Max(floors, 1)) + Above, 0f);

        /// <summary>Where the <paramref name="index"/>-th piece of <paramref name="count"/> stands, on the platform's top.</summary>
        public static Vector3 Spot(Vector3 origin, int index, int count)
        {
            int columns = Columns(count);
            return origin + new Vector3(Border + index % columns * Step, 0f, Border + index / columns * Step);
        }

        /// <summary>The platform's top as a rectangle of the ground plane (x, z).</summary>
        public static Rect Area(Vector3 origin, int count)
        {
            var size = Size(count);
            return new Rect(origin.x, origin.z, size.x, size.y);
        }

        /// <summary>
        /// Where the <paramref name="player"/>-th player arrives: in the aisles between the first pieces (half a step off
        /// the grid), side by side, facing along the rows.
        /// </summary>
        public static Vector3 Arrival(Vector3 origin, int player, int count)
        {
            int columns = Columns(count);
            int aisle = Mathf.Abs(player) % Mathf.Max(1, columns - 1);
            return origin + new Vector3(Border + (aisle + 0.5f) * Step, 0.05f, Border + 0.5f * Step);
        }

        /// <summary>The lamps over the platform (their lights' spots).</summary>
        public static List<Vector3> Lamps(Vector3 origin, int count)
        {
            var size = Size(count);
            var list = new List<Vector3>();
            for (float z = Border; z < size.y; z += LampStep)
                for (float x = Border; x < size.x; x += LampStep)
                    list.Add(origin + new Vector3(x, LampHeight, z));
            return list;
        }
    }
}
