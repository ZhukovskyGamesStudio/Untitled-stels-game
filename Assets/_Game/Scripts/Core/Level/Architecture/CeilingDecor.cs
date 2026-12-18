using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;
using static Stealth.Level.DecorGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The ceilings: the rooms' own ceiling looks, the style's grid of beams, trays and coffers that keeps clear of the lamps,
    /// the stair holes and the ducts' grates, and the ceiling finish quads.
    /// </summary>
    public static class CeilingDecor
    {
        /// <summary>Ceilings of their own (<see cref="RoomLook.Ceiling"/>): a finish just under the style's, over the whole room.</summary>
        internal static void PlanRoomCeilings(List<DecorPiece> list, LevelShell shell, LevelLayout l, StyleGeometry g)
        {
            if (g.RoomLooks == null || g.RoomLooks.Length == 0) return;
            foreach (var room in l.Rooms)
            {
                int k = DecorLooks.CeilingLookOf(room, g, l);
                if (k < 0) continue;
                float y = LevelLayout.FloorY(room.Floor + room.Levels - 1) + LevelMetrics.WallHeight - CeilingGrid.TileDrop; // (a hall's: on its top storey)
                // (round the duct grates' holes: a grate under a ceiling of tiles was a lid hanging from a ceiling with no way up)
                var holes = shell.HolesOver(room.Floor);
                foreach (var s in l.Stairs) if (s.Floor == room.Floor) holes.Add(StairHoles.HoleOf(s));
                // (and round the hammer's holes in the floor above it)
                foreach (var (hole, floor) in shell.FloorHoles) if (floor == room.Floor + room.Levels) holes.Add(hole);
                foreach (var whole in CeilingAreas(l, room))
                    foreach (var (a, b) in CutHoles(whole.min, whole.max, holes))
                    {
                        var r = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.CeilingFinish, Variant = k + 1,
                            Position = new Vector3(r.center.x, y, r.center.y),
                            Rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward),
                            Scale = new Vector3(r.width, r.height, 1f),
                            Surface = new Vector4(r.width, r.height, r.xMin, r.yMin),
                        });
                    }
            }
        }

        /// <summary>
        /// The whole ceiling of a room as rectangles (pure): its cells and those of its pockets behind slanted and round
        /// walls — the wall cuts them at an angle, and the half on the room's side is its ceiling too. (The trays' rectangles,
        /// <see cref="CeilingRects"/>, leave the narrow parts and the pockets out: the style's plaster showed there.)
        /// </summary>
        public static List<Rect> CeilingAreas(LevelLayout l, PlanRoom room)
        {
            var plan = l.Plan;
            const int margin = 2;
            int x0 = Mathf.FloorToInt(room.Bounds.xMin / HousePlan.Res) - margin, z0 = Mathf.FloorToInt(room.Bounds.yMin / HousePlan.Res) - margin;
            int nx = Mathf.RoundToInt(room.Bounds.width / HousePlan.Res) + 2 * margin, nz = Mathf.RoundToInt(room.Bounds.height / HousePlan.Res) + 2 * margin;
            bool Ours(int x, int z) => plan.KindAt(room.Floor, x0 + x, z0 + z) is CellKind.Room or CellKind.Pocket && plan.IdAt(room.Floor, x0 + x, z0 + z) == room.Id;
            var list = new List<Rect>();
            foreach (var r in LevelGeometry.Rectangles(nx, nz, Ours))
                list.Add(new Rect((x0 + r.x) * HousePlan.Res, (z0 + r.y) * HousePlan.Res, r.width * HousePlan.Res, r.height * HousePlan.Res));
            return list;
        }

        internal static void PlanCeilings(List<DecorPiece> list, LevelLayout l, CeilingKind kind, StyleGeometry g = null)
        {
            var alongZ = Quaternion.LookRotation(Vector3.right);   // local X → world Z
            var alongX = Quaternion.LookRotation(Vector3.forward); // local X → world X
            foreach (var room in l.Rooms)
            {
                if (DecorLooks.CeilingLookOf(room, g, l) >= 0) continue; // a ceiling of its own: nothing hangs under it
                var lamps = LevelGeometry.LightSpots(l, room);
                lamps.AddRange(GratesOf(l, room)); // and of the duct grates (a tray over a grate shut the way up)
                // a beam along z at x (or along x at z) keeps clear of the lamps it passes; shifted aside or left out
                float? Dodge(float at, bool alongZ, Rect r)
                {
                    foreach (float shift in new[] { 0f, 1.25f, -1.25f })
                    {
                        float v = at + shift;
                        bool hit = false;
                        foreach (var p in lamps)
                        {
                            float across = alongZ ? p.x : p.y, along = alongZ ? p.y : p.x;
                            float lo = alongZ ? r.yMin : r.xMin, hi = alongZ ? r.yMax : r.xMax;
                            if (Mathf.Abs(across - v) < 1.0f && along > lo - 0.7f && along < hi + 0.7f) hit = true;
                        }
                        if (!hit && v > (alongZ ? r.xMin : r.yMin) + 0.5f && v < (alongZ ? r.xMax : r.yMax) - 0.5f) return v;
                    }
                    return null;
                }
                float ceilingY = LevelLayout.FloorY(room.Floor + room.Levels - 1) + LevelMetrics.WallHeight;
                foreach (var r in CeilingRects(l, room))
                {
                    float y = ceilingY;
                    var c = new Vector3(r.center.x, y, r.center.y);
                    float spanX = r.width - T;
                    switch (kind)
                    {
                        case CeilingKind.Trays:
                            if (r.height < 4f || Dodge(c.z + Mathf.Min(1.6f, r.height / 2f - 0.6f), false, r) is not float tz) break;
                            var at = new Vector3(c.x, y, tz);
                            list.Add(new DecorPiece { Kind = DecorKind.Tray, Position = at, Rotation = alongX, Scale = new Vector3(spanX, 1f, 1f) });
                            for (float u = -spanX / 2f + 1f; u < spanX / 2f; u += 2f)
                                list.Add(new DecorPiece { Kind = DecorKind.TrayHanger, Position = at + Vector3.right * u, Rotation = alongX, Scale = Vector3.one });
                            break;
                    }
                }
            }
        }

        /// <summary>The middles of the duct grates in a room's ceiling (on its top storey).</summary>
        public static List<Vector2> GratesOf(LevelLayout l, PlanRoom room)
        {
            var list = new List<Vector2>();
            int f = room.Floor + room.Levels - 1;
            if (l.Vents == null) return list;
            foreach (var net in l.Vents)
                if (net.Floor == f)
                    foreach (var g in net.Grates)
                        if (g.Room == room.Id) list.Add(new Vector2(g.Position.x, g.Position.z));
            return list;
        }

        /// <summary>
        /// The ceiling of a room as rectangles (pure): its floor's cells minus pockets and the holes of stairs on any of its
        /// storeys, merged; only rectangles big enough to carry beams (3 × 3 m).
        /// </summary>
        public static List<Rect> CeilingRects(LevelLayout l, PlanRoom room)
        {
            var plan = l.Plan;
            var list = new List<Rect>();
            int x0 = Mathf.FloorToInt(room.Bounds.xMin / HousePlan.Res), z0 = Mathf.FloorToInt(room.Bounds.yMin / HousePlan.Res);
            int nx = Mathf.RoundToInt(room.Bounds.width / HousePlan.Res), nz = Mathf.RoundToInt(room.Bounds.height / HousePlan.Res);
            bool Solid(int x, int z)
            {
                int cx = x0 + x, cz = z0 + z;
                if (plan.KindAt(room.Floor, cx, cz) != CellKind.Room || plan.IdAt(room.Floor, cx, cz) != room.Id) return false;
                var p = HousePlan.CellCenter(cx, cz);
                var p3 = new Vector3(p.x, 0f, p.y);
                for (int f = room.Floor; f < room.Floor + room.Levels; f++)
                    foreach (var s in l.Stairs)
                        if (s.Floor == f && StairHoles.StairArea(s, 0.3f).Contains(p)) return false;
                return true;
            }
            foreach (var r in LevelGeometry.Rectangles(nx, nz, Solid))
            {
                var rect = new Rect((x0 + r.x) * HousePlan.Res, (z0 + r.y) * HousePlan.Res, r.width * HousePlan.Res, r.height * HousePlan.Res);
                if (rect.width >= 3f && rect.height >= 3f) list.Add(rect);
            }
            return list;
        }

        /// <summary>
        /// Ceiling finish: the underside of every slab above a floor (so the stair holes stay open) and, on the top floor,
        /// the whole roof.
        /// </summary>
        internal static void PlanCeilingFinish(List<DecorPiece> list, LevelShell shell, LevelLayout l)
        {
            void Quad(Vector2 min, Vector2 max, float y)
            {
                var size = max - min;
                list.Add(new DecorPiece
                {
                    Kind = DecorKind.CeilingFinish,
                    Position = new Vector3((min.x + max.x) / 2f, y - 0.008f, (min.y + max.y) / 2f),
                    Rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward),
                    Scale = new Vector3(size.x, size.y, 1f),
                    Surface = new Vector4(size.x, size.y, min.x, min.y),
                });
            }
            // (the ceilings have holes where the duct grates are: the finish goes round them)
            void Holed(Vector2 min, Vector2 max, float y, int floor)
            {
                foreach (var (a, b) in CutHoles(min, max, shell.HolesOver(floor))) Quad(a, b, y);
            }
            foreach (var r in shell.Floors)
                if (r.Floor >= 1) Holed(r.Min, r.Max, r.Y - LevelMetrics.SlabThickness, r.Floor - 1);
            foreach (var r in shell.Boards)
                if (r.Floor >= 1) Holed(r.Min, r.Max, r.Y - LevelMetrics.SlabThickness, r.Floor - 1);
            // under the roof: the top floor's rooms, pockets and atrium tops
            var plan = l.Plan;
            int top = l.Floors - 1;
            foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, (x, z) => plan.KindAt(top, x, z) != CellKind.Outside))
                Holed(new Vector2(r.xMin, r.yMin) * HousePlan.Res, new Vector2(r.xMax, r.yMax) * HousePlan.Res, LevelLayout.FloorY(top) + LevelMetrics.WallHeight, top);
        }
    }
}
