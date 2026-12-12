using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// A floor's regions on the cell grid: their rectangles and borders, slivers absorbed, slimmed, split where not connected, merged.
    /// </summary>
    internal static class RegionGrid
    {
        /// <summary>Free cells as rectangles (greedy: widest run, then as tall as it stays free).</summary>
        internal static List<RectInt> Rectangles(int[,] owner, int nx, int nz)
        {
            var used = new bool[nx, nz];
            var list = new List<RectInt>();
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    if (owner[x, z] != -1 || used[x, z]) continue;
                    int w = 0;
                    while (x + w < nx && owner[x + w, z] == -1 && !used[x + w, z]) w++;
                    int h = 1;
                    while (z + h < nz)
                    {
                        bool row = true;
                        for (int i = 0; i < w && row; i++) row = owner[x + i, z + h] == -1 && !used[x + i, z + h];
                        if (!row) break;
                        h++;
                    }
                    for (int i = 0; i < w; i++)
                        for (int j = 0; j < h; j++) used[x + i, z + j] = true;
                    list.Add(new RectInt(x, z, w, h));
                }
            return list;
        }

        /// <summary>Shared border length (cells) between every pair of regions.</summary>
        internal static Dictionary<(int, int), int> Borders(int[,] owner, int nx, int nz)
        {
            var d = new Dictionary<(int, int), int>();
            void Add(int a, int b)
            {
                if (a < 0 || b < 0 || a == b) return;
                var key = a < b ? (a, b) : (b, a);
                d[key] = d.TryGetValue(key, out var n) ? n + 1 : 1;
            }
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                {
                    if (x + 1 < nx) Add(owner[x, z], owner[x + 1, z]);
                    if (z + 1 < nz) Add(owner[x, z], owner[x, z + 1]);
                }
            return d;
        }

        internal static void Absorb(List<PlanRegion> regions, int[,] owner, int from, int into)
        {
            foreach (var p in regions[from].Cells) owner[p.x, p.y] = into;
            regions[into].Cells.AddRange(regions[from].Cells);
            regions[into].Rects.AddRange(regions[from].Rects);
            regions[from].Cells.Clear();
            regions[from].Rects.Clear();
        }

        /// <summary>Slivers and closets too small to use join the neighbour they share most wall with.</summary>
        internal static void Cleanup(List<PlanRegion> regions, int[,] owner, int nx, int nz)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                var borders = Borders(owner, nx, nz);
                bool changed = false;
                for (int i = 0; i < regions.Count; i++)
                {
                    var r = regions[i];
                    if (r.Fixed || r.Cells.Count == 0) continue;
                    var b = BoundsOf(r.Cells);
                    bool tiny = r.Cells.Count < 7 * M * M || Mathf.Min(b.width, b.height) < 5 /* 2.5 m */ && r.Type != RoomType.Corridor;
                    if (!tiny) continue;
                    int best = -1, len = 0;
                    foreach (var kv in borders)
                    {
                        int other = kv.Key.Item1 == i ? kv.Key.Item2 : kv.Key.Item2 == i ? kv.Key.Item1 : -1;
                        if (other < 0 || regions[other].Fixed || regions[other].Cells.Count == 0) continue;
                        if (kv.Value > len) { len = kv.Value; best = other; }
                    }
                    if (best < 0) continue;
                    Absorb(regions, owner, i, best);
                    changed = true;
                }
                if (!changed) break;
            }
        }

        /// <summary>
        /// No sliver of a room narrower than 2 m: a cell whose room runs less than 4 cells through it both across and
        /// along (a strip left between a corridor and a facade, the arm of a merged room) goes to the neighbour it touches
        /// most. Repeated until nothing moves; reserved rooms (lobby, stair halls) never give or take cells.
        /// </summary>
        internal static void Slim(List<PlanRegion> regions, int[,] owner, int nx, int nz, int corridorMin = 5)
        {
            var movedOnce = new HashSet<Vector2Int>();
            int Run(int x, int z, int id, int dx, int dz, int limit)
            {
                int n = 1;
                for (int k = 1; k < limit; k++) { int px = x + dx * k, pz = z + dz * k; if (px < 0 || pz < 0 || px >= nx || pz >= nz || owner[px, pz] != id) break; n++; }
                for (int k = 1; k < limit; k++) { int px = x - dx * k, pz = z - dz * k; if (px < 0 || pz < 0 || px >= nx || pz >= nz || owner[px, pz] != id) break; n++; }
                return n;
            }
            for (int pass = 0; pass < 12; pass++)
            {
                bool moved = false;
                for (int x = 0; x < nx; x++)
                    for (int z = 0; z < nz; z++)
                    {
                        int id = owner[x, z];
                        if (id < 0 || regions[id].Fixed) continue;
                        var cell = new Vector2Int(x, z);
                        if (movedOnce.Contains(cell)) continue;
                        int min = regions[id].Type == RoomType.Corridor ? corridorMin : 4;
                        if (Run(x, z, id, 1, 0, min) >= min && Run(x, z, id, 0, 1, min) >= min) continue;
                        // the neighbour this cell would be widest in (as if it were already theirs)
                        int best = -1, bestScore = -1;
                        for (int dx = -1; dx <= 1; dx++)
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                int px = x + dx, pz = z + dz;
                                if (px < 0 || pz < 0 || px >= nx || pz >= nz) continue;
                                int o = owner[px, pz];
                                if (o < 0 || o == id || regions[o].Fixed) continue;
                                owner[x, z] = o;
                                int score = Mathf.Min(Run(x, z, o, 1, 0, 8), Run(x, z, o, 0, 1, 8));
                                owner[x, z] = id;
                                if (score > bestScore) { bestScore = score; best = o; }
                            }
                        if (best < 0) continue;
                        regions[id].Cells.Remove(cell);
                        regions[best].Cells.Add(cell);
                        owner[x, z] = best;
                        movedOnce.Add(cell);
                        moved = true;
                    }
                if (!moved) break;
            }
        }

        /// <summary>A region that slimming or merging left in several pieces becomes one region per piece.</summary>
        internal static void SplitDisconnected(List<PlanRegion> regions, int[,] owner, int nx, int nz)
        {
            int count = regions.Count;
            for (int i = 0; i < count; i++)
            {
                var r = regions[i];
                if (r.Cells.Count == 0) continue;
                var set = new HashSet<Vector2Int>(r.Cells);
                var pieces = new List<List<Vector2Int>>();
                while (set.Count > 0)
                {
                    var start = default(Vector2Int);
                    foreach (var p in set) { start = p; break; }
                    var piece = new List<Vector2Int>();
                    var q = new Queue<Vector2Int>();
                    q.Enqueue(start);
                    set.Remove(start);
                    while (q.Count > 0)
                    {
                        var p = q.Dequeue();
                        piece.Add(p);
                        foreach (var d in FloorZoner.Dirs4)
                            if (set.Remove(p + d)) q.Enqueue(p + d);
                    }
                    pieces.Add(piece);
                }
                if (pieces.Count < 2) continue;
                pieces.Sort((a, b) => b.Count.CompareTo(a.Count));
                r.Cells.Clear();
                r.Cells.AddRange(pieces[0]);
                for (int k = 1; k < pieces.Count; k++)
                {
                    var extra = new PlanRegion { Type = r.Type, Shape = r.Shape };
                    extra.Cells.AddRange(pieces[k]);
                    extra.Rects.Add(BoundsOf(pieces[k]));
                    foreach (var p in pieces[k]) owner[p.x, p.y] = regions.Count;
                    regions.Add(extra);
                }
            }
        }

        /// <summary>Some neighbouring rooms merge into L, T and U shapes.</summary>
        internal static void Merge(List<PlanRegion> regions, int[,] owner, int nx, int nz, System.Random rng)
        {
            var borders = Borders(owner, nx, nz);
            var keys = new List<(int, int)>(borders.Keys);
            keys.Sort();
            foreach (var (a, b) in keys)
            {
                var ra = regions[a];
                var rb = regions[b];
                if (ra.Cells.Count == 0 || rb.Cells.Count == 0 || ra.Fixed || rb.Fixed) continue;
                if (ra.Type == RoomType.Corridor || rb.Type == RoomType.Corridor) continue;
                if (rb.Typed) continue; // a room of the program is never swallowed (a scrap may join one)
                float area = (ra.Cells.Count + rb.Cells.Count) / (float)(M * M);
                if (area > 130f || borders[(a, b)] < 3 * M || rng.NextDouble() > 0.28) continue;
                Absorb(regions, owner, b, a);
            }
        }

        internal static RectInt BoundsOf(List<Vector2Int> cells)
        {
            int x0 = int.MaxValue, z0 = int.MaxValue, x1 = int.MinValue, z1 = int.MinValue;
            foreach (var p in cells) { x0 = Mathf.Min(x0, p.x); z0 = Mathf.Min(z0, p.y); x1 = Mathf.Max(x1, p.x); z1 = Mathf.Max(z1, p.y); }
            return new RectInt(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
        }
    }
}
