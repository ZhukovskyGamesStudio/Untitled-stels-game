using Stealth.UI;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>What a thing is to the one who carries it: the colour it has in every grid.</summary>
    public enum ItemType : byte
    {
        /// <summary>Good only as fuel.</summary>
        Loot,
        /// <summary>Used from the hand.</summary>
        Hand,
        /// <summary>Worn on the body.</summary>
        Worn,
        /// <summary>One of a kind: a job's key, the shelter map, a blueprint, the reactor's part, a cassette, the chess detector.</summary>
        Special,
    }

    /// <summary>
    /// The four types a thing can be of. Its type, not its worth, is its colour in the grids and its glow under the reticle:
    /// what a thing is worth stands in its tooltip.
    /// </summary>
    public static class ItemTypes
    {
        public static ItemType Of(int shape)
        {
            if (shape is ItemCatalog.Key or ItemCatalog.CageKey or ItemCatalog.ShelterMap or ItemCatalog.Blueprint or ItemCatalog.Reactor
                or ItemCatalog.Cassette or ItemCatalog.ChessDetector) return ItemType.Special;
            if (ItemCatalog.WornOn(shape) != WearSlot.None) return ItemType.Worn;
            return ItemCatalog.Holdable(shape) || ItemCatalog.IsTool(shape) ? ItemType.Hand : ItemType.Loot;
        }

        /// <summary>The colour of a thing's type (<see cref="UiPalette"/>).</summary>
        public static Color ColorOf(int shape) => Of(shape) switch
        {
            ItemType.Hand => UiPalette.ItemHand,
            ItemType.Worn => UiPalette.ItemWorn,
            ItemType.Special => UiPalette.ItemSpecial,
            _ => UiPalette.ItemLoot,
        };
    }
}
