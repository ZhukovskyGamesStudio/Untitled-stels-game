using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's spine (Docs/HospitalWayfinding.md, A2): its one main corridor, drawn once per house and laid on every
    /// floor, so what a player learns on one floor holds on the next. It runs from the lobby to every stair hall, every lift
    /// landing and down every wing of the mass, along the middle of the wings (rooms of a ward's depth either side), in long
    /// straights with few turns. Each floor cuts its blocks on either side of it (<see cref="Cuts"/>) and grows its own side
    /// corridors from it. Drawn without a roll: the house's plan alone decides it.
    /// </summary>
    internal sealed class HospitalSpine
    {
        /// <summary>
        /// The spine's steps between metre grid points, in the order they were laid; <c>main</c>: the trunk down the wings (the
        /// 3 m main way), else a branch to a stair hall or a lift lobby (a lane).
        /// </summary>
        public readonly List<(Vector2Int a, Vector2Int b, bool main)> Edges = new();
        readonly HashSet<(Vector2Int, Vector2Int)> m_Keys = new();

        /// <summary>A turn costs as much as this many metres of straight (long straight runs, as a real hospital street).</summary>
        const float Turn = 8f;

        /// <summary>It keeps this many metres off the facade where the wing is wide enough (the rooms either side of it).</summary>
        const int Off = 8;

        /// <summary>What each metre nearer the facade than <see cref="Off"/> costs per step.</summary>
        const float Facade = 1.5f;

        static readonly Vector2Int[] Steps = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

        /// <summary>The spine of a hospital's plan (its lobby, stair halls and lift cores reserved), or null where there is none to draw.</summary>
        internal static HospitalSpine Plan(PlanContext c)
        {
            int W = c.Plan.NX / M, D = c.Plan.NZ / M;
            var shape = new BlockPlan { W = W, D = D };
            shape.In = new bool[W, D];
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++)
                    shape.In[x, z] = c.Footprint[x * M, z * M] && c.Footprint[x * M + 1, z * M] && c.Footprint[x * M, z * M + 1] && c.Footprint[x * M + 1, z * M + 1];
            // (the lift shafts are no floor on any floor, as BlockPlanner.PlanFloor has them: no corridor step along their walls is dropped)
            foreach (var core in c.LiftCores)
                foreach (var p in core.Shafts.allPositionsWithin) shape.In[p.x / M, p.y / M] = false;
            // what no floor's corridor crosses: the lobby, every floor's stair halls, the lift lobbies and shafts
            var blocked = new bool[W, D];
            void Block(RectInt cells)
            {
                for (int x = cells.xMin / M; x < Mathf.CeilToInt(cells.xMax / (float)M); x++)
                    for (int z = cells.yMin / M; z < Mathf.CeilToInt(cells.yMax / (float)M); z++)
                        if (x >= 0 && z >= 0 && x < W && z < D) blocked[x, z] = true;
            }
            Block(c.Lobby);
            foreach (var h in c.Halls) Block(h.hall);
            foreach (var core in c.LiftCores) Block(core.All);
            var dist = BlockPlanner.Distances(shape);
            bool InCell(int x, int z) => x >= 0 && z >= 0 && x < W && z < D && shape.In[x, z];
            int Depth(Vector2Int p)
            {
                if (p.x < 1 || p.y < 1 || p.x >= W || p.y >= D) return -1;
                if (!InCell(p.x - 1, p.y - 1) || !InCell(p.x, p.y - 1) || !InCell(p.x - 1, p.y) || !InCell(p.x, p.y)) return -1;
                return Mathf.Min(Mathf.Min(dist[p.x - 1, p.y - 1], dist[p.x, p.y - 1]), Mathf.Min(dist[p.x - 1, p.y], dist[p.x, p.y]));
            }
            // a step runs between two cells; never through a reserved rectangle (beside one is fine)
            float Cost(Vector2Int a, Vector2Int b)
            {
                int da = Depth(a), db = Depth(b);
                if (da < 0 || db < 0) return -1f;
                var (i, j) = Sides(a, b);
                if (blocked[i.x, i.y] && blocked[j.x, j.y]) return -1f;
                return 1f + Mathf.Max(0, Off - Mathf.Min(da, db)) * Facade;
            }

            // the start: the lobby's edge point deepest in the building
            var start = new Vector2Int(-1, -1);
            int bestDepth = -1;
            for (int x = 0; x <= W; x++)
                for (int z = 0; z <= D; z++)
                {
                    var p = new Vector2Int(x, z);
                    int d = Depth(p);
                    if (d <= bestDepth || !ByRect(p, c.Lobby)) continue;
                    bool open = false;
                    foreach (var s in Steps) open |= Cost(p, p + s) >= 0f;
                    if (!open) continue;
                    bestDepth = d;
                    start = p;
                }
            if (start.x < 0) return null;

            // what it must reach: each stair hall (any point on its outline), each lift lobby's corridor, each wing's far end
            var goals = new List<HashSet<Vector2Int>>();
            var trunk = new HashSet<HashSet<Vector2Int>>(); // the wings' goals: the way to them is the main way
            var seenHalls = new HashSet<RectInt>();
            foreach (var h in c.Halls)
            {
                if (!seenHalls.Add(h.hall)) continue;
                var g = new HashSet<Vector2Int>();
                var r = Metres(h.hall);
                for (int x = r.xMin; x <= r.xMax; x++)
                    for (int z = r.yMin; z <= r.yMax; z++)
                        if ((x == r.xMin || x == r.xMax || z == r.yMin || z == r.yMax) && Depth(new Vector2Int(x, z)) >= 0) g.Add(new Vector2Int(x, z));
                if (g.Count > 0) goals.Add(g);
            }
            foreach (var core in c.LiftCores)
            {
                var (from, to) = core.Before;
                var g = new HashSet<Vector2Int>();
                var d = new Vector2Int(System.Math.Sign(to.x - from.x), System.Math.Sign(to.y - from.y));
                for (var p = from; ; p += d) { if (Depth(p) >= 0) g.Add(p); if (p == to || d == Vector2Int.zero) break; }
                if (g.Count > 0) goals.Add(g);
            }
            foreach (var wing in c.Wings)
            {
                // the deepest points of the wing (up to Off), the one farthest from the lobby
                var r = Metres(wing);
                int deepest = -1;
                for (int x = r.xMin; x <= r.xMax; x++)
                    for (int z = r.yMin; z <= r.yMax; z++) deepest = Mathf.Max(deepest, Mathf.Min(Off, Depth(new Vector2Int(x, z))));
                if (deepest < 3) continue;
                var far = new Vector2Int(-1, -1);
                float farthest = -1f;
                for (int x = r.xMin; x <= r.xMax; x++)
                    for (int z = r.yMin; z <= r.yMax; z++)
                    {
                        var p = new Vector2Int(x, z);
                        if (Mathf.Min(Off, Depth(p)) < deepest) continue;
                        bool free = false;
                        foreach (var s in Steps) free |= Cost(p, p + s) >= 0f;
                        float away = (p - start).sqrMagnitude;
                        if (free && away > farthest) { farthest = away; far = p; }
                    }
                if (far.x >= 0) { var g = new HashSet<Vector2Int> { far }; goals.Add(g); trunk.Add(g); }
            }

            // a tree from the start: the cheapest way to the nearest goal not reached yet, again and again
            var spine = new HospitalSpine();
            var tree = new HashSet<Vector2Int> { start };
            int n = (W + 1) * (D + 1) * 5;
            int Index(Vector2Int p, int dir) => (p.y * (W + 1) + p.x) * 5 + dir;
            Vector2Int PointOf(int k) { int cell = k / 5; return new Vector2Int(cell % (W + 1), cell / (W + 1)); }
            for (int guard = 0; guard < 64 && goals.Count > 0; guard++)
            {
                goals.RemoveAll(g => g.Overlaps(tree));
                if (goals.Count == 0) break;
                var cost = new float[n];
                var from = new int[n];
                for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; from[i] = -1; }
                var heap = new MinHeap();
                var sources = new List<Vector2Int>(tree);
                sources.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
                foreach (var p in sources) { int k = Index(p, 4); cost[k] = 0f; heap.Push(0f, k); }
                var done = new bool[n];
                while (heap.Count > 0)
                {
                    var (cc, k) = heap.Pop();
                    if (done[k]) continue;
                    done[k] = true;
                    var a = PointOf(k);
                    int dir = k % 5;
                    for (int e = 0; e < 4; e++)
                    {
                        if (dir < 4 && e == (dir + 2) % 4) continue;
                        var b = a + Steps[e];
                        float step = spine.Has(a, b) ? 0.2f : Cost(a, b);
                        if (step < 0f) continue;
                        float nc = cc + step + (dir < 4 && dir != e ? Turn : 0f);
                        int nk = Index(b, e);
                        if (nc >= cost[nk]) continue;
                        cost[nk] = nc;
                        from[nk] = k;
                        heap.Push(nc, nk);
                    }
                }
                // the goal nearest the tree, at its cheapest point
                int pickGoal = -1, pickEnd = -1;
                float best = float.MaxValue;
                for (int g = 0; g < goals.Count; g++)
                    foreach (var p in goals[g])
                        for (int dir = 0; dir < 5; dir++)
                        {
                            int k = Index(p, dir);
                            if (cost[k] < best) { best = cost[k]; pickGoal = g; pickEnd = k; }
                        }
                if (pickGoal < 0) break; // (the rest cannot be reached)
                bool main = trunk.Contains(goals[pickGoal]);
                for (int k = pickEnd; from[k] >= 0; k = from[k])
                {
                    var a = PointOf(from[k]);
                    var b = PointOf(k);
                    spine.Add(a, b, main);
                    tree.Add(a);
                    tree.Add(b);
                }
                goals.RemoveAt(pickGoal);
            }
            return spine.Edges.Count > 0 ? spine : null;

            // the two cells either side of a step
            (Vector2Int, Vector2Int) Sides(Vector2Int a, Vector2Int b)
            {
                if (a.y == b.y) { int x = Mathf.Min(a.x, b.x); return (new Vector2Int(x, a.y - 1), new Vector2Int(x, a.y)); }
                int z = Mathf.Min(a.y, b.y);
                return (new Vector2Int(a.x - 1, z), new Vector2Int(a.x, z));
            }
        }

        /// <summary>A grid point on a rectangle's outline (plan cells): beside the lobby.</summary>
        static bool ByRect(Vector2Int p, RectInt cells)
        {
            var r = Metres(cells);
            return p.x >= r.xMin && p.x <= r.xMax && p.y >= r.yMin && p.y <= r.yMax && (p.x == r.xMin || p.x == r.xMax || p.y == r.yMin || p.y == r.yMax);
        }

        /// <summary>A rectangle of plan cells as metre grid points (its corners).</summary>
        static RectInt Metres(RectInt cells)
        {
            int x0 = cells.xMin / M, z0 = cells.yMin / M;
            return new RectInt(x0, z0, Mathf.CeilToInt(cells.xMax / (float)M) - x0, Mathf.CeilToInt(cells.yMax / (float)M) - z0);
        }

        static (Vector2Int, Vector2Int) Key(Vector2Int a, Vector2Int b) => a.x < b.x || a.x == b.x && a.y < b.y ? (a, b) : (b, a);

        void Add(Vector2Int a, Vector2Int b, bool main)
        {
            if (m_Keys.Add(Key(a, b))) Edges.Add((a, b, main));
        }

        /// <summary>The step between two neighbouring grid points is the spine.</summary>
        public bool Has(Vector2Int a, Vector2Int b) => m_Keys.Contains(Key(a, b));

        /// <summary>
        /// The grid line inside a rectangle of metre cells the spine runs along the most, to cut it there (no block lies across
        /// the spine): <c>alongZ</c> a line x = <c>at</c>, else z = <c>at</c>; <c>at</c> −1: the spine does not run inside it.
        /// </summary>
        public (int at, bool alongZ) Inside(RectInt q)
        {
            int best = 0, at = -1;
            bool alongZ = false;
            for (int x = q.xMin + 1; x < q.xMax; x++)
            {
                int n = 0;
                for (int z = q.yMin; z < q.yMax; z++) if (Has(new Vector2Int(x, z), new Vector2Int(x, z + 1))) n++;
                if (n > best) { best = n; at = x; alongZ = true; }
            }
            for (int z = q.yMin + 1; z < q.yMax; z++)
            {
                int n = 0;
                for (int x = q.xMin; x < q.xMax; x++) if (Has(new Vector2Int(x, z), new Vector2Int(x + 1, z))) n++;
                if (n > best) { best = n; at = z; alongZ = false; }
            }
            return (at, alongZ);
        }

        /// <summary>The spine runs between these two neighbouring metre cells (no block lies across it).</summary>
        public bool Cuts(Vector2Int cell, Vector2Int next)
        {
            var d = next - cell;
            if (d.x != 0) { int x = Mathf.Max(cell.x, next.x); return Has(new Vector2Int(x, cell.y), new Vector2Int(x, cell.y + 1)); }
            int z = Mathf.Max(cell.y, next.y);
            return Has(new Vector2Int(cell.x, z), new Vector2Int(cell.x + 1, z));
        }
    }
}
