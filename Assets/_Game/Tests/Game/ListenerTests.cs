using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The listener in the game (Tools/Blender/listeners, ListenerBuilder): a tape recorder on a tripod, its reels wound, its microphone on a boom.</summary>
    public class ListenerTests
    {
        MachineRun m_Run;
        TripodRig m_Rig;
        RecorderBody m_Recorder;

        [SetUp]
        public void Make()
        {
            m_Run = new MachineRun("Listener");
            m_Rig = m_Run.Part<TripodRig>();
            m_Recorder = m_Run.Part<RecorderBody>();
        }

        [TearDown]
        public void Drop() => m_Run.Dispose();

        void For(float seconds, float turn = 0f, System.Action each = null) => m_Run.For(seconds, turn: turn, each: each);

        Vector3 Foot(int leg) => m_Run.Local(m_Rig.Shoes[leg].TransformPoint(0f, -TripodGait.Shin, 0f));

        /// <summary>The microphone, from the boom's joint, in the robot's axes.</summary>
        Vector3 Mic()
        {
            float up = 45f * Mathf.Deg2Rad; // (recorder.py REST)
            return m_Run.Local(m_Rig.Boom.TransformPoint(new Vector3(0f, Mathf.Sin(up), Mathf.Cos(up)) * 0.51f)) - m_Run.Local(m_Rig.Boom.position);
        }

        [Test]
        public void ItIsMadeOfPartsWithMapsOfItsOwn()
        {
            Assert.IsEmpty(MachineRun.Shell("Listener").GetComponentsInChildren<Renderer>(true), "no model in the shell");
            var parts = m_Run.Body.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(16, parts.Length, "every leg in three: the thigh, the shin, the shoe");
            foreach (var r in parts.Except(m_Run.Body.Lens))
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name} {map}");
            Assert.AreSame(m_Rig, m_Run.Robot.Tripod);
            Assert.AreSame(m_Run.Robot, m_Rig.Robot);
            Assert.IsNull(m_Run.Body.StatusLight, "it is blind");
        }

        [Test]
        public void ItStandsOnThreeFeetAndFacesAhead()
        {
            For(1f);
            for (int i = 0; i < 3; i++)
            {
                var foot = Foot(i);
                Assert.AreEqual(0f, foot.y, 0.01f, "on the floor");
                Assert.Greater(new Vector2(foot.x, foot.z).magnitude, 0.3f, "apart");
                // every piece of the leg lies along it
                foreach (var part in new[] { m_Rig.Legs[i], m_Rig.Rods[i], m_Rig.Shoes[i] })
                {
                    var mesh = part.GetComponentsInChildren<MeshFilter>().First(f => part == m_Rig.Legs[i] ? !f.name.EndsWith("Rod") && !f.name.EndsWith("Shoe") : true);
                    var middle = part.InverseTransformPoint(mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center));
                    Assert.Less(new Vector2(middle.x, middle.z).magnitude, 0.06f, mesh.name);
                    Assert.Less(middle.y, -0.1f, mesh.name);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                float bend = Vector3.Angle(m_Rig.Legs[i].up, m_Rig.Rods[i].up);
                Assert.Greater(bend, 20f, "its knee is bent");
                var straight = (m_Rig.Legs[i].position + m_Rig.Shoes[i].TransformPoint(0f, -TripodGait.Shin, 0f)) / 2f;
                Assert.Greater(m_Rig.Rods[i].position.y, straight.y, "upwards");
            }
            Assert.Greater(m_Run.Local(m_Run.Body.Lens[0].bounds.center).z, 0.1f, "its lamp is at its front");
            Assert.Greater(m_Run.Local(m_Recorder.ReelA.position).x, 0.05f, "the full reel on its right");
            Assert.Less(m_Run.Local(m_Recorder.ReelB.position).x, -0.05f);
            Assert.Greater(Mic().z, 0.25f, "the microphone is held out ahead");
            Assert.Greater(Mic().y, 0.25f, "and up");
        }

        [Test]
        public void TheCrownGoesRoundWithTheLegsAndTheHeadWithTheRobot()
        {
            For(0.5f);
            For(1f, 90f, () =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var hinge = m_Run.Local(m_Rig.Legs[i].position);
                    var foot = Foot(i);
                    Assert.Less(Vector2.Angle(new Vector2(hinge.x, hinge.z), new Vector2(foot.x, foot.z)), 30f, "every leg goes out on its own side (each foot stands where it holds, not a third of a turn from the next)");
                }
            });
            Assert.AreEqual(0f, Mathf.DeltaAngle(m_Run.At.eulerAngles.y, m_Rig.Head.eulerAngles.y), 0.1f);
        }

        [Test]
        public void ItsReelsWindAboutTheirOwnSpindlesTheWayTheTapeRuns()
        {
            For(2f);
            foreach (var reel in new[] { m_Recorder.ReelA, m_Recorder.ReelB })
            {
                Assert.Greater(Vector3.Dot(reel.forward, m_Run.At.forward), 0.98f, "the spindle comes out of the face");
                var mesh = reel.GetComponentInChildren<MeshFilter>();
                var middle = reel.InverseTransformPoint(mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center));
                Assert.Less(new Vector2(middle.x, middle.y).magnitude, 0.006f, "it is round about it");
                // a point on the side away from the other reel: off the full one downwards, up onto the thin one
                float side = Mathf.Sign(m_Run.Local(reel.position).x);
                var rim = reel.InverseTransformPoint(reel.position + m_Run.At.right * (side * 0.08f));
                float was = reel.TransformPoint(rim).y;
                For(0.2f);
                float went = reel.TransformPoint(rim).y - was;
                if (reel == m_Recorder.ReelA) Assert.Less(went, -0.005f);
                else Assert.Greater(went, 0.005f);
            }
        }

        [Test]
        public void NoticingSomeoneTheTapeFliesBack()
        {
            For(2f);
            m_Run.Told(RobotState.Chase);
            For(3f);
            var was = m_Recorder.ReelA.localRotation;
            For(MachineRun.Step * 0.5f);
            Assert.Greater(Quaternion.Angle(was, m_Recorder.ReelA.localRotation), 15f);
        }

        [Test]
        public void ABlowStopsTheReelsAndComesDownWithinTheBoomsLimits()
        {
            m_Run.Told(RobotState.Chase);
            For(2f);
            const float windup = 0.5f;
            m_Run.Anim.Telegraph(AttackKind.Hit, windup);
            m_Rig.Strike(windup / TripodGait.StrikeHit);
            float highest = -90f, lowest = 90f;
            void See()
            {
                float pitch = Mathf.Asin(Mic().y / 0.51f) * Mathf.Rad2Deg;
                highest = Mathf.Max(highest, pitch);
                lowest = Mathf.Min(lowest, pitch);
            }
            For(windup * 0.6f, each: See);
            var was = m_Recorder.ReelA.localRotation;
            For(windup * 0.4f, each: See);
            Assert.Less(Quaternion.Angle(was, m_Recorder.ReelA.localRotation), RecorderReels.MaxRock, "dead before the blow");
            For(0.1f, each: See);
            Assert.Greater(highest, 70f, "wound back");
            Assert.Less(lowest, -20f, "down on them");
            Assert.GreaterOrEqual(lowest, 45f - TripodGait.StrikeDown - 0.5f);
        }

        [Test]
        public void SwitchedOffItSinksTheBoomFallsAndNothingMoves()
        {
            For(1f);
            float stood = m_Run.Local(m_Rig.Head.position).y;
            m_Run.Told(RobotState.Patrol, hacked: true);
            For(6f);
            float lies = m_Run.Local(m_Rig.Head.position).y;
            Assert.Less(lies, stood - 0.2f);
            foreach (var r in m_Rig.Head.GetComponentsInChildren<Renderer>()) Assert.Greater(m_Run.Local(r.bounds.min).y, 0.3f, r.name + " is off the floor");
            Assert.Less(Mic().y, 0f, "the boom hangs");
            var parts = m_Run.Body.GetComponentsInChildren<Transform>();
            var was = parts.Select(p => (p.position, p.rotation)).ToArray();
            For(1f);
            for (int i = 0; i < parts.Length; i++) Assert.IsTrue(was[i] == (parts[i].position, parts[i].rotation), parts[i].name + " is still");
            m_Run.Told(RobotState.Patrol);
            For(5f); // (foot after foot raises it)
            Assert.AreEqual(stood, m_Run.Local(m_Rig.Head.position).y, 0.05f, "switched on it stands up");
            Assert.Greater(Mic().y, 0.25f);
        }
    }
}
