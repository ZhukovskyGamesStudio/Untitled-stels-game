using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What stands on the roof terraces (<see cref="PlanTerrace"/>; pure, from the house's seed): the building's plant — a
    /// row of condensers, vent stacks, a mast, a water tank on a big one — and the staff's bench and bin by the way out.
    /// The city's own roof models (<see cref="CityPlan"/>), solid to walk round: the doors, the fire ladder's head and a
    /// way between them stay clear.
    /// </summary>
    public static class TerraceDressing
    {
        public struct Piece
        {
            /// <summary>The model and where it stands, on the terrace's floor (world).</summary>
            public CityProp Prop { get; init; }
            /// <summary>What a body bumps into (world).</summary>
            public Bounds Solid { get; init; }
            /// <summary>The floor it takes (world x, z): the model with what sticks out of it.</summary>
            public Rect Foot { get; init; }
        }

        /// <summary>The paving over the slab, metres: a layer to look at, the slab is walked on.</summary>
        public const float Paving = 0.015f;
        /// <summary>Free round every door and the fire ladder's head, metres.</summary>
        public const float WayClear = 1.6f;
        /// <summary>From the railing and the walls, and between two pieces: a body passes.</summary>
        const float Margin = 0.35f, Between = 1f;
        const float Cell = 0.25f, Body = 0.45f;
        /// <summary>A piece for so many square metres.</summary>
        const float AreaPerPiece = 14f;

        static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        /// <summary>The terrace's floor in the world (x, z).</summary>
        public static Rect Floor(in PlanTerrace t) =>
            new(t.Cells.x * HousePlan.Res, t.Cells.y * HousePlan.Res, t.Cells.width * HousePlan.Res, t.Cells.height * HousePlan.Res);

        /// <summary>Where people come onto a terrace: its doors' thresholds and its fire ladder's head (world x, z).</summary>
        public static List<Vector2> Ways(HousePlan plan, in PlanTerrace t)
        {
            var ways = new List<Vector2>();
            foreach (var o in plan.Openings)
            {
                if (o.Wall < 0 || o.Wall >= plan.Walls.Count) continue;
                var w = plan.Walls[o.Wall];
                if (w.Floor != t.Floor) continue;
                var at = w.At(o.At);
                var n = new Vector2(-w.Dir.y, w.Dir.x) * (HousePlan.Res / 2f);
                if (t.Cells.Contains(HousePlan.CellOf(at + n))) ways.Add(at + n * 2f);
                else if (t.Cells.Contains(HousePlan.CellOf(at - n))) ways.Add(at - n * 2f);
            }
            foreach (var l in plan.FireLadders)
                if (l.Floor == t.Floor && t.Cells.Contains(HousePlan.CellOf(l.At - (Vector2)l.Out * 0.25f)))
                {
                    var path = l.Path();
                    ways.Add(new Vector2(path[3].x, path[3].z));
                }
            return ways;
        }

        public static List<Piece> Of(HousePlan plan, int seed)
        {
            var all = new List<Piece>();
            for (int i = 0; i < plan.Terraces.Count; i++)
                Dress(plan, plan.Terraces[i], new System.Random(LevelRandom.Mix(seed, Salt.TerraceDressing, i)), all);
            return all;
        }

        static void Dress(HousePlan plan, in PlanTerrace t, System.Random rng, List<Piece> all)
        {
            var floor = Floor(t);
            float y = LevelLayout.FloorY(t.Floor);
            var ways = Ways(plan, t);
            var mine = new List<Piece>();
            int want = Mathf.Clamp(Mathf.RoundToInt(floor.width * floor.height / AreaPerPiece), 2, 14);

            bool Put(CityPropKind kind, Vector2 at, bool alongZ, Vector2 foot, Vector3 solid)
            {
                if (alongZ) { foot = new Vector2(foot.y, foot.x); solid = new Vector3(solid.z, solid.y, solid.x); }
                var r = new Rect(at - foot / 2f, foot);
                if (r.xMin < floor.xMin + Margin || r.yMin < floor.yMin + Margin || r.xMax > floor.xMax - Margin || r.yMax > floor.yMax - Margin) return false;
                foreach (var w in ways) if (Distance(r, w) < WayClear) return false;
                foreach (var p in mine) if (Gap(p.Foot, r) < Between) return false;
                mine.Add(new Piece
                {
                    Prop = new CityProp(kind, new Vector3(at.x, y + Paving, at.y), (alongZ ? 90f : 0f) + rng.Next(2) * 180f, Vector3.one),
                    Solid = new Bounds(new Vector3(at.x, y + solid.y / 2f, at.y), solid),
                    Foot = r,
                });
                if (Walkable(floor, ways, mine)) return true;
                mine.RemoveAt(mine.Count - 1);
                return false;
            }

            Vector2 Spot() => new(Range(rng, floor.xMin, floor.xMax), Range(rng, floor.yMin, floor.yMax));

            // a tank on a big roof, first: it needs the most room
            if (floor.width * floor.height > 90f && rng.NextDouble() < 0.5)
                for (int k = 0; k < 12; k++)
                    if (Put(CityPropKind.WaterTank, Spot(), false, new Vector2(2.5f, 2.5f), new Vector3(2.2f, 3.6f, 2.2f))) break;
            // the condensers stand in a row, as they are set: along the longer side
            {
                bool alongZ = floor.height > floor.width;
                int row = Mathf.Clamp(want / 3, 1, 4);
                const float step = 2.6f;
                for (int k = 0; k < 12; k++)
                {
                    var at = Spot();
                    int stood = 0;
                    for (int i = 0; i < row; i++)
                        if (Put(CityPropKind.RoofAc, at + (alongZ ? Vector2.up : Vector2.right) * (i * step), alongZ, new Vector2(1.5f, 0.9f), new Vector3(1.4f, 1.02f, 0.9f))) stood++;
                    if (stood > 0) break;
                }
            }
            // where the staff come out for a smoke: a bench and a bin, the nearest free place to a door
            if (ways.Count > 0)
            {
                var door = ways[0];
                for (int k = 0; k < 24; k++)
                {
                    float a = Range(rng, 0f, 2f * Mathf.PI), far = Range(rng, WayClear + 0.4f, WayClear + 2.4f);
                    var at = door + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * far;
                    if (!Put(CityPropKind.Bench, at, rng.Next(2) == 0, new Vector2(1.8f, 0.6f), new Vector3(1.8f, 0.9f, 0.6f))) continue;
                    for (int j = 0; j < 12; j++)
                        if (Put(CityPropKind.Bin, at + new Vector2(Range(rng, -2.5f, 2.5f), Range(rng, -2.5f, 2.5f)), false, Vector2.one * 0.52f, new Vector3(0.52f, 1.05f, 0.52f))) break;
                    break;
                }
            }
            // the rest: vent stacks, now and then a condenser, one mast (its guys take room)
            bool mast = false;
            for (int k = 0; k < want * 6 && mine.Count < want; k++)
            {
                double roll = rng.NextDouble();
                if (roll < 0.2 && !mast && floor.width * floor.height > 40f)
                    mast = Put(CityPropKind.RoofMast, Spot(), false, new Vector2(3.4f, 3.4f), new Vector3(0.5f, 4f, 0.5f));
                else if (roll < 0.35)
                    Put(CityPropKind.RoofAc, Spot(), rng.Next(2) == 0, new Vector2(1.5f, 0.9f), new Vector3(1.4f, 1.02f, 0.9f));
                else
                    Put(CityPropKind.RoofVent, Spot(), false, Vector2.one * 0.64f, new Vector3(0.5f, 1.4f, 0.5f));
            }
            all.AddRange(mine);
        }

        /// <summary>Every way onto the terrace leads to every other one past what stands there, for a body <see cref="Body"/> metres in radius.</summary>
        internal static bool Walkable(Rect floor, List<Vector2> ways, List<Piece> pieces)
        {
            if (ways.Count < 2) return true;
            int nx = Mathf.Max(1, Mathf.RoundToInt(floor.width / Cell)), nz = Mathf.Max(1, Mathf.RoundToInt(floor.height / Cell));
            var shut = new bool[nx, nz];
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                {
                    var p = new Vector2(floor.xMin + (x + 0.5f) * Cell, floor.yMin + (z + 0.5f) * Cell);
                    foreach (var piece in pieces)
                        if (Distance(piece.Foot, p) < Body) { shut[x, z] = true; break; }
                }
            Vector2Int At(Vector2 p) => new(Mathf.Clamp((int)((p.x - floor.xMin) / Cell), 0, nx - 1), Mathf.Clamp((int)((p.y - floor.yMin) / Cell), 0, nz - 1));
            var open = new Queue<Vector2Int>();
            var from = At(ways[0]);
            if (shut[from.x, from.y]) return false;
            open.Enqueue(from);
            var seen = new bool[nx, nz];
            seen[from.x, from.y] = true;
            while (open.Count > 0)
            {
                var c = open.Dequeue();
                for (int i = 0; i < 4; i++)
                {
                    int x = c.x + (i == 0 ? 1 : i == 1 ? -1 : 0), z = c.y + (i == 2 ? 1 : i == 3 ? -1 : 0);
                    if (x < 0 || z < 0 || x >= nx || z >= nz || seen[x, z] || shut[x, z]) continue;
                    seen[x, z] = true;
                    open.Enqueue(new Vector2Int(x, z));
                }
            }
            foreach (var w in ways)
            {
                var c = At(w);
                if (!seen[c.x, c.y]) return false;
            }
            return true;
        }

        static float Distance(Rect r, Vector2 p) =>
            new Vector2(Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax), Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax)).magnitude;

        static float Gap(Rect a, Rect b) =>
            new Vector2(Mathf.Max(a.xMin - b.xMax, 0f, b.xMin - a.xMax), Mathf.Max(a.yMin - b.yMax, 0f, b.yMin - a.yMax)).magnitude;
    }
}
