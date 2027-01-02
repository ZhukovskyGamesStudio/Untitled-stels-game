using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.OpeningPlanner;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// The doorways of one floor (<see cref="OpeningPlanner.Openings"/>): every room joined to the floor's start (the lobby,
    /// or the stair hall arriving from below) by a spanning tree, corridors first; on a plan of islands a second door into
    /// a room the corridor passes on two sides; then the loops, vents and slots of the floor's budget.
    /// </summary>
    internal sealed class FloorDoorways
    {
        readonly PlanContext m_C;
        readonly HousePlan m_Plan;
        readonly BuildingSettings m_B;
        readonly int m_Floor;
        readonly List<(int floor, Rect area)> m_StairZones;
        readonly System.Random m_Rng;
        /// <summary>The interior walls between each pair of rooms on the floor.</summary>
        readonly Dictionary<(int, int), List<int>> m_Pairs = new();
        readonly List<int> m_Rooms = new();
        /// <summary>The groups of rooms already joined (union-find: Kruskal's spanning tree).</summary>
        readonly Dictionary<int, int> m_GroupOf = new();
        /// <summary>The pairs a doorway or a passage joins.</summary>
        readonly HashSet<(int, int)> m_Done = new();
        /// <summary>The pairs in the order they are tried: circulation first, one-door rooms last.</summary>
        readonly List<((int, int) key, float weight)> m_Order = new();

        internal FloorDoorways(PlanContext c, PlanGenerator.Output o, int floor, List<(int floor, Rect area)> stairZones)
        {
            m_C = c;
            m_Plan = c.Plan;
            m_B = c.B;
            m_Floor = floor;
            m_StairZones = stairZones;
            m_Rng = c.Rng(0xD00, ApartmentOpenings.OpeningsFloor(c, floor));
            for (int i = 0; i < m_Plan.Walls.Count; i++)
            {
                var w = m_Plan.Walls[i];
                if (w.Floor != floor || w.RoomA < 0 || w.RoomB < 0 || w.Railing || w.Shaped) continue;
                var key = w.RoomA < w.RoomB ? (w.RoomA, w.RoomB) : (w.RoomB, w.RoomA);
                if (!m_Pairs.TryGetValue(key, out var list)) m_Pairs[key] = list = new List<int>();
                list.Add(i);
            }
            foreach (var r in m_Plan.Rooms) if (r.Floor == floor) m_Rooms.Add(r.Id);
        }

        /// <summary>All of the floor's doorways: joined, the second doors, the loops.</summary>
        internal void Plan()
        {
            if (m_Rooms.Count == 0) return;
            Connect();
            if (m_C.Spine != null) JoinCirculation();
            SecondDoors();
            Loops();
        }

        /// <summary>The openings <see cref="Passages"/> gave each room so far, and the size under which one is all its walls take, m² (three in a bigger one).</summary>
        readonly Dictionary<int, int> m_Ways = new();
        const float SmallRoom = 28f;

        /// <summary>
        /// The ways between a program-first hospital's rooms (<see cref="BuildingLevel"/>, whose rooms already have their doorway
        /// onto the corridor): a second door for a room with the corridor on two sides of it (a loop's core: through it from
        /// one corridor to the other), then the loops, vents and slots of the floor's budget between neighbours, so a run of
        /// rooms is a way round the corridor.
        /// </summary>
        internal void Passages()
        {
            foreach (var kv in m_Pairs)
                foreach (int wi in kv.Value)
                    if (m_Plan.OpeningsOf(wi).Exists(o => o.Kind is EdgeType.Door or EdgeType.Open)) m_Done.Add(kv.Key);
            foreach (var key in m_Pairs.Keys) m_Order.Add((key, 0f));
            m_Order.Sort((p, q) => p.key.CompareTo(q.key));
            SecondDoors();
            Loops();
        }

        /// <summary>
        /// A room of a program-first hospital other rooms may not open into: named by the brief (the vault, the locked store, the
        /// hidden room…: one way in each), or shut by its work (a theatre, a scanner, the morgue, the pharmacy, the archive, a plant room); a bedroom, an intensive
        /// care room, a nurse station and the utility rooms take a crawl way but no second door. And one with as many ways as
        /// its walls take (its furniture stands along them).
        /// </summary>
        bool Shut(int room, EdgeType kind)
        {
            var r = m_Plan.Rooms[room];
            if (m_Ways.TryGetValue(room, out int ways) && ways >= (r.Area < SmallRoom ? 1 : 3)) return true;
            if (r.Claim is not (BriefClaim.None or BriefClaim.Landmark)) return true;
            if (r.Type is RoomType.Storage) return false; // (a department's own; the locked one is named)
            if (!OneDoor(r.Type)) return false;
            return kind is EdgeType.Door or EdgeType.Breach
                || r.Type is not (RoomType.Ward or RoomType.IntensiveCare or RoomType.NurseStation or RoomType.CleanUtility or RoomType.DirtyUtility);
        }

        /// <summary>
        /// A building of blocks: a whole wall left open only between rooms that are open by nature (a scanner or a theatre
        /// stood open to the staff lounge); the rest get doors.
        /// </summary>
        static bool OpenFits(HousePlan plan, (int, int) key)
        {
            static bool Open(RoomType t) => t is RoomType.Corridor or RoomType.Hall or RoomType.Lobby or RoomType.Lounge or RoomType.OpenSpace
                or RoomType.Kitchen or RoomType.NurseStation;
            return Open(plan.Rooms[key.Item1].Type) && Open(plan.Rooms[key.Item2].Type);
        }

        /// <summary>A landmark's open front may be this long, metres (any other open passage: 12).</summary>
        const float LandmarkFront = 24f;

        /// <summary>A landmark and a corridor: the wall between them stands open.</summary>
        static bool OnLandmark(HousePlan plan, (int, int) key)
        {
            var a = plan.Rooms[key.Item1];
            var b = plan.Rooms[key.Item2];
            return a.Landmark != Landmark.None && b.Type == RoomType.Corridor || b.Landmark != Landmark.None && a.Type == RoomType.Corridor;
        }

        int Find(int r) { while (m_GroupOf[r] != r) r = m_GroupOf[r] = m_GroupOf[m_GroupOf[r]]; return r; }

        void Join((int, int) key)
        {
            m_Done.Add(key);
            m_GroupOf[Find(key.Item1)] = Find(key.Item2);
        }

        bool TryOpen((int, int) key, EdgeType kind, float tight = -1f, float longest = 12f)
        {
            var plan = m_Plan;
            var walls = new List<int>(m_Pairs[key]);
            walls.Sort((p, q) => plan.Walls[q].Length.CompareTo(plan.Walls[p].Length));
            bool narrow = kind == EdgeType.Door && ApartmentOpenings.NarrowDoor(plan, key);
            float width = narrow ? LevelMetrics.NarrowDoorWidth : LevelMetrics.OpeningWidth(kind);
            // a flat's doors (its own, its bathroom's narrow one, its entry) may stand nearer a corner, as in a real flat
            float margin = tight > 0f ? tight : ApartmentOpenings.FlatOf(plan, key.Item1) >= 0 || ApartmentOpenings.FlatOf(plan, key.Item2) >= 0 ? 0.6f : DoorMargin;
            foreach (int wi in walls)
            {
                var w = plan.Walls[wi];
                if (kind == EdgeType.Open)
                {
                    if (w.Length > longest || w.Length < 1.8f || StairHoles.NearStair(m_StairZones, m_Floor, w, 0f, w.Length) || plan.OpeningsOf(wi).Count > 0) continue;
                    plan.Openings.Add(new PlanOpening { Wall = wi, Kind = EdgeType.Open, At = w.Length / 2f, Width = w.Length });
                    return true;
                }
                // a few candidate spots, the middle first
                for (int k = 0; k < 7; k++)
                {
                    float t = k == 0 ? 0.5f : (float)m_Rng.NextDouble();
                    float at = Mathf.Lerp(width / 2f + margin, w.Length - width / 2f - margin, t);
                    at = Mathf.Round(at * 2f) / 2f;
                    if (!plan.FreeOn(wi, at, width, margin)) continue;
                    if (StairHoles.NearStair(m_StairZones, m_Floor, w, at - width / 2f - 0.3f, at + width / 2f + 0.3f)) continue;
                    plan.Openings.Add(new PlanOpening { Wall = wi, Kind = kind, At = at, Width = width });
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Connect the floor: every pair of rooms that can share a doorway, in random order (corridors first), joins two
        /// groups of rooms if they are still apart (Kruskal: no loops yet, every room in reach that can be); then the passes
        /// for what is still apart.
        /// </summary>
        void Connect()
        {
            var plan = m_Plan;
            foreach (int r in m_Rooms) m_GroupOf[r] = r;
            foreach (var kv in m_Pairs)
            {
                var (a, bb) = kv.Key;
                // circulation first (a room that touches a corridor, a hall or the lobby opens onto it, like an office
                // off a corridor), rooms through rooms only where there is no other way; the storage room last: everything
                // else joins without it, then it gets its one door (a dead end)
                bool circulation = IsCirculation(plan, a) || IsCirculation(plan, bb);
                // (the shop's paint booth too: sealed, its one door onto the workshop when it can)
                float w = IsStorage(plan, kv.Key) ? (OwnDoor(plan, kv.Key) || m_C.Final != null && circulation ? -0.5f : -1f) : (circulation ? 10f : 0f) + (float)m_Rng.NextDouble();
                if (Touches(plan, kv.Key, RoomType.FlatHall)) w += 5f; // a flat's rooms open off its hallway, not through each other
                if (BlockRoomTypes.SameCluster(plan, kv.Key)) w += 5f; // a cluster's rooms off its hall
                // a hospital's corridors, lobby and stairwells join one another before any room joins them: else a corridor
                // reached first through a clinic never got its own way from the lobby — the main corridor off the entrance
                // only through an examination room (Docs/HospitalWayfinding.md, C)
                if (m_C.Spine != null && IsCirculation(plan, a) && IsCirculation(plan, bb)) w += 10f;
                m_Order.Add((kv.Key, w));
            }
            m_Order.Sort((p, q) => q.weight.CompareTo(p.weight));
            var storageDoor = new HashSet<int>();
            foreach (var (key, _) in m_Order)
            {
                if (Find(key.Item1) == Find(key.Item2)) continue;
                if (!ApartmentOpenings.FlatAllows(plan, key, EdgeType.Door)) continue; // the apartment block: flats apart, one door each onto the landing
                if (!BlockRoomTypes.ClusterAllows(plan, key)) continue; // a cluster: one way in, through its hall
                if (IsStorage(plan, key))
                {
                    int s = OneDoor(plan.Rooms[key.Item1].Type) ? key.Item1 : key.Item2;
                    if (storageDoor.Contains(s) || (OneDoor(plan.Rooms[key.Item1].Type) && OneDoor(plan.Rooms[key.Item2].Type))) continue;
                    if (plan.Rooms[s].Cluster >= 0 && !IsCirculation(plan, s == key.Item1 ? key.Item2 : key.Item1)) continue; // (its hall, not a room of its cluster)
                    // the nurse station is open to its corridor (the whole wall), every other one-door room has a door
                    var way = Touches(plan, key, RoomType.NurseStation) && Touches(plan, key, RoomType.Corridor) ? EdgeType.Open : EdgeType.Door;
                    // (a station waits for its corridor: its one way in is the open wall its counter faces; the passes
                    // after this one still give it a door if no corridor touches it)
                    if (plan.Rooms[s].Type == RoomType.NurseStation && way != EdgeType.Open) continue;
                    if (TryOpen(key, way) || (way == EdgeType.Open && TryOpen(key, EdgeType.Door))) { storageDoor.Add(s); Join(key); }
                    continue;
                }
                bool open = m_Rng.NextDouble() < m_B.OpenPassageChance && !IsHall(plan, key) && ApartmentOpenings.FlatAllows(plan, key, EdgeType.Open) && (m_C.Blocks == null || OpenFits(plan, key));
                open |= OnLandmark(plan, key); // a hospital floor's landmark: open to its corridor, the whole wall (Docs/HospitalWayfinding.md, D)
                if ((open && TryOpen(key, EdgeType.Open, -1f, OnLandmark(plan, key) ? LandmarkFront : 12f)) || TryOpen(key, EdgeType.Door)) Join(key);
            }
            // still apart: a door where a cluster would not have one (a room of it its hall does not reach)
            foreach (var (key, _) in m_Order)
            {
                if (Find(key.Item1) == Find(key.Item2) || IsStorage(plan, key) || !ApartmentOpenings.FlatAllows(plan, key, EdgeType.Door) || BlockRoomTypes.ClusterAllows(plan, key)) continue;
                if (TryOpen(key, EdgeType.Door)) Join(key);
            }
            // a building of blocks, the final house (a corner between two plant rooms): a room still apart rather gets a second
            // door (a one-door room's) than stays shut in
            if (m_C.Blocks != null || m_C.Final != null)
                foreach (var (key, _) in m_Order)
                {
                    if (Find(key.Item1) == Find(key.Item2) || !ApartmentOpenings.FlatAllows(plan, key, EdgeType.Door)) continue;
                    if (TryOpen(key, EdgeType.Door)) Join(key);
                }
            // …and failing that a door nearer the corner than a door should stand: 2 m of wall is all some rooms share with
            // a corridor (the whole plan was thrown away for one such room)
            if (m_C.Blocks != null && m_C.Blocks.Scheme != BlockScheme.Streets)
                foreach (var (key, _) in m_Order)
                {
                    if (Find(key.Item1) == Find(key.Item2) || !ApartmentOpenings.FlatAllows(plan, key, EdgeType.Door)) continue;
                    if (TryOpen(key, EdgeType.Door, 0.45f)) Join(key);
                }
            // groups still apart (only short walls between them): an open passage on any walkable wall between them
            foreach (var (key, _) in m_Order)
            {
                if (Find(key.Item1) == Find(key.Item2) || IsStorage(plan, key) || !ApartmentOpenings.FlatAllows(plan, key, EdgeType.Open) || (m_C.Blocks != null && !OpenFits(plan, key))) continue;
                foreach (int wi in m_Pairs[key])
                {
                    var w = plan.Walls[wi];
                    if (w.Length < 1.8f || plan.OpeningsOf(wi).Count > 0 || StairHoles.NearStair(m_StairZones, m_Floor, w, 0f, w.Length)) continue;
                    plan.Openings.Add(new PlanOpening { Wall = wi, Kind = EdgeType.Open, At = w.Length / 2f, Width = w.Length });
                    Join(key);
                    break;
                }
            }
        }

        /// <summary>
        /// A hospital: its corridors, its lobby and its stairwells one network wherever they meet — a wall between two of them
        /// gets a doorway even when a room already joins them (from the entrance along the corridors, never through a
        /// clinic; Docs/HospitalWayfinding.md, C).
        /// </summary>
        void JoinCirculation()
        {
            var plan = m_Plan;
            var group = new Dictionary<int, int>();
            int Find(int r) { while (group[r] != r) r = group[r] = group[group[r]]; return r; }
            foreach (int r in m_Rooms) if (IsCirculation(plan, r)) group[r] = r;
            foreach (var (a, b) in m_Done)
                if (group.ContainsKey(a) && group.ContainsKey(b)) group[Find(a)] = Find(b);
            foreach (var (key, _) in m_Order)
            {
                // a landmark open to every corridor along it, whatever joined it first
                if (OnLandmark(plan, key) && !m_Done.Contains(key) && TryOpen(key, EdgeType.Open, -1f, LandmarkFront)) m_Done.Add(key);
                var (a, b) = key;
                if (!group.ContainsKey(a) || !group.ContainsKey(b) || Find(a) == Find(b)) continue;
                if (!BlockRoomTypes.ClusterAllows(plan, key)) continue; // a suite's own hall opens only into its suite
                if (TryOpen(key, EdgeType.Door) || TryOpen(key, EdgeType.Door, 0.45f) || TryOpen(key, EdgeType.Open))
                {
                    m_Done.Add(key);
                    group[Find(a)] = Find(b);
                }
            }
        }

        /// <summary>
        /// A plan of islands (a ring's core, halls between aisles, a court's suites): a room with the corridor on two sides
        /// of it gets a door on each — the same corridor, the other way round (a second way out of the room).
        /// </summary>
        void SecondDoors()
        {
            var plan = m_Plan;
            var blocks = m_C.Blocks;
            if (!m_Plan.FromBrief && m_C.Final == null && (blocks == null || blocks.Scheme < BlockScheme.Racetrack || blocks.Scheme == BlockScheme.Sheds)) return;
            var second = m_C.Rng(0xD02, ApartmentOpenings.OpeningsFloor(m_C, m_Floor));
            foreach (var (key, _) in m_Order)
            {
                if (!m_Done.Contains(key) || m_Pairs[key].Count < 2) continue;
                var ra = plan.Rooms[key.Item1];
                var rb = plan.Rooms[key.Item2];
                if ((ra.Type == RoomType.Corridor) == (rb.Type == RoomType.Corridor) || ra.Cluster >= 0 || rb.Cluster >= 0) continue;
                var room = ra.Type == RoomType.Corridor ? rb : ra;
                if (m_Plan.FromBrief ? Shut(room.Id, EdgeType.Door) : OneDoor(room.Type)) continue;
                if (room.Type is RoomType.Restroom or RoomType.ControlRoom or RoomType.Hall or RoomType.Lobby) continue;
                if (second.NextDouble() > SecondDoorChance && room.Role != FinalRole.Hub) continue;
                Vector2? door = null;
                foreach (int wi in m_Pairs[key])
                    foreach (var op in plan.OpeningsOf(wi)) door ??= plan.Walls[wi].At(op.At);
                if (door == null) continue;
                // the wall of the two farthest from its door (6 m and more: another side of the room)
                int far = -1;
                float best = 6f, width = LevelMetrics.OpeningWidth(EdgeType.Door);
                foreach (int wi in m_Pairs[key])
                {
                    var w = plan.Walls[wi];
                    if (plan.OpeningsOf(wi).Count > 0 || w.Length < width + 2f * DoorMargin) continue;
                    float d = (w.At(w.Length / 2f) - door.Value).magnitude;
                    if (d > best) { best = d; far = wi; }
                }
                if (far < 0) continue;
                var fw = plan.Walls[far];
                float at = Mathf.Round(fw.Length) / 2f;
                if (!plan.FreeOn(far, at, width, DoorMargin) || StairHoles.NearStair(m_StairZones, m_Floor, fw, at - width / 2f - 0.3f, at + width / 2f + 0.3f)) continue;
                plan.Openings.Add(new PlanOpening { Wall = far, Kind = EdgeType.Door, At = at, Width = width });
            }
        }

        /// <summary>
        /// Loops, vents, slots: a budget a floor, each where it makes the longest way round (the walk between the two rooms
        /// before it, a little shuffled) — planned loops instead of a door in every other wall.
        /// </summary>
        void Loops()
        {
            var slots = m_C.Rng(0x5A0E, ApartmentOpenings.OpeningsFloor(m_C, m_Floor));
            int floorRooms = 0;
            foreach (int r in m_Rooms) if (!IsCirculation(m_Plan, r)) floorRooms++;
            var links = new Dictionary<int, List<int>>();
            foreach (var key in m_Done) { Link(links, key.Item1, key.Item2); }
            Place(EdgeType.Door, m_B.LoopsPerRoom, m_Rng, floorRooms, links);
            Place(EdgeType.Vent, m_B.VentsPerRoom, m_Rng, floorRooms, links);
            Place(EdgeType.Squeeze, m_B.SqueezesPerRoom, slots, floorRooms, links);
        }

        void Place(EdgeType only, float perRoom, System.Random pick, int floorRooms, Dictionary<int, List<int>> links)
        {
            var plan = m_Plan;
            int want = Mathf.RoundToInt(floorRooms * perRoom + (float)pick.NextDouble() * 0.5f);
            for (int n = 0; n < want; n++)
            {
                // a loop: a door, or a ruin — a breach, a hole, a window without glass (LoopKinds)
                var kind = only == EdgeType.Door ? LoopKind(m_B, pick) : only;
                (int, int) best = default;
                float bestScore = 0f;
                foreach (var key in m_Pairs.Keys)
                {
                    if (plan.FromBrief ? Shut(key.Item1, kind) || Shut(key.Item2, kind) : IsStorage(plan, key)) continue;
                    if (links.TryGetValue(key.Item1, out var l1) && l1.Contains(key.Item2)) continue;
                    if (!ApartmentOpenings.FlatAllows(plan, key, kind)) continue;
                    if (ApartmentOpenings.FlatOf(plan, key.Item1) >= 0 && ApartmentOpenings.FlatOf(plan, key.Item1) == ApartmentOpenings.FlatOf(plan, key.Item2)) continue; // a flat's rooms keep their walls for furniture: no loops inside
                    if (kind != EdgeType.Vent && kind != EdgeType.Squeeze && IsCirculation(plan, key.Item1) && IsCirculation(plan, key.Item2)) continue;
                    // the security control room: one way in, its walls for the robot terminals
                    if (kind is EdgeType.Vent or EdgeType.Squeeze or EdgeType.Hole or EdgeType.InnerWindow
                        && (plan.Rooms[key.Item1].Type == RoomType.ControlRoom || plan.Rooms[key.Item2].Type == RoomType.ControlRoom)) continue;
                    int d = Walk(links, key.Item1, key.Item2);
                    // (a program-first hospital's corridor is one room a floor: two rooms off it are never more than two apart)
                    if (d < (kind is EdgeType.Door or EdgeType.Breach && !plan.FromBrief ? 3 : 2)) continue; // a walked loop round one wall is no loop; a crawl may short-cut one
                    float score = d + (float)pick.NextDouble() * 3f;
                    // a crawl way into a room with one way in: the second approach a room to sneak into needs
                    // (walked loops keep to the long ones: a door next to a door is no loop)
                    if (kind is EdgeType.Vent or EdgeType.Squeeze or EdgeType.Hole or EdgeType.InnerWindow)
                    {
                        if (DeadEnd(plan, links, key.Item1)) score += m_B.DeadEndSneakBonus;
                        if (DeadEnd(plan, links, key.Item2)) score += m_B.DeadEndSneakBonus;
                    }
                    if (score > bestScore) { bestScore = score; best = key; }
                }
                if (bestScore <= 0f) break;
                if (TryOpen(best, kind) && plan.FromBrief)
                    foreach (int r in new[] { best.Item1, best.Item2 }) m_Ways[r] = (m_Ways.TryGetValue(r, out int had) ? had : 0) + 1;
                // (no room for it there: never tried again either way)
                Link(links, best.Item1, best.Item2);
            }
        }

        static bool DeadEnd(HousePlan p, Dictionary<int, List<int>> ways, int room) =>
            !IsCirculation(p, room) && (!ways.TryGetValue(room, out var set) || set.Count <= 1);
    }
}
