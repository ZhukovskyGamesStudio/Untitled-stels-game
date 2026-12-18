using NUnit.Framework;
using Stealth.UI;
using UnityEngine;

namespace Stealth.Tests
{
    public class UiMathTests
    {
        [Test]
        public void TheAilmentVeilIsSoftAndClearWhenWell()
        {
            Assert.AreEqual(0f, UiMath.AilmentVeil(0f, 0f, 0f, 1f).a, "well: nothing over the view");
            for (float now = 0f; now < 10f; now += 0.37f)
            {
                var all = UiMath.AilmentVeil(1f, 1f, 1f, now);
                Assert.LessOrEqual(all.a, UiMath.VeilMost + 1e-5f, "never hides the view");
                Assert.Greater(UiMath.AilmentVeil(1f, 0f, 0f, now).a, 0.2f, "deaf shows");
                Assert.Greater(UiMath.AilmentVeil(0f, 1f, 0f, now).a, 0.1f, "drugged shows");
                Assert.Greater(UiMath.AilmentVeil(0f, 0f, 1f, now).a, 0.2f, "limping shows");
            }
            Assert.Less(UiMath.AilmentVeil(0.2f, 0f, 0f, 0f).a, UiMath.AilmentVeil(1f, 0f, 0f, 0f).a, "weaker as it fades");
            Assert.AreEqual(1f, UiMath.Lasting(0, 10, 4f));
            Assert.AreEqual(0.5f, UiMath.Lasting(8, 10, 4f), 1e-5f);
            Assert.AreEqual(0f, UiMath.Lasting(10, 10, 4f));
        }

        [Test]
        public void ChoosesHighestPriorityPrompt()
        {
            var p = UiMath.Choose(new[]
            {
                new Prompt(10, "Tab", "item"),
                new Prompt(50, "E", "revive"),
                new Prompt(30, "F", "hatch"),
            });
            Assert.AreEqual("revive", p.Text);
        }

        [Test]
        public void IgnoresEmptyPromptsAndReturnsNothingWhenEmpty()
        {
            Assert.IsFalse(UiMath.Choose(new Prompt[0]).IsValid);
            Assert.AreEqual("a", UiMath.Choose(new[] { new Prompt(99, "", ""), new Prompt(1, "", "a") }).Text);
        }

        [Test]
        public void ScreenAngleQuadrants()
        {
            var cam = Vector3.zero;
            Assert.AreEqual(0f, UiMath.ScreenAngle(cam, Vector3.forward, new Vector3(0, 5, 10)), 0.01f);
            Assert.AreEqual(90f, UiMath.ScreenAngle(cam, Vector3.forward, Vector3.right), 0.01f);
            Assert.AreEqual(-90f, UiMath.ScreenAngle(cam, Vector3.forward, Vector3.left), 0.01f);
            Assert.AreEqual(180f, Mathf.Abs(UiMath.ScreenAngle(cam, Vector3.forward, Vector3.back)), 0.01f);
        }

        [Test]
        public void EdgeMarkerKeepsVisiblePointsAndClampsOthers()
        {
            var inside = UiMath.EdgeMarker(new Vector3(0.25f, 0.75f, 5f), 1000, 500, 40, out bool c1);
            Assert.IsFalse(c1);
            Assert.AreEqual(new Vector2(250, 125), inside);

            var right = UiMath.EdgeMarker(new Vector3(3f, 0.5f, 5f), 1000, 500, 40, out bool c2);
            Assert.IsTrue(c2);
            Assert.AreEqual(960f, right.x, 0.01f);
            Assert.AreEqual(250f, right.y, 0.01f);

            var behind = UiMath.EdgeMarker(new Vector3(0.6f, 0.5f, -2f), 1000, 500, 40, out bool c3);
            Assert.IsTrue(c3, "points behind the camera always go to the edge");
            Assert.Less(behind.x, 500f, "a point behind-right shows on the left side");
        }

