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
            LiftPlanner.Doorways(c);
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
            if (c.B.Hospital) LiftPlanner.Doorways(c);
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
            // a hospital's own street doors: its main entrance into the lobby, its ambulance door (one of the two others)
            if (c.B.Hospital)
            {
                MainEntrance(c, o, stairZones);
                if (Ambulances(c, stairZones, candidates)) doors++;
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

        /// <summary>Two pairs of doors stand side by side from this much free street wall, metres (else one in its middle).</summary>
        const float TwoDoorsWall = 8f;

        /// <summary>
        /// A hospital's main entrance: in the lobby's wall on its front (<see cref="PlanContext.Entrance"/>), in the middle of
        /// its longest straight piece, or two pairs of doors side by side (in and out).
        /// </summary>
        static void MainEntrance(PlanContext c, PlanGenerator.Output o, List<(int floor, Rect area)> stairZones)
        {
            if (c.Entrance == Vector2Int.zero) return;
            int wall = StreetWall(c, o.Lobby, c.Entrance);
            if (wall < 0) return;
            float length = c.Plan.Walls[wall].Length, mid = Mathf.Round(length * 2f) / 4f;
            bool two = c.B.HospitalOf.TwoDoors && length >= TwoDoorsWall;
            foreach (float at in two ? new[] { mid - 1.75f, mid + 1.75f } : new[] { mid })
                StreetDoorAt(c, stairZones, wall, at, StreetDoor.Main);
        }

        /// <summary>A hospital's ambulance door: out of its emergency treatment room (<see cref="PlanContext.EmergencyCell"/>); true: there is one.</summary>
        static bool Ambulances(PlanContext c, List<(int floor, Rect area)> stairZones, List<int> candidates)
        {
            if (c.EmergencyOut == Vector2Int.zero) return false;
            int wall = StreetWall(c, c.Plan.IdAt(0, c.EmergencyCell.x, c.EmergencyCell.y), c.EmergencyOut);
            if (wall < 0 || !StreetDoorAt(c, stairZones, wall, Mathf.Round(c.Plan.Walls[wall].Length * 2f) / 4f, StreetDoor.Emergency)) return false;
            candidates.Remove(wall);
            return true;
        }

        static bool StreetDoorAt(PlanContext c, List<(int floor, Rect area)> stairZones, int wall, float at, StreetDoor street)
        {
            if (!c.Plan.FreeOn(wall, at, DoorWidth, DoorMargin) || StairHoles.NearStair(stairZones, 0, c.Plan.Walls[wall], at - 1.2f, at + 1.2f)) return false;
            c.Plan.Openings.Add(new PlanOpening { Wall = wall, Kind = EdgeType.Door, At = at, Width = DoorWidth, Street = street });
            return true;
        }

        /// <summary>A room's longest straight outer wall on the ground floor that looks <paramref name="way"/>; −1: none a door fits in.</summary>
        static int StreetWall(PlanContext c, int room, Vector2Int way)
        {
            var plan = c.Plan;
            int best = -1;
            float longest = DoorWidth + 2f * DoorMargin;
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (w.Floor != 0 || !w.Exterior || w.Shaped || w.Length < longest || Mathf.Max(w.RoomA, w.RoomB) != room) continue;
                if (way.x != 0 ? Mathf.Abs(w.Dir.y) < 0.5f : Mathf.Abs(w.Dir.x) < 0.5f) continue;
                // outside is the way it should look
                var p = (w.A + w.B) / 2f + new Vector2(way.x, way.y) * (HousePlan.Res / 2f);
                int x = Mathf.FloorToInt(p.x / HousePlan.Res), z = Mathf.FloorToInt(p.y / HousePlan.Res);
                if (x >= 0 && z >= 0 && x < plan.NX && z < plan.NZ && c.Footprint[x, z]) continue;
                longest = w.Length + 0.01f;
                best = i;
            }
            return best;
        }
    }
}
