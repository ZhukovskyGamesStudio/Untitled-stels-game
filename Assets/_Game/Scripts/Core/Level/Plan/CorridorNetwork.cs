using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;
using static Stealth.Level.BlockPlanner;

namespace Stealth.Level
{
    /// <summary>
    /// The corridors as a network on the grid points between metre cells: grown from the lobby to every block along
    /// their edges, then a few loops; carved into plan cells at the end.
    /// </summary>
    internal sealed class CorridorNetwork
    {
        readonly BlockPlan m_B;
        readonly System.Random m_Rng;
        readonly int m_W, m_D;
        readonly int[,] m_Depth;                 // [x, z] grid point: metres to the facade, up to 5 (−1: not a point)
        readonly HashSet<Vector2Int> m_Net = new();
        readonly HashSet<(Vector2Int, Vector2Int)> m_Edges = new();
        readonly int[] m_Size, m_Touch;
        readonly HashSet<(Vector2Int, Vector2Int)> m_MainEdges = new(); // steps that are the main way whatever the rest (a gallery)
        readonly bool[,] m_At;      // [x, z] grid point is on the network (m_Net, for the search)
        readonly bool[,,] m_Has;    // [x, z, 0 / 1] the step from the point towards +x / +z is a corridor (m_Edges, for the search)
        Vector2Int m_Start;
        bool m_Hub;
        /// <summary>What a turn costs and how long a straight may run before every step of it costs more (metres).</summary>
        public float Turn = 1.6f;
        public int Straight = 15;
        static readonly Vector2Int[] Steps = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

        public CorridorNetwork(BlockPlan b, System.Random rng)
        {
            m_B = b;
            m_Rng = rng;
            m_W = b.W;
            m_D = b.D;
            int n = b.Reserved.Count;
            m_Size = new int[n];
            m_Touch = new int[n];
            m_At = new bool[m_W + 2, m_D + 2];
            m_Has = new bool[m_W + 2, m_D + 2, 2];
            for (int x = 0; x < m_W; x++)
                for (int z = 0; z < m_D; z++) if (b.Block[x, z] >= 0) m_Size[b.Block[x, z]]++;
            // metres from each cell to the outside (Chebyshev), then each grid point's least of its four cells
            var dist = Distances(b);
            m_Depth = new int[m_W + 1, m_D + 1];
            for (int x = 0; x <= m_W; x++)
                for (int z = 0; z <= m_D; z++)
                {
                    m_Depth[x, z] = -1;
                    if (!InCell(x - 1, z - 1) || !InCell(x, z - 1) || !InCell(x - 1, z) || !InCell(x, z)) continue;
                    m_Depth[x, z] = Mathf.Min(5, Mathf.Min(Mathf.Min(dist[x - 1, z - 1], dist[x, z - 1]), Mathf.Min(dist[x - 1, z], dist[x, z])));
                }
            // the start: the lobby's edge point deepest in the building
            int bestDepth = -1;
            for (int x = 0; x <= m_W; x++)
                for (int z = 0; z <= m_D; z++)
                {
                    var p = new Vector2Int(x, z);
                    if (!Point(p) || m_Depth[x, z] <= bestDepth) continue;
                    bool byLobby = false;
                    foreach (var s in Steps)
                    {
                        var q2 = p + s;
                        if (!Point(q2)) continue;
                        var (i, j) = Sides(p, q2);
                        if (i != j && (i == m_B.LobbyBlock || j == m_B.LobbyBlock)) byLobby = true;
                    }
                    if (!byLobby) continue;
                    bestDepth = m_Depth[x, z];
                    m_Start = p;
                }
        }

        /// <summary>
        /// Hub and spokes: the corridors start in the middle of the building — the point deep inside it nearest its
        /// centre, no lobby or stair hall beside it — where a hall is carved.
        /// </summary>
        public void Hub()
        {
            var mean = Vector2.zero;
            int n = 0;
            for (int x = 0; x < m_W; x++)
                for (int z = 0; z < m_D; z++) if (m_B.In[x, z]) { mean += new Vector2(x + 0.5f, z + 0.5f); n++; }
            mean /= Mathf.Max(1, n);
            float best = float.MaxValue;
            for (int x = 1; x < m_W; x++)
                for (int z = 1; z < m_D; z++)
                {
                    var p = new Vector2Int(x, z);
                    if (!Point(p)) continue;
                    bool reserved = false;
                    for (int dx = -1; dx <= 0; dx++)
                        for (int dz = -1; dz <= 0; dz++) { int b = m_B.Block[x + dx, z + dz]; reserved |= b >= 0 && m_B.Reserved[b]; }
                    if (reserved) continue;
                    float score = (new Vector2(x, z) - mean).magnitude - 4f * m_Depth[x, z];
                    if (score < best) { best = score; m_Start = p; m_Hub = true; }
                }
        }

