using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Vehicles;

namespace Stealth.Tests
{
    /// <summary>The car's shredder: a heap in the mouth, the shafts tear several things at once, each is fuel only when torn up.</summary>
    public class ShredderTests
    {
        [Test]
        public void TheShaftsTearSeveralAtOnceAndTheHeapWaits()
        {
            var s = new Shredder();
            var done = new List<(byte, byte)>();
            for (byte i = 0; i < 5; i++) s.Add(i, 1, 10.0);
            Assert.AreEqual(5, s.Pile.Count, "a heap thrown in at once");
            double land = 10.0 + Shredder.FallTime;
            int chewing = 0;
            foreach (var p in s.Pile) if (Shredder.Progress(p, land + 0.01) >= 0f) chewing++;
            Assert.AreEqual(Shredder.Lanes, chewing, "the shafts take as many as they have lanes; the rest wait on the heap");
            Assert.AreEqual(0, s.Tick(land + Shredder.ChewTime * 0.5, done), "half torn: no fuel yet");
            Assert.AreEqual(Shredder.Lanes, s.Tick(land + Shredder.ChewTime + 0.01, done), "the first lanes' worth are gone together");
            Assert.AreEqual(((byte)0, (byte)1), done[0], "the very things thrown in first");
            Assert.AreEqual(2, s.Tick(land + Shredder.ChewTime * 2 + 0.01, done), "the heap settled onto the free shafts");
            Assert.IsFalse(s.Busy);
            s.Add(7, 1, 100.0);
            Assert.AreEqual(100.0 + Shredder.FallTime, s.Pile[0].Start, 1e-9, "empty shafts take a new thing once it has landed");
        }

        [Test]
        public void TheHeapTravelsPackedWithItsStarts()
        {
            var s = new Shredder();
            for (byte i = 0; i < 4; i++) s.Add((byte)(9 - i), i, 5.0 + i * 0.1);
            double baseTime = s.Started;
            var packed = new List<ulong>();
            foreach (var p in s.Pile) packed.Add(Shredder.Pack(p, baseTime));
            var peer = new Shredder();
            peer.ApplyReplicated(packed, baseTime);
            Assert.AreEqual(s.Pile.Count, peer.Pile.Count);
            for (int i = 0; i < s.Pile.Count; i++)
            {
                Assert.AreEqual(s.Pile[i].Shape, peer.Pile[i].Shape);
                Assert.AreEqual(s.Pile[i].Color, peer.Pile[i].Color);
                Assert.AreEqual(s.Pile[i].Start, peer.Pile[i].Start, 0.001, "the schedule survives the wire");
            }
        }

