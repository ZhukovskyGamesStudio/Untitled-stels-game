using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// One floor's cells while it is zoned (<see cref="FloorZoner.ZoneFloor"/>): which region owns each cell (−1 free inside
    /// the footprint, −2 not to be had) and the regions so far.
    /// </summary>
    internal sealed class FloorCells
    {
        internal readonly int NX, NZ;
        internal readonly int[,] Owner;
        internal readonly List<PlanRegion> Regions = new();

        internal FloorCells(PlanContext c, int f)
        {
            var plan = c.Plan;
            NX = plan.NX;
            NZ = plan.NZ;
            Owner = new int[NX, NZ];
            for (int x = 0; x < NX; x++)
                for (int z = 0; z < NZ; z++)
                    Owner[x, z] = c.Footprint[x, z] && plan.KindAt(f, x, z) == CellKind.Outside ? -1 : -2; // −1 free, −2 taken
        }

        /// <summary>The free cells of <paramref name="r"/> become the new region <paramref name="reg"/> (none free: no region); how many.</summary>
        internal int Claim(RectInt r, PlanRegion reg)
        {
            int n = 0;
            for (int x = r.xMin; x < r.xMax; x++)
                for (int z = r.yMin; z < r.yMax; z++)
                {
                    if (x < 0 || z < 0 || x >= NX || z >= NZ || Owner[x, z] != -1) continue;
                    Owner[x, z] = Regions.Count;
                    reg.Cells.Add(new Vector2Int(x, z));
                    n++;
                }
            if (n > 0) { reg.Rects.Add(r); Regions.Add(reg); }
            return n;
        }

        /// <summary>The free cells of several rectangles become one region (added even if none were free).</summary>
        internal void ClaimAll(List<RectInt> parts, PlanRegion reg)
        {
            int id = Regions.Count;
            foreach (var r in parts)
            {
                for (int x = r.xMin; x < r.xMax; x++)
                    for (int z = r.yMin; z < r.yMax; z++)
                    {
                        if (x < 0 || z < 0 || x >= NX || z >= NZ || Owner[x, z] != -1) continue;
                        Owner[x, z] = id;
                        reg.Cells.Add(new Vector2Int(x, z));
                    }
                reg.Rects.Add(r);
            }
            Regions.Add(reg);
        }
    }
}
