using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using Stealth.Vehicles;

namespace Stealth.Tests
{
    /// <summary>A saved run's data: things there and back, what a run cannot go on without, the lobby of its team.</summary>
    public class RunSaveTests
    {
        const string Build = "a";

        static RunSave Saved(params string[] ids)
        {
            var save = new RunSave { Id = "r1", RunSeed = 5, HouseSeed = 6, House = 3, Terms = new RunTerms { Difficulty = Difficulty.Hard, NoSpiders = true } };
            for (int i = 0; i < ids.Length; i++) save.Team.Add(new SavedMember { Slot = i, Id = ids[i], Name = "Player " + i, Host = i == 0 });
            return save;
        }

        static JoinVerdict Ask(LobbyState lobby, ulong client, string id) => lobby.Join(client, id, "Player", Build, Build, false, out _);

        [Test]
        public void ThingsComeBackAsTheyLay()
        {
            CollectionAssert.AllItemsAreUnique(ItemCatalog.Shapes.Select(s => s.Id), "a save knows a kind by its id");
            var things = new List<InventoryEntry>
            {
                new() { Shape = ItemCatalog.Medkit, Color = 2, X = 1, Y = 3, Rot = 1 },
                new() { Shape = ItemCatalog.Flashlight, Color = 200, X = Backpack.HandX, Y = 0 },
            };
            CollectionAssert.AreEqual(things, RunSave.Back(RunSave.Keep(things), 0));
            var cargo = new CargoItem { Shape = ItemCatalog.Shovel, Color = 4, X = -87, Z = 140, Yaw = 250, Up = 95 };
            Assert.AreEqual(cargo.Pack(), RunSave.Back(RunSave.Keep(new[] { cargo }), 0).Single());
        }

        [Test]
        public void APartTheCampHasGotSinceAndAnUnknownKindAreLeftOut()
        {
            var parts = RunSave.Keep(new InventoryEntry[] { new() { Shape = ItemCatalog.Reactor, Color = 0 }, new() { Shape = ItemCatalog.Reactor, Color = 1 } });
            Assert.AreEqual(2, RunSave.Back(parts, 0).Count);
            Assert.AreEqual(1, RunSave.Back(parts, 1).Single().Color, "the first was delivered after the save");
            Assert.IsEmpty(RunSave.Back(new List<SavedItem> { new() { Id = "no such thing" } }, 0));
        }

        [Test]
        public void ARunNeedsItsSeedsItsHouseAndItsTeam()
        {
            Assert.IsTrue(Saved("a").Valid);
            Assert.IsFalse(new RunSave().Valid);
            Assert.IsFalse(Saved().Valid, "nobody");
            var save = Saved("a");
            save.HouseSeed = 0;
            Assert.IsFalse(save.Valid);
            save = Saved("a");
            save.Id = "../camp";
            Assert.IsFalse(save.Valid, "the id is a part of a file's name");
        }

        [Test]
        public void ASavedRunTakesOnlyItsTeamEachToTheirPlace()
        {
            var lobby = LobbyState.Continue(Saved("host", "ann", "bob"));
            Assert.AreEqual(0, lobby.Here);
            Assert.IsTrue(lobby.Locked);
            Assert.AreEqual(4, lobby.FromHouse);
            Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, 0, "host with a new id"), "whoever hosts it is the one who saved it");
            Assert.IsTrue(lobby.Members[0].IsHost);
            Assert.AreEqual(JoinVerdict.Started, Ask(lobby, 1, "stranger"));
            Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, 2, "bob"));
            Assert.AreEqual(2, lobby.Of(2).Slot);
            Assert.IsFalse(LobbyState.TeamHas(lobby.Team, "stranger"));
            Assert.IsTrue(LobbyState.TeamHas(lobby.Team, "ann"));

            lobby.Left(2);
            Assert.AreEqual(3, lobby.Members.Count, "the place is kept before the start too");
            Assert.IsTrue(lobby.Start(), "it may go on without the missing ones");
            Assert.AreEqual(JoinVerdict.Welcome, Ask(lobby, 3, "ann"), "who come later");
            Assert.AreEqual(1, lobby.Of(3).Slot);
        }

        [Test]
        public void ASavedRunKeepsItsTermsAndTheClientsSeeWhatItIs()
        {
            var lobby = LobbyState.Continue(Saved("host"));
            lobby.Terms = default;
            Assert.AreEqual(Difficulty.Hard, lobby.Terms.Difficulty);
            var seen = LobbyState.Unpack(lobby.Pack());
            Assert.AreEqual(4, seen.FromHouse);
            Assert.IsTrue(seen.Locked);
            Assert.IsTrue(seen.Terms.NoSpiders);
        }

        [Test]
        public void TheFuelGoesOnAndTheHouseAsksWhatItAsked()
        {
            var run = new RunState();
            run.Continue(120, 900, 1, 700);
            run.BeginLevel(2, 3);
            Assert.AreEqual((120, 900, 700), (run.Collected, run.RunTotal, run.FuelSpent));
            Assert.AreEqual(RunState.QuotaFor(2, 1, null, 3), run.Quota, "who was left behind still counts");
            Assert.AreEqual(RunPhase.Playing, run.Phase);
        }
    }
}
