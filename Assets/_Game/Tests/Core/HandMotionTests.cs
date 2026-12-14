using NUnit.Framework;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How a hand moves in time (<see cref="HandMotion"/>).</summary>
    public class HandMotionTests
    {
        /// <summary>A reach starts and ends at rest, is fastest near its middle — a bell, not a slide at one speed.</summary>
        [Test]
        public void AReachIsABell()
        {
            Assert.AreEqual(0f, HandMotion.MinJerk(0f));
            Assert.AreEqual(1f, HandMotion.MinJerk(1f));
            Assert.AreEqual(0.5f, HandMotion.MinJerk(0.5f), 1e-5f);
            Assert.AreEqual(1.875f, HandMotion.MinJerkSpeed(0.5f), 1e-4f);
            Assert.Less(HandMotion.MinJerkSpeed(0.05f), 0.1f, "slow to start");
            Assert.Less(HandMotion.MinJerkSpeed(0.95f), 0.1f, "slow to stop");
        }

        /// <summary>The farther and the finer the place, the longer the reach; a key half a metre away takes about 0.75 s.</summary>
        [Test]
        public void FartherAndFinerTakesLonger()
        {
            Assert.Greater(HandMotion.Duration(0.5f, 0.02f), HandMotion.Duration(0.5f, 0.1f));
            Assert.Greater(HandMotion.Duration(0.5f, 0.02f), HandMotion.Duration(0.2f, 0.02f));
            Assert.AreEqual(0.75f, HandMotion.Duration(0.5f, 0.02f), 0.03f);
        }

        /// <summary>A reach the body bends for takes as long as the body needs: to the floor near a second, not the arm's half.</summary>
        [Test]
        public void TheBodyIsSlowerThanTheArm()
        {
            Assert.AreEqual(0f, HandMotion.BodyTime(0f, 0f));
            Assert.Greater(HandMotion.BodyTime(0.5f, 75f), 0.75f);
            Assert.Greater(HandMotion.BodyTime(0.5f, 75f), HandMotion.Duration(1f, 0.1f));
        }

        /// <summary>The primary move falls a little short and the closing one brings the hand the rest, never past the place.</summary>
        [Test]
        public void TheFirstMoveFallsShortAndTheSecondClosesIt()
        {
            float primary = HandMotion.Reach(HandMotion.PrimaryTime);
            Assert.GreaterOrEqual(primary, HandMotion.Primary, "the primary move done");
            Assert.Less(primary, 1f, "and short of the place");
            float last = 0f;
            for (float s = 0f; s <= 1f; s += 0.01f)
            {
                float now = HandMotion.Reach(s);
                Assert.GreaterOrEqual(now, last - 1e-5f, "never back");
                Assert.LessOrEqual(now, 1f + 1e-5f, "never past");
                last = now;
            }
            Assert.AreEqual(1f, HandMotion.Reach(1f));
        }

        /// <summary>A way begun while the hand moves keeps its speed at first, and still ends at the place, at rest.</summary>
        [Test]
        public void AWayTakesTheSpeedTheHandHas()
        {
            var path = HandMotion.Path.Start(Vector3.zero, new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 0.4f), 0.05f);
            path.Time = 0.01f;
            Assert.Greater(path.At.x, 0.005f, "still going the way it went");
            path.Time = path.Length;
            Assert.AreEqual(0f, (path.At - path.To).magnitude, 1e-5f);
            path.Time = path.Length - 0.01f;
            Assert.Less((path.At - path.To).magnitude, 0.002f);
        }

        /// <summary>A hand before the eyes trails a turning head, closes the gap fast, and never falls far behind.</summary>
        [Test]
        public void TheHandTrailsTheHead()
        {
            var view = Quaternion.Euler(0f, 30f, 0f);
            var hand = HandMotion.Trail(Quaternion.identity, view, 1f / 60f);
            Assert.LessOrEqual(Quaternion.Angle(hand, view), HandMotion.TrailMost + 1e-3f);
            for (int i = 0; i < 30; i++) hand = HandMotion.Trail(hand, view, 1f / 60f);
            Assert.Less(Quaternion.Angle(hand, view), 0.1f, "caught up in half a second");
            Assert.AreEqual(Quaternion.identity, HandMotion.Trail(Quaternion.identity, view, 0f));
        }

        /// <summary>The breath lifts a held hand a few millimetres and lets it down again.</summary>
        [Test]
        public void TheBreathLiftsTheHand()
        {
            HandMotion.Breath(0f, out float low, out _);
            HandMotion.Breath(HandMotion.BreathTime * 0.4f, out float high, out float tip);
            Assert.AreEqual(0f, low, 1e-6f);
            Assert.AreEqual(HandMotion.BreathRise, high, 1e-6f);
            Assert.AreEqual(HandMotion.BreathTip, tip, 1e-5f);
        }
    }
}
