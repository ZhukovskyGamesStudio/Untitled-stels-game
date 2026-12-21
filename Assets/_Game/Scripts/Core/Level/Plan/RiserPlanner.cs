using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The sloped ducts between storeys (<see cref="PlanRiser"/>; user, 2026-12-14: the crawl voids of every storey join
    /// up): for each storey and the one above, one or two straight slopes from the lower void to the upper one. Its middle
    /// rises through a room of the upper storey, so the plan seals a strip of that room along one of its walls (pocket cells
    /// of nobody's: walls round them) before the walls and doorways are derived. A strip is laid in a plain room big enough
    /// to lose it, far from the stairs, where both voids may hold a duct at its ends (<see cref="VentPlan"/> joins them to
    /// each storey's tree); its own stream per storey. A program-first hospital's (<see cref="PlanContext.RiserRuns"/>): where
    /// no one room holds it, through a row of rooms along a facade (<see cref="Run"/>).
    /// </summary>
    internal static class RiserPlanner
    {
        const int M = (int)(1f / HousePlan.Res);
        /// <summary>A room keeps at least this much floor, m², and this much across, metres, once the strip is sealed off.</summary>
        const float KeepArea = 12f, KeepAcross = 2.5f;
        /// <summary>How far a slope keeps from a stair hall, metres (the stairs are the robots' way up: the ducts are the other).</summary>
        const float StairDistance = 8f;
        /// <summary>A storey this big (m² of rooms) gets a second slope, at least <see cref="Apart"/> metres from the first.</summary>
        const float SecondArea = 900f, Apart = 15f;

        internal static void Reserve(PlanContext c)
        {
            var plan = c.Plan;
            if (c.Apartments != null) return; // (flats and a landing: no room of a strip's size; the block's shafts are its risers)
            for (int f = 0; f + 1 < c.Floors; f++)
            {
                var rng = c.Rng(Salt.Risers, f);
                float area = 0f;
                foreach (var r in plan.Rooms) if (r.Floor == f + 1) area += r.Area;
                int want = area >= SecondArea ? 2 : 1;
                for (int n = 0; n < want; n++)
                {
                    // (a strip along the facade takes a room's windows: a program-first hospital's bedrooms only when nothing else holds it)
                    if (!Place(c, f, rng, !c.RiserRuns) && !(c.RiserRuns && Place(c, f, rng, true))) break;
                }
            }
        }

        /// <summary>One more slope from storey <paramref name="f"/>, in a room of the next or a row of them (wards only where <paramref name="wards"/>); false: no place.</summary>
        static bool Place(PlanContext c, int f, System.Random rng, bool wards)
        {
            var plan = c.Plan;
            var best = (score: float.MinValue, riser: default(PlanRiser), room: (PlanRoom)null, rect: default(RectInt));
            foreach (var r in plan.Rooms)
            {
                if (r.Type == RoomType.Ward && !wards) continue;
                if (r.Floor != f + 1 || r.Levels != 1 || !Plain(r.Type) || r.Area < KeepArea + StripArea) continue;
                var b = r.Bounds;
                if (Mathf.Min(b.width, b.height) < KeepAcross + 1.5f) continue;
                var rc = Rectangle(plan, r);
                if (rc.width == 0) continue;
                int x0 = Mathf.FloorToInt(b.xMin / VentPlan.Res), x1 = Mathf.CeilToInt(b.xMax / VentPlan.Res);
                int z0 = Mathf.FloorToInt(b.yMin / VentPlan.Res), z1 = Mathf.CeilToInt(b.yMax / VentPlan.Res);
                for (int x = x0; x < x1; x++)
                    for (int z = z0; z < z1; z++)
                        foreach (var dir in Dirs)
                        foreach (var (from, to) in Across)
                        {
                            var riser = new PlanRiser { Floor = f, Low = new Vector2Int(x, z) - dir, Dir = dir, AcrossFrom = from, AcrossTo = to };
                            if (!Fits(c, riser, r, rc)) continue;
                            var mid = Middle(riser);
                            if (Taken(plan, f, mid)) continue;
                            float score = (float)rng.NextDouble() + Mathf.Min(StairsFrom(c, f, mid), 30f) * 0.1f + Mathf.Min(r.Area, 80f) * 0.02f;
                            if (score > best.score) best = (score, riser, r, rc);
                        }
            }
            if (best.room == null) return c.RiserRuns && Run(c, f, rng, wards);
            foreach (var p in Strip(best.riser, best.rect)) plan.Set(f + 1, p.x, p.y, CellKind.Pocket, -1); // (nobody's: walls round it)
            // the room's rectangle (its patrol stops, the hatch's corners) without the strip
            var room = best.room;
            room.Rects.Clear();
            room.Rects.AddRange(LevelGeometry.Rectangles(plan.NX, plan.NZ, (x, z) => plan.KindAt(room.Floor, x, z) == CellKind.Room && plan.IdAt(room.Floor, x, z) == room.Id));
            RoomShaper.Summarize(plan, room);
            plan.Risers.Add(best.riser);
            return true;
        }

        static readonly Vector2Int[] Dirs = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
        /// <summary>The strip's plan cells across the duct column (<see cref="PlanRiser.AcrossFrom"/>): flush with a wall either side, or clear of both.</summary>
        static readonly (int from, int to)[] Across = { (0, 2), (-1, 1), (-1, 2) };

        /// <summary>The least a slope's strip takes from its room, m² (the slope's length, three plan cells across).</summary>
        static float StripArea => PlanRiser.Run * VentPlan.Res * 3f * HousePlan.Res;

        /// <summary>
        /// A room a strip may be sealed off from: not a way through (a corridor, a hall, the lobby), nor a room planned round
        /// its own equipment or the one door it has (the shop's, the vault's, a flat's), nor one whose machines fill it (a
        /// ward or a lab keeps its walls for beds and benches all the same).
        /// </summary>
        static bool Plain(RoomType t) => !RoomTraits.Circulation(t) && !RoomTraits.Planned(t) && !RoomTraits.OneDoor(t)
            && t is not (RoomType.Operating or RoomType.Imaging or RoomType.IntensiveCare or RoomType.Morgue or RoomType.Pharmacy or RoomType.NurseStation or RoomType.Archive);

        /// <summary>
        /// A room of a row a strip may run through: its door is on the corridor across from the facade (a program-first
        /// hospital's), so a ward, a store or a utility room gives up its facade side all the same; not a way through, nor one
        /// fitted round its machines.
        /// </summary>
        static bool RowPlain(RoomType t) => !RoomTraits.Circulation(t)
            && t is not (RoomType.Operating or RoomType.Imaging or RoomType.IntensiveCare or RoomType.Morgue or RoomType.Pharmacy or RoomType.NurseStation or RoomType.Archive or RoomType.Workshop or RoomType.PaintBooth);

        /// <summary>The middle of a slope (world x, z).</summary>
        static Vector2 Middle(PlanRiser s)
        {
            var a = s.Slope(0);
            var b = s.Slope(PlanRiser.Run - 1);
            return new Vector2((a.x + b.x + 1) * 0.5f * VentPlan.Res, (a.y + b.y + 1) * 0.5f * VentPlan.Res);
        }

        /// <summary>Another slope of this storey pair or the ones next to it is near.</summary>
        static bool Taken(HousePlan plan, int f, Vector2 mid)
        {
            foreach (var s in plan.Risers)
                if (Mathf.Abs(s.Floor - f) <= 1 && (Middle(s) - mid).magnitude < (s.Floor == f ? Apart : PlanRiser.Run * VentPlan.Res)) return true;
            return false;
        }

        /// <summary>Metres from the middle of a slope to the nearest stair hall of the two storeys.</summary>
        static float StairsFrom(PlanContext c, int f, Vector2 mid)
        {
            float best = float.MaxValue;
            foreach (var (floor, hall, _) in c.Halls)
            {
                if (floor < f - 1 || floor > f + 1) continue;
                var centre = new Vector2(hall.center.x, hall.center.y) * HousePlan.Res;
                best = Mathf.Min(best, (centre - mid).magnitude);
            }
            return best;
        }

        /// <summary>A room's plan cells as one rectangle, or none (width 0): it is not a plain rectangle.</summary>
        static RectInt Rectangle(HousePlan plan, PlanRoom r)
        {
            var b = r.Bounds;
            var rc = new RectInt(Mathf.RoundToInt(b.xMin / HousePlan.Res), Mathf.RoundToInt(b.yMin / HousePlan.Res),
                Mathf.RoundToInt(b.width / HousePlan.Res), Mathf.RoundToInt(b.height / HousePlan.Res));
            for (int x = rc.xMin; x < rc.xMax; x++)
                for (int z = rc.yMin; z < rc.yMax; z++)
                    if (plan.KindAt(r.Floor, x, z) != CellKind.Room || plan.IdAt(r.Floor, x, z) != r.Id) return default;
            return rc;
        }

        /// <summary>
        /// The plan cells of a slope's strip on the upper storey (along the facade): across, its duct column and the walls round it
        /// (<see cref="PlanRiser.AcrossFrom"/>); along, the room's whole length (the room stays a rectangle: what places
        /// things by its corners and sides, the sensors, the hanger, the spawns, keeps working).
        /// </summary>
        static IEnumerable<Vector2Int> Strip(PlanRiser s, RectInt room)
        {
            bool alongX = s.Dir.x != 0;
            int col = (alongX ? s.Low.y : s.Low.x) * M;
            int from = alongX ? room.xMin : room.yMin, to = alongX ? room.xMax : room.yMax;
            for (int a = from; a < to; a++)
                for (int w = s.AcrossFrom; w <= s.AcrossTo; w++)
                    yield return alongX ? new Vector2Int(a, col + w) : new Vector2Int(col + w, a);
        }

        static bool Fits(PlanContext c, PlanRiser s, PlanRoom r, RectInt rc)
        {
            var plan = c.Plan;
            int f = s.Floor;
            bool alongX = s.Dir.x != 0;
            // the slope within the room's length, the strip within its width and on one of its long walls
            int lo = alongX ? rc.xMin : rc.yMin, hi = alongX ? rc.xMax : rc.yMax;
            for (int k = 0; k < PlanRiser.Run; k++)
            {
                var d = s.Slope(k);
                int a = (alongX ? d.x : d.y) * M;
                if (a < lo || a + M > hi) return false;
            }
            int col = (alongX ? s.Low.y : s.Low.x) * M;
            int wlo = alongX ? rc.yMin : rc.xMin, whi = alongX ? rc.yMax : rc.xMax;
            int s0 = col + s.AcrossFrom, s1 = col + s.AcrossTo + 1;
            if (s0 < wlo || s1 > whi) return false;
            if (s0 != wlo && s1 != whi) return false; // (in the middle it would cut the room in two)
            // on the facade: the wall it takes is the building's own (on a neighbour's or the corridor's side the room lost
            // its way in, and the house its reachability)
            int outside = s0 == wlo ? wlo - 1 : whi;
            for (int a = lo; a < hi; a++)
            {
                var o = alongX ? new Vector2Int(a, outside) : new Vector2Int(outside, a);
                if (plan.KindAt(f + 1, o.x, o.y) != CellKind.Outside) return false;
            }
            if ((whi - wlo - (s1 - s0)) * HousePlan.Res < KeepAcross) return false;
            // its two ends take a piece of the room's end walls: a neighbour met there still meets the room beside the strip
            foreach (int end in new[] { lo - 1, hi })
                for (int w = s0; w < s1; w++)
                {
                    var e = alongX ? new Vector2Int(end, w) : new Vector2Int(w, end);
                    if (plan.KindAt(f + 1, e.x, e.y) != CellKind.Room) continue;
                    int id = plan.IdAt(f + 1, e.x, e.y);
                    bool still = false;
                    for (int v = wlo; v < whi && !still; v++)
                    {
                        if (v >= s0 && v < s1) continue;
                        var o = alongX ? new Vector2Int(end, v) : new Vector2Int(v, end);
                        still = plan.KindAt(f + 1, o.x, o.y) == CellKind.Room && plan.IdAt(f + 1, o.x, o.y) == id;
                    }
                    if (!still) return false;
                }
            float strip = (hi - lo) * (s1 - s0) * HousePlan.Res * HousePlan.Res;
            if (r.Area - strip < KeepArea) return false;
            return Clear(c, s);
        }

        /// <summary>
        /// Both voids hold a duct along the slope and at its two ends, no end of it on another slope or another's on it, and
        /// it is far enough from the stairs.
        /// </summary>
        static bool Clear(PlanContext c, PlanRiser s)
        {
            var plan = c.Plan;
            int f = s.Floor;
            // both voids hold a duct along the slope and at its two ends
            if (!Void(c, f, s.Low)) return false;
            for (int k = 0; k < PlanRiser.Run; k++)
                if (!Void(c, f, s.Slope(k)) || !Void(c, f + 1, s.Slope(k))) return false;
            if (!Void(c, f + 1, s.High)) return false;
            // no end of one slope on another's slope (it could never join its storey's ducts)
            foreach (var o in plan.Risers)
            {
                if (Mathf.Abs(o.Floor - f) > 1) continue;
                if (o.OnSlope(s.Low) || o.OnSlope(s.High) || s.OnSlope(o.Low) || s.OnSlope(o.High)) return false;
                for (int k = 0; k < PlanRiser.Run; k++) if (o.OnSlope(s.Slope(k)) && o.Floor == f) return false;
            }
            return StairsFrom(c, f, Middle(s)) >= StairDistance;
        }

        /// <summary>
        /// Storey <paramref name="f"/>'s void may hold a duct at duct cell <paramref name="d"/> (as <see cref="VentPlan.Allowed"/>,
        /// on the plan alone): rooms or pockets one storey high under it, a floor over it, no stair hall.
        /// </summary>
        static bool Void(PlanContext c, int f, Vector2Int d)
        {
            var plan = c.Plan;
            for (int a = 0; a < M; a++)
                for (int b = 0; b < M; b++)
                {
                    int x = d.x * M + a, z = d.y * M + b;
                    if (x < 0 || z < 0 || x >= plan.NX || z >= plan.NZ) return false;
                    var k = plan.KindAt(f, x, z);
                    if (k is not (CellKind.Room or CellKind.Pocket)) return false;
                    if (k == CellKind.Room && plan.Rooms[plan.IdAt(f, x, z)].Levels != 1) return false;
                    if (f + 1 < c.Floors && plan.KindAt(f + 1, x, z) is not (CellKind.Room or CellKind.Pocket)) return false;
                    var p = new Vector2Int(x, z);
                    foreach (var core in c.LiftCores) if (Grown(core.Shafts, M).Contains(p)) return false;
                    foreach (var (floor, hall, _) in c.Halls)
                        if ((floor == f || floor + 1 == f || floor == f + 1) && Grown(hall, 2 * M).Contains(p)) return false;
                }
            return true;
        }

        /// <summary>
        /// A slope whose strip runs along a facade through a row of rooms (<see cref="PlanContext.RiserRuns"/>): each room
        /// it crosses gives up the strip along its whole length on that facade (it stays a rectangle, a little shallower), the
        /// row's two ends as a single room's. The best of them by the same score is sealed off (one through no ward unless <paramref name="wards"/>); false: none fits.
        /// </summary>
        static bool Run(PlanContext c, int f, System.Random rng, bool wards)
        {
            var plan = c.Plan;
            var best = (score: float.MinValue, riser: default(PlanRiser), rooms: (List<PlanRoom>)null, from: 0, to: 0);
            for (int x = 0; x < plan.NX / M; x++)
                for (int z = 0; z < plan.NZ / M; z++)
                    foreach (var dir in Dirs)
                    foreach (var (af, at) in Across)
                    {
                        var riser = new PlanRiser { Floor = f, Low = new Vector2Int(x, z) - dir, Dir = dir, AcrossFrom = af, AcrossTo = at };
                        if (!RowFits(c, riser, out var rooms, out int from, out int to)) continue;
                        if (!wards && rooms.Exists(r => r.Type == RoomType.Ward)) continue;
                        var mid = Middle(riser);
                        if (Taken(plan, f, mid)) continue;
                        float score = (float)rng.NextDouble() + Mathf.Min(StairsFrom(c, f, mid), 30f) * 0.1f - rooms.Count * 0.5f;
                        if (score > best.score) best = (score, riser, rooms, from, to);
                    }
            if (best.rooms == null) return false;
            var s = best.riser;
            bool alongX = s.Dir.x != 0;
            int col = (alongX ? s.Low.y : s.Low.x) * M;
            for (int a = best.from; a < best.to; a++)
                for (int w = s.AcrossFrom; w <= s.AcrossTo; w++)
                {
                    var p = alongX ? new Vector2Int(a, col + w) : new Vector2Int(col + w, a);
                    plan.Set(f + 1, p.x, p.y, CellKind.Pocket, -1);
                }
            foreach (var room in best.rooms)
            {
                room.Rects.Clear();
                room.Rects.AddRange(LevelGeometry.Rectangles(plan.NX, plan.NZ, (px, pz) => plan.KindAt(room.Floor, px, pz) == CellKind.Room && plan.IdAt(room.Floor, px, pz) == room.Id));
                RoomShaper.Summarize(plan, room);
            }
            plan.Risers.Add(s);
            return true;
        }

        /// <summary>
        /// A slope's strip over a row of plain rectangular rooms of the upper storey, flush with the same facade in each: the
        /// rooms it crosses and the strip's span along (plan cells: the rooms' whole lengths).
        /// </summary>
        static bool RowFits(PlanContext c, PlanRiser s, out List<PlanRoom> rooms, out int from, out int to)
        {
            var plan = c.Plan;
            rooms = new List<PlanRoom>();
            from = int.MaxValue;
            to = int.MinValue;
            int f = s.Floor;
            bool alongX = s.Dir.x != 0;
            int a0 = int.MaxValue, a1 = int.MinValue;
            for (int k = 0; k < PlanRiser.Run; k++)
            {
                var d = s.Slope(k);
                int a = (alongX ? d.x : d.y) * M;
                a0 = Mathf.Min(a0, a);
                a1 = Mathf.Max(a1, a + M);
            }
            int col = (alongX ? s.Low.y : s.Low.x) * M;
            int s0 = col + s.AcrossFrom, s1 = col + s.AcrossTo + 1;
            // the slope's cells: rooms' floor, each room once
            var ids = new HashSet<int>();
            for (int a = a0; a < a1; a++)
                for (int w = s0; w < s1; w++)
                {
                    var p = alongX ? new Vector2Int(a, w) : new Vector2Int(w, a);
                    if (plan.KindAt(f + 1, p.x, p.y) != CellKind.Room) return false;
                    int id = plan.IdAt(f + 1, p.x, p.y);
                    if (ids.Add(id)) rooms.Add(plan.Rooms[id]);
                }
            if (rooms.Count < 2) return false; // (one room: the single room's slope, tried first)
            bool? low = null;
            foreach (var r in rooms)
            {
                if (r.Levels != 1 || !RowPlain(r.Type)) return false;
                var rc = Rectangle(plan, r);
                if (rc.width == 0) return false;
                int lo = alongX ? rc.xMin : rc.yMin, hi = alongX ? rc.xMax : rc.yMax;
                int wlo = alongX ? rc.yMin : rc.xMin, whi = alongX ? rc.yMax : rc.xMax;
                if (s0 < wlo || s1 > whi) return false;
                bool onLow = s0 == wlo;
                if (!onLow && s1 != whi) return false;
                if (low.HasValue && low.Value != onLow) return false; // (all on the same facade)
                low = onLow;
                int outside = onLow ? wlo - 1 : whi;
                for (int a = lo; a < hi; a++)
                {
                    var o = alongX ? new Vector2Int(a, outside) : new Vector2Int(outside, a);
                    if (plan.KindAt(f + 1, o.x, o.y) != CellKind.Outside) return false;
                }
                if ((whi - wlo - (s1 - s0)) * HousePlan.Res < KeepAcross) return false;
                if (r.Area - (hi - lo) * (s1 - s0) * HousePlan.Res * HousePlan.Res < KeepArea) return false;
                from = Mathf.Min(from, lo);
                to = Mathf.Max(to, hi);
            }
            // the row's two ends take a piece of the end walls: a neighbour met there still meets its room beside the strip
            foreach (int end in new[] { from - 1, to })
                for (int w = s0; w < s1; w++)
                {
                    var e = alongX ? new Vector2Int(end, w) : new Vector2Int(w, end);
                    if (plan.KindAt(f + 1, e.x, e.y) != CellKind.Room) continue;
                    int id = plan.IdAt(f + 1, e.x, e.y);
                    bool still = false;
                    for (int v = w - 8; v < w + 8 && !still; v++)
                    {
                        if (v >= s0 && v < s1) continue;
                        var o = alongX ? new Vector2Int(end, v) : new Vector2Int(v, end);
                        still = plan.KindAt(f + 1, o.x, o.y) == CellKind.Room && plan.IdAt(f + 1, o.x, o.y) == id;
                    }
                    if (!still) return false;
                }
            return Clear(c, s);
        }

        static RectInt Grown(RectInt r, int by) => new(r.xMin - by, r.yMin - by, r.width + 2 * by, r.height + 2 * by);
    }
}
