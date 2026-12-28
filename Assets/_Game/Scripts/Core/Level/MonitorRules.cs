using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The monitors of a security terminal's console (pure, unit tested): how many light up for what it does — the map
    /// terminal one per floor (up to three), the camera terminal one per camera (up to six: three on the desk, three
    /// over them), the hacking terminal one — which of the six places they take, which floors the map shows, and
    /// where and how wide the eyes look to see them all (<see cref="SecurityTerminal"/> shows them, the player looks).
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
        /// From an eye that stays where it is, the look that has a group of things (their corners) in the picture: which way
        /// it goes — the middle of all they take up of its sight in the middle of the picture — and how wide it is (a camera's
        /// vertical field of view, degrees; never under <paramref name="least"/>), a little air round them. Close up to many screens the widest does not show them all.
        /// </summary>
        public static void LookAt(Vector3 eye, IReadOnlyList<Vector3> corners, float aspect, out Quaternion look, out float verticalFov, float least = LookLeast)
        {
            var way = Vector3.zero;
            for (int i = 0; i < corners.Count; i++) way += corners[i] - eye;
            look = Quaternion.LookRotation(way, Vector3.up);
            float up = 0f, aside = 0f;
            for (int pass = 0; pass < LookPasses; pass++)
            {
                Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
                var inverse = Quaternion.Inverse(look);
                for (int i = 0; i < corners.Count; i++) // (every frame: a foreach over the interface makes garbage)
                {
                    var p = inverse * (corners[i] - eye);
                    var at = new Vector2(p.x, p.y) / Mathf.Max(LookNearest, p.z);
                    min = Vector2.Min(min, at);
                    max = Vector2.Max(max, at);
                }
                aside = Mathf.Max(-min.x, max.x);
                up = Mathf.Max(-min.y, max.y);
                if (pass == LookPasses - 1) break;
                float Middle(float from, float to) => Mathf.Tan((Mathf.Atan(from) + Mathf.Atan(to)) / 2f);
                look = Quaternion.LookRotation(look * new Vector3(Middle(min.x, max.x), Middle(min.y, max.y), 1f), Vector3.up);
            }
            float half = Mathf.Max(up, aside / Mathf.Max(0.2f, aspect)) * LookAir;
            verticalFov = Mathf.Clamp(2f * Mathf.Atan(half) * Mathf.Rad2Deg, least, LookMost);
        }

        /// <summary>The air round what one looks at, a share of the picture; the narrowest and the widest look, degrees (five or six monitors from over the keys, on one's feet: 100 on a wide screen; on a 16:10 one the outer ones end at its very edge).</summary>
        const float LookAir = 1.06f, LookLeast = 45f;
        public const float LookMost = 106f;
        /// <summary>The narrowest look at a kiosk, degrees: its one small screen, with its list to read, takes most of the picture.</summary>
        public const float LookLeastKiosk = 32f;
        /// <summary>It is found in this many rounds; a corner beside the eye counts as this far before it, metres.</summary>
        const int LookPasses = 8;
        const float LookNearest = 0.05f;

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
