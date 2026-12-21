using UnityEngine;

namespace Stealth.Items
{
    /// <summary>How every thing looks: its model in the world and its picture in the backpack (both in the order of ItemCatalog.Shapes).</summary>
    [CreateAssetMenu(menuName = "Stealth/Item Visuals")]
    public class ItemVisuals : ScriptableObject
    {
        [Tooltip("Each thing's model, lying along X, centred, on the floor (empty: the old pieces nobody hands out).")]
        [SerializeField] internal GameObject[] Models;
        [Tooltip("Pictures drawn over an item's cells in the backpack and the stash (real items: the shovel); null = cells only. " +
                 "The picture is the size of the shape's cells in its base turn (Tools/Blender/item_icons.py).")]
        public Sprite[] Icons;

        /// <summary>The model of a thing (<see cref="ItemModel"/> shows it); null for no such thing.</summary>
        public GameObject Model(int shape) => Models != null && shape >= 0 && shape < Models.Length ? Models[shape] : null;
    }
}
