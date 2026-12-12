using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>«Ready — act»: what a robot's attack shows before it lands, and who it misses.</summary>
    public class TelegraphRulesTests
    {
        static readonly AttackKind[] Kinds =
        {
            AttackKind.Hit, AttackKind.Net, AttackKind.Shoot, AttackKind.Sedate, AttackKind.Pester, AttackKind.Gas, AttackKind.Shriek,
        };

        [Test]
        public void AnAttackIsReadyThenActsThenComesBack()
        {
            const float windup = 0.6f;
            Assert.AreEqual(AttackPhase.None, TelegraphRules.Phase(-0.1f, windup));
            Assert.AreEqual(AttackPhase.Ready, TelegraphRules.Phase(0f, windup));
            Assert.AreEqual(AttackPhase.Ready, TelegraphRules.Phase(0.59f, windup));
            Assert.AreEqual(AttackPhase.Act, TelegraphRules.Phase(0.61f, windup));
            Assert.AreEqual(AttackPhase.Recover, TelegraphRules.Phase(windup + TelegraphRules.ActTime + 0.1f, windup));
            Assert.AreEqual(AttackPhase.None, TelegraphRules.Phase(windup + TelegraphRules.ActTime + TelegraphRules.RecoverTime + 0.01f, windup));
        }

        [Test]
        public void TheSwingGoesBackBeforeItGoesForward()
        {
            const float windup = 0.6f;
            Assert.AreEqual(0f, TelegraphRules.Swing(0f, windup), 1e-4f);
            Assert.Less(TelegraphRules.Swing(windup * 0.5f, windup), -0.6f, "half way through the windup it is well back already");
            Assert.AreEqual(-1f, TelegraphRules.Swing(windup - 1e-4f, windup), 0.01f);
            Assert.AreEqual(1f, TelegraphRules.Swing(windup + TelegraphRules.ActTime, windup), 0.01f);
            Assert.AreEqual(0f, TelegraphRules.Swing(windup + TelegraphRules.ActTime + TelegraphRules.RecoverTime, windup), 1e-4f);
            // never forward while it gets ready: nothing that looks like the blow before the blow
            for (float t = 0f; t < windup; t += 0.02f) Assert.LessOrEqual(TelegraphRules.Swing(t, windup), 0f);
        }

        [Test]
        public void EveryKindOfAttackShowsItsWindupAndEndsAtRest()
        {
            foreach (var kind in Kinds)
            {
                var ready = TelegraphRules.Pose(kind, 0.5f, 0.6f);
                float shown = Mathf.Abs(ready.Lean) + Mathf.Abs(ready.Lift) + Mathf.Abs(ready.Push) + Mathf.Abs(ready.Swell) + ready.Shake + ready.Tuck;
                Assert.Greater(shown, 0.5f, $"{kind}: the body shows it is about to act");
                var after = TelegraphRules.Pose(kind, 0.6f + TelegraphRules.ActTime + TelegraphRules.RecoverTime + 0.01f, 0.6f);
                Assert.AreEqual(0f, Mathf.Abs(after.Lean) + Mathf.Abs(after.Lift) + Mathf.Abs(after.Push) + Mathf.Abs(after.Swell) + after.Shake + after.Tuck, 1e-4f, $"{kind}: back at rest");
            }
        }

        [Test]
        public void ABlowMissesWhoSteppedOutOfReach()
        {
            var robot = Vector3.zero;
            Assert.IsTrue(TelegraphRules.Lands(AttackKind.Hit, robot, new Vector3(0f, 1f, 1.6f), Vector3.zero, 1.7f));
            Assert.IsTrue(TelegraphRules.Lands(AttackKind.Hit, robot, new Vector3(0f, 1f, 1.7f + TelegraphRules.ReachSlack - 0.01f), Vector3.zero, 1.7f), "a small step back is not enough");
            Assert.IsFalse(TelegraphRules.Lands(AttackKind.Hit, robot, new Vector3(0f, 1f, 1.7f + TelegraphRules.ReachSlack + 0.05f), Vector3.zero, 1.7f));
            Assert.IsFalse(TelegraphRules.Lands(AttackKind.Sedate, robot, new Vector3(2.2f, 0f, 0f), Vector3.zero, 1.7f));
        }

        [Test]
        public void ABlowFromTheFloorDoesNotReachTheNextFlightOfStairs()
        {
            var robot = Vector3.zero;
            float aim = TelegraphRules.AimRise;
            Assert.IsTrue(TelegraphRules.Lands(AttackKind.Hit, robot, new Vector3(0f, aim + 0.5f, 1f), Vector3.zero, 1.7f), "a few stairs up");
            Assert.IsFalse(TelegraphRules.Lands(AttackKind.Hit, robot, new Vector3(0f, aim + 2f, 1f), Vector3.zero, 1.7f), "the flight above, 2 m up");
            Assert.IsFalse(TelegraphRules.Lands(AttackKind.Hit, robot, new Vector3(0f, aim - 2f, 1f), Vector3.zero, 1.7f), "the flight below");
            Assert.IsTrue(TelegraphRules.Lands(AttackKind.Hit, robot, new Vector3(0f, aim - 2f, 1f), Vector3.zero, 1.7f, hover: 2f), "a hovering robot dives at any height");
        }

        [Test]
        public void AShotGoesWhereItWasAimedNotWhereThePlayerIsNow()
        {
            var aim = new Vector3(5f, 1f, 0f);
            Assert.IsTrue(TelegraphRules.Lands(AttackKind.Shoot, Vector3.zero, aim + Vector3.right * 0.3f, aim, 11f), "stood still");
            Assert.IsFalse(TelegraphRules.Lands(AttackKind.Shoot, Vector3.zero, aim + Vector3.right * 1f, aim, 11f), "stepped aside");
            Assert.IsTrue(TelegraphRules.Lands(AttackKind.Net, Vector3.zero, aim + Vector3.right * 1f, aim, 5f), "a net is wider");
            Assert.IsFalse(TelegraphRules.Lands(AttackKind.Net, Vector3.zero, aim + Vector3.right * 1.5f, aim, 5f));
        }

        [Test]
        public void TheAimStopsAMomentBeforeTheAttack()
        {
            Assert.AreEqual(0.9f - TelegraphRules.AimHold, TelegraphRules.AimStops(0.9f), 1e-4f);
            Assert.IsTrue(TelegraphRules.Follows(0.5f, 0.9f));
            Assert.IsFalse(TelegraphRules.Follows(0.7f, 0.9f));
            // a short windup: most of it still follows
            Assert.AreEqual(0.3f * (1f - TelegraphRules.AimHoldShare), TelegraphRules.AimStops(0.3f), 1e-4f);
        }

        [Test]
        public void TheStrongerTheEffectTheLongerTheWindup()
        {
            // the defaults the builder gives the robots (their configs carry the numbers)
            float talk = RobotTraits.WindupOf(AttackKind.Pester), net = RobotTraits.WindupOf(AttackKind.Net);
            float hit = RobotTraits.WindupOf(AttackKind.Hit), sedate = RobotTraits.WindupOf(AttackKind.Sedate), shot = RobotTraits.WindupOf(AttackKind.Shoot);
            Assert.Less(talk, net + 0.2f);
            Assert.Less(net, hit, "a net only holds, a blow puts down");
            Assert.Less(hit, sedate, "a sedative puts out whatever the health");
            Assert.Less(hit, shot, "a shot reaches from across the room");
            foreach (var kind in Kinds) Assert.Greater(RobotTraits.WindupOf(kind), 0.15f, $"{kind}: there is always something to see");
        }
    }
}
