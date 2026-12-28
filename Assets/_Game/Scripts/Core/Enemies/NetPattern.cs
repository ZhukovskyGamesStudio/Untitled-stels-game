using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How the drone's capture net is tied (pure, one for every net): knots on a square mesh cut to an eight-sided sheet, the
    /// cords between them, a thicker rope round the hem and lead weights on it. <see cref="NetSheet"/> moves it,
    /// <see cref="NetShape"/> draws it.
    /// </summary>
    public static class NetPattern
    {
        /// <summary>One side of a mesh, metres; the knots go this many meshes from the middle, and this many along both axes together.</summary>
        public const float Mesh = 0.18f;
        const int Reach = 10, Corner = 15;
        /// <summary>A lead weight hangs on every so many hem knots.</summary>
        const int WeightEvery = 5;

        /// <summary>A cord between two knots; <see cref="Hem"/>: the rope round the edge.</summary>
        public readonly struct Cord
        {
            public readonly int A, B;
            public readonly float Length;
            public readonly bool Hem;
            public Cord(int a, int b, float length, bool hem) => (A, B, Length, Hem) = (a, b, length, hem);
        }

        /// <summary>Each knot's place on the sheet laid flat, in meshes from its middle.</summary>
        public static readonly Vector2Int[] Knots;
        public static readonly Cord[] Cords;
        /// <summary>The hem's knots in order round the sheet, and those of them with a weight.</summary>
        public static readonly int[] Hem, Weights;
        /// <summary>The knot in the middle.</summary>
        public static readonly int Middle;
        /// <summary>From the middle to the hem along a mesh line, metres.</summary>
        public const float Radius = Reach * Mesh;

        static NetPattern()
        {
            var knots = new List<Vector2Int>();
            var at = new Dictionary<Vector2Int, int>();
            for (int x = -Reach; x <= Reach; x++)
                for (int y = -Reach; y <= Reach; y++)
                {
                    if (Mathf.Abs(x) + Mathf.Abs(y) > Corner) continue;
                    at[new Vector2Int(x, y)] = knots.Count;
                    knots.Add(new Vector2Int(x, y));
                }
            Knots = knots.ToArray();
            Middle = at[Vector2Int.zero];

            var hem = new List<int>();
            for (int i = 0; i < Knots.Length; i++)
            {
                int x = Mathf.Abs(Knots[i].x), y = Mathf.Abs(Knots[i].y);
                if (x == Reach || y == Reach || x + y == Corner) hem.Add(i);
            }
            hem.Sort((a, b) => Round(Knots[a]).CompareTo(Round(Knots[b])));
            Hem = hem.ToArray();
            var weights = new List<int>();
            for (int i = 0; i < Hem.Length; i += WeightEvery) weights.Add(Hem[i]);
            Weights = weights.ToArray();

            var cords = new List<Cord>();
            var edge = new HashSet<(int, int)>();
            for (int i = 0; i < Hem.Length; i++)
            {
                int a = Hem[i], b = Hem[(i + 1) % Hem.Length];
                edge.Add((Mathf.Min(a, b), Mathf.Max(a, b)));
                cords.Add(new Cord(a, b, ((Vector2)(Knots[a] - Knots[b])).magnitude * Mesh, true));
            }
            for (int i = 0; i < Knots.Length; i++)
                foreach (var to in new[] { Vector2Int.right, Vector2Int.up })
                    if (at.TryGetValue(Knots[i] + to, out int j) && !edge.Contains((Mathf.Min(i, j), Mathf.Max(i, j))))
                        cords.Add(new Cord(i, j, Mesh, false));
            Cords = cords.ToArray();
        }

        static float Round(Vector2Int k) => Mathf.Repeat(Mathf.Atan2(k.y, k.x), 2f * Mathf.PI);
    }
}
