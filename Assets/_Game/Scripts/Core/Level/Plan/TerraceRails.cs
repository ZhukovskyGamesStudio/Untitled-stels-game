using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The railings round the roof terraces (<see cref="PlanTerrace"/>): along every edge of a terrace open to the air (not
    /// against the building's wall), a gap over each fire ladder (<see cref="PlanFireLadder.Gap"/>). Pieces on the cells'
    /// edges (world x, z), merged along a line.
    /// </summary>
    public static class TerraceRails
    {
        public static List<(int floor, Vector2 a, Vector2 b)> Of(HousePlan plan)
        {
            var list = new List<(int, Vector2, Vector2)>();
            foreach (var t in plan.Terraces)
            {
                var r = t.Cells;
                bool Open(int x, int z) => plan.KindAt(t.Floor, x, z) == CellKind.Outside && !plan.IsTerrace(t.Floor, x, z);
                // the four sides: lines of cell edges, a run while the cell beyond is open air
                for (int side = 0; side < 4; side++)
                {
                    bool alongX = side < 2;
                    int n = alongX ? r.width : r.height;
                    int start = -1;
                    for (int i = 0; i <= n; i++)
                    {
                        bool open = false;
                        if (i < n)
                        {
                            int x = alongX ? r.xMin + i : side == 2 ? r.xMin - 1 : r.xMax;
                            int z = alongX ? (side == 0 ? r.yMin - 1 : r.yMax) : r.yMin + i;
                            open = Open(x, z);
                        }
                        if (open && start < 0) start = i;
                        if (!open && start >= 0)
                        {
                            float line = (alongX ? (side == 0 ? r.yMin : r.yMax) : (side == 2 ? r.xMin : r.xMax)) * HousePlan.Res;
                            float lo = ((alongX ? r.xMin : r.yMin) + start) * HousePlan.Res, hi = ((alongX ? r.xMin : r.yMin) + i) * HousePlan.Res;
                            foreach (var (a, b) in Cut(plan, t.Floor, alongX, line, lo, hi))
                                list.Add((t.Floor, alongX ? new Vector2(a, line) : new Vector2(line, a), alongX ? new Vector2(b, line) : new Vector2(line, b)));
                            start = -1;
                        }
                    }
                }
            }
            return list;
        }

        /// <summary>A run of railing along a line, the fire ladders' gaps cut out of it.</summary>
        static IEnumerable<(float a, float b)> Cut(HousePlan plan, int floor, bool alongX, float line, float lo, float hi)
        {
            var gaps = new List<(float, float)>();
            foreach (var l in plan.FireLadders)
            {
                if (l.Floor != floor || (l.Out.x == 0) != alongX || Mathf.Abs((alongX ? l.At.y : l.At.x) - line) > 0.01f) continue;
                float at = alongX ? l.At.x : l.At.y;
                gaps.Add((at - PlanFireLadder.Gap / 2f, at + PlanFireLadder.Gap / 2f));
            }
            gaps.Sort((p, q) => p.Item1.CompareTo(q.Item1));
            float from = lo;
            foreach (var (g0, g1) in gaps)
            {
                if (g1 <= from || g0 >= hi) continue;
                if (g0 > from + 0.01f) yield return (from, g0);
                from = Mathf.Max(from, g1);
            }
            if (hi > from + 0.01f) yield return (from, hi);
        }
    }
}
