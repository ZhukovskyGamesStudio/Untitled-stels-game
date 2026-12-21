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
            SetVerticesDirty();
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
