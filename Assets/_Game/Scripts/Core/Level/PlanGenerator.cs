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
    /// </summary>
    public static partial class PlanGenerator
    {
        /// <summary>Raster cells per metre.</summary>
        internal const int M = 2;
        const int MinSide = 3 * M;        // narrowest room
        const int StairHole = 4 * M;      // the stair and its hole (StairSize)
        const float DoorMargin = 0.9f;    // between a doorway and a corner / another opening / where the next wall continues
        const double SecondDoorChance = 0.85; // a plan of islands: a room with the corridor on two sides has a door on each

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
            /// "axis"), "linked" pavilions, "garage", "apartments", or "wings" with a spine each (the rooms test).
            /// </summary>
            public string Scheme;
            /// <summary>Rooms no doorway, open passage or staircase leads to (0 for a good plan).</summary>
            public int Unreached;
        }

        internal sealed class Ctx
        {
            public int Seed, Floors;
            public BuildingSettings B;
            public HousePlan Plan;
            public bool[,] Footprint;                // [x, z] cells inside the building
            public readonly List<RectInt> Wings = new(); // cells
            public RectInt Lobby;                    // cells, ground floor
            public readonly List<(int floor, RectInt hall, Vector2Int corner)> Halls = new(); // stair from floor to floor + 1
            public readonly Dictionary<(int, int, int), bool> Galleries = new();
            public readonly List<int> StairRooms = new();  // per hall: room on the lower floor, then on the upper
            public LinkedMass Linked;                       // a house of blocks joined by corridors (null: one mass)
            public GarageLayout Garage;                     // the auto repair shop's parts (null: any other house)
            public BlockPlan Blocks;                        // a building of blocks and corridors between them (the hospital, the station, the offices)
            public ApartmentLayout Apartments;              // the apartment block's landing and bands (null: any other house)
            public RoomProgram Program;                     // the rooms the house is to have (decided first)
            public RectInt? LobbyWant;                      // cells: where the plan wants its lobby (a court's entrance, an axis)
            public readonly List<RectInt> KeepClear = new();     // cells: no lobby or stair hall here (a court and its gallery, an axis)
            public readonly HashSet<int> CourtRooms = new();     // plan rooms: the courts (their galleries are always open)
            public readonly List<RectInt> LinkBlocks = new();    // cells
            public readonly List<RectInt> LinkCorridors = new(); // cells
            public System.Random Rng(int channel, int k = 0) => new(LevelRandom.Mix(Seed, channel, k));
            /// <summary>The floor being zoned: which sides of a rectangle (W, E, S, N) lie on a corridor, hall or lobby.</summary>
            public System.Func<RectInt, bool[]> Front;
        }

        /// <summary>A house of about <paramref name="area"/> m² of rooms per floor (its program drawn here: no storage room).</summary>
        public static Output Generate(int seed, int floors, float area, BuildingSettings b) =>
            Generate(seed, floors, RoomProgram.Make(seed, floors, area * RoomShareOfArea, b, false), b);

        /// <summary>Of a floor's area, the share that is rooms (the rest: corridors, the lobby, the stair halls).</summary>
        public const float RoomShareOfArea = 0.75f;

        /// <summary>
        /// The plan of a house that has the rooms of <paramref name="program"/>: the building is sized for them, every room
        /// gets a place of at least its type's smallest size and keeps its type.
        /// </summary>
        public static Output Generate(int seed, int floors, RoomProgram program, BuildingSettings b)
        {
            var c = new Ctx { Seed = seed, Floors = Mathf.Max(1, floors), B = b, Program = program };
            foreach (var list in program.Floors) for (int i = 0; i < list.Count; i++) { var r = list[i]; r.Block = -1; list[i] = r; }
            return Build(c, FootprintArea(program, b));
        }

        static Output Build(Ctx c, float area)
        {
            var b = c.B;
            var program = c.Program;
            var o = new Output();
            // first of all: does this house have corridors between its rooms? Then the links and corridor lengths come
            // first and the blocks are placed to fit them (PlanGenerator.Linked), one block per room; otherwise one mass
            // cut into the rooms
            List<RectInt> wings = null;
            var linkRng = c.Rng(0x11CC);
            if (!b.Garage && !b.Hospital && !b.Station && !b.Apartments && b.LinkedChance > 0f && linkRng.NextDouble() < b.LinkedChance)
            {
                var (sizes, storage) = LinkedSizes(linkRng, c);
                c.Linked = Linked(linkRng, sizes, storage, c.Floors, b);
                if (c.Linked == null) foreach (var list in program.Floors) for (int i = 0; i < list.Count; i++) { var r = list[i]; r.Block = -1; list[i] = r; }
                if (c.Linked != null)
                {
                    wings = new List<RectInt>(c.Linked.Blocks);
                    wings.AddRange(c.Linked.Corridors);
                    o.Mass = "linked";
                }
            }
            // an office laid out blocks first (not the test house of every room type: its program is its plan)
            bool officeBlocks = wings == null && !b.Garage && !b.Hospital && !b.Station && !b.Apartments && !b.EveryRoomType
                && c.Rng(0xB0FF).NextDouble() < b.BlocksChance;
            wings ??= b.Garage ? GarageMass(c, c.Rng(0xA55), area, out o.Mass)
                : b.Hospital || b.Station ? BlockMass(c, c.Rng(0xA55), area, b.Station, out o.Mass)
                : b.Apartments ? ApartmentsMass(c, c.Rng(0xA55), out o.Mass)
                : officeBlocks ? OfficeMass(c, c.Rng(0xA55), area, b, out o.Mass)
                : Mass(c.Rng(0xA55), area, b, out o.Mass);
            foreach (var w in wings) o.Wings.Add(w);
            int maxX = 0, maxZ = 0;
            foreach (var w in wings) { maxX = Mathf.Max(maxX, w.xMax); maxZ = Mathf.Max(maxZ, w.yMax); }
            c.Plan = new HousePlan(c.Floors, maxX * M, maxZ * M);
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

            if (c.Garage != null) ReserveGarage(c);
            else if (c.Apartments != null) ReserveApartments(c);
            else
            {
                ReserveLobby(c);
                ReserveHalls(c);
                if (c.Blocks != null) PlanBlocks(c);
            }
            for (int f = 0; f < c.Floors; f++) ZoneFloor(c, f);
            o.Scheme = c.Linked != null ? "linked" : c.Garage != null ? "garage" : c.Apartments != null ? "apartments"
                : c.Blocks != null ? c.Blocks.Scheme.ToString().ToLowerInvariant() : "wings";
            var plan = c.Plan;
            SortStairRooms(c);
            Galleries(c);
            if (c.Garage != null) GarageGalleries(c);
            plan.DeriveWalls((f, voidRoom, other) => c.Galleries.TryGetValue((f, voidRoom, other), out var g) && g);
            o.Plan = plan;
            o.Lobby = plan.IdAt(0, c.Lobby.xMin + c.Lobby.width / 2, c.Lobby.yMin + c.Lobby.height / 2);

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
                avoid.Add((s.Floor, StairArea(s, 1.4f)));
                avoid.Add((s.Floor + 1, StairArea(s, 1.4f)));
            }
            foreach (var r in plan.Rooms)
                foreach (var (floor, zone) in avoid)
                    if (floor == r.Floor && zone.Contains(new Vector2(r.Center.x, r.Center.z))) { Summarize(plan, r, avoid); break; }
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Openings(c, o);
                var lost = Unreached(plan, o);
                if (lost.Count == 0) break;
                // rooms sealed off behind pockets: square up the corners of the rooms whose pockets touch them
                var unshape = new HashSet<int>();
                foreach (int r in lost)
                    for (int x = 0; x < plan.NX; x++)
                        for (int z = 0; z < plan.NZ; z++)
                        {
                            int f = plan.Rooms[r].Floor;
                            if (plan.KindAt(f, x, z) != CellKind.Room || plan.IdAt(f, x, z) != r) continue;
                            foreach (var d in Dirs4)
                                if (plan.KindAt(f, x + d.x, z + d.y) == CellKind.Pocket && plan.IdAt(f, x + d.x, z + d.y) >= 0) unshape.Add(plan.IdAt(f, x + d.x, z + d.y)); // (a shaft is nobody's pocket)
                        }
                if (unshape.Count == 0) break;
                foreach (int r in unshape) Unshape(plan, plan.Rooms[r]);
                plan.Openings.Clear();
                plan.DeriveWalls((f, voidRoom, other) => c.Galleries.TryGetValue((f, voidRoom, other), out var g) && g);
            }
            Depths(plan, o);
            o.Unreached = Unreached(plan, o).Count;
            return o;
        }

        // ------------------------------------------------------------------ the mass of the building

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
        static void CarveCourtyards(Ctx c, List<RectInt> wings) { }

        // ------------------------------------------------------------------ reserved rooms

        /// <summary>The lobby: a room at the facade on the ground floor, the hatch in its middle.</summary>
        static void ReserveLobby(Ctx c)
        {
            if (c.Linked != null) { c.Lobby = c.LinkBlocks[0]; return; } // a linked house: the first block is the lobby
            if (c.LobbyWant is RectInt want && Inside(c, want) && TouchesOutside(c, want)) { c.Lobby = want; return; }
            var rng = c.Rng(0x10B);
            for (int attempt = 0; attempt < 200; attempt++)
            {
                int w = (8 + rng.Next(5)) * M, d = (8 + rng.Next(4)) * M;
                var wing = c.Wings[rng.Next(c.Wings.Count)];
                if (wing.width < w || wing.height < d) continue;
                int x = wing.xMin + rng.Next(wing.width - w + 1), z = wing.yMin + rng.Next(wing.height - d + 1);
                // pushed to a facade side of its wing
                switch (rng.Next(4))
                {
                    case 0: x = wing.xMin; break;
                    case 1: x = wing.xMax - w; break;
                    case 2: z = wing.yMin; break;
                    default: z = wing.yMax - d; break;
                }
                var r = new RectInt(x / M * M, z / M * M, w, d);
                if (!Inside(c, r) || !TouchesOutside(c, r) || Kept(c, r)) continue;
                c.Lobby = Snug(c, r);
                if (Kept(c, c.Lobby)) c.Lobby = r;
                return;
            }
            c.Lobby = new RectInt(0, 0, 8 * M, 8 * M);
        }

        /// <summary>One stair hall per pair of floors: the same rectangle on both, the stair in one of its corners.</summary>
        static void ReserveHalls(Ctx c)
        {
            var rng = c.Rng(0x57A);
            if (c.Linked != null)
            {
                // a linked house: the stair halls are blocks of their own, the stair in a corner on the yard
                for (int f = 0; f < c.Floors - 1 && f < c.Linked.Halls.Count; f++)
                {
                    var r = c.LinkBlocks[c.Linked.Halls[f]];
                    // the corner farthest from what joins the hall (a corridor or a block): the stair must not stand in the way in
                    var corner = new Vector2Int(1, 1);
                    int best = int.MaxValue;
                    foreach (var cand in new[] { new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(1, 1) })
                    {
                        int joined = JoinedNear(c, r, cand, StairHole + M);
                        if (joined < best || (joined == best && rng.Next(2) == 0)) { best = joined; corner = cand; }
                    }
                    c.Halls.Add((f, r, corner));
                }
                return;
            }
            // the stairs make a core, as in a real building: each next stair hall as close to the one below as the halls allow,
            // the first one near the lobby (a few valid places drawn, the nearest taken)
            for (int f = 0; f < c.Floors - 1; f++)
            {
                var found = new List<(RectInt hall, Vector2Int corner)>();
                for (int attempt = 0; attempt < 400 && found.Count < CoreCandidates; attempt++)
                {
                    int w = (6 + rng.Next(3)) * M, d = (6 + rng.Next(3)) * M;
                    var wing = c.Wings[rng.Next(c.Wings.Count)];
                    if (wing.width < w || wing.height < d) continue;
                    var r = new RectInt(wing.xMin + rng.Next(wing.width - w + 1) / M * M, wing.yMin + rng.Next(wing.height - d + 1) / M * M, w, d);
                    if (!Inside(c, r) || Kept(c, r)) continue;
                    if (f == 0 && Grow(c.Lobby, 2 * M).Overlaps(r)) continue;
                    if (HallClash(c, f, r)) continue;
                    if (!Kept(c, Snug(c, r))) r = Snug(c, r);
                    // the stair goes into the corner whose walls face the outside (or are the fewest doors lost)
                    var corner = new Vector2Int(rng.Next(2) == 0 ? -1 : 1, rng.Next(2) == 0 ? -1 : 1);
                    int bestOut = -1;
                    foreach (var cand in new[] { new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(1, 1) })
                    {
                        int outside = (SideOutside(c, r, cand.x, 0) ? 1 : 0) + (SideOutside(c, r, 0, cand.y) ? 1 : 0);
                        if (outside > bestOut || (outside == bestOut && rng.Next(2) == 0)) { bestOut = outside; corner = cand; }
                    }
                    if ((f == 0 && Grow(c.Lobby, 2 * M).Overlaps(r)) || HallClash(c, f, r)) continue;
                    found.Add((r, corner));
                }
                if (found.Count == 0) continue;
                var anchor = f == 0 ? c.Lobby.center : c.Halls.Count > 0 ? c.Halls[c.Halls.Count - 1].hall.center : c.Lobby.center;
                int pick = 0;
                float best = float.MaxValue;
                for (int i = 0; i < found.Count; i++)
                {
                    float d = (found[i].hall.center - anchor).magnitude + (float)rng.NextDouble() * 2f * M; // a little play
                    if (d < best) { best = d; pick = i; }
                }
                c.Halls.Add((f, found[pick].hall, found[pick].corner));
            }
        }

        /// <summary>
        /// A stair hall here would clash with the halls of the floors next to it: overlap one, or leave a strip narrower than a
        /// room between them (it could only become a sliver of a room). Touching is fine: the stairs make one core.
        /// </summary>
        static bool HallClash(Ctx c, int f, RectInt r)
        {
            foreach (var h in c.Halls)
            {
                if (Mathf.Abs(h.floor - f) > 1) continue;
                if (h.hall.Overlaps(r)) return true;
                int gapX = Mathf.Max(r.xMin - h.hall.xMax, h.hall.xMin - r.xMax), gapZ = Mathf.Max(r.yMin - h.hall.yMax, h.hall.yMin - r.yMax);
                bool sideBySide = (gapX >= 0 && gapZ < 0) || (gapZ >= 0 && gapX < 0);
                int gap = Mathf.Max(gapX, gapZ);
                if (gap > 0 && gap < (sideBySide ? RoomSide : 2 * M)) return true;
            }
            return false;
        }

        /// <summary>Valid places drawn for a stair hall before the one nearest the core is taken.</summary>
        const int CoreCandidates = 12;

        static RectInt Grow(RectInt r, int k) => new(r.x - k, r.y - k, r.width + 2 * k, r.height + 2 * k);

        /// <summary>The rectangle (cells) lies on what the plan keeps clear of the lobby and the stair halls.</summary>
        static bool Kept(Ctx c, RectInt r)
        {
            foreach (var k in c.KeepClear) if (k.Overlaps(r)) return true;
            return false;
        }

        /// <summary>Building cells just outside a rectangle along the two sides of one corner, within <paramref name="reach"/> of it.</summary>
        static int JoinedNear(Ctx c, RectInt r, Vector2Int corner, int reach)
        {
            int n = 0;
            bool In(int x, int z) => x >= 0 && z >= 0 && x < c.Plan.NX && z < c.Plan.NZ && c.Footprint[x, z];
            int sx = corner.x > 0 ? r.xMax : r.xMin - 1, sz = corner.y > 0 ? r.yMax : r.yMin - 1;
            for (int k = 0; k < reach; k++)
            {
                int z = corner.y > 0 ? r.yMax - 1 - k : r.yMin + k;
                int x = corner.x > 0 ? r.xMax - 1 - k : r.xMin + k;
                if (z >= r.yMin && z < r.yMax && In(sx, z)) n++;
                if (x >= r.xMin && x < r.xMax && In(x, sz)) n++;
            }
            return n;
        }

        /// <summary>The side of a rectangle (dx or dz = ±1) lies on the facade along all of its length (a step beyond it too).</summary>
        static bool AllOutside(Ctx c, RectInt r, int dx, int dz)
        {
            bool Out(int x, int z) => x < 0 || z < 0 || x >= c.Plan.NX || z >= c.Plan.NZ || !c.Footprint[x, z];
            if (dx != 0)
            {
                int x = dx > 0 ? r.xMax : r.xMin - 1;
                for (int z = r.yMin - 1; z <= r.yMax; z++) if (!Out(x, z)) return false;
            }
            else
            {
                int z = dz > 0 ? r.yMax : r.yMin - 1;
                for (int x = r.xMin - 1; x <= r.xMax; x++) if (!Out(x, z)) return false;
            }
            return true;
        }

        /// <summary>The side of a rectangle (dx or dz = ±1) lies on the facade along most of its length.</summary>
        static bool SideOutside(Ctx c, RectInt r, int dx, int dz)
        {
            int n = 0, total = 0;
            if (dx != 0)
            {
                int x = dx > 0 ? r.xMax : r.xMin - 1;
                for (int z = r.yMin; z < r.yMax; z++) { total++; if (x < 0 || x >= c.Plan.NX || !c.Footprint[x, z]) n++; }
            }
            else
            {
                int z = dz > 0 ? r.yMax : r.yMin - 1;
                for (int x = r.xMin; x < r.xMax; x++) { total++; if (z < 0 || z >= c.Plan.NZ || !c.Footprint[x, z]) n++; }
            }
            return n * 2 > total;
        }

        /// <summary>
        /// A reserved room within 3 m of the facade reaches it: no strip too narrow for a room is left between them.
        /// </summary>
        static RectInt Snug(Ctx c, RectInt r)
        {
            int Gap(int dx, int dz)
            {
                // cells from the side of r outwards (along its middle) until the footprint ends
                int x = dx > 0 ? r.xMax : dx < 0 ? r.xMin - 1 : r.xMin + r.width / 2;
                int z = dz > 0 ? r.yMax : dz < 0 ? r.yMin - 1 : r.yMin + r.height / 2;
                int n = 0;
                while (x >= 0 && z >= 0 && x < c.Plan.NX && z < c.Plan.NZ && c.Footprint[x, z] && n < 7) { n++; x += dx; z += dz; }
                return n;
            }
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int g = Gap(dx, dz);
                if (g == 0 || g >= 6) continue;
                var grown = dx > 0 ? new RectInt(r.x, r.y, r.width + g, r.height) : dx < 0 ? new RectInt(r.x - g, r.y, r.width + g, r.height)
                          : dz > 0 ? new RectInt(r.x, r.y, r.width, r.height + g) : new RectInt(r.x, r.y - g, r.width, r.height + g);
                if (Inside(c, grown)) r = grown;
            }
            return r;
        }

        static bool Inside(Ctx c, RectInt r)
        {
            for (int x = r.xMin; x < r.xMax; x++)
                for (int z = r.yMin; z < r.yMax; z++)
                    if (x < 0 || z < 0 || x >= c.Plan.NX || z >= c.Plan.NZ || !c.Footprint[x, z]) return false;
            return true;
        }

        static bool TouchesOutside(Ctx c, RectInt r)
        {
            bool Out(int x, int z) => x < 0 || z < 0 || x >= c.Plan.NX || z >= c.Plan.NZ || !c.Footprint[x, z];
            for (int x = r.xMin; x < r.xMax; x++) if (Out(x, r.yMin - 1) || Out(x, r.yMax)) return true;
            for (int z = r.yMin; z < r.yMax; z++) if (Out(r.xMin - 1, z) || Out(r.xMax, z)) return true;
            return false;
        }
    }
}
