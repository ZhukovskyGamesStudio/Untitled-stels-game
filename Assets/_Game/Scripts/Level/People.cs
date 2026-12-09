using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// People who are not players — the hostage in its cage, the residents of the camp of survivors: a person of the character
    /// editor (<see cref="HumanLook"/>) on the rigged human of its template, dressed from the style's wardrobe like a player's
    /// character and painted in a slot's colours.
    /// </summary>
    public static class People
    {
        /// <summary>A person with <paramref name="look"/> under <paramref name="parent"/> (at its origin), or null without a rig in the style.</summary>
        public static HumanRig Make(HumanLook look, Transform parent, int slot)
        {
            var person = HumanLookRules.PersonOf(look, 0);
            var prefab = VisualStyles.PlayerRigFor(person);
            if (prefab == null || parent == null) return null;
            var go = Object.Instantiate(prefab, parent);
            go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            var rig = go.GetComponent<HumanRig>();
            if (go.TryGetComponent<HumanWardrobe>(out var wardrobe))
            {
                wardrobe.Dress(HumanLookRules.Outfit(look, VisualStyles.OutfitFor(person)), VisualStyles.Wardrobe);
                wardrobe.WearHair(HumanLookRules.HairItem(look), VisualStyles.Wardrobe);
            }
            PlayerPaint.Paint(go.transform, slot, PlayerLooks.ClothesColor(wardrobe != null ? wardrobe.ItemIn("top") : HumanLookRules.WornIn(look, 0, null)));
            if (rig != null) rig.ApplyLook(look);
            return rig;
        }
    }
}
