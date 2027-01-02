using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// Zoning one floor into regions: the spines, the utility corner, the linked buildings' rooms, the fitting rooms.
    /// </summary>
    internal static class FloorZoner
    {
        internal static void ZoneFloor(PlanContext c, int f)
        {
            var g = new FloorCells(c, f);
            if (c.Final != null)
            {
                FinalPlanner.Zone(c, f, g);
                return;
            }
            Reserved(c, f, g);
            if (c.Linked != null)
            {
                ZoneLinked(c, f, g.Regions, g.Owner, g.Claim);
                return;
            }
            if (c.Garage != null)
            {
                GaragePlanner.ZoneGarage(c, f, g.Regions, g.Owner, g.Claim);
                return;
            }
            if (c.Blocks != null)
            {
                BlockZoner.ZoneBlocks(c, f, g.Regions, g.Owner, g.Claim);
                return;
            }
            if (c.Apartments != null)
            {
                ApartmentPlanner.ZoneApartments(c, f, g.Regions, g.Owner, g.Claim);
                return;
            }
            var spine = new bool[g.NX, g.NZ];
            Spines(c, f, spine);
            CrossCorridors(c, f, spine);
            // Which sides of a rectangle face circulation (rooms are then cut to keep their door onto it, Treemap)
            c.Front = r => FrontOf(r, g.Owner, g.Regions, g.NX, g.NZ);
            Corridors(g, spine);
            Rooms(c, f, g);
        }

        /// <summary>
        /// Reserved rooms first: the plant room in the lobby's outer corner, the lobby, the stair halls (arriving from
        /// below, going up).
        /// </summary>
        static void Reserved(PlanContext c, int f, FloorCells g)
        {
            if (f == c.Ground)
            {
                if (UtilityCorner(c, c.Lobby) is RectInt plant)
                {
                    g.Claim(plant, new PlanRegion { Type = RoomType.Utility, Shape = RoomShape.Rect, Fixed = true, Typed = true });
                    // the lobby is the rest: an L of two rectangles
                    var lb = c.Lobby;
                    var parts = new List<RectInt>();
                    bool left = plant.xMin == lb.xMin, low = plant.yMin == lb.yMin;
                    parts.Add(left ? new RectInt(plant.xMax, lb.yMin, lb.xMax - plant.xMax, lb.height) : new RectInt(lb.xMin, lb.yMin, plant.xMin - lb.xMin, lb.height));
                    parts.Add(low ? new RectInt(plant.xMin, plant.yMax, plant.width, lb.yMax - plant.yMax) : new RectInt(plant.xMin, lb.yMin, plant.width, plant.yMin - lb.yMin));
                    g.ClaimAll(parts, new PlanRegion { Type = RoomType.Lobby, Shape = RoomShape.Rect, Fixed = true });
                }
                else g.Claim(c.Lobby, new PlanRegion { Type = RoomType.Lobby, Shape = RoomShape.Rect, Fixed = true });
            }
            for (int i = 0; i < c.Halls.Count; i++)
            {
                var h = c.Halls[i];
                if (h.floor == f || h.floor + 1 == f) g.Claim(h.hall, new PlanRegion { Type = RoomType.Hall, Shape = RoomShape.Hall, Fixed = true, Hall = i });
            }
            foreach (var core in c.LiftCores)
            {
                g.Claim(core.Landing, new PlanRegion { Type = RoomType.Hall, Shape = RoomShape.Hall, Fixed = true });
                foreach (var p in core.Shafts.allPositionsWithin) g.Owner[p.x, p.y] = -2; // (sealed once the floor is zoned: LiftPlanner.Seal)
            }
        }

        /// <summary>Corridor spines along the wings (some floors / wings are open plan).</summary>
        static void Spines(PlanContext c, int f, bool[,] spine)
        {
            var corridorRng = c.Rng(0xC0D, f);
            foreach (var wing in c.Wings)
            {
                int across = Mathf.Min(wing.width, wing.height), along = Mathf.Max(wing.width, wing.height);
                if (across < SingleLoaded * M || along < 10 * M || corridorRng.NextDouble() > c.B.CorridorChance) continue;
                int cw = (corridorRng.NextDouble() < 0.5 ? 5 : 6);          // 2.5 or 3 m
                bool alongX = wing.width >= wing.height;
                if (across < DoubleLoaded * M)
                {
                    // a narrow wing: one row of rooms with the corridor along its inner side (the rooms keep the windows);
                    // both sides on the facade: either
                    bool lowOut = alongX ? LobbyPlanner.SideOutside(c, wing, 0, -1) : LobbyPlanner.SideOutside(c, wing, -1, 0);
                    bool highOut = alongX ? LobbyPlanner.SideOutside(c, wing, 0, 1) : LobbyPlanner.SideOutside(c, wing, 1, 0);
                    bool atLow = lowOut != highOut ? !lowOut : corridorRng.Next(2) == 0;
                    MarkSpine(spine, wing, alongX, atLow ? 0 : across - cw, cw);
                    continue;
                }
                // Double-loaded: as in a real office, no room deeper than about 8 m from its corridor — a deep wing gets
                // several corridors, evenly spaced (a band of rooms between two of them opens onto either)
                int count = Mathf.Clamp(Mathf.CeilToInt(across / (float)(ModuleDepth * M)), 1, Mathf.Max(1, across / (2 * MinRoomDepth * M + cw)));
                float module = across / (float)count;
                for (int k = 0; k < count; k++)
                {
                    float jitter = ((float)corridorRng.NextDouble() - 0.5f) * M; // up to half a metre either way
                    int off = Mathf.Clamp(Mathf.RoundToInt(module * (k + 0.5f) - cw / 2f + jitter) / M * M, MinRoomDepth * M, across - cw - MinRoomDepth * M);
                    MarkSpine(spine, wing, alongX, off, cw);
                }
            }
        }

        /// <summary>
        /// Cross corridors: a passage across a wing, between the rooms on its two sides (the rooms test: a corridor joins two
        /// rooms instead of a spine lined with many).
        /// </summary>
        static void CrossCorridors(PlanContext c, int f, bool[,] spine)
        {
            var crossRng = c.Rng(0xC105, f);
            foreach (var wing in c.Wings)
            {
                int across = Mathf.Min(wing.width, wing.height), along = Mathf.Max(wing.width, wing.height);
                if (along < 18 * M || crossRng.NextDouble() >= c.B.CrossCorridorChance) continue;
                int cw = crossRng.NextDouble() < 0.5 ? 5 : 6;                   // 2.5 or 3 m
                bool alongX = wing.width >= wing.height;                        // the wing's long side
                // where it may go: rooms of a decent size on both sides (not at the very ends), and clear of the lobby and
                // the stair halls — a reserved room across it would join the two sides itself and cut it into a stub
                var spots = new List<int>();
                for (int off = Mathf.Max(MinSide * 2, along / 5) / M * M; off + cw <= along - Mathf.Max(MinSide * 2, along / 5); off += M)
                {
                    var strip = alongX ? new RectInt(wing.xMin + off, wing.yMin, cw, wing.height) : new RectInt(wing.xMin, wing.yMin + off, wing.width, cw);
                    bool clear = f != 0 || !strip.Overlaps(c.Lobby);
                    foreach (var h in c.Halls) if ((h.floor == f || h.floor + 1 == f) && strip.Overlaps(h.hall)) clear = false;
                    if (clear) spots.Add(off);
                }
                if (spots.Count == 0) continue;
                MarkSpine(spine, wing, !alongX, spots[crossRng.Next(spots.Count)], cw);
            }
        }

        /// <summary>
        /// Corridor cells → corridor regions (connected pieces); a scrap too small for a corridor is given back.
        /// </summary>
        static void Corridors(FloorCells g, bool[,] spine)
        {
            int nx = g.NX, nz = g.NZ;
            var owner = g.Owner;
            var regions = g.Regions;
            var seen = new bool[nx, nz];
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                {
                    if (!spine[x, z] || seen[x, z] || owner[x, z] != -1) continue;
                    var reg = new PlanRegion { Type = RoomType.Corridor, Shape = RoomShape.Corridor };
                    var q = new Queue<Vector2Int>();
                    q.Enqueue(new Vector2Int(x, z));
                    seen[x, z] = true;
                    int id = regions.Count;
                    while (q.Count > 0)
                    {
                        var p = q.Dequeue();
                        owner[p.x, p.y] = id;
                        reg.Cells.Add(p);
                        foreach (var d in Dirs4)
                        {
                            var n = p + d;
                            if (n.x < 0 || n.y < 0 || n.x >= nx || n.y >= nz || seen[n.x, n.y] || !spine[n.x, n.y] || owner[n.x, n.y] != -1) continue;
                            seen[n.x, n.y] = true;
                            q.Enqueue(n);
                        }
                    }
                    var cb = RegionGrid.BoundsOf(reg.Cells);
                    if (reg.Cells.Count < 6 * M * M || Mathf.Min(cb.width, cb.height) < 5) { foreach (var p in reg.Cells) owner[p.x, p.y] = -1; continue; }
                    regions.Add(reg);
                }

        }

        /// <summary>
        /// What is left: rectangles, cut into the program's rooms of this floor, cleaned up, merged and typed.
        /// </summary>
        static void Rooms(PlanContext c, int f, FloorCells g)
        {
            int nx = g.NX, nz = g.NZ;
            var owner = g.Owner;
            var regions = g.Regions;
            ProgramPlanner.Fill(c, f, RegionGrid.Rectangles(owner, nx, nz), g.Claim, c.Rng(0x5D1, f));

            RegionGrid.Cleanup(regions, owner, nx, nz);
            RegionGrid.Merge(regions, owner, nx, nz, c.Rng(0x3E6, f));
            // slivers out, pieces apart, closets joined — until it settles (joining can leave a new neck)
            for (int settle = 0; settle < 4; settle++)
            {
                RegionGrid.Slim(regions, owner, nx, nz);
                RegionGrid.SplitDisconnected(regions, owner, nx, nz);
                RegionGrid.Cleanup(regions, owner, nx, nz);
            }
            RegionGrid.Slim(regions, owner, nx, nz);
            RegionGrid.SplitDisconnected(regions, owner, nx, nz);
            RoomTyper.AssignTypes(c, f, regions);
            RoomTyper.Atriums(c, f, regions, owner);
            RoomTyper.Commit(c, f, regions, owner);
        }

        internal static readonly Vector2Int[] Dirs4 = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        /// <summary>
        /// The plant room's size, cells (4 × 3.5 m: its door needs 3.6 m of wall): a drain stack, the cleanout, the hatch
        /// down to the street sewer.
        /// </summary>
        const int PlantW = 8, PlantD = 7;

        /// <summary>
        /// The plant room's place in the lobby's corner (cells), where the building's drain leaves for the street: the corner
        /// with the most outside walls (both, at a building's corner; else the facade side). Null when the lobby is too small
        /// to give it up.
        /// </summary>
        static RectInt? UtilityCorner(PlanContext c, RectInt lobby)
        {
            if (lobby.width < PlantW + 4 * M || lobby.height < PlantD + 3 * M) return null; // (the rest of the lobby at least 3 m across)
            RectInt? best = null;
            int bestOut = 0;
            foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
            {
                var r = new RectInt(sx < 0 ? lobby.xMin : lobby.xMax - PlantW, sz < 0 ? lobby.yMin : lobby.yMax - PlantD, PlantW, PlantD);
                int outside = (LobbyPlanner.SideOutside(c, r, sx, 0) ? 1 : 0) + (LobbyPlanner.SideOutside(c, r, 0, sz) ? 1 : 0);
                // a block of a linked house: its corridors come in at its sides — the plant room only where nothing touches it
                if (c.Linked != null && (!LobbyPlanner.AllOutside(c, r, sx, 0) || !LobbyPlanner.AllOutside(c, r, 0, sz))) continue;
                if (outside > bestOut) { bestOut = outside; best = r; }
            }
            if (best != null || c.Linked != null) return best;
            // a lobby that meets the outside only in short stretches (no side of a corner mostly outside): the corner with
            // the most outer wall along its two sides still takes it — the drain leaves through what there is
            int bestCells = 1;
            foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
            {
                var r = new RectInt(sx < 0 ? lobby.xMin : lobby.xMax - PlantW, sz < 0 ? lobby.yMin : lobby.yMax - PlantD, PlantW, PlantD);
                int cells = OutsideCells(c, r, sx, 0) + OutsideCells(c, r, 0, sz);
                if (cells > bestCells) { bestCells = cells; best = r; }
            }
            return best;
        }

        /// <summary>Cells along one side of <paramref name="r"/> that face the outside.</summary>
        static int OutsideCells(PlanContext c, RectInt r, int dx, int dz)
        {
            int n = 0;
            if (dx != 0)
            {
                int x = dx > 0 ? r.xMax : r.xMin - 1;
                for (int z = r.yMin; z < r.yMax; z++) if (x < 0 || x >= c.Plan.NX || !c.Footprint[x, z]) n++;
            }
            else
            {
                int z = dz > 0 ? r.yMax : r.yMin - 1;
                for (int x = r.xMin; x < r.xMax; x++) if (z < 0 || z >= c.Plan.NZ || !c.Footprint[x, z]) n++;
            }
            return n;
        }

        /// <summary>
        /// One floor of a linked house: every corridor is a corridor, every block a room (whole when it is inside the room
        /// area limits — the rooms test — otherwise cut into rooms like any wing); no spines, no merging across blocks.
        /// </summary>
        static void ZoneLinked(PlanContext c, int f, List<PlanRegion> regions, int[,] owner, System.Func<RectInt, PlanRegion, int> claim)
        {
            int nx = c.Plan.NX, nz = c.Plan.NZ;
            foreach (var r in c.LinkCorridors) claim(r, new PlanRegion { Type = RoomType.Corridor, Shape = RoomShape.Corridor });
            c.Front = r => FrontOf(r, owner, regions, nx, nz);
            // the ground floor: every block holds the rooms it was sized for. The floors above are cut the same way (the same
            // walls, so the same ways between blocks), their rooms of that floor's program put into the ground floor's places
            if (c.Program != null)
            {
                var pool = f == 0 ? null : new List<ProgramRoom>(c.Program.Floors[Mathf.Min(f, c.Program.Floors.Length - 1)]);
                pool?.Sort((a, b) => a.Required != b.Required ? (a.Required ? -1 : 1) : b.Area.CompareTo(a.Area));
                var rng = c.Rng(0x5D2, f);
                for (int k = 0; k < c.LinkBlocks.Count; k++)
                {
                    var rooms = c.Program.Floors[0].FindAll(r => r.Block == k);
                    if (rooms.Count == 0)
                    {
                        // the lobby's block (or a stair hall's on a floor it does not reach) above the ground: one room, as
                        // it is one room below
                        var blk = c.LinkBlocks[k];
                        if (f == 0 || owner[blk.x + blk.width / 2, blk.y + blk.height / 2] != -1) continue;
                        rooms.Add(new ProgramRoom { Type = RoomType.Office, Area = blk.width * blk.height / (float)(M * M), Block = k });
                    }
                    rooms.Sort((a, b) => b.Area.CompareTo(a.Area));
                    if (pool != null)
                        for (int i = 0; i < rooms.Count; i++)
                        {
                            var slot = rooms[i];
                            slot.Type = TakeFitting(pool, slot.Area, c.B, rng, out slot.Required);
                            rooms[i] = slot;
                        }
                    ProgramPlanner.Treemap(c.LinkBlocks[k], rooms, claim, ProgramPlanner.Joins(c, c.LinkBlocks[k]), c.Front?.Invoke(c.LinkBlocks[k]));
                }
            }
            // the floors above (and anything the ground floor left): the blocks hold that floor's rooms
            var rects = new List<RectInt>();
            foreach (var block in c.LinkBlocks)
            {
                // what the lobby / a stair hall / a room left of the block
                var mask = new int[nx, nz];
                for (int x = 0; x < nx; x++)
                    for (int z = 0; z < nz; z++) mask[x, z] = block.Contains(new Vector2Int(x, z)) && owner[x, z] == -1 ? -1 : -2;
                rects.AddRange(RegionGrid.Rectangles(mask, nx, nz));
            }
            ProgramPlanner.Fill(c, f, rects, claim, c.Rng(0x5D1, f));
            RegionGrid.Cleanup(regions, owner, nx, nz);
            for (int settle = 0; settle < 2; settle++)
            {
                RegionGrid.Slim(regions, owner, nx, nz);
                RegionGrid.SplitDisconnected(regions, owner, nx, nz);
                RegionGrid.Cleanup(regions, owner, nx, nz);
            }
            RoomTyper.AssignTypes(c, f, regions);
            RoomTyper.Atriums(c, f, regions, owner);
            RoomTyper.Commit(c, f, regions, owner);
        }

        /// <summary>
        /// A place of this size on a floor above: the first room of the floor's program it holds (required ones first, then
        /// the biggest), taken out of the pool; none fits: a type drawn by the weights that does, else an office.
        /// </summary>
        static RoomType TakeFitting(List<ProgramRoom> pool, float area, BuildingSettings b, System.Random rng, out bool required)
        {
            required = false;
            for (int i = 0; i < pool.Count; i++)
            {
                if (RoomRules.MinArea(pool[i].Type, b.RoomTypeRules) > area) continue;
                var t = pool[i].Type;
                required = pool[i].Required;
                pool.RemoveAt(i);
                return t;
            }
            for (int tries = 0; tries < 8; tries++)
            {
                var t = RoomProgram.Pick(rng, b);
                if (RoomRules.MinArea(t, b.RoomTypeRules) <= area) return t;
            }
            return RoomType.Office;
        }

        /// <summary>Width of a wing per corridor (metres): rooms on both sides about 8 m deep.</summary>
        const int ModuleDepth = 19;

        /// <summary>Rooms between a corridor and the facade or the next corridor at least this deep (metres).</summary>
        const int MinRoomDepth = 4;

        /// <summary>
        /// A wing at least this wide (metres) gets a corridor with rooms on both sides; narrower, one row of rooms.
        /// </summary>
        const int DoubleLoaded = 11;

        /// <summary>A wing narrower than this (metres) has no corridor: its rooms open onto each other.</summary>
        const int SingleLoaded = 8;

        /// <summary>
        /// Sides (W, E, S, N) of a rectangle along which at least 2 m touch a corridor, a stair hall or the lobby.
        /// </summary>
        static bool[] FrontOf(RectInt r, int[,] owner, List<PlanRegion> regions, int nx, int nz)
        {
            bool Circ(int x, int z)
            {
                if (x < 0 || z < 0 || x >= nx || z >= nz) return false;
                int o = owner[x, z];
                return o >= 0 && o < regions.Count && RoomTraits.Circulation(regions[o].Type);
            }
            int w = 0, e = 0, s = 0, n = 0;
            for (int z = r.yMin; z < r.yMax; z++) { if (Circ(r.xMin - 1, z)) w++; if (Circ(r.xMax, z)) e++; }
            for (int x = r.xMin; x < r.xMax; x++) { if (Circ(x, r.yMin - 1)) s++; if (Circ(x, r.yMax)) n++; }
            return new[] { w >= 2 * M, e >= 2 * M, s >= 2 * M, n >= 2 * M };
        }

        static void MarkSpine(bool[,] spine, RectInt wing, bool alongX, int off, int width)
        {
            for (int i = 0; i < (alongX ? wing.width : wing.height); i++)
                for (int k = 0; k < width; k++)
                {
                    int x = alongX ? wing.xMin + i : wing.xMin + off + k;
                    int z = alongX ? wing.yMin + off + k : wing.yMin + i;
                    if (x >= 0 && z >= 0 && x < spine.GetLength(0) && z < spine.GetLength(1)) spine[x, z] = true;
                }
        }
    }
}
