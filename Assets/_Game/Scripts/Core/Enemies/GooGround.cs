using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>One place goo can lie on: a level rectangle of the floor, of a step or of a stair's landing.</summary>
    public readonly struct GooSpot
    {
        /// <summary>Its rectangle in the world (x, z) and the height of what it lies on.</summary>
        public readonly Rect Area;
        public readonly float Y;
        public GooSpot(Rect area, float y) { Area = area; Y = y; }
        public float Size => Area.width * Area.height;
    }

    /// <summary>A way from one spot to the one beside it (each spot has its own list: there and back are two).</summary>
    public readonly struct GooWay
    {
        public readonly int To;
        /// <summary>Which side it leaves by: 0 +x, 1 −x, 2 +z, 3 −z.</summary>
        public readonly int Side;
        /// <summary>How much of that side is open, metres.</summary>
        public readonly float Width;
        /// <summary>The door it goes under (index in <see cref="LevelLayout.AutoDoors"/>), −1 none.</summary>
        public readonly int Door;
        public GooWay(int to, int side, float width, int door) { To = to; Side = side; Width = width; Door = door; }
    }

    /// <summary>
    /// Where goo can flow (pure): the house's floors in cells of <see cref="Cell"/>, its staircases step by step, and the ways
    /// between them — through doorways and breaches, not through walls; down the steps; off a gallery's edge or through a hole
    /// onto the floor under it. Spots are made as the goo comes to them and keep their numbers. Off the house's plan (the robot zoo's pens, a
    /// scene without a house) it is a bare floor at the height it was asked at.
    /// </summary>
    public sealed class GooGround
    {
        /// <summary>A floor cell's side, metres: half a cell of the plan, so walls run between the cells.</summary>
        public const float Cell = HousePlan.Res / 2f;
        /// <summary>Two spots lie level if their heights differ by less, metres.</summary>
        public const float Level = 0.02f;

        const short Free = 0, Wall = -1;                    // (an edge between two cells; over 0: a door's number + 1)
        static readonly int[] s_DX = { 1, -1, 0, 0 }, s_DZ = { 0, 0, 1, -1 };

        readonly LevelLayout m_Layout;
        readonly HousePlan m_Plan;
        readonly int m_NX, m_NZ;
        readonly short[][] m_Edges;                         // per floor: the +x edge and the +z edge of every cell
        readonly Dictionary<(int floor, int x, int z), int> m_Cells = new();
        readonly Dictionary<(int floor, int x, int z), List<(int spot, int side, float width)>> m_StairMouths = new();
        readonly int[] m_StairFirst;                        // the first of each staircase's spots, −1: not made yet
        readonly int[] m_StairCount;
        readonly Dictionary<int, float> m_OpenFloors = new();   // off the plan: floor number → height
        readonly List<GooSpot> m_Spots = new();
        readonly List<List<GooWay>> m_Ways = new();
        readonly List<(int floor, int x, int z)> m_Keys = new();
        IReadOnlyList<(Rect hole, int floor)> m_Holes;      // knocked in the floors since the house was built
        int m_SeenOpenings, m_SeenHoles;

        public GooGround(LevelLayout layout)
        {
            m_Layout = layout;
            m_Plan = layout?.Plan;
            if (m_Plan == null) return;
            m_SeenOpenings = m_Plan.Openings.Count;
            m_NX = m_Plan.NX * 2;
            m_NZ = m_Plan.NZ * 2;
            m_Edges = new short[m_Plan.Floors][];
            m_StairFirst = new int[layout.Stairs.Count];
            m_StairCount = new int[layout.Stairs.Count];
            for (int i = 0; i < m_StairFirst.Length; i++) m_StairFirst[i] = -1;
        }

        public int Count => m_Spots.Count;
        public GooSpot this[int spot] => m_Spots[spot];

        /// <summary>The ways out of a spot (worked out the first time they are asked for).</summary>
        internal List<GooWay> Ways(int spot) => m_Ways[spot] ??= WaysOf(spot);

        /// <summary>
        /// A wall may have been broken through or a hole knocked in a floor (<paramref name="holes"/>, all of the house's) since the
        /// last look: the ways are worked out anew then. <paramref name="fell"/>: a spot whose floor is gone and the one under it (−1 none).
        /// </summary>
        public void Follow(IReadOnlyList<(Rect hole, int floor)> holes, System.Action<int, int> fell)
        {
            if (m_Plan == null || m_Plan.Openings.Count == m_SeenOpenings && (holes?.Count ?? 0) == m_SeenHoles) return;
            m_SeenOpenings = m_Plan.Openings.Count;
            m_SeenHoles = holes?.Count ?? 0;
            m_Holes = holes;
            System.Array.Clear(m_Edges, 0, m_Edges.Length);
            var gone = new List<(int floor, int x, int z)>();
            foreach (var kv in m_Cells) if (kv.Value < 0 || InHole(kv.Key.floor, kv.Key.x, kv.Key.z)) gone.Add(kv.Key);
            for (int i = 0; i < m_Ways.Count; i++) if (m_Keys[i].floor >= 0) m_Ways[i] = null;
            foreach (var key in gone)
            {
                int was = m_Cells[key];
                m_Cells.Remove(key);
                if (was >= 0) fell(was, Under(key.floor, key.x, key.z));
            }
        }

        bool InHole(int f, int x, int z)
        {
            if (m_SeenHoles == 0) return false;
            var middle = new Vector2((x + 0.5f) * Cell, (z + 0.5f) * Cell);
            for (int i = 0; i < m_SeenHoles; i++) if (m_Holes[i].floor == f && m_Holes[i].hole.Contains(middle)) return true;
            return false;
        }

        /// <summary>The spot a point stands on (made if there was none), −1 where goo cannot lie: in a wall, over a hole.</summary>
        public int At(Vector3 p)
        {
            int stair = OnStairs(p, make: true);
            if (stair >= 0) return stair;
            int f = LevelLayout.FloorOf(p.y);
            if (OffPlan(f) && !m_OpenFloors.ContainsKey(f)) m_OpenFloors[f] = p.y;
            return CellAt(f, Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
        }

        /// <summary>A step or a landing of a staircase (bare), not a storey's floor (its finish lies on the slab).</summary>
        internal bool OnStair(int spot) => m_Keys[spot].floor < 0;

        /// <summary>The spot at a point if goo ever came near it, −1 if not.</summary>
        public int Known(Vector3 p)
        {
            int stair = OnStairs(p, make: false);
            if (stair >= 0) return stair;
            return m_Cells.TryGetValue((LevelLayout.FloorOf(p.y), Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)), out int spot) ? spot : -1;
        }

        /// <summary>Two points stand in one room (or both off the plan): nothing between them would keep goo apart.</summary>
        public bool SameRoom(Vector3 a, Vector3 b)
        {
            int f = LevelLayout.FloorOf(a.y);
            if (OffPlan(f)) return PenOf(a.x, a.z, f) == PenOf(b.x, b.z, f);
            return m_Plan.SpaceAt(f, new Vector2(a.x, a.z)) == m_Plan.SpaceAt(f, new Vector2(b.x, b.z));
        }

        bool OffPlan(int f) => m_Plan == null || f >= m_Plan.Floors;

        // ------------------------------------------------------------------------- the floors

        int CellAt(int f, int x, int z)
        {
            var key = (f, x, z);
            if (m_Cells.TryGetValue(key, out int spot)) return spot;
            spot = IsFloor(f, x, z) ? Add(new GooSpot(new Rect(x * Cell, z * Cell, Cell, Cell), OffPlan(f) ? m_OpenFloors[f] : LevelLayout.FloorY(f)), key) : -1;
            m_Cells[key] = spot;
            return spot;
        }

        int Add(GooSpot spot, (int, int, int) key)
        {
            m_Spots.Add(spot);
            m_Ways.Add(null);
            m_Keys.Add(key);
            return m_Spots.Count - 1;
        }

        bool IsFloor(int f, int x, int z)
        {
            var middle = new Vector2((x + 0.5f) * Cell, (z + 0.5f) * Cell);
            if (OffPlan(f)) return m_Plan == null || PenOf(middle.x, middle.y, f) >= 0;
            if (m_Plan.KindAt(f, Half(x), Half(z)) != CellKind.Room || InHole(f, x, z)) return false;
            foreach (var s in m_Layout.Stairs)
            {
                if (s.Floor == f)
                {
                    var (u, v) = Local(s, middle);
                    if (u > 0f && u < LevelMetrics.FlightStart && v > 0f && v < StairGeometry.LaneB1) return false;
                }
                else if (s.Floor + 1 == f && StairHoles.HoleOf(s).Contains(middle)) return false;
            }
            if (f == m_Plan.Ground)
                foreach (var hole in m_Layout.ShaftHoles)
                    if (hole.Contains(middle)) return false;
            return true;
        }

        /// <summary>The robot zoo's pen a point is in (<see cref="RobotZoo"/>: the only floor over the house's), −1 none; 0 without a house.</summary>
        int PenOf(float x, float z, int f)
        {
            if (m_Plan == null) return 0;
            int count = RobotZoo.Kinds().Count;
            var origin = RobotZoo.Origin(m_Layout.Floors, count);
            for (int i = 0; i < count; i++)
                if (RobotZoo.PenOf(origin, i, count).Contains(new Vector2(x, z))) return i;
            return -1;
        }

        static int Half(int cell) => cell >> 1;             // (down for the negative too)

        List<GooWay> WaysOf(int spot)
        {
            var ways = new List<GooWay>(4);
            var (f, x, z) = m_Keys[spot];
            if (f < 0) return ways;                         // (a staircase's: given with it)
            for (int side = 0; side < 4; side++)
            {
                int nx = x + s_DX[side], nz = z + s_DZ[side];
                short edge = EdgeOf(f, x, z, side);
                if (edge == Wall) continue;
                int to = CellAt(f, nx, nz);
                if (to < 0) to = Under(f, nx, nz);
                if (to >= 0) ways.Add(new GooWay(to, side, Cell, edge - 1));
            }
            StairsNear(f, m_Spots[spot].Area);
            if (m_StairMouths.TryGetValue((f, x, z), out var mouths))
                foreach (var (to, side, width) in mouths) ways.Add(new GooWay(to, side, width, -1));
            return ways;
        }

        /// <summary>The floor under a void: a storey down, or more.</summary>
        int Under(int f, int x, int z)
        {
            bool Falls(int floor) => m_Plan.KindAt(floor, Half(x), Half(z)) == CellKind.Void || InHole(floor, x, z);
            if (OffPlan(f) || !Falls(f)) return -1;
            for (int g = f - 1; g >= 0; g--)
                if (!Falls(g)) return CellAt(g, x, z);
            return -1;
        }

        // ------------------------------------------------------------------------- the walls and what is open in them

        short EdgeOf(int f, int x, int z, int side)
        {
            if (OffPlan(f)) return Free;
            if (side == 1) x--;
            if (side == 3) z--;
            if (x < 0 || z < 0 || x >= m_NX || z >= m_NZ) return Wall;
            return (m_Edges[f] ??= EdgesOf(f))[(z * m_NX + x) * 2 + (side < 2 ? 0 : 1)];
        }

        short[] EdgesOf(int f)
        {
            var edges = new short[m_NX * m_NZ * 2];
            for (int i = 0; i < m_Plan.Walls.Count; i++)
            {
                var w = m_Plan.Walls[i];
                if (w.Floor != f || w.Shaped || w.Railing) continue;    // (behind a shaped one lies a pocket: no floor; goo goes under a railing)
                Mark(edges, w, 0f, w.Length, Wall);
                foreach (int n in m_Plan.Openings.In(i))
                {
                    var o = m_Plan.Openings[n];
                    if (!OnTheFloor(o)) continue;
                    float half = o.Kind == EdgeType.Open ? w.Length / 2f : LevelMetrics.ClearWidth(o.Width) / 2f;
                    Mark(edges, w, o.At - half, o.At + half, Free);
                }
            }
            for (int d = 0; d < m_Layout.AutoDoors.Count; d++)
            {
                var way = m_Layout.DoorwayOf(d);
                if (way.Floor != f || way.Wall < 0 || way.Wall >= m_Plan.Walls.Count) continue;
                var w = m_Plan.Walls[way.Wall];
                if (w.Shaped) continue;
                float at = Vector2.Dot(new Vector2(way.Position.x, way.Position.z) - w.A, w.Dir), half = LevelMetrics.ClearWidth(way.Width) / 2f;
                Mark(edges, w, at - half, at + half, (short)(d + 1));
            }
            return edges;
        }

        /// <summary>Is an opening's bottom the floor itself (a vent's, a window's sill keeps goo in).</summary>
        static bool OnTheFloor(PlanOpening o) => o.Kind is EdgeType.Door or EdgeType.Open or EdgeType.Breach or EdgeType.Hole or EdgeType.Squeeze;

        void Mark(short[] edges, PlanWall w, float from, float to, short what)
        {
            bool alongX = Mathf.Abs(w.Dir.x) > 0.5f;
            int n = Mathf.RoundToInt(w.Length / Cell);
            for (int k = 0; k < n; k++)
            {
                float t = (k + 0.5f) * Cell;
                if (t < from || t > to) continue;
                var p = w.At(t);
                // (the edge lies between this cell and the one before it across the wall)
                int x = alongX ? Mathf.FloorToInt(p.x / Cell) : Mathf.RoundToInt(p.x / Cell) - 1;
                int z = alongX ? Mathf.RoundToInt(p.y / Cell) - 1 : Mathf.FloorToInt(p.y / Cell);
                if (x < 0 || z < 0 || x >= m_NX || z >= m_NZ) continue;
                edges[(z * m_NX + x) * 2 + (alongX ? 1 : 0)] = what;
            }
        }

        // ------------------------------------------------------------------------- the stairs

        /// <summary>A point in a staircase's corner frame (<see cref="StairGeometry"/>): u along the flights, v across.</summary>
        static (float u, float v) Local(in Stair s, Vector2 p)
        {
            float x = (s.Origin.x - p.x) * s.Corner.x, z = (s.Origin.y - p.y) * s.Corner.y;
            return s.Flip ? (z, x) : (x, z);
        }

        static Rect World(in Stair s, float u0, float u1, float v0, float v1)
        {
            var a = StairGeometry.ToWorld(s, new Vector3(u0, 0f, v0));
            var b = StairGeometry.ToWorld(s, new Vector3(u1, 0f, v1));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        }

        /// <summary>The side of a spot that looks along the frame's u (or v), up or down it.</summary>
        static int SideOf(in Stair s, bool alongU, bool up)
        {
            bool x = alongU != s.Flip;
            bool plus = (x ? s.Corner.x : s.Corner.y) < 0;  // (u and v run away from the corner)
            return (x ? 0 : 2) + (plus == up ? 0 : 1);
        }

        void StairsNear(int f, Rect area)
        {
            if (m_StairFirst == null) return;
            for (int i = 0; i < m_StairFirst.Length; i++)
            {
                var s = m_Layout.Stairs[i];
                if (m_StairFirst[i] < 0 && (s.Floor == f || s.Floor + 1 == f) && StairHoles.StairArea(s, Cell).Overlaps(area)) MakeStairs(i);
            }
        }

        int OnStairs(Vector3 p, bool make)
        {
            if (m_StairFirst == null) return -1;
            for (int i = 0; i < m_StairFirst.Length; i++)
            {
                var s = m_Layout.Stairs[i];
                float up = p.y - LevelLayout.FloorY(s.Floor);
                if (up < 0.15f || up > LevelMetrics.FloorHeight - 0.15f || !StairHoles.StairArea(s, 0f).Contains(new Vector2(p.x, p.z))) continue;
                if (m_StairFirst[i] < 0)
                {
                    if (!make) return -1;
                    MakeStairs(i);
                }
                int best = -1;
                float near = 0.6f;                          // (a foot in the air between two steps)
                for (int k = m_StairFirst[i]; k < m_StairFirst[i] + m_StairCount[i]; k++)
                {
                    float d = Mathf.Abs(m_Spots[k].Y - p.y);
                    if (d < near && m_Spots[k].Area.Contains(new Vector2(p.x, p.z))) (best, near) = (k, d);
                }
                return best;
            }
            return -1;
        }

        /// <summary>
        /// A staircase's spots: each step of both flights in a row across, the half landing in a grid — and the ways down them:
        /// from the floor above onto the last step, step by step, over the landing, off the first step onto the floor.
        /// </summary>
        void MakeStairs(int index)
        {
            var s = m_Layout.Stairs[index];
            m_StairFirst[index] = m_Spots.Count;
            const int steps = LevelMetrics.StepsPerFlight, across = 7;
            const float run = LevelMetrics.StepRun, half = LevelMetrics.FloorHeight / 2f, rise = half / steps, start = LevelMetrics.FlightStart, landing = LevelMetrics.LandingEnd;
            float y0 = LevelLayout.FloorY(s.Floor), end = s.Stacked ? start : LevelMetrics.StairSize;
            int Put(float u0, float u1, float v0, float v1, float y)
            {
                int n = Add(new GooSpot(World(s, u0, u1, v0, v1), y0 + y), (-1, 0, 0));
                m_Ways[n] = new List<GooWay>(4);
                return n;
            }
            void Join(int a, int b, bool alongU, bool up, float width)
            {
                m_Ways[a].Add(new GooWay(b, SideOf(s, alongU, up), width, -1));
                m_Ways[b].Add(new GooWay(a, SideOf(s, alongU, !up), width, -1));
            }
            float A(int k) => Mathf.Lerp(StairGeometry.LaneA0, StairGeometry.LaneA1, k / (float)across);
            float B(int k) => Mathf.Lerp(StairGeometry.LaneB0, StairGeometry.LaneB1, k / (float)across);

            int[,] first = new int[steps, across], second = new int[steps, across];
            for (int i = 0; i < steps; i++)
                for (int k = 0; k < across; k++)
                {
                    first[i, k] = Put(start - (i + 1) * run, start - i * run, A(k), A(k + 1), (i + 1) * rise);
                    second[i, k] = Put(landing + i * run, i == steps - 1 ? end : landing + (i + 1) * run, B(k), B(k + 1), half + (i + 1) * rise);
                    if (k > 0) Join(first[i, k - 1], first[i, k], false, true, run);
                    if (k > 0) Join(second[i, k - 1], second[i, k], false, true, run);
                    if (i > 0) Join(first[i - 1, k], first[i, k], true, false, A(k + 1) - A(k));
                    if (i > 0) Join(second[i - 1, k], second[i, k], true, true, B(k + 1) - B(k));
                }
            const int deep = 4, wide = 15;
            var rest = new int[deep, wide];
            float U(int i) => Mathf.Lerp(0.12f, landing, i / (float)deep);
            float V(int k) => Mathf.Lerp(0.12f, StairGeometry.LaneB1, k / (float)wide);
            for (int i = 0; i < deep; i++)
                for (int k = 0; k < wide; k++)
                {
                    rest[i, k] = Put(U(i), U(i + 1), V(k), V(k + 1), half);
                    if (i > 0) Join(rest[i - 1, k], rest[i, k], true, true, V(k + 1) - V(k));
                    if (k > 0) Join(rest[i, k - 1], rest[i, k], false, true, U(i + 1) - U(i));
                }
            for (int k = 0; k < across; k++)
                for (int j = 0; j < wide; j++)
                {
                    float a = Mathf.Min(A(k + 1), V(j + 1)) - Mathf.Max(A(k), V(j)), b = Mathf.Min(B(k + 1), V(j + 1)) - Mathf.Max(B(k), V(j));
                    if (a > 0.01f) Join(rest[deep - 1, j], first[steps - 1, k], true, true, a);
                    if (b > 0.01f) Join(rest[deep - 1, j], second[0, k], true, true, b);
                }
            m_StairCount[index] = m_Spots.Count - m_StairFirst[index];

            // where it meets the floors: the first step the one it starts from, the last one the one it comes up to
            void Mouth(int step, float u, float v0, float v1, int floor)
            {
                var at = StairGeometry.ToWorld(s, new Vector3(u + 0.1f, 0f, (v0 + v1) / 2f));
                var key = (floor, Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.z / Cell));
                int cell = CellAt(key.floor, key.Item2, key.Item3);
                if (cell < 0) return;
                m_Ways[step].Add(new GooWay(cell, SideOf(s, true, true), v1 - v0, -1));
                if (!m_StairMouths.TryGetValue(key, out var list)) m_StairMouths[key] = list = new List<(int, int, float)>();
                list.Add((step, SideOf(s, true, false), v1 - v0));
            }
            for (int k = 0; k < across; k++)
            {
                Mouth(first[0, k], start, A(k), A(k + 1), s.Floor);
                Mouth(second[steps - 1, k], end, B(k), B(k + 1), s.Floor + 1);
            }
        }
    }
}
