using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Where a ceiling motion sensor hangs in a room (pure): under the ceiling as near the middle as it can, clear of the
    /// ceiling lamps (<see cref="LevelGeometry.LightSpots"/>), the duct grates and the stair holes, far enough from the walls
    /// for its heads. The point is the ceiling attach point (its model hangs below it).
    /// </summary>
    public static class MotionSensorSpot
    {
        /// <summary>How far its heads reach from its axis, metres (the model's footprint).</summary>
        public const float Radius = 0.35f;
        /// <summary>Kept between it and a lamp's edge or a wall, metres.</summary>
        public const float Gap = 0.1f;
        /// <summary>The rings of spots tried round the middle: this far apart, this many.</summary>
        const float RingStep = 0.4f;
        const int Rings = 8, PerRing = 12;

        /// <summary>The spot, or null when no spot of the room clears its lamps (a narrow room full of them).</summary>
        public static Vector3? In(LevelLayout l, PlanRoom room)
        {
            int top = room.Floor + room.Levels - 1;
            float ceiling = LevelLayout.FloorY(top) + LevelMetrics.WallHeight;
            var lamps = LevelGeometry.LightSpots(l, room);
            var grates = GratesOf(l, room);
            var middle = new Vector2(room.Center.x, room.Center.z);
            for (int ring = 0; ring <= Rings; ring++)
            {
                int count = ring == 0 ? 1 : PerRing;
                for (int k = 0; k < count; k++)
                {
                    float a = (k + (ring % 2) * 0.5f) * Mathf.PI * 2f / count;
                    var p = middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (ring * RingStep);
                    if (Clear(l, room, top, p, lamps, grates)) return new Vector3(p.x, ceiling, p.y);
                }
            }
            return null;
        }

        /// <summary>A motion sensor hangs in the room already (two would hang on one spot).</summary>
        public static bool HasOne(LevelLayout l, PlanRoom room)
        {
            int top = room.Floor + room.Levels - 1;
            foreach (var r in l.RobotSpawns)
                if (r.Kind == RobotKind.MotionSensor && LevelLayout.FloorOf(r.Position.y - 0.5f) == top
                    && l.Plan.SpaceAt(top, new Vector2(r.Position.x, r.Position.z)) == room.Id) return true;
            return false;
        }

        /// <summary>The cells of the duct grates in the room's ceiling.</summary>
        public static List<Vector2Int> GratesOf(LevelLayout l, PlanRoom room)
        {
            int top = room.Floor + room.Levels - 1;
            var grates = new List<Vector2Int>();
            foreach (var net in l.Vents)
                if (net.Floor == top)
                    foreach (var g in net.Grates)
                        if (g.Room == room.Id) grates.Add(g.Cell);
            return grates;
        }

        /// <summary>The spot <paramref name="p"/> is in the room with room round it for the heads, off every lamp, grate and stair hole.</summary>
        public static bool Clear(LevelLayout l, PlanRoom room, int floor, Vector2 p, List<Vector2> lamps, List<Vector2Int> grates)
        {
            float wall = Radius + Gap + LevelMetrics.WallThickness / 2f;
            foreach (var d in new[] { Vector2.zero, new Vector2(wall, 0f), new Vector2(-wall, 0f), new Vector2(0f, wall), new Vector2(0f, -wall) })
                if (l.Plan.SpaceAt(floor, p + d) != room.Id) return false;
            float lamp = VentPlan.LampHalfOf(l, room) + Radius + Gap; // (a lamp is a square panel: off it along either axis)
            foreach (var q in lamps)
                if (Mathf.Abs(q.x - p.x) < lamp && Mathf.Abs(q.y - p.y) < lamp) return false;
            var near = new List<Vector2> { p };
            foreach (var c in grates)
                if (VentPlan.ClashesLamp(c, near)) return false;
            var at = new Vector3(p.x, LevelLayout.FloorY(floor), p.y);
            return !l.NearStair(floor, at, Radius + 0.4f);
        }
    }
}
