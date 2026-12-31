using System;
using System.Collections.Generic;
using Stealth.Level;

namespace Stealth.Game
{
    /// <summary>What a house on the drive's map is to the team now.</summary>
    public enum StopLook
    {
        /// <summary>The team is past its column.</summary>
        Behind,
        /// <summary>Ahead, but no way leads there any more.</summary>
        Closed,
        /// <summary>Ahead, and it can still be reached.</summary>
        Open,
        /// <summary>The place the car drives from.</summary>
        From,
        /// <summary>The house the car drives to.</summary>
        To,
    }

    /// <summary>A place drawn on the drive's map: its column and row of the run, where on the map (its units, from the top left), what it is.</summary>
    public readonly struct BoardStop
    {
        public readonly int Depth, Lane;
        public readonly float X, Y;
        public readonly HouseKind Kind;
        public readonly StopLook Look;

        public BoardStop(int depth, int lane, float x, float y, HouseKind kind, StopLook look)
        {
            Depth = depth;
            Lane = lane;
            X = x;
            Y = y;
            Kind = kind;
            Look = look;
        }

        /// <summary>The survivors' camp the run starts in, not a house.</summary>
        public bool Camp => Depth < 0;
    }

    /// <summary>A way drawn between two places (their indices): can it still be driven, is it the one the car is on.</summary>
    public readonly struct BoardWay
    {
        public readonly int From, To;
        public readonly bool Open, Driven;

        public BoardWay(int from, int to, bool open, bool driven)
        {
            From = from;
            To = to;
            Open = open;
            Driven = driven;
        }
    }

    /// <summary>
    /// The run's whole map as the car's screens show it on the drive (pure, unit tested): every house of the run and every way
    /// between them (<see cref="RunMap"/>), from the camp on: a short run in one strip, its places drawn larger, a long one in two,
    /// one under the other — the last column of the first begins the second. The way the car is on is drawn longer than the others, so its progress can be seen. A run that
    /// outlasts the map gets the next one, begun with the column it came to.
    /// </summary>
    public static class RouteBoard
    {
        /// <summary>The most houses laid in one strip; a longer run has more room in two.</summary>
        public const int StripHouses = 12;
        /// <summary>The largest the places are drawn, against the longest run's.</summary>
        public const float MaxScale = 2f;
        /// <summary>What is left free beside the outermost places' middles, and the room a place needs, at scale 1.</summary>
        const float Margin = 24f, Room = 36f;

        /// <summary>How many times longer than another the way the car is on is drawn, in a strip of so many ways.</summary>
        static float DrivenLength(int ways) => 3f + 2f * ways / 15f;

        /// <summary>
        /// The row the car left from into this house: the known one if a way leads from it, else (a player who joined on the
        /// drive) the first that leads there.
        /// </summary>
        public static int FromLane(RunMap map, int toDepth, int toLane, int known)
        {
            int lanes = map.LanesAt(toDepth - 1);
            if (known >= 0 && known < lanes && Leads(map, toDepth - 1, known, toLane)) return known;
            for (int l = 0; l < lanes; l++) if (Leads(map, toDepth - 1, l, toLane)) return l;
            return 0;
        }

        static bool Leads(RunMap map, int depth, int lane, int to)
        {
            var next = map.Next(depth, lane);
            for (int i = 0; i < next.Count; i++) if (next[i] == to) return true; // (asked every frame of a drive: no enumerator)
            return false;
        }

        /// <summary>Lays the map out on <paramref name="width"/> x <paramref name="height"/> for the drive into this house from <paramref name="fromLane"/>. Gives how large its places may be drawn: 1 for a run of <see cref="RunMap.Planned"/> houses, up to <see cref="MaxScale"/>.</summary>
        public static float Lay(RunMap map, int fromLane, int toDepth, int toLane, float width, float height, List<BoardStop> stops, List<BoardWay> ways)
        {
            stops.Clear();
            ways.Clear();
            int first = RunMap.StartDepth + toDepth / map.Houses * map.Houses, last = first + map.Houses;
            var open = Open(map, toDepth, toLane, last);
            int strips = map.Houses > StripHouses ? 2 : 1, most = (map.Houses + strips - 1) / strips;
            float strip = height / strips;
            float scale = Math.Min(Math.Min((width - 2f * Margin) / (most + DrivenLength(most) - 1f), strip / RunMap.MaxLanes) / Room, MaxScale);
            float margin = Margin * scale;
            for (int s = 0; s < strips; s++)
            {
                int start = first + s * most, end = Math.Min(start + most, last);
                float longer = toDepth > start && toDepth <= end ? DrivenLength(end - start) - 1f : 0f;
                float unit = (width - 2f * margin) / (end - start + longer);
                int before = 0; // the column before's first place
                for (int d = start; d <= end; d++)
                {
                    int at = stops.Count;
                    float x = margin + unit * (d - start + (d >= toDepth ? longer : 0f));
                    for (int l = 0; l < map.LanesAt(d); l++)
                    {
                        var look = d == toDepth && l == toLane ? StopLook.To
                            : d == toDepth - 1 && l == fromLane ? StopLook.From
                            : d < toDepth ? StopLook.Behind
                            : open.Contains((d, l)) ? StopLook.Open : StopLook.Closed;
                        stops.Add(new BoardStop(d, l, x, strip * (s + map.Across(d, l)), d < 0 ? default : map.Node(d, l).Kind, look));
                    }
                    if (d > start)
                        for (int l = 0; l < map.LanesAt(d - 1); l++)
                            foreach (int n in map.Next(d - 1, l))
                                ways.Add(new BoardWay(before + l, at + n, d > toDepth && open.Contains((d - 1, l)), d == toDepth && l == fromLane && n == toLane));
                    before = at;
                }
            }
            return scale;
        }

        /// <summary>The houses that can still be reached from this one (itself too), up to a column.</summary>
        static HashSet<(int, int)> Open(RunMap map, int depth, int lane, int last)
        {
            var open = new HashSet<(int, int)> { (depth, lane) };
            for (int d = depth; d < last; d++)
                for (int l = 0; l < map.LanesAt(d); l++)
                    if (open.Contains((d, l)))
                        foreach (int n in map.Next(d, l)) open.Add((d + 1, n));
            return open;
        }

        /// <summary>How long the last house's results stay on the car's screens before the map comes: longer for a bigger team.</summary>
        public static float ResultsFor(int players) => 4f + 2f * Math.Max(1, players);
    }
}
