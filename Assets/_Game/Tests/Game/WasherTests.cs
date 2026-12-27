using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The polluter in the game (Tools/Blender/polluters, PolluterBuilder): a washing machine that has goo on it only while it pours, and leaves it on the floor.</summary>
    public class WasherTests
    {
        const float Step = 1f / 60f;

        static GameObject Shell => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Robots/RobotPolluter.prefab");

        AssembledRobot m_Made;
        RobotAnimator m_Anim;
        RobotController m_Robot;
        RobotBody m_Body;
        WasherBody m_Washer;

        Transform At => m_Made.Go.transform;
        Vector3 Local(Vector3 world) => At.InverseTransformPoint(world);

        [SetUp]
        public void Make()
        {
            Scopes.Begin(Scope.House);
            m_Made = new AssembledRobot(Shell);
            m_Anim = At.GetComponent<RobotAnimator>();
            m_Robot = At.GetComponent<RobotController>();
            At.position = new Vector3(700f, 0f, 700f); // (away from anything another test left behind)
            m_Anim.Setup();
            m_Body = At.GetComponent<RobotParts>().Body;
            m_Washer = m_Body.GetComponent<WasherBody>();
        }

        [TearDown]
        public void Drop()
        {
            m_Made.Dispose();
            if (GooSheet.Now.Sheet != null) Object.DestroyImmediate(GooSheet.Now.Sheet.gameObject);
            Scopes.Begin(Scope.House);
        }

        void For(float seconds, float speed = 0f, bool pours = false, System.Action each = null)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                At.position += At.forward * (speed * Step);
                m_Anim.Tick(Step);
                if (pours) pours = m_Washer.StepPour(Step);
                each?.Invoke();
            }
        }

        [Test]
        public void ItIsMadeOfPartsWithMapsOfItsOwn()
        {
            Assert.IsEmpty(Shell.GetComponentsInChildren<Renderer>(true), "no model in the shell");
            Assert.AreEqual(RobotKind.Polluter, Shell.GetComponent<Detector>().Kind);
            var definition = Shell.GetComponent<RobotParts>().Definition;
            var goo = new Renderer[] { m_Washer.Film, m_Washer.Stream, m_Washer.Pool }.Select(r => r.name).ToList();
            foreach (var r in definition.Body.GetComponentsInChildren<Renderer>(true).Except(definition.Body.Lens))
                if (goo.Contains(r.name)) Assert.AreEqual("Stealth/Goo", r.sharedMaterial.shader.name, r.name);
                else
                    foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                        Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name} {map}");
            Assert.AreEqual("Stealth/Goo", m_Washer.FloorPrefab.Shown.sharedMaterial.shader.name);
            Assert.AreSame(m_Washer, m_Robot.Washer);
        }

        [Test]
        public void ItStandsOnItsWheelsAndLooksAhead()
        {
            For(1f);
            foreach (var wheel in m_Washer.Wheels)
            {
                Assert.AreEqual(WasherSpin.WheelRadius, Local(wheel.position).y, 0.005f, wheel.name);
                var rim = wheel.GetComponentInChildren<Renderer>().bounds;
                Assert.AreEqual(0f, rim.min.y, 0.012f, wheel.name + " on the floor");
                Assert.AreEqual(0f, Vector3.Distance(rim.center, wheel.position), 0.03f, wheel.name + " about its own hub");
            }
            Assert.Less(Local(m_Washer.Wheels[0].position).x, 0f, "the even ones are its left");
            Assert.Greater(Local(m_Body.Lens[0].bounds.center).z, 0.2f, "the lens is at its front");
            Assert.Greater(Local(m_Washer.Lands.position).z, 0.24f, "it pours ahead of itself");
        }

        [Test]
        public void ItsWheelsRollAsFarAsItGoes()
        {
            For(0.5f, 1.3f);
            float was = m_Washer.Wheels[0].localEulerAngles.x, rolled = 0f;
            var before = m_Washer.Wheels[0].localRotation;
            for (int i = 0; i < 60; i++)
            {
                For(Step * 0.5f, 1.3f);
                rolled += Quaternion.Angle(before, m_Washer.Wheels[0].localRotation);
                before = m_Washer.Wheels[0].localRotation;
            }
            Assert.AreEqual(1.3f / WasherSpin.WheelRadius * Mathf.Rad2Deg, rolled, 25f);
        }

        [Test]
        public void ItsGooIsThereOnlyWhilePouringAndIsLeftOnTheFloor()
        {
            For(1f);
            Assert.IsFalse(m_Washer.Film.enabled || m_Washer.Stream.enabled, "nothing runs down a machine that is not pouring");
            float rest = m_Washer.Pool.transform.localPosition.y;
            m_Washer.Pour(2f, 1.4f, 35f);
            For(2f, pours: true);
            Assert.IsTrue(m_Washer.Film.enabled && m_Washer.Stream.enabled);
            Assert.Greater(m_Washer.Pool.transform.localPosition.y, rest + 0.05f, "it brims over");
            Assert.Greater(m_Washer.Strength, 0.9f);
            For(5f, pours: true);
            Assert.IsFalse(m_Washer.Film.enabled || m_Washer.Stream.enabled, "it has all run off");
            Assert.AreEqual(rest, m_Washer.Pool.transform.localPosition.y, 1e-3f);
            Assert.AreEqual(GooFlow.Volume(1.4f), GooSheet.Now.Flow.Total, GooFlow.Volume(1.4f) * 0.01f, "every drop came down");
            GooSheet.Now.Flow.Advance(_ => true);
            Assert.IsTrue(GooSheet.At(m_Washer.Lands.position), "someone who steps in it stands in it");
            Assert.IsFalse(GooSheet.At(At.position + Vector3.forward * 9f));
        }

        [Test]
        public void SwitchedOffInTheMiddleItStopsPouring()
        {
            m_Washer.Pour(4f, 1.4f, 35f);
            For(2f, pours: true);
            var state = DetectorSnapshot.Initial;
            state.Hacked = true;
            m_Robot.ApplyReplicated(state);
            For(6f, pours: true);
            Assert.IsFalse(m_Washer.Film.enabled || m_Washer.Stream.enabled);
            float poured = GooSheet.Now.Flow.Total / GooFlow.Volume(1.4f);
            Assert.Greater(poured, 0.1f);
            Assert.Less(poured, 0.7f, "the rest stays in it");
        }
    }
}
