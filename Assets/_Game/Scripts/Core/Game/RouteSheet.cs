using System.Collections.Generic;

namespace Stealth.Game
{
    /// <summary>A house drawn on the route map: its column and row, where on the sheet (0..1 both ways), and how it is marked.</summary>
    public readonly struct SheetNode
    {
        public readonly int Depth, Lane;
        public readonly float X, Y;
        /// <summary>The house the team is in (or the camp): drawn filled.</summary>
        public readonly bool Here;
        /// <summary>A conspiracy theorist's house one or two houses ahead: circled in red.</summary>
        public readonly bool Circled;
        /// <summary>What house it is: its icon.</summary>
        public readonly Stealth.Level.HouseKind Kind;

        public SheetNode(int depth, int lane, float x, float y, bool here, bool circled, Stealth.Level.HouseKind kind = default)
        {
            Kind = kind;
            Depth = depth;
            Lane = lane;
            X = x;
            Y = y;
            Here = here;
            Circled = circled;
        }
    }

    /// <summary>A drive drawn on the route map: from one house to the next (indices into the nodes), and the house it goes into.</summary>
    public readonly struct SheetEdge
    {
        public readonly int From, To;

        public SheetEdge(int from, int to)
        {
            From = from;
            To = to;
        }
    }

    /// <summary>
    /// The route map on the shelter map's sheet, drawn once for good: the house the map was found in and every way on from
    /// it a few drives ahead (the houses that can be reached from there, column by column), each house by its kind's icon;
    /// a conspiracy theorist's house one or two houses ahead is circled. The map item keeps where it was found in its
    /// colour byte (<see cref="Stamp"/>), so the sheet never changes as the team drives on. Pure: the route is the run's
    /// <see cref="RunMap"/>, the same on every peer.
    /// </summary>
    public static class RouteSheet
    {
        /// <summary>Columns drawn: the house here and this many drives on.</summary>
        public const int Columns = 4;

        /// <summary>How far ahead a conspiracy house is circled (one or two houses ahead: "the one after the next").</summary>
        public const int CircleAhead = 2;

        /// <summary>The map item's colour byte for a map found in the house at this column and row (0: not known).</summary>
        public static byte Stamp(int depth, int lane) =>
            depth < 0 || lane < 0 || lane >= RunMap.MaxLanes || 1 + depth * RunMap.MaxLanes + lane > byte.MaxValue ? (byte)0 : (byte)(1 + depth * RunMap.MaxLanes + lane);

        /// <summary>Where a map with this colour byte was found; false for 0 (a map from nowhere: the sheet follows the team).</summary>
        public static bool Found(int stamp, out int depth, out int lane)
        {
            depth = lane = 0;
            if (stamp <= 0) return false;
            depth = (stamp - 1) / RunMap.MaxLanes;
            lane = (stamp - 1) % RunMap.MaxLanes;
            return true;
        }

        /// <summary>
        /// Lays out the sheet for a team at <paramref name="depth"/>, <paramref name="lane"/>: the nodes column by column
        /// (only those reachable from here), the edges between them.
        /// </summary>
        public static void Lay(RunMap map, int depth, int lane, List<SheetNode> nodes, List<SheetEdge> edges)
        {
            nodes.Clear();
            edges.Clear();
            if (map == null) return;
            lane = System.Math.Max(0, System.Math.Min(lane, map.LanesAt(depth) - 1));
            var column = new List<int> { lane };
            var index = new Dictionary<int, int>(); // lane -> node index, in the current column
            nodes.Add(Node(map, depth, depth, lane, true));
            index[lane] = 0;
            for (int c = 1; c < Columns; c++)
            {
                int d = depth + c - 1;
                var next = new SortedSet<int>();
                foreach (int l in column)
                    foreach (int n in map.Next(d, l)) next.Add(n);
                var nextIndex = new Dictionary<int, int>();
                foreach (int n in next)
                {
                    nextIndex[n] = nodes.Count;
                    nodes.Add(Node(map, depth, d + 1, n, false));
                }
                foreach (int l in column)
                    foreach (int n in map.Next(d, l)) edges.Add(new SheetEdge(index[l], nextIndex[n]));
                column = new List<int>(next);
                index = nextIndex;
            }
        }

        static SheetNode Node(RunMap map, int here, int depth, int lane, bool isHere)
        {
            float x = (depth - here + 0.5f) / Columns;
            int ahead = depth - here;
            bool circled = ahead >= 1 && ahead <= CircleAhead && map.IsConspiracy(depth, lane);
            return new SheetNode(depth, lane, x, map.Across(depth, lane), isHere, circled, map.Node(depth, lane).Kind);
        }
    }
}