        /// <summary>
        /// A thing goes into the mouth smallest face down: its longest side upright within the lean (a shovel handle or blade
        /// first, never across), either end first and turned any way about the upright by its seed, the same every time.
        /// </summary>
        [Test]
        public void ThingsGoInSmallestFaceDown()
        {
            var up = UnityEngine.Vector3.up;
            var shovel = new UnityEngine.Vector3(0.22f, 0.06f, 1.15f); // long along Z
            var plank = new UnityEngine.Vector3(0.9f, 0.3f, 0.04f);    // long along X
            var can = new UnityEngine.Vector3(0.1f, 0.18f, 0.1f);      // long along Y
            bool down = false, upEnd = false;
            for (int seed = 0; seed < 64; seed++)
            {
                var a = Shredder.FeedTurn(shovel, seed);
                float lean = UnityEngine.Vector3.Angle(a * UnityEngine.Vector3.forward, up);
                Assert.That(UnityEngine.Mathf.Min(lean, 180f - lean), Is.LessThanOrEqualTo(Shredder.MaxTilt + 0.01f), $"seed {seed}: the shovel's length upright");
                if (lean < 90f) upEnd = true; else down = true;
                float plankLean = UnityEngine.Vector3.Angle(Shredder.FeedTurn(plank, seed) * UnityEngine.Vector3.right, up);
                Assert.That(UnityEngine.Mathf.Min(plankLean, 180f - plankLean), Is.LessThanOrEqualTo(Shredder.MaxTilt + 0.01f), $"seed {seed}: the plank on its narrow end");
                float canLean = UnityEngine.Vector3.Angle(Shredder.FeedTurn(can, seed) * UnityEngine.Vector3.up, up);
                Assert.That(UnityEngine.Mathf.Min(canLean, 180f - canLean), Is.LessThanOrEqualTo(Shredder.MaxTilt + 0.01f), $"seed {seed}: the can standing");
                // standing on its end: half its height is about half its length (a little less as it leans)
                float half = Shredder.HalfReach(a, shovel).y;
                Assert.That(half, Is.InRange(0.5f * shovel.z * 0.97f, 0.5f * shovel.z + 0.5f * (shovel.x + shovel.y) * 0.25f), $"seed {seed}: its height in the mouth");
            }
            Assert.IsTrue(down && upEnd, "either end goes in first");
            Assert.AreEqual(Shredder.FeedTurn(shovel, 7), Shredder.FeedTurn(shovel, 7), "the same on every peer");
            Assert.AreNotEqual(Shredder.FeedTurn(shovel, 7), Shredder.FeedTurn(shovel, 8), "each its own way");
            Assert.Less(UnityEngine.Vector3.Distance(new UnityEngine.Vector3(1.5f, 0.5f, 1f), Shredder.HalfReach(UnityEngine.Quaternion.identity, new UnityEngine.Vector3(3f, 1f, 2f))), 1e-5f);
        }

        /// <summary>A thing over the mouth keeps off the funnel's cheeks and the press behind it; one too long for the room lies out over the open front.</summary>
        [Test]
        public void TheHeapKeepsOffTheFunnelsWalls()
        {
            foreach (var half in new[] { new UnityEngine.Vector3(0.05f, 0.01f, 0.05f), new UnityEngine.Vector3(0.12f, 0.1f, 0.16f), new UnityEngine.Vector3(0.1f, 0.03f, 0.6f), new UnityEngine.Vector3(0.45f, 0.1f, 0.1f) })
                foreach (float x in new[] { -0.3f, 0f, 0.16f })
                    foreach (float z in new[] { -0.2f, 0f, 0.16f })
                    {
                        var at = Shredder.InTheMouth(new UnityEngine.Vector3(x, 0.3f, z), half);
                        Assert.GreaterOrEqual(at.z - half.z, -Shredder.RoomBack - 1e-4f, "clear of the press and the board behind the mouth");
                        Assert.GreaterOrEqual(at.z, z, "only towards the open front");
                        Assert.LessOrEqual(UnityEngine.Mathf.Abs(at.x) + half.x, UnityEngine.Mathf.Max(half.x, Shredder.RoomSide) + 1e-4f, "between the cheeks, or in the middle when too wide");
                        Assert.AreEqual(0.3f, at.y, "its height is the heap's");
                    }
            var free = new UnityEngine.Vector3(0.1f, 0.02f, 0.05f);
            Assert.AreEqual(free, Shredder.InTheMouth(free, new UnityEngine.Vector3(0.05f, 0.05f, 0.05f)), "what has room stays where it is");
        }

        /// <summary>The van's bonnet shut over the heap: everything on it is done by the next tick, the lanes free for new things.</summary>
        [Test]
        public void FinishNowHandsOverTheWholeHeapOnTheNextTick()
        {
            var s = new Shredder();
            for (byte i = 0; i < 7; i++) s.Add(i, 0, 10.0);
            var done = new List<(byte shape, byte color)>();
            s.Tick(10.1, done);
            Assert.AreEqual(0, done.Count, "nothing chewed yet");
            s.FinishNow(10.2);
            s.Tick(10.2, done);
            Assert.AreEqual(7, done.Count, "the whole heap at once");
            Assert.IsFalse(s.Busy);
            s.Add(9, 0, 10.3);
            Assert.AreEqual(10.3 + Shredder.FallTime, s.Pile[0].Start, 1e-6, "a new thing falls straight onto a free lane");
        }
    }
}
