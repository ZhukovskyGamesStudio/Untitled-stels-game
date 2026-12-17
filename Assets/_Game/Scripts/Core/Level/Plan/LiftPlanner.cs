using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>A lift lobby kept on every floor of a hospital at the same place: the landing and the sealed shafts behind it (cells).</summary>
    internal sealed class LiftCore
    {
        public RectInt Landing { get; init; }
        public RectInt Shafts { get; init; }
        /// <summary>From the shafts onto the landing (a unit step of the raster).</summary>
        public Vector2Int Out { get; init; }
        /// <summary>The bed lift between the emergency rooms and the theatres, not the visitors' one.</summary>
        public bool Beds { get; init; }
        public RectInt All => Union(Landing, Shafts);

        /// <summary>The axis of the corridor along the landing's open side (grid points, metres): a lane wide off it.</summary>
        public (Vector2Int from, Vector2Int to) Before
        {
            get
            {
                var r = new RectInt(Landing.xMin / M, Landing.yMin / M, Landing.width / M, Landing.height / M);
                if (Out.x != 0) { int x = Out.x > 0 ? r.xMax + 1 : r.xMin - 1; return (new Vector2Int(x, r.yMin), new Vector2Int(x, r.yMax)); }
                int z = Out.y > 0 ? r.yMax + 1 : r.yMin - 1;
                return (new Vector2Int(r.xMin, z), new Vector2Int(r.xMax, z));
            }
        }

        static RectInt Union(RectInt a, RectInt b)
        {
            int x = Mathf.Min(a.xMin, b.xMin), z = Mathf.Min(a.yMin, b.yMin);
            return new RectInt(x, z, Mathf.Max(a.xMax, b.xMax) - x, Mathf.Max(a.yMax, b.yMax) - z);
        }
    }

    /// <summary>
    /// A hospital's lifts: the visitors' lift lobby beside the entrance hall (one shaft or two side by side) and, in a
    /// hospital with theatres and ambulances, the bed lift's own lobby away from it. Both stand at the same place on every floor: the
    /// floors' blocks and corridors are laid round them (<see cref="BlockPlanner"/>), the landing is a hall of its own
    /// (<see cref="FloorZoner"/>), the shafts are sealed.
    /// </summary>
    internal static class LiftPlanner
    {
        /// <summary>A shaft's width and depth; the landing before it, a bed lift's (a bed is turned there), metres.</summary>
        const int ShaftWide = 3, ShaftDeep = 3, LandingDeep = 3, BedLandingDeep = 4;
        /// <summary>The well the cab rides in, of the shaft's depth, plan cells (the apartment block's: the same cab).</summary>
        const int WellDeep = 5;
        /// <summary>The bed lift stands at least this far from the visitors', metres.</summary>
        const float BedsApart = 14f;
        /// <summary>What lies before a landing's open side: room for a corridor, metres.</summary>
        const int Before = 2;

        /// <summary>The lift lobbies of a hospital, after its stair halls (none where the building has no room for them).</summary>
        internal static void Reserve(PlanContext c)
        {
            if (!c.B.Hospital || !c.B.HospitalLifts || c.Floors < 2) return;
            var want = c.B.HospitalOf;
            var rng = c.Rng(Salt.HospitalLifts);
            for (int shafts = want.VisitorLifts; shafts > 0; shafts--)
                if (Place(c, rng, shafts, false) is LiftCore core) { Add(c, core, shafts); break; }
            if (want.BedLift && Place(c, rng, 1, true) is LiftCore beds) Add(c, beds, 1);
        }

        static void Add(PlanContext c, LiftCore core, int shafts)
        {
            c.LiftCores.Add(core);
            var s = core.Shafts;
            bool alongX = core.Out.y != 0;
            int wide = ShaftWide * M, spare = (alongX ? s.width : s.height) - shafts * wide;
            for (int k = 0; k < shafts; k++)
            {
                int u = spare / 2 + k * wide;
                var well = alongX ? new RectInt(s.xMin + u, core.Out.y > 0 ? s.yMax - WellDeep : s.yMin, wide, WellDeep)
                    : new RectInt(core.Out.x > 0 ? s.xMax - WellDeep : s.xMin, s.yMin + u, WellDeep, wide);
                c.Plan.Lifts.Add(new PlanLift { Well = well, Out = core.Out, Beds = core.Beds });
            }
        }

        /// <summary>The best place for a lift lobby: the visitors' near the entrance hall, the beds' away from both.</summary>
        static LiftCore Place(PlanContext c, System.Random rng, int shafts, bool beds)
        {
            int wide = shafts > 1 ? shafts * ShaftWide : ShaftWide + 1, landing = beds ? BedLandingDeep : LandingDeep;
            LiftCore best = null;
            float bs = float.MinValue;
            foreach (var way in FloorZoner.Dirs4)
            {
                bool alongX = way.y != 0;
                int w = alongX ? wide : ShaftDeep + landing, d = alongX ? ShaftDeep + landing : wide;
                for (int x = 0; x + w <= c.Plan.NX / M; x++)
                    for (int z = 0; z + d <= c.Plan.NZ / M; z++)
                    {
                        float play = (float)rng.NextDouble();
                        var all = new RectInt(x * M, z * M, w * M, d * M);
                        if (!Fits(c, all, way)) continue;
                        int deep = landing * M;
                        var front = way.x > 0 ? new RectInt(all.xMax - deep, all.yMin, deep, all.height) : way.x < 0 ? new RectInt(all.xMin, all.yMin, deep, all.height)
                            : way.y > 0 ? new RectInt(all.xMin, all.yMax - deep, all.width, deep) : new RectInt(all.xMin, all.yMin, all.width, deep);
                        int shaft = ShaftDeep * M;
                        var back = way.x > 0 ? new RectInt(all.xMin, all.yMin, shaft, all.height) : way.x < 0 ? new RectInt(all.xMax - shaft, all.yMin, shaft, all.height)
                            : way.y > 0 ? new RectInt(all.xMin, all.yMin, all.width, shaft) : new RectInt(all.xMin, all.yMax - shaft, all.width, shaft);
                        float lobby = (front.center - c.Lobby.center).magnitude / M, score;
                        if (beds)
                        {
                            float apart = float.MaxValue;
                            foreach (var o in c.LiftCores) apart = Mathf.Min(apart, (o.Landing.center - front.center).magnitude / M);
                            if (apart < BedsApart) continue;
                            score = Mathf.Min(lobby, 24f) * 0.5f + play * 8f;
                        }
                        else score = -lobby + play * 5f;
                        if (score <= bs) continue;
                        bs = score;
                        best = new LiftCore { Landing = front, Shafts = back, Out = way, Beds = beds };
                    }
            }
            return best;
        }

        /// <summary>
        /// The rectangle lies in the building on every floor, clear of the lobby, the stair halls and the other lifts (or wall to
        /// wall with them), leaves no strip too narrow for a room, and has the floor before its landing for a corridor.
        /// </summary>
        static bool Fits(PlanContext c, RectInt r, Vector2Int way)
        {
            if (!LobbyPlanner.Inside(c, r) || LobbyPlanner.Kept(c, r)) return false;
            var before = way.x > 0 ? new RectInt(r.xMax, r.yMin, Before * M, r.height) : way.x < 0 ? new RectInt(r.xMin - Before * M, r.yMin, Before * M, r.height)
                : way.y > 0 ? new RectInt(r.xMin, r.yMax, r.width, Before * M) : new RectInt(r.xMin, r.yMin - Before * M, r.width, Before * M);
            if (!LobbyPlanner.Inside(c, before)) return false;
            if (LobbyPlanner.TooClose(c.Lobby, r)) return false;
            foreach (var h in c.Halls) if (LobbyPlanner.TooClose(h.hall, r) || h.hall.Overlaps(before)) return false;
            foreach (var o in c.LiftCores) if (LobbyPlanner.TooClose(o.All, r) || o.All.Overlaps(before)) return false;
            foreach (var side in FloorZoner.Dirs4)
                if (Sliver(c, r, side)) return false;
            return true;
        }

        /// <summary>Beside this side the building goes on, but less than a room's width of it (for some of the side's length).</summary>
        static bool Sliver(PlanContext c, RectInt r, Vector2Int way)
        {
            bool In(int x, int z) => x >= 0 && z >= 0 && x < c.Plan.NX && z < c.Plan.NZ && c.Footprint[x, z];
            int length = way.x != 0 ? r.height : r.width;
            for (int u = 0; u < length; u += M)
            {
                int run = 0;
                while (run < ProgramPlanner.RoomSide && In(way.x > 0 ? r.xMax + run : way.x < 0 ? r.xMin - 1 - run : r.xMin + u, way.y > 0 ? r.yMax + run : way.y < 0 ? r.yMin - 1 - run : r.yMin + u)) run++;
                if (run > 0 && run < ProgramPlanner.RoomSide) return true;
            }
            return false;
        }

        /// <summary>The shafts of a zoned floor: sealed cells, nobody's room (<see cref="CellKind.Pocket"/>).</summary>
        internal static void Seal(PlanContext c, int f)
        {
            foreach (var core in c.LiftCores)
                foreach (var p in core.Shafts.allPositionsWithin) c.Plan.Set(f, p.x, p.y, CellKind.Pocket, -1);
        }

        /// <summary>Every landing has a doorway into a corridor, the lobby or a stair hall: none is reached only through a ward or a kitchen.</summary>
        internal static bool LandingsOpen(HousePlan plan)
        {
            foreach (var lift in plan.Openings)
            {
                if (lift.Kind != EdgeType.Lift) continue;
                var shaft = plan.Walls[lift.Wall];
                int landing = Mathf.Max(shaft.RoomA, shaft.RoomB);
                bool open = plan.Rooms[landing].Type == RoomType.Corridor;
                foreach (var o in plan.Openings)
                {
                    if (open) break;
                    var w = plan.Walls[o.Wall];
                    if (o.Kind is not (EdgeType.Door or EdgeType.Open) || w.RoomA != landing && w.RoomB != landing) continue;
                    int other = w.RoomA == landing ? w.RoomB : w.RoomA;
                    open = other >= 0 && RoomTraits.Circulation(plan.Rooms[other].Type);
                }
                if (!open) return false;
            }
            return true;
        }

        /// <summary>The lifts' doorways on every floor from the street's: in the wall of each well onto its landing.</summary>
        internal static void Doorways(PlanContext c)
        {
            var plan = c.Plan;
            foreach (var lift in plan.Lifts)
            {
                var well = lift.Well;
                var door = new Vector2(lift.Out.x > 0 ? well.xMax : lift.Out.x < 0 ? well.xMin : well.center.x, lift.Out.y > 0 ? well.yMax : lift.Out.y < 0 ? well.yMin : well.center.y) * HousePlan.Res;
                for (int i = 0; i < plan.Walls.Count; i++)
                {
                    var w = plan.Walls[i];
                    if (w.Exterior || w.Shaped || w.Floor < c.Ground || (w.RoomA >= 0) == (w.RoomB >= 0)) continue; // (not in the basement)
                    if (plan.Rooms[Mathf.Max(w.RoomA, w.RoomB)].Type is not (RoomType.Corridor or RoomType.Hall)) continue;
                    float at = Vector2.Dot(door - w.A, w.Dir), half = LevelMetrics.LiftDoorWidth / 2f;
                    if ((w.At(at) - door).magnitude > 0.01f || at < half || at > w.Length - half) continue;
                    plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Lift, At = at, Width = LevelMetrics.LiftDoorWidth });
                }
            }
        }
    }
}
