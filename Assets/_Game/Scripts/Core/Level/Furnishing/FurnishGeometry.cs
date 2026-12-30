using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The furnisher's measures (walkways, gaps to the wall, tops and shelves) and its plain geometry: rects, walls seen from a side.
    /// </summary>
    public static class FurnishGeometry
    {
        internal const float DeskTop = LevelMetrics.DeskTop;

        internal const float CabinetTop = 1.2f; // the drawer cabinet's top (Tools/Blender/generate_models.py model_cabinet)

        internal const float WallGap = 0.06f;    // between a back and the wall's face

        internal const float ScrewedGap = 0.025f; // the same for what stands on the floor and is screwed to the wall (no less: a solid piece keeps PiecePlacer's clearance off the wall's axis)
        internal const float HungGap = 0.005f;   // between the back of a thing hung on the wall (a board, a cabinet) and the wall's face

        internal const float Aisle = 1.25f;      // free walkway around an island and in front of a wall group (robots are 0.8 m wide)

        internal const float Facing = 0.3f;      // more than that between two pieces facing each other across a walkway

        internal static readonly float[] ShelfLevels = { 0.47f, 1.07f, 1.67f };

        internal static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        internal static Rect Grow(Rect r, float k) => new(r.x - k, r.y - k, r.width + 2 * k, r.height + 2 * k);

        /// <summary>How far in front of a window (from the wall's axis) a tall piece still covers it.</summary>
        internal const float WindowDepth = 1.0f;

        /// <summary>
        /// A wall as seen from the side where <paramref name="inside"/> holds 0.3 m off its middle (pure): itself, or reversed,
        /// so that the normal into that side is to the left of its direction ((−d.z, d.x)); null if neither side is inside.
        /// </summary>
        public static (PlanWall wall, Vector3 n) FaceInto(PlanWall w, System.Func<float, float, bool> inside)
        {
            var d = w.Dir;
            var n = new Vector3(-d.y, 0, d.x);
            var mid = w.At(w.Length / 2f);
            if (inside(mid.x + n.x * 0.3f, mid.y + n.z * 0.3f)) return (w, n);
            if (!inside(mid.x - n.x * 0.3f, mid.y - n.z * 0.3f)) return (null, Vector3.zero);
            var back = new PlanWall
            {
                Floor = w.Floor, A = w.B, B = w.A, RoomA = w.RoomB, RoomB = w.RoomA, Exterior = w.Exterior, Shaped = w.Shaped,
                Railing = w.Railing, FullHeight = w.FullHeight,
            };
            return (back, -n);
        }

        /// <summary>
        /// Where a thing lies on a cash shelf (Tools/Blender/rooms2_special.py cash_shelf, in the prefab's space: Blender's X
        /// mirrored, its −Y to the front): on the top of each stack of strapped bricks of the shelves within reach — between
        /// the bags, next to the money, never on the floor. The middle of the stack's top, the long side along the shelf.
        /// </summary>
        public static readonly Vector3[] CashShelfSpots =
        {
            new(0.368f, 0.787f, 0.077f), new(-0.398f, 0.724f, 0.077f),   // the second shelf (top 0.60): four bricks three high, three two high
            new(0.452f, 1.184f, 0.077f), new(-0.448f, 1.247f, 0.077f),   // the third (1.06)
            new(-0.032f, 1.644f, 0.077f),                                // the fourth (1.52), between its bags
        };
    }
}
