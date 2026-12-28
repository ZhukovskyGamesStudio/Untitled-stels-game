using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How the repairman looks about, twitches, works and falls quiet (<see cref="ToolboxLife"/>); how it walks — <see cref="RepairmanGaitTests"/>.</summary>
    public class ToolboxLifeTests
    {
        const float Step = 1f / 60f;

        static MachineMotion Going(float speed, RobotState state = RobotState.Patrol) => new() { Velocity = new Vector3(0f, 0f, speed), State = state };

        static void For(ToolboxLife life, float seconds, MachineMotion m, System.Action each = null, float step = Step)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += step)
            {
                life.Step(m, step);
                each?.Invoke();
            }
        }

        /// <summary>It notices someone: the start falls off as RobotAnimator lets it.</summary>
        static void Startle(ToolboxLife life, float seconds, System.Action each = null, float step = Step)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += step)
            {
                var m = Going(0f, RobotState.Alerted);
                m.Start = Mathf.Max(0f, 1f - 2.2f * t);
                life.Step(m, step);
                each?.Invoke();
            }
        }

        static bool Same(ToolboxLife.Look a, ToolboxLife.Look b) =>
            Mathf.Abs(a.Turn - b.Turn) < 0.5f && Mathf.Abs(a.Out - b.Out) < 1e-3f && Mathf.Abs(a.Up - b.Up) < 1e-3f && Mathf.Abs(a.Left - b.Left) < 0.5f && Mathf.Abs(a.Down - b.Down) < 0.5f;

        static void KeepsItsLimits(ToolboxLife s)
        {
            const float e = 1e-3f;
            Assert.That(s.Lid, Is.InRange(0f, ToolboxLife.LidShut));
            Assert.LessOrEqual(Mathf.Abs(s.Pitch), ToolboxLife.MaxLean + e);
            Assert.That(s.Lamp.Turn, Is.InRange(ToolboxLife.Right.Turn - e, ToolboxLife.Back.Turn + e));
            Assert.That(s.Lamp.Out, Is.InRange(ToolboxLife.Right.Out - e, ToolboxLife.Drooped.Out + e));
            Assert.That(s.Lamp.Up, Is.InRange(ToolboxLife.Drooped.Up - e, ToolboxLife.High.Up + e));
            Assert.That(s.Arm.x, Is.InRange(ToolboxLife.ArmStart.x - e, 0.46f));
            Assert.That(s.Arm.y, Is.InRange(ToolboxLife.ArmWork.y - e, ToolboxLife.ArmStart.y + e));
            Assert.IsFalse(float.IsNaN(s.LampLower + s.LampUpper + s.ArmUpper + s.ArmLower + s.Driver + s.Shift.magnitude + s.Bit));
            // the lid only comes down where the model was tried: the lamp high over it, or falling with it
            if (s.Lid > ToolboxLife.LidFlap + e && s.Power > 0.99f && s.Climb <= 0f)
                Assert.IsTrue(s.Lamp.Turn < 1f && s.Lamp.Up > ToolboxLife.Rest.Up - 0.72f, "the lamp is out of the lid's way");
        }

        [Test]
        public void NothingGoesPastItsLimitHoweverItIsThrownAbout([Values(1f / 200f, Step, 1f / 15f)] float step, [Values(0f, 4f, 9.7f)] float seed)
        {
            var life = new ToolboxLife(seed);
            for (int k = 0; k < 40; k++)
            {
                var m = Going(k % 3 == 0 ? 2f : 0f, k % 4 == 0 ? RobotState.Investigate : k % 4 == 1 ? RobotState.Patrol : RobotState.Alerted);
                m.Start = k % 5 == 0 ? 1f : 0f;
                m.Stomp = k % 7 == 0 ? 1f : 0f;
                m.Off = k % 9 == 8 ? 1f : 0f;
                life.Climb = k % 6 == 5 ? 1f : 0f;
                For(life, 0.9f, m, () => KeepsItsLimits(life), step);
                life.Landed(k % 4);
            }
        }

        [Test]
        public void NothingJumpsAsWhatItDoesChanges()
        {
            var life = new ToolboxLife(3f);
            var (lamp, arm, lid, shift) = (life.Lamp, life.Arm, life.Lid, life.Shift);
            void Smooth()
            {
                Assert.Less(Mathf.Abs(life.Lamp.Turn - lamp.Turn), 14f, "the lamp turns");
                Assert.Less(new Vector2(life.Lamp.Out - lamp.Out, life.Lamp.Up - lamp.Up).magnitude, 0.09f, "the lamp's head");
                Assert.Less(((Vector2)(life.Arm - arm)).magnitude, 0.12f, "the arm");
                Assert.Less(Mathf.Abs(life.Lid - lid), 30f, "the lid");
                Assert.Less((life.Shift - shift).magnitude, 0.02f, "the body");
                (lamp, arm, lid, shift) = (life.Lamp, life.Arm, life.Lid, life.Shift);
            }
            For(life, 6f, Going(0f, RobotState.Investigate), Smooth);
            Startle(life, 0.25f, Smooth);
            For(life, 1f, new MachineMotion { Off = 1f }, Smooth); // (in the middle of its fright)
            For(life, 2f, Going(2f), Smooth);
            life.Climb = 1f;
            For(life, 1.6f, Going(0f), Smooth);
            For(life, 3f, new MachineMotion { Off = 1f }, Smooth); // (at its work)
            life.Climb = 0f;
            For(life, 3f, Going(0f), Smooth);
        }

        [Test]
        public void ItsLampLooksAboutInQuickMovesWithHoldsBetween([Values(1f, 6f)] float seed)
        {
            var life = new ToolboxLife(seed);
            int still = 0, all = 0;
            float fastest = 0f, left = 0f, right = 0f, low = 1f;
            var was = life.Lamp;
            var holds = new List<float>();
            float hold = 0f;
            For(life, 60f, Going(0f), () =>
            {
                float turned = Mathf.Abs(life.Lamp.Turn - was.Turn) + Mathf.Abs(life.Lamp.Left - was.Left);
                all++;
                if (turned < 1e-4f && Mathf.Abs(life.Lamp.Down - was.Down) < 1e-4f) { still++; hold += Step; }
                else { if (hold > 0.1f) holds.Add(hold); hold = 0f; }
                fastest = Mathf.Max(fastest, turned / Step);
                (left, right, low) = (Mathf.Max(left, life.Lamp.Left), Mathf.Min(right, life.Lamp.Left), Mathf.Min(low, life.Lamp.Up));
                was = life.Lamp;
            });
            Assert.Greater(still / (float)all, 0.5f, "it holds still most of the time");
            Assert.Greater(fastest, 250f, "and moves quickly");
            Assert.Greater(left, 55f, "it looks to one side");
            Assert.Less(right, -55f, "to the other");
            Assert.Less(low, 0.2f, "and down to the floor");
            Assert.Greater(holds.Count, 10);
            holds.Sort();
            Assert.Greater(holds[^1] - holds[0], 0.6f, "it never keeps a beat");
        }

        [Test]
        public void ItNoticesSomeoneWithAStartTheLampUpAndAClapOfTheLid([Values(1f / 200f, Step, 1f / 30f)] float step, [Values(0f, 2f, 7f)] float seed)
        {
            var life = new ToolboxLife(seed);
            For(life, 5f, Going(0f), null, step);
            float back = 0f, rears = 0f, highest = 0f, shut = 0f;
            float raised = -1f, t = 0f;
            Startle(life, 0.9f, () =>
            {
                t += step;
                back = Mathf.Min(back, life.Shift.z);
                rears = Mathf.Min(rears, life.Pitch);
                highest = Mathf.Max(highest, life.Lamp.Up);
                shut = Mathf.Max(shut, life.Lid);
                if (raised < 0f && Same(life.Lamp, ToolboxLife.High)) raised = t;
            }, step);
            Assert.Less(back, -0.012f, "it jerks back");
            Assert.Less(rears, -1.5f);
            Assert.That(raised, Is.InRange(0f, 0.25f), "the lamp whips up");
            Assert.AreEqual(ToolboxLife.High.Up, highest, 1e-3f);
            Assert.Greater(shut, ToolboxLife.LidShut - 3f, "the lid claps shut");
            Startle(life, 0.5f, null, step);
            Assert.LessOrEqual(life.Lid, ToolboxLife.LidFlap, "and opens again");
        }

        [Test]
        public void UpAWallItBendsToItsWorkStretchesTheArmAndDrills()
        {
            var life = new ToolboxLife(2f);
            For(life, 4f, Going(0f));
            for (float c = 0f; c < 1f; c += 0.9f * Step) { life.Climb = c; life.Step(Going(0f), Step); }
            life.Climb = 1f;
            For(life, 1f, Going(0f));
            Assert.Less(Vector2.Distance(ToolboxLife.ArmWork, life.Arm), 0.02f, "the arm is out");
            Assert.IsTrue(Same(life.Lamp, ToolboxLife.Low), "the lamp is at it");
            float turned = 0f, bit = life.Bit;
            For(life, 2f, Going(0f), () => { turned += Mathf.Repeat(life.Bit - bit, 360f); bit = life.Bit; });
            Assert.Greater(turned, 1500f, "it drills");
            life.Climb = 0f;
            For(life, 1.5f, Going(0f));
            Assert.Greater(life.Arm.y, 0.25f, "the arm is back in");
        }

        [Test]
        public void TheBitWhirrsNowAndThenAndRestsBetween()
        {
            var life = new ToolboxLife(5f);
            int whirrs = 0, still = 0, all = 0;
            bool span = false;
            float bit = life.Bit;
            For(life, 60f, Going(0f), () =>
            {
                bool spins = life.Bit != bit;
                if (spins && !span) whirrs++;
                if (!spins) still++;
                all++;
                (span, bit) = (spins, life.Bit);
            });
            Assert.That(whirrs, Is.InRange(3, 25));
            Assert.Greater(still / (float)all, 0.75f);
        }

        [Test]
        public void TheLidFlapsWithTheStepsAndRestsWithoutThem()
        {
            var life = new ToolboxLife(1f);
            For(life, 3f, Going(0f), () => Assert.AreEqual(0f, life.Lid, 1e-3f));
            float open = 0f, down = 0f;
            int n = 0;
            For(life, 2f, Going(1.6f), () =>
            {
                if (++n % 8 == 0) for (int i = 0; i < 4; i++) if (ToolboxLife.Group(i) == n / 8 % 2) life.Landed(i);
                open = Mathf.Max(open, life.Lid);
                down = Mathf.Min(down, life.Shift.y);
            });
            Assert.Greater(open, 3f, "it flaps");
            Assert.LessOrEqual(open, ToolboxLife.LidFlap);
            Assert.Less(down, -0.0008f, "the box jogs");
        }

        [Test]
        public void SwitchedOffItFoldsUpStandsStillAndStartsAgain([Values(1f / 200f, Step, 1f / 15f)] float step, [Values(0f, 3f)] float seed)
        {
            var life = new ToolboxLife(seed);
            For(life, 4.3f, Going(1.6f), null, step);
            Splayed(life);
            For(life, 8f, new MachineMotion { Off = 1f }, () => KeepsItsLimits(life), step);
            Assert.IsTrue(life.Settled);
            Assert.AreEqual(0f, life.Power);
            Assert.IsTrue(Same(life.Lamp, ToolboxLife.Drooped), "the lamp has drooped");
            Assert.AreEqual(ToolboxLife.LidShut, life.Lid, 0.5f, "the lid is shut");
            Assert.AreEqual(-ToolboxLife.MaxSink, life.Shift.y, 0.004f, "the legs have given");
            Assert.AreEqual(ToolboxLife.Spread, life.Splay);
            var (lamp, arm, lid, shift, bit) = (life.Lamp, life.Arm, life.Lid, life.Shift, life.Bit);
            For(life, 1f, new MachineMotion { Off = 1f }, null, step);
            Assert.AreEqual((lamp, arm, lid, shift, bit), (life.Lamp, life.Arm, life.Lid, life.Shift, life.Bit));
            for (int i = 0; i < 4; i++) life.Stands(i, ToolboxLife.Foot(i));
            For(life, 5f, Going(0f), null, step);
            Assert.IsFalse(life.Settled);
            Assert.AreEqual(0f, life.Splay);
            Assert.AreEqual(0f, life.Shift.y, 0.004f, "it stands up");
            Assert.LessOrEqual(life.Lid, ToolboxLife.LidFlap);
            Assert.Greater(life.Lamp.Up, 0f);
        }

        static void Splayed(ToolboxLife life)
        {
            for (int i = 0; i < 4; i++)
            {
                var f = ToolboxLife.Foot(i);
                life.Stands(i, f + new Vector3(f.x, 0f, f.z).normalized * ToolboxLife.Spread);
            }
        }

        [Test]
        public void ItsLinksReachWhereTheirPoseIs()
        {
            var life = new ToolboxLife(4f);
            var way = ToolboxLife.LampHead - ToolboxLife.LampFoot;
            way.y = 0f;
            var axle = Vector3.Cross(Vector3.up, way);
            void Reaches()
            {
                var lower = Quaternion.AngleAxis(life.LampLower, axle);
                var upper = Quaternion.AngleAxis(life.LampLower + life.LampUpper, axle);
                var head = lower * (ToolboxLife.LampElbow - ToolboxLife.LampFoot) + upper * (ToolboxLife.LampHead - ToolboxLife.LampElbow);
                Assert.AreEqual(life.Lamp.Up, head.y, 0.002f);
                Assert.AreEqual(life.Lamp.Out, Vector3.Dot(head, way.normalized), 0.002f);
                var first = Quaternion.Euler(life.ArmUpper, 0f, 0f);
                var second = Quaternion.Euler(life.ArmUpper + life.ArmLower, 0f, 0f);
                var wrist = first * (ToolboxLife.Elbow - ToolboxLife.Shoulder) + second * (ToolboxLife.Wrist - ToolboxLife.Elbow);
                Assert.AreEqual(life.Arm.x, wrist.z, 0.002f);
                Assert.AreEqual(life.Arm.y, wrist.y, 0.002f);
                Assert.AreEqual(life.Arm.z - ToolboxLife.ArmRest.z, life.ArmUpper + life.ArmLower + life.Driver, 0.01f, "the drill points where it is to");
            }
            Reaches();
            For(life, 12f, Going(0f), Reaches);
            life.Climb = 1f;
            For(life, 3f, Going(0f), Reaches);
            life.Climb = 0f;
            For(life, 4f, new MachineMotion { Off = 1f }, Reaches);
        }
    }
}
