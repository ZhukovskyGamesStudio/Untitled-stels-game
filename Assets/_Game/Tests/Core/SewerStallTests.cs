using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The stalls of the camp's barracks in the sewers under the houses (M10, <see cref="SewerStallRules"/>,
    /// <see cref="MetaRules.StallHere"/>, <see cref="SewerPlan.Stall"/>): none until the barracks are built, a kind among
    /// the opened ones at their level's chance, a place against a plain wall of the hall facing in, and fair deals.
    /// </summary>
    public class SewerStallTests
    {
        static MetaProgress Barracks(int level)
        {
            var p = new MetaProgress();
            p.Set(CampBuilding.Barracks, MetaRules.CountFor(CampBuilding.Barracks, level));
            return p;
        }

        [Test]
        public void NoStallStandsUntilTheBarracksAreBuiltThenOnlyOpenedKindsAtTheirLevelsChance()
        {
            var s = new MetaSettings();
            for (float roll = 0f; roll < 1f; roll += 0.05f)
                Assert.AreEqual(-1, MetaRules.StallHere(roll, 0.9f, Barracks(0), s), "no barracks, no stall");
            for (int level = 1; level <= 3; level++)
            {
                var camp = Barracks(level);
                float chance = s.StallChance[level - 1];
                Assert.AreEqual(-1, MetaRules.StallHere(chance + 0.001f, 0.5f, camp, s), "a roll over the chance: none");
                var kinds = Enumerable.Range(0, 20).Select(i => MetaRules.StallHere(chance * 0.5f, i / 20f, camp, s)).Distinct().OrderBy(k => k).ToArray();
                CollectionAssert.AreEqual(Enumerable.Range(0, level).ToArray(), kinds, $"level {level}: every opened kind and only those");
            }
        }

        [Test]
        public void EverySewerUnderAHouseHasAStallPlaceAgainstAPlainWallFacingIntoTheHallAndTheCampsHasNone()
        {
            Assert.IsFalse(SewerPlan.Make(7, RunMap.StartDepth).HasStall, "the camp's sewer: no stall");
            int placed = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                var p = SewerPlan.Make(seed, seed % 5);
                var again = SewerPlan.Make(seed, seed % 5);
                Assert.AreEqual(p.HasStall, again.HasStall);
                if (!p.HasStall) continue;
                placed++;
                Assert.AreEqual(p.Stall.position, again.Stall.position, "the same place on every peer");
                Assert.AreEqual(p.StallRoll, again.StallRoll);
                var local = p.Stall.position - new Vector3(p.HubX, 0f, 0f);
                var face = p.Stall.rotation * Vector3.forward;
                // it stands on the inner face of a wall edge of the hall, facing in, in a cell with no mouth and not the way in
                var edge = p.Hall.Edges.FirstOrDefault(e => e.Kind == HallSide.Wall
                    && Vector3.Distance(e.Frame.position - new Vector3(e.Out.x, 0f, e.Out.y) * SewerHall.Wall, local) < 0.01f);
                Assert.AreEqual(HallSide.Wall, edge.Kind, $"seed {seed}: on a wall's inner face");
                Assert.AreNotEqual(SewerHall.EntryCell, edge.Cell, $"seed {seed}: not by the way in");
                Assert.IsFalse(p.Hall.Edges.Any(e => e.Cell == edge.Cell && e.Kind != HallSide.Wall), $"seed {seed}: no mouth in its cell");
                Assert.Greater(Vector3.Dot(face, -new Vector3(edge.Out.x, 0f, edge.Out.y)), 0.99f, $"seed {seed}: faces into the hall");
                // its depth (3 m) stays inside its cell
                var far = local + face * 3f;
                Assert.IsTrue(SewerHall.CellRect(edge.Cell).Contains(new Vector2(far.x, far.z)), $"seed {seed}: inside its cell");
            }
            Assert.Greater(placed, 20, "most halls have a free wall for it");
        }

        [Test]
        public void TheDraftsmanOffersTwoDifferentRecipesOfTheRunAndTheCollectorTwoThingsAColourLower()
        {
            for (int depth = 0; depth < 20; depth++)
            {
                var (a, b) = SewerStallRules.Offers(42, depth, 9);
                Assert.That(a, Is.InRange(0, 8));
                Assert.That(b, Is.InRange(0, 8));
                Assert.AreNotEqual(a, b, "two different blueprints");
                Assert.AreEqual(a, SewerStallRules.Offer(42, depth, 9, SewerStallRules.DraftsmanA));
                Assert.AreEqual(-1, SewerStallRules.Offer(42, depth, 9, SewerStallRules.Collector));
            }
            Assert.AreEqual((0, 0), SewerStallRules.Offers(1, 0, 1), "a run with one recipe: the same twice");
            Assert.AreEqual((-1, -1), SewerStallRules.Offers(1, 0, 0));

            Assert.IsFalse(SewerStallRules.CanTrade(0, 0), "grey: nothing lower");
            Assert.IsTrue(SewerStallRules.CanTrade(0, 1));
            Assert.IsFalse(SewerStallRules.CanTrade(ItemCatalog.Blueprint, 2), "only loot");
            for (int color = 1; color < ItemCatalog.Colors.Length; color++)
            {
                var give = SewerStallRules.Trade(color, 7, 3);
                Assert.AreEqual(SewerStallRules.TradeGives, give.Count);
                foreach (var (shape, c) in give)
                {
                    Assert.Less(shape, ItemCatalog.LootShapes);
                    Assert.AreEqual(color - 1, c);
                }
            }
        }

        [Test]
        public void AnOffersIndexKnowsItsSewerAndSlotAndEachKindItsOwnSlots()
        {
            for (int depth = 0; depth < 12; depth++)
                for (int slot = 0; slot < SewerStallRules.Slots; slot++)
                {
                    int i = SewerStallRules.Index(depth, slot);
                    Assert.AreEqual(depth, SewerStallRules.DepthOf(i));
                    Assert.AreEqual(slot, SewerStallRules.SlotOf(i));
                }
            for (int slot = 0; slot < SewerStallRules.Slots; slot++)
                Assert.AreEqual(1, System.Enum.GetValues(typeof(SewerStall)).Cast<SewerStall>().Count(k => SewerStallRules.Belongs(k, slot)), $"slot {slot}: one kind");
        }

        [Test]
        public void EachKindOfStallHasItsOwnKeeperTheSameEverywhere()
        {
            var looks = System.Enum.GetValues(typeof(SewerStall)).Cast<SewerStall>().Select(k => HumanLookRules.Save(SewerStallRules.KeeperLook(k))).ToList();
            Assert.AreEqual(looks.Count, looks.Distinct().Count(), "a different person for every kind");
            Assert.AreEqual(looks[0], HumanLookRules.Save(SewerStallRules.KeeperLook(SewerStall.Draftsman)));
        }
    }
}
