using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// Zoning a floor's blocks into pieces and rooms: slices, clusters, pinwheels.
    /// </summary>
    internal static class BlockZoner
    {
        internal static void ZoneBlocks(PlanContext c, int f, List<PlanRegion> regions, int[,] owner, System.Func<RectInt, PlanRegion, int> claim)
        {
            var bp = c.Blocks.On(f);
            int nx = c.Plan.NX, nz = c.Plan.NZ;
            var rng = c.Rng(0xB10D, f);
            Corridors(bp, regions, owner, nx, nz);
            Blocks(c, f, bp, regions, owner, rng);
            // what is left (crumbs of the blocks, the cells under a corridor's corner)
            foreach (var r in RegionGrid.Rectangles(owner, nx, nz)) claim(r, new PlanRegion { Type = RoomType.Office, Shape = RoomShape.Rect, Piece = RegionPiece.Single });
            RegionGrid.Cleanup(regions, owner, nx, nz);
            for (int settle = 0; settle < 4; settle++)
            {
                RegionGrid.Slim(regions, owner, nx, nz, BlockPlanner.LaneCells);
                RegionGrid.SplitDisconnected(regions, owner, nx, nz);
                RegionGrid.Cleanup(regions, owner, nx, nz);
            }
            JoinScraps(regions, owner, nx, nz);
            if (!bp.Station && !bp.Office) ReachCorridors(regions, owner, nx, nz);
            // which rooms share a wall of 2 m with a corridor (a cluster's hall too): the ones a one-door room may be
            var borders = RegionGrid.Borders(owner, nx, nz);
            var (onCorridor, nearCorridor) = OnCorridor(regions, borders);
            if (!bp.Station && !bp.Office && f == c.Floors - 1 && f > 0)
            {
                Theatres(regions, owner, nx, nz, nearCorridor);
                borders = RegionGrid.Borders(owner, nx, nz);
            }
            if (bp.Station) BlockRoomTypes.TypeStation(c, f, regions, rng);
            else if (bp.Office) BlockRoomTypes.TypeOffice(c, f, regions, rng);
            else BlockRoomTypes.TypeHospital(c, f, regions, rng, onCorridor, nearCorridor);
            BlockRoomTypes.KeepReachable(regions, borders);
            FitRects(regions);
            RoomTyper.AssignTypes(c, f, regions);
            RoomTyper.Atriums(c, f, regions, owner); // (an office's: the hospital and the station have none)
            RoomTyper.Commit(c, f, regions, owner);
        }

        /// <summary>
        /// The corridors (on a floor they reach into what is free: the halls of other floors are rooms here).
        /// </summary>
        static void Corridors(BlockPlan bp, List<PlanRegion> regions, int[,] owner, int nx, int nz)
        {
            var seen = new bool[nx, nz];
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                {
                    if (!bp.Corridor[x, z] || seen[x, z] || owner[x, z] != -1) continue;
                    var reg = new PlanRegion { Type = RoomType.Corridor, Shape = RoomShape.Corridor, Typed = true };
                    int id = regions.Count;
                    var q = new Queue<Vector2Int>();
                    q.Enqueue(new Vector2Int(x, z));
                    seen[x, z] = true;
                    while (q.Count > 0)
                    {
                        var p = q.Dequeue();
                        owner[p.x, p.y] = id;
                        reg.Cells.Add(p);
                        foreach (var d in FloorZoner.Dirs4)
                        {
                            var n = p + d;
                            if (n.x < 0 || n.y < 0 || n.x >= nx || n.y >= nz || seen[n.x, n.y] || !bp.Corridor[n.x, n.y] || owner[n.x, n.y] != -1) continue;
                            seen[n.x, n.y] = true;
                            q.Enqueue(n);
                        }
                    }
                    reg.Rects.AddRange(RectsOf(reg.Cells, BlockPlanner.LaneCells, BlockPlanner.LaneCells * BlockPlanner.LaneCells)); // its straight runs (the ducts run along them)
                    regions.Add(reg);
                }
        }

        /// <summary>Every block: what it becomes on this floor (slices, clusters, pinwheels, <see cref="Treat"/>).</summary>
        static void Blocks(PlanContext c, int f, BlockPlan bp, List<PlanRegion> regions, int[,] owner, System.Random rng)
        {
            int cluster = 0;
            var blockCells = new Dictionary<int, List<Vector2Int>>();
            for (int x = 0; x < bp.W; x++)
                for (int z = 0; z < bp.D; z++)
                {
                    int b = bp.Block[x, z];
                    if (b < 0) continue;
                    // a metre whose four plan cells are all free
                    if (owner[x * M, z * M] != -1 || owner[x * M + 1, z * M] != -1 || owner[x * M, z * M + 1] != -1 || owner[x * M + 1, z * M + 1] != -1) continue;
                    if (!blockCells.TryGetValue(b, out var l)) blockCells[b] = l = new List<Vector2Int>();
                    l.Add(new Vector2Int(x, z));
                }
            var keys = new List<int>(blockCells.Keys);
            keys.Sort();
            foreach (int b in keys)
                foreach (var comp in Pieces(blockCells[b]))
                foreach (var q in RectsOf(comp))
                {
                    var mine = new HashSet<Vector2Int>();
                    for (int x = q.xMin; x < q.xMax; x++) for (int z = q.yMin; z < q.yMax; z++) mine.Add(new Vector2Int(x, z));
                    var sides = Contact(bp, mine, q);
                    bool hospital = !bp.Station && !bp.Office;
                    bp.Doubles = hospital && f == c.Floors - 1 && f > 0 ? 0.35 : 0.12; // (a hospital's top floor: room for two theatres)
                    foreach (var (r, piece, cl) in Treat(bp, q, mine, sides, rng, ref cluster, hospital && f > 0, hospital))
                    {
                        var reg = new PlanRegion
                        {
                            Type = piece == RegionPiece.ClusterHall ? RoomType.Corridor : RoomType.Office,
                            Shape = piece == RegionPiece.ClusterHall ? RoomShape.Corridor : RoomShape.Rect,
                            Typed = piece == RegionPiece.ClusterHall,
                            Cluster = cl,
                            Piece = piece,
                            Court = piece == RegionPiece.Atrium,
                        };
                        ClaimIn(regions, owner, reg, r, mine);
                    }
                }
        }

        /// <summary>
        /// Scraps too small or too thin for a room's furniture join the room beside them (of their cluster first).
        /// </summary>
        static void JoinScraps(List<PlanRegion> regions, int[,] owner, int nx, int nz)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                var near = RegionGrid.Borders(owner, nx, nz);
                bool moved = false;
                for (int i = 0; i < regions.Count; i++)
                {
                    var r = regions[i];
                    if (r.Cells.Count == 0 || r.Fixed || r.Type == RoomType.Corridor) continue;
                    if (BlockRoomTypes.AreaOf(r) >= 14f && BlockRoomTypes.Thin(r) >= 7) continue;
                    int best = -1;
                    float most = 0f;
                    foreach (var kv in near)
                    {
                        int o = kv.Key.Item1 == i ? kv.Key.Item2 : kv.Key.Item2 == i ? kv.Key.Item1 : -1;
                        if (o < 0 || regions[o].Fixed || regions[o].Type == RoomType.Corridor || regions[o].Cells.Count == 0) continue;
                        float score = kv.Value + (regions[o].Cluster == r.Cluster ? 100f : 0f);
                        if (score > most) { most = score; best = o; }
                    }
                    if (best < 0 || most < 2 * M) continue;
                    RegionGrid.Absorb(regions, owner, i, best);
                    moved = true;
                }
                if (!moved) break;
            }
        }

        /// <summary>
        /// A hospital's rooms open off a corridor (HBN 12, FGI: a consulting room, a store, a patient room — each its door on
        /// the corridor; a room reached only through another is the exception, not every fourth room): a room with less than
        /// 3 m of wall on a corridor, a hall or the lobby joins a neighbour that has one (of its own cluster, or neither in one),
        /// where the two together stay near a rectangle (nine tenths of their bounds) of a room's size; where none does it stays
        /// as it is (an inner room, a store behind a room — and the holes and grates between rooms still lead there). The lobby
        /// and the stair halls (<see cref="PlanRegion.Fixed"/>) count as ways, as in <see cref="BlockRoomTypes.KeepReachable"/>.
        /// </summary>
        static void ReachCorridors(List<PlanRegion> regions, int[,] owner, int nx, int nz)
        {
            bool Way(PlanRegion r) => r.Type == RoomType.Corridor || r.Fixed;
            for (int pass = 0; pass < 3; pass++)
            {
                var borders = RegionGrid.Borders(owner, nx, nz);
                var on = new HashSet<int>();
                foreach (var kv in borders)
                {
                    if (kv.Value < 3 * M) continue;
                    var (a, b) = kv.Key;
                    if (Way(regions[a])) on.Add(b);
                    if (Way(regions[b])) on.Add(a);
                }
                bool moved = false;
                for (int i = 0; i < regions.Count; i++)
                {
                    var r = regions[i];
                    if (r.Cells.Count == 0 || Way(r) || on.Contains(i)) continue;
                    int best = -1, most = 2 * M - 1;
                    foreach (var kv in borders)
                    {
                        int j = kv.Key.Item1 == i ? kv.Key.Item2 : kv.Key.Item2 == i ? kv.Key.Item1 : -1;
                        if (j < 0 || kv.Value <= most || !on.Contains(j)) continue;
                        var o = regions[j];
                        if (o.Cells.Count == 0 || Way(o) || o.Cluster != r.Cluster) continue;
                        var u = RegionGrid.BoundsOf(r.Cells);
                        var v = RegionGrid.BoundsOf(o.Cells);
                        int w = Mathf.Max(u.xMax, v.xMax) - Mathf.Min(u.xMin, v.xMin), d = Mathf.Max(u.yMax, v.yMax) - Mathf.Min(u.yMin, v.yMin);
                        int cells = r.Cells.Count + o.Cells.Count;
                        if (cells < 0.9f * w * d || cells > 60 * M * M) continue; // (near a rectangle — the scanners and theatres want plain rooms — and no bigger than a room)
                        best = j;
                        most = kv.Value;
                    }
                    if (best < 0) continue;
                    RegionGrid.Absorb(regions, owner, i, best);
                    on.Remove(i);
                    moved = true;
                }
                if (!moved) break;
            }
        }

        /// <summary>
        /// The rooms with 4 m of wall onto a corridor (a door and its margins, whatever the wall's corners), and those with 3 m
        /// (a theatre's one door with its margins, where 4 m is not to be had).
        /// </summary>
        static (HashSet<PlanRegion> on, HashSet<PlanRegion> near) OnCorridor(List<PlanRegion> regions, Dictionary<(int, int), int> borders)
        {
            var onCorridor = new HashSet<PlanRegion>();
            var nearCorridor = new HashSet<PlanRegion>(); // (3 m: a theatre's one door with its margins, where 4 m is not to be had)
            foreach (var kv in borders)
            {
                if (kv.Value < 3 * M) continue;
                var (a, b) = kv.Key;
                var into = kv.Value >= 4 * M ? onCorridor : null; // (4 m of wall: a door and its margins, whatever the wall's corners)
                if (regions[a].Type == RoomType.Corridor && regions[b].Type != RoomType.Corridor) { nearCorridor.Add(regions[b]); into?.Add(regions[b]); }
                if (regions[b].Type == RoomType.Corridor && regions[a].Type != RoomType.Corridor) { nearCorridor.Add(regions[a]); into?.Add(regions[a]); }
            }
            return (onCorridor, nearCorridor);
        }

        /// <summary>
        /// A hospital's top floor: two theatres want two plain rooms 5.5 m across on a corridor — two rooms of a row join into
        /// one where there are not enough.
        /// </summary>
        static void Theatres(List<PlanRegion> regions, int[,] owner, int nx, int nz, HashSet<PlanRegion> nearCorridor)
        {
            bool Theatre(PlanRegion r) => r.Cells.Count > 0 && r.Type != RoomType.Corridor && !r.Fixed && BlockRoomTypes.Square(r) && BlockRoomTypes.Thin(r) >= 11 && BlockRoomTypes.AreaOf(r) >= 26f && BlockRoomTypes.AreaOf(r) <= 80f && nearCorridor.Contains(r);
            int have = 0;
            foreach (var r in regions) if (Theatre(r)) have++;
            var near = RegionGrid.Borders(owner, nx, nz);
            foreach (var kv in near)
            {
                if (have >= 2) break;
                var (i, j) = kv.Key;
                var a = regions[i]; var b2 = regions[j];
                if (a.Cells.Count == 0 || b2.Cells.Count == 0 || a.Fixed || b2.Fixed || a.Type == RoomType.Corridor || b2.Type == RoomType.Corridor) continue;
                if (!nearCorridor.Contains(a) && !nearCorridor.Contains(b2) || Theatre(a) || Theatre(b2)) continue;
                var ba = RegionGrid.BoundsOf(a.Cells); var bb = RegionGrid.BoundsOf(b2.Cells);
                var u = new RectInt(Mathf.Min(ba.xMin, bb.xMin), Mathf.Min(ba.yMin, bb.yMin), 0, 0);
                u.xMax = Mathf.Max(ba.xMax, bb.xMax); u.yMax = Mathf.Max(ba.yMax, bb.yMax);
                float sum = BlockRoomTypes.AreaOf(a) + BlockRoomTypes.AreaOf(b2);
                // together a plain rectangle, wide enough for the table and its machines
                if (u.width * u.height != a.Cells.Count + b2.Cells.Count || Mathf.Min(u.width, u.height) < 11 || sum < 26f || sum > 80f) continue;
                if (!nearCorridor.Contains(a)) { (i, j) = (j, i); (a, b2) = (b2, a); }
                RegionGrid.Absorb(regions, owner, j, i);
                if (Theatre(a)) have++;
            }
        }

        /// <summary>
        /// A region's rectangles are its cells' (absorbed scraps brought rectangles bigger than what they gave).
        /// </summary>
        static void FitRects(List<PlanRegion> regions)
        {
            foreach (var reg in regions)
            {
                if (reg.Cells.Count == 0 || reg.Fixed) continue;
                var rects = RectsOf(reg.Cells, 2, 4);
                if (rects.Count == 0) continue;
                reg.Rects.Clear();
                reg.Rects.AddRange(rects);
            }
        }

        /// <summary>The block's own free metres in a rectangle (metres) claimed as a region (plan cells).</summary>
        static void ClaimIn(List<PlanRegion> regions, int[,] owner, PlanRegion reg, RectInt metres, HashSet<Vector2Int> mine)
        {
            int id = regions.Count;
            for (int x = metres.xMin; x < metres.xMax; x++)
                for (int z = metres.yMin; z < metres.yMax; z++)
                {
                    if (!mine.Contains(new Vector2Int(x, z))) continue;
                    for (int i = 0; i < M; i++)
                        for (int j = 0; j < M; j++)
                        {
                            int px = x * M + i, pz = z * M + j;
                            if (owner[px, pz] != -1) continue;
                            owner[px, pz] = id;
                            reg.Cells.Add(new Vector2Int(px, pz));
                        }
                }
            if (reg.Cells.Count == 0) return;
            reg.Rects.Add(new RectInt(metres.x * M, metres.y * M, metres.width * M, metres.height * M));
            regions.Add(reg);
        }

        /// <summary>
        /// A piece of a block as rectangles, the biggest first (a corridor through a block leaves it an L or a U: rooms are
        /// cut from straight walls); what is too thin for a room is left for the tidying (it joins a neighbour).
        /// </summary>
        static List<RectInt> RectsOf(List<Vector2Int> cells, int minSide = 4, int minArea = 16)
        {
            var left = new HashSet<Vector2Int>(cells);
            var b = BlockPlanner.MetreBounds(cells);
            var list = new List<RectInt>();
            while (left.Count > 0)
            {
                var h = new int[b.height + 1];
                RectInt best = default;
                int bestArea = 0;
                for (int x = b.xMin; x < b.xMax; x++)
                {
                    for (int z = 0; z < b.height; z++) h[z] = left.Contains(new Vector2Int(x, b.yMin + z)) ? h[z] + 1 : 0;
                    h[b.height] = 0;
                    var st = new Stack<(int start, int height)>();
                    for (int z = 0; z <= b.height; z++)
                    {
                        int start = z;
                        while (st.Count > 0 && st.Peek().height >= h[z])
                        {
                            var (j, hh) = st.Pop();
                            int area = hh * (z - j);
                            if (Mathf.Min(hh, z - j) >= minSide && area > bestArea) { bestArea = area; best = new RectInt(x - hh + 1, b.yMin + j, hh, z - j); }
                            start = j;
                        }
                        st.Push((start, h[z]));
                    }
                }
                if (bestArea < minArea) break;
                list.Add(best);
                for (int x = best.xMin; x < best.xMax; x++) for (int z = best.yMin; z < best.yMax; z++) left.Remove(new Vector2Int(x, z));
            }
            return list;
        }

        static List<List<Vector2Int>> Pieces(List<Vector2Int> cells)
        {
            var left = new HashSet<Vector2Int>(cells);
            var all = new List<List<Vector2Int>>();
            cells.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            foreach (var s in cells)
            {
                if (!left.Remove(s)) continue;
                var piece = new List<Vector2Int> { s };
                var q = new Queue<Vector2Int>();
                q.Enqueue(s);
                while (q.Count > 0)
                {
                    var p = q.Dequeue();
                    foreach (var d in FloorZoner.Dirs4) if (left.Remove(p + d)) { piece.Add(p + d); q.Enqueue(p + d); }
                }
                all.Add(piece);
            }
            return all;
        }

        /// <summary>How long each side of a piece (W, E, S, N) lies on a corridor, metres.</summary>
        static int[] Contact(BlockPlan bp, HashSet<Vector2Int> mine, RectInt q)
        {
            var on = new int[4];
            bool Corr(int x, int z) => x >= 0 && z >= 0 && x < bp.W && z < bp.D && (bp.Corridor[x * M, z * M] || bp.Corridor[x * M + 1, z * M + 1]);
            foreach (var p in mine)
            {
                if (p.x < q.xMin + 2 && Corr(p.x - 1, p.y)) on[0]++;
                if (p.x >= q.xMax - 2 && Corr(p.x + 1, p.y)) on[1]++;
                if (p.y < q.yMin + 2 && Corr(p.x, p.y - 1)) on[2]++;
                if (p.y >= q.yMax - 2 && Corr(p.x, p.y + 1)) on[3]++;
            }
            return on;
        }

        /// <summary>
        /// What a piece of a block becomes: rectangles (metres) with what they are and their cluster (−1 none).
        /// </summary>
        static List<(RectInt r, RegionPiece piece, int cluster)> Treat(BlockPlan bp, RectInt q, HashSet<Vector2Int> mine, int[] on, System.Random rng, ref int cluster, bool wards, bool hospital)
        {
            var o = new List<(RectInt, RegionPiece, int)>();
            int area = mine.Count, m = Mathf.Min(q.width, q.height);
            int sides = 0, front = 0;
            for (int s = 0; s < 4; s++) { if (on[s] >= 2) sides |= 1 << s; if (on[s] > on[front]) front = s; }
            bool opposite = (sides & 3) == 3 && q.width >= 9 || (sides & 12) == 12 && q.height >= 9;
            var middle = new Vector2Int(q.x + q.width / 2, q.y + q.height / 2);
            foreach (var court in bp.Courts) if (court.Contains(middle)) { o.Add((q, RegionPiece.Atrium, -1)); return o; }
            bool frontOfHouse = bp.Front != null && bp.Front[middle.x, middle.y];
            if (bp.Scheme == BlockScheme.Sheds)
            {
                // the front of house: rooms side by side between the corridor and the facade
                if (frontOfHouse) { Slices(o, q, front >= 2, rng, module: bp.Module + 1, doubles: 0.2); return o; }
                // a bay: one hall, or halls one behind the other (the far ones through the near ones)
                int n = Mathf.Max(1, Mathf.CeilToInt(area / (float)bp.Hall));
                var (W, D, f) = Orient(q, front);
                bool deep = D >= W;
                int L = deep ? D : W;
                for (int i = 0; i < n; i++)
                {
                    int a = L * i / n, b = L * (i + 1) / n;
                    o.Add((deep ? f(0, a, W, b - a) : f(a, 0, b - a, D), RegionPiece.Single, -1));
                }
                return o;
            }
            if (bp.Scheme == BlockScheme.Grid && !frontOfHouse)
            {
                // a hall: an island between its aisles, whole or in two back to back
                if (m < 9 || area <= bp.Hall && rng.NextDouble() < 0.6) o.Add((q, RegionPiece.Single, -1));
                else if (q.width >= q.height)
                {
                    int k = q.width / 2;
                    o.Add((new RectInt(q.x, q.y, k, q.height), RegionPiece.Single, -1));
                    o.Add((new RectInt(q.x + k, q.y, q.width - k, q.height), RegionPiece.Single, -1));
                }
                else
                {
                    int k = q.height / 2;
                    o.Add((new RectInt(q.x, q.y, q.width, k), RegionPiece.Single, -1));
                    o.Add((new RectInt(q.x, q.y + k, q.width, q.height - k), RegionPiece.Single, -1));
                }
                return o;
            }
            // weights by the kind of building
            float single = bp.Station ? 3.5f : 0.4f, rows = 0f, back = bp.Station ? 1f : 5f, clu = bp.Station ? 3f : 2.5f, pin = bp.Station ? 3f : 1f, open = bp.Station ? 1f : 0.5f;
            if (bp.Weights != null) { single = bp.Weights[0]; back = bp.Weights[1]; clu = bp.Weights[2]; pin = bp.Weights[3]; open = bp.Weights[4]; }
            if (bp.Scheme == BlockScheme.Grid) { single = 0.3f; back = 4f; clu = 2f; pin = 0f; open = 0f; } // (its front of house: small rooms)
            if (area < 64 || m < 4) { o.Add((q, RegionPiece.Single, -1)); return o; }
            if (m <= 8 && area > bp.Hall) single = 0f;
            if (m <= 8) { rows = 4f; single = bp.Scheme == BlockScheme.Racetrack ? 0.4f : area < 110 || bp.Station ? 1f : 0.15f; back = clu = pin = open = 0f; }
            else
            {
                if (area < 100 || sides == 0) clu = 0f;
                if (m < 11 || area < 130 || sides == 0) pin = 0f;
                if (area < 120) open = 0f;
                if (!opposite) back = 0f;
                if (area > 150 && bp.Hall < 150) single = Mathf.Min(single, 0.25f);
            }
            if (wards) { back *= 2f; pin *= 0.5f; open *= 0.3f; }
            // a hospital: every room off a corridor or a cluster's own hall (a pinwheel's rooms are reached through its anteroom,
            // an open plan's pods through the open plan — HBN 12, FGI: each consulting room has its door on a corridor)
            if (hospital) { pin = 0f; open = 0f; }
            if (bp.Scheme >= BlockScheme.Racetrack) { } // (an office's floors keep their scheme)
            else if (bp.Kind == BlockCharacter.Rows) { back *= 2f; rows *= 2f; clu *= 0.3f; pin *= 0.3f; }
            else if (bp.Kind == BlockCharacter.Clusters) { clu *= wards ? 1.8f : 3f; pin *= 1.5f; back *= wards ? 0.8f : 0.5f; } // (a ward floor keeps its rows on the facade)
            float total = single + rows + back + clu + pin + open, roll = (float)rng.NextDouble() * total;
            int id = cluster++;
            if ((roll -= single) < 0f)
            {
                // one room, as big as the kind of building has them (a lab hall at the station; a hospital's rooms are small)
                if (area <= bp.Hall) o.Add((q, RegionPiece.Single, -1));
                else if (hospital && !(front < 2 ? (sides & 3) == 3 : (sides & 12) == 12)) // (no corridor behind the front's back half)
                {
                    // no back half shut away from the corridor: a deep block a cluster (its own hall into it, the rooms off
                    // that — a ward's cluster of rooms round its bay), a shallow one rooms side by side, each off the corridor
                    var (W0, D0, _) = Orient(q, front);
                    if (D0 >= 10 && W0 >= 9) Cluster(bp, o, q, front, rng, id, true);
                    else Slices(o, q, front >= 2, rng, RegionPiece.Single, module: bp.Module, doubles: bp.Doubles);
                }
                else
                {
                    var (W, D, f) = Orient(q, front);
                    int k = D / 2 + rng.Next(-1, 2);
                    Slices(o, f(0, 0, W, k), front >= 2, rng, RegionPiece.Single, module: bp.Module, doubles: bp.Doubles);
                    Slices(o, f(0, k, W, D - k), front >= 2, rng, RegionPiece.Single, module: bp.Module, doubles: bp.Doubles);
                }
            }
            else if ((roll -= rows) < 0f) Slices(o, q, front >= 2, rng, module: bp.Module, doubles: bp.Doubles);
            else if ((roll -= back) < 0f)
            {
                if ((sides & 3) == 3 && q.width >= 9 && !((sides & 12) == 12 && q.height >= 9 && rng.Next(2) == 0))
                {
                    int k = q.width / 2; // (back to back down the middle: both rows as deep)
                    Slices(o, new RectInt(q.x, q.y, k, q.height), false, rng, module: bp.Module, doubles: bp.Doubles);
                    Slices(o, new RectInt(q.x + k, q.y, q.width - k, q.height), false, rng, module: bp.Module, doubles: bp.Doubles);
                }
                else
                {
                    int k = q.height / 2;
                    Slices(o, new RectInt(q.x, q.y, q.width, k), true, rng, module: bp.Module, doubles: bp.Doubles);
                    Slices(o, new RectInt(q.x, q.y + k, q.width, q.height - k), true, rng, module: bp.Module, doubles: bp.Doubles);
                }
            }
            else if ((roll -= clu) < 0f) Cluster(bp, o, q, front, rng, id, hospital);
            else if ((roll -= pin) < 0f) Pinwheel(bp, o, q, front, rng, id);
            else
            {
                // open plan with closed pods in some corners
                int pods = rng.Next(1, 4);
                var corners = new List<int> { 0, 1, 2, 3 };
                for (int i = 0; i < pods; i++)
                {
                    int k = corners[rng.Next(corners.Count)];
                    corners.Remove(k);
                    int pw = rng.Next(4, Mathf.Max(5, q.width / 3 + 1)), pd = rng.Next(4, Mathf.Max(5, q.height / 3 + 1));
                    o.Add((new RectInt((k & 1) != 0 ? q.xMax - pw : q.xMin, (k & 2) != 0 ? q.yMax - pd : q.yMin, pw, pd), RegionPiece.Pod, -1));
                }
                o.Add((q, RegionPiece.Open, -1));
            }
            return o;
        }

        /// <summary>Rooms side by side across a strip: along x when <paramref name="alongX"/>.</summary>
        static void Slices(List<(RectInt, RegionPiece, int)> o, RectInt q, bool alongX, System.Random rng, RegionPiece piece = RegionPiece.Row, int cluster = -1, int module = 0, double doubles = 0.12)
        {
            int L = alongX ? q.width : q.height, at = 0;
            while (at < L)
            {
                // the building's rhythm: rooms of one width, now and then a double one (calmer than every room its own width)
                int t = module > 0 ? (rng.NextDouble() < doubles ? 2 * module : module) : rng.Next(4, 7);
                if (module <= 0 && rng.NextDouble() < 0.18) t = Mathf.RoundToInt(t * 1.8f);
                if (L - at - t < (module > 0 ? module : 3)) t = L - at;
                o.Add((alongX ? new RectInt(q.x + at, q.y, t, q.height) : new RectInt(q.x, q.y + at, q.width, t), piece, cluster));
                at += t;
            }
        }

        /// <summary>A block seen from its corridor side: local (u along the corridor, v into the block) → metres.</summary>
        static (int W, int D, System.Func<int, int, int, int, RectInt> f) Orient(RectInt q, int side) => side switch
        {
            2 => (q.width, q.height, (u, v, a, b) => new RectInt(q.x + u, q.y + v, a, b)),
            3 => (q.width, q.height, (u, v, a, b) => new RectInt(q.x + u, q.yMax - v - b, a, b)),
            0 => (q.height, q.width, (u, v, a, b) => new RectInt(q.x + v, q.y + u, b, a)),
            _ => (q.height, q.width, (u, v, a, b) => new RectInt(q.xMax - v - b, q.y + u, b, a)),
        };

        /// <summary>Where along the side the corridor touches the block (local u).</summary>
        static List<int> Span(BlockPlan bp, RectInt q, int side)
        {
            var l = new List<int>();
            bool Corr(int x, int z) => x >= 0 && z >= 0 && x < bp.W && z < bp.D && (bp.Corridor[x * M, z * M] || bp.Corridor[x * M + 1, z * M + 1]);
            int n = side >= 2 ? q.width : q.height;
            for (int i = 0; i < n; i++)
            {
                bool hit = side switch
                {
                    2 => Corr(q.x + i, q.y - 1) || Corr(q.x + i, q.y),
                    3 => Corr(q.x + i, q.yMax) || Corr(q.x + i, q.yMax - 1),
                    0 => Corr(q.x - 1, q.y + i) || Corr(q.x, q.y + i),
                    _ => Corr(q.xMax, q.y + i) || Corr(q.xMax - 1, q.y + i),
                };
                if (hit) l.Add(i);
            }
            return l;
        }

        /// <summary>
        /// A cluster: a private hall from the corridor into the block, rooms on both sides of it, rooms at its end.
        /// </summary>
        internal static void Cluster(BlockPlan bp, List<(RectInt, RegionPiece, int)> o, RectInt q, int side, System.Random rng, int id, bool hospital = false)
        {
            var (W, D, f) = Orient(q, side);
            var span = Span(bp, q, side);
            int u = -1;
            float best = float.MaxValue;
            foreach (int a in span)
            {
                if (!span.Contains(a + 1) || !span.Contains(a + 2) || a < 3 || a > W - 6) continue;
                float score = Mathf.Abs(a + 1.5f - W / 2f) + (float)rng.NextDouble() * 4f;
                if (score < best) { best = score; u = a; }
            }
            if (u < 0 || W < 9 || D < 8)
            {
                if (D > 9 && !hospital) { int k = D / 2; // (a hospital's back half would be shut away from the corridor)
                    Slices(o, f(0, 0, W, k), side >= 2, rng, module: bp.Module, doubles: bp.Doubles); Slices(o, f(0, k, W, D - k), side >= 2, rng, module: bp.Module, doubles: bp.Doubles); }
                else Slices(o, q, side >= 2, rng, module: bp.Module, doubles: bp.Doubles);
                return;
            }
            const int hw = 3; // the private hall, 3 m wide (2.5 m once the walls are in)
            int hall = rng.Next(Mathf.Max(4, D - 6), D - 3);
            void Side(int u0, int w)
            {
                if (w <= 0) return;
                int at = 0;
                while (at < hall)
                {
                    int t = rng.Next(3, 7);
                    if (hall - at - t < 3) t = hall - at;
                    o.Add((f(u0, at, w, t), RegionPiece.ClusterRoom, id));
                    at += t;
                }
            }
            Side(0, u);
            Side(u + hw, W - u - hw);
            o.Add((f(u, 0, hw, hall), RegionPiece.ClusterHall, id));
            if (D - hall >= 4)
            {
                // (a hospital's: one room across the end, its door at the hall's end — two of them shared 3 m of hall, too
                // little for a door each, and the one left over was reached through the other)
                if (W < 12 || hospital) o.Add((f(0, hall, W, D - hall), RegionPiece.ClusterRoom, id));
                else
                {
                    int k = Mathf.Clamp(u + 1 + rng.Next(-1, 2), 4, W - 4);
                    o.Add((f(0, hall, k, D - hall), RegionPiece.ClusterRoom, id));
                    o.Add((f(k, hall, W - k, D - hall), RegionPiece.ClusterRoom, id));
                }
            }
        }

        /// <summary>A pinwheel: four rooms round a small hall, the one on the corridor's side the anteroom into it.</summary>
        static void Pinwheel(BlockPlan bp, List<(RectInt, RegionPiece, int)> o, RectInt q, int side, System.Random rng, int id)
        {
            var (W, D, f) = Orient(q, side);
            if (W < 11 || D < 11) { Cluster(bp, o, q, side, rng, id); return; }
            int hw = Mathf.Min(6, rng.Next(3, Mathf.Max(4, W - 8))), hd = Mathf.Min(6, rng.Next(3, Mathf.Max(4, D - 8)));
            int x1 = rng.Next(4, Mathf.Max(5, W - hw - 3)), z1 = rng.Next(4, Mathf.Max(5, D - hd - 3));
            int x2 = x1 + hw, z2 = z1 + hd;
            o.Add((f(x1, z1, hw, hd), RegionPiece.ClusterHall, id));
            o.Add((f(0, 0, x2, z1), RegionPiece.Anteroom, id));
            void Arm(RectInt r)
            {
                // a big arm in two
                if (r.width * r.height >= 52 && Mathf.Max(r.width, r.height) >= 9)
                {
                    if (r.width >= r.height) { int c = r.width / 2 + rng.Next(-1, 2); o.Add((new RectInt(r.x, r.y, c, r.height), RegionPiece.ClusterRoom, id)); o.Add((new RectInt(r.x + c, r.y, r.width - c, r.height), RegionPiece.ClusterRoom, id)); }
                    else { int c = r.height / 2 + rng.Next(-1, 2); o.Add((new RectInt(r.x, r.y, r.width, c), RegionPiece.ClusterRoom, id)); o.Add((new RectInt(r.x, r.y + c, r.width, r.height - c), RegionPiece.ClusterRoom, id)); }
                }
                else o.Add((r, RegionPiece.ClusterRoom, id));
            }
            Arm(f(x2, 0, W - x2, z2));
            Arm(f(x1, z2, W - x1, D - z2));
            Arm(f(0, z1, x1, D - z1));
        }
    }
}
