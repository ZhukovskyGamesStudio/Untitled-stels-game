using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The spider's sewing machine (<see cref="SpiderStitch"/>): its needle goes as it goes, and warns of the leap.</summary>
    public class SpiderStitchTests
    {
        const float Dt = 1f / 60f;

        static int Run(SpiderStitch s, StitchMotion m, float seconds, System.Action each = null)
        {
            int n = 0;
            for (float t = 0f; t < seconds; t += Dt)
            {
                n += s.Step(m, Dt);
                each?.Invoke();
            }
            return n;
        }

        [Test]
        public void TheFasterItGoesTheFasterItStitchesAndStandingItDoesNot()
        {
            var s = new SpiderStitch();
            Assert.AreEqual(0, Run(s, new StitchMotion(), 3f), "standing");
            int crawling = Run(s, new StitchMotion { Speed = 1.3f }, 3f);
            Assert.That(crawling, Is.InRange(4, 7), "crawling: slowly");
            int rushing = Run(s, new StitchMotion { Speed = 6f }, 3f);
            Assert.Greater(rushing, crawling * 5, "rushing: a chatter");
            Assert.Less(SpiderStitch.RateAt(6f), 18f, "each stitch is still seen at 60 frames a second");
        }

        [Test]
        public void StandingItWaitsWithItsNeedleUpAndSwitchedOffItRunsDown()
        {
            var s = new SpiderStitch();
            Run(s, new StitchMotion { Speed = 1.3f }, 1.37f);
            Run(s, new StitchMotion(), 2f);
            Assert.AreEqual(SpiderStitch.High, s.Needle, 1e-4f);
            float wheel = s.Wheel;
            Run(s, new StitchMotion(), 1f);
            Assert.AreEqual(wheel, s.Wheel, "nothing moves standing");
            Run(s, new StitchMotion { Speed = 6f }, 2f);
            Run(s, new StitchMotion { Speed = 6f, Off = true }, 4f);
            Assert.AreEqual(0f, s.Rate);
            Assert.AreEqual(0f, s.Shift, 1e-5f);
        }

        [Test]
        public void GatheredItsNeedleFreezesUpAndInTheLeapItStabsDown()
        {
            var s = new SpiderStitch();
            Run(s, new StitchMotion { Speed = 6f }, 1.11f);
            Run(s, new StitchMotion { Coiled = true }, 0.12f);
            Assert.AreEqual(0, Run(s, new StitchMotion { Coiled = true }, 0.28f, () => Assert.AreEqual(SpiderStitch.High, s.Needle, 1e-4f, "held up through the windup")));
            Run(s, new StitchMotion { Speed = 5f, Leaps = true }, 0.08f);
            Run(s, new StitchMotion { Speed = 5f, Leaps = true }, 0.5f, () => Assert.AreEqual(SpiderStitch.Low, s.Needle, 1e-4f, "down all the way through the leap"));
        }

        [Test]
        public void ItNeverLeavesTheLimitsItsModelWasCheckedFor()
        {
            var s = new SpiderStitch();
            var rng = new System.Random(4);
            for (int i = 0; i < 300; i++)
                Run(s, new StitchMotion { Speed = 7f * (float)rng.NextDouble(), Coiled = rng.Next(5) == 0, Leaps = rng.Next(6) == 0, Off = rng.Next(8) == 0 }, 0.15f, () =>
                {
                    Assert.That(s.Needle, Is.InRange(SpiderStitch.Low - 1e-5f, SpiderStitch.High + 1e-5f));
                    Assert.That(s.Lever, Is.InRange(SpiderStitch.LeverLow - 1e-5f, SpiderStitch.LeverHigh + 1e-5f));
                    Assert.LessOrEqual(Mathf.Abs(s.Shift), SpiderStitch.MaxShift + 1e-6f);
                    Assert.LessOrEqual(Mathf.Abs(s.Tip), SpiderStitch.MaxTip + 1e-6f);
                });
        }

        [Test]
        public void EachPlaceHasItsOwnWebs()
        {
            for (int roll = 0; roll < SpiderWebs.Sheets; roll++)
            {
                Assert.AreEqual(roll, SpiderWebs.Variant(SpiderWebs.Place.Across, roll));
                Assert.AreEqual(3, SpiderWebs.Variant(SpiderWebs.Place.Wall, roll));
                Assert.AreEqual(4, SpiderWebs.Variant(SpiderWebs.Place.Ceiling, roll));
            }
        }
    }
}
