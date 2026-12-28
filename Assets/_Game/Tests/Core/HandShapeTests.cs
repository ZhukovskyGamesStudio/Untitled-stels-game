using NUnit.Framework;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A hand's shape as numbers (<see cref="HandShape"/>) and how it meets a surface (<see cref="HandContact"/>, <see cref="HandMotion.Hover"/>).</summary>
    public class HandShapeTests
    {
        /// <summary>A loose hand's fingers curl more from the index to the little one; a pointing hand's index stays out.</summary>
        [Test]
        public void ALooseHandCascadesAndAPointingOneHasItsIndexOut()
        {
            var r = HandShape.Relaxed;
            Assert.Less(r.Index, r.Middle);
            Assert.Less(r.Middle, r.Ring);
            Assert.Less(r.Ring, r.Little);
            var p = HandShape.Point;
            Assert.Less(p.Bend(1, 1), 10f, "the index straight");
            Assert.Greater(p.Bend(2, 1), 60f, "the middle finger tucked");
        }

        /// <summary>A fist bends the middle joint most; a hook keeps the knuckle straight and bends the outer joints.</summary>
        [Test]
        public void AFistAndAHookBendDifferentJoints()
        {
            var fist = HandShape.Fist;
            Assert.Greater(fist.Bend(2, 1), fist.Bend(2, 0));
            Assert.Greater(fist.Bend(2, 0), fist.Bend(2, 2));
            var hook = HandShape.Hooked;
            Assert.Less(Mathf.Abs(hook.Bend(2, 0)), 5f, "the knuckle straight");
            Assert.Greater(hook.Bend(2, 1), 50f);
        }

        /// <summary>A flat hand's knuckles go a touch back; a spread hand fans its fingers out from the middle one.</summary>
        [Test]
        public void AFlatHandFansOut()
        {
            var flat = HandShape.Flat;
            Assert.Less(flat.Bend(1, 0), 0f, "a touch over straight");
            Assert.Greater(flat.Fan(1), 0f, "the index towards the thumb");
            Assert.AreEqual(0f, flat.Fan(2));
            Assert.Less(flat.Fan(4), flat.Fan(3), "the little finger farthest out");
        }

        /// <summary>Half way between two shapes is half way in every number.</summary>
        [Test]
        public void ShapesBlend()
        {
            var half = HandShape.Lerp(HandShape.Flat, HandShape.Fist, 0.5f);
            Assert.AreEqual(0.5f, half.Index, 1e-5f);
            Assert.AreEqual((HandShape.Flat.Thumb + 1f) * 0.5f, half.Thumb, 1e-5f);
        }

        /// <summary>A finger pressing a button on a wall points into the wall, tilted the way the arm comes, the palm down.</summary>
        [Test]
        public void AFingerPressesIntoTheWall()
        {
            var normal = Vector3.back;                                   // the wall faces the person
            HandContact.Tip(normal, new Vector3(0f, -0.2f, 1f), Vector3.up, out var finger, out var palm);
            Assert.Less(Vector3.Dot(finger, normal), -0.8f);
            Assert.Less(palm.y, -0.8f, "the palm down");
            Assert.AreEqual(0f, Vector3.Dot(finger, palm), 1e-4f);
        }

        /// <summary>A palm laid on a table lies on it, the fingers ahead along the arm.</summary>
        [Test]
        public void APalmLiesOnTheSurface()
        {
            var approach = new Vector3(0f, -0.6f, 0.6f);
            float slant = HandContact.Slant(Vector3.up, approach, Vector3.up, Vector3.right, left: false);
            Assert.IsNaN(slant);
            HandContact.Flat(Vector3.up, approach, Vector3.up, slant, out var finger, out var palm);
            Assert.AreEqual(-1f, palm.y, 1e-5f);
            Assert.Greater(finger.z, 0.99f);
        }

        /// <summary>
        /// A palm pushing something upright: at the shoulder's height the fingers up it and a little in, at the waist's level inward,
        /// on a low place down — a wrist bent back that far, not a hand hanging from it with the fingers down at the waist. The left
        /// hand is the right one's mirror.
        /// </summary>
        [Test]
        public void APushingPalmLiesAsAWristLetsIt()
        {
            Vector3 Fingers(float drop, float aside, bool left)
            {
                var approach = new Vector3(aside, -drop, 0.36f); // (from the shoulder; the wall faces the person: its normal is back)
                HandContact.Flat(Vector3.back, approach, Vector3.up, HandContact.Slant(Vector3.back, approach, Vector3.up, Vector3.right, left), out var finger, out var palm);
                Assert.Less((palm - Vector3.forward).magnitude, 1e-4f, "the palm to the wall");
                Assert.AreEqual(0f, finger.z, 1e-4f, "the fingers on it");
                Assert.AreEqual(1f, finger.magnitude, 1e-4f);
                return finger;
            }
            Assert.Greater(Fingers(0f, 0f, false).y, 0.8f, "at the shoulder: up");
            Assert.Less(Fingers(0f, 0f, false).x, -0.3f, "...and in, a right hand's to the left");
            Assert.AreEqual(0f, Fingers(0.24f, 0f, false).y, 0.25f, "at the waist: level");
            Assert.Less(Fingers(0.24f, 0f, false).x, -0.9f);
            Assert.Less(Fingers(0.9f, 0f, false).y, -0.7f, "a low place: down");
            foreach (float aside in new[] { -0.15f, -0.1f, 0f, 0.1f, 0.15f })
                foreach (float drop in new[] { 0.22f, 0.28f, 0.35f })
                    Assert.That(Fingers(drop, aside, false).y, Is.InRange(-0.5f, 0.35f), $"at the waist, {aside:0.00} aside: about level, not hanging");
            foreach (float drop in new[] { 0f, 0.24f, 0.5f })
                foreach (float aside in new[] { -0.2f, 0f, 0.2f })
                    Assert.Less((Fingers(drop, aside, false) - Vector3.Scale(Fingers(drop, -aside, true), new Vector3(-1f, 1f, 1f))).magnitude, 1e-3f, "the left hand: the mirror");
            // (stepping aside or lower, the hand comes round, it does not flip)
            for (float aside = -0.4f; aside <= 0.4f; aside += 0.1f)
            {
                var was = Fingers(0f, aside, false);
                for (float drop = 0.01f; drop < 1f; drop += 0.01f)
                {
                    var now = Fingers(drop, aside, false);
                    Assert.Less(now.x, 0f, "never over the outer side");
                    Assert.Less(Vector3.Angle(was, now), 8f, $"{aside:0.0} aside, {drop:0.00} down");
                    was = now;
                }
            }
        }

        /// <summary>
        /// Inward is the person's, not the surface's: on a thigh one kneels on (it faces up and away) the fingers go down along it
        /// and to the other knee; on a leaf standing open edge-on to them, along the arm's way — and no jump as a leaf passes that.
        /// </summary>
        [Test]
        public void InwardIsThePersonsOwn()
        {
            Vector3 On(Vector3 normal, Vector3 approach, bool left)
            {
                HandContact.Flat(normal, approach, Vector3.up, HandContact.Slant(normal, approach, Vector3.up, Vector3.right, left), out var finger, out _);
                return finger;
            }
            var thigh = new Vector3(0f, Mathf.Sin(34f * Mathf.Deg2Rad), Mathf.Cos(34f * Mathf.Deg2Rad));
            var knee = Vector3.ProjectOnPlane(Vector3.down, thigh).normalized;
            var rests = On(thigh, new Vector3(0f, -0.6f, 0.15f), true);
            Assert.Greater(Vector3.Dot(rests, knee), 0.8f, "down the thigh");
            Assert.GreaterOrEqual(rests.x, 0f, "the left hand's not outward");
            // a cupboard's door hinged on the left, open at a right angle: its front looks to the left, the left hand on it
            var leaf = On(Vector3.left, new Vector3(0f, -0.9f, 0.4f), true);
            Assert.Greater(leaf.z, 0.5f, "ahead, as the arm goes");
            Assert.Less(leaf.y, 0f, "and down");
            foreach (bool left in new[] { false, true })
                for (float turn = -100f; turn < 100f; turn += 1f)
                {
                    Vector3 At(float t) => On(Quaternion.AngleAxis(t, Vector3.up) * Vector3.back, new Vector3(0.05f, -0.5f, 0.4f), left);
                    Assert.Less(Vector3.Angle(At(turn), At(turn + 1f)), 6f, $"{left} {turn}");
                }
        }

        /// <summary>A slant is kept as the thing turns under the hand: the fingers go round with it.</summary>
        [Test]
        public void APalmOnALeafTurnsWithIt()
        {
            float slant = HandContact.Slant(Vector3.back, new Vector3(0f, -0.2f, 0.4f), Vector3.up, Vector3.right, left: false);
            HandContact.Flat(Vector3.back, Vector3.forward, Vector3.up, slant, out var shut, out _);
            var turn = Quaternion.AngleAxis(50f, Vector3.up);
            HandContact.Flat(turn * Vector3.back, Vector3.forward, Vector3.up, slant, out var open, out var palm);
            Assert.Less((open - turn * shut).magnitude, 1e-4f);
            Assert.Less((palm - turn * Vector3.forward).magnitude, 1e-4f);
        }

        /// <summary>The hand turned so its own axes go where they should, and the wrist put so its contact point is on the place.</summary>
        [Test]
        public void TheTurnAndTheWristPutTheContactOnThePlace()
        {
            Vector3 fingerLocal = Vector3.up, palmLocal = Vector3.forward;
            var turn = HandContact.Turn(fingerLocal, palmLocal, Vector3.forward, Vector3.down);
            Assert.Less((turn * fingerLocal - Vector3.forward).magnitude, 1e-4f);
            Assert.Less((turn * palmLocal - Vector3.down).magnitude, 1e-4f);
            var point = new Vector3(0.2f, 1.3f, 0.5f);
            var contact = new Vector3(0f, 0.18f, 0.01f);
            var wrist = HandContact.Wrist(point, turn, contact);
            Assert.Less((wrist + turn * contact - point).magnitude, 1e-5f);
        }

        /// <summary>A way to a point on a wall aims off it first and comes in along its normal: never behind the wall on the way.</summary>
        [Test]
        public void AWayToASurfaceComesInAlongItsNormal()
        {
            var point = new Vector3(0.2f, 1.3f, 0.5f);
            var normal = Vector3.back;
            var from = new Vector3(0.3f, 1.0f, 0.1f);
            var path = HandMotion.Path.Start(from, Vector3.zero, point, 0.02f, normal * HandContact.Stand(HandContact.HoverTip, (point - from).magnitude));
            Assert.AreEqual(0f, HandMotion.Hover(0f));
            Assert.AreEqual(0f, HandMotion.Hover(1f));
            float most = 0f;
            for (float t = 0f; t <= path.Length; t += 0.01f)
            {
                path.Time = t;
                float off = Vector3.Dot(path.At - point, normal);
                Assert.GreaterOrEqual(off, -1e-4f, $"behind the wall at {t:0.00} s");
                if (path.Done > 0.85f) most = Mathf.Max(most, off);
            }
            Assert.Greater(most, 0.01f, "still off the wall as the closing move begins");
            path.Time = path.Length;
            Assert.Less((path.At - point).magnitude, 1e-5f);
        }

        /// <summary>The next key a few centimetres away is not reached over from high up.</summary>
        [Test]
        public void ANearKeyIsReachedLow()
        {
            Assert.AreEqual(HandContact.HoverTip, HandContact.Stand(HandContact.HoverTip, 0.5f));
            Assert.AreEqual(0.0125f, HandContact.Stand(HandContact.HoverTip, 0.025f), 1e-6f);
        }

        /// <summary>A tap goes in fast, holds, comes out, and is over in about a fifth of a second.</summary>
        [Test]
        public void ATapGoesInAndOut()
        {
            Assert.AreEqual(0f, HandContact.Tap(0f));
            Assert.AreEqual(1f, HandContact.Tap(HandContact.TapIn + HandContact.TapHold * 0.5f));
            Assert.AreEqual(0f, HandContact.Tap(HandContact.TapTime));
            Assert.Greater(HandContact.Tap(HandContact.TapIn * 0.5f), 0f);
            Assert.That(HandContact.TapTime, Is.InRange(0.15f, 0.3f));
        }

        /// <summary>A finger that would sink into a table lifts by the least turn; one already over it is left alone.</summary>
        [Test]
        public void AFingerKeepsOffTheTable()
        {
            // a finger along +z from a knuckle 1.5 cm over the table, its tip bent down into it
            var chain = new[] { new Vector3(0f, 0.015f, 0f), new Vector3(0f, 0.012f, 0.045f), new Vector3(0f, 0.0f, 0.07f), new Vector3(0f, -0.01f, 0.09f) };
            var hinge = Vector3.right;                   // (turning about +x brings +z down: towards the palm)
            float a = HandContact.Lift(chain, hinge, Vector3.zero, Vector3.up, 0.008f);
            Assert.Less(a, 0f, "turned up, away from the palm");
            var q = Quaternion.AngleAxis(a, hinge);
            for (int k = 1; k < chain.Length; k++)
                Assert.GreaterOrEqual((chain[0] + q * (chain[k] - chain[0])).y, 0.008f - 1e-3f);
            var high = new[] { new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0.05f, 0.05f) };
            Assert.AreEqual(0f, HandContact.Lift(high, hinge, Vector3.zero, Vector3.up, 0.008f));
        }

        /// <summary>A power dial is taken from below and from the hand's own side, the back of the hand to the eyes; the other hand is its mirror; it all goes round with the knob.</summary>
        [Test]
        public void ABigKnobIsTakenFromOnesOwnSide()
        {
            var outward = Vector3.forward;               // (who turns it looks along −z: their right is −x)
            KnobHold.Power.Place(outward, 0f, false, out var rim, out var finger, out var palm);
            Assert.AreEqual(1f, rim.magnitude, 1e-4f);
            Assert.AreEqual(0f, Vector3.Dot(finger, palm), 1e-4f);
            Assert.Greater(rim.y, 0f, "the index fingertip over the knob");
            Assert.Greater(rim.x, 0f, "...towards the left");
            Assert.Greater(finger.y, 0.5f, "the hand comes from below");
            Assert.Greater(finger.x, 0f, "...and from the right");
            Assert.Less(palm.z, -0.5f, "the palm to the panel");
            KnobHold.Power.Place(outward, 0f, true, out var rimLeft, out var fingerLeft, out _);
            Assert.AreEqual(0f, (new Vector3(-rim.x, rim.y, rim.z) - rimLeft).magnitude, 1e-4f);
            Assert.AreEqual(0f, (new Vector3(-finger.x, finger.y, finger.z) - fingerLeft).magnitude, 1e-4f);
            KnobHold.Power.Place(outward, 30f, false, out var turned, out _, out _);
            Assert.AreEqual(30f, Vector3.Angle(rim, turned), 1e-2f);
            Assert.AreEqual(KnobHold.Power.On.Curl(0), KnobHold.Power.OnFor(1f).Curl(0), 1e-5f);
            Assert.Greater(KnobHold.Power.OnFor(0.93f).Curl(0), KnobHold.Power.OnFor(1.07f).Curl(0), "a small hand's thumb folds more round the same knob");
        }

        /// <summary>A pinch lays the thumb on the index's pad, a pointing hand and a fist over the middle finger; a flat hand nowhere.</summary>
        [Test]
        public void TheThumbIsLaidWhereTheShapeWantsIt()
        {
            Assert.AreEqual(1f, HandShape.Pinch.Opposed);
            Assert.AreEqual(0f, HandShape.Pinch.ThumbOnMiddle);
            Assert.AreEqual(1f, HandShape.Point.ThumbOnMiddle);
            Assert.AreEqual(1f, HandShape.Fist.ThumbOnMiddle);
            Assert.AreEqual(0f, HandShape.Flat.Opposed);
        }
    }
}
