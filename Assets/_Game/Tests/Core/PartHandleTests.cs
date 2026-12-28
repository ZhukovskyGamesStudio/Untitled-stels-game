using NUnit.Framework;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Where a hand takes a drawer or a door of furniture, and how far its person may step up to it (<see cref="PartHandle"/>).</summary>
    public class PartHandleTests
    {
        static readonly Vector3 s_Out = Vector3.forward, s_Side = Vector3.right;
        const float Level = 1.05f;

        static Bounds Drawer => new(new Vector3(0f, 0.7f, 0f), new Vector3(0.6f, 0.2f, 0.02f));
        static Bounds Door => new(new Vector3(0f, 1f, 0f), new Vector3(0.4f, 1.8f, 0.02f));

        [TestCase("AccentHandleDoor2", true)]
        [TestCase("TrimPullDrawer0", true)]
        [TestCase("AccentGlassDoor1", false)]
        [TestCase("BodyDrawer0", false)]
        public void AHandleIsKnownByItsName(string name, bool handle) => Assert.AreEqual(handle, PartHandle.Is(name));

        [Test]
        public void ADrawerIsPulledByItsHandleAndPushedShutOnIt()
        {
            var bar = new Bounds(new Vector3(0f, 0.74f, 0.04f), new Vector3(0.2f, 0.014f, 0.03f));
            var take = PartHandle.Take(PartMotion.Drawer, Drawer, bar, s_Out, s_Side, false, Level);
            Assert.AreEqual(HandJob.Lever, take.Job);
            Assert.AreEqual(s_Side, take.Along, "the handle lies");
            Assert.AreEqual(0.007f, take.Radius, 1e-5f, "as thick as it is");
            Assert.AreEqual(0.74f, take.Point.y, 1e-5f);
            Assert.AreEqual(0.055f - 0.007f, take.Point.z, 1e-5f, "round the bar, not round its posts");
            var push = PartHandle.Push(PartMotion.Drawer, Drawer, bar, s_Out, s_Side, false, Level);
            Assert.AreEqual(HandJob.Shove, push.Job);
            Assert.AreEqual(0.055f, push.Point.z, 1e-5f, "the palm on what stands out farthest");
        }

        static Bounds Box(float x, float y, float z, float w, float h, float d) => new(new Vector3(x, y, z), new Vector3(w, h, d));

        [Test]
        public void OfAllThatIsOnADoorTheHandleItselfIsTaken()
        {
            // a locker's: the plate behind the lever, the lever, the number plate half a metre over it (kitchen.py)
            var lever = Box(0.15f, 1.03f, 0.024f, 0.022f, 0.09f, 0.03f);
            Assert.AreEqual(lever, PartHandle.Bar(new[] { Box(0.15f, 1.05f, 0.012f, 0.034f, 0.16f, 0.008f), lever, Box(0f, 1.62f, 0.011f, 0.08f, 0.045f, 0.005f) }, 0.01f, s_Out, s_Side));
            // a fridge's: the bar, its posts, the maker's badge
            var bar = Box(-0.27f, 1.43f, 0.044f, 0.03f, 0.28f, 0.016f);
            Assert.AreEqual(bar, PartHandle.Bar(new[] { Box(-0.27f, 1.34f, 0.027f, 0.022f, 0.022f, 0.04f), bar, Box(0.22f, 1.72f, 0.012f, 0.075f, 0.02f, 0.006f) }, 0.01f, s_Out, s_Side));
            Bounds cup = Box(0f, 1f, 0.005f, 0.04f, 0.14f, 0.01f), screw = Box(0f, 1.1f, 0.009f, 0.01f, 0.01f, 0.002f);
            Assert.AreEqual(cup, PartHandle.Bar(new[] { screw, cup }, 0.01f, s_Out, s_Side), "a pocket pull sunk into the front");
            Assert.IsNull(PartHandle.Bar(new Bounds[0], 0f, s_Out, s_Side));
        }

        [Test]
        public void InADoorsOwnMeshOnlyWhatIsHeldOffItIsItsHandle()
        {
            Bounds pull = Box(0.15f, 1f, 0.04f, 0.018f, 0.16f, 0.018f), strip = Box(0f, 1f, 0.018f, 0.05f, 1.7f, 0.02f), glass = Box(0f, 1f, 0.05f, 0.3f, 1f, 0.01f);
            Assert.AreEqual(pull, PartHandle.BuiltIn(new[] { Door, strip, glass, pull }, 0.01f, s_Out, s_Side));
            Bounds sunk = Box(0.15f, 1f, 0.015f, 0.02f, 0.16f, 0.025f), label = Box(0f, 1.3f, 0.012f, 0.1f, 0.04f, 0.006f);
            Assert.AreEqual(sunk, PartHandle.BuiltIn(new[] { Door, label, glass, sunk }, 0.01f, s_Out, s_Side), "none is held off it: the one that stands out");
            Assert.IsNull(PartHandle.BuiltIn(new[] { Door, label, glass }, 0.01f, s_Out, s_Side), "a label on the door and a pane before it are no handles");
        }

        [Test]
        public void AMeshFallsIntoItsSeparatePieces()
        {
            // two triangles that share an edge by twins of its corners, and one apart
            var corners = new[] { new Vector3(0f, 0f), new Vector3(1f, 0f), new Vector3(0f, 1f), new Vector3(1f, 0f), new Vector3(1f, 1f), new Vector3(0f, 1f), new Vector3(3f, 0f), new Vector3(4f, 0f), new Vector3(3f, 2f) };
            var pieces = PartHandle.Pieces(corners, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 });
            Assert.AreEqual(2, pieces.Count);
            Assert.AreEqual(new Vector3(1f, 1f), pieces[0].size);
            Assert.AreEqual(new Vector3(1f, 2f), pieces[1].size);
        }

        [Test]
        public void WithoutAHandleItIsTakenByItsFreeEdge()
        {
            Assert.AreEqual(0.8f, PartHandle.Take(PartMotion.Drawer, Drawer, null, s_Out, s_Side, false, Level).Point.y, 0.02f, "a drawer by the top of its front");
            foreach (bool right in new[] { false, true })
            {
                var take = PartHandle.Take(PartMotion.Door, Door, null, s_Out, s_Side, right, Level);
                Assert.AreEqual(right ? -0.2f : 0.2f, take.Point.x, 0.02f, "a door by the edge away from its hinge");
                Assert.AreEqual(Vector3.up, take.Along);
                Assert.AreEqual(Level, take.Point.y, 1e-5f, "as high as a hand is");
                var push = PartHandle.Push(PartMotion.Door, Door, null, s_Out, s_Side, right, Level);
                Assert.AreEqual(right ? -1f : 1f, Mathf.Sign(push.Point.x), "pushed shut near the same edge");
            }
            Assert.AreEqual(0.6f, PartHandle.Take(PartMotion.Sash, Drawer, null, s_Out, s_Side, false, Level).Point.y, 0.02f, "a glass that slides up by its lower edge");
        }

        [TestCase(0.2f)]
        [TestCase(1.05f)]
        [TestCase(3f)]
        public void AnUprightHandleIsTakenOnItsLength(float level)
        {
            var bar = new Bounds(new Vector3(0.15f, 0.9f, 0.03f), new Vector3(0.012f, 0.5f, 0.03f));
            var take = PartHandle.Take(PartMotion.Door, Door, bar, s_Out, s_Side, false, level);
            Assert.AreEqual(Vector3.up, take.Along);
            Assert.That(take.Point.y, Is.InRange(0.65f + 0.05f, 1.15f - 0.05f), "off its ends");
        }

        [Test]
        public void TurnedFurnitureIsTakenTheSame()
        {
            var turned = new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(0.02f, 0.2f, 0.6f));
            var take = PartHandle.Take(PartMotion.Drawer, turned, null, Vector3.left, Vector3.forward, false, Level);
            Assert.AreEqual(-0.01f, take.Point.x, 0.012f, "on its front, which looks to −X");
            Assert.AreEqual(0f, take.Point.z, 1e-5f, "in its middle");
        }

        [Test]
        public void AStepUpLeavesRoomForWhatComesOut()
        {
            var step = Vector3.back * 0.6f;
            Assert.AreEqual(step, PartHandle.StepClear(step, s_Out, 1.5f, 0.3f), "room enough");
            Assert.AreEqual(-0.42f, PartHandle.StepClear(step, s_Out, 1f, 0.3f).z, 1e-4f, "up to where the drawer will stand and the body before it");
            Assert.AreEqual(0f, PartHandle.StepClear(step, s_Out, 0.4f, 0.3f).z, 1e-4f, "none, too near already: no step back either");
            var aside = PartHandle.StepClear(new Vector3(0.3f, 0f, -0.6f), s_Out, 0.4f, 0.3f);
            Assert.AreEqual(0.3f, aside.x, 1e-4f, "to its side as far as asked");
        }

        [Test]
        public void WhoKnockedAPieceOpenStepsBackOutOfWhatComesOut()
        {
            float back = PartHandle.StepBack(0.5f, 0.38f);
            Assert.That(back, Is.InRange(0.12f, 0.2f), "a body's room before a drawer all the way out");
            Assert.AreEqual(0f, PartHandle.StepBack(0.5f + back, 0.38f), 1e-4f, "and there it stays");
            Assert.AreEqual(0f, PartHandle.StepBack(0.78f, 0.38f), "far enough already");
            Assert.Less(PartHandle.StepBack(0.36f, 0.9f), 0.4f, "a step, not a walk");
        }
    }
}
