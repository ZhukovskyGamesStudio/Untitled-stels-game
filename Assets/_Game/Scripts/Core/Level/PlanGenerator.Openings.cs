using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    // PlanGenerator: the doorways and openings between rooms (one way into every room, then loops, by the house's door rules),
    // which rooms are unreached, the stair holes, and each room's depth from the lobby.
    public static partial class PlanGenerator
    {
        /// <summary>Rooms no doorway, open passage or staircase leads to from the lobby.</summary>
        static List<int> Unreached(HousePlan plan, Output o)
        {
            var adj = new Dictionary<int, List<int>>();
            void Link(int a, int b)
            {
                if (a < 0 || b < 0) return;
                if (!adj.TryGetValue(a, out var la)) adj[a] = la = new List<int>();
                if (!adj.TryGetValue(b, out var lb)) adj[b] = lb = new List<int>();
                la.Add(b);
                lb.Add(a);
            }
            foreach (var op in plan.Openings)
                if (op.Kind is EdgeType.Door or EdgeType.Open or EdgeType.Breach) Link(plan.Walls[op.Wall].RoomA, plan.Walls[op.Wall].RoomB);
            foreach (var s in o.Stairs) Link(s.Room, s.RoomAbove);
            var seen = new HashSet<int> { o.Lobby };
            var q = new Queue<int>();
            q.Enqueue(o.Lobby);
            while (q.Count > 0)
            {
                int r = q.Dequeue();
                if (!adj.TryGetValue(r, out var list)) continue;
                foreach (int n in list) if (seen.Add(n)) q.Enqueue(n);
            }
            var lost = new List<int>();
            foreach (var r in plan.Rooms) if (!seen.Contains(r.Id)) lost.Add(r.Id);
            return lost;
        }

        /// <summary>
        /// Doorways: per floor a random spanning tree over the rooms (from the lobby or the stair hall arriving from
        /// below) — corridors first — so every room is reachable; extra doors make loops; some passages are open; vents
        /// and slots in some walls still closed. Exterior doors on the ground floor. Doorways keep clear of stairs.
        /// </summary>
        static void Openings(Ctx c, Output o)
        {
            var plan = c.Plan;
            var b = c.B;
            var stairZones = new List<(int floor, Rect area)>();
            foreach (var s in o.Stairs)
            {
                var area = StairArea(s, 0.35f); // a doorway beside the stair is fine, not one onto its flights
                stairZones.Add((s.Floor, area));
                stairZones.Add((s.Floor + 1, area));
            }
            // the apartment block's stairs stand one above the other: every floor keeps clear of them alike, so the typical
            // floors (the top one, without a flight up, too) draw the same doors
            if (c.Apartments != null && o.Stairs.Count > 0)
                for (int f = 0; f < plan.Floors; f++) stairZones.Add((f, StairArea(o.Stairs[0], 0.35f)));

            for (int f = 0; f < plan.Floors; f++)
            {
                var rng = c.Rng(0xD00, OpeningsFloor(c, f));
                // interior walls per pair of rooms
                var pairs = new Dictionary<(int, int), List<int>>();
                for (int i = 0; i < plan.Walls.Count; i++)
                {
                    var w = plan.Walls[i];
                    if (w.Floor != f || w.RoomA < 0 || w.RoomB < 0 || w.Railing || w.Shaped) continue;
                    var key = w.RoomA < w.RoomB ? (w.RoomA, w.RoomB) : (w.RoomB, w.RoomA);
                    if (!pairs.TryGetValue(key, out var list)) pairs[key] = list = new List<int>();
                    list.Add(i);
                }
                var rooms = new List<int>();
                foreach (var r in plan.Rooms) if (r.Floor == f) rooms.Add(r.Id);
                if (rooms.Count == 0) continue;
                int start = f == 0 ? o.Lobby : StairRoomAbove(o, f) ?? rooms[0];
                var reached = new HashSet<int> { start };
                var done = new HashSet<(int, int)>();

                // a building of blocks: a whole wall left open only between rooms that are open by nature (a scanner
                // or a theatre stood open to the staff lounge); the rest get doors
                static bool OpenFits(HousePlan plan, (int, int) key)
                {
                    static bool Open(RoomType t) => t is RoomType.Corridor or RoomType.Hall or RoomType.Lobby or RoomType.Lounge or RoomType.OpenSpace
                        or RoomType.Kitchen or RoomType.NurseStation;
                    return Open(plan.Rooms[key.Item1].Type) && Open(plan.Rooms[key.Item2].Type);
                }

                bool TryOpen((int, int) key, EdgeType kind, float tight = -1f)
                {
                    var walls = new List<int>(pairs[key]);
                    walls.Sort((p, q) => plan.Walls[q].Length.CompareTo(plan.Walls[p].Length));
                    bool narrow = kind == EdgeType.Door && NarrowDoor(plan, key);
                    float width = narrow ? LevelMetrics.NarrowDoorWidth : LevelMetrics.OpeningWidth(kind);
                    // a flat's doors (its own, its bathroom's narrow one, its entry) may stand nearer a corner, as in a real flat
                    float margin = tight > 0f ? tight : FlatOf(plan, key.Item1) >= 0 || FlatOf(plan, key.Item2) >= 0 ? 0.6f : DoorMargin;
                    foreach (int wi in walls)
                    {
                        var w = plan.Walls[wi];
                        if (kind == EdgeType.Open)
                        {
                            if (w.Length > 12f || w.Length < 1.8f || NearStair(stairZones, f, w, 0f, w.Length) || plan.OpeningsOf(wi).Count > 0) continue;
                            plan.Openings.Add(new PlanOpening { Wall = wi, Kind = EdgeType.Open, At = w.Length / 2f, Width = w.Length });
                            return true;
                        }
                        // a few candidate spots, the middle first
                        for (int k = 0; k < 7; k++)
                        {
                            float t = k == 0 ? 0.5f : (float)rng.NextDouble();
                            float at = Mathf.Lerp(width / 2f + margin, w.Length - width / 2f - margin, t);
                            at = Mathf.Round(at * 2f) / 2f;
                            if (!plan.FreeOn(wi, at, width, margin)) continue;
                            if (NearStair(stairZones, f, w, at - width / 2f - 0.3f, at + width / 2f + 0.3f)) continue;
                            plan.Openings.Add(new PlanOpening { Wall = wi, Kind = kind, At = at, Width = width });
                            return true;
                        }
                    }
                    return false;
                }

                // Connect the floor: every pair of rooms that can share a doorway, in random order (corridors first), joins
                // two groups of rooms if they are still apart (Kruskal: no loops yet, every room in reach that can be).
                var groupOf = new Dictionary<int, int>();
                foreach (int r in rooms) groupOf[r] = r;
                int Find(int r) { while (groupOf[r] != r) r = groupOf[r] = groupOf[groupOf[r]]; return r; }
                var order = new List<((int, int) key, float weight)>();
                foreach (var kv in pairs)
                {
                    var (a, bb) = kv.Key;
                    // circulation first (a room that touches a corridor, a hall or the lobby opens onto it, like an office
                    // off a corridor), rooms through rooms only where there is no other way; the storage room last: everything
                    // else joins without it, then it gets its one door (a dead end)
                    bool circulation = IsCirculation(plan, a) || IsCirculation(plan, bb);
                    // (the shop's paint booth too: sealed, its one door onto the workshop when it can)
                    float w = IsStorage(plan, kv.Key) ? (OwnDoor(plan, kv.Key) ? -0.5f : -1f) : (circulation ? 10f : 0f) + (float)rng.NextDouble();
                    if (Touches(plan, kv.Key, RoomType.FlatHall)) w += 5f; // a flat's rooms open off its hallway, not through each other
                    if (SameCluster(plan, kv.Key)) w += 5f; // a cluster's rooms off its hall
                    order.Add((kv.Key, w));
                }
                order.Sort((p, q) => q.weight.CompareTo(p.weight));
                var storageDoor = new HashSet<int>();
                foreach (var (key, _) in order)
                {
                    if (Find(key.Item1) == Find(key.Item2)) continue;
                    if (!FlatAllows(plan, key, EdgeType.Door)) continue; // the apartment block: flats apart, one door each onto the landing
                    if (!ClusterAllows(plan, key)) continue; // a cluster: one way in, through its hall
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
                        if (TryOpen(key, way) || (way == EdgeType.Open && TryOpen(key, EdgeType.Door))) { storageDoor.Add(s); done.Add(key); groupOf[Find(key.Item1)] = Find(key.Item2); }
                        continue;
                    }
                    bool open = rng.NextDouble() < b.OpenPassageChance && !IsHall(plan, key) && FlatAllows(plan, key, EdgeType.Open) && (c.Blocks == null || OpenFits(plan, key));
                    if ((open && TryOpen(key, EdgeType.Open)) || TryOpen(key, EdgeType.Door))
                    {
                        done.Add(key);
                        groupOf[Find(key.Item1)] = Find(key.Item2);
                    }
                }
                // still apart: a door where a cluster would not have one (a room of it its hall does not reach)
                foreach (var (key, _) in order)
                {
                    if (Find(key.Item1) == Find(key.Item2) || IsStorage(plan, key) || !FlatAllows(plan, key, EdgeType.Door) || ClusterAllows(plan, key)) continue;
                    if (TryOpen(key, EdgeType.Door)) { done.Add(key); groupOf[Find(key.Item1)] = Find(key.Item2); }
                }
                // a building of blocks: a room still apart rather gets a second door (a one-door room's) than stays shut in
                if (c.Blocks != null)
                    foreach (var (key, _) in order)
                    {
                        if (Find(key.Item1) == Find(key.Item2) || !FlatAllows(plan, key, EdgeType.Door)) continue;
                        if (TryOpen(key, EdgeType.Door)) { done.Add(key); groupOf[Find(key.Item1)] = Find(key.Item2); }
                    }
                // …and failing that a door nearer the corner than a door should stand: 2 m of wall is all some rooms share with
                // a corridor (the whole plan was thrown away for one such room)
                if (c.Blocks != null && c.Blocks.Scheme != Scheme.Streets)
                    foreach (var (key, _) in order)
                    {
                        if (Find(key.Item1) == Find(key.Item2) || !FlatAllows(plan, key, EdgeType.Door)) continue;
                        if (TryOpen(key, EdgeType.Door, 0.45f)) { done.Add(key); groupOf[Find(key.Item1)] = Find(key.Item2); }
                    }
                // groups still apart (only short walls between them): an open passage on any walkable wall between them
                foreach (var (key, _) in order)
                {
                    if (Find(key.Item1) == Find(key.Item2) || IsStorage(plan, key) || !FlatAllows(plan, key, EdgeType.Open) || (c.Blocks != null && !OpenFits(plan, key))) continue;
                    foreach (int wi in pairs[key])
                    {
                        var w = plan.Walls[wi];
                        if (w.Length < 1.8f || plan.OpeningsOf(wi).Count > 0 || NearStair(stairZones, f, w, 0f, w.Length)) continue;
                        plan.Openings.Add(new PlanOpening { Wall = wi, Kind = EdgeType.Open, At = w.Length / 2f, Width = w.Length });
                        done.Add(key);
                        groupOf[Find(key.Item1)] = Find(key.Item2);
                        break;
                    }
                }
                foreach (int r in rooms) if (Find(r) == Find(start)) reached.Add(r);

                // a plan of islands (a ring's core, halls between aisles, a court's suites): a room with the corridor on two
                // sides of it gets a door on each — the same corridor, the other way round (a second way out of the room)
                if (c.Blocks != null && c.Blocks.Scheme >= Scheme.Racetrack && c.Blocks.Scheme != Scheme.Sheds)
                {
                    var second = c.Rng(0xD02, OpeningsFloor(c, f));
                    foreach (var (key, _) in order)
                    {
                        if (!done.Contains(key) || pairs[key].Count < 2) continue;
                        var ra = plan.Rooms[key.Item1];
                        var rb = plan.Rooms[key.Item2];
                        if ((ra.Type == RoomType.Corridor) == (rb.Type == RoomType.Corridor) || ra.Cluster >= 0 || rb.Cluster >= 0) continue;
                        var room = ra.Type == RoomType.Corridor ? rb : ra;
                        if (OneDoor(room.Type) || room.Type is RoomType.Restroom or RoomType.ControlRoom or RoomType.Hall or RoomType.Lobby) continue;
                        if (second.NextDouble() > SecondDoorChance) continue;
                        Vector2? door = null;
                        foreach (int wi in pairs[key])
                            foreach (var op in plan.OpeningsOf(wi)) door ??= plan.Walls[wi].At(op.At);
                        if (door == null) continue;
                        // the wall of the two farthest from its door (6 m and more: another side of the room)
                        int far = -1;
                        float best = 6f, width = LevelMetrics.OpeningWidth(EdgeType.Door);
                        foreach (int wi in pairs[key])
                        {
                            var w = plan.Walls[wi];
                            if (plan.OpeningsOf(wi).Count > 0 || w.Length < width + 2f * DoorMargin) continue;
                            float d = (w.At(w.Length / 2f) - door.Value).magnitude;
                            if (d > best) { best = d; far = wi; }
                        }
                        if (far < 0) continue;
                        var fw = plan.Walls[far];
                        float at = Mathf.Round(fw.Length) / 2f;
                        if (!plan.FreeOn(far, at, width, DoorMargin) || NearStair(stairZones, f, fw, at - width / 2f - 0.3f, at + width / 2f + 0.3f)) continue;
                        plan.Openings.Add(new PlanOpening { Wall = far, Kind = EdgeType.Door, At = at, Width = width });
                    }
                }

                // loops, vents, slots: a budget a floor, each where it makes the longest way round (the walk between the
                // two rooms before it, a little shuffled) — planned loops instead of a door in every other wall
                var slots = c.Rng(0x5A0E, OpeningsFloor(c, f));
                int floorRooms = 0;
                foreach (int r in rooms) if (!IsCirculation(plan, r)) floorRooms++;
                var links = new Dictionary<int, List<int>>();
                foreach (var key in done) { Link(links, key.Item1, key.Item2); }
                void Place(EdgeType only, float perRoom, System.Random pick)
                {
                    int want = Mathf.RoundToInt(floorRooms * perRoom + (float)pick.NextDouble() * 0.5f);
                    for (int n = 0; n < want; n++)
                    {
                        // a loop: a door, or a ruin — a breach, a hole, a window without glass (LoopKinds)
                        var kind = only == EdgeType.Door ? LoopKind(b, pick) : only;
                        (int, int) best = default;
                        float bestScore = 0f;
                        foreach (var key in pairs.Keys)
                        {
                            if (IsStorage(plan, key) || links.TryGetValue(key.Item1, out var l1) && l1.Contains(key.Item2)) continue;
                            if (!FlatAllows(plan, key, kind)) continue;
                            if (FlatOf(plan, key.Item1) >= 0 && FlatOf(plan, key.Item1) == FlatOf(plan, key.Item2)) continue; // a flat's rooms keep their walls for furniture: no loops inside
                            if (kind != EdgeType.Vent && kind != EdgeType.Squeeze && IsCirculation(plan, key.Item1) && IsCirculation(plan, key.Item2)) continue;
                            // the security control room: one way in, its walls for the robot terminals
                            if (kind is EdgeType.Vent or EdgeType.Squeeze or EdgeType.Hole or EdgeType.InnerWindow
                                && (plan.Rooms[key.Item1].Type == RoomType.ControlRoom || plan.Rooms[key.Item2].Type == RoomType.ControlRoom)) continue;
                            int d = Walk(links, key.Item1, key.Item2);
                            if (d < (kind is EdgeType.Door or EdgeType.Breach ? 3 : 2)) continue; // a walked loop round one wall is no loop; a crawl may short-cut one
                            float score = d + (float)pick.NextDouble() * 3f;
                            // a crawl way into a room with one way in: the second approach a room to sneak into needs
                            // (walked loops keep to the long ones: a door next to a door is no loop)
                            if (kind is EdgeType.Vent or EdgeType.Squeeze or EdgeType.Hole or EdgeType.InnerWindow)
                            {
                                if (DeadEnd(plan, links, key.Item1)) score += b.DeadEndSneakBonus;
                                if (DeadEnd(plan, links, key.Item2)) score += b.DeadEndSneakBonus;
                            }
                            if (score > bestScore) { bestScore = score; best = key; }
                        }
                        if (bestScore <= 0f) break;
                        if (TryOpen(best, kind)) Link(links, best.Item1, best.Item2);
                        else Link(links, best.Item1, best.Item2); // no room for it there: never tried again
                    }
                }
                static bool DeadEnd(HousePlan p, Dictionary<int, List<int>> ways, int room) =>
                    !IsCirculation(p, room) && (!ways.TryGetValue(room, out var set) || set.Count <= 1);
                Place(EdgeType.Door, b.LoopsPerRoom, rng);
                Place(EdgeType.Vent, b.VentsPerRoom, rng);
                Place(EdgeType.Squeeze, b.SqueezesPerRoom, slots);
            }

            // The apartment block: its one entrance, from the lobby onto the street (no other way out); its lift's doorways.
            if (c.Apartments != null)
            {
                LiftDoorways(c);
                Balconies(c);
                for (int i = 0; i < plan.Walls.Count; i++)
                {
                    var w = plan.Walls[i];
                    if (w.Floor != 0 || !w.Exterior || w.Shaped || Mathf.Max(w.RoomA, w.RoomB) != o.Lobby || w.Length < DoorWidth + 2f * DoorMargin) continue;
                    float at = Mathf.Round(w.Length) / 2f;
                    if (!plan.FreeOn(i, at, DoorWidth, DoorMargin) || NearStair(stairZones, 0, w, at - 1.2f, at + 1.2f)) continue;
                    plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Door, At = at, Width = DoorWidth });
                    break;
                }
                return;
            }
            // Exterior doors: two ways out into the gas on the ground floor (not from the lobby).
            var ext = c.Rng(0xE87);
            int doors = 0;
            var candidates = new List<int>();
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (w.Floor != 0 || !w.Exterior || w.Shaped || w.Length < DoorWidth + 2f * DoorMargin) continue;
                int room = Mathf.Max(w.RoomA, w.RoomB);
                if (room < 0 || room == o.Lobby || OneDoor(plan.Rooms[room].Type) || plan.Rooms[room].Type is RoomType.Workshop or RoomType.Utility) continue; // (the hall's street wall is its bays' doors; the plant room is the drain's)
                candidates.Add(i);
            }
            // the storage room's loading door: the first way out goes from the room in front of the storage room (deliveries
            // come in there), if it has an outside wall that takes a door
            int store = -1;
            foreach (var r in plan.Rooms) if (r.Floor == 0 && r.Type == RoomType.Storage) { store = r.Id; break; }
            if (store >= 0)
            {
                var front = new HashSet<int>();
                foreach (var op in plan.Openings)
                {
                    var w = plan.Walls[op.Wall];
                    if (op.Kind == EdgeType.Door && (w.RoomA == store || w.RoomB == store)) front.Add(w.RoomA == store ? w.RoomB : w.RoomA);
                }
                foreach (int wi in candidates)
                {
                    var w = plan.Walls[wi];
                    if (!front.Contains(Mathf.Max(w.RoomA, w.RoomB))) continue;
                    float at = Mathf.Round(w.Length * 2f) / 4f;
                    if (!plan.FreeOn(wi, at, DoorWidth, DoorMargin) || NearStair(stairZones, 0, w, at - 1.2f, at + 1.2f)) continue;
                    plan.Openings.Add(new PlanOpening { Wall = wi, Kind = EdgeType.Door, At = at, Width = DoorWidth });
                    candidates.Remove(wi);
                    doors++;
                    break;
                }
            }
            while (doors < 2 && candidates.Count > 0)
            {
                int k = ext.Next(candidates.Count);
                int wi = candidates[k];
                candidates.RemoveAt(k);
                var w = plan.Walls[wi];
                float at = Mathf.Round(w.Length * 2f) / 4f;
                if (!plan.FreeOn(wi, at, DoorWidth, DoorMargin) || NearStair(stairZones, 0, w, at - 1.2f, at + 1.2f)) continue;
                plan.Openings.Add(new PlanOpening { Wall = wi, Kind = EdgeType.Door, At = at, Width = DoorWidth });
                doors++;
            }
        }

        /// <summary>What a loop is made of, by the weights (<see cref="BuildingSettings.LoopDoorWeight"/> and the rest).</summary>
        static EdgeType LoopKind(BuildingSettings b, System.Random rng)
        {
            float d = Mathf.Max(0f, b.LoopDoorWeight), br = Mathf.Max(0f, b.LoopBreachWeight), h = Mathf.Max(0f, b.LoopHoleWeight), w = Mathf.Max(0f, b.LoopWindowWeight);
            float roll = (float)rng.NextDouble() * Mathf.Max(0.0001f, d + br + h + w);
            if ((roll -= d) < 0f) return EdgeType.Door;
            if ((roll -= br) < 0f) return EdgeType.Breach;
            if ((roll -= h) < 0f) return EdgeType.Hole;
            return w > 0f ? EdgeType.InnerWindow : EdgeType.Door;
        }

        static bool IsCirculation(HousePlan plan, int room) => RoomTraits.Circulation(plan.Rooms[room].Type);

        static void Link(Dictionary<int, List<int>> links, int a, int b)
        {
            if (!links.TryGetValue(a, out var la)) links[a] = la = new List<int>();
            if (!links.TryGetValue(b, out var lb)) links[b] = lb = new List<int>();
            la.Add(b);
            lb.Add(a);
        }

        /// <summary>Steps from room a to room b over these links (breadth first); not joined: a long way (99).</summary>
        static int Walk(Dictionary<int, List<int>> links, int a, int b)
        {
            var dist = new Dictionary<int, int> { [a] = 0 };
            var q = new Queue<int>();
            q.Enqueue(a);
            while (q.Count > 0)
            {
                int r = q.Dequeue();
                if (r == b) return dist[r];
                if (!links.TryGetValue(r, out var next)) continue;
                foreach (int n in next)
                    if (!dist.ContainsKey(n)) { dist[n] = dist[r] + 1; q.Enqueue(n); }
            }
            return 99;
        }

        static bool IsStorage(HousePlan plan, (int, int) key) => OneDoor(plan.Rooms[key.Item1].Type) || OneDoor(plan.Rooms[key.Item2].Type);

        static bool OneDoor(RoomType t) => RoomTraits.OneDoor(t);

        /// <summary>The door a one-door room should have: the paint booth's into the workshop, the plant room's into the lobby.</summary>
        static bool OwnDoor(HousePlan plan, (int, int) key) =>
            (Touches(plan, key, RoomType.PaintBooth) && Touches(plan, key, RoomType.Workshop)) || (Touches(plan, key, RoomType.Utility) && Touches(plan, key, RoomType.Lobby))
            || (Touches(plan, key, RoomType.Corridor) && (Touches(plan, key, RoomType.Ward) || Touches(plan, key, RoomType.NurseStation)
                || Touches(plan, key, RoomType.Operating) || Touches(plan, key, RoomType.Imaging) || Touches(plan, key, RoomType.Morgue)));

        static bool Touches(HousePlan plan, (int, int) key, RoomType t) => plan.Rooms[key.Item1].Type == t || plan.Rooms[key.Item2].Type == t;

        static bool IsHall(HousePlan plan, (int, int) key) => plan.Rooms[key.Item1].Type == RoomType.Hall || plan.Rooms[key.Item2].Type == RoomType.Hall;

        static bool HasPassage(HousePlan plan, List<int> walls)
        {
            foreach (var o in plan.Openings)
                if (walls.Contains(o.Wall) && o.Kind is EdgeType.Door or EdgeType.Open or EdgeType.Breach) return true;
            return false;
        }

        static int? StairRoomAbove(Output o, int f)
        {
            foreach (var s in o.Stairs) if (s.Floor + 1 == f) return s.RoomAbove;
            return null;
        }

        /// <summary>The square of a staircase and its approach, grown by <paramref name="margin"/>.</summary>
        /// <summary>
        /// The hole a staircase needs in the slab above it: its whole square, or for a stacked one (<see cref="Stair.Stacked"/>)
        /// only over the flights and the half landing — the floor's own landing, where the next flight starts, stays.
        /// </summary>
        public static Rect HoleOf(Stair s)
        {
            if (!s.Stacked) return StairArea(s, 0f);
            var a = StairGeometry.ToWorld(s, new Vector3(0f, 0f, 0f));
            var b = StairGeometry.ToWorld(s, new Vector3(LevelMetrics.FlightStart, 0f, LevelMetrics.StairSize));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        }

        public static Rect StairArea(Stair s, float margin)
        {
            float x = s.Corner.x > 0 ? s.Origin.x - StairSize : s.Origin.x;
            float z = s.Corner.y > 0 ? s.Origin.y - StairSize : s.Origin.y;
            return new Rect(x - margin, z - margin, StairSize + 2 * margin, StairSize + 2 * margin);
        }

        static bool NearStair(List<(int floor, Rect area)> zones, int f, PlanWall w, float t0, float t1)
        {
            var a = w.At(Mathf.Max(0f, t0));
            var b = w.At(Mathf.Min(w.Length, t1));
            var seg = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - 0.15f, Mathf.Min(a.y, b.y) - 0.15f, Mathf.Max(a.x, b.x) + 0.15f, Mathf.Max(a.y, b.y) + 0.15f);
            foreach (var (floor, area) in zones)
                if (floor == f && area.Overlaps(seg)) return true;
            return false;
        }

        /// <summary>Doorways from the lobby to every room (stairs count as one step): privacy depth.</summary>
        static void Depths(HousePlan plan, Output o)
        {
            foreach (var r in plan.Rooms) r.Depth = int.MaxValue;
            var adj = new Dictionary<int, List<int>>();
            void Link(int a, int b)
            {
                if (a < 0 || b < 0) return;
                if (!adj.TryGetValue(a, out var la)) adj[a] = la = new List<int>();
                if (!adj.TryGetValue(b, out var lb)) adj[b] = lb = new List<int>();
                la.Add(b);
                lb.Add(a);
            }
            foreach (var op in plan.Openings)
            {
                if (op.Kind is not (EdgeType.Door or EdgeType.Open or EdgeType.Breach)) continue;
                var w = plan.Walls[op.Wall];
                Link(w.RoomA, w.RoomB);
            }
            foreach (var s in o.Stairs) Link(s.Room, s.RoomAbove);
            var q = new Queue<int>();
            plan.Rooms[o.Lobby].Depth = 0;
            q.Enqueue(o.Lobby);
            while (q.Count > 0)
            {
                int r = q.Dequeue();
                if (!adj.TryGetValue(r, out var list)) continue;
                foreach (int n in list)
                {
                    if (plan.Rooms[n].Depth <= plan.Rooms[r].Depth + 1) continue;
                    plan.Rooms[n].Depth = plan.Rooms[r].Depth + 1;
                    q.Enqueue(n);
                }
            }
        }
    }
}
