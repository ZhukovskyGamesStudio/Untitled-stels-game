using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    public class ConspiracyRoomTests
    {
        static readonly Dictionary<int, LevelLayout> s_Houses = new();

        /// <summary>A conspiracy theorist's house of a few seeds, each generated once a run.</summary>
        static IEnumerable<LevelLayout> Houses()
        {
            foreach (int seed in new[] { 11, 23, 37, 41, 58, 73, 97, 131 })
            {
                if (!s_Houses.TryGetValue(seed, out var l)) s_Houses[seed] = l = LevelGenerator.Generate(seed, 4, conspiracy: true);
                yield return l;
            }
        }

        [Test]
        public void MostHousesOfTheTheoristHaveHisRoomAndNoOtherHouseDoes()
        {
            var houses = Houses().Where(h => h.Floors > 1).ToList();
            Assert.That(houses.Count(h => h.Objective == ObjectiveKind.Conspiracy), Is.GreaterThanOrEqualTo(houses.Count * 2 / 3), "a room found in most houses of two floors and more");
            var plain = LevelGenerator.Generate(23, 4);
            Assert.AreNotEqual(ObjectiveKind.Conspiracy, plain.Objective);
            Assert.AreEqual(-1, plain.SealedRoom);
        }

        [Test]
        public void TheRoomIsBoardedUpAndItsHatchIsOverItUpstairs()
        {
            foreach (var l in Houses().Where(h => h.Objective == ObjectiveKind.Conspiracy))
            {
                var room = l.Plan.Rooms[l.SealedRoom];
                var doors = l.Doorways.Where(d => d.Kind == EdgeType.Door && (d.RoomA == room.Id || d.RoomB == room.Id)).ToList();
                Assert.AreEqual(1, doors.Count, $"{l.Seed}: a dead end");
                Assert.AreEqual(doors.Count, l.BoardedDoors.Count, $"{l.Seed}: every door of it boarded up");
                foreach (int b in l.BoardedDoors)
                {
                    Assert.IsFalse(l.LockedDoors.Contains(b), "no lock to hack on a boarded door");
                    Assert.IsTrue(doors.Any(d => (d.Position - l.AutoDoors[b].position).sqrMagnitude < 0.1f), "the boarded door is the room's");
                }
                Assert.AreEqual(room.Floor + 1, LevelLayout.FloorOf(l.SealedHatch.y + 0.1f), $"{l.Seed}: the hatch upstairs");
                var hole = l.SealedHole;
                foreach (var p in new[] { hole.min, hole.max, new Vector2(hole.xMin, hole.yMax), new Vector2(hole.xMax, hole.yMin), hole.center })
                {
                    var q = Vector2.Lerp(p, hole.center, 0.05f);
                    Assert.AreEqual(room.Id, l.Plan.RoomAt(new Vector3(q.x, LevelLayout.FloorY(room.Floor) + 0.3f, q.y))?.Id, $"{l.Seed}: the hole over the room");
                    Assert.IsNotNull(l.Plan.RoomAt(new Vector3(q.x, l.SealedHatch.y + 0.3f, q.y)), $"{l.Seed}: the hatch in a room upstairs");
                }
                var exit = l.SealedClimb[3];
                Assert.IsNotNull(l.Plan.RoomAt(exit + Vector3.up * 0.3f), $"{l.Seed}: off the ladder onto a floor");
                Assert.AreEqual(room.Id, l.Plan.RoomAt(l.SealedClimb[0] + Vector3.up * 0.3f)?.Id, $"{l.Seed}: the ladder's foot in the room");
            }
        }

        [Test]
        public void TwoTrueNotesAndTwoDecoysLieOutsideAndNoRobotGoesIn()
        {
            foreach (var l in Houses().Where(h => h.Objective == ObjectiveKind.Conspiracy))
            {
                Assert.AreEqual(4, l.SealedNotes.Count, $"{l.Seed}");
                for (int part = 0; part < 2; part++)
                {
                    var mine = l.SealedNotes.Where(n => n.Alphabet == ConspiracyRoom.Alphabets[part]).ToList();
                    Assert.AreEqual(2, mine.Count, "a true note and a decoy for each lock");
                    Assert.AreEqual(1, mine.Count(n => n.Prop == part && n.Code == l.SealedCodes[part]), "one true");
                    Assert.AreEqual(1, mine.Count(n => n.Prop == -1 && n.Code != l.SealedCodes[part]), "one decoy, another code");
                }
                foreach (var n in l.SealedNotes)
                    Assert.AreNotEqual(l.SealedRoom, l.Plan.RoomAt(n.Note + Vector3.up * 0.3f)?.Id, "a note never inside the room it opens");
                Assert.AreEqual(2, l.SealedLoot.Count);
                foreach (var p in l.SealedLoot) Assert.AreEqual(l.SealedRoom, l.Plan.RoomAt(p + Vector3.up * 0.3f)?.Id, "the loot inside");
                foreach (var p in l.PatrolPoints) Assert.AreNotEqual(l.SealedRoom, l.Plan.RoomAt(p + Vector3.up * 0.3f)?.Id, "no patrol inside");
                foreach (var s in l.RobotSpawns)
                    if (!RobotRoster.IsDevice(s.Kind)) Assert.AreNotEqual(l.SealedRoom, l.Plan.RoomAt(s.Position + Vector3.up * 0.3f)?.Id, $"{l.Seed}: no robot shut in ({s.Kind})");
            }
        }

        [Test]
        public void FoundClothesListsReadBackAsTheyWereWritten()
        {
            var set = Player.ClothesUnlocks.Parse("trench, nonsense,parka");
            CollectionAssert.AreEquivalent(new[] { "parka", "trench" }, set);
            Assert.AreEqual("parka,trench", Player.ClothesUnlocks.Format(set));
            Assert.IsTrue(Player.ClothesUnlocks.IsTop("parka"));
            Assert.IsFalse(Player.ClothesUnlocks.IsTop("flares"));
            foreach (var item in Player.ClothesUnlocks.Found) Assert.That(Player.HumanLookRules.WearSlotOf(item), Is.InRange(0, 1), $"{item}: a top or trousers of the look editor");
        }
    }
}
