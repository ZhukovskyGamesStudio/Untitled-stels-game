using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>
    /// Where the staircases go through the slabs: the hole of a stair, its area, the stair room above, near a stair.
    /// </summary>
    public static class StairHoles
    {
        internal static int? StairRoomAbove(PlanGenerator.Output o, int f)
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

        internal static bool NearStair(List<(int floor, Rect area)> zones, int f, PlanWall w, float t0, float t1)
        {
            var a = w.At(Mathf.Max(0f, t0));
            var b = w.At(Mathf.Min(w.Length, t1));
            var seg = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - 0.15f, Mathf.Min(a.y, b.y) - 0.15f, Mathf.Max(a.x, b.x) + 0.15f, Mathf.Max(a.y, b.y) + 0.15f);
            foreach (var (floor, area) in zones)
                if (floor == f && area.Overlaps(seg)) return true;
            return false;
        }
    }
}
