using NUnit.Framework;
using Stealth.Audio;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The haunted ears after the nurse's bed (<see cref="HauntRules"/>).</summary>
    public class HauntRulesTests
    {
        [Test]
        public void TheHauntingComesOnHoldsAndGoes()
        {
            var s = new AilmentSettings();
            double until = 1000 + s.HauntTime;
            Assert.AreEqual(0f, HauntRules.Strength(1000, until, s), 1e-4f, "it begins at nothing");
            Assert.AreEqual(1f, HauntRules.Strength(1000 + s.HauntTime / 2, until, s), 1e-4f, "the middle is all of it");
            Assert.Less(HauntRules.Strength(until - 0.5, until, s), 0.2f, "it is nearly gone at the end");
            Assert.AreEqual(0f, HauntRules.Strength(until + 1, until, s), "and over after it");
            Assert.AreEqual(0f, HauntRules.Strength(5, 0, s), "never haunted");
            Assert.AreEqual(HauntRules.Clear, HauntRules.Cutoff(0f, s), 1f, "clear ears hear everything");
            Assert.AreEqual(s.HauntMuffle, HauntRules.Cutoff(1f, s), 1f, "haunted ones hear the world dull");
            float half = HauntRules.Cutoff(0.5f, s);
            Assert.AreEqual(Mathf.Sqrt(HauntRules.Clear * s.HauntMuffle), half, 5f, "halfway to the ear is halfway in octaves");
        }

        [Test]
        public void ItHearsAllKindsNeverOneTwiceRunningFromRoundThePlayer()
        {
            var s = new AilmentSettings();
            var rng = new System.Random(5);
            var last = HauntKind.Breath;
            var seen = new int[5];
            for (int i = 0; i < 400; i++)
            {
                var k = HauntRules.Pick(rng, last);
                Assert.AreNotEqual(last, k, "the same thing twice running");
                seen[(int)k]++;
                last = k;
                var at = HauntRules.Offset(rng, k, s);
                float d = new Vector2(at.x, at.z).magnitude;
                Assert.That(d, Is.InRange(s.HauntNear - 0.01f, s.HauntFar + 0.01f), "from round the player");
                if (k == HauntKind.Whisper) Assert.LessOrEqual(d, s.HauntNear + 0.51f, "a whisper is close to the ear");
                float wait = HauntRules.NextDelay(rng, s);
                Assert.That(wait, Is.InRange(s.HauntEveryMin, s.HauntEveryMax));
            }
            for (int k = 0; k < seen.Length; k++) Assert.Greater(seen[k], 10, $"{(HauntKind)k} is heard too");
            Assert.Greater(seen[(int)HauntKind.Whisper], seen[(int)HauntKind.Breath], "whispers more often than a breath");
        }
    }
}
