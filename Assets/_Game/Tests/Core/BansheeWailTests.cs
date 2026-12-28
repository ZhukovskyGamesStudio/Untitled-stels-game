using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How the banshee floats, listens and screams (<see cref="BansheeWail"/>).</summary>
    public class BansheeWailTests
    {
        const float Step = 1f / 60f, Windup = 0.6f, Hover = 0.3f;

        static void For(BansheeWail her, float seconds, MachineMotion m, System.Action each = null, float step = Step)
        {
            m.Hover = Hover;
            for (float t = 0f; t < seconds - 1e-4f; t += step)
            {
                her.Step(m, step);
                each?.Invoke();
            }
        }

        static MachineMotion Going(float speed, float turn = 0f, RobotState state = RobotState.Patrol) =>
            new() { Velocity = new Vector3(0f, 0f, speed), TurnRate = turn, State = state };

        static readonly MachineMotion s_Off = new() { Off = 1f };

        /// <summary>She screams at someone from <paramref name="t"/> on for so long, seconds since the attack began.</summary>
        static void Shriek(BansheeWail her, float t, float seconds, System.Action<float> each = null, float step = Step)
        {
            for (float end = t + seconds; t < end - 1e-4f;)
            {
                t += step;
                var m = Going(0f, 0f, RobotState.Chase);
                m.Attack = AttackKind.Shriek;
                m.Pose = TelegraphRules.Pose(AttackKind.Shriek, t, Windup);
                m.Hover = Hover;
                her.Step(m, step);
                each?.Invoke(t);
            }
        }

        static void KeepsHerLimits(BansheeWail her)
        {
            const float e = 0.01f;
            Assert.LessOrEqual(Mathf.Max(Mathf.Abs(her.Pitch), Mathf.Abs(her.Roll)), BansheeWail.MaxLean + e);
            Assert.That(her.HeadPitch, Is.InRange(-BansheeWail.HeadUp - e, BansheeWail.HeadDown + e));
            Assert.LessOrEqual(Mathf.Abs(her.HeadTilt), BansheeWail.HeadRoll + e);
            for (int k = 0; k < BansheeWail.Horns; k++)
            {
                Assert.LessOrEqual(Quaternion.Angle(Quaternion.identity, her.HornTurn(k)), 7f + BansheeWail.Shake + 0.1f, "horn " + k);
                Assert.LessOrEqual(her.HornShift(k).magnitude, BansheeWail.Thrust + 1e-4f, "horn " + k);
            }
            for (int n = 0; n < BansheeWail.Lengths; n++) Assert.LessOrEqual(her.Cloth(n).magnitude, 12.6f, "the skirt");
            Assert.LessOrEqual(Mathf.Max(Mathf.Abs(her.Hair.x), Mathf.Abs(her.Hung.x)), BansheeWail.HangSide + e);
            Assert.That(her.Hair.y, Is.InRange(-BansheeWail.HairFar - e, e));
            Assert.That(her.Hung.y, Is.InRange(-BansheeWail.HungNear - e, BansheeWail.HungFar + e));
            for (int i = 0; i < 2; i++)
            {
                var arm = her.Arm(i);
                Assert.That(arm.x, Is.InRange(BansheeWail.Blown.x - e, BansheeWail.Stray.x + e), "forward");
                Assert.That(arm.y, Is.InRange(-1f - e, BansheeWail.Ready.y + e), "spread");
                Assert.That(arm.z, Is.InRange(-2f - e, BansheeWail.Ready.z + e), "elbow");
                Assert.LessOrEqual(Mathf.Abs(arm.w), BansheeWail.Stray.w + e, "forearm");
                Assert.LessOrEqual(Mathf.Abs(her.Wrist(i)), BansheeWail.MaxWrist + e);
                Assert.That(her.Curl(i), Is.InRange(-BansheeWail.Open - e, BansheeWail.Closed + e));
            }
            Assert.That(her.Fallen, Is.InRange(0f, Hover));
            Assert.GreaterOrEqual(her.Shift.y, -Hover - 1e-5f, "not through the floor");
            Assert.IsFalse(float.IsNaN(her.Shift.sqrMagnitude));
        }

        [Test]
        public void NothingGoesPastItsLimitHoweverSheIsThrownAbout([Values(1f / 200f, Step, 1f / 15f)] float step, [Values(0f, 4f, 9.7f)] float seed)
        {
            var her = new BansheeWail(seed);
            for (int k = 0; k < 24; k++)
            {
                var m = Going(k % 3 == 0 ? 3.8f : k % 3 == 1 ? 0f : -1f, k % 2 == 0 ? 160f : -160f, k % 4 == 0 ? RobotState.Investigate : RobotState.Chase);
                m.Start = k % 5 == 0 ? 1f : 0f;
                m.Stomp = k % 7 == 0 ? 1f : 0f;
                m.Off = k % 11 == 10 ? 1f : 0f;
                For(her, 0.7f, m, () => KeepsHerLimits(her), step);
                Shriek(her, 0f, 1.3f, _ => KeepsHerLimits(her), step);
            }
        }

        [Test]
        public void NothingJumpsAsWhatSheDoesChanges()
        {
            var her = new BansheeWail(3f);
            var (shift, head, lean) = (her.Shift, her.HeadPitch, her.Pitch);
            var arm = her.Arm(0);
            var cloth = her.Cloth(3);
            void Smooth()
            {
                Assert.Less((her.Shift - shift).magnitude, 0.03f, "the whole of her");
                Assert.Less(Mathf.Abs(her.HeadPitch - head), 6.5f, "the head");
                Assert.Less(Mathf.Abs(her.Pitch - lean), 1f, "her lean");
                Assert.Less((her.Arm(0) - arm).magnitude, 16f, "the arm");
                Assert.Less((her.Cloth(3) - cloth).magnitude, 3f, "the skirt");
                (shift, head, lean, arm, cloth) = (her.Shift, her.HeadPitch, her.Pitch, her.Arm(0), her.Cloth(3));
            }
            For(her, 6f, Going(0f, 0f, RobotState.Investigate), Smooth);
            var noticed = Going(0f, 0f, RobotState.Alerted);
            noticed.Start = 1f;
            For(her, 0.3f, noticed, Smooth);
            For(her, 1f, Going(3.8f, 60f, RobotState.Chase), Smooth);
            Shriek(her, 0f, Windup + 0.1f, _ => Smooth());
            For(her, 3f, s_Off, Smooth); // (in the middle of her scream)
            For(her, 3f, Going(0f), Smooth);
        }

        [Test]
        public void SheTipsIntoHerWayAndTheSkirtTrailsThenSwingsPast()
        {
            var her = new BansheeWail(0f);
            For(her, 2f, Going(0f));
            float still = her.Shift.y;
            For(her, 4f, Going(3.8f, 0f, RobotState.Chase));
            Assert.Greater(her.Pitch, 2f, "into her way");
            Assert.Less(her.Cloth(3).y, -2.5f, "the back of the skirt trails");
            Assert.Less(her.Arm(0).x, -6f, "so do the arms");
            Assert.Less(her.Shift.y, still - 0.04f, "she dips");
            float ahead = 0f, arm = -20f;
            For(her, 2f, Going(0f), () => { ahead = Mathf.Max(ahead, her.Cloth(1).y); arm = Mathf.Max(arm, her.Arm(0).x); });
            Assert.Greater(ahead, 2.5f, "the front swings past");
            Assert.Greater(arm, 3f, "and the arms");
        }

        [Test]
        public void GoingShePassesUnderADoor([Values(0f, 3f, 8f)] float seed)
        {
            // (Stealth.Level.LevelMetrics.DoorHeight over the floor; the top horn's rim is at 2.05 over her hem, 0.08 before her middle)
            var her = new BansheeWail(seed);
            For(her, 2f, Going(1.4f));
            float top = 0f;
            For(her, 20f, Going(1.4f), () => top = Mathf.Max(top, (her.Shift + Quaternion.Euler(her.Pitch, 0f, her.Roll) * new Vector3(0f, 2.05f, 0.08f)).y));
            Assert.Less(Hover + top, Stealth.Level.LevelMetrics.DoorHeight);
        }

        [Test]
        public void TheHornsListenOneByOneAndSnapToTheFrontAtOnce()
        {
            var her = new BansheeWail(2f);
            int moved = 0, still = 0;
            var seen = new bool[BansheeWail.Horns];
            For(her, 40f, Going(0f), () =>
            {
                int now = 0;
                for (int k = 0; k < BansheeWail.Horns; k++)
                    if (Quaternion.Angle(Quaternion.identity, her.HornTurn(k)) > 2f) { now++; seen[k] = true; }
                if (now == 0) still++;
                moved = Mathf.Max(moved, now);
            });
            Assert.That(seen, Has.All.True, "every one of them");
            Assert.Greater(still, 10, "at times none");
            Assert.Less(moved, 6, "never all");
            For(her, 0.5f, Going(0f, 0f, RobotState.Alerted));
            for (int k = 3; k < BansheeWail.Horns; k++)
                Assert.AreEqual(7f, Quaternion.Angle(Quaternion.identity, her.HornTurn(k)), 0.4f, "horn " + k);
        }

        [Test]
        public void SheRisesBackThenIsThrownForwardAndDiesDownSlowly([Values(1f / 200f, Step, 1f / 30f)] float step)
        {
            var her = new BansheeWail(2f);
            For(her, 4f, Going(0f, 0f, RobotState.Chase), null, step);
            float floats = her.Shift.y;
            Shriek(her, 0f, Windup, null, step);
            Assert.Less(her.HeadPitch, -8f, "the head is back");
            Assert.Greater(her.Shift.y, floats + 0.03f, "she has risen");
            Assert.Greater(her.Arm(0).y, 38f, "the arms are spread");
            Assert.Greater(her.Arm(1).z, 80f, "and lifted");
            Assert.Greater(Vector3.Dot(her.HornShift(0), Vector3.up), 0f, "the horns are drawn in"); // (the first looks down: it goes up)
            float bowed = 0f, shakes = 0f, blown = 0f;
            var last = her.HornTurn(4);
            Shriek(her, Windup, 0.3f, _ =>
            {
                bowed = Mathf.Max(bowed, her.HeadPitch);
                blown = Mathf.Min(blown, her.Cloth(3).y);
                shakes = Mathf.Max(shakes, Quaternion.Angle(last, her.HornTurn(4)) / step);
                last = her.HornTurn(4);
            }, step);
            Assert.Greater(bowed, 7f, "thrown forward");
            Assert.Greater(shakes, 30f, "the horns shake");
            Assert.Less(blown, -5f, "the skirt is blown back");
            Assert.Less(her.Arm(0).x, -20f, "and the arms");
            For(her, 0.3f, Going(0f, 0f, RobotState.Chase), null, step);
            Assert.That(her.Wail, Is.InRange(0.2f, 0.95f), "it dies down");
            For(her, 1.5f, Going(0f, 0f, RobotState.Chase), null, step);
            Assert.AreEqual(0f, her.Wail);
        }

        [Test]
        public void SwitchedOffSheComesDownStandsStillAndGoesUpAgain()
        {
            var her = new BansheeWail(2f);
            For(her, 2f, Going(3f, 40f, RobotState.Chase));
            For(her, 3f, s_Off, () => KeepsHerLimits(her));
            Assert.AreEqual(Hover, her.Fallen, 1e-4f, "down");
            For(her, 17f, s_Off);
            Assert.IsTrue(her.Settled);
            Assert.AreEqual(-Hover, her.Shift.y, 1e-3f);
            Assert.Greater(her.HeadPitch, BansheeWail.HeadDown - 1.5f, "the head has dropped");
            var (shift, arm, hair, cloth) = (her.Shift, her.Arm(0), her.Hair, her.Cloth(1));
            For(her, 1f, s_Off);
            Assert.AreEqual((shift, arm, hair, cloth), (her.Shift, her.Arm(0), her.Hair, her.Cloth(1)));
            For(her, 6f, Going(0f));
            Assert.IsFalse(her.Settled);
            Assert.AreEqual(0f, her.Fallen);
            Assert.Greater(her.Shift.y, -0.05f, "afloat");
        }

        [Test]
        public void AtRestSheIsNeverStillButHardlyMoves()
        {
            var her = new BansheeWail(6f);
            float low = 1f, high = -1f, open = 0f, closed = 0f;
            For(her, 40f, Going(0f), () =>
            {
                (low, high) = (Mathf.Min(low, her.Shift.y), Mathf.Max(high, her.Shift.y));
                (open, closed) = (Mathf.Min(open, her.Curl(0)), Mathf.Max(closed, her.Curl(0)));
                Assert.Less(Mathf.Abs(her.Pitch) + Mathf.Abs(her.Roll), 2.5f);
            });
            Assert.That(high - low, Is.InRange(0.012f, 0.04f), "she bobs");
            Assert.Greater(closed - open, 8f, "the fingers are never still");
        }

        [Test]
        public void SheSwingsTheSameAtAnyFrameRate([Values(1f / 200f, 1f / 15f)] float step)
        {
            float Farthest(float dt)
            {
                var her = new BansheeWail(1f);
                For(her, 3f, Going(3.8f), null, dt);
                float most = 0f;
                For(her, 2f, Going(0f), () => most = Mathf.Max(most, her.Arm(0).x), dt);
                return most;
            }
            Assert.AreEqual(Farthest(Step), Farthest(step), 2.5f);
        }
    }
}
