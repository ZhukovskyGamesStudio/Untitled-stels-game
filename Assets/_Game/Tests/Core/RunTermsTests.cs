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
                foreach (var l in RunTerms.Lengths)
                    foreach (bool no in new[] { false, true })
                    {
                        var t = new RunTerms { Difficulty = d, Length = l, NoSpiders = no };
                        Assert.IsTrue(t.Equals(RunTerms.Unpack(t.Pack())), $"{d} {l} {no}");
                    }
            Assert.AreEqual(0, default(RunTerms).Pack(), "nothing chosen is a normal run with everything in it");
            Assert.AreEqual((Difficulty.Normal, RunLength.Medium), (RunTerms.Unpack(60).Difficulty, RunTerms.Unpack(60).Length), "unknown: the usual");
            Assert.IsFalse(new RunTerms { Length = RunLength.Long }.Equals(default), "another length is other terms");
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
        public void TheButtonGoesThroughEveryLengthAndEachIsLongerThanTheLast()
        {
            var l = RunLength.Medium;
            var seen = Enumerable.Range(0, 3).Select(_ => l = RunTerms.Next(l)).ToArray();
            CollectionAssert.AreEquivalent(RunTerms.Lengths, seen);
            Assert.AreEqual(RunLength.Medium, l);
            CollectionAssert.AreEqual(new[] { 5, 8, 12 }, RunTerms.Lengths.Select(s_Run.HousesOf));
            Assert.LessOrEqual(s_Run.HousesOf(RunLength.Long), RouteBoard.StripHouses, "the whole route in one strip of the car's map");
        }

        [Test]
        public void TheHousesAreTheSameWhateverTheLength()
        {
            var (small, big) = (new RunMap(77, houses: s_Run.HousesOf(RunLength.Short)), new RunMap(77, houses: s_Run.HousesOf(RunLength.Long)));
            Assert.AreEqual((5, 12), (small.Houses, big.Houses));
            for (int d = 0; d < big.Houses; d++) // (past the short route's end too: the run goes on there)
            {
                Assert.AreEqual(big.LanesAt(d), small.LanesAt(d));
                for (int l = 0; l < big.LanesAt(d); l++)
                {
                    Assert.AreEqual(big.Node(d, l).Seed, small.Node(d, l).Seed);
                    CollectionAssert.AreEqual(big.Next(d, l), small.Next(d, l));
                }
            }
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
