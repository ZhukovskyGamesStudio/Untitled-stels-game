using NUnit.Framework;
using Stealth.Player;

namespace Stealth.Tests
{
    /// <summary>What hurts the legs and the lungs, what cures them, what they do (TraumaRules).</summary>
    public class TraumaTests
    {
        [Test]
        public void AFallHurtsTheLegsUnlessBootsAreOn()
        {
            Assert.AreEqual(Trauma.Legs, TraumaRules.AfterFall(Trauma.None, boots: false));
            Assert.AreEqual(Trauma.None, TraumaRules.AfterFall(Trauma.None, boots: true));
            Assert.AreEqual(Trauma.Legs | Trauma.Lungs, TraumaRules.AfterFall(Trauma.Lungs, boots: false), "a trauma adds to the others");
        }

        [Test]
        public void TheGasHurtsTheLungsUnlessAGasMaskIsOn()
        {
            Assert.AreEqual(Trauma.Lungs, TraumaRules.AfterGas(Trauma.None, mask: false));
            Assert.AreEqual(Trauma.Legs, TraumaRules.AfterGas(Trauma.Legs, mask: true));
        }

        [Test]
        public void AMedkitCuresEverythingABandageOneTrauma()
        {
            var both = Trauma.Legs | Trauma.Lungs;
            Assert.AreEqual(Trauma.None, TraumaRules.Heal(both, Cure.All));
            Assert.AreEqual(Trauma.Lungs, TraumaRules.Heal(both, Cure.One), "the legs first, in TraumaRules.All's order");
            Assert.AreEqual(Trauma.None, TraumaRules.Heal(Trauma.Lungs, Cure.One));
            Assert.AreEqual(Trauma.None, TraumaRules.Heal(Trauma.None, Cure.One));
            Assert.AreEqual(2, TraumaRules.Count(both));
        }

        [Test]
        public void HurtLegsSlowTheStepAndNothingElseDoes()
        {
            var s = new TraumaSettings();
            Assert.AreEqual(s.LegSpeed, TraumaRules.SpeedScale(Trauma.Legs, s));
            Assert.AreEqual(1f, TraumaRules.SpeedScale(Trauma.Lungs, s));
            Assert.Less(s.LegSpeed, 1f);
        }

        [Test]
        public void HurtLungsCoughAboutAsOftenAsSetTheSameOnEveryPeer()
        {
            var s = new TraumaSettings { CoughEvery = 15f, CoughJitter = 5f };
            int coughs = 0;
            double last = double.NaN, shortest = double.MaxValue;
            for (double t = 0; t < 600; t += 0.05)
            {
                if (!TraumaRules.Coughs(7, t, t + 0.05, s)) continue;
                coughs++;
                if (!double.IsNaN(last)) shortest = System.Math.Min(shortest, t - last);
                last = t;
            }
            Assert.AreEqual(40, coughs, 1, "600 s at one cough per 15 s on average");
            Assert.GreaterOrEqual(shortest, 15 - 2 * 5 - 0.1, "never closer than the average less twice the jitter");
            Assert.AreEqual(TraumaRules.Coughs(7, 100, 130, s), TraumaRules.Coughs(7, 100, 130, s), "the same seed and time: the same answer");
            Assert.IsFalse(TraumaRules.Coughs(7, 50, 50, s), "an empty span holds no cough");
            Assert.DoesNotThrow(() => TraumaRules.Coughs(7, 0, 1e9, s), "a long gap (a hitch, the first frame) is checked over its last stretch only");
        }
    }
}
