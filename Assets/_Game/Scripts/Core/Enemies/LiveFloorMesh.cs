using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The sheet a floor of sensors is drawn on (pure: lists for a mesh): a fine grid over the room's floor whose vertices know how
    /// far the nearest wall or piece of furniture is (the light strip runs along them), and three thin veils over it for the mist.
    /// </summary>
    public sealed class LiveFloorMesh
    {
        /// <summary>Over the floor's stains and thresholds, metres.</summary>
        const float Lift = 0.03f;
        const float Step = HousePlan.Res / 4f, VeilStep = HousePlan.Res;
        static readonly float[] s_Veils = { 0.09f, 0.16f, 0.25f };

        /// <summary>In the world.</summary>
        public readonly List<Vector3> Places = new();
        /// <summary>x: metres to the nearest edge; y: the veil's height over the floor, 0 the floor itself.</summary>
        public readonly List<Vector2> Edge = new();
        public readonly List<int> Triangles = new();

        readonly List<(Vector2 a, Vector2 b)> m_Walls = new();
        readonly List<Rect> m_Things = new();

        LiveFloorMesh() { }

        public static LiveFloorMesh Of(LevelLayout l, PlanRoom room)
        {
            var made = new LiveFloorMesh();
            var plan = l.Plan;
            int f = room.Floor;
            float y = LevelLayout.FloorY(f);
            var cells = new List<Vector2Int>();
            int x0 = Mathf.FloorToInt(room.Bounds.xMin / HousePlan.Res), x1 = Mathf.CeilToInt(room.Bounds.xMax / HousePlan.Res);
            int z0 = Mathf.FloorToInt(room.Bounds.yMin / HousePlan.Res), z1 = Mathf.CeilToInt(room.Bounds.yMax / HousePlan.Res);
            bool In(int x, int z) => plan.KindAt(f, x, z) == CellKind.Room && plan.IdAt(f, x, z) == room.Id;
            for (int x = x0; x < x1; x++)
                for (int z = z0; z < z1; z++)
                {
                    if (!In(x, z)) continue;
                    cells.Add(new Vector2Int(x, z));
                    Vector2 a = new Vector2(x, z) * HousePlan.Res, b = a + Vector2.one * HousePlan.Res;
                    if (!In(x - 1, z)) made.m_Walls.Add((a, new Vector2(a.x, b.y)));
                    if (!In(x + 1, z)) made.m_Walls.Add((new Vector2(b.x, a.y), b));
                    if (!In(x, z - 1)) made.m_Walls.Add((a, new Vector2(b.x, a.y)));
                    if (!In(x, z + 1)) made.m_Walls.Add((new Vector2(a.x, b.y), b));
                }
            made.m_Walls.AddRange(room.Shaped);
            foreach (var p in l.Props)
                if (Mathf.Abs(p.Position.y - y) < 0.3f && !PropFootprints.Hung.Contains(p.Kind) && p.Kind != PropKind.AreaRug && plan.RoomAt(p.Position + Vector3.up * 0.3f) == room)
                    made.m_Things.Add(PropFootprints.FootAt(p.Kind, p.Position, p.RotationY));
            made.Build(cells, y);
            return made;
        }

        /// <summary>A bare square of floor (no house round it).</summary>
        public static LiveFloorMesh Of(Rect area, float y)
        {
            var made = new LiveFloorMesh();
            var cells = new List<Vector2Int>();
            int x0 = Mathf.RoundToInt(area.xMin / HousePlan.Res), x1 = Mathf.RoundToInt(area.xMax / HousePlan.Res);
            int z0 = Mathf.RoundToInt(area.yMin / HousePlan.Res), z1 = Mathf.RoundToInt(area.yMax / HousePlan.Res);
            for (int x = x0; x < x1; x++) for (int z = z0; z < z1; z++) cells.Add(new Vector2Int(x, z));
            Vector2 a = new Vector2(x0, z0) * HousePlan.Res, b = new Vector2(x1, z1) * HousePlan.Res;
            made.m_Walls.Add((a, new Vector2(a.x, b.y)));
            made.m_Walls.Add((new Vector2(b.x, a.y), b));
            made.m_Walls.Add((a, new Vector2(b.x, a.y)));
            made.m_Walls.Add((new Vector2(a.x, b.y), b));
            made.Build(cells, y);
            return made;
        }

        void Build(List<Vector2Int> cells, float y)
        {
            Grid(cells, Step, y + Lift, 0f);
            foreach (float veil in s_Veils) Grid(cells, VeilStep, y + veil, veil);
        }

        void Grid(List<Vector2Int> cells, float step, float y, float veil)
        {
            int per = Mathf.RoundToInt(HousePlan.Res / step);
            var made = new Dictionary<Vector2Int, int>();
            int At(int x, int z)
            {
                var key = new Vector2Int(x, z);
                if (made.TryGetValue(key, out int v)) return v;
                var p = new Vector2(x, z) * step;
                made[key] = v = Places.Count;
                Places.Add(new Vector3(p.x, y, p.y));
                Edge.Add(new Vector2(ToEdge(p), veil));
                return v;
            }
            foreach (var c in cells)
                for (int i = 0; i < per; i++)
                    for (int j = 0; j < per; j++)
                    {
                        int x = c.x * per + i, z = c.y * per + j;
                        int a = At(x, z), b = At(x, z + 1), d = At(x + 1, z + 1), e = At(x + 1, z);
                        Triangles.Add(a); Triangles.Add(b); Triangles.Add(d);
                        Triangles.Add(a); Triangles.Add(d); Triangles.Add(e);
                    }
        }

        /// <summary>Metres to the nearest wall's face or piece of furniture; inside one it is negative.</summary>
        internal float ToEdge(Vector2 p)
        {
            float best = 4f;
            foreach (var (a, b) in m_Walls)
            {
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t) - LevelMetrics.WallThickness / 2f);
            }
            foreach (var r in m_Things)
            {
                float dx = Mathf.Max(r.xMin - p.x, p.x - r.xMax), dz = Mathf.Max(r.yMin - p.y, p.y - r.yMax);
                best = Mathf.Min(best, dx > 0f && dz > 0f ? Mathf.Sqrt(dx * dx + dz * dz) : Mathf.Max(dx, dz));
            }
            return best;
        }
    }
}
