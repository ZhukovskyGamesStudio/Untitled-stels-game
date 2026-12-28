using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The exterminator in the game (Tools/Blender/exterminators, ExterminatorBuilder): a gas stove whose every part turns about its own joint.</summary>
    public class ExterminatorTests
    {
        MachineRun m_Run;
        StoveBody m_Stove;

        [SetUp]
        public void Make()
        {
            m_Run = new MachineRun("Exterminator");
            m_Stove = m_Run.Part<StoveBody>();
        }

        [TearDown]
        public void Drop() => m_Run.Dispose();

        static Bounds Shown(Transform pivot) => pivot.GetComponentInChildren<MeshRenderer>().bounds;

        [Test]
        public void ItIsMadeOfPartsWithMapsOfItsOwn()
        {
            var shell = MachineRun.Shell("Exterminator");
            Assert.IsEmpty(shell.GetComponentsInChildren<Renderer>(true), "no model in the shell");
            Assert.AreEqual(RobotKind.Exterminator, shell.GetComponent<Detector>().Kind);
            var body = shell.GetComponent<RobotParts>().Definition.Body;
            var parts = body.GetComponentsInChildren<Renderer>(true).Except(body.Lens).ToArray();
            Assert.AreEqual(15, parts.Length);
            foreach (var r in parts)
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name} {map}");
        }

        [Test]
        public void ItStandsOnItsFourOddWheelsAndLooksAhead()
        {
            m_Run.For(1f);
            for (int i = 0; i < 4; i++)
            {
                var rim = Shown(m_Stove.Wheels[i]);
                Assert.AreEqual(0f, rim.min.y, 0.012f, $"wheel {i} on the floor");
                Assert.AreEqual(StovePressure.Wheels[i].y, rim.extents.y, 0.006f, $"wheel {i}: its own radius");
                Assert.Less(Vector3.Distance(rim.center, m_Stove.Wheels[i].position), 0.04f, $"wheel {i} about its own hub");
            }
            var lens = m_Run.Local(m_Run.Body.Lens[0].bounds.center);
            Assert.Less(Vector3.Distance(lens, m_Run.Local(m_Run.Body.Eye.position)), 0.03f, "it sees from its lens");
            Assert.Greater(lens.z, 0f, "at its front");
            Assert.That(lens.y, Is.InRange(1.15f, 1.4f));
        }

        [Test]
        public void TheEyeGoesWithTheMask()
        {
            float left = 1f, right = -1f, turned = 0f;
            var rest = m_Run.Local(m_Run.Body.Eye.position).x;
            m_Run.For(20f, each: () =>
            {
                float x = m_Run.Local(m_Run.Body.Eye.position).x, yaw = m_Stove.Pressure.Mask.y;
                if (Mathf.Abs(yaw) > 8f) Assert.AreEqual(Mathf.Sign(yaw), Mathf.Sign(x - rest), "it looks where the rule says");
                (left, right, turned) = (Mathf.Min(left, x), Mathf.Max(right, x), Mathf.Max(turned, Mathf.Abs(yaw)));
                Assert.Less(Vector3.Distance(m_Run.Body.Eye.position, m_Run.Body.Lens[0].bounds.center), 0.03f);
            });
            Assert.Greater(turned, 8f);
            Assert.Greater(right - left, 0.02f, "it looks about");
        }

        [Test]
        public void TheGasBlowsTheDoorDownInFrontOfIt()
        {
            m_Run.For(1f);
            var shut = Shown(m_Stove.Door);
            float hose = m_Run.Local(Shown(m_Stove.Hoses[0]).center).z;
            m_Run.Anim.Telegraph(AttackKind.Gas, 0.5f);
            m_Run.For(0.48f);
            Assert.AreEqual(shut.max.y, Shown(m_Stove.Door).max.y, 0.02f, "shut until the blow");
            Assert.Less(m_Run.Local(Shown(m_Stove.Hoses[0]).center).z, hose, "the hoses rear back");
            m_Run.For(0.3f);
            var open = Shown(m_Stove.Door);
            Assert.Greater(m_Run.Local(open.max).z, m_Run.Local(shut.max).z + 0.2f, "it lies out in front");
            Assert.Less(open.max.y, shut.max.y - 0.14f); // (72 degrees: its rim and the handle stand up from it)
            Assert.Greater(open.min.y, 0.1f, "over the floor");
            m_Run.For(2f);
            Assert.AreEqual(shut.max.y, Shown(m_Stove.Door).max.y, 0.02f, "and shuts");
        }

        [Test]
        public void TheCapsHopStraightOffTheirBurners()
        {
            m_Run.For(0.5f);
            var rest = m_Stove.Caps.Select(c => c.localPosition).ToArray();
            m_Run.Anim.Telegraph(AttackKind.Gas, 0.5f);
            var highest = new float[4];
            m_Run.For(0.8f, each: () =>
            {
                for (int i = 0; i < 4; i++)
                {
                    highest[i] = Mathf.Max(highest[i], m_Stove.Pressure.Hops[i]);
                    Assert.Less(Vector2.Distance(new Vector2(rest[i].x, rest[i].z), new Vector2(m_Stove.Caps[i].localPosition.x, m_Stove.Caps[i].localPosition.z)), 1e-4f);
                    Assert.Less(Vector3.Distance(Shown(m_Stove.Caps[i]).center, m_Stove.Caps[i].position), 0.02f, $"cap {i} about its own middle");
                }
            });
            Assert.IsTrue(highest.All(h => h > 0.005f), string.Join(", ", highest));
        }

        [Test]
        public void TheNeedlesClimbClockwiseAboutTheirPins()
        {
            m_Run.For(3f);
            var was = m_Stove.Needles.Select(n => n.localEulerAngles.z).ToArray();
            foreach (var n in m_Stove.Needles) Assert.Less(Vector3.Distance(Shown(n).center, n.position), 0.05f, "on its own pin");
            m_Run.Anim.Telegraph(AttackKind.Gas, 0.5f);
            var turned = new float[2];
            m_Run.For(0.48f, each: () =>
            {
                for (int i = 0; i < 2; i++)
                {
                    float z = m_Stove.Needles[i].localEulerAngles.z;
                    turned[i] += Mathf.DeltaAngle(was[i], z);
                    was[i] = z;
                }
            });
            Assert.IsTrue(turned.All(t => t > 50f), "clockwise as one reads the gauge, into the red");
        }

        [Test]
        public void TheWheelsGoAsFarAsItDoes()
        {
            m_Run.For(1f, 1f);
            var rolled = new float[4];
            var was = m_Stove.Pressure.Rolled.ToArray();
            m_Run.For(2f, 1f, each: () =>
            {
                for (int i = 0; i < 4; i++)
                {
                    rolled[i] += Mathf.DeltaAngle(was[i], m_Stove.Pressure.Rolled[i]);
                    was[i] = m_Stove.Pressure.Rolled[i];
                    Assert.Less(Quaternion.Angle(Quaternion.Euler(was[i], 0f, 0f), m_Stove.Wheels[i].localRotation), 0.1f, "turned once, by the rule only");
                }
            });
            for (int i = 0; i < 4; i++) Assert.AreEqual(2f, rolled[i] * Mathf.Deg2Rad * StovePressure.Wheels[i].y, 0.05f, $"wheel {i}");
        }

        [Test]
        public void SwitchedOffItStops()
        {
            m_Run.For(2f, 1f);
            m_Run.Told(RobotState.Patrol, hacked: true);
            m_Run.For(12f);
            Assert.IsTrue(m_Stove.Pressure.Still);
            // (what is put by hand stays: nothing is written any more)
            var parts = m_Stove.Wheels.Concat(m_Stove.Caps).Concat(m_Stove.Hoses).Concat(m_Stove.Needles).Append(m_Stove.Mask).Append(m_Stove.Door).ToArray();
            var mark = Quaternion.Euler(1f, 2f, 3f);
            foreach (var t in parts) t.localRotation = mark;
            m_Run.For(1f);
            foreach (var t in parts) Assert.Less(Quaternion.Angle(mark, t.localRotation), 0.1f, t.name);
            Assert.IsTrue(m_Stove.Pressure.Still);
            m_Run.Told(RobotState.Patrol);
            m_Run.For(3f);
            Assert.IsFalse(m_Stove.Pressure.Still);
        }
    }
}
