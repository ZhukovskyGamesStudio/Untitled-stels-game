using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How the drone hangs in the air and falls out of it (<see cref="DroneFlight"/>).</summary>
    public class DroneFlightTests
    {
        const float Step = 1f / 60f, Drop = 1.74f;

        static DroneMotion Going(Vector3 velocity = default) => new() { Velocity = velocity, Tip = 14f, RotorSpeed = 1800f };

        static void For(DroneFlight f, float seconds, DroneMotion m, System.Action each = null, float step = Step)
        {
            for (float t = 0f; t < seconds; t += step)
            {
                f.Tick(m, Drop, step);
                each?.Invoke();
            }
        }

        [Test]
        public void ItTipsIntoItsSpeedAndSwaysBackAsItStops()
        {
            var f = new DroneFlight();
            For(f, 3f, Going(Vector3.forward * 4f));
            Assert.That(f.Pitch, Is.InRange(8f, 14f), "nose down");
            float back = 0f;
            for (float v = 4f; v > 0f; v -= 6f * Step) { f.Tick(Going(Vector3.forward * v), Drop, Step); back = Mathf.Min(back, f.Pitch); }
            For(f, 0.5f, Going(), () => back = Mathf.Min(back, f.Pitch));
            Assert.Less(back, -4f, "past level");
            For(f, 4f, Going());
            Assert.Less(Mathf.Abs(f.Pitch), 3f);
            For(f, 3f, Going(Vector3.right * 4f));
            Assert.Less(f.Roll, -7f, "it leans the way it goes");
        }

        [Test]
        public void ItIsNeverQuiteStillButStaysInItsPlace()
        {
            var f = new DroneFlight(3f);
            float low = 9f, high = -9f;
            For(f, 20f, Going(), () =>
            {
                low = Mathf.Min(low, f.Shift.y);
                high = Mathf.Max(high, f.Shift.y);
                Assert.Less(f.Shift.magnitude, 0.1f);
            });
            Assert.Greater(high - low, 0.05f);
        }

        [Test]
        public void SwitchedOffItFallsOnItsFeetBouncesAndLies([Values(1f / 144f, 1f / 60f, 1f / 10f)] float step)
        {
            var f = new DroneFlight();
            For(f, 1f, Going(), null, step);
            var off = Going();
            off.Off = true;
            float fell = -1f, t = 0f, risen = 0f;
            int hits = 0;
            For(f, 5f, off, () =>
            {
                t += step;
                if (f.Hit > 0f) hits++;
                if (fell < 0f && f.Fallen >= Drop - 0.02f) fell = t;
                if (hits > 0) risen = Mathf.Max(risen, Drop - f.Fallen);
                Assert.LessOrEqual(f.Fallen, Drop + 1e-4f, "not through the floor");
            }, step);
            Assert.That(fell, Is.InRange(0.5f, 1.6f), "it falls, it is not put down");
            Assert.That(hits, Is.InRange(1, 6));
            Assert.That(risen, Is.InRange(0.01f, 0.3f), "a small bounce");
            Assert.AreEqual(0f, f.Power);
            var (pitch, roll, shift, turned) = (f.Pitch, f.Roll, f.Shift, f.Turned(0));
            Assert.Less(new Vector2(pitch, roll).magnitude, 4f, "on its legs");
            For(f, 1f, off, null, step);
            Assert.Less(Vector3.Distance(shift, f.Shift), 1e-3f, "it lies still");
            Assert.AreEqual(turned, f.Turned(0));
            For(f, 5f, Going(), null, step);
            Assert.AreEqual(0f, f.Fallen, 1e-3f, "switched on it is back in its place");
            Assert.AreEqual(1f, f.Power);
        }

        [Test]
        public void NothingGoesPastWhatTheModelHasRoomFor([Values(1f / 144f, 1f / 60f, 1f / 10f)] float step)
        {
            var f = new DroneFlight();
            var rng = new System.Random(4);
            float Roll(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            for (int i = 0; i < 300; i++)
            {
                if (rng.Next(6) == 0) f.Kick();
                var m = new DroneMotion
                {
                    Velocity = new Vector3(Roll(-5f, 5f), 0f, Roll(-5f, 5f)), TurnRate = Roll(-400f, 400f), Lean = Roll(-1f, 1f), Lift = Roll(-1f, 1f), Push = Roll(-1f, 1f),
                    Start = Roll(0f, 1f), Stomp = Roll(0f, 1f), Off = rng.Next(5) == 0, Alert = rng.Next(2) == 0, Tip = 14f, RotorSpeed = 1800f,
                };
                For(f, Roll(0f, 0.6f), m, () =>
                {
                    Assert.LessOrEqual(f.Gaze.magnitude, DroneFlight.MaxGaze + 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(f.Swing.x), DroneFlight.MaxSwing + 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(f.Swing.y), DroneFlight.MaxSwing + 1e-3f);
                    Assert.Less(Mathf.Abs(f.Pitch), 80f);
                    Assert.Less(Mathf.Abs(f.Roll), 80f);
                }, step);
            }
        }

        [Test]
        public void ItsCameraGlancesAboutAndStandsStillOnSomeone()
        {
            var f = new DroneFlight(1f);
            int moves = 0, frames = 0;
            var was = f.Gaze;
            For(f, 30f, Going(), () => { frames++; if (f.Gaze != was) moves++; was = f.Gaze; });
            Assert.That(moves / (float)frames, Is.InRange(0.02f, 0.4f), "a glance, then still");
            var alert = Going();
            alert.Alert = true;
            For(f, 0.5f, alert);
            Assert.AreEqual(Vector2.zero, f.Gaze);
        }

        [Test]
        public void NeighbouringPropellersTurnOppositeWays()
        {
            var f = new DroneFlight();
            f.Tick(Going(), Drop, 0.01f);
            float Way(int i) => Mathf.Sign(Mathf.DeltaAngle(0f, f.Turned(i)));
            Assert.AreEqual(Way(0), Way(3));
            Assert.AreEqual(Way(1), Way(2));
            Assert.AreNotEqual(Way(0), Way(1));
        }
    }
}
