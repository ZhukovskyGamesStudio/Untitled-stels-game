using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's light court (Docs/HospitalWayfinding.md, D2): an open court from the ground floor to the roof, along its
    /// main corridor — a garden at the bottom, galleries round it upstairs —, seen from every floor's main way: where on the
    /// floor one is. A rectangle of metres beside a straight run of the spine's trunk, clear of the lobby, the stair halls
    /// and the lifts, with rooms between it and the facade; reserved on every floor (<see cref="BlockPlan.Courts"/>).
    /// </summary>
    internal static class HospitalCourt
    {
        /// <summary>How often a hospital has one (by the house).</summary>
        const double Chance = 0.6;

        /// <summary>Its side along the corridor, its depth away from it, metres (the biggest that fits first).</summary>
        static readonly int[] Lengths = { 12, 10, 8 }, Depths = { 10, 8, 6 };

        /// <summary>Metres of rooms it leaves at least between it and the facade (where none fits: against the facade).</summary>
        const int Behind = 4;

        /// <summary>The court, in metres, or null: no spine, a house of one floor, by chance, or nowhere it fits.</summary>
        internal static RectInt? Plan(PlanContext c)
        {
            var spine = c.Spine;
            if (spine == null || c.Floors < 2) return null;
            if (c.Rng(Salt.LightCourt).NextDouble() >= Chance) return null;
            int W = c.Plan.NX / M, D = c.Plan.NZ / M;
            var shape = new BlockPlan { W = W, D = D, In = new bool[W, D] };
            for (int x = 0; x < W; x++)
                for (int z = 0; z < D; z++)
                    shape.In[x, z] = c.Footprint[x * M, z * M] && c.Footprint[x * M + 1, z * M] && c.Footprint[x * M, z * M + 1] && c.Footprint[x * M + 1, z * M + 1];
            var dist = BlockPlanner.Distances(shape);
            // what it may not take: the lobby, every floor's stair halls, the lifts, a metre round them; the spine's way
            var taken = new bool[W, D];
            void Take(RectInt cells, int grow)
            {
                for (int x = cells.xMin / M - grow; x < Mathf.CeilToInt(cells.xMax / (float)M) + grow; x++)
                    for (int z = cells.yMin / M - grow; z < Mathf.CeilToInt(cells.yMax / (float)M) + grow; z++)
                        if (x >= 0 && z >= 0 && x < W && z < D) taken[x, z] = true;
            }
            Take(c.Lobby, 1);
            foreach (var h in c.Halls) Take(h.hall, 1);
            foreach (var core in c.LiftCores) Take(core.All, 1);
            // (the corridor band round each point of the spine: metres p−1 … p+1, as CorridorNetwork.Carve draws it)
            var main = new HashSet<(Vector2Int, Vector2Int)>();
            foreach (var (a, b, trunk) in spine.Edges)
            {
                if (trunk) { main.Add((a, b)); main.Add((b, a)); }
                foreach (var p in new[] { a, b })
                    for (int x = p.x - 1; x <= p.x + 1; x++)
                        for (int z = p.y - 1; z <= p.y + 1; z++)
                            if (x >= 0 && z >= 0 && x < W && z < D) taken[x, z] = true;
            }
            int behind = Behind;
            bool Fits(RectInt q)
            {
                if (q.xMin < 0 || q.yMin < 0 || q.xMax > W || q.yMax > D) return false;
                for (int x = q.xMin; x < q.xMax; x++)
                    for (int z = q.yMin; z < q.yMax; z++)
                        if (!shape.In[x, z] || taken[x, z] || dist[x, z] <= behind) return false;
                return true;
            }
            // the trunk along the whole side it faces (a step of the trunk at every metre of it)
            bool Along(Vector2Int from, Vector2Int step, int length)
            {
                for (int k = 0; k < length; k++) if (!main.Contains((from + step * k, from + step * (k + 1)))) return false;
                return true;
            }
            var centre = new Vector2(W / 2f, D / 2f);
            RectInt? best = null;
            float bs = float.MinValue;
            // rooms behind it first; else against the facade (a tall room its windows light)
            for (int pass = 0; pass < 2; pass++, behind = 0)
            foreach (int length in Lengths)
                foreach (int depth in Depths)
                {
                    if (depth > length) continue;
                    foreach (var (a, b, trunk) in spine.Edges)
                    {
                        if (!trunk) continue;
                        bool alongX = a.y == b.y;
                        var step = alongX ? Vector2Int.right : Vector2Int.up;
                        var p = alongX ? new Vector2Int(Mathf.Min(a.x, b.x), a.y) : new Vector2Int(a.x, Mathf.Min(a.y, b.y));
                        if (!Along(p, step, length)) continue;
                        // either side: past the corridor's band (the far side two metres off the line, the near one a metre)
                        var sides = alongX
                            ? new[] { new RectInt(p.x, p.y + 2, length, depth), new RectInt(p.x, p.y - 1 - depth, length, depth) }
                            : new[] { new RectInt(p.x + 2, p.y, depth, length), new RectInt(p.x - 1 - depth, p.y, depth, length) };
                        foreach (var q in sides)
                        {
                            if (!Fits(q)) continue;
                            float s = length * depth - (q.center - centre).magnitude * 2f;
                            if (s > bs) { bs = s; best = q; }
                        }
                    }
                    if (best != null) return best;
                }
            return null;
        }
    }
}
