using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Some containers of a house are broken and some are look-alikes with nothing to open (<see cref="ContainerLooks"/>): by the
    /// house's shares, never all of a room, no model twice where another of its kind was not used yet.
    /// </summary>
    public class ContainerLooksTests
    {
        static List<PropPlacement> Containers(LevelLayout l) => l.Props.Where(p => PropLooks.BrokenOf(p.Kind) + PropLooks.PlainOf(p.Kind) > 0).ToList();

        [Test]
        public void HousesKeepAShareOfTheirContainersOpenBreakSomeAndCloseSome()
        {
            foreach (var houses in TestHouses.Corpus(40).Where(l => l.Kind != HouseKind.TestRooms).GroupBy(l => l.Kind))
            {
                var share = new ContainerLookSettings().Of(houses.Key);
                var all = houses.SelectMany(Containers).ToList();
                if (all.Count < 150) continue; // (too few to measure a share by)
                float broken = all.Count(p => PropLooks.IsBroken(p.Look)) / (float)all.Count, plain = all.Count(p => PropLooks.IsPlain(p.Look)) / (float)all.Count;
                TestContext.WriteLine($"{houses.Key}: {all.Count} containers, broken {broken:P0} (of {share.Broken:P0}), look-alikes {plain:P0} (of {share.Plain:P0})");
                // (under the share: a room keeps one that opens, the kinds without other models open too)
                Assert.That(broken, Is.InRange(share.Broken * 0.5f, share.Broken * 1.1f), $"{houses.Key}: broken");
                Assert.That(plain, Is.InRange(share.Plain * 0.45f, share.Plain * 1.1f), $"{houses.Key}: look-alikes");
            }
        }

        [Test]
        public void EveryRoomWithContainersKeepsOneThatOpens()
        {
            foreach (var l in TestHouses.Corpus(12))
                foreach (var room in Containers(l).GroupBy(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Id ?? -1))
                    Assert.IsTrue(room.Any(p => p.Look == PropLooks.Works), $"house {l.Seed}, room {room.Key}: none of its {room.Count()} containers opens");
        }

        [Test]
        public void ThePiecesAreModelsThatExistTheMapsFlatAndTheWaysUpAreLeftAlone()
        {
            foreach (var l in TestHouses.Corpus(12))
                foreach (var p in l.Props)
                {
                    if (p.Look == PropLooks.Works) continue;
                    CollectionAssert.Contains(PropLooks.Of(p.Kind).ToList(), p.Look, $"{p.Kind}: no such model");
                    Assert.IsFalse(l.IsClimbPiece(p.Position), $"house {l.Seed}: a step of a way up, {p.Kind}");
                    foreach (var note in l.SealedNotes)
                        if (ContainerLooks.LiesOn(p, note.Note, out _)) Assert.IsTrue(PropLooks.HasRoom(p.Kind, p.Look), $"house {l.Seed}: a hatch code's note under what fell on {p.Kind}{PropLooks.Suffix(p.Look)}");
                    if (ContainerLooks.Laden(l, p)) Assert.IsTrue(PropLooks.HasRoom(p.Kind, p.Look), $"house {l.Seed}: things lie on {p.Kind}{PropLooks.Suffix(p.Look)}, which has no room for them");
                    Assert.IsTrue(l.MapFlat < 0 || HouseFeatures.FlatAt(l, p.Position) != l.MapFlat, $"house {l.Seed}: the shelter map's flat, {p.Kind}");
                }
        }

        [Test]
        public void AHouseGoesThroughAKindsModelsInTurn()
        {
            foreach (var l in TestHouses.Corpus(12))
                foreach (var kind in Containers(l).Where(p => p.Look != PropLooks.Works).GroupBy(p => (p.Kind, broken: PropLooks.IsBroken(p.Look))))
                {
                    int models = kind.Key.broken ? PropLooks.BrokenOf(kind.Key.Kind) : PropLooks.PlainOf(kind.Key.Kind);
                    var used = PropLooks.Of(kind.Key.Kind).Where(k => PropLooks.IsBroken(k) == kind.Key.broken).Select(k => kind.Count(p => p.Look == k)).ToList();
                    Assert.AreEqual(models, used.Count);
                    // (a piece with things on it skips the models without room for them)
                    if (PropLooks.Of(kind.Key.Kind).Any(k => !PropLooks.HasRoom(kind.Key.Kind, k))) continue;
                    Assert.LessOrEqual(used.Max() - used.Min(), 1, $"house {l.Seed}: {kind.Key.Kind} repeats a model while another was used less");
                }
        }

        [Test]
        public void WithNoSharesEveryContainerOpens()
        {
            var l = LevelGenerator.Generate(4711, 1, new BuildingSettings { Containers = new ContainerLookSettings { Shares = new ContainerShare[0] } });
            Assert.IsTrue(l.Props.All(p => p.Look == PropLooks.Works));
        }

        [Test]
        public void TheNamesOfTheModelsComeApartAgain()
        {
            foreach (byte look in PropLooks.Of(PropKind.Desk))
            {
                Assert.AreNotEqual("", PropLooks.Suffix(look));
                Assert.AreEqual("desk", PropLooks.BaseName("desk" + PropLooks.Suffix(look)));
                Assert.AreNotEqual(PropLooks.IsBroken(look), PropLooks.IsPlain(look));
            }
            Assert.AreEqual("_broken1", PropLooks.Suffix(PropLooks.Broken(0)));
            Assert.AreEqual("_plain1", PropLooks.Suffix(PropLooks.Plain(0)));
            Assert.AreEqual("Desk", PropLooks.BaseName("Desk"));
            Assert.AreEqual("sofa_02", PropLooks.BaseName("sofa_02"), "a number of its own is no look");
            foreach (var kind in PropLooks.Kinds())
            {
                CollectionAssert.Contains(PropOpening.Opens, kind, "only what opens needs a model that does not");
                Assert.That(PropLooks.BrokenOf(kind), Is.InRange(3, 5), $"{kind}: broken models");
            }
        }
    }
}
