using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// One cell of a thing in a grid: a dark pane in its type's colour with a thin rim. The rim stands only where the thing ends,
    /// so its cells read as one piece of cloth with one outline, not as tiles.
    /// </summary>
    public class InventoryBlockView : MonoBehaviour
    {
        [SerializeField] internal RectTransform Rect;
        [SerializeField] internal Image Border;
        [SerializeField] internal Image Core;

        /// <summary>How far the thing's outline stands off its cells' edges, and how thick the rim is (canvas units).</summary>
        const float Off = 1.5f, Rim = 1.5f;
        /// <summary>How bright the rim and the pane are against the type's colour.</summary>
        const float RimTone = 0.85f, PaneTone = 0.34f;

        /// <summary>Lays the block on <paramref name="cell"/> of a thing that takes <paramref name="all"/> and starts at <paramref name="origin"/> of a grid of <paramref name="size"/> cells.</summary>
        internal void Set(Vector2Int cell, Vector2Int origin, float size, IReadOnlyList<Vector2Int> all, Color color, float alpha)
        {
            float left = Taken(all, cell.x - 1, cell.y) ? 0f : 1f, right = Taken(all, cell.x + 1, cell.y) ? 0f : 1f;
            float top = Taken(all, cell.x, cell.y - 1) ? 0f : 1f, bottom = Taken(all, cell.x, cell.y + 1) ? 0f : 1f;
            Rect.anchoredPosition = new Vector2((origin.x + cell.x) * size + left * Off, -((origin.y + cell.y) * size + top * Off));
            Rect.sizeDelta = new Vector2(size - (left + right) * Off, size - (top + bottom) * Off);
            var core = Core.rectTransform;
            core.offsetMin = new Vector2(left * Rim, bottom * Rim);
            core.offsetMax = new Vector2(-right * Rim, -top * Rim);
            Border.color = Tone(color, RimTone, alpha);
            Core.color = Tone(color, PaneTone, alpha);
        }

        static bool Taken(IReadOnlyList<Vector2Int> cells, int x, int y)
        {
            for (int i = 0; i < cells.Count; i++) if (cells[i].x == x && cells[i].y == y) return true;
            return false;
        }

        static Color Tone(Color c, float k, float alpha) => new(c.r * k, c.g * k, c.b * k, alpha);
    }
}