        /// <summary>A ring: every step along the outline of these cells (between a cell of them and a cell that is not).</summary>
        public void Ring(bool[,] k)
        {
            if (k == null) return;
            for (int x = 0; x <= m_W; x++)
                for (int z = 0; z <= m_D; z++)
                    for (int e = 0; e < 2; e++)
                    {
                        var a = new Vector2Int(x, z);
                        var b = a + Steps[e];
                        if (!Point(a) || !Point(b)) continue;
                        bool one = e == 0 ? k[x, z - 1] : k[x - 1, z], other = k[x, z];
                        if (one == other || Cost(a, b) < 0f) continue;
                        Add(new List<Vector2Int> { a, b });
                    }
        }

        /// <summary>A straight corridor from grid point to grid point, wherever a step of it may run (the main way, if so).</summary>
        public void Line(Vector2Int a, Vector2Int b, bool main)
        {
            var d = new Vector2Int(System.Math.Sign(b.x - a.x), System.Math.Sign(b.y - a.y));
            if (d == Vector2Int.zero) return;
            for (var p = a; p != b; p += d)
            {
                var q = p + d;
                if (!Point(p) || !Point(q) || Cost(p, q) < 0f) continue;
                Add(new List<Vector2Int> { p, q });
                if (main) m_MainEdges.Add(Key(p, q));
            }
        }

        /// <summary>An aisle between every two blocks (not the lobby's and the stair halls' sides), <paramref name="depth"/> m and more from the facade.</summary>
        public void AllEdges(int depth)
        {
            for (int x = 0; x <= m_W; x++)
                for (int z = 0; z <= m_D; z++)
                    for (int e = 0; e < 2; e++)
                    {
                        var a = new Vector2Int(x, z);
                        var b = a + Steps[e];
                        if (!Point(a) || !Point(b) || m_Depth[a.x, a.y] < depth || m_Depth[b.x, b.y] < depth) continue;
                        var (i, j) = Sides(a, b);
                        if (i < 0 || j < 0 || i == j || m_B.Reserved[i] || m_B.Reserved[j]) continue;
                        Add(new List<Vector2Int> { a, b });
                    }
        }

        /// <summary>One network: every part of it not joined to the start gets the cheapest way to what is.</summary>
        public void Join()
        {
            m_Net.Add(m_Start);
            m_At[m_Start.x, m_Start.y] = true;
            for (int guard = 0; guard < 80; guard++)
            {
                var seen = Along(m_Start);
                if (seen.Count >= m_Net.Count) return;
                var (cost, from) = Paths(seen.Keys, float.MaxValue, false);
                int pick = -1;
                float best = float.MaxValue;
                for (int k = 0; k < cost.Length; k++)
                {
                    if (cost[k] >= best || k % 5 == 4 || from[k] < 0) continue;
                    int cell = k / 5;
                    var a = new Vector2Int(cell % (m_W + 1), cell / (m_W + 1));
                    if (!At(a) || seen.ContainsKey(a)) continue;
                    best = cost[k];
                    pick = k;
                }
                if (pick < 0) return;
                Add(Back(from, pick));
            }
        }

