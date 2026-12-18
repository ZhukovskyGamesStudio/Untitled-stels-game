using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Player;

namespace Stealth.Tests
{
    /// <summary>The HUD's status row: every condition has its place, traumas first, nothing while knocked out.</summary>
    public class StatusRulesTests
    {
        [Test]
        public void TraumasComeFirstThenWhatWearsOff()
        {
            var into = new List<Condition>();
            var s = new ConditionState { Traumas = Trauma.Lungs | Trauma.Legs, Dizzy = true, Coffee = true };
            StatusRules.Active(s, false, into);
            CollectionAssert.AreEqual(new[] { Condition.Legs, Condition.Lungs, Condition.Coffee, Condition.Dizzy }, into);
            Assert.IsTrue(StatusRules.Lasting(Condition.Legs));
            Assert.IsFalse(StatusRules.Lasting(Condition.Dizzy));
        }

        [Test]
        public void EveryConditionShowsAndNoneWhileDowned()
        {
            var all = new ConditionState
            {
                Traumas = Trauma.Legs | Trauma.Lungs, Stunned = true, Netted = true, Gas = true, Coffee = true, Espresso = true,
                TiredArms = true, Muddle = true, Dizzy = true, Backwards = true, Haunted = true, Colours = true,
            };
            var into = new List<Condition>();
            StatusRules.Active(all, false, into);
            Assert.AreEqual(StatusRules.Kinds, into.Count, "each condition once, in its order");
            for (int i = 0; i < into.Count; i++) Assert.AreEqual((Condition)i, into[i]);
            StatusRules.Active(all, true, into);
            Assert.IsEmpty(into, "knocked out: the row is empty");
        }

        [Test]
        public void AGaugeLightsItsShare()
        {
            Assert.AreEqual(0, Stealth.UI.HudRules.LitCells(0f, 8));
            Assert.AreEqual(1, Stealth.UI.HudRules.LitCells(0.01f, 8), "a faint share still lights one");
            Assert.AreEqual(4, Stealth.UI.HudRules.LitCells(0.5f, 8));
            Assert.AreEqual(8, Stealth.UI.HudRules.LitCells(2f, 8));
            Assert.AreEqual(0, Stealth.UI.HudRules.LitCells(float.NaN, 8));
            Assert.AreEqual(0, Stealth.UI.HudRules.LitCells(1f, 0));
        }
    }
}
