using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Which cells of the plan the light in the sky (the sun, the moon) can fall into at all (pure): the surfaces of the others lie in
    /// the house's own shadow whatever its doors do, so the shader does not look their pixels up in the sky's shadow map
    /// (<see cref="LightGrid.NoSky"/>, StealthMainLight). Only ever wrong on the safe side: every door, window and gap counts
    /// as open from the floor to the ceiling and a little wider than it is, and nothing outside the house shades it.
    /// A breach in a wall and a hole knocked in a floor are ways in like the others: the house is asked again with them.
    /// </summary>
    public static class SkyRooms
    {
        /// <summary>How much wider than itself, on either side, a gap in a wall counts (cells).</summary>
        const int Margin = 1;

        /// <summary>
        /// Whether a thing in this box stands whole in rooms the light in the sky falls into nowhere (<paramref name="dark"/>,
        /// by room, as <see cref="Dark"/> tells): its middle and its corners on the plan, at its foot and at its top.
        /// </summary>
        public static bool AllDark(HousePlan plan, bool[] dark, Bounds box)
        {
            bool In(float x, float y, float z)
            {
                var room = plan.RoomAt(new Vector3(x, y, z));
                return room != null && room.Id >= 0 && room.Id < dark.Length && dark[room.Id];
            }
            float low = box.min.y + 0.3f, high = Mathf.Max(low, box.max.y - 0.3f);
            foreach (float y in new[] { low, high })
                if (!In(box.center.x, y, box.center.z) || !In(box.min.x, y, box.min.z) || !In(box.max.x, y, box.min.z)
                    || !In(box.min.x, y, box.max.z) || !In(box.max.x, y, box.max.z)) return false;
            return true;
        }

        /// <summary>
        /// Per cell of the grid (floor by floor, row by row along z), its neighbours' answers with its own: whether light
        /// travelling along <paramref name="shines"/> can fall into it past the house's walls and slabs.
        /// <paramref name="grid"/> is the house's own, with the stairs' holes in its slabs; <paramref name="openings"/> the
        /// plan's as they are now, the breaches among them (a copy: this runs off the main thread); <paramref name="knocked"/>
        /// the holes knocked in the slabs since (metres, and the floor whose slab it is: <see cref="LevelShell.FloorHoles"/>).
        /// </summary>
        public static bool[] Lit(LevelLayout layout, LightGrid grid, Vector3 shines, IReadOnlyList<PlanOpening> openings, IReadOnlyList<(Rect hole, int floor)> knocked = null)
        {
            var lit = new bool[grid.Count];
            var flat = new Vector2(-shines.x, -shines.z); // (towards the light, on the plan)
            float across = flat.magnitude;
            if (shines.y > -0.05f || across < 0.05f)
            {
                System.Array.Fill(lit, true); // (from below, or straight down: nothing is said)
                return lit;
            }
            // (a ray that starts on the floor stays under the slab over it the longest)
            float reach = LevelMetrics.FloorHeight * across / -shines.y / HousePlan.Res;
            var gaps = Gaps(layout, grid, openings);
            // the ways up through the slabs: the grid's own (stairs, atriums), the hatch down into the sealed room, what was knocked
            var up = new bool[grid.Count];
            for (int f = 0; f < grid.Floors; f++)
                for (int z = 0; z < grid.NZ; z++)
                    for (int x = 0; x < grid.NX; x++) up[(f * grid.NZ + z) * grid.NX + x] = (grid.CellAt(f, x, z) & LightGrid.OpenUp) != 0u;
            void Hole(Rect hole, int over) // (whatever cell it touches)
            {
                if (over < 1 || over > grid.Floors) return;
                for (int z = Mathf.Max(0, Mathf.FloorToInt(hole.yMin / HousePlan.Res)); z < Mathf.Min(grid.NZ, Mathf.CeilToInt(hole.yMax / HousePlan.Res)); z++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(hole.xMin / HousePlan.Res)); x < Mathf.Min(grid.NX, Mathf.CeilToInt(hole.xMax / HousePlan.Res)); x++)
                        up[((over - 1) * grid.NZ + z) * grid.NX + x] = true;
            }
            if (layout.SealedRoom >= 0 && layout.SealedRoom < layout.Plan.Rooms.Count) Hole(layout.SealedHole, layout.Plan.Rooms[layout.SealedRoom].Floor + 1);
            // (the ducts run over the walls between the rooms: light that falls through a knocked hole into one goes on over the next room)
            bool[] duct = null;
            if (knocked != null)
                foreach (var (hole, over) in knocked)
                {
                    Hole(hole, over);
                    if (over < 1 || over > layout.Vents.Count || over > grid.Floors) continue;
                    duct ??= new bool[grid.Count];
                    foreach (var c in layout.Vents[over - 1].Hollow)
                        if (c.x >= 0 && c.y >= 0 && c.x < grid.NX && c.y < grid.NZ) duct[((over - 1) * grid.NZ + c.y) * grid.NX + c.x] = true;
                }
            var above = new bool[grid.NX * grid.NZ];
            // (from the top storey down: a ray that leaves through a hole in the slab goes on as one that starts there on the floor above)
            for (int f = grid.Floors - 1; f >= 0; f--)
            {
                var here = new bool[above.Length];
                for (int z = 0; z < grid.NZ; z++)
                    for (int x = 0; x < grid.NX; x++)
                    {
                        if (grid.RoomAt(f, x, z) < 0) continue;
                        bool sees = false;
                        for (int k = 0; k < 4 && !sees; k++)
                            sees = Sees(grid, gaps, up, duct, above, f, new Vector2(x + 0.25f + 0.5f * (k & 1), z + 0.25f + 0.5f * (k >> 1)), flat / across, reach);
                        if (!sees) continue;
                        here[z * grid.NX + x] = true;
                    }
                // (a surface is asked a little off itself, and stands anywhere in its cell: the next cells' answers count)
                for (int z = 0; z < grid.NZ; z++)
                    for (int x = 0; x < grid.NX; x++) lit[(f * grid.NZ + z) * grid.NX + x] = Near(here, grid, x, z);
                above = here;
            }
            return lit;
        }

        /// <summary>The rooms (by number) none of whose cells the sky's light falls into: what stands there lies in the house's shadow whole, and casts none of its own.</summary>
        public static bool[] Dark(LightGrid grid, bool[] lit, int rooms)
        {
            var dark = new bool[rooms];
            var asked = new bool[rooms];
            for (int f = 0; f < grid.Floors; f++)
                for (int z = 0; z < grid.NZ; z++)
                    for (int x = 0; x < grid.NX; x++)
                    {
                        int room = grid.RoomAt(f, x, z);
                        if (room < 0 || room >= rooms) continue;
                        if (!asked[room]) asked[room] = dark[room] = true;
                        if (lit[(f * grid.NZ + z) * grid.NX + x]) dark[room] = false;
                    }
            return dark;
        }

        /// <summary>
        /// The place in <see cref="Lit"/>'s answers a surface is looked up at (−1: off the plan), as the shader's StealthNoSky:
        /// a little off the surface sideways and up, never down.
        /// </summary>
        public static int Asked(LightGrid grid, Vector3 point, Vector3 normal)
        {
            var q = point + new Vector3(normal.x, Mathf.Max(normal.y, 0f), normal.z) * LightGrid.NormalOffset;
            int f = Mathf.FloorToInt((q.y + 0.01f) / LevelMetrics.FloorHeight), x = Mathf.FloorToInt(q.x / HousePlan.Res), z = Mathf.FloorToInt(q.z / HousePlan.Res);
            return f < 0 || f >= grid.Floors || x < 0 || z < 0 || x >= grid.NX || z >= grid.NZ ? -1 : (f * grid.NZ + z) * grid.NX + x;
        }

        /// <summary>A ray from a point of a storey's floor (in cells) towards the light leaves the house within <paramref name="reach"/> cells.</summary>
        static bool Sees(LightGrid grid, byte[] gaps, bool[] up, bool[] duct, bool[] above, int f, Vector2 from, Vector2 to, float reach)
        {
            int x = Mathf.FloorToInt(from.x), z = Mathf.FloorToInt(from.y);
            int sx = to.x >= 0f ? 1 : -1, sz = to.y >= 0f ? 1 : -1;
            float ix = 1f / Mathf.Max(Mathf.Abs(to.x), 1e-5f), iz = 1f / Mathf.Max(Mathf.Abs(to.y), 1e-5f);
            float nx = (sx > 0 ? x + 1 - from.x : from.x - x) * ix, nz = (sz > 0 ? z + 1 - from.y : from.y - z) * iz;
            while (true)
            {
                if (up[(f * grid.NZ + z) * grid.NX + x] && Near(above, grid, x, z)) return true;
                if (Mathf.Min(nx, nz) > reach) return false;
                bool alongX = nx < nz;
                int tx = alongX ? x + sx : x, tz = alongX ? z : z + sz;
                bool shaped = ((grid.CellAt(f, x, z) | grid.CellAt(f, tx, tz)) & LightGrid.Slanted) != 0u; // (by a slanted wall the raster's sides are not the walls)
                bool wall = grid.RoomAt(f, x, z) != grid.RoomAt(f, tx, tz) || grid.Outside(f, x, z) != grid.Outside(f, tx, tz);
                if (wall && !shaped && duct != null && !grid.Outside(f, tx, tz) && duct[(f * grid.NZ + z) * grid.NX + x] && duct[(f * grid.NZ + tz) * grid.NX + tx]) wall = false;
                if (wall && !shaped)
                {
                    int lx = Mathf.Min(x, tx), lz = Mathf.Min(z, tz);
                    // (a wall along the plan's own edge has no cell on its far side: its gaps are not kept, it counts as open)
                    if (lx >= 0 && lz >= 0 && (gaps[(f * grid.NZ + lz) * grid.NX + lx] & (alongX ? 1 : 2)) == 0) return false;
                }
                x = tx;
                z = tz;
                if (alongX) nx += ix; else nz += iz;
                if (grid.Outside(f, x, z)) return true;
            }
        }

        static bool Near(bool[] cells, LightGrid grid, int x, int z)
        {
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (x + dx >= 0 && z + dz >= 0 && x + dx < grid.NX && z + dz < grid.NZ && cells[(z + dz) * grid.NX + x + dx]) return true;
            return false;
        }

        /// <summary>The cells' sides with anything in them but wall: bit 0 the +x side, bit 1 the +z side.</summary>
        static byte[] Gaps(LevelLayout layout, LightGrid grid, IReadOnlyList<PlanOpening> openings)
        {
            var plan = layout.Plan;
            var gaps = new byte[grid.Count];
            void Mark(PlanWall w, float at, float half)
            {
                if (w.Shaped || w.Floor < 0 || w.Floor >= grid.Floors) return; // (a slanted wall counts as open whole)
                var mid = w.At(at);
                bool alongZ = Mathf.Abs(w.A.x - w.B.x) < 0.01f;
                int line = Mathf.RoundToInt((alongZ ? w.A.x : w.A.y) / HousePlan.Res) - 1;
                float centre = alongZ ? mid.y : mid.x;
                for (int k = Mathf.FloorToInt((centre - half) / HousePlan.Res) - Margin; k <= Mathf.FloorToInt((centre + half) / HousePlan.Res) + Margin; k++)
                {
                    int x = alongZ ? line : k, z = alongZ ? k : line;
                    if (x >= 0 && z >= 0 && x < grid.NX && z < grid.NZ) gaps[(w.Floor * grid.NZ + z) * grid.NX + x] |= (byte)(alongZ ? 1 : 2);
                }
            }
            foreach (var w in plan.Walls) if (w.Railing) Mark(w, w.Length / 2f, w.Length / 2f);
            foreach (var o in openings)
                if (o.Wall >= 0 && o.Wall < plan.Walls.Count) Mark(plan.Walls[o.Wall], o.At, Mathf.Max(o.Width, LevelMetrics.ClearWidth(o.Width)) / 2f);
            foreach (var (_, _, wall, at, width) in LevelGeometry.WindowCuts(layout)) Mark(plan.Walls[wall], at, width / 2f);
            return gaps;
        }
    }
}
