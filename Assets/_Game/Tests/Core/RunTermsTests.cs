using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Level;

namespace Stealth.Tests
{
    /// <summary>What the host chooses in the lobby and what the run makes of it.</summary>
    public class RunTermsTests
    {
        static readonly RunSettings s_Run = new();

        static SecuritySettings Security(RunTerms terms) => new SecuritySettings().For(terms, s_Run.ShareOf(terms.Difficulty));

        [Test]
        public void TheTermsTravelInOneByte()
        {
            foreach (var d in RunTerms.Difficulties)
                foreach (bool no in new[] { false, true })
                {
                    var t = new RunTerms { Difficulty = d, NoSpiders = no };
                    Assert.IsTrue(t.Equals(RunTerms.Unpack(t.Pack())), $"{d} {no}");
                }
            Assert.AreEqual(0, default(RunTerms).Pack(), "nothing chosen is a normal run with everything in it");
            Assert.AreEqual(Difficulty.Normal, RunTerms.Unpack(60).Difficulty, "unknown: normal");
        }

        [Test]
        public void TheButtonGoesThroughEveryDifficulty()
        {
            var d = Difficulty.Normal;
            var seen = Enumerable.Range(0, 3).Select(_ => d = RunTerms.Next(d)).ToArray();
            CollectionAssert.AreEquivalent(RunTerms.Difficulties, seen);
            Assert.AreEqual(Difficulty.Normal, d);
        }

        [Test]
        public void AHarderRunAsksForMoreFuel()
        {
            int Quota(Difficulty d) => RunState.QuotaFor(1, 0, s_Run, 2, d);
            Assert.Less(Quota(Difficulty.Easy), Quota(Difficulty.Normal));
            Assert.Greater(Quota(Difficulty.Hard), Quota(Difficulty.Normal));
            var run = new RunState(s_Run) { Difficulty = Difficulty.Hard };
            run.BeginRun();
            run.BeginLevel(1);
            Assert.AreEqual(RunState.QuotaFor(1, run.Penalties, s_Run, run.Players, Difficulty.Hard), run.Quota);
        }

        [Test]
        public void AHarderHouseHasMoreGuardsButTheSameStaff()
        {
            var (easy, normal, hard) = (Security(new RunTerms { Difficulty = Difficulty.Easy }), Security(default), Security(new RunTerms { Difficulty = Difficulty.Hard }));
            foreach (var zone in new[] { DangerZone.Yellow, DangerZone.Red })
            {
                Assert.Less(easy.RobotsIn(zone, 3000f, 2, 2), normal.RobotsIn(zone, 3000f, 2, 2), $"{zone}");
                Assert.Greater(hard.RobotsIn(zone, 3000f, 2, 2), normal.RobotsIn(zone, 3000f, 2, 2), $"{zone}");
            }
            Assert.AreEqual(normal.RobotsIn(DangerZone.Green, 3000f, 2, 2), hard.RobotsIn(DangerZone.Green, 3000f, 2, 2));
            Assert.AreEqual(new SecuritySettings().DevicesFor(5000f, 2, 2), normal.DevicesFor(5000f, 2, 2), "a normal run is the settings as they are");
        }

        [Test]
        public void ARunWithoutSpidersHasNoneInAnyHouse()
        {
            var terms = new RunTerms { NoSpiders = true };
            var settings = new SecuritySettings();
            var security = settings.For(terms, s_Run.ShareOf(terms.Difficulty));
            Assert.IsFalse(security.Roster.Robots.Any(e => e.Kind == RobotKind.Spider));
            Assert.IsTrue(settings.Roster.Robots.Any(e => e.Kind == RobotKind.Spider), "the settings themselves are untouched");
            // the first house with spiders in it, once more on these terms
            var house = TestHouses.Corpus(24).First(l => l.RobotSpawns.Any(r => r.Kind == RobotKind.Spider));
            var again = LevelGenerator.Generate(house.Seed, house.LevelIndex, null, security, house.Players);
            Assert.IsFalse(again.RobotSpawns.Any(r => r.Kind == RobotKind.Spider));
            Assert.Greater(again.RobotSpawns.Count, house.RobotSpawns.Count / 2, "others in their place");
        }
    }
}
