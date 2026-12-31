using NUnit.Framework;
using Stealth.Level;

namespace Stealth.Tests
{
    /// <summary>The work a frame gives the graphics card (<see cref="CardShare"/>).</summary>
    public class CardShareTests
    {
        const double Wanted = 22.0;
        const long Least = 1_000_000, First = 2_000_000, Most = 16_000_000;

        static CardShare Share() => new(Least, First, Most);

        /// <summary>
        /// Frames of a card that does <paramref name="speed"/> units a millisecond, a frame after they were asked for, beside a
        /// game that takes it <paramref name="game"/> ms; with <paramref name="vsync"/> a frame lasts whole refreshes of that many ms.
        /// </summary>
        static (int frames, double seconds, double longest, double missed) Do(CardShare share, long work, double speed, double game, double vsync = 0.0)
        {
            long before = share.Now;
            int frames = 0, missed = 0;
            double longest = 0.0, all = 0.0;
            while (work > 0 && frames < 100000)
            {
                double ms = game + before / speed;
                if (vsync > 0.0) ms = System.Math.Ceiling(ms / vsync) * vsync;
                longest = System.Math.Max(longest, ms);
                all += ms;
                if (ms > Wanted) missed++;
                before = share.Now;
                share.Took(ms, Wanted);
                work -= share.Now;
                frames++;
            }
            return (frames, all / 1000.0, longest, missed / (double)frames);
        }

        [Test]
        public void AFastCardIsGivenMoreAndNoFrameGetsMuchLongerThanWanted()
        {
            var (_, seconds, longest, _) = Do(Share(), 2_500_000_000, 400_000, 7.0);
            Assert.Less(seconds, 13.0, "a fixed million a frame took 36 s");
            Assert.Less(longest, Wanted * 1.4);
        }

        [TestCase(200_000)]
        [TestCase(400_000)]
        public void WithVSyncFewFramesAreMissed(int speed)
        {
            var (_, _, longest, missed) = Do(Share(), 2_500_000_000, speed, 6.0, 1000.0 / 60.0);
            Assert.Less(missed, 0.2, "not a judder for the whole drive");
            Assert.Less(longest, 34.0, "one refresh missed, never two");
        }

        [Test]
        public void ASlowCardGoesDownToTheLeast()
        {
            var share = Share();
            Do(share, 200_000_000, 50_000, 12.0);
            Assert.AreEqual(Least, share.Now);
        }

        [Test]
        public void OneLongFrameTakesHalfAtTheMostAndItComesBack()
        {
            var share = Share();
            for (int i = 0; i < 40; i++) share.Took(8.0, Wanted);
            Assert.AreEqual(Most, share.Now, "never over the most");
            share.Took(900.0, Wanted);
            Assert.AreEqual(Most / 2, share.Now);
            for (int i = 0; i < CardShare.Queued; i++) share.Took(900.0, Wanted);
            Assert.AreEqual(Most / 2, share.Now, "the frames the card had already tell nothing");
            for (int i = 0; i < 25; i++) share.Took(8.0, Wanted);
            Assert.AreEqual(Most, share.Now);
        }

        [Test]
        public void AFrameAsLongAsWantedChangesNothing()
        {
            var share = Share();
            share.Took(1.0, Wanted);
            long now = share.Now;
            share.Took(Wanted, Wanted);
            Assert.AreEqual(now, share.Now);
            share.Restart();
            Assert.AreEqual(First, share.Now);
        }
    }
}
