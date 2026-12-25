using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The blows of a guard's staff: which, whom they reach, how to get out of their way.</summary>
    public class BlowRulesTests
    {
        static readonly BlowSettings Thrust = new() { Blow = StaffBlow.Thrust, Windup = 0.55f, Reach = 2.2f, HalfWidth = 0.5f };
        static readonly BlowSettings Sweep = new() { Blow = StaffBlow.Sweep, Windup = 0.8f, Reach = 2.1f, Arc = 150f, DuckUnder = true };

        static bool Lands(BlowSettings blow, float x, float z, bool crouching = false, float y = 0f) =>
            BlowRules.Lands(blow, Vector3.zero, Vector3.forward, new Vector3(x, y + TelegraphRules.AimRise, z), crouching);

        [Test]
        public void AThrustIsSteppedAsideASweepIsDucked()
        {
            Assert.IsTrue(Lands(Thrust, 0f, 1.7f));
            Assert.IsTrue(Lands(Thrust, 0f, 1.7f, true), "crouching does not help against it");
            Assert.IsFalse(Lands(Thrust, 0.8f, 1.5f), "a step aside does");
            Assert.IsTrue(Lands(Sweep, 0.8f, 1.5f), "but not against a sweep");
            Assert.IsFalse(Lands(Sweep, 0.8f, 1.5f, true), "that one passes over a crouching player");
        }

        [Test]
        public void NoBlowReachesFarBehindOrAnotherFloor()
        {
            foreach (var blow in new[] { Thrust, Sweep })
            {
                Assert.IsFalse(Lands(blow, 0f, 2.5f), "a step back");
                Assert.IsFalse(Lands(blow, 0f, -1f), "behind it");
                Assert.IsFalse(Lands(blow, 0f, 1f, false, 3.5f), "a floor up");
            }
        }

        [Test]
        public void ItNeverStrikesTheSameBlowTwiceRunning()
        {
            var blows = new[] { Thrust, Sweep, new BlowSettings { Blow = StaffBlow.Chop } };
            var rng = new System.Random(3);
            var seen = new HashSet<StaffBlow>();
            var last = StaffBlow.None;
            for (int i = 0; i < 60; i++)
            {
                var next = BlowRules.Pick(blows, last, rng).Blow;
                Assert.AreNotEqual(last, next);
                seen.Add(last = next);
            }
            Assert.AreEqual(3, seen.Count);
            Assert.AreSame(Thrust, BlowRules.Pick(new[] { Thrust }, StaffBlow.Thrust, rng), "its only one");
            Assert.IsNull(BlowRules.Pick(null, StaffBlow.None, rng));
        }

        [Test]
        public void ItsTakeLandsWithTheBlowHoweverLongTheWindup()
        {
            foreach (float windup in new[] { 0.5f, 0.8f })
            {
                Assert.AreEqual(0f, BlowRules.TakeAt(0f, windup), 1e-4f);
                Assert.AreEqual(BlowRules.Hit, BlowRules.TakeAt(windup, windup), 1e-4f);
                Assert.AreEqual(1f, BlowRules.TakeAt(windup + BlowRules.After, windup), 1e-4f);
            }
        }

        [Test]
        public void EveryBlowHasAPulseOfItsOwn()
        {
            var pulses = new HashSet<byte>();
            foreach (var blow in new[] { StaffBlow.Thrust, StaffBlow.Chop, StaffBlow.Sweep, StaffBlow.Rise })
                foreach (bool foe in new[] { false, true })
                {
                    byte pulse = BlowRules.Pulse(blow, foe);
                    Assert.IsTrue(pulses.Add(pulse));
                    Assert.IsTrue(BlowRules.OfPulse(pulse, out var back, out bool atRobot));
                    Assert.AreEqual((blow, foe), (back, atRobot));
                }
            for (int p = 0; p < 256; p++)
                if (!pulses.Contains((byte)p)) Assert.IsFalse(BlowRules.OfPulse((byte)p, out _, out _), $"{p}");
        }
    }
}
