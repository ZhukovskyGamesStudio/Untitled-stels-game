using Stealth.Items;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>A thing in a person's hand for the picture tools, held as the game holds it: its model by its baked grip (Data/HeldGrips).</summary>
    public static class HeldProp
    {
        /// <summary>
        /// Puts a thing of <paramref name="shape"/> in the rig's right hand (pose it after that with <c>holding: true</c>). With
        /// an <paramref name="anchor"/> — the person's own view: the anchor hangs under its eyes; without one — as others see
        /// it: an anchor is made and the rig hangs it before its own head. The anchor is the caller's to destroy.
        /// </summary>
        public static Transform Give(HumanRig rig, int shape, Transform anchor = null)
        {
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            var grip = AssetDatabase.LoadAssetAtPath<HeldGrips>(HeldGripBaker.Path).Of(shape);
            bool own = anchor != null;
            if (!own) anchor = new GameObject("HeldAnchor").transform;
            var thing = Object.Instantiate(visuals.Model(shape), anchor, false);
            PlayerHand.HeldLocal(shape, PlayerHand.ModelBounds(shape), out _, out _, out float scale);
            thing.transform.localScale = Vector3.one * scale;
            thing.transform.SetLocalPositionAndRotation(grip.Thing, grip.ThingTurn);
            rig.Held = own ? null : anchor;
            rig.Grip = anchor;
            rig.Hold = grip;
            rig.HeldAt = HeldGripRules.AnchorFromEyes;
            rig.HeldTurn = HeldGripRules.AnchorTurn;
            rig.Cupped = ItemCatalog.HeldPoseOf(shape).Compact;
            return anchor;
        }
    }
}