        [Test]
        public void NoiseBarsMatchMovementModes()
        {
            Assert.AreEqual(0, UiMath.NoiseBars(0f));
            Assert.AreEqual(1, UiMath.NoiseBars(2f));   // crouch
            Assert.AreEqual(2, UiMath.NoiseBars(6f));   // walk
            Assert.AreEqual(3, UiMath.NoiseBars(13f));  // sprint
            Assert.AreEqual(3, UiMath.NoiseBars(9f));   // laughing in gas
        }

        [Test]
        public void MessageFadesInHoldsAndFadesOut()
        {
            Assert.AreEqual(0f, UiMath.MessageAlpha(-1f, 3f));
            Assert.AreEqual(0.5f, UiMath.MessageAlpha(0.125f, 3f), 1e-4f);
            Assert.AreEqual(1f, UiMath.MessageAlpha(1.5f, 3f));
            Assert.AreEqual(0.5f, UiMath.MessageAlpha(2.875f, 3f), 1e-4f);
            Assert.AreEqual(0f, UiMath.MessageAlpha(3.1f, 3f));
        }

        [Test]
        public void AScanDoesNotShowAsNearlyDetected()
        {
            Assert.IsFalse(UiMath.ShowSuspicionBar(0.99f, false, scanning: true), "no full bar");
            Assert.IsTrue(UiMath.ShowSuspicionBar(0.99f, false));
            Assert.AreEqual(0.5f, UiMath.ArcAwareness(0.99f, true), 1e-4f, "a steady arc halfway");
            Assert.AreEqual(0.9f, UiMath.ArcAwareness(0.9f, false), 1e-4f, "noticing: as it fills");
            Assert.AreEqual(0f, UiMath.ArcAwareness(0f, true), "not me: no arc");
        }

        [Test]
        public void RobotStateIcons()
        {
            Assert.AreEqual(0, UiMath.StateIcon(0f, false, false));
            Assert.AreEqual(1, UiMath.StateIcon(0.3f, false, false));
            Assert.AreEqual(2, UiMath.StateIcon(0f, true, false));
            Assert.AreEqual(3, UiMath.StateIcon(0.2f, false, true));
            Assert.AreEqual(3, UiMath.StateIcon(1f, false, false));
        }

        [Test]
        public void ScaleIsClamped()
        {
            Assert.AreEqual(1f, UiMath.Scale(720));
            Assert.AreEqual(1.5f, UiMath.Scale(1080));
            Assert.AreEqual(0.75f, UiMath.Scale(200));
            Assert.AreEqual(3f, UiMath.Scale(5000));
        }

        [Test]
        public void TheSuspicionBarShowsWhileItNoticesYouUntilTheChase()
        {
            Assert.IsFalse(UiMath.ShowSuspicionBar(0f, false));
            Assert.IsTrue(UiMath.ShowSuspicionBar(0.3f, false));
            Assert.IsTrue(UiMath.ShowSuspicionBar(1f, false), "full during the warning");
            Assert.IsFalse(UiMath.ShowSuspicionBar(1f, true), "chasing: just the \"!\"");
            var empty = UiMath.SuspicionColor(0f, false, 0f);
            var full = UiMath.SuspicionColor(1f, false, 0f);
            Assert.Greater(empty.g, full.g, "yellow fills towards orange");
            var detected = UiMath.SuspicionColor(1f, true, 0f);
            Assert.Greater(detected.r, 0.9f);
            Assert.Less(detected.g, 0.3f, "red once detected");
        }

        [Test]
        public void TheLightGemGoesFromShadowToLight()
        {
            Assert.AreEqual(0, UiMath.LightLevel(0f));
            Assert.AreEqual(1, UiMath.LightLevel(0.3f));
            Assert.AreEqual(2, UiMath.LightLevel(0.6f));
            Assert.AreEqual(3, UiMath.LightLevel(1f));
            Assert.AreEqual(4, UiMath.LightNames.Length);
        }
    }
}
