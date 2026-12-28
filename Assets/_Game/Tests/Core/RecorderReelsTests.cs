using System;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The listener's reels (<see cref="RecorderReels"/>): what it is about can be told by how they wind.</summary>
    public class RecorderReelsTests
    {
        const float Frame = 1f / 60f;

        static MachineMotion At(RobotState state, float off = 0f) => new() { State = state, Off = off, Seed = 3f };

        static void For(RecorderReels reels, float seconds, MachineMotion m, float dt = Frame, Action each = null)
        {
            for (float t = 0f; t < seconds - dt * 0.5f; t += dt)
            {
                reels.Step(m, dt);
                each?.Invoke();
            }
        }

        static RecorderReels Playing()
        {
            var reels = new RecorderReels(3f);
            For(reels, 2f, At(RobotState.Patrol));
            return reels;
        }

        static RecorderReels Flying()
        {
            var reels = Playing();
            For(reels, 3f, At(RobotState.Chase));
            return reels;
        }

        [Test]
        public void WithNobodyAboutItPlaysSlowlyAndTheThinReelTurnsFaster()
        {
            var reels = Playing();
            float slowest = float.MaxValue, fastest = 0f;
            For(reels, 12f, At(RobotState.Patrol), each: () =>
            {
                slowest = Mathf.Min(slowest, reels.RateA);
                fastest = Mathf.Max(fastest, reels.RateA);
                Assert.Greater(reels.RateB, reels.RateA, "one tape: the reel with less on it turns faster");
            });
            Assert.Greater(slowest, 35f, "it never stands");
            Assert.Less(fastest, 100f, "nor hurries");
            Assert.Greater(fastest - slowest, 5f, "it drags a little: an old machine");
        }

        [Test]
        public void HearingSomethingItStopsJerksBackAndPlaysAgain()
        {
            var reels = Playing();
            float stopped = -1f, back = -1f, again = -1f, t = 0f;
            For(reels, 4f, At(RobotState.Investigate), each: () =>
            {
                t += Frame;
                if (stopped < 0f && Mathf.Abs(reels.RateA) < 1f) stopped = t;
                if (stopped >= 0f && back < 0f && reels.RateA < -150f) back = t;
                if (back >= 0f && again < 0f && reels.RateA > 100f) again = t;
            });
            Assert.That(stopped, Is.InRange(0f, 0.5f), "it stops");
            Assert.That(back, Is.InRange(stopped + 0.2f, 1.5f), "jerks back");
            Assert.That(again, Is.InRange(back + 0.3f, 3f), "and plays that place again");
            int times = 0;
            bool backwards = false;
            For(reels, 18f, At(RobotState.Investigate), each: () =>
            {
                if (reels.RateA < -150f && !backwards) times++;
                backwards = reels.RateA < -150f || backwards && reels.RateA < 0f;
            });
            Assert.That(times, Is.InRange(2, 4), "over and over, while it listens");
        }

        [Test]
        public void NoticingSomeoneItScreamsUpBackwards()
        {
            var reels = Playing();
            For(reels, 0.4f, At(RobotState.Alerted));
            float soon = reels.RateA;
            For(reels, 0.6f, At(RobotState.Alerted));
            float later = reels.RateA;
            For(reels, 2f, At(RobotState.Chase));
            Assert.Less(soon, -150f);
            Assert.Less(later, soon - 400f, "faster and faster");
            Assert.Less(reels.RateA, later - 300f);
            Assert.Less(reels.RateB, reels.RateA, "the thin reel faster still");
        }

        [Test]
        public void ABlowBrakesTheReelsDeadBeforeItLands()
        {
            const float windup = 0.5f; // (RobotListener's: ActorsBuilder)
            var reels = Flying();
            var m = At(RobotState.Chase);
            float t = 0f, dead = -1f;
            for (; t < windup + TelegraphRules.ActTime; t += Frame)
            {
                m.Pose = TelegraphRules.Pose(AttackKind.Hit, t + Frame, windup);
                reels.Step(m, Frame);
                if (dead < 0f && reels.RateA == 0f && reels.RateB == 0f) dead = t;
            }
            Assert.That(dead, Is.InRange(0f, windup * 0.5f), "it reads long before the blow");
            Assert.AreEqual(0f, reels.RateA, "and holds through it");
            m.Pose = default;
            For(reels, 2f, m);
            Assert.Less(reels.RateA, -800f, "then the tape flies on");
        }

        [Test]
        public void SwitchedOffTheReelsRunDownEachInItsOwnTimeAndStartAgain()
        {
            foreach (var reels in new[] { Playing(), Flying() })
            {
                float a = -1f, b = -1f, t = 0f;
                For(reels, 9f, At(RobotState.Patrol, 1f), each: () =>
                {
                    t += Frame;
                    if (a < 0f && reels.RateA == 0f) a = t;
                    if (b < 0f && reels.RateB == 0f) b = t;
                });
                Assert.Greater(b, 0.2f, "not at once");
                Assert.Greater(a, b * 1.3f, "the heavy one longer");
                Assert.IsTrue(reels.Still);
                float at = reels.TurnA;
                For(reels, 1f, At(RobotState.Patrol, 1f));
                Assert.AreEqual(at, reels.TurnA, "it stands");
                For(reels, 2f, At(RobotState.Patrol));
                Assert.IsFalse(reels.Still);
                Assert.Greater(reels.RateA, 35f, "switched on it plays again");
            }
        }

        [Test]
        public void NothingJumpsWhateverItIsToldAndTheRockHasALimit()
        {
            var reels = new RecorderReels(7f);
            var rng = new System.Random(5);
            float a = reels.TurnA, b = reels.TurnB;
            for (int i = 0; i < 400; i++)
            {
                var m = At((RobotState)rng.Next(5), rng.Next(4) == 0 ? 1f : 0f);
                m.Start = rng.Next(3) == 0 ? 1f : 0f;
                m.Stomp = rng.Next(3) == 0 ? 1f : 0f;
                m.Pose.Swing = rng.Next(3) - 1;
                for (int k = rng.Next(1, 40); k > 0; k--)
                {
                    reels.Step(m, Frame);
                    // (as far as it winds in a frame, and what it rocks)
                    Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(a, reels.TurnA)), Mathf.Abs(reels.RateA) * Frame + RecorderReels.MaxRock + 0.1f);
                    Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(b, reels.TurnB)), Mathf.Abs(reels.RateB) * Frame + RecorderReels.MaxRock + 0.1f);
                    (a, b) = (reels.TurnA, reels.TurnB);
                }
            }
        }

        [Test]
        public void ItWindsTheSameAtAnyFrameRate()
        {
            float Wound(float dt)
            {
                var reels = new RecorderReels(3f);
                float sum = 0f, last = reels.TurnA;
                void Add()
                {
                    sum += Mathf.DeltaAngle(last, reels.TurnA);
                    last = reels.TurnA;
                }
                For(reels, 6f, At(RobotState.Patrol), dt, Add);
                For(reels, 6f, At(RobotState.Investigate), dt, Add);
                return sum;
            }
            float usual = Wound(1f / 60f);
            Assert.AreEqual(usual, Wound(1f / 15f), 25f);
            Assert.AreEqual(usual, Wound(1f / 200f), 25f);
        }
    }
}
