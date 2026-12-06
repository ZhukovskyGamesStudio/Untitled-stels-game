using System.Collections.Generic;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The stalls the camp's barracks open in the sewers under the houses (M10, Docs/Metaprogression.md; pure, unit tested):
    /// whether one stands in this sewer and of which kind (<see cref="MetaRules.StallHere"/>, from the plan's rolls), what
    /// the draftsman offers (two of the run's recipes, one blueprint free), what the collector gives (an item for two a
    /// colour lower), who keeps each kind, and the indices of a stall's offers (<see cref="SewerStallOffer"/>). One deal per
    /// stall: after it the stall has nothing more (<see cref="OpenKeys.Stall"/>).
    /// </summary>
    public static class SewerStallRules
    {
        /// <summary>Offers a stall has: the draftsman's two blueprints, the collector's trade, the stranger.</summary>
        public const int Slots = 4;
        public const int DraftsmanA = 0, DraftsmanB = 1, Collector = 2, Stranger = 3;
        /// <summary>How many things the collector gives for one.</summary>
        public const int TradeGives = 2;

        /// <summary>The offer's index (an Interactable's) in the sewer under house <paramref name="depth"/> (≥ 0).</summary>
        public static int Index(int depth, int slot) => depth * Slots + slot;
        public static int DepthOf(int index) => index / Slots;
        public static int SlotOf(int index) => index % Slots;

        /// <summary>Which offers belong to <paramref name="stall"/>.</summary>
        public static bool Belongs(SewerStall stall, int slot) => stall switch
        {
            SewerStall.Draftsman => slot is DraftsmanA or DraftsmanB,
            SewerStall.Collector => slot == Collector,
            _ => slot == Stranger,
        };

        /// <summary>The draftsman's two blueprints (recipe indices, different when the run has two or more; -1: none) under house <paramref name="depth"/>.</summary>
        public static (int a, int b) Offers(int runSeed, int depth, int recipes)
        {
            if (recipes <= 0) return (-1, -1);
            var rng = new System.Random(LevelRandom.Mix(runSeed, Salt.StallDeals, depth));
            int a = rng.Next(recipes);
            int b = recipes > 1 ? (a + 1 + rng.Next(recipes - 1)) % recipes : a;
            return (a, b);
        }

        /// <summary>The recipe on the draftsman's offer <paramref name="slot"/> (-1: none).</summary>
        public static int Offer(int runSeed, int depth, int recipes, int slot)
        {
            var (a, b) = Offers(runSeed, depth, recipes);
            return slot == DraftsmanA ? a : slot == DraftsmanB ? b : -1;
        }

        /// <summary>Does the collector take this thing: loot with a colour above the lowest.</summary>
        public static bool CanTrade(int shape, int color) =>
            shape < ItemCatalog.LootShapes && color >= 1 && color < ItemCatalog.Colors.Length;

        /// <summary>What the collector gives for <paramref name="color"/> (<see cref="TradeGives"/> loot things a colour lower), from its own stream.</summary>
        public static List<(byte shape, byte color)> Trade(int color, int runSeed, int depth)
        {
            var rng = new System.Random(LevelRandom.Mix(runSeed, Salt.StallTrade, depth));
            var give = new List<(byte, byte)>();
            for (int i = 0; i < TradeGives; i++) give.Add(((byte)rng.Next(ItemCatalog.LootShapes), (byte)Mathf.Max(0, color - 1)));
            return give;
        }

        /// <summary>The keeper of a kind of stall: the same person in every sewer (a character the team gets to know).</summary>
        public static HumanLook KeeperLook(SewerStall stall)
        {
            var rng = new System.Random(LevelRandom.Mix(Salt.StallPeople, (int)stall, 0));
            var look = HumanLookRules.Random(() => (float)rng.NextDouble());
            look.Person = (byte)(1 + rng.Next(PlayerLooks.Slots));
            return look;
        }
    }
}
