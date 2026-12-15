using NUnit.Framework;
using Stealth.Audio;

namespace Stealth.Tests
{
    /// <summary>A motor heard only while its robot moves (<see cref="AudioRules.MovingLoop"/>: the nurse's wheel).</summary>
    public class MovingLoopTests
    {
        [Test]
        public void StandingStillIsSilent()
        {
            Assert.AreEqual(0f, AudioRules.MovingLoop(0f, 3f).volume);
        }

        [Test]
        public void FasterIsLouderAndHigherUpToFullSpeed()
        {
            var slow = AudioRules.MovingLoop(1f, 3f);
            var fast = AudioRules.MovingLoop(2f, 3f);
            var full = AudioRules.MovingLoop(3f, 3f);
            var over = AudioRules.MovingLoop(6f, 3f);
            Assert.Less(slow.volume, fast.volume);
            Assert.Less(slow.pitch, fast.pitch);
            Assert.AreEqual(1f, full.volume, 1e-5f);
            Assert.AreEqual(full.volume, over.volume);
            Assert.AreEqual(full.pitch, over.pitch);
        }

        [Test]
        public void NoFullSpeedIsSilent()
        {
            Assert.AreEqual(0f, AudioRules.MovingLoop(2f, 0f).volume);
        }
    }
}
