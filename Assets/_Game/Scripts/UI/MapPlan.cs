using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// A floor's plan on the map as one graphic: every wall, door, room and piece of furniture of <see cref="MapSketch"/> is
    /// a quad of one mesh, built when the plan changes and not again. Each piece was a UI object of its own (~1,800 on a
    /// floor): waking them took 50–86 ms each time a map terminal's screens came on, while the plan itself never moves —
    /// only the icons over it do (<see cref="MapView"/>).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class MapPlan : MaskableGraphic
    {
        readonly List<(Vector2 min, Vector2 size, float angle, Color color)> m_Parts = new();

        /// <summary>The plan drawn anew: each rect at its place in map pixels, turned about its min corner, in its part's colour.</summary>
        public void Show(IReadOnlyList<MapRect> rects, float scale, IReadOnlyList<Color> colors)
        {
            m_Parts.Clear();
            foreach (var r in rects)
            {
                var size = r.Area.size * scale;
                // thin parts stay visible on a small map
                if (r.Part is MapPart.Wall or MapPart.Door or MapPart.Vent or MapPart.Railing) size = Vector2.Max(size, Vector2.one * 1.5f);
                m_Parts.Add((r.Area.min * scale, size, r.Angle, colors[(int)r.Part]));
            }
            Cover();
            SetVerticesDirty();
        }

        /// <summary>
        /// The graphic's rect round all it draws, the plan's origin (its pivot) staying where it is. A mask culls a graphic by
        /// its rect: an empty one at the house's corner took the whole plan off the tablet's map wherever that corner was out of view.
        /// </summary>
        void Cover()
        {
            var bounds = new Rect();
            for (int i = 0; i < m_Parts.Count; i++)
            {
                var (min, size, angle, _) = m_Parts[i];
                var turn = Quaternion.Euler(0f, 0f, angle);
                Vector2 x = turn * new Vector3(size.x, 0f, 0f), y = turn * new Vector3(0f, size.y, 0f);
                var low = min + Vector2.Min(Vector2.zero, x) + Vector2.Min(Vector2.zero, y);
                var high = min + Vector2.Max(Vector2.zero, x) + Vector2.Max(Vector2.zero, y);
                bounds = i == 0 ? Rect.MinMaxRect(low.x, low.y, high.x, high.y)
                    : Rect.MinMaxRect(Mathf.Min(bounds.xMin, low.x), Mathf.Min(bounds.yMin, low.y), Mathf.Max(bounds.xMax, high.x), Mathf.Max(bounds.yMax, high.y));
            }
            if (bounds.width <= 0f || bounds.height <= 0f) return; // (nothing drawn: nothing to cull)
            rectTransform.pivot = new Vector2(-bounds.xMin / bounds.width, -bounds.yMin / bounds.height);
            rectTransform.sizeDelta = bounds.size;
            rectTransform.anchoredPosition = Vector2.zero;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            foreach (var (min, size, angle, color) in m_Parts)
            {
                var turn = Quaternion.Euler(0f, 0f, angle);
                Vector2 x = turn * new Vector3(size.x, 0f, 0f), y = turn * new Vector3(0f, size.y, 0f);
                int i = vh.currentVertCount;
                vh.AddVert(min, color, Vector2.zero);
                vh.AddVert(min + y, color, Vector2.up);
                vh.AddVert(min + x + y, color, Vector2.one);
                vh.AddVert(min + x, color, Vector2.right);
                vh.AddTriangle(i, i + 1, i + 2);
                vh.AddTriangle(i + 2, i + 3, i);
            }
        }
    }
}
