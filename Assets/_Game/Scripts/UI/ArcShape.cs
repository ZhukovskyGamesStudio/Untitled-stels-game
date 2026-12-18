using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// A thin arc of a circle round its rect's pivot, drawn as a UI mesh (not a stretched picture: crisp at any screen size):
    /// <see cref="Span"/> degrees about straight up, <see cref="Thickness"/> wide at <see cref="Radius"/>, its edges feathered
    /// over <see cref="Feather"/> and its ends fading out (the user, 2026-12-18: the old picture arc was big, jagged and blocky).
    /// </summary>
    public class ArcShape : MaskableGraphic
    {
        [Tooltip("The arc's middle line from the centre, reference pixels.")]
        [SerializeField] internal float Radius = 48f;
        [Tooltip("How wide the solid band is, reference pixels.")]
        [SerializeField] internal float Thickness = 3.5f;
        [Tooltip("How far the edges fade out on each side, reference pixels.")]
        [SerializeField] internal float Feather = 1.2f;
        [Tooltip("How much of the circle it covers, degrees.")]
        [SerializeField] internal float Span = 40f;
        [Tooltip("The share of the span at each end over which the arc fades out.")]
        [SerializeField, Range(0f, 0.5f)] internal float EndFade = 0.3f;

        /// <summary>The points along the arc.</summary>
        const int Segments = 40;

        /// <summary>Sets the shape; the mesh is made again only if it changed.</summary>
        public void Shape(float radius, float span, float thickness)
        {
            if (Mathf.Approximately(radius, Radius) && Mathf.Approximately(span, Span) && Mathf.Approximately(thickness, Thickness)) return;
            Radius = radius;
            Span = span;
            Thickness = thickness;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float half = Thickness / 2f;
            // across the band, from the centre out: the inner feather, the solid band, the outer feather
            float[] rings = { Radius - half - Feather, Radius - half, Radius + half, Radius + half + Feather };
            float[] alphas = { 0f, 1f, 1f, 0f };
            var c = (Color32)color;
            for (int i = 0; i <= Segments; i++)
            {
                float t = i / (float)Segments;
                float a = Mathf.Deg2Rad * (90f + Span * (0.5f - t));
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float end = EndFade > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / EndFade) : 1f;
                for (int k = 0; k < rings.Length; k++)
                {
                    var v = c;
                    v.a = (byte)Mathf.RoundToInt(c.a * alphas[k] * end);
                    vh.AddVert(dir * rings[k], v, Vector4.zero);
                }
            }
            for (int i = 0; i < Segments; i++)
                for (int k = 0; k < rings.Length - 1; k++)
                {
                    int a0 = i * rings.Length + k, b0 = (i + 1) * rings.Length + k;
                    vh.AddTriangle(a0, b0, b0 + 1);
                    vh.AddTriangle(a0, b0 + 1, a0 + 1);
                }
        }
    }
}
