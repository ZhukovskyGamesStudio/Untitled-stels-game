using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// How far from the house's walls the open air is, storey by storey (pure; from the plan's cells): what the gas is drawn
    /// by (<see cref="GasView"/>). A forecourt between two wings, an inner yard and a roof terrace are outside the walls as
    /// the street is; by the house's bounding box they were inside it, and their gas hurt unseen.
    /// </summary>
    public sealed class OpenAir
    {
        /// <summary>The farthest distance kept, metres; the map reaches as far past the house, all of it beyond is this.</summary>
        public const float Reach = 16f;
        /// <summary>Most <see cref="Pockets"/> (the size of the shader's array).</summary>
        public const int MaxPockets = 8;
        /// <summary>A storey's air begins this far under its floor (as <see cref="LevelLayout.FloorOf"/> counts).</summary>
        public const float UnderFloor = 0.75f;

        const int Margin = (int)(Reach / HousePlan.Res);

        /// <summary>Open air within the house's bounding box: a rectangle on the ground that holds it, and the height it begins at.</summary>
        public readonly struct Pocket
        {
            public readonly Rect Area;
            public readonly float From;
            public Pocket(Rect area, float from) { Area = area; From = from; }
        }

        public readonly int NX, Floors, NZ;
        /// <summary>The corner of the map's first cell on the ground (x, z).</summary>
        public readonly Vector2 Origin = new(-Reach, -Reach);
        /// <summary>The distance from the nearest wall, 0…255 for 0…<see cref="Reach"/> (x, storey, z; 0 inside the house).</summary>
        public readonly byte[] Far;
        /// <summary>Every open cell within the bounding box lies in one of these.</summary>
        public readonly IReadOnlyList<Pocket> Pockets;

        public OpenAir(HousePlan plan)
        {
            NX = plan.NX + Margin * 2;
            NZ = plan.NZ + Margin * 2;
            Floors = plan.Floors;
            Far = new byte[NX * Floors * NZ];
            for (int f = 0; f < Floors; f++) Measure(plan, f);
            Pockets = FindPockets(plan);
        }

        static bool Outside(HousePlan plan, int f, int x, int z) => plan.KindAt(f, x, z) == CellKind.Outside;

        void Measure(HousePlan plan, int f)
        {
            // cells to the nearest one of the house along x, then the nearest over the rows around
            var along = new int[NX * NZ];
            for (int z = 0; z < NZ; z++)
            {
                int run = Margin + 1;
                for (int x = 0; x < NX; x++) along[z * NX + x] = run = Outside(plan, f, x - Margin, z - Margin) ? Mathf.Min(run + 1, Margin + 1) : 0;
                run = Margin + 1;
                for (int x = NX - 1; x >= 0; x--) along[z * NX + x] = run = Mathf.Min(run + 1, along[z * NX + x]);
            }
            for (int z = 0; z < NZ; z++)
                for (int x = 0; x < NX; x++)
                {
                    int least = along[z * NX + x];
                    least *= least;
                    for (int d = 1; d <= Margin && d * d < least; d++)
                    {
                        if (z >= d) { int a = along[(z - d) * NX + x]; least = Mathf.Min(least, a * a + d * d); }
                        if (z + d < NZ) { int a = along[(z + d) * NX + x]; least = Mathf.Min(least, a * a + d * d); }
                    }
                    // (from the cell's middle to the near side of the wall's cell)
                    float metres = least == 0 ? 0f : (Mathf.Sqrt(least) - 0.5f) * HousePlan.Res;
                    Far[(z * Floors + f) * NX + x] = (byte)Mathf.RoundToInt(Mathf.Clamp01(metres / Reach) * 255f);
                }
        }

        static List<Pocket> FindPockets(HousePlan plan)
        {
            // each cell by its lowest open storey (−1: under a roof on all of them); touching cells of one storey are a pocket
            var low = new int[plan.NX * plan.NZ];
            for (int z = 0; z < plan.NZ; z++)
                for (int x = 0; x < plan.NX; x++)
                {
                    int f = 0;
                    while (f < plan.Floors && !Outside(plan, f, x, z)) f++;
                    low[z * plan.NX + x] = f < plan.Floors ? f : -1;
                }
            var found = new List<(RectInt cells, int floor)>();
            var queue = new Queue<int>();
            for (int i = 0; i < low.Length; i++)
            {
                int f = low[i];
                if (f < 0) continue;
                int x0 = int.MaxValue, z0 = int.MaxValue, x1 = 0, z1 = 0;
                low[i] = -1;
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    int at = queue.Dequeue(), x = at % plan.NX, z = at / plan.NX;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x + 1);
                    z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z + 1);
                    if (x > 0) Visit(at - 1);
                    if (x < plan.NX - 1) Visit(at + 1);
                    if (z > 0) Visit(at - plan.NX);
                    if (z < plan.NZ - 1) Visit(at + plan.NX);
                }
                found.Add((new RectInt(x0, z0, x1 - x0, z1 - z0), f));

                void Visit(int to)
                {
                    if (low[to] != f) return;
                    low[to] = -1;
                    queue.Enqueue(to);
                }
            }
            // the biggest keep their own; those past the array's size share its last place
            found.Sort((a, b) => (b.cells.width * b.cells.height).CompareTo(a.cells.width * a.cells.height));
            var pockets = new List<Pocket>();
            foreach (var (cells, floor) in found)
            {
                var area = new Rect(cells.x * HousePlan.Res, cells.y * HousePlan.Res, cells.width * HousePlan.Res, cells.height * HousePlan.Res);
                float from = floor == 0 ? float.MinValue : LevelLayout.FloorY(floor) - UnderFloor;
                if (pockets.Count < MaxPockets) { pockets.Add(new Pocket(area, from)); continue; }
                var last = pockets[MaxPockets - 1];
                pockets[MaxPockets - 1] = new Pocket(Rect.MinMaxRect(
                    Mathf.Min(last.Area.xMin, area.xMin), Mathf.Min(last.Area.yMin, area.yMin),
                    Mathf.Max(last.Area.xMax, area.xMax), Mathf.Max(last.Area.yMax, area.yMax)), Mathf.Min(last.From, from));
            }
            return pockets;
        }

        /// <summary>Metres from the nearest wall at a point, 0 inside the house (between the cells' middles as the shader blends them).</summary>
        public float FarAt(Vector3 p)
        {
            int f = Mathf.Clamp(LevelLayout.FloorOf(p.y), 0, Floors - 1);
            float x = Mathf.Clamp((p.x - Origin.x) / HousePlan.Res - 0.5f, 0f, NX - 1), z = Mathf.Clamp((p.z - Origin.y) / HousePlan.Res - 0.5f, 0f, NZ - 1);
            int x0 = Mathf.Min((int)x, NX - 2), z0 = Mathf.Min((int)z, NZ - 2);
            float At(int cx, int cz) => Far[(cz * Floors + f) * NX + cx] / 255f * Reach;
            return Mathf.Lerp(Mathf.Lerp(At(x0, z0), At(x0 + 1, z0), x - x0), Mathf.Lerp(At(x0, z0 + 1), At(x0 + 1, z0 + 1), x - x0), z - z0);
        }
    }
}
