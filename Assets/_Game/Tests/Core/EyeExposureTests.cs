using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The eye's exposure per room: a part of a room's difference in light is cancelled, never all of it.</summary>
    public class EyeExposureTests
    {
        static EyeExposure.Policy Policy()
        {
            var g = new StyleGrade();
            return new EyeExposure.Policy
            {
                Pivot = g.EyePivot, Compression = g.EyeCompression, Up = g.EyeAdapt, Down = g.EyeStopDown,
                ToBright = g.EyeToBright, ToDark = g.EyeToDark,
            };
        }

        static float Log2(float x) => Mathf.Log(x, 2f);

        [Test]
        public void ARoomAtThePivotIsShownAsTheStyleIsExposed()
        {
            var p = Policy();
            Assert.AreEqual(0f, EyeExposure.Target(p.Pivot, p), 1e-5f);
        }

        [Test]
        public void ADarkerRoomBrightensButStillRendersDarker()
        {
            var p = Policy();
            float dim = p.Pivot / 4f; // (two stops under)
            float lift = EyeExposure.Target(dim, p);
            Assert.Greater(lift, 0f, "the eye gets used to a dim room");
            Assert.Less(lift, 2f, "it does not cancel the whole difference");
            float shown = Log2(dim / p.Pivot) + lift;
            Assert.Less(shown, -0.4f, "the dim room still renders darker than the pivot room");
            // (the darker room is never shown brighter than a lighter one)
            Assert.Less(Log2(p.Pivot / 8f / p.Pivot) + EyeExposure.Target(p.Pivot / 8f, p), shown);
        }

        [Test]
        public void ABrighterRoomDarkensButStillRendersBrighter()
        {
            var p = Policy();
            float bright = p.Pivot * 2f;
            float drop = EyeExposure.Target(bright, p);
            Assert.Less(drop, 0f, "the eye gets used to a bright room");
            Assert.Greater(Log2(bright / p.Pivot) + drop, 0.2f, "the bright room still renders brighter");
        }

        [Test]
        public void TheClampHoldsBothWays()
        {
            var p = Policy();
            Assert.AreEqual(p.Up, EyeExposure.Target(0f, p), 1e-5f, "a black room lifts by the clamp, no further");
            Assert.AreEqual(-p.Down, EyeExposure.Target(p.Pivot * 1000f, p), 1e-5f);
            p.Up = p.Down = 0f;
            Assert.AreEqual(0f, EyeExposure.Target(p.Pivot / 10f, p), 1e-5f, "no adaptation: nothing moves");
        }

        [Test]
        public void TheEyeFollowsIntoABrightRoomFasterThanIntoADarkOne()
        {
            var p = Policy();
            float intoBright = 0f, intoDark = 0f;
            for (int i = 0; i < 30; i++) // (half a second at 60 fps)
            {
                intoBright = EyeExposure.Step(intoBright, -1f, 1f / 60f, p);
                intoDark = EyeExposure.Step(intoDark, 1f, 1f / 60f, p);
            }
            Assert.Greater(-intoBright, intoDark * 2f);
            float settled = 0f;
            for (int i = 0; i < 60 * 30; i++) settled = EyeExposure.Step(settled, 1f, 1f / 60f, p);
            Assert.AreEqual(1f, settled, 1e-4f, "it arrives");
        }

        [Test]
        public void ARoomLitByItsOwnLampsBrightensOnlyALittle()
        {
            var p = Policy();
            float dim = p.Pivot / 8f; // (a hall lit in pools: its mean reads three stops under the pivot)
            p.Up = EyeExposure.UpFor(true, 1.8f, 0.35f);
            float lit = EyeExposure.Target(dim, p);
            p.Up = EyeExposure.UpFor(false, 1.8f, 0.35f);
            float dark = EyeExposure.Target(dim, p);
            Assert.AreEqual(0.35f, lit, 1e-5f, "its pools and the dark between them stay as the lamps make them");
            Assert.Greater(dark, 1f, "a room without lamps of its own: the eye gets used to the dark");
            Assert.AreEqual(0.2f, EyeExposure.UpFor(true, 0.2f, 0.35f), 1e-6f, "never more than the dark room's lift");
        }
    }
}
