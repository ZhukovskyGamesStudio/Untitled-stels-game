using NUnit.Framework;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Health, laughing gas and footstep noise of the player (pure rules).</summary>
    public class PlayerRulesTests
    {
        [Test]
        public void OnALadderTheHandsHoldNothingNotEvenTheMap()
        {
            Assert.IsTrue(PlayerRules.HandsHold(false, false, false, false, BodyPose.None, false), "walking: the thing is in the hand");
            Assert.IsTrue(PlayerRules.HandsHold(false, false, false, false, BodyPose.Work, false), "working with E: still held");
            Assert.IsFalse(PlayerRules.HandsHold(false, false, false, false, BodyPose.Ladder, false), "both hands are on the rungs");
            Assert.IsFalse(PlayerRules.HandsHold(false, false, false, false, BodyPose.PullUp, false), "both hands are on the edge");
            Assert.IsFalse(PlayerRules.HandsHold(false, false, false, true, BodyPose.None, false), "both hands are on the wheel");
            Assert.IsFalse(PlayerRules.HandsHold(false, false, false, false, BodyPose.None, true), "both hands are in the net");
            Assert.IsFalse(PlayerRules.HandsHold(true, false, false, false, BodyPose.None, false), "lying");
        }

        [Test]
        public void OneHitAndYouLieUntilATeammateComes()
        {
            var h = HealthState.Fresh(0f);
            Assert.IsFalse(h.TryHit(1f), "invulnerable right after the house starts");
            Assert.IsTrue(h.TryHit(4f));
            Assert.IsTrue(h.Downed, "one hit: out");
            Assert.IsFalse(h.TryHit(5f), "no hits while lying");
            h.Revive(70f);
            Assert.IsFalse(h.Downed, "a teammate brings you round");
            Assert.IsFalse(h.TryHit(71f), "short protection after the revive");
            Assert.IsTrue(h.TryHit(73f), "then any hit is out again");
        }

        [Test]
        public void TheSedativeAndTheGasKnockOutWhateverTheGrace()
        {
            var h = HealthState.Fresh(0f);
            h.Knockout(0.5f);
            Assert.IsTrue(h.Downed);
            Assert.AreEqual(0.5f, h.DownedAt);
        }

        [Test]
        public void LaughingGasMakesNoiseAndKnocksOut()
        {
            var gas = new GasExposure();
            int laughs = 0;
            GasExposure.Effect last = GasExposure.Effect.None;
            for (float t = 0; t < gas.Limit + 0.5f; t += 0.1f)
            {
                last = gas.Tick(true, 0.1f);
                if (last == GasExposure.Effect.Laugh) laughs++;
                if (last == GasExposure.Effect.Knockout) break;
            }
            Assert.AreEqual(GasExposure.Effect.Knockout, last);
            int expected = (int)((gas.Limit - gas.LaughAfter) / gas.LaughInterval);
            Assert.That(laughs, Is.InRange(expected - 1, expected + 2), "laughs every 1.2 s once it kicks in");
        }

        [Test]
        public void GasWearsOffIndoors()
        {
            var gas = new GasExposure();
            for (int i = 0; i < 100; i++) gas.Tick(true, 0.1f);
            Assert.IsTrue(gas.Laughing);
            for (int i = 0; i < 10; i++) Assert.AreEqual(GasExposure.Effect.None, gas.Tick(false, 0.1f), "no laughing inside");
            for (int i = 0; i < 30; i++) gas.Tick(false, 0.1f);
            Assert.AreEqual(0f, gas.Time, 1e-4f, "three times faster than it builds up");
        }

        [Test]
        public void FootstepsAreQuietWhenCrouchingAndLoudWhenRunning()
        {
            var steps = new FootstepNoise();
            Assert.Less(steps.Radius(true, false), steps.Radius(false, false));
            Assert.Greater(steps.Radius(false, true), steps.Radius(false, false));
            Assert.Less(FootstepNoise.Interval(false, true), FootstepNoise.Interval(false, false), "running steps come faster");
        }

        [Test]
        public void StandingStillOrJumpingMakesNoSteps()
        {
            var steps = new FootstepNoise();
            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(0f, steps.Tick(0.2f, true, false, false, 0.1f), "standing");
                Assert.AreEqual(0f, steps.Tick(4f, false, false, false, 0.1f), "in the air");
            }
            float total = 0f;
            int count = 0;
            for (int i = 0; i < 20; i++)
            {
                float r = steps.Tick(3.6f, true, false, false, 0.1f);
                if (r > 0f) { total += r; count++; }
            }
            Assert.AreEqual(4, count, "a step every 0.45 s over two seconds");
            Assert.AreEqual(steps.WalkRadius, total / count);
        }

        [Test]
        public void LandingNoiseGrowsWithTheFall()
        {
            Assert.AreEqual(0f, FootstepNoise.LandingRadius(2f), "stepping down a stair");
            Assert.Greater(FootstepNoise.LandingRadius(9f), FootstepNoise.LandingRadius(4f));
            Assert.AreEqual(14f, FootstepNoise.LandingRadius(20f), 1e-4f, "capped");
        }

        [Test]
        public void AWatchedViewIsFollowedSmoothlyAndACutAtOnce()
        {
            var offset = new Vector3(0f, 1.6f, 0f);
            var turn = Quaternion.identity;
            var bob = new Vector3(0.02f, 1.63f, 0f);
            var look = Quaternion.Euler(-20f, 0f, 0f);
            PlayerRules.FollowView(ref offset, ref turn, bob, look, 1f / 120f);
            Assert.Greater(offset.y, 1.6f, "on its way");
            Assert.Less(offset.y, 1.63f, "not a jump between network updates");
            Assert.Greater(Quaternion.Angle(Quaternion.identity, turn), 0f);
            for (int i = 0; i < 60; i++) PlayerRules.FollowView(ref offset, ref turn, bob, look, 1f / 120f);
            Assert.AreEqual(bob.y, offset.y, 1e-3f, "half a second later: exactly their eyes");
            Assert.Less(Quaternion.Angle(look, turn), 0.1f);

            var screen = new Vector3(6f, 2.5f, 4f); // a terminal's picture through a security camera
            var lens = Quaternion.Euler(30f, 90f, 0f);
            PlayerRules.FollowView(ref offset, ref turn, screen, lens, 1f / 120f);
            Assert.AreEqual(screen, offset, "a cut, no flight through the walls");
            Assert.AreEqual(lens, turn);
        }
    }
}
