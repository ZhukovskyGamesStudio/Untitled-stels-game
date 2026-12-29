using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>What a row of a hanging sign leads to.</summary>
    public enum WayTarget : byte { Unit, Stairs, Exit }

    /// <summary>Where a row's arrow points, for whoever reads the sign.</summary>
    public enum WayTurn : byte { Left, Ahead, Right }

    /// <summary>One row of a hanging sign: a department (its colour and name), the stairs or the way out, and its arrow.</summary>
    public struct WayRow
    {
        public WayTarget Target;
        public HospitalUnit Unit;
        public WayTurn Turn;
        /// <summary>How far along the corridors, in plan cells (the nearer first when the rows are too many).</summary>
        public int Steps;
        /// <summary>The arm of its fork the arrow points into (<see cref="WayFork.Arms"/>).</summary>
        internal int Arm;
    }

    /// <summary>Where lanes meet on a floor (a fork, or a corner: two arms), its arms and the sign at each (−1: none).</summary>
    internal sealed class WayFork
    {
        public int Floor;
        public readonly List<int> Cells = new();
        public List<(int dir, List<int> mouth)> Arms;
        public int[] PostOf;
    }

    /// <summary>A sign hung from the ceiling at the mouth of one arm of a corridor fork, read by whoever comes along that arm.</summary>
    public sealed class WayPost
    {
        public int Floor;
        /// <summary>The middle of the plate's top edge (it hangs from the ceiling over it).</summary>
        public Vector3 Position;
        /// <summary>The way its face looks: out along the arm, towards whoever comes along it.</summary>
        public Vector3 Facing;
        public readonly List<WayRow> Rows = new();
    }

    /// <summary>The floor's number on a stairwell's wall beside its door onto the floor.</summary>
    public struct WayPlate
    {
        public int Floor;
        /// <summary>The plate's middle, on the wall's face.</summary>
        public Vector3 Position;
        /// <summary>Out of the wall, into the stairwell.</summary>
        public Vector3 Facing;
        /// <summary>The number written on it: the ground floor is 1.</summary>
        public int Number;
    }

    /// <summary>A hospital's wayfinding (<see cref="Wayfinding.Of"/>): the colours along its corridors, its signs and floor numbers.</summary>
    public sealed class WayPlan
    {
        public readonly List<WayPost> Posts = new();
        public readonly List<WayPlate> Plates = new();
        /// <summary>Per floor (null: no corridor), cell x + z · NX: the department a corridor cell runs past (None elsewhere).</summary>
        internal HospitalUnit[][] Field;
        /// <summary>Per floor, cell x + z · NX: a corridor; a place where lanes meet.</summary>
        internal bool[][] Corridors, Meets;
        /// <summary>Every place lanes meet with two arms or more (the walk the signs describe: <c>WayfindingTests</c>).</summary>
        internal readonly List<WayFork> Forks = new();
        internal int NX, NZ;

        /// <summary>The department a corridor's spot runs past (its stripe's colour), None off the corridors.</summary>
        public HospitalUnit UnitAt(int floor, Vector2 p)
        {
            if (Field == null || floor < 0 || floor >= Field.Length || Field[floor] == null) return HospitalUnit.None;
            var c = HousePlan.CellOf(p);
            return c.x < 0 || c.y < 0 || c.x >= NX || c.y >= NZ ? HospitalUnit.None : Field[floor][c.x + c.y * NX];
        }

        /// <summary>
        /// The department along a corridor's wall face, at a distance along it (its stripe takes that colour); null when the
        /// face is not a corridor's.
        /// </summary>
        public Func<float, HospitalUnit> StripeOf(WallFace f, PlanRoom room)
        {
            if (room == null || room.Type != RoomType.Corridor || f.Floor < 0 || Field == null || f.Floor >= Field.Length || Field[f.Floor] == null) return null;
            int floor = f.Floor;
            return u =>
            {
                var p = f.At(u) + f.Normal * Wayfinding.BandProbe;
                return UnitAt(floor, new Vector2(p.x, p.z));
            };
        }
    }

    /// <summary>
    /// A hospital shows the way (Docs/HospitalWayfinding.md, C): the stripe along a corridor's walls takes the colour of the
    /// department its rooms belong to (<see cref="HospitalUnit"/>, step B), a sign hangs at the mouth of every arm of a
    /// corridor fork naming the departments of the floor, the stairs and, on the ground floor, the way out, each with its
    /// arrow along the shortest way by the corridors; every stairwell shows the floor's number by its door. Pure: from
    /// the plan alone, the same on every peer.
    /// </summary>
    public static class Wayfinding
    {
        /// <summary>The most rows a sign has (the stairs and the way out always among them, then the nearest departments).</summary>
        public const int MaxRows = 5;
        /// <summary>A sign's top edge over its floor and its half width.</summary>
        public const float PostTop = 2.55f, PostHalfWidth = 0.5f;
        /// <summary>A floor number's middle over its floor, its half width and half height.</summary>
        public const float PlateY = 1.6f, PlateHalfWidth = 0.21f, PlateHalfHeight = 0.2f;
        /// <summary>How far into the corridor a wall's stripe looks for its department.</summary>
        public const float BandProbe = 0.3f;
        /// <summary>A department's stretch of stripe shorter than this goes to its neighbour's colour (no flicker of colours).</summary>
        const float ShortestBand = 1.0f;
        /// <summary>A corridor no wider than this many cells (4 m) one way is a lane; wider both ways, lanes meet there.</summary>
        const int LaneWidth = 8;
        /// <summary>A lane at least this many cells (3 m) long leaves a meeting place as an arm (a shorter stub leads nowhere).</summary>
        const int ArmMin = 6;
        /// <summary>A sign hangs this far into its arm past the fork.</summary>
        const float PostInto = 0.5f;
        /// <summary>What begins nearer a fork than this many cells (4 m) is in sight there: no row for it.</summary>
        const int InSight = 8;
        const int Units = (int)HospitalUnit.Admin + 1;

        static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
        static readonly ConditionalWeakTable<LevelLayout, WayPlan> s_Plans = new();

        /// <summary>The house's wayfinding (made once per layout), or null: not a hospital.</summary>
        public static WayPlan Of(LevelLayout l)
        {
            if (l?.Plan == null || l.PlanKind != HouseKind.Hospital) return null;
            return s_Plans.GetValue(l, Make);
        }

        static WayPlan Make(LevelLayout l)
        {
            var plan = l.Plan;
            int nx = plan.NX, nz = plan.NZ;
            var w = new WayPlan { NX = nx, NZ = nz, Field = new HospitalUnit[plan.Floors][], Corridors = new bool[plan.Floors][], Meets = new bool[plan.Floors][] };
            // a clinic (eye, dental) has no departments: its corridors keep their own band and only its floors are numbered
            bool departments = false;
            foreach (var r in plan.Rooms) if (r.Unit != HospitalUnit.None) { departments = true; break; }
            for (int f = Mathf.Max(0, plan.Ground); departments && f < plan.Floors; f++)
            {
                var corridor = new bool[nx * nz];
                bool any = false;
                for (int z = 0; z < nz; z++)
                    for (int x = 0; x < nx; x++)
                        if (TypeAt(plan, f, x, z) == RoomType.Corridor) { corridor[x + z * nx] = true; any = true; }
                if (!any) continue;
                w.Field[f] = Colour(plan, f, corridor);
                w.Corridors[f] = corridor;
                Forks(w, l, f, corridor);
            }
            Plates(w, l);
            return w;
        }

        static RoomType? TypeAt(HousePlan plan, int f, int x, int z)
        {
            if (plan.KindAt(f, x, z) != CellKind.Room) return null;
            int id = plan.IdAt(f, x, z);
            return id >= 0 && id < plan.Rooms.Count ? plan.Rooms[id].Type : null;
        }

        static HospitalUnit UnitOfCell(HousePlan plan, int f, int x, int z)
        {
            if (plan.KindAt(f, x, z) != CellKind.Room) return HospitalUnit.None;
            int id = plan.IdAt(f, x, z);
            return id >= 0 && id < plan.Rooms.Count ? plan.Rooms[id].Unit : HospitalUnit.None;
        }

        /// <summary>
        /// Every corridor cell's department: a cell beside a department's room takes it (the most of its sides), the rest
        /// the nearest such cell's along the corridor.
        /// </summary>
        static HospitalUnit[] Colour(HousePlan plan, int f, bool[] corridor)
        {
            int nx = plan.NX, nz = plan.NZ;
            var field = new HospitalUnit[nx * nz];
            var q = new Queue<int>();
            var count = new int[Units];
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    if (!corridor[x + z * nx]) continue;
                    Array.Clear(count, 0, Units);
                    foreach (var d in Dirs) count[(int)UnitOfCell(plan, f, x + d.x, z + d.y)]++;
                    int best = 0;
                    for (int k = 1; k < Units; k++)
                        if (count[k] > count[best] || (best == 0 && count[k] > 0)) best = k;
                    if (best == 0) continue;
                    field[x + z * nx] = (HospitalUnit)best;
                    q.Enqueue(x + z * nx);
                }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % nx, z = i / nx;
                foreach (var d in Dirs)
                {
                    int ax = x + d.x, az = z + d.y;
                    if (ax < 0 || az < 0 || ax >= nx || az >= nz) continue;
                    int n = ax + az * nx;
                    if (!corridor[n] || field[n] != HospitalUnit.None) continue;
                    field[n] = field[i];
                    q.Enqueue(n);
                }
            }
            return field;
        }

        /// <summary>
        /// The colours along a wall face between <paramref name="u0"/> and <paramref name="u1"/>: runs of one department, a
        /// run shorter than <see cref="ShortestBand"/> or of none taken by its neighbour.
        /// </summary>
        public static List<(float a, float b, HospitalUnit unit)> Runs(Func<float, HospitalUnit> at, float u0, float u1)
        {
            var runs = new List<(float a, float b, HospitalUnit unit)>();
            if (u1 - u0 < 0.01f) return runs;
            int n = Mathf.Max(1, Mathf.CeilToInt((u1 - u0) / (HousePlan.Res / 2f)));
            float step = (u1 - u0) / n;
            for (int i = 0; i < n; i++)
            {
                var unit = at(u0 + step * (i + 0.5f));
                float a = u0 + step * i, b = i == n - 1 ? u1 : u0 + step * (i + 1);
                if (runs.Count > 0 && runs[^1].unit == unit) runs[^1] = (runs[^1].a, b, unit);
                else runs.Add((a, b, unit));
            }
            // the short and the unknown go to a neighbour: the longer, the one before on a tie
            bool merged = true;
            while (merged && runs.Count > 1)
            {
                merged = false;
                int worst = -1;
                for (int i = 0; i < runs.Count; i++)
                {
                    var r = runs[i];
                    if (r.unit != HospitalUnit.None && r.b - r.a >= ShortestBand) continue;
                    if (worst < 0 || (runs[worst].unit != HospitalUnit.None && r.unit == HospitalUnit.None)
                        || ((r.unit == HospitalUnit.None) == (runs[worst].unit == HospitalUnit.None) && r.b - r.a < runs[worst].b - runs[worst].a)) worst = i;
                }
                if (worst < 0) break;
                int into = worst == 0 ? 1 : worst == runs.Count - 1 ? worst - 1
                    : runs[worst + 1].b - runs[worst + 1].a > runs[worst - 1].b - runs[worst - 1].a && runs[worst + 1].unit != HospitalUnit.None ? worst + 1 : worst - 1;
                var w = runs[worst];
                var t = runs[into];
                var unit = t.unit != HospitalUnit.None ? t.unit : w.unit;
                runs[into] = (Mathf.Min(w.a, t.a), Mathf.Max(w.b, t.b), unit);
                runs.RemoveAt(worst);
                // neighbours of one colour now side by side join
                for (int i = runs.Count - 1; i > 0; i--)
                    if (runs[i].unit == runs[i - 1].unit) { runs[i - 1] = (runs[i - 1].a, runs[i].b, runs[i].unit); runs.RemoveAt(i); }
                merged = true;
            }
            return runs;
        }

        // ---------------------------------------------------------------- the signs at the forks

        /// <summary>Where a way leads on a floor: the corridor cells it begins at.</summary>
        readonly struct Goal
        {
            public readonly WayTarget Target;
            public readonly HospitalUnit Unit;
            public readonly int[] Dist;
            public Goal(WayTarget target, HospitalUnit unit, int[] dist) { Target = target; Unit = unit; Dist = dist; }
        }

        static void Forks(WayPlan w, LevelLayout l, int f, bool[] corridor)
        {
            var plan = l.Plan;
            int nx = plan.NX, nz = plan.NZ;
            // how far each corridor cell's row and column run: narrow one way, a lane the other way; wide both ways, where
            // lanes meet (a crossing, a T, a hall where several meet)
            var across = new int[nx * nz];
            var down = new int[nx * nz];
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx;)
                {
                    if (!corridor[x + z * nx]) { x++; continue; }
                    int e = x;
                    while (e < nx && corridor[e + z * nx]) e++;
                    for (int k = x; k < e; k++) across[k + z * nx] = e - x;
                    x = e;
                }
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz;)
                {
                    if (!corridor[x + z * nx]) { z++; continue; }
                    int e = z;
                    while (e < nz && corridor[x + e * nx]) e++;
                    for (int k = z; k < e; k++) down[x + k * nx] = e - z;
                    z = e;
                }
            var meet = new bool[nx * nz];
            w.Meets[f] = meet;
            bool any = false;
            for (int i = 0; i < meet.Length; i++)
                if (corridor[i] && across[i] > LaneWidth && down[i] > LaneWidth) { meet[i] = true; any = true; }
            if (!any) return;
            var walk = new Walk(l, f, corridor);
            var goals = Goals(w, l, f, walk);
            if (goals.Count == 0) return;

            var seen = new bool[nx * nz];
            var cluster = new List<int>();
            var q = new Queue<int>();
            for (int start = 0; start < nx * nz; start++)
            {
                if (!meet[start] || seen[start]) continue;
                cluster.Clear();
                seen[start] = true;
                q.Enqueue(start);
                while (q.Count > 0)
                {
                    int i = q.Dequeue();
                    cluster.Add(i);
                    foreach (var d in Dirs)
                    {
                        int x = i % nx + d.x, z = i / nx + d.y;
                        if (x < 0 || z < 0 || x >= nx || z >= nz) continue;
                        int n = x + z * nx;
                        if (!meet[n] || seen[n]) continue;
                        seen[n] = true;
                        q.Enqueue(n);
                    }
                }
                var arms = Arms(plan, corridor, meet, across, down, cluster);
                if (arms.Count < 2) continue;
                var fork = new WayFork { Floor = f, Arms = arms, PostOf = new int[arms.Count] };
                fork.Cells.AddRange(cluster);
                for (int a = 0; a < arms.Count; a++) fork.PostOf[a] = -1;
                w.Forks.Add(fork);
                if (arms.Count < 3) continue; // a corner: one way on
                Fork(w, fork, goals, nx);
            }
        }

        /// <summary>
        /// The lanes leaving a place where lanes meet: on each side, every run of lane cells along it (a lane across that
        /// side: running away from it), at least <see cref="ArmMin"/> long.
        /// </summary>
        static List<(int dir, List<int> mouth)> Arms(HousePlan plan, bool[] corridor, bool[] meet, int[] across, int[] down, List<int> cluster)
        {
            int nx = plan.NX, nz = plan.NZ;
            var arms = new List<(int dir, List<int> mouth)>();
            var inCluster = new HashSet<int>(cluster);
            for (int k = 0; k < 4; k++)
            {
                var d = Dirs[k];
                bool alongX = d.x != 0;
                var side = new HashSet<int>();
                foreach (int i in cluster)
                {
                    int x = i % nx + d.x, z = i / nx + d.y;
                    if (x < 0 || z < 0 || x >= nx || z >= nz) continue;
                    int n = x + z * nx;
                    if (!corridor[n] || meet[n] || inCluster.Contains(n)) continue;
                    // a lane leaving this way: narrow across it, long along it
                    if (alongX ? down[n] > LaneWidth : across[n] > LaneWidth) continue;
                    side.Add(n);
                }
                // the side's cells in runs: each run one lane
                var done = new HashSet<int>();
                foreach (int c in side)
                {
                    if (done.Contains(c)) continue;
                    var mouth = new List<int>();
                    var stack = new Stack<int>();
                    stack.Push(c);
                    done.Add(c);
                    while (stack.Count > 0)
                    {
                        int i = stack.Pop();
                        mouth.Add(i);
                        foreach (var e in alongX ? new[] { Vector2Int.up, Vector2Int.down } : new[] { Vector2Int.left, Vector2Int.right })
                        {
                            int x = i % nx + e.x, z = i / nx + e.y;
                            if (x < 0 || z < 0 || x >= nx || z >= nz) continue;
                            int n = x + z * nx;
                            if (side.Contains(n) && done.Add(n)) stack.Push(n);
                        }
                    }
                    mouth.Sort();
                    if (mouth.Count >= 2 && ArmLength(corridor, nx, nz, mouth, d, ArmMin) >= ArmMin) arms.Add((k, mouth));
                }
            }
            arms.Sort((a, b) => a.dir != b.dir ? a.dir.CompareTo(b.dir) : a.mouth[0].CompareTo(b.mouth[0]));
            return arms;
        }

        /// <summary>One fork: a sign at the mouth of each of its arms, each row's arrow along the way's arm.</summary>
        static void Fork(WayPlan w, WayFork fork, List<Goal> goals, int nx)
        {
            int f = fork.Floor;
            var arms = fork.Arms;
            var cluster = fork.Cells;
            // each goal: the arm it is nearest by (none: it is in sight there, or out of reach)
            var best = new int[goals.Count];
            var steps = new int[goals.Count];
            for (int g = 0; g < goals.Count; g++)
            {
                var dist = goals[g].Dist;
                int here = int.MaxValue;
                foreach (int i in cluster) here = Mathf.Min(here, dist[i]);
                best[g] = -1;
                steps[g] = here;
                if (here < InSight || here == int.MaxValue) continue;
                int bestDist = int.MaxValue;
                for (int a = 0; a < arms.Count; a++)
                {
                    int m = int.MaxValue;
                    foreach (int i in arms[a].mouth) m = Mathf.Min(m, dist[i]);
                    if (m < bestDist) { bestDist = m; best[g] = a; }
                }
            }

            float y = LevelLayout.FloorY(f) + PostTop;
            for (int s = 0; s < arms.Count; s++)
            {
                var (dir, mouth) = arms[s];
                // read by whoever comes along arm s towards the fork: heading against it
                var heading = -Dirs[dir];
                var left = new Vector2Int(-heading.y, heading.x);
                var rows = new List<WayRow>();
                for (int g = 0; g < goals.Count; g++)
                {
                    int b = best[g];
                    if (b < 0 || b == s || Dirs[arms[b].dir] == Dirs[dir]) continue; // in sight, or back the way the reader came
                    var to = Dirs[arms[b].dir];
                    var turn = to == heading ? WayTurn.Ahead : to == left ? WayTurn.Left : WayTurn.Right;
                    rows.Add(new WayRow { Target = goals[g].Target, Unit = goals[g].Unit, Turn = turn, Steps = steps[g], Arm = b });
                }
                if (rows.Count == 0) continue;
                // too many: the stairs and the way out stay, then the nearest departments
                rows.Sort((a, b) => a.Target != WayTarget.Unit && b.Target == WayTarget.Unit ? -1 : b.Target != WayTarget.Unit && a.Target == WayTarget.Unit ? 1
                    : a.Steps != b.Steps ? a.Steps.CompareTo(b.Steps) : a.Unit.CompareTo(b.Unit));
                if (rows.Count > MaxRows) rows.RemoveRange(MaxRows, rows.Count - MaxRows);
                // on the plate: left, ahead, right; the nearer first
                rows.Sort((a, b) => a.Turn != b.Turn ? a.Turn.CompareTo(b.Turn) : a.Steps != b.Steps ? a.Steps.CompareTo(b.Steps) : a.Target.CompareTo(b.Target));
                var mid = Vector2.zero;
                foreach (int i in mouth) mid += HousePlan.CellCenter(i % nx, i / nx);
                mid /= mouth.Count;
                var out3 = new Vector3(Dirs[dir].x, 0f, Dirs[dir].y);
                var post = new WayPost { Floor = f, Position = new Vector3(mid.x, y, mid.y) + out3 * PostInto, Facing = out3 };
                post.Rows.AddRange(rows);
                fork.PostOf[s] = w.Posts.Count;
                w.Posts.Add(post);
            }
        }

        /// <summary>How far an arm runs on from its mouth (cells, up to <paramref name="enough"/>): its longest line.</summary>
        static int ArmLength(bool[] corridor, int nx, int nz, List<int> mouth, Vector2Int d, int enough)
        {
            int best = 0;
            foreach (int i in mouth)
            {
                int n = 0;
                for (int x = i % nx, z = i / nx; n < enough && x >= 0 && z >= 0 && x < nx && z < nz && corridor[x + z * nx]; x += d.x, z += d.y) n++;
                best = Mathf.Max(best, n);
                if (best >= enough) break;
            }
            return best;
        }

        /// <summary>What the signs of a floor lead to: its departments, its stairs, on the ground floor the way out.</summary>
        static List<Goal> Goals(WayPlan w, LevelLayout l, int f, Walk walk)
        {
            var plan = l.Plan;
            var goals = new List<Goal>();
            var field = w.Field[f];
            for (int u = 1; u < Units; u++)
            {
                var cells = new List<int>();
                for (int i = 0; i < field.Length; i++) if ((int)field[i] == u) cells.Add(i);
                if (cells.Count > 0) goals.Add(new Goal(WayTarget.Unit, (HospitalUnit)u, walk.Distances(cells)));
            }
            var stairs = new List<int>();
            var exits = new List<int>();
            foreach (var d in l.Doorways)
            {
                if (d.Floor != f || d.Kind is not (EdgeType.Door or EdgeType.Open)) continue;
                foreach (float side in new[] { 1f, -1f })
                {
                    int cell = walk.CellBeside(d, side), other = walk.CellBeside(d, -side, false);
                    if (cell < 0) continue;
                    if (d.Exterior) { if (f == plan.Ground) exits.Add(cell); }
                    else if (other >= 0 && TypeAt(plan, f, other % plan.NX, other / plan.NX) == RoomType.Hall) stairs.Add(cell);
                }
            }
            if (stairs.Count > 0) goals.Add(new Goal(WayTarget.Stairs, HospitalUnit.None, walk.Distances(stairs)));
            if (exits.Count > 0) goals.Add(new Goal(WayTarget.Exit, HospitalUnit.None, walk.Distances(exits)));
            return goals;
        }

        /// <summary>
        /// Where the signs' ways run on a floor: its corridors and its lobby (the ground floor's corridors meet there), from
        /// room to room only through a doorway — never through a wall.
        /// </summary>
        sealed class Walk
        {
            readonly HousePlan m_Plan;
            readonly int m_Floor, m_NX, m_NZ;
            readonly bool[] m_On;
            readonly HashSet<long> m_Through = new();

            public Walk(LevelLayout l, int f, bool[] corridor)
            {
                m_Plan = l.Plan;
                m_Floor = f;
                m_NX = m_Plan.NX;
                m_NZ = m_Plan.NZ;
                m_On = (bool[])corridor.Clone();
                for (int z = 0; z < m_NZ; z++)
                    for (int x = 0; x < m_NX; x++)
                        if (TypeAt(m_Plan, f, x, z) is RoomType.Lobby or RoomType.Hall) m_On[x + z * m_NX] = true;
                // the doorways between them: every pair of cells across the wall along the opening's width
                foreach (var d in l.Doorways)
                {
                    if (d.Floor != f || d.Exterior || d.Kind is not (EdgeType.Door or EdgeType.Open)) continue;
                    var along = d.Rotation * Vector3.right;
                    int n = Mathf.Max(1, Mathf.FloorToInt(d.Width / HousePlan.Res));
                    for (int k = 0; k < n; k++)
                    {
                        float t = (k + 0.5f) * (d.Width / n) - d.Width / 2f;
                        int a = CellAt(d.Position + along * t, d, 1f), b = CellAt(d.Position + along * t, d, -1f);
                        if (a < 0 || b < 0 || !m_On[a] || !m_On[b]) continue;
                        m_Through.Add(Key(a, b));
                        m_Through.Add(Key(b, a));
                    }
                }
            }

            static long Key(int a, int b) => ((long)a << 32) | (uint)b;

            int CellAt(Vector3 p, Doorway d, float side)
            {
                var q = p + d.Rotation * Vector3.forward * (side * (LevelMetrics.WallThickness / 2f + HousePlan.Res / 2f));
                var c = HousePlan.CellOf(new Vector2(q.x, q.z));
                return m_Plan.InRange(m_Floor, c.x, c.y) ? c.x + c.y * m_NX : -1;
            }

            /// <summary>The cell on one side of a doorway's middle (−1: outside the plan; with <paramref name="walked"/>, also off the ways).</summary>
            public int CellBeside(Doorway d, float side, bool walked = true)
            {
                int c = CellAt(d.Position, d, side);
                return c < 0 || (walked && !m_On[c]) ? -1 : c;
            }

            /// <summary>Steps along the ways from the nearest of <paramref name="from"/> (int.MaxValue: out of reach).</summary>
            public int[] Distances(List<int> from)
            {
                var dist = new int[m_NX * m_NZ];
                for (int i = 0; i < dist.Length; i++) dist[i] = int.MaxValue;
                var q = new Queue<int>();
                foreach (int i in from)
                    if (dist[i] != 0) { dist[i] = 0; q.Enqueue(i); }
                while (q.Count > 0)
                {
                    int i = q.Dequeue(), x = i % m_NX, z = i / m_NX;
                    int room = m_Plan.IdAt(m_Floor, x, z);
                    foreach (var d in Dirs)
                    {
                        int ax = x + d.x, az = z + d.y;
                        if (ax < 0 || az < 0 || ax >= m_NX || az >= m_NZ) continue;
                        int n = ax + az * m_NX;
                        if (!m_On[n] || dist[n] != int.MaxValue) continue;
                        if (m_Plan.IdAt(m_Floor, ax, az) != room && !m_Through.Contains(Key(i, n))) continue; // a wall between
                        dist[n] = dist[i] + 1;
                        q.Enqueue(n);
                    }
                }
                return dist;
            }
        }

        /// <summary>
        /// A reader following the signs from sign <paramref name="post"/> to a department of one of its rows: along the arm
        /// its arrow points into, lane by lane — through a corner the one way on, at a fork the arrow of the sign there —
        /// until the department's corridor (null: found) or lost (why). What the signs promise; held by the tests.
        /// </summary>
        internal static string Follow(WayPlan w, LevelLayout l, int post, WayRow row)
        {
            if (row.Target != WayTarget.Unit) return null;
            int f = w.Posts[post].Floor, nx = w.NX, nz = w.NZ;
            var corridor = w.Corridors[f];
            var meet = w.Meets[f];
            var field = w.Field[f];
            var forkAt = new Dictionary<int, WayFork>();
            WayFork fork = null;
            foreach (var k in w.Forks)
            {
                if (k.Floor != f) continue;
                foreach (int c in k.Cells) forkAt[c] = k;
                if (System.Array.IndexOf(k.PostOf, post) >= 0) fork = k;
            }
            if (fork == null) return "a sign of no fork";
            var goal = new List<int>();
            for (int i = 0; i < field.Length; i++) if (field[i] == row.Unit) goal.Add(i);
            var dist = new Walk(l, f, corridor).Distances(goal);
            int arm = row.Arm;
            for (int hop = 0; hop < 60; hop++)
            {
                // the lane beyond the arm's mouth, up to the next place lanes meet
                var lane = new HashSet<int>(fork.Arms[arm].mouth);
                var stack = new Stack<int>(lane);
                var next = new HashSet<WayFork>();
                bool open = false;
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    if (field[i] == row.Unit) return null;
                    foreach (var d in Dirs)
                    {
                        int x = i % nx + d.x, z = i / nx + d.y;
                        if (x < 0 || z < 0 || x >= nx || z >= nz) continue;
                        int n = x + z * nx;
                        if (!corridor[n]) continue;
                        if (meet[n])
                        {
                            if (forkAt.TryGetValue(n, out var k)) { if (k != fork) next.Add(k); }
                            else open = true; // a place where lanes meet with one arm: a dead end
                            continue;
                        }
                        if (lane.Add(n)) stack.Push(n);
                    }
                }
                if (next.Count == 0) return open ? "a dead end" : "the lane ends";
                if (next.Count > 1) return "the lane branches";
                foreach (var g in next) fork = g;
                int arrival = -1;
                for (int a = 0; a < fork.Arms.Count && arrival < 0; a++)
                    foreach (int c in fork.Arms[a].mouth)
                        if (lane.Contains(c)) { arrival = a; break; }
                if (arrival < 0) return "no arm in";
                // the department in sight from here: found
                int here = int.MaxValue;
                foreach (int c in fork.Cells) here = Mathf.Min(here, dist[c]);
                if (here < InSight) return null;
                if (fork.Arms.Count == 2) { arm = 1 - arrival; continue; }
                int p = fork.PostOf[arrival];
                if (p < 0) return "a fork with no sign";
                int found = -1;
                var rows = w.Posts[p].Rows;
                for (int r = 0; r < rows.Count; r++)
                    if (rows[r].Target == WayTarget.Unit && rows[r].Unit == row.Unit) found = r;
                if (found < 0) return "a sign without it";
                arm = rows[found].Arm;
            }
            return "too far";
        }

        // ---------------------------------------------------------------- the floor numbers

        /// <summary>
        /// A floor number in every stairwell, on each floor from the ground up, on the wall of its door onto the floor beside
        /// the door (the side with more wall, clear of other doorways and of the flights); a stairwell open to the floor along
        /// that whole wall has it on the nearest of its other walls.
        /// </summary>
        static void Plates(WayPlan w, LevelLayout l)
        {
            var plan = l.Plan;
            var done = new HashSet<(int room, int floor)>();
            var bare = new List<(int room, Doorway way)>();
            foreach (var d in l.Doorways)
            {
                if (d.Floor < plan.Ground || d.Kind is not (EdgeType.Door or EdgeType.Open) || d.Exterior) continue;
                if (d.Wall < 0 || d.Wall >= plan.Walls.Count) continue;
                var across = d.Rotation * Vector3.forward;
                int hall = -1;
                RoomType? other = null;
                Vector3 into = Vector3.zero;
                foreach (float side in new[] { 1f, -1f })
                {
                    var p = d.Position + across * (side * (LevelMetrics.WallThickness / 2f + HousePlan.Res / 2f));
                    var c = HousePlan.CellOf(new Vector2(p.x, p.z));
                    if (!plan.InRange(d.Floor, c.x, c.y) || plan.KindAt(d.Floor, c.x, c.y) != CellKind.Room) continue;
                    int id = plan.IdAt(d.Floor, c.x, c.y);
                    if (id < 0 || id >= plan.Rooms.Count) continue;
                    if (plan.Rooms[id].Type == RoomType.Hall && hall < 0) { hall = id; into = across * side; }
                    else other = plan.Rooms[id].Type;
                }
                if (hall < 0 || other is not (RoomType.Corridor or RoomType.Lobby) || done.Contains((hall, d.Floor))) continue;
                var wall = plan.Walls[d.Wall];
                var a = new Vector3(wall.A.x, 0f, wall.A.y);
                var b = new Vector3(wall.B.x, 0f, wall.B.y);
                float len = (b - a).magnitude;
                var dir = (b - a) / Mathf.Max(0.001f, len);
                float at = Vector3.Dot(d.Position - a, dir);
                // the stretches of this wall taken by its doorways (the wall's ends: a corner's thickness)
                var taken = new List<(float, float)> { (-1f, LevelMetrics.WallThickness), (len - LevelMetrics.WallThickness, len + 1f) };
                foreach (var o in l.Doorways)
                    if (o.Wall == d.Wall && o.Floor == d.Floor)
                    {
                        float t = Vector3.Dot(o.Position - a, dir);
                        taken.Add((t - o.Width / 2f - 0.1f, t + o.Width / 2f + 0.1f));
                    }
                float y = LevelLayout.FloorY(d.Floor) + PlateY;
                float off = d.Width / 2f + 0.2f + PlateHalfWidth;
                // the side with more wall first; in the stairwell, or failing that (no wall clear of the flights) on the
                // floor's side of its door
                float room0 = at - d.Width / 2f, room1 = len - at - d.Width / 2f;
                foreach (var facing in new[] { into, -into })
                {
                    var face = facing * (LevelMetrics.WallThickness / 2f + 0.006f);
                    foreach (float s in room1 > room0 ? new[] { 1f, -1f } : new[] { -1f, 1f })
                    {
                        float t = at + s * off;
                        bool free = true;
                        foreach (var (t0, t1) in taken)
                            if (t + PlateHalfWidth > t0 && t - PlateHalfWidth < t1) { free = false; break; }
                        if (!free) continue;
                        var mid = a + dir * t + new Vector3(0f, y, 0f) + face;
                        if (OnFlights(l, d.Floor, PlateFoot(mid, facing, dir))) continue;
                        w.Plates.Add(new WayPlate { Floor = d.Floor, Position = mid, Facing = facing, Number = d.Floor - plan.Ground + 1 });
                        done.Add((hall, d.Floor));
                        break;
                    }
                    if (done.Contains((hall, d.Floor))) break;
                }
                if (!done.Contains((hall, d.Floor))) bare.Add((hall, d));
            }
            foreach (var (hall, way) in bare)
                if (!done.Contains((hall, way.Floor)) && PlateOnAnotherWall(w, l, hall, way)) done.Add((hall, way.Floor));
        }

        /// <summary>The number of a stairwell with no wall left beside its way in: on an inner wall of it with no doorway, clear of the flights and of what stands there, nearest the way in.</summary>
        static bool PlateOnAnotherWall(WayPlan w, LevelLayout l, int hall, Doorway way)
        {
            var plan = l.Plan;
            WayPlate? best = null;
            float nearest = float.MaxValue;
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var wall = plan.Walls[i];
                if (wall.Floor != way.Floor || wall.Exterior || wall.Railing || wall.Shaped || wall.RoomA != hall && wall.RoomB != hall || plan.OpeningsOf(i).Count > 0) continue;
                var dir = new Vector3(wall.Dir.x, 0f, wall.Dir.y);
                var facing = new Vector3(-dir.z, 0f, dir.x);
                float end = LevelMetrics.WallThickness + PlateHalfWidth;
                for (float t = end; t <= wall.Length - end; t += 0.25f)
                {
                    var p = wall.At(t);
                    // (the wall's side in the stairwell)
                    if (!InRoom(plan, hall, way.Floor, p.x + facing.x * 0.3f, p.y + facing.z * 0.3f)) facing = -facing;
                    if (!InRoom(plan, hall, way.Floor, p.x + facing.x * 0.3f, p.y + facing.z * 0.3f)) continue;
                    var mid = new Vector3(p.x, LevelLayout.FloorY(way.Floor) + PlateY, p.y) + facing * (LevelMetrics.WallThickness / 2f + 0.006f);
                    float far = new Vector2(mid.x - way.Position.x, mid.z - way.Position.z).sqrMagnitude;
                    if (far >= nearest) continue;
                    var foot = PlateFoot(mid, facing, dir);
                    if (OnFlights(l, way.Floor, foot) || Hidden(l, way.Floor, foot)) continue;
                    nearest = far;
                    best = new WayPlate { Floor = way.Floor, Position = mid, Facing = facing, Number = way.Floor - plan.Ground + 1 };
                }
            }
            if (best is not { } plate) return false;
            w.Plates.Add(plate);
            return true;
        }

        static bool InRoom(HousePlan plan, int room, int floor, float x, float z)
        {
            var c = HousePlan.CellOf(new Vector2(x, z));
            return plan.InRange(floor, c.x, c.y) && plan.KindAt(floor, c.x, c.y) == CellKind.Room && plan.IdAt(floor, c.x, c.y) == room;
        }

        /// <summary>What a plate takes: its width along the wall, a hand's depth out from it on its own side.</summary>
        static Rect PlateFoot(Vector3 mid, Vector3 facing, Vector3 dir)
        {
            var centre = mid + facing * 0.08f;
            float halfX = Mathf.Abs(dir.x) * (PlateHalfWidth + 0.1f) + Mathf.Abs(dir.z) * 0.1f;
            float halfZ = Mathf.Abs(dir.z) * (PlateHalfWidth + 0.1f) + Mathf.Abs(dir.x) * 0.1f;
            return new Rect(centre.x - halfX, centre.z - halfZ, 2f * halfX, 2f * halfZ);
        }

        /// <summary>A flight of stairs, up from this floor or down from it, runs there.</summary>
        static bool OnFlights(LevelLayout l, int floor, Rect foot)
        {
            foreach (var st in l.Stairs)
                if ((st.Floor == floor || st.Floor + 1 == floor) && StairHoles.StairArea(st, 0.05f).Overlaps(foot)) return true;
            return false;
        }

        /// <summary>Something tall stands there, or hangs there already.</summary>
        static bool Hidden(LevelLayout l, int floor, Rect foot)
        {
            foreach (var p in l.Props)
                if ((PropFootprints.Tall.Contains(p.Kind) || PropFootprints.OnWall.Contains(p.Kind)) && LevelLayout.FloorOf(p.Position.y + 0.1f) == floor
                    && PropFootprints.FootAt(p.Kind, p.Position, p.RotationY).Overlaps(foot)) return true;
            return false;
        }
    }
}
