using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Items;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The garage's car upgrade bench: levels one at a time up to their top (3 levelled, 1 unique, the undesigned none),
    /// the run's recipes the same on every peer, the engine's fuel cut, the kennel's box, a recipe taken from the backpack.
    /// </summary>
    public class CarUpgradesTests
    {
        [Test]
        public void LevelsGoOneAtATimeToTheirTop()
        {
            var u = new CarUpgrades();
            Assert.AreEqual(3, CarUpgrades.MaxLevel(CarUpgrade.Engine));
            Assert.AreEqual(3, CarUpgrades.MaxLevel(CarUpgrade.Trunk));
            Assert.AreEqual(3, CarUpgrades.MaxLevel(CarUpgrade.Kennel));
            Assert.AreEqual(1, CarUpgrades.MaxLevel(CarUpgrade.Teleport));
            Assert.IsFalse(CarUpgrades.IsPlanned(CarUpgrade.Radio), "the radio is made");
            Assert.AreEqual(1, CarUpgrades.MaxLevel(CarUpgrade.Radio));
            Assert.IsTrue(CarUpgrades.IsPlanned(CarUpgrade.Unique6), "6 is not made yet");
            for (int i = 1; i <= 3; i++)
            {
                Assert.IsTrue(u.Raise(CarUpgrade.Engine));
                Assert.AreEqual(i, u.Level(CarUpgrade.Engine));
            }
            Assert.IsFalse(u.Raise(CarUpgrade.Engine), "level 3 is the top");
            Assert.IsTrue(u.Raise(CarUpgrade.Teleport));
            Assert.IsFalse(u.Raise(CarUpgrade.Teleport), "a unique one is bought once");
            Assert.IsFalse(u.Raise(CarUpgrade.Unique6), "not designed: cannot be bought");
            Assert.AreEqual(0, u.Level(CarUpgrade.Trunk), "the others untouched");

            var peer = new CarUpgrades();
            peer.Apply(u.Pack());
            for (int i = 0; i < CarUpgrades.Count; i++) Assert.AreEqual(u.Level((CarUpgrade)i), peer.Level((CarUpgrade)i), $"{(CarUpgrade)i} over the wire");
            peer.Apply(0xFFFFFFFF);
            Assert.AreEqual(3, peer.Level(CarUpgrade.Kennel), "clamped to the top");
            Assert.AreEqual(0, peer.Level(CarUpgrade.Unique6));
            u.Clear();
            Assert.AreEqual(0u, u.Pack(), "a new run");
        }

        [Test]
        public void TheEngineCutsTheFareAndTheKennelGrowsTheBox()
        {
            var s = new CarUpgradeSettings();
            Assert.AreEqual(1f, CarUpgrades.FuelFactor(0, s), 1e-5f);
            Assert.AreEqual(0.7f, CarUpgrades.FuelFactor(3, s), 1e-5f, "10 % a level");
            Assert.AreEqual(100, CarUpgrades.EngineCost(100, 0, s));
            Assert.AreEqual(90, CarUpgrades.EngineCost(100, 1, s));
            Assert.AreEqual(70, CarUpgrades.EngineCost(100, 3, s));
            Assert.AreEqual(5, CarUpgrades.EngineCost(5, 3, s), "never below the smallest fare");
            Assert.AreEqual(0, CarUpgrades.EngineCost(0, 3, s), "a free drive stays free");
            Assert.AreEqual(0, CarUpgrades.EngineCost(85, 2, s) % 5, "in fives like every fare");
            CollectionAssert.AreEqual(new[] { new Vector2Int(5, 3), new Vector2Int(5, 4), new Vector2Int(7, 4), new Vector2Int(7, 6) },
                Enumerable.Range(0, 4).Select(l => CarUpgrades.StashSize(l, s)), "Linus's backpack, wide: 5x3, 5x4, 7x4, 7x6");
            Assert.AreEqual(new Vector2Int(TeamStash.Width, TeamStash.Height), CarUpgrades.StashSize(0, s), "level 0 is the box's own size");
            Assert.AreEqual(new Vector2Int(TeamStash.MaxWidth, TeamStash.MaxHeight), CarUpgrades.StashSize(3, s), "the board is built for the top level");
        }

        [Test]
        public void TheRunsRecipesAreTheSameOnEveryPeerAndGrowWithTheLevel()
        {
            var a = new CarUpgradeBook(77, null, null);
            var b = new CarUpgradeBook(77, null, null);
            var other = new CarUpgradeBook(78, null, null);
            bool differs = false;
            foreach (CarUpgrade u in System.Enum.GetValues(typeof(CarUpgrade)))
            {
                for (int level = 1; level <= CarUpgrades.MaxLevel(u); level++)
                {
                    var r = a.Recipe(u, level);
                    Assert.IsNotNull(r, $"{u} {level}");
                    CollectionAssert.AreEqual(r, b.Recipe(u, level), "the same seed, the same recipe");
                    Assert.AreEqual(r.Length, r.Distinct().Count(), "each thing once");
                    Assert.LessOrEqual(r.Length, CarUpgrades.MostThings);
                    Assert.IsTrue(r.All(x => x < ItemCatalog.Shapes.Length), "real things");
                    if (!r.SequenceEqual(other.Recipe(u, level))) differs = true;
                }
                Assert.IsNull(a.Recipe(u, 0));
                Assert.IsNull(a.Recipe(u, CarUpgrades.MaxLevel(u) + 1), "no level past the top");
            }
            Assert.Less(a.Recipe(CarUpgrade.Engine, 1).Length, a.Recipe(CarUpgrade.Engine, 3).Length, "a higher level takes more");
            Assert.IsTrue(differs, "another run, other recipes");
        }

        [Test]
        public void ARecipeTakesEachThingOnceFromTheBackpack()
        {
            var take = new List<int>();
            var carried = new List<int> { 5, 9, -1, 5, 12 }; // (-1: the worn belt bag)
            Assert.IsTrue(CarUpgrades.Gather(carried, new byte[] { 5, 12 }, take));
            CollectionAssert.AreEqual(new[] { 0, 4 }, take);
            Assert.IsTrue(CarUpgrades.Gather(carried, new byte[] { 5, 5 }, take), "two of a kind: two things");
            CollectionAssert.AreEquivalent(new[] { 0, 3 }, take);
            Assert.IsFalse(CarUpgrades.Gather(carried, new byte[] { 5, 7 }, take), "one is missing");
            Assert.IsEmpty(take);
            Assert.IsFalse(CarUpgrades.Gather(carried, new byte[0], take), "no recipe");
        }

        [Test]
        public void TheStashBoxGrowsButNeverUnderAThing()
        {
            var stash = new TeamStash();
            Assert.AreEqual(TeamStash.Height, stash.Rows);
            Assert.AreEqual(TeamStash.Width, stash.Columns);
            stash.SetSize(7, 6);
            Assert.AreEqual(6, stash.Rows);
            Assert.AreEqual(7, stash.Columns);
            Assert.IsTrue(stash.Add(ItemCatalog.Book, 0, 5, 4, 0), "the new cells take things");
            stash.SetSize(5, 3);
            var book = ItemCatalog.Size(ItemCatalog.RotatedCells(ItemCatalog.Book, 0));
            Assert.AreEqual(4 + book.y, stash.Rows, "a thing lies in the new rows: they stay");
            Assert.AreEqual(5 + book.x, stash.Columns, "and in the new columns");
            stash.Clear();
            stash.SetSize(5, 3);
            Assert.AreEqual(3, stash.Rows);
            Assert.AreEqual(5, stash.Columns);
            Assert.IsFalse(stash.CanPlace(ItemCatalog.Book, 0, 5, 4), "back to its own size");
        }

        [Test]
        public void EachTrunkLevelDoublesTheShelves()
        {
            Assert.AreEqual(new[] { 0, 1, 2, 4 }, Enumerable.Range(0, CarUpgrades.MaxLevelled + 1).Select(CarShelves.CountAt).ToArray(),
                "no trunk: none, then 1, 2, 4");
            Assert.IsFalse(CarShelves.Fitted(0, 0), "no trunk: no shelves");
            Assert.IsTrue(CarShelves.Fitted(0, 1));
            Assert.IsFalse(CarShelves.Fitted(1, 1), "level 1: the low shelf only");
            Assert.IsTrue(CarShelves.Fitted(1, 2));
            Assert.IsFalse(CarShelves.Fitted(2, 2));
            Assert.IsTrue(CarShelves.Fitted(3, 3));
            Assert.IsFalse(CarShelves.Fitted(4, 3));
            Assert.AreEqual(CarShelves.CountAt(CarUpgrades.MaxLevelled), CarShelves.Count);
            // a car with a shelf of its own (the van): that one always, the trunk's after it, four in all
            Assert.IsTrue(CarShelves.Fitted(0, 0, 1), "the van's own shelf with no trunk");
            Assert.IsFalse(CarShelves.Fitted(1, 0, 1));
            Assert.IsTrue(CarShelves.Fitted(1, 1, 1), "level 1: one more");
            Assert.IsFalse(CarShelves.Fitted(2, 1, 1));
            Assert.IsTrue(CarShelves.Fitted(2, 2, 1) && !CarShelves.Fitted(3, 2, 1), "level 2: two more");
            Assert.IsTrue(CarShelves.Fitted(3, 3, 1) && !CarShelves.Fitted(4, 3, 1), "level 3: all four, no more");
            // the grid fits the board it lies on (1.36 x 0.27 m, the things in their own size)
            Assert.LessOrEqual(CarShelves.GridSize.x, 1.36f);
            Assert.LessOrEqual(CarShelves.GridSize.y, 0.27f - 0.018f, "clear of the lip");

            var shelf = new Stealth.Game.TeamStash(CarShelves.Columns, CarShelves.Rows);
            Assert.IsTrue(shelf.Add(ItemCatalog.Flashlight, 0, 0, 0, 1), "a flashlight lies along the board");
            Assert.IsFalse(shelf.FindSpot(ItemCatalog.Book, out _, out _, out _), "a 2 x 2 book does not fit a one-cell-deep shelf");
            foreach (var e in shelf.Items)
            {
                var (position, _, _) = CarShelves.Place(e);
                Assert.That(position.x, Is.InRange(0f, CarShelves.GridSize.x), "on the board along");
                Assert.That(-position.z, Is.InRange(0f, CarShelves.GridSize.y), "on the board across");
            }
        }
    }
}
