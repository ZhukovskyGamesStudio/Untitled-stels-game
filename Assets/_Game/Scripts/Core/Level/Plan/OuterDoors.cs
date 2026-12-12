using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.OpeningPlanner;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// The ways out of the house on the ground floor (<see cref="OpeningPlanner.Openings"/>): two exterior doors, the first
    /// from the room in front of the storage room (deliveries), or the apartment block's one entrance from its lobby.
    /// </summary>
    internal static class OuterDoors
    {
        /// <summary>The apartment block: its one entrance, from the lobby onto the street (no other way out); its lift's doorways.</summary>
        internal static void Apartments(PlanContext c, PlanGenerator.Output o, List<(int floor, Rect area)> stairZones)
        {
            var plan = c.Plan;
            ApartmentOpenings.LiftDoorways(c);
            ApartmentOpenings.Balconies(c);
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (w.Floor != c.Ground || !w.Exterior || w.Shaped || Mathf.Max(w.RoomA, w.RoomB) != o.Lobby || w.Length < DoorWidth + 2f * DoorMargin) continue;
                float at = Mathf.Round(w.Length) / 2f;
                if (!plan.FreeOn(i, at, DoorWidth, DoorMargin) || StairHoles.NearStair(stairZones, c.Ground, w, at - 1.2f, at + 1.2f)) continue;
                plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Door, At = at, Width = DoorWidth });
                break;
            }
        }

        /// <summary>Exterior doors: two ways out into the gas on the ground floor (not from the lobby).</summary>
        internal static void Exterior(PlanContext c, PlanGenerator.Output o, List<(int floor, Rect area)> stairZones)
        {
            var plan = c.Plan;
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
                    if (!plan.FreeOn(wi, at, DoorWidth, DoorMargin) || StairHoles.NearStair(stairZones, 0, w, at - 1.2f, at + 1.2f)) continue;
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
                if (!plan.FreeOn(wi, at, DoorWidth, DoorMargin) || StairHoles.NearStair(stairZones, 0, w, at - 1.2f, at + 1.2f)) continue;
                plan.Openings.Add(new PlanOpening { Wall = wi, Kind = EdgeType.Door, At = at, Width = DoorWidth });
                doors++;
            }
        }
    }
}
