using System.Collections.Generic;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The conspiracy theorist's room (pure, from the house's seed): the main job of the house the route map circles
    /// (<see cref="Game.RunMap.ConspiracyLane"/>), in place of the vault or the hostage. A dead-end room off the ground of
    /// the plan's graph, with a room over it: its doors are boarded up for good (players and robots alike), the way in is a
    /// hatch cut in the floor upstairs with a ladder under it. The hatch has two code locks, letters and digits; their codes
    /// are written on four notes about the house — each lock.s code twice, every note true. Inside: an
    /// upgraded start item, a blueprint, and a piece of clothing on a hanger (an unlock for the account).
    /// </summary>
    public static class ConspiracyRoom
    {
        /// <summary>The keys of the hatch's two locks, in order.</summary>
        public static readonly CodeAlphabet[] Alphabets = { CodeAlphabet.Letters, CodeAlphabet.Digits };

        /// <summary>The code-lock index of the hatch's lock <paramref name="part"/> (past any prop's: the safes' locks are their props).</summary>
        public static int LockIndex(int part) => LockBase + part;

        /// <summary>The hatch's lock of a code-lock index, −1 for a safe's.</summary>
        public static int PartOf(int index) => index >= LockBase && index < LockBase + 2 ? index - LockBase : -1;

        const int LockBase = 0xFF00;

        /// <summary>The room's floor area, m² (a small room: a den, not a hall).</summary>
        public static readonly Vector2 Area = new(6f, 32f);

        /// <summary>
        /// Plans the room, its hatch and its ladder, if the house has such a room; false (nothing changed) if not. Before the
        /// ducts and the furniture: the hatch's hole and the ladder's foot are kept clear.
        /// </summary>
        public static bool Plan(LevelLayout l, System.Random rng, Furnisher furnisher)
        {
            var plan = l.Plan;
            if (l.Floors < 2) return false;
            var graph = new RoomGraph(plan, l.Stairs, Passage.Players);
            var all = graph.Reach(l.LobbyRoom);
            var order = new List<int>();
            for (int i = 0; i < plan.Openings.Count; i++)
            {
                var o = plan.Openings[i];
                var w = plan.Walls[o.Wall];
                if (o.Kind == EdgeType.Door && !w.Exterior && w.RoomA >= 0 && w.RoomB >= 0) order.Add(i);
            }
            HouseFeatures.Shuffle(order, rng);
            foreach (int i in order)
            {
                var behind = new HashSet<int>(all);
                behind.ExceptWith(graph.Reach(l.LobbyRoom, i));
                if (behind.Count != 1) continue;
                int v = 0;
                foreach (int id in behind) v = id;
                var room = plan.Rooms[v];
                if (room.Floor + 1 >= l.Floors || !HouseFeatures.Plain(l, room) || room.Area < Area.x || room.Area > Area.y
                    || !HouseFeatures.OnlyWayIn(plan, v, i)) continue;
                if (!HatchSpot(l, room, rng, out var hatch, out float yaw)) continue;
                l.SealedRoom = v;
                l.SealedHatch = hatch;
                l.SealedHatchYaw = yaw;
                l.SealedClimb = Climb(hatch, yaw, room.Floor);
                // the hatch and the step off it upstairs, the ladder's foot down here: no furniture
                furnisher?.Reserve(room.Floor + 1, hatch + Turn(yaw) * new Vector3(0f, 0f, 0.6f), Basement.ShaftHalf + 0.75f); // (and the keypads' front)
                furnisher?.Reserve(room.Floor, new Vector3(hatch.x, LevelLayout.FloorY(room.Floor), hatch.z), Basement.ShaftHalf + 0.4f);
                // the clothes on their hanger: a wall of their own before the furniture comes (a TV stand hid them)
                l.SealedClothes = Hanger(l, room);
                var hanger = (Vector3)l.SealedClothes;
                furnisher?.Reserve(room.Floor, hanger + Turn(l.SealedClothes.w) * new Vector3(0f, 0f, 0.35f), 0.55f);
                l.SealedCodes[0] = CodeLock.RandomCode(rng);
                l.SealedCodes[1] = CodeLock.RandomCode(rng);
                return true;
            }
            return false;
        }

        static Quaternion Turn(float yaw) => Quaternion.Euler(0f, yaw, 0f);

        /// <summary>
        /// A 3 × 3-cell hole wholly over the room and wholly under one plain room upstairs, off the room's middle (its lamp)
        /// and clear of stairs and the lift, with the floor upstairs free beside it on one side (where the climber steps
        /// off: the hatch's +Z); the hatch's middle on the floor upstairs.
        /// </summary>
        static bool HatchSpot(LevelLayout l, PlanRoom room, System.Random rng, out Vector3 hatch, out float yaw)
        {
            hatch = default;
            yaw = 0f;
            var plan = l.Plan;
            int f = room.Floor;
            const int n = 3;
            var spots = new List<(Vector2Int cell, int side)>();
            int x0 = Mathf.FloorToInt(room.Bounds.xMin / HousePlan.Res), z0 = Mathf.FloorToInt(room.Bounds.yMin / HousePlan.Res);
            int x1 = Mathf.CeilToInt(room.Bounds.xMax / HousePlan.Res), z1 = Mathf.CeilToInt(room.Bounds.yMax / HousePlan.Res);
            for (int x = x0; x + n <= x1; x++)
                for (int z = z0; z + n <= z1; z++)
                {
                    int above = -2;
                    bool ok = true;
                    for (int dx = -1; dx <= n && ok; dx++)
                        for (int dz = -1; dz <= n && ok; dz++)
                        {
                            bool rim = dx < 0 || dz < 0 || dx == n || dz == n; // a cell's rim round the hole: still this room below
                            int cx = x + dx, cz = z + dz;
                            if (plan.KindAt(f, cx, cz) != CellKind.Room || plan.IdAt(f, cx, cz) != room.Id) { ok = false; break; }
                            if (rim) continue;
                            if (plan.KindAt(f + 1, cx, cz) != CellKind.Room) { ok = false; break; }
                            int id = plan.IdAt(f + 1, cx, cz);
                            if (above == -2) above = id;
                            else if (id != above) ok = false;
                        }
                    if (!ok || above < 0) continue;
                    var up = plan.Rooms[above];
                    if (!HouseFeatures.Plain(l, up) || HouseFeatures.HasPockets(plan, up)) continue;
                    var centre = new Vector2((x + n / 2f) * HousePlan.Res, (z + n / 2f) * HousePlan.Res);
                    if ((centre - new Vector2(room.Center.x, room.Center.z)).magnitude < 1.2f) continue; // the room's ceiling lamp
                    if (Blocked(l, f, centre) || Blocked(l, f + 1, centre)) continue;
                    // the side the climber steps off to upstairs, the same room: the step beyond the hole, the lock post beside
                    // it and a player standing in front of its keypads (a post against the facade had its pads to the wall)
                    bool Up(Vector2 p)
                    {
                        var cell = HousePlan.CellOf(p);
                        return plan.KindAt(f + 1, cell.x, cell.y) == CellKind.Room && plan.IdAt(f + 1, cell.x, cell.y) == above;
                    }
                    for (int side = 0; side < 4; side++)
                    {
                        var d = Side(side);
                        var across = new Vector2(d.y, -d.x); // the post's side (its local +x)
                        float edge = Basement.ShaftHalf;
                        if (Up(centre + d * (edge + 0.55f)) && Up(centre + d * (edge + PadsClear)) && Up(centre + d * (edge + PadsClear) + across * PostAside)
                            && Up(centre + d * (edge + 0.3f) + across * (PostAside + 0.25f)))
                            spots.Add((new Vector2Int(x, z), side));
                    }
                }
            if (spots.Count == 0) return false;
            var (c, s) = spots[rng.Next(spots.Count)];
            hatch = new Vector3((c.x + n / 2f) * HousePlan.Res, LevelLayout.FloorY(f + 1), (c.y + n / 2f) * HousePlan.Res);
            var dir = Side(s);
            yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>The lock post beside the hole, metres along its edge (<c>FittingsBuilder</c>: the post at x 0.62).</summary>
        public const float PostAside = 0.62f;

        /// <summary>How far beyond the hole's edge the floor must be the room's: the post and a player in front of its keypads.</summary>
        internal const float PadsClear = 1.35f;

        /// <summary>How many notes give each lock's code (all of them true).</summary>
        public const int NoteCopies = 2;

        static Vector2 Side(int side) => side switch { 0 => Vector2.right, 1 => Vector2.left, 2 => Vector2.up, _ => Vector2.down };

        /// <summary>A stair's well or the lift's near the hole on this floor.</summary>
        static bool Blocked(LevelLayout l, int floor, Vector2 centre)
        {
            var hole = new Rect(centre.x - Basement.ShaftHalf - 0.5f, centre.y - Basement.ShaftHalf - 0.5f, 2 * Basement.ShaftHalf + 1f, 2 * Basement.ShaftHalf + 1f);
            foreach (var s in l.Stairs)
                if ((s.Floor == floor || s.Floor + 1 == floor) && StairHoles.StairArea(s, 0.3f).Overlaps(hole)) return true;
            return l.HasLift && l.LiftWell.Overlaps(hole);
        }

        /// <summary>
        /// The way up the ladder under the hatch (reversed: down): from the room's floor in front of the rungs (they stand
        /// under the hatch's hinge, its −Z edge), straight up the column, and off beside the hole upstairs (its +Z).
        /// </summary>
        public static Vector3[] Climb(Vector3 hatch, float yaw, int floor)
        {
            var turn = Turn(yaw);
            float bottom = LevelLayout.FloorY(floor) + 0.05f;
            var column = hatch + turn * new Vector3(0f, 0f, -Basement.ShaftHalf + LadderMath.ColumnToRungs);
            column.y = bottom;
            var foot = hatch + turn * new Vector3(0f, 0f, 0.3f);
            foot.y = bottom;
            var top = new Vector3(column.x, hatch.y + 0.1f, column.z);
            return new[] { foot, column, top, Basement.TopExit(hatch, turn * Vector3.forward) };
        }

        /// <summary>
        /// After the furniture: the room's doors boarded up (a door is put in every doorway of it), its notes about the house
        /// (each lock's code twice, all true: four of <paramref name="spots"/>, outside the room), and what lies
        /// inside: two spots for the item and the blueprint, a wall for the hanger.
        /// </summary>
        public static void Finish(LevelLayout l, List<Vector3> spots)
        {
            if (l.Objective != ObjectiveKind.Conspiracy || l.SealedRoom < 0) return;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.ConspiracyNotes, 0));
            var room = l.Plan.Rooms[l.SealedRoom];
            for (int i = 0; i < l.Doorways.Count; i++)
            {
                var d = l.Doorways[i];
                if (d.Kind == EdgeType.Door && (d.RoomA == room.Id || d.RoomB == room.Id)) l.BoardedDoors.Add(l.EnsureDoor(d));
            }
            l.SealedNotes.Clear();
            // each lock's code written out twice, about the house apart (no decoys: a found note is always right)
            for (int part = 0; part < 2; part++)
            {
                var alphabet = Alphabets[part];
                for (int copy = 0; copy < NoteCopies; copy++)
                {
                    var spot = SafeCodes.NoteSpot(l, l.SealedHatch, spots, l.SealedNotes, rng);
                    l.SealedNotes.Add(new CodeSafe { Prop = part, Alphabet = alphabet, Code = l.SealedCodes[part], Note = spot, NoteYaw = SafeCodes.NoteYaw(l, spot, rng) });
                }
            }
            // inside: on its furniture if it has any (the loot's spots in the room), else on its floor; the hanger on a wall
            l.SealedLoot.Clear();
            var inside = new List<Vector3>();
            for (int k = spots.Count - 1; k >= 0; k--)
                if (l.Plan.RoomAt(spots[k] + Vector3.up * 0.3f)?.Id == room.Id) { inside.Add(spots[k]); spots.RemoveAt(k); }
            if (inside.Count < 2) inside.AddRange(Items.LootPlanner.FloorSpots(l, new HashSet<int> { room.Id }, 2 - inside.Count, 0.6f));
            for (int k = 0; k < 2; k++) l.SealedLoot.Add(k < inside.Count ? inside[k] : new Vector3(room.Center.x, LevelLayout.FloorY(room.Floor) + 0.02f, room.Center.z));
        }

        /// <summary>The clothes' hanger: on the middle of the room's longest free wall stretch, facing in (x, y, z, its yaw).</summary>
        static Vector4 Hanger(LevelLayout l, PlanRoom room)
        {
            var hole = l.SealedHole;
            var b = room.Bounds;
            float y = LevelLayout.FloorY(room.Floor);
            // the middle of each side first, then its quarters (an L-shaped room's bounds run past its walls: a spot there
            // stood outside it, facing a neighbour)
            var options = new List<(Vector3 at, float yaw)>();
            foreach (float t in new[] { 0.5f, 0.25f, 0.75f })
            {
                float x = Mathf.Lerp(b.xMin, b.xMax, t), z = Mathf.Lerp(b.yMin, b.yMax, t);
                options.Add((new Vector3(x, y, b.yMax - 0.12f), 180f));
                options.Add((new Vector3(x, y, b.yMin + 0.12f), 0f));
                options.Add((new Vector3(b.xMax - 0.12f, y, z), 270f));
                options.Add((new Vector3(b.xMin + 0.12f, y, z), 90f));
            }
            foreach (var (at, yaw) in options)
            {
                if (hole.Contains(new Vector2(at.x, at.z))) continue;
                var front = at + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.35f;
                if (l.Plan.RoomAt(at + Vector3.up * 0.3f)?.Id != room.Id || l.Plan.RoomAt(front + Vector3.up * 0.3f)?.Id != room.Id) continue;
                bool door = false;
                foreach (var d in l.Doorways)
                    if ((d.RoomA == room.Id || d.RoomB == room.Id) && (d.Position - at).sqrMagnitude < 1.2f * 1.2f) door = true;
                if (!door) return new Vector4(at.x, at.y, at.z, yaw);
            }
            var (a, w) = options[0];
            return new Vector4(a.x, a.y, a.z, w);
        }
    }
}
