using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The banshee in the game (Tools/Blender/banshees, BansheeBuilder): horns over a skirt, afloat, that screams and comes down when it is switched off.</summary>
    public class BansheeTests
    {
        MachineRun m_Run;
        SpeakersBody m_Her;

        float Hover => m_Run.Robot.Traits.HoverHeight;

        [SetUp]
        public void Make()
        {
            m_Run = new MachineRun("Banshee");
            m_Run.At.position += Vector3.up * Hover; // (in the game its agent carries it so high)
            m_Her = m_Run.Part<SpeakersBody>();
        }

        [TearDown]
        public void Drop() => m_Run.Dispose();

        /// <summary>The middle of a part's own shape in the robot's axes.</summary>
        Vector3 Middle(Transform pivot, string part) => m_Run.Local(pivot.GetComponentsInChildren<Renderer>().First(r => r.name == part).bounds.center);

        float Lowest => m_Run.Body.Model.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y);

        [Test]
        public void ItIsMadeOfPartsWithMapsOfItsOwn()
        {
            var shell = MachineRun.Shell("Banshee");
            Assert.IsEmpty(shell.GetComponentsInChildren<Renderer>(true), "no model in the shell");
            Assert.AreEqual(RobotKind.Banshee, shell.GetComponent<Detector>().Kind);
            var parts = m_Run.Body.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(25, parts.Length);
            foreach (var r in parts.Where(r => r.name != "Eye"))
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    Assert.IsNotNull(r.sharedMaterial.GetTexture(map), $"{r.name} {map}");
        }

        [Test]
        public void ItFloatsItsLampInFrontAndItsHeadOnItsNeck()
        {
            m_Run.For(1f);
            Assert.AreEqual(Hover, Lowest, 0.06f, "its hem over the floor");
            var lens = m_Run.Local(m_Run.Body.Lens[0].bounds.center);
            Assert.Greater(lens.z, 0.05f, "the lamp looks ahead");
            Assert.Greater(lens.y, 1.7f);
            Assert.Less(Vector3.Distance(lens, m_Run.Local(m_Run.Body.Eye.position)), 0.03f, "its eye is its lamp");
            for (int k = 0; k < m_Her.Horns.Length; k++)
                Assert.Less(Vector3.Distance(m_Her.Horns[k].position, m_Her.Horns[k].GetComponentInChildren<Renderer>().bounds.center), 0.13f, "horn " + k + " about its own neck");
        }

        [Test]
        public void TheSkirtsLengthsAreWhereTheRuleHasThem()
        {
            var ways = new[] { Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
            string[] names = { "SkirtRight", "SkirtFront", "SkirtLeft", "SkirtBack" };
            for (int n = 0; n < 4; n++)
            {
                var from = m_Run.Local(m_Her.Skirt[n].position);
                from.y = 0f;
                Assert.Greater(Vector3.Dot(from.normalized, ways[n]), 0.9f, names[n]);
                float before = Vector3.Dot(Middle(m_Her.Skirt[n], names[n]), ways[n]);
                m_Her.Skirt[n].localRotation = BansheeWail.Swinging(new Vector2(ways[n].x, ways[n].z) * 8f);
                Assert.Greater(Vector3.Dot(Middle(m_Her.Skirt[n], names[n]), ways[n]), before + 0.04f, names[n] + " swings out");
            }
        }

        [Test]
        public void TheArmsAreLiftedAndSpreadThenBlownBack()
        {
            m_Run.Told(RobotState.Chase);
            m_Run.For(3f);
            var hang = new[] { Middle(m_Her.Hands[0], "HandL"), Middle(m_Her.Hands[1], "HandR") };
            Assert.Less(hang[0].x, 0f, "the first is its left");
            float bow = Middle(m_Her.Head, "Head").z;
            m_Run.Anim.Telegraph(AttackKind.Shriek, 0.6f);
            m_Run.For(0.6f);
            for (int i = 0; i < 2; i++)
            {
                var hand = Middle(m_Her.Hands[i], i == 0 ? "HandL" : "HandR");
                Assert.Greater(hand.y, hang[i].y + 0.35f, "lifted");
                Assert.Greater(Mathf.Abs(hand.x), Mathf.Abs(hang[i].x) + 0.1f, "spread");
            }
            Assert.Less(Middle(m_Her.Head, "Head").z, bow, "the head tips back");
            float back = 1f, bowed = -1f;
            m_Run.For(0.4f, each: () =>
            {
                back = Mathf.Min(back, Middle(m_Her.Hands[0], "HandL").z);
                bowed = Mathf.Max(bowed, Middle(m_Her.Head, "Head").z);
            });
            Assert.Less(back, hang[0].z - 0.15f, "blown back");
            Assert.Greater(bowed, bow + 0.02f, "the head is thrown forward");
        }

        [Test]
        public void TheFingersCloseTowardsThePalm()
        {
            m_Run.For(0.1f);
            foreach (int i in new[] { 0, 1 })
            {
                var fingers = m_Her.Fingers[i];
                string part = i == 0 ? "FingersL" : "FingersR";
                var rest = fingers.localRotation;
                fingers.localRotation = rest * Quaternion.Euler(0f, 0f, -20f);
                var closed = Middle(fingers, part);
                fingers.localRotation = rest * Quaternion.Euler(0f, 0f, 20f);
                Assert.Greater(closed.z, Middle(fingers, part).z, part + ": the palm looks ahead and in");
            }
        }

        [Test]
        public void SwitchedOffItComesDownOnItsHemWithItsCapsuleAndGoesUpAgain()
        {
            m_Run.For(1f);
            m_Run.Told(RobotState.Patrol, hacked: true);
            m_Run.For(20f, each: () => Assert.Greater(Lowest, -0.03f, "never through the floor"));
            Assert.AreEqual(0f, Lowest, 0.03f, "on the floor");
            var capsule = m_Run.At.GetComponentInChildren<CapsuleCollider>();
            Assert.Less(capsule.transform.TransformPoint(capsule.center).y, Hover + 1.05f - 0.2f, "what is hacked is where it stands");
            foreach (var t in m_Run.Body.GetComponentsInChildren<Transform>()) t.hasChanged = false;
            m_Run.For(1f);
            foreach (var t in m_Her.Horns.Concat(m_Her.Skirt).Concat(m_Her.Uppers).Concat(m_Her.Lowers).Concat(m_Her.Hands).Concat(m_Her.Fingers).Append(m_Her.Hair).Append(m_Her.Hung))
                Assert.IsFalse(t.hasChanged, t.name + " is written for nothing");
            m_Run.Told(RobotState.Patrol);
            m_Run.For(6f);
            Assert.AreEqual(Hover, Lowest, 0.06f, "afloat again");
        }
    }
}
