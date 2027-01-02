using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// The final house's plan (<see cref="BuildingSettings.Final"/>, Docs/FinalHouse.md): a data center that goes down, not up. One
    /// freight shaft runs through every storey in its middle; round it, in rings, the landing, a band of halls, a corridor and the
    /// rooms against the rock. The car stands on the top storey, at the dock. Every storey's stairs down are at the other side from
    /// where one arrived: each has to be crossed, past the shaft. At the bottom the halls' whole square is the hub, two storeys
    /// high; the storey over it is only its gallery and the plant rooms behind.
    /// </summary>
    internal static class FinalPlanner
    {
        internal const int Storeys = 5;
        /// <summary>Sizes, cells: the shaft's side, the landing round it, the ring corridor, the rooms against the rock, a stair hall along them, a way from the landing to the ring.</summary>
        const int ShaftSide = 16, LandingWide = 6, RingWide = 5, RoomDeep = 13, StairLong = 14, WayWide = 5;
        /// <summary>The halls' depth between the landing and the ring, cells: each side its own.</summary>
        const int HallsLeast = 14, HallsMost = 20;
        /// <summary>What is left beside a stair hall or a way is a room at least this long, cells.</summary>
        const int Least = 8;

        /// <summary>A room to cut from a strip: what it is for, how long it may be, cells.</summary>
        readonly struct Want
        {
            internal readonly FinalRole Role;
            internal readonly RoomType Type;
            internal readonly int From, To;
            internal Want(FinalRole role, RoomType type, int from, int to) { Role = role; Type = type; From = from * M; To = to * M; }
        }

        internal static List<RectInt> Mass(PlanContext c, System.Random rng, out string kind)
        {
            int Halls() => rng.Next(HallsLeast / 2, HallsMost / 2 + 1) * 2;
            int south = Halls(), north = Halls(), west = Halls(), east = Halls();
            int rim = RoomDeep + RingWide;
            // (the building on whole metres: an odd cell left goes to the halls)
            int x = rim + west + LandingWide, z = rim + south + LandingWide;
            int w = x + ShaftSide + LandingWide + east + rim, d = z + ShaftSide + LandingWide + north + rim;
            var a = new FinalLayout { Turns = rng.Next(4), Mirrored = rng.Next(2) == 0 };
            a.Shaft = new RectInt(x, z, ShaftSide, ShaftSide);
            a.Landing = Grown(a.Shaft, LandingWide);
            a.Halls = new RectInt(rim, rim, w - 2 * rim, d - 2 * rim);
            a.Ring = Grown(a.Halls, RingWide);
            a.House = new RectInt(0, 0, w, d);
            c.Final = a;
            kind = "shaft";
            var on = a.Turn(a.House);
            return new List<RectInt> { new(0, 0, on.width / M, on.height / M) };
        }

        static RectInt Grown(RectInt r, int by) => new(r.xMin - by, r.yMin - by, r.width + 2 * by, r.height + 2 * by);

        /// <summary>The dock is where one arrives; a stair hall for every storey, at the far side from the dock and the near one by turns.</summary>
        internal static void Reserve(PlanContext c)
        {
            var a = c.Final;
            c.Lobby = a.Turn(Dock(a)[0]);
            var rng = c.Rng(0x57A);
            for (int f = 0; f < c.Floors - 1; f++)
            {
                bool far = (c.Floors - 2 - f) % 2 == 0; // (from the top storey: opposite the dock)
                int x = rng.Next(a.Ring.xMin + Least, a.Ring.xMax - Least - StairLong + 1);
                var hall = new RectInt(x, far ? a.Ring.yMax : 0, StairLong, RoomDeep);
                a.Stairs.Add(hall);
                // the flights in a corner against the rock: the ring's wall stays free for the way in
                var corner = new Vector2Int(rng.Next(2) == 0 ? -1 : 1, far ? 1 : -1);
                c.Halls.Add((f, a.Turn(hall), a.Turn(corner)));
            }
        }

        /// <summary>The dock: the whole side the tunnel comes in at, and the apron from it to the shaft's landing, as wide as the landing: the engine on its trolley goes down it.</summary>
        static List<RectInt> Dock(FinalLayout a) => new()
        {
            new RectInt(0, 0, a.House.width, a.Halls.yMin),
            new RectInt(a.Landing.xMin, a.Halls.yMin, a.Landing.width, a.Landing.yMin - a.Halls.yMin),
        };

        internal static void Zone(PlanContext c, int f, FloorCells g)
        {
            var a = c.Final;
            void Claim(PlanRegion reg, params RectInt[] parts)
            {
                var on = new List<RectInt>();
                foreach (var r in parts) if (r.width > 0 && r.height > 0) on.Add(a.Turn(r));
                g.ClaimAll(on, reg);
            }
            PlanRegion Room(FinalRole role, RoomType type) => new() { Type = type, Shape = RoomShape.Rect, Fixed = true, Typed = true, Role = role };
            foreach (var p in a.Turn(a.Shaft).allPositionsWithin) g.Owner[p.x, p.y] = -2;
            for (int i = 0; i < c.Halls.Count; i++)
                if (c.Halls[i].floor == f || c.Halls[i].floor + 1 == f)
                    Claim(new PlanRegion { Type = RoomType.Hall, Shape = RoomShape.Hall, Fixed = true, Hall = i }, a.Stairs[i]);

            bool dock = f == c.Floors - 1, hub = f == 0, gallery = f == 1;
            var rng = c.Rng(0xF17A, f);
            bool turned = rng.Next(2) == 0;
            if (dock) Claim(Room(FinalRole.Dock, RoomType.Lobby), Dock(a).ToArray());
            if (hub) Claim(new PlanRegion { Type = RoomType.OpenSpace, Shape = RoomShape.Rect, Fixed = true, Typed = true, Role = FinalRole.Hub, Levels = 2 }, a.Halls);

            // the corridors, one network: the ring, and where there are halls the landing and the ways between the two
            var ways = new List<RectInt>(Band(a.Ring, a.Halls, turned));
            var halls = Band(a.Halls, a.Landing, turned);
            var through = new RectInt[4];
            if (!hub && !gallery)
            {
                ways.AddRange(Band(a.Landing, a.Shaft, turned));
                int skip = dock ? 0 : rng.Next(5); // (one side in most storeys has no way through: its hall is whole)
                for (int side = 0; side < 4; side++)
                    if (side != skip && !(dock && side == 0))
                        ways.Add(through[side] = Across(a.Landing, halls[side], side, rng));
                if (dock) through[0] = Dock(a)[1];
            }
            Claim(new PlanRegion { Type = RoomType.Corridor, Shape = RoomShape.Corridor, Fixed = true }, ways.ToArray());

            if (!hub && !gallery) Cut(halls, through, HallsOf(f, rng), rng, (r, w) => Claim(Room(w.Role, w.Type), r));
            var rooms = Band(a.House, a.Ring, turned);
            var stairs = new RectInt[4];
            for (int i = 0; i < a.Stairs.Count; i++)
                if (i == f || i + 1 == f) { int side = a.Stairs[i].yMin == 0 ? 0 : 2; stairs[side] = a.Stairs[i]; } // (two on a storey stand at two sides)
            if (dock)
            {
                // (the dock has its side's whole depth: the strips beside it start behind it)
                foreach (int side in new[] { 1, 3 }) rooms[side] = Rect(rooms[side].xMin, Mathf.Max(rooms[side].yMin, a.Halls.yMin), rooms[side].xMax, rooms[side].yMax);
                rooms[0] = default;
            }
            Cut(rooms, stairs, RoomsOf(f, rng), rng, (r, w) => Claim(Room(w.Role, w.Type), r));

            RoomTyper.AssignTypes(c, f, g.Regions);
            RoomTyper.Commit(c, f, g.Regions, g.Owner);
            foreach (var p in a.Turn(a.Shaft).allPositionsWithin) c.Plan.Set(f, p.x, p.y, CellKind.Pocket, -1); // (the shaft: sealed, nobody's)
        }

        static RectInt Rect(int x0, int z0, int x1, int z1) => new(x0, z0, x1 - x0, z1 - z0);

        /// <summary>
        /// The ring between two rectangles as four strips laid round like a pinwheel (south, east, north, west): every strip runs the
        /// inner one's whole side and one corner, so no corner is anybody's leftover.
        /// </summary>
        static RectInt[] Band(RectInt o, RectInt i, bool turned) => turned
            ? new[] { Rect(o.xMin, o.yMin, i.xMax, i.yMin), Rect(i.xMax, o.yMin, o.xMax, i.yMax), Rect(i.xMin, i.yMax, o.xMax, o.yMax), Rect(o.xMin, i.yMin, i.xMin, o.yMax) }
            : new[] { Rect(i.xMin, o.yMin, o.xMax, i.yMin), Rect(i.xMax, i.yMin, o.xMax, o.yMax), Rect(o.xMin, i.yMax, i.xMax, o.yMax), Rect(o.xMin, o.yMin, i.xMin, i.yMax) };

        /// <summary>A way through a strip of halls, from the landing's side out to the ring.</summary>
        static RectInt Across(RectInt landing, RectInt strip, int side, System.Random rng)
        {
            bool alongX = side % 2 == 0;
            int from = (alongX ? landing.xMin : landing.yMin) + Least, to = (alongX ? landing.xMax : landing.yMax) - Least - WayWide;
            int at = rng.Next(from, to + 1);
            return alongX ? new RectInt(at, strip.yMin, WayWide, strip.height) : new RectInt(strip.xMin, at, strip.width, WayWide);
        }

        /// <summary>
        /// Cuts strips into the rooms wanted, in their order, strip after strip, round what already stands in each (a way through, a
        /// stair hall); the last of the list is what the rest becomes.
        /// </summary>
        static void Cut(RectInt[] strips, RectInt[] taken, List<Want> wants, System.Random rng, System.Action<RectInt, Want> room)
        {
            int next = 0;
            // (the sides in an order of the seed's: what the storey must have is not always at the same side)
            int first = rng.Next(4);
            for (int k = 0; k < 4; k++)
            {
                int side = (first + k) % 4;
                var s = strips[side];
                if (s.width <= 0 || s.height <= 0) continue;
                bool alongX = side % 2 == 0;
                int from = alongX ? s.xMin : s.yMin, to = alongX ? s.xMax : s.yMax;
                var gap = taken[side];
                if (gap.width > 0)
                {
                    Fill(from, alongX ? gap.xMin : gap.yMin);
                    Fill(alongX ? gap.xMax : gap.yMax, to);
                }
                else Fill(from, to);
                void Fill(int at, int end)
                {
                    while (at < end)
                    {
                        var w = wants[Mathf.Min(next, wants.Count - 1)];
                        int size = Mathf.Min(rng.Next(w.From, w.To + 1), end - at);
                        if (end - at - size < Least) size = end - at; // (no sliver: the last room takes it)
                        // (a stretch too short for what is due takes a room of the rest, the due one waits for the next)
                        if (size < w.From && next < wants.Count - 1) w = wants[wants.Count - 1];
                        else next++;
                        room(alongX ? new RectInt(at, s.yMin, size, s.height) : new RectInt(s.xMin, at, s.width, size), w);
                        at += size;
                    }
                }
            }
        }

        /// <summary>The halls round the landing, by storey from the bottom (0 and 1: the hub stands there).</summary>
        static List<Want> HallsOf(int f, System.Random rng) => f switch
        {
            2 => Shuffled(rng, new Want(FinalRole.Servers, RoomType.Server, 14, 22)),
            3 => Shuffled(rng, new Want(FinalRole.Office, RoomType.OpenSpace, 9, 15),
                new Want(FinalRole.Canteen, RoomType.Kitchen, 9, 12), new Want(FinalRole.Cameras, RoomType.ControlRoom, 6, 8),
                new Want(FinalRole.Office, RoomType.Meeting, 6, 8), new Want(FinalRole.Staff, RoomType.Lounge, 7, 10)),
            _ => Shuffled(rng, new Want(FinalRole.Store, RoomType.LockerRoom, 6, 9),
                new Want(FinalRole.Bench, RoomType.Lab, 8, 11), new Want(FinalRole.Security, RoomType.ControlRoom, 6, 8)),
        };

        /// <summary>The rooms against the rock, by storey from the bottom.</summary>
        static List<Want> RoomsOf(int f, System.Random rng) => f switch
        {
            0 => Shuffled(rng, new Want(FinalRole.Rebuilt, RoomType.Server, 12, 20), new Want(FinalRole.Store, RoomType.Utility, 6, 9), new Want(FinalRole.Store, RoomType.Utility, 6, 9)),
            1 => Shuffled(rng, new Want(FinalRole.Cooling, RoomType.Server, 11, 17),
                new Want(FinalRole.Generators, RoomType.Utility, 12, 16), new Want(FinalRole.Generators, RoomType.Utility, 12, 16),
                new Want(FinalRole.Power, RoomType.ControlRoom, 7, 9), new Want(FinalRole.Store, RoomType.CopyRoom, 5, 8), new Want(FinalRole.Staff, RoomType.LockerRoom, 6, 8)),
            2 => Shuffled(rng, new Want(FinalRole.Servers, RoomType.Server, 8, 13),
                new Want(FinalRole.Console, RoomType.ControlRoom, 6, 8), new Want(FinalRole.Console, RoomType.ControlRoom, 6, 8), new Want(FinalRole.Console, RoomType.ControlRoom, 6, 8),
                new Want(FinalRole.Batteries, RoomType.Utility, 9, 13), new Want(FinalRole.Batteries, RoomType.Utility, 9, 13), new Want(FinalRole.Staff, RoomType.Restroom, 5, 6)),
            3 => Shuffled(rng, new Want(FinalRole.Office, RoomType.Office, 5, 7),
                new Want(FinalRole.Staff, RoomType.Restroom, 5, 6), new Want(FinalRole.Staff, RoomType.Restroom, 5, 6), new Want(FinalRole.Office, RoomType.Meeting, 7, 9),
                new Want(FinalRole.Office, RoomType.Meeting, 7, 9), new Want(FinalRole.Office, RoomType.CopyRoom, 5, 6), new Want(FinalRole.Bench, RoomType.Lab, 7, 10)),
            _ => Shuffled(rng, new Want(FinalRole.Staff, RoomType.Office, 5, 8),
                new Want(FinalRole.Staff, RoomType.LockerRoom, 6, 8), new Want(FinalRole.Staff, RoomType.Restroom, 5, 6), new Want(FinalRole.Store, RoomType.Utility, 7, 10)),
        };

        /// <summary>What the storey must have, in an order of the seed's; what the rest becomes stays last.</summary>
        static List<Want> Shuffled(System.Random rng, Want rest, params Want[] due)
        {
            for (int i = due.Length - 1; i > 0; i--) { int k = rng.Next(i + 1); (due[i], due[k]) = (due[k], due[i]); }
            return new List<Want>(due) { rest };
        }
    }
}
