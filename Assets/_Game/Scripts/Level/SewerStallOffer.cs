using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// One offer on a sewer stall's counter (<see cref="SewerStallView"/>; its index — <see cref="SewerStallRules.Index"/>):
    /// a draftsman's blueprint (E takes it, the other goes), the collector's trade (E with a coloured loot thing in hand: two
    /// things a colour lower on the counter) or the stranger, who has nothing yet. The server decides
    /// (GameManager.StallServer).
    /// </summary>
    public class SewerStallOffer : Interactable
    {
        public override UseKind Kind => UseKind.Stall;
        public override float Reach => 2.4f;
        public override float AimRadius => 0.4f;
        public override Vector3 Point => transform.position + Vector3.up * 0.05f;

        int Slot => Index >= 0 ? SewerStallRules.SlotOf(Index) : -1;

        public override string Prompt(PlayerController player, out bool available)
        {
            switch (Slot)
            {
                case SewerStallRules.DraftsmanA:
                case SewerStallRules.DraftsmanB:
                    available = true;
                    return Loc.T("use.stall.blueprint");
                case SewerStallRules.Collector:
                    available = Tradable(player);
                    return Loc.T(available ? "use.stall.trade" : "use.stall.trade.hand");
                default:
                    available = false;
                    return Loc.T("use.stall.stranger");
            }
        }

        /// <summary>Does the player hold something the collector takes.</summary>
        static bool Tradable(PlayerController player)
        {
            var inv = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inv == null) return false;
            int hand = inv.Backpack.HandIndex();
            return hand >= 0 && SewerStallRules.CanTrade(inv.Items[hand].Shape, inv.Items[hand].Color);
        }
    }
}
