using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// What a net looks like (pure): four-sided cords, a knot where they cross, a thicker hem and lead weights, written round
    /// the knots of a <see cref="NetSheet"/>. The faces and the texture never change, only the points move.
    /// </summary>
    public sealed class NetShape
    {
        /// <summary>Half the thickness of a cord, of the hem's rope and of a knot, metres; a weight's.</summary>
        const float CordR = 0.0032f, HemR = 0.0055f, KnotR = 0.0068f, WeightR = 0.021f, WeightHalf = 0.034f;
        const int Sides = 4, KnotPoints = 6, WeightSides = 8;
        /// <summary>The texture's bands across: twine, the other colour a few cords were mended with, the hem's rope, lead.</summary>
        static readonly Vector2[] Bands = { new(0f, 0.25f), new(0.25f, 0.5f), new(0.5f, 0.75f), new(0.76f, 0.99f) };
        /// <summary>One twist of the texture is this long on a cord, metres.</summary>
        const float Twist = 0.09f;
        static readonly float[] WeightAlong = { -1f, -0.62f, 0.62f, 1f }, WeightWide = { 0.35f, 1f, 1f, 0.35f };
        static readonly Vector3[] Octa = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        static readonly int[] OctaFaces = { 0, 4, 2, 0, 2, 5, 0, 5, 3, 0, 3, 4, 1, 2, 4, 1, 5, 2, 1, 3, 5, 1, 4, 3 };

        public readonly Vector3[] Points, Normals;
        readonly int m_KnotsAt, m_WeightsAt;

        public NetShape()
        {
            m_KnotsAt = NetPattern.Cords.Length * 2 * (Sides + 1);
            m_WeightsAt = m_KnotsAt + NetPattern.Knots.Length * KnotPoints;
            int n = m_WeightsAt + NetPattern.Weights.Length * WeightAlong.Length * (WeightSides + 1);
            Points = new Vector3[n];
            Normals = new Vector3[n];
        }

        /// <summary>A few cords are of another twine: mended (the same ones on every net).</summary>
        static bool Mended(int cord) => cord * 7919 % 61 < 4;

        /// <summary>The mesh as the asset builder saves it: a net laid flat.</summary>
        public static Mesh Build()
        {
            var shape = new NetShape();
            var flat = new Vector3[NetPattern.Knots.Length];
            for (int i = 0; i < flat.Length; i++) flat[i] = new Vector3(NetPattern.Knots[i].x, 0f, NetPattern.Knots[i].y) * NetPattern.Mesh;
            shape.Write(flat, null, Vector3.zero);
            var uv = new Vector2[shape.Points.Length];
            var faces = new System.Collections.Generic.List<int>();
            for (int c = 0; c < NetPattern.Cords.Length; c++)
            {
                var band = Bands[NetPattern.Cords[c].Hem ? 2 : Mended(c) ? 1 : 0];
                int at = c * 2 * (Sides + 1);
                for (int e = 0; e < 2; e++)
                    for (int s = 0; s <= Sides; s++)
                        uv[at + e * (Sides + 1) + s] = new Vector2(Mathf.Lerp(band.x, band.y, 0.04f + 0.92f * s / Sides), c * 0.37f + e * NetPattern.Cords[c].Length / Twist);
                for (int s = 0; s < Sides; s++) Quad(faces, at + s, at + s + 1, at + Sides + 1 + s, at + Sides + 2 + s);
            }
            for (int k = 0; k < NetPattern.Knots.Length; k++)
            {
                int at = shape.m_KnotsAt + k * KnotPoints;
                for (int p = 0; p < KnotPoints; p++) uv[at + p] = new Vector2(Mathf.Lerp(Bands[0].x, Bands[0].y, 0.2f + 0.12f * p), 0.13f * p + 0.21f * k);
                foreach (int f in OctaFaces) faces.Add(at + f);
            }
            for (int w = 0; w < NetPattern.Weights.Length; w++)
            {
                int at = shape.m_WeightsAt + w * WeightAlong.Length * (WeightSides + 1);
                for (int r = 0; r < WeightAlong.Length; r++)
                    for (int s = 0; s <= WeightSides; s++)
                        uv[at + r * (WeightSides + 1) + s] = new Vector2(Mathf.Lerp(Bands[3].x, Bands[3].y, (float)s / WeightSides), 0.5f + WeightAlong[r] * 0.35f + w * 0.31f);
                for (int r = 0; r + 1 < WeightAlong.Length; r++)
                    for (int s = 0; s < WeightSides; s++)
                        Quad(faces, at + r * (WeightSides + 1) + s, at + r * (WeightSides + 1) + s + 1, at + (r + 1) * (WeightSides + 1) + s, at + (r + 1) * (WeightSides + 1) + s + 1);
            }
            var mesh = new Mesh { name = "ThrownNet", vertices = shape.Points, normals = shape.Normals, uv = uv, triangles = faces.ToArray() };
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Quad(System.Collections.Generic.List<int> faces, int a, int b, int c, int d)
        {
            faces.Add(a); faces.Add(c); faces.Add(b);
            faces.Add(b); faces.Add(c); faces.Add(d);
        }

        /// <summary>The points and normals round the knots of <paramref name="sheet"/>, about <paramref name="origin"/>.</summary>
        public Bounds Write(NetSheet sheet, Vector3 origin) => Write(sheet.Knots, sheet, origin);

        Bounds Write(Vector3[] knots, NetSheet sheet, Vector3 origin)
        {
            for (int c = 0; c < NetPattern.Cords.Length; c++)
            {
                ref readonly var cord = ref NetPattern.Cords[c];
                Vector3 a = knots[cord.A] - origin, b = knots[cord.B] - origin;
                Across(b - a, out var x, out var y);
                float r = sheet != null && sheet.IsCut(c) ? 0f : cord.Hem ? HemR : CordR; // (a cut cord is drawn as nothing)
                int at = c * 2 * (Sides + 1);
                for (int s = 0; s <= Sides; s++)
                {
                    var n = s % 2 == 0 ? (s == 2 ? -x : x) : s == 1 ? y : -y;
                    Points[at + s] = a + n * r;
                    Points[at + Sides + 1 + s] = b + n * r;
                    Normals[at + s] = Normals[at + Sides + 1 + s] = n;
                }
            }
            Vector3 lo = knots[0] - origin, hi = lo;
            for (int k = 0; k < knots.Length; k++)
            {
                var p = knots[k] - origin;
                lo = Vector3.Min(lo, p);
                hi = Vector3.Max(hi, p);
                int at = m_KnotsAt + k * KnotPoints;
                for (int i = 0; i < KnotPoints; i++)
                {
                    Points[at + i] = p + Octa[i] * KnotR;
                    Normals[at + i] = Octa[i];
                }
            }
            for (int w = 0; w < NetPattern.Weights.Length; w++)
            {
                // threaded on the hem: it lies along it
                int hem = w * NetPattern.Hem.Length / NetPattern.Weights.Length;
                var along = knots[NetPattern.Hem[(hem + 1) % NetPattern.Hem.Length]] - knots[NetPattern.Hem[(hem + NetPattern.Hem.Length - 1) % NetPattern.Hem.Length]];
                Across(along, out var x, out var y);
                along = along.sqrMagnitude > 1e-10f ? along.normalized : Vector3.forward;
                var p = knots[NetPattern.Weights[w]] - origin;
                int at = m_WeightsAt + w * WeightAlong.Length * (WeightSides + 1);
                for (int r = 0; r < WeightAlong.Length; r++)
                    for (int s = 0; s <= WeightSides; s++)
                    {
                        float t = 2f * Mathf.PI * s / WeightSides;
                        var n = x * Mathf.Cos(t) + y * Mathf.Sin(t);
                        int i = at + r * (WeightSides + 1) + s;
                        Points[i] = p + n * (WeightR * WeightWide[r]) + along * (WeightHalf * WeightAlong[r]);
                        Normals[i] = (n + along * (r == 0 ? -0.9f : r == 3 ? 0.9f : 0f)).normalized;
                    }
            }
            var bounds = new Bounds();
            bounds.SetMinMax(lo - Vector3.one * 0.05f, hi + Vector3.one * 0.05f);
            return bounds;
        }

        static void Across(Vector3 along, out Vector3 x, out Vector3 y)
        {
            x = Vector3.Cross(along, Mathf.Abs(along.y) > 0.8f * along.magnitude ? Vector3.right : Vector3.up);
            float m = x.magnitude;
            x = m > 1e-8f ? x / m : Vector3.right;
            y = Vector3.Cross(x, along);
            m = y.magnitude;
            y = m > 1e-8f ? y / m : Vector3.up;
        }
    }
}
