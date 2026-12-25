using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Which take a robot with a skeleton shows, how fast it walks and how it stands (<see cref="RobotTakeRules"/>, <see cref="RobotGait"/>, <see cref="FootHold"/>).</summary>
    public class RobotTakeRulesTests
    {
        static readonly RobotGait Gait = new() { WalkSpeed = 1.8f, WalkTime = 0.9f, RunSpeed = 4f, RunTime = 0.63f };

        [Test]
        public void TheTakeFollowsWhatTheRobotDoes()
        {
            Assert.AreEqual(RobotTake.Idle, RobotTakeRules.TakeOf(RobotTake.Idle, false, false, 0f));
            Assert.AreEqual(RobotTake.Move, RobotTakeRules.TakeOf(RobotTake.Idle, false, false, 1.8f));
            Assert.AreEqual(RobotTake.Rest, RobotTakeRules.TakeOf(RobotTake.Idle, false, true, 0f), "at its station");
            Assert.AreEqual(RobotTake.Move, RobotTakeRules.TakeOf(RobotTake.Rest, false, true, 1.2f), "backing up to it: still walking");
            Assert.AreEqual(RobotTake.Off, RobotTakeRules.TakeOf(RobotTake.Move, true, true, 4f), "switched off, whatever it did");
            float between = (RobotTakeRules.StartsAt + RobotTakeRules.StopsAt) / 2f;
            Assert.AreEqual(RobotTake.Move, RobotTakeRules.TakeOf(RobotTake.Move, false, false, between), "slowing down it does not flicker between the two…");
            Assert.AreEqual(RobotTake.Idle, RobotTakeRules.TakeOf(RobotTake.Idle, false, false, between), "…nor starting");
        }

        [Test]
        public void TheFeetGoAsFastAsTheGround()
        {
            Assert.AreEqual(1f, Gait.Rate(Gait.WalkSpeed), 1e-4f, "the walk at its own speed");
            Assert.AreEqual(1f, Gait.Rate(Gait.RunSpeed), 1e-4f, "the run at its own");
            Assert.AreEqual(0.5f, Gait.Rate(Gait.WalkSpeed / 2f), 1e-4f, "slower than the walk: the walk, slowed");
            Assert.AreEqual(1f, Gait.Rate(2.8f), 0.1f, "between the two the blend is near its own speed");
            Assert.AreEqual(0f, Gait.Rate(0f), 1e-4f);
            Assert.AreEqual(RobotTakeRules.FastestRate, Gait.Rate(100f), 1e-4f, "never a blur");
            Assert.AreEqual(1f, default(RobotGait).Rate(1f), "no takes: nothing to divide by");
        }

        [Test]
        public void ItBacksUpOnlyWhenItReallyGoesBackwards()
        {
            Assert.IsTrue(RobotTakeRules.Backwards(-1f, 1f));
            Assert.IsFalse(RobotTakeRules.Backwards(-0.2f, 1f), "sideways");
            Assert.IsFalse(RobotTakeRules.Backwards(0f, 0f), "standing");
        }

        [Test]
        public void AStandingFootStaysPutUntilItsPlaceIsFarThenStepsOver()
        {
            var foot = new FootHold();
            foot.Put(Vector3.zero, 0f);
            foot.Tick(0.02f, new Vector3(0.05f, 0f, 0f), 10f, true);
            Assert.AreEqual(Vector3.zero, foot.Position, "the body shifts over it");
            Assert.AreEqual(0f, foot.Yaw);

            var place = new Vector3(0.3f, 0f, 0f);
            foot.Tick(0.02f, place, 40f, false);
            Assert.IsFalse(foot.Stepping, "not while the other foot steps");
            int landed = 0;
            float highest = 0f;
            for (float t = 0f; t < FootHold.StepTime + 0.1f; t += 0.02f)
            {
                if (foot.Tick(0.02f, place, 40f, true)) landed++;
                highest = Mathf.Max(highest, foot.Position.y);
            }
            Assert.AreEqual(1, landed, "one step, heard once");
            Assert.AreEqual(place, foot.Position);
            Assert.AreEqual(40f, foot.Yaw, 1e-3f);
            Assert.AreEqual(FootHold.StepLift, highest, 0.01f);
        }

        [Test]
        public void AStandingFootRidesWithItsFloor()
        {
            var foot = new FootHold();
            foot.Put(Vector3.zero, 0f);
            foot.Tick(0.02f, new Vector3(0f, 1.5f, 0f), 0f, true);
            Assert.AreEqual(1.5f, foot.Position.y, 1e-5f, "a lift");
        }
    }
}
