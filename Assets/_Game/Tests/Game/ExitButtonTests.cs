using System.Linq;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The storage room's exit button: its prefab, its spot beside the door on the room's side, one per locked storage room.</summary>
    public class ExitButtonTests
    {
        [TearDown]
        public void ClearLevel() => ActiveLevel.Clear(); // (a house left built stood in the way of later tests' rays)

        [Test]
        public void TheStorageRoomHasAnExitButtonInsideBesideItsDoor()
        {
            var art = AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");
            Assert.IsNotNull(art.ExitButton, "no ExitButton prefab");
            var button = art.ExitButton.GetComponent<ExitButton>();
            Assert.IsNotNull(button.Cap);
            Assert.IsNotNull(button.Lamp);
            Assert.AreEqual(UseKind.ExitButton, button.Kind);
            Assert.AreEqual(0f, button.HoldTime, "one press, no hold");
            // beside the doorway, on the room's side of the wall, at a hand's height
            var door = new Vector3(10f, 0f, 5f);
            var inward = Vector3.forward;
            var along = Vector3.right;
            float clear = LevelMetrics.ClearWidth(LevelMetrics.DoorWidth);
            foreach (float side in new[] { 1f, -1f })
            {
                var at = ExitButton.Spot(door, inward, along, clear, side);
                Assert.IsTrue(AutoDoor.IsInside(door, inward, at), "inside the room");
                Assert.Greater(Mathf.Abs(at.x - door.x), clear / 2f + 0.15f, "clear of the door's frame");
                Assert.That(at.y, Is.InRange(1f, 1.3f));
                Assert.That(at.z - door.z, Is.InRange(LevelMetrics.WallThickness / 2f, LevelMetrics.WallThickness / 2f + 0.05f), "on the wall's face");
            }
            // built with a house that locks its storage room: one button, in that room, within reach of the door
            int found = 0;
            // (the shared houses other tests make too: two that lock their storage room, one that does not)
            var sample = TestHouses.Sample.ToList();
            foreach (var l in sample.Where(StorageRooms.Locked).Take(2).Concat(sample.Where(h => !StorageRooms.Locked(h)).Take(1)))
            {
                int seed = l.Seed;
                ActiveLevel.Load(l, art);
                var buttons = ActiveLevel.Root.GetComponentsInChildren<ExitButton>();
                if (!StorageRooms.Locked(l)) { Assert.IsEmpty(buttons, $"seed {seed}: no locked storage room, no button"); continue; }
                Assert.AreEqual(1, buttons.Length, $"seed {seed}");
                found++;
                var b = buttons[0];
                Assert.AreEqual(l.StorageDoor, b.Door);
                Assert.AreEqual(l.StorageRoom, l.Plan.RoomAt(b.transform.position + b.transform.forward * 0.4f)?.Id, $"seed {seed}: the button is not in the storage room");
                var d = ActiveLevel.Root.GetComponentsInChildren<AutoDoor>().First(a => a.Storage); // (no OnEnable in an edit mode test: AutoDoor.All is empty)
                Assert.Less((b.transform.position - d.transform.position).magnitude, 2.2f, "by the door");
                // the door itself is no lock to work on any more, from either side
                Assert.IsFalse(((IReachTarget)d).CanReach(b.transform.position + b.transform.forward * 0.5f));
            }
            Assert.Greater(found, 0, "none of the test houses locks its storage room");
        }
    }
}
