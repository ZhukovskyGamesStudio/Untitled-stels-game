using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Items
{
    /// <summary>
    /// The face of a blueprint lying in the world (its model, Items/BlueprintModel): the pictures of the things its recipe
    /// takes, drawn on the sheet, and — last, in the bottom right place on a sticker of its rarity's colour — what it makes:
    /// a «?» until the team has made it this run, as on the blueprint in the backpack (<see cref="UI.BlueprintLayout"/>,
    /// InventoryUI.DrawBlueprint), so the two look the same.
    /// </summary>
    public class BlueprintSheet : MonoBehaviour
    {
        [Tooltip("The world-space canvas lying on the sheet's flat middle (its size is the room for the pictures).")]
        [SerializeField] internal RectTransform Face;
        [Tooltip("Picture slots, as many as a recipe can take; the unused ones are hidden.")]
        [SerializeField] internal Image[] Pictures;
        [Tooltip("The picture of what the recipe makes (the «?» while it is not known).")]
        [SerializeField] internal Image Result;
        [Tooltip("The sticker under the result, in the colour of the thing it makes.")]
        [SerializeField] internal Image ResultSticker;
        [Tooltip("The «?» (the backpack's InventoryUI.QuestionIcon).")]
        [SerializeField] internal Sprite Question;

        /// <summary>Gap between the pictures, the sticker's margin round the result and the largest a picture gets, in canvas units.</summary>
        const float Gap = 8f, Sticker = 5f, Most = 70f;

        /// <summary>
        /// Shows recipe <paramref name="recipe"/> with the backpack's item pictures <paramref name="icons"/>; what it makes
        /// shows only if <paramref name="known"/> (the team made it this run), a «?» otherwise.
        /// </summary>
        public void Show(int recipe, Sprite[] icons, bool known = false)
        {
            if (Face == null || Pictures == null) return;
            var r = CraftBook.Current.Get(recipe);
            int things = r == null ? 0 : Mathf.Min(r.Ingredients.Length, Pictures.Length);
            int n = r == null ? 0 : things + 1;
            var size = Face.rect.size;
            var (columns, rows, side) = UI.BlueprintLayout.Fit(n, size.x - 2f * Sticker, size.y - 2f * Sticker, Gap + Sticker, Most);
            float x0 = -(columns * side + (columns - 1) * Gap) / 2f, y0 = (rows * side + (rows - 1) * Gap) / 2f;
            Vector2 Centre(int i)
            {
                var place = UI.BlueprintLayout.Place(i, n, columns, rows);
                return new Vector2(x0 + place.x * (side + Gap) + side / 2f, y0 - place.y * (side + Gap) - side / 2f);
            }
            for (int i = 0; i < Pictures.Length; i++)
            {
                var img = Pictures[i];
                if (img == null) continue;
                var sprite = i < things && icons != null && r.Ingredients[i] < icons.Length ? icons[r.Ingredients[i]] : null;
                img.enabled = sprite != null;
                if (sprite == null) continue;
                img.sprite = sprite;
                img.rectTransform.sizeDelta = new Vector2(side, side);
                img.rectTransform.anchoredPosition = Centre(i);
            }
            bool any = r != null;
            if (ResultSticker != null)
            {
                ResultSticker.enabled = any;
                if (any)
                {
                    ResultSticker.color = ItemCatalog.RarityColor(r.Result);
                    ResultSticker.rectTransform.sizeDelta = new Vector2(side + 2f * Sticker, side + 2f * Sticker);
                    ResultSticker.rectTransform.anchoredPosition = Centre(n - 1);
                }
            }
            if (Result != null)
            {
                var sprite = !any ? null : known && icons != null && r.Result < icons.Length ? icons[r.Result] : Question;
                Result.enabled = sprite != null;
                if (sprite == null) return;
                Result.sprite = sprite;
                Result.rectTransform.sizeDelta = new Vector2(side, side);
                Result.rectTransform.anchoredPosition = Centre(n - 1);
            }
        }
    }
}
