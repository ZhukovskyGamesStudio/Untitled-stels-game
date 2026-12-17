using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>When a standing lamp may leave its static shadows to the cache (<see cref="StillLamps"/>).</summary>
    public class StillLampsTests
    {
        static readonly Quaternion Down = Quaternion.Euler(90f, 0f, 0f);

        [Test]
        public void ALampUsesTheCacheOnceItHasStoodStill()
        {
            var w = new StillLamps.Watch();
            Assert.IsFalse(StillLamps.Look(ref w, Vector3.one, Down, 10f, true), "just seen");
            Assert.IsFalse(StillLamps.Look(ref w, Vector3.one, Down, 10f + StillLamps.SettleSeconds * 0.5f, true), "not long enough");
            Assert.IsTrue(StillLamps.Look(ref w, Vector3.one, Down, 10f + StillLamps.SettleSeconds, true));
            Assert.IsFalse(StillLamps.Look(ref w, Vector3.one, Down, 20f, false), "a house without the cache");
            Assert.IsTrue(StillLamps.Look(ref w, Vector3.one, Down, 21f, true), "that was no move");
        }

        [Test]
        public void ALampThatMovesAfterAllDrawsItsOwnShadowsForGood()
        {
            var w = new StillLamps.Watch();
            StillLamps.Look(ref w, Vector3.one, Down, 0f, true);
            Assert.IsTrue(StillLamps.Look(ref w, Vector3.one, Down, 5f, true));
            Assert.IsFalse(StillLamps.Look(ref w, Vector3.one, Quaternion.Euler(90f, 1f, 0f), 6f, true), "turned");
            Assert.IsFalse(StillLamps.Look(ref w, Vector3.one, Quaternion.Euler(90f, 1f, 0f), 60f, true), "still again: it is a thing that moves");
        }

        [Test]
        public void ALampPutInPlaceBeforeItSettledIsNoMovingThing()
        {
            var w = new StillLamps.Watch();
            StillLamps.Look(ref w, Vector3.zero, Down, 0f, true);
            StillLamps.Look(ref w, Vector3.one, Down, 1f, true);
            Assert.IsTrue(StillLamps.Look(ref w, Vector3.one, Down, 4f, true));
        }
    }
}
