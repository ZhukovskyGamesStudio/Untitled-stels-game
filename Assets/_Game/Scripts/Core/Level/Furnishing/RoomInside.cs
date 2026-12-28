using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A room's floor on the plan's raster: whether a point or a rect lies on it, and its walls seen from inside, longest first.
    /// </summary>
    internal sealed class RoomInside : FurnishWorker
    {
        public RoomInside(FurnishSite site) : base(site) { }

        internal bool OnFloor(int floor, int room, Rect r, float margin)
        {
            var g = Grow(r, margin);
            const float s = HousePlan.Res;
            for (float x = g.xMin + 0.01f; x < g.xMax; x += s * 0.5f)
                for (float z = g.yMin + 0.01f; z < g.yMax; z += s * 0.5f)
                    if (!InRoom(floor, room, x, z)) return false;
            return InRoom(floor, room, g.xMax - 0.01f, g.yMax - 0.01f) && InRoom(floor, room, g.xMax - 0.01f, g.yMin + 0.01f)
                && InRoom(floor, room, g.xMin + 0.01f, g.yMax - 0.01f);
        }

        internal bool InRoom(int floor, int room, float x, float z)
        {
            var c = HousePlan.CellOf(new Vector2(x, z));
            return Plan.KindAt(floor, c.x, c.y) == CellKind.Room && Plan.IdAt(floor, c.x, c.y) == room;
        }

        /// <summary>The newest piece of this kind in the room (its index in the layout's props), or −1.</summary>
        internal int Newest(PlanRoom room, PropKind kind)
        {
            for (int i = Layout.Props.Count - 1; i >= 0; i--)
                if (Layout.Props[i].Kind == kind && Plan.RoomAt(Layout.Props[i].Position + Vector3.up * 0.3f) == room) return i;
            return -1;
        }

        /// <summary>A piece of this kind already stands in the room.</summary>
        internal bool Has(PlanRoom room, PropKind kind) => Newest(room, kind) >= 0;

        /// <summary>How many pieces of this kind stand in the room.</summary>
        internal int Count(PlanRoom room, PropKind kind)
        {
            int n = 0;
            foreach (var p in Layout.Props)
                if (p.Kind == kind && Plan.RoomAt(p.Position + Vector3.up * 0.3f) == room) n++;
            return n;
        }

        /// <summary>
        /// How far the room runs from <paramref name="from"/> along <paramref name="dir"/> to the face of the wall there,
        /// metres (0: not in the room).
        /// </summary>
        internal float RunTo(PlanRoom room, Vector3 from, Vector3 dir)
        {
            float v = 0f;
            foreach (float step in new[] { 0.05f, 0.005f }) // (coarse, then to the cell's edge: a chart hangs flush)
                while (v < 40f)
                {
                    var p = from + dir * (v + step);
                    if (!InRoom(room.Floor, room.Id, p.x, p.z)) break;
                    v += step;
                }
            return Mathf.Max(0f, v - LevelMetrics.WallThickness / 2f);
        }

        /// <summary>
        /// The walls of a room with the normal into it, longest first (rails, curves and stubs left out). Each runs so that
        /// its normal is to the left of its direction — a wall seen from its other side comes reversed (B to A) — so a group
        /// laid out along it (<see cref="WallFrame"/>: u along, n out) has the models' own handedness on every wall. With the
        /// normal merely flipped, half the walls mirrored the groups: a desk's chair stood before its drawer pedestal.
        /// </summary>
        internal List<(PlanWall w, Vector3 n)> FacesOf(PlanRoom room)
        {
            var list = new List<(PlanWall w, Vector3 n)>();
            foreach (var w in Plan.Walls)
            {
                if (w.Floor != room.Floor || w.Railing || w.Shaped || w.Length < 0.9f) continue;
                if (w.RoomA != room.Id && w.RoomB != room.Id) continue;
                var (wall, n) = FurnishGeometry.FaceInto(w, (x, z) => InRoom(room.Floor, room.Id, x, z));
                if (wall != null) list.Add((wall, n));
            }
            list.Sort((p, q) => q.w.Length.CompareTo(p.w.Length));
            return list;
        }
    }
}
