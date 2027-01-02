using NUnit.Framework;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How the whole body helps a hand reach (<see cref="ReachRules"/>).</summary>
    public class ReachRulesTests
    {
        static readonly Vector3 Shoulder = new(0.19f, 1.42f, 0f), Hips = new(0f, 0.95f, 0f);
        const float Arm = 0.6f;

        static float Gap(ReachRules.Help help, Vector3 target)
        {
            var down = Vector3.up * help.Drop;
            var shoulder = ReachRules.Leant(Shoulder - down, Hips - down, help.Axis, Vector3.up, help.Lean, 1f);
            return (target - shoulder - ReachRules.GirdleCarry(shoulder, target, Vector3.up, 1f)).magnitude;
        }

        /// <summary>The collar bone keeps still for the first 30° of raising an arm, then lifts a quarter of every degree, as in the takes.</summary>
        [Test]
        public void TheGirdleGoesWithARaisedArmAsTheTakesHaveIt()
        {
            Assert.AreEqual(0f, ReachRules.GirdleLift(0f));
            Assert.AreEqual(0f, ReachRules.GirdleLift(ReachRules.GirdleFree));
            Assert.AreEqual(90f * ReachRules.GirdleShare, ReachRules.GirdleLift(120f), 1e-4f, "an arm overhead");
            Assert.AreEqual(ReachRules.GirdleMost, ReachRules.GirdleLift(180f));
            Assert.AreEqual(ReachRules.GirdleAhead, ReachRules.GirdleSwing(1f));
            Assert.AreEqual(-ReachRules.GirdleBack, ReachRules.GirdleSwing(-1f));
            Assert.AreEqual(0f, ReachRules.GirdleSwing(0f));
        }

        /// <summary>A raised arm's shoulder comes up and ahead with it; a hanging arm's stays.</summary>
        [Test]
        public void ARaisedArmCarriesItsShoulderUp()
        {
            var up = ReachRules.GirdleCarry(Shoulder, Shoulder + new Vector3(0f, 0.4f, 0.3f), Vector3.up, 1f);
            Assert.Greater(up.y, 0.03f);
            Assert.Greater(up.z, 0.02f);
            Assert.Less(up.magnitude, ReachRules.Clavicle);
            Assert.AreEqual(0f, ReachRules.GirdleCarry(Shoulder, Shoulder + Vector3.down * 0.5f, Vector3.up, 1f).y, 1e-5f);
        }

        /// <summary>A thing within an easy arm's length: the body stays as it is.</summary>
        [Test]
        public void WithinReachTheBodyStays()
        {
            var help = ReachRules.For(Shoulder, Arm, Hips, 0f, Vector3.up, 1f, new Vector3(0.2f, 1.2f, 0.4f));
            Assert.AreEqual(0f, help.Drop);
            Assert.AreEqual(0f, help.Lean);
        }

        /// <summary>A thing a little too far ahead at the table's height: the trunk leans just enough towards it, no knees.</summary>
        [Test]
        public void TooFarTheTrunkLeansJustEnough()
        {
            var target = new Vector3(0.2f, 1.1f, 0.65f);
            var help = ReachRules.For(Shoulder, Arm, Hips, 0f, Vector3.up, 1f, target);
            Assert.AreEqual(0f, help.Drop, "at the table's height the knees stay");
            Assert.Greater(help.Lean, 5f);
            Assert.Less(help.Lean, 45f);
            Assert.AreEqual(Arm * ReachRules.Comfort, Gap(help, target), 0.005f, "the shoulder brought to an easy arm's length");
            Assert.Greater(Vector3.Dot(Quaternion.AngleAxis(help.Lean, help.Axis) * Vector3.up, Vector3.forward), 0f, "leant towards it");
        }

        /// <summary>A thing on the floor (the wrist a hand over it): the knees bend and the trunk leans, and the hand gets there.</summary>
        [Test]
        public void OnTheFloorTheKneesBendAndTheTrunkLeans()
        {
            var target = new Vector3(0.2f, 0.15f, 0.45f);
            var help = ReachRules.For(Shoulder, Arm, Hips, 0f, Vector3.up, 1f, target);
            Assert.Greater(help.Drop, 0.3f);
            Assert.LessOrEqual(help.Drop, ReachRules.MostDrop);
            Assert.Greater(help.Lean, 20f);
            Assert.LessOrEqual(Gap(help, target), Arm * ReachRules.Comfort + 0.005f, "within an easy arm's length");
        }

        /// <summary>A low thing the trunk may not bow all the way to (a keypad pressed standing): the knees bend deeper until the hand gets there.</summary>
        [Test]
        public void WhereTheTrunkMayNotBowFurtherTheKneesBendDeeper()
        {
            var target = new Vector3(0.2f, 0.45f, 0.4f);
            var free = ReachRules.For(Shoulder, Arm, Hips, 0f, Vector3.up, 1f, target);
            float most = free.Lean - 15f;
            Assert.Greater(most, 5f);
            var help = ReachRules.For(Shoulder, Arm, Hips, 0f, Vector3.up, 1f, target, most);
            Assert.LessOrEqual(help.Lean, most + 1e-3f);
            Assert.Greater(help.Drop, free.Drop + 0.02f);
            Assert.LessOrEqual(Gap(help, target), Arm * ReachRules.Comfort + 0.01f, "the hand still gets there");
            var ahead = ReachRules.For(Shoulder, Arm, Hips, 0f, Vector3.up, 1f, new Vector3(0.2f, 1f, 0.9f), 10f);
            Assert.AreEqual(0f, ahead.Drop, "nobody squats for a door's lever too far ahead");
        }

        /// <summary>Down on the knees the hips go no lower: the trunk leans for all of it (it stayed upright, as if the knees had bent, and the hand stopped short).</summary>
        [Test]
        public void WhereTheHipsMayNotSinkTheTrunkLeansForIt()
        {
            Vector3 hips = new(0f, 0.41f, 0f), shoulder = new(0.18f, 0.88f, 0.05f), target = new(0.2f, 0.3f, 0.3f);
            var help = ReachRules.For(shoulder, Arm, hips, 0f, Vector3.up, 1f, target, deepest: 0f);
            Assert.AreEqual(0f, help.Drop);
            Assert.Greater(help.Lean, 15f);
        }

        /// <summary>A thing nobody could reach: the lean that brings the hand closest, not the most there is.</summary>
        [Test]
        public void OutOfAnyReachTheBodyLeansAsFarAsHelps()
        {
            var target = new Vector3(0f, 1.2f, 4f);
            var help = ReachRules.For(Shoulder, Arm, Hips, 0f, Vector3.up, 1f, target);
            Assert.Greater(help.Lean, 20f);
            Assert.LessOrEqual(help.Lean, ReachRules.MostLean);
            var less = new ReachRules.Help(help.Drop, help.Lean - 10f, help.Axis);
            Assert.Less(Gap(help, target), Gap(less, target), "it leans as far as brings the hand closer");
            if (help.Lean + 10f <= ReachRules.MostLean)
                Assert.LessOrEqual(Gap(help, target), Gap(new ReachRules.Help(help.Drop, help.Lean + 10f, help.Axis), target) + 0.02f, "and no further than helps");
        }

        /// <summary>A thing straight overhead, a little out of easy reach: bowing only takes the shoulder from it — the trunk stays upright.</summary>
        [Test]
        public void OverheadTheTrunkStaysUpright()
        {
            var target = Shoulder + Vector3.up * 0.68f;
            Assert.Greater((target - Shoulder - ReachRules.GirdleCarry(Shoulder, target, Vector3.up, 1f)).magnitude, Arm * ReachRules.Comfort, "(out of easy reach)");
            var help = ReachRules.For(Shoulder, Arm, Hips, 0f, Vector3.up, 1f, target);
            Assert.AreEqual(0f, help.Lean);
            Assert.AreEqual(0f, help.Drop);
        }

        /// <summary>A thing a little to the side of the middle, in line with the reaching shoulder: the trunk bows straight ahead, not aside.</summary>
        [Test]
        public void InLineWithTheShoulderTheTrunkBowsStraightAhead()
        {
            var help = ReachRules.For(Shoulder, Arm, Hips, 0f, Vector3.up, 1f, new Vector3(Shoulder.x, 1.0f, 0.7f));
            Assert.Greater(help.Lean, 5f);
            Assert.AreEqual(1f, Vector3.Dot(help.Axis, Vector3.right), 1e-4f);
        }

        /// <summary>
        /// The elbow bends the way an elbow bends wherever the hand is: a hand let down to the hip has its elbow behind the
        /// arm's line (never in front: bent backwards), a hand held ahead has it below, a raised one out to the side.
        /// </summary>
        [Test]
        public void TheElbowBendsTheWayAnElbowBends()
        {
            Vector3 up = Vector3.up, ahead = Vector3.forward, outward = Vector3.right;
            var hanging = ReachRules.ElbowPole(Shoulder, Shoulder + new Vector3(0.02f, -0.5f, 0.08f), up, ahead, outward, 0.3f);
            Assert.Less(hanging.z, Shoulder.z, "a hand at the hip: the elbow behind");
            Assert.Greater(hanging.x, Shoulder.x, "and out");
            var held = ReachRules.ElbowPole(Shoulder, Shoulder + new Vector3(0f, -0.05f, 0.5f), up, ahead, outward, 0.3f);
            Assert.Less(held.y, Shoulder.y - 0.1f, "a hand held ahead: the elbow below");
            var raised = ReachRules.ElbowPole(Shoulder, Shoulder + new Vector3(0f, 0.5f, 0.1f), up, ahead, outward, 0.3f);
            Assert.Greater(raised.x, Shoulder.x + 0.1f, "a raised hand: the elbow out");
        }

        /// <summary>Bowing forward, the hips go back: the weight stays over the feet.</summary>
        [Test]
        public void BowingTheHipsGoBack()
        {
            var shift = ReachRules.HipsShift(Vector3.right, Vector3.up, 60f, 1f);
            Assert.Less(shift.z, -0.1f);
            Assert.AreEqual(0f, shift.y, 1e-5f);
            Assert.AreEqual(Vector3.zero, ReachRules.HipsShift(Vector3.right, Vector3.up, 0f, 1f));
        }

        [Test]
        public void TheShoulderGoesForwardOnlyForWhatTheArmDoesNotReach()
        {
            Vector3 collar = new(0.02f, 1.45f, 0f), shoulder = new(0.18f, 1.45f, 0f);
            const float arm = 0.5f;
            var near = shoulder + new Vector3(0f, -0.1f, 0.4f);
            Assert.AreEqual(0f, ReachRules.Stretch(collar, shoulder, near, arm), "the arm gets there by itself");
            var far = shoulder + new Vector3(0f, 0f, 0.52f);
            float turn = ReachRules.Stretch(collar, shoulder, far, arm);
            Assert.That(turn, Is.InRange(1f, ReachRules.StretchMost));
            var put = ReachRules.Stretched(collar, shoulder, far, turn);
            Assert.That((far - put).magnitude, Is.EqualTo(arm * ReachRules.StretchArm).Within(0.001f), "as far as it takes, no further");
            Assert.That((put - collar).magnitude, Is.EqualTo((shoulder - collar).magnitude).Within(1e-4f), "the collar bone keeps its length");
            Assert.That(ReachRules.Stretch(collar, shoulder, shoulder + Vector3.forward * 2f, arm), Is.EqualTo(ReachRules.StretchMost).Within(0.05f), "and never past its most");
        }

        [Test]
        public void AShoulderGoesAfterAThingHeldUpAndNotAfterOneGoingToThePocket()
        {
            // (from the eyes of a person of scale 1: the right shoulder)
            Vector3 shoulder = new(0.17f, -0.112f, -0.118f);
            float Raised(float lowered, Vector3 wrist, float pitch)
            {
                HeldGripRules.Anchor(lowered, out var at, out var turn);
                var inAnchor = Quaternion.Inverse(HeldGripRules.AnchorTurn) * (wrist - HeldGripRules.AnchorFromEyes);
                return ReachRules.Raised(Quaternion.Euler(pitch, 0f, 0f) * (at + turn * inAnchor) - shoulder, Vector3.up, Vector3.forward);
            }
            foreach (var wrist in new[] { HeldGripRules.WristFromEyes, HoldRules.Of(GripKind.Wrap, true).Wrist })
            {
                foreach (float pitch in new[] { -70f, -40f, -20f, 0f }) Assert.Greater(Raised(0f, wrist, pitch), 0.95f, $"held up, the look {pitch}°");
                foreach (float pitch in new[] { 0f, 30f, 60f }) Assert.Less(Raised(1f, wrist, pitch), 0.02f, $"in the pocket, the look {pitch}°");
            }
        }
    }
}
