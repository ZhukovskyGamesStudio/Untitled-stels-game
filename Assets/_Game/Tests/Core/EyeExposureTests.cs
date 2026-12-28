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
                ToBright = g.EyeToBright, ToDark = g.EyeToDark, Glare = g.EyeGlare, GlareFar = g.EyeGlareFar,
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
        public void TheMoonFadesBesideBurningLamps()
        {
            var p = Policy();
            Assert.AreEqual(1f, EyeExposure.MoonIn(0f, p.Pivot, 0.15f), 1e-5f, "a dark room has all of it");
            Assert.AreEqual(1f, EyeExposure.MoonIn(p.Pivot * 0.1f, p.Pivot, 0.15f), 1e-5f);
            Assert.AreEqual(0.15f, EyeExposure.MoonIn(p.Pivot, p.Pivot, 0.15f), 1e-5f, "a lit one next to nothing");
            Assert.AreEqual(0.15f, EyeExposure.MoonIn(p.Pivot * 9f, p.Pivot, 0.15f), 1e-5f);
            Assert.AreEqual(1f, EyeExposure.MoonIn(1f, p.Pivot, 1f), 1e-5f, "the day's sun stays");
            float last = 1f;
            for (float level = 0f; level < p.Pivot * 2f; level += p.Pivot * 0.05f)
            {
                float now = EyeExposure.MoonIn(level, p.Pivot, 0.15f);
                Assert.LessOrEqual(now, last + 1e-6f, "never more in a lighter room");
                last = now;
            }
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
        public void ALitRoomInSightHoldsBackAnEyeUsedToTheDark()
        {
            var p = Policy();
            const float want = 1.8f, theirs = 0.35f;
            Assert.AreEqual(theirs + p.Glare, EyeExposure.InSight(want, theirs, 1f, p), 1e-5f, "seen from the dark it is brighter than from inside, by so much and no more");
            Assert.AreEqual(want, EyeExposure.InSight(want, theirs, 0f, p), 1e-5f, "not in sight: the eye is used to the dark");
            Assert.AreEqual(want, EyeExposure.InSight(want, theirs, EyeExposure.GlareFrom, p), 1e-5f, "a sliver of it changes nothing");
            float last = want;
            for (float share = 0f; share <= 0.1f; share += 0.002f)
            {
                float now = EyeExposure.InSight(want, theirs, share, p);
                Assert.LessOrEqual(now, last + 1e-5f, "the more of it is seen the less the picture brightens");
                Assert.Less(last - now, 0.15f, "with no jump");
                last = now;
            }
            Assert.AreEqual(-0.5f, EyeExposure.InSight(-0.5f, theirs, 1f, p), 1e-5f, "from a brighter room nothing changes");
            Assert.AreEqual(want, EyeExposure.InSight(want, want, 1f, p), 1e-5f, "another dark room is no glare");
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

        [Test]
        public void ABrighterRoomFarOffIsHeldAndTheEyesOwnIsNot()
        {
            var p = Policy();
            float own = EyeExposure.Target(p.Pivot / 8f, p), hall = EyeExposure.Target(p.Pivot * 2f, p);
            Assert.AreEqual(1f, EyeExposure.Held(own, own, p.GlareFar), 1e-5f, "the room the eye is used to");
            float held = EyeExposure.Held(own, hall, p.GlareFar);
            Assert.Less(held, 0.7f, "a lit hall from a dark corridor");
            Assert.AreEqual(hall + p.GlareFar, own + Log2(held), 1e-4f, "shown as from inside, and the glare over it");
            Assert.AreEqual(1f, EyeExposure.Held(0f, own, p.GlareFar), 1e-5f, "a darker room is not brightened");
        }

        [Test]
        public void TheDaylightOutsideIsNotBrightenedWithADimRoom()
        {
            var p = Policy();
            Assert.AreEqual(1f, EyeExposure.HeldOutdoors(0f, 0.4f, p.GlareFar, p), 1e-5f, "out there, or from a room as bright: as the style is exposed");
            Assert.AreEqual(-1f, Log2(EyeExposure.HeldOutdoors(1f, 0.4f, p.GlareFar, p)), 1e-4f, "from a dim room: the lift taken back");
            Assert.AreEqual(1f, EyeExposure.HeldOutdoors(1f, 0f, p.GlareFar, p), 1e-5f, "a dark night is seen better by an eye used to the dark");
        }
    }
}
