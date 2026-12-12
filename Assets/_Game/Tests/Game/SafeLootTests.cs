using System.Linq;
using NUnit.Framework;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>What lies inside a safe (<see cref="SafeLoot"/>): the valuable end of the loot table, worth several loose things.</summary>
    public class SafeLootTests
    {
        [SetUp]
        public void UseTheGameTable() => ItemCatalog.ConfigureLoot(Configs.Tuning.Level.Loot.Table);

        [TearDown]
        public void RestoreLoot() => ItemCatalog.ConfigureLoot(Configs.Tuning.Level.Loot.Table);

        static bool Fits(int shape) => SafeBox.FitsInside(ItemCatalog.ModelSize(shape));

        [Test]
        public void ASafeHoldsFarMoreThanTheThingsLyingAbout()
        {
            var s = new SafeSettings();
            float loose = SafeLoot.MeanLooseValue();
            Assert.Greater(loose, 0f);
            int dearest = SafeLoot.Valuable(s, Fits, s.LootColors.Max())[0].value; // the most a thing inside can be worth
            for (int seed = 1; seed <= 300; seed++)
            {
                var things = SafeLoot.Plan(new System.Random(seed), s, Fits);
                Assert.That(things.Count, Is.InRange(1, s.MaxItems), "it has room for four");
                int total = SafeLoot.Value(things);
                Assert.GreaterOrEqual(total, Mathf.Min(s.MinValueTimesLoose * loose, s.MaxItems * dearest) - 0.5f,
                    $"seed {seed}: worth at least {s.MinValueTimesLoose}× an average loose item ({loose:0.#})");
                float each = (float)total / things.Count;
                Assert.Greater(each, loose, $"seed {seed}: a thing in a safe is worth more than an average loose one");
                foreach (var (shape, _) in things) Assert.IsTrue(Fits(shape), "it lies inside");
            }
        }

        [Test]
        public void OnlyTheValuableKindsGoIn()
        {
            var s = new SafeSettings();
            var top = SafeLoot.Valuable(s, Fits, 4);
            var all = ItemCatalog.LootRows.Where(r => r.WeightIn(null) > 0f && Fits(r.Shape)).Select(r => r.Shape).Distinct().ToList();
            Assert.LessOrEqual(top.Count, Mathf.Max(1, Mathf.CeilToInt(all.Count * s.TopShare)));
            int cheapestIn = top.Min(t => t.value);
            int cheaperOut = all.Count(sh => !top.Exists(t => t.shape == sh) && ItemCatalog.Value(sh, ItemCatalog.FreshColor(sh, 4)) > cheapestIn);
            Assert.AreEqual(0, cheaperOut, "no kind left out is worth more than one taken");
            for (int seed = 1; seed <= 100; seed++)
                foreach (var (shape, _) in SafeLoot.Plan(new System.Random(seed), s, Fits))
                    Assert.IsTrue(top.Exists(t => t.shape == shape), $"seed {seed}: {ItemCatalog.Shapes[shape].Id} is not of the valuable end");
        }

        [Test]
        public void TheSameSafeHoldsTheSameThings()
        {
            var s = new SafeSettings();
            for (int seed = 1; seed <= 50; seed++)
                CollectionAssert.AreEqual(SafeLoot.Plan(new System.Random(seed), s, Fits), SafeLoot.Plan(new System.Random(seed), s, Fits));
        }

        [Test]
        public void ACheapTableIsToppedUpToTheMinimum()
        {
            // two kinds that fit: the safe draws the dearer one only, and enough of it
            ItemCatalog.ConfigureLoot(new[]
            {
                new ItemCatalog.LootWeight { Item = "battery", Weight = 50 },
                new ItemCatalog.LootWeight { Item = "flashlight", Weight = 1 },
            });
            var s = new SafeSettings { LootItems = 1, TopShare = 0.5f, MinValueTimesLoose = 2.5f };
            float loose = SafeLoot.MeanLooseValue();
            var things = SafeLoot.Plan(new System.Random(3), s, Fits);
            Assert.GreaterOrEqual(SafeLoot.Value(things), Mathf.Min(s.MinValueTimesLoose * loose, s.MaxItems * things.Max(t => ItemCatalog.Value(t.shape, t.color))) - 0.5f);
            Assert.AreEqual(1, things.Select(t => t.shape).Distinct().Count(), "only the valuable kind");
        }
    }
}
