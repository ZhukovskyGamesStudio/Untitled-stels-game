using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A lidar's laser line stops at the first wall, however many bodies it passes on the way (Perception.BeamLength).</summary>
    public class LidarBeamTests
    {
        readonly List<GameObject> m_Made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in m_Made) if (go != null) Object.DestroyImmediate(go);
            m_Made.Clear();
        }

        GameObject Cube(Vector3 at, Vector3 size, Transform parent = null)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.transform.SetParent(parent, false);
            c.transform.position = at;
            c.transform.localScale = size;
            if (parent == null) m_Made.Add(c);
            return c;
        }

        [Test]
        public void StopsAtTheWallPastManyOfItsOwnParts([Values(0, 5, 20)] int parts)
        {
            // the device's own parts along the line (a robot is dozens of colliders), then a wall 4 m out
            var self = new GameObject("Self");
            m_Made.Add(self);
            for (int i = 0; i < parts; i++) Cube(new Vector3(0f, 0.3f, 0.2f + i * 0.15f), new Vector3(0.1f, 0.1f, 0.05f), self.transform);
            Cube(new Vector3(0f, 0.3f, 4.1f), new Vector3(2f, 2f, 0.2f));
            Physics.SyncTransforms();
            float length = Perception.BeamLength(new Vector3(0f, 0.3f, 0f), Vector3.forward, 6f, self.transform);
            Assert.That(length, Is.EqualTo(4f).Within(0.02f), "the line must end on the wall's face");
        }

        [Test]
        public void SomethingElseOnTheWayStopsIt()
        {
            Cube(new Vector3(0f, 0.3f, 1.55f), new Vector3(0.4f, 0.4f, 0.1f));   // a chair's leg
            Cube(new Vector3(0f, 0.3f, 4.1f), new Vector3(2f, 2f, 0.2f));
            Physics.SyncTransforms();
            Assert.That(Perception.BeamLength(new Vector3(0f, 0.3f, 0f), Vector3.forward, 6f, null), Is.EqualTo(1.5f).Within(0.02f));
        }

        [Test]
        public void NothingOnTheWayKeepsTheRange()
        {
            Physics.SyncTransforms();
            Assert.That(Perception.BeamLength(new Vector3(0f, 50.3f, 0f), Vector3.forward, 6f, null), Is.EqualTo(6f).Within(1e-4f));
        }
    }
}
