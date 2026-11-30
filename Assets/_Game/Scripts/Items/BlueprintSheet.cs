using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Items
{
    /// <summary>
    /// The face of a blueprint lying in the world (its model, Items/BlueprintModel): the pictures of the things its recipe
    /// takes, drawn on the sheet, so a player sees what it is for before picking it up. The pictures are laid out like the
    /// blueprint in the backpack (<see cref="UI.BlueprintLayout"/>), without the thing it makes.
    /// </summary>
    public class BlueprintSheet : MonoBehaviour
    {
        [Tooltip("The world-space canvas lying on the sheet's flat middle (its size is the room for the pictures).")]
        public RectTransform Face;
        [Tooltip("Picture slots, as many as a recipe can take; the unused ones are hidden.")]
        public Image[] Pictures;

        /// <summary>Gap between the pictures and the largest a picture gets, in canvas units.</summary>
        const float Gap = 8f, Most = 70f;

        /// <summary>Shows the ingredients of recipe <paramref name="recipe"/> with the backpack's item pictures <paramref name="icons"/>.</summary>
        public void Show(int recipe, Sprite[] icons)
        {
            if (Face == null || Pictures == null) return;
            var r = CraftBook.Current.Get(recipe);
            int n = r == null ? 0 : Mathf.Min(r.Ingredients.Length, Pictures.Length);
            var size = Face.rect.size;
            var (columns, rows, side) = UI.BlueprintLayout.Fit(n, size.x, size.y, Gap, Most);
            float x0 = -(columns * side + (columns - 1) * Gap) / 2f, y0 = (rows * side + (rows - 1) * Gap) / 2f;
            for (int i = 0; i < Pictures.Length; i++)
            {
                var img = Pictures[i];
                if (img == null) continue;
                var sprite = i < n && icons != null && r.Ingredients[i] < icons.Length ? icons[r.Ingredients[i]] : null;
                img.enabled = sprite != null;
                if (sprite == null) continue;
                img.sprite = sprite;
                // the last row centred under the full ones
                int row = i / columns, inRow = row == rows - 1 ? n - row * columns : columns;
                float shift = (columns - inRow) * (side + Gap) / 2f;
                var rt = img.rectTransform;
                rt.sizeDelta = new Vector2(side, side);
                rt.anchoredPosition = new Vector2(x0 + shift + (i % columns) * (side + Gap) + side / 2f, y0 - row * (side + Gap) - side / 2f);
            }
        }
    }
}
