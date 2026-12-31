using System.IO;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;

namespace Stealth.Tests
{
    /// <summary>The saved runs on the disk: a file per run, the last played first.</summary>
    public class RunSavesTests
    {
        string m_Folder;

        [SetUp]
        public void Begin() => m_Folder = Path.Combine(Path.GetTempPath(), "usg_runs_" + System.Guid.NewGuid().ToString("N"));

        [TearDown]
        public void End()
        {
            if (Directory.Exists(m_Folder)) Directory.Delete(m_Folder, true);
        }

        static RunSave Run(string id, long at)
        {
            var save = new RunSave { Id = id, SavedAt = at, RunSeed = 5, HouseSeed = 6, House = 1, Upgrades = uint.MaxValue, Terms = new RunTerms { NoSpiders = true } };
            save.Team.Add(new SavedMember
            {
                Slot = 2, Id = "steam:1", Name = "Жора", Host = true, Traumas = (int)Trauma.Lungs,
                Items = RunSave.Keep(new[] { new InventoryEntry { Shape = ItemCatalog.Medkit, Color = 1, X = Backpack.HandX } }),
            });
            save.Crates.Add(new SavedCrate { Items = RunSave.Keep(new[] { new InventoryEntry { Shape = ItemCatalog.Coffee, X = 3 } }) });
            return save;
        }

        [Test]
        public void ARunComesBackFromItsFileWhole()
        {
            Assert.IsEmpty(RunSaves.All(m_Folder), "no folder yet");
            Assert.IsTrue(RunSaves.Write(Run("one", 10), m_Folder));
            var back = RunSaves.All(m_Folder).Single();
            Assert.AreEqual(("one", 10L, 5, 6, 1, uint.MaxValue, true), (back.Id, back.SavedAt, back.RunSeed, back.HouseSeed, back.House, back.Upgrades, back.Terms.NoSpiders));
            Assert.AreEqual((-1, -1, -1), (back.Cassette, back.PartHouse, back.Errand));
            var member = back.Team.Single();
            Assert.AreEqual((2, "steam:1", "Жора", true, (int)Trauma.Lungs), (member.Slot, member.Id, member.Name, member.Host, member.Traumas));
            Assert.AreEqual(Backpack.HandX, RunSave.Back(member.Items, 0).Single().X);
            Assert.AreEqual(ItemCatalog.Coffee, RunSave.Back(back.Crates.Single().Items, 0).Single().Shape);
        }

        [Test]
        public void EachRunIsOneFileTheLastPlayedFirst()
        {
            RunSaves.Write(Run("one", 10), m_Folder);
            RunSaves.Write(Run("two", 20), m_Folder);
            RunSaves.Write(Run("one", 30), m_Folder);
            CollectionAssert.AreEqual(new[] { "one", "two" }, RunSaves.All(m_Folder).Select(r => r.Id));
            RunSaves.Delete("one", m_Folder);
            RunSaves.Delete("never saved", m_Folder);
            Assert.AreEqual("two", RunSaves.All(m_Folder).Single().Id);
        }

        [Test]
        public void ABrokenFileIsLeftOut()
        {
            RunSaves.Write(Run("one", 10), m_Folder);
            File.WriteAllText(Path.Combine(m_Folder, "run_broken.json"), "{ not json");
            File.WriteAllText(Path.Combine(m_Folder, "run_empty.json"), "{}");
            Assert.AreEqual("one", RunSaves.All(m_Folder).Single().Id);
        }
    }
}
