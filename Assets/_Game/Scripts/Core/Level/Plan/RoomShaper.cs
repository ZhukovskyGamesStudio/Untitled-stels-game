using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// Shaped rooms: convex corners cut or rounded (rotundas, octagons), and the summary of the plan's room outlines.
    /// </summary>
    internal static class RoomShaper
    {
        /// <summary>
        /// Cuts or rounds some convex corners of a room; near-square rooms may become a rotunda or an octagon (all four
        /// corners, leaving straight middles for doorways). The space behind a shaped wall becomes a sealed pocket.
        /// Never the corner of a staircase or the lobby's hatch.
        /// </summary>
        internal static void Shape(PlanContext c, PlanRoom room, PlanRegion reg, System.Random rng)
        {
            if (reg.Type is RoomType.Corridor or RoomType.Utility) return;
            // a cut corner or a rotunda takes up to a fifth of the floor: never below the type's smallest size
            if (reg.Cells.Count / (float)(M * M) * 0.78f < RoomRules.MinArea(reg.Type, c.B.RoomTypeRules)) return;
            var b = RegionGrid.BoundsOf(reg.Cells);
            bool rect = reg.Cells.Count == b.width * b.height;
            float minSide = Mathf.Min(b.width, b.height) / (float)M;
            double roll = rng.NextDouble();
            double rotundaChance = reg.Type is RoomType.Meeting or RoomType.Lobby or RoomType.Lounge or RoomType.Hall ? c.B.RotundaChance * 2.0 : c.B.RotundaChance;
            if (rect && reg.Hall < 0 && minSide >= 7f && Mathf.Max(b.width, b.height) <= Mathf.Min(b.width, b.height) * 1.3f && roll < rotundaChance)
            {
                bool round = rng.Next(2) == 0;
                float cut = (minSide - 3.2f) / 2f;
                foreach (var corner in Corners(b))
                    CutCorner(c, room, corner.p, corner.e1, corner.e2, cut, round);
                room.Shape = round ? RoomShape.Rotunda : RoomShape.Octagon;
                return;
            }
            if (roll > c.B.CornerCutChance + rotundaChance || reg.Cells.Count < 20 * M * M) return;
            foreach (var corner in ConvexCorners(c.Plan, room.Floor, room.Id, reg.Cells))
            {
                if (rng.NextDouble() > 0.5) continue;
                float cut = Mathf.Min(1.5f + (float)rng.NextDouble() * 2.5f, minSide * 0.4f);
                if (cut < 1f) continue;
                CutCorner(c, room, corner.p, corner.e1, corner.e2, cut, rng.Next(3) == 0);
            }
        }

        internal struct Corner { public Vector2Int p; public Vector2Int e1, e2; }

        static IEnumerable<Corner> Corners(RectInt b)
        {
            yield return new Corner { p = new Vector2Int(b.xMin, b.yMin), e1 = Vector2Int.right, e2 = Vector2Int.up };
            yield return new Corner { p = new Vector2Int(b.xMax, b.yMin), e1 = Vector2Int.left, e2 = Vector2Int.up };
            yield return new Corner { p = new Vector2Int(b.xMin, b.yMax), e1 = Vector2Int.right, e2 = Vector2Int.down };
            yield return new Corner { p = new Vector2Int(b.xMax, b.yMax), e1 = Vector2Int.left, e2 = Vector2Int.down };
        }

        /// <summary>Grid points where only one of the four surrounding cells is the room: its convex corners.</summary>
        static List<Corner> ConvexCorners(HousePlan plan, int f, int id, List<Vector2Int> cells)
        {
            var list = new List<Corner>();
            var set = new HashSet<Vector2Int>(cells);
            foreach (var p in cells)
                for (int sx = 0; sx <= 1; sx++)
                    for (int sz = 0; sz <= 1; sz++)
                    {
                        var g = new Vector2Int(p.x + sx, p.y + sz); // grid point at a corner of cell p
                        int inside = 0;
                        for (int dx = -1; dx <= 0; dx++)
                            for (int dz = -1; dz <= 0; dz++) if (set.Contains(new Vector2Int(g.x + dx, g.y + dz))) inside++;
                        if (inside != 1) continue;
                        var e1 = new Vector2Int(sx == 0 ? 1 : -1, 0);
                        var e2 = new Vector2Int(0, sz == 0 ? 1 : -1);
                        list.Add(new Corner { p = g, e1 = e1, e2 = e2 });
                    }
            return list;
        }

        static void CutCorner(PlanContext c, PlanRoom room, Vector2Int p, Vector2Int e1, Vector2Int e2, float cut, bool round)
        {
            var plan = c.Plan;
            int n = Mathf.CeilToInt(cut * M);
            // The whole corner square must be this room (on every storey it spans) and free of stairs and the hatch.
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    var cell = p + e1 * i + e2 * j + new Vector2Int(e1.x < 0 ? -1 : 0, e2.y < 0 ? -1 : 0);
                    if (plan.KindAt(room.Floor, cell.x, cell.y) != CellKind.Room || plan.IdAt(room.Floor, cell.x, cell.y) != room.Id) return;
                }
            var origin = new Vector2(p.x / (float)M, p.y / (float)M);
            var u = new Vector2(e1.x, e1.y);
            var v = new Vector2(e2.x, e2.y);
            var square = Rect.MinMaxRect(Mathf.Min(origin.x, origin.x + (u.x + v.x) * cut), Mathf.Min(origin.y, origin.y + (u.y + v.y) * cut),
                                         Mathf.Max(origin.x, origin.x + (u.x + v.x) * cut), Mathf.Max(origin.y, origin.y + (u.y + v.y) * cut));
            foreach (var h in c.Halls)
            {
                if (h.floor != room.Floor && h.floor + 1 != room.Floor) continue;
                var hr = new Rect(h.hall.x / (float)M, h.hall.y / (float)M, h.hall.width / (float)M, h.hall.height / (float)M);
                if (hr.Overlaps(square)) return;
            }
            if (room.Floor == 0)
            {
                var lobby = new Rect(c.Lobby.x / (float)M, c.Lobby.y / (float)M, c.Lobby.width / (float)M, c.Lobby.height / (float)M);
                var hatch = new Rect(lobby.center - Vector2.one * 1.5f, Vector2.one * 3f);
                if (hatch.Overlaps(square)) return;
            }
            // Pocket: cells whose centre is behind the shaped wall (with a margin, so the room's cells are all usable).
            const float margin = 0.3f;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    var cell = p + e1 * i + e2 * j + new Vector2Int(e1.x < 0 ? -1 : 0, e2.y < 0 ? -1 : 0);
                    var centre = HousePlan.CellCenter(cell.x, cell.y) - origin;
                    float a = Vector2.Dot(centre, u), b = Vector2.Dot(centre, v);
                    bool behind = round
                        ? (a - cut) * (a - cut) + (b - cut) * (b - cut) > (cut - margin) * (cut - margin) && a < cut && b < cut
                        : a + b < cut + margin * 1.41f;
                    if (!behind) continue;
                    for (int lv = 0; lv < room.Levels; lv++) plan.Set(room.Floor + lv, cell.x, cell.y, CellKind.Pocket, room.Id);
                }
            if (!round) { room.Shaped.Add((origin + u * cut, origin + v * cut)); return; }
            var centreArc = origin + (u + v) * cut;
            int steps = Mathf.Max(3, Mathf.CeilToInt(cut * Mathf.PI / 2f / 0.8f));
            Vector2 Point(int k)
            {
                float t = Mathf.PI + k / (float)steps * Mathf.PI / 2f;
                return centreArc + cut * (Mathf.Cos(t) * u + Mathf.Sin(t) * v);
            }
            for (int k = 0; k < steps; k++) room.Shaped.Add((Point(k), Point(k + 1)));
        }

        /// <summary>Area, bounds and a centre point (the room cell furthest from its walls).</summary>
        public static void Summarize(HousePlan plan, PlanRoom room, List<(int floor, Rect area)> avoid = null)
        {
            int f = room.Floor;
            var cells = new List<Vector2Int>();
            int x0 = int.MaxValue, z0 = int.MaxValue, x1 = int.MinValue, z1 = int.MinValue;
            for (int x = 0; x < plan.NX; x++)
                for (int z = 0; z < plan.NZ; z++)
                    if (plan.KindAt(f, x, z) == CellKind.Room && plan.IdAt(f, x, z) == room.Id)
                    {
                        cells.Add(new Vector2Int(x, z));
                        x0 = Mathf.Min(x0, x); z0 = Mathf.Min(z0, z); x1 = Mathf.Max(x1, x); z1 = Mathf.Max(z1, z);
                    }
            room.Area = cells.Count * HousePlan.Res * HousePlan.Res;
            if (cells.Count == 0) return;
            room.Bounds = Rect.MinMaxRect(x0 * HousePlan.Res, z0 * HousePlan.Res, (x1 + 1) * HousePlan.Res, (z1 + 1) * HousePlan.Res);
            // distance to the nearest non-room cell (BFS from the room's border)
            var dist = new Dictionary<Vector2Int, int>();
            var q = new Queue<Vector2Int>();
            var set = new HashSet<Vector2Int>(cells);
            foreach (var p in cells)
                foreach (var d in FloorZoner.Dirs4)
                    if (!set.Contains(p + d)) { dist[p] = 0; q.Enqueue(p); break; }
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var d in FloorZoner.Dirs4)
                {
                    var n = p + d;
                    if (!set.Contains(n) || dist.ContainsKey(n)) continue;
                    dist[n] = dist[p] + 1;
                    q.Enqueue(n);
                }
            }
            var mid = new Vector2((x0 + x1) / 2f, (z0 + z1) / 2f);
            Vector2Int best = cells[0];
            float score = float.MinValue;
            foreach (var p in cells)
            {
                if (avoid != null)
                {
                    var cp = HousePlan.CellCenter(p.x, p.y);
                    bool skip = false;
                    foreach (var (floor, area) in avoid) if (floor == f && area.Contains(cp)) skip = true;
                    if (skip) continue;
                }
                float s = dist[p] * 4f - (p - mid).magnitude;
                if (s > score) { score = s; best = p; }
            }
            var cc = HousePlan.CellCenter(best.x, best.y);
            room.Center = new Vector3(cc.x, LevelLayout.FloorY(f), cc.y);
        }

        /// <summary>Gives a room its square corners back (its pockets become its floor again).</summary>
        internal static void Unshape(HousePlan plan, PlanRoom room)
        {
            for (int lv = 0; lv < room.Levels; lv++)
                for (int x = 0; x < plan.NX; x++)
                    for (int z = 0; z < plan.NZ; z++)
                        if (plan.KindAt(room.Floor + lv, x, z) == CellKind.Pocket && plan.IdAt(room.Floor + lv, x, z) == room.Id)
                            plan.Set(room.Floor + lv, x, z, lv == 0 ? CellKind.Room : CellKind.Void, room.Id);
            room.Shaped.Clear();
            if (room.Shape is RoomShape.Rotunda or RoomShape.Octagon) room.Shape = RoomShape.Rect;
            Summarize(plan, room);
        }
    }
}
