using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How the exterminator, a gas stove, lives by its pressure (<see cref="StovePressure"/>).</summary>
    public class StovePressureTests
    {
        const float Frame = 1f / 60f, Windup = 0.5f;

        static void For(StovePressure stove, float seconds, MachineMotion m, System.Action each = null, float step = Frame)
        {
            for (int i = 0, n = Mathf.RoundToInt(seconds / step); i < n; i++)
            {
                stove.Step(m, step);
                each?.Invoke();
            }
        }

        /// <summary>It gasses somebody: the whole show, <paramref name="each"/> with the seconds since it began.</summary>
        static void Gas(StovePressure stove, float seconds, System.Action<float> each = null, float step = Frame)
        {
            for (float t = step; t < seconds; t += step)
            {
                stove.Step(new MachineMotion { State = RobotState.Chase, Attack = AttackKind.Gas, Pose = TelegraphRules.Pose(AttackKind.Gas, t, Windup) }, step);
                each?.Invoke(t);
            }
        }

        static float[] Places(StovePressure s) => new[]
        {
            s.Mask.x, s.Mask.y, s.Door, s.Pitch, s.Lean, s.Hoses[0].x, s.Hoses[0].y, s.Hoses[1].x, s.Hoses[1].y, s.NeedleTurn(0), s.NeedleTurn(1),
            s.Hops[0] * 1000f, s.Hops[1] * 1000f, s.Hops[2] * 1000f, s.Hops[3] * 1000f, s.Shift.y * 1000f, s.Shift.z * 1000f,
        };

        [Test]
        public void NothingGoesFartherThanTheModelHasRoomFor([Values(1f / 200f, 1f / 60f, 1f / 15f)] float step)
        {
            var stove = new StovePressure(3f);
            var rng = new System.Random(7);
            float Roll(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            for (int k = 0; k < 40; k++)
            {
                var m = new MachineMotion
                {
                    Velocity = new Vector3(0f, 0f, Roll(-1.5f, 2.4f)), TurnRate = Roll(-160f, 160f), State = (RobotState)rng.Next(5), Off = k % 9 == 8 ? 1f : 0f, Start = k % 5 == 0 ? 1f : 0f, Stomp = k % 4 == 0 ? 1f : 0f,
                };
                bool gases = k % 3 == 0;
                for (float t = 0f; t < 1.3f; t += step)
                {
                    m.Pose = gases ? TelegraphRules.Pose(AttackKind.Gas, t, Windup) : default;
                    stove.Step(m, step);
                    Assert.IsTrue(Places(stove).All(float.IsFinite));
                    Assert.That(stove.Mask.x, Is.InRange(-StovePressure.MaxTip, StovePressure.MaxNod));
                    Assert.LessOrEqual(Mathf.Abs(stove.Mask.y), StovePressure.MaxTurn);
                    Assert.That(stove.Door, Is.InRange(0f, StovePressure.MaxDoor));
                    foreach (var hop in stove.Hops) Assert.That(hop, Is.InRange(0f, StovePressure.MaxHop));
                    foreach (var needle in stove.Needles) Assert.That(needle, Is.InRange(0f, 1f));
                    foreach (var hose in stove.Hoses)
                    {
                        Assert.LessOrEqual(Mathf.Abs(hose.x), StovePressure.MaxReach);
                        Assert.LessOrEqual(Mathf.Abs(hose.y), StovePressure.MaxSway);
                    }
                    Assert.LessOrEqual(Mathf.Max(Mathf.Abs(stove.Pitch), Mathf.Abs(stove.Lean)), StovePressure.MaxRock);
                    Assert.LessOrEqual(Mathf.Abs(stove.Shift.z), StovePressure.MaxSlide);
                }
            }
        }

        [Test]
        public void HoweverItRocksItStandsOnTheRimOfAWheel()
        {
            var stove = new StovePressure(1f);
            float rocked = 0f;
            Gas(stove, 2f, _ =>
            {
                var lean = Quaternion.Euler(stove.Pitch, 0f, stove.Lean);
                float lowest = StovePressure.Wheels.Min(w => (lean * new Vector3(w.x, 0f, w.z) + stove.Shift).y);
                Assert.AreEqual(0f, lowest, 1e-4f, "neither in the floor nor over it");
                rocked = Mathf.Min(rocked, stove.Pitch);
            });
            Assert.Less(rocked, -2f, "the blow throws its nose up");
        }

        [Test]
        public void EveryWheelRollsAsFarAsItsOwnRimGoes()
        {
            var stove = new StovePressure(0f);
            var rolled = new float[4];
            var was = new float[4];
            const float speed = 0.8f, turn = 40f, seconds = 2f;
            For(stove, seconds, new MachineMotion { Velocity = Vector3.forward * speed, TurnRate = turn }, () =>
            {
                for (int i = 0; i < 4; i++)
                {
                    rolled[i] += Mathf.DeltaAngle(was[i], stove.Rolled[i]);
                    was[i] = stove.Rolled[i];
                }
            });
            for (int i = 0; i < 4; i++)
            {
                var w = StovePressure.Wheels[i];
                Assert.AreEqual(seconds * (speed - turn * Mathf.Deg2Rad * w.x), rolled[i] * Mathf.Deg2Rad * w.y, 0.02f, $"wheel {i}: turning right the left ones go farther");
            }
        }

        [Test]
        public void ThePressureClimbsIntoTheRedAndBlowsTheDoorOpen([Values(1f / 200f, 1f / 60f, 1f / 15f)] float step)
        {
            var stove = new StovePressure(5f);
            For(stove, 4f, new MachineMotion { State = RobotState.Chase }, null, step);
            foreach (var needle in stove.Needles) Assert.Less(needle, StovePressure.Red, "not in the red before");
            float reared = 0f, chin = 0f, opened = 0f, back = 0f, lashed = -20f, fell = 1f;
            Gas(stove, 1.2f, t =>
            {
                if (t < Windup)
                {
                    Assert.Less(stove.Door, 4f, "shut until the blow");
                    if (t < Windup - step * 1.5f) return;
                    (reared, chin) = (stove.Hoses[0].x, stove.Mask.x);
                    foreach (var needle in stove.Needles) Assert.Greater(needle, StovePressure.Red, "in the red as the windup ends");
                    return;
                }
                if (t < Windup + 0.25f) opened = Mathf.Max(opened, stove.Door);
                back = Mathf.Min(back, stove.Shift.z);
                lashed = Mathf.Max(lashed, stove.Hoses[0].x);
                fell = Mathf.Min(fell, stove.Needles[0]);
            }, step);
            Assert.Less(reared, -3f, "the hoses rear up");
            Assert.Less(chin, -7f, "its chin goes up");
            Assert.Greater(opened, StovePressure.MaxDoor * 0.85f, "the door drops to its stop at once");
            Assert.Less(back, -0.03f, "thrown back");
            Assert.Greater(lashed, 4f, "the hoses lash forward");
            Assert.Less(fell, 0.3f, "empty after it");
            For(stove, 1.5f, new MachineMotion { State = RobotState.Chase }, null, step);
            Assert.Less(stove.Door, 2f, "and slams shut");
        }

        [Test]
        public void TheCapsDanceBeforeTheBlowAndOnlyTickAtRest()
        {
            int Hops(System.Action<StovePressure, System.Action> run)
            {
                var stove = new StovePressure(2f);
                For(stove, 5f, default);
                var up = new bool[4];
                int count = 0;
                run(stove, () =>
                {
                    for (int i = 0; i < 4; i++)
                    {
                        bool now = stove.Hops[i] > 0.001f;
                        if (now && !up[i]) count++;
                        up[i] = now;
                    }
                });
                return count;
            }
            int atRest = Hops((s, each) => For(s, 10f, default, each)), before = Hops((s, each) => Gas(s, Windup, _ => each()));
            Assert.That(atRest, Is.InRange(3, 60), "now and then");
            Assert.Greater(before / Windup, 2f * atRest / 10f, "a frenzy");
        }

        [Test]
        public void ADroppedAttackBlowsNothing()
        {
            var stove = new StovePressure(4f);
            Gas(stove, 0.4f);
            For(stove, 1f, new MachineMotion { Off = 1f }, () => Assert.Less(stove.Door, 4f));
        }

        [Test]
        public void SwitchedOffItRunsDownToStillnessAndStartsAgain()
        {
            var stove = new StovePressure(6f);
            Gas(stove, 0.7f); // (with its door open)
            For(stove, 12f, new MachineMotion { Off = 1f });
            Assert.IsTrue(stove.Still);
            Assert.AreEqual(0f, stove.Door);
            Assert.Greater(stove.Mask.x, 6f, "its chin on its chest");
            foreach (var needle in stove.Needles) Assert.Less(needle, 0.05f, "no pressure");
            var was = Places(stove);
            For(stove, 1f, new MachineMotion { Off = 1f });
            CollectionAssert.AreEqual(was, Places(stove));
            float looked = 0f;
            For(stove, 8f, default, () => looked = Mathf.Max(looked, Mathf.Abs(stove.Mask.y)));
            Assert.IsFalse(stove.Still);
            Assert.Greater(stove.Pressure, 0.2f);
            Assert.Greater(looked, 6f, "it looks about again");
        }

        [Test]
        public void NothingJumps()
        {
            var stove = new StovePressure(8f);
            For(stove, 1f, default);
            var was = Places(stove);
            // (degrees and millimetres a two-hundredth of a second: a mask's 60, a flung door's 6)
            void Smooth(string when)
            {
                var now = Places(stove);
                for (int i = 0; i < now.Length; i++) Assert.Less(Mathf.Abs(now[i] - was[i]), i is 9 or 10 ? 12f : 7f, $"{when}: place {i}");
                was = now;
            }
            const float step = 1f / 200f;
            foreach (var state in new[] { RobotState.Patrol, RobotState.Alerted, RobotState.Chase, RobotState.Investigate })
                For(stove, 1.5f, new MachineMotion { State = state, Start = state == RobotState.Alerted ? 1f : 0f }, () => Smooth(state.ToString()), step);
            Gas(stove, 1.2f, t => Smooth($"gas {t:0.00}"), step);
            For(stove, 3f, new MachineMotion { Off = 1f }, () => Smooth("off"), step);
            For(stove, 3f, default, () => Smooth("on"), step);
        }
    }
}
