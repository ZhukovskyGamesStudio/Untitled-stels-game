using NUnit.Framework;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Up into the ducts by the arms (<see cref="PullUp"/>): a jump under an open grate and E, no furniture to climb.</summary>
    public class PullUpTests
    {
        const float Tall = 1.8f, Half = VentPlan.Res / 2f;
        static readonly Vector3 Rim = new(0f, LevelMetrics.WallHeight + LevelMetrics.CeilingBoard, 0f);

        [Test]
        public void AJumpFromTheFloorBringsTheHandsToTheGrateForLongEnoughToPressE()
        {
            float v = MovementMath.JumpVelocity(new MovementSettings().JumpHeight, -9.81f), held = 0f;
            Assert.AreEqual(PullUpOffer.Jump, PullUp.Offer(Vector3.zero, Tall, Rim, Half), "standing under it: too high yet");
            for (float t = 0f; t < 2f * v / 9.81f; t += 0.01f)
                if (PullUp.Offer(new Vector3(0.3f, v * t - 4.905f * t * t, 0.2f), Tall, Rim, Half) == PullUpOffer.Grab) held += 0.01f;
            Assert.Greater(held, 0.45f, $"the hands are at the edge for {held:0.00} s of a jump");
        }

        [Test]
        public void TheEdgeIsReachedOnlyFromUnderTheHole()
        {
            Assert.AreEqual(PullUpOffer.Grab, PullUp.Offer(new Vector3(0f, 0.92f, 0f), Tall, Rim, Half), "from a desk that happens to stand there: no jump needed");
            Assert.AreEqual(PullUpOffer.None, PullUp.Offer(new Vector3(1.2f, 0.9f, 0f), Tall, Rim, Half), "beside it");
            Assert.AreEqual(PullUpOffer.None, PullUp.Offer(new Vector3(0f, Rim.y, 0f), Tall, Rim, Half), "in the duct already");
            Assert.AreEqual(PullUpOffer.None, PullUp.Offer(new Vector3(0f, -LevelMetrics.FloorHeight, 0f), Tall, Rim, Half), "the storey below");
            var sill = new Vector3(0f, LevelMetrics.HighVentSill, 0f);
            Assert.AreEqual(PullUpOffer.Grab, PullUp.Offer(Vector3.zero, Tall, sill, LevelMetrics.VentWidth / 2f), "a crawl way up in a wall: from the floor before it");
        }

        [Test]
        public void TheBodyGoesUpThroughTheHoleAndOnlyThenAside()
        {
            Vector2 from = new(0.5f, -0.4f), into = new(0.95f, 0f);
            float eyes = 2.3f, to = Rim.y + 0.95f, last = eyes;
            for (float t = 0f; t <= 1.0001f; t += 0.02f)
            {
                var at = PullUp.Place(from, Vector2.zero, into, t);
                float y = PullUp.Eyes(eyes, to, t);
                if (t > PullUp.Hangs) Assert.GreaterOrEqual(y, last - 1e-4f, "once it heaves it only rises");
                Assert.Less(Mathf.Abs(y - last), 0.12f, "the view is never thrown");
                // the head is in the hole's column by the time it meets the ceiling
                if (y > LevelMetrics.WallHeight - 0.1f && t < PullUp.Over) Assert.Less(at.magnitude, Half - 0.2f, $"at {t:0.00} the head is under the ceiling beside the hole");
                last = y;
            }
            Assert.AreEqual(to, PullUp.Eyes(eyes, to, PullUp.Over), 1e-3f, "over the edge before it goes aside");
            Assert.Less((PullUp.Place(from, Vector2.zero, into, 1f) - into).magnitude, 1e-3f);
            Assert.IsTrue(PullUp.Crouched(PullUp.Over) && PullUp.HandsHold(0.5f) && !PullUp.HandsHold(1f));
        }
    }
}