        bool InCell(int x, int z) => x >= 0 && z >= 0 && x < m_W && z < m_D && m_B.In[x, z];
        bool Point(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x <= m_W && p.y <= m_D && m_Depth[p.x, p.y] >= 0;

        /// <summary>The two blocks either side of the step from <paramref name="a"/> (−1: none, not a step).</summary>
        (int, int) Sides(Vector2Int a, Vector2Int b)
        {
            if (a.y == b.y) { int x = Mathf.Min(a.x, b.x); return (m_B.Block[x, a.y - 1], m_B.Block[x, a.y]); }
            int z = Mathf.Min(a.y, b.y);
            return (m_B.Block[a.x - 1, z], m_B.Block[a.x, z]);
        }

        static (Vector2Int, Vector2Int) Key(Vector2Int a, Vector2Int b) => a.x < b.x || a.x == b.x && a.y < b.y ? (a, b) : (b, a);

        bool At(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x <= m_W && p.y <= m_D && m_At[p.x, p.y];

        /// <summary>The step between two neighbouring grid points is a corridor.</summary>
        bool Edge(Vector2Int a, Vector2Int b) => a.y == b.y ? m_Has[Mathf.Min(a.x, b.x), a.y, 0] : m_Has[a.x, Mathf.Min(a.y, b.y), 1];

        void Mark(Vector2Int a, Vector2Int b, bool on)
        {
            if (a.y == b.y) m_Has[Mathf.Min(a.x, b.x), a.y, 0] = on; else m_Has[a.x, Mathf.Min(a.y, b.y), 1] = on;
        }

        /// <summary>A step of corridor taken out again (a point no step is left at leaves the network).</summary>
        void Remove(Vector2Int a, Vector2Int b)
        {
            if (!m_Edges.Remove(Key(a, b))) return;
            Mark(a, b, false);
            m_MainEdges.Remove(Key(a, b));
            var (i, j) = Sides(a, b);
            if (i >= 0) m_Touch[i]--;
            if (j >= 0 && j != i) m_Touch[j]--;
            foreach (var p in new[] { a, b })
            {
                bool any = false;
                foreach (var s in Steps) { var q = p + s; any |= q.x >= 0 && q.y >= 0 && q.x <= m_W && q.y <= m_D && Edge(p, q); }
                if (!any && p != m_Start) { m_Net.Remove(p); m_At[p.x, p.y] = false; }
            }
        }

        /// <summary>
        /// No aisle straight for more than <paramref name="run"/> m: of a longer one the stretch between two crossings
        /// nearest its middle is taken out (the halls either side of it stand wall to wall there).
        /// </summary>
        public void BreakStraights(int run)
        {
            for (int pass = 0; pass < 60; pass++)
            {
                bool cut = false;
                for (int dir = 0; dir < 2 && !cut; dir++) // along x, along z
                    for (int line = 0; line <= (dir == 0 ? m_D : m_W) && !cut; line++)
                    {
                        int start = -1, n = dir == 0 ? m_W : m_D;
                        Vector2Int P(int u) => dir == 0 ? new Vector2Int(u, line) : new Vector2Int(line, u);
                        for (int u = 0; u <= n && !cut; u++)
                        {
                            if (u < n && Edge(P(u), P(u + 1))) { if (start < 0) start = u; continue; }
                            if (start >= 0 && u - start > run)
                            {
                                // crossings along it: the points an aisle leaves it sideways
                                var side = Steps[1 - dir];
                                bool Crossing(int k) => At(P(k) + side) && Edge(P(k), P(k) + side) || At(P(k) - side) && Edge(P(k) - side, P(k));
                                int mid = (start + u) / 2, a = mid, b = mid + 1;
                                while (a > start && !Crossing(a)) a--;
                                while (b < u && !Crossing(b)) b++;
                                if ((a > start || b < u) && b - a <= 20)
                                {
                                    for (int k = a; k < b; k++) Remove(P(k), P(k + 1));
                                    cut = true;
                                }
                            }
                            start = -1;
                        }
                    }
                if (!cut) return;
            }
        }

        float Cost(Vector2Int a, Vector2Int b)
        {
            var (i, j) = Sides(a, b);
            if (i < 0 || j < 0) return -1f;
            if (i == j && m_B.Reserved[i]) return -1f; // never through the lobby or a stair hall
            float k = i != j ? 1f : 3.5f;
            int m = Mathf.Min(m_Depth[a.x, a.y], m_Depth[b.x, b.y]);
            if (m < 4) k += (4 - m) * 1.1f;
            return k;
        }

        int Index(Vector2Int p, int dir) => (p.y * (m_W + 1) + p.x) * 5 + dir;

        /// <summary>
        /// Cheapest ways from <paramref name="src"/> (Dijkstra over point and heading): along the network almost free,
        /// along a block edge 1, through a block more, near the facade much more, a turn <see cref="Turn"/>, a straight
        /// past <see cref="Straight"/> m 2.5 a step more.
        /// </summary>
        (float[] cost, int[] from) Paths(IEnumerable<Vector2Int> src, float limit, bool fresh, ICollection<Vector2Int> avoid = null)
        {
            int n = (m_W + 1) * (m_D + 1) * 5;
            var cost = new float[n];
            var from = new int[n];
            var run = new int[n];
            for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; from[i] = -1; }
            var heap = new MinHeap();
            var start = new HashSet<Vector2Int>(src);
            foreach (var p in start) { int k = Index(p, 4); cost[k] = 0f; heap.Push(0f, k); }
            var done = new bool[n];
            while (heap.Count > 0)
            {
                var (c, k) = heap.Pop();
                if (done[k]) continue;
                done[k] = true;
                if (c > limit) break;
                int cell = k / 5, dir = k % 5;
                var a = new Vector2Int(cell % (m_W + 1), cell / (m_W + 1));
                if (avoid != null && avoid.Contains(a) && !start.Contains(a)) continue;
                for (int e = 0; e < 4; e++)
                {
                    if (dir < 4 && e == (dir + 2) % 4) continue;
                    var b = a + Steps[e];
                    if (!Point(b)) continue;
                    bool inNet = Edge(a, b);
                    if (fresh && inNet) continue;
                    float step = inNet ? 0.3f : Cost(a, b);
                    if (step < 0f) continue;
                    if (!inNet && Beside(a, b)) step += 3f;
                    int nr = dir == e ? run[k] + 1 : 1;
                    float nc = c + step + (dir < 4 && dir != e ? Turn : 0f) + (nr > Straight ? 2.5f : 0f);
                    int nk = Index(b, e);
                    if (nc >= cost[nk]) continue;
                    cost[nk] = nc;
                    from[nk] = k;
                    run[nk] = nr;
                    heap.Push(nc, nk);
                }
            }
            return (cost, from);
        }

        /// <summary>A new step running alongside the network 1–2 m off it (a corridor beside a corridor: one wide blob).</summary>
        bool Beside(Vector2Int a, Vector2Int b)
        {
            var d = b - a;
            var side = new Vector2Int(d.y, d.x);
            for (int k = 1; k <= 2; k++)
                if (At(b + side * k) && At(a + side * k) || At(b - side * k) && At(a - side * k)) return true;
            return false;
        }

        List<Vector2Int> Back(int[] from, int k)
        {
            var p = new List<Vector2Int>();
            for (; k >= 0; k = from[k]) { int cell = k / 5; p.Add(new Vector2Int(cell % (m_W + 1), cell / (m_W + 1))); }
            p.Reverse();
            return p;
        }

        void Add(List<Vector2Int> path)
        {
            for (int i = 0; i + 1 < path.Count; i++)
            {
                var key = Key(path[i], path[i + 1]);
                m_Net.Add(path[i]);
                m_Net.Add(path[i + 1]);
                m_At[path[i].x, path[i].y] = m_At[path[i + 1].x, path[i + 1].y] = true;
                if (!m_Edges.Add(key)) continue;
                Mark(path[i], path[i + 1], true);
                var (a, b) = Sides(path[i], path[i + 1]);
                m_Touch[a]++;
                if (b != a) m_Touch[b]++;
            }
        }

        /// <summary>From the start (the lobby's inner side), the cheapest way to the next block not met yet, until every block is met along 3 m.</summary>
        public void Grow(PlanContext c, bool reservedOnly = false)
        {
            m_Net.Add(m_Start);
            m_At[m_Start.x, m_Start.y] = true;
            for (int guard = 0; guard < 400; guard++)
            {
                // (the lobby and the stair halls only: the halls of a shed open into each other)
                bool Wanted(int i) => m_Touch[i] < 3 && (m_Size[i] >= 30 && !reservedOnly || m_B.Reserved[i] && m_Size[i] > 0);
                bool any = false;
                for (int i = 0; i < m_Size.Length && !any; i++) any = Wanted(i);
                if (!any) break;
                var (cost, from) = Paths(m_Net, float.MaxValue, false);
                int pick = -1;
                float best = float.MaxValue;
                for (int k = 0; k < cost.Length; k++)
                {
                    if (cost[k] == float.MaxValue || k % 5 == 4 || from[k] < 0) continue;
                    int cell = k / 5;
                    var a = new Vector2Int(cell % (m_W + 1), cell / (m_W + 1));
                    var prev = a - Steps[k % 5];
                    if (Edge(prev, a)) continue;
                    var (i, j) = Sides(prev, a);
                    float gain = (Wanted(i) ? m_Size[i] + (m_B.Reserved[i] ? 400 : 0) : 0) + (j != i && Wanted(j) ? m_Size[j] + (m_B.Reserved[j] ? 400 : 0) : 0);
                    if (gain <= 0f || m_Depth[a.x, a.y] < 3 && !(m_B.Reserved[i] || m_B.Reserved[j])) continue;
                    float score = (cost[k] + 3f) / Mathf.Sqrt(gain) * m_Rng.Range(0.8f, 1.25f);
                    if (score < best) { best = score; pick = k; }
                }
                if (pick < 0) { m_B.Unreached++; break; }
                Add(Back(from, pick));
                // on a little: the block is met along at least 3 m
                int pc = pick / 5, dir = pick % 5;
                var at = new Vector2Int(pc % (m_W + 1), pc / (m_W + 1));
                for (int s = 0; s < 2; s++)
                {
                    var next = at + Steps[dir];
                    if (!Point(next) || m_Depth[next.x, next.y] < 4 || Cost(at, next) < 0f) break;
                    Add(new List<Vector2Int> { at, next });
                    at = next;
                }
            }
        }

        Dictionary<Vector2Int, int> Along(Vector2Int a)
        {
            var links = new Dictionary<Vector2Int, List<Vector2Int>>();
            foreach (var (p, q) in m_Edges)
            {
                if (!links.TryGetValue(p, out var lp)) links[p] = lp = new List<Vector2Int>();
                if (!links.TryGetValue(q, out var lq)) links[q] = lq = new List<Vector2Int>();
                lp.Add(q);
                lq.Add(p);
            }
            var d = new Dictionary<Vector2Int, int> { [a] = 0 };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(a);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                if (!links.TryGetValue(p, out var next)) continue;
                foreach (var q in next) if (!d.ContainsKey(q)) { d[q] = d[p] + 1; queue.Enqueue(q); }
            }
            return d;
        }

