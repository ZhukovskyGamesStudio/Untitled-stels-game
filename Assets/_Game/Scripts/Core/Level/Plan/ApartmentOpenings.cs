using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>
    /// The doors of a block of flats: one door into a flat, narrow doors inside it, the lift's doorways, the balconies.
    /// </summary>
    internal static class ApartmentOpenings
    {
        /// <summary>A balcony, metres: as wide as a real block's (the P-44T's "boat" loggia: 3.2 x 0.85 m), a little deeper to step out on.</summary>
        const float BalconyLength = 3.2f, BalconyDepth = 1.1f;

        /// <summary>
        /// Balconies on the floors above the ground: a flat's living room (some flats' kitchens) on the front or back facade gets
        /// one — a door in its outer wall and the slab outside. Decided per flat place (its own stream), so they stand one above
        /// the other on every floor like a real block's.
        /// </summary>
        internal static void Balconies(PlanContext c)
        {
            var plan = c.Plan;
            plan.Balconies.Clear();
            float depth = plan.NZ * HousePlan.Res;
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (w.Floor <= c.Ground || !w.Exterior || w.Shaped || w.Length < BalconyLength + 0.6f) continue;
                int room = Mathf.Max(w.RoomA, w.RoomB);
                if (room < 0) continue;
                var r = plan.Rooms[room];
                if (r.Flat < 0 || r.Type is not (RoomType.Living or RoomType.Kitchen)) continue;
                // the long facades only (front z = 0, back z = depth), not the end walls
                bool front = Mathf.Abs(w.A.y) < 0.01f && Mathf.Abs(w.B.y) < 0.01f, rear = Mathf.Abs(w.A.y - depth) < 0.01f && Mathf.Abs(w.B.y - depth) < 0.01f;
                if (!front && !rear) continue;
                var rect = r.Rects.Count > 0 ? r.Rects[0] : default;
                var roll = c.Rng(0xBA1C, rect.xMin * 4 + (front ? 1 : 0) + (r.Type == RoomType.Kitchen ? 2 : 0)).NextDouble();
                if (roll >= (r.Type == RoomType.Living ? 0.8 : 0.3)) continue;
                float at = w.Length / 2f;
                if (!plan.FreeOn(i, at, BalconyLength, 0.3f)) continue;
                plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Door, At = at, Width = LevelMetrics.DoorWidth });
                var mid = w.At(at);
                plan.Balconies.Add(new PlanBalcony { Floor = w.Floor, Center = mid, Out = new Vector2(0f, front ? -1f : 1f), Length = BalconyLength, Depth = BalconyDepth });
            }
        }

        /// <summary>The lift's doorway on every floor: in the middle of the shaft's wall onto the landing.</summary>
        internal static void LiftDoorways(PlanContext c)
        {
            var plan = c.Plan;
            if (!plan.HasLift) return;
            var well = plan.LiftWell;
            float z = well.yMin * HousePlan.Res, x0 = well.xMin * HousePlan.Res, x1 = well.xMax * HousePlan.Res;
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (w.Exterior || w.Floor < c.Ground || (w.RoomA >= 0) == (w.RoomB >= 0)) continue; // (not in the basement)
                int room = Mathf.Max(w.RoomA, w.RoomB);
                if (plan.Rooms[room].Type != RoomType.Corridor) continue;
                var mid = (w.A + w.B) / 2f;
                if (Mathf.Abs(w.A.y - z) > 0.01f || Mathf.Abs(w.B.y - z) > 0.01f || mid.x < x0 || mid.x > x1) continue;
                plan.Openings.Add(new PlanOpening { Wall = i, Kind = EdgeType.Lift, At = w.Length / 2f, Width = LevelMetrics.LiftDoorWidth });
            }
        }

        /// <summary>A bathroom's door is a narrow one (<see cref="LevelMetrics.NarrowDoorWidth"/>), as in a real flat.</summary>
        internal static bool NarrowDoor(HousePlan plan, (int, int) key) =>
            plan.Rooms[key.Item1].Type == RoomType.Bathroom || plan.Rooms[key.Item2].Type == RoomType.Bathroom;

        /// <summary>A flat's room (its id), or −1 for the landing, the stairs and every room of another house.</summary>
        internal static int FlatOf(HousePlan plan, int room) => room >= 0 && room < plan.Rooms.Count ? plan.Rooms[room].Flat : -1;

        /// <summary>
        /// What may open between two rooms of the block: inside a flat the rooms onto the hallway (the bathroom by a door), the
        /// kitchen onto the living room, never one room through another; a
        /// flat onto the landing only through its hallway's door (ruins, open arches and walked loops never); two flats, or a
        /// flat's room and the landing, never — a real block has no crawl ways between flats or into the stairwell.
        /// </summary>
        internal static bool FlatAllows(HousePlan plan, (int, int) key, EdgeType kind)
        {
            int fa = FlatOf(plan, key.Item1), fb = FlatOf(plan, key.Item2);
            if (fa < 0 && fb < 0) return true;
            bool crawl = kind is EdgeType.Vent or EdgeType.Squeeze or EdgeType.Hole;
            var ta = plan.Rooms[key.Item1].Type;
            var tb = plan.Rooms[key.Item2].Type;
            if (ta == RoomType.Bathroom || tb == RoomType.Bathroom)
                return fa == fb && (ta == RoomType.FlatHall || tb == RoomType.FlatHall) && kind == EdgeType.Door;
            if (fa >= 0 && fb >= 0 && fa != fb) return false;
            if (fa < 0 || fb < 0)
            {
                var flatRoom = fa >= 0 ? ta : tb;
                var other = plan.Rooms[fa >= 0 ? key.Item2 : key.Item1].Type;
                return flatRoom == RoomType.FlatHall && other == RoomType.Corridor && kind == EdgeType.Door;
            }
            if (crawl || kind is EdgeType.InnerWindow or EdgeType.Breach) return false; // nor between a flat's own rooms
            // inside a flat the rooms open onto the hallway (a door, or an arch to the kitchen or the living room), and the
            // kitchen onto the living room; never one room through another (a bedroom has its one door)
            bool hall = ta == RoomType.FlatHall || tb == RoomType.FlatHall;
            var other2 = ta == RoomType.FlatHall ? tb : ta;
            if (hall) return kind == EdgeType.Door || (kind == EdgeType.Open && other2 is RoomType.Kitchen or RoomType.Living);
            bool kitchenLiving = (ta == RoomType.Kitchen && tb == RoomType.Living) || (tb == RoomType.Kitchen && ta == RoomType.Living);
            return kitchenLiving && kind is EdgeType.Door or EdgeType.Open;
        }

        /// <summary>
        /// The random stream of a floor's doors and crawl ways: in the apartment block every floor above the ground draws the
        /// same (a typical floor: the same flats get the same doors and vents, one above the other).
        /// </summary>
        internal static int OpeningsFloor(PlanContext c, int f) => c.Apartments != null && f > c.Ground ? c.Ground + 1 : f;
    }
}
