using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>A house on the route: its column (how deep into the run) and row, and the seed it is built from.</summary>
    public readonly struct RouteNode
    {
        public readonly int Depth, Lane, Seed;
        public readonly HouseKind Kind;

        public RouteNode(int depth, int lane, int seed, HouseKind kind)
        {
            Depth = depth;
            Lane = lane;
            Seed = seed;
            Kind = kind;
        }

        public static string KindName(HouseKind kind) => HouseKinds.Name(kind);
    }

    /// <summary>
    /// The run's route through the sewers (pure, unit tested), like a Slay the Spire map: columns of houses, each next
    /// column 2–4 houses, every house leads to 1–3 houses of the next column, every house can be reached. The run starts
    /// in the sewer before the first column (depth −1), which offers 2–3 first houses. Everything follows from the run
    /// seed, laid out <see cref="Houses"/> columns ahead when the run starts, so every peer has the same map without sending it.
    /// </summary>
    public sealed class RunMap
    {
        public const int MinLanes = 2, MaxLanes = 4;
        const int RouteSalt = 0x5E3E7, EdgeSalt = 0x5E3E8;

        readonly int m_RunSeed;
        readonly Dictionary<int, int> m_Lanes = new();
        readonly Dictionary<int, List<int>[]> m_Edges = new();
        readonly Dictionary<(int, int), RouteNode> m_Nodes = new();
        readonly Dictionary<int, int> m_Conspiracy = new();

        readonly LateHouse[] m_Late;

        /// <param name="late">Kinds that come only from a house on (the same on every peer: the run's settings).</param>
        /// <param name="houses">How many houses long the run is.</param>
        public RunMap(int runSeed, LateHouse[] late = null, int houses = Planned)
        {
            m_RunSeed = runSeed;
            Houses = houses;
            m_Late = late;
            // the whole route ahead is laid at the run's start and kept: houses, ways and the theorists' houses
            for (int d = 0; d < Houses; d++)
            {
                for (int l = 0; l < LanesAt(d); l++) Node(d, l);
                EdgesFrom(d);
                ConspiracyLane(d);
            }
        }

        /// <summary>The longest route the maps are made to show; a run's own length comes from the lobby (<see cref="RunSettings.HousesOf"/>).</summary>
        public const int Planned = 30;

        /// <summary>Columns laid out when the run starts, a house of each to go through (later ones, if a run ever gets there, the same way on demand).</summary>
        public int Houses { get; }

        /// <summary>
        /// The run's seed when a house starts: the forced one (command line), else the run's own — only a run that has none
        /// yet (it starts right in a house) draws a fresh one. Never a new seed on the way from the sewer: the house built
        /// must be the one the tunnel's panel showed.
        /// </summary>
        public static int SeedFor(int current, int forced, System.Func<int> fresh) =>
            forced != 0 ? forced : current != 0 ? current : fresh();

        public int RunSeed => m_RunSeed;

        /// <summary>The sewer where the run starts: before the first column.</summary>
        public const int StartDepth = -1;

        /// <summary>Houses in a column: one start in the sewer, three first houses (one per tunnel of the camp), then 2–4.</summary>
        public int LanesAt(int depth)
        {
            if (depth < 0) return 1;
            if (m_Lanes.TryGetValue(depth, out int n)) return n;
            var rng = new System.Random(LevelRandom.Mix(m_RunSeed, RouteSalt, depth));
            n = rng.Next(MinLanes, MaxLanes + 1);
            if (depth == 0) n = SewerBranches.Count; // the camp's three tunnels, each its own place (set after the roll: nothing else moves)
            m_Lanes[depth] = n;
            return n;
        }

        /// <summary>The house at a column and row. Row 0 keeps the classic seed of that depth (tests, -level).</summary>
        public RouteNode Node(int depth, int lane)
        {
            if (m_Nodes.TryGetValue((depth, lane), out var known)) return known;
            var node = Draw(depth, lane);
            m_Nodes[(depth, lane)] = node;
            return node;
        }

        RouteNode Draw(int depth, int lane)
        {
            int seed = LevelRandom.LevelSeed(m_RunSeed, depth);
            if (lane > 0) seed = (LevelRandom.Mix(seed, RouteSalt, lane) & int.MaxValue) | 1;
            // too early for its kind: the next seed whose house may come
            int drawn = seed;
            for (int k = 1; k < 1000 && !LateHouse.Allowed(m_Late, HouseKinds.Of(seed, depth), depth); k++)
                seed = (LevelRandom.Mix(drawn, Salt.RouteLate, k) & int.MaxValue) | 1;
            // the camp's three tunnels lead to three different places: a first house of a kind a row above it has
            // already is drawn again (its own stream: the other rolls stay)
            if (depth == 0 && lane > 0)
            {
                var taken = new HashSet<HouseKind>();
                for (int l = 0; l < lane; l++) taken.Add(Node(depth, l).Kind);
                drawn = seed;
                for (int k = 1; k < 1000 && (taken.Contains(HouseKinds.Of(seed, depth)) || !LateHouse.Allowed(m_Late, HouseKinds.Of(seed, depth), depth)); k++)
                    seed = (LevelRandom.Mix(drawn, Salt.RouteApart, k) & int.MaxValue) | 1;
            }
            return new RouteNode(depth, lane, seed, HouseKinds.Of(seed, depth));
        }

        /// <summary>Rows of the next column this house leads to (1–3, sorted).</summary>
        public IReadOnlyList<int> Next(int depth, int lane) => EdgesFrom(depth)[Mathf.Clamp(lane, 0, LanesAt(depth) - 1)];

        /// <summary>The first column that may have a conspiracy theorist's house (one per column from here on).</summary>
        public const int ConspiracyFrom = 2;

        /// <summary>
        /// The row of the house in column <paramref name="depth"/> where a conspiracy theorist lives (its main task is his
        /// boarded room, <c>ObjectiveKind.Conspiracy</c>), or -1: one per column from <see cref="ConspiracyFrom"/>, its own
        /// stream. The route map circles it in red while it is one or two houses ahead.
        /// </summary>
        public int ConspiracyLane(int depth)
        {
            if (depth < ConspiracyFrom) return -1;
            if (m_Conspiracy.TryGetValue(depth, out int lane)) return lane;
            return m_Conspiracy[depth] = new System.Random(LevelRandom.Mix(m_RunSeed, Salt.Conspiracy, depth)).Next(LanesAt(depth));
        }

        /// <summary>Is the house at this column and row the conspiracy theorist's (<see cref="ConspiracyLane"/>)?</summary>
        public bool IsConspiracy(int depth, int lane) => lane >= 0 && lane == ConspiracyLane(depth);

        /// <summary>Position across the column, 0..1 (for drawing and for linking nearby houses).</summary>
        public float Across(int depth, int lane) => (lane + 0.5f) / LanesAt(depth);

        List<int>[] EdgesFrom(int depth)
        {
            if (m_Edges.TryGetValue(depth, out var edges)) return edges;
            int n = LanesAt(depth), m = LanesAt(depth + 1);
            if (depth < 0)
            {
                // From the start every first house is open.
                var all = new List<int>();
                for (int j = 0; j < m; j++) all.Add(j);
                m_Edges[depth] = edges = new[] { all };
                return edges;
            }
            var rng = new System.Random(LevelRandom.Mix(m_RunSeed, EdgeSalt, depth));
            edges = new List<int>[n];
            for (int i = 0; i < n; i++)
            {
                // The nearest house of the next column, sometimes also its neighbours: 1 to 3 ways on.
                int near = Nearest(Across(depth, i), m);
                var list = new List<int> { near };
                if (near > 0 && rng.NextDouble() < 0.45) list.Add(near - 1);
                if (near < m - 1 && rng.NextDouble() < 0.45) list.Add(near + 1);
                edges[i] = list;
            }
            // Nobody is unreachable: a house without a way in gets one from the nearest house before it.
            for (int j = 0; j < m; j++)
            {
                bool reached = false;
                foreach (var l in edges) reached |= l.Contains(j);
                if (reached) continue;
                int from = Nearest(Across(depth + 1, j), n);
                edges[from].Add(j);
            }
            foreach (var l in edges) l.Sort();
            m_Edges[depth] = edges;
            return edges;
        }

        static int Nearest(float across, int lanes) => Mathf.Clamp(Mathf.RoundToInt(across * lanes - 0.5f), 0, lanes - 1);
    }

    /// <summary>
    /// Which tunnel of the sewer leads to which of the 1–3 ways on (pure): one way — the middle tunnel, two — the side
    /// ones, three — all. Tunnels are numbered 0 left, 1 middle, 2 right; the ways keep their order.
    /// </summary>
    public static class SewerBranches
    {
        public const int Count = 3;
        static readonly int[][] s_Slots = { new int[0], new[] { 1 }, new[] { 0, 2 }, new[] { 0, 1, 2 } };

        public static int[] Slots(int ways) => s_Slots[Mathf.Clamp(ways, 0, Count)];

        /// <summary>The way (index in the options) a tunnel leads to, or −1 if it is closed.</summary>
        public static int WayOf(int tunnel, int ways) => System.Array.IndexOf(Slots(ways), tunnel);
    }

    /// <summary>
    /// The team's vote for the next house (pure, unit tested): one vote per player, the house with most votes wins,
    /// a tie is decided by chance.
    /// </summary>
    public sealed class RouteVotes
    {
        readonly Dictionary<ulong, int> m_Votes = new();

        public IReadOnlyDictionary<ulong, int> All => m_Votes;
        public int Version { get; private set; }

        public void Cast(ulong player, int lane)
        {
            if (m_Votes.TryGetValue(player, out int old) && old == lane) return;
            m_Votes[player] = lane;
            Version++;
        }

        /// <summary>The player stepped out of every way: no vote.</summary>
        public void Remove(ulong player)
        {
            if (m_Votes.Remove(player)) Version++;
        }

        public void Clear()
        {
            if (m_Votes.Count == 0) return;
            m_Votes.Clear();
            Version++;
        }

        /// <summary>Client: the server's votes.</summary>
        public void ApplyReplicated(IEnumerable<KeyValuePair<ulong, int>> votes)
        {
            m_Votes.Clear();
            foreach (var v in votes) m_Votes[v.Key] = v.Value;
            Version++;
        }

        public int Count(int lane)
        {
            int n = 0;
            foreach (var v in m_Votes.Values) if (v == lane) n++;
            return n;
        }

        /// <summary>Every player in the team has voted for one of the options.</summary>
        public bool Everyone(IEnumerable<ulong> players, IReadOnlyList<int> options)
        {
            bool any = false;
            foreach (var p in players)
            {
                any = true;
                if (!m_Votes.TryGetValue(p, out int lane) || !Contains(options, lane)) return false;
            }
            return any;
        }

        /// <summary>The option with most votes; a tie between the leaders is decided by <paramref name="rng"/>.</summary>
        public int Winner(IReadOnlyList<int> options, System.Random rng)
        {
            int best = -1;
            var tied = new List<int>();
            foreach (var o in options)
            {
                int c = Count(o);
                if (c > best) { best = c; tied.Clear(); }
                if (c == best) tied.Add(o);
            }
            return tied.Count == 1 ? tied[0] : tied[rng.Next(tied.Count)];
        }

        static bool Contains(IReadOnlyList<int> list, int value)
        {
            foreach (var v in list) if (v == value) return true;
            return false;
        }
    }
}
