using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// A thing shown somewhere — on a floor, in a hand, in a robot's grip, in the car, on Linus's pack, on a counter: its one
    /// model (<see cref="ItemVisuals.Model"/>) under whoever shows it. The model stays while the thing is the same and is
    /// changed with it; a blueprint's sheet shows its recipe.
    /// </summary>
    public class ItemModel
    {
        // what it takes from the run (nothing known with no game)
        static bool InRun => Game.Run.Active;
        static Game.IRunView View => Game.Run.View;

        GameObject m_Prefab;

        /// <summary>The model now (null: nothing is shown).</summary>
        public GameObject Shown { get; private set; }

        /// <summary>
        /// Shows a thing of <paramref name="shape"/> (below zero: nothing) at <paramref name="parent"/>'s own place, dressed in
        /// the style; true when that is another model than before. <paramref name="color"/> — a blueprint's recipe.
        /// </summary>
        public bool Show(Transform parent, ItemVisuals visuals, int shape, int color = 0)
        {
            var prefab = visuals != null ? visuals.Model(shape) : null;
            bool same = prefab == m_Prefab && (prefab == null || Shown != null);
            if (!same)
            {
                Clear();
                m_Prefab = prefab;
                if (prefab != null)
                {
                    Shown = Object.Instantiate(prefab, parent, false);
                    Shown.name = prefab.name;
                    Shown.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    Level.VisualStyles.Dress(Shown);
                }
            }
            // what the recipe takes and a «?» for what it makes (or the thing, once the team has made it), as in the backpack
            if (shape == ItemCatalog.Blueprint && Shown != null && Shown.TryGetComponent(out BlueprintSheet sheet))
                sheet.Show(color, visuals.Icons, InRun && BenchRules.IsKnown(View.KnownRecipes, color));
            return !same;
        }

        public void Clear()
        {
            m_Prefab = null;
            if (Shown == null) return;
            Shown.SetActive(false); // (gone at the end of the frame: not to be measured or lit with the next one till then)
            if (Application.isPlaying) Object.Destroy(Shown); else Object.DestroyImmediate(Shown);
            Shown = null;
        }
    }
}
