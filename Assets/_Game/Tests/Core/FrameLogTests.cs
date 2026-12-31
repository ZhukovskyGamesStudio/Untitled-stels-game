using NUnit.Framework;
using Stealth.Game;

namespace Stealth.Tests
{
    /// <summary>How even a run of frames was (<see cref="FrameLog"/>).</summary>
    public class FrameLogTests
    {
        [Test]
        public void TellsTheUsualTheRareAndTheLongestFrame()
        {
            var log = new FrameLog();
            for (int i = 0; i < 18; i++) log.Add(8f);
            log.Add(20f);
            log.Add(120f);
            Assert.AreEqual(8f, log.Within(0.5f));
            Assert.AreEqual(20f, log.Within(0.95f));
            Assert.AreEqual(120f, log.Within(1f));
            Assert.AreEqual(1, log.Stutters);
        }

        [Test]
        public void NoFramesAreNoStutter()
        {
            var log = new FrameLog();
            Assert.AreEqual(0f, log.Within(0.95f));
            Assert.AreEqual(0, log.Stutters);
        }
    }
}
