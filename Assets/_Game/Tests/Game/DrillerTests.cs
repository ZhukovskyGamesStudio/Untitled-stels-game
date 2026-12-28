using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The driller in the game (Tools/Blender/drillers, DrillerBuilder): a meat grinder whose auger turns before it and whose tracks run as the floor does.</summary>
    public class DrillerTests
    {
        MachineRun m_Run;
        GrinderBody m_Grinder;

        [SetUp]
        public void Make()
        {
            m_Run = new MachineRun("Driller");
            m_Grinder = m_Run.Part<GrinderBody>();
        }

        [TearDown]
        public void Drop() => m_Run.Dispose();

        static Renderer Part(Component of, string name) => of.GetComponentsInChildren<Renderer>(true).Single(r => r.name == name);

        [Test]
        public void ItIsMadeOfPartsWithMapsOfItsOwn()
        {
            Assert.IsEmpty(MachineRun.Shell("Driller").GetComponentsInChildren<Renderer>(true), "no model in the shell");
            Assert.AreEqual(RobotKind.Driller, MachineRun.Shell("Driller").GetComponent<Detector>().Kind);
            foreach (var r in m_Run.Body.GetComponentsInChildren<Renderer>(true).Except(m_Run.Body.Lens))
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name} {map}");
        }

        [Test]
        public void BothTracksAreWholeLieOnTheFloorAndAreOneLinkOver()
        {
            m_Run.For(1f, 1.2f, 20f);
            var way = GrinderDrive.Way;
            foreach (var (links, side) in new[] { (m_Grinder.LinksLeft, -1f), (m_Grinder.LinksRight, 1f) })
            {
                Assert.AreEqual(way.Links, links.Length);
                Assert.AreEqual(1, links.Select(l => l.GetComponentInChildren<MeshFilter>().sharedMesh).Distinct().Count(), "one mesh");
                float low = links.Min(l => l.GetComponentInChildren<Renderer>().bounds.min.y);
                Assert.AreEqual(0f, low, 0.008f, "on the floor");
                for (int k = 0; k < links.Length; k++)
                {
                    Assert.AreEqual(side * GrinderDrive.HalfTrack, m_Run.Local(links[k].position).x, 0.002f);
                    Assert.That(Vector3.Distance(links[k].position, links[(k + 1) % links.Length].position), Is.InRange(way.Pitch * 0.9f, way.Pitch * 1.02f), $"link {k}");
                }
            }
        }

        [Test]
        public void ALinkOnTheFloorStaysWhereItLies([Values(0f, 45f)] float turn)
        {
            m_Run.For(3f, 1.2f, turn); // (its speed as shown is eased: the same by now)
            foreach (var links in new[] { m_Grinder.LinksLeft, m_Grinder.LinksRight })
            {
                var lies = links.OrderBy(l => Mathf.Abs(m_Run.Local(l.position).z) + m_Run.Local(l.position).y * 10f).First();
                var was = lies.position;
                m_Run.For(0.1f, 1.2f, turn);
                Assert.Less(Vector3.Distance(was, lies.position), 0.03f, "the robot went 0.12 m over it");
            }
        }

        [Test]
        public void TheWheelsStandInTheTracksAndTurnTheWayItGoes()
        {
            m_Run.For(0.1f);
            foreach (var wheel in m_Grinder.Idlers.Concat(m_Grinder.Rollers)) // (still unturned: their boxes are true)
                Assert.That(wheel.GetComponentInChildren<Renderer>().bounds.min.y, Is.InRange(0.025f, 0.045f), wheel.name + " on the links");
            m_Run.For(2f, 0.5f);
            foreach (var wheel in m_Grinder.Idlers.Concat(m_Grinder.Sprockets).Concat(m_Grinder.Rollers))
            {
                var bounds = wheel.GetComponentInChildren<Renderer>().bounds;
                Assert.Less(Vector3.Distance(bounds.center, wheel.position), 0.05f, wheel.name + " about its own hub");
                var top = wheel.InverseTransformPoint(wheel.position + Vector3.up * 0.05f);
                m_Run.For(1.5f / 60f, 0.5f);
                Assert.Greater(m_Run.Local(wheel.TransformPoint(top)).z, m_Run.Local(wheel.position).z, wheel.name + ": its top goes forward");
            }
        }

        [Test]
        public void TheAugerPointsForwardAndTurnsAboutItsOwnLineClockwiseFromBehind()
        {
            m_Run.For(0.5f);
            var auger = Part(m_Grinder, "AccentDrill").bounds;
            Assert.Greater(m_Run.Local(auger.max).z, 0.9f);
            Assert.AreEqual(0f, m_Run.Local(auger.center).x, 0.03f);
            Assert.AreEqual(m_Grinder.Auger.position.y, auger.center.y, 0.03f);
            var top = m_Grinder.Auger.InverseTransformPoint(m_Grinder.Auger.position + Vector3.up * 0.2f);
            m_Run.For(0.3f);
            Assert.Greater(m_Run.Local(m_Grinder.Auger.TransformPoint(top)).x, 0.01f, "over the top to its right");
        }

        [Test]
        public void ItLooksAheadOfItsStalkAndStandsUnderItsSize()
        {
            m_Run.Told(RobotState.Chase);
            m_Run.For(2f);
            var lens = m_Run.Local(m_Run.Body.Lens[0].bounds.center);
            Assert.Greater(lens.z, m_Run.Local(m_Grinder.Stalk.position).z + 0.03f);
            Assert.Less(Vector3.Distance(lens, m_Run.Local(m_Run.Body.Eye.position)), 0.09f, "it sees from its lens");
            Assert.AreEqual(m_Run.Body.Height, m_Run.Body.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y), 0.06f);
        }

        [Test]
        public void ItsBlowRollsBackThenLungesWithItsTracks()
        {
            m_Run.Told(RobotState.Chase);
            m_Run.For(1f);
            m_Run.Anim.Telegraph(AttackKind.Hit, 0.7f);
            float back = 0f, through = 0f, apart = 0f;
            m_Run.For(1.4f, 0f, 0f, () =>
            {
                float at = m_Grinder.Carriage.localPosition.z;
                (back, through) = (Mathf.Min(back, at), Mathf.Max(through, at));
                apart = Mathf.Max(apart, Mathf.Abs(m_Run.Body.Model.localPosition.z - at));
            });
            Assert.Less(back, -0.2f);
            Assert.Greater(through, 0.2f);
            Assert.Less(apart, 0.01f, "the hull never leaves its tracks");
        }

        [Test]
        public void SwitchedOffItAllStands()
        {
            m_Run.Told(RobotState.Chase);
            m_Run.For(1f);
            m_Run.Told(RobotState.Chase, hacked: true);
            m_Run.For(8f);
            var (auger, stalk, model) = (m_Grinder.Auger.rotation, m_Grinder.Stalk.rotation, m_Run.Body.Model.position);
            m_Run.For(1f);
            Assert.AreEqual((auger, stalk, model), (m_Grinder.Auger.rotation, m_Grinder.Stalk.rotation, m_Run.Body.Model.position));
            m_Run.Told(RobotState.Chase);
            m_Run.For(1f);
            Assert.Greater(Quaternion.Angle(auger, m_Grinder.Auger.rotation) + m_Grinder.Drive.Rate, 100f);
        }
    }
}
