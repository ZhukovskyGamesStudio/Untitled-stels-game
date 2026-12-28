using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How the salesman rocks, talks and shoves its tray (<see cref="VendorSway"/>).</summary>
    public class VendorSwayTests
    {
        const float Step = 1f / 60f, Windup = 0.25f;

        static void For(VendorSway sway, float seconds, MachineMotion m, System.Action each = null, float step = Step)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += step)
            {
                sway.Step(m, step);
                each?.Invoke();
            }
        }

        static MachineMotion Going(float speed, float turn = 0f, RobotState state = RobotState.Patrol) =>
            new() { Velocity = new Vector3(0f, 0f, speed), TurnRate = turn, State = state };

        /// <summary>It pesters someone from <paramref name="t"/> on for so long, seconds since the attack began.</summary>
        static void Pester(VendorSway sway, float t, float seconds, System.Action<float> each = null, float step = Step)
        {
            for (float end = t + seconds; t < end - 1e-4f;)
            {
                t += step;
                var m = Going(0f, 0f, RobotState.Chase);
                m.Attack = AttackKind.Pester;
                m.Pose = TelegraphRules.Pose(AttackKind.Pester, t, Windup);
                sway.Step(m, step);
                each?.Invoke(t);
            }
        }

        static void KeepsItsLimits(VendorSway s)
        {
            const float e = 1e-3f;
            Assert.LessOrEqual(new Vector2(s.Pitch, s.Roll).magnitude, VendorSway.MaxLean + e);
            Assert.LessOrEqual(Mathf.Abs(s.Yaw), VendorSway.MaxYaw + e);
            Assert.That(s.Nod, Is.InRange(-VendorSway.MaxNodUp - e, VendorSway.MaxNodDown + e));
            Assert.That(s.Flap, Is.InRange(0f, VendorSway.MaxFlap));
            Assert.That(s.Hand.x, Is.InRange(VendorSway.HandNear, VendorSway.HandFar));
            Assert.That(s.Hand.y, Is.InRange(VendorSway.LowestAt(s.Hand.x) - e, VendorSway.HandHigh));
            Assert.LessOrEqual(new Vector2(s.GlassShift.x, s.GlassShift.z).magnitude, VendorSway.MaxRattle);
            Assert.IsFalse(float.IsNaN(s.Upper + s.Lower + s.Tray + s.Shift.magnitude));
            Assert.AreEqual(0f, s.Upper + s.Lower + s.Tray + s.Pitch, 1e-3f, "the tray is level");
        }

        [Test]
        public void NothingGoesPastItsLimitHoweverItIsThrownAbout([Values(1f / 200f, Step, 1f / 15f)] float step, [Values(0f, 4f, 9.7f)] float seed)
        {
            var sway = new VendorSway(seed);
            for (int k = 0; k < 24; k++)
            {
                var m = Going(k % 3 == 0 ? 4.2f : k % 3 == 1 ? 0f : -1f, k % 2 == 0 ? 160f : -160f, k % 4 == 0 ? RobotState.Investigate : RobotState.Chase);
                m.Start = k % 5 == 0 ? 1f : 0f;
                m.Stomp = k % 7 == 0 ? 1f : 0f;
                m.Off = k % 11 == 10 ? 1f : 0f;
                For(sway, 0.7f, m, () => KeepsItsLimits(sway), step);
                Pester(sway, 0f, 0.8f, _ => KeepsItsLimits(sway), step);
            }
        }

        [Test]
        public void NothingJumpsAsWhatItDoesChanges()
        {
            var sway = new VendorSway(3f);
            var was = sway.Hand;
            float yaw = sway.Yaw, nod = sway.Nod, pitch = sway.Pitch, roll = sway.Roll;
            void Smooth()
            {
                Assert.Less((sway.Hand - was).magnitude, 0.06f, "the hand");
                Assert.Less(Mathf.Abs(sway.Yaw - yaw), 15f, "the horn turns");
                Assert.Less(Mathf.Abs(sway.Nod - nod), 6f, "the horn nods");
                Assert.Less(Mathf.Abs(sway.Pitch - pitch) + Mathf.Abs(sway.Roll - roll), 2.5f, "the cabinet");
                (was, yaw, nod, pitch, roll) = (sway.Hand, sway.Yaw, sway.Nod, sway.Pitch, sway.Roll);
            }
            For(sway, 6f, Going(0f, 0f, RobotState.Investigate), Smooth);
            var noticed = Going(0f, 0f, RobotState.Alerted);
            noticed.Start = 1f;
            For(sway, 0.3f, noticed, Smooth);
            For(sway, 1f, Going(4.2f, 60f, RobotState.Chase), Smooth);
            Pester(sway, 0f, Windup + 0.1f, _ => Smooth());
            For(sway, 2f, new MachineMotion { Off = 1f }, Smooth); // (in the middle of its shout)
            For(sway, 2f, Going(0f), Smooth);
        }

        [Test]
        public void ItTipsBackSettingOffAndSwingsPastAsItStops()
        {
            var sway = new VendorSway(0f);
            For(sway, 0.2f, Going(0f));
            float back = 0f, fore = 0f, again = 0f;
            for (float v = 0f; v < 4.2f; v += 6f * Step) { sway.Step(Going(v), Step); back = Mathf.Min(back, sway.Pitch); }
            For(sway, 5f, Going(4.2f));
            for (float v = 4.2f; v > 0f; v -= 8f * Step) { sway.Step(Going(v), Step); fore = Mathf.Max(fore, sway.Pitch); }
            For(sway, 1f, Going(0f), () => again = Mathf.Min(again, sway.Pitch));
            Assert.Less(back, -1.5f);
            Assert.Greater(fore, 2f);
            Assert.Less(again, -1f, "it rocks back");
            For(sway, 8f, Going(0f));
            Assert.Less(Mathf.Abs(sway.Pitch) + Mathf.Abs(sway.Roll), 0.1f, "and comes to stand upright");
        }

        [Test]
        public void ItLeansIntoATurn([Values(1f, -1f)] float side)
        {
            var sway = new VendorSway(0f);
            float sum = 0f;
            int n = 0;
            For(sway, 1f, Going(3f, side * 90f, RobotState.Chase));
            For(sway, 6f, Going(3f, side * 90f, RobotState.Chase), () => { sum += sway.Roll; n++; });
            Assert.Less(sum / n * side, -1f, "turning right it leans to its right (over 0: to its left)");
        }

        [Test]
        public void InAHurryItWobbles()
        {
            var sway = new VendorSway(5f);
            float slow = 0f, fast = 0f;
            For(sway, 4f, Going(1.6f), () => slow = Mathf.Max(slow, Mathf.Abs(sway.Roll)));
            For(sway, 6f, Going(4.2f, 0f, RobotState.Chase), () => fast = Mathf.Max(fast, Mathf.Abs(sway.Roll)));
            Assert.Less(slow, 1.2f);
            Assert.Greater(fast, 1.5f);
        }

        [Test]
        public void TheCastorsItLeansOnStayOnTheFloor()
        {
            var sway = new VendorSway(1f);
            For(sway, 3f, Going(4.2f, 70f, RobotState.Chase), () =>
            {
                float low = 1f;
                foreach (int x in new[] { -1, 1 })
                    foreach (int z in new[] { -1, 1 })
                        low = Mathf.Min(low, (sway.Shift + Quaternion.Euler(sway.Pitch, 0f, sway.Roll) * new Vector3(x * VendorSway.HalfTrack, 0f, z * VendorSway.HalfBase)).y);
                Assert.AreEqual(0f, low, 1e-4f);
            });
        }

        [Test]
        public void ItNoticesSomeoneWithItsHornAndTray()
        {
            var sway = new VendorSway(2f);
            For(sway, 12f, Going(0f, 0f, RobotState.Investigate));
            For(sway, 0.6f, Going(0f, 0f, RobotState.Alerted));
            Assert.Less(Mathf.Abs(sway.Yaw), 4f, "the horn is at them");
            Assert.Greater(sway.Hand.x, VendorSway.Wrist.x + 0.05f, "the tray is held ready");
        }

        [Test]
        public void ItDrawsTheTrayBackAndThenShovesItOut([Values(1f / 200f, Step, 1f / 30f)] float step)
        {
            var sway = new VendorSway(2f);
            For(sway, 3f, Going(0f, 0f, RobotState.Chase), null, step);
            float ready = sway.Hand.x, reared = 0f, bark = 0f;
            Pester(sway, 0f, Windup, _ => reared = Mathf.Min(reared, sway.Nod), step);
            Assert.Less(sway.Hand.x, ready - 0.02f, "drawn back");
            Assert.Less(reared, -4f, "the horn rears");
            float upright = sway.Pitch, last = sway.Nod, farthest = 0f, leans = -9f;
            Pester(sway, Windup, 0.85f, _ =>
            {
                farthest = Mathf.Max(farthest, sway.Hand.x);
                leans = Mathf.Max(leans, sway.Pitch);
                bark = Mathf.Max(bark, Mathf.Abs(sway.Nod - last) / step);
                last = sway.Nod;
            }, step);
            Assert.Greater(farthest, ready + 0.06f, "shoved at them");
            Assert.Greater(leans, upright + 2f, "it leans in");
            Assert.Greater(bark, 80f, "the horn barks");
            For(sway, 1.1f, Going(0f, 0f, RobotState.Chase), null, step);
            Assert.AreEqual(ready, sway.Hand.x, 0.02f, "ready for the next");
        }

        [Test]
        public void TheFlapClapsWhileItShouts()
        {
            var sway = new VendorSway(2f);
            For(sway, 2f, Going(0f, 0f, RobotState.Chase));
            float open = 0f;
            Pester(sway, 0f, 1.1f, _ => open = Mathf.Max(open, sway.Flap));
            Assert.Greater(open, 15f);
        }

        [Test]
        public void AtRestItIsNeverQuiteStillNorDoesItRepeatItself()
        {
            var sway = new VendorSway(6f);
            float left = 0f, right = 0f, nods = 0f, high = 0f;
            For(sway, 60f, Going(0f), () =>
            {
                left = Mathf.Min(left, sway.Yaw);
                right = Mathf.Max(right, sway.Yaw);
                nods = Mathf.Min(nods, sway.Nod);
                high = Mathf.Max(high, sway.Hand.y);
                Assert.Less(Mathf.Abs(sway.Pitch) + Mathf.Abs(sway.Roll), 0.05f, "the cabinet itself stands");
            });
            Assert.Greater(right - left, 25f, "the horn looks about");
            Assert.Less(nods, -1f, "and mutters");
            Assert.Greater(high, VendorSway.Wrist.y + 0.02f, "the tray is lifted now and then");
        }

        [Test]
        public void SwitchedOffItSinksStandsStillAndStartsAgain()
        {
            var sway = new VendorSway(2f);
            For(sway, 2f, Going(3f, 40f, RobotState.Chase));
            var off = new MachineMotion { Off = 1f };
            For(sway, 14f, off);
            Assert.IsTrue(sway.Settled);
            Assert.AreEqual(0f, sway.Power);
            Assert.Less(sway.Hand.y, VendorSway.Wrist.y - 0.08f, "the arm has sunk");
            Assert.Greater(sway.Nod, 4f, "the horn hangs");
            var (hand, yaw, nod, glass) = (sway.Hand, sway.Yaw, sway.Nod, sway.GlassShift);
            For(sway, 1f, off);
            Assert.AreEqual((hand, yaw, nod, glass), (sway.Hand, sway.Yaw, sway.Nod, sway.GlassShift));
            For(sway, 5f, Going(0f));
            Assert.IsFalse(sway.Settled);
            Assert.AreEqual(1f, sway.Power);
            Assert.Greater(sway.Hand.y, VendorSway.Wrist.y - 0.01f);
        }

        [Test]
        public void ItRocksTheSameAtAnyFrameRate([Values(1f / 200f, 1f / 15f)] float step)
        {
            float Deepest(float dt)
            {
                var sway = new VendorSway(1f);
                float most = 0f;
                For(sway, 0.4f, Going(0f), null, dt);
                for (float t = 0f; t < 2.5f; t += dt)
                {
                    sway.Step(Going(Mathf.Min(t * 6f, 3f)), dt);
                    most = Mathf.Min(most, sway.Pitch);
                }
                return most;
            }
            Assert.AreEqual(Deepest(Step), Deepest(step), 0.7f);
        }

        [Test]
        public void TheCastorsOfASideRollAsFarAsThatSideGoes()
        {
            var sway = new VendorSway(0f);
            float left = 0f, right = 0f, wasLeft = 0f, wasRight = 0f;
            const float speed = 1.6f, turn = 40f;
            For(sway, 2f, Going(speed, turn), () =>
            {
                left += Mathf.DeltaAngle(wasLeft, sway.RolledLeft);
                right += Mathf.DeltaAngle(wasRight, sway.RolledRight);
                (wasLeft, wasRight) = (sway.RolledLeft, sway.RolledRight);
            });
            float outer = turn * Mathf.Deg2Rad * VendorSway.HalfTrack;
            Assert.AreEqual((speed + outer) * 2f, left * Mathf.Deg2Rad * VendorSway.WheelRadius, 0.05f);
            Assert.AreEqual((speed - outer) * 2f, right * Mathf.Deg2Rad * VendorSway.WheelRadius, 0.05f);
        }
    }
}
