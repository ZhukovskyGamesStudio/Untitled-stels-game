using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// The regions become rooms: their types, the atriums, the galleries and the staircases, committed to the plan.
    /// </summary>
    internal static class RoomTyper
    {
        /// <summary>Room types by size and shape: long narrow rooms make server rooms and storage, small ones toilets and offices, big ones open spaces and lounges.</summary>
        internal static void AssignTypes(PlanContext c, int f, List<PlanRegion> regions)
        {
            var rng = c.Rng(0x7E9, f);
            foreach (var r in regions)
            {
                if (r.Cells.Count == 0 || r.Fixed || r.Type == RoomType.Corridor) continue;
                if (r.Typed) { r.Shape = r.Cells.Count == RegionGrid.BoundsOf(r.Cells).width * RegionGrid.BoundsOf(r.Cells).height ? RoomShape.Rect : r.Rects.Count >= 3 ? RoomShape.U : RoomShape.L; continue; }
                var b = RegionGrid.BoundsOf(r.Cells);
                float area = r.Cells.Count / (float)(M * M);
                float aspect = Mathf.Max(b.width, b.height) / (float)Mathf.Max(1, Mathf.Min(b.width, b.height));
                int total = 0;
                var weights = new List<(RoomType, int)>();
                float outside = -1f;
                foreach (var w0 in c.B.RoomWeights)
                {
                    // the locked storage room is chosen on its own (StorageRooms): the back rooms its weight stood for are offices
                    var w = w0.Room == RoomType.Storage ? new RoomWeight(RoomType.Office, w0.Weight) : w0;
                    var rule = RoomRules.For(w.Room, c.B.RoomTypeRules);
                    if (rule.OutsideWall > 0f && outside < 0f) outside = OutsideWall(c, r);
                    if (!RoomRules.Fits(rule, area, aspect, Mathf.Max(0f, outside), r.Cells.Count == b.width * b.height)) continue;
                    float fit = Fit(w.Room, area, aspect);
                    int k = w.Weight > 0 && fit > 0f ? Mathf.Max(1, Mathf.RoundToInt(w.Weight * fit * 10f)) : 0;
                    if (k > 0) { weights.Add((w.Room, k)); total += k; }
                }
                if (total == 0) { r.Type = area > 40f ? RoomType.OpenSpace : RoomType.Office; continue; }
                int roll = rng.Next(total);
                foreach (var (t, k) in weights)
                {
                    if (roll < k) { r.Type = t; break; }
                    roll -= k;
                }
                bool rect = r.Cells.Count == b.width * b.height;
                r.Shape = rect ? RoomShape.Rect : r.Rects.Count >= 3 ? RoomShape.U : RoomShape.L;
            }
        }

        /// <summary>How much outside wall a region has, metres (cell edges on the building's outline: where its windows go).</summary>
        internal static float OutsideWall(PlanContext c, PlanRegion r)
        {
            var own = new HashSet<Vector2Int>(r.Cells);
            int edges = 0;
            foreach (var p in r.Cells)
                foreach (var d in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                {
                    var q = p + d;
                    if (own.Contains(q)) continue;
                    if (q.x < 0 || q.y < 0 || q.x >= c.Plan.NX || q.y >= c.Plan.NZ || !c.Footprint[q.x, q.y]) edges++;
                }
            return edges * HousePlan.Res;
        }

        static float Fit(RoomType t, float area, float aspect) => t switch
        {
            RoomType.Restroom => area < 26f ? 1.6f : area < 45f ? 0.4f : 0f,
            RoomType.Office => area < 40f ? 1.3f : 0.3f,
            RoomType.Meeting => area is > 14f and < 70f ? 1.2f : 0.2f,
            RoomType.Kitchen => area is > 14f and < 70f ? 1f : 0.2f,
            RoomType.Server => (aspect > 1.7f ? 1.8f : 0.7f) * (area < 90f ? 1f : 0.4f),
            RoomType.Storage => aspect > 1.6f ? 1.4f : 0.9f,
            RoomType.OpenSpace => area > 45f ? 2f : area > 28f ? 0.6f : 0f,
            RoomType.Lounge => area > 30f ? 1.3f : 0.3f,
            RoomType.Gym => area is > 22f and < 80f ? 1.3f : 0.15f,
            RoomType.Library => area > 22f ? 1.2f : 0.2f,
            RoomType.CopyRoom => area < 26f ? 1.5f : area < 40f ? 0.4f : 0f,
            RoomType.ControlRoom => area is > 24f and < 60f ? 1.1f : 0f,
            RoomType.Lab => area is > 16f and < 70f ? 1.1f : 0.2f,
            RoomType.NapRoom => area is > 14f and < 36f ? 1.3f : 0f,
            RoomType.Studio => area is > 16f and < 40f ? 1.2f : 0f,
            RoomType.LockerRoom => (area is > 16f and < 50f ? 1.1f : 0f) * (aspect > 1.4f ? 1.4f : 1f),
            RoomType.Infirmary => area is > 18f and < 50f ? 1.1f : 0f,
            RoomType.GameRoom => area is > 26f and < 100f ? 1.3f : 0.1f,
            _ => 1f,
        };

        /// <summary>
        /// Some big rooms rise through two (rarely three) storeys: the floors above get a void over them, galleries with
        /// railings look down into them. Only where the floor above stays connected around the void.
        /// </summary>
        internal static void Atriums(PlanContext c, int f, List<PlanRegion> regions, int[,] owner)
        {
            if (f >= c.Floors - 1) return;
            if (c.Linked != null) return; // a linked house: every block may be the way between others upstairs — none becomes a hole
            var rng = c.Rng(0xA7E, f);
            var plan = c.Plan;
            int made = 0;
            // a court: it rises through the house (three storeys at most), whatever its size
            if (f == 0)
                foreach (var r in regions)
                {
                    if (!r.Court || r.Cells.Count == 0) continue;
                    int levels = c.Spine != null ? c.Floors : Mathf.Min(3, c.Floors); // (a hospital's light court: up to the roof)
                    bool ok = levels > 1;
                    for (int up = 1; up < levels && ok; up++)
                    {
                        foreach (var h in c.Halls)
                            if (h.floor == f + up || h.floor + 1 == f + up)
                                foreach (var p in r.Cells) if (h.hall.Contains(p)) { ok = false; break; }
                        var above = c.Blocks?.On(f + up);
                        if (ok && above?.Corridor != null) foreach (var p in r.Cells) if (above.Corridor[p.x, p.y]) { ok = false; break; }
                        if (ok) ok = StaysConnected(c, f + up, r.Cells);
                    }
                    if (!ok) continue;
                    r.Levels = levels;
                    made++;
                }
            var order = new List<int>();
            for (int i = 0; i < regions.Count; i++) order.Add(i);
            order.Sort((a, b) => regions[b].Cells.Count.CompareTo(regions[a].Cells.Count));
            foreach (int i in order)
            {
                var r = regions[i];
                if (r.Levels > 1) continue;
                float area = r.Cells.Count / (float)(M * M);
                bool kind = r.Type is RoomType.Lobby or RoomType.OpenSpace or RoomType.Lounge or RoomType.Meeting
                    or RoomType.Library or RoomType.GameRoom or RoomType.Gym;
                if (!kind || r.Hall >= 0 || area < 45f || area > 260f || made >= 1 + plan.NX * plan.NZ / (M * M * 2500)) continue;
                if (rng.NextDouble() > c.B.AtriumChance) continue;
                int levels = f + 2 < c.Floors && rng.NextDouble() < 0.3 ? 3 : 2;
                // no stair hall above, and the floors above stay in one piece around the void
                bool ok = true;
                for (int up = 1; up < levels && ok; up++)
                {
                    foreach (var h in c.Halls)
                        if ((h.floor == f + up || h.floor + 1 == f + up))
                            foreach (var p in r.Cells) if (h.hall.Contains(p)) { ok = false; break; }
                    // a building of blocks: no corridor of the floor above runs over it (its floors have corridors of their own)
                    if (ok && c.Blocks != null)
                    {
                        var above = c.Blocks.On(f + up);
                        foreach (var p in r.Cells) if (above.Corridor != null && above.Corridor[p.x, p.y]) { ok = false; break; }
                    }
                    if (ok) ok = StaysConnected(c, f + up, r.Cells);
                }
                if (!ok) continue;
                r.Levels = levels;
                made++;
            }
        }

        static bool StaysConnected(PlanContext c, int f, List<Vector2Int> hole)
        {
            var plan = c.Plan;
            int nx = plan.NX, nz = plan.NZ;
            var blocked = new bool[nx, nz];
            foreach (var p in hole) blocked[p.x, p.y] = true;
            int total = 0;
            Vector2Int start = new(-1, -1);
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                    if (c.Footprint[x, z] && !blocked[x, z] && plan.KindAt(f, x, z) == CellKind.Outside)
                    {
                        total++;
                        if (start.x < 0) start = new Vector2Int(x, z);
                    }
            if (total == 0) return false;
            var seen = new bool[nx, nz];
            var q = new Queue<Vector2Int>();
            q.Enqueue(start);
            seen[start.x, start.y] = true;
            int n = 0;
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                n++;
                foreach (var d in FloorZoner.Dirs4)
                {
                    var o = p + d;
                    if (o.x < 0 || o.y < 0 || o.x >= nx || o.y >= nz || seen[o.x, o.y] || blocked[o.x, o.y]) continue;
                    if (!c.Footprint[o.x, o.y] || plan.KindAt(f, o.x, o.y) != CellKind.Outside) continue;
                    seen[o.x, o.y] = true;
                    q.Enqueue(o);
                }
            }
            return n == total && total > hole.Count / 2;
        }

        /// <summary>Writes the regions into the plan as rooms, with shaped corners; voids over atriums on the floors above.</summary>
        internal static void Commit(PlanContext c, int f, List<PlanRegion> regions, int[,] owner)
        {
            var plan = c.Plan;
            var shapeRng = c.Rng(0x5A9, f);
            for (int i = 0; i < regions.Count; i++)
            {
                var reg = regions[i];
                if (reg.Cells.Count == 0) continue;
                var room = new PlanRoom { Id = plan.Rooms.Count, Floor = f, Type = reg.Type, Shape = reg.Shape, Levels = reg.Levels, Flat = reg.Flat,
                    Cluster = reg.Cluster, ClusterDoor = reg.Piece is RegionPiece.ClusterHall or RegionPiece.Anteroom, Unit = reg.Unit, Landmark = reg.Landmark, Role = reg.Role };
                room.Rects.AddRange(reg.Rects);
                plan.Rooms.Add(room);
                if (reg.Court && reg.Levels > 1) c.CourtRooms.Add(room.Id);
                for (int lv = 0; lv < reg.Levels; lv++)
                    foreach (var p in reg.Cells) plan.Set(f + lv, p.x, p.y, lv == 0 ? CellKind.Room : CellKind.Void, room.Id);
                if (reg.Type != RoomType.Lobby && c.Final == null) RoomShaper.Shape(c, room, reg, shapeRng);
                RoomShaper.Summarize(plan, room);
            }
        }

        /// <summary>
        /// Which rooms of the floors above an atrium look down into it over a railing (a gallery) and which wall it off:
        /// corridors, halls, lounges and open spaces mostly open up.
        /// </summary>
        internal static void Galleries(PlanContext c)
        {
            var plan = c.Plan;
            var rng = c.Rng(0x6A1);
            foreach (var r in plan.Rooms)
                for (int lv = 1; lv < r.Levels; lv++)
                    foreach (var o in plan.Rooms)
                    {
                        if (o.Floor != r.Floor + lv) continue;
                        double chance = o.Type is RoomType.Corridor or RoomType.Hall or RoomType.Lounge or RoomType.OpenSpace ? 0.85 : 0.35;
                        bool gallery = rng.NextDouble() < chance;
                        c.Galleries[(o.Floor, r.Id, o.Id)] = gallery || (c.CourtRooms.Contains(r.Id) || c.Final != null) && o.Type == RoomType.Corridor; // (a court's galleries, the hub's: all open)
                    }
        }

        internal static void SortStairRooms(PlanContext c)
        {
            // Rebuild from the halls: for each hall, the room containing its rectangle on its floor and on the floor above.
            var list = new List<int>();
            foreach (var (floor, hall, _) in c.Halls)
            {
                var p = new Vector2Int(hall.xMin + 1, hall.yMin + 1);
                list.Add(c.Plan.KindAt(floor, p.x, p.y) == CellKind.Room ? c.Plan.IdAt(floor, p.x, p.y) : -1);
                list.Add(c.Plan.KindAt(floor + 1, p.x, p.y) == CellKind.Room ? c.Plan.IdAt(floor + 1, p.x, p.y) : -1);
            }
            c.StairRooms.Clear();
            c.StairRooms.AddRange(list);
        }
    }
}
