using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// What every robot in rigid pieces answers for (<see cref="MachineBody"/>; built by RigidRobot): it is made of parts, stands
    /// on the floor, moves by finite numbers through every state and blow, and stands still when switched off.
    /// </summary>
    [TestFixture("Listener"), TestFixture("Thumper"), TestFixture("Driller"), TestFixture("Exterminator"), TestFixture("Banshee"), TestFixture("Salesman"), TestFixture("Repairman")]
    public class RigidRobotsTests
    {
        readonly string m_Kind;

        public RigidRobotsTests(string kind) => m_Kind = kind;

        static Bounds Around(MachineRun run)
        {
            var all = run.Body.GetComponentsInChildren<MeshRenderer>();
            var b = all[0].bounds;
            foreach (var r in all) b.Encapsulate(r.bounds);
            return b;
        }

        static (Vector3, Quaternion)[] Pose(MachineRun run) => run.Body.GetComponentsInChildren<Transform>().Select(t => (t.position, t.rotation)).ToArray();

        [Test]
        public void ItIsMadeOfPartsWithTheirMaps()
        {
            var shell = MachineRun.Shell(m_Kind);
            Assert.IsNotNull(shell);
            Assert.IsEmpty(shell.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("Body")), "the shell holds no model");
            using var run = new MachineRun(m_Kind);
            var own = run.Body.GetComponentsInChildren<MeshRenderer>().Select(r => r.sharedMaterial).Where(m => m != null && m.name == m_Kind).Distinct().ToArray();
            Assert.AreEqual(1, own.Length, "one material of its own");
            Assert.IsEmpty(run.Body.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial == null).Select(r => r.name), "nothing without a material");
            Assert.GreaterOrEqual(own[0].GetTexturePropertyNames().Count(n => own[0].GetTexture(n) != null), 3, "its maps");
            Assert.IsNotEmpty(run.Body.Lens);
        }

        [Test]
        public void ItStandsOnTheFloorAndMovesByFiniteNumbersInEveryState()
        {
            using var run = new MachineRun(m_Kind);
            run.For(1f);
            float hover = run.Robot.Traits.HoverHeight, low = Around(run).min.y - run.At.position.y;
            Assert.That(low, Is.InRange(-hover - 0.03f, 0.05f), "its lowest point is the floor");
            foreach (RobotState state in System.Enum.GetValues(typeof(RobotState)))
            {
                run.Told(state);
                run.For(0.5f, 1.5f, 60f);
            }
            run.Anim.Telegraph(run.Robot.Traits.Attack, run.Robot.Traits.Windup);
            run.For(2f, each: () =>
            {
                var b = Around(run);
                Assert.IsTrue(float.IsFinite(b.size.sqrMagnitude) && b.size.magnitude < 6f, "in one piece");
                Assert.Greater(b.min.y - run.At.position.y, -hover - 0.12f, "not through the floor");
            });
        }

        [Test]
        public void SwitchedOffItComesToRestAndGoesOnAgain()
        {
            using var run = new MachineRun(m_Kind);
            run.For(0.5f, 1.5f);
            run.Told(RobotState.Patrol, true);
            run.For(6f);
            var was = Pose(run);
            run.For(0.5f);
            var now = Pose(run);
            for (int i = 0; i < was.Length; i++)
            {
                Assert.Less(Vector3.Distance(was[i].Item1, now[i].Item1), 1e-3f);
                Assert.Less(Quaternion.Angle(was[i].Item2, now[i].Item2), 0.1f);
            }
            Assert.Greater(Around(run).min.y - run.At.position.y, -run.Robot.Traits.HoverHeight - 0.05f, "it lies on the floor, not in it");
            run.Told(RobotState.Patrol);
            run.For(3f, 1f);
            Assert.IsTrue(Pose(run).Where((p, i) => Quaternion.Angle(p.Item2, now[i].Item2) > 0.5f).Any(), "it lives again");
        }
    }
}