        /// <summary>Shortcuts between points far apart along the network and close across it: loops (dead ends first).</summary>
        public void Loops(int count)
        {
            for (int n = 0; n < count; n++)
            {
                var degree = new Dictionary<Vector2Int, int>();
                foreach (var (p, q) in m_Edges)
                {
                    degree[p] = degree.TryGetValue(p, out var dp) ? dp + 1 : 1;
                    degree[q] = degree.TryGetValue(q, out var dq) ? dq + 1 : 1;
                }
                var ends = new List<Vector2Int>();
                var rest = new List<Vector2Int>();
                foreach (var p in m_Net) (degree.TryGetValue(p, out var d) && d == 1 ? ends : rest).Add(p);
                ends.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
                rest.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
                Shuffle(ends);
                Shuffle(rest);
                ends.AddRange(rest);
                float bestScore = 9f;
                List<Vector2Int> best = null;
                for (int t = 0; t < Mathf.Min(9, ends.Count); t++)
                {
                    var a = ends[t];
                    var along = Along(a);
                    var (cost, from) = Paths(new[] { a }, 62f, true, m_Net);
                    for (int k = 0; k < cost.Length; k++)
                    {
                        if (cost[k] == float.MaxValue || k % 5 == 4) continue;
                        int cell = k / 5;
                        var y = new Vector2Int(cell % (m_W + 1), cell / (m_W + 1));
                        if (!m_Net.Contains(y) || !along.TryGetValue(y, out int far) || far < 9) continue;
                        var path = Back(from, k);
                        float score = far - 1.1f * path.Count - 0.25f * cost[k];
                        if (score <= bestScore || !Apart(path)) continue;
                        bestScore = score;
                        best = path;
                    }
                }
                if (best == null) break;
                Add(best);
                m_B.Loops++;
            }
        }

