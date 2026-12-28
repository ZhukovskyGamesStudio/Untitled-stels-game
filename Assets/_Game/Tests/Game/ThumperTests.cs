using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The thumper in the game (Tools/Blender/thumpers, ThumperBuilder): an armchair hung on eight legs with hammers for feet.</summary>
    public class ThumperTests
    {
        /// <summary>How quickly the game's agent gets going, m/s² (ActorsBuilder.RobotShell).</summary>
        const float Speeds = 14f;

        MachineRun m_Run;

        [SetUp]
        public void Make() => m_Run = new MachineRun("Thumper");

        [TearDown]
        public void Drop() => m_Run.Dispose();

        Vector3 Sole(ProceduralLegs.Leg leg) => m_Run.Local(leg.Knee.TransformPoint(leg.FootInKnee));

        /// <summary>The lowest point of what hangs on this pivot itself, metres over the floor.</summary>
        static float Lowest(Transform pivot)
        {
            var part = pivot.Cast<Transform>().First(t => t.GetComponent<MeshFilter>() != null);
            return part.GetComponent<MeshFilter>().sharedMesh.vertices.Min(v => part.TransformPoint(v).y);
        }

        [Test]
        public void ItIsMadeOfPartsWithMapsOfItsOwn()
        {
            Assert.IsEmpty(MachineRun.Shell("Thumper").GetComponentsInChildren<Renderer>(true), "no model in the shell");
            Assert.AreEqual(RobotKind.Thumper, m_Run.Robot.Kind);
            Assert.IsNotNull(m_Run.Part<ArmchairBody>());
            foreach (var r in m_Run.Body.GetComponentsInChildren<Renderer>(true).Except(m_Run.Body.Lens))
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name} {map}");
            Assert.AreEqual(ArmchairSway.LegCount, m_Run.Legs.Legs.Length);
            Assert.IsNull(m_Run.Body.StatusLight, "it does not see: it does not shine");
        }

        [Test]
        public void ItStandsOnItsHammersAndItsSlitIsInFront()
        {
            m_Run.For(1f);
            for (int k = 0; k < ArmchairSway.LegCount; k++)
            {
                var leg = m_Run.Legs.Legs[k];
                Assert.AreEqual(0f, Vector3.Distance(Sole(leg), ArmchairSway.Foot(k)), 0.01f, $"foot {k} at its place");
                Assert.AreEqual(0f, Lowest(leg.Knee), 0.015f, $"hammer {k} on the floor");
                var shin = leg.Knee.GetComponentInChildren<Renderer>().bounds;
                Assert.Less(Vector3.Distance(shin.ClosestPoint(leg.Knee.position), leg.Knee.position), 0.01f, $"shin {k} about its own knee");
            }
            var slit = m_Run.Local(m_Run.Body.Lens[0].bounds.center);
            Assert.Greater(slit.z, 0.38f);
            Assert.AreEqual(0.45f, slit.y, 0.04f);
        }

        [Test]
        public void ItsHammersStayWhereTheyStandAndNeverMeet([Values(1.2f, 2.2f, 3f, 0f)] float speed)
        {
            m_Run.For(MachineRun.Step); // (its feet are put down)
            var legs = m_Run.Legs.Legs;
            var before = legs.Select(l => (l.Stepping, At: l.Knee.TransformPoint(l.FootInKnee))).ToArray();
            float highest = 0f, slid = 0f, nearest = 9f, longest = 0f;
            void Look()
            {
                for (int k = 0; k < legs.Length; k++)
                {
                    var leg = legs[k];
                    var at = leg.Knee.TransformPoint(leg.FootInKnee);
                    highest = Mathf.Max(highest, at.y);
                    if (!leg.Stepping && !before[k].Stepping && leg.Ready && before[k].At.y < 0.01f) slid = Mathf.Max(slid, Vector3.Distance(at, before[k].At));
                    before[k] = (leg.Stepping, at);
                    longest = Mathf.Max(longest, Vector3.Distance(leg.Hip.position, at) / (leg.Upper + leg.Lower));
                    if (k % 4 < 3) nearest = Mathf.Min(nearest, Vector3.Distance(at, legs[k + 1].Knee.TransformPoint(legs[k + 1].FootInKnee)));
                }
            }
            for (float v = 0f; v < speed; v += Speeds * MachineRun.Step) m_Run.For(MachineRun.Step * 0.5f, v, 0f, Look);
            m_Run.For(3f, speed, speed == 0f ? 120f : 0f, Look);
            Assert.Greater(highest, 0.065f, "the feet are seen to lift");
            Assert.Less(slid, 0.02f, "a planted foot stays");
            Assert.Greater(nearest, 0.11f, "two hammers side by side (0.137 across: at most their felt brushes, once, as it reaches full speed)");
            Assert.Less(longest, 0.95f, "no leg is stretched");
        }

        [Test]
        public void ItRearsUpAndComesDownForwardWithItsFeetOnTheFloor()
        {
            m_Run.For(1f);
            var rest = m_Run.Local(m_Run.Body.Lens[0].bounds.center);
            m_Run.Anim.Telegraph(AttackKind.Hit, 0.75f);
            m_Run.For(0.72f);
            var up = m_Run.Local(m_Run.Body.Lens[0].bounds.center);
            Assert.Greater(up.y, rest.y + 0.1f, "its front goes up");
            Assert.Less(up.z, rest.z - 0.1f, "and back");
            Assert.Less(Sole(m_Run.Legs.Legs[0]).z, ArmchairSway.Foot(0).z - 0.1f, "its front feet are drawn in");
            var low = up;
            m_Run.For(0.3f, each: () =>
            {
                var now = m_Run.Local(m_Run.Body.Lens[0].bounds.center);
                low = new Vector3(0f, Mathf.Min(low.y, now.y), Mathf.Max(low.z, now.z));
            });
            Assert.Less(low.y, rest.y - 0.08f, "down");
            Assert.Greater(low.z, rest.z + 0.05f, "and forward");
            foreach (var leg in m_Run.Legs.Legs) Assert.AreEqual(0f, Sole(leg).y, 0.1f);
            m_Run.For(2f);
            Assert.AreEqual(0f, Vector3.Distance(rest, m_Run.Local(m_Run.Body.Lens[0].bounds.center)), 0.05f, "back");
        }

        [Test]
        public void SwitchedOffItSinksOntoItsFrameAndStops()
        {
            m_Run.For(1f, 1.2f);
            m_Run.Told(RobotState.Patrol, hacked: true);
            m_Run.For(5f);
            var model = m_Run.Body.Model;
            var (at, turned) = (model.localPosition, model.localRotation);
            Assert.AreEqual(-ArmchairSway.OffSink, at.y, 0.005f);
            var chair = model.GetComponentsInChildren<MeshFilter>().First(f => f.name == "Body");
            Assert.Greater(chair.sharedMesh.vertices.Min(v => chair.transform.TransformPoint(v).y), 0f, "not through the floor");
            foreach (var leg in m_Run.Legs.Legs)
            {
                Assert.AreEqual(0f, Sole(leg).y, 0.01f, "its feet stay on the floor");
                Assert.Greater(Mathf.Abs(m_Run.Local(leg.Knee.position).x), Mathf.Abs(m_Run.Local(leg.Hip.position).x), "its knees stay out");
            }
            m_Run.For(1f);
            Assert.AreEqual(at, model.localPosition);
            Assert.AreEqual(turned, model.localRotation);
            m_Run.Told(RobotState.Patrol);
            m_Run.For(3f);
            Assert.AreEqual(0f, model.localPosition.y, 0.02f, "it gets up again");
        }
    }
}
