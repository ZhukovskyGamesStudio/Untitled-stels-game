using UnityEngine;

namespace Stealth.Player
{
    /// <summary>Paints a player model in its slot's colours (<see cref="PlayerLooks"/>): a material property block per renderer.</summary>
    public static class PlayerPaint
    {
        /// <summary>Colours every part of a player model for the slot (a material property block per renderer).</summary>
        public static void Paint(Transform model, int slot) => Paint(model, slot, PlayerLooks.DepartmentOf(slot));

        /// <summary>Colours every part of a player model for the slot, dressed as a department.</summary>
        public static void Paint(Transform model, int slot, Department department) => Paint(model, slot, PlayerLooks.DepartmentColors[(int)department]);

        /// <summary>Colours every part of a player model for the slot, with clothes of <paramref name="clothes"/>.</summary>
        public static void Paint(Transform model, int slot, Color clothes)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!PlayerLooks.PartColor(r.gameObject.name, slot, clothes, out var c)) continue;
                r.GetPropertyBlock(block);                                  // (its own colour only: the skin's paint stays — HumanRig.ApplyLook)
                block.SetColor("_BaseColor", c);
                r.SetPropertyBlock(block);
            }
        }
    }
}
