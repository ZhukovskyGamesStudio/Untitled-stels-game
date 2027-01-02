using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>
    /// The floor plan of a house (pure: seed in, <see cref="HousePlan"/> out), the way an architect works, top down:
    /// the mass of the building (a bar, L, T, U, a courtyard, H — with annexes), the lobby at the facade and the stair
    /// halls, corridor spines along the wings, rooms cut from what is left (recursive splits to sizes of every kind,
    /// some merged into L/T shapes), rooms that rise through two or three storeys (atriums with galleries), shaped
    /// corners (cut, rounded, rotundas, octagons), then the walls from the raster and the doorways: a spanning tree
    /// from the lobby / the stairs (every room reachable), extra doors for loops, open passages, vents and slots.
    /// Every step draws from its own stream (<see cref="LevelRandom.Mix"/>), so tuning one does not reshuffle the rest.
    /// It runs the steps over one <see cref="PlanContext"/>; each step is its own planner (<see cref="LobbyPlanner"/>,
    /// <see cref="FloorZoner"/>, <see cref="RoomTyper"/>, <see cref="RoomShaper"/>, <see cref="OpeningPlanner"/>…).
    /// </summary>
    public static class PlanGenerator
    {
        /// <summary>Raster cells per metre.</summary>
        internal const int M = 2;

        internal const int MinSide = 3 * M;        // narrowest room

        internal const int StairHole = 4 * M;      // the stair and its hole (StairSize)

        internal const float DoorMargin = 0.9f;    // between a doorway and a corner / another opening / where the next wall continues

        internal const double SecondDoorChance = 0.85; // a plan of islands: a room with the corridor on two sides has a door on each

        public sealed class Output
        {
            public HousePlan Plan;
            public int Lobby;
            public readonly List<Stair> Stairs = new();
            /// <summary>The footprint parts (wings) the building was made of, in metres.</summary>
            public readonly List<RectInt> Wings = new();
            public string Mass;
            /// <summary>
            /// How the house is laid out, by name: a scheme of blocks ("streets", "hub", "racetrack", "court", "grid", "sheds",
            /// "axis"), "linked" pavilions, "garage", "apartments", "shaft" (the final house), or "wings" with a spine each (the rooms test).
            /// </summary>
            internal string Scheme;
            /// <summary>Rooms no doorway, open passage or staircase leads to (0 for a good plan).</summary>
            internal int Unreached;
        }

        /// <summary>A house of about <paramref name="area"/> m² of rooms per floor (its program drawn here: no storage room).</summary>
        public static Output Generate(int seed, int floors, float area, BuildingSettings b) =>
            Generate(seed, floors, RoomProgram.Make(seed, floors, area * RoomShareOfArea, b, false), b);

        /// <summary>
        /// The plan of a house that has the rooms of <paramref name="program"/>: the building is sized for them, every room
        /// gets a place of at least its type's smallest size and keeps its type.
        /// </summary>
        public static Output Generate(int seed, int floors, RoomProgram program, BuildingSettings b)
        {
            var c = new PlanContext { Seed = seed, Floors = Mathf.Max(1, floors), B = b, Program = program };
            foreach (var list in program.Floors) for (int i = 0; i < list.Count; i++) { var r = list[i]; r.Block = -1; list[i] = r; }
            return Build(c, ProgramPlanner.FootprintArea(program, b));
        }

        /// <summary>Of a floor's area, the share that is rooms (the rest: corridors, the lobby, the stair halls).</summary>
        public const float RoomShareOfArea = 0.75f;

        static Output Build(PlanContext c, float area)
        {
            var b = c.B;
            var program = c.Program;
            var o = new Output();
            // first of all: does this house have corridors between its rooms? Then the links and corridor lengths come
            // first and the blocks are placed to fit them (PlanGenerator.Linked), one block per room; otherwise one mass
            // cut into the rooms
            List<RectInt> wings = null;
            var linkRng = c.Rng(0x11CC);
            if (!b.Garage && !b.Hospital && !b.Station && !b.Apartments && !b.Final && b.LinkedChance > 0f && linkRng.NextDouble() < b.LinkedChance)
            {
                var (sizes, storage) = ProgramPlanner.LinkedSizes(linkRng, c);
                c.Linked = LinkedPlanner.Linked(linkRng, sizes, storage, c.Floors, b);
                if (c.Linked == null) foreach (var list in program.Floors) for (int i = 0; i < list.Count; i++) { var r = list[i]; r.Block = -1; list[i] = r; }
                if (c.Linked != null)
                {
                    wings = new List<RectInt>(c.Linked.Blocks);
                    wings.AddRange(c.Linked.Corridors);
                    o.Mass = "linked";
                }
            }
            // an office laid out blocks first (not the test house of every room type: its program is its plan)
            bool officeBlocks = wings == null && !b.Garage && !b.Hospital && !b.Station && !b.Apartments && !b.Final && !b.EveryRoomType
                && c.Rng(0xB0FF).NextDouble() < b.BlocksChance;
            wings ??= b.Final ? FinalPlanner.Mass(c, c.Rng(0xA55), out o.Mass)
                : b.Garage ? GaragePlanner.GarageMass(c, c.Rng(0xA55), area, out o.Mass)
                : b.Hospital || b.Station ? BlockMassPlanner.BlockMass(c, c.Rng(0xA55), area, b.Station, out o.Mass)
                : b.Apartments ? ApartmentPlanner.ApartmentsMass(c, c.Rng(0xA55), out o.Mass)
                : officeBlocks ? BlockMassPlanner.OfficeMass(c, c.Rng(0xA55), area, b, out o.Mass)
                : Mass(c.Rng(0xA55), area, b, out o.Mass);
            foreach (var w in wings) o.Wings.Add(w);
            int maxX = 0, maxZ = 0;
            foreach (var w in wings) { maxX = Mathf.Max(maxX, w.xMax); maxZ = Mathf.Max(maxZ, w.yMax); }
            c.Plan = new HousePlan(c.Floors, maxX * M, maxZ * M) { Ground = c.Ground };
            c.Footprint = new bool[maxX * M, maxZ * M];
            if (c.Linked != null)
            {
                foreach (var r in c.Linked.Blocks) c.LinkBlocks.Add(new RectInt(r.x * M, r.y * M, r.width * M, r.height * M));
                foreach (var r in c.Linked.Corridors) c.LinkCorridors.Add(new RectInt(r.x * M, r.y * M, r.width * M, r.height * M));
            }
            foreach (var w in wings)
            {
                var cw = new RectInt(w.x * M, w.y * M, w.width * M, w.height * M);
                c.Wings.Add(cw);
                for (int x = cw.xMin; x < cw.xMax; x++)
                    for (int z = cw.yMin; z < cw.yMax; z++) c.Footprint[x, z] = true;
            }
            CarveCourtyards(c, wings);

            if (c.Final != null) FinalPlanner.Reserve(c);
            else if (c.Garage != null) GaragePlanner.ReserveGarage(c);
            else if (c.Apartments != null) ApartmentPlanner.ReserveApartments(c);
            else
            {
                LobbyPlanner.ReserveLobby(c);
                LobbyPlanner.ReserveHalls(c);
                LiftPlanner.Reserve(c);
                if (c.Blocks != null) BlockPlanner.PlanBlocks(c);
            }
            for (int f = 0; f < c.Floors; f++)
            {
                FloorZoner.ZoneFloor(c, f);
                LiftPlanner.Seal(c, f);
            }
            RiserPlanner.Reserve(c); // (the sloped ducts between storeys: their sealed strips before the walls)
            o.Scheme = c.Final != null ? "shaft" : c.Linked != null ? "linked" : c.Garage != null ? "garage" : c.Apartments != null ? "apartments"
                : c.Blocks != null ? c.Blocks.Scheme.ToString().ToLowerInvariant() : "wings";
            var plan = c.Plan;
            RoomTyper.SortStairRooms(c);
            RoomTyper.Galleries(c);
            if (c.Garage != null) GaragePlanner.GarageGalleries(c);
            plan.DeriveWalls((f, voidRoom, other) => c.Galleries.TryGetValue((f, voidRoom, other), out var g) && g);
            o.Plan = plan;
            o.Lobby = plan.IdAt(c.Ground, c.Lobby.xMin + c.Lobby.width / 2, c.Lobby.yMin + c.Lobby.height / 2);

            for (int i = 0; i < c.Halls.Count; i++)
            {
                var (f, hall, corner) = c.Halls[i];
                var origin = new Vector2((corner.x > 0 ? hall.xMax : hall.xMin) / (float)M, (corner.y > 0 ? hall.yMax : hall.yMin) / (float)M);
                // its own stream: which wall the flights run along (the apartment block: from the back wall, one above the other)
                bool stacked = c.Apartments != null;
                bool flip = stacked || c.Rng(0x57F, i).Next(2) == 1;
                o.Stairs.Add(new Stair { Floor = f, Origin = origin, Corner = corner, Flip = flip, Stacked = stacked, Room = c.StairRooms[2 * i], RoomAbove = c.StairRooms[2 * i + 1] });
            }
            // rooms with a staircase: their centre (patrols, views, spawns) off the stair and its approach
            var avoid = new List<(int floor, Rect area)>();
            foreach (var s in o.Stairs)
            {
                avoid.Add((s.Floor, StairHoles.StairArea(s, 1.4f)));
                avoid.Add((s.Floor + 1, StairHoles.StairArea(s, 1.4f)));
            }
            foreach (var r in plan.Rooms)
                foreach (var (floor, zone) in avoid)
                    if (floor == r.Floor && zone.Contains(new Vector2(r.Center.x, r.Center.z))) { RoomShaper.Summarize(plan, r, avoid); break; }
            for (int attempt = 0; attempt < 4; attempt++)
            {
                OpeningPlanner.Openings(c, o);
                var lost = OpeningPlanner.Unreached(plan, o);
                if (lost.Count == 0) break;
                // rooms sealed off behind pockets: square up the corners of the rooms whose pockets touch them
                var unshape = new HashSet<int>();
                foreach (int r in lost)
                    for (int x = 0; x < plan.NX; x++)
                        for (int z = 0; z < plan.NZ; z++)
                        {
                            int f = plan.Rooms[r].Floor;
                            if (plan.KindAt(f, x, z) != CellKind.Room || plan.IdAt(f, x, z) != r) continue;
                            foreach (var d in FloorZoner.Dirs4)
                                if (plan.KindAt(f, x + d.x, z + d.y) == CellKind.Pocket && plan.IdAt(f, x + d.x, z + d.y) >= 0) unshape.Add(plan.IdAt(f, x + d.x, z + d.y)); // (a shaft is nobody's pocket)
                        }
                if (unshape.Count == 0) break;
                foreach (int r in unshape) RoomShaper.Unshape(plan, plan.Rooms[r]);
                plan.Openings.Clear();
                plan.DeriveWalls((f, voidRoom, other) => c.Galleries.TryGetValue((f, voidRoom, other), out var g) && g);
            }
            OpeningPlanner.Depths(plan, o);
            o.Unreached = OpeningPlanner.Unreached(plan, o).Count;
            return o;
        }

        /// <summary>
        /// The wings of the building in metres (x, z from 0): a bar, an L, a T, a U, a courtyard or an H, sized to the
        /// floor area, plus sometimes an annex sticking out. Wings overlap where they meet. Public for the tests: the
        /// variety of masses is a property of this function alone.
        /// </summary>
        public static List<RectInt> Mass(System.Random rng, float area, out string kind) => Mass(rng, area, new BuildingSettings(), out kind);

        /// <summary>The mass with the weights of kinds and the annex chance of these settings (the rooms test: a bar only).</summary>
        public static List<RectInt> Mass(System.Random rng, float area, BuildingSettings b, out string kind)
        {
            var list = new List<RectInt>();
            int Even(float v) => Mathf.Max(2, Mathf.RoundToInt(v / 2f) * 2);
            int ww = Even(Mathf.Clamp(Mathf.Sqrt(area) / 2.1f, 12f, 22f) + (float)rng.NextDouble() * 4f - 2f); // wing depth
            string[] kinds = { "bar", "L", "T", "U", "courtyard", "H" };
            int[] weights = b.MassWeights is { Length: 6 } && System.Array.Exists(b.MassWeights, x => x > 0) ? b.MassWeights
                          : area < 1100f ? new[] { 35, 35, 25, 5, 0, 0 } : area < 1800f ? new[] { 18, 26, 22, 18, 8, 8 } : new[] { 10, 18, 18, 20, 18, 16 };
            int total = 0;
            foreach (var w in weights) total += w;
            int roll = rng.Next(total), pick = 0;
            while (roll >= weights[pick]) roll -= weights[pick++];
            kind = kinds[pick];
            switch (pick)
            {
                case 0:
                {
                    float aspect = 1f + (float)rng.NextDouble() * 0.9f;
                    int w = Even(Mathf.Sqrt(area * aspect)), d = Even(area / w);
                    list.Add(new RectInt(0, 0, w, Mathf.Max(12, d)));
                    break;
                }
                case 1: // L: a long bar and an arm at one end
                {
                    float k = 0.55f + (float)rng.NextDouble() * 0.35f; // arm length / bar length
                    int len = Even(Mathf.Max(ww * 1.5f, (area / ww + ww) / (1f + k)));
                    int arm = Even(Mathf.Max(ww + 6, len * k));
                    list.Add(new RectInt(0, 0, len, ww));
                    list.Add(new RectInt(rng.Next(2) == 0 ? 0 : len - ww, 0, ww, arm));
                    break;
                }
                case 2: // T: a bar and a stem from its middle
                {
                    int len = Even(Mathf.Max(ww * 2f, area / ww * 0.6f));
                    int stem = Even(Mathf.Max(ww, (area - len * ww) / ww));
                    int x = Even((len - ww) / 2f);
                    list.Add(new RectInt(0, stem, len, ww));
                    list.Add(new RectInt(x, 0, ww, stem + 2));
                    break;
                }
                case 3: // U: a bar and two arms
                {
                    int len = Even(Mathf.Max(ww * 2.6f, area / ww * 0.5f));
                    int arm = Even(Mathf.Max(ww + 4, (area - len * ww) / (2f * ww) + ww));
                    list.Add(new RectInt(0, 0, len, ww));
                    list.Add(new RectInt(0, 0, ww, arm));
                    list.Add(new RectInt(len - ww, 0, ww, arm));
                    break;
                }
                case 4: // courtyard: a ring of four wings around an open yard
                {
                    int side = Even(area / (4f * ww) + ww);
                    int depth = Even(side * (0.8f + (float)rng.NextDouble() * 0.4f));
                    side = Mathf.Max(side, 2 * ww + 8);
                    depth = Mathf.Max(depth, 2 * ww + 8);
                    list.Add(new RectInt(0, 0, side, ww));
                    list.Add(new RectInt(0, depth - ww, side, ww));
                    list.Add(new RectInt(0, 0, ww, depth));
                    list.Add(new RectInt(side - ww, 0, ww, depth));
                    break;
                }
                default: // H: two bars and a bridge
                {
                    int len = Even(Mathf.Max(ww * 2f, area / (2.4f * ww)));
                    int gap = Even(Mathf.Max(8f, ww * 0.8f));
                    list.Add(new RectInt(0, 0, ww, len));
                    list.Add(new RectInt(ww + gap, 0, ww, len));
                    int bz = Even((len - ww) / 2f);
                    list.Add(new RectInt(ww - 2, bz, gap + 4, ww));
                    break;
                }
            }
            // An annex: a smaller block sticking out of a wing (a bay, a pavilion).
            if (rng.NextDouble() < b.AnnexChance)
            {
                var host = list[rng.Next(list.Count)];
                int w = Even(8 + rng.Next(8)), d = Even(6 + rng.Next(6));
                bool alongX = rng.Next(2) == 0;
                int pos = alongX ? host.x + rng.Next(Mathf.Max(1, host.width - w)) : host.y + rng.Next(Mathf.Max(1, host.height - w));
                pos = Mathf.RoundToInt(pos / 2f) * 2;
                list.Add(alongX
                    ? new RectInt(pos, host.yMax - 2, w, d + 2)
                    : new RectInt(host.xMax - 2, pos, d + 2, w));
            }
            // Shift to x, z ≥ 0.
            int minX = int.MaxValue, minZ = int.MaxValue;
            foreach (var r in list) { minX = Mathf.Min(minX, r.xMin); minZ = Mathf.Min(minZ, r.yMin); }
            for (int i = 0; i < list.Count; i++) list[i] = new RectInt(list[i].x - minX, list[i].y - minZ, list[i].width, list[i].height);
            return list;
        }

        /// <summary>The yard of a courtyard building stays outside even where wings overlap around it (nothing to do: wings never cover it).</summary>
        static void CarveCourtyards(PlanContext c, List<RectInt> wings) { }
    }
}
