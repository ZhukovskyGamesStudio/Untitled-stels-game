using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// The doorways and openings between rooms: one way into every room, then loops, by the house's door rules; which rooms
    /// are unreached, and each room's depth from the lobby.
    /// </summary>
    internal static class OpeningPlanner
    {
        /// <summary>Rooms no doorway, open passage or staircase leads to from the lobby.</summary>
        internal static List<int> Unreached(HousePlan plan, PlanGenerator.Output o)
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
        internal static void Openings(PlanContext c, PlanGenerator.Output o)
        {
            var plan = c.Plan;
            var stairZones = new List<(int floor, Rect area)>();
            foreach (var s in o.Stairs)
            {
                var area = StairHoles.StairArea(s, 0.35f); // a doorway beside the stair is fine, not one onto its flights
                stairZones.Add((s.Floor, area));
                stairZones.Add((s.Floor + 1, area));
            }
            // the apartment block's stairs stand one above the other: every floor keeps clear of them alike, so the typical
            // floors (the top one, without a flight up, too) draw the same doors
            if (c.Apartments != null && o.Stairs.Count > 0)
                for (int f = 0; f < plan.Floors; f++) stairZones.Add((f, StairHoles.StairArea(o.Stairs[0], 0.35f)));
            for (int f = 0; f < plan.Floors; f++) new FloorDoorways(c, o, f, stairZones).Plan();
            if (c.Apartments != null) OuterDoors.Apartments(c, o, stairZones);
            else if (c.Final == null) OuterDoors.Exterior(c, o, stairZones); // (the final house: rock all round, its one way in is the tunnel)
        }

        /// <summary>What a loop is made of, by the weights (<see cref="BuildingSettings.LoopDoorWeight"/> and the rest).</summary>
        internal static EdgeType LoopKind(BuildingSettings b, System.Random rng)
        {
            float d = Mathf.Max(0f, b.LoopDoorWeight), br = Mathf.Max(0f, b.LoopBreachWeight), h = Mathf.Max(0f, b.LoopHoleWeight), w = Mathf.Max(0f, b.LoopWindowWeight);
            float roll = (float)rng.NextDouble() * Mathf.Max(0.0001f, d + br + h + w);
            if ((roll -= d) < 0f) return EdgeType.Door;
            if ((roll -= br) < 0f) return EdgeType.Breach;
            if ((roll -= h) < 0f) return EdgeType.Hole;
            return w > 0f ? EdgeType.InnerWindow : EdgeType.Door;
        }

        internal static bool IsCirculation(HousePlan plan, int room) => RoomTraits.Circulation(plan.Rooms[room].Type);

        internal static void Link(Dictionary<int, List<int>> links, int a, int b)
        {
            if (!links.TryGetValue(a, out var la)) links[a] = la = new List<int>();
            if (!links.TryGetValue(b, out var lb)) links[b] = lb = new List<int>();
            la.Add(b);
            lb.Add(a);
        }

        /// <summary>Steps from room a to room b over these links (breadth first); not joined: a long way (99).</summary>
        internal static int Walk(Dictionary<int, List<int>> links, int a, int b)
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

        internal static bool IsStorage(HousePlan plan, (int, int) key) => OneDoor(plan.Rooms[key.Item1].Type) || OneDoor(plan.Rooms[key.Item2].Type);

        internal static bool OneDoor(RoomType t) => RoomTraits.OneDoor(t);

        /// <summary>The door a one-door room should have: the paint booth's into the workshop, the plant room's into the lobby.</summary>
        internal static bool OwnDoor(HousePlan plan, (int, int) key) =>
            (Touches(plan, key, RoomType.PaintBooth) && Touches(plan, key, RoomType.Workshop)) || (Touches(plan, key, RoomType.Utility) && Touches(plan, key, RoomType.Lobby))
            || (Touches(plan, key, RoomType.Corridor) && (Touches(plan, key, RoomType.Ward) || Touches(plan, key, RoomType.NurseStation)
                || Touches(plan, key, RoomType.Operating) || Touches(plan, key, RoomType.Imaging) || Touches(plan, key, RoomType.Morgue) || Touches(plan, key, RoomType.Pharmacy) || Touches(plan, key, RoomType.IntensiveCare) || Touches(plan, key, RoomType.Archive)
                || Touches(plan, key, RoomType.CleanUtility) || Touches(plan, key, RoomType.DirtyUtility)));

        internal static bool Touches(HousePlan plan, (int, int) key, RoomType t) => plan.Rooms[key.Item1].Type == t || plan.Rooms[key.Item2].Type == t;

        internal static bool IsHall(HousePlan plan, (int, int) key) => plan.Rooms[key.Item1].Type == RoomType.Hall || plan.Rooms[key.Item2].Type == RoomType.Hall;

        /// <summary>Doorways from the lobby to every room (stairs count as one step): privacy depth.</summary>
        internal static void Depths(HousePlan plan, PlanGenerator.Output o)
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
