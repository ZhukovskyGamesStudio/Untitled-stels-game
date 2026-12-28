using System;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The thumper's load on its springs (<see cref="ArmchairSway"/>).</summary>
    public class ArmchairSwayTests
    {
        const float Windup = 0.75f;

        static MachineMotion At(float speed = 0f, float turn = 0f, float off = 0f, float start = 0f, float blow = -1f, RobotState state = RobotState.Patrol) => new()
        {
            Velocity = new Vector3(0f, 0f, speed), TurnRate = turn, State = state, Off = off, Start = start, Attack = AttackKind.Hit,
            Pose = TelegraphRules.Pose(AttackKind.Hit, blow, Windup), Seed = 3f,
        };

        static void Run(ArmchairSway sway, float seconds, int fps, Func<float, MachineMotion> at, Action<float> each = null)
        {
            int frames = Mathf.RoundToInt(seconds * fps);
            for (int i = 1; i <= frames; i++)
            {
                float t = i / (float)fps;
                sway.Step(at(t), 1f / fps);
                each?.Invoke(t);
            }
        }

        static float Eased(float to, float t) => to * (1f - Mathf.Exp(-6f * Mathf.Max(t, 0f)));

        static void Limits(ArmchairSway sway)
        {
            Assert.That(sway.Pitch, Is.InRange(-ArmchairSway.RearLean - ArmchairSway.MaxLean * 0.5f - 1e-3f, ArmchairSway.SlamLean + ArmchairSway.MaxLean + 1e-3f));
            Assert.That(sway.Roll, Is.InRange(-ArmchairSway.OffLean - 1f, ArmchairSway.OffLean + 1f));
            Assert.That(sway.Shift.y, Is.InRange(-ArmchairSway.OffSink - ArmchairSway.MaxSink * 0.45f - 1e-4f, ArmchairSway.RearLift + ArmchairSway.MaxRise + 1e-4f));
            Assert.That(sway.Shift.z, Is.InRange(-ArmchairSway.RearBack - 1e-4f, ArmchairSway.SlamForward + 1e-4f));
        }

        [Test]
        public void ItKeepsWithinWhatTheModelWasCheckedFor([Values(15, 60, 200)] int fps)
        {
            var sway = new ArmchairSway(3f);
            float next = 0f;
            Run(sway, 12f, fps, t => At(t % 3f < 1.6f ? 3f : 0f, t % 2f < 1f ? 120f : -120f, start: t % 4f < 0.4f ? 1f : 0f, blow: t % 2.5f, state: RobotState.Chase), t =>
            {
                if (t >= next)
                {
                    next = t + 0.14f;
                    for (int k = 0; k < ArmchairSway.LegCount; k++)
                        if (ArmchairSway.Group(k) == 0) sway.Land(ArmchairSway.Foot(k));
                }
                Limits(sway);
            });
        }

        [Test]
        public void AFootfallIsFeltAndDiesAway()
        {
            var sway = new ArmchairSway(3f);
            Run(sway, 1f, 60, _ => At());
            float before = sway.Shift.y, lowest = 0f;
            for (int k = 0; k < 2; k++) sway.Land(ArmchairSway.Foot(k));
            Run(sway, 0.3f, 60, _ => At(), _ => lowest = Mathf.Min(lowest, sway.Shift.y - before));
            Assert.Less(lowest, -0.003f, "it sinks");
            Run(sway, 1.5f, 60, _ => At());
            Assert.AreEqual(before, sway.Shift.y, 0.004f, "and comes up again");
        }

        [Test]
        public void ItLeansBackAsItSetsOffAndSwaysPastAsItStops()
        {
            var sway = new ArmchairSway(3f);
            float back = 0f, past = 0f, again = 0f;
            Run(sway, 5f, 60, t => At(t < 2.5f ? Eased(3f, t) : 3f - Eased(3f, t - 2.5f)), t =>
            {
                if (t < 0.6f) back = Mathf.Min(back, sway.Pitch);
                else if (t > 2.5f) { past = Mathf.Max(past, sway.Pitch); again = Mathf.Min(again, sway.Pitch); }
            });
            Assert.Less(back, -0.8f, "its load stays behind");
            Assert.Greater(past, 2f, "its load goes on");
            Assert.Less(again, -0.4f, "and swings back");
            Assert.Less(Mathf.Abs(sway.Pitch), 0.6f, "and settles");
        }

        [Test]
        public void StandingItIsNeverQuiteStillAndNeverRestless()
        {
            var sway = new ArmchairSway(3f);
            Vector2 y = Vector2.zero, roll = Vector2.zero;
            Run(sway, 40f, 60, _ => At(), _ =>
            {
                y = new Vector2(Mathf.Min(y.x, sway.Shift.y), Mathf.Max(y.y, sway.Shift.y));
                roll = new Vector2(Mathf.Min(roll.x, sway.Roll), Mathf.Max(roll.y, sway.Roll));
            });
            Assert.That(y.y - y.x, Is.InRange(0.002f, 0.02f), "it breathes");
            Assert.That(roll.y - roll.x, Is.InRange(0.4f, 5f), "it shifts its weight");
        }

        [Test]
        public void FeelingSomeoneItLurchesUp()
        {
            var sway = new ArmchairSway(3f);
            Run(sway, 1f, 60, _ => At());
            float highest = 0f;
            Run(sway, 0.4f, 60, t => At(start: Mathf.Max(0f, 1f - 2.2f * t), state: RobotState.Alerted), _ => highest = Mathf.Max(highest, sway.Shift.y));
            Assert.Greater(highest, 0.02f);
        }

        [Test]
        public void ItRearsUpHoldsAndComesDownForward([Values(15, 60, 200)] int fps)
        {
            var sway = new ArmchairSway(3f);
            Run(sway, 1f, fps, _ => At());
            float held = 0f, down = 0f, forward = 0f, lowest = 0f;
            Run(sway, 2.5f, fps, t => At(blow: t), t =>
            {
                if (t > Windup - 0.2f && t < Windup) held = held == 0f ? sway.Pitch : Mathf.Max(held, sway.Pitch);
                if (t < Windup) return;
                down = Mathf.Max(down, sway.Pitch);
                forward = Mathf.Max(forward, sway.Shift.z);
                lowest = Mathf.Min(lowest, sway.Shift.y);
            });
            Assert.Less(held, -10f, "up on its hind legs all through the end of the windup");
            Assert.Greater(down, 5f, "through, nose down");
            Assert.Greater(forward, 0.09f);
            Assert.Less(lowest, -0.05f, "its springs squash");
            Assert.AreEqual(0f, sway.Pitch, 1f, "and it is back");
            Assert.AreEqual(0f, sway.Shift.z, 1e-3f);
        }

        [Test]
        public void SwitchedOffItSinksOneSideFirstAndLiesStillAndRisesAgain([Values(15, 60, 200)] int fps)
        {
            var sway = new ArmchairSway(3f);
            Run(sway, 1f, fps, _ => At(1.2f));
            float most = 0f, was = 0f;
            Run(sway, 6f, fps, t => At(off: Mathf.Min(1f, 1.5f * t)), _ =>
            {
                most = Mathf.Max(most, Mathf.Abs(sway.Roll));
                Assert.GreaterOrEqual(sway.Fallen, was, "never up");
                was = sway.Fallen;
                Limits(sway);
            });
            Assert.IsTrue(sway.Still);
            Assert.AreEqual(ArmchairSway.OffSink, sway.Fallen, 1e-4f);
            Assert.Greater(most, Mathf.Abs(sway.Roll) + 1f, "one side went first");
            var lies = sway.Shift;
            Run(sway, 1f, fps, _ => At(off: 1f));
            Assert.AreEqual(lies, sway.Shift);
            Run(sway, 3f, fps, t => At(off: Mathf.Max(0f, 1f - 3f * t)));
            Assert.IsFalse(sway.Still);
            Assert.AreEqual(0f, sway.Fallen);
            Assert.AreEqual(0f, sway.Shift.y, 0.01f);
        }

        [Test]
        public void NothingJumps()
        {
            var sway = new ArmchairSway(3f);
            float y = 0f, pitch = 0f, roll = 0f;
            // walks, stops, rears up, is switched off with that (its pose is gone at once), is switched on again and goes
            Run(sway, 12f, 200, t => At(t < 2f || t > 9f ? 2.2f : 0f, 0f, t < 3.5f ? 0f : t < 7f ? Mathf.Min(1f, 1.5f * (t - 3.5f)) : Mathf.Max(0f, 1f - 3f * (t - 7f)), blow: t < 3.5f ? t - 2.8f : -1f), _ =>
            {
                Assert.AreEqual(y, sway.Shift.y, 0.012f);
                Assert.AreEqual(pitch, sway.Pitch, 2f);
                Assert.AreEqual(roll, sway.Roll, 0.3f);
                (y, pitch, roll) = (sway.Shift.y, sway.Pitch, sway.Roll);
            });
        }

        [Test]
        public void ItIsTheSameAtAnyFrameRate()
        {
            Func<float, MachineMotion> way = t => At(t < 2.5f ? Eased(2.2f, t) : 2.2f - Eased(2.2f, t - 2.5f), t < 1.5f ? Eased(60f, t) : 60f - Eased(60f, t - 1.5f));
            ArmchairSway slow = new(3f), fast = new(3f);
            Run(slow, 4f, 15, way);
            Run(fast, 4f, 200, way);
            Assert.AreEqual(fast.Shift.y, slow.Shift.y, 0.004f);
            Assert.AreEqual(fast.Pitch, slow.Pitch, 0.7f);
            Assert.AreEqual(fast.Roll, slow.Roll, 0.7f);
        }
    }
}
