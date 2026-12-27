using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How the worker's truck rides on its springs (<see cref="TruckRide"/>) and what its arm does with nothing to do (<see cref="ArmHabits"/>).</summary>
    public class TruckRideTests
    {
        const float Step = 1f / 60f;

        static void For(TruckRide ride, float seconds, TruckMotion m, System.Action each = null, float step = Step)
        {
            for (float t = 0f; t < seconds; t += step)
            {
                ride.Step(m, step);
                each?.Invoke();
            }
        }

        [Test]
        public void ItsNoseLiftsSettingOffAndDivesBraking()
        {
            var ride = new TruckRide();
            For(ride, 0.2f, default);
            float lifted = 0f, dived = 0f;
            for (float v = 0f; v < 1.6f; v += 4f * Step) { ride.Step(new TruckMotion { Speed = v }, Step); lifted = Mathf.Min(lifted, ride.Pitch); }
            For(ride, 3f, new TruckMotion { Speed = 1.6f });
            Assert.AreEqual(0f, ride.Pitch, 0.02f, "level at an even speed");
            for (float v = 1.6f; v > 0f; v -= 4f * Step) { ride.Step(new TruckMotion { Speed = v }, Step); dived = Mathf.Max(dived, ride.Pitch); }
            Assert.Less(lifted, -0.8f);
            Assert.Greater(dived, 0.8f);
        }

        [Test]
        public void ItLeansOutOfATurnAndSteersIntoIt([Values(1f, -1f)] float side)
        {
            var ride = new TruckRide();
            For(ride, 2f, new TruckMotion { Speed = 1.6f, TurnRate = side * 60f });
            Assert.Greater(ride.Roll * side, 0.5f, "turning right it leans to its left");
            Assert.Greater(ride.Steer * side, 5f, "the wheels point where it goes");
            For(ride, 2f, new TruckMotion { Speed = -1f, TurnRate = side * 60f });
            Assert.Less(ride.Steer * side, -5f, "backing the same way round they point the other way");
        }

        [Test]
        public void TheWheelsOfASideRollAsFarAsThatSideGoes()
        {
            var ride = new TruckRide();
            float left = 0f, right = 0f, wasLeft = 0f, wasRight = 0f;
            const float speed = 1.2f, turn = 40f;
            For(ride, 2f, new TruckMotion { Speed = speed, TurnRate = turn }, () =>
            {
                left += Mathf.DeltaAngle(wasLeft, ride.RolledLeft);
                right += Mathf.DeltaAngle(wasRight, ride.RolledRight);
                (wasLeft, wasRight) = (ride.RolledLeft, ride.RolledRight);
            });
            float Metres(float degrees) => degrees * Mathf.Deg2Rad * TruckRide.WheelRadius;
            float outer = turn * Mathf.Deg2Rad * TruckRide.HalfTrack;
            Assert.AreEqual(2f * (speed + outer), Metres(left), 0.05f, "turning right the left side goes farther");
            Assert.AreEqual(2f * (speed - outer), Metres(right), 0.05f);
        }

        [Test]
        public void TheSpringsNeverGiveMoreThanTheModelHasRoomFor([Values(1f / 144f, 1f / 60f, 1f / 10f)] float step)
        {
            var ride = new TruckRide();
            var rng = new System.Random(5);
            float Roll(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            for (int i = 0; i < 400; i++)
                For(ride, Roll(0f, 0.6f), new TruckMotion
                {
                    Speed = Roll(-3f, 6f), TurnRate = Roll(-400f, 400f), Reach = Roll(0f, 1f), Off = Roll(0f, 1f), Stomp = Roll(0f, 1f), Start = Roll(0f, 1f),
                    Dip = Roll(0f, 0.012f), Loaded = rng.Next(2) == 0,
                }, () =>
                {
                    Assert.That(Mathf.Abs(ride.Steer), Is.LessThanOrEqualTo(TruckRide.MaxSteer));
                    Assert.That(Mathf.Abs(ride.Pitch), Is.LessThanOrEqualTo(TruckRide.MaxTip));
                    Assert.That(Mathf.Abs(ride.Roll), Is.LessThanOrEqualTo(TruckRide.MaxTip));
                    Assert.That(ride.Sink, Is.LessThanOrEqualTo(TruckRide.MaxSink));
                    Assert.That(TruckRide.Corner(ride.Pitch, ride.Roll, ride.Sink), Is.LessThanOrEqualTo(TruckRide.MaxCorner + 1e-5f));
                }, step);
        }

        [Test]
        public void StandingItComesToRestAndSwitchedOffItSinks()
        {
            var ride = new TruckRide();
            For(ride, 1f, new TruckMotion { Speed = 1.6f, TurnRate = 90f });
            For(ride, 6f, default);
            var (pitch, sink, rolled) = (ride.Pitch, ride.Sink, ride.RolledLeft);
            For(ride, 1f, default);
            Assert.AreEqual((pitch, sink, rolled), (ride.Pitch, ride.Sink, ride.RolledLeft), "nothing trembles");
            Assert.AreEqual(0f, ride.Steer, 1e-4f);
            For(ride, 3f, new TruckMotion { Loaded = true });
            Assert.Less(ride.Pitch, -0.3f, "a load sits it on its rear");
            For(ride, 3f, new TruckMotion { Off = 1f });
            Assert.Greater(ride.Sink, 0.005f);
            Assert.Greater(ride.Pitch, 0.3f, "nose down");
        }

        [Test]
        public void TheArmMostlyHangsStillAndEveryHabitBeginsAndEndsAtRest()
        {
            int busy = 0, all = 0, clacks = 0, stretches = 0;
            var last = CargoMotion.AtRest;
            for (float t = 0f; t < 600f; t += Step, all++)
            {
                bool moves = ArmHabits.At(t, 3.7f, false, out var pose);
                Assert.Less(Vector3.Distance(last.Hand, pose.Hand), 0.02f, $"no jump at {t}");
                Assert.Less(Mathf.Abs(last.Grip - pose.Grip), 0.35f, $"no snap at {t}");
                if (moves) busy++;
                if (moves && last.Grip < 0.9f && pose.Grip >= 0.9f) clacks++;
                if (last.Hand.y < 1.1f && pose.Hand.y >= 1.1f) stretches++;
                last = pose;
            }
            Assert.That(busy / (float)all, Is.InRange(0.03f, 0.25f), "now and then");
            Assert.Greater(clacks, 10);
            Assert.Greater(stretches, 3);
        }

        [Test]
        public void EveryWorkerHasHabitsOfItsOwnAndAlarmedItClacksAllTheTime()
        {
            List<bool> Of(float seed, bool alarmed)
            {
                var list = new List<bool>();
                for (float t = 0f; t < 100f; t += 0.1f) list.Add(ArmHabits.At(t, seed, alarmed, out _));
                return list;
            }
            CollectionAssert.AreEqual(Of(1f, false), Of(1f, false), "the same whenever asked");
            CollectionAssert.AreNotEqual(Of(1f, false), Of(2f, false));
            Assert.Greater(Of(1f, true).FindAll(b => b).Count, 400);
        }
    }
}
