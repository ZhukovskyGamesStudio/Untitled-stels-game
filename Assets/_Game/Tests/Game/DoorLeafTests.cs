using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A door's leaf has one collider that goes where the leaf goes (<see cref="DoorLeaf"/>): shut, it stops everything; open,
    /// bodies go through it and looks are still stopped by it.
    /// </summary>
    public class DoorLeafTests
    {
        static readonly string[] Doors = { "AutoDoor", "StorageDoor", "VehicleDoor", "ClinicDoor", "ClinicSwingDoor", "EntranceDoor", "ExteriorDoor", "FlatDoor", "NarrowDoor", "ShopDoor", "WoodDoor", "WoodDoubleDoor", "VaultDoor" };
        static readonly string[] Hung = { "ClinicDoor", "ClinicSwingDoor", "EntranceDoor", "FlatDoor", "NarrowDoor", "ShopDoor", "WoodDoor", "WoodDoubleDoor" };

        GameObject m_Root;

        [TearDown]
        public void TearDown() { if (m_Root != null) Object.DestroyImmediate(m_Root); }

        AutoDoor Put(string name)
        {
            m_Root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Level/{name}.prefab"), new Vector3(500f, 0f, 500f), Quaternion.Euler(0f, 30f, 0f));
            return m_Root.GetComponent<AutoDoor>();
        }

        static void Show(AutoDoor door, float open)
        {
            if (door.Swing != null) door.ShowSwing(open, open); else door.ShowSlide(open);
            Physics.SyncTransforms();
        }

        /// <summary>A ray through the doorway at <paramref name="x"/>, <paramref name="y"/> of the door, from 1.5 m before it to 1.5 m past it.</summary>
        static bool Through(AutoDoor door, float x, float y, int mask, out RaycastHit hit) =>
            Physics.Raycast(door.transform.TransformPoint(new Vector3(x, y, -1.5f)), door.transform.forward, out hit, 3f, mask, QueryTriggerInteraction.Ignore);

        /// <summary>How many of a grid of rays over the doorway something stops.</summary>
        static (int stopped, int all) Grid(AutoDoor door, int mask)
        {
            int stopped = 0, all = 0;
            for (float x = -door.Width / 2f + 0.01f; x < door.Width / 2f; x += 0.02f)
                for (float y = 0.05f; y < LevelMetrics.DoorHeight - 0.05f; y += 0.1f, all++)
                    if (Through(door, x, y, mask, out _)) stopped++;
            return (stopped, all);
        }

        [Test]
        public void AShutDoorLeavesNoSlit([ValueSource(nameof(Doors))] string name)
        {
            var door = Put(name);
            Show(door, 0f);
            var (stopped, all) = Grid(door, LevelMetrics.SolidMask);
            Assert.AreEqual(all, stopped, "every ray over the doorway is stopped");
        }

        [Test]
        public void AnOpenLeafStopsALookAndNoBody([ValueSource(nameof(Doors))] string name)
        {
            var door = Put(name);
            Show(door, 1f);
            foreach (var leaf in new[] { door.Leaf, door.LeafB })
            {
                if (leaf == null) continue;
                Assert.IsTrue(leaf.enabled, "never switched off");
                Assert.AreEqual(LevelMetrics.DoorLeafLayer, leaf.gameObject.layer);
                var middle = leaf.bounds.center;
                var across = leaf.transform.forward; // (the leaf is thin along its Z)
                Assert.IsTrue(Physics.Raycast(middle - across * 0.8f, across, out var seen, 0.8f, LevelMetrics.SightMask, QueryTriggerInteraction.Ignore) && seen.collider == leaf, "a look meets it where it stands");
                Assert.IsFalse(Physics.OverlapBox(middle, Vector3.one * 0.05f, leaf.transform.rotation, LevelMetrics.SolidMask, QueryTriggerInteraction.Ignore).Contains(leaf), "a body does not");
            }
        }

        [Test]
        public void TheColliderLiesOnItsLeaf([ValueSource(nameof(Doors))] string name, [Values(0f, 1f)] float open)
        {
            var door = Put(name);
            Show(door, open);
            foreach (var (leaf, part) in new[] { (door.Leaf, door.Swing != null ? door.Swing : door.PanelA), (door.LeafB, door.Swing != null ? door.SwingB : door.PanelB) })
            {
                if (leaf == null) continue;
                Assert.IsTrue(leaf.transform.IsChildOf(part), "it moves with it");
                Assert.IsNull(leaf.GetComponent<Renderer>(), "on an object of its own: renderers are moved between layers");
                var seen = part.GetComponentsInChildren<MeshRenderer>().OrderByDescending(r => r.bounds.size.sqrMagnitude).First().bounds;
                Assert.Less((seen.center - leaf.bounds.center).magnitude, 0.12f, "the leaf one sees");
            }
        }

        [Test]
        public void HungOnTheOtherJambItIsTheSame([ValueSource(nameof(Hung))] string name)
        {
            var door = Put(name);
            door.HingeRight();
            Show(door, 0f);
            var (stopped, all) = Grid(door, LevelMetrics.SolidMask);
            Assert.AreEqual(all, stopped, "shut, no slit");
            foreach (var leaf in new[] { door.Leaf, door.LeafB })
            {
                var s = leaf.transform.lossyScale;
                Assert.Greater(Mathf.Min(s.x, Mathf.Min(s.y, s.z)), 0.99f, "a box collider takes no negative scale");
            }
        }

        [Test]
        public void TheNarrowLeafStaysShutBesideTheOpenMainOne()
        {
            var door = Put("WoodDoor");
            Assert.IsTrue(door.SecondForRobots);
            door.ShowSwing(1f, 0f);
            Physics.SyncTransforms();
            Assert.AreEqual(LevelMetrics.DoorLeafLayer, door.Leaf.gameObject.layer);
            Assert.AreEqual(0, door.LeafB.gameObject.layer);
            float narrow = door.transform.InverseTransformPoint(door.LeafB.bounds.center).x;
            Assert.IsTrue(Through(door, narrow, 1f, LevelMetrics.SolidMask, out var hit) && hit.collider == door.LeafB);
            Assert.IsFalse(Through(door, 0f, 1f, LevelMetrics.SolidMask, out _), "the way past the main leaf is free");
        }

        [Test]
        public void NobodyCollidesWithAnOpenLeaf()
        {
            for (int layer = 0; layer < 32; layer++)
                Assert.IsTrue(Physics.GetIgnoreLayerCollision(LevelMetrics.DoorLeafLayer, layer), $"layer {layer}");
            Assert.AreEqual("DoorLeaf", LayerMask.LayerToName(LevelMetrics.DoorLeafLayer));
        }
    }
}
