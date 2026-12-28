using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The salesman in the game (Tools/Blender/salesmen, SalesmanBuilder): a soda water machine that rolls, rocks and shoves its tray at people.</summary>
    public class SalesmanTests
    {
        MachineRun m_Run;
        VendorBody m_Vendor;

        [SetUp]
        public void Make()
        {
            m_Run = new MachineRun("Salesman");
            m_Vendor = m_Run.Part<VendorBody>();
        }

        [TearDown]
        public void Drop() => m_Run.Dispose();

        Vector3 Middle(Transform on, string part) => m_Run.Local(on.GetComponentsInChildren<Renderer>().First(r => r.name == part).bounds.center);

        [Test]
        public void ItIsMadeOfPartsWithMapsOfItsOwn()
        {
            var shell = MachineRun.Shell("Salesman");
            Assert.IsEmpty(shell.GetComponentsInChildren<Renderer>(true), "no model in the shell");
            Assert.AreEqual(RobotKind.Salesman, shell.GetComponent<Detector>().Kind);
            var bare = new[] { "Glass", "TrayGlass", "Lamp", "Eye" };
            var parts = m_Run.Body.GetComponentsInChildren<Renderer>(true);
            foreach (string name in bare) Assert.IsTrue(parts.Any(r => r.name == name), name);
            foreach (var r in parts.Where(r => !bare.Contains(r.name)))
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name} {map}");
            foreach (string name in new[] { "Glass", "TrayGlass" })
                Assert.GreaterOrEqual(parts.First(r => r.name == name).sharedMaterial.renderQueue, 3000, name + " is seen through");
        }

        [Test]
        public void ItStandsOnItsCastorsAndLooksAhead()
        {
            m_Run.For(1f);
            for (int i = 0; i < 4; i++)
            {
                var wheel = m_Vendor.Wheels[i];
                var hub = m_Run.Local(wheel.position);
                var rim = wheel.GetComponentInChildren<Renderer>().bounds;
                Assert.AreEqual(VendorSway.WheelRadius, hub.y, 0.004f, wheel.name);
                Assert.AreEqual(0f, rim.min.y, 0.008f, wheel.name + " on the floor");
                Assert.Less(Vector3.Distance(rim.center, wheel.position), 0.02f, wheel.name + " about its own hub");
                Assert.AreEqual(i % 2 == 0 ? -1f : 1f, Mathf.Sign(hub.x), "the even ones are its left");
                Assert.AreEqual(i < 2 ? 1f : -1f, Mathf.Sign(hub.z), "the first two are in front");
            }
            var lens = m_Run.Local(m_Run.Body.Lens[0].bounds.center);
            Assert.Greater(lens.z, 0.24f, "the lens is at its front");
            Assert.Less(Vector3.Distance(lens, m_Run.Local(m_Run.Body.Eye.position)), 0.03f, "it sees from its lens");
        }

        [Test]
        public void ItsCastorsRollAsFarAsItGoes()
        {
            m_Run.For(1f, 1.3f);
            float rolled = 0f;
            var before = m_Vendor.Wheels[0].localRotation;
            m_Run.For(0.5f, 1.3f, 0f, () =>
            {
                rolled += Quaternion.Angle(before, m_Vendor.Wheels[0].localRotation);
                before = m_Vendor.Wheels[0].localRotation;
            });
            Assert.AreEqual(0.65f / VendorSway.WheelRadius * Mathf.Rad2Deg, rolled, 25f);
        }

        [Test]
        public void ItShovesTheTrayOutLevelAndTheArmHoldsTogether()
        {
            m_Run.Told(RobotState.Chase);
            m_Run.For(2f);
            float ready = m_Run.Local(m_Vendor.Tray.position).z, drawn = ready, shoved = ready, tilt = 0f, apart = 0f;
            float upper = Vector3.Distance(m_Vendor.Upper.position, m_Vendor.Lower.position), fore = Vector3.Distance(m_Vendor.Lower.position, m_Vendor.Tray.position);
            m_Run.Anim.Telegraph(AttackKind.Pester, 0.25f);
            m_Run.For(1f, each: () =>
            {
                float z = m_Run.Local(m_Vendor.Tray.position).z;
                (drawn, shoved) = (Mathf.Min(drawn, z), Mathf.Max(shoved, z));
                tilt = Mathf.Max(tilt, Mathf.Abs(m_Vendor.Tray.forward.y));
                apart = Mathf.Max(apart, Mathf.Abs(Vector3.Distance(m_Vendor.Upper.position, m_Vendor.Lower.position) - upper)
                    + Mathf.Abs(Vector3.Distance(m_Vendor.Lower.position, m_Vendor.Tray.position) - fore));
            });
            Assert.Less(drawn, ready - 0.02f, "drawn back");
            Assert.Greater(shoved, ready + 0.06f, "shoved at them");
            Assert.Less(tilt, 0.01f, "nothing slides off it");
            Assert.Less(apart, 1e-3f);
        }

        [Test]
        public void TheHornTurnsAboutItsFootAndTheFlapOpensOutwards()
        {
            var foot = m_Vendor.Horn.localPosition;
            float left = 0f, right = 0f, open = 0f;
            float shut = Middle(m_Vendor.Flap, "Flap").z;
            m_Run.For(40f, each: () =>
            {
                float x = Middle(m_Vendor.Horn, "Horn").x;
                (left, right) = (Mathf.Min(left, x), Mathf.Max(right, x));
            });
            Assert.Greater(right - left, 0.05f);
            Assert.AreEqual(foot, m_Vendor.Horn.localPosition);
            m_Run.Told(RobotState.Chase);
            m_Run.Anim.Telegraph(AttackKind.Pester, 0.25f);
            m_Run.For(1f, each: () => open = Mathf.Max(open, -Mathf.DeltaAngle(0f, m_Vendor.Flap.localEulerAngles.x)));
            Assert.Greater(open, 12f);
            m_Vendor.Flap.localRotation = Quaternion.Euler(-30f, 0f, 0f);
            Assert.Greater(Middle(m_Vendor.Flap, "Flap").z, shut + 0.005f, "outwards");
        }

        [Test]
        public void SwitchedOffItSinksGoesDarkAndStands()
        {
            m_Run.For(1f);
            Assert.AreSame(m_Vendor.LampLit, m_Vendor.Lamp.sharedMaterial);
            float held = m_Run.Local(m_Vendor.Tray.position).y;
            m_Run.Told(RobotState.Patrol, hacked: true);
            m_Run.For(16f);
            Assert.AreSame(m_Vendor.LampDark, m_Vendor.Lamp.sharedMaterial);
            Assert.Less(m_Run.Local(m_Vendor.Tray.position).y, held - 0.08f);
            foreach (var t in m_Run.Body.GetComponentsInChildren<Transform>()) t.hasChanged = false;
            m_Run.For(1f);
            foreach (var t in new[] { m_Vendor.Horn, m_Vendor.Upper, m_Vendor.Lower, m_Vendor.Tray, m_Vendor.Flap, m_Vendor.Glass }.Concat(m_Vendor.Wheels))
                Assert.IsFalse(t.hasChanged, t.name + " is written for nothing");
        }
    }
}
