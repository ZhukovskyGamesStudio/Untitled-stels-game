using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Which room's floor is laid with sensors (pure): one that is worth guarding, that nobody has to walk through, and that
    /// can be crossed over its furniture — from a door to every piece of loot by dashes from one thing to climb onto to the next.
    /// </summary>
    public static class LiveFloorPlan
    {
        /// <summary>Things to climb onto a room needs, and its least floor, m².</summary>
        const int LeastIslands = 3;
        const float LeastArea = 16f;
        /// <summary>Rooms that may lie behind it, their only way through it.</summary>
        const int MostBehind = 1;
        /// <summary>The control box: the middle of its back over the floor, half its width, how far it stands out, metres.</summary>
        public const float BoxHeight = 1.4f, BoxHalf = 0.26f, BoxDepth = 0.2f;
        /// <summary>A hand on a piece of furniture reaches this far to the box, metres.</summary>
        const float BoxReach = 1.1f;

        /// <summary>What a player can climb onto in the room: the tops' rectangles (world x/z).</summary>
        public static List<Rect> Islands(LevelLayout l, PlanRoom room)
        {
            var list = new List<Rect>();
            float y = LevelLayout.FloorY(room.Floor);
            foreach (var p in l.Props)
            {
                if (Mathf.Abs(p.Position.y - y) > 0.3f || !Footholds.Tops.TryGetValue(p.Kind, out var top)) continue;
                var area = PropFootprints.RectAt(top.Area, p.Position, p.RotationY);
                if (l.Plan.SpaceAt(room.Floor, area.center) != room.Id || Under(l, area.center, y)) continue;
                list.Add(area);
            }
            return list;
        }

        /// <summary>Something hangs on the wall over this point (a cabinet over a counter): no room to stand up.</summary>
        static bool Under(LevelLayout l, Vector2 at, float y)
        {
            foreach (var p in l.Props)
                if (PropFootprints.OnWall.Contains(p.Kind) && Mathf.Abs(p.Position.y - y) < 2.5f && PropFootprints.FootAt(p.Kind, p.Position, p.RotationY).Contains(at)) return true;
            return false;
        }

        /// <summary>The middles of the ways into the room.</summary>
        public static List<Vector2> Doors(LevelLayout l, PlanRoom room)
        {
            var list = new List<Vector2>();
            foreach (var d in l.Doorways)
                if (d.Kind is EdgeType.Door or EdgeType.Open or EdgeType.Breach && (d.RoomA == room.Id || d.RoomB == room.Id)) list.Add(new Vector2(d.Position.x, d.Position.z));
            return list;
        }

        public static float Distance(Rect r, Vector2 p) =>
            new Vector2(Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax), Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax)).magnitude;

        public static float Distance(Rect a, Rect b) =>
            new Vector2(Mathf.Max(a.xMin - b.xMax, 0f, b.xMin - a.xMax), Mathf.Max(a.yMin - b.yMax, 0f, b.yMin - a.yMax)).magnitude;

        /// <summary>The islands that can be reached from the doors, each a dash from a door or from another one.</summary>
        public static List<Rect> Reached(List<Rect> islands, List<Vector2> doors, float dash)
        {
            var left = new List<Rect>(islands);
            var reached = new List<Rect>();
            for (int i = left.Count - 1; i >= 0; i--)
                foreach (var d in doors)
                    if (Distance(left[i], d) <= dash) { reached.Add(left[i]); left.RemoveAt(i); break; }
            for (int k = 0; k < reached.Count; k++)
                for (int i = left.Count - 1; i >= 0; i--)
                    if (Distance(left[i], reached[k]) <= dash) { reached.Add(left[i]); left.RemoveAt(i); }
            return reached;
        }

        /// <summary>
        /// Lets go of a live floor nobody could cross or pass by any more: after it was laid a terminal, a main job or a crate may have
        /// taken or moved the piece one jumps from. The house has none then; the room gets the usual watcher, a motion sensor.
        /// </summary>
        internal static void LetGo(LevelLayout l, float dash)
        {
            for (int i = l.LiveFloors.Count - 1; i >= 0; i--)
            {
                var room = l.Plan.Rooms[l.LiveFloors[i]];
                if (Crossable(l, room, dash) && Avoidable(l, room)) continue;
                l.RobotSpawns.RemoveAll(s => s.Kind == RobotKind.LiveFloor); // (a house has one)
                l.LiveFloors.Clear();
                bool laser = l.LaserSpots.Exists(s => l.Doorways[s.Doorway].RoomA == room.Id || l.Doorways[s.Doorway].RoomB == room.Id);
                if (MotionSensorSpot.HasOne(l, room)) return;
                if (MotionSensorSpot.In(l, room) is Vector3 ceiling)
                    l.RobotSpawns.Add(new RobotSpawn { Kind = RobotKind.MotionSensor, Floor = room.Floor, Position = ceiling, Rotation = Quaternion.identity });
                else if (!laser) l.WardedRooms.Remove(room.Id);
                return;
            }
        }

        /// <summary>The room can be crossed over its furniture, and one dash from the door is not enough to rob it.</summary>
        public static bool Crossable(LevelLayout l, PlanRoom room, float dash)
        {
            if (room.Area < LeastArea) return false;
            var doors = Doors(l, room);
            var reached = Reached(Islands(l, room), doors, dash);
            if (doors.Count == 0 || reached.Count < LeastIslands) return false;
            bool deep = false;
            foreach (var p in l.ItemSpots)
            {
                if (l.Plan.RoomAt(p + Vector3.up * 0.3f)?.Id != room.Id) continue;
                var at = new Vector2(p.x, p.z);
                float near = float.MaxValue, door = float.MaxValue;
                foreach (var d in doors) door = Mathf.Min(door, Vector2.Distance(d, at));
                foreach (var r in reached) near = Mathf.Min(near, Distance(r, at));
                if (Mathf.Min(near, door) > dash / 2f) return false; // (there and back in one rest)
                deep |= door > dash / 2f;
            }
            return deep;
        }

        /// <summary>The house goes on without the room: at most <see cref="MostBehind"/> rooms are reached only through it, none of them one the team needs.</summary>
        public static bool Avoidable(LevelLayout l, PlanRoom room)
        {
            var beside = new List<int>();
            var ways = new List<(int a, int b)>();
            foreach (var d in l.Doorways)
            {
                if (d.Kind is not (EdgeType.Door or EdgeType.Open) || d.RoomA < 0 || d.RoomB < 0) continue;
                if (d.RoomA == room.Id) { if (!beside.Contains(d.RoomB)) beside.Add(d.RoomB); }
                else if (d.RoomB == room.Id) { if (!beside.Contains(d.RoomA)) beside.Add(d.RoomA); }
                else ways.Add((d.RoomA, d.RoomB));
            }
            if (beside.Count < 2) return true;
            var parts = new List<HashSet<int>>();
            foreach (int first in beside)
            {
                if (parts.Exists(p => p.Contains(first))) continue;
                var part = new HashSet<int> { first };
                for (bool grew = true; grew;)
                {
                    grew = false;
                    foreach (var (a, b) in ways)
                        if (part.Contains(a) != part.Contains(b)) { part.Add(a); part.Add(b); grew = true; }
                }
                parts.Add(part);
            }
            parts.Sort((a, b) => b.Count.CompareTo(a.Count));
            for (int i = 1; i < parts.Count; i++)
            {
                if (parts[i].Count > MostBehind) return false;
                foreach (int id in parts[i]) if (Needed(l, l.Plan.Rooms[id])) return false;
            }
            return true;
        }

        /// <summary>A room the team has to come to, or one with stairs in it.</summary>
        static bool Needed(LevelLayout l, PlanRoom r)
        {
            if (r.Id == l.LobbyRoom || r.Id == l.StorageRoom || r.Id == l.VaultRoom || l.HoldsCage(r.Id) || RoomTraits.Circulation(r.Type)) return true;
            return l.Plan.RoomAt(l.ExitHatchPosition + Vector3.up * 0.3f)?.Id == r.Id || HasStairs(l, r);
        }

        static bool HasStairs(LevelLayout l, PlanRoom r)
        {
            foreach (var s in l.Stairs) if (s.Room == r.Id || s.RoomAbove == r.Id) return true;
            return false;
        }

        /// <summary>Its floor may be laid with sensors: worth it, crossable, avoidable, one flat floor, and a wall for the control box.</summary>
        public static bool Fits(LevelLayout l, PlanRoom room, float dash) =>
            !Needed(l, room) && room.Id != l.SealedRoom && room.Id != l.HiddenRoom && Avoidable(l, room) && Crossable(l, room, dash) && Box(l, room, dash) != null;

        /// <summary>
        /// Where the control box hangs: on an inner wall, clear of doors and tall furniture, as far from the doors as it can be
        /// while a hand on some piece of furniture reaches it (none does: anywhere clear). The middle of its back; forward is out of the wall.
        /// </summary>
        public static Pose? Box(LevelLayout l, PlanRoom room, float dash)
        {
            var doors = Doors(l, room);
            var reached = Reached(Islands(l, room), doors, dash);
            float y = LevelLayout.FloorY(room.Floor), best = -1f;
            Pose? found = null;
            for (int w = 0; w < l.Plan.Walls.Count; w++)
            {
                var wall = l.Plan.Walls[w];
                if (wall.Floor != room.Floor || wall.Exterior || wall.Shaped || wall.Railing || (wall.RoomA != room.Id && wall.RoomB != room.Id)) continue;
                var side = new Vector2(-wall.Dir.y, wall.Dir.x);
                for (float t = 0.5f; t <= wall.Length - 0.5f; t += 0.25f)
                {
                    if (!l.Plan.FreeOn(w, t, BoxHalf * 2f)) continue;
                    var on = wall.At(t);
                    var n = l.Plan.SpaceAt(room.Floor, on + side * 0.3f) == room.Id ? side : -side;
                    if (l.Plan.SpaceAt(room.Floor, on + n * 0.3f) != room.Id) continue;
                    var back = on + n * (LevelMetrics.WallThickness / 2f);
                    if (Taken(l, back + n * (BoxDepth / 2f), n, y)) continue;
                    float door = float.MaxValue, hand = float.MaxValue;
                    foreach (var d in doors) door = Mathf.Min(door, Vector2.Distance(d, back));
                    foreach (var r in reached) hand = Mathf.Min(hand, Distance(r, back));
                    float worth = door + (hand <= BoxReach ? 100f : 0f);
                    if (worth <= best + 0.01f) continue;
                    best = worth;
                    found = new Pose(new Vector3(back.x, y + BoxHeight, back.y), Quaternion.LookRotation(new Vector3(n.x, 0f, n.y)));
                }
            }
            return found;
        }

        /// <summary>Something tall or hung stands where the box would be.</summary>
        static bool Taken(LevelLayout l, Vector2 middle, Vector2 n, float y)
        {
            var half = new Vector2(Mathf.Abs(n.y) * BoxHalf + Mathf.Abs(n.x) * BoxDepth / 2f, Mathf.Abs(n.x) * BoxHalf + Mathf.Abs(n.y) * BoxDepth / 2f);
            var box = new Rect(middle - half, half * 2f);
            foreach (var p in l.Props)
            {
                if (Mathf.Abs(p.Position.y - y) > 2.5f || (Footholds.Tops.ContainsKey(p.Kind) && !PropFootprints.OnWall.Contains(p.Kind) && !PropFootprints.Tall.Contains(p.Kind))) continue;
                if (PropFootprints.FootAt(p.Kind, p.Position, p.RotationY).Overlaps(box)) return true;
            }
            return false;
        }
    }
}
