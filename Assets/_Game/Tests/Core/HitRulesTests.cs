using System;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A piece of furniture knocked open with one blow: which blow, when it lands, how its drawers stand and what flies out.</summary>
    public class HitRulesTests
    {
        static readonly FurnitureHitSettings s_Set = new();

        // (fronts from, to, the top)
        static readonly HitPiece s_Pedestal = new(0.06f, 0.62f, 0.66f), s_Counter = new(0.1f, 0.86f, 0.92f), s_Locker = new(0.08f, 1.95f, 2.05f), s_WallCabinet = new(1.45f, 2.1f, 2.12f);

        [Test]
        public void EveryPieceGetsABlowThatLandsOnIt()
        {
            for (float low = 0f; low < 1.9f; low += 0.1f)
                for (float high = low + 0.15f; high < 2.3f; high += 0.1f)
                    for (int roll = 0; roll < 5; roll++)
                    {
                        var piece = new HitPiece(low, high, high + 0.03f);
                        var move = HitRules.Pick(piece, roll, null);
                        float at = HitRules.Height(move, piece);
                        Assert.That(at, Is.InRange(low - 1e-4f, piece.Top + 1e-4f), $"{move} on {low:0.0}–{high:0.0}");
                        if (move == HitMove.Kick) Assert.Less(at, 1f, $"no kick over the hips ({low:0.0}–{high:0.0})");
                        if (move == HitMove.Fist) Assert.That(at, Is.InRange(0.6f, 1.3f), "a fist comes down on a top it reaches");
                    }
        }

        [Test]
        public void TheSameBlowDoesNotComeTwiceInARow()
        {
            foreach (var piece in new[] { s_Pedestal, s_Counter, s_Locker })
            {
                HitMove? last = null;
                for (int roll = 0; roll < 40; roll++)
                {
                    var move = HitRules.Pick(piece, roll * 7 + 3, last);
                    Assert.IsTrue(HitRules.Fits(move, piece), $"{move}");
                    Assert.AreNotEqual(last, move, $"roll {roll}: the same again");
                    last = move;
                }
            }
            Assert.AreEqual(HitMove.Slap, HitRules.Pick(s_WallCabinet, 5, HitMove.Slap), "only one fits: again that one");
            Assert.DoesNotThrow(() => HitRules.Pick(s_Counter, int.MinValue, null), "any number for a roll");
        }

        [Test]
        public void FullHandsKickAndATightRoomLeavesNoKick()
        {
            for (int roll = 0; roll < 8; roll++)
            {
                Assert.IsFalse(HitRules.ByHand(HitRules.Pick(s_Pedestal, roll, null, handsFull: true)), "the map in both hands");
                Assert.AreNotEqual(HitMove.Kick, HitRules.Pick(s_Counter, roll, null, room: 0.4f), "a wall behind: no room for a leg");
            }
            Assert.AreEqual(HitMove.Slap, HitRules.Pick(s_WallCabinet, 0, null, handsFull: true), "nothing else gets up there");
        }

        [Test]
        public void TheBlowLandsAsTheKeysTimeIsUpAndTheLimbIsOnItsSpotThen()
        {
            Assert.AreEqual(0f, HitRules.Phase(0f, s_Set));
            Assert.AreEqual(HitRules.Contact, HitRules.Phase(s_Set.HoldTime, s_Set), 1e-5f);
            Assert.AreEqual(1f, HitRules.Phase(s_Set.HoldTime + s_Set.RecoverTime, s_Set), 1e-5f);
            Assert.AreEqual(1f, HitRules.Phase(100f, s_Set), "over: it stays at its end");
            float was = -1f;
            for (float t = 0f; t < 2.5f; t += 0.02f)
            {
                float phase = HitRules.Phase(t, s_Set);
                Assert.GreaterOrEqual(phase, was);
                was = phase;
            }
            Assert.AreEqual(1f, HitRules.Meets(HitRules.Contact), 1e-5f);
            Assert.AreEqual(0f, HitRules.Meets(0.3f), 1e-5f, "winding up: the take's own");
            Assert.AreEqual(0f, HitRules.Meets(0.8f), 1e-5f, "drawn back");
            Assert.AreEqual(1f, HitRules.Sinks(HitRules.Contact), 1e-5f);
            Assert.AreEqual(0f, HitRules.Sinks(0f), 1e-5f);
            Assert.AreEqual(0f, HitRules.Sinks(1f), 1e-5f);
        }

        [Test]
        public void TheKneesBendOnlyForATopTheArmDoesNotReach()
        {
            var shoulder = new Vector3(0f, 1.4f, 0f);
            Assert.AreEqual(0f, HitRules.Sink(shoulder, new Vector3(0f, 1.0f, 0.4f), 0.6f), "within reach");
            float sink = HitRules.Sink(shoulder, new Vector3(0f, 0.72f, 0.4f), 0.6f);
            Assert.That(sink, Is.InRange(0.05f, 0.32f));
            Assert.LessOrEqual((shoulder + Vector3.down * sink - new Vector3(0f, 0.72f, 0.4f)).magnitude, 0.6f, "down so far, it does");
            Assert.LessOrEqual(HitRules.Sink(shoulder, new Vector3(0f, 0f, 0.4f), 0.6f), 0.33f, "never onto the floor");
            Assert.AreEqual(0f, HitRules.Sink(shoulder, new Vector3(0f, 0.7f, 2f), 0.6f), "too far off: bending does not help");
            foreach (float top in new[] { 0.6f, 0.9f, 1.3f })
                for (float flat = 0.1f; flat < 2f; flat += 0.01f)
                {
                    float now = HitRules.Sink(shoulder, new Vector3(0f, top, flat), 0.55f), next = HitRules.Sink(shoulder, new Vector3(0f, top, flat + 0.01f), 0.55f);
                    Assert.Less(Mathf.Abs(next - now), 0.03f, $"a top at {top:0.0} m, a step from {flat:0.00} m: no drop in one frame");
                }
        }

        [Test]
        public void ABlowComesThroughItsNumber()
        {
            foreach (HitMove move in Enum.GetValues(typeof(HitMove)))
            {
                int one = HitRules.Count(move, 4), two = HitRules.Count(move, 5);
                Assert.AreNotEqual(one, two, "struck again: a new act");
                foreach (int count in new[] { one, two })
                {
                    Assert.Less(count, HandAct.Steps);
                    Assert.AreEqual(move, HitRules.MoveOf(HandAct.Of(new HandAct(HandJob.Hit, true, Level.UseKind.FurnitureHit, 7, count).Packed).Count));
                }
            }
        }

        [Test]
        public void OnlyAPieceAsHighAsTheEyesKeepsTheViewOutOfIt()
        {
            Assert.AreEqual(1f, HitRules.InTheWay(2.05f - 1.6f), "a locker");
            Assert.AreEqual(1f, HitRules.InTheWay(1.5f - 1.6f), 1e-5f, "just under them");
            Assert.AreEqual(0f, HitRules.InTheWay(0.93f - 1.55f), "a counter one stands over");
            // (a chest-high cabinet: the eyes sink 7 cm with the blow, the view does not hop)
            for (float over = -0.5f; over < 0.2f; over += 0.01f) Assert.Less(HitRules.InTheWay(over + 0.01f) - HitRules.InTheWay(over), 0.09f);
        }

        [Test]
        public void AHandIsHeldOffItsOwnersEyes()
        {
            foreach (var palm in new[] { new Vector3(0f, 0f, 0.05f), new Vector3(0.02f, 0.08f, 0.03f), new Vector3(-0.1f, -0.1f, 0.1f) })
                Assert.AreEqual(HitRules.FromEyes, (palm + Vector3.forward * HitRules.OffEyes(palm)).magnitude, 1e-4f, "as far off as it is well seen");
            Assert.AreEqual(0f, HitRules.OffEyes(new Vector3(0.1f, -0.2f, 0.3f)), "far enough already");
            Assert.AreEqual(0f, HitRules.OffEyes(new Vector3(0.3f, 0f, 0.05f)), "beside the head");
            Assert.AreEqual(0f, HitRules.OffEyes(new Vector3(0.15f, 0.1f, -0.12f)), "a fist drawn back behind the ear");
            float was = HitRules.OffEyes(new Vector3(0.3f, 0f, 0.05f));
            for (float x = 0.3f; x > -0.3f; x -= 0.01f)
            {
                float off = HitRules.OffEyes(new Vector3(x, 0.03f, 0.05f));
                Assert.Less(Mathf.Abs(off - was), 0.08f, $"no leap as it comes across, at {x:0.00}");
                was = off;
            }
        }

        [Test]
        public void ABlowIsFollowedThroughBeforeThePlayerWalksOff()
        {
            Assert.IsTrue(HitRules.Follows(0f, s_Set));
            Assert.IsTrue(HitRules.Follows(s_Set.HoldTime + 0.1f, s_Set), "landed: the others have yet to see it");
            float ends = 0f;
            while (HitRules.Follows(ends, s_Set)) ends += 0.01f;
            Assert.Less(HitRules.Meets(HitRules.Phase(ends, s_Set)), 0.05f, "the limb is off the piece again: walking off tears nothing from it");
            Assert.Less(ends, s_Set.HoldTime + s_Set.RecoverTime / 2f, "and nobody is held for long");
        }

        [Test]
        public void TheViewGoesToTheBlowNoFurtherThanItMust()
        {
            Assert.AreEqual(0f, HitRules.LooksBy(20f, 30f), "in sight already");
            Assert.Greater(HitRules.LooksBy(0f, 50f), 0f, "down to it");
            Assert.Less(HitRules.LooksBy(60f, 0f), 0f, "up to it");
            float to = 50f, pitch = 0f;
            pitch += HitRules.LooksBy(pitch, to);
            Assert.AreEqual(0f, HitRules.LooksBy(pitch, to), 1e-4f, "there it rests");
            Assert.Less(pitch, to);
        }

        [Test]
        public void ThingsFlyOutOfTheFrontPastThePersonNotIntoThem()
        {
            var rng = new System.Random(5);
            var front = new Vector3(0f, 0f, -1f);
            var right = Vector3.Cross(Vector3.up, front);
            for (int i = 0; i < 100; i++)
            {
                float person = i % 2 == 0 ? 0.3f : -0.3f;
                var (speed, spin) = HitRules.Throw(front, person, covered: false, rng, s_Set);
                Assert.Greater(Vector3.Dot(speed, front), 0.8f, "out of it");
                Assert.Greater(speed.y, 0f, "and up");
                Assert.Less(Vector3.Dot(speed, right) * person, 0f, "to the side the person is not on");
                Assert.LessOrEqual(new Vector2(speed.x, speed.z).magnitude, s_Set.ThrowSpeed.y + 1e-3f);
                Assert.Greater(spin.magnitude, 0f);
                var (under, _) = HitRules.Throw(front, person, covered: true, rng, s_Set);
                Assert.Less(under.y, s_Set.ThrowUp.y * 0.5f, "under another drawer there is no room to fly up");
            }
        }

        [Test]
        public void TheDrawersOfAColumnStandAsAStair()
        {
            Assert.AreEqual(1f, StorageMath.Stair(0, 1), "alone: all the way");
            Assert.AreEqual(1f, StorageMath.Stair(0, 4), "the lowest: all the way");
            for (int under = 1; under < 4; under++)
                Assert.Less(StorageMath.Stair(under, 4), StorageMath.Stair(under - 1, 4) - 0.1f, "each a step less than the one under it");
            Assert.Greater(StorageMath.Stair(3, 4) * StorageMath.DrawerTravel, StorageMath.AjarGap, "the highest still open, not ajar");
        }

        [Test]
        public void APartKnockedOpenSpringsBackOffItsStopAndRests()
        {
            Assert.AreEqual(0f, StorageMath.Flung(0f), 1e-5f);
            Assert.AreEqual(1f, StorageMath.Flung(StorageMath.FlungBy), 1e-4f);
            Assert.AreEqual(1f, StorageMath.Flung(1f), 1e-4f);
            Assert.Less(StorageMath.Flung(0.8f), 0.95f, "back a little");
            for (float t = 0f; t <= 1f; t += 0.02f) Assert.That(StorageMath.Flung(t), Is.InRange(-1e-4f, 1f + 1e-4f), "never past its stop");
            Assert.Greater(StorageMath.Flung(0.15f), 0.4f, "it starts at once");
        }

        [Test]
        public void WhatFliesOutStartsBeforeTheFrontAsHighAsItLay()
        {
            var size = new Vector3(0.2f, 0.05f, 0.1f);
            var drawer = new Bounds(new Vector3(0f, 0.6f, -0.2f), new Vector3(0.5f, 0.2f, 0.42f));
            var (at, _) = StorageMath.ThrownFrom(size, drawer, Vector3.back, 0.46f, drawer: true);
            var (lay, _) = StorageMath.LootPose(size, drawer, Vector3.back, 0.46f, drawer: true);
            Assert.AreEqual(lay.y, at.y, 1e-4f);
            Assert.Less(at.z + size.z / 2f, drawer.min.z, "clear of the drawer's front");
            Assert.Greater(at.z + size.z / 2f, drawer.min.z - 0.1f, "but close to it");
            var door = new Bounds(new Vector3(0f, 0.97f, 0.245f), new Vector3(0.28f, 1.82f, 0.02f));
            var (out_, turn) = StorageMath.ThrownFrom(size, door, Vector3.forward, 0.46f, drawer: false);
            Assert.Greater(out_.z, door.max.z, "clear of the door's front");
            Assert.AreEqual(1f, Mathf.Abs((turn * Vector3.right).y), 1e-3f, "on end, as it stood");
        }
    }
}
