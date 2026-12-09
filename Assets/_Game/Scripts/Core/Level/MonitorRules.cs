using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The monitors of a security terminal's console (pure, unit tested): how many light up for what it does — the map
    /// terminal one per floor (up to three), the camera terminal one per camera (up to six: three on the desk, three
    /// over them), the hacking terminal one — which of the six places they take, which floors the map shows, and how
    /// far the eyes stand from them to see them all (<see cref="SecurityTerminal"/> shows them, the player looks).
    /// Places are numbered as the operator sees them: 0 left, 1 middle, 2 right on the desk; 3, 4, 5 the same row above.
    /// </summary>
    public static class MonitorRules
    {
        /// <summary>Monitors in a row (the desk's, and the row over it).</summary>
        public const int Row = 3;
        /// <summary>All the places on a console: two rows.</summary>
        public const int MaxMonitors = 2 * Row;
        /// <summary>Floors a map terminal shows at once (a monitor each).</summary>
        public const int MaxMapFloors = Row;

        // which places n monitors take: the desk's row first (one alone in the middle, two apart), then the row above
        static readonly int[][] Layouts =
        {
            new int[0], new[] { 1 }, new[] { 0, 2 }, new[] { 0, 1, 2 }, new[] { 0, 1, 2, 4 }, new[] { 0, 1, 2, 3, 5 }, new[] { 0, 1, 2, 3, 4, 5 },
        };

        /// <summary>How many monitors a terminal of this kind lights: a floor each (map), a camera each (cameras), one (hacking, overload: its room), none (the door's kiosk).</summary>
        public static int Count(TerminalKind kind, int floors, int cameras) => kind switch
        {
            TerminalKind.Map => Mathf.Clamp(floors, 1, MaxMapFloors),
            TerminalKind.Cameras => Mathf.Clamp(cameras, 1, MaxMonitors),
            TerminalKind.Hacking => 1,
            TerminalKind.Overload => 1, // (its one screen: the charging room's picture)
            _ => 0,
        };

        /// <summary>The places <paramref name="n"/> monitors take, left to right, the desk's row first.</summary>
        public static IReadOnlyList<int> Slots(int n) => Layouts[Mathf.Clamp(n, 0, MaxMonitors)];

        /// <summary>The place is on the upper row.</summary>
        public static bool Upper(int slot) => slot >= Row;

        /// <summary>
        /// The floors a map terminal shows, lowest first (left to right): all of them in a house of up to three, else the
        /// three around the terminal's own floor (it in the middle where it can be).
        /// </summary>
        public static void MapFloors(int floors, int terminalFloor, List<int> into)
        {
            into.Clear();
            floors = Mathf.Max(1, floors);
            int count = Mathf.Min(floors, MaxMapFloors);
            int start = Mathf.Clamp(Mathf.Clamp(terminalFloor, 0, floors - 1) - (count - 1) / 2, 0, floors - count);
            for (int i = 0; i < count; i++) into.Add(start + i);
        }

        /// <summary>
        /// How far in front of a group of screens (half its width and height, metres) the eyes stand to see all of it with
        /// a little air round it, for a camera of this vertical field of view (degrees) and aspect.
        /// </summary>
        public static float FitDistance(float halfWidth, float halfHeight, float verticalFov, float aspect, float margin = 1.15f)
        {
            float tanV = Mathf.Tan(Mathf.Clamp(verticalFov, 10f, 150f) * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * Mathf.Max(0.2f, aspect);
            return Mathf.Max(halfWidth * margin / tanH, halfHeight * margin / tanV);
        }

        /// <summary>Columns and rows of <paramref name="n"/> pictures sharing one screen (the kiosk's: its floors side by side).</summary>
        public static (int cols, int rows) Grid(int n)
        {
            n = Mathf.Max(1, n);
            int cols = Mathf.CeilToInt(Mathf.Sqrt(n));
            return (cols, Mathf.CeilToInt(n / (float)cols));
        }

        /// <summary>The <paramref name="i"/>-th of <paramref name="n"/> pictures on one screen: its part of it (0..1, y up), top row first, left to right.</summary>
        public static Rect Tile(int i, int n)
        {
            var (cols, rows) = Grid(n);
            int col = i % cols, row = i / cols;
            float w = 1f / cols, h = 1f / rows;
            return new Rect(col * w, 1f - (row + 1) * h, w, h);
        }
    }
}
