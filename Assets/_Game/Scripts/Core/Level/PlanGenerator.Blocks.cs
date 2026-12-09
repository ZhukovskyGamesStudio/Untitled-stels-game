using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// How an office of blocks is laid out: each kind of office house a plan of its own (<see cref="HouseKinds.Apply"/>;
    /// the schemes themselves — PlanGenerator.Blocks). Racetrack: the office. Court: the business centre. Grid: the data
    /// centre. Sheds: the warehouse. Axis: the headquarters. Append only (the value is in the level settings).
    /// </summary>
    public enum OfficeLayout : byte { Racetrack, Court, Grid, Sheds, Axis }

    /// <summary>
    /// Blocks first, corridors between them (Docs/LevelRefinementPlan.md, section 4; prototype Tools/Prototypes/layouts.py):
    /// the mass of a building is a set of wings that overlap, step and turn; it is cut into blocks of 8–15 m by a staggered
    /// partition; the corridors then grow from the entrance along the edges between blocks — the cheapest way to the next
    /// block nobody reaches yet, turns cheap, long straights and the facade dear — and a few shortcuts close loops. Every
    /// block then becomes one room, a row, two rows back to back, a cluster (a private hall with rooms off it), a pinwheel
    /// (rooms round a small hall) or open plan with pods. The partition and the corridors are the building's (they stack, as
    /// a structure does); what a block becomes is drawn per floor.
    /// </summary>
    public static partial class PlanGenerator
    {
        /// <summary>
        /// How a building of blocks is laid out. Every kind of house has a scheme of its own — its own masses, its own way
        /// of cutting blocks, its own corridors — so two kinds are never one plan with other numbers.
        /// Streets (the hospital): corridors that wander between the blocks, cross and loop; rows of rooms, departments.
        /// Hub (the abandoned station): a hall in the middle, a straight spoke down every arm, hardly a loop.
        /// Racetrack (the office): a ring corridor a room's depth from the facade, cellular rooms outside it, a core inside.
        /// Court (the business centre): an atrium through the floors, a gallery round it, suites between it and the facade.
        /// Grid (the data centre): halls as islands, an aisle on every side of each.
        /// Sheds (the warehouse): a strip of rooms along the front, one corridor behind it, big halls opening into each other.
        /// Axis (the headquarters): a gallery straight on from the lobby, a cross gallery behind it, the plan mirrored.
        /// (The repair shop and the apartment block have plans of their own: PlanGenerator.Garage, PlanGenerator.Apartments.)
        /// </summary>
        internal enum Scheme : byte { Streets, Hub, Racetrack, Court, Grid, Sheds, Axis }

        /// <summary>The building's blocks and corridors (metres for the blocks, plan cells for the corridors).</summary>
        internal sealed class BlockPlan
        {
            public int W, D;
            public bool Station;
            /// <summary>An office of any kind: open plans with pods, departments, rows of offices; its rooms' types by the kind's weights.</summary>
            public bool Office;
            /// <summary>How it is laid out: its kind of house's own scheme.</summary>
            public Scheme Scheme;
            /// <summary>Court: the atriums, metres (the building's: every floor keeps them whole, a gallery round each).</summary>
            public List<RectInt> Courts = new();
            public bool[,] Ring;        // [x, z] metre cell: the ring corridor runs round these (a racetrack's core, a court) a metre out
            public bool[,] Front;       // [x, z] metre cell of the front of house (Sheds: the strip by the lobby; Grid: by the lobby and the stairs)
            public bool HasLine, HasAxis;
            /// <summary>Grid points, stretch by stretch: the corridor behind the lobby (Sheds, Axis) and the gallery straight on from it (Axis).</summary>
            public readonly List<(Vector2Int a, Vector2Int b)> FrontLines = new(), AxisLines = new();
            public int AxisMid;
            public bool MirrorInX;      // the axis runs along z: the plan is mirrored in x
            /// <summary>The biggest block that stays one room, m² (a lab hall at the station, a store at the warehouse; a hospital's rooms are small).</summary>
            public int Hall = 75;
            /// <summary>What a block becomes, as weights (one room, back to back, a cluster, a pinwheel, open plan); null: the hospital's or the station's.</summary>
            public float[] Weights;
            /// <summary>The width of a room in a row, metres: one through the building, its rhythm (a double room is two).</summary>
            public int Module = 5;
            /// <summary>How often a row has a double room (the top floor of a hospital more: its theatres).</summary>
            public double Doubles = 0.12;
            public bool[,] In;          // [x, z] metre cell inside the building
            public int[,] Block;        // [x, z] metre cell -> block (−1 outside)
            public readonly List<bool> Reserved = new(); // the lobby's and the stair halls' blocks: never cut, never crossed
            public int LobbyBlock = -1;
            public bool[,] Corridor;    // [x, z] plan cell
            public bool[,] Main;        // [x, z] plan cell of the main way (3 m)
            public int Loops, Halls, Unreached;
            /// <summary>Each upper floor's own blocks and corridors (index = floor; [0] is this one): only the stair halls stack.</summary>
            public BlockPlan[] Floors;
            /// <summary>What an upper floor is mostly made of (<see cref="Character"/>): rows, clusters, or as it comes.</summary>
            public Character Kind;

            /// <summary>The plan of a floor.</summary>
            public BlockPlan On(int floor) => Floors != null && floor < Floors.Length && Floors[floor] != null ? Floors[floor] : this;
        }

        /// <summary>Corridors: the main way and the rest, plan cells (3 m and 2 m), on whole metres (no strip of half a metre is left beside one).</summary>
        internal const int MainCells = 6, LaneCells = 4;

        /// <summary>A floor's character: mostly rows of rooms along the corridors, mostly clusters (departments), or mixed.</summary>
        internal enum Character : byte { Mixed, Rows, Clusters }

        // ------------------------------------------------------------------ blocks and corridors (once a building)

        static void PlanBlocks(Ctx c)
        {
            var ground = c.Blocks;
            ground.Floors = new BlockPlan[c.Floors];
            ground.Floors[0] = ground;
            PlanFloor(c, ground, -1, c.Rng(0xB10C));
            // the floors above: the same stair core, their own blocks and corridors (a building's partitions are not its
            // structure: the same plan on every floor read as one floor four times)
            var characters = new List<Character> { Character.Rows, Character.Clusters, Character.Mixed };
            var pick = c.Rng(0xB10E);
            for (int f = 1; f < c.Floors; f++)
            {
                var up = new BlockPlan { Station = ground.Station, Office = ground.Office, Scheme = ground.Scheme, Courts = ground.Courts, Hall = ground.Hall, Weights = ground.Weights, Module = ground.Module, Doubles = ground.Doubles };
                if (characters.Count == 0) characters.AddRange(new[] { Character.Rows, Character.Clusters, Character.Mixed });
                int k = pick.Next(characters.Count);
                up.Kind = characters[k];
                characters.RemoveAt(k);
                PlanFloor(c, up, f, c.Rng(0xB10C, f));
                ground.Floors[f] = up;
                ground.Unreached += up.Unreached;
            }
        }

        /// <summary>
        /// One floor's blocks and corridors (<paramref name="floor"/> −1: the ground floor, from the lobby; above it from the
        /// stair hall it arrives in, the halls of that floor kept whole).
        /// </summary>
        static void PlanFloor(Ctx c, BlockPlan bp, int floor, System.Random rng)
        {
            int W = bp.W = c.Plan.NX / M, D = bp.D = c.Plan.NZ / M;
            bp.In = new bool[W, D];
            bp.Block = new int[W, D];
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++)
                {
                    bp.Block[x, z] = -1;
                    bp.In[x, z] = c.Footprint[x * M, z * M] && c.Footprint[x * M + 1, z * M] && c.Footprint[x * M, z * M + 1] && c.Footprint[x * M + 1, z * M + 1];
                }
            // the lobby and the stair halls: blocks of their own
            void Reserve(RectInt cells)
            {
                int id = bp.Reserved.Count;
                bp.Reserved.Add(true);
                for (int x = cells.xMin / M; x < Mathf.CeilToInt(cells.xMax / (float)M); x++)
                    for (int z = cells.yMin / M; z < Mathf.CeilToInt(cells.yMax / (float)M); z++)
                        if (x >= 0 && z >= 0 && x < W && z < D && bp.In[x, z] && bp.Block[x, z] < 0) bp.Block[x, z] = id;
            }
            if (floor < 0)
            {
                Reserve(c.Lobby);
                bp.LobbyBlock = 0;
                foreach (var h in c.Halls) Reserve(h.hall);
            }
            else
            {
                // the halls of this floor: the one from below first (the corridors start there)
                foreach (var h in c.Halls) if (h.floor + 1 == floor) { bp.LobbyBlock = bp.Reserved.Count; Reserve(h.hall); }
                foreach (var h in c.Halls) if (h.floor == floor) { if (bp.LobbyBlock < 0) bp.LobbyBlock = bp.Reserved.Count; Reserve(h.hall); }
            }
            // the scheme's own parts first: a racetrack's core, the courts, the front of house, the halves of a mirrored plan
            int lo = 8, hi = bp.Station ? 16 : 15;
            if (bp.Scheme >= Scheme.Racetrack) Lay(c, bp, rng, ref lo, ref hi);
            // the rest: the biggest rectangles, each cut on its own (so the cut lines do not run through)
            CutZone(bp, null, rng, lo, hi);
            MergeSlivers(bp);
            var net = new CorridorNetwork(bp, rng);
            switch (bp.Scheme)
            {
                case Scheme.Hub:
                    // from the middle outwards, straight down every arm; one shortcut at most
                    net.Hub();
                    net.Turn = 3f;
                    net.Straight = 26;
                    net.Grow(c);
                    net.Loops(1);
                    break;
                case Scheme.Racetrack:
                case Scheme.Court:
                    // the ring (round the core, round each court), a way from the lobby to it, then whatever it leaves out
                    net.Ring(bp.Ring);
                    net.Join();
                    net.Grow(c);
                    net.Loops(2);
                    break;
                case Scheme.Grid:
                    // an aisle between every two halls
                    net.AllEdges(3);
                    net.BreakStraights(StraightRun);
                    net.Join();
                    net.Grow(c);
                    break;
                case Scheme.Sheds:
                    // the one corridor behind the front of house (the halls behind it open into each other)
                    foreach (var (a, b) in bp.FrontLines) net.Line(a, b, true);
                    net.Join();
                    net.Grow(c, bp.HasLine);
                    break;
                case Scheme.Axis:
                    // the gallery on the axis and the one across it behind the lobby; the rest keeps straight
                    foreach (var (a, b) in bp.FrontLines) net.Line(a, b, false);
                    foreach (var (a, b) in bp.AxisLines) net.Line(a, b, true);
                    net.Turn = 3f;
                    net.Straight = 24;
                    net.Join();
                    net.Grow(c);
                    net.Loops(3);
                    break;
                default:
                    net.Grow(c);
                    net.Loops(4);
                    break;
            }
            net.Carve(c);
        }

        /// <summary>A racetrack's rooms on the facade are this deep, metres: then the ring corridor, then the core.</summary>
        const int BandDepth = 6;

        /// <summary>Blocks cut from what is free (of <paramref name="zone"/>, if given): the biggest rectangle first, each cut on its own.</summary>
        static void CutZone(BlockPlan bp, bool[,] zone, System.Random rng, int lo, int hi)
        {
            while (true)
            {
                var q = BiggestFree(bp, zone);
                if (q.width == 0) break;
                Cut(bp, q, rng, lo, hi);
            }
        }

        /// <summary>
        /// The scheme's own parts of a floor, before the rest is cut into blocks: a racetrack's core, the courts, the front of
        /// house and the corridor behind the lobby, the two halves of a mirrored plan; and how big its blocks are.
        /// </summary>
        static void Lay(Ctx c, BlockPlan bp, System.Random rng, ref int lo, ref int hi)
        {
            int W = bp.W, D = bp.D;
            switch (bp.Scheme)
            {
                case Scheme.Racetrack:
                {
                    var core = CoreOf(bp, BandDepth);
                    CutZone(bp, core, rng, 8, 15);
                    bp.Ring = Round(bp, core);
                    break;
                }
                case Scheme.Court:
                {
                    // a court is a block nothing cuts and no corridor crosses, on every floor
                    var courts = new bool[W, D];
                    foreach (var q in bp.Courts)
                    {
                        bool free = true;
                        for (int x = q.xMin; x < q.xMax && free; x++)
                            for (int z = q.yMin; z < q.yMax && free; z++)
                                free = x >= 0 && z >= 0 && x < W && z < D && bp.In[x, z] && bp.Block[x, z] < 0;
                        if (!free) continue;
                        int id = bp.Reserved.Count;
                        bp.Reserved.Add(true);
                        for (int x = q.xMin; x < q.xMax; x++)
                            for (int z = q.yMin; z < q.yMax; z++) { bp.Block[x, z] = id; courts[x, z] = true; }
                    }
                    bp.Ring = Round(bp, courts);
                    lo = 9;
                    break;
                }
                case Scheme.Grid:
                    lo = 11;
                    bp.Front = NearReserved(bp, 8);
                    break;
                case Scheme.Sheds:
                    FrontLine(c, bp);
                    if (bp.Front != null) CutZone(bp, bp.Front, rng, 8, 14);
                    lo = 13;
                    hi = 19;
                    break;
                case Scheme.Axis:
                    FrontLine(c, bp);
                    bp.Front = null; // (its front is rooms like the rest of it)
                    if (bp.HasAxis) Mirror(bp, rng, lo, hi);
                    break;
            }
        }

        /// <summary>Metres from each metre cell to the outside (Chebyshev: a cell on the facade 1; outside the building int.MaxValue).</summary>
        internal static int[,] Distances(BlockPlan b)
        {
            int W = b.W, D = b.D;
            bool InCell(int x, int z) => x >= 0 && z >= 0 && x < W && z < D && b.In[x, z];
            var dist = new int[W, D];
            var q = new Queue<Vector2Int>();
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++)
                {
                    dist[x, z] = int.MaxValue;
                    if (!b.In[x, z]) continue;
                    bool edge = false;
                    for (int dx = -1; dx <= 1 && !edge; dx++)
                        for (int dz = -1; dz <= 1 && !edge; dz++) edge = !InCell(x + dx, z + dz);
                    if (edge) { dist[x, z] = 1; q.Enqueue(new Vector2Int(x, z)); }
                }
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int x = p.x + dx, z = p.y + dz;
                        if (!InCell(x, z) || dist[x, z] <= dist[p.x, p.y] + 1) continue;
                        dist[x, z] = dist[p.x, p.y] + 1;
                        q.Enqueue(new Vector2Int(x, z));
                    }
            }
            return dist;
        }

        /// <summary>
        /// A racetrack's core: what lies <paramref name="band"/> + 3 m and more from the facade (the rooms, the corridor) and
        /// 3 m from the lobby and the stair halls (the corridor passes between), nowhere thinner than 4 m, no piece under 48 m².
        /// Wings too narrow for it have none: the corridors grow down them as they come.
        /// </summary>
        static bool[,] CoreOf(BlockPlan bp, int band)
        {
            int W = bp.W, D = bp.D;
            var dist = Distances(bp);
            var raw = new bool[W, D];
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++)
                {
                    // (the rooms on the facade 2 m deeper in every other square of StraightRun m: the ring steps in and out, no
                    // side of it one long straight)
                    int deep = band + 3 + ((x / StraightRun + z / StraightRun) % 2 == 0 ? 0 : 2);
                    if (!bp.In[x, z] || bp.Block[x, z] >= 0 || dist[x, z] < deep) continue;
                    bool near = false;
                    for (int dx = -2; dx <= 2 && !near; dx++)
                        for (int dz = -2; dz <= 2 && !near; dz++)
                        {
                            int px = x + dx, pz = z + dz;
                            near = px >= 0 && pz >= 0 && px < W && pz < D && bp.Block[px, pz] >= 0;
                        }
                    raw[x, z] = !near;
                }
            var core = new bool[W, D];
            for (int x = 0; x + 4 <= W; x++)
                for (int z = 0; z + 4 <= D; z++)
                {
                    bool all = true;
                    for (int i = 0; i < 4 && all; i++)
                        for (int j = 0; j < 4 && all; j++) all = raw[x + i, z + j];
                    if (!all) continue;
                    for (int i = 0; i < 4; i++)
                        for (int j = 0; j < 4; j++) core[x + i, z + j] = true;
                }
            var seen = new bool[W, D];
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++)
                {
                    if (!core[x, z] || seen[x, z]) continue;
                    var piece = new List<Vector2Int> { new(x, z) };
                    seen[x, z] = true;
                    for (int i = 0; i < piece.Count; i++)
                        foreach (var d in Dirs4)
                        {
                            var n = piece[i] + d;
                            if (n.x < 0 || n.y < 0 || n.x >= W || n.y >= D || !core[n.x, n.y] || seen[n.x, n.y]) continue;
                            seen[n.x, n.y] = true;
                            piece.Add(n);
                        }
                    if (piece.Count < 48) foreach (var q in piece) core[q.x, q.y] = false;
                }
            return core;
        }

        /// <summary>The cells and a metre round them (not into the lobby or a stair hall): the ring corridor follows this outline.</summary>
        static bool[,] Round(BlockPlan bp, bool[,] mask)
        {
            int W = bp.W, D = bp.D;
            var k = new bool[W, D];
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++)
                {
                    if (!bp.In[x, z]) continue;
                    if (mask[x, z]) { k[x, z] = true; continue; }
                    if (bp.Block[x, z] >= 0 && bp.Reserved[bp.Block[x, z]]) continue;
                    for (int dx = -1; dx <= 1 && !k[x, z]; dx++)
                        for (int dz = -1; dz <= 1 && !k[x, z]; dz++)
                        {
                            int px = x + dx, pz = z + dz;
                            k[x, z] = px >= 0 && pz >= 0 && px < W && pz < D && mask[px, pz];
                        }
                }
            return k;
        }

        /// <summary>The free cells within <paramref name="reach"/> m of the lobby or a stair hall (called before any block is cut).</summary>
        static bool[,] NearReserved(BlockPlan bp, int reach)
        {
            int W = bp.W, D = bp.D;
            var near = new bool[W, D];
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++)
                {
                    if (bp.Block[x, z] < 0) continue;
                    for (int dx = -reach; dx <= reach; dx++)
                        for (int dz = -reach; dz <= reach; dz++)
                        {
                            int px = x + dx, pz = z + dz;
                            if (px >= 0 && pz >= 0 && px < W && pz < D && bp.In[px, pz] && bp.Block[px, pz] < 0) near[px, pz] = true;
                        }
                }
            return near;
        }

        /// <summary>No corridor laid as a line runs straight for longer than this, metres: past it, it steps aside.</summary>
        const int StraightRun = 28;

        /// <summary>How far such a corridor steps aside, metres (its own width: one does not see down both stretches).</summary>
        const int Jog = 3;

        /// <summary>
        /// The corridor behind the lobby: a line a metre in from the lobby's inner side, as far both ways as the building
        /// goes (behind the facade side where it runs the longest); what lies between it and that facade is the front of
        /// house. And the axis: straight on from the lobby's middle, away from the facade. Neither runs straight for more
        /// than <see cref="StraightRun"/>: every other stretch steps <see cref="Jog"/> m aside (the lobby's own stays).
        /// Called before any block is cut.
        /// </summary>
        static void FrontLine(Ctx c, BlockPlan bp)
        {
            int W = bp.W, D = bp.D;
            int x0 = c.Lobby.xMin / M, z0 = c.Lobby.yMin / M, x1 = Mathf.CeilToInt(c.Lobby.xMax / (float)M), z1 = Mathf.CeilToInt(c.Lobby.yMax / (float)M);
            bool Free(int x, int z) => x >= 0 && z >= 0 && x < W && z < D && bp.In[x, z] && bp.Block[x, z] < 0;
            int best = 0;
            for (int side = 0; side < 4; side++)
            {
                int dx = side == 2 ? -1 : side == 3 ? 1 : 0, dz = side == 0 ? -1 : side == 1 ? 1 : 0; // towards the facade
                if (!SideOutside(c, c.Lobby, dx, dz)) continue;
                bool alongX = side < 2, low = side is 0 or 2;
                int at = side switch { 0 => z1 + 1, 1 => z0 - 1, 2 => x1 + 1, _ => x0 - 1 }, inward = low ? 1 : -1;
                int mid = alongX ? (x0 + x1) / 2 : (z0 + z1) / 2;
                // a step along a line (row) from point u to u + 1 has the cells u on both sides of it
                bool Open(int u, int row) => alongX ? Free(u, row - 1) && Free(u, row) : Free(row - 1, u) && Free(row, u);
                Vector2Int P(int u, int row) => alongX ? new Vector2Int(u, row) : new Vector2Int(row, u);
                if (!Open(mid, at) || !Open(mid - 1, at)) continue;
                int a = mid, b = mid;
                while (Open(a - 1, at)) a--;
                while (Open(b, at)) b++;
                if (b - a <= best) continue;
                best = b - a;
                bp.HasLine = true;
                bp.MirrorInX = alongX;
                bp.FrontLines.Clear();
                bp.AxisLines.Clear();
                bp.Front = new bool[W, D];
                // the stretches: the lobby's own in the middle of its run, then one every StraightRun both ways
                var cuts = new List<int>();
                if (b - a > StraightRun + 8)
                {
                    for (int u = Mathf.Max(a, mid - StraightRun / 2); u - a >= 10; u -= StraightRun) cuts.Add(u);
                    cuts.Reverse();
                    for (int u = Mathf.Min(b, mid + StraightRun / 2); b - u >= 10; u += StraightRun) cuts.Add(u);
                }
                cuts.Insert(0, a);
                cuts.Add(b);
                int home = 0;
                for (int i = 0; i + 1 < cuts.Count; i++) if (mid >= cuts[i] && mid < cuts[i + 1]) home = i;
                int last = at;
                for (int i = 0; i + 1 < cuts.Count; i++)
                {
                    int u0 = cuts[i], u1 = cuts[i + 1], row = at + ((i - home) % 2 != 0 ? Jog * inward : 0);
                    for (int u = u0; u < u1 && row != at; u++) if (!Open(u, row)) row = at; // (no room for the step: straight on)
                    bp.FrontLines.Add((P(u0, row), P(u1, row)));
                    if (i > 0 && row != last) bp.FrontLines.Add((P(u0, last), P(u0, row)));
                    last = row;
                    // the front of house: from the corridor to the facade
                    for (int u = u0; u < u1; u++)
                        for (int v = low ? row - 2 : row + 1; ; v -= inward)
                        {
                            int x = alongX ? u : v, z = alongX ? v : u;
                            if (!Free(x, z)) break;
                            bp.Front[x, z] = true;
                        }
                }
                // the axis: a step along it from row v to v + inward has the cells of the row it enters on both sides
                bool Ahead(int col, int v)
                {
                    int r = inward > 0 ? v : v - 1;
                    return alongX ? Free(col - 1, r) && Free(col, r) : Free(r, col - 1) && Free(r, col);
                }
                Vector2Int Q(int col, int v) => alongX ? new Vector2Int(col, v) : new Vector2Int(v, col);
                int e = at;
                while (Ahead(mid, e)) e += inward;
                int len = Mathf.Abs(e - at);
                bp.HasAxis = len >= 8;
                bp.AxisMid = mid;
                if (!bp.HasAxis) continue;
                int n = len > StraightRun + 8 ? Mathf.CeilToInt(len / (float)StraightRun) : 1, lastCol = mid;
                for (int i = 0; i < n; i++)
                {
                    int v0 = at + inward * (len * i / n), v1 = at + inward * (len * (i + 1) / n);
                    int col = mid + (i % 2 == 1 ? (i % 4 == 1 ? Jog : -Jog) : 0);
                    for (int v = v0; v != v1 && col != mid; v += inward) if (!Ahead(col, v)) col = mid;
                    bp.AxisLines.Add((Q(col, v0), Q(col, v1)));
                    if (i > 0 && col != lastCol) bp.AxisLines.Add((Q(lastCol, v0), Q(col, v0)));
                    lastCol = col;
                }
            }
        }

        /// <summary>A mirrored plan: the half on the low side of the axis is cut into blocks, the other half gets the same blocks mirrored.</summary>
        static void Mirror(BlockPlan bp, System.Random rng, int lo, int hi)
        {
            int W = bp.W, D = bp.D, mid = bp.AxisMid;
            bool inX = bp.MirrorInX;
            var half = new bool[W, D];
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++) half[x, z] = (inX ? x : z) < mid;
            int first = bp.Reserved.Count;
            CutZone(bp, half, rng, lo, hi);
            int n = bp.Reserved.Count;
            var twin = new int[n];
            for (int i = 0; i < n; i++) twin[i] = -1;
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++)
                {
                    int b = bp.Block[x, z];
                    if (b < first || b >= n || !half[x, z]) continue;
                    int mx = inX ? 2 * mid - 1 - x : x, mz = inX ? z : 2 * mid - 1 - z;
                    if (mx < 0 || mz < 0 || mx >= W || mz >= D || !bp.In[mx, mz] || bp.Block[mx, mz] >= 0) continue;
                    if (twin[b] < 0) { twin[b] = bp.Reserved.Count; bp.Reserved.Add(false); }
                    bp.Block[mx, mz] = twin[b];
                }
        }

        static RectInt BiggestFree(BlockPlan bp, bool[,] zone = null)
        {
            int W = bp.W, D = bp.D;
            var h = new int[D + 1];
            RectInt best = default;
            int bestArea = 0;
            for (int x = 0; x < W; x++)
            {
                for (int z = 0; z < D; z++) h[z] = bp.In[x, z] && bp.Block[x, z] < 0 && (zone == null || zone[x, z]) ? h[z] + 1 : 0;
                h[D] = 0;
                var st = new Stack<(int start, int height)>();
                for (int z = 0; z <= D; z++)
                {
                    int start = z;
                    while (st.Count > 0 && st.Peek().height >= h[z])
                    {
                        var (j, hh) = st.Pop();
                        int area = hh * (z - j);
                        float score = area * (Mathf.Min(hh, z - j) >= 4 ? 1f : 0.3f);
                        if (score > bestArea) { bestArea = Mathf.RoundToInt(score); best = new RectInt(x - hh + 1, j, hh, z - j); }
                        start = j;
                    }
                    st.Push((start, h[z]));
                }
            }
            return best;
        }

        static void Cut(BlockPlan bp, RectInt q, System.Random r, int lo, int hi)
        {
            int lim = r.Next(lo, hi + 1);
            int w = q.width, d = q.height;
            bool done = Mathf.Max(w, d) <= Mathf.Max(lim, 10) || (Mathf.Max(w, d) <= hi && r.NextDouble() < 0.45);
            bool along = r.NextDouble() < 0.85 || Mathf.Max(w, d) > 1.7f * Mathf.Min(w, d) ? w >= d : w < d;
            int L = along ? w : d;
            if (!done && L >= 14)
            {
                int at = r.Next(Mathf.Max(7, Mathf.RoundToInt(L * 0.3f)), Mathf.Min(L - 7, Mathf.RoundToInt(L * 0.7f)) + 1);
                if (along) { Cut(bp, new RectInt(q.x, q.y, at, d), r, lo, hi); Cut(bp, new RectInt(q.x + at, q.y, w - at, d), r, lo, hi); }
                else { Cut(bp, new RectInt(q.x, q.y, w, at), r, lo, hi); Cut(bp, new RectInt(q.x, q.y + at, w, d - at), r, lo, hi); }
                return;
            }
            int id = bp.Reserved.Count;
            bp.Reserved.Add(false);
            for (int x = q.xMin; x < q.xMax; x++)
                for (int z = q.yMin; z < q.yMax; z++) bp.Block[x, z] = id;
        }

        /// <summary>A block thinner than 5 m or smaller than 45 m² joins the neighbour it shares the most with.</summary>
        static void MergeSlivers(BlockPlan bp)
        {
            int n = bp.Reserved.Count;
            var cells = new List<Vector2Int>[n];
            for (int i = 0; i < n; i++) cells[i] = new List<Vector2Int>();
            for (int x = 0; x < bp.W; x++)
                for (int z = 0; z < bp.D; z++) if (bp.Block[x, z] >= 0) cells[bp.Block[x, z]].Add(new Vector2Int(x, z));
            for (int i = 0; i < n; i++)
            {
                if (bp.Reserved[i] || cells[i].Count == 0) continue;
                var b = MetreBounds(cells[i]);
                if (Mathf.Min(b.width, b.height) >= 5 && cells[i].Count >= 45) continue;
                var shared = new Dictionary<int, int>();
                foreach (var p in cells[i])
                    foreach (var dd in Dirs4)
                    {
                        var q = p + dd;
                        if (q.x < 0 || q.y < 0 || q.x >= bp.W || q.y >= bp.D) continue;
                        int j = bp.Block[q.x, q.y];
                        if (j >= 0 && j != i && !bp.Reserved[j]) shared[j] = shared.TryGetValue(j, out var k) ? k + 1 : 1;
                    }
                int best = -1, most = 0;
                foreach (var kv in shared) if (kv.Value > most || kv.Value == most && kv.Key < best) { most = kv.Value; best = kv.Key; }
                if (best < 0) continue;
                foreach (var p in cells[i]) bp.Block[p.x, p.y] = best;
                cells[best].AddRange(cells[i]);
                cells[i].Clear();
            }
        }

        static RectInt MetreBounds(List<Vector2Int> cells)
        {
            int x0 = int.MaxValue, z0 = int.MaxValue, x1 = int.MinValue, z1 = int.MinValue;
            foreach (var p in cells) { x0 = Mathf.Min(x0, p.x); z0 = Mathf.Min(z0, p.y); x1 = Mathf.Max(x1, p.x); z1 = Mathf.Max(z1, p.y); }
            return new RectInt(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
        }
    }
}
