using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The safety net under all the rules: a walker 0.8 m wide (a robot) must get from the hatch to the middle of
    /// every room. Checked on a grid of each floor (<see cref="WalkGrid"/>); where rooms stay out of reach, the furniture
    /// groups that wall them off go (with their loot), until everything is reachable. While a room is furnished, every group
    /// is checked against the room's own walk.
    /// </summary>
    internal sealed class WalkGuard : FurnishWorker
    {
        public WalkGuard(FurnishSite site) : base(site) { }

        /// <summary>
        /// The middle of this room is for its furniture (a meeting room's table, a restroom's stalls): the patrol stands
        /// by the door instead (<see cref="PatrolPlan.PatrolSpot"/>) and "reached" means any free spot near the middle.
        /// </summary>
        public static bool MiddleIsFurniture(LevelLayout l, PlanRoom r) => RoomTraits.MiddleIsFurniture(r.Type)
            || (r.Type == RoomType.Infirmary && l.PlanKind == HouseKind.Hospital && ClinicRooms.SpecialtyOf(l.Seed) == HospitalSpecialty.Dental); // (a dental surgery's chair)

        /// <summary>
        /// The room's middle is walked to, but an island may stand on its very centre (a hospital lab's benches): the patrol
        /// stands by the door (<see cref="PatrolPlan.PatrolSpot"/>), and while furnishing "the middle" is what the whole-house
        /// pass asks for (<see cref="WalkGrid.Reached(bool[], PlanRoom)"/>), taken again for every group: the free floor
        /// nearest the centre within 1.5 m, and where none is left, half of the room's free floor.
        /// With the centre's own cell fixed, no island went into a lab under 7 m: its middle stayed bare.
        /// </summary>
        public static bool IslandOnCentre(LevelLayout l, PlanRoom r) => r.Type == RoomType.Lab && l.PlanKind == HouseKind.Hospital;

        /// <summary>
        /// An archive's walk spots while its walls are lined (<see cref="WallFurnisher.LineArchive"/>), in from them: past a lining shelf
        /// (0.6 m from the wall's line) and the clutter round it. Taken again then, round the pieces already in: on 0.9 m a shelf
        /// at a wall's middle stood on the spot; on 1.4 m from the start, the sorting table and the compact bank lost theirs.
        /// </summary>
        const float ArchiveTargetInset = 1.4f;

        // The room being furnished, as the walkability check will see it (same grid, same margins): its free cells
        // without furniture, and the spots a walker must still get between: its middle, the inner side of each of its
        // doorways and open passages, the ends of its stairs.
        PlanRoom m_WalkRoom;

        int m_WX, m_WZ, m_WNX, m_WNZ;

        bool[] m_WBare, m_WFree, m_WSeen;

        readonly List<int> m_WTargets = new();

        /// <summary>The middle's target cell where it may move to the free floor nearest the centre (<see cref="IslandOnCentre"/>); −1: fixed or none.</summary>
        int m_WMiddle = -1;

        /// <summary>The room's middle is checked the moving way (<see cref="IslandOnCentre"/>; not where the furniture before it had cut the middle off already).</summary>
        bool m_WIsland;

        readonly List<int> m_WStack = new();

        readonly List<Rect> m_WRects = new();

        const float WalkCell = 0.25f, WalkAgent = 0.4f, WalkClutter = 0.55f; // those of Walk

        internal void BeginRoomWalk(PlanRoom room)
        {
            m_WalkRoom = room;
            var b = room.Bounds;
            m_WX = Mathf.FloorToInt(b.xMin / WalkCell);
            m_WZ = Mathf.FloorToInt(b.yMin / WalkCell);
            m_WNX = Mathf.CeilToInt(b.xMax / WalkCell) - m_WX;
            m_WNZ = Mathf.CeilToInt(b.yMax / WalkCell) - m_WZ;
            int n = m_WNX * m_WNZ;
            if (m_WBare == null || m_WBare.Length < n) { m_WBare = new bool[n]; m_WFree = new bool[n]; m_WSeen = new bool[n]; }
            float reach = LevelMetrics.WallThickness / 2f + WalkAgent - 0.01f;
            for (int z = 0; z < m_WNZ; z++)
                for (int x = 0; x < m_WNX; x++)
                {
                    float cx = (m_WX + x + 0.5f) * WalkCell, cz = (m_WZ + z + 0.5f) * WalkCell;
                    // this room's floor, a walker's half width off everything that is not (walls; other rooms count too:
                    // the way through a doorway is checked by the whole-house pass, here only the way to it)
                    m_WBare[z * m_WNX + x] = Inside.InRoom(room.Floor, room.Id, cx, cz)
                        && Inside.InRoom(room.Floor, room.Id, cx - reach, cz) && Inside.InRoom(room.Floor, room.Id, cx + reach, cz)
                        && Inside.InRoom(room.Floor, room.Id, cx, cz - reach) && Inside.InRoom(room.Floor, room.Id, cx, cz + reach);
                }
            // a staircase in the room is solid, as in the whole-house pass (Walk): else a piece beside it could close the way
            // round it and only the final check would see it (taking half the house's furniture with it)
            foreach (var st in Layout.Stairs)
            {
                if (st.Floor != room.Floor && st.Floor + 1 != room.Floor) continue;
                var sa = StairHoles.StairArea(st, WalkAgent + 0.05f);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(sa.xMin / WalkCell) - m_WX), x1 = Mathf.Min(m_WNX - 1, Mathf.FloorToInt(sa.xMax / WalkCell) - m_WX);
                int z0 = Mathf.Max(0, Mathf.FloorToInt(sa.yMin / WalkCell) - m_WZ), z1 = Mathf.Min(m_WNZ - 1, Mathf.FloorToInt(sa.yMax / WalkCell) - m_WZ);
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        m_WBare[z * m_WNX + x] = false;
            }
            m_WTargets.Clear();
            m_WMiddle = -1;
            m_WIsland = false;
            Stamp(null); // the targets are cells a walker can stand on now (with the hatch, the vents' desks, the cage)
            void Target(Vector3 p, int reach = 4, bool houseOrder = false)
            {
                // the free cell nearest to the spot, within 1 m (a stair's end and the middle: 1.5 m, as the whole-house pass has them)
                int best = NearestFree(p, reach, houseOrder);
                if (best >= 0 && !m_WTargets.Contains(best)) m_WTargets.Add(best);
            }
            if (!MiddleIsFurniture(Layout, room))
            {
                bool island = IslandOnCentre(Layout, room);
                Target(room.Center, MiddleReach, island); // as Walk.Reached: the free cell nearest the middle within 1.5 m
                // (the room walked again, LineBare: an island may cover the centre by now — then there is no target, and
                // the middle is still asked for the moving way)
                if (island) { m_WMiddle = NearestFree(room.Center, MiddleReach, true); m_WIsland = true; }
            }
            else if (room.Type == RoomType.Archive && ClinicRooms.ArchiveLayoutOf(Layout.Seed, room.Id) == ArchiveLayout.Compact)
            {
                // the compact store: its bank of carriages runs out from a long wall's middle (2.2 m deep, no smaller shape),
                // so only the two ends of the room along its length — with the door alone nothing was checked, and the
                // final pass took out the bank and the shelving that had closed the way (a 4 x 8 m store left with one shelf)
                var rb = room.Bounds;
                float inset = Site.Lining ? ArchiveTargetInset : 0.9f;
                if (rb.width >= rb.height) { float h = rb.width / 2f - inset; if (h > 0.4f) { Target(room.Center + new Vector3(h, 0f, 0f)); Target(room.Center - new Vector3(h, 0f, 0f)); } }
                else { float h = rb.height / 2f - inset; if (h > 0.4f) { Target(room.Center + new Vector3(0f, 0f, h)); Target(room.Center - new Vector3(0f, 0f, h)); } }
            }
            else if (room.Type is RoomType.Imaging or RoomType.Morgue or RoomType.Pharmacy or RoomType.Archive)
            // (not the intensive care: its beds stand head to the middle of a wall, on these spots — a single room took no bed)
            {
                // a machine stands free in the middle and there is often one door: the floor all round it must stay one piece
                // (the doors alone gave a single target — nothing was checked, and a row of cabinets at each end of the
                // scanner cut the room in two: the final check then took the scanner out)
                var rb = room.Bounds;
                float inset = Site.Lining ? ArchiveTargetInset : 0.9f;
                float hx = rb.width / 2f - inset, hz = rb.height / 2f - inset;
                if (hx > 0.4f) { Target(room.Center + new Vector3(hx, 0f, 0f)); Target(room.Center - new Vector3(hx, 0f, 0f)); }
                if (hz > 0.4f) { Target(room.Center + new Vector3(0f, 0f, hz)); Target(room.Center - new Vector3(0f, 0f, hz)); }
            }
            foreach (var d in Layout.Doorways)
            {
                if (d.Floor != room.Floor || d.Kind is not (EdgeType.Door or EdgeType.Open or EdgeType.Breach)) continue;
                var across = d.Rotation * Vector3.forward;
                foreach (float side in new[] { -0.75f, 0.75f })
                {
                    var p = d.Position + across * side;
                    if (Inside.InRoom(room.Floor, room.Id, p.x, p.z)) Target(p);
                }
            }
            foreach (var s in Layout.Stairs)
            {
                var (bottom, top) = LevelLayout.StairEnds(s);
                if (s.Floor == room.Floor && Inside.InRoom(room.Floor, room.Id, bottom.x, bottom.z)) Target(bottom, 6);
                if (s.Floor + 1 == room.Floor && Inside.InRoom(room.Floor, room.Id, top.x, top.z)) Target(top, 6);
            }
            Baseline();
        }

        /// <summary>How far from the room's centre its middle's free cell may lie, in walk cells (1.5 m).</summary>
        const int MiddleReach = 6;

        /// <summary>
        /// The free cell of m_WFree nearest to the spot within <paramref name="reach"/> cells; −1: none. A room's middle is a
        /// corner of four cells as near as each other: the first found wins — by rows of z, as the targets always were, or with
        /// <paramref name="houseOrder"/> by columns of x, as the whole-house pass looks (WalkGrid.Reached): for a middle that
        /// moves, so that both mean one cell. The targets of every other room keep their order — and so their houses.
        /// </summary>
        int NearestFree(Vector3 p, int reach, bool houseOrder)
        {
            int best = -1;
            float bestD = reach * WalkCell;
            int px = Mathf.FloorToInt(p.x / WalkCell) - m_WX, pz = Mathf.FloorToInt(p.z / WalkCell) - m_WZ;
            int side = 2 * reach + 1;
            for (int k = 0; k < side * side; k++)
            {
                int outer = k / side - reach, inner = k % side - reach;
                int x = px + (houseOrder ? outer : inner), z = pz + (houseOrder ? inner : outer);
                if (x < 0 || z < 0 || x >= m_WNX || z >= m_WNZ || !m_WFree[z * m_WNX + x]) continue;
                float d = new Vector2((m_WX + x + 0.5f) * WalkCell - p.x, (m_WZ + z + 0.5f) * WalkCell - p.z).magnitude;
                if (d < bestD) { bestD = d; best = z * m_WNX + x; }
            }
            return best;
        }

        /// <summary>The room's free cells around the furniture already placed (plus <paramref name="more"/>), into m_WFree.</summary>
        void Stamp(List<Rect> more)
        {
            System.Array.Copy(m_WBare, m_WFree, m_WNX * m_WNZ);
            m_WRects.Clear();
            Solid[m_WalkRoom.Floor].Query(Grow(m_WalkRoom.Bounds, 1f), m_WRects);
            if (more != null) m_WRects.AddRange(more);
            foreach (var r in m_WRects)
            {
                var g = Grow(r, WalkClutter);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(g.xMin / WalkCell) - m_WX), x1 = Mathf.Min(m_WNX - 1, Mathf.FloorToInt(g.xMax / WalkCell) - m_WX);
                int z0 = Mathf.Max(0, Mathf.FloorToInt(g.yMin / WalkCell) - m_WZ), z1 = Mathf.Min(m_WNZ - 1, Mathf.FloorToInt(g.yMax / WalkCell) - m_WZ);
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        m_WFree[z * m_WNX + x] = false;
            }
        }

        /// <summary>The free cells of m_WFree reached from <paramref name="start"/>, into m_WSeen.</summary>
        void Flood(int start)
        {
            System.Array.Clear(m_WSeen, 0, m_WNX * m_WNZ);
            if (!m_WFree[start]) return;
            m_WStack.Clear();
            m_WStack.Add(start);
            m_WSeen[start] = true;
            while (m_WStack.Count > 0)
            {
                int i = m_WStack[m_WStack.Count - 1];
                m_WStack.RemoveAt(m_WStack.Count - 1);
                int x = i % m_WNX, z = i / m_WNX;
                if (x > 0 && m_WFree[i - 1] && !m_WSeen[i - 1]) { m_WSeen[i - 1] = true; m_WStack.Add(i - 1); }
                if (x < m_WNX - 1 && m_WFree[i + 1] && !m_WSeen[i + 1]) { m_WSeen[i + 1] = true; m_WStack.Add(i + 1); }
                if (z > 0 && m_WFree[i - m_WNX] && !m_WSeen[i - m_WNX]) { m_WSeen[i - m_WNX] = true; m_WStack.Add(i - m_WNX); }
                if (z < m_WNZ - 1 && m_WFree[i + m_WNX] && !m_WSeen[i + m_WNX]) { m_WSeen[i + m_WNX] = true; m_WStack.Add(i + m_WNX); }
            }
        }

        /// <summary>
        /// The baseline: of the targets, the biggest set the furniture already there (the hatch, desks under vents, the
        /// hostage's cage) leaves linked is what every group must keep linked; the others are dropped. Flooding only from the
        /// first target let a cage over the room's middle drop every doorway: then nothing in that room was checked at all
        /// and the whole-house pass took out a dozen groups round it.
        /// </summary>
        void Baseline()
        {
            Stamp(null);
            m_WTargets.RemoveAll(t => !m_WFree[t]);
            if (m_WTargets.Count < 2) return;
            int best = 0, bestCount = 0;
            for (int k = 0; k < m_WTargets.Count && bestCount < m_WTargets.Count; k++)
            {
                Flood(m_WTargets[k]);
                int count = 0;
                foreach (int t in m_WTargets) if (m_WSeen[t]) count++;
                if (count > bestCount) { bestCount = count; best = k; }
            }
            Flood(m_WTargets[best]);
            int first = m_WTargets[best];
            m_WTargets.RemoveAll(t => !m_WSeen[t]);
            // (the middle cut off before the room's furniture came: it is not asked for at all, as any target dropped here)
            if (m_WMiddle >= 0 && !m_WTargets.Contains(m_WMiddle)) { m_WMiddle = -1; m_WIsland = false; }
            m_WTargets.Remove(first);
            m_WTargets.Insert(0, first);
        }

        /// <summary>With <paramref name="more"/> footprints added, every target is still reached from the first.</summary>
        bool Linked(List<Rect> more, List<int> keep)
        {
            if (keep.Count < 2 && !m_WIsland) return true;
            Stamp(more);
            // a middle that may move (IslandOnCentre), where the furniture stands on its cell: what the whole-house pass will
            // ask of this room (WalkGrid.Reached) — the free floor nearest the centre within 1.5 m, and with none left there
            // (an island with its stools in a 6.5 m lab), half of the room's free floor
            bool covered = m_WIsland && (m_WMiddle < 0 || !m_WFree[m_WMiddle]);
            if (!covered)
            {
                if (keep.Count < 2) return true;
                Flood(keep[0]);
                foreach (int t in keep) if (!m_WSeen[t]) return false;
                return true;
            }
            int moved = NearestFree(m_WalkRoom.Center, MiddleReach, true);
            int start = -1;
            foreach (int t in keep) if (t != m_WMiddle) { start = t; break; }
            if (start < 0) start = moved;
            if (start < 0) return true; // (no doorway to walk from and no floor left by the centre: the whole-house pass has the word)
            Flood(start);
            foreach (int t in keep) if (t != m_WMiddle && !m_WSeen[t]) return false;
            if (moved >= 0) return m_WSeen[moved];
            int free = 0, reached = 0;
            for (int i = m_WNX * m_WNZ - 1; i >= 0; i--)
            {
                if (!m_WFree[i]) continue;
                free++;
                if (m_WSeen[i]) reached++;
            }
            return reached > 0 && (free < 12 || reached >= free * 0.5f);
        }

        /// <summary>
        /// With these footprints added, a walker still gets from the middle of the room to each of its doorways and
        /// stairs: checked when a group is placed, so a group that would wall something off is never put there (the
        /// whole-house check after the furnishing used to take it out again, with its neighbours: rooms went bare).
        /// </summary>
        internal bool StaysWalkable(PlanRoom room, List<Rect> rects)
        {
            if (m_WalkRoom != room) return true; // pieces put outside FurnishRoom (tests, the features)
            return Linked(rects, m_WTargets);
        }

        /// <summary>Rooms whose middle cannot be walked to from the hatch (walls, doorways, stairs, furniture placed so far).</summary>
        public List<PlanRoom> Unreached()
        {
            var grid = new WalkGrid(Layout, Site);
            var reached = grid.Flood();
            var list = new List<PlanRoom>();
            foreach (var r in Layout.Rooms) if (r.Id != Layout.HiddenRoom && !grid.Reached(reached, r.Center)) list.Add(r);
            return list;
        }

        public void EnsureWalkable()
        {
            WalkReport.LastRemoved = 0;
            WalkReport.LastDroppedItems = 0;
            WalkReport.LastNotes.Clear();
            WalkReport.LastCut.Clear();
            for (int round = 0; round < 40; round++)
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                var grid = new WalkGrid(Layout, Site);
                long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
                var reached = grid.Flood();
                long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
                var lostRooms = new List<PlanRoom>();
                // the walker is a robot: it never gets into the hidden room (players do, through its illusion walls)
                foreach (var r in Layout.Rooms) if (r.Id != Layout.HiddenRoom && !grid.Reached(reached, r)) lostRooms.Add(r);
                long t3 = System.Diagnostics.Stopwatch.GetTimestamp();
                var cut = lostRooms.Count > 0 ? grid.Barrier(reached, lostRooms) : new HashSet<int>();
                long t4 = System.Diagnostics.Stopwatch.GetTimestamp();
                long tick = System.Diagnostics.Stopwatch.Frequency / 1000;
                LevelGenerator.Timing.Grid += (t1 - t0) / tick; LevelGenerator.Timing.Flood += (t2 - t1) / tick;
                LevelGenerator.Timing.Reach += (t3 - t2) / tick; LevelGenerator.Timing.Barrier += (t4 - t3) / tick;
                LevelGenerator.Timing.Rounds++;
                if (cut.Count == 0)
                {
                    foreach (var s in Layout.Stairs)
                        WalkReport.LastNotes.Add($"stair from {s.Floor} room {s.Room} reached {grid.Reached(reached, Layout.Rooms[s.Room].Center)} -> room {s.RoomAbove} reached {grid.Reached(reached, Layout.Rooms[s.RoomAbove].Center)}");
                    foreach (var r in Layout.Rooms)
                        if (!grid.Reached(reached, r)) WalkReport.LastNotes.Add($"lost #{r.Id} {r.Type} f{r.Floor} {r.Center}");
                    // loot nobody can reach (in a niche walled off by furniture) is not left there
                    for (int i = Layout.ItemSpots.Count - 1; i >= 0; i--)
                    {
                        var p = Layout.ItemSpots[i];
                        var floor = new Vector3(p.x, LevelLayout.FloorY(LevelLayout.FloorOf(p.y)), p.z);
                        bool hidden = Layout.HiddenRoom >= 0 && Layout.Plan.RoomAt(floor + Vector3.up * 0.3f)?.Id == Layout.HiddenRoom;
                        if (!hidden && !grid.Reached(reached, floor)) { Layout.ItemSpots.RemoveAt(i); ItemGroup.RemoveAt(i); WalkReport.LastDroppedItems++; }
                    }
                    return;
                }
                WalkReport.LastRemoved += cut.Count;
                RemoveGroups(cut);
            }
        }

        /// <summary>
        /// After <see cref="EnsureWalkable"/>: a kitchen whose run (with its fridge) had to go, because it stood in the way
        /// between doors, gets a fridge of its own back — against any wall, with a walkway in front of it. True if one was
        /// put back (then check the walking again).
        /// </summary>
        public bool RestoreFridges()
        {
            bool any = false;
            foreach (var room in Layout.Rooms)
            {
                if (room.Type != RoomType.Kitchen) continue;
                bool has = false;
                foreach (var p in Layout.Props) has |= p.Kind == PropKind.Fridge && Plan.RoomAt(p.Position + Vector3.up * 0.3f) == room;
                if (has) continue;
                HasFridge = false;
                int before = Layout.Props.Count;
                CornerFill.AgainstAnyWall(room, PropKind.Fridge, walkway: true);
                any |= Layout.Props.Count > before;
            }
            return any;
        }

        void RemoveGroups(HashSet<int> groups)
        {
            for (int i = Layout.Props.Count - 1; i >= 0; i--)
                if (GroupOf[i] >= 0 && groups.Contains(GroupOf[i]))
                {
                    WalkReport.LastCut.Add((Layout.Props[i].Kind, Layout.Props[i].Position));
                    // a storage rack taken out takes its places for loot with it
                    if (Layout.Props[i].Kind == PropKind.StorageRack)
                    {
                        var at = Layout.Props[i].Position;
                        Layout.StorageDrops.RemoveAll(d => d.Shelf && Mathf.Abs(d.Spot.y - at.y) < 2f && new Vector2(d.Spot.x - at.x, d.Spot.z - at.z).magnitude < 1.3f);
                    }
                    Layout.Props.RemoveAt(i);
                    GroupOf.RemoveAt(i);
                }
            for (int i = Layout.ItemSpots.Count - 1; i >= 0; i--)
                if (groups.Contains(ItemGroup[i])) { Layout.ItemSpots.RemoveAt(i); ItemGroup.RemoveAt(i); }
            for (int f = 0; f < Taken.Length; f++) { Taken[f].Clear(); Solid[f].Clear(); }
            foreach (var p in Layout.Props)
            {
                if (p.Kind is not (PropKind.Partition or PropKind.DeskLamp or PropKind.CoffeeMachine))
                    Taken[LevelLayout.FloorOf(p.Position.y)].Add(PropFootprints.FootAt(p.Kind, p.Position, p.RotationY));
                if (PropFootprints.InTheWay(p.Kind)) Solid[LevelLayout.FloorOf(p.Position.y)].Add(PropFootprints.FootAt(p.Kind, p.Position, p.RotationY));
            }
            Openings.RenoteOpening();
        }
    }
}
