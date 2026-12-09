using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// The rooms reserved before zoning: the lobby at the facade with the hatch in its middle, and the halls round the cores.
    /// </summary>
    internal static class LobbyPlanner
    {
        /// <summary>The lobby: a room at the facade on the ground floor, the hatch in its middle.</summary>
        internal static void ReserveLobby(PlanContext c)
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
        internal static void ReserveHalls(PlanContext c)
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
        static bool HallClash(PlanContext c, int f, RectInt r)
        {
            foreach (var h in c.Halls)
            {
                if (Mathf.Abs(h.floor - f) > 1) continue;
                if (h.hall.Overlaps(r)) return true;
                int gapX = Mathf.Max(r.xMin - h.hall.xMax, h.hall.xMin - r.xMax), gapZ = Mathf.Max(r.yMin - h.hall.yMax, h.hall.yMin - r.yMax);
                bool sideBySide = (gapX >= 0 && gapZ < 0) || (gapZ >= 0 && gapX < 0);
                int gap = Mathf.Max(gapX, gapZ);
                if (gap > 0 && gap < (sideBySide ? ProgramPlanner.RoomSide : 2 * M)) return true;
            }
            return false;
        }

        /// <summary>Valid places drawn for a stair hall before the one nearest the core is taken.</summary>
        const int CoreCandidates = 12;

        internal static RectInt Grow(RectInt r, int k) => new(r.x - k, r.y - k, r.width + 2 * k, r.height + 2 * k);

        /// <summary>The rectangle (cells) lies on what the plan keeps clear of the lobby and the stair halls.</summary>
        static bool Kept(PlanContext c, RectInt r)
        {
            foreach (var k in c.KeepClear) if (k.Overlaps(r)) return true;
            return false;
        }

        /// <summary>Building cells just outside a rectangle along the two sides of one corner, within <paramref name="reach"/> of it.</summary>
        static int JoinedNear(PlanContext c, RectInt r, Vector2Int corner, int reach)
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
        internal static bool AllOutside(PlanContext c, RectInt r, int dx, int dz)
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
        internal static bool SideOutside(PlanContext c, RectInt r, int dx, int dz)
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
        static RectInt Snug(PlanContext c, RectInt r)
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

        static bool Inside(PlanContext c, RectInt r)
        {
            for (int x = r.xMin; x < r.xMax; x++)
                for (int z = r.yMin; z < r.yMax; z++)
                    if (x < 0 || z < 0 || x >= c.Plan.NX || z >= c.Plan.NZ || !c.Footprint[x, z]) return false;
            return true;
        }

        static bool TouchesOutside(PlanContext c, RectInt r)
        {
            bool Out(int x, int z) => x < 0 || z < 0 || x >= c.Plan.NX || z >= c.Plan.NZ || !c.Footprint[x, z];
            for (int x = r.xMin; x < r.xMax; x++) if (Out(x, r.yMin - 1) || Out(x, r.yMax)) return true;
            for (int z = r.yMin; z < r.yMax; z++) if (Out(r.xMin - 1, z) || Out(r.xMax, z)) return true;
            return false;
        }
    }
}
