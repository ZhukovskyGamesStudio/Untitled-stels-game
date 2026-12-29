using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The sheet the goo on the floor is drawn on (pure: lists for a mesh). Every spot with goo on or beside it is four quads
    /// on its floor, and between a step and the one under it hangs one more, so that the goo runs over the edge. A vertex
    /// carries how deep the goo is there and which way it deepens, now and a step of <see cref="GooFlow"/> ago: between the
    /// steps the shader (Stealth/Goo) glides from one to the other, and makes the round edge, the lumps and the shine by itself.
    /// </summary>
    public sealed class GooMesh
    {
        /// <summary>
        /// Over a storey's slab, metres (a bare step: <see cref="Out"/>): over the room's floor finish, its thresholds and its stains, all of which lie on the slab
        /// (under them the goo is not seen at all), and under the live floor's glow.
        /// </summary>
        internal const float Lift = 0.027f;
        /// <summary>Off a step's face and its tread, so the two do not flicker; and how far a sheet reaches over the edge of a step, metres.</summary>
        const float Out = 0.003f, Nose = 0.006f;

        public readonly List<Vector3> Places = new();
        public readonly List<Vector3> Normals = new();
        /// <summary>The way the sheet's own first axis runs (its second: the normal × this, times w).</summary>
        public readonly List<Vector4> Tangents = new();
        /// <summary>Where it is on its sheet, metres.</summary>
        public readonly List<Vector2> Sheet = new();
        /// <summary>Depth, how it grows along the two axes (metres a metre), now and before.</summary>
        public readonly List<Vector4> Now = new(), Before = new();
        public readonly List<int> Triangles = new();

        readonly HashSet<int> m_Shown = new();
        readonly float[,] m_Near = new float[3, 3];

        public void Build(GooFlow flow)
        {
            Places.Clear();
            Normals.Clear();
            Tangents.Clear();
            Sheet.Clear();
            Now.Clear();
            Before.Clear();
            Triangles.Clear();
            m_Shown.Clear();
            var ground = flow.Ground;
            for (int n = 0; n < flow.Wet.Count; n++)
            {
                int s = flow.Wet[n];
                m_Shown.Add(s);
                foreach (var way in ground.Ways(s))
                {
                    if (!Level(ground, s, way.To)) continue;
                    m_Shown.Add(way.To);
                    foreach (var on in ground.Ways(way.To))
                        if (on.Side >> 1 != way.Side >> 1 && Level(ground, way.To, on.To)) m_Shown.Add(on.To);
                }
            }
            foreach (int s in m_Shown) Lay(flow, s);
        }

        static float LiftOf(GooGround ground, int s) => ground.OnStair(s) ? Out : Lift;

        static bool Level(GooGround ground, int a, int b) => Mathf.Abs(ground[a].Y - ground[b].Y) < GooGround.Level;

        /// <summary>The level spot beside this one, −1 none.</summary>
        static int Beside(GooGround ground, int s, int side)
        {
            foreach (var way in ground.Ways(s)) if (way.Side == side && Level(ground, s, way.To)) return way.To;
            return -1;
        }

        void Lay(GooFlow flow, int s)
        {
            var ground = flow.Ground;
            var spot = ground[s];
            int px = Beside(ground, s, 0), mx = Beside(ground, s, 1), pz = Beside(ground, s, 2), mz = Beside(ground, s, 3);
            int Corner(int a, int sideA, int b, int sideB)
            {
                int c = a >= 0 ? Beside(ground, a, sideB) : -1;
                return c >= 0 ? c : b >= 0 ? Beside(ground, b, sideA) : -1;
            }
            int pp = Corner(px, 0, pz, 2), pm = Corner(px, 0, mz, 3), mp = Corner(mx, 1, pz, 2), mm = Corner(mx, 1, mz, 3);
            int first = Places.Count;
            // over an edge it hangs out a little, to meet the sheet that goes down from there
            Rect area = spot.Area;
            foreach (var way in ground.Ways(s))
            {
                if (spot.Y - ground[way.To].Y < GooGround.Level) continue;
                if (way.Side == 0) area.xMax = spot.Area.xMax + Nose;
                if (way.Side == 1) area.xMin = spot.Area.xMin - Nose;
                if (way.Side == 2) area.yMax = spot.Area.yMax + Nose;
                if (way.Side == 3) area.yMin = spot.Area.yMin - Nose;
            }
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    float x = Mathf.Lerp(area.xMin, area.xMax, i * 0.5f), z = Mathf.Lerp(area.yMin, area.yMax, j * 0.5f);
                    Put(new Vector3(x, spot.Y + LiftOf(ground, s), z), Vector3.up, new Vector4(1f, 0f, 0f, -1f), new Vector2(x, z));
                }
            for (int time = 0; time < 2; time++)
            {
                float own = time == 0 ? flow.Depth(s) : flow.DepthBefore(s);
                float Of(int n, float a, float b) => n >= 0 ? (time == 0 ? flow.Depth(n) : flow.DepthBefore(n)) : (a + b) * 0.5f;
                // (where there is a wall it is as deep as before it: the goo goes up to the wall)
                float e = Of(px, own, own), w = Of(mx, own, own), n_ = Of(pz, own, own), o = Of(mz, own, own);
                m_Near[1, 1] = own;
                m_Near[2, 1] = e;
                m_Near[0, 1] = w;
                m_Near[1, 2] = n_;
                m_Near[1, 0] = o;
                m_Near[2, 2] = Of(pp, e, n_);
                m_Near[2, 0] = Of(pm, e, o);
                m_Near[0, 2] = Of(mp, w, n_);
                m_Near[0, 0] = Of(mm, w, o);
                var into = time == 0 ? Now : Before;
                for (int j = 0; j < 3; j++)
                    for (int i = 0; i < 3; i++) into.Add(Smooth(i - 1, j - 1, spot.Area.width, spot.Area.height));
            }
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++) Quad(first + j * 3 + i, first + (j + 1) * 3 + i, first + (j + 1) * 3 + i + 1, first + j * 3 + i + 1);

            foreach (var way in ground.Ways(s))
                if (spot.Y - ground[way.To].Y >= GooGround.Level) Hang(flow, s, way);
        }

        /// <summary>
        /// How deep it is, and its slope, at a corner (both ±1), at the middle of a side or of the spot (0): a smooth surface
        /// over the spots' own depths, the same from whichever of them it is asked.
        /// </summary>
        Vector4 Smooth(int i, int j, float wide, float deep)
        {
            float At(int a, int b) => m_Near[a + 1, b + 1];
            float h, dx, dz;
            if (i == 0 && j == 0)
            {
                h = 0.5f * At(0, 0) + 0.125f * (At(1, 0) + At(-1, 0) + At(0, 1) + At(0, -1));
                dx = (At(1, 0) - At(-1, 0)) * 0.5f;
                dz = (At(0, 1) - At(0, -1)) * 0.5f;
            }
            else if (j == 0)
            {
                h = (At(0, 0) + At(i, 0)) * 0.5f;
                dx = (At(i, 0) - At(0, 0)) * i;
                dz = (At(0, 1) + At(i, 1) - At(0, -1) - At(i, -1)) * 0.25f;
            }
            else if (i == 0)
            {
                h = (At(0, 0) + At(0, j)) * 0.5f;
                dz = (At(0, j) - At(0, 0)) * j;
                dx = (At(1, 0) + At(1, j) - At(-1, 0) - At(-1, j)) * 0.25f;
            }
            else
            {
                h = (At(0, 0) + At(i, 0) + At(0, j) + At(i, j)) * 0.25f;
                dx = (At(i, 0) + At(i, j) - At(0, 0) - At(0, j)) * 0.5f * i;
                dz = (At(0, j) + At(i, j) - At(0, 0) - At(i, 0)) * 0.5f * j;
            }
            return new Vector4(h, dx / wide, dz / deep, 0f);
        }

        /// <summary>What runs down from the edge of a spot onto a lower one.</summary>
        void Hang(GooFlow flow, int s, in GooWay way)
        {
            var ground = flow.Ground;
            // how deep it stands over its edge and at its foot: in the middle, and at either end halfway to the spot beside it
            // there, so that the sheets of a whole step are one
            int low = way.Side < 2 ? 3 : 1, high = way.Side < 2 ? 2 : 0;
            int before = Beside(ground, s, low), after = Beside(ground, s, high);
            Vector4 mine = Hung(flow, s, way.To), least = mine, most = mine;
            if (before >= 0) least = (mine + Hung(flow, before, Beside(ground, way.To, low))) * 0.5f;
            if (after >= 0) most = (mine + Hung(flow, after, Beside(ground, way.To, high))) * 0.5f;
            if (Dry(mine) && Dry(least) && Dry(most)) return;
            Rect a = ground[s].Area, b = ground[way.To].Area;
            bool alongZ = way.Side < 2;
            float sign = way.Side % 2 == 0 ? 1f : -1f;
            float from = alongZ ? Mathf.Max(a.yMin, b.yMin) : Mathf.Max(a.xMin, b.xMin), to = alongZ ? Mathf.Min(a.yMax, b.yMax) : Mathf.Min(a.xMax, b.xMax);
            if (to - from < 0.01f) return;
            float edge = way.Side switch { 0 => a.xMax, 1 => a.xMin, 2 => a.yMax, _ => a.yMin } + sign * Out;
            var normal = alongZ ? new Vector3(sign, 0f, 0f) : new Vector3(0f, 0f, sign);
            // (its second axis runs up, whichever way it looks)
            var along = Vector3.Cross(Vector3.up, normal);
            int first = Places.Count;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 3; i++)
                {
                    int at = Vector3.Dot(along, alongZ ? Vector3.forward : Vector3.right) > 0f ? i : 2 - i;
                    float t = Mathf.Lerp(from, to, at * 0.5f);
                    var deep = at == 0 ? least : at == 1 ? mine : most;
                    float y = j == 0 ? ground[way.To].Y : ground[s].Y + LiftOf(ground, s) + Out;
                    Put(alongZ ? new Vector3(edge, y, t) : new Vector3(t, y, edge), normal, new Vector4(along.x, along.y, along.z, 1f), new Vector2(Vector3.Dot(along, new Vector3(t, 0f, t)), y));
                    Now.Add(new Vector4(j == 0 ? deep.y : deep.x, 0f, 0f, 1f));
                    Before.Add(new Vector4(j == 0 ? deep.w : deep.z, 0f, 0f, 1f));
                }
            Quad(first, first + 1, first + 4, first + 3);
            Quad(first + 1, first + 2, first + 5, first + 4);
        }

        /// <summary>How deep the goo is that hangs from a spot onto a lower one (−1: none there): over the edge, at the foot; the same before.</summary>
        static Vector4 Hung(GooFlow flow, int s, int to)
        {
            float top = Mathf.Min(flow.Depth(s), GooFlow.Stick), topWas = Mathf.Min(flow.DepthBefore(s), GooFlow.Stick);
            return to < 0 ? new Vector4(top, 0f, topWas, 0f) : new Vector4(top, Mathf.Min(flow.Depth(to), top), topWas, Mathf.Min(flow.DepthBefore(to), topWas));
        }

        /// <summary>Nothing of it hangs: too thin to go over the edge, and none at the foot.</summary>
        static bool Dry(Vector4 hung) => hung.x <= GooFlow.StickOnEdge && hung.z <= GooFlow.StickOnEdge && hung.y <= 0f && hung.w <= 0f;

        void Put(Vector3 at, Vector3 normal, Vector4 tangent, Vector2 sheet)
        {
            Places.Add(at);
            Normals.Add(normal);
            Tangents.Add(tangent);
            Sheet.Add(sheet);
        }

        void Quad(int a, int b, int c, int d)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
            Triangles.Add(a);
            Triangles.Add(c);
            Triangles.Add(d);
        }
    }
}
