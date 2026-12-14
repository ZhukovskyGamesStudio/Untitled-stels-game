using NUnit.Framework;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A hand's shape as numbers (<see cref="HandShape"/>) and how it meets a surface (<see cref="HandContact"/>).</summary>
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

        /// <summary>A palm laid on a table lies on it, the fingers ahead; one laid on a wall the arm reaches straight at has its fingers up.</summary>
        [Test]
        public void APalmLiesOnTheSurface()
        {
            HandContact.Flat(Vector3.up, new Vector3(0f, -0.6f, 0.6f), Vector3.up, out var finger, out var palm);
            Assert.AreEqual(-1f, palm.y, 1e-5f);
            Assert.Greater(finger.z, 0.99f);
            HandContact.Flat(Vector3.back, Vector3.forward, Vector3.up, out finger, out palm);
            Assert.Greater(finger.y, 0.99f, "up the wall");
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
    }
}
