using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The groups along a room's walls: runs of storage, desks, counters and the room's own pieces, backs to the wall, a walkway in front.
    /// </summary>
    internal sealed class WallFurnisher : FurnishWorker
    {
        public WallFurnisher(FurnishSite site) : base(site) { }

        /// <summary>From a wall's line to the first place a group may start: the face of the wall at its end and 3 cm.</summary>
        static readonly float RunStart = LevelMetrics.WallThickness / 2f + 0.03f;

        /// <summary>Of the groups along a wall, this share leaves a step of free wall after it; the rest stand side by side.</summary>
        const float BreakChance = 0.15f;

        internal void Walls(PlanRoom room)
        {
            // a corridor is a walkway (1.7 m stays free in front of its things, far apart), a room keeps an aisle
            bool corridor = room.Type == RoomType.Corridor;
            foreach (var (w, n) in RunsOf(room)) // longest first: the big pieces get the long walls
                AlongWall(room, w, n, corridor ? 1.4f : Aisle + 0.1f, 3, corridor);
        }

        /// <summary>
        /// Groups of the room's set along one run of wall, from its start to its end: side by side as furniture stands in a
        /// room (now and then a step of bare wall after one), the first from the corner. What does not fit at a spot (too
        /// deep for the room, tall under a window, one too many) gives way to another group of the set before the spot is
        /// given up; the next try is just past whatever stood in the way. Stops when <paramref name="enough"/> says so (true).
        /// </summary>
        bool AlongWall(PlanRoom room, PlanWall w, Vector3 n, float walk, int attempts, bool corridor, System.Func<bool> enough = null)
        {
            float y = LevelLayout.FloorY(room.Floor);
            var u = new Vector3(w.Dir.x, 0, w.Dir.y);
            var start = new Vector3(w.A.x, y, w.A.y);
            float end = w.Length - RunStart;
            float t = corridor ? R(0.15f, 0.9f) : RunStart;
            while (t < end - 0.15f)
            {
                var face = start + u * t + n * (LevelMetrics.WallThickness / 2f);
                float placed = 0f;
                for (int attempt = 0; attempt < attempts && placed <= 0f; attempt++)
                {
                    var batch = new PieceBatch();
                    float width = WallGroup(room, batch, face, u, n);
                    if (width <= 0f || t + width > end) continue;
                    // the group spans [t, t + width] along the wall: shift its pieces to the group's middle
                    var shift = u * (width / 2f);
                    for (int i = 0; i < batch.Pieces.Count; i++)
                    {
                        var p = batch.Pieces[i];
                        p.Pos += shift;
                        batch.Pieces[i] = p;
                    }
                    for (int i = 0; i < batch.Items.Count; i++) batch.Items[i] += shift;
                    for (int i = 0; i < batch.Drops.Count; i++) { var d = batch.Drops[i]; d.Spot += shift; batch.Drops[i] = d; }
                    if (Deep(room, face + shift, n, batch, walk) && Placer.TryCommit(room, batch, front: n, ahead: Mathf.Min(Aisle, walk))) placed = width;
                }
                if (placed <= 0f) { t = PastBlock(room.Floor, start, u, n, t); continue; }
                if (enough != null && enough()) return true;
                t += placed + (corridor ? R(4f, 10f) : Chance(BreakChance) && m_Only == null ? R(0.4f, 1.0f) : R(0f, 0.04f)); // (a lining of one piece: no breaks)
            }
            return false;
        }

        /// <summary>The walkway kept in front of an archive's lining: an archive's aisle, narrower than a room's (the walk check still keeps the room one piece).</summary>
        const float ArchiveAisle = 0.9f;

        /// <summary>
        /// An archive's walls lined with its shelving end to end (user, 2026-12-10: the archives with their walls full of
        /// shelving read best, the ones with bare walls between a few pieces read as empty): after the mixed pass, every run
        /// takes the layout's own shelf (chart shelving, or steel shelving of boxes) wherever one still fits, side by side.
        /// </summary>
        internal void LineArchive(PlanRoom room)
        {
            if (room.Type != RoomType.Archive) return;
            // (the walk spots taken again, into the aisle before the walls: the rest of the room's passes keep them)
            Site.Lining = true;
            try { Walker.BeginRoomWalk(room); }
            finally { Site.Lining = false; }
            m_Only = ClinicRooms.ArchiveLayoutOf(Layout.Seed, room.Id) == ArchiveLayout.Charts ? PropKind.ChartShelf : PropKind.ArchiveShelf;
            try
            {
                foreach (var (w, n) in RunsOf(room))
                    AlongWall(room, w, n, ArchiveAisle - Facing, 1, false); // (Deep looks on past the walk by Facing, in 0.25 m steps; the walk check keeps the room one piece)
            }
            finally { m_Only = null; }
        }

        /// <summary>
        /// A program-first hospital's rooms the passes above left bare (user, 2026-12-21: too many rooms read as empty) — small
        /// and narrow, a way through a wall or two: an aisle an archive's width is enough in front of their walls, their own
        /// set once more along every run until the furniture takes <see cref="LeastCover"/> of the floor, then the piece the
        /// room is lined with (<see cref="LinedWith"/>: the sets have one or two of most things).
        /// </summary>
        internal void LineBare(PlanRoom room)
        {
            if (!Plan.FromBrief || room.Type is RoomType.Corridor or RoomType.Hall or RoomType.Archive || room.Claim == BriefClaim.Storage) return;
            if (Cover(room) >= LeastCover) return;
            Site.Lining = true;
            try { Walker.BeginRoomWalk(room); }
            finally { Site.Lining = false; }
            var runs = RunsOf(room);
            foreach (var (w, n) in runs)
                if (AlongWall(room, w, n, ArchiveAisle - Facing, 6, false, () => Cover(room) >= LeastCover)) return;
            m_Only = LinedWith(room.Type);
            if (m_Only == null) return;
            try
            {
                foreach (var (w, n) in runs)
                    if (AlongWall(room, w, n, ArchiveAisle - Facing, 1, false, () => Cover(room) >= LeastCover)) return;
            }
            finally { m_Only = null; }
        }

        /// <summary>What a small room's walls are lined with where its set ran out (null: nothing of its own to repeat).</summary>
        static PropKind? LinedWith(RoomType type) => type switch
        {
            RoomType.Storage => PropKind.StorageRack,
            RoomType.CleanUtility => PropKind.PharmacySteelShelf,
            RoomType.DirtyUtility => PropKind.LouvredCupboard,
            RoomType.Kitchen => PropKind.KitchenCounter,
            RoomType.Restroom => PropKind.ToiletStall,
            RoomType.LockerRoom => PropKind.Lockers,
            _ => null,
        };

        /// <summary>The share of a room's floor its furniture should take at least.</summary>
        const float LeastCover = 0.18f;

        /// <summary>The share of a room's floor its standing furniture takes.</summary>
        float Cover(PlanRoom room)
        {
            float sum = 0f;
            foreach (var kv in RoomCounts)
            {
                if (PropFootprints.OnWall.Contains(kv.Key)) continue;
                var r = PropFootprints.FootprintOf(kv.Key);
                sum += kv.Value * r.width * r.height;
            }
            return sum / Mathf.Max(1f, room.Area);
        }

        readonly List<Rect> m_Probe = new();

        /// <summary>Set: <see cref="WallGroup"/> puts just this piece (one reserved before the room's own set, see <see cref="Station"/>).</summary>
        PropKind? m_Only;

        /// <summary>
        /// The garage's car upgrade station whole (4.9 m, a gantry over a bench): against the hall's longest wall it fits,
        /// before the hall's own benches and racks take the walls. Put in later in the place of a piece, a crowded hall
        /// had no wall left for it and it shrank to a toy (<see cref="HouseFeatures.PointOfInterest"/> keeps it as it is).
        /// </summary>
        internal void Station(PlanRoom room)
        {
            if (room.Type != RoomType.Workshop || HouseFeatures.PointOfInterestKind(HouseFeatures.LocationOf(Layout.Kind)) != PropKind.Workbench) return;
            if (Layout.Props.Exists(p => p.Kind == PropKind.Workbench)) return;
            float need = PropFootprints.FootprintOf(PropKind.Workbench).width + 2f * RunStart;
            m_Only = PropKind.Workbench;
            try
            {
                foreach (var (w, n) in RunsOf(room))
                    if (w.Length >= need && AlongWall(room, w, n, Aisle + 0.1f, 1, false, () => true)) return;
            }
            finally { m_Only = null; }
        }

        /// <summary>
        /// Where along a wall the next try goes after nothing fitted at <paramref name="t"/>: just past the furniture or the
        /// kept spot (a doorway's step, a stair's approach) standing at the wall there, else a quarter of a metre on. Stepping
        /// half a metre blindly left a hole after every piece that was in the way.
        /// </summary>
        float PastBlock(int floor, Vector3 start, Vector3 u, Vector3 n, float t)
        {
            var a = start + u * t + n * (LevelMetrics.WallThickness / 2f + 0.02f);
            var b = start + u * (t + 0.25f) + n * (LevelMetrics.WallThickness / 2f + 0.9f);
            var probe = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
            m_Probe.Clear();
            Taken[floor].Query(probe, m_Probe);
            KeepClear[floor].Query(probe, m_Probe);
            if (m_Probe.Count == 0) return t + 0.25f;
            float far = t;
            var s0 = new Vector3(start.x, 0, start.z);
            foreach (var r in m_Probe)
            {
                far = Mathf.Max(far, Vector3.Dot(new Vector3(r.xMin, 0, r.yMin) - s0, u));
                far = Mathf.Max(far, Vector3.Dot(new Vector3(r.xMax, 0, r.yMin) - s0, u));
                far = Mathf.Max(far, Vector3.Dot(new Vector3(r.xMin, 0, r.yMax) - s0, u));
                far = Mathf.Max(far, Vector3.Dot(new Vector3(r.xMax, 0, r.yMax) - s0, u));
            }
            // the next group's footprint must keep the commit's gap (4 cm) from it
            return Mathf.Max(t + 0.05f, far + 0.05f);
        }

        /// <summary>
        /// The room's walls as runs: collinear pieces of wall that meet end to end (one for each room behind it) are one
        /// straight face on this side — furnished one by one, every joint between them broke the row with a gap.
        /// Longest first; rails, curves and runs under 0.9 m left out (as <see cref="RoomInside.FacesOf"/>).
        /// </summary>
        List<(PlanWall w, Vector3 n)> RunsOf(PlanRoom room)
        {
            var parts = new List<(Vector2 n, float line, float a, float b, PlanWall w)>();
            foreach (var w in Plan.Walls)
            {
                if (w.Floor != room.Floor || w.Railing || w.Shaped || w.Length < 0.01f) continue;
                if (w.RoomA != room.Id && w.RoomB != room.Id) continue;
                var d = w.Dir;
                var n = new Vector2(-d.y, d.x);
                var mid = w.At(w.Length / 2f);
                if (!Inside.InRoom(room.Floor, room.Id, mid.x + n.x * 0.3f, mid.y + n.y * 0.3f)) n = -n;
                if (!Inside.InRoom(room.Floor, room.Id, mid.x + n.x * 0.3f, mid.y + n.y * 0.3f)) continue;
                // along the run: the direction that keeps the room on the left of it, as for every piece of it
                var along = new Vector2(n.y, -n.x);
                float ta = Vector2.Dot(w.A, along), tb = Vector2.Dot(w.B, along);
                parts.Add((n, Vector2.Dot(w.A, n), Mathf.Min(ta, tb), Mathf.Max(ta, tb), w));
            }
            parts.Sort((p, q) =>
            {
                int c = Mathf.RoundToInt(p.n.x * 10f).CompareTo(Mathf.RoundToInt(q.n.x * 10f));
                if (c == 0) c = Mathf.RoundToInt(p.n.y * 10f).CompareTo(Mathf.RoundToInt(q.n.y * 10f));
                if (c == 0) c = Mathf.RoundToInt(p.line * 100f).CompareTo(Mathf.RoundToInt(q.line * 100f));
                return c != 0 ? c : p.a.CompareTo(q.a);
            });
            var list = new List<(PlanWall w, Vector3 n)>();
            for (int i = 0; i < parts.Count;)
            {
                var p = parts[i];
                float a = p.a, b = p.b;
                int j = i + 1;
                for (; j < parts.Count; j++)
                {
                    var q = parts[j];
                    if ((q.n - p.n).sqrMagnitude > 1e-4f || Mathf.Abs(q.line - p.line) > 0.01f || q.a > b + 0.01f) break;
                    b = Mathf.Max(b, q.b);
                }
                if (j == i + 1)
                {
                    // (as a merged run: the room on its left — a piece seen from its other side comes reversed, FaceInto)
                    if (p.w.Length >= 0.9f) list.Add(FurnishGeometry.FaceInto(p.w, (x, z) => Vector2.Dot(new Vector2(x, z) - p.w.At(p.w.Length / 2f), p.n) > 0f));
                }
                else if (b - a >= 0.9f)
                {
                    var along = new Vector2(p.n.y, -p.n.x);
                    list.Add((new PlanWall { Floor = room.Floor, A = p.n * p.line + along * a, B = p.n * p.line + along * b, RoomA = room.Id }, new Vector3(p.n.x, 0, p.n.y)));
                }
                i = j;
            }
            list.Sort((p, q) => q.w.Length.CompareTo(p.w.Length));
            return list;
        }

        /// <summary>
        /// A walkway stays in front of a group along a wall: <paramref name="walk"/> of the room's floor, and no other
        /// furniture within <see cref="Facing"/> more — the walkability check wants more room between two pieces than
        /// between a piece and a bare wall (<see cref="WalkGrid"/>: the navmesh erodes more around furniture).
        /// </summary>
        internal bool Deep(PlanRoom room, Vector3 face, Vector3 n, PieceBatch b, float walk = Aisle + 0.1f)
        {
            // the whole footprint, pushed walk further into the room, must still be the room's floor
            var u = Vector3.Cross(Vector3.up, n);
            foreach (var p in b.Pieces)
            {
                var r = PropFootprints.FootAt(p.Kind, p.Pos, p.Yaw);
                if (!Clear(new Vector3(r.xMin, 0, r.yMin)) || !Clear(new Vector3(r.xMax, 0, r.yMin))
                    || !Clear(new Vector3(r.xMin, 0, r.yMax)) || !Clear(new Vector3(r.xMax, 0, r.yMax))) return false;
            }
            return true;

            bool Clear(Vector3 c)
            {
                for (float d = 0f; d <= walk + Facing + 0.01f; d += 0.25f)
                {
                    var q = c + n * d;
                    if (d <= walk + 0.01f && !Inside.InRoom(room.Floor, room.Id, q.x, q.z)) return false;
                    if (d > 0.2f && Taken[room.Floor].Contains(new Vector2(q.x, q.z))) return false;
                }
                return true;
            }
        }

        /// <summary>One group of the room's set along a wall, laid out from the wall's face (u along it from 0 to the returned width, n into the room).</summary>
        float WallGroup(PlanRoom room, PieceBatch b, Vector3 face, Vector3 u, Vector3 n)
        {
            var s = new GroupSpot(new WallFrame(face, u, n), b, Rng);
            if (m_Only is PropKind only) return s.Single(only, PropFootprints.FootprintOf(only).width + 0.05f);
            int roll = Rng.Next(100);
            return FurnishingOf(room)?.Wall(room, s, roll) ?? 0f;
        }

        /// <summary>
        /// A room the rules above left almost bare (small, doors on every wall, windows): its own wall groups once more,
        /// at every spot of every wall, more tries at each, until it has a few pieces for its size.
        /// </summary>
        internal void Sparse(PlanRoom room)
        {
            if (room.Type is RoomType.Corridor or RoomType.Hall) return;
            int want = Mathf.Clamp(Mathf.RoundToInt(room.Area / 5f), 3, 8);
            int Have() { int n = 0; foreach (var kv in RoomCounts) n += kv.Value; return n; }
            if (Have() >= want) return;
            foreach (var (w, n) in RunsOf(room))
                if (AlongWall(room, w, n, Aisle, 4, false, () => Have() >= want)) return;
        }
    }
}
