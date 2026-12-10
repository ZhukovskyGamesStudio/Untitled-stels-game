using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// A pen's line through points, one mesh with soft edges (the safe's recorder): a solid core and a fade to nothing on
    /// both sides, so it stays smooth while it moves. The trace used to be 56 short rotated image strips — hard edges that
    /// crawled and flickered from frame to frame, and gaps and overlaps at every joint (play of P46, 2026-12-05).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class InkLine : MaskableGraphic
    {
        [Tooltip("The solid core's width, canvas units.")]
        [SerializeField] internal float Width = 2.2f;
        [Tooltip("The fade outside the core on each side, canvas units.")]
        [SerializeField] internal float Feather = 1f;

        readonly List<Vector2> m_Points = new();

        /// <summary>The line through these points (its rect's own space).</summary>
        public void SetPoints(List<Vector2> points)
        {
            m_Points.Clear();
            m_Points.AddRange(points);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            int n = m_Points.Count;
            if (n < 2) return;
            var solid = color;
            var clear = new Color(solid.r, solid.g, solid.b, 0f);
            float core = Width * 0.5f, outer = core + Mathf.Max(0f, Feather);
            for (int i = 0; i < n; i++)
            {
                var side = Side(i, out float stretch);
                var p = m_Points[i];
                vh.AddVert(p + side * (outer * stretch), clear, Vector2.zero);
                vh.AddVert(p + side * (core * stretch), solid, Vector2.zero);
                vh.AddVert(p - side * (core * stretch), solid, Vector2.zero);
                vh.AddVert(p - side * (outer * stretch), clear, Vector2.zero);
                if (i == 0) continue;
                int a = (i - 1) * 4, b = i * 4;
                for (int k = 0; k < 3; k++)
                {
                    vh.AddTriangle(a + k, b + k, b + k + 1);
                    vh.AddTriangle(a + k, b + k + 1, a + k + 1);
                }
            }
        }

        /// <summary>The joint's side direction (the mean of its two segments' normals) and how much it stretches there to keep the width.</summary>
        Vector2 Side(int i, out float stretch)
        {
            var a = Normal(Mathf.Max(0, i - 1), Mathf.Max(1, i));
            var b = Normal(Mathf.Min(i, m_Points.Count - 2), Mathf.Min(i + 1, m_Points.Count - 1));
            var mean = a + b;
            if (mean.sqrMagnitude < 1e-6f) { stretch = 1f; return a; }
            mean.Normalize();
            stretch = 1f / Mathf.Max(0.35f, Vector2.Dot(mean, a)); // (a sharp turn: no spike past three times the width)
            return mean;
        }

        Vector2 Normal(int from, int to)
        {
            var d = m_Points[to] - m_Points[from];
            return d.sqrMagnitude < 1e-8f ? Vector2.up : new Vector2(-d.y, d.x).normalized;
        }
    }
}
