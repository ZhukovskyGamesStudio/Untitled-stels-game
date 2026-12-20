using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital floor's rooms brought to a hospital's sizes once their types are known: the treatment halls and offices the
    /// planner's blocks leave are cut into consulting rooms side by side, some big wards into one- and two-bed rooms (HBN 12:
    /// a consulting room ~13 m², HBN 04-01: a single room ~18 m², two beds ~28 m²), and the theatres of a suite are chosen
    /// together, so they stand side by side and not at two ends of the floor.
    /// </summary>
    internal static class HospitalRooms
    {
        /// <summary>A room left over from a block is cut from this size up, into rooms never smaller than this, m².</summary>
        const float CutFrom = 34f, CutMin = 14f;
        /// <summary>
        /// A dental or eye clinic's rooms are bigger: a surgery's chair bay with a walk round it (2.8 m and the door's clear space),
        /// an examination lane — at 16–20 m² seven rooms in eight took no chair. Its rooms are never smaller than this, m²; their narrow side, cells.
        /// </summary>
        internal const float ClinicMin = 24f;
        internal const int ClinicThin = 10;

        static bool Clinic(PlanContext c) => c.B.HospitalOf.Character == HospitalCharacter.Clinic;

        /// <summary>The size a treatment room or an office is cut from.</summary>
        static float From(PlanContext c) => Clinic(c) ? 2f * ClinicMin : CutFrom;

        /// <summary>A ward is cut from this size up (two beds and more), one ward in two or so.</summary>
        const float WardFrom = 44f;
        /// <summary>A part's narrow side at the least and its wall on a corridor (a door and its margins), plan cells; its shape.</summary>
        const int PartThin = 7, PartWall = 3 * M;
        const float PartAspect = 2.7f;

        /// <summary>Cuts the floor's oversized rooms; the lists and the raster follow.</summary>
        internal static void Cut(PlanContext c, int f, List<PlanRegion> regions, int[,] owner, System.Random rng)
        {
            int n = regions.Count;
            bool hall = false;
            for (int i = 0; i < n; i++)
            {
                var r = regions[i];
                if (r.Cells.Count == 0 || r.Fixed || r.Required || r.Type is not (RoomType.Infirmary or RoomType.Office or RoomType.Ward)) continue;
                if (f == 0 && c.EmergencyOut != Vector2Int.zero && r.Cells.Contains(c.EmergencyCell)) continue;
                bool ward = r.Type == RoomType.Ward;
                float area = BlockRoomTypes.AreaOf(r);
                if (area < (ward ? WardFrom : From(c)) || ward && rng.Next(5) < 2) continue;
                // one treatment hall a floor stays whole where it is a fair size (plaster, minor procedures)
                if (!ward && !hall && area <= 48f && rng.Next(2) == 0) { hall = true; continue; }
                Halve(c, regions, owner, i, ward, rng);
                if (!ward && BlockRoomTypes.AreaOf(r) > SpurFrom) Spur(c, regions, owner, i, rng);
            }
        }

        /// <summary>A room still bigger than this once cut gets a spur of the corridor into it, m²; the spur's width, plan cells.</summary>
        const float SpurFrom = 46f;
        const int SpurWide = BlockPlanner.LaneCells;

        /// <summary>
        /// A deep room with only a short wall on the corridor: the corridor goes on into it (a spur as wide as any corridor),
        /// and what lies left, right and at the end of it are rooms of their own, each with its door on the spur. The spur
        /// that leaves the best-shaped rooms; none where a piece of the room would not be one.
        /// </summary>
        static void Spur(PlanContext c, List<PlanRegion> regions, int[,] owner, int id, System.Random rng)
        {
            var r = regions[id];
            var b = RegionGrid.BoundsOf(r.Cells);
            var mine = new HashSet<Vector2Int>(r.Cells);
            List<Vector2Int>[] best = null;
            int into = -1;
            float bs = float.MinValue;
            foreach (var way in FloorZoner.Dirs4)
            {
                var side = new Vector2Int(Mathf.Abs(way.y), Mathf.Abs(way.x));
                int depth = way.x != 0 ? b.width : b.height, width = way.x != 0 ? b.height : b.width;
                var start = new Vector2Int(way.x < 0 ? b.xMax - 1 : b.xMin, way.y < 0 ? b.yMax - 1 : b.yMin);
                Vector2Int At(int u, int v) => start + side * u + way * v;
                for (int u = ((start.x * side.x + start.y * side.y) & 1) == 0 ? 0 : 1; u + SpurWide <= width; u += M)
                {
                    // it goes on from one corridor, across the whole of its width
                    int from = -1;
                    bool opens = true;
                    for (int k = 0; k < SpurWide && opens; k++)
                    {
                        var p = At(u + k, -1);
                        int o = p.x >= 0 && p.y >= 0 && p.x < c.Plan.NX && p.y < c.Plan.NZ ? owner[p.x, p.y] : -1;
                        opens = o >= 0 && regions[o].Type == RoomType.Corridor && !regions[o].Fixed && (from < 0 || from == o);
                        from = o;
                    }
                    if (!opens) continue;
                    for (int length = 3 * M; length <= depth; length += M)
                    {
                        // (0 the spur, 1 and 2 beside it, 3 across its end)
                        var parts = new[] { new List<Vector2Int>(), new List<Vector2Int>(), new List<Vector2Int>(), new List<Vector2Int>() };
                        for (int v = 0; v < depth; v++)
                            for (int k = 0; k < width; k++)
                            {
                                var p = At(k, v);
                                if (mine.Contains(p)) parts[v >= length ? 3 : k < u ? 1 : k >= u + SpurWide ? 2 : 0].Add(p);
                            }
                        if (parts[0].Count != length * SpurWide) break;
                        var hall = new HashSet<Vector2Int>(parts[0]);
                        float s = -length * 0.05f;
                        bool good = true;
                        for (int k = 1; k < 4 && good; k++)
                        {
                            if (parts[k].Count == 0) continue;
                            good = Fits(c, regions, owner, parts[k], false, regions[from].Cluster, hall, k == 3 ? SpurWide : PartWall);
                            if (good) s -= Long(parts[k]) + Mathf.Max(0f, parts[k].Count / (float)(M * M) - CutFrom) * 0.04f;
                        }
                        if (!good || s <= bs) continue;
                        bs = s;
                        best = parts;
                        into = from;
                    }
                }
            }
            if (best == null) return;
            foreach (var p in best[0]) owner[p.x, p.y] = into;
            regions[into].Cells.AddRange(best[0]);
            Join(r, regions[into].Cluster);
            r.Cells.Clear();
            for (int k = 1; k < 4; k++)
            {
                if (best[k].Count == 0) continue;
                int part = id;
                if (r.Cells.Count == 0) r.Cells.AddRange(best[k]);
                else part = Part(regions, owner, r, best[k], rng);
                Halve(c, regions, owner, part, false, rng);
            }
        }

        /// <summary>
        /// A piece of a room made a room of its own (its index), of the room's department: on a ward or by the theatres doctors'
        /// rooms and treatment rooms side by side, not a row of the same; an outpatients' clinic stays examination rooms, an
        /// office part offices (a department reads as one).
        /// </summary>
        static int Part(List<PlanRegion> regions, int[,] owner, PlanRegion of, List<Vector2Int> cells, System.Random rng)
        {
            var made = new PlanRegion { Type = of.Type, Shape = of.Shape, Typed = true, Cluster = of.Cluster, Piece = of.Piece, Unit = of.Unit };
            made.Cells.AddRange(cells);
            int id = regions.Count;
            foreach (var p in cells) owner[p.x, p.y] = id;
            regions.Add(made);
            if (of.Type != RoomType.Ward && of.Unit is HospitalUnit.Ward or HospitalUnit.Theatres or HospitalUnit.None && rng.Next(2) == 0) made.Type = of.Type == RoomType.Office ? RoomType.Infirmary : RoomType.Office;
            return id;
        }

        /// <summary>
        /// A room cut in two across, and the halves again while they are big: the cut (on a whole metre) that leaves both
        /// halves good rooms of their own (<see cref="Fits"/>: near a rectangle, each with its wall on a corridor, a ward's on
        /// the facade too) and the most even pair; a room no cut suits stays whole.
        /// </summary>
        static void Halve(PlanContext c, List<PlanRegion> regions, int[,] owner, int id, bool ward, System.Random rng)
        {
            var r = regions[id];
            if (BlockRoomTypes.AreaOf(r) < (ward ? WardFrom : From(c))) return;
            var b = RegionGrid.BoundsOf(r.Cells);
            List<Vector2Int> one = null, two = null;
            float bs = float.MinValue;
            // (its halves stay the cluster's where both open on its hall, else they are the floor's, off the corridor behind it)
            int cluster = r.Cluster;
            while (true)
            {
                for (int axis = 0; axis < 2; axis++)
                {
                    int from = axis == 0 ? b.xMin : b.yMin, to = axis == 0 ? b.xMax : b.yMax;
                    for (int at = (from + PartThin + M - 1) / M * M; at <= to - PartThin; at += M)
                    {
                        var p = new List<Vector2Int>();
                        var q = new List<Vector2Int>();
                        foreach (var cell in r.Cells) ((axis == 0 ? cell.x : cell.y) < at ? p : q).Add(cell);
                        if (!Fits(c, regions, owner, p, ward, cluster) || !Fits(c, regions, owner, q, ward, cluster)) continue;
                        float s = -Mathf.Abs(p.Count - q.Count) / (float)r.Cells.Count - Long(p) - Long(q);
                        if (s <= bs) continue;
                        bs = s;
                        (one, two) = (p, q);
                    }
                }
                if (one != null || cluster < 0) break;
                cluster = -1;
            }
            if (one == null) return;
            Join(r, cluster);
            r.Cells.Clear();
            r.Cells.AddRange(one);
            int other = Part(regions, owner, r, two, rng);
            Halve(c, regions, owner, id, ward, rng);
            Halve(c, regions, owner, other, ward, rng);
        }

        /// <summary>How much longer than wide (0: a square).</summary>
        static float Long(List<Vector2Int> cells)
        {
            var b = RegionGrid.BoundsOf(cells);
            return Mathf.Max(b.width, b.height) / (float)Mathf.Min(b.width, b.height) - 1f;
        }

        /// <summary>A room made one of this cluster (its door on the cluster's own hall), or of none (its door on the floor's corridors).</summary>
        static void Join(PlanRegion r, int cluster)
        {
            if (r.Cluster == cluster) return;
            r.Cluster = cluster;
            r.Piece = cluster < 0 ? RegionPiece.Single : RegionPiece.ClusterRoom;
        }

        /// <summary>
        /// Whether a part is a room of its own: its size and shape, a wall for its door on one corridor — of the floor's, or of
        /// its cluster's own hall (<paramref name="cluster"/>; a door opens on no other: <see cref="BlockRoomTypes.ClusterAllows"/>).
        /// </summary>
        static bool Fits(PlanContext c, List<PlanRegion> regions, int[,] owner, List<Vector2Int> part, bool ward, int cluster, HashSet<Vector2Int> spur = null, int wall = PartWall)
        {
            bool clinic = !ward && Clinic(c);
            if (part.Count < (clinic ? ClinicMin : CutMin) * M * M) return false;
            var b = RegionGrid.BoundsOf(part);
            int thin = Mathf.Min(b.width, b.height);
            if (thin < (clinic ? ClinicThin : PartThin) || (part.Count < 0.75f * b.width * b.height) || Mathf.Max(b.width, b.height) > PartAspect * thin) return false;
            // its wall on one corridor (or the lobby, a stair hall), and a ward's outside
            var way = new Dictionary<int, int>();
            int outside = 0, most = 0;
            foreach (var p in part)
                foreach (var d in FloorZoner.Dirs4)
                {
                    var q = p + d;
                    if (q.x < 0 || q.y < 0 || q.x >= c.Plan.NX || q.y >= c.Plan.NZ || !c.Footprint[q.x, q.y]) { outside++; continue; }
                    int o = spur != null && spur.Contains(q) ? int.MaxValue : owner[q.x, q.y];
                    if (o < 0 || o != int.MaxValue && (!RoomTraits.Circulation(regions[o].Type) || regions[o].Cluster != cluster)) continue;
                    way.TryGetValue(o, out int had);
                    way[o] = had + 1;
                    most = Mathf.Max(most, had + 1);
                }
            return most >= wall && (!ward || outside >= 2 * M);
        }

        /// <summary>How far apart two theatres of one suite stand at the most, metres (middle to middle), to count as side by side.</summary>
        const float SuiteReach = 12f;

        /// <summary>A room a theatre fits: a plain one 5.5 m across on a corridor.</summary>
        /// <summary>The smallest theatre, m² (the table, its lamps and the staff round it: real ones are 36–55 m²).</summary>
        const float TheatreLeast = 38f;

        static bool Theatre(PlanRegion r, HashSet<PlanRegion> nearCorridor) =>
            r.Cells.Count > 0 && r.Type != RoomType.Corridor && !r.Fixed && BlockRoomTypes.Square(r) && BlockRoomTypes.Thin(r) >= 11
            && BlockRoomTypes.AreaOf(r) >= TheatreLeast && BlockRoomTypes.AreaOf(r) <= 80f && nearCorridor.Contains(r);

        static float Apart(PlanRegion a, PlanRegion b) => (RegionGrid.BoundsOf(a.Cells).center - RegionGrid.BoundsOf(b.Cells).center).magnitude / M;

        /// <summary>Metres from a room to the bed lift's landing (0: the hospital has none).</summary>
        internal static float FromBedLift(PlanContext c, PlanRegion r)
        {
            foreach (var core in c.LiftCores)
                if (core.Beds) return (core.Landing.center - RegionGrid.BoundsOf(r.Cells).center).magnitude / M;
            return 0f;
        }

        /// <summary>The theatres of the top floor, chosen together: the group of <paramref name="want"/> that stands closest, off the facade.</summary>
        internal static List<PlanRegion> Suite(PlanContext c, List<PlanRegion> rooms, HashSet<PlanRegion> nearCorridor, int want)
        {
            var fit = new List<PlanRegion>();
            foreach (var r in rooms) if (!r.Typed && Theatre(r, nearCorridor)) fit.Add(r);
            List<PlanRegion> best = new();
            float bs = float.MinValue;
            foreach (var first in fit)
            {
                var group = new List<PlanRegion>(fit);
                group.Sort((a, b) => Apart(a, first).CompareTo(Apart(b, first)));
                if (group.Count > want) group.RemoveRange(want, group.Count - want);
                // (a third theatre only beside the others; two there always are, however far)
                while (group.Count > 2 && Apart(group[^1], first) > SuiteReach * 1.5f) group.RemoveAt(group.Count - 1);
                float s = 0f;
                foreach (var r in group) s += 12f - Apart(r, first) - RoomTyper.OutsideWall(c, r) * 0.25f + BlockRoomTypes.AreaOf(r) * 0.05f - FromBedLift(c, r) * 0.25f;
                if (s > bs) { bs = s; best = group; }
            }
            return best;
        }

        /// <summary>
        /// Two rooms of a row join into one theatre until the floor has <paramref name="want"/> of them side by side (or
        /// nothing more to join): first beside a room that is one already.
        /// </summary>
        internal static void MakeTheatres(List<PlanRegion> regions, int[,] owner, int nx, int nz, HashSet<PlanRegion> nearCorridor, int want)
        {
            for (int round = 0; round < want + 1; round++)
            {
                var have = new List<PlanRegion>();
                foreach (var r in regions) if (Theatre(r, nearCorridor)) have.Add(r);
                int most = 0;
                foreach (var a in have)
                {
                    int n = 0;
                    foreach (var b in have) if (Apart(a, b) <= SuiteReach) n++;
                    most = Mathf.Max(most, n);
                }
                if (most >= want) return;
                int into = -1, from = -1;
                float nearest = float.MaxValue;
                foreach (var kv in RegionGrid.Borders(owner, nx, nz))
                {
                    var (i, j) = kv.Key;
                    var a = regions[i]; var b = regions[j];
                    if (a.Cells.Count == 0 || b.Cells.Count == 0 || a.Fixed || b.Fixed || a.Type == RoomType.Corridor || b.Type == RoomType.Corridor) continue;
                    if (!nearCorridor.Contains(a) && !nearCorridor.Contains(b) || Theatre(a, nearCorridor) || Theatre(b, nearCorridor)) continue;
                    var ba = RegionGrid.BoundsOf(a.Cells); var bb = RegionGrid.BoundsOf(b.Cells);
                    var u = new RectInt(Mathf.Min(ba.xMin, bb.xMin), Mathf.Min(ba.yMin, bb.yMin), 0, 0);
                    u.xMax = Mathf.Max(ba.xMax, bb.xMax); u.yMax = Mathf.Max(ba.yMax, bb.yMax);
                    float sum = BlockRoomTypes.AreaOf(a) + BlockRoomTypes.AreaOf(b);
                    // together a plain rectangle, wide enough for the table and its machines
                    if (u.width * u.height != a.Cells.Count + b.Cells.Count || Mathf.Min(u.width, u.height) < 11 || sum < 26f || sum > 80f) continue;
                    float apart = have.Count == 0 ? 0f : float.MaxValue;
                    foreach (var r in have) apart = Mathf.Min(apart, (u.center - RegionGrid.BoundsOf(r.Cells).center).magnitude / M);
                    if (apart >= nearest || have.Count >= 2 && apart > SuiteReach) continue; // (two there are: only one beside them is worth two rooms)
                    nearest = apart;
                    (into, from) = nearCorridor.Contains(a) ? (i, j) : (j, i);
                }
                if (into < 0) return;
                RegionGrid.Absorb(regions, owner, from, into);
            }
        }
    }
}
