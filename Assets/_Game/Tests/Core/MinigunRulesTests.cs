using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The gunner's rotary gun (the user, 2026-12-18): a 5 s burst into one spot with a 35 cm scatter, its arm laid on the target.</summary>
    public class MinigunRulesTests
    {
        [Test]
        public void ABurstFiresAtItsRateFromItsFirstMoment()
        {
            Assert.AreEqual(0, MinigunRules.ShotsBy(-0.01f, 12f));
            Assert.AreEqual(1, MinigunRules.ShotsBy(0f, 12f), "the first round at once");
            Assert.AreEqual(60, MinigunRules.ShotsBy(5f - 1e-4f, 12f), "five seconds at twelve a second");
        }

        [Test]
        public void TheRoundsScatterOverTheWholeDiscAndNoFurther()
        {
            float spread = 0.35f, far = 0f;
            int outer = 0;
            for (int i = 0; i < 400; i++)
            {
                float r = MinigunRules.Offset(7, i, spread).magnitude;
                Assert.LessOrEqual(r, spread / 2f + 1e-4f, "inside the disc");
                far = Mathf.Max(far, r);
                if (r > spread / 4f) outer++;
            }
            Assert.Greater(far, spread / 2f * 0.95f, "out to its rim");
            Assert.That(outer, Is.InRange(250, 350), "evenly over the disc: three quarters of it is the outer ring");
            Assert.AreEqual(MinigunRules.Offset(7, 3, spread), MinigunRules.Offset(7, 3, spread), "the same on every peer");
            Assert.AreNotEqual(MinigunRules.Offset(7, 3, spread), MinigunRules.Offset(8, 3, spread), "another burst, other rounds");
        }

        [Test]
        public void ARoundGoesAcrossTheLineOfFireRoundItsAim()
        {
            var from = new Vector3(0f, 1.1f, 0f);
            var aim = new Vector3(0f, 1.1f, 8f);
            for (int i = 0; i < 20; i++)
            {
                var p = MinigunRules.PointOf(from, aim, 3, i, 0.35f);
                Assert.AreEqual(aim.z, p.z, 1e-4f, "in the plane across the line");
                Assert.LessOrEqual((p - aim).magnitude, 0.175f + 1e-4f);
            }
        }

        [Test]
        public void ARoundHitsTheBodyItPassesThroughAndMissesOneBesideIt()
        {
            var from = new Vector3(0f, 1.1f, 0f);
            var to = new Vector3(0f, 1.1f, 8f);
            Assert.IsTrue(MinigunRules.Hits(from, to, 5f, new Vector3(0f, 0.45f, 8f), new Vector3(0f, 1.4f, 8f), 0.3f, out var at), "through the body at the aim");
            Assert.AreEqual(8f, at.z, 0.05f, "where it passes the body");
            Assert.IsTrue(MinigunRules.Hits(from, to, 5f, new Vector3(0f, 0.45f, 10f), new Vector3(0f, 1.4f, 10f), 0.3f, out _), "one standing behind the spot, on the line");
            Assert.IsFalse(MinigunRules.Hits(from, to, 5f, new Vector3(0.5f, 0.45f, 8f), new Vector3(0.5f, 1.4f, 8f), 0.3f, out _), "half a metre beside it");
            Assert.IsFalse(MinigunRules.Hits(from, to, 5f, new Vector3(0f, 0.45f, -2f), new Vector3(0f, 1.4f, -2f), 0.3f, out _), "behind the gun");
        }

        [Test]
        public void TheArmLaysItsBoreOnTheTarget()
        {
            // the gunner's right arm (model space): shoulder, elbow, the muzzle on the gun's axis, the bore forward
            var shoulder = new Vector3(0.44f, 1.58f, 0f);
            var elbow = new Vector3(0.5f, 1.12f, 0.18f);
            var bore = new Vector3(0.5f, 1.1f, 0.99f);
            foreach (var target in new[] { new Vector3(-2f, 0.9f, 6f), new Vector3(3f, 2.2f, 5f), new Vector3(0.6f, 0.3f, 4f) })
            {
                var (upper, elbowAt, fore) = GunArmMath.Aim(shoulder, elbow, bore, Vector3.forward, target);
                var (at, dir) = GunArmMath.Bore(elbow, bore, Vector3.forward, elbowAt, fore);
                Assert.Less(Vector3.Angle(dir, target - at), 0.5f, $"the bore points at {target}");
                Assert.AreEqual((elbow - shoulder).magnitude, (elbowAt - shoulder).magnitude, 1e-4f, "the upper arm keeps its length");
                Assert.Greater(Quaternion.Angle(Quaternion.identity, upper), 0.01f, "the shoulder takes part of the turn");
            }
            var (_, restElbow, restFore) = GunArmMath.Aim(shoulder, elbow, bore, Vector3.forward, new Vector3(0.5f, 1.1f, 9f));
            Assert.Less(Quaternion.Angle(Quaternion.identity, restFore), 0.5f, "a target straight down the bore: the arm as modelled");
            Assert.AreEqual(elbow.y, restElbow.y, 0.01f);
        }

        [Test]
        public void TheArmNeverAimsBackThroughTheBody()
        {
            var shoulder = new Vector3(0.44f, 1.58f, 0f);
            var elbow = new Vector3(0.5f, 1.12f, 0.18f);
            var bore = new Vector3(0.5f, 1.1f, 0.99f);
            var (_, elbowAt, fore) = GunArmMath.Aim(shoulder, elbow, bore, Vector3.forward, new Vector3(0f, 1.1f, -5f));
            var (_, dir) = GunArmMath.Bore(elbow, bore, Vector3.forward, elbowAt, fore);
            Assert.LessOrEqual(Vector3.Angle(Vector3.forward, dir), GunArmMath.MaxTurn + 1f);
        }
    }
}
