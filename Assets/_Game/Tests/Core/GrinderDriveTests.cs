using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How the driller turns, rolls and shakes (<see cref="GrinderDrive"/>).</summary>
    public class GrinderDriveTests
    {
        const float Frame = 1f / 60f, Windup = 0.7f;

        static MachineMotion Going(RobotState state = RobotState.Patrol, float speed = 0f, float turn = 0f, float off = 0f) =>
            new() { State = state, Velocity = Vector3.forward * speed, TurnRate = turn, Off = off };

        static void For(GrinderDrive g, float seconds, MachineMotion m, System.Action each = null, float dt = Frame)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += dt)
            {
                g.Step(m, dt);
                each?.Invoke();
            }
        }

        /// <summary>A blow from its beginning, each frame told the time in it.</summary>
        static void Blow(GrinderDrive g, float dt, System.Action<float> each)
        {
            var m = Going(RobotState.Chase);
            m.Attack = AttackKind.Hit;
            for (float t = dt; !TelegraphRules.Done(t, Windup); t += dt)
            {
                m.Pose = TelegraphRules.Pose(AttackKind.Hit, t, Windup);
                g.Step(m, dt);
                each(t);
            }
        }

        [Test]
        public void OnItsRoundsTheAugerCreepsAndSticksAtEachArmOfTheKnife()
        {
            var g = new GrinderDrive(2f);
            For(g, 3f, Going());
            float least = 999f, most = 0f, turned = 0f, last = g.Auger;
            For(g, 12f, Going(), () =>
            {
                (least, most) = (Mathf.Min(least, g.Rate), Mathf.Max(most, g.Rate));
                turned += Mathf.DeltaAngle(last, g.Auger);
                last = g.Auger;
            });
            Assert.Less(least, 30f, "it nearly stops");
            Assert.Greater(least, 0f, "but never does");
            Assert.That(most, Is.InRange(80f, 140f), "and slips on");
            Assert.That(turned / 12f, Is.InRange(40f, 90f));
        }

        [Test]
        public void AfterSomeoneItGrindsFastAndEvenlyAndTheHullShakes()
        {
            var g = new GrinderDrive(0f);
            float quiet = 0f, loud = 0f, least = 9999f;
            For(g, 4f, Going(), () => quiet = Mathf.Max(quiet, g.Shift.magnitude));
            For(g, 2f, Going(RobotState.Chase));
            For(g, 4f, Going(RobotState.Chase), () => (loud, least) = (Mathf.Max(loud, g.Shift.magnitude), Mathf.Min(least, g.Rate)));
            Assert.Greater(least, GrinderDrive.Grind * 0.97f);
            Assert.Greater(loud, quiet * 2f);
            Assert.AreEqual(0f, g.Gaze, 0.5f, "its lens is on them");
        }

        [Test]
        public void ABlowIsDrawnBackAtTheEndOfItsWindupAndThroughAfterIt([Values(1f / 200f, 1f / 60f, 1f / 15f)] float dt)
        {
            var g = new GrinderDrive(1f);
            For(g, 2f, Going(RobotState.Chase), null, dt);
            float back = 0f, through = 0f, fastest = 0f, rateAtBlow = 0f;
            Blow(g, dt, t =>
            {
                if (t <= Windup) (back, rateAtBlow) = (g.Rolled, g.Rate);
                through = Mathf.Max(through, g.Rolled);
                fastest = Mathf.Max(fastest, g.Rate);
            });
            Assert.Less(back, -GrinderDrive.Lunge * 0.9f, "rolled back");
            Assert.Greater(through, GrinderDrive.Lunge * 0.6f, "lunged");
            Assert.Greater(rateAtBlow, GrinderDrive.Strike * 0.85f, "the auger screams by then");
            Assert.LessOrEqual(fastest, GrinderDrive.Strike + 1f);
            For(g, 1.5f, Going(RobotState.Chase), null, dt);
            Assert.AreEqual(0f, g.Rolled, 1e-4f, "back in its place");
            For(g, 1.5f, Going(RobotState.Chase), null, dt);
            Assert.AreEqual(GrinderDrive.Grind, g.Rate, 30f, "run down to its grinding");
        }

        [Test]
        public void ItsTracksRunAsFarAsTheGroundUnderEachSide([Values(1f / 200f, 1f / 60f, 1f / 15f)] float dt)
        {
            var g = new GrinderDrive(0f);
            For(g, 1f, Going(RobotState.Patrol, 1.2f), null, dt);
            float ran = Mathf.Round(1f / dt) * dt * 1.2f;
            Assert.AreEqual(ran, g.TrackLeft, 0.01f);
            Assert.AreEqual(ran, g.TrackRight, 0.01f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(ran / GrinderDrive.Way.Radius * Mathf.Rad2Deg, g.WheelsLeft.x), 1f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(ran / GrinderDrive.RollerRadius * Mathf.Rad2Deg, g.WheelsLeft.y), 1f);

            g = new GrinderDrive(0f);
            For(g, 1f, Going(RobotState.Patrol, 0f, 60f), null, dt); // (on the spot, to its right)
            float arc = Mathf.PI / 3f * GrinderDrive.HalfTrack;
            Assert.AreEqual(arc, g.TrackLeft, 0.05f);
            Assert.AreEqual(GrinderDrive.Way.Length - g.TrackLeft, g.TrackRight, 1e-3f, "the other one just as far back");
        }

        [Test]
        public void AfterTenMinutesTheWheelsStillFitTheTracks()
        {
            var g = new GrinderDrive(0f);
            For(g, 600f, Going(RobotState.Patrol, 1.13f, 7f), null, 1f / 30f);
            float tooth = 360f / GrinderDrive.Way.Teeth, off = g.TrackLeft / GrinderDrive.Way.Radius * Mathf.Rad2Deg - g.WheelsLeft.x;
            Assert.AreEqual(0f, Mathf.Repeat(off + tooth * 0.5f, tooth) - tooth * 0.5f, 1f);
        }

        [Test]
        public void SwitchedOffItRunsDownStandsStillAndStartsAgain([Values(1f / 200f, 1f / 60f, 1f / 15f)] float dt)
        {
            foreach (float seed in new[] { 0f, 1.7f, 4f, 7.3f, 10f })
            {
                var g = new GrinderDrive(seed);
                For(g, 3f, Going(RobotState.Chase), null, dt);
                float ran = 0f, t = 0f;
                For(g, 10f, Going(RobotState.Chase, off: 1f), () =>
                {
                    t += dt;
                    if (g.Rate != 0f) ran = t;
                }, dt);
                Assert.That(ran, Is.InRange(1f, 6f), "by its own weight, not at once");
                Assert.IsTrue(g.Still, $"seed {seed}");
                var (auger, shift, pitch, whip, gaze) = (g.Auger, g.Shift, g.Pitch, g.Whip, g.Gaze);
                For(g, 1f, Going(off: 1f), null, dt);
                Assert.AreEqual((auger, shift, pitch, whip, gaze), (g.Auger, g.Shift, g.Pitch, g.Whip, g.Gaze));
                For(g, 3f, Going(RobotState.Chase), null, dt);
                Assert.IsFalse(g.Still);
                Assert.AreEqual(GrinderDrive.Grind, g.Rate, 20f);
            }
        }

        [Test]
        public void ItLooksAboutOnItsRoundsAndItsStalkSwaysAsItBrakes()
        {
            var g = new GrinderDrive(3f);
            float right = 0f, left = 0f;
            For(g, 40f, Going(), () => (right, left) = (Mathf.Max(right, g.Gaze), Mathf.Min(left, g.Gaze)));
            Assert.Greater(right, 15f);
            Assert.Less(left, -15f);
            For(g, 2f, Going(speed: 2.4f));
            float most = 0f, nose = 0f;
            for (float v = 2.4f; v > 0f; v -= 5f * Frame) { g.Step(Going(speed: v), Frame); (most, nose) = (Mathf.Max(most, g.Whip.x), Mathf.Max(nose, g.Pitch)); }
            Assert.Greater(most, 2f, "it goes on forwards");
            Assert.Greater(nose, 0.3f, "and the nose dives");
        }

        [Test]
        public void NothingGoesPastWhatTheModelHasRoomForNorJumps([Values(1f / 200f, 1f / 60f, 1f / 15f)] float dt)
        {
            var g = new GrinderDrive(5f);
            var rng = new System.Random(8);
            float Any(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            float rate = 0f, rolled = 0f, gaze = 0f;
            for (int i = 0; i < 400; i++)
            {
                var m = Going((RobotState)rng.Next(5), Any(-3.4f, 3.4f), Any(-400f, 400f), rng.Next(4) == 0 ? Any(0f, 1f) : 0f);
                (m.Start, m.Stomp) = (Any(0f, 1f), Any(0f, 1f));
                if (rng.Next(3) == 0) m.Pose = TelegraphRules.Pose(AttackKind.Hit, Any(0f, 1.2f), Windup);
                For(g, Any(0.05f, 0.6f), m, () =>
                {
                    for (int a = 0; a < 3; a++) Assert.LessOrEqual(Mathf.Abs(g.Shift[a]), GrinderDrive.MaxShift + 1e-5f);
                    Assert.LessOrEqual(Mathf.Abs(g.Pitch), GrinderDrive.MaxTip + 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(g.Roll), GrinderDrive.MaxTip + 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(g.Gaze), GrinderDrive.MaxGaze + 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(g.Whip.x), GrinderDrive.MaxWhip + 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(g.Whip.y), GrinderDrive.MaxWhip + 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(g.Rolled), GrinderDrive.Lunge + 1e-4f);
                    Assert.LessOrEqual(Mathf.Abs(g.Rate - rate), 180f + 3000f * dt, "its iron has weight");
                    Assert.LessOrEqual(Mathf.Abs(g.Rolled - rolled), 7.01f * dt);
                    Assert.LessOrEqual(Mathf.Abs(g.Gaze - gaze), 261f * dt);
                    (rate, rolled, gaze) = (g.Rate, g.Rolled, g.Gaze);
                }, dt);
            }
        }
    }
}
