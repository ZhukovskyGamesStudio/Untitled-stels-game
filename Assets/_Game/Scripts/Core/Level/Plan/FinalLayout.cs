using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Where the final house's parts are (<see cref="FinalPlanner"/>), in cells of its own drawing, the dock at low z; <see cref="Turn"/>
    /// lays the drawing on the raster, turned and mirrored by the seed. Each rectangle holds the one before it.
    /// </summary>
    internal sealed class FinalLayout
    {
        /// <summary>The freight shaft; the landing round it; the halls round that (on the two lowest storeys: the hub); the ring corridor; the building.</summary>
        internal RectInt Shaft, Landing, Halls, Ring, House;
        /// <summary>Quarter turns and the mirror the drawing is laid with.</summary>
        internal int Turns;
        internal bool Mirrored;
        /// <summary>The stair hall from storey f to f + 1, in the drawing.</summary>
        internal readonly List<RectInt> Stairs = new();

        /// <summary>A rectangle of the drawing on the raster.</summary>
        internal RectInt Turn(RectInt r)
        {
            int w = House.width, d = House.height;
            if (Mirrored) r = new RectInt(w - r.xMax, r.yMin, r.width, r.height);
            for (int k = 0; k < Turns; k++)
            {
                r = new RectInt(d - r.yMax, r.xMin, r.height, r.width);
                (w, d) = (d, w);
            }
            return r;
        }

        /// <summary>A direction of the drawing on the raster.</summary>
        internal Vector2Int Turn(Vector2Int v)
        {
            if (Mirrored) v.x = -v.x;
            for (int k = 0; k < Turns; k++) v = new Vector2Int(-v.y, v.x);
            return v;
        }
    }
}
