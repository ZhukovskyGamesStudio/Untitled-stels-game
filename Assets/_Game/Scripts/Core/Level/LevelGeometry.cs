using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Geometry of a house shared by its builder and its planners (pure): cells merged into rectangles, where windows cut
    /// the outer walls, where ceiling lamps hang, where a wall runs along a stair hole. The builder places by it; the
    /// furnisher, the architecture, the vents and the features keep clear of the same spots.
    /// </summary>
    public static class LevelGeometry
    {
        /// <summary>Cells where <paramref name="solid"/> holds, merged into rectangles (widest run, then as tall as it stays).</summary>
        public static List<RectInt> Rectangles(int nx, int nz, System.Func<int, int, bool> solid)
        {
            var used = new bool[nx, nz];
            var list = new List<RectInt>();
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    if (used[x, z] || !solid(x, z)) continue;
                    int w = 0;
                    while (x + w < nx && !used[x + w, z] && solid(x + w, z)) w++;
                    int h = 1;
                    while (z + h < nz)
                    {
                        bool row = true;
                        for (int i = 0; i < w && row; i++) row = !used[x + i, z + h] && solid(x + i, z + h);
                        if (!row) break;
                        h++;
                    }
                    for (int i = 0; i < w; i++)
                        for (int j = 0; j < h; j++) used[x + i, z + j] = true;
                    list.Add(new RectInt(x, z, w, h));
                }
            return list;
        }

        /// <summary>
        /// Where a wall runs along the hole in the slab above it that the stairs leaving its floor climb through: spans
        /// along the wall (metres from A). Elsewhere the slab fills the band between the wall's top and the next floor; over
        /// the hole nothing did, and by an outer wall a strip of sky showed between the floors.
        /// </summary>
        public static List<(float from, float to)> StairBands(PlanWall w, IReadOnlyList<Stair> stairs)
        {
            var spans = new List<(float, float)>();
            const float step = 0.1f, reach = LevelMetrics.WallThickness / 2f + 0.15f;
            if (w.Railing) return spans;
            foreach (var s in stairs)
            {
                if (s.Floor != w.Floor) continue;
                var hole = StairHoles.StairArea(s, reach);
                float from = -1f, to = -1f;
                for (float u = 0f; u <= w.Length + step - 0.001f; u += step)
                {
                    float at = Mathf.Min(u, w.Length);
                    if (!hole.Contains(w.At(at))) continue;
                    if (from < 0f) from = at;
                    to = at;
                }
                if (from >= 0f && to - from > 0.05f) spans.Add((Mathf.Max(0f, from - step), Mathf.Min(w.Length, to + step)));
            }
            return spans;
        }

        /// <summary>Where the ceiling lights of a room hang (pure): a grid of spots on its floor, at least one.</summary>
        public static List<Vector2> LightSpots(LevelLayout l, PlanRoom r) => LightSpots(l, r, null);

        /// <summary>As <see cref="LightSpots(LevelLayout, PlanRoom)"/>, with the way each fixture lies (<paramref name="lies"/>: along x or not).</summary>
        public static List<Vector2> LightSpots(LevelLayout l, PlanRoom r, List<bool> lies)
        {
            var list = new List<Vector2>();
            lies ??= new List<bool>();
            lies.Clear();
            var b = r.Bounds;
            var raw = new List<Vector2>();
            bool panels = CeilingGrid.Hangs(l, r);
            var fixture = panels ? CeilingGrid.FixtureOf(r.Type, l.PlanKind, l.Seed, r.Id) : CeilingFixture.Panel;
            // (a corridor is lit arm by arm, clear of its duct: a grid over the bounds of an L or a cross put rows by the walls and into the duct)
            bool arms = panels && r.Type is RoomType.Corridor or RoomType.Hall && r.Rects.Count > 0;
            var ducts = new List<Rect>();
            if (arms) LightArms(l, r, fixture, list, lies, ducts);
            else if (panels) CeilingGrid.Points(b, CeilingGrid.PitchOf(r.Type, fixture, l.Ceiling), raw); // (a suspended ceiling's grid of small fittings, as far apart as each gives)
            else
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(r.Area / RoomLighting.LampArea(r)));
                int cols = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(n * b.width / Mathf.Max(1f, b.height))));
                int rows = Mathf.Max(1, Mathf.CeilToInt(n / (float)cols));
                for (int i = 0; i < cols; i++)
                    for (int j = 0; j < rows; j++) raw.Add(new Vector2(b.xMin + b.width * (i + 0.5f) / cols, b.yMin + b.height * (j + 0.5f) / rows));
            }
            bool alongX = CeilingGrid.AlongX(b);
            // (clear of the wall's own half thickness: the plan's cells end on the wall's axis)
            const float clear = LampOffWall;
            var half = CeilingGrid.HalfOf(fixture, alongX) + new Vector2(clear, clear);
            var taken = new HashSet<Vector2>();
            bool Fits(Vector2 p)
            {
                var p3 = new Vector3(p.x, LevelLayout.FloorY(r.Floor), p.y);
                if (l.Plan.RoomAt(p3) != r) return false;
                // (whole over its own room: in a room that is not a rectangle one fell across an inner corner)
                if (panels)
                    foreach (var (cx, cz) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
                        if (l.Plan.RoomAt(p3 + new Vector3(cx * half.x, 0f, cz * half.y)) != r) return false;
                for (int f = r.Floor; f < r.Floor + r.Levels; f++) if (l.NearStair(f, p3, 0.8f)) return false;
                return true;
            }
            var misfits = new List<Vector2>();
            foreach (var spot in raw)
            {
                // (a grid's fixture lies in the ceiling's tiles; two spots of a narrow room may fall into one)
                var p = panels ? CeilingGrid.Snap(spot, fixture, alongX) : spot;
                if (panels && !taken.Add(p)) continue;
                if (Fits(p)) list.Add(p);
                else if (panels) misfits.Add(p);
            }
            // (the grid is spread over the room's bounds: in an L or a narrow arm its spot falls by a wall or outside — a
            // 46 m² corridor round a lift hung one lamp, 2026-12-17; such a fixture moves a tile or two into the room, clear
            // of every one that hangs where the grid put it)
            foreach (var p in misfits)
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1), (2, 0), (-2, 0), (0, 2), (0, -2) })
                {
                    var q = CeilingGrid.Snap(p + new Vector2(dx, dz) * CeilingGrid.Tile, fixture, alongX);
                    if (taken.Contains(q) || !Fits(q)) continue;
                    bool apart = true;
                    foreach (var o in list) apart &= (o - q).sqrMagnitude > 0.8f * 0.8f;
                    if (!apart) continue;
                    taken.Add(q);
                    list.Add(q);
                    break;
                }
            if (list.Count == 0) list.Add(new Vector2(r.Center.x, r.Center.z));
            while (lies.Count < list.Count) lies.Add(alongX);
            // a duct grate that found no cell clear of the lamps (a narrow room): the lamp moves aside along the room
            var grates = new List<Vector2Int>();
            foreach (var net in l.Vents)
                if (net.Floor == r.Floor + r.Levels - 1)
                    foreach (var g in net.Grates)
                        if (g.Room == r.Id) grates.Add(g.Cell);
            // and what stands up to the ceiling in the room (the X-ray's column, PropFootprints.ToCeiling): the lamp hangs beside it
            var columns = new List<Rect>();
            foreach (var prop in l.Props)
                if (PropFootprints.ToCeiling.TryGetValue(prop.Kind, out var part) && LevelLayout.FloorOf(prop.Position.y + 0.1f) == r.Floor + r.Levels - 1
                    && l.Plan.RoomAt(prop.Position + Vector3.up * 0.3f) == r)
                    columns.Add(PropFootprints.RectAt(part, prop.Position, prop.RotationY));
            float lampHalf = VentPlan.LampHalfOf(l, r);
            for (int i = 0; i < list.Count && (grates.Count > 0 || columns.Count > 0); i++)
            {
                // (a corridor's fixture as it lies: across a narrow arm its length would never fit)
                var foot = arms ? CeilingGrid.HalfOf(fixture, lies[i]) : new Vector2(lampHalf, lampHalf);
                bool Clear(Vector2 p)
                {
                    foreach (var d in ducts) if (d.Overlaps(Rect.MinMaxRect(p.x - foot.x, p.y - foot.y, p.x + foot.x, p.y + foot.y))) return false;
                    foreach (var c in grates) if (VentPlan.ClashesLamp(c, new List<Vector2> { p }, lampHalf)) return false;
                    float half = lampHalf + 0.08f;
                    foreach (var c in columns) if (c.Overlaps(Rect.MinMaxRect(p.x - half, p.y - half, p.x + half, p.y + half))) return false;
                    return true;
                }
                if (Clear(list[i])) continue;
                for (int s = 1; s <= 12; s++)
                {
                    float step = (s + 1) / 2 * 0.25f * (s % 2 == 0 ? -1f : 1f);
                    bool moved = false;
                    foreach (var dir in new[] { Vector2.right, Vector2.up, new Vector2(1f, 1f), new Vector2(1f, -1f) })
                    {
                        var p = list[i] + dir * step;
                        var p3 = new Vector3(p.x, LevelLayout.FloorY(r.Floor), p.y);
                        bool inside = l.Plan.RoomAt(p3) == r;
                        foreach (var (cx, cz) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
                            inside &= l.Plan.RoomAt(p3 + new Vector3(cx * foot.x, 0f, cz * foot.y)) == r;
                        // (clear of the other fixtures too: a grid lamp moved into an L's arm hangs a tile or two from its neighbour)
                        bool apart = true;
                        for (int j = 0; j < list.Count; j++) apart &= j == i || (list[j] - p).sqrMagnitude > 0.8f * 0.8f;
                        if (!Clear(p) || !inside || (panels && !apart)) continue;
                        list[i] = p;
                        moved = true;
                        break;
                    }
                    if (moved) break;
                }
            }
            return list;
        }

        /// <summary>A fixture's side keeps this far from the plan's line of a wall (its half thickness and a hair), and this far from a duct.</summary>
        const float LampOffWall = LevelMetrics.WallThickness / 2f + 0.01f, LampOffDuct = 0.05f;

        /// <summary>
        /// A corridor's fixtures (pure): in each of its rectangles, the longest first, rows along it — the fixtures lie
        /// along it too —, spread over the width its duct leaves free (<see cref="UtilityPlan.DuctStrip"/>), in the
        /// ceiling's tiles where a tile clears both the wall and the duct. A spot by one that hangs already (where two
        /// arms meet) is left out; one that does not fit moves a tile or two along the arm. <paramref name="ducts"/>: the strips.
        /// </summary>
        static void LightArms(LevelLayout l, PlanRoom r, CeilingFixture fixture, List<Vector2> list, List<bool> lies, List<Rect> ducts)
        {
            float pitch = CeilingGrid.PitchOf(r.Type, fixture, l.Ceiling), floor = LevelLayout.FloorY(r.Floor);
            var arms = new List<(Rect rect, bool alongX, float low)>();
            foreach (var cells in r.Rects)
            {
                var rect = new Rect(cells.xMin * HousePlan.Res, cells.yMin * HousePlan.Res, cells.width * HousePlan.Res, cells.height * HousePlan.Res);
                bool duct = UtilityPlan.DuctStrip(l, r, cells, out var line, out bool alongX);
                if (duct) ducts.Add(line);
                arms.Add((rect, alongX, duct ? (alongX ? line.yMax : line.xMax) + LampOffDuct : float.NaN));
            }
            // (the order of equals by where they lie: a sort of its own would leave it open)
            arms.Sort((p, q) =>
            {
                int by = Mathf.Max(q.rect.width, q.rect.height).CompareTo(Mathf.Max(p.rect.width, p.rect.height));
                return by != 0 ? by : p.rect.xMin != q.rect.xMin ? p.rect.xMin.CompareTo(q.rect.xMin) : p.rect.yMin.CompareTo(q.rect.yMin);
            });
            foreach (var (rect, alongX, low) in arms)
            {
                var half = CeilingGrid.HalfOf(fixture, alongX);
                float wide = alongX ? half.y : half.x; // (half the fixture across the arm)
                float from = alongX ? rect.xMin : rect.yMin, length = alongX ? rect.width : rect.height;
                float edge = alongX ? rect.yMin : rect.xMin, across = alongX ? rect.height : rect.width;
                float hi = edge + across - LampOffWall, lo = float.IsNaN(low) || hi - low < 2f * wide ? edge + LampOffWall : low;
                int along = Mathf.Max(1, Mathf.RoundToInt(length / pitch)), rows = Mathf.Max(1, Mathf.RoundToInt((hi - lo) / pitch));
                Vector2 Place(float u, float v) => alongX ? new Vector2(u, v) : new Vector2(v, u);
                bool Fits(Vector2 p)
                {
                    foreach (var (cx, cz) in new[] { (0f, 0f), (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
                        if (l.Plan.RoomAt(new Vector3(p.x + cx * (half.x + LampOffWall), floor, p.y + cz * (half.y + LampOffWall))) != r) return false;
                    if (l.NearStair(r.Floor, new Vector3(p.x, floor, p.y), 0.8f)) return false;
                    foreach (var d in ducts) if (d.Overlaps(Rect.MinMaxRect(p.x - half.x, p.y - half.y, p.x + half.x, p.y + half.y))) return false;
                    foreach (var o in list) if ((o - p).sqrMagnitude < pitch * pitch * 0.36f) return false;
                    return true;
                }
                for (int j = 0; j < rows; j++)
                {
                    float v = lo + (hi - lo) * (j + 0.5f) / rows;
                    var tile = CeilingGrid.Snap(Place(from, v), fixture, alongX);
                    float inTile = alongX ? tile.y : tile.x;
                    if (inTile - wide >= lo && inTile + wide <= hi) v = inTile;
                    for (int i = 0; i < along; i++)
                    {
                        float u = from + length * (i + 0.5f) / along;
                        foreach (int step in new[] { 0, 1, -1, 2, -2 })
                        {
                            tile = CeilingGrid.Snap(Place(u + step * CeilingGrid.Tile, v), fixture, alongX);
                            var p = Place(alongX ? tile.x : tile.y, v);
                            if (!Fits(p)) continue;
                            list.Add(p);
                            lies.Add(alongX);
                            break;
                        }
                    }
                }
            }
            if (list.Count > 0) return;
            // (none fitted — a stub by the stairs, a room of a few cells: the place nearest the middle where one hangs whole)
            float nearest = float.PositiveInfinity;
            var best = Vector2.zero;
            bool lying = false;
            foreach (var (rect, alongX, _) in arms)
                foreach (bool lie in new[] { alongX, !alongX })
                {
                    var half = CeilingGrid.HalfOf(fixture, lie) + new Vector2(LampOffWall, LampOffWall);
                    for (float x = rect.xMin + 0.25f; x < rect.xMax; x += 0.25f)
                        for (float z = rect.yMin + 0.25f; z < rect.yMax; z += 0.25f)
                        {
                            float off = (new Vector2(x, z) - new Vector2(r.Center.x, r.Center.z)).sqrMagnitude;
                            if (off >= nearest - 1e-4f) continue;
                            bool whole = l.Plan.RoomAt(new Vector3(x, floor, z)) == r;
                            foreach (var (cx, cz) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
                                whole = whole && l.Plan.RoomAt(new Vector3(x + cx * half.x, floor, z + cz * half.y)) == r;
                            var foot = Rect.MinMaxRect(x - half.x, z - half.y, x + half.x, z + half.y);
                            foreach (var d in ducts) whole = whole && !d.Overlaps(foot);
                            if (!whole) continue;
                            nearest = off;
                            best = new Vector2(x, z);
                            lying = lie;
                        }
                }
            if (float.IsPositiveInfinity(nearest)) return;
            list.Add(best);
            lies.Add(lying);
        }

        /// <summary>
        /// Windows along the straight outer walls (pure): every ~5 m where a window fits clear of the wall's ends and its
        /// openings; the yaw turns the window's interior side (local +Z) into the building.
        /// </summary>
        public static List<(Vector3 pos, float yaw, float width)> WindowSpots(LevelLayout l)
        {
            var list = new List<(Vector3, float, float)>();
            foreach (var c in WindowCuts(l)) list.Add((c.pos, c.yaw, c.width));
            return list;
        }

        /// <summary>The windows as cuts in the walls (pure): where (centre, yaw), in which wall, how far along it and how wide.
        /// A program-first hospital's rooms are narrow along the facade: a wall too short for the wide window takes the narrow one
        /// (<see cref="LevelMetrics.NarrowWindowWidth"/>).</summary>
        public static List<(Vector3 pos, float yaw, int wall, float at, float width)> WindowCuts(LevelLayout l)
        {
            var list = new List<(Vector3, float, int, float, float)>();
            var roomOf = new List<int>(); // the room each window lights (a kitchen keeps one when windows are few)
            var plan = l.Plan;
            const float spacing = 5f, side = 0.9f, narrowSide = 0.6f; // (the least wall beside a window: a wide one, a narrow one)
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (!w.Exterior || w.Shaped || w.Railing || w.Floor < plan.Ground) continue; // (under the ground: none)
                bool narrow = plan.FromBrief && w.Length < LevelMetrics.WindowWidth + 2f * side;
                float width = narrow ? LevelMetrics.NarrowWindowWidth : LevelMetrics.WindowWidth, beside = narrow ? narrowSide : side;
                if (w.Length < width + 2f * beside) continue;
                float clear = width / 2f + beside - (narrow ? 0.001f : 0f); // (a wall just long enough takes a narrow one in its middle)
                var d = w.Dir;
                var n = new Vector2(-d.y, d.x);
                var mid = w.At(w.Length / 2f);
                var c = HousePlan.CellOf(mid + n * (HousePlan.Res * 0.5f));
                var k = plan.KindAt(w.Floor, c.x, c.y);
                if (k != CellKind.Room && k != CellKind.Void) n = -n;
                int count = Mathf.Max(1, Mathf.FloorToInt((w.Length - 2f * side) / spacing));
                var openings = plan.OpeningsOf(i);
                for (int j = 0; j < count; j++)
                {
                    float at = w.Length * (j + 0.5f) / count;
                    bool free = at > clear && at < w.Length - clear;
                    foreach (var o in openings) if (Mathf.Abs(o.At - at) < o.Width / 2f + clear) free = false;
                    if (!free) continue;
                    var p = w.At(at);
                    // nor behind a fire ladder going up past it to a roof terrace
                    if (plan.FireLadders.Exists(f => f.Floor > w.Floor && Mathf.Abs(Vector2.Dot(p - f.At, (Vector2)f.Out)) < 0.5f
                        && Mathf.Abs(Vector2.Dot(p - f.At, f.Along)) < (width + PlanFireLadder.Gap) / 2f)) continue;
                    // a window opens into a room (or an atrium), never into a pocket behind a slanted or round wall
                    var inside = HousePlan.CellOf(p + n * (HousePlan.Res * 0.5f));
                    var ik = plan.KindAt(w.Floor, inside.x, inside.y);
                    if (ik != CellKind.Room && ik != CellKind.Void) continue;
                    // never behind a staircase (its flights and balusters stood across the glass)
                    bool stair = false;
                    foreach (float u in new[] { -width / 2f, 0f, width / 2f })
                    {
                        var q = p + d * u + n * 0.3f;
                        stair |= l.NearStair(w.Floor, new Vector3(q.x, 0f, q.y), 0.2f);
                    }
                    if (stair) continue;
                    // nobody looks into a restroom, a changing room, the vault, the hidden room, the prison or the robots' own rooms from the street; a storeroom has none either: its
                    // racks stand along every wall, as a hospital's clean and dirty utilities' shelves and sinks do (a storeroom alone in its block had windows on three walls and no rack — play of 2026-12-06)
                    if (ik == CellKind.Room)
                    {
                        int id = plan.IdAt(w.Floor, inside.x, inside.y);
                        if (id == l.VaultRoom || id == l.HiddenRoom || (id >= 0 && id < plan.Rooms.Count && plan.Rooms[id].Claim is BriefClaim.MainJob or BriefClaim.Charging or BriefClaim.ControlRoom) || (id >= 0 && id < plan.Rooms.Count && plan.Rooms[id].Type is RoomType.Restroom or RoomType.LockerRoom or RoomType.Storage or RoomType.PaintBooth or RoomType.Workshop or RoomType.Utility or RoomType.Operating or RoomType.Imaging or RoomType.Morgue or RoomType.Pharmacy or RoomType.Archive or RoomType.CleanUtility or RoomType.DirtyUtility or RoomType.Prison or RoomType.Bathroom or RoomType.FlatHall)) continue; // the hall's street wall is its doors; theatres, X-ray rooms and the morgue are shut in
                    }
                    roomOf.Add(plan.IdAt(w.Floor, inside.x, inside.y));
                    list.Add((new Vector3(p.x, LevelLayout.FloorY(w.Floor) + LevelMetrics.WindowCenterY, p.y), Mathf.Atan2(n.x, n.y) * Mathf.Rad2Deg, i, at, width));
                }
            }
            if (l.WindowLimit >= 0 && list.Count > l.WindowLimit)
            {
                // a few windows only: which ones from the house's own stream, kept in facade order
                var rng = new System.Random(LevelRandom.Mix(l.Seed, (int)RandomChannel.Windows, 1));
                var keep = new List<int>();
                for (int i = 0; i < list.Count; i++) keep.Add(i);
                for (int i = keep.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (keep[i], keep[j]) = (keep[j], keep[i]); }
                // every kitchen keeps a window: the first of each in the shuffled order goes to the front
                var lit = new HashSet<int>();
                var first = new List<int>();
                foreach (int i in keep)
                {
                    int r = roomOf[i];
                    if (r >= 0 && r < plan.Rooms.Count && plan.Rooms[r].Type == RoomType.Kitchen && lit.Add(r)) first.Add(i);
                }
                keep.RemoveAll(first.Contains);
                keep.InsertRange(0, first);
                keep.RemoveRange(l.WindowLimit, keep.Count - l.WindowLimit);
                keep.Sort();
                var picked = new List<(Vector3, float, int, float, float)>();
                foreach (int i in keep) picked.Add(list[i]);
                return picked;
            }
            return list;
        }
    }
}
