using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>
    /// The guards' patrol points (one or more per room, kept clear by the furnisher) and the spots in a room that the
    /// security planner puts its guards and devices at.
    /// </summary>
    public static class PatrolPlan
    {
        /// <summary>Patrol points: the middle of every room, and in big rooms the middles of the parts they were made of.</summary>
        internal static void Plan(LevelLayout l)
        {
            foreach (var r in l.Rooms)
            {
                if (r.Id == l.SealedRoom) continue; // boarded up: no robot's round goes in
                l.PatrolPoints.Add(PatrolSpot(l, r));
                if (r.Area < 60f) continue;
                foreach (var rect in r.Rects)
                {
                    var c = new Vector2((rect.xMin + rect.xMax) * HousePlan.Res / 2f, (rect.yMin + rect.yMax) * HousePlan.Res / 2f);
                    var p = new Vector3(c.x, LevelLayout.FloorY(r.Floor), c.y);
                    if ((p - r.Center).magnitude > 4f && l.Plan.RoomAt(p) == r && !l.NearStair(r.Floor, p, 0.8f)) l.PatrolPoints.Add(p);
                }
            }
        }

        /// <summary>
        /// Where a patrol stands in a room: its middle — except the rooms whose middle belongs to their furniture (the
        /// table of a meeting room, the stalls of a small restroom reach it): there a step inside the first doorway; and a
        /// kitchen's, whose table stands in the middle: beside it, along the room's long side (kept free of furniture).
        /// </summary>
        public static Vector3 PatrolSpot(LevelLayout l, PlanRoom r)
        {
            if (r.Type == RoomType.Kitchen)
            {
                var along = r.Bounds.width >= r.Bounds.height ? Vector3.right : Vector3.forward;
                foreach (float off in new[] { 2.0f, 1.6f })
                    foreach (float side in new[] { 1f, -1f })
                    {
                        var p = r.Center + along * (side * off);
                        if (l.Plan.RoomAt(p + Vector3.up * 0.3f) == r && !l.NearStair(r.Floor, p, 0.8f)) return p;
                    }
                return r.Center;
            }
            // (a hospital lab: its island and stools take the middle — a patrol reserved there kept the island out)
            if (!WalkGuard.MiddleIsFurniture(l, r) && !(r.Type == RoomType.Lab && l.PlanKind == HouseKind.Hospital)) return r.Center;
            foreach (var d in l.Doorways)
            {
                if (d.Floor != r.Floor || d.Kind is not (EdgeType.Door or EdgeType.Open) || d.Exterior) continue;
                var across = d.Rotation * Vector3.forward;
                foreach (float side in new[] { -1f, 1f })
                {
                    var p = d.Position + across * side;
                    p.y = r.Center.y;
                    if (l.Plan.RoomAt(p) == r && !l.NearStair(r.Floor, p, 0.8f)) return p;
                }
            }
            return r.Center;
        }

        /// <summary>A random free point of a room near its middle (on its floor, not on a staircase).</summary>
        internal static Vector3 SpotIn(LevelLayout l, PlanRoom r, System.Random rng, float spread)
        {
            for (int i = 0; i < 12; i++)
            {
                var p = r.Center + new Vector3(rng.Range(-spread, spread), 0, rng.Range(-spread, spread));
                if (l.Plan.RoomAt(p) == r && !l.NearStair(r.Floor, p, 0.6f)) return p;
            }
            return r.Center;
        }

        /// <summary>A corner of a room (for things high on its walls): where it is, and which way is into the room.</summary>
        internal static (Vector3 pos, Vector3 inward) CornerOf(LevelLayout l, PlanRoom r, System.Random rng, float inset)
        {
            var b = r.Bounds;
            var corners = new List<(Vector3, Vector3)>();
            foreach (var (x, z, sx, sz) in new[] { (b.xMin, b.yMin, 1, 1), (b.xMax, b.yMin, -1, 1), (b.xMin, b.yMax, 1, -1), (b.xMax, b.yMax, -1, -1) })
            {
                var p = new Vector3(x + sx * inset, LevelLayout.FloorY(r.Floor), z + sz * inset);
                if (l.Plan.RoomAt(p) == r && !l.NearStair(r.Floor, p, 0.3f)) corners.Add((p, new Vector3(sx, 0, sz).normalized));
            }
            if (corners.Count == 0) return (r.Center, Vector3.forward);
            return corners[rng.Next(corners.Count)];
        }
    }
}
