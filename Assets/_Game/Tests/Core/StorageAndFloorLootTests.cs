using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Loot lies on the floor too (not only on desks and shelves), workers lift loot off tables, and the storage room's racks
    /// are empty pallet racks with places for the workers' loot.
    /// </summary>
    public class StorageAndFloorLootTests
    {
        [Test]
        public void SomeLootLiesOnTheFloorClearOfTheFurniture()
        {
            int all = 0, floor = 0;
            int seed = 0;
            foreach (var l in TestHouses.Corpus(24).Where(h => h.LevelIndex is >= 1 and <= 4))
            {
                seed++;
                foreach (var x in LootPlanner.Plan(l, new System.Random(seed)))
                {
                    all++;
                    int f = LevelLayout.FloorOf(x.Position.y + 0.1f);
                    if (x.Position.y - LevelLayout.FloorY(f) > 0.1f) continue;
                    floor++;
                    // the furnisher's own floor spots (by boxes, in a stall, the storage room's pile) lie by furniture on purpose
                    if (l.ItemSpots.Any(s => (s - x.Position).sqrMagnitude < 0.01f)) continue;
                    Assert.IsTrue(LootPlanner.ClearOfFurniture(l, x.Position, f, 0.3f), $"seed {seed}: loot on the floor at {x.Position} lies in furniture");
                }
            }
            Assert.That(floor, Is.GreaterThan(all / 10), $"{floor} of {all} on the floor");
            // (the apartment block's real-sized flats have fewer tables and shelves: more of their loot lies on the floor)
            Assert.That(floor, Is.LessThan(all * 3 / 5), $"{floor} of {all} on the floor");
        }

        [Test]
        public void TheGripperComesDownOnATableTopForALift()
        {
            foreach (float surface in new[] { 0.45f, 0.75f, 0.92f, CargoMotion.LiftMax })
            {
                var on = CargoMotion.At((CargoMotion.DownAt + CargoMotion.UpFrom) / 2f, SwingKind.Lift, surface);
                Assert.AreEqual(surface + CargoMotion.FloorHeight + CargoMotion.GripHeight, on.Hand.y, 1e-3f, $"the gripper on a thing on a {surface} m top");
                Assert.AreEqual(CargoMotion.StandOff(SwingKind.Lift), on.Hand.z, 1e-3f, "where the item lies");
            }
            Assert.AreEqual(SwingKind.Pickup, LootErrands.TakeKind(0.02f));
            Assert.AreEqual(SwingKind.Lift, LootErrands.TakeKind(0.76f));
            // on a desk it is a candidate; on the next floor up it is not
            var items = new[] { new Vector3(1f, 0.76f, 0f), new Vector3(0.5f, 3.52f, 0f) };
            Assert.AreEqual(0, LootErrands.Nearest(Vector3.zero, items, 6f));
            Assert.AreEqual(-1, LootErrands.Nearest(Vector3.zero, new[] { items[1] }, 6f));
        }

        [Test]
        public void TheStorageRoomHasEmptyRacksWithPlacesForLoot()
        {
            int rooms = 0;
            foreach (var l in TestHouses.Corpus(TestHouses.CorpusSize))
            {
                if (rooms == 8) break;
                int seed = l.Seed;
                if (l.StorageRoom < 0) continue;
                rooms++;
                var inRoom = l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Id == l.StorageRoom).Select(p => p.Kind).ToList();
                Assert.IsFalse(inRoom.Contains(PropKind.Shelf), $"seed {seed}: a shelf with boxes in the storage room");
                Assert.IsFalse(inRoom.Contains(PropKind.MetalShelving), $"seed {seed}: shelving with boxes in the storage room");
                int shelfDrops = l.StorageDrops.Count(d => d.Shelf);
                Assert.AreEqual(inRoom.Count(k => k == PropKind.StorageRack) * 3, shelfDrops, $"seed {seed}: three places on each rack's bottom deck");
            }
            Assert.That(rooms, Is.GreaterThan(0), "no house with a storage room");
        }

        [Test]
        public void AStorageRoomHasNoWindowsAndStandsItsRacks()
        {
            // a storeroom alone in its block had windows on three walls, and a rack (tall) stands in front of none of them:
            // crates and drums only (play of 2026-12-06)
            int rooms = 0, racked = 0;
            foreach (var l in TestHouses.Corpus(TestHouses.CorpusSize))
            {
                if (l.Plan == null) continue;
                foreach (var (pos, yaw, _, _, _) in LevelGeometry.WindowCuts(l))
                {
                    var room = l.Plan.RoomAt(pos + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.3f); // (the room it lights)
                    Assert.AreNotEqual(RoomType.Storage, room?.Type, $"seed {l.Seed}: a window in a storage room");
                }
                foreach (var room in l.Plan.Rooms.Where(r => r.Type == RoomType.Storage))
                {
                    rooms++;
                    if (l.Props.Any(p => p.Kind == PropKind.StorageRack && l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Id == room.Id)) racked++;
                }
            }
            Assert.That(rooms, Is.GreaterThan(0), "no house with a storage room");
            Assert.GreaterOrEqual(racked, rooms * 0.9f, $"storage rooms with a rack: {racked} of {rooms}");
        }
    }
}
