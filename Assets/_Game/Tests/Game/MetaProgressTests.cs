using System.Collections.Generic;
using System.Linq;
using System.IO;
using NUnit.Framework;
using Stealth.Audio;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The camp of survivors (Docs/Metaprogression.md): levels from the all-time counters and the config's thresholds, what
    /// the levels open, the board's question marks and "new" stickers, the reactor part's spawn, the host's save file.
    /// </summary>
    public class MetaProgressTests
    {
        [Test]
        public void LevelsFollowTheThresholds()
        {
            var s = new MetaSettings();
            CollectionAssert.AreEqual(new[] { 1, 3, 7 }, s.HrSteps);
            Assert.AreEqual(0, MetaRules.Level(CampBuilding.Hr, 0, s));
            Assert.AreEqual(1, MetaRules.Level(CampBuilding.Hr, 1, s));
            Assert.AreEqual(1, MetaRules.Level(CampBuilding.Hr, 2, s));
            Assert.AreEqual(2, MetaRules.Level(CampBuilding.Hr, 3, s));
            Assert.AreEqual(3, MetaRules.Level(CampBuilding.Hr, 999, s), "the top is the top");
            Assert.AreEqual(0, MetaRules.Level(CampBuilding.Storehouse, 49, s));
            Assert.AreEqual(1, MetaRules.Level(CampBuilding.Storehouse, 50, s));
            Assert.AreEqual(3, MetaRules.Level(CampBuilding.Barracks, 7, s));
            Assert.AreEqual(3, MetaRules.MaxLevel(CampBuilding.Reactor, s), "a level per reactor part");
            Assert.AreEqual(2, MetaRules.Level(CampBuilding.Reactor, 2, s));

            Assert.AreEqual(1, MetaRules.NextTarget(CampBuilding.Hr, 0, s), "nothing built: clear one house");
            Assert.AreEqual(3, MetaRules.NextTarget(CampBuilding.Hr, 1, s));
            Assert.AreEqual(0, MetaRules.NextTarget(CampBuilding.Hr, 7, s), "the top: no next step");

            var custom = new MetaSettings { HrSteps = new[] { 2 } };
            Assert.AreEqual(0, MetaRules.Level(CampBuilding.Hr, 1, custom), "the config's thresholds, not the code's");
            Assert.AreEqual(1, MetaRules.MaxLevel(CampBuilding.Hr, custom));
        }

        [Test]
        public void TheCampStartsWithNothingAndOpensClassesAndItemsInOrder()
        {
            var p = new MetaProgress();
            Assert.AreEqual(0, MetaRules.OpenClasses(p), "a fresh camp: no class");
            Assert.AreEqual(0, MetaRules.OpenStartItems(p), "a fresh camp: no start item");
            Assert.IsFalse(MetaRules.ClassOpen(0, p));

            p.HouseCleared();
            Assert.AreEqual(1, MetaRules.OpenClasses(p));
            Assert.IsTrue(MetaRules.ClassOpen(0, p), "the first class: the screwdriver");
            Assert.AreEqual(ItemCatalog.Screwdriver, ItemCatalog.ClassTools[0]);
            Assert.IsFalse(MetaRules.ClassOpen(1, p));
            p.Add(CampBuilding.Hr, 100);
            Assert.AreEqual(ItemCatalog.ClassTools.Length, MetaRules.OpenClasses(p), "never more classes than there are");

            p.ItemsBurned(50);
            Assert.AreEqual(2, MetaRules.OpenStartItems(p), "storehouse 1: flashlight and medkit");
            p.ItemsBurned(100);
            Assert.AreEqual(3, MetaRules.OpenStartItems(p));
            p.ItemsBurned(10000);
            Assert.AreEqual(ItemCatalog.StartItems.Length, MetaRules.OpenStartItems(p));
            Assert.IsFalse(MetaRules.StartItemOpen(-1, p));
            Assert.IsFalse(MetaRules.StartItemOpen(ItemCatalog.StartItems.Length, p));
        }

        [Test]
        public void BarracksOpenOneStallKindPerLevel()
        {
            var p = new MetaProgress();
            Assert.IsFalse(MetaRules.StallOpen(SewerStall.Draftsman, p), "nobody rescued: empty sewers");
            p.PersonRescued();
            Assert.IsTrue(MetaRules.StallOpen(SewerStall.Draftsman, p));
            Assert.IsFalse(MetaRules.StallOpen(SewerStall.Collector, p));
            p.Add(CampBuilding.Barracks, 2);
            Assert.IsTrue(MetaRules.StallOpen(SewerStall.Collector, p), "three rescued: the collector");
            Assert.IsFalse(MetaRules.StallOpen(SewerStall.Third, p));
        }

        [Test]
        public void AReactorPartLiesInTheHousesFromItsDistanceAndOnlyOnce()
        {
            var p = new MetaProgress();
            var d = new MetaSettings().PartDistances;
            Assert.AreEqual(-1, MetaRules.PartToSpawn(p, d[0] - 1, false), "not far enough this run");
            Assert.AreEqual(0, MetaRules.PartToSpawn(p, d[0], false), "its fuel spent: the first part");
            Assert.AreEqual(-1, MetaRules.PartToSpawn(p, d[0], true), "one is about already: no second");
            p.PartDelivered();
            Assert.AreEqual(-1, MetaRules.PartToSpawn(p, d[1] - 1, false), "the second wants its own");
            Assert.AreEqual(1, MetaRules.PartToSpawn(p, d[1], false));
            p.Add(CampBuilding.Reactor, 2);
            Assert.AreEqual(-1, MetaRules.PartToSpawn(p, 100000, false), "all handed over: no more parts");
        }

        [Test]
        public void TheBoardShowsQuestionMarksStepsAndNewLevelsOnce()
        {
            var p = new MetaProgress();
            var rows = MetaRules.Board(p);
            Assert.AreEqual(MetaProgress.BuildingCount, rows.Length, "every building is on the board from the start");
            foreach (var r in rows)
            {
                Assert.IsFalse(r.Built, $"{r.Building}: a question mark");
                Assert.IsFalse(r.New);
                Assert.Greater(r.Target, 0, $"{r.Building}: the first step is shown");
            }
            Assert.AreEqual(1, rows[(int)CampBuilding.Hr].Target);
            Assert.AreEqual(50, rows[(int)CampBuilding.Storehouse].Target);

            p.HouseCleared();
            p.ItemsBurned(20);
            rows = MetaRules.Board(p);
            var hr = rows[(int)CampBuilding.Hr];
            Assert.IsTrue(hr.Built);
            Assert.IsTrue(hr.New, "built and not shown yet: the sticker");
            Assert.AreEqual(1, hr.Have);
            Assert.AreEqual(3, hr.Target, "the next step");
            Assert.AreEqual(20, rows[(int)CampBuilding.Storehouse].Have, "the progress to the first level shows");

            MetaRules.MarkAllSeen(p);
            Assert.IsFalse(MetaRules.Board(p)[(int)CampBuilding.Hr].New, "shown once");
            p.Add(CampBuilding.Hr, 14);
            hr = MetaRules.Board(p)[(int)CampBuilding.Hr];
            Assert.IsTrue(hr.New && hr.Done && hr.Target == 0, "the top level: new, done, no next step");
            Assert.AreEqual(3, MetaRules.TotalLevel(p));
        }

        [Test]
        public void CountersNeverGoBelowZeroOrOverflowAndCountChanges()
        {
            var p = new MetaProgress();
            int v = p.Version;
            p.Add(CampBuilding.Hr, -5);
            Assert.AreEqual(0, p.Count(CampBuilding.Hr));
            Assert.AreEqual(v, p.Version, "nothing changed: no new version (no save)");
            p.Set(CampBuilding.Hr, int.MaxValue - 1);
            p.Add(CampBuilding.Hr, 10);
            Assert.AreEqual(int.MaxValue, p.Count(CampBuilding.Hr));
            Assert.Greater(p.Version, v);
        }

        [Test]
        public void TheClientGetsTheHostsCamp()
        {
            var host = new MetaProgress();
            host.HouseCleared();
            host.ItemsBurned(77);
            host.PersonRescued();
            host.PartDelivered();
            host.MarkSeen(CampBuilding.Hr, 1);
            var client = new MetaProgress();
            client.Apply(host.Pack());
            for (int i = 0; i < MetaProgress.BuildingCount; i++)
            {
                Assert.AreEqual(host.Count((CampBuilding)i), client.Count((CampBuilding)i));
                Assert.AreEqual(host.Seen((CampBuilding)i), client.Seen((CampBuilding)i));
            }
            client.Apply(null);
            Assert.AreEqual(0, client.Count(CampBuilding.Storehouse), "nothing from the host: nothing");
        }

        [Test]
        public void TheSaveFileKeepsTheCampAndSurvivesABrokenOne()
        {
            string dir = Path.Combine(Path.GetTempPath(), "usg_meta_" + System.Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, MetaSave.FileName);
            try
            {
                Assert.AreEqual(0, MetaSave.Load(path).Count(CampBuilding.Hr), "no file: a fresh camp");

                var p = new MetaProgress();
                p.Add(CampBuilding.Hr, 3);
                p.ItemsBurned(120);
                p.PersonRescued();
                p.PartDelivered();
                p.MarkSeen(CampBuilding.Storehouse, 1);
                Assert.IsTrue(MetaSave.Save(path, p));
                p.HouseCleared();
                Assert.IsTrue(MetaSave.Save(path, p), "over the old file");
                Assert.IsFalse(File.Exists(path + ".tmp"), "no temporary file left");

                var read = MetaSave.Load(path);
                Assert.AreEqual(4, read.Count(CampBuilding.Hr));
                Assert.AreEqual(120, read.Count(CampBuilding.Storehouse));
                Assert.AreEqual(1, read.Count(CampBuilding.Barracks));
                Assert.AreEqual(1, read.Count(CampBuilding.Reactor));
                Assert.AreEqual(1, read.Seen(CampBuilding.Storehouse));

                var older = new MetaProgress();
                Assert.IsTrue(MetaSave.FromJson("{\"Version\":1,\"Houses\":2}", older), "missing fields read as zero");
                Assert.AreEqual(2, older.Count(CampBuilding.Hr));
                Assert.AreEqual(0, older.Count(CampBuilding.Reactor));

                File.WriteAllText(path, "{ not json");
                Assert.AreEqual(0, MetaSave.Load(path).Count(CampBuilding.Hr), "broken: a fresh camp");
                Assert.IsTrue(File.Exists(path + ".bad"), "the broken file is kept aside");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void StandsPickOnlyWhatTheirLevelOpened()
        {
            var p = new MetaProgress();
            Assert.IsTrue(MetaRules.PicksAt(CampBuilding.Hr) && MetaRules.PicksAt(CampBuilding.Storehouse));
            Assert.IsFalse(MetaRules.PicksAt(CampBuilding.Barracks) || MetaRules.PicksAt(CampBuilding.Reactor), "nothing to pick there");
            Assert.AreEqual(ItemCatalog.ClassTools.Length, MetaRules.PickCount(CampBuilding.Hr));
            Assert.AreEqual(ItemCatalog.StartItems.Length, MetaRules.PickCount(CampBuilding.Storehouse));
            Assert.AreEqual(0, MetaRules.PickCount(CampBuilding.Reactor));
            Assert.AreEqual(RadioRules.Count, MetaRules.PickCount(CampBuilding.Radio));

            Assert.IsFalse(MetaRules.PickOpen(CampBuilding.Hr, 0, p), "not built: no class");
            Assert.IsTrue(MetaRules.PickOpen(CampBuilding.Hr, MetaRules.NoPick, p), "taking nothing is always allowed");
            Assert.IsFalse(MetaRules.PickOpen(CampBuilding.Reactor, MetaRules.NoPick, p), "but only at a stand that picks");
            p.HouseCleared();
            Assert.IsTrue(MetaRules.PickOpen(CampBuilding.Hr, 0, p), "HR 1: the screwdriver");
            Assert.IsFalse(MetaRules.PickOpen(CampBuilding.Hr, 1, p), "the keyboard is still a question mark");
            Assert.IsFalse(MetaRules.PickOpen(CampBuilding.Storehouse, 0, p), "the storehouse is not built");
            p.ItemsBurned(50);
            Assert.IsTrue(MetaRules.PickOpen(CampBuilding.Storehouse, 1, p));
            Assert.IsFalse(MetaRules.PickOpen(CampBuilding.Storehouse, 2, p));
        }

        [Test]
        public void EveryBigVaultOpenedBringsTheNextRadioNearerAndOneIsAlwaysCarried()
        {
            var p = new MetaProgress();
            Assert.IsTrue(MetaRules.PickOpen(CampBuilding.Radio, (int)RadioKind.Drift, p), "the first radio needs no station");
            Assert.IsFalse(MetaRules.PickOpen(CampBuilding.Radio, 1, p));
            Assert.IsFalse(MetaRules.PickOpen(CampBuilding.Radio, MetaRules.NoPick, p), "nobody goes without a radio");
            int open = 1;
            for (int vaults = 1; vaults <= 7; vaults++)
            {
                p.VaultOpened();
                int now = Enumerable.Range(0, RadioRules.Count).Count(k => MetaRules.PickOpen(CampBuilding.Radio, k, p));
                Assert.That(now - open, Is.InRange(0, 1), $"{vaults} vaults: one at a time");
                open = now;
            }
            Assert.AreEqual(RadioRules.Count, open, "seven vaults: every radio");
            Assert.IsFalse(MetaRules.PickOpen(CampBuilding.Radio, RadioRules.Count, p));
        }

        [Test]
        public void APickGoesOnTheWireAsANibbleNoneIncluded()
        {
            for (int pick = -1; pick < 15; pick++)
                Assert.AreEqual(pick, MetaRules.UnpackPick(MetaRules.PackPick(pick)), $"pick {pick}");
            Assert.AreEqual(15, MetaRules.PackPick(MetaRules.NoPick));
            Assert.AreEqual(MetaRules.NoPick, MetaRules.UnpackPick(0xFF), "only the low nibble counts");
            Assert.AreEqual(3, MetaRules.UnpackPick(0x53));
        }

        [Test]
        public void TheBoardNamesWhatEachBuildingOpenedAndEveryTextIsInTheTables()
        {
            var s = new MetaSettings();
            var p = new MetaProgress();
            for (int i = 0; i < MetaProgress.BuildingCount; i++) CollectionAssert.IsEmpty(MetaRules.OpenKeys((CampBuilding)i, p, s), "nothing open at first");
            p.Set(CampBuilding.Hr, 3);
            p.Set(CampBuilding.Storehouse, 50);
            p.Set(CampBuilding.Barracks, 7);
            p.Set(CampBuilding.Reactor, 3);
            CollectionAssert.AreEqual(new[] { "start.class.0", "start.class.1" }, MetaRules.OpenKeys(CampBuilding.Hr, p, s), "the first two classes");
            Assert.AreEqual(s.StartItemsByLevel[0], MetaRules.OpenKeys(CampBuilding.Storehouse, p, s).Count, "the first level's start items");
            Assert.AreEqual(3, MetaRules.OpenKeys(CampBuilding.Barracks, p, s).Count, "every stall");
            CollectionAssert.IsEmpty(MetaRules.OpenKeys(CampBuilding.Reactor, p, s), "the reactor counts its parts instead");

            Loc.Reload();
            var keys = new List<string> { "camp.board", "camp.level", "camp.parts", "camp.done", "camp.new" };
            for (int i = 0; i < MetaProgress.BuildingCount; i++)
            {
                var b = (CampBuilding)i;
                keys.Add(MetaRules.NameKey(b));
                foreach (var form in new[] { "one", "few", "many" }) keys.Add(MetaRules.GoalKey(b) + "." + form);
            }
            p.Set(CampBuilding.Hr, 100);
            p.Set(CampBuilding.Storehouse, 100000);
            p.Set(CampBuilding.Radio, 100);
            Assert.AreEqual(RadioRules.Count - 1, MetaRules.OpenKeys(CampBuilding.Radio, p, s).Count, "every radio but the one everybody has");
            for (int i = 0; i < MetaProgress.BuildingCount; i++) keys.AddRange(MetaRules.OpenKeys((CampBuilding)i, p, s));
            for (int i = 0; i < RadioRules.Count; i++) { keys.Add(RadioRules.NameKey((RadioKind)i)); keys.Add(RadioRules.EffectKey((RadioKind)i)); }
            foreach (var key in keys) Assert.IsTrue(Loc.Has(key), $"{key} is in the tables");
            foreach (var key in keys.Where(k => k.StartsWith("camp.goal")))
                StringAssert.Contains("{0}", Loc.T(key), $"{key} shows the target");
        }

        [Test]
        public void ACheatSetsABuildingToALevelAndTheBoardCountsWhatIsNew()
        {
            var s = new MetaSettings();
            var p = new MetaProgress();
            for (int i = 0; i < MetaProgress.BuildingCount; i++)
            {
                var b = (CampBuilding)i;
                for (int level = 0; level <= MetaRules.MaxLevel(b, s) + 1; level++)
                    Assert.AreEqual(Mathf.Min(level, MetaRules.MaxLevel(b, s)), MetaRules.Level(b, MetaRules.CountFor(b, level, s), s), $"{b} at {level}");
            }
            Assert.AreEqual(0, MetaRules.NewCount(p, s));
            p.Set(CampBuilding.Hr, MetaRules.CountFor(CampBuilding.Hr, 2, s));
            p.Set(CampBuilding.Barracks, 1);
            Assert.AreEqual(2, MetaRules.NewCount(p, s), "two buildings grew");
            MetaRules.MarkAllSeen(p, s);
            Assert.AreEqual(0, MetaRules.NewCount(p, s), "the board has shown them");
            p.Clear();
            Assert.AreEqual(0, MetaRules.NewCount(p, s), "a reset camp has nothing new");
        }

        [Test]
        public void TheCampGetsMoreLivedInWithTheSumOfTheBuildingsLevels()
        {
            var s = new MetaSettings();
            var p = new MetaProgress();
            Assert.AreEqual(0, MetaRules.CampStage(p, s), "a few tents at first");
            p.Set(CampBuilding.Hr, 1);
            Assert.AreEqual(0, MetaRules.CampStage(p, s), "one level: still the first stage");
            p.Set(CampBuilding.Hr, 3);
            Assert.AreEqual(1, MetaRules.CampStage(p, s), "two levels in all");
            p.Set(CampBuilding.Storehouse, 150);
            p.Set(CampBuilding.Barracks, 1);
            Assert.AreEqual(2, MetaRules.CampStage(p, s), "five levels");
            p.Set(CampBuilding.Hr, 1000);
            p.Set(CampBuilding.Storehouse, 100000);
            p.Set(CampBuilding.Barracks, 100);
            p.Set(CampBuilding.Reactor, 3);
            Assert.AreEqual(s.CampStages.Length, MetaRules.CampStage(p, s), "everything built: the last stage");
            Assert.AreEqual(CampPlan.Stages - 1, s.CampStages.Length, "a stage of the camp's plan per threshold past the first");
        }

        [Test]
        public void TheCampsStandsStandInTheRunsFirstSewerOnly()
        {
            var start = SewerPlan.Make(7, RunMap.StartDepth);
            Assert.AreEqual(MetaProgress.BuildingCount, start.CampStands.Count, "a stand at every building");
            for (int i = 0; i < start.CampStands.Count; i++)
            {
                var spot = start.CampStands[i];
                Assert.AreEqual((CampBuilding)i, spot.Building);
                Assert.Greater(spot.At.x, start.HubX, $"{spot.Building}: in the camp's hall");
            }
            Assert.IsNull(SewerPlan.Make(7, 2).Camp, "no camp between houses");
            Assert.AreEqual(0, SewerPlan.Make(7, 2).CampStands.Count, "not between houses");
        }
    }
}
