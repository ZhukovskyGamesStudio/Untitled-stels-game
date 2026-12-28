using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The repairman in the game (Tools/Blender/repairmen, RepairmanBuilder): a toolbox on four legs with a drafting lamp to look with and an arm with a drill.</summary>
    public class RepairmanTests
    {
        MachineRun m_Run;
        ToolboxBody m_Box;

        [SetUp]
        public void Make()
        {
            m_Run = new MachineRun("Repairman");
            m_Box = m_Run.Part<ToolboxBody>();
        }

        [TearDown]
        public void Drop() => m_Run.Dispose();

        /// <summary>The middle of a part's own mesh, in the robot's axes: it turns with the part, as its bounds do not.</summary>
        Vector3 Middle(string part)
        {
            var mesh = m_Run.Body.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == part);
            return m_Run.Local(mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center));
        }

        [Test]
        public void ItIsMadeOfPartsWithMapsOfItsOwn()
        {
            var shell = MachineRun.Shell("Repairman");
            Assert.IsEmpty(shell.GetComponentsInChildren<Renderer>(true), "no model in the shell");
            Assert.AreEqual(RobotKind.Repairman, shell.GetComponent<Detector>().Kind);
            var parts = m_Run.Body.GetComponentsInChildren<Renderer>(true);
            Assert.IsTrue(parts.Any(r => r.name == "Eye"));
            foreach (var r in parts.Where(r => r.name != "Eye"))
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name} {map}");
        }

        [Test]
        public void UpAWallItsFeetGoWithIt()
        {
            m_Run.For(0.3f);
            var told = DetectorSnapshot.Initial;
            told.Mode = (byte)((int)RobotState.Patrol | 0x40); // (RobotController.ClimbingShown)
            m_Run.Robot.ApplyReplicated(told);
            m_Run.For(3f);
            foreach (var leg in m_Run.Legs.Legs)
            {
                var foot = m_Run.Local(leg.Knee.TransformPoint(leg.FootInKnee));
                Assert.Greater(foot.y, 1f, "off the floor");
                Assert.Less(Vector3.Distance(foot, m_Run.Local(m_Run.Body.Model.TransformPoint(leg.RestFoot))), 0.02f, "on the wall under its body");
            }
            m_Run.Told(RobotState.Patrol);
            m_Run.For(3f);
            foreach (var leg in m_Run.Legs.Legs) Assert.AreEqual(0f, m_Run.Local(leg.Knee.TransformPoint(leg.FootInKnee)).y, 0.02f, "and down again");
        }

        [Test]
        public void ItStandsOnFourFeetAndLooksAheadFromItsLamp()
        {
            m_Run.For(0.2f);
            Assert.AreEqual(4, m_Run.Legs.Legs.Length);
            for (int i = 0; i < 4; i++)
            {
                var shin = m_Run.Body.GetComponentsInChildren<Renderer>().First(r => r.name == $"AccentLeg{i}Lower");
                Assert.AreEqual(0f, m_Run.Local(shin.bounds.min).y, 0.012f, shin.name + " on the floor");
                var foot = m_Run.Legs.Legs[i].RestFoot;
                Assert.AreEqual(i % 2 == 0 ? 1f : -1f, Mathf.Sign(foot.x), "the even ones are its right");
                Assert.AreEqual(i < 2 ? 1f : -1f, Mathf.Sign(foot.z), "the first two are in front");
            }
            Assert.Greater(Middle("Eye").z, 0.12f, "the lens is in front");
            Assert.IsTrue(m_Run.Body.Eye.IsChildOf(m_Box.Lamp), "it looks from its lamp");
            Assert.Less(Vector3.Distance(Middle("Eye"), m_Run.Local(m_Run.Body.Eye.position)), 0.03f);
        }

        [Test]
        public void ItsFeetStayWhereTheyStandAndItsKneesHoldTogether()
        {
            m_Run.For(1f, 1.6f);
            var legs = m_Run.Legs.Legs;
            var was = new Vector3?[4];
            m_Run.For(2f, 1.6f, 0f, () =>
            {
                for (int i = 0; i < 4; i++)
                {
                    var foot = legs[i].Knee.TransformPoint(legs[i].FootInKnee);
                    if (legs[i].Stepping) { was[i] = null; continue; }
                    if (was[i] is { } before) Assert.Less(Vector3.Distance(before, foot), 0.01f, $"foot {i} does not slide");
                    was[i] = foot;
                    Assert.Less(Vector3.Distance(foot, legs[i].Planted), 0.01f, $"foot {i} is on its place");
                    Assert.AreEqual(legs[i].Upper, Vector3.Distance(legs[i].Hip.position, legs[i].Knee.position), 1e-3f);
                }
            });
        }

        [Test]
        public void TheLampsHeadAndTheWristGoWhereTheRuleHasThem()
        {
            float apart = 0f, up = 0f, low = 9f;
            m_Run.For(30f, each: () =>
            {
                var model = m_Run.Body.Model;
                // (the links hang together: each joint as far from the last as in the model)
                apart = Mathf.Max(apart, Mathf.Abs(Vector3.Distance(m_Box.LampLower.position, m_Box.LampUpper.position) - Vector3.Distance(ToolboxLife.LampFoot, ToolboxLife.LampElbow))
                    + Mathf.Abs(Vector3.Distance(m_Box.LampUpper.position, m_Box.Lamp.position) - Vector3.Distance(ToolboxLife.LampElbow, ToolboxLife.LampHead)));
                float head = model.InverseTransformPoint(m_Box.Lamp.position).y - ToolboxLife.LampFoot.y;
                (up, low) = (Mathf.Max(up, head), Mathf.Min(low, head));
                Assert.Less(Mathf.Abs(Vector3.Dot(m_Box.Lamp.right, model.up)), 0.01f, "the shade never rolls over");
            });
            Assert.Less(apart, 1e-3f);
            Assert.Greater(up, ToolboxLife.Rest.Up - 0.03f);
            Assert.Less(low, ToolboxLife.Tools.Up + 0.01f, "it bends down");
            Assert.GreaterOrEqual(low, ToolboxLife.Low.Up - 0.005f);
        }

        [Test]
        public void ItNoticesSomeoneWithItsLampUpAndItsLidClapping()
        {
            m_Run.For(2f);
            float shut = 0f;
            m_Run.Told(RobotState.Alerted);
            float ahead = Middle("Lid").z, forward = ahead;
            m_Run.For(0.9f, each: () =>
            {
                shut = Mathf.Max(shut, Mathf.DeltaAngle(0f, m_Box.Lid.localEulerAngles.x));
                forward = Mathf.Max(forward, Middle("Lid").z);
            });
            Assert.Greater(shut, 70f);
            Assert.Greater(forward, ahead + 0.05f, "it shuts forward, over the box");
        }

        [Test]
        public void SwitchedOffItFoldsUpAndStands()
        {
            m_Run.For(1f);
            float head = m_Run.Local(m_Box.Lamp.position).y;
            m_Run.Told(RobotState.Patrol, hacked: true);
            m_Run.For(8f);
            Assert.Less(m_Run.Local(m_Box.Lamp.position).y, head - 0.5f, "the lamp hangs");
            Assert.Less(m_Run.Body.Model.localPosition.y, -0.08f, "the legs have given");
            Assert.Greater(Middle("Eye").y, 0.05f, "but not into the floor");
            foreach (var t in m_Run.Body.GetComponentsInChildren<Transform>()) t.hasChanged = false;
            m_Run.For(1f);
            foreach (var t in new[] { m_Box.LampTurn, m_Box.LampLower, m_Box.LampUpper, m_Box.Lamp, m_Box.ArmUpper, m_Box.ArmLower, m_Box.Driver, m_Box.Bit, m_Box.Lid })
                Assert.IsFalse(t.hasChanged, t.name + " is written for nothing");
        }
    }
}