        /// <summary>A shortcut's middle keeps 3 m from the network it does not join (no corridor right beside a corridor).</summary>
        bool Apart(List<Vector2Int> path)
        {
            for (int i = 3; i < path.Count - 3; i++)
                for (int dx = -2; dx <= 2; dx++)
                    for (int dz = -2; dz <= 2; dz++)
                        if (m_Net.Contains(path[i] + new Vector2Int(dx, dz)) && Mathf.Abs(dx) + Mathf.Abs(dz) <= 2) return false;
            return true;
        }

        void Shuffle(List<Vector2Int> l)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = m_Rng.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); }
        }

        /// <summary>The network into plan cells: 2.5 m corridors, 3 m along the main way, a hall at some crossings.</summary>
        public void Carve(PlanContext c)
        {
            int nx = c.Plan.NX, nz = c.Plan.NZ;
            m_B.Corridor = new bool[nx, nz];
            m_B.Main = new bool[nx, nz];
            var along = Along(m_Start);
            var far = m_Start;
            foreach (var kv in along) if (kv.Value > along[far]) far = kv.Key;
            // the main way: back from the farthest point along the network
            var main = new HashSet<Vector2Int> { far };
            var links = new Dictionary<Vector2Int, List<Vector2Int>>();
            foreach (var (p, q) in m_Edges)
            {
                if (!links.TryGetValue(p, out var lp)) links[p] = lp = new List<Vector2Int>();
                if (!links.TryGetValue(q, out var lq)) links[q] = lq = new List<Vector2Int>();
                lp.Add(q);
                lq.Add(p);
            }
            for (var p = far; p != m_Start && along.ContainsKey(p);)
            {
                var next = p;
                foreach (var q in links[p]) if (along.TryGetValue(q, out var d) && d < along[next]) next = q;
                if (next == p) break;
                p = next;
                main.Add(p);
            }
            if (m_MainEdges.Count > 0) main.Clear(); // (the plan has its main way: a gallery)
            void Mark(int x0, int z0, int size, bool isMain)
            {
                for (int x = x0; x < x0 + size; x++)
                    for (int z = z0; z < z0 + size; z++)
                    {
                        if (x < 0 || z < 0 || x >= nx || z >= nz || !c.Footprint[x, z]) continue;
                        int b = m_B.Block[x / M, z / M];
                        if (b >= 0 && m_B.Reserved[b]) continue;
                        m_B.Corridor[x, z] = true;
                        if (isMain) m_B.Main[x, z] = true;
                    }
            }
            foreach (var (p, q) in m_Edges)
            {
                bool isMain = main.Contains(p) && main.Contains(q) || m_MainEdges.Contains(Key(p, q));
                int size = isMain ? MainCells : LaneCells;
                // (a hospital: an edge along the lobby has its band wholly on the free side — the cells it lost to the lobby left
                // a strip too thin to stay a corridor, and the lobby lost its way onto the main corridor; along the other reserved
                // blocks the shift cost too many plans, its band squeezing the rooms behind it)
                var shift = Vector2Int.zero;
                if (m_B.Spine != null && m_B.Lobby)
                {
                    var (lo, hi) = Sides(p, q);
                    bool loTaken = lo >= 0 && lo == m_B.LobbyBlock, hiTaken = hi >= 0 && hi == m_B.LobbyBlock; // (no lobby: −1)
                    int by = loTaken && !hiTaken ? M : hiTaken && !loTaken ? -(size - M) : 0;
                    shift = p.y == q.y ? new Vector2Int(0, by) : new Vector2Int(by, 0);
                }
                // a 2 / 3 m square at every point of the edge (two points a metre apart: the squares join into a band)
                foreach (var pt in new[] { p, q }) Mark(pt.x * M - 2 + shift.x, pt.y * M - 2 + shift.y, size, isMain);
            }
            // a hall at some crossings: waiting areas, the nurse station's lobby, a lift lobby
            float hallChance = m_B.Scheme switch { BlockScheme.Streets => 0.15f, BlockScheme.Hub => 0.08f, BlockScheme.Racetrack => 0.06f, BlockScheme.Axis => 0.25f, _ => 0f };
            if (m_Hub && m_Depth[m_Start.x, m_Start.y] >= 4) { Mark2(m_Start.x * M - 7, m_Start.y * M - 7, 14, 14); m_B.Halls++; } // the hub
            var pts = new List<Vector2Int>(m_Net);
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            foreach (var p in pts)
            {
                if (!links.TryGetValue(p, out var l) || l.Count < 3 || m_Rng.NextDouble() >= hallChance) continue;
                int w = m_Rng.Next(5, 8), d = m_Rng.Next(5, 8);
                if (!Point(p) || m_Depth[p.x, p.y] < 4) continue;
                Mark2(p.x * M - w * M / 2, p.y * M - d * M / 2, w * M, d * M);
                m_B.Halls++;
            }
            void Mark2(int x0, int z0, int w, int d)
            {
                for (int x = x0; x < x0 + w; x++)
                    for (int z = z0; z < z0 + d; z++)
                    {
                        if (x < 0 || z < 0 || x >= nx || z >= nz || !c.Footprint[x, z]) continue;
                        int b = m_B.Block[x / M, z / M];
                        if (b >= 0 && m_B.Reserved[b]) continue;
                        m_B.Corridor[x, z] = true;
                    }
            }
        }
    }
}
